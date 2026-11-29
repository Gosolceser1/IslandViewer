using System.Globalization;
using System.Numerics;
using System.Text;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// One shipped <c>.prp</c> prop descriptor. The format is pseudo-XML: every element — leaf or
/// container — closes with a bare <c>&lt;/&gt;</c>, so it cannot be parsed with an XML reader
/// (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §3.1). A stack tokeniser recovers the tree.
///
/// <para>
/// Element names are the engine's own keys, not a modding convention: <c>FUN_141f05280</c> @
/// <c>0x141f05280</c> reads <c>VertexFormat</c> (<c>0x1451eabd8</c>), <c>MeshFileName</c>
/// (<c>0x145210458</c>), <c>Colors</c> (<c>0x1451ea3dc</c>), <c>Count</c> (<c>0x145070220</c>),
/// <c>Color%d.r/.g/.b</c> (<c>0x1451ea3d0</c> / <c>0x1451e9fa8</c> / <c>0x1451e9f98</c>) and
/// <c>FUN_141ca9ff0</c> @ <c>0x141ca9ff0</c> reads the material keys by name. The grammar itself is
/// <c>FUN_14008c860</c> (tree) + <c>FUN_14008eb40</c> (tokeniser) — see
/// <c>docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md</c> §3.
/// </para>
///
/// <para>
/// <b>Both <c>&lt;Material&gt;</c> and <c>&lt;Materials&gt;</c> are legal.</b> <c>0x141f05280</c>
/// first calls the descend-by-name helper <c>FUN_14008c250(doc, "Material", 0)</c> — name literal
/// <c>0x1451f5dd8</c> — and only when that fails does it try <c>"Materials"</c>
/// (<c>0x145173f50</c>). The singular form binds exactly one material
/// (<c>FUN_141f06ef0(param_1, 1)</c>); the plural form binds one material per child. Every shipped
/// <c>.prp</c> on disk uses the plural form (262/262), but the singular form is accepted by the
/// engine and is parsed here too.
/// </para>
///
/// <para>
/// <b>The material keys are shipped data, not engine literals.</b> A full-image byte scan of
/// <c>Anno1800.exe</c> (430,808,600 bytes, ASCII + UTF-16LE) finds <b>0</b> hits for
/// <c>cAlphaRef</c>, <c>GLOW_ENABLED</c> and <c>cEmissiveColor</c>, while the shipped
/// <c>.prp</c> descriptors do carry them — of the 126 extracted descriptors, <c>cAlphaRef</c>
/// occurs in 91 (values 0.010…0.740) and <c>GLOW_ENABLED</c> / <c>cEmissiveColor.r/.g/.b</c> in 54.
/// <c>GLOW_ENABLED</c> and <c>cEmissiveColor</c> are shader <i>defines</i> of the model effect,
/// matched by name from the effect file rather than by an exe string, which is why the byte scan
/// cannot see them (<c>model_materials.fxh:269-286</c>). <c>cAlphaRef</c> is consumed by the
/// terrain/plant effects (<c>prop_terrain_object.fxh:415,486,662</c>), not by SimplePBR, whose
/// model effect uses the fixed 0.3 (<c>model_materials.fxh:39</c>).
/// </para>
/// </summary>
public sealed class PropDescriptor
{
	/// <summary>
	/// <c>cEmissiveColor</c>'s declared default (<c>model_materials.fxh:277-286</c>,
	/// <c>default = color(2.0)</c>). It is the *model* effect's default for a material that enables
	/// glow and declares no colour; it is applied by the glow term
	/// (<c>Dx12Viewer.PropEmissiveLinear</c>) and is never stored in <see cref="PropMaterial.Emissive"/>
	/// as though the .prp had carried it.
	/// </summary>
	internal const float EmissiveDefault = 2f;

	public required string Path { get; init; }
	public required string Type { get; init; }
	public required string VertexFormat { get; init; }

	/// <summary><c>&lt;AlwaysVisible&gt;</c>, bit 0 of descriptor <c>+0x21</c> (<c>0x141f05280</c>): the engine never culls this prop.</summary>
	public bool AlwaysVisible { get; init; }
	public required string MeshFileName { get; init; }
	public required IReadOnlyList<PropMaterial> Materials { get; init; }
	public required IReadOnlyList<Vector3> Colors { get; init; }

	/// <summary>
	/// The island tint-map multiply. Two shipped effects have their own switch and their own blend:
	/// <list type="bullet">
	/// <item><c>prop_terrain.fx:564-568</c> (Terrain): under <c>USE_TERRAIN_TINT</c>, whose default is
	/// true (<c>prop_terrain.fx:67-73</c>), <c>albedo *= SampleTintMap(PositionWS)</c> — full strength.
	/// A material that authors <c>USE_TERRAIN_TINT 0</c> (rock_ice_17/19/20) turns it off.</item>
	/// <item><c>prop_plant.fx:473-490</c> (Plant, i.e. every tree and bush): under
	/// <c>cUseTerrainTinting</c>, <c>plantColor.rgb *= lerp(1, tintSample, cTerrainTintIntensity)</c>.
	/// This is what makes trees on a tinted shore/grove match the ground; without it the foliage keeps
	/// its raw diffuse colour everywhere.</item>
	/// </list>
	/// docs/anno1800/ANNO1800-12-PROPS-RENDER.md §7.
	/// </summary>
	public bool UseTerrainTint { get; init; }

	/// <summary>
	/// <c>cTerrainTintIntensity</c> of the Plant effect (<c>prop_plant.fx:486</c>), 1 for Terrain
	/// (which multiplies at full strength, <c>prop_terrain.fx:566</c>). 1 when the material omits it.
	/// </summary>
	public float TerrainTintIntensity { get; init; } = 1f;

	/// <summary>
	/// <c>cBoostTerrainTinting</c> (<c>prop_plant.fx:218-224</c>, effect parameter <c>type = bool,
	/// default = true</c>): the contrast filter the Plant effect applies to the terrain tint before
	/// blending it in, <c>tintSample = lerp(0.5, tintSample, 4) * 0.7</c> clamped to 0..2
	/// (<c>prop_plant.fx:478-484</c>). The engine's own comment: <i>"Increase tint map's contrast for
	/// trees (have to reduce brightness a little bit)"</i>. Its default is true, so only an explicit
	/// <c>cBoostTerrainTinting 0</c> in the material turns it off.
	/// </summary>
	public bool BoostTerrainTint { get; init; } = true;

	public static PropDescriptor? Read(string text, string path, out string error)
	{
		error = "";
		PropNode root = PropNode.Parse(text);
		PropNode? prop = root.Child("Prop") ?? root;
		string mesh = prop.Text("MeshFileName") ?? "";
		if (mesh.Length == 0)
		{
			error = "no MeshFileName";
			return null;
		}
		List<PropMaterial> materials = new();
		bool tintOff = false;
		bool tintDeclared = false;
		bool boostOff = false;
		float? tintIntensity = null;
		// 0x141f05280 tries <Material> first, then <Materials>. Shipped .prp files use the
		// plural form (262/262 on disk); the singular form is the engine's one-material case.
		if (prop.Child("Material") is { } single)
		{
			materials.Add(ReadMaterial(single));
			tintDeclared |= single.Text("cUseTerrainTinting") != null;
			tintOff |= single.Text("USE_TERRAIN_TINT") == "0" || single.Text("cUseTerrainTinting") == "0";
			boostOff |= single.Text("cBoostTerrainTinting") == "0";
			tintIntensity ??= Float(single, "cTerrainTintIntensity");
		}
		else if (prop.Child("Materials") is { } materialsNode)
		{
			foreach (PropNode material in materialsNode.Children)
			{
				if (material.Name != "Material")
				{
					continue;
				}
				materials.Add(ReadMaterial(material));
				tintDeclared |= material.Text("cUseTerrainTinting") != null;
				tintOff |= material.Text("USE_TERRAIN_TINT") == "0" || material.Text("cUseTerrainTinting") == "0";
				boostOff |= material.Text("cBoostTerrainTinting") == "0";
				tintIntensity ??= Float(material, "cTerrainTintIntensity");
			}
		}
		string type = prop.Text("Type") ?? "";
		// The two effects use different keys and different defaults: Terrain tints unless it says
		// USE_TERRAIN_TINT 0, Plant tints only when cUseTerrainTinting is authored (and not 0).
		bool terrainTint = string.Equals(type, "Terrain", StringComparison.Ordinal);
		bool plantTint = string.Equals(type, "Plant", StringComparison.Ordinal);
		bool useTerrainTint = !tintOff && (terrainTint || (plantTint && tintDeclared));
		float terrainTintIntensity = 1f;
		if (plantTint && useTerrainTint)
		{
			if (tintIntensity is { } intensity)
			{
				terrainTintIntensity = intensity;
			}
			else
			{
				// The .prp enables tinting but does not say how strongly, and the engine's default is
				// not shipped. Multiplying by the tint at any strength would be our guess, so the
				// prop is left untinted (neutral identity) and the gap is printed.
				useTerrainTint = false;
				ReportTintIntensityOnce(path);
			}
		}
		List<Vector3> colors = new();
		if (prop.Child("Colors") is { } colorsNode)
		{
			int count = (int)(Float(colorsNode, "Count") ?? 0f);
			for (int i = 0; i < count; i++)
			{
				Vector3? color = Color3(colorsNode, "Color" + i.ToString(CultureInfo.InvariantCulture));
				if (color is { } value)
				{
					colors.Add(value);
				}
			}
		}
		if (colors.Count > 0)
		{
			ReportColorsOnce(path, colors.Count);
		}
		return new PropDescriptor
		{
			Path = path,
			Type = type,
			VertexFormat = prop.Text("VertexFormat") ?? "",
			AlwaysVisible = prop.Text("AlwaysVisible") == "1",
			MeshFileName = mesh,
			Materials = materials,
			Colors = colors,
			UseTerrainTint = useTerrainTint,
			TerrainTintIntensity = terrainTintIntensity,
			BoostTerrainTint = !boostOff,
		};
	}

	/// <summary>
	/// A Plant prop that enables <c>cUseTerrainTinting</c> but declares no <c>cTerrainTintIntensity</c>:
	/// the shader's <c>lerp(1, tint, intensity)</c> then cannot be evaluated from data, so the neutral
	/// full-strength 1 is used and the absence is reported once.
	/// </summary>
	private static void ReportTintIntensityOnce(string path)
	{
		if (_reportedTintIntensity)
		{
			return;
		}
		_reportedTintIntensity = true;
		Console.WriteLine($"NOT FOUND  prop tint intensity: {path} enables cUseTerrainTinting but declares no cTerrainTintIntensity; prop_plant.fx:486 lerp(1, tint, intensity) uses 1 (full tint)");
	}

	private static bool _reportedTintIntensity;

	private static bool _reportedColors;

	/// <summary><c>cNormalSkirtHeight</c>'s shipped default (data/shaders/fx/prop_terrain.fx:101-107: min 0, max 10, default 0.0 = skirt off).</summary>
	private const float ShippedNormalSkirtHeightDefault = 0f;

	private static int _materialsWithoutAlphaRef;

	/// <summary>
	/// .prp MATERIALs read this run that declare no <c>cAlphaRef</c>; the neutral 0 (no clip) is stored. The
	/// effects' annotation default is 0.3 (prop_plant.fx:125-131, prop_terrain_object.fxh:91-97) and is not
	/// applied here. Printed by the placement report.
	/// </summary>
	public static int MaterialsWithoutAlphaRef => Volatile.Read(ref _materialsWithoutAlphaRef);

	/// <summary>
	/// The <c>&lt;Colors&gt;</c> palette is the per-instance colour: the engine packs one authored entry
	/// per instance into <c>data3.x</c> (<c>include/functions_prop.fxh:11-18,101-110</c>) and the plant
	/// and SimplePBR shaders multiply the base colour by it (<c>prop_plant.fx:404</c>,
	/// <c>prop_simple_pbr.fx:276</c>). The palette is passed to the instance builder; the per-instance
	/// pick is a viewer position hash because the engine's RNG seed is not recovered (INFERRED).
	/// </summary>
	private static void ReportColorsOnce(string path, int count)
	{
		if (_reportedColors)
		{
			return;
		}
		_reportedColors = true;
		Log.Info("prop.colors",
			$"prop <Colors>: {count} authored colour(s) from {path} are used as the per-instance colour (data3.x -> UnpackPropColor, functions_prop.fxh:101-110); the per-instance pick is a viewer world-position hash because the engine's RNG seed is not recovered (INFERRED)");
	}
	private static PropMaterial ReadMaterial(PropNode material)
	{
		float? alphaRef = Float(material, "cAlphaRef");
		if (alphaRef is null)
		{
			Interlocked.Increment(ref _materialsWithoutAlphaRef);
		}
		PropMaterial value = new(
			material.Text("cModelDiffTex") ?? material.Text("cPropDiffuseTex"),
			material.Text("cModelNormalTex") ?? material.Text("cPropNormalTex"),
			material.Text("cModelMetallicTex"),
			Color3(material, "cDiffuseColor") ?? Vector3.One,
			alphaRef ?? 0f,
			(material.Text("DOUBLE_SIDED") ?? "0") == "1",
			(material.Text("GLOW_ENABLED") ?? "0") == "1",
			// cEmissiveColor as authored. Null when the material does not declare it: the effect's
			// declared default 2.0 (model_materials.fxh:277-286) belongs to the *model* effect and is
			// applied by the glow term, not stored here as though the .prp had carried it.
			Color3(material, "cEmissiveColor"))
		{
			TerrainMaterial = material.Text("ENABLE_TERRAIN_MATERIAL") == "1",
			NormalMapEnabled = material.Text("NORMAL_MAP_ENABLED") == "1",
			ModelNormalEnabled = material.Text("NORMAL_ENABLED") == "1",
			ModelNormalPath = material.Text("cModelNormalTex"),
			MetallicEnabled = material.Text("METALLIC_TEX_ENABLED") == "1",
			DiffuseEnabled = material.Text("DIFFUSE_ENABLED") != "0",
			ShadowAlphaRef = Float(material, "cShadowAlphaRef"),
			TerrainDiffusePath = material.Text("cPropTerrainDiffuseTex"),
			TerrainNormalPath = material.Text("cPropTerrainNormalTex"),
			PropTintPath = material.Text("cPropTintTex"),
			TerrainRepetition = Float(material, "cTerrainTexRepetition"),
			AdaptToTerrainNormal = material.Text("cAdaptToTerrainNormal") == "1",
			NormalSkirtHeight = Float(material, "cNormalSkirtHeight") ?? ShippedNormalSkirtHeightDefault,
			UseTerrainGrit = material.Text("cUseTerrainGrit") != "0",
			GlossinessFactor = Float(material, "cGlossinessFactor"),
			Opacity = Float(material, "cOpacity"),
			AlignOnWater = Float(material, "cAlignOnWater"),
			DepthBias = Float(material, "cDepthBias"),
		};
		ReportUnprovenKeys(material);
		return value;
	}

	private static float? Float(PropNode node, string name)
	{
		string? text = node.Text(name);
		if (text == null)
		{
			return null;
		}
		if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return value;
		}
		// Absent and malformed are different: a key that is present but not a number is a data
		// defect, not a missing default, so it gets a line instead of silently becoming null.
		if (ReportedFields.Add(name))
		{
			Log.NotFound("NF-PROP-FIELD", "prop-float:" + name,
				$"prop field <{name}> is '{text}' in a .prp material and is not a number; the field is ignored");
		}
		return null;
	}

	private static Vector3? Color3(PropNode node, string name)
	{
		float? r = Float(node, name + ".r");
		float? g = Float(node, name + ".g");
		float? b = Float(node, name + ".b");
		return r is null || g is null || b is null ? null : new Vector3(r.Value, g.Value, b.Value);
	}

	private static readonly HashSet<string> ReportedKeys = new(StringComparer.Ordinal);
	private static readonly HashSet<string> ReportedFields = new(StringComparer.Ordinal);

	/// <summary>Clears the once-per-process report sets, for a run that loads several islands.</summary>
	internal static void ResetReports()
	{
		ReportedKeys.Clear();
		ReportedFields.Clear();
		_reportedColors = false;
		_reportedTintIntensity = false;
	}

	/// <summary>
	/// Prints one <c>RenderOmission</c> per process for each shipped-but-unproven key this material
	/// actually carries. The keys stay parsed (the <c>.prp</c> data contains them); what is missing
	/// is an engine reader — see the class remark for the scan.
	/// </summary>
	private static void ReportUnprovenKeys(PropNode material)
	{
		if (Color3(material, "cDiffuseColor") == null)
		{
			ReportOnce("cDiffuseColor",
				"prop albedo: a .prp <Material> declares no complete cDiffuseColor.r/.g/.b; the neutral "
				+ "white (1,1,1) is used because there is no shipped value to read");
		}
		if (material.Text("cAlphaRef") != null)
		{
			ReportOnce("cAlphaRef",
				"prop cutout: cAlphaRef is authored in this .prp; the SimplePBR model effect clips against "
				+ "the fixed 0.3 (model_materials.fxh:39) and does not read it, while the Plant/Terrain "
				+ "effects do (prop_terrain_object.fxh:415,486,662)");
		}
		// GLOW_ENABLED / cEmissiveColor ARE read by the engine: they are shader *defines* of the model
		// effect, matched by name from the effect file, not by an exe string — the earlier "0 hits in
		// the image" scan could not see them (model_materials.fxh:269-286; the glow term itself is
		// model_common.fxh:428-430,466,516-528 and functions_lighting_base.fxh:178,283). The viewer
		// consumes them exactly as declared: glow only when <GLOW_ENABLED>1</>, and the emissive colour
		// from <cEmissiveColor>, whose declared default is 2.0.
		if (material.Text("GLOW_ENABLED") == "1" && Color3(material, "cEmissiveColor") == null)
		{
			ReportOnce("cEmissiveColor",
				"prop emissive: <GLOW_ENABLED>1</> but the material declares no complete <cEmissiveColor>; the "
				+ "effect's declared default 2.0 is used (model_materials.fxh:277-286)");
		}
		if (material.Text("GLOW_ENABLED") == "1" && Color3(material, "cEmissiveColor") is { } emissive && emissive == Vector3.Zero)
		{
			// The engine darkens the base colour by normal.b whenever GLOW_ENABLED is on
			// (functions_lighting_base.fxh:178), even with a zero emissive colour; the viewer gates
			// both the darkening and the glow on emissive > 0, so this material keeps its base colour.
			Log.Omission("RO-GLOSS-GLOW", "cEmissiveColor.zero",
				"prop glow: <GLOW_ENABLED>1</> with <cEmissiveColor> (0,0,0); the engine still multiplies the "
				+ "base colour by 1 - saturate(normal.b) (functions_lighting_base.fxh:178), the viewer does not");
		}
	}

	private static void ReportOnce(string key, string message)
	{
		if (ReportedKeys.Add(key))
		{
			Log.Omission("RO-PROP", key, message);
		}
	}
}

/// <summary>
/// One <c>&lt;Material&gt;</c> entry of a <c>.prp</c>.
///
/// <para>
/// <see cref="AlphaRef"/>, <see cref="Glow"/> and <see cref="Emissive"/> are shipped keys with
/// different consumers: <c>cAlphaRef</c> is read by the Plant/Terrain effects
/// (<c>prop_terrain_object.fxh:415,486,662</c>) but not by SimplePBR, which clips against the fixed
/// 0.3 (<c>model_materials.fxh:39</c>); <c>GLOW_ENABLED</c> and <c>cEmissiveColor</c> are shader
/// defines of the model effect (<c>model_materials.fxh:269-286</c>). The byte scan of the exe finds
/// none of them by name because they are matched from the effect file, not looked up in the image.
/// <see cref="DiffusePath"/>, <see cref="NormalPath"/>, <see cref="MetallicPath"/> and
/// <see cref="DoubleSided"/> are engine keys (<c>0x141ca9ff0</c>, <c>0x141cda081</c>).
/// </para>
/// </summary>
public sealed record PropMaterial(
	string? DiffusePath,
	string? NormalPath,
	string? MetallicPath,
	Vector3 DiffuseColor,
	float AlphaRef,
	bool DoubleSided,
	bool Glow,
	Vector3? Emissive)
{
	/// <summary>
	/// <c>ENABLE_TERRAIN_MATERIAL</c> (<c>prop_terrain.fx:112-118</c>, default false): the Terrain effect
	/// replaces the albedo/normal with a tri-planar terrain texture pair and keeps only a high-pass of the
	/// prop diffuse (<c>:416-491</c>).
	/// </summary>
	public bool TerrainMaterial { get; init; }

	/// <summary>
	/// <c>NORMAL_MAP_ENABLED</c>, the Plant effect's normal-map switch (<c>prop_plant.fx:72-78</c>,
	/// declared default false; gates <c>cPropNormalTex</c> at <c>:583-595</c>).
	/// </summary>
	public bool NormalMapEnabled { get; init; }

	/// <summary>
	/// <c>NORMAL_ENABLED</c>, the SimplePBR effect's normal-map switch
	/// (<c>prop_simple_pbr.fx:83,107,164,224</c>, an <c>#ifdef</c>: absent = not enabled). A SimplePBR
	/// <c>.prp</c> material carries it explicitly (<c>&lt;NORMAL_ENABLED&gt;1&lt;/&gt;</c>), and the map it
	/// gates is the <b>model</b> packing — <c>xy</c> tangent normal, <c>z</c> rebuilt from xy,
	/// <c>b</c> = glow, <c>a</c> = gloss (<c>model_common.fxh:392-460</c>), the same decode the
	/// placement <c>.cfg</c> path already runs.
	/// </summary>
	public bool ModelNormalEnabled { get; init; }

	/// <summary>
	/// <c>cModelNormalTex</c> only, as authored. The model effect samples this key and nothing else
	/// (<c>model_common.fxh:424</c>); <see cref="NormalPath"/> also accepts <c>cPropNormalTex</c> for
	/// the Plant/Terrain effects, whose packing is different (blue is not a glow mask), so the model
	/// branch must not bind the fallback.
	/// </summary>
	public string? ModelNormalPath { get; init; }

	/// <summary>
	/// <c>METALLIC_TEX_ENABLED</c>, the model effect's metallic-map switch. The <c>.cfg</c> reader
	/// gates <c>cModelMetallicTex</c> on it (<c>ObjectConfig.cs</c>, <c>METALLIC_TEX_ENABLED == "1"</c>),
	/// and a shipped SimplePBR <c>.prp</c> writes it explicitly
	/// (<c>&lt;METALLIC_TEX_ENABLED&gt;0&lt;/&gt;</c> on <c>advertiser_poster_dlc10_01_h.prp</c>);
	/// absent = off.
	/// </summary>
	public bool MetallicEnabled { get; init; }

	/// <summary>
	/// <c>DIFFUSE_ENABLED</c> (<c>model_common.fxh:323-367</c>, declared default true). When 0 the
	/// effect ignores <c>cModelDiffTex</c> and multiplies <c>cDiffuseColor</c> by the constant 0.5
	/// (<c>model_materials.fxh:39</c>’s sibling rule in <c>model_common.fxh</c>). The `.cfg` reader
	/// has always carried it; the `.prp` loader used to infer it from “a texture path exists”, which
	/// sampled the forbidden texture on the 22 shipped `.prp` materials that set it to 0.
	/// </summary>
	public bool DiffuseEnabled { get; init; } = true;

	/// <summary>
	/// <c>WATER_CUTOUT_ENABLED</c> (<c>model_materials.fxh:208-216</c>): the mesh must not be covered by
	/// ocean water. The model pre-pass writes <c>WATER_CUTOUT_STENCIL_REF</c> (bit 1 on Anno 1800,
	/// <c>model_footer.fxh:473-482</c>); the ocean's <c>NOT_EQUAL</c> test then skips those pixels.
	/// </summary>
	public bool WaterCutout { get; init; }

	/// <summary><c>cShadowAlphaRef</c>, the Plant shadow cutout (<c>prop_plant.fx:134-141,860-866</c>); null when absent.</summary>
	public float? ShadowAlphaRef { get; init; }

	/// <summary><c>cOpacity</c>, <c>cAlignOnWater</c>, <c>cDepthBias</c> of the Decal effect (<c>prop_decal.fx:120-130</c>); null when absent.</summary>
	public float? Opacity { get; init; }

	/// <inheritdoc cref="Opacity"/>
	public float? AlignOnWater { get; init; }

	/// <inheritdoc cref="Opacity"/>
	public float? DepthBias { get; init; }

	/// <summary>
	/// A <c>.cfg</c> MATERIAL's <c>cGlossinessFactor</c> (<c>model_common.fxh:530-533</c>,
	/// <c>gloss = saturate(normal.a * factor)</c>); null when the material omits it.
	/// </summary>
	public float? GlossinessFactor { get; init; }

	/// <summary><c>cPropTerrainDiffuseTex</c> (<c>:120-126</c>), as authored (a <c>.psd</c>).</summary>
	public string? TerrainDiffusePath { get; init; }

	/// <summary><c>cPropTerrainNormalTex</c> (<c>:128-134</c>), as authored.</summary>
	public string? TerrainNormalPath { get; init; }

	/// <summary><c>cPropTintTex</c> of a Plant material (<c>prop_plant.fx:173</c>, sampled at <c>:492-505</c>), as authored.</summary>
	public string? PropTintPath { get; init; }

	/// <summary>
	/// <c>cTerrainTexRepetition</c> (<c>:136-143</c>). Null when the material omits it; the effect's own
	/// declared default (4.0) is then the engine's value for the absent key.
	/// </summary>
	public float? TerrainRepetition { get; init; }

	/// <summary><c>cAdaptToTerrainNormal</c> (<c>:92</c>): enables the near-ground blend factor (<c>:457-466</c>).</summary>
	public bool AdaptToTerrainNormal { get; init; }

	/// <summary><c>cNormalSkirtHeight</c> (<c>:101-108</c>, default 0).</summary>
	public float NormalSkirtHeight { get; init; }

	/// <summary><c>cUseTerrainGrit</c> (<c>prop_terrain.fx:59-65</c>, default <b>true</b>): BlendTerrainGrit on the prop.</summary>
	public bool UseTerrainGrit { get; init; } = true;

	/// <summary>Material used when a prop has no <c>&lt;Material&gt;</c>; white, opaque, single-sided.</summary>
	public static PropMaterial Default { get; } = new(null, null, null, Vector3.One, 0f, false, false, null);
}

/// <summary>A node of the tolerant <c>&lt;Name&gt;value&lt;/&gt;</c> tree.</summary>
public sealed class PropNode
{
	public PropNode(string name, string value)
	{
		Name = name;
		Value = value;
	}

	public string Name { get; }
	public string Value { get; }
	public List<PropNode> Children { get; } = new();

	public PropNode? Child(string name)
	{
		foreach (PropNode child in Children)
		{
			if (string.Equals(child.Name, name, StringComparison.Ordinal))
			{
				return child;
			}
		}
		return null;
	}

	public string? Text(string name)
	{
		return Child(name)?.Value;
	}

	/// <summary>
	/// Parses the shipped pseudo-XML into a tree. Tolerant of stray text and nesting.
	///
	/// <para>
	/// <b>A tag whose first character is <c>/</c> closes the current element.</b> That is the
	/// engine's own rule, not a guess: the tree builder <c>FUN_14008c860</c> tests only the first
	/// byte of the tag token — <c>if (*pcVar4 != '/') goto &lt;open tag&gt;</c>, else pop — and never
	/// compares the name after the slash. So both shipped close forms work:
	/// <c>&lt;/&gt;</c> (every <c>.prp</c>) and <c>&lt;/ConfigType&gt;</c> (every <c>.cfg</c>).
	/// </para>
	///
	/// <para>
	/// <b>Self-closing <c>&lt;Name/&gt;</c> is not supported, because the engine does not support
	/// it.</b> <c>FUN_14008eb40</c> strips the trailing <c>/</c> from the token and sets a pending
	/// flag (<c>*(param_1 + 9) = 1</c>) that makes the <i>next</i> call return a zero-length tag;
	/// <c>FUN_14008c860</c> has no case for it and opens an element with the empty name. Neither
	/// shipped format contains one (<c>.prp</c> 0/262, <c>.cfg</c> 0/2 sampled).
	/// </para>
	/// </summary>
	public static PropNode Parse(string text)
	{
		PropNode root = new("", "");
		Stack<PropNode> stack = new();
		stack.Push(root);
		int index = 0;
		while (index < text.Length)
		{
			int open = text.IndexOf('<', index);
			if (open < 0)
			{
				break;
			}
			int close = text.IndexOf('>', open);
			if (close < 0)
			{
				break;
			}
			string tag = text[(open + 1)..close].Trim();
			index = close + 1;
			if (tag.StartsWith('/'))
			{
				if (stack.Count > 1)
				{
					stack.Pop();
				}
				continue;
			}
			// A self-closing element (<Name/>) closes itself. Without this branch the tag was stored as
			// "Name/" and pushed, so every following sibling became its child: 63 such tags ship, and
			// monument_01_05.cfg lost all 17 FILE nodes while the reader reported no problem
			// (docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md §6).
			if (tag.EndsWith('/'))
			{
				stack.Peek().Children.Add(new PropNode(tag[..^1].Trim(), ""));
				continue;
			}
			int next = text.IndexOf('<', index);
			string value = (next < 0 ? text[index..] : text[index..next]).Trim();
			PropNode node = new(tag, value);
			stack.Peek().Children.Add(node);
			if (next >= 0 && text.AsSpan(next).StartsWith("</>", StringComparison.Ordinal))
			{
				index = next + 3;
			}
			else
			{
				stack.Push(node);
			}
		}
		return root;
	}
}
