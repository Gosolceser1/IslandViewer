using System.Security.Cryptography;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

// Enumerates the shipped .fx sources and .fxo cache containers and hashes every .fx file.
//
//   ShaderCacheProbe <gameFolder> <fx.tsv> <fxo.tsv>
//
// <fx.tsv>  : path, bytes, md5
// <fxo.tsv> : path (one per line)
//
// The .fxo name is <hash1>_<hash2>_<hash3>.fxo; hash2 is the MD5 of the .fx bytes. This tool only
// reads the game's own bytes; the matching is done by compare_shader_cache.py.
if (args.Length != 3 && args.Length != 5)
{
    Console.Error.WriteLine("usage: ShaderCacheProbe <gameFolder> <fx.tsv> <fxo.tsv> [--extract <dir>]");
    return 2;
}

string? extractDir = args.Length == 5 && args[3] == "--extract" ? args[4] : null;
if (extractDir is not null)
{
    Directory.CreateDirectory(extractDir);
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

string[] fx = source.Paths
    .Where(path => path.EndsWith(".fx", StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();
string[] fxo = source.Paths
    .Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();

Console.WriteLine($"fx {fx.Length}  fxo {fxo.Length}");

using (StreamWriter writer = new(args[1], false, new System.Text.UTF8Encoding(false)))
{
    writer.WriteLine("path\tbytes\tmd5");
    foreach (string path in fx)
    {
        byte[] bytes = source.Read(path);
        writer.WriteLine($"{path}\t{bytes.Length}\t{Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant()}");
        if (extractDir is not null)
        {
            File.WriteAllBytes(Path.Combine(extractDir, Path.GetFileName(path)), bytes);
        }
    }
}

using (StreamWriter writer = new(args[2], false, new System.Text.UTF8Encoding(false)))
{
    writer.WriteLine("path");
    foreach (string path in fxo)
    {
        writer.WriteLine(path);
    }
}

Console.WriteLine($"wrote {args[1]} and {args[2]}");
return 0;
