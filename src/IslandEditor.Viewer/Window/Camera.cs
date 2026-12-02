using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Orbit camera with engine-style controls: left-drag orbits, right/middle-drag pans the target in
/// the view plane, the wheel zooms exponentially, and WASD/arrows pan. All motion is damped, so the
/// view eases instead of snapping. When the shipped camera preset is unavailable, initial framing fits
/// the scene's bounding sphere using the field of view and viewport aspect ratio. Otherwise
/// <see cref="ViewerApp"/> applies the preset's shipped height, pitch and FOV. Near/far planes are
/// derived from the distance and scene radius.
///
/// <para>
/// The scene radius comes from built terrain. When available, <see cref="ViewerApp"/> applies the
/// shipped camera preset's height, pitch and FOV; azimuth is not shipped and starts at neutral yaw 0.
/// Interaction sensitivity and damping remain viewer controls.
/// </para>
/// </summary>
public sealed class OrbitCamera
{
	/// <summary>
	/// Just under ±90°, so the view never flips over the pole. Replaced by the shipped camera.xml
	/// MinPitch/MaxPitch when a preset is applied; the same value is the fallback
	/// <see cref="EngineCameraPreset"/> uses when a shipped Preset omits those two attributes.
	/// </summary>
	public const float PitchLimit = 1.5533f;
	private const float OrbitSensitivity = 0.008f;
	private const float ZoomStep = 0.88f;
	private const float Damping = 14f;

	/// <summary>
	/// Viewer start state for the pre-preset camera, in one place so no second copy can drift:
	/// <see cref="Frame"/> used to repeat Pitch/FieldOfView literally. None of these is a game value —
	/// the shipped <c>data/config/game/camera.xml</c> default preset replaces Pitch, FieldOfView,
	/// Distance and both zoom limits in <c>ViewerApp</c>, and a camera.xml that does not resolve is
	/// printed there as a <c>RenderOmission</c>.
	/// </summary>
	private const float StartPitch = 0.875f;
	private const float StartDistance = 100f;
	private const float StartFieldOfView = 0.55f;
	private const float StartSceneRadius = 100f;
	private const float StartMinDistance = 0.5f;
	private const float StartMaxDistance = 100000f;

	public Vector3 Target;
	public float Yaw;
	// The start state above is what the pre-preset camera holds. ViewerApp replaces these with the
	// shipped preset's Pitch/Height/Fov and zoom-range heights and prints a RenderOmission for what
	// the shipped file does not carry (e.g. azimuth stays the neutral yaw 0).
	public float Pitch = StartPitch;
	public float Distance = StartDistance;
	public float FieldOfView = StartFieldOfView;
	private float _aspectRatio = 1f;
	private float _frameRadius = 1f;

	/// <summary>
	/// Eye-elevation limits. <see cref="ViewerApp"/> replaces the ±90° viewer default with the shipped
	/// <c>camera.xml</c> <c>&lt;Preset MinPitch=… MaxPitch=…&gt;</c> values, which is what the engine's
	/// preset record carries (reader at <c>0x140b502e0</c>: <c>+0x28 = -MaxPitch</c>,
	/// <c>+0x2c = -MinPitch</c>).
	/// </summary>
	public float MinPitch = -PitchLimit;
	public float MaxPitch = PitchLimit;

	/// <summary>Radius of the scene the camera frames; sets the pan speed and far plane. Viewer default until Frame() measures the built terrain.</summary>
	public float SceneRadius = StartSceneRadius;
	/// <summary>Viewer zoom-range defaults; replaced by Frame()'s sphere-derived limits and then by the shipped camera.xml MinZoomPreset/MaxZoomPreset heights.</summary>
	public float MinDistance = StartMinDistance;
	public float MaxDistance = StartMaxDistance;

	/// <summary>
	/// One shipped <c>camera.xml</c> preset as a zoom step: <c>Height</c> (the distance the engine
	/// applies along the look direction) and that preset's own <c>Fov</c>.
	/// </summary>
	public readonly record struct ZoomPresetStep(float Height, float FieldOfView);

	/// <summary>
	/// The shipped zoom ladder (<c>camera.xml</c> <c>MinZoomPreset</c> .. <c>MaxZoomPreset</c>). When
	/// set, the wheel steps between presets exactly as the engine's zoom does — each step takes the
	/// preset's <c>Height</c> and <c>Fov</c> — instead of the viewer's exponential fallback.
	/// </summary>
	public IReadOnlyList<ZoomPresetStep>? ZoomLadder;
	private int _zoomIndex;

	/// <summary>Selects the ladder step whose height is closest to the current distance.</summary>
	public void SelectZoomStep(float height)
	{
		if (ZoomLadder == null || ZoomLadder.Count == 0)
		{
			return;
		}
		int best = 0;
		float bestDelta = float.MaxValue;
		for (int i = 0; i < ZoomLadder.Count; i++)
		{
			float delta = MathF.Abs(ZoomLadder[i].Height - height);
			if (delta < bestDelta)
			{
				bestDelta = delta;
				best = i;
			}
		}
		_zoomIndex = best;
	}

	private float _goalFieldOfView = StartFieldOfView;

	/// <summary>
	/// camera.xml &lt;Settings ZoomDuration&gt; in seconds (shipped 400 ms; reader 0x140b502e0 stores it at
	/// settings+0x1c). The zoom and the per-preset Fov settle over this time: the damping rate is chosen
	/// so 99 % of a step is done when it elapses (the engine's easing curve is not recovered, INFERRED).
	/// Null keeps the viewer damping.
	/// </summary>
	public float? ZoomDurationSeconds;

	private Vector3 _goalTarget;
	private float _goalYaw;
	private float _goalPitch;
	private float _goalDistance;
	private Vector3 _homeTarget;
	private float _homeYaw;
	private float _homePitch;
	private float _homeDistance;
	private float _homeFieldOfView;

	public static OrbitCamera Frame(Vector3 center, float radius, float aspectRatio = 1f)
	{
		float safeRadius = MathF.Max(radius, 0.001f);
		OrbitCamera camera = new()
		{
			Target = center,
			Yaw = 0f,
			Pitch = StartPitch,
			_aspectRatio = SafeAspectRatio(aspectRatio),
			_frameRadius = safeRadius,
			// Viewer-derived zoom limits (fractions/multiples of the measured scene radius), not game
			// values; ViewerApp replaces them with the shipped camera.xml MinZoomPreset/MaxZoomPreset
			// heights when the preset resolves.
			SceneRadius = MathF.Max(radius, 1f),
			MinDistance = MathF.Max(radius * 0.02f, 0.25f),
			MaxDistance = MathF.Max(radius * 20f, 100f),
		};
		camera.Distance = camera.FitDistance(safeRadius);
		camera.Snap();
		return camera;
	}

	/// <summary>Minimum orbit distance that fits the scene's bounding sphere in the current viewport.</summary>
	public float FramingDistance => FitDistance(_frameRadius);

	/// <summary>
	/// Converts the shipped camera.xml <c>Height</c> (a ground-plane distance, 0x1413e57d0 with the
	/// y lane zeroed at 0x1413e5abc) into this orbit sphere's radius for a given elevation. With the
	/// eye raised by the shipped Pitch, <c>radius = Height / cos(Pitch)</c>. Guarded so a pitch near
	/// the vertical does not produce an infinite distance.
	/// </summary>
	public static float HeightToDistanceScale(float pitch)
	{
		float cos = MathF.Cos(pitch);
		return MathF.Max(0.05f, MathF.Abs(cos));
	}

	private float FitDistance(float radius)
	{
		float verticalHalfFov = FieldOfView * 0.5f;
		float horizontalHalfFov = MathF.Atan(MathF.Tan(verticalHalfFov) * _aspectRatio);
		float limitingHalfFov = MathF.Min(verticalHalfFov, horizontalHalfFov);
		// Viewer rule: the 2-world-unit floor keeps a degenerate (near-zero-radius) build from putting
		// the eye on the target; it is a frame-derived guard, not a shipped camera distance.
		return MathF.Max(radius / MathF.Sin(limitingHalfFov), 2f);
	}

	private static float SafeAspectRatio(float aspectRatio)
	{
		return float.IsFinite(aspectRatio) && aspectRatio > 0f ? aspectRatio : 1f;
	}

	/// <summary>World position on the orbit sphere.</summary>
	public Vector3 Position
	{
		get
		{
			float cosPitch = MathF.Cos(Pitch);
			Vector3 direction = new(cosPitch * MathF.Sin(Yaw), MathF.Sin(Pitch), cosPitch * MathF.Cos(Yaw));
			return Target + direction * Distance;
		}
	}

	public Vector3 Forward => Vector3.Normalize(Target - Position);

	public Vector3 Right
	{
		get
		{
			Vector3 right = Vector3.Cross(Vector3.UnitY, Forward);
			return right.LengthSquared() > 1e-8f ? Vector3.Normalize(right) : Vector3.UnitX;
		}
	}

	// Left-handed basis, the same as the view matrix's yaxis = cross(zaxis, xaxis) (0x141fb18e0).
	// cross(Right, Forward) was the right-handed order and pointed DOWN and toward the camera,
	// which inverted W/S and vertical drag-pan.
	public Vector3 Up => Vector3.Normalize(Vector3.Cross(Forward, Right));

	/// <summary>
	/// The look direction flattened onto the ground plane. The engine moves its camera focus
	/// horizontally (0x1413e57d0 builds the eye offset from a direction whose y lane is zeroed at
	/// 0x1413e5abc), so panning moves the target over the ground, not up and down in the view plane.
	/// </summary>
	public Vector3 GroundForward
	{
		get
		{
			Vector3 flat = new(Forward.X, 0f, Forward.Z);
			return flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : Vector3.Normalize(new Vector3(-MathF.Sin(Yaw), 0f, -MathF.Cos(Yaw)));
		}
	}

	/// <summary>
	/// Projection near plane for the current distance. One definition, used by
	/// <see cref="ViewProjection"/>; with <see cref="FarPlane"/> it is the pair the engine keeps in
	/// <c>cProjDesc</c> (<c>constants.fxh:218</c>, x = near, y = far). The fractions are viewer-derived
	/// (depth-precision heuristics): the engine's runtime near/far values were not recovered, so these
	/// are viewer rules, not shipped numbers.
	/// </summary>
	public float NearPlane => MathF.Max(0.02f, MathF.Min(Distance * 0.01f, SceneRadius * 0.05f));

	/// <summary>
	/// Projection far plane, the engine's <c>cProjDesc.y</c> (<c>constants.fxh:218</c>). It is the
	/// far half of <c>cScatteringFactor</c>: the fill <c>0x141da2ef0</c> writes
	/// <c>1 / (far − start − 5)</c> (<c>0x141da34d3</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md
	/// §3), which <see cref="Dx12Viewer"/> uploads every frame. The 10× near floor and the
	/// 6 × scene-radius margin past the orbit distance are viewer-derived, not shipped numbers.
	/// </summary>
	public float FarPlane => MathF.Max(NearPlane * 10f, Distance + SceneRadius * 6f);

	/// <summary>
	/// View × projection. Near is a fraction of the distance, far reaches past the scene, so a
	/// zoomed-in view keeps depth precision and a zoomed-out view still contains the whole island.
	/// </summary>
	public Matrix4x4 ViewProjection(float aspect)
	{
		_aspectRatio = SafeAspectRatio(aspect);
		// The engine is left-handed end to end and both matrices are ported from it:
		//   view  0x141fb18e0  D3DXMatrixLookAtLH (zaxis = target - eye, translation in row 4)
		//   proj  0x141c6d430  perspective, M34 = +1 at 141c6d67f, M44 = 0, depth range [0,1]
		// Using System.Numerics' right-handed pair mirrored the whole scene.
		return View() * Projection(aspect);
	}

	/// <summary>
	/// The projection alone (near/far from <see cref="NearPlane"/> and <see cref="FarPlane"/>), the
	/// engine's <c>cMtxProj</c>. The surf step needs its inverse, which is why it is not folded into
	/// <see cref="ViewProjection"/>.
	/// </summary>
	public Matrix4x4 Projection(float aspect)
	{
		float near = NearPlane;
		float far = FarPlane;
		float h = 1f / MathF.Tan(FieldOfView * 0.5f);
		return new Matrix4x4(
			h / SafeAspectRatio(aspect), 0f, 0f, 0f,
			0f, h, 0f, 0f,
			0f, 0f, far / (far - near), 1f,
			0f, 0f, -near * far / (far - near), 0f);
	}

	/// <summary>The view matrix alone (<c>cMtxView</c>), D3DXMatrixLookAtLH as the engine builds it.</summary>
	public Matrix4x4 View()
	{
		Vector3 zaxis = Vector3.Normalize(Target - Position);
		Vector3 xaxis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, zaxis));
		Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
		return new Matrix4x4(
			xaxis.X, yaxis.X, zaxis.X, 0f,
			xaxis.Y, yaxis.Y, zaxis.Y, 0f,
			xaxis.Z, yaxis.Z, zaxis.Z, 0f,
			-Vector3.Dot(Position, xaxis), -Vector3.Dot(Position, yaxis), -Vector3.Dot(Position, zaxis), 1f);
	}

	/// <summary>Advances the damped motion. Call once per frame with the frame's delta time.</summary>
	public void Update(float deltaSeconds)
	{
		float k = 1f - MathF.Exp(-Damping * MathF.Max(0f, deltaSeconds));
		Yaw = LerpAngle(Yaw, _goalYaw, k);
		Pitch = Lerp(Pitch, _goalPitch, k);
		float kZoom = ZoomDurationSeconds is { } zd and > 0f
			? 1f - MathF.Exp(-(MathF.Log(100f) / zd) * MathF.Max(0f, deltaSeconds))
			: k;
		Distance = Lerp(Distance, _goalDistance, kZoom);
		FieldOfView = Lerp(FieldOfView, _goalFieldOfView, kZoom);
		Target = Vector3.Lerp(Target, _goalTarget, k);
	}

	private (Vector3 Target, float Yaw, float Pitch, float Distance)? _acceptedGoal;

	/// <summary>
	/// Anno 1800's camera terrain rule: a camera step is refused, not corrected. The zoom step <c>sub_1413e46c0</c> keeps the
	/// old camera when (1) the ground under the new eye (<c>sub_140288bc0</c>) is above <c>eye.y - MinFromHeight</c>
	/// (settings +0x28, camera.xml <c>&lt;Normal&gt;&lt;Settings&gt;</c>), or (2) a ray from the new eye toward the target
	/// (<c>sub_140287d20</c>) hits the terrain closer than <c>MinTerrainDistance</c> (settings +0x2c); <c>sub_1413e6020</c> makes
	/// the same clearance test for the orientation update, with heights below 0 taken as 0. Here every goal change (orbit,
	/// pan, zoom) is tested the same way: a refused goal returns to the last accepted one. Returns true when it refused.
	/// </summary>
	public bool EnforceTerrainRule(Func<float, float, float?> height, float minFromHeight, float minTerrainDistance)
	{
		if (height == null || !(minFromHeight > 0f))
		{
			return false;
		}
		float Ground(float x, float z) => MathF.Max(0f, height(x, z) ?? 0f);
		(Vector3 Target, float Yaw, float Pitch, float Distance) goal = (_goalTarget, _goalYaw, _goalPitch, _goalDistance);
		float cosPitch = MathF.Cos(goal.Pitch);
		Vector3 direction = new(cosPitch * MathF.Sin(goal.Yaw), MathF.Sin(goal.Pitch), cosPitch * MathF.Cos(goal.Yaw));
		Vector3 eye = goal.Target + (direction * goal.Distance);
		bool blocked = Ground(eye.X, eye.Z) > eye.Y - minFromHeight;
		if (!blocked && minTerrainDistance > 0f)
		{
			// The ray toward the target: only a hit nearer than MinTerrainDistance refuses the step.
			Vector3 toTarget = Vector3.Normalize(goal.Target - eye);
			const int Samples = 16;
			for (int i = 1; i <= Samples && !blocked; i++)
			{
				Vector3 point = eye + (toTarget * (minTerrainDistance * i / Samples));
				blocked = point.Y < Ground(point.X, point.Z);
			}
		}
		if (!blocked)
		{
			_acceptedGoal = goal;
			return false;
		}
		if (_acceptedGoal is not { } accepted)
		{
			// No accepted state yet (a start view inside the ground): the first move out of it is what gets tested.
			return false;
		}
		(_goalTarget, _goalYaw, _goalPitch, _goalDistance) = accepted;
		return true;
	}

	/// <summary>Left-drag: orbit. Pixels are converted to radians.</summary>
	public void Orbit(float deltaX, float deltaY)
	{
		// Grab convention: the scene turns with the cursor (the engine's own yaw sign is not recovered,
		// docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md section 9.1, so this is a viewer input rule).
		_goalYaw += deltaX * OrbitSensitivity;
		_goalPitch = Math.Clamp(_goalPitch + deltaY * OrbitSensitivity, MinPitch, MaxPitch);
	}

	/// <summary>
	/// Right/middle-drag: move the target in the view plane. The per-pixel world size comes from the
	/// vertical field of view and the viewport height, so panning tracks the cursor at any zoom.
	/// </summary>
	public void Pan(float deltaX, float deltaY, int viewportHeight)
	{
		if (viewportHeight <= 0)
		{
			return;
		}
		// Grab the ground: the point under the cursor follows it. A screen pixel at the target is
		// worldPerPixel wide; vertically it covers worldPerPixel / sin(pitch) of ground.
		float worldPerPixel = 2f * Distance * MathF.Tan(FieldOfView * 0.5f) / viewportHeight;
		float groundPerPixel = worldPerPixel / MathF.Max(0.2f, MathF.Sin(MathF.Abs(Pitch)));
		_goalTarget += -Right * (deltaX * worldPerPixel) + GroundForward * (deltaY * groundPerPixel);
	}

	/// <summary>Wheel: exponential zoom, clamped to the scene's derived limits.</summary>
	public void Zoom(float wheelSteps)
	{
		if (ZoomLadder is { Count: > 0 } ladder)
		{
			int step = wheelSteps < 0f ? 1 : wheelSteps > 0f ? -1 : 0;
			_zoomIndex = Math.Clamp(_zoomIndex + step, 0, ladder.Count - 1);
			ZoomPresetStep preset = ladder[_zoomIndex];
			_goalDistance = Math.Clamp(preset.Height / HeightToDistanceScale(Pitch), MinDistance, MaxDistance);
			_goalFieldOfView = preset.FieldOfView;
			return;
		}
		_goalDistance = Math.Clamp(_goalDistance * MathF.Pow(ZoomStep, wheelSteps), MinDistance, MaxDistance);
	}

	/// <summary>Keyboard pan, in fractions of the view height per press.</summary>
	public void PanSteps(float rightSteps, float upSteps)
	{
		float worldPerStep = 2f * Distance * MathF.Tan(FieldOfView * 0.5f) * 0.1f;
		_goalTarget += (Right * rightSteps + GroundForward * upSteps) * worldPerStep;
	}

	/// <summary>Re-centres the orbit on a world point without changing the viewing angle.</summary>
	public void Focus(Vector3 point)
	{
		_goalTarget = point;
	}

	/// <summary>Restores the framing the camera was created with.</summary>
	public void Reset()
	{
		Yaw = _homeYaw;
		Pitch = _homePitch;
		Distance = _homeDistance;
		Target = _homeTarget;
		FieldOfView = _homeFieldOfView;
		_goalYaw = _homeYaw;
		_goalPitch = _homePitch;
		_goalDistance = _homeDistance;
		_goalFieldOfView = _homeFieldOfView;
		_goalTarget = _homeTarget;
	}

	/// <summary>Sets the orbit yaw immediately and keeps the damped goal in sync.</summary>
	public void SetYaw(float yaw)
	{
		Yaw = yaw;
		_goalYaw = yaw;
	}

	/// <summary>Sets the pitch in radians, clamped to the shipped preset's MinPitch/MaxPitch.</summary>
	public void SetPitch(float pitch)
	{
		Pitch = Math.Clamp(pitch, MinPitch, MaxPitch);
		_goalPitch = Pitch;
	}

	/// <summary>Sets the orbit distance immediately (used by snapshot camera options).</summary>
	public void SetDistance(float distance)
	{
		Distance = Math.Clamp(distance, MinDistance, MaxDistance);
		_goalDistance = Distance;
	}

	/// <summary>Sets the look-at target immediately (used by snapshot camera options).</summary>
	public void SetTarget(Vector3 target)
	{
		Target = target;
		_goalTarget = target;
	}

	/// <summary>Jumps every smoothed value to its goal (used after framing).</summary>
	public void Snap()
	{
		_goalYaw = Yaw;
		_goalPitch = Pitch;
		_goalDistance = Distance;
		_goalFieldOfView = FieldOfView;
		_goalTarget = Target;
		_homeYaw = Yaw;
		_homePitch = Pitch;
		_homeDistance = Distance;
		_homeTarget = Target;
		_homeFieldOfView = FieldOfView;
	}

	private static float Lerp(float a, float b, float t)
	{
		return a + (b - a) * t;
	}

	/// <summary>Shortest-path angle interpolation, so a full turn never spins the long way.</summary>
	private static float LerpAngle(float a, float b, float t)
	{
		float delta = (b - a) % MathF.Tau;
		if (delta > MathF.PI)
		{
			delta -= MathF.Tau;
		}
		else if (delta < -MathF.PI)
		{
			delta += MathF.Tau;
		}
		return a + delta * t;
	}
}

