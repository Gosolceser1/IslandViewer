using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>Win32 window for the DX12 swapchain, with the mouse input the orbit camera needs.</summary>
public static partial class Win32Window
{
	private static readonly WindowProc WndProcDelegate = WndProc;
	private static Dx12Viewer? _viewer;
	private static nint _hwnd;
	private static string _className = "IslandEditorViewerWindow";

	public static nint Create(string title, int width, int height, bool visible, bool useSavedSize = true)
	{
		nint instance = GetModuleHandle(null);
		WNDCLASSEX windowClass = new()
		{
			cbSize = Marshal.SizeOf<WNDCLASSEX>(),
			style = CsHRedraw | CsVRedraw | CsDblClks,
			lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WndProcDelegate),
			hInstance = instance,
			hCursor = LoadCursor(nint.Zero, (nint)IdcArrow),
			hbrBackground = GetStockObject(BlackBrush),
			lpszClassName = _className,
		};
		RegisterClassEx(ref windowClass);

		uint style = WsOverlapped | WsCaption | WsSysMenu | WsMinimizeBox | WsMaximizeBox | WsThickFrame | (visible ? WsVisible : 0);
		// The engine treats the client size as authoritative (no AdjustWindowRectEx; docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md).
		// Placement is remembered across runs; this is a viewer convenience, not engine behaviour.
		(int X, int Y, int W, int H, bool Maximized)? placement = LoadPlacement();
		// Not gated on `visible`: the interactive window is created hidden and shown on its first frame,
		// so a `visible` guard skipped both this check and the centring below (2026-11-24).
		if (useSavedSize && placement is { } remembered && !IsOnScreen(remembered.X, remembered.Y, remembered.W, remembered.H))
		{
			placement = null; // the monitor it was on is gone
		}
		int windowX = placement?.X ?? 100;
		int windowY = placement?.Y ?? 100;
		// An explicit --size must win, otherwise a remembered size would silently change the
		// screenshot dimensions and break the deterministic render gate.
		int windowWidth = placement is { } saved && useSavedSize ? saved.W : width;
		int windowHeight = placement is { } savedHeight && useSavedSize ? savedHeight.H : height;
		if (useSavedSize && placement == null)
		{
			// Viewer rule: a first launch fits the user's own primary monitor and is centred on it.
			int screenWidth = GetSystemMetrics(SmCxScreen), screenHeight = GetSystemMetrics(SmCyScreen);
			windowWidth = Math.Min(windowWidth, screenWidth);
			windowHeight = Math.Min(windowHeight, screenHeight);
			windowX = (screenWidth - windowWidth) / 2;
			windowY = (screenHeight - windowHeight) / 2;
		}
		nint hwnd = CreateWindowEx(
			0,
			_className,
			title,
			style,
			windowX,
			windowY,
			windowWidth,
			windowHeight,
			nint.Zero,
			nint.Zero,
			instance,
			nint.Zero);
		if (hwnd == nint.Zero)
		{
			throw new InvalidOperationException($"CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
		}
		_hwnd = hwnd;
		_persistPlacement = useSavedSize;
		if (visible && !useSavedSize)
		{
			// The engine treats the CLIENT size as authoritative, so an explicit --size must produce
			// exactly that client area. CreateWindowEx sizes the whole window, which left a 1280x720
			// request at a 1258x634 client (measured 2026-11-12); correct it before showing.
			SetClientSize(width, height);
		}
		ApplyDarkMenus();
		ApplyModernChrome(hwnd);
		BuildMenu(hwnd);
		_showMaximized = visible && useSavedSize && placement?.Maximized == true;
		if (visible)
		{
			// An explicit --size must also win over a remembered MAXIMISED state: honouring it opened
			// the window at the monitor size (measured 2026-11-12: --size 1280x720 gave a 2560x1349
			// client) and every later Rendering > Resolution click was ignored by Windows because a
			// maximised window cannot be resized.
			ShowWindow(hwnd, _showMaximized ? SwShowMaximized : SwShowNormal);
			UpdateWindow(hwnd);
		}
		return hwnd;
	}

	/// <summary>Remembered show state for a window created hidden and shown when its first frame is ready.</summary>
	private static bool _showMaximized;

	/// <summary>
	/// Shows a window that was created hidden and brings it to the front. The interactive viewer is
	/// created this way: the loading splash stays on screen while the D3D12 device is built, and the
	/// window appears only when it can draw, so no white unpainted client area is ever visible.
	/// </summary>
	public static void Show(nint hwnd)
	{
		if (hwnd == nint.Zero)
		{
			return;
		}
		ShowWindow(hwnd, _showMaximized ? SwShowMaximized : SwShowNormal);
		UpdateWindow(hwnd);
		SetForegroundWindow(hwnd);
	}

	public static void Attach(Dx12Viewer viewer)
	{
		_viewer = viewer;
		viewer.SelectionChanged += ShowInspector;
	}

	/// <summary>
	/// Current client size. The swapchain must be created with this, not with the requested size:
	/// a restored placement can be a different size, and a mismatched swapchain presents the scene
	/// off-centre and clipped.
	/// </summary>
	public static (int Width, int Height) ClientSize(nint hwnd)
	{
		if (GetClientRect(hwnd, out RECT rect))
		{
			return (Math.Max(1, rect.right - rect.left), Math.Max(1, rect.bottom - rect.top));
		}
		return (1, 1);
	}

	/// <summary>Updates the window caption (used for the live FPS / camera readout).</summary>
	public static void SetTitle(string title)
	{
		if (_hwnd != nint.Zero)
		{
			SetWindowText(_hwnd, title);
		}
	}

	/// <summary>Drops the renderer reference but keeps the window (in-place island switch).</summary>
	public static void Detach() => _viewer = null;

	public static void Destroy(nint hwnd)
	{
		if (hwnd != nint.Zero)
		{
			DestroyWindow(hwnd);
		}
		_viewer = null;
	}

	private static bool _fullscreen;
	private static RECT _savedRect;
	private static nint _savedStyle;

	/// <summary>
	/// Toggles the engine-style borderless fullscreen: remove the frame and cover the monitor with
	/// <c>SetWindowPos</c>, and keep the display awake while active. This matches
	/// docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md (borderless, not DXGI exclusive fullscreen).
	/// </summary>
	public static bool ToggleBorderlessFullscreen() => SetBorderlessFullscreen(!_fullscreen);

	/// <summary>
	/// Sets the engine-style borderless fullscreen explicitly: remove the frame and cover the monitor
	/// with <c>SetWindowPos</c>, and keep the display awake while active. This matches
	/// docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md (borderless, not DXGI exclusive fullscreen).
	/// </summary>
	public static bool SetBorderlessFullscreen(bool on)
	{
		if (_hwnd == nint.Zero || on == _fullscreen)
		{
			return _fullscreen;
		}
		if (on)
		{
			_savedStyle = GetWindowLongPtr(_hwnd, GwlStyle);
			GetWindowRect(_hwnd, out _savedRect);
			nint monitor = MonitorFromWindow(_hwnd, MonitorDefaultToNearest);
			MONITORINFO info = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
			if (GetMonitorInfo(monitor, ref info))
			{
				SetWindowLongPtr(_hwnd, GwlStyle, (nint)((long)_savedStyle & ~(long)WsOverlappedWindow));
				SetWindowPos(_hwnd, nint.Zero, info.rcMonitor.left, info.rcMonitor.top,
					info.rcMonitor.right - info.rcMonitor.left,
					info.rcMonitor.bottom - info.rcMonitor.top,
					SwpNoZOrder | SwpFrameChanged);
			}
			SetThreadExecutionState(EsContinuous | EsDisplayRequired);
			_fullscreen = true;
		}
		else
		{
			SetWindowLongPtr(_hwnd, GwlStyle, _savedStyle);
			SetWindowPos(_hwnd, nint.Zero, _savedRect.left, _savedRect.top,
				_savedRect.right - _savedRect.left,
				_savedRect.bottom - _savedRect.top,
				SwpNoZOrder | SwpFrameChanged);
			SetThreadExecutionState(EsContinuous);
			_fullscreen = false;
		}
		return _fullscreen;
	}

	public static bool IsBorderlessFullscreen => _fullscreen;

	public static void SetDpiAware()
	{
		// Per-monitor v2 first (Windows 10 1703+). Under the dotnet host the legacy SetProcessDPIAware did
		// not take effect: at 150 % scaling a 1280x720 Resolution command produced an 853x480 client
		// area (measured 2026-11-07), i.e. the process stayed DPI-unaware and every size was scaled.
		try
		{
			if (SetProcessDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2))
			{
				Console.WriteLine("window   DPI awareness: per-monitor v2");
				return;
			}
		}
		catch (EntryPointNotFoundException)
		{
			// Older Windows: fall back below.
		}
		try
		{
			bool ok = SetProcessDPIAware();
			Console.WriteLine($"window   DPI awareness: legacy system-aware {(ok ? "set" : "NOT set (already fixed by the host)")}");
		}
		catch
		{
			// Already set by the host process; not fatal.
		}
	}

	private static nint WndProc(nint hwnd, uint message, nint wParam, nint lParam)
	{
		if (TryDarkMenuBar(hwnd, message, wParam, lParam, out nint menuResult))
		{
			return menuResult;
		}
		switch (message)
		{
			case WmClose:
				SavePlacement(hwnd);
				DestroyWindow(hwnd);
				return nint.Zero;
			case WmDestroy:
				SavePlacement(hwnd);
				PostQuitMessage(0);
				return nint.Zero;
			case WmEraseBkgnd: // the swapchain paints the client area
				return (nint)1;
			case WmInitMenuPopup:
				// Keyboard shortcuts (F1/F2/F3/F4/V/F11) change the same state as the menu but never went
				// through WM_COMMAND, so the check marks went stale. Refresh whenever a menu opens.
				RefreshMenuChecks();
				return DefWindowProc(hwnd, message, wParam, lParam);
			case WmCommand:
			{
				int command = LowWord(wParam);
				if (!HandleWindowCommand(command))
				{
					_viewer?.OnMenuCommand(command);
				}
				RefreshMenuChecks();
				return nint.Zero;
			}
			case WmLButtonDown:
				// Capture the mouse so the matching button-up arrives even when it is released over the
				// menu bar or outside the window; without it the camera stayed in drag mode.
				SetCapture(hwnd);
				_viewer?.OnMouseDown(0, LowWord(lParam), HighWord(lParam));
				return nint.Zero;
			case WmLButtonDblClk:
				_viewer?.OnDoubleClick(LowWord(lParam), HighWord(lParam));
				return nint.Zero;
			case WmRButtonDown:
				SetCapture(hwnd);
				_viewer?.OnMouseDown(1, LowWord(lParam), HighWord(lParam));
				return nint.Zero;
			case WmMButtonDown:
				SetCapture(hwnd);
				_viewer?.OnMouseDown(2, LowWord(lParam), HighWord(lParam));
				return nint.Zero;
			case WmLButtonUp:
			case WmRButtonUp:
			case WmMButtonUp:
				_viewer?.OnMouseUp();
				ReleaseCapture();
				return nint.Zero;
			case WmEnterMenuLoop: // a menu opened: end any drag so the scene does not jump after
			case WmCaptureChanged: // capture taken by a menu, a dialog or another window
			case WmKillFocus:
				_viewer?.OnMouseUp();
				return DefWindowProc(hwnd, message, wParam, lParam);
			case WmMouseMove:
				_viewer?.OnMouseMove(LowWord(lParam), HighWord(lParam));
				return nint.Zero;
			case WmMouseWheel:
			{
				// lParam is in screen coordinates; the log panel needs client ones to know it is under the cursor.
				POINT at = new() { X = LowWord(lParam), Y = HighWord(lParam) };
				ScreenToClient(hwnd, ref at);
				_viewer?.OnWheel((short)((long)wParam >> 16), at.X, at.Y);
				return nint.Zero;
			}
			case WmChar:
				if (_viewer?.PaletteOpen == true)
				{
					_viewer.OnPaletteChar((char)(long)wParam);
				}
				else
				{
					_viewer?.OnChar((char)(long)wParam);
				}
				return nint.Zero;
			case WmSize:
			{
				int width = LowWord(lParam);
				int height = HighWord(lParam);
				if (width > 0 && height > 0)
				{
					_viewer?.OnResize(width, height);
				}
				return nint.Zero;
			}
			case WmGetMinMaxInfo:
			{
				MINMAXINFO info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
				info.MinTrackSize.X = 640;
				info.MinTrackSize.Y = 360;
				Marshal.StructureToPtr(info, lParam, false);
				return nint.Zero;
			}
			case WmDpiChanged:
			{
				RECT suggested = Marshal.PtrToStructure<RECT>(lParam);
				SetWindowPos(hwnd, nint.Zero, suggested.left, suggested.top,
					suggested.right - suggested.left,
					suggested.bottom - suggested.top,
					SwpNoZOrder);
				return nint.Zero;
			}
			case WmKeyDown:
			{
				// lParam bit 30 = the key was already down (auto-repeat). Toggles must not flip on repeat.
				bool repeat = ((long)lParam & (1L << 30)) != 0;
				// Ctrl+K / Ctrl+P: the command palette over every menu command (viewer UI).
				if (!repeat && ((int)wParam is 0x4B or 0x50) && GetKeyState(0x11) < 0 && _viewer != null)
				{
					_viewer.OpenPalette(PaletteCommands());
					return nint.Zero;
				}
				// Ctrl+O: File > Open Game Folder. Ctrl+I: the palette filtered to File > Open Island.
				if (!repeat && (int)wParam == 0x4F && GetKeyState(0x11) < 0)
				{
					OpenGameFolder();
					return nint.Zero;
				}
				if (!repeat && (int)wParam == 0x49 && GetKeyState(0x11) < 0 && _viewer != null)
				{
					_viewer.OpenPalette(PaletteCommands(), "Open Island ");
					return nint.Zero;
				}
				// Esc closes the window unless the log panel's search box or selection takes it.
				if ((int)wParam == VkEscape && _viewer?.ConsumesEscape != true)
				{
					if (!repeat)
					{
						DestroyWindow(hwnd);
					}
				}
				else
				{
					_viewer?.OnKeyDown((int)wParam, repeat);
				}
				return nint.Zero;
			}
			default:
				return DefWindowProc(hwnd, message, wParam, lParam);
		}
	}

	private static int LowWord(nint value) => (short)((long)value & 0xFFFF);

	private static int HighWord(nint value) => (short)(((long)value >> 16) & 0xFFFF);
}
