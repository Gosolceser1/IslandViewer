# Shader corpus — every shipped `.fx` and `.fxh`, both games

Game: tool        Topic: shaders
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

Extracted 2026-11-10 from `<game>\maindata` with `tools/annore/extract_shaders.py`. This is the
formula half of the visual pipeline; the values half (constant producers) and the input half (island
data, textures, probe volumes) are covered elsewhere.

## 0. Verified inventory

| game | `.fx` | `.fxh` | total | listed bytes | **on disk** | technique blocks |
|---|---:|---:|---:|---:|---:|---:|
| Anno 1800 | 89 | 67 | **156** | 2,284,401 | **2,284,401** | 347 |
| Anno 117 | 119 | 154 | **273** | 4,502,731 | **4,502,731** | 566 |
| | | | **429** | 6,787,132 | **6,787,132** | 913 |

Every file's on-disk size equals its listing entry, so none is truncated. The 1800 total also matches
`docs/anno1800/engine/SHADER-SOURCE-MAP.md` §0 exactly (156 files, 2,284,401 B), which is an
independent confirmation of both the extraction and that document.

## 1. Layout

```
reference/shaders/<game>/data/shaders/fx/<name>.fx
reference/shaders/<game>/data/shaders/include/<name>.fxh
```

Archive paths are preserved, so a citation like `include/terrain.fxh:918` now resolves to a local
file instead of a `%TEMP%` copy that vanishes between sessions.

Regenerate / verify:

```
python tools/annore/extract_shaders.py --verify   # counts + bytes only
python tools/annore/extract_shaders.py            # extract what is missing
```

## 2. The two games are not the same renderer

This is the single most important fact in this corpus, and it changes what "port the game's look"
can mean:

| | Anno 1800 | Anno 117 |
|---|---|---|
| terrain shading | **forward**, one `psTerrain` (`include/terrain.fxh:839`) | **deferred**: `psTerrainDeferred` (`:2017`), `psTerrainDeferredPreZ` (`:2042`), `psTerrainForward` (`:2050`), `psTerrainForwardPreZ` (`:2091`) |
| material model | per-effect shaders, `psPlant`/`psProp`/`psWaterFFT` | `gbuffer.fxh` + `model_pbr.fxh` + `model_footer.fxh`, material parameters via `MaterialRef` |
| vegetation | `fx/prop_plant.fx` (929 lines, self-contained) | `fx/model_plant.fx` (40-line wrapper) + `include/functions_vegetation.fxh` + `model_pbr.fxh` |
| terrain extras | `terrain_baking.fx`, `terrain_compress.fx` | adds `functions_raytrace_terrain.fxh`, `functions_raytrace_model.fxh`, `terrain_britannia.fx`, `terrain_dawn.fx` |
| models | `prop_*.fx` families | `model_*.fx` families incl. `model_vat2`, `model_vat3`, `model_glass`, `model_skin`, `model_hair`, `model_foliage`-style wrappers |

Consequence: the viewer (a forward renderer derived from 1800) **cannot** take a 117 pixel shader
verbatim. A 117 feature must be re-expressed in the forward pipeline, or the pipeline must become
deferred. That is a roadmap decision, not a port.

## 3. Entry points the engine actually binds (1800)

From `SHADER-SOURCE-MAP.md` §0.1, kept here so a reader does not have to hold two documents:

| viewer function | shipped entry | file:line |
|---|---|---|
| `PSMain` (terrain) | `psTerrain` | `include/terrain.fxh:839`; `fx/terrain.fx` is a 51-line wrapper |
| plant | `psPlant` | `fx/prop_plant.fx:547` |
| SimplePBR prop | `psPbrDefault` → `psBaseDiffuse` | `fx/prop_simple_pbr.fx:180` → `include/functions_pbr.fxh:144` → `include/model_common.fxh:316` |
| Terrain-family prop | `psProp` | `fx/prop_terrain.fx:383` |
| water | `psWaterFFT` | `fx/water_ocean.fx:230` |
| tone map | `ToneMappingLite` | `fx/posteffect_aa_bloom.fx:41`, live branch `:405-501` |
| colour grade | `psColorGrade` | `fx/posteffect_colorgrade.fx:38` |
| sky | `psSkyBox` / `psSkyCubeMap` | `fx/sky.fx:216` / `:97` |
| shadow sampling | `SampleShadowMap` → … → `SampleShadowmap` | `include/functions_lighting_base.fxh:974` → `include/functions_shadow.fxh:189,196,328,36` |

## 4. Port coverage

| subsystem | 1800 source present | viewer state |
|---|---|---|
| terrain surface | `terrain.fxh` | forward port: page normal, baked slices, bump, cliff normal, grit, tint, **parallax, self-shadow, cavity**; missing wetness |
| terrain bake | `terrain_baking.fx`, `terrain_compress.fx` | CPU bake, uncompressed RGBA8 |
| plant | `prop_plant.fx` | tint boost + sun-lit spot + edge fade; missing wind, per-vertex lighting, LSAO sample |
| props | `prop_simple_pbr.fx`, `prop_terrain.fx`, `model_common.fxh` | diffuse/normal/gloss/glow; missing per-vertex lighting, LSAO |
| water | `water_ocean.fx`, `functions_water.fxh` | hand port of the surface; **no FFT**, terrain-only planar reflection, no caustics |
| sky / atmosphere | `sky.fx`, `functions_scattering.fxh` | scattering + sky box; cloud box data empty |
| post | `posteffect_aa_bloom.fx`, `posteffect_colorgrade.fx` | bloom, tone map, LUT; no SMAA/CAS/FSR, eye-adaptation gate unrecovered |
| shadows | `shadow.fx`, `functions_shadow.fxh` | one partition, AABB-fitted |
| cloth / skin / VAT / glass / particles | exists in both games | **not implemented** (see `docs/audit/RENDER-GAPS-2026-11-10.md`) |

## 5. What this corpus cannot fix

Three classes stay blocked no matter how complete the sources are:

* **no producer for a value** — `cFilmicToneMapEnabled` (byte `[0x1462bc6e8+0x141]`), `cExposureBuffer[0]`,
  `cWaterQuality`, `cScatteringFactor`, `positionY_OS`;
* **no reader at all** — SMAA (`settings+0x64` has no reader in `.text`);
* **data not shipped** — 100 tint pages, 384 height cells, `<CloudBoxDensePath>` empty in all 82
  ambient documents, one prop texture.

That split — formula / value / input — is the honest definition of how far "100%" can go.
