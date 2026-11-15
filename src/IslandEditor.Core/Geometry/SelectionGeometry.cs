using System;
using System.Numerics;

namespace IslandEditor.Core.Geometry;

public static class SelectionGeometry
{
	public static double DistanceToSegment(double px, double py, double ax, double ay, double bx, double by)
	{
		double num = bx - ax;
		double num2 = by - ay;
		double num3 = num * num + num2 * num2;
		double num4 = ((num3 <= 1E-09) ? 0.0 : Math.Clamp(((px - ax) * num + (py - ay) * num2) / num3, 0.0, 1.0));
		double num5 = ax + num * num4;
		double num6 = ay + num2 * num4;
		return Math.Sqrt((px - num5) * (px - num5) + (py - num6) * (py - num6));
	}

	public static Vector3? RayPlane(Vector3 origin, Vector3 direction, Vector3 point, Vector3 normal)
	{
		float num = Vector3.Dot(direction, normal);
		if (MathF.Abs(num) < 1E-06f)
		{
			return null;
		}
		float num2 = Vector3.Dot(point - origin, normal) / num;
		return origin + direction * num2;
	}

	public static bool RayHitsBox(Vector3 origin, Vector3 direction, Vector3 min, Vector3 max, out float distance)
	{
		distance = 0f;
		float num = 0f;
		float num2 = float.MaxValue;
		for (int i = 0; i < 3; i++)
		{
			float num3 = AxisOf(origin, i);
			float num4 = AxisOf(direction, i);
			float num5 = AxisOf(min, i);
			float num6 = AxisOf(max, i);
			if (MathF.Abs(num4) < 1E-08f)
			{
				if (num3 < num5 || num3 > num6)
				{
					return false;
				}
				continue;
			}
			float num7 = (num5 - num3) / num4;
			float num8 = (num6 - num3) / num4;
			if (num7 > num8)
			{
				float num9 = num8;
				num8 = num7;
				num7 = num9;
			}
			num = MathF.Max(num, num7);
			num2 = MathF.Min(num2, num8);
			if (num > num2)
			{
				return false;
			}
		}
		distance = num;
		return true;
	}

	private static float AxisOf(Vector3 v, int axis)
	{
		return axis switch
		{
			1 => v.Y, 
			0 => v.X, 
			_ => v.Z, 
		};
	}
}
