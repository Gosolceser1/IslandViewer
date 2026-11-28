using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>The shared log view model and the in-scene panel's state: pure helpers, no device.</summary>
public class LogViewTests
{
	private static readonly DateTime At = new(2026, 11, 27, 13, 35, 30);

	private static LogEntry Entry(LogKind kind, string text, LogLevel level = LogLevel.Notice, string? code = null, int count = 1) =>
		new(At, 1, level, kind, LogModule.Rd3d, "CIslandViewer::Render", text) { Code = code, Count = count };

	[Theory]
	[InlineData(LogKind.Error, LogLevel.Error, LogSeverity.Error)]
	[InlineData(LogKind.NotFound, LogLevel.Warning, LogSeverity.NotFound)]
	[InlineData(LogKind.Omission, LogLevel.Warning, LogSeverity.Omission)]
	[InlineData(LogKind.Ok, LogLevel.Notice, LogSeverity.Pass)]
	[InlineData(LogKind.Info, LogLevel.Warning, LogSeverity.Warning)]
	[InlineData(LogKind.Info, LogLevel.Notice, LogSeverity.Info)]
	public void Severity_follows_kind_then_level(LogKind kind, LogLevel level, LogSeverity expected)
	{
		Assert.Equal(expected, LogView.SeverityOf(Entry(kind, "x", level)));
	}

	[Fact]
	public void Palette_is_the_object_info_palette()
	{
		Assert.Equal(0xFF99A4u, LogView.Rgb(LogSeverity.Error));
		Assert.Equal(0xFF99A4u, LogView.Rgb(LogSeverity.NotFound));
		Assert.Equal(0xFFB900u, LogView.Rgb(LogSeverity.Warning));
		Assert.Equal(0xFFB900u, LogView.Rgb(LogSeverity.Omission));
		Assert.Equal(0x6CCB80u, LogView.Rgb(LogSeverity.Pass));
		Assert.Equal(0xA8A8A8u, LogView.Rgb(LogSeverity.Info));
	}

	[Fact]
	public void Paths_become_file_names_and_keep_the_full_path()
	{
		string text = @"first seen in data/graphics/buildings/production/mining_01/mining_01_middle.cfg; opened C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata\data0.rda (4 MiB)";

		string shortText = LogView.ShortenPaths(text, out IReadOnlyList<LogPath> paths);

		Assert.Equal("first seen in mining_01_middle.cfg; opened data0.rda (4 MiB)", shortText);
		Assert.Equal("data/graphics/buildings/production/mining_01/mining_01_middle.cfg", paths[0].Full);
		Assert.Equal(@"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata\data0.rda", paths[1].Full);
	}

	[Fact]
	public void Shader_line_references_are_not_paths()
	{
		string text = "the engine computes it (functions_pbr_lighting.fxh:33)";
		Assert.Equal(text, LogView.ShortenPaths(text, out IReadOnlyList<LogPath> paths));
		Assert.Empty(paths);
	}

	[Fact]
	public void The_classifier_prefix_moves_to_the_severity_column_and_the_code_is_kept()
	{
		LogViewRow row = LogView.Row(Entry(LogKind.Omission, "RenderOmission  cliff normal: blended", LogLevel.Warning, "RO-CLIFF"));

		Assert.Equal("cliff normal: blended", row.Message);
		Assert.Equal("RO-CLIFF", row.Code);
		Assert.Equal(LogSeverity.Omission, row.Severity);
	}

	[Fact]
	public void A_line_without_a_typed_code_gets_the_code_its_text_maps_to()
	{
		Assert.StartsWith("RO-", LogView.CodeOf(Entry(LogKind.Omission, "RenderOmission  water fft: no ocean")));
		Assert.StartsWith("NF-", LogView.CodeOf(Entry(LogKind.NotFound, "NOT FOUND  something")));
		Assert.Equal("", LogView.CodeOf(Entry(LogKind.Info, "terrain  built")));
	}

	[Fact]
	public void Repeats_anywhere_collapse_into_one_row_with_a_count()
	{
		LogEntry a = Entry(LogKind.Omission, "RenderOmission  same", LogLevel.Warning, "RO-X");
		LogEntry b = Entry(LogKind.Info, "other");
		LogEntry c = Entry(LogKind.Omission, "RenderOmission  same", LogLevel.Warning, "RO-X", count: 3);

		List<LogViewRow> rows = LogView.Build([a, b, c], new LogViewFilter());

		Assert.Equal(2, rows.Count);
		Assert.Equal(4, rows[0].Count);
		Assert.Contains("x4", rows[0].CopyText);
	}

	[Fact]
	public void Collapse_off_keeps_every_row()
	{
		LogEntry a = Entry(LogKind.Info, "same");
		Assert.Equal(2, LogView.Build([a, Entry(LogKind.Info, "same")], new LogViewFilter { Collapse = false }).Count);
	}

	[Fact]
	public void Material_misses_collapse_into_one_row_over_their_ids()
	{
		List<LogEntry> entries = [.. Enumerable.Range(17, 3).Select(i => Entry(LogKind.NotFound, $"NOT FOUND  material {i}: rock.dds", LogLevel.Error))];

		List<LogViewRow> rows = LogView.Build(entries, new LogViewFilter());

		Assert.Single(rows);
		Assert.Equal("material 17,18,19: rock.dds", rows[0].FullMessage);
		Assert.Equal(3, rows[0].Count);
	}

	[Fact]
	public void Severity_toggles_code_filter_module_and_search_all_apply()
	{
		List<LogEntry> entries =
		[
			Entry(LogKind.Omission, "RenderOmission  water: no coastline", LogLevel.Warning, "RO-WATER"),
			Entry(LogKind.NotFound, "NOT FOUND  tint pages", LogLevel.Error, "NF-TINT"),
			Entry(LogKind.Info, "props loaded"),
		];
		LogViewFilter filter = new();

		filter.Toggle(LogSeverity.Info);
		Assert.Equal(2, LogView.Build(entries, filter).Count);

		filter.Code = "NF-";
		Assert.Equal("NF-TINT", Assert.Single(LogView.Build(entries, filter)).Code);

		filter.Code = "";
		filter.Search = "WATER coast";
		Assert.Equal("RO-WATER", Assert.Single(LogView.Build(entries, filter)).Code);

		filter.Search = "";
		filter.Module = LogModule.Rdsdk;
		Assert.Empty(LogView.Build(entries, filter));
	}

	[Fact]
	public void Counts_include_repeats()
	{
		LogCounts counts = LogView.Count([Entry(LogKind.Omission, "a", count: 5), Entry(LogKind.Ok, "PASS  b")]);
		Assert.Equal(5, counts[LogSeverity.Omission]);
		Assert.Equal(1, counts[LogSeverity.Pass]);
		Assert.Equal(6, counts.Total);
	}

	[Fact]
	public void Copy_text_carries_full_paths_and_tabs()
	{
		LogViewRow row = LogView.Row(Entry(LogKind.NotFound, "NOT FOUND  texture data/graphics/a/b.dds", LogLevel.Error, "NF-TEX"));
		Assert.Equal("texture b.dds", row.Message);
		Assert.Equal("13:35:30\tMISS\trd3d\tNF-TEX\ttexture data/graphics/a/b.dds\r\n", LogView.CopyText([row]));
	}

	[Fact]
	public void Timeline_is_slowest_first_with_shares_of_the_slowest()
	{
		List<LogTimelineRow> rows = LogView.Timeline(new Dictionary<string, double> { ["a"] = 100, ["stage:b"] = 400 });
		Assert.Equal("b", rows[0].Stage);
		Assert.Equal(1.0, rows[0].Share);
		Assert.Equal(0.25, rows[1].Share);
		Assert.Equal("#####", LogView.Bar(0.25, 20));
	}

	[Fact]
	public void Summary_line_puts_attention_first()
	{
		string line = LogView.SummaryLine([new LogSubsystemCount("Terrain", 2, 10, 3), new LogSubsystemCount("Water", 0, 4, 1)]);
		Assert.Equal("needs attention 2  |  Terrain 10 (!2)  |  Water 4", line);
	}

	[Fact]
	public void Instance_lines_name_their_instance()
	{
		Assert.Equal(4021, LogView.InstanceIndex(LogView.Row(Entry(LogKind.Info, "select   instance 4021 x.cfg at (1, 2, 3)"))));
		Assert.Equal(-1, LogView.InstanceIndex(LogView.Row(Entry(LogKind.Info, "nothing here"))));
	}

	// ------------------------------------------------------------------ per-frame spam

	private static int CodeCount(string code)
	{
		var counts = (System.Collections.Concurrent.ConcurrentDictionary<string, int>)typeof(Log)
			.GetField("CodeCounts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
		return counts.TryGetValue(code, out int n) ? n : 0;
	}

	[Fact]
	public void A_coded_omission_from_a_frame_loop_is_recorded_once_per_run()
	{
		string code = "RO-TEST-SPAM-" + Guid.NewGuid().ToString("N")[..6];
		for (int frame = 0; frame < 1000; frame++)
		{
			Log.Omission(code, "test.spam", "test: a slot bound every frame");
		}
		Assert.InRange(CodeCount(code), 1, 1);

		// A different text under the same code is a different fact and is kept.
		Log.Omission(code, "test.spam", "test: another slot");
		Assert.Equal(2, CodeCount(code));
	}

	[Fact]
	public void A_not_found_from_a_frame_loop_is_recorded_once_per_run()
	{
		string code = "NF-TEST-SPAM-" + Guid.NewGuid().ToString("N")[..6];
		for (int frame = 0; frame < 500; frame++)
		{
			Log.NotFound(code, "test.spam.nf", "test: missing every frame", "Warning");
		}
		Assert.Equal(1, CodeCount(code));
	}

	// ------------------------------------------------------------------ panel painter

	[Fact]
	public void Painter_scales_with_the_window_and_keeps_text_inside_the_card()
	{
		Assert.Equal(1f, LogPanelPainter.ScaleFor(1080));
		Assert.Equal(1.5f, LogPanelPainter.ScaleFor(2400));
		List<LogEntry> entries = [.. Enumerable.Range(0, 60).Select(i => Entry(LogKind.Omission, $"RenderOmission  line {i}", LogLevel.Warning, "RO-X"))];
		float scale = 1.5f;
		float width = 2000f;
		float height = 1200f;
		int columns = LogPanelPainter.Columns(width, scale, TextAtlas.CellWidth);
		LogPanelFrame frame = LogPanelLayout.Build(new LogPanelState(), entries, Info(), columns, LogPanelPainter.Lines(height, scale, TextAtlas.CellHeight));
		LogPanelPaint paint = LogPanelPainter.Paint(frame, 10, 10, width, height, scale, TextAtlas.CellWidth, TextAtlas.CellHeight, fitHeight: false);

		Assert.Equal(frame.Lines.Count, paint.LineTops.Count);
		Assert.All(paint.Texts, t => Assert.True(t.X + Math.Min(t.Text.Length, t.MaxChars) * TextAtlas.CellWidth * scale <= 10 + width, t.Text));
		Assert.All(paint.LineTops, y => Assert.True(y + paint.LineHeight <= 10 + height));
		Assert.NotNull(paint.Track); // 60 rows do not fit: a scrollbar is drawn
		Assert.Equal(1, paint.LineAt(paint.LineTops[1] + 1));
	}

	[Fact]
	public void Rounded_strips_do_not_overlap_and_cover_the_middle()
	{
		List<(float X0, float Y0, float X1, float Y1)> strips = [.. LogPanelPainter.Strips(new PanelRect(0, 0, 100, 50, 0, 1, 10))];
		float area = strips.Sum(s => (s.X1 - s.X0) * (s.Y1 - s.Y0));
		Assert.InRange(area, 100 * 50 - 4 * 10 * 10, 100 * 50);
		Assert.Contains(strips, s => s.X0 == 0 && s.X1 == 100);
	}

	// ------------------------------------------------------------------ panel state (keys)

	[Fact]
	public void F2_switches_between_failures_and_all()
	{
		LogPanelState state = new();
		Assert.True(state.FailuresOnly);
		state.ToggleFailuresOnly();
		Assert.False(state.FailuresOnly);
		Assert.Equal(LogSeverityMask.All, state.Filter.Severities);
		state.ToggleFailuresOnly();
		Assert.True(state.FailuresOnly);
	}

	[Fact]
	public void Number_keys_toggle_one_severity_each()
	{
		LogPanelState state = new();
		state.ToggleSeverity(6); // info
		Assert.True(state.Filter.Shows(LogSeverity.Info));
		state.ToggleSeverity(1); // errors
		Assert.False(state.Filter.Shows(LogSeverity.Error));
		state.ToggleSeverity(9); // out of range: ignored
		Assert.True(state.Filter.Shows(LogSeverity.Omission));
	}

	[Fact]
	public void F5_and_F7_switch_views_and_back()
	{
		LogPanelState state = new();
		state.CycleMode(LogPanelMode.Grouped);
		Assert.Equal(LogPanelMode.Grouped, state.Mode);
		state.CycleMode(LogPanelMode.Timeline);
		Assert.Equal(LogPanelMode.Timeline, state.Mode);
		state.CycleMode(LogPanelMode.Timeline);
		Assert.Equal(LogPanelMode.Lines, state.Mode);
	}

	[Fact]
	public void F6_cycles_the_code_filter()
	{
		LogPanelState state = new();
		state.CycleCode();
		Assert.Equal("RO-", state.Filter.Code);
		state.CycleCode();
		state.CycleCode();
		state.CycleCode();
		Assert.Equal("", state.Filter.Code);
	}

	[Fact]
	public void Scrolling_up_stops_following_and_the_end_resumes_it()
	{
		LogPanelState state = new();
		Assert.True(state.Follow);
		Assert.Equal(90, state.Start(100, 10));

		state.ScrollBy(-5, 100, 10);
		Assert.False(state.Follow);
		Assert.Equal(85, state.Start(100, 10));

		state.ScrollBy(-500, 100, 10);
		Assert.Equal(0, state.Start(100, 10));

		state.ScrollBy(500, 100, 10);
		Assert.True(state.Follow);

		state.ScrollToTop();
		Assert.False(state.Follow);
		state.JumpToLatest();
		Assert.True(state.Follow);
	}

	[Fact]
	public void Search_box_types_backspaces_and_esc_clears()
	{
		LogPanelState state = new();
		state.Type('x');
		Assert.Equal("", state.Filter.Search); // closed box takes no text

		state.BeginSearch();
		foreach (char c in "wat")
		{
			state.Type(c);
		}
		state.Type('\b');
		state.Backspace();
		Assert.Equal("wa", state.Filter.Search);
		state.EndSearch(clear: false);
		Assert.False(state.SearchEditing);
		Assert.Equal("wa", state.Filter.Search);

		state.BeginSearch();
		state.EndSearch(clear: true);
		Assert.Equal("", state.Filter.Search);
	}

	[Fact]
	public void Selection_extends_with_shift_and_survives_new_rows()
	{
		LogEntry a = Entry(LogKind.Info, "a");
		LogEntry b = Entry(LogKind.Info, "b");
		LogEntry c = Entry(LogKind.Info, "c");
		List<LogViewRow> rows = LogView.Build([a, b, c], new LogViewFilter());
		LogPanelState state = new();

		state.Select(c, extend: false);
		state.Select(a, extend: true);
		Assert.Equal(["a", "b", "c"], state.Selected(rows).Select(r => r.Message));

		List<LogViewRow> more = LogView.Build([a, b, c, Entry(LogKind.Info, "d")], new LogViewFilter());
		Assert.Equal(3, state.Selected(more).Count);

		state.ClearSelection();
		Assert.Empty(state.Selected(rows));
	}

	// ------------------------------------------------------------------ panel layout

	private static LogPanelInfo Info() => new("abcd1234", false, "fps 60", "run folder: x", [], [], [], "");

	[Fact]
	public void Rows_line_up_in_columns_and_wrap_with_a_hanging_indent()
	{
		LogEntry longLine = Entry(LogKind.Omission, "RenderOmission  " + string.Join(' ', Enumerable.Repeat("word", 60)), LogLevel.Warning, "RO-CLIFF");
		LogPanelFrame frame = LogPanelLayout.Build(new LogPanelState(), [longLine, Entry(LogKind.NotFound, "NOT FOUND  x", LogLevel.Error, "NF-TINT")], Info(), 100, 30);

		List<LogPanelLine> rows = frame.Lines.Where(l => l.Row >= 0).ToList();
		Assert.True(rows.Count > 2, "the long row wraps");
		Assert.All(frame.Lines, l => Assert.True(l.Text.Length <= 100, l.Text));
		int message = rows[0].Spans[^1].Column;
		Assert.All(rows, l => Assert.Equal(message, l.Spans[^1].Column));
		Assert.Contains("~ OMIT", rows[0].Text);
		Assert.Contains("RO-CLIFF", rows[0].Text);
	}

	[Fact]
	public void Following_shows_the_tail_and_holding_shows_a_jump_button()
	{
		List<LogEntry> entries = [.. Enumerable.Range(0, 50).Select(i => Entry(LogKind.Omission, $"RenderOmission  line {i}", LogLevel.Warning, "RO-X"))];
		LogPanelState state = new();
		LogPanelFrame frame = LogPanelLayout.Build(state, entries, Info(), 120, LogPanelLayout.ChromeLines + 10);
		Assert.Equal("line 49", frame.Rows[^1].Message);
		Assert.Equal(-1, frame.JumpButton.Line);

		state.ScrollBy(-20, frame.Total, frame.Capacity);
		frame = LogPanelLayout.Build(state, entries, Info(), 120, LogPanelLayout.ChromeLines + 10);
		Assert.NotEqual("line 49", frame.Rows[^1].Message);
		(int line, int from, int to) = frame.JumpButton;
		Assert.Contains("jump to latest", frame.Lines[line].Text[from..to]);
	}

	[Fact]
	public void Header_shows_toggles_with_counts_and_the_help_line()
	{
		LogPanelFrame frame = LogPanelLayout.Build(new LogPanelState(), [Entry(LogKind.Omission, "RenderOmission  a", LogLevel.Warning)], Info(), 400, 30);
		string toggles = frame.Lines[1].Text;
		Assert.Contains("[4] ~ omissions 1", toggles);
		Assert.Contains("[6] . info 0 (hidden)", toggles);
		Assert.Equal(LogPanelLayout.Help, frame.Lines[^1].Text);
		foreach (string key in new[] { "F1", "F2", "F3", "F5", "Space", "C clear" })
		{
			Assert.Contains(key, LogPanelLayout.Help);
		}
	}

	[Fact]
	public void Timeline_view_draws_bars()
	{
		LogPanelState state = new();
		state.CycleMode(LogPanelMode.Timeline);
		LogPanelInfo info = Info() with { Timeline = LogView.Timeline(new Dictionary<string, double> { ["terrain.build"] = 2000, ["props.load"] = 1000 }) };
		LogPanelFrame frame = LogPanelLayout.Build(state, [], info, 100, 30);
		Assert.Contains(frame.Lines, l => l.Text.Contains("terrain.build") && l.Text.Contains("2,000 ms") && l.Text.Contains("####"));
	}
}
