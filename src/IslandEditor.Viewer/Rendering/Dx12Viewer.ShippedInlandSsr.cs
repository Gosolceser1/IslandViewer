using System.Numerics;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The inland water's screen-space reflection, as Anno 1800 renders it (frame 100367, colony01_c_01): three passes
/// before the ocean, every input bound by the name the compiled shader gives it.
/// <list type="number">
/// <item>events 9547-9618: <c>water_inland_water.fx</c> <c>ScreenSpaceReflectTriStrip</c> (rivers; <c>...TriList</c> for
/// lakes) - <c>vsScreenSpaceReflect</c>/<c>psScreenSpaceReflect</c> draw the inland meshes 0.02 WS above their surface and
/// ray-march the LAST frame's colour and depth (<c>cLastFrameColorMap</c>/<c>cLastFrameDepthMap</c>) into
/// <c>cScreenReflectColorMap</c> (R8G8B8A8_SRGB) and <c>cScreenReflectNormalMap</c> (R8G8B8A8_UNORM) with their own
/// D32S8 depth-stencil (<c>cScreenReflectStencilMap</c>, stencil REPLACE ref 1 from <c>sbInlandWaterSSR</c>);</item>
/// <item>event 9633: <c>posteffect_ssr.fx</c> <c>SSRBlurX</c> into <c>cScreenReflectFirstBlurPass</c>;</item>
/// <item>event 9646: <c>SSRBlurY_TAA</c> into <c>cScreenReflectMap</c>, which psRiver samples.</item>
/// </list>
/// All five targets are 1920x1080 in a 3840x2160 frame (anno-editor-trunk FRAME.md:193-218, 374): half the back buffer
/// in each axis. The size here is derived from this frame the same way. The pass runs before this frame's scene copies,
/// so the copies it reads hold the previous frame, as the engine's names say; a first frame reads an empty copy.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// <c>cbPerFrame.cScreenReflectResFactor</c>: copied from the screen-reflect settings object (singleton +0x70, field
	/// +0xc) at 0x141e6810f. Which setting becomes this factor is NOT FOUND, so the value is 0 (neutral: no
	/// SSR chain) instead of frame 100367's measured 0.5. The chain runs only when the setting is decoded.
	/// </summary>
	internal const float ScreenReflectResFactor = 0f;

	private const Format SsrColorFormat = Format.R8G8B8A8_UNorm_SRgb;
	private const Format SsrNormalFormat = Format.R8G8B8A8_UNorm;

	private InlandPass? _ssrStrip;
	private InlandPass? _ssrList;
	private InlandPass? _ssrBlurX;
	private InlandPass? _ssrBlurY;
	private ID3D12Resource? _ssrColor;
	private ID3D12Resource? _ssrNormal;
	private ID3D12Resource? _ssrDepth;
	private ID3D12Resource? _ssrBlur;
	private ID3D12Resource? _ssrResult;
	private ID3D12Resource? _ssrContext;
	private ID3D12Resource? _ssrLastColor;
	private ID3D12Resource? _ssrLastDepth;
	private ID3D12RootSignature? _ssrCopyRoot;
	private ID3D12PipelineState? _ssrCopyPipeline;
	private FxoTechnique? _ssrCopyTechnique;
	private Dictionary<(char, string, uint, uint), string>? _ssrCopyNames;
	private int _ssrCopyTable = -1;
	private readonly Dictionary<int, int> _ssrCopyTableStarts = [];
	private bool _ssrOmissionReported;
	private ID3D12DescriptorHeap? _ssrRtvHeap;
	private ID3D12DescriptorHeap? _ssrDsvHeap;
	private int _ssrWidth;
	private int _ssrHeight;
	private double _ssrLogTime = -10.0;

	private void CreateShippedInlandSsr((FxoDocument Document, FxoEffectFile Effect, string Path) inland, ArchiveGameDataSource source, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		(FxoDocument Document, FxoEffectFile Effect, string Path)? post = LoadVariantPreferringNoLocals(source, EngineShaderPath(0x14520a200, "SsrEffectPath"), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		if (post == null)
		{
			return;
		}
		Format[] drawTargets = [SsrColorFormat, SsrNormalFormat];
		if (inland.Document.Techniques.FirstOrDefault(item => item.Name == "ScreenSpaceReflectTriStrip") is not { Passes.Count: > 0 })
		{
			Log.NotFound("NF-WATER-INLAND", "water.inland.ssr.technique", "shipped inland SSR: this water_inland_water variant compiles ScreenSpaceReflectTriStrip without a pass (ENABLE_SCREEN_SPACE_REFLECTIONS is off for these globals); cScreenReflectMap stays null");
			return;
		}
		if (_inlandObjects.Any(item => !item.Lake))
		{
			_ssrStrip = CreateInlandPass(inland.Document, inland.Effect, "ScreenSpaceReflectTriStrip", 0, drawTargets, FrameDepthFormat, 1, buffers);
		}
		if (_inlandObjects.Any(item => item.Lake))
		{
			_ssrList = CreateInlandPass(inland.Document, inland.Effect, "ScreenSpaceReflectTriList", 0, drawTargets, FrameDepthFormat, 1, buffers);
		}
		// vsSSR takes only SV_VertexID (posteffect_ssr.fx:76): a full-screen triangle with no input layout.
		_ssrBlurX = CreateInlandPass(post.Value.Document, post.Value.Effect, "SSRBlurX", 0, [SsrColorFormat], Format.Unknown, 1, buffers, "");
		_ssrBlurY = CreateInlandPass(post.Value.Document, post.Value.Effect, "SSRBlurY_TAA", 0, [SsrColorFormat], Format.Unknown, 1, buffers, "");
		// SSRCopy: csSSRCopyDefault, the end-of-frame copy that makes next frame's cLastFrameColorMap/DepthMap.
		_ssrCopyTechnique = post.Value.Document.Techniques.First(item => item.Name == "SSRCopy");
		byte[] copyCode = post.Value.Effect.Find(_ssrCopyTechnique.Passes[0].ComputeShader)?.Dxbc ?? throw new InvalidDataException("posteffect_ssr: SSRCopy has no compute bytecode");
		_ssrCopyRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(post.Value.Document, _ssrCopyTechnique));
		_ssrCopyPipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = _ssrCopyRoot, ComputeShader = copyCode });
		_ssrCopyNames = [];
		foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(copyCode).Bindings)
		{
			_ssrCopyNames[('c', KindClass(binding.Kind), (uint)binding.Space, (uint)binding.BindPoint)] = binding.Name;
		}
		_ssrContext = CreateUploadBuffer((ulong)(256 * FrameCount));
		_ssrRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 4, DescriptorHeapFlags.None);
		_ssrDsvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.DepthStencilView, 1, DescriptorHeapFlags.None);
		CreateSsrTargets();
		Console.WriteLine($"shipped  inland SSR: {Path.GetFileName(post.Value.Path)} SSRBlurX + SSRBlurY_TAA after ScreenSpaceReflect{(_ssrStrip != null ? "TriStrip" : "")}{(_ssrList != null ? "/TriList" : "")}; targets {_ssrWidth}x{_ssrHeight} (the engine sizes them from cScreenReflectResFactor, whose setting is NOT FOUND; the chain is not requested, so this is the neutral 1x1)");
	}

	private void CreateSsrTargets()
	{
		foreach (ID3D12Resource? old in new[] { _ssrColor, _ssrNormal, _ssrDepth, _ssrBlur, _ssrResult, _ssrLastColor, _ssrLastDepth })
		{
			old?.Dispose();
		}
		(_ssrWidth, _ssrHeight) = SsrSize();
		ResourceStates read = ResourceStates.PixelShaderResource;
		ID3D12Resource Target(Format format) => _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(format, (uint)_ssrWidth, (uint)_ssrHeight, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget), read,
			new ClearValue(format, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
		_ssrColor = Target(SsrColorFormat);
		_ssrNormal = Target(SsrNormalFormat);
		_ssrBlur = Target(SsrColorFormat);
		_ssrResult = Target(SsrColorFormat);
		// 772 R8G8B8A8_UNORM and 773 R16_UNORM (FRAME.md:184-185): written by csSSRCopyDefault as UAVs.
		ID3D12Resource Copy(Format format) => _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(format, (uint)_ssrWidth, (uint)_ssrHeight, 1, 1, 1, 0, ResourceFlags.AllowUnorderedAccess), read, null);
		_ssrLastColor = Copy(Format.R8G8B8A8_UNorm);
		_ssrLastDepth = Copy(Format.R16_UNorm);
		_ssrDepth = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R32G8X24_Typeless, (uint)_ssrWidth, (uint)_ssrHeight, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil), read,
			new ClearValue(FrameDepthFormat, 1f, 0));
		uint rtv = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle start = _ssrRtvHeap!.GetCPUDescriptorHandleForHeapStart();
		_device.CreateRenderTargetView(_ssrColor, null, Handle(start, rtv, 0));
		_device.CreateRenderTargetView(_ssrNormal, null, Handle(start, rtv, 1));
		_device.CreateRenderTargetView(_ssrBlur, null, Handle(start, rtv, 2));
		_device.CreateRenderTargetView(_ssrResult, null, Handle(start, rtv, 3));
		_device.CreateDepthStencilView(_ssrDepth, new DepthStencilViewDescription { Format = FrameDepthFormat, ViewDimension = DepthStencilViewDimension.Texture2D }, _ssrDsvHeap!.GetCPUDescriptorHandleForHeapStart());
	}

	/// <summary>Writes the SSR names a shipped inland/SSR table asks for; false when the name is not an SSR resource.</summary>
	private bool WriteSsrDescriptor(CpuDescriptorHandle handle, string name)
	{
		switch (name)
		{
			case "cScreenReflectColorMap" when _ssrColor != null:
				ShippedSrv(handle, _ssrColor);
				return true;
			case "cScreenReflectNormalMap" when _ssrNormal != null:
				ShippedSrv(handle, _ssrNormal);
				return true;
			case "cScreenReflectFirstBlurPass" when _ssrBlur != null:
				ShippedSrv(handle, _ssrBlur);
				return true;
			case "cScreenReflectMap" when _ssrResult != null:
				ShippedSrv(handle, _ssrResult);
				return true;
			case "cScreenReflectStencilMap" when _ssrDepth != null:
				// The stencil plane of the D32S8 target (plane 1).
				_device.CreateSrvNoted(_ssrDepth, new ShaderResourceViewDescription
				{
					Format = Format.X32_Typeless_G8X24_UInt,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 1 },
				}, handle);
				return true;
			case "cLastFrameColorMap" when _ssrLastColor != null:
				ShippedSrv(handle, _ssrLastColor);
				return true;
			case "cLastFrameDepthMap" when _ssrLastDepth != null:
				ShippedSrv(handle, _ssrLastDepth);
				return true;
		}
		return false;
	}

	/// <summary>Runs the three SSR passes; called before this frame's scene colour/depth copies.</summary>
	/// <summary>Diagnostic A/B only: <c>ISLAND_SHIPPED_INLAND_SSR=0</c> skips the SSR chain (printed when used).</summary>
	private static bool ShippedSsrRequested => ViewerSwitches.ShippedInlandSsr;

	private void DrawShippedInlandSsr(float aspect, Matrix4x4 viewProjection)
	{
		if (!ShippedInlandActive || _inlandHeap == null || _ssrBlurY == null || (_ssrStrip == null && _ssrList == null))
		{
			return;
		}
		if (!ShippedSsrRequested)
		{
			if (_ssrLogTime < 0)
			{
				_ssrLogTime = 0;
				Log.Omission("RO-WATER", "water.inland.ssr.diagnostic", "shipped inland SSR: not requested - the engine's cScreenReflectEnabled/ResFactor setting is NOT FOUND, so no game-derived SSR exists; cScreenReflectMap is cleared to 0 (no reflection) every frame, and ISLAND_SHIPPED_INLAND_SSR=1 only enables the A/B arm");
			}
			// A target the chain never writes holds undefined memory; clear it so psRiver reads "no SSR hit" (alpha 0).
			uint rtvSize = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
			// Both maps psRiver reads (cScreenReflectMap and cScreenReflectNormalMap) are cleared.
			foreach ((ID3D12Resource target, int slot) in new[] { (_ssrResult!, 3), (_ssrNormal!, 1) })
			{
				_commandList.ResourceBarrierTransition(target, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
				_commandList.ClearRenderTargetView(Handle(_ssrRtvHeap!.GetCPUDescriptorHandleForHeapStart(), rtvSize, slot), new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
				_commandList.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource);
			}
			return;
		}
		if ((_ssrWidth, _ssrHeight) != SsrSize())
		{
			CreateSsrTargets();
			_inlandTablesStale = true;
		}
		if (_inlandTablesStale)
		{
			_inlandTablesStale = false;
			AllocateAllInlandTables();
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_inlandGlobalsWritten)
		{
			_inlandGlobalsWritten = true;
			WriteShippedGlobalTables(_inlandHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		// The SSR render context: cViewport (0, 0, width, height) of the half-size targets (one of the frame's six).
		Span<byte> context = _ssrContext!.Map<byte>(0, 256 * FrameCount).Slice(_frameIndex * 256, 256);
		context.Clear();
		Set(_inlandBuffers!, "cbPerContext", context, "cViewport", 0f, 0f, _ssrWidth, _ssrHeight);
		_ssrContext.Unmap(0, null);
		ulong contextAddress = _ssrContext.GPUVirtualAddress + (ulong)(_frameIndex * 256);

		uint rtv = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle rtvStart = _ssrRtvHeap!.GetCPUDescriptorHandleForHeapStart();
		CpuDescriptorHandle dsv = _ssrDsvHeap!.GetCPUDescriptorHandleForHeapStart();
		ResourceStates read = ResourceStates.PixelShaderResource;
		foreach (ID3D12Resource target in new[] { _ssrColor!, _ssrNormal!, _ssrBlur!, _ssrResult! })
		{
			_commandList.ResourceBarrierTransition(target, read, ResourceStates.RenderTarget);
		}
		_commandList.ResourceBarrierTransition(_ssrDepth!, read, ResourceStates.DepthWrite);
		Vortice.Mathematics.Color4 clear = new(0f, 0f, 0f, 0f);
		_commandList.ClearRenderTargetView(Handle(rtvStart, rtv, 0), clear);
		_commandList.ClearRenderTargetView(Handle(rtvStart, rtv, 1), clear);
		_commandList.ClearDepthStencilView(dsv, ClearFlags.Depth | ClearFlags.Stencil, 1f, 0);
		_commandList.SetDescriptorHeaps(_inlandHeap);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _ssrWidth, _ssrHeight));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _ssrWidth, _ssrHeight));
		_commandList.OMSetRenderTargets([Handle(rtvStart, rtv, 0), Handle(rtvStart, rtv, 1)], dsv);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_inlandVertices!.GPUVirtualAddress, (uint)(_inlandObjects.Sum(item => item.VertexCount) * InlandVertexStride), InlandVertexStride));
		_commandList.IASetIndexBuffer(_inlandIndices!.GPUVirtualAddress, (uint)Math.Max(4, _inlandObjects.Sum(item => item.IndexCount) * 4), Format.R32_UInt);
		int drawn = 0;
		for (int o = 0; o < _inlandObjects.Count; o++)
		{
			InlandObject item = _inlandObjects[o];
			InlandPass? pass = item.Lake ? _ssrList : _ssrStrip;
			if (pass == null || item.VertexCount == 0 || (item.Lake && item.IndexCount == 0))
			{
				continue;
			}
			_commandList.IASetPrimitiveTopology(item.Lake ? Vortice.Direct3D.PrimitiveTopology.TriangleList : Vortice.Direct3D.PrimitiveTopology.TriangleStrip);
			_commandList.SetGraphicsRootSignature(pass.Root);
			_commandList.SetPipelineState(pass.Pipeline);
			_commandList.OMSetStencilRef(pass.StencilRef);
			BindInlandRoot(pass, _frameIndex, Math.Max(0, item.Cluster), o);
			if (item.Lake)
			{
				_commandList.DrawIndexedInstanced((uint)item.IndexCount, 1, (uint)item.FirstIndex, 0, 0);
			}
			else
			{
				_commandList.DrawInstanced((uint)item.VertexCount, 1, (uint)item.FirstVertex, 0);
			}
			drawn++;
		}
		_commandList.ResourceBarrierTransition(_ssrColor!, ResourceStates.RenderTarget, read);
		_commandList.ResourceBarrierTransition(_ssrNormal!, ResourceStates.RenderTarget, read);
		_commandList.ResourceBarrierTransition(_ssrDepth!, ResourceStates.DepthWrite, read);
		// Blur X then blur Y: full-screen triangles (vsSSR, SV_VertexID), the half-size render context.
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		foreach ((InlandPass pass, int target, ID3D12Resource resource) in new[] { (_ssrBlurX!, 2, _ssrBlur!), (_ssrBlurY!, 3, _ssrResult!) })
		{
			_commandList.OMSetRenderTargets(Handle(rtvStart, rtv, target), null);
			_commandList.SetGraphicsRootSignature(pass.Root);
			_commandList.SetPipelineState(pass.Pipeline);
			BindInlandRoot(pass, _frameIndex, 0, -1, 0, "cbPerContext", contextAddress);
			_commandList.DrawInstanced(3, 1, 0, 0);
			_commandList.ResourceBarrierTransition(resource, ResourceStates.RenderTarget, read);
		}
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _ssrLogTime >= 2.0)
		{
			_ssrLogTime = now;
			Console.WriteLine($"shipped  inland SSR: {drawn} inland mesh(es) traced into {_ssrWidth}x{_ssrHeight}, then SSRBlurX and SSRBlurY_TAA (reads the previous frame's colour/depth copies)");
		}
	}

	private (int Width, int Height) SsrSize() =>
		ScreenReflectResFactor <= 0f
			? (1, 1)
			: (Math.Max(1, (int)(_width * ScreenReflectResFactor)), Math.Max(1, (int)(_height * ScreenReflectResFactor)));

	/// <summary>The SSRCopy table (cDefaultMRT colour/depth/stencil, the two copy UAVs), written after the inland tables.</summary>
	private void AllocateSsrCopyTable()
	{
		_ssrCopyTable = -1;
		if (_ssrCopyTechnique == null || _ssrLastColor == null || _ssrLastDepth == null)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _inlandHeap!.GetCPUDescriptorHandleForHeapStart();
		bool msaa = _msaaSamples > 1 && _msaaColor != null;
		_ssrCopyTableStarts.Clear();
		for (int p = 0; p < _ssrCopyTechnique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = _ssrCopyTechnique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			// One start per root table: SSRCopy has two space-0 tables (t0..t2 SRVs, u0..u1 UAVs). Keeping only the
			// last start bound the UAV table to the SRV parameter too, so t0..t2 read two UAV descriptors and
			// whatever slot followed - DXGI_ERROR_DEVICE_HUNG in this Dispatch (DRED) once that slot changed.
			_ssrCopyTableStarts[p] = _inlandSlotCursor;
			_ssrCopyTable = _inlandSlotCursor;
			foreach (FxoDescriptorRange range in parameter.Ranges)
			{
				for (uint i = 0; i < range.Count; i++)
				{
					string kind = RangeClass(range.Type);
					string? name = NameFor(_ssrCopyNames!, 0, kind, range.Space, range.BaseRegister + i);
					CpuDescriptorHandle handle = Handle(start, increment, _inlandSlotCursor++);
					switch (name)
					{
						case "cDefaultMRT":
							_device.CreateSrvNoted(msaa ? _msaaColor : _sceneColor, new ShaderResourceViewDescription
							{
								Format = Format.R16G16B16A16_Float,
								ViewDimension = msaa ? ShaderResourceViewDimension.Texture2DMultisampled : ShaderResourceViewDimension.Texture2D,
								Shader4ComponentMapping = 5768,
								Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
							}, handle);
							break;
						case "cDefaultMRTDepth":
						case "cDefaultMRTStencil":
							_device.CreateSrvNoted(_depth, new ShaderResourceViewDescription
							{
								Format = name == "cDefaultMRTDepth" ? FrameDepthSrvFormat : Format.X32_Typeless_G8X24_UInt,
								ViewDimension = msaa ? ShaderResourceViewDimension.Texture2DMultisampled : ShaderResourceViewDimension.Texture2D,
								Shader4ComponentMapping = 5768,
								Texture2D = new Texture2DShaderResourceView { MipLevels = 1, PlaneSlice = name == "cDefaultMRTDepth" ? 0u : 1u },
							}, handle);
							break;
						case "cScreenReflectColorCopy":
							_device.CreateUnorderedAccessView(_ssrLastColor, null, new UnorderedAccessViewDescription { Format = Format.R8G8B8A8_UNorm, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
							break;
						case "cScreenReflectDepthCopy":
							_device.CreateUnorderedAccessView(_ssrLastDepth, null, new UnorderedAccessViewDescription { Format = Format.R16_UNorm, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
							break;
						default:
							if (name != null)
							{
								ReportInlandUnbound(name, "csSSRCopyDefault names a resource the viewer does not provide");
							}
							if (kind == "uav")
							{
								_device.CreateUnorderedAccessView(_ssrLastColor, null, new UnorderedAccessViewDescription { Format = Format.R8G8B8A8_UNorm, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
							}
							else
							{
								WriteNullTexture2DSrv(handle);
							}
							break;
					}
				}
			}
		}
	}

	/// <summary>
	/// csSSRCopyDefault at the end of the scene (after the decals and waterfalls, before the MSAA resolve): the frame's
	/// colour, depth and stencil into next frame's cLastFrameColorMap / cLastFrameDepthMap. The depth is DEPTH_WRITE here.
	/// </summary>
	private bool _ssrCopyLayoutLogged;

	private void RecordShippedSsrCopy()
	{
		if (!ShippedInlandActive || !ShippedSsrRequested || _ssrCopyPipeline == null || _ssrLastColor == null || _inlandHeap == null || _depth == null)
		{
			return;
		}
		if (_ssrCopyTable < 0)
		{
			// The slots past the inland tables may still be read by a frame in flight (d3d12:1001: a STATIC
			// descriptor rewritten while its list executes). Allocation is rare (after a table rewrite), so wait.
			WaitForGpuIdle();
			AllocateSsrCopyTable();
			if (_ssrCopyTable < 0)
			{
				if (!_ssrOmissionReported)
				{
					_ssrOmissionReported = true;
					Log.NotFound("NF-WATER-INLAND", "water.inland.ssr.copy", $"shipped inland SSR: SSRCopy has no descriptor table outside the global space-1 table, so csSSRCopyDefault is not run; its root parameters: {string.Join(" | ", _ssrCopyTechnique!.Parameters.Select(item => $"type {item.Type} vis {item.Visibility} {string.Join(",", item.Ranges.Select(range => $"r{range.Type}:{range.BaseRegister}+{range.Count}@{range.Space}"))}"))}; reflected names: {string.Join(", ", _ssrCopyNames!.Select(pair => $"{pair.Value}={pair.Key.Item2}{pair.Key.Item4}@{pair.Key.Item3}"))}");
				}
				return;
			}
		}
		if (!_ssrOmissionReported)
		{
			_ssrOmissionReported = true;
			Log.Omission("RO-WATER", "water.inland.ssr.factor", "shipped inland SSR: the chain is off - cScreenReflectEnabled/cScreenReflectResFactor come from a settings object (settings +0x70 -> 0x141e68100/0x141e6810f) whose writer is NOT FOUND; frame 100367's measured 1/0.5 are not used");
		}
		if (!_ssrCopyLayoutLogged)
		{
			_ssrCopyLayoutLogged = true;
			Console.WriteLine($"shipped  inland SSR copy: root parameters {string.Join(" | ", _ssrCopyTechnique!.Parameters.Select(item => $"type {item.Type} {string.Join(",", item.Ranges.Select(range => $"r{range.Type}:{range.BaseRegister}+{range.Count}@{range.Space}"))}"))}; table {_ssrCopyTable}");
		}
		bool msaa = _msaaSamples > 1 && _msaaColor != null;
		ResourceStates read = ResourceStates.NonPixelShaderResource;
		if (msaa)
		{
			_commandList.ResourceBarrierTransition(_msaaColor!, ResourceStates.RenderTarget, read);
		}
		else
		{
			Transition(_sceneColor!, ref _sceneColorState, read);
		}
		_commandList.ResourceBarrierTransition(_depth, ResourceStates.DepthWrite, read);
		_commandList.ResourceBarrierTransition(_ssrLastColor, ResourceStates.PixelShaderResource, ResourceStates.UnorderedAccess);
		_commandList.ResourceBarrierTransition(_ssrLastDepth!, ResourceStates.PixelShaderResource, ResourceStates.UnorderedAccess);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _inlandHeap.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetDescriptorHeaps(_inlandHeap);
		_commandList.SetComputeRootSignature(_ssrCopyRoot);
		_commandList.SetPipelineState(_ssrCopyPipeline);
		for (int p = 0; p < _ssrCopyTechnique!.Parameters.Count; p++)
		{
			FxoRootParameter parameter = _ssrCopyTechnique.Parameters[p];
			if (parameter.Type == 0)
			{
				int first = parameter.Ranges.Any(range => range.Space == 1) ? _frameIndex * ShippedGlobalSlots : _ssrCopyTableStarts[p];
				_commandList.SetComputeRootDescriptorTable((uint)p, Offset(gpu, increment, first));
			}
			else if (parameter.Type == 2)
			{
				_commandList.SetComputeRootConstantBufferView((uint)p, _shippedFrameConstants!.GPUVirtualAddress + (ulong)((_frameIndex * _shippedFrameBytes) + 2816));
			}
		}
		_commandList.Dispatch((uint)((_ssrWidth + 15) / 16), (uint)((_ssrHeight + 15) / 16), 1);
		_commandList.ResourceBarrierTransition(_ssrLastColor, ResourceStates.UnorderedAccess, ResourceStates.PixelShaderResource);
		_commandList.ResourceBarrierTransition(_ssrLastDepth!, ResourceStates.UnorderedAccess, ResourceStates.PixelShaderResource);
		_commandList.ResourceBarrierTransition(_depth, read, ResourceStates.DepthWrite);
		if (msaa)
		{
			_commandList.ResourceBarrierTransition(_msaaColor!, read, ResourceStates.RenderTarget);
		}
		else
		{
			Transition(_sceneColor!, ref _sceneColorState, ResourceStates.RenderTarget);
		}
		RestoreViewerRoot();
	}

	private void DisposeShippedInlandSsr()
	{
		foreach (InlandPass? pass in new[] { _ssrStrip, _ssrList, _ssrBlurX, _ssrBlurY })
		{
			pass?.Pipeline.Dispose();
			pass?.Root.Dispose();
		}
		_ssrCopyPipeline?.Dispose();
		_ssrCopyRoot?.Dispose();
		foreach (ID3D12Resource? resource in new[] { _ssrColor, _ssrNormal, _ssrDepth, _ssrBlur, _ssrResult, _ssrContext, _ssrLastColor, _ssrLastDepth })
		{
			resource?.Dispose();
		}
		_ssrRtvHeap?.Dispose();
		_ssrDsvHeap?.Dispose();
	}
}
