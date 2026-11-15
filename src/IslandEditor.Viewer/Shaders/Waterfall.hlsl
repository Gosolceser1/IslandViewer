// Waterfall particles: the instanced, view-aligned quad draw the engine runs from the five baked
// textures (data/shaders/fx/particle.fx vsParticle/psParticle; the replay rule is
// docs/anno1800/water/ENGINE-WATERFALLS.md section 3.7 and 6).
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
};

cbuffer Emitter : register(b1)
{
	float4 emitterPosition;  // xyz = the effect's origin in world space, w = MaxScale
	float4 emitterExtent;    // xyz = Extents (half size), w = FrameCount
	float4 emitterState;     // x = age in [0,1), y = ParticleCount, z = alpha, w = 1 when Looped
	float4 emitterColour;    // xyz = the cfg Color, w = the cfg TimeScale
	row_major float4x4 emitterToWorld;  // ORIENTATION_TRANSFORM rotation x scale
	float4 emitterFlags;     // x = 1 when ViewAligned, y = 1 when Additive, z = UseDepthBias, w = UseVeryHighDepthBias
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

SamplerState particleSampler : register(s0);    // linear, wrap (age interpolates across the loop)

struct WaterfallOutput
{
	float4 position : SV_Position;
	float2 uv : TEXCOORD0;
	float4 colour : TEXCOORD1;
	nointerpolation float materialIndex : TEXCOORD2;
	// x = 1 for a movie particle (functions_particle.fxh:80-99 IsMovieParticle), y = the sub-frame
	// lerp between the two neighbouring filmstrip frames (particle.fx:317).
	float2 movieInfo : TEXCOORD3;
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
	float2 trackUV = float2(emitterState.x, (instanceId + 0.5f) / max(emitterState.y, 1.0f));

	float4 positionSample = positionTex.SampleLevel(particleSampler, trackUV, 0);
	float3 positionOS = emitterPosition.xyz + (positionSample.xyz * 2.0f - 1.0f) * emitterExtent.xyz;

	float4 rotation = rotationTex.SampleLevel(particleSampler, trackUV, 0) * 2.0f - 1.0f;
	float4 scaleSample = scaleTex.SampleLevel(particleSampler, trackUV, 0);
	float4 colourSample = colourTex.SampleLevel(particleSampler, trackUV, 0) * float4(emitterColour.xyz, emitterState.z);

	// The scale track's w is the particle's material index (3.1/3.7); the row is sampled at its
	// texel centre, so the value is exact and needs no filtering.
	float materialIndex = round(scaleSample.w * 255.0f);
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
		return output;
	}

	// scale = texel * MaxScale (3.6), and the quad is rotated by the baked quaternion.
	float3 offsetOS = RotateWithQuaternion(float3(corner.x, 0.0f, corner.y), rotation) * (scaleSample.xyz * emitterPosition.w);

	float3 worldPosition;
	if (emitterFlags.x > 0.5f)
	{
		// ViewAligned: the position goes through the emitter transform, the offset is added along the
		// camera's own axes with the depth component dropped (3.7).
		float3 baseWorld = mul(float4(positionOS, 1.0f), emitterToWorld).xyz;
		// The quad is built in the XZ plane (corner.y is offsetOS.z), so the billboard axes are x and z.
		worldPosition = baseWorld + cameraRight.xyz * offsetOS.x + cameraUp.xyz * offsetOS.z;
	}
	else
	{
		worldPosition = mul(float4(positionOS + offsetOS, 1.0f), emitterToWorld).xyz;
	}

	float4 positionPS = mul(float4(worldPosition, 1.0f), viewProjection);

	// particle.fx:215-226: UseDepthBias moves the fragment 1 world unit toward the camera (18 with
	// UseVeryHighDepthBias) and re-projects only z, so a waterfall drawn against its own spray wins
	// the depth test without a rasteriser bias.
	if (emitterFlags.z > 0.5f)
	{
		float biasAmount = emitterFlags.w > 0.5f ? 18.0f : 1.0f;
		float3 towardsCamera = normalize(cameraPosition.xyz - worldPosition);
		float4 biasedPS = mul(float4(worldPosition + biasAmount * towardsCamera, 1.0f), viewProjection);
		positionPS.z = (biasedPS.z / biasedPS.w) * positionPS.w;
	}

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
		float4 bornSample = bornTex.SampleLevel(particleSampler, bornUV, 0);
		float born = bornSample.r * 255.0f;
		float lifespan = max(bornSample.b * 255.0f, 1.0f);
		float frameCount = max(emitterExtent.w, 1.0f);
		float currentFrameAge = fmod(emitterState.x * frameCount - born + frameCount, frameCount);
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
		sample = blended * input.colour;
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
		sample = atlasTex.Sample(particleSampler, uv) * input.colour;
	}
	if (sample.a < 0.002f)
	{
		discard;
	}
	return sample;
}
