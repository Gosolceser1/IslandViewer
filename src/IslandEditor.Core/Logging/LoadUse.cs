using System.Collections.Concurrent;

namespace IslandEditor.Core.Logging;

/// <summary>
/// "Resolved" is not "loaded": a resolver can answer green for a file no pass ever reads, so the object draws without it
/// and nothing fails. This registry pairs every resolved file with the full reads of the run and reports the ones that
/// were resolved but never read (<c>NF-RESOLVED-NOT-LOADED</c>), with the declared name that requested each.
/// </summary>
public static class LoadUse
{
	private static readonly ConcurrentDictionary<string, string> Resolved = new(StringComparer.OrdinalIgnoreCase);
	private static readonly ConcurrentDictionary<string, byte> Read = new(StringComparer.OrdinalIgnoreCase);

	private static string Key(string path) => path.Replace('\\', '/');

	/// <summary>A resolver answered <paramref name="path"/> for the declared name <paramref name="requestedAs"/>.</summary>
	public static void MarkResolved(string path, string requestedAs) => Resolved.TryAdd(Key(path), requestedAs);

	/// <summary>A full read (not a header scan) of <paramref name="path"/> succeeded.</summary>
	public static void MarkRead(string path) => Read.TryAdd(Key(path), 0);

	/// <summary>Logs every resolved-but-never-read file once per <paramref name="when"/> (e.g. "at load end", "at exit").</summary>
	public static int Report(string when)
	{
		List<KeyValuePair<string, string>> unused = Resolved.Where(pair => !Read.ContainsKey(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
		if (unused.Count == 0)
		{
			Log.Info("loaduse." + when, $"load use {when}: every one of the {Resolved.Count:N0} resolved file(s) was read in full");
			return 0;
		}
		Log.NotFound("NF-RESOLVED-NOT-LOADED", "loaduse." + when,
			$"load use {when}: {unused.Count:N0} of {Resolved.Count:N0} resolved file(s) were never read in full - the resolver answered, but no pass loaded them, so their objects draw without them: "
			+ string.Join("; ", unused.Take(40).Select(pair => $"{pair.Key} (for {pair.Value})"))
			+ (unused.Count > 40 ? $"; ... {unused.Count - 40} more" : ""));
		return unused.Count;
	}
}
