using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>One rule's outcome: PASS, FAIL or NOT CHECKED, with the field and the reader that owns it.</summary>
public sealed record PortRule(int Number, string Name, string Status, string Field, string Detail)
{
	public bool Failed => Status == "FAIL";
}

/// <summary>
/// Validator for one island copied out of a game: reads the island from a folder, everything it
/// refers to from the 1800 install, and reports every rule the shipped engine relies on
/// (<c>docs/anno1800/engine/ANNO1800-PORT-VALIDATOR-DESIGN.md</c>). It never feeds the renderer.
/// </summary>
public static class IslandPortValidator
{
	private const float Tolerance = 0.01f;

	public static int Run(string gameFolder, string islandFolder, string? reportPath)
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
		ArchiveGameDataSource archive = new(index, reader);
		FolderIslandSource source = new(islandFolder, archive);

		string? container = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.OrderBy(path => path.Length)
			.FirstOrDefault();
		if (container == null)
		{
			Console.WriteLine($"FAIL  no .a7m in {islandFolder}");
			return 2;
		}

		IslandScene scene = IslandSceneLoader.Load(install.Profile, source, container);
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(container + "|rd3d.data"), install.Profile.FileDb, container + "|rd3d.data");
		string infoPath = container[..^4] + ".a7minfo";
		FileDbDocument? info = source.TryFind(infoPath, out _)
			? FileDbDocument.Read(source.Read(infoPath), install.Profile.FileDb, infoPath)
			: null;
		IslandGeometryAudit.IslandAuditRow row = IslandGeometryAudit.AuditFor(install.Profile, source, container, scene);

		List<PortRule> rules = new()
		{
			Rule0(rd3d),
			Rule1(row),
			Rule2(row, info),
			Rule3(row),
			Rule4(row),
			Rule5(row),
			Rule6(row),
			Rule7a(row, rd3d),
			Rule7(scene, row, rd3d),
			Rule8(scene),
			Rule9(scene, install.Profile, source),
			Rule10(rd3d, scene, row),
			Rule11(),
			Rule12(source, install.Profile, container),
		};

		string report = BuildReport(islandFolder, container, rules);
		Console.Write(report);
		if (reportPath != null)
		{
			File.WriteAllText(reportPath, report);
			Console.WriteLine($"report -> {reportPath}");
		}
		return rules.Any(rule => rule.Failed) ? 1 : 0;
	}

	private static PortRule Rule0(FileDbDocument rd3d)
	{
		int? version = IntOrNull(rd3d, "Terrain/Version");
		if (version == null)
		{
			// 0x141dd6b68 XOR R13D,R13D; the Version lookup's failure arms (0x141dd6ecb/ee3/ef0)
			// write R14D=R13D=0, so an absent Version reaches 0x141dd6f79 CMP R14D,0x2 and aborts.
			return new(0, "Terrain/Version", "FAIL", "Terrain/Version", "field absent; the read path writes 0 and 0x141dd6f79 CMP R14D,0x2 aborts (0x141dd7c2b XOR AL,AL)");
		}
		return version == 2
			? new(0, "Terrain/Version", "PASS", "Terrain/Version", "2 (the value 0x141dd6f79 accepts)")
			: new(0, "Terrain/Version", "FAIL", "Terrain/Version", $"{version}; 0x141dd6f79 CMP R14D,0x2 / JNZ refuses any other value");
	}

	private static PortRule Rule1(IslandGeometryAudit.IslandAuditRow row)
	{
		// MaterialSetFileName is queried but optional: the loader falls back to the profile's
		// default set and says so ("profile default"). Rule 7 judges the set that was resolved.
		List<string> missing = row.MissingFields
			.Where(field => field != "Terrain/MaterialSetFileName")
			.ToList();
		return missing.Count == 0
			? new(1, "header fields present", "PASS", "rd3d.data header", "every required field the readers query is present")
			: new(1, "header fields present", "FAIL", "rd3d.data header", "missing: " + string.Join(", ", missing));
	}

	private static PortRule Rule2(IslandGeometryAudit.IslandAuditRow row, FileDbDocument? info)
	{
		int[]? mapSize = info == null ? null : IntsOrNull(info, "MapSize");
		if (mapSize == null || mapSize.Length < 2 || row.WorldX <= 0f)
		{
			// The engine tolerates a missing .a7minfo but the session then becomes 1024x1024
			// (0x1407328d7/0x1407328df MOV dword [rsp+0x50/0x54],0x400), which is not the island's
			// extent. For a port that is a defect, not a pass.
			string missing = mapSize == null
				? ".a7minfo MapSize absent; the session would use 1024x1024 (0x1407328d7)"
				: mapSize.Length < 2
					? $".a7minfo MapSize has {mapSize.Length} value(s)"
					: "grid extent not derivable";
			return new(2, "extent identity", "FAIL", "GridWidth·UnitScale / .a7minfo MapSize / gamedata WorldSize", $"{missing} (grid {Number(row.WorldX)}x{Number(row.WorldZ)} WS)");
		}
		bool gridMatchesMap = MathF.Abs(row.WorldX - mapSize[0]) <= Tolerance
			&& MathF.Abs(row.WorldZ - mapSize[1]) <= Tolerance
			&& mapSize[0] == mapSize[1];
		// The gamedata leg is optional: GameSessionManager/TerrainManager/WorldSize is absent on
		// some shipped islands (the audit's GameWorldSize returns 0). Absence is not a violation;
		// when it is present it must agree.
		bool gameLeg = row.GameDataWorldSize <= 0 || row.GameDataWorldSize == mapSize[0];
		bool ok = gridMatchesMap && gameLeg;
		string detail = $"grid {Number(row.WorldX)}x{Number(row.WorldZ)} WS, .a7minfo MapSize {mapSize[0]}x{mapSize[1]}, gamedata WorldSize " +
			(row.GameDataWorldSize <= 0 ? "absent" : row.GameDataWorldSize.ToString(CultureInfo.InvariantCulture));
		return ok
			? new(2, "extent identity", "PASS", "GridWidth·UnitScale = MapSize = WorldSize", detail)
			: new(2, "extent identity", "FAIL", "GridWidth·UnitScale = MapSize = WorldSize", detail);
	}

	private static PortRule Rule3(IslandGeometryAudit.IslandAuditRow row)
	{
		string detail = row.LevelGrid + (row.CoarseOvershootLevels > 0
			? $"; {row.CoarseOvershootLevels} coarse LOD(s) cover more than the grid (expected ceil rounding)"
			: "");
		return row.LevelGridOk
			? new(3, "LOD ladder", "PASS", "Terrain/Levels", detail)
			: new(3, "LOD ladder", "FAIL", "Terrain/Levels", detail + "; ceil(GridWorld / NodeSizeWS) is not met");
	}

	private static PortRule Rule4(IslandGeometryAudit.IslandAuditRow row)
	{
		return row.MeshGridOk
			? new(4, "mesh page grid", "PASS", "Terrain/Levels + HasMeshArray + .tmc pages", $"{row.MeshPages} page(s), {row.MeshDeclared} declared")
			: new(4, "mesh page grid", "FAIL", "Terrain/Levels + HasMeshArray + .tmc pages", $"{row.MeshPages} page(s), {row.MeshDeclared} declared; grid or declared-page check failed");
	}

	private static PortRule Rule5(IslandGeometryAudit.IslandAuditRow row)
	{
		bool ok = row.HeightGridOk && row.TintGridOk;
		// This rule is the Flags-bitmap grid identity only; whether each declared cell has a page is
		// rule 8. Printing found/declared page counts here made a PASS row read "tint 0/326".
		string detail = $"height Flags grid {(row.HeightGridOk ? "matches" : "mismatches")} GridWidth/(PageSize·2^L), tint Flags grid {(row.TintGridOk ? "matches" : "mismatches")}; page presence is rule 8";
		return ok
			? new(5, "height/tint page grids", "PASS", "AllNormalMapLevels / TintMapLevels Flags", detail)
			: new(5, "height/tint page grids", "FAIL", "AllNormalMapLevels / TintMapLevels Flags", detail);
	}

	private static PortRule Rule6(IslandGeometryAudit.IslandAuditRow row)
	{
		if (row.CoarseWidth <= 0 || row.CoarseHeight <= 0)
		{
			return new(6, "coarse height extent", "NOT CHECKED", "Terrain/CoarseHeightMap", "map absent");
		}
		float coarseX = (row.CoarseWidth - 1) / 2f;
		float coarseZ = (row.CoarseHeight - 1) / 2f;
		bool ok = MathF.Abs(coarseX - row.WorldX) <= Tolerance && MathF.Abs(coarseZ - row.WorldZ) <= Tolerance;
		string detail = $"{row.CoarseWidth}x{row.CoarseHeight} -> {Number(coarseX)}x{Number(coarseZ)} WS vs {Number(row.WorldX)}x{Number(row.WorldZ)}";
		return ok
			? new(6, "coarse height extent", "PASS", "(width − 1) / 2 = extent", detail)
			: new(6, "coarse height extent", "FAIL", "(width − 1) / 2 = extent", detail);
	}

	private static PortRule Rule7a(IslandGeometryAudit.IslandAuditRow row, FileDbDocument rd3d)
	{
		int width = row.MaterialMapWidth;
		int block = row.MaterialIdBlockSize;
		int ids = WordCount(rd3d, "Terrain/MaterialIDs2");
		int alphas = WordCount(rd3d, "Terrain/MaterialAlphas2");
		if (width <= 0 || block <= 0)
		{
			return new(7, "material array sizes", "NOT CHECKED", "MaterialMapWidth / MaterialIDBlockSize", "header value absent");
		}
		int expectedIds = (width / block) * (width / block);
		int expectedAlphas = width * width;
		bool ok = ids == expectedIds && alphas == expectedAlphas;
		string detail = $"ids {ids}/{expectedIds}, alphas {alphas}/{expectedAlphas} (width {width}, block {block})";
		return ok
			? new(7, "material array sizes", "PASS", "(MaterialMapWidth/BlockSize)² and MaterialMapWidth²", detail)
			: new(7, "material array sizes", "FAIL", "(MaterialMapWidth/BlockSize)² and MaterialMapWidth²", detail + "; 0x141c72aaa-0x141c72b3b cross-checks them");
	}

	private static PortRule Rule7(IslandScene scene, IslandGeometryAudit.IslandAuditRow row, FileDbDocument rd3d)
	{
		if (scene.MaterialSet.Path == null)
		{
			return new(7, "material set and IDs", "FAIL", "Terrain/MaterialSetFileName", "no material set resolved in the 1800 install");
		}
		HashSet<int> setIds = scene.MaterialSet.Materials.Select(material => material.Id).ToHashSet();
		HashSet<int> used = UsedMaterialIds(rd3d, row);
		List<int> missing = used.Where(id => !setIds.Contains(id)).Order().ToList();
		List<IslandMaterial> usedMaterials = scene.MaterialSet.Materials.Where(material => used.Contains(material.Id)).ToList();
		int noDocument = usedMaterials.Count(material => material.TerrainFile == null);
		string detail = $"{scene.MaterialSet.Path}: {setIds.Count} material(s), {used.Count} used, {missing.Count} missing" +
			(noDocument > 0 ? $", {noDocument} used material(s) name no terrain document" : "");
		if (missing.Count > 0)
		{
			detail += " (missing IDs: " + string.Join(", ", missing.Take(12)) + (missing.Count > 12 ? ", …" : "") + ")";
		}
		return missing.Count == 0 && noDocument == 0
			? new(7, "material set and IDs", "PASS", "MaterialSetFileName + used IDs + diffuse", detail)
			: new(7, "material set and IDs", "FAIL", "MaterialSetFileName + used IDs + diffuse", detail);
	}

	private static PortRule Rule8(IslandScene scene)
	{
		int declared = scene.TintPages.Declared.Count;
		int pages = scene.TintPages.Pages.Count;
		if (declared == 0)
		{
			return new(8, "tint pages", "FAIL", "Terrain/TintMapLevels", "no tint level declared; the viewer keeps the neutral encoded tint (TintAtlas.cs:12,117-183)");
		}
		return pages >= declared
			? new(8, "tint pages", "PASS", "Terrain/TintMapLevels + tintmaps/", $"{pages}/{declared} page(s)")
			: new(8, "tint pages", "FAIL", "Terrain/TintMapLevels + tintmaps/", $"{pages}/{declared} page(s); a missing page keeps the neutral tint");
	}

	private static PortRule Rule9(IslandScene scene, GameProfile profile, IGameDataSource source)
	{
		(List<string> files, List<string> notDrawable, List<string> missing, List<string> unresolved) =
			IslandPlacementAssets.Resolve(scene, profile, source);
		_ = files;
		_ = notDrawable;
		string detail = $"{scene.GameData.StaticPlacements.Count:N0} placement(s); {missing.Count} missing, {unresolved.Count} unresolved";
		if (unresolved.Count > 0)
		{
			detail += ": " + string.Join("; ", unresolved.Take(3));
		}
		return unresolved.Count == 0
			? new(9, "placement GUIDs", "PASS", "assets.xml + .cfg/.prp/.rdm chain", detail)
			: new(9, "placement GUIDs", "FAIL", "assets.xml + .cfg/.prp/.rdm chain", detail);
	}

	private static PortRule Rule10(FileDbDocument rd3d, IslandScene scene, IslandGeometryAudit.IslandAuditRow row)
	{
		IslandWater water = IslandWater.Read(rd3d, scene.GameData);
		if (water.Infos == null || water.Flow == null)
		{
			return new(10, "water maps", "FAIL", "WaterInfos / WaterFlow", "one of the two maps is absent");
		}
		bool infosOk = water.Infos.Data.Length == water.Infos.Width * water.Infos.Height * 4;
		bool flowOk = water.Flow.Data.Length == water.Flow.Width * water.Flow.Height * 4;
		bool ratio = row.WorldX > 0f && MathF.Abs(water.Infos.Width * 2f - row.WorldX) <= Tolerance;
		string detail = $"infos {water.Infos.Width}x{water.Infos.Height} {water.Infos.Data.Length:N0} B (4 B/cell {infosOk}), flow {water.Flow.Width}x{water.Flow.Height} (4 B/cell {flowOk}), width×2 vs extent {Number(row.WorldX)} ({ratio})";
		return infosOk && flowOk && ratio
			? new(10, "water maps", "PASS", "WaterInfos / WaterFlow (4 B/cell, width = extent/2)", detail)
			: new(10, "water maps", "FAIL", "WaterInfos / WaterFlow (4 B/cell, width = extent/2)", detail);
	}

	private static PortRule Rule11()
	{
		return new(11, "FileDB re-encode", "NOT CHECKED", "filedb-roundtrip", "the shipped writer is not reachable from SequenceCore; run the roundtrip gate separately");
	}

	private static PortRule Rule12(IGameDataSource source, GameProfile profile, string container)
	{
		string name = Path.GetFileNameWithoutExtension(container);
		List<(string Source, Registration Record)> records = new();
		foreach (string path in source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			byte[] bytes;
			try
			{
				bytes = source.Read(path);
			}
			catch (Exception exception) when (exception is FileNotFoundException or IOException)
			{
				continue;
			}
			foreach (Registration record in Registrations(bytes))
			{
				records.Add((path, record));
			}
		}
		// A patch asset often derives from a shipped one: `<BaseAssetGUID>140786</BaseAssetGUID>` with
		// only FilePath/Name overridden. The selectors then live on the parent, so a record must be
		// resolved through its base chain before it is judged. Without this, every eoy21/GGJ island
		// read as "no selectors" although its parent declares Colony01/Normal/Decoration.
		Dictionary<string, Registration> byGuid = records
			.Where(pair => !string.IsNullOrEmpty(pair.Record.Guid))
			.GroupBy(pair => pair.Record.Guid!, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(group => group.Key, group => group.First().Record, StringComparer.OrdinalIgnoreCase);
		Registration? match = records
			.Select(pair => pair.Record)
			.FirstOrDefault(record => record.FilePath != null && Matches(record.FilePath, name));
		if (match != null)
		{
			if (!string.IsNullOrEmpty(match.ScenarioBase))
			{
				// Scenario islands are registered by their own assets.xml with a
				// <ScenarioBaseAssetGUID> and no <Template>; the scenario itself selects them, so the
				// three pool selectors do not apply. The selectors still come from the named base, so
				// they are resolved and reported rather than left as "(none)".
				Registration scenario = Inherit(match, match.ScenarioBase, byGuid, out string? scenarioFrom);
				return new(12, "registration", "PASS", "RandomIsland record / .a7tinfo MapFilePath",
					$"scenario record (base GUID {match.ScenarioBase}), FilePath {match.FilePath}, region {scenario.Region ?? "(none)"}, difficulty {scenario.Difficulty ?? "(none)"}, type {scenario.Type ?? "(none)"}" +
					(scenarioFrom != null ? $", selectors inherited from scenario base GUID {scenarioFrom}" : string.Empty));
			}
			match = Inherit(match, match.Base, byGuid, out string? inheritedFrom);
			bool selectors = !string.IsNullOrEmpty(match.Region) && !string.IsNullOrEmpty(match.Difficulty) && !string.IsNullOrEmpty(match.Type);
			string detail = $"GUID {match.Guid ?? "(none)"}, FilePath {match.FilePath}, region {match.Region ?? "(none)"}, difficulty {match.Difficulty ?? "(none)"}, type {match.Type ?? "(none)"}" +
				(inheritedFrom != null ? $", selectors inherited from base GUID {inheritedFrom}" : string.Empty);
			return selectors
				? new(12, "registration", "PASS", "RandomIsland record / .a7tinfo MapFilePath", detail)
				: new(12, "registration", "FAIL", "RandomIsland record / .a7tinfo MapFilePath", detail + "; a province template filters on all three selectors");
		}

		// Second route: a session map template places the island (.a7tinfo MapFilePath). The design
		// names this route explicitly; battlesite and story islands use it instead of RandomIsland.
		foreach (string path in source.Paths.Where(path => path.EndsWith(".a7tinfo", StringComparison.OrdinalIgnoreCase)))
		{
			FileDbDocument document;
			try
			{
				document = FileDbDocument.Read(source.Read(path), profile.FileDb, path);
			}
			catch (Exception exception) when (exception is InvalidDataException or IOException)
			{
				continue;
			}
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "MapTemplate/TemplateElement/Element", StringComparison.Ordinal))
				{
					continue;
				}
				if (node.Attribute("MapFilePath") is not { } attribute)
				{
					continue;
				}
				string? file = Decode(attribute.Content);
				if (file != null && Matches(file, name))
				{
					return new(12, "registration", "PASS", "RandomIsland record / .a7tinfo MapFilePath", $"session template {path} places {file}");
				}
			}
		}

		return new(12, "registration", "FAIL", "RandomIsland record / .a7tinfo MapFilePath", $"no RandomIsland record and no .a7tinfo MapFilePath names {name}.a7m ({records.Count} RandomIsland record(s) scanned)");
	}

	private static string? Decode(ReadOnlySpan<byte> content)
	{
		byte[] bytes = content.ToArray();
		if (bytes.Length >= 2 && bytes.Length % 2 == 0 && bytes.Where((_, index) => index % 2 == 1).All(value => value == 0))
		{
			string wide = System.Text.Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			return wide.Length == 0 ? null : wide;
		}
		string narrow = System.Text.Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}

	private static bool Matches(string filePath, string name)
	{
		string normalised = filePath.Replace('\\', '/');
		return normalised.EndsWith("/" + name + ".a7m", StringComparison.OrdinalIgnoreCase)
			|| normalised.Equals(name + ".a7m", StringComparison.OrdinalIgnoreCase);
	}

	private sealed record Registration(string? Template, string? Guid, string? FilePath, string? Region, string? Difficulty, string? Type, string? ScenarioBase, string? Base);

	/// <summary>
	/// Fills a record's missing fields from a parent GUID — <c>BaseAssetGUID</c> or
	/// <c>ScenarioBaseAssetGUID</c>. Both are read by the same resolver <c>0x142034350</c>
	/// (<c>0x1420344a0</c>/<c>0x1420345c4</c> and <c>0x1420345ef</c>/<c>0x142034630</c>), and both
	/// reach <c>FUN_141fea4b0(clone, base, 1)</c> with the resolved base; the branch flag additionally
	/// gates <c>FUN_142036c40</c> (effect not traced). A derived asset overrides only what it changes,
	/// so the selectors that make it a pool candidate sit on the parent.
	/// </summary>
	private static Registration Inherit(Registration record, string? baseGuid, IReadOnlyDictionary<string, Registration> byGuid, out string? inheritedFrom)
	{
		inheritedFrom = null;
		Registration current = record;
		string? next = baseGuid;
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		while (!string.IsNullOrEmpty(next) && seen.Add(next) && byGuid.TryGetValue(next, out Registration? parent))
		{
			Registration merged = current with
			{
				Template = current.Template ?? parent.Template,
				Region = current.Region ?? parent.Region,
				Difficulty = current.Difficulty ?? parent.Difficulty,
				Type = current.Type ?? parent.Type,
				ScenarioBase = current.ScenarioBase ?? parent.ScenarioBase,
				Base = parent.Base,
			};
			if (merged.Region != current.Region || merged.Difficulty != current.Difficulty || merged.Type != current.Type || merged.Template != current.Template)
			{
				inheritedFrom = parent.Guid ?? next;
			}
			current = merged;
			next = parent.Base;
		}
		return current;
	}

	private static IEnumerable<Registration> Registrations(byte[] bytes)
	{
		XmlReaderSettings settings = new()
		{
			DtdProcessing = DtdProcessing.Prohibit,
			IgnoreComments = true,
			IgnoreWhitespace = true,
			XmlResolver = null,
		};
		using MemoryStream stream = new(bytes, writable: false);
		using XmlReader reader = XmlReader.Create(stream, settings);
		int assetDepth = -1;
		int leafDepth = -1;
		string leafName = string.Empty;
		string? template = null;
		string? guid = null;
		string? filePath = null;
		string? region = null;
		string? difficulty = null;
		string? type = null;
		string? scenarioBase = null;
		string? baseGuid = null;
		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element)
			{
				if (reader.LocalName == "Asset")
				{
					if (assetDepth >= 0)
					{
						if (!reader.IsEmptyElement)
						{
							reader.Skip();
						}
						continue;
					}
					assetDepth = reader.IsEmptyElement ? -1 : reader.Depth;
					template = guid = filePath = region = difficulty = type = scenarioBase = baseGuid = null;
					continue;
				}
				if (assetDepth < 0)
				{
					continue;
				}
				if (reader.LocalName is "Template" or "GUID" or "FilePath" or "IslandRegion" or "IslandDifficulty" or "IslandType" or "ScenarioBaseAssetGUID" or "BaseAssetGUID")
				{
					leafName = reader.LocalName;
					leafDepth = reader.Depth;
				}
				else
				{
					// A leaf name only applies to the element it named. Without this reset a <Name>
					// or any other sibling would feed its text into the previous tracked field.
					leafName = string.Empty;
				}
				continue;
			}
			if (reader.NodeType != XmlNodeType.Text && reader.NodeType != XmlNodeType.CDATA)
			{
				if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "Asset" && reader.Depth == assetDepth)
				{
					// Every record that names a file is a registration candidate. The engine has several
					// shapes (pool RandomIsland with selectors, scenario records with a base GUID and no
					// template, and other templates that name a map); reading all of them once removes
					// the per-shape cases.
					if (filePath != null)
					{
						yield return new Registration(template, guid, filePath, region, difficulty, type, scenarioBase, baseGuid);
					}
					assetDepth = -1;
				}
				continue;
			}
			if (assetDepth < 0 || reader.Depth != leafDepth + 1)
			{
				continue;
			}
			string text = reader.Value.Trim();
			switch (leafName)
			{
				case "Template":
					template = text;
					break;
				case "GUID":
					guid = text;
					break;
				case "FilePath":
					filePath = text;
					break;
				case "IslandRegion":
					region = text;
					break;
				case "IslandDifficulty":
					difficulty = text;
					break;
				case "IslandType":
					type = text;
					break;
				case "ScenarioBaseAssetGUID":
					scenarioBase = text;
					break;
				case "BaseAssetGUID":
					baseGuid = text;
					break;
			}
		}
	}

	private static HashSet<int> UsedMaterialIds(FileDbDocument rd3d, IslandGeometryAudit.IslandAuditRow row)
	{
		byte[] ids = Content(rd3d, "Terrain/MaterialIDs2");
		byte[] alphas = Content(rd3d, "Terrain/MaterialAlphas2");
		int block = row.MaterialIdBlockSize;
		HashSet<int> used = new();
		if (ids.Length < 4 || alphas.Length < 4 || block <= 0)
		{
			return used;
		}
		int side = (int)Math.Sqrt(ids.Length / 4);
		int alphaSide = (int)Math.Sqrt(alphas.Length / 4);
		for (int by = 0; by < side; by++)
		{
			for (int bx = 0; bx < side; bx++)
			{
				uint word = BinaryPrimitives.ReadUInt32LittleEndian(ids.AsSpan((by * side + bx) * 4, 4));
				for (int slot = 0; slot < 6; slot++)
				{
					int id = (int)((word >> (5 * slot)) & 0x1F);
					if (id == 0 || used.Contains(id))
					{
						continue;
					}
					if (BlockHasAlpha(alphas, alphaSide, bx, by, block, slot))
					{
						used.Add(id);
					}
				}
			}
		}
		return used;
	}

	private static bool BlockHasAlpha(byte[] alphas, int side, int blockX, int blockY, int blockSize, int slot)
	{
		for (int y = 0; y < blockSize; y++)
		{
			int py = blockY * blockSize + y;
			if (py >= side)
			{
				continue;
			}
			for (int x = 0; x < blockSize; x++)
			{
				int px = blockX * blockSize + x;
				if (px >= side)
				{
					continue;
				}
				uint word = BinaryPrimitives.ReadUInt32LittleEndian(alphas.AsSpan((py * side + px) * 4, 4));
				if (((word >> (5 * slot)) & 0x1F) != 0)
				{
					return true;
				}
			}
		}
		return false;
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			return attribute.Content.ToArray();
		}
		return Array.Empty<byte>();
	}

	private static int WordCount(FileDbDocument document, string path) => Content(document, path).Length / 4;

	private static int? IntOrNull(FileDbDocument document, string path)
	{
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			ReadOnlySpan<byte> content = attribute.Content;
			if (content.Length == 1)
			{
				return content[0];
			}
			break;
		}
		int[]? values = IntsOrNull(document, path);
		return values is { Length: > 0 } ? values[0] : null;
	}

	private static int[]? IntsOrNull(FileDbDocument document, string path)
	{
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			ReadOnlySpan<byte> content = attribute.Content;
			if (content.Length == 0 || content.Length % 4 != 0)
			{
				return null;
			}
			int[] values = new int[content.Length / 4];
			for (int i = 0; i < values.Length; i++)
			{
				values[i] = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(i * 4, 4));
			}
			return values;
		}
		return null;
	}

	private static string Number(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

	private static string BuildReport(string folder, string container, List<PortRule> rules)
	{
		System.Text.StringBuilder text = new();
		text.AppendLine($"# Island port validation — {Path.GetFileName(folder)}");
		text.AppendLine();
		text.AppendLine($"- island: `{container}`");
		text.AppendLine($"- rules: {rules.Count(rule => rule.Status == "PASS")} PASS, {rules.Count(rule => rule.Status == "FAIL")} FAIL, {rules.Count(rule => rule.Status == "NOT CHECKED")} NOT CHECKED");
		text.AppendLine();
		text.AppendLine("| # | rule | status | field | detail |");
		text.AppendLine("|---:|---|---|---|---|");
		foreach (PortRule rule in rules)
		{
			text.AppendLine($"| {rule.Number} | {rule.Name} | **{rule.Status}** | {rule.Field} | {rule.Detail.Replace("|", "\\|")} |");
		}
		text.AppendLine();
		text.AppendLine("Cannot decide from the island's data: anything session-owned (ambient, light, sky, colour grading, water colour), and the engine's behaviour where the readers fall back (missing material set, missing tint) — marked `NOT CHECKED` above where it matters.");
		return text.ToString();
	}
}
