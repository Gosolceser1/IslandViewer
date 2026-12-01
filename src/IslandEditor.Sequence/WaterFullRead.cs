using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --water-read &lt;game&gt; [json]</c>: the full water reader. Reads every water
/// source the shipped install carries and writes one JSON document plus a console census. Nothing is
/// interpreted: documents, textures and shaders are read, resolved and counted as found.
///
/// <para>The sections mirror the engine's own readers:
/// the 116 ambient documents' <c>&lt;Water&gt;</c> blocks (engine tag order), the island
/// <c>.a7m</c> water grids (<c>WaterInfos</c>/<c>WaterFlow</c>/<c>WorldWater</c>/<c>RiverGrid</c>),
/// the underwater configuration (<c>underwater.xml</c>) with its objects, splat heightmaps and ground
/// textures, the water texture set (with the shipped <c>.psd</c>/<c>.png</c> -&gt; <c>_N.dds</c>
/// slice rule), and the ten water shaders with their source hash and compiled cache families.</para>
/// </summary>
public static class WaterFullRead
{
	/// <summary>
	/// The <c>&lt;Water&gt;</c> tags the engine reads, in its order: <c>sub_141c70b20</c> (the ambient-state reader,
	/// Anno1800.exe) enters <c>Water</c> (string 0x1450763a8) and reads exactly these into the state at dword 0x2cc..0x2da
	/// with the float reader <c>sub_140090960</c>, the int reader <c>sub_1400903e0</c> (WaveSeed) and the vec3 reader
	/// <c>sub_141c240f0</c> (the two colours). Anything else under <c>&lt;Water&gt;</c> is never read by the engine.
	/// </summary>
	internal static readonly (string Tag, string Kind, int Dword)[] EngineWaterTags =
	[
		("WaveAmplitude", "float", 0x2cc), ("WaveChoppiness", "float", 0x2cd), ("WaveSize", "float", 0x2ce),
		("WindDamping", "float", 0x2cf), ("WaveSeed", "int", 0x2d0), ("ViewDepth", "float", 0x2d1),
		("LightDepth", "float", 0x2d2), ("Absorption", "float", 0x2d3), ("CausticsIntensity", "float", 0x2d4),
		("WaterColorDeep", "vec3", 0x2d5), ("WaterColorShallow", "vec3", 0x2d8),
	];

	/// <summary>
	/// The water textures the engine opens by literal UTF-16 path in Anno1800.exe, with the code that loads each. A search
	/// of the exe for every UTF-16 <c>effects/water/</c> path finds exactly the nine water-folder entries below, so the
	/// list is the engine's, not a guess.
	/// </summary>
	private static readonly Dictionary<string, string> EngineTextureLoaders = new(StringComparer.OrdinalIgnoreCase)
	{
		["data/graphics/effects/water/caustics.dds"] = "sub_141ec3510 -> water object +0x88",
		["data/graphics/effects/water/foam01.psd"] = "sub_141ec3510 -> +0x90, bound as cWaterFoamMap",
		["data/graphics/effects/noise/perlin_noise.dds"] = "sub_141ec3510 -> +0x98",
		["data/graphics/effects/environment/rainsplash2_bump.dds"] = "sub_141ec3510 -> +0xa0, bound as cWaterRippleBumpMap",
		["data/graphics/effects/water/duckweed.psd"] = "sub_141ec3510 -> +0xa8",
		["data/graphics/effects/water/duckweed_norm.psd"] = "sub_141ec3510 -> +0xb0",
		["data/graphics/effects/water/algae.psd"] = "sub_141ec3510 -> +0xb8",
		["data/graphics/effects/water/algae_norm.psd"] = "sub_141ec3510 -> +0xc0",
		["data/graphics/effects/water/particles_spray2.psd"] = "sub_141ec3510 -> +0x1d8",
		["data/graphics/effects/water/waves_small_xz.dds"] = "string 0x1451f64ec (loaded at 0x141d16933)",
		["data/graphics/effects/water/waves_small_y.dds"] = "string 0x1451f659c (loaded at 0x141d169a0)",
	};


	/// <summary>
	/// Water shader paths that are literal UTF-16 strings in Anno1800.exe (searched by prefix), so the engine's own loaders
	/// open them. Other water shaders (model_water, model_planet_water, water_physical_waves, water_reflection) are reached
	/// by material ShaderID or by name: the reader does not list shaders, it finds every shipped .fx that includes a water
	/// include and marks which of them the exe names literally.
	/// </summary>
	private static readonly string[] ExeLiteralWaterShaders =
	[
		"data/shaders/fx/water_inland_water.fx", "data/shaders/fx/water_effects.fx", "data/shaders/fx/water_ocean.fx",
		"data/shaders/fx/water_cluster_flow.fx", "data/shaders/fx/underwater.fx", "data/shaders/fx/underwater_builder.fx",
	];

	/// <summary>The water includes the exe names literally (strings 0x14520054a, 0x1451fd9da); the shader discovery keys on them.</summary>
	private static readonly string[] WaterIncludes =
	[
		"data/shaders/include/constants_water.fxh",
		"data/shaders/include/constants_inland_water.fxh",
	];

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
		// Discovery goes through the asset registry (one shared view of the engine index), not a per-reader rescan.
		using Discovery.AssetRegistry registry = Discovery.AssetRegistry.Open(install);
		ArchiveGameDataSource source = new(index, reader);

		string[] allPaths = source.Paths.ToArray();
		HashSet<string> pathSet = new(allPaths, StringComparer.OrdinalIgnoreCase);
		Console.WriteLine($"water-read  {allPaths.Length:N0} archive path(s), maindata {maindata}");

		WaterReadReport report = new()
		{
			Game = gameFolder,
			ReadAtUtc = DateTime.UtcNow.ToString("O"),
			ArchivePaths = allPaths.Length,
			AmbientDocuments = ReadAmbientDocuments(source, allPaths, pathSet),
			Underwater = ReadUnderwaterConfig(source, allPaths, pathSet),
			Textures = ReadTextures(source, allPaths, pathSet),
			Shaders = ReadShaders(source, registry, allPaths, pathSet),
			Islands = ReadIslands(source, install),
		};

		report.Summary = BuildSummary(report);
		string jsonPath = outPath ?? Path.Combine("work", "water", "fresh", "water-read.json");
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jsonPath))!);
		File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, JsonOptions));
		Console.WriteLine($"water-read  -> {jsonPath}");
		foreach (string line in report.Summary)
		{
			Console.WriteLine($"water-read  {line}");
		}
		return 0;
	}

	private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

	private static AmbientSection ReadAmbientDocuments(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet)
	{
		// How the engine enumerates ambient documents is NOT traced; the archive's ambientsettings XML are read and the
		// filter is printed in the summary.
		List<string> documents = allPaths
			.Where(path => path.Contains("ambientsettings", StringComparison.OrdinalIgnoreCase)
				&& path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();
		HashSet<string> engineTags = new(EngineWaterTags.Select(tag => tag.Tag), StringComparer.Ordinal);
		Dictionary<string, int> fieldPresence = EngineWaterTags.ToDictionary(tag => tag.Tag, _ => 0, StringComparer.Ordinal);
		Dictionary<string, int> unreadTags = new(StringComparer.Ordinal);
		List<AmbientWaterDocument> rows = [];
		foreach (string document in documents)
		{
			string text = Decode(source.Read(document));
			Dictionary<string, List<string>> values = ParsePseudoXml(text);
			// Every direct child of every <Water> element, as the document carries it.
			HashSet<string> present = new(StringComparer.Ordinal);
			foreach (string key in values.Keys)
			{
				string[] parts = key.Split('/');
				for (int i = 0; i + 1 < parts.Length; i++)
				{
					if (parts[i] == "Water")
					{
						present.Add(parts[i + 1]);
					}
				}
			}
			Dictionary<string, string?> fields = new(StringComparer.Ordinal);
			List<string> missing = [];
			foreach ((string tag, string kind, _) in EngineWaterTags)
			{
				string? value = kind == "vec3"
					? (FirstSuffix(values, $"Water/{tag}/x") is { } x && FirstSuffix(values, $"Water/{tag}/y") is { } y && FirstSuffix(values, $"Water/{tag}/z") is { } z ? $"{x} {y} {z}" : FirstSuffix(values, $"Water/{tag}"))
					: FirstSuffix(values, $"Water/{tag}");
				fields[tag] = value;
				if (value != null)
				{
					fieldPresence[tag] += 1;
				}
				else if (present.Count > 0)
				{
					missing.Add(tag);
				}
			}
			List<string> unread = present.Where(tag => !engineTags.Contains(tag)).Order(StringComparer.Ordinal).ToList();
			foreach (string tag in unread)
			{
				unreadTags[tag] = unreadTags.GetValueOrDefault(tag) + 1;
			}
			rows.Add(new AmbientWaterDocument
			{
				Path = document,
				HasWater = present.Count > 0 || text.Contains("<Water>", StringComparison.Ordinal),
				Fields = fields,
				TagsNotReadByEngine = unread,
				EngineTagsAbsent = missing,
			});
		}
		return new AmbientSection
		{
			DocumentCount = documents.Count,
			WithWater = rows.Count(row => row.HasWater),
			FieldPresence = fieldPresence,
			TagsNotReadByEngine = unreadTags,
			Documents = rows,
		};
	}

	/// <summary>
	/// <c>underwater.xml</c> as the engine reads it (<c>sub_141dedaa0</c>, Anno1800.exe; the path is the literal string
	/// 0x145202648): <c>Underwater/Objects</c> children named by the table 0x145f04e78 (<c>Grass</c>, <c>Rock</c>), each
	/// with <c>FileName</c> and <c>Chance</c> (default 0x64 = 100; kind 0 for <c>.cfg</c>, 1 for <c>.prp</c>);
	/// <c>SplatHeightmaps/Heightmap/FileName</c> loaded as textures; <c>GroundTextures</c> with the six names of table
	/// 0x1451fa208. Every other element is listed as not read by the engine.
	/// </summary>
	private static UnderwaterSection ReadUnderwaterConfig(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet)
	{
		const string ConfigPath = "data/config/engine/underwater/underwater.xml";
		UnderwaterSection section = new() { Path = ConfigPath, Exists = pathSet.Contains(ConfigPath) };
		if (!section.Exists)
		{
			return section;
		}
		string text = Decode(source.Read(ConfigPath));
		Dictionary<string, List<string>> values = ParsePseudoXml(text);
		string[] objectKinds = ["Grass", "Rock"];
		string[] groundKinds = ["SandDiffuse", "SandNormal", "RockDiffuse", "RockNormal", "WeedDiffuse", "WeedNormal"];
		// One entry per object element, FileName and Chance taken from that element (the engine reads both inside the
		// child, sub_14008db50 / sub_14008b3e0); Chance absent -> the engine default 0x64 = 100.
		foreach ((string kind, string? file, string? chanceText) in ReadUnderwaterObjects(text, objectKinds))
		{
			string path = file ?? "";
			section.Objects.Add(new UnderwaterEntry
			{
				Kind = kind,
				Path = path,
				Chance = chanceText == null ? 100 : int.TryParse(chanceText, out int chance) ? chance : null,
				ChanceSource = chanceText == null ? "engine default 100" : int.TryParse(chanceText, out _) ? "document" : $"unparsable '{chanceText}'",
				FileKind = path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) ? "cfg (0)" : path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? "prp (1)" : "neither .cfg nor .prp",
				Resolves = file != null && pathSet.Contains(path),
			});
		}
		section.SplatHeightmaps.AddRange(All(values, "Underwater/SplatHeightmaps/Heightmap/FileName"));
		// Loaded by the engine texture loader sub_141ebca50, the same one the water textures use: resolve with its rule.
		section.SplatHeightmapTextures = section.SplatHeightmaps.Select(path => Resolve(source, allPaths, pathSet, path)).ToList();
		foreach (string kind in groundKinds)
		{
			foreach (string path in All(values, $"Underwater/GroundTextures/{kind}"))
			{
				TextureRecord resolved = Resolve(source, allPaths, pathSet, path);
				section.GroundTextures.Add(new UnderwaterEntry { Kind = kind, Path = path, Resolves = resolved.ResolvedPath != null, ResolvedPath = resolved.ResolvedPath, Chain = $"caller sub_141dedaa0 (GroundTextures/{kind}) | resolver -> {resolved.NormalizedPath} | loader: {resolved.Resolution}" });
			}
		}
		HashSet<string> read = new(StringComparer.Ordinal) { "Underwater/SplatHeightmaps/Heightmap/FileName" };
		foreach (string kind in objectKinds)
		{
			read.Add($"Underwater/Objects/{kind}/FileName");
			read.Add($"Underwater/Objects/{kind}/Chance");
		}
		foreach (string kind in groundKinds)
		{
			read.Add($"Underwater/GroundTextures/{kind}");
		}
		section.ElementsNotReadByEngine = values.Keys.Where(key => !read.Contains(key)).Order(StringComparer.Ordinal).ToList();
		section.SplatHeightmapsMissing = section.SplatHeightmapTextures.Where(texture => texture.ResolvedPath == null).Select(texture => texture.EnginePath).ToList();
		return section;
	}

	private static List<TextureRecord> ReadTextures(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet)
	{
		List<TextureRecord> records = [];
		foreach (string texture in EngineTextureLoaders.Keys)
		{
			records.Add(Resolve(source, allPaths, pathSet, texture));
		}
		return records;
	}

	private static TextureRecord Resolve(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet, string enginePath)
	{
		TextureRecord record = new() { EnginePath = enginePath, LoadedBy = EngineTextureLoaders.GetValueOrDefault(enginePath) };
		// Resolver sub_141ebca50: lowercase (unless a drive path), '\' -> '/', leading '/' stripped unless "//".
		string normal = enginePath.Length > 1 && enginePath[1] == ':' ? enginePath.Replace('\\', '/') : enginePath.ToLowerInvariant().Replace('\\', '/');
		if (!normal.StartsWith("//", StringComparison.Ordinal))
		{
			normal = normal.TrimStart('/');
		}
		record.NormalizedPath = normal;
		// sub_141ebca50 returns null for a request that names a split slice directly.
		if (normal.EndsWith("_0.dds", StringComparison.Ordinal) || normal.EndsWith("_1.dds", StringComparison.Ordinal) || normal.EndsWith("_2.dds", StringComparison.Ordinal))
		{
			record.Resolution = "REJECTED (sub_141ebca50 returns null for a name ending _0/_1/_2.dds)";
			return record;
		}
		if (pathSet.Contains(normal))
		{
			record.ResolvedPath = normal;
			record.Bytes = source.Read(normal).Length;
			record.Resolution = "file as named";
			return record;
		}
		// Loader name rule sub_141ec11f0: the path up to its last '.' + "_%u.dds"; the resolver accepts the request when
		// slice 0 exists (0x141ebd3d0). The object keeps 5 slice slots (+0x38) and the loader picks the highest present
		// slice at or below a quality index (sub_141ec1750 / sub_141ec1830); that index's source is NOT decoded, so every
		// present slice is listed and slice 0 is reported as the existence proof.
		int dot = normal.LastIndexOf('.');
		if (dot > 0)
		{
			string stem = normal[..dot];
			List<int> slices = Enumerable.Range(0, 5).Where(n => pathSet.Contains($"{stem}_{n}.dds")).ToList();
			record.Slices = slices;
			if (slices.Contains(0))
			{
				string slice0 = $"{stem}_0.dds";
				record.ResolvedPath = slice0;
				record.Bytes = source.Read(slice0).Length;
				record.Resolution = $"split files {stem}_N.dds, slices present [{string.Join(",", slices)}]; the slice used depends on the quality index (NOT decoded)";
				return record;
			}
		}
		// Neither the file nor slice 0: the engine substitutes its fallback texture (G+0x70, G=[0x1462d7748]) when that
		// setting is non-empty - silently. The fallback's path is NOT decoded yet.
		record.Resolution = "NOT FOUND -> the engine would bind its FALLBACK texture (G+0x70; path NOT decoded)";
		return record;
	}

	private static List<ShaderRecord> ReadShaders(ArchiveGameDataSource source, Discovery.AssetRegistry registry, string[] allPaths, HashSet<string> pathSet)
	{
		List<ShaderRecord> records = [];
		string[] includeNames = WaterIncludes.Select(include => Path.GetFileName(include)).ToArray();
		foreach (string shader in registry.Under("data/shaders/fx").Where(record => record.Extension == ".fx" && !record.IsNested).Select(record => record.Path).Order(StringComparer.OrdinalIgnoreCase))
		{
			string text = Decode(source.Read(shader));
			string[] includes = includeNames.Where(name => text.Contains(name, StringComparison.OrdinalIgnoreCase)).ToArray();
			bool literal = ExeLiteralWaterShaders.Contains(shader, StringComparer.OrdinalIgnoreCase);
			if (includes.Length == 0 && !literal)
			{
				continue;
			}
			ShaderRecord record = ReadShader(source, allPaths, pathSet, shader);
			record.ExeLiteral = literal;
			record.WaterIncludes = [.. includes];
			records.Add(record);
		}
		foreach (string literal in ExeLiteralWaterShaders.Where(path => !pathSet.Contains(path)))
		{
			records.Add(new ShaderRecord { Path = literal, ExeLiteral = true, Missing = true });
		}
		foreach (string include in WaterIncludes)
		{
			ShaderRecord record = new() { Path = include, IsInclude = true, ExeLiteral = true };
			if (pathSet.Contains(include))
			{
				byte[] bytes = source.Read(include);
				record.Bytes = bytes.Length;
				record.Md5 = Convert.ToHexStringLower(MD5.HashData(bytes));
			}
			else
			{
				record.Missing = true;
			}
			records.Add(record);
		}
		return records;
	}

	private static ShaderRecord ReadShader(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet, string shader)
	{
		ShaderRecord record = new() { Path = shader };
		if (!pathSet.Contains(shader))
		{
			return record;
		}
		byte[] bytes = source.Read(shader);
		record.Bytes = bytes.Length;
		record.Md5 = Convert.ToHexStringLower(MD5.HashData(bytes));
		record.CacheVariants = allPaths.Count(path => path.Contains(record.Md5, StringComparison.OrdinalIgnoreCase));
		return record;
	}

	private static List<IslandWaterRecord> ReadIslands(ArchiveGameDataSource source, GameInstall install)
	{
		List<IslandWaterRecord> records = [];
		List<string> islands = IslandContainers.Find(source).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
		TextWriter console = Console.Out;
		foreach (string island in islands)
		{
			try
			{
				FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
				Console.SetOut(TextWriter.Null);
				GameDataTree gameData;
				try
				{
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					gameData = GameDataTree.Read(gamedata, install.Profile.FileDb);
				}
				finally
				{
					Console.SetOut(console);
				}
				IslandWater water = IslandWater.Read(rd3d, gameData);
				records.Add(new IslandWaterRecord
				{
					Container = island,
					InfosSize = Describe(water.Infos),
					InfosBytes = water.Infos?.Data.Length ?? 0,
					FlowSize = Describe(water.Flow),
					FlowBytes = water.Flow?.Data.Length ?? 0,
					WorldWaterSize = Describe(water.WorldWater),
					WorldWaterBytes = water.WorldWater?.Data.Length ?? 0,
					RiverGridSize = Describe(water.RiverGrid),
					RiverGridBytes = water.RiverGrid?.Data.Length ?? 0,
					Rivers = water.Splines.Count(spline => string.Equals(spline.Kind, "River", StringComparison.OrdinalIgnoreCase)),
					Lakes = water.Splines.Count(spline => string.Equals(spline.Kind, "Lake", StringComparison.OrdinalIgnoreCase)),
					CoastLines = water.Splines.Count(spline => string.Equals(spline.Kind, "CoastLine", StringComparison.OrdinalIgnoreCase)),
				});
			}
			catch (Exception exception)
			{
				records.Add(new IslandWaterRecord { Container = island, Error = $"{exception.GetType().Name}: {exception.Message}" });
			}
		}
		return records;
	}

	private static string? Describe(WaterGrid? grid) => grid == null ? null : $"{grid.Width}x{grid.Height}";

	/// <summary>
	/// The debugger view: for every source, what the engine reads, calls or loads (with the exe site), whether the game
	/// data carries it, and everything on either side that the other does not have. Nothing is dropped silently.
	/// </summary>
	private static List<string> BuildSummary(WaterReadReport report)
	{
		List<string> lines = [];
		AmbientSection ambient = report.AmbientDocuments;
		lines.Add($"ambient documents: {ambient.DocumentCount} (archive filter 'ambientsettings' + .xml; the engine's own enumeration is NOT traced), with <Water>: {ambient.WithWater}");
		foreach ((string tag, string kind, int dword) in EngineWaterTags)
		{
			lines.Add($"  engine reads <Water>/{tag} ({kind}, state dword 0x{dword:x}, sub_141c70b20): present in {ambient.FieldPresence.GetValueOrDefault(tag)}/{ambient.WithWater} document(s) with <Water>");
		}
		lines.Add(ambient.TagsNotReadByEngine.Count == 0
			? "  <Water> tags in the data that the engine does NOT read: none"
			: "  <Water> tags in the data that the engine does NOT read (document count): " + string.Join(", ", ambient.TagsNotReadByEngine.Select(pair => $"{pair.Key} {pair.Value}")));
		int absentDocs = ambient.Documents.Count(row => row.EngineTagsAbsent.Count > 0);
		lines.Add($"  documents with <Water> missing an engine tag (the engine keeps its previous/default value): {absentDocs}" + (absentDocs > 0 ? " - " + string.Join("; ", ambient.Documents.Where(row => row.EngineTagsAbsent.Count > 0).Take(8).Select(row => $"{Path.GetFileName(row.Path)}: {string.Join(" ", row.EngineTagsAbsent)}")) + (absentDocs > 8 ? " ..." : "") : ""));

		UnderwaterSection under = report.Underwater;
		lines.Add($"underwater.xml (sub_141dedaa0, path literal 0x145202648): {(under.Exists ? "present" : "NOT FOUND")}");
		if (under.Exists)
		{
			lines.Add($"  Objects (Grass/Rock, table 0x145f04e78): {under.Objects.Count}, unresolved files {under.Objects.Count(entry => !entry.Resolves)}, chance from document {under.Objects.Count(entry => entry.ChanceSource == "document")}, engine default 100 {under.Objects.Count(entry => entry.ChanceSource == "engine default 100")}, unparsable {under.Objects.Count(entry => entry.Chance == null)}, neither .cfg nor .prp {under.Objects.Count(entry => entry.FileKind == "neither .cfg nor .prp")}");
			lines.Add($"  SplatHeightmaps/Heightmap: {under.SplatHeightmaps.Count}, missing in the archive {under.SplatHeightmapsMissing.Count}{(under.SplatHeightmapsMissing.Count > 0 ? " (" + string.Join(", ", under.SplatHeightmapsMissing) + ")" : "")}");
			foreach (TextureRecord splat in under.SplatHeightmapTextures)
			{
				lines.Add($"    {(splat.ResolvedPath != null ? "loaded " : "NOT FOUND")} {splat.EnginePath} <- caller sub_141dedaa0 -> sub_141ebca50 (mode 3, immediate) | resolver -> {splat.NormalizedPath} | loader: {splat.Resolution}");
			}
			lines.Add($"  GroundTextures (6 names, table 0x1451fa208): {under.GroundTextures.Count}, unresolved {under.GroundTextures.Count(entry => !entry.Resolves)}");
			foreach (UnderwaterEntry ground in under.GroundTextures)
			{
				lines.Add($"    {(ground.Resolves ? "loaded " : "NOT FOUND")} {ground.Kind} {ground.Path} <- {ground.Chain}");
			}
			lines.Add(under.ElementsNotReadByEngine.Count == 0
				? "  elements in the file the engine does NOT read: none"
				: "  elements in the file the engine does NOT read: " + string.Join(", ", under.ElementsNotReadByEngine));
		}

		lines.Add($"water textures the engine loads by literal path: {report.Textures.Count(texture => texture.ResolvedPath != null)}/{report.Textures.Count} resolved");
		foreach (TextureRecord texture in report.Textures)
		{
			lines.Add($"  {(texture.ResolvedPath != null ? "loaded " : "NOT FOUND")} {texture.EnginePath} <- caller {texture.LoadedBy} | resolver -> {texture.NormalizedPath} | loader: {texture.Resolution}");
		}

		lines.Add($"water shaders (every shipped .fx including {string.Join(" / ", WaterIncludes.Select(include => Path.GetFileName(include)))}, plus the exe's literal paths):");
		foreach (ShaderRecord shader in report.Shaders)
		{
			lines.Add($"  {(shader.Missing ? "NOT FOUND" : shader.IsInclude ? "include  " : "shader   ")} {shader.Path}{(shader.ExeLiteral ? " [literal in exe]" : " [reached by ShaderID/name]")}{(shader.IsInclude ? "" : $", {shader.CacheVariants} cache variant(s)")}{(shader.WaterIncludes.Count > 0 ? ", includes " + string.Join(" ", shader.WaterIncludes) : "")}");
		}

		int failed = report.Islands.Count(record => record.Error != null);
		lines.Add($"islands: {report.Islands.Count - failed}/{report.Islands.Count} with WaterInfos/WaterFlow read" + (failed > 0 ? $"; FAILED {failed}: " + string.Join("; ", report.Islands.Where(record => record.Error != null).Take(8).Select(record => $"{record.Container}: {record.Error}")) : ""));
		return lines;
	}

	/// <summary>
	/// The children of <c>Underwater/Objects</c> in document order: each element whose name is one of
	/// <paramref name="kinds"/> becomes one entry with its own <c>FileName</c> and <c>Chance</c> (null when absent).
	/// </summary>
	private static List<(string Kind, string? File, string? Chance)> ReadUnderwaterObjects(string text, string[] kinds)
	{
		List<(string, string?, string?)> objects = [];
		List<string> stack = [];
		string? kind = null, file = null, chance = null;
		foreach (Match match in Regex.Matches(text, "<(/?)([A-Za-z0-9_]*)?>|([^<]+)", RegexOptions.CultureInvariant))
		{
			if (match.Groups[3].Success)
			{
				string value = match.Groups[3].Value.Trim();
				if (kind != null && value.Length > 0 && stack.Count == 4)
				{
					if (stack[3] == "FileName")
					{
						file = value;
					}
					else if (stack[3] == "Chance")
					{
						chance = value;
					}
				}
			}
			else if (match.Groups[1].Value == "/")
			{
				if (stack.Count == 3 && kind != null)
				{
					objects.Add((kind, file, chance));
					kind = file = chance = null;
				}
				if (stack.Count > 0)
				{
					stack.RemoveAt(stack.Count - 1);
				}
			}
			else if (match.Groups[2].Value.Length > 0)
			{
				stack.Add(match.Groups[2].Value);
				if (stack.Count == 3 && stack[0] == "Underwater" && stack[1] == "Objects" && kinds.Contains(stack[2]))
				{
					kind = stack[2];
				}
			}
		}
		return objects;
	}

	/// <summary>
	/// Parses the shipped pseudo-XML (every element closes with <c>&lt;/&gt;</c>, colours nest
	/// <c>&lt;x&gt;/&lt;y&gt;/&lt;z&gt;</c>) into a path -> values map. Nothing is interpreted; the
	/// path is the element stack joined with '/'.
	/// </summary>
	private static Dictionary<string, List<string>> ParsePseudoXml(string text)
	{
		Dictionary<string, List<string>> values = new(StringComparer.Ordinal);
		List<string> stack = [];
		foreach (Match match in Regex.Matches(text, "<(/?)([A-Za-z0-9_]*)?>|([^<]+)", RegexOptions.CultureInvariant))
		{
			if (match.Groups[3].Success)
			{
				string value = match.Groups[3].Value.Trim();
				if (value.Length > 0 && stack.Count > 0)
				{
					string key = string.Join('/', stack);
					if (!values.TryGetValue(key, out List<string>? list))
					{
						values[key] = list = [];
					}
					list.Add(value);
				}
			}
			else if (match.Groups[1].Value == "/")
			{
				if (stack.Count > 0)
				{
					stack.RemoveAt(stack.Count - 1);
				}
			}
			else if (match.Groups[2].Value.Length > 0)
			{
				stack.Add(match.Groups[2].Value);
			}
		}
		return values;
	}

	private static string? FirstSuffix(Dictionary<string, List<string>> values, string suffix)
	{
		foreach ((string key, List<string> list) in values)
		{
			if (list.Count > 0 && (key.Equals(suffix, StringComparison.Ordinal) || key.EndsWith("/" + suffix, StringComparison.Ordinal)))
			{
				return list[0];
			}
		}
		return null;
	}

	private static string? First(Dictionary<string, List<string>> values, string key) =>
		values.TryGetValue(key, out List<string>? list) && list.Count > 0 ? list[0] : null;

	private static IEnumerable<string> All(Dictionary<string, List<string>> values, string key) =>
		values.TryGetValue(key, out List<string>? list) ? list : [];
	private static string Decode(byte[] bytes)
	{
		// The shipped XML is UTF-8; a UTF-16 document would carry a BOM and is handled as well.
		if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
		{
			return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
		}
		if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
		{
			return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
		}
		return Encoding.UTF8.GetString(bytes);
	}
}

public sealed class WaterReadReport
{
	public string Game { get; set; } = "";
	public string ReadAtUtc { get; set; } = "";
	public int ArchivePaths { get; set; }
	public AmbientSection AmbientDocuments { get; set; } = new();
	public UnderwaterSection Underwater { get; set; } = new();
	public List<TextureRecord> Textures { get; set; } = [];
	public List<ShaderRecord> Shaders { get; set; } = [];
	public List<IslandWaterRecord> Islands { get; set; } = [];
	public List<string> Summary { get; set; } = [];
}

public sealed class AmbientSection
{
	public int DocumentCount { get; set; }
	public int WithWater { get; set; }
	public Dictionary<string, int> FieldPresence { get; set; } = new(StringComparer.Ordinal);
	public Dictionary<string, int> TagsNotReadByEngine { get; set; } = new(StringComparer.Ordinal);
	public List<AmbientWaterDocument> Documents { get; set; } = [];
}

public sealed class AmbientWaterDocument
{
	public string Path { get; set; } = "";
	public bool HasWater { get; set; }
	public Dictionary<string, string?> Fields { get; set; } = new(StringComparer.Ordinal);
	public List<string> TagsNotReadByEngine { get; set; } = [];
	public List<string> EngineTagsAbsent { get; set; } = [];
}

public sealed class UnderwaterSection
{
	public string Path { get; set; } = "";
	public bool Exists { get; set; }
	public List<UnderwaterEntry> Objects { get; set; } = [];
	public List<string> SplatHeightmaps { get; set; } = [];
	public List<UnderwaterEntry> GroundTextures { get; set; } = [];
	public List<string> ElementsNotReadByEngine { get; set; } = [];
	public List<string> SplatHeightmapsMissing { get; set; } = [];
	public List<TextureRecord> SplatHeightmapTextures { get; set; } = [];
}

public sealed class UnderwaterEntry
{
	public string Kind { get; set; } = "";
	public string Path { get; set; } = "";
	public int? Chance { get; set; }
	public string? ChanceSource { get; set; }
	public string? ResolvedPath { get; set; }
	public string? FileKind { get; set; }
	public bool Resolves { get; set; }
	public string? Chain { get; set; }
}

public sealed class TextureRecord
{
	public string EnginePath { get; set; } = "";
	public string? LoadedBy { get; set; }
	public string? NormalizedPath { get; set; }
	public List<int> Slices { get; set; } = [];
	public string? ResolvedPath { get; set; }
	public int Bytes { get; set; }
	public string? Resolution { get; set; }
}

public sealed class ShaderRecord
{
	public string Path { get; set; } = "";
	public bool IsInclude { get; set; }
	public bool ExeLiteral { get; set; }
	public bool Missing { get; set; }
	public List<string> WaterIncludes { get; set; } = [];
	public int Bytes { get; set; }
	public string? Md5 { get; set; }
	public int CacheVariants { get; set; }
}

public sealed class IslandWaterRecord
{
	public string Container { get; set; } = "";
	public string? InfosSize { get; set; }
	public int InfosBytes { get; set; }
	public string? FlowSize { get; set; }
	public int FlowBytes { get; set; }
	public string? WorldWaterSize { get; set; }
	public int WorldWaterBytes { get; set; }
	public string? RiverGridSize { get; set; }
	public int RiverGridBytes { get; set; }
	public int Rivers { get; set; }
	public int Lakes { get; set; }
	public int CoastLines { get; set; }
	public string? Error { get; set; }
}
