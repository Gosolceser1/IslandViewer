using System.Globalization;
using System.Numerics;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>What kind of water surface or volume a click landed on.</summary>
public enum WaterHitKind
{
	/// <summary>A shipped River ribbon (the strip vsRiver draws).</summary>
	River,
	/// <summary>A shipped Lake polygon (the ear-clipped list vsLake draws).</summary>
	Lake,
	/// <summary>The ocean surface: the patch cascade at the shipped y = 0 (cMtxOceanLocal/cMtxOceanWorld).</summary>
	Ocean,
	/// <summary>A waterfall emitter's particle box (quad pass or volume line).</summary>
	Waterfall,
	/// <summary>A ShaderID 7 (model_water.fx) part instance.</summary>
	ModelWater,
	/// <summary>A cut-out volume placement (CUT_OUT_TERRAIN / CUT_OUT_WATER).</summary>
	Cutout,
}

/// <summary>One water hit: which object (<see cref="Index"/> into the viewer's own list), which sub-element and where.</summary>
public readonly record struct WaterHit(WaterHitKind Kind, int Index, int Sub, float Distance, Vector3 Point);

/// <summary>
/// Ray tests against the water geometry the viewer actually draws. Nothing here holds a game value: the
/// inputs are the vertex positions, transforms and bounds the draw uses.
/// </summary>
public static class WaterRay
{
	/// <summary>Nearest hit of a triangle list (indices into <paramref name="vertices"/>), closer than <paramref name="nearest"/>.</summary>
	public static bool TriangleList(Vector3 origin, Vector3 direction, IReadOnlyList<Vector3> vertices, IReadOnlyList<uint> indices, ref float nearest)
	{
		bool hit = false;
		for (int i = 0; i + 2 < indices.Count; i += 3)
		{
			if (ObjectInspector.RayTriangle(origin, direction, vertices[(int)indices[i]], vertices[(int)indices[i + 1]], vertices[(int)indices[i + 2]], out float t) && t < nearest)
			{
				nearest = t;
				hit = true;
			}
		}
		return hit;
	}

	/// <summary>Nearest hit of a triangle strip (D3D topology TRIANGLESTRIP: triangle k is v[k], v[k+1], v[k+2]).</summary>
	public static bool TriangleStrip(Vector3 origin, Vector3 direction, IReadOnlyList<Vector3> vertices, ref float nearest)
	{
		bool hit = false;
		for (int k = 0; k + 2 < vertices.Count; k++)
		{
			if (ObjectInspector.RayTriangle(origin, direction, vertices[k], vertices[k + 1], vertices[k + 2], out float t) && t < nearest)
			{
				nearest = t;
				hit = true;
			}
		}
		return hit;
	}

	/// <summary>The ray parameter where it crosses the horizontal plane at <paramref name="y"/>, in front of the origin.</summary>
	public static bool HorizontalPlane(Vector3 origin, Vector3 direction, float y, out float t)
	{
		t = 0f;
		if (direction.Y == 0f || !float.IsFinite(direction.Y))
		{
			return false;
		}
		t = (y - origin.Y) / direction.Y;
		return t > 0f && float.IsFinite(t);
	}

	/// <summary>
	/// Entry distance into the box <c>centre ± halfExtent</c> in the local frame of <paramref name="world"/>
	/// (scale, rotation, translation), measured along the world ray. An origin inside the box hits at 0.
	/// </summary>
	public static bool Box(Vector3 origin, Vector3 direction, Vector3 centre, Vector3 halfExtent, Matrix4x4 world, out float t)
	{
		t = 0f;
		if (!Matrix4x4.Invert(world, out Matrix4x4 inverse))
		{
			return false;
		}
		// Not normalised: t along the local ray is t along the world ray.
		Vector3 o = Vector3.Transform(origin, inverse);
		Vector3 d = Vector3.TransformNormal(direction, inverse);
		Vector3 min = centre - Vector3.Abs(halfExtent), max = centre + Vector3.Abs(halfExtent);
		float near = 0f, far = float.MaxValue;
		for (int axis = 0; axis < 3; axis++)
		{
			if (d[axis] == 0f)
			{
				if (o[axis] < min[axis] || o[axis] > max[axis])
				{
					return false;
				}
				continue;
			}
			float t0 = (min[axis] - o[axis]) / d[axis];
			float t1 = (max[axis] - o[axis]) / d[axis];
			near = MathF.Max(near, MathF.Min(t0, t1));
			far = MathF.Min(far, MathF.Max(t0, t1));
			if (near > far)
			{
				return false;
			}
		}
		t = near;
		return true;
	}

	/// <summary>Nearest hit of <paramref name="mesh"/> placed by <paramref name="world"/>, closer than <paramref name="nearest"/>.</summary>
	public static bool Mesh(Vector3 origin, Vector3 direction, RdmMesh mesh, Matrix4x4 world, ref float nearest)
	{
		if (mesh.Indices.Length < 3 || !Matrix4x4.Invert(world, out Matrix4x4 inverse))
		{
			return false;
		}
		Vector3 o = Vector3.Transform(origin, inverse);
		Vector3 d = Vector3.TransformNormal(direction, inverse);
		if (!Box(o, d, (mesh.BoundsMin + mesh.BoundsMax) * 0.5f, (mesh.BoundsMax - mesh.BoundsMin) * 0.5f, Matrix4x4.Identity, out float entry) || entry > nearest)
		{
			return false;
		}
		bool hit = false;
		for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
		{
			if (ObjectInspector.RayTriangle(o, d, mesh.Vertices[mesh.Indices[i]].Position, mesh.Vertices[mesh.Indices[i + 1]].Position, mesh.Vertices[mesh.Indices[i + 2]].Position, out float t) && t < nearest)
			{
				nearest = t;
				hit = true;
			}
		}
		return hit;
	}

	/// <summary>The placement transform the prop draw builds (scale, rotation, translation; Dx12Viewer.Frame / ObjectInspector).</summary>
	public static bool TryInstanceWorld(IslandPropInstance instance, out Matrix4x4 world)
	{
		world = default;
		if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
		{
			return false;
		}
		world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
			* Matrix4x4.CreateFromQuaternion(instance.Rotation)
			* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
		return true;
	}
}

/// <summary>Formatting helpers for the water inspector body.</summary>
internal static class WaterText
{
	public static string N(float value) => float.IsFinite(value) ? value.ToString("0.####", CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);

	public static string V(Vector2 v) => $"{N(v.X)}, {N(v.Y)}";

	public static string V(Vector3 v) => $"{N(v.X)}, {N(v.Y)}, {N(v.Z)}";

	public static InfoEntry Ok(string term, string value, string stage = "") => new(InfoLineKind.Ok, term, value, stage);

	public static InfoEntry Warn(string term, string value, string stage = "") => new(InfoLineKind.Warn, term, value, stage);

	public static InfoEntry Error(string term, string value, string stage = "") => new(InfoLineKind.Error, term, value, stage);

	public static InfoEntry Note(string term, string value) => new(InfoLineKind.Note, term, value);

	/// <summary>A declared field, or the serializer default with that label when the document omits it.</summary>
	public static InfoEntry Declared<T>(string term, T? declared, string defaultValue, string defaultSource) where T : struct =>
		declared is { } value
			? InfoEntry.Island(term, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "", "<" + term + ">")
			: Warn(term, $"{defaultValue} (absent in the document, so the serializer default applies) [EXE {defaultSource}, read from Anno1800.exe]", "default");

	/// <summary>
	/// The run's RenderOmission / NOT FOUND / error lines whose text names any of <paramref name="keys"/>, as warn rows.
	/// Read from <see cref="DebugLog.Snapshot"/> (the log is the source; nothing is re-derived).
	/// </summary>
	public static void AppendLog(List<InfoEntry> entries, IReadOnlyList<LogEntry> log, IEnumerable<string> keys)
	{
		string[] wanted = keys.Where(key => !string.IsNullOrEmpty(key)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
		entries.Add(InfoEntry.Section("LOG"));
		int matched = 0;
		foreach (LogEntry line in log)
		{
			if (line.Kind is not (LogKind.Omission or LogKind.NotFound or LogKind.Error)
				|| !wanted.Any(key => line.Text.Contains(key, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			string code = line.Kind switch
			{
				LogKind.Omission => Log.OmissionCode(line.Text),
				LogKind.NotFound => Log.NotFoundCode(line.Text),
				_ => "ERROR",
			};
			entries.Add(new InfoEntry(line.Kind == LogKind.Error ? InfoLineKind.Error : InfoLineKind.Warn, code, line.Text, line.Kind.ToString()));
			matched++;
		}
		if (matched == 0)
		{
			entries.Add(Note("none", $"no omission, not-found or error line in this run names {string.Join(", ", wanted)}"));
		}
	}
}
