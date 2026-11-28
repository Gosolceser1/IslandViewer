using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace BundleCensus;

/// <summary>
/// Every member name of every island bundle, with its size: proves the bundle's member set instead of
/// assuming the two names the reader takes.
/// </summary>
internal static class MemberCensus
{
	public static int Run(string gameFolder, string outDir, string? filter)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		Directory.CreateDirectory(outDir);
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		_ = install;

		StringBuilder rows = new();
		rows.AppendLine("island,members,names,bytes");
		Dictionary<string, int> nameCounts = new(StringComparer.Ordinal);
		Dictionary<string, int> bundleShapes = new(StringComparer.Ordinal);
		int failed = 0;
		int bundles = 0;
		foreach (RdaFileSystemEntry entry in index.Files
			.Where(file => file.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(file => filter == null || file.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase))
		{
			string island = Path.GetFileNameWithoutExtension(entry.Path);
			try
			{
				byte[] bytes = reader.Read(entry);
				using RdaArchive archive = RdaArchive.FromBytes(entry.Path, bytes);
				List<string> names = new();
				long total = 0;
				foreach (RdaEntry member in archive.Files)
				{
					string name = member.Path;
					names.Add(name + ":" + member.Size.ToString(CultureInfo.InvariantCulture));
					total += member.Size;
					nameCounts.TryGetValue(name, out int count);
					nameCounts[name] = count + 1;
				}
				string shape = string.Join(" + ", archive.Files.Select(member => Path.GetFileName(member.Path)).OrderBy(n => n, StringComparer.Ordinal));
				bundleShapes.TryGetValue(shape, out int shapeCount);
				bundleShapes[shape] = shapeCount + 1;
				rows.Append(island).Append(',').Append(archive.Files.Count).Append(',')
					.Append(string.Join(" | ", names)).Append(',').AppendLine(total.ToString(CultureInfo.InvariantCulture));
				bundles++;
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL {entry.Path}: {ex.GetType().Name}: {ex.Message}");
			}
		}
		File.WriteAllText(Path.Combine(outDir, "bundle-members.csv"), rows.ToString(), new UTF8Encoding(false));
		foreach ((string name, int count) in nameCounts.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"member {name}: {count}");
		}
		foreach ((string shape, int count) in bundleShapes.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"shape  {shape}: {count}");
		}
		Console.WriteLine($"{bundles} bundle(s), {failed} failed");
		return failed == 0 ? 0 : 1;
	}
}
