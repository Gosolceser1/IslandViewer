// Distance clusters (Anno 1800): the atlas tile packer. A port of the shipped
// data/shaders/fx/distance_cluster_atlas_packer.fx (csInsertAtlasTex, :319-375): the same source
// channels, the same alpha remap and the same per-mip dispatch, writing an RGBA8 tile instead of a
// BC3/BC1 block because a UAV write into a BC resource is not available in D3D12. The atlas layout
// (slot -> tile) is the engine's: tile = 32 >> mip, column = slot & 63, row = slot >> 6.

cbuffer cbAtlasPacker : register(b0)
{
	float2 cMinUV;      // :17
	float2 cMaxUV;      // :18
	uint2  cMipSize;    // :19 destination mip width/height (32 >> mip)
	uint2  cTileOrigin; // atlas texel of this tile in this mip: (slot & 63) * t, (slot >> 6) * t
	uint   cFlags;      // :20 combination of APS_XXX
	uint   cPadding;
};

Texture2D cSrcTexDiffAlpha : register(t0);
Texture2D cSrcTexGloss : register(t1);
Texture2D cSrcTexMetal : register(t2);

RWTexture2D<float4> cDstTexDiffAlpha : register(u0);
RWTexture2D<float4> cDstTexGlossMetal : register(u1);

SamplerState cLinearClampSampler : register(s0);

// :7-10
#define APS_USE_SOLID_DIFFUSE 0x00000001
#define APS_USE_SOLID_ALPHA   0x00000002
#define APS_USE_SOLID_GLOSS   0x00000004
#define APS_USE_SOLID_METAL   0x00000008

// :351 LinearStep(0.3, 0.7, x)
float LinearStep(float edge0, float edge1, float x)
{
	return saturate((x - edge0) / (edge1 - edge0));
}

[numthreads(8, 8, 1)]
void CSInsertAtlasTex(uint3 dtID : SV_DispatchThreadID)
{
	if (dtID.x >= cMipSize.x || dtID.y >= cMipSize.y)
	{
		return;
	}

	// :322-325, the shipped mip bias of 1/8
	float2 dxdy = float2(1, 1) / (float2)cMipSize;
	dxdy /= 8;

	// :339-342
	float2 texCoord = ((float2)dtID.xy + 0.5) / (float2)cMipSize;
	texCoord = lerp(cMinUV, cMaxUV, texCoord);

	// :344-346
	float4 diffAlphaSample = cSrcTexDiffAlpha.SampleGrad(cLinearClampSampler, texCoord, dxdy, dxdy);
	float glossSample = cSrcTexGloss.SampleGrad(cLinearClampSampler, texCoord, dxdy, dxdy).a;
	float metalSample = cSrcTexMetal.SampleGrad(cLinearClampSampler, texCoord, dxdy, dxdy).r;

	// :351-357
	diffAlphaSample.a = LinearStep(0.3, 0.7, diffAlphaSample.a);

	float3 diffuse = (cFlags & APS_USE_SOLID_DIFFUSE) ? float3(0.5, 0.5, 0.5) : diffAlphaSample.rgb;
	float alpha = (cFlags & APS_USE_SOLID_ALPHA) ? 1.0 : diffAlphaSample.a;
	float gloss = (cFlags & APS_USE_SOLID_GLOSS) ? 0.0 : glossSample;
	float metal = (cFlags & APS_USE_SOLID_METAL) ? 0.0 : metalSample;

	uint2 at = cTileOrigin + dtID.xy;
	cDstTexDiffAlpha[at] = float4(diffuse, alpha);
	cDstTexGlossMetal[at] = float4(gloss, metal, 0, 0);
}
