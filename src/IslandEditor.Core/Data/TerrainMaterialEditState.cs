using System;
using System.Collections.Generic;
using System.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Terrain;

public sealed class TerrainMaterialEditState
{
	public int TotalPaintOperations { get; set; }

	public int TotalCellsChanged { get; set; }

	public int TotalBlocksChanged { get; set; }

	public RectI? AffectedBounds { get; set; }

	public HashSet<int> MaterialIdsTouched { get; } = new HashSet<int>();

	public List<string> RecentOperations { get; } = new List<string>();

	public bool HasEdits => TotalPaintOperations > 0 && (TotalCellsChanged > 0 || TotalBlocksChanged > 0);

	public void AddGeneratedOperation(TerrainMaterialPaintResult result, string operationLabel)
	{
		ArgumentNullException.ThrowIfNull(result, nameof(result));
		if (!result.HasChanges)
		{
			return;
		}
		TotalPaintOperations++;
		TotalCellsChanged += result.CellsChanged;
		TotalBlocksChanged += result.BlocksChanged;
		foreach (int affectedMaterialId in result.AffectedMaterialIds)
		{
			MaterialIdsTouched.Add(affectedMaterialId);
		}
		if (result.AffectedBounds.HasValue)
		{
			if (!AffectedBounds.HasValue)
			{
				AffectedBounds = result.AffectedBounds;
			}
			else
			{
				RectI value = AffectedBounds.Value;
				RectI value2 = result.AffectedBounds.Value;
				AffectedBounds = new RectI(Math.Min(value.Left, value2.Left), Math.Min(value.Top, value2.Top), Math.Max(value.Right, value2.Right), Math.Max(value.Bottom, value2.Bottom));
			}
		}
		RecentOperations.Add(TextCatalog.F($"{operationLabel} cellules={result.CellsChanged} blocs={result.BlocksChanged}"));
		foreach (string item in result.Messages.Take(3))
		{
			RecentOperations.Add("  " + item);
		}
		while (RecentOperations.Count > 50)
		{
			RecentOperations.RemoveAt(0);
		}
	}
}
