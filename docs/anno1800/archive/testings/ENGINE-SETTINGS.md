# Engine settings (`enginesettings/default.xml`) — what is actually in it

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Extracted from the install:

```
--extract <game> "data/config/engine/enginesettings/default.xml" out.xml
3,863 B  data/config/engine/enginesettings/default.xml
3,868 B  data/config/engine/enginesettings/extended.xml
```

`CRenderEngine::Create` (`0x141c3f7b0`) picks `default.xml`, or `extended.xml` when a settings flag
bit 1 is set:

```c
pwVar14 = L"data/config/engine/enginesettings/default.xml";
if ((bVar1 & 2) != 0) { pwVar14 = L"data/config/engine/enginesettings/extended.xml"; }
```

## Contents: view distance and LOD only

The whole document is one `ViewDistance` block with five `QualityLevel0..4`. There is **no vsync,
no resolution, no MSAA, no shader or texture setting** in it.

| level | ViewDistance | ObjectViewDistance | ClusterStart | ClusterView | TerrainCache | DClusterCache | MinObjectPx | PropFade |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 450 | 375 | 180 | 400 | 1.05 | 1.00 | 12 | 120 |
| 1 | 500 | 425 | 180 | 450 | 1.15 | 1.10 | 12 | 50 |
| 2 | 550 | 450 | 190 | 500 | 1.25 | 1.20 | 10 | 30 |
| 3 | 650 | 525 | 200 | 575 | 1.40 | 1.40 | 8 | 20 |
| 4 | 750 | 600 | 200 | 675 | 1.55 | 1.60 | 6 | 20 |

LOD switch distances (world units), per level:

| level | LOD0 | LOD1 | LOD2 | LOD3 | LOD4 |
|---:|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 40 | 110 | 375 |
| 1 | 0 | 20 | 40 | 130 | 425 |
| 2 | 20 | 40 | 70 | 150 | 450 |
| 3 | 20 | 50 | 90 | 180 | 525 |
| 4 | 30 | 60 | 100 | 200 | 600 |

## Why this matters for our engine

These are **shipped, per-quality LOD thresholds**. The viewer reads them:
`src/IslandEditor.Viewer/Environment/EngineQualitySettings.cs` parses this `LODDistances` block and applies the
distance→level rule from `FUN_141e50380` (`0x141e50380`); `Terrain.cs` prints which level it
started from (`from enginesettings LODDistances`). When the chosen level has no mesh page the
viewer falls back to the finest page level and prints that fallback.

## What is NOT in this file

- `Present(settings+0x70, 0)` reads the sync interval from the runtime `CEngineSettings` object
  (`+0x70`). That value is **not** in `default.xml` or `extended.xml`.

## Where the sync interval actually comes from

`%USERPROFILE%\OneDrive\Documents\Anno 1800\config\engine.ini` (4,699 B, user config, not shipped):

```json
"RenderEngine": {
    "Adapter": 0,
    "DeviceType": "DX12",
    "QualitySetting": "UltraHigh",
    "EnableShaderCache": true,
    "DisablePublicShaderCache": true,
    "LoadRenderDocDLL": false,
    "LightBoundToCamera": true,
    "UltraHigh": {
        "Water": 2, "Lighting": 3, "Shadow": 4, "Terrain": 2, "Texture": 2,
        "Anti-Aliasing": 1, "SMAA": 1, "Shader": 2, "PostEffects": 1,
        "VSYNC": 1, "Object": 4, "ViewDistance": 4,
        "FSRUpscaling": 0, "FeedbackQualityLevel": 4
    }
},
"Window": {
    "ScreenXSize": 3840, "ScreenYSize": 2160, "RefreshRate": 0,
    "FullscreenType": 2, "NoWindowFrame": false, "Resizeable": true, "Gamma": 1.0
},
"Debugging": { "DebugInfoServerName": "Anno 7", ... }
```

So:

* **`VSYNC` = 1** in this configuration — that is the value `Present(settings+0x70, 0)` uses.
  It is user config, not engine data, and the path is now known.
* **`DeviceType` = `DX12`**, matching the runtime log.
* **`QualitySetting` = `UltraHigh`** — the five presets (`Low`/`Medium`/`High`/`VeryHigh`/`UltraHigh`)
  plus `Custom` are all in this file, so the quality tiers the engine indexes are user-visible here.
* `Anti-Aliasing` = 1 and `SMAA` = 1: AA is **SMAA**, a post effect — consistent with the finding
  that MSAA is only a shader define and no sample-count field exists.
* `FullscreenType` = 2 (the engine also sets `SetFullscreenState(TRUE,0)` only when
  `window->flags & 0x10002`).
* `DebugInfoServerName` = **`"Anno 7"`** — independent confirmation of the game project name.
