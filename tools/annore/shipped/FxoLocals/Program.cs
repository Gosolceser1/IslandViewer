using System.Buffers.Binary;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

// Dumps the global define table and the next define run (the serialized LocalDefines table) of
// every `.fxo`.
//
//   FxoLocals <gameFolder> <out.tsv> [filter]
//
// Columns: path, globals, locals
//   globals  every record of the define table at offset 0x14 (`NAME=VALUE`, `NAME=` when the
//            record carries no 0x8002 value), joined with U+001F
//   locals   the first define run after the global table — the serialized `LocalDefines` field
//            (`EffectFile+0xa0`), joined the same way; empty when the effect has none
//
// The second table is not always the vector the hash consumes (measured: it is for the terrain
// families, it is not for `cloth`), so callers must test it, not assume it.
if (args.Length < 2)
{
    Console.Error.WriteLine("usage: FxoLocals <gameFolder> <out.tsv> [filter]");
    return 2;
}

string maindata = Path.Combine(args[0], "maindata");
if (!Directory.Exists(maindata))
{
    maindata = args[0];
}

using GameFileDatabase database = GameFileDatabase.Open(maindata);
RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
using RdaFileSystemReader reader = index.OpenReader();
ArchiveGameDataSource source = new(index, reader);

string filter = args.Length > 2 ? args[2] : "";
string[] paths = source.Paths
    .Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
    .Where(path => filter.Length == 0 || path.Contains(filter, StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();

using StreamWriter writer = new(args[1], false, new System.Text.UTF8Encoding(false));
writer.WriteLine("path\tglobals\tlocals");
int count = 0;
foreach (string path in paths)
{
    byte[] data = source.Read(path);
    (List<string> globals, int end) = ReadTable(data, 0x14);
    List<string> locals = [];
    for (int offset = (end + 3) & ~3; offset + 12 <= Math.Min(data.Length, end + 0x2000); offset += 4)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]) == 1
            && BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]) is > 0 and <= 512
            && BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 8)..]) == 0x8001)
        {
            (locals, _) = ReadTable(data, offset);
            break;
        }
    }
    writer.WriteLine(path + "\t" + string.Join("\u001f", globals) + "\t" + string.Join("\u001f", locals));
    count++;
}
Console.WriteLine($"wrote {count} rows to {args[1]}");
return 0;

static (List<string>, int) ReadTable(ReadOnlySpan<byte> data, int offset)
{
    List<string> list = [];
    while (offset + 12 <= data.Length)
    {
        uint count = BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]);
        uint tag = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 8)..]);
        if (count != 1 || tag != 0x8001 || length > 512)
        {
            break;
        }

        string name = System.Text.Encoding.ASCII.GetString(data.Slice(offset + 12, (int)length));
        offset += 12 + Math.Max(8, (int)((length + 7) & ~7u));

        string value = "";
        if (offset + 8 <= data.Length)
        {
            uint valueLength = BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
            uint valueTag = BinaryPrimitives.ReadUInt32LittleEndian(data[(offset + 4)..]);
            if (valueLength != 0 && valueTag == 0x8002)
            {
                offset += 8;
                value = System.Text.Encoding.ASCII.GetString(data.Slice(offset, (int)valueLength));
                offset += Math.Max(8, (int)((valueLength + 7) & ~7u));
            }
        }

        list.Add(name + "=" + value);
        offset += 12;
    }
    return (list, offset);
}
