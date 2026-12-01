using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace IslandEditor.Viewer;

/// <summary>
/// The Object Info window, built on WPF with the Windows 11 visual language instead of a Win32 text box.
///
/// <para>
/// Layout follows the Fluent reference for a dark desktop app: a #202020 app surface, cards tinted a few
/// percent white with a 1px stroke, 4px corners on chips and 8px on cards, an 8px layout grid. Every value
/// shown here comes unchanged from <see cref="ObjectInspector"/>; this class only decides the geometry.
/// </para>
///
/// <para>
/// Presentation rules (viewer UI rules, not game data):
/// <list type="bullet">
/// <item>One font rule: Segoe UI for labels and prose, a mono face for paths, numbers and ids.</item>
/// <item>Sections are cards. When the window is wide enough the cards flow into two columns, with
/// DELIVERY spanning both; otherwise one column.</item>
/// <item>A path shows its file name in primary text and its folder dimmed, with a copy control and the full
/// path as tooltip. A list value shows a count and one item per line, folded when it is long.</item>
/// <item>The DOCUMENT fields that PLACEMENT already shows (position, rotation, scale, colour and the raw
/// source strings) sit behind a "raw document fields" fold, so nothing is hidden, only shown once.</item>
/// <item>Warning/error state is carried by a glyph, a word and a tint, never by colour alone; "not
/// applicable" is its own neutral state.</item>
/// </list>
/// </para>
///
/// <para>
/// The viewer's own loop is Win32, so the window lives on a dedicated STA thread with its own dispatcher; if
/// the process already has a WPF <see cref="Application"/> (the --wpf host), its dispatcher is reused
/// instead of starting a second one.
/// </para>
/// </summary>
public static class ObjectInfoWindow
{
	// Fluent dark anchors (viewer UI rules; see ViewerTheme for the Win32 palette).
	private static readonly Brush Surface = Frozen(0x202020);
	private static readonly Brush Card = Frozen(0x2B2B2B);
	private static readonly Brush CardStroke = Frozen(0x3A3A3A);
	private static readonly Brush Input = Frozen(0x1C1C1C);
	private static readonly Brush TextPrimary = Frozen(0xFFFFFF);
	private static readonly Brush TextSecondary = Frozen(0xA8A8A8);
	private static readonly Brush TextTertiary = Frozen(0x7A7A7A);
	private static readonly Brush Accent = Frozen(0x60CDFF);
	private static readonly Brush Ok = Frozen(0x6CCB80);
	private static readonly Brush Warn = Frozen(0xFFB900);
	private static readonly Brush Error = Frozen(0xFF99A4);

	private static readonly FontFamily UiFont = new("Segoe UI Variable Text, Segoe UI, sans-serif");
	private static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, monospace");

	// Type scale and grid (viewer UI rules).
	private const double UiSize = 12.5;
	private const double MonoSize = 12;
	private const double LabelColumn = 150;
	private const double ResourceColumn = 110;
	private const double BadgeWidth = 72;
	private const double TwoColumnWidth = 980;
	private const int FoldAfter = 3;

	/// <summary>
	/// DOCUMENT fields that repeat what PLACEMENT already shows in formatted form (or the raw strings they
	/// were parsed from). They stay available behind the "raw document fields" fold.
	/// </summary>
	private static readonly HashSet<string> RawDocumentFields = new(StringComparer.Ordinal)
	{
		"Position", "Rotation", "Scale", "Color", "YawRadians",
		"SourcePosition", "SourceDirection", "SourceScale", "SourceOrientation", "ScaleOrigin",
	};

	/// <summary>What the window asks the viewer to do; run on the frame thread (Dx12Viewer.DrainInspectorRequests).</summary>
	public enum RequestAction { Select, Focus, Isolate, Extract }

	/// <summary>One queued request: an instance index and, for Extract, the archive path and its status sink.</summary>
	public readonly record struct Request(RequestAction Action, int Instance, string? Path = null, Action<string>? Report = null);

	/// <summary>Thread-safe hand-off from the window's STA thread to the viewer's frame loop.</summary>
	public static System.Collections.Concurrent.ConcurrentQueue<Request> Requests { get; } = new();

	/// <summary>"instance N" in a row value: the prop instance the row names (PARTS / NEARBY rows).</summary>
	internal static int? InstanceIn(string value)
	{
		System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(value, @"\binstance (\d+)\b");
		return match.Success && int.TryParse(match.Groups[1].Value, out int index) ? index : null;
	}

	/// <summary>The picked instance: the PARTS row marked "(picked)".</summary>
	internal static int? PickedInstance(IReadOnlyList<InfoEntry> entries) =>
		entries.Where(entry => entry.Term.EndsWith("(picked)", StringComparison.Ordinal)).Select(entry => InstanceIn(entry.Value)).FirstOrDefault(index => index != null);

	private static Thread? _thread;
	private static Dispatcher? _dispatcher;
	private static Window? _window;

	/// <summary>Shows <paramref name="entries"/>, creating the window (and its thread) on first use.</summary>
	public static void Show(IReadOnlyList<InfoEntry> entries)
	{
		if (Application.Current is { } existing)
		{
			existing.Dispatcher.BeginInvoke(() => Present(entries));
			return;
		}
		if (_dispatcher is { } dispatcher)
		{
			dispatcher.BeginInvoke(() => Present(entries));
			return;
		}
		_thread = new Thread(() =>
		{
			Application application = new() { ShutdownMode = ShutdownMode.OnExplicitShutdown };
			_dispatcher = Dispatcher.CurrentDispatcher;
			Present(entries);
			Dispatcher.Run();
			_ = application;
		})
		{ IsBackground = true, Name = "Object Info (WPF)" };
		_thread.SetApartmentState(ApartmentState.STA);
		_thread.Start();
	}

	private static void Present(IReadOnlyList<InfoEntry> entries)
	{
		_dispatcher ??= Dispatcher.CurrentDispatcher;
		if (_window == null)
		{
			_window = new Window
			{
				Title = "Object Info",
				Width = 1180,
				Height = 860,
				MinWidth = 540,
				MinHeight = 420,
				Background = Surface,
				ResizeMode = ResizeMode.CanResize,
				Content = BuildBody(entries),
				WindowStartupLocation = WindowStartupLocation.CenterScreen,
			};
			ViewerTheme.ApplyWpf(_window);
			_window.Closed += (_, _) => _window = null;
		}
		else
		{
			_window.Content = BuildBody(entries);
		}
		// Height follows the content up to the work area (viewer UI rule): a short object leaves no empty
		// surface below its last card; a long one still scrolls.
		_window.MaxHeight = SystemParameters.WorkArea.Height;
		_window.SizeToContent = SizeToContent.Height;
		_window.Show();
		_window.Activate();
	}

	/// <summary>One row the filter box can hide: its text, the card it lives in, and the fold to open on a match.</summary>
	private sealed record Filterable(FrameworkElement Row, string Text, FrameworkElement Card, Action? Reveal);

	/// <summary>
	/// The whole body as one visual: header, status card, filter box, then the section cards. Public so an
	/// offscreen render can verify the look without a live click (a RenderTargetBitmap of this element).
	/// </summary>
	public static FrameworkElement BuildBody(IReadOnlyList<InfoEntry> entries)
	{
		InfoEntry? title = entries.FirstOrDefault(entry => entry.Kind == InfoLineKind.Title);
		string name = title?.Term ?? "Object";
		string identity = title?.Value ?? string.Empty;
		List<Filterable> filterables = new();
		Dictionary<string, FrameworkElement> checkRows = new(StringComparer.Ordinal);
		Dictionary<string, FrameworkElement> cards = new(StringComparer.Ordinal);

		Grid root = new() { Background = Surface, Margin = new Thickness(0) };
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Header: name left, model/instance counters right.
		DockPanel header = new() { LastChildFill = true, Margin = new Thickness(20, 16, 20, 12) };
		TextBlock meta = new()
		{
			Text = identity,
			FontFamily = MonoFont,
			FontSize = MonoSize,
			Foreground = TextSecondary,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(16, 0, 0, 0),
		};
		DockPanel.SetDock(meta, Dock.Right);
		header.Children.Add(meta);
		// Copies every entry as plain text (sections, term, stage, value; tree rows indented), for a bug report.
		TextBlock copyAll = new()
		{
			Text = "⧉ copy report",
			FontFamily = UiFont,
			FontSize = UiSize,
			Foreground = Accent,
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(16, 0, 0, 0),
			ToolTip = "Copy the whole inspector as a text report",
		};
		copyAll.MouseLeftButtonUp += (_, _) =>
		{
			try
			{
				Clipboard.SetText(ReportText(entries));
				copyAll.Text = "✔ copied";
			}
			catch (System.Runtime.InteropServices.COMException)
			{
				copyAll.Text = "! clipboard busy";
			}
		};
		DockPanel.SetDock(copyAll, Dock.Right);
		header.Children.Add(copyAll);
		if (PickedInstance(entries) is int picked)
		{
			string? config = entries.Where(entry => entry.Term == "config" && entry.Kind == InfoLineKind.Field).Select(entry => entry.Value).FirstOrDefault();
			(string Text, Request Request, string Tip)[] actions =
			[
				("focus", new Request(RequestAction.Focus, picked), "Move the camera target to this object"),
				("isolate (debug view)", new Request(RequestAction.Isolate, picked), "Viewer debug view, off by default: draw only this prop instance in the prop pass (click again to show all)"),
			];
			if (config is { Length: > 0 } && config != "(none)")
			{
				actions = [.. actions, ("open .cfg", new Request(RequestAction.Extract, picked, config), $"Extract {config} to %TEMP%\\IslandEditor\\inspect and open it")];
			}
			foreach ((string text, Request request, string tip) in actions.Reverse())
			{
				TextBlock link = ActionLink(text, tip);
				link.MouseLeftButtonUp += (_, _) =>
				{
					if (request.Action != RequestAction.Extract)
					{
						Requests.Enqueue(request);
						return;
					}
					link.Text = "opening…";
					Requests.Enqueue(request with
					{
						Report = status => link.Dispatcher.BeginInvoke(new Action(() =>
							link.Text = status == "opened" ? "open .cfg ✓" : $"open .cfg — {status}")),
					});
				};
				DockPanel.SetDock(link, Dock.Right);
				header.Children.Add(link);
			}
		}
		header.Children.Add(new TextBlock
		{
			Text = name,
			FontFamily = UiFont,
			FontSize = 22,
			FontWeight = FontWeights.SemiBold,
			Foreground = TextPrimary,
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			ToolTip = name,
		});
		Grid.SetRow(header, 0);
		root.Children.Add(header);

		ScrollViewer scroll = new()
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Padding = new Thickness(20, 0, 20, 20),
		};
		scroll.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), DarkScrollBar.Value);

		// Sections become cards.
		SectionFlowPanel flow = new();
		string? section = null;
		List<InfoEntry> rows = new();
		void Flush()
		{
			if (section != null)
			{
				FrameworkElement built = BuildCard(section, rows, filterables, checkRows, cards);
				cards[section] = built;
				flow.Children.Add(built);
			}
			rows = new List<InfoEntry>();
		}
		foreach (InfoEntry entry in entries)
		{
			if (entry.Kind == InfoLineKind.Title)
			{
				continue;
			}
			if (entry.Kind == InfoLineKind.Section)
			{
				Flush();
				section = entry.Term;
				continue;
			}
			section ??= "DETAILS";
			rows.Add(entry);
		}
		Flush();
		// The status card can be as long as the object's warning list (the LOG section can add one row
		// per shipped .cfg element). It belongs inside the scroll: outside it, a long list made the
		// status row consume the whole window and left the section ScrollViewer at zero height.
		StackPanel body = new();
		body.Children.Add(BuildStatusCard(entries, checkRows));
		body.Children.Add(flow);
		scroll.Content = body;

		FrameworkElement filter = BuildFilterBox(filterables, flow);
		Grid.SetRow(filter, 1);
		root.Children.Add(filter);

		Grid.SetRow(scroll, 2);
		root.Children.Add(scroll);
		return root;
	}

	/// <summary>
	/// The one status the window leads with: worst state wins, it carries a glyph, a word and a tint, and it
	/// names each degraded resource with its stage. A name is clickable and scrolls to that delivery row.
	/// </summary>
	private static FrameworkElement BuildStatusCard(IReadOnlyList<InfoEntry> entries, Dictionary<string, FrameworkElement> checkRows)
	{
		List<InfoEntry> errors = entries.Where(entry => entry.Kind == InfoLineKind.Error).ToList();
		List<InfoEntry> warnings = entries.Where(entry => entry.Kind == InfoLineKind.Warn).ToList();
		List<InfoEntry> known = entries.Where(entry => entry.Kind == InfoLineKind.Note && entry.Stage == "known").ToList();
		(Brush brush, string glyph, string title, string reason) = errors.Count > 0
			? (Error, "✖", Plural(errors.Count, "error") + (warnings.Count > 0 ? ", " + Plural(warnings.Count, "warning") : string.Empty),
				"the object is not fully readable or drawable")
			: warnings.Count > 0
				? (Warn, "⚠", Plural(warnings.Count, "warning"), "the object is drawn, but at least one resource is degraded or unused")
				: checkRows.Count == 0
					// Nothing was checked for this pick: never report success from an empty list.
					? (Warn, "?", "no resource is checked for this object",
						"this panel lists no reader, decoder or resolver for it, so nothing here is verified - its open items are in the engine log (F1) under its group")
				: known.Count > 0
					? (Ok, "✔", "no delivery failure", $"{Plural(checkRows.Count, "resource")} checked; {Plural(known.Count, "known limitation")} listed below (data-gated at this object state or not implemented)")
					: (Ok, "✔", $"all {Plural(checkRows.Count, "checked resource")} reached", "every reader, decoder and resolver in the list delivered");

		Border card = new()
		{
			Background = Tint(brush, 0.12),
			BorderBrush = Tint(brush, 0.55),
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(8),
			Padding = new Thickness(14, 10, 14, 10),
			Margin = new Thickness(0, 0, 0, 12),
		};
		DockPanel row = new() { LastChildFill = true };
		TextBlock mark = new()
		{
			Text = glyph,
			FontFamily = UiFont,
			FontSize = 16,
			Foreground = brush,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 0, 12, 0),
		};
		DockPanel.SetDock(mark, Dock.Left);
		row.Children.Add(mark);
		StackPanel text = new();
		TextBlock heading = new() { FontFamily = UiFont, FontSize = 13, TextWrapping = TextWrapping.Wrap };
		heading.Inlines.Add(new Run(title) { FontWeight = FontWeights.SemiBold, Foreground = brush });
		heading.Inlines.Add(new Run("   " + reason) { Foreground = TextSecondary, FontSize = UiSize });
		text.Children.Add(heading);
		if (known.Count > 0)
		{
			// A data-gated or unimplemented feature is not a delivery failure; keep it visible here so the
			// neutral status never hides it, without counting it as a warning the object cannot clear.
			string summary = string.Join(", ", known
				.GroupBy(entry => entry.Term, StringComparer.Ordinal)
				.OrderBy(group => group.Key, StringComparer.Ordinal)
				.Select(group => $"{group.Key} \u00d7{group.Count()}"));
			text.Children.Add(new TextBlock
			{
				Text = $"known limitations: {summary} — see ATTACHMENTS",
				FontFamily = UiFont,
				FontSize = UiSize,
				Foreground = TextTertiary,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0, 4, 0, 0),
			});
		}
		// Identical problems (same resource, stage and text) are one line with a count. The list can be
		// long (one LOG line per shipped .cfg element), so the first few stay visible and the rest fold.
		List<IGrouping<(InfoLineKind, string, string, string), InfoEntry>> problems =
			errors.Concat(warnings).GroupBy(entry => (entry.Kind, entry.Term, entry.Stage, entry.Value)).ToList();
		void AddProblem(StackPanel host, IGrouping<(InfoLineKind, string, string, string), InfoEntry> group)
		{
			InfoEntry problem = group.First();
			int repeats = group.Count();
			Brush tone = problem.Kind == InfoLineKind.Error ? Error : Warn;
			TextBlock line = new()
			{
				FontFamily = UiFont,
				FontSize = UiSize,
				Foreground = TextSecondary,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0, 4, 0, 0),
				Cursor = Cursors.Hand,
				ToolTip = $"Show the {problem.Term} row",
			};
			line.Inlines.Add(new Run(problem.Term) { Foreground = tone, FontWeight = FontWeights.SemiBold, TextDecorations = TextDecorations.Underline });
			line.Inlines.Add(new Run("  at " + problem.Stage + ":  ") { Foreground = TextTertiary });
			line.Inlines.Add(new Run(problem.Value));
			if (repeats > 1)
			{
				line.Inlines.Add(new Run($"   \u00d7{repeats}") { Foreground = tone, FontWeight = FontWeights.SemiBold });
			}
			string key = problem.Term;
			line.MouseLeftButtonUp += (_, _) =>
			{
				if (checkRows.TryGetValue(key, out FrameworkElement? target))
				{
					target.BringIntoView();
				}
			};
			host.Children.Add(line);
		}
		const int VisibleProblems = 6;
		foreach (IGrouping<(InfoLineKind, string, string, string), InfoEntry> group in problems.Take(VisibleProblems))
		{
			AddProblem(text, group);
		}
		if (problems.Count > VisibleProblems)
		{
			StackPanel rest = new();
			foreach (IGrouping<(InfoLineKind, string, string, string), InfoEntry> group in problems.Skip(VisibleProblems))
			{
				AddProblem(rest, group);
			}
			text.Children.Add(Fold($"show {problems.Count - VisibleProblems} more problem(s)", rest, false, out _, "Expand the rest of the status list"));
		}
		row.Children.Add(text);
		card.Child = row;
		return card;
	}

	private static TextBlock ActionLink(string text, string tip) => new()
	{
		Text = text,
		FontFamily = UiFont,
		FontSize = UiSize,
		Foreground = Accent,
		Cursor = Cursors.Hand,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(14, 0, 0, 0),
		ToolTip = tip,
	};

	/// <summary>The entries as a plain-text report, in the window's order.</summary>
	internal static string ReportText(IReadOnlyList<InfoEntry> entries)
	{
		System.Text.StringBuilder text = new();
		foreach (InfoEntry entry in entries)
		{
			switch (entry.Kind)
			{
				case InfoLineKind.Title:
					text.AppendLine($"{entry.Term}   {entry.Value}");
					break;
				case InfoLineKind.Section:
					text.AppendLine().AppendLine($"== {entry.Term}");
					break;
				case InfoLineKind.Tree:
					text.AppendLine(ObjectConfigInspector.TreeLine(entry));
					break;
				default:
					string stage = entry.Stage.Length > 0 ? $" [{entry.Kind} @ {entry.Stage}]" : string.Empty;
					text.AppendLine($"  {entry.Term}{stage}: {entry.Value}");
					break;
			}
		}
		return text.ToString();
	}

	private static string Plural(int count, string word) => $"{count} {word}{(count == 1 ? string.Empty : "s")}";

	/// <summary>A filter over term and value; hides rows and whole cards that do not match, opens folds that do.</summary>
	private static FrameworkElement BuildFilterBox(List<Filterable> filterables, SectionFlowPanel flow)
	{
		Grid host = new() { Margin = new Thickness(20, 0, 20, 12), Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
		TextBox box = new()
		{
			FontFamily = UiFont,
			FontSize = UiSize,
			Foreground = TextPrimary,
			Background = Input,
			BorderBrush = CardStroke,
			CaretBrush = TextPrimary,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(8, 5, 8, 5),
			ToolTip = "Show only fields whose name or value contains this text",
		};
		TextBlock placeholder = new()
		{
			Text = "Filter fields…",
			FontFamily = UiFont,
			FontSize = UiSize,
			Foreground = TextTertiary,
			Margin = new Thickness(11, 6, 0, 0),
			IsHitTestVisible = false,
		};
		box.TextChanged += (_, _) =>
		{
			string query = box.Text.Trim();
			placeholder.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			HashSet<FrameworkElement> liveCards = new();
			foreach (Filterable item in filterables)
			{
				bool match = query.Length == 0 || item.Text.Contains(query, StringComparison.OrdinalIgnoreCase);
				item.Row.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
				if (match)
				{
					liveCards.Add(item.Card);
					if (query.Length > 0)
					{
						item.Reveal?.Invoke();
					}
				}
			}
			foreach (UIElement child in flow.Children)
			{
				child.Visibility = query.Length == 0 || (child is FrameworkElement card && liveCards.Contains(card)) ? Visibility.Visible : Visibility.Collapsed;
			}
		};
		host.Children.Add(box);
		host.Children.Add(placeholder);
		return host;
	}

	/// <summary>One section as a card: heading, then its rows (delivery checks or term/value fields).</summary>
	private static FrameworkElement BuildCard(string section, List<InfoEntry> rows, List<Filterable> filterables, Dictionary<string, FrameworkElement> checkRows, Dictionary<string, FrameworkElement> cards)
	{
		Border card = new()
		{
			Background = Card,
			BorderBrush = CardStroke,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(8),
			Padding = new Thickness(14, 10, 14, 12),
		};
		StackPanel body = new();
		Grid.SetIsSharedSizeScope(body, true);
		body.Children.Add(new TextBlock
		{
			Text = section,
			FontFamily = UiFont,
			FontSize = 11.5,
			FontWeight = FontWeights.SemiBold,
			Foreground = Accent,
			Margin = new Thickness(0, 0, 0, 8),
		});

		if (rows.Count > 0 && rows.All(row => row.Kind == InfoLineKind.Tree))
		{
			StackPanel tree = new();
			int cursor = 0;
			BuildTree(rows, ref cursor, 0, tree);
			body.Children.Add(Fold($"document tree ({rows.Count} nodes)", tree, false, out Action openTree, "Every node of the .cfg as read"));
			filterables.Add(new Filterable(body, string.Join(" ", rows.Select(row => $"{row.Term} {row.Value}")), card, openTree));
			card.Child = body;
			return card;
		}
		bool delivery = rows.Count > 0 && rows.All(row => row.Kind is InfoLineKind.Ok or InfoLineKind.Warn or InfoLineKind.Error or InfoLineKind.Note);
		if (delivery)
		{
			foreach (InfoEntry row in rows)
			{
				FrameworkElement element = CheckRow(row);
				if (SectionOf(row.Term) is { } target)
				{
					element.Cursor = Cursors.Hand;
					element.MouseLeftButtonUp += (_, _) =>
					{
						if (cards.TryGetValue(target, out FrameworkElement? detailCard))
						{
							detailCard.BringIntoView();
						}
					};
				}
				checkRows.TryAdd(row.Term, element);
				filterables.Add(new Filterable(element, $"{row.Term} {row.Stage} {row.Value}", card, null));
				body.Children.Add(element);
			}
		}
		else
		{
			bool document = section == "DOCUMENT";
			bool record = section is "DOCUMENT" or "MATERIAL RECORD" or "MODEL_WATER MATERIAL";
			List<InfoEntry> shown = document ? rows.Where(row => !RawDocumentFields.Contains(row.Term)).ToList() : rows;
			List<InfoEntry> raw = document ? rows.Where(row => RawDocumentFields.Contains(row.Term)).ToList() : new List<InfoEntry>();
			StackPanel target = body;
			Action? openSection = null;
			if (section == "MATERIAL RECORD")
			{
				target = new StackPanel();
				FrameworkElement sectionFold = Fold($"every field of the material record ({shown.Count})", target, false, out Action open,
					"The PropMaterial record as read, field by field");
				openSection = open;
				body.Children.Add(sectionFold);
			}
			foreach (InfoEntry row in shown)
			{
				if (row.Kind is InfoLineKind.Ok or InfoLineKind.Warn or InfoLineKind.Error or InfoLineKind.Note)
				{
					FrameworkElement check = CheckRow(row);
					JumpOnClick(check, section, row.Value);
					filterables.Add(new Filterable(check, $"{row.Term} {row.Stage} {row.Value}", card, openSection));
					target.Children.Add(check);
					continue;
				}
				FrameworkElement element = FieldRow(row, out Action? reveal, record);
				JumpOnClick(element, section, row.Value);
				Action? both = openSection == null ? reveal : reveal == null ? openSection : () => { openSection(); reveal(); };
				filterables.Add(new Filterable(element, $"{row.Term} {Humanize(row.Term)} {row.Value}", card, both));
				target.Children.Add(element);
			}
			if (raw.Count > 0)
			{
				StackPanel rawPanel = new() { Margin = new Thickness(0, 2, 0, 0) };
				FrameworkElement fold = Fold($"raw document fields ({raw.Count})", rawPanel, false, out Action open,
					"The document's own values, before PLACEMENT formats them; position, rotation and scale are shown once above");
				fold.Margin = new Thickness(0, 6, 0, 0);
				foreach (InfoEntry row in raw)
				{
					FrameworkElement element = FieldRow(row, out Action? reveal, record);
					Action both = reveal == null ? open : () => { open(); reveal(); };
					filterables.Add(new Filterable(element, $"{row.Term} {Humanize(row.Term)} {row.Value}", card, both));
					rawPanel.Children.Add(element);
				}
				body.Children.Add(fold);
			}
		}
		card.Child = body;
		return card;
	}

	/// <summary>
	/// A delivery row on a fixed grid: state glyph, resource, a fixed-width stage badge, then the reason.
	/// Every row uses the same column widths, so glyphs, badges and text line up down the card.
	/// </summary>
	private static FrameworkElement CheckRow(InfoEntry entry)
	{
		(Brush brush, string glyph, string state) = entry.Kind switch
		{
			InfoLineKind.Ok => (Ok, "✔", "reached"),
			InfoLineKind.Warn => (Warn, "⚠", "warning: degraded or unused"),
			InfoLineKind.Error => (Error, "✖", "error: not reached"),
			_ => (TextTertiary, "–", "not applicable"),
		};
		Grid row = new() { Margin = new Thickness(0, 2, 0, 2), Background = Brushes.Transparent };
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ResourceColumn) });
		// Auto + a shared size group: the badge column takes the widest stage of the card, so a long code is shown
		// whole and the badges still line up down the card (the card body sets IsSharedSizeScope).
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "badge" });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		TextBlock mark = new()
		{
			Text = glyph,
			FontFamily = UiFont,
			FontSize = 12,
			FontWeight = FontWeights.Bold,
			Foreground = brush,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 1, 6, 0),
			ToolTip = state,
		};
		Grid.SetColumn(mark, 0);
		row.Children.Add(mark);

		bool neutral = entry.Kind == InfoLineKind.Note;
		TextBlock resource = new()
		{
			Text = entry.Term,
			FontFamily = UiFont,
			FontSize = UiSize,
			FontWeight = neutral ? FontWeights.Normal : FontWeights.SemiBold,
			Foreground = neutral ? TextSecondary : TextPrimary,
			// Wrapped, never trimmed: SRV slot names such as "ps t0 space0 ..." must read in full.
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 0, 8, 0),
			ToolTip = $"{entry.Term}: {state}",
		};
		Grid.SetColumn(resource, 1);
		row.Children.Add(resource);

		if (entry.Stage.Length > 0)
		{
			Border chip = new()
			{
				MinWidth = BadgeWidth,
				Margin = new Thickness(0, 0, 10, 0),
				Background = neutral ? Brushes.Transparent : Tint(brush, 0.12),
				BorderBrush = neutral ? CardStroke : Tint(brush, 0.45),
				BorderThickness = new Thickness(1),
				CornerRadius = new CornerRadius(4),
				Padding = new Thickness(0, 1, 0, 1),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				ToolTip = $"last pipeline stage proven for {entry.Term}: {entry.Stage}",
				Child = new TextBlock
				{
					Text = entry.Stage,
					FontFamily = MonoFont,
					FontSize = 11,
					Foreground = neutral ? TextTertiary : TextSecondary,
					HorizontalAlignment = HorizontalAlignment.Center,
					Margin = new Thickness(5, 0, 5, 0),
				},
			};
			Grid.SetColumn(chip, 2);
			row.Children.Add(chip);
		}

		FrameworkElement detail = IsPath(entry.Value, out _)
			? PathView(entry.Value, neutral ? TextTertiary : TextSecondary)
			: new TextBlock
			{
				Text = entry.Value,
				FontFamily = UiFont,
				FontSize = UiSize,
				Foreground = neutral ? TextTertiary : TextSecondary,
				TextWrapping = TextWrapping.Wrap,
			};
		Grid.SetColumn(detail, 3);
		row.Children.Add(detail);
		return row;
	}

	/// <summary>A term/value row on the fixed label column. <paramref name="reveal"/> opens the value's fold, if any.</summary>
	private static FrameworkElement FieldRow(InfoEntry entry, out Action? reveal, bool recordName = false)
	{
		reveal = null;
		Grid row = new() { Margin = new Thickness(0, 2, 0, 2) };
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelColumn) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		TextBlock term = new()
		{
			Text = recordName ? Humanize(entry.Term) : entry.Term,
			FontFamily = UiFont,
			FontSize = UiSize,
			Foreground = TextSecondary,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0, 0, 10, 0),
			ToolTip = recordName ? $"field {entry.Term}" : entry.Term,
		};
		Grid.SetColumn(term, 0);
		row.Children.Add(term);
		FrameworkElement value = ValueView(entry.Value, out reveal);
		Grid.SetColumn(value, 1);
		row.Children.Add(value);
		return row;
	}

	/// <summary>
	/// The value column. A multi-line value is a list (count + one item per line, folded past
	/// <see cref="FoldAfter"/>); a path gets the path view; the missing marker is dimmed; prose is proportional;
	/// everything else (numbers, ids, flag strings) is mono.
	/// </summary>
	private static FrameworkElement ValueView(string value, out Action? reveal)
	{
		reveal = null;
		if (value.Contains('\n'))
		{
			string[] items = value.Split('\n');
			StackPanel list = new();
			foreach (string item in items)
			{
				list.Children.Add(IsPath(item, out _) ? PathView(item, TextPrimary) : Mono(item, TextPrimary));
			}
			if (items.Length <= FoldAfter)
			{
				return list;
			}
			FrameworkElement fold = Fold($"{items.Length} items", list, false, out Action open, "Show or hide the list");
			reveal = open;
			return fold;
		}
		if (value == ObjectInspector.Missing)
		{
			return Mono(value, TextTertiary, "not set");
		}
		if (IsPath(value, out _))
		{
			return PathView(value, TextPrimary);
		}
		if (value.Contains("   ", StringComparison.Ordinal))
		{
			return Chips(value);
		}
		if (IsProse(value))
		{
			return new TextBlock { Text = value, FontFamily = UiFont, FontSize = UiSize, Foreground = TextPrimary, TextWrapping = TextWrapping.Wrap };
		}
		return Mono(value, TextPrimary);
	}

	private static TextBlock Mono(string text, Brush brush, string? tip = null) => new()
	{
		Text = text,
		FontFamily = MonoFont,
		FontSize = MonoSize,
		Foreground = brush,
		TextWrapping = TextWrapping.Wrap,
		ToolTip = tip,
		Margin = new Thickness(0, 1, 0, 0),
	};

	/// <summary>
	/// A data path (optionally followed by an authored-path remark): folder dimmed, file name in
	/// <paramref name="brush"/>, a copy control, and the full path as tooltip.
	/// </summary>
	private static FrameworkElement PathView(string value, Brush brush)
	{
		IsPath(value, out int end);
		string path = value[..end];
		string remark = value[end..].Trim();
		int slash = path.LastIndexOf('/');
		DockPanel panel = new() { LastChildFill = true };
		TextBlock copy = new()
		{
			Text = "⧉",
			FontFamily = UiFont,
			FontSize = 12,
			Foreground = TextTertiary,
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(8, 0, 0, 0),
			ToolTip = "Copy path",
		};
		copy.MouseEnter += (_, _) => copy.Foreground = Accent;
		copy.MouseLeave += (_, _) => copy.Foreground = TextTertiary;
		copy.MouseLeftButtonUp += (_, _) =>
		{
			try
			{
				Clipboard.SetText(path);
				copy.Text = "✔";
			}
			catch (System.Runtime.InteropServices.COMException)
			{
				copy.Text = "!";
				copy.ToolTip = "The clipboard is in use by another program";
			}
		};
		DockPanel.SetDock(copy, Dock.Right);
		panel.Children.Add(copy);
		TextBlock text = new() { FontFamily = MonoFont, FontSize = MonoSize, TextWrapping = TextWrapping.Wrap, ToolTip = path, Margin = new Thickness(0, 1, 0, 0) };
		if (slash >= 0)
		{
			text.Inlines.Add(new Run(path[..(slash + 1)]) { Foreground = TextTertiary });
		}
		text.Inlines.Add(new Run(path[(slash + 1)..]) { Foreground = brush, FontWeight = FontWeights.SemiBold });
		panel.Children.Add(text);
		if (remark.Length == 0)
		{
			return panel;
		}
		// ObjectInspector.Authored appends "(authored path; the draw resolves the shipped .dds beside it)" and
		// the row may follow it with more segments ("switch off"). The remark becomes a badge, the rest chips.
		StackPanel stack = new();
		stack.Children.Add(panel);
		WrapPanel extra = new() { Margin = new Thickness(0, 3, 0, 0) };
		int close = remark.IndexOf(')');
		string note = close > 0 ? remark[..(close + 1)] : remark;
		string tail = close > 0 ? remark[(close + 1)..].Trim() : string.Empty;
		string extension = Path.GetExtension(path);
		bool authored = note.Contains("authored path", StringComparison.Ordinal);
		extra.Children.Add(Chip(authored ? $"{extension} \u2192 .dds" : note, null, authored ? note.Trim('(', ')') : null));
		foreach (string segment in tail.Split("   ", StringSplitOptions.RemoveEmptyEntries))
		{
			extra.Children.Add(SegmentChip(segment.Trim()));
		}
		stack.Children.Add(extra);
		return stack;
	}

	/// <summary>
	/// A "label value   label value" string as chips. A segment ending in yes/no becomes a state chip
	/// (a mark plus the word, so it reads without colour); anything else stays a neutral mono chip.
	/// </summary>
	private static FrameworkElement Chips(string value)
	{
		WrapPanel panel = new();
		foreach (string segment in value.Split("   ", StringSplitOptions.RemoveEmptyEntries))
		{
			panel.Children.Add(SegmentChip(segment.Trim()));
		}
		return panel;
	}

	private static FrameworkElement SegmentChip(string segment)
	{
		if (segment.EndsWith(" yes", StringComparison.Ordinal) || segment == "yes")
		{
			return Chip(segment[..^3].Trim(), true, segment);
		}
		if (segment.EndsWith(" no", StringComparison.Ordinal) || segment == "no")
		{
			return Chip(segment[..^2].Trim(), false, segment);
		}
		return Chip(segment, null, segment);
	}

	/// <summary>One chip: <paramref name="state"/> true = yes, false = no, null = a plain value.</summary>
	private static FrameworkElement Chip(string label, bool? state, string? tip)
	{
		TextBlock text = new() { FontFamily = MonoFont, FontSize = 11.5 };
		if (label.Length > 0)
		{
			text.Inlines.Add(new Run(label) { Foreground = state == null ? TextPrimary : TextSecondary });
		}
		if (state is { } on)
		{
			text.Inlines.Add(new Run((label.Length > 0 ? " " : string.Empty) + (on ? "\u2714 yes" : "\u2715 no")) { Foreground = on ? Ok : TextTertiary, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal });
		}
		return new Border
		{
			Background = state == true ? Tint(Ok, 0.10) : Input,
			BorderBrush = state == true ? Tint(Ok, 0.40) : CardStroke,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(4),
			Padding = new Thickness(6, 1, 6, 1),
			Margin = new Thickness(0, 0, 6, 3),
			Child = text,
			ToolTip = tip,
		};
	}

	/// <summary>A record property name as words: <c>ConfigPath</c> -> "config path". The raw name stays in the tooltip.</summary>
	private static string Humanize(string name)
	{
		System.Text.StringBuilder words = new(name.Length + 8);
		for (int i = 0; i < name.Length; i++)
		{
			char c = name[i];
			bool boundary = i > 0 && char.IsUpper(c) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1])));
			if (boundary)
			{
				words.Append(' ');
			}
			words.Append(char.ToLowerInvariant(c));
		}
		return words.ToString();
	}

	/// <summary>
	/// Builds a node tree from depth-tagged <see cref="InfoLineKind.Tree"/> rows: a node with children is a
	/// fold (closed), a leaf is "name = value" in mono.
	/// </summary>
	private static void BuildTree(List<InfoEntry> rows, ref int cursor, int depth, Panel into)
	{
		while (cursor < rows.Count)
		{
			InfoEntry row = rows[cursor];
			int level = int.TryParse(row.Stage, out int parsed) ? parsed : 0;
			if (level < depth)
			{
				return;
			}
			cursor++;
			bool parent = cursor < rows.Count && int.TryParse(rows[cursor].Stage, out int next) && next > level;
			if (parent)
			{
				StackPanel children = new() { Margin = new Thickness(16, 0, 0, 0) };
				BuildTree(rows, ref cursor, level + 1, children);
				into.Children.Add(Fold(row.Term, children, false, out _, row.Term));
			}
			else
			{
				TextBlock leaf = new() { FontFamily = MonoFont, FontSize = MonoSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 1, 0, 1) };
				leaf.Inlines.Add(new Run(row.Term) { Foreground = TextSecondary });
				if (row.Value.Length > 0)
				{
					leaf.Inlines.Add(new Run("  " + row.Value) { Foreground = TextPrimary });
				}
				into.Children.Add(leaf);
			}
		}
	}

	/// <summary>A PARTS / NEARBY row that names an instance selects it in the viewer when clicked.</summary>
	private static void JumpOnClick(FrameworkElement element, string section, string value)
	{
		if (section is not ("NEARBY" or "PARTS OF THIS PLACEMENT") || InstanceIn(value) is not int index)
		{
			return;
		}
		element.Cursor = Cursors.Hand;
		element.ToolTip = $"Select instance {index} and focus the camera on it";
		element.MouseLeftButtonUp += (_, _) => Requests.Enqueue(new Request(RequestAction.Focus, index));
	}

	/// <summary>Which card details a delivery resource (viewer UI mapping).</summary>
	private static string? SectionOf(string resource) => resource switch
	{
		"mesh" or "mesh uv" => "MESH",
		"lod meshes" => "LOD LEVELS",
		"document" => "SOURCE",
		"diffuse" or "normal" or "metallic" => "MATERIAL",
		"model water" => "MODEL_WATER MATERIAL",
		_ => null,
	};

	/// <summary>A clickable "▸ header" that shows or hides <paramref name="content"/>.</summary>
	private static FrameworkElement Fold(string header, FrameworkElement content, bool expanded, out Action open, string tip)
	{
		StackPanel host = new();
		TextBlock toggle = new()
		{
			FontFamily = UiFont,
			FontSize = UiSize,
			Foreground = Accent,
			Cursor = Cursors.Hand,
			ToolTip = tip,
			Margin = new Thickness(0, 1, 0, 2),
		};
		void Apply(bool show)
		{
			content.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
			toggle.Text = (show ? "▾ " : "▸ ") + header;
		}
		Apply(expanded);
		toggle.MouseLeftButtonUp += (_, _) => Apply(content.Visibility != Visibility.Visible);
		open = () => Apply(true);
		host.Children.Add(toggle);
		host.Children.Add(content);
		return host;
	}

	/// <summary>
	/// A game-data path: the first token holds a '/' and a file extension, and nothing but an optional
	/// remark (separated by whitespace) follows. <paramref name="end"/> is where the path stops.
	/// </summary>
	private static bool IsPath(string value, out int end)
	{
		end = value.IndexOf(' ');
		if (end < 0)
		{
			end = value.Length;
		}
		string token = value[..end];
		bool path = token.Contains('/') && Path.HasExtension(token);
		if (!path)
		{
			return false;
		}
		string rest = value[end..].TrimStart();
		return rest.Length == 0 || rest.StartsWith('(');
	}

	/// <summary>A sentence rather than a value: at least five words, most of them plain words.</summary>
	private static bool IsProse(string value)
	{
		string[] words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return words.Length >= 5 && words.Count(word => word.All(char.IsLetter)) * 10 >= words.Length * 7 && !value.Contains("   ", StringComparison.Ordinal);
	}

	/// <summary>
	/// A thin dark vertical scrollbar (track = surface, thumb = card stroke, lighter on hover). The default
	/// Aero2 template paints fixed light colours that ignore the window theme. Viewer UI rule.
	/// </summary>
	// Per thread: a Style is a DispatcherObject, and the window and offscreen renders may run on different STA threads.
	private static readonly ThreadLocal<Style> DarkScrollBar = new(() => (Style)System.Windows.Markup.XamlReader.Parse("""
		<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ScrollBar">
		  <Setter Property="Width" Value="10"/>
		  <Setter Property="MinWidth" Value="10"/>
		  <Setter Property="Template">
		    <Setter.Value>
		      <ControlTemplate TargetType="ScrollBar">
		        <Grid Background="#202020">
		          <Track x:Name="PART_Track" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" IsDirectionReversed="True">
		            <Track.DecreaseRepeatButton>
		              <RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0" Focusable="False"/>
		            </Track.DecreaseRepeatButton>
		            <Track.Thumb>
		              <Thumb>
		                <Thumb.Template>
		                  <ControlTemplate TargetType="Thumb">
		                    <Border x:Name="b" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Background="#4A4A4A" CornerRadius="4" Margin="2,0,2,0"/>
		                    <ControlTemplate.Triggers>
		                      <Trigger Property="IsMouseOver" Value="True">
		                        <Setter TargetName="b" Property="Background" Value="#6A6A6A"/>
		                      </Trigger>
		                    </ControlTemplate.Triggers>
		                  </ControlTemplate>
		                </Thumb.Template>
		              </Thumb>
		            </Track.Thumb>
		            <Track.IncreaseRepeatButton>
		              <RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0" Focusable="False"/>
		            </Track.IncreaseRepeatButton>
		          </Track>
		        </Grid>
		      </ControlTemplate>
		    </Setter.Value>
		  </Setter>
		</Style>
		"""));

	private static Brush Frozen(int rgb) => Frozen((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

	private static Brush Frozen(byte r, byte g, byte b)
	{
		SolidColorBrush brush = new(Color.FromRgb(r, g, b));
		brush.Freeze();
		return brush;
	}

	/// <summary>A translucent wash of <paramref name="basis"/> over the app surface, the Fluent dark idiom.</summary>
	private static Brush Tint(Brush basis, double alpha)
	{
		if (basis is not SolidColorBrush solid)
		{
			return Card;
		}
		Color color = Color.FromArgb((byte)(alpha * 255), solid.Color.R, solid.Color.G, solid.Color.B);
		SolidColorBrush brush = new(color);
		brush.Freeze();
		return brush;
	}

	/// <summary>Offscreen render of the body, for verification and for the README-style previews.</summary>
	public static BitmapSource Render(IReadOnlyList<InfoEntry> entries, int width = 720, int height = 900)
	{
		FrameworkElement body = BuildBody(entries);
		body.Measure(new Size(width, height));
		body.Arrange(new Rect(0, 0, width, height));
		body.UpdateLayout();
		RenderTargetBitmap bitmap = new(width, height, 96, 96, PixelFormats.Pbgra32);
		bitmap.Render(body);
		bitmap.Freeze();
		return bitmap;
	}

	/// <summary>
	/// Lays the section cards out in one column, or in two once the width reaches <see cref="TwoColumnWidth"/>:
	/// the first card (DELIVERY) spans both columns and the rest go, in order, to the shorter column.
	/// </summary>
	private sealed class SectionFlowPanel : Panel
	{
		private const double Gap = 12;
		private readonly List<(UIElement Child, int Column)> _placement = new();

		protected override Size MeasureOverride(Size available)
		{
			double width = double.IsInfinity(available.Width) ? TwoColumnWidth : available.Width;
			bool two = width >= TwoColumnWidth;
			double column = two ? (width - Gap) / 2 : Math.Min(width, 900);
			double[] heights = new double[2];
			double top = 0;
			_placement.Clear();
			bool first = true;
			foreach (UIElement child in InternalChildren)
			{
				if (child.Visibility == Visibility.Collapsed)
				{
					continue;
				}
				if (first && two)
				{
					child.Measure(new Size(width, double.PositiveInfinity));
					top = child.DesiredSize.Height + Gap;
					heights[0] = heights[1] = top;
					_placement.Add((child, -1));
					first = false;
					continue;
				}
				first = false;
				child.Measure(new Size(column, double.PositiveInfinity));
				int target = two && heights[1] < heights[0] ? 1 : 0;
				heights[target] += child.DesiredSize.Height + Gap;
				_placement.Add((child, target));
			}
			return new Size(two ? width : column, Math.Max(0, Math.Max(heights[0], heights[1]) - Gap));
		}

		protected override Size ArrangeOverride(Size final)
		{
			bool two = final.Width >= TwoColumnWidth;
			double column = two ? (final.Width - Gap) / 2 : Math.Min(final.Width, 900);
			double[] y = new double[2];
			foreach (UIElement child in InternalChildren)
			{
				if (child.Visibility == Visibility.Collapsed)
				{
					child.Arrange(new Rect());
				}
			}
			foreach ((UIElement child, int target) in _placement)
			{
				if (target < 0)
				{
					child.Arrange(new Rect(0, 0, final.Width, child.DesiredSize.Height));
					y[0] = y[1] = child.DesiredSize.Height + Gap;
					continue;
				}
				double x = target == 1 ? column + Gap : 0;
				child.Arrange(new Rect(x, y[target], column, child.DesiredSize.Height));
				y[target] += child.DesiredSize.Height + Gap;
			}
			return final;
		}
	}
}
