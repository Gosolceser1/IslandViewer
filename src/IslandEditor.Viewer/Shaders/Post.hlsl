cbuffer Post : register(b0)
{
	float4 post0; // x cPostBlur, y cBloomBias, z cBloomBrightness, w MAIN_MRT_COMPRESS_FACTOR
	float4 post1; // x cExposure, y cToneMappingMaxLinear, z cToneMappingWhite, w cToneMappingEnabled
	float4 post2; // x cDarkeningFactor, y cGammaAdjust, z LUT bound, w cBlueNoiseTex bound
	float4 post3; // x cUseEyeAdaptation (constants_posteffect.fxh:61), yzw reserved
	float4 post4; // xy output size in pixels, zw bright (half-res) size in pixels
};

// posteffect_aa_bloom.fx:9-22. The engine's names and slots are kept: the combine reads
// cTexture1 (default.pfx:38 bright2, the narrow blur) and cTexture0 (default.pfx:37 bright0,
// the wide blur), and the scene colour arrives on cTexture2 (default.pfx:7).
Texture2D cTexture0 : register(t0);
Texture2D cTexture1 : register(t1);
Texture2D cTexture2 : register(t2);
// posteffect_colorgrade.fx:8 shared Texture3D cLUTTexture0.
Texture3D cLUTTexture0 : register(t3);
// constants.fxh:313 cBlueNoiseTex, 32x32 R8_UNORM (BLUE_NOISE_TEX_SIZE 32 at constants.fxh:11).
Texture2D cBlueNoiseTex : register(t4);
// posteffect_aa_bloom.fx:321/427 cLinearClampSampler.
SamplerState cLinearClampSampler : register(s0);
// posteffect_colorgrade.fx:48 cLinearClampSampler for the volume.
SamplerState cLUTSampler : register(s1);

// constants_posteffect.fxh:75 `shared StructuredBuffer<float> cExposureBuffer` - the buffer
// eye_adaptation.fx writes its result into (:237 cExposureOut[0] = exposure) and this pass
// multiplies into the frame at :180 (bright) and :412 (combine). The engine binds it as a
// structured-buffer SRV next to the pfx textures; here it is t5, after t0..t4.
StructuredBuffer<float> cExposureBuffer : register(t5);

// include/functions.fxh:90-100. The pair is a matched scale around the bright targets, so it
// cancels; it is kept because the shipped shader applies it at :184/:196 and :321/:405/:427.
float4 DecompressLDR(float4 color) { return float4(color.rgb * post0.w, color.a); }
float4 CompressLDR(float4 color) { return float4(color.rgb / post0.w, color.a); }

// include/functions.fxh:115-117 LinearToGamma and :123-125 GammaAdjust (AbsPow).
float4 LinearToGamma(float4 color) { return float4(pow(abs(color.rgb), 1.0f / 2.2f), color.a); }
float4 GammaAdjust(float4 color) { return float4(pow(abs(color.rgb), post2.y), color.a); }

// posteffect_aa_bloom.fx:41-89 ToneMappingLite, TONE_MAPPING_LITE_PER_CHANNEL (:34).
float3 ToneMappingLite(float3 color)
{
	const float o = post1.y;
	const float w = post1.z;
	const float p = -(w * (o - 1.0f) - o * o + o) / (w - 1.0f);
	float3 newColor = color - o;
	newColor = p * newColor / (newColor + p);
	newColor += o;
	color.r = (color.r > o) ? newColor.r : color.r;
	color.g = (color.g > o) ? newColor.g : color.g;
	color.b = (color.b > o) ? newColor.b : color.b;
	return color;
}

// posteffect_aa_bloom.fx:93-105 FixBanding. A texel fetch of the shipped 32x32 blue noise,
// so `% BLUE_NOISE_TEX_SIZE` on a non-negative pixel coordinate is `& 31`. A source that does
// not carry the texture (an extracted package) falls back to the viewer's integer hash and
// the CPU side reports it.
float4 FixBanding(float4 color, float2 screenPosition)
{
	float noise;
	if (post2.w > 0.5f)
	{
		noise = cBlueNoiseTex.Load(int3(int2(screenPosition) & 31, 0)).r;
	}
	else
	{
		uint2 p = (uint2)screenPosition;
		uint h = (p.x * 1973u) ^ (p.y * 9277u) ^ 26699u;
		h = (h ^ (h >> 13)) * 1274126177u;
		h ^= h >> 16;
		noise = (float)(h & 0xffffu) / 65535.0f;
	}
	color.rgb += ((noise * 2.0f - 1.0f) / 128.0f) * color.a;
	return color;
}

struct PostOutput
{
	float4 position : SV_Position;
};

// posteffect_aa_bloom.fx:115-121 vsBright / :210-214 vsBlur / vsBloomCombineAA: the shipped
// passes draw a full-screen quad whose TEXCOORD is the render-target coordinate
// (RENDERTARGETCOORDS2D(texCoord, true) = texCoord * cViewportCropFactor, and the crop factor
// is 1 without portrait cropping). One triangle covers the same pixels, and the pixel centre
// is position.xy / size, which is exactly the quad's interpolated texcoord there.
PostOutput PostVS(uint vertexId : SV_VertexID)
{
	PostOutput output;
	float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
	output.position = float4(corner * 2.0f - 1.0f, 0.0f, 1.0f);
	return output;
}

// posteffect_aa_bloom.fx:137-206 psBright (technique Bright). 2x2 box downsample of the
// full-resolution scene colour with the threshold applied to every sub-pixel individually
// (:139-140), which is why the bright buffer is half-sized and flicker-free.
float4 PSBright(PostOutput input) : SV_Target
{
	float4 sum = float4(0.0f, 0.0f, 0.0f, 0.0f);           // :141
	const float MAX_BRIGHTNESS = 256.0f;                    // :151
	[unroll]
	for (uint y = 0; y < 2; ++y)
	{
		[unroll]
		for (uint x = 0; x < 2; ++x)
		{
			// :172 int2 pixelCoords = input.Position.xy * 2.0 + float2(x, y);
			// The shipped arithmetic is kept verbatim, including its half-texel asymmetry:
			// SV_Position is the pixel centre, so this lands on texels 2p+1 and 2p+2.
			int2 pixelCoords = int2(input.position.xy * 2.0f + float2(x, y));
			float4 colorSample = clamp(cTexture0.Load(int3(pixelCoords, 0)), 0.0f, MAX_BRIGHTNESS);
			// :175-182 cUseEyeAdaptation gates the exposure multiply. cExposureBuffer[0] is
			// the value the eye-adaptation chain computed from this frame's scene colour, so
			// the threshold sees the exposed scene, not the raw radiance.
			if (post3.x > 0.5f)
			{
				colorSample.rgb *= cExposureBuffer[0];                        // :180
			}
			colorSample = DecompressLDR(colorSample);                          // :184
			float3 blurSample = colorSample.rgb;                               // :185
			float3 bloomSample = max(colorSample.rgb - post0.y, 0.0f) * post0.z; // :187
			sum.rgb += lerp(bloomSample, blurSample, post0.x);                 // :189
			sum.a += colorSample.a;                                            // :190
		}
	}
	return CompressLDR(sum / 4.0f);                                        // :194, :196
}

// posteffect_aa_bloom.fx:218-278 psBlur with NUM_SAMPLES 9 (:218). dir and scale are the
// technique arguments (:539/:553/:567/:581): (1,0) and (0,1) at scale 1.0, then scale 2.0.
float4 Blur(PostOutput input, float2 dir, float scale)
{
	// :233-241 textureDimensions = cViewport.zw / cViewportCropFactor.xy - the viewport, not
	// GET_TEXTURE2D_SIZE, for the NVIDIA 347.09 workaround. Here they are the same size.
	float2 textureDimensions = post4.zw;
	float2 texelSize = float2(1.0f, 1.0f) / textureDimensions;   // :242
	float2 ht = texelSize * float2(0.5f, 0.5f);                  // :245 half texel

	float2 offsets[9];
	float weights[9];
	offsets[0] = float2(0.0f, 0.0f);                      weights[0] = 1.0f;
	offsets[1] = dir * (texelSize * 1.0f * scale + ht);   weights[1] = 0.2f;
	offsets[2] = dir * (texelSize * -1.0f * scale - ht);  weights[2] = 0.2f;
	offsets[3] = dir * (texelSize * 3.0f * scale + ht);   weights[3] = 0.08f;
	offsets[4] = dir * (texelSize * -3.0f * scale - ht);  weights[4] = 0.08f;
	offsets[5] = dir * (texelSize * 5.0f * scale + ht);   weights[5] = 0.02f;
	offsets[6] = dir * (texelSize * -5.0f * scale - ht);  weights[6] = 0.02f;
	offsets[7] = dir * (texelSize * 7.0f * scale + ht);   weights[7] = 0.005f;
	offsets[8] = dir * (texelSize * -7.0f * scale - ht);  weights[8] = 0.005f;

	float2 uv = input.position.xy / post4.xy;
	float weightSum = 0.0f;                                     // :262
	float4 color = float4(0.0f, 0.0f, 0.0f, 0.0f);              // :264
	[unroll]
	for (int i = 0; i < 9; ++i)
	{
		float w = weights[i];
		color += cTexture0.SampleLevel(cLinearClampSampler, uv + offsets[i], 0) * w;  // :272
		weightSum += w;                                                              // :274
	}
	return color / weightSum;                                   // :277
}

float4 PSBlurHorizontal(PostOutput input) : SV_Target { return Blur(input, float2(1.0f, 0.0f), 1.0f); }
float4 PSBlurVertical(PostOutput input) : SV_Target { return Blur(input, float2(0.0f, 1.0f), 1.0f); }
float4 PSBlurHorizontalWide(PostOutput input) : SV_Target { return Blur(input, float2(1.0f, 0.0f), 2.0f); }
float4 PSBlurVerticalWide(PostOutput input) : SV_Target { return Blur(input, float2(0.0f, 1.0f), 2.0f); }

// posteffect_aa_bloom.fx:403-501 psBloomCombineAA, the non-MSAA branch (the viewer renders
// single-sampled, so the MSAA resolve at :334-400 has nothing to resolve and the scene colour
// is read directly, exactly as the engine's own `#else //MSAA_ENABLED` path does).
float4 PSCombine(PostOutput input) : SV_Target
{
	float2 uv = input.position.xy / post4.xy;
	float4 color = DecompressLDR(cTexture2.SampleLevel(cLinearClampSampler, uv, 0));  // :405

	// :407-414 cUseEyeAdaptation. This is the engine's actual fix for the HDR frame: the
	// exposure the histogram produced multiplies the scene *before* bloom and before the
	// gamma / cExposure / ToneMappingLite tail below (:465-478), which is why it cannot be
	// folded into :473 cExposure - that one runs after LinearToGamma.
	if (post3.x > 0.5f)
	{
		color.rgb *= cExposureBuffer[0];                        // :412
	}
	// :417 LOADSTENCIL(cTexture3, ...) - the viewer keeps no stencil buffer, so the shipped
	// gate at :458 `(stencil & CIRCLE_INTERSECTION_AREA_REF) == 0` is always true here and
	// cDarkeningFactor is applied. Same result as stencil == 0.

	// :419-440 bloom combine. The weights are shipped literals; cPostBlur picks between the
	// bloom branch (1, 0.75, 0.25) and the post-blur branch (0, 0.75, 0.25).
	float2 halfTexelSize = float2(0.5f, 0.5f) / post4.zw;      // :423
	float2 sampleCoordsTopLeft = uv - halfTexelSize;           // :426
	float4 bright1 = DecompressLDR(cTexture1.SampleLevel(cLinearClampSampler, sampleCoordsTopLeft, 0)); // :427 bright2 target
	float4 bright2 = DecompressLDR(cTexture0.SampleLevel(cLinearClampSampler, sampleCoordsTopLeft, 0)); // :428 bright0 target
	float3 bloomFactors = float3(1.0f, 0.75f, 0.25f);          // :431
	float3 blurFactors = float3(0.0f, 0.75f, 0.25f);           // :432
	float3 factors = lerp(bloomFactors, blurFactors, post0.x); // :434
	float3 bloomAddition = (factors.y * bright1.rgb) + (factors.z * bright2.rgb); // :436
	// :438-440 the bright targets are R11G11B10F and have no alpha, so the addition is masked
	// by the scene alpha to prevent additive halos.
	color.rgb = (factors.x * color.rgb) + (bloomAddition * color.a);              // :440

	color = max(color, 0.0f);                                  // :447

	// :452 FilmicToneMapping is gated on cFilmicToneMapEnabled, whose producer was not
	// recovered; the viewer does not apply it (CPU-side RenderOmission).
	color.rgb *= post2.x;                                      // :461 cDarkeningFactor
	color = LinearToGamma(color);                              // :465
	color.rgb *= post1.x;                                      // :473 cExposure
	if (post1.w > 0.5f)                                        // :475 if (cToneMappingEnabled)
	{
		color.rgb = ToneMappingLite(color.rgb);                // :477
	}

	color = FixBanding(color, input.position.xy);              // :486

	color = GammaAdjust(color);                                // :500

	// posteffect_colorgrade.fx:38-60 psColorGrade, the pass default.pfx:133 runs next:
	//   out.rgb = (1 - w0 - w1 - w2) * original + LUT0(original.rgb)*w0 + LUT1*w1 + LUT2*w2
	// Exactly one LUT ships, so w0 = 1 and the other two terms vanish (the weights are
	// reported on the CPU side). The coordinate is the colour itself, no scale or bias.
	if (post2.z > 0.5f)
	{
		color.rgb = cLUTTexture0.SampleLevel(cLUTSampler, color.rgb, 0).rgb;
	}
	return float4(saturate(color.rgb), 1.0f);
}