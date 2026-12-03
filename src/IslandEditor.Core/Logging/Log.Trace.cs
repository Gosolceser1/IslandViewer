using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>
/// <c>trace.tsv</c>: one line for every asset operation of the run, in order, with no sampling, cap
/// or de-duplication. Written unbuffered so it survives a native crash and can be tailed while the
/// viewer is open. A failed or missing asset is a line here even when the caller tolerates it.
/// </summary>
public static partial class Log
{
	private static readonly object TraceGate = new();
	private static readonly ConcurrentDictionary<string, int> TraceCounts = new();
	private static readonly ConcurrentDictionary<(string Game, string Category, string Op, string Result), TraceTotal> TraceTotals = new();
	private static readonly ConcurrentQueue<TraceFailure> TraceFailures = new();
	private static readonly long TraceStart = Stopwatch.GetTimestamp();
	private static StreamWriter? _trace;
	private static long _traceLines;

	[ThreadStatic]
	private static string? _lastRead;

	/// <summary>The last path this thread read from the game data; names the bytes a decoder receives.</summary>
	public static string LastRead
	{
		get => _lastRead ?? "";
		set => _lastRead = value;
	}

	/// <summary>The game whose data this run reads (its profile id), written on every trace row; empty before the install is detected.</summary>
	public static string TraceGame { get; set; } = "";

	private static void OpenTrace(string root)
	{
		FileStream stream = new(Path.Combine(root, "trace.tsv"), FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 0);
		_trace = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
		_trace.WriteLine("seq\tt_ms\tthread\tcategory\top\tresult\tms\tbytes\tsubject\tdetail\tcaller\tgame\tstage\tstatus");
	}

	/// <param name="category">The subsystem, e.g. <c>data</c>, <c>texture</c>, <c>prop</c>.</param>
	/// <param name="op">What was attempted, e.g. <c>read</c>, <c>find</c>, <c>decode-gpu</c>.</param>
	/// <param name="result"><c>ok</c>, <c>MISS</c>, <c>FAIL</c> or a named route.</param>
	/// <param name="subject">The game path the operation is about.</param>
	/// <summary>One operation of this run on one file, as the trace recorded it.</summary>
	public sealed record TraceRecord(double AtMs, string Category, string Op, string Result, long Bytes, double Ms, string Detail, string Caller, string Stage, string Status);

	private static readonly ConcurrentDictionary<string, ConcurrentQueue<TraceRecord>> TraceBySubject = new(StringComparer.OrdinalIgnoreCase);

	private static string TraceKey(string path) => path.Replace('\\', '/').Trim();

	/// <summary>This run's recorded operations on <paramref name="path"/> (empty when none), in order.</summary>
	public static IReadOnlyList<TraceRecord> TraceFor(string path) =>
		TraceBySubject.TryGetValue(TraceKey(path), out ConcurrentQueue<TraceRecord>? list) ? list.ToArray() : [];


	public static void Trace(string category, string op, string result, string subject, long bytes = -1, double ms = 0, string detail = "", string caller = "")
	{
		if (_trace == null)
		{
			return;
		}
		TraceCounts.AddOrUpdate($"{category}/{op}/{result}", 1, (_, count) => count + 1);
		TraceTotals.AddOrUpdate((TraceGame, category, op, result), _ => new TraceTotal(1, Math.Max(0, bytes), ms),
			(_, total) => new TraceTotal(total.Count + 1, total.Bytes + Math.Max(0, bytes), total.Milliseconds + ms));
		if (IsTraceFailure(result))
		{
			TraceFailures.Enqueue(new TraceFailure(TraceGame, category, op, result, subject, caller, detail));
		}
		double elapsed = Stopwatch.GetElapsedTime(TraceStart).TotalMilliseconds;
		// Per-file index of this run's operations for the Object Info LIVE TRACE (a click looks its files up here
		// instead of re-reading trace.tsv). Header scans (read-prefix) are left out: they are an indexer's, not a load.
		if (op != "read-prefix" && subject.Length > 0)
		{
			ConcurrentQueue<TraceRecord> list = TraceBySubject.GetOrAdd(TraceKey(subject), _ => new ConcurrentQueue<TraceRecord>());
			if (list.Count < 64)
			{
				list.Enqueue(new TraceRecord(elapsed, category, op, result, bytes, ms, detail, caller, StageOf(op), StatusOf(op, result)));
			}
		}
		string line = string.Join('\t',
			"",
			elapsed.ToString("0.0", CultureInfo.InvariantCulture),
			Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture),
			category,
			op,
			result,
			ms.ToString("0.00", CultureInfo.InvariantCulture),
			bytes.ToString(CultureInfo.InvariantCulture),
			OneField(subject),
			OneField(detail),
			caller,
			TraceGame,
			StageOf(op),
			StatusOf(op, result));
		lock (TraceGate)
		{
			_trace?.WriteLine(++_traceLines + line);
		}
	}

	/// <summary>
	/// A trace result that means the asset was not obtained: <c>MISS</c> / <c>FAIL</c>, and the texture resolver's
	/// <see cref="Games.TextureResolutionStatus.Rejected"/> / <see cref="Games.TextureResolutionStatus.Fallback"/> (no file opened).
	/// </summary>
	public static bool IsTraceFailure(string result) =>
		result is "MISS" or "FAIL" or "Rejected" or "Fallback";

	/// <summary>
	/// The loading stage a viewer operation belongs to, by its op name (the debugger's stage column). Viewer operations only:
	/// the engine's own stages are in docs/engine/ENGINE-EXECUTION-GRAPH.tsv.
	/// </summary>
	public static string StageOf(string op) => op switch
	{
		"find" => "discovery",
		"read" or "read-prefix" => "read",
		"resolve" => "resolve",
		"companion" => "resolve (companion)",
		_ when op.StartsWith("decode", StringComparison.Ordinal) => "decode",
		"instance" => "construct",
		"upload" => "gpu upload",
		_ => "UNKNOWN",
	};

	/// <summary>
	/// The investigation state of one viewer operation. Every (op, result) pair the viewer writes is listed; a new pair falls to
	/// UNKNOWN until it is added here, so no state is guessed.
	/// </summary>
	public static string StatusOf(string op, string result) => (op, result) switch
	{
		("find", "ok") => "DISCOVERED",
		("find", "MISS") => "NOT DISCOVERED",
		("probe", "ok") => "DISCOVERED",
		("probe", "absent") => "ABSENT (probe)",
		("read" or "read-prefix", "ok") => "READ",
		("resolve", "ok" or "AsNamed" or "Split" or "Primary" or "CompanionOnly") => "RESOLVED",
		("resolve", "MISS" or "Missing" or "Rejected") => "FAILED",
		("resolve", "Fallback") => "SKIPPED",
		("resolve", "NotTraced") => "UNKNOWN",
		("companion", "ok") => "RESOLVED",
		("companion", "MISS") => "NOT DISCOVERED",
		(_, "ok" or "to-gpu") when op.StartsWith("decode", StringComparison.Ordinal) => "DECODED",
		(_, "FAIL") => "FAILED",
		("instance", "fixed" or "adapt") => "LOADED",
		("upload", "ok") => "GPU UPLOADED",
		_ => "UNKNOWN",
	};

	/// <summary>Every (category, op, result) the trace recorded this run, with count, bytes and summed ms.</summary>
	public static IReadOnlyList<TraceLayerRow> TraceLayers() =>
		[.. TraceTotals.Select(pair => new TraceLayerRow(pair.Key.Game, pair.Key.Category, pair.Key.Op, pair.Key.Result, pair.Value.Count, pair.Value.Bytes, pair.Value.Milliseconds))];

	/// <summary>Every failed operation of the run, in order (all of them; the panel scrolls).</summary>
	public static IReadOnlyList<TraceFailure> TraceFailureList() => [.. TraceFailures];

	private static string OneField(string text) =>
		text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

	/// <summary>Prints what the trace holds, every category and result. Called once, from the exit path.</summary>
	private static void CloseTrace(TextWriter console)
	{
		lock (TraceGate)
		{
			if (_trace == null)
			{
				return;
			}
			_trace.Dispose();
			_trace = null;
		}
		console.WriteLine($"trace    {_traceLines:N0} asset operation(s), all listed in {Path.Combine(_runDirectory!, "trace.tsv")}");
		foreach ((string key, int count) in TraceCounts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			console.WriteLine($"trace      {key}: {count:N0}");
		}
	}
}

internal readonly record struct TraceTotal(int Count, long Bytes, double Milliseconds);

/// <summary>One (category, op, result) total from <c>trace.tsv</c>.</summary>
public sealed record TraceLayerRow(string Game, string Category, string Op, string Result, int Count, long Bytes, double Milliseconds);

/// <summary>One trace operation that did not obtain its asset.</summary>
public sealed record TraceFailure(string Game, string Category, string Op, string Result, string Subject, string Caller, string Detail);
