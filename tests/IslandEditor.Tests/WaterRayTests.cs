using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The water inspector's ray hits: strips, lists, the ocean plane and transformed boxes.</summary>
public class WaterRayTests
{
	private static readonly Vector3 Down = -Vector3.UnitY;

	[Fact]
	public void StripHitsEveryTriangleOfTheRibbon()
	{
		// A 1 x 4 ribbon as two vertices per point (left, right), the vsRiver strip order.
		Vector3[] strip = [new(0, 1, 0), new(1, 1, 0), new(0, 1, 2), new(1, 1, 2), new(0, 1, 4), new(1, 1, 4)];
		float nearest = float.MaxValue;
		Assert.True(WaterRay.TriangleStrip(new Vector3(0.5f, 10, 3.5f), Down, strip, ref nearest));
		Assert.Equal(9f, nearest, 4);
		nearest = float.MaxValue;
		Assert.False(WaterRay.TriangleStrip(new Vector3(2f, 10, 3.5f), Down, strip, ref nearest));
	}

	[Fact]
	public void ListKeepsTheNearestAndRespectsTheLimit()
	{
		Vector3[] vertices = [new(-1, 0, -1), new(1, 0, -1), new(0, 0, 1), new(-1, 2, -1), new(1, 2, -1), new(0, 2, 1)];
		uint[] indices = [0, 1, 2, 3, 4, 5];
		float nearest = float.MaxValue;
		Assert.True(WaterRay.TriangleList(new Vector3(0, 5, 0), Down, vertices, indices, ref nearest));
		Assert.Equal(3f, nearest, 4);
		nearest = 2f; // something else is already closer
		Assert.False(WaterRay.TriangleList(new Vector3(0, 5, 0), Down, vertices, indices, ref nearest));
	}

	[Fact]
	public void OceanPlaneIsHitOnlyInFront()
	{
		Assert.True(WaterRay.HorizontalPlane(new Vector3(3, 10, 4), Vector3.Normalize(new Vector3(0, -1, 1)), 0f, out float t));
		Assert.Equal(10f * MathF.Sqrt(2f), t, 3);
		Assert.False(WaterRay.HorizontalPlane(new Vector3(0, 10, 0), Vector3.UnitY, 0f, out _));
		Assert.False(WaterRay.HorizontalPlane(new Vector3(0, 10, 0), Vector3.UnitX, 0f, out _));
	}

	[Fact]
	public void BoxFollowsThePlacementTransform()
	{
		// Unit half extent centred at local (0, 1, 0), scaled 2 and moved to (10, 0, 0): world y spans 0..4 at x 8..12.
		Matrix4x4 world = Matrix4x4.CreateScale(2f) * Matrix4x4.CreateTranslation(10, 0, 0);
		Assert.True(WaterRay.Box(new Vector3(10, 20, 0), Down, new Vector3(0, 1, 0), Vector3.One, world, out float t));
		Assert.Equal(16f, t, 3);
		Assert.False(WaterRay.Box(new Vector3(0, 20, 0), Down, new Vector3(0, 1, 0), Vector3.One, world, out _));
	}

	[Fact]
	public void RotatedBoxIsTestedInItsOwnFrame()
	{
		// A thin slab (half extents 4, 0.1, 0.1) rotated 90 degrees about z stands upright.
		Matrix4x4 world = Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f));
		Assert.True(WaterRay.Box(new Vector3(0, 3, 5), -Vector3.UnitZ, Vector3.Zero, new Vector3(4, 0.1f, 0.1f), world, out float t));
		Assert.Equal(4.9f, t, 3);
		Assert.False(WaterRay.Box(new Vector3(3, 0, 5), -Vector3.UnitZ, Vector3.Zero, new Vector3(4, 0.1f, 0.1f), world, out _));
	}

	[Fact]
	public void OriginInsideABoxHitsAtZero()
	{
		Assert.True(WaterRay.Box(Vector3.Zero, Vector3.UnitX, Vector3.Zero, Vector3.One, Matrix4x4.Identity, out float t));
		Assert.Equal(0f, t);
	}
}
