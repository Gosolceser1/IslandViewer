cbuffer TextConstants : register(b0)
{
	float2 screenSize;
	float2 padding;
};

Texture2D atlasTexture : register(t0);
SamplerState atlasSampler : register(s0);

struct TextInput
{
	float2 position : POSITION;
	float2 uv : TEXCOORD0;
	float3 color : COLOR;
};

struct TextOutput
{
	float4 position : SV_Position;
	float2 uv : TEXCOORD0;
	float3 color : COLOR;
};

TextOutput TextVS(TextInput input)
{
	TextOutput output;
	output.position = float4(input.position.x / screenSize.x * 2.0f - 1.0f, 1.0f - input.position.y / screenSize.y * 2.0f, 0.0f, 1.0f);
	output.uv = input.uv;
	output.color = input.color;
	return output;
}

float4 TextPS(TextOutput input) : SV_Target
{
	// The GDI atlas carries the glyph in RGB (white ink on a zeroed background); its alpha
	// channel reads as 1 after upload and the text pipeline's blend ignores alpha anyway, so
	// coverage is folded into the colour over the black backdrop.
	float4 c = atlasTexture.Sample(atlasSampler, input.uv);
	float coverage = max(c.r, max(c.g, c.b));
	return float4(input.color * coverage, 1.0f);
}

float4 TextBackgroundPS(TextOutput input) : SV_Target
{
	return float4(0.0f, 0.0f, 0.0f, 1.0f);
}