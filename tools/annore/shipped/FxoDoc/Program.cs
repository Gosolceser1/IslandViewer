using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

// Dumps the FileDB node tree of shipped .fxo effect containers, one row per attribute, so the
// effect's constant-buffer / constant / technique vocabulary can be read without a Ghidra session.
//
//   FxoDoc <gameFolder> <filter|all> <out.tsv>
//
// <filter> is a substring of the index path (one hash2 family, e.g. 0149259f6ac9ea4e31a6d42d97e98883),
// or "all". Rows: path, bytes, nodeIndex, nodePath, attributeName, text (printable ASCII only).
// Nodes that carry no printable attribute still get one row with empty attribute/text so the tree
// shape survives the flattening.
if (args.Length < 3)
{
    Console.Error.WriteLine("usage: FxoDoc <gameFolder> <filter|all> <out.tsv>");
    Console.Error.WriteLine("       FxoDoc <gameFolder> --extract <pathListFile> <outDir>");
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

// --extract: one index path per line, written to <outDir>\<flat name>. Used for the shipped .fxh
// includes, which the .fx sources name but the cache does not carry.
if (string.Equals(args[1], "--extract", StringComparison.OrdinalIgnoreCase))
{
    string outDir = Path.GetFullPath(args[3]);
    Directory.CreateDirectory(outDir);
    int written = 0;
    int missing = 0;
    foreach (string line in File.ReadLines(args[2]))
    {
        string path = line.Trim();
        if (path.Length == 0)
        {
            continue;
        }
        if (!source.TryFind(path, out GameSourceEntry entry))
        {
            Console.WriteLine($"NOT FOUND  {path}");
            missing++;
            continue;
        }
        File.WriteAllBytes(Path.Combine(outDir, path.Replace('/', '_')), source.Read(path));
        written++;
    }
    Console.WriteLine($"{written:N0} written, {missing:N0} not found -> {outDir}");
    return missing == 0 ? 0 : 1;
}

string filter = args[1];
string[] paths = source.Paths
    .Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
    .Where(path => filter == "all" || path.Contains(filter, StringComparison.OrdinalIgnoreCase))
    .Order(StringComparer.Ordinal)
    .ToArray();

Console.WriteLine($"fxo matching '{filter}': {paths.Length}");

using StreamWriter writer = new(args[2], false, new UTF8Encoding(false));
writer.WriteLine("path\tbytes\tnode\tnode_path\tattribute\ttext");
long rows = 0;
foreach (string path in paths)
{
    byte[] bytes = source.Read(path);
    FileDbDocument document;
    try
    {
        document = FileDbDocument.Read(bytes, IslandEditor.Core.Games.GameProfiles.Anno1800.FileDb, path);
    }
    catch (Exception ex)
    {
        writer.WriteLine(string.Join('\t', path, bytes.Length.ToString(CultureInfo.InvariantCulture), "-1", "UNREADABLE", ex.GetType().Name, ex.Message));
        rows++;
        continue;
    }

    int nodeIndex = 0;
    foreach (FileDbNode node in document.Nodes())
    {
        bool any = false;
        foreach (FileDbAttribute attribute in node.Attributes)
        {
            string text = Printable(attribute.Content);
            writer.WriteLine(string.Join('\t', path, bytes.Length.ToString(CultureInfo.InvariantCulture), nodeIndex.ToString(CultureInfo.InvariantCulture), Escape(node.Path), attribute.Name, Escape(text)));
            rows++;
            any = true;
        }
        if (!any)
        {
            writer.WriteLine(string.Join('\t', path, bytes.Length.ToString(CultureInfo.InvariantCulture), nodeIndex.ToString(CultureInfo.InvariantCulture), Escape(node.Path), "", ""));
            rows++;
        }
        nodeIndex++;
    }
}

Console.WriteLine($"rows {rows:N0} -> {args[2]}");
return 0;

// A name is stored as a NUL-terminated ASCII string; a value may be text or raw bytes. Only the
// printable part is reported, and an attribute whose payload is binary reports an empty text.
static string Printable(ReadOnlySpan<byte> content)
{
    int end = content.IndexOf((byte)0);
    if (end < 0)
    {
        end = content.Length;
    }
    for (int i = 0; i < end; i++)
    {
        if (content[i] < 0x20 || content[i] > 0x7E)
        {
            return "";
        }
    }
    return Encoding.ASCII.GetString(content[..end]);
}

static string Escape(string text)
{
    StringBuilder builder = new(text.Length);
    foreach (char c in text)
    {
        builder.Append(c switch
        {
            '\t' => "\\t",
            '\r' => "\\r",
            '\n' => "\\n",
            _ => c,
        });
    }
    return builder.ToString();
}
