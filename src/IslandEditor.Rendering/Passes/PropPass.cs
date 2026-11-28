using Vortice.Direct3D12;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// The prop pass's GPU state: root signature, the two pipelines, the shader-visible SRV heap, the
/// descriptor slots of the per-frame tables in it and the b1 shadow constant buffer. The viewer still
/// creates and fills these (they need other viewer state); this class holds them and binds the
/// per-frame root tables in <see cref="BindFrame"/>. Per-draw binds stay with the caller.
/// </summary>
internal sealed class PropPass : IDisposable
{
	// Prop pass: one draw per instance, the instance's T*R*S matrix in root constants.
	public ID3D12RootSignature? RootSignature { get; set; }
	public ID3D12PipelineState? Pipeline { get; set; }
	public ID3D12PipelineState? PipelineTwoSided { get; set; }

	/// <summary>
	/// <c>WATER_CUTOUT_ENABLED</c> material state (<c>model_footer.fxh:473-482</c>): the same draw as
	/// <see cref="Pipeline"/>, plus a stencil write of <c>WATER_CUTOUT_STENCIL_REF</c> (Always/Replace,
	/// fail/zfail Keep). The ocean's NotEqual test then skips those pixels.
	/// </summary>
	public ID3D12PipelineState? PipelineWaterCutout { get; set; }

	/// <inheritdoc cref="PipelineWaterCutout"/>
	public ID3D12PipelineState? PipelineWaterCutoutTwoSided { get; set; }

	/// <summary>
	/// The Decal effect's state (<c>prop_decal.fx:317-334</c>): pre-multiplied blend, depth read only, and
	/// the water-stencil test (<c>EQUAL</c>, ref/mask <c>WATER_STENCIL_REF</c> = 4, all operations
	/// <c>KEEP</c>). Only the pixels the water passes marked with that bit are drawn.
	/// </summary>
	public ID3D12PipelineState? PipelineDecal { get; set; }

	/// <summary>
	/// The <c>.cfg</c> terrain decal's state: the same blend and depth bias as
	/// <see cref="PipelineDecal"/> without the water-stencil test. The engine bakes a <c>.cfg</c> DECAL
	/// grid into the terrain (<c>TerrainBakeDecal</c>) and never runs it through <c>prop_decal.fx</c>, so
	/// the water bit must not reject a decal the terrain carries.
	/// </summary>
	public ID3D12PipelineState? PipelineTerrainDecal { get; set; }
	public ID3D12DescriptorHeap? SrvHeap { get; set; }

	/// <summary>Prop shadow constants (b1): the same 20 dwords the terrain shader reads from cbScattering's tail.</summary>
	public ID3D12Resource? ShadowConstants { get; private set; }
	public ulong ShadowConstantsGpu { get; private set; }

	/// <summary>Descriptor slot of the shadow map in <see cref="SrvHeap"/> (last slot).</summary>
	public int ShadowDescriptor { get; set; } = -1;
	public int HeightDescriptor { get; set; } = -1;
	public int LutDescriptor { get; set; } = -1;
	public int NoiseDescriptor { get; set; } = -1;

	/// <summary>Takes ownership of the b1 upload buffer and records its GPU address.</summary>
	public void SetShadowConstants(ID3D12Resource buffer)
	{
		ShadowConstants = buffer;
		ShadowConstantsGpu = buffer.GPUVirtualAddress;
	}

	/// <summary>
	/// Binds the root signature, the heap and the per-frame tables (b1, t4 shadow, t1 LUT, t2 noise,
	/// height). Returns the heap's GPU start and the descriptor increment for the per-draw tables.
	/// The caller has checked that <see cref="RootSignature"/> and <see cref="SrvHeap"/> exist and has
	/// written the shadow constants.
	/// </summary>
	public GpuDescriptorHandle BindFrame(ID3D12GraphicsCommandList commandList, ID3D12Device device, out uint increment)
	{
		commandList.SetGraphicsRootSignature(RootSignature!);
		commandList.SetDescriptorHeaps(SrvHeap!);

		increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpuBase = SrvHeap!.GetGPUDescriptorHandleForHeapStart();
		// Shadow block (b1) and map (t4): per-frame, not per-draw.
		commandList.SetGraphicsRootConstantBufferView(5, ShadowConstantsGpu);
		GpuDescriptorHandle shadowGpu = gpuBase;
		shadowGpu.Ptr += (ulong)(increment * (uint)Math.Max(0, ShadowDescriptor));
		commandList.SetGraphicsRootDescriptorTable(6, shadowGpu);
		// Root parameter 2 is the LUT table (t1) and 3 is cBlueNoiseTex (t2); both stay the same for
		// every prop draw, only the diffuse table (t0) moves.
		GpuDescriptorHandle specGpu = gpuBase;
		specGpu.Ptr += (ulong)(increment * (uint)Math.Max(0, HeightDescriptor + 6));
		commandList.SetGraphicsRootDescriptorTable(2, specGpu);
		GpuDescriptorHandle noiseGpu = gpuBase;
		noiseGpu.Ptr += (ulong)(increment * (uint)Math.Max(0, NoiseDescriptor));
		commandList.SetGraphicsRootDescriptorTable(3, noiseGpu);
		if (HeightDescriptor >= 0)
		{
			GpuDescriptorHandle heightGpu = gpuBase;
			heightGpu.Ptr += (ulong)(increment * (uint)HeightDescriptor);
			commandList.SetGraphicsRootDescriptorTable(7, heightGpu);
		}
		return gpuBase;
	}

	public void Dispose()
	{
		Pipeline?.Dispose();
		PipelineTwoSided?.Dispose();
		PipelineWaterCutout?.Dispose();
		PipelineWaterCutoutTwoSided?.Dispose();
		PipelineDecal?.Dispose();
		PipelineTerrainDecal?.Dispose();
		RootSignature?.Dispose();
		SrvHeap?.Dispose();
		ShadowConstants?.Dispose();
		Pipeline = null;
		PipelineTwoSided = null;
		PipelineWaterCutout = null;
		PipelineWaterCutoutTwoSided = null;
		PipelineDecal = null;
		PipelineTerrainDecal = null;
		RootSignature = null;
		SrvHeap = null;
		ShadowConstants = null;
	}
}