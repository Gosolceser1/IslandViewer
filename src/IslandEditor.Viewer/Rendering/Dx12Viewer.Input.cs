using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

namespace IslandEditor.Viewer;

/// <summary>Interactive message loop, mouse/keyboard/menu handling and Win32 message interop.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Stops the render loop (used by the WPF host when its window closes).</summary>
	public void Stop() => _running = false;

	private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _wpfInput = new();

	/// <summary>
	/// Queues one input action from a host thread for the render thread to apply before its next
	/// frame. WPF delivers input on the dispatcher thread; the camera is stepped on the render
	/// thread, so the two must not touch it concurrently.
	/// </summary>
	public void PostInput(Action action) => _wpfInput.Enqueue(action);

	private void DrainHostInput()
	{
		while (_wpfInput.TryDequeue(out Action? action))
		{
			action();
		}
	}

	/// <summary>
	/// The WPF presentation loop. There is no message pump here: the WPF dispatcher owns input, and
	/// <see cref="D3DImagePresenter.Present"/> marshals the frame onto that dispatcher. The loop
	/// waits for its own frame fence before the D3D11 copy reads the D3D12 output, which is the
	/// synchronization the two APIs do not share.
	/// </summary>
	public void RunWpf(WaitHandle? framePacing = null)
	{
		if (_presenter == null)
		{
			throw new InvalidOperationException("RunWpf requires the viewer to be created with a D3DImage");
		}
		Stopwatch timer = Stopwatch.StartNew();
		double last = timer.Elapsed.TotalSeconds;
		int frame = _frameIndex;
		int pendingSlot = -1;
		ulong pendingFence = 0;
		while (_running)
		{
			// WPF composes at its own rate; rendering faster only queues dispatcher work that is
			// thrown away. The host signals this once per CompositionTarget.Rendering.
			if (framePacing != null && !framePacing.WaitOne(100))
			{
				continue;
			}
			double now = timer.Elapsed.TotalSeconds;
			float deltaSeconds = (float)Math.Clamp(now - last, 0.0, 0.1);
			last = now;
			DrainHostInput();
			_camera.Update(deltaSeconds);
			WaitForFenceValue(_frameFenceValues[frame]);
			_frameIndex = frame;
			_presentSlot = frame % D3DImagePresenter.Slots;
			RecordFrame(screenshot: false);
			ulong value = SubmitFrame();
			_frameFenceValues[frame] = value;

			// Present the previous frame, not this one: by now its fence has had a whole frame to
			// complete, so the D3D11 copy almost never waits on the GPU.
			if (pendingSlot >= 0)
			{
				WaitForFenceValue(pendingFence);
				_presenter.Present(pendingSlot);
			}
			pendingSlot = _presentSlot;
			pendingFence = value;
			frame = (frame + 1) % FrameCount;
			double after = timer.Elapsed.TotalSeconds;
			_fpsFrames++;
			if (after - _fpsStart >= 0.5)
			{
				_fps = _fpsFrames / (after - _fpsStart);
				_fpsFrames = 0;
				_fpsStart = after;
				Console.WriteLine($"present  {_fps:0} fps through WPF D3DImage at {_presenter.Width}x{_presenter.Height} (D3D12 render + D3D11/D3D9 bridge, {D3DImagePresenter.Slots}-slot ping-pong)");
			}
		}
	}

	public void RunInteractive()
	{		Stopwatch timer = Stopwatch.StartNew();
		double last = timer.Elapsed.TotalSeconds;
		while (_running)
		{
			// Input first, then the camera, so this frame shows this frame's mouse/keys (the camera
			// used to update before the pump and showed input one frame late).
			while (PeekMessage(out MSG message, nint.Zero, 0, 0, 1))
			{
				if (message.message == 0x0012)
				{
					_running = false;
					break;
				}
				TranslateMessage(ref message);
				DispatchMessage(ref message);
			}
			if (!_running)
			{
				break;
			}
			double now = timer.Elapsed.TotalSeconds;
			float deltaSeconds = (float)Math.Clamp(now - last, 0.0, 0.1);
			last = now;
			_camera.Update(deltaSeconds);
			// The window is the authority on size, not the swapchain. A WM_SIZE that arrives before
			// Attach (or a DPI/maximise change during the load) leaves the two out of step, and a
			// swapchain smaller than the client presents the frame into a corner of the window with
			// the rest left as the DWM's stale content. Resync every frame; OnResize early-returns
			// when the sizes already agree, so this costs two GetClientRect calls per frame.
			(int clientWidth, int clientHeight) = Win32Window.ClientSize(_hwnd);
			if (clientWidth != _width || clientHeight != _height)
			{
				DebugLog.Engine(LogModule.Rd3d, "CRenderInterface::RunInteractive", LogLevel.Notice,
					$"window   client {clientWidth}x{clientHeight} != render {_width}x{_height}: resizing the swap chain and the size-dependent targets");
				OnResize(clientWidth, clientHeight);
			}
			int frame = (int)_swapChain.CurrentBackBufferIndex;
			WaitForFenceValue(_frameFenceValues[frame]);
			_frameIndex = frame;
			RecordFrame(screenshot: false);
			ulong value = SubmitFrame();
			_frameFenceValues[frame] = value;
			_swapChain.Present(_vsync ? 1u : 0u, PresentFlags.None);
			double after = timer.Elapsed.TotalSeconds;
			_fpsFrames++;
			if (after - _fpsStart >= 0.5)
			{
				double fps = _fpsFrames / (after - _fpsStart);
				_fps = fps;
				_frameMs = 1000.0 / Math.Max(fps, 0.001);
				_fpsFrames = 0;
				_fpsStart = after;
				Win32Window.SetTitle($"Island Viewer — {fps:0} fps — dist {_camera.Distance:0} — {_propScene?.Instances.Count ?? 0:N0} props — {DebugLog.FailureCount} omission(s)");
			}
			// No Thread.Sleep(1) here: at the default 15.6 ms timer resolution it slept up to a whole
			// frame at random, which was the stutter. Present (v-sync) and the fence wait pace the loop.
		}
	}

	public void OnMouseDown(int button, int x, int y)
	{
		// The log panel's bottom-right corner is a resize handle (viewer rule): drag it and the panel
		// keeps the size, showing more rows, instead of the fixed 8-row shape.
		const int handle = 22;
		if (_logVisible && button == 0
			&& x >= _logPanelRight - handle && x <= _logPanelRight + 4
			&& y >= _logPanelBottom - handle && y <= _logPanelBottom + 4)
		{
			_logResizing = true;
			_drag = false;
			_dragButton = -1;
			_logPanelWidth = Math.Max(200f, _logPanelRight - _logPanelLeft);
			_logPanelHeight = Math.Max(4 * TextAtlas.CellHeight + 24f, _logPanelBottom - _logPanelTop);
			_lastMouseX = x;
			_lastMouseY = y;
			_pressX = x;
			_pressY = y;
			_pressMoved = true;
			return;
		}
		_drag = true;
		_dragButton = button;
		_lastMouseX = x;
		_lastMouseY = y;
		_pressX = x;
		_pressY = y;
		_pressMoved = false;
	}

	public void OnMouseUp()
	{
		if (_logResizing)
		{
			_logResizing = false;
			Log.Info("log.panel", $"log panel {_logPanelWidth:0}x{_logPanelHeight:0} (drag the bottom-right corner to resize; it keeps this size)");
			return;
		}
		bool click = _drag && _dragButton == 0 && !_pressMoved;
		_drag = false;
		_dragButton = -1;
		if (click)
		{
			SelectAt(_pressX, _pressY);
		}
	}

	private int _pressX;
	private int _pressY;

	/// <summary>The cursor left the press point by more than <see cref="ClickSlopPixels"/>: an orbit, not a click.</summary>
	private bool _pressMoved;

	/// <summary>Viewer input rule: hand jitter allowed between press and release of a click.</summary>
	private const int ClickSlopPixels = 3;

	/// <summary>Raised on the render thread with the full text for whatever was clicked.</summary>
	public event Action<string>? SelectionChanged;

	/// <summary>Picks what is under the cursor, nearest first, and publishes everything known about it.</summary>
	private void SelectAt(int x, int y)
	{
		if (!TryCursorRay(x, y, out Vector3 origin, out Vector3 direction))
		{
			return;
		}
		bool onTerrain = TryPickTerrain(origin, direction, out float terrainDistance);
		ObjectInspector.Hit? hit = _propScene == null ? null : ObjectInspector.Pick(_propScene, origin, direction, onTerrain ? terrainDistance : float.MaxValue);
		if (hit is { } picked)
		{
			IslandPropInstance instance = _propScene!.Instances[picked.InstanceIndex];
			Console.WriteLine($"select   instance {picked.InstanceIndex} {_propScene.Models[instance.FileIndex].DeclaredPath} at ({instance.Position.X:0.##}, {instance.Position.Y:0.##}, {instance.Position.Z:0.##})");
			SelectionChanged?.Invoke(ObjectInspector.Describe(_propScene, picked.InstanceIndex));
		}
		else if (onTerrain)
		{
			Vector3 point = origin + direction * terrainDistance;
			Console.WriteLine($"select   terrain ({point.X:0.##}, {point.Y:0.##}, {point.Z:0.##})");
			SelectionChanged?.Invoke(ObjectInspector.DescribeTerrain(point));
		}
	}

	public void OnMouseMove(int x, int y)
	{
		if (_logResizing)
		{
			_logPanelWidth = Math.Max(200f, x - _logPanelLeft);
			_logPanelHeight = Math.Max(4 * TextAtlas.CellHeight + 24f, y - _logPanelTop);
			_logVersion = -1; // rebuild the panel now so the rows follow the drag
			return;
		}
		if (!_drag)
		{
			return;
		}
		_pressMoved |= Math.Abs(x - _pressX) > ClickSlopPixels || Math.Abs(y - _pressY) > ClickSlopPixels;
		int deltaX = x - _lastMouseX;
		int deltaY = y - _lastMouseY;
		if (_dragButton == 0)
		{
			_camera.Orbit(deltaX, deltaY);
		}
		else
		{
			_camera.Pan(deltaX, deltaY, _height);
		}
		_lastMouseX = x;
		_lastMouseY = y;
	}

	/// <summary>Keyboard: WASD/arrows pan, Q/E zoom, R resets the framing.</summary>
	/// <param name="repeat">The key was already down (auto-repeat). Movement keys repeat; toggles do
	/// not, otherwise holding F1/F11/V flips the state on every repeat and the panel flickers.</param>
	public void OnKeyDown(int key, bool repeat = false)
	{
		bool isToggle = key is 0x7A or 0x56 or 0x70 or 0x71 or 0x72 or 0x73 or 0x74 or 0x20 or 0x43 or 0x52;
		if (repeat && isToggle)
		{
			return;
		}
		switch (key)
		{
			case 0x52: // R
				_camera.Reset();
				break;
			case 0x51: // Q
				_camera.Zoom(-2f);
				break;
			case 0x45: // E
				_camera.Zoom(2f);
				break;
			case 0x57: // W
			case 0x26: // up
				_camera.PanSteps(0f, 1f);
				break;
			case 0x53: // S
			case 0x28: // down
				_camera.PanSteps(0f, -1f);
				break;
			case 0x41: // A
			case 0x25: // left
				_camera.PanSteps(-1f, 0f);
				break;
			case 0x44: // D
			case 0x27: // right
				_camera.PanSteps(1f, 0f);
				break;
			case 0x7A: // F11
				ToggleFullscreen();
				break;
			case 0x56: // V
				_vsync = !_vsync;
				break;
			case 0x70: // F1 (same as View > Log panel)
				_logVisible = !_logVisible;
				_logVersion = -1;
				break;
			case 0x71: // F2
				_logShowAll = !_logShowAll;
				_logVersion = -1;
				break;
			case 0x72: // F3 - cycle the module filter: all, rd3d, rdsdk, ... rdnet
				{
					// all -> first module -> ... -> last module -> all, over the enum as declared.
					LogModule[] modules = Enum.GetValues<LogModule>();
					int next = DebugLog.ModuleFilter is { } current ? Array.IndexOf(modules, current) + 1 : 0;
					DebugLog.ModuleFilter = next < modules.Length ? modules[next] : null;
				}
				_logScroll = 0;
				_logVersion = -1;
				break;
			case 0x74: // F5 - grouped-by-subsystem view of the log panel
				_logGrouped = !_logGrouped;
				_logScroll = 0;
				_logVersion = -1;
				break;
			case 0x73: // F4 - failure highlighting (FailureMarkers.cs), off by default
				FailureMarkers.Enabled = !FailureMarkers.Enabled;
				_lastDrawnMarkers = -1;
				Console.WriteLine(FailureMarkers.Enabled
					? "failure  markers on: the shipped failure_mesh.rdm box is drawn where the prop loader reported a missing asset"
					: "failure  markers off");
				DebugLog.Engine(
					LogModule.Rd3d,
					"CRenderInterface::SetFailureHighlighting",
					LogLevel.Notice,
					FailureMarkers.Enabled ? "failure markers on" : "failure markers off");
				break;
			case 0x20: // Space - freeze the panel, the sinks keep recording
				DebugLog.Paused = !DebugLog.Paused;
				_logVersion = -1;
				break;
			case 0x43: // C - clear the panel history
				DebugLog.Clear();
				_logScroll = 0;
				_logVersion = -1;
				break;
			case 0x21: // PageUp - hold the panel at the current tail, then scroll back
			{
				int count = DebugLog.Snapshot().Count;
				int tailStart = Math.Max(0, count - 8);
				_logScroll = _logFollow ? Math.Max(0, tailStart - 5) : Math.Max(0, _logScroll - 5);
				_logFollow = false;
				_logVersion = -1;
				break;
			}
			case 0x22: // PageDown
				_logScroll += 5;
				if (_logScroll >= DebugLog.Snapshot().Count)
				{
					_logFollow = true;
					_logScroll = 0;
				}
				_logVersion = -1;
				break;
		}
	}

	/// <summary>In-scene log panel state, so the menu can show a check mark.</summary>
	public bool LogPanelVisible => _logVisible;

	/// <summary>True when the panel is filtered to failures only.</summary>
	public bool ShowFailuresOnly => !_logShowAll;

	public bool ShowGrouped => _logGrouped;

	/// <summary>Vertical sync state, so the menu can show a check mark.</summary>
	public bool VSync => _vsync;

	/// <summary>Switches v-sync (viewer state; the shipped data carries no active value).</summary>
	public void SetVSync(bool on) => _vsync = on;

	/// <summary>
	/// Selects the shipped <c>enginesettings</c> QualityLevel whose ObjectViewDistance /
	/// PropFadeDistanceMultiplier / MinimumObjectSizeInPixels the prop cull reads every frame.
	/// </summary>
	public void SetViewDistanceTier(int tier)
	{
		if (tier < 0 || tier >= EngineQualitySettings.TierOrder.Length)
		{
			return;
		}
		_viewDistanceTier = tier;
		_cullParametersLogged = false;
		DebugLog.Engine(
			LogModule.Rd3d,
			"CIslandViewer::Configure",
			LogLevel.Notice,
			$"view distance QualityLevel{tier} ({EngineQualitySettings.TierOrder[tier]}) selected: the prop cull uses its ObjectViewDistance / PropFadeDistanceMultiplier / MinimumObjectSizeInPixels from this frame");
	}

	/// <summary>
	/// Selects a shipped quality tier by name. The prop cull follows immediately; the terrain LOD
	/// start level was chosen at build time and is not rebuilt.
	/// </summary>
	public void SetQualityTier(string tier)
	{
		TerrainBuilder.QualityTier = tier;
		_cullParametersLogged = false;
		DebugLog.Engine(
			LogModule.Rd3d,
			"CIslandViewer::Configure",
			LogLevel.Notice,
			$"quality preset {tier} selected: prop view distance and screen-size culling use it from this frame; the terrain LOD level was chosen at startup and is not rebuilt");
	}

	/// <summary>
	/// The enginesettings QualityLevel the prop cull uses (Rendering &gt; View Distance). Starts at the
	/// preset's tier; the menu can change it live.
	/// </summary>
	public int? ViewDistanceTier => _viewDistanceTier ?? TerrainBuilder.Quality?.IndexOfTier(TerrainBuilder.QualityTier ?? EngineQualitySettings.TierOrder[^1]);

	private int? _viewDistanceTier;

	/// <summary>
	/// Menu commands. Every id maps to a control the viewer already had on a key, so the menu is a
	/// second way to reach existing behaviour rather than a new code path.
	/// </summary>
	public void OnMenuCommand(int id)
	{
		switch (id)
		{
			case Win32Window.IdExit:
				_running = false;
				break;
			case Win32Window.IdLogPanel:
				_logVisible = !_logVisible;
				_logVersion = -1;
				break;
			case Win32Window.IdFailuresOnly:
				_logShowAll = !_logShowAll;
				_logVersion = -1;
				break;
			case Win32Window.IdLogGrouped:
				_logGrouped = !_logGrouped;
				_logScroll = 0;
				_logVersion = -1;
				break;
			case Win32Window.IdFullscreen:
				ToggleFullscreen();
				break;
			case Win32Window.IdVsync:
				SetVSync(!VSync);
				break;
			case Win32Window.IdFailureMarkers:
				// Same path as F4: the menu used to flip the flag only, without the log line and
				// without resetting the drawn-marker count.
				OnKeyDown(0x73);
				break;
			case Win32Window.IdModuleAll:
				DebugLog.ModuleFilter = null;
				_logScroll = 0;
				_logVersion = -1;
				break;
			case Win32Window.IdOpenLog:
				OpenLogFile();
				break;
			case Win32Window.IdAbout:
				LogAbout();
				break;
			case Win32Window.IdShowSettings:
				ShowSettings();
				break;
			default:
				if (id >= Win32Window.IdModuleBase && id < Win32Window.IdModuleBase + Enum.GetValues<LogModule>().Length)
				{
					DebugLog.ModuleFilter = (LogModule)(id - Win32Window.IdModuleBase);
					_logScroll = 0;
					_logVersion = -1;
				}
				else if (id >= Win32Window.IdLevelBase && id < Win32Window.IdLevelBase + Enum.GetValues<LogLevel>().Length)
				{
					DebugLog.Threshold = (LogLevel)(id - Win32Window.IdLevelBase);
					_logVersion = -1;
				}
				else if (id >= Win32Window.IdViewDistanceBase && id < Win32Window.IdViewDistanceBase + EngineQualitySettings.TierOrder.Length)
				{
					SetViewDistanceTier(id - Win32Window.IdViewDistanceBase);
				}
				else if (id >= Win32Window.IdQualityBase && id < Win32Window.IdQualityBase + EngineQualitySettings.TierOrder.Length)
				{
					SetQualityTier(EngineQualitySettings.TierOrder[id - Win32Window.IdQualityBase]);
				}
				break;
		}
	}

	private static void OpenLogFile()
	{
		if (DebugLog.LogFilePath is not { Length: > 0 } path || !File.Exists(path))
		{
			// Say so instead of a click that appears to do nothing.
			Console.WriteLine($"NOT FOUND  log file: {DebugLog.LogFilePath ?? "(no file sink in this run)"}");
			return;
		}
		try
		{
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
		}
		catch (System.ComponentModel.Win32Exception exc)
		{
			Console.WriteLine($"NOT FOUND  no program is associated with .log files ({exc.Message}); the log is at {path}");
		}
	}

	private void LogAbout()
	{
		DebugLog.Engine(
			LogModule.Rdsdk,
			"CIslandViewer::Input",
			LogLevel.Notice,
			$"about: session {DebugLog.SessionId}  log {DebugLog.LogFilePath ?? "(no sink)"}  threshold {DebugLog.LevelName(DebugLog.Threshold).Trim()}  module {DebugLog.ModuleFilter?.ToString() ?? "all"}");
	}

	/// <summary>
	/// Dumps the shipped settings table. All values come from
	/// <c>data/config/engine/enginesettings/default.xml</c> in <c>maindata</c>; engine.ini selects the
	/// preset and its per-row options, the tier table itself is that XML.
	/// </summary>
	private static void ShowSettings()
	{
		EngineQualitySettings? quality = TerrainBuilder.Quality;
		if (quality == null)
		{
			DebugLog.Engine(
				LogModule.Rdsdk,
				"CIslandViewer::Configure",
				LogLevel.Error,
				"NOT FOUND  data/config/engine/enginesettings/default.xml (shipped quality tiers)");
			return;
		}
		DebugLog.Engine(
			LogModule.Rdsdk,
			"CIslandViewer::Configure",
			LogLevel.Notice,
			$"settings  {quality.TierCount} shipped quality tier(s) from data/config/engine/enginesettings/default.xml; engine.ini selects the preset and its per-row options (VSYNC, Anti-Aliasing, Texture, Terrain), the tier table itself is this XML");
		for (int tier = 0; tier < quality.TierCount; tier++)
		{
			DebugLog.Engine(LogModule.Rdsdk, "CIslandViewer::Configure", LogLevel.Notice, $"quality   {quality.Describe(tier)}");
		}
	}

	private void ToggleFullscreen()
	{
		bool fullscreen = Win32Window.ToggleBorderlessFullscreen();
		DebugLog.Engine(
			LogModule.Rd3d,
			"COutputWindow::SetFullscreen",
			LogLevel.Notice,
			fullscreen
				? "borderless fullscreen on: frame removed, monitor-sized client, display kept awake"
				: "borderless fullscreen off: windowed frame and saved rect restored");
	}

	/// <summary>
	/// Double-click picking: unproject the cursor into a world ray and take the nearest terrain
	/// triangle hit (Möller–Trumbore). The camera then focuses on that point, which is what an
	/// island editor needs to inspect a spot. Nothing is invented: the hit is the shipped geometry.
	/// </summary>
	public void OnDoubleClick(int x, int y)
	{
		if (TryCursorRay(x, y, out Vector3 origin, out Vector3 direction) && TryPickTerrain(origin, direction, out float distance))
		{
			Vector3 hit = origin + direction * distance;
			_camera.Focus(hit);
			Console.WriteLine($"focus    ({hit.X:0.##}, {hit.Y:0.##}, {hit.Z:0.##})");
		}
	}

	/// <summary>The world-space ray through a window pixel.</summary>
	private bool TryCursorRay(int x, int y, out Vector3 origin, out Vector3 direction)
	{
		origin = direction = Vector3.Zero;
		if (_width <= 0 || _height <= 0 || !Matrix4x4.Invert(_camera.ViewProjection((float)_width / _height), out Matrix4x4 inverse))
		{
			return false;
		}
		float ndcX = 2f * x / _width - 1f;
		float ndcY = 1f - 2f * y / _height;
		Vector4 near = Vector4.Transform(new Vector4(ndcX, ndcY, 0f, 1f), inverse);
		Vector4 far = Vector4.Transform(new Vector4(ndcX, ndcY, 1f, 1f), inverse);
		if (MathF.Abs(near.W) < 1e-8f || MathF.Abs(far.W) < 1e-8f)
		{
			return false;
		}
		origin = new(near.X / near.W, near.Y / near.W, near.Z / near.W);
		direction = Vector3.Normalize(new Vector3(far.X / far.W, far.Y / far.W, far.Z / far.W) - origin);
		return true;
	}

	/// <summary>Nearest shipped terrain triangle along the ray.</summary>
	private bool TryPickTerrain(Vector3 origin, Vector3 direction, out float distance)
	{
		distance = float.MaxValue;
		if (_terrain == null)
		{
			return false;
		}
		for (int i = 0; i + 2 < _terrain.Indices.Length; i += 3)
		{
			Vector3 a = _terrain.Vertices[_terrain.Indices[i]].Position;
			Vector3 b = _terrain.Vertices[_terrain.Indices[i + 1]].Position;
			Vector3 c = _terrain.Vertices[_terrain.Indices[i + 2]].Position;
			if (RayTriangle(origin, direction, a, b, c, out float t) && t < distance)
			{
				distance = t;
			}
		}
		return distance < float.MaxValue;
	}

	private static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float t)
	{
		t = 0f;
		Vector3 edge1 = b - a;
		Vector3 edge2 = c - a;
		Vector3 p = Vector3.Cross(direction, edge2);
		float determinant = Vector3.Dot(edge1, p);
		if (MathF.Abs(determinant) < 1e-7f)
		{
			return false;
		}
		float inverse = 1f / determinant;
		Vector3 toOrigin = origin - a;
		float u = Vector3.Dot(toOrigin, p) * inverse;
		if (u < 0f || u > 1f)
		{
			return false;
		}
		Vector3 q = Vector3.Cross(toOrigin, edge1);
		float v = Vector3.Dot(direction, q) * inverse;
		if (v < 0f || u + v > 1f)
		{
			return false;
		}
		t = Vector3.Dot(edge2, q) * inverse;
		return t > 1e-4f;
	}

	public void OnWheel(int delta)
	{
		_camera.Zoom(delta / 120f);
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MSG
	{
		public nint hwnd;
		public uint message;
		public nint wParam;
		public nint lParam;
		public uint time;
		public int x;
		public int y;
	}

	[DllImport("user32.dll")]
	private static extern bool PeekMessage(out MSG message, nint hwnd, uint filterMin, uint filterMax, uint remove);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref MSG message);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref MSG message);
}
