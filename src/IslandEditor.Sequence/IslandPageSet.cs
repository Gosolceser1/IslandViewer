using IslandEditor.Core.Terrain;

namespace IslandEditor.Sequence;

/// <summary>
/// One LOD page set: the coordinates the <c>rd3d.data</c> flags declare and the pages the live index
/// actually holds. The two are kept separate because shipped islands contain empty page slots (B9):
/// the declared set is a subset of the index set, never an equality.
/// </summary>
public sealed class IslandPageSet
{
	public IslandPageSet(IEnumerable<TerrainPageKey> declared, IEnumerable<GameIslandPage> pages)
	{
		Declared = declared
			.OrderBy(key => key.Lod)
			.ThenBy(key => key.Y)
			.ThenBy(key => key.X)
			.ToArray();
		Pages = pages
			.OrderBy(page => page.Level)
			.ThenBy(page => page.Y)
			.ThenBy(page => page.X)
			.ToArray();
	}

	/// <summary>Page coordinates whose flag is set in the island document.</summary>
	public IReadOnlyList<TerrainPageKey> Declared { get; }

	/// <summary>Pages the live index actually holds, with their archive location.</summary>
	public IReadOnlyList<GameIslandPage> Pages { get; }

	public GameIslandPage? Find(int lod, int x, int y)
	{
		return Pages.FirstOrDefault(page => page.Level == lod && page.X == x && page.Y == y);
	}
}
