using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The island chooser for a launch that names no island. Every row, column and filter value comes from
/// the game's own island index (<see cref="IslandCatalog"/>, the shipped .a7minfo records); the
/// layout and colours are viewer UI (<see cref="ViewerTheme"/>).
/// </summary>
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

	/// <summary>One table row: the catalog entry plus the columns derived from it.</summary>
	private sealed record Row(IslandCatalog.Entry Entry, string Name, string Folder, string Region, string Role, string Size, string Grid, int SizeX, string Versions);

	/// <summary>The engine's group of an island (same as File &gt; Open Island): see <see cref="IslandRoleIndex.Group"/>.</summary>
	private static string Folder(IslandCatalog.Entry entry) => IslandRoleIndex.Group(entry);

	private static SolidColorBrush Brush(int rgb) => new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

	/// <summary>The chosen island, or null when the window is closed without a choice.</summary>
	public static IslandCatalog.Entry? Ask(IReadOnlyList<IslandCatalog.Entry> entries)
	{
		Row[] all = entries
			.Where(entry => !entry.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase))
			.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
			.Select(e => new Row(e, e.Name, Folder(e), IslandRoleIndex.Region(e), IslandRoleIndex.Text(e), $"{e.MapSizeX} x {e.MapSizeY}", $"{e.ActiveGridX} x {e.ActiveGridY}", e.MapSizeX, VersionText(e)))
			.ToArray();
		int[] sizes = all.Select(r => r.SizeX).Distinct().OrderBy(x => x).ToArray();
		IslandCatalog.Entry? chosen = null;

		SolidColorBrush surface = Brush(ViewerTheme.Surface);
		SolidColorBrush raised = Brush(ViewerTheme.Raised);
		SolidColorBrush text = Brush(ViewerTheme.Text);
		SolidColorBrush dim = Brush(ViewerTheme.Dim);
		SolidColorBrush accent = Brush(ViewerTheme.Accent);

		// Filters are the distinct values in the catalog, never a typed list.
		const string AnyFolder = "All folders";
		ComboBox folder = new() { Margin = new Thickness(8, 0, 0, 0), MinWidth = 150, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Data folder / session (from the island's .a7minfo path and name)" };
		folder.Items.Add(AnyFolder);
		foreach (string f in all.Select(r => r.Folder).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
		{
			folder.Items.Add(f);
		}
		folder.SelectedIndex = 0;
		const string AnyRegion = "All regions";
		ComboBox region = new() { Margin = new Thickness(8, 0, 0, 0), MinWidth = 130, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Shipped region key (SessionDayTime.RegionOf: RandomIsland/IslandRegion, else the placing session map's TemplateRegion)" };
		region.Items.Add(AnyRegion);
		foreach (string value in all.Select(r => r.Region).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
		{
			region.Items.Add(value);
		}
		region.SelectedIndex = 0;
		ComboBox size = new() { Margin = new Thickness(8, 0, 0, 0), MinWidth = 110, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "World size (.a7minfo MapSize)" };
		size.Items.Add("All sizes");
		foreach (int sx in sizes)
		{
			size.Items.Add($"{sx} WS");
		}
		size.SelectedIndex = 0;

		TextBox filter = new()
		{
			Background = raised,
			Foreground = text,
			CaretBrush = text,
			BorderThickness = new Thickness(0, 0, 0, 2),
			BorderBrush = accent,
			Padding = new Thickness(8, 6, 8, 6),
			FontSize = 14,
			ToolTip = "Search island names (Down moves into the list, Enter opens)",
		};
		TextBlock placeholder = new() { Text = "Search islands", Foreground = dim, Margin = new Thickness(11, 7, 0, 0), IsHitTestVisible = false, FontSize = 14 };
		Grid search = new();
		search.Children.Add(filter);
		search.Children.Add(placeholder);
		TextBlock count = new() { Foreground = dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };

		Grid toolbar = new() { Margin = new Thickness(12, 12, 12, 8) };
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Grid.SetColumn(folder, 1);
		Grid.SetColumn(region, 2);
		Grid.SetColumn(size, 3);
		Grid.SetColumn(count, 4);
		toolbar.Children.Add(search);
		toolbar.Children.Add(folder);
		toolbar.Children.Add(region);
		toolbar.Children.Add(size);
		toolbar.Children.Add(count);

		GridView columns = new();
		columns.Columns.Add(new GridViewColumn { Header = "Island", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Name)), Width = 300 });
		columns.Columns.Add(new GridViewColumn { Header = "Engine group (region · size class · type, or template)", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Folder)), Width = 190 });
		columns.Columns.Add(new GridViewColumn { Header = "Region (shipped)", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Region)), Width = 150 });
		columns.Columns.Add(new GridViewColumn { Header = "Campaign role (shipped template label)", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Role)), Width = 260 });
		columns.Columns.Add(new GridViewColumn { Header = "Versions (RandomIsland IslandBaseName)", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Versions)), Width = 260 });
		columns.Columns.Add(new GridViewColumn { Header = "World size", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Size)), Width = 100 });
		columns.Columns.Add(new GridViewColumn { Header = "Active grid", DisplayMemberBinding = new System.Windows.Data.Binding(nameof(Row.Grid)), Width = 100 });
		Style header = new(typeof(GridViewColumnHeader));
		header.Setters.Add(new Setter(Control.BackgroundProperty, surface));
		header.Setters.Add(new Setter(Control.ForegroundProperty, dim));
		header.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
		header.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
		header.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 4, 6, 6)));
		columns.ColumnHeaderContainerStyle = header;
		ListView list = new()
		{
			View = columns,
			Margin = new Thickness(12, 0, 12, 0),
			Background = surface,
			Foreground = text,
			BorderThickness = new Thickness(0),
			FontSize = 13,
		};
		Style item = new(typeof(ListViewItem));
		item.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(2, 5, 2, 5)));
		item.Setters.Add(new Setter(Control.ForegroundProperty, text));
		// Own row template: the system one paints the selection in the light-theme highlight, which
		// is unreadable on the dark surface. Selected = raised fill with an accent edge.
		FrameworkElementFactory border = new(typeof(Border));
		border.Name = "Row";
		border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
		border.SetValue(Border.BorderThicknessProperty, new Thickness(3, 0, 0, 0));
		border.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
		border.SetValue(Border.PaddingProperty, new Thickness(0, 5, 0, 5));
		border.AppendChild(new FrameworkElementFactory(typeof(GridViewRowPresenter)));
		ControlTemplate rowTemplate = new(typeof(ListViewItem)) { VisualTree = border };
		Trigger hover = new() { Property = UIElement.IsMouseOverProperty, Value = true };
		hover.Setters.Add(new Setter(Border.BackgroundProperty, raised, "Row"));
		Trigger selected = new() { Property = ListBoxItem.IsSelectedProperty, Value = true };
		selected.Setters.Add(new Setter(Border.BackgroundProperty, raised, "Row"));
		selected.Setters.Add(new Setter(Border.BorderBrushProperty, accent, "Row"));
		rowTemplate.Triggers.Add(hover);
		rowTemplate.Triggers.Add(selected);
		item.Setters.Add(new Setter(Control.TemplateProperty, rowTemplate));
		list.ItemContainerStyle = item;
		// Dark drop-downs: the ComboBox popup and box read these system brush keys.
		foreach (ComboBox box in new[] { folder, region, size })
		{
			box.Resources[SystemColors.WindowBrushKey] = raised;
			box.Resources[SystemColors.WindowTextBrushKey] = text;
			box.Resources[SystemColors.ControlBrushKey] = raised;
			box.Resources[SystemColors.ControlTextBrushKey] = text;
			box.Resources[SystemColors.HighlightBrushKey] = accent;
		}

		TextBlock empty = new() { Text = "No island matches. Clear the search or choose another folder, region or size.", Foreground = dim, Margin = new Thickness(24), Visibility = Visibility.Collapsed };
		Grid body = new();
		body.Children.Add(list);
		body.Children.Add(empty);

		Button open = new() { Content = "Open", MinWidth = 96, Padding = new Thickness(12, 6, 12, 6), IsDefault = true, Background = accent, Foreground = surface, BorderThickness = new Thickness(0), ToolTip = "Open the selected island (Enter)" };
		Button cancel = new() { Content = "Cancel", MinWidth = 96, Padding = new Thickness(12, 6, 12, 6), IsCancel = true, Margin = new Thickness(0, 0, 8, 0), Background = raised, Foreground = text, BorderThickness = new Thickness(0), ToolTip = "Close without opening an island (Esc)" };
		TextBlock hint = new() { Text = "Enter open    Esc cancel    Down list", Foreground = dim, VerticalAlignment = VerticalAlignment.Center };
		DockPanel footer = new() { Margin = new Thickness(12), LastChildFill = true };
		DockPanel.SetDock(open, Dock.Right);
		DockPanel.SetDock(cancel, Dock.Right);
		footer.Children.Add(open);
		footer.Children.Add(cancel);
		footer.Children.Add(hint);

		DockPanel root = new() { Background = surface };
		DockPanel.SetDock(toolbar, Dock.Top);
		DockPanel.SetDock(footer, Dock.Bottom);
		root.Children.Add(toolbar);
		root.Children.Add(footer);
		root.Children.Add(body);
		root.SetValue(TextElement.FontFamilyProperty, new FontFamily("Segoe UI Variable Text, Segoe UI"));

		// The loading splash is a full-screen window by the time this dialog opens; a modal chooser
		// must be above it or the launch looks like a loading screen that never asks anything.
		Window window = new() { Title = $"Open Island ({all.Length})", Width = 1220, Height = 680, MinWidth = 900, MinHeight = 360, Content = root, Background = surface, WindowStartupLocation = WindowStartupLocation.Manual, Topmost = true };
		ViewerTheme.ApplyWpf(window);
		void Refresh()
		{
			string query = filter.Text.Trim();
			string? wantFolder = folder.SelectedItem is string f && f != AnyFolder ? f : null;
			string? wantRegion = region.SelectedItem is string rg && rg != AnyRegion ? rg : null;
			int? wantSize = size.SelectedIndex > 0 ? sizes[size.SelectedIndex - 1] : null;
			Row[] shown = all.Where(r =>
				(query.Length == 0 || r.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
				&& (wantFolder == null || string.Equals(r.Folder, wantFolder, StringComparison.OrdinalIgnoreCase))
				&& (wantRegion == null || string.Equals(r.Region, wantRegion, StringComparison.OrdinalIgnoreCase))
				&& (wantSize == null || r.SizeX == wantSize)).ToArray();
			list.ItemsSource = shown;
			list.SelectedIndex = shown.Length > 0 ? 0 : -1;
			count.Text = $"{shown.Length} of {all.Length}";
			placeholder.Visibility = filter.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			empty.Visibility = shown.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			open.IsEnabled = shown.Length > 0;
		}
		void Accept(string source)
		{
			if (list.SelectedItem is not Row row)
			{
				Console.WriteLine($"island   chooser: {source} with no selection; ignored");
				return;
			}
			chosen = row.Entry;
			Console.WriteLine($"island   chooser: {row.Name} selected by {source} (index {list.SelectedIndex} of {list.Items.Count}, filter '{filter.Text}')");
			window.Close();
		}
		filter.TextChanged += (_, _) => Refresh();
		folder.SelectionChanged += (_, _) => Refresh();
		region.SelectionChanged += (_, _) => Refresh();
		size.SelectionChanged += (_, _) => Refresh();
		filter.PreviewKeyDown += (_, e) =>
		{
			if (e.Key == Key.Down && list.Items.Count > 0)
			{
				list.Focus();
				(list.ItemContainerGenerator.ContainerFromIndex(Math.Max(0, list.SelectedIndex)) as ListViewItem)?.Focus();
				e.Handled = true;
			}
		};
		list.MouseDoubleClick += (_, _) => Accept("double-click");
		open.Click += (_, _) => Accept("Open button");
		window.SourceInitialized += (_, _) => Win32Window.ApplyDarkChrome(new WindowInteropHelper(window).Handle);
		window.Loaded += (_, _) =>
		{
			// WPF's CenterScreen put this dialog off the right edge on this 4K/150 % desktop (measured
			// at x=3610 on a 3840-wide screen, 2026-11-14). Position it with physical pixels instead:
			// the process is per-monitor DPI aware, and the work area is the monitor's own.
			CentreOnWorkArea(window);
			filter.Focus();
		};
		Refresh();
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

	/// <summary>The other shipped versions of an island (asset names), or empty when no RandomIsland asset links one.</summary>
	private static string VersionText(IslandCatalog.Entry entry)
	{
		IReadOnlyList<SessionDayTime.IslandVersion> versions = IslandRoleIndex.Versions(entry);
		string own = entry.ContainerPath.Replace('\\', '/');
		return string.Join(", ", versions
			.Where(version => !string.Equals(version.Path, own, StringComparison.OrdinalIgnoreCase))
			.Select(version => version.AssetName));
	}
}
