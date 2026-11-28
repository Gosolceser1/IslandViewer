using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Logging;

/// <summary>
/// How one entry looks in the log window: time, a short severity tag, the message wrapped to the
/// window with a hanging indent. Presentation only. The log file and <c>events.jsonl</c> keep the full
/// engine-style line, and <see cref="DebugLog"/> still classifies the original prefixes.
/// </summary>
internal static partial class ConsoleLogLayout
{
	private const string Reset = "\u001b[0m";

	/// <summary>Width of "HH:mm:ss  i TAG   ", which continuation lines are indented by.</summary>
	internal const int Indent = 18;

	[GeneratedRegex(@"^([A-Za-z][\w.-]*)\s{2,}")]
	private static partial Regex Category();

	[GeneratedRegex(@"^(?:gputime\s|bake\s+\d+ node|nodes\s+selected)")]
	private static partial Regex PeriodicStatus();

	/// <summary>
	/// The status lines printed every couple of seconds while the viewer runs. They stay in the log file;
	/// in the window they would scroll every warning out of sight.
	/// </summary>
	internal static bool IsPeriodicStatus(string text) => PeriodicStatus().IsMatch(text);

	/// <summary>24-bit ANSI foreground for a palette colour (the shared <see cref="LogView"/> palette).</summary>
	private static string Fg(uint rgb) => $"\u001b[38;2;{(rgb >> 16) & 0xFF};{(rgb >> 8) & 0xFF};{rgb & 0xFF}m";

	/// <summary>The window's text for one entry, with colour. <paramref name="columns"/> is the window width in characters.</summary>
	internal static string Render(LogEntry entry, int columns)
	{
		LogSeverity severity = LogView.SeverityOf(entry);
		return Render(entry.Time, severity, LogView.CodeOf(entry), entry.Text, entry.Count, columns);
	}

	/// <summary>Test and compatibility form: severity from level and kind, code inferred from the text.</summary>
	internal static string Render(DateTime time, LogLevel level, LogKind kind, string text, int count, int columns)
	{
		LogEntry entry = new(time, 0, level, kind, LogModule.Rd3d, "", text) { Count = count };
		return Render(entry, columns);
	}

	/// <summary>
	/// Same columns as the log panel and the log window: time, icon + severity, code, message. Paths
	/// stay full here: a console has no tooltip, and the text is what gets copied out of it.
	/// </summary>
	private static string Render(DateTime time, LogSeverity severity, string code, string text, int count, int columns)
	{
		string message = LogView.StripPrefix(text);
		string category = "";
		Match match = Category().Match(message);
		if (match.Success)
		{
			category = match.Groups[1].Value;
			message = message[match.Length..];
		}
		if (count > 1)
		{
			message += $"  x{count}";
		}
		string colour = Fg(LogView.Rgb(severity));
		string lead = (code.Length > 0 ? code + "  " : "") + (category.Length > 0 ? category + " " : "");
		IReadOnlyList<string> lines = Wrap(lead + message, columns - Indent);
		StringBuilder output = new();
		output.Append(Fg(LogView.TextTertiary)).Append(time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append("  ");
		output.Append(colour).Append(LogView.IconAscii(severity)).Append(' ').Append(LogView.Label(severity).PadRight(Indent - 12));
		for (int i = 0; i < lines.Count; i++)
		{
			if (i > 0)
			{
				output.Append("\r\n").Append(' ', Indent);
			}
			string line = lines[i];
			if (i == 0 && lead.Length > 0 && line.Length >= lead.Length - 1)
			{
				int codeEnd = code.Length > 0 ? code.Length + 2 : 0;
				output.Append(Fg(LogView.Accent)).Append(line[..Math.Min(line.Length, codeEnd + category.Length)]).Append(colour).Append(line[Math.Min(line.Length, codeEnd + category.Length)..]);
			}
			else
			{
				output.Append(line);
			}
		}
		return output.Append(Reset).ToString();
	}

	/// <summary>Word wrap; a token longer than the width, such as a path, is split. No wrap when the width is unknown.</summary>
	internal static IReadOnlyList<string> Wrap(string text, int width)
	{
		if (width <= 0)
		{
			return [text];
		}
		List<string> lines = [];
		StringBuilder line = new();
		foreach (string word in text.Split(' '))
		{
			string rest = word;
			while (rest.Length > width)
			{
				if (line.Length > 0)
				{
					lines.Add(line.ToString());
					line.Clear();
				}
				lines.Add(rest[..width]);
				rest = rest[width..];
			}
			if (line.Length > 0 && line.Length + 1 + rest.Length > width)
			{
				lines.Add(line.ToString());
				line.Clear();
			}
			else if (line.Length > 0)
			{
				line.Append(' ');
			}
			line.Append(rest);
		}
		lines.Add(line.ToString());
		return lines;
	}
}
