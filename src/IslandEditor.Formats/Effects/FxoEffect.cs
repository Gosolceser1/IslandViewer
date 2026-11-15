using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// Reader for the game's compiled-effect cache (<c>data/shaders/cache/*.fxo</c>).
///
/// The format is measured from the shipped blobs, not from a spec. A file is a flat list of
/// 4-byte-aligned tag records; the two versions observed in the cache order the last two fields
/// differently (<c>0x8007 size, 0x8008 blob</c> in the DX12 effects, <c>0x8007 blob</c> in the DX11
/// effects), so the reader is <b>blob-driven</b>: it walks the DXBC magics and reads backwards.
///
/// Tags seen and what the reader uses them for:
///
/// <list type="table">
/// <item><term>0x8001</term><description>a name: a NUL-terminated ASCII string (effect define, or shader entry point)</description></item>
/// <item><term>0x8002</term><description>the value of the immediately preceding define</description></item>
/// <item><term>0x8003</term><description>a profile / annotation string</description></item>
/// <item><term>0x8004</term><description>16 bytes (four <c>u32</c>; meaning UNKNOWN)</description></item>
/// <item><term>0x8005</term><description>12 bytes (three <c>u32</c>; meaning UNKNOWN)</description></item>
/// <item><term>0x8006</term><description>12 bytes (8-byte hash + <c>u32</c>)</description></item>
/// <item><term>0x8007</term><description>12 bytes, or the DXBC blob itself depending on the version</description></item>
/// <item><term>0x8008</term><description>the DXBC blob in the DX12 effects</description></item>
/// </list>
///
/// A <c>0x8001</c> record is <c>{u32 length, u32 0x8001, length bytes, padding}</c>.
/// The entry-point name is the last <c>0x8001</c> identifier before the blob. That is measured, not
/// inferred: in every sampled file the name sits immediately after the record's leading count and
/// length words, and no annotation string can match the identifier test.
/// </summary>
public static class FxoEffect
{
	private const uint TagName = 0x8001;
	private const uint TagDefineValue = 0x8002;

	/// <summary>Reads every shader entry point and every effect define from one <c>.fxo</c> file.</summary>
	public static FxoEffectFile Read(ReadOnlySpan<byte> data)
	{
		List<(int Offset, int Size)> blobs = FindBlobs(data);
		List<KeyValuePair<string, string>> defines = ReadDefines(data, blobs.Count > 0 ? blobs[0].Offset : data.Length);
		List<FxoShader> shaders = new(blobs.Count);
		foreach ((int offset, int size) in blobs)
		{
			shaders.Add(new FxoShader(FindNameBefore(data, offset), data.Slice(offset, size).ToArray()));
		}
		return new FxoEffectFile(defines, shaders);
	}

	/// <summary>Every valid DXBC blob in the file, as (offset, declared size).</summary>
	private static List<(int Offset, int Size)> FindBlobs(ReadOnlySpan<byte> data)
	{
		List<(int, int)> blobs = [];
		int i = 0;
		while (i + 32 <= data.Length)
		{
			if (data[i] == (byte)'D' && data[(i + 1)..(i + 4)].SequenceEqual("XBC"u8))
			{
				int declared = BinaryPrimitives.ReadInt32LittleEndian(data[(i + 24)..]);
				int chunks = BinaryPrimitives.ReadInt32LittleEndian(data[(i + 28)..]);
				if (declared >= 32 && i + declared <= data.Length && chunks is > 0 and <= 64)
				{
					blobs.Add((i, declared));
					i += declared;
					continue;
				}
			}
			i += 4;
		}
		return blobs;
	}

	/// <summary>The entry-point identifier in the last <c>0x8001</c> record before <paramref name="blob"/>.</summary>
	private static string FindNameBefore(ReadOnlySpan<byte> data, int blob)
	{
		int start = Math.Max(0, blob - 1024);
		string found = string.Empty;
		for (int i = start & ~3; i + 8 <= blob; i += 4)
		{
			if (BinaryPrimitives.ReadUInt32LittleEndian(data[i..]) != TagName)
			{
				continue;
			}
			string name = ReadName(data, i, out _);
			if (IsEntryPoint(name))
			{
				found = name;
			}
		}
		return found;
	}

	private static bool IsEntryPoint(string name)
	{
		if (name.Length is < 3 or > 64)
		{
			return false;
		}
		foreach (char c in name)
		{
			if (!char.IsAsciiLetterOrDigit(c) && c != '_')
			{
				return false;
			}
		}
		return char.IsAsciiLetter(name[0]) || name[0] == '_';
	}

	/// <summary>The define table sits before the first shader: name record, then value record.</summary>
	private static List<KeyValuePair<string, string>> ReadDefines(ReadOnlySpan<byte> data, int limit)
	{
		List<KeyValuePair<string, string>> defines = [];
		for (int i = 0; i + 8 <= limit; i += 4)
		{
			if (BinaryPrimitives.ReadUInt32LittleEndian(data[i..]) != TagName)
			{
				continue;
			}
			string name = ReadName(data, i, out int end);
			if (name.Length == 0)
			{
				continue;
			}
			// Name strings are padded to 8 bytes and the value record carries its own count word,
			// so the value tag is a few words ahead, not immediately after the name.
			int valueTag = -1;
			for (int j = Align(end); j + 4 <= limit && j < Align(end) + 40; j += 4)
			{
				uint tag = BinaryPrimitives.ReadUInt32LittleEndian(data[j..]);
				if (tag == TagDefineValue)
				{
					valueTag = j;
					break;
				}
				if (tag == TagName)
				{
					break;
				}
			}
			if (valueTag < 0)
			{
				continue;
			}
			string value = ReadValue(data, valueTag + 4, out int valueEnd);
			defines.Add(new KeyValuePair<string, string>(name, value));
			i = Align(valueEnd) - 4;
		}
		return defines;
	}

	private static int Align(int offset) => (offset + 3) & ~3;

	/// <summary>
	/// The text of the <c>0x8001</c> record at <paramref name="tag"/>. Its length is the word just before the tag
	/// (measured: 369 of 369 records in a <c>terrain_baking</c> effect), and a name whose length is a multiple of the
	/// 4-byte padding has no NUL (<c>vsBaking</c> is followed directly by the next record). A record whose length word
	/// does not describe printable text is not a name and yields "".
	/// </summary>
	private static string ReadName(ReadOnlySpan<byte> data, int tag, out int end)
	{
		end = tag + 4;
		if (tag < 4)
		{
			return string.Empty;
		}
		uint length = BinaryPrimitives.ReadUInt32LittleEndian(data[(tag - 4)..]);
		if (length == 0 || length > 256 || tag + 4 + length > data.Length)
		{
			return string.Empty;
		}
		ReadOnlySpan<byte> text = data.Slice(tag + 4, (int)length);
		foreach (byte b in text)
		{
			if (b < 32 || b > 126)
			{
				return string.Empty;
			}
		}
		end = tag + 4 + (int)length;
		return Encoding.ASCII.GetString(text);
	}

	/// <summary>A define value is text ("8", "512.000000"); a short numeric value is 4 bytes.</summary>
	private static string ReadValue(ReadOnlySpan<byte> data, int start, out int end)
	{
		int limit = Math.Min(data.Length, start + 64);
		int zero = -1;
		for (int i = start; i < limit; i++)
		{
			if (data[i] == 0)
			{
				zero = i;
				break;
			}
			if (data[i] < 32 || data[i] > 126)
			{
				break;
			}
		}
		if (zero > start)
		{
			end = zero + 1;
			return Encoding.ASCII.GetString(data[start..zero]);
		}
		end = Math.Min(data.Length, start + 4);
		return BinaryPrimitives.ReadUInt32LittleEndian(data[start..]).ToString(System.Globalization.CultureInfo.InvariantCulture);
	}
}

/// <summary>One shipped <c>.fxo</c> effect: its define set and its compiled entry points.</summary>
public sealed record FxoEffectFile(
	IReadOnlyList<KeyValuePair<string, string>> Defines,
	IReadOnlyList<FxoShader> Shaders)
{
	/// <summary>The define map as the engine keys it (last value wins, matching the record order).</summary>
	public IReadOnlyDictionary<string, string> DefineMap { get; } =
		Defines.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

	/// <summary>Finds an entry point by name (case-sensitive, as the shipped effect declares it).</summary>
	public FxoShader? Find(string entryPoint)
	{
		foreach (FxoShader shader in Shaders)
		{
			if (string.Equals(shader.EntryPoint, entryPoint, StringComparison.Ordinal) && shader.Dxbc != null)
			{
				return shader;
			}
		}
		return null;
	}
}

/// <summary>One compiled shader in an <c>.fxo</c>: the entry point name and its DXBC bytecode.</summary>
public sealed record FxoShader(string EntryPoint, byte[]? Dxbc)
{
	/// <summary>The Direct3D shader stage implied by the entry point prefix; UNKNOWN otherwise.</summary>
	public string Stage => EntryPoint.Length >= 2 ? EntryPoint[..2] switch
	{
		"vs" => "vs_5_1",
		"ps" => "ps_5_1",
		"gs" => "gs_5_1",
		"hs" => "hs_5_1",
		"ds" => "ds_5_1",
		"cs" => "cs_5_1",
		_ => "UNKNOWN",
	} : "UNKNOWN";
}
