using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 placement ledger. Every placement the island's <c>gamedata</c> declares (every
/// <c>AreaObjectManager/*/objects</c> entry) gets one record with the last loader stage it reached and the reason code
/// it stopped with, plus what its parts did (drawn, held by a state gate, invisible at start, no draw model, cutout) and
/// how many feedback actors it drew. Street cells (<c>WorldManager/StreetMap/StreetID</c>) get one record per street id.
/// Written to <c>placements.jsonl</c> in the run folder, summarised as one coded line per (stage, code) and as a
/// per-template table in report.md. Stages: <c>read</c> (the gamedata entry) -> <c>resolved</c> (assets.xml and the
/// .cfg chain) -> <c>built</c> (draw instances created; every built model is uploaded with the scene). Per-frame
/// culling (frustum, distance, screen size) is not attributed per object here.
/// </summary>
internal static class PlacementLedgerLog
{
	/// <summary>Query for <c>--why</c>: print the records whose GUID, asset name, template or config contains it.</summary>
	public static string? Why { get; set; }

	/// <summary>What the parts of one placement (and its feedback actors) did in the build stage.</summary>
	public sealed class Tally
	{
		public int Parts;
		public int DrawnParts;
		public int Held;
		public int InvisibleAtStart;
		public int NoDrawModel;
		public int Cutout;
		public int Actors;
		public int ActorDraws;
		public string? Example;
	}

	/// <summary>Codes that describe the engine's own behaviour (the object is not shown in a loaded game either).</summary>
	private static readonly HashSet<string> EngineCodes = new(StringComparer.Ordinal) { "PL-EDITOR-ONLY", "PL-INVISIBLE-ON-LOAD", "PL-NO-ASSET", "PL-DRAWN" };

	/// <summary>Codes that are a data or reader failure rather than a feature the viewer lacks.</summary>
	private static readonly HashSet<string> FailureCodes = new(StringComparer.Ordinal) { "PL-NO-GUID", "PL-NO-GRAPHIC", "PL-BAD-POSITION", "PL-BAD-DIRECTION", "PL-UNRESOLVED", "PL-FILE-MISSING" };

	private sealed record Final(PlacementLedgerRecord Record, string Stage, string Code, string Reason, Tally? Tally);

	public static void Write(IslandScene scene, List<PlacementLedgerRecord> records, Dictionary<int, Tally> tallies)
	{
		List<Final> finals = records.OrderBy(record => record.Index).Select(record => Finish(record, tallies.GetValueOrDefault(record.Index))).ToList();
		_byIndex = finals.GroupBy(final => final.Record.Index).ToDictionary(group => group.Key, group => group.First());
		List<(string Id, int Cells)> streets = StreetCells(scene);
		int declared = scene.GameData.StaticPlacements.Count;
		if (finals.Count != declared)
		{
			Log.NotFound("NF-PLACEMENT", "placement.ledger.count", $"placement ledger: {declared} placement(s) declared, {finals.Count} ledger record(s): {declared - finals.Count} reach no outcome");
		}

		string? path = Log.RunDirectory is { } directory ? Path.Combine(directory, "placements.jsonl") : null;
		if (path != null)
		{
			using StreamWriter writer = new(path, append: false, new UTF8Encoding(false));
			foreach (Final final in finals)
			{
				writer.WriteLine(JsonSerializer.Serialize(RecordObject(final)));
			}
			foreach ((string id, int cells) in streets)
			{
				writer.WriteLine(JsonSerializer.Serialize(new
				{
					kind = "street",
					streetId = id,
					cells,
					stage = "read",
					code = "PL-STREET",
					reason = "WorldManager/StreetMap/StreetID cells with this id; the viewer has no street pass",
				}));
			}
			Log.Output("placements", path);
		}

		// One coded line per (stage, code), with the count and the first examples. Never one line per object.
		foreach (IGrouping<(string Stage, string Code), Final> group in finals.GroupBy(final => (final.Stage, final.Code)).OrderByDescending(group => group.Count()))
		{
			string examples = string.Join("; ", group.Take(3).Select(final => $"{final.Record.Guid} {final.Record.AssetName ?? final.Record.Template ?? "?"}: {Short(final.Reason)}"));
			string text = $"placement ledger {group.Key.Code} at stage {group.Key.Stage}: {group.Count():N0} placement(s), e.g. {examples}";
			if (EngineCodes.Contains(group.Key.Code))
			{
				Log.Info("placement.ledger." + group.Key.Code, text);
			}
			else if (FailureCodes.Contains(group.Key.Code))
			{
				Log.NotFound("NF-" + group.Key.Code, "placement.ledger." + group.Key.Code, text);
			}
			else
			{
				Log.Omission("RO-" + group.Key.Code, "placement.ledger." + group.Key.Code, text);
			}
		}
		foreach ((string id, int cells) in streets)
		{
			Log.Omission("RO-PL-STREET", "placement.ledger.street." + id,
				$"placement ledger PL-STREET: street id {id} covers {cells:N0} StreetMap cell(s) (WorldManager/StreetMap/StreetID); the viewer has no street pass, so none is drawn");
		}

		int drawn = finals.Count(final => final.Code is "PL-DRAWN" or "PL-DRAWN-PARTIAL");
		Log.Info("placement.ledger", $"placement ledger: {declared:N0} declared, {finals.Count:N0} recorded, {drawn:N0} drawn (any part), {finals.Count - drawn:N0} not drawn; "
			+ $"{streets.Sum(street => street.Cells):N0} street cell(s) in {streets.Count} id(s) not drawn" + (path != null ? $" -> {path}" : ""));
		Log.SetReportSection("6. Placement ledger", ReportTable(finals, streets));

		if (Why is { Length: > 0 } query)
		{
			List<Final> hits = finals.Where(final => Matches(final, query)).ToList();
			Console.WriteLine($"why      '{query}': {hits.Count} ledger record(s)");
			foreach (Final final in hits)
			{
				Console.WriteLine("why      " + JsonSerializer.Serialize(RecordObject(final)));
			}
			foreach ((string id, int cells) in streets.Where(street => query.Contains("street", StringComparison.OrdinalIgnoreCase) || street.Id == query))
			{
				Console.WriteLine($"why      street id {id}: {cells:N0} cell(s), PL-STREET (no street pass)");
			}
		}
	}

	/// <summary>The record's final outcome: a resolved placement is drawn, partly drawn, or stops at the build stage.</summary>
	private static Final Finish(PlacementLedgerRecord record, Tally? tally)
	{
		if (record.Code is not ("PL-RESOLVED" or "PL-FEEDBACK-OBJECT" or "PL-DECAL-TERRAIN"))
		{
			return new Final(record, record.Stage, record.Code, record.Reason, tally);
		}
		if (tally == null)
		{
			return new Final(record, "resolved", "PL-NOT-BUILT", "resolved, but no build pass reached it", null);
		}
		bool anyDrawn = tally.DrawnParts + tally.ActorDraws > 0;
		bool anyLost = tally.Held + tally.InvisibleAtStart + tally.NoDrawModel > 0;
		if (anyDrawn)
		{
			return anyLost
				? new Final(record, "built", "PL-DRAWN-PARTIAL", $"{tally.Held} entr(ies) held by a state gate, {tally.InvisibleAtStart} invisible at start, {tally.NoDrawModel} without a draw model; first: {tally.Example}", tally)
				: new Final(record, "built", "PL-DRAWN", "every part built", tally);
		}
		if (tally.Cutout > 0 && !anyLost)
		{
			return new Final(record, "built", "PL-CUTOUT-ONLY", "only cutout volumes (handed to the cutout pass)", tally);
		}
		return new Final(record, "built", tally.Held > 0 ? "PL-ALL-HELD" : tally.InvisibleAtStart > 0 ? "PL-ALL-INVISIBLE" : "PL-NO-DRAW-MODEL",
			tally.Example ?? (tally.Parts == 0 ? "the graphic has no part for this object state" : "no part produced a draw model"), tally);
	}

	private static Dictionary<int, Final> _byIndex = new();

	/// <summary>
	/// The ledger record of one placement as the inspector shows it (the same fields <c>--why</c> prints), or null
	/// when the last ledger written holds no record with that placement index.
	/// </summary>
	public static IReadOnlyList<(string Term, string Value)>? Describe(int placementIndex)
	{
		if (!_byIndex.TryGetValue(placementIndex, out Final? final))
		{
			return null;
		}
		PlacementLedgerRecord r = final.Record;
		List<(string, string)> rows =
		[
			("index", r.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)),
			("guid", r.Guid ?? "(none)"),
			("template", r.Template ?? "(none)"),
			("asset name", r.AssetName ?? "(none)"),
			("container", r.Container ?? "(none)"),
			("variation", r.Variation ?? "(none)"),
			("config", r.ConfigPath ?? "(none)"),
			("final stage", final.Stage),
			("code", final.Code),
			("reason", final.Reason),
		];
		if (final.Tally is { } t)
		{
			rows.Add(("parts", $"declared {t.Parts}   drawn {t.DrawnParts}   held {t.Held}   invisible at start {t.InvisibleAtStart}   no draw model {t.NoDrawModel}   cutout {t.Cutout}   actors {t.Actors}   actor draws {t.ActorDraws}"));
		}
		return rows;
	}

	private static object RecordObject(Final final) => new
	{
		kind = "placement",
		index = final.Record.Index,
		guid = final.Record.Guid,
		container = final.Record.Container,
		template = final.Record.Template,
		name = final.Record.AssetName,
		variation = final.Record.Variation,
		position = final.Record.Position,
		config = final.Record.ConfigPath,
		stage = final.Stage,
		code = final.Code,
		reason = final.Reason,
		parts = final.Tally is { } t
			? new { declared = t.Parts, drawn = t.DrawnParts, held = t.Held, invisibleAtStart = t.InvisibleAtStart, noDrawModel = t.NoDrawModel, cutout = t.Cutout, actors = t.Actors, actorDraws = t.ActorDraws }
			: null,
	};

	private static bool Matches(Final final, string query) =>
		string.Equals(final.Record.Guid, query, StringComparison.Ordinal)
		|| (final.Record.AssetName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
		|| (final.Record.Template?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
		|| (final.Record.ConfigPath?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
		|| string.Equals(final.Code, query, StringComparison.OrdinalIgnoreCase);

	private static string ReportTable(List<Final> finals, List<(string Id, int Cells)> streets)
	{
		StringBuilder b = new();
		b.AppendLine("Every declared placement (`placements.jsonl` holds one record each). Stages: read -> resolved -> built.");
		b.AppendLine();
		b.AppendLine("| template | declared | drawn | partial | lost | codes |");
		b.AppendLine("|---|---:|---:|---:|---:|---|");
		foreach (IGrouping<string, Final> group in finals.GroupBy(final => final.Record.Template ?? "(no asset record)")
			.OrderByDescending(group => group.Count(final => final.Code is not ("PL-DRAWN" or "PL-DRAWN-PARTIAL"))).ThenByDescending(group => group.Count()))
		{
			int full = group.Count(final => final.Code == "PL-DRAWN");
			int partial = group.Count(final => final.Code == "PL-DRAWN-PARTIAL");
			string codes = string.Join(", ", group.GroupBy(final => final.Code).OrderByDescending(code => code.Count()).Select(code => $"{code.Key} x{code.Count()}"));
			b.AppendLine($"| {group.Key} | {group.Count()} | {full} | {partial} | {group.Count() - full - partial} | {codes} |");
		}
		foreach ((string id, int cells) in streets)
		{
			b.AppendLine($"| street id {id} (StreetMap cells) | {cells} | 0 | 0 | {cells} | PL-STREET x{cells} |");
		}
		b.AppendLine();
		b.AppendLine("| stage | code | placements |");
		b.AppendLine("|---|---|---:|");
		foreach (IGrouping<(string Stage, string Code), Final> group in finals.GroupBy(final => (final.Stage, final.Code)).OrderByDescending(group => group.Count()))
		{
			b.AppendLine($"| {group.Key.Stage} | {group.Key.Code} | {group.Count()} |");
		}
		return b.ToString();
	}

	/// <summary>Non-zero <c>WorldManager/StreetMap/StreetID</c> cells grouped by street id (0 = no street).</summary>
	private static List<(string Id, int Cells)> StreetCells(IslandScene scene)
	{
		XElement? root = scene.GameData.Xml?.Root;
		if (root == null)
		{
			return [];
		}
		return root.DescendantsAndSelf("WorldManager").Elements("StreetMap").Elements("StreetID")
			.SelectMany(streetId => (streetId.Element("val")?.Value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
			.Where(value => value != "0")
			.GroupBy(value => value, StringComparer.Ordinal)
			.OrderByDescending(group => group.Count())
			.Select(group => (group.Key, group.Count()))
			.ToList();
	}

	private static string Short(string text) => text.Length > 160 ? text[..160] + "..." : text;
}
