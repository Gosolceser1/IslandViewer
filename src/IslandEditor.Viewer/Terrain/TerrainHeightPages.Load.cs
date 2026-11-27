using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

public sealed partial class TerrainHeightPages
{
	/// <summary>
	/// Decodes every height page of the island. <c>null</c> (with a reason in
	/// <paramref name="status"/>) means no page is usable, in which case the caller keeps the coarse
	/// height field for the whole island.
	/// </summary>
	public static TerrainHeightPages? Load(GameIsland island, IGameDataSource source, GameProfile profile, TerrainHeader header, out string status)
	{
		int pageSize = header.PageSize;
		int border = header.HeightPageBorderTexels;
		float unit = header.UnitScale;
		if (pageSize <= 0 || border < 0 || unit <= 0f)
		{
			status = string.Create(CultureInfo.InvariantCulture, $"rd3d Terrain/PageSize {pageSize}, Terrain/HeightPageBorderTexels {border}, Terrain/UnitScale {unit}");
			return null;
		}
		int expected = pageSize + 2 * border;

		List<Page> pages = new();
		List<string> errors = new();
		// Read + inflate + FileDB parse + decode are independent per page, so they run in parallel into
		// slots in the same (level, y, x) order; the loop below then consumes the slots serially, so the
		// page list and the error list are exactly what the one-thread loop produced.
		GameIslandPage[] ordered = island.Heights.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X).ToArray();
		HeightPageTerrain?[] decodedPages = new HeightPageTerrain?[ordered.Length];
		string?[] decodeErrors = new string?[ordered.Length];
		System.Threading.Tasks.Parallel.For(0, ordered.Length, index =>
		{
			GameIslandPage page = ordered[index];
			if (header.TintPageWorld(page.Level) <= 0f || header.HeightPageTexelWorld(page.Level) <= 0f)
			{
				return;
			}
			try
			{
				HeightPage decoded = HeightPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
				FileDbDocument document = FileDbDocument.Read(decoded.Document, profile.FileDb, page.Path);
				decodedPages[index] = HeightPageTerrainDecoder.Decode(document, page.Path);
			}
			catch (Exception ex)
			{
				decodeErrors[index] = $"{page.Path} ({ex.Message})";
			}
		});
		for (int index = 0; index < ordered.Length; index++)
		{
			GameIslandPage page = ordered[index];
			float span = header.TintPageWorld(page.Level);
			float spacing = header.HeightPageTexelWorld(page.Level);
			if (span <= 0f || spacing <= 0f)
			{
				errors.Add(string.Create(CultureInfo.InvariantCulture, $"{page.Path} (rd3d gives span {span} WS, texel {spacing} WS at level {page.Level})"));
				continue;
			}
			if (decodeErrors[index] is { } decodeError)
			{
				errors.Add(decodeError);
				continue;
			}
			HeightPageTerrain terrain = decodedPages[index]!;
			if (terrain.Width != expected || terrain.Height != expected)
			{
				errors.Add(string.Create(CultureInfo.InvariantCulture, $"{page.Path} (finest grid {terrain.Width}x{terrain.Height}, rd3d PageSize {pageSize} + 2*HeightPageBorderTexels {border} = {expected})"));
				continue;
			}
			if (terrain.LevelCount == 0 || terrain.Downsampled.Length != terrain.DownsampledWidth * terrain.DownsampledHeight)
			{
				errors.Add(string.Create(CultureInfo.InvariantCulture, $"{page.Path} (coarse grid {terrain.DownsampledWidth}x{terrain.DownsampledHeight} holds {terrain.Downsampled.Length:N0} sample(s), {terrain.LevelCount} delta band(s))"));
				continue;
			}
			ByteGrid[] bands = new ByteGrid[terrain.Levels.Count];
			bool usable = true;
			for (int i = 0; i < bands.Length; i++)
			{
				HeightPageLevel level = terrain.Levels[i];
				if (level.Width <= 0 || level.Height <= 0 || level.Data.Length != level.Width * level.Height)
				{
					errors.Add(string.Create(CultureInfo.InvariantCulture, $"{page.Path} (delta band {i} declares {level.Width}x{level.Height} but stores {level.Data.Length:N0} byte(s))"));
					usable = false;
					break;
				}
				bands[i] = new ByteGrid(level.Data, level.Width, level.Height, level.Centre, level.Step);
			}
			if (!usable)
			{
				continue;
			}
			pages.Add(new Page
			{
				Level = page.Level,
				X = page.X,
				Y = page.Y,
				OriginX = page.X * span,
				OriginZ = page.Y * span,
				Spacing = spacing,
				Border = border,
				Width = terrain.Width,
				Height = terrain.Height,
				Base = new WordGrid(terrain.Downsampled, terrain.DownsampledWidth, terrain.DownsampledHeight),
				Bands = bands,
				BandScaleFactors = terrain.Levels.Select(l => l.ScaleFactor).ToArray(),
				BandQuantBits = terrain.Levels.Select(l => l.QuantBits).ToArray(),
			});
		}

		if (pages.Count == 0)
		{
			status = errors.Count == 0
				? $"{island.Heights.Count} height page(s), none decoded"
				: $"{island.Heights.Count} height page(s), none decoded: {string.Join("; ", errors)}";
			return null;
		}

		int[] levels = pages.Select(page => page.Level).Distinct().Order().ToArray();
		float[] spans = levels.Select(header.TintPageWorld).ToArray();
		int[] perLevel = levels.Select(level => pages.Count(page => page.Level == level)).ToArray();

		// Which cells of the rd3d page grid have no page. The grid is
		// GridWidth / (PageSize · 2^level) cells per axis (docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md §7), re-derived from this
		// island's own GridWidth so the report names real cells instead of asserting a count.
		HashSet<(int Level, int X, int Y)> shipped = pages.Select(page => (page.Level, page.X, page.Y)).ToHashSet();
		List<string> missing = new();
		int missingCount = 0;
		foreach (int level in levels)
		{
			long cells = (long)pageSize << level;
			if (header.GridWidth <= 0 || header.GridHeight <= 0)
			{
				continue;
			}
			int cellsX = (int)((header.GridWidth + cells - 1) / cells);
			int cellsZ = (int)((header.GridHeight + cells - 1) / cells);
			for (int y = 0; y < cellsZ; y++)
			{
				for (int x = 0; x < cellsX; x++)
				{
					if (shipped.Contains((level, x, y)))
					{
						continue;
					}
					missingCount++;
					missing.Add($"{island.PageFolder}normalmaps/{level}/{x}x{y}.ctt");
				}
			}
		}
		status = errors.Count == 0
			? $"{pages.Count} page(s) decoded"
			: $"{pages.Count} page(s) decoded, {errors.Count} rejected: {string.Join("; ", errors)}";
		return new TerrainHeightPages(pages, levels, spans, perLevel, missing, missingCount, errors);
	}
}
