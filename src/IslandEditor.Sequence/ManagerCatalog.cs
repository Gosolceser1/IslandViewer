using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Walks every island's <c>gamedata.data</c> and records, for each manager, how many islands carry
/// it, how many of those give it children, and which child tags it uses. This is the "what does an
/// island hold" census: it names every manager and every direct child the shipped islands use, so a
/// manager that is empty on one island but populated on another cannot hide.
/// </summary>
public static class ManagerCatalog
{
	private sealed class Stat
	{
		public int Islands;
		public int WithChildren;
		public int MaxNodes;
		public long TotalNodes;
		public readonly Dictionary<string, int> Children = new(StringComparer.Ordinal);
	}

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
		GameInstall install = GameInstall.Detect(gameFolder);

		List<string> islands = index.Files
			.Select(file => file.Path)
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		Dictionary<string, Stat> stats = new(StringComparer.Ordinal);
		StringBuilder csv = new();
		csv.AppendLine("island,manager,children,nodes");
		int decoded = 0;
		int failed = 0;
		foreach (string islandPath in islands)
		{
			if (!index.TryFind(islandPath + "|gamedata.data", out RdaFileSystemEntry entry))
			{
				failed++;
				continue;
			}
			FileDbDocument document;
			try
			{
				document = FileDbDocument.Read(reader.Read(entry), install.Profile.FileDb, islandPath + "|gamedata.data");
			}
			catch
			{
				failed++;
				continue;
			}
			decoded++;
			List<FileDbNode> nodes = document.Nodes().ToList();
			const string root = "GameSessionManager/";
			foreach (FileDbNode node in nodes)
			{
				if (!node.Path.StartsWith(root, StringComparison.Ordinal))
				{
					continue;
				}
				string rest = node.Path[root.Length..];
				if (rest.Length == 0 || rest.Contains('/'))
				{
					continue;
				}
				string name = rest;
				if (!stats.TryGetValue(name, out Stat? stat))
				{
					stat = new Stat();
					stats[name] = stat;
				}
				stat.Islands++;
				int nodesHere = nodes.Count(candidate => candidate.Path.Equals(node.Path, StringComparison.Ordinal) || candidate.Path.StartsWith(node.Path + "/", StringComparison.Ordinal));
				stat.TotalNodes += nodesHere;
				if (nodesHere > stat.MaxNodes)
				{
					stat.MaxNodes = nodesHere;
				}
				List<string> children = nodes
					.Where(candidate => candidate.Path.StartsWith(node.Path + "/", StringComparison.Ordinal))
					.Select(candidate => candidate.Path[(node.Path.Length + 1)..])
					.Where(relative => !relative.Contains('/'))
					.ToList();
				if (children.Count > 0)
				{
					stat.WithChildren++;
				}
				foreach (string child in children)
				{
					stat.Children[child] = stat.Children.GetValueOrDefault(child) + 1;
				}
				csv.AppendLine($"{islandPath},{name},{children.Count},{nodesHere}");
			}
		}

		Console.WriteLine($"islands {islands.Count:N0}  decoded {decoded:N0}  failed {failed:N0}  managers {stats.Count:N0}");
		foreach ((string name, Stat stat) in stats.OrderByDescending(pair => pair.Value.MaxNodes).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(15))
		{
			Console.WriteLine($"  {name,-36} islands {stat.Islands,4:N0}  with children {stat.WithChildren,4:N0}  max nodes {stat.MaxNodes,6:N0}");
		}

		if (outPath != null)
		{
			StringBuilder report = new();
			report.AppendLine("# Manager census");
			report.AppendLine();
			report.AppendLine($"- islands: {islands.Count:N0}");
			report.AppendLine($"- decoded: {decoded:N0}");
			report.AppendLine($"- failed: {failed:N0}");
			report.AppendLine($"- managers: {stats.Count:N0}");
			report.AppendLine();
			report.AppendLine("## Managers");
			report.AppendLine();
			report.AppendLine("| manager | islands | with children | max nodes | total nodes | child tags |");
			report.AppendLine("|---|---:|---:|---:|---:|---|");
			foreach ((string name, Stat stat) in stats.OrderByDescending(pair => pair.Value.MaxNodes).ThenBy(pair => pair.Key, StringComparer.Ordinal))
			{
				string children = string.Join(", ", stat.Children.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"`{pair.Key}`({pair.Value})"));
				report.AppendLine($"| `{name}` | {stat.Islands:N0} | {stat.WithChildren:N0} | {stat.MaxNodes:N0} | {stat.TotalNodes:N0} | {children} |");
			}
			File.WriteAllText(outPath, report.ToString());
			File.WriteAllText(Path.ChangeExtension(outPath, ".csv"), csv.ToString());
			Console.WriteLine($"report -> {outPath}");
		}
		return failed == 0 ? 0 : 1;
	}
}
