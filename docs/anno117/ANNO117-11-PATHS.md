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
| `EngineTextures.perlin noise` (`cPerlinNoiseTex`) | `data/graphics/effects/noise/perlin_noise.dds` | **`data/base/graphics/engine/noise/perlin_noise_and_gradients.dds`** | 64x64, 7 mips, D3DFMT 113 (`A16B16G16R16F`), 43,816 B |
| `EngineTextures.water ripple bump` (`cWaterRippleBumpMap`) | `data/graphics/effects/environment/rainsplash2_bump.dds` | **`data/base/graphics/engine/environment/rainsplash2_bump.dds`** | 256x256x16 `DXT5` (BC3) volume, 1,048,704 B |
| `EngineTextures.small wave Y` (`cSmallWaveDisplacementMapY`) | `data/graphics/effects/water/waves_small_y.dds` | **`data/base/graphics/engine/water/waves_small_y.dds`** | 512x512x48 `BC6H_SF16`, 1 level, 12,583,060 B |
| `EngineTextures.small wave XZ` (`cSmallWaveDisplacementMapXZ`) | `data/graphics/effects/water/waves_small_xz.dds` | **NOT FOUND** | the 117 exe holds one `waves_small_y.dds` string and no `waves_small_xz` string; the index has no such record |

### The `_0.dds` name rule is 1800-only, and these rows are resolved paths

`EngineTextureName` (`src/IslandEditor.Core/Games/EngineTextureName.cs`) records that the
`<stem>_0.dds` fallback comes from `FUN_141ec11f0` and the `"%ls_%u.dds"` string `0x14520d238` in
**Anno1800.exe**; Anno117.exe holds no `_%u.dds` format string (its one `.dds` format is
`"%ls%d/%ls.dds"`), so the rule is not established for 117 and must not be applied there. The 117
profile therefore stores the **archive path that ships**, not the engine name, and the viewer reads it
directly (`EngineWaterTextures.ReadForGame`). The engine names the same files: each row above is a
UTF-16 string in `Anno117.exe`'s `.udata` at the VA in the evidence column below.

| engine texture | UTF-16 string VA in Anno117.exe | measured |
|---|---|---|
| `data/base/graphics/engine/noise/perlin_noise_and_gradients.dds` | `0x145595de0` | 2026-11-29 |
| `data/base/graphics/engine/water/waves_small_y.dds` | `0x145597ca0` | 2026-11-29 |
| `data/base/graphics/engine/water/foam01.psd` | `0x14559cfe0` | 2026-11-29 |
| `data/base/graphics/engine/environment/rainsplash2_bump.dds` | `0x14559d05c` | 2026-11-29 |
| `data/base/graphics/engine/noise/noise_3d.dds` | `0x145595e30` | recorded in `Dx12Viewer.Water.cs` |

The strings were scanned as UTF-16LE over the whole 396,163,064 B executable and mapped from file
offset to VA with the PE section table (`.rdata`/`.udata`); the matched names are the only occurrences
of each term (`waves_small`: 1 hit; `perlin_noise`: 1; `rainsplash2`: 1; `foam01`: 1).

### What the viewer binds from this table (measured 2026-11-29)

`EngineWaterTextures.ReadForGame` reads a profile row directly when it differs from 1800's engine name,
and otherwise applies the 1800 `<stem>_0.dds` rule. On `celtic_island_3rdparty_trader_01` (960x540) the
117 run now binds:

| input | bound file | format |
|---|---|---|
| `cPerlinNoiseTex` | `data/base/graphics/engine/noise/perlin_noise_and_gradients.dds` | 64x64 `R16G16B16A16_FLOAT`, 7 mips |
| `cNoiseTex2` | `data/base/graphics/engine/noise/noise01_0.dds` | 128x128 BC7, 1 mip |
| `cNoiseTex3D` | `data/base/graphics/engine/noise/noise_3d.dds` | 64x64x64 R8 |
| `cWaterRippleBumpMap` | `data/base/graphics/engine/environment/rainsplash2_bump.dds` | 256x256x16 BC3 |

**What is not bound, and why.** `cWaterFoamMap` keeps the 1800 name on purpose. The 117 file
(`engine/water/foam01_0.dds`, 2048x2048 BC7, 12 mips) is a foam **atlas** laid out for the 117 ocean
shader's UV convention; binding it to the viewer's 1800 water expression tiled the atlas over the sea as
a regular gray grid (960x540 frame, 2026-11-29). The 117 foam input belongs to the 117 ocean pass, not to
the 1800 expression, so it stays unbound and printed as the foam omission.

**Frame evidence (same tree, A/B by reverting only this change).**

| game | before | after | verdict |
|---|---|---|---|
| Anno 1800 `moderate_l_01` 320x180 | `3A65B82B…67E642` | `3A65B82B…67E642` | byte-identical |
| Anno 117 `celtic_island_3rdparty_trader_01` 960x540 | `334D9C57…F969AA` | `A2979222…11B06C` | changed: mean abs 0.918/255, max 81, 83,057 of 518,400 px |

The 117 difference is the sea surface only: wave detail across the open water and a surf band at the
coastline; the island pixels are unchanged. That is `cPerlinNoiseTex` / `cNoiseTex2` reaching the water
pass. The 117 wave pair itself still cannot run (no `waves_small_xz` in this install) and the report says
so as `NF-WATER-WAVES`.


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
