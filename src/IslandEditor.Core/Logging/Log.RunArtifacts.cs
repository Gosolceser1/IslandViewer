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

/// <summary>Run lifecycle and artefact writers: run.json, per-island reset, outputs and the events.jsonl writer.</summary>
public static partial class Log
{
	// ------------------------------------------------------------------ lifecycle

	/// <summary>
	/// Opens the run directory and starts the writer. Safe to call once; a second call is ignored.
	/// <paramref name="enabled"/> false keeps the text log working and writes no JSONL.
	/// </summary>
	public static void Init(bool enabled)
	{
		lock (Gate)
		{
			if (_runDirectory != null)
			{
				return;
			}
			string root = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"IslandEditor",
				"log",
				"runs",
				DebugLog.SessionId);
			try
			{
				Directory.CreateDirectory(root);
				_runDirectory = root;
				WriteRunJson();
				try
				{
					_warningTrace = new StreamWriter(Path.Combine(root, "warnings.log"), append: false, Encoding.UTF8)
					{
						AutoFlush = true,
					};
				}
				catch (IOException)
				{
					_warningTrace = null;
				}
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				_runDirectory = null;
			}
			if (!enabled || _runDirectory == null)
			{
				return;
			}
			// Unbounded: a burst waits in memory instead of losing its oldest records.
			_channel = Channel.CreateUnbounded<Record>(new UnboundedChannelOptions { SingleReader = true });
			OpenTrace(_runDirectory);
			_writer = Task.Run(WriteLoop);
			AppDomain.CurrentDomain.ProcessExit += (_, _) => FlushSync();
		}
	}

	/// <summary>
	/// Adds a reproducibility field to <c>run.json</c> (game build, GPU, driver, DLC, mods, preset...).
	/// Call as soon as the value is known; the file is rewritten each time.
	/// </summary>
	public static void SetRunInfo(string name, string value)
	{
		RunInfo[name] = value ?? "";
		lock (Gate)
		{
			if (_runDirectory != null)
			{
				try { WriteRunJson(); }
				catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
			}
		}
	}

	private static void WriteRunJson()
	{
		var run = new
		{
			session = DebugLog.SessionId,
			started = DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
			command = Environment.CommandLine,
			machine = Environment.MachineName,
			os = Environment.OSVersion.VersionString,
			dotnet = Environment.Version.ToString(),
			viewer = Assembly.GetEntryAssembly()?
				.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
			commit = Environment.GetEnvironmentVariable("ISLANDEDITOR_COMMIT"),
			processors = Environment.ProcessorCount,
			info = RunInfo.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value),
		};
		File.WriteAllText(
			Path.Combine(_runDirectory!, "run.json"),
			JsonSerializer.Serialize(run, IndentedOptions));
	}

	/// <summary>
	/// Starts a new island inside the same process: writes the previous island's summary, then resets
	/// every counter so multi-island runs produce one <c>summary.&lt;island&gt;.json</c> each.
	/// </summary>
	public static void BeginIsland(string name)
	{
		if (_island.Length > 0)
		{
			WriteSummary();
		}
		KindCounts.Clear();
		KeyCounts.Clear();
		CodeCounts.Clear();
		ConfidenceCounts.Clear();
		Suppressed.Clear();
		Recorded.Clear();
		KeySample.Clear();
		CodeSamples.Clear();
		CodeLevelErrors.Clear();
		StageTotals.Clear();
		Metrics.Clear();
		FailedInvariants.Clear();
		Outputs.Clear();
		Interlocked.Exchange(ref _dropped, 0);
		Interlocked.Exchange(ref _summaryWritten, 0);
		_result = "running";
		_islandStart = Stopwatch.GetTimestamp();
		Island = name;
	}

	/// <summary>Final status for <c>summary.json</c>: "ok", "crashed", "timeout"...</summary>
	public static void SetResult(string result) => _result = result;

	/// <summary>Records an output file (e.g. the screenshot) with its SHA-256 for determinism diffs.</summary>
	public static void Output(string name, string path)
	{
		try
		{
			using FileStream stream = File.OpenRead(path);
			Outputs[name] = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Outputs[name] = "unreadable";
		}
	}

	// ------------------------------------------------------------------ writer

	private static async Task WriteLoop()
	{
		try
		{
			ChannelReader<Record> reader = _channel!.Reader;
			string path = Path.Combine(_runDirectory!, "events.jsonl");
			await using FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.Read);
			await using StreamWriter text = new(stream, new UTF8Encoding(false));
			while (await reader.WaitToReadAsync().ConfigureAwait(false))
			{
				while (reader.TryRead(out Record? record))
				{
					text.WriteLine(JsonSerializer.Serialize(record, JsonOptions));
				}
				await text.FlushAsync().ConfigureAwait(false);
			}
			await text.FlushAsync().ConfigureAwait(false);
		}
		catch (Exception exception)
		{
			// A failed writer must not be silent: the text log stays, but the JSONL is lost.
			global::System.Console.Error.WriteLine($"event log writer failed: {exception.GetType().Name}: {exception.Message}");
		}
	}

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		WriteIndented = false,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
	};

	private static readonly JsonSerializerOptions IndentedOptions = new()
	{
		WriteIndented = true,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	};

	private static readonly object WarningTraceGate = new();
	private static StreamWriter? _warningTrace;

	/// <summary>
	/// Writes a Warning/Error line to <c>&lt;run&gt;/warnings.log</c> immediately, so a long interactive
	/// run can be traced while it is still open. The buffered <c>events.jsonl</c> stays the canonical
	/// record (codes, evidence, summary); this is the live tail.
	/// </summary>
	private static void TraceWarning(Record record)
	{
		if (_warningTrace == null)
		{
			return;
		}
		lock (WarningTraceGate)
		{
			_warningTrace.WriteLine(string.Join('\t',
				record.Ts,
				record.Level,
				record.Kind,
				record.Code ?? "UNCODED",
				record.File ?? "",
				record.Text));
		}
	}

	private static void Emit(Record record)
	{
		if (record.Level is "Warning" or "Error")
		{
			TraceWarning(record);
		}
		KindCounts.AddOrUpdate(record.Kind, 1, (_, count) => count + 1);
		KeyCounts.AddOrUpdate(record.Key, 1, (_, count) => count + 1);
		KeySample.TryAdd(record.Key, record.Text.Length > 160 ? record.Text[..160] : record.Text);
		if (!string.IsNullOrEmpty(record.Code))
		{
			CodeCounts.AddOrUpdate(record.Code, 1, (_, count) => count + 1);
			ConcurrentQueue<string> samples = CodeSamples.GetOrAdd(record.Code, _ => new ConcurrentQueue<string>());
			string sampleText = record.Text.Length > 220 ? record.Text[..220] + " ..." : record.Text;
			if (samples.Count < 3 && !samples.Contains(sampleText))
			{
				samples.Enqueue(sampleText);
			}
			if (record.Level == "Error")
			{
				CodeLevelErrors.AddOrUpdate(record.Code, 1, (_, count) => count + 1);
			}
		}
		if (record.Confidence != null && record.Kind != "Stage")
		{
			ConfidenceCounts.AddOrUpdate(record.Confidence, 1, (_, count) => count + 1);
		}
		if (record.Kind == "Stage")
		{
			// A stage emitted before BeginIsland (load.session) belongs to the process, not to the
			// island whose summary is being written; keep it out of the per-island reset.
			ConcurrentDictionary<string, double> totals = _island.Length == 0 ? ProcessStageTotals : StageTotals;
			totals.AddOrUpdate(record.Key, record.Ms, (_, total) => total + record.Ms);
		}
		if (_channel != null && !_channel.Writer.TryWrite(record))
		{
			Interlocked.Increment(ref _dropped);
		}
	}
}
