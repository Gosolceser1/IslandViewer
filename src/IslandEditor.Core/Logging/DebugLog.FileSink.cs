using System.Globalization;
using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>Text file sink and crash report.</summary>
public static partial class DebugLog
{
	/// <summary>
	/// Opens the engine-style file sink: <c>IslandViewer_LOGFILE_&lt;machine&gt;_&lt;yyyy-MM-dd-HH-mm-ss&gt;.log</c>.
	/// The name follows the engine's observed output file; the engine's compiled formats are
	/// <c>_%4d-%02d-%02d.log</c>, <c>_%4d-%02d-%02d_%02dh-%02dm-%02ds-%04dms.log</c> and
	/// <c>-%07d.log</c> (0x144f45888/0x144f458a0/0x144f458d0) for its other sink modes.
	/// </summary>
	private static void OpenFileSink()
	{
		try
		{
			string dir = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"IslandEditor",
				"log");
			Directory.CreateDirectory(dir);
			string name = string.Format(
				CultureInfo.InvariantCulture,
				"IslandViewer_LOGFILE_{0}_{1:yyyy-MM-dd-HH-mm-ss}_{2}.log",
				Environment.MachineName,
				DateTime.Now,
				SessionId);
			LogFilePath = Path.Combine(dir, name);
			_file = new StreamWriter(LogFilePath, append: false, Encoding.UTF8) { AutoFlush = true };
		}
		catch (IOException)
		{
			LogFilePath = null;
		}
		catch (UnauthorizedAccessException)
		{
			LogFilePath = null;
		}
	}

	/// <summary>
	/// Writes a crash report next to the log file: the exception, the CLI options and the last
	/// entries. A viewer run that dies has no other record of the state it reached, and the text log
	/// may be missing the line that explains it.
	/// </summary>
	public static void Crash(Exception exception)
	{
		// Without this the summary written by the flush still says "running".
		Log.SetResult("crashed");
		Log.FlushSync();
		try
		{
			string dir = LogFilePath != null ? Path.GetDirectoryName(LogFilePath)! : Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslandEditor", "log");
			Directory.CreateDirectory(dir);
			string path = Path.Combine(dir, $"crash-{SessionId}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
			StringBuilder builder = new();
			builder.AppendLine($"session {SessionId}");
			builder.AppendLine($"time    {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
			builder.AppendLine($"command {Environment.CommandLine}");
			builder.AppendLine(exception.ToString());
			builder.AppendLine("--- last log entries ---");
			foreach (LogEntry entry in Snapshot())
			{
				builder.AppendLine(entry.Format());
			}
			File.WriteAllText(path, builder.ToString());
			Console.WriteLine($"crash    {path}");
		}
		catch (Exception writeFailure) when (writeFailure is IOException or UnauthorizedAccessException)
		{
			Console.WriteLine($"crash    report not written: {writeFailure.Message}");
		}
	}
}
