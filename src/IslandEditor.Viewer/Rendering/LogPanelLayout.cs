using System.Globalization;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>What the in-scene log panel shows instead of single lines.</summary>
public enum LogPanelMode
{
	Lines,
	Grouped,
	Timeline,
	Layers,
}

/// <summary>
/// Interaction state of the in-scene log panel (F1). Pure: the keys and the mouse in
/// <c>Dx12Viewer.Input.cs</c> call these, the layout reads them, and the tests drive them directly.
/// </summary>
public sealed class LogPanelState
{
	public LogViewFilter Filter { get; } = new() { Severities = LogSeverityMask.Failures };

	public LogPanelMode Mode { get; set; } = LogPanelMode.Lines;

	/// <summary>Following the tail. Scrolling up stops it; reaching the end or End/"jump to latest" resumes it.</summary>
	public bool Follow { get; private set; } = true;

	/// <summary>First visible row when not following.</summary>
	public int First { get; private set; }

	/// <summary>Typing goes to the search box (opened with / or Ctrl+F, closed with Enter or Esc).</summary>
	public bool SearchEditing { get; private set; }

	/// <summary>Selected rows, by entry, so a selection survives new lines arriving.</summary>
	public LogEntry? SelectionAnchor { get; private set; }

	public LogEntry? SelectionEnd { get; private set; }

	/// <summary>A short status shown in the footer after an action (copied, folder opened, ...).</summary>
	public string Status { get; set; } = "";

	/// <summary>F2: all lines or failures only (errors, not found, warnings, omissions).</summary>
	public bool FailuresOnly => (Filter.Severities & ~LogSeverityMask.Failures) == 0;

	public void ToggleFailuresOnly()
	{
		Filter.Severities = FailuresOnly ? LogSeverityMask.All : LogSeverityMask.Failures;
		ResetScroll();
	}

	/// <summary>Keys 1..6 toggle errors, not found, warnings, omissions, pass, info.</summary>
	public void ToggleSeverity(int oneBased)
	{
		if (oneBased < 1 || oneBased > Enum.GetValues<LogSeverity>().Length)
		{
			return;
		}
		Filter.Toggle((LogSeverity)(oneBased - 1));
		ResetScroll();
	}

	public void CycleCode()
	{
		Filter.Code = LogViewFilter.NextCode(Filter.Code);
		ResetScroll();
	}

	public void CycleMode(LogPanelMode mode)
	{
		Mode = Mode == mode ? LogPanelMode.Lines : mode;
		First = 0;
	}

	public void BeginSearch() => SearchEditing = true;

	public void Type(char c)
	{
		if (!SearchEditing || char.IsControl(c))
		{
			return;
		}
		Filter.Search += c;
		ResetScroll();
	}

	public void Backspace()
	{
		if (SearchEditing && Filter.Search.Length > 0)
		{
			Filter.Search = Filter.Search[..^1];
			ResetScroll();
		}
	}

	/// <summary>Enter keeps the search, Esc clears it; both close the box.</summary>
	public void EndSearch(bool clear)
	{
		SearchEditing = false;
		if (clear && Filter.Search.Length > 0)
		{
			Filter.Search = "";
			ResetScroll();
		}
	}

	/// <summary>Scrolls by rows; negative is up (older). Scrolling up stops following.</summary>
	public void ScrollBy(int delta, int total, int capacity)
	{
		int tail = Math.Max(0, total - capacity);
		int from = Follow ? tail : First;
		int to = Math.Clamp(from + delta, 0, tail);
		if (delta >= 0 && to >= tail)
		{
			JumpToLatest();
			return;
		}
		Follow = false;
		First = to;
	}

	public void ScrollToTop()
	{
		Follow = false;
		First = 0;
	}

	public void JumpToLatest()
	{
		Follow = true;
		First = 0;
	}

	/// <summary>The first row shown for <paramref name="total"/> rows and room for <paramref name="capacity"/>.</summary>
	public int Start(int total, int capacity) =>
		Follow ? Math.Max(0, total - capacity) : LogView.ClampScroll(First, total, capacity);

	public void Select(LogEntry entry, bool extend)
	{
		if (!extend || SelectionAnchor == null)
		{
			SelectionAnchor = entry;
		}
		SelectionEnd = entry;
	}

	public void ClearSelection()
	{
		SelectionAnchor = null;
		SelectionEnd = null;
	}

	/// <summary>The selected rows among <paramref name="rows"/>, in order; empty when nothing is selected.</summary>
	public List<LogViewRow> Selected(IReadOnlyList<LogViewRow> rows)
	{
		int a = -1;
		int b = -1;
		for (int i = 0; i < rows.Count; i++)
		{
			if (ReferenceEquals(rows[i].Entry, SelectionAnchor))
			{
				a = i;
			}
			if (ReferenceEquals(rows[i].Entry, SelectionEnd))
			{
				b = i;
			}
		}
		if (a < 0 && b < 0)
		{
			return [];
		}
		if (a < 0)
		{
			a = b;
		}
		if (b < 0)
		{
			b = a;
		}
		return rows.Skip(Math.Min(a, b)).Take(Math.Abs(b - a) + 1).ToList();
	}

	private void ResetScroll()
	{
		Follow = true;
		First = 0;
	}
}

/// <summary>One coloured run of text on a panel line.</summary>
public readonly record struct LogPanelSpan(int Column, string Text, uint Rgb);

/// <summary>One panel line: spans, and the row it belongs to (-1 for chrome).</summary>
public sealed class LogPanelLine
{
	public List<LogPanelSpan> Spans { get; } = [];

	public int Row { get; init; } = -1;

	/// <summary>A selected row's line: the painter highlights it.</summary>
	public bool Selected { get; init; }

	/// <summary>Starts a new section: the painter leaves a gap above it.</summary>
	public bool Section { get; init; }

	public LogPanelLine Add(int column, string text, uint rgb)
	{
		Spans.Add(new LogPanelSpan(column, text, rgb));
		return this;
	}

	public string Text
	{
		get
		{
			char[] buffer = new char[Spans.Count == 0 ? 0 : Spans.Max(s => s.Column + s.Text.Length)];
			Array.Fill(buffer, ' ');
			foreach (LogPanelSpan span in Spans)
			{
				span.Text.CopyTo(0, buffer, span.Column, span.Text.Length);
			}
			return new string(buffer);
		}
	}
}

/// <summary>Live figures the panel prints in its header; the viewer fills them every rebuild.</summary>
public sealed record LogPanelInfo(
	string Session,
	bool Paused,
	string Stats,
	string LogFile,
	IReadOnlyList<(string Text, bool Attention)> Grouped,
	IReadOnlyList<LogSubsystemCount> Subsystems,
	IReadOnlyList<LogTimelineRow> Timeline,
	string HoverPath,
	IReadOnlyList<TraceLayerRow>? Layers = null,
	IReadOnlyList<TraceFailure>? Failures = null);

/// <summary>The panel for one frame: its lines, the rows on screen, and where the "jump to latest" button is.</summary>
public sealed class LogPanelFrame
{
	public List<LogPanelLine> Lines { get; } = [];

	public List<LogViewRow> Rows { get; set; } = [];

	/// <summary>Rows after filtering, before scrolling.</summary>
	public int Total { get; set; }

	/// <summary>Line, first and last column of the "jump to latest" button; Line -1 when not shown.</summary>
	public (int Line, int From, int To) JumpButton { get; set; } = (-1, 0, 0);

	/// <summary>First row on screen (for the scrollbar).</summary>
	public int Start { get; set; }

	/// <summary>How many rows the list area can show (for PgUp/PgDn and the wheel).</summary>
	public int Capacity { get; set; }
}

/// <summary>
/// Lays out the in-scene log panel as coloured text spans on a character grid: header with severity
/// toggles and counts, filter line with the search box, subsystem summary, a column header, the rows
/// (time, icon, severity, module, code, message, wrapped with a hanging indent), footer and help.
/// Pure: <c>Dx12Viewer.Overlay.cs</c> turns the spans into glyph quads.
/// </summary>
public static class LogPanelLayout
{
	private const int TimeWidth = 8;
	private const int ModuleWidth = 5;

	/// <summary>One dim line; <c>?</c> opens the full shortcuts card.</summary>
	/// <summary>One dim line; <c>?</c> opens the full shortcuts card.</summary>
	public const string Help =
		"? all shortcuts   F1 hide  F2 failures/all  1-6 severities  F3 module  F6 code  F5 grouped  F7 timeline  F9 engine layers  F8 dock  " +
		"/ search  wheel/PgUp/PgDn  End latest  Ctrl+C copy  O run folder  L window  Space pause  C clear";

	/// <summary>Chrome lines around the list: title, toggles, filter, summary, column header / footer, hover, help.</summary>
	public const int ChromeLines = 8;

	public static LogPanelFrame Build(LogPanelState state, IReadOnlyList<LogEntry> entries, LogPanelInfo info, int columns, int lineCapacity)
	{
		columns = Math.Max(40, columns);
		LogPanelFrame frame = new();
		LogCounts counts = LogView.Count(entries);

		string title = $"ENGINE LOG  session {info.Session}";
		LogPanelLine head = new LogPanelLine().Add(0, title, LogView.TextPrimary);
		int col = title.Length + 2;
		if (info.Paused)
		{
			head.Add(col, "[PAUSED]", LogView.Rgb(LogSeverity.Warning));
			col += 10;
		}
		head.Add(col, state.Follow ? "following" : "held", state.Follow ? LogView.Rgb(LogSeverity.Pass) : LogView.Rgb(LogSeverity.Warning));
		col += 11;
		head.Add(col, Fit(info.Stats, columns - col), LogView.TextTertiary);
		frame.Lines.Add(head);

		// Severity toggles with counts: on = palette colour, off = tertiary with the count bracketed.
		// A narrow panel drops the names and keeps key, icon and count.
		LogPanelLine toggles = Toggles(state, counts, compact: false);
		if (toggles.Text.Length > columns)
		{
			toggles = Toggles(state, counts, compact: true);
		}
		frame.Lines.Add(toggles);

		string module = state.Filter.Module is LogModule m ? DebugLog.ModuleName(m) : "all";
		string code = state.Filter.Code.Length > 0 ? state.Filter.Code + "*" : "all";
		LogPanelLine filter = new LogPanelLine()
			.Add(0, $"module {module}", LogView.TextSecondary)
			.Add(14, $"code {code}", state.Filter.Code.Length > 0 ? LogView.Accent : LogView.TextSecondary)
			.Add(30, "search ", LogView.TextSecondary);
		string box = state.SearchEditing ? $"[{state.Filter.Search}_]" : state.Filter.Search.Length > 0 ? $"[{state.Filter.Search}]" : "[ / to search ]";
		filter.Add(37, box, state.SearchEditing || state.Filter.Search.Length > 0 ? LogView.Accent : LogView.TextTertiary);
		string mode = $"view {state.Mode.ToString().ToLowerInvariant()}";
		filter.Add(Math.Max(37 + box.Length + 3, columns - mode.Length), mode, LogView.TextSecondary);
		frame.Lines.Add(filter);

		frame.Lines.Add(new LogPanelLine().Add(0, Fit(LogView.SummaryLine(info.Subsystems), columns),
			info.Subsystems.Any(s => s.Attention > 0) ? LogView.Rgb(LogSeverity.Error) : LogView.TextSecondary));

		int listCapacity = Math.Max(1, lineCapacity - ChromeLines);
		switch (state.Mode)
		{
			case LogPanelMode.Grouped:
				BuildGrouped(frame, state, info, columns, listCapacity);
				break;
			case LogPanelMode.Timeline:
				BuildTimeline(frame, state, info, columns, listCapacity);
				break;
			case LogPanelMode.Layers:
				BuildLayers(frame, state, info, columns, listCapacity);
				break;
			default:
				BuildRows(frame, state, entries, columns, listCapacity);
				break;
		}

		frame.Lines.Add(new LogPanelLine { Section = state.Mode != LogPanelMode.Lines }.Add(0, Fit(info.HoverPath.Length > 0 ? "path: " + info.HoverPath : info.LogFile, columns), LogView.TextTertiary));
		frame.Lines.Add(new LogPanelLine().Add(0, Fit(Help, columns), LogView.TextTertiary));
		return frame;
	}

	private static LogPanelLine Toggles(LogPanelState state, LogCounts counts, bool compact)
	{
		LogPanelLine toggles = new();
		int col = 0;
		LogSeverity[] order = Enum.GetValues<LogSeverity>();
		for (int i = 0; i < order.Length; i++)
		{
			LogSeverity s = order[i];
			bool on = state.Filter.Shows(s);
			string count = counts[s].ToString("N0", CultureInfo.InvariantCulture);
			string text = compact
				? $"[{i + 1}]{LogView.IconAscii(s)} {count}{(on ? "" : " off")}"
				: $"[{i + 1}] {LogView.IconAscii(s)} {LogView.Name(s)} {count}{(on ? "" : " (hidden)")}";
			toggles.Add(col, text, on ? LogView.Rgb(s) : LogView.TextTertiary);
			col += text.Length + (compact ? 2 : 3);
		}
		return toggles;
	}

	private static void BuildRows(LogPanelFrame frame, LogPanelState state, IReadOnlyList<LogEntry> entries, int columns, int capacity)
	{
		int codeWidth = Math.Clamp(columns / 5, 8, 24);
		int message = TimeWidth + 1 + 1 + 1 + 4 + 2 + ModuleWidth + 1 + codeWidth + 1;
		frame.Lines.Add(new LogPanelLine { Section = true }
			.Add(1, "time", LogView.TextTertiary)
			.Add(1 + TimeWidth + 1, "sev", LogView.TextTertiary)
			.Add(1 + TimeWidth + 8, "mod", LogView.TextTertiary)
			.Add(1 + TimeWidth + 8 + ModuleWidth + 1, "code", LogView.TextTertiary)
			.Add(1 + message, "message", LogView.TextTertiary));

		List<LogViewRow> rows = LogView.Build(entries, state.Filter);
		frame.Total = rows.Count;
		List<LogViewRow> selected = state.Selected(rows);
		int width = Math.Max(10, columns - 1 - message);

		// Wrapped rows take several lines, so the start is found by line budget, not by row count.
		List<List<string>> wrapped = [];
		int start = state.Start(rows.Count, capacity);
		if (state.Follow)
		{
			int used = 0;
			start = rows.Count;
			while (start > 0)
			{
				int need = LogView.Wrap(Message(rows[start - 1]), width).Count;
				if (used + need > capacity && used > 0)
				{
					break;
				}
				used += need;
				start--;
			}
		}
		int lines = 0;
		frame.Capacity = capacity;
		for (int i = start; i < rows.Count && lines < capacity; i++)
		{
			LogViewRow row = rows[i];
			IReadOnlyList<string> parts = LogView.Wrap(Message(row), width);
			uint colour = LogView.Rgb(row.Severity);
			bool isSelected = selected.Contains(row);
			frame.Rows.Add(row);
			int rowIndex = frame.Rows.Count - 1;
			for (int p = 0; p < parts.Count && lines < capacity; p++, lines++)
			{
				LogPanelLine line = new() { Row = rowIndex, Selected = isSelected };
				if (p == 0)
				{
					line.Add(1, row.TimeText, LogView.TextTertiary)
						.Add(1 + TimeWidth + 1, $"{LogView.IconAscii(row.Severity)} {LogView.Label(row.Severity)}", colour)
						.Add(1 + TimeWidth + 8, DebugLog.ModuleName(row.Module), LogView.TextSecondary)
						.Add(1 + TimeWidth + 8 + ModuleWidth + 1, Fit(row.Code, codeWidth), LogView.Accent);
				}
				line.Add(1 + message, parts[p], isSelected ? LogView.TextPrimary : colour);
				frame.Lines.Add(line);
			}
		}
		if (rows.Count == 0)
		{
			frame.Lines.Add(new LogPanelLine().Add(1, state.FailuresOnly && state.Filter.Search.Length == 0 && state.Filter.Code.Length == 0
				? "no engine failures recorded" : "no lines match the filter", LogView.Rgb(LogSeverity.Pass)));
		}

		LogPanelLine footer = new() { Section = true };
		frame.Start = start;
		int shown = frame.Rows.Count;
		int collapsed = rows.Sum(r => r.Count);
		string range = rows.Count == 0 ? "0 rows" : $"rows {start + 1}-{start + shown} of {rows.Count}";
		if (collapsed > rows.Count)
		{
			range += $"  ({collapsed:N0} lines, repeats collapsed as xN)";
		}
		footer.Add(0, range, LogView.TextSecondary);
		int c = range.Length + 3;
		if (!state.Follow)
		{
			const string jump = "[ jump to latest (End) ]";
			footer.Add(c, jump, LogView.Accent);
			frame.JumpButton = (frame.Lines.Count, c, c + jump.Length);
			c += jump.Length + 3;
		}
		if (state.Status.Length > 0)
		{
			footer.Add(c, Fit(state.Status, Math.Max(0, columns - c)), LogView.Rgb(LogSeverity.Pass));
		}
		frame.Lines.Add(footer);
	}

	private static string Message(LogViewRow row) => row.Count > 1 ? $"{row.Message}  x{row.Count}" : row.Message;

	private static void BuildGrouped(LogPanelFrame frame, LogPanelState state, LogPanelInfo info, int columns, int capacity)
	{
		frame.Lines.Add(new LogPanelLine().Add(0, info.Grouped.Count == 0 ? "no warnings recorded" : "grouped by subsystem  (! = needs attention; the rest are known omissions)", LogView.TextTertiary));
		frame.Total = info.Grouped.Count;
		frame.Capacity = capacity;
		int first = state.Start(info.Grouped.Count, capacity);
		for (int i = first; i < info.Grouped.Count && i < first + capacity; i++)
		{
			(string text, bool attention) = info.Grouped[i];
			frame.Lines.Add(new LogPanelLine().Add(1, Fit(text, columns - 1), attention ? LogView.Rgb(LogSeverity.Error) : LogView.Rgb(LogSeverity.Omission)));
		}
		frame.Lines.Add(new LogPanelLine().Add(0, $"rows {Math.Min(first + 1, info.Grouped.Count)}-{Math.Min(info.Grouped.Count, first + capacity)} of {info.Grouped.Count}", LogView.TextSecondary));
	}

	private static void BuildTimeline(LogPanelFrame frame, LogPanelState state, LogPanelInfo info, int columns, int capacity)
	{
		int nameWidth = Math.Clamp(info.Timeline.Count == 0 ? 10 : info.Timeline.Max(t => t.Stage.Length), 10, 36);
		frame.Lines.Add(new LogPanelLine().Add(1, "stage (Log.Time, slowest first)".PadRight(nameWidth + 12), LogView.TextTertiary).Add(nameWidth + 14, "bar = share of the slowest stage", LogView.TextTertiary));
		frame.Total = info.Timeline.Count;
		frame.Capacity = capacity;
		int first = state.Start(info.Timeline.Count, capacity);
		int bar = Math.Max(4, columns - nameWidth - 16);
		for (int i = first; i < info.Timeline.Count && i < first + capacity; i++)
		{
			LogTimelineRow t = info.Timeline[i];
			frame.Lines.Add(new LogPanelLine()
				.Add(1, Fit(t.Stage, nameWidth), LogView.TextSecondary)
				.Add(nameWidth + 2, t.Milliseconds.ToString("N0", CultureInfo.InvariantCulture).PadLeft(8) + " ms", LogView.TextPrimary)
				.Add(nameWidth + 14, LogView.Bar(t.Share, bar), LogView.Accent));
		}
		if (info.Timeline.Count == 0)
		{
			frame.Lines.Add(new LogPanelLine().Add(1, "no stages recorded yet", LogView.TextTertiary));
		}
		frame.Lines.Add(new LogPanelLine().Add(0, $"{info.Timeline.Count} stage(s); stages nest, so they do not add up to the wall time", LogView.TextSecondary));
	}

	/// <summary>
	/// The order the panel lists trace operations in: lookup in the engine index, read, resolve, decode, build,
	/// GPU upload. Presentation only (the trace's own <c>op</c> names); an op not listed sorts last under its name.
	/// </summary>
	public static (int Order, string Layer) LayerOf(string op) => op switch
	{
		"find" => (0, "1 lookup"),
		"read" or "read-prefix" => (1, "2 read"),
		"resolve" => (2, "3 resolve"),
		_ when op.StartsWith("decode", StringComparison.Ordinal) => (3, "4 decode"),
		"instance" => (4, "5 build"),
		"upload" => (5, "6 upload"),
		_ => (6, "7 " + op),
	};

	/// <summary>Builds the F9 rows: one per (layer, category/op, result) with counts, then every failure.</summary>
	public static List<LogPanelLine> LayerLines(LogPanelInfo info, int columns, string search = "")
	{
		List<LogPanelLine> lines = [];
		IReadOnlyList<TraceLayerRow> layers = info.Layers ?? [];
		IReadOnlyList<TraceFailure> failures = info.Failures ?? [];
		uint bad = LogView.Rgb(LogSeverity.Error);
		lines.Add(new LogPanelLine().Add(1, "layer", LogView.TextTertiary).Add(12, "game", LogView.TextTertiary).Add(22, "category/op", LogView.TextTertiary).Add(44, "result / status", LogView.TextTertiary)
			.Add(56, "count".PadLeft(10), LogView.TextTertiary).Add(68, "bytes".PadLeft(14), LogView.TextTertiary).Add(84, "ms".PadLeft(10), LogView.TextTertiary));
		foreach (TraceLayerRow row in layers.OrderBy(r => r.Game, StringComparer.Ordinal).ThenBy(r => LayerOf(r.Op).Order).ThenBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.Op, StringComparer.Ordinal).ThenByDescending(r => r.Count))
		{
			bool failed = Log.IsTraceFailure(row.Result);
			lines.Add(new LogPanelLine()
				.Add(1, LayerOf(row.Op).Layer, LogView.TextSecondary)
				.Add(12, Fit(row.Game.Length > 0 ? row.Game : "(none)", 9), LogView.TextSecondary)
				.Add(22, Fit($"{row.Category}/{row.Op}", 21), LogView.TextPrimary)
				.Add(44, Fit($"{row.Result} {Log.StatusOf(row.Op, row.Result)}", 11), failed ? bad : LogView.Rgb(LogSeverity.Pass))
				.Add(56, row.Count.ToString("N0", CultureInfo.InvariantCulture).PadLeft(10), failed ? bad : LogView.TextPrimary)
				.Add(68, row.Bytes.ToString("N0", CultureInfo.InvariantCulture).PadLeft(14), LogView.TextSecondary)
				.Add(84, row.Milliseconds.ToString("N0", CultureInfo.InvariantCulture).PadLeft(10), LogView.TextSecondary));
		}
		if (layers.Count == 0)
		{
			lines.Add(new LogPanelLine().Add(1, "no trace operations recorded (no run folder, or nothing loaded yet)", LogView.TextTertiary));
		}
		// The panel's search box (/) filters the failures by path, caller or reason, so one file's history is found directly.
		List<TraceFailure> shown = search.Length == 0 ? [.. failures] : [.. failures.Where(f =>
			f.Subject.Contains(search, StringComparison.OrdinalIgnoreCase) || f.Caller.Contains(search, StringComparison.OrdinalIgnoreCase) || f.Detail.Contains(search, StringComparison.OrdinalIgnoreCase))];
		lines.Add(new LogPanelLine().Add(0, $"failed operations: {failures.Count:N0}{(search.Length > 0 ? $", {shown.Count:N0} matching '{search}'" : "")}  (status, subject <- caller: detail; per-file history: SequenceCore --resource)", failures.Count > 0 ? bad : LogView.TextSecondary));
		foreach (TraceFailure f in shown)
		{
			string text = $"{f.Game} {Log.StatusOf(f.Op, f.Result)} {f.Category}/{f.Op} {f.Result}  {f.Subject}" + (f.Caller.Length > 0 ? $"  <- {f.Caller}" : "") + (f.Detail.Length > 0 ? $": {f.Detail}" : "");
			lines.Add(new LogPanelLine().Add(1, Fit(text, columns - 1), bad));
		}
		return lines;
	}

	private static void BuildLayers(LogPanelFrame frame, LogPanelState state, LogPanelInfo info, int columns, int capacity)
	{
		List<LogPanelLine> lines = LayerLines(info, columns, state.Filter.Search);
		frame.Lines.Add(new LogPanelLine().Add(0, "engine layers  (trace.tsv: every asset operation of the run, by layer; failures listed in full below)", LogView.TextTertiary));
		frame.Total = lines.Count;
		frame.Capacity = capacity;
		int first = state.Start(lines.Count, capacity);
		for (int i = first; i < lines.Count && i < first + capacity; i++)
		{
			frame.Lines.Add(lines[i]);
		}
		frame.Lines.Add(new LogPanelLine().Add(0, $"rows {Math.Min(first + 1, lines.Count)}-{Math.Min(lines.Count, first + capacity)} of {lines.Count}", LogView.TextSecondary));
	}

	/// <summary>Cuts to <paramref name="width"/> with a trailing "~" (the atlas has no ellipsis).</summary>
	public static string Fit(string text, int width)
	{
		if (width <= 0)
		{
			return "";
		}
		return text.Length <= width ? text : text[..Math.Max(0, width - 1)] + "~";
	}
}
