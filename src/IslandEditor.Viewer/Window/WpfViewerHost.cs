using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Hosts the D3D12 viewer inside a WPF window through <see cref="D3DImage"/>.
///
/// WPF owns input and the window; the renderer runs on its own thread with
/// <see cref="Dx12Viewer.RunWpf"/>. The frame travels D3D12 -> D3D11 shared -> D3D9Ex surface
/// (<see cref="D3DImagePresenter"/>), because <see cref="D3DImage"/> only accepts an
/// <c>IDirect3DSurface9</c>.
///
/// The window and the image are a fixed size: resizing would have to rebuild the whole D3D9
/// surface and is reported instead of silently stretching.
/// </summary>
internal static class WpfViewerHost
{
	public static int Run(
		Options options,
		GameProfile profile,
		TerrainMesh terrain,
		TintAtlas? tint,
		WaterPlane? water,
		PropScene? props,
		Func<string, byte[]?>? textureReader,
		EngineCameraPreset? cameraPreset)
	{
		int renderTier = RenderCapability.Tier >> 16;
		if (renderTier == 0)
		{
			Console.WriteLine("RenderOmission  wpf: the WPF render tier is 0 (software); D3DImage does not display hardware content in software rendering");
		}

		Application app = new() { ShutdownMode = ShutdownMode.OnMainWindowClose };
		D3DImage image = new();
		Image surface = new() { Source = image, Stretch = Stretch.Fill };
		// Let WPF scale the fixed-size surface on the GPU instead of converting it on the CPU.
		RenderOptions.SetBitmapScalingMode(surface, BitmapScalingMode.Linear);
		Window window = new()
		{
			Title = $"Island Viewer (WPF D3DImage) - {options.Island}",
			Width = options.Width,
			Height = options.Height,
			Background = Brushes.Black,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
		};
		ViewerTheme.ApplyWpf(window);
		Grid root = new();
		root.Children.Add(surface);
		// Live stats overlay: fps and v-sync are viewer state, so they are labelled as such.
		TextBlock stats = new()
		{
			Foreground = Brushes.White,
			Background = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)),
			Padding = new Thickness(8, 4, 8, 4),
			Margin = new Thickness(10),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			FontFamily = new FontFamily("Consolas"),
			FontSize = 13,
			IsHitTestVisible = false,
		};
		root.Children.Add(stats);
		// Everything known about the last-clicked object; hidden until something is clicked.
		TextBox objectInfo = new()
		{
			IsReadOnly = true,
			Visibility = Visibility.Collapsed,
			Width = 460,
			Margin = new Thickness(10, 50, 10, 10),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			Background = new SolidColorBrush(Color.FromArgb(225, 18, 18, 20)),
			Foreground = Brushes.White,
			FontFamily = new FontFamily("Consolas"),
		};
		root.Children.Add(objectInfo);
		window.Content = root;

		OrbitCamera camera = OrbitCamera.Frame(terrain.Center, terrain.Radius, (float)options.Width / options.Height);
		if (cameraPreset is { } preset)
		{
			camera.FieldOfView = preset.FieldOfView;
			camera.MinPitch = preset.MinPitch;
			camera.MaxPitch = preset.MaxPitch;
			camera.SetPitch(preset.Pitch);
			camera.MinDistance = preset.MinZoomHeight / OrbitCamera.HeightToDistanceScale(preset.Pitch);
			camera.MaxDistance = MathF.Max(preset.MaxZoomHeight / OrbitCamera.HeightToDistanceScale(preset.Pitch), camera.FramingDistance);
			camera.ZoomLadder = preset.ZoomLadder;
			camera.ZoomDurationSeconds = preset.ZoomDurationMs / 1000f;
			camera.SelectZoomStep(preset.Height);
			camera.SetDistance(preset.Height / OrbitCamera.HeightToDistanceScale(preset.Pitch));
		}
		else
		{
			Console.WriteLine("RenderOmission  camera: camera.xml did not resolve, so the start distance is the viewer's sphere fit of the whole terrain build (not a shipped value)");
		}
		if (options.Yaw is { } yaw)
		{
			camera.SetYaw(yaw * MathF.PI / 180f);
		}
		if (options.Pitch is { } pitch)
		{
			camera.SetPitch(pitch * MathF.PI / 180f);
		}
		if (options.Distance is { } distance)
		{
			camera.SetDistance(distance);
		}
		camera.Snap();

		Dx12Viewer? viewer = null;
		Exception? failure = null;
		ManualResetEventSlim started = new(false);
		AutoResetEvent framePacing = new(false);
		// A windowed D3D9Ex device needs a real focus/device window, so the WPF window handle is
		// created before the render thread starts and handed to the bridge.
		nint hwnd = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
		Thread renderThread = new(() =>
		{
			try
			{
				viewer = Dx12Viewer.Create(hwnd, options.Width, options.Height, false, profile, camera, terrain, tint, water, props, textureReader, image);
				LoadingScreen.Close();
				// The WPF panel is a plain TextBlock, so it takes the line model flattened back to text:
				// the colour-coded view is the Win32 Object Info window.
				viewer.SelectionChanged += lines => window.Dispatcher.BeginInvoke(() =>
				{
					objectInfo.Text = ObjectInspector.ToText(lines);
					objectInfo.Visibility = Visibility.Visible;
				});
				started.Set();
				viewer.RunWpf(framePacing);
			}
			catch (Exception exception)
			{
				failure = exception;
				Console.WriteLine($"WPF D3DImage  render thread failed: {exception.GetType().Name}: {exception.Message}");
				if (exception.InnerException != null)
				{
					Console.WriteLine($"WPF D3DImage  inner: {exception.InnerException.Message}");
				}
				// Nothing will ever render; without this the window stays open on "starting…".
				window.Dispatcher.BeginInvoke(window.Close);
			}
			finally
			{
				// On this thread: it owns the device, and Dispose waits for the GPU first.
				try
				{
					viewer?.Dispose();
				}
				catch (SharpGen.Runtime.SharpGenException exception)
				{
					failure ??= exception;
					Console.WriteLine($"WPF D3DImage  release failed: 0x{(uint)exception.HResult:X8} {exception.Message}");
				}
				started.Set();
			}
		})
		{ IsBackground = true, Name = "D3D12 render" };
		renderThread.Start();

		// WPF owns input; the camera is stepped on the render thread, so every event is queued.
		int dragButton = -1;
		void Post(Action<Dx12Viewer> action)
		{
			if (viewer is { } target)
			{
				target.PostInput(() => action(target));
			}
		}
		surface.Focusable = true;
		surface.MouseLeftButtonDown += (_, e) =>
		{
			dragButton = 0;
			System.Windows.Point p = e.GetPosition(surface);
			surface.CaptureMouse();
			Post(v => v.OnMouseDown(0, (int)p.X, (int)p.Y));
			e.Handled = true;
		};
		surface.MouseRightButtonDown += (_, e) =>
		{
			dragButton = 1;
			System.Windows.Point p = e.GetPosition(surface);
			surface.CaptureMouse();
			Post(v => v.OnMouseDown(1, (int)p.X, (int)p.Y));
			e.Handled = true;
		};
		surface.MouseDown += (_, e) =>
		{
			if (e.ChangedButton != System.Windows.Input.MouseButton.Middle)
			{
				return;
			}
			dragButton = 2;
			System.Windows.Point p = e.GetPosition(surface);
			surface.CaptureMouse();
			Post(v => v.OnMouseDown(2, (int)p.X, (int)p.Y));
			e.Handled = true;
		};
		surface.MouseMove += (_, e) =>
		{
			if (dragButton < 0)
			{
				return;
			}
			System.Windows.Point p = e.GetPosition(surface);
			Post(v => v.OnMouseMove((int)p.X, (int)p.Y));
		};
		void EndDrag()
		{
			if (dragButton < 0)
			{
				return;
			}
			dragButton = -1;
			surface.ReleaseMouseCapture();
			Post(v => v.OnMouseUp());
		}
		surface.MouseLeftButtonUp += (_, _) => EndDrag();
		surface.MouseRightButtonUp += (_, _) => EndDrag();
		surface.MouseUp += (_, e) =>
		{
			if (e.ChangedButton == System.Windows.Input.MouseButton.Middle)
			{
				EndDrag();
			}
		};
		surface.MouseWheel += (_, e) =>
		{
			int delta = e.Delta;
			System.Windows.Point at = e.GetPosition(surface);
			Post(v => v.OnWheel(delta, (int)at.X, (int)at.Y));
			e.Handled = true;
		};
		window.PreviewKeyDown += (_, e) =>
		{
			System.Windows.Input.Key key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
			int vk = System.Windows.Input.KeyInterop.VirtualKeyFromKey(key);
			if (vk == 0)
			{
				return;
			}
			bool repeat = e.IsRepeat;
			Post(v => v.OnKeyDown(vk, repeat));
		};
		// Text for the log panel's search box (the viewer ignores it unless the box is open).
		window.PreviewTextInput += (_, e) =>
		{
			foreach (char c in e.Text)
			{
				Post(v => v.OnChar(c));
			}
		};


		window.Closed += (_, _) => viewer?.Stop();
		FrameworkElement? settingsPanel = null;
		(IReadOnlyList<GameSettingOption> Options, string Source)? settingsCatalog = null;
		void ToggleSettings()
		{
			if (settingsPanel != null)
			{
				if (settingsPanel.Visibility == Visibility.Visible)
				{
					settingsPanel.Visibility = Visibility.Collapsed;
					return;
				}
				// Rebuild from the cached catalog on every open: the controls read their current value only
				// when created, so a V-key VSync change made while the panel was hidden showed stale.
				if (viewer != null && settingsCatalog is { } cached)
				{
					root.Children.Remove(settingsPanel);
					settingsPanel = SettingsPanel.Create(options, viewer, cached.Options, cached.Source);
					root.Children.Add(settingsPanel);
					return;
				}
				settingsPanel.Visibility = Visibility.Visible;
				return;
			}
			if (viewer == null)
			{
				Console.WriteLine("settings  the settings screen was requested before the renderer finished initialising; it needs the live device facts");
				return;
			}
			// Reading the shipped menu means opening file.db and scanning the 289 MB asset document;
			// do it off the dispatcher so the viewport keeps composing while it loads.
			TextBlock loading = new()
			{
				Text = "reading the shipped settings menu from maindata …",
				Foreground = Brushes.White,
				Background = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0)),
				Padding = new Thickness(20),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
			};
			root.Children.Add(loading);
			Dx12Viewer live = viewer;
			Task.Run(() => SettingsPanel.ReadCatalog(options)).ContinueWith(task =>
			{
				root.Children.Remove(loading);
				if (task.IsFaulted)
				{
					Console.WriteLine($"settings  the shipped menu could not be read: {task.Exception?.GetBaseException().Message}");
					return;
				}
				(IReadOnlyList<GameSettingOption> catalog, string source) = task.Result;
				settingsCatalog = (catalog, source);
				settingsPanel = SettingsPanel.Create(options, live, catalog, source);
				root.Children.Add(settingsPanel);
				Console.WriteLine("settings  menu opened (labels, controls and choices from the shipped SettingsMenu asset; active values are user state unless the viewer owns them)");
			}, TaskScheduler.FromCurrentSynchronizationContext());
		}
		window.KeyDown += (_, key) =>
		{
			if (key.Key != System.Windows.Input.Key.F10)
			{
				return;
			}
			key.Handled = true;
			ToggleSettings();
		};
		// Visible entry point for the shipped settings screen, so it does not depend on knowing F10.
		Button settingsButton = new()
		{
			Content = "⚙ Settings (F10)",
			Padding = new Thickness(10, 4, 10, 4),
			Margin = new Thickness(10),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Background = new SolidColorBrush(Color.FromArgb(200, 30, 30, 34)),
			Foreground = Brushes.White,
			BorderBrush = new SolidColorBrush(Color.FromRgb(80, 78, 70)),
			Cursor = System.Windows.Input.Cursors.Hand,
		};
		settingsButton.Click += (_, _) => ToggleSettings();
		root.Children.Add(settingsButton);
		window.Loaded += (_, _) =>
		{
			Console.WriteLine($"present  WPF window {options.Width}x{options.Height} tier {renderTier}; F10 settings, close the window to stop the renderer");
			// The viewport must hold keyboard focus or WASD/arrows never reach the window.
			window.Focus();
			surface.Focus();
			System.Windows.Input.Keyboard.Focus(surface);
			// One render per WPF composition frame: the renderer no longer free-runs at several
			// hundred frames per second and queues work the compositor discards.
			CompositionTarget.Rendering += (_, _) => framePacing.Set();
			// Viewer diagnostic: open the settings screen on load so it can be captured/checked.
			if (ViewerSwitches.OpenSettings)
			{
				System.Windows.Threading.DispatcherTimer open = new() { Interval = TimeSpan.FromSeconds(4) };
				open.Tick += (_, _) =>
				{
					open.Stop();
					ToggleSettings();
				};
				open.Start();
			}
		};
		System.Windows.Threading.DispatcherTimer statsTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
		statsTimer.Tick += (_, _) =>
		{
			if (viewer == null)
			{
				stats.Text = "starting…";
				return;
			}
			(int width, int height) = viewer.RenderSize;
			stats.Text = $"{viewer.Fps,6:0.0} fps   {width}x{height}   V-Sync {(viewer.VSync ? "On" : "Off")}   Cap {viewer.FpsCapText}   MSAA {viewer.MsaaSamples}x";
		};
		statsTimer.Start();

		Console.WriteLine($"present  WPF D3DImage host: {options.Width}x{options.Height}, render tier {renderTier} (D3D12 -> D3D11 shared -> D3D9Ex surface)");
		app.Run(window);

		viewer?.Stop();
		statsTimer.Stop();
		if (!renderThread.Join(5000))
		{
			// Still running: it may use these handles, so they stay alive until the process ends.
			Console.WriteLine("WPF D3DImage  the render thread did not stop within 5 s; exiting without waiting for it");
			Log.SetResult("render-thread-timeout");
			return 1;
		}
		framePacing.Dispose();
		started.Dispose();
		if (failure != null)
		{
			Console.WriteLine($"WPF D3DImage  failed: {failure.Message}");
			Log.SetResult("crashed");
			return 1;
		}
		Log.SetResult("ok");
		return 0;
	}
}
