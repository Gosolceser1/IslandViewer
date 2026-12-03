using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The renderer time of day of an island's session, from the shipped game configuration:
/// <c>RandomIsland/FilePath</c> and <c>IslandRegion</c> → <c>RegionGoodFilter</c> (Region → session GUID) →
/// the session asset's template → that template's <c>FixDayTime</c> (<c>templates.xml</c>) →
/// <c>GameDaytimeToRendererDaytimeMapInfo</c> (<c>assets.xml</c>).
/// <para>
/// The linear form of the map is INFERRED: Moderate gives 0.484375 against an engine clock of about
/// 0.4817 fitted from live colours and a live sun height that matches
/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 8d). The code that applies it and the effective
/// <c>UseFixDayTime</c> of ordinary sessions are not recovered.
/// </para>
/// </summary>
internal sealed class SessionDayTime
{
	private const string AssetsPath = "data/config/export/main/asset/assets.xml";
	private const string TemplatesPath = "data/config/export/main/asset/templates.xml";
	private const string PropertiesPath = "data/config/export/main/asset/properties.xml";

	/// <summary>
	/// <c>properties.xml</c> <c>DefaultValues/MapTemplate/TemplateRegion</c> (shipped: <c>Meta</c>): the value a MapTemplate
	/// asset that states no region gets when the asset system merges the defaults, as for <c>Mesh/InitialVisibility</c>
	/// (<see cref="AssetMeshVisibility"/>; merge order asset, template, property default - INFERRED, not read from the merge code).
	/// </summary>
	private string? _defaultTemplateRegion;

	/// <summary>The region of a session map: its asset's <c>TemplateRegion</c>, else the properties.xml default (labelled).</summary>
	private string? MapRegion(string map) =>
		_regionOfMap.TryGetValue(map, out string? region) ? region
		: _defaultTemplateRegion is { } fallback ? fallback + " (properties.xml default)"
		: null;

	internal void ReadPropertyDefaults(Stream properties)
	{
		if (!properties.CanRead || properties == Stream.Null)
		{
			return;
		}
		using XmlReader reader = CreateReader(properties);
		List<string> path = [];
		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element && !reader.IsEmptyElement)
			{
				path.Add(reader.LocalName);
			}
			else if (reader.NodeType == XmlNodeType.EndElement && path.Count > 0)
			{
				path.RemoveAt(path.Count - 1);
			}
			else if (reader.NodeType == XmlNodeType.Text && path.Count >= 3 && path[^1] == "TemplateRegion" && path[^2] == "MapTemplate" && path[^3] == "DefaultValues")
			{
				_defaultTemplateRegion ??= reader.Value.Trim();
			}
		}
		if (_defaultTemplateRegion == null)
		{
			Console.WriteLine($"NOT FOUND  {PropertiesPath}: DefaultValues/MapTemplate/TemplateRegion; a session map without its own region keeps none");
		}
	}

	/// <summary><c>properties-toolone.xml</c> <c>DayNightFeature/FixTimes/Time</c>: "Time from 0 to 24".</summary>
	private const float HoursPerDay = 24f;

	private static readonly ConditionalWeakTable<IGameDataSource, SessionDayTime> Loaded = new();

	private readonly Dictionary<string, List<(string Map, string Label)>> _rolesOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _regionOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, HashSet<string>> _mapsOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _regionOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, (int Width, int Height)> _sizeOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, SessionPlacement> _placementOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, List<SessionElement>> _elementsOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _sessionOfRegion = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string> _templateOfSession = new(StringComparer.Ordinal);
	private readonly Dictionary<string, float> _fixDayTimeOfTemplate = new(StringComparer.Ordinal);
	private readonly Dictionary<string, float> _map = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string> _versionKeyOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, List<IslandVersion>> _versionsOfKey = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// One shipped island file of a version group: the <c>RandomIsland</c> assets that name the same
	/// <c>IslandBaseName</c> (or whose own <c>Standard/Name</c> is that base name) are versions of one island,
	/// e.g. <c>moderate_l_01</c> and <c>moderate_l_01_river_01</c>. <c>AllowedGameType</c> and <c>IslandDifficulty</c>
	/// are the asset's own selectors, shown as they ship (empty when absent).
	/// </summary>
	internal readonly record struct IslandVersion(string Path, string AssetName, string? BaseName, string? AllowedGameType, string? Difficulty);

	private readonly List<(string Name, int MaxWidth, int MaxHeight)> _islandSizes = [];
	private readonly Dictionary<string, string> _typeOfIsland = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// The engine's grouping of an island (rdgs::CMapGenerator, PROVEN):
	/// <list type="bullet">
	/// <item>a pool island (a <c>RandomIsland</c> asset names its file): its <c>IslandRegion</c>, its size class and its
	/// <c>IslandType</c>. The size class is <c>sub_1411713e0</c>: the first <c>MapGenerator/IslandSizes</c> entry (asset
	/// 2002538, document order) whose <c>MaxWidth</c>/<c>MaxHeight</c> hold the MapInfo <c>ActiveMapRect</c> width
	/// (x1 - x0, record +0x58 - +0x50) and height (+0x5c - +0x54), over the first three entries; when none holds it, or the
	/// asset is absent, the engine returns class 2. The random pools are keyed by this class (<c>sub_141188fe0</c>),
	/// except the Decoration, ThirdParty and PirateIsland types;</item>
	/// <item>an island only a session template places (every campaign island; its record's base name is "pre_placed",
	/// <c>sub_14118a280</c>): the template's <c>TemplateRegion</c> and the template file;</item>
	/// <item>otherwise the island has neither, which is said as such.</item>
	/// </list>
	/// </summary>
	internal string EngineGroup(string islandBundlePath, IslandEditor.Core.Common.RectI activeMapRect)
	{
		string island = islandBundlePath.Replace('\\', '/');
		if (!island.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
		{
			island += ".a7m";
		}
		if (_regionOfIsland.TryGetValue(island, out string? region))
		{
			string size = SizeClass(activeMapRect);
			return _typeOfIsland.TryGetValue(island, out string? type) ? $"{region} · {size} · {type}" : $"{region} · {size}";
		}
		if (_mapsOfIsland.TryGetValue(island, out HashSet<string>? maps) && maps.Count > 0)
		{
			// Every placing template, by file name (so a base map sorts before its _dlc12enlarged variant); the regions
			// of all of them. Two names are shown, the rest counted.
			string[] files = maps.Select(m => m[(m.LastIndexOf('/') + 1)..]).Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
			string regions = string.Join(" / ", maps.Select(m => MapRegion(m) ?? "TemplateRegion NOT FOUND").Distinct(StringComparer.Ordinal)
				.OrderBy(r => r, StringComparer.Ordinal));
			string shown = string.Join(", ", files.Take(2));
			return files.Length switch
			{
				1 => $"{regions} · template {shown}",
				2 => $"{regions} · templates {shown}",
				_ => $"{regions} · templates {shown} +{files.Length - 2} more",
			};
		}
		return "no RandomIsland asset and no session template";
	}

	/// <summary>The engine size class name for an ActiveMapRect (sub_1411713e0); class 2 when no entry holds it.</summary>
	internal string SizeClass(IslandEditor.Core.Common.RectI activeMapRect)
	{
		int width = activeMapRect.Right - activeMapRect.Left;
		int height = activeMapRect.Bottom - activeMapRect.Top;
		for (int i = 0; i < _islandSizes.Count && i < 3; i++)
		{
			if (width <= _islandSizes[i].MaxWidth && height <= _islandSizes[i].MaxHeight)
			{
				return _islandSizes[i].Name;
			}
		}
		return _islandSizes.Count > 2 ? _islandSizes[2].Name : "size class 2 (MapGenerator/IslandSizes NOT FOUND)";
	}

	/// <summary><c>MapGenerator/IslandSizes</c>: each child (Small, Medium, Large as shipped) with its MaxWidth/MaxHeight.</summary>
	private void ReadIslandSizes(XmlReader reader)
	{
		using XmlReader sub = reader.ReadSubtree();
		sub.Read();
		int depth = sub.Depth;
		string? name = null;
		int? width = null;
		int? height = null;
		void Flush()
		{
			if (name != null && width is int w && height is int h)
			{
				_islandSizes.Add((name, w, h));
			}
		}
		while (sub.Read())
		{
			if (sub.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			if (sub.Depth == depth + 1)
			{
				Flush();
				name = sub.LocalName;
				width = null;
				height = null;
			}
			else if (sub.LocalName == "MaxWidth" && int.TryParse(Text(sub), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mw))
			{
				width = mw;
			}
			else if (sub.LocalName == "MaxHeight" && int.TryParse(Text(sub), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mh))
			{
				height = mh;
			}
		}
		Flush();
	}

	/// <summary>The text the engine cuts a derived island base name at (<c>lea rdx, [rel "_river"]</c> at 0x1411798c2 in sub_141179780).</summary>
	private static string? RiverMarker => EngineConstant.LeaString(0x1411798c2, "488D15", "IslandBaseNameRiverMarker");

	/// <summary>Version groups with more than one shipped file (the last asset read).</summary>
	internal int VersionGroupCount => _versionsOfKey.Values.Count(list => list.Count > 1);

	/// <summary>
	/// Every version of the island at <paramref name="islandBundlePath"/> (itself included), in asset order; empty when
	/// no <c>RandomIsland</c> asset links it to another file.
	/// </summary>
	internal IReadOnlyList<IslandVersion> VersionsOf(string islandBundlePath)
	{
		string island = islandBundlePath.Replace('\\', '/');
		if (!island.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
		{
			island += ".a7m";
		}
		return _versionKeyOfIsland.TryGetValue(island, out string? key) && _versionsOfKey.TryGetValue(key, out List<IslandVersion>? versions) && versions.Count > 1
			? versions
			: [];
	}

	/// <summary>
	/// The session map that places an island: <c>MapTemplate/Size</c> (the engine's session world size)
	/// and the element's <c>Position</c> (lower-left corner, in 1 WS cells). This is actual `.a7tinfo`
	/// data; it is what makes the session-wide WaterInfos/Flow extent and offset derivable instead of
	/// using the island footprint.
	/// </summary>
	internal readonly record struct SessionPlacement(string Map, int Width, int Height, int CellX, int CellZ);

	internal readonly record struct SessionElement(string Island, int CellX, int CellZ, int Rotation90);

	internal SessionPlacement? PlacementOf(string islandBundlePath)
	{
		string island = islandBundlePath.Replace('\\', '/');
		if (_placementOfIsland.TryGetValue(island, out SessionPlacement placement))
		{
			return placement;
		}
		// The loader's bundle path can arrive without the .a7m suffix; the template stores the
		// MapFilePath with it. Match the two forms rather than inventing an offset.
		if (!island.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase)
			&& _placementOfIsland.TryGetValue(island + ".a7m", out placement))
		{
			return placement;
		}
		return null;
	}

	/// <summary>Every island the session map places, with its 1-WS cell position.</summary>
	internal IReadOnlyList<SessionElement> ElementsOf(string map) =>
		_elementsOfMap.TryGetValue(map.Replace('\\', '/'), out List<SessionElement>? elements) ? elements : [];

	/// <summary>The time of day in [0, 1], or null with the reason in <paramref name="detail"/>.</summary>
	/// <summary>
	/// The island's region key (<c>RandomIsland/IslandRegion</c>, else the region of the session maps that place it), the
	/// value <c>Region/RegionID</c> carries; null with the reason when it does not resolve.
	/// </summary>
	public string? RegionOf(string islandBundlePath, out string detail)
	{
		string island = islandBundlePath.Replace('\\', '/');
		detail = "";
		if (_regionOfIsland.TryGetValue(island, out string? region))
		{
			return region;
		}
		// An island outside the random pool is placed by a session map, and assets.xml gives that
		// map's region (MapTemplate/TemplateFilename + TemplateRegion).
		string[] regions = _mapsOfIsland.TryGetValue(island, out HashSet<string>? maps)
			? maps.Where(_regionOfMap.ContainsKey).Select(map => _regionOfMap[map]).Distinct(StringComparer.Ordinal).ToArray()
			: [];
		if (regions.Length != 1)
		{
			detail = regions.Length == 0
				? $"no RandomIsland record or session map with a region names {islandBundlePath}"
				: $"session maps placing {islandBundlePath} disagree on the region ({string.Join(", ", regions)})";
			return null;
		}
		return regions[0];
	}

	public float? RendererTime(string islandBundlePath, out string detail)
	{
		if (RegionOf(islandBundlePath, out detail) is not { } region)
		{
			return null;
		}
		if (!_sessionOfRegion.TryGetValue(region, out string? session))
		{
			detail = $"region {region}: no RegionGoodFilter entry names a session";
			return null;
		}
		if (!_templateOfSession.TryGetValue(session, out string? template))
		{
			detail = $"region {region}: session asset {session} not found";
			return null;
		}
		if (!_fixDayTimeOfTemplate.TryGetValue(template, out float gameHour))
		{
			detail = $"region {region}: template {template} declares no FixDayTime";
			return null;
		}
		if (!_map.TryGetValue("GametimeSunriseStart", out float gameStart)
			|| !_map.TryGetValue("GametimeSunsetStart", out float gameEnd)
			|| !_map.TryGetValue("RendertimeSunriseStart", out float renderStart)
			|| !_map.TryGetValue("RenderertimeSunsetStart", out float renderEnd)
			|| gameEnd <= gameStart)
		{
			detail = "GameDaytimeToRendererDaytimeMapInfo is missing or empty";
			return null;
		}
		if (gameHour < gameStart || gameHour > gameEnd)
		{
			detail = $"FixDayTime {gameHour} is outside the mapped day ({gameStart}..{gameEnd})";
			return null;
		}
		float renderHour = renderStart + ((gameHour - gameStart) * (renderEnd - renderStart) / (gameEnd - gameStart));
		detail = $"region {region}, session {session} ({template}), FixDayTime {gameHour.ToString(CultureInfo.InvariantCulture)}";
		return renderHour / HoursPerDay;
	}

	/// <summary>Reads the configuration once per data source; a missing document leaves its tables empty.</summary>
	public static SessionDayTime For(IGameDataSource source, GameProfile profile)
	{
		return Loaded.GetValue(source, s =>
		{
			using Stream assets = Open(s, AssetsPath);
			using Stream templates = Open(s, TemplatesPath);
			SessionDayTime result = Read(assets, templates);
			using (Stream properties = Open(s, PropertiesPath))
			{
				result.ReadPropertyDefaults(properties);
			}
			// Scenario and event packs ship their own assets.xml; read after the main one so a record
			// can inherit from its ScenarioBaseAssetGUID.
			foreach (string pack in s.Paths.Where(IsScenarioAssets).ToArray())
			{
				result.ReadScenarioPack(new MemoryStream(s.Read(pack), writable: false));
			}
			// Every .a7tinfo is parsed to map an island to its session map. There are hundreds, they
			// are independent, and parsing one is the cost (the merge below is a few dictionary
			// writes), so parse them on all cores and merge in path order. Sequentially this was
			// 2.2 s of the island load (stage terrain.ambient).
			string[] infos = s.Paths.Where(p => p.EndsWith(".a7tinfo", StringComparison.OrdinalIgnoreCase)).ToArray();
			FileDbDocument?[] parsed = new FileDbDocument?[infos.Length];
			System.Threading.Tasks.Parallel.For(0, infos.Length, index =>
			{
				try
				{
					parsed[index] = FileDbDocument.Read(s.Read(infos[index]), profile.FileDb, infos[index]);
				}
				catch (Exception ex) when (ex is InvalidDataException or IOException or IndexOutOfRangeException)
				{
					// One unreadable session map must not hide the rest; the island then falls back to
					// the document's own <Time>, which RendererTime reports.
					parsed[index] = null;
				}
			});
			for (int index = 0; index < infos.Length; index++)
			{
				if (parsed[index] is { } document)
				{
					result.ReadSessionMap(infos[index], document);
				}
			}
			return result;
		});
	}

	private static bool IsScenarioAssets(string path) =>
		path.EndsWith("/config/export/main/asset/assets.xml", StringComparison.OrdinalIgnoreCase)
		&& !path.Equals(AssetsPath, StringComparison.OrdinalIgnoreCase);

	/// <summary>A scenario/event pack assets.xml: its overrides (ScenarioBaseAssetGUID) stay inside the pack.</summary>
	internal void ReadScenarioPack(Stream assets) => ReadAssets(assets, new Dictionary<string, RandomIslandRecord>(StringComparer.Ordinal));

	/// <summary>The islands a session map places: <c>MapTemplate/TemplateElement/Element</c> <c>MapFilePath</c>.</summary>
	private void ReadSessionMap(string infoPath, FileDbDocument document)
	{
		string map = infoPath[..^"info".Length].Replace('\\', '/');
		// MapTemplate/Size is a two-int list in cells (1 WS per cell); it is the engine's session
		// world size used by cWaterInfoCoord and the session WaterInfos/Flow grid.
		if (document.Attributes("MapTemplate/Size").FirstOrDefault() is { } sizeAttribute
			&& sizeAttribute.Content.Length >= 8)
		{
			int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(sizeAttribute.Content[..4]);
			int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(sizeAttribute.Content[4..8]);
			if (width > 0 && height > 0)
			{
				_sizeOfMap[map] = (width, height);
			}
		}
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, "MapTemplate/TemplateElement/Element", StringComparison.Ordinal)
				|| node.Attribute("MapFilePath") is not { } attribute
				|| AmbientSettings.Decode(attribute.Content.ToArray()) is not { } island)
			{
				continue;
			}
			AddSessionMap(map, island);
			if (!_elementsOfMap.TryGetValue(map, out List<SessionElement>? elements))
			{
				_elementsOfMap[map] = elements = new List<SessionElement>();
			}
			if (node.Attribute("Position") is { } elementPosition && elementPosition.Content.Length >= 8)
			{
				int elementX = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(elementPosition.Content[..4]);
				int elementZ = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(elementPosition.Content[4..8]);
				string key = island.Replace('\\', '/');
				// Element/Rotation90: one byte, quarter turns (SessionAudit). A session may place the same island file more
				// than once (campaign_prologue_colony01 places prologue_deco, m_06 and s_02 twice each), so a placement is
				// keyed by file + position, not by file alone.
				int rotation = node.Attribute("Rotation90") is { } rotationAttribute && rotationAttribute.Content.Length == 1 ? rotationAttribute.Content[0] : 0;
				if (!elements.Any(element => string.Equals(element.Island, key, StringComparison.OrdinalIgnoreCase) && element.CellX == elementX && element.CellZ == elementZ))
				{
					elements.Add(new SessionElement(key, elementX, elementZ, rotation));
				}
			}
			if (_sizeOfMap.TryGetValue(map, out (int Width, int Height) size)
				&& node.Attribute("Position") is { } positionAttribute
				&& positionAttribute.Content.Length >= 8)
			{
				int cellX = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(positionAttribute.Content[..4]);
				int cellZ = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(positionAttribute.Content[4..8]);
				_placementOfIsland[island.Replace('\\', '/')] = new SessionPlacement(map, size.Width, size.Height, cellX, cellZ);
			}
			// IslandLabel is the template element's role for this island (Campaign_SA_IzabelBurntIsland,
			// prologue_island, ...): the shipped stage/role the chapter's map places (SessionAudit.Element.Label).
			if (node.Attribute("IslandLabel") is { } labelAttribute
				&& AmbientSettings.Decode(labelAttribute.Content.ToArray()) is { Length: > 0 } label)
			{
				AddRole(island, map, label);
			}
		}
	}

	/// <summary>Records a template element's role label for an island (<c>IslandLabel</c>).</summary>
	internal void AddRole(string island, string map, string label)
	{
		string key = island.Replace('\\', '/');
		if (!_rolesOfIsland.TryGetValue(key, out List<(string Map, string Label)>? roles))
		{
			_rolesOfIsland[key] = roles = new List<(string Map, string Label)>();
		}
		if (!roles.Any(role => string.Equals(role.Label, label, StringComparison.Ordinal) && string.Equals(role.Map, map, StringComparison.OrdinalIgnoreCase)))
		{
			roles.Add((map, label));
		}
	}

	/// <summary>Every island with a template role: the island container path and the shipped label.</summary>
	public IEnumerable<(string Island, string Label)> RoleLabels
	{
		get
		{
			foreach ((string island, List<(string Map, string Label)> roles) in _rolesOfIsland)
			{
				foreach ((string map, string label) in roles)
				{
					yield return (island, label);
				}
			}
		}
	}

	internal void AddSessionMap(string map, string island)
	{
		string key = island.Replace('\\', '/');
		if (!_mapsOfIsland.TryGetValue(key, out HashSet<string>? maps))
		{
			_mapsOfIsland[key] = maps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		}
		maps.Add(map.Replace('\\', '/'));
	}

	private static Stream Open(IGameDataSource source, string path)
	{
		return source.TryFind(path, out _) ? new MemoryStream(source.Read(path), writable: false) : Stream.Null;
	}

	internal static SessionDayTime Read(Stream assets, Stream templates)
	{
		SessionDayTime result = new();
		if (assets.CanRead && assets != Stream.Null)
		{
			result.ReadAssets(assets);
		}
		if (templates.CanRead && templates != Stream.Null)
		{
			result.ReadTemplates(templates);
		}
		return result;
	}

	private static XmlReader CreateReader(Stream stream) => XmlReader.Create(stream, new XmlReaderSettings
	{
		DtdProcessing = DtdProcessing.Prohibit,
		IgnoreComments = true,
		IgnoreWhitespace = true,
		XmlResolver = null,
	});

	/// <summary>
	/// One <c>RandomIsland</c> asset's values after asset inheritance: an asset with <c>BaseAssetGUID</c> X starts from X's
	/// values and overrides the ones it states (own GUID and Name); a scenario pack asset with <c>ScenarioBaseAssetGUID</c>
	/// X is X itself with the stated values replaced, inside that pack only (the main record is kept for the main game).
	/// </summary>
	private sealed record RandomIslandRecord(string? Name, string? Path, string? Region, string? Type, string? Difficulty, string? GameType, string? BaseName);

	private readonly Dictionary<string, RandomIslandRecord> _randomIslands = new(StringComparer.Ordinal);

	/// <summary>Inheritance references whose base asset was not found (counted, printed by the caller).</summary>
	internal int UnresolvedRandomIslandBases { get; private set; }

	private void ReadAssets(Stream assets, Dictionary<string, RandomIslandRecord>? packOverlay = null)
	{
		using XmlReader reader = CreateReader(assets);
		// Element names by depth, so per-asset fields are taken only from the top-level asset (AssetList/../Assets/Asset)
		// and never from an asset nested in another's values.
		List<string> names = [];
		string? template = null;
		string? ownGuid = null;
		string? ownName = null;
		string? scenarioBase = null;
		string? inheritBase = null;
		while (reader.Read())
		{
			if (reader.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			int depth = reader.Depth;
			if (names.Count > depth)
			{
				names.RemoveRange(depth, names.Count - depth);
			}
			names.Add(reader.LocalName);
			string Parent(int up) => depth - up >= 0 ? names[depth - up] : "";
			bool topAsset = reader.LocalName == "Asset" && Parent(1) == "Assets";
			if (topAsset)
			{
				template = ownGuid = ownName = scenarioBase = inheritBase = null;
				continue;
			}
			bool assetChild = Parent(1) == "Asset" && Parent(2) == "Assets";
			bool standardChild = Parent(1) == "Standard" && Parent(2) == "Values" && Parent(3) == "Asset" && Parent(4) == "Assets";
			switch (reader.LocalName)
			{
				case "Template" when assetChild:
					template = Text(reader);
					break;
				case "BaseAssetGUID" when assetChild:
					inheritBase = Text(reader);
					break;
				case "ScenarioBaseAssetGUID" when assetChild:
					scenarioBase = Text(reader);
					break;
				case "GUID" when standardChild:
					ownGuid = Text(reader);
					if (template != null && template.StartsWith("Session", StringComparison.Ordinal) && ownGuid != null)
					{
						_templateOfSession[ownGuid] = template;
					}
					break;
				case "Name" when standardChild:
					ownName = Text(reader);
					break;
				case "RandomIsland" when Parent(1) == "Values" && Parent(2) == "Asset":
					ReadRandomIsland(reader, ownGuid, ownName, scenarioBase, inheritBase, packOverlay);
					break;
				case "IslandSizes":
					ReadIslandSizes(reader);
					break;
				case "RegionGoodFilter":
					ReadRegionFilter(reader);
					break;
				case "MapTemplate":
					ReadMapTemplate(reader);
					break;
				case "GameDaytimeToRendererDaytimeMapInfo":
					ReadMap(reader);
					break;
			}
		}
	}

	private void ReadRandomIsland(XmlReader reader, string? ownGuid, string? ownName, string? scenarioBase, string? inheritBase, Dictionary<string, RandomIslandRecord>? packOverlay)
	{
		string? path = null;
		string? region = null;
		string? baseName = null;
		string? gameType = null;
		string? difficulty = null;
		string? islandType = null;
		using XmlReader sub = reader.ReadSubtree();
		while (sub.Read())
		{
			if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "FilePath")
			{
				path = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "IslandRegion")
			{
				region = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "IslandBaseName")
			{
				baseName = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "AllowedGameType")
			{
				gameType = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "IslandDifficulty")
			{
				difficulty = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "IslandType")
			{
				islandType = Text(sub);
			}
		}
		// Asset inheritance (see RandomIslandRecord): start from the base asset's merged values, override what is stated.
		string? baseGuid = scenarioBase ?? inheritBase;
		RandomIslandRecord? inherited = null;
		if (baseGuid != null && !((packOverlay != null && packOverlay.TryGetValue(baseGuid, out inherited)) || _randomIslands.TryGetValue(baseGuid, out inherited)))
		{
			UnresolvedRandomIslandBases++;
			Console.WriteLine($"NOT FOUND  RandomIsland asset {ownGuid ?? "(no GUID)"}: base asset {baseGuid} ({(scenarioBase != null ? "ScenarioBaseAssetGUID" : "BaseAssetGUID")}) is not a RandomIsland asset read before it; only its own values are used");
		}
		RandomIslandRecord merged = new(
			ownName ?? inherited?.Name,
			path ?? inherited?.Path,
			region ?? inherited?.Region,
			islandType ?? inherited?.Type,
			difficulty ?? inherited?.Difficulty,
			gameType ?? inherited?.GameType,
			baseName ?? inherited?.BaseName);
		string? storeGuid = scenarioBase ?? ownGuid;
		if (storeGuid != null)
		{
			(packOverlay ?? _randomIslands)[storeGuid] = merged;
		}
		path = merged.Path;
		region = merged.Region;
		islandType = merged.Type;
		difficulty = merged.Difficulty;
		gameType = merged.GameType;
		baseName = merged.BaseName;
		string? assetName = merged.Name;
		// Version group = the engine's island base name (rdgs::CMapGenerator, sub_141179780, PROVEN): the asset's
		// IslandBaseName when it is not empty; otherwise the asset's Standard/Name (sub_141ffa5b0 -> +0x18), cut before
		// the first "_river" (the string the lea at 0x1411798c2 loads; find at 0x141179908, kept only when the position
		// is > 0: test edi,edi / jle at 0x14117991a). CMapGenerator::AddIsland (sub_1411806f0) puts this name in the
		// placed-base-name set (+0x1438) and the island picker (sub_14117f590) skips every candidate whose base name is
		// already in it, so two versions of one island never share a session.
		string? key = baseName is { Length: > 0 } ? baseName : assetName;
		if (key != null && (baseName is not { Length: > 0 }) && RiverMarker is { Length: > 0 } marker)
		{
			int at = key.IndexOf(marker, StringComparison.Ordinal);
			if (at > 0)
			{
				key = key[..at];
			}
		}
		if (path != null && key is { Length: > 0 })
		{
			string file = path.Replace('\\', '/');
			_versionKeyOfIsland[file] = key;
			if (!_versionsOfKey.TryGetValue(key, out List<IslandVersion>? versions))
			{
				_versionsOfKey[key] = versions = [];
			}
			if (!versions.Any(version => string.Equals(version.Path, file, StringComparison.OrdinalIgnoreCase)))
			{
				versions.Add(new IslandVersion(file, assetName ?? file, baseName, gameType, difficulty));
			}
		}
		if (path != null && region != null)
		{
			_regionOfIsland[path.Replace('\\', '/')] = region;
		}
		if (path != null && islandType != null)
		{
			_typeOfIsland[path.Replace('\\', '/')] = islandType;
		}
	}

	private void ReadMapTemplate(XmlReader reader)
	{
		string? file = null;
		string? enlarged = null;
		string? region = null;
		using XmlReader sub = reader.ReadSubtree();
		while (sub.Read())
		{
			if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "TemplateFilename")
			{
				file = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "EnlargedTemplateFilename")
			{
				enlarged = Text(sub);
			}
			else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "TemplateRegion")
			{
				region = Text(sub);
			}
		}
		foreach (string? map in new[] { file, enlarged })
		{
			if (map != null && region != null)
			{
				_regionOfMap[map.Replace('\\', '/')] = region;
			}
		}
	}

	private void ReadRegionFilter(XmlReader reader)
	{
		string? session = null;
		using XmlReader sub = reader.ReadSubtree();
		while (sub.Read())
		{
			if (sub.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			if (sub.LocalName == "Item")
			{
				session = null;
			}
			else if (sub.LocalName == "Icon")
			{
				session = Text(sub);
			}
			else if (sub.LocalName == "Region" && session != null && Text(sub) is { } region)
			{
				_sessionOfRegion[region] = session;
			}
		}
	}

	private void ReadMap(XmlReader reader)
	{
		using XmlReader sub = reader.ReadSubtree();
		sub.Read(); // the map element itself
		while (sub.Read())
		{
			if (sub.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			string name = sub.LocalName; // Text() moves the reader off the element
			if (Number(Text(sub)) is { } value)
			{
				_map[name] = value;
			}
		}
	}

	private void ReadTemplates(Stream templates)
	{
		using XmlReader reader = CreateReader(templates);
		string? name = null;
		while (reader.Read())
		{
			if (reader.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			if (reader.LocalName == "Name")
			{
				name = Text(reader);
			}
			else if (reader.LocalName == "FixDayTime" && name != null && Number(Text(reader)) is { } hour)
			{
				_fixDayTimeOfTemplate[name] = hour;
			}
		}
	}

	/// <summary>The element's text, without moving past a child element.</summary>
	private static string? Text(XmlReader reader)
	{
		if (reader.IsEmptyElement)
		{
			return null;
		}
		reader.Read();
		return reader.NodeType == XmlNodeType.Text ? reader.Value.Trim() : null;
	}

	private static float? Number(string? text)
	{
		return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}
}
