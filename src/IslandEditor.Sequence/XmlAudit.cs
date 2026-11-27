using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Parses every <c>.xml</c> the archive ships and reports whether the whole tree came through.
///
/// <para>An XML file that loads without throwing can still be read incompletely: a reader may look at
/// one subtree and ignore the rest, or a decode may stop at the first entity it does not handle. This
/// audit therefore records, per file, the number of elements, attributes and the maximum depth from a
/// full <see cref="XDocument"/> load, and cross-checks the element count against an independent
/// token-level count of start tags in the raw text. A file whose two counts disagree is reported: that
/// is the only signal that a tree was truncated or that the text is not what the parser thinks.</para>
/// </summary>
public static class XmlAudit
{
	public static int Run(string gameFolder, string? outPath, int? archiveFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {maindata} — reading {gameFolder} as the archive root");
			maindata = gameFolder;
		}

		if (!GameFileDatabase.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {GameFileDatabase.PathOf(maindata)}");
			return 2;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		if (archiveFilter is { } filter && (filter < 0 || filter >= database.ArchiveNames.Count))
		{
			Console.WriteLine($"archive index {filter} is outside 0..{database.ArchiveNames.Count - 1}");
			return 2;
		}

		List<string> csv = new() { "path,archive,bytes,elements,attributes,maxDepth,rawStartTags,root,status" };
		int files = 0, parsed = 0, failed = 0, mismatch = 0, unbalanced = 0, empty = 0;
		long bytes = 0;
		List<string> problems = new();
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			if (!entry.Path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (archiveFilter is { } only && entry.Archive != only)
			{
				continue;
			}
			files++;
			byte[] data;
			try
			{
				data = reader.Read(entry);
			}
			catch (Exception ex)
			{
				failed++;
				problems.Add($"  READ FAIL  {entry.Path}: {ex.GetType().Name}: {ex.Message}");
				csv.Add($"\"{entry.Path}\",{entry.Archive},0,0,0,0,0,,read-failed");
				continue;
			}
			bytes += data.Length;

			string text = Decode(data, out string encoding);
			int rawStartTags = CountStartTags(text);
			try
			{
				using StringReader stringReader = new(text);
				using XmlReader xmlReader = XmlReader.Create(stringReader, new XmlReaderSettings
				{
					DtdProcessing = DtdProcessing.Ignore,
					XmlResolver = null,
					IgnoreWhitespace = false,
					IgnoreComments = false,
				});
				XDocument document = XDocument.Load(xmlReader, LoadOptions.SetLineInfo);
				int elements = 0, attributes = 0, maxDepth = 0;
				foreach (XElement element in document.Root?.DescendantsAndSelf() ?? [])
				{
					elements++;
					attributes += element.Attributes().Count();
					int depth = element.Ancestors().Count();
					if (depth > maxDepth) maxDepth = depth;
				}
				parsed++;
				// The raw count sees "<Name" for every start tag, including self-closing ones; a
				// difference of more than the XML declaration and processing instructions means the
				// parser did not see the same tree the bytes contain.
				int delta = rawStartTags - elements;
				string status = delta == 0 ? "ok" : "count-differs";
				if (delta != 0)
				{
					mismatch++;
					problems.Add($"  COUNT     {entry.Path}: {elements} element(s) parsed vs {rawStartTags} start tag(s) in the bytes ({encoding})");
				}
				csv.Add($"\"{entry.Path}\",{entry.Archive},{data.Length},{elements},{attributes},{maxDepth},{rawStartTags},\"{document.Root?.Name.LocalName}\",{status}");
			}
			catch (XmlException)
			{
				// The shipped "xml" is the engine's pseudo-XML, not XML: every element closes with a bare
				// </> and a file may carry several top-level siblings, so a strict parser rejects it by
				// design. The engine's own tree builder FUN_14008c860 tests only the first byte of the
				// tag — '/' pops, anything else opens (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §3.1, PropDescriptor.Parse).
				// Count with that rule and report the dialect, rather than calling the file broken.
				(int nodes, int maxDepth, int openDepth, bool unterminated, bool malformed) = CountPseudoXml(text);
				parsed++;
				int delta = rawStartTags - nodes;
				// Two dialects reach this path: the engine's (every element closes with a bare </>)
				// and standard XML that a strict parser rejects only for having several top-level
				// roots (camera.xml). Name which one, so "pseudo-XML" is not claimed for a file that
				// simply has more than one root.
				bool engineDialect = text.Contains("</>", StringComparison.Ordinal);
				// The strict side counts Ancestors() (root = 0); the stack counts the root as 1.
				int reportedDepth = Math.Max(0, maxDepth - 1);
				string status = nodes == 0
					? "empty"
					: unterminated || openDepth != 0 || malformed
						? "unbalanced"
						: delta != 0 ? "count-differs"
						: engineDialect ? "ok-pseudo-xml" : "ok-multi-root";
				if (status == "empty")
				{
					empty++;
					problems.Add($"  EMPTY     {entry.Path}: no element in the bytes ({encoding})");
				}
				else if (status == "unbalanced")
				{
					unbalanced++;
					problems.Add($"  UNBALANCED {entry.Path}: {(unterminated ? "a '<' has no '>'" : malformed ? "a close does not match the open element" : $"{openDepth} element(s) left open")} ({encoding})");
				}
				else if (delta != 0)
				{
					mismatch++;
					problems.Add($"  COUNT     {entry.Path}: {nodes} node(s) from the pseudo-XML rule vs {rawStartTags} start tag(s) in the bytes ({encoding})");
				}
				// attributes is not measured on this path: an empty cell, never a plausible 0.
				csv.Add($"\"{entry.Path}\",{entry.Archive},{data.Length},{nodes},,{reportedDepth},{rawStartTags},,{status}");
			}
		}

		Console.WriteLine($"xml files {files:N0}  parsed {parsed:N0}  parse-failed {failed:N0}  count-differs {mismatch:N0}  unbalanced {unbalanced:N0}  empty {empty:N0}  bytes {bytes:N0}");
		foreach (string line in problems.Take(40))
		{
			Console.WriteLine(line);
		}
		if (problems.Count > 40)
		{
			Console.WriteLine($"  … {problems.Count - 40} more in the csv");
		}
		if (outPath != null)
		{
			File.WriteAllLines(outPath, csv);
			Console.WriteLine($"csv    -> {outPath}");
		}
		if (files == 0)
		{
			Console.WriteLine(archiveFilter is { } emptyFilter
				? $"no .xml in archive {emptyFilter}"
				: "no .xml in the data source");
		}
		// An empty selection is a failure in both cases: nothing was audited, so nothing is proven.
		return files > 0 && failed == 0 && mismatch == 0 && unbalanced == 0 && empty == 0 ? 0 : 1;
	}

	private static string Decode(byte[] data, out string encoding)
	{
		if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
		{
			encoding = "utf-8-bom";
			return Encoding.UTF8.GetString(data, 3, data.Length - 3);
		}
		if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
		{
			encoding = "utf-16le-bom";
			return Encoding.Unicode.GetString(data, 2, data.Length - 2);
		}
		if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
		{
			encoding = "utf-16be-bom";
			return Encoding.BigEndianUnicode.GetString(data, 2, data.Length - 2);
		}
		// No BOM: a BOM-less UTF-16LE document interleaves NULs, which an ASCII probe hides. Detect
		// that form directly; anything else is UTF-8 and a mis-declared encoding is reported by the
		// parse, not guessed here.
		if (data.Length >= 2 && data[0] != 0 && data[1] == 0)
		{
			encoding = "utf-16le-no-bom";
			return Encoding.Unicode.GetString(data);
		}
		encoding = "utf-8";
		return Encoding.UTF8.GetString(data);
	}

	/// <summary>
	/// Counts nodes with the engine's own tag rule: a tag whose first character is <c>/</c> closes the
	/// current element, anything else opens one (<c>FUN_14008c860</c>: <c>if (*pcVar4 != '/') goto
	/// &lt;open&gt;; else pop</c>). Returns the node count, the maximum nesting depth, the depth left
	/// open at the end, and whether a <c>&lt;</c> had no closing <c>&gt;</c>.
	///
	/// <para>The last two are the structural signal the count alone cannot give: a document truncated
	/// at a tag boundary has the same number of start tags on both sides, so only an unterminated tag
	/// or a non-zero open depth distinguishes "complete" from "cut in half".</para>
	/// </summary>
	internal static (int Nodes, int MaxDepth, int OpenDepth, bool Unterminated, bool Malformed) CountPseudoXml(string text)
	{
		int nodes = 0, maxDepth = 0, index = 0;
		bool unterminated = false, malformed = false;
		Stack<string> open = new();
		while (index < text.Length)
		{
			int tagStart = text.IndexOf('<', index);
			if (tagStart < 0)
			{
				break;
			}
			int tagEnd = text.IndexOf('>', tagStart);
			if (tagEnd < 0)
			{
				unterminated = true;
				break;
			}
			string tag = text[(tagStart + 1)..tagEnd].Trim();
			index = tagEnd + 1;
			if (tag.Length == 0)
			{
				continue;
			}
			// A self-closing tag (<Tag/>) is a node with no body. The shipped data uses both close
			// forms: every engine-dialect element ends with a bare </>, while the standard-syntax
			// documents (camera.xml) use /> and may still carry several top-level roots.
			bool selfClosing = tag.Length > 1 && tag[^1] == '/';
			if (selfClosing)
			{
				tag = tag[..^1].TrimEnd();
				if (tag.Length == 0)
				{
					continue;
				}
			}
			if (tag[0] == '!')
			{
				// A comment or CDATA block: its text is not tree content. Skip to its end so a tag-like
				// sequence quoted inside it is not counted as a node.
				if (tag.Length >= 3 && tag[1] == '-' && tag[2] == '-')
				{
					int end = text.IndexOf("-->", tagEnd, StringComparison.Ordinal);
					index = end < 0 ? text.Length : end + 3;
				}
				else if (tag.Length >= 8 && tag.StartsWith("![CDATA[", StringComparison.Ordinal))
				{
					int end = text.IndexOf("]]>", tagEnd, StringComparison.Ordinal);
					index = end < 0 ? text.Length : end + 3;
				}
				continue;
			}
			if (tag[0] == '/')
			{
				// A close with nothing open is a lost head or an extra closer. The engine dialect
				// closes with a bare </>, so the name is compared only when one is written.
				string closeName = tag[1..].Trim();
				if (open.Count == 0)
				{
					malformed = true;
				}
				else
				{
					string expected = open.Pop();
					if (closeName.Length > 0 && !string.Equals(closeName, expected, StringComparison.Ordinal))
					{
						malformed = true;
					}
				}
				continue;
			}
			if (tag[0] == '?')
			{
				continue;
			}
			nodes++;
			if (!selfClosing)
			{
				// Push the element name only: the tag text also carries attributes
				// (<Settings Version="..." ...>), and the close comparison is by name.
				string openName = tag;
				int space = openName.IndexOfAny([' ', '\t', '\r', '\n']);
				if (space > 0)
				{
					openName = openName[..space];
				}
				open.Push(openName);
				if (open.Count > maxDepth) maxDepth = open.Count;
			}
		}
		return (nodes, maxDepth, open.Count, unterminated, malformed);
	}

	/// <summary>
	/// Counts start tags in the raw text, skipping comments, CDATA and processing instructions. This is
	/// the independent side of the element-count check: it reads the bytes, not the parsed tree.
	/// </summary>
	private static int CountStartTags(string text)
	{
		int count = 0;
		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] != '<' || i + 1 >= text.Length)
			{
				continue;
			}
			char next = text[i + 1];
			if (next == '!' && i + 3 < text.Length && string.CompareOrdinal(text, i, "<!--", 0, 4) == 0)
			{
				int end = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
				i = end < 0 ? text.Length : end + 2;
				continue;
			}
			if (next == '!' && i + 8 < text.Length && string.CompareOrdinal(text, i, "<![CDATA[", 0, 9) == 0)
			{
				int end = text.IndexOf("]]>", i + 9, StringComparison.Ordinal);
				i = end < 0 ? text.Length : end + 2;
				continue;
			}
			if (next is '?' or '/' or '!')
			{
				continue;
			}
			if (char.IsLetter(next) || next == '_')
			{
				count++;
			}
		}
		return count;
	}
}
