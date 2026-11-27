using System.Diagnostics;
using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>--read-all &lt;gameFolder&gt; &lt;outDir&gt; [--ext .a,.b] [--limit N] [--workers N]</c>:
/// reads every file of <c>maindata</c> by format and writes
/// <c>formats.tsv</c> (per format: files, nested, decoded, failed, nodes, bytes),
/// <c>extensions.tsv</c> (format × extension), <c>census.tsv</c> (every node path per format:
/// files, occurrences, filesWithValue, example) and <c>failures.tsv</c>.
/// Container members count as files of their own format (<c>nested</c>).
/// </summary>
internal static class ReadAllCommand
{
	internal static int Run(string[] args)
	{
		if (args.Length < 3)
		{
			Console.WriteLine("usage: SequenceCore --read-all <gameFolder> <outDir> [--ext .a,.b] [--limit N] [--workers N]");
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
		string[]? extensions = null;
		int limit = int.MaxValue;
		// Default worker count = the machine's processor count (a device input, not a game value).
		int workers = Environment.ProcessorCount;
		for (int i = 3; i + 1 < args.Length; i += 2)
		{
			switch (args[i].ToLowerInvariant())
			{
				case "--ext":
					extensions = args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
					break;
				case "--limit":
					limit = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
					break;
				case "--workers":
					workers = Math.Max(1, int.Parse(args[i + 1], CultureInfo.InvariantCulture));
					break;
				default:
					Console.WriteLine($"unknown option {args[i]}");
					return 2;
			}
		}
		GameProfile profile = GameInstallLocator.IsInstallOf(game, GameProfiles.Anno117) ? GameProfiles.Anno117 : GameProfiles.Anno1800;
		// The field-type table is traced in the Anno 1800 exe only; Anno 117 keeps raw bytes.
		GameDocumentReader.FieldTypes = ReferenceEquals(profile, GameProfiles.Anno1800) ? FieldTypeTable.Anno1800 : null;
		Console.WriteLine($"field types: {(GameDocumentReader.FieldTypes == null ? "none for this game (raw bytes)" : GameDocumentReader.FieldTypes.Count + " path(s) from the engine serializers")}");
		Console.WriteLine($"read-all  {game}  profile {profile.Id}  workers {workers}");

		// AnnoMods.BBDom prints one "BBDocument loaded in N ms" line per parse; on 400k files that
		// is noise, so those lines (and only those) are dropped from the console.
		TextWriter console = Console.Out;
		Console.SetOut(TextWriter.Synchronized(new DropPrefixWriter(console, "BBDocument loaded in ")));
		Stopwatch clock = Stopwatch.StartNew();
		using MaindataReader reader = new(maindata, profile.FileDb);
		IEnumerable<RdaFileSystemEntry> selected = reader.Entries
			.Where(entry => extensions == null || extensions.Any(e => entry.Path.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
			.Take(limit);
		int total = reader.Entries.Count(entry => extensions == null || extensions.Any(e => entry.Path.EndsWith(e, StringComparison.OrdinalIgnoreCase)));
		Console.WriteLine($"index {reader.Entries.Count:N0} live entries; selected {Math.Min(total, limit):N0}");

		ReadAllCensus census = new();
		using StreamWriter failures = new(Path.Combine(outDir, "failures.tsv"), false, new System.Text.UTF8Encoding(false, false));
		failures.WriteLine("path\tformat\terror");
		int done = 0;
		foreach (GameDocument document in reader.ReadAll(selected, workers))
		{
			foreach (GameDocument doc in document.SelfAndMembers())
			{
				census.Add(doc, nested: !ReferenceEquals(doc, document));
				if (doc.Error != null)
				{
					failures.WriteLine($"{doc.SourcePath}\t{doc.Format}\t{doc.Error.Replace('\t', ' ')}");
				}
			}
			if (++done % 10000 == 0)
			{
				Console.WriteLine($"  {done:N0} file(s)  {clock.Elapsed:hh\\:mm\\:ss}");
			}
		}
		census.Write(outDir);
		Console.WriteLine();
		Console.WriteLine($"{"format",-22} {"files",9} {"nested",9} {"decoded",9} {"failed",7} {"nodes",14} {"paths",8}");
		foreach ((string format, ReadAllCensus.FormatRow row) in census.Formats.OrderByDescending(p => p.Value.Files + p.Value.Nested))
		{
			Console.WriteLine($"{format,-22} {row.Files,9:N0} {row.Nested,9:N0} {row.Decoded,9:N0} {row.Failed,7:N0} {row.Nodes,14:N0} {census.PathCount(format),8:N0}");
		}
		Console.WriteLine($"{done:N0} top-level file(s) in {clock.Elapsed:hh\\:mm\\:ss}  ->  {outDir}");
		return census.Formats.Values.Any(r => r.Failed > 0) ? 1 : 0;
	}
}

/// <summary>Passes every console line through except those that start with one prefix.</summary>
internal sealed class DropPrefixWriter(TextWriter inner, string prefix) : TextWriter
{
	private readonly System.Text.StringBuilder _line = new();

	public override System.Text.Encoding Encoding => inner.Encoding;

	public override void Write(char value)
	{
		if (value == '\n')
		{
			string line = _line.ToString().TrimEnd('\r');
			_line.Clear();
			if (!line.StartsWith(prefix, StringComparison.Ordinal))
			{
				inner.WriteLine(line);
			}
			return;
		}
		_line.Append(value);
	}

	public override void Flush() => inner.Flush();
}

/// <summary>Per-format totals and the node-path census over every decoded tree.</summary>
internal sealed class ReadAllCensus
{
	internal sealed class FormatRow
	{
		public long Files;
		public long Nested;
		public long Decoded;
		public long Failed;
		public long Nodes;
		public long Bytes;
	}

	internal sealed class PathRow
	{
		public long Files;
		public long Occurrences;
		public long FilesWithValue;
		public string? Example;
	}

	public Dictionary<string, FormatRow> Formats { get; } = new(StringComparer.Ordinal);

	private readonly Dictionary<(string Format, string Path), PathRow> _paths = new();

	private readonly Dictionary<(string Format, string Extension), long> _extensions = new();

	public int PathCount(string format) => _paths.Keys.Count(k => k.Format == format);

	public PathRow? Path(string format, string path) => _paths.TryGetValue((format, path), out PathRow? row) ? row : null;

	public void Add(GameDocument document, bool nested)
	{
		if (!Formats.TryGetValue(document.Format, out FormatRow? row))
		{
			row = new FormatRow();
			Formats[document.Format] = row;
		}
		if (nested)
		{
			row.Nested++;
		}
		else
		{
			row.Files++;
		}
		row.Bytes += document.Size;
		if (document.Error == null)
		{
			row.Decoded++;
		}
		else
		{
			row.Failed++;
		}
		string member = document.SourcePath[(document.SourcePath.LastIndexOf('|') + 1)..];
		string extension = System.IO.Path.GetExtension(member).ToLowerInvariant();
		_extensions[(document.Format, extension)] = _extensions.GetValueOrDefault((document.Format, extension)) + 1;

		HashSet<string> seen = new(StringComparer.Ordinal);
		HashSet<string> valued = new(StringComparer.Ordinal);
		foreach (GameNode node in document.Root.DescendantsAndSelf())
		{
			if (node.Kind == GameNodeKind.Document || node.Kind == GameNodeKind.Leaf)
			{
				continue;
			}
			row.Nodes++;
			string key = node.Kind == GameNodeKind.Member ? "*" + System.IO.Path.GetExtension(node.Name).ToLowerInvariant() : node.Path;
			Count(document.Format, key, node.HasValue, node.Preview(), seen, valued);
			foreach ((string name, string value) in node.Attributes)
			{
				Count(document.Format, node.Path + "@" + name, value.Length > 0, value.Length > 60 ? value[..60] : value, seen, valued);
			}
		}
	}

	private void Count(string format, string path, bool hasValue, string example, HashSet<string> seen, HashSet<string> valued)
	{
		if (!_paths.TryGetValue((format, path), out PathRow? row))
		{
			row = new PathRow();
			_paths[(format, path)] = row;
		}
		row.Occurrences++;
		if (seen.Add(path))
		{
			row.Files++;
		}
		if (hasValue)
		{
			if (valued.Add(path))
			{
				row.FilesWithValue++;
			}
			row.Example ??= example;
		}
	}

	public void Write(string outDir)
	{
		static string Clean(string? text) => (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
		List<string> formats = ["format\tfiles\tnested\tdecoded\tfailed\tnodes\tbytes\tpaths"];
		formats.AddRange(Formats.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p =>
			$"{p.Key}\t{p.Value.Files}\t{p.Value.Nested}\t{p.Value.Decoded}\t{p.Value.Failed}\t{p.Value.Nodes}\t{p.Value.Bytes}\t{PathCount(p.Key)}"));
		File.WriteAllLines(System.IO.Path.Combine(outDir, "formats.tsv"), formats);

		List<string> extensions = ["format\textension\tfiles"];
		extensions.AddRange(_extensions.OrderBy(p => p.Key.Format, StringComparer.Ordinal).ThenBy(p => p.Key.Extension, StringComparer.Ordinal)
			.Select(p => $"{p.Key.Format}\t{p.Key.Extension}\t{p.Value}"));
		File.WriteAllLines(System.IO.Path.Combine(outDir, "extensions.tsv"), extensions);

		using StreamWriter census = new(System.IO.Path.Combine(outDir, "census.tsv"), false, new System.Text.UTF8Encoding(false, false));
		census.WriteLine("format\tpath\tfiles\toccurrences\tfilesWithValue\texample");
		foreach (((string format, string path), PathRow row) in _paths.OrderBy(p => p.Key.Format, StringComparer.Ordinal).ThenBy(p => p.Key.Path, StringComparer.Ordinal))
		{
			census.WriteLine($"{format}\t{Clean(path)}\t{row.Files}\t{row.Occurrences}\t{row.FilesWithValue}\t{Clean(row.Example)}");
		}
	}
}
