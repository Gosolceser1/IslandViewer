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
	/// Creates the shadow map, its views, the root signature and the depth-only pipelines.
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
		try
		{
			CreateRootSignature(device);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"ShadowPass.CreateRootSignature failed: {ex.Message}", ex);
		}
		try
		{
			CreatePipelines(device);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"ShadowPass.CreatePipelines failed: {ex.Message}", ex);
		}

		Console.WriteLine("shadow   map format: RT_SHADOW_DEPTH = D32_FLOAT_S8X24_UINT (CONFIRMED 2026-11-28, docs/anno1800/ANNO1800-15-SHADOWS.md §7.3); the stencil plane carries the shipped CutOutShadow mark/clear");
		Console.WriteLine("RenderOmission  shadow partitions: 1 of the engine's 1-4 screen-space partitions (division {0,1,0,1} = 0x14550f3d0); no split distance, no dithered overlap (docs/anno1800/engine/ENGINE-SHADOWS.md section 8.2)");
		Console.WriteLine("RenderOmission  shadow projection: fitted to the drawn geometry's light-space AABB, not to the visible-pixel AABB of csReduceLightBounds (shadow.fx:246-390) (docs/anno1800/engine/ENGINE-SHADOWS.md section 8.2)");
		Console.WriteLine("shadow   caster clip: cutout at cAlphaRef (Plant: cShadowAlphaRef, prop_plant.fx:860-866). DitheredClip (prop_terrain.fx:735-745, prop_plant.fx:840-857) only clips when the instance alpha < 1 or during LOD fade; every shipped instance Color.a is 1 (docs/anno1800/island/PROP-MODELS.md:466) and a still frame has no fade, so it is a no-op here");
		// Both the ortho depth (fixed 1..800 range) and the engine's LinearStep(DepthRange, depthLS) are
		// linear increasing maps of light-space z, so caster/receiver comparisons agree; DepthBias()
		// rescales zBias by range/799. Only the float precision differs.
		Console.WriteLine("RenderOmission  shadow depth precision: the ortho's [0,1] depth over the fixed 1..800 range is stored instead of LinearStep(DepthRange, depthLS) (functions_shadow.fxh:389-394); the comparison is equivalent (both linear in light-space z, bias rescaled by DepthBias), only the precision of the tighter engine range is not reproduced");
		Console.WriteLine("shadow   caster state: terrain casters take the shipped TerrainShadow state block (sbTerrainShadow) once the island's terrain effect is loaded (UseEngineTerrainCasterState); props keep CullNone until their effects' shadow blocks are wired");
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

	private void CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 description = new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				// b0: the shadow pass' own block. The engine keeps it in cbShadow, register(b3)
				// (constants_shadow.fxh:16-31); the viewer's surface root signatures are already at 63 of
				// the 64 DWORDs D3D12_MAX_ROOT_COST allows (Dx12Viewer.Pipelines.cs), so this pass owns
				// its own block rather than sharing theirs.
				new RootParameter1(new RootConstants(0, 0, RootConstantDwords), ShaderVisibility.All),
				// t0: the prop cutout map, one descriptor per draw like the main prop pass
				// (Dx12Viewer.Pipelines.cs).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// t1: coarse height, sampled by PropShadowVS (prop_simple_pbr.fx:285-289).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 1, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.All),
			],
			[
				// s0: the prop diffuse sampler, identical to the main prop signature's s0
				// (Dx12Viewer.Pipelines.cs). Static samplers cost no root DWORDs.
				new StaticSamplerDescription(
					0,
					Filter.MinMagMipLinear,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s1: cLinearClampSampler, the height sample (functions_terrain.fxh:223). Visibility All
				// so the vertex shader can use it.
				new StaticSamplerDescription(
					1,
					Filter.MinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.All,
					0),
			]);
		_rootSignature = device.CreateRootSignature(description);
	}

	private void CreatePipelines(ID3D12Device device)
	{
		byte[] terrainVs = ShadowShader.Compile(DxcShaderStage.Vertex, "TerrainShadowVS");
		byte[] propVs = ShadowShader.Compile(DxcShaderStage.Vertex, "PropShadowVS");

		InputElementDescription[] terrainElements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
			new InputElementDescription("COLOR", 0, Format.R32G32B32_Float, 12, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
			new InputElementDescription("NORMAL", 0, Format.R32G32B32_Float, 32, 0),
			// The shipped .tmc tangent (TerrainVertex.Stride = 56). The shadow shader does not read it;
			// it is declared so the layout matches the buffer the depth pass is handed.
			new InputElementDescription("TANGENT", 0, Format.R32G32B32_Float, 44, 0),
		];
		GraphicsPipelineStateDescription terrainDescription = new()
		{
			RootSignature = _rootSignature,
			VertexShader = terrainVs,
			// No pixel shader: the map is written depth-only. The engine switches the colour write off
			// for the same reason (prop_terrain.fx:774-778 sbPropShadow ColorWriteEnable = 0x0).
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(terrainElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [],
			DepthStencilFormat = MapFormat,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		_terrainDescription = terrainDescription;
		_pipelineDevice = device;
		try
		{
			_terrainPipeline = device.CreateGraphicsPipelineState(terrainDescription);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"terrain shadow PSO failed: {ex.Message}", ex);
		}

		InputElementDescription[] propElements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
			new InputElementDescription("NORMAL", 0, Format.R32G32B32_Float, 12, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
			new InputElementDescription("TANGENT", 0, Format.R32G32B32_Float, 32, 0),
			new InputElementDescription("BINORMAL", 0, Format.R32G32B32_Float, 44, 0),
		];
		GraphicsPipelineStateDescription propDescription = new()
		{
			RootSignature = _rootSignature,
			VertexShader = propVs,
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(propElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [],
			DepthStencilFormat = MapFormat,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		try
		{
			_propPipeline = device.CreateGraphicsPipelineState(propDescription);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"prop shadow PSO failed: {ex.Message}", ex);
		}

		// The cutout variant: same state, plus the void pixel shader that discards below cAlphaRef.
		byte[] propCutoutPs = ShadowShader.Compile(DxcShaderStage.Pixel, "PropShadowPS");
		GraphicsPipelineStateDescription cutoutDescription = new()
		{
			RootSignature = _rootSignature,
			VertexShader = propVs,
			PixelShader = propCutoutPs,
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(propElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [],
			DepthStencilFormat = MapFormat,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		try
		{
			_propCutoutPipeline = device.CreateGraphicsPipelineState(cutoutDescription);
		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"prop cutout shadow PSO failed: {ex.Message}", ex);
		}
	}

	private GraphicsPipelineStateDescription? _terrainDescription;
	private ID3D12Device? _pipelineDevice;

	/// <summary>
	/// Rebuilds the terrain caster pipeline with the shipped terrain effect's <c>TerrainShadow</c> state block
	/// (<c>sbTerrainShadow</c>, terrain.fxh: CullMode CCW, ZFunc LESS_EQUAL, Z write, no colour) as the engine's shadow pass
	/// <c>sub_141c39400</c> draws the terrain with technique 3 <c>TerrainShadow</c>.
	/// </summary>
	internal void UseEngineTerrainCasterState(CullMode cull, ComparisonFunction depthFunc, bool depthWrite, string source)
	{
		if (_terrainDescription is not { } description || _pipelineDevice == null)
		{
			return;
		}
		description.RasterizerState = new RasterizerDescription(cull, FillMode.Solid);
		DepthStencilDescription depth = DepthStencilDescription.Default;
		depth.DepthFunc = depthFunc;
		depth.DepthWriteMask = depthWrite ? DepthWriteMask.All : DepthWriteMask.Zero;
		description.DepthStencilState = depth;
		ID3D12PipelineState rebuilt = _pipelineDevice.CreateGraphicsPipelineState(description);
		_terrainPipeline?.Dispose();
		_terrainPipeline = rebuilt;
		Console.WriteLine($"shadow   terrain casters: {source} -> cull {cull}, depth {depthFunc}, write {depthWrite}");
	}
}
