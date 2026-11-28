using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Logging;

/// <summary>
/// Display severity of one log line. Presentation only: it is derived from <see cref="LogEntry.Kind"/>
/// and <see cref="LogEntry.Level"/>, which <see cref="DebugLog"/> classifies from the unchanged
/// <c>RenderOmission</c> / <c>NOT FOUND</c> / <c>PASS</c> prefixes.
/// </summary>
public enum LogSeverity
{
	Error,
	NotFound,
	Warning,
	Omission,
	Pass,
	Info,
}

/// <summary>Severities a view shows, as toggles.</summary>
[Flags]
public enum LogSeverityMask
{
	None = 0,
	Error = 1 << LogSeverity.Error,
	NotFound = 1 << LogSeverity.NotFound,
	Warning = 1 << LogSeverity.Warning,
	Omission = 1 << LogSeverity.Omission,
	Pass = 1 << LogSeverity.Pass,
	Info = 1 << LogSeverity.Info,
	Failures = Error | NotFound | Warning | Omission,
	All = Failures | Pass | Info,
}

/// <summary>A path the row shows by file name; <see cref="Full"/> is what a tooltip or a copy gives back.</summary>
public readonly record struct LogPath(string Short, string Full);

/// <summary>One display row: the columns time, severity, module, code, message, and a repeat count.</summary>
public sealed record LogViewRow(
	DateTime Time,
	LogSeverity Severity,
	LogModule Module,
	string Source,
	string Code,
	string Message,
	string FullMessage,
	IReadOnlyList<LogPath> Paths,
	int Count,
	LogEntry Entry)
{
	/// <summary>Time column, <c>HH:mm:ss</c>.</summary>
	public string TimeText => Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

	/// <summary>The row as the log file would carry it (full paths), for copying.</summary>
	public string CopyText => $"{TimeText}\t{LogView.Label(Severity)}\t{DebugLog.ModuleName(Module)}\t{Code}\t{FullMessage}{(Count > 1 ? $"  (x{Count})" : "")}";
}

/// <summary>What a log view shows. Every log surface (panel, pop-up window, console) takes the same filter.</summary>
public sealed class LogViewFilter
{
	public LogSeverityMask Severities { get; set; } = LogSeverityMask.All;

	/// <summary>Free text; every whitespace-separated term must occur (case-insensitive) in the row.</summary>
	public string Search { get; set; } = "";

	/// <summary>Code prefix or exact code, e.g. <c>RO-</c>, <c>NF-</c>, <c>RO-WATER</c>. Empty = any.</summary>
	public string Code { get; set; } = "";

	public LogModule? Module { get; set; }

	/// <summary>Collapse identical rows anywhere in the history into one row with a count.</summary>
	public bool Collapse { get; set; } = true;

	/// <summary>The code filters <see cref="NextCode"/> cycles through.</summary>
	public static readonly string[] CodeCycle = ["", "RO-", "NF-", "CLAMP-"];

	public static string NextCode(string current)
	{
		int i = Array.IndexOf(CodeCycle, current);
		return CodeCycle[(i + 1) % CodeCycle.Length];
	}

	public void Toggle(LogSeverity severity) => Severities ^= LogView.Bit(severity);

	public bool Shows(LogSeverity severity) => (Severities & LogView.Bit(severity)) != 0;
}

/// <summary>Counts per severity, over the unfiltered history.</summary>
public sealed class LogCounts
{
	private readonly int[] _counts = new int[Enum.GetValues<LogSeverity>().Length];

	public int this[LogSeverity severity] => _counts[(int)severity];

	internal void Add(LogSeverity severity, int count) => _counts[(int)severity] += count;

	public int Total => _counts.Sum();
}

/// <summary>One stage of the load timeline (<see cref="Log.Time"/> records).</summary>
public readonly record struct LogTimelineRow(string Stage, double Milliseconds, double Share);

/// <summary>
/// The shared log view model: every log surface (the in-scene panel, the pop-up log window and the
/// console window) builds its rows here, so they have the same columns, colours, collapsing, path
/// shortening, filters and search. Pure: no rendering, no I/O, nothing logged.
/// </summary>
public static partial class LogView
{
	public static LogSeverityMask Bit(LogSeverity severity) => (LogSeverityMask)(1 << (int)severity);

	public static LogSeverity SeverityOf(LogEntry entry) => entry.Kind switch
	{
		LogKind.Error => LogSeverity.Error,
		LogKind.NotFound => LogSeverity.NotFound,
		LogKind.Omission => LogSeverity.Omission,
		LogKind.Ok => LogSeverity.Pass,
		_ => entry.Level switch
		{
			LogLevel.Emergency or LogLevel.Alert or LogLevel.Critical or LogLevel.Error => LogSeverity.Error,
			LogLevel.Warning => LogSeverity.Warning,
			_ => LogSeverity.Info,
		},
	};

	/// <summary>Column label, fixed width 4.</summary>
	public static string Label(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => "ERR ",
		LogSeverity.NotFound => "MISS",
		LogSeverity.Warning => "WARN",
		LogSeverity.Omission => "OMIT",
		LogSeverity.Pass => "PASS",
		_ => "info",
	};

	/// <summary>Name for toggles and headers.</summary>
	public static string Name(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => "errors",
		LogSeverity.NotFound => "not found",
		LogSeverity.Warning => "warnings",
		LogSeverity.Omission => "omissions",
		LogSeverity.Pass => "pass",
		_ => "info",
	};

	/// <summary>Icon for the ASCII glyph atlas (the in-scene panel draws chars 32..126 only).</summary>
	public static char IconAscii(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => 'x',
		LogSeverity.NotFound => '?',
		LogSeverity.Warning => '!',
		LogSeverity.Omission => '~',
		LogSeverity.Pass => '+',
		_ => '.',
	};

	/// <summary>Icon for surfaces with a full font (window, console).</summary>
	public static string Icon(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => "✖",
		LogSeverity.NotFound => "?",
		LogSeverity.Warning => "⚠",
		LogSeverity.Omission => "○",
		LogSeverity.Pass => "✔",
		_ => "·",
	};

	/// <summary>
	/// Viewer UI palette, the same values as the Object Info window (<c>ObjectInfoWindow.cs</c> Error
	/// <c>0xFF99A4</c>, Warn <c>0xFFB900</c>, Ok <c>0x6CCB80</c>, TextSecondary <c>0xA8A8A8</c>,
	/// TextTertiary <c>0x7A7A7A</c>, Accent <c>0x60CDFF</c>). Not game data.
	/// </summary>
	public static uint Rgb(LogSeverity severity) => severity switch
	{
		LogSeverity.Error or LogSeverity.NotFound => 0xFF99A4,
		LogSeverity.Warning or LogSeverity.Omission => 0xFFB900,
		LogSeverity.Pass => 0x6CCB80,
		_ => 0xA8A8A8,
	};

	public const uint TextPrimary = 0xFFFFFF;
	public const uint TextSecondary = 0xA8A8A8;
	public const uint TextTertiary = 0x7A7A7A;
	public const uint Accent = 0x60CDFF;

	/// <summary>Colour as 0..1 RGB, for the GPU text pipeline.</summary>
	public static (float R, float G, float B) Unit(uint rgb) =>
		(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

	/// <summary>The code column: the typed code the record was emitted with, or the one its text maps to.</summary>
	public static string CodeOf(LogEntry entry)
	{
		if (!string.IsNullOrEmpty(entry.Code))
		{
			return entry.Code;
		}
		string body = StripPrefix(entry.Text);
		return entry.Kind switch
		{
			LogKind.Omission => Log.OmissionCode(body),
			LogKind.NotFound => Log.NotFoundCode(body),
			_ => body.StartsWith("CLAMPED  ", StringComparison.Ordinal) ? "CLAMP" : "",
		};
	}

	[GeneratedRegex(@"^(?:RenderOmission|NOT FOUND|PASS)\s+")]
	private static partial Regex ClassifierPrefix();

	/// <summary>The message without the classifier prefix; the severity column carries that.</summary>
	public static string StripPrefix(string text) => ClassifierPrefix().Replace(text, "", 1);

	// Windows paths (drive letter, may contain spaces and parentheses) and game-relative paths
	// (data/..., fx/..., include/...) that end in an extension.
	[GeneratedRegex(@"(?<![\w/\\])(?:[A-Za-z]:[\\/](?:[^\\/:*?""<>|\r\n]+[\\/])*[^\\/:*?""<>|\r\n\s]+?\.[A-Za-z0-9]{1,5}|(?:[\w.\-~]+[\\/])+[\w.\-~]+\.[A-Za-z0-9]{1,5})(?=$|[\s,;:)\]'""])")]
	private static partial Regex PathPattern();

	/// <summary>Turns every path in <paramref name="text"/> into its file name; the full paths are returned.</summary>
	public static string ShortenPaths(string text, out IReadOnlyList<LogPath> paths)
	{
		List<LogPath> found = [];
		string result = PathPattern().Replace(text, match =>
		{
			string full = match.Value;
			int cut = full.LastIndexOfAny(['/', '\\']);
			string name = cut >= 0 ? full[(cut + 1)..] : full;
			found.Add(new LogPath(name, full));
			return name;
		});
		paths = found;
		return result;
	}

	/// <summary>Builds one row from one entry.</summary>
	public static LogViewRow Row(LogEntry entry)
	{
		// The panel rebuilds several times a second over up to 2,048 entries; the path regex and the
		// code lookup run once per entry, and only the repeat count is refreshed afterwards.
		if (RowCache.TryGetValue(entry, out LogViewRow? cached))
		{
			return cached.Count == entry.Count ? cached : cached with { Count = entry.Count };
		}
		LogViewRow row = BuildRow(entry);
		RowCache.AddOrUpdate(entry, row);
		return row;
	}

	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LogEntry, LogViewRow> RowCache = new();

	private static LogViewRow BuildRow(LogEntry entry)
	{
		string message = StripPrefix(entry.Text);
		string shortText = ShortenPaths(message, out IReadOnlyList<LogPath> paths);
		return new LogViewRow(entry.Time, SeverityOf(entry), entry.Module, entry.Source, CodeOf(entry), shortText, message, paths, entry.Count, entry);
	}

	/// <summary>Counts per severity over the whole history (repeats included), for the toggles.</summary>
	public static LogCounts Count(IReadOnlyList<LogEntry> entries)
	{
		LogCounts counts = new();
		foreach (LogEntry entry in entries)
		{
			counts.Add(SeverityOf(entry), Math.Max(1, entry.Count));
		}
		return counts;
	}

	/// <summary>Filters, collapses and shortens the history into display rows, oldest first.</summary>
	public static List<LogViewRow> Build(IReadOnlyList<LogEntry> entries, LogViewFilter filter)
	{
		List<LogViewRow> rows = [];
		Dictionary<string, int> seen = new(StringComparer.Ordinal);
		Dictionary<string, (int Index, List<int> Ids)> materials = new(StringComparer.Ordinal);
		string[] terms = filter.Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (LogEntry entry in entries)
		{
			LogSeverity severity = SeverityOf(entry);
			if (!filter.Shows(severity) || (filter.Module is LogModule module && entry.Module != module))
			{
				continue;
			}
			LogViewRow row = Row(entry);
			if (filter.Code.Length > 0 && !row.Code.StartsWith(filter.Code, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (terms.Length > 0 && !Matches(row, terms))
			{
				continue;
			}
			if (filter.Collapse)
			{
				// "material 17: X", "material 18: X" ... are one miss over several ids.
				if (severity == LogSeverity.NotFound && TryMaterial(row.FullMessage, out int id, out string suffix))
				{
					if (materials.TryGetValue(suffix, out (int Index, List<int> Ids) group))
					{
						group.Ids.Add(id);
						LogViewRow first = rows[group.Index];
						string ids = string.Join(",", group.Ids);
						string full = $"material {ids}: {suffix}";
						rows[group.Index] = first with { FullMessage = full, Message = ShortenPaths(full, out _), Count = first.Count + row.Count };
						continue;
					}
					materials[suffix] = (rows.Count, [id]);
				}
				string key = $"{(int)severity}|{row.Module}|{row.Code}|{row.FullMessage}";
				if (seen.TryGetValue(key, out int index))
				{
					rows[index] = rows[index] with { Count = rows[index].Count + row.Count, Time = row.Time };
					continue;
				}
				seen[key] = rows.Count;
			}
			rows.Add(row);
		}
		return rows;
	}

	private static bool Matches(LogViewRow row, string[] terms)
	{
		foreach (string term in terms)
		{
			bool hit = row.FullMessage.Contains(term, StringComparison.OrdinalIgnoreCase)
				|| row.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
				|| row.Source.Contains(term, StringComparison.OrdinalIgnoreCase)
				|| DebugLog.ModuleName(row.Module).Contains(term, StringComparison.OrdinalIgnoreCase)
				|| Label(row.Severity).Trim().Contains(term, StringComparison.OrdinalIgnoreCase);
			if (!hit)
			{
				return false;
			}
		}
		return true;
	}

	private static bool TryMaterial(string text, out int id, out string suffix)
	{
		id = 0;
		suffix = "";
		const string prefix = "material ";
		if (!text.StartsWith(prefix, StringComparison.Ordinal))
		{
			return false;
		}
		int colon = text.IndexOf(": ", prefix.Length, StringComparison.Ordinal);
		if (colon < 0 || !int.TryParse(text[prefix.Length..colon], NumberStyles.None, CultureInfo.InvariantCulture, out id))
		{
			return false;
		}
		suffix = text[(colon + 2)..];
		return true;
	}

	/// <summary>Rows as text for the clipboard, one per line, tab-separated columns, full paths.</summary>
	public static string CopyText(IEnumerable<LogViewRow> rows)
	{
		StringBuilder builder = new();
		foreach (LogViewRow row in rows)
		{
			builder.Append(row.CopyText).Append("\r\n");
		}
		return builder.ToString();
	}

	/// <summary>Word wrap with a hanging indent handled by the caller; long tokens are split.</summary>
	public static IReadOnlyList<string> Wrap(string text, int width) => ConsoleLogLayout.Wrap(text, width);

	/// <summary>The load timeline from <see cref="Log.Time"/> stages, slowest first, shares of the longest.</summary>
	public static List<LogTimelineRow> Timeline(IReadOnlyDictionary<string, double> stages)
	{
		double max = stages.Count == 0 ? 0 : stages.Values.Max();
		return stages
			.OrderByDescending(p => p.Value)
			.Select(p => new LogTimelineRow(p.Key.Replace("stage:", ""), p.Value, max > 0 ? p.Value / max : 0))
			.ToList();
	}

	/// <summary>The current run's stages, for the timeline views.</summary>
	public static List<LogTimelineRow> Timeline() => Timeline(Log.StageSnapshot());

	/// <summary>A text bar of <paramref name="width"/> cells for a 0..1 share.</summary>
	public static string Bar(double share, int width) =>
		new('#', (int)Math.Round(Math.Clamp(share, 0, 1) * Math.Max(0, width)));

	/// <summary>
	/// One-line subsystem summary as in report.md "needs attention": attention codes first, then the
	/// omission count per subsystem.
	/// </summary>
	public static string SummaryLine(IReadOnlyList<LogSubsystemCount> subsystems)
	{
		if (subsystems.Count == 0)
		{
			return "no coded records yet";
		}
		int attention = subsystems.Sum(s => s.Attention);
		StringBuilder builder = new();
		builder.Append(attention > 0 ? $"needs attention {attention}" : "needs attention 0");
		foreach (LogSubsystemCount s in subsystems)
		{
			builder.Append("  |  ").Append(s.Name).Append(' ').Append(s.Omissions);
			if (s.Attention > 0)
			{
				builder.Append(" (!").Append(s.Attention).Append(')');
			}
		}
		return builder.ToString();
	}

	/// <summary>The rows <paramref name="first"/>..<paramref name="first"/>+<paramref name="capacity"/> for a scroll position.</summary>
	public static int ClampScroll(int first, int total, int capacity) => Math.Clamp(first, 0, Math.Max(0, total - capacity));

	/// <summary>The row a "select instance N ..." line names, or -1.</summary>
	public static int InstanceIndex(LogViewRow row)
	{
		Match match = InstancePattern().Match(row.FullMessage);
		return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ? index : -1;
	}

	[GeneratedRegex(@"\binstance (\d+)\b")]
	private static partial Regex InstancePattern();
}
