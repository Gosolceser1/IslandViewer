// Physical (surf) waves: a line-for-line port of data/shaders/fx/water_physical_waves.fx
// (csPhysicalWaves), the simulation that makes wave crests steepen and break where the water is
// shallow and close to the coast. Every expression below cites the shipped line it reproduces.
//
// The map is the shipped 2048x2048 R16G16B16A16_FLOAT state (captures anno1800_frame100367 /
// frame125265: RT 525/526/527), stepped once per frame with Dispatch(256,256,1) at 8x8 threads.
// The two state maps ping-pong; the normals map is written every step. cSettings1.xy is the
// per-frame texel offset that keeps the state world-anchored while the 256 m window follows the
// eye (water_physical_waves.fx:45-52).
//
// Inputs the installation does not store are labelled where they are used:
//   cPropBlurredVisibilityTex  NOT FOUND (no writer exists in any capture) -> waves spawn under
//                              buildings; the viewer prints this on the CPU side.

cbuffer PhysicalWaves : register(b0)
{
	float4 cSettings0;             // [origin x, origin z, width in WS, height in WS]
	float4 cSettings1;             // [offset u in texels, offset v, reciprocal width, reciprocal height]
	row_major float4x4 cMtxViewProj;
	row_major float4x4 cMtxProjInv;
	float4 cCamera;                // xyz cCamPosition, w cTimer (scene seconds)
	float4 cForward;               // xyz camera forward, w 1 when cWaterInfoMap is bound
	float4 cFootprint;             // cWaterInfoMap's world extent: minX, minZ, maxX, maxZ
	float4 cTerrain;               // xy (2/width, 2/height) of the coarse height map, z 1 when bound, w unused
	float4 cState;                 // x 1 reads state 1, y 1 on the first step (the map starts at rest), z cDisplacementScale, w cUVScale
	float4 cViewport;              // xy the scene depth's size in pixels (MSAA load path)
};

Texture2D<float4> cWaterInfoMap : register(t40);
Texture3D<float4> cSmallWaveDisplacementMapXZ : register(t41);
Texture3D<float4> cSmallWaveDisplacementMapY : register(t42);
Texture2D<float4> cWaterFlowMap : register(t44);
Texture2D<float4> cLargeWaveDisplacementMap : register(t48);
Texture2D<float4> cLargeWaveGradientMap : register(t49);
Texture2D<float4> cSmallWaveGradientMap : register(t50);
Texture2D<float4> cNoiseTex2 : register(t52);            // data/graphics/effects/noise/noise01_0.dds
Texture2D<float> cTerrainHeightTex : register(t53);      // the viewer's CoarseHeightMap, world units
Texture2D<float4> cPhysicalWavesMap0 : register(t54);
Texture2D<float4> cPhysicalWavesMap1 : register(t55);

#ifdef MSAA_ENABLED
Texture2DMS<float> cDepthBuffer : register(t7);
#else
Texture2D<float> cDepthBuffer : register(t7);
#endif

RWTexture2D<float4> cPhysWavesRT0 : register(u0);        // height .x, previous height .y, FFT foam .z, physical foam .w
RWTexture2D<float4> cPhysWavesRT1 : register(u1);        // Sobel normal .xy, choppy offset .zw

SamplerState cLinearWrapSampler : register(s0);
SamplerState cLinearClampSampler : register(s1);
SamplerState cPointClampSampler : register(s2);

float AbsPow(float f, float e) { return pow(abs(f), e); }

// The ping-pong state: cState.x selects which of the two maps held last frame's state, and
// cState.y is set on the first step so the simulation starts from rest instead of uninitialised
// memory (the engine's map is created at rest).
float4 PreviousState(int2 coord)
{
	if (cState.y > 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	return cState.x > 0.5f ? cPhysicalWavesMap1.Load(int3(coord, 0)) : cPhysicalWavesMap0.Load(int3(coord, 0));
}

// functions_water.fxh:45-52 GetWaterInfos. The engine samples the SESSION-wide grid at
// `positionWS.xz * cWaterInfoCoord`; the uncovered cells of that grid carry its fill 0x0000ffff =
// (1,1,0,0) (0x141d18dd4). This viewer's map is the island's own grid, so the same cell is the
// footprint-relative UV that Shaders/Water.hlsl WaterInfo uses, and a point outside it must get the
// same fill the surface gets - clamping to the island's border texel instead made the whole open sea
// read the border's coast-distance/coast-wave values, which the surf step's coast and beach spawn
// terms turn into a standing band far from any coast (the visible "wrong waves" pattern).
float4 GetWaterInfos(float3 positionWS)
{
	if (cForward.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	if (any(positionWS.xz < cFootprint.xy) || any(positionWS.xz >= cFootprint.zw))
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	float2 uv = (positionWS.xz - cFootprint.xy) / max(cFootprint.zw - cFootprint.xy, 1e-3f);
	float4 cell = cWaterInfoMap.SampleLevel(cLinearClampSampler, uv, 0);
	// Inside the footprint too, a cell the island's own grid did not populate arrives as (0,0,0,0):
	// the engine's copy step skips those cells through the per-cell layer mask (0x141d9610 called at
	// 0x141d19126), so the session grid keeps its fill there. Shaders/Water.hlsl WaterInfo applies the
	// same rule; without it the surf step read g = 0 / b = 0 over the unpopulated part of the island
	// grid, i.e. coastDist = 0 with the (1 - coastDist) gate fully open, and the coast-wave band spawned
	// over the whole footprint every step - the measured saturation.
	if (all(cell == 0.0f))
	{
		return float4(1.0f, 1.0f, 0.0f, 0.0f);
	}
	return cell;
}

// functions_water.fxh:56-63 GetWaterFlow, same session-grid rule: the engine's flow map holds its
// filler 0x00ff7f7f = (127,127,255,0) outside the copied island cells (0x141d18ed3), so a point
// outside this island's grid gets that fill instead of the clamped border texel.
float4 GetWaterFlow(float3 positionWS)
{
	if (cForward.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	if (any(positionWS.xz < cFootprint.xy) || any(positionWS.xz >= cFootprint.zw))
	{
		return float4(127.0f / 255.0f, 127.0f / 255.0f, 1.0f, 0.0f);
	}
	float2 uv = (positionWS.xz - cFootprint.xy) / max(cFootprint.zw - cFootprint.xy, 1.0f);
	float4 flow = cWaterFlowMap.SampleLevel(cLinearClampSampler, uv, 0);
	// Same mask rule as GetWaterInfos: an unpopulated cell is the engine's filler (127,127,255,0)/255
	// (0x141d18ed3), not a zero coast distance. Shaders/Water.hlsl FlowData applies the same rule.
	if (all(flow == 0.0f))
	{
		return float4(127.0f / 255.0f, 127.0f / 255.0f, 1.0f, 0.0f);
	}
	return flow;
}

// functions_water.fxh:67-82 GetFFTWaveDisplacement, sampled at mip 0: the viewer's gradient and
// displacement maps have a single level, so the shipped surf shader's mip-1 read resolves to 0.
float3 GetFFTWaveDisplacement(float2 uvCoords, float waterDepth)
{
	float3 wavesSmall;
	float3 wavesLarge;
	wavesSmall.xz = cSmallWaveDisplacementMapXZ.SampleLevel(cLinearWrapSampler, float3(uvCoords, cCamera.w), 0).xy * 0.8;
	wavesSmall.y = cSmallWaveDisplacementMapY.SampleLevel(cLinearWrapSampler, float3(uvCoords, cCamera.w), 0).x * 0.8;
	wavesLarge = cLargeWaveDisplacementMap.SampleLevel(cLinearWrapSampler, uvCoords, 0).xyz;
	float3 displacement = wavesSmall * (1.0 - waterDepth * 0.7) + wavesLarge * waterDepth;
	return displacement * cState.z;   // cDisplacementScale
}

// functions_terrain.fxh:210-221 SampleTerrainHeightMapEx + UnpackTerrainHeightSample, with the
// viewer's height texture already storing world units (Dx12Viewer.Props EnsurePropHeightTexture).
float SampleTerrainHeightMap(float3 positionWS)
{
	if (cTerrain.z < 0.5f)
	{
		return 0.0f;
	}
	float2 texCoord = (positionWS.xz + 0.25f) * cTerrain.xy;
	return cTerrainHeightTex.SampleLevel(cLinearClampSampler, texCoord, 0).r;
}

[numthreads(8, 8, 1)]
void PhysicalWavesCS(uint3 dtID : SV_DispatchThreadID)
{
	// water_physical_waves.fx:50-55
	float2 texCoord = saturate((dtID.xy + 0.5) * cSettings1.zw);
	int2 pixelCoord = int2(dtID.xy) + int2(round(cSettings1.xy));

	float2 posWSXZ = texCoord * cSettings0.zw + cSettings0.xy;
	float3 positionWS = float3(posWSXZ.x, 0.0f, posWSXZ.y);

	// :57-64
	float4 waterInfos = GetWaterInfos(positionWS);
	float waterDepth = waterInfos.r;
	float2 uvCoordsWave = positionWS.xz * cState.w;   // GetFFTWavesTexCoords: positionWS.xz * cUVScale
	float3 displacement = GetFFTWaveDisplacement(uvCoordsWave, waterDepth);
	positionWS += displacement.xyz;

	// :70-74 the displaced position in projection space, then the texture-space coordinate.
	float4 clip = mul(float4(positionWS, 1.0f), cMtxViewProj);
	float2 ndc = clip.xy / max(abs(clip.w), 1e-6f) * sign(clip.w);
	float2 positionTS = float2(ndc.x * 0.5f + 0.5f, 0.5f - ndc.y * 0.5f);
	float2 positionPS = float2(ndc.x, ndc.y);

	// :79-81
	float4 flowData = GetWaterFlow(positionWS);
	float terrainHeight = SampleTerrainHeightMap(positionWS);
	float coastHeightFac = pow(1.0f - saturate(-terrainHeight / 2.0f), 6.0f) * waterInfos.b;

	// :85-92: this texel and its four neighbours from the previous step (the ping-pong state).
	float4 wave = PreviousState(pixelCoord);
	float waveS = PreviousState(pixelCoord + int2(0, -1)).x;
	float waveW = PreviousState(pixelCoord + int2(-1, 0)).x;
	float waveE = PreviousState(pixelCoord + int2(1, 0)).x;
	float waveN = PreviousState(pixelCoord + int2(0, 1)).x;

	float c2 = 64.0;   // :94
	float waveHeightCur = wave.x;
	float waveHeightOld = wave.y;

	// :98-103 the wave equation, verlet integrated with damping
	float acceleration = c2 * (waveS + waveW + waveE + waveN - 4.0 * waveHeightCur);
	float dt = 1.0 / (16.0 + coastHeightFac * 64.0);
	wave.y = waveHeightCur;
	wave.x = 1.99f * waveHeightCur - 0.99f * waveHeightOld + 0.5f * acceleration * dt * dt;

	// :106-107 diminishing foam
	wave.z *= 0.93f;
	wave.w *= 0.91f;

	// :112-120 the Sobel normal and the choppy offset
	const float normalModifier = 1.0f;
	float4 normalChoppy;
	normalChoppy.x = normalModifier * (waveS + waveW - waveE - waveN);
	normalChoppy.y = normalModifier * (waveS - waveW + waveE - waveN);
	float2 choppyOffset = (float2(waveE, waveN) - waveHeightCur) * 0.25f;
	normalChoppy.zw = choppyOffset.xy;

	// :124-133 the opaque surface at the displaced position
#ifdef MSAA_ENABLED
	float depthPS = cDepthBuffer.Load(int2(saturate(positionTS.xy) * cViewport.xy), 0);
#else
	float depthPS = cDepthBuffer.SampleLevel(cPointClampSampler, positionTS.xy, 0);
#endif

	// :139-144: the view-space z of the scene pixel, exactly as cMtxProjInv gives it.
	float2 sceneDepthVS = mul(float4(positionPS, depthPS, 1.0f), cMtxProjInv).zw;
	sceneDepthVS.x /= sceneDepthVS.y;
	// The water surface's own view-space z (view is left-handed: z = dot(p - eye, forward)).
	float waterDepthVS = dot(positionWS - cCamera.xyz, cForward.xyz);

	// :148-153 the two border fades
	float2 borderPosPS = abs(positionPS);
	float2 borderPosTS = abs(texCoord * 2.0f - 1.0f);
	float borderSizeTS = 8.0f;
	float borderSizePS = 48.0f * cSettings1.z;
	float borderPS = saturate((1.0f - max(borderPosPS.x, borderPosPS.y)) / max(borderSizePS, 1e-6f));
	float borderTS = saturate(((1.0f - max(borderPosTS.x, borderPosTS.y)) * 0.5f * cSettings0.z) / borderSizeTS);

	// :155-163 the animated noise that breaks up the foam
	float2 noiseCoord = positionWS.xz * 0.0055f;
	float waveFoamNoise = cNoiseTex2.SampleLevel(cLinearWrapSampler, noiseCoord - cCamera.w * 0.057f, 0).g * 0.6f;
	waveFoamNoise += cNoiseTex2.SampleLevel(cLinearWrapSampler, noiseCoord + float2(0.5f, 0.5f) + cCamera.w * 0.043f, 0).g * 0.4f;
	waveFoamNoise *= waveFoamNoise * waveFoamNoise;
	waveFoamNoise *= saturate(AbsPow(cNoiseTex2.SampleLevel(cLinearWrapSampler, noiseCoord * 4.0f - cCamera.w * 0.05f, 0).g, 2.0f) * 3.0f);
	waveFoamNoise = saturate(waveFoamNoise * 1.5f);

	// :166-171 wave crests, sampled at mip 1
	float foamCrestsLarge = cLargeWaveGradientMap.SampleLevel(cLinearWrapSampler, uvCoordsWave, 1).a;
	float foamCrestsSmall = cSmallWaveGradientMap.SampleLevel(cLinearWrapSampler, uvCoordsWave, 1).a;
	float foamCrestsFFT = saturate(0.5f * foamCrestsSmall * (1.0f - waterDepth * 0.5f) + foamCrestsLarge * waterDepth);
	float foamCrestsPys = saturate(1.0f * foamCrestsSmall * (1.0f - waterDepth * 0.5f) + foamCrestsLarge * waterDepth);

	// :173-178 the FFT and the physical foam
	wave.z += AbsPow(foamCrestsLarge, 2.0f) * 2.5f * waveFoamNoise * waterDepth * waterDepth * waterDepth;
	wave.w += AbsPow(saturate(wave.x * 0.75f - 0.15f), 3.0f) * 0.45f;
	wave.w += pow((abs(choppyOffset.x) + abs(choppyOffset.y)) * 7.0f, 3.0f) * 10.0f;

	// :180-205: waves created where an object meets the water. delta is the view-space gap between
	// the water surface and the opaque pixel behind it.
	float delta = abs(sceneDepthVS.x - waterDepthVS);
	// ISLAND_WATER_SURF_NO_SPAWN=1 (cTerrain.w, a shipped-unused slot): the diagnostic that runs the
	// integrator without its source terms, so a saturated readback can be attributed to the drive.
	// cTerrain.w: 0 all source terms, 1 without the object-contact spawn, 2 without the coast/beach
	// spawn, 3 none (ISLAND_WATER_SURF_NO_SPAWN). The split exists because the offline simulation of
	// the shipped equations shows the coast/beach bands alone cannot reach the clamp in tens of steps,
	// while the contact term adds a constant 0.025*borderPS*foam*coastalMask on EVERY step wherever
	// delta < 1 - so the delta region is the prime suspect for the measured saturation.
	bool coastEnabled = cTerrain.w < 1.5f;                    // w = 0, 1
	bool contactEnabled = cTerrain.w < 0.5f || (cTerrain.w > 1.5f && cTerrain.w < 2.5f);  // w = 0, 2
	if (contactEnabled && delta < 1.0f)
	{
		float coastalMask = AbsPow(flowData.b, 2.0f);   // 1 = deep sea, 0 = coastal area
		wave.x += 0.025f * borderPS * AbsPow(foamCrestsPys, 1.5f) * coastalMask;
		float waveCoastImpactFoam = borderPS * AbsPow(foamCrestsFFT, 1.5f) * (1.0f - waterInfos.b);
		wave.w += waveCoastImpactFoam;
		wave.z += waveCoastImpactFoam;
	}

	// :208-216 the slim foam border on everything that has water contact
	if (contactEnabled && delta < 0.25f)
	{
		float nonCoastContactFoam = borderPS * (1.0f - waterInfos.b) * (0.33f + flowData.b * 0.67f) * 0.5f * (0.25f - delta);
		wave.w += nonCoastContactFoam;
		wave.z += nonCoastContactFoam;
	}

	// :218-223 foster the physical waves when they run into big ones
	float foster = 1.0f + 0.02f * saturate(foamCrestsFFT * foamCrestsFFT);
	if (wave.x > 0.05f)
	{
		wave.x *= foster;
	}

	// :225-235 the coast and beach wave noises
	float2 coastWaveNoiseCoords = positionWS.xz * 0.018f;
	float coastWaveNoise1 = cNoiseTex2.SampleLevel(cLinearWrapSampler, coastWaveNoiseCoords - (int(cCamera.w * 0.3f) / 0.3f) * 0.4f, 0).g;
	coastWaveNoise1 = saturate(coastWaveNoise1 * coastWaveNoise1 * coastWaveNoise1 * 4.0f);
	float coastWaveNoise2 = cNoiseTex2.SampleLevel(cLinearWrapSampler, coastWaveNoiseCoords * 1.2f + float2(0.35f, 0.35f) - (int(cCamera.w * 0.2f) / 0.2f) * 0.3f, 0).g;
	coastWaveNoise2 = saturate(coastWaveNoise2 * coastWaveNoise2 * coastWaveNoise2 * 4.0f);
	float coastWaveNoise3 = cNoiseTex2.SampleLevel(cLinearWrapSampler, coastWaveNoiseCoords * 1.1f + float2(0.65f, 0.65f) - (int(cCamera.w * 0.25f) / 0.25f) * 0.35f, 0).g;
	coastWaveNoise3 = saturate(coastWaveNoise3 * coastWaveNoise3 * coastWaveNoise3 * 4.0f);
	float beachWaveNoise = cNoiseTex2.SampleLevel(cLinearWrapSampler, positionWS.xz * 0.006f + cCamera.w * 0.006f, 0).g;

	// :237-243: cPropBlurredVisibilityTex is NOT FOUND, so nothing suppresses the spawn.
	float spawnWaves = 1.0f;

	float coastDist = saturate(waterInfos.g * flowData.b);
	float beachDist = saturate(AbsPow(1.0f - saturate((-terrainHeight / 6.0f) + 0.1f), 2.0f)) * waterInfos.g * waterInfos.b * saturate(1.0f - AbsPow(flowData.b, 100.0f));

	float coastWaveProgress1 = 1.0f - frac(cCamera.w * 0.07f) * 0.95f;
	float coastWaveProgress2 = 1.0f - frac(cCamera.w * 0.07f + 0.3f) * 0.95f;
	float coastWaveProgress3 = 1.0f - frac(cCamera.w * 0.07f + 0.6f) * 0.95f;
	float beachWaveProgress2 = frac(cCamera.w * 0.07f + 0.5f + beachWaveNoise) * 0.81f;
	float beachWaveProgress1 = frac(cCamera.w * 0.07f + beachWaveNoise) * 0.81f;

	float coastWave1 = saturate(AbsPow(1.0f - abs(coastWaveProgress1 - coastDist), 150.0f) * (1.0f - coastDist) * 0.6f) * coastWaveNoise1;
	float coastWave2 = saturate(AbsPow(1.0f - abs(coastWaveProgress2 - coastDist), 150.0f) * (1.0f - coastDist) * 0.65f) * coastWaveNoise2;
	float coastWave3 = saturate(AbsPow(1.0f - abs(coastWaveProgress3 - coastDist), 150.0f) * (1.0f - coastDist) * 0.7f) * coastWaveNoise3;
	float beachWave1 = saturate(AbsPow(1.0f - abs(beachWaveProgress1 - beachDist), 150.0f) * beachDist * 1.2f);
	float beachWave2 = saturate(AbsPow(1.0f - abs(beachWaveProgress2 - beachDist), 150.0f) * beachDist * 1.5f);

	// :245-246
	// :245-246. The coast/beach source terms are the second half of the spawn diagnostic.
	if (coastEnabled)
	{
		float shoreCoastWaveFac = 1.0f;
		wave.x += spawnWaves * (coastWave1 + coastWave2 + coastWave3 + beachWave1 + beachWave2) * 0.01f * shoreCoastWaveFac * (1.0f + (displacement.y * 3.0f));
	}

	// :248-252 clamp for stability, then no waves at the border of the simulation map
	wave.x = clamp(wave.x, -1.0f, 1.0f);
	wave.w = clamp(wave.w, 0.0f, 1.0f);
	wave *= borderTS;

	cPhysWavesRT0[dtID.xy] = wave;
	cPhysWavesRT1[dtID.xy] = normalChoppy;
}




