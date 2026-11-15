using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Proves, island by island, that the geometry math and the gamedata reading agree with the fields
/// the shipped <c>rd3d.data</c> / <c>gamedata.data</c> actually carry. One pass over every
/// <c>.a7m</c> in the index, no per-island process, no hardcoded island size.
///
/// <para><b>What it reads.</b> The scene comes from <see cref="IslandSceneLoader.Load"/>, i.e. the
/// same reader the viewer and the bake use, so the values checked here are the values that ship.
/// The audit adds only what that reader does not expose: the per-LOD grid
/// (<c>Terrain/Levels/None</c>), the declared page-grid dimensions
/// (<c>Terrain/Levels/None/HasMeshArray</c>, <c>…/AllNormalMapLevels/…/Flags</c>,
/// <c>…/TintMapLevels/…/Flags</c>), the coarse height map size (<c>Terrain/CoarseHeightMap</c>)
/// and the height map <c>gamedata</c> carries independently
/// (<c>GameSessionManager/TerrainManager</c>). Those are read from the same document, on purpose,
/// so the audit's expectations do not come from the loader it is checking.</para>
///
/// <para><b>The identities it checks</b> (each one is a formula the viewer relies on):</para>
/// <list type="number">
/// <item><c>GridWidth · UnitScale</c> = <c>LevelSizeX(L) · NodeSizeWS(L)</c> for every LOD L —
/// the world extent every page formula divides by.</item>
/// <item>Mesh page grid = <c>ceil(LevelSize(L) / NodesPerMeshCluster)</c>; every page the index
/// holds at L sits inside it, and every declared <c>HasMeshArray</c> cluster has a page.</item>
/// <item>Height and tint page grid = <c>GridWidth / (PageSize · 2^L)</c>; the <c>Flags</c> bitmap
/// the document declares has exactly those dimensions, and every declared cell has a page.</item>
/// <item>Mesh page span (<c>NodesPerMeshCluster · NodeSizeWS(L)</c>) and page span
/// (<c>PageSize · 2^L · UnitScale</c>) — reported, because a consumer that uses one where the
/// other belongs is off by that ratio.</item>
/// <item>Coarse height map <c>(width − 1) / 2</c> = world extent, and the <c>gamedata</c>
/// <c>TerrainManager/HeightMap</c> size and <c>WorldSize</c> agree with it.</item>
/// <item>Mesh vertices are island-grid coordinates: the vertices of a page sit inside that page's
/// <c>(x,y)</c> band and inside <c>[0, GridWorld]</c> — no page offset has to be added.</item>
/// <item>Placement <c>Position</c> is world XZ + Y and <c>Direction</c> is a yaw in radians: the
/// per-island position range is reported and every position outside <c>[0, extent]</c> counted.</item>
/// </list>
///
/// <para>Vertex evidence is limited to a few pages per island (see <see cref="VertexPageBudget"/>),
/// because the loader already read every page; the per-island viewer log run is the full-coverage
/// check. Everything else covers every page the index holds.</para>
/// </summary>
public static class IslandGeometryAudit
{
	/// <summary>Tolerance for the extent identity; the shipped values are powers of two.</summary>
	private const float ExtentTolerance = 1e-3f;

	/// <summary>How many mesh pages per island are decoded for the vertex-band check.</summary>
	private const int VertexPageBudget = 4;

	/// <summary>
	/// Every field the shipping readers query, in the order the audit reports them. A name here that
	/// an island's document does not carry is a silent default in the reader, so it is a finding.
	/// The names are the ones <see cref="IslandSceneLoader.ReadHeader"/>, <c>TerrainHeader.Read</c>
	/// (viewer) and <see cref="IslandSceneLoader"/>'s page readers ask for.
	/// </summary>
	private static readonly string[] CheckedFields =
	[
		"Terrain/Version",
		"Terrain/GridWidth",
		"Terrain/GridHeight",
		"Terrain/NodeSize",
		"Terrain/PageSize",
		"Terrain/NodesPerMeshCluster",
		"Terrain/UnitScale",
		"Terrain/MinMeshLevel",
		"Terrain/TintPageSize",
		"Terrain/MaterialMapWidth",
		"Terrain/MaterialMapHeight",
		"Terrain/MaterialIDBlockSize",
		"Terrain/TintMapWidth",
		"Terrain/TintMapHeight",
		"Terrain/HeightPageBorderTexels",
		"Terrain/UsingSplitImageHeightMaps",
		"Terrain/MaterialSetFileName",
		"Terrain/CoarseHeightMap/width",
		"Terrain/CoarseHeightMap/height",
		"Terrain/MaterialIDs2",
		"Terrain/MaterialAlphas2",
		"Terrain/Levels/None",
		"Terrain/Levels/None/HasMeshArray",
		"Terrain/AllNormalMapLevels/Levels/None/Flags",
		"Terrain/TintMapLevels/Levels/None/Flags",
	];

	/// <summary>
	/// The subset of <see cref="CheckedFields"/> whose absence the readers replace with <c>0</c>
	/// instead of reporting NOT FOUND: the extent, the page math and the LOD start would all be
	/// computed from a substituted zero. <c>Terrain/MaterialSetFileName</c> is deliberately not
	/// here — the loader falls back to the profile's default material set and prints that it did
	/// ("profile default"), which is a reported fallback, not a silent default.
	/// </summary>
	private static readonly string[] SilentDefaultFields =
	[
		"Terrain/GridWidth",
		"Terrain/GridHeight",
		"Terrain/UnitScale",
		"Terrain/NodesPerMeshCluster",
		"Terrain/PageSize",
		"Terrain/MinMeshLevel",
		"Terrain/TintPageSize",
		"Terrain/MaterialMapWidth",
		"Terrain/MaterialMapHeight",
		"Terrain/MaterialIDBlockSize",
		"Terrain/CoarseHeightMap/width",
		"Terrain/CoarseHeightMap/height",
		"Terrain/Levels/None/HasMeshArray",
	];

	/// <summary>Audits every island in the install and writes the report and CSV.</summary>
	public static int Run(string gameFolder, string? outPath, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		ArchiveGameDataSource source = new(index, reader);
		string[] paths = source.Paths.ToArray();

		List<string> islands = paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		List<IslandAuditRow> rows = new(islands.Count);
		List<string> failures = new();
		foreach (string islandPath in islands)
		{
			try
			{
				rows.Add(Audit(install.Profile, source, paths, islandPath));
			}
			catch (Exception ex)
			{
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		int failing = rows.Count(row => row.Findings.Count > 0);
		Console.WriteLine($"islands {islands.Count:N0}  audited {rows.Count:N0}  with findings {failing:N0}  failed {failures.Count:N0}");
		if (outPath != null)
		{
			File.WriteAllText(outPath, Report(rows, failures));
			File.WriteAllText(Path.ChangeExtension(outPath, ".csv"), Csv(rows));
			Console.WriteLine($"report -> {outPath}");
			Console.WriteLine($"csv    -> {Path.ChangeExtension(outPath, ".csv")}");
		}
		foreach (IslandAuditRow row in rows.Where(row => row.Findings.Count > 0).Take(40))
		{
			Console.WriteLine($"FINDING  {row.Path}");
			foreach (string finding in row.Findings)
			{
				Console.WriteLine($"         {finding}");
			}
		}
		foreach (string failure in failures.Take(40))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return rows.Count(row => row.Findings.Count > 0) == 0 && failures.Count == 0 ? 0 : 1;
	}

	internal static IslandAuditRow AuditFor(GameProfile profile, IGameDataSource source, string islandPath, IslandScene scene)
	{
		// The validator already loaded the scene; reuse it and skip the vertex decode (rules 1-6 read
		// header fields and grids, not mesh vertices).
		return Audit(profile, source, source.Paths.ToArray(), islandPath, scene, decodeVertices: false);
	}

	private static IslandAuditRow Audit(GameProfile profile, IGameDataSource source, string[] paths, string islandPath, IslandScene? sceneOverride = null, bool decodeVertices = true)
	{
		IslandScene scene = sceneOverride ?? IslandSceneLoader.Load(profile, source, islandPath);
		IslandSceneHeader header = scene.Header;
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		GameIsland island = GameIsland.Open(source, islandPath);

		int gridWidth = header.GridWidth ?? 0;
		int gridHeight = header.GridHeight ?? 0;
		float unitScale = header.UnitScale ?? 0f;
		float worldX = gridWidth * unitScale;
		float worldZ = gridHeight * unitScale;
		int pageSize = header.PageSize ?? 0;
		int cluster = header.NodesPerMeshCluster ?? 0;
		List<string> findings = new();

		// 1. Header fields the readers query but the document does not carry.
		HashSet<string> present = PresentFields(rd3d);
		List<string> missing = CheckedFields.Where(field => !present.Contains(field)).ToList();
		List<string> silent = SilentDefaultFields.Where(field => !present.Contains(field)).ToList();
		if (silent.Count > 0)
		{
			findings.Add($"field(s) absent, substituted with 0 by the reader: {string.Join(", ", silent)}");
		}
		if (gridWidth <= 0 || gridHeight <= 0 || unitScale <= 0f)
		{
			findings.Add($"extent NOT derivable: grid {gridWidth}x{gridHeight}, unit {unitScale.ToString("0.#####", CultureInfo.InvariantCulture)}");
		}

		// 2. Per-LOD grid. The engine rounds the node grid up: a LOD has ceil(GridWorld / NodeSizeWS)
		//    nodes per axis, so the coarsest LODs of a non-power-of-two island cover more than the
		//    grid (192 WS at 128 WS nodes = 2 nodes = 256 WS). Only an opposite value is wrong: a
		//    grid that is smaller than ceil() would leave part of the island without a node.
		List<IslandLevel> levels = Levels(rd3d);
		int coarseOvershootLevels = 0;
		foreach (IslandLevel level in levels)
		{
			if (level.NodeSizeWS <= 0)
			{
				findings.Add($"level {level.Index}: NodeSizeWS is {level.NodeSizeWS}");
				continue;
			}
			int expectedX = (int)MathF.Ceiling(worldX / level.NodeSizeWS);
			int expectedZ = (int)MathF.Ceiling(worldZ / level.NodeSizeWS);
			if (level.LevelSizeX != expectedX || level.LevelSizeZ != expectedZ)
			{
				findings.Add($"level {level.Index}: {level.LevelSizeX}x{level.LevelSizeZ} nodes of {level.NodeSizeWS} WS = {level.LevelSizeX * level.NodeSizeWS}x{level.LevelSizeZ * level.NodeSizeWS} WS, but ceil(GridWorld / NodeSizeWS) = {expectedX}x{expectedZ} for a {worldX}x{worldZ} WS grid");
			}
			if (level.LevelSizeX * level.NodeSizeWS > worldX + ExtentTolerance || level.LevelSizeZ * level.NodeSizeWS > worldZ + ExtentTolerance)
			{
				coarseOvershootLevels++;
			}
		}
		if (levels.Count == 0)
		{
			findings.Add("no Terrain/Levels/None node: the LOD table is absent");
		}

		// 3. Mesh page grid: ceil(LevelSize / NodesPerMeshCluster), and declared ⊆ index.
		HashSet<TerrainPageKey> meshIndex = scene.MeshPages.Pages.Select(page => new TerrainPageKey(page.Level, page.X, page.Y)).ToHashSet();
		HashSet<TerrainPageKey> meshDeclared = scene.MeshPages.Declared.ToHashSet();
		bool meshGridOk = true;
		foreach (IslandLevel level in levels.Where(level => level.NodeSizeWS > 0))
		{
			if (cluster <= 0)
			{
				meshGridOk = false;
				findings.Add("NodesPerMeshCluster is 0: the mesh page grid cannot be derived");
				break;
			}
			int cellsX = Math.Max(1, (level.LevelSizeX + cluster - 1) / cluster);
			int cellsZ = Math.Max(1, (level.LevelSizeZ + cluster - 1) / cluster);
			foreach (TerrainPageKey key in meshIndex.Where(key => key.Lod == level.Index))
			{
				if (key.X >= cellsX || key.Y >= cellsZ)
				{
					meshGridOk = false;
					findings.Add($"mesh page L{key.Lod} {key.X}x{key.Y} is outside the {cellsX}x{cellsZ} page grid of a {level.LevelSizeX}x{level.LevelSizeZ} node LOD");
				}
			}
			int declared = meshDeclared.Count(key => key.Lod == level.Index);
			if (declared > cellsX * cellsZ)
			{
				meshGridOk = false;
				findings.Add($"mesh L{level.Index}: {declared} declared cluster(s) but only {cellsX * cellsZ} page cell(s) exist");
			}
		}
		foreach (TerrainPageKey key in meshDeclared.Where(key => !meshIndex.Contains(key)).Take(5))
		{
			findings.Add($"mesh page L{key.Lod} {key.X}x{key.Y} is declared by HasMeshArray but the index holds no page");
		}

		// 4. Height / tint page grid: GridWidth / (PageSize * 2^L), from the Flags bitmaps the
		//    document declares, and the declared cells must exist in the index.
		List<(int Width, int Height)> heightFlags = FlagSizes(rd3d, "Terrain/AllNormalMapLevels/Levels/None/Flags");
		List<(int Width, int Height)> tintFlags = FlagSizes(rd3d, "Terrain/TintMapLevels/Levels/None/Flags");
		bool heightGridOk = true;
		for (int lod = 0; lod < heightFlags.Count; lod++)
		{
			int expected = PageGridDimension(gridWidth, pageSize, lod);
			if (heightFlags[lod].Width != expected || heightFlags[lod].Height != PageGridDimension(gridHeight, pageSize, lod))
			{
				heightGridOk = false;
				findings.Add($"normal-map Flags L{lod} is {heightFlags[lod].Width}x{heightFlags[lod].Height}, but GridWidth/(PageSize*2^{lod}) = {expected}x{PageGridDimension(gridHeight, pageSize, lod)}");
			}
		}
		bool tintGridOk = true;
		for (int lod = 0; lod < tintFlags.Count; lod++)
		{
			int expected = PageGridDimension(gridWidth, pageSize, lod);
			if (tintFlags[lod].Width != expected || tintFlags[lod].Height != PageGridDimension(gridHeight, pageSize, lod))
			{
				tintGridOk = false;
				findings.Add($"tint Flags L{lod} is {tintFlags[lod].Width}x{tintFlags[lod].Height}, but GridWidth/(PageSize*2^{lod}) = {expected}x{PageGridDimension(gridHeight, pageSize, lod)}");
			}
		}
		foreach (TerrainPageKey key in scene.HeightPages.Declared.Where(key => !scene.HeightPages.Pages.Any(page => page.Level == key.Lod && page.X == key.X && page.Y == key.Y)).Take(5))
		{
			findings.Add($"height page L{key.Lod} {key.X}x{key.Y} is declared but the index holds no page");
		}
		List<GameIslandPage> tintIndex = TintIndex(paths, island);
		foreach (GameIslandPage page in tintIndex.Where(page => !scene.TintPages.Declared.Contains(new TerrainPageKey(page.Level, page.X, page.Y))).Take(3))
		{
			findings.Add($"tint page L{page.Level} {page.X}x{page.Y} is in the index but not declared by Terrain/TintMapLevels Flags");
		}

		// 5. Page spans: mesh page span from the cluster table, height/tint page span from PageSize.
		float meshSpan = cluster > 0 && levels.Count > 0 ? cluster * levels[0].NodeSizeWS : 0f;
		float pageSpan = pageSize * unitScale;
		float spanRatio = pageSpan > 0f ? meshSpan / pageSpan : 0f;

		// 6. Coarse height map and the gamedata copy of it.
		int coarseWidth = Int(rd3d, "Terrain/CoarseHeightMap/width");
		int coarseHeight = Int(rd3d, "Terrain/CoarseHeightMap/height");
		float coarseWorldX = (coarseWidth - 1) / 2f;
		float coarseWorldZ = (coarseHeight - 1) / 2f;
		if (coarseWidth <= 0 || coarseHeight <= 0)
		{
			findings.Add("Terrain/CoarseHeightMap absent: the height-field sampler has no map");
		}
		else if (MathF.Abs(coarseWorldX - worldX) > ExtentTolerance || MathF.Abs(coarseWorldZ - worldZ) > ExtentTolerance)
		{
			findings.Add($"coarse height map {coarseWidth}x{coarseHeight} covers {coarseWorldX}x{coarseWorldZ} WS, but the grid covers {worldX}x{worldZ} WS");
		}
		int gameHeightWidth = Int(scene.GameData.Attributes("GameSessionManager/TerrainManager/HeightMap/Width").FirstOrDefault().Content);
		int gameHeightHeight = Int(scene.GameData.Attributes("GameSessionManager/TerrainManager/HeightMap/Height").FirstOrDefault().Content);
		if (gameHeightWidth > 0 && (gameHeightWidth != coarseWidth || gameHeightHeight != coarseHeight))
		{
			findings.Add($"gamedata TerrainManager/HeightMap is {gameHeightWidth}x{gameHeightHeight} but rd3d Terrain/CoarseHeightMap is {coarseWidth}x{coarseHeight}");
		}
		int gameWorldSize = GameWorldSize(scene.GameData);
		if (gameWorldSize > 0 && MathF.Abs(gameWorldSize - worldX) > ExtentTolerance)
		{
			findings.Add($"gamedata TerrainManager/WorldSize is {gameWorldSize}, but GridWidth*UnitScale = {worldX.ToString("0.###", CultureInfo.InvariantCulture)}");
		}

		// 7. Placement positions and yaws against the terrain extent.
		List<(float X, float Y, float Z, float Yaw)> placements = new();
		int placementCount = scene.GameData.StaticPlacements.Count;
		foreach (AreaObjectPlacement placement in scene.GameData.StaticPlacements)
		{
			if (ParsePosition(placement.Position) is not { } position)
			{
				continue;
			}
			float yaw = float.TryParse(placement.Direction, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ? parsed : float.NaN;
			placements.Add((position.X, position.Y, position.Z, yaw));
		}
		int outside = placements.Count(p => p.X < -ExtentTolerance || p.Z < -ExtentTolerance || p.X > worldX + ExtentTolerance || p.Z > worldZ + ExtentTolerance);

		// 8. Vertex coordinate space: a page's vertices sit inside that page's own (x,y) band.
		(int VertexPages, int VertexChecks, int VertexFailures, float VertexMinX, float VertexMaxX, float VertexMinZ, float VertexMaxZ) = decodeVertices
			? VertexBands(profile, source, island, levels, cluster, unitScale, worldX, worldZ, findings)
			: (0, 0, 0, 0f, 0f, 0f, 0f);
		findings.AddRange(BandAndExtentFindings(VertexFailures, VertexChecks, outside, placements.Count, worldX, worldZ));

		return new IslandAuditRow(
			islandPath,
			Region(islandPath),
			island.Name,
			gridWidth,
			gridHeight,
			unitScale,
			worldX,
			worldZ,
			header.NodeSize ?? 0,
			pageSize,
			header.MinMeshLevel ?? 0,
			cluster,
			header.MaterialMapWidth ?? 0,
			header.MaterialMapHeight ?? 0,
			header.MaterialIDBlockSize ?? 0,
			header.TintMapWidth ?? 0,
			header.TintMapHeight ?? 0,
			header.TintPageSize ?? 0,
			header.HeightPageBorderTexels ?? 0,
			header.MaterialSetFileName != null,
			header.UsingSplitImageHeightMaps != null,
			missing,
			levels,
			coarseOvershootLevels,
			meshIndex.Count,
			meshDeclared.Count,
			meshGridOk,
			scene.HeightPages.Pages.Count,
			scene.HeightPages.Declared.Count,
			heightGridOk,
			tintIndex.Count,
			scene.TintPages.Declared.Count,
			tintGridOk,
			meshSpan,
			pageSpan,
			spanRatio,
			placementCount,
			placements,
			outside,
			coarseWidth,
			coarseHeight,
			gameWorldSize,
			VertexPages,
			VertexChecks,
			VertexFailures,
			VertexMinX,
			VertexMaxX,
			VertexMinZ,
			VertexMaxZ,
			findings);
	}

	/// <summary>World size the <c>gamedata</c> terrain manager declares, or 0 when it carries none.</summary>
	private static int GameWorldSize(GameDataTree tree)
	{
		// TerrainManager/WorldSize is a 2×int32 element (x then y); the shipped documents carry
		// (0, extent) — battlesite_01 is 0x00000000_00000100_00000000 = 256 for an 8192-cell island
		// at UnitScale 0.03125. The first element is unused, so the extent is the second.
		foreach (FileDbAttribute attribute in tree.Attributes("GameSessionManager/TerrainManager"))
		{
			if (!attribute.Name.Equals("WorldSize", StringComparison.Ordinal) || attribute.Content.Length != 8)
			{
				continue;
			}
			int second = BinaryPrimitives.ReadInt32LittleEndian(attribute.Content[4..]);
			if (second > 0)
			{
				return second;
			}
		}
		return 0;
	}

	/// <summary>
	/// Decodes a few mesh pages and proves the vertices are island-grid coordinates: every vertex of
	/// page <c>(L, x, y)</c> must sit inside <c>[x·span, (x+1)·span]</c> on both axes and inside the
	/// island footprint, so no consumer may add a page offset.
	/// </summary>
	/// <summary>
	/// Checks 7 and 8 as findings. Both used to be counted into the CSV only, so an island with
	/// vertices outside their page band or placements outside the island still read PASS.
	/// </summary>
	internal static List<string> BandAndExtentFindings(int vertexFailures, int vertexChecks, int outside, int placements, float worldX, float worldZ)
	{
		List<string> findings = new();
		if (vertexFailures > 0)
		{
			findings.Add($"vertex band: {vertexFailures:N0} of {vertexChecks:N0} checked vertex/vertices lie outside their page band or the island");
		}
		if (outside > 0)
		{
			findings.Add($"placement extent: {outside:N0} of {placements:N0} placement(s) lie outside [0, {worldX}]x[0, {worldZ}] WS (tolerance {ExtentTolerance})");
		}
		return findings;
	}

	private static (int Pages, int Checks, int Failures, float MinX, float MaxX, float MinZ, float MaxZ) VertexBands(
		GameProfile profile,
		IGameDataSource source,
		GameIsland island,
		List<IslandLevel> levels,
		int cluster,
		float unitScale,
		float worldX,
		float worldZ,
		List<string> findings)
	{
		int pages = 0;
		int checks = 0;
		int failures = 0;
		float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
		if (cluster <= 0 || unitScale <= 0f)
		{
			return (0, 0, 0, 0f, 0f, 0f, 0f);
		}
		foreach (IGrouping<int, GameIslandPage> level in island.Meshes.GroupBy(page => page.Level).OrderBy(group => group.Key))
		{
			if (pages >= VertexPageBudget)
			{
				break;
			}
			IslandLevel? info = levels.FirstOrDefault(entry => entry.Index == level.Key);
			if (info == null || info.NodeSizeWS <= 0)
			{
				continue;
			}
			float span = cluster * info.NodeSizeWS / unitScale;
			foreach (GameIslandPage page in level.OrderBy(page => page.Y).ThenBy(page => page.X).Take(1))
			{
				MeshPage decoded;
				try
				{
					decoded = MeshPageReader.Decode(page, source.Read(page.Path), profile.FileDb);
				}
				catch (Exception ex)
				{
					// A page the reader cannot decode is a finding, not a page that was never sampled.
					findings.Add($"mesh page {page.Path} did not decode: {ex.GetType().Name}: {ex.Message}");
					continue;
				}
				pages++;
				byte[] document = decoded.Document;
				FileDbDocument parsed = FileDbDocument.Read(document, profile.FileDb, page.Path);
				foreach (FileDbNode node in parsed.Nodes())
				{
					if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
					{
						continue;
					}
					FileDbAttribute? vertices = node.Attribute("Vertices");
					if (vertices == null)
					{
						continue;
					}
					ReadOnlySpan<byte> bytes = vertices.Value.Content;
					for (int at = 0; at + NuggetVertexCodec.Stride <= bytes.Length; at += NuggetVertexCodec.Stride)
					{
						NuggetVertex vertex = NuggetVertexCodec.Decode(bytes.Slice(at, NuggetVertexCodec.Stride), unitScale);
						float x = vertex.Position.X / unitScale;
						float z = vertex.Position.Z / unitScale;
						checks++;
						minX = MathF.Min(minX, vertex.Position.X);
						maxX = MathF.Max(maxX, vertex.Position.X);
						minZ = MathF.Min(minZ, vertex.Position.Z);
						maxZ = MathF.Max(maxZ, vertex.Position.Z);
						bool insideBand = x >= page.X * span - 1f && x <= (page.X + 1) * span + 1f
							&& z >= page.Y * span - 1f && z <= (page.Y + 1) * span + 1f;
						bool insideIsland = vertex.Position.X >= -1f && vertex.Position.Z >= -1f
							&& vertex.Position.X <= worldX + 1f && vertex.Position.Z <= worldZ + 1f;
						if (!insideBand || !insideIsland)
						{
							failures++;
						}
					}
				}
			}
		}
		if (checks == 0)
		{
			return (pages, 0, failures, 0f, 0f, 0f, 0f);
		}
		return (pages, checks, failures, minX, maxX, minZ, maxZ);
	}

	/// <summary>Tint pages the index holds for this island (the loader reads the same prefix).</summary>
	private static List<GameIslandPage> TintIndex(string[] paths, GameIsland island)
	{
		string prefix = island.PageFolder + "tintmaps/";
		List<GameIslandPage> pages = new();
		foreach (string path in paths)
		{
			if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				|| !path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string[] parts = path[prefix.Length..].Split('/');
			if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
			{
				continue;
			}
			string[] xy = parts[1][..^4].Split('x');
			if (xy.Length != 2
				|| !int.TryParse(xy[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
				|| !int.TryParse(xy[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
			{
				continue;
			}
			pages.Add(new GameIslandPage(path, GameIslandPageKind.Height, level, x, y, 0, 0, -1));
		}
		return pages;
	}

	/// <summary>
	/// Page cells across one axis for LOD <paramref name="lod"/>: <c>GridWidth / (PageSize · 2^lod)</c>,
	/// which is the dimension the shipped <c>Flags</c> bitmaps carry.
	/// </summary>
	private static int PageGridDimension(int grid, int pageSize, int lod)
	{
		long span = (long)pageSize << lod;
		if (span <= 0 || grid <= 0)
		{
			return 0;
		}
		return (int)((grid + span - 1) / span);
	}

	/// <summary>The <c>width</c>/<c>height</c> of a repeated <c>Flags</c> tag, one pair per LOD.</summary>
	private static List<(int Width, int Height)> FlagSizes(FileDbDocument document, string path)
	{
		List<int> widths = new();
		foreach (FileDbAttribute attribute in document.Attributes(path + "/width"))
		{
			widths.Add(Int(attribute.Content));
		}
		List<int> heights = new();
		foreach (FileDbAttribute attribute in document.Attributes(path + "/height"))
		{
			heights.Add(Int(attribute.Content));
		}
		List<(int Width, int Height)> sizes = new();
		for (int level = 0; level < widths.Count && level < heights.Count; level++)
		{
			sizes.Add((widths[level], heights[level]));
		}
		return sizes;
	}

	/// <summary>Every attribute path the document carries, so an absent field is visible.</summary>
	private static HashSet<string> PresentFields(FileDbDocument document)
	{
		HashSet<string> present = new(StringComparer.Ordinal);
		foreach (FileDbNode node in document.Nodes())
		{
			present.Add(node.Path);
			foreach (FileDbAttribute attribute in node.Attributes)
			{
				present.Add(node.Path + "/" + attribute.Name);
			}
		}
		return present;
	}

	/// <summary>The <c>Terrain/Levels/None</c> table: one node per LOD, in document order.</summary>
	private static List<IslandLevel> Levels(FileDbDocument document)
	{
		List<IslandLevel> levels = new();
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, "Terrain/Levels/None", StringComparison.Ordinal))
			{
				continue;
			}
			levels.Add(new IslandLevel(
				levels.Count,
				Attribute(node, "LevelSizeX"),
				Attribute(node, "LevelSizeZ"),
				Attribute(node, "NodeSizeWS")));
		}
		return levels;
	}

	private static int Attribute(FileDbNode node, string name)
	{
		return node.Attribute(name) is { } attribute ? Int(attribute.Content) : 0;
	}

	private static (float X, float Y, float Z)? ParsePosition(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length != 3
			|| !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			|| !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			|| !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			return null;
		}
		return (x, y, z);
	}

	private static string Region(string path)
	{
		string[] parts = path.Split('/');
		for (int i = 0; i < parts.Length - 1; i++)
		{
			if (parts[i].Equals("sessions", StringComparison.OrdinalIgnoreCase))
			{
				return i > 0 ? parts[i - 1] : "sessions";
			}
		}
		return "other";
	}

	private static int Int(FileDbDocument document, string path)
	{
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			return Int(attribute.Content);
		}
		return 0;
	}

	private static int Int(ReadOnlySpan<byte> bytes)
	{
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}

	private static string Number(float value)
	{
		return value.ToString("0.####", CultureInfo.InvariantCulture);
	}

	private static string Csv(List<IslandAuditRow> rows)
	{
		string[] columns =
		[
			"island", "region", "gridWidth", "gridHeight", "unitScale", "worldX", "worldZ",
			"nodeSize", "pageSize", "minMeshLevel", "nodesPerMeshCluster",
			"materialMapWidth", "materialMapHeight", "materialIdBlockSize",
			"tintMapWidth", "tintMapHeight", "tintPageSize", "heightPageBorderTexels",
			"materialSetFileName", "levelGrid", "levelGridOk", "coarseOvershootLevels",
			"meshPages", "meshDeclared", "meshGridOk",
			"heightPages", "heightDeclared", "heightGridOk",
			"tintPages", "tintDeclared", "tintGridOk",
			"meshPageSpan", "pageSpan", "spanRatio",
			"coarseWidth", "coarseHeight", "gamedataWorldSize",
			"placements", "posXMin", "posXMax", "posYMin", "posYMax", "posZMin", "posZMax", "yawMin", "yawMax", "outsideExtent",
			"vertexPages", "vertexChecks", "vertexBandFailures", "vertexMinX", "vertexMaxX", "vertexMinZ", "vertexMaxZ",
			"missingFields", "findings", "verdict",
		];
		StringBuilder csv = new();
		csv.AppendLine(string.Join(',', columns));
		foreach (IslandAuditRow row in rows)
		{
			List<string> values =
			[
				Quote(row.Path),
				Quote(row.Region),
				row.GridWidth.ToString(CultureInfo.InvariantCulture),
				row.GridHeight.ToString(CultureInfo.InvariantCulture),
				Number(row.UnitScale),
				Number(row.WorldX),
				Number(row.WorldZ),
				row.NodeSize.ToString(CultureInfo.InvariantCulture),
				row.PageSize.ToString(CultureInfo.InvariantCulture),
				row.MinMeshLevel.ToString(CultureInfo.InvariantCulture),
				row.NodesPerMeshCluster.ToString(CultureInfo.InvariantCulture),
				row.MaterialMapWidth.ToString(CultureInfo.InvariantCulture),
				row.MaterialMapHeight.ToString(CultureInfo.InvariantCulture),
				row.MaterialIdBlockSize.ToString(CultureInfo.InvariantCulture),
				row.TintMapWidth.ToString(CultureInfo.InvariantCulture),
				row.TintMapHeight.ToString(CultureInfo.InvariantCulture),
				row.TintPageSize.ToString(CultureInfo.InvariantCulture),
				row.HeightPageBorderTexels.ToString(CultureInfo.InvariantCulture),
				row.MaterialSetField ? "present" : "absent",
				Quote(row.LevelGrid),
				row.LevelGridOk ? "ok" : "mismatch",
			row.CoarseOvershootLevels.ToString(CultureInfo.InvariantCulture),
				row.MeshPages.ToString(CultureInfo.InvariantCulture),
				row.MeshDeclared.ToString(CultureInfo.InvariantCulture),
				row.MeshGridOk ? "ok" : "mismatch",
				row.HeightPages.ToString(CultureInfo.InvariantCulture),
				row.HeightDeclared.ToString(CultureInfo.InvariantCulture),
				row.HeightGridOk ? "ok" : "mismatch",
				row.TintPages.ToString(CultureInfo.InvariantCulture),
				row.TintDeclared.ToString(CultureInfo.InvariantCulture),
				row.TintGridOk ? "ok" : "mismatch",
				Number(row.MeshPageSpan),
				Number(row.PageSpan),
				Number(row.SpanRatio),
				row.CoarseWidth.ToString(CultureInfo.InvariantCulture),
				row.CoarseHeight.ToString(CultureInfo.InvariantCulture),
				row.GameDataWorldSize.ToString(CultureInfo.InvariantCulture),
				row.Placements.ToString(CultureInfo.InvariantCulture),
				Range(row.PlacementsDecoded, p => p.X, minimum: true),
				Range(row.PlacementsDecoded, p => p.X, minimum: false),
				Range(row.PlacementsDecoded, p => p.Y, minimum: true),
				Range(row.PlacementsDecoded, p => p.Y, minimum: false),
				Range(row.PlacementsDecoded, p => p.Z, minimum: true),
				Range(row.PlacementsDecoded, p => p.Z, minimum: false),
				Range(row.PlacementsDecoded, p => p.Yaw, minimum: true),
				Range(row.PlacementsDecoded, p => p.Yaw, minimum: false),
				row.OutsideExtent.ToString(CultureInfo.InvariantCulture),
				row.VertexPages.ToString(CultureInfo.InvariantCulture),
				row.VertexChecks.ToString(CultureInfo.InvariantCulture),
				row.VertexBandFailures.ToString(CultureInfo.InvariantCulture),
				Number(row.VertexMinX),
				Number(row.VertexMaxX),
				Number(row.VertexMinZ),
				Number(row.VertexMaxZ),
				Quote(string.Join("; ", row.MissingFields)),
				Quote(string.Join("; ", row.Findings)),
				row.Findings.Count == 0 ? "PASS" : "FINDING",
			];
			csv.AppendLine(string.Join(',', values));
		}
		return csv.ToString();
	}

	private static string Range(IEnumerable<(float X, float Y, float Z, float Yaw)> placements, Func<(float X, float Y, float Z, float Yaw), float> selector, bool minimum)
	{
		IEnumerable<float> values = placements.Select(selector).Where(value => float.IsFinite(value));
		if (!values.Any())
		{
			return "";
		}
		return Number(minimum ? values.Min() : values.Max());
	}

	private static string Quote(string value)
	{
		return value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
	}

	private static string Report(List<IslandAuditRow> rows, List<string> failures)
	{
		StringBuilder report = new();
		report.AppendLine("# Island geometry audit");
		report.AppendLine();
		report.AppendLine($"- islands audited: {rows.Count:N0}");
		report.AppendLine($"- islands with findings: {rows.Count(row => row.Findings.Count > 0):N0}");
		report.AppendLine($"- islands that could not be loaded: {failures.Count:N0}");
		report.AppendLine();
		report.AppendLine("Every row is read from the island's own `rd3d.data` / `gamedata.data`; the audit adds no");
		report.AppendLine("island size, page size or unit scale of its own.");
		report.AppendLine();
		report.AppendLine("## Extent identity");
		report.AppendLine();
		report.AppendLine("`GridWorld = GridWidth · UnitScale` is checked against `LevelSizeX · NodeSizeWS` for every LOD,");
		report.AppendLine("against the coarse height map `(width − 1) / 2`, and against `gamedata TerrainManager/WorldSize`.");
		report.AppendLine("The node grid is `ceil(GridWorld / NodeSizeWS)` per LOD, so the coarsest LODs of a grid that is not a");
		report.AppendLine("power-of-two multiple of the node size cover more than the island (`coarseOvershootLevels`); a LOD that");
		report.AppendLine("covers less would leave part of the island unrepresented and is a finding.");
		report.AppendLine();
		report.AppendLine("| grid | unit | extent WS | levels | node | page | cluster | islands |");
		report.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|");
		foreach (IGrouping<(int Grid, float Unit, int Levels, int Node, int Page, int Cluster), IslandAuditRow> group in rows
			.GroupBy(row => (Grid: row.GridWidth, Unit: row.UnitScale, Levels: row.Levels.Count, Node: row.NodeSize, Page: row.PageSize, Cluster: row.NodesPerMeshCluster))
			.OrderBy(group => group.Key.Grid)
			.ThenBy(group => group.Key.Levels))
		{
			report.AppendLine($"| {group.Key.Grid} | {Number(group.Key.Unit)} | {Number(group.Min(row => row.WorldX))} | {group.Key.Levels} | {group.Key.Node} | {group.Key.Page} | {group.Key.Cluster} | {group.Count()} |");
		}
		report.AppendLine();
		report.AppendLine("## Page-grid identities");
		report.AppendLine();
		report.AppendLine("| check | islands ok | islands failing |");
		report.AppendLine("|---|---:|---:|");
		report.AppendLine($"| LOD grid = ceil(GridWorld / NodeSizeWS) | {rows.Count(row => row.LevelExtentOk):N0} | {rows.Count(row => !row.LevelExtentOk):N0} |");
		report.AppendLine($"| LODs covering more than the grid (ceil rounding: 192 WS grid at 128 WS nodes = 2 nodes) | {rows.Count(row => row.CoarseOvershootLevels == 0):N0} | {rows.Count(row => row.CoarseOvershootLevels > 0):N0} |");
		report.AppendLine($"| mesh page grid = ceil(LevelSize / NodesPerMeshCluster) | {rows.Count(row => row.MeshGridOk):N0} | {rows.Count(row => !row.MeshGridOk):N0} |");
		report.AppendLine($"| height Flags grid = GridWidth / (PageSize·2^L) | {rows.Count(row => row.HeightGridOk):N0} | {rows.Count(row => !row.HeightGridOk):N0} |");
		report.AppendLine($"| tint Flags grid = GridWidth / (PageSize·2^L) | {rows.Count(row => row.TintGridOk):N0} | {rows.Count(row => !row.TintGridOk):N0} |");
		report.AppendLine($"| vertex band (island-grid coordinates) | {rows.Count(row => row.VertexBandFailures == 0):N0} | {rows.Count(row => row.VertexBandFailures > 0):N0} |");
		report.AppendLine($"| placement inside [0, extent] | {rows.Count(row => row.OutsideExtent == 0):N0} | {rows.Count(row => row.OutsideExtent > 0):N0} |");
		report.AppendLine();
		report.AppendLine("### Mesh page span vs page span");
		report.AppendLine();
		report.AppendLine("`meshPageSpan / pageSpan` = `(NodesPerMeshCluster · NodeSizeWS(0)) / (PageSize · UnitScale)`. A");
		report.AppendLine("consumer that maps page `(level, x, y)` onto the mesh page grid when it is on the page grid");
		report.AppendLine("(or the reverse) is off by this factor.");
		report.AppendLine();
		report.AppendLine("| ratio | islands |");
		report.AppendLine("|---:|---:|");
		foreach (IGrouping<float, IslandAuditRow> group in rows.GroupBy(row => row.SpanRatio).OrderBy(group => group.Key))
		{
			report.AppendLine($"| {Number(group.Key)} | {group.Count()} |");
		}
		report.AppendLine();
		report.AppendLine("## Header fields the readers query");
		report.AppendLine();
		report.AppendLine("| field | islands carrying it | islands without it |");
		report.AppendLine("|---|---:|---:|");
		foreach (string field in CheckedFields)
		{
			int absent = rows.Count(row => row.MissingFields.Contains(field));
			report.AppendLine($"| `{field}` | {rows.Count - absent:N0} | {absent:N0} |");
		}
		report.AppendLine();
		report.AppendLine("## Placement ranges");
		report.AppendLine();
		report.AppendLine("| island | placements | X | Y | Z | yaw | outside extent |");
		report.AppendLine("|---|---:|---|---|---|---|---:|");
		foreach (IslandAuditRow row in rows.Where(row => row.PlacementsDecoded.Count > 0).OrderBy(row => row.Path))
		{
			report.AppendLine($"| `{row.Name}` | {row.PlacementsDecoded.Count:N0} | {Range(row.PlacementsDecoded, p => p.X, true)}..{Range(row.PlacementsDecoded, p => p.X, false)} | {Range(row.PlacementsDecoded, p => p.Y, true)}..{Range(row.PlacementsDecoded, p => p.Y, false)} | {Range(row.PlacementsDecoded, p => p.Z, true)}..{Range(row.PlacementsDecoded, p => p.Z, false)} | {Range(row.PlacementsDecoded, p => p.Yaw, true)}..{Range(row.PlacementsDecoded, p => p.Yaw, false)} | {row.OutsideExtent} |");
		}
		if (failures.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Load failures");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string failure in failures)
			{
				report.AppendLine(failure);
			}
			report.AppendLine("```");
		}
		report.AppendLine();
		report.AppendLine("## Islands with findings");
		report.AppendLine();
		if (rows.All(row => row.Findings.Count == 0))
		{
			report.AppendLine("None.");
		}
		foreach (IslandAuditRow row in rows.Where(row => row.Findings.Count > 0).OrderBy(row => row.Path))
		{
			report.AppendLine();
			report.AppendLine($"### `{row.Name}`");
			report.AppendLine();
			report.AppendLine($"`{row.Path}`");
			report.AppendLine();
			foreach (string finding in row.Findings)
			{
				report.AppendLine($"- {finding}");
			}
		}
		return report.ToString();
	}

	internal sealed record IslandLevel(int Index, int LevelSizeX, int LevelSizeZ, int NodeSizeWS);

	internal sealed record IslandAuditRow(
		string Path,
		string Region,
		string Name,
		int GridWidth,
		int GridHeight,
		float UnitScale,
		float WorldX,
		float WorldZ,
		int NodeSize,
		int PageSize,
		int MinMeshLevel,
		int NodesPerMeshCluster,
		int MaterialMapWidth,
		int MaterialMapHeight,
		int MaterialIdBlockSize,
		int TintMapWidth,
		int TintMapHeight,
		int TintPageSize,
		int HeightPageBorderTexels,
		bool MaterialSetField,
		bool SplitImageField,
		IReadOnlyList<string> MissingFields,
		IReadOnlyList<IslandLevel> Levels,
		int CoarseOvershootLevels,
		int MeshPages,
		int MeshDeclared,
		bool MeshGridOk,
		int HeightPages,
		int HeightDeclared,
		bool HeightGridOk,
		int TintPages,
		int TintDeclared,
		bool TintGridOk,
		float MeshPageSpan,
		float PageSpan,
		float SpanRatio,
		int Placements,
		IReadOnlyList<(float X, float Y, float Z, float Yaw)> PlacementsDecoded,
		int OutsideExtent,
		int CoarseWidth,
		int CoarseHeight,
		int GameDataWorldSize,
		int VertexPages,
		int VertexChecks,
		int VertexBandFailures,
		float VertexMinX,
		float VertexMaxX,
		float VertexMinZ,
		float VertexMaxZ,
		IReadOnlyList<string> Findings)
	{
		public bool LevelExtentOk => !Findings.Any(finding => finding.StartsWith("level ", StringComparison.Ordinal));

		public string LevelGrid => string.Join(" ", Levels.Select(level => $"{level.Index}:{level.LevelSizeX}x{level.LevelSizeZ}@{level.NodeSizeWS}"));

		/// <summary>
		/// True when every LOD grid is exactly <c>ceil(GridWorld / NodeSizeWS)</c> nodes. A coarse LOD
		/// that covers more than the island is the expected ceil rounding (768 WS at 512 WS nodes = 2
		/// nodes = 1024 WS), reported separately as <see cref="CoarseOvershootLevels"/>; only a grid
		/// smaller than ceil() would leave part of the island without a node.
		/// </summary>
		public bool LevelGridOk => LevelExtentOk;
	}
}
