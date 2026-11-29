using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The launch picker: one card per game this build can open, with the game's own shipped wordmark, its
/// name and the install the editor found.
///
/// <para>
/// The list is <see cref="GameProfiles.All"/> (Anno 1800, Anno 117), the installs come from
/// <see cref="GameInstallLocator.Installed"/> (Steam, Ubisoft Connect, Epic and the per-game
/// environment variables), and the logo is read out of that install's <c>maindata</c> at
/// <see cref="GameBranding.LogoPaths"/>. A game that is not installed keeps its card with a
/// "Locate…" action, and a game whose install ships no logo page shows its name only — the picker never
/// draws a logo it did not read from the game.
/// </para>
/// </summary>
internal static class GamePicker
{
	private static readonly Brush Background = new SolidColorBrush(Color.FromRgb(14, 18, 24));
	private static readonly Brush CardBrush = new SolidColorBrush(Color.FromRgb(24, 30, 38));
	private static readonly Brush CardBorder = new SolidColorBrush(Color.FromRgb(64, 72, 84));
	private static readonly Brush SelectedBorder = new SolidColorBrush(Color.FromRgb(214, 186, 120));
	private static readonly Brush TitleBrush = new SolidColorBrush(Color.FromRgb(238, 234, 224));
	private static readonly Brush DimBrush = new SolidColorBrush(Color.FromRgb(150, 156, 166));

	/// <summary>The chosen install, or null when the picker was closed without a choice.</summary>
	public static GameInstall? Ask()
	{
		GameProfile[] profiles = [.. GameProfiles.All];
		GameInstall[] installed = [.. GameInstallLocator.Installed()];
		string? saved = GameInstallLocator.SavedFolder();
		GameInstall? chosen = null;
		Console.WriteLine($"picker   {profiles.Length} game(s) in this build: {string.Join(", ", profiles.Select(profile => profile.DisplayName))}");
		foreach (GameProfile profile in profiles)
		{
			GameInstall? found = installed.FirstOrDefault(install => install.Profile == profile);
			Console.WriteLine(found == null
				? $"picker   {profile.DisplayName}: NOT FOUND (no install found through ANNO{(profile.Id == GameId.Anno1800 ? "1800" : "117")}_DIR, Steam, Ubisoft Connect or Epic)"
				: $"picker   {profile.DisplayName}: {found.ArchiveFolder}  executable {found.Executable ?? "NOT FOUND"}");
		}

		Grid outer = new();
		outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		Grid cards = new() { Margin = new Thickness(12) };
		Window window = new()
		{
			Title = "Island Viewer — choose a game",
			Width = 1040,
			Height = 560,
			Background = Background,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Topmost = true,
			ResizeMode = ResizeMode.CanMinimize,
		};
		ViewerTheme.ApplyWpf(window);
		for (int i = 0; i < profiles.Length; i++)
		{
			cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		}
		TextBlock footer = new()
		{
			Text = "1 / 2  pick a game      Enter  open      Esc  cancel      Locate…  choose a folder the launchers did not record",
			FontSize = 12,
			Foreground = DimBrush,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0, 0, 0, 12),
		};
		Grid.SetRow(cards, 0);
		Grid.SetRow(footer, 1);
		outer.Children.Add(cards);
		outer.Children.Add(footer);
		window.Content = outer;

		int selected = 0;
		List<(Border Card, GameInstall? Install, GameProfile Profile, TextBlock Status, Image Logo)> cardsByIndex = [];
		void Select(int index)
		{
			if (index < 0 || index >= cardsByIndex.Count)
			{
				return;
			}
			selected = index;
			for (int i = 0; i < cardsByIndex.Count; i++)
			{
				cardsByIndex[i].Card.BorderBrush = i == index ? SelectedBorder : CardBorder;
				cardsByIndex[i].Card.BorderThickness = new Thickness(i == index ? 2 : 1);
			}
		}
		void Accept(GameInstall? install)
		{
			if (install == null)
			{
				return;
			}
			chosen = install;
			GameInstallLocator.Save(Root(install));
			Console.WriteLine($"picker   opening {install.Profile.DisplayName} at {install.ArchiveFolder}");
			window.Close();
		}
		for (int i = 0; i < profiles.Length; i++)
		{
			GameProfile profile = profiles[i];
			GameInstall? install = installed.FirstOrDefault(found => found.Profile == profile);
			Image logo = new()
			{
				Height = 160,
				Margin = new Thickness(0, 8, 0, 16),
				Stretch = Stretch.Uniform,
				HorizontalAlignment = HorizontalAlignment.Center,
			};
			TextBlock name = new()
			{
				Text = profile.DisplayName,
				FontSize = 27,
				Foreground = TitleBrush,
				HorizontalAlignment = HorizontalAlignment.Center,
			};
			TextBlock status = new()
			{
				Text = install != null ? install.ArchiveFolder : "Not installed",
				FontSize = 12,
				Foreground = DimBrush,
				TextWrapping = TextWrapping.Wrap,
				TextAlignment = TextAlignment.Center,
				Margin = new Thickness(0, 6, 0, 14),
				MinHeight = 34,
			};
			Button open = new()
			{
				Content = "Open",
				Height = 34,
				MinWidth = 110,
				IsEnabled = install != null,
				Background = install != null ? SelectedBorder : CardBrush,
				Foreground = install != null ? Brushes.Black : DimBrush,
				BorderBrush = CardBorder,
			};
			Button locate = new()
			{
				Content = "Locate…",
				Height = 34,
				MinWidth = 100,
				Margin = new Thickness(8, 0, 0, 0),
				Background = CardBrush,
				Foreground = TitleBrush,
				BorderBrush = CardBorder,
			};
			StackPanel buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
			buttons.Children.Add(open);
			buttons.Children.Add(locate);
			StackPanel body = new();
			body.Children.Add(logo);
			body.Children.Add(name);
			body.Children.Add(status);
			body.Children.Add(buttons);
			Border card = new()
			{
				Background = CardBrush,
				BorderBrush = CardBorder,
				BorderThickness = new Thickness(1),
				CornerRadius = new CornerRadius(10),
				Margin = new Thickness(10),
				Padding = new Thickness(18),
				Child = body,
				Cursor = Cursors.Hand,
			};
			int index = i;
			card.MouseLeftButtonUp += (_, e) =>
			{
				Select(index);
				if (cardsByIndex[index].Install != null)
				{
					Accept(cardsByIndex[index].Install);
				}
				e.Handled = true;
			};
			open.Click += (_, _) => Accept(cardsByIndex[index].Install);
			locate.Click += (_, _) =>
			{
				string? folder = GameFolderPicker.Ask(
					message => Console.WriteLine($"NOT FOUND  {message}"),
					candidate => GameInstallLocator.IsInstallOf(candidate, profile));
				if (folder == null || !GameInstall.TryDetect(folder, out GameInstall? located, out _))
				{
					return;
				}
				GameInstallLocator.Save(Root(located));
				cardsByIndex[index] = (card, located, profile, status, logo);
				status.Text = located.ArchiveFolder;
				open.IsEnabled = true;
				open.Background = SelectedBorder;
				open.Foreground = Brushes.Black;
				Console.WriteLine($"picker   {profile.DisplayName}: located {located.ArchiveFolder}");
				LoadLogo(window, located, profile, logo, status);
			};
			Grid.SetColumn(card, i);
			cards.Children.Add(card);
			cardsByIndex.Add((card, install, profile, status, logo));
			if (install != null)
			{
				LoadLogo(window, install, profile, logo, status);
			}
		}
		// Preselect the game chosen last time, else the first installed game.
		string? savedArchive = saved != null && GameInstall.TryDetect(saved, out GameInstall? savedInstall, out _) ? savedInstall.ArchiveFolder : null;
		int savedIndex = cardsByIndex.FindIndex(card => card.Install != null && savedArchive != null && string.Equals(card.Install.ArchiveFolder, savedArchive, StringComparison.OrdinalIgnoreCase));
		Select(savedIndex >= 0 ? savedIndex : Math.Max(0, cardsByIndex.FindIndex(card => card.Install != null)));
		window.Loaded += (_, _) =>
		{
			Console.WriteLine($"picker   window {WindowCentre.Centre(window)}");
			Console.WriteLine("picker   1/2 pick a game, Enter opens it, Esc cancels, Locate opens a folder that the launchers did not record");
		};
		window.PreviewKeyDown += (_, key) =>
		{
			switch (key.Key)
			{
				case Key.D1 or Key.NumPad1:
					Select(0);
					break;
				case Key.D2 or Key.NumPad2:
					Select(1);
					break;
				case Key.Left:
					Select(selected - 1);
					break;
				case Key.Right:
					Select(selected + 1);
					break;
				case Key.Enter:
					Accept(cardsByIndex[selected].Install);
					break;
				case Key.Escape:
					window.Close();
					break;
			}
		};
		if (cardsByIndex.All(card => card.Install == null))
		{
			Console.WriteLine("picker   no game install was found; use Locate on a card to choose the folder yourself");
		}
		window.ShowDialog();
		Console.WriteLine(chosen == null ? "picker   closed without a choice" : $"picker   {chosen.Profile.DisplayName} chosen");
		return chosen;
	}

	/// <summary>The folder the user chose is remembered as the install root, the same value File &gt; Open Game Folder saves.</summary>
	private static string Root(GameInstall install) => Path.GetDirectoryName(install.ArchiveFolder) ?? install.ArchiveFolder;

	/// <summary>Reads the install's shipped wordmark off the UI thread and shows it when it arrives.</summary>
	private static void LoadLogo(Window window, GameInstall install, GameProfile profile, Image image, TextBlock status)
	{
		Task.Run(() => LogoLoader.Read(install, profile))
			.ContinueWith(task => window.Dispatcher.BeginInvoke(() =>
			{
				if (task.IsFaulted)
				{
					Console.WriteLine($"NOT FOUND  branding {profile.DisplayName}: {task.Exception?.GetBaseException().Message}");
					return;
				}
				(BitmapSource? bitmap, string? path, string? error) = task.Result;
				if (bitmap == null)
				{
					Console.WriteLine($"NOT FOUND  branding {profile.DisplayName}: {error}");
					return;
				}
				image.Source = bitmap;
				Console.WriteLine($"branding {profile.DisplayName}: {path} {bitmap.PixelWidth}x{bitmap.PixelHeight} from the install's own maindata");
			}));
	}

	/// <summary>Opens one install's index, reads its shipped logo page and decodes it to a WPF bitmap.</summary>
	private static class LogoLoader
	{
		/// <summary>
		/// The decoded logo is cached under %LOCALAPPDATA%\IslandEditor\cache, keyed by the name, size and
		/// write time of every file in the install's maindata folder. Opening the archive index and creating
		/// the BC7 decoder device costs about 2 s per start; a game update changes the key, so the cache is
		/// re-read from the install, never stale.
		/// </summary>
		public static (BitmapSource? Bitmap, string? Path, string? Error) Read(GameInstall install, GameProfile profile)
		{
			string cacheFile = System.IO.Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslandEditor", "cache", $"logo-{profile.Id}.bin");
			string key = InstallKey(install.ArchiveFolder);
			if (TryReadCache(cacheFile, key) is { } cached)
			{
				return cached;
			}
			(BitmapSource? bitmap, string? path, string? error) = ReadFromInstall(install, profile, out byte[]? bgra);
			if (bitmap != null && bgra != null && path != null)
			{
				WriteCache(cacheFile, key, path, bitmap.PixelWidth, bitmap.PixelHeight, bgra);
			}
			return (bitmap, path, error);
		}

		private static string InstallKey(string folder)
		{
			System.Text.StringBuilder text = new();
			foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles().OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
			{
				text.Append(file.Name).Append('|').Append(file.Length).Append('|').Append(file.LastWriteTimeUtc.Ticks).Append('\n');
			}
			return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text.ToString())));
		}

		private static (BitmapSource?, string?, string?)? TryReadCache(string file, string key)
		{
			try
			{
				if (!File.Exists(file))
				{
					return null;
				}
				using BinaryReader reader = new(File.OpenRead(file));
				if (reader.ReadString() != key)
				{
					return null;
				}
				string path = reader.ReadString();
				int width = reader.ReadInt32();
				int height = reader.ReadInt32();
				byte[] bgra = reader.ReadBytes(width * height * 4);
				if (bgra.Length != width * height * 4)
				{
					return null;
				}
				BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4);
				bitmap.Freeze();
				return (bitmap, path + " (cached decode)", null);
			}
			catch (Exception error) when (error is IOException or EndOfStreamException or UnauthorizedAccessException)
			{
				Console.WriteLine($"branding  logo cache {file} unreadable ({error.Message}); reading the install");
				return null;
			}
		}

		private static void WriteCache(string file, string key, string path, int width, int height, byte[] bgra)
		{
			try
			{
				Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
				using BinaryWriter writer = new(File.Create(file));
				writer.Write(key);
				writer.Write(path);
				writer.Write(width);
				writer.Write(height);
				writer.Write(bgra);
			}
			catch (Exception error) when (error is IOException or UnauthorizedAccessException)
			{
				Console.WriteLine($"branding  logo cache {file} not written ({error.Message})");
			}
		}

		private static (BitmapSource? Bitmap, string? Path, string? Error) ReadFromInstall(GameInstall install, GameProfile profile, out byte[]? bgraOut)
		{
			bgraOut = null;
			using GameFileDatabase database = GameFileDatabase.Open(install.ArchiveFolder);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			ArchiveGameDataSource source = new(index, reader);
			List<string> tried = [];
			foreach (string candidate in GameBranding.LogoPaths(profile.Id))
			{
				if (!source.TryFind(candidate, out _))
				{
					tried.Add($"{candidate} (absent)");
					continue;
				}
				byte[] bytes = source.Read(candidate);
				DdsImage? decoded = DdsTexture.Decode(bytes, out string error);
				if (decoded == null && error.StartsWith("unsupported format", StringComparison.Ordinal))
				{
					decoded = GpuTextureDecode.Decode(bytes, out error);
				}
				if (decoded == null)
				{
					tried.Add($"{candidate} ({error})");
					continue;
				}
				// DdsImage is RGBA; WPF wants BGRA.
				byte[] bgra = new byte[decoded.Rgba.Length];
				for (int i = 0; i + 3 < bgra.Length; i += 4)
				{
					bgra[i] = decoded.Rgba[i + 2];
					bgra[i + 1] = decoded.Rgba[i + 1];
					bgra[i + 2] = decoded.Rgba[i];
					bgra[i + 3] = decoded.Rgba[i + 3];
				}
				BitmapSource bitmap = BitmapSource.Create(decoded.Width, decoded.Height, 96, 96, PixelFormats.Bgra32, null, bgra, decoded.Width * 4);
				bitmap.Freeze();
				bgraOut = bgra;
				return (bitmap, candidate, null);
			}
			return (null, null, $"none of the {GameBranding.LogoPaths(profile.Id).Count} shipped logo page(s) could be read: {string.Join("; ", tried)}");
		}
	}
}
