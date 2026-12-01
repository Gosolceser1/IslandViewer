using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence.Discovery;

/// <summary>
/// <c>SequenceCore --inventory &lt;gameFolder&gt; [out.tsv]</c> — step 2 of the data-driven runtime: discover every file the
/// install holds, for Anno 1800 and Anno 117 alike, without a list of names.
///
/// <para>Three views, compared instead of merged away:</para>
/// <list type="number">
/// <item><b>Engine index</b> — the install's own <c>file.db</c> (<see cref="GameFileDatabase"/>): the live entries the
/// engine maps, its deleted / memory-resident / unlocated records, and every tag or record attribute the parser
/// does not consume.</item>
/// <item><b>Archive directories</b> — each archive's own member table (<see cref="RdaDirectory"/>), so a path present in
/// several archives (which copy the index points at), a member the index never maps (unreachable by the engine) and
/// an index entry whose archive lacks it are all visible. <see cref="RdaFileSystem.Merge"/> discards these.</item>
/// <item><b>Loose files</b> — everything on disk under the install root that is not an archive, plus whether a
/// <c>test_data</c> root exists (the engine's texture resolver only uses it under a debug setting,
/// <c>G+0xc0</c>, Anno 1800 <c>sub_141ebca50</c>).</item>
/// </list>
/// <para>Formats are inventoried by extension and by the first bytes of sampled members (container detection);
/// nothing is decoded here.</para>
/// </summary>
public static class AssetInventory
{
	private const int MagicSamplesPerExtension = 3;
	private const int MagicBytes = 24;

	public static int Run(string gameFolder, string? outPath)
	{
		GameInstall install = GameInstall.Detect(gameFolder);
		string archiveFolder = install.ArchiveFolder;
		string installRoot = Directory.GetParent(archiveFolder)?.FullName ?? archiveFolder;
		string tsvPath = outPath ?? Path.Combine("work", "engine", $"inventory-{install.Profile.Id}.tsv");
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(tsvPath))!);
		List<string> report = [];
		void Line(string text)
		{
			report.Add(text);
			Console.WriteLine($"inventory  {text}");
		}

		Line($"game {install.Profile.Id}, install root {installRoot}, archive folder {archiveFolder}");

		// 1. Engine index.
		if (!GameFileDatabase.Exists(archiveFolder))
		{
			Line($"ENGINE INDEX NOT FOUND: no {GameFileDatabase.DatabaseFileName} in {archiveFolder}; this inventory needs the engine's own index");
			return 1;
		}
		using GameFileDatabase database = GameFileDatabase.Open(archiveFolder);
		Line($"engine index {Path.GetFileName(database.Path)} v{database.Version}: {database.Files.Count:N0} live entries, {database.DeletedRecords:N0} deleted, {database.ResidentRecords:N0} memory-resident in {database.ResidentBuffers.Count} buffer(s), {database.UnlocatedRecords:N0} without a location, {database.Archives.Count} archive(s)");
		Line(database.SkippedTags.Count == 0
			? "engine index: every tag consumed"
			: "engine index tags NOT consumed (subtrees skipped): " + string.Join(", ", database.SkippedTags.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} x{pair.Value:N0}")));
		Line(database.UnreadRecordAttributes.Count == 0
			? "engine index: every file-record attribute read"
			: "engine index file-record attributes NOT read: " + string.Join(", ", database.UnreadRecordAttributes.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} x{pair.Value:N0}")));
		for (int i = 0; i < database.ArchiveNames.Count; i++)
		{
			string named = database.ArchiveNames[i];
			string resolved = database.Archives[i].Path;
			bool exists = File.Exists(resolved);
			if (!exists || !string.Equals(Path.GetFileName(named), named.Replace('\\', '/').Split('/')[^1], StringComparison.OrdinalIgnoreCase) || named.Replace('\\', '/').Count(c => c == '/') > 1)
			{
				Line($"archive {i}: index name '{named}' -> {resolved}{(exists ? "" : " MISSING ON DISK")}");
			}
		}

		// 2. Archive directories.
		RdaDirectory?[] directories = new RdaDirectory?[database.Archives.Count];
		string?[] directoryErrors = new string?[database.Archives.Count];
		Parallel.For(0, directories.Length, index =>
		{
			try
			{
				using RdaByteSource source = RdaByteSource.Map(database.Archives[index].Path);
				directories[index] = RdaDirectory.Read(source);
			}
			catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				directoryErrors[index] = $"{exception.GetType().Name}: {exception.Message}";
			}
		});
		for (int i = 0; i < directoryErrors.Length; i++)
		{
			if (directoryErrors[i] != null)
			{
				Line($"archive {i} {Path.GetFileName(database.Archives[i].Path)} UNREADABLE: {directoryErrors[i]}");
			}
		}
		// path -> archives holding a live member / a deletion marker.
		Dictionary<string, List<int>> live = new(RdaFileSystem.PathComparer);
		Dictionary<string, List<int>> deletedIn = new(RdaFileSystem.PathComparer);
		long members = 0;
		for (int a = 0; a < directories.Length; a++)
		{
			if (directories[a] is not { } directory)
			{
				continue;
			}
			foreach (RdaEntry entry in directory.Entries)
			{
				members++;
				Dictionary<string, List<int>> map = entry.IsDeleted ? deletedIn : live;
				if (!map.TryGetValue(entry.Path, out List<int>? list))
				{
					map[entry.Path] = list = [];
				}
				list.Add(a);
			}
		}
		HashSet<string> indexed = new(database.Files.Select(file => file.Path), RdaFileSystem.PathComparer);
		int multiCopy = live.Count(pair => pair.Value.Count > 1);
		List<string> unreachable = live.Keys.Where(path => !indexed.Contains(path)).Order(RdaFileSystem.PathComparer).ToList();
		// A path "container|member" is a member inside a nested container (e.g. an island .a7m); its holder is the
		// container's own archive member.
		static string HolderPath(string path) => path.Contains('|') ? path[..path.IndexOf('|')] : path;
		int nestedIndexed = database.Files.Count(file => file.Path.Contains('|'));
		List<RdaFileSystemEntry> indexMissing = database.Files
			.Where(file => file.Archive >= 0 && (!live.TryGetValue(HolderPath(file.Path), out List<int>? holders) || !holders.Contains(file.Archive)))
			.ToList();
		Line($"archive directories: {members:N0} member record(s) across {directories.Count(d => d != null)} readable archive(s); {live.Count:N0} distinct live paths, {deletedIn.Count:N0} with a deletion marker");
		Line($"paths held by more than one archive: {multiCopy:N0} (the index names which copy the engine reads)");
		Line($"archive members the engine index never maps (unreachable): {unreachable.Count:N0}" + (unreachable.Count > 0 ? " - e.g. " + string.Join(", ", unreachable.Take(5)) : ""));
		Line($"index entries naming a member inside a nested container (container|member): {nestedIndexed:N0}");
		Line($"index entries whose archive does not hold that member (or its container): {indexMissing.Count:N0}" + (indexMissing.Count > 0 ? " - e.g. " + string.Join(", ", indexMissing.Take(5).Select(file => $"{file.Path} (archive {file.Archive})")) : ""));

		// 3. Formats: extension census + magic samples (container detection).
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		Dictionary<string, (int Count, long Bytes)> byExtension = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry file in database.Files)
		{
			string extension = ExtensionOf(file.Path);
			(int count, long bytes) = byExtension.GetValueOrDefault(extension);
			byExtension[extension] = (count + 1, bytes + file.Entry.Size);
		}
		Dictionary<string, string> containers = new(StringComparer.OrdinalIgnoreCase);
		foreach (IGrouping<string, RdaFileSystemEntry> group in database.Files.GroupBy(file => ExtensionOf(file.Path), StringComparer.OrdinalIgnoreCase))
		{
			HashSet<string> kinds = [];
			foreach (RdaFileSystemEntry file in group.Take(MagicSamplesPerExtension))
			{
				byte[] prefix = new byte[MagicBytes];
				try
				{
					int read = reader.ReadPrefix(file, prefix);
					kinds.Add(Classify(prefix.AsSpan(0, read)));
				}
				catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
				{
					kinds.Add($"UNREADABLE ({exception.GetType().Name})");
				}
			}
			containers[group.Key] = string.Join(" / ", kinds.Order(StringComparer.Ordinal));
		}
		Line($"formats: {byExtension.Count} extension(s) in the engine index");
		foreach ((string extension, (int count, long bytes)) in byExtension.OrderByDescending(pair => pair.Value.Count))
		{
			Line($"  {extension,-14} {count,9:N0} file(s) {bytes / 1048576.0,12:N1} MiB  content: {containers.GetValueOrDefault(extension, "-")}");
		}

		// Nested containers: open every indexed file whose content is an RDA or ZIP container and list its members.
		HashSet<string> containerExtensions = new(containers.Where(pair => pair.Value.Contains("RDA container") || pair.Value.Contains("ZIP container")).Select(pair => pair.Key), StringComparer.OrdinalIgnoreCase);
		HashSet<string> indexedNested = new(database.Files.Where(file => file.Path.Contains('|')).Select(file => file.Path), RdaFileSystem.PathComparer);
		Dictionary<string, int> nestedByExtension = new(StringComparer.OrdinalIgnoreCase);
		int containersOpened = 0, containersFailed = 0, nestedMembers = 0, nestedNotIndexed = 0, nestedContainers = 0;
		foreach (RdaFileSystemEntry file in database.Files.Where(file => !file.Path.Contains('|') && containerExtensions.Contains(ExtensionOf(file.Path))))
		{
			try
			{
				byte[] bytes = reader.Read(file);
				List<string> names = [];
				if (bytes.AsSpan().StartsWith("PK"u8))
				{
					using System.IO.Compression.ZipArchive zip = new(new MemoryStream(bytes), System.IO.Compression.ZipArchiveMode.Read);
					names.AddRange(zip.Entries.Where(entry => entry.Length > 0 || !entry.FullName.EndsWith('/')).Select(entry => entry.FullName));
				}
				else
				{
					using RdaByteSource nested = RdaByteSource.FromBytes(file.Path, bytes);
					RdaDirectory directory = RdaDirectory.Read(nested);
					names.AddRange(directory.Entries.Where(entry => !entry.IsDeleted).Select(entry => entry.Path));
				}
				containersOpened++;
				foreach (string name in names)
				{
					nestedMembers++;
					string extension = ExtensionOf(name);
					nestedByExtension[extension] = nestedByExtension.GetValueOrDefault(extension) + 1;
					if (!indexedNested.Contains($"{file.Path}|{name}"))
					{
						nestedNotIndexed++;
					}
					// Container types are the extensions whose sampled content was an RDA/ZIP container (above), not a typed list.
					if (containerExtensions.Contains(extension))
					{
						nestedContainers++;
					}
				}
			}
			catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
			{
				containersFailed++;
				if (containersFailed <= 5)
				{
					Line($"nested container UNREADABLE {file.Path}: {exception.GetType().Name}: {exception.Message}");
				}
			}
		}
		Line($"nested containers ({string.Join(", ", containerExtensions.Order(StringComparer.Ordinal))}): {containersOpened:N0} opened, {containersFailed:N0} unreadable; {nestedMembers:N0} member(s), {nestedNotIndexed:N0} of them not mapped by the engine index as container|member, {nestedContainers:N0} member(s) that are themselves containers");
		Line("  nested member types: " + string.Join(", ", nestedByExtension.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value:N0}")));

		// 4. Loose files.
		Dictionary<string, int> loose = new(StringComparer.OrdinalIgnoreCase);
		int looseCount = 0;
		foreach (string file in EnumerateFilesSafe(installRoot))
		{
			string extension = ExtensionOf(file);
			if (extension is ".rda")
			{
				continue;
			}
			loose[extension] = loose.GetValueOrDefault(extension) + 1;
			looseCount++;
		}
		Line($"loose files under the install root (not in archives): {looseCount:N0} - " + string.Join(", ", loose.OrderByDescending(pair => pair.Value).Take(15).Select(pair => $"{pair.Key} {pair.Value:N0}")));
		bool testData = Directory.Exists(Path.Combine(installRoot, "test_data")) || Directory.Exists(Path.Combine(archiveFolder, "test_data"));
		Line($"test_data root on disk: {(testData ? "present" : "absent")} ({(install.Profile.Id == GameId.Anno1800 ? "Anno 1800 resolves textures there only under a debug setting, G+0xc0, sub_141ebca50" : "whether this game's engine reads loose files there is NOT traced")})");
		if (loose.Count > 0)
		{
			Line($"loose files: whether the {install.Profile.Id} engine reads any loose file outside its archives is NOT traced; listed for the registry, not assumed loaded");
		}

		// Full table.
		using (StreamWriter writer = new(tsvPath, false, new UTF8Encoding(false)))
		{
			writer.WriteLine("path\textension\tindex_archive\tsize\tstored\tflags\tarchives_holding\tstatus");
			foreach (RdaFileSystemEntry file in database.Files)
			{
				List<int> holders = live.GetValueOrDefault(HolderPath(file.Path)) ?? [];
				string status = file.Archive < 0 ? "resident" : holders.Contains(file.Archive) ? (holders.Count > 1 ? "live (multi-copy)" : "live") : "INDEX-MISSING";
				writer.WriteLine($"{file.Path}\t{ExtensionOf(file.Path)}\t{file.Archive}\t{file.Entry.Size}\t{file.Entry.StoredSize}\t{file.Entry.Flags}\t{string.Join(",", holders)}\t{status}");
			}
			foreach (string path in unreachable)
			{
				writer.WriteLine($"{path}\t{ExtensionOf(path)}\t-1\t\t\t\t{string.Join(",", live[path])}\tUNREACHABLE");
			}
		}
		File.WriteAllLines(Path.ChangeExtension(tsvPath, ".txt"), report);
		Console.WriteLine($"inventory  -> {tsvPath} (+ .txt summary)");
		return 0;
	}

	private static string ExtensionOf(string path)
	{
		string extension = Path.GetExtension(path);
		return extension.Length == 0 ? "(none)" : extension.ToLowerInvariant();
	}

	/// <summary>First bytes -> container/encoding kind. Signatures are the formats' own magic values.</summary>
	private static string Classify(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length == 0)
		{
			return "empty";
		}
		if (bytes.StartsWith("PK\u0003\u0004"u8))
		{
			return "ZIP container";
		}
		if (bytes.StartsWith("Resource File V2.2"u8))
		{
			return "RDA container";
		}
		if (bytes.StartsWith("DDS "u8))
		{
			return "DDS";
		}
		if (bytes.StartsWith("\u0089PNG"u8))
		{
			return "PNG";
		}
		if (bytes.StartsWith("RIFF"u8))
		{
			return "RIFF";
		}
		if (bytes.StartsWith("DXBC"u8))
		{
			return "DXBC";
		}
		if (bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) || bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
		{
			return "text (BOM)";
		}
		if (bytes[0] == (byte)'<')
		{
			return "XML/text";
		}
		int printable = 0;
		foreach (byte b in bytes)
		{
			if (b is >= 0x20 and < 0x7f or (byte)'\r' or (byte)'\n' or (byte)'\t')
			{
				printable++;
			}
		}
		return printable == bytes.Length ? "text" : $"binary {Convert.ToHexString(bytes[..Math.Min(4, bytes.Length)])}";
	}

	private static IEnumerable<string> EnumerateFilesSafe(string root)
	{
		Stack<string> pending = new([root]);
		while (pending.Count > 0)
		{
			string folder = pending.Pop();
			string[] files, folders;
			try
			{
				files = Directory.GetFiles(folder);
				folders = Directory.GetDirectories(folder);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"inventory  loose folder UNREADABLE {folder}: {exception.Message}");
				continue;
			}
			foreach (string file in files)
			{
				yield return file;
			}
			foreach (string sub in folders)
			{
				pending.Push(sub);
			}
		}
	}
}
