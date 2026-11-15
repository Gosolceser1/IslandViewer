# Anno 1800 island reader rules — from `Anno1800.exe`

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Derived 2026-11-07 by instruction-level disassembly (capstone, image base `0x140000000`). Ghidra was
not started (the calibration held the machine); every claim is an address plus the instruction that
proves it. This supersedes the parts of [READER-RD3D-HEADER.md](READER-RD3D-HEADER.md) it contradicts.

## 0. Corrections to the earlier docs

| earlier claim | correction | proof |
|---|---|---|
| `Terrain/Version` absent defaults to 2; only a present different value rejects | **wrong**: absent → 0 → abort. `Version` is **required and exactly 2** | `0x141dd6b68 XOR R13D,R13D`; failure arms `0x141dd6ecb/ee3/ef0 MOV R14D,R13D`; `0x141dd6f79 CMP R14D,0x2` / `0x141dd6f7d JNZ 0x141dd7c2b` → `XOR AL,AL` |
| `MaterialIDBlockSize` default 0 | **4** | `0x141c72ad3 MOV R9D,4` |
| `MaxMeshLevel` absent | default **8** | `0x141c72b70 MOV R9D,8` |
| viewer reads `MapSource`/`SourceMap` | **not an engine field**: 0 ASCII and 0 UTF-16 occurrences in the 430 MB image | whole-image scan |
| `LevelSizeX/Z` accessor `FUN_1400997c0` | the actual accessor is `FUN_140099720` (`0x140099780 CMP [rax],4`) | `0x141de1992`, `0x141de19a8` |

## 1. `rd3d.data` — `CTerrainIsland::SerializeBinary 0x141dd6890`

Direction is `[doc+0x40]`: `0` = write (`FileDb_WriteTag "Terrain"` at `0x141dd6ba5`), non-zero = read
(`FileDb_SelectChunk` at `0x141dd6b8c`).

There is **no schema table**: each field is a runtime **FNV‑1a‑64** hash of the name
(`0x141dd68d1 MOVABS 0xcbf29ce484222325`, `0x141dd6a6b MOVABS 0x100000001b3`), a bucket
`hash & doc[0x38]` (`0x141dd6a94`), a chain at `doc[0x20]` (`0x141dd6a9e`), a `memcmp`
(`0x141dd6ada CALL 0x1443d8d00`) and a 16‑bit id at `node+0x30` (`0x141dd6b0c`). A missing or
wrong-type field takes the call site's default — **except `Version`**.

Type tags: `1` bool (`0x140099aa1`), `4` 4-byte scalar int/float raw bits (`0x140099820`,
`0x140099bdd`), `8` 8-byte scalar (`0x140099b61`), `0x10` 16-byte rect (`0x140926e18`); strings and
arrays have no assertion.

### 1.1 Header fields — `ReadRd3dHeader 0x141c72510` (base `island+0xa4`)

| # | element | dst | absent → | read site |
|---:|---|---|---:|---|
| 1 | `GridWidth` | `+0x00` | 0 | `0x141c7254a` |
| 2 | `GridHeight` | `+0x04` | 0 | `0x141c72560` |
| 3 | `NodeSize` | `+0x08` | 0 | `0x141c72576` |
| 4 | `UnitScale` | `+0x0c` | 0.0 | `0x141c72599` |
| 5 | `MaterialMapWidth` | `+0x10` | 0 | `0x141c72ab4` |
| 6 | `MaterialMapHeight` | `+0x14` | 0 | `0x141c72aca` |
| 7 | `MaterialIDBlockSize` | `+0x18` | **4** | `0x141c72ae3` |
| 8 | `TintMapWidth` | `+0x1c` | 0 | `0x141c72af9` |
| 9 | `TintMapHeight` | `+0x20` | 0 | `0x141c72b0f` |
| 10 | `GritMapWidth` | `+0x24` | 0 | `0x141c72b25` |
| 11 | `GritMapHeight` | `+0x28` | 0 | `0x141c72b3b` |
| 12 | `PageSize` | `+0x2c` | 0 | `0x141c72b51` |
| 13 | `MinMeshLevel` | `+0x34` | 0 | `0x141c72b67` |
| 14 | `MaxMeshLevel` | `+0x38` | **8** | `0x141c72b80` |
| 15 | `TintPageSize` | `+0x30` | 0 | `0x141c72b96` |
| 16 | `NodesPerMeshCluster` | `+0x3c` | 0 | `0x141c72bac` |
| 17 | `UsingSplitImageHeightMaps` | `+0x40` | false | `0x141c72bc2` |
| 18 | `HeightPageBorderTexels` | `+0x44` | 0 | `0x141c72bd8` |
| 19 | `Flags` | `+0x4c` | 0 | `0x141c72bee` |

`+0x48` is never touched (UNKNOWN).

### 1.2 `Terrain` children

| element | dst | read site | absent → |
|---|---|---|---|
| `Terrain` chunk | — | `0x141dd6b8c` | **tolerated** (`0x141dd6b7b` → success, nothing read) |
| `Version` | — | `0x141dd6ef5` | **REJECTED** |
| `MaterialSetFileName` | `+0x2b8` | `0x141dd7020` | empty |
| `MaterialIDs2` | `+0x1c8` | `0x141dd7040` | empty |
| `MaterialAlphas2` | `+0x1e0` | `0x141dd7056` | empty |
| `TintsMap` | `+0x1f8` | `0x141dd706f` | empty |
| `GritMap2` | `+0x220` | `0x141dd708b` | empty |
| `SlushMap` | `+0x248` | `0x141dd70eb` | empty |
| `ActiveMap` | `+0x298` | `0x141dd7101` | empty |
| `Tints` | `+0x208` | `0x141dd713d` | empty |
| `GritMap` | `+0x230` | `0x141dd73ba` | empty |
| `AllNormalMapLevels` | `+0x4c0` | `0x141dd7792` | empty |
| `TintMapLevels` | `+0x5a0` | `0x141dd77ef` | empty |
| `CoarseHeightMap` | `+0x270` | `0x141dd78b5` | empty |

Derived checks the engine performs: `MaterialIDs2 = (MaterialMapWidth/MaterialIDBlockSize)²`,
`MaterialAlphas2 = MaterialMapWidth²`, `CoarseHeightMap = (GridWorld·2+1)²`.

### 1.3 LOD ladder — `FUN_141de0c00`

Level-manager `NodeSizeWS` (`manager+8`, `0x141de380e`) is read **before** the `Levels` chunk. Per
level: `HasMeshArray`, `MaxYArray`, `MinYArray` are read **before** `LevelSizeX`/`LevelSizeZ`/
`NodeSizeWS` (`0x141de17b3`–`0x141de19be`), so a reader must not use the stored sizes to size the
arrays. Per-node records: `HasMesh` = bit 26 of `node+0x2c`; `MinY`/`MaxY` int16 default −999
(`FUN_141dde390`).

## 2. `.a7minfo` — a bundle, member `mapinfo.info`

- resolver `.a7m` → `.a7minfo` (`0x141171137`/`0x141171169`), member name `mapinfo.info`
  (`0x1411711d1`), then FileDB open (`0x14117122b`).
- Gates: open failure (`0x1411712b8`), blob < 4 bytes (`0x1411712c5`), trailer marker `-3`
  (`0x140099164`).
- **No version gate**: the `Version` chunk is optional and never compared.
- `MapSize` is one **8-byte** value (`0x14025d4e2 CMP [rax],8`), absent → 0.
- **`.a7minfo` absent is tolerated by the session loader, and the world becomes 1024×1024**
  (`0x1407328d7 MOV dword [rsp+0x50],0x400` / `0x1407328df … 0x400`).
- `MapSource`/`SourceMap` do **not** exist in the exe (whole-image scan) — viewer-only.

## 3. Registration — four routes

Dispatch is by the template element's `Type` (`0x14118c8aa CALL [rax+0x10]`), not by a pool name.

1. **Explicit**: `.a7tinfo` `MapTemplate/TemplateElement/Element/MapFilePath` (`0x141177d2b`) — no
   pool, region or difficulty. Defaults: `Locked` false, `Rotation90` **4**.
2. **Template slot with a candidate pool**: `RandomIslandConfig` (`0x1411771f9`) supplies placement +
   `FertilityGuids` + `RandomizeFertilities` + `MineSlotMapping`; the generator picks a candidate.
3. **`RandomIsland` asset**: `FilePath` + `IslandRegion`/`IslandType`/`IslandDifficulty`/
   `IslandSubRegion` (`0x1423583e0` ff.), weighted by `RandomAssets`/`SpawnProbability`
   (`0x142357b53` ff.). Region/Type/Difficulty are **filters on the pool**, never on the file.
4. **Scenario**: `ScenarioBaseAssetGUID` / `DeletedBaseAssetGUID` GUID-set resolution
   (`0x142034350`), a **different** lookup from the pool; it selects the base asset, not an island
   file.

The literal `RandomIsland` (`0x1452ae210`) is **not** a lookup key: 0 RIP-relative, 0 qword, 0 RVA-dword
and 0 FNV‑1a‑64 references. Route 3 is reached by class/vtable.

An island file named by none of these is **not selectable**.

## 4. Load order — route-dependent

- **Template route**: `.a7tinfo` (`0x14073282c`) → map generation (`0x14072fb11`) → `gamedata.data`
  (`0x14073020b`) → `rd3d.data` (`0x140730526` → `FUN_1411762d0`) → header/levels/pages
  (`0x141dd6f8d` → `0x141de37e0` → `0x141dd0700`).
- **Load route**: asset GUID resolve (`0x14073284d`) → `.a7minfo`/`mapinfo.info` (`0x1407328ce`) →
  world size applied (`0x140732902`) → `gamedata.data` (`0x140732960`) → terrain post + island object
  (`0x140732983`).

`.a7minfo` is **not** read before `rd3d.data` on the template route.

**First gate that can abort**: `rd3d.data` `Version` (`0x141dd6f79`). The tolerated-absent `.a7minfo`
`MapSize` is the one that silently changes the world (1024×1024).

## 5. Fields the viewer's reader does not read

`Version` gate, `MaxMeshLevel`, `UsingSplitImageHeightMaps`, `Flags`, `MaterialMapWidth/Height`,
`TintMapWidth/Height`, `GritMapWidth/Height`, level-manager `NodeSizeWS`, `TintsMap`, `GritMap`,
`SlushMap`, `ActiveMap`, `Tints`, per-node `Nodes` records, and the two derived count checks. The
viewer's `TerrainHeader.Read` agrees on the other 13 fields.
