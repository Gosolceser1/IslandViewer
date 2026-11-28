using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Command palette (Ctrl+K / Ctrl+P, Help &gt; Command palette): type to filter every menu command,
/// island and setting (<see cref="Win32Window.PaletteCommands"/>), Up/Down to move, Enter to run,
/// Esc to close. Viewer UI; the rows come from the live menu, which comes from the game data.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Set by <c>--palette &lt;query&gt;</c>: open the palette with this text on the first frame.</summary>
	internal static string? PaletteAtStart;

	private bool _paletteOpen;
	private string _paletteQuery = "";
	private int _paletteIndex;
	private IReadOnlyList<Win32Window.PaletteCommand> _paletteAll = [];
	private List<Win32Window.PaletteCommand> _paletteMatches = [];

	public bool PaletteOpen => _paletteOpen;

	public void OpenPalette(IReadOnlyList<Win32Window.PaletteCommand> commands, string query = "")
	{
		_paletteAll = commands;
		_paletteOpen = true;
		_paletteQuery = query;
		_shortcutsVisible = false;
		FilterPalette();
	}

	public void OnPaletteChar(char c)
	{
		if (!_paletteOpen)
		{
			return;
		}
		if (c == '\b')
		{
			if (_paletteQuery.Length > 0)
			{
				_paletteQuery = _paletteQuery[..^1];
			}
		}
		else if (c >= ' ' && c != 0x7F)
		{
			_paletteQuery += c;
		}
		else
		{
			return;
		}
		FilterPalette();
	}

	/// <summary>Palette keys; true when the key was consumed.</summary>
	private bool HandlePaletteKey(int key)
	{
		switch (key)
		{
			case 0x1B: // Esc
				_paletteOpen = false;
				break;
			case 0x26: // Up
				_paletteIndex = Math.Max(0, _paletteIndex - 1);
				break;
			case 0x28: // Down
				_paletteIndex = Math.Min(Math.Max(0, _paletteMatches.Count - 1), _paletteIndex + 1);
				break;
			case 0x0D: // Enter
				if (_paletteIndex < _paletteMatches.Count)
				{
					int id = _paletteMatches[_paletteIndex].Id;
					_paletteOpen = false;
					Win32Window.PostCommand(id);
				}
				break;
			default:
				// Letters, digits and Backspace arrive as WM_CHAR; swallow their key-downs so typing
				// "v" or "r" does not also toggle v-sync or reset the camera.
				break;
		}
		_logVersion = -1;
		return true;
	}

	/// <summary>Every whitespace-separated term must appear in the path or shortcut (case-insensitive).</summary>
	private void FilterPalette()
	{
		string[] terms = _paletteQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		_paletteMatches = _paletteAll
			.Where(c => terms.All(t => c.Path.Contains(t, StringComparison.OrdinalIgnoreCase) || c.Shortcut.Contains(t, StringComparison.OrdinalIgnoreCase)))
			.ToList();
		_paletteIndex = 0;
		_logVersion = -1;
	}

	private void BuildPaletteOverlay()
	{
		if (_textAtlas == null)
		{
			return;
		}
		int cw = TextAtlas.CellWidth;
		int lh = TextAtlas.CellHeight + 6;
		float width = Math.Min(_width - 32f, 100 * cw + 48f);
		int fit = Math.Max(8, (int)((width - 48f) / cw));
		int rows = Math.Max(1, Math.Min(14, (int)((_height * 0.6f - 4 * lh) / lh)));
		float height = (rows + 4) * lh + 24f;
		float left = MathF.Round((_width - width) / 2f);
		float top = MathF.Round(_height * 0.12f);

		Vector3 bright = new(0.92f, 0.94f, 0.96f);
		Vector3 grey = new(0.66f, 0.66f, 0.66f);
		Vector3 amber = new(1f, 0.725f, 0f);
		List<TextVertex> backdrop = new();
		List<TextVertex> glyphs = new();
		AddQuad(backdrop, left, top, left + width, top + height, 0f, 0f, 0f, 0f, Vector3.Zero);
		float x = left + 24f;
		float y = top + 14f;
		string prompt = "> " + _paletteQuery + "_";
		AddText(glyphs, x, y, 0, prompt, bright, fit);
		string count = $"{_paletteMatches.Count:N0} of {_paletteAll.Count:N0}";
		AddText(glyphs, x, y, Math.Max(prompt.Length + 2, fit - count.Length), count, grey, fit);
		y += lh * 1.5f;

		int first = Math.Clamp(_paletteIndex - rows + 1, 0, Math.Max(0, _paletteMatches.Count - rows));
		if (_paletteMatches.Count == 0)
		{
			AddText(glyphs, x, y, 0, _paletteAll.Count == 0 ? "No menu commands available in this window." : "No command matches. Backspace to widen the search.", grey, fit);
		}
		for (int i = first; i < Math.Min(_paletteMatches.Count, first + rows); i++)
		{
			Win32Window.PaletteCommand command = _paletteMatches[i];
			bool selected = i == _paletteIndex;
			string marker = selected ? "> " : "  ";
			int shortcutColumn = fit - command.Shortcut.Length;
			string path = command.Path.Length > shortcutColumn - 4 ? command.Path[..Math.Max(0, shortcutColumn - 7)] + "..." : command.Path;
			AddText(glyphs, x, y, 0, marker + path, selected ? amber : bright, fit);
			if (command.Shortcut.Length > 0)
			{
				AddText(glyphs, x, y, shortcutColumn, command.Shortcut, grey, fit);
			}
			y += lh;
		}
		y = top + height - lh - 8f;
		AddText(glyphs, x, y, 0, "Up/Down select   Enter run   Esc close", grey, fit);
		WriteOverlay(backdrop, glyphs);
	}
}
