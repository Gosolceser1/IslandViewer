# Anno 1800 viewer literals sweep (2026-11-27)

Scope: numeric and logic literals in `src/IslandEditor.Viewer/**` and its HLSL. Excluded (other agents):
`Dx12Viewer.ShippedInlandWater.cs`, `Dx12Viewer.ShippedWaterEffects.cs`, `ShippedPipelines.cs`, placeholder
creation lines. Shipped sources were extracted from `<game>\maindata` with `SequenceCore --extract`;
exe facts are cited from `docs/anno1800/**` only (no Ghidra run). Verdicts: CONFIRMED / WRONG / INVENTED /
UNVERIFIED (a source is cited but could not be checked in this pass).

## Water

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Shaders/Water.hlsl:421-437 (old) | golden-angle disc `i*2.39996323`, `8*sqrt((i+1)/9)`, `sum*0.1` | INVENTED (tap positions) | engine taps at `cShadowSampleOffsets[i]*filterRadius` (functions_shadow.fxh:64), runtime state, no shipped file; the shader comment itself called the disc a viewer rule | replaced by one centre tap; `Log.Omission RO-WATER-SHADOW-TAPS` in Dx12Viewer.Water.cs |
| Shaders/Water.hlsl:397-400 | `0.2`, `0.33`, `0.8` | CONFIRMED | functions_water.fxh:199-207 GetWaterFakeLightingColor | none |
| Shaders/Water.hlsl:338,346,347 | `0.5`, `1.2`, `0.2`, `30` | CONFIRMED | functions_scattering.fxh:16,29,32 (ComputeSkyColorHelper) | none |
| Shaders/Water.hlsl:495-496 | `0.2`, `0.06`, `3.0`, `3.0` | CONFIRMED | water_ocean.fx:272-273 animNoise | none |
| Shaders/Water.hlsl:276-287 | `0.8`, `0.7` | CONFIRMED | water_ocean.fx contains the cited `*0.8` / `waterDepth*0.7` terms (6 hits each) | none |
| Environment/OceanFftConstants.cs:160-166,257-261 | perlin `(35,39,46)`, `(0.45,0.23,1.09)`, `(2,2.2,2.6)`, `2.6`, `1/1024`, `1/512`, PATCH_BLEND 35/320 | CONFIRMED | docs/anno1800/water/ANNO1800-WATER.md:136,1974 (`0x141dab340`..`0x141dab37b`) | none |
| Environment/OceanFftConstants.cs:93 | `WaveTimeScale 0.1` | CONFIRMED | `cWaveTime = 0.1 * seconds`, `0x141daa5b0` (Dx12Viewer.Water.cs:170 citation, ANNO1800-WATER.md) | none |
| Passes/WaterPass.cs:899 | `-0.3` perlin movement | CONFIRMED | `0x141d1af5f`, measured 159.0618 -> -47.7233 (WaterSettings.cs:141, ANNO1800-WATER.md) | none |
| Environment/WaterSettings.cs:153-155 | `pow(x, 2.2)` | CONFIRMED | `0x141dab15d` (cited in the log line) | none |
| Environment/OceanFftConstants.cs:225-228 | 117 `22`, `9.81`, `0.33`, patch `4096`/`32`/`16` | CONFIRMED (prior audit) | docs/anno1800/audit/HARDCODE-AUDIT.md:970-972 | none |
| Water/OceanBlend117.cs:83-84 | `0.12/0.80`, `0.40/0.40` | UNVERIFIED | cites a 117 shader `:372-385`; Anno 117 data not read in this pass | none; listed for the 117 audit |
| Water/OceanBlend117.cs:53 | `WorldUnitsPerMeter 0.25` | UNVERIFIED | 117 rule, not re-checked | none |
| Water/RiverSpline.cs:46,49 | `0.001`, `0.1` | CONFIRMED | shipped BezierCurve defaults, `0x141fb71d0` (docs/anno1800/BEZIERPATH.md §4) | none |
| Water/RiverFlowMap.cs:579, RiverMesh.cs:467 | `0.125` offset | CONFIRMED | water_cluster_flow.fx:150 (cited) | none |
| Rendering/Dx12Viewer.Water.cs:622-623, Water.hlsl:246 | `+0.25` height-texel offset | UNVERIFIED | no shader line cited at the site | none; needs the shipped sampler line |
| Rendering/Dx12Viewer.Water.cs:749-762 | gate/foam `0.01`, `0.99`, `4`, `0.25` | CONFIRMED (diagnostic only) | water_inland_water.fx:671,692-696 (cited); used only for a DIAG print | none |
| Rendering/Dx12Viewer.Water.cs:114 | Turbidity default `1.0` | CONFIRMED | `FUN_140da6080` compares against `0x3f800000` | none |

## Waterfall

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Passes/WaterfallPass.cs:308 (old) | desync `(x*7 + z*13) % 37`, `& 0x3F` | INVENTED (placement weights) | engine `((ptr & 0xfff) % 37) / 37`, `0x141cb48f0` (ANNO1800-WATER.md:4098,5852); no instance pointer in the viewer | removed; offset 0; `Log.Omission RO-WATERFALL-DESYNC` printed once |
| Passes/WaterfallPass.cs:306 | `Math.Max(0.0001, LoopSeconds)` | viewer rule | division guard on a shipped loop time; does not change a valid value | none |
| Passes/WaterfallPass.cs:280 | `Math.Min(32, ShadowOffsets.Length)` | viewer rule | cbuffer slot size (camera slice of 32 floats), not an asset cap | none |
| Shaders/Waterfall.hlsl:96-103 | `0.2`, `1.0`, `0.9`, `1.0`, `0.7`, `0.8` | CONFIRMED | particle.fx:2,5,8,11,16,17 | none |
| Shaders/Waterfall.hlsl:225 | `8*o*o` | CONFIRMED | particle.fx:196 | none |
| Shaders/Waterfall.hlsl:175 | alpha cut `0.02` | CONFIRMED (value) | particle.fx:206; note the engine tests after `* ParticleColor`, the viewer before it: order not re-checked | none; flagged |
| Shaders/Waterfall.hlsl:256 | depth bias `18` / `1` | CONFIRMED | particle.fx:218 | none |
| Shaders/Waterfall.hlsl:163,280-281 | `255`, `256`, `+0.5` | UNVERIFIED | byte decode of baked textures, cites functions_particle.fxh (not extracted in this pass) | none |
| Water/WaterfallScene.cs:274 | ColorBoost `pow(b*0.07, 2.1)+1`, absent -> 1 | CONFIRMED | `FUN_141ede090`, ANNO1800-WATER.md:3895,6021; absent byte 0 gives exactly 1 | none |

## Terrain

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Terrain/TerrainBuilder.MeshPages.cs:29 | skirt `max((1<<level)>>6, 0.25)` | CONFIRMED | terrain.fxh:754 | none |
| Shaders/Terrain.hlsl:817-819 | `4c - 1.5`, `16 * alpha` | CONFIRMED | terrain.fxh:1125-1131 `lerp(0.5, |n|, 4)` = 4c-1.5, `AbsPow(w, 16*a)` | none |
| Shaders/Terrain.hlsl:422-423 | snow gloss `0.75`, ice `0.8` | CONFIRMED | functions_terrain.fxh:675-676 GetArcticTerrainGloss | none |
| Shaders/Terrain.hlsl:912 | `+0.2` normal error | CONFIRMED | terrain.fxh:874 | none |
| Shaders/Terrain.hlsl:1051 | `/256` | CONFIRMED | terrain.fxh:916 `TERRAIN_BAKED_TEX_SIZE / 256.0`; the viewer reads the size from the bound bake array width | none |
| Shaders/Terrain.hlsl:1072 | `*1.5` trace size | CONFIRMED | terrain.fxh:971 | none |
| Shaders/Terrain.hlsl:1189-1200 | `0.05`, `0.25`, `0.35`, `0.65` | CONFIRMED | terrain.fxh:1439,1452,1454 | none |
| Shaders/Terrain.hlsl:379-391,1219-1235 | `0.01`, `1e-8`, `/8`, `0.0001`, F0 `0.04` | UNVERIFIED | cites functions_pbr_lighting.fxh:401-461 (not extracted in this pass) | none |
| Shaders/Terrain.hlsl:504-509 | 5-bit `&31`, `/31` | CONFIRMED (format constant) | functions_terrain_internal.fxh:62-68 (AGENTS.md example) | none |
| Shaders/Terrain.hlsl:647,761 | coverage `< 0.02` | CONFIRMED (cited) | terrain_baking.fx:107 | none |
| Terrain/HeightPageSynthesis.cs:107 | phases `0.75`/`0.25` | CONFIRMED (arithmetic) | half-texel 2x upsample geometry `x/2 - 0.25`, derived in the comment | none |
| Terrain/TerrainBuilder.HeightSources.cs:154 | `--bake-edge` accepted range `512..8192` | viewer rule (diagnostic CLI override) | gates a user override only, never resizes a shipped asset; the shipped value is printed beside it | none |
| Terrain/DecalMesh.cs:12 | `MaxCells = 255` | UNVERIFIED | no citation at the site | none; needs a source |
| Terrain/TintAtlas.cs:502-504 | neutral `128` | neutral identity | mid-grey tint = identity for a missing page | none |

## Props

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Rendering/Dx12Viewer.Props.cs:309 | `TerrainRepetition ?? 4` | CONFIRMED (effect default) | prop_terrain.fx:136-143 `cTerrainTexRepetition default = 4.0`; the loader counts each defaulted material | none |
| Rendering/Dx12Viewer.Props.cs:29 | shadow alpha ref `0.3` | CONFIRMED | prop_plant.fx:134-140 `default = 0.3` | none |
| Rendering/Dx12Viewer.Props.cs:35 | decal depth bias `0.1` | CONFIRMED | prop_decal.fx:108 | none |
| Rendering/Dx12Viewer.Props.cs:32 | align on water `2` | CONFIRMED | prop_decal.fx:98 | none |
| Rendering/Dx12Viewer.Props.cs:626 | `0.8` | CONFIRMED | decal_pbr.fx:226 `0.8 * cDepthBiasFactor` (factor 1 live, LIVE-READ-2026-11-06.md:177) | none |
| Rendering/Dx12Viewer.Props.cs:629 | `0.01` | CONFIRMED | model_decal.fx:57 | none |
| Rendering/Dx12Viewer.Props.cs:288,294 / ObjectConfig.cs:57 | SimplePBR alpha ref `0.3` | CONFIRMED | model_materials.fxh:39 `#define ALPHA_REF 0.3` | none |
| Rendering/Dx12Viewer.Props.cs:425 | `pow(x, 2.2)` | CONFIRMED | same sRGB rule as `0x141dab15d` | none |
| Shaders/Prop.hlsl:81-82 | `0.2`, `30` | CONFIRMED | functions_scattering.fxh:29,32 | none |
| ObjectConfig.cs:595-934 | `?? 0` / `?? 1` on Position/Rotation/Scale/flipbook | neutral identity | identity transform / no effect for an absent field | none |
| Rendering/Dx12Viewer.Props.cs:1046-1052 | `?? 0` glow / AO / SO | neutral identity | 0 = term off when the terrain is absent | none |

## Lighting / post / sky

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Environment/AmbientSettings.cs:928-944 | `PrefilteredCubeSelection` Sunrise `0.25`, Sundown `0.75`, `DipHalfWidth 1/13`, the time-based cube pair | INVENTED | the engine's factor is `1 - (saturate((cDayNight.y-0.25)*4) + saturate((cDayNight.z-0.5)*2))`, `141e67d70..141e67db3` + functions_pbr_lighting.fxh:33 (ANNO1800-14 §2.4); `1/13` is in no shader line | NOT removed: the engine's cube index mapping is not read, and with the captured day `cDayNight (1,0,1,0)` the engine formula gives 0, which does not agree with the shader's diagram comment, so the replacement cannot be determined. Coded `Log.Omission RO-CUBE-LERP` added in TerrainBuilder.Ambient.cs. Open work item |
| Environment/SkyAtmosphere.Packing.cs:13,16 | `(1, 0.9, 0.75)`, `max(.., 0.01)` | CONFIRMED | ANNO1800-14:513,519 (`0x141da337a`, `0x141da3391 MAXSS [0x14550d4bc]`) | none |
| Environment/SkyAtmosphere.Packing.cs:10, AmbientSettings.cs:181 | `2.2` | CONFIRMED | `0x14550da78` | none |
| Environment/SkyAtmosphere.cs:127,129 | `0.99639`, `283.624` | CONFIRMED (live read + emulation) | AGENTS.md `emu 0x144999cf0 XMM0=0.085f` = 0.99639 | none |
| Environment/SkyAtmosphere.Document.cs:17 | `0.627451` (160/255) | CONFIRMED | shipped graph grey, moderate_global_03.xml:153-157, asserted by the parser | none |
| Environment/SkyAtmosphere.Loading.cs:210 | `cDayNight (1,0,1,0)` | CONFIRMED (capture-only) | captured day frames 26268 and 100367 bind it (cited at the site) | none |
| Environment/EyeAdaptationSettings.cs:40-61 | `0.5`, `0.9`, `1`, `2.1`, `1`, `0.8`, `4` | CONFIRMED (cited exe) | `[engine+0x340..0x358]` immediates cited at each property | none |
| Passes/EyeAdaptationPass.cs:83,236 | luma `(0.299,0.587,0.114)`, `0.18` | UNVERIFIED | in-string shader port; no shipped line re-checked in this pass | none |
| Passes/ShadowPass.cs:58-88 | `1`, `800`, `10`, `0.0004`, `500`, `1.1` | CONFIRMED | shadow.fx:433,449-450; functions_shadow.fxh:12,23,312 | none |
| Passes/PropFadeState.cs:16-22 | `800` ms, `600`, `0.6` | CONFIRMED (cited exe) | `141d830e5 mov eax,0x320`, `141d8301a imul 0x258`, `0x14550d74c` | none |
| Shaders/Post.hlsl:102,128,146-151 | `256`, `/4`, bloom weights `0.08/0.02/0.005`, offsets 3/5/7 | CONFIRMED | posteffect_aa_bloom.fx:151,194,255-260 | none |

## Camera

| file:line | literal | verdict | evidence | action |
|---|---|---|---|---|
| Window/Camera.cs:26 | `PitchLimit 1.5533` | viewer rule | pre-preset limit; replaced by camera.xml MinPitch/MaxPitch when the preset resolves | none |
| Window/Camera.cs:27-29 | orbit `0.008`, zoom `0.88`, damping `14` | viewer rule (input) | mouse/keyboard feel, not a game value | none |
| Window/Camera.cs:38-42 | Start pitch/distance/FOV/radius | viewer rule | pre-preset state; camera.xml default preset replaces them, an unresolved camera.xml prints RenderOmission (ViewerApp) | none |
| Window/Camera.cs:140,160,226,317 | near plane `0.02/0.01/0.05`, `0.25`, `0.05`, `0.2` | viewer rule (unsourced) | already listed in ANNO1800-25-VIEWER-LITERALS-AUDIT.md:924; derived from the scene radius and distance, not a shipped value | none; still not derived from the frame or device |
