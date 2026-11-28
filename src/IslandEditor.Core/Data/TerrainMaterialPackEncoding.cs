using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Terrain;

public static class TerrainMaterialPackEncoding
{
	/// <summary>Packed material IDs: 6 slots x 5 bits (<c>functions_terrain_internal.fxh:54-68</c>, docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md). The earlier citation <c>terrain_baking.fx:885-891</c> is the BC1 colour pack, not the ID pack; the format audit of 2026-11-07 re-proved the layout against the shipped include (LSB-first, 6 x 5 bits).</summary>
	public const int SlotCount = 6;

	public const int BitsPerSlot = 5;

	public const int MaxPackedSlotValue = 31;

	public const uint SlotMask = 31u;

	public static int[] DecodeMaterialIds(uint packed)
	{
		return DecodeSix5BitValues(packed);
	}

	public static uint EncodeMaterialIds(IReadOnlyList<int> materialIds)
	{
		return EncodeSix5BitValues(materialIds, "materialIds");
	}

	public static int[] DecodeAlphaWeights(uint packed)
	{
		return DecodeSix5BitValues(packed);
	}

	public static uint EncodeAlphaWeights(IReadOnlyList<int> alphaWeights)
	{
		return EncodeSix5BitValues(alphaWeights, "alphaWeights");
	}

	public static int[] DecodeMaterialAlphas(uint packed)
	{
		return DecodeAlphaWeights(packed);
	}

	public static uint EncodeMaterialAlphas(IReadOnlyList<int> materialAlphas)
	{
		return EncodeAlphaWeights(materialAlphas);
	}

	public static float[] DecodeNormalizedAlphaWeights(uint packed)
	{
		int[] array = DecodeAlphaWeights(packed);
		float[] array2 = new float[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = (float)array[i] / 31f;
		}
		return array2;
	}

	public static uint EncodeNormalizedAlphaWeights(IReadOnlyList<float> normalizedAlphaWeights)
	{
		if (normalizedAlphaWeights == null)
		{
			throw new ArgumentNullException(nameof(normalizedAlphaWeights));
		}
		if (normalizedAlphaWeights.Count < 6)
		{
			throw new ArgumentException(TextCatalog.F($"Il faut {6} valeurs alpha normalisées."), nameof(normalizedAlphaWeights));
		}
		int[] array = new int[6];
		for (int i = 0; i < 6; i++)
		{
			array[i] = ClampSlot((int)MathF.Round(normalizedAlphaWeights[i] * 31f));
		}
		return EncodeAlphaWeights(array);
	}

	public static int[] DecodeSix5BitValues(uint packed)
	{
		int[] array = new int[6];
		for (int i = 0; i < 6; i++)
		{
			array[i] = (int)((packed >> i * 5) & 0x1F);
		}
		return array;
	}

	public static uint EncodeSix5BitValues(IReadOnlyList<int> values, string? argumentName = null)
	{
		if (values == null)
		{
			throw new ArgumentNullException(argumentName ?? "values");
		}
		if (values.Count < 6)
		{
			throw new ArgumentException(TextCatalog.F($"Il faut au moins {6} valeurs."), argumentName ?? "values");
		}
		uint num = 0u;
		for (int i = 0; i < 6; i++)
		{
			num |= (uint)(ClampSlot(values[i]) << i * 5);
		}
		return num;
	}

	public static int[] ClampAlphaWeightsPreservingCoverage(IReadOnlyList<int> alphaWeights)
	{
		if (alphaWeights == null)
		{
			throw new ArgumentNullException(nameof(alphaWeights));
		}
		int[] array = new int[6];
		for (int i = 0; i < 6; i++)
		{
			array[i] = ((i < alphaWeights.Count) ? ClampSlot(alphaWeights[i]) : 0);
		}
		return array;
	}

	public static int[] NormalizeAlphaWeights(IReadOnlyList<int> alphaWeights)
	{
		return ClampAlphaWeightsPreservingCoverage(alphaWeights);
	}

	public static int[] NormalizeAlphaWeightsProportionalTo31(IReadOnlyList<int> alphaWeights)
	{
		if (alphaWeights == null)
		{
			throw new ArgumentNullException(nameof(alphaWeights));
		}
		int[] array = ClampAlphaWeightsPreservingCoverage(alphaWeights);
		int num = array.Sum();
		if (num <= 31)
		{
			return array;
		}
		int num2 = 0;
		int num3 = 0;
		int num4 = int.MinValue;
		for (int i = 0; i < 6; i++)
		{
			if (array[i] > num4)
			{
				num4 = array[i];
				num3 = i;
			}
			array[i] = Math.Max(0, (int)MathF.Floor((float)(array[i] * 31) / (float)num));
			num2 += array[i];
		}
		int num5 = 31 - num2;
		if (num5 > 0)
		{
			array[num3] = ClampSlot(array[num3] + num5);
		}
		return array;
	}

	public static int[] SetExclusiveAlphaSlot(int slot, int value = 31)
	{
		if (slot < 0 || slot >= 6)
		{
			throw new ArgumentOutOfRangeException(nameof(slot));
		}
		int[] array = new int[6];
		array[slot] = ClampSlot(value);
		return array;
	}

	public static int ClampSlot(int value)
	{
		return Math.Clamp(value, 0, 31);
	}

	public static bool IsValidPackedSix5Bit(uint value)
	{
		return value >> 30 == 0;
	}

	public static int GetSlotValue(uint packed, int slot)
	{
		if (slot < 0 || slot >= 6)
		{
			throw new ArgumentOutOfRangeException(nameof(slot), TextCatalog.F($"Slot invalide : {slot}. Attendu 0..{5}."));
		}
		return (int)((packed >> slot * 5) & 0x1F);
	}

	public static uint SetSlotValue(uint packed, int slot, int value)
	{
		if (slot < 0 || slot >= 6)
		{
			throw new ArgumentOutOfRangeException(nameof(slot), TextCatalog.F($"Slot invalide : {slot}. Attendu 0..{5}."));
		}
		int num = slot * 5;
		uint num2 = packed & (uint)(~(31 << num));
		return num2 | (uint)(ClampSlot(value) << num);
	}

	public static string FormatPacked(uint value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}
}
