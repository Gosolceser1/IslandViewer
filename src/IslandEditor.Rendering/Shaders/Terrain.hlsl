cbuffer Camera : register(b0)
{
	row_major float4x4 viewProjection;
	float3 lightOrColor; // terrain: direction toward the light; water: deep water colour
	float padding;
	float2 materialUvScale; // tint UV -> material UV (atlas world / grid world)
	float2 padding2;
	float3 ambientShare;
	float padding3;
	float3 diffuseShare;
	float padding4;
	float3 cameraPosition;
	float specCubeLog2; // cPrefilteredSpecCubeSizeLog2 (constants.fxh:135), log2 of the loaded cube edge
	// Post-effect tail constants, same block as the engine's (posteffect_aa_bloom.fx:458-500).
	// Both shipped values are UNKNOWN (docs/anno1800/engine/SHADER-SOURCE-MAP.md section 11.1), so the identity is
	// uploaded and the viewer prints a RenderOmission. The old fogDensity/fogColor fields are
	// gone: no shipped shader line reads them (docs/anno1800/audit/INVENTED-AUDIT.md P0-5).
	float darkeningFactor; // cDarkeningFactor, posteffect_aa_bloom.fx:461
	float gammaAdjust;     // cGammaAdjust, functions.fxh:124 GammaAdjust
	float lutEnabled;      // 1 when the shipped 32^3 colour-grading LUT is bound at t3
	float blueNoiseEnabled; // 1 when the shipped cBlueNoiseTex is bound at t4
	float cliffTilingRec;
	float cliffSlope;
	float cliffSharpness;
	float toneMappingEnabled;
	float exposure;
	float toneMapMaxLinear;
	float toneMapWhite;
	float lightScale;
	// The three cbPerFrame values the sky scattering reads, which the engine keeps at
	// +0x20 / +0x30 / +0x160 of its own per-frame block (constants.fxh:83, :84, :134). This
	// block carries them at the tail instead: 60 dwords total.
	float4 timeOfDay;              // x time of day, y IsDay, z DayProgress, w NightProgress
	float4 dayNight;               // x day ratio, y night ratio, z day value, w night value
	float3 lightDirectionUncapped; // direction the light travels, unclamped
	float irradianceLerp;      // cPrefilteredCubeMapLerpFac stand-in; 0 selects cube 0
};

// Tint decode, read from the shipped functions.fxh YCCtoRGB at run time (TintColorSettings).
// The shader has no 1.402/0.344/0.714/1.772/0.5/2.2 literal.
cbuffer TintColor : register(b3)
{
	float4 tintRow0;      // R = Y + CrFromCr * (Cr - offset)
	float4 tintRow1;      // G = Y + CbFromCb * (Cb - offset) + CrFromCrG * (Cr - offset)
	float4 tintRow2;      // B = Y + CbFromCbB * (Cb - offset)
	float chromaOffset;
	float gammaExponent;
	float tintScale;
	float tintPad;
};

// include/constants_scattering.fxh:18-33, register(b2), 0x70 bytes. Declaration order and
// packing are the shipped ones: each float3 shares its 16-byte register with the float after it.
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
	// <EnvironmentRotation> in radians about +Y, the engine's cMtxEnvironmentRotation
	// (GameLightSettings.EnvironmentRotationMatrix = CreateRotationY(angle)). The terrain
	// EnvIrradiance rotates the cube direction by it.
	float  cEnvironmentRotation;
	// Dwords 26/27 (padding before the shadow matrix): 1 / finest page span for the per-node
	// normal-page lookup, and 1 when the page array is bound.
	float  cPageNormalRecSpan;
	float  cPageNormalBound;
	// The viewer appends the shadow pass block at dwords 28..47 of the same 256-byte CBV
	// slot (ShadowPass.cs wiring block). The shipped cbShadow is register(b3), but the
	// terrain root signature is at 64/64 root DWORDs, so the tail is the only place it fits.
	row_major float4x4 cMtxShadowVP;
	float2 cShadowMapSize;
	float  cShadowDepthBias;
	float  cDepthRangeMax;
	// Dwords 48..51: the BUMP_ENABLED inputs (terrain.fxh:894-916,1172-1185). 1 / baked node span
	// (the node's TERRAIN_BAKED_TEX_SIZE texture covers one node), 0.5 * NORMAL_MAP_INTENSITY *
	// texSizeFactor * chunkSizeFactor, and 1 / TERRAIN_BAKED_TEX_SIZE. Intensity 0 = bump off.
	float  cBumpNodeRecSpan;
	float  cBumpIntensity;
	float  cBumpTexelSize;
	float  cBumpPad;
	// Dwords 52..54: cTrnRenderParams.y/.z/.w (constants_terrain.fxh:24) - parallax intensity,
	// self-shadow intensity, self-shadow length (terrain.fxh:894-897). Measured live 7 / 3 / 1.5.
	// 0 = NOT FOUND, and each effect is then skipped rather than guessed.
	float  cTerrainParallaxIntensity;
	float  cTerrainSelfShadowIntensity;
	float  cTerrainSelfShadowLength;
	// Dwords 55..60: the shoreline-wetness inputs (terrain.fxh:1426-1450). cWaterInfoMap's grid is
	// sampled at `positionWS.xz * cWaterInfoCoord` in the engine (functions_water.fxh:51) because its
	// map is session-wide and origin-aligned; the viewer binds only the island's own block, so the
	// mapping is `(worldXZ - origin) * 1/span`, exactly Water.hlsl's WaterInfo (the water pass reads
	// the same descriptor). All scalars, packed dword-sequentially from 55 like 48..54 above: the
	// terrain root signature has no free ROOT dword (64/64, Dx12Viewer.Pipelines.cs), so the tail of
	// this root CBV is the only place they fit. Written every frame by
	// Dx12Viewer.Terrain.WriteWaterInfoConstants.
	float  cWaterInfoRecX;    // 55  1 / (footprint maxX - minX)
	float  cWaterInfoRecZ;    // 56  1 / (footprint maxZ - minZ)
	float  cWaterInfoOriginX; // 57  footprint minX (world units)
	float  cWaterInfoOriginZ; // 58  footprint minZ (world units)
	float  cWaterInfoBound;   // 59  1 when cWaterInfoMap is bound at t25
	float  cWaterTimer;       // 60  cTimer.x (constants.fxh:81), render time in seconds
	float  cWaterInfoPad0;    // 61
	float  cWaterInfoPad1;    // 62
};

Texture2D tintTexture : register(t0);
Texture2D cliffTex : register(t2);
// posteffect_colorgrade.fx:8 shared Texture3D cLUTTexture0; 32^3 R8G8B8A8_UNORM, no mip
// (docs/anno1800/engine/ENGINE-ATMOSPHERE.md section 4.4).
Texture3D lutTexture : register(t3);
// cBlueNoiseTex (constants.fxh:313 "Small blue noise texture"), 32x32 R8_UNORM.
Texture2D blueNoiseTex : register(t4);
SamplerState tintSampler : register(s0);
// The engine samples the LUT with cLinearClampSampler (posteffect_colorgrade.fx:48), so this is
// a clamp sampler: a colour outside 0..1 must read the volume's edge texel, not wrap to the
// opposite face.
SamplerState lutSampler : register(s1);
// cAnisoMirrorSampler (DEFINESAMPLER(cAnisoMirrorSampler, ANISOTROPIC, MIRROR, NEVER, s9)
// (constants.fxh:359) with MaxAnisotropy = MAX_ANISOTROPY = 8 (defines.fxh:38, defines.fxh:257).
// The engine reads the baked terrain arrays with it (terrain.fxh:1060). The viewer's root
// signature has its own sampler numbering, so the slot here is s2; the engine block's s9 is
// the slot inside constants.fxh's DEFINESAMPLER list, not this signature.
SamplerState anisoMirrorSampler : register(s2);
// RT_SHADOW_DEPTH (docs/anno1800/engine/ENGINE-SHADOWS.md), R32_Float over the D32 depth resource.
Texture2D<float> cShadowMap : register(t6);
// cPrefilteredDiffuseCube0/1 (constants.fxh:327-328). The engine's registers are t19/t20;
// this signature's table is t0..t10, so the cubes sit at t9/t10. t7 stays the water depth
// SRV; t8 is unused by the per-pixel material path.
TextureCube irradiance0 : register(t9);
TextureCube irradiance1 : register(t10);
// cPrefilteredSpecularCube0/1 (constants.fxh) and cPrefilteredBRDF. t7 stays water depth,
// t8 gloss, t9/t10 diffuse irradiance. These three are appended.
TextureCube spec0 : register(t11);
TextureCube spec1 : register(t12);
Texture2D brdfTex : register(t13);
// Per-pixel terrain material path. cMaterialIDTex / cMaterialAlphaTex are the shipped
// RF_R32_UINT material map (functions_terrain_internal.fxh:54-87); the three arrays are the
// material DiffuseFileName / NormalFileName / SpecFileName maps (terrain_baking.fx:56-59).
// t19 is the per-material (Repetition, AlphaSharpness, GritEnabled, draw order) table, t20 the
// set's CliffNormalTexture and t21 the set's GritMap2 coverage (grit .r, cliff .g).
Texture2D<uint> materialIdTex : register(t14);
Texture2D<uint> materialAlphaTex : register(t15);
// t16..t18 (and t25) are no longer used: each material map is its own texture (below).
Texture2D<float4> materialParamsTex : register(t19);
Texture2D cliffNormalMap : register(t20);
Texture2D gritMapTex : register(t21);
Texture2D gritTex : register(t22);
// terrain.fxh:857-884 cNodeNormalMap: the per-node normal pages (csComputeNormalMap over the
// csSynthesize heights), resident slices only, and the page-cell -> slice+1 indirection.
Texture2DArray pageNormalTex : register(t23);
Texture2D<uint> pageIndirection : register(t24);
// cWaterInfoMap (functions_water.fxh:45-52): the island's WaterInfos grid, one R8G8B8A8 cell per
// two world units (0x141d19000) - r depth / small-vs-large wave set, g coast waves, b beach-vs-cliff,
// a static foam. t25 is a free register in this signature and the descriptor is the water pass's own
// SRV (WaterPass.InfoSrvSlot = 162, the first slot after the material-map array): the terrain table
// gains one range at that offset, which costs no root dword.
Texture2D<float4> waterInfoTex : register(t25);
// One texture per material and map, as Anno 1800 keeps them (each material's DiffuseFileName /
// NormalFileName / SpecFileName / HeightFileName is its own texture with the file's own size and
// mips, terrain_baking.fx:56-59,94-96; RD3D-TERRAIN-BAKE.md 7.3). space1 t0..t127 = map * 32 + id,
// map 0 diffuse, 1 normal, 2 spec, 3 height; 32 = the 5-bit id field (functions_terrain_internal.fxh:62-68).
Texture2D materialMaps[128] : register(t0, space1);

// Terrain bake slices (TERRAIN-BAKE-PORT.md): t26 = albedo.rgb + gloss, t27 = normal*0.5+0.5 +
// height, one 512^2 slice per selected quadtree node. t28 = indirection over the island at the
// floor-level cell size: low 12 bits slice+1 (0 = not baked), high 4 bits log2(node/cell).
Texture2DArray bakeAlbedoTex : register(t26);
Texture2DArray bakeNormalTex : register(t27);
Texture2D<uint> bakeIndirection : register(t28);

// include/functions.fxh:27-30 AbsPow = pow(abs(x), e). Declared here rather than beside the sky
// helpers because the shoreline wetness (terrain.fxh:1441-1447) is the first body that uses it.
//
// pow(0, 0) is 1 in the HLSL intrinsic's definition, but the hardware form exp2(e * log2(x)) is
// NaN for it (0 * -inf). The engine never reaches that case - its scattering block always carries
// non-zero colours and falloff exponents - but a session whose cbScattering is the neutral identity
// (extinction 1, in-scattering 0) does: ComputeSkyColorHelper's horizon term (:1378) and its sun
// term (:1391) both evaluate AbsPow(0, 0) when the falloff exponents are 0, the resulting NaN is
// carried in the interpolated Inscattering, and ApplyScattering (:1436) adds it to every surface's
// colour, so the whole frame goes NaN. Returning the intrinsic's documented value keeps the
// neutral block neutral (0 * anything = 0) instead of undefined. Non-zero operands are unchanged.
float AbsPow(float f, float e)
{
	return (abs(f) == 0.0f && e == 0.0f) ? 1.0f : pow(abs(f), e);
}

float3 AbsPow(float3 f, float3 e)
{
	return float3(AbsPow(f.x, e.x), AbsPow(f.y, e.y), AbsPow(f.z, e.z));
}

// functions_water.fxh:45-52 GetWaterInfos, sampled with cLinearClampSampler (:51 through
// defines.fxh:150 = SampleLevel) at LOD 0. This signature's s1 is that sampler (Pipelines.cs) and is
// the one Water.hlsl samples the same map with. The argument is the unmirrored world position the
// shipped call passes (nonMirroredPosWS): this shader's input.world is that value, and the
// reflection pass mirrors through the view matrix instead.
//
// Outside the island's own block the shipped session map holds the filler 0x0000ffff = (1,1,0,0)
// (0x141d18d70 dims, fill at 0x141d18dd4), the convention Water.hlsl WaterInfo() already returns:
// depth 1 (large wave set), coast waves 1, beach 0, no foam. Returning it here keeps the band's
// behaviour at the map edge identical to the water surface's, instead of clamping to a border texel
// that belongs to the island's opposite shore.
float4 WaterInfos(float2 worldXZ)
{
	float2 origin = float2(cWaterInfoOriginX, cWaterInfoOriginZ);
	float2 rec = float2(cWaterInfoRecX, cWaterInfoRecZ);
	if (cWaterInfoBound < 0.5f || rec.x <= 0.0f || rec.y <= 0.0f)
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	if (any(worldXZ < origin) || any(worldXZ >= origin + 1.0f / rec))
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	return waterInfoTex.SampleLevel(lutSampler, (worldXZ - origin) * rec, 0.0f);
}

float2 BakeGridWorld()
{
	uint matW, matH;
	materialAlphaTex.GetDimensions(matW, matH);
	return float2(matW, matH) / max(padding2, float2(1e-6f, 1e-6f));
}

bool BakedLookup(float2 xz, out float3 uvw)
{
	uvw = float3(0.0f, 0.0f, 0.0f);
	uint w, h;
	bakeIndirection.GetDimensions(w, h);
	if (w <= 1u || padding <= 0.5f)
	{
		return false;
	}
	float2 cellSize = BakeGridWorld() / float2(w, h);
	int2 cell = (int2)floor(xz / cellSize);
	if (cell.x < 0 || cell.y < 0 || cell.x >= (int)w || cell.y >= (int)h)
	{
		return false;
	}
	uint packed = bakeIndirection.Load(int3(cell, 0));
	if ((packed & 0xFFFu) == 0u)
	{
		return false;
	}
	float2 nodeSize = cellSize * (float)(1u << (packed >> 12));
	float2 origin = floor(xz / nodeSize) * nodeSize;
	uvw = float3((xz - origin) / nodeSize, (float)((packed & 0xFFFu) - 1u));
	return true;
}

// Levels between the node baked at xz and the bake floor (the indirection's level field, packed >> 12).
uint BakedLevelAboveFloor(float2 xz)
{
	uint w, h;
	bakeIndirection.GetDimensions(w, h);
	float2 cellSize = BakeGridWorld() / float2(w, h);
	int2 cell = clamp((int2)floor(xz / cellSize), int2(0, 0), int2((int)w - 1, (int)h - 1));
	return bakeIndirection.Load(int3(cell, 0)) >> 12;
}

// cAnisoWrapSampler (constants.fxh): the bake samples the material textures with it
// (terrain_baking.fx:85-106). s4 because the viewer's signature already uses s0-s3.
SamplerState anisoWrapSampler : register(s4);
// The material table (materialMaps, space1 t0..t127) read with the per-pixel path's sampler.
float4 SampleMaterialMap(uint map, uint id, float2 uv)
{
	return materialMaps[NonUniformResourceIndex(map * 32u + id)].Sample(anisoWrapSampler, uv);
}
// cLinearMirrorSampler (constants.fxh:355, LINEAR, MIRROR): the bump's baked height samples.
SamplerState linearMirrorSampler : register(s5);
// cLinearClampCmpSampler (constants.fxh:362), LESS_EQUAL.
SamplerComparisonState cShadowCmpSampler : register(s3);

// functions_shadow.fxh:389-394 / :315. The map stores the ortho's raw [0,1] depth (the
// viewer's ShadowPass writes that, not the engine's LinearStep(DepthRange, depthLS)), so the
// receiver compares with the bias ShadowPass.DepthBias already rescaled to those units.
float ShadowFactor(float3 positionWS)
{
	float4 shadowCoord = mul(float4(positionWS, 1.0f), cMtxShadowVP);
	float2 uv = shadowCoord.xy;
	if (any(uv < 0.0f) || any(uv > 1.0f))
	{
		return 1.0f;
	}
	float reference = shadowCoord.z - cShadowDepthBias;
	return cShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv, reference);
}

struct VSInput
{
	float3 position : POSITION;
	float3 color : COLOR;
	float2 uv : TEXCOORD0;
	float3 normal : NORMAL;
	// The shipped .tmc tangent (COLOR(2), terrain.fxh:486): the engine's tangent frame is built from it.
	float3 tangent : TANGENT;
};

// include/defines.fxh:5
#define PI 3.14159265358979323846f

// Definitions live with the scattering/sky block below; the terrain VS and PS call them.
void ComputeScattering(in float3 positionWS, out float3 extinction, out float3 inscattering);
void ApplyScattering(inout float3 color, in float3 extinction, in float3 inscattering, in float3 positionWS);

// include/functions_pbr_lighting.fxh:356-370, the USE_COMPLEX_LIGHTING branch. mip 100
// selects the last mip (defines.fxh:157 SampleLevel). The lerp is cPrefilteredCubeMapLerpFac
// (functions_pbr_lighting.fxh:35). The engine derives it from cDayNight (0x141e67d70..141e67db3);
// irradianceLerp is the viewer's PrefilteredCubeSelection stand-in until cDayNight's inputs are read.
float3 EnvIrradiance(float3 dir)
{
	// cMtxEnvironmentRotation is CreateRotationY(<EnvironmentRotation>): for a row vector,
	// x' = x*cos + z*sin, z' = -x*sin + z*cos. Applying it to the direction is equivalent to
	// the engine's mul(N, envRotation).
	float c = cos(cEnvironmentRotation);
	float s = sin(cEnvironmentRotation);
	float3 rotated = float3(c * dir.x + s * dir.z, dir.y, -s * dir.x + c * dir.z);
	float3 prefilteredDiffuse0 = irradiance0.SampleLevel(lutSampler, rotated, 100.0f).rgb;
	float3 prefilteredDiffuse1 = irradiance1.SampleLevel(lutSampler, rotated, 100.0f).rgb;
	return lerp(prefilteredDiffuse0, prefilteredDiffuse1, irradianceLerp);
}

struct VSOutput
{
	float4 position : SV_Position;
	float3 color : COLOR;
	float2 uv : TEXCOORD0;
	float3 normal : NORMAL;
	float3 tangentWS : TANGENT;
	float3 world : TEXCOORD1;
	// include/terrain.fxh:500-501, the two scattering interpolators.
	float3 extinction : TEXCOORD2;
	float3 inscattering : TEXCOORD3;
};

VSOutput VSMain(VSInput input)
{
	VSOutput output;
	output.position = mul(float4(input.position, 1.0f), viewProjection);
	output.color = input.color;
	output.uv = input.uv;
	output.normal = input.normal;
	output.tangentWS = input.tangent;
	output.world = input.position;
	// include/terrain.fxh:610 ComputeScattering(positionWS, output.Extinction.xyz, output.Inscattering)
	ComputeScattering(input.position, output.extinction, output.inscattering);
	return output;
}

// ---------------------------------------------------------------------------------------
// Scene colour, and nothing else. Every shipped surface shader ends with
// `output.Color = CompressLDR(output.Color)` - include/terrain.fxh:1731, sky.fx:233,
// water_ocean.fx:831, prop_simple_pbr.fx:238 - because the whole post-effect tail (bloom,
// tone map, dither, gamma, colour grading) is a separate full-screen pass that runs
// afterwards (default.pfx:12-41 -> psBloomCombineAA). The viewer used to run that tail inside
// every surface shader; it now runs where the engine runs it, in the combine pass.
// include/functions.fxh:85-91, the `#ifdef HDR_ENABLED` branch the game runs (live define list
// at 0x1462bc728): the main MRT holds the colour unscaled. The target is R16G16B16A16_Float.
// ---------------------------------------------------------------------------------------
#define LDR_COMPRESS_FACTOR 1.0

float4 SceneColour(float3 linearColor)
{
	return float4(linearColor / LDR_COMPRESS_FACTOR, 1.0f);
}

// functions_pbr_lighting.fxh:401-461, verbatim (GameLighting.hlsli:95-117).
float D_GGX(float ndh, float roughness)
{
	roughness = max(0.01f, roughness);
	float alpha = roughness * roughness;
	float tmp = alpha / max(0.00000001f, (ndh * ndh * (alpha * alpha - 1.0f) + 1.0f));
	return tmp * tmp * (1.0f / PI);
}

float G1(float ndw, float k) { return 1.0f / (ndw * (1.0f - k) + k); }

float Vis_Schlick(float ndl, float ndv, float roughness)
{
	float k = roughness + 1.0f;
	k = k * k;
	k /= 8.0f;
	return G1(ndl, k) * G1(ndv, k);
}

float3 Fresnel_Schlick_Spherical(float cosT, float3 F0)
{
	float sphg = pow(2.0f, (-5.55473f * cosT - 6.98316f) * cosT);
	return F0 + (float3(1.0f, 1.0f, 1.0f) - F0) * sphg;
}

// ---------------------------------------------------------------------------------------
// Per-pixel material path. These are the shipped functions, not a viewer model:
//   BlendSplat              functions_terrain.fxh:25-32
//   GetTriPlanarWeights     functions_terrain.fxh:37-51
//   TransformTriPlanar...   functions_terrain.fxh:56-91
//   SampleMaterialIDs/Alphas functions_terrain_internal.fxh:54-87
//   GetMaterialCoverageInfo functions_terrain_internal.fxh:107-141
//   GetCoverageFromInfo     functions_terrain_internal.fxh:147-170
//   SampleTextures          fx/terrain_baking.fx:77-137
// ---------------------------------------------------------------------------------------
float BlendSplat(float diffuseAlpha, float coverage, float sharpness)
{
	return saturate(sharpness * (saturate(diffuseAlpha) - 1.0f) + (sharpness + 1.0f) * coverage);
}

// functions_terrain.fxh:671-679, verbatim. The Arctic surface gives the spec map a different
// meaning: .r is "iciness" and .g "snowness", and the gloss is one of two fixed values instead of
// the map's red channel. Only compiled when the island's material set says ShaderType 1.
float GetArcticTerrainGloss(float ice, float snow)
{
	float gloss = 0.0f;
	gloss = lerp(gloss, 0.75f, snow);
	gloss = lerp(gloss, 0.8f, ice);
	return gloss;
}

float3 GetTriPlanarWeights(float3 vertexNormalWS, float diffAlphaX, float diffAlphaY, float diffAlphaZ)
{
	float3 w = abs(vertexNormalWS.xyz);
	w = pow(w, 16.0f * float3(diffAlphaX, diffAlphaY, diffAlphaZ));
	float weightSum = w.x + w.y + w.z;
	return weightSum > 1e-6f ? w / weightSum : float3(0.0f, 1.0f, 0.0f);
}

void TransformTriPlanarNormalMapsToWS(inout float3 normSampleX, inout float3 normSampleY, inout float3 normSampleZ, float3 geometryNormalWS)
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

	float3x3 tangentMtxX;
	tangentMtxX[0] = signX * tangentX;
	tangentMtxX[1] = geometryNormalWS;
	tangentMtxX[2] = bitangentX;

	float3x3 tangentMtxY;
	tangentMtxY[0] = tangentY;
	tangentMtxY[1] = geometryNormalWS;
	tangentMtxY[2] = bitangentY;

	float3x3 tangentMtxZ;
	tangentMtxZ[0] = -signZ * tangentZ;
	tangentMtxZ[1] = geometryNormalWS;
	tangentMtxZ[2] = bitangentZ;

	normSampleX = normalize(mul(normSampleX, tangentMtxX));
	normSampleY = normalize(mul(normSampleY, tangentMtxY));
	normSampleZ = normalize(mul(normSampleZ, tangentMtxZ));
}

struct MatCoverageInfo
{
	uint3 matIDs1[4];
	uint3 matIDs2[4];
	float3 alphas1[4];
	float3 alphas2[4];
	float4 bilerp;
};

MatCoverageInfo GetMaterialCoverageInfo(float2 texCoord, uint matIDBlockSize, uint2 mapSize, uint2 blockGridSize)
{
	MatCoverageInfo result;
	uint2 base = (uint2)texCoord;
	float2 fuv = frac(texCoord);
	result.bilerp = float4((1.0f - fuv.x) * (1.0f - fuv.y), fuv.x * (1.0f - fuv.y), (1.0f - fuv.x) * fuv.y, fuv.x * fuv.y);

	[unroll]
	for (int i = 0; i < 4; i++)
	{
		uint2 offset = uint2(i & 1, i >> 1);
		uint2 t = min(base + offset, mapSize - 1u);
		uint2 block = min(t / matIDBlockSize, blockGridSize - 1u);
		uint packedMatIDs = materialIdTex.Load(int3((int2)block, 0)).r;
		uint packedAlphas = materialAlphaTex.Load(int3((int2)t, 0)).r;

		result.matIDs1[i].x = (packedMatIDs) & 31u;
		result.matIDs1[i].y = (packedMatIDs >> 5) & 31u;
		result.matIDs1[i].z = (packedMatIDs >> 10) & 31u;
		result.matIDs2[i].x = (packedMatIDs >> 15) & 31u;
		result.matIDs2[i].y = (packedMatIDs >> 20) & 31u;
		result.matIDs2[i].z = (packedMatIDs >> 25) & 31u;

		result.alphas1[i].x = float((packedAlphas) & 31u) / 31.0f;
		result.alphas1[i].y = float((packedAlphas >> 5) & 31u) / 31.0f;
		result.alphas1[i].z = float((packedAlphas >> 10) & 31u) / 31.0f;
		result.alphas2[i].x = float((packedAlphas >> 15) & 31u) / 31.0f;
		result.alphas2[i].y = float((packedAlphas >> 20) & 31u) / 31.0f;
		result.alphas2[i].z = float((packedAlphas >> 25) & 31u) / 31.0f;
	}
	return result;
}

// functions_terrain_internal.fxh:147-170. Sums a material's alphas over the 6 slots of the
// 2x2 material-map texels, weighted by the bilinear factors. This is the engine's coverage,
// the value psBakeSplat passes to BlendSplat.
float GetCoverageFromInfo(uint materialID, MatCoverageInfo info)
{
	float coverage = 0.0f;
	[unroll]
	for (int i = 0; i < 4; i++)
	{
		float3 isMatIDMask1 = float3(info.matIDs1[i] == materialID);
		float3 isMatIDMask2 = float3(info.matIDs2[i] == materialID);
		coverage += dot(isMatIDMask1 * info.alphas1[i] * info.bilerp[i], float3(1.0f, 1.0f, 1.0f));
		coverage += dot(isMatIDMask2 * info.alphas2[i] * info.bilerp[i], float3(1.0f, 1.0f, 1.0f));
	}
	return coverage;
}

// fx/terrain_baking.fx:77-137. texCoord is PositionWS / Repetition with V flipped
// (terrain_baking.fx:317-320). The normal is returned in WORLD space through the shipped
// TransformTriPlanarNormalMapsToWS; the runtime composes the baked tangent-space normal with
// the mesh TBN (terrain.fxh:888-891), which is the same result when the bake target is read
// back (the viewer used to do that through a CPU atlas).
void SampleMaterialTextures(uint materialID, uint flags, float3 positionWS, float3 geometryNormalWS,
	out float4 diff, out float3 gloss, out float3 norm)
{
	float4 params = materialParamsTex.Load(int3((int)materialID, 0, 0));
	float repetition = params.x;
	if (repetition <= 0.0f)
	{
		// The material id has no shipped surface. The caller skips it before this call;
		// this is only a defensive zero so no fabricated colour enters the composite.
		diff = float4(0.0f, 0.0f, 0.0f, 0.0f);
		gloss = float3(0.0f, 0.0f, 0.0f);
		norm = geometryNormalWS;
		return;
	}
	float3 texCoord = positionWS / repetition;
	texCoord.y = -texCoord.y;

	float2 texCoordZY = texCoord.zy;
	float2 texCoordXZ = texCoord.xz * float2(1.0f, -1.0f);
	float2 texCoordXY = texCoord.xy;

	float4 diffX = SampleMaterialMap(0u, materialID, texCoordZY);
	float4 diffY = SampleMaterialMap(0u, materialID, texCoordXZ);
	float4 diffZ = SampleMaterialMap(0u, materialID, texCoordXY);

	float3 w = GetTriPlanarWeights(geometryNormalWS, diffX.a, diffY.a, diffZ.a);
	diff = w.x * diffX + w.y * diffY + w.z * diffZ;

	// bit1: NormalFileName resolved; bit2: SpecFileName resolved. A missing map is not
	// replaced by a flat/black texture; the contribution is simply not sampled.
	if ((flags & 2u) != 0u)
	{
		float3 normX = SampleMaterialMap(1u, materialID, texCoordZY).xyz;
		float3 normY = SampleMaterialMap(1u, materialID, texCoordXZ).xyz;
		float3 normZ = SampleMaterialMap(1u, materialID, texCoordXY).xyz;
		TransformTriPlanarNormalMapsToWS(normX, normY, normZ, geometryNormalWS);
		norm = normalize(w.x * normX + w.y * normY + w.z * normZ);
	}
	else
	{
		norm = geometryNormalWS;
	}

	if ((flags & 4u) != 0u)
	{
		float3 glossX = SampleMaterialMap(2u, materialID, texCoordZY).rgb;
		float3 glossY = SampleMaterialMap(2u, materialID, texCoordXZ).rgb;
		float3 glossZ = SampleMaterialMap(2u, materialID, texCoordXY).rgb;
		gloss = w.x * glossX + w.y * glossY + w.z * glossZ;
	}
	else
	{
		gloss = float3(0.0f, 0.0f, 0.0f);
	}
}

// The baked height a node texture would hold at positionWS: the shipped SampleTextures height
// (triplanar .r, terrain_baking.fx:94-96,131-134) composited with the same per-material splat
// alpha and order as the albedo (terrain_baking.fx:361-364, sequential "over"). A material
// without a HeightFileName map contributes 0.5, the shader's own #else value (:98-100).
// functions_terrain_internal.fxh:183-190 GetGritCoverage, for a GritEnabled splat (terrain_baking.fx:452).
float GritSplatAlpha(uint id, float normalY)
{
	uint width, height;
	materialParamsTex.GetDimensions(width, height);
	float4 grit = materialParamsTex.Load(int3((int)(id + width / 2u), 0, 0));
	if (grit.z < 0.5f)
	{
		return 1.0f;
	}
	return pow(saturate(1.0f - saturate(abs(grit.x - normalY)) + grit.y), 16.0f);
}

float CompositeHeightAt(float3 positionWS, float3 geometryNormalWS, uint blockSize, uint2 matSize, uint2 idSize)
{
	float2 matCoord = positionWS.xz * padding2;
	MatCoverageInfo info = GetMaterialCoverageInfo(matCoord, blockSize, matSize, idSize);
	uint2 centre = min((uint2)max(matCoord, 0.0f), matSize - 1u);
	uint packedIds = materialIdTex.Load(int3((int2)min(centre / blockSize, idSize - 1u), 0)).r;
	uint ids[6];
	float order[6];
	[unroll]
	for (int i = 0; i < 6; i++)
	{
		ids[i] = (packedIds >> (5 * i)) & 31u;
		order[i] = materialParamsTex.Load(int3((int)ids[i], 0, 0)).w;
	}
	[unroll]
	for (int pass = 0; pass < 6; pass++)
	{
		[unroll]
		for (int j = 0; j < 5; j++)
		{
			if (order[j] > order[j + 1])
			{
				float orderSwap = order[j]; order[j] = order[j + 1]; order[j + 1] = orderSwap;
				uint idSwap = ids[j]; ids[j] = ids[j + 1]; ids[j + 1] = idSwap;
			}
		}
	}
	float height = 0.0f;
	[unroll]
	for (int k = 0; k < 6; k++)
	{
		uint id = ids[k];
		float4 params = materialParamsTex.Load(int3((int)id, 0, 0));
		if (params.x <= 0.0f)
		{
			continue;
		}
		float coverage = GetCoverageFromInfo(id, info);
		if (coverage < 0.02f) // terrain_baking.fx:107
		{
			continue;
		}
		float3 texCoord = positionWS / params.x;
		texCoord.y = -texCoord.y;
		float2 uvZY = texCoord.zy;
		float2 uvXZ = texCoord.xz * float2(1.0f, -1.0f);
		float2 uvXY = texCoord.xy;
		float aX = SampleMaterialMap(0u, id, uvZY).a;
		float aY = SampleMaterialMap(0u, id, uvXZ).a;
		float aZ = SampleMaterialMap(0u, id, uvXY).a;
		float3 w = GetTriPlanarWeights(geometryNormalWS, aX, aY, aZ);
		float h = 0.5f;
		if ((((uint)params.z) & 8u) != 0u)
		{
			h = w.x * SampleMaterialMap(3u, id, uvZY).r
			  + w.y * SampleMaterialMap(3u, id, uvXZ).r
			  + w.z * SampleMaterialMap(3u, id, uvXY).r;
		}
		float a = BlendSplat(w.x * aX + w.y * aY + w.z * aZ, coverage, params.y);
		if ((((uint)params.z) & 1u) != 0u)
		{
			a *= GritSplatAlpha(id, geometryNormalWS.y);
		}
		height = lerp(height, h, a);
	}
	return height;
}

// The view-independent half of the terrain surface: the engine's bake (psBakeSplat /
// psBakeGritSplat, terrain_baking.fx) - material splat, cliff normal and grit albedo, from
// world position and geometry normal only. PSMain calls it per pixel; the bake pass calls it
// once per texel of a node slice. Everything camera-dependent (FIX_BACKWARD_NORMALS, the
// height bump's ddx/ddy, tint, lighting, scattering) stays in PSMain.
struct TerrainComposite
{
	float3 albedo;     // sRGB material composite (grit included)
	float3 normal;     // world-space material normal with the cliff normal on top
	float gloss;
	float coverage;    // accumulated splat alpha; 0 = no material reached this point
	uint blockSize;
	uint2 matSize;
	uint2 idSize;
};

TerrainComposite ComposeTerrainMaterials(float3 world, float3 geometryNormal, float3 tangentWS, float3 bitangentWS)
{
	uint matW, matH;
	materialAlphaTex.GetDimensions(matW, matH);
	uint idW, idH;
	materialIdTex.GetDimensions(idW, idH);
	uint blockSize = (uint)max(1.0f, padding3);
	float2 matCoord = world.xz * padding2;
	MatCoverageInfo info = GetMaterialCoverageInfo(matCoord, blockSize, uint2(matW, matH), uint2(idW, idH));

	// The engine's composite, not the preview tool's approximation:
	//   coverage per material id  functions_terrain_internal.fxh:147-170
	//   splat alpha               BlendSplat(diffuse.a, coverage, AlphaSharpness), terrain_baking.fx:361
	//   order                     the set's two splat loops, GritEnabled 0 then 1
	//                             (0x141de6f50 / 0x141de70be)
	uint2 centre = min((uint2)matCoord, uint2(matW - 1u, matH - 1u));
	uint packedIds = materialIdTex.Load(int3((int2)min(centre / blockSize, uint2(idW - 1u, idH - 1u)), 0)).r;
	uint ids[6];
	ids[0] = (packedIds) & 31u;
	ids[1] = (packedIds >> 5) & 31u;
	ids[2] = (packedIds >> 10) & 31u;
	ids[3] = (packedIds >> 15) & 31u;
	ids[4] = (packedIds >> 20) & 31u;
	ids[5] = (packedIds >> 25) & 31u;
	float order[6];
	[unroll]
	for (int i = 0; i < 6; i++)
	{
		order[i] = materialParamsTex.Load(int3((int)ids[i], 0, 0)).w;
	}
	[unroll]
	for (int pass = 0; pass < 6; pass++)
	{
		[unroll]
		for (int j = 0; j < 5; j++)
		{
			if (order[j] > order[j + 1])
			{
				float orderSwap = order[j];
				order[j] = order[j + 1];
				order[j + 1] = orderSwap;
				uint idSwap = ids[j];
				ids[j] = ids[j + 1];
				ids[j + 1] = idSwap;
			}
		}
	}

	float3 materialAlbedo = float3(0.0f, 0.0f, 0.0f);
	float3 materialNormal = geometryNormal;
	float materialGloss = 0.0f;
	// The composited spec map's .r/.g. Only the Arctic model reads them (ice/snow); the temperate
	// surface uses .r as gloss, which is what materialGloss already carries.
	float2 specRG = float2(0.0f, 0.0f);
	float coverageAlpha = 0.0f;
	[unroll]
	for (int slot = 0; slot < 6; slot++)
	{
		uint id = ids[slot];
		float4 materialParams = materialParamsTex.Load(int3((int)id, 0, 0));
		if (materialParams.x <= 0.0f)
		{
			// The map names an id the material set does not resolve. No fabricated
			// texture or colour: the slot is skipped.
			continue;
		}
		float coverage = GetCoverageFromInfo(id, info);
		// terrain_baking.fx:107 `clip(coverage - 0.02)`.
		if (coverage < 0.02f)
		{
			continue;
		}
		float4 diff;
		float3 g;
		float3 nrm;
		SampleMaterialTextures(id, (uint)materialParams.z, world, geometryNormal, diff, g, nrm);
		float sharpness = materialParams.y;
		float a = BlendSplat(diff.a, coverage, sharpness);
		// psBakeGritSplat (terrain_baking.fx:445-459): the mask reads the normal baked by the first
		// splat loop, and this loop has no normal output (PSOutGritBaking).
		bool gritSplat = (((uint)materialParams.z) & 1u) != 0u;
		if (gritSplat)
		{
			a *= GritSplatAlpha(id, materialNormal.y);
		}
		materialAlbedo = lerp(materialAlbedo, diff.rgb, a);
		if (!gritSplat)
		{
			materialNormal = normalize(lerp(materialNormal, nrm, a));
		}
		materialGloss = lerp(materialGloss, g.r, a);
		specRG = lerp(specRG, g.rg, a);
		coverageAlpha = coverageAlpha + a * (1.0f - coverageAlpha);
	}

	// Cliff normal (terrain.fxh:1098-1167): dual-planar YZ/XY, its own coverage from the
	// cliff diffuse alpha and the set's GritMap2 .g, then blended on top of the material
	// normal. The cliff diffuse is not composited: psTerrain passes sampleCliff = false
	// (terrain.fxh:1264), so the cliff layer is normal-only on terrain. The block only
	// runs when the cliff diffuse, its normal and the GritMap2 all resolved.
	float2 gridWorld = float2(matW, matH) / max(padding2, float2(1e-6f, 1e-6f));
	float2 gritUv = world.xz / gridWorld;
	float4 gritCoverage = float4(0.0f, 0.0f, 0.0f, 0.0f);
	// The two coverage values BlendTerrainGrit returns (functions_terrain.fxh:369/:396/:450/:470).
	// Declared outside their blocks because the Arctic spec adjustment (AdjustArcticTerrainSpecOnGrit)
	// reads them after the splat loops, exactly where the shipped shader calls it (terrain.fxh:1264).
	float cliffCoverage = 0.0f;
	float gritWeight = 0.0f;
	if (padding4 > 0.0f || cliffTilingRec > 0.0f)
	{
		gritCoverage = gritMapTex.Sample(anisoMirrorSampler, gritUv);
	}
	if (cliffTilingRec > 0.0f)
	{
	float2 uvX = float2(-world.y * cliffTilingRec, world.z * cliffTilingRec);
	float2 uvZ = float2(world.x * cliffTilingRec, world.y * cliffTilingRec);
	float4 cliffAlphaX = cliffTex.Sample(anisoWrapSampler, uvX);
	float4 cliffAlphaZ = cliffTex.Sample(anisoWrapSampler, uvZ);
	float3 cliffNormalX = cliffNormalMap.Sample(anisoWrapSampler, uvX).xyz * 2.0f - 1.0f;
	float3 cliffNormalZ = cliffNormalMap.Sample(anisoWrapSampler, uvZ).xyz * 2.0f - 1.0f;
	float horizontal = length(geometryNormal.xz);
	float c = horizontal > 1e-6f ? abs(geometryNormal.z) / horizontal : 0.0f;
	// terrain.fxh:1125-1131 and 06_psTerrain.asm:525-537: l = saturate(4c - 1.5),
	// w = AbsPow(float2(1-l, l), 16 * float2(aX, aZ)).
	float l = saturate(4.0f * c - 1.5f);
	float weightX = pow(abs(1.0f - l), 16.0f * saturate(cliffAlphaX.a));
	float weightZ = pow(abs(l), 16.0f * saturate(cliffAlphaZ.a));
	// terrain.fxh:1133-1135 normalises the pair by its SUM (a convex combination). The shipped
	// code has no length/normalize call here. The choice cancels inside the normalise() below for
	// the normal, but not for the coverage alpha at :765, which is linear in these weights.
	float weightSum = weightX + weightZ;
	if (weightSum > 1e-6f)
	{
		weightX /= weightSum;
		weightZ /= weightSum;
	}
	else
	{
		weightX = 1.0f;
		weightZ = 0.0f;
	}
	float3 cliffCombined = normalize(cliffNormalX * weightX + cliffNormalZ * weightZ);
	cliffCombined.z *= 0.5f; // terrain.fxh:1157
	cliffCombined = normalize(cliffCombined);
	cliffCoverage = BlendSplat(cliffAlphaX.a * weightX + cliffAlphaZ.a * weightZ, gritCoverage.g, cliffSharpness);
	cliffCoverage *= 1.0f - pow(saturate(geometryNormal.y + cliffSlope), 16.0f);
	// The cliff block runs on the mesh tangent frame the vertex carries (COLOR(2), terrain.fxh:561-572),
	// not on the inferred -X frame it used before: the same frame the bump and self-shadow use.
	float3 cliffTangent = normalize(tangentWS);
	float3 cliffBitangent = normalize(bitangentWS);
	float3 cliffWorld = cliffTangent * cliffCombined.x + cliffBitangent * cliffCombined.y + geometryNormal * cliffCombined.z;
	materialNormal = normalize(lerp(materialNormal, cliffWorld, saturate(cliffCoverage)));
	}

	// Grit albedo (functions_terrain.fxh:406-475): the set's GritDiffuseTexture over the
	// material composite where the GritMap2 .r coverage and the flatness gate reach.
	// This is the engine's TerrainBakeGritSplat, not a viewer layer.
	if (padding4 > 0.0f)
	{
		float4 gritSample = gritTex.Sample(anisoWrapSampler, world.xz * padding4);
		gritWeight = BlendSplat(gritSample.a, gritCoverage.r, materialUvScale.y);
		// functions_terrain.fxh:467-470 `pow(saturate(normalY + cGritSlope), 16)`. normalY there is
		// normalWS.y, and terrain.fxh:1264 passes the normal set at :1228: the perturbed one that
		// already carries the material normal maps and the cliff normal, not the geometric normal.
		// The cliff gate above is the exception: it reads input.NormalWS.y (terrain.fxh:1151).
		gritWeight *= pow(saturate(materialNormal.y + materialUvScale.x), 16.0f);
		materialAlbedo = lerp(materialAlbedo, gritSample.rgb, gritWeight);
	}
#ifdef ENABLE_ARCTIC_SHADING
	// terrain.fxh:1264-1268 calls AdjustArcticTerrainSpecOnGrit (functions_terrain.fxh:662-667)
	// before the gloss override at terrain.fxh:1296-1302: on this surface the spec map's .r/.g are
	// "iciness" and "snowness", not a gloss channel, and the gloss becomes the shipped fixed
	// 0.75 (snow) / 0.8 (ice) pair. Without this block every Arctic island reads snow as
	// glossiness (docs/audit/DELIVERY-TERRAIN-2026-11-10.md, the ShaderType row).
	specRG = lerp(specRG, float2(0.0f, 0.0f), saturate(cliffCoverage));  // cliff areas carry no snow or ice
	specRG = lerp(specRG, float2(0.0f, 0.5f), saturate(gritWeight));     // grit areas carry partial snow
	materialGloss = GetArcticTerrainGloss(specRG.x, specRG.y);
#endif
	TerrainComposite result;
	result.albedo = materialAlbedo;
	result.normal = materialNormal;
	result.gloss = materialGloss;
	result.coverage = coverageAlpha;
	result.blockSize = blockSize;
	result.matSize = uint2(matW, matH);
	result.idSize = uint2(idW, idH);
	return result;
}

float4 PSMain(VSOutput input) : SV_Target
{
	// A zero-length normal (degenerate or skirt vertex) would make normalize() NaN, and unlike
	// saturate() the engine's max(0.0001, N.L) propagates NaN, which ends as a black pixel. The
	// engine's geometry always carries a unit normal; the viewer's height-field normals do not,
	// so the degeneracy is replaced by up.
	float normalLength = length(input.normal);
	float3 geometryNormal = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
	// terrain.fxh:1462-1491 cavity factor, computed from the node normal page below and applied
	// after the tint; 1.0 = no cavity (the shipped block is only compiled under CAVITY_MAP_ENBLED).
	float cavity = 1.0f;
	// terrain.fxh:857-884: the per-node normal page overwrites the vertex normal per pixel
	// (DISABLE_GLOBAL_NORMAL_MAP is commented out, terrain.fxh:44), with FIX_BACKWARD_NORMALS
	// (terrain.fxh:50, :867-879) pulling it back toward the vertex normal where it faces away
	// from the camera. Page coordinates are page-relative (GetNodePageTexCoord,
	// functions_terrain.fxh:565-573); the page is the interior 512^2 (FUN_141dd4610:43-44,67).
	if (cPageNormalBound > 0.5f)
	{
		float2 pageCoord = input.world.xz * cPageNormalRecSpan;
		int2 cell = (int2)floor(pageCoord);
		uint cellsX, cellsZ;
		pageIndirection.GetDimensions(cellsX, cellsZ);
		if (cell.x >= 0 && cell.y >= 0 && cell.x < (int)cellsX && cell.y < (int)cellsZ)
		{
			uint slice = pageIndirection.Load(int3(cell, 0));
			if (slice > 0u)
			{
				float4 pageSample = pageNormalTex.Sample(anisoMirrorSampler, float3(pageCoord - (float2)cell, (float)(slice - 1u)));
				float3 globalNormalWS = normalize(pageSample.xzy * 2.0f - 1.0f); // UnpackTerrainNodeNormalMap
				float3 toCamWS = normalize(cameraPosition - input.world);
				float normalError = saturate(-dot(globalNormalWS, toCamWS) + 0.2f);
				geometryNormal = normalize(lerp(globalNormalWS, geometryNormal, normalError));

				// terrain.fxh:1462-1491, CAVITY_MAP_ENBLED with !DISABLE_GLOBAL_NORMAL_MAP: a cavity
				// map from the detail normal page, one texel either side in U and V (an emboss of the
				// page's X and Z channels):
				//   cavX = saturate(4 * (nX1.x - nX0.x) + 1); cavZ = saturate(4 * (nZ1.z - nZ0.z) + 1)
				//   cavity = cavX * cavZ;  albedo.rgb *= lerp(1.0, cavity, 0.35)
				// The shipped code rebuilds each sample as (x, z, 1) after UnpackTerrainNodeNormalMap;
				// only .x of the X taps and .z of the Z taps are read, so that rebuild is a no-op here.
				uint pageW, pageH, pageLayers;
				pageNormalTex.GetDimensions(pageW, pageH, pageLayers);
				float2 invPage = 1.0f / float2((float)max(pageW, 1u), (float)max(pageH, 1u));
				float2 pageUv = pageCoord - (float2)cell;
				float pageSlice = (float)(slice - 1u);
				float3 cavX0 = normalize(pageNormalTex.SampleLevel(anisoMirrorSampler, float3(pageUv + invPage * float2(-1.0f, 0.0f), pageSlice), 0.0f).xzy * 2.0f - 1.0f);
				float3 cavX1 = normalize(pageNormalTex.SampleLevel(anisoMirrorSampler, float3(pageUv + invPage * float2(1.0f, 0.0f), pageSlice), 0.0f).xzy * 2.0f - 1.0f);
				float3 cavZ0 = normalize(pageNormalTex.SampleLevel(anisoMirrorSampler, float3(pageUv + invPage * float2(0.0f, -1.0f), pageSlice), 0.0f).xzy * 2.0f - 1.0f);
				float3 cavZ1 = normalize(pageNormalTex.SampleLevel(anisoMirrorSampler, float3(pageUv + invPage * float2(0.0f, 1.0f), pageSlice), 0.0f).xzy * 2.0f - 1.0f);
				float cavX = saturate(4.0f * (cavX1.x - cavX0.x) + 1.0f);
				float cavZ = saturate(4.0f * (cavZ1.z - cavZ0.z) + 1.0f);
				cavity = cavX * cavZ;
			}
		}
	}
	float3 n = geometryNormal;
	// terrain.fxh:561-572, verbatim: the shipped VS turns the vertex's packed tangent into a world
	// direction, builds the bitangent from it, then damps both by their vertical component and by
	// |N.y| so a steep wall's frame stays on the surface instead of stretching. This replaces the
	// viewer's inferred T = -X frame; every block below that needs a tangent frame uses these two.
	float3 tangentWS = normalize(input.tangentWS);
	float3 bitangentWS = cross(tangentWS, geometryNormal);   // :562 cross(tangentWS, normalWS)
	tangentWS *= 1.0f - pow(abs(tangentWS.y), 2.0f);         // :568
	bitangentWS *= 1.0f - pow(abs(bitangentWS.y), 2.0f);     // :569
	tangentWS *= pow(abs(geometryNormal.y), 1.0f);           // :571
	bitangentWS *= pow(abs(geometryNormal.y), 1.0f);         // :572
	float3 albedoSrgb = input.color;
	float gloss = 0.0f;
	float selfShadow = 1.0f;

	// padding is the former camera-block pad; 1 means the material map and the material
	// texture arrays are bound (the per-pixel path). 0 keeps the old baked-atlas path.
	float3 bakeUvw;
	if (BakedLookup(input.world.xz, bakeUvw))
	{
		// Baked node slice: the engine's surface path (terrain.fxh:1060/1093/1246) - one array
		// sample per channel instead of the material splat, and the height bump from four baked
		// height samples (terrain.fxh:1180-1185) instead of four CompositeHeightAt evaluations.
		// terrain.fxh:1060 SAMPLETEXTURE2DARRAY_UPSCALED = SampleBias(cAnisoMirrorSampler, uvw,
		// cUpscaleMipBias) (defines.fxh:215) over the engine's 3 baked levels. cUpscaleMipBias
		// (constants.fxh:146) is 0 with FSR off (ANNO1800-CBPERFRAME-FILL.md section 4).
		// terrain.fxh:918-936, PARALLAX_ENABLED, three fixed steps:
		//   parallaxIntensity = PARALLAX_MAP_INTENSITY * texelSize * chunkSizeFactor
		//   for i in 0..2: h = bakedHeight(texCoord + offset)
		//                  offset += (2h - 1) * VtxToCamTS.xz * parallaxIntensity
		//   texCoord += offset
		// PARALLAX_MAP_INTENSITY is cTrnRenderParams.y (terrain.fxh:895), measured live 7.
		// VtxToCamTS is the tangent-space view vector. The viewer's terrain vertex carries no tangent
		// (VSInput has position/color/uv/normal), so the frame is the one the bump block below already
		// uses and documents as INFERRED (T = -X, B = N x T); the offset therefore follows that frame
		// rather than a shipped tangent. Stated, not hidden.
		// The engine compiles PARALLAX_ENABLED in its High/Ultra terrain variants (terrain.fxh:918-936
		// behind the terrain-quality option, ANNO1800-SHIPPED-TERRAIN-EFFECT.md "Variant axes"). The
		// switch is proven on (0x141c34f42 MOV dword [RDI+0x174],0x1010101 sets +0x176), but the
		// offset needs VtxToCamTS and the viewer's terrain vertex has no tangent: the frame below is
		// INFERRED (T = -X, B = N x T). A frame A/B (2026-11-11) changed 29,507 of 230,400 sampled
		// pixels with no smearing, so the term is left OFF until the tangent frame is proven from
		// terrain.fxh:888-891, and Dx12Viewer prints that as an omission rather than dropping it silently.
		if (cTerrainParallaxIntensity > 0.0f)
		{
			uint parallaxW, parallaxH, parallaxSlices, parallaxMips;
			bakeNormalTex.GetDimensions(0u, parallaxW, parallaxH, parallaxSlices, parallaxMips);
			float chunkSizeFactor = 1.0f / (float)(1u << BakedLevelAboveFloor(input.world.xz));
			float parallaxTexel = 1.0f / (float)max(parallaxW, 1u);
			float parallaxIntensity = cTerrainParallaxIntensity * parallaxTexel * chunkSizeFactor;
			// The shipped tangent frame (terrain.fxh:561-572), not an inferred one: T/B come from the
			// vertex's own packed tangent, so VtxToCamTS is the engine's vector.
			float3 toCam = normalize(cameraPosition - input.world);
			float2 toCamTS = float2(dot(toCam, tangentWS), dot(toCam, bitangentWS));
			float2 parallaxOffset = float2(0.0f, 0.0f);
			[unroll] for (int pi = 0; pi < 3; ++pi)
			{
				float parallaxHeight = bakeNormalTex.SampleBias(anisoMirrorSampler, float3(bakeUvw.xy + parallaxOffset, bakeUvw.z), 0.0f).a;
				parallaxOffset += (2.0f * parallaxHeight - 1.0f) * toCamTS * parallaxIntensity;
			}
			bakeUvw.xy += parallaxOffset;
		}
		float4 albedoGloss = bakeAlbedoTex.SampleBias(anisoMirrorSampler, bakeUvw, 0.0f);
		float4 normalHeight = bakeNormalTex.SampleBias(anisoMirrorSampler, bakeUvw, 0.0f);
		albedoSrgb = albedoGloss.rgb;
		gloss = albedoGloss.a;
		float3 bakedNormal = normalize(normalHeight.xyz * 2.0f - 1.0f);
		if (cBumpIntensity > 0.0f)
		{
			// terrain.fxh:900-916 and 1172-1185, on the node's own slice: texCoord is the node uv,
			// texCoordDXY = max(min(ddx, ddy), 1/TERRAIN_BAKED_TEX_SIZE), the four heights are
			// SampleBias(cLinearMirrorSampler, texCoord -/+ offset) in the same slice (cUpscaleMipBias
			// 0 with FSR off), and normalIntensity carries chunkSizeFactor = 1 / (1 << chunk level).
			// cBumpIntensity is the floor level's value; a node 2^k floor cells wide is k levels up.
			float2 texCoord = bakeUvw.xy;
			float2 dx = ddx(texCoord);
			float2 dy = ddy(texCoord);
			uint bakeW, bakeH, bakeSlices, bakeMips;
			bakeNormalTex.GetDimensions(0u, bakeW, bakeH, bakeSlices, bakeMips);
			float texCoordDXY = max(min(min(dx.x, dx.y), min(dy.x, dy.y)), 1.0f / (float)max(bakeW, 1u));
			float normalIntensity = cBumpIntensity / (float)(1u << BakedLevelAboveFloor(input.world.xz));
			// The shipped tangent frame (terrain.fxh:561-572), not the inferred T = -X one.
			float3 bumpT = tangentWS;
			float3 bumpB = bitangentWS;
			float hu0 = bakeNormalTex.SampleBias(linearMirrorSampler, float3(texCoord - float2(1.0f, 0.0f) * texCoordDXY, bakeUvw.z), 0.0f).a;
			float hu1 = bakeNormalTex.SampleBias(linearMirrorSampler, float3(texCoord + float2(1.0f, 0.0f) * texCoordDXY, bakeUvw.z), 0.0f).a;
			float hv0 = bakeNormalTex.SampleBias(linearMirrorSampler, float3(texCoord - float2(0.0f, 1.0f) * texCoordDXY, bakeUvw.z), 0.0f).a;
			float hv1 = bakeNormalTex.SampleBias(linearMirrorSampler, float3(texCoord + float2(0.0f, 1.0f) * texCoordDXY, bakeUvw.z), 0.0f).a;
			float3 bumpTS = normalize(float3(hu1 - hu0, hv1 - hv0, 1.0f / normalIntensity));
			float3 normalTS = float3(dot(bakedNormal, bumpT), dot(bakedNormal, bumpB), dot(bakedNormal, geometryNormal));
			normalTS = normalize(float3(bumpTS.xy + normalTS.xy, normalTS.z * bumpTS.z));
			bakedNormal = normalize(bumpT * normalTS.x + bumpB * normalTS.y + geometryNormal * normalTS.z);
		}
		n = bakedNormal;
		// terrain.fxh:943-978, SELF_SHADOWING_ENABLED, six fixed steps, on the same height array
		// and after the parallax offset (the engine traces from the parallax-shifted texCoord):
		//   initialHeight  = bakedHeight(texCoord)
		//   lightTraceCoord = float3(texCoord.x, initialHeight * 0.5 + 0.05, texCoord.y)
		//   shadowLength    = SELF_SHADOW_LENGTH * texSizeFactor * chunkSizeFactor
		//   for 6 steps:    coord = lightTraceCoord + VtxToLgtTS * texCoordDXY * shadowLength * (size + 1)
		//                   if (h * 0.5 > coord.y) selfShadow = max(selfShadow, h * 0.5 - coord.y)
		//                   size *= 1.5
		//   selfShadow = 1 - saturate(selfShadow * SELF_SHADOW_INTENSITY)
		// SELF_SHADOW_HEIGHT is the shipped 0.5. VtxToLgtTS uses the same INFERRED tangent frame as
		// the parallax block above. 0 for either constant keeps the term off rather than guessing.
		if (cTerrainSelfShadowIntensity > 0.0f && cTerrainSelfShadowLength > 0.0f)
		{
			uint shadowW, shadowH, shadowSlices, shadowMips;
			bakeNormalTex.GetDimensions(0u, shadowW, shadowH, shadowSlices, shadowMips);
			float2 shadowUv = bakeUvw.xy;
			float2 shadowDx = ddx(shadowUv);
			float2 shadowDy = ddy(shadowUv);
			float shadowTexel = 1.0f / (float)max(shadowW, 1u);
			float shadowTexCoordDXY = max(min(min(shadowDx.x, shadowDx.y), min(shadowDy.x, shadowDy.y)), shadowTexel);
			float shadowTexSizeFactor = (float)max(shadowW, 1u) / 256.0f;
			float shadowChunkFactor = 1.0f / (float)(1u << BakedLevelAboveFloor(input.world.xz));
			float shadowLength = cTerrainSelfShadowLength * shadowTexSizeFactor * shadowChunkFactor;
			float3 shadowT = tangentWS;
			float3 shadowB = bitangentWS;
			// The terrain camera block carries the light direction in lightOrColor ("terrain:
			// direction toward the light", the same field the diffuse term uses below).
			float3 toLight = lightOrColor;
			float2 toLightTS = float2(dot(toLight, shadowT), dot(toLight, shadowB));
			float initialHeight = bakeNormalTex.SampleBias(anisoMirrorSampler, bakeUvw, 0.0f).a;
			float3 traceCoord = float3(shadowUv.x, initialHeight * 0.5f + 0.05f, shadowUv.y);
			float traceSize = 1.0f;
			float shadow = 0.0f;
			[unroll] for (int si = 0; si < 6; ++si)
			{
				float3 coord = traceCoord + float3(toLightTS.x, 0.0f, toLightTS.y) * shadowTexCoordDXY * shadowLength * (traceSize + 1.0f);
				float h = bakeNormalTex.SampleBias(anisoMirrorSampler, float3(coord.x, coord.z, bakeUvw.z), 0.0f).a;
				if ((h * 0.5f) > coord.y)
				{
					shadow = max(shadow, (h * 0.5f) - coord.y);
				}
				traceSize *= 1.5f;
			}
			selfShadow = 1.0f - saturate(shadow * cTerrainSelfShadowIntensity);
		}
	}
	else if (padding > 0.5f)
	{
		TerrainComposite composite = ComposeTerrainMaterials(input.world, geometryNormal, tangentWS, bitangentWS);
		float3 materialAlbedo = composite.albedo;
		float3 materialNormal = composite.normal;
		float materialGloss = composite.gloss;
		float coverageAlpha = composite.coverage;
		uint blockSize = composite.blockSize;
		uint matW = composite.matSize.x, matH = composite.matSize.y;
		uint idW = composite.idSize.x, idH = composite.idSize.y;

		// BUMP_ENABLED (terrain.fxh:900-916, 1172-1185, 1199-1201): four baked-height samples one
		// texCoordDXY apart, bumpTS = (hu1-hu0, hv1-hv0, 1/normalIntensity), mixed with the
		// normal as (bump.xy + normal.xy, normal.z * bump.z). The viewer has no baked node
		// texture, so the baked height is evaluated at the offset positions (CompositeHeightAt);
		// node uv = worldXZ / node span. INFERRED: node u/v run along world +X/+Z, i.e. against
		// the tangent frame below (T = -X as the cliff block uses), so the offsets are -T/-B.
		if (cBumpIntensity > 0.0f && coverageAlpha > 0.0f)
		{
			float2 nodeUv = input.world.xz * cBumpNodeRecSpan;
			float2 dx = ddx(nodeUv);
			float2 dy = ddy(nodeUv);
			float texCoordDXY = max(min(min(dx.x, dx.y), min(dy.x, dy.y)), cBumpTexelSize);
			float stepWS = texCoordDXY / cBumpNodeRecSpan;
			// The shipped tangent frame (terrain.fxh:561-572), not the inferred T = -X one.
			float3 bumpT = tangentWS;
			float3 bumpB = bitangentWS;
			uint2 matSize = uint2(matW, matH);
			uint2 idSize = uint2(idW, idH);
			float hu0 = CompositeHeightAt(input.world + bumpT * stepWS, geometryNormal, blockSize, matSize, idSize);
			float hu1 = CompositeHeightAt(input.world - bumpT * stepWS, geometryNormal, blockSize, matSize, idSize);
			float hv0 = CompositeHeightAt(input.world + bumpB * stepWS, geometryNormal, blockSize, matSize, idSize);
			float hv1 = CompositeHeightAt(input.world - bumpB * stepWS, geometryNormal, blockSize, matSize, idSize);
			float3 bumpTS = normalize(float3(hu1 - hu0, hv1 - hv0, 1.0f / cBumpIntensity));
			float3 normalTS = float3(dot(materialNormal, bumpT), dot(materialNormal, bumpB), dot(materialNormal, geometryNormal));
			normalTS = normalize(float3(bumpTS.xy + normalTS.xy, normalTS.z * bumpTS.z));
			materialNormal = normalize(bumpT * normalTS.x + bumpB * normalTS.y + geometryNormal * normalTS.z);
		}

		albedoSrgb = coverageAlpha > 0.0f ? materialAlbedo : input.color;
		n = materialNormal;
		gloss = materialGloss;
	}
	else
	{
		// No material data resolved. There is no baked atlas and no placeholder texture:
		// the surface uses the vertex colours the material map produced, the geometric
		// normal and zero gloss. The loader has already printed the omission.
		albedoSrgb = input.color;
		n = geometryNormal;
		gloss = 0.0f;
	}

	// The engine's textures are sRGB: convert to linear before lighting (functions.fxh,
	// GammaToLinear = pow(x, 2.2)).
	float3 albedo = pow(max(albedoSrgb, 0.0f), gammaExponent);
	// Shipped tint decode, functions_terrain.fxh:95-126 UncompressTintColor (per-channel YCC):
	// tintYCC.xz = signed-pow2, YCCtoRGB(yxz), max(.,0), then GammaToLinear(result * 2).
	// The tint is sampled only when the atlas resolved (lightScale bit0); otherwise the
	// multiplicative identity is used and no descriptor is read.
	//
	// The identity is EXACT and comes from the atlas's coverage channel, not from its RGB: the
	// encode is pow(2*Y, 2.2), so the identity is Y = 0.5 exactly, and 8-bit UNORM cannot store it
	// (128/255 decodes to 1.00867, 127/255 to 0.99131). TintAtlas fills alpha = 0 where no shipped
	// page covers the ground and writes 255 where one was drawn, so an area the island ships no
	// page for is multiplied by 1 rather than by a 0.9 % error.
	float3 tint = float3(1.0f, 1.0f, 1.0f);
	if (((uint)lightScale & 1u) != 0u)
	{
		float4 tintTexel = tintTexture.Sample(tintSampler, input.uv);
		if (tintTexel.a >= 0.5f)
		{
			float3 tintSample = tintTexel.rgb;
			float3 tintYcc = tintSample;
			tintYcc.xz = tintYcc.xz * 2.0f - 1.0f;
			tintYcc.xz = tintYcc.xz * abs(tintYcc.xz);
			tintYcc.xz = tintYcc.xz * 0.5f + 0.5f;
			float3 ycc = tintYcc.yxz;
			float cb = ycc.y - chromaOffset;
			float cr = ycc.z - chromaOffset;
			float3 tintRgb;
			tintRgb.x = tintRow0.x * ycc.x + tintRow0.y * cb + tintRow0.z * cr;
			tintRgb.y = tintRow1.x * ycc.x + tintRow1.y * cb + tintRow1.z * cr;
			tintRgb.z = tintRow2.x * ycc.x + tintRow2.y * cb + tintRow2.z * cr;
			tintRgb = max(tintRgb, 0.0f);
			tint = pow(tintRgb * tintScale, gammaExponent);
		}
	}
	// Shipped: terrain.fxh:1403 `albedo.rgb = saturate(albedo.rgb * tint.rgb)` - saturate, not
	// max(., 0), so a tint that lifts albedo above 1 is clamped.
	albedo = saturate(albedo * tint);
	// ---------------------------------------------------------------------------------------
	// Shoreline wetness, terrain.fxh:1421-1460 verbatim. The shipped order in this function body is
	// tint :1393, wetness :1421, cavity :1462, lighting :1527, and the block sits between the tint and
	// the cavity for that reason. It is compiled under SHADER_QUALITY >= 1 and !ENABLE_ARCTIC_SHADING
	// (:1421-1424: "don't want this on arctic terrain shader"), and skips the simple shader, which
	// this per-pixel path is not.
	// The band is height-only: maskHigh1 = AbsPow(1 - saturate(y*3), 0.5) is 0 by y = +1/3 m, so the
	// ground darkens and glosses only in the first ~33 cm above the water surface. It applies to any
	// water surface at that height, rivers included - the depth channel is only used for the FFT
	// wave-streak term below, not to find the water line.
	// ---------------------------------------------------------------------------------------
#if !defined(ENABLE_ARCTIC_SHADING)
	if (cWaterInfoBound >= 0.5f)
	{
		float4 waterInfos = WaterInfos(input.world.xz); // :1426 GetWaterInfos(nonMirroredPosWS)
		// :1428-1437, SHADER_QUALITY >= 2: displacement = GetFFTWaveHeight(uv, waterInfos.r, 2).
		// Those volumes (cSmallWaveDisplacementMapXZ/_Y, cLargeWaveDisplacementMap) and cUVScale /
		// cWaveTime belong to the water pass, not this signature, so the viewer runs the
		// SHADER_QUALITY 1 form: displacement = 0. The term only shifts seaLevel by a few
		// centimetres (-displacement * 0.25) and is reported as an RO-TERRAIN omission.
		float displacement = 0.0f;
		float seaLevel = input.world.y + 0.05f - displacement * 0.25f;            // :1439
		float maskLow1 = AbsPow(1.0f - saturate(-seaLevel * 1.0f), 0.5f);         // :1441
		float maskHigh1 = AbsPow(1.0f - saturate(seaLevel * 3.0f), 0.5f);         // :1442
		float maskLow2 = 1.0f - saturate(-seaLevel * 1.0f);                       // :1444
		float maskHigh2 = 1.0f - saturate(seaLevel * 2.0f);                       // :1445
		// waterInfos.b is beach-vs-cliff: 0 on a sandy beach (which stays dry-looking), 1 on a cliff
		// coast. cTimer.x * 0.5 is the shipped slow surf pulse.
		float beachWaveFac = AbsPow(saturate((1.0f - waterInfos.b) + (maskHigh1 * maskHigh1 + (sin(cWaterTimer * 0.5f) + 1.0f) * 0.5f)), 2.0f); // :1447
		float coastMask1 = maskLow1 * maskHigh1 * beachWaveFac;                   // :1449
		float coastMask2 = maskLow2 * saturate(maskHigh2 * 2.0f) * beachWaveFac;   // :1450
		albedo = lerp(albedo, albedo * 0.35f, coastMask1);                        // :1452
		gloss = lerp(gloss, 0.65f, coastMask2);                                   // :1454
		// :1456-1458 the normal-smoothing line stays commented out in the shipped source, so it is
		// not ported: the shipped authors kept the normal map detail instead.
	}
#endif
	// terrain.fxh:1462-1491, applied after the tint and before lighting, exactly the engine's order
	// (tint :1393, wetness :1421, cavity :1462, lighting :1527). 0.35 is the shipped lerp weight.
	albedo *= lerp(1.0f, cavity, 0.35f);
	// The engine's own shading, ported from include/functions_pbr_lighting.fxh. Both terms are
	// per the shipped functions, not a viewer model:
	//   ambient :74   diffuse = EnvIrradiance(N) * diffuseColor * cLgtAmbient * ambientOcclusion
	//   direct  :336  diffuse = PI * diffuseColor * radiance * nDotL * ambientOcclusion
	//   radiance = shadow * cLgtDiffuse (functions_lighting_base.fxh:1005), and the light
	//   direction is -cLgtDirection (:1006), i.e. the shipped <LightDirection> points along the
	//   light's travel and is negated here, exactly as the shader does.
	float3 lightDirWS = -lightDirectionUncapped;
	// functions_lighting_base.fxh:1005 radiance = shadow * cLgtDiffuse; the shadow term is the
	// engine's single-partition RT_SHADOW_DEPTH (docs/anno1800/engine/ENGINE-SHADOWS.md).
	float3 radiance = diffuseShare * ShadowFactor(input.world);
	float nDotL = max(0.0001f, dot(n, lightDirWS));
	// GameLighting.hlsli:386-401 GamePbrLighting: specularColor = lerp(0.04, BaseColor,
	// Metallic) with Metallic = 0 (terrain.fxh passes 0), roughness = 1 - gloss, and the
	// analytical term is (F * radiance) * ((PI/4) * D * Vis * nDotL). The gloss is the shipped
	// GlossHeight.r from the material SpecFileName maps (t18 on the per-pixel path, t8 on the
	// old baked-atlas path).
	float roughness = 1.0f - gloss;
	float3 V = normalize(cameraPosition - input.world);
	float3 H = normalize(V + lightDirWS);
	float nDotV = max(0.0001f, dot(n, V));
	float nDotH = max(0.0001f, dot(n, H));
	float vDotH = max(0.0001f, dot(V, H));
	float3 F0 = float3(0.04f, 0.04f, 0.04f);
	float D = D_GGX(nDotH, roughness);
	float Vis = Vis_Schlick(nDotL, nDotV, roughness);
	float3 F = Fresnel_Schlick_Spherical(vDotH, F0);
	float3 specular = (F * radiance) * ((PI / 4.0f) * D * Vis * nDotL);
	float3 shade = EnvIrradiance(n) * ambientShare
		+ PI * radiance * nDotL * selfShadow
		+ specular;
	// The cliff layer on terrain is NORMAL-only: psTerrain calls BlendTerrainGrit with
	// sampleCliff = false (terrain.fxh:1264, 9 arguments), so the shipped cliff-albedo block
	// (functions_terrain.fxh:353-402) is not compiled into the terrain effect, and the albedo
	// lerp at terrain.fxh:1161 is commented out in the shipped source. t5 above supplies the
	// cliff normal; the baked albedo carries no cliff colour (TerrainMaterialColors.BakeAlbedo).
	// The surface writes linear HDR light; the post tail (max(.,0) -> cDarkeningFactor ->
	// LinearToGamma -> cExposure -> ToneMappingLite -> FixBanding -> GammaAdjust -> LUT) is
	// psBloomCombineAA's job (posteffect_aa_bloom.fx:405-500) and runs in one full-screen
	// pass over the whole scene, exactly as default.pfx:41 runs it.
	// GetSpecularEnvironmentRadiance (functions_pbr_lighting.fxh:180-210). L is
	// GetCubemapDirection (functions_pbr_lighting.fxh:106) with the local-box path off.
	// cMtxEnvironmentRotation is identity (its writer is not recovered), so L is not rotated.
	// specularColor is F0 * cLgtAmbient (GetAmbientLighting :66, Metallic = 0).
	float3 reflectWS = -reflect(V, n);
	float specMip = specCubeLog2 * roughness;
	float3 prefiltered0 = spec0.SampleLevel(lutSampler, reflectWS, specMip).rgb;
	float3 prefiltered1 = spec1.SampleLevel(lutSampler, reflectWS, specMip).rgb;
	float3 prefiltered = lerp(prefiltered0, prefiltered1, irradianceLerp);
	float2 envBrdf = brdfTex.SampleLevel(lutSampler, float2(saturate(dot(n, V)), 1.0f - roughness), 0.0f).rg;
	float3 envSpecular = prefiltered * (F0 * ambientShare * envBrdf.x + envBrdf.y);
	float3 color = albedo * shade + envSpecular;
	// include/functions_scattering.fxh:99-128, applied last before the output exactly as
	// include/terrain.fxh:1712 does: color = color * extinction + inscattering.
	ApplyScattering(color, input.extinction, input.inscattering, input.world);
	// include/terrain.fxh:1731 output.Color = CompressLDR(output.Color)
	return SceneColour(color);
}

// ---------------------------------------------------------------------------------------
// Terrain bake (terrain_baking.fx psBakeSplat + psBakeGritSplat in one pass). Drawn with a
// top-down orthographic viewProjection over one node rectangle, so each pixel of the 512^2
// target is one baked texel at that world XZ - the role vsBaking plays for the nugget mesh.
// MRT layout follows the engine's bake targets (ENGINE-TERRAIN-BAKE-ARRAYS.md section 3):
// 0 albedo (sRGB composite), 1 height, 2 gloss, 3 normal. The normal is world space packed
// *0.5+0.5 (the engine's is tangent space - the existing cliff-normal RenderOmission).
// FIX_BACKWARD_NORMALS is a camera term and is not part of the bake; the page normal is used
// as-is.
// ---------------------------------------------------------------------------------------
struct BakeOutput
{
	float4 albedoGloss : SV_Target0;   // rgb albedo (sRGB composite), a gloss
	float4 normalHeight : SV_Target1;  // rgb world normal * 0.5 + 0.5, a composite height
};

BakeOutput PSBake(VSOutput input)
{
	float normalLength = length(input.normal);
	float3 geometryNormal = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
	if (cPageNormalBound > 0.5f)
	{
		float2 pageCoord = input.world.xz * cPageNormalRecSpan;
		int2 cell = (int2)floor(pageCoord);
		uint cellsX, cellsZ;
		pageIndirection.GetDimensions(cellsX, cellsZ);
		if (cell.x >= 0 && cell.y >= 0 && cell.x < (int)cellsX && cell.y < (int)cellsZ)
		{
			uint slice = pageIndirection.Load(int3(cell, 0));
			if (slice > 0u)
			{
				float4 pageSample = pageNormalTex.SampleLevel(anisoMirrorSampler, float3(pageCoord - (float2)cell, (float)(slice - 1u)), 0.0f);
				geometryNormal = normalize(pageSample.xzy * 2.0f - 1.0f);
			}
		}
	}
	BakeOutput output;
	output.albedoGloss = float4(input.color, 0.0f);
	output.normalHeight = float4(geometryNormal * 0.5f + 0.5f, 0.0f);
	if (padding > 0.5f)
	{
		// terrain.fxh:561-572, the same frame PSMain builds (see the note there). The bake pixel
		// shader needs it because ComposeTerrainMaterials maps the material normal maps into world
		// space with the vertex's tangent frame; without it the entry point does not compile.
		float3 tangentWS = normalize(input.tangentWS);
		float3 bitangentWS = cross(tangentWS, geometryNormal);   // :562 cross(tangentWS, normalWS)
		tangentWS *= 1.0f - pow(abs(tangentWS.y), 2.0f);         // :568
		bitangentWS *= 1.0f - pow(abs(bitangentWS.y), 2.0f);     // :569
		tangentWS *= pow(abs(geometryNormal.y), 1.0f);           // :571
		bitangentWS *= pow(abs(geometryNormal.y), 1.0f);         // :572
		TerrainComposite composite = ComposeTerrainMaterials(input.world, geometryNormal, tangentWS, bitangentWS);
		if (composite.coverage > 0.0f)
		{
			output.albedoGloss = float4(composite.albedo, composite.gloss);
			output.normalHeight.xyz = composite.normal * 0.5f + 0.5f;
		}
		output.normalHeight.w = CompositeHeightAt(input.world, geometryNormal, composite.blockSize, composite.matSize, composite.idSize);
	}
	return output;
}


// ---------------------------------------------------------------------------------------
// Sky pass. fx/sky.fx:190-234 (vsSkyBox / psSkyBox) plus include/functions_scattering.fxh.
// The engine registers it as pass 2, sub-pass 13 of 17 in the opaque group - "Sky (after
// opaque)", 0x141c39680 - after terrain/props and before the water passes (0x141c389b0).
// ---------------------------------------------------------------------------------------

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

// include/constants_scattering.fxh:12-13 SKY_SCATTERING_OPTIMIZATION_FACTOR: the gradient is
// pulled down with the camera height so the sky horizon lines up with the water horizon.
float3 SkyOptimizationFactor()
{
	return float3(0.0f, cameraPosition.y * 0.0008f, 0.0f);
}

// sky.fx:198-212 vsSkyBox. The position is a direction: w = 0 drops the view translation, and
// z is pushed to w - 0.0001 so the whole sphere sits just inside the far plane. sbSky tests
// LESS against a depth buffer cleared to 1.0 and never writes (sky.fx:247-254), so this pass
// paints every pixel no geometry covered.
SkyOutput SkyVS(SkyInput input)
{
	SkyOutput output;
	float3 direction = normalize(input.position);
	output.position = mul(float4(direction, 0.0f), viewProjection);
	output.position.z = output.position.w - 0.0001f;
	output.positionOs = direction + SkyOptimizationFactor();
	output.viewDirection = direction;
	return output;
}

// include/functions_scattering.fxh:9-45 ComputeSkyColorHelper, verbatim.
float3 ComputeSkyColorHelper(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight, in float3 scatteringZenithColor, in float3 scatteringHorizonColor, float fallOffFac)
{
	normViewDirection = normalize(normViewDirection + SkyOptimizationFactor());

	// How much should horizon color be considered?
	float horizonColorAmount = 1.0f - saturate((normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor);

	// How much should sky be illuminated here?
	viewDotLight = dot(normViewDirection, -lightDirectionUncapped);

	float viewDotLightSat = saturate(viewDotLight);

	// |<-daylight illumination->| |<-increased illumination during night->|
	float illumination = 0.5f + viewDotLightSat * viewDotLightSat * viewDotLightSat * (dayNight.z + dayNight.w * 1.2f);

	// Blend zenith and horizon (ratio horizon-zenith color)
	float3 horizonLerpFactors = AbsPow(float3(horizonColorAmount, horizonColorAmount, horizonColorAmount), cScatteringHorizonFalloff);
	horizonLerpFactors *= scatteringDepth;

	// near: more zenith-color
	float3 outColor = lerp(scatteringZenithColor, scatteringHorizonColor, horizonLerpFactors);
	outColor *= illumination;

	// |<- render sun only at day & as "moonshine" only when not near horizon ->|
	float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle) * cScatteringSunFactor * AbsPow(saturate(timeOfDay.y + dayNight.w), 0.2f);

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

// include/functions_scattering.fxh:60-83 ComputeScattering, verbatim. Per vertex, on the world
// position (include/terrain.fxh:610), with cCamPosition = this block's cameraPosition.
void ComputeScattering(in float3 positionWS, out float3 extinction, out float3 inscattering)
{
	// Calculate view direction
	float3 viewDirWS = positionWS - cameraPosition;
	float viewDist = length(viewDirWS);
	// A vertex sitting on the camera would divide by zero; the engine never has one, but a
	// height-field chunk corner can. Degenerate cases get extinction 1 / no inscattering.
	viewDirWS = viewDist > 1e-6f ? viewDirWS / viewDist : float3(0.0f, 0.0f, 1.0f); // Normalize

	float3 distanceWS = float3(viewDist, viewDist, viewDist);

	// [0,1] from scatteringStart to far plane
	float3 scatteringDepth = saturate((distanceWS - cScatteringStart) * cScatteringFactor);

	float viewDotLight;
	float3 scatteredColor = ComputeSkyColor(viewDirWS, scatteringDepth, viewDotLight);

	// Pull the scattering towards the camera, keeping the full colour range to the far plane
	scatteringDepth = saturate(scatteringDepth * cScatteringIntensity);

	float3 scatterAmount = AbsPow(scatteringDepth, cScatteringDistanceFalloff);

	extinction = 1.0f - scatterAmount;
	inscattering = scatterAmount * scatteredColor;
}

// include/functions_scattering.fxh:99-128 ApplyScattering. VOLUMETRIC_SCATTERING is not
// defined in any shipped variant, so `sample = 0.5` (:124) and the blend is
// color * extinction + inscattering (:127).
void ApplyScattering(inout float3 color, in float3 extinction, in float3 inscattering, in float3 positionWS)
{
	const float sample = 0.5f;
	color = color * extinction + inscattering * (sample + 0.5f);
}

// sky.fx:46-55 ComputeSkyAndSunColor.
float3 ComputeSkyAndSunColor(in float3 normViewDirection)
{
	float viewDotLight;
	float3 outColor = ComputeSkyColor(normalize(normViewDirection), float3(1.0f, 1.0f, 1.0f), viewDotLight);
	return outColor;
}

// sky.fx:216-234 psSkyBox. skyBoxColor needs cCloudBoxSparse/Dense and cSkyBoxNight, which are
// not implemented (CPU-side RenderOmission), so the shipped lerp toward the sky box image
// (sky.fx:225) collapses to atmosphereColor alone. The colour is linear light; sky.fx:233
// ends in CompressLDR, so the sky reaches the shared combine pass like land and water.
float4 SkyPS(SkyOutput input) : SV_Target
{
	float3 atmosphereColor = ComputeSkyAndSunColor(input.viewDirection);
	return SceneColour(atmosphereColor);
}
