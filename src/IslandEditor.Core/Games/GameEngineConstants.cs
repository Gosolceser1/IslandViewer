using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Games;

// Engine values that are not read from any shipped XML. A null member means the installed game does
// not state that number in any file in scope (NOT FOUND); it is never a substitute constant.
//
//   SeaLevelWorldMetres  INFERRED 0. No shipped file names a sea-level offset. Two consistent facts:
//                        the height encoding puts gamedata raw 0 at world 0
//                        (TerrainHeightEncoding.GameDataRawToWorldHeight(0) == 0, docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md:132),
//                        and the engine mirrors the view for the ocean reflection pass about a plane
//                        the viewer places at y = 0 (docs/anno1800/water/ANNO1800-WATER.md §7 and the shipped
//                        `cMtxViewProjUnmirrored` at data/shaders/include/constants.fxh:235). The
//                        absolute plane height itself is not recovered, so this is INFERRED, not
//                        PROVEN (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md:317-320). Declared as a literal in the
//                        provenance ledger by GameProfiles.DeclareLiterals.
//   ShadowDepthBias*     NOT FOUND: no shipped file (.fx/.fxh, enginesettings, ambient, camera.xml)
//                        carries a shadow rasterizer depth bias; the engine sets it host-side. The
//                        editor's former 0.0004/0.0005/0.02 numbers were never tied to a shipped value
//                        and ShadowDepthBias() had no caller, so they are dropped rather than kept.
//   TerrainBakedTexSize  READ FROM DATA for Anno 1800 (profile 0). `TERRAIN_BAKED_TEX_SIZE` is a local
//                        define of every shipped terrain variant (FUN_141da5990 formats it; name registered
//                        at 0x141e09d10); Viewer ShippedTerrainDefines reads it per island from the family the
//                        material set's ShaderType selects. Measured 2026-11-24, SequenceCore --fxo-audit over
//                        56,832 .fxo: terrain / terrain_arctic / terrain_africa, 288 variants each, all 512.
//                        A profile value > 0 (Anno 117 only, which ships no .fx) is used as stated there;
//                        no value at all means NOT FOUND and the bake is skipped.
//   TerrainNormalMapIntensity  MEASURED 20, not traced to its writer. cTrnRenderParams.x
//                        (constants_terrain.fxh:24, read as NORMAL_MAP_INTENSITY at terrain.fxh:894)
//                        read from the running game: 1,044 of 1,045 live cbTerrainRenderParams copies
//                        hold (20, 7, 3, 1.5) on 384- and 128-WS islands
//                        (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md). No maindata file carries it. Null = NOT FOUND.
//   TerrainParallaxIntensity / TerrainSelfShadowIntensity / TerrainSelfShadowLength  MEASURED 7 / 3 / 1.5,
//                        cTrnRenderParams.y/.z/.w (terrain.fxh:895-897), the same live copies as .x above;
//                        writer not recovered. Null = NOT FOUND.
//   GlowBrightness       MEASURED 4.59479, writer not recovered. cbPerFrame cGlowBrightness
//                        (constants.fxh:127, +0x12C: the float before cLgtDirection at +0x130) read from
//                        the running game (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md). It equals 2^2.2 =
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
