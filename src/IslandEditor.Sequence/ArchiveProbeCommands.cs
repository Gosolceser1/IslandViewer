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

	/// <summary>Runs <c>--archive-grep &lt;gameFolder&gt; &lt;pathTerm&gt; &lt;asciiName&gt;</c>: every archive file whose path contains the term and whose bytes contain the name.</summary>
	internal static int ArchiveGrep(string[] args)
	{
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		using GameFileDatabase db = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(db);
		using RdaFileSystemReader reader = index.OpenReader();
		byte[] needle = System.Text.Encoding.ASCII.GetBytes(args[3]);
		int scanned = 0, hits = 0;
		foreach (RdaFileSystemEntry entry in index.Files.Where(e => e.Path.Contains(args[2], StringComparison.OrdinalIgnoreCase)))
		{
			scanned++;
			byte[] bytes = reader.Read(entry);
			if (bytes.AsSpan().IndexOf(needle) >= 0)
			{
				hits++;
				Console.WriteLine($"HIT  {entry.Path}  {bytes.Length:N0} B");
			}
		}
		Console.WriteLine($"scanned {scanned:N0} file(s) matching '{args[2]}', {hits:N0} contain '{args[3]}'");
		return 0;
	}

	/// <summary>
	/// Runs <c>--prp-type-census &lt;gameFolder&gt;</c>: every shipped <c>.prp</c>'s <c>&lt;Type&gt;</c> string matched against the
	/// engine's 9-name class table at <c>0x1451F17F0</c> (reader <c>0x141f05280</c> field +0x18, selector <c>0x141f06ef0</c>,
	/// ENGINE-READERS-CATALOG.md section 51/52). An absent or unknown Type is the sentinel class 9 (no prop effect).
	/// </summary>
	internal static int PrpTypeCensus(string[] args)
	{
		string[] classes = ["SimplePBR", "Plant", "Grass", "Pebble", "Arctic", "Decal", "Terrain", "Decal Detail", "Impostor"];
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		using GameFileDatabase db = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(db);
		using RdaFileSystemReader reader = index.OpenReader();
		int[] counts = new int[classes.Length + 1];
		Dictionary<string, int> unknown = new(StringComparer.Ordinal);
		int absent = 0, multiple = 0, files = 0;
		System.Text.RegularExpressions.Regex tag = new(@"<Type>\s*([^<]*?)\s*</(?:Type)?>", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		foreach (RdaFileSystemEntry entry in index.Files.Where(e => e.Path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase)))
		{
			files++;
			string text = System.Text.Encoding.Latin1.GetString(reader.Read(entry));
			System.Text.RegularExpressions.MatchCollection matches = tag.Matches(text);
			if (matches.Count > 1) multiple++;
			if (matches.Count == 0) { absent++; counts[classes.Length]++; continue; }
			string type = matches[0].Groups[1].Value;
			int cls = Array.IndexOf(classes, type);
			if (cls < 0) { counts[classes.Length]++; unknown[type] = unknown.GetValueOrDefault(type) + 1; continue; }
			counts[cls]++;
		}
		Console.WriteLine($"prp-type-census: {files:N0} .prp file(s)");
		for (int i = 0; i < classes.Length; i++) Console.WriteLine($"  class {i}  {classes[i],-13} {counts[i],7:N0}");
		Console.WriteLine($"  class 9  sentinel      {counts[classes.Length],7:N0}  ({absent:N0} without <Type>, {unknown.Values.Sum():N0} unknown)");
		foreach ((string type, int count) in unknown.OrderByDescending(pair => pair.Value)) Console.WriteLine($"    unknown '{type}' {count:N0}");
		Console.WriteLine($"  files with more than one <Type> tag (first one counted): {multiple:N0}");
		return 0;
	}

	/// <summary>
	/// Runs <c>--fxo-family &lt;gameFolder&gt; &lt;data/shaders/fx/name.fx&gt;</c>: every shipped variant whose hash2 is the
	/// MD5 of that <c>.fx</c> (FxoFamily rule), with its defines, techniques, passes and root parameters.
	/// </summary>
	internal static int FxoFamily(string[] args)
	{
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		using GameFileDatabase db = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(db);
		using RdaFileSystemReader reader = index.OpenReader();
		if (!index.TryFind(args[2], out RdaFileSystemEntry fxEntry))
		{
			Console.WriteLine($"NOT FOUND  {args[2]}");
			return 1;
		}
		string hash2 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(reader.Read(fxEntry)));
		int variants = 0;
		foreach (RdaFileSystemEntry entry in index.Files.Where(e => e.Path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)
			&& Path.GetFileNameWithoutExtension(e.Path).Split('_') is { Length: 3 } parts && string.Equals(parts[1], hash2, StringComparison.OrdinalIgnoreCase)))
		{
			variants++;
			IslandEditor.Formats.Effects.FxoDocument document = IslandEditor.Formats.Effects.FxoDocument.Read(reader.Read(entry), IslandEditor.Core.Games.GameProfiles.Anno1800.FileDb, entry.Path);
			Console.WriteLine($"== {entry.Path}");
			Console.WriteLine($"   globals: {string.Join(" ", document.GlobalDefines)}");
			Console.WriteLine($"   locals : {string.Join(" ", document.LocalDefines)}");
			foreach (IslandEditor.Formats.Effects.FxoTechnique technique in document.Techniques)
			{
				string passes = string.Join("; ", technique.Passes.Select(pass => $"VS {pass.VertexShader} PS {pass.PixelShader} blocks [{string.Join(",", pass.StateBlocks)}]"));
				string parameters = string.Join(" | ", technique.Parameters.Select(p => $"type {p.Type} vis {p.Visibility} {string.Join(",", p.Raw.Where(kv => kv.Key is "Register" or "Space").Select(kv => kv.Key + "=" + kv.Value[0]))} {string.Join(",", p.Ranges.Select(r => $"r{r.Type}:{r.BaseRegister}+{r.Count}@{r.Space}"))}"));
				Console.WriteLine($"   technique {technique.Name}: {technique.Passes.Count} pass(es) {passes}; root {parameters}");
			}
			// --bindings: the RDEF of every pass entry point (name, kind, register, space) and each cbuffer's variables.
			if (args.Contains("--bindings", StringComparer.OrdinalIgnoreCase))
			{
				IslandEditor.Formats.Effects.FxoEffectFile effect = IslandEditor.Formats.Effects.FxoEffect.Read(reader.Read(entry));
				foreach (string stage in document.Techniques.SelectMany(t => t.Passes).SelectMany(p => new[] { p.VertexShader, p.PixelShader }).Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal))
				{
					if (effect.Find(stage)?.Dxbc is not { } dxbc) { Console.WriteLine($"   rdef {stage}: NOT FOUND"); continue; }
					var bindings = IslandEditor.Formats.Effects.DxbcShader.ReadBindings(dxbc);
					Console.WriteLine($"   rdef {stage}: {string.Join(", ", bindings.Bindings.Select(b => $"{b.Name}:{b.Kind}@{b.BindPoint}s{b.Space}"))}");
					foreach (var buffer in bindings.Buffers)
					{
						Console.WriteLine($"     cbuffer {buffer.Name}: {string.Join(", ", (buffer.Variables ?? []).Select(v => $"{v.Name}@{v.Offset}/{v.Size}"))}");
					}
				}
			}
		}
		Console.WriteLine($"{variants} variant(s) with hash2 {hash2}");
		return variants > 0 ? 0 : 1;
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

	/// <summary>Runs <c>--archive-cat &lt;gameFolder&gt; &lt;entryPath&gt; [outPath]</c>: the bytes of one archived file.</summary>
	internal static int ArchiveCat(string[] args)
	{
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		using GameFileDatabase db = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(db);
		using RdaFileSystemReader reader = index.OpenReader();
		RdaFileSystemEntry entry = index.Files.FirstOrDefault(e => e.Path.Equals(args[2], StringComparison.OrdinalIgnoreCase));
		if (entry.Path == null)
		{
			Console.WriteLine($"NOT FOUND  {args[2]}");
			return 1;
		}
		byte[] bytes = reader.Read(entry);
		if (args.Length >= 4)
		{
			File.WriteAllBytes(args[3], bytes);
			Console.WriteLine($"{bytes.Length:N0} B  ->  {args[3]}");
		}
		else
		{
			Console.WriteLine(System.Text.Encoding.Latin1.GetString(bytes));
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
