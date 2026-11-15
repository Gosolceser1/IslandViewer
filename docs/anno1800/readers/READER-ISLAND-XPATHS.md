# Island reader — full XPath catalogue

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Every path the reader must be able to address, per shipped document, with the engine read site. A
reader driven by this table reads an island completely; a field not in the table is not an island
field. Engine sites are from `Anno1800.exe` (image base `0x140000000`); "viewer" rows are paths the
viewer already reads and the engine's site is not yet located.

## 1. `rd3d.data` — root `Terrain`

| XPath | type | absent → | engine site |
|---|---|---|---|
| `Terrain/Version` | int32 | **REJECT** (must be 2) | `0x141dd6ef5`, gate `0x141dd6f79` |
| `Terrain/GridWidth` | int32 | 0 | `0x141c7254a` |
| `Terrain/GridHeight` | int32 | 0 | `0x141c72560` |
| `Terrain/NodeSize` | int32 | 0 | `0x141c72576` |
| `Terrain/UnitScale` | float | 0.0 | `0x141c72599` |
| `Terrain/MaterialMapWidth` | int32 | 0 | `0x141c72ab4` |
| `Terrain/MaterialMapHeight` | int32 | 0 | `0x141c72aca` |
| `Terrain/MaterialIDBlockSize` | int32 | 4 | `0x141c72ae3` |
| `Terrain/TintMapWidth` | int32 | 0 | `0x141c72af9` |
| `Terrain/TintMapHeight` | int32 | 0 | `0x141c72b0f` |
| `Terrain/GritMapWidth` | int32 | 0 | `0x141c72b25` |
| `Terrain/GritMapHeight` | int32 | 0 | `0x141c72b3b` |
| `Terrain/PageSize` | int32 | 0 | `0x141c72b51` |
| `Terrain/MinMeshLevel` | int32 | 0 | `0x141c72b67` |
| `Terrain/MaxMeshLevel` | int32 | 8 | `0x141c72b80` |
| `Terrain/TintPageSize` | int32 | 0 | `0x141c72b96` |
| `Terrain/NodesPerMeshCluster` | int32 | 0 | `0x141c72bac` |
| `Terrain/UsingSplitImageHeightMaps` | bool | false | `0x141c72bc2` |
| `Terrain/HeightPageBorderTexels` | int32 | 0 | `0x141c72bd8` |
| `Terrain/Flags` | int32 | 0 | `0x141c72bee` |
| `Terrain/MaterialSetFileName` | string | empty | `0x141dd7020` |
| `Terrain/MaterialIDs2` | u32[] | empty | `0x141dd7040` |
| `Terrain/MaterialAlphas2` | u32[] | empty | `0x141dd7056` |
| `Terrain/TintsMap` | map | empty | `0x141dd706f` |
| `Terrain/GritMap2` | map | empty | `0x141dd708b` |
| `Terrain/SlushMap` | map | empty | `0x141dd70eb` |
| `Terrain/ActiveMap` | array | empty | `0x141dd7101` |
| `Terrain/Tints` | array | empty | `0x141dd713d` |
| `Terrain/GritMap` | map | empty | `0x141dd73ba` |
| `Terrain/AllNormalMapLevels/Levels/None/Flags` | bitmap | empty | `0x141dd7792` |
| `Terrain/AllNormalMapLevels/Levels/None/HasMeshArray` | bitmap | empty | `FUN_141de0c00` |
| `Terrain/AllNormalMapLevels/Levels/None/MinYArray` | int16[] | empty | `0x141de17b3` |
| `Terrain/AllNormalMapLevels/Levels/None/MaxYArray` | int16[] | empty | `0x141de17c6` |
| `Terrain/TintMapLevels/Levels/None/Flags` | bitmap | empty | `0x141dd77ef` |
| `Terrain/TintMapLevels/Levels/None/HasMeshArray` | bitmap | empty | `FUN_141de0c00` |
| `Terrain/TintMapLevels/Levels/None/MinYArray` | int16[] | empty | same |
| `Terrain/TintMapLevels/Levels/None/MaxYArray` | int16[] | empty | same |
| `Terrain/Levels/None/LevelSizeX` | int32 | 0 | `0x141de1992` |
| `Terrain/Levels/None/LevelSizeZ` | int32 | 0 | `0x141de19a8` |
| `Terrain/Levels/None/NodeSizeWS` | int32 | 0 | `0x141de19be` |
| `Terrain/Levels/None/Nodes` | records | empty | `0x141de0ee0` → `FUN_141dde390` |
| `Terrain/CoarseHeightMap/width` | int32 | 0 | `0x141e136ba` |
| `Terrain/CoarseHeightMap/height` | int32 | 0 | `0x141e136d7` |
| `Terrain/CoarseHeightMap/map` | int16[] | empty | `0x141e136f7` |

Derived checks (engine, same function): `MaterialIDs2 = (MaterialMapWidth/MaterialIDBlockSize)²`;
`MaterialAlphas2 = MaterialMapWidth²`; `CoarseHeightMap = (GridWorld·2+1)²`.

The LOD level-manager `NodeSizeWS` is read **before** the `Levels` chunk (`0x141de380e`), and
`HasMeshArray`/`MaxYArray`/`MinYArray` **before** `LevelSizeX/Z/NodeSizeWS` — a reader must not use
the stored sizes to size the arrays.

## 2. `.a7minfo` — a bundle whose payload member is `mapinfo.info`

| XPath | type | absent → | engine site |
|---|---|---|---|
| `MapSize` | 8-byte (2×int32) | 0 → session uses **1024×1024** | `0x14025d4e2`; session `0x1407328d7` |
| `DefaultSessionGUID` | int32 | 0 | `0x1411709d1` |
| `ActiveMapGrid/x` | int32 | grid skipped | `0x141170c8f` |
| `ActiveMapGrid/y` | int32 | grid skipped | same |
| `ActiveMapGrid/bits` | bytes | grid skipped | same |
| `ActiveMapRect` | 16-byte rect | 0-rect | `0x141170cc8` |
| `ObjectMetaInfo/SlotObjects` | container | skipped | `0x141170fe4` |
| `Version/VersionList/None/FileTypeName` | string | optional | `0x1411921ff` |
| `Version/VersionList/None/FileVersion` | int32 | optional | `0x14117075e` |

There is **no version gate** in `.a7minfo`. `MapSource`/`SourceMap` do not exist in the exe.

## 3. `.a7tinfo` — session map template

| XPath | type | absent → | engine site |
|---|---|---|---|
| `FileVersion` | int32 | — | `0x1411745e5` |
| `MapTemplate/Size` | 2×int32 (X at `+8`, Y at `+0xc`) | — | `0x14117b5f1`/`0x14117b5fa` |
| `MapTemplate/PlayableArea` | rect | — | `0x141174901` |
| `MapTemplate/InitialPlayableArea` | rect | — | `0x141174914` |
| `MapTemplate/RandomlyPlacedThirdParties` | bool | — | `0x14117493d` |
| `MapTemplate/Filename` | string | — | `0x14117497f` |
| `MapTemplate/TemplateElement/Element/Type` | int | dispatch | `0x14118ca06` |
| `MapTemplate/TemplateElement/Element/Difficulty` | int | — | `0x14118ca22` |
| `MapTemplate/TemplateElement/Element/MapFilePath` | string | empty | `0x141177d2b` |
| `MapTemplate/TemplateElement/Element/Position` | 2×int32 | 0 | `0x141177cee` |
| `MapTemplate/TemplateElement/Element/Locked` | bool | false | `0x141177d04` |
| `MapTemplate/TemplateElement/Element/Rotation90` | int32 | 4 | `0x141177d5d` |
| `MapTemplate/TemplateElement/Element/IslandLabel` | container | skipped | `0x141177e1d` |
| `…/RandomIslandConfig/FertilityGuids` | array | empty | `0x141176e9e` |
| `…/RandomIslandConfig/RandomizeFertilities` | bool | false | `0x141176eb8` |
| `…/RandomIslandConfig/MineSlotMapping` | map | empty | `0x141176ed5` |

## 4. `gamedata.data` (paths the viewer reads; engine sites to be located)

| XPath | use |
|---|---|
| `GameSessionManager/TerrainManager/WorldSize` | extent (2×int32; second is the extent) |
| `GameSessionManager/WorldManager/Water` | water grid (`x`,`y`,`bits`) |
| `GameSessionManager/WorldManager/RiverGrid` | river grid (`x`,`y`,`bits`) |
| `GameSessionManager/SessionSettings/GlobalAmbientName` | session ambient |
| `GameSessionManager/SessionSettings/VegetationPropSetName` | prop set |
| `AreaManagerData/AreaObjectManager/GameObject/objects` | placements (guid, Variation, …) |
| `DynamicVariation/ConfigFilename` | per-placement direct config |

## 5. Rules that follow from the catalogue

1. `Terrain/Version` is **required and exactly 2**; absent or wrong type aborts the header.
2. Every other absent field takes the call-site default above — a reader may substitute it only when
   it prints the substitution.
3. `MaterialIDBlockSize` defaults to **4** and `MaxMeshLevel` to **8**; those are not zero.
4. A missing `.a7minfo` does not abort: the session becomes 1024×1024. A reader must report that, not
   silently use the island's own extent.
5. The two derived count checks are engine-enforced inputs to the renderer; a port must rewrite
   `MaterialMapWidth` to satisfy them.
