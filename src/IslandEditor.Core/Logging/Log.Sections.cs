using System.Collections.Concurrent;
using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>
/// Extra report.md sections a subsystem supplies (the placement ledger's per-template table). A section is keyed by
/// name, replaced when set again, and written after the omission sections in name order.
/// </summary>
public static partial class Log
{
	private static readonly ConcurrentDictionary<string, string> ReportSections = new(StringComparer.Ordinal);

	/// <summary>Sets (or replaces) a markdown section that report.md carries for this run.</summary>
	public static void SetReportSection(string name, string markdown) => ReportSections[name] = markdown;

	private static void AppendReportSections(StringBuilder b)
	{
		foreach ((string name, string markdown) in ReportSections.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			b.AppendLine($"## {name}");
			b.AppendLine();
			b.AppendLine(markdown.TrimEnd());
			b.AppendLine();
		}
	}
}
