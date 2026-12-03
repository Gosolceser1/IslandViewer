using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The small-wave half of the ocean's FFT chain that does not need the FFT: the shipped
/// <c>OceanGradients</c> technique (<c>csOceanGradients</c>) turns the two engine wave volumes
/// (<c>cSmallWaveDisplacementMapXZ</c> / <c>_Y</c>, 512x512x48 BC6H, already uploaded at
/// <see cref="WaterPass.WaveXZSrvSlot"/> / <see cref="WaterPass.WaveYSrvSlot"/>) into
/// <c>cSmallWaveGradientMap</c> — the gradient + folding term the surface reads at PS t13
/// (<c>water_ocean.fx:1044-1052</c>).
///
/// <para>
/// This is the engine's own compute shader, dispatched as the engine dispatches it: one thread per
/// texel over a 512x512 target with <c>FFT_GRADIENTS_THREAD_GROUPS</c> = 16 (the variant's own local
/// define), so 32x32 groups. The gradient map is sampled by the surface at LOD 0..4
/// (<c>SAMPLETEXTURE2D_UPSCALED</c>); this pass writes level 0 only and reports that the engine's mip
/// chain (<c>generate_mips.fx</c>) is not run, so distant sampling clamps to level 0.
/// </para>
///
/// <para>
/// The other two FFT-fed inputs stay neutrals: <c>cLargeWaveDisplacementMap</c> and
/// <c>cLargeWaveGradientMap</c> need the radix FFT chain, whose per-dispatch schedule is not decoded
/// (see <c>work/water/fresh/ocean-fft-chain-plan.md</c>).
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>One created compute pass: its root signature, PSO and the technique it came from.</summary>
	private sealed class OceanGradientPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
	}

	/// <summary><c>FFT_MAP_SIZE</c> of the variant: the gradient target's edge, one thread per texel.</summary>
	private int OceanGradientEdge;

	/// <summary><c>FFT_GRADIENTS_THREAD_GROUPS</c> of the variant: the compute block edge.</summary>
	private int OceanGradientGroup;

	/// <summary>CBV cbOceanFFT + SRV t0/t1 + UAV u0, per frame.</summary>
	private const int OceanGradientSlotsPerFrame = 4;

	private OceanGradientPass? _oceanGradients;
	private ID3D12Resource? _oceanSmallGradient;
	private ID3D12DescriptorHeap? _oceanGradientHeap;
	private bool _oceanGradientsReady;
	private bool _oceanGradientsReported;

	/// <summary>
	/// Creates the <c>OceanGradients</c> pass and its 512x512 RGBA16F target once the wave volumes
	/// exist (called from <see cref="CreateEngineOcean"/> with the same document, after the
	/// cbOceanFFT block the dispatch reads).
	/// </summary>
	private void CreateOceanSmallWaveGradients(FxoDocument document, FxoEffectFile effect, string path)
	{
		if (_water == null || _oceanWaterBlocks == null)
		{
			return;
		}
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == "OceanGradients");
		FxoPass? pass = technique is { Passes.Count: > 0 } ? technique.Passes[0] : null;
		byte[]? dxbc = pass == null ? null : effect.Find(pass.ComputeShader)?.Dxbc;
		if (technique == null || pass == null || dxbc == null)
		{
			Log.NotFound("NF-OCEAN-GRADIENTS", "ocean.gradients.technique",
				$"engine ocean: the shipped effect has no usable OceanGradients technique ({technique?.Name ?? "missing"}/{pass?.ComputeShader ?? "no entry"}), so cSmallWaveGradientMap stays a labelled neutral and the sea keeps no small-wave normal detail");
			return;
		}
		// The map edge is the variant's OUT_WIDTH define; the group edge is the shader's own numthreads.
		if (FxoLocalInt(document, "OUT_WIDTH") is not int edge || DxbcShader.ReadThreadGroup(dxbc) is not { } group)
		{
			Log.NotFound("NF-OCEAN-GRADIENTS", "ocean.gradients.size",
				$"engine ocean: {Path.GetFileName(path)} has no OUT_WIDTH define or {pass.ComputeShader} no dcl_thread_group; cSmallWaveGradientMap stays a labelled neutral");
			return;
		}
		(OceanGradientEdge, OceanGradientGroup) = (edge, group.X);
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription
		{
			RootSignature = root,
			ComputeShader = dxbc,
		});
		ResourceDescription target = ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)OceanGradientEdge, (uint)OceanGradientEdge, 1, (ushort)Math.Max(1, OceanMipLevels));
		// A D3D12 texture is only a UAV when it was created with ALLOW_UNORDERED_ACCESS: without the flag
		// the UAV descriptor creation is an invalid call (observed: the device is removed with
		// DXGI_ERROR_INVALID_CALL at the next GetDeviceRemovedReason).
		target.Flags = ResourceFlags.AllowUnorderedAccess;
		_oceanSmallGradient = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			target,
			ResourceStates.CopyDest,
			null);
		_oceanSmallGradient.Name = "cSmallWaveGradientMap";
		// The codebase's upload rule: create in COPY_DEST and transition on the load list rather than
		// creating the target already in a shader-resource state.
		SubmitCopy(list => list.ResourceBarrierTransition(_oceanSmallGradient, ResourceStates.CopyDest, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource));
		_oceanGradientHeap = CreateShaderVisibleSrvHeap(OceanGradientSlotsPerFrame * FrameCount);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanGradientHeap.GetCPUDescriptorHandleForHeapStart();
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int baseSlot = frame * OceanGradientSlotsPerFrame;
			// p0: cbOceanFFT for this frame (the same block the surface draws with).
			_device.CreateConstantBufferView(
				new ConstantBufferViewDescription(_oceanWaterBlocks.GPUVirtualAddress + (ulong)(frame * EngineOceanWaterBlockBytes), 256),
				Handle(start, increment, baseSlot));
			// p1: the two shipped small-wave volumes, sampled at z = cWaveTime by the shader.
			if (!_water.RecreateSrv(WaterPass.WaveXZSrvSlot, Handle(start, increment, baseSlot + 1))
				|| !_water.RecreateSrv(WaterPass.WaveYSrvSlot, Handle(start, increment, baseSlot + 2)))
			{
				Log.NotFound("NF-OCEAN-GRADIENTS", "ocean.gradients.volumes",
					"engine ocean: the water pass holds no cSmallWaveDisplacementMapXZ/_Y view, so OceanGradients cannot run; cSmallWaveGradientMap stays a labelled neutral and the sea keeps no small-wave normal detail");
				root.Dispose();
				pipeline.Dispose();
				_oceanSmallGradient.Dispose();
				_oceanSmallGradient = null;
				return;
			}
			// p2: the gradient target (u0).
			_device.CreateUnorderedAccessView(_oceanSmallGradient, null, new UnorderedAccessViewDescription
			{
				Format = Format.R16G16B16A16_Float,
				ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Texture2D,
				Texture2D = new Texture2DUnorderedAccessView { MipSlice = 0, PlaneSlice = 0 },
			}, Handle(start, increment, baseSlot + 3));
		}
		EngineOceanGradientsVariant = Path.GetFileName(path);
		NoteEngineOcean($"OceanGradients variant ``{Path.GetFileName(path)}``: {string.Join(' ', document.LocalDefines)}");
		_oceanGradients = new OceanGradientPass { Root = root, Pipeline = pipeline, Technique = technique };
		_oceanGradientsReady = true;
		Console.WriteLine($"engine ocean: cSmallWaveGradientMap <- OceanGradients ({pass.ComputeShader}), {OceanGradientEdge}x{OceanGradientEdge} R16G16B16A16_Float, {OceanGradientEdge / OceanGradientGroup}x{OceanGradientEdge / OceanGradientGroup} groups of {OceanGradientGroup}x{OceanGradientGroup} (FFT_GRADIENTS_THREAD_GROUPS); inputs cSmallWaveDisplacementMapXZ/_Y at z = cWaveTime, cbOceanFFT for cGridLen/cWaveTime");
	}

	/// <summary>The dispatch itself: one thread per texel, 32x32 groups, before the surface draw.</summary>
	private void DispatchOceanSmallWaveGradients()
	{
		if (!_oceanGradientsReady || _oceanGradients == null || _oceanGradientHeap == null || _oceanSmallGradient == null)
		{
			return;
		}
		int frame = _frameIndex;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanGradientHeap.GetGPUDescriptorHandleForHeapStart();
		int baseSlot = frame * OceanGradientSlotsPerFrame;
		_commandList.ResourceBarrierTransition(_oceanSmallGradient, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource, ResourceStates.UnorderedAccess);
		_commandList.SetDescriptorHeaps(_oceanGradientHeap);
		_commandList.SetComputeRootSignature(_oceanGradients.Root);
		_commandList.SetComputeRootDescriptorTable(0, Offset(heap, increment, baseSlot));
		_commandList.SetComputeRootDescriptorTable(1, Offset(heap, increment, baseSlot + 1));
		_commandList.SetComputeRootDescriptorTable(2, Offset(heap, increment, baseSlot + 3));
		_commandList.SetPipelineState(_oceanGradients.Pipeline);
		_commandList.Dispatch((uint)(OceanGradientEdge / OceanGradientGroup), (uint)(OceanGradientEdge / OceanGradientGroup), 1);
		_commandList.ResourceBarrierTransition(_oceanSmallGradient, ResourceStates.UnorderedAccess, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
		if (!_oceanGradientsReported)
		{
			_oceanGradientsReported = true;
			Console.WriteLine($"engine ocean: OceanGradients dispatched {OceanGradientEdge / OceanGradientGroup}x{OceanGradientEdge / OceanGradientGroup} groups, {OceanGradientEdge}x{OceanGradientEdge} texel(s), frame {frame}");
		}
	}

	private void DisposeOceanSmallWaveGradients()
	{
		_oceanGradients?.Pipeline.Dispose();
		_oceanGradients?.Root.Dispose();
		_oceanGradients = null;
		_oceanSmallGradient?.Dispose();
		_oceanSmallGradient = null;
		_oceanGradientHeap = null;
		_oceanGradientsReady = false;
	}
}
