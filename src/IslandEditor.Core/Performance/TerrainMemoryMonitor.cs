using System;
using System.Runtime;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Core.Performance;

public static class TerrainMemoryMonitor
{
	private const string PageBatchEnvironmentVariable = "ANNO1800_ISLAND_TOOL_PAGE_BATCH";

	private const string RetainRawPagesEnvironmentVariable = "ANNO1800_ISLAND_TOOL_RETAIN_RAW_PAGES";

	// Editor memory policy, not island content: how many height/mesh pages to hold in flight and when
	// to compact the managed heap. The page size itself comes from the archive entries.
	static TerrainMemoryMonitor()
	{
		int processors = TerrainComputeScheduler.MaxDegreeOfParallelism;
		RenderProvenance.DeclareBudget("import.pageBatch.lowMemory", Math.Clamp(processors / 2, 8, 16), "pages per batch (LowMemory mode)", "TerrainMemoryMonitor.ResolvePageImportBatchSize");
		RenderProvenance.DeclareBudget("import.pageBatch.balanced", Math.Clamp(processors * 2, 24, 64), "pages per batch (Balanced mode)", "TerrainMemoryMonitor.ResolvePageImportBatchSize");
		RenderProvenance.DeclareBudget("import.pageBatch.speed", Math.Clamp(processors * 4, 64, 128), "pages per batch (Speed mode)", "TerrainMemoryMonitor.ResolvePageImportBatchSize");
		RenderProvenance.DeclareBudget("import.compactManagedBytes", 805306368.0, "managed heap bytes before a compacting GC", "TerrainMemoryMonitor.ShouldCompact");
		RenderProvenance.DeclareBudget("import.compactPrivateBytes", 2147483648.0, "private bytes before a compacting GC", "TerrainMemoryMonitor.ShouldCompact");
	}

	public static bool RetainRawPageTextByDefault => string.Equals(Environment.GetEnvironmentVariable("ANNO1800_ISLAND_TOOL_RETAIN_RAW_PAGES"), "1", StringComparison.OrdinalIgnoreCase) || string.Equals(Environment.GetEnvironmentVariable("ANNO1800_ISLAND_TOOL_RETAIN_RAW_PAGES"), "true", StringComparison.OrdinalIgnoreCase);

	public static TerrainMemorySnapshot Capture()
	{
		return TerrainMemorySnapshot.CaptureFromCurrentProcess();
	}

	public static int ResolvePageImportBatchSize(TerrainMemoryMode mode, int requestedBatchSize, int totalPages)
	{
		if (totalPages <= 0)
		{
			return 1;
		}
		if (requestedBatchSize > 0)
		{
			return Math.Clamp(requestedBatchSize, 1, totalPages);
		}
		if (int.TryParse(Environment.GetEnvironmentVariable("ANNO1800_ISLAND_TOOL_PAGE_BATCH"), out var result) && result > 0)
		{
			return Math.Clamp(result, 1, totalPages);
		}
		int maxDegreeOfParallelism = TerrainComputeScheduler.MaxDegreeOfParallelism;
		if (1 == 0)
		{
		}
		int num = mode switch
		{
			TerrainMemoryMode.LowMemory => Math.Clamp(maxDegreeOfParallelism / 2, 8, 16), 
			TerrainMemoryMode.Speed => Math.Clamp(maxDegreeOfParallelism * 4, 64, 128), 
			_ => Math.Clamp(maxDegreeOfParallelism * 2, 24, 64), 
		};
		if (1 == 0)
		{
		}
		int value = num;
		return Math.Clamp(value, 1, totalPages);
	}

	public static void CompactIfRequested(TerrainMemoryMode mode, bool force = false)
	{
		if ((force || mode != TerrainMemoryMode.Speed) && (force || ShouldCompact(mode)))
		{
			GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
			GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false, compacting: true);
		}
	}

	private static bool ShouldCompact(TerrainMemoryMode mode)
	{
		if (mode == TerrainMemoryMode.LowMemory)
		{
			return true;
		}
		TerrainMemorySnapshot terrainMemorySnapshot = Capture();
		return terrainMemorySnapshot.ManagedBytes > 805306368 || terrainMemorySnapshot.PrivateBytes > 2147483648u;
	}
}
