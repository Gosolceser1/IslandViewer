using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>Sets clipboard text from any thread (the render thread is not STA).</summary>
public static class LogClipboard
{
	public static bool SetText(string text)
	{
		bool ok = false;
		void Set()
		{
			try
			{
				Clipboard.SetText(text);
				ok = true;
			}
			catch (System.Runtime.InteropServices.ExternalException)
			{
				ok = false;
			}
		}
		if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
		{
			Set();
			return ok;
		}
		Thread thread = new(Set) { IsBackground = true };
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join(2000);
		return ok;
	}
}

/// <summary>
/// Owns the pop-up log window (L in the log panel). The viewer loop is Win32, so the window runs on its
/// own STA thread with its own dispatcher; under the --wpf host the existing dispatcher is reused.
/// </summary>
public sealed class LogWindowHost
{
	private Dispatcher? _dispatcher;
	private Window? _window;

	public void Show()
	{
		if (Application.Current is { } app)
		{
			app.Dispatcher.BeginInvoke(Present);
			return;
		}
		if (_dispatcher != null)
		{
			_dispatcher.BeginInvoke(Present);
			return;
		}
		Thread thread = new(() =>
		{
			_dispatcher = Dispatcher.CurrentDispatcher;
			Present();
			Dispatcher.Run();
		})
		{ IsBackground = true, Name = "log window" };
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
	}

	private void Present()
	{
		if (_window is { IsLoaded: true })
		{
			_window.Activate();
			return;
		}
		_window = LogWindow.Create();
		_window.Show();
	}
}

/// <summary>
/// The detached log window: the same rows as the in-scene panel (<see cref="LogView"/>: time, icon,
/// severity, module, code, message with short file names and the full path in the tooltip, repeats as
/// xN), with a search box, severity toggles with counts, code and module filters, the subsystem summary,
/// a load timeline tab, copy, open run folder, and follow / jump to latest. Palette and type scale are
/// the Object Info window's.
/// </summary>
public static class LogWindow
{
	private static Brush B(uint rgb)
	{
		SolidColorBrush brush = new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
		brush.Freeze();
		return brush;
	}

	private static Brush Tint(uint rgb, double alpha)
	{
		SolidColorBrush brush = new(Color.FromArgb((byte)(alpha * 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
		brush.Freeze();
		return brush;
	}

	// Object Info window anchors (ObjectInfoWindow.cs Surface/Card/CardStroke/Input).
	private static readonly Brush Surface = B(0x202020);
	private static readonly Brush Card = B(0x2B2B2B);
	private static readonly Brush CardStroke = B(0x3A3A3A);
	private static readonly Brush Input = B(0x1C1C1C);
	private static readonly Brush TextPrimary = B(LogView.TextPrimary);
	private static readonly Brush TextSecondary = B(LogView.TextSecondary);
	private static readonly Brush TextTertiary = B(LogView.TextTertiary);
	private static readonly Brush Accent = B(LogView.Accent);
	private static readonly FontFamily UiFont = new("Segoe UI Variable Text, Segoe UI, sans-serif");
	private static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, monospace");
	private const double UiSize = 12.5;

	/// <summary>One list item; the WPF bindings read these properties.</summary>
	public sealed class Item
	{
		public Item(LogViewRow row)
		{
			Row = row;
		}

		public LogViewRow Row { get; }

		public string Time => Row.TimeText;

		public string Icon => LogView.Icon(Row.Severity);

		public string Severity => LogView.Label(Row.Severity).Trim();

		public string Module => DebugLog.ModuleName(Row.Module);

		public string Code => Row.Code;

		public string Message => Row.Message;

		public string Repeat => Row.Count > 1 ? $"x{Row.Count:N0}" : "";

		public Brush Colour => B(LogView.Rgb(Row.Severity));

		public string Tip => Row.Paths.Count == 0
			? $"{Row.Entry.ModuleName}::{Row.Source}\n{Row.FullMessage}"
			: $"{Row.Entry.ModuleName}::{Row.Source}\n" + string.Join("\n", Row.Paths.Select(p => p.Full).Distinct());
	}

	public static Window Create()
	{
		Window window = new()
		{
			Title = $"Island Viewer - engine log  ({DebugLog.SessionId})",
			Width = 1280,
			Height = 760,
			Background = Surface,
			Foreground = TextPrimary,
			FontFamily = UiFont,
			FontSize = UiSize,
		};
		ViewerTheme.ApplyWpf(window);
		LogWindowView view = new(window);
		window.Content = view.Root;
		window.Closed += (_, _) => view.Stop();
		return window;
	}

	/// <summary>The window content, built without a window (for the image harness and the tests).</summary>
	public static FrameworkElement CreateContent(out Action refresh)
	{
		LogWindowView view = new(null);
		refresh = view.Refresh;
		return view.Root;
	}

	private sealed class LogWindowView
	{
		private readonly LogViewFilter _filter = new() { Severities = LogSeverityMask.All };
		private readonly ObservableCollection<Item> _items = [];
		private readonly ListView _list;
		private readonly TextBox _search;
		private readonly Dictionary<LogSeverity, ToggleButton> _toggles = [];
		private readonly ComboBox _code;
		private readonly ComboBox _module;
		private readonly TextBlock _summary;
		private readonly TextBlock _status;
		private readonly Button _jump;
		private readonly ItemsControl _grouped;
		private readonly ItemsControl _timeline;
		private readonly TabControl _tabs;
		private readonly DispatcherTimer? _timer;
		private int _version = -1;
		private bool _follow = true;
		private string _filterKey = "";

		public FrameworkElement Root { get; }

		public LogWindowView(Window? window)
		{
			_search = new TextBox
			{
				Width = 280,
				Background = Input,
				Foreground = TextPrimary,
				BorderBrush = CardStroke,
				CaretBrush = TextPrimary,
				Padding = new Thickness(6, 3, 6, 3),
				VerticalContentAlignment = VerticalAlignment.Center,
				ToolTip = "Search (Ctrl+F): every word must occur in the message, code, module or class",
			};
			_search.TextChanged += (_, _) => Changed();
			Grid searchBox = new();
			TextBlock placeholder = new() { Text = "  search  (Ctrl+F)", Foreground = TextTertiary, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
			_search.TextChanged += (_, _) => placeholder.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			searchBox.Children.Add(_search);
			searchBox.Children.Add(placeholder);

			WrapPanel bar = new() { Margin = new Thickness(12, 10, 12, 6) };
			bar.Children.Add(searchBox);
			foreach (LogSeverity s in Enum.GetValues<LogSeverity>())
			{
				ToggleButton toggle = new()
				{
					IsChecked = true,
					Margin = new Thickness(8, 0, 0, 0),
					Padding = new Thickness(8, 3, 8, 3),
					Foreground = B(LogView.Rgb(s)),
					Background = Tint(LogView.Rgb(s), 0.12),
					BorderBrush = Tint(LogView.Rgb(s), 0.45),
					ToolTip = $"Show {LogView.Name(s)} ({(int)s + 1})",
					Template = Flat(typeof(ToggleButton), selectable: false),
				};
				LogSeverity captured = s;
				toggle.Click += (_, _) =>
				{
					_filter.Toggle(captured);
					Changed();
				};
				_toggles[s] = toggle;
				bar.Children.Add(toggle);
			}
			_code = Combo(["all codes", "RO-", "NF-", "CLAMP-"], "Code filter (F6): a prefix or one code");
			_code.SelectionChanged += (_, _) => Changed();
			bar.Children.Add(_code);
			_module = Combo(["all modules", .. Enum.GetValues<LogModule>().Select(DebugLog.ModuleName)], "Engine module");
			_module.SelectionChanged += (_, _) => Changed();
			bar.Children.Add(_module);
			CheckBox collapse = new() { Content = "collapse repeats", IsChecked = true, Foreground = TextSecondary, Margin = new Thickness(10, 4, 0, 0) };
			collapse.Click += (_, _) =>
			{
				_filter.Collapse = collapse.IsChecked == true;
				Changed();
			};
			bar.Children.Add(collapse);
			bar.Children.Add(ButtonFor("Copy", "Copy the selected rows, or all shown rows (Ctrl+C)", Copy));
			bar.Children.Add(ButtonFor("Open run folder", "events.jsonl, report.md, summary.json (O)", () => _status!.Text = Dx12Viewer.OpenRunFolder()));
			_jump = ButtonFor("Jump to latest", "Follow new lines again (End)", JumpToLatest);
			_jump.Visibility = Visibility.Collapsed;
			bar.Children.Add(_jump);

			_summary = new TextBlock { Margin = new Thickness(14, 0, 14, 6), Foreground = TextSecondary, TextWrapping = TextWrapping.Wrap };

			_list = new ListView
			{
				ItemsSource = _items,
				Background = Surface,
				Foreground = TextPrimary,
				BorderThickness = new Thickness(0),
				FontFamily = MonoFont,
				FontSize = 12,
				SelectionMode = SelectionMode.Extended,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
			};
			ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
			_list.ItemTemplate = RowTemplate();
			_list.ItemContainerStyle = ContainerStyle();
			_list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll));
			ContextMenu menu = new();
			MenuItem copyLine = new() { Header = "Copy (Ctrl+C)" };
			copyLine.Click += (_, _) => Copy();
			MenuItem copyPath = new() { Header = "Copy full path" };
			copyPath.Click += (_, _) =>
			{
				if (_list.SelectedItem is Item item && item.Row.Paths.Count > 0)
				{
					LogClipboard.SetText(string.Join("\r\n", item.Row.Paths.Select(p => p.Full)));
				}
			};
			menu.Items.Add(copyLine);
			menu.Items.Add(copyPath);
			_list.ContextMenu = menu;

			_grouped = new ItemsControl { Margin = new Thickness(12), FontFamily = MonoFont, FontSize = 12 };
			_timeline = new ItemsControl { Margin = new Thickness(12), FontFamily = MonoFont, FontSize = 12 };
			_tabs = new TabControl { Background = Surface, BorderBrush = CardStroke, Margin = new Thickness(8, 0, 8, 0) };
			_tabs.Items.Add(Tab("Lines", _list));
			_tabs.Items.Add(Tab("Grouped (F5)", new ScrollViewer { Content = _grouped }));
			_tabs.Items.Add(Tab("Load timeline (F7)", new ScrollViewer { Content = _timeline }));
			_tabs.SelectionChanged += (_, e) =>
			{
				if (e.Source == _tabs)
				{
					Refresh();
				}
			};

			_status = new TextBlock { Margin = new Thickness(14, 6, 14, 8), Foreground = TextTertiary, TextWrapping = TextWrapping.Wrap };
			DockPanel root = new() { Background = Surface };
			DockPanel.SetDock(bar, Dock.Top);
			DockPanel.SetDock(_summary, Dock.Top);
			DockPanel.SetDock(_status, Dock.Bottom);
			root.Children.Add(bar);
			root.Children.Add(_summary);
			root.Children.Add(_status);
			root.Children.Add(_tabs);
			Root = root;
			(window as UIElement ?? root).PreviewKeyDown += OnKey;

			if (window != null)
			{
				_timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
				_timer.Tick += (_, _) => Refresh();
				_timer.Start();
			}
			Refresh();
		}

		public void Stop() => _timer?.Stop();

		/// <summary>A flat dark template (the default WPF chrome paints light buttons on the dark surface).</summary>
		private static ControlTemplate Flat(Type type, bool selectable)
		{
			FrameworkElementFactory border = new(typeof(Border));
			border.Name = "chrome";
			border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
			border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
			border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
			border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
			border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
			FrameworkElementFactory content = new(typeof(ContentPresenter));
			content.SetValue(ContentPresenter.ContentSourceProperty, type == typeof(TabItem) ? "Header" : "Content");
			border.AppendChild(content);
			ControlTemplate template = new(type) { VisualTree = border };
			if (selectable)
			{
				Trigger selected = new() { Property = type == typeof(TabItem) ? TabItem.IsSelectedProperty : ToggleButton.IsCheckedProperty, Value = true };
				selected.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "chrome"));
				template.Triggers.Add(selected);
			}
			return template;
		}

		private static TabItem Tab(string header, object content) => new()
		{
			Header = header,
			Content = content,
			Foreground = TextPrimary,
			Background = Card,
			BorderBrush = CardStroke,
			Padding = new Thickness(12, 4, 12, 4),
			Margin = new Thickness(0, 0, 4, 0),
			Template = Flat(typeof(TabItem), selectable: true),
		};

		private static ComboBox Combo(string[] items, string tip)
		{
			ComboBox combo = new() { Margin = new Thickness(8, 0, 0, 0), MinWidth = 110, ToolTip = tip, SelectedIndex = 0 };
			foreach (string item in items)
			{
				combo.Items.Add(item);
			}
			combo.SelectedIndex = 0;
			return combo;
		}

		private static Button ButtonFor(string text, string tip, Action action)
		{
			Button button = new()
			{
				Content = text,
				ToolTip = tip,
				Margin = new Thickness(8, 0, 0, 0),
				Padding = new Thickness(10, 3, 10, 3),
				Background = Card,
				Foreground = TextPrimary,
				BorderBrush = CardStroke,
				Template = Flat(typeof(Button), selectable: false),
			};
			button.Click += (_, _) => action();
			return button;
		}

		private static Style ContainerStyle()
		{
			Style style = new(typeof(ListViewItem));
			style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(2, 1, 2, 1)));
			style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
			style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(nameof(Item.Tip))));
			return style;
		}

		/// <summary>Columns: time, icon, severity, module, code, message (wrapped), xN.</summary>
		private static DataTemplate RowTemplate()
		{
			FrameworkElementFactory grid = new(typeof(Grid));
			double[] widths = [70, 18, 44, 48, 190, -1, 64];
			for (int i = 0; i < widths.Length; i++)
			{
				FrameworkElementFactory column = new(typeof(ColumnDefinition));
				column.SetValue(ColumnDefinition.WidthProperty, widths[i] < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[i]));
				grid.AppendChild(column);
			}
			(string Path, int Column, bool Colour, bool Wrap, Brush Fixed)[] cells =
			[
				(nameof(Item.Time), 0, false, false, TextTertiary),
				(nameof(Item.Icon), 1, true, false, TextPrimary),
				(nameof(Item.Severity), 2, true, false, TextPrimary),
				(nameof(Item.Module), 3, false, false, TextSecondary),
				(nameof(Item.Code), 4, false, false, Accent),
				(nameof(Item.Message), 5, true, true, TextPrimary),
				(nameof(Item.Repeat), 6, false, false, Accent),
			];
			foreach (var cell in cells)
			{
				FrameworkElementFactory text = new(typeof(TextBlock));
				text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(cell.Path));
				text.SetValue(Grid.ColumnProperty, cell.Column);
				text.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 8, 0));
				text.SetValue(TextBlock.TextWrappingProperty, cell.Wrap ? TextWrapping.Wrap : TextWrapping.NoWrap);
				text.SetValue(TextBlock.TextTrimmingProperty, cell.Wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis);
				if (cell.Colour)
				{
					text.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Item.Colour)));
				}
				else
				{
					text.SetValue(TextBlock.ForegroundProperty, cell.Fixed);
				}
				grid.AppendChild(text);
			}
			return new DataTemplate { VisualTree = grid };
		}

		private void OnKey(object sender, KeyEventArgs e)
		{
			bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
			bool typing = e.OriginalSource is TextBox;
			switch (e.Key)
			{
				case Key.F when ctrl:
					_search.Focus();
					_search.SelectAll();
					break;
				case Key.Escape when typing:
					_search.Text = "";
					_list.Focus();
					break;
				case Key.C when ctrl && !typing:
					Copy();
					break;
				case Key.End when !typing:
					JumpToLatest();
					break;
				case Key.F2:
					_filter.Severities = (_filter.Severities & ~LogSeverityMask.Failures) == 0 ? LogSeverityMask.All : LogSeverityMask.Failures;
					Changed();
					break;
				case Key.F5:
					_tabs.SelectedIndex = _tabs.SelectedIndex == 1 ? 0 : 1;
					break;
				case Key.F7:
					_tabs.SelectedIndex = _tabs.SelectedIndex == 2 ? 0 : 2;
					break;
				case Key.F6:
					_code.SelectedIndex = (_code.SelectedIndex + 1) % Math.Min(4, _code.Items.Count);
					break;
				case Key.O when !typing:
					_status.Text = Dx12Viewer.OpenRunFolder();
					break;
				case >= Key.D1 and <= Key.D6 when !typing:
					_filter.Toggle((LogSeverity)(e.Key - Key.D1));
					Changed();
					break;
				default:
					return;
			}
			e.Handled = true;
		}

		private void Changed()
		{
			_filter.Search = _search.Text;
			_filter.Code = _code.SelectedIndex <= 0 ? "" : (string)_code.SelectedItem;
			_filter.Module = _module.SelectedIndex <= 0 ? null : Enum.GetValues<LogModule>()[_module.SelectedIndex - 1];
			_follow = true;
			_version = -1;
			Refresh();
		}

		private void OnScroll(object sender, ScrollChangedEventArgs e)
		{
			if (e.ExtentHeightChange != 0)
			{
				return;
			}
			// Scrolling up stops following; scrolling back to the bottom resumes it.
			_follow = e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 0.5;
			_jump.Visibility = _follow ? Visibility.Collapsed : Visibility.Visible;
		}

		private void JumpToLatest()
		{
			_follow = true;
			_jump.Visibility = Visibility.Collapsed;
			if (_items.Count > 0)
			{
				_list.ScrollIntoView(_items[^1]);
			}
		}

		private void Copy()
		{
			List<LogViewRow> rows = _list.SelectedItems.Cast<Item>().Select(i => i.Row).OrderBy(r => _items.IndexOf(_items.First(i => i.Row == r))).ToList();
			if (rows.Count == 0)
			{
				rows = _items.Select(i => i.Row).ToList();
			}
			_status.Text = LogClipboard.SetText(LogView.CopyText(rows)) ? $"copied {rows.Count} row(s)" : "the clipboard is in use by another program";
		}

		public void Refresh()
		{
			IReadOnlyList<LogEntry> entries = DebugLog.Snapshot();
			string key = $"{_filter.Severities}|{_filter.Search}|{_filter.Code}|{_filter.Module}|{_filter.Collapse}";
			if (DebugLog.Version == _version && key == _filterKey && _tabs.SelectedIndex == 0)
			{
				return;
			}
			_version = DebugLog.Version;
			_filterKey = key;

			LogCounts counts = LogView.Count(entries);
			foreach ((LogSeverity s, ToggleButton toggle) in _toggles)
			{
				bool on = _filter.Shows(s);
				toggle.IsChecked = on;
				toggle.Content = $"{LogView.Icon(s)} {LogView.Name(s)} {counts[s]:N0}";
				toggle.Opacity = on ? 1.0 : 0.45;
			}
			foreach (string code in entries.Select(LogView.CodeOf).Where(c => c.Length > 0).Distinct().Order())
			{
				if (!_code.Items.Contains(code))
				{
					_code.Items.Add(code);
				}
			}
			IReadOnlyList<LogSubsystemCount> subsystems = Log.SubsystemCounts();
			_summary.Text = LogView.SummaryLine(subsystems);
			_summary.Foreground = subsystems.Any(s => s.Attention > 0) ? B(LogView.Rgb(LogSeverity.Error)) : TextSecondary;

			List<LogViewRow> rows = LogView.Build(entries, _filter);
			Sync(rows);
			if (_follow && _items.Count > 0 && _tabs.SelectedIndex == 0)
			{
				_list.ScrollIntoView(_items[^1]);
			}

			if (_tabs.SelectedIndex == 1)
			{
				_grouped.Items.Clear();
				foreach ((string text, bool attention) in Log.GroupedRows())
				{
					_grouped.Items.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = B(attention ? LogView.Rgb(LogSeverity.Error) : LogView.Rgb(LogSeverity.Omission)), Margin = new Thickness(0, 1, 0, 1) });
				}
			}
			else if (_tabs.SelectedIndex == 2)
			{
				_timeline.Items.Clear();
				foreach (LogTimelineRow t in LogView.Timeline())
				{
					Grid row = new() { Margin = new Thickness(0, 2, 0, 2) };
					row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
					row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
					row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
					row.Children.Add(new TextBlock { Text = t.Stage, Foreground = TextSecondary });
					TextBlock ms = new() { Text = $"{t.Milliseconds:N0} ms", Foreground = TextPrimary, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 10, 0) };
					Grid.SetColumn(ms, 1);
					row.Children.Add(ms);
					Border bar = new() { Background = Tint(LogView.Accent, 0.7), Height = 12, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2) };
					Grid track = new();
					track.Children.Add(bar);
					track.SizeChanged += (_, e) => bar.Width = Math.Max(2, e.NewSize.Width * t.Share);
					Grid.SetColumn(track, 2);
					row.Children.Add(track);
					_timeline.Items.Add(row);
				}
				if (_timeline.Items.Count == 0)
				{
					_timeline.Items.Add(new TextBlock { Text = "no stages recorded yet", Foreground = TextTertiary });
				}
			}

			int lines = rows.Sum(r => r.Count);
			_status.Text = $"{rows.Count:N0} row(s) shown, {lines:N0} line(s){(lines > rows.Count ? " (repeats collapsed as xN)" : "")}   " +
				$"{(Log.RunDirectory is { } run ? "run folder " + run : "no run folder")}   " +
				"Ctrl+F search  1-6 severities  F2 failures/all  F6 code  F5 grouped  F7 timeline  End latest  Ctrl+C copy  O run folder";
		}

		/// <summary>Updates the list in place so selection and scroll position survive new lines.</summary>
		private void Sync(List<LogViewRow> rows)
		{
			int common = 0;
			while (common < rows.Count && common < _items.Count && ReferenceEquals(rows[common].Entry, _items[common].Row.Entry))
			{
				common++;
			}
			while (_items.Count > common)
			{
				_items.RemoveAt(_items.Count - 1);
			}
			for (int i = 0; i < common; i++)
			{
				if (rows[i].Count != _items[i].Row.Count || rows[i].Message != _items[i].Row.Message)
				{
					_items[i] = new Item(rows[i]);
				}
			}
			for (int i = common; i < rows.Count; i++)
			{
				_items.Add(new Item(rows[i]));
			}
		}
	}
}
