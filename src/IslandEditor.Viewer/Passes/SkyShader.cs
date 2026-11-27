using Vortice.Dxc;

namespace IslandEditor.Viewer.Passes;

/// <summary>The sky pass's HLSL (<c>fx/sky.fx</c> and its includes) and its DXC compile.</summary>
internal static class SkyShader
{
	/// <summary>
	/// The subset of the engine's per-frame blocks the sky reads, in the shipped declaration order:
	/// <c>cbCamera</c> (<c>constants.fxh:215</c> <c>cCamPosition</c>, <c>:226</c> <c>cMtxViewProj</c>,
	/// <c>:231</c> <c>cMtxViewProjInv</c>) and <c>cbPerFrame</c> (<c>constants.fxh:83</c>
	/// <c>cTimeOfDay</c>, <c>:84</c> <c>cDayNight</c>, <c>:85-86</c> <c>cMtxSkyRotDay</c> /
	/// <c>cMtxSkyRotNight</c>, <c>:87</c> <c>cSkyCloudDensity</c>, <c>:134</c>
	/// <c>cLgtDirectionUncapped</c>). The viewer keeps them in one block because its root signature
	/// has one <c>b0</c>; the engine spreads them over <c>cbPerFrame</c> and <c>cbCamera</c>.
	/// <b>ASCII only</b> - <c>Vortice.Dxc</c> marshals the source as UTF-8 but sizes it in characters,
	/// so a non-ASCII character truncates the HLSL (Dx12Viewer.cs:39-45, docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4).
	/// </summary>
	internal const string Source = """
		cbuffer SkyFrame : register(b0)
		{
			row_major float4x4 cMtxViewProj;      // constants.fxh:226
			row_major float4x4 cMtxViewProjInv;   // constants.fxh:231
			float4 cCamPosition;                  // constants.fxh:215
			float4 cDayNight;                     // constants.fxh:84
			float4 cTimeOfDay;                    // constants.fxh:83
			float4 cLgtDirectionUncapped;         // constants.fxh:134
			row_major float4x4 cMtxSkyRotDay;     // constants.fxh:85
			row_major float4x4 cMtxSkyRotNight;   // constants.fxh:86
			// x = cSkyCloudDensity (constants.fxh:87), y = a cCloudBoxSparse is bound,
			// z = a cCloudBoxDense is bound, w = a cSkyBoxNight is bound. The three flags exist only
			// so that a texture this build did not find is never sampled; each is 1 whenever the
			// shipped texture resolved, and the maths below is then the shipped maths unchanged.
			float4 cSkyParams;
		};

		// include/constants_scattering.fxh:18-33, register(b2), 0x70 bytes: declaration order and
		// packing are the shipped ones (each float3 shares its 16-byte register with the float after it).
		cbuffer Scattering : register(b2)
		{
			float3 cScatteringZenithColor;
			float  cScatteringRelativeCameraHeight;
			float3 cScatteringHorizonColor;
			float  cScatteringCameraHeightFactor;
			float3 cScatteringHorizonFalloff;
			float  cScatteringIntensity;
			float3 cScatteringSunColor;
			float  cScatteringSunCosOuterAngle;
			float3 cScatteringSunFalloff;
			float  cScatteringSunFactor;
			float3 cScatteringDistanceFalloff;
			float  cScatteringStart;
			float  cScatteringFactor;
		};

		// constants.fxh:287-289. The engine binds these three by name (0x141da35c0 resolves
		// "cCloudBoxSparse" at 0x1451ffcc0 and "cCloudBoxDense" at 0x1451ffda8 out of the effect's
		// own parameter list); this root signature gives them registers t0/t1/t2 in the shipped
		// declaration order.
		TextureCube cCloudBoxSparse : register(t0);
		TextureCube cCloudBoxDense : register(t1);
		TextureCube cSkyBoxNight : register(t2);
		// The engine samples all three with cLinearClampSampler (functions_sky.fxh:38-39/58).
		SamplerState cLinearClampSampler : register(s0);

		// sky.fx:22-26 SkyVertex: float3 position plus one pad float.
		struct SkyInput
		{
			float3 position : POSITION;
			float padding : TEXCOORD0;
		};

		struct SkyOutput
		{
			float4 position : SV_Position;
			float3 positionOs : TEXCOORD0;
			float3 viewDirection : TEXCOORD1;
		};

		// include/functions.fxh:27-30 AbsPow = pow(abs(x), e).
		float AbsPow(float f, float e) { return pow(abs(f), e); }
		float3 AbsPow(float3 f, float3 e) { return pow(abs(f), e); }

		// include/constants_scattering.fxh:12-13: the whole gradient is pulled down with the camera
		// height so the sky horizon lines up with the water horizon, which stops at a finite distance.
		float3 SkyOptimizationFactor()
		{
			return float3(0.0f, cCamPosition.y * 0.0008f, 0.0f);
		}

		// include/functions.fxh:107-109 GammaToLinear(float4): rgb = pow(abs(rgb), 2.2), alpha kept.
		float4 GammaToLinear(float4 x) { return float4(pow(abs(x.rgb), 2.2f), x.a); }

		// include/functions.fxh:956-964 BlendLayer.
		float BlendLayer(float diffuseAlpha, float coverage, float sharpness)
		{
			return saturate(sharpness * (saturate(diffuseAlpha) - 1.0f) + (sharpness + 1.0f) * coverage);
		}

		// include/functions_sky.fxh:34-42 ComputeCloudBoxColor.
		float4 ComputeCloudBoxColor(float3 texCoords)
		{
			float3 texCoordsDay = mul(cMtxSkyRotDay, float4(texCoords, 1.0f)).xyz;

			float4 cloudBoxColorSparse = GammaToLinear(cCloudBoxSparse.Sample(cLinearClampSampler, texCoordsDay));

			// The dense box has no shipped texture at all: <CloudBoxDensePath> is empty in all 82
			// shipped local ambient documents (the single non-empty value points at a test_data asset
			// that is not in the retail archives), so when it is not bound its sample is the sparse
			// one. That is a viewer substitution, reported as a RenderOmission: the weight
			// saturate((cSkyCloudDensity - 0.5) * 2) (:41) is exactly 0 for the climates whose
			// <SkyCloudDensity> is <= 0.5 (Moderate_01 0.44), and non-zero for the 10 shipped
			// documents that ship 1.0, where what the engine binds to cCloudBoxDense is UNKNOWN.
			float4 cloudBoxColorDense = cloudBoxColorSparse;
			if (cSkyParams.z > 0.5f)
			{
				cloudBoxColorDense = GammaToLinear(cCloudBoxDense.Sample(cLinearClampSampler, texCoordsDay));
			}

			return lerp(cloudBoxColorSparse, cloudBoxColorDense, saturate((cSkyParams.x - 0.5f) * 2.0f));
		}

		// include/functions_sky.fxh:5-21 ApplyCloudIllumination, verbatim.
		void ApplyCloudIllumination(in float3 viewDirWS, inout float4 cloudColor)
		{
			// Use sun/moon scattering color to illuminate the clouds depending on their "thickness" (= alpha)
			float viewDotLight = dot(viewDirWS, -cLgtDirectionUncapped.xyz);

			float cloudIlluminationFront = AbsPow(((-viewDotLight + 1.0f) * 0.5f), 0.3f) * cloudColor.a * 0.5f * AbsPow(cDayNight.x, 4.0f);
			float cloudIlluminationBack = AbsPow(saturate(viewDotLight), 16.0f) * AbsPow(saturate(0.86f - cloudColor.a), 1.6f) * 10.0f;

			float cloudIllumination = saturate(cloudIlluminationFront + cloudIlluminationBack);

			float3 illuminationColor = normalize(cScatteringSunColor) * 10.0f;

			cloudColor.rgb = lerp(cloudColor.rgb, cloudColor.rgb * illuminationColor, cloudIllumination);
		}

		// include/functions_sky.fxh:25-30 DarkenCloudsAtNight, verbatim.
		void DarkenCloudsAtNight(inout float4 cloudColor)
		{
			cloudColor.rgb *= AbsPow((1.0f - cDayNight.y * 0.8f), 2.5f);
		}

		// include/functions_sky.fxh:46-63 ComputeSkyBoxColor. This is the no-LOD overload: psSkyBox
		// samples with the plain SAMPLETEXTURECUBE path (:38-39/58), not the mip-explicit one.
		float4 ComputeSkyBoxColor(float3 texCoords)
		{
			float4 cloudBoxColor = ComputeCloudBoxColor(texCoords);

			DarkenCloudsAtNight(cloudBoxColor);

			ApplyCloudIllumination(normalize(texCoords), cloudBoxColor);

			// Apply cloud-box visibility, aka cloud density
			cloudBoxColor *= BlendLayer(cloudBoxColor.a, saturate(cSkyParams.x * 2.0f), 1.0f);

			float4 skyBoxColorNight = cloudBoxColor;
			if (cSkyParams.w > 0.5f)
			{
				float3 texCoordsNight = mul(cMtxSkyRotNight, float4(texCoords, 1.0f)).xyz;
				skyBoxColorNight = GammaToLinear(cSkyBoxNight.Sample(cLinearClampSampler, texCoordsNight));
			}

			float nightFac = cDayNight.y;

			return lerp(cloudBoxColor, skyBoxColorNight, nightFac * AbsPow(1.0f - cloudBoxColor.a, 3.0f));
		}

		// include/functions_scattering.fxh:9-45 ComputeSkyColorHelper, verbatim.
		float3 ComputeSkyColorHelper(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight, in float3 scatteringZenithColor, in float3 scatteringHorizonColor, float fallOffFac)
		{
			normViewDirection = normalize(normViewDirection + SkyOptimizationFactor());

			// How much should horizon color be considered?
			float horizonColorAmount = 1.0f - saturate((normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor);

			// How much should sky be illuminated here?
			viewDotLight = dot(normViewDirection, -cLgtDirectionUncapped.xyz);

			float viewDotLightSat = saturate(viewDotLight);

			// |<-daylight illumination->| |<-increased illumination during night->|
			float illumination = 0.5f + viewDotLightSat * viewDotLightSat * viewDotLightSat * (cDayNight.z + cDayNight.w * 1.2f);

			// Blend zenith and horizon (ratio horizon-zenith color)
			float3 horizonLerpFactors = AbsPow(float3(horizonColorAmount, horizonColorAmount, horizonColorAmount), cScatteringHorizonFalloff);
			horizonLerpFactors *= scatteringDepth;

			// near: more zenith-color
			float3 outColor = lerp(scatteringZenithColor, scatteringHorizonColor, horizonLerpFactors);
			outColor *= illumination;

			// |<- render sun only at day & as "moonshine" only when not near horizon ->|
			float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * AbsPow(saturate(cTimeOfDay.y + cDayNight.w), 0.2f);

			// Add the sun to the sky-color dependent on horizon scattering and distance
			float3 sunAmount = AbsPow(scatteringDepth, 30.0f);

			outColor += cScatteringSunColor * AbsPow(float3(sunColorAmount, sunColorAmount, sunColorAmount), (cScatteringSunFalloff * fallOffFac)) * sunAmount;

			return outColor;
		}

		// include/functions_scattering.fxh:49-52.
		float3 ComputeSkyColor(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight)
		{
			return ComputeSkyColorHelper(normViewDirection, scatteringDepth, viewDotLight, cScatteringZenithColor, cScatteringHorizonColor, 1.0f);
		}

		// sky.fx:48-55 ComputeSkyAndSunColor: scatteringDepth = float3(1,1,1), i.e. the gradient at
		// full strength and the sun term at full strength.
		float3 ComputeSkyAndSunColor(in float3 normViewDirection)
		{
			float viewDotLight;
			float3 outColor = ComputeSkyColor(normalize(normViewDirection), float3(1.0f, 1.0f, 1.0f), viewDotLight);
			return outColor;
		}

		// sky.fx:198-212 vsSkyBox, verbatim. The position is a direction: w = 0 drops the view
		// translation, so clip w = z_view, and z is pushed to w - 0.0001 so the whole sphere sits just
		// inside the far plane and every pixel fails ZFunc LESS only where geometry is in front.
		SkyOutput SkyVS(SkyInput input)
		{
			SkyOutput output;
			input.position = normalize(input.position);
			float3 positionWS = input.position;

			output.position = mul(float4(positionWS, 0.0f), cMtxViewProj);
			output.position.z = output.position.w - 0.0001f;

			output.positionOs = input.position + SkyOptimizationFactor();
			output.viewDirection = input.position;
			return output;
		}

		// sky.fx:216-234 psSkyBox, verbatim. The /4 is CompressLDR: include/functions.fxh:94
		// MAIN_MRT_COMPRESS_FACTOR 4.0, the #else branch of #ifdef HDR_ENABLED (:86). The main MRT
		// stores [0,4] compressed into [0,1] and posteffect_aa_bloom.fx:405 DecompressLDR multiplies
		// it back out; every shipped surface shader ends in CompressLDR (terrain.fxh:1731, sky.fx:233,
		// water_ocean.fx:831), so the sky has to write the same scale as the terrain.
		// The two cSkyParams flags only gate textures this build did not find.
		float4 SkyPS(SkyOutput input) : SV_Target
		{
			float4 skyBoxColor = float4(0.0f, 0.0f, 0.0f, 0.0f);
			if (cSkyParams.y > 0.5f)
			{
				skyBoxColor = ComputeSkyBoxColor(input.positionOs);
			}

			float3 atmosphereColor = ComputeSkyAndSunColor(input.viewDirection);

			// Fade-out sky image at horizon
			float alpha = 1.0f - input.positionOs.y;
			alpha = AbsPow(alpha, 64.0f);
			alpha = 1.0f - alpha;

			// sky.fx:228 `const float cloudIntensity = 2.0;` - the shipped shader's value.
			const float cloudIntensity = 2.0f;

			float cloudWeight = 0.0f;
			if (cSkyParams.y > 0.5f)
			{
				cloudWeight = saturate(skyBoxColor.a * alpha);
			}

			float3 color = lerp(atmosphereColor.rgb, skyBoxColor.rgb * cloudIntensity, cloudWeight);
			return float4(color, 1.0f); // CompressLDR is the identity under HDR_ENABLED (functions.fxh:87)
		}
		""";

	/// <summary>
	/// Compiles one entry point of <see cref="Source"/>. This is the same call the viewer's own
	/// shader path makes (<c>Dx12Viewer.CompileShader</c>), including the ASCII guard: handing DXC a
	/// non-ASCII character through <c>Vortice.Dxc</c> truncates the source it parses, which surfaces
	/// as a bogus error on an unrelated line (docs/anno1800/ANNO1800-16-RENDERER-CORE.md section 4).
	/// </summary>
	internal static byte[] Compile(DxcShaderStage stage, string entryPoint)
	{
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
				throw new InvalidOperationException($"Sky.hlsl: non-ASCII character U+{(int)Source[i]:X4} at line {line} of the shader source; DXC shader literals must be ASCII (docs/anno1800/process/D3D12-RULES.md section 4)");
			}
		}
		DxcCompilerOptions options = new() { ShaderModel = DxcShaderModel.Model6_0 };
		using IDxcResult result = DxcCompiler.Compile(stage, Source, entryPoint, options, "Sky.hlsl", null, null, []);
		if (!result.GetStatus().Success)
		{
			throw new InvalidOperationException($"DXC {stage}/{entryPoint}: {result.GetErrors()}");
		}
		return result.GetObjectBytecodeArray();
	}
}
