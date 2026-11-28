using System;
using System.Threading.Tasks;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Performance;

public static class TerrainComputeScheduler
{
	private const string MaxThreadsEnvironmentVariable = "ANNO1800_ISLAND_TOOL_MAX_THREADS";

	private static readonly Lazy<int> MaxDegreeOfParallelismValue = new Lazy<int>(ResolveMaxDegreeOfParallelism);

	public static int LogicalProcessorCount => Math.Max(1, Environment.ProcessorCount);

	public static int MaxDegreeOfParallelism => MaxDegreeOfParallelismValue.Value;

	public static int RecommendedMinWorkerThreads => Math.Max(2, MaxDegreeOfParallelism * 2);

	public static int PageWorkers => Math.Min(2, MaxDegreeOfParallelism);

	public static ParallelOptions ParallelOptions { get; } = new ParallelOptions
	{
		MaxDegreeOfParallelism = MaxDegreeOfParallelismValue.Value
	};

	public static bool ShouldParallelize(int workItemCount, int threshold)
	{
		return workItemCount >= Math.Max(1, threshold) && MaxDegreeOfParallelism > 1;
	}

	public static void For(int fromInclusive, int toExclusive, int threshold, Action<int> body)
	{
		ArgumentNullException.ThrowIfNull(body, nameof(body));
		int workItemCount = Math.Max(0, toExclusive - fromInclusive);
		if (ShouldParallelize(workItemCount, threshold))
		{
			Parallel.For(fromInclusive, toExclusive, ParallelOptions, body);
			return;
		}
		for (int i = fromInclusive; i < toExclusive; i++)
		{
			body(i);
		}
	}

	public static string DescribeCpuBackend()
	{
		return TextCatalog.F($"CPU parallèle {MaxDegreeOfParallelism}/{LogicalProcessorCount} threads logiques");
	}

	private static int ResolveMaxDegreeOfParallelism()
	{
		int logicalProcessorCount = LogicalProcessorCount;
		string environmentVariable = Environment.GetEnvironmentVariable("ANNO1800_ISLAND_TOOL_MAX_THREADS");
		if (int.TryParse(environmentVariable, out var result) && result > 0)
		{
			return Math.Clamp(result, 1, logicalProcessorCount);
		}
		return logicalProcessorCount;
	}
}
