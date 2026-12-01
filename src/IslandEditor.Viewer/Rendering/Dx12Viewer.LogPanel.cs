using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Log panel interaction: severity toggles, code filter, search box, selection, copy, open the run
/// folder, jump to the object a line names, wheel scrolling, and the pop-up log window (L). The panel's
/// rows come from the shared <see cref="LogView"/>; nothing here writes to the log.
/// </summary>
public sealed partial class Dx12Viewer
{
	private bool _swallowSearchChar;

	/// <summary>Set by <c>--log-panel</c>: the panel is open from the first frame (screenshots of it).</summary>
	internal static bool LogPanelAtStart;

	/// <summary>List rows per page for PgUp/PgDn and the wheel.</summary>
	private int LogPage() => Math.Max(1, _logFrame?.Capacity ?? 8);

	/// <summary>Keys the panel owns while it is visible. Returns true when the key was consumed.</summary>
	private bool HandleLogKey(int key)
	{
		bool ctrl = (GetKeyState(0x11) & 0x8000) != 0;
		if (_logPanel.SearchEditing)
		{
			switch (key)
			{
				case 0x08: // Backspace
					_logPanel.Backspace();
					return true;
				case 0x0D: // Enter keeps the search
					_logPanel.EndSearch(clear: false);
					return true;
				case 0x1B: // Esc clears it
					_logPanel.EndSearch(clear: true);
					return true;
				default:
					// F-keys keep working while typing; every other key is text (WM_CHAR) and must not
					// also pan the camera or clear the log.
					return key is not (>= 0x70 and <= 0x87);
			}
		}
		switch (key)
		{
			case 0xBF when (GetKeyState(0x10) & 0x8000) == 0: // '/' (Shift+/ = '?' stays the shortcuts card)
				_logPanel.BeginSearch();
				_swallowSearchChar = true;
				return true;
			case 0x46 when ctrl: // Ctrl+F
				_logPanel.BeginSearch();
				return true;
			case >= 0x31 and <= 0x36 when !ctrl: // 1..6 severity toggles
				_logPanel.ToggleSeverity(key - 0x30);
				return true;
			case 0x75: // F6 code filter: all, RO-, NF-, CLAMP-
				_logPanel.CycleCode();
				return true;
			case 0x76: // F7 load timeline
				_logPanel.CycleMode(LogPanelMode.Timeline);
				return true;
			case 0x78: // F9 engine layers (trace.tsv by layer, every failure)
				_logPanel.CycleMode(LogPanelMode.Layers);
				return true;
			case 0x23: // End
				_logPanel.JumpToLatest();
				return true;
			case 0x24: // Home
				_logPanel.ScrollToTop();
				return true;
			case 0x43 when ctrl: // Ctrl+C copies; plain C still clears
				CopyLogRows();
				return true;
			case 0x41 when ctrl: // Ctrl+A selects the rows on screen
				if (_logFrame is { Rows.Count: > 0 } frame)
				{
					_logPanel.Select(frame.Rows[0].Entry, extend: false);
					_logPanel.Select(frame.Rows[^1].Entry, extend: true);
				}
				return true;
			case 0x4F: // O
				_logPanel.Status = OpenRunFolder();
				return true;
			case 0x77: // F8 dock: floating, left, bottom
				_logDock = (LogDock)(((int)_logDock + 1) % 3);
				_logPanel.Status = $"panel docked {_logDock.ToString().ToLowerInvariant()}";
				return true;
			case 0x4C: // L
				OpenLogWindow();
				return true;
			case 0x1B when _logPanel.SelectionAnchor != null: // Esc drops the selection first
				_logPanel.ClearSelection();
				return true;
		}
		return false;
	}

	/// <summary>WM_CHAR: text for the search box.</summary>
	public void OnChar(char c)
	{
		if (!_logVisible || !_logPanel.SearchEditing)
		{
			return;
		}
		if (_swallowSearchChar && c == '/')
		{
			_swallowSearchChar = false;
			return;
		}
		_swallowSearchChar = false;
		_logPanel.Type(c);
		_logVersion = -1;
	}

	/// <summary>A left click on the panel: toggle chips, "jump to latest", or select a row (Shift extends).</summary>
	private bool OnLogPanelClick(int x, int y)
	{
		int line = LogLineAt(x, y);
		if (line < 0 || _logFrame == null)
		{
			return _logVisible && x >= _logPanelLeft && x <= _logPanelRight && y >= _logPanelTop && y <= _logPanelBottom;
		}
		int column = LogColumnAt(x);
		if (_logPaint?.Track is PanelRect track && x >= track.X0 - 6f * _logPaint.Scale && y >= track.Y0 && y <= track.Y1)
		{
			// Scrollbar: a click above the middle pages up, below pages down (proportional jump).
			float share = (y - track.Y0) / Math.Max(1f, track.Y1 - track.Y0);
			int target = (int)(share * _logFrame.Total) - LogPage() / 2;
			_logPanel.ScrollBy(target - _logFrame.Start, _logFrame.Total, LogPage());
			_logVersion = -1;
			return true;
		}
		(int jumpLine, int from, int to) = _logFrame.JumpButton;
		if (line == jumpLine && column >= from && column < to)
		{
			_logPanel.JumpToLatest();
		}
		else if (line == 1)
		{
			// The severity chips are spans in toggle order.
			List<LogPanelSpan> chips = _logFrame.Lines[1].Spans;
			for (int i = 0; i < chips.Count; i++)
			{
				if (column >= chips[i].Column && column < chips[i].Column + chips[i].Text.Length)
				{
					_logPanel.ToggleSeverity(i + 1);
				}
			}
		}
		else if (_logFrame.Lines[line].Row is int row and >= 0 && row < _logFrame.Rows.Count)
		{
			bool shift = (GetKeyState(0x10) & 0x8000) != 0;
			_logPanel.Select(_logFrame.Rows[row].Entry, shift);
			_logPanel.Status = "";
		}
		_logVersion = -1;
		return true;
	}

	/// <summary>Double click on a row that names an instance or a model file: select it and focus the camera on it.</summary>
	private bool OnLogPanelDoubleClick(int x, int y)
	{
		int line = LogLineAt(x, y);
		if (line < 0 || _logFrame == null)
		{
			return _logVisible && x >= _logPanelLeft && x <= _logPanelRight && y >= _logPanelTop && y <= _logPanelBottom;
		}
		if (_logFrame.Lines[line].Row is not (int row and >= 0) || row >= _logFrame.Rows.Count)
		{
			return true;
		}
		_logPanel.Status = JumpTo(_logFrame.Rows[row]);
		_logVersion = -1;
		return true;
	}

	/// <summary>
	/// The viewer can select prop instances only. A row naming "instance N", or a .cfg/.rdm/.prp path a
	/// loaded model declares, selects that instance (the first one for a model) like a click in the scene.
	/// </summary>
	private string JumpTo(LogViewRow row)
	{
		if (_propScene == null)
		{
			return "no prop scene loaded: nothing to jump to";
		}
		int index = LogView.InstanceIndex(row);
		if (index < 0 || index >= _propScene.Instances.Count)
		{
			index = -1;
			foreach (LogPath path in row.Paths)
			{
				string wanted = path.Full.Replace('\\', '/');
				int file = -1;
				for (int m = 0; m < _propScene.Models.Count && file < 0; m++)
				{
					string declared = _propScene.Models[m].DeclaredPath.Replace('\\', '/');
					if (declared.EndsWith(wanted, StringComparison.OrdinalIgnoreCase) || wanted.EndsWith(declared, StringComparison.OrdinalIgnoreCase))
					{
						file = m;
					}
				}
				if (file >= 0)
				{
					for (int i = 0; i < _propScene.Instances.Count; i++)
					{
						if (_propScene.Instances[i].FileIndex == file)
						{
							index = i;
							break;
						}
					}
				}
				if (index >= 0)
				{
					break;
				}
			}
		}
		if (index < 0)
		{
			return row.Paths.Count > 0 ? $"{row.Paths[0].Short}: no placed instance uses it" : "this line names no instance or model file";
		}
		IslandPropInstance instance = _propScene.Instances[index];
		_camera.Focus(new Vector3(instance.Position.X, instance.Position.Y, instance.Position.Z));
		SelectionChanged?.Invoke(ObjectInspector.DescribeEntries(_propScene, index, path => _textureReader?.Invoke(path) != null, 0f, InspectorDefines(index)));
		return $"jumped to instance {index}";
	}

	private void UpdateLogHover(int x, int y)
	{
		string hover = "";
		int line = LogLineAt(x, y);
		if (line >= 0 && _logFrame != null && _logFrame.Lines[line].Row is int row and >= 0 && row < _logFrame.Rows.Count)
		{
			LogViewRow hit = _logFrame.Rows[row];
			hover = string.Join("  |  ", hit.Paths.Select(p => p.Full).Distinct());
		}
		if (hover != _logHoverPath)
		{
			_logHoverPath = hover;
			_logVersion = -1;
		}
	}

	private void CopyLogRows()
	{
		if (_logFrame == null)
		{
			return;
		}
		List<LogViewRow> rows = _logPanel.Selected(_logFrame.Rows);
		if (rows.Count == 0)
		{
			rows = _logFrame.Rows;
		}
		_logPanel.Status = LogClipboard.SetText(LogView.CopyText(rows))
			? $"copied {rows.Count} row(s)"
			: "the clipboard is in use by another program";
	}

	/// <summary>Opens the run folder (events.jsonl, report.md, summary.json) in Explorer.</summary>
	internal static string OpenRunFolder()
	{
		string? folder = Log.RunDirectory ?? (DebugLog.LogFilePath is { Length: > 0 } file ? Path.GetDirectoryName(file) : null);
		if (folder == null || !Directory.Exists(folder))
		{
			return "no run folder in this run (--no-event-log, or the sink failed)";
		}
		try
		{
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
			return $"opened {folder}";
		}
		catch (System.ComponentModel.Win32Exception exception)
		{
			return $"could not open {folder}: {exception.Message}";
		}
	}

	/// <summary>L: the detached log window with the same rows, filters and search.</summary>
	private void OpenLogWindow()
	{
		_logWindow ??= new LogWindowHost();
		_logWindow.Show();
	}

	[DllImport("user32.dll")]
	private static extern short GetKeyState(int key);
}
