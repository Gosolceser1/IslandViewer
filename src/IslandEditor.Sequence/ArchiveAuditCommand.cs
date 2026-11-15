using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --archive-audit &lt;gameFolder&gt;</c>: compares file.db's live records with the
/// merged archive directories and prints the differences. The exit rule stays unconditional 0, as
/// before: this command reports, it does not gate. The guard and token match stay in <c>Main</c>
/// (guard style A).
/// </summary>
internal static class ArchiveAuditCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--archive-audit</c>.</summary>
	internal static int Run(string[] args)
	{
		string auditFolder = Path.GetFullPath(args[1]);
		string auditMaindata = Path.Combine(auditFolder, "maindata");
		if (!Directory.Exists(auditMaindata))
		{
			auditMaindata = auditFolder;
		}
		using GameFileDatabase auditDb = GameFileDatabase.Open(auditMaindata);
		RdaFileSystem dbIndex = RdaFileSystem.FromFileDatabase(auditDb);
		Console.WriteLine($"file.db {dbIndex.Files.Count:N0} live record(s)");
		RdaFileSystem merged = RdaFileSystem.Build(auditDb.Archives.Select(stamp => stamp.Path).ToArray());
		Console.WriteLine($"merged  {merged.Files.Count:N0} live record(s)");
		int missingInMerge = 0;
		int virtualMembers = 0;
		int extraInMerge = 0;
		int mismatched = 0;
		int resident = 0;
		List<string> examples = new();
		foreach (RdaFileSystemEntry file in dbIndex.Files)
		{
			if (file.Archive < 0)
			{
				resident++;
				continue;
			}
			if (!merged.TryFind(file.Path, out RdaFileSystemEntry other))
			{
				// .a7m|member is a virtual record inside the bundle archive; the merge only
				// lists the bundle file, so the member is expected to be absent there.
				int bar = file.Path.LastIndexOf('|');
				if (bar > 0 && merged.TryFind(file.Path[..bar], out _))
				{
					virtualMembers++;
					continue;
				}
				missingInMerge++;
				if (examples.Count < 30) examples.Add($"missing-in-merge  {file.Path}");
				continue;
			}
			if (file.Archive != other.Archive || file.Entry.Offset != other.Entry.Offset || file.Entry.Size != other.Entry.Size || file.Entry.StoredSize != other.Entry.StoredSize || file.Entry.Flags != other.Entry.Flags)
			{
				mismatched++;
				if (examples.Count < 30)
				{
					string dbArchive = file.Archive < auditDb.Archives.Count ? Path.GetFileName(auditDb.Archives[file.Archive].Path) : $"resident:{file.Archive}";
					string mergeArchive = other.Archive >= 0 && other.Archive < auditDb.Archives.Count ? Path.GetFileName(auditDb.Archives[other.Archive].Path) : $"resident:{other.Archive}";
					examples.Add($"different  {file.Path}  file.db {dbArchive} off {file.Entry.Offset:N0} size {file.Entry.Size:N0}  merge {mergeArchive} off {other.Entry.Offset:N0} size {other.Entry.Size:N0}");
				}
			}
		}
		foreach (RdaFileSystemEntry file in merged.Files)
		{
			if (!dbIndex.TryFind(file.Path, out _))
			{
				extraInMerge++;
				if (examples.Count < 30) examples.Add($"extra-in-merge  {file.Path}");
			}
		}
		Console.WriteLine($"missing in merge {missingInMerge:N0}  virtual .a7m member {virtualMembers:N0}  extra in merge {extraInMerge:N0}  different location {mismatched:N0}  resident skipped {resident:N0}");
		foreach (string example in examples)
		{
			Console.WriteLine($"  {example}");
		}
		return 0;
	}
}
