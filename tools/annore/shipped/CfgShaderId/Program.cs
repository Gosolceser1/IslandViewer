using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;

// Read-only histogram of <ShaderID> over every shipped .cfg.
//
//   dotnet run --project tools/annore/shipped/CfgShaderId -- "<game>" [outDir]
//
// Opens <game>\maindata once (file.db -> RdaFileSystem), reads all live .cfg entries, and writes:
//   <outDir>\all\<flattened>.cfg              decoded text (UTF-8), for later work
//   <outDir>\cfg-shaderid-per-file.tsv        path, count, ids
//   <outDir>\cfg-shaderid-histogram.tsv       id, occurrences, files
// Default outDir: %TEMP%\opencode\cfg-population
internal static class Program
{
    private static readonly Regex ShaderId = new Regex(@"<ShaderID>\s*(\d+)\s*</ShaderID>", RegexOptions.Compiled);

    private static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("usage: CfgShaderId <gameFolder> [outDir]");
            return 2;
        }

        string maindata = Path.Combine(args[0], "maindata");
        string outDir = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "opencode", "cfg-population");
        string allDir = Path.Combine(outDir, "all");
        Directory.CreateDirectory(allDir);

        using GameFileDatabase database = GameFileDatabase.Open(maindata);
        RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
        using RdaFileSystemReader reader = index.OpenReader();

        var occurrences = new SortedDictionary<int, int>();
        var filesPerId = new SortedDictionary<int, int>();
        var perFile = new List<string> { "path\tcount\tvalues" };
        int files = 0, withId = 0, failed = 0;
        long bytes = 0;

        foreach (var record in database.Files)
        {
            string path = record.Path.Replace('\\', '/');
            if (!path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                if (!index.TryFind(path, out RdaFileSystemEntry entry))
                {
                    failed++;
                    perFile.Add(path + "\tNOT FOUND\t");
                    continue;
                }

                byte[] data = reader.Read(entry);
                bytes += data.Length;
                string text = Encoding.UTF8.GetString(data);
                File.WriteAllText(Path.Combine(allDir, path.Replace('/', '_')), text, new UTF8Encoding(false));

                var ids = new List<int>();
                foreach (Match m in ShaderId.Matches(text))
                {
                    int id = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    ids.Add(id);
                    occurrences[id] = occurrences.TryGetValue(id, out int c) ? c + 1 : 1;
                }

                if (ids.Count > 0)
                {
                    withId++;
                    foreach (int distinct in ids.Distinct())
                    {
                        filesPerId[distinct] = filesPerId.TryGetValue(distinct, out int f) ? f + 1 : 1;
                    }
                }

                perFile.Add(path + "\t" + ids.Count + "\t" + string.Join(",", ids));
                files++;
            }
            catch (Exception ex)
            {
                failed++;
                perFile.Add(path + "\tERROR\t" + ex.GetType().Name + ": " + ex.Message.Replace('\t', ' '));
            }
        }

        File.WriteAllLines(Path.Combine(outDir, "cfg-shaderid-per-file.tsv"), perFile, new UTF8Encoding(false));
        using (var histogram = new StreamWriter(Path.Combine(outDir, "cfg-shaderid-histogram.tsv"), false, new UTF8Encoding(false)))
        {
            histogram.WriteLine("shader_id\toccurrences\tfiles");
            foreach (var kv in occurrences)
            {
                histogram.WriteLine(kv.Key + "\t" + kv.Value + "\t" + (filesPerId.TryGetValue(kv.Key, out int f) ? f : 0));
            }
        }

        Console.WriteLine($"cfg files read      : {files}");
        Console.WriteLine($"files with ShaderID : {withId}");
        Console.WriteLine($"files without       : {files - withId}");
        Console.WriteLine($"failures            : {failed}");
        Console.WriteLine($"decoded bytes       : {bytes:N0}");
        Console.WriteLine($"distinct ids        : {occurrences.Count}");
        Console.WriteLine("id  occurrences  files");
        foreach (var kv in occurrences)
        {
            Console.WriteLine($"{kv.Key,3} {kv.Value,12} {filesPerId[kv.Key],6}");
        }

        return failed == 0 ? 0 : 1;
    }
}
