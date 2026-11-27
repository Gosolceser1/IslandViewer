using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --latest-audit &lt;gameFolder&gt;</c>: compares file.db's live records with every
/// archive directory and prints where the island bundles and their pages actually live. The
/// argument-count guard and token match stay in <c>Main</c> (guard style A).
/// </summary>
internal static class LatestAuditCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--latest-audit</c>.</summary>
	internal static int Run(string[] args)
	{
		string latestFolder = Path.GetFullPath(args[1]);
		string latestMaindata = Path.Combine(latestFolder, "maindata");
		if (!Directory.Exists(latestMaindata))
		{
			latestMaindata = latestFolder;
		}
		using GameFileDatabase latestDb = GameFileDatabase.Open(latestMaindata);
		RdaArchiveStamp[] stamps = latestDb.Archives.Select(stamp => RdaArchiveStamp.Of(stamp.Path)).ToArray();
		RdaDirectory[] directories = new RdaDirectory[stamps.Length];
		Parallel.For(0, stamps.Length, i =>
		{
			using RdaByteSource source = RdaByteSource.Map(stamps[i].Path);
			directories[i] = RdaDirectory.Read(source);
		});

		Dictionary<string, List<int>> occurrences = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < directories.Length; i++)
		{
			foreach (RdaEntry entry in directories[i].Entries)
			{
				if (entry.IsDeleted)
				{
					occurrences.Remove(entry.Path);
					continue;
				}
				if (!occurrences.TryGetValue(entry.Path, out List<int>? list))
				{
					list = new List<int>();
					occurrences[entry.Path] = list;
				}
				list.Add(i);
			}
		}

		int checkedFiles = 0;
		int stale = 0;
		int missing = 0;
		int residentSkipped = 0;
		List<string> staleExamples = new();
		foreach (RdaFileSystemEntry file in latestDb.Files)
		{
			if (file.Archive < 0)
			{
				residentSkipped++;
				continue;
			}
			string lookup = file.Path;
			int bar = lookup.LastIndexOf('|');
			if (bar > 0)
			{
				lookup = lookup[..bar];
			}
			checkedFiles++;
			if (!occurrences.TryGetValue(lookup, out List<int>? archives))
			{
				missing++;
				if (staleExamples.Count < 30) staleExamples.Add($"missing-in-archives  {file.Path}");
				continue;
			}
			int newest = archives.Max();
			if (file.Archive != newest)
			{
				stale++;
				if (staleExamples.Count < 30)
				{
					string dbName = file.Archive < stamps.Length ? Path.GetFileName(stamps[file.Archive].Path) : $"resident:{file.Archive}";
					string newestName = Path.GetFileName(stamps[newest].Path);
					staleExamples.Add($"stale  {file.Path}  file.db {dbName}  newest {newestName}  archives [{string.Join(",", archives)}]");
				}
			}
		}

		Console.WriteLine($"archives {stamps.Length:N0}  checked {checkedFiles:N0}  resident skipped {residentSkipped:N0}");
		Console.WriteLine($"stale {stale:N0}  missing {missing:N0}");
		foreach (string example in staleExamples)
		{
			Console.WriteLine($"  {example}");
		}

		int[] bundlesByArchive = new int[stamps.Length];
		int[] pagesByArchive = new int[stamps.Length];
		// No shipped field marks an archive as base or patch; file.db only gives ArchiveFiles
		// order (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md:26-28). So the derived relation is "a page in an archive
		// later than the one that owns its bundle", never a literal archive ordinal.
		Dictionary<string, int> bundleArchiveOf = new(StringComparer.OrdinalIgnoreCase);
		// Island bundles by content (IslandContainers), not by extension.
		IReadOnlySet<string> islandSet;
		RdaFileSystem latestIndex = RdaFileSystem.FromFileDatabase(latestDb);
		using (RdaFileSystemReader latestReader = latestIndex.OpenReader())
		{
			islandSet = IslandContainers.Set(new ArchiveGameDataSource(latestIndex, latestReader));
		}
		foreach (RdaFileSystemEntry file in latestDb.Files)
		{
			if (file.Archive < 0 || !islandSet.Contains(file.Path))
			{
				continue;
			}
			bundlesByArchive[file.Archive]++;
			bundleArchiveOf[Path.GetFileNameWithoutExtension(file.Path)] = file.Archive;
		}
		HashSet<string> laterIslands = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry file in latestDb.Files)
		{
			if (file.Archive < 0 || !file.Path.Contains("/_gamedata/", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			pagesByArchive[file.Archive]++;
			int at = file.Path.IndexOf("/_gamedata/", StringComparison.OrdinalIgnoreCase) + "/_gamedata/".Length;
			int end = file.Path.IndexOf('/', at);
			if (end > at && bundleArchiveOf.TryGetValue(file.Path[at..end], out int bundleArchive) && file.Archive > bundleArchive)
			{
				laterIslands.Add(file.Path[at..end]);
			}
		}
		Console.WriteLine();
		Console.WriteLine("island bundles and pages by archive:");
		for (int i = 0; i < stamps.Length; i++)
		{
			if (bundlesByArchive[i] != 0 || pagesByArchive[i] != 0)
			{
				Console.WriteLine($"  {i,2}  {Path.GetFileName(stamps[i].Path),-14}  {bundlesByArchive[i],5:N0} bundle(s)  {pagesByArchive[i],8:N0} gamedata page(s)");
			}
		}
		Console.WriteLine($"islands with pages in an archive later than their bundle: {laterIslands.Count:N0}  (ArchiveFiles order; no shipped field marks base vs patch)");
		foreach (string laterName in laterIslands.Order(StringComparer.OrdinalIgnoreCase).Take(20))
		{
			Console.WriteLine($"  {laterName}");
		}
		return stale == 0 && missing == 0 ? 0 : 1;
	}
}
