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
	private static readonly string[] WaterFields =
	[
		"WaveAmplitude", "WaveChoppiness", "WaveSize", "WindDamping", "WaveSeed",
		"ViewDepth", "LightDepth", "Absorption", "CausticsIntensity",
		"WaterColorDeep", "WaterColorShallow", "WindDirection",
	];

	private static readonly string[] WaterTextures =
	[
		"data/graphics/effects/water/caustics.dds",
		"data/graphics/effects/water/foam01.psd",
		"data/graphics/effects/noise/perlin_noise.dds",
		"data/graphics/effects/environment/rainsplash2_bump.dds",
		"data/graphics/effects/water/duckweed.psd",
		"data/graphics/effects/water/duckweed_norm.psd",
		"data/graphics/effects/water/algae.psd",
		"data/graphics/effects/water/algae_norm.psd",
		"data/graphics/effects/water/particles_spray2.psd",
		"data/graphics/effects/water/waves_small_xz.dds",
		"data/graphics/effects/water/waves_small_y.dds",
	];

	private static readonly string[] WaterShaders =
	[
		"data/shaders/fx/model_planet_water.fx",
		"data/shaders/fx/model_water.fx",
		"data/shaders/fx/underwater.fx",
		"data/shaders/fx/underwater_builder.fx",
		"data/shaders/fx/water_cluster_flow.fx",
		"data/shaders/fx/water_effects.fx",
		"data/shaders/fx/water_inland_water.fx",
		"data/shaders/fx/water_ocean.fx",
		"data/shaders/fx/water_physical_waves.fx",
		"data/shaders/fx/water_reflection.fx",
	];

	private static readonly string[] WaterIncludes =
	[
		"data/shaders/include/constants_water.fxh",
		"data/shaders/include/constants_inland_water.fxh",
		"data/shaders/include/functions_water.fxh",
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
			Underwater = ReadUnderwaterConfig(source, pathSet),
			Textures = ReadTextures(source, allPaths, pathSet),
			Shaders = ReadShaders(source, allPaths, pathSet),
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
		List<string> documents = allPaths
			.Where(path => path.Contains("ambientsettings", StringComparison.OrdinalIgnoreCase)
				&& path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();
		Dictionary<string, int> fieldPresence = WaterFields.ToDictionary(field => field, _ => 0, StringComparer.Ordinal);
		List<AmbientWaterDocument> rows = [];
		foreach (string document in documents)
		{
			string text = Decode(source.Read(document));
			bool hasWater = text.Contains("<Water>", StringComparison.Ordinal);
			Dictionary<string, List<string>> values = ParsePseudoXml(text);
			Dictionary<string, string?> fields = new(StringComparer.Ordinal);
			foreach (string field in WaterFields)
			{
				string? value = FirstSuffix(values, $"Water/{field}");
				if (value == null && (field == "WaterColorDeep" || field == "WaterColorShallow"))
				{
					string? x = FirstSuffix(values, $"Water/{field}/x");
					string? y = FirstSuffix(values, $"Water/{field}/y");
					string? z = FirstSuffix(values, $"Water/{field}/z");
					if (x != null && y != null && z != null)
					{
						value = $"{x} {y} {z}";
					}
				}
				if (value == null && field == "WindDirection")
				{
					// The engine reads the wind direction outside <Water> (weather); the few documents
					// that carry the tag put it next to <WindStrength> as a nested <x>/<y> pair.
					Match wind = Regex.Match(text, "<WindDirection>\\s*<x>([^<]*)</>\\s*<y>([^<]*)</>", RegexOptions.CultureInvariant);
					if (wind.Success)
					{
						value = $"{wind.Groups[1].Value.Trim()} {wind.Groups[2].Value.Trim()}";
					}
				}
				fields[field] = value;
				if (value != null)
				{
					fieldPresence[field] += 1;
				}
			}
			rows.Add(new AmbientWaterDocument
			{
				Path = document,
				HasWater = hasWater,
				Fields = fields,
			});
		}
		return new AmbientSection
		{
			DocumentCount = documents.Count,
			WithWater = rows.Count(row => row.HasWater),
			FieldPresence = fieldPresence,
			Documents = rows,
		};
	}

	private static UnderwaterSection ReadUnderwaterConfig(ArchiveGameDataSource source, HashSet<string> pathSet)
	{
		const string ConfigPath = "data/config/engine/underwater/underwater.xml";
		UnderwaterSection section = new() { Path = ConfigPath, Exists = pathSet.Contains(ConfigPath) };
		if (!section.Exists)
		{
			return section;
		}
		string text = Decode(source.Read(ConfigPath));
		Dictionary<string, List<string>> values = ParsePseudoXml(text);
		foreach (string kind in new[] { "Grass", "Rock" })
		{
			foreach (string path in All(values, $"Underwater/Objects/{kind}/FileName"))
			{
				section.Objects.Add(new UnderwaterEntry { Kind = kind, Path = path });
			}
		}
		section.SplatHeightmaps.AddRange(All(values, "Underwater/SplatHeightmaps/Heightmap/FileName"));
		foreach (string kind in new[] { "SandDiffuse", "SandNormal", "RockDiffuse", "RockNormal", "WeedDiffuse", "WeedNormal" })
		{
			foreach (string path in All(values, $"Underwater/GroundTextures/{kind}"))
			{
				section.GroundTextures.Add(new UnderwaterEntry { Kind = kind, Path = path });
			}
		}
		return section;
	}

	private static List<TextureRecord> ReadTextures(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet)
	{
		List<TextureRecord> records = [];
		foreach (string texture in WaterTextures)
		{
			records.Add(Resolve(source, allPaths, pathSet, texture));
		}
		return records;
	}

	private static TextureRecord Resolve(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet, string enginePath)
	{
		TextureRecord record = new() { EnginePath = enginePath };
		if (pathSet.Contains(enginePath))
		{
			record.ResolvedPath = enginePath;
			record.Bytes = source.Read(enginePath).Length;
			return record;
		}
		string extension = Path.GetExtension(enginePath);
		if (extension.Equals(".psd", StringComparison.OrdinalIgnoreCase) || extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
		{
			string stem = enginePath[..^extension.Length];
			string? slice = allPaths
				.Where(path => path.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase)
					&& path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
				.Order(StringComparer.OrdinalIgnoreCase)
				.FirstOrDefault();
			if (slice != null)
			{
				record.ResolvedPath = slice;
				record.Bytes = source.Read(slice).Length;
				record.Resolution = "stem + _<mip>.dds";
				return record;
			}
			string dds = stem + ".dds";
			if (pathSet.Contains(dds))
			{
				record.ResolvedPath = dds;
				record.Bytes = source.Read(dds).Length;
				record.Resolution = "stem + .dds";
				return record;
			}
		}
		record.Resolution = "NOT FOUND";
		return record;
	}

	private static List<ShaderRecord> ReadShaders(ArchiveGameDataSource source, string[] allPaths, HashSet<string> pathSet)
	{
		List<ShaderRecord> records = [];
		foreach (string shader in WaterShaders)
		{
			records.Add(ReadShader(source, allPaths, pathSet, shader));
		}
		foreach (string include in WaterIncludes)
		{
			ShaderRecord record = new() { Path = include, IsInclude = true };
			if (pathSet.Contains(include))
			{
				byte[] bytes = source.Read(include);
				record.Bytes = bytes.Length;
				record.Md5 = Convert.ToHexStringLower(MD5.HashData(bytes));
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

	private static List<string> BuildSummary(WaterReadReport report)
	{
		List<string> lines = [];
		lines.Add($"ambient documents: {report.AmbientDocuments.DocumentCount}, with <Water>: {report.AmbientDocuments.WithWater}");
		lines.Add("ambient field presence: " + string.Join(", ", report.AmbientDocuments.FieldPresence.Where(pair => pair.Value > 0).Select(pair => $"{pair.Key} {pair.Value}")));
		lines.Add($"underwater.xml: {(report.Underwater.Exists ? "present" : "NOT FOUND")}, objects {report.Underwater.Objects.Count}, splat heightmaps {report.Underwater.SplatHeightmaps.Count}, ground textures {report.Underwater.GroundTextures.Count}");
		int resolved = report.Textures.Count(texture => texture.ResolvedPath != null);
		lines.Add($"water textures: {resolved}/{report.Textures.Count} resolved");
		lines.Add("water shaders: " + string.Join(", ", report.Shaders.Where(shader => !shader.IsInclude).Select(shader => $"{Path.GetFileName(shader.Path)} {shader.CacheVariants} variant(s)")));
		lines.Add($"islands: {report.Islands.Count(record => record.Error == null)}/{report.Islands.Count} with WaterInfos/WaterFlow read");
		return lines;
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
	public List<AmbientWaterDocument> Documents { get; set; } = [];
}

public sealed class AmbientWaterDocument
{
	public string Path { get; set; } = "";
	public bool HasWater { get; set; }
	public Dictionary<string, string?> Fields { get; set; } = new(StringComparer.Ordinal);
}

public sealed class UnderwaterSection
{
	public string Path { get; set; } = "";
	public bool Exists { get; set; }
	public List<UnderwaterEntry> Objects { get; set; } = [];
	public List<string> SplatHeightmaps { get; set; } = [];
	public List<UnderwaterEntry> GroundTextures { get; set; } = [];
}

public sealed class UnderwaterEntry
{
	public string Kind { get; set; } = "";
	public string Path { get; set; } = "";
}

public sealed class TextureRecord
{
	public string EnginePath { get; set; } = "";
	public string? ResolvedPath { get; set; }
	public int Bytes { get; set; }
	public string? Resolution { get; set; }
}

public sealed class ShaderRecord
{
	public string Path { get; set; } = "";
	public bool IsInclude { get; set; }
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
