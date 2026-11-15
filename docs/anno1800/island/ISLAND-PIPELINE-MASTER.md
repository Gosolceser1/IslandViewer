# Island pipeline — master reference

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Single entry point for everything established about how Anno 1800 loads an island, from the archive
to a drawable terrain. Each row states its evidence and its status. Detail lives in the per-topic
documents linked at the end.

Legend: **PROVEN** = instruction address + data flow. **MEASURED** = shipped data, count stated.
**INFERRED** = strong but an intermediate link is missing. **UNKNOWN** = searched, not found.

---

## 1. Container: `.a7m`

An island `.a7m` begins `Resource File V2.2` — it is an RDA archive holding `rd3d.data` and
`gamedata.data`.

| structure | layout | status |
|---|---|---|
| header | `0x318` bytes; u64 first-block offset at `+0x310`; only magic and that offset are consumed | PROVEN `0x140076d95/6d9c/6da5`, `0x140076e5b` |
| block | `0x20` bytes at blockOffset: u32 flags, u32 entryCount, u64 storedSize, u64 uncompSize, u64 next | PROVEN `0x140076ee2` |
| payload | stored **before** its header: `blockOffset − storedSize`; zlib when `flags & 1`; inflates to `entryCount × 0x230` | PROVEN `0x140076ffb`, MEASURED |
| entry | `0x230` bytes: name `wchar_t[260]` at `+0`, offset u64 `+0x208`, compSize `+0x210`, uncompSize `+0x218` | PROVEN `0x14007e6bf` |
| fetch | `VFS_Stat 0x140080910` → `PathTrie_Find 0x14009fb60` (names lower-cased) | PROVEN |
| zlib member | must begin `78 01` (`0x140093859/385f`); drops 2 header + 4 Adler bytes (`0x140093865`) | PROVEN |

**Positive control:** block `@0x21a3` of `colony03_d_02.a7m` → payload `@0x2179` (42 B) → inflates to
560 B = one entry → name `gamedata.data`, offset `0x318`. `tools/rda_entry.py` implements this and
reads 51,889 entries from `data10.rda`, 66,422 from `data22.rda`.

## 2. Direction: how to tell a reader from a writer

The FileDB archive object carries its direction in the **byte at `doc+0x40`**. Proven in the int
accessor `0x1400997c0`:

```
1400997dd CMP byte ptr [RCX+0x40],0x0
1400997e1 JZ  0x14009982c
140099825 MOV EDI,[RAX+0x8] ; MOV [RSI],EDI     <- != 0  = LOAD
14009983a CALL 0x140098e50                      <- == 0  = STORE
```

`0x141dd6890`, `0x141de0c00` and `0x141dde390` are **direction-polymorphic** under this predicate.
A mixed callee set alone does *not* prove that — the predicate branch does. The **setter of `doc+0x40`
is UNKNOWN**, so which direction a given call path runs depends on how the archive was constructed.

## 3. `rd3d.data` — island header

Reader: the parse arm of `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`. Settings block at
`CTerrainIsland+0xa4`.

| field | offset | read at |
|---|---|---|
| GridWidth / GridHeight | `+0x00` / `+0x04` | `0x141c7254a` / `0x141c72560` |
| NodeSize | `+0x08` | `0x141c72576` |
| UnitScale (float) | `+0x0c` | `0x141c72599` |
| MaterialMapWidth/Height | `+0x10` / `+0x14` | `0x141c72ab4` / `0x141c72aca` |
| MaterialIDBlockSize | `+0x18` | `0x141c72ae3` |
| PageSize / TintPageSize | `+0x2c` / `+0x30` | `0x141c72b51` / `0x141c72b96` |
| Min/MaxMeshLevel | `+0x34` / `+0x38` | `0x141c72b67` / `0x141c72b80` |
| NodesPerMeshCluster | `+0x3c` | `0x141c72bac` |
| HeightPageBorderTexels | `+0x44` | `0x141c72bd8` |

`Terrain/Version` must equal **2** or the read aborts (`0x141dd6f79`). Levels: `LevelSizeX/Z` at
`level+0x18/+0x1c`, `NodeSizeWS` at `level+0x20`. `AllNormalMapLevels`→`+0x4c0`,
`TintMapLevels`→`+0x5a0`, `CoarseHeightMap`→`+0x270`.

## 4. Node tree and level document

| fact | value | status |
|---|---|---|
| node record | `0x30` bytes | PROVEN |
| `+0x10 / +0x18 / +0x20` | island* / cluster* / resource* | PROVEN |
| `+0x28 / +0x2a` | MinY / MaxY, **int16 world units** | PROVEN |
| `+0x2c` | packed: x 0..10, z 11..21, level 22..25, HasMesh 26 | PROVEN `0x141dde3ba..3e8` |
| `MinY`/`MaxY` role | **bounds only** — four consumers, all box/AABB tests, none in vertex reconstruction | PROVEN |
| node origin | `cell = (int)(NodeSize*UnitScale) << level`; `x0 = nodeX*cell`; then island matrix | PROVEN `0x141efed20` |
| node index | `LevelSizeX*z + x` | PROVEN `0x141dd9cd5` |

`0x141dde390` is the level document's `Nodes` array record; the `MinYArray`/`MaxYArray`/
`HasMeshArray` arrays are a **redundant optional second encoding** (measured on 1 island: no arrays
present, all document heights `0000`, i.e. a cache the loader overwrites at `0x141dd9dfb`).

## 5. Height pages `.ctt`

Reader: `CHeightPage::DeserializeCTT` `0x141dd11e0`, single caller `0x141dcf9bd`. Chain:
`FUN_141dbe330 → FUN_141dd7c70 → FUN_141dcfb40 → FUN_141f78490 → FUN_141dcf910 → 0x141dd11e0 → FUN_141dd1b30`.

**File wrapper:** `_CTT` + u32(uncompressedSize) + zlib(FileDB document). Strip 8 bytes and inflate
before parsing; `FileDBReader` fails on the wrapper with *"bytesize was larger than bytes left to
read"*. Engine: `_CTT` `0x141dcf963`, u32 `0x141dcf96b`, inflate `0x141dcf99e`.

| field | value | status |
|---|---|---|
| `HeightMap` downsampled | `66×66` (64 + 2 border) on every page | MEASURED 584/584 |
| `Deltas` bands | **3** on every page | MEASURED |
| `QuantBits` | 6 and 7 in the files; band 2's value is **8** (engine table `{6,7,8}` at `0x1451fd3c8`) | PROVEN |
| `ScaleFactor` | 2048 / 1024 / 512 (`0x1451fd3b0`) | PROVEN |
| CPU decode | one instruction: `MOVZX` + `SHL CX,8` + `MOV word` → `page16 = byte << 8` (`0x141dd1a65`) | PROVEN |
| `cNormalScale` | `256.0f / ((1 << mip) * UnitScale)`; `256.0f` at `0x14550de70`, `UnitScale` at `island+0xb0` | PROVEN |

## 6. Mesh `.tmc`

Read path: `0x141ddcbe0` (FileDb_ParseFooter — sets `doc+0x40 = 1` at `1400991f2`) → `0x141ddbe80`
("Meshes") → **`0x141e14700`** → on its LOAD arm **`0x141e280e0`** (`141e14a09`) → `0x141ddecd0`
(per cluster `Indices`/`Vertices`/`UsedMaterialBits`) → `0x141e0ed00` (`GroundObjects`, 0x70-byte
records) → `0x141e1fbe0` → `0x141dea000` (per-field codec).

**Correction — the previously documented chain was wrong.** `0x141e238b0` is a **writer**: it calls
`FileDb_WriteTag` unconditionally at `141e238f7`, and `0x141e14700` reaches it only on its **STORE**
arm (`141e14a44`). The LOAD arm uses `0x141e280e0`. The `0x159b3d5e4` "reference" to `0x141e238b0`
is a `.pdata` entry (dir3 = RVA `0x19a52000`, size `0x3330c0`), so it proves nothing.

Every function in the chain is **direction-polymorphic** on `doc+0x40` (`!= 0` = LOAD, `== 0` =
STORE, proven in `0x1400997c0`). The byte is set by the *constructor*, not the ctor body
(`0x1400982f0` never writes it): LOAD sites are `FileDb_ParseFooter 0x140099120` (`1400991f2`,
`140099314`), the copy-ctor `FUN_1400983e0` (`1400984ac`) and boot `1400e0e76`; STORE sites are
`FUN_14009d090` (`14009d2e7`) and `FUN_141ddcf40` (`141ddd525`). See `docs/anno1800/readers/READER-TMC-DIRECTION.md`.

Vertex is **16 bytes**, copied verbatim (`0x141ddf2dd TEST AL,0xf` / `0x141ddf2e3 SHR RDX,0x4`):

| offset | size | field | format |
|---:|---:|---|---|
| +0x0 / +2 / +4 | 6 | `PositionOS.xyz` | uint16 |
| +0x6 | 2 | texcoord u | uint16 |
| +0x8/9/A | 3 | `NormalWS.xyz` | unorm8; **normal.Y sign = skirt flag** |
| +0xB | 1 | texcoord v low | uint8 |
| +0xC/D/E | 3 | `TangentWS.xyz` | unorm8 |
| +0xF | 1 | texcoord v high | uint8 |

Indices **uint16**. `UsedMaterialBits` **uint32**, default `0xffffffff`. No bounds/centre/radius in a
`.tmc` (0 hits for `MinY`/`MaxY`/`BoxMin`/`BoxMax` across 4 shipped name tables).

## 7. Vertex transform — proven three ways

```hlsl
// functions_terrain_internal.fxh:8
#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))

// functions_terrain.fxh:605
result.x = dot(p.xz, cTrnIslandMatrix0.xy) + cTrnIslandMatrix0.z;
result.z = dot(p.xz, cTrnIslandMatrix1.xy) + cTrnIslandMatrix1.z;
result.y = p.y;
```

Confirmed on the CPU at `0x141dd84f5` (`MULSS` by `[0x14550d480]` = 1/256, `SUBSS` by
`[0x14550de08]` = 128.0) and by `IslandPositionToWS`'s CPU twin `0x141dccb50`. `cTrnUnitScale` is
`island+0xb0` (`141de4f3e`).

**Measured** on 30,554 vertices from 852 filled blocks: `X` and `Z` span **0..4096** (the grid, not
0..65535) — so vertices are **island-absolute**, and `nodeOrigin + u/65535 × nodeSize` is refuted.
`texcoord U` spans 0..65535 (normalised). The final Y is **overwritten** by the height map
(`terrain.fxh:735-755`), so the stored Y never reaches world space; skirt = `NormalWS.w > 0`.

## 8. Terrain constants

| CB | producer | contents |
|---|---|---|
| b0 `cbTerrainRenderParams` | `FUN_141de4da0`, 80 bytes at `+0x30`, uploaded verbatim (`141de50b9/50bd/50c6/50d8`) | `cTrnUnitScale` = `island+0xb0`; `cTrnIslandMatrix0/1` = `island+0x44..0x58`; `cTrnIslandSize` = `GridWidth*UnitScale` |
| b1 `cbTerrainNode` | **UNKNOWN** (agent in flight) | `cTrnChunkOffsetFlip`, `cTrnChunkLevelParams`, `cTrnNormalPageParams`, `cTrnTintPageParams`, `cTrnFading`, `cTrnBakedTexArrayIndex` |

## 9. PropGrid — lives in `rd3d.data`, not `gamedata.data`

Reader `FUN_141efe3b0` (`"PropGrid"` at `0x141efe40c`), called from
`rd3d::CSession::ProcessResource` `0x141dbe188`. Records are **one 0x40-byte struct per element**:

| off | field | type | default |
|---|---|---|---|
| +0x00 | Index | int32 | `0xffffffff` |
| +0x04 / +0x10 / +0x20 | Position / Rotation / Scale | 3 / 4 / 3 floats | Scale **(0,0,0)** |
| +0x2c | Color | 4 floats | (1,1,1,1) |
| +0x3c | AdaptTerrainHeight | byte | 0 |

Index→FileNames is written, not read: `(found-base)/0x20` over the sorted UTF-16 `FileNames`.

## 10. Load order and the command stream

**Proven eager order** (direct call edges, `FUN_1411762d0` — 53 lines, no loop/switch/list):

```
FUN_14072f8c0   map-template loader (scans ".a7tinfo")
  → FUN_1411762d0
      → FUN_140288620    posts opcode 0x81 (3 × u32 payload: WorldSizeX, WorldSizeY, sessionObjectId)
      → FUN_1411763e0    document list → render-job hand-off
      → thunk_FUN_14f8ed6a0   submit
```

**Posting protocol** (three call sites, engine-wide — also used by gameplay):

```c
obj = *(longlong **)(*(longlong *)(DAT_1462d6d58 + 0x70) + tid * 8);
(**(code **)(*obj + 0x30))(obj, <opcode>);   // begin — opcode is an ARGUMENT
(**(code **)(*obj + 0x38))(obj, 4, &word);   // append
(**(code **)(*obj + 0x40))(obj, 0 or 1);     // submit
```

`0x30/0x38/0x40` are **vtable slots, not opcodes**. The object they belong to is a per-thread
**`rd3d::CMessageQueue`**: **0x88 bytes**, vtable `0x1451f1a60` (11 slots), created by `FUN_141c36140`
and allocated `FUN_1443d5968(0x88)` from `FUN_141c43ef0`. `vtable+0x30` begin = `0x141c36620`,
`vtable+0x38` append = `0x141c36680`, `vtable+0x40` submit = `0x141c366e0`; submit only rewrites a
header word in a plain memory buffer. The frame thread (slot 0) drains it in `FUN_141c45f30` and
dispatches through the jump table `0x141c53648` (opcodes `0..0x152`) to
`rd3d::CRenderInterface::Process*`; the island loader posts from slot 9. Drain order is FIFO inside one
queue, and queues are indexed by thread slot, not by insertion order
(`docs/anno1800/readers/READER-COMMAND-STREAM.md` §0-§7).

Known opcodes: `0x81` session-create-terrain (payload `WorldSizeX`, `WorldSizeY`, `sessionObjectId` —
the three reads `141c4b66f` / `141c4b665` / `141c4b65b` in the case body,
`docs/anno1800/readers/READER-COMMAND-STREAM.md` §7), `0x76` regrow, `0x103`. The `0x68`-byte pool at `FUN_141d2c9c0`
is **not** the command-object pool. `PTR_FUN_1450548c8` is the *base* vtable, not the queue class.

## 11. Falsified hypotheses — do not re-try

1. `0x141c63620` is a vtable slot → it is `.pdata` `RUNTIME_FUNCTION` #74,578 of 279,568.
2. `0x159b2c7d4` is a message registration array → same table.
3. `FUN_1411762d0` is a scheduler hub → straight-line dispatcher.
4. `PTR_FUN_1450548c8` is the command item vtable → base class; slot 6 is a float→int helper.
5. `FUN_141d2c9c0`'s 0x68-byte pool is the command-object pool → it is not; the command object is the
   0x88-byte `rd3d::CMessageQueue` above.
5. `_CTT` pages are truncated → they inflate cleanly to the declared size.
6. Vertex XZ is node-relative → measured 0..4096, island-absolute.

## 12. Per-topic documents

`READER-CONTAINER-AND-TINT.md`, `READER-RD3D-HEADER.md`, `READER-NODE-TREE.md`,
`READER-CTTPAGE.md`, `READER-TMC-MESH.md`, `READER-GAMEDATA.md`, `TERRAIN-VERTEX-TRANSFORM.md`,
`DECODED-ISLANDS-STUDY.md`, `ISLAND-READER-CHAIN.md`, `ENGINE-GRAPHICS-SETTINGS.md`.
