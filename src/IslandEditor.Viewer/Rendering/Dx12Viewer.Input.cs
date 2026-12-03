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

using IslandEditor.Core.Logging;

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
		LogFpsCapDefault();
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
			DrainInspectorRequests();
			// The input above moved the goal; the engine's terrain rule refuses a goal before the camera eases toward it.
			ApplyCameraTerrainConstraint();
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
			PaceFrame();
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
	{
		try
		{
			RunInteractiveLoop();
		}
		catch (SharpGenException exception) when (IsDeviceLostCode(exception.HResult) || CheckDeviceRemoved("frame loop"))
		{
			// Viewer rule (D3D12 API contract; the engine has no recovery path to copy): report, stop
			// touching the device, and let the caller exit non-zero. No recreate.
			CheckDeviceRemoved($"frame loop: {exception.Message.Split('\n')[0].Trim()}");
			if (!DeviceLost)
			{
				throw;
			}
		}
	}

	/// <summary>--menu-script: ';'-separated WM_COMMAND ids, "palette" (every palette row that neither relaunches nor opens a modal), "remove-device".</summary>
	public static string? MenuScript { get; set; }

	/// <summary>Viewer test rule: frames between two scripted commands, so each one renders before the next.</summary>
	private const int MenuScriptFrameGap = 30;

	private List<string>? _menuSteps;
	private int _menuStep;
	private int _menuFrame;

	private static bool ScriptSafe(int id) =>
		id != Win32Window.IdExit && id < Win32Window.IdIslandBase
		&& !(id >= Win32Window.IdQualityBase && id < Win32Window.IdQualityBase + 10)
		&& !(id >= Win32Window.IdTextureBase && id < Win32Window.IdShaderBase + 10)
		&& id is not (Win32Window.IdOpenLog or Win32Window.IdAbout or Win32Window.IdOpenGameFolder or Win32Window.IdShowSettings);

	private void StepMenuScript()
	{
		if (MenuScript == null)
		{
			return;
		}
		if (_menuSteps == null)
		{
			_menuSteps = [];
			foreach (string token in MenuScript.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				if (token == "palette")
				{
					foreach (Win32Window.PaletteCommand command in Win32Window.PaletteCommands())
					{
						if (ScriptSafe(command.Id))
						{
							_menuSteps.Add(command.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + command.Path);
						}
						else
						{
							Console.WriteLine($"menu     script: skipped {command.Id} {command.Path} (relaunches, exits or opens a modal)");
						}
					}
				}
				else
				{
					_menuSteps.Add(token);
				}
			}
			Console.WriteLine($"menu     script: {_menuSteps.Count} step(s), one every {MenuScriptFrameGap} frame(s)");
		}
		if (++_menuFrame < MenuScriptFrameGap)
		{
			return;
		}
		_menuFrame = 0;
		if (_menuStep >= _menuSteps.Count)
		{
			Console.WriteLine($"PASS  menu script: {_menuSteps.Count} step(s) ran; closing");
			MenuScript = null;
			_running = false;
			return;
		}
		string step = _menuSteps[_menuStep++];
		if (step == "remove-device")
		{
			ForceRemoveDevice();
			return;
		}
		string[] parts = step.Split('|', 2);
		int id = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
		Console.WriteLine($"menu     script step {_menuStep}/{_menuSteps.Count}: WM_COMMAND {id} {(parts.Length > 1 ? parts[1] : "")}");
		Win32Window.PostCommand(id);
	}

	private void RunInteractiveLoop()
	{
		LogFpsCapDefault();
		Stopwatch timer = Stopwatch.StartNew();
		double last = timer.Elapsed.TotalSeconds;
		while (_running)
		{
			StepMenuScript();
			if (!_running)
			{
				break;
			}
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
			DrainInspectorRequests();
			// The input above moved the goal; the engine's terrain rule refuses a goal before the camera eases toward it.
			ApplyCameraTerrainConstraint();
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
			PaceFrame();
			double after = timer.Elapsed.TotalSeconds;
			_fpsFrames++;
			if (after - _fpsStart >= 0.5)
			{
				double fps = _fpsFrames / (after - _fpsStart);
				_fps = fps;
				_frameMs = 1000.0 / Math.Max(fps, 0.001);
				_fpsFrames = 0;
				_fpsStart = after;
				Win32Window.SetTitle(WindowTitle(fps));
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
		if (button == 0 && y >= _statusBarTop && _statusBarTop > 0f)
		{
			// Status bar click opens the log panel (same as F1 when it is closed).
			_logVisible = true;
			_logVersion = -1;
			return;
		}
		if (button == 0 && OnLogPanelClick(x, y))
		{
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
	public event Action<IReadOnlyList<InfoEntry>>? SelectionChanged;

	/// <summary>Picks what is under the cursor, nearest first, and publishes everything known about it.</summary>
	/// <summary>Describes and publishes one prop instance (a click, or a jump requested from the Object Info window).</summary>
	private void SelectInstance(int index, float distance)
	{
		if (_propScene == null || (uint)index >= (uint)_propScene.Instances.Count)
		{
			return;
		}
		IslandPropInstance instance = _propScene.Instances[index];
		_statusSelection = Path.GetFileNameWithoutExtension(_propScene.Models[instance.FileIndex].DeclaredPath);
		Console.WriteLine($"select   instance {index} {_propScene.Models[instance.FileIndex].DeclaredPath} at ({instance.Position.X:0.##}, {instance.Position.Y:0.##}, {instance.Position.Z:0.##})");
		IReadOnlyList<InfoEntry> described = ObjectInspector.DescribeEntries(_propScene, index, path => _textureReader?.Invoke(path) != null, distance, InspectorDefines(index));
		if (_textureReader is { } reader)
		{
			described = ObjectConfigInspector.Append(described, _propScene.Models[instance.FileIndex].DescriptorPath, reader);
		}
		described = AppendRenderState(described, index);
		described = AppendGround(described, instance);
		// Everything the object comes with, from its own declared documents, judged by this run's trace.
		string root = _propScene.Models[instance.FileIndex].DescriptorPath ?? _propScene.Models[instance.FileIndex].DeclaredPath;
		described = LiveTrace.AppendDependencies(described, root, _textureReader);
		PublishSelection(Provenance.Tag(LiveTrace.Append(described)));
	}

	/// <summary>
	/// Runs the Object Info window's queued requests on the frame thread (the window lives on its own STA thread,
	/// so it never touches the scene, camera or data source itself).
	/// </summary>
	private void DrainInspectorRequests()
	{
		while (ObjectInfoWindow.Requests.TryDequeue(out ObjectInfoWindow.Request request))
		{
			if (_propScene == null || (uint)request.Instance >= (uint)_propScene.Instances.Count)
			{
				request.Report?.Invoke("not available");
				continue;
			}
			IslandPropInstance instance = _propScene.Instances[request.Instance];
			switch (request.Action)
			{
				case ObjectInfoWindow.RequestAction.Focus:
					_camera.Focus(new Vector3(instance.Position.X, instance.Position.Y, instance.Position.Z));
					break;
				case ObjectInfoWindow.RequestAction.Isolate:
					_isolatedInstance = _isolatedInstance == request.Instance ? -1 : request.Instance;
					Console.WriteLine(_isolatedInstance < 0 ? "isolate  off: every instance draws" : $"isolate  instance {_isolatedInstance}: every other prop instance is skipped (viewer debug view)");
					break;
				case ObjectInfoWindow.RequestAction.Extract when request.Path is { Length: > 0 } path:
					request.Report?.Invoke(ExtractForInspector(path));
					break;
			}
			if (request.Action is ObjectInfoWindow.RequestAction.Select or ObjectInfoWindow.RequestAction.Focus)
			{
				SelectInstance(request.Instance, 0f);
			}
		}
	}

	/// <summary>
	/// GROUND: the terrain the viewer built under the object (a vertical ray through the same terrain mesh a click
	/// picks), the object's height above it and the instance's AdaptTerrainHeight flag. The ray starts at the higher of
	/// the object and the camera (viewer rule: no typed height). The material cell and grit/cliff coverage at the point are sampled from the loaded MaterialIDs2 / coverage maps.
	/// </summary>
	private IReadOnlyList<InfoEntry> AppendGround(IReadOnlyList<InfoEntry> entries, IslandPropInstance instance)
	{
		List<InfoEntry> result = new(entries) { InfoEntry.Section("GROUND") };
		Vector3 at = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
		Vector3 origin = at with { Y = MathF.Max(at.Y, _camera.Position.Y) };
		if (TryPickTerrain(origin, -Vector3.UnitY, out float distance))
		{
			float ground = origin.Y - distance;
			result.Add(InfoEntry.Derived("terrain height", FormattableString.Invariant($"{ground:0.###}   object {at.Y:0.###}   above ground {at.Y - ground:0.###}"), "downward ray against the built terrain mesh"));
		}
		else
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "terrain height", "no built terrain under the object (ray from above missed)", "frame"));
		}
		result.Add(InfoEntry.Island("adapt terrain height", instance.AdaptTerrainHeight ? "yes" : "no", "the placement's AdaptTerrainHeight"));
		if (_terrain is { } terrain)
		{
			bool inside = at.X >= 0f && at.Z >= 0f && at.X < terrain.GridWorldX && at.Z < terrain.GridWorldZ;
			AppendTerrainMaterial(result, terrain, at, inside);
			AppendTerrainCoverage(result, terrain, at, inside);
		}
		return result;
	}

	/// <summary>Instance the Isolate action keeps (viewer debug view); -1 draws everything.</summary>
	private int _isolatedInstance = -1;

	/// <summary>Writes one archive file to %TEMP%\IslandEditor\inspect\ and opens it (Open .cfg); returns the link text.</summary>
	private string ExtractForInspector(string path)
	{
		byte[]? bytes = _textureReader?.Invoke(path);
		if (bytes == null)
		{
			Console.WriteLine($"NOT FOUND extract: {path} is not in the data source");
			return "not in archive";
		}
		string target = InspectorExtractPath(path);
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			File.WriteAllBytes(target, bytes);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
		{
			Console.WriteLine($"NOT FOUND  extract: {path} could not be written to {target} ({exception.Message})");
			return "extract failed";
		}
		Console.WriteLine($"extract  {path} ({bytes.Length:N0} B) -> {target}");
		return OpenInspectorFile(target);
	}

	/// <summary>
	/// Where <c>Open .cfg</c> writes an archive path: the archive path under the run-independent inspect
	/// folder, so the file keeps its game name and sits beside the textures the same action extracts.
	/// </summary>
	internal static string InspectorExtractPath(string path) =>
		Path.Combine(Path.GetTempPath(), "IslandEditor", "inspect", path.Replace('\\', '/').TrimStart('/'));

	/// <summary>
	/// Opens the extracted document with the program the OS associates with it. This is the action the
	/// link promises; revealing the file in Explorer (<c>/select</c>) only showed where it was written.
	/// Returns the short outcome the Object Info link shows.
	/// </summary>
	private static string OpenInspectorFile(string target)
	{
		try
		{
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
			Console.WriteLine($"open     {target} with the program associated with {Path.GetExtension(target)} files");
			return "opened";
		}
		catch (System.ComponentModel.Win32Exception exception)
		{
			Console.WriteLine($"NOT FOUND  open .cfg: no program is associated with {Path.GetExtension(target)} files ({exception.Message}); selecting {target} in Explorer instead");
			try
			{
				System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
				return "selected in Explorer";
			}
			catch (System.ComponentModel.Win32Exception fallback)
			{
				Console.WriteLine($"NOT FOUND  open .cfg: Explorer could not show {target} ({fallback.Message})");
				return "could not open";
			}
		}
	}

	private void SelectAt(int x, int y)
	{
		if (!TryCursorRay(x, y, out Vector3 origin, out Vector3 direction))
		{
			return;
		}
		bool onTerrain = TryPickTerrain(origin, direction, out float terrainDistance);
		ObjectInspector.Hit? hit = _propScene == null ? null : ObjectInspector.Pick(_propScene, origin, direction, onTerrain ? terrainDistance : float.MaxValue);
		// Water first when it is nearer (Rendering/Dx12Viewer.WaterInspect.cs).
		if (TrySelectWater(origin, direction, (hit?.Distance + 1e-3f) ?? (onTerrain ? terrainDistance : float.MaxValue), hit?.Distance))
		{
			return;
		}
		if (hit is { } picked)
		{
			SelectInstance(picked.InstanceIndex, picked.Distance);
		}
		else if (onTerrain)
		{
			Vector3 point = origin + direction * terrainDistance;
			_statusSelection = $"terrain {point.X:0}, {point.Z:0}";
			Console.WriteLine($"select   terrain ({point.X:0.##}, {point.Y:0.##}, {point.Z:0.##})");
			PublishSelection(DescribeTerrainPoint(point));
		}
	}

	public void OnMouseMove(int x, int y)
	{
		UpdateLogHover(x, y);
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
		bool isToggle = key is 0x7A or 0x56 or 0x70 or 0x71 or 0x72 or 0x73 or 0x74 or 0x75 or 0x76 or 0x77 or 0x78 or 0x20 or 0x43 or 0x52 or 0x4C or 0x4F or 0xBF or (>= 0x31 and <= 0x36);
		if (repeat && isToggle)
		{
			return;
		}
		if (_paletteOpen && HandlePaletteKey(key))
		{
			return;
		}
		if (_shortcutsVisible && key == 0x1B)
		{
			_shortcutsVisible = false;
			_logVersion = -1;
			return;
		}
		if (_logVisible && HandleLogKey(key))
		{
			_logVersion = -1;
			return;
		}
		switch (key)
		{
			case 0xBF: // '?' / '/' - list every key in the log
				LogShortcuts();
				break;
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
				ShowToastQuiet(_vsync ? "V-sync on  (V)" : "V-sync off  (V)", ToastKind.Info);
				break;
			case 0x70: // F1 (same as View > Log panel)
				_logVisible = !_logVisible;
				_logVersion = -1;
				break;
			case 0x71: // F2 - failures only / all severities
				_logPanel.ToggleFailuresOnly();
				_logVersion = -1;
				break;
			case 0x72: // F3 - cycle the module filter: all, rd3d, rdsdk, ... rdnet
				{
					// all -> first module -> ... -> last module -> all, over the enum as declared.
					LogModule[] modules = Enum.GetValues<LogModule>();
					int next = DebugLog.ModuleFilter is { } current ? Array.IndexOf(modules, current) + 1 : 0;
					DebugLog.ModuleFilter = next < modules.Length ? modules[next] : null;
				}
				_logPanel.Filter.Module = DebugLog.ModuleFilter;
				_logPanel.JumpToLatest();
				_logVersion = -1;
				break;
			case 0x74: // F5 - grouped-by-subsystem view of the log panel
				_logPanel.CycleMode(LogPanelMode.Grouped);
				_logVersion = -1;
				break;
			case 0x73: // F4 - failure highlighting (FailureMarkers.cs), off by default
				FailureMarkers.Enabled = !FailureMarkers.Enabled;
				_lastDrawnMarkers = -1;
				Console.WriteLine(FailureMarkers.Enabled
					? "failure  markers on: the shipped failure_mesh.rdm box is drawn where the prop loader reported a missing asset"
					: "failure  markers off");
				ShowToastQuiet(FailureMarkers.Enabled ? "Failure markers on  (F4)" : "Failure markers off  (F4)", ToastKind.Info);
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
				_logPanel.ClearSelection();
				_logPanel.JumpToLatest();
				_logVersion = -1;
				break;
			case 0x21: // PageUp - stop following and scroll back one page
				_logPanel.ScrollBy(-LogPage(), _logFrame?.Total ?? 0, LogPage());
				_logVersion = -1;
				break;
			case 0x22: // PageDown - past the end resumes following
				_logPanel.ScrollBy(LogPage(), _logFrame?.Total ?? 0, LogPage());
				_logVersion = -1;
				break;
		}
	}

	/// <summary>In-scene log panel state, so the menu can show a check mark.</summary>
	public bool LogPanelVisible => _logVisible;

	/// <summary>True when the panel is filtered to failures only.</summary>
	public bool ShowFailuresOnly => _logPanel.FailuresOnly;

	public bool ShowGrouped => _logPanel.Mode == LogPanelMode.Grouped;

	/// <summary>Esc belongs to the log panel while its search box is open or rows are selected.</summary>
	public bool ConsumesEscape => _paletteOpen || _shortcutsVisible || _logVisible && (_logPanel.SearchEditing || _logPanel.SelectionAnchor != null);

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
				_logPanel.ToggleFailuresOnly();
				_logVersion = -1;
				break;
			case Win32Window.IdLogGrouped:
				_logPanel.CycleMode(LogPanelMode.Grouped);
				_logVersion = -1;
				break;
			case Win32Window.IdFullscreen:
				ToggleFullscreen();
				break;
			case Win32Window.IdVsync:
				SetVSync(!VSync);
				break;
			case >= Win32Window.IdFpsCapBase when id < Win32Window.IdFpsCapBase + 5:
				SetFpsCap(FpsCapChoices[id - Win32Window.IdFpsCapBase]);
				break;
			case Win32Window.IdFailureMarkers:
				// Same path as F4: the menu used to flip the flag only, without the log line and
				// without resetting the drawn-marker count.
				OnKeyDown(0x73);
				break;
			case Win32Window.IdModuleAll:
				DebugLog.ModuleFilter = null;
				_logPanel.Filter.Module = DebugLog.ModuleFilter;
				_logPanel.JumpToLatest();
				_logVersion = -1;
				break;
			case Win32Window.IdOpenLog:
				OpenLogFile();
				break;
			case Win32Window.IdShortcuts:
				LogShortcuts();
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
					_logPanel.Filter.Module = DebugLog.ModuleFilter;
				_logPanel.JumpToLatest();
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
				// Graphics Quality ids never reach here: Win32Window.HandleWindowCommand consumes them and
				// relaunches with the whole engine.ini preset (the branch that used to be here was unreachable).
				break;
		}
	}

	private void OpenLogFile()
	{
		if (DebugLog.LogFilePath is not { Length: > 0 } path || !File.Exists(path))
		{
			// Say so instead of a click that appears to do nothing.
			Console.WriteLine($"NOT FOUND  log file: {DebugLog.LogFilePath ?? "(no file sink in this run)"}");
			ShowToastQuiet("Log file not found: " + (DebugLog.LogFilePath ?? "no file sink in this run"), ToastKind.Error);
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

	/// <summary>Every key OnKeyDown and HandleLogKey act on, as one list (Help &gt; Keyboard shortcuts, ?).</summary>
	private static readonly (string Keys, string Action)[] Shortcuts =
	{
		("W A S D / arrows", "pan the camera"),
		("Q / E", "zoom out / in"),
		("R", "reset the camera framing"),
		("F1", "log panel"),
		("F2", "failures only / all severities"),
		("F3", "cycle the log module filter"),
		("F4", "failure markers"),
		("F5", "log grouped by subsystem"),
		("F11", "borderless full screen"),
		("V", "v-sync"),
		("Space", "freeze the log panel"),
		("C", "clear the log panel"),
		("PageUp / PageDown", "scroll the log panel"),
		("Ctrl+K / Ctrl+P", "command palette: every menu command, island and setting"),
		("Ctrl+I", "open another island (palette)"),
		("Ctrl+O", "open game folder"),
		("?", "show or hide this overlay"),
		("Esc", "exit"),
	};

	/// <summary>Set by <c>--shortcuts</c>: the overlay is open on the first frame (screenshots).</summary>
	internal static bool ShortcutsAtStart;

	/// <summary>Set by <c>--overlay-in-screenshot</c>: the 2D overlay is drawn into --screenshot images too.</summary>
	internal static bool OverlayInScreenshot;

	/// <summary>What the last click selected, for the status bar ("" = nothing).</summary>
	private string _statusSelection = "";

	private bool _shortcutsVisible = ShortcutsAtStart;

	private void LogShortcuts()
	{
		_shortcutsVisible = !_shortcutsVisible;
		_logVersion = -1;
	}

	/// <summary>Title bar: island first (what the window is), then preset and the live numbers.</summary>
	private static string WindowTitle(double fps)
	{
		string tag = Win32Window.IslandTag;
		string island = Win32Window.CurrentIsland is { Length: > 0 } name
			? name + (tag.Length > 0 ? $" [{tag}]" : "") + " — "
			: "";
		string preset = GameQualityPreset.Current?.Name is { Length: > 0 } p ? $"{p} — " : "";
		return $"{island}{preset}{fps:0} fps — {DebugLog.FailureCount} omission(s) — Island Viewer";
	}

	private static void LogAbout()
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

	private static void ToggleFullscreen()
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
		if (OnLogPanelDoubleClick(x, y))
		{
			return;
		}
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

	public void OnWheel(int delta, int x = -1, int y = -1)
	{
		// Over the log panel the wheel scrolls the log (3 rows a notch); elsewhere it zooms.
		if (x >= 0 && _logVisible && x >= _logPanelLeft && x <= _logPanelRight && y >= _logPanelTop && y <= _logPanelBottom)
		{
			_logPanel.ScrollBy(-delta / 120 * 3, _logFrame?.Total ?? 0, LogPage());
			_logVersion = -1;
			return;
		}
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

	private float? _cameraMinFromHeight;
	private float? _cameraMinTerrainDistance;

	/// <summary>
	/// The shipped <c>camera.xml</c> <c>MinFromHeight</c>/<c>MinTerrainDistance</c> for the engine's camera terrain rule
	/// (<see cref="OrbitCamera.EnforceTerrainRule"/>: <c>sub_1413e46c0</c> refuses a step whose eye is too low or too near
	/// the terrain). The ground is the island's height pages; the engine queries its session height map
	/// (<c>sub_140288bc0</c> / <c>sub_14116d8e0</c>), which is coarser.
	/// </summary>
	internal void SetCameraTerrainConstraint(float minFromHeight, float minTerrainDistance)
	{
		_cameraMinFromHeight = minFromHeight;
		_cameraMinTerrainDistance = minTerrainDistance;
		Console.WriteLine($"camera   terrain rule: MinFromHeight {minFromHeight:0.###}, MinTerrainDistance {minTerrainDistance:0.###} from camera.xml; a step whose eye is below ground + MinFromHeight or whose view ray meets the ground within MinTerrainDistance is refused (sub_1413e46c0 / sub_1413e6020); ISLAND_CAMERA_TERRAIN_CONSTRAINT=0 flies free");
	}

	private void ApplyCameraTerrainConstraint()
	{
		if (_cameraMinFromHeight is not { } minFromHeight || _terrain?.HeightPages is not { } pages)
		{
			return;
		}
		float minTerrainDistance = _cameraMinTerrainDistance ?? 0f;
		_camera.EnforceTerrainRule(
			(float x, float z) => pages.TryHeight(x, z, out float height) ? height : null,
			minFromHeight,
			minTerrainDistance);
	}
}

