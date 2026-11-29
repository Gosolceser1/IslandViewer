using System.Collections.Generic;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Core.Games;

/// <summary>
/// Anno 117 (Pax Romana). This file is the only place a 117 value may live: its own install evidence,
/// its own archive set, its own path table, its own reader settings, its own renderer kind.
///
/// <para>
/// <b>No value is inherited from Anno 1800.</b> A 117 field that is not proven from the 117 install is
/// NOT FOUND: the parameter stays null and the feature reports
/// <see cref="GameFeatureNotSupportedException"/>, which is what <c>GameProfiles.Anno1800</c> does for
/// its own unknowns. The RDA container and the FileDB container are shared *formats*; everything above
/// them is per game. Evidence: <c>docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md</c> §6.
/// </para>
/// </summary>
public static partial class GameProfiles
{
	/// <summary>
	/// Anno 117 - Pax Romana. Every value below is proven in
	/// <c>docs/anno117/islands/ANNO117-ISLAND-INVENTORY.md</c> §6 (and, for the index, §6.2 of the same
	/// doc plus <c>docs/anno117/READER-PLAN.md</c>).
	///
	/// <para>
	/// <see cref="GameEngineConstants"/> is carried since 117's own evidence exists: its terrain
	/// shader states the parallax/self-shadow constants (terrain.fxh:1134-1136) and its compiled
	/// terrain effects state TERRAIN_BAKED_TEX_SIZE (512 in 180/180 <c>.fxo</c>; registered by the exe
	/// at <c>0x1425fcff7</c>). The constants 117 does not state are INFERRED or neutral-with-omission
	/// (see the block below and <see cref="GameEngineConstants.NeutralConstants"/>), never borrowed.
	/// </para>
	///
	/// <para>
	/// Deliberately unsupported until a 117 value exists: the object-shader family map (117's
	/// <c>ShaderID</c>s 4, 5, 19-24 are not in 1800's map and are UNKNOWN), the mod packaging and the
	/// post constants. Each of those reports itself by name instead of borrowing 1800's numbers.
	/// </para>
	/// </summary>
	public static GameProfile Anno117 { get; } = new GameProfile(
		GameId.Anno117,
		"Anno 117 - Pax Romana",
		// §6.1: the exe named by the shipped install script, Steam app 3274580; `checksum_h.db`
		// verifies with the same salt as 1800 (§6.2). No `data0.rda`: the confirming pattern matches
		// the 42 shipped archive names and none of 1800's (§6.3).
		new GameInstallEvidence(
			"Bin/Win64/Anno117.exe",
			"maindata",
			// 117-only archive names (1800 ships `dataN.rda` + locale archives and no `provinces_*`).
			// The locale names are NOT confirmation: 117's broad archive *selection* pattern below also
			// matches `de_de0.rda`/`en_us0.rda`, which 1800 ships too, so confirming on those made
			// `GameInstall.TryDetect` report "plusieurs jeux" for an 1800 folder.
			new ReadOnlyArray<string>(new string[2] { "^provinces_roman\\.rda$", "^provinces_celtic\\.rda$" }),
			3274580),
		// §6.6: every 117 island document is FileDB v3, so the accepted range is 1..3 unchanged. The
		// schema set is 117's own: six embedded schema XMLs (GameData, Rd3d, HeightPage, MeshPage,
		// IslandInfo, MapTemplate), each field measured over 145/145 shipped bundles rather than
		// inherited from 1800 (docs/anno117/islands/ANNO117-SCHEMA-SET.md).
		new GameFileDbFormat(new ReadOnlyArray<int>(new int[3] { 1, 2, 3 }), FileDbSchemaSet.Anno117Island),
		// §6.6: the five shared manager blocks are direct children of GameSessionManager in a 117
		// `gamedata.data`; 117 has no `SpawnAreaPoints` - its spawn blocks are `ObjectSpawnManager`
		// (`StaticSpawnAreaGrids`/`GridPerSubId`).
		new GameIslandValidation(
			new ReadOnlyArray<string>(new string[6] { "TerrainManager", "RegrowManager", "AreaManager", "AreaManagerData", "AreaIDs", "ObjectSpawnManager" }),
			null),
		// §6.3: selects exactly the 42 shipped names (and none of 1800's). Only selection: the order
		// keeps coming from the index's own `ArchiveFiles` list.
		new GameArchiveSet(@"^(?:(?<locale>[a-z]{2}_[a-z]{2})(?<order>\d+)|zz_patchfiles_?(?<order>\d+)|(?:c?dlc\d+_)?(?:graphics|provinces)(?:_[a-z0-9]+)*|config|shared_configs|shaders|ui|infotips|script|sound|video|file_browse_patterns)\.rda$"),
		// §6.4: the 117 layout - every content path is `data/base/...` or `shared/base/...`, one flat
		// ambient folder, no `post/` level, `.exr` LUTs. `TerrainMaterialsFolder` is "" because 117 has
		// no `landscape/` directory at all (0 paths) and nothing in `src/` consumes the member; a
		// non-empty 1800 path here would be the defect this file exists to avoid.
		new GamePathTable(
			"data",
			"shared",
			"base",
			"config/export/assets.xml",
			"config/export/templates.xml",
			"config/export/properties.xml",
			"config/engine",
			"graphics/library/environment/material_sets",
			"config/engine/ambientsettings",
			null,
			"config/engine/enginesettings/default.xml",
			"config/engine/globals.xml",
			"config/engine/prop_sets.xml",
			"config/game/camera.xml",
			"graphics",
			"",
			"graphics/engine/sky",
			"graphics/library/ambient/color_grading",
			// §6.5: the names survive, the folders and extensions changed. The profile stores the path the
			// 117 archive actually ships, not an engine name resolved by 1800's `<stem>_0.dds` rule:
			// EngineTextureName records that rule as Anno 1800 only (Anno117.exe holds no `_%u.dds` format
			// string). Every path below is a record in the 117 index, and the engine names it too:
			// foam01.psd / noise_tex_3_16.png / noise01.png / noise_3d.dds / perlin_noise_and_gradients.dds /
			// rainsplash2_bump.dds / waves_small_y.dds at UTF-16 strings 0x14559cfe0, 0x145597ca0,
			// 0x145595de0, 0x14559d05c (Anno117.exe, .udata; measured 2026-11-29, docs/anno117/ANNO117-11-PATHS.md).
			new GameEngineTextureSet(
				"data/base/graphics/engine/water/foam01_0.dds",
				"data/base/graphics/engine/noise/noise_tex_3_16_0.dds",
				"data/base/graphics/engine/noise/noise01_0.dds",
				"data/base/graphics/engine/noise/noise_3d.dds")
			{
				WaveSmallY = "data/base/graphics/engine/water/waves_small_y.dds",
				PerlinNoise = "data/base/graphics/engine/noise/perlin_noise_and_gradients.dds",
				RippleBump = "data/base/graphics/engine/environment/rainsplash2_bump.dds",
				// `waves_small_xz` and the underwater height map are NOT FOUND in 117: the exe names no
				// `waves_small_xz.dds` at all (one `waves_small_y.dds` string, 0x145597ca0) and 0 records
				// match `underwater_heightmap` in the 117 index. They stay unset rather than reusing 1800.
			},
			null,
			"config/engine/posteffects/default.pfx",
			"[^/]*\\.exr"),
		// §6.11: the 117 `.a7m` is RDA V2.2 (the same magic value 2); the zlib level is the editor's
		// own re-encode choice, not a game value.
		new GameIslandFormats(2, 1),
		MaterialMapStorageKind.Rd3dRaster,
		// §6.11 (engine constants), measured on Anno117.exe and its own shipped shaders - not copied
		// from 1800. Every value below names its evidence; the two that no 117 file states are marked
		// INFERRED / NOT FOUND, and the NOT FOUND one prints itself as RenderOmission on every run
		// (NeutralConstants), so a 117 island builds terrain without a single invented number.
		new GameEngineConstants(
			// INFERRED 0: no 117 file names a sea-level offset. The height encoding is the shared format
			// and puts gamedata raw 0 at world 0 (TerrainHeightEncoding.GameDataRawToWorldHeight(0) == 0,
			// TerrainHeightEncoding.cs:65-68), and the viewer's ocean pass draws its surface at world 0
			// (WaterPass.cs:11). The absolute plane height is not recovered, exactly as on 1800.
			0f,
			// SHIPPED 512. Two independent 117 sources agree:
			//   1. the compiled terrain effect's LocalDefines - TERRAIN_BAKED_TEX_SIZE = 512 in 180 of
			//      180 `.fxo` that carry the define (data/shaders/cache/windx12/*.fxo, LocalDefines of
			//      the terrain variants; read with the shipped FileDB framing, docs/anno117/06-SHADERS.md
			//      §3.2/§3.6), which is the same artifact class 1800's 512 comes from;
			//   2. the exe registers the define by name - 0x1425fcff7 LEA RDX,[0x1456032a8]
			//      ("TERRAIN_BAKED_TEX_SIZE"), 0x1425fcff0 LEA R8,[0x1455fafe8] (u32 512),
			//      0x1425fd002 CALL 0x14267fd30 (define-vector emplace, 0x40-byte record).
			// The shader consumes it as the baked array edge (terrain.fxh:1149,1155,1279-1282), so it is
			// structurally load-bearing and a neutral value here would be a lie.
			TerrainBakedTexSize: 512,
			// SHIPPED-DERIVED 128: 117 moved this constant out of the cbuffer. Its bump normal is
			//   normalIntensity = 64 * texSizeFactor * chunkSizeFactor   (terrain.fxh:1325)
			// with texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256.0 = 2.0 (terrain.fxh:1155) and
			// chunkSizeFactor = 1 / GetNodeLevelSizeFactor() (terrain.fxh:1146), so the floor-level
			// product is 64 * 2 = 128 and the per-node division is the viewer's own
			// `cBumpIntensity / (1 << BakedLevelAboveFloor)` (Terrain.hlsl:1001), which is the same
			// chunkSizeFactor. 1800's 20 is a DIFFERENT expression (0.5 * NORMAL_MAP_INTENSITY *
			// texSizeFactor, reference/shaders/1800/.../terrain.fxh:1175) and is not used here.
			TerrainNormalMapIntensity: 128f,
			// SHIPPED literals of the 117 terrain shader (TerrainShading, terrain.fxh:1134-1136). 117
			// declares them in the shader instead of reading cTrnRenderParams, which no longer exists in
			// its cbTerrainRenderParams (constants_terrain.fxh:23-37). Parallax is 3.5 in 117, not the
			// 7 that 1800's live cbuffer copy held.
			TerrainParallaxIntensity: 3.5f,
			TerrainSelfShadowIntensity: 3f,
			TerrainSelfShadowLength: 1.5f,
			// GlowBrightness stays NOT FOUND: 117 declares the field (constants.fxh:114 `cGlowBrightness`)
			// but no shipped file carries a value and its writer is not recovered, so it is neutral 0 and
			// listed in NeutralConstants below. MaxRiverFlowSpeed / ShadowDepthBias* are NOT FOUND on
			// 117 for the same reasons they are on 1800 (per-river WaterFlow points; host-side rasterizer
			// state), and both stay null as they are there.
			NeutralConstants:
			[
				"GlowBrightness is NOT FOUND in any 117 file (constants.fxh:114 declares cGlowBrightness, no file states a value, writer not recovered), so the neutral 0 is used: the model/material emissive term Glow.rgb * Glow.a * cGlowBrightness (functions_lighting_base.fxh:308) is off and emissive props render unlit. The terrain and water passes do not read it",
			],
			TerrainConstantSources:
				"117: TERRAIN_BAKED_TEX_SIZE 512 (compiled terrain effect LocalDefines, 180/180 .fxo; exe 0x1455fafe8), bump intensity 64*texSizeFactor = 128 (terrain.fxh:1325,1155), parallax 3.5 / self-shadow 3.0 / length 1.5 (terrain.fxh:1134-1136)"),
		// §6.10: 117 compiles `psTerrainDeferred` + `gbuffer.fxh` + `deferred_shading.fx`; the viewer's
		// forward renderer is 1800-only, so the session gate refuses with `NOT FOUND game.renderer`
		// (Program.Viewer.cs) instead of drawing 117 with 1800 rules.
		GameRendererKind.Deferred117,
		null,   // §6.11: no 117 mod island pool exists that any shipped file describes
		// §6.7: `GritMap2` 8 words per block is unchanged (145/145); `SlushMap` and `TintsMap` are
		// absent from every 117 `rd3d.data` (145/145 absent).
		new GameRd3dBlockMaps(new Rd3dBlockMapFormat("GritMap2", 8), null, null),
		// §6.8: 117's `ShaderID`s are its own; ids 4, 5 and 19-24 do not exist in 1800's map and are
		// UNKNOWN, so the map is empty and every object reports its family as unsupported.
		new GameObjectShaders(new Dictionary<int, ObjectShaderFamily>()),
		null)   // §6.9: every 117 island carries `Terrain/MaterialSetFileName` (145/145) - no fallback name
	{
		// §6.9: `cDayNight` and `cLgtDirectionUncapped` survive in 117's shaders; `cWaterQuality`,
		// `cLgtCamBoundActive`, `cInlandWaterHeightOffset` and `cScatteringSunColor` do not occur in
		// any of the 273 shipped 117 `.fx`/`.fxh`, so they are NOT FOUND rather than renamed by guess.
		WaterFields = new GameWaterFieldNames(
			new ReadOnlyArray<string>(new string[2] { "cDayNight", "cLgtDirectionUncapped" }),
			null),
	};

	/// <summary>
	/// Anno 117's profiles. Kept separate from the 1800 list so a change to one game can never move the
	/// other; <see cref="All"/> keeps 1800 first.
	/// </summary>
	private static partial IReadOnlyList<GameProfile> Anno117Profiles => new ReadOnlySingleElementList<GameProfile>(Anno117);

	/// <summary>
	/// The provenance ledger for 117, declared here and not in the 1800 file. Only values that have a
	/// shipped source are declared: 117's `GritMap2` word count is measured on 145/145 islands, its
	/// archive-relative zlib level is the editor's own choice, and the terrain constants come from
	/// 117's own shader lines and compiled effects (the sea level is INFERRED 0, declared as a literal
	/// because no file states it; GlowBrightness has no value at all and is declared nowhere - it is
	/// printed as RenderOmission by `GameEngineConstants.NeutralConstants`).
	/// </summary>
	private static void DeclareAnno117Literals()
	{
		GameProfile profile = Anno117;
		foreach (Rd3dBlockMapFormat map in profile.Rd3dBlockMaps.Maps)
		{
			RenderProvenance.DeclareGame("game117.rd3d." + map.Element + ".words_per_block", map.WordsPerBlock, "117 island bundle rd3d.data " + map.Element + " (GritMap2 map bytes = w*h*16 on 145/145 islands, ANNO117-ISLAND-INVENTORY §5.2)", "GameProfiles.Anno117 GameRd3dBlockMaps");
		}
		RenderProvenance.DeclareBudget("game117.archive_member_zlib_level", profile.IslandFormats.ArchiveMemberZlibLevel, "editor re-encode choice: zlib stores no level, so no shipped file can confirm it", "GameProfiles.Anno117 GameIslandFormats.ArchiveMemberZlibLevel");

		// INFERRED 0: the height encoding (shared format) puts gamedata raw 0 at world 0 and the viewer's
		// ocean pass draws at world 0. No 117 file states a sea-level offset.
		RenderProvenance.DeclareConstant("game117.sea_level_world_metres", profile.Engine.SeaLevelWorldMetres, "GameProfiles.Anno117 GameEngineConstants.SeaLevelWorldMetres; INFERRED from TerrainHeightEncoding.GameDataRawToWorldHeight(0) == 0 on 117 gamedata and the water plane at world 0 (WaterPass.cs:11); not stated by any 117 file");

		// PROVEN 512: LocalDefines of 180/180 117 terrain .fxo + the exe's define record (0x1455fafe8).
		RenderProvenance.DeclareGame("game117.terrain_baked_tex_size", profile.Engine.TerrainBakedTexSize, "117 compiled terrain effect LocalDefines TERRAIN_BAKED_TEX_SIZE = 512 (180/180 data/shaders/cache/windx12/*.fxo carrying the define) and the exe's define record: 0x1425fcff7 LEA RDX,[0x1456032a8] name, 0x1425fcff0 LEA R8,[0x1455fafe8] u32 512, 0x1425fd002 CALL 0x14267fd30 emplace", "GameProfiles.Anno117 GameEngineConstants.TerrainBakedTexSize");

		// SHIPPED-DERIVED: 64 * texSizeFactor(2) from terrain.fxh:1325 with terrain.fxh:1155.
		RenderProvenance.DeclareGame("game117.terrain_normal_map_intensity", profile.Engine.TerrainNormalMapIntensity ?? 0f, "SHIPPED-DERIVED: 117's bump normal is 64 * texSizeFactor * chunkSizeFactor (terrain.fxh:1325) with texSizeFactor = TERRAIN_BAKED_TEX_SIZE/256 = 2 (terrain.fxh:1155), i.e. 128 at the floor level; the viewer's Terrain.hlsl:1001 applies the same chunk division", "GameProfiles.Anno117 GameEngineConstants.TerrainNormalMapIntensity");

		// SHIPPED literals of the 117 terrain shader.
		RenderProvenance.DeclareGame("game117.terrain_parallax_intensity", profile.Engine.TerrainParallaxIntensity ?? 0f, "SHIPPED: `float PARALLAX_MAP_INTENSITY = 3.5;` in the 117 terrain shader (terrain.fxh:1134)", "GameProfiles.Anno117 GameEngineConstants.TerrainParallaxIntensity");
		RenderProvenance.DeclareGame("game117.terrain_self_shadow_intensity", profile.Engine.TerrainSelfShadowIntensity ?? 0f, "SHIPPED: `float SELF_SHADOW_INTENSITY = 3.0;` (terrain.fxh:1135)", "GameProfiles.Anno117 GameEngineConstants.TerrainSelfShadowIntensity");
		RenderProvenance.DeclareGame("game117.terrain_self_shadow_length", profile.Engine.TerrainSelfShadowLength ?? 0f, "SHIPPED: `float SELF_SHADOW_LENGTH = 1.5;` (terrain.fxh:1136)", "GameProfiles.Anno117 GameEngineConstants.TerrainSelfShadowLength");
	}
}
