namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800: which tint page level a terrain node of level L samples, as the page lookup <c>sub_141dcfe00</c> picks it
/// for the tint page set (island +0x5a0, configured by <c>sub_14f9930f0</c> -> <c>sub_141dceec0</c>: +0x48 GridWidth,
/// +0x4c GridHeight, +0x50 NodeSize, +0x5c TintPageSize).
/// <list type="number">
/// <item>Level widths (<c>sub_141dceec0</c>): w0 = GridWidth / TintPageSize, then w(i+1) = w(i) &lt;= 1 ? 0 : (w(i) + 1) &gt;&gt; 1
/// until 0 (24, 12, 6, 3, 2, 1 on a 384 WS island).</item>
/// <item>Need (<c>sub_141dcfe00</c>): n = max(GridWidth, GridHeight) / NodeSize, need = ((1 &lt;&lt; L) + n - 1) &gt;&gt; L.</item>
/// <item>The first level i with w(i) &lt;= need is requested; an absent page moves the walk to the next coarser level, and
/// with no level left the set's base texture serves the node (<c>sub_141dcf890</c>).</item>
/// </list>
/// </summary>
public static class EngineTintPageLevel
{
	/// <summary>The page grid width of every tint level, finest first.</summary>
	public static int[] LevelWidths(int gridWidth, int tintPageSize)
	{
		List<int> widths = [];
		if (tintPageSize <= 0)
		{
			return [];
		}
		for (int width = gridWidth / tintPageSize; width > 0; width = width <= 1 ? 0 : (width + 1) >> 1)
		{
			widths.Add(width);
		}
		return [.. widths];
	}

	/// <summary>The tint page level the lookup requests first for a node of <paramref name="nodeLevel"/>; -1 when none qualifies.</summary>
	public static int ForNode(int nodeLevel, int gridWidth, int gridHeight, int nodeSize, int tintPageSize)
	{
		if (nodeSize <= 0 || nodeLevel < 0 || nodeLevel > 30)
		{
			return -1;
		}
		int nodesAcross = Math.Max(gridWidth, gridHeight) / nodeSize;
		long need = ((1L << nodeLevel) + nodesAcross - 1) >> nodeLevel;
		int[] widths = LevelWidths(gridWidth, tintPageSize);
		for (int level = 0; level < widths.Length; level++)
		{
			if (widths[level] <= need)
			{
				return level;
			}
		}
		return -1;
	}
}
