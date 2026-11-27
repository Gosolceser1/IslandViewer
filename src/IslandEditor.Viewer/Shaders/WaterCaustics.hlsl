// =============================================================================================
// WaterCaustics.hlsl - the shipped Anno 1800 ocean caustics term, ported expression for
// expression. Self-contained: include it and call CausticIntensity + ApplyCaustics once each.
//
// Sources of truth
//   reference/shaders/1800/data/shaders/include/functions_water.fxh:104-167
//     float CalculateWaterCausticIntensity(float3 waterPosWS, float3 terrainPosWS, float lerpy,
//                                          float2 texCoord, float3 physicalNormals, float scale)
//   reference/shaders/1800/data/shaders/fx/water_ocean.fx:509   the only shipped call site
//   reference/shaders/1800/data/shaders/fx/water_ocean.fx:513   the composition of the caustics vector
//   docs/anno1800/water/ANNO1800-WATER.md section K.X section 2   the constants measured on capture frame 100367
//   docs/anno1800/engine/WATER-CROSS-REFERENCE.md G1/G2  the port plan and the shipped data field
//
// ---------------------------------------------------------------------------------------------
// HOW TO CALL IT (one call site; the shipped call site, water_ocean.fx:509 + :513)
//
//   float3 refraction = max(0.0, <copy of the opaque scene colour at refractionCoord>.rgb); // :488-489
//   float3 physicsNormal = <cPhysicalWavesNormalMap>;   // :509 pass 1; float3(0,0,0) if unbound
//   float  causticIntensity = CausticIntensity(surfaceWS, bed.xyz, waterDepthAvg, uv,
//                                              CausticPhysicalNormals(physicsNormal, physWaveHeight), 1.0f);
//   float3 caustics = ApplyCaustics(refraction, causticIntensity, waterSun.rgb, shadowFinal, causticsFromData);
//
// The shipped function's own argument order is kept; CausticPhysicalNormals is the shipped
// pre-composition of the fifth argument (water_ocean.fx:509) and is optional - any float3 works.
//
// ---------------------------------------------------------------------------------------------
// INPUTS (arguments)
//   waterPosWS      : input.PosWS.xyz                     water_ocean.fx:509 (declared, NOT read by
//                                                          the shipped body - kept for the signature)
//   terrainPosWS    : refractionPositionWS.xyz           the world position of the surface behind the
//                                                          water, reconstructed from the depth buffer
//                                                          (:491-493). In the viewer: bed.xyz, the
//                                                          inverse-view-projection of the scene depth.
//   lerpy           : waterDepth                         :509 (declared, NOT read by the body)
//   texCoord        : input.TexCoord.xy                   :509 (declared, NOT read by the body)
//   physicalNormals : physicalNormalWS * saturate(...)    :509, see CausticPhysicalNormals below
//   scale           : 1.0                                :509 - the only shipped value ever passed
//
// INPUTS (file-scope, reached through the macros of the host contract below)
//   cSmallWaveGradientMap  Texture2D, xy = wave gradient, sampled at explicit mip 1  (:145)
//   cLinearWrapSampler     the wrap sampler the map's own coordinates assume            (:145)
//   cCamPosition.xyz       cbCamera, constants.fxh:215                                  (:106)
//   cDisplacementScale     cbOceanFFT, constants_water.fxh:40                           (:143)
//   cTexelLengthX2         cbOceanFFT, constants_water.fxh:31                           (:152)
//
// CONSTANTS - every literal below is the shipped shader's own, and each line names it
//   :110  m = 0.3                              refraction scale for the ray back to the light
//   :112  k = 0.25                             lateral spacing of the 3x3 gradient taps
//   :113  water_depth = (0.5 - y) * 0.5        shipped literal; see docs/anno1800/water/ANNO1800-WATER.md (old CAUSTICS-PORT) "approximated"
//   :127  pixelToLight = normalize(float3(1, 0.07, 0))   fixed direction, not the light direction
//   :143  samplePos = terrainPosWS.xz * scale * cDisplacementScale * 6.0 + float2(i,j) * k * m
//   :145  mip level 1, explicit (SAMPLETEXTURE2D_LOD, defines.fxh:150 = SampleLevel)
//   :149  grad = gradientSmall                 the large-wave gradient term is commented out
//   :152  n = normalize(float3(grad.x, cTexelLengthX2, grad.y) + physicalNormals * 64.0)
//   :154  pixelToLightRefracted = m * (pixelToWaterSurface + float3(i*k, 0, j*k))
//                                 - 0.25 * float3(n.x, 0, n.z)
//   :156  cc += 0.12 * max(0, pow(max(0, dot(normalize(refracted), normalize(pixelToLight))), 600.0))
//   :161  cc *= 50.0 / (50.0 + min(4950, distanceToCam))
//   :164  cc *= saturate(-terrainPosWS.y)
//   :513  caustics = dot(refractionColor.rgb, ToFloat3(1.0)) * cScatteringSunColor
//                    * causticIntensity * (0.3 + 0.7 * shadowFinal) * cCausticsIntensity
//   :509  64.0 in the physicalNormals pre-composition, 1.0 for scale
//
// MEASURED CONSTANTS (not literals in this file - they arrive as arguments)
//   cCausticsIntensity = 0.5 on capture frame 100367 (docs/anno1800/water/ANNO1800-WATER.md section K.X section 2). It is the
//     shipped ambient field <Water><CausticsIntensity> (constants.fxh:171; exe name string 0x1451e8ca8,
//     WATER-CROSS-REFERENCE.md G2), so read it from the island's ambient document, never from here.
//   cDisplacementScale = 0.0039062, cTexelLengthX2 = 16 (both measured on the same frame, section 1).
//   cScatteringSunColor = cbScattering +0x30 (constants_scattering.fxh:24).
//
// HOST CONTRACT - the five names above are #define'd to the viewer's Water.hlsl identifiers, so a
// plain `#include "WaterCaustics.hlsl"` after Water.hlsl's cbuffers compiles unchanged:
//   CAUSTIC_GRADIENT_TEXTURE   -> smallWaveGradient  (t50, Water.hlsl:112)
//   CAUSTIC_WRAP_SAMPLER       -> waterWrap          (s0,  Water.hlsl:132)
//   CAUSTIC_CAMERA_POSITION    -> cameraPosition     (b0,  Water.hlsl:22)
//   CAUSTIC_DISPLACEMENT_SCALE -> waterWave.w        (b1,  Water.hlsl:48)
//   CAUSTIC_TEXEL_LENGTH_X2    -> waterWave2.x       (b1,  Water.hlsl:50)
// A different host defines any of the five macros before the #include. CAUSTICS_SELFTEST replaces
// them with the module's own bindings so this file compiles on its own.
//
// EXPANSION: the module reads cSmallWaveGradientMap nine times (3x3, :137-158), so it is a pixel
// shader term only - never call it from a vertex shader.
// ASCII only (Dx12Viewer.CompileShader rejects U+0080..: D3D12-RULES.md section 4).
// =============================================================================================

#ifndef WATER_CAUSTICS_HLSL
#define WATER_CAUSTICS_HLSL

#ifdef CAUSTICS_SELFTEST
	// Standalone bindings for `dxc -E CausticSelfTestPS -D CAUSTICS_SELFTEST`. The two values are the
	// ones measured on capture frame 100367 (docs/anno1800/water/ANNO1800-WATER.md section K.X section 1); they stand in for
	// cbOceanFFT, which a host supplies through the macros above.
	Texture2D<float4> causticSelfTestGradient : register(t0);
	SamplerState causticSelfTestSampler : register(s0);
	static const float3 causticSelfTestCamera = float3(0.0f, 0.0f, 0.0f);
	static const float causticSelfTestDisplacementScale = 0.0039062f;
	static const float causticSelfTestTexelLengthX2 = 16.0f;
	#define CAUSTIC_GRADIENT_TEXTURE causticSelfTestGradient
	#define CAUSTIC_WRAP_SAMPLER causticSelfTestSampler
	#define CAUSTIC_CAMERA_POSITION causticSelfTestCamera
	#define CAUSTIC_DISPLACEMENT_SCALE causticSelfTestDisplacementScale
	#define CAUSTIC_TEXEL_LENGTH_X2 causticSelfTestTexelLengthX2
#else
	#ifndef CAUSTIC_GRADIENT_TEXTURE
	#define CAUSTIC_GRADIENT_TEXTURE smallWaveGradient
	#endif
	#ifndef CAUSTIC_WRAP_SAMPLER
	#define CAUSTIC_WRAP_SAMPLER waterWrap
	#endif
	#ifndef CAUSTIC_CAMERA_POSITION
	#define CAUSTIC_CAMERA_POSITION cameraPosition
	#endif
	#ifndef CAUSTIC_DISPLACEMENT_SCALE
	#define CAUSTIC_DISPLACEMENT_SCALE waterWave.w
	#endif
	#ifndef CAUSTIC_TEXEL_LENGTH_X2
	#define CAUSTIC_TEXEL_LENGTH_X2 waterWave2.x
	#endif
#endif

// functions_water.fxh:104-167, verbatim. Returns 0 where the shipped function returns 0: no water
// column above the seabed (:164) or too far from the camera (:161).
float CausticIntensity(float3 waterPosWS, float3 terrainPosWS, float lerpy, float2 texCoord, float3 physicalNormals, float scale)
{
	float distanceToCam = length(CAUSTIC_CAMERA_POSITION.xyz - terrainPosWS);

	float2 refraction_disturbance;   // :108 declared and never used by the shipped body
	float3 n;
	float  m  = 0.3;
	float  cc = 0;
	float  k  = 0.25;
	float  water_depth = (0.5 - terrainPosWS.y) * 0.5;   // :113

	// :126-127 "Simply use fixed direction for caustics, this simply looks the best and prevents
	// weird cases" - the wind/light-direction variants above it are commented out in the shipped file.
	float3 pixelToLight = normalize(float3(1, 0.07, 0));

	terrainPosWS.xz -= terrainPosWS.y * pixelToLight.xz;    // :129 shear the seabed along the light

	float3 pixelToWaterSurface = pixelToLight * water_depth;   // :131
	float3 pixelToLightRefracted;

	// :134-158 "Tracing approximately refracted rays back to light": 3x3 = nine gradient taps.
	[unroll]              // :135 STATIC_LOOP_HINT (defines.fxh:97)
	for (float i = -1; i <= 1; ++i)
	{
		[unroll]          // :139 STATIC_LOOP_HINT
		for (float j = -1; j <= 1; ++j)
		{
			float2 samplePos = (terrainPosWS.xz * scale * CAUSTIC_DISPLACEMENT_SCALE * 6.0 + float2(i, j) * k * m);   // :143

			float2 gradientSmall = CAUSTIC_GRADIENT_TEXTURE.SampleLevel(CAUSTIC_WRAP_SAMPLER, samplePos, 1).xy;   // :145

			// :148-149 "Only use small waves to save some performance (no heavy visual impact
			// anyways)" - the large-wave gradient is sampled but commented out in the shipped file.
			float2 grad = gradientSmall;

			// :151-152 let the physical waves generate some caustics too
			n = normalize(float3(grad.x, CAUSTIC_TEXEL_LENGTH_X2, grad.y) + physicalNormals * 64.0);

			pixelToLightRefracted = m * (pixelToWaterSurface + float3(i * k, 0, j * k)) - 0.25 * float3(n.x, 0, n.z);   // :154

			cc += 0.12 * max(0, pow(max(0, dot(normalize(pixelToLightRefracted), normalize(pixelToLight))), 600.0));   // :156
		}
	}

	// :160-161 fades caustics out at distance
	cc *= (50.0 / (50.0 + min(4950, distanceToCam)));

	// :163-164 fades caustics out as the seabed approaches the water surface
	cc *= saturate(-terrainPosWS.y);

	return cc;
}

// water_ocean.fx:509, the fifth argument of the only shipped call site: the surf normal weighted by
// the wave height, so a lit crest also bends the light. AbsPow(x, e) is pow(abs(x), e)
// (functions.fxh:27-30), written out here so this module needs no host helper.
float3 CausticPhysicalNormals(float3 physicalNormalWS, float physWaveHeight)
{
	return physicalNormalWS * saturate(pow(abs(physWaveHeight), 4.0) * 64.0);
}

// water_ocean.fx:513, verbatim. The shipped comment: "Use luminance of refractionColor to simulate
// normals/details of ground in the caustics. Use 1.0 instead of 0.33 to simply boost the caustics
// intensity" - so the "luminance" is the channel sum, not a weighted luminance.
// causticIntensity is CausticIntensity(...) above; causticsIntensity is <Water><CausticsIntensity>.
float3 ApplyCaustics(float3 refractionColor, float causticIntensity, float3 sunColor, float shadowFinal, float causticsIntensity)
{
	return dot(refractionColor, float3(1.0, 1.0, 1.0)) * sunColor * causticIntensity * (0.3 + 0.7 * shadowFinal) * causticsIntensity;
}

// ---------------------------------------------------------------------------------------------
// Standalone compile proof: dxc -T ps_6_0 -E CausticSelfTestPS -D CAUSTICS_SELFTEST this-file.hlsl
// The 0.5 below is the measured cCausticsIntensity (capture frame 100367); it is a diagnostic input,
// not a value any pass reads.
// ---------------------------------------------------------------------------------------------
#ifdef CAUSTICS_SELFTEST
struct CausticSelfTestOutput
{
	float4 colour : SV_Target0;
};

CausticSelfTestOutput CausticSelfTestPS(float4 position : SV_Position)
{
	float2 texCoord = position.xy * 0.001f;
	float3 terrainPosWS = float3(texCoord.x, -1.5f, texCoord.y);   // a seabed 1.5 m under the surface
	float3 waterPosWS = float3(texCoord.x, 0.0f, texCoord.y);
	float3 physicalNormals = CausticPhysicalNormals(float3(0.0f, 0.0f, 0.0f), 0.0f);

	float causticIntensity = CausticIntensity(waterPosWS, terrainPosWS, 0.5f, texCoord, physicalNormals, 1.0f);
	float3 caustics = ApplyCaustics(float3(0.2f, 0.25f, 0.3f), causticIntensity, float3(1.0f, 1.0f, 1.0f), 1.0f, 0.5f);

	CausticSelfTestOutput output;
	output.colour = float4(caustics, 1.0f);
	return output;
}
#endif
#endif // WATER_CAUSTICS_HLSL
