using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace IslandEditor.Core.Common;

public static class FallbackDiagnostics
{
	private const int MaxListedTags = 12;

	private static readonly Regex OpeningTag = new Regex("<(?<name>[A-Za-z_][A-Za-z0-9_\\-:.]*)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static int _modelRebuildNoticeWritten;

	public static void ReportLossyFallback(string subject, string reason, string? before, string after, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		try
		{
			Dictionary<string, int> dictionary = CountTags(before);
			Dictionary<string, int> afterTags = CountTags(after);
			List<string> list = (from pair in dictionary
				where !afterTags.TryGetValue(pair.Key, out var value2) || value2 < pair.Value
				orderby pair.Value - afterTags.GetValueOrDefault(pair.Key) descending
				select $"{pair.Key} {pair.Value}->{afterTags.GetValueOrDefault(pair.Key)}").ToList();
			string value = ((list.Count == 0) ? "none" : (string.Join(", ", list.Take(MaxListedTags)) + ((list.Count > MaxListedTags) ? $", +{list.Count - MaxListedTags} more" : string.Empty)));
			DiagnosticsLog.Write(LogCategory.Export, $"FALLBACK {subject}: {reason}; written by the model writer instead. elements {dictionary.Values.Sum()} -> {afterTags.Values.Sum()}, chars {before?.Length ?? 0} -> {after.Length}, fewer: {value}", LogLevel.Warning, callerFile, callerMember, callerLine);
		}
		catch
		{
		}
	}

	public static void ReportUnappliedEdits(string subject, string reason, IReadOnlyCollection<string> items, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		try
		{
			string value = string.Join(", ", items.Take(MaxListedTags)) + ((items.Count > MaxListedTags) ? $", +{items.Count - MaxListedTags} more" : string.Empty);
			DiagnosticsLog.Write(LogCategory.Export, $"UNAPPLIED {subject}: {reason}; {items.Count} edit(s) not written: {value}", LogLevel.Warning, callerFile, callerMember, callerLine);
		}
		catch
		{
		}
	}

	public static void ReportApproximation(string subject, string approximation, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		try
		{
			DiagnosticsLog.Write(LogCategory.Export, "APPROXIMATED " + subject + ": " + approximation, LogLevel.Info, callerFile, callerMember, callerLine);
		}
		catch
		{
		}
	}

	public static void ReportSkippedInputs(string subject, string reason, IReadOnlyCollection<string> items, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		if (items.Count == 0)
		{
			return;
		}
		try
		{
			string value = string.Join(", ", items.Take(MaxListedTags)) + ((items.Count > MaxListedTags) ? $", +{items.Count - MaxListedTags} more" : string.Empty);
			DiagnosticsLog.Write(LogCategory.Export, $"SKIPPED {subject}: {reason}; {items.Count} left out: {value}", LogLevel.Warning, callerFile, callerMember, callerLine);
		}
		catch
		{
		}
	}

	public static void NoteModelRebuild(string subject, string reason, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		if (Interlocked.Exchange(ref _modelRebuildNoticeWritten, 1) == 0)
		{
			DiagnosticsLog.Write(LogCategory.Export, "MODEL REBUILD: regenerated terrain pages are written from the model because " + reason + "; fields the page readers do not model are not written (first page: " + subject + ")", LogLevel.Info, callerFile, callerMember, callerLine);
		}
		DiagnosticsLog.Write(LogCategory.Export, "MODEL REBUILD " + subject + ": " + reason, LogLevel.Trace, callerFile, callerMember, callerLine);
	}

	public static Dictionary<string, int> CountTags(string? text)
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
		if (string.IsNullOrEmpty(text))
		{
			return dictionary;
		}
		foreach (Match item in OpeningTag.Matches(text))
		{
			string value = item.Groups["name"].Value;
			dictionary[value] = dictionary.GetValueOrDefault(value) + 1;
		}
		return dictionary;
	}
}
