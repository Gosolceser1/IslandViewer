using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace IslandEditor.Core.Common;

// One line per streamed game-data request, written into the diagnostics session folder. The regular log keeps only
// failures and a rollup every 100 RDA reads; this file keeps the request history (hit, miss, failure, cached miss)
// with the call site, so a missing texture or model can be traced to the code that asked for it without guessing.
//
// The render thread only updates the in-memory counters and enqueues a record. A single background writer serializes
// and appends the JSONL lines, so a slow disk never stalls a frame. WriteSummary flushes that queue before it builds
// the rollup, and reports both queued and written record counts so the JSONL line count can be checked against it.
public static class StreamingLog
{
	private const int MaxRecords = 100000;

	private const int MaxQueuedRecords = 16384;

	private const int MaxDictionaryEntries = 20000;

	private const int WriterFlushInterval = 64;

	private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(3.0);

	private sealed record SlowRead(double Milliseconds, string Requested, string Outcome, string Caller);

	private sealed class QueueItem
	{
		public object? Payload { get; init; }

		public TaskCompletionSource<bool>? Flush { get; init; }
	}

	private static readonly object Gate = new object();

	private static readonly Dictionary<string, long> OutcomeCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> OutcomeBytes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> MissExtensions = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> MissFolders = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> CallerCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> RequestedCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> DataRootCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, long> OwnerCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<SlowRead> SlowReads = new List<SlowRead>();

	private static readonly Channel<QueueItem> Queue = Channel.CreateUnbounded<QueueItem>(new UnboundedChannelOptions
	{
		SingleReader = true,
		SingleWriter = false,
		AllowSynchronousContinuations = false
	});

	private static StreamWriter? _writer;

	private static Task? _writerTask;

	private static volatile bool _disabled;

	private static string _file = string.Empty;

	private static long _recordCount;

	private static long _writtenCount;

	private static long _pendingRecords;

	private static long _droppedCount;

	private static long _requestCount;

	private static long _localCount;

	private static long _rdaCount;

	private static long _missCount;

	private static long _failureCount;

	private static long _bytes;

	private static DateTime _lastSummary = DateTime.MinValue;

	static StreamingLog()
	{
		AppDomain.CurrentDomain.ProcessExit += static (object? sender, EventArgs e) => Shutdown();
	}

	public static string FilePath
	{
		get
		{
			lock (Gate)
			{
				return _file;
			}
		}
	}

	public static long TotalRequests => Interlocked.Read(ref _requestCount);

	public static void Record(string outcome, string requested, string dataRoot, string? localPath, string? archivePath, long bytes, double milliseconds, string callerFile, string callerMember, int callerLine, string? detail = null, string? owner = null)
	{
		string caller = CallerLabel(callerFile, callerMember, callerLine);
		object payload = new
		{
			time = DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
			thread = Environment.CurrentManagedThreadId,
			@event = outcome,
			requested,
			owner,
			dataRoot,
			local = localPath,
			archive = archivePath,
			bytes,
			ms = Math.Round(milliseconds, 3),
			caller,
			callerFile,
			callerMember,
			callerLine,
			detail
		};
		lock (Gate)
		{
			if (!EnsureWriter())
			{
				return;
			}
			Interlocked.Increment(ref _requestCount);
			Increment(OutcomeCounts, outcome);
			AddBytes(OutcomeBytes, outcome, bytes);
			Increment(CallerCounts, caller);
			Increment(RequestedCounts, requested);
			Increment(DataRootCounts, dataRoot);
			if (!string.IsNullOrWhiteSpace(owner))
			{
				Increment(OwnerCounts, owner);
			}
			switch (outcome)
			{
			case "local":
				_localCount++;
				break;
			case "rda":
				_rdaCount++;
				_bytes += bytes;
				break;
			case "miss":
			case "miss-cached":
				_missCount++;
				CountMiss(requested);
				break;
			case "failure":
				_failureCount++;
				CountMiss(requested);
				break;
			}
			SlowReads.Add(new SlowRead(milliseconds, requested, outcome, caller));
			if (SlowReads.Count > 200)
			{
				SlowReads.Sort((SlowRead a, SlowRead b) => b.Milliseconds.CompareTo(a.Milliseconds));
				SlowReads.RemoveRange(100, SlowReads.Count - 100);
			}
			if (Interlocked.Read(ref _recordCount) >= MaxRecords)
			{
				Interlocked.Increment(ref _droppedCount);
				return;
			}
			if (!TryEnqueue(payload))
			{
				Interlocked.Increment(ref _droppedCount);
				return;
			}
			Interlocked.Increment(ref _recordCount);
		}
	}

	public static void Event(string name, string detail, string callerFile = "", string callerMember = "", int callerLine = 0)
	{
		string caller = CallerLabel(callerFile, callerMember, callerLine);
		object payload = new
		{
			time = DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
			thread = Environment.CurrentManagedThreadId,
			@event = name,
			detail,
			caller,
			callerFile,
			callerMember,
			callerLine
		};
		lock (Gate)
		{
			if (!EnsureWriter())
			{
				return;
			}
			if (Interlocked.Read(ref _recordCount) >= MaxRecords)
			{
				Interlocked.Increment(ref _droppedCount);
				return;
			}
			if (!TryEnqueue(payload))
			{
				Interlocked.Increment(ref _droppedCount);
				return;
			}
			Interlocked.Increment(ref _recordCount);
		}
	}

	public static void WriteSummary(bool force = false)
	{
		if (Interlocked.Read(ref _requestCount) == 0L && Interlocked.Read(ref _recordCount) == 0L)
		{
			return;
		}
		lock (Gate)
		{
			if (!force && (DateTime.UtcNow - _lastSummary).TotalSeconds < 10.0)
			{
				return;
			}
			_lastSummary = DateTime.UtcNow;
		}
		// Drain the background queue first, so the record count in the summary describes the JSONL file as it is now.
		FlushPending(FlushTimeout);
		string directory = DiagnosticsLog.SessionDirectory;
		if (string.IsNullOrEmpty(directory))
		{
			return;
		}
		string markdown;
		string json;
		lock (Gate)
		{
			if (Interlocked.Read(ref _requestCount) == 0L && Interlocked.Read(ref _recordCount) == 0L)
			{
				return;
			}
			markdown = BuildMarkdown(directory);
			json = BuildJson();
		}
		try
		{
			File.WriteAllText(Path.Combine(directory, "streaming-summary.md"), markdown);
			File.WriteAllText(Path.Combine(directory, "streaming-summary.json"), json);
		}
		catch
		{
			DisableLog();
		}
	}

	public static void Flush()
	{
		FlushPending(FlushTimeout);
	}

	public static void Shutdown()
	{
		FlushPending(FlushTimeout);
		Task? writerTask;
		lock (Gate)
		{
			_disabled = true;
			writerTask = _writerTask;
			_writerTask = null;
		}
		Queue.Writer.TryComplete();
		if (writerTask == null)
		{
			return;
		}
		try
		{
			writerTask.Wait(TimeSpan.FromSeconds(2.0));
		}
		catch
		{
		}
	}

	private static bool TryEnqueue(object payload)
	{
		if (_disabled)
		{
			return false;
		}
		long pending = Interlocked.Increment(ref _pendingRecords);
		if (pending > MaxQueuedRecords)
		{
			Interlocked.Decrement(ref _pendingRecords);
			return false;
		}
		if (Queue.Writer.TryWrite(new QueueItem
		{
			Payload = payload
		}))
		{
			return true;
		}
		Interlocked.Decrement(ref _pendingRecords);
		return false;
	}

	private static bool FlushPending(TimeSpan timeout)
	{
		if (_disabled)
		{
			return false;
		}
		lock (Gate)
		{
			if (_writer == null)
			{
				return true;
			}
		}
		TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		if (!Queue.Writer.TryWrite(new QueueItem
		{
			Flush = completion
		}))
		{
			return false;
		}
		try
		{
			return completion.Task.Wait(timeout) && completion.Task.Result;
		}
		catch
		{
			return false;
		}
	}

	private static async Task WriterLoop()
	{
		int sinceFlush = 0;
		try
		{
			while (await Queue.Reader.WaitToReadAsync().ConfigureAwait(continueOnCapturedContext: false))
			{
				while (Queue.Reader.TryRead(out QueueItem? item))
				{
					if (item.Flush != null)
					{
						if (!_disabled)
						{
							TryFlushWriter(ref sinceFlush);
						}
						item.Flush.TrySetResult(!_disabled);
						continue;
					}
					if (_disabled)
					{
						Interlocked.Increment(ref _droppedCount);
						Interlocked.Decrement(ref _pendingRecords);
						continue;
					}
					try
					{
						string line = JsonSerializer.Serialize(item.Payload, item.Payload!.GetType(), JsonOptions);
						_writer!.WriteLine(line);
						Interlocked.Increment(ref _writtenCount);
						sinceFlush++;
						if (sinceFlush >= WriterFlushInterval)
						{
							_writer.Flush();
							sinceFlush = 0;
						}
					}
					catch
					{
						Interlocked.Increment(ref _droppedCount);
						DisableLog();
					}
					finally
					{
						Interlocked.Decrement(ref _pendingRecords);
					}
				}
			}
		}
		catch
		{
			DisableLog();
		}
		finally
		{
			try
			{
				_writer?.Flush();
			}
			catch
			{
			}
			try
			{
				_writer?.Dispose();
			}
			catch
			{
			}
			_writer = null;
			DrainQueue();
		}
	}

	private static void TryFlushWriter(ref int sinceFlush)
	{
		try
		{
			_writer?.Flush();
			sinceFlush = 0;
		}
		catch
		{
			DisableLog();
		}
	}

	private static void DrainQueue()
	{
		while (Queue.Reader.TryRead(out QueueItem? item))
		{
			if (item.Flush != null)
			{
				item.Flush.TrySetResult(result: false);
			}
			else
			{
				Interlocked.Increment(ref _droppedCount);
				Interlocked.Decrement(ref _pendingRecords);
			}
		}
	}

	private static void DisableLog()
	{
		_disabled = true;
		Queue.Writer.TryComplete();
	}

	private static bool EnsureWriter()
	{
		if (_disabled)
		{
			return false;
		}
		if (_writer != null)
		{
			return true;
		}
		string directory = DiagnosticsLog.SessionDirectory;
		if (string.IsNullOrEmpty(directory))
		{
			return false;
		}
		try
		{
			Directory.CreateDirectory(directory);
			_file = Path.Combine(directory, "streaming.jsonl");
			_writer = new StreamWriter(new FileStream(_file, FileMode.Append, FileAccess.Write, FileShare.Read), new UTF8Encoding(false))
			{
				AutoFlush = false
			};
			_writerTask = Task.Run(WriterLoop);
			return true;
		}
		catch
		{
			DisableLog();
			return false;
		}
	}

	private static void Increment(Dictionary<string, long> counts, string key, int cap = MaxDictionaryEntries)
	{
		if (counts.TryGetValue(key, out long value))
		{
			counts[key] = value + 1;
			return;
		}
		if (counts.Count < cap)
		{
			counts[key] = 1;
			return;
		}
		counts["(other)"] = counts.GetValueOrDefault("(other)") + 1;
	}

	private static void AddBytes(Dictionary<string, long> counts, string key, long bytes, int cap = MaxDictionaryEntries)
	{
		if (counts.TryGetValue(key, out long value))
		{
			counts[key] = value + bytes;
			return;
		}
		if (counts.Count < cap)
		{
			counts[key] = bytes;
			return;
		}
		counts["(other)"] = counts.GetValueOrDefault("(other)") + bytes;
	}

	private static void CountMiss(string requested)
	{
		string extension = Path.GetExtension(requested);
		if (string.IsNullOrEmpty(extension))
		{
			extension = "(none)";
		}
		Increment(MissExtensions, extension, 100);
		string folder = Folder(requested);
		Increment(MissFolders, folder, 100);
	}

	private static string Folder(string path)
	{
		string text = path.Replace('\\', '/');
		int num = text.LastIndexOf('/');
		if (num > 0)
		{
			return text.Substring(0, num);
		}
		return "(root)";
	}

	private static string CallerLabel(string file, string member, int line)
	{
		if (string.IsNullOrEmpty(file))
		{
			return member + ":" + line;
		}
		return Path.GetFileNameWithoutExtension(file) + "." + member + ":" + line;
	}

	private static string BuildMarkdown(string directory)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("# Streaming diagnostics").AppendLine();
		stringBuilder.AppendLine("Every game-data request the viewer made this session: cache hit, RDA read, miss or failure.");
		stringBuilder.AppendLine("The JSONL trace has one record per line; this file is the rollup.").AppendLine();
		stringBuilder.AppendLine("## Totals").AppendLine();
		stringBuilder.AppendLine("- Session: `" + Path.GetFileName(directory) + "`");
		stringBuilder.AppendLine("- Requests: " + Interlocked.Read(ref _requestCount).ToString("N0", CultureInfo.InvariantCulture));
		stringBuilder.AppendLine("- Local cache hits: " + _localCount.ToString("N0", CultureInfo.InvariantCulture));
		stringBuilder.AppendLine("- RDA reads: " + _rdaCount.ToString("N0", CultureInfo.InvariantCulture) + " (" + _bytes.ToString("N0", CultureInfo.InvariantCulture) + " bytes)");
		stringBuilder.AppendLine("- Misses: " + _missCount.ToString("N0", CultureInfo.InvariantCulture));
		stringBuilder.AppendLine("- Failures: " + _failureCount.ToString("N0", CultureInfo.InvariantCulture));
		long queued = Interlocked.Read(ref _recordCount);
		long written = Interlocked.Read(ref _writtenCount);
		long pending = Interlocked.Read(ref _pendingRecords);
		long dropped = Interlocked.Read(ref _droppedCount);
		string records = "- JSONL records: " + written.ToString("N0", CultureInfo.InvariantCulture) + " written of " + queued.ToString("N0", CultureInfo.InvariantCulture) + " queued";
		if (pending > 0L)
		{
			records += ", " + pending.ToString("N0", CultureInfo.InvariantCulture) + " pending";
		}
		if (dropped > 0)
		{
			records += ", " + dropped.ToString("N0", CultureInfo.InvariantCulture) + " dropped (cap " + MaxRecords.ToString("N0", CultureInfo.InvariantCulture) + ", queue " + MaxQueuedRecords.ToString("N0", CultureInfo.InvariantCulture) + ")";
		}
		stringBuilder.AppendLine(records);
		stringBuilder.AppendLine("- Trace: `" + Path.GetFileName(_file) + "` (written at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ")").AppendLine();
		stringBuilder.AppendLine("## Outcomes").AppendLine();
		stringBuilder.AppendLine("| outcome | requests | bytes |");
		stringBuilder.AppendLine("|---|---:|---:|");
		foreach (KeyValuePair<string, long> item in OutcomeCounts.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value))
		{
			stringBuilder.AppendLine("| " + item.Key + " | " + item.Value.ToString("N0", CultureInfo.InvariantCulture) + " | " + OutcomeBytes.GetValueOrDefault(item.Key).ToString("N0", CultureInfo.InvariantCulture) + " |");
		}
		if (MissExtensions.Count > 0)
		{
			stringBuilder.AppendLine().AppendLine("## Misses by extension").AppendLine();
			stringBuilder.AppendLine("| extension | misses |");
			stringBuilder.AppendLine("|---|---:|");
			foreach (KeyValuePair<string, long> item2 in MissExtensions.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(30))
			{
				stringBuilder.AppendLine("| `" + item2.Key + "` | " + item2.Value.ToString("N0", CultureInfo.InvariantCulture) + " |");
			}
			stringBuilder.AppendLine().AppendLine("## Misses by folder").AppendLine();
			stringBuilder.AppendLine("| folder | misses |");
			stringBuilder.AppendLine("|---|---:|");
			foreach (KeyValuePair<string, long> item3 in MissFolders.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(30))
			{
				stringBuilder.AppendLine("| `" + item3.Key + "` | " + item3.Value.ToString("N0", CultureInfo.InvariantCulture) + " |");
			}
		}
		stringBuilder.AppendLine().AppendLine("## Top callers").AppendLine();
		stringBuilder.AppendLine("| caller | requests |");
		stringBuilder.AppendLine("|---|---:|");
		foreach (KeyValuePair<string, long> item4 in CallerCounts.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(30))
		{
			stringBuilder.AppendLine("| `" + item4.Key + "` | " + item4.Value.ToString("N0", CultureInfo.InvariantCulture) + " |");
		}
		if (OwnerCounts.Count > 0)
		{
			stringBuilder.AppendLine().AppendLine("## Top owners").AppendLine();
			stringBuilder.AppendLine("| owner | requests |");
			stringBuilder.AppendLine("|---|---:|");
			foreach (KeyValuePair<string, long> item8 in OwnerCounts.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(40))
			{
				stringBuilder.AppendLine("| `" + item8.Key + "` | " + item8.Value.ToString("N0", CultureInfo.InvariantCulture) + " |");
			}
		}
		if (DataRootCounts.Count > 0)
		{
			stringBuilder.AppendLine().AppendLine("## Data roots").AppendLine();
			stringBuilder.AppendLine("| root | requests |");
			stringBuilder.AppendLine("|---|---:|");
			foreach (KeyValuePair<string, long> item5 in DataRootCounts.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(10))
			{
				stringBuilder.AppendLine("| `" + item5.Key + "` | " + item5.Value.ToString("N0", CultureInfo.InvariantCulture) + " |");
			}
		}
		stringBuilder.AppendLine().AppendLine("## Slowest reads").AppendLine();
		stringBuilder.AppendLine("| ms | outcome | caller | requested |");
		stringBuilder.AppendLine("|---:|---|---|---|");
		foreach (SlowRead item6 in SlowReads.OrderByDescending<SlowRead, double>((SlowRead p) => p.Milliseconds).Take(30))
		{
			stringBuilder.AppendLine("| " + item6.Milliseconds.ToString("F1", CultureInfo.InvariantCulture) + " | " + item6.Outcome + " | `" + item6.Caller + "` | `" + item6.Requested + "` |");
		}
		stringBuilder.AppendLine().AppendLine("## Most requested paths").AppendLine();
		stringBuilder.AppendLine("| requests | path |");
		stringBuilder.AppendLine("|---:|---|");
		foreach (KeyValuePair<string, long> item7 in RequestedCounts.OrderByDescending<KeyValuePair<string, long>, long>((KeyValuePair<string, long> p) => p.Value).Take(30))
		{
			stringBuilder.AppendLine("| " + item7.Value.ToString("N0", CultureInfo.InvariantCulture) + " | `" + item7.Key + "` |");
		}
		stringBuilder.AppendLine().AppendLine("## How to read the trace").AppendLine();
		stringBuilder.AppendLine("- `event=local`: the file was already in the extracted cache.");
		stringBuilder.AppendLine("- `event=rda`: the file was read from the game archives and written to the cache; `archive` is the matched entry and `bytes` its size.");
		stringBuilder.AppendLine("- `event=miss`: no candidate path exists in the archives; `detail` lists the candidates tried.");
		stringBuilder.AppendLine("- `event=miss-cached`: the same path missed earlier this session and was not looked up again.");
		stringBuilder.AppendLine("- `event=failure`: the archive entry existed but reading or writing it failed; `detail` has the exception.");
		stringBuilder.AppendLine("- `event=island-*`: island decode/import milestones, written by the island open service.");
		return stringBuilder.ToString();
	}

	private static string BuildJson()
	{
		long queued = Interlocked.Read(ref _recordCount);
		long written = Interlocked.Read(ref _writtenCount);
		long pending = Interlocked.Read(ref _pendingRecords);
		var value = new
		{
			generated = DateTime.Now,
			requests = Interlocked.Read(ref _requestCount),
			localHits = _localCount,
			rdaReads = _rdaCount,
			rdaBytes = _bytes,
			misses = _missCount,
			failures = _failureCount,
			recordsQueued = queued,
			recordsWritten = written,
			recordsPending = pending,
			dropped = Interlocked.Read(ref _droppedCount),
			outcomes = OutcomeCounts,
			missExtensions = MissExtensions,
			missFolders = MissFolders,
			callers = CallerCounts,
			owners = OwnerCounts,
			dataRoots = DataRootCounts,
			slowest = SlowReads.OrderByDescending<SlowRead, double>((SlowRead p) => p.Milliseconds).Take(50)
		};
		return JsonSerializer.Serialize(value, new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		});
	}

	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};
}
