using System;
using System.Collections.Generic;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Paths;

/// <summary>
/// One point of an engine BezierPath, laid out exactly as <c>AddPoint</c> (0x14227e3b0) writes it:
/// 60 bytes, four float triples, one float pair and one scalar.
/// </summary>
/// <remarks>
/// Proven fields (read by the engine's own code):
/// <list type="bullet">
/// <item><c>Position</c> (+0x00): read as three floats by the bounds recompute (0x14a3c40f0) and the
/// tessellator.</item>
/// <item><c>InTangent</c> (+0x0C) and <c>OutTangent</c> (+0x18): written by the tangent update
/// (0x14227e690) on every edit.</item>
/// </list>
/// The remaining 24 bytes (+0x24, +0x2C, +0x30) are written from the script arguments but no reader
/// was found for them in this build; they are kept so the record stays byte-exact.
/// </remarks>
public struct BezierPoint
{
	public Float3 Position;
	public Float3 InTangent;
	public Float3 OutTangent;
	public float Extra0;
	public float Extra1;
	public float Extra2;
	public Float3 Extra3;

	/// <summary>Record size in bytes: 12 + 12 + 12 + 8 + 4 + 12 = 60 (0x3C), the point stride.</summary>
	public const int SizeInBytes = 60;
}

/// <summary>
/// Reference implementation of the game's <c>rdsdk</c> "BezierPath" curve, derived from the
/// decompiled Anno 117 code. It reproduces behaviour that is proven by instructions; anything not
/// proven is either absent or explicitly marked.
/// </summary>
/// <remarks>
/// Sources (Anno 117, image base 0x140000000):
/// <list type="bullet">
/// <item><c>Reset</c> 0x14227e2a0 and the BezierCurve property parser 0x142ca4ab0: the defaults.</item>
/// <item><c>AddPoint</c> 0x14227e330 / 0x14227e3b0: the 60-byte record and the append order.</item>
/// <item><c>DeletePoint</c> 0x14227e4c0: remove by index, then recompute.</item>
/// <item>tangent update 0x14227e690: the four neighbour cases in <see cref="RecomputeTangents"/>.</item>
/// <item>bounds 0x14a3c40f0: <c>Minimum</c>/<c>Maximum</c> are the bounding box of the control
/// points, not a parameter range.</item>
/// </list>
/// Not reproduced: the engine's flattening loop (it compares against <c>SegmentMinimum</c> from the
/// object and 0.001 from the global 0x14638bfbc). <see cref="Length"/> therefore integrates
/// numerically with a documented step, which is a reference rule and not a game value.
/// </remarks>
public sealed class BezierPath
{
	/// <summary>Default tangent scale, <c>0x3e2aaaab</c> = 1/6 (Reset 0x14227e2e0).</summary>
	public const float DefaultTangentScale = 0.16666667f;

	/// <summary>Default segment minimum, <c>0x3dcccccd</c> = 0.1 (Reset 0x14227e2e9).</summary>
	public const float DefaultSegmentMinimum = 0.1f;

	/// <summary>Default segment threshold, <c>0x3a83126f</c> = 0.001 (Reset 0x14227e2f0).</summary>
	public const float DefaultSegmentThreshold = 0.001f;

	/// <summary>Default path colour, <c>0xffff00ff</c> (Reset 0x14227e317).</summary>
	public const uint DefaultPathColor = 0xffff00ff;

	/// <summary>Sampling density used by <see cref="Length"/>. Reference rule, not a game value.</summary>
	public const int LengthSamplesPerSegment = 64;

	private readonly List<BezierPoint> _points = new();

	public float TangentScale { get; set; } = DefaultTangentScale;
	public float SegmentMinimum { get; set; } = DefaultSegmentMinimum;
	public float SegmentThreshold { get; set; } = DefaultSegmentThreshold;
	public bool Closed { get; set; }
	public uint PathColor { get; set; } = DefaultPathColor;

	public IReadOnlyList<BezierPoint> Points => _points;

	/// <summary>Bounding box minimum xyz, object +0x50 (0x14a3c40f0).</summary>
	public Float3 Minimum { get; private set; }

	/// <summary>Bounding box maximum xyz, object +0x5c (0x14a3c40f0).</summary>
	public Float3 Maximum { get; private set; }

	/// <summary><c>Reset</c> (0x14227e2a0): clear both vectors and restore every default.</summary>
	public void Reset()
	{
		_points.Clear();
		TangentScale = DefaultTangentScale;
		SegmentMinimum = DefaultSegmentMinimum;
		SegmentThreshold = DefaultSegmentThreshold;
		Closed = false;
		PathColor = DefaultPathColor;
		Minimum = default;
		Maximum = default;
	}

	/// <summary><c>AddPoint</c> (0x14227e3b0): append a point and recompute.</summary>
	/// <returns>The index of the appended point, as the engine returns it.</returns>
	public int AddPoint(Float3 position, Float3 inTangent, Float3 outTangent,
		float extra0 = 0, float extra1 = 0, float extra2 = 0, Float3 extra3 = default)
	{
		_points.Add(new BezierPoint
		{
			Position = position,
			InTangent = inTangent,
			OutTangent = outTangent,
			Extra0 = extra0,
			Extra1 = extra1,
			Extra2 = extra2,
			Extra3 = extra3,
		});
		Recompute();
		return _points.Count - 1;
	}

	/// <summary><c>DeletePoint</c> (0x14227e4c0): remove by index, ignoring invalid indices.</summary>
	public bool DeletePoint(int index)
	{
		if (index < 0 || index >= _points.Count)
		{
			return false;
		}

		_points.RemoveAt(index);
		Recompute();
		return true;
	}

	/// <summary>Recompute tangents, then the bounding box, which is what every edit triggers.</summary>
	public void Recompute()
	{
		RecomputeTangents();
		RecomputeBounds();
	}

	/// <summary>
	/// Tangent update, 0x14227e690. Neighbours wrap when <see cref="Closed"/> is set.
	/// </summary>
	/// <remarks>
	/// The four cases are the engine's (docs/anno117/BEZIERPATH.md §4): no neighbour means both
	/// tangents zero; one neighbour means <c>(neighbour − current) × TangentScale</c>, mirrored; both
	/// neighbours means the neighbour difference with its length clamped to
	/// <c>TangentScale × distance(current, that neighbour)</c>.
	/// </remarks>
	public void RecomputeTangents()
	{
		int count = _points.Count;
		if (count == 0)
		{
			return;
		}

		for (int i = 0; i < count; i++)
		{
			BezierPoint point = _points[i];
			bool hasPrev = i > 0 || (Closed && count > 1);
			bool hasNext = i < count - 1 || (Closed && count > 1);
			int prevIndex = i > 0 ? i - 1 : count - 1;
			int nextIndex = i < count - 1 ? i + 1 : 0;

			if (hasPrev && hasNext)
			{
				Float3 prev = _points[prevIndex].Position;
				Float3 next = _points[nextIndex].Position;
				point.InTangent = ClampLength(
					Subtract(prev, next), TangentScale * Distance(prev, point.Position));
				point.OutTangent = ClampLength(
					Subtract(next, prev), TangentScale * Distance(next, point.Position));
			}
			else if (hasNext)
			{
				Float3 next = _points[nextIndex].Position;
				point.InTangent = Scale(Subtract(point.Position, next), TangentScale);
				point.OutTangent = Scale(Subtract(next, point.Position), TangentScale);
			}
			else if (hasPrev)
			{
				Float3 prev = _points[prevIndex].Position;
				// 0x14227e690, "prev only": in = (prev − cur)·s, out = (cur − prev)·s.
				point.InTangent = Scale(Subtract(prev, point.Position), TangentScale);
				point.OutTangent = Scale(Subtract(point.Position, prev), TangentScale);
			}
			else
			{
				point.InTangent = default;
				point.OutTangent = default;
			}

			_points[i] = point;
		}
	}

	/// <summary>Bounding box of the control-point positions (0x14a3c40f0).</summary>
	public void RecomputeBounds()
	{
		if (_points.Count == 0)
		{
			Minimum = default;
			Maximum = default;
			return;
		}

		float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
		float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
		foreach (BezierPoint p in _points)
		{
			minX = MathF.Min(minX, p.Position.X);
			minY = MathF.Min(minY, p.Position.Y);
			minZ = MathF.Min(minZ, p.Position.Z);
			maxX = MathF.Max(maxX, p.Position.X);
			maxY = MathF.Max(maxY, p.Position.Y);
			maxZ = MathF.Max(maxZ, p.Position.Z);
		}

		Minimum = new Float3(minX, minY, minZ);
		Maximum = new Float3(maxX, maxY, maxZ);
	}

	/// <summary>Number of cubic segments: points − 1, plus one when closed.</summary>
	public int SegmentCount => _points.Count < 2 ? 0 : (_points.Count - 1) + (Closed ? 1 : 0);

	/// <summary>
	/// The four control points of segment <paramref name="index"/>: the point, the point plus its
	/// outgoing tangent, the next point plus its incoming tangent, and the next point.
	/// </summary>
	public (Float3 P0, Float3 C1, Float3 C2, Float3 P1) GetSegment(int index)
	{
		if (index < 0 || index >= SegmentCount)
		{
			throw new ArgumentOutOfRangeException(nameof(index));
		}

		BezierPoint a = _points[index];
		BezierPoint b = _points[(index + 1) % _points.Count];
		return (a.Position,
			Add(a.Position, a.OutTangent),
			Add(b.Position, b.InTangent),
			b.Position);
	}

	/// <summary>
	/// Evaluate the curve at segment parameter <paramref name="t"/> in [0,1] (0 = first point,
	/// 1 = last, or back to the first when closed). Standard cubic evaluation of the control points
	/// from <see cref="GetSegment"/>; the engine's flattening step is not reproduced.
	/// </summary>
	public Float3 Evaluate(float t)
	{
		int segments = SegmentCount;
		if (segments == 0)
		{
			return _points.Count == 1 ? _points[0].Position : default;
		}

		float scaled = Math.Clamp(t, 0f, 1f) * segments;
		int index = Math.Min((int)scaled, segments - 1);
		return EvaluateSegment(index, scaled - index);
	}

	/// <summary>Evaluate one segment at local parameter <paramref name="t"/>.</summary>
	public Float3 EvaluateSegment(int index, float t)
	{
		(Float3 p0, Float3 c1, Float3 c2, Float3 p1) = GetSegment(index);
		float u = 1f - t;
		float b0 = u * u * u;
		float b1 = 3f * u * u * t;
		float b2 = 3f * u * t * t;
		float b3 = t * t * t;
		return Add(
			Add(Scale(p0, b0), Scale(c1, b1)),
			Add(Scale(c2, b2), Scale(p1, b3)));
	}

	/// <summary>Unit tangent of the curve at segment parameter <paramref name="t"/>.</summary>
	public Float3 EvaluateDirection(float t)
	{
		int segments = SegmentCount;
		if (segments == 0)
		{
			return default;
		}

		float scaled = Math.Clamp(t, 0f, 1f) * segments;
		int index = Math.Min((int)scaled, segments - 1);
		(Float3 p0, Float3 c1, Float3 c2, Float3 p1) = GetSegment(index);
		float local = scaled - index;
		float u = 1f - local;
		Float3 derivative = Add(
			Add(Scale(Subtract(c1, p0), 3f * u * u),
				Scale(Subtract(c2, c1), 6f * u * local)),
			Scale(Subtract(p1, c2), 3f * local * local));
		float length = LengthOf(derivative);
		return length > 0f ? Scale(derivative, 1f / length) : default;
	}

	/// <summary>
	/// Curve length. Reference approximation: <see cref="LengthSamplesPerSegment"/> chord sums per
	/// segment. The engine's own subdivision (SegmentMinimum + the global 0.001) is not reproduced.
	/// </summary>
	public float Length()
	{
		int segments = SegmentCount;
		if (segments == 0)
		{
			return 0f;
		}

		float total = 0f;
		for (int s = 0; s < segments; s++)
		{
			Float3 previous = EvaluateSegment(s, 0f);
			for (int i = 1; i <= LengthSamplesPerSegment; i++)
			{
				Float3 current = EvaluateSegment(s, i / (float)LengthSamplesPerSegment);
				total += Distance(previous, current);
				previous = current;
			}
		}

		return total;
	}

	private static Float3 Add(Float3 a, Float3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

	private static Float3 Subtract(Float3 a, Float3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

	private static Float3 Scale(Float3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);

	private static float LengthOf(Float3 a) => MathF.Sqrt((a.X * a.X) + (a.Y * a.Y) + (a.Z * a.Z));

	private static float Distance(Float3 a, Float3 b) => LengthOf(Subtract(a, b));

	private static Float3 ClampLength(Float3 value, float maxLength)
	{
		float length = LengthOf(value);
		if (length <= maxLength || length == 0f)
		{
			return value;
		}

		return Scale(value, maxLength / length);
	}
}
