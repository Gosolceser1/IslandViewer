using System.Globalization;
using System.Text.RegularExpressions;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Where an Object Info value came from - taken from the run's live trace, never from a fixed label:
/// <list type="bullet">
/// <item>a row that names a game file is tagged with that file's last recorded operation of this run
/// (<c>[TRACE data/read ok at 1234 ms by PropScene.LoadPrpDocument]</c>), or <c>[NO TRACE for …]</c> when the run
/// recorded nothing for that exact path;</item>
/// <item>a row with its own source tag (<c>[GPU …]</c>, <c>[EXE …]</c>, <c>[TRACE …]</c>) keeps it;</item>
/// <item>any other row is <c>[VIEWER STATE]</c>: the viewer's own runtime value at the click.</item>
/// </list>
/// </summary>
internal static partial class Provenance
{
	[GeneratedRegex(@"data/[\w./\-]+?\.(dds|tmc|ctt|xml|cfg|prp|brp|rdm|psd|png|tga|a7m|a7minfo|fxo|rdp|ifo|fc|cdf)(\|rd3d\.data)?", RegexOptions.IgnoreCase)]
	private static partial Regex GamePath();

	private static readonly string[] OwnTags = ["[GPU", "[EXE", "[TRACE", "[NO TRACE", "[VIEWER", "[DATA", "[DERIVED", "[UNSOURCED", "[height pages]", "[GAME FILE"];

	/// <summary>" - read ok at N ms by X" for <paramref name="file"/>'s last load in this run, or " - NO READ TRACE" when none was recorded.</summary>
	public static string ReadNote(string file)
	{
		IReadOnlyList<Log.TraceRecord> records = Log.TraceFor(file);
		if (records.Count == 0)
		{
			return " - NO READ TRACE";
		}
		Log.TraceRecord r = records[^1];
		return string.Create(CultureInfo.InvariantCulture, $" - {r.Category}/{r.Op} {r.Result} at {r.AtMs:0} ms{(r.Caller.Length > 0 ? " by " + r.Caller : "")}");
	}

	/// <summary>The island the viewer opened (set where the scene is loaded, Program.Viewer); null before.</summary>
	public static string? ViewedIsland { get; set; }

	/// <summary>The viewed island's document with its read in this run, or a NOT FOUND note. Never guessed from other reads.</summary>
	public static string IslandDocument() => ViewedIsland is { Length: > 0 } island
		? island + ReadNote(island)
		: "the island document (NOT FOUND: the viewer recorded no opened island)";


	/// <summary>Tags every value row from the live trace (see the class summary).</summary>
	public static List<InfoEntry> Tag(IReadOnlyList<InfoEntry> entries)
	{
		List<InfoEntry> result = new(entries.Count);
		foreach (InfoEntry entry in entries)
		{
			if (entry.Kind is InfoLineKind.Title or InfoLineKind.Section or InfoLineKind.Tree || OwnTags.Any(tag => entry.Value.Contains(tag, StringComparison.Ordinal)))
			{
				result.Add(entry);
				continue;
			}
			Match path = GamePath().Match(entry.Term + " " + entry.Value);
			// No source given by the row's builder and no game path in it: say so, instead of passing it off as viewer state.
			string tag = "[UNSOURCED: the panel records no source for this value]";
			if (path.Success)
			{
				string named = path.Value.Replace('\\', '/');
				IReadOnlyList<Log.TraceRecord> records = Log.TraceFor(named);
				if (records.Count == 0)
				{
					// The engine opens an authored texture name through its name rule (FUN_141ec11f0: "<stem>_0.dds", else the
					// named file), so the read is recorded under the resolved name; look that up before reporting no trace.
					int dot = named.LastIndexOf('.');
					string stem = dot > 0 ? named[..dot] : named;
					foreach (string resolved in new[] { stem + "_0.dds", stem + ".dds" })
					{
						if (!resolved.Equals(named, StringComparison.OrdinalIgnoreCase) && Log.TraceFor(resolved) is { Count: > 0 } hit)
						{
							records = hit;
							break;
						}
					}
				}
				if (records.Count == 0)
				{
					tag = $"[NO TRACE for {path.Value}]";
				}
				else
				{
					Log.TraceRecord r = records[^1];
					tag = string.Create(CultureInfo.InvariantCulture, $"[TRACE {r.Category}/{r.Op} {r.Result} at {r.AtMs:0} ms{(r.Caller.Length > 0 ? " by " + r.Caller : "")}]");
				}
			}
			result.Add(entry with { Value = $"{entry.Value} {tag}" });
		}
		return result;
	}
}
