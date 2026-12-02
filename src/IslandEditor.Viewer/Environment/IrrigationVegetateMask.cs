using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 terrain vegetate mask (<c>cTerrainVegetateMask</c>, the green irrigated land of the Africa terrain shader),
/// built the way the engine builds it from the island's own data. Every link is in
/// docs/anno1800/audit/ANNO1800-ISLAND-CONTENT-GAPS-2026-11-26.md section 3a.
///
/// <para>Inputs: <c>IrrigationManager/m_StaticTileGrid</c> (tile type per tile, 32x32 sparse blocks), <c>WorldManager/RiverGrid</c>
/// (river tiles, byte-packed bits), the island's region (<c>Region/RegionID</c>) → its <c>IrrigationConfig</c> asset
/// (<c>IrrigationTileDefinitions</c>, <c>IrrigationSpreadRule</c>, <c>StaticIrrigationRandomizerFrequency</c>,
/// <c>IrrigationIslandSeeds</c>), defaults from properties.xml <c>IrrigationConfig</c>.</para>
///
/// <para>Rule, <c>rdgs::CAreaIrrigationManager</c>: sources per tile (<c>FUN_1407aa090</c>: types above 9 are 0; a type with
/// spread &lt; 1 and no <c>TileItselfIsIrrigated</c> is not a source; types 7-9 need an active condition), per-source spread
/// (<c>FUN_1407a9e90</c>: min if min == max, else <c>round((1-t)·min + t·max)</c> with
/// <c>t = |2·frac(v) - 1|^2</c>, <c>v = sin(fx·0.01)·0.5 + sin(fy·0.01)·0.5 + 0.008·fx + 0.008·fy + 0.5</c>,
/// <c>fx = (x + 100)·freq</c>, <c>fy = (y + 50 + seed)·freq</c>; sinf/roundf/floorf identified by emulation and
/// instructions), a best-first flood over the 8 neighbours (table <c>0x1452a4690</c>) with strength <c>spread + 1</c>
/// losing <c>max(Δdist, 0.7)</c> per step, the distance by the rule (0 Chebyshev, 1 Euclid, 2 Manhattan). A tile is
/// irrigated when its strength is above 0. The game posts it as one bit per tile (<c>0x1407a6020</c>, opcode 0x9f) and the
/// renderer writes 0xFF / 0 per texel (<c>0x141dcdb60</c>).</para>
///
/// <para>Not applied, printed: the three clearing grids of <c>0x1407a6020</c> (<c>this+0x120</c>, the world grid at
/// <c>FUN_1402b1a10()+0xd0</c>, the area membership <c>this+0x100</c>), the <c>Vegetation/BlurRadius</c> blur (where it runs
/// is not traced), the fade, island rotation/offset (a standalone island is at its own origin), per-island
/// <c>IrrigationSpreadOverride</c>. INFERRED: river tiles (<c>RiverGrid</c>) are <c>Source_River</c> sources.</para>
/// </summary>
internal static class IrrigationVegetateMask
{
	/// <summary>
	/// The engine's <c>IrrigationTileType</c> order: the name table at <c>0x1450d2da0</c> (index = the value the island stores
	/// and the spread code switches on). datasets.xml numbers the same names differently (editor ids); the stored value 3
	/// has no dataset id, so the runtime order is this one.
	/// </summary>
	private static readonly string[] TileTypes =
	[
		"Default_None", "Source_River", "Source_Canal", "Source_Lake_Small", "Source_Lake_Medium", "Source_Lake_Large",
		"Source_LevelArt", "Source_Condition1", "Source_Condition2", "Source_Condition3",
	];

	/// <summary>The engine's <c>WaterSpreadRule</c> order (table <c>0x1452c25a8</c>; the spread code's switch 0/1/2).</summary>
	private static readonly string[] SpreadRules = ["MaxAbsDist", "EulerDist", "ManhattanDist"];

	private const string AssetsPath = "data/config/export/main/asset/assets.xml";
	private const string PropertiesPath = "data/config/export/main/asset/properties.xml";

	public sealed record Result(int Width, int Height, byte[] Texels, int Irrigated, string Report);

	public static Result? Build(XDocument? gamedata, IGameDataSource source, string? region, string islandBundlePath)
	{
		if (gamedata == null)
		{
			Log.NotFound("NF-TERRAIN", "terrain.vegetate.gamedata", "vegetate mask: the island's gamedata document is not available");
			return null;
		}
		XElement? grid = gamedata.Root?.Element("GameSessionManager")?.Element("IrrigationManager")?.Element("m_StaticTileGrid");
		XElement? rivers = gamedata.Root?.Element("GameSessionManager")?.Element("WorldManager")?.Element("RiverGrid");
		if (grid == null && rivers == null)
		{
			return null; // the island carries no irrigation data (no Africa irrigation); nothing to build
		}
		if (region == null)
		{
			Log.NotFound("NF-TERRAIN", "terrain.vegetate.region", "vegetate mask: the island's region does not resolve, so its IrrigationConfig asset is unknown; the mask is not built");
			return null;
		}
		Config? config = ReadConfig(source, region, islandBundlePath);
		if (config == null)
		{
			return null;
		}
		int width = Int(grid?.Element("x")) ?? Int(rivers?.Element("x")) ?? 0;
		int height = Int(grid?.Element("y")) ?? Int(rivers?.Element("y")) ?? 0;
		if (width <= 0 || height <= 0)
		{
			Log.NotFound("NF-TERRAIN", "terrain.vegetate.size", "vegetate mask: m_StaticTileGrid/RiverGrid carry no x/y");
			return null;
		}
		byte[] types = new byte[width * height];
		int stored = ReadSparseGrid(grid, width, height, types);
		int riverTiles = 0;
		if (rivers?.Element("bits")?.Value is { } bitText)
		{
			string[] bytes = bitText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < width * height && (i >> 3) < bytes.Length; i++)
			{
				if (((int.Parse(bytes[i >> 3], CultureInfo.InvariantCulture) >> (i & 7)) & 1) != 0 && types[i] == 0)
				{
					types[i] = 1; // Source_River (INFERRED: RiverGrid tiles are river sources)
					riverTiles++;
				}
			}
		}

		float[] strength = new float[width * height];
		float[] distance = new float[width * height];
		int[] originX = new int[width * height];
		int[] originY = new int[width * height];
		PriorityQueue<int, float> queue = new();
		int sources = 0;
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int i = y * width + x;
				int type = types[i] > 9 ? 0 : types[i];
				(int min, int max, bool itself) = config.Tiles[type];
				if ((min < 1 && !itself) || type > 6)
				{
					continue; // not a source; Condition1-3 need an active condition a placed island does not have
				}
				float s = min < 1 ? 1f : Spread(min, max, x, y, config.Frequency, config.Seed) + 1f;
				strength[i] = s;
				originX[i] = x;
				originY[i] = y;
				queue.Enqueue(i, -s);
				sources++;
			}
		}
		int bound = config.Tiles.Max(tile => tile.Max) + 1;
		while (queue.TryDequeue(out int i, out float priority))
		{
			if (-priority < strength[i])
			{
				continue;
			}
			int cx = i % width, cy = i / width;
			for (int dy = -1; dy <= 1; dy++)
			{
				for (int dx = -1; dx <= 1; dx++)
				{
					int nx = cx + dx, ny = cy + dy;
					if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= width || ny >= height)
					{
						continue;
					}
					int n = ny * width + nx;
					int ntype = types[n] > 9 ? 0 : types[n];
					if (config.Tiles[ntype].Min >= 1)
					{
						continue; // a spreading source keeps its own strength
					}
					float ax = MathF.Abs(nx - originX[i]), ay = MathF.Abs(ny - originY[i]);
					if (ax > bound || ay > bound)
					{
						continue;
					}
					float d = config.Rule switch
					{
						0 => MathF.Max(ax, ay),
						1 => MathF.Sqrt(ax * ax + ay * ay),
						_ => ax + ay,
					};
					float next = strength[i] - MathF.Max(d - distance[i], 0.7f);
					if (next > strength[n] && next > 0f)
					{
						strength[n] = next;
						distance[n] = d;
						originX[n] = originX[i];
						originY[n] = originY[i];
						queue.Enqueue(n, -next);
					}
				}
			}
		}
		byte[] texels = new byte[width * height];
		int irrigated = 0;
		for (int i = 0; i < texels.Length; i++)
		{
			if (strength[i] > 0f)
			{
				texels[i] = 0xFF;
				irrigated++;
			}
		}
		string report = $"vegetate mask {width}x{height}: {stored} stored source tile(s) (m_StaticTileGrid), {riverTiles} river tile(s) (RiverGrid, INFERRED Source_River), "
			+ $"{sources} source(s), {irrigated} irrigated tile(s); config {config.Origin}, rule {SpreadRules[config.Rule]}, frequency {config.Frequency.ToString(CultureInfo.InvariantCulture)}, seed {config.Seed}";
		Log.Info("terrain.vegetate", "terrain  " + report);
		Log.Omission("RO-TERRAIN", "terrain.vegetate.unapplied", $"vegetate mask: not applied - Vegetation BlurRadius {config.BlurRadius} (where the blur runs is not traced), the fade (FadingSpeed {config.FadingSpeed.ToString(CultureInfo.InvariantCulture)}), the clearing grids of 0x1407a6020 (this+0x120, FUN_1402b1a10()+0xd0, area membership this+0x100) and per-island IrrigationSpreadOverride; the mask is the irrigated set as 0/255 per tile");
		return new Result(width, height, texels, irrigated, report);
	}

	/// <summary><c>FUN_1407a9e90</c> for a standalone island (rotation 0, the island at its own origin).</summary>
	internal static int Spread(int min, int max, int x, int y, float frequency, int seed)
	{
		if (min == max)
		{
			return min;
		}
		float fx = (x + 0f + 100f) * frequency;
		float fy = (y + 0f + 50f + seed) * frequency;
		float v = MathF.Sin(fx * 0.01f) * 0.5f + fy * 0.008f + fx * 0.008f + MathF.Sin(fy * 0.01f) * 0.5f + 0.5f;
		float frac = v - MathF.Floor(v);
		float t = MathF.Pow(MathF.Abs(frac + frac - 1f), 2f);
		return (int)MathF.Round((1f - t) * min + max * t, MidpointRounding.AwayFromZero);
	}

	/// <summary>The sparse grid: 32x32 blocks, each uniform (<c>mode/default</c>) or explicit (<c>values</c>), at block x/y.</summary>
	private static int ReadSparseGrid(XElement? grid, int width, int height, byte[] types)
	{
		int stored = 0;
		foreach (XElement block in grid?.Elements("block") ?? [])
		{
			if (Int(block.Element("x")) is not int bx || Int(block.Element("y")) is not int by)
			{
				continue;
			}
			string[]? values = block.Element("values")?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			int uniform = Int(block.Element("default")) ?? 0;
			int edge = values != null ? (int)Math.Sqrt(values.Length) : 32;
			for (int k = 0; k < edge * edge; k++)
			{
				int x = bx + k % edge, y = by + k / edge;
				if (x >= width || y >= height)
				{
					continue;
				}
				int value = values != null ? int.Parse(values[k], CultureInfo.InvariantCulture) : uniform;
				types[y * width + x] = (byte)Math.Clamp(value, 0, 255);
				if (value != 0)
				{
					stored++;
				}
			}
		}
		return stored;
	}

	private sealed record Config((int Min, int Max, bool Itself)[] Tiles, int Rule, float Frequency, int Seed, int BlurRadius, float FadingSpeed, string Origin);

	/// <summary>Region/RegionID → IrrigationConfig GUID → the IrrigationFeature asset, over properties.xml's defaults.</summary>
	private static Config? ReadConfig(IGameDataSource source, string region, string islandBundlePath)
	{
		if (!source.TryFind(AssetsPath, out _) || !source.TryFind(PropertiesPath, out _))
		{
			Log.NotFound("NF-TERRAIN", "terrain.vegetate.assets", "vegetate mask: assets.xml/properties.xml not in the data source");
			return null;
		}
		XElement? defaults = null;
		using (XmlReader reader = XmlReader.Create(new MemoryStream(source.Read(PropertiesPath)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
		{
			while (reader.ReadToFollowing("IrrigationConfig"))
			{
				defaults = (XElement)XNode.ReadFrom(reader);
				break;
			}
		}
		string? configGuid = null;
		Dictionary<string, XElement> features = new(StringComparer.Ordinal);
		Dictionary<string, string> islandFiles = new(StringComparer.Ordinal);
		using (XmlReader reader = XmlReader.Create(new MemoryStream(source.Read(AssetsPath)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true }))
		{
			reader.MoveToContent();
			while (!reader.EOF)
			{
				if (reader.NodeType != XmlNodeType.Element || reader.Name != "Asset")
				{
					reader.Read();
					continue;
				}
				XElement asset = (XElement)XNode.ReadFrom(reader);
				string? template = asset.Element("Template")?.Value;
				XElement? values = asset.Element("Values");
				string? guid = values?.Element("Standard")?.Element("GUID")?.Value;
				if (template == "Region" && values?.Descendants("RegionID").FirstOrDefault()?.Value == region)
				{
					configGuid = values.Descendants("IrrigationConfig").FirstOrDefault()?.Value;
				}
				else if (template == "IrrigationFeature" && guid != null && values?.Element("IrrigationConfig") is { } feature)
				{
					features[guid] = feature;
				}
				else if (template == "RandomIsland" && guid != null && values?.Element("RandomIsland")?.Element("FilePath")?.Value is { } file)
				{
					islandFiles[guid] = file.Replace('\\', '/');
				}
			}
		}
		if (configGuid == null)
		{
			// Data, not a lookup failure: the region's asset names no IrrigationConfig (only the Africa region does), so the
			// game has no irrigation and no vegetate mask here either; cTerrainVegetateMask reads 0 in the engine too.
			Log.Info("terrain.vegetate.config", $"vegetate mask: the Region asset with RegionID {region} names no IrrigationConfig (irrigation is a region feature this region does not have), so no mask exists - in the game either");
			return null;
		}
		if (!features.TryGetValue(configGuid, out XElement? config))
		{
			Log.NotFound("NF-TERRAIN", "terrain.vegetate.config", $"vegetate mask: RegionID {region} names IrrigationConfig {configGuid}, but no IrrigationFeature asset with that GUID was read; the mask is not built");
			return null;
		}
		(int, int, bool)[] tiles = new (int, int, bool)[TileTypes.Length];
		XElement? definitions = config.Element("IrrigationTiles")?.Element("IrrigationTileDefinitions");
		for (int t = 0; t < TileTypes.Length; t++)
		{
			XElement? def = definitions?.Element(TileTypes[t]);
			tiles[t] = (Int(def?.Element("SourceSpreadMin")) ?? 0, Int(def?.Element("SourceSpreadMax")) ?? 0, Int(def?.Element("TileItselfIsIrrigated")) == 1);
		}
		string ruleName = config.Element("IrrigationSpreading")?.Element("IrrigationSpreadRule")?.Value
			?? defaults?.Element("IrrigationSpreading")?.Element("IrrigationSpreadRule")?.Value ?? SpreadRules[0];
		int rule = Math.Max(0, Array.IndexOf(SpreadRules, ruleName));
		float frequency = Float(config.Element("StaticIrrigationRandomizerFrequency")) ?? Float(defaults?.Element("StaticIrrigationRandomizerFrequency")) ?? 0f;
		XElement vegetation = config.Element("VisualsAndEffects")?.Element("Vegetation") ?? new XElement("Vegetation");
		XElement? vegetationDefaults = defaults?.Descendants("Vegetation").FirstOrDefault(element => element.HasElements);
		int blur = Int(vegetation.Element("BlurRadius")) ?? Int(vegetationDefaults?.Element("BlurRadius")) ?? 0;
		float fading = Float(vegetation.Element("FadingSpeed")) ?? Float(vegetationDefaults?.Element("FadingSpeed")) ?? 0f;
		// IrrigationIslandSeeds: the seed of the entry whose Island asset is this island (FUN_1407a5100), else 0.
		int seed = 0;
		string island = islandBundlePath.Replace('\\', '/');
		foreach (XElement item in config.Element("IrrigationIslandSeeds")?.Elements("Item") ?? [])
		{
			if (item.Element("Island")?.Value is { } islandGuid && islandFiles.TryGetValue(islandGuid, out string? file)
				&& string.Equals(file, island, StringComparison.OrdinalIgnoreCase))
			{
				seed = Int(item.Element("StaticIrrigationSeed")) ?? 0;
			}
		}
		return new Config(tiles, rule, frequency, seed, blur, fading, $"Region {region} -> IrrigationConfig {configGuid}");
	}

	private static int? Int(XElement? element) =>
		element != null && int.TryParse(element.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;

	private static float? Float(XElement? element) =>
		element != null && float.TryParse(element.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
}
