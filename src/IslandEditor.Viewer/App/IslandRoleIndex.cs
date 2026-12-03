using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped <c>.a7tinfo</c> template role labels per island (<c>IslandLabel</c>): the campaign stage
/// names such as <c>Campaign_SA_IzabelBurntIsland</c> or <c>prologue_island</c>, and the campaign role a
/// sandbox pool island is borrowed for (e.g. <c>BlakeIsland</c>). Loaded once per session from
/// <see cref="SessionDayTime"/>, which already parses every session template for the ambient clock.
/// No label is typed here: an island without a template role shows none.
/// </summary>
internal static class IslandRoleIndex
{
	private static Dictionary<string, string> _labels = new(StringComparer.OrdinalIgnoreCase);
	private static SessionDayTime? _dayTime;

	/// <summary>Islands with at least one shipped template role (the last load).</summary>
	public static int Count { get; private set; }

	/// <summary>Builds the index from the loaded session templates. An island placed by several templates shows every distinct label.</summary>
	public static void Load(SessionDayTime dayTime)
	{
		_dayTime = dayTime;
		Dictionary<string, List<string>> byIsland = new(StringComparer.OrdinalIgnoreCase);
		foreach ((string island, string label) in dayTime.RoleLabels)
		{
			if (!byIsland.TryGetValue(island, out List<string>? labels))
			{
				byIsland[island] = labels = [];
			}
			if (!labels.Contains(label, StringComparer.Ordinal))
			{
				labels.Add(label);
			}
		}
		_labels = byIsland.ToDictionary(pair => pair.Key, pair => string.Join(", ", pair.Value), StringComparer.OrdinalIgnoreCase);
		Count = _labels.Count;
	}

	/// <summary>The role label(s) the shipped templates give this island, or empty when it has none.</summary>
	public static string Text(IslandCatalog.Entry entry) =>
		_labels.TryGetValue(entry.ContainerPath.Replace('\\', '/'), out string? label) ? label : "";

	/// <summary>
	/// The shipped region key of this island (<c>Arctic</c>, <c>Enbesa</c>, ...): <c>RandomIsland/IslandRegion</c>,
	/// else the region of the session maps that place it (<see cref="SessionDayTime.RegionOf"/>); empty when the
	/// shipped documents name none.
	/// </summary>
	public static string Region(IslandCatalog.Entry entry) =>
		_dayTime?.RegionOf(entry.ContainerPath.Replace('\\', '/'), out _) ?? "";

	/// <summary>
	/// The shipped versions of this island (itself included): the <c>RandomIsland</c> assets that share its
	/// <c>IslandBaseName</c> (base and <c>_river_01</c> files, for example); empty when the assets link it to no other file.
	/// </summary>
	internal static IReadOnlyList<SessionDayTime.IslandVersion> Versions(IslandCatalog.Entry entry) =>
		_dayTime?.VersionsOf(entry.ContainerPath) ?? [];

	/// <summary>
	/// The engine's group of this island (<see cref="SessionDayTime.EngineGroup"/>): IslandRegion · size class · IslandType
	/// for a pool island, TemplateRegion · template for a template-placed one.
	/// </summary>
	public static string Group(IslandCatalog.Entry entry) =>
		_dayTime?.EngineGroup(entry.ContainerPath, entry.ActiveMapRect) ?? "session data not loaded";

	/// <summary>Version groups with more than one shipped file (the last load).</summary>
	public static int VersionGroupCount => _dayTime?.VersionGroupCount ?? 0;
}
