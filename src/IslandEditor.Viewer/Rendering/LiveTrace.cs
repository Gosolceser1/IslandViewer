using System.Globalization;
using System.Text.RegularExpressions;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The LIVE TRACE section of a click report: for every game file the report names, this run's recorded operations on
/// it (find / probe / read / resolve / decode / upload), with result, loading stage, status, size, time and caller, from
/// the trace writer's per-file index (<see cref="Log.TraceFor"/>). It replaces the load-time log text a click used to
/// list: nothing here is a canned sentence - every row is an operation that happened.
/// </summary>
internal static partial class LiveTrace
{
	[GeneratedRegex(@"data/[\w./\-]+?\.(dds|tmc|ctt|xml|cfg|prp|brp|rdm|psd|png|tga|a7m|a7minfo|fxo|rdp|ifo|fc|cdf|rd3d\.data)(\|rd3d\.data)?", RegexOptions.IgnoreCase)]
	private static partial Regex GamePath();

	public static List<InfoEntry> Append(IReadOnlyList<InfoEntry> entries)
	{
		List<InfoEntry> result = [.. entries, InfoEntry.Section("LIVE TRACE (this run's operations on the files above)")];
		SortedSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
		foreach (InfoEntry entry in entries)
		{
			foreach (Match match in GamePath().Matches(entry.Term + " " + entry.Value))
			{
				paths.Add(match.Value.Replace('\\', '/'));
			}
		}
		int traced = 0;
		foreach (string path in paths)
		{
			IReadOnlyList<Log.TraceRecord> records = Log.TraceFor(path);
			if (records.Count == 0)
			{
				// A .psd / .png name is an authoring name the resolver maps to <stem>_N.dds; its own trace is the resolve row.
				result.Add(new InfoEntry(InfoLineKind.Note, path, "no operation of this run on this exact path", "trace"));
				continue;
			}
			traced++;
			foreach (Log.TraceRecord r in records)
			{
				string text = string.Create(CultureInfo.InvariantCulture,
					$"{r.Category}/{r.Op} {r.Result} -> {r.Status} [{r.Stage}] at {r.AtMs:0} ms{(r.Bytes >= 0 ? $", {r.Bytes:N0} B" : "")}{(r.Ms > 0 ? $", {r.Ms:0.##} ms" : "")}{(r.Caller.Length > 0 ? $", by {r.Caller}" : "")}{(r.Detail.Length > 0 ? " | " + r.Detail : "")} [TRACE]");
				InfoLineKind kind = Log.IsTraceFailure(r.Result) ? InfoLineKind.Error : r.Result is "ok" or "absent" or "to-gpu" or "Split" or "AsNamed" or "Primary" or "CompanionOnly" or "fixed" or "adapt" ? InfoLineKind.Ok : InfoLineKind.Note;
				result.Add(new InfoEntry(kind, path, text, r.Stage));
			}
		}
		if (paths.Count == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "files", "the report names no game file path", "trace"));
		}
		else
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "files", $"{paths.Count} file(s) named, {traced} with recorded operations in this run", "trace"));
		}
		return result;
	}
}
