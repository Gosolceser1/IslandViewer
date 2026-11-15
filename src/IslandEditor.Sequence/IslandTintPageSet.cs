using IslandEditor.Core.Terrain;

namespace IslandEditor.Sequence;

/// <summary>
/// The tint page set: the coordinates the <c>Terrain/TintMapLevels</c> flags declare (B8) and the
/// <c>tintmaps/&lt;level&gt;/&lt;x&gt;x&lt;y&gt;.dds</c> pages the live index holds.
/// </summary>
public sealed class IslandTintPageSet
{
	public IslandTintPageSet(IEnumerable<TerrainPageKey> declared, IEnumerable<IslandTintPage> pages)
	{
		Declared = declared
			.OrderBy(key => key.Lod)
			.ThenBy(key => key.Y)
			.ThenBy(key => key.X)
			.ToArray();
		Pages = pages
			.OrderBy(page => page.Key.Lod)
			.ThenBy(page => page.Key.Y)
			.ThenBy(page => page.Key.X)
			.ToArray();
	}

	/// <summary>Page coordinates whose tint flag is set in the island document.</summary>
	public IReadOnlyList<TerrainPageKey> Declared { get; }

	/// <summary>Tint pages the live index actually holds.</summary>
	public IReadOnlyList<IslandTintPage> Pages { get; }

	public IslandTintPage? Find(int lod, int x, int y)
	{
		return Pages.FirstOrDefault(page => page.Key.Lod == lod && page.Key.X == x && page.Key.Y == y);
	}
}
