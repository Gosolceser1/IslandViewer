using System.Xml.Linq;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800: which of the island's <c>gamedata.data</c> sections (the children of <c>GameSessionManager</c>) the
/// viewer has a reader for, printed on every run so a section the island ships and nothing reads is named, never
/// silent. The reader map is a fact about this code base (which class reads which section), not game data; a section
/// that appears in the data and not in the map is reported with its element and value counts.
/// </summary>
internal static class IslandDataCoverage
{
	/// <summary>Sections a viewer/loader class reads, with the reader. Keep in step with the readers themselves.</summary>
	private static readonly Dictionary<string, string> Readers = new(StringComparer.Ordinal)
	{
		["AreaManagerData"] = "GameDataTree (static placements)",
		["IrrigationManager"] = "IrrigationVegetateMask (m_StaticTileGrid)",
		["WorldManager"] = "IrrigationVegetateMask (RiverGrid), IslandWater",
		["SessionSettings"] = "IslandSceneLoader / AmbientWater / SessionDayTime",
		["TerrainManager"] = "GameDataTree",
	};

	public static void Report(IslandScene scene)
	{
		XElement? manager = scene.GameData.Xml?.Root is { } root
			? root.Name.LocalName == "GameSessionManager" ? root : root.Element("GameSessionManager")
			: null;
		if (manager == null)
		{
			Log.NotFound("NF-ISLAND-DATA", "island.data.coverage", "island data coverage: gamedata has no GameSessionManager element");
			return;
		}
		List<string> read = [], unread = [];
		foreach (IGrouping<string, XElement> section in manager.Elements().GroupBy(element => element.Name.LocalName))
		{
			int elements = section.Sum(element => element.DescendantsAndSelf().Count());
			int values = section.Sum(element => element.DescendantsAndSelf().Count(node => !node.HasElements && node.Value.Length > 0));
			if (values == 0)
			{
				continue;
			}
			string line = $"{section.Key} ({elements:N0} element(s), {values:N0} value(s))";
			if (Readers.TryGetValue(section.Key, out string? reader))
			{
				read.Add($"{line} <- {reader}");
			}
			else
			{
				unread.Add(line);
			}
		}
		Log.Info("island.data.read", $"island   gamedata sections read ({read.Count}): {string.Join("; ", read)}");
		if (unread.Count > 0)
		{
			Log.Omission("RO-ISLAND-DATA", "island.data.unread",
				$"island data: {unread.Count} gamedata section(s) with content have no reader in the viewer: {string.Join("; ", unread)}");
		}
	}
}
