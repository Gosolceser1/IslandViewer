# %APPDATA% / %LOCALAPPDATA% sweep for Anno 1800 clues

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Searched 2026-11-02. Engine attribution question is closed: **RD3D** (Related Designs /
`AnnoEngine` internally). `Anvil` appears **0** times in the executable, so it is dropped.

## What is actually there

| path | size | what it is |
|---|---:|---|
| `%APPDATA%\Anno1800IslandTool\settings.json` | 6,936 B | our own editor settings |
| `%APPDATA%\Anno1800IslandTool\ui-language.txt` | 4 B | `en` |
| `%LOCALAPPDATA%\Anno Island Editor\cache\native-islands\interpreted\*.zip` | 14 zips, ~939 MB | our own interpreted islands |
| `%LOCALAPPDATA%\Anno1800IslandTool` | — | our own cache |
| `%LOCALAPPDATA%\anno2070-to-117\workspace\editor-cache\anno1800` | 1,955 files, 2.56 GB | GLB/PNG conversion cache |
| `%LOCALAPPDATA%\Ubisoft Game Launcher` | — | launcher settings only |
| `%APPDATA%\Code - Insiders\User\globalStorage\jakobharder.anno-modding-tools` | — | RDA8 config for the VS Code extension |

There is **no Anno 1800 game data, log, or engine config in `%APPDATA%`**. The game writes its
real log to `%USERPROFILE%\OneDrive\Documents\Anno 1800\log\`, not here.

No `AnnoEngine`, `Anvil`, `CRenderEngine`, `RD3D` or `rd3d::` text appears in any `%APPDATA%` or
`%LOCALAPPDATA%` text file. The only `rd3d` hits are **file names** in our own island caches
(`rd3d.xml`, `rd3d.data`).

## Useful render feature set from the editor settings

`settings.json` records the render options the tool exposes, which mirror the game's option set:

```
qualityPreset   Ultra
water 2  lighting 3  shadow 4  terrain 2  texture 2
antiAliasing 1  smaa 1  shader 2  postEffects 1
vSync 1  object 4  viewDistance 4  fsrUpscaling 0
feedbackQualityLevel 4
```

`gameFolder` = `c:\program files (x86)\steam\steamapps\common\Anno 1800`.

## The real find: cached `rd3d.xml` document tree

The interpreted-island zips contain a full authored `rd3d.xml` (2,614,890 chars for
`moderate_3rdparty06_01`). Its complete element tree is:

```
Content
  GritMapWidth            256
  GritMapHeight           256
  PageSize                512
  MinMeshLevel            2
  TintPageSize            512
  NodesPerMeshCluster     32
  UsingSplitImageHeightMaps  True
  HeightPageBorderTexels  8
  NodeSizeWS              1
  Levels                  (8 x <None>)
  MaterialIDs2            (repeated, e.g. 936311777)
  MaterialAlphas2         (repeated, e.g. 31)
  TintsMap                128 x 128, map = 4 int16 per texel
  GritMap2                64 x 64,  map = 4 int16 per texel
  SlushMap                64 x 64,  map = 4 int16 per texel
  ActiveMap               x=16 y=16, bits
  AllNormalMapLevels      Levels + BaseTextureData
  TintMapLevels           Levels + BaseTextureData
  CoarseHeightMap         257 x 257, int16 heights
  WaterInfos              64 x 64, map = 2 int16 per cell
  WaterFlow               64 x 64, map = 2 int16 per cell
  PropGrid
    FileNames             ~120 .prp paths
    Instances             ~1,900 instances
```

### What this settles

- `WaterInfos` and `WaterFlow` are **64 x 64, 2 x int16 per cell**, stored as a flat
  whitespace-separated `map`. `WaterInfos` is `-1 0` over open water. `WaterFlow` carries a
  direction-ish value plus a magnitude (e.g. `-31355 255`). This is the layout
  `CTerrainIsland::SerializeBinary` was missing.
- `CoarseHeightMap` is **257 x 257 int16**, i.e. `PageSize/2 + 1` samples at `NodeSizeWS = 1`
  world units — a vertex-centred height grid, not a texture.
- `GritMap2`, `SlushMap` and `TintsMap` are all **4 int16 per texel**.
- `MaterialIDs2` / `MaterialAlphas2` are flat per-node arrays, not per-texel.
- **`MaterialSetFileName` is not present in this cached export.** It is a shipped field: the
  `rd3d` document carries `Terrain/MaterialSetFileName`, **203** of the 301 islands name their set
  there and the other **98** carry no such field, which is when the profile default `terra_01.xml`
  applies (`src/IslandEditor.Sequence/IslandSceneLoader.cs:497-502`,
  `SequenceVerification.cs:90`).
- **`Deltas`, `Downsampled`, `QuantBits`, `ScaleFactor` are not present.** They are not authoring
  fields; they belong to the binary `.ctt` page (`CTerrainIsland::SerializeBinary`), which is
  where the fine-height quantisation formula still has to come from.

## Nothing here changes the pipeline

The cached zips are our own prior output, so they are corroboration, not new game evidence. The
authoritative source remains `file.db` + archives; this sweep only confirmed field presence and
absence, and closed the engine-name question.
