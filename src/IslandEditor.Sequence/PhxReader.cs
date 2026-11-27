using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace IslandEditor.Sequence;

/// <summary>
/// The engine's UI resources under <c>data/ui/studio/generated/&lt;guid&gt;</c> (Anno 1800, "PHX").
/// Only what is proven is decoded; the record grammar between these pieces is not, so the rest of a
/// file stays undecoded (the document keeps its size).
///
/// <list type="bullet">
/// <item><b>Tag</b>: 5 bytes, <c>PHX</c> + a two-letter kind from the exe's kind pool at 0x1454b0230
/// (<c>PHX SC WI IM VI FT TS GO BE LF CS FD TA EF EN CP PA LG VS EC</c>); 22/22 sampled files.</item>
/// <item><b>Class ids</b>: the u32 at <c>0x11</c> and the u32 at <c>0x65</c>. A template reference carries one
/// of them: 75/75 sampled non-PHXTS targets at 0x11, 11/11 PHXTS targets at 0x65, and PHXFT targets
/// referenced from PHXLF/PHXEC at 0x65 (all-template load, 2026-11-24).</item>
/// <item><b>Named strings</b>: <c>&lt;u32 crc32(text)&gt;&lt;u8 len&gt;&lt;0x01&gt;&lt;text&gt;</c>, where the hash is the
/// engine's CRC-32 (<c>FUN_1442bffd0</c>: table 0x1454a1c50, init 0xffffffff, returns <c>~crc</c>). Only
/// non-empty text is accepted: <c>crc32("") = 0</c> would validate any zero run.</item>
/// <item><b>Template references</b>: <c>&lt;u8 X&gt;&lt;0x01&gt;&lt;u32 class id&gt;&lt;16-byte GUID, little-endian
/// fields&gt;</c>; the GUID is a template file name (214 references in 22 sampled files name a shipped
/// template). Only RFC 4122 version-4 GUIDs are kept here (the shipped names are all v4); the loader
/// accepts a reference only when that file ships and its class id matches. <c>X</c> is kept unexplained.</item>
/// </list>
/// </summary>
internal static class PhxReader
{
	public const string Folder = "data/ui/studio/generated/";

	public static bool IsPhx(ReadOnlySpan<byte> data) =>
		data.Length >= 5 && data[0] == (byte)'P' && data[1] == (byte)'H' && data[2] == (byte)'X';

	public static GameDocument Read(string path, byte[] data)
	{
		string tag = Encoding.ASCII.GetString(data, 0, 5);
		GameNode root = new(GameNodeKind.Document, "", "");
		root.Children.Add(new GameNode(GameNodeKind.Field, "Tag", "Tag") { Text = tag });
		// Two u32 ids a template reference can carry: 0x11 (75/75 non-PHXTS sampled targets) and 0x65
		// (11/11 PHXTS targets; PHXFT targets referenced from PHXLF/PHXEC carry the reference id there too).
		foreach (int at in (int[])[0x11, 0x65])
		{
			if (data.Length >= at + 4)
			{
				GameNode classId = new(GameNodeKind.Field, "ClassId", "ClassId")
				{
					Text = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at)).ToString("x8", CultureInfo.InvariantCulture),
				};
				classId.Attributes.Add(new KeyValuePair<string, string>("offset", "0x" + at.ToString("x", CultureInfo.InvariantCulture)));
				root.Children.Add(classId);
			}
		}
		GameNode names = new(GameNodeKind.Element, "Names", "Names");
		GameNode refs = new(GameNodeKind.Element, "TemplateRefs", "TemplateRefs");
		for (int i = 0; i + 6 <= data.Length; i++)
		{
			if (data[i + 5] == 0x01)
			{
				int n = data[i + 4];
				if (n > 0 && i + 6 + n <= data.Length && IsPrintable(data.AsSpan(i + 6, n))
					&& BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i)) == Crc32(data.AsSpan(i + 6, n)))
				{
					GameNode name = new(GameNodeKind.Field, "Name", "Names/Name") { Text = Encoding.ASCII.GetString(data, i + 6, n) };
					name.Attributes.Add(new KeyValuePair<string, string>("offset", "0x" + i.ToString("x", CultureInfo.InvariantCulture)));
					names.Children.Add(name);
				}
			}
			if (data[i + 1] == 0x01 && i + 22 <= data.Length && IsGuidV4(data.AsSpan(i + 6, 16)))
			{
				Guid guid = new(data.AsSpan(i + 6, 16));
				GameNode reference = new(GameNodeKind.Field, "Template", "TemplateRefs/Template") { Text = guid.ToString("D") };
				reference.Attributes.Add(new KeyValuePair<string, string>("classId", BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i + 2)).ToString("x8", CultureInfo.InvariantCulture)));
				reference.Attributes.Add(new KeyValuePair<string, string>("x", data[i].ToString("x2", CultureInfo.InvariantCulture)));
				reference.Attributes.Add(new KeyValuePair<string, string>("offset", "0x" + i.ToString("x", CultureInfo.InvariantCulture)));
				refs.Children.Add(reference);
			}
		}
		root.Children.Add(names);
		root.Children.Add(refs);
		return new GameDocument(path, tag, data.LongLength, root);
	}

	/// <summary>
	/// The engine's name hash (<c>FUN_1442bffd0</c>): reflected CRC-32, init 0xffffffff, final <c>~crc</c>. The
	/// table is built from polynomial 0xEDB88320, whose entry 1 is 0x77073096 - the value at 0x1454a1c54,
	/// entry 1 of the exe's table at 0x1454a1c50.
	/// </summary>
	private static readonly uint[] CrcTable = BuildCrcTable();

	private static uint[] BuildCrcTable()
	{
		uint[] table = new uint[256];
		for (uint n = 0; n < 256; n++)
		{
			uint c = n;
			for (int k = 0; k < 8; k++)
			{
				c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
			}
			table[n] = c;
		}
		return table;
	}

	internal static uint Crc32(ReadOnlySpan<byte> bytes)
	{
		uint crc = 0xFFFFFFFFu;
		foreach (byte b in bytes)
		{
			crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
		}
		return ~crc;
	}

	private static bool IsPrintable(ReadOnlySpan<byte> text)
	{
		foreach (byte b in text)
		{
			if (b < 0x20 || b > 0x7E)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>RFC 4122: version nibble 4 (byte 7 high nibble in the little-endian-field layout), variant 10xx.</summary>
	private static bool IsGuidV4(ReadOnlySpan<byte> g) => (g[7] & 0xF0) == 0x40 && (g[8] & 0xC0) == 0x80;
}
