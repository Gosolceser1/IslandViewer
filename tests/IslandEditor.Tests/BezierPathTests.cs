using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Paths;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// Tests for the reference BezierPath, i.e. for the rules read out of the Anno 117 executable
/// (docs/anno117/BEZIERPATH.md). They pin the parts that are proven: record size, default constant
/// bits, the four tangent cases, closed wrapping, the bounding box and the endpoint behaviour.
/// </summary>
public class BezierPathTests
{
	private static void AssertClose(float expected, float actual, float tolerance = 1e-4f)
	{
		Assert.True(MathF.Abs(expected - actual) <= tolerance, $"expected {expected}, got {actual}");
	}

	private static void AssertClose(Float3 expected, Float3 actual, float tolerance = 1e-4f)
	{
		AssertClose(expected.X, actual.X, tolerance);
		AssertClose(expected.Y, actual.Y, tolerance);
		AssertClose(expected.Z, actual.Z, tolerance);
	}

	[Fact]
	public void DefaultsCarryTheEngineBits()
	{
		// Reset 0x14227e2e0/e2e9/e2f0/e317 and the BezierCurve parser 0x142ca4ab0.
		Assert.Equal(0x3e2aaaabu, BitConverter.SingleToUInt32Bits(BezierPath.DefaultTangentScale));
		Assert.Equal(0x3dcccccdU, BitConverter.SingleToUInt32Bits(BezierPath.DefaultSegmentMinimum));
		Assert.Equal(0x3a83126fu, BitConverter.SingleToUInt32Bits(BezierPath.DefaultSegmentThreshold));
		Assert.Equal(0xffff00ffu, BezierPath.DefaultPathColor);
	}

	[Fact]
	public void PointRecordIsSixtyBytes()
	{
		// AddPoint 0x14227e455 adds 0x3c to the vector end, so the record must marshal to 60 bytes.
		Assert.Equal(BezierPoint.SizeInBytes, Marshal.SizeOf<BezierPoint>());
	}

	[Fact]
	public void AddPointReturnsItsIndex()
	{
		var path = new BezierPath();
		Assert.Equal(0, path.AddPoint(new Float3(0, 0, 0), default, default));
		Assert.Equal(1, path.AddPoint(new Float3(10, 0, 0), default, default));
		Assert.Equal(2, path.Points.Count);
	}

	[Fact]
	public void TwoPointPathGetsMirroredTangents()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 0, 0), default, default);

		float scale = BezierPath.DefaultTangentScale;
		// Open ends: the inward tangent points back at the neighbour, the outward one away from it.
		AssertClose(new Float3(-10 * scale, 0, 0), path.Points[0].InTangent);
		AssertClose(new Float3(10 * scale, 0, 0), path.Points[0].OutTangent);
		AssertClose(new Float3(-10 * scale, 0, 0), path.Points[1].InTangent);
		AssertClose(new Float3(10 * scale, 0, 0), path.Points[1].OutTangent);
	}

	[Fact]
	public void InteriorTangentIsTheNeighbourDifferenceClampedToTheNeighbourDistance()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 0, 0), default, default);
		path.AddPoint(new Float3(20, 0, 0), default, default);

		float scale = BezierPath.DefaultTangentScale;
		// Both neighbours: direction is prev - next, length clamped to scale * |prev - current|.
		AssertClose(new Float3(-10 * scale, 0, 0), path.Points[1].InTangent);
		AssertClose(new Float3(10 * scale, 0, 0), path.Points[1].OutTangent);
		// Open ends use the single-neighbour rule; the last point's inward tangent points back.
		AssertClose(new Float3(10 * scale, 0, 0), path.Points[0].OutTangent);
		AssertClose(new Float3(-10 * scale, 0, 0), path.Points[2].InTangent);
	}

	[Fact]
	public void ClosedPathWrapsTheNeighbours()
	{
		var path = new BezierPath { Closed = true };
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 0, 0), default, default);
		path.AddPoint(new Float3(20, 0, 0), default, default);

		float scale = BezierPath.DefaultTangentScale;
		// First point: prev is the last point, so this is the interior case.
		AssertClose(new Float3(20 * scale, 0, 0), path.Points[0].InTangent);
		AssertClose(new Float3(-10 * scale, 0, 0), path.Points[0].OutTangent);
		Assert.Equal(3, path.SegmentCount);
	}

	[Fact]
	public void BoundsAreTheControlPointExtents()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(1, 2, 3), default, default);
		path.AddPoint(new Float3(-1, 5, 0), default, default);

		AssertClose(new Float3(-1, 2, 0), path.Minimum);
		AssertClose(new Float3(1, 5, 3), path.Maximum);
	}

	[Fact]
	public void EvaluateHitsBothEndpoints()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 4, -2), default, default);

		AssertClose(path.Points[0].Position, path.Evaluate(0f));
		AssertClose(path.Points[1].Position, path.Evaluate(1f));
	}

	[Fact]
	public void StraightLineLengthMatchesTheDistance()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 0, 0), default, default);

		// This path's control points are collinear, so the curve is the segment itself.
		AssertClose(10f, path.Length(), 1e-2f);
	}

	[Fact]
	public void DeletePointRemovesItAndRecomputes()
	{
		var path = new BezierPath();
		path.AddPoint(new Float3(0, 0, 0), default, default);
		path.AddPoint(new Float3(10, 0, 0), default, default);
		path.AddPoint(new Float3(20, 0, 0), default, default);

		Assert.True(path.DeletePoint(1));
		Assert.Equal(2, path.Points.Count);
		AssertClose(new Float3(20, 0, 0), path.Points[1].Position);

		float scale = BezierPath.DefaultTangentScale;
		AssertClose(new Float3(20 * scale, 0, 0), path.Points[0].OutTangent);
		Assert.False(path.DeletePoint(5));
	}

	[Fact]
	public void ReproducesTheStoredTangentsOfAShippedIslandCurve()
	{
		// Shipped data, not a hand-made example: gamedata.data of roman_island_medium_01.a7m, a
		// WorkAreaSlot curve (guid 26668) as printed in docs/anno117/BEZIERPATH.md §12.3. The stored
		// tags are p / i / o per point, so RecomputeTangents must regenerate i and o from p alone.
		Float3 p0 = new(208.88182f, 6.5960474f, 73.52529f);
		Float3 p1 = new(206.5f, 6.071251f, 73.5f);
		var stored = new Float3(0.39697012f, 0.08746608f, 0.0042152405f);

		var path = new BezierPath();
		path.AddPoint(p0, default, default);
		path.AddPoint(p1, default, default);

		AssertClose(stored, path.Points[0].InTangent, 1e-5f);
		AssertClose(new Float3(-stored.X, -stored.Y, -stored.Z), path.Points[0].OutTangent, 1e-5f);
		AssertClose(stored, path.Points[1].InTangent, 1e-5f);
		AssertClose(new Float3(-stored.X, -stored.Y, -stored.Z), path.Points[1].OutTangent, 1e-5f);
	}

	[Fact]
	public void ResetRestoresEveryDefault()
	{
		var path = new BezierPath
		{
			TangentScale = 1f,
			SegmentMinimum = 9f,
			SegmentThreshold = 9f,
			Closed = true,
			PathColor = 0,
		};
		path.AddPoint(new Float3(1, 1, 1), default, default);

		path.Reset();

		Assert.Empty(path.Points);
		Assert.Equal(BezierPath.DefaultTangentScale, path.TangentScale);
		Assert.Equal(BezierPath.DefaultSegmentMinimum, path.SegmentMinimum);
		Assert.Equal(BezierPath.DefaultSegmentThreshold, path.SegmentThreshold);
		Assert.False(path.Closed);
		Assert.Equal(BezierPath.DefaultPathColor, path.PathColor);
		Assert.Equal(default, path.Minimum);
		Assert.Equal(default, path.Maximum);
	}
}
