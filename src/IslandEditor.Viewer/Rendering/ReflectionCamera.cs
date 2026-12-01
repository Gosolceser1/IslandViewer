using System.Numerics;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's planar-reflection camera (<c>sub_141dabfc0</c>, Anno 1800):
///
/// <list type="bullet">
/// <item>the view is the <b>main</b> view multiplied by the mirror about the water plane —
/// <c>V_mirror = R(h)·V_main</c>, <c>det = −1</c> — not a look-at rebuilt with a negative up vector,
/// which gives <c>det = +1</c> and misses the captured matrix by ~1.6 on row 1;</item>
/// <item>the projection is the camera's own, <b>unchanged</b>: no oblique matrix, no clip plane in a
/// constant block (<c>sub_141c79ff0</c> rewrites only the view; the projection at <c>+0x210</c> is
/// copied from the main camera, and no GPU clip-plane write exists — PROVEN, decode B/§A);</item>
/// <item>the water line is used only when <b>choosing what to draw</b>: <c>sub_141c7b950</c> extracts the
/// six frustum planes from the reflected view×projection and replaces plane[0] (near) with the mirror
/// plane, so the CPU culling volume starts at the water and a box entirely below it is dropped. There is
/// no GPU clip at the water line; the terrain underside never reaches the map because the reflected view
/// (<c>det = −1</c>) turns its winding around and <c>sbTerrainReflectionCW</c> (terrain.fxh:2033 culls CW)
/// keeps the opposite face from the main pass.</item>
/// </list>
///
/// <para>
/// Geometry, world matrices and <c>cbTerrainRenderParams</c> are untouched: the captured per-object
/// block is byte-identical between the main and the reflection draw.
/// </para>
/// </summary>
internal static class ReflectionCamera
{
	/// <summary>
	/// Height of the mirror plane, <b>PROVEN</b>: the reflection object <c>[0x1462bc748]</c> stores its
	/// <c>+0x17c</c> float4 from the .xtext constant <c>0x14550f920</c> = <c>(0, 1, 0, −0.02)</c> and the
	/// constructor <c>sub_141ec2320</c> is the only writer of that field. It is the engine's number, not a
	/// fit; <see cref="Report"/> prints it on every run.
	/// </summary>
	public static float MirrorHeight => _mirrorHeight ??= ReadMirrorHeight();

	private static float? _mirrorHeight;

	/// <summary>The mirror plane read from Anno1800.exe at run time: float4 (n.x, n.y, n.z, d) at 0x14550f920; height = -d / n.y.</summary>
	private static float ReadMirrorHeight()
	{
		const ulong PlaneAddress = 0x14550f920;
		if (IslandEditor.Core.Games.GameExecutable.Anno1800 is not { } exe || exe.Read(PlaneAddress, 16, out string reason) is not { } raw)
		{
			Log.NotFound("NF-REFLECTION-PLANE", "reflection.plane", "reflection: Anno1800.exe is not open, so the mirror plane at 0x14550f920 cannot be read; the reflection pass has no mirror height");
			return float.NaN;
		}
		float ny = BitConverter.ToSingle(raw, 4), d = BitConverter.ToSingle(raw, 12);
		if (!(MathF.Abs(ny) > 1e-6f))
		{
			Log.NotFound("NF-REFLECTION-PLANE", "reflection.plane", $"reflection: the plane at 0x14550f920 reads ({BitConverter.ToSingle(raw, 0)}, {ny}, {BitConverter.ToSingle(raw, 8)}, {d}), which has no y normal; no mirror height");
			return float.NaN;
		}
		return -d / ny;
	}

	/// <summary>
	/// <c>R(h) = { 1,0,0,0 | 0,-1,0,0 | 0,0,1,0 | 0,2h,0,1 }</c> (the Householder reflection of
	/// <c>sub_141c79ff0</c> about <c>n = (0,1,0)</c>, <c>d = −h</c>), applied as a matrix product with the
	/// row-vector convention the viewer's camera and shaders use (<c>clip = p·M</c>):
	/// <c>V_mirror = R(h)·V_main</c>.
	/// </summary>
	public static Matrix4x4 MirrorView(Matrix4x4 view, float height)
	{
		Matrix4x4 mirror = new(
			1f, 0f, 0f, 0f,
			0f, -1f, 0f, 0f,
			0f, 0f, 1f, 0f,
			0f, 2f * height, 0f, 1f);
		return mirror * view;
	}

	/// <summary>
	/// The mirror plane <c>y = height</c> as a world-space homogeneous row <c>(0, 1, 0, −height)</c>, oriented
	/// inside-positive: <c>dot(plane, p) ≥ 0</c> above the water. This is the value the engine copies into the
	/// culling frustum's near plane (<c>sub_141c7b950</c>; the reflection object holds it at <c>+0x17c</c>).
	/// </summary>
	public static Vector4 WorldPlane(float height) => new(0f, 1f, 0f, -height);

	/// <summary>
	/// The mirrored camera in one call: the view, the <b>main</b> projection it keeps, and their product.
	/// There is no skewed matrix to return because the engine builds none.
	/// </summary>
	public static (Matrix4x4 View, Matrix4x4 Projection, Matrix4x4 ViewProjection) Build(Matrix4x4 view, Matrix4x4 projection, float height)
	{
		Matrix4x4 mirrorView = MirrorView(view, height);
		return (mirrorView, projection, mirrorView * projection);
	}

	private static bool _reported;

	/// <summary>
	/// Prints the identities that decide the mirror once per process, with the numbers: the row-1 negation,
	/// <c>det = −1</c>, the row-3 offset <c>2h·row1</c>, the unmodified projection, and the culling volume
	/// with the water line as its near plane. A violated identity prints as <c>RenderOmission</c>, so a broken
	/// mirror can never look like a working one in the log.
	/// </summary>
	public static void Report(OrbitCamera camera, Matrix4x4 view, Matrix4x4 mirrorView, Matrix4x4 projection, ReadOnlySpan<Vector4> cullingPlanes)
	{
		if (_reported)
		{
			return;
		}
		_reported = true;
		Vector4 mainRow1 = new(view.M21, view.M22, view.M23, view.M24);
		Vector4 mirrorRow1 = new(mirrorView.M21, mirrorView.M22, mirrorView.M23, mirrorView.M24);
		float determinant = mirrorView.GetDeterminant();
		// row3(mirror) == row3(main) + 2h·row1(main).
		Vector4 mainRow3 = new(view.M41, view.M42, view.M43, view.M44);
		Vector4 expectedRow3 = mainRow3 + (2f * MirrorHeight * mainRow1);
		Vector4 mirrorRow3 = new(mirrorView.M41, mirrorView.M42, mirrorView.M43, mirrorView.M44);
		float row3Delta = MathF.Max(MathF.Abs(expectedRow3.X - mirrorRow3.X), MathF.Max(MathF.Abs(expectedRow3.Y - mirrorRow3.Y), MathF.Max(MathF.Abs(expectedRow3.Z - mirrorRow3.Z), MathF.Abs(expectedRow3.W - mirrorRow3.W))));
		// The mirrored eye: R(h) reflects y about the water line (-y + 2h). It sits BELOW the plane, which is
		// exactly why the near plane of the culling volume - not the projection - has to be the water line.
		Vector3 eye = camera.Position;
		Vector3 forward = camera.Forward;
		Vector3 right = camera.Right;
		Vector3 mirroredEye = new(eye.X, -eye.Y + (2f * MirrorHeight), eye.Z);
		// Three world points the camera sees on the water: where the view ray meets the plane, and two ±20 m
		// beside it along the camera's right axis. They lie inside the culling volume (the near plane passes
		// through them), so their minimum signed distance over the six planes is >= 0.
		float travel = MathF.Abs(forward.Y) > 1e-4f ? (MirrorHeight - eye.Y) / forward.Y : float.NaN;
		Vector3 center = float.IsFinite(travel) && travel > 0f ? eye + (forward * travel) : new Vector3(eye.X, MirrorHeight, eye.Z);
		Span<float> minDistances = stackalloc float[3];
		Span<float> ndcDepths = stackalloc float[3];
		for (int i = 0; i < 3; i++)
		{
			Vector3 point = center + (right * (20f * (i - 1)));
			float minimum = float.PositiveInfinity;
			for (int p = 0; p < cullingPlanes.Length; p++)
			{
				Vector4 plane = cullingPlanes[p];
				minimum = MathF.Min(minimum, (plane.X * point.X) + (plane.Y * point.Y) + (plane.Z * point.Z) + plane.W);
			}
			minDistances[i] = minimum;
			Vector4 clip = Vector4.Transform(new Vector4(point.X, MirrorHeight, point.Z, 1f), mirrorView * projection);
			ndcDepths[i] = MathF.Abs(clip.W) > 1e-6f ? clip.Z / clip.W : float.NaN;
		}
		float worst = MathF.Min(minDistances[0], MathF.Min(minDistances[1], minDistances[2]));
		Vector4 nearPlane = cullingPlanes.Length > 4 ? cullingPlanes[4] : WorldPlane(MirrorHeight);
		float eyeBelowNear = (nearPlane.X * mirroredEye.X) + (nearPlane.Y * mirroredEye.Y) + (nearPlane.Z * mirroredEye.Z) + nearPlane.W;
		bool rowFlipped = MathF.Abs(mirrorRow1.X + mainRow1.X) < 1e-5f && MathF.Abs(mirrorRow1.Y + mainRow1.Y) < 1e-5f
			&& MathF.Abs(mirrorRow1.Z + mainRow1.Z) < 1e-5f && MathF.Abs(mirrorRow1.W + mainRow1.W) < 1e-5f;
		bool determinantNegative = determinant is < -0.99f and > -1.01f;
		// An oblique (water-plane) projection would write the plane into the third column P[1][2]; the engine's
		// projection keeps P[1][2] = 0 for this camera, so a non-zero value means the viewer re-introduced the skew.
		bool projectionUnskewed = MathF.Abs(projection.M13) < 1e-6f && MathF.Abs(projection.M23) < 1e-6f;
		bool waterLineInside = worst > -0.001f;
		bool eyeBelowWater = eyeBelowNear < -0.001f;
		Console.WriteLine(
			$"reflection camera: mirror plane y = {MirrorHeight} (PROVEN, 0x14550f920 -> [0x1462bc748]+0x17c), V_mirror = R({MirrorHeight})·V_main: "
			+ $"row1 {(rowFlipped ? "negated" : "NOT negated")} main ({mainRow1.X:0.######}, {mainRow1.Y:0.######}, {mainRow1.Z:0.######}) -> ({mirrorRow1.X:0.######}, {mirrorRow1.Y:0.######}, {mirrorRow1.Z:0.######}), "
			+ $"det {determinant:0.######}, row3 offset 2h·row1 max|Δ| {row3Delta:0.#######}");
		Console.WriteLine(
			$"reflection camera: projection = the main camera's, UNCHANGED (sub_141c79ff0 leaves +0x210 as copied): "
			+ $"P[1][2] {projection.M23:0.######}, P[2][2] {projection.M33:0.######}, P[3][2] {projection.M43:0.#####} - {(projectionUnskewed ? "no oblique skew (an oblique would write the mirror plane's camera-space normal into that column)" : "AN OBLIQUE THIRD COLUMN IS PRESENT")}");
		Console.WriteLine(
			$"reflection camera: culling near plane = the mirror plane (sub_141c7b950 replaces frustum plane[0] with [0x1462bc748]+0x17c), inside-positive: "
			+ $"three water points 20 m apart at {travel:0.#} m have min signed distance {minDistances[0]:0.####}/{minDistances[1]:0.####}/{minDistances[2]:0.####} "
			+ $"(the mirrored eye y {mirroredEye.Y:0.####} is {eyeBelowNear:0.####} on that plane, i.e. below it, so only the volume above the water is culled against); "
			+ $"the water line is not a projection plane, so ndc.z there varies ({ndcDepths[0]:0.####}/{ndcDepths[1]:0.####}/{ndcDepths[2]:0.####}) - the GPU has no water clip");
		if (!rowFlipped || !determinantNegative || !projectionUnskewed || !waterLineInside || !eyeBelowWater)
		{
			Log.Omission("RO-WATER", "water.reflection.camera",
				$"the mirrored reflection camera violates its own identity (row1 negated {rowFlipped}, det {determinant:0.######}, projection unskewed {projectionUnskewed}, water line inside the culling volume {waterLineInside} (min signed distance {worst:0.####}), mirrored eye below the water line {eyeBelowWater}); the reflected image is not the engine's mirror");
		}
		// The engine packs the mirrored eye into cbCamera (cCamPosition.y = −eye.y exactly). The water does
		// NOT read that block: it reads the MAIN pass's, because the reflection pass's cCamDirection is garbage
		// (both bugs are reproduced, neither is used here: the viewer's ocean pass reads its own constants).
		Console.WriteLine(
			$"reflection camera: cbCamera for the reflection draw packs cCamPosition ({eye.X:0.####}, {-eye.Y:0.####}, {eye.Z:0.####}) (y negated, the engine's packing); "
			+ $"the water-side cCamDirection is the main pass's ({camera.Forward.X:0.######}, {camera.Forward.Y:0.######}, {camera.Forward.Z:0.######}), never the reflection pass's (0x141e4ddd0 packs +eye.y there, the engine bug)");
	}
}
