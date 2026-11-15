using System.Collections.Generic;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Models;

public sealed class GameplayBlockInfo
{
	public string Tag { get; set; } = string.Empty;

	public bool IsPresent { get; set; }

	public string RawBody { get; set; } = string.Empty;

	public int NoneCount { get; set; }

	public int PositionCount { get; set; }

	public int RectCount { get; set; }

	public int ValueCount { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public int BitCount { get; set; }

	public string Summary
	{
		get
		{
			if (!IsPresent)
			{
				return TextCatalog.T("absent");
			}
			List<string> list = new List<string>();
			if (Width > 0 || Height > 0)
			{
				list.Add($"size={Width}x{Height}");
			}
			if (ValueCount > 0)
			{
				list.Add($"values={ValueCount}");
			}
			if (NoneCount > 0)
			{
				list.Add($"none={NoneCount}");
			}
			if (PositionCount > 0)
			{
				list.Add($"positions={PositionCount}");
			}
			if (RectCount > 0)
			{
				list.Add($"rects={RectCount}");
			}
			if (BitCount > 0)
			{
				list.Add($"bits={BitCount}");
			}
			return (list.Count == 0) ? TextCatalog.T("present") : string.Join(", ", list);
		}
	}
}
