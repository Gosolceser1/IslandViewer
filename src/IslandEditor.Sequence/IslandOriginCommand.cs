using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --island-origin &lt;gameFolder&gt; &lt;islandName&gt;</c>: resolves one island
/// bundle, names the archive that owns it and prints where its pages live. The argument-count guard
/// and token match stay in <c>Main</c> (guard style A).
/// </summary>
internal static class IslandOriginCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--island-origin</c>.</summary>
	internal static int Run(string[] args)
	{
		string originFolder = Path.GetFullPath(args[1]);
		string originMaindata = Path.Combine(originFolder, "maindata");
		if (!Directory.Exists(originMaindata))
		{
			originMaindata = originFolder;
		}
		using GameFileDatabase originDb = GameFileDatabase.Open(originMaindata);
		RdaFileSystem originIndex = RdaFileSystem.FromFileDatabase(originDb);
		IReadOnlyList<string> originIslands;
		using (RdaFileSystemReader originReader = originIndex.OpenReader())
		{
			originIslands = IslandContainers.Find(originIndex, originReader);
		}
		string? originBundle = IslandSelection.Resolve(originIslands, args[2], out string? originProblem);
		if (originBundle == null)
		{
			Console.WriteLine(originProblem);
			return 1;
		}
		GameIsland originIsland = GameIsland.Open(originIndex, originBundle);
		originIndex.TryFind(originBundle, out RdaFileSystemEntry bundleEntry);
		Console.WriteLine($"bundle  archive {bundleEntry.Archive,2} {Path.GetFileName(originDb.Archives[bundleEntry.Archive].Path),-12} off {bundleEntry.Entry.Offset,12:N0}  {originBundle}");
		foreach (IGrouping<int, GameIslandPage> group in originIsland.Pages.GroupBy(page => page.Archive).OrderBy(group => group.Key))
		{
			string name = group.Key >= 0 && group.Key < originDb.Archives.Count ? Path.GetFileName(originDb.Archives[group.Key].Path) : $"resident:{group.Key}";
			Console.WriteLine($"pages   archive {group.Key,2} {name,-12} {group.Count(),5:N0} page(s)  levels {string.Join(",", group.Select(page => page.Level).Distinct().Order())}");
		}
		// No shipped field marks an archive as base or patch: file.db lists them in ArchiveFiles
		// order and the engine trusts that order (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md:26-28). The data-derived
		// statement is therefore only whether a page lives in an archive later than the one that
		// owns the bundle; the archive ordinals themselves are printed per group above.
		int laterPages = originIsland.Pages.Count(page => page.Archive > bundleEntry.Archive);
		Console.WriteLine($"pages in an archive later than the bundle: {laterPages:N0}/{originIsland.Pages.Count:N0}  (ArchiveFiles order; no shipped field marks base vs patch)");
		return 0;
	}
}
