using System;

namespace IslandEditor.Core.Terrain;

public sealed class TerrainMaterialCell
{
	public int X { get; init; }

	public int Y { get; init; }

	public int[] MaterialIds { get; init; }

	public int[] AlphaWeights { get; init; }

	public int DominantSlot
	{
		get
		{
			int result = 0;
			int num = int.MinValue;
			for (int i = 0; i < AlphaWeights.Length; i++)
			{
				if (AlphaWeights[i] > num)
				{
					num = AlphaWeights[i];
					result = i;
				}
			}
			return result;
		}
	}

	public int DominantMaterialId => (MaterialIds.Length != 0) ? MaterialIds[Math.Clamp(DominantSlot, 0, MaterialIds.Length - 1)] : 0;

	public int DominantWeight => (AlphaWeights.Length != 0) ? AlphaWeights[Math.Clamp(DominantSlot, 0, AlphaWeights.Length - 1)] : 0;

	public TerrainMaterialCell()
	{
		MaterialIds = new int[6];
		AlphaWeights = new int[6];
	}

	internal TerrainMaterialCell(int x, int y, int[] ids, int[] alphas)
	{
		X = x;
		Y = y;
		MaterialIds = ids;
		AlphaWeights = alphas;
	}
}
