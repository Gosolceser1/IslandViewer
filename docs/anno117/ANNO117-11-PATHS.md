# Anno 117 — the path table

Game: 117        Topic: data
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
`GamePathTable` is how the viewer turns a content-relative name into an archive path. Every slot
below is a value the 117 install actually ships, found with
`python -I tools\FileDbDiff\filedb_path_lookup.py --profile 117 --grep <prefix>` over all 452,477
index records. Nothing here is inferred from 1800.

## Mapping

| `GamePathTable` slot | Anno 1800 | Anno 117 (content-relative) | 117 archive path |
|---|---|---|---|
| `DataFolder` | `data` | `data` | — |
| `SharedFolder` | — | **`shared`** (46,110 records) | — |
| `BaseContentFolder` | — | **`base`** | — |
| `AssetsFile` | `config/export/main/asset/assets.xml` | `config/export/assets.xml` | `data/base/config/export/assets.xml` |
| `AssetTemplatesFile` | `config/export/main/asset/templates.xml` | `config/export/templates.xml` | `data/base/config/export/templates.xml` |
| `AssetPropertiesFile` | `config/export/main/asset/properties.xml` | `config/export/properties.xml` | `data/base/config/export/properties.xml` |
| `EngineConfigFolder` | `config/engine` | `config/engine` | `data/base/config/engine` |
| `MaterialSetsFolder` | `config/engine/material_sets` | **`graphics/library/environment/material_sets`** (18 files, a *graphics* archive) | `data/base/graphics/library/environment/material_sets` |
| `AmbientLocalFolder` | `config/engine/ambientsettings/local` | **`config/engine/ambientsettings`** (flat; no `local/`) | `data/base/config/engine/ambientsettings` |
| `AmbientGlobalFolder` | `config/engine/ambientsettings/global` | **null** — `--grep .../global` returns 0 | — |
| `EngineSettingsFile` | `config/engine/enginesettings/default.xml` | `config/engine/enginesettings/default.xml` | same |
| `EngineGlobalsFile` | null | **null** | — |
| `PropSetsFile` | `config/engine/prop_sets/prop_sets.xml` | **`config/engine/prop_sets.xml`** | `data/base/config/engine/prop_sets.xml` |
| `CameraFile` | `config/game/camera.xml` | `config/game/camera.xml` | same |
| `GraphicsFolder` | `graphics` | `graphics` | — |
| `TerrainMaterialsFolder` | `graphics/landscape/terrain` | **UNKNOWN** — see below | — |
| `SkyCubeFolder` | `graphics/effects/sky` | **`graphics/library/ambient/sky`** | `data/base/graphics/library/ambient/sky` |
| `ColorGradingFolder` | `graphics/effects/color_grading` | **`graphics/library/ambient/color_grading`** | `data/base/graphics/library/ambient/color_grading` |
| `EngineTextures.water foam` | `data/graphics/effects/water/foam01.psd` | **`data/base/graphics/engine/water/foam01_0.dds`** | |
| `EngineTextures.noise 3/16` | `data/graphics/effects/noise/noise_tex_3_16.png` | **`data/base/graphics/engine/noise/noise_tex_3_16_0.dds`** | |
| `EngineTextures.noise01` | `data/graphics/effects/noise/noise01.png` | **`data/base/graphics/engine/noise/noise01_0.dds`** | |
| `EngineTextures.noise 3d` | `data/graphics/effects/noise/noise_3d.dds` | **`data/base/graphics/engine/noise/noise_3d.dds`** | |
| `ModdedIslandPoolFolder` | `sessions/islands/pool/modded` | **null** — no 117 mod packaging is established | — |
| `PostEffectsFile` | `config/engine/posteffects/post/default.pfx` | **`config/engine/posteffects/default.pfx`** | `data/base/config/engine/posteffects/default.pfx` |

Note the shape change: 117 has a real `shared/` root and puts every content folder under `base/`,
while the engine, water, noise, sky and colour-grading assets moved from `graphics/effects/...` to
`graphics/engine/...` and `graphics/library/...`.

## What is still missing

| slot | why it matters | what would settle it |
|---|---|---|
| `TerrainMaterialsFolder` | a required, non-null slot; `graphics/landscape/terrain`, `graphics/library/terrain` and `graphics/engine/terrain` all return **0** records | find which 117 folder the terrain material set references, or read `MaterialSetFileName` from an island's `rd3d.data` and follow it |
| `AmbientGlobalFolder` | optional (1800 uses it for the global ambient graph); 117 has none | nothing — 117 replaced the graph schema with a physical atmosphere ([05-CONFIG.md](ANNO117-05-CONFIG.md) §5) |
| `EngineGlobalsFile` | optional | — |
| `ModdedIslandPoolFolder` | only needed for mod export | the 117 mod packaging, which is not established |

## Why Phase B is not implemented yet

`GamePathTable` takes `TerrainMaterialsFolder` as a required `string`. There is no proven 117 value,
and typing one "because the viewer needs a path" is exactly the failure the standards forbid. The
profile can be added as soon as that slot is resolved — everything else in the table is measured and
ready.

Until then the honest state is unchanged: `GameInstall.Detect` refuses a 117 install, and the index
itself reads (see [READER-PLAN.md](ANNO117-33-READER-PLAN.md)).
