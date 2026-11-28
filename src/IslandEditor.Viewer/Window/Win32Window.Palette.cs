using System.Runtime.InteropServices;
using System.Text;

namespace IslandEditor.Viewer;

/// <summary>
/// Command palette source: every enabled item of the live menu bar, read back from the HMENU tree.
/// The menu already lists every command, every shipped island (File &gt; Open Island, from the
/// .a7minfo index) and every setting, so the palette has no list of its own to drift.
/// </summary>
public static partial class Win32Window
{
	private static nint _menuRoot;

	/// <summary>One palette row: the menu path, its shortcut text, and the WM_COMMAND id it posts.</summary>
	public readonly record struct PaletteCommand(string Path, string Shortcut, int Id);

	/// <summary>
	/// Walks the menu bar (or, headless, a detached copy built by the same code) and returns every
	/// enabled command. Greyed items are left out: they are visible in the menu with their reason.
	/// </summary>
	public static IReadOnlyList<PaletteCommand> PaletteCommands()
	{
		nint root = _hwnd != nint.Zero ? GetMenu(_hwnd) : nint.Zero;
		if (root == nint.Zero)
		{
			if (_menuRoot == nint.Zero)
			{
				BuildMenu(nint.Zero);
			}
			root = _menuRoot;
		}
		List<PaletteCommand> commands = new();
		Walk(root, "", commands);
		return commands;
	}

	/// <summary>Posts a palette choice exactly as a menu click would.</summary>
	public static void PostCommand(int id)
	{
		if (_hwnd != nint.Zero)
		{
			PostMessage(_hwnd, WmCommand, id, 0);
		}
	}

	private static void Walk(nint menu, string prefix, List<PaletteCommand> into)
	{
		int count = GetMenuItemCount(menu);
		StringBuilder text = new(256);
		for (int i = 0; i < count; i++)
		{
			nint sub = GetSubMenu(menu, i);
			uint state = GetMenuState(menu, (uint)i, MfByPosition);
			// For a popup the high byte of the state is its item count, not flags (GetMenuState docs).
			if (sub != nint.Zero)
			{
				state &= 0xFF;
			}
			if ((state & (MfSeparator | MfGrayed | MfDisabledFlag)) != 0)
			{
				continue;
			}
			text.Clear();
			GetMenuStringW(menu, (uint)i, text, text.Capacity, MfByPosition);
			string raw = text.ToString();
			int tab = raw.IndexOf('	');
			string label = (tab >= 0 ? raw[..tab] : raw).Replace("&&", "", StringComparison.Ordinal).Replace("&", "", StringComparison.Ordinal).Replace("", "&", StringComparison.Ordinal).Trim();
			string shortcut = tab >= 0 ? raw[(tab + 1)..].Trim() : "";
			string path = prefix.Length == 0 ? label : $"{prefix} > {label}";
			if (sub != nint.Zero)
			{
				// A submenu label's trailing "(count)" is menu decoration, not part of the path.
				string group = System.Text.RegularExpressions.Regex.Replace(label, @"\s*\(\d+\)$", "");
				Walk(sub, prefix.Length == 0 ? group : $"{prefix} > {group}", into);
				continue;
			}
			int id = (int)GetMenuItemID(menu, i);
			if (id > 0 && id != IdPalette)
			{
				into.Add(new PaletteCommand(path, shortcut, id));
			}
		}
	}

	private const uint MfByPosition = 0x400;
	private const uint MfDisabledFlag = 0x2;

	[DllImport("user32.dll")]
	private static extern nint GetMenu(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int GetMenuItemCount(nint menu);

	[DllImport("user32.dll")]
	private static extern nint GetSubMenu(nint menu, int position);

	[DllImport("user32.dll")]
	private static extern uint GetMenuItemID(nint menu, int position);

	[DllImport("user32.dll")]
	private static extern uint GetMenuState(nint menu, uint id, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetMenuStringW(nint menu, uint id, StringBuilder text, int max, uint flags);

	[DllImport("user32.dll")]
	private static extern short GetKeyState(int key);
}
