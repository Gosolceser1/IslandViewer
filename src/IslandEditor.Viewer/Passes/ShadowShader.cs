using Vortice.Dxc;

namespace IslandEditor.Viewer.Passes;

/// <summary>The shadow pass' HLSL source and its DXC compile step (moved from ShadowPass.cs).</summary>
internal static class ShadowShader
{
	/// <summary>
	/// Depth-only vertex shader plus the prop cutout pixel shader. <b>ASCII only</b> - <c>Vortice.Dxc</c>
	/// sizes the source in characters, so one non-ASCII character truncates the HLSL by a byte
	/// (<c>Dx12Viewer.cs:39-45</c>, docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4).
	/// </summary>
	internal const string Source = """
		// b0: the shadow pass' own constants. The light view-projection is the same for every caster of
		// the frame; only a prop instance's world matrix changes per draw.
		cbuffer ShadowConstants : register(b0)
		{
			row_major float4x4 lightViewProjection; // dwords 0..15
			row_major float4x4 world;               // dwords 16..31
			float alphaRef;                         // dword 32
			// prop_simple_pbr.fx:278-289. positionYOS (data3.y) has no recovered producer, so it stays 0.
			// adaptTerrainHeight is the mode: 1 relative (functions_terrain.fxh:295-303), 5 absolute
			// (model_base.fxh:487-488, y = h + 0.01).
			float adaptTerrainHeight;
			float objectY;
			float heightRecX;
			float heightRecZ;
			float positionYOS;
		};

		// The .prp/.cfg diffuse, only read by the cutout variant (cAlphaRef, Dx12Viewer.cs:529-535).
		Texture2D diffuseTex : register(t0);
		// Coarse height. vsPropShadow (prop_simple_pbr.fx:285-289) calls AdaptPropToTerrainHeight,
		// the same function the colour pass uses (prop_simple_pbr.fx:118-124).
		Texture2D<float> terrainHeightTex : register(t1);
		SamplerState diffuseSampler : register(s0);
		SamplerState heightSampler : register(s1);

		// Terrain vertex layout, Dx12Viewer.Pipelines.cs:272-275 (POSITION, COLOR, TEXCOORD, NORMAL; 44 bytes).
		struct TerrainInput
		{
			float3 position : POSITION;
			float3 color : COLOR;
			float2 uv : TEXCOORD0;
			float3 normal : NORMAL;
		};

		// Prop vertex layout, Dx12Viewer.Pipelines.cs:421-429 (POSITION, NORMAL, TEXCOORD, TANGENT, BINORMAL; 56 bytes).
		struct PropInput
		{
			float3 position : POSITION;
			float3 normal : NORMAL;
			float2 uv : TEXCOORD0;
			float3 tangent : TANGENT;
			float3 bitangent : BINORMAL;
		};

		// Depth only: SV_Position.z is the ortho's own [0,1] depth (shadow.fx:456-457 maps light-space
		// z in [1,800] to [0,1]). The engine renormalises the written depth over the partition's
		// DepthRange (functions_shadow.fxh:389-394); the viewer writes the raw value instead, and the
		// receiver compares against the raw value too (docs/anno1800/ANNO1800-15-SHADOWS.md section 8.2).
		float4 TerrainShadowVS(TerrainInput input) : SV_Position
		{
			return mul(float4(input.position, 1.0f), lightViewProjection);
		}

		// The instance transform is T * R * S (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md section 7), exactly as PropVS applies
		// it before the view-projection (Dx12Viewer.cs:515-516). The UV must be interpolated to the
		// pixel shader for the cutout test; returning only SV_Position leaves input.uv undefined.
		struct PropShadowOutput
		{
			float4 position : SV_Position;
			float2 uv : TEXCOORD0;
		};

		PropShadowOutput PropShadowVS(PropInput input)
		{
			PropShadowOutput output;
			float4 worldPosition = mul(float4(input.position, 1.0f), world);
			// prop_simple_pbr.fx:285-289, AdaptPropToTerrainHeight (prop_simple_pbr.fx:118-124).
			// Mode 1 is AdjustToTerrainHeight (functions_terrain.fxh:295-303); mode 5 is
			// ABSOLUTE_TERRAIN_ADAPTION, y = h + 0.01 (model_base.fxh:487-488).
			if (adaptTerrainHeight > 0.5f)
			{
				float3 adjusted = worldPosition.xyz;
				adjusted.y += positionYOS;
				float2 texCoord = (adjusted.xz + 0.25f) * float2(heightRecX, heightRecZ);
				float h = terrainHeightTex.SampleLevel(heightSampler, texCoord, 0.0f);
				worldPosition.y = adaptTerrainHeight > 4.5f ? h + 0.01f : adjusted.y + (h - objectY);
			}
			output.position = mul(worldPosition, lightViewProjection);
			output.uv = input.uv;
			return output;
		}

		// Cutout casters. The engine's psPropShadow is a clip test plus DitheredClip and writes no
		// colour (prop_terrain.fx:721-745); this is the same test without the dither, at the cAlphaRef
		// threshold the main prop pass already uses (Dx12Viewer.cs:529-535). No render target is bound,
		// so the pixel shader must return void and declare no SV_Target - a float4/SV_Target shader
		// in a RenderTargetFormats=[] pipeline is rejected by the driver.
		void PropShadowPS(PropShadowOutput input)
		{
			if (diffuseTex.Sample(diffuseSampler, input.uv).a < alphaRef)
			{
				discard;
			}
		}
		""";

	internal static byte[] Compile(DxcShaderStage stage, string entryPoint)
	{
		// Guard: a non-ASCII character handed to DXC through this path truncates the source it parses,
		// which surfaces as a bogus error on an unrelated line (docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4). Same
		// check as the viewer's own shader compile.
		for (int i = 0; i < Source.Length; i++)
		{
			if (Source[i] > 127)
			{
				int line = 1;
				for (int j = 0; j < i; j++)
				{
					if (Source[j] == '\n')
					{
						line++;
					}
				}
				throw new InvalidOperationException($"Shadow.hlsl: non-ASCII character U+{(int)Source[i]:X4} at line {line} of the shader source; DXC shader literals must be ASCII (docs/anno1800/process/D3D12-RULES.md section 4)");
			}
		}
		DxcCompilerOptions options = new() { ShaderModel = DxcShaderModel.Model6_0 };
		using IDxcResult result = DxcCompiler.Compile(stage, Source, entryPoint, options, "Shadow.hlsl", null, null, []);
		if (!result.GetStatus().Success)
		{
			throw new InvalidOperationException($"DXC {stage}/{entryPoint}: {result.GetErrors()}");
		}
		return result.GetObjectBytecodeArray();
	}
}
