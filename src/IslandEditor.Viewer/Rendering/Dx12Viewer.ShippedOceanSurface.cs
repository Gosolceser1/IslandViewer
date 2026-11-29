using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Water;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped ocean surface: <c>water_ocean.fx</c> technique <c>WaterFFT_TriStrip</c> (the 146 full-grid
/// strips, back-face culled) and <c>WaterFFT_TriList</c> (the stitched seam lists, no cull), both
/// <c>vsWaterFFT</c>/<c>psWaterFFT</c>. This replaces the <c>Water.hlsl</c> port when the effect variant
/// and its 34-SRV RDEF table can be bound. The geometry is still the viewer's camera-centred patch
/// cascade (<see cref="OceanPatchMesh"/>); only the shaders, state and descriptor table are the shipped
/// ones.
///
/// <para>
/// The table layout is the effect's own (docs/anno1800/archive/.../WATER-FFT-RESOURCES.md §2.7):
/// p0 the engine's space-1 global table (the same <see cref="WriteShippedGlobalTables"/> the terrain and
/// inland passes use), p1 root CBV <c>cbOceanFFTPerCall</c> (160 B, per patch), p2 root CBV
/// <c>cbPerContext</c>, p3 CBV b2×2 pixel (<c>cbOceanFFT</c>/<c>cbWater</c>), p4 SRV t0×13 pixel,
/// p5 CBV b1×2 vertex, p6 SRV t0×8 vertex. The registers are read from the selected variant's RDEF by
/// <see cref="CreateInlandPass"/>; none are typed in.
/// </para>
///
/// <para>
/// The resources the engine generates and the installation does not store stay null views and are
/// reported by <see cref="WriteInlandDescriptor"/>: <c>cPropBlurredVisibilityTex</c>,
/// <c>cUnderwaterHeightMap</c> and <c>cWaterRippleBumpMap</c>. The shipped shader then reads the same
/// neutral values the port used (1.0 visibility, 0 height, no rain), so this switch does not hide them.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	private InlandPass? _oceanSurfaceStrip;
	private InlandPass? _oceanSurfaceList;
	private byte[]? _oceanSurfaceEffectBytes;
	private string? _oceanSurfaceEffectPath;
	private ID3D12DescriptorHeap? _oceanHeap;
	private int _oceanSlotCursor;
	private ID3D12Resource? _oceanPerCall;
	private bool _oceanTablesAllocated;
	private bool _oceanSurfaceReported;
	private int _oceanDraws;

	private const int OceanHeapSlots = 1024;
	private const int OceanPerCallStride = 256;
	private const int OceanMaxPatches = 8192;

	private bool ShippedOceanActive => ViewerSwitches.ShippedOceanSurface && _oceanSurfaceStrip != null && _oceanSurfaceList != null;

	/// <summary>Stores the selected <c>water_ocean</c> variant for the surface pass; called by the FFT setup.</summary>
	private void StoreOceanSurfaceEffect(byte[] bytes, string path)
	{
		_oceanSurfaceEffectBytes = bytes;
		_oceanSurfaceEffectPath = path;
	}

	private void CreateShippedOceanSurface()
	{
		if (!ViewerSwitches.ShippedOceanSurface)
		{
			Log.Omission("RO-WATER-SURFACE", "water.surface.shippedoff",
				"shipped ocean surface: ISLAND_SHIPPED_OCEAN_SURFACE=0 (A/B arm) - the Water.hlsl port draws the sea, so the shipped psWaterFFT/table is not used");
			return;
		}
		if (_oceanSurfaceEffectBytes == null || _oceanSurfaceEffectPath == null || _water == null)
		{
			return;
		}
		try
		{
			FxoDocument document = FxoDocument.Read(_oceanSurfaceEffectBytes, GameProfiles.Anno1800.FileDb, _oceanSurfaceEffectPath);
			FxoEffectFile effect = FxoEffect.Read(_oceanSurfaceEffectBytes);
			Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
			Format[] targets = [Format.R16G16B16A16_Float];
			// The shipped psWaterFFT has ONE output (SV_Target0, alpha = 1) and blends the scene colour
			// inside the shader (cColorBufferCopy, water_ocean.fx:686-689). sbWaterFFT leaves
			// AlphaBlendEnable unset, so the PSO is opaque; the port's dual-source pair is for Water.hlsl,
			// whose pixel shader has a second target, and must not be forced onto the shipped pass.
			_oceanSurfaceStrip = CreateInlandPass(document, effect, "WaterFFT_TriStrip", 0, targets, FrameDepthFormat, _msaaSamples, buffers, "P2f");
			_oceanSurfaceList = CreateInlandPass(document, effect, "WaterFFT_TriList", 0, targets, FrameDepthFormat, _msaaSamples, buffers, "P2f");
			EnsureShippedFrameResources(buffers);
			// The ocean is drawn before the inland pass in the frame. If this island has rivers the inland
			// setup creates the blocks and the heap later; every ocean draw rewrites its tables from the
			// current water views, so the order is safe.
			_inlandBuffers ??= buffers;
			_inlandWaterBlocks ??= CreateUploadBuffer((ulong)(InlandWaterBlockBytes * FrameCount));
			_oceanHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, OceanHeapSlots, DescriptorHeapFlags.ShaderVisible);
			_oceanSlotCursor = ShippedGlobalSlots * FrameCount;
			_oceanPerCall = CreateUploadBuffer((ulong)(FrameCount * OceanMaxPatches * OceanPerCallStride));
			// The engine's cSkyRenderTarget is the water's reflected sky on every island, not only where
			// the inland pass happens to exist. Build it here when no river/lake path did; the inland
			// setup then reuses it (CreateShippedSkyCube guards on _skyCube).
			if (_skyCube == null && (ShippedArchive ?? _shippedSource) is { } skySource)
			{
				CreateShippedSkyCube(skySource, buffers);
			}
			ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[_oceanSurfaceStrip.Technique.Passes[0].StateBlocks[0]]);
			Console.WriteLine($"shipped  ocean surface: {Path.GetFileName(_oceanSurfaceEffectPath)} WaterFFT_TriStrip + WaterFFT_TriList (vsWaterFFT/psWaterFFT, {OceanHeapSlots} descriptor slots, {OceanMaxPatches} per-call blocks x {OceanPerCallStride} B); the state block leaves AlphaBlendEnable unset (blend {state.Blend}), matching the one-output psWaterFFT (SV_Target0, scene blended in-shader at water_ocean.fx:686-689); the PSO is opaque with write 0x{state.WriteMask:X2} depth {state.DepthEnable}/{state.DepthFunc}/{state.DepthWrite} stencil {state.StencilEnable} cull {state.Cull}; the Water.hlsl port's dual-source pair is not used");
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException)
		{
			_oceanSurfaceStrip = null;
			_oceanSurfaceList = null;
			Log.Omission("RO-WATER-SURFACE", "water.surface.create",
				$"shipped ocean surface: the water_ocean surface pass could not be created ({exception.GetType().Name}: {exception.Message}); the Water.hlsl port draws the sea");
		}
	}

	/// <summary>
	/// Draws the shipped surface. Returns false when it cannot run and the caller must fall back to the
	/// ported pass. The caller has already bound the scene RTV/DSV and widened the shadow map's state.
	/// </summary>
	private bool DrawShippedOceanSurface(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (!ShippedOceanActive || _oceanHeap == null || _oceanPerCall == null)
		{
			return false;
		}
		int frame = _frameIndex;
		PrepareShippedOceanTables(frame, aspect, viewProjection);
		// RenderShippedSkyCube binds its own cube RTVs, so put the scene target back before the surface.
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.SetDescriptorHeaps(_oceanHeap);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));

		InlandPass last = _oceanSurfaceStrip!;
		_commandList.SetGraphicsRootSignature(last.Root);
		_commandList.SetPipelineState(last.Pipeline);
		_commandList.OMSetStencilRef((uint)_water!.Stencil.OceanRef);
		BindInlandRoot(last, frame, 0, -1, 0, "cbOceanFFTPerCall", _oceanPerCall.GPUVirtualAddress, _oceanHeap);

		float waveTime = (float)(SceneSeconds * OceanFftConstants.WaveTimeScale);
		Vector3 eye = _camera.Position;
		int patchIndex = 0;
		int totalPerCallBytes = FrameCount * OceanMaxPatches * OceanPerCallStride;
		_oceanDraws = _water!.RecordPatchesShipped(_commandList, eye, viewProjection, _camera.FarPlane, patches =>
		{
			// One Map for the whole visible list; every per-call block sits at its 256-byte stride.
			Span<byte> all = _oceanPerCall.Map<byte>(0, totalPerCallBytes);
			int count = Math.Min(patches.Count, OceanMaxPatches);
			for (int i = 0; i < count; i++)
			{
				int offset = (frame * OceanMaxPatches + i) * OceanPerCallStride;
				WriteOceanPerCall(all.Slice(offset, OceanPerCallStride), patches[i], waveTime, eye);
			}
			_oceanPerCall.Unmap(0, null);
		}, (list, patch) =>
		{
			InlandPass pass = patch.DropMask == 0 ? _oceanSurfaceStrip! : _oceanSurfaceList!;
			int offset = (frame * OceanMaxPatches + patchIndex) * OceanPerCallStride;
			patchIndex++;
			if (offset + OceanPerCallStride > totalPerCallBytes)
			{
				return;
			}
			ulong address = _oceanPerCall.GPUVirtualAddress + (ulong)offset;
			if (!ReferenceEquals(pass, last))
			{
				last = pass;
				list.SetGraphicsRootSignature(pass.Root);
				list.SetPipelineState(pass.Pipeline);
				list.OMSetStencilRef((uint)_water!.Stencil.OceanRef);
				BindInlandRoot(pass, frame, 0, -1, 0, "cbOceanFFTPerCall", address, _oceanHeap);
			}
			list.SetGraphicsRootConstantBufferView(1, address);
		});
		RestoreViewerRoot();
		if (!_oceanSurfaceReported)
		{
			_oceanSurfaceReported = true;
			Console.WriteLine($"shipped  ocean surface: {_oceanDraws} patch(es) drawn with the shipped WaterFFT_TriStrip/TriList passes (per-call cbOceanFFTPerCall 160 B, global table space1); the Water.hlsl port is the ISLAND_SHIPPED_OCEAN_SURFACE=0 arm");
		}
		return true;
	}

	/// <summary>
	/// Writes the 160-byte <c>cbOceanFFTPerCall</c> block: cMtxOceanLocal, cMtxOceanWorld, cUVBase,
	/// cPerlinMovement, cLocalEye (constants_water.fxh:44-51). The shipped shader declares the matrices
	/// without <c>row_major</c> (HLSL column-major storage), so the viewer's row-major Matrix4x4 is
	/// transposed on write; <c>MUL(row, cMtxOceanLocal)</c> is the shipped row-vector product.
	/// </summary>
	private void WriteOceanPerCall(Span<byte> block, OceanPatch patch, float waveTime, Vector3 eye)
	{
		block[..160].Clear();
		OceanFftConstants? fft = _waterPlane?.Fft;
		float perlinSize = fft?.PerlinSize ?? 0f;
		float displacementScale = fft?.DisplacementScale ?? 0f;
		float patchLength = fft?.PatchLength ?? 0f;
		Matrix4x4 oceanLocal = Matrix4x4.Transpose(patch.OceanLocal);
		MemoryMarshal.Write(block[..64], in oceanLocal);
		Matrix4x4 oceanWorld = Matrix4x4.Transpose(patch.OceanWorld);
		MemoryMarshal.Write(block[64..128], in oceanWorld);
		Vector2 uvBase = patch.UvBase(perlinSize, displacementScale, patchLength);
		MemoryMarshal.Write(block[128..136], in uvBase);
		Vector2 movement = new(-0.3f * waveTime, 0f);
		MemoryMarshal.Write(block[136..144], in movement);
		Vector2 local = patch.LocalEye(eye);
		Vector3 localEye = new(local.X, 0f, local.Y);
		MemoryMarshal.Write(block[144..156], in localEye);
		// float3 cLocalEye + 4 B pad; block[156..160] stays 0 from the clear.
	}

	private void PrepareShippedOceanTables(int frame, float aspect, Matrix4x4 viewProjection)
	{
		if (_oceanHeap == null || _inlandWaterBlocks == null || _water == null)
		{
			return;
		}
		if (!_oceanTablesAllocated)
		{
			AllocateOceanTables(_oceanSurfaceStrip!);
			AllocateOceanTables(_oceanSurfaceList!);
			if (_skyCubePass != null)
			{
				AllocateOceanTables(_skyCubePass);
			}
			_oceanTablesAllocated = true;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		// Written every frame: the sky cube/cloud boxes load after the first water init, and the water
		// pass replaces the scene-colour/depth/reflection views on the first frame.
		WriteShippedGlobalTables(_oceanHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		// The engine's cSkyRenderTarget is sampled by psWaterFFT on this same frame; render it before the
		// surface tables are written so they hold the finished cube, not last frame's.
		RenderShippedSkyCube(_oceanHeap);
		WriteOceanTables(_oceanSurfaceStrip!, frame);
		WriteOceanTables(_oceanSurfaceList!, frame);
		WriteInlandWaterBlocks();
	}

	private void AllocateOceanTables(InlandPass pass)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanHeap!.GetCPUDescriptorHandleForHeapStart();
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			for (int frame = 0; frame < FrameCount; frame++)
			{
				int first = _oceanSlotCursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						if (_oceanSlotCursor >= OceanHeapSlots)
						{
							throw new InvalidOperationException($"shipped ocean surface: {OceanHeapSlots} descriptor slots are not enough");
						}
						_oceanSlotCursor++;
					}
				}
				pass.Tables[(frame, 0, p)] = first;
			}
		}
	}

	private void WriteOceanTables(InlandPass pass, int frame)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanHeap!.GetCPUDescriptorHandleForHeapStart();
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			if (!pass.Tables.TryGetValue((frame, 0, p), out int first))
			{
				continue;
			}
			int slot = first;
			foreach (FxoDescriptorRange range in parameter.Ranges)
			{
				for (uint i = 0; i < range.Count; i++)
				{
					string kind = RangeClass(range.Type);
					string? name = NameFor(pass.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
					WriteInlandDescriptor(Handle(start, increment, slot++), kind, name, frame, 0);
				}
			}
		}
	}
}








