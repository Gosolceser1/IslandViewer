using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace IslandEditor.Core.Logging;

/// <summary>Subsystem grouping, panel rows and the report.md builder.</summary>
public static partial class Log
{
	// ------------------------------------------------------------------ organised report

	private const string OtherSubsystem = "Other (uncoded)";

	/// <summary>
	/// Subsystem of a record code, for grouping only. The codes are assigned by
	/// <see cref="OmissionCode"/> / <see cref="NotFoundCode"/>; this orders them for reading.
	/// </summary>
	/// <summary>The F1 log group of a record code (public form of <see cref="Subsystem"/>).</summary>
	public static string SubsystemOf(string code) => Subsystem(code);

	internal static string Subsystem(string code)
	{
		if (code.StartsWith("CLAMP-", StringComparison.Ordinal) || code.StartsWith("INV-", StringComparison.Ordinal)) return "Checks and metrics";
		string c = code.Length > 3 ? code[3..] : code;
		if (c.StartsWith("TERRAIN", StringComparison.Ordinal) || c is "MESH-PAGE" or "HEIGHT-PAGE" or "NORMAL-PAGE" or "CLIFF" or "TINT") return "Terrain";
		if (c is "MATERIAL" or "DIFFUSE-ENABLED" or "ALPHAREF" or "METALLIC-AO" or "GLOSS-GLOW") return "Materials";
		if (c.StartsWith("PROP", StringComparison.Ordinal) || c.StartsWith("PLACEMENT", StringComparison.Ordinal)
			|| c is "NONDRAWABLE" or "CLOTH" or "SKINNED" or "CUTOUT-VOLUME" or "START-INVISIBLE" or "FLOWERS" or "FEEDBACK" or "CFG-ELEMENT" or "CFG-SCALE" or "CFG-RENDERFLAGS" or "MODEL-GLASS" or "DECAL") return "Props and placement";
		if (c.StartsWith("WATER", StringComparison.Ordinal)) return "Water";
		if (c is "SHADOW") return "Shadows";
		if (c is "SKY" or "ATMOSPHERE" or "AMBIENT-FIELD") return "Sky, atmosphere, light";
		if (c is "BLOOM" or "POST") return "Post effects";
		if (c is "CAMERA") return "Camera";
		if (c is "AUDIO" or "PARTICLES") return "Content not consumed";
		return OtherSubsystem;
	}

	private static readonly string[] SubsystemOrder =
	[
		"Checks and metrics", "Terrain", "Materials", "Props and placement", "Water", "Shadows",
		"Sky, atmosphere, light", "Post effects", "Camera", "Content not consumed", OtherSubsystem,
	];

	private static int SubsystemRank(string name)
	{
		int i = Array.IndexOf(SubsystemOrder, name);
		return i < 0 ? 99 : i;
	}

	/// <summary>
	/// Live grouped rows for the log panel (F5): needs-attention codes first, then one row per
	/// subsystem with its codes by count. <c>Attention</c> marks rows that are not known omissions.
	/// </summary>
	public static IReadOnlyList<(string Text, bool Attention)> GroupedRows()
	{
		var rows = new List<(string, bool)>();
		foreach (var (code, count) in CodeCounts
			.Where(p => p.Key.StartsWith("NF-", StringComparison.Ordinal) || p.Key.StartsWith("CLAMP-", StringComparison.Ordinal) || CodeLevelErrors.ContainsKey(p.Key))
			.OrderBy(p => p.Key))
		{
			string first = CodeSamples.TryGetValue(code, out var q) && q.TryPeek(out string? t) ? t : "";
			rows.Add(($"! {code} x{count}  {first}", true));
		}
		foreach (string name in FailedInvariants.Keys.Order())
		{
			rows.Add(($"! invariant failed: {name}", true));
		}
		foreach (var group in CodeCounts
			.Where(p => p.Key.StartsWith("RO-", StringComparison.Ordinal))
			.GroupBy(p => Subsystem(p.Key))
			.OrderBy(g => SubsystemRank(g.Key)))
		{
			rows.Add(($"{group.Key,-24} {group.Sum(p => p.Value),4}  " +
				string.Join("  ", group.OrderByDescending(p => p.Value).Select(p => $"{p.Key[3..]} x{p.Value}")), false));
		}
		return rows;
	}

	/// <summary>
	/// Lines per subsystem, in report order: <c>Attention</c> counts NF-/CLAMP-/error-level codes,
	/// <c>Omissions</c> counts RO- codes. Shared by report.md, summary.json and the log views.
	/// </summary>
	public static IReadOnlyList<LogSubsystemCount> SubsystemCounts()
	{
		return CodeCounts
			.GroupBy(p => Subsystem(p.Key))
			.OrderBy(g => SubsystemRank(g.Key))
			.Select(g => new LogSubsystemCount(
				g.Key,
				g.Where(p => IsAttention(p.Key)).Sum(p => p.Value),
				g.Where(p => !IsAttention(p.Key)).Sum(p => p.Value),
				g.Count()))
			.ToList();
	}

	private static bool IsAttention(string code) =>
		code.StartsWith("NF-", StringComparison.Ordinal) || code.StartsWith("CLAMP-", StringComparison.Ordinal) || CodeLevelErrors.ContainsKey(code);

	/// <summary>Human report: problems first, then the load timeline, metrics, and omissions by subsystem.</summary>
	private static string BuildReport(List<string> lint)
	{
		var b = new StringBuilder();
		double wall = Stopwatch.GetElapsedTime(_islandStart).TotalMilliseconds;
		int Kind(string k) => KindCounts.TryGetValue(k, out int n) ? n : 0;
		b.AppendLine($"# Viewer run {DebugLog.SessionId} - {(_island.Length > 0 ? _island : "(no island)")}");
		b.AppendLine();
		b.AppendLine($"result **{_result}**, wall {wall / 1000:0.0} s, written {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
		b.AppendLine();
		b.AppendLine("| errors | not found | omissions | clamped | invariants failed | info |");
		b.AppendLine("|---:|---:|---:|---:|---:|---:|");
		b.AppendLine($"| {Kind("Error")} | {Kind("NotFound")} | {Kind("Omission")} | {Kind("Clamped")} | {FailedInvariants.Count} | {Kind("Info")} |");
		b.AppendLine();

		if (SubsystemCounts() is { Count: > 0 } subsystems)
		{
			b.AppendLine("| subsystem | needs attention | omissions | codes |");
			b.AppendLine("|---|---:|---:|---:|");
			foreach (LogSubsystemCount s in subsystems)
			{
				b.AppendLine($"| {s.Name} | {(s.Attention > 0 ? $"**{s.Attention}**" : "0")} | {s.Omissions} | {s.Codes} |");
			}
			b.AppendLine();
		}

		b.AppendLine("## 1. Needs attention");
		b.AppendLine();
		int attention = 0;
		foreach (var (name, detail) in FailedInvariants.OrderBy(p => p.Key))
		{
			b.AppendLine($"- **invariant failed** `{name}`: {detail}");
			attention++;
		}
		foreach (var (code, count) in CodeCounts
			.Where(p => p.Key.StartsWith("NF-", StringComparison.Ordinal) || p.Key.StartsWith("CLAMP-", StringComparison.Ordinal) || CodeLevelErrors.ContainsKey(p.Key))
			.OrderBy(p => p.Key))
		{
			string first = CodeSamples.TryGetValue(code, out var q) && q.TryPeek(out string? t) ? t : "";
			b.AppendLine($"- `{code}` x{count}: {first}");
			attention++;
		}
		foreach (string l in lint)
		{
			b.AppendLine($"- lint: {l}");
			attention++;
		}
		if (CodeCounts.Keys.Any(k => Subsystem(k) == OtherSubsystem))
		{
			b.AppendLine($"- uncoded records exist (see section 4, '{OtherSubsystem}'): give them a code so they group");
			attention++;
		}
		if (attention == 0)
		{
			b.AppendLine("- nothing: no errors, no missing data, no failed invariants.");
		}
		b.AppendLine();

		if (StageSnapshot() is { Count: > 0 } stages)
		{
			b.AppendLine("## 2. Load timeline (slowest first; stages nest, shares are of wall time)");
			b.AppendLine();
			b.AppendLine("| stage | ms | share | |");
			b.AppendLine("|---|---:|---:|---|");
			foreach (var (stage, ms) in stages.OrderByDescending(p => p.Value))
			{
				double share = wall > 0 ? ms / wall : 0;
				b.AppendLine($"| {stage.Replace("stage:", "")} | {ms:0} | {share:P0} | {new string('#', (int)Math.Round(Math.Clamp(share, 0, 1) * 30))} |");
			}
			b.AppendLine();
		}

		if (!Metrics.IsEmpty)
		{
			b.AppendLine("## 3. Metrics");
			b.AppendLine();
			foreach (var (name, value) in Metrics.OrderBy(p => p.Key))
			{
				b.AppendLine($"- `{name}` = {value:0.####}");
			}
			b.AppendLine();
		}

		b.AppendLine("## 4. Known omissions by subsystem (features the viewer does not do yet)");
		b.AppendLine();
		foreach (var group in CodeCounts
			.Where(p => p.Key.StartsWith("RO-", StringComparison.Ordinal) || Subsystem(p.Key) == OtherSubsystem)
			.GroupBy(p => Subsystem(p.Key))
			.OrderBy(g => SubsystemRank(g.Key)))
		{
			b.AppendLine($"### {group.Key} - {group.Sum(p => p.Value)} line(s), {group.Count()} code(s)");
			b.AppendLine();
			foreach (var (code, count) in group.OrderByDescending(p => p.Value).ThenBy(p => p.Key))
			{
				b.AppendLine($"- `{code}` x{count}");
				if (CodeSamples.TryGetValue(code, out var samples))
				{
					foreach (string sample in samples)
					{
						b.AppendLine($"  - {sample.Replace("RenderOmission  ", "")}");
					}
				}
			}
			b.AppendLine();
		}

		if (!Suppressed.IsEmpty)
		{
			b.AppendLine("## 5. Repeats collapsed in the text log");
			b.AppendLine();
			foreach (var (key, count) in Suppressed.OrderByDescending(p => p.Value))
			{
				b.AppendLine($"- {count} more like: {(KeySample.TryGetValue(key, out string? s2) ? s2 : key)}");
			}
			b.AppendLine();
		}
		AppendReportSections(b);
		b.AppendLine("Files: `events.jsonl` (every record), `summary.json` (machine counts), `report.md` (this).");
		return b.ToString();
	}
}

/// <summary>Record lines of one subsystem: needs-attention codes and known omissions.</summary>
public readonly record struct LogSubsystemCount(string Name, int Attention, int Omissions, int Codes);
