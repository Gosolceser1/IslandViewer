using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The MODEL terrain-adaptation arm selection. The shipped vertex shader compiles the whole block only
/// when the material's <c>ADJUST_TO_TERRAIN_HEIGHT</c> constant is set (<c>model_materials.fxh:221</c>, <c>model_common.fxh:148</c>), and inside it
/// <c>ABSOLUTE_TERRAIN_ADAPTION</c> replaces the relative arm while
/// <c>VERTEX_COLORED_TERRAIN_ADAPTION</c> lerps the result (<c>model_base.fxh:485-501</c>). These tests
/// pin the gate and the precedence the placement loader depends on.
/// </summary>
public class ObjectTerrainAdaptionTests
{
	private static ObjectMaterial Material(bool adjust, bool absolute, bool vertexColored) => new(
		DiffusePath: null,
		NormalPath: "",
		MetallicPath: "",
		DiffuseColor: Vector3.Zero,
		DiffuseEnabled: false,
		NormalEnabled: false,
		MetallicEnabled: false,
		AuthoredAlphaRef: null,
		Cutout: false,
		AlphaBlend: false,
		Name: "test")
	{
		AdjustToTerrainHeight = adjust,
		AbsoluteTerrainAdaption = absolute,
		VertexColoredTerrainAdaption = vertexColored,
	};

	[Theory]
	[InlineData(false, false, false, ObjectTerrainAdaption.None)]
	[InlineData(true, false, false, ObjectTerrainAdaption.Relative)]
	[InlineData(true, true, false, ObjectTerrainAdaption.Absolute)]
	[InlineData(true, false, true, ObjectTerrainAdaption.VertexColored)]
	[InlineData(true, true, true, ObjectTerrainAdaption.AbsoluteVertexColored)]
	[InlineData(false, true, false, ObjectTerrainAdaption.None)]
	[InlineData(false, false, true, ObjectTerrainAdaption.None)]
	public void Material_selects_the_shipped_arm(bool adjust, bool absolute, bool vertexColored, ObjectTerrainAdaption expected)
	{
		Assert.Equal(expected, Material(adjust, absolute, vertexColored).TerrainAdaption);
	}

	[Fact]
	public void Absolute_without_the_adjust_gate_adapts_nothing()
	{
		// model_common.fxh:148 is `if (ADJUST_TO_TERRAIN_HEIGHT && !GetNoTerrainAdapt(..))` with ADJUST a material constant: the
		// ABSOLUTE define alone never reaches AdaptModelToTerrainHeight.
		ObjectMaterial material = Material(adjust: false, absolute: true, vertexColored: false);

		Assert.True(material.AbsoluteTerrainAdaption);
		Assert.Equal(ObjectTerrainAdaption.None, material.TerrainAdaption);
	}
}
