using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's own loading screen: one of the shipped loading paintings, the shipped brush-stroke bands,
/// the shipped loading message and the shipped tips (every 20 s, the interval the <c>LoadingScene</c>
/// asset declares), plus a real progress percentage for this load.
///
/// <para>
/// Data: <see cref="LoadingSceneData"/> reads the <c>LoadingScene</c> asset out of
/// <c>maindata</c> and resolves the text ids in the shipped text document. What is the viewer's and not
/// the game's — printed on every run — is the layout (horizontal bands, text positions), the fonts
/// (the shipped <c>data/fonts</c> faces, because the compiled scene does not carry them), the veil that
/// keeps the text legible, and the progress bar. The percentage itself is measured: it only moves when
/// a load stage has really finished (see <see cref="LoadProgress"/>).
/// </para>
///
/// <para>
/// The window runs on its own thread so it keeps repainting while the loader works on the main thread.
/// Every frame is composed into one 32-bit DIB and then blitted in a single BitBlt, so a repaint can
/// never show a half-drawn screen (the first version painted the painting and the text straight onto
/// the window DC and flickered).
/// </para>
/// </summary>
internal static class LoadingScreen
{
	private const uint WsPopup = 0x80000000, WsVisible = 0x10000000, WsExToolWindow = 0x00000080;
	private const uint WmDestroy = 0x0002, WmPaint = 0x000F, WmClose = 0x0010, WmEraseBkgnd = 0x0014, WmTimer = 0x0113;
	private const int SrcCopy = 0x00CC0020, BlackBrush = 4, SpiGetWorkArea = 0x30;
	private const int RepaintTimerId = 1;
	private const int SwShow = 5;
	private const int RepaintIntervalMs = 120;

	private static readonly WndProc Procedure = WindowProcedure;
	private static readonly Stopwatch Clock = Stopwatch.StartNew();

	/// <summary>The composed background (painting + shipped brush bands) as BGRA, one per pixel.</summary>
	private static byte[]? _frame;
	private static int _width, _height;
	private static LoadingSceneData? _data;
	private static PrivateFontCollection? _faces;
	private static readonly List<nint> _faceMemory = [];
	private static Font? _headingFont, _bodyFont, _percentFont;
	private static string _tip = "";
	private static double _tipShownAt;
	private static int _tipIndex;
	private static bool _captured;
	private static nint _window;
	private static Thread? _thread;

	// Double buffer: one DIB, blitted in a single BitBlt per paint.
	private static nint _screenDc, _memDc, _dib, _oldBitmap, _bits;

	/// <summary>Reads the loading screen's data and painting on the calling thread, then opens the window.</summary>
	/// <summary>
	/// Reads the loading screen's data and painting on the calling thread, then opens the window.
	/// <paramref name="profile"/> is the session's game and decides which asset document and text folder
	/// are read, so Anno 1800 and Anno 117 each show their own screen instead of one game's data on the
	/// other's path.
	/// </summary>
	public static void Show(IGameDataSource source, IslandEditor.Core.Games.GameProfile? profile = null)
	{
		LoadingSceneData? data = LoadingScene.Read(source, profile);
		if (data == null)
		{
			Log.NotFound("NF-LOADING-SCENE", "loading.scene",
				"the LoadingScene asset was not found in data/config/export/main/asset/assets.xml; the loading window shows the viewer's plain background instead of a shipped painting");
		}
		else
		{
			Report(data);
		}
		_data = data;
		if (PickPainting(source, data) is { } painting)
		{
			Compose(source, painting);
		}
		if (_frame == null)
		{
			// Still one window with a percentage: a black frame, labelled as the omission above.
			ComposePlain();
		}
		LoadFonts(source);
		ChooseTip();
		_thread = new Thread(Run) { IsBackground = true, Name = "Loading screen" };
		_thread.SetApartmentState(ApartmentState.STA);
		_thread.Start();
	}

	/// <summary>Closes the window once the renderer can draw; safe to call when it never opened.</summary>
	public static void Close()
	{
		Thread? thread = _thread;
		_thread = null;
		if (thread == null)
		{
			ReleaseFonts();
			return;
		}
		if (_window != 0)
		{
			PostMessage(_window, WmClose, 0, 0);
		}
		thread.Join(TimeSpan.FromSeconds(2));
		_frame = null;
		ReleaseFonts();
	}

	/// <summary>Prints every field the loading screen uses and where it came from.</summary>
	private static void Report(LoadingSceneData data)
	{
		Console.WriteLine(
			$"loading  scene {data.AssetsPath} (ID LoadingScene): {data.BackgroundImages.Count} painting(s) under {data.BackgroundFolderMain ?? "NOT FOUND"}, " +
			$"{data.BackgroundImagesDlcs.Count} in {data.BackgroundFolderDlcs ?? "NOT FOUND"}, {data.Tips.Count} tip(s), " +
			$"interval {(data.TipIntervalMs is { } ms ? ms + " ms" : "NOT FOUND")}, message \"{data.LoadingMessage ?? "NOT FOUND"}\"");
		Console.WriteLine($"loading  text document {data.TextsPath} (viewer choice: the engine's own language is user state, not in maindata)");
		if (data.Tips.Count > 0)
		{
			Console.WriteLine($"loading  tip 1/{data.Tips.Count} (text {data.Tips[0].TextId}): {Shorten(data.Tips[0].Text, 110)}");
		}
		foreach (string missing in data.Missing)
		{
			Log.NotFound("NF-LOADING-FIELD", "loading.field", $"loading screen: {missing} is missing from the shipped scene; that element is not shown");
		}
		Console.WriteLine($"loading  progress table (viewer shares, not game data): {LoadProgress.Describe()}");
		Console.WriteLine("loading  layout, fonts and progress bar are viewer rendering rules: the compiled scene data/ui/studio/generated/loadingscene carries element names only (docs/anno117/NOTIFICATIONS.md section 7), so its positions and typefaces are not decoded");
	}

	/// <summary>
	/// Picks one shipped painting. The rule that chooses a painting for a session is not recovered, so
	/// the choice is the run's tick count over the shipped list and the pick is printed.
	/// </summary>
	private static string? PickPainting(IGameDataSource source, LoadingSceneData? data)
	{
		if (data == null || data.BackgroundImages.Count == 0)
		{
			return null;
		}
		// Diagnostic only: ISLAND_LOADING_PAINTING=<archive path> pins the artwork so two captures compare
		// identical content. A normal run is unaffected.
		string? pinned = ViewerSwitches.LoadingPainting;
		if (pinned is { Length: > 0 } && data.BackgroundImages.Contains(pinned, StringComparer.OrdinalIgnoreCase))
		{
			Console.WriteLine($"loading  painting pinned to {pinned} by ISLAND_LOADING_PAINTING (diagnostic)");
			data = data with { BackgroundImages = [pinned] };
		}
		int start = (int)((uint)Environment.TickCount % (uint)data.BackgroundImages.Count);
		// Not every painting is a format the CPU block decoder reads (some are BC7); take the first
		// one the shipped decoders can read instead of failing the whole screen on a random pick.
		for (int i = 0; i < data.BackgroundImages.Count; i++)
		{
			string candidate = data.BackgroundImages[(start + i) % data.BackgroundImages.Count];
			// The artwork list is data: a listed path is not proof the file ships. Anno 117 lists 20
			// paintings and several are absent from the archive, so a miss is reported and the next artwork
			// is tried instead of taking the whole screen down.
			if (!source.TryFind(candidate, out _))
			{
				Log.NotFound("NF-LOADING-PAINTING", "loading.painting",
					$"loading painting: {candidate} is listed by the shipped LoadingScene but is not in this data source; the next artwork is tried");
				continue;
			}
			byte[] bytes;
			try
			{
				bytes = source.Read(candidate);
			}
			catch (Exception exception) when (exception is InvalidDataException or IOException or FileNotFoundException)
			{
				Log.NotFound("NF-LOADING-PAINTING", "loading.painting",
					$"loading painting: {candidate} could not be read ({exception.GetType().Name}); the next artwork is tried");
				continue;
			}
			DdsImage? image;
			string error;
			if (candidate.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				// Anno 117 ships its loading artworks as PNG (data/ui/4k/base/features/images_loading_screen),
				// Anno 1800 as DDS. The engine links stb_image for PNG, so the same decoder is used here.
				image = DecodePng(bytes, out error);
			}
			else
			{
				image = DdsTexture.Decode(bytes, out error);
				if (image == null && error.StartsWith("unsupported format", StringComparison.Ordinal))
				{
					image = GpuTextureDecode.Decode(bytes, out error);
				}
			}
			if (image == null)
			{
				Console.WriteLine($"RenderOmission  loading painting {candidate}: {error}");
				continue;
			}
			Console.WriteLine($"loading  painting {candidate} {image.Width}x{image.Height} {image.Format} (painting selection rule NOT FOUND; viewer pick, not a session choice)");
			_pendingImage = image;
			return candidate;
		}
		return null;
	}

	/// <summary>A shipped PNG artwork, decoded through the same stb_image binding the engine links.</summary>
	private static DdsImage? DecodePng(byte[] bytes, out string error)
	{
		try
		{
			StbImageSharp.ImageResult png = StbImageSharp.ImageResult.FromMemory(bytes, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
			if (png == null || png.Width <= 0 || png.Height <= 0 || png.Data == null)
			{
				error = "stb_image returned no pixels";
				return null;
			}
			error = string.Empty;
			return new DdsImage(png.Width, png.Height, png.Data, "PNG");
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			error = $"stb_image failed: {exception.Message}";
			return null;
		}
	}

	/// <summary>The decoded painting, kept between the pick and the composition.</summary>
	private static DdsImage? _pendingImage;

	/// <summary>Composes the painting and the shipped brush-stroke bands into one BGRA frame.</summary>
	private static void Compose(IGameDataSource source, string paintingPath)
	{
		SystemParametersInfo(SpiGetWorkArea, 0, out Rect area, 0);
		int screenWidth = Math.Max(1, area.Right - area.Left);
		int screenHeight = Math.Max(1, area.Bottom - area.Top);
		if (_pendingImage is not { } image)
		{
			return;
		}
		byte[] frame = new byte[screenWidth * screenHeight * 4];
		// Cover: fill the screen, keep the painting's shape, crop the overflow (viewer rule).
		double scale = Math.Max((double)screenWidth / image.Width, (double)screenHeight / image.Height);
		int drawnWidth = (int)Math.Ceiling(image.Width * scale);
		int drawnHeight = (int)Math.Ceiling(image.Height * scale);
		int offsetX = (screenWidth - drawnWidth) / 2;
		int offsetY = (screenHeight - drawnHeight) / 2;
		for (int y = 0; y < screenHeight; y++)
		{
			int sourceY = Math.Clamp((int)((y - offsetY) / scale), 0, image.Height - 1);
			for (int x = 0; x < screenWidth; x++)
			{
				int sourceX = Math.Clamp((int)((x - offsetX) / scale), 0, image.Width - 1);
				int pixel = (sourceY * image.Width + sourceX) * 4;
				int destination = (y * screenWidth + x) * 4;
				// The decoders return RGBA; the GDI DIB frame is BGRA.
				frame[destination] = image.Rgba[pixel + 2];
				frame[destination + 1] = image.Rgba[pixel + 1];
				frame[destination + 2] = image.Rgba[pixel];
				frame[destination + 3] = 255;
			}
		}
		// The frame belongs to the compiled scene, not the viewer: Anno 1800's loading scene names
		// brush_stroke_top.png / brush_stroke_bottom.png, Anno 117's names Top_Trim/Bottom_Trim with
		// Texture_*/Pattern/Mask instead. Drawing 1800's brush strokes on a 117 session was another game's
		// art, so the scene's own named records decide, and a frame that is not implemented draws nothing.
		HashSet<string> sceneNames = ReadSceneNames(source);
		bool drawsBrushFrame = sceneNames.Count == 0 || sceneNames.Contains("brush_stroke_top.png");
		if (drawsBrushFrame)
		{
			BlendBand(source, "data/ui/2kimages/main/assets16/brush_stroke_top_0.dds", frame, screenWidth, screenHeight, top: true);
			BlendBand(source, "data/ui/2kimages/main/assets16/brush_stroke_bottom_0.dds", frame, screenWidth, screenHeight, top: false);
		}
		else
		{
			Log.Omission("RO-LOADING-FRAME", "loading.frame",
				$"loading screen: this game's compiled scene declares {DescribeSceneFrame(sceneNames)} instead of the brush strokes, and those frame elements are not decoded yet - the painting is shown without a frame rather than with another game's");
		}
		_frame = frame;
		_width = screenWidth;
		_height = screenHeight;
		_pendingImage = null;
		Console.WriteLine($"loading  frame {_width}x{_height} composed from {paintingPath} and the shipped bands");
	}

	/// <summary>A plain dark frame: no shipped painting resolved, but the window and percentage still work.</summary>
	private static void ComposePlain()
	{
		SystemParametersInfo(SpiGetWorkArea, 0, out Rect area, 0);
		_width = Math.Max(1, area.Right - area.Left);
		_height = Math.Max(1, area.Bottom - area.Top);
		byte[] frame = new byte[_width * _height * 4];
		for (int i = 0; i < frame.Length; i += 4)
		{
			frame[i] = 18;
			frame[i + 1] = 18;
			frame[i + 2] = 20;
			frame[i + 3] = 255;
		}
		_frame = frame;
	}

	/// <summary>
	/// The element names the compiled loading scene carries. A PHX file stores every named record as
	/// <c>&lt;u32 crc32(name)&gt;&lt;u8 length&gt;&lt;u8 0x01&gt;&lt;name&gt;</c> (the PHX reader handoff §5), so the
	/// names are readable without decoding the numeric property stream: scan for that shape and keep only the
	/// records whose CRC re-hashes to the stored word (an empty name hashes to 0 and proves nothing).
	/// </summary>
	private static HashSet<string> ReadSceneNames(IGameDataSource source)
	{
		const string scenePath = "data/ui/studio/generated/loadingscene";
		HashSet<string> names = new(StringComparer.Ordinal);
		if (!source.TryFind(scenePath, out _))
		{
			Log.NotFound("NF-LOADING-SCENE", "loading.scene.file", $"loading screen: {scenePath} is not in this data source, so its element names are unknown");
			return names;
		}
		byte[] bytes = source.Read(scenePath);
		for (int at = 0; at + 7 < bytes.Length; at++)
		{
			int length = bytes[at + 4];
			if (length < 2 || bytes[at + 5] != 0x01 || at + 6 + length > bytes.Length)
			{
				continue;
			}
			uint stored = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at));
			if (Crc32(bytes.AsSpan(at + 6, length)) != stored)
			{
				continue;
			}
			bool printable = true;
			for (int i = 0; i < length; i++)
			{
				if (bytes[at + 6 + i] < 0x20 || bytes[at + 6 + i] > 0x7E)
				{
					printable = false;
					break;
				}
			}
			if (printable)
			{
				names.Add(System.Text.Encoding.ASCII.GetString(bytes, at + 6, length));
			}
		}
		if (names.Count > 0)
		{
			Console.WriteLine($"loading  scene elements: {names.Count} named record(s) in {scenePath}: {string.Join(", ", names.Order(StringComparer.Ordinal))}");
		}
		return names;
	}

	/// <summary>CRC-32 (zlib polynomial): the hash the PHX named records are keyed by.</summary>
	private static uint Crc32(ReadOnlySpan<byte> data)
	{
		uint crc = 0xFFFFFFFFu;
		foreach (byte value in data)
		{
			crc ^= value;
			for (int bit = 0; bit < 8; bit++)
			{
				crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
			}
		}
		return ~crc;
	}

	/// <summary>The frame element names a scene declares, for the omission text.</summary>
	private static string DescribeSceneFrame(HashSet<string> names)
	{
		string[] frame = [.. names
			.Where(name => name.Contains("Trim", StringComparison.Ordinal)
				|| name.Contains("Pattern", StringComparison.Ordinal)
				|| name.Contains("Texture_", StringComparison.Ordinal))
			.Order(StringComparer.Ordinal)];
		return frame.Length > 0 ? string.Join(", ", frame) : "no frame element";
	}

	/// <summary>Stretches one shipped band across the screen width and alpha-blends it at the top or bottom edge.</summary>
	private static void BlendBand(IGameDataSource source, string path, byte[] frame, int width, int height, bool top)
	{
		if (!source.TryFind(path, out _))
		{
			Log.NotFound("NF-LOADING-BAND", "loading.band", $"loading screen: {path} is not in maindata; that band is not drawn");
			return;
		}
		byte[] bytes = source.Read(path);
		DdsImage? band = DdsTexture.Decode(bytes, out string error);
		if (band == null && error.StartsWith("unsupported format", StringComparison.Ordinal))
		{
			band = GpuTextureDecode.Decode(bytes, out error);
		}
		if (band == null)
		{
			Log.NotFound("NF-LOADING-BAND", "loading.band", $"loading screen: {path} could not be decoded ({error}); that band is not drawn");
			return;
		}
		int bandHeight = Math.Max(1, (int)Math.Round((double)band.Height * width / band.Width));
		int bandTop = top ? 0 : height - bandHeight;
		for (int y = 0; y < bandHeight; y++)
		{
			int screenY = bandTop + y;
			if (screenY < 0 || screenY >= height)
			{
				continue;
			}
			int sourceY = Math.Clamp(y * band.Height / bandHeight, 0, band.Height - 1);
			for (int x = 0; x < width; x++)
			{
				int sourceX = Math.Clamp(x * band.Width / width, 0, band.Width - 1);
				int pixel = (sourceY * band.Width + sourceX) * 4;
				int alpha = band.Rgba[pixel + 3];
				if (alpha == 0)
				{
					continue;
				}
				int destination = (screenY * width + x) * 4;
				frame[destination] = Blend(frame[destination], band.Rgba[pixel + 2], alpha);
				frame[destination + 1] = Blend(frame[destination + 1], band.Rgba[pixel + 1], alpha);
				frame[destination + 2] = Blend(frame[destination + 2], band.Rgba[pixel], alpha);
			}
		}
		Console.WriteLine($"loading  band {path} {band.Width}x{band.Height} {band.Format} stretched to {width}x{bandHeight} at y={bandTop}");
	}

	private static byte Blend(byte under, byte over, int alpha) => (byte)((over * alpha + under * (255 - alpha)) / 255);

	/// <summary>The shipped font faces, sized for this screen. Their use is a viewer choice: the scene carries no typeface.</summary>
	private static void LoadFonts(IGameDataSource source)
	{
		_faces = new PrivateFontCollection();
		// Both games ship roboto-regular.ttf. The light face was hard to read over the paintings at splash
		// size; the regular weight is the same shipped family one step heavier (no system font, no synthetic
		// bold). roboto-light stays in the list as the fallback.
		foreach (string path in new[] { "data/fonts/kelvinch.ttf", "data/fonts/roboto-regular.ttf", "data/fonts/roboto-light.ttf" })
		{
			if (!source.TryFind(path, out _))
			{
				Log.NotFound("NF-LOADING-FONT", "loading.font", $"loading screen: {path} is not in maindata");
				continue;
			}
			byte[] bytes = source.Read(path);
			nint memory = Marshal.AllocHGlobal(bytes.Length);
			Marshal.Copy(bytes, 0, memory, bytes.Length);
			_faceMemory.Add(memory);
			try
			{
				_faces.AddMemoryFont(memory, bytes.Length);
			}
			catch (ArgumentException exception)
			{
				Log.NotFound("NF-LOADING-FONT", "loading.font", $"loading screen: {path} is not a font the GDI+ collection accepts ({exception.Message})");
			}
		}
		string[] families = [.. _faces.Families.Select(family => family.Name)];
		if (families.Length == 0)
		{
			Console.WriteLine("RenderOmission  loading fonts: none of the shipped faces loaded, so the system font is used");
		}
		string heading = families.FirstOrDefault(name => name.Contains("Kelvin", StringComparison.OrdinalIgnoreCase))
			?? families.FirstOrDefault(name => name.Contains("Heuristica", StringComparison.OrdinalIgnoreCase))
			?? families.FirstOrDefault()
			?? "Segoe UI";
		string body = families.FirstOrDefault(name => name.Contains("Roboto", StringComparison.OrdinalIgnoreCase)) ?? heading;
		if (families.Length > 0)
		{
			Console.WriteLine($"loading  fonts heading {heading}, body {body} from the shipped data/fonts faces (viewer choice: the compiled scene carries no typeface)");
		}
		// Sized from the screen: a 4K splash needs the same visual size as a 1080p one.
		float unit = Math.Clamp((_height > 0 ? _height : 1080) / 1080f, 0.6f, 3f);
		_headingFont = new Font(heading, 30 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
		_bodyFont = new Font(body, 27 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
		_percentFont = new Font(heading, 46 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
	}

	private static void ReleaseFonts()
	{
		_headingFont?.Dispose();
		_bodyFont?.Dispose();
		_percentFont?.Dispose();
		_headingFont = _bodyFont = _percentFont = null;
		_faces?.Dispose();
		_faces = null;
		foreach (nint memory in _faceMemory)
		{
			Marshal.FreeHGlobal(memory);
		}
		_faceMemory.Clear();
	}

	/// <summary>Picks the tip to show now, rotating on the shipped interval.</summary>
	private static void ChooseTip()
	{
		if (_data is not { Tips.Count: > 0 } data)
		{
			_tip = "";
			return;
		}
		_tip = data.Tips[_tipIndex % data.Tips.Count].Text;
		_tipShownAt = Clock.Elapsed.TotalSeconds;
		Console.WriteLine($"loading  tip {_tipIndex % data.Tips.Count + 1}/{data.Tips.Count} shown (text {data.Tips[_tipIndex % data.Tips.Count].TextId}); interval {(data.TipIntervalMs is { } ms ? ms + " ms" : "NOT FOUND")}");
	}

	private static void Run()
	{
		try
		{
			nint instance = GetModuleHandle(null);
			WindowClass windowClass = new()
			{
				Size = Marshal.SizeOf<WindowClass>(),
				Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
				Instance = instance,
				Background = nint.Zero,
				ClassName = "IslandViewerLoading",
			};
			RegisterClassEx(ref windowClass);
			SystemParametersInfo(SpiGetWorkArea, 0, out Rect area, 0);
			_window = CreateWindowEx(WsExToolWindow, windowClass.ClassName, "Island Viewer", WsPopup, area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top, 0, 0, instance, 0);
			if (_window == 0)
			{
				Console.WriteLine($"NOT FOUND  loading window: CreateWindowEx failed ({Marshal.GetLastWin32Error()})");
				return;
			}
			Console.WriteLine($"loading  window {area.Right - area.Left}x{area.Bottom - area.Top} at {area.Left},{area.Top} (one window; the viewer opens when the frame is ready)");
			CreateBackBuffer();
			// Compose the first frame before the window is ever shown: no black flash, no first-paint tear.
			RenderFrame();
			ShowWindow(_window, SwShow);
			UpdateWindow(_window);
			SetTimer(_window, RepaintTimerId, RepaintIntervalMs, nint.Zero);
			while (_window != 0 && GetMessage(out Message message, 0, 0, 0) > 0)
			{
				TranslateMessage(ref message);
				DispatchMessage(ref message);
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			Console.WriteLine($"NOT FOUND  loading screen thread: {exception.GetType().Name}: {exception.Message}");
		}
	}

	/// <summary>One 32-bit DIB the size of the splash; every frame is composed here and blitted once.</summary>
	private static void CreateBackBuffer()
	{
		_screenDc = GetDC(_window);
		_memDc = CreateCompatibleDC(_screenDc);
		BitmapInfo info = new() { Size = 40, Width = _width, Height = -_height, Planes = 1, BitCount = 32 };
		_dib = CreateDIBSection(_memDc, ref info, 0, out _bits, nint.Zero, 0);
		if (_dib == nint.Zero)
		{
			Console.WriteLine($"NOT FOUND  loading screen back buffer: CreateDIBSection failed ({Marshal.GetLastWin32Error()})");
			return;
		}
		_oldBitmap = SelectObject(_memDc, _dib);
		Console.WriteLine($"loading  back buffer {_width}x{_height} 32-bit DIB, one BitBlt per frame (no partial frames)");
	}

	private static void ReleaseBackBuffer()
	{
		if (_memDc != nint.Zero)
		{
			if (_oldBitmap != nint.Zero)
			{
				SelectObject(_memDc, _oldBitmap);
				_oldBitmap = nint.Zero;
			}
			DeleteDC(_memDc);
			_memDc = nint.Zero;
		}
		if (_dib != nint.Zero)
		{
			DeleteObject(_dib);
			_dib = nint.Zero;
		}
		_bits = nint.Zero;
		if (_screenDc != nint.Zero)
		{
			ReleaseDC(_window, _screenDc);
			_screenDc = nint.Zero;
		}
	}

	private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
	{
		switch (message)
		{
			case WmEraseBkgnd:
				return 1;
			case WmTimer:
			if (NeedsRepaint())
			{
				InvalidateRect(window, nint.Zero, false);
			}
			return 0;
			case WmPaint:
				Paint(window);
				return 0;
			case WmDestroy:
				KillTimer(window, RepaintTimerId);
				ReleaseBackBuffer();
				_window = 0;
				PostQuitMessage(0);
				return 0;
			default:
				return DefWindowProc(window, message, wParam, lParam);
		}
	}

	private static void Paint(nint window)
	{
		nint context = BeginPaint(window, out PaintStruct paint);
		GetClientRect(window, out Rect client);
		int width = Math.Max(1, client.Right), height = Math.Max(1, client.Bottom);
		try
		{
			if (_frame == null || _bits == nint.Zero)
			{
				FillRect(context, ref client, GetStockObject(BlackBrush));
			}
			else
			{
				// The whole frame goes into the DIB, then one BitBlt puts it on screen.
				RenderFrame();
				BitBlt(context, 0, 0, Math.Min(width, _width), Math.Min(height, _height), _memDc, 0, 0, SrcCopy);
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			// A failed paint must not kill the splash thread and leave a frozen black window. This
			// also covers a wrong P/Invoke (EntryPointNotFoundException): a bad import is a defect,
			// not a reason to take the process down.
			PaintFailure ??= exception;
			Console.WriteLine($"NOT FOUND  loading screen paint: {exception.GetType().Name}: {exception.Message}");
			FillRect(context, ref client, GetStockObject(BlackBrush));
		}
		finally
		{
			EndPaint(window, ref paint);
		}
		CaptureOnce(width, height);
	}

	/// <summary>
	/// Composes one frame into the DIB: the shipped background, then the tip, the loading message, the
	/// measured percentage and the progress bar. Called once before the window is shown and on every
	/// repaint; the window then only needs a single BitBlt.
	/// </summary>
	private static void RenderFrame()
	{
		if (_frame == null || _bits == nint.Zero)
		{
			return;
		}
		Marshal.Copy(_frame, 0, _bits, _frame.Length);
		using Bitmap composite = new(_width, _height, _width * 4, PixelFormat.Format32bppPArgb, _bits);
		using Graphics graphics = Graphics.FromImage(composite);
		RotateTipIfDue();
		DrawOverlay(graphics, _width, _height);
		_lastPercent = (int)LoadProgress.Percent;
		_lastLabel = LoadProgress.Label;
	}

	/// <summary>Repaint only when the percentage, the stage label or the tip changed: no idle flicker.</summary>
	private static bool NeedsRepaint() =>
		(int)LoadProgress.Percent != _lastPercent
		|| !string.Equals(LoadProgress.Label, _lastLabel, StringComparison.Ordinal)
		|| TipDue();

	private static bool TipDue() =>
		_data is { Tips.Count: > 1, TipIntervalMs: { } interval }
		&& Clock.Elapsed.TotalSeconds - _tipShownAt >= interval / 1000.0;

	private static int _lastPercent = -1;
	private static string _lastLabel = "";

	/// <summary>The first paint failure, so a black splash after a crash says why.</summary>
	private static Exception? PaintFailure;

	/// <summary>The tip rotates on the shipped interval, never on the repaint.</summary>
	private static void RotateTipIfDue()
	{
		if (_data is not { Tips.Count: > 1, TipIntervalMs: { } interval })
		{
			return;
		}
		if (Clock.Elapsed.TotalSeconds - _tipShownAt < interval / 1000.0)
		{
			return;
		}
		_tipIndex = (_tipIndex + 1) % _data.Tips.Count;
		ChooseTip();
	}

	/// <summary>
	/// The viewer's layout: the tip across the centre of the frame, the shipped loading message and the
	/// measured percentage with a progress bar at the bottom. Positions, sizes and colours are viewer
	/// rules; the strings and the percentage are data and measurement.
	/// </summary>
	private static void DrawOverlay(Graphics graphics, int width, int height)
	{
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		float unit = Math.Clamp(height / 1080f, 0.6f, 3f);

		double percent = LoadProgress.Percent;
		string label = _data?.LoadingMessage ?? "Loading...";

		// Tip: centred, on a soft dark plate so the painting cannot swallow the text.
		if (_tip.Length > 0 && _bodyFont != null)
		{
			float plateWidth = width * 0.62f;
			RectangleF layout = new(width * 0.19f, height * 0.34f, plateWidth, height * 0.22f);
			using StringFormat format = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
			SizeF measured = graphics.MeasureString(_tip, _bodyFont, (int)plateWidth, format);
			float plateHeight = Math.Max(measured.Height + 44 * unit, height * 0.08f);
			RectangleF plate = new(layout.X - 24 * unit, layout.Y + (layout.Height - plateHeight) / 2, layout.Width + 48 * unit, plateHeight);
			using (GraphicsPath path = RoundedRect(plate, 6 * unit))
			using (SolidBrush veil = new(Color.FromArgb(190, 8, 10, 14)))
			{
				graphics.FillPath(veil, path);
			}
			using SolidBrush tipBrush = new(Color.FromArgb(238, 236, 229, 214));
			graphics.DrawString(_tip, _bodyFont, tipBrush, layout, format);
		}

		// Bottom: the shipped loading message on the left, the measured percentage on the right.
		float messageY = height - 168 * unit;
		if (_headingFont != null)
		{
			using SolidBrush messageBrush = new(Color.FromArgb(240, 240, 234, 222));
			graphics.DrawString(label, _headingFont, messageBrush, 64 * unit, messageY);
		}
		if (_percentFont != null)
		{
			string percentText = $"{percent:0} %";
			SizeF size = graphics.MeasureString(percentText, _percentFont);
			using SolidBrush percentBrush = new(Color.FromArgb(245, 245, 239, 226));
			graphics.DrawString(percentText, _percentFont, percentBrush, width - 64 * unit - size.Width, messageY - 12 * unit);
		}

		// Progress bar: track and fill, the fill is the measured share of this load.
		float barLeft = 64 * unit, barWidth = width - 128 * unit, barTop = height - 96 * unit, barHeight = 7 * unit;
		using (SolidBrush track = new(Color.FromArgb(110, 255, 255, 255)))
		{
			graphics.FillRectangle(track, barLeft, barTop, barWidth, barHeight);
		}
		using (SolidBrush fill = new(Color.FromArgb(235, 238, 228, 205)))
		{
			graphics.FillRectangle(fill, barLeft, barTop, (float)(barWidth * Math.Clamp(percent / 100.0, 0, 1)), barHeight);
		}
		using (Pen edge = new(Color.FromArgb(120, 0, 0, 0), 1))
		{
			graphics.DrawRectangle(edge, barLeft, barTop, barWidth, barHeight);
		}
		// The status line: which stage the percentage is sitting in.
		if (_bodyFont != null)
		{
			using SolidBrush statusBrush = new(Color.FromArgb(210, 224, 218, 206));
			graphics.DrawString(LoadProgress.Label, _bodyFont, statusBrush, barLeft, barTop + barHeight + 8 * unit);
		}
	}

	private static GraphicsPath RoundedRect(RectangleF rectangle, float radius)
	{
		GraphicsPath path = new();
		float diameter = radius * 2;
		path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
		path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
		path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
		path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
		path.CloseFigure();
		return path;
	}

	/// <summary>
	/// ISLAND_LOADING_CAPTURE=&lt;path.png&gt; saves the composed screen once (viewer diagnostic), so the
	/// loading screen can be checked without a desktop screenshot tool.
	/// </summary>
	private static void CaptureOnce(int width, int height)
	{
		if (_captured || _frame is null || width <= 0 || height <= 0)
		{
			return;
		}
		string? path = ViewerSwitches.LoadingCapture;
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		_captured = true;
		try
		{
			using Bitmap bitmap = new(_width, _height, PixelFormat.Format32bppArgb);
			BitmapData bits = bitmap.LockBits(new Rectangle(0, 0, _width, _height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			for (int y = 0; y < _height; y++)
			{
				Marshal.Copy(_frame, y * _width * 4, bits.Scan0 + y * bits.Stride, _width * 4);
			}
			bitmap.UnlockBits(bits);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				DrawOverlay(graphics, _width, _height);
			}
			bitmap.Save(path, ImageFormat.Png);
			Console.WriteLine($"loading  captured the loading screen to {Path.GetFullPath(path)} (viewer diagnostic ISLAND_LOADING_CAPTURE)");
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ExternalException)
		{
			Console.WriteLine($"NOT FOUND  loading screen capture {path}: {exception.Message}");
		}
	}

	private static string Shorten(string text, int max) => text.Length <= max ? text.Replace('\n', ' ') : text[..max].Replace('\n', ' ') + "...";

	private delegate nint WndProc(nint window, uint message, nint wParam, nint lParam);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WindowClass
	{
		public int Size;
		public uint Style;
		public nint Procedure;
		public int ClassExtra, WindowExtra;
		public nint Instance, Icon, Cursor, Background;
		public string? MenuName;
		public string ClassName;
		public nint SmallIcon;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Rect
	{
		public int Left, Top, Right, Bottom;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Message
	{
		public nint Window;
		public uint Id;
		public nint WParam, LParam;
		public uint Time;
		public int X, Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct PaintStruct
	{
		public nint Context;
		public int Erase;
		public Rect Area;
		public int Restore, IncUpdate;
		public long Reserved0, Reserved1, Reserved2, Reserved3;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct BitmapInfo
	{
		public int Size, Width, Height;
		public short Planes, BitCount;
		public int Compression, ImageSize, XPels, YPels, ClrUsed, ClrImportant;
	}

	[DllImport("user32.dll", EntryPoint = "RegisterClassExW", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WindowClass windowClass);
	[DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)] private static extern nint CreateWindowEx(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
	[DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);
	[DllImport("user32.dll", EntryPoint = "GetMessageW")] private static extern int GetMessage(out Message message, nint window, uint min, uint max);
	[DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message message);
	[DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern nint DispatchMessage(ref Message message);
	[DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
	[DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
	[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool SystemParametersInfo(int action, int parameter, out Rect value, int flags);
	[DllImport("user32.dll")] private static extern nint BeginPaint(nint window, out PaintStruct paint);
	[DllImport("user32.dll")] private static extern bool EndPaint(nint window, ref PaintStruct paint);
	[DllImport("user32.dll")] private static extern bool GetClientRect(nint window, out Rect rect);
	[DllImport("user32.dll")] private static extern int FillRect(nint context, ref Rect rect, nint brush);
	[DllImport("user32.dll")] private static extern nint SetTimer(nint window, nint id, int interval, nint procedure);
	[DllImport("user32.dll")] private static extern bool KillTimer(nint window, nint id);
	[DllImport("user32.dll")] private static extern bool InvalidateRect(nint window, nint rect, bool erase);
	[DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
	[DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
	[DllImport("user32.dll")] private static extern nint GetDC(nint window);
	[DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
	[DllImport("gdi32.dll")] private static extern bool BitBlt(nint destination, int x, int y, int width, int height, nint source, int sourceX, int sourceY, int operation);
	[DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
	[DllImport("gdi32.dll")] private static extern nint GetStockObject(int index);
	[DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
	[DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
	[DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint bits, nint section, uint offset);
	[DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint objectHandle);
	[DllImport("gdi32.dll")] private static extern bool DeleteObject(nint objectHandle);
}
