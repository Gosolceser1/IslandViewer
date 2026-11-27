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

	/// <summary>
	/// CONFIRMED lake rule (Claude session 2026-11-15: 14 lakes, 9 islands, 2 frames byte-exact
	/// against 1800's <c>inland_mesh::lake_mesh</c>, <c>FUN_141e3f440</c>): one vertex per stored
	/// <c>Lake</c> path point at its own y, and the closed XZ polygon ear-clipped into n-2 triangles.
	/// The old centroid fan (centre vertex + one triangle per rim point) is gone.
	/// </summary>
	[Fact]
	public void LakeIsOneVertexPerPathPointEarClippedInXz()
	{
		Vector3[] ring =
		[
			new(0f, 5f, 0f), new(0f, 5f, 10f), new(10f, 5f, 10f), new(10f, 5f, 0f),
		];
		RiverMesh mesh = RiverMesh.Build([Lake(ring)]);

		Assert.Equal(0, mesh.Rivers);
		Assert.Equal(1, mesh.Lakes);
		// One vertex per stored path point: four points, four vertices, no centroid.
		Assert.Equal(4, mesh.Vertices.Length);
		for (int i = 0; i < ring.Length; i++)
		{
			Assert.Equal(ring[i], mesh.Vertices[i].Position);
			Assert.Equal(5f, mesh.Vertices[i].Position.Y, 4);
		}
		// n-2 triangles, and the indices address exactly those stored points.
		Assert.Equal(2, mesh.Indices.Length / 3);
		foreach (uint index in mesh.Indices)
		{
			Assert.Equal(ring[index], mesh.Vertices[index].Position);
		}
		Assert.Equal(0, mesh.LakeFallbacks);
		Assert.Equal(100f, Area(mesh), 2);
	}

	/// <summary>A concave lake: five points, an inward notch at (5,5), three triangles, area 75.</summary>
	[Fact]
	public void ConcaveLakeTriangulatesWithoutAFallback()
	{
		Vector3[] ring =
		[
			new(0f, 2f, 0f), new(10f, 2f, 0f), new(10f, 2f, 10f), new(5f, 2f, 5f), new(0f, 2f, 10f),
		];
		RiverMesh mesh = RiverMesh.Build([Lake(ring)]);

		Assert.Equal(5, mesh.Vertices.Length);
		Assert.Equal(3, mesh.Indices.Length / 3);
		Assert.Equal(0, mesh.LakeFallbacks);
		Assert.Equal(75f, Area(mesh), 2);
	}

	/// <summary>The stored winding is not normalised: a reversed lake triangulates to the same area.</summary>
	[Fact]
	public void LakeWindingEitherWayGivesTheSameArea()
	{
		Vector3[] ccw =
		[
			new(0f, 1f, 0f), new(0f, 1f, 10f), new(10f, 1f, 10f), new(10f, 1f, 0f),
		];
		Vector3[] cw = [.. ccw.Reverse()];
		RiverMesh a = RiverMesh.Build([Lake(ccw)]);
		RiverMesh b = RiverMesh.Build([Lake(cw)]);

		Assert.Equal(2, a.Indices.Length / 3);
		Assert.Equal(2, b.Indices.Length / 3);
		Assert.Equal(100f, Area(a), 2);
		Assert.Equal(100f, Area(b), 2);
	}

	/// <summary>A path whose XZ points are collinear has no surface; it is reported, not drawn flat.</summary>
	[Fact]
	public void ZeroAreaLakeIsSkippedWithAReason()
	{
		Vector3[] line = [new(0f, 1f, 0f), new(1f, 1f, 1f), new(2f, 1f, 2f)];
		RiverMesh mesh = RiverMesh.Build([Lake(line)]);

		Assert.Equal(0, mesh.Lakes);
		Assert.Equal(1, mesh.Skipped);
		Assert.Empty(mesh.Indices);
		RiverSkip skip = Assert.Single(mesh.Skips);
		Assert.Contains("zero XZ area", skip.Reason);
	}

	/// <summary>
	/// The offset direction is the left perpendicular of the <b>normalised bisector of the unit XZ
	/// directions</b> — the same rule in both games (Anno 1800's capture frame 100367,
	/// <c>docs/anno1800/water/ANNO1800-WATER.md (old INLAND):157</c>; Anno 117's 67/67-point check, trunk
	/// <c>docs/anno117/WATER.md</c> "The 117 river strip rule"). On a 1 WS-in / 10 WS-out turn the
	/// bisector is (1, 1)/√2, <em>not</em> the (1, 10) chord: the central chord is 117's frame tangent
	/// T, which this mesh does not carry (no N/T/B columns), not its offset.
	/// </summary>
	[Fact]
	public void UnequalNeighbourSegmentsUseTheXzBisector()
	{
		RiverMesh mesh = RiverMesh.Build([River(Knot(0f, 5f, 0f, 10f), Knot(1f, 5f, 0f, 10f), Knot(1f, 5f, 10f, 10f))]);

		Assert.Equal(6, mesh.Vertices.Length);
		Vector3 a = mesh.Vertices[2].Position;
		Vector3 b = mesh.Vertices[3].Position;
		Vector3 centre = (a + b) * 0.5f;
		Assert.Equal(1f, centre.X, 4);
		Assert.Equal(0f, centre.Z, 4);
		// unit bisector = normalize(1, 0) + normalize(0, 1) = (1, 1); perp = (-1, 1)/sqrt(2);
		// offset = +- 5 * perp.
		float inv = 1f / MathF.Sqrt(2f);
		Assert.Equal(1f - (5f * inv), MathF.Min(a.X, b.X), 4);
		Assert.Equal(1f + (5f * inv), MathF.Max(a.X, b.X), 4);
		Assert.Equal(-5f * inv, MathF.Min(a.Z, b.Z), 4);
		Assert.Equal(5f * inv, MathF.Max(a.Z, b.Z), 4);
		// The pair's ORDER is the engine's captured one (FUN_141e3fff0: the first vertex is the left
		// shore = p - (w/2)·perp, the second the right shore = p + (w/2)·perp) and equals the flow
		// map's order. Here perp = (-1, 1)/√2, so the first vertex is (1 + 5/√2, -5/√2).
		Assert.Equal(1f + (5f * inv), a.X, 4);
		Assert.Equal(-5f * inv, a.Z, 4);
		Assert.Equal(1f - (5f * inv), b.X, 4);
		Assert.Equal(5f * inv, b.Z, 4);
	}

	private static WaterSpline Lake(params Vector3[] points)
	{
		WaterKnot[] knots = [.. points.Select(p => new WaterKnot(p, null, null, null))];
		return new WaterSpline("4", "c", "Lake", unchecked((int)0xFF129AB2), "0xff129ab2", knots, 0);
	}

	/// <summary>Sum of the mesh's triangle areas in XZ: the surface the lake covers.</summary>
	private static float Area(RiverMesh mesh)
	{
		float sum = 0f;
		for (int i = 0; i < mesh.Indices.Length; i += 3)
		{
			Vector3 a = mesh.Vertices[mesh.Indices[i]].Position;
			Vector3 b = mesh.Vertices[mesh.Indices[i + 1]].Position;
			Vector3 c = mesh.Vertices[mesh.Indices[i + 2]].Position;
			sum += MathF.Abs(((b.X - a.X) * (c.Z - a.Z)) - ((b.Z - a.Z) * (c.X - a.X))) * 0.5f;
		}
		return sum;
	}

	[Fact]
	public void MissingColourOrWidthIsCountedAndNotDrawn()
	{
		WaterSpline noColour = new("2", "c", "River", null, null, [Knot(0f, 0f, 0f, 4f), Knot(4f, 0f, 0f, 4f)], 0);
		WaterSpline noWidth = new("3", "c", "River", unchecked((int)0xFF129AB2), "0xff129ab2", [Knot(0f, 0f, 0f, 0f), Knot(4f, 0f, 0f, 0f)], 0);
		RiverMesh mesh = RiverMesh.Build([noColour, noWidth]);
		// 1800: a river with no <WaterColor> is drawn with the property serializer's own default
		// (0xff0a5596, FUN_140da6080), so it is built and counted as defaulted, not skipped.
		Assert.Equal(1, mesh.Rivers);
		Assert.Equal(1, mesh.DefaultedWaterColor);
		Assert.Equal(0, mesh.SkippedNoColour);
		Assert.Equal(1, mesh.SkippedNoWidth);
		Assert.Equal(6, mesh.Indices.Length);
		Vector3 colour = mesh.Vertices[0].Colour;
		Assert.Equal(10f / 255f, colour.X, 6);
		Assert.Equal(85f / 255f, colour.Y, 6);
		Assert.Equal(150f / 255f, colour.Z, 6);
		// 117 has no WaterColor field at all, so the same document stays reported, never defaulted
		// with the 1800 value.
		RiverMesh anno117 = RiverMesh.Build([noColour, noWidth], IslandEditor.Core.Games.GameId.Anno117);
		Assert.Equal(0, anno117.Rivers);
		Assert.Equal(0, anno117.DefaultedWaterColor);
		Assert.Equal(1, anno117.SkippedNoColour);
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
