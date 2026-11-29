using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped material schema decides the local define set of a material: a <c>define</c> parameter the
/// document omits takes its declared <c>default</c>, and the selector must not read "absent" as "off". The
/// excerpt is shaped like <c>data/shaders/include/model_materials.fxh</c> (a commented-out block, a
/// trailing comment after a <c>define</c> name, mixed <c>};</c>/<c>}</c> closers).
/// </summary>
public class MaterialSchemaTests
{
	private const string Excerpt = """
		#ifndef MODEL_MATERIALS_FXH__
		#define MODEL_MATERIALS_FXH__

			material mModelCommon
			{
				define HEIGHT_MAP_ENABLED
				{
					type	= bool,
					name	= "Height Map",
					default = false,
				};

				define PARALLAX_MAPPING_ENABLED
				{
					type	= bool,
					name	= "Parallax Mapping",
					default = true,
				};

				/*define USE_DISPLACEMENT_MAPPING
				{
					type	= bool,
					default = true,
				};*/

				define cUseLocalEnvironmentBox	// Naming of the constant for compatibility reasons with all old CFGs
				{
					type	= bool,
					default = true,
				};

				define GLOW_ENABLED
				{
					type	= bool,
					default = true,
				};

				float cParallaxScale
				{
					name	= "Parallax/Self-Shadow Scale",
					min		= 0.0,
					max		= 6.0,
					default = 1.0,
				};

				float cWindRippleTiling
				{
					min		= 0.05,
					max		= 1.0,
					default	= 0.2,
				};

				color cDiffuseColor
				{
					min		= color(0.0),
					max		= color(2.0),
					default	= color(1.0)
				};
			}
		#endif
		""";

	private static MaterialSchema Schema => MaterialSchema.Parse(Excerpt);

	[Fact]
	public void Define_defaults_are_read()
	{
		MaterialSchema schema = Schema;
		Assert.Equal(4, schema.Defines.Count);
		Assert.True(schema.DefaultOf("PARALLAX_MAPPING_ENABLED"));
		Assert.True(schema.DefaultOf("cUseLocalEnvironmentBox"));
		Assert.True(schema.DefaultOf("GLOW_ENABLED"));
		Assert.False(schema.DefaultOf("HEIGHT_MAP_ENABLED"));
	}

	[Fact]
	public void Commented_out_define_block_is_ignored()
	{
		Assert.False(Schema.Defines.ContainsKey("USE_DISPLACEMENT_MAPPING"));
	}

	[Fact]
	public void Absent_tag_takes_the_declared_default()
	{
		MaterialSchema schema = Schema;
		Assert.True(MaterialSchema.IsOn("PARALLAX_MAPPING_ENABLED", null, schema));
		Assert.True(MaterialSchema.IsOn("cUseLocalEnvironmentBox", null, schema));
		Assert.False(MaterialSchema.IsOn("HEIGHT_MAP_ENABLED", null, schema));
	}

	[Fact]
	public void The_materials_own_value_wins_over_the_default()
	{
		MaterialSchema schema = Schema;
		Assert.False(MaterialSchema.IsOn("PARALLAX_MAPPING_ENABLED", "0", schema));
		Assert.True(MaterialSchema.IsOn("HEIGHT_MAP_ENABLED", "1", schema));
		Assert.False(MaterialSchema.IsOn("GLOW_ENABLED", "", schema));
	}

	[Fact]
	public void A_define_the_schema_does_not_declare_is_off_when_absent()
	{
		Assert.False(MaterialSchema.IsOn("SOME_ENGINE_DEFINE", null, Schema));
	}

	[Fact]
	public void Empty_schema_turns_everything_off()
	{
		Assert.Empty(MaterialSchema.Empty.Defines);
		Assert.False(MaterialSchema.IsOn("PARALLAX_MAPPING_ENABLED", null, MaterialSchema.Empty));
	}

	[Fact]
	public void Scalar_parameter_defaults_are_read()
	{
		MaterialSchema schema = Schema;
		Assert.Equal(2, schema.Constants.Count);
		Assert.Equal(1.0f, schema.ScalarDefaultOf("cParallaxScale"));
		Assert.Equal(0.2f, schema.ScalarDefaultOf("cWindRippleTiling"));
		Assert.Null(schema.ScalarDefaultOf("cDiffuseColor"));
		Assert.Null(MaterialSchema.Empty.ScalarDefaultOf("cParallaxScale"));
	}
}
