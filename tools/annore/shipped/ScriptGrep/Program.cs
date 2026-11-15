using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

// Cross-checks the Python-bridge table against the shipped Python sources.
//
//   ScriptGrep <gameFolder> <engine-python-api.tsv> <out.tsv>
//
// For every `data/script/**/*.py` line, records each dotted reference to one of the bridge modules
// and whether that reference (or its longest prefix) exists in the API table.
if (args.Length != 3)
{
    Console.Error.WriteLine("usage: ScriptGrep <gameFolder> <engine-python-api.tsv> <out.tsv>");
    return 2;
}

HashSet<string> api = new(StringComparer.Ordinal);
Dictionary<string, string> kind = new(StringComparer.Ordinal);
foreach (string line in File.ReadLines(args[1]))
{
    string[] p = line.Split('\t');
    if (p.Length < 6 || p[0] == "module")
    {
        continue;
    }
    api.Add(p[1]);
    kind[p[1]] = p[2];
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

string[] scripts = source.Paths
    .Where(path => path.EndsWith(".py", StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();

Regex reference = new(
    @"\b(?:Anno6|TextSources|uiscenes|rdmath|scriptengine)\.[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)*",
    RegexOptions.CultureInvariant);
HashSet<string> seen = new(StringComparer.Ordinal);
List<string> rows = [];
int filesWithHits = 0;
foreach (string path in scripts)
{
    string text;
    try
    {
        text = Encoding.UTF8.GetString(source.Read(path));
    }
    catch (DecoderFallbackException)
    {
        continue;
    }

    bool hit = false;
    string[] lines = text.Split('\n');
    for (int i = 0; i < lines.Length; i++)
    {
        foreach (Match match in reference.Matches(lines[i]))
        {
            string name = match.Value;
            string status;
            if (api.Contains(name))
            {
                status = "exact";
            }
            else
            {
                string prefix = name;
                status = "prefix";
                while (true)
                {
                    int dot = prefix.LastIndexOf('.');
                    if (dot <= 0)
                    {
                        status = "missing";
                        break;
                    }
                    prefix = prefix[..dot];
                    if (api.Contains(prefix))
                    {
                        break;
                    }
                }
            }
            string key = $"{path}\t{i + 1}\t{name}";
            if (!seen.Add(key))
            {
                continue;
            }
            rows.Add($"{key}\t{status}");
            hit = true;
        }
    }
    if (hit)
    {
        filesWithHits++;
    }
}

using (StreamWriter writer = new(args[2], false, new UTF8Encoding(false)))
{
    writer.WriteLine("file\tline\treference\tstatus");
    foreach (string row in rows)
    {
        writer.WriteLine(row);
    }
}

Console.WriteLine($"scripts {scripts.Length}  files with references {filesWithHits}  references {rows.Count}");
foreach (IGrouping<string, string> group in rows.GroupBy(row => row.Split('\t')[3]).OrderByDescending(g => g.Count()))
{
    Console.WriteLine($"  {group.Key}: {group.Count()}");
}
return 0;
