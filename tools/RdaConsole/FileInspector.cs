using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace RdaConsole;

// "What does this file hold": every file is classified by its own bytes (magic), then decoded with the
// reader the editor already uses where one exists (FileDB via FileDbDocument.Read, which rejects any
// document that does not re-encode byte-identically; nested RDA via RdaArchive). Formats without a reader
// here are reported by magic and size only - never guessed. Read-only.
internal static class FileInspector
{
	internal sealed record Report(string Kind, bool Decoded, string Summary, List<string> Details, List<string> PathRefs);

	private static readonly Regex GamePath = new(@"data[/\\][\w\-./\\ ]+\.[a-z0-9]{2,8}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static Report Inspect(byte[] bytes, string path, int detailLimit = 60)
	{
		var details = new List<string>();
		var refs = new List<string>();
		ReadOnlySpan<byte> b = bytes;
		try
		{
			if (b.StartsWith("DDS "u8) && b.Length >= 128)
			{
				// DDS_HEADER (public Microsoft spec): height +12, width +16, mips +28, pixel format +76, fourCC +84.
				int h = BinaryPrimitives.ReadInt32LittleEndian(b[12..]);
				int w = BinaryPrimitives.ReadInt32LittleEndian(b[16..]);
				int mips = Math.Max(1, BinaryPrimitives.ReadInt32LittleEndian(b[28..]));
				string four = Encoding.ASCII.GetString(bytes, 84, 4).TrimEnd('\0');
				string fmt = four;
				int array = 1;
				if (four == "DX10" && b.Length >= 148)
				{
					fmt = "DXGI " + BinaryPrimitives.ReadInt32LittleEndian(b[128..]);
					array = Math.Max(1, BinaryPrimitives.ReadInt32LittleEndian(b[140..]));
				}
				else if (four.Length == 0)
				{
					fmt = "uncompressed " + BinaryPrimitives.ReadInt32LittleEndian(b[88..]) + " bpp";
				}
				return new Report("dds", true, $"{w}x{h}  mips {mips}  {fmt}  array {array}  {bytes.Length:N0} B", details, refs);
			}
			if (b.StartsWith(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }) && b.Length >= 33)
			{
				int w = BinaryPrimitives.ReadInt32BigEndian(b[16..]);
				int h = BinaryPrimitives.ReadInt32BigEndian(b[20..]);
				return new Report("png", true, $"{w}x{h}  bit depth {b[24]}  colour type {b[25]}  {bytes.Length:N0} B", details, refs);
			}
			if (b.StartsWith("RIFF"u8) && b.Length >= 12)
			{
				return new Report("riff/" + Encoding.ASCII.GetString(bytes, 8, 4).Trim(), false, $"RIFF form '{Encoding.ASCII.GetString(bytes, 8, 4)}'  {bytes.Length:N0} B (no reader here)", details, refs);
			}
			if (b.StartsWith("BKHD"u8))
			{
				return new Report("wwise-bnk", false, $"Wwise sound bank  {bytes.Length:N0} B (no reader here)", details, refs);
			}
			if (b.StartsWith("Resource File V2.2"u8) || b.StartsWith(Encoding.Unicode.GetBytes("Resource File V2.2")))
			{
				using RdaArchive inner = RdaArchive.FromBytes(Path.GetFileName(path), bytes);
				foreach (RdaEntry m in inner.Files)
				{
					byte[] mb = inner.Read(m);
					Report sub = Inspect(mb, m.Path, 0);
					details.Add($"member {m.Path}  {m.Size:N0} B  -> {sub.Kind}: {sub.Summary}");
					refs.AddRange(sub.PathRefs);
				}
				return new Report("rda", true, $"RDA V2.2 container, {inner.Files.Count} member(s)", details, refs);
			}
			if (b.StartsWith("RDM"u8))
			{
				// The viewer's reader (src/IslandEditor.Viewer/RdmMesh.cs), the code that draws the meshes.
				IslandEditor.Viewer.RdmMesh? mesh = IslandEditor.Viewer.RdmMesh.Read(bytes, path, out string error);
				if (mesh == null)
				{
					return new Report("rdm", false, "RDM not decoded: " + error, details, refs);
				}
				int tris = mesh.Indices.Length / 3;
				details.Add($"bounds min {mesh.BoundsMin}  max {mesh.BoundsMax}");
				details.Add($"instances {mesh.Instances.Count}: " + string.Join(", ", mesh.Instances.Take(8).Select(x => $"[start {x.StartIndex} count {x.IndexCount} mat {x.MaterialIndex}]")));
				if (mesh.Vertices.Length > 0)
				{
					var v = mesh.Vertices[0];
					details.Add($"vertex[0] pos {v.Position}  normal {v.Normal}  uv {v.Uv}");
				}
				return new Report("rdm", true, $"RDM '{mesh.ModelName}'  format {mesh.Format}  {mesh.Vertices.Length:N0} vertices  {tris:N0} triangles  uv {(mesh.HasUv ? "yes" : "no")}", details, refs);
			}
			if (b.StartsWith("_CTT"u8) && b.Length > 8)
			{
				// Island page wrapper (IslandPages.cs HeightPageReader): "_CTT", u32 LE plain size, zlib stream.
				int plain = BinaryPrimitives.ReadInt32LittleEndian(b[4..]);
				using var z = new System.IO.Compression.ZLibStream(new MemoryStream(bytes, 8, bytes.Length - 8), System.IO.Compression.CompressionMode.Decompress);
				using var ms = new MemoryStream();
				z.CopyTo(ms);
				byte[] inner = ms.ToArray();
				if (inner.Length != plain)
				{
					return new Report("ctt", false, $"_CTT: zlib gave {inner.Length:N0} B, header says {plain:N0} B", details, refs);
				}
				Report sub = Inspect(inner, path, detailLimit);
				return sub with { Kind = "ctt>" + sub.Kind, Summary = $"_CTT + zlib {bytes.Length:N0} -> {plain:N0} B; " + sub.Summary };
			}
			int start = 0;
			if (b.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
			{
				start = 3;
			}
			while (start < b.Length && b[start] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
			{
				start++;
			}
			if (start < b.Length && b[start] == (byte)'<')
			{
				string text = Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
				string dialect = "";
				if (text.Contains("</>", StringComparison.Ordinal))
				{
					text = ExpandShortClose(text);
					dialect += " short-close </>";
				}
				if (text.Any(ch => ch < ' ' && ch is not '\t' and not '\r' and not '\n'))
				{
					// Some shipped documents carry raw control bytes inside values; XML 1.0 forbids them,
					// so they are blanked for the structure count and the fact is reported.
					text = new string(text.Select(ch => ch < ' ' && ch is not '\t' and not '\r' and not '\n' ? ' ' : ch).ToArray());
					dialect += " control-bytes";
				}
				string escaped = Regex.Replace(text, @"&(?!(amp|lt|gt|quot|apos|#\d+|#x[0-9a-fA-F]+);)", "&amp;");
				if (escaped.Length != text.Length)
				{
					// The engine's text documents keep '&' unescaped inside values.
					text = escaped;
					dialect += " bare-&";
				}
				XDocument doc;
				try
				{
					// Shipped .cfg/.prp/.ifo/.fc are XML fragments with several roots or stray text ("/>")
					// after an element; wrap them so the same parser reads them.
					doc = XDocument.Parse("<__root>" + Regex.Replace(text, @"^<\?xml[^>]*\?>", "") + "</__root>", LoadOptions.None);
				}
				catch (Exception ex)
				{
					return new Report("xml", false, "XML not well-formed: " + ex.Message, details, refs);
				}
				var elements = doc.Root!.Descendants().ToList();
				var names = elements.GroupBy(e => e.Name.LocalName).OrderByDescending(g => g.Count()).ToList();
				foreach (var g in names.Take(detailLimit))
				{
					details.Add($"<{g.Key}> x{g.Count()}");
				}
				foreach (Match m in GamePath.Matches(text))
				{
					refs.Add(m.Value.Replace('\\', '/').Trim());
				}
				string root = string.Join(",", doc.Root!.Elements().Select(e => e.Name.LocalName).Distinct().Take(4));
				return new Report(dialect.Length > 0 ? "xml(" + dialect.Trim() + ")" : "xml", true, $"XML{dialect}  roots [{root}]  {elements.Count:N0} element(s), {names.Count} distinct name(s), {refs.Distinct().Count()} game path(s)", details, refs);
			}
			// FileDB: no fixed leading magic; the editor's reader decides, and it accepts a document only
			// if it re-encodes byte-identically, so a decode here is a proven decode.
			FileDbDocument fdb = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
			var nodes = fdb.Nodes().ToList();
			int attrs = nodes.Sum(n => n.Attributes.Count);
			foreach (var n in nodes.GroupBy(n => n.Path).Take(detailLimit))
			{
				var a = n.First().Attributes;
				details.Add($"{n.Key}  x{n.Count()}  attrs: {string.Join(", ", a.Take(8).Select(x => x.Name + "[" + x.Content.Length + "]"))}{(a.Count > 8 ? ", ..." : "")}");
			}
			foreach (var n in nodes)
			{
				foreach (var a in n.Attributes)
				{
					ReadOnlySpan<byte> c = a.Content;
					if (c.Length < 8 || c.Length > 512)
					{
						continue;
					}
					string s = c.Length % 2 == 0 && c[1] == 0 ? Encoding.Unicode.GetString(c) : Encoding.UTF8.GetString(c);
					foreach (Match m in GamePath.Matches(s))
					{
						refs.Add(m.Value.Replace('\\', '/').Trim());
					}
				}
			}
			return new Report("filedb", true, $"FileDB v{fdb.Version}  {fdb.Layout.Tags.Count} tag name(s), {fdb.Layout.Attributes.Count} attribute name(s), {nodes.Count:N0} node(s), {attrs:N0} attribute value(s), {refs.Distinct().Count()} game path(s)", details, refs);
		}
		catch (Exception ex)
		{
			string magic = BitConverter.ToString(bytes, 0, Math.Min(8, bytes.Length));
			string ascii = new string(Encoding.ASCII.GetString(bytes, 0, Math.Min(8, bytes.Length)).Select(ch => ch is >= ' ' and < (char)127 ? ch : '.').ToArray());
			return new Report("unknown", false, $"no reader: magic {magic} '{ascii}'  {bytes.Length:N0} B  ({ex.GetType().Name}: {Shorten(ex.Message)})", details, refs);
		}
	}

	/// <summary>
	/// The engine's text documents close an element with a bare "&lt;/&gt;" (shipped:
	/// "&lt;Type&gt;SimplePBR&lt;/&gt;"). Rewrites each one to the name of the innermost open element.
	/// </summary>
	private static string ExpandShortClose(string text)
	{
		var sb = new StringBuilder(text.Length + text.Length / 8);
		var stack = new Stack<string>();
		int i = 0;
		while (i < text.Length)
		{
			int lt = text.IndexOf('<', i);
			if (lt < 0)
			{
				sb.Append(text, i, text.Length - i);
				break;
			}
			sb.Append(text, i, lt - i);
			int gt = text.IndexOf('>', lt);
			if (gt < 0)
			{
				sb.Append(text, lt, text.Length - lt);
				break;
			}
			string tag = text.Substring(lt, gt - lt + 1);
			if (tag == "</>")
			{
				sb.Append(stack.Count > 0 ? "</" + stack.Pop() + ">" : tag);
			}
			else if (tag.StartsWith("</", StringComparison.Ordinal))
			{
				string name = tag[2..^1].Trim();
				while (stack.Count > 0 && stack.Pop() != name)
				{
				}
				sb.Append(tag);
			}
			else if (tag.StartsWith("<?", StringComparison.Ordinal) || tag.StartsWith("<!", StringComparison.Ordinal) || tag.EndsWith("/>", StringComparison.Ordinal))
			{
				sb.Append(tag);
			}
			else
			{
				string name = tag[1..^1].Split(' ', '\t', '\r', '\n')[0];
				stack.Push(name);
				sb.Append(tag);
			}
			i = gt + 1;
		}
		return sb.ToString();
	}

	/// <summary>members &lt;game&gt;: every nested RDA container (.a7m/.a7t), opened, member names tallied.</summary>
	public static int MemberCensus(RdaFileSystem fs)
	{
		using RdaFileSystemReader reader = fs.OpenReader();
		var names = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
		int containers = 0, failed = 0;
		foreach (var f in fs.Files.Where(f => f.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase) || f.Path.EndsWith(".a7t", StringComparison.OrdinalIgnoreCase)))
		{
			containers++;
			try
			{
				using RdaArchive inner = RdaArchive.FromBytes(Path.GetFileName(f.Path), reader.Read(f));
				foreach (RdaEntry m in inner.Files)
				{
					string ext = Path.GetExtension(f.Path).ToLowerInvariant();
					if (!names.TryGetValue(m.Path, out var byExt))
					{
						names[m.Path] = byExt = new SortedDictionary<string, int>();
					}
					byExt[ext] = byExt.TryGetValue(ext, out int n) ? n + 1 : 1;
				}
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {f.Path}: {ex.Message}");
			}
		}
		Console.WriteLine($"containers {containers:N0}, failed {failed}");
		foreach (var kv in names)
		{
			Console.WriteLine($"  member '{kv.Key}': " + string.Join(", ", kv.Value.Select(x => $"{x.Value} in {x.Key}")));
		}
		return failed == 0 ? 0 : 1;
	}

	private static string Shorten(string s) => s.Length > 140 ? s[..140] + "..." : s;

	/// <summary>inspect &lt;game&gt; &lt;path&gt;: what one file holds, plus whether every game path it names resolves.</summary>
	public static int InspectCommand(RdaFileSystem fs, string path)
	{
		if (!fs.TryFind(path.Replace('\\', '/'), out RdaFileSystemEntry entry))
		{
			Console.Error.WriteLine("not found: " + path);
			return 1;
		}
		using RdaFileSystemReader reader = fs.OpenReader();
		byte[] bytes = reader.Read(entry);
		Report r = Inspect(bytes, entry.Path);
		Console.WriteLine($"{entry.Path}");
		Console.WriteLine($"  kind     {r.Kind}{(r.Decoded ? "" : "  (NOT decoded)")}");
		Console.WriteLine($"  content  {r.Summary}");
		foreach (string d in r.Details)
		{
			Console.WriteLine("    " + d);
		}
		var distinct = r.PathRefs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		if (distinct.Count > 0)
		{
			int ok = 0;
			Console.WriteLine($"  game paths named ({distinct.Count}):");
			foreach (string p in distinct)
			{
				string probe = Regex.Replace(p, @"\.psd$", "_0.dds", RegexOptions.IgnoreCase);
				bool found = fs.TryFind(p, out _) || fs.TryFind(probe, out _);
				ok += found ? 1 : 0;
				Console.WriteLine($"    {(found ? "ok       " : "NOT FOUND")} {p}");
			}
			Console.WriteLine($"  resolved {ok}/{distinct.Count} (.psd checked as <stem>_0.dds, the shipped texture naming)");
		}
		return 0;
	}

	/// <summary>
	/// survey &lt;game&gt; [ext] [--per N] [--out dir]: decodes every live file (or N per extension) and reports,
	/// per extension, which kinds the bytes are, how many decoded, and the first failure of each kind.
	/// </summary>
	public static int SurveyCommand(RdaFileSystem fs, string? extFilter, int perExt, string outDir)
	{
		Directory.CreateDirectory(outDir);
		var files = fs.Files.Where(f => extFilter == null || Path.GetExtension(f.Path).Equals(extFilter, StringComparison.OrdinalIgnoreCase))
			.GroupBy(f => Path.GetExtension(f.Path).ToLowerInvariant())
			.OrderBy(g => g.Key)
			.ToList();
		using RdaFileSystemReader reader = fs.OpenReader();
		var csv = new StringBuilder("extension,files,checked,decoded,kinds,first_failure\n");
		var md = new StringBuilder("# File survey\n\n| extension | files | checked | decoded | kinds | first failure |\n|---|---:|---:|---:|---|---|\n");
		long total = 0, decodedTotal = 0;
		foreach (var g in files)
		{
			// Evenly spaced sample when limited, so one folder does not stand for the extension.
			var list = g.ToList();
			var pick = perExt <= 0 || list.Count <= perExt ? list : Enumerable.Range(0, perExt).Select(i => list[(int)((long)i * list.Count / perExt)]).ToList();
			var kinds = new Dictionary<string, int>();
			int decoded = 0;
			string firstFailure = "";
			var reasons = new Dictionary<string, (int Count, string Example)>();
			var heads = new Dictionary<string, int>();
			foreach (var f in pick)
			{
				Report r;
				try
				{
					byte[] fileBytes = reader.Read(f);
					// First 12 bytes as text (non-printable as '.'), so a family can be checked against its header.
					string head = new string(Encoding.ASCII.GetString(fileBytes, 0, Math.Min(12, fileBytes.Length)).Select(ch => ch is >= ' ' and < (char)127 ? ch : '.').ToArray());
					heads[head] = heads.TryGetValue(head, out int hc) ? hc + 1 : 1;
					r = Inspect(fileBytes, f.Path, 0);
				}
				catch (Exception ex)
				{
					r = new Report("read-error", false, ex.Message, new(), new());
				}
				kinds[r.Kind] = kinds.TryGetValue(r.Kind, out int k) ? k + 1 : 1;
				if (r.Decoded)
				{
					decoded++;
				}
				else
				{
					if (firstFailure.Length == 0)
					{
						firstFailure = f.Path + ": " + r.Summary;
					}
					// Bucket by the reason text with numbers removed, so one cause counts once.
					string key = Regex.Replace(r.Summary, @"[0-9][0-9,.x]*", "#");
					key = key.Length > 90 ? key[..90] : key;
					reasons[key] = reasons.TryGetValue(key, out var e) ? (e.Count + 1, e.Example) : (1, f.Path);
				}
			}
			total += pick.Count;
			decodedTotal += decoded;
			string kindText = string.Join(" ", kinds.OrderByDescending(x => x.Value).Select(x => $"{x.Key}:{x.Value}"));
			string ext = g.Key.Length == 0 ? "(none)" : g.Key;
			csv.Append($"{ext},{list.Count},{pick.Count},{decoded},\"{kindText}\",\"{firstFailure.Replace("\"", "'")}\"\n");
			md.Append($"| `{ext}` | {list.Count:N0} | {pick.Count:N0} | {decoded:N0} | {kindText} | {Shorten(firstFailure).Replace("|", "/")} |\n");
			Console.WriteLine($"{ext,-12} files {list.Count,8:N0}  checked {pick.Count,7:N0}  decoded {decoded,7:N0}  {kindText}");
			if (extFilter != null)
			{
				foreach (var h in heads.OrderByDescending(x => x.Value).Take(8))
				{
					Console.WriteLine($"    head x{h.Value}: '{h.Key}'");
				}
			}
			foreach (var kv in reasons.OrderByDescending(x => x.Value.Count).Take(6))
			{
				Console.WriteLine($"    not decoded x{kv.Value.Count}: {kv.Key}   e.g. {kv.Value.Example}");
				md.Append($"| | | | | x{kv.Value.Count} | {kv.Key.Replace("|", "/")} (e.g. `{kv.Value.Example}`) |\n");
			}
		}
		md.Append($"\nChecked {total:N0} file(s), decoded {decodedTotal:N0}. A file counts as decoded only when a reader in this repository parsed it (FileDB must re-encode byte-identically); 'riff', 'wwise-bnk' and 'unknown' are recognised by magic only.\n");
		File.WriteAllText(Path.Combine(outDir, "file-survey.csv"), csv.ToString());
		File.WriteAllText(Path.Combine(outDir, "file-survey.md"), md.ToString());
		Console.WriteLine($"checked {total:N0}, decoded {decodedTotal:N0} -> {outDir}");
		return 0;
	}
}
