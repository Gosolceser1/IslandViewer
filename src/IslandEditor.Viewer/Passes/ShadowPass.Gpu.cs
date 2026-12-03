using System.Numerics;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>GPU resources of the shadow pass: shadow map, DSV/SRV heaps, root signature, PSOs.</summary>
public sealed partial class ShadowPass
{
	/// <summary>
	/// Creates the shadow map and its views (the casters are the shipped shadow techniques).
	/// Prints the deliberate deviations from the engine as <c>RenderOmission</c> lines.
	/// </summary>
	public void Initialize(ID3D12Device device)
	{
		ArgumentNullException.ThrowIfNull(device);
		if (IsInitialized)
		{
			throw new InvalidOperationException("ShadowPass.Initialize was already called");
		}

		try
		{
			CreateResources(device);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"ShadowPass.CreateResources failed: {ex.Message}", ex);
		}
		Console.WriteLine("shadow   map format: RT_SHADOW_DEPTH = D32_FLOAT_S8X24_UINT (CONFIRMED 2026-11-28, docs/anno1800/ANNO1800-15-SHADOWS.md §7.3); the stencil plane carries the shipped CutOutShadow mark/clear");
		Console.WriteLine("RenderOmission  shadow partitions: 1 of the engine's 1-4 screen-space partitions (division {0,1,0,1} = 0x14550f3d0); no split distance, no dithered overlap (docs/anno1800/engine/ENGINE-SHADOWS.md section 8.2)");
		Console.WriteLine("RenderOmission  shadow projection: fitted to the drawn geometry's light-space AABB, not to the visible-pixel AABB of csReduceLightBounds (shadow.fx:246-390) (docs/anno1800/engine/ENGINE-SHADOWS.md section 8.2)");
		// Both the ortho depth (fixed 1..800 range) and the engine's LinearStep(DepthRange, depthLS) are
		// linear increasing maps of light-space z, so caster/receiver comparisons agree; DepthBias()
		// rescales zBias by range/799. Only the float precision differs.
		Console.WriteLine("RenderOmission  shadow depth precision: the ortho's [0,1] depth over the fixed 1..800 range is stored instead of LinearStep(DepthRange, depthLS) (functions_shadow.fxh:389-394); the comparison is equivalent (both linear in light-space z, bias rescaled by DepthBias), only the precision of the tighter engine range is not reproduced");
		Console.WriteLine("shadow   casters: the shipped TerrainShadow, CutOutShadow, PlantShadow, PropShadow and GrassShadow techniques (Dx12Viewer.ShippedTerrainShadow, Dx12Viewer.Cutout)");
	}

	private void CreateResources(ID3D12Device device)
	{
		// Same creation path as the viewer's own depth buffer (Dx12Viewer.cs), at the shadow
		// map's size instead of the frame's.
		ResourceDescription description = ResourceDescription.Texture2D(MapResourceFormat, (uint)MapSize, (uint)MapSize, 1, 1, flags: ResourceFlags.AllowDepthStencil);
		_map = device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			// Created in its resting state (sampled), the state EndPass leaves it in every frame:
			// the terrain/prop tables that hold its SRV are bound before the first shadow pass, and a
			// map created in DEPTH_WRITE made the debug layer flag those binds and the first clear
			// (d3d12:538/527, "assumed at first use"). BeginPass transitions it to DEPTH_WRITE.
			ResourceStates.PixelShaderResource,
			new ClearValue(MapFormat, 1f, 0));
		_mapState = ResourceStates.PixelShaderResource;

		_dsvHeap = DescriptorHeapFactory.Create(device, DescriptorHeapType.DepthStencilView, 1, DescriptorHeapFlags.None);
		DepthStencilViewDescription dsv = new()
		{
			Format = MapFormat,
			ViewDimension = Vortice.Direct3D12.DepthStencilViewDimension.Texture2D,
			Texture2D = new Texture2DDepthStencilView
			{
				MipSlice = 0,
			},
		};
		device.CreateDepthStencilView(_map, dsv, _dsvHeap.GetCPUDescriptorHandleForHeapStart());

		// CPU-only staging heap: the descriptor is never bound from here. The viewer creates its own
		// R32_Float view from Map in its shader-visible heap instead of copying (a CopyDescriptorsSimple
		// source must not be a non-shader-visible heap, d3d12:654).
		_srvHeap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.None);
		// The typeless depth resource is read through an R32_Float view; the comparison sampler does the
		// depth test itself (cLinearClampCmpSampler, constants.fxh:362).
		ShaderResourceViewDescription srv = new()
		{
			Format = Format.R32_Float_X8X24_Typeless,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768, // D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING
			Texture2D = new Texture2DShaderResourceView
			{
				MipLevels = 1,
				MostDetailedMip = 0,
				PlaneSlice = 0,
				ResourceMinLODClamp = 0f,
			},
		};
		device.CreateSrvNoted(_map, srv, _srvHeap.GetCPUDescriptorHandleForHeapStart());
		_dsvCpu = _dsvHeap.GetCPUDescriptorHandleForHeapStart();
	}
}
