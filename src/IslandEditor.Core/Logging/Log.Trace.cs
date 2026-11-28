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

	private static void OpenTrace(string root)
	{
		FileStream stream = new(Path.Combine(root, "trace.tsv"), FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 0);
		_trace = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
		_trace.WriteLine("seq\tt_ms\tthread\tcategory\top\tresult\tms\tbytes\tsubject\tdetail\tcaller");
	}

	/// <param name="category">The subsystem, e.g. <c>data</c>, <c>texture</c>, <c>prop</c>.</param>
	/// <param name="op">What was attempted, e.g. <c>read</c>, <c>find</c>, <c>decode-gpu</c>.</param>
	/// <param name="result"><c>ok</c>, <c>MISS</c>, <c>FAIL</c> or a named route.</param>
	/// <param name="subject">The game path the operation is about.</param>
	public static void Trace(string category, string op, string result, string subject, long bytes = -1, double ms = 0, string detail = "", string caller = "")
	{
		if (_trace == null)
		{
			return;
		}
		TraceCounts.AddOrUpdate($"{category}/{op}/{result}", 1, (_, count) => count + 1);
		double elapsed = Stopwatch.GetElapsedTime(TraceStart).TotalMilliseconds;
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
			caller);
		lock (TraceGate)
		{
			_trace?.WriteLine(++_traceLines + line);
		}
	}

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
