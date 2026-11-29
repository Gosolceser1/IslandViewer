using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>
/// Engine-format log for a <c>WinExe</c>.
/// <para>
/// The layout is copied from the engine's own output file, not invented:
/// <c>[18:30:27][18368][   NOTICE] rdgc::CGameClient::Run: BuildString: ...</c>
/// — local time to the second, the native thread id, the severity right-aligned in a
/// <b>9</b>-character field, then <c>module::Class::Method: message</c>. The engine has two sinks,
/// <c>console:</c> and <c>file:</c> (both strings sit next to the filename formats at
/// <c>0x144f45868</c>/<c>0x144f45870</c>); this class keeps the same pair.
/// </para>
/// <para>No game data. Module/class attribution names classes that exist in the shipped binary.</para>
/// </summary>
public static partial class DebugLog
{
	private const int MaxLines = 2048;

	private static readonly List<LogEntry> _entries = new(MaxLines);
	private static readonly object _gate = new();

	/// <summary>Increments whenever the log changes, so the overlay only rebuilds when needed.</summary>
	public static int Version { get; private set; }

	/// <summary>When true, new lines still reach the console and the file sink but not the panel.</summary>
	public static bool Paused { get; set; }

	/// <summary>Short correlation id for this viewer session.</summary>
	public static string SessionId { get; } = Guid.NewGuid().ToString("N")[..8];

	/// <summary>True once <see cref="Attach"/> has opened the sinks; before that, lines go to stdout.</summary>
	public static bool Attached { get; private set; }

	/// <summary>
	/// Least severe level written to the sinks. The engine's initialiser <c>0x1400e20d0</c> sets
	/// <c>logger+0x94 = 6</c>, i.e. <see cref="LogLevel.Info"/>, so INFO and DEBUG pass the gate even
	/// though no shipped code logs at those levels (the engine's own files contain only NOTICE and
	/// ERROR). The raw comparison at <c>0x14006c4f0</c> is
	/// <c>if (*(int *)(logger + 0x94) &lt; *(int *)(logger + 0x98))</c>.
	/// </summary>
	public static LogLevel Threshold { get; set; } = LogLevel.Info;

	/// <summary>Restrict the panel to one module, or null for all. Cycled with F3.</summary>
	public static LogModule? ModuleFilter { get; set; }

	public static int FailureCount { get; private set; }

	public static string LastFailure { get; private set; } = "";

	/// <summary>Lines that carried no declared engine source and were attributed to the renderer.</summary>
	public static int UnattributedCount { get; private set; }

	/// <summary>Path of the engine-style file sink, or null when it could not be opened.</summary>
	public static string? LogFilePath { get; private set; }

	private static StreamWriter? _file;

	public static void Attach(bool interactive, bool consoleWindow = true)
	{
		if (Attached)
		{
			return; // the launch picker attaches before the viewer does; one file sink is enough
		}
		OpenFileSink();
		Attached = true;
		TextWriter original = Console.Out;
		if (!interactive)
		{
			// stdout is the log sink here. Give the console sink a writer over it so the prefixed
			// line is the only copy, and suppress TeeWriter's plain duplicate.
			_console = new StreamWriter(Console.OpenStandardOutput(), Encoding.UTF8) { AutoFlush = true };
			_dedupeStdout = true;
			Console.SetOut(new TeeWriter(original));
			return;
		}
		if (!consoleWindow)
		{
			// A windowed launch is one window: the engine log goes to the file and to the in-scene
			// panel (F1), not to a second console window. --log-window asks for the console back.
			Console.SetOut(new TeeWriter(original));
			Console.WriteLine($"log      {LogFilePath ?? "(no file sink)"}  -  F1 in the viewer shows the engine log; --log-window also opens a console window");
			return;
		}
		// The log gets its own console window, separate from the render window. A custom GDI log
		// window was attempted and reverted: it crashed natively on first paint.
		if (!Console.IsOutputRedirected)
		{
			SetConsoleTitle("Island Viewer - engine log");
			EnableVirtualTerminal(); // also turns QuickEdit off, so a click cannot freeze the viewer
			Console.SetOut(new TeeWriter(original));
			return;
		}
		FreeConsole();
		bool allocated = AllocConsole();
		if (!allocated)
		{
			AttachConsole(-1);
		}
		SetConsoleTitle("Island Viewer - engine log");
		if (allocated)
		{
			EnableVirtualTerminal();
			ConfigureConsoleWindow();
			// The process's stdout is still the redirected pipe after AllocConsole, so writing to it left
			// the new window empty. Write to the window's own screen buffer instead.
			_console = OpenConsoleWindowWriter() ?? new StreamWriter(Console.OpenStandardOutput(), Encoding.UTF8) { AutoFlush = true };
		}
		// Redirected stdout is the log sink, so `first` and the console sink are the same stream:
		// drop the plain duplicate and keep the prefixed line.
		_dedupeStdout = true;
		Console.SetOut(new TeeWriter(original));
	}

	/// <summary>
	/// True when stdout is the log destination, in which case <see cref="TeeWriter"/> must not also
	/// write its plain copy: the console sink already emitted the same line, prefixed.
	/// </summary>
	private static bool _dedupeStdout;

	/// <summary>Console sink, written with ANSI colour by severity. Null when no separate console exists.</summary>
	private static StreamWriter? _console;

	/// <summary>Writes one line with an explicit engine module and <c>Class::Method</c>.</summary>
	public static void Engine(LogModule module, string source, LogLevel level, string text)
	{
		LogKind kind = level switch
		{
			LogLevel.Emergency or LogLevel.Alert or LogLevel.Critical or LogLevel.Error => LogKind.Error,
			LogLevel.Warning => LogKind.Omission,
			_ => Classify(text),
		};
		Add(new LogEntry(DateTime.Now, (int)GetCurrentThreadId(), level, kind, module, source, text));
	}

	/// <summary>Writes one line, attributing module and class from the message prefix.</summary>
	public static LogEntry Note(string line)
	{
		(LogModule module, string source, string text) = Attribute(line);
		LogKind kind = Classify(line);
		LogEntry entry = new(DateTime.Now, (int)GetCurrentThreadId(), LevelFor(kind), kind, module, source, text);
		Add(entry);
		return entry;
	}

	/// <summary>
	/// Writes one line with the caller's severity. The kind still comes from the message prefix, so a
	/// tolerated miss stays <see cref="LogKind.NotFound"/> while the printed level is WARNING: the
	/// text log and the JSONL record then agree instead of the prefix overriding the requested level.
	/// </summary>
	public static LogEntry Note(string line, LogLevel level) => Note(line, level, null);

	/// <summary>
	/// <see cref="Note(string, LogLevel)"/> with the record's typed code attached for the log views'
	/// code column. The line text, the classification and the sinks are unchanged.
	/// <paramref name="levelFromKind"/> keeps <see cref="Note(string)"/>'s kind-derived level.
	/// </summary>
	internal static LogEntry Note(string line, LogLevel level, string? code, bool levelFromKind = false)
	{
		(LogModule module, string source, string text) = Attribute(line);
		LogKind kind = Classify(line);
		LogEntry entry = new(DateTime.Now, (int)GetCurrentThreadId(), levelFromKind ? LevelFor(kind) : level, kind, module, source, text) { Code = code };
		Add(entry);
		return entry;
	}

	/// <summary>
	/// Viewer classification to engine severity. Omissions are WARNING and missing data is ERROR;
	/// both names come from the engine's own severity table, the mapping is the viewer's.
	/// </summary>
	private static LogLevel LevelFor(LogKind kind) => kind switch
	{
		LogKind.Error or LogKind.NotFound => LogLevel.Error,
		LogKind.Omission => LogLevel.Warning,
		_ => LogLevel.Notice,
	};

	private static void Add(LogEntry entry)
	{
		if (entry.Level > Threshold)
		{
			return;
		}
		string formatted = entry.Format();
		// The engine's own file sink appends one "\n"; StreamWriter.WriteLine would use the platform's
		// "\r\n" and make a byte compare against an engine log fail on every line (ANNO1800-20 §6.1).
		_file?.Write(formatted + "\n");
		OutputDebugStringA(formatted + "\n");
		try
		{
			// A pipe or file gets the plain engine line; only a real window gets colour and wrapping.
			if (_consoleWindow == nint.Zero)
			{
				_console?.WriteLine(formatted);
			}
			else if (!ConsoleLogLayout.IsPeriodicStatus(entry.Text))
			{
				_console?.WriteLine(ConsoleLogLayout.Render(entry, ConsoleColumns()));
			}
		}
		catch (IOException)
		{
			// crash-3b2d4493 (2026-11-07 gate): WindowsConsoleStream.Write threw "Insufficient system
			// resources" under load and took the viewer down. The console is a mirror; the file sink
			// above already holds the line, so the console is dropped instead of the process.
			_console = null;
		}
		if (Paused)
		{
			return;
		}
		lock (_gate)
		{
			if (_entries.Count > 0)
			{
				LogEntry last = _entries[^1];
				if (last.Module == entry.Module && last.Source == entry.Source && last.Level == entry.Level && last.Text == entry.Text)
				{
					last.Count++;
					// The title, the status bar and the panel chips all count repeats, so they agree.
					if (last.IsFailure)
					{
						FailureCount++;
					}
					Version++;
					return;
				}
			}
			_entries.Add(entry);
			if (_entries.Count > MaxLines)
			{
				_entries.RemoveAt(0);
			}
			if (entry.IsFailure)
			{
				FailureCount++;
				LastFailure = formatted;
			}
			Version++;
		}
	}

	public static IReadOnlyList<LogEntry> Snapshot()
	{
		lock (_gate)
		{
			return _entries.ToArray();
		}
	}

	public static void Clear()
	{
		lock (_gate)
		{
			_entries.Clear();
			FailureCount = 0;
			LastFailure = "";
			UnattributedCount = 0;
			Version++;
		}
	}
}
