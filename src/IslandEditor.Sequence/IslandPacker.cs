using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Packs one island as a self-contained data tree: the bundle, its <c>_gamedata</c> pages, and every
/// shared file the island references (material set, material documents, texture mips, props, ambient,
/// prop_sets). The package mirrors the game's virtual paths under one folder, so a loader can treat
/// the folder exactly like the game's data root and the island no longer needs the install.
/// </summary>
public static class IslandPacker
{
	public static int Run(string gameFolder, string islandFilter, string outDir)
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

		string? islandPath = IslandSelection.Resolve(index.Files.Select(file => file.Path), islandFilter, out string? selectionProblem);
		if (islandPath == null)
		{
			Console.WriteLine(selectionProblem);
			return 1;
		}

		IslandScene scene = IslandSceneLoader.Load(install, index, reader, islandPath);
		// A previous package is replaced as a whole; a non-package folder is never deleted.
		string manifestPath = Path.Combine(outDir, "package.xml");
		if (Directory.Exists(outDir))
		{
			if (File.Exists(manifestPath))
			{
				string dataFolder = Path.Combine(outDir, "data");
				if (Directory.Exists(dataFolder))
				{
					Directory.Delete(dataFolder, recursive: true);
				}
				File.Delete(manifestPath);
				string reportPath = Path.Combine(outDir, "PACKAGE.md");
				if (File.Exists(reportPath))
				{
					File.Delete(reportPath);
				}
			}
			else if (Directory.EnumerateFileSystemEntries(outDir).Any())
			{
				Console.WriteLine($"refusing to overwrite {outDir}: it is not a package (no package.xml)");
				return 1;
			}
		}
		Directory.CreateDirectory(outDir);
		List<XElement> files = new();
		HashSet<string> written = new(StringComparer.OrdinalIgnoreCase);
		long totalBytes = 0;
		int missing = 0;
		List<string> missingPaths = new();

		void Copy(string sourcePath, string kind)
		{
			if (string.IsNullOrWhiteSpace(sourcePath) || !written.Add(sourcePath))
			{
				return;
			}
			if (!index.TryFind(sourcePath, out RdaFileSystemEntry entry))
			{
				missing++;
				if (missingPaths.Count < 50)
				{
					missingPaths.Add(sourcePath);
				}
				return;
			}
			byte[] bytes = reader.Read(entry);
			string target = Path.Combine(outDir, sourcePath.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			File.WriteAllBytes(target, bytes);
			totalBytes += bytes.Length;
			files.Add(new XElement("File",
				new XAttribute("path", sourcePath),
				new XAttribute("bytes", bytes.Length),
				new XAttribute("sha256", Convert.ToHexStringLower(SHA256.HashData(bytes))),
				new XAttribute("kind", kind)));
		}

		Copy(islandPath, "bundle");
		foreach (GameIslandPage page in scene.HeightPages.Pages)
		{
			Copy(page.Path, "page");
		}
		foreach (GameIslandPage page in scene.MeshPages.Pages)
		{
			Copy(page.Path, "page");
		}
		foreach (IslandTintPage page in scene.TintPages.Pages)
		{
			Copy(page.Path, "page");
		}
		foreach (string prop in scene.PropFiles)
		{
			if (!index.TryFind(prop, out _) && prop.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
			{
				Copy(prop[..^4] + ".brp", "prop");
			}
			else
			{
				Copy(prop, "prop");
			}
		}
		foreach (string texture in scene.PropResources)
		{
			Copy(texture, texture.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? "prop-descriptor" : "prop-texture");
		}
		if (scene.MaterialSet.Path != null)
		{
			Copy(scene.MaterialSet.Path, "material-set");
		}
		foreach (IslandMaterial material in scene.MaterialSet.Materials)
		{
			if (material.TerrainFile != null)
			{
				Copy(material.TerrainFile, "material");
			}
			if (material.ObjectFile != null)
			{
				Copy(material.ObjectFile, "material");
			}
			foreach (IslandTextureMipChain chain in material.Textures)
			{
				foreach (string file in chain.Files)
				{
					Copy(file, "texture");
				}
			}
		}
		if (scene.Ambient.Path != null)
		{
			Copy(scene.Ambient.Path, "ambient");
		}
		foreach (IslandRenderDependency dependency in IslandRenderDependencies.Resolve(
			scene,
			install.Profile,
			path => index.TryFind(path, out RdaFileSystemEntry entry) ? reader.Read(entry) : null))
		{
			Copy(dependency.Path, dependency.Kind);
		}
		if (scene.Vegetation.PropSetsFile != null)
		{
			Copy(scene.Vegetation.PropSetsFile, "prop-sets");
		}
		(List<string> placementFiles, List<string> placementNotDrawable, List<string> placementMissing, List<string> placementUnresolved) = IslandPlacementAssets.Resolve(
			scene,
			install.Profile,
			new ArchiveGameDataSource(index, reader));
		foreach (string document in index.Files
			.Select(file => file.Path)
			.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			Copy(document, "asset-index");
		}
		foreach (string placementFile in placementFiles)
		{
			Copy(placementFile, placementFile.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase) ? "placement-mesh" : "placement-config");
		}

		XElement package = new("IslandPackage",
			new XAttribute("game", install.Profile.Id.ToString()),
			new XAttribute("name", scene.Name),
			new XAttribute("source", islandPath),
			new XAttribute("files", files.Count),
			new XAttribute("bytes", totalBytes),
			new XAttribute("missing", missing));
		package.Add(files);
		new XDocument(new XDeclaration("1.0", "utf-8", null), package).Save(Path.Combine(outDir, "package.xml"));

		StringBuilder report = new();
		report.AppendLine($"# Island package - {scene.Name}");
		report.AppendLine();
		report.AppendLine($"- source: `{islandPath}`");
		report.AppendLine($"- files: {files.Count:N0}");
		report.AppendLine($"- bytes: {totalBytes:N0}");
		report.AppendLine($"- missing: {missing:N0}");
		report.AppendLine();
		report.AppendLine("## By kind");
		report.AppendLine();
		report.AppendLine("| kind | files | bytes |");
		report.AppendLine("|---|---:|---:|");
		foreach (IGrouping<string, XElement> group in files.GroupBy(file => (string)file.Attribute("kind")!))
		{
			report.AppendLine($"| `{group.Key}` | {group.Count():N0} | {group.Sum(file => (long)file.Attribute("bytes")!):N0} |");
		}
		if (missingPaths.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Missing");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string path in missingPaths)
			{
				report.AppendLine(path);
			}
			report.AppendLine("```");
		}
		if (scene.PropUnresolved.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Authoring-only references");
			report.AppendLine();
			report.AppendLine("These are named by a prop document but have no shipped file in this install; they are not package misses.");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string path in scene.PropUnresolved)
			{
				report.AppendLine(path);
			}
			report.AppendLine("```");
		}
		if (placementNotDrawable.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Placements that declare no drawable mesh");
			report.AppendLine();
			report.AppendLine("The shipped asset or config for these names no mesh at all (audio spots, light-only and particle-only configs). They are not drawn and no substitute asset is used.");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string reason in placementNotDrawable.Distinct(StringComparer.Ordinal).Take(200))
			{
				report.AppendLine(reason);
			}
			report.AppendLine("```");
		}
		if (placementUnresolved.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Placements that did not resolve");
			report.AppendLine();
			report.AppendLine("A static placement whose GUID/variation does not reach a shipped config or mesh. These are recorded, never replaced by a guessed asset.");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string reason in placementUnresolved.Distinct(StringComparer.Ordinal).Take(200))
			{
				report.AppendLine(reason);
			}
			report.AppendLine("```");
		}
		File.WriteAllText(Path.Combine(outDir, "PACKAGE.md"), report.ToString());

		Console.WriteLine($"{scene.Name}: {files.Count:N0} file(s), {totalBytes:N0} B, {missing:N0} missing -> {outDir}");
		Console.WriteLine($"  placements: {placementFiles.Count:N0} config/mesh file(s) resolved, {placementNotDrawable.Distinct(StringComparer.Ordinal).Count():N0} declaring no mesh, {placementUnresolved.Distinct(StringComparer.Ordinal).Count():N0} unresolved reference(s)");
		if (scene.PropUnresolved.Count > 0)
		{
			Console.WriteLine($"  authoring-only references (not shipped by the game): {scene.PropUnresolved.Count:N0}");
		}
		return missing == 0 ? 0 : 1;
	}
}
