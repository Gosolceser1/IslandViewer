// Distance clusters (Anno 1800). A port of the shipped data/shaders/fx/distance_cluster.fx
// (VS :158-226, PS :230-349). The vertex decode, the atlas mapping and the material-buffer decode
// are the shipped expressions, copied bit for bit; the lighting reuses this viewer's Prop.hlsl
// model (the same cbLgt terms the per-instance props use) so a cluster looks like the props it
// replaces. Every place the shipped shader needs something this port cannot bind prints a
// RenderOmission in Dx12Viewer.Clusters.cs instead of substituting a value here.
//
// b0 = the cluster frame block (28 dwords): viewProjection, lightDirection, ambientShare,
//      diffuseShare, copied from the prop pass's own block so the lighting terms match.
// b1 = cbDistanceCluster (distance_cluster.fx:29-34), one block per cluster.
// b2 = the prop pass's shadow block (Prop.hlsl ShadowBlock): cScattering + cCamPosition.

cbuffer ClusterFrame : register(b0)
{
	row_major float4x4 viewProjection;
	float4 lightDirection;
	float4 ambientShare;
	float4 diffuseShare;
};

// distance_cluster.fx:29-34
cbuffer cbDistanceCluster : register(b1)
{
	float3 cClusterPositionWS;
	float  cClusterAlpha;
	float3 cClusterScaleWS;
	float  cClusterPad;
};

cbuffer ShadowBlock : register(b2)
{
	row_major float4x4 cMtxShadowVP;
	float2 cShadowMapSize;
	float  cShadowDepthBias;
	float  cDepthRangeMax;
	float4 propTintRow0;
	float4 propTintRow1;
	float4 propTintRow2;
	float4 propTintParams;
	float4 propTintAtlas;
	float4 propGrit;
	float4 propTerrainSize;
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
	float3 propFrame;
	float4 propCamPosition;
	float4 propDayNight;
	float4 propTimeOfDay;
	float4 propAO;
};

// distance_cluster.fx:36-45
struct DClusterMaterial
{
	uint Packed0;   // bits 0..3 material type, bits 4..19 atlas partition index
	uint Color;     // R11G11B10, each channel in (0, 2)
	uint Params0;   // bits 0..6 gloss factor
};

StructuredBuffer<DClusterMaterial> cClusterMaterialBuffer : register(t0);
Texture2D cClusterDiffAlphaTex : register(t1);
Texture2D cClusterGlossMetalTex : register(t2);
// The island tint atlas: the prop path's cTintAtlasTex (t8), sampled by prop_plant.fx:473-490 and
// prop_terrain.fx:564-568. Without it a Plant cluster loses the dark green the per-instance plants
// carry and reads as a pale grey-green card.
Texture2D cClusterTintAtlasTex : register(t3);
// The shadow map the prop path samples at t4. distance_cluster.fx:10 defines BRDF_SHADOW, so the
// shipped cluster shading is shadowed too; without it a cluster receives full sun and reads 12-18
// levels per channel brighter than the per-instance props (measured).
Texture2D<float> cClusterShadowMap : register(t4);
// The prop path's prefiltered diffuse cubes (functions_pbr_lighting.fxh:367-370, Prop.hlsl:152-153 at
// t6/t7). A cluster's ambient is EnvIrradiance(n) * ambientShare.rgb, not a hemisphere term: measured
// against the per-instance path, the hemisphere approximation left clusters +10..+15 per channel
// brighter on every dense-vegetation crop.
TextureCube cClusterIrradiance0 : register(t5);
TextureCube cClusterIrradiance1 : register(t6);
SamplerState cLinearClampSampler : register(s1);
SamplerComparisonState cShadowCmpSampler : register(s3);

// distance_cluster.fx:19-22 (enum DClusterMaterialType).
#define DCM_STANDARD 0
#define DCM_PLANT    1
#define DCM_DECAL    2

// DCLUSTER_ATLAS_WIDTH / _HEIGHT / _PARTITION_SIZE are C++ compile defines in the engine, not in
// the shipped .fx (NOT FOUND). 64 columns x 64 rows of 32-texel tiles is what the packer's slot
// arithmetic (slot & 63, slot >> 6) and the 0x1000 slot cap require; ENGINE-1800.md records the
// same inference. Dx12Viewer.Clusters.cs prints it as a RenderOmission.
#define DCLUSTER_ATLAS_WIDTH 2048
#define DCLUSTER_ATLAS_HEIGHT 2048
#define DCLUSTER_ATLAS_PARTITION_SIZE 32

#define PI 3.14159265358979f
#define LDR_COMPRESS_FACTOR 1.0f

// distance_cluster.fx:50-64
float2 LocalToAtlasTexCoords(float2 uv, uint partitionIdx)
{
	const uint partitionsX = DCLUSTER_ATLAS_WIDTH / DCLUSTER_ATLAS_PARTITION_SIZE;
	const uint partitionsY = DCLUSTER_ATLAS_HEIGHT / DCLUSTER_ATLAS_PARTITION_SIZE;

	uint2 partitionCoord;
	partitionCoord.x = partitionIdx % partitionsX;
	partitionCoord.y = partitionIdx / partitionsX;

	uv += float2(partitionCoord);
	uv /= float2(partitionsX, partitionsY);
	return uv;
}

// distance_cluster.fx:84-128
uint GetMaterialType(uint materialIdx) { return cClusterMaterialBuffer[materialIdx].Packed0 & 0xf; }
uint GetPartitionIdx(uint materialIdx) { return (cClusterMaterialBuffer[materialIdx].Packed0 >> 4) & 0xffff; }

// Packed0 bits 20..31 are documented as unused (distance_cluster.fx:38). This port carries the
// prop's terrain-tint flags there - bits 20..23 = the same bits PropGpuMesh.TerrainFlags uses
// (1 use tint, 8 boost, 4 adapt) and bits 24..31 = cTerrainTintIntensity * 255 - so a Plant cluster
// multiplies the island tint exactly as prop_plant.fx:473-490 does.
uint GetMaterialTintFlags(uint materialIdx) { return (cClusterMaterialBuffer[materialIdx].Packed0 >> 20) & 0xf; }
float GetMaterialTintIntensity(uint materialIdx)
{
	uint b = (cClusterMaterialBuffer[materialIdx].Packed0 >> 24) & 0xff;
	return b == 0u ? 1.0f : (float)b / 255.0f;
}

// Prop.hlsl:510-537 / functions_terrain.fxh UncompressTintColor, the same decode the terrain and
// the per-instance props run: YCC sample, chroma offset, the YCCtoRGB rows, gamma, scale, the
// cBoostTerrainTinting contrast filter and the cTerrainTintIntensity blend.
float3 ClusterSampleTint(float3 positionWS, uint flags, float intensity)
{
	float3 tintYcc = cClusterTintAtlasTex.Sample(cLinearClampSampler, positionWS.xz * propTintAtlas.xy).rgb;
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
	if ((flags & 8u) != 0u)
	{
		tint = clamp(lerp(float3(0.5f, 0.5f, 0.5f), tint, 4.0f) * 0.7f, 0.0f, 2.0f);
	}
	return lerp(float3(1.0f, 1.0f, 1.0f), tint, intensity);
}

float3 GetMaterialColor(uint materialIdx)
{
	uint c = cClusterMaterialBuffer[materialIdx].Color;
	float3 result;
	result.r = c & 2047;
	result.g = (c >> 11) & 2047;
	result.b = (c >> 22) & 1023;
	result /= float3(2047, 2047, 1023);
	return result * 2;
}

float GetGlossFactor(uint materialIdx)
{
	float g = (cClusterMaterialBuffer[materialIdx].Params0 & 0xff) / 255.0;
	return g * 2;
}

// Prop.hlsl:57-100, the shipped functions_scattering.fxh port the props already run, so the
// aerial perspective of a cluster matches the props beside it.
float ClusterAbsPowScalar(float x, float y) { return (abs(x) == 0.0f && y == 0.0f) ? 1.0f : pow(abs(x), y); }
float3 ClusterAbsPow(float3 x, float3 y) { return float3(ClusterAbsPowScalar(x.x, y.x), ClusterAbsPowScalar(x.y, y.y), ClusterAbsPowScalar(x.z, y.z)); }

float3 ClusterSkyOptimizationFactor() { return float3(0.0f, propCamPosition.y * 0.0008f, 0.0f); }

float3 ClusterComputeSkyColor(float3 normViewDirection, float3 scatteringDepth)
{
	normViewDirection = normalize(normViewDirection + ClusterSkyOptimizationFactor());
	float horizonColorAmount = 1.0f - saturate((normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor);
	float viewDotLight = dot(normViewDirection, -lightDirection.xyz);
	float viewDotLightSat = saturate(viewDotLight);
	float illumination = 0.5f + viewDotLightSat * viewDotLightSat * viewDotLightSat * (propDayNight.z + propDayNight.w * 1.2f);
	float3 horizonLerpFactors = ClusterAbsPow(horizonColorAmount.xxx, cScatteringHorizonFalloff) * scatteringDepth;
	float3 outColor = lerp(cScatteringZenithColor, cScatteringHorizonColor, horizonLerpFactors) * illumination;
	float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * pow(saturate(propTimeOfDay.y + propDayNight.w), 0.2f);
	float3 sunAmount = ClusterAbsPow(scatteringDepth, 30.0f.xxx);
	outColor += cScatteringSunColor * ClusterAbsPow(sunColorAmount.xxx, cScatteringSunFalloff) * sunAmount;
	return outColor;
}

void ClusterComputeScattering(float3 positionWS, out float3 extinction, out float3 inscattering)
{
	float3 viewDirWS = positionWS - propCamPosition.xyz;
	float viewDist = length(viewDirWS);
	viewDirWS = viewDist > 1e-6f ? viewDirWS / viewDist : float3(0.0f, 0.0f, 1.0f);
	float3 scatteringDepth = saturate((viewDist.xxx - cScatteringStart) * cScatteringFactor);
	float3 scatteredColor = ClusterComputeSkyColor(viewDirWS, scatteringDepth);
	scatteringDepth = saturate(scatteringDepth * cScatteringIntensity);
	float3 scatterAmount = ClusterAbsPow(scatteringDepth, cScatteringDistanceFalloff);
	extinction = 1.0f - scatterAmount;
	inscattering = scatterAmount * scatteredColor;
}

// Prop.hlsl:300-310, the shipped shadow test (functions_shadow.fxh). cMtxShadowVP,
// cShadowMapSize and cShadowDepthBias come from the same b2 block the prop pass writes.
float ClusterShadowFactor(float3 positionWS)
{
	float4 shadowCoord = mul(float4(positionWS, 1.0f), cMtxShadowVP);
	float2 uv = shadowCoord.xy;
	if (any(uv < 0.0f) || any(uv > 1.0f))
	{
		return 1.0f;
	}
	return cClusterShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv, shadowCoord.z - cShadowDepthBias);
}

// distance_cluster.fx:132-136
struct VSInDistanceCluster
{
	uint Packed0 : POSITION;
	uint Packed1 : TEXCOORD0;
};

struct VSOutDistanceCluster
{
	float4 PositionPS : SV_Position;
	float3 PositionWS : TEXCOORD0;
	float2 TexCoord : TEXCOORD1;
	float3 Extinction : TEXCOORD2;
	float3 Inscattering : TEXCOORD3;
	nointerpolation float4 Misc : TEXCOORD4; // xyz colour, w material index
};

// distance_cluster.fx:158-226
void VSCluster(VSInDistanceCluster input, out VSOutDistanceCluster output)
{
	// :160-170, 8|6|8 bits per component to (-1, 1)
	float3 positionOS;
	positionOS.x = (input.Packed0) & 255;
	positionOS.y = (input.Packed0 >> 8) & 63;
	positionOS.z = (input.Packed0 >> 14) & 255;
	positionOS /= float3(255, 63, 255);
	positionOS = positionOS * 2 - 1;

	// :172-179, colour in 6|6|5 bits, (0, 1) -> (0, 2)
	float3 vtxColor;
	vtxColor.r = ((input.Packed1) & 63) / 63.0;
	vtxColor.g = ((input.Packed1 >> 6) & 63) / 63.0;
	vtxColor.b = ((input.Packed1 >> 13) & 31) / 31.0;
	vtxColor *= 2;

	// :181-182
	uint materialIdx = (input.Packed1 >> 18) & 0x3fff;

	// :184-190, the same 10 bits FUN_141cd3a30 wrote; the shipped shader reads them as the UV,
	// which is what this port writes (the engine write path is recorded as normal halves in
	// ENGINE-1800.md, but the shipped shader is authoritative).
	float2 texCoord;
	texCoord.x = (input.Packed0 >> 22) & 31;
	texCoord.y = (input.Packed0 >> 27) & 31;
	texCoord /= 31;

	float3 materialColor = GetMaterialColor(materialIdx);
	uint materialType = GetMaterialType(materialIdx);

	// :200
	float3 color = pow(saturate(vtxColor * materialColor), 2.2f); // GammaToLinear

	// :202
	float3 positionWS = positionOS * cClusterScaleWS.xyz + cClusterPositionWS.xyz;

	// :205-209 (DCM_DECAL). The height sample is the prop shader's cPropHeightTex; a decal is not
	// merged into a cluster by this port (ClusterBuilder keeps decals on the per-instance path), so
	// this arm only keeps the shipped geometry rule.
	if (materialType == DCM_DECAL)
	{
		positionWS.y += 0.05f;
	}

	output.PositionPS = mul(float4(positionWS, 1), viewProjection);
	output.PositionWS = positionWS;
	output.TexCoord = texCoord;
	output.Misc = float4(color, (float)materialIdx);

	ClusterComputeScattering(positionWS, output.Extinction, output.Inscattering);
}

// distance_cluster.fx:230-349
float4 PSCluster(VSOutDistanceCluster input) : SV_Target
{
	float3 objectColor = input.Misc.xyz;
	uint materialIdx = (uint)input.Misc.w;

	float2 texCoord = input.TexCoord;
	float2 dx = ddx(texCoord);
	float2 dy = ddy(texCoord);

	// :240-250, keep bilinear sampling inside the tile
	{
		float2 uvAbsDeriv = abs(dx) + abs(dy);
		float uvMaxDeriv = max(uvAbsDeriv.x, uvAbsDeriv.y) * 0.5;
		uvMaxDeriv = min(uvMaxDeriv, 0.5);
		texCoord = max(texCoord, uvMaxDeriv);
		texCoord = min(texCoord, 1.0 - uvMaxDeriv);
	}

	uint partitionIdx = GetPartitionIdx(materialIdx);
	texCoord = LocalToAtlasTexCoords(texCoord, partitionIdx);

	float materialType = GetMaterialType(materialIdx);
	float glossFactor = GetGlossFactor(materialIdx);

	// :263-271
	float3 normalWS = normalize(cross(ddx(input.PositionWS), ddy(input.PositionWS)));
	if (materialType == DCM_PLANT)
	{
		normalWS = normalize(lerp(normalWS, float3(0, 1, 0), 0.8));
	}

	float4 diffAlphaSample = cClusterDiffAlphaTex.SampleGrad(cLinearClampSampler, texCoord, dx, dy);
	float4 glossMetalSample = cClusterGlossMetalTex.SampleGrad(cLinearClampSampler, texCoord, dx, dy);
	diffAlphaSample.rgb = pow(saturate(diffAlphaSample.rgb), 2.2f); // GammaToLinear, :277

	float3 albedo = diffAlphaSample.rgb * objectColor;
	float alpha = diffAlphaSample.a * cClusterAlpha;

	// :282-311 plant arm, reproduced: the island tint map multiply (prop_plant.fx:473-490). The
	// cNoiseTex term (:294-306) is not bound and is printed as an omission.
	uint tintFlags = GetMaterialTintFlags(materialIdx);
	if (materialType == DCM_PLANT && (tintFlags & 1u) != 0u && propTintParams.w > 0.5f)
	{
		albedo *= ClusterSampleTint(input.PositionWS, tintFlags, GetMaterialTintIntensity(materialIdx));
	}
	albedo *= 0.7f; // :315

	// :319-331, the prop path's lighting (Prop.hlsl:493-606) with the cluster's own gloss/metal.
	float3 lightDirWS = -lightDirection.xyz;
	// distance_cluster.fx:9 BRDF_DISABLE_SPEC_ON_ZERO_GLOSS: a Plant cluster carries gloss 0 (the
	// cluster material the build writes for DCM_PLANT), so no sun highlight lands on a foliage card.
	float gloss = materialType == DCM_PLANT ? 0.0f : saturate(glossMetalSample.r * glossFactor);
	float metallic = saturate(glossMetalSample.g);
	// The prop path's ambient is the prefiltered diffuse cube at mip 100 (functions_pbr_lighting.fxh:
	// 356-370, Prop.hlsl:493 EnvIrradiance(n) * ambientShare.rgb), not a hemisphere approximation.
	// ambientShare.w carries the cube lerp factor (cPrefilteredCubeMapLerpFac, functions_pbr_lighting
	// .fxh:21-36), written by the cluster pass from the same value the prop block uses.
	float3 envIrradiance = lerp(
		cClusterIrradiance0.SampleLevel(cLinearClampSampler, normalWS, 100.0f).rgb,
		cClusterIrradiance1.SampleLevel(cLinearClampSampler, normalWS, 100.0f).rgb,
		ambientShare.w);
	float3 ambientTerm = envIrradiance * ambientShare.rgb;
	float3 sunTerm = PI * diffuseShare.rgb * ClusterShadowFactor(input.PositionWS) * max(0.0001f, dot(normalWS, lightDirWS));
	float3 baseColor = saturate(albedo);
	float3 specularF0 = lerp(float3(0.04f, 0.04f, 0.04f), baseColor, metallic);
	float3 litColor = baseColor * (1.0f - metallic) * (ambientTerm + sunTerm);
	{
		float3 propRadiance = diffuseShare.rgb;
		float propNdotL = max(0.0001f, dot(normalWS, lightDirWS));
		float3 V = normalize(propCamPosition.xyz - input.PositionWS);
		float3 H = normalize(V + lightDirWS);
		float roughness = max(0.01f, 1.0f - gloss);
		float a = roughness * roughness;
		float nDotH = max(0.0001f, dot(normalWS, H));
		float dTmp = a / max(0.00000001f, nDotH * nDotH * (a * a - 1.0f) + 1.0f);
		float D = dTmp * dTmp * (1.0f / PI);
		float k = (roughness + 1.0f) * (roughness + 1.0f) / 8.0f;
		float nDotV = max(0.0001f, dot(normalWS, V));
		float Vis = (1.0f / (propNdotL * (1.0f - k) + k)) * (1.0f / (nDotV * (1.0f - k) + k));
		float vDotH = max(0.0001f, dot(V, H));
		float sphg = pow(2.0f, (-5.55473f * vDotH - 6.98316f) * vDotH);
		float3 F = specularF0 + (1.0f - specularF0) * sphg;
		float zeroGlossFactor = materialType == DCM_PLANT ? saturate(gloss / 0.25f) : 1.0f;
		litColor += (F * propRadiance) * ((PI / 4.0f) * D * Vis * propNdotL) * zeroGlossFactor;
	}

	litColor = litColor * input.Extinction + input.Inscattering; // :335

	clip(alpha - 0.5f); // :342 AlphaTest(alpha, 0.5)
	return float4(litColor / LDR_COMPRESS_FACTOR, 1.0f);
}
