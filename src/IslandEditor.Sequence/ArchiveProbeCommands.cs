using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>--db-info</c>, <c>--extract</c>, <c>--find</c> and <c>--archive</c>: read-only probes of
/// file.db and of one RDA archive. The argument-count guard and token match stay in <c>Main</c>
/// (guard style A); each method keeps the exact expressions of its original branch, including
/// <c>--extract</c>'s full-path output write versus <c>--archive</c>'s raw output write.
/// </summary>
internal static class ArchiveProbeCommands
{
	/// <summary>Runs <c>--db-info &lt;gameFolder&gt;</c>.</summary>
	internal static int DbInfo(string[] args)
	{
		string dbFolder = Path.GetFullPath(args[1]);
		string dbMaindata = Path.Combine(dbFolder, "maindata");
		if (!Directory.Exists(dbMaindata))
		{
			dbMaindata = dbFolder;
		}
		using GameFileDatabase db = GameFileDatabase.Open(dbMaindata);
		Console.WriteLine($"file.db  version {db.Version}  md5 {db.Md5Hex}");
		Console.WriteLine($"archives {db.Archives.Count:N0}  last '{db.LastArchiveFile}'");
		for (int i = 0; i < db.Archives.Count; i++)
		{
			RdaArchiveStamp stamp = db.Archives[i];
			int live = db.Files.Count(file => file.Archive == i);
			Console.WriteLine($"  {i,2}  {Path.GetFileName(stamp.Path),-14}  {stamp.Length,14:N0} B  {live,8:N0} live record(s)");
		}
		Console.WriteLine($"files {db.Files.Count:N0}  deleted {db.DeletedRecords:N0}  resident {db.ResidentRecords:N0}");
		Dictionary<string, int> duplicates = db.Files
			.GroupBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
			.Where(group => group.Count() > 1)
			.ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
		Console.WriteLine($"distinct paths {db.Files.Select(file => file.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count():N0}  duplicate paths {duplicates.Count:N0}");
		bool sorted = true;
		for (int i = 1; i < db.Files.Count; i++)
		{
			if (RdaFileSystem.PathComparer.Compare(db.Files[i - 1].Path, db.Files[i].Path) > 0)
			{
				sorted = false;
				break;
			}
		}
		Console.WriteLine($"sorted by path {sorted}");
		foreach ((string path, int count) in duplicates.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(20))
		{
			Console.WriteLine($"  x{count}  {path}");
		}
		return 0;
	}

	/// <summary>Runs <c>--extract &lt;gameFolder&gt; &lt;archivePath&gt; &lt;outPath&gt;</c>.</summary>
	internal static int Extract(string[] args)
	{
		string extractFolder = Path.GetFullPath(args[1]);
		string extractMaindata = Path.Combine(extractFolder, "maindata");
		if (!Directory.Exists(extractMaindata))
		{
			extractMaindata = extractFolder;
		}
		using GameFileDatabase extractDb = GameFileDatabase.Open(extractMaindata);
		RdaFileSystem extractIndex = RdaFileSystem.FromFileDatabase(extractDb);
		using RdaFileSystemReader extractReader = extractIndex.OpenReader();
		if (!extractIndex.TryFind(args[2], out RdaFileSystemEntry extractEntry))
		{
			Console.WriteLine($"NOT FOUND  {args[2]}");
			return 1;
		}
		byte[] bytes = extractReader.Read(extractEntry);
		File.WriteAllBytes(Path.GetFullPath(args[3]), bytes);
		Console.WriteLine($"{bytes.Length:N0} B  {args[2]}  ->  {args[3]}");
		return 0;
	}

	/// <summary>Runs <c>--find &lt;gameFolder&gt; &lt;term&gt;</c>.</summary>
	internal static int Find(string[] args)
	{
		string folder = Path.GetFullPath(args[1]);
		string findData = Path.Combine(folder, "maindata");
		if (!Directory.Exists(findData))
		{
			findData = folder;
		}
		using GameFileDatabase findDatabase = GameFileDatabase.Open(findData);
		RdaFileSystem findIndex = RdaFileSystem.FromFileDatabase(findDatabase);
		foreach (RdaFileSystemEntry file in findIndex.Files.Where(entry => entry.Path.Contains(args[2], StringComparison.OrdinalIgnoreCase)))
		{
			Console.WriteLine($"{file.Entry.Size,12:N0}  {file.Path}");
		}
		return 0;
	}

	/// <summary>Runs <c>--archive &lt;archivePath&gt; [entryPath] [outPath]</c>.</summary>
	internal static int Archive(string[] args)
	{
		using RdaArchive archive = RdaArchive.Open(Path.GetFullPath(args[1]));
		if (args.Length >= 3)
		{
			RdaEntry found = archive.Files.FirstOrDefault(e => e.Path.Equals(args[2], StringComparison.OrdinalIgnoreCase));
			if (found.Path == null)
			{
				Console.WriteLine($"NOT FOUND  {args[2]}");
				return 1;
			}
			byte[] bytes = archive.Read(found);
			if (args.Length >= 4)
			{
				File.WriteAllBytes(args[3], bytes);
				Console.WriteLine($"{bytes.Length:N0} B  ->  {args[3]}");
			}
			else
			{
				Console.WriteLine($"{bytes.Length:N0} B  {found.Path}");
			}
			return 0;
		}
		foreach (RdaEntry entry in archive.Files.OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase))
		{
			Console.WriteLine($"{entry.Size,12:N0}  stored {entry.StoredSize,12:N0}  {entry.Flags,-10}  off {entry.Offset,12:N0}  {entry.Path}");
		}
		return 0;
	}
}
