using System.Security.Cryptography;
using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

// Dumps every .fxo whose path contains a filter string (the hash2 family), with the define set in
// record order and candidate hashes. Used to recover the hash3 rule.
//
//   FxoDump <gameFolder> <hash2-or-"all"> <out.tsv>
//
// Columns: path, bytes, md5_whole, md5_prefix (bytes before the first DXBC blob), defines,
//          entries. hash3 is parsed from the filename by the Python side.
if (args.Length != 3)
{
    Console.Error.WriteLine("usage: FxoDump <gameFolder> <hash2|\"all\"> <out.tsv>");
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

string filter = args[1];
string[] paths = source.Paths
    .Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
    .Where(path => filter == "all" || path.Contains(filter, StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();

Console.WriteLine($"fxo matching '{filter}': {paths.Length}");

using StreamWriter writer = new(args[2], false, new UTF8Encoding(false));
writer.WriteLine("path\tbytes\tmd5_whole\tmd5_prefix\tmd5_blob0\tmd5_blobs\tmd5_tail\tdefines\tentries");
foreach (string path in paths)
{
    byte[] bytes = source.Read(path);
    FxoEffectFile effect = FxoEffect.Read(bytes);
    string defines = string.Join("\u001f", effect.Defines.Select(pair => $"{pair.Key}={pair.Value}"));
    string entries = string.Join(",", effect.Shaders.Select(shader => shader.EntryPoint));
    List<(int Offset, int Size)> blobs = FindBlobs(bytes);
    int firstBlob = blobs.Count > 0 ? blobs[0].Offset : -1;
    byte[] prefix = firstBlob > 0 ? bytes[..firstBlob] : bytes;
    byte[] blob0 = blobs.Count > 0 ? bytes.AsSpan(blobs[0].Offset, blobs[0].Size).ToArray() : [];
    byte[] allBlobs = blobs.Count > 0
        ? blobs.SelectMany(blob => bytes.AsSpan(blob.Offset, blob.Size).ToArray()).ToArray()
        : [];
    byte[] tail = firstBlob >= 0 ? bytes[firstBlob..] : [];
    writer.WriteLine(string.Join(
        "\t",
        path,
        bytes.Length,
        Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant(),
        Convert.ToHexString(MD5.HashData(prefix)).ToLowerInvariant(),
        Convert.ToHexString(MD5.HashData(blob0)).ToLowerInvariant(),
        Convert.ToHexString(MD5.HashData(allBlobs)).ToLowerInvariant(),
        Convert.ToHexString(MD5.HashData(tail)).ToLowerInvariant(),
        defines,
        entries));
}

Console.WriteLine($"wrote {args[2]}");
return 0;

static List<(int Offset, int Size)> FindBlobs(ReadOnlySpan<byte> data)
{
    List<(int, int)> blobs = [];
    int i = 0;
    while (i + 32 <= data.Length)
    {
        if (data[i] == (byte)'D' && data[(i + 1)..(i + 4)].SequenceEqual("XBC"u8))
        {
            int declared = BitConverter.ToInt32(data[(i + 24)..]);
            int chunks = BitConverter.ToInt32(data[(i + 28)..]);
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
