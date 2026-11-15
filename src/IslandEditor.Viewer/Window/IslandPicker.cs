using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>The island chooser for a launch that names no island. The list is the game's own island index.</summary>
internal static class IslandPicker
{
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

	private const int SpiGetWorkArea = 0x30;
	private const uint SwpNoSize = 0x0001, SwpNoZOrder = 0x0004;

	/// <summary>The chosen island, or null when the window is closed without a choice.</summary>
	public static IslandCatalog.Entry? Ask(IReadOnlyList<IslandCatalog.Entry> entries)
	{
		IslandCatalog.Entry[] all = entries.Where(entry => !entry.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase)).OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToArray();
		IslandCatalog.Entry? chosen = null;
		TextBox filter = new() { Margin = new Thickness(8) };
		ListBox list = new() { Margin = new Thickness(8, 0, 8, 8), DisplayMemberPath = nameof(IslandCatalog.Entry.Name), ItemsSource = all };
		Button open = new() { Content = "Open", Width = 90, Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Right, IsDefault = true };
		DockPanel root = new();
		DockPanel.SetDock(filter, Dock.Top);
		DockPanel.SetDock(open, Dock.Bottom);
		root.Children.Add(filter);
		root.Children.Add(open);
		root.Children.Add(list);
		// The loading splash is a full-screen window by the time this dialog opens; a modal chooser
		// must be above it or the launch looks like a loading screen that never asks anything.
		Window window = new() { Title = $"Open Island ({all.Length})", Width = 460, Height = 640, Content = root, WindowStartupLocation = WindowStartupLocation.Manual, Topmost = true };
		void Accept(string source)
		{
			if (list.SelectedItem is not IslandCatalog.Entry entry)
			{
				Console.WriteLine($"island   chooser: {source} with no selection; ignored");
				return;
			}
			chosen = entry;
			Console.WriteLine($"island   chooser: {entry.Name} selected by {source} (index {list.SelectedIndex} of {list.Items.Count}, filter '{filter.Text}')");
			window.Close();
		}
		filter.TextChanged += (_, _) =>
		{
			list.ItemsSource = all.Where(entry => entry.Name.Contains(filter.Text, StringComparison.OrdinalIgnoreCase)).ToArray();
			list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
		};
		list.MouseDoubleClick += (_, _) => Accept("double-click");
		open.Click += (_, _) => Accept("Open button");
		window.Loaded += (_, _) =>
		{
			// WPF's CenterScreen put this dialog off the right edge on this 4K/150 % desktop (measured
			// at x=3610 on a 3840-wide screen, 2026-11-14). Position it with physical pixels instead:
			// the process is per-monitor DPI aware, and the work area is the monitor's own.
			CentreOnWorkArea(window);
			filter.Focus();
		};
		Console.WriteLine($"island   chooser: {all.Length} island(s) listed; waiting for a choice");
		window.ShowDialog();
		Console.WriteLine(chosen is null
			? "island   chooser: closed without a choice"
			: $"island   chooser: {chosen.Name} chosen");
		return chosen;
	}

	/// <summary>Centres the dialog on the primary monitor's work area, in physical pixels.</summary>
	private static void CentreOnWorkArea(Window window)
	{
		nint hwnd = new WindowInteropHelper(window).EnsureHandle();
		if (!SystemParametersInfoW(SpiGetWorkArea, 0, out Rect work, 0) || !GetWindowRect(hwnd, out Rect rect))
		{
			return;
		}
		int width = rect.Right - rect.Left;
		int height = rect.Bottom - rect.Top;
		int x = work.Left + Math.Max(0, (work.Right - work.Left - width) / 2);
		int y = work.Top + Math.Max(0, (work.Bottom - work.Top - height) / 2);
		SetWindowPos(hwnd, nint.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder);
		Console.WriteLine($"island   chooser: window {width}x{height} at {x},{y} inside the work area {work.Left},{work.Top}..{work.Right},{work.Bottom}");
	}
}
