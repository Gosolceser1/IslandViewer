using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The island tint atlas: every tint page the built geometry actually covers is decoded (DDS
/// BC1/BC3/BC4/BC5) and composited into one RGBA texture covering the finest LOD's page grid. The
/// shader samples it by island XZ and multiplies the albedo, as <c>terrain.fxh</c> does. A missing
/// page leaves its area at the exact multiplicative identity and is reported.
///
/// <para><b>Two page grids, not one.</b> A tint page <c>(level, x, y)</c> is not the same page as
/// the mesh page with the same key: the tint/height page grid is
/// <c>GridWidth / (PageSize · 2^level)</c> cells per axis, which the shipped
/// <c>Terrain/TintMapLevels/Flags</c> bitmap declares for every installed island, while a mesh page
/// groups <c>NodesPerMeshCluster</c> terrain nodes of <c>NodeSizeWS(level)</c> and is therefore
/// <c>NodesPerMeshCluster · NodeSizeWS / (PageSize · UnitScale)</c> times wider — 2× on all 301
/// installed islands. So a page is placed by <b>its own</b> world rectangle
/// (<see cref="TerrainMesh.TintSpanByLevel"/>), never by the mesh page's span or origin; using the
/// mesh span would stretch one tint page over the area of four and skip the other three.</para>
///
/// <para><b>Coverage is tracked on the finest <i>shipped</i> page grid, not on the atlas's grid.</b>
/// The atlas may have to use a coarser level than the island's finest (a 768 WS island's level 0 is
/// 24576², over the D3D12 16384 edge, so its atlas is built at level 1). A level-0 page is then
/// half the width of one atlas page: it covers a quarter of one atlas cell. Marking that whole cell
/// as covered claimed ground the page never touched — the level-1 page that would have filled the
/// other three quarters was skipped, and what was neither drawn nor replaced kept the fill. On
/// <c>moderate_c_01</c> that left 1613 of 2189 level-0 pages and every level-1..6 page undrawn, and
/// the island's ground past 384 WS was untinted with a straight axis-aligned edge. The lattice below
/// is the finest shipped span, each page marks exactly the cells it covers, and a coarse page is
/// clipped per cell to the ground no finer page filled ("finer wins").</para>
///
/// <para><b>The identity is carried in alpha.</b> The encode is
/// <c>pow(2 · Y, 2.2)</c> with <c>Y = green/255</c> (shipped <c>functions_terrain.fxh</c>
/// UncompressTintColor), so the multiplicative identity is <c>Y = 0.5</c> exactly — and 8-bit UNORM
/// cannot represent it: 128/255 decodes to 1.0087, 127/255 to 0.9913. Texels no page covers
/// therefore carry <c>alpha = 0</c>, and the shader uses the exact identity there instead of decoding
/// a value that is 0.9 % off. Drawn texels carry <c>alpha = 255</c>.</para>
/// </summary>
public sealed class TintAtlas
{
	public int Width;
	public int Height;
	public byte[] Rgba = [];
	public int PagesLoaded;
	public int PagesMissing;
	/// <summary>Shipped pages actually composited (a page a finer level fully covers is resolved, not drawn).</summary>
	public int PagesDrawn;
	public Vector3 Mean;

	/// <summary>
	/// Bilinear sample of the encoded tint plus whether a page covers the texel (the atlas's alpha,
	/// which is the exact identity signal — see the class note). <paramref name="covered"/> is false
	/// when nothing was drawn here; the caller then uses 1, not the 8-bit neutral.
	/// </summary>
	public Vector3 Sample(float u, float v, out bool covered)
	{
		if (Width <= 0 || Height <= 0)
		{
			covered = false;
			return Vector3.One;
		}
		float x = Math.Clamp(u, 0f, 1f) * Width - 0.5f;
		float y = Math.Clamp(v, 0f, 1f) * Height - 0.5f;
		int x0 = (int)MathF.Floor(x);
		int y0 = (int)MathF.Floor(y);
		float tx = x - x0;
		float ty = y - y0;
		int x1 = Math.Clamp(x0 + 1, 0, Width - 1);
		int y1 = Math.Clamp(y0 + 1, 0, Height - 1);
		x0 = Math.Clamp(x0, 0, Width - 1);
		y0 = Math.Clamp(y0, 0, Height - 1);
		Vector3 c00 = Texel(x0, y0);
		Vector3 c10 = Texel(x1, y0);
		Vector3 c01 = Texel(x0, y1);
		Vector3 c11 = Texel(x1, y1);
		float a00 = Rgba[(y0 * Width + x0) * 4 + 3] / 255f;
		float a10 = Rgba[(y0 * Width + x1) * 4 + 3] / 255f;
		float a01 = Rgba[(y1 * Width + x0) * 4 + 3] / 255f;
		float a11 = Rgba[(y1 * Width + x1) * 4 + 3] / 255f;
		float top = a00 + (a10 - a00) * tx;
		float bottom = a01 + (a11 - a01) * tx;
		covered = top + (bottom - top) * ty >= 0.5f;
		return Vector3.Lerp(Vector3.Lerp(c00, c10, tx), Vector3.Lerp(c01, c11, tx), ty);
	}

	public Vector3 Sample(float u, float v) => Sample(u, v, out _);

	private Vector3 Texel(int x, int y)
	{
		int at = (y * Width + x) * 4;
		return new Vector3(Rgba[at] / 255f, Rgba[at + 1] / 255f, Rgba[at + 2] / 255f);
	}

	/// <summary>
	/// The tint page levels present in the index (<c>tintmaps/&lt;level&gt;/&lt;x&gt;x&lt;z&gt;.dds</c>),
	/// ascending. Empty when the source enumerates no tint page, in which case the caller falls back to
	/// the span ladder the rd3d document declares.
	/// </summary>
	/// <summary>The tint levels this island ships (<c>tintmaps/&lt;level&gt;/</c> in the index), ascending.</summary>
	public static int[] ShippedLevels(IGameDataSource source, string pageFolder) => TintLevelsInIndex(source, pageFolder);

	private static int[] TintLevelsInIndex(IGameDataSource source, string pageFolder)
	{
		string prefix = pageFolder + "tintmaps/";
		HashSet<int> levels = new();
		foreach (string path in source.Paths)
		{
			if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			int slash = path.IndexOf('/', prefix.Length);
			if (slash <= prefix.Length)
			{
				continue;
			}
			if (int.TryParse(path.AsSpan(prefix.Length, slash - prefix.Length), out int level) && level >= 0)
			{
				levels.Add(level);
			}
		}
		int[] result = new int[levels.Count];
		levels.CopyTo(result);
		Array.Sort(result);
		return result;
	}

	/// <summary>The tint page level this atlas serves (its finest drawn level); coarser levels fill only its gaps.</summary>
	public int Level = -1;

	/// <summary>Texels filled from the page set's base texture (<see cref="TerrainIslandRasters.TintBase"/>) where no page level covers.</summary>
	public long BaseFilledTexels;

	/// <summary>
	/// Builds the island tint atlas. With <paramref name="atlasLevel"/> null it is the finest shipped level that fits one
	/// texture (finer pages clipped into it). With a level it is that level's atlas as <c>sub_141dcfe00</c> serves a node mapped
	/// to it: that level's pages, then each coarser level only where the finer ones ship no page (the lookup walks the
	/// levels upward when a page is absent), then <paramref name="baseTexture"/> where no level covers (the set's +0xd0
	/// fallback, <c>sub_141dcf890</c>).
	/// </summary>
	public static TintAtlas? Build(GameIsland island, IGameDataSource source, TerrainMesh mesh, int maxTextureEdge, int? atlasLevel = null, DdsImage? baseTexture = null)
	{
		if (mesh.UsedPages.Count == 0)
		{
			return null;
		}
		if (mesh.TintPageSize <= 0)
		{
			Console.WriteLine("NOT FOUND  Terrain/TintPageSize (tint pass skipped)");
			return null;
		}
		if (mesh.FinestPageSpan <= 0f || mesh.CellsX <= 0 || mesh.CellsZ <= 0)
		{
			Console.WriteLine("NOT FOUND  rd3d mesh page span (tint pass skipped)");
			return null;
		}
		int maxTintLevel = mesh.TintSpanByLevel
			.Where(pair => pair.Value > 0f)
			.Select(pair => pair.Key)
			.DefaultIfEmpty(-1)
			.Max();
		if (maxTintLevel < 0)
		{
			Console.WriteLine("NOT FOUND  Terrain/PageSize (the tint page grid cannot be derived; tint pass skipped)");
			return null;
		}

		// The tint ladder THIS island actually ships, read from the live index. Requesting a level the
		// island never ships printed three NOT FOUND tint pages per run (levels 4/5/6) while level 2
		// existed for the same ground. Selecting the nearest shipped level is what the streaming ladder
		// does for mesh pages, so the tint follows the same rule.
		int[] shippedTintLevels = TintLevelsInIndex(source, island.PageFolder);
		if (shippedTintLevels.Length > 0)
		{
			string meshLevels = string.Join("/", mesh.UsedPages.Select(page => page.Level).Distinct().Order());
			Console.WriteLine($"tint     tint levels in the index: {string.Join("/", shippedTintLevels)}  (mesh levels in use: {meshLevels})");
		}

		int sourceSize = mesh.TintPageSize;
		float atlasWorldX = mesh.CellsX * mesh.FinestPageSpan;
		float atlasWorldZ = mesh.CellsZ * mesh.FinestPageSpan;
		// Size the atlas from the TINT page grid, not the mesh page grid. The tint ladder is twice as
		// fine as the mesh ladder (a tint page is PageSize*2^level*unit WS, a mesh page is
		// NodesPerMeshCluster*NodeSizeWS), and this island ships LOD 0 tint pages. Using the mesh grid
		// made one 512 page cover the whole island (4 texels/WS), which is the blocky ground colour the
		// engine never shows. The atlas now uses the finest shipped tint level's page grid.
		// The finest shipped level that fits ONE D3D12 texture. This is a hardware limit, not a
		// viewer LOD: 768 WS at level 0 is 24576^2, above the 16384 max 2D texture edge. The engine
		// streams level 0 per node; the whole-island atlas cannot, so it uses the finest shipped
		// level that fits and still draws every shipped page at its own world rectangle.
		int finestTint = shippedTintLevels.Length > 0 ? shippedTintLevels[0] : maxTintLevel;
		if (atlasLevel is { } forcedLevel)
		{
			finestTint = forcedLevel;
			shippedTintLevels = [.. shippedTintLevels.Where(level => level >= forcedLevel)];
		}
		else if (shippedTintLevels.Length > 0 && maxTextureEdge > 0)
		{
			finestTint = shippedTintLevels[^1];
			foreach (int level in shippedTintLevels)
			{
				float candidateSpan = mesh.TintSpanByLevel.GetValueOrDefault(level);
				if (candidateSpan <= 0f)
				{
					continue;
				}
				int candidatePages = Math.Max(
					(int)MathF.Ceiling(atlasWorldX / candidateSpan),
					(int)MathF.Ceiling(atlasWorldZ / candidateSpan));
				if (candidatePages * sourceSize <= maxTextureEdge)
				{
					finestTint = level;
					break;
				}
			}
		}
		float finestTintSpan = mesh.TintSpanByLevel.GetValueOrDefault(finestTint);
		if (finestTintSpan <= 0f)
		{
			Console.WriteLine($"NOT FOUND  tint LOD {finestTint} page span (tint pass skipped)");
			return null;
		}
		int atlasPagesX = Math.Max(1, (int)MathF.Ceiling(atlasWorldX / finestTintSpan));
		int atlasPagesZ = Math.Max(1, (int)MathF.Ceiling(atlasWorldZ / finestTintSpan));
		if (atlasLevel != null && maxTextureEdge > 0 && Math.Max(atlasPagesX, atlasPagesZ) * mesh.TintPageSize > maxTextureEdge)
		{
			Log.NotFound("NF-TINT", "tint.level." + atlasLevel, $"tint     level {atlasLevel}: {atlasPagesX}x{atlasPagesZ} pages of {mesh.TintPageSize} exceed the D3D12 {maxTextureEdge} texture edge; its nodes use the default atlas");
			return null;
		}
		Console.WriteLine(
			$"tint     whole-island atlas uses the finest shipped level {finestTint} ({finestTintSpan:0.#} WS/page, " +
			$"{atlasPagesX}x{atlasPagesZ} pages = {atlasPagesX * sourceSize}x{atlasPagesZ * sourceSize}) that fits the D3D12 {maxTextureEdge} max 2D texture edge; " +
			"the engine streams the finer pages per node, and every shipped page is still drawn at its own world rectangle");
		int tileSize = sourceSize;
		System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
		TintAtlas atlas = CreateNeutralAtlas(atlasPagesX * tileSize, atlasPagesZ * tileSize);
		atlas.Level = finestTint;
		long fillMs = clock.ElapsedMilliseconds;
		long readMs = 0;
		long drawMs = 0;
		int workerCount = 0;
		int drawnPages = 0;
		Dictionary<int, int[]> perLevel = new();
		List<string> missingSamples = new();

		HashSet<string> loadedPages = new(StringComparer.OrdinalIgnoreCase);
		HashSet<int> tintLevels = new();

		// Finest level first, then coarser levels only where the finer one ships no page. Drawing
		// every coarse page across the whole atlas is what made a 384 WS island spend 28 s here: a
		// level-5 page covers 512 WS, i.e. the whole 12288^2 atlas, and five levels of that is ~1.2
		// billion destination texels, most of them immediately overwritten. The coverage mask keeps
		// the "finer wins" result and draws only the gaps.
		//
		// The mask's cell is the FINEST SHIPPED page, which may be finer than the atlas's page: a
		// 768 WS island ships level 0 (16 WS) but its atlas is built at level 1 (32 WS). Sizing the
		// mask by the atlas's page made one level-0 page claim four times the ground it covers, so
		// the level-1 pages that would have filled the rest were skipped and that ground kept the
		// fill — straight axis-aligned edges across the island. The lattice below is
		// `Cells` = atlasWorld / finestShippedSpan, a page marks exactly the cells it covers, and a
		// coarse page is clipped per cell to the ground no finer page filled.
		(float latticeSpan, int latticeLevel, int cellsX, int cellsZ, bool clipped, bool[,] covered, int[] drawLevels) = CreateTintLattice(
			shippedTintLevels, finestTint, finestTintSpan, mesh, atlasWorldX, atlasWorldZ, maxTintLevel);
		foreach (int level in drawLevels)
		{
			float span = mesh.TintSpanByLevel.GetValueOrDefault(level);
			if (span <= 0f)
			{
				continue;
			}
			tintLevels.Add(level);
			int cellsPerPage = Math.Max(1, (int)MathF.Round(span / latticeSpan));
			int pagesX = (int)MathF.Ceiling(atlasWorldX / span);
			int pagesZ = (int)MathF.Ceiling(atlasWorldZ / span);
			// Only the pages the built geometry reaches can be rasterised: the atlas is sampled per
			// vertex and only drawn triangles read it, so pages outside the built bounds cannot
			// contribute a visible texel.
			int minPageX = Math.Clamp((int)MathF.Floor(mesh.Min.X / span), 0, Math.Max(0, pagesX - 1));
			int maxPageX = Math.Clamp((int)MathF.Floor(mesh.Max.X / span), 0, Math.Max(0, pagesX - 1));
			int minPageZ = Math.Clamp((int)MathF.Floor(mesh.Min.Z / span), 0, Math.Max(0, pagesZ - 1));
			int maxPageZ = Math.Clamp((int)MathF.Floor(mesh.Max.Z / span), 0, Math.Max(0, pagesZ - 1));
			List<(int X, int Z, int CellX0, int CellZ0, int CellX1, int CellZ1, byte[] Bytes)> pages = new();
			long readStart = clock.ElapsedMilliseconds;
			for (int pageZ = minPageZ; pageZ <= maxPageZ; pageZ++)
			{
				for (int pageX = minPageX; pageX <= maxPageX; pageX++)
				{
					string path = island.PageFolder + $"tintmaps/{level}/{pageX}x{pageZ}.dds";
					// The viewer enumerates every page of the mesh rectangle (not a declared per-page list), so a page that is
					// not in the archive is an expected-maybe-absent probe, not a failed engine request (GameDataProbe).
					if (!source.Probe(path))
					{
						atlas.PagesMissing++;
						int[] missStats = LevelStats(perLevel, level);
						missStats[2]++;
						if (missingSamples.Count < 5)
						{
							missingSamples.Add(path);
						}
						continue;
					}
					LevelStats(perLevel, level)[0]++;
					// The page exists. Count it as resolved even when a finer level already covers its
					// area, so "loaded == shipped" stays checkable; only the draw is skipped.
					loadedPages.Add($"{level}/{pageX}x{pageZ}");
					// The lattice cells this page's own world rectangle occupies.
					int cellX0 = pageX * cellsPerPage;
					int cellZ0 = pageZ * cellsPerPage;
					int cellX1 = Math.Min(cellX0 + cellsPerPage, cellsX);
					int cellZ1 = Math.Min(cellZ0 + cellsPerPage, cellsZ);
					if (cellX0 >= cellsX || cellZ0 >= cellsZ || cellX1 <= cellX0 || cellZ1 <= cellZ0)
					{
						// A shipped page whose rectangle lies outside the built atlas world. It cannot
						// be drawn and nothing is substituted for it.
						LevelStats(perLevel, level)[3]++;
						continue;
					}
					// Skip a page whose whole area a finer level already covers.
					bool allCovered = true;
					for (int bz = cellZ0; bz < cellZ1 && allCovered; bz++)
					{
						for (int bx = cellX0; bx < cellX1; bx++)
						{
							if (!covered[bx, bz])
							{
								allCovered = false;
								break;
							}
						}
					}
					if (allCovered)
					{
						continue;
					}
					pages.Add((pageX, pageZ, cellX0, cellZ0, cellX1, cellZ1, source.Read(path)));
				}
			}
			readMs += clock.ElapsedMilliseconds - readStart;
			long drawStart = clock.ElapsedMilliseconds;
			// Decode + composite in parallel: pages within one level are disjoint rectangles, and the
			// level order is preserved because the next level starts only after this one finishes.
			// A 12288^2 atlas is 151 M destination texels; one thread took 10-15 s per island.
			System.Collections.Concurrent.ConcurrentDictionary<int, byte> workers = new();
			System.Threading.Tasks.Parallel.For(0, pages.Count, index =>
			{
				workers[Environment.CurrentManagedThreadId] = 0;
				var page = pages[index];
				DdsImage? image = DdsTexture.Decode(page.Bytes, out string error);
				if (image == null)
				{
					Interlocked.Increment(ref atlas.PagesMissing);
					lock (loadedPages)
					{
						if (atlas.PagesMissing <= 5)
						{
							Console.WriteLine($"NOT FOUND  tint {island.PageFolder}tintmaps/{level}/{page.X}x{page.Z}.dds: {error}");
						}
					}
					return;
				}
				lock (loadedPages)
				{
					loadedPages.Add($"{level}/{page.X}x{page.Z}");
				}
				Draw(atlas, image, page.X * span, page.Z * span, span, atlasWorldX, atlasWorldZ,
					clipped ? covered : null, latticeSpan);
			});
			// The pages of one level are disjoint, so marking after the level is the same as marking
			// per page and keeps the mask out of the parallel body.
			foreach (var page in pages)
			{
				for (int bz = page.CellZ0; bz < page.CellZ1; bz++)
				{
					for (int bx = page.CellX0; bx < page.CellX1; bx++)
					{
						covered[bx, bz] = true;
					}
				}
			}
			drawMs += clock.ElapsedMilliseconds - drawStart;
			workerCount = Math.Max(workerCount, workers.Count);
			drawnPages += pages.Count;
			LevelStats(perLevel, level)[1] += pages.Count;
		}
		if (perLevel.Count > 0)
		{
			Console.WriteLine("tint     per level: " + string.Join("  ", perLevel
				.OrderBy(pair => pair.Key)
				.Select(pair => $"L{pair.Key} found {pair.Value[0]} drawn {pair.Value[1]} missing {pair.Value[2]}" +
					(pair.Value[3] > 0 ? $" outside-atlas {pair.Value[3]}" : ""))));
		}
		// Coverage of the ground the mesh actually covers, on the lattice a shipped page lives on.
		// A cell no page covers is untinted (the exact identity), so this number is the honest answer
		// to "how much of the island's tint is shipped and drawn".
		int meshCells, tintedCells;
		{
			int meshCellX0 = Math.Clamp((int)MathF.Floor(mesh.Min.X / latticeSpan), 0, cellsX - 1);
			int meshCellX1 = Math.Clamp((int)MathF.Floor(mesh.Max.X / latticeSpan), 0, cellsX - 1);
			int meshCellZ0 = Math.Clamp((int)MathF.Floor(mesh.Min.Z / latticeSpan), 0, cellsZ - 1);
			int meshCellZ1 = Math.Clamp((int)MathF.Floor(mesh.Max.Z / latticeSpan), 0, cellsZ - 1);
			meshCells = 0;
			tintedCells = 0;
			for (int bz = meshCellZ0; bz <= meshCellZ1; bz++)
			{
				for (int bx = meshCellX0; bx <= meshCellX1; bx++)
				{
					meshCells++;
					if (covered[bx, bz])
					{
						tintedCells++;
					}
				}
			}
			Console.WriteLine(
				$"tint     coverage {tintedCells:N0}/{meshCells:N0} cell(s) of {latticeSpan:0.###} WS (tint LOD {latticeLevel}, the finest this island ships) " +
				$"over the mesh bounds carry a drawn page ({100.0 * tintedCells / Math.Max(1, meshCells):0.#}%); " +
				"the rest use the exact identity, because no level ships a page there");
		}
		if (atlas.PagesMissing > 0 && tintedCells == meshCells)
		{
			// Every cell under the mesh has a shipped page at some level: the absent ones are only rectangle corners the
			// viewer enumerated, not missing game data.
			Log.Info("tint.pages.absent", $"tint     {atlas.PagesMissing} page(s) of the mesh rectangle are absent in the archive (probes), but every mesh cell is covered by a shipped page of some level - nothing is missing");
		}
		else if (atlas.PagesMissing > 0)
		{
			Log.NotFound(
				"NF-TINT",
				"tint:pages",
				$"tint pages not shipped: {atlas.PagesMissing} page(s) of the {drawLevels.Length}-level grid are absent from the index; such an area keeps the coarser level where one ships and the exact identity where none does",
				"Warning",
				missingSamples.ToArray());
		}

		if (baseTexture != null)
		{
			atlas.BaseFilledTexels = FillFromBase(atlas, baseTexture);
			Console.WriteLine($"tint     level {finestTint} atlas: {atlas.BaseFilledTexels:N0} texel(s) no page level covers take the page set's base texture {baseTexture.Width}x{baseTexture.Height} (Terrain/TintMapLevels/BaseTextureData, sub_141dcf890 fallback)");
		}
		atlas.PagesLoaded = loadedPages.Count;
		atlas.PagesDrawn = drawnPages;
		if (atlas.PagesLoaded == 0)
		{
			Console.WriteLine("NOT FOUND  no tint page resolved for the used mesh pages (tint pass skipped)");
			return null;
		}
		long count = (long)atlas.Width * atlas.Height;
		long meanStart = clock.ElapsedMilliseconds;
		long sumR = 0, sumG = 0, sumB = 0;
		for (int i = 0; i < atlas.Rgba.Length; i += 4)
		{
			sumR += atlas.Rgba[i];
			sumG += atlas.Rgba[i + 1];
			sumB += atlas.Rgba[i + 2];
		}
		long meanMs = clock.ElapsedMilliseconds - meanStart;
		atlas.Mean = new Vector3(sumR / (float)count / 255f, sumG / (float)count / 255f, sumB / (float)count / 255f);
		Console.WriteLine($"tint     atlas {atlas.Width}x{atlas.Height}  {atlas.PagesLoaded} page(s) at tint LOD {string.Join("/", tintLevels.Order())}  {atlas.PagesMissing} page(s) missing  encoded mean ({atlas.Mean.X:0.###}, {atlas.Mean.Y:0.###}, {atlas.Mean.Z:0.###})  (128 = neutral, alpha 0 = no page, the exact identity)");
		Console.WriteLine($"timing   tint atlas: fill {fillMs} ms, read {readMs} ms, decode+draw {drawMs} ms, mean {meanMs} ms, total {clock.ElapsedMilliseconds} ms, {Environment.ProcessorCount} core(s), {workerCount} worker(s), {drawnPages} drawn page(s)");
		Log.StageEvent("tint.fill", fillMs);
		Log.StageEvent("tint.read", readMs);
		Log.StageEvent("tint.decode+draw", drawMs);
		Log.StageEvent("tint.mean", meanMs); // nested in tint.total; the footer shares are of wall time
		Log.StageEvent("tint.total", clock.ElapsedMilliseconds);
		int finestTintLevel = tintLevels.Min();
		float tintSpan = mesh.TintSpanByLevel.GetValueOrDefault(finestTintLevel);
		// The mesh page span that matters is the level the built geometry actually uses; comparing
		// the tint grid with a level no vertex uses printed a ratio that described nothing.
		float meshSpan = mesh.PageSpanByLevel.GetValueOrDefault(mesh.FinestLevel);
		Console.WriteLine($"tint     page grid  tint LOD {finestTintLevel} span {tintSpan:0.###} WS (PageSize*2^{finestTintLevel}*unit) vs mesh LOD {mesh.FinestLevel} page span {meshSpan:0.###} WS (NodesPerMeshCluster*NodeSizeWS)  ->  {meshSpan / tintSpan:0.##} tint page(s) per mesh page");
		return atlas;
	}

	/// <summary>Bilinear base-texture fill of every texel no page drew (alpha 0); the filled texels become covered.</summary>
	private static long FillFromBase(TintAtlas atlas, DdsImage baseTexture)
	{
		long filled = 0;
		for (int y = 0; y < atlas.Height; y++)
		{
			float v = ((y + 0.5f) / atlas.Height * baseTexture.Height) - 0.5f;
			int y0 = Math.Clamp((int)MathF.Floor(v), 0, baseTexture.Height - 1), y1 = Math.Min(y0 + 1, baseTexture.Height - 1);
			float ty = Math.Clamp(v - y0, 0f, 1f);
			for (int x = 0; x < atlas.Width; x++)
			{
				int at = ((y * atlas.Width) + x) * 4;
				if (atlas.Rgba[at + 3] != 0)
				{
					continue;
				}
				float u = ((x + 0.5f) / atlas.Width * baseTexture.Width) - 0.5f;
				int x0 = Math.Clamp((int)MathF.Floor(u), 0, baseTexture.Width - 1), x1 = Math.Min(x0 + 1, baseTexture.Width - 1);
				float tx = Math.Clamp(u - x0, 0f, 1f);
				for (int c = 0; c < 3; c++)
				{
					float top = Lerp(baseTexture.Rgba[(((y0 * baseTexture.Width) + x0) * 4) + c], baseTexture.Rgba[(((y0 * baseTexture.Width) + x1) * 4) + c], tx);
					float bottom = Lerp(baseTexture.Rgba[(((y1 * baseTexture.Width) + x0) * 4) + c], baseTexture.Rgba[(((y1 * baseTexture.Width) + x1) * 4) + c], tx);
					atlas.Rgba[at + c] = (byte)Math.Clamp(MathF.Round(Lerp(top, bottom, ty)), 0f, 255f);
				}
				atlas.Rgba[at + 3] = 255;
				filled++;
			}
		}
		return filled;

		static float Lerp(float a, float b, float t) => a + ((b - a) * t);
	}

	/// <summary>
	/// Builds the coverage lattice the tint pages are clipped against: the finest shipped page is the
	/// cell, a page marks exactly the cells it covers, and the levels are drawn finest first.
	/// </summary>
	private static (float Span, int LatticeLevel, int CellsX, int CellsZ, bool Clipped, bool[,] Covered, int[] DrawLevels) CreateTintLattice(
		int[] shippedTintLevels,
		int finestTint,
		float finestTintSpan,
		TerrainMesh mesh,
		float atlasWorldX,
		float atlasWorldZ,
		int maxTintLevel)
	{
		int latticeLevel = shippedTintLevels.Length > 0 ? shippedTintLevels[0] : finestTint;
		float latticeSpan = mesh.TintSpanByLevel.GetValueOrDefault(latticeLevel);
		if (latticeSpan <= 0f)
		{
			latticeLevel = finestTint;
			latticeSpan = finestTintSpan;
		}
		int cellsX = Math.Max(1, (int)MathF.Ceiling(atlasWorldX / latticeSpan));
		int cellsZ = Math.Max(1, (int)MathF.Ceiling(atlasWorldZ / latticeSpan));
		// No page is finer than the atlas's own level: nothing can be clipped, so the per-texel
		// keep-out test is skipped and the mask is only the "fully covered, skip" shortcut.
		bool clipped = latticeSpan < finestTintSpan - 1e-3f;
		bool[,] covered = new bool[cellsX, cellsZ];
		int[] drawLevels = shippedTintLevels.Length > 0
			? shippedTintLevels.OrderBy(level => level).ToArray()
			: Enumerable.Range(0, maxTintLevel + 1).OrderBy(level => level).ToArray();
		return (latticeSpan, latticeLevel, cellsX, cellsZ, clipped, covered, drawLevels);
	}

	/// <summary>
	/// Allocates the atlas and fills it with the encoded neutral: RGB 128, alpha 0 ("no page covers
	/// this texel"). 8-bit UNORM cannot store the identity (128/255 decodes to 1.0087), so the
	/// coverage bit carries it. One row is built and memcpy'd per row: a per-texel loop over a
	/// 12288^2 atlas is 151 M iterations.
	/// </summary>
	private static TintAtlas CreateNeutralAtlas(int width, int height)
	{
		TintAtlas atlas = new()
		{
			Width = width,
			Height = height,
		};
		atlas.Rgba = new byte[atlas.Width * atlas.Height * 4];
		byte[] neutralRow = new byte[atlas.Width * 4];
		for (int x = 0; x < atlas.Width; x++)
		{
			int at = x * 4;
			neutralRow[at] = 128;
			neutralRow[at + 1] = 128;
			neutralRow[at + 2] = 128;
			neutralRow[at + 3] = 0;
		}
		for (int y = 0; y < atlas.Height; y++)
		{
			Buffer.BlockCopy(neutralRow, 0, atlas.Rgba, y * neutralRow.Length, neutralRow.Length);
		}
		return atlas;
	}

	private static int[] LevelStats(Dictionary<int, int[]> perLevel, int level)
	{
		if (!perLevel.TryGetValue(level, out int[]? stats))
		{
			stats = new int[4];
			perLevel[level] = stats;
		}
		return stats;
	}

	/// <summary>
	/// Draws one tint page into the atlas at its own world rectangle
	/// <c>[originX, originX + span) × [originZ, originZ + span)</c>, resampled with the shipped
	/// bilinear filter. No page offset is added anywhere else: the page's origin is the only place
	/// the <c>(x,y)</c> key is interpreted.
	///
	/// <para><paramref name="keepOut"/> is the coverage lattice of a level finer than this page:
	/// every destination texel inside a cell that already holds a finer page is left untouched, so a
	/// coarse page fills only the ground nobody else fills. When no finer level exists it is null and
	/// the whole rectangle is written.</para>
	/// </summary>
	private static void Draw(
		TintAtlas atlas, DdsImage image, float originX, float originZ, float span,
		float atlasWorldX, float atlasWorldZ, bool[,]? keepOut, float cellSpan)
	{
		int destX0 = Math.Clamp((int)MathF.Round(originX / atlasWorldX * atlas.Width), 0, atlas.Width);
		int destX1 = Math.Clamp((int)MathF.Round((originX + span) / atlasWorldX * atlas.Width), 0, atlas.Width);
		int destZ0 = Math.Clamp((int)MathF.Round(originZ / atlasWorldZ * atlas.Height), 0, atlas.Height);
		int destZ1 = Math.Clamp((int)MathF.Round((originZ + span) / atlasWorldZ * atlas.Height), 0, atlas.Height);
		if (destX1 <= destX0 || destZ1 <= destZ0)
		{
			return;
		}
		int cellCountX = keepOut?.GetLength(0) ?? 0;
		int cellCountZ = keepOut?.GetLength(1) ?? 0;
		for (int destZ = destZ0; destZ < destZ1; destZ++)
		{
			float worldZ = (destZ + 0.5f) / atlas.Height * atlasWorldZ;
			float sy = (worldZ - originZ) / span * image.Height - 0.5f;
			int cellZ = keepOut == null ? 0 : Math.Clamp((int)(worldZ / cellSpan), 0, cellCountZ - 1);
			for (int destX = destX0; destX < destX1; destX++)
			{
				float worldX = (destX + 0.5f) / atlas.Width * atlasWorldX;
				if (keepOut != null && keepOut[Math.Clamp((int)(worldX / cellSpan), 0, cellCountX - 1), cellZ])
				{
					continue;
				}
				float sx = (worldX - originX) / span * image.Width - 0.5f;
				(byte r, byte g, byte b) = Bilinear(image, sx, sy);
				int at = (destZ * atlas.Width + destX) * 4;
				atlas.Rgba[at] = r;
				atlas.Rgba[at + 1] = g;
				atlas.Rgba[at + 2] = b;
				atlas.Rgba[at + 3] = 255;
			}
		}
	}

	private static (byte R, byte G, byte B) Bilinear(DdsImage image, float x, float y)
	{
		int x0 = (int)MathF.Floor(x);
		int y0 = (int)MathF.Floor(y);
		float tx = x - x0;
		float ty = y - y0;
		int x1 = Math.Clamp(x0 + 1, 0, image.Width - 1);
		int y1 = Math.Clamp(y0 + 1, 0, image.Height - 1);
		x0 = Math.Clamp(x0, 0, image.Width - 1);
		y0 = Math.Clamp(y0, 0, image.Height - 1);
		byte[] p = image.Rgba;
		int at00 = (y0 * image.Width + x0) * 4;
		int at10 = (y0 * image.Width + x1) * 4;
		int at01 = (y1 * image.Width + x0) * 4;
		int at11 = (y1 * image.Width + x1) * 4;
		return (
			Mix(p[at00], p[at10], p[at01], p[at11], tx, ty),
			Mix(p[at00 + 1], p[at10 + 1], p[at01 + 1], p[at11 + 1], tx, ty),
			Mix(p[at00 + 2], p[at10 + 2], p[at01 + 2], p[at11 + 2], tx, ty));
	}

	private static byte Mix(byte c00, byte c10, byte c01, byte c11, float tx, float ty)
	{
		float top = c00 + (c10 - c00) * tx;
		float bottom = c01 + (c11 - c01) * tx;
		return (byte)Math.Clamp((int)(top + (bottom - top) * ty + 0.5f), 0, 255);
	}
}