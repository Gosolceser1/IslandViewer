using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Ray against shipped triangles, the primitive object picking rests on.</summary>
public class ObjectInspectorTests
{
	private static readonly Vector3 A = new(-1, 0, 0), B = new(1, 0, 0), C = new(0, 0, 2);

	[Fact]
	public void HitReportsTheDistanceAlongTheRay()
	{
		Assert.True(ObjectInspector.RayTriangle(new Vector3(0, 5, 0.5f), -Vector3.UnitY, A, B, C, out float t));
		Assert.Equal(5f, t, 4);
	}

	[Fact]
	public void BothFacesAreClickable()
	{
		Assert.True(ObjectInspector.RayTriangle(new Vector3(0, -5, 0.5f), Vector3.UnitY, A, B, C, out float t));
		Assert.Equal(5f, t, 4);
	}

	[Fact]
	public void MissBesideTheTriangle()
	{
		Assert.False(ObjectInspector.RayTriangle(new Vector3(5, 5, 0.5f), -Vector3.UnitY, A, B, C, out _));
	}

	[Fact]
	public void TriangleBehindTheRayIsNotHit()
	{
		Assert.False(ObjectInspector.RayTriangle(new Vector3(0, -5, 0.5f), -Vector3.UnitY, A, B, C, out _));
	}

	[Fact]
	public void PlacedObjectShowsItsDocumentRecord()
	{
		IslandEditor.Sequence.IslandPlacementInstance origin = new("100439", "var1", "data/graphics/x/house.cfg", ["a.rdm"], default, 0f, default, Quaternion.Identity, Vector4.One);
		PropScene scene = new()
		{
			Models = [PropModel.Empty("data/graphics/x/house.prp")],
			Instances = [new IslandEditor.Sequence.IslandPropInstance(0, default, Quaternion.Identity, default, Vector4.One, false)],
			Unresolved = [],
			PlacementOrigins = new Dictionary<int, IslandEditor.Sequence.IslandPlacementInstance> { [0] = origin },
		};
		string text = ObjectInspector.Describe(scene, 0);
		Assert.StartsWith("house", text);
		Assert.Contains("Guid: 100439", text);
		Assert.Contains("ConfigPath: data/graphics/x/house.cfg", text);
		Assert.Contains("Meshes: [a.rdm]", text);
	}

	[Fact]
	public void TerrainDescriptionNamesThePoint()
	{
		string text = ObjectInspector.DescribeTerrain(new Vector3(1.5f, 2f, 3f));
		Assert.Contains("position x: 1.5", text);
		Assert.Contains("height: 2", text);
	}
}
