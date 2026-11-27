using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using AnnoMods.BBDom;
using AnnoMods.BBDom.IO;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Decodes one file by FORMAT, decided from its bytes (never from the extension), into the
/// complete tree of that format: every node, every field, nothing picked or typed.
/// <list type="bullet">
/// <item>RDA container ("Resource File V..."): every member is read and decoded recursively.</item>
/// <item>FileDB (BBDom, the library <c>FileDbDocument</c> uses): every tag and attribute.</item>
/// <item>Pseudo-XML text: the engine's tag rule (FUN_14008c860, see <see cref="XmlCensus"/>).</item>
/// <item>Binary formats with their own decoders elsewhere (DDS, RDM, DXBC, audio, ...): a leaf
/// naming the format and size.</item>
/// </list>
/// A failure is recorded as <see cref="GameDocument.Error"/>; nothing is skipped.
/// </summary>
internal static class GameDocumentReader
{
	/// <summary>
	/// Leading magics of formats this reader does not tree-decode. Each is the format's own
	/// signature (a binary-format constant): DDS "DDS " (DirectDraw Surface header), RDM "RDM\x01"
	/// (measured on the shipped .rdm), DXBC/DXIL containers, RIFF, Ogg, Wwise "BKHD"/"AKPK", Bink
	/// "BIK"/"KB2", PNG, JPEG, ZIP, PE "MZ".
	/// </summary>
	private static readonly (string Format, byte[] Magic)[] LeafMagics =
	[
		("DDS", "DDS "u8.ToArray()),
		("RDM", "RDM\u0001"u8.ToArray()),
		("DXBC", "DXBC"u8.ToArray()),
		("DXIL", "DXIL"u8.ToArray()),
		("Ogg", "OggS"u8.ToArray()),
		("WwiseBank", "BKHD"u8.ToArray()),
		("WwisePackage", "AKPK"u8.ToArray()),
		("Bink", "BIK"u8.ToArray()),
		("Bink2", "KB2"u8.ToArray()),
		("PNG", [0x89, (byte)'P', (byte)'N', (byte)'G']),
		("JPEG", [0xFF, 0xD8, 0xFF]),
		("ZIP", "PK\u0003\u0004"u8.ToArray()),
		("PE", "MZ"u8.ToArray()),
		// "_CTT": measured first 4 bytes of the 52,547 shipped .ctt height pages (read-all run
		// 2026-11-24); their decoder is the viewer's TerrainHeightPages reader.
		("CTT", "_CTT"u8.ToArray()),
	];

	private static readonly byte[] RdaAscii = "Resource File V"u8.ToArray();

	private static readonly byte[] RdaUtf16 = Encoding.Unicode.GetBytes("Resource File V");

	/// <summary>
	/// Field types from the engine's serializers for the game being read (Anno 1800:
	/// <see cref="FieldTypeTable.Anno1800"/>); null reads every FileDB field as raw bytes only.
	/// Set once by the command that knows the game profile.
	/// </summary>
	public static FieldTypeTable? FieldTypes { get; set; }

	public const string FormatRda = "RDA";
	public const string FormatFileDb = "FileDB";
	public const string FormatPseudoXml = "PseudoXML";
	public const string FormatText = "Text";
	public const string FormatUnknown = "Unknown";
	public const string FormatEmpty = "Empty";
	public const string FormatReadFailed = "ReadFailed";

	/// <summary>The format name decided from the first bytes. FileDB is decided by a successful parse in <see cref="Read"/>.</summary>
	public static string Detect(ReadOnlySpan<byte> data)
	{
		if (data.Length == 0)
		{
			return FormatEmpty;
		}
		if (data.StartsWith(RdaAscii) || data.StartsWith(RdaUtf16))
		{
			return FormatRda;
		}
		if (data.StartsWith("RIFF"u8) && data.Length >= 12)
		{
			// RIFF header: form type at byte 8 (public RIFF layout).
			return "RIFF:" + Encoding.ASCII.GetString(data.Slice(8, 4)).TrimEnd('\0', ' ');
		}
		foreach ((string format, byte[] magic) in LeafMagics)
		{
			if (data.StartsWith(magic))
			{
				return format;
			}
		}
		if (IsMarkupText(data))
		{
			return FormatPseudoXml;
		}
		return FormatUnknown;
	}

	public static GameDocument Read(string path, byte[] data, GameFileDbFormat fileDb)
	{
		string format = Detect(data);
		try
		{
			switch (format)
			{
				case FormatRda:
					return ReadContainer(path, data, fileDb);
				case FormatPseudoXml:
					return ReadPseudoXml(path, data);
				case FormatUnknown:
					return ReadFileDbOrLeaf(path, data, fileDb);
				default:
					return Leaf(path, format, data.LongLength);
			}
		}
		catch (Exception ex)
		{
			return Failed(path, format, data.LongLength, ex);
		}
	}

	public static GameDocument Failed(string path, string format, long size, Exception ex)
	{
		return new GameDocument(path, format, size, new GameNode(GameNodeKind.Document, "", ""))
		{
			Error = $"{ex.GetType().Name}: {ex.Message}".Replace('\n', ' ').Replace('\r', ' '),
		};
	}

	private static GameDocument Leaf(string path, string format, long size)
	{
		return new GameDocument(path, format, size, new GameNode(GameNodeKind.Leaf, "", "") { Size = size });
	}

	// ---- RDA container ------------------------------------------------------------------------

	private static GameDocument ReadContainer(string path, byte[] data, GameFileDbFormat fileDb)
	{
		GameNode root = new(GameNodeKind.Document, "", "");
		GameDocument document = new(path, FormatRda, data.LongLength, root);
		using RdaArchive archive = RdaArchive.FromBytes(path, data);
		foreach (RdaEntry entry in archive.Files)
		{
			string memberPath = path + "|" + entry.Path;
			root.Children.Add(new GameNode(GameNodeKind.Member, entry.Path, entry.Path) { Size = entry.Size });
			byte[] bytes;
			try
			{
				bytes = archive.Read(entry);
			}
			catch (Exception ex)
			{
				document.Members.Add(Failed(memberPath, FormatReadFailed, entry.Size, ex));
				continue;
			}
			document.Members.Add(Read(memberPath, bytes, fileDb));
		}
		return document;
	}

	// ---- FileDB -------------------------------------------------------------------------------

	private static GameDocument ReadFileDbOrLeaf(string path, byte[] data, GameFileDbFormat fileDb)
	{
		BBDocumentVersion version;
		try
		{
			using MemoryStream probe = new(data, writable: false);
			version = VersionDetector.GetCompressionVersion(probe);
		}
		catch (Exception ex) when (ex is ArgumentException or IOException)
		{
			return ReadNonFileDb(path, data);
		}
		bool sentinel = version != BBDocumentVersion.V1;
		if (!sentinel && !V1FooterPlausible(data))
		{
			// No FileDB sentinel and no valid v1 footer: not a FileDB document.
			return ReadNonFileDb(path, data);
		}
		BBDocument dom;
		try
		{
			using MemoryStream stream = new(data, writable: false);
			dom = new BBDocumentParser(version).LoadBBDocument(stream);
		}
		catch (Exception ex)
		{
			if (!sentinel)
			{
				// A v1 footer is only four plausible bytes; a parse failure means it was not FileDB.
				return ReadNonFileDb(path, data);
			}
			return Failed(path, FormatFileDb, data.LongLength, ex);
		}
		GameNode root = new(GameNodeKind.Document, "", "");
		GameDocument document = new(path, FormatFileDb, data.LongLength, root);
		if (!fileDb.Accepts((int)version))
		{
			document.Error = $"FileDB version {(int)version} is not one this game uses (accepted: {string.Join(", ", fileDb.AcceptedVersions)}); tree kept";
		}
		Stack<(BBNode Node, GameNode Parent)> stack = new();
		for (int i = dom.Roots.Count - 1; i >= 0; i--)
		{
			stack.Push((dom.Roots[i], root));
		}
		while (stack.Count > 0)
		{
			(BBNode node, GameNode parent) = stack.Pop();
			string name = node.GetNameWithFallback();
			string nodePath = parent.Path.Length == 0 ? name : parent.Path + "/" + name;
			if (node is Tag tag)
			{
				GameNode element = new(GameNodeKind.Element, name, nodePath);
				parent.Children.Add(element);
				for (int i = tag.Children.Count - 1; i >= 0; i--)
				{
					stack.Push((tag.Children[i], element));
				}
			}
			else if (node is Attrib attrib)
			{
				byte[] content = attrib.Content ?? [];
				GameNode field = new(GameNodeKind.Field, name, nodePath) { Bytes = content };
				if (FieldTypes != null && FieldTypes.TryDecode(nodePath, content, out string kind, out string text))
				{
					field.Text = text;
					field.Attributes.Add(new KeyValuePair<string, string>("type", kind));
				}
				parent.Children.Add(field);
				// A field whose bytes are themselves a FileDB document with a version sentinel (for
				// example GameSessionManager/AreaManagerData/None/Data, declared a nested Document in the
				// island schemas) is decoded as a member. Only the sentinel form is accepted: the v1 footer
				// test is four plausible bytes and would match ordinary payloads.
				// A v1 document (no sentinel) is accepted only when the preceding sibling ByteCount equals
				// the payload length exactly - the island schemas' SizeField="ByteCount" - and it parses.
				bool sizedByCount = parent.Children.Count >= 2
					&& parent.Children[^2] is { Name: "ByteCount" } count && count.Bytes.Length == 4
					&& BitConverter.ToInt32(count.Bytes.Span) == content.Length;
				if (HasFileDbSentinel(content) || (sizedByCount && V1FooterPlausible(content)))
				{
					GameDocument nested = ReadFileDbOrLeaf(path + "#" + nodePath, content, fileDb);
					if (nested.Format == FormatFileDb)
					{
						document.Members.Add(nested);
					}
				}
			}
			else
			{
				document.Error ??= $"FileDB node type {node.GetType().Name} at {nodePath} is neither tag nor attribute";
			}
		}
		return document;
	}

	private static bool HasFileDbSentinel(byte[] data)
	{
		try
		{
			using MemoryStream probe = new(data, writable: false);
			return VersionDetector.GetCompressionVersion(probe) != BBDocumentVersion.V1;
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>
	/// The v1 footer rule from <c>FileDbDocument.DetectVersion</c>: v1 has no sentinel; its last
	/// u32 is the tag-table offset (FileDb_ParseFooter 0x140099120), which must lie inside the file.
	/// </summary>
	private static bool V1FooterPlausible(byte[] data)
	{
		int offset = data.Length >= 6 ? BitConverter.ToInt32(data, data.Length - 4) : -1;
		return offset >= 2 && offset <= data.Length - 4;
	}

	// ---- formats that are neither FileDB nor engine markup --------------------------------------

	/// <summary>
	/// Public signatures of formats the game ships but this reader does not tree-decode (each is the
	/// format's own published magic): TrueType 00 01 00 00, OpenType "OTTO", TrueType collection
	/// "ttcf", WOFF/WOFF2, GIF. "PHX" + one letter is the engine's own UI format under
	/// data/ui/studio/generated (6,357 files, read-all 2026-11-24); its decode is not established here.
	/// </summary>
	private static readonly (string Format, byte[] Magic)[] NonFileDbMagics =
	[
		("TrueType", [0x00, 0x01, 0x00, 0x00]),
		("OpenType", "OTTO"u8.ToArray()),
		("TrueTypeCollection", "ttcf"u8.ToArray()),
		("WOFF", "wOFF"u8.ToArray()),
		("WOFF2", "wOF2"u8.ToArray()),
		("GIF", "GIF8"u8.ToArray()),
	];

	public const string FormatJson = "JSON";

	/// <summary>
	/// A file that failed the FileDB test: name it by signature, decode JSON into the tree, keep plain
	/// text as text. Anything else stays <c>Unknown:&lt;first 4 bytes&gt;</c>.
	/// </summary>
	private static GameDocument ReadNonFileDb(string path, byte[] data)
	{
		foreach ((string format, byte[] magic) in NonFileDbMagics)
		{
			if (data.AsSpan().StartsWith(magic))
			{
				return Leaf(path, format, data.LongLength);
			}
		}
		if (PhxReader.IsPhx(data))
		{
			return PhxReader.Read(path, data);
		}
		// CPython bytecode: a 2-byte version magic followed by bytes 0D 0A (CPython importlib MAGIC_NUMBER).
		if (data.Length >= 4 && data[2] == 0x0D && data[3] == 0x0A && data[0] != 0x0D)
		{
			return Leaf(path, "PythonBytecode:" + Convert.ToHexString(data, 0, 2), data.LongLength);
		}
		if (TryDecodeText(data, out string? text))
		{
			string trimmed = text.TrimStart();
			if (trimmed.Length > 0 && (trimmed[0] == '{' || trimmed[0] == '['))
			{
				try
				{
					using JsonDocument json = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
					GameNode root = new(GameNodeKind.Document, "", "");
					AddJson(root, json.RootElement, "");
					return new GameDocument(path, FormatJson, data.LongLength, root);
				}
				catch (JsonException)
				{
					// Not valid JSON: kept as text below.
				}
			}
			return new GameDocument(path, FormatText, data.LongLength,
				new GameNode(GameNodeKind.Leaf, "", "") { Size = data.LongLength, Text = text });
		}
		return Leaf(path, FormatUnknown + ":" + MagicHex(data), data.LongLength);
	}

	/// <summary>Strict UTF-8 (or UTF-16LE with BOM) without binary control characters: anything else is binary.</summary>
	private static bool TryDecodeText(byte[] data, [NotNullWhen(true)] out string? text)
	{
		text = null;
		try
		{
			if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
			{
				text = new UnicodeEncoding(false, false, true).GetString(data, 2, data.Length - 2);
			}
			else
			{
				int skip = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
				text = new UTF8Encoding(false, true).GetString(data, skip, data.Length - skip);
			}
		}
		catch (DecoderFallbackException)
		{
			return false;
		}
		// Control characters other than tab, line feed, form feed and carriage return mark binary data.
		if (text.Any(c => c < ' ' && c != '\t' && c != '\n' && c != '\f' && c != '\r'))
		{
			text = null;
			return false;
		}
		return true;
	}

	private static void AddJson(GameNode parent, JsonElement value, string name)
	{
		string path = name.Length == 0 ? parent.Path : (parent.Path.Length == 0 ? name : parent.Path + "/" + name);
		switch (value.ValueKind)
		{
			case JsonValueKind.Object:
			{
				GameNode node = name.Length == 0 ? parent : new GameNode(GameNodeKind.Element, name, path);
				if (!ReferenceEquals(node, parent))
				{
					parent.Children.Add(node);
				}
				foreach (JsonProperty property in value.EnumerateObject())
				{
					AddJson(node, property.Value, property.Name);
				}
				break;
			}
			case JsonValueKind.Array:
			{
				GameNode node = name.Length == 0 ? parent : new GameNode(GameNodeKind.Element, name, path);
				if (!ReferenceEquals(node, parent))
				{
					parent.Children.Add(node);
				}
				foreach (JsonElement item in value.EnumerateArray())
				{
					AddJson(node, item, "item");
				}
				break;
			}
			default:
				parent.Children.Add(new GameNode(GameNodeKind.Field, name.Length == 0 ? "value" : name, path.Length == 0 ? "value" : path)
				{
					Text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText(),
				});
				break;
		}
	}

	private static string MagicHex(byte[] data) => Convert.ToHexString(data, 0, Math.Min(4, data.Length));

	// ---- pseudo-XML ---------------------------------------------------------------------------

	private static bool IsMarkupText(ReadOnlySpan<byte> data)
	{
		int i = 0;
		if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
		{
			// UTF-16LE: first non-blank code unit must be '<'.
			for (i = 2; i + 1 < data.Length; i += 2)
			{
				char c = (char)(data[i] | (data[i + 1] << 8));
				if (!char.IsWhiteSpace(c))
				{
					return c == '<';
				}
			}
			return false;
		}
		if (data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
		{
			i = 3;
		}
		for (; i < data.Length; i++)
		{
			byte b = data[i];
			if (b == ' ' || b == '\t' || b == '\r' || b == '\n')
			{
				continue;
			}
			return b == '<';
		}
		return false;
	}

	internal static string DecodeText(byte[] data)
	{
		if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
		{
			return Encoding.Unicode.GetString(data, 2, data.Length - 2);
		}
		int skip = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
		return Encoding.UTF8.GetString(data, skip, data.Length - skip);
	}

	private static GameDocument ReadPseudoXml(string path, byte[] data)
	{
		GameNode root = new(GameNodeKind.Document, "", "");
		GameDocument document = new(path, FormatPseudoXml, data.LongLength, root);
		bool utf16 = data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE;
		List<byte[]> payloads = [];
		byte[] text = utf16 ? data : CutBinaryPayloads(data, payloads);
		document.Error = BuildPseudoXml(DecodeText(text), root, payloads);
		return document;
	}

	/// <summary>Marker that stands for payload N in the decoded text: U+0001, N, U+0001.</summary>
	private const char PayloadMark = '\u0001';

	private static readonly byte[] CdataPrefix = "CDATA["u8.ToArray();

	/// <summary>
	/// The engine's binary-payload rule, tokenizer FUN_14008eb40 (Anno 1800): when the first six
	/// characters of an element's text are <c>CDATA[</c> (0x14008f00c CMP R15D,0x6; 0x14008f016
	/// CMP SIL,0x5b; 0x14008f020..f047 CMP 'C','D','A','T','A'), the next four bytes are a
	/// little-endian u32 byte count (0x14008f1a3 SHL ECX,0x8 / 0x14008f200 SHL ECX,0x10 /
	/// 0x14008f261 SHL R14D,0x18, summed into the count) and exactly that many raw bytes are copied
	/// (CALL 0x1443d82b0 memcpy). The writer then emits <c>]</c>, which is skipped here.
	/// Each payload is cut out and replaced by a text marker so the markup scan never sees it.
	/// </summary>
	internal static byte[] CutBinaryPayloads(byte[] data, List<byte[]> payloads)
	{
		using MemoryStream output = new(data.Length);
		int copied = 0;
		int i = 0;
		while (i < data.Length)
		{
			int gt = Array.IndexOf(data, (byte)'>', i);
			if (gt < 0)
			{
				break;
			}
			int start = gt + 1;
			if (start + CdataPrefix.Length + 4 <= data.Length
				&& data.AsSpan(start, CdataPrefix.Length).SequenceEqual(CdataPrefix))
			{
				int lenAt = start + CdataPrefix.Length;
				uint count = BitConverter.ToUInt32(data, lenAt);
				long end = (long)lenAt + 4 + count;
				if (end <= data.Length)
				{
					output.Write(data, copied, start - copied);
					string mark = $"{PayloadMark}{payloads.Count}{PayloadMark}";
					output.Write(Encoding.ASCII.GetBytes(mark));
					payloads.Add(data.AsSpan(lenAt + 4, (int)count).ToArray());
					int next = (int)end;
					if (next < data.Length && data[next] == ']')
					{
						next++;
					}
					copied = next;
					i = next;
					continue;
				}
			}
			i = start;
		}
		if (payloads.Count == 0)
		{
			return data;
		}
		output.Write(data, copied, data.Length - copied);
		return output.ToArray();
	}

	/// <summary>
	/// The engine's rule (FUN_14008c860): '&lt;' followed by '/' closes the open element (a bare
	/// <c>&lt;/&gt;</c> too), anything else opens one; several top-level roots are allowed.
	/// <c>&lt;?...?&gt;</c>, <c>&lt;!--...--&gt;</c> and other <c>&lt;!</c> declarations carry no node.
	/// Returns an error text for structural damage (unclosed tag, stray close), otherwise null.
	/// </summary>
	internal static string? BuildPseudoXml(string text, GameNode root, IReadOnlyList<byte[]>? payloads = null)
	{
		List<GameNode> stack = [root];
		string? error = null;
		int i = 0;
		while (i < text.Length)
		{
			int open = text.IndexOf('<', i);
			if (open < 0)
			{
				break;
			}
			if (string.CompareOrdinal(text, open, "<!--", 0, 4) == 0)
			{
				int end = text.IndexOf("-->", open + 4, StringComparison.Ordinal);
				if (end < 0)
				{
					error ??= $"unterminated comment at char {open}";
					break;
				}
				i = end + 3;
				continue;
			}
			if (string.CompareOrdinal(text, open, "<![CDATA[", 0, 9) == 0)
			{
				int end = text.IndexOf("]]>", open + 9, StringComparison.Ordinal);
				if (end < 0)
				{
					error ??= $"unterminated CDATA at char {open}";
					break;
				}
				GameNode owner = stack[^1];
				owner.Text = (owner.Text ?? "") + text[(open + 9)..end];
				i = end + 3;
				continue;
			}
			int close = text.IndexOf('>', open + 1);
			if (close < 0)
			{
				error ??= $"unterminated tag at char {open}";
				break;
			}
			char first = open + 1 < text.Length ? text[open + 1] : '>';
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
				else
				{
					error ??= $"close tag without open element at char {open}";
				}
				i = close + 1;
				continue;
			}
			string tag = text[(open + 1)..close];
			bool selfClosing = tag.EndsWith('/');
			if (selfClosing)
			{
				tag = tag[..^1];
			}
			int space = tag.IndexOfAny([' ', '\t', '\r', '\n']);
			string name = space >= 0 ? tag[..space] : tag;
			if (name.Length == 0 || !name.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ':'))
			{
				// Not a tag name: the text holds non-markup bytes here (e.g. a binary payload
				// inside an element). The tree stops at this point and says so.
				error ??= $"non-markup content at char {open} inside {stack[^1].Path}; tree truncated there";
				stack.RemoveRange(1, stack.Count - 1);
				break;
			}
			GameNode parent = stack[^1];
			GameNode element = new(GameNodeKind.Element, name, parent.Path.Length == 0 ? name : parent.Path + "/" + name);
			if (space >= 0)
			{
				ParseTagAttributes(tag[(space + 1)..], element.Attributes);
			}
			int next = text.IndexOf('<', close + 1);
			string value = (next < 0 ? text[(close + 1)..] : text[(close + 1)..next]).Trim();
			if (payloads != null && value.Length > 2 && value[0] == PayloadMark && value[^1] == PayloadMark
				&& int.TryParse(value.AsSpan(1, value.Length - 2), out int payload) && payload < payloads.Count)
			{
				element.Bytes = payloads[payload];
			}
			else if (value.Length > 0)
			{
				element.Text = value;
			}
			parent.Children.Add(element);
			if (!selfClosing)
			{
				stack.Add(element);
			}
			i = close + 1;
		}
		if (stack.Count > 1 && error == null)
		{
			error = $"{stack.Count - 1} element(s) not closed at end of text (innermost {stack[^1].Path})";
		}
		return error;
	}

	/// <summary><c>name="value"</c> / <c>name='value'</c> pairs written inside a tag, in order.</summary>
	private static void ParseTagAttributes(string body, List<KeyValuePair<string, string>> into)
	{
		int i = 0;
		while (i < body.Length)
		{
			while (i < body.Length && char.IsWhiteSpace(body[i]))
			{
				i++;
			}
			int eq = body.IndexOf('=', i);
			if (eq < 0)
			{
				string rest = body[i..].Trim();
				if (rest.Length > 0)
				{
					into.Add(new(rest, ""));
				}
				return;
			}
			string name = body[i..eq].Trim();
			int q = eq + 1;
			while (q < body.Length && char.IsWhiteSpace(body[q]))
			{
				q++;
			}
			if (q < body.Length && (body[q] == '"' || body[q] == '\''))
			{
				int end = body.IndexOf(body[q], q + 1);
				if (end < 0)
				{
					end = body.Length;
				}
				into.Add(new(name, body[(q + 1)..end]));
				i = end + 1;
			}
			else
			{
				int end = q;
				while (end < body.Length && !char.IsWhiteSpace(body[end]))
				{
					end++;
				}
				into.Add(new(name, body[q..end]));
				i = end;
			}
		}
	}
}
