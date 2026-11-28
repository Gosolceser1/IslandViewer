using System.Text.RegularExpressions;
using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>What the log window shows for one entry.</summary>
public class ConsoleLogLayoutTests
{
	private static readonly DateTime At = new(2026, 11, 8, 23, 31, 58);

	private static string Plain(string text) => Regex.Replace(text, "\u001b\\[[0-9;]*m", "");

	[Fact]
	public void No_line_is_wider_than_the_window_and_every_word_survives()
	{
		string text = string.Join(' ', Enumerable.Range(0, 200).Select(i => $"word{i}"));

		IReadOnlyList<string> lines = ConsoleLogLayout.Wrap(text, 40);

		Assert.All(lines, line => Assert.True(line.Length <= 40));
		Assert.Equal(text, string.Join(' ', lines));
	}

	[Theory]
	[InlineData("gputime  shadow 0.00", true)]
	[InlineData("bake     95 node(s) selected by level", true)]
	[InlineData("nodes    selected 90 node(s)", true)]
	[InlineData("bake     slice pool 763 slice(s)", false)]
	[InlineData("RenderOmission  ocean reflection: terrain only", false)]
	public void Only_the_repeating_status_lines_leave_the_window(string text, bool periodic)
	{
		Assert.Equal(periodic, ConsoleLogLayout.IsPeriodicStatus(text));
	}

	[Fact]
	public void A_long_path_is_split_not_lost()
	{
		string path = new('a', 95);

		IReadOnlyList<string> lines = ConsoleLogLayout.Wrap(path, 40);

		Assert.Equal(path, string.Concat(lines));
		Assert.All(lines, line => Assert.True(line.Length <= 40));
	}

	[Fact]
	public void An_omission_shows_a_tag_instead_of_the_classifier_prefix()
	{
		string line = Plain(ConsoleLogLayout.Render(At, LogLevel.Warning, LogKind.Omission, "RenderOmission  cliff normal: blended", 1, 120));

		// Same columns as the log panel: time, icon + severity, code, message.
		Assert.Matches(@"^23:31:58  ~ OMIT  RO-[A-Z-]+  cliff normal: blended$", line);
	}

	[Fact]
	public void Continuation_lines_hang_under_the_message()
	{
		string line = Plain(ConsoleLogLayout.Render(At, LogLevel.Notice, LogKind.Info, "terrain  aaaa bbbb cccc", 1, ConsoleLogLayout.Indent + 12));

		string[] rows = line.Split("\r\n");
		Assert.Equal("23:31:58  . info  terrain aaaa", rows[0]);
		Assert.Equal(new string(' ', ConsoleLogLayout.Indent) + "bbbb cccc", rows[1]);
	}

	[Fact]
	public void Severity_colours_are_the_object_info_palette_in_24_bit()
	{
		string error = ConsoleLogLayout.Render(At, LogLevel.Error, LogKind.NotFound, "NOT FOUND  x", 1, 120);
		string pass = ConsoleLogLayout.Render(At, LogLevel.Notice, LogKind.Ok, "PASS  y", 1, 120);

		Assert.Contains("\u001b[38;2;255;153;164m", error); // 0xFF99A4
		Assert.Contains("\u001b[38;2;108;203;128m", pass); // 0x6CCB80
		Assert.Contains("+ PASS", Plain(pass));
	}
}
