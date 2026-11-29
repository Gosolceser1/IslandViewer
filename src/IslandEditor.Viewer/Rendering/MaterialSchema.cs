using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped material-parameter schema, <c>data/shaders/include/model_materials.fxh</c>, reduced to what the
/// renderer needs from it: for every <c>define NAME { … default = true|false, }</c> block the value the effect
/// compiler uses when the MATERIAL does not carry the tag, and for every scalar parameter
/// (<c>float NAME { … default = 0.2, }</c>) the value the material system gives a material that omits it.
///
/// <para>
/// This is the engine's rule, not a viewer default. The block is the effect's own declaration
/// (<c>model_materials.fxh:191-197</c> <c>PARALLAX_MAPPING_ENABLED</c>, <c>:245-254</c>
/// <c>cUseLocalEnvironmentBox</c>, <c>:267-273</c> <c>GLOW_ENABLED</c>, <c>:182-189</c>
/// <c>cParallaxScale</c> <c>default = 1.0</c>), and the shipped cache proves the define half: of the 47 local
/// define sets the <c>decal_pbr</c> family ships, every one that carries <c>cUseLocalEnvironmentBox</c> also
/// carries <c>PARALLAX_MAPPING_ENABLED</c>, and the materials that ask for <c>cUseLocalEnvironmentBox</c> name
/// neither tag. Deriving the set from the tags alone ("absent means off") therefore asks for a set the game
/// never compiled — that is the <c>no shipped variant for […]</c> report, which kept 40 Terrain DECAL parts on
/// the generic path (2026-11-28, 200-island gate logs).
/// </para>
///
/// <para>
/// Only the defaults are modelled. <c>type</c>, <c>name</c>, <c>desc</c>, <c>min</c>/<c>max</c>, the texture
/// defaults and the <c>define = X</c> associations do not choose a variant or a constant value.
/// </para>
/// </summary>
public sealed partial class MaterialSchema
{
	/// <summary>
	/// The schema the viewer has when the installation ships no <c>model_materials.fxh</c>: no defaults, i.e.
	/// the tag-only rule, with the caller reporting the absence.
	/// </summary>
	public static readonly MaterialSchema Empty = new(
		new Dictionary<string, SchemaDefine>(StringComparer.Ordinal),
		new Dictionary<string, SchemaConstant>(StringComparer.Ordinal));

	private readonly Dictionary<string, SchemaDefine> _defines;
	private readonly Dictionary<string, SchemaConstant> _constants;

	private MaterialSchema(Dictionary<string, SchemaDefine> defines, Dictionary<string, SchemaConstant> constants)
	{
		_defines = defines;
		_constants = constants;
	}

	/// <summary>Every <c>define</c> parameter the schema declares, by its exact tag name.</summary>
	public IReadOnlyDictionary<string, SchemaDefine> Defines => _defines;

	/// <summary>Every scalar (<c>float</c>/<c>int</c>) parameter the schema declares, by its exact tag name.</summary>
	public IReadOnlyDictionary<string, SchemaConstant> Constants => _constants;

	/// <summary>The declared default of one <c>define</c> parameter, or null when the schema does not declare it.</summary>
	public bool? DefaultOf(string name) => _defines.TryGetValue(name, out SchemaDefine define) ? define.Default : null;

	/// <summary>
	/// The declared default of one scalar parameter, or null when the schema does not declare the parameter or
	/// declares it with a non-numeric default (a texture path, a colour expression).
	/// </summary>
	public float? ScalarDefaultOf(string name) => _constants.TryGetValue(name, out SchemaConstant constant) ? constant.Value : null;

	/// <summary>
	/// The selector rule for one bare define: a value the material carries wins
	/// (<c>""</c> and <c>"0"</c> are off, anything else on); an absent tag takes the schema's declared default;
	/// a name the schema does not declare is off. This is the rule that turns "the material omits
	/// <c>PARALLAX_MAPPING_ENABLED</c>" into "the engine still compiles the variant with it".
	/// </summary>
	public static bool IsOn(string name, string? materialValue, MaterialSchema schema)
	{
		if (materialValue != null)
		{
			return materialValue.Length > 0 && materialValue != "0";
		}
		return schema.DefaultOf(name) == true;
	}

	/// <summary>The 1-based line that declares a parameter, for the log's provenance.</summary>
	public int? LineOf(string name) =>
		_defines.TryGetValue(name, out SchemaDefine define) ? define.Line
		: _constants.TryGetValue(name, out SchemaConstant constant) ? constant.Line
		: null;

	/// <summary>
	/// One schema over another: <paramref name="over"/>'s declarations win. The shared include
	/// (<c>model_materials.fxh</c>) is combined with the effect's own <c>.fx</c>, which declares the parameters only
	/// that effect has (<c>model_water.fx</c> <c>cBaseReflectivity</c> 0.6, <c>model_glass.fx</c>
	/// <c>cGlassReflectivity</c> 0.1) — a material that omits those takes the effect's value, not 0.
	/// </summary>
	public static MaterialSchema Combine(MaterialSchema under, MaterialSchema over)
	{
		Dictionary<string, SchemaDefine> defines = new(under._defines, StringComparer.Ordinal);
		foreach (KeyValuePair<string, SchemaDefine> pair in over._defines)
		{
			defines[pair.Key] = pair.Value;
		}
		Dictionary<string, SchemaConstant> constants = new(under._constants, StringComparer.Ordinal);
		foreach (KeyValuePair<string, SchemaConstant> pair in over._constants)
		{
			constants[pair.Key] = pair.Value;
		}
		return new MaterialSchema(defines, constants);
	}

	/// <summary>
	/// Parses the <c>.fxh</c> text. Comments are removed first — <c>model_materials.fxh:165-180</c> keeps a
	/// commented-out <c>define USE_DISPLACEMENT_MAPPING</c> block that must not count — then a
	/// <c>define NAME</c> or <c>float NAME</c> line opens a block that closes at the next <c>}</c>.
	/// </summary>
	public static MaterialSchema Parse(string? text)
	{
		Dictionary<string, SchemaDefine> defines = new(StringComparer.Ordinal);
		Dictionary<string, SchemaConstant> constants = new(StringComparer.Ordinal);
		string stripped = BlockComment().Replace(text ?? "", "");
		string? current = null;
		bool currentIsDefine = false;
		int currentLine = 0;
		bool? currentDefault = null;
		float? currentNumber = null;

		void CloseCurrent()
		{
			if (current == null)
			{
				return;
			}
			if (currentIsDefine && currentDefault.HasValue)
			{
				defines[current] = new SchemaDefine(currentDefault.Value, currentLine);
			}
			else if (!currentIsDefine && currentNumber.HasValue)
			{
				constants[current] = new SchemaConstant(currentNumber.Value, currentLine);
			}
			current = null;
		}

		int line = 0;
		foreach (string raw in stripped.Split('\n'))
		{
			line++;
			string content = raw;
			int comment = content.IndexOf("//", StringComparison.Ordinal);
			if (comment >= 0)
			{
				content = content[..comment];
			}
			Match open = BlockOpen().Match(content);
			if (open.Success)
			{
				// A block that never closed before the next one opens is not one this reader can read;
				// record what it had so a malformed tail cannot silently swallow the next parameter.
				CloseCurrent();
				currentIsDefine = open.Groups[1].Success;
				current = currentIsDefine ? open.Groups[2].Value : open.Groups[4].Value;
				currentLine = line;
				currentDefault = null;
				currentNumber = null;
				continue;
			}
			if (current == null)
			{
				continue;
			}
			if (currentIsDefine)
			{
				Match fallback = BoolDefault().Match(content);
				if (fallback.Success)
				{
					currentDefault = string.Equals(fallback.Groups[1].Value, "true", StringComparison.Ordinal);
				}
			}
			else
			{
				Match number = NumberDefault().Match(content);
				if (number.Success && float.TryParse(number.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
				{
					currentNumber = value;
				}
			}
			if (BlockClose().IsMatch(content))
			{
				CloseCurrent();
			}
		}
		CloseCurrent();
		return new MaterialSchema(defines, constants);
	}

	[GeneratedRegex(@"^\s*(?:(define)\s+([A-Za-z_][A-Za-z0-9_]*)|(float|float2|float3|float4|int|color)\s+([A-Za-z_][A-Za-z0-9_]*))\s*$")]
	private static partial Regex BlockOpen();

	[GeneratedRegex(@"\bdefault\s*=\s*(true|false)\b")]
	private static partial Regex BoolDefault();

	[GeneratedRegex(@"\bdefault\s*=\s*([-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)\b")]
	private static partial Regex NumberDefault();

	[GeneratedRegex(@"^\s*\}\s*;?\s*$")]
	private static partial Regex BlockClose();

	[GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
	private static partial Regex BlockComment();
}

/// <summary>
/// One <c>define</c> parameter of the shipped material schema: the value used when the document omits the
/// tag, and the line that declares it (for the report).
/// </summary>
public readonly record struct SchemaDefine(bool Default, int Line);

/// <summary>
/// One scalar parameter of the shipped material schema: the value a material that omits the parameter gets,
/// and the line that declares it (for the report).
/// </summary>
public readonly record struct SchemaConstant(float Value, int Line);
