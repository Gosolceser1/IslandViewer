using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Viewer;

/// <summary>
/// How one entry looks in the log window: time, a short severity tag, the message wrapped to the
/// window with a hanging indent. Presentation only. The log file and <c>events.jsonl</c> keep the full
/// engine-style line, and <see cref="DebugLog"/> still classifies the original prefixes.
/// </summary>
internal static partial class ConsoleLogLayout
{
	private const string Reset = "\u001b[0m";
	private const string Grey = "\u001b[90m";
	private const string Cyan = "\u001b[96m";

	/// <summary>Width of "HH:mm:ss  TAG   ", which continuation lines are indented by.</summary>
	internal const int Indent = 16;

	[GeneratedRegex(@"^(?:RenderOmission|NOT FOUND)\s+")]
	private static partial Regex ClassifierPrefix();

	[GeneratedRegex(@"^([A-Za-z][\w.-]*)\s{2,}")]
	private static partial Regex Category();

	[GeneratedRegex(@"^(?:gputime\s|bake\s+\d+ node|nodes\s+selected)")]
	private static partial Regex PeriodicStatus();

	/// <summary>
	/// The status lines printed every couple of seconds while the viewer runs. They stay in the log file;
	/// in the window they would scroll every warning out of sight.
	/// </summary>
	internal static bool IsPeriodicStatus(string text) => PeriodicStatus().IsMatch(text);

	internal static string Tag(LogLevel level, LogKind kind) => (level, kind) switch
	{
		(_, LogKind.Omission) => "OMIT",
		(_, LogKind.NotFound) => "MISS",
		(LogLevel.Emergency or LogLevel.Alert or LogLevel.Critical or LogLevel.Error, _) => "ERROR",
		(LogLevel.Warning, _) => "WARN",
		_ => "info",
	};

	private static string Colour(string tag) => tag switch
	{
		"ERROR" or "MISS" => "\u001b[91m",
		"WARN" or "OMIT" => "\u001b[93m",
		_ => "\u001b[37m",
	};

	/// <summary>The window's text for one entry, with colour. <paramref name="columns"/> is the window width in characters.</summary>
	internal static string Render(DateTime time, LogLevel level, LogKind kind, string text, int count, int columns)
	{
		string tag = Tag(level, kind);
		string message = ClassifierPrefix().Replace(text, "", 1);
		string category = "";
		Match match = Category().Match(message);
		if (match.Success)
		{
			category = match.Groups[1].Value;
			message = message[match.Length..];
		}
		if (count > 1)
		{
			message += $" (x{count})";
		}
		string colour = Colour(tag);
		string lead = category.Length > 0 ? category + " " : "";
		IReadOnlyList<string> lines = Wrap(lead + message, columns - Indent);
		StringBuilder output = new();
		output.Append(Grey).Append(time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append("  ");
		output.Append(colour).Append(tag.PadRight(Indent - 10));
		for (int i = 0; i < lines.Count; i++)
		{
			if (i > 0)
			{
				output.Append("\r\n").Append(' ', Indent);
			}
			string line = lines[i];
			if (i == 0 && category.Length > 0)
			{
				output.Append(Cyan).Append(category).Append(colour).Append(line[category.Length..]);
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
