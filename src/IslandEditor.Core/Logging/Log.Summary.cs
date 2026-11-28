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

/// <summary>summary.json writer.</summary>
public static partial class Log
{
	// ------------------------------------------------------------------ summary

	/// <summary>
	/// Writes <c>summary.json</c> (and <c>summary.&lt;island&gt;.json</c>): counts per kind, key, code and
	/// confidence; metrics; failed invariants; stage times; suppressed and dropped counts; lint.
	/// This is what a population run diffs against the checked-in baseline.
	/// </summary>
	public static void WriteSummary()
	{
		if (_runDirectory == null || Interlocked.Exchange(ref _summaryWritten, 1) != 0)
		{
			return;
		}
		try
		{
			List<string> lint = new();
			if (CodeCounts.TryGetValue("RO-OTHER", out int roOther))
			{
				lint.Add($"RO-OTHER x{roOther}: add a needle to OmissionCodes or pass an explicit code");
			}
			if (CodeCounts.TryGetValue("NF-OTHER", out int nfOther))
			{
				lint.Add($"NF-OTHER x{nfOther}: add a needle to NotFoundCodes or pass an explicit code");
			}
			if (_dropped > 0)
			{
				lint.Add($"{_dropped} records dropped: events.jsonl is incomplete (counts here are still exact)");
			}

			var summary = new
			{
				session = DebugLog.SessionId,
				island = _island,
				finished = DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
				result = _result,
				wallMs = Math.Round(Stopwatch.GetElapsedTime(_islandStart).TotalMilliseconds, 1),
				dropped = _dropped,
				lint,
				invariantsFailed = FailedInvariants.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				metrics = Metrics.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				outputs = Outputs.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				kinds = KindCounts.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				codes = CodeCounts.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				// Same grouping as report.md and the log panel header: lines per subsystem, attention first.
				subsystems = SubsystemCounts().ToDictionary(s => s.Name, s => new { attention = s.Attention, omissions = s.Omissions, codes = s.Codes }),
				confidence = ConfidenceCounts.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value),
				stages = StageSnapshot().OrderBy(p => p.Key).ToDictionary(p => p.Key, p => Math.Round(p.Value, 1)),
				suppressed = Suppressed.OrderByDescending(p => p.Value).ToDictionary(p => p.Key, p => p.Value),
				keys = KeyCounts.OrderBy(p => p.Key).ToDictionary(
					p => p.Key,
					p => new { count = p.Value, sample = KeySample.TryGetValue(p.Key, out string? s) ? s : "" }),
			};
			string json = JsonSerializer.Serialize(summary, IndentedOptions);
			File.WriteAllText(Path.Combine(_runDirectory, "summary.json"), json);
			File.WriteAllText(Path.Combine(_runDirectory, "report.md"), BuildReport(lint));
			if (_island.Length > 0)
			{
				string safe = string.Concat(_island.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
				File.WriteAllText(Path.Combine(_runDirectory, $"summary.{safe}.json"), json);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
		}
	}
}
