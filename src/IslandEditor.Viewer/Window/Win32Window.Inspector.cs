using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>The Object Info window: a read-only, selectable text view of whatever was last clicked.</summary>
public static partial class Win32Window
{
	private const uint WsVScroll = 0x00200000;
	private const uint EsMultiline = 0x0004;
	private const uint EsAutoVScroll = 0x0040;
	private const uint EsReadOnly = 0x0800;
	private const int CwUseDefault = unchecked((int)0x80000000);

	/// <summary>Viewer layout rule: the window's opening size.</summary>
	private const int InspectorWidth = 620;
	private const int InspectorHeight = 760;

	internal const string InspectorTitle = "Object Info";

	private static nint _inspector;

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hwnd);

	/// <summary>Shows <paramref name="text"/>, reopening the window if the user closed it.</summary>
	private static void ShowInspector(string text)
	{
		if (_inspector == nint.Zero || !IsWindow(_inspector))
		{
			_inspector = CreateWindowEx(0, "EDIT", InspectorTitle, WsOverlappedWindow | WsVisible | WsVScroll | EsMultiline | EsAutoVScroll | EsReadOnly, CwUseDefault, CwUseDefault, InspectorWidth, InspectorHeight, _hwnd, nint.Zero, GetModuleHandle(null), nint.Zero);
			if (_inspector == nint.Zero)
			{
				Console.WriteLine($"NOT FOUND  object info window could not be created: {Marshal.GetLastWin32Error()}");
				return;
			}
		}
		// An EDIT control's window text is its content, so the title is set at creation only and the
		// object's name is the first line.
		SetWindowText(_inspector, text);
	}
}
