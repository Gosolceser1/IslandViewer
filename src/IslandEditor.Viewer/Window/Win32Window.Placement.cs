using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>Window placement remembered across runs (viewer convenience).</summary>
public static partial class Win32Window
{
	/// <summary>
	/// Where the last window rect is remembered. Viewer convenience only: the engine re-reads
	/// <c>Window.ScreenXSize</c>/<c>ScreenYSize</c> from engine.ini each start and does not persist
	/// a position (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md, docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md).
	/// </summary>
	private static string PlacementPath => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		"IslandEditor",
		"window.placement");

	private static (int X, int Y, int W, int H, bool Maximized)? LoadPlacement()
	{
		try
		{
			if (!File.Exists(PlacementPath))
			{
				return null;
			}
			string[] parts = File.ReadAllText(PlacementPath).Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 5)
			{
				return null;
			}
			if (!int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)
				|| !int.TryParse(parts[2], out int w) || !int.TryParse(parts[3], out int h))
			{
				return null;
			}
			if (w < 640 || h < 360)
			{
				return null;
			}
			// Reject a rect that lies entirely off the virtual desktop, e.g. a monitor was unplugged.
			int vx = GetSystemMetrics(76); // SM_XVIRTUALSCREEN
			int vy = GetSystemMetrics(77); // SM_YVIRTUALSCREEN
			int vw = GetSystemMetrics(78); // SM_CXVIRTUALSCREEN
			int vh = GetSystemMetrics(79); // SM_CYVIRTUALSCREEN
			if (x + w <= vx || y + h <= vy || x >= vx + vw || y >= vy + vh)
			{
				return null;
			}
			return (x, y, w, h, parts[4] == "1");
		}
		catch (IOException)
		{
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return null;
		}
	}

	private static bool _persistPlacement = true;

	private static void SavePlacement(nint hwnd)
	{
		// A run with an explicit --size (automated screenshots) must not overwrite the placement a
		// person set interactively.
		if (!_persistPlacement)
		{
			return;
		}
		try
		{
			WINDOWPLACEMENT placement = new() { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
			if (!GetWindowPlacement(hwnd, ref placement))
			{
				return;
			}
			RECT rect = placement.rcNormalPosition;
			string? folder = Path.GetDirectoryName(PlacementPath);
			if (folder != null)
			{
				Directory.CreateDirectory(folder);
			}
			File.WriteAllText(
				PlacementPath,
				$"{rect.left} {rect.top} {rect.right - rect.left} {rect.bottom - rect.top} {(placement.showCmd == SwShowMaximized ? 1 : 0)}");
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
