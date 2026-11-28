using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.Direct3D12;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Rendering;

/// <summary>
/// The timestamp marks of one recorded frame, in the order the GPU executes them.
///
/// <para>
/// A mark is a <c>D3D12_QUERY_TYPE_TIMESTAMP</c> <c>EndQuery</c> in the frame's own command list, so
/// its value is the GPU clock at the moment the GPU reached that command — not the CPU time spent
/// recording it. That is the whole point of this class: <see cref="FrameStats"/> already reports the
/// CPU cost of each pass, and the two are not interchangeable. The 117 ocean spectrum, for example,
/// costs 14 ms of CPU but almost nothing on the GPU timeline, because the whole command list is
/// submitted after it has been recorded; its span here shows the upload copy only.
/// </para>
///
/// <para>
/// Every mark is written in every frame, in order. A mark whose pass did not run is filled with the
/// next mark's timestamp by <see cref="Mark"/> itself, so a skipped pass costs 0.00 ms and no later
/// span shifts by one position — the table never misaligns when a pass is conditional.
/// </para>
///
/// <para>
/// No stall, by construction: the resolve is recorded in the frame's own list (after the last mark,
/// before <c>Close</c>), and the readback happens only for the slot whose fence has already been
/// waited on by the frame loop before it re-records that slot. Nothing here waits on the current
/// frame, and nothing here is a <c>SetEventOnCompletion</c> or a spin.
/// </para>
///
/// <para>
/// One queue timeline only. The shadow pass and the planar reflection pass both record into the
/// frame's main <c>ID3D12GraphicsCommandList</c> on the DIRECT queue, so their marks are on the same
/// timeline as every other mark. Nothing on the copy queue (the static buffer uploader) or in any
/// other command list is marked, because a timestamp from a different queue is not comparable.
/// </para>
/// </summary>
internal enum GpuMark
{
	/// <summary>First command of the frame's list.</summary>
	FrameStart = 0,
	Shadow = 1,
	TerrainBakeShipped = 2,
	TerrainBake = 3,
	ReflectionTerrain = 4,
	ReflectionBlur = 5,
	/// <summary>Scene target bind, colour/depth clear, root signature, frustum, node selection.</summary>
	SceneSetup = 6,
	OpaqueTerrain = 7,
	OpaqueProps = 8,
	FailureMarkers = 9,
	/// <summary>The session's sky model: <c>sky.fx</c> scattering graphs (1800) or <c>csComputeSky</c> (117).</summary>
	Sky = 10,
	/// <summary>cColorBufferCopy / cDepthBufferCopy and the DSV unbind the water needs.</summary>
	WaterPrepare = 11,
	/// <summary>The ocean simulation: the shipped DXBC FFT chain (1800) or the 117 spectrum upload.</summary>
	WaterSpectrum = 12,
	WaterOcean = 13,
	WaterRivers = 14,
	Decals = 15,
	Waterfalls = 16,
	MsaaResolve = 17,
	/// <summary>117's aerial perspective; the 1800 path has no such pass.</summary>
	AerialPerspective = 18,
	EyeAdaptation = 19,
	/// <summary>The bloom chain and the combine (tone map, dither, gamma, LUT).</summary>
	Post = 20,
	Count = 21,
}

/// <summary>
/// GPU timestamps per pass: one timestamp query heap sized for the frames in flight, one readback
/// buffer per frame slot, and a fixed span table. Always on (a few microseconds a frame); set
/// <c>ISLAND_GPU_TIMERS=0</c> to turn it off, which makes every method a single branch.
///
/// <para>
/// Why the spans are a fixed table rather than "one span per pass object": the frame's phases are not
/// all technique-set passes. The shadow and bake passes are, but the reflection, sky, water, decal,
/// waterfall, resolve, haze, eye-adaptation and post phases are frame-level calls in
/// <c>Dx12Viewer.RecordFrame</c>. A per-pass hook would therefore cover half the frame and interleave
/// with explicit marks, so the marks are explicit and the table is written once, here.
/// </para>
///
/// <para>
/// The span sum is the GPU <i>timeline</i> from the first mark to the last, not "GPU busy": if the GPU
/// idles between two passes (nothing is submitted between them, which cannot happen inside one
/// command list) the idle time lands in the span between them. Spans tile the frame exactly, so they
/// add up to the measured total with no unexplained remainder.
/// </para>
/// </summary>
internal sealed class GpuTimers : IDisposable
{
	/// <summary>Number of timestamp queries one frame writes (<see cref="GpuMark.Count"/>).</summary>
	private const int MarkCount = (int)GpuMark.Count;

	/// <summary>Bytes one frame's resolved timestamps occupy: one <c>UINT64</c> per mark.</summary>
	private const int ReadbackBytes = MarkCount * sizeof(ulong);

	/// <summary>
	/// The spans, as consecutive mark pairs. Order here is report order; the printer sorts by cost.
	/// The names are the phase names the CPU stages use, so a pass can be read on both lines.
	///
	/// <para>
	/// Declared before <see cref="Disabled"/> on purpose: static field initialisers run in declaration
	/// order, and the disabled instance's own field initialisers read <c>Spans.Length</c>.
	/// </para>
	/// </summary>
	private static readonly (string Name, GpuMark From, GpuMark To)[] Spans =
	[
		("shadow", GpuMark.FrameStart, GpuMark.Shadow),
		("terrain-bake-shipped", GpuMark.Shadow, GpuMark.TerrainBakeShipped),
		("terrain-bake", GpuMark.TerrainBakeShipped, GpuMark.TerrainBake),
		("reflection-terrain", GpuMark.TerrainBake, GpuMark.ReflectionTerrain),
		("reflection-blur", GpuMark.ReflectionTerrain, GpuMark.ReflectionBlur),
		("scene-setup-clear", GpuMark.ReflectionBlur, GpuMark.SceneSetup),
		("opaque-terrain", GpuMark.SceneSetup, GpuMark.OpaqueTerrain),
		("opaque-props", GpuMark.OpaqueTerrain, GpuMark.OpaqueProps),
		("failure-markers", GpuMark.OpaqueProps, GpuMark.FailureMarkers),
		("sky", GpuMark.FailureMarkers, GpuMark.Sky),
		("water-prepare", GpuMark.Sky, GpuMark.WaterPrepare),
		("water-spectrum", GpuMark.WaterPrepare, GpuMark.WaterSpectrum),
		("water-ocean", GpuMark.WaterSpectrum, GpuMark.WaterOcean),
		("water-rivers", GpuMark.WaterOcean, GpuMark.WaterRivers),
		("decals", GpuMark.WaterRivers, GpuMark.Decals),
		("waterfalls", GpuMark.Decals, GpuMark.Waterfalls),
		("msaa-resolve", GpuMark.Waterfalls, GpuMark.MsaaResolve),
		("haze-aerial", GpuMark.MsaaResolve, GpuMark.AerialPerspective),
		("eye-adaptation", GpuMark.AerialPerspective, GpuMark.EyeAdaptation),
		("post-bloom-combine", GpuMark.EyeAdaptation, GpuMark.Post),
	];

	/// <summary>
	/// The instance used before the device exists and when the switch is off. Every method is a
	/// branch on <see cref="_heap"/> being null, so a disabled timer costs one compare per mark.
	/// </summary>
	public static readonly GpuTimers Disabled = new();

	/// <summary>
	/// <c>ISLAND_GPU_TIMERS=0</c> turns the timestamps off (the switch, in case a future GPU makes
	/// the queries expensive). Anything else, including unset, leaves them on.
	/// </summary>
	public static bool Enabled { get; set; } =
		ViewerSwitches.GpuTimers;

	private readonly ID3D12QueryHeap? _heap;
	private readonly ID3D12Resource?[] _readback;
	private readonly bool[] _resolved;
	private readonly double[] _sums = new double[Spans.Length];
	private readonly double _frequency;

	/// <summary>
	/// CPU ticks this window from <see cref="BeginFrame"/> to <see cref="Resolve"/> — the record time
	/// of the whole marked region, i.e. the CPU half the spans pair with — plus the readback's map.
	/// This is not the feature's own overhead: the marks add no per-mark Stopwatch read.
	/// </summary>
	private long _cpuTicks;

	private long _cpuStart;

	/// <summary>Marks written since the last report, per span, in milliseconds.</summary>
	private int _frames;

	private ID3D12GraphicsCommandList? _list;
	private int _frameIndex;
	private int _nextMark;
	private bool _written;
	private bool _orderReported;

	/// <summary>The disabled instance: no heap, no readback, every call returns at the first branch.</summary>
	private GpuTimers()
	{
		_readback = [];
		_resolved = [];
	}

	private GpuTimers(ID3D12QueryHeap heap, ID3D12Resource[] readback, double frequency)
	{
		_heap = heap;
		_readback = readback;
		_resolved = new bool[readback.Length];
		_frequency = frequency;
	}

	/// <summary>
	/// Creates the heap and the per-slot readback buffers. <paramref name="frameCount"/> is the number
	/// of frames in flight: one timestamp ring of <see cref="MarkCount"/> queries per slot, so a frame
	/// can never overwrite a query a previous, still-in-flight frame is resolving.
	/// </summary>
	/// <param name="paths">
	/// What the two per-game spans contain in this session (sky model, spectrum model), printed with
	/// the heap so a table from an 1800 run cannot be read as a 117 one.
	/// </param>
	public static GpuTimers Create(ID3D12Device device, ID3D12CommandQueue queue, int frameCount, string paths)
	{
		ArgumentNullException.ThrowIfNull(device);
		ArgumentNullException.ThrowIfNull(queue);
		if (!Enabled)
		{
			Console.WriteLine("gpu      timestamps off (ISLAND_GPU_TIMERS=0): pass costs are the CPU record times only, and no GPU line is printed");
			return Disabled;
		}
		ID3D12QueryHeap? heap = null;
		ID3D12Resource[]? readback = null;
		try
		{
			// A timestamp heap is sized for the frames in flight, not for one frame: slot N resolves
			// its own MarkCount queries while slot N-1 may still be in flight.
			heap = device.CreateQueryHeap<ID3D12QueryHeap>(new QueryHeapDescription(QueryHeapType.Timestamp, (uint)(MarkCount * frameCount)));
			readback = new ID3D12Resource[frameCount];
			for (int slot = 0; slot < frameCount; slot++)
			{
				readback[slot] = device.CreateCommittedResource(
					new HeapProperties(HeapType.Readback),
					HeapFlags.None,
					ResourceDescription.Buffer(ReadbackBytes, ResourceFlags.None, 0),
					// COPY_DEST is the state ResolveQueryData requires, and a readback heap stays in it.
					ResourceStates.CopyDest,
					null);
			}
			queue.GetTimestampFrequency(out ulong frequency);
			if (frequency == 0)
			{
				throw new InvalidOperationException("the queue reported a timestamp frequency of 0");
			}
			Console.WriteLine(
				$"gpu      timestamps on: {MarkCount} marks x {frameCount} frame slot(s) = {MarkCount * frameCount} queries, {ReadbackBytes} B readback per slot, "
				+ $"resolved in the frame's own command list and read after that slot's fence; {paths}; "
				+ $"{frequency / 1_000_000.0:0.###} MHz timestamp clock; ISLAND_GPU_TIMERS=0 disables");
			return new GpuTimers(heap, readback, frequency);
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException or OutOfMemoryException)
		{
			// A device that cannot make a timestamp heap must not stop the viewer: the frame renders,
			// and the omission says the GPU table is missing rather than printing zeros.
			Log.Omission("RO-GPU-TIMERS", "gpu.timestamps.unavailable",
				$"gpu timing: the timestamp query heap could not be created ({exception.Message}); the frame line has no GPU number this run and the CPU half keeps reporting");
			heap?.Dispose();
			if (readback != null)
			{
				foreach (ID3D12Resource? resource in readback)
				{
					resource?.Dispose();
				}
			}
			return Disabled;
		}
	}

	/// <summary>
	/// Opens the slot's timestamp ring for the frame being recorded. Called once per frame, after the
	/// command list has been reset and before the first mark.
	/// </summary>
	public void BeginFrame(ID3D12GraphicsCommandList list, int frameIndex)
	{
		if (_heap == null)
		{
			return;
		}
		_list = list;
		_frameIndex = frameIndex;
		_nextMark = 0;
		_written = false;
		_cpuStart = Stopwatch.GetTimestamp();
	}

	/// <summary>
	/// Records one timestamp for <paramref name="mark"/>. Marks whose pass did not run are filled with
	/// this timestamp, so the span table keeps its alignment and a skipped pass reads 0.00.
	/// </summary>
	public void Mark(GpuMark mark)
	{
		if (_heap == null || _list == null)
		{
			return;
		}
		uint first = (uint)(_frameIndex * MarkCount);
		int index = (int)mark;
		if (index < _nextMark)
		{
			// Marks must be recorded in enum order; a duplicate or a backwards mark would make the
			// spans meaningless. Reported once, and the frame's remaining marks keep their positions.
			if (!_orderReported)
			{
				_orderReported = true;
				Log.Info("gpu.mark.order", $"gpu: timestamp mark {mark} was recorded after {_nextMark - 1} in the same frame; the marks must be emitted in GpuMark order (the spans from here are not trustworthy)");
			}
			return;
		}
		while (_nextMark < index)
		{
			_list.EndQuery(_heap, QueryType.Timestamp, first + (uint)_nextMark);
			_nextMark++;
		}
		_list.EndQuery(_heap, QueryType.Timestamp, first + (uint)index);
		_nextMark = index + 1;
		_written = true;
	}

	/// <summary>
	/// Resolves this frame's queries into its own readback buffer. Recorded in the frame's command
	/// list after the last mark and before <c>Close</c>, so the copy is on the same GPU timeline as
	/// the marks and costs the GPU one small resolve.
	/// </summary>
	public void Resolve()
	{
		if (_heap == null || _list == null || !_written)
		{
			return;
		}
		_list.ResolveQueryData(_heap, QueryType.Timestamp, (uint)(_frameIndex * MarkCount), MarkCount, _readback[_frameIndex]!, 0);
		_resolved[_frameIndex] = true;
		_written = false;
		_cpuTicks += Stopwatch.GetTimestamp() - _cpuStart;
	}

	/// <summary>
	/// Reads back the slot that the frame about to be recorded is reusing. The caller has already
	/// waited on <c>_frameFenceValues[frameIndex]</c>, so the resolve recorded in that frame has
	/// completed and its numbers are final — the map never waits on the GPU.
	/// </summary>
	public void Retire(int frameIndex)
	{
		if (_heap == null || !_resolved[frameIndex])
		{
			return;
		}
		_resolved[frameIndex] = false;
		ID3D12Resource resource = _readback[frameIndex]!;
		long started = Stopwatch.GetTimestamp();
		Span<byte> mapped = resource.Map<byte>(0, ReadbackBytes);
		ReadOnlySpan<ulong> ticks = MemoryMarshal.Cast<byte, ulong>(mapped);
		double frameTotalMs = 0;
		for (int i = 0; i < Spans.Length; i++)
		{
			ulong from = ticks[(int)Spans[i].From];
			ulong to = ticks[(int)Spans[i].To];
			// A counter that went backwards is a broken query, not a negative duration: report 0 for
			// that span and let the other spans stand.
			if (to > from)
			{
				double ms = (to - from) * 1000.0 / _frequency;
				_sums[i] += ms;
				frameTotalMs += ms;
			}
		}
		resource.Unmap(0, null);
		_cpuTicks += Stopwatch.GetTimestamp() - started;
		// The frame's GPU timeline (the spans tile FrameStart..Post, so this is the measured total, not
		// a sum of guesses) into the window the `frame` line prints (Rendering/FrameStats.cs). The
		// per-pass table stays on this class's own line.
		FrameStats.AddGpu(frameTotalMs);
		_frames++;
	}

	/// <summary>
	/// Prints the window's GPU table and starts a new one. Called by <see cref="FrameStats"/> with the
	/// same reason, so the two lines cover (almost) the same frames: this one is one frame slot
	/// behind, because a slot is read when the frame loop comes back to it.
	/// </summary>
	public void EmitWindow(string reason)
	{
		if (_frames == 0)
		{
			return;
		}
		double frames = _frames;
		double total = 0;
		foreach (double sum in _sums)
		{
			total += sum;
		}
		StringBuilder line = new();
		line.Append("gpu      ").Append(reason).Append(": ")
			.Append((total / frames).ToString("0.00", CultureInfo.InvariantCulture))
			.Append(" ms/frame on the GPU timeline over ").Append(_frames.ToString("N0", CultureInfo.InvariantCulture))
			.Append(" frame(s) (one slot behind) = ");
		// Largest first, like the CPU line: the dominant cost is the first number.
		List<int> order = [.. Enumerable.Range(0, Spans.Length)];
		order.Sort((a, b) => _sums[b].CompareTo(_sums[a]));
		foreach (int i in order)
		{
			line.Append(Spans[i].Name).Append(' ').Append((_sums[i] / frames).ToString("0.00", CultureInfo.InvariantCulture)).Append(" + ");
		}
		line.Append("sum ").Append((total / frames).ToString("0.00", CultureInfo.InvariantCulture))
			.Append("  (per frame, ms; GPU timestamps, ").Append(MarkCount).Append(" marks; the marked region took ")
			.Append((_cpuTicks * 1000.0 / Stopwatch.Frequency / frames).ToString("0.000", CultureInfo.InvariantCulture))
			.Append(" ms of CPU to record, i.e. the CPU half these spans pair with)");
		Log.Info("frame.gpu", line.ToString());

		Array.Clear(_sums);
		_frames = 0;
		_cpuTicks = 0;
	}

	public void Dispose()
	{
		// The disabled instance owns nothing and is shared, so it is never disposed by a caller's
		// Dispose: only an instance with a heap reaches the releases below.
		if (_heap == null)
		{
			return;
		}
		_heap.Dispose();
		foreach (ID3D12Resource? resource in _readback)
		{
			resource?.Dispose();
		}
	}
}
