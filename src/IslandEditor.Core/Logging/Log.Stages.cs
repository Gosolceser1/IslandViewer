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

/// <summary>Stage timing: <see cref="Time"/> and stage records.</summary>
public static partial class Log
{
	// ------------------------------------------------------------------ stages

	/// <summary>Times a stage and emits one record with its wall time.</summary>
	public static Stage Time(string name) => new(name);

	/// <summary>
	/// Stage totals for the report: stages recorded before an island exists (<c>load.session</c>)
	/// plus the current island's. <see cref="BeginIsland"/> resets only the island's, so a
	/// process-scoped stage is not erased when the island it opened starts.
	/// </summary>
	internal static IReadOnlyDictionary<string, double> StageSnapshot()
	{
		if (ProcessStageTotals.IsEmpty)
		{
			return StageTotals;
		}
		Dictionary<string, double> merged = new(StageTotals);
		foreach (KeyValuePair<string, double> pair in ProcessStageTotals)
		{
			merged[pair.Key] = merged.TryGetValue(pair.Key, out double ms) ? ms + pair.Value : pair.Value;
		}
		return merged;
	}

	/// <summary>Records a stage measured by a caller that already has the milliseconds.</summary>
	public static void StageEvent(string name, double ms) => EmitStage(name, ms);

	private static void EmitStage(string name, double ms) =>
		Emit(new Record(
			DateTime.Now.ToString("O", CultureInfo.InvariantCulture),
			DebugLog.SessionId,
			_island,
			"Notice",
			"Stage",
			"rd3d",
			"CIslandViewer",
			"stage:" + name,
			name,
			null,
			null,
			null,
			ms,
			null,
			null,
			null));

	public readonly struct Stage : IDisposable
	{
		private readonly string _name;
		private readonly long _start;

		internal Stage(string name)
		{
			_name = name;
			_start = Stopwatch.GetTimestamp();
		}

		public void Dispose() => EmitStage(_name, Stopwatch.GetElapsedTime(_start).TotalMilliseconds);
	}
}
