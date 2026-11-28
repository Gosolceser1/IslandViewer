using System;

namespace IslandEditor.Core.Terrain;

public static class TerrainGroundBlend
{
	/// <summary>5-bit splat alpha: the bake quantises with 31 (<c>terrain_baking.fx:885-891</c>).</summary>
	public const int AlphaLevels = 31;

	public static float BlendSplat(float diffuseAlpha, float coverage, float sharpness)
	{
		return Saturate(sharpness * (Saturate(diffuseAlpha) - 1f) + (sharpness + 1f) * coverage);
	}

	public static float TexelCoverage(TerrainMaterialMap map, int materialId, int x, int y)
	{
		ArgumentNullException.ThrowIfNull(map, nameof(map));
		if (map.PackedMaterialIds.Length == 0 || map.PackedMaterialAlphas.Length == 0)
		{
			return 0f;
		}
		uint num = map.PackedMaterialIds[map.GetMaterialIdBlockIndex(x, y)];
		uint num2 = map.PackedMaterialAlphas[map.GetAlphaIndex(x, y)];
		int num3 = 0;
		for (int i = 0; i < 6; i++)
		{
			int num4 = i * 5;
			if (((num >> num4) & 0x1F) == (uint)materialId)
			{
				num3 += (int)((num2 >> num4) & 0x1F);
			}
		}
		return (float)num3 / 31f;
	}

	public static void AddTexelAlphas(TerrainMaterialMap map, int x, int y, Span<int> alphaById)
	{
		ArgumentNullException.ThrowIfNull(map, nameof(map));
		uint num = map.PackedMaterialIds[map.GetMaterialIdBlockIndex(x, y)];
		uint num2 = map.PackedMaterialAlphas[map.GetAlphaIndex(x, y)];
		for (int i = 0; i < 6; i++)
		{
			int num3 = i * 5;
			alphaById[(int)((num >> num3) & 0x1F)] += (int)((num2 >> num3) & 0x1F);
		}
	}

	public static float VisibleWeights(ReadOnlySpan<float> splatAlphas, Span<float> weights)
	{
		if (weights.Length < splatAlphas.Length)
		{
			throw new ArgumentException(null, nameof(weights));
		}
		float num = 1f;
		for (int num2 = splatAlphas.Length - 1; num2 >= 0; num2--)
		{
			float num3 = Saturate(splatAlphas[num2]);
			weights[num2] = num3 * num;
			num *= 1f - num3;
		}
		return num;
	}

	public static void SplatAlphasFor(ReadOnlySpan<float> weights, Span<float> splatAlphas)
	{
		if (splatAlphas.Length < weights.Length)
		{
			throw new ArgumentException(null, nameof(splatAlphas));
		}
		float num = 1f;
		for (int num2 = weights.Length - 1; num2 >= 0; num2--)
		{
			float num3 = Math.Max(0f, weights[num2]);
			float num4 = ((num > 1E-06f) ? Saturate(num3 / num) : 0f);
			splatAlphas[num2] = num4;
			num *= 1f - num4;
		}
	}

	internal static float Saturate(float value)
	{
		return Math.Clamp(value, 0f, 1f);
	}
}
