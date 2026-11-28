using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's Options → Graphics screen, built as real controls from <c>maindata</c>.
///
/// Every row comes from the shipped <c>SettingsMenu</c> asset <c>GraphicSettings</c>
/// (<see cref="GraphicsSettingsCatalog"/>): the label, the control kind (combobox / toggle / slider)
/// and the choices are the game's own strings. A choice is only selectable when the viewer can
/// actually apply it; the rest are shown with the reason instead of pretending to work.
///
/// The active value of an option the viewer does not own is user state the exe writes, which is not
/// in <c>maindata</c>, so such a row reads "user state" rather than a plausible number.
/// </summary>
internal static class SettingsPanel
{
	private static readonly Brush LabelBrush = new SolidColorBrush(Color.FromRgb(220, 214, 200));
	private static readonly Brush DimBrush = new SolidColorBrush(Color.FromRgb(150, 150, 150));
	private static readonly Brush WarnBrush = new SolidColorBrush(Color.FromRgb(230, 150, 90));

	public static FrameworkElement Create(Options options, Dx12Viewer viewer, IReadOnlyList<GameSettingOption> catalog, string catalogSource)
	{
		StackPanel body = new() { Margin = new Thickness(20) };
		body.Children.Add(new TextBlock
		{
			Text = "Options — Graphics",
			FontSize = 24,
			FontWeight = FontWeights.SemiBold,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0, 0, 0, 4),
		});

		body.Children.Add(Note(
			catalog.Count == 0
				? $"NOT FOUND — the shipped menu could not be read ({catalogSource})"
				: $"labels, controls and choices from maindata: {catalogSource} ({catalog.Count} control(s))"));

		// The three rows the asset does not carry: the game builds them from the device at run time.
		Grid device = NewGrid(4);
		AddPair(device, 0, 0, "Resolution", Text($"{viewer.RenderSize.Width}x{viewer.RenderSize.Height}", "renderer"));
		AddPair(device, 1, 0, "Graphics Adapter", Text(viewer.AdapterName, "renderer"));
		AddPair(device, 2, 0, "DirectX", Text("DirectX 12 (D3D12, shader model 5.1)", "renderer"));
		AddPair(device, 3, 0, "Window Mode", Text("Windowed (WPF D3DImage host)", "viewer"));
		body.Children.Add(device);
		body.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(70, 68, 62)), Margin = new Thickness(0, 10, 0, 10) });

		if (catalog.Count > 0)
		{
			Grid grid = NewGrid(catalog.Count);
			int row = 0;
			foreach (GameSettingOption option in catalog)
			{
				if (option.Hidden)
				{
					continue;
				}
				AddPair(grid, row++, 0, option.Label, Control(option, viewer));
			}
			body.Children.Add(grid);
		}

		body.Children.Add(Note("A disabled control is one whose engine quality table lives in Anno1800.exe, not in maindata; the shipped label and choices are shown unchanged."));
		body.Children.Add(Note("Press F10 to close."));

		return new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(240, 18, 18, 20)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(80, 78, 70)),
			BorderThickness = new Thickness(1),
			Margin = new Thickness(30),
			Child = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
		};
	}

	/// <summary>Builds the shipped control for one option, wired to the viewer where it can be.</summary>
	private static FrameworkElement Control(GameSettingOption option, Dx12Viewer viewer)
	{
		switch (option.Kind)
		{
			case "toggle":
			{
				bool? current = option.Key switch
				{
					"[Options VSync]" => viewer.VSync,
					// What this renderer does: it always uses the shipped <LightDirection> (Dx12Viewer.UpdateCameraBoundLight).
					"[Options FixSunPosition]" => false,
					_ => null,
				};
				CheckBox box = new()
				{
					IsChecked = current,
					IsEnabled = option.Key == "[Options VSync]",
					VerticalAlignment = VerticalAlignment.Center,
					ToolTip = option.Key == "[Options VSync]"
						? "applied live (viewer default; the shipped data carries no active VSync value)"
						: Reason(option),
				};
				if (option.Key == "[Options VSync]")
				{
					box.Click += (_, _) => viewer.SetVSync(box.IsChecked == true);
				}
				return box;
			}
			case "slider":
			{
				Grid sliderRow = new();
				sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
				sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				Slider slider = new()
				{
					Minimum = 0,
					Maximum = 100,
					Value = 50,
					IsEnabled = false,
					VerticalAlignment = VerticalAlignment.Center,
					ToolTip = "the engine applies gamma through its own post chain (cGammaAdjust); the viewer does not expose that value yet",
				};
				TextBlock value = new() { Text = "user state", Foreground = DimBrush, Margin = new Thickness(8, 0, 0, 0) };
				Grid.SetColumn(slider, 0);
				Grid.SetColumn(value, 1);
				sliderRow.Children.Add(slider);
				sliderRow.Children.Add(value);
				return sliderRow;
			}
			default:
			{
				ComboBox box = new()
				{
					ItemsSource = option.Choices,
					SelectedIndex = CurrentIndex(option, viewer, out bool applies),
					IsEnabled = applies,
					MinWidth = 180,
					ToolTip = applies ? "applied live" : Reason(option),
				};
				if (applies)
				{
					box.SelectionChanged += (_, _) =>
					{
						if (box.SelectedIndex < 0)
						{
							return;
						}
						switch (option.Key)
						{
							case "[Options ViewDistance]":
								viewer.SetViewDistanceTier(box.SelectedIndex);
								break;
							case "[Options Texture]":
								int textureTier = TextureQuality.ParseTier(option.Choices[box.SelectedIndex]);
								if (textureTier >= 0 && textureTier != TextureQuality.Tier && Win32Window.StartRelaunch("--texture", option.Choices[box.SelectedIndex]))
								{
									Application.Current.Shutdown();
								}
								break;
							case "[Options Terrain]":
								int terrainTier = TextureQuality.ParseTier(option.Choices[box.SelectedIndex]);
								if (terrainTier >= 0 && terrainTier != TerrainQuality.Tier && Win32Window.StartRelaunch("--terrain", option.Choices[box.SelectedIndex]))
								{
									Application.Current.Shutdown();
								}
								break;
							case "[Options AntiAlias]":
								if (AntiAliasing.ParseSamples(option.Choices[box.SelectedIndex]) is var chosen && chosen > 0 && chosen != viewer.MsaaSamples && Win32Window.StartRelaunch("--msaa", option.Choices[box.SelectedIndex]))
								{
									Application.Current.Shutdown();
								}
								break;
							case "[Options GraphicsQuality]":
								int tier = EngineQualitySettings.TierIndexOfChoice(option.Choices[box.SelectedIndex]);
								if (tier >= 0)
								{
									// Same rule as Rendering > Graphics Quality: the preset is a bundle (Texture /
									// Terrain / Shader / Anti-Aliasing / View Distance), so it relaunches with the whole
									// preset. Setting only the cull tier here left the other rows on the old preset.
									string name = EngineQualitySettings.TierOrder[tier];
									if (!Win32Window.IsActiveQualityPreset(name, TerrainBuilder.QualityTier, GameQualityPreset.Current?.Name)
										&& Win32Window.StartRelaunch("--quality", name))
									{
										Application.Current.Shutdown();
									}
								}
								else
								{
									Console.WriteLine($"quality  '{option.Choices[box.SelectedIndex]}' names no enginesettings tier; nothing was applied");
								}
								break;
						}
					};
				}
				if (box.SelectedIndex < 0 && !applies)
				{
					// No shipped default exists for these options; the empty box plus the note says so.
					return WithNote(box, "user state");
				}
				return box;
			}
		}
	}

	private static int CurrentIndex(GameSettingOption option, Dx12Viewer viewer, out bool applies)
	{
		applies = false;
		switch (option.Key)
		{
			case "[Options GraphicsQuality]":
			{
				int active = EngineQualitySettings.TierIndexOfChoice(TerrainBuilder.QualityTier);
				int index = active < 0 ? -1 : option.Choices.ToList().FindIndex(c => EngineQualitySettings.TierIndexOfChoice(c) == active);
				applies = index >= 0;
				return index;
			}
			case "[Options ViewDistance]":
			{
				applies = true;
				return viewer.ViewDistanceTier ?? -1;
			}
			case "[Options Texture]":
			{
				int index = option.Choices.ToList().FindIndex(c => TextureQuality.ParseTier(c) == TextureQuality.Tier);
				applies = index >= 0;
				return index;
			}
			case "[Options AntiAlias]":
			{
				string wanted = viewer.MsaaSamples switch { 1 => "Off", 2 => "2x", 4 => "4x", 8 => "8x", _ => string.Empty };
				applies = true;
				return option.Choices.ToList().FindIndex(c => string.Equals(c, wanted, StringComparison.OrdinalIgnoreCase));
			}
			case "[Options Terrain]":
			{
				applies = true;
				return TerrainQuality.Tier is { } tier ? option.Choices.ToList().FindIndex(c => TextureQuality.ParseTier(c) == tier) : -1;
			}
			default:
				return -1;
		}
	}

	private static string Reason(GameSettingOption option)
	{
		return option.Key switch
		{
			"[Options Upscaling]" => "FidelityFX Super Resolution is not implemented in the viewer",
			"[Options FixSunPosition]" => "shown as this renderer runs: the shipped LightDirection. The engine's camera-bound light rule is not recovered from the exe (NOT FOUND)",
			_ => "the engine's quality table for this option is compiled into Anno1800.exe; maindata ships the label and choices only",
		};
	}

	private static FrameworkElement WithNote(FrameworkElement control, string note)
	{
		StackPanel stack = new() { Orientation = Orientation.Horizontal };
		stack.Children.Add(control);
		stack.Children.Add(new TextBlock { Text = note, Foreground = WarnBrush, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
		return stack;
	}

	private static TextBlock Text(string value, string source) => new()
	{
		Text = $"{value}   ({source})",
		Foreground = Brushes.White,
		TextWrapping = TextWrapping.Wrap,
		VerticalAlignment = VerticalAlignment.Center,
	};

	private static void AddPair(Grid grid, int row, int column, string label, FrameworkElement control)
	{
		if (grid.RowDefinitions.Count <= row)
		{
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		}
		TextBlock name = new()
		{
			Text = label,
			Foreground = LabelBrush,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0, 6, 14, 6),
		};
		Grid.SetRow(name, row);
		Grid.SetColumn(name, column * 2);
		Grid.SetRow(control, row);
		Grid.SetColumn(control, column * 2 + 1);
		grid.Children.Add(name);
		grid.Children.Add(control);
	}

	private static Grid NewGrid(int rows)
	{
		Grid grid = new() { Margin = new Thickness(0, 4, 0, 4) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		for (int i = 0; i < Math.Max(1, rows); i++)
		{
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		}
		return grid;
	}

	private static TextBlock Note(string text) => new()
	{
		Text = text,
		FontSize = 11,
		Foreground = DimBrush,
		Margin = new Thickness(0, 2, 0, 6),
		TextWrapping = TextWrapping.Wrap,
	};

	/// <summary>
	/// Reads the shipped menu from <c>maindata</c>. Pure data: safe on a worker thread, which is how
	/// the host keeps the 289 MB document scan off the dispatcher.
	/// </summary>
	public static (IReadOnlyList<GameSettingOption> Options, string Source) ReadCatalog(Options options)
	{
		string path = "no game folder";
		if (options.GameFolder == null)
		{
			return ([], path);
		}
		string maindata = Path.Combine(options.GameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = options.GameFolder;
		}
		try
		{
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			TracedGameDataSource source = new(new ArchiveGameDataSource(index, reader));
			IReadOnlyList<GameSettingOption> list = GraphicsSettingsCatalog.ReadGraphics(source, out path);
			return (list, path);
		}
		catch (Exception exception) when (exception is IOException or InvalidOperationException)
		{
			path = exception.Message;
			return ([], path);
		}
	}
}
