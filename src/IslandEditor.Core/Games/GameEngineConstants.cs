using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Games;

// Engine values that are not read from any shipped XML. A null member means the installed game does
// not state that number in any file in scope (NOT FOUND); it is never a substitute constant.
//
//   SeaLevelWorldMetres  INFERRED 0. No shipped file names a sea-level offset. Two consistent facts:
//                        the height encoding puts gamedata raw 0 at world 0
//                        (TerrainHeightEncoding.GameDataRawToWorldHeight(0) == 0, docs/anno1800/island/HEIGHT-PAGE.md:132),
//                        and the engine mirrors the view for the ocean reflection pass about a plane
//                        the viewer places at y = 0 (docs/anno1800/engine/ENGINE-WATER.md §7 and the shipped
//                        `cMtxViewProjUnmirrored` at data/shaders/include/constants.fxh:235). The
//                        absolute plane height itself is not recovered, so this is INFERRED, not
//                        PROVEN (docs/anno1800/audit/INVENTED-AUDIT.md:317-320). Declared as a literal in the
//                        provenance ledger by GameProfiles.DeclareLiterals.
//   ShadowDepthBias*     NOT FOUND: no shipped file (.fx/.fxh, enginesettings, ambient, camera.xml)
//                        carries a shadow rasterizer depth bias; the engine sets it host-side. The
//                        editor's former 0.0004/0.0005/0.02 numbers were never tied to a shipped value
//                        and ShadowDepthBias() had no caller, so they are dropped rather than kept.
//   TerrainBakedTexSize  PROVEN 512, WIRED. `TERRAIN_BAKED_TEX_SIZE = 512` in the terrain effect's
//                        GlobalDefines, decoded from the shipped compiled effect
//                        (docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md §1:54; the `effect.txt` there is the
//                        ShaderAudit dump of `data/shaders/cache/<hash>.fxo`,
//                        docs/anno1800/tools/SHADER-DECODE.md:108). The engine registers the define by name at
//                        0x141e09d10. GameProfiles.Anno1800 carries 512 and the viewer's albedo bake
//                        consumes it (Terrain.cs -> BakeAlbedo(bakedTexSize, …)); the former typed
//                        1024 was invented and is gone. 0 in another profile still means NOT WIRED —
//                        Terrain.cs then prints NOT FOUND and skips the bake.
//   TerrainNormalMapIntensity  MEASURED 20, not traced to its writer. cTrnRenderParams.x
//                        (constants_terrain.fxh:24, read as NORMAL_MAP_INTENSITY at terrain.fxh:894)
//                        read from the running game: 1,044 of 1,045 live cbTerrainRenderParams copies
//                        hold (20, 7, 3, 1.5) on 384- and 128-WS islands
//                        (docs/anno1800/audit/LIVE-READ-2026-11-06.md). No maindata file carries it. Null = NOT FOUND.
//   TerrainParallaxIntensity / TerrainSelfShadowIntensity / TerrainSelfShadowLength  MEASURED 7 / 3 / 1.5,
//                        cTrnRenderParams.y/.z/.w (terrain.fxh:895-897), the same live copies as .x above;
//                        writer not recovered. Null = NOT FOUND.
//   GlowBrightness       MEASURED 4.59479, writer not recovered. cbPerFrame cGlowBrightness
//                        (constants.fxh:127, +0x12C: the float before cLgtDirection at +0x130) read from
//                        the running game (docs/anno1800/audit/LIVE-READ-2026-11-06.md). It equals 2^2.2 =
//                        GammaToLinear(2.0), the shader's own emissive default (model_common.fxh:522-523).
//   MaxRiverFlowSpeed    NOT FOUND: no shipped file states a global river flow cap; the island's
//                        WaterFlow control points carry the per-river speeds (WaterData), which is what
//                        the water pass uses when this is null.
//   NeutralConstants     A per-game list of the members above that the game's own files do not state, so
//                        a neutral value (0 / 1) stands in and LOOKS like data to every consumer. Each
//                        entry is a sentence the terrain builder prints as one RenderOmission
//                        (RO-TERRAIN-ENGINE-CONSTANTS), naming the constant and what it degrades, so the
//                        neutral value is never silent. Anno 1800 has no such member (all of its values
//                        are measured or inferred), so its log is unchanged. Null = nothing to declare.
//   TerrainConstantSources  One sentence citing where this game's terrain constants above come from
//                        (shipped shader lines / effect defines / addresses). The terrain builder prints
//                        it on the "normal height bump" line. Null = the Anno 1800 wording is used.
public sealed record GameEngineConstants(float SeaLevelWorldMetres, float? ShadowDepthBiasScale = null, float? ShadowDepthBiasMinimum = null, float? ShadowDepthBiasMaximum = null, int TerrainBakedTexSize = 0, float? MaxRiverFlowSpeed = null, float? TerrainNormalMapIntensity = null, float? GlowBrightness = null, float? TerrainParallaxIntensity = null, float? TerrainSelfShadowIntensity = null, float? TerrainSelfShadowLength = null, IReadOnlyList<string>? NeutralConstants = null, string? TerrainConstantSources = null)
{
	public float? ShadowDepthBias(float averageExtent)
	{
		if (!ShadowDepthBiasScale.HasValue || !ShadowDepthBiasMinimum.HasValue || !ShadowDepthBiasMaximum.HasValue)
		{
			return null;
		}
		return Math.Clamp(ShadowDepthBiasScale.Value * MathF.Pow(MathF.Max(0.01f, averageExtent), 1f / 3f), ShadowDepthBiasMinimum.Value, ShadowDepthBiasMaximum.Value);
	}
}
