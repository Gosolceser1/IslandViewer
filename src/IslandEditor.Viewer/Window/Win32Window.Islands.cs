namespace IslandEditor.Viewer;

/// <summary>File &gt; Open Island: the shipped island catalog, its menu and the relaunch that opens one.</summary>
public static partial class Win32Window
{
	private static IReadOnlyList<IslandEditor.Sequence.IslandCatalog.Entry> _islands = Array.Empty<IslandEditor.Sequence.IslandCatalog.Entry>();
	private static string _currentIsland = "";
	private static string _currentIslandGroup = "";
	private static string _currentIslandRole = "";
	private static string _currentIslandRegion = "";

	/// <summary>The island this viewer opened (title and status bar).</summary>
	public static string CurrentIsland => _currentIsland;

	/// <summary>The engine group of <see cref="CurrentIsland"/> (<c>Moderate · Large · Normal;Starter</c>, <c>Colony01 · template campaign_chapter03_colony01.a7t</c>), or empty.</summary>
	public static string CurrentIslandGroup => _currentIslandGroup;

	/// <summary>The shipped <c>.a7tinfo</c> role label of <see cref="CurrentIsland"/> (e.g. <c>Campaign_SA_IzabelBurntIsland</c>), or empty.</summary>
	public static string CurrentIslandRole => _currentIslandRole;

	/// <summary>
	/// Title / status-bar tag: the engine group, plus the region only when the group does not already start with it
	/// (pool and template groups carry the region first).
	/// </summary>
	public static string IslandTag =>
		_currentIslandRegion.Length > 0 && !_currentIslandGroup.StartsWith(_currentIslandRegion, StringComparison.Ordinal)
			? string.Join(" · ", new[] { _currentIslandGroup, _currentIslandRegion }.Where(part => part.Length > 0))
			: _currentIslandGroup;

	/// <summary>The shipped region key of <see cref="CurrentIsland"/> (<c>Arctic</c>, <c>Enbesa</c>, ...), or empty.</summary>
	public static string CurrentIslandRegion => _currentIslandRegion;

	/// <summary>The shipped island index for File &gt; Open Island; set before the window is created.</summary>
	public static void SetIslandCatalog(IReadOnlyList<IslandEditor.Sequence.IslandCatalog.Entry> entries, string current)
	{
		// The _benchmark fixture is not a session island (same rule as --list-islands).
		_islands = entries.Where(e => !e.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase)).ToArray();
		_currentIsland = current;
		IslandEditor.Sequence.IslandCatalog.Entry? chosen = entries.FirstOrDefault(entry => string.Equals(entry.Name, current, StringComparison.OrdinalIgnoreCase));
		_currentIslandGroup = chosen is { } ? IslandRoleIndex.Group(chosen) : "";
		_currentIslandRole = chosen is { } ? IslandRoleIndex.Text(chosen) : "";
		_currentIslandRegion = chosen is { } ? IslandRoleIndex.Region(chosen) : "";
	}

	/// <summary>The engine's group of an island (region · size class · type, or region · template), the same as the picker.</summary>
	private static string IslandGroup(IslandEditor.Sequence.IslandCatalog.Entry entry) => IslandRoleIndex.Group(entry);

	/// <summary>
	/// File &gt; Open Island: every shipped island, grouped by its data folder; a group with more than
	/// 40 islands is split by world size so no submenu runs off the screen (viewer UI rule).
	/// </summary>
	private static nint BuildIslandMenu()
	{
		nint root = CreatePopupMenu();
		if (_islands.Count == 0)
		{
			AppendMenuW(root, MfString | MfGrayed, 0, "(island index not loaded)");
			return root;
		}
		var indexed = _islands.Select((e, i) => (Entry: e, Index: i));
		foreach (var group in indexed.GroupBy(x => IslandGroup(x.Entry)).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
		{
			nint groupMenu = CreatePopupMenu();
			var items = group.OrderBy(x => x.Entry.Name, StringComparer.OrdinalIgnoreCase).ToList();
			if (items.Count > 40)
			{
				foreach (var size in items.GroupBy(x => x.Entry.MapSizeX).OrderBy(s => s.Key))
				{
					nint sizeMenu = CreatePopupMenu();
					foreach (var x in size)
					{
						AppendIsland(sizeMenu, x.Entry, x.Index);
					}
					AppendMenuPopup(groupMenu, MfPopup, sizeMenu, $"{size.Key} WS  ({size.Count()})");
				}
			}
			else
			{
				foreach (var x in items)
				{
					AppendIsland(groupMenu, x.Entry, x.Index);
				}
			}
			AppendMenuPopup(root, MfPopup, groupMenu, $"{group.Key}  ({items.Count})");
		}
		return root;
	}

	/// <summary>
	/// File &gt; Island versions: the shipped files the <c>RandomIsland</c> assets link to the open island through
	/// <c>IslandBaseName</c> (base and river versions), each with its own <c>AllowedGameType</c> / <c>IslandDifficulty</c>.
	/// Picking one opens it in place. An island no asset links (every campaign island) shows why the list is empty.
	/// </summary>
	private static (nint Menu, int Count) BuildVersionMenu()
	{
		nint root = CreatePopupMenu();
		IslandEditor.Sequence.IslandCatalog.Entry? current = _islands.FirstOrDefault(entry => string.Equals(entry.Name, _currentIsland, StringComparison.OrdinalIgnoreCase));
		IReadOnlyList<SessionDayTime.IslandVersion> versions = current is { } ? IslandRoleIndex.Versions(current) : [];
		if (versions.Count == 0)
		{
			AppendMenuW(root, MfString | MfGrayed, 0, current == null
				? "(no island open)"
				: "(no RandomIsland asset links this island to another file - one shipped version)");
			return (root, 0);
		}
		foreach (SessionDayTime.IslandVersion version in versions)
		{
			int index = -1;
			for (int i = 0; i < _islands.Count; i++)
			{
				if (string.Equals(_islands[i].ContainerPath.Replace('\\', '/'), version.Path, StringComparison.OrdinalIgnoreCase))
				{
					index = i;
					break;
				}
			}
			string text = $"{version.AssetName}   ({version.Path[(version.Path.LastIndexOf('/') + 1)..]})";
			if (version.BaseName is { } baseName && !string.Equals(baseName, version.AssetName, StringComparison.OrdinalIgnoreCase))
			{
				text += $"   [version of {baseName}]";
			}
			if (version.AllowedGameType is { } gameType)
			{
				text += $"   [AllowedGameType {gameType}]";
			}
			if (version.Difficulty is { } difficulty)
			{
				text += $"   [IslandDifficulty {difficulty}]";
			}
			bool open = current != null && index >= 0 && ReferenceEquals(_islands[index], current);
			AppendMenuW(root, index < 0 ? MfString | MfGrayed : MfString | (open ? MfChecked : 0), index < 0 ? 0 : IdIslandBase + index,
				index < 0 ? text + "   (no .a7minfo record in the index)" : text);
		}
		return (root, versions.Count);
	}

	private static void AppendIsland(nint menu, IslandEditor.Sequence.IslandCatalog.Entry entry, int index)
	{
		bool current = string.Equals(entry.Name, _currentIsland, StringComparison.OrdinalIgnoreCase);
		string role = IslandRoleIndex.Text(entry);
		string region = IslandRoleIndex.Region(entry);
		string text = $"{entry.Name}   {entry.MapSizeX}x{entry.MapSizeY} WS";
		if (region.Length > 0)
		{
			text += $"   [{region}]";
		}
		if (role.Length > 0)
		{
			text += $"   [{role}]";
		}
		int versions = IslandRoleIndex.Versions(entry).Count;
		if (versions > 1)
		{
			text += $"   [{versions} versions]";
		}
		AppendMenuW(menu, MfString | (current ? MfChecked : 0), IdIslandBase + index, text);
	}

	/// <summary>
	/// Opens another island in place: the island is recorded as pending and the render loop is ended with WM_QUIT (the
	/// window is kept). The caller (Program) resolves it on the same archives and ViewerApp runs it in the same window
	/// with a new Dx12Viewer, whose new device gives the island a clean D3D12 state - the reason the old code started a
	/// new process (driver reset on in-place teardown, 2026-11-07) - without restarting the app.
	/// </summary>
	private static void OpenIsland(int index)
	{
		var entry = _islands[index];
		if (string.Equals(entry.Name, _currentIsland, StringComparison.OrdinalIgnoreCase))
		{
			Console.WriteLine($"island   {entry.Name} is already open");
			return;
		}
		_pendingIsland = entry.Name;
		Console.WriteLine($"island   opening {entry.Name} ({entry.MapSizeX}x{entry.MapSizeY} WS, {entry.InfoPath}) in place; this island's renderer closes");
		PostQuitMessage(0);
	}

	private static string? _pendingIsland;

	/// <summary>
	/// Options &gt; Island stage: sets the stage and reopens the current island in this window, so the placements
	/// resolve again with the new stage (IslandAssetIndex.Resolve reads IslandStage.Current).
	/// </summary>
	private static void SetIslandStage(IslandEditor.Sequence.IslandStageKind kind)
	{
		if (kind == IslandEditor.Sequence.IslandStage.Current)
		{
			return;
		}
		IslandEditor.Sequence.IslandStage.Current = kind;
		RefreshMenuChecks();
		if (string.IsNullOrEmpty(_currentIsland))
		{
			Console.WriteLine($"island   stage '{IslandEditor.Sequence.IslandStage.CurrentLabel}' set; it applies to the next island opened");
			return;
		}
		_pendingIsland = _currentIsland;
		Console.WriteLine($"island   stage '{IslandEditor.Sequence.IslandStage.CurrentLabel}': reopening {_currentIsland} in place");
		PostQuitMessage(0);
	}

	/// <summary>The island File > Open Island asked for (consumed once), or null when the window was closed instead.</summary>
	public static string? TakePendingIsland()
	{
		string? next = _pendingIsland;
		_pendingIsland = null;
		return next;
	}

	/// <summary>True while a switch is pending: ViewerApp keeps the window for the next island instead of destroying it.</summary>
	public static bool SwitchPending => _pendingIsland != null;
}
