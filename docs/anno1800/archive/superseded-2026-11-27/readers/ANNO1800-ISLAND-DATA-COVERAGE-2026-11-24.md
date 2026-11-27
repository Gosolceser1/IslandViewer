# Anno 1800 — island bundle data coverage (files and fields), 2026-11-24

Game: **Anno 1800 only.** Nothing here applies to Anno 117.

**Supersedes (to be merged later, nothing deleted yet):**
`docs/audit/READER-REACH-2026-11-11.md` §1/§3 (island rows), `docs/anno1800/readers/READER-ISLAND-XPATHS.md` §1 and §4,
`docs/anno1800/readers/READER-GAMEDATA.md` §3.2 and §7. `docs/audit/READER-UNREAD-2026-11-10.md` and
`READER-UNREAD-FORMATS.md` cover asset families (`.rdp/.brp/.bfg/.ifo/.sp`), not island bundle members, and stay valid.

## 0. Method and limits

| step | command / source | population |
|---|---|---|
| file census | `SequenceCore --island-files <game>` | 442,067 files; 258 island folders; 301 `.a7minfo`; 394 `gamedata.data`, 301 `rd3d.data` members |
| bundle dump | `SequenceCore --dump-island <game> <island> <out>` | moderate_c_01, colony01_l_01, colony02_l_01, colony03_a01_01 |
| field census | `SequenceCore --island-data-audit <game> <csv>` (no filter) | **301/301 bundles, 0 failed**; gamedata 297 paths, rd3d 111 paths (`%TEMP%\claude\cov\paths-*.tsv`) |
| object census | XPath over `d_moderate_c_01\bundle\gamedata.xml`, `//objects/None/*` | **1 island, 6,365 objects** (sample, not population) |
| consumer | string search of `src/**/*.cs` and `*.Schemas.*.xml` for each leaf/path | source-level only |

Limits (stated, not hidden):
- Class (a) means "a viewer code path reads it into something that is drawn", found in source. It is **not** a frame diff;
  per AGENTS.md it is not "delivered" until a bind line + changed pixels prove it.
- `--island-data-audit` stops at `AreaManagerData/None/Data` (the GameObject blob, 2.9–1,206 KB per island). Object
  fields (§3) come from one island; a population object census is the next step (see §6).
- `.tmc`/`.ctt` page-internal fields and `.a7minfo` fields were not re-censused here; `.a7minfo` coverage is from
  READER-ISLAND-XPATHS §2 plus the reader classes below.

## 1. File level — what an island ships

| file (per island) | count (moderate_c_01) | reader (src) | consumed by render |
|---|---:|---|---|
| `<name>.a7m` (RDA bundle) | 1 | `Formats/Archive/RdaFileSystem*`, `Sequence/IslandSceneLoader.cs` | container |
| ` ├ rd3d.data` (FileDB, root `Terrain`, `PropGrid`, `WaterInfos`, `WaterFlow`) | 1 | `Formats/FileDb/FileDbDocument.cs` + schema `Anno1800Island.Rd3d.xml` | yes (§2.1) |
| ` └ gamedata.data` (FileDB, root `GameSessionManager`) | 1 | same + schema `Anno1800Island.GameData.xml`; objects `Sequence/AreaObjectPlacement.cs` | partly (§2.2, §3) |
| `<name>.a7minfo` (`mapinfo.info`) | 1 | `Core/Models/IslandMetadata.cs`, `ActiveMapGridMaskCodec.cs`, schema `IslandInfo.xml` | metadata/mask |
| `_gamedata/<name>/meshes/<L>/<x>x<y>.tmc` | 775 | `Core/Data/MeshPage.cs`, `Viewer/Terrain/TerrainBuilder.MeshPages.cs` | yes |
| `_gamedata/<name>/normalmaps/<L>/<x>x<y>.ctt` | 1,787 | `Formats/FileDb/HeightPageTerrain.cs`, `Viewer/Terrain/TerrainHeightPages*.cs` | yes |
| `_gamedata/<name>/tintmaps/<L>/<x>x<y>.dds` | 2,933 | `Sequence/IslandTintPageSet.cs`, `Viewer/Terrain/TintAtlas.cs` | yes |
| other families inside island folders | 0 | `--island-files`: "families inside island folders that are not READ: 0" | — |
| `.mem_bnk` (`data/dlc06/sessions/islands/membnks/`, 5 files) | — | none (NOT RENDER, sound) | no |
| `.a7t/.a7te/.a7tinfo` (93 each) | — | session map templates, not island bundles | n/a |

No `.a7me`, map image or separate water/flow grid file exists inside island folders in this install; the water grids are
FileDB members (`rd3d.data` `WaterInfos`/`WaterFlow`, `gamedata.data` `WorldManager/Water`, `RiverGrid`).

## 2. Field level — FileDB documents (301 islands)

Classes: **a** parsed and reaches rendering; **b** parsed/typed (schema or Sequence reader) but no viewer consumer;
**c** not parsed by any code (only the generic dump).

### 2.1 `rd3d.data`

| path | islands | class | consumer |
|---|---:|---|---|
| `Terrain/{GridWidth,GridHeight,UnitScale,NodeSize,NodeSizeWS,PageSize,MinMeshLevel,NodesPerMeshCluster,HeightPageBorderTexels,UsingSplitImageHeightMaps,TintPageSize,TintMapWidth/Height,MaterialMapWidth/Height,MaterialIDBlockSize}` | 300–301 | a | `DefaultSequence.cs`, `Viewer/Terrain/TerrainHeader.cs` |
| `Terrain/MaterialIDs2`, `MaterialAlphas2`, `MaterialSetFileName` (203) | 301 | a | `Core/Data/TerrainMaterialMap.cs` |
| `Terrain/CoarseHeightMap` | 301 | a | `Core/Data/CoarseHeightMap.cs`, viewer culling/water |
| `Terrain/Levels/None/{LevelSizeX/Z,NodeSizeWS,HasMeshArray,MinYArray,MaxYArray}` | 300 | a | `TerrainHeader.cs`, `TerrainNodeSelection.cs`, `TerrainMesh.cs` |
| `Terrain/TintMapLevels`, `AllNormalMapLevels` (`BaseTextureData`, `Levels/None/Flags`) | 301 | a (sizes) / b (`Flags` bitmaps: audit only, `IslandGeometryAudit.cs:89-90`) | `TintAtlas.cs` |
| `Terrain/GritMap2`, `SlushMap` | 301 | a | `Viewer/Terrain/TerrainGritMap.cs` |
| `Terrain/TintsMap` | 301 | b (schema + profile only) | — |
| `Terrain/GritMapWidth/Height` | 301 | c (no literal; size taken from `GritMap2`) | — |
| `Terrain/ActiveMap` (`x`,`y`,`bits`) | 301 | **b** (schema only; viewer 0 hits) | — |
| `Terrain/Flags` (5/9/10) | **3** | **b** (schema only) | — |
| `Terrain/Version`, `Levels/None/Version` | 301 | b (gate value) | — |
| `Terrain/Levels/None/Nodes/None/{HasMesh,MinY,MaxY,l,x,z}` (legacy per-node form) | **1** | **c** | — |
| `PropGrid/FileNames`, `Instances/None/{Index,Position,Rotation,Scale,Color,AdaptTerrainHeight}` | 287 (2,181,668 inst.) | a | `IslandSceneLoader.cs:354`, `PropModels.PlacementLoad.cs:382`, `Program.Vegetation.cs` |
| `WaterInfos`, `WaterFlow` | 301 | a | `Dx12Viewer.Water.cs:257,615` |

### 2.2 `gamedata.data` (non-object managers)

| path | islands | class | note |
|---|---:|---|---|
| `TerrainManager/HeightMap`, `WorldSize` | 301 | b (cross-check in `IslandGeometryAudit.cs:330`) | rd3d `CoarseHeightMap` is the render source |
| `SessionSettings/GlobalAmbientName` | 301 | a | `AmbientWater.cs`, `AmbientSettings.cs` |
| `SessionSettings/VegetationPropSetName` | 240 | a | `PropModels.cs` |
| `SessionSettings/TimeOfDay` | 28 | a | `SkyPass.cs` |
| `SessionSettings/PlayableArea` | 301 (all `0,0,0,0`) | b | — |
| `SessionSettings/HasAirGrid`, `WorldManager/AirBlockerGrid` | 27 | b | — |
| `AreaManagerData/None/Data` (GameObject blob) | 301 | a (partly, §3) | `AreaObjectPlacement.cs` |
| `WorldManager/Water`, `WorldManager/RiverGrid` | 301 | **b** (parsed `IslandWater.cs:38-53`; viewer uses only `Infos`/`Flow`) | — |
| `WorldManager/StreetMap/{StreetID,VarMapData,V2_VarMapData}` | 301 / 179 / 121 | **b** (schema only) | values present on 13 / 23 islands |
| `WorldManager/EnvironmentGrid/EnvironmentGRid` | 301 | b | — |
| `RegrowManager/TreeMap` | 301 | b | — |
| `AreaIDs` (sparse blocks) | 301 | b | — |
| `IrrigationManager/m_StaticTileGrid` | 155 | b | — |
| `SessionCameraManager/EditorSavedCameraStates/None/{View/From,Direction,At,Up,Projection/FOV,NearClip,FarClip}` | 301 (×10) | **b** | — |
| `CameraSequenceManager/*` (keyframed cams, actions, audio) | 50 | b | — |
| `SeasonManager/*` | 94 | b | — |
| `AnimalManager/{HerdGrid,HerdAreas/*}` | 301 / 166 | b/c (`HerdAreas` fields: c) | — |
| `SpawnAreaPoints/*` | 301 | b (profile only) | — |
| `SessionSoundManager/AmbientMoodGrid/*` | 301 | c | sound |
| all other managers (AI, Trade, Item, Selection, Message, Military, …) | 1–301 | c (empty or gameplay) | — |

## 3. GameObject fields (`AreaManagerData` → `objects/None`), moderate_c_01, 6,365 objects

| field | objects | class | example | consumer |
|---|---:|---|---|---|
| `guid`, `ID`, `Position`, `ObjectFolderID` | 6,365 | a | — | `AreaObjectPlacement.cs` |
| `Mesh/Orientation` | 6,365 | a | `0 -0.70710677 -0 -0.70710677` ×1,830 | `IslandPlacementAssets.cs:249`, `WaterfallScene.cs` (new since 11-11) |
| `Direction` | 5,806 | a (fallback yaw only) | `4.712389` ×2,333 | `IslandPlacementAssets.cs:255` |
| `Mesh/Scale` | 526 | a | `4.3275604` | `IslandPlacementAssets.cs:244` |
| `Variation` | 1,582 | a | `1` ×715 | `IslandPlacementAssets.cs:70` |
| `Mesh/DyeColorDetail` | 6,347 | a | `255 255 255 255` | `IslandPlacementAssets.cs:544` |
| `River/{WaterColor,RenderOrder,RenderFlags}`, `BezierPath/*`, `CoastLine` | 22 / 79 / 3 | a | `RenderOrder 16` | `IslandWater.cs`, `Dx12Viewer.Water.cs`, `RiverFlowMap.cs` |
| `Mesh/DyeColor` | 64 | **c** | `-1` ×59, `-1052689`, `-4144960` (packed ARGB int) | — |
| `Mesh/Flags/flags` | 6,364 | **c** | `1` ×6,361, `3` ×3 | — |
| `Mesh/SequenceData/{CurrentSequenceID,IdleSequenceID}` | 169 | **c** (schema-set mention only, `FileDbSchemaSet.cs:17`) | `1000` ×83, `3000` ×12, `0` ×73 | — |
| `Mesh/SequenceData/CurrentSequenceStartTime`, `Dirty` | 6,365 / 17 | c | — | — |
| `FeedbackController/{CurrentSequence,OverrideSequence,SequenceStartTime}` | 5,403 | c | `CurrentSequence -1` ×5,403 | — |
| `QuestObject/{QuestIDs,ObjectWasVisible,OverwriteVisualParticipant}` | 596 (1,192 visibility rows) | **c** | — | — |
| `ParticipantID/id` | 6,365 | **c** | `8` ×6,364, `15` ×1 | — |
| `BirdFlock/{AreaExtents,AnimalCount}`, `Herd/AnimalCount` | 21 / 11 | **c** | `10 2 10` | — |
| `RandomMapObject` | 112 | c | — | — |
| `Building`, `Blocking`, `Selection`, `Infolayer`, `SoundEmitter`, `AmbientMoodProvider`, `Pausable`, `Walking` | 2–6,093 | c (gameplay) | — | — |

## 4. Changes against the 2026-11-10/11 docs

| item | then | now |
|---|---|---|
| `Mesh/Orientation`, `Mesh/Scale`, `DyeColorDetail` | unused / not listed | read in `IslandPlacementAssets.cs` (transform `S·R·T`, colour) |
| `PropGrid/Instances/Color` | listed as data | reaches `PaletteColor` (`PropModels.PlacementLoad.cs:382`) |
| `SlushMap`, `GritMap2` | "engine site" only | consumed by `TerrainGritMap.cs` |
| `RiverGrid`, `WorldManager/Water` | "viewer reads" (XPATHS §4) | parsed only; no viewer consumer |
| `.tmc`/`.ctt`/tint pages | reached 301/301 (REACH §1) | unchanged; census still 0 non-READ families in island folders |
| legacy `Terrain/Levels/None/Nodes` | not mentioned | present on 1 island, unparsed |

## 5. Ranked unread / unused (visual or behaviour impact × population)

| # | path | class | pop. | example | consumer that should use it | shipped evidence |
|---:|---|---|---|---|---|---|
| 1 | `objects/Mesh/SequenceData/CurrentSequenceID` / `IdleSequenceID` | c | 169/6,365 (1 isl.) | `1000`, `3000` | `.cfg` animation/sequence selection for the placed model | NOT FOUND in docs |
| 2 | `objects/Mesh/DyeColor` | c | 64 | `-1052689` (ARGB) | placement colour beside `DyeColorDetail` | NOT FOUND |
| 3 | `objects/Mesh/Flags/flags` | c | 6,364 | `1` / `3` | model visibility/state flags | NOT FOUND |
| 4 | `objects/QuestObject/ObjectWasVisible`, `QuestIDs`, `OverwriteVisualParticipant` | c | 596 | — | quest-gated visibility | NOT FOUND |
| 5 | `objects/ParticipantID/id` | c | 6,365 | `8`, `15` | participant/owner visual variant | NOT FOUND |
| 6 | `Terrain/ActiveMap` | b | 301 | `x=16..96`, bits | terrain active-node mask (cf. `.a7minfo ActiveMapGrid`) | READER-ISLAND-XPATHS `0x141dd7101` |
| 7 | `WorldManager/StreetMap/StreetID` + `VarMapData` | b | 301/179 (values on 13–23) | `data 771` | street overlay on terrain | NOT FOUND |
| 8 | `WorldManager/RiverGrid`, `WorldManager/Water` | b | 301 | bits | river/water cell masks for water pass | READER-ISLAND-XPATHS §4 |
| 9 | `SessionCameraManager/EditorSavedCameraStates` | b | 301 ×10 | `FOV 0.79279`, `NearClip 0.5` | camera presets (AGENTS: presets from data) | NOT FOUND |
| 10 | `Terrain/Flags` | b | 3 | `5`, `9`, `10` | terrain build switches | `0x141c72bee` (read site only) |
| 11 | `objects/BirdFlock`, `Herd`, `AnimalManager/HerdAreas` | c | 21/11/166 isl. | `AreaExtents 10 2 10` | ambient life | NOT FOUND |
| 12 | `objects/FeedbackController/*` | c | 5,403 | `-1` | feedback-unit animation | NOT FOUND |
| 13 | `RegrowManager/TreeMap` | b | 301 | bits | tree presence mask | NOT FOUND |
| 14 | `SeasonManager/*` | b | 94 | `AddedTime` max | seasonal look | NOT FOUND |
| 15 | `Terrain/Levels/None/Nodes` (legacy) | c | 1 | `MinY -8` | per-node bounds on that island | NOT FOUND |

Lower: `AreaIDs`, `EnvironmentGrid`, `AirBlockerGrid`, `PlayableArea` (all zero), `CameraSequenceManager`, `TintsMap`,
`TintMapLevels/AllNormalMapLevels` `Flags` bitmaps (audit only).

## 6. Next action

1. Extend `IslandDataAudit` (code change, not done here) to descend `AreaManagerData/None/Data` so §3 becomes a 301-island
   census. Expected: every row of §3 with island/object counts.
2. For #1–#5, locate the engine read sites (`ghidra.ps1 find SequenceData|DyeColor|QuestObject`) before any viewer use.
