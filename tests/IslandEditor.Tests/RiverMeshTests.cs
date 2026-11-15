using System.Numerics;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The river ribbon rule: two vertices per knot at <c>p ± (w/2)·perp</c>, <c>y = p.y</c>, and the
/// per-river colour is the object's <c>WaterColor</c> / 255. The rule is recovered from a GPU capture
/// (docs: the inland-water audit, 24 rivers / 376 vertices, position error &lt;= 0.39 mm); these tests
/// pin the arithmetic the viewer performs, not the capture itself.
/// </summary>
public sealed class RiverMeshTests
{
	private static WaterSpline River(params WaterKnot[] knots)
	{
		return new WaterSpline("1", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", knots, 0);
	}

	private static WaterKnot Knot(float x, float y, float z, float width)
	{
		return new WaterKnot(new Vector3(x, y, z), null, null, width);
	}

	[Fact]
	public void StraightRiverProducesTwoVerticesPerKnotAtHalfWidth()
	{
		RiverMesh mesh = RiverMesh.Build([River(Knot(0f, 5f, 0f, 10f), Knot(10f, 5f, 0f, 10f), Knot(20f, 5f, 0f, 10f))]);

		Assert.Equal(1, mesh.Rivers);
		Assert.Equal(6, mesh.Vertices.Length);
		Assert.Equal(12, mesh.Indices.Length);
		// A river along +X has its perpendicular along Z; the sides are at z = +/- w/2 and y = p.y.
		foreach (RiverVertex vertex in mesh.Vertices)
		{
			Assert.Equal(5f, vertex.Position.Y, 4);
			Assert.Equal(5f, MathF.Abs(vertex.Position.Z), 4);
		}
		Assert.Equal(0f, mesh.Vertices[0].Position.X, 4);
		Assert.Equal(20f, mesh.Vertices[5].Position.X, 4);
	}

	[Fact]
	public void ColourIsTheObjectWaterColourOver255WithNoGammaDecode()
	{
		RiverMesh mesh = RiverMesh.Build([River(Knot(0f, 1f, 0f, 4f), Knot(4f, 1f, 0f, 4f))]);

		Vector3 colour = mesh.Vertices[0].Colour;
		Assert.Equal(0x12 / 255f, colour.X, 6);
		Assert.Equal(0x9A / 255f, colour.Y, 6);
		Assert.Equal(0xB2 / 255f, colour.Z, 6);
	}

	[Fact]
	public void AWidthFromTheKnotIsTheFullWidth()
	{
		RiverMesh mesh = RiverMesh.Build([River(Knot(0f, 0f, 0f, 8f), Knot(0f, 0f, 8f, 8f))]);

		// A river along +Z: the perpendicular is along X, so the sides sit at x = +/- 4.
		Assert.Equal(4f, MathF.Abs(mesh.Vertices[0].Position.X), 4);
		Assert.Equal(4f, MathF.Abs(mesh.Vertices[1].Position.X), 4);
	}

	[Fact]
	public void LakeSplineBecomesARibbonToo()
	{
		WaterSpline lake = new("4", "c", "Lake", unchecked((int)0xFF129AB2), "0xff129ab2", [Knot(0f, 5f, 0f, 10f), Knot(0f, 5f, 10f, 10f), Knot(10f, 5f, 10f, 10f)], 0);
		RiverMesh mesh = RiverMesh.Build([lake]);

		Assert.Equal(0, mesh.Rivers);
		Assert.Equal(1, mesh.Lakes);
		// A lake is filled from its centroid: 1 centre + 3 rim vertices, one triangle per rim knot.
		Assert.Equal(4, mesh.Vertices.Length);
		Assert.Equal(9, mesh.Indices.Length);
	}

	[Fact]
	public void MissingColourOrWidthIsCountedAndNotDrawn()
	{
		WaterSpline noColour = new("2", "c", "River", null, null, [Knot(0f, 0f, 0f, 4f), Knot(4f, 0f, 0f, 4f)], 0);
		WaterSpline noWidth = new("3", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", [Knot(0f, 0f, 0f, 0f), Knot(4f, 0f, 0f, 0f)], 0);
		RiverMesh mesh = RiverMesh.Build([noColour, noWidth]);
		Assert.Equal(0, mesh.Rivers);
		Assert.Equal(1, mesh.SkippedNoColour);
		Assert.Equal(1, mesh.SkippedNoWidth);
		Assert.Empty(mesh.Indices);
	}

	/// <summary>A knot that carries its shipped handles: <c>o</c> of this knot, <c>i</c> of the next.</summary>
	private static WaterKnot Bent(float x, float y, float z, float width, Vector3 handle)
	{
		return new WaterKnot(new Vector3(x, y, z), handle, handle, width);
	}

	/// <summary>
	/// The shipped <c>i</c>/<c>o</c> handles are used: a river whose two knots carry a bow of 2 WS
	/// towards +Z produces more than two vertices per knot, and every one of them lies on the cubic the
	/// handles describe (within 0.1 WS, the engine's <c>SegmentMinimum</c>) — not on the chord.
	/// </summary>
	[Fact]
	public void ShippedHandlesBendTheRibbonOffTheChord()
	{
		Vector3 handle = new(0f, 0f, 2f);
		RiverMesh mesh = RiverMesh.Build([River(Bent(0f, 5f, 0f, 6f, handle), Bent(10f, 5f, 0f, 6f, handle))]);

		Assert.Equal(1, mesh.Rivers);
		Assert.True(mesh.Vertices.Length > 4, $"a bent river produced {mesh.Vertices.Length} vertex/vertices, i.e. the chord");
		Assert.True(mesh.Segments > 1);
		// p0 = (0,5,0), c1 = p0 + o = (0,5,2), c2 = p1 + i = (10,5,2), p1 = (10,5,0).
		Vector3 p0 = new(0f, 5f, 0f), c1 = new(0f, 5f, 2f), c2 = new(10f, 5f, 2f), p1 = new(10f, 5f, 0f);
		foreach (RiverVertex vertex in mesh.Vertices)
		{
			// The ribbon is the curve ± w/2, so the nearest curve point is at most halfWidth away.
			float best = float.MaxValue;
			for (int i = 0; i <= 256; i++)
			{
				float t = i / 256f;
				float u = 1f - t;
				Vector3 q = (u * u * u * p0) + (3f * u * u * t * c1) + (3f * u * t * t * c2) + (t * t * t * p1);
				best = MathF.Min(best, Vector3.Distance(vertex.Position, q));
			}
			Assert.True(best <= 3.2f, $"vertex {vertex.Position} is {best:0.###} from the curve, more than the half width");
		}
		// A chord would leave the whole centre line at z = 0; the bow is 3/4 of the 2 WS handle.
		float centre = float.MinValue;
		for (int i = 0; i + 1 < mesh.Vertices.Length; i += 2)
		{
			centre = MathF.Max(centre, (mesh.Vertices[i].Position.Z + mesh.Vertices[i + 1].Position.Z) * 0.5f);
		}
		Assert.True(centre > 1f, $"the ribbon's centre line stayed at z = {centre:0.###}, i.e. on the chord");
	}

	/// <summary>
	/// A knot with no <c>i</c>/<c>o</c> handle has a zero handle — the shipped default for an absent
	/// value — so the cubic collapses to the chord and the ribbon is two vertices per knot again. This is
	/// what keeps the rule testable without handles, and it is the engine's own degenerate case.
	/// </summary>
	[Fact]
	public void NoHandleFallsBackToTheChordStrip()
	{
		RiverMesh mesh = RiverMesh.Build([River(Knot(0f, 5f, 0f, 10f), Knot(10f, 5f, 0f, 10f), Knot(20f, 5f, 0f, 10f))]);

		Assert.Equal(6, mesh.Vertices.Length);
		// One sub-segment per knot interval, i.e. the chord strip.
		Assert.Equal(2, mesh.Segments);
		Assert.Equal(2, mesh.MissingTangent);
	}

	/// <summary>
	/// A point inside a knot interval carries the two knots' widths interpolated along the curve
	/// parameter (INFERRED: the engine ships one width per knot and draws no interior point). Half way
	/// along a 4 → 8 WS interval the width is 6, so the ribbon's sides sit 3 WS off the centre line.
	/// </summary>
	[Fact]
	public void WidthIsInterpolatedAcrossAKnotInterval()
	{
		Vector3 handle = new(0f, 0f, 3f);
		RiverMesh mesh = RiverMesh.Build([River(Bent(0f, 5f, 0f, 4f, handle), Bent(20f, 5f, 0f, 8f, handle))]);

		// A pair straddles the centre line at ± w/2, so the pair's separation is the width at that point.
		static float Width(RiverMesh mesh, int pair) =>
			Vector3.Distance(mesh.Vertices[pair * 2].Position, mesh.Vertices[(pair * 2) + 1].Position);

		Assert.Equal(4f, Width(mesh, 0), 3);
		Assert.Equal(8f, Width(mesh, (mesh.Vertices.Length / 2) - 1), 3);
		// The points the subdivision adds carry a width between the two knots' — interpolated, not
		// snapped to one end.
		int middles = 0;
		for (int pair = 1; pair < (mesh.Vertices.Length / 2) - 1; pair++)
		{
			float width = Width(mesh, pair);
			Assert.InRange(width, 4f, 8f);
			if (width is > 4.5f and < 7.5f)
			{
				middles++;
			}
		}
		Assert.True(middles > 0, "no interior point carries an interpolated width");
	}

	/// <summary>
	/// The start/end fade is the object's <c>RenderFlags</c> applied to the first and last ribbon point;
	/// every point the subdivision adds is interior, so it fades to 1.
	/// </summary>
	[Fact]
	public void StartAndEndFadeSurviveSubdivision()
	{
		Vector3 handle = new(0f, 0f, 2f);
		RiverMesh mesh = RiverMesh.Build([River(Bent(0f, 5f, 0f, 6f, handle), Bent(10f, 5f, 0f, 6f, handle))]);

		Assert.True(mesh.Vertices.Length >= 8);
		Assert.Equal(0f, mesh.Vertices[0].Fade);
		Assert.Equal(0f, mesh.Vertices[1].Fade);
		Assert.Equal(1f, mesh.Vertices[2].Fade);
		Assert.Equal(1f, mesh.Vertices[^3].Fade);
		Assert.Equal(0f, mesh.Vertices[^2].Fade);
		Assert.Equal(0f, mesh.Vertices[^1].Fade);
	}
}
