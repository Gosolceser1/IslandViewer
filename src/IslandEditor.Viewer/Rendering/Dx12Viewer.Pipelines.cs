using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Rendering;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>Pipeline state objects, root signature and DXC shader compilation.</summary>
public sealed partial class Dx12Viewer
{
	private void CreatePipeline()
	{
		string stage = "root-signature";
		try
		{
		_rootSignature = _device.CreateRootSignature(TerrainRootSignatureDescription());

		// The engine's shadow pass. It owns the map, its DSV/SRV heap and its depth-only pipelines;
		// the surface passes read the map through the terrain/prop signatures below.
		stage = "shadow-pass";
		ShadowPass shadowPass = CreateShadowPass();
		_shadowPass = shadowPass;
		stage = "root-signature";
		CreateShadowMapBindings(shadowPass);

		stage = "shaders";
		(byte[] terrainVs, byte[] terrainPs) = CompileTerrainShaders();

		stage = "terrain-pso";
		InputElementDescription[] terrainElements = TerrainInputElements();
		CreateTerrainPipelines(terrainVs, terrainPs, terrainElements);
		stage = "bake-pso";
		CreateBakePipeline(terrainVs, terrainElements);

		stage = "prop-root-signature";
		_props.RootSignature = _device.CreateRootSignature(PropRootSignatureDescription());

		stage = "prop-pso";
		CreatePropPipelines();

		// Distance clusters (Anno 1800): the pass's own root signatures and PSOs. Created here, with
		// the other PSOs, because a PSO cannot be created while the load's command list is recording
		// (the atlas upload in CreateDistanceClusters runs inside that batch). 117 is deferred and has
		// no such pass, so this never runs there.
		if (_renderPath.Game == GameId.Anno1800)
		{
			stage = "cluster-pso";
			CreateClusterPipelines();
		}

		// Bloom chain (default.pfx:1-41): its own root signature and six PSOs (see PostChain).
		stage = "post-root-signature";
		_post.CreateRootSignature(_device);

		stage = "post-pso";
		_post.CreatePipelines(_device);

		// Eye adaptation compute chain (eye_adaptation.fx:517-544): four PSOs for the three shipped
		// techniques plus the merged-histogram zero fill that replaces the shipped in-shader init
		// (see EyeMergeShaderSource). Each cs entry point declares exactly one SRV at t0 and one UAV
		// at u0 besides the shared cbuffer, so one.root signature with a 1-entry SRV table, a 1-entry
		// UAV table and a b0 CBV binds every dispatch without leftover descriptor types.
		stage = "eye-root-signature";
		_eye.CreateRootSignature(_device);

		stage = "eye-pso";
		_eye.CreatePipelines(_device);

		}
		catch (Exception ex)
		{
			throw new InvalidOperationException($"pipeline step '{stage}' failed: {ex.Message}", ex);
		}
	}

	private ShadowPass CreateShadowPass()
	{
		ShadowPass pass = new();
		pass.Initialize(_device);
		return pass;
	}

	private void CreateShadowMapBindings(ShadowPass shadowPass)
	{
		// The shadow map's R32_Float SRV at slot 6, which is the terrain table's t6. It is created
		// directly from the depth resource: CopyDescriptorsSimple from the shadow pass's own heap is
		// invalid (d3d12:654, a non-shader-visible source is CPU write-only). The water depth SRV moved
		// to slot 7 (CreateDepthSrv) so the two cannot alias.
		WriteShadowMapSrv(6, shadowPass.Map!);
		// Prop-side shadow block (b1): the light view-projection plus the bias, 20 dwords.
		// 512 B: shadow (0-19), tint (20-39), grit (40-47), cbScattering copy + camera/time (48-87).
		_props.SetShadowConstants(CreateUploadBuffer(512));
	}

	private static RootSignatureDescription1 TerrainRootSignatureDescription()
	{
		return new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				// b0: 60 dwords. 0..47 are the terrain/water camera block; 48..59 are the three
				// cbPerFrame values the sky scattering reads (constants.fxh:83/84/134), which the
				// engine keeps at +0x20/+0x30/+0x160 of its own block.
				new RootParameter1(new RootConstants(0, 0, 60), ShaderVisibility.All),
				// t0 tint, t1 albedo, t2 cliff, t3 colour-grading LUT, t4 blue noise, t5 baked terrain normal,
				// t6 RT_SHADOW_DEPTH (docs/anno1800/ANNO1800-15-SHADOWS.md), t7 is the water pass's scene-depth SRV
				// (its own root signature), t8 baked gloss (GlossHeight.r), t9/t10 the diffuse cubes,
				// t11/t12 the specular cubes, t13 cPrefilteredBRDF. The gloss must NOT use t7: the
				// water depth SRV lives there and sharing it overwrote the depth.
				// t0..t22: the camera/tint/shadow/cube block plus the per-pixel material map and the
				// material diffuse/normal/spec arrays (t14..t18), the per-material parameter table
				// (t19), the set's CliffNormalTexture (t20), its GritMap2 coverage (t21) and its
				// GritDiffuseTexture (t22).
				// t23/t24 (heap slots 24/25, after the tint CBV at 23): the engine's per-node normal pages
			// (terrain.fxh:857-884 cNodeNormalMap) as a residency array plus the page-cell indirection.
			new RootParameter1(new RootDescriptorTable1([
				// DESCRIPTORS_VOLATILE | DATA_VOLATILE: slot 7 in this range is the water pass's scene-depth
				// SRV, whose resource is the bound depth target (DEPTH_WRITE) while terrain and props draw
				// with this table; and slots the island does not use (e.g. t1 with no albedo atlas) are
				// never written. The terrain shader reads neither, so validation belongs at shader access,
				// not at bind (d3d12:538 on the depth buffer, d3d12:646 "descriptor not initialized").
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 23, 0, 0, 0, DescriptorRangeFlags.DescriptorsVolatile | DescriptorRangeFlags.DataVolatile),
				// DATA_VOLATILE: heap slots 27..29 are the terrain bake arrays (t26..t28), which are render
				// targets while the bake pass draws with this same table set. With the root signature 1.1
				// default (DATA_STATIC_WHILE_SET_AT_EXECUTE) the debug layer requires every descriptor in
				// the range to be readable at bind time (d3d12:538, 823 messages on moderate_d_14); the
				// bake shader never reads them, and DATA_VOLATILE moves the check to actual shader access.
				// heap slot 26 is not declared: the material height maps moved to the per-material table below.
				// (Register t25 now carries cWaterInfoMap, bound at heap slot 162, see the range below.)
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 23, 0, 24, DescriptorRangeFlags.DataVolatile),
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 26, 0, 27, DescriptorRangeFlags.DataVolatile),
				// t25: cWaterInfoMap for the terrain's shoreline wetness (terrain.fxh:1426, t25 in
				// Shaders/Terrain.hlsl). A range added to this parameter, not a new parameter, so it costs
				// NO root dword: the signature is at 64/64. It points at the water pass's own SRV for the
				// same texture (WaterPass.InfoSrvSlot 162, the first slot after the material-map array at
				// 34..161), which Dx12Viewer.UploadWaterInfos already writes every time it uploads the
				// grid - so there is exactly one descriptor for the island's WaterInfos and the two passes
				// cannot disagree about it. DATA_VOLATILE because the slot is empty when no water pass
				// exists (--no-water); the shader then reads cWaterInfoBound and never samples it.
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 25, 0, WaterPass.InfoSrvSlot, DescriptorRangeFlags.DescriptorsVolatile | DescriptorRangeFlags.DataVolatile),
				// space1 t0..t127: one texture per material map (map * 32 + id), heap slots MaterialMapSlot..+127.
				// DESCRIPTORS_VOLATILE: a material without a map leaves its slot unwritten (a null SRV removed the
				// device on this driver, ClearDescriptors), and its flag bit keeps the shader from reading it.
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, MaterialMapSlots, 0, 1, MaterialMapSlot, DescriptorRangeFlags.DescriptorsVolatile | DescriptorRangeFlags.DataVolatile)]), ShaderVisibility.Pixel), // t23..t24, t25, t26..t28, space1
				// b2: cbScattering, 28 dwords = 0x70 bytes (include/constants_scattering.fxh:18-33). A
				// root CBV rather than root constants because a root signature costs at most 64
				// DWORDs in total (D3D12_MAX_ROOT_COST) and the 60-dword camera block already uses
				// 60: 60 + 2 (root CBV) + 1 (table) = 63. Root parameter 2, so the SRV table above
				// stays parameter 1 for terrain and water.
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(2, 0), ShaderVisibility.All),
				// b3: the tint YCCtoRGB matrix / chroma / gamma / scale, read from the shipped
				// functions.fxh. A one-descriptor CBV table; root cost 60 + 1 + 2 + 1 = 64.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ConstantBufferView, 1, 3, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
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
				// s1: the colour-grading LUT is sampled with the engine's cLinearClampSampler
				// (posteffect_colorgrade.fx:48), so its volume must clamp rather than wrap.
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
					ShaderVisibility.Pixel,
					0),
				// s2: cAnisoMirrorSampler (constants.fxh:359, defines.fxh:38 MAX_ANISOTROPY 8) — the
				// sampler the engine reads the baked terrain arrays with (terrain.fxh:1060). Anisotropy
				// 8 is the shipped MAX_ANISOTROPY, not a quality choice.
				new StaticSamplerDescription(
					2,
					Filter.Anisotropic,
					TextureAddressMode.Mirror,
					TextureAddressMode.Mirror,
					TextureAddressMode.Mirror,
					0f,
					8,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s3: cLinearClampCmpSampler (constants.fxh:362 DEFINESAMPLER(... LINEAR, CLAMP,
				// LESS_EQUAL, s11)); the surface shaders compare the receiver depth against the map.
				new StaticSamplerDescription(
					3,
					Filter.ComparisonMinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.LessEqual,
					StaticBorderColor.OpaqueWhite,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s4: cAnisoWrapSampler, the sampler the bake reads the material diffuse/normal/spec
				// maps with (terrain_baking.fx:85-106). Anisotropic 8 is the shipped MAX_ANISOTROPY.
				new StaticSamplerDescription(
					4,
					Filter.Anisotropic,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					0f,
					8,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s5: cLinearMirrorSampler (constants.fxh:355 DEFINESAMPLER(cLinearMirrorSampler, LINEAR,
				// MIRROR, NEVER, s5)); the surface takes the bump height samples with it (terrain.fxh:1180-1183).
				new StaticSamplerDescription(
					5,
					Filter.MinMagMipLinear,
					TextureAddressMode.Mirror,
					TextureAddressMode.Mirror,
					TextureAddressMode.Mirror,
					0f,
					8,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
			]);
	}

	private static RootSignatureDescription1 PropRootSignatureDescription()
	{
		return new(
			RootSignatureFlags.AllowInputAssemblerInputLayout,
			[
				new RootParameter1(new RootConstants(0, 0, 56), ShaderVisibility.All),
				// t0: the instance's diffuse, then t9/t10: the Terrain effect's cPropTerrainDiffuseTex /
				// cPropTerrainNormalTex (prop_terrain.fx:120-134). One per-mesh run of three descriptors,
				// two ranges; the table base moves per draw, so the LUT cannot share it.
				new RootParameter1(new RootDescriptorTable1([
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 0, 0, 0, DescriptorRangeFlags.None),
					new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 9, 0, 1, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// t1: the colour-grading LUT (posteffect_colorgrade.fx:8 cLUTTexture0).
				// t13..t15: the specular cubes and BRDF LUT (was the LUT at t1, which PropPS never sampled
				// after the post tail moved to the combine pass).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 3, 13, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// t2: cBlueNoiseTex (posteffect_aa_bloom.fx:98).
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 2, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// t3: the .cfg MODEL material's cModelNormalTex. Its own table so the descriptor base
				// can move per draw, like the diffuse at t0.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 3, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// b1: the shadow block (light view-projection, map size, bias, depth range).
				new RootParameter1(RootParameterType.ConstantBufferView, new RootDescriptor1(1, 0), ShaderVisibility.All),
				// t4: RT_SHADOW_DEPTH. One descriptor at the shadow slot of _props.SrvHeap.
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 1, 4, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
				// t5 coarse height, t6/t7 diffuse cubes. One table (root cost 1). 56 + 6 tables + 2
				// (the shadow CBV) = 64, the root-signature limit.
				// t5 height, t6/t7 irradiance cubes, t8 the island tint atlas (prop_terrain.fx:564-568),
			// then t11 GritMap2 coverage and t12 the set's grit diffuse (BlendTerrainGrit).
			new RootParameter1(new RootDescriptorTable1([
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 4, 5, 0, 0, DescriptorRangeFlags.None),
				new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 2, 11, 0, 4, DescriptorRangeFlags.None)]), ShaderVisibility.All),
			],
			[
				new StaticSamplerDescription(
					0,
					Filter.Anisotropic,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					TextureAddressMode.Wrap,
					0f,
					8,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s1: clamp sampler for the colour-grading LUT (posteffect_colorgrade.fx:48) and for the
				// prop vertex shader's height sample (functions_terrain.fxh:223 cLinearClampSampler).
				// Visibility All so the vertex shader can sample it.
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
				// s3: cLinearClampCmpSampler (constants.fxh:362), shared with the terrain pass.
				new StaticSamplerDescription(
					3,
					Filter.ComparisonMinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.LessEqual,
					StaticBorderColor.OpaqueWhite,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
			]);
	}

	private (byte[] Vertex, byte[] Pixel) CompileTerrainShaders()
	{
		byte[] terrainVs = CompileTerrainShader(DxcShaderStage.Vertex, "VSMain");
		byte[] terrainPs = CompileTerrainShader(DxcShaderStage.Pixel, "PSMain");
		return (terrainVs, terrainPs);
	}

	private static InputElementDescription[] TerrainInputElements()
	{
		InputElementDescription[] terrainElements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
			new InputElementDescription("COLOR", 0, Format.R32G32B32_Float, 12, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
			new InputElementDescription("NORMAL", 0, Format.R32G32B32_Float, 32, 0),
			// The shipped .tmc tangent (COLOR(2), terrain.fxh:486; NuggetVertexCodec). The engine builds
			// its tangent frame from it (terrain.fxh:561-572), which the bump / self-shadow / parallax /
			// cliff-normal blocks then use instead of an inferred frame.
			new InputElementDescription("TANGENT", 0, Format.R32G32B32_Float, 44, 0),
		];
		return terrainElements;
	}

	private void CreateTerrainPipelines(byte[] terrainVs, byte[] terrainPs, InputElementDescription[] terrainElements)
	{
		GraphicsPipelineStateDescription terrainDescription = new()
		{
			RootSignature = _rootSignature,
			VertexShader = terrainVs,
			PixelShader = terrainPs,
			BlendState = BlendDescription.Opaque,
			// terrain.fxh:1984 sbTerrain (TerrainDefault block 0) sets no CullMode, so the engine default applies: CCW =
			// back faces culled (ShippedPipelines default Cull 3 -> CullMode.Back). The viewer drew CullNone, which showed
			// the terrain's underside - and the mirrored reflection camera sees exactly that underside.
			RasterizerState = new RasterizerDescription(CullMode.Back, FillMode.Solid),
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(terrainElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R16G16B16A16_Float],
			DepthStencilFormat = FrameDepthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, _msaaSamples), 0),
			SampleMask = uint.MaxValue,
		};
		_terrainPipeline = _device.CreateGraphicsPipelineState(terrainDescription);
		// The planar reflection target is single-sampled whatever the scene's MSAA setting is (the
		// engine's 774/775 carry no sample count in the recorded blocks) and owns its own depth buffer,
		// so the mirrored terrain render always needs its own PSO: single-sampled, and declaring the
		// reflection target's DSV format rather than the frame depth's (ReflectionPass.DepthFormat).
		// It is created even at 1x MSAA - the reflection pass falls back to it unconditionally
		// (Dx12Viewer.Reflection.cs:134), and the frame PSO's format would not match that DSV.
		{
			GraphicsPipelineStateDescription reflectionDescription = terrainDescription;
			reflectionDescription.SampleDescription = new SampleDescription(1, 0);
			// terrain.fxh:2033 TerrainReflectionSimple/Detailed block 0 = sbTerrainReflectionCW: CullMode = CW. The mirror
			// (det -1) flips the winding, so the engine culls the other face: the terrain's underside never reaches the map.
			reflectionDescription.RasterizerState = new RasterizerDescription(CullMode.Front, FillMode.Solid);
			reflectionDescription.DepthStencilFormat = ReflectionPass.DepthFormat;
			_reflectionTerrainPipeline = _device.CreateGraphicsPipelineState(reflectionDescription);
		}
		terrainDescription.PixelShader = terrainPs;
		terrainDescription.SampleDescription = new SampleDescription((uint)Math.Max(1, _msaaSamples), 0);
	}

	private void CreateBakePipeline(byte[] terrainVs, InputElementDescription[] terrainElements)
	{
		_bakePipeline = _device.CreateGraphicsPipelineState(new GraphicsPipelineStateDescription
		{
			RootSignature = _rootSignature,
			VertexShader = terrainVs,
			PixelShader = CompileTerrainShader(DxcShaderStage.Pixel, "PSBake"),
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.None,
			InputLayout = new InputLayoutDescription(terrainElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = BakeFormats,
			DepthStencilFormat = Format.Unknown,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		});
	}

	private static string PropPixelSource()
	{
		// Diagnostic only (ISLAND_PROP_DEBUG=1): tag which prop lighting term exceeds 16 linear units.
		string propSource = ViewerSwitches.PropDebug
			? PropShaderSource
				.Replace("float3 litColor = baseColor * (1.0f - metallic) * shade;", "float3 litColor = baseColor * (1.0f - metallic) * shade; float3 dbgShade = litColor; float3 dbgSun = 0; float3 dbgEnv = 0;")
				.Replace("litColor += (F * propRadiance) * ((PI / 4.0f) * D * Vis * propNdotL);", "dbgSun = (F * propRadiance) * ((PI / 4.0f) * D * Vis * propNdotL); litColor += dbgSun;")
				.Replace("litColor += prefiltered * (specularF0 * ambientShare.rgb * specOcclusion * envBrdf.x + envBrdf.y);", "dbgEnv = prefiltered * (specularF0 * ambientShare.rgb * specOcclusion * envBrdf.x + envBrdf.y); litColor += dbgEnv;")
			: PropShaderSource;
		if (propSource != PropShaderSource)
		{
			propSource = propSource.Replace("litColor = litColor * extinction + inscattering;", "litColor = litColor * extinction + inscattering; if (max(max(dbgSun.r, dbgSun.g), dbgSun.b) > 16.0f || max(max(dbgEnv.r, dbgEnv.g), dbgEnv.b) > 16.0f || max(max(dbgShade.r, dbgShade.g), dbgShade.b) > 16.0f) { return float4(float3(max(dbgSun.r,0) > 16.0f, max(dbgEnv.r,0) > 16.0f, max(dbgShade.r,0) > 16.0f) * 0.2f, 1.0f); }");
			Console.WriteLine("diag     ISLAND_PROP_DEBUG=1: prop pixels whose sun/env/shade term exceeds 16 are drawn red/green/blue (diagnostic, not a render)");
		}
		return propSource;
	}

	private static InputElementDescription[] PropInputElements()
	{
		InputElementDescription[] propElements =
		[
			new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
			new InputElementDescription("NORMAL", 0, Format.R32G32B32_Float, 12, 0),
			new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
			// The .rdm G4b/B4b semantics (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.4). Needed for the normal-map
			// tangent frame; zero when the mesh does not carry them.
			new InputElementDescription("TANGENT", 0, Format.R32G32B32_Float, 32, 0),
			new InputElementDescription("BINORMAL", 0, Format.R32G32B32_Float, 44, 0),
			// COLOR(0).x of a Plant mesh (the foliage mask, prop_plant.fx:351), -1 otherwise.
			new InputElementDescription("COLOR", 0, Format.R32_Float, 56, 0),
		];
		return propElements;
	}

	private void CreatePropPipelines()
	{
		byte[] propVs = CompileShader(DxcShaderStage.Vertex, "PropVS", PropShaderSource, "Prop.hlsl");
		string propSource = PropPixelSource();
		byte[] propPs = CompileShader(DxcShaderStage.Pixel, "PropPS", propSource, "Prop.hlsl");
		InputElementDescription[] propElements = PropInputElements();
		GraphicsPipelineStateDescription propDescription = new()
		{
			RootSignature = _props.RootSignature,
			VertexShader = propVs,
			PixelShader = propPs,
			BlendState = BlendDescription.Opaque,
			// model_common.fxh:21-22/:678 CullMode = MODEL_CULL_MODE (CCW): back faces culled, the same D3D9->D3D12
			// mapping ShippedPipelines applies to the shipped effects (cull 3 -> CullMode.Back). DOUBLE_SIDED materials
			// use PipelineTwoSided below (no cull).
			RasterizerState = new RasterizerDescription(CullMode.Back, FillMode.Solid),
			DepthStencilState = DepthStencilDescription.Default,
			InputLayout = new InputLayoutDescription(propElements),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = [Format.R16G16B16A16_Float],
			DepthStencilFormat = FrameDepthFormat,
			SampleDescription = new SampleDescription((uint)Math.Max(1, _msaaSamples), 0),
			SampleMask = uint.MaxValue,
		};
		_props.Pipeline = _device.CreateGraphicsPipelineState(propDescription);
		propDescription.RasterizerState = RasterizerDescription.CullNone;
		_props.PipelineTwoSided = _device.CreateGraphicsPipelineState(propDescription);

		// model_footer.fxh:473-482, the WATER_CUTOUT_ENABLED state block: the model writes
		// WATER_CUTOUT_STENCIL_REF (1800 bit 1) where it passes the depth test; the ocean's NOT_EQUAL
		// test on that bit (water_ocean.fx:1228-1239) then leaves the water off the marked pixels.
		WaterStencil waterCutout = WaterStencil.For(_renderPath.Game);
		DepthStencilDescription waterCutoutDepth = DepthStencilDescription.Default;
		DepthStencilOperationDescription waterCutoutFace = new()
		{
			StencilFailOp = StencilOperation.Keep,
			StencilDepthFailOp = StencilOperation.Keep,
			StencilPassOp = StencilOperation.Replace,
			StencilFunc = ComparisonFunction.Always,
		};
		waterCutoutDepth.StencilEnable = true;
		waterCutoutDepth.StencilReadMask = (byte)waterCutout.OceanCutoutRef;
		waterCutoutDepth.StencilWriteMask = (byte)waterCutout.OceanCutoutRef;
		waterCutoutDepth.FrontFace = waterCutoutFace;
		waterCutoutDepth.BackFace = waterCutoutFace;
		propDescription.DepthStencilState = waterCutoutDepth;
		propDescription.RasterizerState = new RasterizerDescription(CullMode.Back, FillMode.Solid);
		_props.PipelineWaterCutout = _device.CreateGraphicsPipelineState(propDescription);
		propDescription.RasterizerState = RasterizerDescription.CullNone;
		_props.PipelineWaterCutoutTwoSided = _device.CreateGraphicsPipelineState(propDescription);
		Log.Info("prop.watercutout", $"prop water cut-out: WATER_CUTOUT_ENABLED materials draw with the model pre-pass stencil state (StencilEnable, StencilFunc ALWAYS, StencilPass REPLACE, fail/zfail KEEP, read/write mask {waterCutout.OceanCutoutRef}, per-draw ref {waterCutout.OceanCutoutRef}; model_footer.fxh:473-482) so the ocean's NotEqual {waterCutout.OceanCutoutRef} test skips them");

		// prop_decal.fx:317-334: PREMULT_ALPHA_BLEND_STATES (defines.fxh:266-271), ZWriteEnable FALSE.
		propDescription.PixelShader = CompileShader(DxcShaderStage.Pixel, "PropPS", "#define PROP_DECAL\n" + propSource, "Prop.hlsl");
		propDescription.BlendState = new BlendDescription(Blend.One, Blend.InverseSourceAlpha, Blend.InverseDestinationAlpha, Blend.One);
		DepthStencilDescription decalDepth = DepthStencilDescription.Default;
		decalDepth.DepthWriteMask = DepthWriteMask.Zero;
		// The .cfg terrain decal keeps this state without the water gate: the engine bakes that geometry
		// into the terrain (TerrainBakeDecal) and never runs it through prop_decal.fx.
		propDescription.DepthStencilState = decalDepth;
		_props.PipelineTerrainDecal = _device.CreateGraphicsPipelineState(propDescription);
		// sbProp's "Test water stencil bit" (:321-328): StencilFunc EQUAL, StencilRef/Mask
		// WATER_STENCIL_REF. The bit is per game (1800 4, 117 8) and the reference is per draw.
		WaterStencil decalStencil = WaterStencil.For(_renderPath.Game);
		DepthStencilOperationDescription decalFace = new()
		{
			StencilFailOp = StencilOperation.Keep,
			StencilDepthFailOp = StencilOperation.Keep,
			StencilPassOp = StencilOperation.Keep,
			StencilFunc = ComparisonFunction.Equal,
		};
		decalDepth.StencilEnable = true;
		decalDepth.StencilReadMask = (byte)decalStencil.WaterRef;
		decalDepth.StencilWriteMask = (byte)decalStencil.WaterRef;
		decalDepth.FrontFace = decalFace;
		decalDepth.BackFace = decalFace;
		propDescription.DepthStencilState = decalDepth;
		_props.PipelineDecal = _device.CreateGraphicsPipelineState(propDescription);
		Log.Info("prop.decal", $"prop decal: drawn after the water with the shipped blend, depth bias and depth read-only state, and the shipped water-stencil test (StencilEnable, StencilFunc EQUAL, StencilRef/Mask WATER_STENCIL_REF {decalStencil.WaterRef}, fail/zfail/pass KEEP, ZWriteEnable FALSE, prop_decal.fx:317-334) against the bit the ocean (ref {decalStencil.OceanRef}, write mask {decalStencil.WaterRef}) and the inland water (ref {decalStencil.SurfaceRef}, write mask {decalStencil.WaterRef}) write; the FFT and physical wave height are still absent, so cAlignOnWater places the decal at sea level 0, and the shading is the shared prop path rather than the shipped psProp");
		Log.Omission("prop.cfgDecal", "cfg decal: Terrain decals use the shipped grid, per-vertex terrain height, terrain normal frame and blend, but the shading is the shared prop path rather than psPbrDefault, parallax, wetness, terrain tint and DETAIL scatter are not applied, and Terrain-Baked, Vehicle and Projected decals are not drawn");
	}

	private static byte[] CompileShader(DxcShaderStage stage, string entryPoint)
	{
		return CompileShader(stage, entryPoint, ShaderSource, "Terrain.hlsl");
	}

	/// <summary>
	/// The terrain source with this island's surface-model defines in front of it (currently only the
	/// Arctic block). The water entry points keep the undefined source: the Arctic model is a terrain
	/// surface, and water_ocean.fx has no such branch.
	/// </summary>
	private string TerrainShaderSource => _variant.Defines + ShaderSource;

	private byte[] CompileTerrainShader(DxcShaderStage stage, string entryPoint)
	{
		return CompileShader(stage, entryPoint, TerrainShaderSource, "Terrain.hlsl");
	}

	internal static byte[] CompileShader(DxcShaderStage stage, string entryPoint, string source, string name)
	{
		// Guard: handing a non-ASCII character to DXC through this path truncates the source it parses,
		// which surfaces as a bogus error on an unrelated line (docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4). Fail on
		// the character that actually caused it instead.
		for (int i = 0; i < source.Length; i++)
		{
			if (source[i] > 127)
			{
				int line = 1;
				for (int j = 0; j < i; j++)
				{
					if (source[j] == '\n')
					{
						line++;
					}
				}
				throw new InvalidOperationException($"{name}: non-ASCII character U+{(int)source[i]:X4} at line {line} of the shader source; DXC shader literals must be ASCII (docs/anno1800/process/D3D12-RULES.md section 4)");
			}
		}
		long started = System.Diagnostics.Stopwatch.GetTimestamp();
		DxcShaderModel model = DxcShaderModel.Model6_0;
		byte[] bytecode = ShaderBytecodeCache.GetOrCompile(stage.ToString(), entryPoint, model.ToString(), name, source, () =>
		{
			DxcCompilerOptions options = new() { ShaderModel = model };
			using IDxcResult result = DxcCompiler.Compile(stage, source, entryPoint, options, name, null, null, []);
			if (!result.GetStatus().Success)
			{
				string errors = result.GetErrors();
				throw new InvalidOperationException($"DXC {stage}/{entryPoint}: {errors}");
			}
			return result.GetObjectBytecodeArray();
		});
		Interlocked.Add(ref _shaderCompileTicks, System.Diagnostics.Stopwatch.GetTimestamp() - started);
		return bytecode;
	}

	private static long _shaderCompileTicks;

	/// <summary>Total DXC time this process has spent, all passes (a timing metric only).</summary>
	internal static double ShaderCompileMilliseconds => Interlocked.Read(ref _shaderCompileTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
}
