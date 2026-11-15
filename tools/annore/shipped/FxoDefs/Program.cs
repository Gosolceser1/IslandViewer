using System.Buffers.Binary;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

// Dumps every `.fxo` define record in record order, including name-only defines.
//
//   FxoDefs <gameFolder> <out.tsv> [filter]
//
// The existing FxoEffect reader (src/IslandEditor.Formats/Effects/FxoEffect.cs) reads only defines
// that carry a 0x8002 value record. hash3 also hashes name-only defines (`NAME=`), so this tool
// walks the tag records itself.
//
// Columns: path, defines (`NAME=VALUE` entries joined with U+001F; a name-only define is `NAME=`).
if (args.Length < 2)
{
    Console.Error.WriteLine("usage: FxoDefs <gameFolder> <out.tsv> [filter]");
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
writer.WriteLine("path\tdefines");
int count = 0;
foreach (string path in paths)
{
    byte[] data = source.Read(path);
    writer.WriteLine(path + "\t" + string.Join("\u001f", ReadDefines(data)));
    count++;
}
Console.WriteLine($"wrote {count} rows to {args[1]}");
return 0;

static List<string> ReadDefines(ReadOnlySpan<byte> data)
{
    List<string> defines = [];
    int offset = 0x14;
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

        defines.Add(name + "=" + value);
        offset += 12;
    }
    return defines;
}
