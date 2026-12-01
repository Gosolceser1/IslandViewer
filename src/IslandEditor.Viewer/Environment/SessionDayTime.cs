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

	/// <summary><c>properties-toolone.xml</c> <c>DayNightFeature/FixTimes/Time</c>: "Time from 0 to 24".</summary>
	private const float HoursPerDay = 24f;

	private static readonly ConditionalWeakTable<IGameDataSource, SessionDayTime> Loaded = new();

	private readonly Dictionary<string, List<(string Map, string Label)>> _rolesOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _regionOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _regionOfGuid = new(StringComparer.Ordinal);
	private readonly Dictionary<string, HashSet<string>> _mapsOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _regionOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, (int Width, int Height)> _sizeOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, SessionPlacement> _placementOfIsland = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, List<SessionElement>> _elementsOfMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _sessionOfRegion = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string> _templateOfSession = new(StringComparer.Ordinal);
	private readonly Dictionary<string, float> _fixDayTimeOfTemplate = new(StringComparer.Ordinal);
	private readonly Dictionary<string, float> _map = new(StringComparer.Ordinal);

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

	internal void ReadScenarioPack(Stream assets) => ReadAssets(assets);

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

	private void ReadAssets(Stream assets)
	{
		using XmlReader reader = CreateReader(assets);
		string? template = null;
		string? guid = null;
		string? baseGuid = null;
		while (reader.Read())
		{
			if (reader.NodeType != XmlNodeType.Element)
			{
				continue;
			}
			switch (reader.LocalName)
			{
				case "Template":
					template = Text(reader);
					break;
				case "GUID":
					guid = Text(reader);
					// The first GUID after a <Template> is that asset's own.
					if (template != null)
					{
						if (template.StartsWith("Session", StringComparison.Ordinal) && guid != null)
						{
							_templateOfSession[guid] = template;
						}
						template = null;
					}
					break;
				case "ScenarioBaseAssetGUID":
					baseGuid = Text(reader);
					break;
				case "RandomIsland":
					ReadRandomIsland(reader, guid, baseGuid);
					baseGuid = null;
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

	private void ReadRandomIsland(XmlReader reader, string? guid, string? baseGuid)
	{
		string? path = null;
		string? region = null;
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
		}
		if (region == null && baseGuid != null)
		{
			_regionOfGuid.TryGetValue(baseGuid, out region);
		}
		if (region != null && guid != null && baseGuid == null)
		{
			_regionOfGuid[guid] = region;
		}
		if (path != null && region != null)
		{
			_regionOfIsland[path.Replace('\\', '/')] = region;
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
