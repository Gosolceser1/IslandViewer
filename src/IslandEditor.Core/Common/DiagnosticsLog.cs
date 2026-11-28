using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace IslandEditor.Core.Common;

public static class DiagnosticsLog
{
	private sealed class ScopeHandle : IDisposable
	{
		private readonly LogCategory _category;

		private readonly string _name;

		private readonly LogLevel _level;

		private readonly string _callerFile;

		private readonly string _callerMember;

		private readonly int _callerLine;

		private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

		public ScopeHandle(LogCategory category, string name, LogLevel level, string callerFile, string callerMember, int callerLine)
		{
			_category = category;
			_name = name;
			_level = level;
			_callerFile = callerFile;
			_callerMember = callerMember;
			_callerLine = callerLine;
		}

		public void Dispose()
		{
			_stopwatch.Stop();
			Write(_category, $"← {_name} ({_stopwatch.ElapsedMilliseconds} ms)", _level, _callerFile, _callerMember, _callerLine);
		}
	}

	private const int ErrorRingCapacity = 256;

	private static readonly object Gate = new object();

	private static readonly Dictionary<LogCategory, string> CategoryFiles = new Dictionary<LogCategory, string>();

	private static readonly Queue<string> RecentProblems = new Queue<string>();

	private static readonly List<DiagnosticIssue> Issues = new List<DiagnosticIssue>();

	// Known gaps are not failures: they are features the renderer does not port yet, or values no shipped file
	// settles. They are kept in their own list so the error/warning counts and the PASS/WARN/FAIL verdict stay
	// about things the island itself needs. Classification is by code in ReportIssue, not by a new severity value.
	private static readonly List<DiagnosticIssue> KnownGapIssues = new List<DiagnosticIssue>();

	private static readonly List<(string Area, string Check, string Detail)> PassedChecks = new List<(string, string, string)>();

	private static DateTime _started;

	private static string _subject = string.Empty;

	private static string _directory = string.Empty;

	private static string _allFile = string.Empty;

	private static string _errorFile = string.Empty;

	private static string _warningFile = string.Empty;

	private static string _knownGapFile = string.Empty;

	private static LogLevel _minimumLevel = LogLevel.Info;

	private static HashSet<LogCategory>? _enabledCategories;

	private static bool _initialized;

	private static int _countSinceLastSummary;

	private static readonly Dictionary<string, string> _facts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public static string AllFilePath => _allFile;

	public static string SessionDirectory => _directory;

	// Reports that must be written with the session summary (they need the session directory and the
	// app's shutdown moment). Null when nothing is registered.
	public static Action? ExtraSummaryWriter { get; set; }

	public static IReadOnlyList<DiagnosticIssue> ReportedIssues
	{
		get
		{
			lock (Gate)
			{
				return Issues.ToArray();
			}
		}
	}

	public static IReadOnlyList<DiagnosticIssue> ReportedKnownGaps
	{
		get
		{
			lock (Gate)
			{
				return KnownGapIssues.ToArray();
			}
		}
	}

	public static IReadOnlyList<(string Area, string Check, string Detail)> ReportedPassedChecks
	{
		get
		{
			lock (Gate)
			{
				return PassedChecks.ToArray();
			}
		}
	}

	public static IReadOnlyList<string> ReportedFacts
	{
		get
		{
			lock (Gate)
			{
				List<string> list = new List<string>(_facts.Count);
				foreach (KeyValuePair<string, string> fact in _facts)
				{
					list.Add(fact.Key + ": " + fact.Value);
				}
				return list;
			}
		}
	}

	public static IReadOnlyList<string> RecentProblemsSnapshot
	{
		get
		{
			lock (Gate)
			{
				return RecentProblems.ToArray();
			}
		}
	}

	public static void Initialize(string? directory = null, LogLevel? minimumLevel = null)
	{
		lock (Gate)
		{
			if (!_initialized)
			{
				_initialized = true;
				_minimumLevel = minimumLevel ?? ParseLevel(Environment.GetEnvironmentVariable("ANNO_LOG_LEVEL"));
				_enabledCategories = ParseCategories(Environment.GetEnvironmentVariable("ANNO_LOG_CATEGORIES"));
				string text = directory ?? Environment.GetEnvironmentVariable("ANNO_LOG_DIR") ?? DiagnosticsPaths.Sessions;
				_started = DateTime.Now;
				_directory = Path.Combine(text, $"session-{Environment.ProcessId}-{DateTime.Now:yyyyMMdd-HHmmss}");
				try
				{
					Directory.CreateDirectory(_directory);
				}
				catch
				{
					_directory = text;
					Directory.CreateDirectory(_directory);
				}
				_allFile = Path.Combine(_directory, "logs", "00-all.log");
				_errorFile = Path.Combine(_directory, "01-errors.log");
				_warningFile = Path.Combine(_directory, "02-warnings.log");
				_knownGapFile = Path.Combine(_directory, "03-known-gaps.log");
				try
				{
					Directory.CreateDirectory(Path.Combine(_directory, "logs"));
				}
				catch
				{
				}
				string retentionSummary = "not run";
				try
				{
					// Only the diagnostics sessions folder is pruned, and the current session is always kept.
					retentionSummary = DiagnosticsRetention.Apply(text, _directory).Summary;
				}
				catch (Exception ex)
				{
					retentionSummary = "skipped: " + ex.GetType().Name + ": " + ex.Message;
				}
				_facts["Diagnostics retention"] = retentionSummary;
				Append(_errorFile, "# errors and exceptions of " + Path.GetFileName(_directory));
				Append(_warningFile, "# warnings of " + Path.GetFileName(_directory));
				Append(_knownGapFile, "# known gaps of " + Path.GetFileName(_directory) + " (tracked, not failures)");
				LogCategory[] values = Enum.GetValues<LogCategory>();
				foreach (LogCategory logCategory in values)
				{
					CategoryFiles[logCategory] = Path.Combine(_directory, "logs", FilePrefix(logCategory) + ".log");
				}
				WriteFolderReadme();
				Write(LogCategory.Startup, $"diagnostics session {Path.GetFileName(_directory)} (level={_minimumLevel}, categories={((_enabledCategories == null) ? "all" : string.Join(',', _enabledCategories))})", LogLevel.Info);
				Write(LogCategory.Startup, "diagnostics retention: " + retentionSummary, LogLevel.Info);
			}
		}
	}

	public static void Write(LogCategory category, string message, LogLevel level = LogLevel.Info, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		if (!_initialized)
		{
			Initialize();
		}
		if (level < _minimumLevel || (_enabledCategories != null && !_enabledCategories.Contains(category)))
		{
			return;
		}
		string value = DateTime.Now.ToString("HH:mm:ss.fff");
		string value2 = (string.IsNullOrEmpty(callerFile) ? callerMember : Path.GetFileName(callerFile));
		string value3 = (string.IsNullOrEmpty(callerMember) ? string.Empty : $"  ({value2}:{callerLine} {callerMember})");
		string text = $"{value} [{category}] {LevelTag(level)} {message}{value3}";
		lock (Gate)
		{
			Append(_allFile, text);
			if (CategoryFiles.TryGetValue(category, out string value4))
			{
				Append(value4, text);
			}
			AppendSeverity(level, text);
			AppendStable(text);
			if (level >= LogLevel.Warning)
			{
				if (RecentProblems.Count >= ErrorRingCapacity)
				{
					RecentProblems.Dequeue();
				}
				RecentProblems.Enqueue(text);
			}
			if (++_countSinceLastSummary >= 500)
			{
				_countSinceLastSummary = 0;
				try
				{
					WriteSummaryCore();
				}
				catch
				{
				}
			}
		}
		if (level < LogLevel.Fatal)
		{
			return;
		}
		lock (Gate)
		{
			try
			{
				WriteSummaryCore();
			}
			catch
			{
			}
		}
	}

	public static void Trace(LogCategory category, string message, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		Write(category, message, LogLevel.Trace, callerFile, callerMember, callerLine);
	}

	public static void Info(LogCategory category, string message, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		Write(category, message, LogLevel.Info, callerFile, callerMember, callerLine);
	}

	public static void Warning(LogCategory category, string message, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		Write(category, message, LogLevel.Warning, callerFile, callerMember, callerLine);
	}

	public static void Error(LogCategory category, string message, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		Write(category, message, LogLevel.Error, callerFile, callerMember, callerLine);
	}

	public static void WriteException(LogCategory category, string context, Exception exception, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("EXCEPTION ").Append(context).Append(": ")
			.Append(exception.GetType().FullName)
			.Append(": ")
			.Append(exception.Message);
		if (exception is AggregateException ex)
		{
			int num = 0;
			foreach (Exception innerException2 in ex.Flatten().InnerExceptions)
			{
				stringBuilder.AppendLine().Append("  [").Append(num++)
					.Append("] ")
					.Append(innerException2.GetType().Name)
					.Append(": ")
					.Append(innerException2.Message);
			}
		}
		LogLevel logLevel = ((!(exception is OperationCanceledException)) ? LogLevel.Error : LogLevel.Trace);
		Write(category, stringBuilder.ToString(), logLevel, callerFile, callerMember, callerLine);
		if (logLevel == LogLevel.Error)
		{
			ReportIssue(new DiagnosticIssue(DiagnosticSeverity.Error, category.ToString().ToLowerInvariant(), "EXCEPTION", context, exception.GetType().Name + ": " + exception.Message, "Read the stack below in 00-all.log at the same time; fix the cause, or attach this session folder to a report if it comes from the game's data.", $"{Path.GetFileName(callerFile)}:{callerLine} {callerMember}"), writeSeverityLog: false);
		}
		string stackTrace = exception.StackTrace;
		if (!string.IsNullOrEmpty(stackTrace))
		{
			lock (Gate)
			{
				string[] array = stackTrace.Split('\n');
				foreach (string text in array)
				{
					string text2 = text.Trim();
					if (text2.Length != 0)
					{
						Append(_allFile, "        " + text2);
						if (CategoryFiles.TryGetValue(category, out string value))
						{
							Append(value, "        " + text2);
						}
						AppendSeverity(logLevel, "        " + text2);
					}
				}
			}
		}
		for (Exception innerException = exception.InnerException; innerException != null; innerException = innerException.InnerException)
		{
			Write(category, "  caused by " + innerException.GetType().FullName + ": " + innerException.Message, LogLevel.Error, callerFile, callerMember, callerLine);
			if (!string.IsNullOrEmpty(innerException.StackTrace))
			{
				lock (Gate)
				{
					string[] array2 = innerException.StackTrace.Split('\n');
					foreach (string text3 in array2)
					{
						string text4 = text3.Trim();
						if (text4.Length != 0)
						{
							Append(_allFile, "        " + text4);
							if (CategoryFiles.TryGetValue(category, out string value2))
							{
								Append(value2, "        " + text4);
							}
						}
					}
				}
			}
		}
	}

	public static IDisposable Scope(LogCategory category, string name, LogLevel level = LogLevel.Trace, [CallerFilePath] string callerFile = "", [CallerMemberName] string callerMember = "", [CallerLineNumber] int callerLine = 0)
	{
		Write(category, "→ " + name, level, callerFile, callerMember, callerLine);
		return new ScopeHandle(category, name, level, callerFile, callerMember, callerLine);
	}

	public static LogCategory CategoryFromFile(string? callerFile)
	{
		if (string.IsNullOrEmpty(callerFile))
		{
			return LogCategory.Other;
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(callerFile);
		if (Contains(fileNameWithoutExtension, "Dx12", "DX12"))
		{
			return LogCategory.Dx12;
		}
		if (Contains(fileNameWithoutExtension, "Water", "Ocean", "Beach", "Coast", "River"))
		{
			return LogCategory.Water;
		}
		if (Contains(fileNameWithoutExtension, "Lod", "Mesh", "Page"))
		{
			return LogCategory.Lods;
		}
		if (Contains(fileNameWithoutExtension, "Material", "Splat", "Texture", "Dds", "Tint"))
		{
			return LogCategory.Materials;
		}
		if (Contains(fileNameWithoutExtension, "Import", "GameData", "Rd3d", "Reader", "Discover"))
		{
			return LogCategory.Import;
		}
		if (Contains(fileNameWithoutExtension, "Export", "Writer", "Commit", "Repair"))
		{
			return LogCategory.Export;
		}
		if (Contains(fileNameWithoutExtension, "Validation", "Validator"))
		{
			return LogCategory.Validation;
		}
		if (Contains(fileNameWithoutExtension, "Perf", "Bench", "Timing", "Memory"))
		{
			return LogCategory.Performance;
		}
		if (Contains(fileNameWithoutExtension, "Test"))
		{
			return LogCategory.Tests;
		}
		if (Contains(fileNameWithoutExtension, "Localiz", "Catalog", "Text"))
		{
			return LogCategory.Localization;
		}
		if (Contains(fileNameWithoutExtension, "App", "Startup", "Boot"))
		{
			return LogCategory.Startup;
		}
		if (Contains(fileNameWithoutExtension, "Window", "UnifiedEditor", "Main", "Ui", "Themes", "Icons", "Dialog", "Cursor"))
		{
			return LogCategory.Ui;
		}
		if (Contains(fileNameWithoutExtension, "Terrain", "Height", "Gpu"))
		{
			return LogCategory.Terrain;
		}
		return LogCategory.Other;
	}

	public static void ReportIssue(DiagnosticIssue issue, bool writeSeverityLog = true)
	{
		ArgumentNullException.ThrowIfNull(issue, nameof(issue));
		if (!_initialized)
		{
			Initialize();
		}
		bool knownGap = IsKnownGap(issue);
		lock (Gate)
		{
			List<DiagnosticIssue> issues = knownGap ? KnownGapIssues : Issues;
			int num = issues.FindIndex((DiagnosticIssue candidate) => candidate.Severity == issue.Severity && candidate.Area == issue.Area && candidate.Code == issue.Code && candidate.Title == issue.Title && candidate.Detail == issue.Detail && candidate.Fix == issue.Fix);
			bool flag = num >= 0;
			if (flag)
			{
				issues[num] = issues[num]with
				{
					Count = issues[num].Count + issue.Count
				};
			}
			else
			{
				issues.Add(issue);
			}
			if (writeSeverityLog && !flag)
			{
				string line = SeverityBlock(issue);
				Append(knownGap ? _knownGapFile : ((issue.Severity == DiagnosticSeverity.Error) ? _errorFile : _warningFile), line);
			}
			if (!knownGap && !RecentProblems.Contains(issue.Line))
			{
				if (RecentProblems.Count >= ErrorRingCapacity)
				{
					RecentProblems.Dequeue();
				}
				RecentProblems.Enqueue(issue.Line);
			}
			WriteSummaryCore();
		}
	}

	private static bool IsKnownGap(DiagnosticIssue issue)
	{
		return string.Equals(issue.Code, "RENDER_NOT_PORTED", StringComparison.OrdinalIgnoreCase) || string.Equals(issue.Code, "RENDER_OPEN_VALUE", StringComparison.OrdinalIgnoreCase);
	}

	public static void BeginRun(string label)
	{
		if (!_initialized)
		{
			Initialize();
		}
		lock (Gate)
		{
			_subject = label;
			Issues.Clear();
			KnownGapIssues.Clear();
			PassedChecks.Clear();
			RecentProblems.Clear();
			_facts["Findings subject"] = label;
			WriteSummaryCore();
		}
	}

	public static void SetSubject(string label)
	{
		if (!_initialized)
		{
			Initialize();
		}
		lock (Gate)
		{
			_subject = label;
			_facts["Findings subject"] = label;
		}
	}

	public static void ClearArea(params string[] areas)
	{
		if (!_initialized)
		{
			Initialize();
		}
		if (areas.Length == 0)
		{
			return;
		}
		lock (Gate)
		{
			Issues.RemoveAll((DiagnosticIssue issue) => areas.Contains<string>(issue.Area, StringComparer.Ordinal));
			KnownGapIssues.RemoveAll((DiagnosticIssue issue) => areas.Contains<string>(issue.Area, StringComparer.Ordinal));
			PassedChecks.RemoveAll(((string Area, string Check, string Detail) passed) => areas.Contains<string>(passed.Area, StringComparer.Ordinal));
			WriteSummaryCore();
		}
	}

	public static void ReportPassedCheck(string area, string check, string detail)
	{
		if (!_initialized)
		{
			Initialize();
		}
		lock (Gate)
		{
			if (!PassedChecks.Any<(string, string, string)>(((string Area, string Check, string Detail) passed) => passed.Area == area && passed.Check == check && passed.Detail == detail))
			{
				PassedChecks.Add((area, check, detail));
			}
		}
	}

	private static string SeverityBlock(DiagnosticIssue issue)
	{
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(9, 6, stringBuilder2);
		handler.AppendFormatted(DateTime.Now, "HH:mm:ss.fff");
		handler.AppendLiteral(" [");
		handler.AppendFormatted(issue.Area);
		handler.AppendLiteral("] ");
		handler.AppendFormatted(IsKnownGap(issue) ? "GAP  " : ((issue.Severity == DiagnosticSeverity.Error) ? "ERROR" : "WARN "));
		handler.AppendLiteral(" ");
		handler.AppendFormatted(issue.Code);
		handler.AppendLiteral(" x");
		handler.AppendFormatted(issue.Count);
		handler.AppendLiteral(": ");
		handler.AppendFormatted(issue.Title);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 1, stringBuilder2);
		handler.AppendLiteral("        evidence: ");
		handler.AppendFormatted(issue.Detail);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
		handler.AppendLiteral("        fix: ");
		handler.AppendFormatted(issue.Fix);
		stringBuilder5.AppendLine(ref handler);
		if (issue.Reference != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
			handler.AppendLiteral("        see: ");
			handler.AppendFormatted(issue.Reference);
			stringBuilder6.AppendLine(ref handler);
		}
		if (issue.Verify != null)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(16, 1, stringBuilder2);
			handler.AppendLiteral("        verify: ");
			handler.AppendFormatted(issue.Verify);
			stringBuilder7.AppendLine(ref handler);
		}
		return stringBuilder.ToString().TrimEnd();
	}

	private static void WriteFolderReadme()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("# What is in this diagnostics session").AppendLine();
		stringBuilder.AppendLine("Read in this order:").AppendLine();
		stringBuilder.AppendLine("1. `summary.md` — the verdict, then every error and warning with its evidence, fix and verification step, then the checks that passed.");
		stringBuilder.AppendLine("2. `diagnostics.json` — the same findings and measurements for a script or a diff between runs.");
		stringBuilder.AppendLine("3. `island-diagnostics.md` — every island check (after Diagnostics › Diagnose the island), failed and passed.");
		stringBuilder.AppendLine("4. `island-source-audit.md` / `.json` — every file an island references and whether it resolves.");
		stringBuilder.AppendLine("5. `streaming-summary.md` / `streaming.jsonl` — every streamed game-data request with its call site, cache hit, RDA read, miss or failure.");
		stringBuilder.AppendLine("6. `objects-streaming.md` / `.json` — the object and prop rollup: model groups, skipped parts, missing textures and unreadable meshes.");
		stringBuilder.AppendLine("7. `performance.md` / `performance.json` — the CPU/GPU verdict, stage percentiles and slowest frames; `performance-frames.csv` has one row per frame and `performance-slow.jsonl` has the full renderer report of the slow ones.");
		stringBuilder.AppendLine("8. `01-errors.log` / `02-warnings.log` / `03-known-gaps.log` — the same findings as log lines, with known gaps kept apart.");
		stringBuilder.AppendLine("9. `logs/00-all.log` and `logs/10-…` to `logs/99-…` — the raw logs, one file per category.");
		stringBuilder.AppendLine().AppendLine("Data dumps (written by Diagnose the island): the `.csv` files next to the reports.");
		try
		{
			File.WriteAllText(Path.Combine(_directory, "README.md"), stringBuilder.ToString());
		}
		catch
		{
		}
	}

	public static void WriteSummary()
	{
		if (!_initialized)
		{
			return;
		}
		lock (Gate)
		{
			WriteSummaryCore();
		}
		// The workspace scan enumerates every cached file, so it is kept out of the render path and out of the
		// automatic 500-line rollup. It runs only when a caller asks for a summary (application shutdown, detach).
		try
		{
			WorkspaceUsageReport.Write();
		}
		catch
		{
		}
	}

	private static void WriteSummaryCore()
	{
		// Extra session reports (render value provenance, frame pacing, ...) plug in here so every
		// summary run writes them next to summary.md.
		try
		{
			ExtraSummaryWriter?.Invoke();
		}
		catch (Exception ex)
		{
			Write(LogCategory.Startup, "extra summary writer failed: " + ex.GetType().Name + ": " + ex.Message, LogLevel.Warning, "IslandEditor.Core\\IslandEditor.Core.Common\\DiagnosticsLog.cs", "WriteSummaryCore", 0);
		}
		StringBuilder stringBuilder = new StringBuilder();
		DiagnosticIssue[] array = Issues.Where((DiagnosticIssue issue) => issue.Severity == DiagnosticSeverity.Error).ToArray();
		DiagnosticIssue[] array2 = Issues.Where((DiagnosticIssue issue) => issue.Severity == DiagnosticSeverity.Warning).ToArray();
		DiagnosticIssue[] arrayGaps = KnownGapIssues.ToArray();
		int num = array.Select((DiagnosticIssue issue) => (Area: issue.Area, Code: issue.Code, Title: issue.Title)).Distinct().Count();
		int num2 = array2.Select((DiagnosticIssue issue) => (Area: issue.Area, Code: issue.Code, Title: issue.Title)).Distinct().Count();
		int numGaps = arrayGaps.Select((DiagnosticIssue issue) => (Area: issue.Area, Code: issue.Code, Title: issue.Title)).Distinct().Count();
		string text = ((array.Length != 0) ? "FAIL" : ((array2.Length != 0) ? "WARN" : "PASS"));
		if (1 == 0)
		{
		}
		string text2 = ((text == "FAIL") ? $"**FAIL** — {num} error(s), {num2} warning(s), {numGaps} known gap(s). Something the frame needs is missing or wrong; fix the errors first." : ((!(text == "WARN")) ? ((numGaps == 0) ? "**PASS** — no error and no warning in this run." : $"**PASS** — no error and no warning in this run; {numGaps} known gap(s) are tracked below. The frame is drawn; the known gaps are features the renderer does not port yet or values no shipped file settles.") : $"**WARN** — 0 errors, {num2} warning(s), {numGaps} known gap(s). The frame is drawn; the warnings are assumptions the game's files do not settle. Known gaps are tracked separately and do not decide the verdict."));
		if (1 == 0)
		{
		}
		string value = text2;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
		handler.AppendLiteral("# Editor diagnostics — ");
		handler.AppendFormatted(Path.GetFileName(_directory));
		stringBuilder3.AppendLine(ref handler).AppendLine();
		stringBuilder.AppendLine(value).AppendLine();
		stringBuilder.AppendLine("## What was running").AppendLine();
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder2);
		handler.AppendLiteral("- Editor: ");
		handler.AppendFormatted(typeof(DiagnosticsLog).Assembly.GetName().Version);
		handler.AppendLiteral(" · .NET ");
		handler.AppendFormatted(Environment.Version);
		stringBuilder4.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder5 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder2);
		handler.AppendLiteral("- Machine: ");
		handler.AppendFormatted(Environment.MachineName);
		handler.AppendLiteral(" · ");
		handler.AppendFormatted(Environment.OSVersion);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder6 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(31, 3, stringBuilder2);
		handler.AppendLiteral("- Session: ");
		handler.AppendFormatted(Path.GetFileName(_directory));
		handler.AppendLiteral(" · started ");
		handler.AppendFormatted(_started, "yyyy-MM-dd HH:mm:ss");
		handler.AppendLiteral(" · level ");
		handler.AppendFormatted(_minimumLevel);
		stringBuilder6.AppendLine(ref handler);
		lock (Gate)
		{
			foreach (KeyValuePair<string, string> fact in _facts)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder7 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder2);
				handler.AppendLiteral("- ");
				handler.AppendFormatted(fact.Key);
				handler.AppendLiteral(": ");
				handler.AppendFormatted(fact.Value);
				stringBuilder7.AppendLine(ref handler);
			}
		}
		if (array.Length != 0)
		{
			stringBuilder2 = stringBuilder.AppendLine();
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(30, 1, stringBuilder2);
			handler.AppendLiteral("## Errors (");
			handler.AppendFormatted(num);
			handler.AppendLiteral(") — fix these first");
			stringBuilder8.AppendLine(ref handler).AppendLine();
			WriteIssues(stringBuilder, array, "E");
		}
		if (array2.Length != 0)
		{
			stringBuilder2 = stringBuilder.AppendLine();
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder2);
			handler.AppendLiteral("## Warnings (");
			handler.AppendFormatted(num2);
			handler.AppendLiteral(")");
			stringBuilder9.AppendLine(ref handler).AppendLine();
			WriteIssues(stringBuilder, array2, "W");
		}
		if (arrayGaps.Length != 0)
		{
			stringBuilder2 = stringBuilder.AppendLine();
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(47, 1, stringBuilder2);
			handler.AppendLiteral("## Known gaps (");
			handler.AppendFormatted(numGaps);
			handler.AppendLiteral(") — tracked, not failures");
			stringBuilder9.AppendLine(ref handler).AppendLine();
			stringBuilder.AppendLine("These are features the renderer does not port yet (`RENDER_NOT_PORTED`) or values no shipped file settles (`RENDER_OPEN_VALUE`). They do not decide the verdict; each one keeps its evidence and fix here and in `03-known-gaps.log`.").AppendLine();
			WriteIssues(stringBuilder, arrayGaps, "K");
		}
		if (PassedChecks.Count > 0)
		{
			stringBuilder2 = stringBuilder.AppendLine();
			StringBuilder stringBuilder10 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("## Checks that passed (");
			handler.AppendFormatted(PassedChecks.Count);
			handler.AppendLiteral(")");
			stringBuilder10.AppendLine(ref handler).AppendLine();
			foreach (var (text3, text4, text5) in PassedChecks.Take(80))
			{
				stringBuilder.AppendLine("- " + text4 + ": " + text5 + ((text3.Length == 0) ? string.Empty : (" (" + text3 + ")")));
			}
			if (PassedChecks.Count > 80)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder11 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(34, 1, stringBuilder2);
				handler.AppendLiteral("- … ");
				handler.AppendFormatted(PassedChecks.Count - 80);
				handler.AppendLiteral(" more in island-diagnostics.md");
				stringBuilder11.AppendLine(ref handler);
			}
		}
		if (array.Length != 0)
		{
			stringBuilder.AppendLine().AppendLine("## Next steps").AppendLine();
			int num3 = 1;
			foreach (DiagnosticIssue item in (from @group in (from issue in array
					group issue by (Area: issue.Area, Code: issue.Code, Title: issue.Title) into @group
					orderby @group.Sum((DiagnosticIssue item) => item.Count) descending
					select @group).ThenBy<IGrouping<(string, string, string), DiagnosticIssue>, string>((IGrouping<(string Area, string Code, string Title), DiagnosticIssue> @group) => @group.Key.Title, StringComparer.Ordinal)
				select @group.First()).Take(8))
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder12 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(9, 3, stringBuilder2);
				handler.AppendFormatted(num3++);
				handler.AppendLiteral(". **");
				handler.AppendFormatted(item.Title);
				handler.AppendLiteral("** — ");
				handler.AppendFormatted(item.Fix);
				stringBuilder12.AppendLine(ref handler);
			}
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("Reopen the island and run Diagnostics again after each fix; the verdict moves to WARN when no error is left.");
		}
		stringBuilder.AppendLine().AppendLine("## Where to look").AppendLine();
		stringBuilder.AppendLine("- `diagnostics.json` — the same findings and measurements, for a script or a diff between runs.");
		stringBuilder.AppendLine("- `island-diagnostics.md` — every island check (written by Diagnostics › Diagnose the island), passed or failed, with the file it read.");
		stringBuilder.AppendLine("- `island-source-audit.md` / `island-source-audit.json` — every source reference the island makes and whether it resolves.");
		stringBuilder.AppendLine("- `streaming-summary.md` / `streaming.jsonl` — every streamed request, the call site that asked for it, and whether it was a cache hit, RDA read, miss or failure.");
		stringBuilder.AppendLine("- `objects-streaming.md` / `.json` — object/prop groups, skipped parts, missing textures with their model, unreadable meshes and particle systems.");
		stringBuilder.AppendLine("- `performance.md` / `performance.json` / `performance-frames.csv` / `performance-slow.jsonl` — CPU vs GPU verdict, per-stage percentiles, slowest frames and one row per frame.");
		stringBuilder.AppendLine("- `01-errors.log` / `02-warnings.log` / `03-known-gaps.log` — the same findings as log lines, with their evidence and fix; known gaps are kept apart from errors and warnings.");
		stringBuilder.AppendLine("- `logs/00-all.log` and `logs/10-…` to `logs/99-…` — the raw logs, one file per category.");
		try
		{
			File.WriteAllText(Path.Combine(_directory, "summary.md"), stringBuilder.ToString());
			WriteJson(array, array2, arrayGaps, num, num2, numGaps);
		}
		catch
		{
		}
	}

	private static void WriteJson(IReadOnlyList<DiagnosticIssue> errors, IReadOnlyList<DiagnosticIssue> warnings, IReadOnlyList<DiagnosticIssue> knownGaps, int errorCauses, int warningCauses, int knownGapCauses)
	{
		var value = new
		{
			session = Path.GetFileName(_directory),
			started = _started,
			machine = Environment.MachineName,
			os = Environment.OSVersion.ToString(),
			verdict = ((errors.Count > 0) ? "FAIL" : ((warnings.Count > 0) ? "WARN" : "PASS")),
			counts = new
			{
				errors = errorCauses,
				warnings = warningCauses,
				knownGaps = knownGapCauses
			},
			facts = _facts,
			errors = JsonIssues(errors),
			warnings = JsonIssues(warnings),
			knownGaps = JsonIssues(knownGaps),
			passed = Enumerable.Select(PassedChecks, ((string Area, string Check, string Detail) passed) => new
			{
				area = passed.Area,
				check = passed.Check,
				detail = passed.Detail
			}).ToArray()
		};
		File.WriteAllText(Path.Combine(_directory, "diagnostics.json"), JsonSerializer.Serialize(value, new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		}));
	}

	private static object[] JsonIssues(IReadOnlyList<DiagnosticIssue> issues)
	{
		return ((IEnumerable<IGrouping<(string, string, string), DiagnosticIssue>>)(from issue in issues
			group issue by (Area: issue.Area, Code: issue.Code, Title: issue.Title) into @group
			orderby @group.Sum((DiagnosticIssue issue) => issue.Count) descending
			select @group).ThenBy<IGrouping<(string, string, string), DiagnosticIssue>, string>((IGrouping<(string Area, string Code, string Title), DiagnosticIssue> group) => group.Key.Title, StringComparer.Ordinal)).Select((Func<IGrouping<(string, string, string), DiagnosticIssue>, object>)((IGrouping<(string Area, string Code, string Title), DiagnosticIssue> group) => new
		{
			area = group.Key.Area,
			code = group.Key.Code,
			title = group.Key.Title,
			count = group.Sum((DiagnosticIssue issue) => issue.Count),
			evidence = (from issue in @group
				select issue.Detail into detail
				where detail.Length > 0
				select detail).Distinct<string>(StringComparer.Ordinal).Take(5).ToArray(),
			fix = group.First().Fix,
			verify = group.First().Verify,
			reference = group.First().Reference
		})).ToArray();
	}

	private static void WriteIssues(StringBuilder builder, IReadOnlyList<DiagnosticIssue> issues, string prefix)
	{
		int num = 1;
		foreach (IGrouping<(string, string, string), DiagnosticIssue> item in (from issue in issues
			group issue by (Area: issue.Area, Code: issue.Code, Title: issue.Title) into @group
			orderby @group.Sum((DiagnosticIssue issue) => issue.Count) descending
			select @group).ThenBy<IGrouping<(string, string, string), DiagnosticIssue>, string>((IGrouping<(string Area, string Code, string Title), DiagnosticIssue> group) => group.Key.Title, StringComparer.Ordinal))
		{
			DiagnosticIssue diagnosticIssue = item.First();
			int num2 = item.Sum((DiagnosticIssue item) => item.Count);
			builder.AppendLine($"### {prefix}{num++}. {diagnosticIssue.Title}" + ((num2 > 1) ? $"  (x{num2})" : string.Empty)).AppendLine();
			StringBuilder stringBuilder = builder;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder);
			handler.AppendLiteral("- Area: ");
			handler.AppendFormatted(diagnosticIssue.Area);
			handler.AppendLiteral(" · code `");
			handler.AppendFormatted(diagnosticIssue.Code);
			handler.AppendLiteral("`");
			stringBuilder2.AppendLine(ref handler);
			string[] array = (from issue in item
				select issue.Detail into detail
				where detail.Length > 0
				select detail).Distinct<string>(StringComparer.Ordinal).Take(3).ToArray();
			string[] array2 = array;
			foreach (string value in array2)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
				handler.AppendLiteral("- Evidence: ");
				handler.AppendFormatted(value);
				stringBuilder3.AppendLine(ref handler);
			}
			stringBuilder = builder;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder);
			handler.AppendLiteral("- Fix: ");
			handler.AppendFormatted(diagnosticIssue.Fix);
			stringBuilder4.AppendLine(ref handler);
			if (diagnosticIssue.Verify != null)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder5 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
				handler.AppendLiteral("- Verify: ");
				handler.AppendFormatted(diagnosticIssue.Verify);
				stringBuilder5.AppendLine(ref handler);
			}
			if (diagnosticIssue.Reference != null)
			{
				stringBuilder = builder;
				StringBuilder stringBuilder6 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(7, 1, stringBuilder);
				handler.AppendLiteral("- See: ");
				handler.AppendFormatted(diagnosticIssue.Reference);
				stringBuilder6.AppendLine(ref handler);
			}
			builder.AppendLine();
		}
	}

	public static void ReportFact(string name, string value)
	{
		lock (Gate)
		{
			_facts[name] = value;
		}
	}

	private static void AppendSeverity(LogLevel level, string line)
	{
		if (level >= LogLevel.Error)
		{
			Append(_errorFile, line);
		}
		else if (level >= LogLevel.Warning)
		{
			Append(_warningFile, line);
		}
	}

	private static void Append(string file, string line)
	{
		try
		{
			File.AppendAllText(file, line + Environment.NewLine);
		}
		catch
		{
		}
	}

	private static void AppendStable(string line)
	{
		try
		{
			string logs = DiagnosticsPaths.Logs;
			File.AppendAllText(Path.Combine(logs, "editor.log"), line + Environment.NewLine);
		}
		catch
		{
		}
	}

	private static bool Contains(string name, params string[] needles)
	{
		return needles.Any((string needle) => name.Contains(needle, StringComparison.OrdinalIgnoreCase));
	}

	private static string LevelTag(LogLevel level)
	{
		if (1 == 0)
		{
		}
		string result = level switch
		{
			LogLevel.Trace => "TRACE", 
			LogLevel.Info => "INFO ", 
			LogLevel.Warning => "WARN ", 
			LogLevel.Error => "ERROR", 
			_ => "FATAL", 
		};
		if (1 == 0)
		{
		}
		return result;
	}

	private static string FilePrefix(LogCategory category)
	{
		if (1 == 0)
		{
		}
		string result = category switch
		{
			LogCategory.Startup => "10-startup", 
			LogCategory.Ui => "20-ui", 
			LogCategory.Dx12 => "30-dx12", 
			LogCategory.Renderer => "40-renderer", 
			LogCategory.Terrain => "50-terrain", 
			LogCategory.Materials => "60-materials", 
			LogCategory.Water => "70-water", 
			LogCategory.Lods => "80-lods", 
			LogCategory.Import => "85-import", 
			LogCategory.Export => "86-export", 
			LogCategory.Validation => "87-validation", 
			LogCategory.Files => "88-files", 
			LogCategory.Localization => "89-localization", 
			LogCategory.Performance => "99-performance", 
			LogCategory.Tests => "95-tests", 
			_ => "90-other", 
		};
		if (1 == 0)
		{
		}
		return result;
	}

	private static LogLevel ParseLevel(string? value)
	{
		string text = value?.Trim().ToLowerInvariant();
		if (1 == 0)
		{
		}
		LogLevel result;
		switch (text)
		{
		case "trace":
		case "verbose":
		case "all":
			result = LogLevel.Trace;
			break;
		case "warn":
		case "warning":
			result = LogLevel.Warning;
			break;
		case "error":
			result = LogLevel.Error;
			break;
		case "fatal":
			result = LogLevel.Fatal;
			break;
		default:
			result = LogLevel.Info;
			break;
		}
		if (1 == 0)
		{
		}
		return result;
	}

	private static HashSet<LogCategory>? ParseCategories(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return null;
		}
		HashSet<LogCategory> hashSet = new HashSet<LogCategory>();
		string[] array = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string value2 in array)
		{
			if (Enum.TryParse<LogCategory>(value2, ignoreCase: true, out var result))
			{
				hashSet.Add(result);
			}
		}
		return (hashSet.Count == 0) ? null : hashSet;
	}
}
