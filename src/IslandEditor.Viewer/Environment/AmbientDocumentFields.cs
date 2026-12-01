using System.Buffers.Binary;
using System.Text;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The whole ambient document (Anno 1800 <c>data/config/engine/ambientsettings/**.xml</c>) as a flat table: every leaf
/// element with its full path and value, the engine object offset the exe's serializer stores it at, and whether a
/// viewer reader asked for it in this run (<see cref="AmbientFieldUse"/>). Nothing is skipped: a field no reader
/// consumes is listed as such instead of disappearing.
/// </summary>
internal static class AmbientDocumentFields
{
	/// <summary>One leaf: path (e.g. <c>AmbientArea/Water/WaveSize</c>), element name, raw text value.</summary>
	internal readonly record struct Field(string Path, string Name, string Value);

	/// <summary>Every leaf of the document in order. The engine dialect closes with <c>&lt;/&gt;</c> (closes the open element).</summary>
	internal static List<Field> Parse(string text)
	{
		List<Field> fields = [];
		List<string> stack = [];
		int i = 0;
		int valueStart = -1;
		while (i < text.Length)
		{
			int open = text.IndexOf('<', i);
			if (open < 0)
			{
				break;
			}
			int close = text.IndexOf('>', open + 1);
			if (close < 0)
			{
				break;
			}
			string tag = text.Substring(open + 1, close - open - 1).Trim();
			if (tag.StartsWith('?') || tag.StartsWith('!'))
			{
				i = close + 1;
				continue;
			}
			if (tag.StartsWith('/'))
			{
				if (stack.Count > 0)
				{
					string name = stack[^1];
					// A leaf: the element opened and closed with only text between (no child tag after the value start).
					if (valueStart >= 0)
					{
						string value = text.Substring(valueStart, open - valueStart).Trim();
						fields.Add(new Field(string.Join('/', stack), name, value));
					}
					stack.RemoveAt(stack.Count - 1);
				}
				valueStart = -1;
				i = close + 1;
				continue;
			}
			bool selfClosing = tag.EndsWith('/');
			string elementName = (selfClosing ? tag[..^1] : tag).Split(' ', 2)[0];
			if (selfClosing)
			{
				fields.Add(new Field(string.Join('/', stack.Append(elementName)), elementName, ""));
				i = close + 1;
				continue;
			}
			stack.Add(elementName);
			valueStart = close + 1;
			i = close + 1;
		}
		return fields;
	}

	private static Dictionary<string, int>? _exeOffsets;

	/// <summary>
	/// The ambient serializer's element name -> object offset pairs, decoded from Anno1800.exe at run time:
	/// <c>sub_141c70b20</c> passes each field as <c>LEA r8,[rsi+disp]</c> (the field) followed by <c>LEA rdx,[rip+name]</c>
	/// (its element name). Water sub-fields are relative to the <c>&lt;Water&gt;</c> block (CAmbientSettings+0xB30).
	/// </summary>
	internal static IReadOnlyDictionary<string, int> ExeOffsets()
	{
		if (_exeOffsets != null)
		{
			return _exeOffsets;
		}
		Dictionary<string, int> map = new(StringComparer.Ordinal);
		_exeOffsets = map;
		const ulong Start = 0x141c70b20, End = 0x141c719f0;
		if (IslandEditor.Core.Games.GameExecutable.Anno1800 is not { } exe || exe.Read(Start, (int)(End - Start), out _) is not { } code)
		{
			Log.NotFound("NF-AMBIENT-OFFSETS", "ambient.exe", "Anno1800.exe is not open, so the ambient serializer sub_141c70b20 cannot be decoded for field offsets");
			return map;
		}
		int? field = null;
		for (int i = 0; i + 7 <= code.Length; i++)
		{
			if ((code[i] == 0x4c || code[i] == 0x4d) && code[i + 1] == 0x8d && (code[i + 2] & 7) != 4)
			{
				if ((code[i + 2] & 0xf8) == 0x80)
				{
					field = BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 3, 4));
					i += 6;
					continue;
				}
				if ((code[i + 2] & 0xf8) == 0x40)
				{
					field = (sbyte)code[i + 3];
					i += 3;
					continue;
				}
			}
			if (code[i] == 0x48 && code[i + 1] == 0x8d && code[i + 2] == 0x15)
			{
				ulong target = Start + (ulong)i + 7 + (ulong)(long)BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i + 3, 4));
				if (exe.Read(target, 64, out _) is { } raw)
				{
					int length = Array.IndexOf(raw, (byte)0);
					string name = length > 0 ? Encoding.ASCII.GetString(raw, 0, length) : "";
					if (name.Length > 0 && name.All(c => c is >= ' ' and <= '~') && field is int offset && offset >= 0)
					{
						map.TryAdd(name, offset);
					}
				}
				field = null;
				i += 6;
			}
		}
		return map;
	}

	/// <summary>Prints the whole table once per document: path, value, exe offset, who read it; then the unread names.</summary>
	internal static void Report(string path, string text)
	{
		List<Field> fields = Parse(text);
		IReadOnlyDictionary<string, int> offsets = ExeOffsets();
		int read = 0;
		List<string> unread = [];
		foreach (Field f in fields)
		{
			// A component (r/g/b/a, x/y/z/w) is read through its element (Rgb("AmbientVariance"), Vector("LightDirection")), so
			// it counts as read when its direct parent element was asked for. Section-level reads do not credit whole blocks.
			string? reader = AmbientFieldUse.ReaderOf(f.Name);
			string[] segments = f.Path.Split('/');
			if (reader == null && f.Name is "r" or "g" or "b" or "a" or "x" or "y" or "z" or "w" && segments.Length >= 2)
			{
				reader = AmbientFieldUse.ReaderOf(segments[^2]);
			}
			if (reader != null)
			{
				read++;
			}
			else
			{
				unread.Add(f.Path);
			}
			string offset = offsets.TryGetValue(f.Name, out int o) ? $"+0x{o:x}" : "-";
			Console.WriteLine($"ambient  {f.Path} = {(f.Value.Length == 0 ? "(empty)" : f.Value)}  [exe {offset}]  {(reader != null ? "read by " + reader : "NOT READ by the viewer")}");
		}
		Log.Info("ambient.full", $"ambient  {path}: {fields.Count} field(s), {read} read by the viewer, {unread.Count} not read; serializer offsets decoded for {offsets.Count} element name(s) from Anno1800.exe sub_141c70b20");
		if (unread.Count > 0)
		{
			Log.Omission("RO-AMBIENT-FIELD", "ambient.unread." + path, $"ambient {path}: {unread.Count} field(s) have no viewer reader: {string.Join(", ", unread)}");
		}
	}
}
