namespace IslandEditor.Viewer;

/// <summary>Dark DWM window chrome (viewer UI choice).</summary>
public static partial class Win32Window
{
	/// <summary>
	/// Modern chrome on Windows 11/10: dark title bar, rounded corners, and the frame extended into
	/// the client area. Older builds reject the attributes, so this is best-effort.
	/// </summary>
	private static void ApplyModernChrome(nint hwnd)
	{
		try
		{
			int dark = 1;
			DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
			int corner = 2; // DWMWCP_ROUND
			DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
			// Caption/border/text colours are COLORREF 0x00BBGGRR. These are viewer UI choices that
			// match the in-scene log panel; the engine's own window uses the system chrome
			// (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md), so this is a deliberate deviation, not engine behaviour.
			// All three need Windows 11; on older builds the calls fail and the default chrome stays.
			int caption = unchecked((int)0x00201812); // RGB(18, 24, 32)
			DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
			int border = unchecked((int)0x00301812); // RGB(18, 24, 48)
			DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int)); // DWMWA_BORDER_COLOR
			int text = unchecked((int)0x00F0E6D8); // RGB(216, 230, 240)
			DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int)); // DWMWA_TEXT_COLOR
			MARGINS margins = new() { cxLeftWidth = 1, cxRightWidth = 1, cyTopHeight = 1, cyBottomHeight = 1 };
			DwmExtendFrameIntoClientArea(hwnd, ref margins);
		}
		catch
		{
			// Older Windows: keep the default chrome.
		}
	}
}
