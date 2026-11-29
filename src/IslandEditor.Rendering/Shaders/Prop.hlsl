cbuffer PropConstants : register(b0)
{
	row_major float4x4 viewProjection;
	row_major float4x4 world;
	float4 diffuseColor;
	float4 lightDirection;
	float4 ambientShare;
	float4 diffuseShare;
	// x = this draw binds a cModelNormalTex at t3. The rest of the float4 (and post) is the
	// post-effect tail, which now runs once per frame in the combine pass
	// (posteffect_aa_bloom.fx:405-500), not in this per-surface shader.
	float4 toneMap;
	float4 post;
};

cbuffer ShadowBlock : register(b1)
{
	row_major float4x4 cMtxShadowVP;
	float2 cShadowMapSize;
	float  cShadowDepthBias;
	float  cDepthRangeMax;
	// Tint decode, the same constants the terrain pass uses (functions_terrain.fxh:95-126
	// UncompressTintColor; YCCtoRGB rows from the shipped functions.fxh).
	float4 propTintRow0;
	float4 propTintRow1;
	float4 propTintRow2;
	float4 propTintParams; // x chroma offset, y gamma, z scale, w = 1 when the atlas is bound
	float4 propTintAtlas;  // xy = 1 / atlas world size (the terrain's TintUV divisor)
	float4 propGrit;       // x cGritTilingRec, y cGritSlope, z cGritAlphaSharpness, w = 1 when bound
	float4 propTerrainSize; // xy = cTerrainSize.zw (1 / island world size) for SampleGritMap; z = spec cube log2, w = spec bound
	// cbScattering (constants_scattering.fxh:18-33), copied per frame from the terrain's block.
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
	// The 3 dwords after cScatteringFactor (pad in the shipped 0x70 block) carry per-frame values
	// that used to be copied into every draw: xy = height-map reciprocal, z = irradiance cube lerp.
	float3 propFrame;
	float4 propCamPosition; // cCamPosition; w = cGlowBrightness (constants.fxh:127)
	float4 propDayNight;    // cDayNight
	float4 propTimeOfDay;   // cTimeOfDay
	float4 propAO;          // x cSunAO, y cAOIntensity, z cSOIntensity (constants.fxh:100-102)
};

// GritMap2 coverage (rg = grit, cliff) and the set's grit diffuse (functions_terrain.fxh:316-479).
Texture2D propGritMapTex : register(t11);
Texture2D propGritTex : register(t12);

// The island tint atlas (prop_terrain.fx:564-568 SampleTintMap), after the height and cubes.
Texture2D tintAtlasTex : register(t8);
// prop_terrain.fx:120-134 cPropTerrainDiffuseTex / cPropTerrainNormalTex (root table 1, after t0).
Texture2D terrainMatDiffuseTex : register(t9);
Texture2D terrainMatNormalTex : register(t10);

// include/functions_scattering.fxh:9-45 / :60-83 / :99-128, the same port the terrain pass uses,
// so props get the aerial perspective prop_simple_pbr.fx:175 and model_common.fxh:642 apply.
// lightDirection.xyz is cLgtDirectionUncapped (the shipped <LightDirection>).
float PropAbsPowScalar(float x, float y) { return (abs(x) == 0.0f && y == 0.0f) ? 1.0f : pow(abs(x), y); }
float3 PropAbsPow(float3 x, float3 y) { return float3(PropAbsPowScalar(x.x, y.x), PropAbsPowScalar(x.y, y.y), PropAbsPowScalar(x.z, y.z)); }

float3 PropSkyOptimizationFactor() { return float3(0.0f, propCamPosition.y * 0.0008f, 0.0f); }

float3 PropComputeSkyColor(float3 normViewDirection, float3 scatteringDepth)
{
	normViewDirection = normalize(normViewDirection + PropSkyOptimizationFactor());
	float horizonColorAmount = 1.0f - saturate((normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor);
	float viewDotLight = dot(normViewDirection, -lightDirection.xyz);
	float viewDotLightSat = saturate(viewDotLight);
	float illumination = 0.5f + viewDotLightSat * viewDotLightSat * viewDotLightSat * (propDayNight.z + propDayNight.w * 1.2f);
	float3 horizonLerpFactors = PropAbsPow(horizonColorAmount.xxx, cScatteringHorizonFalloff) * scatteringDepth;
	float3 outColor = lerp(cScatteringZenithColor, cScatteringHorizonColor, horizonLerpFactors) * illumination;
	float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * pow(saturate(propTimeOfDay.y + propDayNight.w), 0.2f);
	float3 sunAmount = PropAbsPow(scatteringDepth, 30.0f.xxx);
	outColor += cScatteringSunColor * PropAbsPow(sunColorAmount.xxx, cScatteringSunFalloff) * sunAmount;
	return outColor;
}

void PropComputeScattering(float3 positionWS, out float3 extinction, out float3 inscattering)
{
	float3 viewDirWS = positionWS - propCamPosition.xyz;
	float viewDist = length(viewDirWS);
	viewDirWS = viewDist > 1e-6f ? viewDirWS / viewDist : float3(0.0f, 0.0f, 1.0f);
	float3 scatteringDepth = saturate((viewDist.xxx - cScatteringStart) * cScatteringFactor);
	float3 scatteredColor = PropComputeSkyColor(viewDirWS, scatteringDepth);
	scatteringDepth = saturate(scatteringDepth * cScatteringIntensity);
	float3 scatterAmount = PropAbsPow(scatteringDepth, cScatteringDistanceFalloff);
	extinction = 1.0f - scatterAmount;
	inscattering = scatterAmount * scatteredColor;
}

// functions_terrain.fxh:37-51, the same port the terrain pass uses.
float3 PropTriPlanarWeights(float3 vertexNormalWS, float diffAlphaX, float diffAlphaY, float diffAlphaZ)
{
	float3 w = abs(vertexNormalWS.xyz);
	w = pow(w, 16.0f * float3(diffAlphaX, diffAlphaY, diffAlphaZ));
	float weightSum = w.x + w.y + w.z;
	return weightSum > 1e-6f ? w / weightSum : float3(0.0f, 1.0f, 0.0f);
}

// functions_terrain.fxh:56-91.
void PropTriPlanarNormalsToWS(inout float3 normSampleX, inout float3 normSampleY, inout float3 normSampleZ, float3 geometryNormalWS)
{
	normSampleX.xyz = normSampleX.xzy * 2.0f - 1.0f;
	normSampleY.xyz = normSampleY.xzy * 2.0f - 1.0f;
	normSampleZ.xyz = normSampleZ.xzy * 2.0f - 1.0f;
	float3 tangentX = cross(geometryNormalWS, float3(0.0f, 1.0f, 0.0f));
	float3 tangentY = normalize(float3(geometryNormalWS.y, geometryNormalWS.x, 0.0f));
	float3 tangentZ = cross(geometryNormalWS, float3(0.0f, 1.0f, 0.0f));
	float3 bitangentX = cross(geometryNormalWS, tangentX);
	float3 bitangentY = cross(geometryNormalWS, tangentY);
	float3 bitangentZ = cross(geometryNormalWS, tangentZ);
	float signX = sign(geometryNormalWS.x);
	float signZ = sign(geometryNormalWS.z);
	float3x3 tangentMtxX; tangentMtxX[0] = signX * tangentX; tangentMtxX[1] = geometryNormalWS; tangentMtxX[2] = bitangentX;
	float3x3 tangentMtxY; tangentMtxY[0] = tangentY; tangentMtxY[1] = geometryNormalWS; tangentMtxY[2] = bitangentY;
	float3x3 tangentMtxZ; tangentMtxZ[0] = -signZ * tangentZ; tangentMtxZ[1] = geometryNormalWS; tangentMtxZ[2] = bitangentZ;
	normSampleX = normalize(mul(normSampleX, tangentMtxX));
	normSampleY = normalize(mul(normSampleY, tangentMtxY));
	normSampleZ = normalize(mul(normSampleZ, tangentMtxZ));
}

Texture2D diffuseTex : register(t0);
// posteffect_colorgrade.fx:8 cLUTTexture0 (32^3, R8G8B8A8_UNORM, no mip).
// t13..t15: cPrefilteredSpecularCube0/1 and cPrefilteredBRDF (constants.fxh), as the terrain binds them.
TextureCube propSpec0 : register(t13);
TextureCube propSpec1 : register(t14);
Texture2D propBrdf : register(t15);
// cBlueNoiseTex (constants.fxh:313), 32x32 R8_UNORM.
// cModelMetallicTex (R metallic, A AO) of a METALLIC_TEX_ENABLED material (root table 3).
Texture2D metallicTex : register(t2);
// The .cfg MODEL material's cModelNormalTex (include/model_common.fxh:392-460).
Texture2D normalTex : register(t3);
// RT_SHADOW_DEPTH (docs/anno1800/engine/ENGINE-SHADOWS.md).
Texture2D<float> cShadowMap : register(t4);
SamplerState diffuseSampler : register(s0);
// cLinearClampSampler in the shipped pass (posteffect_colorgrade.fx:48).
SamplerState lutSampler : register(s1);
// cLinearClampCmpSampler (constants.fxh:362), LESS_EQUAL.
SamplerComparisonState cShadowCmpSampler : register(s3);
// Coarse height (functions_terrain.fxh:216-234) and the two diffuse cubes. Own table so the
// per-draw diffuse base at t0 can still move.
Texture2D<float> terrainHeightTex : register(t5);
TextureCube irradiance0 : register(t6);
TextureCube irradiance1 : register(t7);

// functions_terrain.fxh:316-479 BlendTerrainGrit as prop_terrain.fx:444 calls it:
// TRI_PLANAR_TERRAIN_GRIT (:9), applyTintMap = false, sampleCliff = false, so only the grit
// half runs. albedo is linear; the grit sample goes through GammaToLinear (:418-420).
void PropBlendTerrainGrit(inout float3 albedo, float3 positionWS, float3 normalWS, float3 vertexNormalWS,
	float skirtHeight, bool haveHeight, float terrainHeight)
{
	if (propGrit.w < 0.5f)
	{
		return;
	}
	float2 gritCoverage = propGritMapTex.SampleLevel(lutSampler, positionWS.xz * propTerrainSize.xy, 0.0f).rg;
	if (gritCoverage.x == 0.0f)
	{
		return;
	}
	float3 gtc = positionWS * propGrit.x; // :333 cGritTilingRec
	float4 gX = propGritTex.Sample(diffuseSampler, gtc.zy);
	float4 gY = propGritTex.Sample(diffuseSampler, gtc.xz * float2(1.0f, -1.0f));
	float4 gZ = propGritTex.Sample(diffuseSampler, gtc.xy);
	gX.rgb = pow(max(gX.rgb, 0.0f), 2.2f);
	gY.rgb = pow(max(gY.rgb, 0.0f), 2.2f);
	gZ.rgb = pow(max(gZ.rgb, 0.0f), 2.2f);
	float3 w = pow(abs(vertexNormalWS), 16.0f * float3(gX.a, gY.a, gZ.a)); // :423-426
	w /= max(w.x + w.y + w.z, 1e-6f);
	w = saturate(w - 0.01f);                                                // :433
	float4 gritAlbedo = w.x * gX + w.y * gY + w.z * gZ;
	gritAlbedo.rgb = saturate(gritAlbedo.rgb);                              // :447
	float coverage = saturate(propGrit.z * (saturate(gritAlbedo.a) - 1.0f) + (propGrit.z + 1.0f) * gritCoverage.x); // :450 BlendSplat
	float normalY = normalWS.y;
	if (skirtHeight > 0.0f && haveHeight)                                   // :457-465
	{
		float d = 1.0f - saturate((positionWS.y - terrainHeight) / skirtHeight);
		normalY = lerp(normalY, 1.0f, pow(d, 3.0f));
	}
	coverage *= pow(saturate(normalY + propGrit.y), 16.0f);                 // :467-470
	albedo = lerp(albedo, gritAlbedo.rgb, coverage);                        // :473
}

struct PropInput
{
	float3 position : POSITION;
	float3 normal : NORMAL;
	float2 uv : TEXCOORD0;
	float3 tangent : TANGENT;
	float3 bitangent : BINORMAL;
	// prop_plant.fx:351 COLOR(0).x, the Plant foliage mask; -1 = not a Plant draw.
	float foliage : COLOR0;
};

// include/defines.fxh:5
#define PI 3.14159265358979323846f
// include/functions.fxh:85-91, the HDR_ENABLED branch the game runs (live define list at 0x1462bc728).
#define LDR_COMPRESS_FACTOR 1.0

// include/functions_pbr_lighting.fxh:356-370. diffuseShare.w carries the cube lerp.
float3 EnvIrradiance(float3 dir)
{
	float3 prefilteredDiffuse0 = irradiance0.SampleLevel(lutSampler, dir, 100.0f).rgb;
	float3 prefilteredDiffuse1 = irradiance1.SampleLevel(lutSampler, dir, 100.0f).rgb;
	return lerp(prefilteredDiffuse0, prefilteredDiffuse1, propFrame.z);
}

struct PropOutput
{
	float4 position : SV_Position;
	float3 normal : NORMAL;
	float3 tangent : TANGENT;
	float3 bitangent : BINORMAL;
	float2 uv : TEXCOORD0;
	float3 world : TEXCOORD1;
	float foliage : TEXCOORD2;
	float spot : TEXCOORD3;
};

PropOutput PropVS(PropInput input)
{
	PropOutput output;
	float4 worldPosition = mul(float4(input.position, 1.0f), world);
	output.position = mul(worldPosition, viewProjection);
	float3x3 basis = (float3x3)world;
	output.normal = mul(input.normal, basis);
	// prop_simple_pbr.fx:165-166: the SimplePBR vertex shader negates tangent and bitangent
	// (the Plant and Terrain families do not; this pass only carries the model family).
	output.tangent = -mul(input.tangent, basis);
	output.bitangent = -mul(input.bitangent, basis);
	output.uv = input.uv;
	output.foliage = input.foliage;
	output.world = worldPosition.xyz;
	// prop_plant.fx:516-528, the sun-lit spot, computed in OBJECT space:
	//   lightDirOS = normalize(RotateWithQuaternionInverse(cLgtDirectionInv, plantRotation) * plantScale)
	//   sunLitSpot = pow(saturate(dot(originalNormalOS, lightDirOS)), SUN_LIT_SPOT_SIZE)
	//              * SUN_LIT_SPOT_INTENSITY          (prop_plant.fx:40-41: 8.0 and 0.4)
	// The instance world is Scale * Rotation * Translation, so its 3x3 is W = S*R and, with S diagonal,
	//   R^-1 * L * S = L * (S*R)^T = mul(L, transpose(basis))                      (S = S^T)
	// which is the shipped inverse-rotation-then-scale order exactly, without an inverse or a
	// per-axis scale extraction. cLgtDirectionInv is -cLgtDirection, the direction toward the light,
	// which is lightDirection.xyz negated, as the pixel shader already uses.
	// Stored on the vertex because the engine computes it in the vertex shader; only a Plant draw
	// consumes it (input.foliage >= 0).
	float3 lightDirOS = normalize(mul(-lightDirection.xyz, transpose(basis)));
	output.spot = pow(saturate(dot(input.normal, lightDirOS)), 8.0f) * 0.4f;
	// prop_simple_pbr.fx:145-152. post.x is the terrain-adapt mode (1 relative, 5 absolute), post.y is
	// propPosition.y, post.zw is the height-map reciprocal (2 / map size), lightDirection.w is positionY_OS.
	if (post.x > 4.5f)
	{
		// model_base.fxh:487-488, ABSOLUTE_TERRAIN_ADAPTION: y = SampleTerrainHeightMap(xz) + 0.01.
		// Sampled at the world XZ, exactly as the relative arm samples it (post.x 1).
		float height = terrainHeightTex.SampleLevel(lutSampler, (output.world.xz + 0.25f) * propFrame.xy, 0.0f);
		output.world.y = height + 0.01f;
		output.position = mul(float4(output.world, 1.0f), viewProjection);
	}
	else if (post.x > 3.5f)
	{
		// decal_pbr.fx:150-184 vsDecal: every vertex on the terrain; the normal is the terrain's, from
		// three height samples 0.5 apart, and only the tangent frame turns with the instance.
		float3 worldXZ = output.world;
		float h0 = terrainHeightTex.SampleLevel(lutSampler, (worldXZ.xz + 0.25f) * propFrame.xy, 0.0f);
		float hx = terrainHeightTex.SampleLevel(lutSampler, (worldXZ.xz + float2(0.5f, 0.0f) + 0.25f) * propFrame.xy, 0.0f);
		float hz = terrainHeightTex.SampleLevel(lutSampler, (worldXZ.xz + float2(0.0f, 0.5f) + 0.25f) * propFrame.xy, 0.0f);
		float3 terrainNormal = normalize(cross(float3(0.0f, hz - h0, 0.5f), float3(0.5f, hx - h0, 0.0f)));
		output.normal = terrainNormal;
		output.tangent = normalize(mul(normalize(cross(float3(0.0f, 0.0f, -1.0f), terrainNormal)), basis));
		output.bitangent = cross(output.normal, output.tangent);
		output.world.y = h0;
		output.position = mul(float4(output.world, 1.0f), viewProjection);
		float4 decalBiased = mul(float4(output.world - post.y * normalize(output.world - propCamPosition.xyz), 1.0f), viewProjection);
		output.position.z = decalBiased.z / decalBiased.w * output.position.w;
	}
	else if (post.x > 1.5f)
	{
		// prop_decal.fx:199-233 (post.x 2): cAlignOnWater sets y to the water height; no waves exist
		// here, so that is sea level. :244 ApplyDepthBias (functions.fxh:1006-1012), bias in post.y.
		if (post.x < 2.5f)
		{
			output.world.y = 0.0f;
		}
		output.position = mul(float4(output.world, 1.0f), viewProjection);
		float4 biased = mul(float4(output.world - post.y * normalize(output.world - propCamPosition.xyz), 1.0f), viewProjection);
		output.position.z = biased.z / biased.w * output.position.w;
	}
	else if (post.x > 0.5f)
	{
		float3 adjusted = output.world;
		adjusted.y += lightDirection.w;
		float2 texCoord = (adjusted.xz + 0.25f) * propFrame.xy;
		float h = terrainHeightTex.SampleLevel(lutSampler, texCoord, 0.0f);
		output.world.y = adjusted.y + (h - post.y);
		output.position = mul(float4(output.world, 1.0f), viewProjection);
	}
	return output;
}

// functions_shadow.fxh:389-394 / :315, the same comparison the terrain pass performs.
float ShadowFactor(float3 positionWS)
{
	float4 shadowCoord = mul(float4(positionWS, 1.0f), cMtxShadowVP);
	float2 uv = shadowCoord.xy;
	if (any(uv < 0.0f) || any(uv > 1.0f))
	{
		return 1.0f;
	}
	return cShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv, shadowCoord.z - cShadowDepthBias);
}

float4 PropPS(PropOutput input) : SV_Target
{
#ifndef PROP_DECAL
	// DitheredClip (functions.fxh:632-640) for an instance in its LOD fade (PropConstantLayout.EncodeFade).
	uint packedFade = ((uint)toneMap.y) >> 3u;
	if (packedFade != 0u)
	{
		float fadeAlpha = (float)((packedFade & 511u) - 1u) / 255.0f;
		float2x2 ditherMatrix = { input.position.x, 0.9f, input.position.y, 0.4f };
		float ditherValue = frac(determinant(ditherMatrix));
		clip((packedFade & 512u) != 0u ? fadeAlpha - ditherValue : ditherValue - fadeAlpha);
	}
#endif
	// toneMap.y: this draw resolved a cModelDiffTex. When 0, the shipped DIFFUSE_ENABLED=0
	// constant (0.5,0.5,0.5,1) is used and no descriptor is sampled.
	float4 texel = ((uint)toneMap.y & 1u) != 0u
		? diffuseTex.Sample(diffuseSampler, input.uv)
		: float4(0.5f, 0.5f, 0.5f, 1.0f);
	// cAlphaRef is the cutout threshold. It is carried in diffuseColor.w so the constant
	// block keeps its float4 packing (56 dwords).
	// Plant (foliage >= 0): prop_plant.fx:569-573 AlphaTest(diffuse.a * cameraAlpha, cAlphaRef * 0.25)
	// with ComputeCameraAngleDependentAlpha (:324-338): |dot(faceNormal, toCamera)| ^ foliageMask, so
	// edge-on leaf cards fade and trunks (mask 0) are unaffected. AirQualityAlphaRefModify
	// (functions_environment.fxh:100-108) needs the session's air quality and is not applied.
	float alphaTested = texel.a;
	float alphaThreshold = diffuseColor.w;
	if (input.foliage >= 0.0f)
	{
		float3 faceNormal = normalize(cross(ddx(input.world), ddy(input.world)));
		float cameraAlpha = pow(abs(dot(faceNormal, normalize(propCamPosition.xyz - input.world))), input.foliage);
		alphaTested *= cameraAlpha;
		alphaThreshold *= 0.25f;
	}
#ifndef PROP_DECAL
	if (alphaTested < alphaThreshold)
	{
		discard;
	}
#endif
	float normalLength = length(input.normal);
	float3 n = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
	// toneMap.x: 0 = no normal map (gloss 0); > 0 = bound, gloss = n.a * (x - 1) with the
	// GetMaxGeometryGloss clamp (model_common.fxh:530-538; Terrain props encode x = 1, i.e.
	// gloss 0, prop_terrain.fx:400-402); < 0 = Plant, gloss = n.a (prop_plant.fx:583-595).
	float gloss = 0.0f;
	float glowFactor = 0.0f;
	// Linear cEmissiveColor of a glowing model-family draw (0 = no glow): post.z, post.w,
	// diffuseShare.w (model_materials.fxh:269-286, uploaded as GammaToLinear).
	float3 emissive = float3(post.z, post.w, diffuseShare.w);
	if (abs(toneMap.x) > 0.5f)
	{
		// include/model_common.fxh:392-460: blue is glow, alpha is gloss, xy is the normal.
		float4 sampled = normalTex.Sample(diffuseSampler, input.uv);
		if (toneMap.x < 0.0f)
		{
			gloss = sampled.a;
		}
		else
		{
			gloss = saturate(sampled.a * (toneMap.x - 1.0f));
			// functions.fxh:613-625 FixBC7GlowArtifacts on normal.b (model_common.fxh:428-430).
			float glowSample = sampled.b;
			if (glowSample < 0.35f)
			{
				glowSample = pow(abs(glowSample / 0.35f), 2.0f) * 0.35f;
			}
			glowFactor = glowSample;
			// functions.fxh:768-778 GetMaxGeometryGloss on the vertex normal (model_common.fxh:535-538).
			float3 vn = normalize(input.normal);
			float3 ndx = ddx(vn);
			float3 ndy = ddy(vn);
			gloss = min(gloss, 1.0f - pow(saturate(max(dot(ndx, ndx), dot(ndy, ndy))), 0.333f));
		}
		float2 ts = sampled.xy * 2.0f - 1.0f;
		float tsz = sqrt(saturate(1.0f - dot(ts, ts)));
		float tangentLength = length(input.tangent);
		float3 t = tangentLength > 1e-6f ? input.tangent / tangentLength : normalize(cross(float3(0.0f, 1.0f, 0.0f), n));
		float bitangentLength = length(input.bitangent);
		float3 b = bitangentLength > 1e-6f ? input.bitangent / bitangentLength : cross(n, t);
		n = normalize(ts.x * t + ts.y * b + tsz * n);
	}
	float3 baseAlbedo = pow(max(texel.rgb, 0.0f), 2.2f);
	uint terrainFlags = (uint)toneMap.w; // bit0 tint, bit1 cUseTerrainGrit, bit2 cAdaptToTerrainNormal
	// --debug-veg mode (VegDiag; propAO.w is read by no shipped term). 0 = full shading, the shipped
	// chain; the other values are the stage isolations documented in Rendering/VegDiag.cs.
	uint vegMode = (uint)propAO.w;
	float skirtHeight = ambientShare.w;  // cNormalSkirtHeight
	float3 vertexNormalWSAll = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
	// prop_terrain.fx:453-466: terrain height/normal under the pixel (SampleTerrainHeightNormal,
	// functions_terrain.fxh:254-264, offset 0.25) and the near-ground blend factor.
	float terrainBlendFactor = 0.0f;
	float3 terrainNormalWS = float3(0.0f, 1.0f, 0.0f);
	float terrainHeightHere = 0.0f;
	bool haveHeight = propFrame.x > 0.0f && propFrame.y > 0.0f;
	if (haveHeight)
	{
		float2 hc = (input.world.xz + 0.25f) * propFrame.xy;
		terrainHeightHere = terrainHeightTex.SampleLevel(lutSampler, hc, 0.0f);
		float hx = terrainHeightTex.SampleLevel(lutSampler, hc + float2(0.25f, 0.0f) * propFrame.xy, 0.0f);
		float hz = terrainHeightTex.SampleLevel(lutSampler, hc + float2(0.0f, 0.25f) * propFrame.xy, 0.0f);
		terrainNormalWS = normalize(cross(float3(0.0f, hz - terrainHeightHere, 0.25f), float3(0.25f, hx - terrainHeightHere, 0.0f)));
		if ((terrainFlags & 4u) != 0u && skirtHeight != 0.0f)
		{
			// LinearStep(h + skirt, h, y) = saturate((y - (h + skirt)) / -skirt).
			float d = saturate((input.world.y - (terrainHeightHere + skirtHeight)) / (-skirtHeight));
			terrainBlendFactor = pow(d, 4.0f);
		}
	}
	// prop_terrain.fx:416-491, ENABLE_TERRAIN_MATERIAL (toneMap.z = cTerrainTexRepetition, 0 = off).
	if (toneMap.z > 0.0f)
	{
		float3 vertexNormalWS = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
		// :419-422 texCoord = PositionWS / cTerrainTexRepetition, V flipped.
		float3 texCoord = input.world / toneMap.z;
		texCoord.y = -texCoord.y;
		// SampleTerrainTextures (:296-331): tri-planar ZY / XZ(flip) / XY.
		float2 texCoordZY = texCoord.zy;
		float2 texCoordXZ = texCoord.xz * float2(1.0f, -1.0f);
		float2 texCoordXY = texCoord.xy;
		float4 diffX = terrainMatDiffuseTex.Sample(diffuseSampler, texCoordZY);
		float4 diffY = terrainMatDiffuseTex.Sample(diffuseSampler, texCoordXZ);
		float4 diffZ = terrainMatDiffuseTex.Sample(diffuseSampler, texCoordXY);
		float3 normX = terrainMatNormalTex.Sample(diffuseSampler, texCoordZY).rgb;
		float3 normY = terrainMatNormalTex.Sample(diffuseSampler, texCoordXZ).rgb;
		float3 normZ = terrainMatNormalTex.Sample(diffuseSampler, texCoordXY).rgb;
		// :318 the frames are built on the prop's (normal-mapped) normal, :321 the weights on
		// the vertex normal.
		PropTriPlanarNormalsToWS(normX, normY, normZ, n);
		float3 w = PropTriPlanarWeights(vertexNormalWS, diffX.a, diffY.a, diffZ.a);
		float4 terrainDiffuse = w.x * diffX + w.y * diffY + w.z * diffZ;
		// :428-429 albedo and normal are REPLACED; :330 GammaToLinear.
		float3 terrainAlbedo = pow(max(terrainDiffuse.rgb, 0.0f), 2.2f);
		n = normalize(w.x * normX + w.y * normY + w.z * normZ);
		// :457-466 terrainBlendFactor (cAdaptToTerrainNormal; ambientShare.w = cNormalSkirtHeight).
		// :438-451 BlendTerrainGrit on the terrain albedo, before the high-pass.
		if ((terrainFlags & 2u) != 0u)
		{
			PropBlendTerrainGrit(terrainAlbedo, input.world, n, vertexNormalWSAll, skirtHeight, haveHeight, terrainHeightHere);
		}
		// :475-489 high-pass of the prop's own diffuse green channel against its LOD 7.
		float diffuseSampleLOD = pow(max(diffuseTex.SampleLevel(diffuseSampler, input.uv, 7.0f).g, 0.0f), 2.2f);
		float diffuseHighPass = (baseAlbedo.g - diffuseSampleLOD) * 0.5f + 0.5f;
		diffuseHighPass = lerp(0.5f, diffuseHighPass, 8.0f);
		diffuseHighPass = lerp(diffuseHighPass, 0.5f, terrainBlendFactor);
		baseAlbedo = saturate(terrainAlbedo * diffuseHighPass * 2.0f);
	}
	// prop_terrain.fx:438-451 for a prop without the terrain material (with it, the call runs
	// inside the block above, before the high-pass, as in the shipped order).
	if (toneMap.z <= 0.0f && (terrainFlags & 2u) != 0u)
	{
		PropBlendTerrainGrit(baseAlbedo, input.world, n, vertexNormalWSAll, skirtHeight, haveHeight, terrainHeightHere);
	}
	// prop_terrain.fx:493-506 cAdaptToTerrainNormal: blend toward the terrain normal near the
	// ground, reduced where the vertex normal is almost edge-on to the light.
	if ((terrainFlags & 4u) != 0u && skirtHeight != 0.0f)
	{
		float nDotLFix = abs(dot(vertexNormalWSAll, -lightDirection.xyz));
		float shadowFixFactor = saturate(lerp(0.2f, nDotLFix, 4.0f));
		n = normalize(lerp(n, terrainNormalWS, terrainBlendFactor * shadowFixFactor));
	}
	// The engine's own shading (include/functions_pbr_lighting.fxh): ambient at :74,
	// sun at :336 with radiance = shadow * cLgtDiffuse (functions_lighting_base.fxh:1005) and
	// lightDirWS = -cLgtDirection (:1006). lightDirection carries the shipped
	// <LightDirection>, which points along the light's travel, so it is negated here.
	float3 lightDirWS = -lightDirection.xyz;
	// METALLIC_TEX_ENABLED (compiled psProp, 03_psProp.asm:361-386): cModelMetallicTex R = metallic,
	// A = AO. aoAmbient = 1 + cAOIntensity*(ao-1), sunAO = 1 + cSunAO*cAOIntensity*(ao-1),
	// specular occlusion = 1 + cSOIntensity*((aoAmbient*0.5+0.5)-1) (:374-382,486-491).
	float metallic = 0.0f;
	float aoAmbient = 1.0f;
	float sunAO = 1.0f;
	float specOcclusion = 1.0f;
	if (((uint)toneMap.y & 2u) != 0u)
	{
		float2 ma = metallicTex.Sample(diffuseSampler, input.uv).ra;
		metallic = ma.x;
		aoAmbient = 1.0f + propAO.y * (ma.y - 1.0f);
		sunAO = 1.0f + propAO.x * propAO.y * (ma.y - 1.0f);
		specOcclusion = 1.0f + propAO.z * ((aoAmbient * 0.5f + 0.5f) - 1.0f);
	}
	// :495-496 ambient diffuse * aoAmbient; :542-545 sun diffuse * sunAO.
	// --debug-veg direct (6) keeps only the sun term; ambient (7) keeps only the irradiance term.
	float3 ambientTerm = EnvIrradiance(n) * ambientShare.rgb * aoAmbient;
	float3 sunTerm = PI * diffuseShare.rgb * ShadowFactor(input.world) * max(0.0001f, dot(n, lightDirWS)) * sunAO;
	float3 shade = (vegMode == 6u ? float3(0.0f, 0.0f, 0.0f) : ambientTerm)
		+ (vegMode == 7u ? float3(0.0f, 0.0f, 0.0f) : sunTerm);
	// prop_terrain.fx:575 albedo *= ObjectColor after the tint; the multiply order is equivalent.
	// prop_plant.fx:578: albedo *= foliageMask > 0 ? ObjectColor.rgb * cDiffuseColor : 1, so a
	// Plant trunk keeps its texture colour. Every other family (foliage < 0) multiplies always.
	// --debug-veg diffuse (2) removes the material and placement colour; material (3) keeps it.
	float3 materialColour = input.foliage < 0.0f || input.foliage > 0.0f ? diffuseColor.rgb : float3(1.0f, 1.0f, 1.0f);
	float3 albedo = baseAlbedo * (vegMode == 2u ? float3(1.0f, 1.0f, 1.0f) : materialColour);
	// prop_terrain.fx:564-568 (USE_TERRAIN_TINT): Terrain props multiply by the island tint map
	// at their world XZ, decoded exactly as the terrain surface does (UncompressTintColor).
	// toneMap.w is the per-draw switch; propTintParams.w says the atlas is bound.
	// prop_plant.fx:486 (cUseTerrainTinting) blends the same sample with lerp(1, tint,
	// cTerrainTintIntensity); bits 8..15 of toneMap.w carry that intensity * 255, 0 = full.
	// --debug-veg diffuse/material (2,3) and no-tint (5) force the tint to the identity 1.
	bool tintOn = (terrainFlags & 1u) != 0u && propTintParams.w > 0.5f && vegMode != 2u && vegMode != 3u && vegMode != 5u;
	if (tintOn)
	{
		float3 tintYcc = tintAtlasTex.Sample(lutSampler, input.world.xz * propTintAtlas.xy).rgb;
		tintYcc.xz = tintYcc.xz * 2.0f - 1.0f;
		tintYcc.xz = tintYcc.xz * abs(tintYcc.xz);
		tintYcc.xz = tintYcc.xz * 0.5f + 0.5f;
		float3 ycc = tintYcc.yxz;
		float cb = ycc.y - propTintParams.x;
		float cr = ycc.z - propTintParams.x;
		float3 tintRgb = float3(
			dot(propTintRow0.xyz, float3(ycc.x, cb, cr)),
			dot(propTintRow1.xyz, float3(ycc.x, cb, cr)),
			dot(propTintRow2.xyz, float3(ycc.x, cb, cr)));
		float3 tint = pow(max(tintRgb, 0.0f) * propTintParams.z, propTintParams.y);
		// prop_plant.fx:478-484, cBoostTerrainTinting (bit 3 of terrainFlags; effect parameter
		// type = bool, default = true at :218-224). The shipped comment calls it
		// "Increase tint map's contrast for trees (have to reduce brightness a little bit)":
		//   tintSample = lerp(0.5, tintSample, 4) * 0.7; then clamp to 0..2.
		// Applied to the sampled tint, before the cTerrainTintIntensity blend below.
		if ((terrainFlags & 8u) != 0u)
		{
			tint = clamp(lerp(float3(0.5f, 0.5f, 0.5f), tint, 4.0f) * 0.7f, 0.0f, 2.0f);
		}
		uint intensityByte = (terrainFlags >> 8) & 0xFFu;
		float tintIntensity = intensityByte == 0u ? 1.0f : (float)intensityByte / 255.0f;
		float3 blended = lerp(float3(1.0f, 1.0f, 1.0f), tint, tintIntensity);
		albedo = saturate(albedo * blended);
	}

	// prop_plant.fx:611: brdfInput.Albedo.rgb = saturate(albedo * (1 + input.SpotLighting)).
	// Unconditional for the Plant effect and not modulated by the foliage mask, so the trunk gets it
	// too. Applied after the tint (the engine's order: albedo, ObjectColor*tint, ColorBoost, then the
	// spot) and before lighting. input.foliage < 0 marks a non-Plant draw, which carries no spot.
	if (input.foliage >= 0.0f && vegMode != 2u && vegMode != 3u)
	{
		albedo = saturate(albedo * (1.0f + input.spot));
	}
	// --debug-veg unlit: the final albedo as the shader computed it, with every lighting term skipped.
	// This is the view that shows whether the texture, material colour and tint are right, independent
	// of ambient/sun/glow/scattering.
	if (vegMode == 1u)
	{
		return float4(albedo / LDR_COMPRESS_FACTOR, 1.0f);
	}
	// prop_simple_pbr.fx:238 output.Color0 = CompressLDR(output.Color0): the surface writes
	// linear HDR light and the shared post pass (psBloomCombineAA) does the rest.
	// include/functions.fxh:94-100, the #else branch of #ifdef HDR_ENABLED (:86).
	// functions_lighting_base.fxh:178,283: baseColor *= 1 - saturate(Glow.a); the glow adds
	// Glow.rgb * Glow.a * cGlowBrightness with Glow.rgb = albedo * cEmissiveColor
	// (model_common.fxh:466,516-520). Night glow (NIGHT_GLOW_ENABLED) needs the session clock.
	// toneMap.y bit2 is GLOW_ENABLED: the darkening applies even with cEmissiveColor (0,0,0).
	// --debug-veg no-emissive (4) removes the glow term and the base-colour darkening it causes.
	bool glows = vegMode != 4u && ((uint)toneMap.y & 4u) != 0u && glowFactor > 0.0f;
	// :362-368: base = albedo * (1 - glow); diffuse = base * (1 - metallic); F0 = lerp(0.04, base, metallic).
	float3 baseColor = albedo * (glows ? 1.0f - saturate(glowFactor) : 1.0f);
	float3 specularF0 = lerp(float3(0.04f, 0.04f, 0.04f), baseColor, metallic);
	float3 litColor = baseColor * (1.0f - metallic) * shade;
	if (glows)
	{
		litColor += albedo * emissive * glowFactor * propCamPosition.w;
	}
	// GameLighting.hlsli:386-401 GamePbrLighting, the same analytical sun term the terrain pass
	// runs: F0 = 0.04 (Metallic 0), roughness = 1 - gloss, (F * radiance) * (PI/4 * D * Vis * N.L).
	{
		float3 propRadiance = diffuseShare.rgb * ShadowFactor(input.world);
		float propNdotL = max(0.0001f, dot(n, lightDirWS));
		float3 V = normalize(propCamPosition.xyz - input.world);
		float3 H = normalize(V + lightDirWS);
		float propRoughness = max(0.01f, 1.0f - gloss);
		float alpha = propRoughness * propRoughness;
		float nDotH = max(0.0001f, dot(n, H));
		float dTmp = alpha / max(0.00000001f, nDotH * nDotH * (alpha * alpha - 1.0f) + 1.0f);
		float D = dTmp * dTmp * (1.0f / PI);
		float k = (propRoughness + 1.0f) * (propRoughness + 1.0f) / 8.0f;
		float nDotV = max(0.0001f, dot(n, V));
		float Vis = (1.0f / (propNdotL * (1.0f - k) + k)) * (1.0f / (nDotV * (1.0f - k) + k));
		float vDotH = max(0.0001f, dot(V, H));
		float sphg = pow(2.0f, (-5.55473f * vDotH - 6.98316f) * vDotH);
		float3 F = specularF0 + (1.0f - specularF0) * sphg;
		// prop_plant.fx:22 BRDF_DISABLE_SPEC_ON_ZERO_GLOSS: functions_pbr_lighting.fxh:315-317,324
		// zeroGlossFactor = LinearStep(0, 0.25, 1 - roughness), so a plant with gloss 0 has no sun specular.
		bool plant = input.foliage >= 0.0f;
		float zeroGlossFactor = plant ? saturate(gloss / 0.25f) : 1.0f;
		litColor += (F * propRadiance) * ((PI / 4.0f) * D * Vis * propNdotL) * zeroGlossFactor;
		// GetSpecularEnvironmentRadiance (functions_pbr_lighting.fxh:180-210), the terrain's port:
		// reflect, mip = log2(edge) * roughness, cube lerp, BRDF LUT, specularColor = F0 * cLgtAmbient.
		// prop_plant.fx:21 BRDF_DISABLE_ENVMAP_REFLECTION: functions_pbr_lighting.fxh:64 skips this for
		// plants; the shipped note says the reflection makes them "gray-ish from specific cam directions".
		if (propTerrainSize.w > 0.5f && !plant)
		{
			float3 reflectWS = -reflect(V, n);
			float specMip = propTerrainSize.z * propRoughness;
			float3 prefiltered = lerp(propSpec0.SampleLevel(lutSampler, reflectWS, specMip).rgb,
				propSpec1.SampleLevel(lutSampler, reflectWS, specMip).rgb, propFrame.z);
			float2 envBrdf = propBrdf.SampleLevel(lutSampler, float2(saturate(dot(n, V)), 1.0f - propRoughness), 0.0f).rg;
			litColor += prefiltered * (specularF0 * ambientShare.rgb * specOcclusion * envBrdf.x + envBrdf.y);
		}
	}
	// model_common.fxh:642 / prop_terrain.fx:618 ApplyScattering; VOLUMETRIC_SCATTERING is not
	// defined in any shipped variant, so color * extinction + inscattering
	// (functions_scattering.fxh:124-127). Evaluated per pixel; the shipped VS does it per vertex.
	float3 extinction;
	float3 inscattering;
	PropComputeScattering(input.world, extinction, inscattering);
	litColor = litColor * extinction + inscattering;
#ifdef PROP_DECAL
	// prop_decal.fx:304-311: alpha = diffuse.a * cOpacity (diffuseColor.w), then pre-multiplied.
	float decalAlpha = saturate(texel.a * diffuseColor.w);
	return float4(litColor * decalAlpha / LDR_COMPRESS_FACTOR, decalAlpha);
#else
	return float4(litColor / LDR_COMPRESS_FACTOR, 1.0f);
#endif
}