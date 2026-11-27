// Composite of the shipped Anno 117 inland-water target (capture target 2003, R11G11B10_FLOAT) into
// the viewer's frame colour.
//
// The shipped surface (vsRiver/psRiver) draws into its own MRT pair and the engine's own composite of
// that pair - which happens inside the water pass, against the ocean colour already in 2003 - is NOT
// FOUND. This viewer pass therefore copies the shipped inland colour into the frame where the shipped
// surface wrote WATER_STENCIL_REF (0x08) and leaves every other pixel untouched; the ocean colour
// under inland water is not part of the copy. The pass is labelled with that omission in its log line.
//
// The stencil test and the blend are fixed in the pipeline state (see ShippedInlandPass): stencil
// EQUAL ref 8 read mask 8, write mask 0; blend One/Zero so the inland colour replaces the frame pixel.

Texture2D<float4> cInlandColour : register(t0);
SamplerState cLinearClampSampler : register(s0);

struct VSOut
{
	float4 Position : SV_Position;
	float2 Uv : TEXCOORD0;
};

VSOut FullscreenVS(uint vertexId : SV_VertexID)
{
	// One triangle covering the viewport: (0,0), (2,0), (0,2) in clip space.
	float2 uv = float2((vertexId << 1) & 2, vertexId & 2);
	VSOut output;
	output.Position = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
	output.Uv = uv;
	return output;
}

float4 InlandCompositePS(VSOut input) : SV_Target
{
	// R11G11B10_FLOAT has no alpha channel: the stencil bit is the coverage test.
	float3 colour = cInlandColour.SampleLevel(cLinearClampSampler, input.Uv, 0).rgb;
	return float4(colour, 1);
}
