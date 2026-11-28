namespace IslandEditor.Core.Logging;

/// <summary>
/// Severity printed in the 9-character engine level field.
/// <para>
/// All eight values are read from the shipped binary, not invented: the pointer table at
/// <c>0x145e64870</c> (stride 8) points at the right-aligned strings
/// <c>EMERGENCY</c> <c>0x14504e208</c>, <c>    ALERT</c> <c>0x14504e218</c>,
/// <c> CRITICAL</c> <c>0x14504e228</c>, <c>    ERROR</c> <c>0x14504e238</c>,
/// <c>  WARNING</c> <c>0x14504e248</c>, <c>   NOTICE</c> <c>0x14504e258</c>,
/// <c>     INFO</c> <c>0x14504e268</c>, <c>    DEBUG</c> <c>0x14504e280</c>.
/// The formatter <c>FUN_14006c490</c> indexes that table with
/// <c>(&amp;PTR_s_EMERGENCY_145e64870)[*(int *)(logger + 0x98)]</c>.
/// </para>
/// </summary>
public enum LogLevel
{
	Emergency,
	Alert,
	Critical,
	Error,
	Warning,
	Notice,
	Info,
	Debug,
}

/// <summary>
/// Viewer-side classification of a line, used only for colour and filtering. This is <b>not</b> an
/// engine severity: the engine prints NOTICE/ERROR and the distinction between an omission and a
/// plain notice lives in the message text.
/// </summary>
public enum LogKind
{
	Info,
	Ok,
	Omission,
	NotFound,
	Error,
}

/// <summary>
/// Engine module name, taken from the seven modules that actually appear in the engine log:
/// <c>rd3d</c> 164, <c>rdsdk</c> 15, <c>rdui</c> 15, <c>rdgs</c> 11, <c>rdto</c> 3, <c>rdgc</c> 1,
/// <c>rdnet</c> 1.
/// </summary>
public enum LogModule
{
	Rd3d,
	Rdsdk,
	Rdui,
	Rdgs,
	Rdto,
	Rdgc,
	Rdnet,
}

/// <summary>One engine-format log line. <see cref="Count"/> dedupes consecutive repeats.</summary>
public sealed class LogEntry
{
	public LogEntry(DateTime time, int threadId, LogLevel level, LogKind kind, LogModule module, string source, string text)
	{
		Time = time;
		ThreadId = threadId;
		Level = level;
		Kind = kind;
		Module = module;
		Source = source;
		Text = text;
		Count = 1;
	}

	public DateTime Time { get; }

	public int ThreadId { get; }

	public LogLevel Level { get; }

	public LogKind Kind { get; }

	public LogModule Module { get; }

	/// <summary>Engine <c>Class::Method</c> part, e.g. <c>CRenderInterface::DrawTerrain</c>.</summary>
	public string Source { get; }

	public string Text { get; }

	public int Count { get; set; }

	/// <summary>
	/// The typed record code (<c>RO-*</c>, <c>NF-*</c>) when the line came from <see cref="Log.Omission(string, string, string, Confidence, string[])"/>
	/// or <see cref="Log.NotFound(string, string, string, string, string[])"/>; null otherwise. Display only:
	/// the code in <c>events.jsonl</c> is written by <c>Log.Emit</c>, not from here.
	/// </summary>
	public string? Code { get; set; }

	public bool IsFailure => Kind is LogKind.Error or LogKind.NotFound or LogKind.Omission;

	/// <summary>Module name exactly as the engine prints it.</summary>
	public string ModuleName => DebugLog.ModuleName(Module);

	/// <summary>
	/// The line in the engine's exact layout:
	/// <c>[HH:MM:SS][threadId][   NOTICE] rd3d::COutputWindow::Create: message</c>.
	/// </summary>
	public string Format(bool withTimestamp = true)
	{
		string level = DebugLog.LevelName(Level);
		string head = withTimestamp
			? $"[{Time:HH:mm:ss}][{ThreadId}][{level,9}] "
			: $"[{level,9}] ";
		string suffix = Count > 1 ? $" (x{Count})" : "";
		return $"{head}{ModuleName}::{Source}: {Text}{suffix}";
	}
}
