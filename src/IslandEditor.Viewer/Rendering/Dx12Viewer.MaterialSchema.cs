using System.Text;
using IslandEditor.Core.Logging;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped material-parameter schema the define selector and the constant writer read
/// (<see cref="MaterialSchema"/>). It has two parts, both shipped source: the shared include
/// <c>data/shaders/include/model_materials.fxh</c> (every model effect includes it — <c>decal_pbr.fx:70</c>,
/// <c>model_pbr.fx</c>, <c>model_water.fx</c>, <c>model_glass.fx</c>) and the effect's own <c>.fx</c>, which
/// declares the parameters only that effect has (<c>model_water.fx</c> <c>cBaseReflectivity</c> 0.6,
/// <c>model_glass.fx</c> <c>cGlassReflectivity</c> 0.1). The effect's declaration wins for a name both carry.
/// </summary>
public sealed partial class Dx12Viewer
{
	private const string MaterialSchemaPath = "data/shaders/include/model_materials.fxh";

	private MaterialSchema? _materialIncludeSchema;
	private readonly Dictionary<string, MaterialSchema> _materialSchemas = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _materialSchemaDefaultsReported = new(StringComparer.Ordinal);

	/// <summary>
	/// The schema for one effect path: the shared include combined with that effect's own <c>.fx</c>, read once
	/// per path. When the installation does not ship the include the selector falls back to the tag-only rule and
	/// says so: that fallback is the exact case that leaves a material asking for a define set the game never compiled.
	/// </summary>
	private MaterialSchema MaterialSchemaFor(ArchiveGameDataSource source, string effectPath)
	{
		if (_materialSchemas.TryGetValue(effectPath, out MaterialSchema? cached))
		{
			return cached;
		}
		if (_materialIncludeSchema == null)
		{
			if (!source.TryFind(MaterialSchemaPath, out _))
			{
				Log.NotFound(
					"NF-MATERIAL-SCHEMA",
					"material.schema",
					$"{MaterialSchemaPath} is not shipped in this installation, so the local define set of a material is selected from its tags alone; a define the material omits but the schema defaults to true (PARALLAX_MAPPING_ENABLED, cUseLocalEnvironmentBox, GLOW_ENABLED) is then not emitted, and the compiled-variant lookup reports 'no shipped variant for [...]' for those materials");
				_materialIncludeSchema = MaterialSchema.Empty;
			}
			else
			{
				_materialIncludeSchema = MaterialSchema.Parse(Encoding.UTF8.GetString(source.Read(MaterialSchemaPath)));
				Log.Info("material.schema", $"shipped  material schema: {_materialIncludeSchema.Defines.Count} define and {_materialIncludeSchema.Constants.Count} scalar parameter(s) from {MaterialSchemaPath}; a material that does not carry the tag asks for the declared default, not for 'off'");
			}
		}
		MaterialSchema effect = source.TryFind(effectPath, out _)
			? MaterialSchema.Parse(Encoding.UTF8.GetString(source.Read(effectPath)))
			: MaterialSchema.Empty;
		MaterialSchema schema = MaterialSchema.Combine(_materialIncludeSchema, effect);
		Log.Info("material.schema.effect", $"shipped  material schema for {effectPath}: {effect.Defines.Count} define and {effect.Constants.Count} scalar declaration(s) in the effect itself, {schema.Defines.Count}/{schema.Constants.Count} after the include");
		return _materialSchemas[effectPath] = schema;
	}

	/// <summary>
	/// Reports, once per define name, that the define came from the schema's default rather than from the
	/// material, with the line that declares it. A define the engine enables on an absent tag is not a viewer
	/// default; it is the shipped parameter declaration, and the line is what makes it checkable.
	/// </summary>
	private void ReportSchemaDefault(string name, MaterialSchema schema)
	{
		if (_materialSchemaDefaultsReported.Add(name))
		{
			Log.Info("material.define.default", $"shipped  material define <{name}>: absent from the material, declared default = true at {MaterialSchemaPath}:{schema.LineOf(name)}; the variant is selected with it (the tag-only rule asked for a set the game never compiled)");
		}
	}
}
