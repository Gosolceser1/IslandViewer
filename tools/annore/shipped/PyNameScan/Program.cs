using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using PyNameScan;

// Byte-level name scan over the shipped Python tree.
//
//   PyNameScan <gameFolder> <out.tsv> [--extract <dir>] [--patterns a,b,c]
//
// .pyc rows are byte offsets (CPython 3.5 marshal stores identifiers as UTF-8 with a length
// prefix, so a raw search is valid); .py rows are 1-based line numbers. Nothing is written to
// the game; the optional --extract directory receives the raw files for independent checking.
if (args.Length < 2)
{
    Console.Error.WriteLine("usage: PyNameScan <gameFolder> <out.tsv> [--extract <dir>] [--patterns a,b,c]");
    return 2;
}

string gameFolder = args[0];
string outPath = args[1];
string? extractDir = null;
string? listPath = null;
string[] patterns = ["loadSession", "onMenuOpened", "onSessionLoaded", "unloadSession", "GameEvents", "Anno6"];
for (int i = 2; i < args.Length; i++)
{
    if (args[i] == "--extract" && i + 1 < args.Length)
    {
        extractDir = args[++i];
    }
    else if (args[i] == "--list" && i + 1 < args.Length)
    {
        listPath = args[++i];
    }
    else if (args[i] == "--patterns" && i + 1 < args.Length)
    {
        patterns = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
    else
    {
        Console.Error.WriteLine($"unknown argument {args[i]}");
        return 2;
    }
}

string maindata = Path.Combine(gameFolder, "maindata");
if (!Directory.Exists(maindata))
{
    maindata = gameFolder;
}

using GameFileDatabase database = GameFileDatabase.Open(maindata);
RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
using RdaFileSystemReader reader = index.OpenReader();
ArchiveGameDataSource source = new(index, reader);

string[] py = source.Paths.Where(p => p.EndsWith(".py", StringComparison.OrdinalIgnoreCase)).ToArray();
string[] pyc = source.Paths.Where(p => p.EndsWith(".pyc", StringComparison.OrdinalIgnoreCase)).ToArray();
Array.Sort(py, StringComparer.Ordinal);
Array.Sort(pyc, StringComparer.Ordinal);

Encoding strict = new UTF8Encoding(false, true);
List<string> rows = new();
long pycBytes = 0, pyBytes = 0;
int pycWithHit = 0, pyWithHit = 0;
Dictionary<string, int> pycHits = patterns.ToDictionary(p => p, _ => 0, StringComparer.Ordinal);
Dictionary<string, int> pyHits = patterns.ToDictionary(p => p, _ => 0, StringComparer.Ordinal);

if (extractDir != null)
{
    Directory.CreateDirectory(extractDir);
}

if (listPath != null)
{
    using StreamWriter list = new(listPath, false, new UTF8Encoding(false));
    foreach (string path in py)
    {
        list.WriteLine(path);
    }
    foreach (string path in pyc)
    {
        list.WriteLine(path);
    }
}

foreach (string path in pyc)
{
    byte[] bytes;
    try
    {
        bytes = source.Read(path);
    }
    catch (Exception ex)
    {
        rows.Add($"{path}\tpyc\t<read-error>\t-1\t{ex.GetType().Name}: {ex.Message}\tread-error");
        continue;
    }
    pycBytes += bytes.Length;
    if (extractDir != null)
    {
        string target = Path.Combine(extractDir, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, bytes);
    }

    bool fileHit = false;
    foreach (string pattern in patterns)
    {
        foreach (int offset in Scanner.FindAscii(bytes, pattern))
        {
            rows.Add($"{path}\tpyc\t{pattern}\t{offset}\t{Scanner.Context(bytes, offset, pattern.Length)}\tascii");
            pycHits[pattern]++;
            fileHit = true;
        }
        foreach (int offset in Scanner.FindUtf16(bytes, pattern))
        {
            rows.Add($"{path}\tpyc\t{pattern}\t{offset}\t{Scanner.Context(bytes, offset, pattern.Length * 2)}\tutf16");
            pycHits[pattern]++;
            fileHit = true;
        }
    }
    if (fileHit)
    {
        pycWithHit++;
    }
}

Regex importLine = new(@"^\s*(?:from\s+[A-Za-z_][\w.]*\s+import\s+.*|import\s+[A-Za-z_][\w.]*(?:\s+as\s+\w+)?)\s*$",
    RegexOptions.CultureInvariant);
Regex wrapperDef = new(@"^\s*def\s+(loadSession|onMenuOpened)\b|setattr\s*\(\s*Anno6", RegexOptions.CultureInvariant);

foreach (string path in py)
{
    string text;
    try
    {
        byte[] raw = source.Read(path);
        pyBytes += raw.Length;
        text = strict.GetString(raw);
    }
    catch (DecoderFallbackException)
    {
        rows.Add($"{path}\tpy\t<decode-error>\t-1\tnot UTF-8\tdecode-error");
        continue;
    }
    if (extractDir != null)
    {
        string target = Path.Combine(extractDir, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text, new UTF8Encoding(false));
    }

    string[] lines = text.Split('\n');
    bool fileHit = false;
    for (int i = 0; i < lines.Length; i++)
    {
        string line = lines[i];
        foreach (string pattern in patterns)
        {
            if (line.Contains(pattern, StringComparison.Ordinal))
            {
                rows.Add($"{path}\tpy\t{pattern}\t{i + 1}\t{line.Trim()}\ttext");
                pyHits[pattern]++;
                fileHit = true;
            }
        }
        if (importLine.IsMatch(line) && (line.Contains("Anno6", StringComparison.Ordinal) ||
                                          line.Contains("TextSources", StringComparison.Ordinal) ||
                                          line.Contains("uiscenes", StringComparison.Ordinal) ||
                                          line.Contains("rdmath", StringComparison.Ordinal) ||
                                          line.Contains("scriptengine", StringComparison.Ordinal)))
        {
            rows.Add($"{path}\tpy\t<import>\t{i + 1}\t{line.Trim()}\timport");
        }
        if (wrapperDef.IsMatch(line))
        {
            rows.Add($"{path}\tpy\t<wrapper-def>\t{i + 1}\t{line.Trim()}\twrapper");
        }
    }
    if (fileHit)
    {
        pyWithHit++;
    }
}

using (StreamWriter writer = new(outPath, false, new UTF8Encoding(false)))
{
    writer.WriteLine("file\tkind\tname\toffset_or_line\tcontext\tmatch");
    foreach (string row in rows)
    {
        writer.WriteLine(row);
    }
}

Console.WriteLine($"py files {py.Length}  pyc files {pyc.Length}  py bytes {pyBytes:N0}  pyc bytes {pycBytes:N0}");
Console.WriteLine($"pyc files with any pattern {pycWithHit}  py files with any pattern {pyWithHit}  rows {rows.Count}");
foreach (string pattern in patterns)
{
    Console.WriteLine($"  {pattern}: pyc {pycHits[pattern]}  py {pyHits[pattern]}");
}
return 0;
