using System.Diagnostics;
using System.Globalization;
using System.Text;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Rendering;

/// <summary>
/// Per-frame timing for the viewer: the frame rate it actually reaches and where the frame's CPU time
/// goes, printed once every <see cref="ReportEvery"/> frames and once at exit.
///
/// <para>
/// Why it exists: <c>Dx12Viewer.Fps</c> was only ever painted into the window title, so a
/// headless or batch run produced no frame-rate number at all and "this island is slow" could not be
/// measured from outside. This class accumulates and prints; nothing here is on a hot path.
/// </para>
///
/// <para>
/// What the two numbers mean. <c>interval</c> is the wall time between one frame's
/// <see cref="FrameBegin"/> and the next: that is the frame rate the loop reaches, including the
/// fence wait on the previous frame (and, on the capture path, the readback and PNG write). <c>record
/// CPU</c> is the time inside the frame's own recording, i.e. the CPU work the frame does before it
/// submits. The stages are the named phases of that recording (the technique set's passes, the 117
/// spectrum, the 117 sky/haze); <c>other</c> is what no stage covers, so a cost that is not in a
/// stage is visible instead of silently missing.
/// </para>
///
/// <para>
/// Every stage is a name plus a millisecond total, so adding one is a <c>using var _ =
/// FrameStats.Stage("name")</c> at the seam and nothing else. Stage scopes must not nest, or the
/// parent double-counts its child.
/// </para>
///
/// <para>
/// The GPU half is measured, not inferred: <see cref="AddGpu"/> accumulates the frame's GPU timeline
/// from the timestamp queries (Rendering/GpuTimers.cs) and the line prints it beside the CPU number
/// together with the implied bound. A frame's draws are split by stage from the same geometry
/// counters the line's total comes from (<see cref="StageDraws"/>), so a pass can be compared by
/// both cost and draw count.
/// </para>
/// </summary>
internal static class FrameStats
{
	/// <summary>Frames per report line: frequent enough to catch a stall, rare enough to stay out of the log.</summary>
	private const int ReportEvery = 120;

	/// <summary>Per-window stage totals in milliseconds (this window only).</summary>
	private static readonly Dictionary<string, double> WindowSums = new(StringComparer.Ordinal);

	private static long _previousFrameStart;
	private static long _frameStart;
	private static int _frames;
	private static long _totalFrames;
	private static double _intervalSumMs;
	private static double _intervalMinMs = double.MaxValue;
	private static double _intervalMaxMs;
	private static double _cpuSumMs;

	// Geometry submitted this window: the per-frame draw/instance/triangle counts a batching change is
	// measured with. Counted at the draw call sites, so a new pass must call one of the Count methods.
	private static long _draws;
	private static long _instancedDraws;
	private static long _instances;
	private static long _triangles;

	/// <summary>
	/// Draws attributed to a named stage this window: the delta of <see cref="_draws"/> around the
	/// stage, not a second counter. A draw site therefore stays the only place a draw is counted.
	/// </summary>
	private static readonly Dictionary<string, long> StageDrawCounts = new(StringComparer.Ordinal);

	/// <summary>
	/// GPU timeline milliseconds for the frames retired into this window, from the timestamp queries
	/// (Rendering/GpuTimers.cs). The window is one frame slot behind the CPU one by construction: a
	/// frame's timestamps are read when the loop comes back to its slot.
	/// </summary>
	private static double _gpuSumMs;

	private static long _gpuFrames;

	/// <summary>Opens a frame. Called once per recorded frame, before any stage of that frame.</summary>
	public static void FrameBegin()
	{
		long now = Stopwatch.GetTimestamp();
		if (_previousFrameStart != 0)
		{
			double interval = Stopwatch.GetElapsedTime(_previousFrameStart, now).TotalMilliseconds;
			_intervalSumMs += interval;
			_intervalMinMs = Math.Min(_intervalMinMs, interval);
			_intervalMaxMs = Math.Max(_intervalMaxMs, interval);
		}
		_previousFrameStart = now;
		_frameStart = now;
	}

	/// <summary>Closes a frame and prints the window's line every <see cref="ReportEvery"/> frames.</summary>
	public static void FrameEnd()
	{
		_cpuSumMs += Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
		_frames++;
		_totalFrames++;
		if (_frames >= ReportEvery)
		{
			Report($"{_frames} frames");
		}
	}

	/// <summary>
	/// Times one named stage. Use as <c>using (FrameStats.Stage("ocean117.ifft")) { ... }</c>; the
	/// return type is the struct itself so the scope allocates nothing.
	/// </summary>
	public static StageScope Stage(string name) => new(name, Stopwatch.GetTimestamp());

	/// <summary>Adds a stage measured by a caller that already has the milliseconds.</summary>
	public static void Add(string name, double ms)
	{
		WindowSums[name] = (WindowSums.TryGetValue(name, out double sum) ? sum : 0.0) + ms;
	}

	/// <summary>One indexed draw of <paramref name="indexCount"/> indices and <paramref name="instances"/> instances.</summary>
	public static void CountIndexedDraw(long indexCount, long instances)
	{
		_draws++;
		if (instances > 1)
		{
			_instancedDraws++;
		}
		_instances += instances;
		_triangles += indexCount / 3 * instances;
	}

	/// <summary>One non-indexed draw of <paramref name="vertexCount"/> vertices and <paramref name="instances"/> instances.</summary>
	public static void CountVertexDraw(long vertexCount, long instances)
	{
		_draws++;
		if (instances > 1)
		{
			_instancedDraws++;
		}
		_instances += instances;
		_triangles += vertexCount / 3 * instances;
	}

	/// <summary>
	/// Draws recorded so far in this window (indexed + vertex). The pass runner takes the delta around
	/// a pass and hands it to <see cref="StageDraws"/>, so per-pass draws reuse the draw-site counters.
	/// </summary>
	public static long Draws => _draws;

	/// <summary>
	/// Attributes <paramref name="count"/> draws to the named stage. The count is a delta of
	/// <see cref="Draws"/> measured around the stage, so it is the same number the geometry total is
	/// built from; a stage that draws nothing (or whose draw site does not call a Count method yet)
	/// contributes no entry and is not printed with a false zero.
	/// </summary>
	public static void StageDraws(string name, long count)
	{
		if (count <= 0)
		{
			return;
		}
		StageDrawCounts[name] = (StageDrawCounts.TryGetValue(name, out long sum) ? sum : 0) + count;
	}

	/// <summary>
	/// Adds one frame's GPU timeline milliseconds, measured by <see cref="GpuTimers"/> from the
	/// frame's timestamp marks. This is a different measurement from the CPU stages (GPU time vs
	/// record time) and is never summed with them: the frame line prints it beside them and names the
	/// longer of the two legs as the implied bound.
	/// </summary>
	public static void AddGpu(double ms)
	{
		if (double.IsNaN(ms) || ms < 0.0)
		{
			return;
		}
		_gpuSumMs += ms;
		_gpuFrames++;
		LastGpuMs = ms;
	}

	/// <summary>The last frame's measured GPU timeline in ms (status bar), or NaN before the first.</summary>
	public static double LastGpuMs { get; private set; } = double.NaN;

	/// <summary>Frames recorded since the process started.</summary>
	public static long Frames => _totalFrames;

	/// <summary>
	/// The GPU timestamps that report with this window (Rendering/GpuTimers.cs), or null. The CPU
	/// stages and the GPU spans share a report cadence, so the two lines describe the same run: this
	/// class owns the window, the timer owns the numbers.
	/// </summary>
	public static GpuTimers? Gpu { get; set; }

	/// <summary>
	/// Prints one line for the frames accumulated since the last report and starts a new window. The
	/// exit call reports a partial window, so a short run still says what it measured.
	/// </summary>
	public static void Report(string reason)
	{
		if (_frames == 0)
		{
			// The GPU window can still hold frames when the CPU window is empty (a run that ended
			// between two report boundaries): its line is then the only measurement left.
			Gpu?.EmitWindow(reason);
			StageDrawCounts.Clear();
			_gpuSumMs = 0;
			_gpuFrames = 0;
			return;
		}
		double frames = _frames;
		// The first frame of a window has no interval: it follows the previous window's last frame,
		// whose start is still in _previousFrameStart only if the window ended there. A one-frame
		// window (a plain --screenshot) therefore has no interval and no percentage to print.
		bool hasInterval = _intervalSumMs > 0;
		double intervals = Math.Max(1, hasInterval ? frames : 1);
		double interval = _intervalSumMs / intervals;
		double fps = interval > 0 ? 1000.0 / interval : 0.0;
		double cpu = _cpuSumMs / frames;
		double accounted = 0;
		foreach (double value in WindowSums.Values)
		{
			accounted += value;
		}
		StringBuilder line = new();
		line.Append("frame    ").Append(reason).Append(": ")
			.Append(_totalFrames.ToString("N0", CultureInfo.InvariantCulture)).Append(" frame(s) at ")
			.Append(fps.ToString("0.0", CultureInfo.InvariantCulture)).Append(" fps (interval ")
			.Append(interval.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms mean")
			.Append(_intervalMinMs < double.MaxValue ? $", {_intervalMinMs.ToString("0.0", CultureInfo.InvariantCulture)} min, {_intervalMaxMs.ToString("0.0", CultureInfo.InvariantCulture)} max" : "")
			.Append("); record CPU ")
			.Append(cpu.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms/frame");
		if (hasInterval)
		{
			line.Append(" (").Append((100.0 * cpu / interval).ToString("0", CultureInfo.InvariantCulture)).Append(" % of the interval)");
		}
		// The GPU half, from the timestamp queries: the same frame window, one slot behind because a
		// slot's numbers are read when the loop comes back to it. The bound is the longer of the two
		// measured legs (viewer rule: record CPU vs GPU timeline), i.e. whichever holds the larger
		// share of the frame.
		if (_gpuFrames > 0)
		{
			double gpu = _gpuSumMs / _gpuFrames;
			line.Append("; GPU ").Append(gpu.ToString("0.00", CultureInfo.InvariantCulture))
				.Append(" ms/frame over ").Append(_gpuFrames.ToString("N0", CultureInfo.InvariantCulture)).Append(" frame(s)");
			if (hasInterval)
			{
				line.Append(" (").Append((100.0 * gpu / interval).ToString("0", CultureInfo.InvariantCulture)).Append(" % of the interval)");
			}
			line.Append("; implied bound ").Append(gpu > cpu ? "GPU" : "CPU")
				.Append(" (record CPU ").Append(cpu.ToString("0.00", CultureInfo.InvariantCulture))
				.Append(gpu > cpu ? " < GPU " : " >= GPU ").Append(gpu.ToString("0.00", CultureInfo.InvariantCulture))
				.Append(" ms)");
		}
		line.Append(" = ");
		// Largest stage first: the dominant cost is the first number on the line.
		List<KeyValuePair<string, double>> stages = [.. WindowSums];
		stages.Sort((a, b) => b.Value.CompareTo(a.Value));
		foreach (KeyValuePair<string, double> stage in stages)
		{
			line.Append(stage.Key).Append(' ').Append((stage.Value / frames).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
			// Draws this stage recorded, from the geometry counter's delta (StageDraws). Printed only
			// where the counter saw them, so no stage shows a zero it did not measure.
			if (StageDrawCounts.TryGetValue(stage.Key, out long stageDraws))
			{
				line.Append(" / ").Append((stageDraws / frames).ToString("0", CultureInfo.InvariantCulture)).Append(" draw(s)");
			}
			line.Append(" + ");
		}
		line.Append("other ").Append((cpu - (accounted / frames)).ToString("0.00", CultureInfo.InvariantCulture))
			.Append("  (per frame, ms); geometry ")
			.Append((_draws / frames).ToString("0", CultureInfo.InvariantCulture)).Append(" draw(s)/frame (")
			.Append((_instancedDraws / frames).ToString("0", CultureInfo.InvariantCulture)).Append(" instanced), ")
			.Append((_instances / frames).ToString("N0", CultureInfo.InvariantCulture)).Append(" instance(s), ")
			.Append((_triangles / frames).ToString("N0", CultureInfo.InvariantCulture)).Append(" triangle(s))");
		Log.Info("frame.stats", line.ToString());
		// The same window, on the GPU timeline. One slot behind: a frame's timestamps are read when
		// the loop comes back to its slot (Rendering/GpuTimers.cs).
		Gpu?.EmitWindow(reason);

		WindowSums.Clear();
		StageDrawCounts.Clear();
		_draws = 0;
		_instancedDraws = 0;
		_instances = 0;
		_triangles = 0;
		_gpuSumMs = 0;
		_gpuFrames = 0;
		_frames = 0;
		_cpuSumMs = 0;
		_intervalSumMs = 0;
		_intervalMinMs = double.MaxValue;
		_intervalMaxMs = 0;
	}

	/// <summary>One timed stage: a name and a start timestamp.</summary>
	internal readonly struct StageScope : IDisposable
	{
		private readonly string _name;
		private readonly long _start;

		internal StageScope(string name, long start)
		{
			_name = name;
			_start = start;
		}

		public void Dispose() => Add(_name, Stopwatch.GetElapsedTime(_start).TotalMilliseconds);
	}
}
