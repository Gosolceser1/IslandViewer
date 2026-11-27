using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --xml-census &lt;gameFolder&gt; &lt;.ext[,.ext...]&gt; &lt;out.tsv&gt;</c>: every element path in
/// every shipped text document of the given types, counted across the whole install.
///
/// <para>The tree is built with the engine's own rule, not a strict XML parser: the shipped text formats
/// (.cfg, .prp, .ifo, .fc, .xml, ...) are the engine's pseudo-XML, where an element closes with a bare
/// <c>&lt;/&gt;</c> and a file may hold several top-level siblings. The engine's tree builder
/// <c>FUN_14008c860</c> tests only the first byte of a tag: '/' pops the current element, anything else
/// opens one (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md 3.1; the same rule XmlAudit.CountPseudoXml counts with).
/// A leaf's text is the characters between its open tag and the next tag.</para>
///
/// <para>Output columns: path, files containing it, occurrences, files with a non-empty value, one
/// example value (first 60 characters). Reading only; nothing is interpreted.</para>
/// </summary>
internal static class XmlCensus
{
	internal static int Run(string[] args)
	{
		if (args.Length < 4)
		{
			Console.WriteLine("usage: SequenceCore --xml-census <gameFolder> <.ext[,.ext...]> <out.tsv>");
			return 2;
		}
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		if (!GameFileDatabase.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {GameFileDatabase.PathOf(maindata)}");
			return 2;
		}
		string[] extensions = args[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		Dictionary<string, Row> rows = new(StringComparer.Ordinal);
		Dictionary<string, (int Files, int Failed)> perType = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			string? ext = extensions.FirstOrDefault(e => entry.Path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
			if (ext == null)
			{
				continue;
			}
			(int files, int failed) = perType.TryGetValue(ext, out var c) ? c : (0, 0);
			byte[] data;
			try
			{
				data = reader.Read(entry);
			}
			catch (Exception)
			{
				perType[ext] = (files + 1, failed + 1);
				continue;
			}
			perType[ext] = (files + 1, failed);
			HashSet<string> seen = new(StringComparer.Ordinal);
			HashSet<string> valued = new(StringComparer.Ordinal);
			foreach ((string path, string value) in Walk(Decode(data), ext))
			{
				if (!rows.TryGetValue(path, out Row? row))
				{
					row = new Row();
					rows[path] = row;
				}
				row.Occurrences++;
				if (seen.Add(path))
				{
					row.Files++;
				}
				if (value.Length > 0)
				{
					if (valued.Add(path))
					{
						row.FilesWithValue++;
					}
					row.Example ??= value.Length > 60 ? value[..60] : value;
				}
			}
		}
		List<string> lines = ["path\tfiles\toccurrences\tfilesWithValue\texample"];
		lines.AddRange(rows.OrderBy(r => r.Key, StringComparer.Ordinal)
			.Select(r => $"{r.Key}\t{r.Value.Files}\t{r.Value.Occurrences}\t{r.Value.FilesWithValue}\t{(r.Value.Example ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ')}"));
		File.WriteAllLines(Path.GetFullPath(args[3]), lines);
		foreach ((string ext, (int files, int failed)) in perType.OrderBy(p => p.Key))
		{
			Console.WriteLine($"{ext,-8} {files,7:N0} file(s)  {failed} read failure(s)");
		}
		Console.WriteLine($"{rows.Count:N0} distinct element path(s) -> {args[3]}");
		return perType.Values.Any(v => v.Failed > 0) ? 1 : 0;
	}

	private sealed class Row
	{
		public int Files;
		public int Occurrences;
		public int FilesWithValue;
		public string? Example;
	}

	private static string Decode(byte[] data)
	{
		if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
		{
			return Encoding.Unicode.GetString(data, 2, data.Length - 2);
		}
		int skip = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
		return Encoding.UTF8.GetString(data, skip, data.Length - skip);
	}

	/// <summary>The engine rule (FUN_14008c860): '/' after '&lt;' pops, anything else opens; '?' and '!' tags are skipped.</summary>
	private static IEnumerable<(string Path, string Value)> Walk(string text, string ext)
	{
		List<string> stack = [ext];
		int i = 0;
		while (i < text.Length)
		{
			int open = text.IndexOf('<', i);
			if (open < 0 || open + 1 >= text.Length)
			{
				yield break;
			}
			int close = text.IndexOf('>', open + 1);
			if (close < 0)
			{
				yield break;
			}
			char first = text[open + 1];
			if (first == '?' || first == '!')
			{
				i = close + 1;
				continue;
			}
			if (first == '/')
			{
				if (stack.Count > 1)
				{
					stack.RemoveAt(stack.Count - 1);
				}
				i = close + 1;
				continue;
			}
			string tag = text[(open + 1)..close];
			bool selfClosing = tag.EndsWith('/');
			int space = tag.IndexOfAny([' ', '\t', '\r', '\n', '/']);
			string name = space >= 0 ? tag[..space] : tag;
			stack.Add(name);
			int next = text.IndexOf('<', close + 1);
			string value = next < 0 ? "" : text[(close + 1)..next].Trim();
			yield return (string.Join('/', stack), value);
			if (selfClosing)
			{
				stack.RemoveAt(stack.Count - 1);
			}
			i = close + 1;
		}
	}
}
