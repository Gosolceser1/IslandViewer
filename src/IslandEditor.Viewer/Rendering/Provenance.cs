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

	private static readonly string[] OwnTags = ["[GPU", "[EXE", "[TRACE", "[NO TRACE", "[VIEWER"];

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
			string tag = "[VIEWER STATE]";
			if (path.Success)
			{
				IReadOnlyList<Log.TraceRecord> records = Log.TraceFor(path.Value.Replace('\\', '/'));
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
