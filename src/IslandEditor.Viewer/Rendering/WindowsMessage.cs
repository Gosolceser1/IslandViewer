using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>The Win32 <c>MSG</c> structure (winuser.h), in the layout <c>PeekMessage</c>/<c>DispatchMessage</c> expect.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WindowsMessage
{
	public nint hwnd;
	public uint message;
	public nint wParam;
	public nint lParam;
	public uint time;
	public int x;
	public int y;
}
