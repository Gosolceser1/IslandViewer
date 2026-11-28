// Water surface pass: the sea, shaded as far as the viewer's shipped inputs reach.
//
// This is a port of data/shaders/fx/water_ocean.fx, not the shipped bytecode. Every line below either
// cites the shipped shader line it reproduces, reads a measured live constant, or is labelled as a
// viewer rule. The surface's geometry comes from the patch cascade (Water/OceanPatchMesh.cs) displaced
// by the shipped vertex stage (WaterPatch.hlsl, spliced in at @@WATER_PATCH_VS@@ by WaterPass.Compile);
// this file is the shipped pixel stage psWaterFFT plus the diagnostic quad arm's vertex stage. The
// wave motion comes from the two shipped volumes (waves_small_xz.dds / waves_small_y.dds, 512x512x48
// BC6H_SF16, sampled exactly as water_ocean.fx:870-877 / functions_water.fxh:67-82 do, with the third
// coordinate = cWaveTime) and from the FFT chain's large-wave displacement map.
//
// b0 is the terrain camera block; the pass uploads the same 60 dwords the terrain does
// (Dx12Viewer.Frame.cs BuildConstants), so indices 0..59 must keep the terrain layout.
cbuffer Camera : register(b0)
{
	row_major float4x4 viewProjection;      // cMtxViewProj, constants.fxh:226
	float3 lightOrColor;                    // terrain: direction toward the light
	float padding;
	float2 materialUvScale;
	float2 padding2;
	float3 ambientShare;
	float padding3;
	float3 diffuseShare;
	float padding4;
	float3 cameraPosition;                  // cCamPosition, constants.fxh:215
	float specCubeLog2;
	float2 cameraPad5;                      // constants.fxh tail: viewer post constants
	float2 cameraPad6;
	float4 cameraPad7;
	float4 cameraPad8;
	float4 timeOfDay;                       // cTimeOfDay, constants.fxh:83
	float4 dayNight;                        // cDayNight, constants.fxh:84
	float3 lightDirectionUncapped;          // cLgtDirectionUncapped, constants.fxh:134
	float irradianceLerp;
};

// b1: water-only values. b0 is already 60 of the 64 root-cost dwords, so the inverse
// view-projection and the shipped water fields travel in a root CBV instead of root constants.
cbuffer WaterFrame : register(b1)
{
	row_major float4x4 waterInvViewProj;
	float4 waterShallow;   // xyz shipped <Water><WaterColorShallow>
	float4 waterDeep;      // xyz shipped <Water><WaterColorDeep>
	float4 waterParams;    // x <ViewDepth>, y sea level, zw viewport size in pixels
	// The island's own footprint (rd3d GridWidth/GridHeight x UnitScale): the area cWaterInfoMap covers.
	float4 waterFootprint; // minX, minZ, maxX, maxZ
	float4 waterEdge;      // y = 1 when the planar reflection target is bound, z = camera far plane, w = 1 when cWaterInfoMap is bound
	float4 waterMedia;     // x <LightDepth>, y <Absorption>, z cLgtDirection.y
	// Measured cbOceanFFT (frame100367 / frame12456, docs/anno1800/engine/WATER-CROSS-REFERENCE.md):
	// x cWaveTime, y cUVScale 0.0625, z cUVOffset 0.0009766, w cDisplacementScale 0.0039062.
	float4 waterWave;
	// x cTexelLengthX2 16, y cChoppyScale 1.4, z cGridLen 0.125, w 1 / volume width (512).
	float4 waterWave2;
	// rgb cScatteringSunColor (cbScattering +0x30, constants_scattering.fxh:24).
	float4 waterSun;
	// cbScattering (include/constants_scattering.fxh:18-33), the same seven registers the sky pass
	// uploads. cSkyRenderTarget "contains the scattering, only" (water_ocean.fx:365), so the
	// reflected sky is evaluated with this block along the reflected direction.
	float4 waterScatter[7];
	// The shadow tail the terrain PS reads from the same block (dwords 28..47): cMtxShadowVP,
	// cShadowMapSize.xy, cShadowDepthBias, cDepthRangeMax. The water pass uploads them so
	// psShadow2Obj (water_ocean.fx:432-437) is evaluated instead of hard-coding shadowFinal = 1.
	row_major float4x4 cMtxShadowVP;
	float2 cShadowMapSize;
	float cShadowDepthBias;
	float cDepthRangeMax;
	// The far-field perlin blend (water_ocean.fx:139-143 vertex, :260-268 pixel): the three octave
	// amplitudes, the size, the three octave factors, the three gradient gains and a bound flag,
	// then the blend band PATCH_BLEND_BEGIN/END and cPerlinMovement.
	float4 waterPerlinA;   // xyz cPerlinAmplitude, w cPerlinSize
	float4 waterPerlinO;   // xyz cPerlinOctave, w 1 when cPerlinNoiseTex is bound
	float4 waterPerlinG;   // xyz cPerlinGradient
	float4 waterBlend;     // x PATCH_BLEND_BEGIN 35, y PATCH_BLEND_END 320, zw cPerlinMovement
	float4 waterLight;     // xyz cLgtDirection (capped), w cLgtCamBoundActive
	// The physical-waves (surf) map: xy its world origin, z 1/256 (the shipped cPhysicalWaves.zw),
	// w which state map holds this frame's step (0 or 1). water_physical_waves.fx / water_ocean.fx:206.
	float4 waterPhys;
	// x 1 when the surf maps are bound, y the caustic debug view, z cCausticsIntensity, w the caustic view.
	float4 waterPhysFlags;
	// cClusterFlowOriginWS.xy and cClusterFlowRecSizeWS.xy (water_inland_water.fx:81-85).
	float4 riverFlow;
	// cClusterFlowTextureSize.xy (texels) in xy, x = 1 when the flow map is bound.
	float4 riverFlowSize;
	float4 riverFlowFlags;
	// cCamDirection of the MAIN camera block (xz used): the planar reflection's vertical slide is
	// saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth (water_ocean.fx:408).
	float4 waterCamDir;
	// The vertex stage's cTerrainSize.zw (functions_terrain.fxh:232) and whether t53 is a real map:
	// xy = 1 / the coarse height map's world extent, z = 1 when t53 holds Terrain/CoarseHeightMap.
	// They are the water VS's SampleTerrainHeightMap inputs (:154); values from the shipped map
	// dimensions, never a typed-in extent.
	float4 waterTerrain;
	// x = 1 when the session's render path (RenderPath.WaterSky) names the frame's own sky as the
	// reflected source: Anno 117's PhysicalSkyPS drew it into this frame instead of 1800's cbScattering
	// graphs. Then cSkyRenderTarget's stand-in - the sky the water reflects - is that frame's own sky,
	// read along the reflected view, instead of the 1800 scattering function evaluated with a block
	// that carries no 117 values. Written by WaterPass.SetSkyFromFrame from the session's RenderPath;
	// it is a path flag, never a "is the pass ready" probe.
	float4 waterSky;
};

struct WaterTargets
{
	float4 colour : SV_Target0;      // added to the scene
	float4 sceneWeight : SV_Target1; // multiplies the scene (dual-source blend, WaterPass.PipelineDescription)
};

struct WaterInput
{
	float3 position : POSITION;
};

// The surface's vertex-stage output and pixel-stage input: the shipped VSOutputWater's Position,
// PosWS (displaced) and PosWS2 (undisplaced) (water_ocean.fx:57-62, :88, :190-191). WaterPatch.hlsl's
// WaterPatchVS is vsWaterFFT and fills all three; WaterVS below is the diagnostic camera-centred quad,
// which keeps y = 0 and writes the same point to both world fields.
struct WaterSurface
{
	float4 position : SV_Position;   // :191, from the displaced PosWS
	float3 posWS : TEXCOORD0;        // :190, world position including the wave displacement
	float3 posWS2 : TEXCOORD1;       // :88, world position without it
};

// cWaterInfoMap: the island's WaterInfos cells, r = depth (functions_water.fxh:47-50).
Texture2D<float4> waterInfoTex : register(t40);
// waves_small_xz.dds / waves_small_y.dds: 512 x 512 x 48 BC6H_SF16 (one time slice per Z
// coordinate), the shipped small-wave displacement.
Texture3D<float4> wavesXZ : register(t41);
Texture3D<float4> wavesY : register(t42);
// cWaterFoamMap (data/graphics/effects/water/foam01_0.dds) and cWaterFlowMap (the island's WaterFlow
// grid): water_ocean.fx:596-660, functions_water.fxh:56-63.
Texture2D<float4> waterFoamTex : register(t43);
Texture2D<float4> waterFlowTex : register(t44);
// cNoiseTex3D (data/graphics/effects/noise/noise_3d.dds, 64^3 R8): :272, :650.
Texture3D<float> waterNoise3D : register(t45);
// RT_SHADOW_DEPTH (terrain t6, heap slot 6): the same map the terrain PS compares against.
Texture2D<float> cShadowMap : register(t46);
// t47 is spare (a null descriptor, so the table stays contiguous).
// cLargeWaveDisplacementMap: the ocean FFT's wrap-up output, xyz = choppy displacement in the FFT
// map's uv space (functions_water.fxh:76 reads it as .xyz, water_ocean.fx:1211 writes dx,dy,dz).
Texture2D<float4> largeWaveDisplacement : register(t48);
// cLargeWaveGradientMap / cSmallWaveGradientMap: xy = gradient, a = Jacobian fold squared
// (csOceanGradients(2)); psWaterFFT samples both with auto-mip (water_ocean.fx:248-249) - that
// filtering is what stops the per-pixel wave normal from aliasing into shimmer.
Texture2D<float4> largeWaveGradient : register(t49);
Texture2D<float4> smallWaveGradient : register(t50);
// cPerlinNoiseTex: data/graphics/effects/noise/perlin_noise.dds, sampled for the far-field blend
// (:139-143 / :260-268), .w = height, .xy = gradient.
Texture2D<float4> perlinNoiseTex : register(t51);
// cNoiseTex2 (data/graphics/effects/noise/noise01_0.dds): the fake-cloud reflection (:374-400) and,
// through water_physical_waves.fx, the foam noise and the coast/beach wave break-up.
Texture2D<float4> noise01Tex : register(t52);
// cTerrainHeightTex (t53): the island's Terrain/CoarseHeightMap as R32_Float world units, two texels
// per world unit (functions_terrain.fxh:218-223, the viewer's RenderOmission-free copy of it). The
// surf step (water_physical_waves.fx) reads it, and so does vsWaterFFT's shallow-beach damping
// (:154-157): the vertex stage is its only reader on the surface.
Texture2D<float> terrainHeightTex : register(t53);
// cPhysicalWavesMap0/1 and the normals map written by csPhysicalWaves (water_physical_waves.fx):
// state0 .x height / .y previous / .z FFT foam / .w physical foam, normals .xy Sobel / .zw choppy.
Texture2D<float4> physicalWaves0 : register(t54);
Texture2D<float4> physicalWaves1 : register(t55);
Texture2D<float4> physicalWaveNormals : register(t56);
// cColorBufferCopy: the opaque scene colour before the water (water_ocean.fx:488-489), a resolve of
// the scene target taken just before the water draw (Dx12Viewer.Water.cs CopySceneColourForWater).
Texture2D<float4> sceneColourTex : register(t57);
// cInlandWaterClusterFlowTex (water_inland_water.fx:97-100): the CPU-built river flow field.
Texture2D<float4> riverFlowTex : register(t58);
// The scene depth as R32_Float (the resource is R32_Typeless so the D32 DSV and this SRV share
// one allocation). Register t7: the terrain table owns t0..t5 and the water has its own table.
Texture2D<float> waterDepthTex : register(t7);
// cReflectionColorMap (RT_REFLECTION_MAP_COLOR, 774): the terrain-only render of the island through
// the mirrored camera (plane y = 0.02), 3 mips. It is sampled at LOD = roughness (1.0..2.25,
// water_ocean.fx:411), which is why the target carries a mip chain (Dx12Viewer.Passes.ReflectionPass).
// t9 is the engine's measured register for this map (ocean ps t9 = 774).
Texture2D<float4> reflectionColorMap : register(t9);
// cReflectionDepthMap (RT_REFLECTION_MAP_DEPTH, 775): the reflection run's own depth, read as a
// plain float and used only to slide the lookup vertically (water_ocean.fx:407-409). The engine's
// register for it was not measured; t10 is this port's choice, printed on every run.
Texture2D<float> reflectionDepthMap : register(t10);

SamplerState waterAniso : register(s5);   // cAnisoWrapSampler, MAX_ANISOTROPY 8 (constants.fxh:358)
SamplerState waterWrap : register(s0);   // cLinearWrapSampler
SamplerState waterClamp : register(s1);  // cLinearClampSampler
SamplerComparisonState cShadowCmpSampler : register(s3); // the terrain's s3
SamplerState waterBorder : register(s4); // cLinearBorderSampler, the surf maps' sampler
SamplerState waterPointClamp : register(s2); // cPointClampSampler (water_ocean.fx:407)

// water_ocean.fx:206 ComputePhysicalWaves: (positionWS.xz - cPhysicalWaves.xy) * cPhysicalWaves.zw.
float2 PhysicalCoords(float2 worldXZ)
{
	return (worldXZ - waterPhys.xy) * waterPhys.z;
}

float4 PhysicalWaves(float2 uv)
{
	return waterPhys.w > 0.5f ? physicalWaves1.SampleLevel(waterBorder, uv, 0) : physicalWaves0.SampleLevel(waterBorder, uv, 0);
}

float4 PhysicalNormals(float2 uv)
{
	return physicalWaveNormals.SampleLevel(waterBorder, uv, 0);
}

#define LDR_COMPRESS_FACTOR 1.0

// include/functions.fxh:27-30 AbsPow = pow(abs(x), e). Declared with the helpers because every
// wave function below uses it.
//
// pow(0, 0) is 1 in the intrinsic's definition, but the hardware form exp2(e * log2(x)) is NaN for
// it (0 * -inf). A session whose cbScattering is the neutral identity (extinction 1, in-scattering
// 0) reaches exactly that pair and the NaN propagates through ApplyScattering into every surface,
// so it is completed here the same way as Terrain.hlsl. Non-zero operands are unchanged.
float AbsPow(float f, float e) { return (abs(f) == 0.0f && e == 0.0f) ? 1.0f : pow(abs(f), e); }
float3 AbsPow(float3 f, float3 e) { return float3(AbsPow(f.x, e.x), AbsPow(f.y, e.y), AbsPow(f.z, e.z)); }

// include/functions.fxh TriangleWave(x) = 1 - abs(frac(x * 2) * 2 - 1), used by the river foam (
// water_inland_water.fx:872-875).
float TriangleWave(float x)
{
	float f = frac(x * 2.0f);
	return 1.0f - abs(f * 2.0f - 1.0f);
}

// include/functions.fxh LinearStep: saturate((x - edge0) / (edge1 - edge0)).
float LinearStep(float edge0, float edge1, float x)
{
	return saturate((x - edge0) / max(edge1 - edge0, 1e-6f));
}

// terrain.fxh:1731 and water_ocean.fx:831 both end in CompressLDR; the viewer keeps the scene
// target linear and runs the whole tail in the combine pass, so the same helper is applied here.
float4 SceneColour(float3 linearColor)
{
	return float4(linearColor / LDR_COMPRESS_FACTOR, 1.0f);
}

// functions_terrain.fxh:229-235 SampleTerrainHeightMap: cTerrainSize.zw is 1 / the map's world
// extent and the half-texel offset is 0.25 at the shipped two texels per world unit (:218-221). The
// viewer's t53 already stores world units (Dx12Viewer.Props EnsurePropHeightTexture).
float SampleTerrainHeight(float3 positionWS)
{
	if (waterTerrain.z < 0.5f)
	{
		return 0.0f;
	}
	return terrainHeightTex.SampleLevel(waterClamp, (positionWS.xz + 0.25f) * waterTerrain.xy, 0).r;
}

// The quad's unit corners, centred on the camera and scaled to its far plane: the sea has no edge.
// This is the diagnostic A/B arm (ISLAND_WATER_QUAD=1), not the shipped vertex stage - the shipped
// one is WaterPatch.hlsl's WaterPatchVS. A quad has no vertex to displace, so it writes the same
// flat point to PosWS and PosWS2 and the arm shows the sea without wave geometry.
WaterSurface WaterVS(WaterInput input)
{
	float3 world = float3(cameraPosition.x + input.position.x * waterEdge.z, input.position.y, cameraPosition.z + input.position.z * waterEdge.z);
	WaterSurface output;
	output.position = mul(float4(world, 1.0f), viewProjection);
	output.posWS = world;
	output.posWS2 = world;
	return output;
}

// water_ocean.fx:129: uvCoords = posLocal.xz * cUVScale + cUVOffset.
float2 WaveCoords(float2 worldXZ)
{
	return worldXZ * waterWave.y + waterWave.z;
}

// functions_water.fxh:67-82 GetFFTWaveDisplacement, verbatim: the two shipped small-wave volumes at
// cWaveTime plus the FFT's large-wave displacement map, blended by the wave-depth channel
// (1 - waterDepth * 0.7 keeps at least 30% small waves as detail) and scaled by cDisplacementScale.
float3 GetFFTWaveDisplacement(float2 uvCoords, float waterDepth)
{
	float3 wavesSmall;
	float3 wavesLarge;
	wavesSmall.xz = wavesXZ.SampleLevel(waterWrap, float3(uvCoords, waterWave.x), 0).xy * 0.8;   // :73
	wavesSmall.y = wavesY.SampleLevel(waterWrap, float3(uvCoords, waterWave.x), 0).x * 0.8;       // :74
	wavesLarge = largeWaveDisplacement.SampleLevel(waterWrap, uvCoords, 0).xyz;                   // :76
	return (wavesSmall * (1.0 - waterDepth * 0.7) + wavesLarge * waterDepth) * waterWave.w;       // :79-81
}

// functions_water.fxh:86-100 GetFFTWaveHeight: the same blend on the height channel.
float GetFFTWaveHeight(float2 uvCoords, float waterDepth)
{
	float small = wavesY.SampleLevel(waterWrap, float3(uvCoords, waterWave.x), 0).x;
	float large = largeWaveDisplacement.SampleLevel(waterWrap, uvCoords, 0).y;
	return (small * (1.0 - waterDepth * 0.7) + large * waterDepth) * waterWave.w;
}

// water_ocean.fx:248-269: the wave normal's gradient is the two FFT gradient maps sampled with
// auto-mip (SAMPLETEXTURE2D_UPSCALED, which is what filters the normal to the pixel footprint),
// lerped by the wave-depth channel, blended with the perlin far field (:260-268) and scaled by the
// depth channel (:269). The maps carry the striping that csOceanGradients computed at this cWaveTime.
float2 WaveGradient(float2 uvCoords, float waterDepth, float depthChannel, float blendFactor)
{
	// :248 samples the SMALL gradient map with cLinearWrapSampler and :249 the large one with
	// cAnisoWrapSampler; using the anisotropic sampler for both was a port defect (found by comparing
	// the pixel consumer line by line). The shipped anisotropic filter stays on the large map only.
	float4 gradientSmall = smallWaveGradient.Sample(waterWrap, uvCoords);   // :248 cLinearWrapSampler
	float4 gradientLarge = largeWaveGradient.Sample(waterAniso, uvCoords);  // :249 cAnisoWrapSampler
	float4 gradient = lerp(gradientSmall, gradientLarge, waterDepth);       // :251
	float2 grad = gradient.xy;

	if (waterPerlinO.w > 0.5f)                                             // :260-268
	{
		// cUVBase is 0: the viewer draws one camera-centred quad, not the engine's patch cascade, so
		// there is no per-patch origin (printed as an omission on the CPU side).
		float2 perlinCoords = uvCoords * waterPerlinA.w;
		float2 perlin0 = perlinNoiseTex.Sample(waterWrap, perlinCoords * waterPerlinO.x + waterBlend.zw).xy;
		float2 perlin1 = perlinNoiseTex.Sample(waterWrap, perlinCoords * waterPerlinO.y + waterBlend.zw).xy;
		float2 perlin2 = perlinNoiseTex.Sample(waterWrap, perlinCoords * waterPerlinO.z + waterBlend.zw).xy;
		float2 perlin = perlin0 * waterPerlinG.x + perlin1 * waterPerlinG.y + perlin2 * waterPerlinG.z;
		grad = lerp(perlin, grad, blendFactor);
	}
	grad *= (0.5f + AbsPow(depthChannel, 0.1f) * 0.5f);                     // :269
	return grad;
}

// include/constants_scattering.fxh:12-13 SKY_SCATTERING_OPTIMIZATION_FACTOR.
float3 SkyOptimizationFactor()
{
	return float3(0.0f, cameraPosition.y * 0.0008f, 0.0f);
}

// include/functions_scattering.fxh:9-45 ComputeSkyColorHelper, verbatim. cScatteringZenithColor etc.
// are the packed registers; cScatteringRelativeCameraHeight and cScatteringCameraHeightFactor are
// the w lanes of the first two.
float3 ComputeSkyColorHelper(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight, float3 scatteringZenithColor, float3 scatteringHorizonColor, float fallOffFac, float sunStrength)
{
	normViewDirection = normalize(normViewDirection + SkyOptimizationFactor());

	float horizonColorAmount = 1.0f - saturate((normViewDirection.y + waterScatter[0].w) * waterScatter[1].w);

	viewDotLight = dot(normViewDirection, -lightDirectionUncapped);

	float viewDotLightSat = saturate(viewDotLight);

	float illumination = 0.5f + viewDotLightSat * viewDotLightSat * viewDotLightSat * (dayNight.z + dayNight.w * 1.2f);

	float3 horizonLerpFactors = AbsPow(float3(horizonColorAmount, horizonColorAmount, horizonColorAmount), waterScatter[2].xyz);
	horizonLerpFactors *= scatteringDepth;

	float3 outColor = lerp(scatteringZenithColor, scatteringHorizonColor, horizonLerpFactors);
	outColor *= illumination;

	float sunColorAmount = saturate(viewDotLightSat - waterScatter[3].w) * waterScatter[4].w * AbsPow(saturate(timeOfDay.y + dayNight.w), 0.2f);
	float3 sunAmount = AbsPow(scatteringDepth, 30.0f);

	outColor += waterScatter[3].xyz * AbsPow(float3(sunColorAmount, sunColorAmount, sunColorAmount), (waterScatter[4].xyz * fallOffFac)) * sunAmount * sunStrength;

	return outColor;
}

// sky.fx:46-55 ComputeSkyAndSunColor: the sky colour in a direction, scatteringDepth 1.
float3 ComputeSkyAndSunColor(in float3 normViewDirection)
{
	float viewDotLight;
	return ComputeSkyColorHelper(normalize(normViewDirection), float3(1.0f, 1.0f, 1.0f), viewDotLight, waterScatter[0].xyz, waterScatter[1].xyz, 1.0f, 1.0f);
}

// include/functions_scattering.fxh:49-52 ComputeSkyColor.
float3 ComputeSkyColor(in float3 normViewDirection, float3 scatteringDepth, out float viewDotLight)
{
	return ComputeSkyColorHelper(normViewDirection, scatteringDepth, viewDotLight, waterScatter[0].xyz, waterScatter[1].xyz, 1.0f, 1.0f);
}

// include/functions_scattering.fxh:60-83 ComputeScattering, verbatim. The cbScattering registers are
// this pass's own copy in b1 (waterScatter[7] = dwords 0..27, written by WaterPass.WriteConstants at
// target[52..79]): [2].w cScatteringIntensity, [5].xyz cScatteringDistanceFalloff, [5].w
// cScatteringStart, [6].x cScatteringFactor. cCamPosition is this block's cameraPosition.
void ComputeScattering(in float3 positionWS, out float3 extinction, out float3 inscattering)
{
	float3 viewDirWS = positionWS - cameraPosition;
	float viewDist = length(viewDirWS);
	viewDirWS = viewDist > 1e-6f ? viewDirWS / viewDist : float3(0.0f, 0.0f, 1.0f);   // Normalize

	float3 distanceWS = float3(viewDist, viewDist, viewDist);

	// [0,1] from scatteringStart to far plane
	float3 scatteringDepth = saturate((distanceWS - waterScatter[5].w) * waterScatter[6].x);

	float viewDotLight;
	float3 scatteredColor = ComputeSkyColor(viewDirWS, scatteringDepth, viewDotLight);

	// Pull the scattering towards the camera (functions_scattering.fxh:75-77)
	scatteringDepth = saturate(scatteringDepth * waterScatter[2].w);

	float3 scatterAmount = AbsPow(scatteringDepth, waterScatter[5].xyz);

	extinction = 1.0f - scatterAmount;
	inscattering = scatterAmount * scatteredColor;
}

// functions_water.fxh:199-207 GetWaterFakeLightingColor, verbatim (shadowFinal = 1).
float3 GetWaterFakeLightingColor(float nightFactor, float shadow)
{
	float3 lightAmbient = ambientShare * 0.2f;
	float3 totalLight = lightAmbient + diffuseShare;
	float lightIntensity = dot(float3(0.33f, 0.33f, 0.33f), totalLight);
	return lerp(lightAmbient * nightFactor, lerp(float3(lightIntensity, lightIntensity, lightIntensity), totalLight, 0.8f), shadow * nightFactor);
}

// functions_shadow.fxh:389-394 / :315, the same receiver the terrain uses. The map stores the
// ortho's raw [0,1] depth, so the bias ShadowPass.DepthBias is already in those units.
// The scene depth at an arbitrary pixel: the sky lookup's validity test (a pixel is sky when the
// opaque pass left its depth cleared). It exists as a function so the multisampled variant has a
// single site to rewrite, exactly like the two shipped depth reads below.
float FrameDepthAt(int2 pixel)
{
	return waterDepthTex.Load(int3(pixel, 0));
}

float ShadowFactor(float3 positionWS)
{
	float4 shadowCoord = mul(float4(positionWS, 1.0f), cMtxShadowVP);
	float2 uv = shadowCoord.xy;
	if (any(uv < 0.0f) || any(uv > 1.0f))
	{
		return 1.0f;
	}
	// water_ocean.fx:432 calls psShadow2Obj(8, 10, ...): filter radius 8, 10 taps at
	// cShadowSampleOffsets[i] (functions_shadow.fxh:36-64 SampleShadowmap). The offsets are runtime
	// state, in no shipped file: NOT FOUND, so one centre tap is taken (RO-WATER-SHADOW-TAPS, printed
	// by Dx12Viewer.Water.cs). No viewer disc stands in for the engine's offsets.
	float reference = shadowCoord.z - cShadowDepthBias;
	return cShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv, reference);
}

// functions_water.fxh:45-52 GetWaterInfos: cWaterInfoMap sampled at positionWS.xz * cWaterInfoCoord with
// cLinearClampSampler (:51 through defines.fxh:150 = SampleLevel, constants.fxh:353 = LINEAR/CLAMP). The
// viewer used Texture.Load (point), which is what turned the grid's 2 WS cells into visible rectangles.
// The viewer's cWaterInfoCoord is the island footprint (one texel per two world units, 0x141d19000).
float4 WaterInfo(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	// The engine has no "past the grid" case: it sizes a session-wide grid and fills every cell it does
	// not copy an island into with 0x0000ffff, i.e. (r,g,b,a) = (1,1,0,0) (0x141d18d70 dims/2 at
	// 0x141d18dab, fill at 0x141d18dd4). Returning g = 0 here instead zeroed the coast-wave weight the
	// surf step multiplies, so the open sea lost its wave height as well as its coast.
	if (any(worldXZ < waterFootprint.xy) || any(worldXZ >= waterFootprint.zw))
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	uint infoWidth, infoHeight;
	waterInfoTex.GetDimensions(infoWidth, infoHeight);
	float2 uv = (worldXZ - waterFootprint.xy) / max(waterFootprint.zw - waterFootprint.xy, 1e-3f);
	float4 cell = waterInfoTex.SampleLevel(waterClamp, uv, 0);
	// The session-wide grid the engine builds is filled with 0x0000ffff = (1,1,0,0) and each island's
	// populated coastal strip is then copied into it through a per-cell layer mask (0x141d9610 called
	// at 0x141d19126; docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) "the mask gate"); a copied cell is never all-zero, and an unwritten one
	// keeps the fill. This viewer samples the island's own grid, so a cell the mask rejects arrives as
	// (0,0,0,0) - which is not an engine value. Treating it as unwritten restores the shipped fill;
	// without this the rejected ring around the island read r=0, i.e. "no depth, no coast waves, no
	// beach", and the wave-set blend, normal scale and transparency ramp all stepped at that edge.
	if (all(cell == 0.0f))
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	return cell;
}

// functions_water.fxh:56-63 GetWaterFlow (flow direction in .rg, coast distance in .b). Outside the
// island's grid the engine's session-wide flow map holds its filler 0x00ff7f7f = (127,127,255,0)
// (0x141d18ed3), so the same value is returned here instead of the clamped border texel.
float4 FlowData(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	if (any(worldXZ < waterFootprint.xy) || any(worldXZ >= waterFootprint.zw))
	{
		return float4(127.0f / 255.0f, 127.0f / 255.0f, 1.0f, 0.0f);
	}
	float2 uv = (worldXZ - waterFootprint.xy) / max(waterFootprint.zw - waterFootprint.xy, 1e-3f);
	return waterFlowTex.SampleLevel(waterClamp, uv, 0);
}

// water_ocean.fx:272-273: animated noise for the roughness term and the foam bubbles.
float AnimNoise(float2 worldXZ)
{
	float noise = waterNoise3D.SampleLevel(waterWrap, float3(worldXZ * 0.2f, waterSun.w * 0.06f), 0).r;
	return saturate(AbsPow(noise, 3.0f) * 3.0f);
}

// functions_water.fxh:442-463 GetWaterSunDirectionWS. The viewer has one shipped light direction
// (the ambient document's <LightDirection>) and carries it in both cLgtDirection and
// cLgtDirectionUncapped; the engine's capped/uncapped split is not in the document, so the shipped
// mix reduces to that single vector.
float3 GetWaterSunDirectionWS()
{
	if (waterLight.w > 0.5f)
	{
		// cLgtCamBoundActive: the fake light from the right (:444-455). The view matrix is not in this
		// block, so the view-space direction is used as world space - the live capture has the flag at 0.
		return normalize(normalize(float3(1.0f, 0.0f, 1.8f)) + float3(0.0f, 1.4f, 0.0f));
	}
	return -normalize(lightDirectionUncapped + waterLight.xyz * 0.5f);
}

// The shipped procedural caustics (functions_water.fxh:104-167 + water_ocean.fx:509/:513) is spliced
// here by WaterPass.Source: DXC gets one source string with a null include handler, so an #include
// cannot resolve (docs/anno1800/water/ANNO1800-WATER.md (old CAUSTICS-PORT)).
// @@CAUSTICS_MODULE@@
// vsWaterFFT (Shaders/WaterPatch.hlsl) is spliced here by WaterPass.Compile, so the displaced vertex
// stage and this pixel stage compile as one translation unit and share every declaration and helper
// above (b0/b1, t40..t56, GetFFTWaveDisplacement, WaterInfo, the surf maps).
// @@WATER_PATCH_VS@@
WaterTargets WaterPS(WaterSurface input){
	float4 position = input.position;
	float depth = waterDepthTex.Load(int3(int2(position.xy), 0));
	float2 ndc = float2(
		position.x / max(waterParams.z, 1.0f) * 2.0f - 1.0f,
		1.0f - position.y / max(waterParams.w, 1.0f) * 2.0f);
	float4 bed = mul(float4(ndc, depth, 1.0f), waterInvViewProj);
	bed.xyz /= max(bed.w, 1e-6f);
	// The surface samples cDepthBufferCopy (the depth copy taken before the water draws, docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 5.5.1
	// pass 1), not the live target: the pass also writes the water stencil bit into that target, so it
	// binds its DSV and cannot read it. A nearest opaque surface at or above the water plane is land in
	// front of the water; a cleared depth is open ocean, which is the deep colour (the engine's ocean is
	// unbounded; the viewer widens the quad to the camera's own view range, so the canvas never shows a
	// water edge).
	bool openOcean = depth >= 1.0f;
	// The undisplaced world position of this fragment: the shipped vertex stage's PosWS2 (:88),
	// interpolated across the patch. For the flat 129x129 grid at y = 0 this is the same point the eye
	// ray met the sea plane at, which is what the port reconstructed here before the mesh existed; the
	// wave uv (:129), the water-info samples (:91) and the foam noise (:272) all use it.
	float3 surface = input.posWS2;

	// cWaterInfoMap under the surface point (one cell per two world units, 0x141d19000) with the
	// shipped 5-tap average of vsWaterFFT:96-103: avgDist 25 world units, * 0.2. waterDepth is the
	// small/large wave-set choice of the FFT blend (functions_water.fxh:79).
	float4 info = WaterInfo(surface.xz);
	float waterDepthAvg = 0.2f * (
		info.r
		+ WaterInfo(surface.xz + float2(0.0f, 25.0f)).r
		+ WaterInfo(surface.xz - float2(0.0f, 25.0f)).r
		+ WaterInfo(surface.xz + float2(25.0f, 0.0f)).r
		+ WaterInfo(surface.xz - float2(25.0f, 0.0f)).r);

	// FFT wave coordinates (:129) and the perlin blend band (:135-136): below PATCH_BLEND_BEGIN the
	// FFT displacement is used, beyond PATCH_BLEND_END the perlin height field.
	float2 uv = WaveCoords(surface.xz);
	// water_ocean.fx:596-600 foam coordinates and their 0.6-sharpened derivatives (before any discard).
	float2 foamTexCoords = surface.xz * 0.18f;
	float2 foamDX = ddx(foamTexCoords) * 0.6f;
	float2 foamDY = ddy(foamTexCoords) * 0.6f;
	float dist2D = length(surface.xz - cameraPosition.xz);
	float blendFactor = saturate((waterBlend.y - dist2D) / max(waterBlend.y - waterBlend.x, 1e-3f));
	blendFactor = AbsPow(blendFactor, 4.0f);

	// The wave normal, taken BEFORE any discard: its samples use ddx/ddy (auto-mip and the detail
	// gradients), which are undefined after a discard in HLSL.
	// water_ocean.fx:288-296: the surf step's displacement is sampled here for the turbulence term,
	// and :317-327 turns the wave height into an extra roughness on the open sea only.
	float2 physUV = PhysicalCoords(surface.xz);
	float4 physWaves = waterPhysFlags.x > 0.5f ? PhysicalWaves(physUV) : float4(0.0f, 0.0f, 0.0f, 0.0f);
	float4 physNormals = waterPhysFlags.x > 0.5f ? PhysicalNormals(physUV) : float4(0.0f, 0.0f, 0.0f, 0.0f);
	float physWaveHeight = AbsPow(physWaves.x, 0.8f) * 0.35f;                     // :169-170
	float4 flowData = FlowData(surface.xz);
	float2 grad = WaveGradient(uv, waterDepthAvg, info.r, blendFactor);
	float physTurbulence = saturate(AbsPow(LinearStep(0.02f, 0.4f, physWaveHeight), 0.5f) * 2.5f);   // :320
	float roughnessNoise = (0.5f + AnimNoise(surface.xz) * 0.5f) * physTurbulence * (flowData.b * flowData.b);
	float3 normal = normalize(float3(grad.x, waterWave2.x * (1.0f + roughnessNoise), grad.y));  // :282

	// :286-309 detail normals: the same two gradient maps at 6x the coordinates with explicit
	// derivatives, faded out over 96 world units, added to the base normal.
	float distToPixelWS = length(surface - cameraPosition);
	float detailNormalFac = 1.0f - saturate(distToPixelWS / 96.0f);
	detailNormalFac = LinearStep(0.1f, 1.0f, AbsPow(detailNormalFac, 2.5f));
	float2 detailTexCoords = uv * 6.0f;
	float2 dX = ddx(detailTexCoords);
	float2 dY = ddy(detailTexCoords);
	if (detailNormalFac > 0.0f)
	{
		float4 gradientSmall2 = smallWaveGradient.SampleGrad(waterWrap, detailTexCoords, dX, dY);   // :298
		float4 gradientLarge2 = largeWaveGradient.SampleGrad(waterWrap, detailTexCoords, dX, dY);   // :299
		float2 grad2 = lerp(gradientSmall2.xy, gradientLarge2.xy, waterDepthAvg);                   // :302
		float3 microbumpNormal = normalize(float3(grad2.x, waterWave2.x, grad2.y));                  // :305
		normal = normalize(normal + microbumpNormal * detailNormalFac);                             // :308
	}

	// :318-326: the surf normals are combined after the detail normals, doubled in weight so the
	// physical waves read as waves and not as a perturbation. physicalNormalWS is kept for the
	// caustics call site (:509), which passes it scaled by the wave height.
	float3 physicalNormalWS = float3(0.0f, 1.0f, 0.0f);
	if (waterPhysFlags.x > 0.5f)
	{
		// :326. The shipped factor assumes the Sobel pair is a normal-map vector; the sim's clamp
		// (|h| <= 1) lets the Sobel reach ~+-4 in theory and +-1.3 in the measured readback, where
		// sqrt(1 - |xy|^2) is NaN and the unguarded vector is a huge sideways normal. The guard is the
		// viewer rule: normalise the horizontal part when it exceeds unit length, so the surface stays a
		// unit normal and the lighting cannot blow up on a saturated crest.
		float2 surfNormal = physNormals.xy;
		float surfLength = length(surfNormal);
		if (surfLength > 1.0f)
		{
			surfNormal /= surfLength;
		}
		physicalNormalWS = float3(surfNormal.x, sqrt(saturate(1.0f - dot(surfNormal, surfNormal))), surfNormal.y);
		normal = normalize(normal * 2.0f + physicalNormalWS);
	}
	else
	{
		// The surf maps are not bound, so the caustics call gets no physical normal. That is a
		// substitution, printed once by the CPU side (RO-WATER-SURF water.surf.diagnostic).
		physicalNormalWS = float3(0.0f, 0.0f, 0.0f);
	}

	// water_ocean.fx:148-160 / :164-183: the FFT and surf displacements are the VERTEX stage's
	// (WaterPatch.hlsl, GetFFTWaveDisplacement at :148, the perlin fade at :151, the shallow damping at
	// :160, the surf height and choppiness at :175-179). The displaced world position arrives
	// interpolated in posWS, exactly as psWaterFFT reads input.PosWS (:190). Nothing is displaced
	// here: applying it a second time would move the shaded point off the mesh that now owns the
	// silhouette, the parallax and the crest's reflected image.
	float3 surfaceWS = input.posWS;
	float3 pixelToCam = normalize(cameraPosition - surfaceWS);

	// The pass' PSO carries the shipped depth test (ZEnable TRUE, ZFunc LESS, ZWriteEnable TRUE,
	// water_ocean.fx:1228-1239 with the engine defaults) against the frame DSV, and this distance
	// comparison is the same decision taken from the depth copy: the water fragment is hidden when the
	// opaque surface on the same eye ray is nearer than the displaced water surface. It stays because it
	// absorbs the depth reconstruct's quantisation where the two surfaces coincide (the 1 mm term is a
	// viewer epsilon, not a game value) and it is what hides a crest that rises above a low shoreline in
	// front of it, which is exactly the silhouette this displacement creates.
	if (!openOcean && length(bed.xyz - cameraPosition) < length(surfaceWS - cameraPosition) - 1e-3f)
	{
		discard;
	}

	// water_ocean.fx:454-455, :495-504, :505, :517.
	float viewDepthRange = waterParams.x * (1.0f - 0.85f * info.r);
	float lightDepthRange = waterMedia.x * (1.0f - 0.55f * info.r);
	float viewDepth = openOcean ? 1.0f : saturate((length(bed.xyz - cameraPosition) - distToPixelWS) / max(viewDepthRange, 1e-4f));
	float lightDepth = openOcean ? 1.0f : (abs(waterMedia.z) > 1e-4f && lightDepthRange > 1e-4f
		? saturate(((bed.y - waterParams.y) / waterMedia.z) / lightDepthRange) : 0.0f);
	float refractionLerp = pow(abs(viewDepth), 0.2f);
	// :517 `pow(abs(1 - lightDepth), (2 - shallow * 2) * cAbsorption)`, verbatim. cAbsorption is the
	// ambient document's <Absorption>, and when the document does not carry it (Anno 117 ships
	// <AbsorptionShallow> / <AbsorptionSmoothness> instead and has no <Absorption> at all) the exponent
	// is 0 while the base is exactly 0 on the open ocean, where lightDepth saturates to 1. pow(0, 0) is
	// indeterminate in HLSL - the hardware evaluates it as exp2(0 * log2(0)) = NaN - and that NaN
	// reaches the frame through the :521 lerp as black water from the edge of the scene depth to the
	// horizon. The repair touches only the indeterminate lane: every finite value the shipped
	// expression produces is kept bit for bit, and a NaN lane becomes 1 (no extinction), which is the
	// value pow(x, 0) already returns for every x > 0. WaterPass prints the omission that names the
	// missing field; with <Absorption> present nothing changes.
	float3 absorption = pow(abs(1.0f - lightDepth), max(0.01f, 2.0f - waterShallow.rgb * 2.0f) * waterMedia.y);
	absorption = select(isnan(absorption), float3(1.0f, 1.0f, 1.0f), absorption);

	// water_ocean.fx:467-489 refraction: the opaque colour behind the water, sampled at a coordinate
	// shifted by the wave normal and less so towards the shore. The viewer has both the depth and the
	// colour copy at [0,1] UV, so the shift is the shipped expression. The fallback (a refracted
	// sample that lands in front of the water is land) compares against this pixel's own depth, which
	// is the equivalent of the shipped `refractionDepth < input.PositionPS.z`.
	// reflectionOffsetFactor (:350-357) is hoisted here because the refraction shift uses it.
	float reflectionOffsetFactor = (1.0f - saturate(distToPixelWS / 256.0f)) * 0.2f;
	float3 reflectedViewWS = reflect(-pixelToCam, normal);
	reflectionOffsetFactor += pow(saturate(-dot(reflectedViewWS, pixelToCam)), 8.0f) * 0.5f;
	float2 positionTS = float2(position.x / max(waterParams.z, 1.0f), position.y / max(waterParams.w, 1.0f));
	float2 refractionUV = positionTS + normal.xz * reflectionOffsetFactor * 0.4f * saturate(surfaceWS.y - bed.y);
	float refractionDepth = waterDepthTex.Load(int3(int2(refractionUV * float2(waterParams.zw)), 0));
	if (refractionDepth < depth)
	{
		refractionUV = positionTS;
		refractionDepth = depth;
	}
	float3 refractionColour = max(float3(0.0f, 0.0f, 0.0f), sceneColourTex.SampleLevel(waterClamp, refractionUV, 0).rgb);

	// :245, :443, :449-450: nightFactor = clamp(cDayNight.x^2, 0.2, 1.0), and with
	// cWaterQuality = 1 (clean) the deep colour is the base. roughness is 1, so
	// waterColor.g *= 1.25 - 0.25 * roughness (:450) is exactly 1.
	float nightFactor = clamp(dayNight.x * dayNight.x, 0.2, 1.0);
	// :432-437 psShadow2Obj: shadowFinal from RT_SHADOW_DEPTH, and :449
	// baseWaterColorDeep * (0.5 + nightFactor * 0.5) * (0.55 + shadowFinal * 0.45).
	float shadowFinal = ShadowFactor(surfaceWS);
	float3 colour = waterDeep.rgb * (0.5f + nightFactor * 0.5f) * (0.55f + shadowFinal * 0.45f);
	// :349-350, :450: roughness = 1 + roughnessNoise * 1.25 and waterColor.g *= 1.25 - 0.25 * roughness.
	float roughness = 1.0f + roughnessNoise * 1.25f;
	colour.g *= 1.25f - 0.25f * roughness;

	// :505-521 refraction + caustics, then the lerp to the shaded water colour. The caustics term is
	// the shipped procedural one (WaterCaustics.hlsl): it needs the refracted colour, the wave normals
	// and the region's <CausticsIntensity> (waterPhysFlags.z), and it is 0 when that is absent.
	float causticIntensity = 0.0f;
	{
		float3 causticNormals = CausticPhysicalNormals(physicalNormalWS, physWaveHeight);
		causticIntensity = CausticIntensity(surfaceWS, bed.xyz, waterDepthAvg, uv, causticNormals, 1.0f);
		float3 caustics = ApplyCaustics(refractionColour, causticIntensity, waterSun.rgb, shadowFinal, waterPhysFlags.z);
		float3 refracted = (refractionColour + caustics) * absorption;
		colour = lerp(refracted, colour, refractionLerp);   // :521
	}
	// Diagnostic view (ISLAND_WATER_CAUSTIC_VIEW=1): the caustic intensity as grey.
	if (waterPhysFlags.w > 0.5f)
	{
		WaterTargets debugOutput;
		debugOutput.colour = float4(causticIntensity, causticIntensity, causticIntensity, 1.0f);
		debugOutput.sceneWeight = float4(0.0f, 0.0f, 0.0f, 1.0f);
		return debugOutput;
	}

	float3 reflectionColour = colour;
	float reflectAmount = 0.0f;
	// water_ocean.fx:338-430 and :528. The engine samples cSkyRenderTarget, which "contains the
	// scattering, only" (:365), so the reflected sky here is the same scattering function evaluated
	// along the reflected view (sky.fx:46-55), and the fake-cloud reflection (:374-400) is added from
	// cNoiseTex2. That sky is the fallback: where the planar map has no terrain (its alpha is 0, see
	// the shipped blur's step(0.001, a) test) the lerp below keeps it.
	{
		// The Fresnel weight is a large-scale property of the surface, and the port's wave normal is
		// resolved at 1 m texels, so weighting the sky with it puts a per-pixel sky/sea shatter on
		// the open sea. The engine reads this weight off a normal it has already filtered (the
		// gradient maps carry a full mip chain, water_ocean.f X:248-249); when the session's own
		// sky is the reflection (waterSky.x) the weight is taken from the flat surface normal, the
		// same direction the sky is evaluated along, so the reflection is smooth and the wave
		// normal still drives every other term (specular, detail normals, refraction).
		float3 fresnelNormal = waterSky.x > 0.5f ? float3(0.0f, 1.0f, 0.0f) : normal;
		float nDotV = saturate(dot(pixelToCam, fresnelNormal));
		float fresnel = lerp(0.2f, 1.0f, pow(abs(1.0f - nDotV), 3.5f));
		float reflectionViewDotLight;
		// The engine samples the 64^2 cube at LOD roughness * 4 (roughness 1..2.25), i.e. its top
		// mips, which average the reflected direction over several degrees. Evaluating the sky along
		// the flat reflection direction is that blur; the wave normal still drives the Fresnel weight.
		float3 reflectionSky = ComputeSkyColorHelper(normalize(reflect(-pixelToCam, float3(0.0f, 1.0f, 0.0f))), float3(1.0f, 1.0f, 1.0f), reflectionViewDotLight, waterScatter[0].xyz, waterScatter[1].xyz, 1.0f, 0.0f);
		// cSkyRenderTarget always holds the sky, so the shipped lerp below never replaces the surface
		// with nothing. This port's substitute for that target is the scattering function evaluated
		// along the reflected view, and a game whose ambient document carries no 1800 scattering block
		// (Anno 117: <PhysicalAtmosphere> instead of the keyframe graphs, cbScattering = the neutral
		// identity of Dx12Viewer.FillNeutralScattering, zenith and horizon colour both 0) gets a zero
		// sky. At grazing angles reflectAmount reaches 1, so that zero used to replace the whole open
		// sea with black from the edge of the scene depth to the horizon. The neutral identity for a
		// missing reflection is "reflect nothing": the surface keeps its own shaded colour, and the
		// planar map still contributes where it has terrain (its alpha is 0 elsewhere, :79-80). The
		// test is the scattering block's own data, not a scale: WaterPass prints the omission naming
		// the missing block, and with a populated block the shipped expression runs unchanged.
		if (dot(waterScatter[0].xyz, float3(1.0f, 1.0f, 1.0f)) + dot(waterScatter[1].xyz, float3(1.0f, 1.0f, 1.0f)) <= 1e-6f)
		{
			reflectionSky = colour;
		}
		// waterSky.x: the session's render path names the frame's own sky (RenderPath.WaterSky =
		// FrameSky, a 117 path). Anno 117's PhysicalSkyPS (PhysicalAtmosphere.hlsl SkyRadiance =
		// fx/sky.fx:853-927) draws it, and the same pass draws it INTO the planar reflection target
		// from the mirrored camera (PhysicalSkyPass.DrawReflection). The block below therefore takes the
		// reflected radiance from that map where its depth is still the cleared value - the engine's
		// cSkyRenderTarget, read at the coordinate :404-406 computes - instead of the 1800 block above,
		// which carries no 117 values. No second copy of the atmosphere model runs in this shader, and
		// an 1800 session's RenderPath cannot set this flag.
		// :528: reflection weight fresnel * (0.6 + shadowFinal * 0.4).
		reflectAmount = fresnel * (0.6f + shadowFinal * 0.4f);

		// water_ocean.fx:374-400 + functions_sky.fxh:126-158: the fake cloud reflection. It needs only
		// cNoiseTex2, and the engine's own comment says it is what makes waves visible when no
		// specular is in view. The sin/cos-free parallax term floats the noise at a fixed distance.
		{
			float2 baseUV = surfaceWS.xz * 0.001f;
			float2 parallaxUV = -(pixelToCam.xz / max(pixelToCam.y, 1e-4f));
			float2 distortionUV = reflectedViewWS.xz;
			float2 cloudUV = baseUV + (parallaxUV * 0.02f) + (distortionUV * 0.6f);
			float4 cloudSample = noise01Tex.Sample(waterWrap, cloudUV);
			float finalCloudMask = saturate(lerp(0.8f, cloudSample.g, 3.0f));
			finalCloudMask *= dot(pixelToCam, float3(0.0f, 1.0f, 0.0f));
			float4 cloudColor = float4(0.75f, 0.75f, 0.75f, 1.0f);
			// DarkenCloudsAtNight
			cloudColor.rgb *= AbsPow(1.0f - dayNight.y * 0.8f, 2.5f);
			// ApplyCloudIllumination
			float cloudViewDotLight = dot(reflectedViewWS, -lightDirectionUncapped);
			float cloudFront = AbsPow(((-cloudViewDotLight + 1.0f) * 0.5f), 0.3f) * cloudColor.a * 0.5f * AbsPow(dayNight.x, 4.0f);
			float cloudBack = AbsPow(saturate(cloudViewDotLight), 16.0f) * AbsPow(saturate(0.86f - cloudColor.a), 1.6f) * 10.0f;
			float cloudIllumination = saturate(cloudFront + cloudBack);
			float3 sunColour = waterSun.rgb;
			if (length(sunColour) > 1e-5f)
			{
				float3 illuminationColor = normalize(sunColour) * 10.0f;
				cloudColor.rgb = lerp(cloudColor.rgb, cloudColor.rgb * illuminationColor, cloudIllumination);
			}
			reflectionSky = lerp(reflectionSky, cloudColor.rgb, finalCloudMask * 0.25f);   // :400
		}

		// water_ocean.fx:403-430, the ENABLE_REFLECTION_MAP arm. waterEdge.y is 1 when the planar map
		// and its depth are bound (WaterPass.SetReflectionBound); otherwise the engine's #else arm at
		// :429 is what runs, exactly as before this pass existed.
		if (waterEdge.y > 0.5f)
		{
			// :202 + :404. cMtxViewProjTex is the MAIN camera's world -> [0,1]^2 texture projection
			// (y flipped, constants.fxh:232): the lookup mirrors the surface point about y = 0 with
			// -max(0, y) - the shader bakes in plane 0 where the render camera mirrors about 0.02, a
			// 2 cm discrepancy the port reproduces rather than fixes (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) section 5.6) - and the
			// bias below is that texture projection's half-scale / y flip, which is why .xy/.z lands in
			// [0,1] exactly as the engine's matrix product does.
			float4 reflectClip = mul(float4(surfaceWS.x, -max(0.0f, surfaceWS.y), surfaceWS.z, 1.0f), viewProjection);
			float3 positionReflectTS = float3(reflectClip.x * 0.5f + reflectClip.w * 0.5f,
				-reflectClip.y * 0.5f + reflectClip.w * 0.5f,
				reflectClip.w);
			positionReflectTS.xy /= positionReflectTS.z;                                    // :404

			float2 reflectionCoord = positionReflectTS.xy + normal.xz * reflectionOffsetFactor;   // :406
			// :407 SAMPLEDEPTH(cReflectionDepthMap, cPointClampSampler, ...). No CROP(): the engine's
			// WATER_COORDINATE_CROPPING multiplies by cViewportCropFactor (:31), and the viewer's water
			// target is uncropped, so the factor is (1,1) and the multiply is skipped (WATER-REFLECTION-MATH section 5.2).
			float reflectionDepth = reflectionDepthMap.SampleLevel(waterPointClamp, reflectionCoord, 0);
			// waterSky.x: the session's own sky, as the engine's cSkyRenderTarget holds it. The
			// physical-atmosphere pass draws it into THIS target from the mirrored camera
			// (PhysicalSkyPass.DrawReflection), so the texel the shipped :404-406 coordinate names is
			// the sky along the reflected view - at any camera pitch, including the ones where the
			// main frame contains no sky at all (a downward camera fills the frame with sea, and
			// reading the frame there sampled the island and smeared it into a vertical curtain).
			// The map's own depth separates sky from terrain: the sky pass writes z = 0.99999 over
			// the cleared target, terrain writes its depth.
			if (waterSky.x > 0.5f)
			{
				// The UNJITTERED coordinate: the wave normal jitter (:406) crosses the island silhouette
				// per pixel, so a jittered test flipped sky/terrain from texel to texel and printed the
				// terrain as single-pixel specks over the sea. The sky is a smooth function of the
				// reflected direction, so it is read at the mirror projection the shipped :404 computes
				// and only where that texel is sky.
				// From the UNDISPLACED surface point (posWS2, surface): the sky is a smooth function of
				// the reflected direction, and using the wave-displaced point made the far field change
				// with the wave clock (the mirror coordinate moved with every crest), which the far-field
				// invariance gate forbids. The terrain reflection below keeps the displaced coordinate,
				// as the shipped :404 does.
				float4 skyClip = mul(float4(surface.x, -max(0.0f, surface.y), surface.z, 1.0f), viewProjection);
				float2 skyCoord = float2((skyClip.x * 0.5f) + (skyClip.w * 0.5f), (skyClip.w * 0.5f) - (skyClip.y * 0.5f)) / max(skyClip.w, 1e-4f);
				if (reflectionDepthMap.SampleLevel(waterPointClamp, skyCoord, 0) >= 0.999f)
				{
					reflectionSky = reflectionColorMap.SampleLevel(waterClamp, skyCoord, 0).rgb;
				}
			}
			// :408-409 the vertical slide, in texture units of the reflection map's own depth.
			float2 reflectionCoordOffset = float2(0.0f, saturate(dot(waterCamDir.xz, normal.xz)) * 0.5f * reflectionDepth);
			reflectionCoord -= reflectionCoordOffset;

			// :411 DecompressLDR(SAMPLETEXTURE2D_LOD(cReflectionColorMap, cLinearClampSampler, coord, roughness)).
			// The LOD is the roughness itself, which is why the target has 3 mips. DecompressLDR is
			// the identity here: the map is R16G16B16A16_FLOAT and the terrain writes it through the
			// same LDR_COMPRESS_FACTOR = 1.0 SceneColour the main target uses (functions.fxh:85-91,
			// the HDR_ENABLED branch the game runs).
			float4 reflectionMap = reflectionColorMap.SampleLevel(waterClamp, reflectionCoord, roughness);

			// :414-415 "Show the planar/mirror reflectionmap only if the wave reflected view vector is
			// similar to the planar reflected view vector"; min(0.9) because the engine's author wants
			// no too-perfect terrain reflections.
			float planarReflection = AbsPow(normal.y, 1.0f + roughness * 32.0f);
			float reflectionMapAlpha = min(0.9f, reflectionMap.a * planarReflection);
			// The physical-atmosphere sky pass draws into this target with alpha = 1 (PhysicalSkyPS
			// returns float4(radiance, 1)), which breaks the shipped invariant the alpha blend relies on
			// - "its alpha is 0 there", i.e. the map carries terrain and nothing else
			// (water_reflection.fx:79-80). Without this test the map's SKY is mixed into the reflected
			// colour at up to 0.9, so a frame in which that sky is stale or not yet written darkens the
			// open sea with a coastline-shaped boundary (the map's terrain silhouette). The map's own
			// depth separates the two: terrain writes its depth, the sky stays at the cleared value, so
			// the map contributes only where it really holds geometry and the sky always comes from
			// waterSky.x's source above.
			if (waterSky.x > 0.5f)
			{
				reflectionMapAlpha *= step(reflectionDepth, 0.999f);
			}
			// :423-425 (HACK - SEVEN-15928) reduce the terrain/object reflection when the view ray
			// points to the horizon.
			float reflectHorizonFactor = 1.0f - pow(1.0f - abs(pixelToCam.y), 4.0f);
			reflectionMapAlpha *= reflectHorizonFactor * 0.4f + 0.6f;

			reflectionColour = lerp(reflectionSky, reflectionMap.rgb, reflectionMapAlpha);   // :427
		}
		else
		{
			reflectionColour = reflectionSky;                                                // :429
		}
	}

	// :586-700 foam. cWaterInfoMap.a is the painted gate; the surf step adds the crest foam (waveFoam,
	// .z) and the physical-wave foam (.w), so breakers appear without any painted cell. cWaterFoamMap
	// is sampled at PosWS2.xz * 0.18 (fine) and * 0.7 (coarse), the flow map moves it
	// (functions_water.fxh:56-63) and cNoiseTex3D supplies the bubbles (:650).
	float finalFoam = 0.0f;
	float waveFoam = saturate(physWaves.z);
	float physicalFoam = saturate(physWaves.w);
	float isThereFoam = info.a + waveFoam + AbsPow(physicalFoam, 1.5f);   // :589-593
	float3 foamColour = GetWaterFakeLightingColor(nightFactor, shadowFinal);
	// :596-600: the foam derivatives are taken outside the branch and sharpened by 0.6, and both
	// samples go through SAMPLETEXTURE2D_UPSCALED_GRAD (:617-618). The port sampled mip 0, which
	// aliases the 0.18-scale foam into speckle away from the camera and drops the painted coast line.
	// (foamTexCoords / foamDX / foamDY are taken above, before the discard.)
	float foamPainted = 0.0f;
	if (isThereFoam > 0.01f)
	{
		float cTimer = waterSun.w;
		float flowIntensity = sin(cTimer * 0.5f) * AbsPow(1.0f - saturate(flowData.b), 3.0f) * (2.0f + info.b);
		float2 flowDir = flowData.rg * 2.0f - 1.0f;
		float flowLength = length(flowDir);
		flowDir = flowLength > 1e-4f ? normalize(flowDir) * min(0.03f, flowLength) * flowIntensity : float2(0.0f, 0.0f);
		float4 foamFine = waterFoamTex.SampleGrad(waterWrap, foamTexCoords + flowDir, foamDX, foamDY);                // :617
		float4 foamCoarse = waterFoamTex.SampleGrad(waterWrap, foamTexCoords * 0.7f + flowDir, foamDX, foamDY) * 0.8f;   // :618
		float animNoise = AnimNoise(surface.xz);
		float animNoise2 = saturate(AbsPow(waterNoise3D.SampleLevel(waterWrap, float3(surface.xz * 0.1f, cTimer * 0.03f), 0).r, 3.0f) * 3.0f);

		// :629-641: the crest and physical-wave foam, at three mask levels each, plus the air bubbles
		// under the foam. TerrainShallow.y is 0 (the quad does not sample the terrain height).
		float4 foamses = lerp(foamFine, foamCoarse, saturate(AbsPow(physWaveHeight, 4.0f)));
		foamses.r = lerp(foamses.b * foamses.b, foamses.r, saturate(AbsPow(physWaveHeight, 6.0f)));
		float foam1 = waveFoam * foamses.b + AbsPow(waveFoam, 2.0f) * foamses.g + AbsPow(waveFoam, 4.0f) * foamses.r * 3.0f;
		float foam2 = AbsPow(physicalFoam, 1.5f) * foamses.b + AbsPow(physicalFoam, 3.0f) * foamses.g + AbsPow(physicalFoam, 6.0f) * foamses.r * 2.0f;
		float bubbles = foamses.a * animNoise * (waveFoam + AbsPow(physicalFoam, 2.0f));
		colour = lerp(colour, float3(0.3f, 0.7f, 0.6f) * foamColour, saturate(bubbles));
		finalFoam += saturate(foam1 + foam2);

		// :652-658 painted (static) foam
		float paintedFoam = AbsPow(lerp(foamFine.b, lerp(foamFine.g, foamFine.r, animNoise), info.a * info.a) * info.a * 2.5f * animNoise2, 2.0f);
		foamPainted = paintedFoam;
		finalFoam += paintedFoam;
	}

	// :663-673 the sun/moon spot. It is the shipped pair of lobes (pow 350 and pow 4000) on the
	// angle between the reflected view and the sun direction; the normal it is measured against is
	// now the mip-filtered gradient normal, so a wave slope that catches the sun is a lobe of several
	// pixels rather than a single-pixel firefly.
	{
		float3 sunDirWS = GetWaterSunDirectionWS();          // functions_water.fxh:442-463
		float specIntensity = saturate(dot(reflectedViewWS, sunDirWS));
		float specSoft = saturate(pow(specIntensity, 350.0f));
		float specHard = saturate(pow(specIntensity, 4000.0f));
		float3 sunOrMoonColor0 = float3(0.85f, 0.95f, 1.0f) * waterSun.rgb;   // :530
		float3 specColor = sunOrMoonColor0 * AbsPow(shadowFinal, 4.0f) * (1.0f - pow(saturate(finalFoam * 2.0f), 0.4f));
		colour += specColor * specSoft * 0.1f + specColor * specHard * 4.0f;
	}

	// :680-689: the shore transparency, then the final scene blend `output = added + scene * weight`
	// (the shipped pixel shader's lerp from cColorBufferCopy to waterColor at `transparency`, expressed
	// as our dual-source blend). The refracted bed is already inside `colour` (:505-521), so the weight
	// is exactly 1 - transparency; the old absorption term stood in for the missing colour copy.
	float transparency = openOcean ? 1.0f : saturate((surfaceWS.y - bed.y) * (2.0f + min(30.0f, info.r * info.r * 20.0f + (1.0f - info.b) * 20.0f)));
	float3 composed = lerp(colour, reflectionColour, reflectAmount);


	// :534-578 double-refracted light at the wave crests: the shipped lobe that makes a lit crest glow
	// green-teal. It needs only the normal, the light direction and the folded Jacobian (gradient.a).
	{
		float3 pixelToScatterLightWS = normalize(float3(-lightDirectionUncapped.x, 0.16f, -lightDirectionUncapped.z));
		// The crest mask of the double-refracted-light term. 117 samples it at EXPLICIT LOD 1
		// (functions_water.fxh:752-759, SAMPLETEXTURE2DARRAY_LOD(..., 1)), and 1800 samples its own
		// gradient maps through SAMPLETEXTURE2D_UPSCALED = SampleBias(cUpscaleMipBias); this port had
		// the implicit LOD here, i.e. neither. In the session's own-sky regime the shipped LOD is used;
		// 1800 keeps its sample untouched so its frame is bit-identical.
		float gradientA = waterSky.x > 0.5f
			? lerp(smallWaveGradient.SampleLevel(waterWrap, uv, 1.0f).a, largeWaveGradient.SampleLevel(waterWrap, uv, 1.0f).a, waterDepthAvg)
			: lerp(smallWaveGradient.Sample(waterWrap, uv).a, largeWaveGradient.Sample(waterWrap, uv).a, waterDepthAvg);
		float scatterFactor = 1.5f * saturate(surfaceWS.y * 0.25f + 0.25f);
		scatterFactor *= shadowFinal * pow(max(0.0f, dot(normalize(float3(pixelToScatterLightWS.x, 0.0f, pixelToScatterLightWS.z)), -pixelToCam)), 2.0f);
		scatterFactor *= pow(max(0.0f, 1.0f - dot(pixelToScatterLightWS, normal)), 8.0f);
		scatterFactor += shadowFinal * 0.5f * saturate(gradientA + max(0.0f, surfaceWS.y * 0.25f + 0.2f))
			* max(0.0f, dot(pixelToCam, normal))
			* pow(max(0.0f, 1.0f - pixelToCam.y), 1.5f)
			* (100.0f / (100.0f + distToPixelWS));
		scatterFactor *= 0.1f + 0.9f * flowData.b;
		scatterFactor *= dayNight.z * 0.95f + 0.05f;
		scatterFactor *= 0.5f;
		composed += float3(0.1f, 0.8f, 0.6f) * scatterFactor;
	}
	// :648 then :658: two sequential lerps (dynamic foam, then painted foam), not one lerp of the sum.
	composed = lerp(composed, foamColour, saturate(finalFoam - foamPainted));
	composed = lerp(composed, foamColour, saturate(foamPainted));
	WaterTargets output;
	// Diagnostic view (ISLAND_WATER_SURF_VIEW=1): r = |surf height| x 4, g = FFT crest foam, b =
	// physical foam. It replaces the water colour and adds nothing, so the shown image is the map.
	if (waterPhysFlags.y > 0.5f)
	{
		output.colour = float4(saturate(abs(physWaves.x) * 4.0f), saturate(physWaves.z), saturate(physWaves.w), 1.0f);
		output.sceneWeight = float4(0.0f, 0.0f, 0.0f, 1.0f);
		return output;
	}
	// water_ocean.fx:689 `waterColor = lerp(colorBuffer.rgb, waterColor, transparency)` with :692
	// `output.a = 1`: ONE scalar weight for all three channels. The blend is src*1 + dst*src1
	// (WaterPass.PipelineDescription), so src1 must carry (1 - transparency) in every colour lane;
	// with the g/b lanes left at 1.0 the whole scene behind the sea was added back at full strength,
	// which is the flat cyan sheet (the cColorBufferCopy sky seen through an otherwise opaque
	// surface) and the terrain apron showing through the open water.
	float sceneWeight = 1.0f - transparency;
	// water_ocean.fx:702 `ApplyScattering(output.Color.rgb, Extinction, Inscattering, PosWS)`,
	// between the :689 blend with cColorBufferCopy and the :831 CompressLDR.
	// functions_scattering.fxh:99-128 with VOLUMETRIC_SCATTERING undefined: sample = 0.5 (:124), so
	// `color = color * extinction + inscattering * (sample + 0.5)` is exactly
	// `color * extinction + inscattering` (:127).
	//
	// The shipped term is applied to the composited pixel - ext*(t*water + (1-t)*scene) + inscat,
	// with t = transparency (:689) - while this pass composites in the blend unit
	// (out = src + dst*src1, WaterPass.PipelineDescription). The same value is produced by scaling
	// BOTH halves by the extinction and putting the unscaled inscattering in the source:
	//   out = t*water*ext + inscat + (1-t)*scene*ext.
	float3 extinction;
	float3 inscattering;
	ComputeScattering(surfaceWS, extinction, inscattering);
	output.colour = SceneColour(composed * extinction * transparency + inscattering);
	output.sceneWeight = float4(sceneWeight * extinction, 1.0f);
	return output;
}

// ---------------------------------------------------------------------------------------------
// Rivers (water_inland_water.fx vsRiver/psRiver). The ribbon mesh is built on the CPU exactly as
// the capture shows (two vertices per knot at p +/- w/2 * perpendicular, y = p.y); the vertex colour
// is the object's WaterColor / 255 (no sRGB decode: cInlandWaterColor is that byte triple).
// ---------------------------------------------------------------------------------------------

struct RiverInput
{
	float3 position : POSITION;
	float3 colour : COLOR;
	float turbidity : TEXCOORD0;
	float fade : TEXCOORD1;
};

struct RiverOutput
{
	float4 position : SV_Position;
	float3 world : TEXCOORD0;
	float3 colour : TEXCOORD1;
	float turbidity : TEXCOORD2;
	float fade : TEXCOORD3;
};

RiverOutput RiverVS(RiverInput input)
{
	RiverOutput output;
	output.world = input.position;
	output.colour = input.colour;
	output.turbidity = input.turbidity;
	output.fade = input.fade;
	output.position = mul(float4(input.position, 1.0f), viewProjection);
	return output;
}

// ---------------------------------------------------------------------------------------------
// water_inland_water.fx:1062-1085 vsRiverClearDepth / psRiverClearDepth: the river technique's
// pass 0. It writes no colour and puts every fragment on the far plane (z = w, so the depth becomes
// 1.0 after the divide), which clears the ocean's depth where the water stencil bit is set - a river
// mouth the sea covers is not clipped by the sea. The state block (sbInlandWaterClearDepthOnOcean,
// :1347-1363) does the rest: ZFunc ALWAYS, ZWriteEnable TRUE, stencil EQUAL ref 4 mask 4, all KEEP.
// ---------------------------------------------------------------------------------------------

struct RiverClearDepthOutput
{
	float4 position : SV_Position;
};

RiverClearDepthOutput RiverClearDepthVS(RiverInput input)
{
	RiverClearDepthOutput output;
	output.position = mul(float4(input.position, 1.0f), viewProjection);
	// z value will always be 1.0 after W division (:1074).
	output.position.z = output.position.w;
	return output;
}

// PSOutputRiverClearDepth is empty (:1077-1085): the pass writes no colour.
void RiverClearDepthPS(RiverClearDepthOutput input)
{
}

// ---------------------------------------------------------------------------------------------
// psRiver's flow field (water_inland_water.fx:47-207): the 2x2 texel fetch with bilinear weights,
// GetFlowDirection, GetSlowWaterFactor, GetWaveTexCoord and GetDirectionalWaves. The river normal
// scrolls along the current and the foam follows it, instead of the ribbon being a static sheet.
// ---------------------------------------------------------------------------------------------

struct RiverFlowSamples
{
	float4 w;          // every sample's bilinear weight
	float4 sample00;   // 10-----11
	float4 sample01;   // |       |
	float4 sample10;   // |       |
	float4 sample11;   // 00-----01
	int2 texel00;
	int2 texel01;
	int2 texel10;
	int2 texel11;
};

// :77-113 GetFlowDirections.
RiverFlowSamples RiverFlow(float3 positionWS)
{
	RiverFlowSamples result;
	if (riverFlowFlags.x < 0.5f)
	{
		result.w = float4(1.0f, 0.0f, 0.0f, 0.0f);
		result.sample00 = float4(0.5f, 0.5f, 0.0f, 0.0f);
		result.sample01 = result.sample00;
		result.sample10 = result.sample00;
		result.sample11 = result.sample00;
		result.texel00 = int2(0, 0);
		result.texel01 = int2(0, 0);
		result.texel10 = int2(0, 0);
		result.texel11 = int2(0, 0);
		return result;
	}
	float2 oneTexel = riverFlow.zw;
	float2 halfTexel = oneTexel * 0.5f;
	float2 uv = (positionWS.xz - riverFlow.xy) * riverFlow.zw - halfTexel;   // :85
	float2 uvTexels = uv * riverFlowSize.xy;                                 // :89
	result.texel00 = int2(uvTexels) + int2(0, 0);
	result.texel01 = int2(uvTexels) + int2(0, 1);
	result.texel10 = int2(uvTexels) + int2(1, 0);
	result.texel11 = int2(uvTexels) + int2(1, 1);
	result.sample00 = riverFlowTex.Load(int3(result.texel00, 0));            // TEXELFETCH2D (:97-100)
	result.sample01 = riverFlowTex.Load(int3(result.texel01, 0));
	result.sample10 = riverFlowTex.Load(int3(result.texel10, 0));
	result.sample11 = riverFlowTex.Load(int3(result.texel11, 0));
	float2 f = frac(uvTexels);                                              // :105-110
	result.w.x = (1.0f - f.x) * (1.0f - f.y);
	result.w.y = (1.0f - f.x) * (f.y);
	result.w.z = (f.x) * (1.0f - f.y);
	result.w.w = (f.x) * (f.y);
	return result;
}

// :115-127 GetFlowDirection.
float4 RiverFlowDirection(RiverFlowSamples samples)
{
	return samples.w.x * samples.sample00 + samples.w.y * samples.sample01
		+ samples.w.z * samples.sample10 + samples.w.w * samples.sample11;
}

// :47-57 GetSlowWaterFactor.
float RiverSlowWaterFactor(float alpha)
{
	float f = LinearStep(0.8f, 1.0f, 1.0f - alpha);
	return f * f;
}

// :132-183 GetWaveTexCoord, with RotateVec2D inlined.
float2 RiverWaveTexCoord(float2 texCoords, float4 flowSample, int2 texelPos, float maxSpeed, float speedVariance, bool twist, bool scaleByFlowSpeed, float time)
{
	float2 flowDir = flowSample.xy * 2.0f - 1.0f;
	float flowSpeed = max(0.01f, pow(flowSample.a, 2.0f));
	float speed = maxSpeed * length(flowDir) * flowSpeed;
	float2 rotateCosSin = normalize(flowDir * float2(-1.0f, 1.0f));
	if (speedVariance != 0.0f)
	{
		speed *= sin(texelPos.x * 2.0f) * speedVariance + 1.0f;
		speed *= sin(texelPos.y * 2.0f) * speedVariance + 1.0f;
	}
	float2 scroll = speed * float2(time, 0.0f);
	float2 uv = float2(texCoords.x * rotateCosSin.x - texCoords.y * rotateCosSin.y,
		texCoords.x * rotateCosSin.y + texCoords.y * rotateCosSin.x) + scroll;
	uv = frac(uv);
	if (twist)
	{
		if ((texelPos.x & 1) != 0) { uv += 0.5f; }
		if ((texelPos.y & 1) != 0) { uv += 0.25f; }
	}
	if (scaleByFlowSpeed)
	{
		uv *= 1.0f + RiverSlowWaterFactor(flowSample.a);
	}
	return uv;
}

// :190-207 GetDirectionalWaves: four samples with individual UVs, blended by the row's weights.
float4 RiverDirectionalWaves(Texture2D waveTex, float2 texCoords, RiverFlowSamples samples, float maxSpeed, float speedVariance, bool twist, float lodBias, bool scaleByFlowSpeed, float time)
{
	float2 dx = ddx(texCoords) * lodBias;
	float2 dy = ddy(texCoords) * lodBias;
	float4 s00 = waveTex.SampleGrad(waterWrap, RiverWaveTexCoord(texCoords, samples.sample00, samples.texel00, maxSpeed, speedVariance, twist, scaleByFlowSpeed, time), dx, dy);
	float4 s01 = waveTex.SampleGrad(waterWrap, RiverWaveTexCoord(texCoords, samples.sample01, samples.texel01, maxSpeed, speedVariance, twist, scaleByFlowSpeed, time), dx, dy);
	float4 s10 = waveTex.SampleGrad(waterWrap, RiverWaveTexCoord(texCoords, samples.sample10, samples.texel10, maxSpeed, speedVariance, twist, scaleByFlowSpeed, time), dx, dy);
	float4 s11 = waveTex.SampleGrad(waterWrap, RiverWaveTexCoord(texCoords, samples.sample11, samples.texel11, maxSpeed, speedVariance, twist, scaleByFlowSpeed, time), dx, dy);
	return samples.w.x * s00 + samples.w.y * s01 + samples.w.z * s10 + samples.w.w * s11;
}

WaterTargets RiverPS(RiverOutput input)
{
	float depth = waterDepthTex.Load(int3(int2(input.position.xy), 0));
	float2 ndc = float2(
		input.position.x / max(waterParams.z, 1.0f) * 2.0f - 1.0f,
		1.0f - input.position.y / max(waterParams.w, 1.0f) * 2.0f);
	float4 bed = mul(float4(ndc, depth, 1.0f), waterInvViewProj);
	bed.xyz /= max(bed.w, 1e-6f);
	// water_inland_water.fx:659 GetFFTWavesTexCoords(positionWS * 2): smaller waves on inland water.
	float2 riverUv = WaveCoords(input.world.xz * 2.0f);
	// :663-667 the flow field: 2x2 texels, weighted, then the directional-wave offset.
	RiverFlowSamples flowSamples = RiverFlow(input.world);
	float4 flow = RiverFlowDirection(flowSamples);
	float slowWater = RiverSlowWaterFactor(flow.a);
	float4 gradientSmall = RiverDirectionalWaves(smallWaveGradient, riverUv, flowSamples, 0.15f, 0.0f, false, 1.0f, true, waterSun.w);
	// :670-676: reduce the normal where the flow is slow and where the view is grazing, and raise the
	// Y component (cTexelLengthX2 * 0.3) because inland water is calmer than the sea.
	gradientSmall.xy *= 0.01f + 0.99f * pow(saturate(flow.a * 4.0f), 4.0f);
	float3 pixelToCam = normalize(cameraPosition - input.world);
	gradientSmall.xy *= sqrt(abs(pixelToCam.y));
	float3 normal = normalize(float3(gradientSmall.x, waterWave2.x * 0.3f, gradientSmall.y));
	// :705-715: never leave the normal back-facing (rotate it towards the camera).
	{
		const float backFaceThreshold = 0.5f;
		float nDotVb = dot(normal, pixelToCam);
		if (nDotVb < backFaceThreshold)
		{
			float3 camRotatedNormal = reflect(-normal, float3(0.0f, 1.0f, 0.0f));
			normal = normalize(lerp(normal, camRotatedNormal, 1.0f - saturate(nDotVb / backFaceThreshold)));
		}
	}
	// water_inland_water.fx draws the ribbon through the transparent pass with the shared depth
	// buffer bound, so the rejection is the hardware depth test: a river fragment behind the terrain
	// is not drawn. This pass samples the scene depth at t7 instead of binding a DSV, so the same test
	// runs here - the fragment is hidden when the opaque surface on this pixel's ray is NEARER than
	// the river fragment. Comparing heights (bed.y > input.world.y, which stood here) is not that
	// test: it rejects a ceiling but keeps a ribbon that lies BEHIND a slope whose visible point is
	// LOWER than the ribbon, and a ribbon chord between two knots is drawn straight (Water/RiverMesh.cs
	// does not subdivide), so a river dropping down a mountain is a horizontal sheet cutting through
	// the rock. That is how rock got painted water-coloured.
	if (depth < 1.0f && length(bed.xyz - cameraPosition) < length(input.world - cameraPosition) - 1e-3f)
	{
		discard;
	}

	// :689-704 foam: the control-point foam from the flow speed gated by the painted mask, then the
	// three foam channels by intensity, plus the border boost.
	float4 info = WaterInfo(input.world.xz);
	float foamIntensity = 0.0f;
	float4 foamSample;
	{
		float2 disturb = noise01Tex.Sample(waterWrap, input.world.xz * 0.125f + waterSun.w * 0.05f).rg * 0.02f;
		foamSample = RiverDirectionalWaves(waterFoamTex, riverUv * 3.0f + disturb, flowSamples, 0.6f, 0.0f, true, 0.7f, false, waterSun.w);
		float controlPointFoam = saturate(pow(flow.a, 2.0f) * 4.0f);
		float paintedFoam = info.a;
		foamIntensity = saturate(controlPointFoam * (0.25f + 4.0f * paintedFoam)) + saturate(paintedFoam - 0.5f);
	}
	// :855-880: the border boost and the channel pick.
	float waterDepthWS = length(input.world - cameraPosition);
	// :872 const maxBorderDepthWS = 1.0; :874 the 3D distance from the surface to the scene point behind it.
	// The viewer's `bed` is the un-offset depth sample, not the refracted one (:848-865).
	float borderMask = saturate(1.0f - length(input.world - bed.xyz) / 1.0f);
	borderMask = pow(borderMask, 3.0f);
	foamIntensity += saturate(foamIntensity * 8.0f) * borderMask;
	foamIntensity = saturate(foamIntensity);
	float foamTex = pow(foamSample.b * 2.0f, 2.0f) * TriangleWave(LinearStep(0.0f, 0.8f, foamIntensity))
		+ pow(foamSample.r * 2.0f, 4.0f) * TriangleWave(LinearStep(0.4f, 0.9f, foamIntensity))
		+ pow(foamSample.g * 2.0f, 2.0f) * LinearStep(0.7f, 1.0f, foamIntensity);
	float foam = saturate(foamTex);

	// :883-975 refraction/absorption with the object's turbidity, on the shared cColorBufferCopy.
	float viewDepthRange = waterParams.x * (1.0f - 0.8f * info.r);
	float lightDepthRange = waterMedia.x * (1.0f - 0.8f * info.r);
	float refractionHeight = bed.y - input.world.y;
	float viewDepth = pow(saturate((length(bed.xyz - cameraPosition) - waterDepthWS) / max(viewDepthRange, 1e-4f)), 3.0f);
	float lightDepth = saturate((refractionHeight / min(waterMedia.z, -1e-4f)) / max(lightDepthRange, 1e-4f));
	float3 baseWaterColor = input.colour;
	float3 absorption = pow(abs(1.0f - lightDepth), max(0.2f, 1.0f - baseWaterColor) * waterMedia.y);
	float waterColorShadow = lerp(0.1f, 1.0f, ShadowFactor(input.world));
	float waterColorNightFactor = max(dayNight.x, 0.025f);
	float3 waterColor = baseWaterColor * waterColorNightFactor * waterColorShadow;
	// :721-726 detailNormalFac = 0.2 + AbsPow(1 - saturate(distToPixelWS / 128), 2) * 0.8;
	// :766 roughness = 1.2 - detailNormalFac * 0.2; :920 waterColor.g *= 1.5 - 0.5 * roughness.
	float detailNormalFac = 0.2f + pow(1.0f - saturate(waterDepthWS / 128.0f), 2.0f) * 0.8f;
	float riverRoughness = 1.2f - detailNormalFac * 0.2f;
	waterColor.g *= 1.5f - 0.5f * riverRoughness;
	float absorptionDarkening = saturate(1.5f - 0.5f * pixelToCam.y - 0.5f * viewDepth);
	absorptionDarkening = lerp(absorptionDarkening, 1.0f, slowWater);

	// The refracted colour, shifted by the normal exactly as :846-852 does.
	float2 positionTS = float2(input.position.x / max(waterParams.z, 1.0f), input.position.y / max(waterParams.w, 1.0f));
	float refractionOffsetFactor = 1.0f / max(waterDepthWS, 1e-3f) / 4.0f;
	float2 refractionUV = positionTS + normal.xz * refractionOffsetFactor * 0.6f * saturate(input.world.y - bed.y);
	float refractionDepth = waterDepthTex.Load(int3(int2(refractionUV * float2(waterParams.zw)), 0));
	if (refractionDepth < depth)
	{
		refractionUV = positionTS;
	}
	float3 refractionColor = max(float3(0.0f, 0.0f, 0.0f), sceneColourTex.SampleLevel(waterClamp, refractionUV, 0).rgb);
	// :978-980: the turbidity lerp. Turbidity 0 (an object that does not ship it) leaves the water colour.
	float3 refracted = lerp((refractionColor + float3(0.0f, 0.0f, 0.0f)) * absorption, waterColor, saturate(pow(viewDepth, 0.08f) * input.turbidity));
	refracted *= absorptionDarkening;
	waterColor = refracted;

	// The sky reflection and the fake clouds (:757-825), plus the foam and the sun speculars.
	float3 reflectedViewWS = reflect(-pixelToCam, normal);
	float nDotV = saturate(dot(pixelToCam, normal));
	float fresnel = lerp(0.2f, 1.0f, pow(abs(1.0f - nDotV), 3.5f));
	float reflectionViewDotLight;
	float3 reflection = ComputeSkyColorHelper(normalize(reflect(-pixelToCam, float3(0.0f, 1.0f, 0.0f))), float3(1.0f, 1.0f, 1.0f), reflectionViewDotLight, waterScatter[0].xyz, waterScatter[1].xyz, 1.0f, 0.0f);
	{
		// :788-820 the river's own fake-cloud constants (base 0.005, parallax 0.3, distortion 0.5, 0.5 weight).
		float2 baseUV = input.world.xz * 0.005f;
		float2 parallaxUV = -(pixelToCam.xz / max(pixelToCam.y, 1e-4f));
		float2 cloudUV = baseUV + parallaxUV * 0.3f + reflectedViewWS.xz * 0.5f * 0.3f;
		float4 cloudSample = noise01Tex.Sample(waterWrap, cloudUV);
		float finalCloudMask = saturate(lerp(0.5f, cloudSample.g, 3.0f)) * dot(pixelToCam, float3(0.0f, 1.0f, 0.0f));
		float4 cloudColor = float4(0.5f, 0.5f, 0.5f, 1.0f);
		cloudColor.rgb *= AbsPow(1.0f - dayNight.y * 0.8f, 2.5f);
		float cloudViewDotLight = dot(reflectedViewWS, -lightDirectionUncapped);
		float cloudFront = AbsPow(((-cloudViewDotLight + 1.0f) * 0.5f), 0.3f) * cloudColor.a * 0.5f * AbsPow(dayNight.x, 4.0f);
		float cloudBack = AbsPow(saturate(cloudViewDotLight), 16.0f) * AbsPow(saturate(0.86f - cloudColor.a), 1.6f) * 10.0f;
		float cloudIllumination = saturate(cloudFront + cloudBack);
		if (length(waterSun.rgb) > 1e-5f)
		{
			cloudColor.rgb = lerp(cloudColor.rgb, cloudColor.rgb * (normalize(waterSun.rgb) * 10.0f), cloudIllumination);
		}
		reflection = lerp(reflection, cloudColor.rgb, saturate(finalCloudMask * 0.5f));
	}
	float shadowFinal = ShadowFactor(input.world);
	float reflectiveness = fresnel * (0.5f + shadowFinal * 0.5f);
	waterColor = lerp(waterColor, reflection, reflectiveness);
	waterColor = lerp(waterColor, waterColorShadow * 0.6f, foam);

	WaterTargets output;
	// water_inland_water.fx:1035-1043 "Shore Transparency" and the pass's own alpha:
	//   :1036 float opacity = saturate(length(input.PositionWS - scenePositionWS.xyz) * 6 * cInlandWaterTurbidity);
	//   :1038 waterColor.rgb = lerp(refractionColorSample.rgb, waterColor.rgb, opacity);
	//   :1040 output.Color.rgb = waterColor;
	//   :1043 output.Color.a = input.Alpha;
	// The shipped opacity is a COLOUR lerp toward the raw scene sample, NOT the blend weight: the river
	// pass is sbInlandWater (:1319-1336) - STANDARD_ALPHA_BLEND_STATES with ZEnable and ZWriteEnable TRUE -
	// and its alpha is only the start/end fade, so an interior fragment writes the water colour opaquely.
	// The lake path does the same with a fixed alpha (:583-589, output.Color.a = 1). The distance is the
	// 3-D distance to the scene point; the vertical delta * 8 form at :583 is psLake's, and it was what
	// this block used to carry as the blend weight - which scaled every river colour by ~0.1 and added
	// the rock back at ~0.9, i.e. a dry channel.
	float shoreOpacity = saturate(distance(input.world, bed.xyz) * 6.0f * input.turbidity);
	waterColor = lerp(refractionColor, waterColor, shoreOpacity);
	float alpha = saturate(input.fade);
	output.colour = SceneColour(waterColor * alpha);
	output.sceneWeight = float4(1.0f - alpha, 1.0f - alpha, 1.0f - alpha, 1.0f);
	return output;
}

