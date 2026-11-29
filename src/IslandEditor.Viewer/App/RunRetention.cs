using System.Globalization;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Keeps the run-log folder bounded. Each run writes <c>events.jsonl</c>, <c>warnings.log</c> and - the
/// expensive one - <c>trace.tsv</c>, which records every asset operation: a single island run measured
/// <b>80.4 MB</b> of trace, so a few hundred interactive runs reach tens of gigabytes. Rather than cap a
/// file that the baseline tooling reads whole, the oldest run folders are removed at start-up and the
/// number of folders deleted is printed, so the disk cost stays predictable and visible.
/// </summary>
public static class RunRetention
{
	/// <summary>Newest run folders kept. Enough history for the omission baseline and the last few reports.</summary>
	public const int KeepRuns = 24;

	/// <summary>
	/// Deletes the oldest run folders beyond <see cref="KeepRuns"/>. Fail-safe: any folder that cannot be
	/// deleted is left alone and counted, never silently ignored, and the whole pass is skipped when the
	/// folder does not exist.
	/// </summary>
	public static void Prune()
	{
		string root = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
			"IslandEditor",
			"log",
			"runs");
		if (!Directory.Exists(root))
		{
			return;
		}
		DirectoryInfo[] runs;
		try
		{
			runs = new DirectoryInfo(root).GetDirectories();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return;
		}
		if (runs.Length <= KeepRuns)
		{
			return;
		}
		Array.Sort(runs, (left, right) => right.LastWriteTimeUtc.CompareTo(left.LastWriteTimeUtc));
		long removed = 0;
		long megabytes = 0;
		int failed = 0;
		int archived = 0;
		// A population gate is hundreds of runs, and the omission baseline needs one summary.json per
		// island. The run folder itself is expensive (trace.tsv ~80 MB) and must be pruned, but the
		// summary is a few KB: archive it under log/summaries before the folder goes. If the copy fails
		// the folder is left alone (counted in failed) so the summary is never lost silently.
		string summaries = Path.Combine(Path.GetDirectoryName(root)!, "summaries");
		for (int i = KeepRuns; i < runs.Length; i++)
		{
			try
			{
				FileInfo summary = new(Path.Combine(runs[i].FullName, "summary.json"));
				if (summary.Exists)
				{
					Directory.CreateDirectory(summaries);
					string target = Path.Combine(summaries, runs[i].Name + ".json");
					if (!File.Exists(target))
					{
						summary.CopyTo(target);
						archived++;
					}
				}
				long size = 0;
				foreach (FileInfo file in runs[i].EnumerateFiles("*", SearchOption.AllDirectories))
				{
					size += file.Length;
				}
				runs[i].Delete(recursive: true);
				removed++;
				megabytes += size;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				failed++;
			}
		}
		if (removed > 0 || failed > 0)
		{
			Console.WriteLine(
				$"log      run retention: kept the newest {KeepRuns} of {runs.Length} run folders, removed {removed} ({megabytes / (1024.0 * 1024.0):0.0} MB freed)"
				+ (archived > 0 ? $", archived {archived} summary.json" : string.Empty)
				+ (failed > 0 ? $", {failed} could not be deleted" : string.Empty)
				+ " (each run's trace.tsv records every asset operation and reaches ~80 MB; summaries are kept for the omission baseline)");
			Log.Info("log.retention", $"run retention: kept {KeepRuns}, removed {removed} folder(s), {megabytes / (1024.0 * 1024.0):0.0} MB freed, {archived} summarie(s) archived, {failed} failed");
		}
	}
}
