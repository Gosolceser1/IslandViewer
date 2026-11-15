using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Decodes every island in one pass through the index and reports what the corpus actually contains:
/// the distinct ambients, material sets, vegetation sets and gamedata managers, the page counts, and
/// the prop totals. One process, no per-island launch, so the whole game is covered at once.
/// </summary>
public static class IslandCorpus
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

		Dictionary<string, int> ambients = new(StringComparer.Ordinal);
		Dictionary<string, int> materialSets = new(StringComparer.Ordinal);
		Dictionary<string, int> vegetationSets = new(StringComparer.Ordinal);
		Dictionary<string, int> sections = new(StringComparer.Ordinal);
		Dictionary<string, int> propFiles = new(StringComparer.Ordinal);
		// prop_sets.xml, read through the engine's own element order (PropSetDocument): what each
		// selected set would scatter, and whether the island's material set has a surface (a
		// <Material><GroundType>) for every ground type the set names.
		Dictionary<string, PropSetDocument> vegetationContent = new(StringComparer.Ordinal);
		Dictionary<string, int> groundTypeProps = new(StringComparer.Ordinal);
		Dictionary<string, int> groundTypeMaterialIslands = new(StringComparer.Ordinal);
		List<string> groundTypeWithoutMaterial = new();
		int vegetationSectionTotal = 0;
		int vegetationPropsWithoutGroundType = 0;
		Dictionary<int, int> gridSizes = new();
		StringBuilder csv = new();
		csv.AppendLine("island,region,grid,unitScale,materialSet,materialSource,ambient,vegetation,heightDeclared,heightPages,meshDeclared,meshPages,tintDeclared,tintPages,propFiles,propInstances,gamedataSections,vegetationSections,vegetationProps,vegetationGroundTypes,vegetationGroundTypesWithoutMaterial");
		int decoded = 0;
		int failed = 0;
		int missingGrid = 0;
		int missingUnitScale = 0;
		long heightDeclared = 0, heightPages = 0, meshDeclared = 0, meshPages = 0, tintDeclared = 0, tintPages = 0;
		long propInstances = 0;
		long propAdapted = 0;
		List<string> failures = new();

		foreach (string islandPath in islands)
		{
			IslandScene scene;
			try
			{
				scene = IslandSceneLoader.Load(install, index, reader, islandPath);
			}
			catch (Exception ex)
			{
				failed++;
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
				continue;
			}
			decoded++;

			string region = Region(islandPath);
			int grid = scene.Header.GridWidth ?? 0;
			if (scene.Header.GridWidth == null)
			{
				missingGrid++;
			}
			if (scene.Header.UnitScale == null)
			{
				missingUnitScale++;
			}
			gridSizes[grid] = gridSizes.GetValueOrDefault(grid) + 1;
			Count(ambients, scene.Ambient.Name);
			Count(materialSets, scene.MaterialSet.Name);
			Count(vegetationSets, scene.Vegetation.Name);
			foreach (GameDataSection section in scene.GameData.Sections)
			{
				Count(sections, section.Name);
			}
			foreach (string prop in scene.PropFiles)
			{
				Count(propFiles, prop);
			}

			heightDeclared += scene.HeightPages.Declared.Count;
			heightPages += scene.HeightPages.Pages.Count;
			meshDeclared += scene.MeshPages.Declared.Count;
			meshPages += scene.MeshPages.Pages.Count;
			tintDeclared += scene.TintPages.Declared.Count;
			tintPages += scene.TintPages.Pages.Count;
			propInstances += scene.PropInstances.Count;
			// PropGrid/Instances/None/AdaptTerrainHeight (Rd3d.xml:7, Type="Bool"): the shader snaps the
			// prop's base to the sampled terrain height when it is set (fx\prop_simple_pbr.fx:141,148,
			// UnpackAdaptTerrainHeight include\functions_prop.fxh:77-81). Counted, never dropped.
			propAdapted += scene.PropInstances.Count(instance => instance.AdaptTerrainHeight);

			int vegetationSections = 0;
			int vegetationProps = 0;
			int vegetationGroundTypes = 0;
			int vegetationUnmatched = 0;
			if (scene.Vegetation.Set is { } propSet)
			{
				vegetationContent[propSet.Name] = propSet;
				vegetationSections = propSet.Sections.Count;
				vegetationSectionTotal += vegetationSections;
				vegetationProps = propSet.PropCount;
				HashSet<string> used = propSet.Sections
					.SelectMany(section => section.Props)
					.Select(prop => prop.GroundType)
					.Where(type => !string.IsNullOrEmpty(type))
					.Select(type => type!)
					.ToHashSet(StringComparer.Ordinal);
				vegetationGroundTypes = used.Count;
				vegetationPropsWithoutGroundType += propSet.Sections
					.SelectMany(section => section.Props)
					.Count(prop => string.IsNullOrEmpty(prop.GroundType));
				foreach (string groundType in used)
				{
					bool matched = scene.MaterialSet.Materials.Any(material => string.Equals(material.GroundType, groundType, StringComparison.Ordinal));
					if (matched)
					{
						groundTypeMaterialIslands[groundType] = groundTypeMaterialIslands.GetValueOrDefault(groundType) + 1;
					}
					else
					{
						vegetationUnmatched++;
						groundTypeWithoutMaterial.Add($"{islandPath}\t{propSet.Name}\t{groundType}\tmaterial set {scene.MaterialSet.Name ?? "(none)"}");
					}
				}
				foreach (IGrouping<string?, PropSetProp> group in propSet.Sections
					.SelectMany(section => section.Props)
					.GroupBy(prop => prop.GroundType, StringComparer.Ordinal))
				{
					if (!string.IsNullOrEmpty(group.Key))
					{
						groundTypeProps[group.Key!] = groundTypeProps.GetValueOrDefault(group.Key!) + group.Count();
					}
				}
			}

			csv.AppendLine(string.Join(",",
				Quote(islandPath),
				Quote(region),
				// A field the document does not carry is written as NOT FOUND, not as a neutral 0
				// that would read as a real island size.
				scene.Header.GridWidth?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND",
				scene.Header.UnitScale?.ToString("0.#####", CultureInfo.InvariantCulture) ?? "NOT FOUND",
				Quote(scene.MaterialSet.Name ?? ""),
				Quote(scene.MaterialSet.Source),
				Quote(scene.Ambient.Name ?? ""),
				Quote(scene.Vegetation.Name ?? ""),
				scene.HeightPages.Declared.Count.ToString(CultureInfo.InvariantCulture),
				scene.HeightPages.Pages.Count.ToString(CultureInfo.InvariantCulture),
				scene.MeshPages.Declared.Count.ToString(CultureInfo.InvariantCulture),
				scene.MeshPages.Pages.Count.ToString(CultureInfo.InvariantCulture),
				scene.TintPages.Declared.Count.ToString(CultureInfo.InvariantCulture),
				scene.TintPages.Pages.Count.ToString(CultureInfo.InvariantCulture),
				scene.PropFiles.Count.ToString(CultureInfo.InvariantCulture),
				scene.PropInstances.Count.ToString(CultureInfo.InvariantCulture),
				scene.GameData.Sections.Count.ToString(CultureInfo.InvariantCulture),
				vegetationSections.ToString(CultureInfo.InvariantCulture),
				vegetationProps.ToString(CultureInfo.InvariantCulture),
				vegetationGroundTypes.ToString(CultureInfo.InvariantCulture),
				vegetationUnmatched.ToString(CultureInfo.InvariantCulture)));
		}

		Console.WriteLine($"islands {islands.Count:N0}  decoded {decoded:N0}  failed {failed:N0}");
		if (missingGrid > 0 || missingUnitScale > 0)
		{
			Console.WriteLine($"NOT FOUND  rd3d header: GridWidth absent on {missingGrid:N0} island(s), UnitScale absent on {missingUnitScale:N0} island(s); their CSV cells say NOT FOUND");
		}
		Console.WriteLine($"height pages {heightPages:N0}/{heightDeclared:N0}  mesh {meshPages:N0}/{meshDeclared:N0}  tint {tintPages:N0}/{tintDeclared:N0}");
		Console.WriteLine($"ambients {ambients.Count}  material sets {materialSets.Count}  vegetation sets {vegetationSets.Count}  gamedata managers {sections.Count}  distinct props {propFiles.Count:N0}  instances {propInstances:N0} ({propAdapted:N0} AdaptTerrainHeight)");
		Console.WriteLine(
			$"vegetation sets parsed: {vegetationContent.Count}/{vegetationSets.Count} distinct set(s), {vegetationSectionTotal:N0} section row(s), "
			+ $"{vegetationPropsWithoutGroundType:N0} prop(s) without <GroundType>, {groundTypeWithoutMaterial.Count:N0} ground type(s) with no material <GroundType> in the island's material set");

		if (outPath != null)
		{
			File.WriteAllText(outPath, Report(islands.Count, decoded, failed, heightDeclared, heightPages, meshDeclared, meshPages, tintDeclared, tintPages, propInstances, propAdapted, ambients, materialSets, vegetationSets, sections, propFiles, gridSizes, failures, vegetationContent, groundTypeProps, groundTypeMaterialIslands, groundTypeWithoutMaterial));
			File.WriteAllText(Path.ChangeExtension(outPath, ".csv"), csv.ToString());
			Console.WriteLine($"report -> {outPath}");
		}
		return failed == 0 ? 0 : 1;
	}

	private static string Region(string path)
	{
		string[] parts = path.Split('/');
		for (int i = 0; i < parts.Length - 1; i++)
		{
			if (parts[i].Equals("sessions", StringComparison.OrdinalIgnoreCase))
			{
				return i > 0 ? parts[i - 1] : "sessions";
			}
		}
		return "other";
	}

	private static void Count(Dictionary<string, int> counts, string? key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return;
		}
		counts[key] = counts.GetValueOrDefault(key) + 1;
	}

	private static string Quote(string value)
	{
		return value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
	}

	private static string Report(
		int total,
		int decoded,
		int failed,
		long heightDeclared,
		long heightPages,
		long meshDeclared,
		long meshPages,
		long tintDeclared,
		long tintPages,
		long propInstances,
		long propAdapted,
		Dictionary<string, int> ambients,
		Dictionary<string, int> materialSets,
		Dictionary<string, int> vegetationSets,
		Dictionary<string, int> sections,
		Dictionary<string, int> propFiles,
		Dictionary<int, int> gridSizes,
		List<string> failures,
		Dictionary<string, PropSetDocument> vegetationContent,
		Dictionary<string, int> groundTypeProps,
		Dictionary<string, int> groundTypeMaterialIslands,
		List<string> groundTypeWithoutMaterial)
	{
		StringBuilder report = new();
		report.AppendLine("# Island corpus");
		report.AppendLine();
		report.AppendLine($"- islands: {total:N0}");
		report.AppendLine($"- decoded: {decoded:N0}");
		report.AppendLine($"- failed: {failed:N0}");
		report.AppendLine();
		report.AppendLine("## Pages");
		report.AppendLine();
		report.AppendLine("| set | declared | in index |");
		report.AppendLine("|---|---:|---:|");
		report.AppendLine($"| height | {heightDeclared:N0} | {heightPages:N0} |");
		report.AppendLine($"| mesh | {meshDeclared:N0} | {meshPages:N0} |");
		report.AppendLine($"| tint | {tintDeclared:N0} | {tintPages:N0} |");
		report.AppendLine();
		report.AppendLine($"Props: {propFiles.Count:N0} distinct, {propInstances:N0} instances, {propAdapted:N0} with `AdaptTerrainHeight` set.");
		report.AppendLine();
		report.AppendLine("`AdaptTerrainHeight` is read from `PropGrid/Instances/None/AdaptTerrainHeight` (Rd3d.xml:7, `Bool`) and carried on `IslandPropInstance`. The engine snaps such a prop's base to the sampled terrain height (`fx\\prop_simple_pbr.fx:141,148`, `include\\functions_prop.fxh:77-81`); the viewer does not apply the snap and prints a `RenderOmission` for these instances instead.");
		report.AppendLine();
		report.AppendLine("## Grid sizes");
		report.AppendLine();
		report.AppendLine("| grid | islands |");
		report.AppendLine("|---|---:|");
		foreach ((int grid, int count) in gridSizes.OrderBy(pair => pair.Key))
		{
			report.AppendLine($"| {grid} | {count:N0} |");
		}
		Table(report, "Ambients", ambients);
		Table(report, "Material sets", materialSets);
		Table(report, "Vegetation sets", vegetationSets);
		VegetationScatter(report, vegetationContent, groundTypeProps, groundTypeMaterialIslands, groundTypeWithoutMaterial);
		Table(report, "Gamedata managers", sections);
		report.AppendLine("## Prop files");
		report.AppendLine();
		report.AppendLine("| prop | islands |");
		report.AppendLine("|---|---:|");
		foreach ((string prop, int count) in propFiles.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(100))
		{
			report.AppendLine($"| `{prop}` | {count:N0} |");
		}
		if (failures.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Failures");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string failure in failures)
			{
				report.AppendLine(failure);
			}
			report.AppendLine("```");
		}
		return report.ToString();
	}

	private static void Table(StringBuilder report, string title, Dictionary<string, int> values)
	{
		report.AppendLine();
		report.AppendLine($"## {title} ({values.Count:N0})");
		report.AppendLine();
		report.AppendLine("| name | islands |");
		report.AppendLine("|---|---:|");
		foreach ((string name, int count) in values.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{name}` | {count:N0} |");
		}
	}

	/// <summary>
	/// The vegetation sets as the engine's reader sees them (<see cref="PropSetDocument"/>:
	/// <c>CPropSet::Load</c> 0x141e03c50, section reader 0x141e03a00, prop reader 0x141e03950), and
	/// the ground-type link the scatter depends on: a <c>&lt;Prop&gt;</c> is selected by the dominating
	/// terrain material's own <c>&lt;GroundType&gt;</c> (<c>0x141eff7d0</c> maps every material to an
	/// index in the document's <c>&lt;GroundTypes&gt;</c> vector), so a ground type no material of the
	/// island's material set declares has no surface to be scattered on.
	/// </summary>
	private static void VegetationScatter(
		StringBuilder report,
		Dictionary<string, PropSetDocument> content,
		Dictionary<string, int> groundTypeProps,
		Dictionary<string, int> groundTypeMaterialIslands,
		List<string> groundTypeWithoutMaterial)
	{
		report.AppendLine();
		report.AppendLine($"## Vegetation scatter inputs ({content.Count:N0} distinct set(s) parsed)");
		report.AppendLine();
		if (content.Count == 0)
		{
			report.AppendLine("No island selected a `<PropSet>` this reader could resolve.");
			return;
		}
		report.AppendLine("| set | sections | props | ground types | sections (Radius, Threshold, VegetateThreshold, props) |");
		report.AppendLine("|---|---:|---:|---:|---|");
		foreach ((string name, PropSetDocument set) in content.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			string sections = string.Join("; ", set.Sections.Select(section => string.Format(
				CultureInfo.InvariantCulture,
				"{0} ({1}, [{2}, {3}], [{4}, {5}], {6})",
				section.Name,
				Number(section.Radius),
				Number(section.ThresholdMin),
				Number(section.ThresholdMax),
				Number(section.VegetateThresholdMin),
				Number(section.VegetateThresholdMax),
				section.Props.Count)));
			int groundTypes = set.Sections
				.SelectMany(section => section.Props)
				.Select(prop => prop.GroundType)
				.Where(type => !string.IsNullOrEmpty(type))
				.Distinct(StringComparer.Ordinal)
				.Count();
			report.AppendLine($"| `{name}` | {set.Sections.Count} | {set.PropCount} | {groundTypes} | {sections} |");
		}
		report.AppendLine();
		report.AppendLine("| ground type | props (all islands) | islands whose material set declares it |");
		report.AppendLine("|---|---:|---:|");
		foreach ((string groundType, int props) in groundTypeProps.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{groundType}` | {props:N0} | {groundTypeMaterialIslands.GetValueOrDefault(groundType):N0} |");
		}
		if (groundTypeWithoutMaterial.Count > 0)
		{
			report.AppendLine();
			report.AppendLine($"`{groundTypeWithoutMaterial.Count:N0}` island/ground-type pair(s) have no material `<GroundType>` and cannot be scattered on; the first rows:");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string line in groundTypeWithoutMaterial.Take(40))
			{
				report.AppendLine(line);
			}
			report.AppendLine("```");
		}
	}

	private static string Number(float? value) =>
		value is { } number ? number.ToString("0.###", CultureInfo.InvariantCulture) : "absent";
}
