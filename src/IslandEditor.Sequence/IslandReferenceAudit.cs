using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Every shared file an island's documents name, per document family, and whether a viewer code path
/// actually resolves it.
///
/// <para><b>What it measures.</b> For each shipped island it loads the scene through
/// <see cref="IslandSceneLoader"/> (the same reader the viewer calls), then follows every reference
/// kind the viewer follows — material set, prop descriptors, material documents and their four
/// texture slots, the ambient document's sky cubes / LUT / global graph, the placement chain
/// (<c>assets.xml</c> → <c>.cfg</c> → <c>.prp</c> → <c>.rdm</c> + material textures), and the
/// <c>.tmc</c> <c>GroundObjects</c> prop files. Each reference is resolved with
/// <see cref="IGameDataSource.TryFind"/> and the same path rule the viewer applies, so a count here
/// is a count of what the renderer would actually ask the archive for.</para>
///
/// <para><b>What it also measures.</b> A second scan reads every document the island names and lists
/// every field whose value looks like a game path. Fields with a known reader are marked followed
/// (with the file:line); fields without one are listed as gaps. That is how a reference nobody
/// follows is found without guessing: the field is in the shipped document, and no code path names
/// it.</para>
///
/// <para><b>What it does not do.</b> It never re-derives a value: the paths come from the island's
/// own documents, and a reference that does not resolve is counted, never substituted. The
/// placement chain is walked by <see cref="IslandPlacementAssets"/>, the Sequence-side resolver the
/// linkage audit already uses; the viewer's own walk (<c>PlacementGraphic</c>) additionally applies
/// a unique-basename relocation fallback for <c>.dds</c> stems, so a texture this audit calls
/// unresolved may still bind through that fallback — the report says so where it matters.</para>
/// </summary>
public static partial class IslandReferenceAudit
{

	public static int Run(string gameFolder, string? outPath, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		ReferencedExtensions.Clear();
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

		Totals totals = new();
		Census census = new();
		List<string> rows = new();
		List<string> failures = new();
		int audited = 0;
		// Families the island loader reads directly (island-local, never a shared reference). Seeded so
		// the family table does not report a read family as unreferenced.
		foreach (string local in new[] { ".a7m", ".a7minfo", ".data", ".tmc", ".ctt" })
		{
			ReferencedExtensions.Add(local);
		}
		foreach (string islandPath in islands)
		{
			IslandRun run = new(islandPath, install.Profile, source, totals, census);
			try
			{
				run.Audit();
				audited++;
				foreach (string line in run.CsvRows())
				{
					rows.Add(line);
				}
			}
			catch (Exception ex)
			{
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		Console.WriteLine($"islands {islands.Count:N0}  audited {audited:N0}  failed {failures.Count:N0}");
		foreach ((string kind, KindTotals value) in totals.Rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"  {kind,-26} {value.Total,9:N0} reference(s)  {value.Resolved,9:N0} resolved  {value.Unresolved,7:N0} unresolved");
		}
		Console.WriteLine($"census  {census.Fields.Count:N0} field(s) carry a game path; {census.UnfollowedOccurrences:N0} occurrence(s) have no reader");

		Dictionary<string, FamilyRow> families = Families(index, paths);
		List<(string Path, bool Resolved)> engineInputs = install.Profile.Paths.EngineTextures.All
			.Select(path => (Path: path, Resolved: source.TryFind(path, out _)))
			.ToList();
		if (outPath != null)
		{
			File.WriteAllText(outPath, "island,kind,total,resolved,unresolved\n" + string.Join('\n', rows) + '\n');
			string reportPath = Path.ChangeExtension(outPath, ".md");
			File.WriteAllText(reportPath, Report(islands.Count, audited, failures, totals, census, families, engineInputs));
			string unresolvedPath = Path.ChangeExtension(outPath, ".unresolved.csv");
			File.WriteAllLines(unresolvedPath, new[] { "kind,value,references" }.Concat(
				totals.Unresolved
					.OrderByDescending(pair => pair.Value)
					.ThenBy(pair => pair.Key.Kind, StringComparer.Ordinal)
					.ThenBy(pair => pair.Key.Value, StringComparer.Ordinal)
					.Select(pair => $"{pair.Key.Kind},\"{pair.Key.Value.Replace("\"", "\"\"")}\",{pair.Value}")));
			Console.WriteLine($"csv    -> {outPath}");
			Console.WriteLine($"report -> {reportPath}");
			Console.WriteLine($"unresolved -> {unresolvedPath}");
		}
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

}
