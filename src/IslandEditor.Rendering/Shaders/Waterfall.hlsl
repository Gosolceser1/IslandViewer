// Waterfall particles: the instanced, view-aligned quad draw the engine runs from the five baked
// textures (data/shaders/fx/particle.fx vsParticle/psParticle; the replay rule is
// docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS) section 3.7 and 6).
//
// The mesh is generated: six vertices per particle, no vertex buffer. Every per-particle value comes
// from the textures at uv = (age, (instance + 0.5) / particleCount), so the CPU only supplies the
// emitter transform, the box, the age and the per-material row.
//
// Two texture forms ship, and the material row selects between them exactly as the engine does
// (particle.fx:80-99, 271-346): an atlas stream samples a cropUVWH cell of its TexturePath, and a
// movie stream plays an animated filmstrip (MovieTexPath) frame by frame over each particle's life.
//
// Everything below cites the shipped line or the doc section it reproduces. The two viewer rules are
// marked as such: there is no vertex buffer (SV_VertexID), and the camera basis comes from the viewer
// because the engine reads it from its own view matrix.

cbuffer Camera : register(b0)
{
	row_major float4x4 viewProjection;
	float4 cameraRight;   // xyz = the camera's right axis in world space
	float4 cameraUp;      // xyz = the camera's up axis in world space
	float4 cameraPosition; // xyz = the camera's eye in world space (cCamPosition.xyz, particle.fx:220)
	// The soft-particle fade (functions_particle.fxh:655-695) reconstructs the scene point behind the
	// pixel from the depth copy (cMtxProjInv in the engine) and compares view depths.
	row_major float4x4 inverseViewProjection;
	float4 cameraForward;  // xyz = the view axis; view depth = dot(p - eye, forward)
	// The lighting/shadow inputs psParticle reads (particle.fx:874-923). They are the frame's own
	// values, uploaded from the same sources the other passes use:
	// cMtxShadowVP / cShadowMapSize / cShadowDepthBias / cDepthRangeMax - the shadow tail the terrain
	// and the water read (Dx12Viewer.PostEffects.cs UploadScattering dwords 28..47).
	row_major float4x4 cMtxShadowVP;
	float4 shadowParams;   // xy cShadowMapSize, z cShadowDepthBias, w cDepthRangeMax
	float4 lightDirection; // xyz cLgtDirection (raw, the direction the light travels), w = 1 when t8 is a shadow map
	float4 lightAmbient;   // xyz cLgtAmbient, w = 1 for the ISLAND_WATERFALL_NO_LIGHTING diagnostic (pre-port shading)
	float4 lightDiffuse;   // xyz cLgtDiffuse
	// cShadowSampleOffsets (exe 0x14550e0f8, ENGINE-SHADOWS.md 6.8): the 16 raw kernel pairs, two per
	// float4; the shader divides by cShadowMapSize exactly as Dx12Viewer.ShippedPlants.cs uploads them.
	float4 shadowOffsets[8];
};

cbuffer Emitter : register(b1)
{
	float4 emitterPosition;  // xyz = the effect's origin in world space, w = MaxScale
	float4 emitterExtent;    // xyz = Extents (half size), w = FrameCount
	float4 emitterState;     // x = age in [0,1), y = ParticleCount, z = alpha, w = 1 when Looped
	float4 emitterColour;    // xyz = the cfg Color, w = the cfg TimeScale
	row_major float4x4 emitterToWorld;  // ORIENTATION_TRANSFORM rotation x scale
	float4 emitterFlags;     // x = 1 when ViewAligned, y = 1 when Additive, z = UseDepthBias, w = UseVeryHighDepthBias
	// functions_particle.fxh:655-696 / particle.fx:896-903, 930-940: x = nightDarken
	// = cDayNight.y * DarkenAtNight (the PS picks the additive or the normal form), y = the material's
	// ColorBoost pow(byte * 0.07, 2.1) + 1, z = ReceiveShadows (the define itself is emitterLight.z),
	// w = 1 for an additive material.
	float4 emitterShading;
	// x = 1 when the cfg sets SoftParticles (UseSoftParticles, functions_particle.fxh:37-41),
	// y = 1 when t7 holds this frame's depth copy (the water pass fills it; without water it is stale),
	// z = emitterScale (the placement scale x TransformScale that emitterToWorld already carries,
	// GetEmitterWorldMatrix functions_particle.fxh:234-273), w = 1 for the ISLAND_WATERFALL_OLD_SCALE
	// diagnostic (pre-fix view-aligned scale, material index and no edge-on fade).
	float4 emitterSoft;
	// The technique defines FUN_141cb6f40 selects (ANNO1800-WATER.md C10.8): x PARTICLE_ENABLE_LIGHTING
	// (P.Lighting, not additive), y PARTICLE_ENABLE_SELF_OCCLUSION (P.SelfOcclusion, not additive),
	// z PARTICLE_USE_SHADOWMAP (cfg ReceiveShadows, not additive). w unused.
	float4 emitterLight;
};

Texture2D<float4> positionTex : register(t0);   // R16G16B16A16_FLOAT (engine: R10G10B10A2)
Texture2D<float4> rotationTex : register(t1);   // R8G8B8A8, quaternion * 0.5 + 0.5
Texture2D<float4> scaleTex : register(t2);      // R8G8B8A8, xyz scale, w material index
Texture2D<float4> colourTex : register(t3);     // R8G8B8A8, rgba, zero outside the life
Texture2D<float4> bornTex : register(t4);       // R8G8B8A8, 1 x ParticleCount
// t5 is the texture this stream samples: the atlas a cropUVWH cell indexes (cParticleMaterialTex)
// or the animated filmstrip a movie material plays (cParticleMovieTex, ENGINE-WATERFALLS 6.4).
Texture2D<float4> atlasTex : register(t5);
// particle.fx:842: ParticleMaterialCropsOrMovieSpeed[MaterialIndex] is (u0, v0, du, dv) for an atlas
// cell and (speed, frames, -hasMotion, -multiplier) for a movie material, one texel per material of
// this stream (a 1 x N R32G32B32A32_FLOAT row, loaded by index so the per-particle material needs no
// interpolation and no cap).
Texture2D<float4> materialCrops : register(t6);

// t7: cReadOnlyDepthBuffer (particle.fx:56-58) - the water pass's opaque depth copy (cDepthBufferCopy).
#ifdef MSAA_ENABLED
Texture2DMS<float> sceneDepth : register(t7);
#else
Texture2D<float> sceneDepth : register(t7);
#endif

// t8: cShadowMap (RT_SHADOW_DEPTH), the same R32_Float view the water reads at t46.
Texture2D<float> cShadowMap : register(t8);

SamplerState particleSampler : register(s0);    // linear, wrap (age interpolates across the loop)
SamplerState pointClampSampler : register(s2);  // cPointClampSampler (functions_particle.fxh:237) for the born row
// The terrain's / water's shadow comparison sampler (ComparisonMinMagMipLinear, LessEqual, clamp).
SamplerComparisonState cShadowCmpSampler : register(s1);

// particle.fx:2.
#define SOFT_DELTA_THRESHOLD 0.2f
// particle.fx:8 / :11 / :15-16.
#define SELF_OCCLUSION_INFLUENCE 1.0f
#define SHADOWMAP_INFLUENCE 0.9f
#define DIFFUSE_FACTOR 1.0f
#define AMBIENT_FACTOR 0.7f
// particle.fx:5, used by CalculateNormalWSQuadParticle (functions_particle.fxh:567-578).
#define SPHERE_NORMAL_CURVATURE 0.8f

struct WaterfallOutput
{
	float4 position : SV_Position;
	float2 uv : TEXCOORD0;
	float4 colour : TEXCOORD1;
	nointerpolation float materialIndex : TEXCOORD2;
	// x = 1 for a movie particle (functions_particle.fxh:80-99 IsMovieParticle), y = the sub-frame
	// lerp between the two neighbouring filmstrip frames (particle.fx:317).
	float2 movieInfo : TEXCOORD3;
	// particle.fx:250-253 PositionVSAndScale.zw: x = the particle's view depth (from the depth-biased
	// position, as GetPositionVS(output.PositionPS) reads it), y = totalScaleX (particle.fx:132).
	float2 softDepthScale : TEXCOORD4;
	// particle.fx:181 PositionWS, :244 NormalWS, :168 OcclusionAmount.
	float3 positionWS : TEXCOORD5;
	float3 normalWS : TEXCOORD6;
	float occlusion : TEXCOORD7;
};

// functions.fxh RotateWithQuaternion: p + 2 * cross(q.xyz, cross(q.xyz, p) + q.w * p).
float3 RotateWithQuaternion(float3 p, float4 q)
{
	float3 t = 2.0f * cross(q.xyz, p);
	return p + q.w * t + cross(q.xyz, t);
}

WaterfallOutput WaterfallVS(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
	WaterfallOutput output;

	// particle.fx:737-784: six vertices, positionOffsetPreOS = (x, 0, y) and uv = (0.5,0.5)+(x,-y).
	float2 corner = float2(
		(vertexId == 1 || vertexId == 2 || vertexId == 4) ? 0.5f : -0.5f,
		(vertexId == 2 || vertexId == 4 || vertexId == 5) ? 0.5f : -0.5f);

	// 3.7: uv.x = age (wrap-linear between frames), uv.y = (particle + 0.5) / ParticleCount.
	// functions_particle.fxh:439-449 GetTexCoordsForParticleAtAge: u = age + 0.5 / FrameCount (the texel centre of the tick).
	float2 trackUV = float2(emitterState.x + 0.5f / max(emitterExtent.w, 1.0f), (instanceId + 0.5f) / max(emitterState.y, 1.0f));
	// particle.fx:37-42 defines INTERPOLATE_COORDS_WITH_LAST_TICK, so GetTexCoordsForParticleAtAge
	// (functions_particle.fxh:451-475) returns tickCoordInterpolationOffset = -rFrameCount * (1 - born.g)
	// (lastTickLerpFactor = cParticleBornTex.g through cPointClampSampler, :224) and particle.fx:116 adds it
	// to tickCoords.x; GetCurrentFrameAge gets the same value as ageOffset (particle.fx:173, fxh:299).
	// Without it the track is sampled up to one tick into the future, where a particle born on the next
	// tick lerps in from the neutral centre every tick.
	float tickLerp = bornTex.SampleLevel(pointClampSampler, float2(trackUV.y, 0.5f), 0).g;
	float tickOffset = -(1.0f - tickLerp) / max(emitterExtent.w, 1.0f);
	trackUV.x += tickOffset;

	float4 positionSample = positionTex.SampleLevel(particleSampler, trackUV, 0);
	float3 positionOS = emitterPosition.xyz + (positionSample.xyz * 2.0f - 1.0f) * emitterExtent.xyz;

	float4 rotation = rotationTex.SampleLevel(particleSampler, trackUV, 0) * 2.0f - 1.0f;
	float4 scaleSample = scaleTex.SampleLevel(particleSampler, trackUV, 0);
	float4 colourSample = colourTex.SampleLevel(particleSampler, trackUV, 0) * float4(emitterColour.xyz, emitterState.z);

	// The scale track's w is the particle's material index (3.1/3.7); the row is sampled at its
	// texel centre, so the value is exact and needs no filtering.
	// functions_particle.fxh:648 materialID = scaleSample.w * 256.0, particle.fx:135 uint(materialID + 0.5).
	bool oldScale = emitterSoft.w > 0.5f;
	float materialIndex = oldScale ? round(scaleSample.w * 255.0f) : (float)(uint)(scaleSample.w * 256.0f + 0.5f);
	// particle.fx:132 / functions_particle.fxh:377: emitterScale (1 in the old-scale diagnostic).
	float emitterScale = oldScale ? 1.0f : emitterSoft.z;
	// The material row is the engine's ParticleMaterialCropsOrMovieSpeed. A movie material is the
	// one whose z and w are not positive (functions_particle.fxh:80-99: `all(crop.zw <= 0)`), which
	// the CPU fills with the filmstrip factors instead of a crop.
	float4 material = materialCrops.Load(int3((int)materialIndex, 0, 0));
	bool movie = all(material.zw <= 0.0f);

	// A particle whose colour alpha is below the engine's threshold is degenerate (particle.fx:894).
	// The vertex is placed outside the clip volume with w = 1: a zero w divides by zero and the
	// resulting triangle can cover the whole frame.
	if (colourSample.a < 0.02f)
	{
		output.position = float4(0.0f, 0.0f, -2.0f, 1.0f);
		output.uv = float2(0.0f, 0.0f);
		output.colour = float4(0.0f, 0.0f, 0.0f, 0.0f);
		output.materialIndex = 0.0f;
		output.movieInfo = float2(0.0f, 0.0f);
		output.softDepthScale = float2(0.0f, 0.0f);
		output.positionWS = float3(0.0f, 0.0f, 0.0f);
		output.normalWS = float3(0.0f, 1.0f, 0.0f);
		output.occlusion = 0.0f;
		return output;
	}

	// scale = texel * MaxScale (3.6), and the quad is rotated by the baked quaternion.
	float3 offsetOS = RotateWithQuaternion(float3(corner.x, 0.0f, corner.y), rotation) * (scaleSample.xyz * emitterPosition.w);

	float3 worldPosition;
	// instanceCenterPosWS (particle.fx:150) and quadNormalWS (functions_particle.fxh:390-433).
	float3 centerWorld = mul(float4(positionOS, 1.0f), emitterToWorld).xyz;
	float3 quadNormal;
	if (emitterFlags.x > 0.5f)
	{
		// ViewAligned: the position goes through the emitter transform, the offset is added along the
		// camera's own axes with the depth component dropped (3.7).
		// The quad is built in the XZ plane (corner.y is offsetOS.z), so the billboard axes are x and z.
		// functions_particle.fxh:377: the view-space offset is not scaled by the emitter world matrix,
		// so it is multiplied by emitterScale here.
		float3 offsetVS = offsetOS * emitterScale;
		worldPosition = centerWorld + cameraRight.xyz * offsetVS.x + cameraUp.xyz * offsetVS.z;
		// functions_particle.fxh:392: the view-aligned quad faces the camera.
		quadNormal = normalize(cameraPosition.xyz - centerWorld);
	}
	else
	{
		worldPosition = mul(float4(positionOS + offsetOS, 1.0f), emitterToWorld).xyz;
		// functions_particle.fxh:366-368, 413-430: the cross of the corner offset and its 90 degree CCW
		// twin, to world space, flipped to face the camera.
		float3 offset90 = RotateWithQuaternion(float3(-corner.x, 0.0f, corner.y), rotation) * (scaleSample.xyz * emitterPosition.w);
		float3 quadNormalOS = cross(normalize(offsetOS), normalize(offset90));
		quadNormal = normalize(mul(float4(quadNormalOS, 0.0f), emitterToWorld).xyz);
		float3 camDirectionWS = normalize(centerWorld - cameraPosition.xyz);   // particle.fx:150
		if (dot(quadNormal, camDirectionWS) > 0.0f)
		{
			quadNormal = -quadNormal;
		}
		// particle.fx:187-194: fade quads that are edge-on to the view.
		if (!oldScale)
		{
			float orthogonality = abs(dot(quadNormal, camDirectionWS));
			colourSample.a *= saturate(8.0f * orthogonality * orthogonality);
		}
	}
	output.positionWS = worldPosition;
	// particle.fx:244 with ParticleNormalEnabled = 0 (no shipped waterfall material names a normal
	// texture, see the RenderOmission the CPU prints): CalculateNormalWSQuadParticle
	// (functions_particle.fxh:567-578) bends the quad normal toward the corner by SPHERE_NORMAL_CURVATURE.
	float3 cornerNormal = normalize(worldPosition - centerWorld);
	output.normalWS = normalize(lerp(quadNormal, cornerNormal, SPHERE_NORMAL_CURVATURE));
	// particle.fx:166-169 GetSelfOcclusion (functions_particle.fxh:312-337), before wind (the viewer
	// has no wind offset). ParticleCenter / ParticleExtents are the .rdp Center / Extents.
	output.occlusion = 0.0f;
	if (emitterLight.y > 0.5f)
	{
		float3 effectCenterWS = mul(float4(emitterPosition.xyz, 1.0f), emitterToWorld).xyz;
		float3 toEffectCenterWS = effectCenterWS - worldPosition;
		float3 extentsWS = mul(float4(emitterExtent.xyz, 0.0f), emitterToWorld).xyz;
		toEffectCenterWS /= abs(extentsWS);
		output.occlusion = saturate(dot(toEffectCenterWS, lightDirection.xyz) * -0.5f + 0.5f) * SELF_OCCLUSION_INFLUENCE;
	}

	float4 positionPS = mul(float4(worldPosition, 1.0f), viewProjection);
	// The point whose view depth the soft fade uses: GetPositionVS(output.PositionPS) (particle.fx:252)
	// runs after the bias, and a projected z/w depends only on view depth, so it is the biased point's.
	float3 depthPoint = worldPosition;

	// particle.fx:215-226: UseDepthBias moves the fragment 1 world unit toward the camera (18 with
	// UseVeryHighDepthBias) and re-projects only z, so a waterfall drawn against its own spray wins
	// the depth test without a rasteriser bias.
	if (emitterFlags.z > 0.5f)
	{
		float biasAmount = emitterFlags.w > 0.5f ? 18.0f : 1.0f;
		float3 towardsCamera = normalize(cameraPosition.xyz - worldPosition);
		depthPoint = worldPosition + biasAmount * towardsCamera;
		float4 biasedPS = mul(float4(depthPoint, 1.0f), viewProjection);
		positionPS.z = (biasedPS.z / biasedPS.w) * positionPS.w;
	}
	// particle.fx:132: totalScaleX = scale.x * emitterScale; here the quad's own x scale (the scale
	// texel times MaxScale, the same factor the offset above uses).
	output.softDepthScale = float2(dot(depthPoint - cameraPosition.xyz, cameraForward.xyz), scaleSample.x * emitterPosition.w * emitterScale);

	output.position = positionPS;
	output.colour = colourSample;
	output.materialIndex = materialIndex;
	output.movieInfo = float2(0.0f, 0.0f);
	if (movie)
	{
		// particle.fx:271-346: a movie particle plays the filmstrip over its own life, so the frame
		// comes from the particle's age inside its life, not from the effect clock.
		// GetCurrentFrameAge (functions_particle.fxh:282-308) reads `born` and `lifespan` from the
		// born row - .r * 255 is the particle's start frame and .b * 255 its lifetime in frames -
		// and wraps the difference into the frame loop.
		float2 bornUV = float2(trackUV.y, 0.5f);
		// functions_particle.fxh:236-243, 282-308: born/lifespan are read with cPointClampSampler, not interpolated.
		float4 bornSample = bornTex.SampleLevel(pointClampSampler, bornUV, 0);
		float born = bornSample.r * 255.0f;
		float lifespan = max(bornSample.b * 255.0f, 1.0f);
		float frameCount = max(emitterExtent.w, 1.0f);
		float currentFrameAge = fmod((emitterState.x + tickOffset) * frameCount - born + frameCount, frameCount);
		// MovieFPS 0 is the engine's "play the movie during the lifespan exactly once"
		// (particle.fx:280-297); the CPU folded a non-zero MovieFPS into material.x, which this
		// port does not replay because the shipped waterfall movie materials all ship 0.
		float movieFrames = max(material.y, 1.0f);
		float movieAge = currentFrameAge / lifespan;
		// ScaleAgeToForbidWrapping (functions_particle.fxh:493-505): age 1 must show the last
		// frame, not wrap back to frame 0.
		movieAge *= 1.0f - 1.0f / movieFrames;
		float currentMovieFrame = movieAge * movieFrames;
		float firstFrame = floor(currentMovieFrame);
		uint filmWidth, filmHeight;
		atlasTex.GetDimensions(filmWidth, filmHeight);
		float2 texel = 1.0f / float2(max(filmWidth, 1u), max(filmHeight, 1u));
		float tile = 1.0f / movieFrames;
		// particle.fx:320-345: a half texel into the frame, and the quad spans (tile - texel) so the
		// sample one tile to the right lands on the next frame's matching texel.
		float2 quadUV = float2(0.5f, 0.5f) + float2(corner.x, -corner.y);
		output.uv = float2(
			firstFrame * tile + 0.5f * texel.x + quadUV.x * (tile - texel.x),
			0.5f * texel.y + quadUV.y * (1.0f - texel.y));
		output.movieInfo = float2(1.0f, currentMovieFrame - firstFrame);
	}
	else
	{
		// The atlas cell path: uv = (0.5, 0.5) + (corner.x, -corner.y), the pixel shader applies
		// the crop (particle.fx:121, 842).
		output.uv = float2(0.5f, 0.5f) + float2(corner.x, -corner.y);
	}
	return output;
}

// psShadow2Obj(5, 12, ...) (particle.fx:905 -> functions_shadow.fxh:189-220 GetShadow ->
// SampleCascadedShadowmap -> SampleShadowmap :36-123): one centre tap and sampleCount - 1 taps at
// cShadowSampleOffsets[i] * filterRadius, averaged. The viewer has one shadow projection (no SDSM
// cascades), so the receiver coordinate and bias are the water's ShadowFactor (Water.hlsl), and a
// point outside the map is lit. The cloud term is the identity (see the caller).
float ParticleShadow(float3 positionWS)
{
	if (lightDirection.w < 0.5f)
	{
		return 1.0f;
	}
	float4 shadowCoord = mul(float4(positionWS, 1.0f), cMtxShadowVP);
	float2 uv = shadowCoord.xy;
	if (any(uv < 0.0f) || any(uv > 1.0f))
	{
		return 1.0f;
	}
	const float filterRadius = 5.0f;   // particle.fx:905
	const uint sampleCount = 12;       // particle.fx:905
	float2 texel = 1.0f / max(shadowParams.xy, 1.0f);
	float reference = shadowCoord.z - shadowParams.z;
	float shadow = cShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv, reference);
	[unroll] for (uint i = 0; i < sampleCount - 1; ++i)
	{
		float4 pair = shadowOffsets[i / 2];
		float2 offset = ((i & 1) == 0 ? pair.xy : pair.zw) * texel * filterRadius;
		shadow += cShadowMap.SampleCmpLevelZero(cShadowCmpSampler, uv + offset, reference);
	}
	return shadow / sampleCount;
}

// particle.fx:869 texSample = GammaToLinear(texSample); functions.fxh:109: float4(AbsPow(x.rgb, 2.2), x.a).
// The waterfall atlases and filmstrips are BC3/BC7 _UNORM (no sRGB view), so the decode is the shader's.
float4 ParticleGammaToLinear(float4 x)
{
	return float4(pow(abs(x.rgb), 2.2f), x.a);
}

float4 WaterfallPS(WaterfallOutput input) : SV_Target0
{
	float4 sample;
	if (input.movieInfo.x > 0.5f)
	{
		// functions_particle.fxh:103-183 SampleMovieTexture: the two neighbouring frames, blended
		// in premultiplied alpha space at the vertex shader's sub-frame factor. hasMotionTex is off
		// for every shipped waterfall filmstrip (no material names a motion texture), so only the
		// two colour samples participate.
		float4 crop = materialCrops.Load(int3((int)input.materialIndex, 0, 0));
		float tile = 1.0f / max(crop.y, 1.0f);
		float4 first = atlasTex.Sample(particleSampler, input.uv);
		float4 second = atlasTex.Sample(particleSampler, input.uv + float2(tile, 0.0f));
		first.rgb *= first.a;
		second.rgb *= second.a;
		float4 blended = lerp(first, second, input.movieInfo.y);
		if (blended.a > 0.0f)
		{
			blended.rgb /= blended.a;
		}
		sample = ParticleGammaToLinear(blended) * input.colour;
	}
	else
	{
		// particle.fx:842: cropCoords = CropUVWH[MaterialIndex].rg + TexCoord.xy * CropUVWH[...].ba,
		// with the engine's one-texel inset so a clamp never samples the neighbouring cell
		// (ENGINE-WATERFALLS section 5.3). The index is the particle's own material and the row holds
		// one texel per material of this stream, so a stream can use several cells.
		float4 crop = materialCrops.Load(int3((int)input.materialIndex, 0, 0));
		uint width, height;
		atlasTex.GetDimensions(width, height);
		float2 texel = 1.0f / float2(max(width, 1u), max(height, 1u));
		float2 uv = crop.xy + input.uv * crop.zw;
		uv = clamp(uv, crop.xy + texel, crop.xy + crop.zw - texel);
		sample = ParticleGammaToLinear(atlasTex.Sample(particleSampler, uv)) * input.colour;
	}
	// functions_particle.fxh:655-696 multiplies the shaded particle colour by the night factor and by
	// the material's ColorBoost. The shipped factor has two forms (particle.fx:896-903 and :930-940):
	// a normal particle uses 1 - 0.65 * nightDarken, an additive one lerp(1, 0.3, nightDarken), so the
	// additive branch is not darkened as hard. x carries nightDarken = cDayNight.y * DarkenAtNight,
	// y the ColorBoost and w the additive flag.
	float nightDarken = emitterShading.x;
	if (lightAmbient.w > 0.5f)
	{
		// ISLAND_WATERFALL_NO_LIGHTING=1: the pre-port shading (night factor x ColorBoost only), kept
		// as the A/B arm for a frame diff. Not a shipped path.
		float legacyNight = emitterShading.w > 0.5f ? lerp(1.0f, 0.3f, nightDarken) : (1.0f - 0.65f * nightDarken);
		sample.rgb *= legacyNight * emitterShading.y;
	}
	else
	{
		// particle.fx:870-944, in the shipped order. ColorBoost is ApplyColorBoostFactor on the vertex
		// colour (particle.fx:192), a plain multiply, so it is applied here once.
		float3 totalBrightness;
		if (emitterShading.w > 0.5f)
		{
			// particle.fx:930-935 (PARTICLE_ADDITIVE): no ambient/diffuse, only the additive night form.
			float timeOfDayAdditive = lerp(1.0f, 0.3f, nightDarken);
			totalBrightness = (AMBIENT_FACTOR + DIFFUSE_FACTOR) * timeOfDayAdditive * 1.0f;
		}
		else
		{
			// particle.fx:874-884: cLgtAmbient and 40 % of cLgtDiffuse with PARTICLE_ENABLE_LIGHTING,
			// otherwise 1.
			float3 ambientFactor = float3(1.0f, 1.0f, 1.0f);
			float3 diffuseFactor = float3(1.0f, 1.0f, 1.0f);
			if (emitterLight.x > 0.5f)
			{
				ambientFactor = lightAmbient.xyz;
				diffuseFactor = lerp(float3(1.0f, 1.0f, 1.0f), lightDiffuse.xyz, 0.4f);
			}
			// particle.fx:889-893.
			float timeOfDayFactor = 1.0f - nightDarken * 0.65f;
			ambientFactor *= timeOfDayFactor;
			diffuseFactor *= timeOfDayFactor;
			// particle.fx:902-910 PARTICLE_USE_SHADOWMAP. The cloud-shadow terms
			// (CalculateCloudShadowNoise / CalculateInverseCloudShadowFac, functions_shadow.fxh:157-185)
			// need cCloudTex, which this pass does not bind: identity (min(shadow, 1), factor 1), printed
			// as a RenderOmission by the CPU side.
			if (emitterLight.z > 0.5f)
			{
				float shadow = ParticleShadow(input.positionWS);
				float invCloudShadowFac = 1.0f;
				diffuseFactor *= lerp(1.0f - SHADOWMAP_INFLUENCE, 1.0f, shadow) * invCloudShadowFac;
			}
			// particle.fx:912-919 PARTICLE_ENABLE_LIGHTING: the modified nDotL.
			if (emitterLight.x > 0.5f)
			{
				float3 normal = normalize(input.normalWS);
				float nDotL = pow(abs(mad(dot(normal, -lightDirection.xyz), 0.5f, 0.5f)), 2.5f);
				diffuseFactor *= nDotL;
			}
			// particle.fx:921-923 PARTICLE_ENABLE_SELF_OCCLUSION.
			if (emitterLight.y > 0.5f)
			{
				diffuseFactor *= saturate(1.0f - input.occlusion);
			}
			// particle.fx:936-940.
			totalBrightness = ambientFactor * AMBIENT_FACTOR + diffuseFactor * DIFFUSE_FACTOR;
		}
		// particle.fx:943.
		sample.rgb *= totalBrightness * emitterShading.y;
	}
	// particle.fx:896-900 + functions_particle.fxh:655-695 GetSoftParticleFactor: fade the alpha where
	// the particle is within min(5, SOFT_DELTA_THRESHOLD * scale) view units in front of the scene.
	if (emitterSoft.x > 0.5f && emitterSoft.y > 0.5f)
	{
		int2 pixel = int2(input.position.xy);
#ifdef MSAA_ENABLED
		float depthPS = sceneDepth.Load(pixel, 0);    // LOADDEPTHMS(..., 0)
#else
		float depthPS = sceneDepth.Load(int3(pixel, 0)); // the linear sample at the pixel centre
#endif
		uint width, height;
#ifdef MSAA_ENABLED
		uint samples;
		sceneDepth.GetDimensions(width, height, samples);
#else
		sceneDepth.GetDimensions(width, height);
#endif
		float2 posTS = input.position.xy / float2(max(width, 1u), max(height, 1u));
		float2 ndc = float2(posTS.x * 2.0f - 1.0f, 1.0f - posTS.y * 2.0f);
		float4 sceneWS = mul(float4(ndc, depthPS, 1.0f), inverseViewProjection);
		sceneWS.xyz /= max(sceneWS.w, 1e-6f);   // the same reconstruction the water pass uses for its bed
		float sceneDepthVS = dot(sceneWS.xyz - cameraPosition.xyz, cameraForward.xyz);
		float depthDeltaVS = sceneDepthVS - input.softDepthScale.x;
		float softThresholdVS = min(5.0f, SOFT_DELTA_THRESHOLD * input.softDepthScale.y);
		sample.a *= saturate(depthDeltaVS / max(softThresholdVS, 1e-6f));
	}
	if (sample.a < 0.002f)
	{
		discard;
	}
	return sample;
}
