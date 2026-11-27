// psWaterReflection - the shipped blur that builds the mip chain of the planar reflection map.
//
// Port of data/shaders/fx/water_reflection.fx:36-93 (reference/shaders/1800/data/shaders/fx/
// water_reflection.fx): vsWaterReflection (:36-40), psWaterReflection (:44-93), last
// technique tWaterReflection (:106-118) writing RTT_WATER_REFLECTION = RT_REFLECTION_MAP_TEMP.
// Every term below carries its shipped line; nothing here is a viewer value.
//
// cMipMapLevel is a ROOT CONSTANT in the engine's signature, not a descriptor
// (water_reflection.fx:9-12 `root_constant12 cbuffer cbWaterReflection { float cMipMapLevel; }`;
// the engine writes root 32-bit constant slot 12). Here it is this pass's own root constant 0.
// The two draws the engine issues use 0.0 then 1.0 (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) section 5.6.6), and their results are
// CopyTextureRegion'd into mips 1 and 2 of RT_REFLECTION_MAP_COLOR.
//
// cTargetSizeRec is this port's own second constant: the reciprocal of the mip being written. The
// shipped pass draws a PostEffectVertex quad whose TEXCOORD is the render-target coordinate
// (RENDERTARGETCOORDS2D, defines.fxh:193), i.e. position / (target size). This port draws one
// triangle from SV_VertexID and takes the coordinate from SV_Position, which needs that size
// explicitly - a viewer mechanism, not a game value. The texel size below still comes from the
// map's own dimensions, as in the shipped shader.

cbuffer cbWaterReflection : register(b0)
{
	float cMipMapLevel;
	float2 cTargetSizeRec;
	float cReserved;
};

// cTexture0 = the reflection colour map (RT_REFLECTION_MAP_COLOR, 774). The blur's input IS that
// map (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) section 5.6.6), sampled at cMipMapLevel, so an SRV over all three mips is what it needs.
Texture2D<float4> cTexture0 : register(t0);
// cPointClampSampler (water_reflection.fx:77).
SamplerState cPointClampSampler : register(s0);

struct ReflectionOutput
{
	float4 Position : SV_Position;
};

// water_reflection.fx:36-40 draws a PostEffectVertex quad (technique :110) whose texcoord is the
// render-target coordinate. One triangle covers the same pixels and the pixel shader derives the
// coordinate from SV_Position, exactly as the quad's interpolated texcoord does at the pixel centres
// (the viewer's other full-screen passes do the same; Post.hlsl:83-94).
ReflectionOutput vsWaterReflection(uint vertexId : SV_VertexID)
{
	ReflectionOutput output;
	float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
	output.Position = float4(corner * 2.0f - 1.0f, 0.0f, 1.0f);
	return output;
}

float4 psWaterReflection(ReflectionOutput input) : SV_Target
{
	int2 texSize;
	// GET_TEXTURE2D_SIZE(cTexture0, texSize) (:48-50): the map's own size, i.e. mip 0's, which is
	// also the texel size the offsets below are expressed in - the shipped code does not switch the
	// texel size per mip, and neither does this port.
	cTexture0.GetDimensions(texSize.x, texSize.y);

	float2 texelSize = float2(1.0 / float(texSize.x), 1.0 / float(texSize.y));

	// :52-54 - "Shift the reflections a few pixels upwards. This makes the reflections a little
	// smaller, but reduces the 'hole' between the reflecting object/terrain and its reflection".
	// The texel offsets are in the map's own (mip 0) texels, exactly as the shipped shader's
	// GET_TEXTURE2D_SIZE gives them; the coordinate itself is the render-target coordinate of the
	// mip being written.
	float2 texCoords = input.Position.xy * cTargetSizeRec + float2(0, texelSize.y * 2.0);

	const int SAMPLE_COUNT = 10;

	float2 offsets[SAMPLE_COUNT];

	// :60-69
	offsets[0] = float2(texelSize.x, 0.0);
	offsets[1] = float2(0.0, texelSize.y);
	offsets[2] = float2(texelSize.x, texelSize.y);
	offsets[3] = float2(0.0, -texelSize.y * 1.0);
	offsets[4] = float2(0.0, -texelSize.y * 2.0);
	offsets[5] = float2(0.0, -texelSize.y * 4.0);
	offsets[6] = float2(0.0, -texelSize.y * 7.0);
	offsets[7] = float2(0.0, -texelSize.y * 10.0);
	offsets[8] = float2(texelSize.x * 3.0, 0.0);
	offsets[9] = float2(-texelSize.x * 3.0, 0.0);

	float4 color = float4(0.0, 0.0, 0.0, 0.0);   // :71

	float colorSampleCount = 0;                   // :73

	for (int i = 0; i < SAMPLE_COUNT; ++i)
	{
		// :77 SAMPLETEXTURE2D_LOD(cTexture0, cPointClampSampler, RENDERTARGETCOORDS2D(coords, false), cMipMapLevel).
		// RENDERTARGETCOORDS2D(coords, false) is the coordinate itself (defines.fxh:193, the crop
		// argument is literal false here), so the crop multiply is not part of this pass.
		float4 sample = cTexture0.SampleLevel(cPointClampSampler, texCoords + offsets[i], cMipMapLevel);

		// :79-80 "Only use sample colors where alpha channel is present (i.e. alpha >= 0.001)"
		float useSample = step(0.001, sample.a);

		color.rgb += sample.rgb * useSample;      // :82

		colorSampleCount += useSample;            // :85

		color.a += sample.a;                      // :88
	}

	color.rgb /= (colorSampleCount + 0.0001);     // :91 epsilon so an empty neighbourhood is black, not NaN
	color.a /= float(SAMPLE_COUNT);                // :92 the alpha is the plain mean over all 10 taps

	return color;
}
