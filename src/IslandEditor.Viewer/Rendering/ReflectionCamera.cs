using System.Numerics;
using System.Buffers.Binary;

using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's planar-reflection camera (<c>sub_141dabfc0</c>, Anno 1800):
///
/// <list type="bullet">
/// <item>the view is the <b>main</b> view multiplied by the mirror about the water plane —
/// <c>V_mirror = R(h)·V_main</c>, <c>det = −1</c> — not a look-at rebuilt with a negative up vector,
/// which gives <c>det = +1</c> and misses the captured matrix by ~1.6 on row 1;</item>
/// <item><c>sub_141c79ff0</c> calls <c>sub_141fb0d50</c> to put the mirror plane in the projection's
/// clip-depth column; <c>sub_141c7b950</c> also puts the same plane in the CPU culling frustum.</item>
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
	public static float MirrorHeight => MirrorPlane is { } plane ? -plane.W / plane.Y : float.NaN;

	internal static Vector4? MirrorPlane => _mirrorPlane ??= ReadMirrorPlane();

	private static Vector4? _mirrorPlane;

	/// <summary>The plane loaded and stored by the reflection object constructor, sub_141ec2320.</summary>
	private static Vector4? ReadMirrorPlane()
	{
		const ulong PlaneAddress = 0x14550f920;
		if (!EngineConstant.Is(0x141ec2448, "0F2805D1D464030F11827C010000", "ReflectionMirrorPlane")
			|| GameExecutable.Anno1800?.Read(PlaneAddress, 4 * sizeof(float), out _) is not { } raw)
		{
			Log.NotFound("NF-REFLECTION-PLANE", "reflection.plane", "reflection: the mirror plane loaded at 0x141ec2448 could not be read from Anno1800.exe");
			return null;
		}
		ReadOnlySpan<byte> data = raw;
		Vector4 plane = new(
			BinaryPrimitives.ReadSingleLittleEndian(data),
			BinaryPrimitives.ReadSingleLittleEndian(data[sizeof(float)..]),
			BinaryPrimitives.ReadSingleLittleEndian(data[(2 * sizeof(float))..]),
			BinaryPrimitives.ReadSingleLittleEndian(data[(3 * sizeof(float))..]));
		if (plane.X != 0 || plane.Z != 0 || !float.IsFinite(-plane.W / plane.Y))
		{
			Log.NotFound("NF-REFLECTION-PLANE", "reflection.plane", $"reflection: the plane at 0x14550f920 is not a finite horizontal plane ({plane})");
			return null;
		}
		return plane;
	}

	internal static bool ValidateObliquePath() =>
		EngineConstant.Is(0x141c7a81e, "E82D653300", "ReflectionClipProjectionCall")
		&& EngineConstant.Is(0x141c7a84f, "E8FC643300", "ReflectionClipShaderProjectionCall")
		&& EngineConstant.Is(0x141fb1399, "440F2EC7", "ReflectionClipZeroComparison")
		&& EngineConstant.Is(0x141fb13cf, "0F86F0000000", "ReflectionClipPlaneOrientation");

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
	/// sub_141fb0d50: transform the world plane into clip space, then replace the depth column
	/// of the identity and concatenate it after the base projection. The other clip axes stay intact.
	/// </summary>
	internal static bool TryObliqueProjection(Matrix4x4 mirrorView, Matrix4x4 projection, Vector4 worldPlane, out Matrix4x4 result)
	{
		result = projection;
		if (!Matrix4x4.Invert(mirrorView * projection, out Matrix4x4 inverseViewProjection))
		{
			return false;
		}
		Vector3 normal = new(worldPlane.X, worldPlane.Y, worldPlane.Z);
		Vector4 clipPlane = Vector4.Transform(worldPlane / normal.Length(), Matrix4x4.Transpose(inverseViewProjection));
		if (!float.IsFinite(clipPlane.X) || !float.IsFinite(clipPlane.Y) || !float.IsFinite(clipPlane.Z) || !float.IsFinite(clipPlane.W))
		{
			return false;
		}
		if (clipPlane.W == 0)
		{
			return true; // Exact zero takes the input projection copy at 0x141fb13af.
		}
		if (clipPlane.W > 0)
		{
			clipPlane = -clipPlane;
		}
		Matrix4x4 adjustDepth = Matrix4x4.Identity;
		adjustDepth.M13 = clipPlane.X;
		adjustDepth.M23 = clipPlane.Y;
		adjustDepth.M33 = clipPlane.Z;
		adjustDepth.M43 = clipPlane.W;
		result = projection * adjustDepth;
		return true;
	}

}
