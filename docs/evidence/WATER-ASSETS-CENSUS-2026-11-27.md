# Every water asset in the installation — census

Game: Anno 1800. Date: 2026-11-27. Source of every row: the archive index
(`%TEMP%\phx\maindata-all.txt`, 442,067 paths), filtered by **whole path tokens**, then split so that
river-variant *island* assets are not counted as water assets. Full list:
[WATER-ASSETS-CENSUS-2026-11-27.tsv](../anno1800/readers/data/WATER-ASSETS-CENSUS-2026-11-27.tsv) (1,519 rows).

## Method, and the three traps it had to avoid

| trap | what it did | fix |
|---|---|---|
| substring `river` | matched **`driver`** — 19,609 railway textures counted as water | match whole tokens only |
| substring `rain` | matched **`terrain`** — 14,712 `.ctt` pages counted as water | removed `rain` from the stems |
| path segment `_river_NN/` | the river **variant of the whole island** (its terrain LOD ladder, textures, props) | split out as its own bucket, never counted as a water map |

## Totals

| family | files | note |
|---|---|---|
| water **shaders** (`.fx` + `.fxh`) | **13** | 10 effects + 3 includes |
| compiled **variants** of those 10 effects | **3,264** | `.fxo` in `data/shaders/cache`, resolved per effect |
| water **textures** (`.dds`/`.png`) | **1,292** | plus 19,540 river-variant island textures, separated |
| water **effects** (`.rdp`/`.cfg`/`.fc`) | **193** | particles, decals, ornamental water planes/pipes |
| water **geometry** (`.tmc`/`.rdm`/`.ifo`/`.brp`/`.prp`/`.bfg`) | **763** | plus 6,852 river-variant island meshes, separated |
| water **config** (`.xml`/`.txt`/`.py`) | **21** | ambient `<Water>` blocks, `underwater.xml`, flow scripts |

## Shaders — 10 effects, 3,264 compiled variants, 49 techniques

`--fxo-family` per effect; variants are DX11/DX12 × quality × MSAA combinations.

| effect | variants | techniques |
|---|---|---|
| `water_ocean.fx` | **192** | 12 — `FftCS1`, `FftCS2`, `InitWaveHeightMap`, `OceanFFTWrapUp`, `OceanGradients`, `OceanGradients2`, `OceanWaveHeightsBlur_1`, `OceanWaveHeightsBlur_2`, `OceanWaveHeightsDownsample`, `UpdateWaveSpectrumCS`, `WaterFFT_TriList`, `WaterFFT_TriStrip` |
| `water_inland_water.fx` | 96 | 6 — `LakeDefault`, `RiverDefault`, `RiverFlowDebug`, `ScreenSpaceReflectTriList`, `ScreenSpaceReflectTriStrip`, `SwampDefault` |
| `water_effects.fx` | 96 | 4 — `WaterEffectsRender`, `WaterEffectsRender1`, `WaterEffectsRender2`, `WaterEffectsUpdate` |
| `water_cluster_flow.fx` | 96 | 3 — `ClusterFlow`, `Dilate`, `ExpandFlow` |
| `water_physical_waves.fx` | 96 | 1 — `tPhysicalWavesSimulation` |
| `water_reflection.fx` | 96 | 1 — `tWaterReflection` |
| `underwater.fx` | 96 | 1 — `Underwater` |
| `underwater_builder.fx` | 96 | 7 — `UnderwaterInit`, `UnderwaterDilate`, `UnderwaterBlur`, `UnderwaterCopy`, `UnderwaterExtractObjects`, `UnderwaterIntegrateHeightMap`, `UnderwaterSplatHeightMaps` |
| `model_water.fx` | **2,304** | 7 — `Default`, `ModelMipMapVisualization`, `ModelNormalsDepth`, `ModelObj2Shadow`, `Reflection`, `ScreenSpaceReflect`, `SSRDepth` |
| `model_planet_water.fx` | 96 | 7 — same set as `model_water.fx` |

Includes: `constants_water.fxh`, `constants_inland_water.fxh`, `functions_water.fxh`.

**The ocean's missing chain now has an exact name list.** The 12 `water_ocean.fx` techniques are the
whole pipeline the viewer skips: `InitWaveHeightMap` → `UpdateWaveSpectrumCS`/`FftCS1`/`FftCS2` →
`OceanWaveHeightsDownsample` → `OceanWaveHeightsBlur_1`/`Blur_2` → `OceanGradients`/`OceanGradients2`
→ `OceanFFTWrapUp` → `WaterFFT_TriList`/`WaterFFT_TriStrip`. That is the `cWaveHeightsFFT` chain of
§20.3, not a single missing shader.

## Textures — 1,292 water-named files

Counted by the token that appears in the file's **own name**:

| role token | files |
|---|---|
| `coastal` | 318 |
| `water` | 286 |
| `coast` | 196 |
| `underwater` | 175 |
| `flow` | 80 |
| `wave` | 54 |
| `lake` | 45 |
| `duckweed` | 30 |
| `foam` | 29 |
| `waterfall` | 24 |
| `splash` | 14 |
| `bubble` | 12 |
| `refraction` | 10 |
| `waves`, `ocean`, `reflection`, `ripple` | 5, 4, 4, 4 |
| `caustics`, `spray` | 1, 1 |

Separated out: **19,540** textures under `_river_NN/` — the river-variant island's own texture set,
not water maps.

## Effects — 193 water-named files

| directory | files |
|---|---|
| `data/graphics/effects/particles/water/` | 38 |
| `data/dlc01/graphics/effects/particles/` | 24 |
| `data/cdlc08/graphics/buildings/ornamental/` | 18 |
| `data/dlc06/graphics/landscape/terrain/` | 10 |
| `data/graphics/landscape/terrain/decals/` | 10 |
| `data/dlc06/graphics/effects/street/` | 8 |
| others (buildings, ornaments, production) | 85 |

Formats: `.rdp` particle systems, `.cfg` object configs, `.fc` feedback documents.

## Animations — three mechanisms, all shader-driven except the particles

1. **Particle systems** — 68 `.rdp` files, of which the water ones are splashes, sprays and
   waterfall/stream effects (the `waterfall` token appears in 24 texture paths and the waterfall
   placements were counted earlier: 4,765 on 100 islands).
2. **FFT wave simulation** — `water_ocean.fx` techniques above plus `water_physical_waves.fx`
   `tPhysicalWavesSimulation`; animation state is `cWaveTime`/`cTimer` and the `cSrcOmega`/`cDstOmega`
   spectra, not keyframed data.
3. **Flow animation** — `water_cluster_flow.fx` `ClusterFlow`/`Dilate`/`ExpandFlow` maintain the flow
   map the river and ocean shaders scroll.

There is **no keyframed water animation data** (no `.anim`-style asset in any water path): everything
moves from time-driven shader math over the shipped grids.

## Geometry — 763 water-named files

Props and decals (`.rdm` 556 in the token pass, `.ifo`, `.brp`, `.prp`, `.bfg`), separated from the
**6,852** river-variant island terrain meshes, which are the island's own LOD ladder and not water.

## Config — 21 files

`data/config/engine/underwater/underwater.xml` (splat heightmaps, see §20.2), ambient documents with
`<Water>` blocks, and the flow scripts (`data/script/flow/…`).

## What this settles for the viewer

- The ocean's gap is **12 named techniques in one effect**, not an unknown shader.
- Inland water already runs the shipped `RiverDefault`/`LakeDefault` techniques (2 of its 6).
- Underwater is 7 techniques, already specified in §20.5.
- Nothing in the water domain is shipped as animation data: every motion is shader-time over grids,
  which is why the grids (`WaterInfos`, `WaterFlow`, `World Water`, `RiverGrid`) matter so much.
