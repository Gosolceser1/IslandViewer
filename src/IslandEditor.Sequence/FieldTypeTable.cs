using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace IslandEditor.Sequence;

/// <summary>
/// FileDB field types taken from the engine's own serializers (Anno 1800):
/// <c>docs/anno1800/readers/data/ANNO1800-FIELD-TYPES-EXE.tsv</c>, embedded here. Every row is one field
/// path whose read call was found in the serializer that reads it, and whose payload size in the shipped
/// files agrees with that call (the evidence column holds the address and instruction).
///
/// <para>The engine types a field by the code that reads its document, not by its name, so a row
/// matches only its own path, or a path that ends with it (a serializer reads its own subtree wherever
/// that subtree sits, e.g. <c>LowPolyData/...</c> under <c>Prop</c> and under <c>Config</c>). A field no
/// row covers, or whose payload length the row's type does not accept, stays raw bytes.</para>
/// </summary>
internal sealed class FieldTypeTable
{
	private const string ResourceName = "FieldTypes.Anno1800.tsv";

	private readonly Dictionary<string, string> _byPath;

	private FieldTypeTable(Dictionary<string, string> byPath)
	{
		_byPath = byPath;
	}

	public int Count => _byPath.Count;

	/// <summary>The embedded Anno 1800 table, or null when this build has none.</summary>
	public static FieldTypeTable? Anno1800 { get; } = Load();

	private static FieldTypeTable? Load()
	{
		using Stream? stream = typeof(FieldTypeTable).Assembly.GetManifestResourceStream(ResourceName);
		if (stream == null)
		{
			return null;
		}
		using StreamReader reader = new(stream, Encoding.UTF8);
		Dictionary<string, string> map = new(StringComparer.Ordinal);
		bool header = false;
		for (string? line = reader.ReadLine(); line != null; line = reader.ReadLine())
		{
			if (line.StartsWith('#') || line.Length == 0)
			{
				continue;
			}
			if (!header)
			{
				header = true;
				continue;
			}
			string[] parts = line.Split('\t');
			if (parts.Length >= 2)
			{
				map[parts[0]] = parts[1];
			}
		}
		return new FieldTypeTable(map);
	}

	/// <summary>The row for <paramref name="path"/>: the exact path, else the longest row it ends with.</summary>
	public string? KindOf(string path)
	{
		if (_byPath.TryGetValue(path, out string? kind))
		{
			return kind;
		}
		for (int slash = path.IndexOf('/'); slash >= 0; slash = path.IndexOf('/', slash + 1))
		{
			if (_byPath.TryGetValue(path[(slash + 1)..], out kind))
			{
				return kind;
			}
		}
		return null;
	}

	/// <summary>Decodes a field when its path has a row and the payload length fits that row's type.</summary>
	public bool TryDecode(string path, ReadOnlySpan<byte> b, out string kind, out string text)
	{
		text = "";
		kind = KindOf(path) ?? "";
		int? size = kind switch
		{
			"UInt8" => 1,
			"Bits16" => 2,
			"Int32" or "Float" => 4,
			"Int64" or "Float2" => 8,
			"Float3" => 12,
			"Float4" or "Bytes16" => 16,
			_ => null,
		};
		if (kind.Length == 0 || b.Length == 0 || (size != null && b.Length != size))
		{
			return false;
		}
		switch (kind)
		{
			case "UInt8":
				text = b[0].ToString(CultureInfo.InvariantCulture);
				return true;
			case "UInt8Array":
				text = string.Join(" ", b.ToArray());
				return true;
			case "Bits16":
				// The 2-byte readers' signedness is not established: both readings are printed.
				text = $"{BinaryPrimitives.ReadUInt16LittleEndian(b)} (i16 {BinaryPrimitives.ReadInt16LittleEndian(b)})";
				return true;
			case "Int32":
				text = BinaryPrimitives.ReadInt32LittleEndian(b).ToString(CultureInfo.InvariantCulture);
				return true;
			case "Int64":
				text = BinaryPrimitives.ReadInt64LittleEndian(b).ToString(CultureInfo.InvariantCulture);
				return true;
			case "Float" or "Float2" or "Float3" or "Float4":
				string[] floats = new string[b.Length / 4];
				for (int i = 0; i < floats.Length; i++)
				{
					floats[i] = BinaryPrimitives.ReadSingleLittleEndian(b.Slice(i * 4, 4)).ToString("R", CultureInfo.InvariantCulture);
				}
				text = string.Join(" ", floats);
				return true;
			case "Bytes16":
				text = Convert.ToHexString(b);
				return true;
			case "Utf16" when b.Length % 2 == 0:
				text = Encoding.Unicode.GetString(b).TrimEnd('\0');
				return true;
			case "Ascii":
				text = Encoding.ASCII.GetString(b).TrimEnd('\0');
				return true;
			default:
				return false;
		}
	}
}
