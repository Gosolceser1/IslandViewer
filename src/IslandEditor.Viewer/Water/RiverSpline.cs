using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Flattens one cubic Bézier segment of a shipped <c>BezierCurve</c> into the polyline the river
/// ribbon is built on. The segmentation is the engine's own, read from Anno 1800's tessellator
/// <c>0x141fb71d0</c> (called by the tessellator <c>0x141fb6420</c>):
/// <list type="bullet">
/// <item><b>Flatness</b> — a segment is flat when the direction of both control arms is within
/// <c>SegmentThreshold</c> of the chord: <c>|1 − dot(chord, C1 − P0)| &lt; thr</c> and
/// <c>|1 − dot(chord, C2 − P0)| &lt; thr</c> (<c>0x141fb71d0</c> loads the object's <c>+0x28</c> and
/// compares <c>ABS(1.0 − dot)</c>). It is an <em>angle</em> test, not a distance test: 0.001 is
/// |1 − cos| = 2.56°.</item>
/// <item><b>Minimum size</b> — it splits only while all three arms are longer than
/// <c>SegmentMinimum</c>: <c>|P0 − C1|</c>, <c>|C1 − C2|</c> and <c>|C2 − P3|</c> are each compared
/// against the object's <c>+0x24</c> (three <c>VSQRTSS</c>s, three <c>if (min &lt; arm)</c>).</item>
/// <item><b>Split</b> — de Casteljau at <c>t = 0.5</c>: every midpoint is written as
/// <c>(a + b) * 0.5</c>, and the two halves are recursed in order.</item>
/// </list>
/// Both constants are the shipped <c>BezierCurve</c> defaults of this game, not numbers chosen here:
/// <c>SegmentMinimum</c> <c>0x3dcccccd</c> = 0.1 at <c>[0x14550d580]</c> and <c>SegmentThreshold</c>
/// <c>0x3a83126f</c> = 0.001 at <c>[0x14550d460]</c> (docs/anno1800/BEZIERPATH.md §4, Reset
/// <c>0x141fb5b10</c>). No shipped curve overrides them: the whole-island census finds
/// <c>SegmentMinimum</c>/<c>SegmentThreshold</c> as element names in 0 of 3,125 curves, so every
/// river uses these two values.
///
/// <para><b>What is INFERRED.</b> The control points come from the two handles the document already
/// carries (<c>o</c> of this knot and <c>i</c> of the next), so the curve is the authored one and no
/// smoothing is invented. Two things are not the engine's:</para>
/// <list type="number">
/// <item>The engine's approximation list also carries each flat leaf's two control points
/// (<c>0x141fb71d0</c> appends P0, C1, C2, P3 per leaf). The ribbon takes the leaf <em>endpoints</em>
/// only — a ribbon through the control points would zig-zag. Printed as
/// <c>water.river.spline.points</c>.</item>
/// <item>The GPU capture of 24 rivers / 376 vertices shows the engine's <em>ribbon</em> is two vertices
/// per knot, i.e. straight chords, so this subdivision is finer than the vertex buffer the engine
/// uploads. It is a viewer rendering rule: it keeps the surface on the shipped spline instead of on a
/// chord that crosses the rock. Printed as <c>water.river.spline.on-knot</c>.</item>
/// </list>
/// </summary>
public static class RiverSpline
{
	/// <summary><c>SegmentThreshold</c> 0.001 as |1 − cos| (object <c>+0x28</c>, <c>[0x14550d460]</c> = <c>0x3a83126f</c>).</summary>
	public static float SegmentThreshold => IslandEditor.Core.Games.EngineConstant.Float(0x14550d460, "BezierSegmentThreshold");

	/// <summary><c>SegmentMinimum</c> 0.1 WS (object <c>+0x24</c>, <c>[0x14550d580]</c> = <c>0x3dcccccd</c>).</summary>
	public static float SegmentMinimum => IslandEditor.Core.Games.EngineConstant.Float(0x14550d580, "BezierSegmentMinimum");

	/// <summary>
	/// Recursion guard. The engine has none because the arm test terminates the recursion (every split
	/// halves the arms, so an 8 m river stops within 8 levels); this only stops a float32 input that
	/// would otherwise not terminate. It is a viewer guard, never reached on the shipped data.
	/// </summary>
	public const int MaxDepth = 24;

	/// <summary>One point of the flattened polyline and the width it carries.</summary>
	public readonly record struct Sample(Vector3 Position, float Width);

	/// <summary>
	/// Flattens the segment from <paramref name="from"/> to <paramref name="to"/>, appending every point
	/// <em>after</em> the start (so a caller appends the first knot itself and then one call per knot).
	/// The width of each point is the two knots' widths interpolated at the point's curve parameter —
	/// INFERRED: the engine ships one width per knot and draws no intermediate point at all, so there is
	/// no shipped rule for a width between knots.
	/// </summary>
	/// <param name="leaves">Accumulates the number of flat sub-segments produced.</param>
	/// <param name="toTolerant">Counts knot intervals whose <c>i</c>/<c>o</c> handle is absent (treated as zero).</param>
	public static void Flatten(WaterKnot from, WaterKnot to, List<Sample> into, ref int leaves, ref int toTolerant)
	{
		Vector3 p0 = from.Position;
		Vector3 p3 = to.Position;
		// Control points: the knot plus the handle the document stores — "position + outgoing tangent"
		// and "next position + incoming tangent" (docs/anno1800/BEZIERPATH.md §5; the same segment
		// layout as IslandEditor.Core/Paths/BezierPath.cs GetSegment).
		Vector3 c1 = from.Out is { } handleOut ? p0 + handleOut : p0;
		Vector3 c2 = to.In is { } handleIn ? p3 + handleIn : p3;
		if (from.Out is null || to.In is null)
		{
			toTolerant++;
		}
		float w0 = from.Width ?? 0f;
		float w1 = to.Width ?? 0f;
		Subdivide(p0, c1, c2, p3, 0f, 1f, w0, w1, into, ref leaves, 0);
	}

	/// <summary>Same, for a caller that only wants the points (used by the flow map's bounds).</summary>
	public static void Flatten(WaterKnot from, WaterKnot to, List<Sample> into)
	{
		int leaves = 0, tolerant = 0;
		Flatten(from, to, into, ref leaves, ref tolerant);
	}

	/// <summary>One leaf of the engine's recursion, appended as its end point.</summary>
	private static void Subdivide(
		Vector3 p0, Vector3 c1, Vector3 c2, Vector3 p3,
		float t0, float t1, float w0, float w1,
		List<Sample> into, ref int leaves, int depth)
	{
		// 0x141fb71d0's first arm: coincident ends emit a single point and return.
		if (p0 == p3)
		{
			return;
		}
		if (depth < MaxDepth && !IsFlat(p0, c1, c2, p3) && ArmsAboveMinimum(p0, c1, c2, p3))
		{
			// de Casteljau at 0.5, the engine's split: every new point is (a + b) * 0.5.
			Vector3 q0 = (p0 + c1) * 0.5f;
			Vector3 q1 = (c1 + c2) * 0.5f;
			Vector3 q2 = (c2 + p3) * 0.5f;
			Vector3 r0 = (q0 + q1) * 0.5f;
			Vector3 r1 = (q1 + q2) * 0.5f;
			Vector3 middle = (r0 + r1) * 0.5f;
			float tm = (t0 + t1) * 0.5f;
			Subdivide(p0, q0, r0, middle, t0, tm, w0, w1, into, ref leaves, depth + 1);
			Subdivide(middle, r1, q2, p3, tm, t1, w0, w1, into, ref leaves, depth + 1);
			return;
		}
		leaves++;
		into.Add(new Sample(p3, w0 + ((w1 - w0) * t1)));
	}

	/// <summary>
	/// <c>|1 − dot(chord, C1 − P0)| &lt; SegmentThreshold</c> and the same for <c>C2 − P0</c>
	/// (<c>0x141fb71d0</c>). A zero-length arm has no direction, so the test fails and the arm-length
	/// test below is what stops the recursion — the engine behaves the same way.
	/// </summary>
	private static bool IsFlat(Vector3 p0, Vector3 c1, Vector3 c2, Vector3 p3)
	{
		float length = (p3 - p0).Length();
		if (length <= 0f)
		{
			return true;
		}
		Vector3 chord = (p3 - p0) / length;
		return MathF.Abs(1f - Vector3.Dot(chord, Unit(c1 - p0))) < SegmentThreshold
			&& MathF.Abs(1f - Vector3.Dot(chord, Unit(c2 - p0))) < SegmentThreshold;
	}

	/// <summary>The engine's second condition: all three arms longer than <c>SegmentMinimum</c>.</summary>
	private static bool ArmsAboveMinimum(Vector3 p0, Vector3 c1, Vector3 c2, Vector3 p3)
	{
		return (c1 - p0).Length() > SegmentMinimum
			&& (c2 - c1).Length() > SegmentMinimum
			&& (p3 - c2).Length() > SegmentMinimum;
	}

	private static Vector3 Unit(Vector3 value)
	{
		float length = value.Length();
		return length > 0f ? value / length : Vector3.Zero;
	}
}
