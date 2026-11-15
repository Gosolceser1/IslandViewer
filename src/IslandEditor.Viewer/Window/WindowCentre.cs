using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace IslandEditor.Viewer;

/// <summary>
/// Places a dialog on the primary monitor's work area in physical pixels.
///
/// <para>
/// WPF's <see cref="WindowStartupLocation.CenterScreen"/> is wrong on this desktop: a 460-wide dialog
/// landed at x=3610 on a 3840-wide screen at 150 % scaling (measured 2026-11-14), i.e. off the right
/// edge, and the same happened to the launch picker. The process is per-monitor DPI aware, so the work
/// area and the window rect are both physical pixels and the arithmetic below is exact.
/// </para>
/// </summary>
internal static class WindowCentre
{
	private const int SpiGetWorkArea = 0x30;
	private const uint SwpNoSize = 0x0001, SwpNoZOrder = 0x0004;

	[DllImport("user32.dll")]
	private static extern bool SystemParametersInfoW(int action, int parameter, out Rect value, int flags);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint window, out Rect rect);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

	[StructLayout(LayoutKind.Sequential)]
	private struct Rect
	{
		public int Left, Top, Right, Bottom;
	}

	/// <summary>Centres the window on the work area; returns the rect it was given, for the log.</summary>
	public static string Centre(Window window)
	{
		nint hwnd = new WindowInteropHelper(window).EnsureHandle();
		if (!SystemParametersInfoW(SpiGetWorkArea, 0, out Rect work, 0) || !GetWindowRect(hwnd, out Rect rect))
		{
			return "work area unavailable; the window keeps its position";
		}
		int width = rect.Right - rect.Left;
		int height = rect.Bottom - rect.Top;
		int x = work.Left + Math.Max(0, (work.Right - work.Left - width) / 2);
		int y = work.Top + Math.Max(0, (work.Bottom - work.Top - height) / 2);
		SetWindowPos(hwnd, nint.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder);
		return $"{width}x{height} at {x},{y} inside the work area {work.Left},{work.Top}..{work.Right},{work.Bottom}";
	}
}
