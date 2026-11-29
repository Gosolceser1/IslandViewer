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

	/// <summary>The shipped group of <see cref="CurrentIsland"/> (<c>dlc03/colony03</c>, <c>data/campaign/chapter03</c>), or empty.</summary>
	public static string CurrentIslandGroup => _currentIslandGroup;

	/// <summary>The shipped <c>.a7tinfo</c> role label of <see cref="CurrentIsland"/> (e.g. <c>Campaign_SA_IzabelBurntIsland</c>), or empty.</summary>
	public static string CurrentIslandRole => _currentIslandRole;

	/// <summary>The shipped region key of <see cref="CurrentIsland"/> (<c>Arctic</c>, <c>Enbesa</c>, ...), or empty.</summary>
	public static string CurrentIslandRegion => _currentIslandRegion;

	/// <summary>The shipped island index for File &gt; Open Island; set before the window is created.</summary>
	public static void SetIslandCatalog(IReadOnlyList<IslandEditor.Sequence.IslandCatalog.Entry> entries, string current)
	{
		// The _benchmark fixture is not a session island (same rule as --list-islands).
		_islands = entries.Where(e => !e.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase)).ToArray();
		_currentIsland = current;
		IslandEditor.Sequence.IslandCatalog.Entry? chosen = entries.FirstOrDefault(entry => string.Equals(entry.Name, current, StringComparison.OrdinalIgnoreCase));
		_currentIslandGroup = chosen is { } ? IslandEditor.Sequence.IslandCatalog.GroupOf(chosen) : "";
		_currentIslandRole = chosen is { } ? IslandRoleIndex.Text(chosen) : "";
		_currentIslandRegion = chosen is { } ? IslandRoleIndex.Region(chosen) : "";
	}

	/// <summary>The shipped data folder and session that group an island (the same rule the picker uses).</summary>
	private static string IslandGroup(IslandEditor.Sequence.IslandCatalog.Entry entry) => IslandEditor.Sequence.IslandCatalog.GroupOf(entry);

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
		AppendMenuW(menu, MfString | (current ? MfChecked : 0), IdIslandBase + index, text);
	}

	/// <summary>
	/// Opens another island by starting a fresh viewer with the same options and closing this one. A new
	/// process gives the new island a clean D3D12 device: tearing the scene down in place is exactly the
	/// resource-lifetime work that caused a GPU driver reset on resize (2026-11-07).
	/// </summary>
	private static void OpenIsland(int index)
	{
		var entry = _islands[index];
		if (string.Equals(entry.Name, _currentIsland, StringComparison.OrdinalIgnoreCase))
		{
			Console.WriteLine($"island   {entry.Name} is already open");
			return;
		}
		string[] argv = Environment.GetCommandLineArgs();
		string host = Environment.ProcessPath ?? argv[0];
		var psi = new System.Diagnostics.ProcessStartInfo(host) { UseShellExecute = false };
		if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
		{
			psi.ArgumentList.Add(argv[0]); // the viewer .dll
		}
		bool replaced = false;
		for (int i = 1; i < argv.Length; i++)
		{
			if (argv[i].Equals("--island", StringComparison.OrdinalIgnoreCase) && i + 1 < argv.Length)
			{
				psi.ArgumentList.Add("--island");
				psi.ArgumentList.Add(entry.Name);
				i++;
				replaced = true;
				continue;
			}
			psi.ArgumentList.Add(argv[i]);
		}
		if (!replaced)
		{
			psi.ArgumentList.Add("--island");
			psi.ArgumentList.Add(entry.Name);
		}
		try
		{
			System.Diagnostics.Process.Start(psi);
			Console.WriteLine($"island   opening {entry.Name} ({entry.MapSizeX}x{entry.MapSizeY} WS, {entry.InfoPath}) in a new viewer; this one closes");
			PostMessage(_hwnd, WmClose, nint.Zero, nint.Zero); // after this command returns
		}
		catch (Exception exc) when (exc is System.ComponentModel.Win32Exception or InvalidOperationException)
		{
			Console.WriteLine($"NOT FOUND  could not start a viewer for {entry.Name}: {exc.Message}");
		}
	}
}
