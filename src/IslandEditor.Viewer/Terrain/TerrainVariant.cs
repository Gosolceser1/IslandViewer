using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped terrain surface model an island uses, selected from the island's own data and nothing
/// else: the material set's <c>&lt;ShaderType&gt;</c>. The engine indexes the effect table at
/// <c>0x1451f56f0</c> with <c>island+0x2f0</c> (the material set's ShaderType) and draws
/// <c>terrain</c> / <c>terrain_arctic</c> / <c>terrain_africa</c>
/// (<c>docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md</c>, "Which effect an island uses";
/// PROVEN by two methods: the exe's pointer table, and <c>arctic_01.xml</c> = 1,
/// <c>colony02_01.xml</c> = 2).
///
/// <para>
/// No region name is written here: every shipped region reaches one of the three entries through its
/// material set, so the split lives in the data. The viewer's own terrain shader implements two of
/// the three models so far (temperate and Arctic gloss); a model it cannot draw is reported, never
/// silently replaced by the temperate one.
/// </para>
/// </summary>
internal sealed record TerrainVariant(int? ShaderType, string SetPath, string Effect, string Defines)
{
	/// <summary>The three effect names, in the engine's <c>ShaderType</c> order.</summary>
	public static string[] Effects => ShippedTerrainDefines.Effects; // the engine table 0x1451f56f0, read from Anno1800.exe

	/// <summary>No material set resolved: the model is unknown, so nothing is assumed and the log says so.</summary>
	public static TerrainVariant Unknown { get; } = new(null, "", "", "");

	/// <summary>Selects the model from the island's material set. Pure data, no region lookup.</summary>
	public static TerrainVariant For(TerrainMaterialColors? materials)
	{
		if (materials == null)
		{
			return Unknown;
		}
		if (materials.ShaderType is not { } type)
		{
			return new TerrainVariant(null, materials.SetPath, "", "");
		}
		string effect = type >= 0 && type < Effects.Length ? Effects[type] : "";
		// Only the Arctic model is compiled into the viewer's shader so far. The define is the shipped
		// one (terrain_arctic.fx is terrain.fxh under ENABLE_ARCTIC_SHADING), so the block that runs is
		// the shipped block, not a re-creation.
		string defines = type == 1 ? "#define ENABLE_ARCTIC_SHADING 1\n" : "";
		return new TerrainVariant(type, materials.SetPath, effect, defines);
	}

	/// <summary>Prints which surface model this run uses, and what is not drawn of it.</summary>
	public void Report()
	{
		if (ShaderType is null && SetPath.Length == 0)
		{
			Log.NotFound("terrain.variant", "variant: no material set resolved, so the terrain surface model is unknown; the temperate composition runs");
			return;
		}
		if (ShaderType is null)
		{
			Log.NotFound("terrain.variant", $"variant: <ShaderType> is not in {SetPath}; the temperate composition runs (the engine's value for an absent field was not recovered)");
			return;
		}
		switch (ShaderType.Value)
		{
			case 0:
				Log.Info("terrain.variant", $"variant  {SetPath}  ShaderType 0 -> terrain (temperate: spec.r is the gloss, no ice/snow channels)");
				break;
			case 1:
				Log.Info("terrain.variant", $"variant  {SetPath}  ShaderType 1 -> terrain_arctic (ENABLE_ARCTIC_SHADING: spec.r = ice, spec.g = snow, gloss = GetArcticTerrainGloss functions_terrain.fxh:671)");
				ReportArcticGaps();
				break;
			case 2:
				Log.Info("terrain.variant", $"variant  {SetPath}  ShaderType 2 -> terrain_africa (ENABLE_AFRICA_SHADING)");
				ReportAfricaGap();
				break;
			default:
				Log.NotFound("terrain.variant", $"variant: <ShaderType> {ShaderType.Value} is outside the effect table 0..{Effects.Length - 1} ({SetPath}); the temperate composition runs");
				break;
		}
	}

	/// <summary>
	/// The two Arctic blocks the viewer does not draw, each with the reason. Reported here so a run on
	/// an Arctic island states them once instead of leaving them to the audit document.
	/// </summary>
	private static void ReportArcticGaps()
	{
		Log.Omission("terrain.arcticIce", "arctic ice: AddArcticTerrainIceEffect (functions_terrain.fxh:684-714) needs the spec channel (ice) AT SURFACE TIME. The viewer's bake stores 2 arrays (albedo+gloss, normal+height) where the engine stores 4, and psTerrain reads ice/snow from the baked spec array (cBakedSpecTexArray); computing the blend inside the composite instead would bake the camera-dependent parallax offset and glint with the top-down bake view, so it is not done. It arrives with the spec array of DELIVERY-TERRAIN section 6.4 item 1; the ice/snow gloss above is applied");
		Log.Omission("terrain.arcticSss", "arctic sss: GetArcticTerrainSubSurfaceScattering (functions_terrain.fxh:719-760) needs GetShadowDelta over the shadow map (BRDF_SHADOW_RADIUS * 4, 8 taps), which the viewer's single-partition shadow does not provide; snow and ice are shaded without it");
	}

	private static void ReportAfricaGap()
	{
		// The block lives in psTerrain (terrain.fxh:839, the TerrainDefault pass of terrain_africa.fx), so only the shipped
		// terrain draw runs it; the viewer's own terrain shader has no vegetate term.
		if (ViewerSwitches.ShippedTerrain)
		{
			Log.Info("terrain.africa", "africa vegetate: the shipped block (terrain.fxh:1323-1391, psTerrain) multiplies SampleVegetateMask (cTerrainVegetateMask), which the engine builds from the island's irrigation (IrrigationManager/m_StaticTileGrid, RiverGrid, the region's IrrigationConfig); the viewer builds it the same way at load (Environment/IrrigationVegetateMask, see its terrain.vegetate line) and binds it by name in the shipped TerrainDefault texture table");
		}
		else
		{
			Log.Omission("terrain.africa", "africa vegetate: NOT drawn - the green irrigated land is the shipped psTerrain block (terrain.fxh:1323-1391, TerrainDefault of terrain_africa.fx), which runs only on the shipped terrain draw (ISLAND_SHIPPED_TERRAIN=1, still opt-in); the viewer's own terrain shader has no vegetate term, so the mask built at load (terrain.vegetate line) is not sampled");
		}
	}
}
