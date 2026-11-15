using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Classifies every reference an island makes: does the target ship <b>with the island</b> (a bundle
/// member or a page under its own <c>_gamedata/&lt;island&gt;/</c> folder), does it live elsewhere in
/// the shared index, or is it missing? The answer decides whether an island can be exported on its
/// own or needs the shared asset set as well.
/// </summary>
public static class LinkageAudit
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
		GameInstall install = GameInstall.Detect(gameFolder);

		List<string> islands = index.Files
			.Select(file => file.Path)
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		Dictionary<string, int> shared = new(StringComparer.Ordinal);
		Dictionary<string, int> missing = new(StringComparer.Ordinal);
		StringBuilder csv = new();
		csv.AppendLine("island,local,shared,missing");
		long localTotal = 0;
		long sharedTotal = 0;
		long missingTotal = 0;
		int decoded = 0;
		int failed = 0;

		foreach (string islandPath in islands)
		{
			IslandScene scene;
			try
			{
				scene = IslandSceneLoader.Load(install, index, reader, islandPath);
			}
			catch
			{
				failed++;
				continue;
			}
			decoded++;

			List<string> references = new();
			foreach (GameIslandPage page in scene.HeightPages.Pages)
			{
				references.Add(page.Path);
			}
			foreach (GameIslandPage page in scene.MeshPages.Pages)
			{
				references.Add(page.Path);
			}
			foreach (IslandTintPage page in scene.TintPages.Pages)
			{
				references.Add(page.Path);
			}
			references.AddRange(scene.PropFiles);
			references.AddRange(scene.PropResources);
			if (scene.MaterialSet.Path != null)
			{
				references.Add(scene.MaterialSet.Path);
			}
			foreach (IslandMaterial material in scene.MaterialSet.Materials)
			{
				if (material.TerrainFile != null)
				{
					references.Add(material.TerrainFile);
				}
				if (material.ObjectFile != null)
				{
					references.Add(material.ObjectFile);
				}
				foreach (IslandTextureMipChain chain in material.Textures)
				{
					references.AddRange(chain.Files);
				}
			}
			if (scene.Ambient.Path != null)
			{
				references.Add(scene.Ambient.Path);
			}
			if (scene.Vegetation.PropSetsFile != null)
			{
				references.Add(scene.Vegetation.PropSetsFile);
			}

			int local = 0;
			int sharedHere = 0;
			int missingHere = 0;
			foreach (string reference in references.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				if (reference.StartsWith(scene.PageFolder, StringComparison.OrdinalIgnoreCase))
				{
					local++;
					continue;
				}
				if (index.TryFind(reference, out _))
				{
					sharedHere++;
					shared[reference] = shared.GetValueOrDefault(reference) + 1;
					continue;
				}
				// authoring .prp resolves to the shipped .brp twin (B11)
				string alternate = reference.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? reference[..^4] + ".brp" : "";
				if (alternate.Length != 0 && index.TryFind(alternate, out _))
				{
					sharedHere++;
					shared[alternate] = shared.GetValueOrDefault(alternate) + 1;
					continue;
				}
				missingHere++;
				missing[reference] = missing.GetValueOrDefault(reference) + 1;
			}
			localTotal += local;
			sharedTotal += sharedHere;
			missingTotal += missingHere;
			csv.AppendLine($"{islandPath},{local},{sharedHere},{missingHere}");
		}

		Console.WriteLine($"islands {islands.Count:N0}  decoded {decoded:N0}  failed {failed:N0}");
		Console.WriteLine($"references: island-local {localTotal:N0}  shared {sharedTotal:N0}  missing {missingTotal:N0}");
		Console.WriteLine($"distinct shared {shared.Count:N0}  distinct missing {missing.Count:N0}");

		if (outPath != null)
		{
			StringBuilder report = new();
			report.AppendLine("# Island linkage");
			report.AppendLine();
			report.AppendLine($"- islands: {islands.Count:N0}");
			report.AppendLine($"- decoded: {decoded:N0}");
			report.AppendLine($"- failed: {failed:N0}");
			report.AppendLine($"- island-local references: {localTotal:N0}");
			report.AppendLine($"- shared references: {sharedTotal:N0} ({shared.Count:N0} distinct)");
			report.AppendLine($"- missing references: {missingTotal:N0} ({missing.Count:N0} distinct)");
			report.AppendLine();
			report.AppendLine("## Shared dependencies");
			report.AppendLine();
			report.AppendLine("These do **not** ship inside the island bundle; they are global game data.");
			report.AppendLine();
			report.AppendLine("| path | islands |");
			report.AppendLine("|---|---:|");
			foreach ((string path, int count) in shared.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(200))
			{
				report.AppendLine($"| `{path}` | {count:N0} |");
			}
			if (missing.Count > 0)
			{
				report.AppendLine();
				report.AppendLine("## Missing");
				report.AppendLine();
				report.AppendLine("| path | islands |");
				report.AppendLine("|---|---:|");
				foreach ((string path, int count) in missing.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
				{
					report.AppendLine($"| `{path}` | {count:N0} |");
				}
			}
			File.WriteAllText(outPath, report.ToString());
			File.WriteAllText(Path.ChangeExtension(outPath, ".csv"), csv.ToString());
			Console.WriteLine($"report -> {outPath}");
		}
		return missingTotal == 0 && failed == 0 ? 0 : 1;
	}
}
