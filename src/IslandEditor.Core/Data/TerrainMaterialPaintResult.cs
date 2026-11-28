using System;
using System.Collections.Generic;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Terrain;

public sealed class TerrainMaterialPaintResult
{
	public int CellsVisited { get; set; }

	public int CellsChanged { get; set; }

	public int BlocksChanged { get; set; }

	public RectI? AffectedBounds { get; set; }

	public HashSet<int> AffectedMaterialIds { get; } = new HashSet<int>();

	public List<string> Messages { get; } = new List<string>();

	public bool HasChanges => CellsChanged > 0 || BlocksChanged > 0;

	internal void AddStoredChanges(TerrainMaterialMap map, uint[] idsBefore, uint[] alphasBefore, RectI? changed)
	{
		if (!changed.HasValue)
		{
			return;
		}
		RectI valueOrDefault = changed.GetValueOrDefault();
		HashSet<int> hashSet = new HashSet<int>();
		int num = int.MaxValue;
		int num2 = int.MaxValue;
		int num3 = int.MinValue;
		int num4 = int.MinValue;
		for (int i = valueOrDefault.Top; i <= valueOrDefault.Bottom; i++)
		{
			for (int j = valueOrDefault.Left; j <= valueOrDefault.Right; j++)
			{
				int num5 = i / map.MaterialIdBlockSize * map.BlockWidth + j / map.MaterialIdBlockSize;
				int num6 = i * map.Width + j;
				bool flag = idsBefore[num5] != map.PackedMaterialIds[num5];
				if (flag || alphasBefore[num6] != map.PackedMaterialAlphas[num6])
				{
					CellsChanged++;
					if (flag)
					{
						hashSet.Add(num5);
					}
					int num7 = Math.Min(num, j);
					int num8 = Math.Min(num2, i);
					int num9 = Math.Max(num3, j + 1);
					num4 = Math.Max(num4, i + 1);
					num3 = num9;
					num2 = num8;
					num = num7;
				}
			}
		}
		BlocksChanged += hashSet.Count;
		if (num <= num3)
		{
			Merge(new TerrainMaterialPaintResult
			{
				AffectedBounds = new RectI(num, num2, num3, num4)
			});
		}
	}

	public void Merge(TerrainMaterialPaintResult other)
	{
		ArgumentNullException.ThrowIfNull(other, nameof(other));
		CellsVisited += other.CellsVisited;
		CellsChanged += other.CellsChanged;
		BlocksChanged += other.BlocksChanged;
		foreach (int affectedMaterialId in other.AffectedMaterialIds)
		{
			AffectedMaterialIds.Add(affectedMaterialId);
		}
		Messages.AddRange(other.Messages);
		if (other.AffectedBounds.HasValue)
		{
			if (!AffectedBounds.HasValue)
			{
				AffectedBounds = other.AffectedBounds;
				return;
			}
			RectI value = AffectedBounds.Value;
			RectI value2 = other.AffectedBounds.Value;
			AffectedBounds = new RectI(Math.Min(value.Left, value2.Left), Math.Min(value.Top, value2.Top), Math.Max(value.Right, value2.Right), Math.Max(value.Bottom, value2.Bottom));
		}
	}
}
