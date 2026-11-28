using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// Dark menu BAR (viewer UI rule, not game data). uxtheme's ForceDark mode only darkens popup menus; the
/// bar itself is drawn by user32 through the undocumented UAH messages, so the window paints the bar
/// background (WM_UAHDRAWMENU) and each top-level item (WM_UAHDRAWMENUITEM) itself. Menu behaviour —
/// Alt mnemonics, F10, accelerators, hot tracking, popups — stays in DefWindowProc; only pixels change.
/// Colours: the bar uses the DWM caption colour set in <see cref="ApplyModernChrome"/> so bar and title
/// read as one strip; hover/open uses <see cref="ViewerTheme.Raised"/>; text uses ViewerTheme.Text/Dim.
/// </summary>
public static partial class Win32Window
{
	private const uint WmUahDrawMenu = 0x0091;
	private const uint WmUahDrawMenuItem = 0x0092;
	private const uint WmNcPaint = 0x0085;
	private const uint WmNcActivate = 0x0086;

	/// <summary>Caption colour as COLORREF, shared with <see cref="ApplyModernChrome"/> (RGB 18,24,32).</summary>
	private const int CaptionColorRef = 0x00201812;

	// DRAWITEMSTRUCT (x64): itemState @16, hDC @32, rcItem @40; UAHMENU follows at 64 (hmenu @64);
	// UAHMENUITEM.iPosition at 88. Layout of the UAHDRAWMENUITEM used by the dark-menubar technique.
	private const int DisItemState = 16, DisHdc = 32, DisRect = 40, UmHmenu = 64, UmiPosition = 88;
	private const uint OdsSelected = 0x0001, OdsGrayed = 0x0002, OdsDisabled = 0x0004, OdsHotLight = 0x0040, OdsInactive = 0x0080, OdsNoAccel = 0x0100;
	private const uint DtCenter = 0x1, DtVCenter = 0x4, DtSingleLine = 0x20, DtHidePrefix = 0x00100000;

	[StructLayout(LayoutKind.Sequential)]
	private struct MENUBARINFO
	{
		public int cbSize;
		public RECT rcBar;
		public nint hMenu;
		public nint hwndMenu;
		public int flags;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct MENUITEMINFO
	{
		public int cbSize;
		public uint fMask, fType, fState, wID;
		public nint hSubMenu, hbmpChecked, hbmpUnchecked, dwItemData;
		public nint dwTypeData;
		public int cch;
		public nint hbmpItem;
	}

	[DllImport("user32.dll")]
	private static extern bool GetMenuBarInfo(nint hwnd, int idObject, int idItem, ref MENUBARINFO info);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool GetMenuItemInfoW(nint menu, uint item, bool byPosition, ref MENUITEMINFO info);

	[DllImport("user32.dll")]
	private static extern nint GetWindowDC(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hwnd, nint dc);

	[DllImport("user32.dll")]
	private static extern int FillRect(nint dc, ref RECT rect, nint brush);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int DrawTextW(nint dc, string text, int count, ref RECT rect, uint format);

	[DllImport("gdi32.dll")]
	private static extern nint CreateSolidBrush(int colorRef);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint obj);

	[DllImport("gdi32.dll")]
	private static extern int SetTextColor(nint dc, int colorRef);

	[DllImport("gdi32.dll")]
	private static extern int SetBkMode(nint dc, int mode);

	private static nint _menuBarBrush, _menuHotBrush;

	private static nint MenuBarBrush => _menuBarBrush != 0 ? _menuBarBrush : _menuBarBrush = CreateSolidBrush(CaptionColorRef);

	private static nint MenuHotBrush => _menuHotBrush != 0 ? _menuHotBrush : _menuHotBrush = CreateSolidBrush(ViewerTheme.ColorRef(ViewerTheme.Raised));

	/// <summary>Handles the UAH menubar messages; false leaves the message to the caller's default path.</summary>
	private static bool TryDarkMenuBar(nint hwnd, uint message, nint wParam, nint lParam, out nint result)
	{
		result = 0;
		switch (message)
		{
			case WmUahDrawMenu:
			{
				nint dc = Marshal.ReadIntPtr(lParam, 8); // UAHMENU.hdc
				if (!MenuBarWindowRect(hwnd, out RECT bar))
				{
					return false;
				}
				FillRect(dc, ref bar, MenuBarBrush);
				result = 1;
				return true;
			}
			case WmUahDrawMenuItem:
			{
				uint state = (uint)Marshal.ReadInt32(lParam, DisItemState);
				nint dc = Marshal.ReadIntPtr(lParam, DisHdc);
				RECT rect = Marshal.PtrToStructure<RECT>(lParam + DisRect);
				nint menu = Marshal.ReadIntPtr(lParam, UmHmenu);
				int position = Marshal.ReadInt32(lParam, UmiPosition);
				string text = MenuItemText(menu, position);
				bool hot = (state & (OdsHotLight | OdsSelected)) != 0;
				bool grey = (state & (OdsGrayed | OdsDisabled | OdsInactive)) != 0;
				FillRect(dc, ref rect, hot ? MenuHotBrush : MenuBarBrush);
				SetBkMode(dc, 1); // TRANSPARENT
				SetTextColor(dc, ViewerTheme.ColorRef(grey ? ViewerTheme.Dim : ViewerTheme.Text));
				uint format = DtCenter | DtVCenter | DtSingleLine | ((state & OdsNoAccel) != 0 ? DtHidePrefix : 0);
				DrawTextW(dc, text, text.Length, ref rect, format);
				result = 1;
				return true;
			}
			case WmNcPaint:
			case WmNcActivate:
				// user32 draws a 1-px light line under the bar after the UAH paint; cover it.
				result = DefWindowProc(hwnd, message, wParam, lParam);
				if (MenuBarWindowRect(hwnd, out RECT under))
				{
					under.top = under.bottom;
					under.bottom += 1;
					nint windowDc = GetWindowDC(hwnd);
					FillRect(windowDc, ref under, MenuBarBrush);
					ReleaseDC(hwnd, windowDc);
				}
				return true;
		}
		return false;
	}

	/// <summary>The menu bar rectangle in window coordinates (GetMenuBarInfo returns screen ones).</summary>
	private static bool MenuBarWindowRect(nint hwnd, out RECT bar)
	{
		bar = default;
		MENUBARINFO info = new() { cbSize = Marshal.SizeOf<MENUBARINFO>() };
		if (!GetMenuBarInfo(hwnd, -3, 0, ref info) || !GetWindowRect(hwnd, out RECT window)) // OBJID_MENU
		{
			return false;
		}
		bar = info.rcBar;
		bar.left -= window.left;
		bar.right -= window.left;
		bar.top -= window.top;
		bar.bottom -= window.top;
		return bar.bottom > bar.top;
	}

	private static string MenuItemText(nint menu, int position)
	{
		const uint MiimString = 0x40;
		MENUITEMINFO info = new() { cbSize = Marshal.SizeOf<MENUITEMINFO>(), fMask = MiimString };
		if (!GetMenuItemInfoW(menu, (uint)position, true, ref info) || info.cch <= 0)
		{
			return string.Empty;
		}
		info.cch++;
		nint buffer = Marshal.AllocHGlobal(info.cch * 2);
		try
		{
			info.dwTypeData = buffer;
			return GetMenuItemInfoW(menu, (uint)position, true, ref info) ? Marshal.PtrToStringUni(buffer) ?? string.Empty : string.Empty;
		}
		finally
		{
			Marshal.FreeHGlobal(buffer);
		}
	}
}
