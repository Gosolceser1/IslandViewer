# Every known rendering gap — measured inventory, 2026-11-10

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

**Source of truth:** the viewer's own omission records, not a wish list. Run `55d2d26b`
(`moderate_l_01`, 960x540, 2026-11-10 18:23) reports **68 omissions, 3 not-found, 1 clamp** across
11 subsystems, and every line carries a code. This document collects them per subsystem, adds the
shipped source that defines the missing behaviour, and states what actually blocks it: **data not
shipped / binary not proven / not implemented**.

Per-island numbers vary (a `768` island has more pages, an island without a river has no `RO-WATER`
spline line). The **codes** are the stable set; `Log.Codes.cs` is the vocabulary.

## 0. What is *not* a gap (do not "fix" these)

| item | why it is correct |
|---|---|
| no SSAO on foliage | `DISABLE_SSAO_SAMPLING` (`prop_plant.fx:24`): *"we don't want SSAO in foliage area (makes the triangular mesh too visible)"* |
| no env-map reflection on plants | `BRDF_DISABLE_ENVMAP_REFLECTION` (`prop_plant.fx:21`): *"Problematic on plants"* |
| no specular on zero gloss | `BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` (`prop_plant.fx:22`) |
| no slush | `BlendTerrainSlush` has **no caller** in any shipped shader (`functions_terrain.fxh:488`), `ENABLE_TUNDRA_SHADING` is never defined |
| no foliage normal flip | `psPlant` takes `isFrontFace` and never uses it (`prop_plant.fx:549`) |

## 1. Terrain — 7 lines

| code | gap | shipped source | blocker |
|---|---|---|---|
| `RO-CLIFF` ×2 | cliff normal blend into the **baked tangent-space** normal (material normals + height-gradient bump together) | `terrain.fxh:1090-1187`; dual-planar block unconditional at `terrain.fxh:63` | **not implemented** — viewer blends the cliff into the world normal |
| `RO-TERRAIN` ×2 | `cfg` **Terrain decal** shading uses the shared prop path instead of `psPbrDefault` + parallax + wetness + tint + detail scatter | `prop_terrain.fx:383-624` | not implemented |
| `RO-TERRAIN` ×2 | terrain **bake** is RGBA8 ×2 (310 MiB, 3 levels) instead of BC1/BC4 ×4 (48 MiB); height+gloss at 512² instead of 256² | `terrain_baking.fx`, `terrain_compress.fx` | compression format unproven |
| `RO-TERRAIN-NORMALS` ×2 | 384 declared height cells not shipped; `csComputeNormalMap` kernel runs on CPU, not GPU into BC5 | `terrain_compress.fx:297-304` | data missing + not implemented |
| `RO-TERRAIN-COVERAGE` ×1 | 3,632 node tiles without selected mesh-chunk bounds (all at/below sea level — expected for shoreline) | node chunk bounds | benign, but unverified |
| *(missing)* | **parallax occlusion**, 3 fixed steps | `terrain.fxh:918-936` | **implemented 2026-11-10** in the baked-slice branch (see §9); inert where no bake slice is drawn |
| *(missing)* | **height self-shadow**, 6 fixed steps | `terrain.fxh:943-978` | **implemented 2026-11-10** in the baked-slice branch; 3.7 % of the frame changed |
| *(missing)* | **cavity AO**, 4-tap emboss of the node normal page | `terrain.fxh:1462-1491` | **implemented 2026-11-10**; 5.3 % of the frame changed, every change darker |
| *(missing)* | **wetness / shoreline** | `terrain.fxh:1421-1460` | **implemented 2026-11-14** (`colony01_l_06_river_01`: 4.11 % of the frame changed, 100 % of it within 4 px of a water pixel — see §9). Route: the terrain SRV table gained a **t25 range at heap slot 162**, the water pass's own `cWaterInfoMap` descriptor — a new *range* inside the existing table parameter costs **no root dword** (the signature stays at 64/64), and `DESCRIPTORS_VOLATILE` covers `--no-water`, where the slot is never written. The footprint/coord/clock travel in the **`cbScattering` tail, dwords 55..60** (a root CBV, so its size is free; the same tail already carries the shadow block 28..47 and `cTrnRenderParams` 52..54). **Mechanism (read 2026-11-13, this is the "rivers wet the terrain" effect):** `terrain.fxh:1426` `waterInfos = GetWaterInfos(nonMirroredPosWS)` → `functions_water.fxh:45-52` samples `cWaterInfoMap` at `posWS.xz * cWaterInfoCoord`, channels = **r depth/waveridge, g coast waves, b beach-vs-cliff, a static foam**. Then `seaLevel = y + 0.05 - fftDisp*0.25`; `maskHigh1 = AbsPow(1-saturate(seaLevel*3), 0.5)` dies by **y ≈ +0.33 m**, so the band is only the first ~33 cm above the water surface; `beachWaveFac = AbsPow(saturate((1-waterInfos.b) + maskHigh1² + (sin(cTimer.x*0.5)+1)*0.5), 2)` (cliff coasts wet, sandy beaches suppressed); `albedo = lerp(albedo, albedo*0.35, coastMask1)`, `gloss = lerp(gloss, 0.65, coastMask2)`. It applies to **any** water surface at that height, rivers included — which is why Enbesa riverbanks look wet in game. `Shaders/Terrain.hlsl` now runs this block between the tint and the cavity, exactly the shipped order. **Remaining omission:** the `SHADER_QUALITY >= 2` wave-streak displacement (`:1435` `GetFFTWaveHeight` on `cSmallWaveDisplacementMapXZ/_Y`, `cUVScale`, `cWaveTime`) — those are the water pass's t41/t42 and constants, so `displacement = 0` and the term is reported as `RO-TERRAIN` |
| *(missing)* | `ApplyUndiscovered` veil | `terrain.fxh:1586` | not implemented (only matters for unexplored islands) |

## 2. Materials — 3 lines

| code | gap | shipped source |
|---|---|---|
| `RO-ALPHAREF` | 5 `.cfg` materials author a `cAlphaRef` other than the SimplePBR hardcoded 0.3 | `model_materials.fxh:39` |
| `RO-DIFFUSE-ENABLED` | `DIFFUSE_ENABLED` absent → 1 assumed; **no engine default recovered** | — |
| `RO-MATERIAL` | every material `<ObjectFileName>` is a `.prp`, not a terrain variant document | — |
| `RO-METALLIC-AO` / `RO-GLOSS-GLOW` | metallic/AO/gloss/glow tails | `03_psProp.asm:361-386,495-545` |

## 3. Props and placement — 25 lines, 10 codes

| code | gap | shipped source | blocker |
|---|---|---|---|
| `RO-PROP` ×7 | packed **normal decode** divisor (255 vs 127) inferred from statistics | — | **binary unknown** |
| `RO-PROP` | `.prp` cutout alpha vs SimplePBR's fixed 0.3 | `model_materials.fxh:39` | not implemented |
| `RO-PROP` | `.prp` `<Colors>` (3 authored colours/bush) never consumed | — | not implemented |
| `RO-CLOTH` ×3 | cloth drawn at rest shape; simulation + cloth shader absent | `cloth.fx` | not implemented |
| `RO-PROP-TERRAIN-HEIGHT` ×2 | `positionY_OS` producer unrecovered (colour **and** shadow VS) | `prop_simple_pbr.fx:142,279` | **binary unknown** |
| `RO-CUTOUT-VOLUME` | 47 `MODEL`s declare `CUT_OUT_WATER`/`CUT_OUT_TERRAIN`; not drawn (they are not surfaces) | — | by design, reported |
| `RO-FLOWERS` | 5 `flowers_*.prp` come from `prop_sets.xml` scatter, which is not run | `CPropSet::Load 0x141e03c50` | not implemented |
| `RO-PROP-SET` | vegetation set "Moderate" not scattered | same | not implemented |
| `RO-PLACEMENT` | `NIGHT_GLOW_ENABLED` / `cNightGlowMap` needs `cDayNight` + `cTimeOfDay.yzw` | `model_common.fxh:470-512` | **data unrecovered** |
| `RO-PLACEMENT-SHADING` | `Direction`→yaw axis/sign inferred; per-`MODEL` parallax/self-shadow/wind-ripple flags unread | — | **inferred** |
| `RO-SKINNED` | 5 meshes carry skin payload, drawn in bind pose; no skeleton evaluation | — | not implemented |
| `RO-NONDRAWABLE` ×7 | `LIGHT` configs with no mesh (electric/street/ship lamps) | — | by design |
| `RO-AUDIO` | audio-only placements | — | by design |
| `RO-LSAO-VOLUME` | probe volume sums only `.brp` ProbeGrids; `[r15+0x28]` column height NOT FOUND; placement rotation for the directional turn INFERRED | `functions_lighting_base.fxh:720-770` | **partly unknown** |
| `RO-SHIPPED-PLANT` | **wind constants not read (no sway)**, cloud shadows + undiscovered mask neutral | `prop_plant.fx:37-38`, `functions.fxh:728-762` | not implemented |
| `RO-SHIPPED-CLUSTERS` | clustered-shading buffer empty → **point/spot lights do not reach plants or terrain** | `GetClusterLights` | not implemented |
| `RO-START-INVISIBLE` | placements with start-invisible flag | — | by design |
| `RO-PARTICLES` | particles/effects (incl. waterfalls) | `.rdp` streams | not implemented |

**Closed on 2026-11-10:** `cBoostTerrainTinting` and `sunLitSpot` were missing terms, not omissions,
and are now implemented (see §9).

## 4. Water — 7 lines, 1 code

| gap | shipped source | blocker |
|---|---|---|
| `cWaterQuality` and `nightFactor` unrecovered → neutral 1 | `constants.fxh:205`, `water_ocean.fx:245` | **binary unknown** |
| no caustics (wave gradient maps unbound) | `functions_water.fxh:104-167`, `water_ocean.fx:513` | not implemented |
| `cUVScale`/`cUVOffset` per-patch formula unrecovered; `cDisplacementScale`, `cWaveTime` unrecovered | `constants_water.fxh:37,40` | **binary unknown** |
| **river / lake / coastline splines not drawn** — measured **3,125 paths / 29,150 knots, 0 malformed, on 301 bundles** | `BezierPath` + `IslandWater.ReadSplines` | not implemented (tessellator exists as `BezierPath`) |
| waterfalls are effect objects, no particle pass | `waterfall_01.cfg` + `.rdp` | not implemented |

## 5. Shadows — 6 lines, 1 code

| gap | shipped source | blocker |
|---|---|---|
| shadow map format not proven (D24S8 vs D32FS8) | `ENGINE-SHADOW-PASS.md §2.3` | **unproven** |
| 1 of 1–4 screen-space partitions; no split + dithered overlap | `ENGINE-SHADOWS.md §8.2` | not implemented |
| projection fitted to drawn AABB, not `csReduceLightBounds` visible-pixel AABB | `shadow.fx:246-390` | not implemented |

## 6. Sky, atmosphere, light — 7 lines, 2 codes

| gap | shipped source | blocker |
|---|---|---|
| `cScatteringFactor` producer not located | `cbScattering+0x60` | **binary unknown** |
| lighting reads `cLgtDirectionUncapped` where the engine reads the clamped `cLgtDirection` | `functions_lighting_base.fxh:1006` | not implemented |
| `cScatteringIntensity`, `Start`/`Factor` inputs untraced | `FUN_141da2ef0` | **binary unknown** |
| sky sphere tessellation not recovered (48×24 UV sphere) | — | **binary unknown** |
| cloud box: `<CloudBoxDensePath>` empty in all 82 ambient documents | — | **data missing** |
| no sky reflection on water | `water_ocean.fx:366-400` | not implemented |

## 7. Post effects — 4 lines, 1 code

| gap | blocker |
|---|---|
| eye-adaptation gate byte `[CPostEffectManager+0x330]` has exactly one store in the image (the constructor's 0) | **binary unproven** |
| `g_ColorInput` DXGI format UNKNOWN → scene target is R16G16B16A16_FLOAT (neutral HDR) | **binary unknown** |
| `cFilmicToneMapEnabled` byte `[0x1462bc6e8+0x141]` value unrecovered | **binary unknown** |
| `CLAMP-exposure`: exposure pinned at its min bound (1) | tied to the above |

## 8. Camera — 3 lines, 1 code

| gap | blocker |
|---|---|
| pitch sign (`-Pitch` stored, XML read as positive) | **inferred** |
| no yaw in `camera.xml`, no live game state → neutral azimuth | **data missing** |
| `MinFromHeight 5.0` / `MinTerrainDistance 2.0` terrain constraint path not recovered | **binary unknown** |

## 9. Closed this session (for completeness)

| term | shipped source | state |
|---|---|---|
| `cBoostTerrainTinting` — 4× contrast filter on the tree tint, default true | `prop_plant.fx:218-224`, `:478-484` | **implemented**, 0 warnings, render diff localised to vegetation |
| `sunLitSpot` — `pow(N·L,8)·0.4` in object space, applied to albedo | `prop_plant.fx:516-528`, `:611` | **implemented**, 5.6 % of sampled pixels changed, terrain untouched |
| **terrain parallax occlusion** — 3 fixed steps, `PARALLAX_MAP_INTENSITY · texelSize · chunkSizeFactor` | `terrain.fxh:918-936`, `:895` | **implemented** in the baked-slice branch; `cTrnRenderParams.y` (measured 7) now reaches the shader via `cbScattering` dwords 52..54; 3.0 % of the frame changed |
| **`cTrnRenderParams.y/.z/.w`** plumbing — parallax intensity, self-shadow intensity, self-shadow length | `constants_terrain.fxh:24`, `terrain.fxh:894-897` | **done**; all three are consumed |
| **terrain height self-shadow** — 6 fixed steps, `SELF_SHADOW_HEIGHT 0.5`, `SELF_SHADOW_LENGTH · texSizeFactor · chunkSizeFactor`, traced along `VtxToLgtTS` | `terrain.fxh:943-978` | **implemented** in the same branch as parallax; 3.7 % of the frame changed, `result **ok**` |
| **terrain cavity AO** — 4 taps one texel either side of the node normal page, `cavX = saturate(4(nX1.x-nX0.x)+1)`, `cavZ` likewise, `albedo *= lerp(1, cavX*cavZ, 0.35)` | `terrain.fxh:1462-1491` | **implemented**; 5.3 % of the frame changed and **every** changed sample darker, `result **ok**` |
| **terrain shoreline wetness** — `GetWaterInfos` → `seaLevel = y + 0.05`, `maskLow/maskHigh` pair that dies by **y ≈ +0.33 m**, `beachWaveFac` from `waterInfos.b`, `albedo = lerp(albedo, albedo*0.35, coastMask1)`, `gloss = lerp(gloss, 0.65, coastMask2)` | `terrain.fxh:1421-1460`, `functions_water.fxh:45-52` | **implemented 2026-11-14** between the tint and the cavity, exactly the shipped order. `colony01_l_06_river_01`, 480x270, `--scene-time 100 --no-props`: **5,321 px changed (4.11 % of the frame), 5,320 of them within 2 px of the water pass's own pixels (100 % within 4 px)**, 4,604 darker / 678 brighter (gloss), mean −2.59 / 255; `before` MD5 `1B4B061E7F41B873C1B9FB3E6C071E8B`, `after` `86F307787D677EB94F31053D7E5B5803` (`ISLAND_SHIPPED_DIAG=nowetness` is the A/B switch). Root signature unchanged at 64/64; debug layer run shows the **same** 35 × `d3d12:538` as the wetness-off frame (pre-existing, not this term) |

Two defects of mine, caught by the frame gate rather than by the build: a `U+2014` em dash in a
shader comment (DXC rejects non-ASCII, the viewer silently fell back to the **software** rasterizer —
`result **software-fallback**` in `report.md`), and `_scattering` sized 52 floats while the new
writes touched 52..54. Both fixed; the lesson is that a PNG is not proof — the run's `result` field is.

## 10. Still open on the vegetation path

| item | blocker |
|---|---|
| LSAO sampling in the prop pass | prop root signature is at the **64/64 DWORD limit**; needs two tables merged before `t16` can be added |
| `ComputeWind` sway | wind clock + `cAccumulatedWind` binding; no per-frame wind in the prop constants |
| per-vertex lighting (`BRDF_ENABLE_PER_VERTEX_LIGHTING`) | needs the per-vertex outputs (`PbrLightingPerVertex`) |
| A2C instead of `clip()` | 117 disabled A2C **for trees** over flicker — needs its own measurement first |

## 11. Ranking by visual impact per unit of work

1. **Terrain parallax + self-shadow** — the creases and depth in every rock face (§1). Inputs already bound.
2. **River/lake/coastline splines** — 3,125 paths; the water edge in every screenshot (§4). `BezierPath` already written.
3. **LSAO on plants** — volume already built and uploaded, never sampled (§10).
4. **Point/spot lights** (`RO-SHIPPED-CLUSTERS`) — night scenes and lamps are unlit today (§3).
5. **Wind on vegetation** (§3, §10).
6. **Cascaded shadows + correct partition** (§5).
7. **Post tail** (exposure/eye adaptation/filmic) — gates every frame's contrast (§7).

## 12. How to re-measure

```
IslandViewer <game> <island> --screenshot <png> --size 960x540
%LOCALAPPDATA%\IslandEditor\log\runs\<session>\report.md     # sections 1 and 4 are this document
```
The population gate diffs the **codes**, so a new gap appears as a new code and fails the gate;
a closed gap disappears from the list without any prose being edited.
