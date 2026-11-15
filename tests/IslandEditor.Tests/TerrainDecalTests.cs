using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The shipped decal grid rule (FUN_141e6a490) and the DECAL node reader.</summary>
public class TerrainDecalTests
{
	[Theory]
	[InlineData(8f, 8f, 32, 32)]
	[InlineData(0.3f, 1.1f, 2, 5)]
	[InlineData(63.75f, 1f, 255, 4)]
	public void GridIsCeilOfFourTimesSize(float x, float z, int columns, int rows)
	{
		Assert.Equal((columns, rows), DecalMesh.GridFor(x, z));
	}

	[Theory]
	[InlineData(0f, 1f)]
	[InlineData(1f, -1f)]
	[InlineData(64f, 1f)]
	public void EngineBuildsNoMeshOutsideItsLimits(float x, float z)
	{
		Assert.Null(DecalMesh.GridFor(x, z));
	}

	[Fact]
	public void MeshIsACentredUnitGridWithFlippedV()
	{
		RdmMesh mesh = DecalMesh.Build(2, 4);
		Assert.Equal(15, mesh.Vertices.Length);
		Assert.Equal(48, mesh.Indices.Length);
		Assert.Equal(new System.Numerics.Vector3(-0.5f, 0f, -0.5f), mesh.Vertices[0].Position);
		Assert.Equal(new System.Numerics.Vector2(0f, 1f), mesh.Vertices[0].Uv);
		Assert.Equal(new System.Numerics.Vector3(0.5f, 0f, 0.5f), mesh.Vertices[^1].Position);
		Assert.Equal(new System.Numerics.Vector2(1f, 0f), mesh.Vertices[^1].Uv);
		Assert.All(mesh.Indices, index => Assert.InRange(index, 0u, 14u));
	}

	[Theory]
	[InlineData("Terrain", 1)]
	[InlineData("Terrain-Baked", 0)]
	[InlineData("Vehicle", 0)]
	public void OnlyTerrainDecalsAreRead(string type, int expected)
	{
		string text = $"""
			<Config><ConfigType>MAIN</ConfigType><Decals><Config><ConfigType>DECAL</ConfigType>
			<Materials><Config><ConfigType>MATERIAL</ConfigType><DIFFUSE_ENABLED>1</DIFFUSE_ENABLED><cModelDiffTex>data/a_diff.psd</cModelDiffTex><cOpacity>0.5</cOpacity></Config></Materials>
			<Type>{type}</Type><Extents.x>8.0</Extents.x><Extents.y>2.0</Extents.y><Extents.z>4.0</Extents.z>
			</Config></Decals></Config>
			""";
		ObjectConfig? config = ObjectConfig.Read(text, "data/a.cfg", out string error);
		Assert.True(config != null, error);
		Assert.Equal(expected, config!.Decals.Count);
		if (expected == 1)
		{
			Assert.Equal(8f, config.Decals[0].ExtentX);
			Assert.Equal(4f, config.Decals[0].ExtentZ);
			Assert.Equal(0.5f, config.Decals[0].Materials[0].Opacity);
		}
	}
}
