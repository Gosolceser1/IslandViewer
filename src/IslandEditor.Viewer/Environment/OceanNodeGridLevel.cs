using System.Collections.Concurrent;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 ocean patch node's water-grid level (node <c>+0x20</c>), computed by running the engine's own
/// <c>sub_141e42170</c> from Anno1800.exe (<see cref="ExeX64Runner"/>): the size is floored to a power of two, clamped by
/// the function's own immediates, then mapped through its De Bruijn log2 table at <c>0x1451f5790</c> minus its own
/// constant, and stored at <c>+0x20</c>. The run starts after the function's <c>cvttss2si r8, xmm2</c>
/// (0x141e4218f, the float size truncated to an integer), so <c>r8</c> is the truncated size; the image stands in for the
/// node record (<c>r9</c>). No clamp bound, table or offset is typed here.
/// </summary>
internal static class OceanNodeGridLevel
{
	private const ulong AfterTruncate = 0x141e4219c;
	private const int NodeRecordBytes = 0x40;

	private static readonly ConcurrentDictionary<int, int?> Cache = new();

	/// <summary>The node's grid level for a patch of <paramref name="size"/> metres; null (NOT FOUND logged) when it cannot be run.</summary>
	public static int? For(float size)
	{
		int truncated = (int)size; // cvttss2si: truncation toward zero, the instruction the run starts after
		if (Cache.TryGetValue(truncated, out int? cached))
		{
			return cached;
		}
		if (IslandEditor.Core.Games.GameExecutable.Anno1800 is not { } exe)
		{
			Log.NotFound("NF-OCEAN-NODE-LEVEL", "ocean.node.level.exe", "ocean node level: Anno1800.exe is not open (yet), so sub_141e42170 cannot be run");
			return null;
		}
		int? level;
		try
		{
			ExeX64Runner run = new(exe, NodeRecordBytes);
			run.R[8] = (ulong)(long)truncated;
			run.R[9] = run.ImageBase;
			run.Run(AfterTruncate, (_, _) => false);
			level = BitConverter.ToInt32(run.Image, 0x20);
		}
		catch (ExeX64Runner.StopException exception)
		{
			Log.NotFound("NF-OCEAN-NODE-LEVEL", "ocean.node.level.run", $"ocean node level: running sub_141e42170 stopped at {exception.Message}");
			level = null;
		}
		Cache[truncated] = level;
		return level;
	}
}
