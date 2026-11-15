# The engine's `rd3d.data` island header reader

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Why this file exists: `docs/anno1800/island/ISLAND-READER-CHAIN.md` listed `FUN_1411763e0` as "the `rd3d.data`
header reader". That is **wrong**, and the error mattered: it sent the parity work at a function
that never reads a single header field. This document replaces that claim with the functions that
actually do it, field by field, with the instruction that proves each one.

Method: `xref` on the `rd3d.data` literal, then `xref` on every function in the chain, then a
PyGhidra pass that prints, for each field-name literal, the `LEA RDX,[literal]` / `LEA R8,[dest]` /
`CALL` triple. Every address below is an instruction address in `Anno1800.exe`. The decompiled
bodies were cross-read from `corpus\named.c` and `corpus\renderer.c` first (corpus grep before
headless, per AGENTS.md); Ghidra was then used only to pin addresses and to settle the two
direction flags, which the corpus alone cannot settle.

---

## 0. Correction: what `FUN_1411763e0` actually is

`FUN_1411763e0` (`0x1411763e0`…`0x141176658`) is **not** a field reader. It is the hand-off of the
`rd3d.data` **blob** from a document list into a render-engine job:

* it walks the pointer array at `*(this+0x30)`…`*(this+0x38)` and filters each element by
  `element->vtable[8]` returning 0, 3 or 4 (decompiled lines 12–20);
* it casts the survivor with `FUN_144997054` and tests `element->vtable[0x38]`;
* it fetches the member named `rd3d.data` with `FUN_1400927b0(out, element+0x18, L"rd3d.data", 0)`
  — the literal is the **wide** string at the `0x1411764b6` site the task started from;
* it submits `thunk_FUN_14f8ebe50(renderEngine, threadIdx, id, blobPtr, blobSize /*element[1]*/,
  *(byte*)(element+0x38), threadId)` and then notifies `param_3[7]->vtable[0x10]`.

PROVEN: the only `CALL` of `FUN_1411763e0` in the image is `0x141176358` inside `FUN_1411762d0`,
and the only caller of that is `0x140730526` in `FUN_14072f8c0`. The only other reference is
`0x159ae1844` (DATA) — **that is not a vtable slot**: it is entry #48,987 (phase 0, `BeginAddress`) of
the PE exception table (`RUNTIME_FUNCTION`), so it says nothing. The same correction applies to
`ENGINE-PASS-INVENTORY.md:539` / `ENGINE-PRIORITY.md:100`, which count 3 data references to
`RegisterPass`: `0x159b2b8b4` is exception-table entry #74,255, so the real count is 2.

`FUN_140288470` — the second `rd3d.data` hit — is the *setter* half of the same property pair: it
copies the string into `this+0x90` and posts a session-create-terrain command through
`FUN_140288620` (which issues `CRenderInterface` opcodes `0x30`/`0x38`/`0x40` on the per-thread
command buffer at `*(*(DAT_1462d6d58+0x70) + tid*8)`). Caller: `0x14072f611` in `FUN_14072f5c0`.
It reads no header field either.

> **This is the queued mechanism.** Terrain creation is not called directly on the load path: it is
> *posted* to a **per-thread command object** at `*(*(DAT_1462d6d58+0x70) + tid*8)` using the
> engine-wide three-slot protocol:
>
> ```c
> (**(code **)(*obj + 0x30))(obj, <opcode>);        // begin, the opcode is an ARGUMENT
> (**(code **)(*obj + 0x38))(obj, 4, &payload);     // append payload words
> (**(code **)(*obj + 0x40))(obj, 0);               // submit
> // fallback when the per-thread slot is null:
> FUN_141c626a0(DAT_1462d6d58, id, 0x10);
> ```
>
> **Correction:** `0x30`/`0x38`/`0x40` are **vtable slot offsets**, not opcodes. The opcode is the
> argument to `+0x30` (e.g. `0x76` in `rdgs::CRegrowManager::CutTree`, `0x1408d59c0`, corpus
> `named.c:73694`). The same three-slot pattern appears in gameplay code, so it is the generic
> command-post mechanism, not a terrain-specific table. The "sequencer" is therefore a **per-thread
> command stream with argument-carried opcodes** — which is why no dispatch table was ever found:
> there isn't one.

**Consequence:** there is no call chain "`FUN_1411763e0` → field reads". The blob is queued; the
fields are read later, by the island loader, from a *document*, not from that blob pointer.
That is the finding, and it is why the rest of this document starts from
`rd3d::CTerrainIsland::SerializeBinary` instead.

---

## 1. The chain that does read the header

```
FUN_14072f8c0                     (unidentified; 0x140730526 -> FUN_1411762d0)
  └─ FUN_1411762d0                posts session-create-terrain, then:
       └─ FUN_1411763e0           0x141176358   blob hand-off, no field reads
            └─ thunk_FUN_14f8ebe50             render-engine job

FUN_141dbeeb0  per-page island loader   0x141dbefac ┐
FUN_141dbdec0                           0x141dbe0d1 ┘
  └─ rd3d::CTerrainIsland::SerializeBinary   0x141dd6890   (5,073 bytes; own log literal
       │                                                     "rd3d::CTerrainIsland::SerializeBinary",
       │                                                     TerrainIsland.cpp:0x1d4, corpus 317993)
       ├─ 0x141dd6f8d  FUN_141c72510(CTerrainIsland+0xa4, doc)   <- the terrain settings fields
       │     └─ FUN_1400997c0 / FUN_140099ae0 / FUN_140099a40 / FUN_140099720  field accessors
       ├─ 0x141dd6fd0  FUN_141de1aa0(CTerrainIsland+0xf8, GridWidth, GridHeight, NodeSize, UnitScale)
       ├─ 0x141dd6fdf  FUN_141de37e0(CTerrainIsland+0xf8, doc)   <- "NodeSizeWS" + Levels
       │     └─ FUN_141e16c00(doc)                                <- the Levels container
       │           └─ FUN_141de0c00(level, doc)                   <- LevelSizeX/Z, NodeSizeWS,
       │                                                             MinYArray, MaxYArray, HasMeshArray
       ├─ 0x141dd7792  FUN_141dd0700(CTerrainIsland+0x4c0, doc)   <- AllNormalMapLevels
       ├─ 0x141dd77ef  FUN_141dd0700(CTerrainIsland+0x5a0, doc)   <- TintMapLevels
       └─ 0x141dd78b5  FUN_141e13680(CTerrainIsland+0x270, doc)   <- CoarseHeightMap
```

`FUN_141dbeeb0` is the same function `ISLAND-READER-CHAIN.md` already mapped as the per-page loader
(`/normalmaps/`, `/tintmaps/`, `.tmc`), so the header and the page payloads are read by one loader.

### 1.1 Direction: the serializer is bidirectional, and which branch reads

Every accessor in this chain branches on a byte in the document object. Both branches were
disassembled; the read branch is the one the loader takes.

`FUN_1400997c0` — the integer accessor, `0x1400997c0`…`0x140099853`:

```
0x1400997dd  CMP byte ptr [RCX + 0x40],0x0      ; doc+0x40
0x1400997e1  JZ  0x14009982c                    ; ==0 -> WRITE branch
0x1400997fa  CALL 0x1400b1f40                   ; intern the element name -> id
0x140099816  CALL 0x14009c2d0                   ; find the node with that id
0x140099820  CMP dword ptr [RAX],0x4            ; type 4 = int32
0x140099825  MOV EDI,dword ptr [RAX + 0x8]      ; the value
0x140099828  MOV dword ptr [RSI],EDI            ; *field = value      <- THE READ
0x14009982c  CMP R9D,dword ptr [R8]             ; (write branch) skip if == default
0x14009983a  CALL 0x140098e50                   ; emit name+4 raw bytes
```

PROVEN: `doc+0x40 == 0` is *output* (the same branch calls `FileDb_WriteTag` `0x140098f20`, whose
body writes an 8-byte TLV header at `[doc+0x58][doc+0x70]` and bumps the cursor, and
`FUN_1400987a0`, which writes tag+size). `doc+0x40 != 0` is *input*: the value is stored into the
caller's field at `0x140099828`. A missing name or a non-int node leaves `EDI` at `param_4`, i.e.
the element's default is applied (`0x1400997d4 MOV EDI,R9D`).

So in `CTerrainIsland::SerializeBinary` the *binary* branch (`+0x40 == 0`) **writes** the document
and the *text/tree* branch (`+0x40 != 0`) **reads** it.

INFERRED (but not a guess about style — it follows from the data flow): the game's load goes
through the tree branch, because that is the only branch that ever stores into the
`CTerrainIsland` fields; the write branch only reads them. The tree branch needs a node tree keyed
by interned name→id (`0x1400b1f40`, `0x14009c2d0`), which is what the FileDB parser produces from
either an XML document or a parsed binary one. Nothing in the examined code populates
`CTerrainIsland+0xa4` except `FUN_141c72510`'s read branch.

---

## 2. Field table A — the terrain settings block

Base = `CTerrainIsland + 0xa4`. PROVEN at `0x141dd6f86 LEA RCX,[RDI + 0xa4]` /
`0x141dd6f8d CALL 0x141c72510`, with `RDI` = the `CTerrainIsland`. All rows are elements of the
`Terrain` element (see §4). Accessor `FUN_1400997c0` = int32 unless noted.

| # | rd3d element | C type | offset | name literal | name LEA | dest LEA | read CALL |
|---|---|---|---|---|---|---|---|
| 1 | `GridWidth` | int32 | `+0x00` | `0x14514c4e8` | `0x141c72540` | `R8=RCX` | `0x141c7254a` |
| 2 | `GridHeight` | int32 | `+0x04` | `0x14514c4f8` | `0x141c72556` | `0x141c7254f` | `0x141c72560` |
| 3 | `NodeSize` | int32 | `+0x08` | `0x1451e99d8` | `0x141c7256c` | `0x141c72565` | `0x141c72576` |
| 4 | `UnitScale` | **float** | `+0x0c` | `0x1451e9a18` | `0x141c7258f` | `0x141c7257b` | `0x141c72599` → `FUN_140099ae0` |
| 5 | `MaterialMapWidth` | int32 | `+0x10` | `0x1451e9a00` | `0x141c72aaa` | not captured (next LEA `0x141c72ab9` = `+0x14`) | `0x141c72ab4` |
| 6 | `MaterialMapHeight` | int32 | `+0x14` | `0x1451e9a40` | `0x141c72ac0` | `0x141c72acf` | `0x141c72aca` |
| 7 | `MaterialIDBlockSize` | int32, **default 4** | `+0x18` | `0x1451e9a28` | `0x141c72ad9` | `0x141c72ae8` | `0x141c72ae3` |
| 8 | `TintMapWidth` | int32 | `+0x1c` | `0x1451e9a68` | `0x141c72aef` | `0x141c72afe` | `0x141c72af9` |
| 9 | `TintMapHeight` | int32 | `+0x20` | `0x1451e9a58` | `0x141c72b05` | `0x141c72b14` | `0x141c72b0f` |
| 10 | `GritMapWidth` | int32 | `+0x24` | `0x1451e9a88` | `0x141c72b1b` | `0x141c72b2a` | `0x141c72b25` |
| 11 | `GritMapHeight` | int32 | `+0x28` | `0x1451e9a78` | `0x141c72b31` | `0x141c72b40` | `0x141c72b3b` |
| 12 | `PageSize` | int32 | `+0x2c` | `0x1451e9aa8` | `0x141c72b47` | `0x141c72b56` | `0x141c72b51` |
| 13 | `MinMeshLevel` | int32 | `+0x34` | `0x1451e9a98` | `0x141c72b5d` | `0x141c72b6c` | `0x141c72b67` |
| 14 | `MaxMeshLevel` | int32, **default 8** | `+0x38` | `0x1451e9ac8` | `0x141c72b76` | `0x141c72b85` | `0x141c72b80` |
| 15 | `TintPageSize` | int32 | `+0x30` | `0x1451e9ab8` | `0x141c72b8c` | `0x141c72b9b` | `0x141c72b96` |
| 16 | `NodesPerMeshCluster` | int32 | `+0x3c` | `0x1451e9af8` | `0x141c72ba2` | `0x141c72bb1` | `0x141c72bac` |
| 17 | `UsingSplitImageHeightMaps` | **bool** | `+0x40` | `0x1451e9ad8` | `0x141c72bb8` | `0x141c72bc7` | `0x141c72bc2` → `FUN_140099a40` |
| 18 | `HeightPageBorderTexels` | int32 | `+0x44` | `0x1451e9b28` | `0x141c72bce` | `0x141c72bdd` | `0x141c72bd8` |
| 19 | `Flags` | int32 | `+0x4c` | `0x145050ffc` | `0x141c72be4` | `0x141c72bdd` | `0x141c72bee` (derived from instruction lengths) |

Notes, all PROVEN unless marked:

* Row 2's name literal is a *second* copy of the string `GridHeight` at `0x14514c4f8` (hexdump:
  `GridHeight\0`). Ghidra did not define it as a separate string, which is why a `strings` scan
  finds only one `GridHeight`.
* `+0x48` is not touched by this function. UNKNOWN what it holds.
* `UnitScale` is the only float in the block and it is read by a *different* accessor
  (`FUN_140099ae0`, `0x140099ae0`), with `XMM3 = 0` as the default (`0x141c72589 XORPS XMM3,XMM3`).
  The read branch of `FUN_140099ae0` also handles type 8 (a fixed-point angle) — irrelevant for
  `UnitScale`, but it means "float" here is proven by the call, not by the type tag.
* `NodeSize` is an **integer**: `FUN_141de1aa0` divides with `DIV` on the raw dword
  (`uVar5 = (param_2 & 0xffffffff) / param_4`, corpus `renderer.c` 309783, with `param_4` = the
  `NodeSize` argument loaded at `0x141dd6fb5`).
* `UnitScale` is a **float multiplier**: `0x141dd6fa7 MOVSS XMM0,[RDI + 0xb0]` feeds
  `(float)GridWidth * UnitScale * 2 + 1` for the coarse height map (corpus 318011–318014).

---

## 3. Field table B — `Levels`

`Levels` is a container element (name literal `0x1451f6bb4`, six chars, hexdump `Levels\0`), looked
up in the read branch at `0x141de384f`. Its children are read by `FUN_141e16c00` →
`FUN_141de0c00` per level.

| field | C type | offset | name literal | name LEA | dest | read CALL |
|---|---|---|---|---|---|---|
| `Levels/None/NodeSizeWS` (per level) | int32 | level `+0x20` | `0x145201e60` | `0x141de19b4` | `param_1 + 4` (longlong*) | `0x141de19be` |
| `Levels/None/LevelSizeX` | int32 | level `+0x18` | `0x145201df0` | `0x141de1988` | `param_1 + 3` (longlong*) | `0x141de1992` |
| `Levels/None/LevelSizeZ` | int32 | level `+0x1c` | `0x145201e70` | `0x141de199e` | `(longlong)param_1 + 0x1c` | `0x141de19a8` |
| `NodeSizeWS` (level manager) | int32 | manager `+0x08` | `0x145201e60` | `0x141de380e` | `param_1 + 1` (undefined8*) | `0x141de3818` |

Level record stride is `0x28`; `LevelSizeX`, `LevelSizeZ`, `NodeSizeWS` sit at `+0x18/+0x1c/+0x20`
of it. PROVEN by the writer `FUN_141de1aa0`, which stores the three values into exactly those
slots: corpus `renderer.c` 309830 `*(uint*)(plVar7+3) = uVar4`,
309831 `*(uint*)((longlong)plVar7+0x1c) = uVar6`, 309832 `*(int*)(plVar7+4) = (int)uStack_68`,
with `lVar13 += 0x28` per iteration (309881).

`FUN_141de1aa0` also proves what the three mean:

```
uVar5   = GridWidth  / NodeSize                 ; nodes in X        (309783)
uVar10  = GridHeight / NodeSize                 ; nodes in Z        (309784)
uStack_68 = (float)NodeSize * UnitScale         ; NodeSizeWS        (309786)
uVar1   = log2_table_lookup(max(uVar5,uVar10)) + 1   ; level count  (309792-309802)
per level: level+0x18 = uVar4, level+0x1c = uVar6, level+0x20 = NodeSizeWS
uVar4 = (uVar4 + 1) >> 1;  uVar6 = (uVar6 + 1) >> 1;  uStack_68 *= 2   (309877-309879)
```

So `LevelSizeX/Z` are **node counts at that level** (ceil-halved per level), `NodeSizeWS` is that
level's node size **in world units** and doubles per level. The level count is a `log2` table
lookup (`uVar1 = *(int*)(&DAT_1451f5790 + idx*4) + 1`, `idx = (x*0x7c4acdd) >> 27` on the smeared
power of two) — INFERRED as `floor(log2(max(nodesX,nodesZ))) + 2`; the table at `0x1451f5790` was
not read. The `+1` inside the halving is a ceiling division (the instruction is `uVar4 + 1 >> 1`
on an unsigned dword) — INFERRED but unambiguous for non-zero sizes.

`FUN_141de0c00` also carries three per-level arrays, all sized `LevelSizeX * LevelSizeZ`:

| element | reader | address |
|---|---|---|
| `MinYArray` | `FUN_141e0f080(param_2,"MinYArray",&uStack_d0)` | corpus `renderer.c` 309645 |
| `MaxYArray` | `FUN_141e0f080(param_2,"MaxYArray",&uStack_68)` | corpus 309646 |
| `HasMeshArray` | `FUN_1402b66a0(param_2,"HasMeshArray",&plStack_a8)` | corpus 309647 |

`HasMeshArray` is a **bitmap, one bit per node**, row-major with `LevelSizeX` nodes per row and a
32-bit word stride `iStack_98`; the bit is taken from bit 26 of the node record's packed dword:
corpus 309625–309633 (`uVar10 = 1 << (iVar23 & 0x1f)`, `(*(uint*)(lVar21+0x2c) >> 0x1a) & 1`).
The address of the `HasMeshArray` call itself was **not captured** in this pass (corpus line only).

### 3.1 `HasMesh` as a per-node element

`FUN_141dde390` is the **node-record** serializer (record size `0x30`):

| element | C type | node offset | name literal | name LEA | read CALL |
|---|---|---|---|---|---|
| `HasMesh` | bool | bit 26 of `+0x2c` | `0x145201da0` | `0x141ddeb5e` | `0x141ddeb68` → `FUN_140099a40` |
| `MinY` | int16, default `-999` | `+0x28` | `0x145201db0` | not captured | not captured (corpus 307775) |
| `MaxY` | int16, default `-999` | `+0x2a` | `0x145201da8` | not captured | not captured (corpus 307776) |
| `IndexCount` / `VertexCount` | int32 | gate: bit 26 of `+0x2c` clear | `0x145201d90` | not captured | not captured (corpus 307788–307789) |
| `BoxMin` / `BoxMax` | float4 | fallback for `MinY`/`MaxY` | — | — | not captured (corpus 307801, 307804) |

PROVEN for `HasMesh`: `0x141ddeb5a LEA R8,[RBP + 0x77]` / `0x141ddeb5e LEA RDX,[0x145201da0]` /
`0x141ddeb68 CALL 0x140099a40` (bool accessor), then the read branch folds it into the packed dword
at `0x141ddeb78`–`0x141ddeb8a` (`(HasMesh & 1) << 4`, shifted into bits 22–25/26 of `node+0x2c`).
`node+0x2c` packing (PROVEN, corpus 307426–307431): bits 0–10 = X, 11–21 = Y, 22–25 = level,
26 = HasMesh.

**Not established:** which document `FUN_141dde390` serves. Its only callers are
`0x141e1fc8c`/`0x141e1fcc2` in `FUN_141e1fc60`, and I did not follow that path to a document.
For the `rd3d.data` header the per-level `HasMeshArray` bitmap (§3) is the one on the read path.

---

## 4. Field table C — the other `Terrain` children

Base = `CTerrainIsland` (`RDI` inside `0x141dd6890`). All addresses are inside
`rd3d::CTerrainIsland::SerializeBinary`.

| element | C type | destination | name literal | name LEA | read site |
|---|---|---|---|---|---|
| `Terrain` (the container) | tag | — | `0x145075338` | `0x141dd6b9b` | `0x141dd6b8c CALL FileDb_SelectChunk`; write side `0x141dd6ba5 FileDb_WriteTag` |
| `Version` | int32, must be **2** | — | `0x145050318` | `0x141dd6be9` | `0x141dd6f79 CMP R14D,0x2` / `0x141dd6f7d JNZ 0x141dd7c2b` |
| `MaterialSetFileName` | UTF-16 string | `+0x2b8` | `0x1452013d8` | `0x141dd7016` | `0x141dd7020 CALL FileDb_ReadStringField` |
| `MaterialIDs2` | array | `+0x1c8` | `0x1452013c8` | `0x141dd7036` | `0x141dd7040 CALL FUN_1400978b0` |
| `MaterialAlphas2` | array | `+0x1e0` | `0x1452013b8` | `0x141dd704c` | `0x141dd7056 CALL FUN_1400978b0` |
| `TintsMap` | 2-D map (w,h,count,data) | `+0x1f8` | `0x1452013a8` | `0x141dd7065` | `0x141dd706f CALL FUN_141e0e820` |
| `GritMap2` | 2-D map (w,h,count,data) | `+0x220` | `0x145201418` | `0x141dd707b` | `0x141dd708b FUN_140099350` → `FUN_141e27820` |
| `SlushMap` | 2-D map | `+0x248` | `0x145201408` | `0x141dd70e1` | `0x141dd70eb CALL FUN_141e0e820` |
| `ActiveMap` | array | `+0x298` | `0x1452013f8` | `0x141dd70f7` | `0x141dd7101 CALL FUN_1402b66a0` |
| `Tints` | array | local → `+0x208` | `0x1452013ec` | `0x141dd7129` | `0x141dd713d CALL FUN_140245120` |
| `GritMap` | array | local → `+0x230` | `0x145201460` | `0x141dd73b0` | `0x141dd73ba CALL FUN_141e0e820` |
| `AllNormalMapLevels` | page-level list | `+0x4c0` | `0x145201448` | `0x141dd7764` (select) / `0x141dd7779` (write tag) | `0x141dd7792 CALL FUN_141dd0700` |
| `TintMapLevels` | page-level list | `+0x5a0` | `0x145201438` | `0x141dd77c5` | `0x141dd77ef CALL FUN_141dd0700` |
| `CoarseHeightMap` | 2-D uint16 map | `+0x270` | `0x145201428` | `0x141dd7887` (select) / `0x141dd789c` (write tag) | `0x141dd78b5 CALL FUN_141e13680` |

**The `Version` gate is load-bearing.** In the read branch the function compares the parsed value
against 2 and aborts the whole header read if it differs:

```
0x141dd6f73  CMP byte ptr [RSI + 0x40],0x0   ; writing?
0x141dd6f77  JZ  0x141dd6f83                  ; yes -> skip the check
0x141dd6f79  CMP R14D,0x2
0x141dd6f7d  JNZ 0x141dd7c2b                  ; read & Version != 2 -> return without reading
0x141dd6f86  LEA RCX,[RDI + 0xa4]             ; settings block
0x141dd6f8d  CALL 0x141c72510
```

`R14D` is the value read from `Version` (`0x141dd6baa MOV R14D,0x2` seeds 2, but the read path
**always** overwrites it at `0x141dd6ef5 MOV R14D,[RAX + 0x8]`). **Correction (2026-11-07): the default
is not 2.** Every failure arm writes `R14D = R13D`, and `0x141dd6b68 XOR R13D,R13D` makes `R13D` zero:

```
0x141dd6ecb  MOV R14D,R13D   ; Version name not found
0x141dd6ee3  MOV R14D,R13D   ; node lookup failed
0x141dd6ef0  MOV R14D,R13D   ; node type != 4
```

So a `Terrain` chunk with **no `Version`** carries 0 into `0x141dd6f79 CMP R14D,0x2` / `JNZ` and
`SerializeBinary` returns **false** (`0x141dd7c2b XOR AL,AL`). `Version` is **required and must be
exactly 2**; only the *write* arm keeps the seeded 2.

### 4.1 Sizes the engine derives from the settings block (all PROVEN in the same function)

| quantity | expression | evidence |
|---|---|---|
| `MaterialIDs2` count | `(MaterialMapWidth / MaterialIDBlockSize)^2` | corpus 317972–317974: `uVar32 = *(uint*)(this+0xb4)` (= settings `+0x10`), `uVar20 = uVar32 / *(uint*)(this+0xbc)` (= settings `+0x18`), `FUN_140096ac0(this+0x1c8, uVar20*uVar20)` |
| `MaterialAlphas2` count | `MaterialMapWidth^2` | corpus 317975: `FUN_140096ac0(this+0x1e0, uVar32*uVar32)` |
| `CoarseHeightMap` dims | `(int)(GridWidth*UnitScale)*2+1` × `(int)(GridHeight*UnitScale)*2+1` | corpus 318011–318014, stored to `this+0x270`/`+0x274` at 318053–318054 |
| coarse-map sample | `round(Height * DAT_14550de70)` with `DAT_14550de70` as the scale, sampled at `x*DAT_14550d700`, `y*DAT_14550d700` | corpus 318075–318085 |

These are the checks the viewer never runs: they are how the engine validates a document's own
material/tint maps against `GridWidth/UnitScale`.

---

## 5. The squared distances (the `+0x94/+0x9c/+0xd4` question)

### 5.1 Where they are

`CEngineSettings + 0x90` is one quality-tier record of 22 floats. `FUN_141c72190` fills it and then
computes the squared companions. Linear values are the even slots, squares the odd ones:

| field | linear | squared | squaring instruction |
|---|---|---|---|
| `ViewDistance` | `+0x90` | `+0x94` | `0x141c723e2 MOVSS XMM0,[R15]` / `0x141c723e7 MULSS XMM0,XMM0` / `0x141c723eb MOVSS [R15+0x4],XMM0` |
| `ObjectViewDistance` | `+0x98` | **`+0x9c`** | `0x141c723f1` / `0x141c723f7` / `0x141c723fb MOVSS [R15+0xc],XMM1` |
| `ClusterStartDistance` | `+0xa0` | `+0xa4` | `0x141c72401` / `0x141c72407` / `0x141c7240b` |
| `ClusterViewDistance` | `+0xa8` | `+0xac` | `0x141c72411` / `0x141c72415` / `0x141c72419` |
| `LOD0..LOD4` | `+0xc0..+0xd0` | **`+0xd4..+0xe4`** | `0x141c7241f`…`0x141c72469` (five `MOVSS`/`MULSS`/`MOVSS` triples, `[R15+0x30..0x40]` → `[R15+0x44..0x54]`) |

`R15 = CEngineSettings + 0x90`; the reads `MOVSS XMM0,[R15+0x30]` at `0x141c7241f` are the linear
`LOD0` at `+0xc0`, confirming the base. The read sites are
`0x141c721b8` (`ViewDistance`), `0x141c721cb` (`ObjectViewDistance`), `0x141c721de`,
`0x141c721f4`, `0x141c72207`, `0x141c7221a`, `0x141c7222d`, `0x141c72240`,
`0x141c72252` (`LODDistances`) — all inside `FUN_141c72190`.

`+0xb4` (`DClusterCacheSizeFactor`), `+0xb8` (`MinimumObjectSizeInPixels`) and `+0xbc`
(`PropFadeDistanceMultiplier`) are **not** squared anywhere.

### 5.2 The gate is the *read* direction, not "the binary path"

```
0x141c723d5  CMP byte ptr [RDI + 0x91],0x0
0x141c723dc  JZ  0x141c7246f          ; +0x91 == 0 -> skip the squaring
0x141c723e2  ... five MOVSS/MULSS/MOVSS triples ...
```

`doc+0x91` is the document's **direction** flag, and this is settled by the accessor itself
(`FUN_140090960`, `0x140090960`):

* `+0x91 == 0` → `FUN_14008b120` **writes the element name** through the stream object at
  `doc+0x138` (`0x14008b120`: `CALL [*plVar2+0x10](stream, name, len)`), then `FUN_14008bb90`
  formats the float with `FUN_140050d00(&str, DAT_14504cbd0, (double)*param_3)` and writes it.
  That is text output.
* `+0x91 != 0` → `FUN_14008bb90` takes the matched node's text at `[node+0x10]`, calls
  `FUN_1443f3c8c` (strtod) and stores `*param_3 = (float)…`. That is input.

So `+0x91 != 0` is **read**, and the squaring runs on the read path — i.e. **on every load**.

### 5.3 Answer

1. **Storage:** `CEngineSettings+0x94` (ViewDistance²), `+0x9c` (ObjectViewDistance²), `+0xa4`,
   `+0xac`, and `+0xd4..+0xe4` (LOD0²..LOD4²). Consumers read them *as squares*: `0x141da6dbf
   MOVSS XMM6,[RAX+0x9c]` then `0x141da6dc7 DIVSS XMM6,[RAX+0xbc]` (OV² / the linear multiplier);
   `0x141e50380` compares a squared distance against the five floats at `+0xd4` and against
   `+0x9c` (`fVar7 = *(float*)(DAT_1462bc5e8 + 0x9c)`, `fVar6 = fVar7 - 10000.0`).
2. **Does the XML/binary path recompute them?** There is no "XML path" that skips the squaring.
   The gate is read-vs-write, and loading is a read, so **the squares are always recomputed on
   load** — for all five tiers, because `FUN_141c352e0` loops the five `QualityLevelN` blocks
   (`0x141c35339 MOV R12D,0x5`) and calls `FUN_141c72190` at `0x141c35416`.
3. **Does the rd3d/island path recompute them?** **No.** `CTerrainIsland::SerializeBinary` reads
   its own settings block at `CTerrainIsland+0xa4` and never references the settings singleton.
   `FUN_141c72510` (the whole island settings reader) contains no reference to `DAT_1462bc5e8`.
4. **Is anything left stale?** The only case where the squares are not written is the write path,
   which is irrelevant to rendering. And the constructor `FUN_141c720f0` (`0x141c720f0`) — reached
   from `FUN_141c34cd0` (`0x141c34cd0`), itself called at `0x141c3f810` from
   `rd3d::CRenderEngine::Create` (`0x141c3f7b0`) — writes *consistent* pairs, so even a record that
   is never read has correct squares:
   `+0x90=800.0f`/`+0x94=640000.0f` (`0x44480000`/`0x491c4000`), `+0x98=800`/`+0x9c=640000`,
   `+0xa0=200`/`+0xa4=40000`, `+0xa8=800`/`+0xac=640000`, and `+0xc0..+0xd0 = 20/60/140/200/400`
   with `+0xd4..+0xe4 = 400/3600/19600/40000/160000`. All PROVEN from the immediates in
   `FUN_141c720f0` (corpus `renderer.c` 65311–65332).

**Therefore `docs/anno1800/engine/ENGINE-GRAPHICS-SETTINGS.md` §4 is wrong** on two counts: `+0x91` does not
"select the binary config path", and the XML/tree path does not leave stale squares. The viewer's
decision to square the parsed linear values is **correct** and matches the engine; the
"stale-square quirk" should be retired, not preserved.

### 5.4 Scan behind the "nothing else writes them" claim

I enumerated **all 144 references** to the `CEngineSettings` singleton `0x1462bc5e8` in the image
(`session.xrefs_to`) and walked 14 instructions forward from each. Result: no store to the squared
slots `+0x94/+0x9c/+0xa4/+0xac/+0xd4…+0xe4` on that object (the linear slots are filled through
the field pointer by `FUN_140090960`, so they never appear as literal displacements). The 17
store-shaped hits are all stack slots (`[RSP+…]`) or other objects (`[RBX+0xa8]`, `[RDI+0xc0]`,
`[RBP+0x98]`). The only writer of the squared offsets is `0x141c723e2`–`0x141c72469`. Limitation:
the window is 14 instructions, which is sound here because every use site reloads the singleton
from its RIP-relative slot (`MOV RAX,[0x1462bc5e8]`) rather than keeping it in a register across a
long range.

---

## 6. What the viewer currently does differently

`src\IslandEditor.Viewer\Terrain\Terrain.cs`, `TerrainHeader.Read` (lines 292-340) reads
`Terrain/GridWidth`, `GridHeight`, `NodeSize`, `PageSize`, `NodesPerMeshCluster`, `UnitScale`,
`MinMeshLevel`, `TintPageSize`, `HeightPageBorderTexels`, then every `Terrain/Levels/None` node's
`LevelSizeX`/`LevelSizeZ`/`NodeSizeWS`, then `Terrain/Levels/None/HasMeshArray/bits`. The material
map's own `MaterialIDBlockSize` and dimensions are read by `TerrainMaterialMap`; `CoarseHeightMap` by
`PropTerrainHeight`; `MaterialIDs2`/`MaterialAlphas2` by `TerrainMaterialMap` and uploaded to the
per-pixel shader.

Against §2–§4:

| # | difference | engine evidence |
|---|---|---|
| 1 | **No `Version` check.** The engine refuses a `Terrain` whose `Version` is present and ≠ 2. | `0x141dd6f79 CMP R14D,0x2`, `0x141dd6f7d JNZ` |
| 2 | **`MaxMeshLevel` not read.** The engine reads it with default 8. | `0x141c72b76`, `0x141c72b80` |
| 3 | **`UsingSplitImageHeightMaps` not read** (bool). | `0x141c72bb8`, `0x141c72bc2` |
| 4 | **`Flags` (`settings+0x4c`) not read.** | `0x141c72be4` |
| 5 | **`MaterialMapWidth/Height`, `TintMapWidth/Height`, `GritMapWidth/Height` from the `Terrain` block are not used**; the material map is sized from its own decoded `MaterialIDBlockSize` and packed arrays (`TerrainMaterialMap.cs:18,26,103`), so the engine's cross-check that `MaterialIDs2` is `(MaterialMapWidth/MaterialIDBlockSize)^2` and `MaterialAlphas2` is `MaterialMapWidth^2` is not reproduced. | `0x141c72aaa`…`0x141c72b3b`; corpus 317972–317975 |
| 6 | **`TintsMap`, `GritMap` (the non-`2` variant), `SlushMap`, `ActiveMap` and `Tints` are not read.** `MaterialSetFileName`, `MaterialIDs2`, `MaterialAlphas2`, `GritMap2` and `CoarseHeightMap` are read (`TerrainMaterialColors.cs:211-217`, `TerrainMaterialMap`, `PropTerrainHeight.cs:49`). | §4 table |
| 7 | **`HasMesh` is collapsed to a per-level boolean.** The engine has a per-node `HasMesh` (bit 26 of `node+0x2c`) and derives the per-level `HasMeshArray` bitmap from it; the viewer takes `bits[i].Any(!=0)`. Per-node granularity is lost. | `0x141ddeb68`; corpus 309625–309633 |
| 8 | **`Levels` is matched by literal path `Terrain/Levels/None`.** The engine iterates the container's children positionally (`FUN_141e16c00` → `FUN_141de0c00`). Same result only while the viewer's `FileDbDocument` keeps naming repeated children `None`; if the tag id ever differs the viewer silently yields zero levels. | `0x141de384f` (name lookup), `0x141e16c00` |
| 9 | **`LevelSizeX/Z` are trusted as stored.** The engine also derives them (`GridWidth/NodeSize`, ceil-halved per level) and would produce different values for a document whose stored sizes disagree. | corpus 309783–309878 |
| 10 | Agreement worth keeping | |
| | `NodeSize` as `int`, `UnitScale` as `float` | `0x141c72576` (int accessor) vs `0x141c72599` (`FUN_140099ae0`) |
| | the nine field names and their element paths | §2 rows 1–3, 12, 16, 4, 13, 15, 18 |
| | `Terrain` as the container name | `0x145075338` |

---

## 7. UNKNOWN / not established

1. **`settings+0x48`** — never touched by `FUN_141c72510`. Its type and element name are unknown;
   the neighbouring `+0x4c` is `Flags`, so `+0x48` is probably a second flag/short, but I did not
   prove it and will not guess.
2. **The address of the `HasMeshArray` / `MinYArray` / `MaxYArray` calls** inside `FUN_141de0c00`.
   The field→offset mapping is proven from the decompiled body (corpus 309645–309647) but the
   instruction addresses were not captured. The `HasMesh` bit provenance *is* proven
   (`0x141ddeb68`, and corpus 309625–309633 for the bitmap).
3. **Which document `FUN_141dde390` (per-node records with `HasMesh`) serves.** Its callers are
   `0x141e1fc8c`/`0x141e1fcc2` in `FUN_141e1fc60`; that path was not followed. For `rd3d.data` the
   per-level arrays are the ones on the read path.
4. **`FUN_14072f8c0`** (the caller of `FUN_1411762d0`, i.e. the top of the blob hand-off) is not
   identified. It is not the island loader.
5. **Whether the render-engine job that receives the blob (`thunk_FUN_14f8ebe50`) re-parses
   `rd3d.data` itself.** `thunk_FUN_14f8ebe50` is a thunk into the `0x14f8…` library region and was
   not decompiled. This is the one remaining way the blob could reach a second header reader.
6. **`thunk_FUN_14f8ed6a0` / `FUN_1400927b0` internals.** `FUN_1400927b0` is inferred to be
   "fetch member by name" from its argument shape (`out, obj, L"rd3d.data", 0`) and its use; it was
   not decompiled. Marked INFERRED.

Scans performed: `strings`-based `xref` for every field name (45 names, whole image);
`xref` on 13 functions in the chain; `xrefs_to` on the settings singleton (144 refs, 14-instruction
windows); full disassembly of `FUN_1400997c0`, `FUN_141c72510` head, and `FUN_141c72190` tail.
Not performed: P-code/emulation of the accessors, and a byte-pattern scan of `.text` for
`MULSS`-then-`MOVSS` sequences outside the singleton windows.

## Field map — island+0xa4 … +0xf3, tag by tag (PROVEN)

`CTerrainIsland_ReadRd3dHeader 0x141c72510` reads these tags into the island object in this order.
It is called from exactly one site, `0x141dd6f8d` inside `CTerrainIslandSerializeBinary 0x141dd6890`.
The same 0x50-byte block is also copied wholesale from the render-message 0x84 payload by
`CreateTerrainIslandPageTextures 0x141dd5f60` (`0x141dd5f8d MOVUPS [RCX+0xa4],XMM0` and five more
stores, through `+0xf3`).

| island | tag | note |
|---|---|---|
| +0xa4 | `GridWidth` | |
| +0xa8 | `GridHeight` | |
| +0xac | `NodeSize` | |
| +0xb0 | `UnitScale` | float; `WorldSize = GridWidth * UnitScale` |
| +0xb4 | `MaterialMapWidth` | |
| +0xb8 | `MaterialMapHeight` | |
| +0xbc | `MaterialIDBlockSize` | |
| +0xc0 | `TintMapWidth` | |
| +0xc4 | `TintMapHeight` | |
| +0xc8 | `GritMapWidth` | |
| +0xcc | `GritMapHeight` | |
| +0xd0 | `PageSize` | |
| +0xd4 | `TintPageSize` | |
| +0xd8 | `MinMeshLevel` | quadtree floor, `0x141de224d` |
| +0xdc | `MaxMeshLevel` | quadtree ceiling, `0x141de2253` |
| +0xe0 | `NodesPerMeshCluster` | |
| +0xe4 | `UsingSplitImageHeightMaps` | byte; forces LOD floor 0 (`0x141de2240`) |
| +0xe8 | `HeightPageBorderTexels` | |
| +0xf0 | `Flags` | |

**Not header fields.** `+0x44…+0x58`, `+0x468/+0x46c/+0x470`, `+0x51c`, `+0x528`, `+0x6a8`, `+0x6b0`
have no writer in `.text` that takes the island as destination from the header, so they cannot be
derived from `GridWidth`/`PageSize`. `+0x468…` is filled by `CTerrainIsland_SetSubsurfaceFrom
0x141ddb400` (`0x141ddb62e/0x141ddb63f/0x141ddb650`) from accumulated page data; `+0x6a8/+0x6b0` are
texture objects created in `0x141ddba60` (`0x141ddbbf4/0x141ddbc1f`). If the viewer needs
`+0x51c`/`+0x528`, it logs `RenderOmission` rather than computing them.
