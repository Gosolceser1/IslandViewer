using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>Win32 constants, structs and P/Invoke declarations used by the window.</summary>
public static partial class Win32Window
{
	private const uint WsOverlapped = 0x00000000;
	private const uint WsCaption = 0x00C00000;
	private const uint WsSysMenu = 0x00080000;
	private const uint WsMinimizeBox = 0x00020000;
	private const uint WsMaximizeBox = 0x00010000;
	private const uint WsThickFrame = 0x00040000;
	private const uint WsVisible = 0x10000000;
	private const int SwShowNormal = 1;
	private const int SwShowMaximized = 3;
	/// <summary>SW_RESTORE (winuser.h): un-maximises a window before a SetWindowPos resize.</summary>
	private const int SwRestore = 9;
	private const int IdcArrow = 32512;
	private const int BlackBrush = 4;
	private const int GwlStyle = -16;
	private const uint WsOverlappedWindow = 0x00CF0000;
	private const uint SwpNoZOrder = 0x0004;
	private const uint SwpFrameChanged = 0x0020;
	private const uint MonitorDefaultToNearest = 0x00000002;
	private const uint EsContinuous = 0x80000000;
	private const uint EsDisplayRequired = 0x00000002;
	private const uint CsHRedraw = 0x0002;
	private const uint CsVRedraw = 0x0001;
	private const uint CsDblClks = 0x0008;
	private const uint MfString = 0x00000000;
	private const uint MfPopup = 0x00000010;
	private const uint MfSeparator = 0x00000800;
	private const uint MfChecked = 0x00000008;
	private const uint MfGrayed = 0x00000001;
	private const int VkEscape = 0x1B;
	private const uint WmClose = 0x0010;
	private const uint WmDestroy = 0x0002;
	private const uint WmEraseBkgnd = 0x0014;
	private const uint WmInitMenuPopup = 0x0117;
	private const uint WmCommand = 0x0111;
	private const uint WmLButtonDown = 0x0201;
	private const uint WmLButtonDblClk = 0x0203;
	private const uint WmRButtonDown = 0x0204;
	private const uint WmMButtonDown = 0x0207;
	private const uint WmLButtonUp = 0x0202;
	private const uint WmRButtonUp = 0x0205;
	private const uint WmMButtonUp = 0x0208;
	private const uint WmEnterMenuLoop = 0x0211;
	private const uint WmCaptureChanged = 0x0215;
	private const uint WmKillFocus = 0x0008;
	private const uint WmMouseMove = 0x0200;
	private const uint WmMouseWheel = 0x020A;
	private const uint WmSize = 0x0005;
	private const uint WmGetMinMaxInfo = 0x0024;
	private const uint WmDpiChanged = 0x02E0;
	private const uint WmKeyDown = 0x0100;
	private const uint WmChar = 0x0102;

	[DllImport("user32.dll")]
	private static extern bool ScreenToClient(nint hwnd, ref POINT point);

	/// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 ((HANDLE)-4, windef.h).</summary>
	private static readonly nint DpiAwarenessContextPerMonitorAwareV2 = -4;

	[DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
	private static extern bool SetProcessDpiAwarenessContext(nint value);

	private delegate nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WNDCLASSEX
	{
		public int cbSize;
		public uint style;
		public nint lpfnWndProc;
		public int cbClsExtra;
		public int cbWndExtra;
		public nint hInstance;
		public nint hIcon;
		public nint hCursor;
		public nint hbrBackground;
		public string? lpszMenuName;
		public string lpszClassName;
		public nint hIconSm;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct RECT
	{
		public int left;
		public int top;
		public int right;
		public int bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct POINT
	{
		public int X;
		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MINMAXINFO
	{
		public POINT Reserved;
		public POINT MaxSize;
		public POINT MaxPosition;
		public POINT MinTrackSize;
		public POINT MaxTrackSize;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MONITORINFO
	{
		public int cbSize;
		public RECT rcMonitor;
		public RECT rcWork;
		public uint dwFlags;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct WINDOWPLACEMENT
	{
		public int length;
		public int flags;
		public int showCmd;
		public POINT ptMinPosition;
		public POINT ptMaxPosition;
		public RECT rcNormalPosition;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MARGINS
	{
		public int cxLeftWidth;
		public int cxRightWidth;
		public int cyTopHeight;
		public int cyBottomHeight;
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

	[DllImport("dwmapi.dll")]
	private static extern int DwmExtendFrameIntoClientArea(nint hwnd, ref MARGINS margins);

	[DllImport("user32.dll", EntryPoint = "PostMessageW", ExactSpelling = true)]
	private static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

	[DllImport("user32.dll", ExactSpelling = true)]
	private static extern nint SetCapture(nint hwnd);

	[DllImport("user32.dll", ExactSpelling = true)]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll", EntryPoint = "SetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern bool SetWindowText(nint hwnd, string text);

	private const int SmCxScreen = 0, SmCyScreen = 1, SmXVirtualScreen = 76, SmYVirtualScreen = 77, SmCxVirtualScreen = 78, SmCyVirtualScreen = 79;

	[DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
	private static extern int MessageBox(nint hwnd, string text, string caption, uint type);

	/// <summary>A failure the user must see: a windowed viewer has no console to read it from.</summary>
	internal static void ShowError(string message) => MessageBox(nint.Zero, message, "Island Viewer", 0x10);

	/// <summary>True when any part of the rectangle is on a monitor that exists now.</summary>
	private static bool IsOnScreen(int x, int y, int width, int height)
	{
		int left = GetSystemMetrics(SmXVirtualScreen), top = GetSystemMetrics(SmYVirtualScreen);
		// The whole rect must fit: an overlap test kept a remembered rect that hung off the right and
		// bottom edges, so the window opened off centre and partly off screen (2026-11-24).
		return x >= left && y >= top
			&& x + width <= left + GetSystemMetrics(SmCxVirtualScreen)
			&& y + height <= top + GetSystemMetrics(SmCyVirtualScreen);
	}

	[DllImport("user32.dll", EntryPoint = "RegisterClassExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
	private static extern ushort RegisterClassEx(ref WNDCLASSEX windowClass);

	[DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
	private static extern nint CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

	// Must be the W entry point: the class is registered with RegisterClassExW, so WM_SETTEXT from
	// SetWindowTextW carries UTF-16. Without an EntryPoint, DllImport bound DefWindowProcA, which read
	// the UTF-16 title as ANSI and stopped at the first zero byte - the title bar showed only "I".
	[DllImport("user32.dll", EntryPoint = "DefWindowProcW", ExactSpelling = true)]
	private static extern nint DefWindowProc(nint hwnd, uint message, nint wParam, nint lParam);

	[DllImport("user32.dll")]
	private static extern bool DestroyWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hwnd, int command);

	/// <summary>The loading splash owns the foreground while the island is read; the viewer takes it back.</summary>
	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint hwnd);

	[DllImport("user32.dll", ExactSpelling = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool IsZoomed(nint hwnd);

	[DllImport("user32.dll")]
	private static extern nint CreateMenu();

	[DllImport("user32.dll")]
	private static extern nint CreatePopupMenu();

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool AppendMenuW(nint menu, uint flags, int id, string? text);

	/// <summary>Popup entries carry a submenu HANDLE in the id field, so it must stay pointer-sized.</summary>
	[DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
	private static extern bool AppendMenuPopup(nint menu, uint flags, nint id, string? text);

	[DllImport("user32.dll")]
	private static extern bool SetMenu(nint hwnd, nint menu);

	[DllImport("user32.dll")]
	private static extern int CheckMenuItem(nint menu, int id, uint check);

	[DllImport("user32.dll")]
	private static extern bool DrawMenuBar(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool UpdateWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern void PostQuitMessage(int exitCode);

	[DllImport("user32.dll")]
	private static extern nint LoadCursor(nint instance, nint cursor);

	[DllImport("gdi32.dll")]
	private static extern nint GetStockObject(int objectIndex);

	[DllImport("user32.dll")]
	private static extern bool AdjustWindowRectEx(ref RECT rect, uint style, bool menu, uint exStyle);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? moduleName);

	[DllImport("user32.dll")]
	private static extern bool SetProcessDPIAware();

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern nint GetWindowLongPtr(nint hwnd, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hwnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool GetClientRect(nint hwnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, uint flags);

	[DllImport("user32.dll")]
	private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

	[DllImport("kernel32.dll")]
	private static extern uint SetThreadExecutionState(uint flags);

	[DllImport("user32.dll")]
	private static extern bool GetWindowPlacement(nint hwnd, ref WINDOWPLACEMENT placement);

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);
}
