using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IslandEditor.Core.Rendering;

namespace IslandEditor.Core.Games;

public static partial class GameProfiles
{
	// Runs after the field initializers, so Anno1800 already exists.
	static GameProfiles()
	{
		DeclareLiterals();
		DeclareAnno117Literals();
	}

	// Every value in this file is either PROVEN from a shipped file / decompiled address, or it is a
	// literal that DeclareLiterals puts into the provenance ledger. A value no shipped file states is
	// null (NOT FOUND) and never a plausible number — see GameIslandValidation, GameModPackaging and
	// GameEngineConstants for the individual NOT FOUND notes.
	public static GameProfile Anno1800 { get; } = new GameProfile(GameId.Anno1800, "Anno 1800", new GameInstallEvidence("Bin/Win64/Anno1800.exe", "maindata", new ReadOnlySingleElementList<string>("^data0\\.rda$"), 916440, "Anno 1800" /* the engine's Documents product folder: %USERPROFILE%\Documents\Anno 1800\config\engine.ini, docs/anno1800/engine/ENGINE-DEBUGGING.md */), new GameFileDbFormat(new ReadOnlyArray<int>(new int[3] { 1, 2, 3 }), FileDbSchemaSet.Anno1800Island), new GameIslandValidation(new ReadOnlyArray<string>(new string[6] { "TerrainManager", "RegrowManager", "AreaManager", "AreaManagerData", "AreaIDs", "SpawnAreaPoints" }), null), new GameArchiveSet("^(?:data(?<order>\\d+)|(?<locale>[a-z]{2}_[a-z]{2})(?<order>\\d+)|(?<benchmark>benchmark))\\.rda$"), new GamePathTable("data", null, "", "config/export/main/asset/assets.xml", "config/export/main/asset/templates.xml", "config/export/main/asset/properties.xml", "config/engine", "config/engine/material_sets", "config/engine/ambientsettings/local", "config/engine/ambientsettings/global", "config/engine/enginesettings/default.xml", null, "config/engine/prop_sets/prop_sets.xml", "config/game/camera.xml", "graphics", "graphics/landscape/terrain", "graphics/effects/sky", "graphics/effects/color_grading", new GameEngineTextureSet("data/graphics/effects/water/foam01.psd", "data/graphics/effects/noise/noise_tex_3_16.png", "data/graphics/effects/noise/noise01.png", "data/graphics/effects/noise/noise_3d.dds")
{
		// NOT FOUND: no string in Anno1800.exe names this file (`ghidra.ps1 whereis --raw underwater_heightmap`:
		// 0 hits). The engine builds the underwater height texture at run time from underwater.xml's
		// SplatHeightmaps with underwater_builder.fx (loader 0x141dedaa0, builder 0x141ded750/0x141def130;
		// docs/anno1800/water/ANNO1800-WATER.md §R3, §S5-S6). The water pass reports the missing input as
		// RenderOmission water.patch.underwater.
		UnderwaterHeightMap = null,
		WaveSmallXZ = "data/graphics/effects/water/waves_small_xz.dds",
		WaveSmallY = "data/graphics/effects/water/waves_small_y.dds"
}, "sessions/islands/pool/modded", "config/engine/posteffects/post/default.pfx" /* shipped post-effect chain: docs/anno1800/engine/ENGINE-AA-SSAO-BLOOM.md §3.1:702 */), new GameIslandFormats(2, 1 /* 2 = the RDA "Resource File V2.2" magic, proven; 1 = this editor's re-encode level, NOT a game value - see GameIslandFormats */), MaterialMapStorageKind.Rd3dRaster, new GameEngineConstants(0f /* sea level = world y 0; INFERRED, see GameEngineConstants. Shadow bias: NOT FOUND. */, TerrainBakedTexSize: 0 /* not typed: read at run time from the LocalDefines of the island's own shipped terrain effect variants (Viewer ShippedTerrainDefines; 864/864 state 512, SequenceCore --fxo-audit 2026-11-24) */, TerrainNormalMapIntensity: 20f /* MEASURED live cTrnRenderParams.x (constants_terrain.fxh:24), docs/anno1800/audit/LIVE-READ-2026-11-06.md; writer in the exe not recovered. */, TerrainParallaxIntensity: 7f, TerrainSelfShadowIntensity: 3f, TerrainSelfShadowLength: 1.5f /* MEASURED live cTrnRenderParams.y/.z/.w, same copies (docs/anno1800/audit/LIVE-READ-2026-11-06.md); writer not recovered */, GlowBrightness: 4.59479f /* MEASURED live cbPerFrame+0x12C cGlowBrightness (constants.fxh:127), docs/anno1800/audit/LIVE-READ-2026-11-06.md; writer not recovered. */), GameRendererKind.Forward1800, new GameModPackaging(null, null), new GameRd3dBlockMaps(new Rd3dBlockMapFormat("GritMap2", 8), new Rd3dBlockMapFormat("SlushMap", 4), new Rd3dBlockMapFormat("TintsMap", 4)), new GameObjectShaders(new Dictionary<int, ObjectShaderFamily>
	{
		[0] = ObjectShaderFamily.Cloth,
		[1] = ObjectShaderFamily.Model,
		[2] = ObjectShaderFamily.Glass,
		// ShaderID 4 is also the cutout volume: river_mine_pump_building.cfg carries a MODEL with
		// ShaderID 4, VertexFormat P4h, CUT_OUT_TERRAIN 1 and CUT_OUT_WATER 1 (same shape as id 5).
		[4] = ObjectShaderFamily.Cutout,
		// ShaderID 5 is the cutout volume: quay_system_02_element_02_var_02.cfg holds a second MODEL
		// with <ShaderID>5, <VertexFormat>P4h, CUT_OUT_WATER 1 and no texture keys
		// (src/IslandEditor.Viewer/ObjectConfig.cs:23-25). The addon's Cutout name agrees.
		[5] = ObjectShaderFamily.Cutout,
		[6] = ObjectShaderFamily.TextureAtlas,
		[7] = ObjectShaderFamily.Water,
		[8] = ObjectShaderFamily.Model,
		[9] = ObjectShaderFamily.Flipbook,
		[14] = ObjectShaderFamily.Interface,
		[16] = ObjectShaderFamily.Interface,
		[17] = ObjectShaderFamily.Interface,
		[18] = ObjectShaderFamily.LowPoly
	}), "terra_01.xml")
	{
		WaterFields = new GameWaterFieldNames(new ReadOnlyArray<string>(new string[5] { "cDayNight", "cWaterQuality", "cLgtDirectionUncapped", "cLgtCamBoundActive", "cInlandWaterHeightOffset" }), "cScatteringSunColor")
	};

	/// <summary>
	/// Every game this build can open, Anno 1800 first: <c>EngineIni.DefaultPath</c> and the tools'
	/// first-install-found rule depend on that order. Each game's profile and every value in it live in
	/// that game's own file - this one for 1800, <c>GameProfiles.Anno117.cs</c> for 117 - and a game
	/// never inherits another game's constants, path table, block maps or shader families.
	/// </summary>
	public static IReadOnlyList<GameProfile> All { get; } = BuildAll();

	private static IReadOnlyList<GameProfile> BuildAll()
	{
		List<GameProfile> profiles = [Anno1800];
		profiles.AddRange(Anno117Profiles);
		return profiles.AsReadOnly();
	}

	/// <summary>Anno 117's profiles, implemented in <c>GameProfiles.Anno117.cs</c>.</summary>
	private static partial IReadOnlyList<GameProfile> Anno117Profiles { get; }

	public static GameProfile For(GameId id)
	{
		return All.First((GameProfile profile) => profile.Id == id);
	}

	// The provenance ledger. Every value below either has a shipped source (declared Game) or is a
	// literal this file still carries (declared Constant / Budget), so the session report
	// (provenance.md, written by RenderProvenance.WriteReport) lists it next to the streamed values.
	// A value that is NOT FOUND is not declared at all — there is no number to declare, and declaring
	// one would be the invention this ledger exists to catch.
	private static void DeclareLiterals()
	{
		GameProfile profile = Anno1800;

		// PROVEN word counts per block, measured on a shipped island bundle
		// (moderate_3rdparty06_01.a7m -> rd3d.data): GritMap2 64x64x8 = 32,768 int16,
		// SlushMap 64x64x4 = 16,384, TintsMap 128x128x4 = 65,536 — each exactly the decoded
		// attribute length (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.1).
		foreach (Rd3dBlockMapFormat map in profile.Rd3dBlockMaps.Maps)
		{
			RenderProvenance.DeclareGame("game.rd3d." + map.Element + ".words_per_block", map.WordsPerBlock, "island bundle rd3d.data " + map.Element + " (64x64x8 / 64x64x4 / 128x128x4 match the decoded lengths)", "GameProfiles.Anno1800 GameRd3dBlockMaps");
		}

		// INFERRED 0: no shipped file states a sea-level offset. The height encoding puts gamedata raw 0
		// at world 0 and the engine mirrors the ocean reflection about a plane the viewer places at
		// y = 0 (docs/anno1800/water/ANNO1800-WATER.md §7, constants.fxh:235). The plane height itself is not recovered.
		RenderProvenance.DeclareConstant("game.sea_level_world_metres", profile.Engine.SeaLevelWorldMetres, "GameProfiles.Anno1800 GameEngineConstants.SeaLevelWorldMetres; INFERRED, not stated by any shipped file");

		// TERRAIN_BAKED_TEX_SIZE is not a profile value for Anno 1800: the viewer reads it per island from the
		// LocalDefines of the shipped terrain effect the material set's ShaderType selects (ShippedTerrainDefines).
		// A profile that still states it (Anno 117, which ships no .fx to identify the family) is declared here.
		if (profile.Engine.TerrainBakedTexSize > 0)
		{
			RenderProvenance.DeclareGame("game.terrain_baked_tex_size", profile.Engine.TerrainBakedTexSize, "compiled terrain effect GlobalDefines TERRAIN_BAKED_TEX_SIZE (data/shaders/cache/*.fxo; define registered at 0x141e09d10)", "GameProfiles.Anno1800 GameEngineConstants.TerrainBakedTexSize");
		}

		if (profile.Engine.GlowBrightness is { } glowBrightness)
		{
			RenderProvenance.DeclareGame("game.glow_brightness", glowBrightness, "MEASURED: live cbPerFrame+0x12C cGlowBrightness (constants.fxh:127; docs/anno1800/audit/LIVE-READ-2026-11-06.md); writer not recovered", "GameProfiles.Anno1800 GameEngineConstants.GlowBrightness");
		}
		if (profile.Engine.TerrainNormalMapIntensity is { } normalIntensity)
		{
			RenderProvenance.DeclareGame("game.terrain_normal_map_intensity", normalIntensity, "MEASURED: live cbTerrainRenderParams.x of the running game (1,044/1,045 copies; docs/anno1800/audit/LIVE-READ-2026-11-06.md); writer in the exe not recovered", "GameProfiles.Anno1800 GameEngineConstants.TerrainNormalMapIntensity");
		}

		// Editor re-encode choice, NOT game data: a zlib stream does not record the level it was written
		// with, so no shipped file can confirm it. Its only reader is tools\RdaConsole (EncodeCtt).
		RenderProvenance.DeclareBudget("game.archive_member_zlib_level", profile.IslandFormats.ArchiveMemberZlibLevel, "editor re-encode choice: zlib stores no level, so no shipped file can confirm it", "GameProfiles.Anno1800 GameIslandFormats.ArchiveMemberZlibLevel; only reader tools\\RdaConsole EncodeCtt");

		// ShaderID -> family. The id is shipped (a building .cfg carries <ShaderID>8</ShaderID> at
		// data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.cfg:23); the mapping to an
		// ObjectShaderFamily is this project's decoding and no shipped file states it.
		foreach (KeyValuePair<int, ObjectShaderFamily> shader in profile.ObjectShaders.Families)
		{
			RenderProvenance.DeclareConstant("game.object_shader_family." + shader.Key, shader.Key, "GameProfiles.Anno1800 ObjectShaders: ShaderID " + shader.Key + " -> " + shader.Value + " (mapping is this project's decoding; the id itself is shipped in .cfg <ShaderID>)");
		}
	}
}
