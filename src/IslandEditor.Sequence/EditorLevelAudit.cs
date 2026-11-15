using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The all-island gate for <c>.a7me</c>: every island in the install, one row, no filter unless one
/// is passed. Proves three things at once, on the shipped data rather than on one island:
///
/// <list type="number">
/// <item>every island that ships an <c>.a7me</c> is found, and how — through the
/// <c>.a7minfo</c>'s <c>MapSource/SourceMap</c> pointer or through the <c>.a7m</c> sibling;</item>
/// <item>its <c>Dimensions</c> equals <c>rd3d Terrain/GridWidth × Terrain/UnitScale</c>, and its
/// <c>ChunkSize ×</c> chunk grid equals the same extent;</item>
/// <item>its chunk list is consistent with its own <c>Dimensions</c>/<c>ChunkSize</c> (no cell
/// outside the grid, no duplicate, no <c>&lt;Column&gt;</c> whose index disagrees).</item>
/// </list>
///
/// <para>The mesh page span (<c>NodesPerMeshCluster · NodeSizeWS(L0)</c>) and the height/tint page
/// span (<c>PageSize · UnitScale</c>) are reported beside <c>ChunkSize</c>, not asserted equal to
/// it: the two are different grids, and a report that forced them equal would be picking a value.</para>
/// </summary>
public static class EditorLevelAudit
{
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

		List<string> islands = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		List<Row> rows = new(islands.Count);
		List<string> failures = new();
		foreach (string islandPath in islands)
		{
			try
			{
				rows.Add(Audit(install.Profile, source, islandPath));
			}
			catch (Exception ex)
			{
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		int withFile = rows.Count(row => row.A7mePath != null);
		int unreadable = rows.Count(row => row.A7mePath != null && row.Level == null);
		int withFindings = rows.Count(row => row.Findings.Count > 0);
		Console.WriteLine(
			$"islands {rows.Count:N0}  with a7me {withFile:N0}  without {rows.Count - withFile:N0}  " +
			$"unreadable {unreadable:N0}  with findings {withFindings:N0}  failed {failures.Count:N0}");

		foreach (var group in rows.Where(row => row.Level != null)
			.GroupBy(row => (row.Level!.FileVersion, row.Level.ChunkSizeX, row.Level.ChunkSizeZ))
			.OrderBy(group => group.Key.FileVersion))
		{
			Console.WriteLine(
				$"  FileVersion {EditorLevelFile.IntText(group.Key.FileVersion),-2} ChunkSize {EditorLevelFile.IntText(group.Key.ChunkSizeX)}  " +
				$"{group.Count():N0} island(s)");
		}
		foreach (var group in rows.Where(row => row.A7mePath != null)
			.GroupBy(row => row.Via.StartsWith("MapSource", StringComparison.Ordinal) ? "MapSource" : row.Via.Split(';')[0])
			.OrderByDescending(group => group.Count()))
		{
			Console.WriteLine($"  found via {group.Key,-10} {group.Count():N0} island(s)");
		}
		foreach (var group in rows.Where(row => row.Level != null)
			.GroupBy(row => row.DimensionsMatch)
			.OrderByDescending(group => group.Count()))
		{
			Console.WriteLine($"  Dimensions vs GridWidth*UnitScale: {group.Key,-12} {group.Count():N0} island(s)");
		}

		if (outPath != null)
		{
			File.WriteAllLines(outPath, Csv(rows));
			Console.WriteLine($"csv    -> {outPath}");
		}
		foreach (Row row in rows.Where(row => row.Findings.Count > 0).Take(40))
		{
			Console.WriteLine($"FINDING  {row.IslandPath}");
			foreach (string finding in row.Findings)
			{
				Console.WriteLine($"         {finding}");
			}
		}
		foreach (string failure in failures.Take(40))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return withFindings == 0 && failures.Count == 0 ? 0 : 1;
	}

	private static Row Audit(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		IslandSceneHeader header = IslandSceneLoader.ReadHeader(rd3d);
		int? nodeSizeWsL0 = rd3d.Attributes("Terrain/Levels/None/NodeSizeWS").FirstOrDefault() is { } nodeSize
			&& nodeSize.Content.Length == 4
				? BinaryPrimitives.ReadInt32LittleEndian(nodeSize.Content)
				: null;
		int? meshPageSpan = header.NodesPerMeshCluster is { } cluster && nodeSizeWsL0 is { } node && cluster > 0 && node > 0
			? cluster * node
			: null;
		float? pageSpan = header.PageSize is { } pageSize && header.UnitScale is { } unitScale && pageSize > 0 && unitScale > 0f
			? pageSize * unitScale
			: null;

		EditorLevelCheck check = EditorLevelFile.Check(profile, source, islandPath);
		List<string> findings = new();
		if (check.Path == null)
		{
			// An island without an editor level document is not a defect: the file is editor
			// tooling and the retail executable never reads it. Counted, not failed.
			if (check.PointerPath is { } dangling)
			{
				findings.Add($"NOT FOUND  a7minfo MapSource/SourceMap names {dangling}, which is not in the index");
			}
			return new Row(islandPath, null, check.Via, null, null, "absent", null, null, findings);
		}
		if (check.Level == null)
		{
			findings.Add($"NOT FOUND  a7me {check.Path} is not a readable <AnnoEditorLevel> document: {check.Error}");
			return new Row(islandPath, check.Path, check.Via, null, null, "unreadable", null, null, findings);
		}

		EditorLevel level = check.Level;
		if (!check.Via.StartsWith("MapSource", StringComparison.Ordinal) && check.PointerPath is { } pointer)
		{
			findings.Add(
				$"NOT FOUND  a7minfo MapSource/SourceMap names {pointer}, but the index holds {check.Path} instead " +
				"(the sibling is read; neither path is preferred)");
		}
		findings.AddRange(EditorLevelFile.ExtentFindings(level, header));
		findings.AddRange(EditorLevelFile.StructureFindings(level));

		float? gridWorldX = header.GridWidth is { } width && header.UnitScale is { } unit ? width * unit : null;
		string dimensionsMatch = gridWorldX == null || level.DimensionX == null
			? "NOT FOUND"
			: MathF.Abs(level.DimensionX.Value - gridWorldX.Value) <= 1e-3f
				? "match"
				: "MISMATCH";
		return new Row(islandPath, check.Path, check.Via, level, gridWorldX, dimensionsMatch, meshPageSpan, pageSpan, findings);
	}

	private static IEnumerable<string> Csv(IReadOnlyList<Row> rows)
	{
		yield return "island,a7me,via,file_version,dimensions,rd3d_world,dimensions_match,chunk_size,chunk_grid,chunks_listed,distinct_cells,full_grid,out_of_grid,column_mismatch,unparsed,mesh_page_ws,page_span_ws,findings";
		foreach (Row row in rows)
		{
			EditorLevel? level = row.Level;
			yield return string.Join(",",
				row.IslandPath,
				row.A7mePath ?? "",
				row.Via,
				EditorLevelFile.IntText(level?.FileVersion),
				level == null ? "NOT FOUND" : $"{EditorLevelFile.IntText(level.DimensionX)}x{EditorLevelFile.IntText(level.DimensionZ)}",
				row.GridWorldX is { } world ? EditorLevelFile.WorldText(world) : "NOT FOUND",
				row.DimensionsMatch,
				level == null ? "NOT FOUND" : $"{EditorLevelFile.IntText(level.ChunkSizeX)}x{EditorLevelFile.IntText(level.ChunkSizeZ)}",
				level == null ? "NOT FOUND" : $"{level.GridColumns}x{level.GridRows}",
				EditorLevelFile.IntText(level?.Chunks.Count),
				EditorLevelFile.IntText(level?.DistinctChunkCount),
				level == null ? "NOT FOUND" : level.ListsFullGrid ? "yes" : "no",
				EditorLevelFile.IntText(level?.OutOfGridChunks),
				EditorLevelFile.IntText(level?.ColumnIndexMismatches),
				EditorLevelFile.IntText(level?.UnparsedChunks),
				row.MeshPageSpan is { } mesh ? EditorLevelFile.IntText(mesh) : "NOT FOUND",
				row.PageSpan is { } page ? EditorLevelFile.WorldText(page) : "NOT FOUND",
				row.Findings.Count == 0 ? "" : string.Join(" | ", row.Findings).Replace(",", ";"));
		}
	}

	private sealed record Row(
		string IslandPath,
		string? A7mePath,
		string Via,
		EditorLevel? Level,
		float? GridWorldX,
		string DimensionsMatch,
		int? MeshPageSpan,
		float? PageSpan,
		List<string> Findings);
}
