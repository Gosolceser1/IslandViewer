using System.Numerics;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's planar-reflection camera (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2)–§5.6.3, port recipe in
/// §5.6.7, and docs/anno1800/water/ANNO1800-WATER.md (old WATER-REFLECTION-MATH §1)–§2):
///
/// <list type="bullet">
/// <item>the view is the <b>main</b> view multiplied by the mirror about the water plane —
/// <c>V_mirror = R(h)·V_main</c>, <c>det = −1</c> — not a look-at rebuilt with a negative up vector,
/// which gives <c>det = +1</c> and misses the captured matrix by ~1.6 on row 1;</item>
/// <item>the projection is the camera's own, with the third column replaced by that plane in mirrored
/// camera space, so <c>clip.z</c> is zero exactly on the plane and negative below it. That
/// <b>is</b> the reflection clip: the engine keeps no separate clip-plane state
/// (<c>0x141c79ff0</c> rewrites only the view; the four projection entries are the plane).</item>
/// </list>
///
/// <para>
/// Geometry, world matrices and <c>cbTerrainRenderParams</c> are untouched: the captured per-object
/// block is byte-identical between the main and the reflection draw (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2)).
/// </para>
/// </summary>
internal static class ReflectionCamera
{
	/// <summary>
	/// Height of the mirror plane. An engine constant, not island data: <c>V_refl = R(h)·V_main</c>
	/// fits the captured matrices at <c>h = 0.02000119 / 0.01999980 / 0.01999471</c> on three frames,
	/// and the reflection projection's offset column is +0.0391235 / +0.0399017 / +0.0386968 off the
	/// main one (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2) table). <c>0.02f</c> is not a readable literal in Anno1800.exe — the
	/// pattern occurs 5 times, none of them a mirror setup — so it is the fitted value, printed on
	/// every run by <see cref="Report"/>.
	/// </summary>
	public const float MirrorHeight = 0.02f;

	/// <summary>
	/// <c>R(h) = { 1,0,0,0 | 0,-1,0,0 | 0,0,1,0 | 0,2h,0,1 }</c> (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2)), applied as a matrix
	/// product with the row-vector convention the viewer's camera and shaders use
	/// (<c>clip = p·M</c>): <c>V_mirror = R(h)·V_main</c>.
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
	/// The plane <c>y = height</c> as a homogeneous row <c>(0, 1, 0, −height)</c>, carried into the
	/// mirrored camera space by the inverse view: <c>plane_cam = plane_world · V_mirror⁻¹</c>, so
	/// <c>plane_cam · q = 0</c> for every camera-space point <c>q</c> whose world height is the plane.
	/// The normal is normalised (a rotation preserves its length; the divide is an identity for this
	/// camera, and keeps the expression right for any view).
	/// </summary>
	public static Vector4 MirrorPlane(Matrix4x4 mirrorView, float height)
	{
		Matrix4x4.Invert(mirrorView, out Matrix4x4 inverseView);
		// A plane is a covector: it transforms by the inverse transpose of the point transform, and
		// Vector4.Transform(v, A) computes v·A, so the transpose puts the inverse in the right order.
		// (The plain inverse is the point transform: with it the plane came out on the camera origin,
		// which the assertion below caught.)
		Vector4 plane = Vector4.Transform(new Vector4(0f, 1f, 0f, -height), Matrix4x4.Transpose(inverseView));
		// A plane is scale-invariant, and the scale is what the depth mapping is. The engine's
		// convention, measured on three frames, has clip.z positive above the plane and a positive
		// far-field asymptote P[2][2] (+0.2085 on 100367, below it negative and clipped), so the sign
		// is fixed by requiring the camera-space z coefficient to be positive.
		if (plane.Z < 0f)
		{
			plane = -plane;
		}
		float length = new Vector3(plane.X, plane.Y, plane.Z).Length();
		return length > 1e-8f ? plane / length : plane;
	}

	/// <summary>
	/// <c>P_oblique</c>: the camera's projection with its third column (the four flat indices
	/// <c>{2, 6, 10, 14}</c> of the engine's row-major dump) replaced by <paramref name="plane"/>.
	/// <c>P[0][2] = 0</c>, <c>P[1][2] = n_cam.y</c>, <c>P[2][2] = n_cam.z</c>,
	/// <c>P[3][2] = −d_cam</c> in the doc's notation with <c>n_cam·q = d_cam</c>; storing the fourth
	/// component of the homogeneous plane (<c>−d_cam</c>) is the same equation, which is why the
	/// captured column's w entry is <c>−42.5861282</c> for a plane whose <c>d_cam</c> is
	/// <c>+42.5819812</c> (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.3)). <c>clip.w</c> stays <c>z_cam</c> (<c>P[2][3] = 1</c>,
	/// <c>P[3][3] = 0</c>), so <c>ndc.z = (plane·q) / q.z</c>.
	/// </summary>
	public static Matrix4x4 ObliqueProjection(Matrix4x4 projection, Vector4 plane)
	{
		Matrix4x4 oblique = projection;
		oblique.M13 = plane.X;
		oblique.M23 = plane.Y;
		oblique.M33 = plane.Z;
		oblique.M43 = plane.W;
		return oblique;
	}

	/// <summary>The mirrored camera in one call: the view, the plane, the projection and their product.</summary>
	public static (Matrix4x4 View, Matrix4x4 Projection, Matrix4x4 ViewProjection, Vector4 Plane) Build(Matrix4x4 view, Matrix4x4 projection, float height)
	{
		Matrix4x4 mirrorView = MirrorView(view, height);
		Vector4 plane = MirrorPlane(mirrorView, height);
		Matrix4x4 oblique = ObliqueProjection(projection, plane);
		return (mirrorView, oblique, mirrorView * oblique, plane);
	}

	private static bool _reported;

	/// <summary>
	/// Prints the docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.7) checklist items 1, 3 and 4 once per process, with the numbers that
	/// decide them: the row-1 negation, <c>det = −1</c>, the row-3 offset <c>2h·row1</c>, and
	/// <c>ndc.z = 0</c> for three world points on the water plane. A violated identity prints as
	/// <c>RenderOmission</c>, so a broken mirror can never look like a working one in the log.
	/// </summary>
	public static void Report(OrbitCamera camera, Matrix4x4 view, Matrix4x4 mirrorView, Matrix4x4 oblique, Vector4 plane)
	{
		if (_reported)
		{
			return;
		}
		_reported = true;
		Vector4 mainRow1 = new(view.M21, view.M22, view.M23, view.M24);
		Vector4 mirrorRow1 = new(mirrorView.M21, mirrorView.M22, mirrorView.M23, mirrorView.M24);
		float determinant = mirrorView.GetDeterminant();
		// row3(mirror) == row3(main) + 2h·row1(main) (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2), measured Δ = +0.0391 = 2·0.02·0.978).
		Vector4 mainRow3 = new(view.M41, view.M42, view.M43, view.M44);
		Vector4 expectedRow3 = mainRow3 + (2f * MirrorHeight * mainRow1);
		Vector4 mirrorRow3 = new(mirrorView.M41, mirrorView.M42, mirrorView.M43, mirrorView.M44);
		float row3Delta = MathF.Max(MathF.Abs(expectedRow3.X - mirrorRow3.X), MathF.Max(MathF.Abs(expectedRow3.Y - mirrorRow3.Y), MathF.Max(MathF.Abs(expectedRow3.Z - mirrorRow3.Z), MathF.Abs(expectedRow3.W - mirrorRow3.W))));
		Matrix4x4 viewProjection = mirrorView * oblique;
		// Three world points the camera actually sees on the water: where the view ray meets the plane,
		// and two ±20 m beside it along the camera's right axis. The plane's own ndc.z must be 0 there.
		Vector3 eye = camera.Position;
		Vector3 forward = camera.Forward;
		float travel = MathF.Abs(forward.Y) > 1e-4f ? (MirrorHeight - eye.Y) / forward.Y : float.NaN;
		Vector3 center = float.IsFinite(travel) && travel > 0f ? eye + (forward * travel) : new Vector3(eye.X, MirrorHeight, eye.Z);
		Vector3 right = camera.Right;
		Span<float> depths = stackalloc float[3];
		for (int i = 0; i < 3; i++)
		{
			Vector3 point = center + (right * (20f * (i - 1)));
			Vector4 clip = Vector4.Transform(new Vector4(point.X, MirrorHeight, point.Z, 1f), viewProjection);
			depths[i] = MathF.Abs(clip.W) > 1e-6f ? clip.Z / clip.W : float.NaN;
		}
		float worst = MathF.Max(MathF.Abs(depths[0]), MathF.Max(MathF.Abs(depths[1]), MathF.Abs(depths[2])));
		// Above the plane must be positive and inside [0,1); one metre up at the same distance is a
		// sixth of the island's own 35 m relief where the island sits.
		Vector4 aboveClip = Vector4.Transform(new Vector4(center.X, MirrorHeight + 1f, center.Z, 1f), viewProjection);
		float above = MathF.Abs(aboveClip.W) > 1e-6f ? aboveClip.Z / aboveClip.W : float.NaN;
		bool rowFlipped = MathF.Abs(mirrorRow1.X + mainRow1.X) < 1e-5f && MathF.Abs(mirrorRow1.Y + mainRow1.Y) < 1e-5f
			&& MathF.Abs(mirrorRow1.Z + mainRow1.Z) < 1e-5f && MathF.Abs(mirrorRow1.W + mainRow1.W) < 1e-5f;
		bool determinantNegative = determinant is < -0.99f and > -1.01f;
		bool planeOnZero = worst < 1e-3f;
		bool abovePositive = above is > 0f and < 0.5f;
		Console.WriteLine(
			$"reflection camera: mirror plane y = {MirrorHeight} (engine constant, fitted on 3 captured frames), V_mirror = R({MirrorHeight})·V_main: "
			+ $"row1 {(rowFlipped ? "negated" : "NOT negated")} main ({mainRow1.X:0.######}, {mainRow1.Y:0.######}, {mainRow1.Z:0.######}) -> ({mirrorRow1.X:0.######}, {mirrorRow1.Y:0.######}, {mirrorRow1.Z:0.######}), "
			+ $"det {determinant:0.######}, row3 offset 2h·row1 max|Δ| {row3Delta:0.#######}, "
			+ $"P_oblique third column ({oblique.M13:0.#######}, {oblique.M23:0.#######}, {oblique.M33:0.#######}, {oblique.M43:0.#####}) = the plane in mirrored camera space, "
			+ $"ndc.z on the plane max|·| {worst:0.######} at {travel:0.#} m (three points 20 m apart), ndc.z 1 m above the plane {above:0.######}, far-field asymptote P[2][2] {oblique.M33:0.#####} "
			+ $"[docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.7) items 1/3/4]");
		if (!rowFlipped || !determinantNegative || !planeOnZero || !abovePositive)
		{
			Log.Omission("RO-WATER", "water.reflection.camera",
				$"the mirrored reflection camera violates its own identity (row1 negated {rowFlipped}, det {determinant:0.######}, ndc.z on the plane max|·| {worst:0.######}, ndc.z 1 m above the plane {above:0.######} - it must be positive and below 1 or the water clips the island); the reflected image is not the engine's mirror");
		}
		// The engine packs the mirrored eye into cbCamera (cCamPosition.y = −eye.y exactly). The water
		// does NOT read that block: it reads the MAIN pass's, because the reflection pass's
		// cCamDirection is garbage (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2), both bugs to reproduce, neither used here).
		Console.WriteLine(
			$"reflection camera: cbCamera for the reflection draw packs cCamPosition ({eye.X:0.####}, {-eye.Y:0.####}, {eye.Z:0.####}) (y negated: docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.7) item 2); "
			+ $"the water-side cCamDirection is the main pass's ({camera.Forward.X:0.######}, {camera.Forward.Y:0.######}, {camera.Forward.Z:0.######}), never the reflection pass's (0x141e4ddd0 packs +eye.y there, the engine bug)");
	}
}
