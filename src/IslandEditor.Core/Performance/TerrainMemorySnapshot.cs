using System;
using System.Diagnostics;
using System.Globalization;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Performance;

public sealed class TerrainMemorySnapshot
{
	public long ManagedBytes { get; init; }

	public long WorkingSetBytes { get; init; }

	public long PrivateBytes { get; init; }

	public long GcHeapBytes { get; init; }

	public int Gen0Collections { get; init; }

	public int Gen1Collections { get; init; }

	public int Gen2Collections { get; init; }

	public string ToShortDisplay()
	{
		return TextCatalog.F($"RAM : managed {FormatBytes(ManagedBytes)}, privé {FormatBytes(PrivateBytes)}, process {FormatBytes(WorkingSetBytes)}");
	}

	public string ToDetailedDisplay()
	{
		return $"{ToShortDisplay()} | heap GC {FormatBytes(GcHeapBytes)} | GC {Gen0Collections}/{Gen1Collections}/{Gen2Collections}";
	}

	public static string FormatBytes(long bytes)
	{
		double num = (double)bytes / 1024.0 / 1024.0;
		if (num < 1024.0)
		{
			return num.ToString("0", CultureInfo.InvariantCulture) + " MiB";
		}
		return (num / 1024.0).ToString("0.00", CultureInfo.InvariantCulture) + " GiB";
	}

	internal static TerrainMemorySnapshot CaptureFromCurrentProcess()
	{
		Process currentProcess = Process.GetCurrentProcess();
		GCMemoryInfo gCMemoryInfo = GC.GetGCMemoryInfo();
		return new TerrainMemorySnapshot
		{
			ManagedBytes = GC.GetTotalMemory(forceFullCollection: false),
			WorkingSetBytes = currentProcess.WorkingSet64,
			PrivateBytes = currentProcess.PrivateMemorySize64,
			GcHeapBytes = gCMemoryInfo.HeapSizeBytes,
			Gen0Collections = GC.CollectionCount(0),
			Gen1Collections = GC.CollectionCount(1),
			Gen2Collections = GC.CollectionCount(2)
		};
	}
}
