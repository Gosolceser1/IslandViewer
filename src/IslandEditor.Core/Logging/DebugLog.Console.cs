using System.Runtime.InteropServices;
using System.Text;

namespace IslandEditor.Core.Logging;

/// <summary>Win32 console window: attach/alloc, CONOUT$ writer, virtual terminal and QuickEdit, placement, colour.</summary>
public static partial class DebugLog
{
	/// <summary>
	/// Styles the console window once it exists (the viewer sets this to its Win32 dark-title routine).
	/// Core owns no windowing code, so the hook keeps this assembly free of WPF/Win32 UI helpers.
	/// </summary>
	public static Action<nint>? ConsoleWindowStyler { get; set; }
	[DllImport("kernel32.dll")]
	private static extern bool AllocConsole();

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

	/// <summary>A writer over this process's console window ("CONOUT$"), or null when there is none.</summary>
	private static StreamWriter? OpenConsoleWindowWriter()
	{
		// GENERIC_READ is required by GetConsoleMode and GetConsoleScreenBufferInfo on this handle.
		const uint GenericRead = 0x80000000, GenericWrite = 0x40000000, FileShareReadWrite = 0x3, OpenExisting = 3;
		Microsoft.Win32.SafeHandles.SafeFileHandle handle = CreateFileW("CONOUT$", GenericRead | GenericWrite, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
		if (handle.IsInvalid)
		{
			handle.Dispose();
			return null;
		}
		// stdout is still the redirected pipe here, so EnableVirtualTerminal cannot reach this buffer:
		// without this the window prints the colour codes as text.
		nint raw = handle.DangerousGetHandle();
		if (GetConsoleMode(raw, out uint mode))
		{
			SetConsoleMode(raw, mode | 0x0004); // ENABLE_VIRTUAL_TERMINAL_PROCESSING
		}
		SetReadableFont(raw);
		_consoleWindow = raw;
		return new StreamWriter(new FileStream(handle, FileAccess.Write), new UTF8Encoding(false)) { AutoFlush = true };
	}

	/// <summary>The log window's output buffer when it has its own console; zero when the sink is a pipe.</summary>
	private static nint _consoleWindow;

	[StructLayout(LayoutKind.Sequential)]
	private struct ConsoleScreenBufferInfo
	{
		public short SizeX, SizeY, CursorX, CursorY;
		public ushort Attributes;
		public short Left, Top, Right, Bottom, MaxX, MaxY;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct ConsoleFontInfoEx
	{
		public uint Size;
		public uint Font;
		public short FontX, FontY;
		public int Family, Weight;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string FaceName;
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetConsoleScreenBufferInfo(nint handle, out ConsoleScreenBufferInfo info);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool SetCurrentConsoleFontEx(nint handle, bool maximumWindow, ref ConsoleFontInfoEx font);

	/// <summary>Consolas at a legible size (viewer UI, no game value). A host that owns its own font ignores it.</summary>
	private static void SetReadableFont(nint handle)
	{
		ConsoleFontInfoEx font = new()
		{
			Size = (uint)Marshal.SizeOf<ConsoleFontInfoEx>(),
			FontY = 18,
			Family = 54, // FF_MODERN | TMPF_TRUETYPE | TMPF_VECTOR
			Weight = 400,
			FaceName = "Consolas",
		};
		SetCurrentConsoleFontEx(handle, false, ref font);
	}

	/// <summary>The visible width in characters, so wrapping follows a resized window; 0 when unknown.</summary>
	private static int ConsoleColumns()
	{
		return _consoleWindow != nint.Zero && GetConsoleScreenBufferInfo(_consoleWindow, out ConsoleScreenBufferInfo info)
			? info.Right - info.Left
			: 0;
	}

	[DllImport("kernel32.dll")]
	private static extern bool FreeConsole();

	[DllImport("kernel32.dll")]
	private static extern bool AttachConsole(int processId);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool SetConsoleTitle(string title);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("kernel32.dll")]
	private static extern nint GetStdHandle(int device);

	[DllImport("kernel32.dll")]
	private static extern bool GetConsoleMode(nint handle, out uint mode);

	[DllImport("kernel32.dll")]
	private static extern bool SetConsoleMode(nint handle, uint mode);

	[DllImport("kernel32.dll")]
	private static extern nint GetConsoleWindow();

	[DllImport("user32.dll")]
	private static extern bool MoveWindow(nint hwnd, int x, int y, int width, int height, bool repaint);

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hwnd, int command);

	/// <summary>
	/// The engine's "console" sink: sink flag <c>0x2</c> at <c>logger+0x40</c> is
	/// <c>OutputDebugStringA</c>, and the live flag word is <c>0x47</c>/<c>0x67</c>, so it is on.
	/// </summary>
	[DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
	private static extern void OutputDebugStringA(string text);

	private static void EnableVirtualTerminal()
	{
		try
		{
			nint handle = GetStdHandle(-11); // STD_OUTPUT_HANDLE
			if (handle == nint.Zero || handle == -1)
			{
				return;
			}
			if (GetConsoleMode(handle, out uint mode))
			{
				SetConsoleMode(handle, mode | 0x0004); // ENABLE_VIRTUAL_TERMINAL_PROCESSING
			}
			// A click in the log window starts a QuickEdit selection, and while it is active every
			// console write blocks - the whole viewer froze ("Select Island Viewer - engine log").
			nint input = GetStdHandle(-10); // STD_INPUT_HANDLE
			if (input != nint.Zero && input != -1 && GetConsoleMode(input, out uint inputMode))
			{
				// clear ENABLE_QUICK_EDIT_MODE (0x40); ENABLE_EXTENDED_FLAGS (0x80) makes the clear stick
				SetConsoleMode(input, (inputMode & ~0x40u) | 0x80u);
			}
		}
		catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
		{
		}
	}

	/// <summary>Sizes the log window and parks it on the right edge so it does not cover the render window.</summary>
	private static void ConfigureConsoleWindow()
	{
		// Sizing and positioning are independent: a failed SetBufferSize must not skip the move, and
		// a console that came up maximised ignores MoveWindow until it is restored.
		if (OperatingSystem.IsWindows())
		{
			try
			{
				int columns = Math.Min(96, Math.Max(60, Console.LargestWindowWidth));
				Console.SetBufferSize(columns, 5000);
			}
			catch (ArgumentOutOfRangeException)
			{
			}
			catch (IOException)
			{
			}
		}

		try
		{
			nint window = GetConsoleWindow();
			if (window != nint.Zero)
			{
				ShowWindow(window, 9); // SW_RESTORE
				ConsoleWindowStyler?.Invoke(window);
				int screenWidth = GetSystemMetrics(0);
				int screenHeight = GetSystemMetrics(1);
				int width = Math.Min(780, Math.Max(480, screenWidth / 4));
				int height = Math.Min(900, Math.Max(420, screenHeight - 260));
				MoveWindow(window, Math.Max(0, screenWidth - width - 20), 80, width, height, true);
			}
		}
		catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
		{
		}
	}
}
