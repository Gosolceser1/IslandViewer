using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The <c>.prp</c> material gates are shipped defines, not viewer defaults: an absent key is off,
/// and the emissive colour falls back to the effect's declared 2.0 only when glow is enabled.
/// These tests pin the rules the prop render path depends on.
/// </summary>
public class PropDescriptorTests
{
	private static PropDescriptor Read(string material)
	{
		string text = $"<Prop><MeshFileName>mesh.rdm</><Materials><Material>{material}</></></>";
		PropDescriptor? descriptor = PropDescriptor.Read(text, "test.prp", out string error);
		Assert.NotNull(descriptor);
		Assert.Equal("", error);
		Assert.Single(descriptor!.Materials);
		return descriptor;
	}

	[Fact]
	public void Model_normal_is_off_when_NORMAL_ENABLED_is_absent()
	{
		PropMaterial material = Read("<cModelNormalTex>normal.dds</>").Materials[0];

		Assert.False(material.ModelNormalEnabled);
	}

	[Fact]
	public void Diffuse_is_on_when_DIFFUSE_ENABLED_is_absent_and_off_when_zero()
	{
		// The effect declares DIFFUSE_ENABLED default true; a shipped .prp that sets it to 0 must
		// not sample the texture it still names (22 materials in the archive do this).
		Assert.True(Read("<cModelDiffTex>diffuse.dds</>").Materials[0].DiffuseEnabled);
		Assert.False(Read("<DIFFUSE_ENABLED>0</><cModelDiffTex>diffuse.dds</>").Materials[0].DiffuseEnabled);
	}

	[Fact]
	public void Glossiness_factor_is_read_from_the_prp_and_absent_stays_null()
	{
		// 225 .prp materials carry cGlossinessFactor. The effect's declared default is 1.0; the loader
		// must keep the authored value distinct from the default for PropGlossEncoding.
		Assert.Null(Read("<DIFFUSE_ENABLED>1</>").Materials[0].GlossinessFactor);
		Assert.Equal(0.5f, Read("<cGlossinessFactor>0.5</>").Materials[0].GlossinessFactor);
	}

	[Fact]
	public void Model_normal_binds_cModelNormalTex_only()
	{
		PropMaterial material = Read(
			"<NORMAL_ENABLED>1</><cModelNormalTex>model_normal.dds</><cPropNormalTex>prop_normal.dds</>").Materials[0];

		Assert.True(material.ModelNormalEnabled);
		Assert.Equal("model_normal.dds", material.ModelNormalPath);
	}

	[Fact]
	public void The_Plant_normal_fallback_does_not_become_the_model_normal()
	{
		// cPropNormalTex uses the Plant/Terrain packing (blue is not a glow mask). A model material
		// must not bind it through the model decode.
		PropMaterial material = Read("<NORMAL_ENABLED>1</><cPropNormalTex>prop_normal.dds</>").Materials[0];

		Assert.Null(material.ModelNormalPath);
		Assert.Equal("prop_normal.dds", material.NormalPath);
	}

	[Fact]
	public void Metallic_is_off_when_METALLIC_TEX_ENABLED_is_absent()
	{
		PropMaterial material = Read("<cModelMetallicTex>metallic.dds</>").Materials[0];

		Assert.False(material.MetallicEnabled);
		Assert.Equal("metallic.dds", material.MetallicPath);
	}

	[Fact]
	public void Metallic_is_on_when_METALLIC_TEX_ENABLED_is_one()
	{
		PropMaterial material = Read("<METALLIC_TEX_ENABLED>1</><cModelMetallicTex>metallic.dds</>").Materials[0];

		Assert.True(material.MetallicEnabled);
	}

	[Fact]
	public void An_absent_emissive_colour_stays_absent_and_is_not_filled_with_the_effect_default()
	{
		// model_materials.fxh:277-286 declares cEmissiveColor default color(2.0), and that default
		// belongs to the *glow term* of the model effect. The material record must not pretend the .prp
		// carried it: a Plant material (or any material without GLOW_ENABLED) has no glow term at all,
		// and the object inspector showing "Emissive 2,2,2" for such a prop is what made the value look
		// like game data (tree_fir_03_var1 declares no cEmissiveColor). Dx12Viewer.PropEmissiveLinear
		// applies the declared default, once, when Glow is set and the colour is absent.
		PropMaterial material = Read("<GLOW_ENABLED>1</>").Materials[0];

		Assert.True(material.Glow);
		Assert.Null(material.Emissive);
	}

	[Fact]
	public void An_explicit_zero_emissive_colour_is_kept()
	{
		PropMaterial material = Read(
			"<GLOW_ENABLED>1</><cEmissiveColor.r>0</><cEmissiveColor.g>0</><cEmissiveColor.b>0</>").Materials[0];

		Assert.Equal(System.Numerics.Vector3.Zero, material.Emissive);
	}

	[Fact]
	public void Glow_is_off_when_GLOW_ENABLED_is_absent()
	{
		PropMaterial material = Read("<cDiffuseColor.r>1</><cDiffuseColor.g>1</><cDiffuseColor.b>1</>").Materials[0];

		Assert.False(material.Glow);
	}

	[Fact]
	public void A_malformed_number_does_not_become_a_value()
	{
		PropMaterial material = Read("<cAlphaRef>not-a-number</>").Materials[0];

		Assert.Equal(0f, material.AlphaRef);
	}
}
