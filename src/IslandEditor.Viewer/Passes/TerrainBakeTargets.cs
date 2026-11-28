using System.Runtime.InteropServices;
using Vortice;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The GPU side of the terrain bake: the two slice arrays the bake writes, the R16_UINT indirection grid
/// the terrain shader reads (<c>t26</c>/<c>t27</c>/<c>t28</c>), its per-frame upload buffers and the two
/// render-target descriptors reused for every slice. The caller decides what to bake
/// (<see cref="TerrainBakePool"/>) and draws the terrain between <see cref="BeginBake"/> and
/// <see cref="EndBake"/>.
/// </summary>
internal sealed class TerrainBakeTargets : IDisposable
{
	public const int AlbedoSrvSlot = 27;
	public const int NormalSrvSlot = 28;
	public const int IndirectionSrvSlot = 29;

	/// <summary>Mip-0-only views of the two arrays, read by the mip pass while levels 1+ are render targets.</summary>
	public const int AlbedoLevel0SrvSlot = 31;
	public const int NormalLevel0SrvSlot = 32;

	/// <summary>
	/// The engine's baked diffuse/normal arrays are 512^2 with 3 levels (512/256/128): the descriptor's
	/// mip field (desc+0x18, low 10 bits) is 3 for the 512^2 arrays and FUN_141ebc8b0 sums 1 + 1/4 + 1/16
	/// into the 425,984 B slice set (docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md section 1.3).
	/// </summary>
	private const int EngineBakeMips = 3;

	/// <summary>
	/// The shipped psGenerateMip (terrain_baking.fx:679-684, pass TerrainGenerateMip,
	/// docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) point-samples LOD 0 for every level, with no filter. A point
	/// sample at the centre of level-m texel x lands on LOD 0 texel x*2^m + 2^(m-1).
	/// </summary>
	private const string MipSource = @"
Texture2DArray<float4> srcAlbedo : register(t0);
Texture2DArray<float4> srcNormal : register(t1);
cbuffer MipConstants : register(b0) { uint cSlice; uint cShift; };
struct MipOut { float4 albedo : SV_Target0; float4 normal : SV_Target1; };
float4 VSMip(uint id : SV_VertexID) : SV_Position
{
	float2 uv = float2((id << 1) & 2, id & 2);
	return float4(uv * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), 0.0f, 1.0f);
}
MipOut PSMip(float4 position : SV_Position)
{
	int2 src = (int2(position.xy) << cShift) + (1 << (cShift - 1u));
	MipOut o;
	o.albedo = srcAlbedo.Load(int4(src, cSlice, 0));
	o.normal = srcNormal.Load(int4(src, cSlice, 0));
	return o;
}
";

	/// <summary>Engine bake target id 6, read as R8G8B8A8_UNORM (INFERRED; see Dx12Viewer.BakeFormats).</summary>
	private const Format SliceFormat = Format.R8G8B8A8_UNorm;

	/// <summary>D3D12 texture-copy row pitch alignment (D3D12_TEXTURE_DATA_PITCH_ALIGNMENT).</summary>
	private const int RowPitchAlignment = 256;

	/// <summary>Bytes per indirection cell (R16_UINT).</summary>
	private const int CellBytes = 2;

	private static readonly Color4 Empty = new(0f, 0f, 0f, 0f);

	private readonly ID3D12Device _device;
	private readonly ID3D12Resource _albedo;
	private readonly ID3D12Resource _normal;
	private readonly ID3D12Resource _indirection;
	private readonly ID3D12Resource?[] _uploads;
	private readonly ID3D12DescriptorHeap? _rtvHeap;
	private readonly int _edge;
	private readonly int _cellsX;
	private readonly int _cellsZ;
	private readonly int _rowPitch;
	private readonly int _mips;
	private readonly ID3D12RootSignature? _mipRoot;
	private readonly ID3D12PipelineState? _mipPipeline;
	private readonly ID3D12DescriptorHeap _srvHeap;

	/// <summary>
	/// Creates the arrays and views. With <paramref name="slices"/> = 0 only 1-slice placeholders and an
	/// all-zero indirection are bound, so the shader runs its per-pixel fallback everywhere.
	/// </summary>
	public TerrainBakeTargets(ID3D12Device device, ID3D12DescriptorHeap srvHeap, int edge, int slices, int cellsX, int cellsZ, int frameCount)
	{
		_device = device;
		_edge = edge;
		_cellsX = cellsX;
		_cellsZ = cellsZ;
		_rowPitch = (cellsX * CellBytes + RowPitchAlignment - 1) & ~(RowPitchAlignment - 1);
		_srvHeap = srvHeap;
		// The engine's level count, never more than the slice edge allows.
		_mips = slices > 0 ? Math.Min(EngineBakeMips, System.Numerics.BitOperations.Log2((uint)Math.Max(1, edge)) + 1) : 1;
		_albedo = CreateSliceArray(slices);
		_normal = CreateSliceArray(slices);
		if (slices == 0)
		{
			Placeholders.Register(_albedo, "terrain-bake-albedo", "no bake slices; the shader runs its per-pixel path");
			Placeholders.Register(_normal, "terrain-bake-normal", "no bake slices; the shader runs its per-pixel path");
		}
		_indirection = device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16_UInt, (uint)cellsX, (uint)cellsZ, 1, 1), ResourceStates.PixelShaderResource, null);
		WriteSrvs(srvHeap, slices);
		_uploads = new ID3D12Resource?[frameCount];
		if (slices == 0)
		{
			return;
		}
		for (int i = 0; i < frameCount; i++)
		{
			_uploads[i] = GpuUpload.CreateBuffer(device, (ulong)(_rowPitch * cellsZ));
		}
		_rtvHeap = device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, 2, DescriptorHeapFlags.None, 0));
		if (_mips > 1)
		{
			_mipRoot = device.CreateRootSignature(new RootSignatureDescription1(RootSignatureFlags.None,
			[
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				new RootParameter1(new RootConstants(0, 0, 2), ShaderVisibility.Pixel),
			]));
			_mipPipeline = device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
			{
				RootSignature = _mipRoot,
				VertexShader = Dx12Viewer.CompileShader(Vortice.Dxc.DxcShaderStage.Vertex, "VSMip", MipSource, "TerrainBakeMip.hlsl"),
				PixelShader = Dx12Viewer.CompileShader(Vortice.Dxc.DxcShaderStage.Pixel, "PSMip", MipSource, "TerrainBakeMip.hlsl"),
				BlendState = BlendDescription.Opaque,
				RasterizerState = RasterizerDescription.CullNone,
				DepthStencilState = DepthStencilDescription.None,
				PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
				RenderTargetFormats = [SliceFormat, SliceFormat],
				DepthStencilFormat = Format.Unknown,
				SampleDescription = new SampleDescription(1, 0),
				SampleMask = uint.MaxValue,
			});
		}
		Console.WriteLine(_mips > 1
			? $"bake     {_mips} mip level(s) per slice ({edge}..{edge >> (_mips - 1)}), the engine's count (desc+0x18 = 3 for 512^2, ENGINE-TERRAIN-BAKE-ARRAYS.md 1.3), filled like psGenerateMip (terrain_baking.fx:679-684, point sample of LOD 0); the surface samples them with cAnisoMirrorSampler (terrain.fxh:1060)"
			: $"RenderOmission  terrain bake: slice edge {edge} allows no mip level below it; the surface reads level 0 only");
	}

	/// <summary>
	/// Fills levels 1.. of the baked <paramref name="slots"/> from level 0, the way the engine's
	/// TerrainGenerateMip pass follows a node bake. The arrays must be in PixelShaderResource; level 0
	/// stays readable while the other levels of those slots are render targets for this pass.
	/// </summary>
	public void GenerateMips(ID3D12GraphicsCommandList commandList, IReadOnlyList<int> slots)
	{
		if (_mipPipeline == null || slots.Count == 0)
		{
			return;
		}
		var toTarget = new List<ResourceBarrier>();
		var toShader = new List<ResourceBarrier>();
		foreach (int slot in slots)
		{
			for (int level = 1; level < _mips; level++)
			{
				uint sub = (uint)(slot * _mips + level);
				foreach (ID3D12Resource array in new[] { _albedo, _normal })
				{
					toTarget.Add(ResourceBarrier.BarrierTransition(array, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget, sub));
					toShader.Add(ResourceBarrier.BarrierTransition(array, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource, sub));
				}
			}
		}
		commandList.ResourceBarrier(toTarget.ToArray());
		commandList.SetPipelineState(_mipPipeline);
		commandList.SetGraphicsRootSignature(_mipRoot);
		commandList.SetDescriptorHeaps(_srvHeap);
		GpuDescriptorHandle table = _srvHeap.GetGPUDescriptorHandleForHeapStart();
		table.Ptr += (ulong)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * AlbedoLevel0SrvSlot);
		commandList.SetGraphicsRootDescriptorTable(0, table);
		commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		CpuDescriptorHandle rtv0 = _rtvHeap!.GetCPUDescriptorHandleForHeapStart();
		CpuDescriptorHandle rtv1 = rtv0;
		rtv1.Ptr += (nuint)_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		foreach (int slot in slots)
		{
			for (int level = 1; level < _mips; level++)
			{
				int edge = Math.Max(1, _edge >> level);
				RenderTargetViewDescription view = new()
				{
					Format = SliceFormat,
					ViewDimension = RenderTargetViewDimension.Texture2DArray,
					Texture2DArray = new Texture2DArrayRenderTargetView { MipSlice = (uint)level, FirstArraySlice = (uint)slot, ArraySize = 1 },
				};
				_device.CreateRenderTargetView(_albedo, view, rtv0);
				_device.CreateRenderTargetView(_normal, view, rtv1);
				commandList.OMSetRenderTargets([rtv0, rtv1], null);
				commandList.RSSetViewport(new Viewport(0, 0, edge, edge, 0f, 1f));
				commandList.RSSetScissorRects([new RawRect(0, 0, edge, edge)]);
				commandList.SetGraphicsRoot32BitConstants(1, [(uint)slot, (uint)level], 0);
				commandList.DrawInstanced(3, 1, 0, 0);
			}
		}
		commandList.ResourceBarrier(toShader.ToArray());
	}

	/// <summary>Arrays to render-target state, viewport and scissor to one slice.</summary>
	public void BeginBake(ID3D12GraphicsCommandList commandList)
	{
		commandList.ResourceBarrierTransition(_albedo, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
		commandList.ResourceBarrierTransition(_normal, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
		commandList.RSSetViewport(new Viewport(0, 0, _edge, _edge, 0f, 1f));
		commandList.RSSetScissorRects([new RawRect(0, 0, _edge, _edge)]);
	}

	/// <summary>
	/// Binds slice <paramref name="slot"/> of both arrays as the two render targets and clears them. RTV
	/// descriptors are copied into the list at OMSetRenderTargets, so the two heap entries are reused.
	/// </summary>
	public void BindSlice(ID3D12GraphicsCommandList commandList, int slot)
	{
		CpuDescriptorHandle rtv0 = _rtvHeap!.GetCPUDescriptorHandleForHeapStart();
		CpuDescriptorHandle rtv1 = rtv0;
		rtv1.Ptr += (nuint)_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		RenderTargetViewDescription view = new()
		{
			Format = SliceFormat,
			ViewDimension = RenderTargetViewDimension.Texture2DArray,
			Texture2DArray = new Texture2DArrayRenderTargetView { MipSlice = 0, FirstArraySlice = (uint)slot, ArraySize = 1 },
		};
		_device.CreateRenderTargetView(_albedo, view, rtv0);
		_device.CreateRenderTargetView(_normal, view, rtv1);
		commandList.OMSetRenderTargets([rtv0, rtv1], null);
		commandList.ClearRenderTargetView(rtv0, Empty);
		commandList.ClearRenderTargetView(rtv1, Empty);
	}

	/// <summary>Arrays back to the state the terrain shader samples them in.</summary>
	public void EndBake(ID3D12GraphicsCommandList commandList)
	{
		commandList.ResourceBarrierTransition(_albedo, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource);
		commandList.ResourceBarrierTransition(_normal, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource);
	}

	/// <summary>Copies this frame's indirection grid into the texture, through this frame's upload buffer.</summary>
	public void UploadIndirection(ID3D12GraphicsCommandList commandList, ushort[] cells, int frameIndex)
	{
		ID3D12Resource upload = _uploads[frameIndex]!;
		Span<byte> mapped = upload.Map<byte>(0, _rowPitch * _cellsZ);
		for (int z = 0; z < _cellsZ; z++)
		{
			MemoryMarshal.AsBytes(cells.AsSpan(z * _cellsX, _cellsX)).CopyTo(mapped.Slice(z * _rowPitch));
		}
		upload.Unmap(0, null);
		commandList.ResourceBarrierTransition(_indirection, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
		var footprint = new PlacedSubresourceFootPrint
		{
			Offset = 0,
			Footprint = new SubresourceFootPrint(Format.R16_UInt, (uint)_cellsX, (uint)_cellsZ, 1, (uint)_rowPitch),
		};
		commandList.CopyTextureRegion(new TextureCopyLocation(_indirection, 0), 0, 0, 0, new TextureCopyLocation(upload, footprint), null);
		commandList.ResourceBarrierTransition(_indirection, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
	}

	private ID3D12Resource CreateSliceArray(int slices)
	{
		ResourceDescription description = ResourceDescription.Texture2D(SliceFormat, (uint)Math.Max(1, _edge), (uint)Math.Max(1, _edge),
			(ushort)Math.Max(1, slices), (ushort)_mips, 1, 0, slices > 0 ? ResourceFlags.AllowRenderTarget : ResourceFlags.None);
		// The slices are cleared to Empty in BindSlice; passing the same value lets the driver use its
		// fast clear (d3d12:820 "did not pass any clear value", 196 per frame on moderate_d_14). A
		// clear value is only valid on a render-target resource, so the 0-slice placeholder has none.
		return _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.PixelShaderResource,
			slices > 0 ? new ClearValue(SliceFormat, Empty) : null);
	}

	private void WriteSrvs(ID3D12DescriptorHeap srvHeap, int slices)
	{
		var arrayView = new ShaderResourceViewDescription
		{
			Format = SliceFormat,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DArray,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Texture2DArray = new Texture2DArrayShaderResourceView { MipLevels = (uint)_mips, ArraySize = (uint)Math.Max(1, slices) },
		};
		_device.CreateSrvNoted(_albedo, arrayView, HeapSlot(srvHeap, AlbedoSrvSlot));
		_device.CreateSrvNoted(_normal, arrayView, HeapSlot(srvHeap, NormalSrvSlot));
		var levelZero = arrayView;
		levelZero.Texture2DArray = new Texture2DArrayShaderResourceView { MostDetailedMip = 0, MipLevels = 1, ArraySize = (uint)Math.Max(1, slices) };
		_device.CreateSrvNoted(_albedo, levelZero, HeapSlot(srvHeap, AlbedoLevel0SrvSlot));
		_device.CreateSrvNoted(_normal, levelZero, HeapSlot(srvHeap, NormalLevel0SrvSlot));
		_device.CreateSrvNoted(_indirection, null, HeapSlot(srvHeap, IndirectionSrvSlot));
	}

	private CpuDescriptorHandle HeapSlot(ID3D12DescriptorHeap heap, int slot)
	{
		CpuDescriptorHandle handle = heap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * slot);
		return handle;
	}

	public void Dispose()
	{
		_albedo.Dispose();
		_normal.Dispose();
		_indirection.Dispose();
		foreach (ID3D12Resource? upload in _uploads)
		{
			upload?.Dispose();
		}
		_rtvHeap?.Dispose();
		_mipPipeline?.Dispose();
		_mipRoot?.Dispose();
	}
}
