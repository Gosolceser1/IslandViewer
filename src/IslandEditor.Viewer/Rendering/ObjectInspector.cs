using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Finds the object under a world-space ray and writes out everything the viewer holds about it. Picking
/// tests the object's own shipped triangles; the description reads the model and material records by
/// reflection, so a field added to them later is shown without touching this class.
/// </summary>
internal static class ObjectInspector
{
	public readonly record struct Hit(int InstanceIndex, float Distance);

	/// <summary>The nearest instance the ray hits in front of <paramref name="maxDistance"/>, or null.</summary>
	public static Hit? Pick(PropScene scene, Vector3 origin, Vector3 direction, float maxDistance)
	{
		Hit? best = null;
		float nearest = maxDistance;
		for (int i = 0; i < scene.Instances.Count; i++)
		{
			IslandPropInstance instance = scene.Instances[i];
			if (instance.FileIndex < 0 || instance.FileIndex >= scene.Models.Count)
			{
				continue;
			}
			RdmMesh mesh = scene.Models[instance.FileIndex].Mesh;
			if (mesh.Indices.Length < 3 || !TryWorld(instance, out Matrix4x4 world) || !Matrix4x4.Invert(world, out Matrix4x4 inverse))
			{
				continue;
			}
			// Not normalised on purpose: a parameter t along this local ray is the same t along the world ray.
			Vector3 localOrigin = Vector3.Transform(origin, inverse);
			Vector3 localDirection = Vector3.TransformNormal(direction, inverse);
			if (!RayHitsBox(localOrigin, localDirection, mesh.BoundsMin, mesh.BoundsMax, nearest))
			{
				continue;
			}
			for (int t = 0; t + 2 < mesh.Indices.Length; t += 3)
			{
				if (RayTriangle(localOrigin, localDirection, mesh.Vertices[mesh.Indices[t]].Position, mesh.Vertices[mesh.Indices[t + 1]].Position, mesh.Vertices[mesh.Indices[t + 2]].Position, out float distance) && distance < nearest)
				{
					nearest = distance;
					best = new Hit(i, distance);
				}
			}
		}
		return best;
	}

	/// <summary>Möller–Trumbore, both faces: a double-sided or inward-facing surface is still clickable.</summary>
	public static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float t)
	{
		t = 0f;
		Vector3 edge1 = b - a;
		Vector3 edge2 = c - a;
		Vector3 p = Vector3.Cross(direction, edge2);
		float determinant = Vector3.Dot(edge1, p);
		if (determinant == 0f || !float.IsFinite(determinant))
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
		return t > 0f;
	}

	/// <summary>Slab test against the mesh bounds, as far as <paramref name="maxT"/>.</summary>
	private static bool RayHitsBox(Vector3 origin, Vector3 direction, Vector3 min, Vector3 max, float maxT)
	{
		float near = 0f;
		float far = maxT;
		for (int axis = 0; axis < 3; axis++)
		{
			float d = direction[axis];
			if (d == 0f)
			{
				if (origin[axis] < min[axis] || origin[axis] > max[axis])
				{
					return false;
				}
				continue;
			}
			float t0 = (min[axis] - origin[axis]) / d;
			float t1 = (max[axis] - origin[axis]) / d;
			near = MathF.Max(near, MathF.Min(t0, t1));
			far = MathF.Min(far, MathF.Max(t0, t1));
			if (near > far)
			{
				return false;
			}
		}
		return true;
	}

	private static bool TryWorld(IslandPropInstance instance, out Matrix4x4 world)
	{
		world = default;
		if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
		{
			return false;
		}
		// The same transform the draw builds (Dx12Viewer.Frame).
		world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
			* Matrix4x4.CreateFromQuaternion(instance.Rotation)
			* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
		return true;
	}

	/// <summary>Every field the viewer holds for one placed object.</summary>
	public static string Describe(PropScene scene, int index)
	{
		IslandPropInstance instance = scene.Instances[index];
		PropModel model = scene.Models[instance.FileIndex];
		StringBuilder text = new();
		text.Append(Path.GetFileNameWithoutExtension(model.DeclaredPath)).Append("\r\n");
		text.Append($"instance {index + 1:N0} of {scene.Instances.Count:N0}, model {instance.FileIndex + 1:N0} of {scene.Models.Count:N0}\r\n");
		text.Append("\r\n[placement]\r\n");
		Row(text, "position x", instance.Position.X);
		Row(text, "position height", instance.Position.Y);
		Row(text, "position z", instance.Position.Z);
		(float yaw, float tiltX, float tiltZ) = Euler(instance.Rotation);
		Row(text, "turn (deg)", yaw);
		Row(text, "tilt x (deg)", tiltX);
		Row(text, "tilt z (deg)", tiltZ);
		Row(text, "rotation (quaternion)", instance.Rotation);
		Row(text, "scale x", instance.Scale.X);
		Row(text, "scale y", instance.Scale.Y);
		Row(text, "scale z", instance.Scale.Z);
		Row(text, "colour", instance.Color);
		Row(text, "adapts to terrain height", instance.AdaptTerrainHeight);
		if (scene.PlacementOrigins.TryGetValue(index, out IslandPlacementInstance? origin))
		{
			text.Append("\r\n[placed object, as the island document declares it]\r\n");
			Fields(text, origin);
		}
		text.Append("\r\n[model]\r\n");
		Fields(text, model, nameof(PropModel.Material), nameof(PropModel.Mesh));
		text.Append("\r\n[mesh]\r\n");
		Row(text, "vertices", model.Mesh.Vertices.Length);
		Row(text, "triangles", model.Mesh.Indices.Length / 3);
		Row(text, "bounds min", model.Mesh.BoundsMin);
		Row(text, "bounds max", model.Mesh.BoundsMax);
		text.Append("\r\n[material]\r\n");
		Fields(text, model.Material);
		return text.ToString();
	}

	public static string DescribeTerrain(Vector3 point)
	{
		StringBuilder text = new("Terrain\r\n\r\n");
		Row(text, "position x", point.X);
		Row(text, "height", point.Y);
		Row(text, "position z", point.Z);
		return text.ToString();
	}

	private static (float Yaw, float TiltX, float TiltZ) Euler(Quaternion q)
	{
		const double ToDegrees = 180.0 / Math.PI;
		double sinp = 2 * (q.W * q.X - q.Y * q.Z);
		double tiltX = Math.Abs(sinp) >= 1 ? Math.CopySign(Math.PI / 2, sinp) : Math.Asin(sinp);
		double yaw = Math.Atan2(2 * (q.W * q.Y + q.X * q.Z), 1 - 2 * (q.X * q.X + q.Y * q.Y));
		double tiltZ = Math.Atan2(2 * (q.W * q.Z + q.X * q.Y), 1 - 2 * (q.X * q.X + q.Z * q.Z));
		return ((float)(yaw * ToDegrees), (float)(tiltX * ToDegrees), (float)(tiltZ * ToDegrees));
	}

	private static void Fields(StringBuilder text, object record, params string[] skip)
	{
		foreach (PropertyInfo property in record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			if (property.GetIndexParameters().Length == 0 && !skip.Contains(property.Name) && property.Name != "EqualityContract")
			{
				Row(text, property.Name, property.GetValue(record));
			}
		}
	}

	private static void Row(StringBuilder text, string name, object? value)
	{
		text.Append(name).Append(": ").Append(Format(value)).Append("\r\n");
	}

	private static string Format(object? value) => value switch
	{
		null => "(none)",
		string s => s.Length == 0 ? "(empty)" : s,
		float f => f.ToString("0.####", CultureInfo.InvariantCulture),
		IEnumerable items => "[" + string.Join(", ", items.Cast<object?>().Select(Format)) + "]",
		IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
		_ => value.ToString() ?? "(none)",
	};
}
