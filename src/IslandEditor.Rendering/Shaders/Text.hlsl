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
	// channel reads as 1 after upload, so coverage is taken from RGB and used as the blend alpha: glyphs sit on a translucent backdrop without dark cell boxes.
	float4 c = atlasTexture.Sample(atlasSampler, input.uv);
	float coverage = max(c.r, max(c.g, c.b));
	// The pipeline blend is BlendDescription.AlphaBlend = premultiplied (One, InvSrcAlpha), so the colour
	// is multiplied by the coverage here; straight alpha painted every glyph cell as a solid block.
	return float4(input.color * coverage, coverage);
}

float4 TextBackgroundPS(TextOutput input) : SV_Target
{
	// Backdrop quads carry their colour in COLOR and their transparency in uv.x (alpha = 1 - u), so
	// the existing quads (colour 0, uv 0) stay opaque black and the log panel can be translucent.
	float alpha = 1.0f - input.uv.x;
	return float4(input.color * alpha, alpha); // premultiplied, see TextPS
}