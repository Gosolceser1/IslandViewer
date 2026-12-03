using System.Buffers.Binary;
using IslandEditor.Core.Games;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Reads a block-compressed DDS surface with D3D12 — the decoder the engine itself uses.
///
/// <para>
/// The shipped terrain material textures are <c>DXGI_FORMAT 98 (BC7_UNORM)</c> at every mip. The
/// engine never expands them on the CPU: the DDS loader switch (<c>0x141db9090</c>) maps DXGI 98 to
/// engine enum <c>0x2b</c>, which is inside the block-compressed range <c>0x21..0x2c</c> tested by
/// <c>ValidateDesc</c> <c>0x141db9af0</c> (<c>format - 0x21 &lt; 0xc</c>), and <c>CreateResource</c>
/// <c>0x141d67d10</c> reads <c>(&amp;DAT_1451f5920)[format]</c> and passes it to
/// <c>CCommandContext12::CreateTexture</c> <c>0x141d3f8c0</c> as the resource format. That table is a
/// pure relabel — <c>0x2b</c> is 98 again — so the sRGB bit the file states survives unchanged.
/// </para>
///
/// <para>
/// A block format cannot be copied into an RGBA buffer — <c>CopyTextureRegion</c> does not decompress
/// (it returns <c>E_INVALIDARG</c> for BC7→R8G8B8A8). The only way D3D12 exposes decoded blocks is
/// through a sampler, so this class uploads the blocks, draws a fullscreen triangle that samples the
/// surface into an RGBA target of the surface's own size, and reads that back, so every shipped texel
/// survives (a viewport the size of the surface puts each pixel centre exactly on a texel centre).
/// No transcode, no external tool.
/// </para>
/// </summary>
public static class GpuTextureDecode
{
	private const uint DdsMagic = 0x20534444u;
	private const int Dx10HeaderBytes = 148;

	private const string ShaderSource = """
		Texture2D source : register(t0);
		SamplerState sourceSampler : register(s0);

		struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

		VSOut VSMain(uint id : SV_VertexID)
		{
			VSOut o;
			float2 uv = float2((id << 1) & 2, id & 2);
			o.uv = uv;
			o.pos = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
			return o;
		}

		float4 PSMain(VSOut i) : SV_Target
		{
			return source.Sample(sourceSampler, i.uv);
		}
		""";

	private static readonly object Gate = new();
	private static ID3D12Device? _device;

	/// <summary>The decode device's own Agility factory (process lifetime, like the device); null = system runtime.</summary>
	private static AgilityRuntime? _agility;
	private static ID3D12CommandQueue? _queue;
	private static ID3D12CommandAllocator? _allocator;
	private static ID3D12GraphicsCommandList? _list;
	private static ID3D12Fence? _fence;
	private static AutoResetEvent? _fenceEvent;
	private static ID3D12RootSignature? _rootSignature;
	private static ID3D12PipelineState? _pipeline;
	private static ID3D12DescriptorHeap? _srvHeap;
	private static ID3D12DescriptorHeap? _rtvHeap;
	private static int _targetWidth;
	private static int _targetHeight;
	private static ID3D12Resource? _target;
	private static ID3D12Resource? _readback;
	private static PlacedSubresourceFootPrint _readbackFootprint;
	private static ulong _readbackBytes;
	private static ulong _fenceValue;
	private static string _stage = "";

	/// <summary>
	/// Reads mip 0 of a DDS into RGBA8 by sampling it on the GPU. Returns null with a reason when the
	/// surface is not a block format, the device cannot be created, or the draw fails.
	/// </summary>
	public static DdsImage? Decode(byte[] dds, out string error)
	{
		long start = System.Diagnostics.Stopwatch.GetTimestamp();
		DdsImage? image = DecodeCore(dds, out error);
		Log.Trace("texture", "decode-gpu", image != null ? "ok" : "FAIL", Log.LastRead, dds.Length,
			System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds,
			image != null ? $"{image.Width}x{image.Height} {image.Format}" : error);
		return image;
	}

	private static readonly HashSet<uint> SrgbReported = new();

	/// <summary>
	/// The decode target is <c>R8G8B8A8_UNORM</c>, so an <c>*_SRGB</c> source arrives in the shader as
	/// linear bytes and the shader's <c>GammaToLinear</c> applies a second linearisation. The correct
	/// upload path is not established (ANNO1800-05 §6.6 item 3 measured mean 0.0805 vs 0.2617 on
	/// damage_interior_diff_0.dds); until then the conversion is reported instead of silent.
	/// </summary>
	private static void ReportSrgbDecode(uint dxgi, Format format)
	{
		lock (SrgbReported)
		{
			if (SrgbReported.Add(dxgi))
			{
				Log.Omission("RO-TEXTURE", "dds.srgb", $"dxgiFormat {dxgi} ({format}) is decoded into R8G8B8A8_UNORM; the shader's GammaToLinear then linearises the already-linear bytes a second time");
			}
		}
	}

	private static DdsImage? DecodeCore(byte[] dds, out string error)
	{
		error = "";
		if (dds.Length < Dx10HeaderBytes || BinaryPrimitives.ReadUInt32LittleEndian(dds) != DdsMagic)
		{
			error = "not a DDS (magic)";
			return null;
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(16));
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(84));
		if (fourCc != 0x30315844u) // 'DX10'
		{
			error = "no DX10 header";
			return null;
		}
		uint dxgi = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(128));
		Format format = (Format)dxgi;
		// The GPU decode returns one 2D surface. A volume or array is reduced to slice 0; the CPU
		// decoder reports the same reduction as dds.slice, and this path used to hide it.
		int depth = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(24));
		int arraySize = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(140));
		int slices = Math.Max(Math.Max(depth, 1), Math.Max(arraySize, 1));
		if (slices > 1)
		{
			Log.Omission("RO-TEXTURE", "dds.slice.gpu", $"{width}x{height} {format}: {slices} slice(s)/array element(s); the GPU decode uploads slice 0 only");
		}
		int blockBytes = format switch
		{
			Format.BC1_UNorm or Format.BC1_UNorm_SRgb or Format.BC4_UNorm or Format.BC4_SNorm => 8,
			Format.BC2_UNorm or Format.BC2_UNorm_SRgb or Format.BC3_UNorm or Format.BC3_UNorm_SRgb
				or Format.BC5_UNorm or Format.BC5_SNorm
				or Format.BC7_UNorm or Format.BC7_UNorm_SRgb => 16,
			_ => 0
		};
		if (blockBytes == 0 || width <= 0 || height <= 0)
		{
			error = $"dxgiFormat {dxgi} is not a supported block format";
			return null;
		}
		if (format is Format.BC1_UNorm_SRgb or Format.BC2_UNorm_SRgb or Format.BC3_UNorm_SRgb or Format.BC7_UNorm_SRgb)
		{
			ReportSrgbDecode(dxgi, format);
		}
		int blocksX = (width + 3) / 4;
		int blocksY = (height + 3) / 4;
		int sourceBytes = blocksX * blocksY * blockBytes;
		if (dds.Length < Dx10HeaderBytes + sourceBytes)
		{
			error = $"mip 0 needs {sourceBytes} B, file has {dds.Length - Dx10HeaderBytes} B";
			return null;
		}

		_stage = "context";
		for (int attempt = 0; ; attempt++)
		{
			try
			{
				return DecodeOnDevice(dds, format, width, height, blocksX, blocksY, blockBytes, out error);
			}
			catch (SharpGen.Runtime.SharpGenException ex) when (attempt == 0 && IsDeviceLost(ex))
			{
				// The decode device was removed (2026-12-02: one run lost every BC7 terrain map this way, so the material set and
				// the whole terrain dropped). Log the driver's reason, rebuild the device and retry once.
				string reason = "unknown";
				try
				{
					reason = _device?.DeviceRemovedReason.ToString() ?? "no device";
				}
				catch (Exception reasonFailure)
				{
					reason = "GetDeviceRemovedReason failed: " + reasonFailure.Message;
				}
				Log.NotFound("NF-GPU-DECODE-DEVICE", "gpudecode.device-removed", $"texture decoder: the decode device was removed during '{_stage}' ({ex.ResultCode}); GetDeviceRemovedReason = {reason}; rebuilding the device and retrying once");
				ResetContext();
			}
			catch (Exception ex)
			{
				error = $"{_stage}: {ex.Message}";
				return null;
			}
		}
	}

	private static DdsImage? DecodeOnDevice(byte[] dds, Format format, int width, int height, int blocksX, int blocksY, int blockBytes, out string error)
	{
		error = "";
		lock (Gate)
		{
			if (!EnsureContext(out error))
			{
				return null;
			}
			ID3D12Device device = _device!;
			ID3D12CommandQueue queue = _queue!;
			ID3D12CommandAllocator allocator = _allocator!;
			ID3D12GraphicsCommandList list = _list!;
			ID3D12Fence fence = _fence!;

			_stage = "create-texture";
			ResourceDescription textureDescription = ResourceDescription.Texture2D(format, (uint)width, (uint)height, 1, 1);
			using ID3D12Resource texture = device.CreateCommittedResource(
				new HeapProperties(HeapType.Default), HeapFlags.None, textureDescription, ResourceStates.CopyDest, null);

			_stage = "upload";
			PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
			uint[] rowCounts = new uint[1];
			ulong[] rowSizes = new ulong[1];
			device.GetCopyableFootprints(textureDescription, 0, 1, 0, footprints, rowCounts, rowSizes, out ulong uploadBytes);
			uint uploadPitch = footprints[0].Footprint.RowPitch;
			int sourceRowBytes = blocksX * blockBytes;
			using ID3D12Resource upload = device.CreateCommittedResource(
				new HeapProperties(HeapType.Upload), HeapFlags.None,
				ResourceDescription.Buffer(uploadBytes, ResourceFlags.None, 0), ResourceStates.GenericRead, null);
			Span<byte> mappedUpload = upload.Map<byte>(0, (int)uploadBytes);
			for (int y = 0; y < blocksY; y++)
			{
				dds.AsSpan(Dx10HeaderBytes + y * sourceRowBytes, sourceRowBytes)
					.CopyTo(mappedUpload.Slice((int)(y * uploadPitch), sourceRowBytes));
			}
			upload.Unmap(0, null);

			_stage = "record";
			allocator.Reset();
			list.Reset(allocator, null);
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);

			_stage = "target";
			EnsureTarget(device, width, height);

			_stage = "bind";
			device.CreateSrvNoted(texture, null, _srvHeap!.GetCPUDescriptorHandleForHeapStart());
			list.SetDescriptorHeaps(_srvHeap!);
			list.SetGraphicsRootSignature(_rootSignature!);
			list.SetPipelineState(_pipeline!);
			list.SetGraphicsRootDescriptorTable(0, _srvHeap!.GetGPUDescriptorHandleForHeapStart());
			list.OMSetRenderTargets(_rtvHeap!.GetCPUDescriptorHandleForHeapStart(), null);
			list.RSSetViewport(new Viewport(0, 0, width, height, 0f, 1f));
			list.RSSetScissorRects([new RawRect(0, 0, width, height)]);
			list.DrawInstanced(3, 1, 0, 0);

			_stage = "copy-back";
			list.ResourceBarrierTransition(_target!, ResourceStates.RenderTarget, ResourceStates.CopySource);
			list.CopyTextureRegion(
				new TextureCopyLocation(_readback!, _readbackFootprint),
				0, 0, 0,
				new TextureCopyLocation(_target!, 0),
				null);
			list.ResourceBarrierTransition(_target!, ResourceStates.CopySource, ResourceStates.RenderTarget);
			list.Close();

			_stage = "execute";
			queue.ExecuteCommandLists([list]);
			_fenceValue++;
			queue.Signal(fence, _fenceValue);
			if (fence.CompletedValue < _fenceValue)
			{
				fence.SetEventOnCompletion(_fenceValue, _fenceEvent!);
				_fenceEvent!.WaitOne();
			}

			_stage = "map";
			Span<byte> mapped = _readback!.Map<byte>(0, (int)_readbackBytes);
			uint pitch = _readbackFootprint.Footprint.RowPitch;
			byte[] rgba = new byte[width * height * 4];
			for (int y = 0; y < height; y++)
			{
				mapped.Slice((int)(y * pitch), width * 4).CopyTo(rgba.AsSpan(y * width * 4, width * 4));
			}
			_readback.Unmap(0, null);

			return new DdsImage(width, height, rgba, format.ToString());
		}
	}

	/// <summary>Makes the render target and readback buffer match this surface. The caller holds <see cref="Gate"/>.</summary>
	private static void EnsureTarget(ID3D12Device device, int width, int height)
	{
		if (_target != null && _targetWidth == width && _targetHeight == height)
		{
			return;
		}
		// Safe to release here: every decode waits for its fence before returning.
		_target?.Dispose();
		_readback?.Dispose();
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1, flags: ResourceFlags.AllowRenderTarget);
		_target = device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.RenderTarget, null);
		device.CreateRenderTargetView(_target, null, _rtvHeap!.GetCPUDescriptorHandleForHeapStart());
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] sizes = new ulong[1];
		device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, sizes, out _readbackBytes);
		_readbackFootprint = footprints[0];
		_readback = device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None, ResourceDescription.Buffer(_readbackBytes, ResourceFlags.None, 0), ResourceStates.CopyDest, null);
		_targetWidth = width;
		_targetHeight = height;
	}

	private static bool IsDeviceLost(SharpGen.Runtime.SharpGenException ex) =>
		ex.ResultCode == Vortice.DXGI.ResultCode.DeviceRemoved || ex.ResultCode == Vortice.DXGI.ResultCode.DeviceReset || ex.ResultCode == Vortice.DXGI.ResultCode.DeviceHung;

	/// <summary>Drops every object of the removed decode device so <see cref="EnsureContext"/> builds a fresh one.</summary>
	private static void ResetContext()
	{
		lock (Gate)
		{
			foreach (IDisposable? item in new IDisposable?[] { _readback, _target, _rtvHeap, _srvHeap, _pipeline, _rootSignature, _fence, _list, _allocator, _queue, _device })
			{
				try
				{
					item?.Dispose();
				}
				catch (Exception)
				{
					// A removed device's children may throw on release; they are dropped either way.
				}
			}
			(_readback, _target, _rtvHeap, _srvHeap, _pipeline, _rootSignature, _fence, _list, _allocator, _queue, _device) = (null, null, null, null, null, null, null, null, null, null, null);
			_targetWidth = 0;
			_targetHeight = 0;
		}
	}

	private static bool EnsureContext(out string error)
	{
		error = "";
		if (_device != null)
		{
			return true;
		}
		_stage = "device";
		IDXGIFactory4 factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
		// Same adapter as the renderer, so the decode device and the render device agree.
		IDXGIAdapter1? adapter = EngineAdapter.Select(factory, EngineIni.Load(EngineIni.DefaultPath)?.Int("RenderEngine", "Adapter"));
		if (adapter == null)
		{
			error = "no DXGI adapter";
			return false;
		}
		// The same D3D12 runtime as the renderer (Agility SDK when it ships next to the exe): the spec
		// requires every component of a process to use one runtime version (D3D12Redistributable,
		// "Application Local vs. Inbox OS Compatibility"). Its own factory, not the renderer's: this
		// device exists before the renderer may enable the debug layer, and enabling that on a factory
		// that already owns a device removes the device.
		_agility = AgilityRuntime.TryCreate("texture decoder");
		_device = _agility != null
			? _agility.Factory.CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0)
			: D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0);

		_stage = "queue";
		_queue = _device.CreateCommandQueue(CommandListType.Direct, CommandQueuePriority.Normal, CommandQueueFlags.None, 0);
		_allocator = _device.CreateCommandAllocator(CommandListType.Direct);
		_list = _device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, _allocator, null);
		_list.Close();
		_fence = _device.CreateFence(0, FenceFlags.None);
		_fenceEvent = new AutoResetEvent(false);

		_stage = "pipeline";
		RootSignatureDescription1 rootDescription = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel)],
			[new StaticSamplerDescription(0, Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, 0f, 1, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f, 0f, ShaderVisibility.Pixel, 0)]);
		_rootSignature = _device.CreateRootSignature(rootDescription);

		// Through the viewer's compile path, so the bytecode comes from the disk cache like every other
		// shader (identical bytes: the cache key includes the full source and the compiler).
		byte[] vsBytecode;
		byte[] psBytecode;
		try
		{
			vsBytecode = Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "VSMain", ShaderSource, "GpuTextureDecode.hlsl");
			psBytecode = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSMain", ShaderSource, "GpuTextureDecode.hlsl");
		}
		catch (InvalidOperationException ex)
		{
			error = "shader: " + ex.Message;
			return false;
		}
		GraphicsPipelineStateDescription psoDescription = new()
		{
			RootSignature = _rootSignature,
			VertexShader = vsBytecode,
			PixelShader = psBytecode,
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.None,
			InputLayout = new InputLayoutDescription(),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R8G8B8A8_UNorm],
			DepthStencilFormat = Format.Unknown,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		_pipeline = _device.CreateGraphicsPipelineState(psoDescription);

		_stage = "target";
		_srvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.ShaderVisible);
		_rtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 1, DescriptorHeapFlags.None);
		return true;
	}
}
