using System;
using System.IO;
using System.Reflection;

namespace IslandEditor.Core.Common;

public static class BiomeDebugLog
{
	private static readonly object Lock = new object();

	private static bool _initialized;

	private static string? _logFile;

	public static string LogPath => _logFile ?? string.Empty;

	private static string EnsureFile()
	{
		if (_initialized)
		{
			return _logFile;
		}
		_initialized = true;
		try
		{
			string logs = DiagnosticsPaths.Logs;
			Directory.CreateDirectory(logs);
			_logFile = Path.Combine(logs, $"biome-trace-{Environment.ProcessId}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
			string value = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "unknown";
			long value2 = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1048576;
			File.AppendAllText(_logFile, $"{DateTime.Now:O} === biome trace session: version={value}, pid={Environment.ProcessId}, os={Environment.OSVersion}, cores={Environment.ProcessorCount}, ram={value2} MiB, exe={Environment.ProcessPath} ==={Environment.NewLine}");
		}
		catch
		{
			_logFile = null;
		}
		return _logFile ?? string.Empty;
	}

	public static void Write(string message)
	{
		try
		{
			lock (Lock)
			{
				string text = EnsureFile();
				if (text.Length != 0)
				{
					File.AppendAllText(text, $"{DateTime.Now:O} {message}{Environment.NewLine}");
				}
			}
		}
		catch
		{
		}
	}

	public static void Stage(string title)
	{
		Write("━━━ " + title + " ━━━");
	}

	public static void WriteException(string context, Exception exception)
	{
		Write($"EXCEPTION in {context}: {exception.GetType().FullName}: {exception.Message}");
		Write("  StackTrace: " + exception.StackTrace);
		if (exception.InnerException != null)
		{
			Write("  Inner: " + exception.InnerException.GetType().FullName + ": " + exception.InnerException.Message);
		}
	}
}
