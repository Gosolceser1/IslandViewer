using System.Diagnostics;
using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>--load &lt;gameFolder&gt; &lt;outDir&gt; &lt;seed&gt;... [--workers N] [--per-seed]</c>: loads each seed and
/// everything it references (<see cref="GameLoader"/>). A seed is a file path, or a path prefix that
/// selects every live file under it (for example one island folder, or <c>data/sessions/islands/</c>).
///
/// <para>Writes <c>references.tsv</c> (source, node path, named, resolved, rule), <c>unresolved.tsv</c>
/// (every name that gave no file, with how often and from where), <c>loaded.tsv</c> (path, format,
/// error) and prints counts by format and by rule. With <c>--per-seed</c> each seed is loaded on its
/// own and <c>seeds.tsv</c> gets one line per seed, which is how the all-island gate is run.</para>
/// </summary>
internal static class LoadCommand
{
	private static void WriteCounts(string path, Dictionary<string, (int Count, string Example)> counts, System.Text.Encoding encoding)
	{
		using StreamWriter w = new(path, false, encoding);
		w.WriteLine("node	count	example");
		foreach ((string node, (int count, string example)) in counts.OrderByDescending(p => p.Value.Count))
		{
			w.WriteLine($"{node}	{count}	{example}");
		}
	}

	private static readonly byte[] RdaMagicAscii = "Resource File V"u8.ToArray();
	private static readonly byte[] RdaMagicUtf16 = System.Text.Encoding.Unicode.GetBytes("Resource File V");

	private static List<string> DiscoverIslandContainers(MaindataReader reader, int workers)
	{
		System.Collections.Concurrent.ConcurrentBag<string> containers = [];
		Parallel.ForEach(reader.Index.Files, new ParallelOptions { MaxDegreeOfParallelism = workers }, entry =>
		{
			Span<byte> head = stackalloc byte[32];
			int n = reader.ReadPrefix(entry, head);
			ReadOnlySpan<byte> got = head[..n];
			if (got.StartsWith(RdaMagicAscii) || got.StartsWith(RdaMagicUtf16))
			{
				containers.Add(entry.Path);
			}
		});
		System.Collections.Concurrent.ConcurrentBag<string> islands = [];
		Parallel.ForEach(containers, new ParallelOptions { MaxDegreeOfParallelism = workers }, path =>
		{
			if (!reader.Index.TryFind(path, out RdaFileSystemEntry entry))
			{
				return;
			}
			try
			{
				using RdaArchive archive = RdaArchive.FromBytes(path, reader.ReadBytes(entry));
				HashSet<string> members = archive.Files.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
				if (members.Contains("rd3d.data") && members.Contains("gamedata.data"))
				{
					islands.Add(path);
				}
			}
			catch (Exception ex) when (ex is InvalidDataException or IOException)
			{
				Console.WriteLine($"NOT FOUND  container {path} did not open as RDA: {ex.Message}");
			}
		});
		return islands.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
	}

	internal static int Run(string[] args)
	{
		if (args.Length < 4)
		{
			Console.WriteLine("usage: SequenceCore --load <gameFolder> <outDir> <seed>|--islands [<seed>...] [--workers N] [--per-seed]");
			return 2;
		}
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string game = Path.GetFullPath(args[1]);
		string maindata = Path.Combine(game, "maindata");
		if (!GameFileDatabase.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {GameFileDatabase.PathOf(maindata)}");
			return 2;
		}
		string outDir = Path.GetFullPath(args[2]);
		Directory.CreateDirectory(outDir);
		// Default worker count = the machine's processor count (a device input, not a game value).
		int workers = Environment.ProcessorCount;
		bool perSeed = false;
		List<string> seedArgs = [];
		for (int i = 3; i < args.Length; i++)
		{
			if (string.Equals(args[i], "--workers", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
			{
				workers = Math.Max(1, int.Parse(args[++i], CultureInfo.InvariantCulture));
			}
			else if (string.Equals(args[i], "--per-seed", StringComparison.OrdinalIgnoreCase))
			{
				perSeed = true;
			}
			else
			{
				seedArgs.Add(args[i].Replace('\\', '/'));
			}
		}
		GameProfile profile = GameInstallLocator.IsInstallOf(game, GameProfiles.Anno117) ? GameProfiles.Anno117 : GameProfiles.Anno1800;
		// The field-type table is traced in the Anno 1800 exe only; Anno 117 keeps raw bytes.
		GameDocumentReader.FieldTypes = ReferenceEquals(profile, GameProfiles.Anno1800) ? FieldTypeTable.Anno1800 : null;
		Console.WriteLine($"field types: {(GameDocumentReader.FieldTypes == null ? "none for this game (raw bytes)" : GameDocumentReader.FieldTypes.Count + " path(s) from the engine serializers")}");
		TextWriter console = Console.Out;
		Console.SetOut(TextWriter.Synchronized(new DropPrefixWriter(console, "BBDocument loaded in ")));
		Stopwatch clock = Stopwatch.StartNew();
		using MaindataReader reader = new(maindata, profile.FileDb);
		Console.WriteLine($"load  {game}  profile {profile.Id}  workers {workers}");
		Dictionary<string, string[]> assetConfigs = GameLoader.ReadAssetConfigs(reader);
		Console.WriteLine($"assets.xml: {assetConfigs.Count:N0} GUID record(s), {assetConfigs.Count(p => p.Value.Length > 0):N0} with a config file  ({clock.Elapsed.TotalSeconds:F0} s)");

		// "--islands": every island container, found from the data instead of typed folders. An island is
		// an RDA container whose members include the two documents the engine opens from it by name:
		// rd3d.data (UTF-16 string 0x1450763e0, loaded at 0x1411764b6 in FUN_1411763e0, the island
		// document list) and gamedata.data (0x1450dda78, loaded at 0x14072f29a). Containers are found by
		// their "Resource File V" header, not by extension or folder.
		if (seedArgs.Remove("--islands"))
		{
			List<string> islands = DiscoverIslandContainers(reader, workers);
			Console.WriteLine($"--islands: {islands.Count:N0} island container(s) found by content (members rd3d.data + gamedata.data)");
			seedArgs.AddRange(islands);
		}
		List<List<string>> groups = [];
		foreach (string seed in seedArgs)
		{
			List<string> files = reader.Index.TryFind(seed, out _)
				? [seed]
				: reader.Index.StartingWith(seed).Select(e => e.Path).ToList();
			if (files.Count == 0)
			{
				Console.WriteLine($"NOT FOUND  seed {seed}");
				return 2;
			}
			if (perSeed)
			{
				// One group per seed file (with --islands, one per island container found by content).
				groups.AddRange(files.Select(f => new List<string> { f }));
				continue;
			}
			if (groups.Count == 0 || perSeed)
			{
				groups.Add([]);
			}
			groups[^1].AddRange(files);
		}
		Console.WriteLine($"{groups.Count} load group(s), {groups.Sum(g => g.Count):N0} seed file(s)");

		UTF8Encoding utf8 = new(false, false);
		using StreamWriter refs = new(Path.Combine(outDir, "references.tsv"), false, utf8);
		using StreamWriter loadedOut = new(Path.Combine(outDir, "loaded.tsv"), false, utf8);
		using StreamWriter seeds = new(Path.Combine(outDir, "seeds.tsv"), false, utf8);
		refs.WriteLine("group\tsource\tnode\tnamed\tresolved\trule");
		loadedOut.WriteLine("group\tpath\tformat\terror");
		seeds.WriteLine("group\tseed\tdocuments\treferences\texact\ttextureMip0\tnotFound\tfailedDocuments");
		Dictionary<string, (int Count, string Example)> unresolved = new(RdaFileSystem.PathComparer);
		Dictionary<string, int> byFormat = new(StringComparer.Ordinal);
		Dictionary<ReferenceRule, int> byRule = [];
		Dictionary<string, (int Count, string Example)> relative = new(StringComparer.Ordinal);
		Dictionary<string, (int Count, string Example)> guidValued = new(StringComparer.Ordinal);
		int totalDocs = 0;
		int failedDocs = 0;
		for (int g = 0; g < groups.Count; g++)
		{
			GameLoader loader = new(reader, reader.Index, assetConfigs, profile.Paths);
			loader.Load(groups[g], workers);
			int groupFailed = 0;
			foreach ((string path, GameDocument doc) in loader.Loaded.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
			{
				foreach (GameDocument d in doc.SelfAndMembers())
				{
					byFormat[d.Format] = byFormat.GetValueOrDefault(d.Format) + 1;
					if (d.Error != null)
					{
						groupFailed++;
					}
					loadedOut.WriteLine($"{g}\t{d.SourcePath}\t{d.Format}\t{d.Error}");
				}
			}
			GameReference[] references = loader.References.ToArray();
			foreach (GameReference r in references.OrderBy(r => r.Source, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.NodePath, StringComparer.Ordinal))
			{
				byRule[r.Rule] = byRule.GetValueOrDefault(r.Rule) + 1;
				refs.WriteLine($"{g}\t{r.Source}\t{r.NodePath}\t{r.Named}\t{r.Resolved}\t{r.Rule}");
				if (r.Rule is ReferenceRule.NotFound or ReferenceRule.GuidNotFound)
				{
					(int count, string example) = unresolved.GetValueOrDefault(r.Named, (0, r.Source + " " + r.NodePath));
					unresolved[r.Named] = (count + 1, example);
				}
			}
			seeds.WriteLine($"{g}\t{groups[g][0]}\t{loader.Loaded.Count}\t{references.Length}\t{references.Count(r => r.Rule == ReferenceRule.Exact)}\t{references.Count(r => r.Rule == ReferenceRule.TextureMip0)}\t{references.Count(r => r.Rule is ReferenceRule.NotFound or ReferenceRule.GuidNotFound)}\t{groupFailed}");
			foreach ((string node, (int count, string example)) in loader.RelativeNames)
			{
				relative[node] = (relative.GetValueOrDefault(node).Count + count, example);
			}
			foreach ((string node, (int count, string example)) in loader.GuidValuedFields)
			{
				guidValued[node] = (guidValued.GetValueOrDefault(node).Count + count, example);
			}
			totalDocs += loader.Loaded.Count;
			failedDocs += groupFailed;
			if (groups.Count > 1)
			{
				Console.WriteLine($"[{g + 1}/{groups.Count}] {groups[g][0]}: {loader.Loaded.Count} file(s), {references.Length} reference(s), {references.Count(r => r.Rule is ReferenceRule.NotFound or ReferenceRule.GuidNotFound)} NOT FOUND");
			}
		}
		using (StreamWriter u = new(Path.Combine(outDir, "unresolved.tsv"), false, utf8))
		{
			u.WriteLine("named\tcount\texample source");
			foreach ((string named, (int count, string example)) in unresolved.OrderByDescending(p => p.Value.Count).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
			{
				u.WriteLine($"{named}\t{count}\t{example}");
			}
		}
		WriteCounts(Path.Combine(outDir, "relative-names.tsv"), relative, utf8);
		WriteCounts(Path.Combine(outDir, "guid-valued-fields.tsv"), guidValued, utf8);
		Console.WriteLine($"  not followed: {relative.Values.Sum(v => v.Count):N0} file name(s) in {relative.Count:N0} field path(s) are not data/ paths (base folder not traced) -> relative-names.tsv");
		Console.WriteLine($"  not followed: {guidValued.Values.Sum(v => v.Count):N0} 4-byte value(s) in {guidValued.Count:N0} field path(s) not named *guid* equal an assets.xml GUID -> guid-valued-fields.tsv");
		Console.WriteLine($"loaded {totalDocs:N0} file(s) in {clock.Elapsed:hh\\:mm\\:ss}; {failedDocs} document(s) with an error");
		foreach ((string format, int count) in byFormat.OrderByDescending(p => p.Value))
		{
			Console.WriteLine($"  {format,-24} {count,8:N0}");
		}
		foreach ((ReferenceRule rule, int count) in byRule.OrderBy(p => p.Key))
		{
			Console.WriteLine($"  references {rule,-12} {count,8:N0}");
		}
		Console.WriteLine($"  distinct NOT FOUND names {unresolved.Count:N0} -> {Path.Combine(outDir, "unresolved.tsv")}");
		return unresolved.Count > 0 || failedDocs > 0 ? 1 : 0;
	}
}
