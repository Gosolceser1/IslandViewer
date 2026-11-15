using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Reads every live entry the index names, one at a time, and reports what failed. This is the
/// "nothing left behind" pass: it does not interpret the bytes, it proves that every path in
/// <c>file.db</c> resolves to an archive offset whose stored block decompresses to the declared
/// size.
/// </summary>
public static class IndexAudit
{
	public static int Run(string gameFolder, string? outPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		long bytes = 0;
		int ok = 0;
		int failed = 0;
		Dictionary<string, (int Count, long Bytes)> byExtension = new(StringComparer.OrdinalIgnoreCase);
		List<string> failures = new();
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			try
			{
				byte[] data = reader.Read(entry);
				ok++;
				bytes += data.Length;
				string extension = Path.GetExtension(entry.Path);
				if (extension.Length == 0)
				{
					extension = "(none)";
				}
				(int count, long sum) = byExtension.GetValueOrDefault(extension);
				byExtension[extension] = (count + 1, sum + data.Length);
			}
			catch (Exception ex)
			{
				failed++;
				if (failures.Count < 500)
				{
					failures.Add($"{entry.Path}\t{ex.GetType().Name}\t{ex.Message}");
				}
			}
			int done = ok + failed;
			if (done % 25000 == 0)
			{
				Console.WriteLine($"  {done:N0}/{index.Files.Count:N0}  {ok:N0} ok  {failed:N0} failed  {bytes:N0} B");
			}
		}

		Console.WriteLine();
		Console.WriteLine($"files {index.Files.Count:N0}  ok {ok:N0}  failed {failed:N0}  bytes {bytes:N0}");
		if (outPath != null)
		{
			StringBuilder report = new();
			report.AppendLine("# Index audit");
			report.AppendLine();
			report.AppendLine($"- files: {index.Files.Count:N0}");
			report.AppendLine($"- readable: {ok:N0}");
			report.AppendLine($"- failed: {failed:N0}");
			report.AppendLine($"- bytes: {bytes:N0}");
			report.AppendLine();
			report.AppendLine("## By extension");
			report.AppendLine();
			report.AppendLine("| extension | files | bytes |");
			report.AppendLine("|---|---:|---:|");
			foreach (KeyValuePair<string, (int Count, long Bytes)> pair in byExtension.OrderByDescending(pair => pair.Value.Bytes))
			{
				report.AppendLine($"| `{pair.Key}` | {pair.Value.Count:N0} | {pair.Value.Bytes:N0} |");
			}
			report.AppendLine();
			report.AppendLine("## Failures");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string failure in failures)
			{
				report.AppendLine(failure);
			}
			report.AppendLine("```");
			File.WriteAllText(outPath, report.ToString());
			Console.WriteLine($"report -> {outPath}");
		}
		return failed == 0 ? 0 : 1;
	}
}
