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

/// <summary>How sure a record's claim is. <see cref="Unset"/> means "not annotated" and serializes as null.</summary>
public enum Confidence
{
	Unset,
	Verified,
	Inferred,
	Unknown,
}

/// <summary>
/// Structured event log: one JSONL record per line, written next to the text log.
///
/// <para>
/// The text log stays the human view; this is the machine view. Each record carries the same
/// severity, kind, module and source the text line has, plus a stable <c>key</c> derived from the
/// call site and the interpolated template, a stable <c>code</c> for grouping, and an optional
/// <c>confidence</c> and <c>evidence</c> list for reverse-engineering claims.
/// </para>
///
/// <para>
/// Producers only enqueue; one background task serializes. <see cref="FlushSync"/> drains the
/// channel on exit and in the crash path, so a run that dies still leaves the records it emitted.
/// Repeated text lines are capped per key (<see cref="TextCap"/>) in the human log only; the JSONL
/// always gets every record, and errors are never suppressed.
/// </para>
/// </summary>
public static partial class Log
{
	private sealed record Record(
		string Ts,
		string Session,
		string Island,
		string Level,
		string Kind,
		string Module,
		string Source,
		string Key,
		string Text,
		string? Member,
		string? File,
		string? Template,
		double Ms,
		string? Code,
		string? Confidence,
		string[]? Evidence,
		double? Value = null,
		string[]? Items = null);

	/// <summary>Text-log lines printed per key before repeats are suppressed. 0, the default, prints every line.</summary>
	public static int TextCap { get; set; }

	private const int TemplateStoreLimit = 200;
	private const int CodeScanLimit = 120;

	private static readonly object Gate = new();
	private static Channel<Record>? _channel;
	private static Task? _writer;
	private static string? _runDirectory;
	private static string _island = "";
	private static long _islandStart = Stopwatch.GetTimestamp();
	private static int _dropped;
	private static int _summaryWritten;
	private static int _flushed;
	private static string _result = "running";

	private static readonly ConcurrentDictionary<string, int> KindCounts = new();
	private static readonly ConcurrentDictionary<string, int> KeyCounts = new();
	private static readonly ConcurrentDictionary<string, int> CodeCounts = new();
	private static readonly ConcurrentDictionary<string, int> ConfidenceCounts = new();
	private static readonly ConcurrentDictionary<string, int> Suppressed = new();
	private static readonly ConcurrentDictionary<string, string> KeySample = new();
	private static readonly ConcurrentDictionary<string, double> StageTotals = new();

	/// <summary>Stages recorded before an island begins; kept across <see cref="BeginIsland"/>.</summary>
	private static readonly ConcurrentDictionary<string, double> ProcessStageTotals = new();
	private static readonly ConcurrentDictionary<string, double> Metrics = new();
	private static readonly ConcurrentDictionary<string, string> FailedInvariants = new();
	private static readonly ConcurrentDictionary<string, string> RunInfo = new();
	private static readonly ConcurrentDictionary<string, string> Outputs = new();
	// Up to three distinct sample texts per code, for the grouped report.
	private static readonly ConcurrentDictionary<string, ConcurrentQueue<string>> CodeSamples = new();
	private static readonly ConcurrentDictionary<string, int> CodeLevelErrors = new();

	/// <summary>Directory holding this run's <c>events.jsonl</c>, <c>run.json</c> and <c>summary.json</c>, or null.</summary>
	public static string? RunDirectory => _runDirectory;

	public static string Island
	{
		get => _island;
		set => _island = value ?? "";
	}

	// ------------------------------------------------------------------ text-log cap

	/// <summary>
	/// True when the human line for <paramref name="key"/> should print. Errors always print; other
	/// levels print the first <see cref="TextCap"/> occurrences and are counted after that.
	/// </summary>
	/// <summary>(code, key, text) already recorded on this island; cleared by <see cref="BeginIsland"/>.</summary>
	private static readonly ConcurrentDictionary<string, byte> Recorded = new();

	/// <summary>
	/// A typed omission or NOT FOUND is a fact about the run, so an identical record (same code, key and
	/// text) is recorded once per island. Call sites inside the frame loop (shader-slot binds, per-draw
	/// paths) otherwise emitted one record per frame: RO-WATER-EFFECTS-VIS reached x15,512 in one session.
	/// Repeats are counted in <see cref="Suppressed"/> (report.md section 5), not emitted.
	/// </summary>
	private static bool IsRepeat(string code, string key, string text)
	{
		if (Recorded.TryAdd(code + "|" + key + "|" + text, 0))
		{
			return false;
		}
		Suppressed.AddOrUpdate(key, 1, (_, n) => n + 1);
		return true;
	}

	private static bool ShouldPrint(string key, string level)
	{
		if (TextCap <= 0 || level == "Error")
		{
			return true;
		}
		int seen = KeyCounts.TryGetValue(key, out int count) ? count : 0;
		if (seen < TextCap)
		{
			return true;
		}
		Suppressed.AddOrUpdate(key, 1, (_, n) => n + 1);
		return false;
	}

	// ------------------------------------------------------------------ legacy bridge

	/// <summary>
	/// One line from a <c>Console.WriteLine</c> call site. <paramref name="template"/> is the argument
	/// expression as written (the compiler supplies it), so the key is stable across runs even when
	/// the interpolated values change. Code, confidence and evidence are recovered from the text.
	/// </summary>
	public static void Legacy(string text, string member, string file, string template)
	{
		string normalized = NormalizeTemplate(template);
		string key = Key(file, member, normalized);
		string stored = normalized.Length > TemplateStoreLimit ? normalized[..TemplateStoreLimit] : normalized;

		LogKind kind = DebugLog.ClassifyText(text);
		string level = DebugLog.LevelForKind(kind).ToString();
		// The same gap printed again with the same text (a frame-loop call site) is one record per island.
		if (kind is LogKind.Omission or LogKind.NotFound && IsRepeat("legacy", key, text))
		{
			return;
		}
		// Cap only the repeated gaps (omissions / missing data). Informational tables such as the
		// material-map dominant ids share one template but carry distinct values, and collapsing them
		// hides the table rather than the noise.
		bool print = kind is LogKind.Omission or LogKind.NotFound ? ShouldPrint(key, level) : true;

		string ts;
		string levelOut, kindOut, module, source;
		if (DebugLog.Attached && print)
		{
			LogEntry entry = DebugLog.Note(text);
			ts = entry.Time.ToString("O", CultureInfo.InvariantCulture);
			levelOut = entry.Level.ToString();
			kindOut = entry.Kind.ToString();
			module = entry.ModuleName;
			source = entry.Source;
		}
		else
		{
			// Unattached modes (--dump-props, --probe, --list-islands) and suppressed repeats.
			if (!DebugLog.Attached && print)
			{
				global::System.Console.WriteLine(text);
			}
			(LogModule mod, string src, string _) = DebugLog.AttributeText(text);
			ts = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
			levelOut = level;
			kindOut = kind.ToString();
			module = DebugLog.ModuleName(mod);
			source = src;
		}

		Emit(new Record(
			ts, DebugLog.SessionId, _island, levelOut, kindOut, module, source,
			key, text, member, file, stored, 0,
			CodeFor(text), LegacyConfidence(text), LegacyEvidence(text)));
	}

	/// <summary>Collapses whitespace in the call-site expression. Full length: the key hashes all of it.</summary>
	private static string NormalizeTemplate(string template)
	{
		if (string.IsNullOrEmpty(template))
		{
			return "";
		}
		StringBuilder builder = new(template.Length);
		bool space = false;
		foreach (char c in template)
		{
			if (char.IsWhiteSpace(c))
			{
				space = builder.Length > 0;
				continue;
			}
			if (space)
			{
				builder.Append(' ');
				space = false;
			}
			builder.Append(c);
		}
		return builder.ToString();
	}

	// ------------------------------------------------------------------ typed API

	/// <summary>
	/// Typed omission. <paramref name="code"/> is the stable group (e.g. <c>RO-WATER-FFT</c>);
	/// <paramref name="evidence"/> lists addresses, shader lines or docs sections backing the claim.
	/// </summary>
	public static void Omission(string code, string key, string text,
		Confidence confidence = Confidence.Unset, params string[] evidence)
	{
		if (IsRepeat(code, key, text))
		{
			return;
		}
		if (ShouldPrint(key, "Warning"))
		{
			DebugLog.Note("RenderOmission  " + text, LogLevel.Warning, code, levelFromKind: true);
		}
		Emit(Event("Warning", "Omission", "rd3d", "CIslandViewer::Render", key, text, 0, code, confidence, evidence));
	}

	/// <summary>Compatibility overload: code inferred from the text. Migrate callers to the explicit form.</summary>
	public static void Omission(string key, string text) =>
		Omission(OmissionCode(text), key, text);

	/// <summary>
	/// Typed missing data. Defaults to Error; pass "Warning" for data whose absence is tolerated.
	/// Pass <paramref name="items"/> to collapse many misses into one event.
	/// </summary>
	public static void NotFound(string code, string key, string text, string level = "Error", params string[] items)
	{
		string line = items.Length == 0
			? "NOT FOUND  " + text
			: $"NOT FOUND  {text} ({items.Length}): {string.Join(", ", items)}";
		if (IsRepeat(code, key, line))
		{
			return;
		}
		if (ShouldPrint(key, level))
		{
			DebugLog.Note(line, ToLogLevel(level), code);
		}
		Emit(Event(level, "NotFound", "rdsdk", "CIslandViewer::Load", key, text, 0, code, Confidence.Unset,
			Array.Empty<string>(), items: items.Length == 0 ? null : items));
	}

	/// <summary>The text log prints the same severity the JSONL record carries.</summary>
	private static LogLevel ToLogLevel(string level) => level switch
	{
		"Warning" => LogLevel.Warning,
		"Notice" or "Info" => LogLevel.Notice,
		"Critical" => LogLevel.Critical,
		"Alert" => LogLevel.Alert,
		"Emergency" => LogLevel.Emergency,
		_ => LogLevel.Error,
	};

	/// <summary>Compatibility overload: code inferred from the text.</summary>
	public static void NotFound(string key, string text) =>
		NotFound(NotFoundCode(text), key, text);

	/// <summary>
	/// Data absent but handled by a documented engine default (e.g. "scale missing → 1.0").
	/// Notice level: expected, counted, never an error.
	/// </summary>
	public static void Defaulted(string code, string key, string text, int count = 1)
	{
		if (ShouldPrint(key, "Notice"))
		{
			DebugLog.Note("default  " + text);
		}
		Emit(Event("Notice", "Defaulted", "rdsdk", "CIslandViewer::Load", key, text, 0, code, Confidence.Unset,
			Array.Empty<string>(), value: count));
	}

	public static void Info(string key, string text)
	{
		DebugLog.Note(text);
		Emit(Event("Notice", "Info", "rd3d", "CIslandViewer", key, text, 0, null, Confidence.Unset, Array.Empty<string>()));
	}

	/// <summary>
	/// A number the summary should carry so baseline diffs catch drift (uncovered tiles, missing pages,
	/// exposure...). Last write wins. Optional bounds flag values pinned at a clamp.
	/// </summary>
	public static void Metric(string name, double value, double? min = null, double? max = null)
	{
		// Most callers pass a float widened to double (2.1f -> 2.0999999046325684); 7 significant
		// digits is all a float carries, so store that and keep baselines readable and stable.
		value = Tidy(value);
		Metrics[name] = value;
		// Metrics have their own summary section; a null code keeps them out of the codes table.
		Emit(Event("Notice", "Metric", "rd3d", "CIslandViewer", "metric:" + name,
			name, 0, null, Confidence.Unset, Array.Empty<string>(), value: value));
		string? bound =
			min.HasValue && OnBound(value, min.Value) ? "min" :
			max.HasValue && OnBound(value, max.Value) ? "max" : null;
		if (bound != null)
		{
			string shown = value.ToString("G6", CultureInfo.InvariantCulture);
			DebugLog.Note($"CLAMPED  {name} = {shown} sits on its {bound} bound", LogLevel.Warning);
			Emit(Event("Warning", "Clamped", "rd3d", "CIslandViewer", "clamped:" + name,
				$"{name} = {shown} pinned at its {bound} bound", 0, "CLAMP-" + name, Confidence.Verified,
				Array.Empty<string>(), value: value));
		}
	}

	private static double Tidy(double value) =>
		double.IsFinite(value) ? double.Parse(value.ToString("G7", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : value;

	private static bool OnBound(double value, double bound) =>
		Math.Abs(value - bound) <= 1e-5 * Math.Max(1.0, Math.Abs(bound));

	/// <summary>
	/// Asserts an invariant (e.g. <c>tris == 2*(g-1)^2</c>). A failure is an Error, logged once per
	/// name and listed in <c>summary.json</c>; passing checks cost nothing.
	/// </summary>
	public static bool Check(string name, bool ok, string detail)
	{
		if (ok || !FailedInvariants.TryAdd(name, detail))
		{
			return ok;
		}
		DebugLog.Note("INVARIANT FAILED  " + name + ": " + detail);
		Emit(Event("Error", "Invariant", "rd3d", "CIslandViewer", "invariant:" + name,
			detail, 0, "INV-" + name, Confidence.Verified, Array.Empty<string>()));
		return false;
	}

	private static Record Event(string level, string kind, string module, string source, string key, string text,
		double ms, string? code, Confidence confidence, string[] evidence, double? value = null, string[]? items = null) =>
		new(
			DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
			DebugLog.SessionId,
			_island,
			level,
			kind,
			module,
			source,
			key,
			text,
			null,
			null,
			null,
			ms,
			code,
			confidence == Confidence.Unset ? LegacyConfidence(text) : confidence.ToString().ToUpperInvariant(),
			evidence.Length > 0 ? evidence : LegacyEvidence(text),
			value,
			items);

	// ------------------------------------------------------------------ flush

	/// <summary>Drains the channel and prints the footer. Called on exit and from the crash path.</summary>
	public static void FlushSync()
	{
		// The crash path and ProcessExit both call this; print the footer once.
		if (Interlocked.Exchange(ref _flushed, 1) != 0)
		{
			return;
		}
		WriteSummary();
		var console = global::System.Console.Out;
		if (StageSnapshot() is { Count: > 0 } stages)
		{
			// Share of the island's wall time, not of the stage sum: stages nest (tint.total holds
			// tint.read and tint.decode+draw), so a stage-sum denominator double-counts.
			double total = Stopwatch.GetElapsedTime(_islandStart).TotalMilliseconds;
			console.WriteLine($"timing   run summary (wall {total:0} ms): " + string.Join("  ", stages
				.OrderByDescending(pair => pair.Value)
				.Select(pair => $"{pair.Key.Replace("stage:", "")} {pair.Value:0} ms ({(total > 0 ? pair.Value / total : 0):P0})")));
		}
		if (!Suppressed.IsEmpty)
		{
			foreach (var (key, count) in Suppressed.OrderByDescending(p => p.Value))
			{
				string sample = KeySample.TryGetValue(key, out string? s) ? s : key;
				console.WriteLine($"collapse suppressed {count} more lines like: {sample}");
			}
		}
		if (!FailedInvariants.IsEmpty)
		{
			console.WriteLine($"INVARIANTS FAILED  {FailedInvariants.Count}: {string.Join(", ", FailedInvariants.Keys.Order())}");
		}
		if (!CodeCounts.IsEmpty)
		{
			// One screen, grouped: what needs attention, then where the known gaps are.
			int nf = CodeCounts.Where(p => p.Key.StartsWith("NF-", StringComparison.Ordinal)).Sum(p => p.Value);
			int ro = CodeCounts.Where(p => p.Key.StartsWith("RO-", StringComparison.Ordinal)).Sum(p => p.Value);
			console.WriteLine($"report   {nf} not-found, {ro} omission(s), {FailedInvariants.Count} failed invariant(s), by subsystem:");
			foreach (var group in CodeCounts
				.Where(p => p.Key.StartsWith("RO-", StringComparison.Ordinal) || p.Key.StartsWith("NF-", StringComparison.Ordinal))
				.GroupBy(p => Subsystem(p.Key))
				.OrderBy(g => SubsystemRank(g.Key)))
			{
				console.WriteLine($"report     {group.Key,-24} {group.Sum(p => p.Value),4}  " +
					string.Join("  ", group.OrderByDescending(p => p.Value).Select(p => $"{p.Key[3..]} x{p.Value}")));
			}
			if (_runDirectory != null)
			{
				console.WriteLine($"report   full report: {Path.Combine(_runDirectory, "report.md")}");
			}
		}
		CloseTrace(console);
		if (_dropped > 0)
		{
			console.WriteLine($"event log dropped {_dropped} records (channel full)");
		}

		Channel<Record>? channel = _channel;
		if (channel == null)
		{
			return;
		}
		channel.Writer.TryComplete();
		Task? writer = _writer;
		if (writer == null)
		{
			return;
		}
		// Exit/crash path only; the channel is complete, so the writer ends after the last record.
		// WriteLoop reports its own failures and never faults.
		writer.GetAwaiter().GetResult();
	}
}
