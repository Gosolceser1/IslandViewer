using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

internal static class ViewerApp
{
	private static nint _retainedHwnd;

	public static int Run(Options options, GameProfile profile, TerrainMesh terrain, TintAtlas? tint, WaterPlane? water = null, PropScene? props = null, Func<string, byte[]?>? textureReader = null, EngineCameraPreset? cameraPreset = null, IslandEditor.Viewer.Water.WaterfallScene? waterfalls = null)
	{
		// DPI awareness is set before the loading window (Program.RunViewer): the splash and the viewer
		// must both work in physical pixels, or the splash is scaled by the system.
		// Diagnostic: load and reflect the shipped bake/compression shaders without rendering.
		Dx12Viewer.ShippedGameFolder = options.GameFolder;
		if (ShippedBake.ProbeIfRequested(options.GameFolder) || ShippedPipelines.ProbeIfRequested(options.GameFolder))
		{
			return 0;
		}
		bool headless = options.Screenshot != null || options.StreamShots != null || !string.IsNullOrEmpty(ViewerSwitches.OrbitCapture);
		if (options.DumpHeightPages != null)
		{
			// Diagnostic, and the viewer's side of the comparison with the engine's own cNodeHeightMap
			// (docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md). The pages are CPU fields, so this needs no
			// device and no frame: it cannot be blocked by DX12 availability.
			if (terrain.HeightPages is { } pages)
			{
				Console.WriteLine(pages.SavePages(options.DumpHeightPages));
				Log.SetResult("ok");
				return 0;
			}
			Console.WriteLine($"NOT FOUND  height pages: the island shipped no decodable page, so there is nothing to dump (coarse field only)");
			Log.SetResult("not-found");
			return 1;
		}
		if (options.Wpf && !headless)
		{
			// WPF D3DImage has no Win32 child window: the bridge presents the D3D12 frame itself.
			return WpfViewerHost.Run(options, profile, terrain, tint, water, props, textureReader, cameraPreset);
		}
		// An in-place island switch keeps the window: the next island's renderer draws into the same one.
		nint hwnd = _retainedHwnd != nint.Zero ? _retainedHwnd : Win32Window.Create($"Island Viewer - {options.Island}", options.Width, options.Height, visible: false, useSavedSize: !options.ExplicitSize);
		_retainedHwnd = nint.Zero;
		try
		{
			// Headless screenshots must honour --size exactly; the window's client rect differs from
			// the created size by the frame, so only the visible path uses it.
			(int clientWidth, int clientHeight) = headless ? (options.Width, options.Height) : Win32Window.ClientSize(hwnd);
			OrbitCamera camera = OrbitCamera.Frame(terrain.Center, terrain.Radius, (float)clientWidth / clientHeight);
			if (cameraPreset is { } preset)
			{
				// Apply the shipped camera.xml preset verbatim: Height (distance), Pitch, Fov, the
				// per-preset MinPitch/MaxPitch limits and the ZoomPreset range. Nothing here is tuned.
				camera.FieldOfView = preset.FieldOfView;
				camera.MinPitch = preset.MinPitch;
				camera.MaxPitch = preset.MaxPitch;
				// The camera config reader stores -Pitch in its preset record (0x140b502e0: +0x24 =
				// -Pitch); applying the XML value as this orbit camera's positive eye elevation is
				// inferred (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md §5).
				camera.SetPitch(preset.Pitch);
				camera.MinDistance = preset.MinZoomHeight / OrbitCamera.HeightToDistanceScale(preset.Pitch);
				// The shipped camera.xml max zoom is a fixed ground-plane height (275 WS on this
				// document). A 384 WS island (radius 272.4) is wider than that preset can show, so
				// the orbit must be allowed to reach the viewer's sphere fit or the user can never
				// see the whole island. The fit is a viewer rule, printed, not a shipped value.
				camera.MaxDistance = MathF.Max(preset.MaxZoomHeight / OrbitCamera.HeightToDistanceScale(preset.Pitch), camera.FramingDistance);
				camera.ZoomLadder = preset.ZoomLadder;
				camera.ZoomDurationSeconds = preset.ZoomDurationMs / 1000f;
				Console.WriteLine($"camera   zoom duration {(preset.ZoomDurationMs is { } ms ? ms + " ms from camera.xml <Settings ZoomDuration>" : "NOT FOUND (viewer damping)")}; pan on the ground plane (0x1413e57d0 horizontal eye offset); up = cross(forward, right) as the LH view (0x141fb18e0)");
				camera.SelectZoomStep(preset.Height);
				// 0x1413e57d0 offsets the eye by Height along the GROUND PLANE (the y lane is
				// multiplied by zero at 0x1413e5abc). With the shipped Pitch as the elevation, the
				// orbit-sphere radius is Height / cos(Pitch); the viewer used Height itself before,
				// which put the eye 1/cos(Pitch) too close and made every prop look oversized.
				// The interactive path keeps the shipped preset (the game's own default zoom) and the
				// wheel can reach MaxDistance above. A headless frame has no user to zoom out, so the
				// screenshot fit below replaces this distance with the island-bounds fit.
				camera.SetDistance(preset.Height / OrbitCamera.HeightToDistanceScale(preset.Pitch));
				Console.WriteLine($"camera   default preset {preset.Id}  height {preset.Height:0.###}, pitch {preset.Pitch:0.###} rad (MinPitch {preset.MinPitch:0.###} MaxPitch {preset.MaxPitch:0.###}), vertical FOV {preset.FieldOfView:0.###} rad  from {preset.Path}");
				Console.WriteLine($"camera   zoom range presets {preset.MinZoomId}..{preset.MaxZoomId} = height {preset.MinZoomHeight:0.###}..{preset.MaxZoomHeight:0.###}, {preset.ZoomLadder.Count} shipped step(s); the wheel steps between them and each step carries its own Fov");
				Console.WriteLine("RenderOmission  camera pitch sign: the binary camera-config reader stores -Pitch; using XML Pitch as positive viewer eye elevation is inferred (docs/anno1800/engine/ENGINE-CAMERA.md §5)");
				Console.WriteLine("camera   height: 0x1413e57d0 offsets the eye by Height along a HORIZONTAL direction (the y lane is multiplied by zero at 0x1413e5abc); the viewer converts that ground-plane Height to the orbit radius with the shipped Pitch (Height / cos(Pitch)), so the eye is raised by the same Pitch. The exact instruction that raises the eye was not recovered (INFERRED, docs/anno1800/engine/ENGINE-CAMERA.md §5)");
				Console.WriteLine("RenderOmission  camera azimuth: camera.xml has no yaw and the running game's camera state is unavailable; viewer starts at the neutral yaw (0)");
				Console.WriteLine($"RenderOmission  camera terrain constraint path: the engine ships MinFromHeight {preset.MinFromHeight?.ToString("0.###") ?? "NOT FOUND"} and MinTerrainDistance {preset.MinTerrainDistance?.ToString("0.###") ?? "NOT FOUND"} (camera.xml <Normal><Settings>); the exact instruction that raises the eye was not recovered, so the viewer leaves the eye unclamped by default; ISLAND_CAMERA_TERRAIN_CONSTRAINT=1 applies an inferred nearest-sample elevation clamp for the underwater-view diagnostic");
			}
			else
			{
				Console.WriteLine("RenderOmission  camera: camera.xml did not resolve, so the start distance is the viewer's sphere fit of the whole terrain build (not a shipped value)");
			}
			// Both camera angles on the command line are DEGREES. --yaw used to be taken as radians while
			// --pitch was degrees, so "--yaw 180" turned the island by 180 rad (~233 deg) instead of half
			// a turn. The camera itself works in radians; the log prints the converted values.
			if (options.Yaw is { } yaw)
			{
				camera.SetYaw(yaw * MathF.PI / 180f);
			}
			if (options.Pitch is { } pitch)
			{
				camera.SetPitch(pitch * MathF.PI / 180f);
			}
			if (options.Yaw is not null || options.Pitch is not null)
			{
				Console.WriteLine($"camera   command line: yaw {options.Yaw?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "-"} deg, pitch {options.Pitch?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "-"} deg -> yaw {camera.Yaw:0.####} rad, pitch {camera.Pitch:0.####} rad (pitch clamped to the preset's MinPitch/MaxPitch)");
			}
			if (options.Distance is { } distance)
			{
				camera.SetDistance(distance);
			}
			if (options.Target is { } target)
			{
				string[] parts = target.Split(',');
				if (parts.Length == 3
					&& float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tx)
					&& float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ty)
					&& float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tz))
				{
					camera.SetTarget(new Vector3(tx, ty, tz));
				}
			}
			if (headless && options.Distance is null)
			{
				// A screenshot has no user to zoom out, and the shipped camera.xml Height frames the
				// island much smaller than the viewport. Fit the island's own bounds to the frame at the
				// current FOV, pitch and yaw instead. The fill fraction is a viewer framing rule, not a
				// shipped camera value; --distance still wins and the interactive path is untouched (it
				// keeps the shipped preset height).
				(Vector3 frameMin, Vector3 frameMax) = ScreenshotBounds(terrain);
				float frameRadius = (frameMax - frameMin).Length() * 0.5f;
				// Viewer framing rule derived from the frame: a two-pixel margin on the smaller axis, not a
		// tuned fill fraction. The island bounds are the shipped built geometry.
		float screenshotSafeEdge = 1f - 2f / MathF.Max(1f, MathF.Min(clientWidth, clientHeight));
		float fit = ScreenshotFitDistance(frameMin, frameMax, frameRadius, camera, (float)clientWidth / clientHeight, screenshotSafeEdge, screenshotSafeEdge, out float filled);
				camera.MaxDistance = MathF.Max(camera.MaxDistance, fit);
				camera.SetDistance(fit);
				Console.WriteLine($"camera   screenshot fit distance {fit:0.###} at {clientWidth}x{clientHeight} for island bounds {frameMin} .. {frameMax} (built vertices at/above sea level; TerrainMesh.Min/Max {terrain.Min} .. {terrain.Max} also cover the submerged grid); the bounds fill {filled:P0} of the smaller screen axis. Viewer fit, not the shipped camera.xml distance");
			}
			camera.Snap();
			if (ViewerSwitches.CameraTerrainConstraint && cameraPreset is { MinFromHeight: { } cameraMinFromHeight })
			{
				camera.ConstrainToTerrain(
					(float x, float z) => terrain.HeightPages is { } pages && pages.TryHeight(x, z, out float height) ? height : null,
					cameraMinFromHeight,
					cameraPreset.MinTerrainDistance ?? 0f);
			}
			Console.WriteLine($"framing  camera distance {camera.Distance:0.###} at {clientWidth}x{clientHeight}, vertical FOV {camera.FieldOfView:0.###} rad, pitch {camera.Pitch:0.###} rad, target {camera.Target}; FOV/pitch are the shipped camera.xml values and the distance is the shipped camera.xml height unless --distance, --pitch, --yaw or the screenshot fit overrode it");
			if (!options.Software)
			{
				// Only device creation may fall back to the software path. A failure after the device
				// exists (render, readback, writing the screenshot) is not "DX12 unavailable": it used to
				// be caught here, printed as DX12 UNAVAILABLE, and the software rasterizer ran instead -
				// a different renderer behind a misleading line. Those now reach the crash path.
				Dx12Viewer? created = null;
				LoadProgress.Begin("device");
				try
				{
					created = Dx12Viewer.Create(hwnd, clientWidth, clientHeight, headless, profile, camera, terrain, tint, water, props, textureReader, waterfalls: waterfalls);
					if (ViewerSwitches.CameraTerrainConstraint && cameraPreset is { MinFromHeight: { } minFromHeight })
					{
						created.SetCameraTerrainConstraint(minFromHeight, cameraPreset.MinTerrainDistance ?? 0f);
					}
				}
				catch (Exception ex)
				{
					Console.WriteLine($"DX12 UNAVAILABLE  hresult=0x{(uint)ex.HResult:X8}  {ex.GetType().Name}: {ex.Message}");
					if (ex.InnerException != null)
					{
						Console.WriteLine($"                 inner 0x{(uint)ex.InnerException.HResult:X8}  {ex.InnerException.Message}");
					}
					if (options.DebugDevice)
					{
						// A validation gate must not silently degrade: if the debug layer was requested and
						// DX12 could not be created, no validation ran.
						Console.WriteLine("validation  --debug-device was requested but DX12 could not be created; no validation ran (exit 2)");
						return 2;
					}
					if (!headless)
					{
						Console.WriteLine("software fallback supports --screenshot only");
						Win32Window.ShowError($"This viewer needs a graphics card and driver that support DirectX 12 (feature level 12_0).\n\n{ex.Message}");
						return 1;
					}
					// A software frame is a different renderer; writing it as the screenshot of a DX12
					// run was a false success (an E_INVALIDARG pipeline failure still produced a PNG).
					// Without --software there is no fallback: no file, exit 4.
					LoadingScreen.Close();
					return DeviceUnavailableExit(options.Screenshot);
				}
				LoadProgress.Fraction(1);
				LoadProgress.Finish();
				// Resolved-but-never-loaded files at the end of the load (green resolve rows that no pass read).
				IslandEditor.Core.Logging.LoadUse.Report("at load end");
				LoadingScreen.Close();
				if (!headless)
				{
					// The splash had the foreground and the window was created hidden; it appears now,
					// already able to draw, and takes the foreground.
					Win32Window.Show(hwnd);
				}
				if (created != null)
				{
					using Dx12Viewer viewer = created;
					if (options.StreamBudgetBytes is { } budget)
					{
						viewer.StreamBudgetBytes = budget;
					}
					if (options.StreamShots != null && options.StreamWalkSteps > 0)
					{
						viewer.StreamShots(options.StreamShots, options.StreamWalkSteps);
						return 0;
					}
					// Diagnostic only (viewer, not game data): ISLAND_ORBIT_CAPTURE="<prefix>;<frames>;<deg per frame>".
					if (ViewerSwitches.OrbitCapture is { Length: > 0 } orbit)
					{
						string[] parts = orbit.Split(';');
						viewer.OrbitCapture(parts[0], int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), parts.Length > 3 ? int.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture) : 0);
						return 0;
					}
					if (options.StreamWalkSteps > 0)
					{
						viewer.StreamWalk(options.StreamWalkSteps);
					}
					Win32Window.Attach(viewer);
					if (options.DumpTint != null)
					{
						viewer.SaveTint(options.DumpTint);
						return 0;
					}
					if (headless)
					{
						// Viewer diagnostic: ISLAND_BAKE_TEST=<dir>[;<span WS>] bakes one square around
						// the camera target before the screenshot (Dx12Viewer.BakeTest).
						if (ViewerSwitches.BakeTest is { Length: > 0 } bakeSpec)
						{
							string[] bakeParts = bakeSpec.Split(';');
							float bakeSpan = bakeParts.Length > 1 ? float.Parse(bakeParts[1], System.Globalization.CultureInfo.InvariantCulture) : 32f;
							int bakeEdge = bakeParts.Length > 2 ? int.Parse(bakeParts[2], System.Globalization.CultureInfo.InvariantCulture) : 0;
							viewer.BakeTest(bakeParts[0], bakeSpan, bakeEdge);
						}
						viewer.ScreenshotSceneSeconds = options.SceneSeconds;
						viewer.GameSpeedLevel = options.GameSpeedLevel;
						viewer.StartPaused = options.StartPaused;
						viewer.WarmupFrames = options.WarmupFrames;
						string screenshotStats = viewer.RenderScreenshot(options.Screenshot!);
						Report(screenshotStats, options.Screenshot!);
						if (options.WaterDebug is { Length: > 0 } waterDebug)
						{
							Console.WriteLine(viewer.WriteWaterDebugReport(waterDebug));
						}
						if (options.Pick != null)
						{
							HeadlessPick.Run(viewer, options.Pick, options.PickOut ?? Path.ChangeExtension(options.Screenshot!, null) + "-pick.png");
						}
						return ValidationExit(viewer);
					}
					Console.WriteLine("controls  left-drag orbit  right/middle-drag pan  wheel zoom  WASD/arrows pan  Q/E zoom  R reset  double-click focus  F1 log  F2 all/failures  PgUp/PgDn scroll  F11 fullscreen  V vsync  Esc quit");
					viewer.RunInteractive();
					if (!viewer.DeviceLost)
					{
						Log.SetResult("ok");
					}
					return ValidationExit(viewer);
				}
			}

			if (options.Screenshot == null)
			{
				Console.WriteLine("software fallback supports --screenshot only");
				return 1;
			}
			Matrix4x4 viewProjection = camera.ViewProjection((float)options.Width / options.Height);
			byte[] pixels = SoftwareRasterizer.Render(terrain, tint, viewProjection, options.Width, options.Height, out SoftwareRasterizer.Stats stats);
			PngWriter.Write(options.Screenshot!, options.Width, options.Height, pixels);
			string line = $"SOFTWARE  {stats.Width}x{stats.Height}  non-background {stats.NonBackground:N0}/{stats.Width * stats.Height:N0} ({stats.Fraction:P1})";
			Report(line, options.Screenshot!);
			return SoftwareRunExit(options.Software);
		}
		finally
		{
			if (Win32Window.SwitchPending && !headless)
			{
				_retainedHwnd = hwnd;
				Win32Window.Detach();
			}
			else
			{
				Win32Window.Destroy(hwnd);
			}
		}
	}

	/// <summary>Exit code when DX12 could not be created and the software rasterizer drew the frame.</summary>
	internal const int SoftwareFallbackExit = 4;

	/// <summary>
	/// A software frame is success only when <c>--software</c> asked for it. As a fallback it is a
	/// different renderer, so the render gate must not count it as a DX12 pass.
	/// </summary>
	internal static int SoftwareRunExit(bool requested)
	{
		if (requested)
		{
			return 0;
		}
		Console.WriteLine("software fallback: DX12 could not be created, so this frame came from the software rasterizer (exit 4; not a DX12 pass)");
		Log.SetResult("software-fallback");
		return SoftwareFallbackExit;
	}

	/// <summary>
	/// DX12 creation failed and <c>--software</c> was not given: print FAIL, write no screenshot (a stale
	/// one from an earlier run is removed so the gate cannot pick it up) and exit non-zero.
	/// </summary>
	internal static int DeviceUnavailableExit(string? screenshot)
	{
		if (screenshot != null)
		{
			string full = Path.GetFullPath(screenshot);
			if (File.Exists(full))
			{
				File.Delete(full);
				Console.WriteLine($"FAIL  removed stale screenshot {full} from an earlier run");
			}
		}
		Console.WriteLine($"FAIL  DX12 UNAVAILABLE: device or pipeline creation failed; no screenshot written (exit {SoftwareFallbackExit}; pass --software to request the software rasterizer)");
		Log.SetResult("dx12-unavailable");
		return SoftwareFallbackExit;
	}

	/// <summary>A --debug-device run that recorded a D3D12 ERROR or CORRUPTION must not exit 0.</summary>
	private static int ValidationExit(Dx12Viewer viewer)
	{
		const int ValidationFailedExit = 4; // process contract, next free code after --strict's 3
		const int DeviceLostExit = 5; // process contract: the GPU device was removed during the run
		if (viewer.DeviceLost || viewer.CheckDeviceRemoved("exit"))
		{
			Console.WriteLine($"FAIL  the GPU device was lost; exit {DeviceLostExit}. {viewer.DeviceLostReport}");
			return DeviceLostExit;
		}
		if (viewer.ValidationErrors == 0)
		{
			return 0;
		}
		Console.WriteLine($"validation  {viewer.ValidationErrors} D3D12 ERROR/CORRUPTION message(s) recorded; exit {ValidationFailedExit}");
		return ValidationFailedExit;
	}

	private static void Report(string line, string path)
	{
		string full = Path.GetFullPath(path);
		Console.WriteLine(line);
		Console.WriteLine($"screenshot  {full}  {new FileInfo(full).Length:N0} B");
		File.WriteAllText(full + ".log", line + Environment.NewLine + full + Environment.NewLine);
		// The summary records the output hash so two runs can be compared byte for byte.
		Log.Output("screenshot", full);
		Log.SetResult("ok");
	}

	/// <summary>
	/// World bounds a screenshot frames: the built terrain vertices at or above sea level
	/// (<c>y = 0</c>, the water plane's level). <see cref="TerrainMesh.Min"/>/<see cref="TerrainMesh.Max"/>
	/// also cover the submerged grid, so framing them would leave the visible island small inside a
	/// mostly-water box. Falls back to Min/Max when the build has no above-sea-level vertices. Both are
	/// the shipped island's own built geometry, not a tuned number.
	/// </summary>
	private static (Vector3 Min, Vector3 Max) ScreenshotBounds(TerrainMesh terrain)
	{
		Vector3 min = new(float.MaxValue);
		Vector3 max = new(float.MinValue);
		bool any = false;
		foreach (TerrainVertex vertex in terrain.Vertices)
		{
			if (vertex.Position.Y < 0f)
			{
				continue;
			}
			min = Vector3.Min(min, vertex.Position);
			max = Vector3.Max(max, vertex.Position);
			any = true;
		}
		return any ? (min, max) : (terrain.Min, terrain.Max);
	}

	/// <summary>
	/// Orbit distance at which the island bounds <paramref name="min"/>..<paramref name="max"/> fill
	/// <paramref name="fill"/> of the smaller viewport axis for the camera's current yaw, pitch and
	/// field of view. The camera basis is the one <see cref="OrbitCamera.ViewProjection"/> builds, so
	/// the fit is measured with the frame's own projection rather than a guessed sphere. If the fitted
	/// box would leave the frame (the bounds are not centred on the orbit target), the distance is
	/// increased until every corner is inside, and <paramref name="filled"/> reports the fraction
	/// actually achieved. Viewer framing rule; no shipped camera value is used.
	/// </summary>
	private static float ScreenshotFitDistance(Vector3 min, Vector3 max, float radius, OrbitCamera camera, float aspect, float fill, float safeEdge, out float filled)
	{
		float cosPitch = MathF.Cos(camera.Pitch);
		float sinPitch = MathF.Sin(camera.Pitch);
		Vector3 forward = new(-cosPitch * MathF.Sin(camera.Yaw), -sinPitch, -cosPitch * MathF.Cos(camera.Yaw));
		Vector3 right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
		Vector3 up = Vector3.Cross(forward, right);
		float tanVertical = MathF.Tan(MathF.Max(camera.FieldOfView, 1e-4f) * 0.5f);
		float tanHorizontal = tanVertical * MathF.Max(aspect, 1e-4f);

		Vector3[] offsets = new Vector3[8];
		float nearest = 0f;
		for (int i = 0; i < 8; i++)
		{
			Vector3 corner = new(
				(i & 1) == 0 ? min.X : max.X,
				(i & 2) == 0 ? min.Y : max.Y,
				(i & 4) == 0 ? min.Z : max.Z);
			offsets[i] = corner - camera.Target;
			nearest = MathF.Max(nearest, -Vector3.Dot(offsets[i], forward));
		}

		// Landscape screens are limited by the vertical axis, portrait screens by the horizontal one.
		bool heightLimits = aspect >= 1f;
		float targetSpan = 2f * Math.Clamp(fill, 0.1f, 0.99f);

		float ProjectedSpan(float distance)
		{
			float min = float.MaxValue;
			float max = float.MinValue;
			for (int i = 0; i < 8; i++)
			{
				float depth = distance + Vector3.Dot(offsets[i], forward);
				if (depth <= 1e-4f)
				{
					return float.MaxValue;
				}
				float ndc = heightLimits
					? Vector3.Dot(offsets[i], up) / depth / tanVertical
					: Vector3.Dot(offsets[i], right) / depth / tanHorizontal;
				min = MathF.Min(min, ndc);
				max = MathF.Max(max, ndc);
			}
			return max - min;
		}

		float FarthestOutside(float distance)
		{
			float worst = 0f;
			for (int i = 0; i < 8; i++)
			{
				float depth = distance + Vector3.Dot(offsets[i], forward);
				if (depth <= 1e-4f)
				{
					return float.MaxValue;
				}
				worst = MathF.Max(worst, MathF.Abs(Vector3.Dot(offsets[i], right) / depth / tanHorizontal));
				worst = MathF.Max(worst, MathF.Abs(Vector3.Dot(offsets[i], up) / depth / tanVertical));
			}
			return worst;
		}

		// Span shrinks monotonically with distance, so bracket and bisect. The lower bound is the
		// distance at which the nearest corner reaches the eye.
		float lo = MathF.Max(nearest + 1e-3f, 1e-3f);
		float hi = MathF.Max(lo * 2f, radius * 4f + lo);
		for (int i = 0; i < 64 && ProjectedSpan(hi) > targetSpan; i++)
		{
			hi *= 2f;
		}
		for (int i = 0; i < 64; i++)
		{
			float mid = (lo + hi) * 0.5f;
			if (ProjectedSpan(mid) > targetSpan)
			{
				lo = mid;
			}
			else
			{
				hi = mid;
			}
		}
		float distance = hi;

		// The bounds are not centred on the orbit target (the target is the built geometry's centre,
		// the sea-level box is not), so a span fit can put a corner outside the frame. Grow the
		// distance until every corner is inside the safe edge; a screenshot must not clip the island.
		if (FarthestOutside(distance) > safeEdge)
		{
			lo = distance;
			hi = MathF.Max(distance * 2f, distance + radius);
			for (int i = 0; i < 64 && FarthestOutside(hi) > safeEdge; i++)
			{
				hi *= 2f;
			}
			for (int i = 0; i < 64; i++)
			{
				float mid = (lo + hi) * 0.5f;
				if (FarthestOutside(mid) > safeEdge)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}
			distance = hi;
		}

		filled = MathF.Min(ProjectedSpan(distance) / 2f, 1f);
		return MathF.Max(distance, camera.MinDistance);
	}
}

