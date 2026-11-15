# `cbTerrainNode` (b1, register space 3) — who fills it

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **the producer is found.** It is `FUN_141de4da0`, the *same* function that fills
`cbTerrainRenderParams` (b0). The b1 block is staged at `pass+0xd0` and uploaded with
`[*+0x48](obj, ptr, 0x3c)` / `[*+0x38](obj, 0x3c)` — size **0x3c (60 bytes)**, not 0x50, which is
why the earlier search for the b0 pattern missed it.

Everything below was read at instruction level in project `ghproj_anim`
(`info --no-strings` → `verdict OK`, sha256 `c323fd6b…`, 272,536 functions).
Image base `0x140000000`.

---

## 1. Block layout (from the shipped shader)

`shaders-src/data/shaders/include/constants_terrain.fxh:41-49`. HLSL cbuffer packing rules give:

| member | b1 byte offset | size |
|---|---|---|
| `cTrnChunkOffsetFlip` | `+0x00` | 16 |
| `cTrnNormalPageParams` | `+0x10` | 12 (x,y,z) |
| `cTrnChunkLevelParams` | `+0x1c` | 4 |
| `cTrnTintPageParams` | `+0x20` | 16 |
| `cTrnFading` | `+0x30` | 8 |
| `cTrnBakedTexArrayIndex` | `+0x38` | 4 |

Total 60 = `0x3c`, which is exactly the size passed to the upload slot. That is the
independent confirmation that this 60-byte block *is* b1.

---

## 2. The producer: `FUN_141de4da0` — per node, per frame

```
FUN_141de4c10                       walks the terrain node tree of one view
  141de4d2b CALL FUN_141de4da0(pass, tree_node+0x20, tree_node+0x28, viewIdx, passId)
```

`FUN_141de4c10` (394 B) walks a red-black tree hung off `DAT_1462bc670 + viewIdx*0x10`
(`141de4c3d SHL RBX,0x4`, `141de4c41 ADD RBX,[0x1462bc670]`), gated on `+0x120 != 0`
(`141de4c48`), root pointer at `+0x118`; for every tree node whose chunk vector
`+0x28 != +0x30` it calls
`FUN_141de4da0(param_1, plVar5[4] /*island*/, plVar5+5 /*&chunks*/, param_2, param_3)`
(`141de4d2b`).

`FUN_141de4da0` signature, as read from the body:

| arg | register | is |
|---|---|---|
| `param_1` (`RDI`) | RCX | the terrain pass object (owns b0 at `+0x30`, b1 staging at `+0xd0`) |
| `param_2` (`R15`) | RDX | island — proven by the b0 fill: `+0xb0`→`cTrnUnitScale` (`141de4f3e`), `+0x44/48/4c`→`cTrnIslandMatrix0` (`141de4f96`) |
| `param_3` (`R14`) | R8 | `&node->chunks`, a `std::vector<Chunk*>` at tree-node `+0x28` |
| `param_4` | R9D | view index (0..4) |
| `param_5` | stack | pass id |

Per chunk (`RBX` = `(*param_3)[i]`, `RBP = *(RBX)` = the node record, `RSI = *(RBP+0x20)` = the
node's page/texture-set object) it writes the 60-byte block at `RDI+0xd0`:

```
141de5374  LEA  RBP,[RDI+0xd0]          ; RBP = b1 staging block (RBP is reused: before this
                                        ;   point it held *(chunk+0x00), the node record)
141de51c6  MOVSS XMM6,[0x14550d868]     ; = 1.0f
141de51d0  MOVSS XMM7,[0x14550e1b0]     ; = -1.0f
141de4ef6  XORPS XMM8,XMM8              ; = 0.0f
```

### 2.1 Upload

```
141de55b9  MOV  RBX,[RDI+0x88]          ; the object bound from "cbTerrainNode" (see §7)
141de55c0  TEST byte ptr [RBX+0xe9],0x1 ; needs the dirty/flag bit
141de55ef  MOV  R8D,0x3c                ; size = 60
141de55f5  MOV  RDX,RBP                 ; src = pass+0xd0
141de55fb  CALL qword ptr [RAX+0x48]    ; vtable+0x48 = SetData(obj, src, 0x3c)
141de5609  MOV  EDX,0x3c
141de5611  CALL qword ptr [RAX+0x38]    ; vtable+0x38 = Map(obj, 0x3c) -> write ptr
141de561c  … 141de5676                  ; copy 0x3c bytes (3×MOVUPS + MOVSD + MOV) into
                                        ;   the mapped ptr and into obj+0x48[poolSlot]
141de567d  CALL qword ptr [RAX+0x40]    ; vtable+0x40 = Unmap/commit
141de5686  CALL qword ptr [RAX+0x50]    ; vtable+0x50 = submit
```

Same protocol as b0 at `141de50b9` / `141de50bd` (`R8D = 0x50`) / `141de50c6` / `141de50d8`, only the
size and the object differ. `obj+0xe9 & 1` is the "buffer needs re-upload" bit; `141daf4f0`
(`141de55e7`) is the lazy init/refetch that runs when `obj+0x48+slot*8` is still null.

---

## 3. Member → source → instruction

`RBX` = chunk descriptor, `RBP` = `*(chunk+0x00)` = node record, `RSI` = `*(node+0x20)` = page set.
All stores target `RDI+0xd0` (b1 base).

| b1 member | b1 off | value | source | instruction |
|---|---|---|---|---|
| `cTrnChunkOffsetFlip.x` | `+0x00` | `(float)(int8)chunk+0x08` | chunk `+0x08` | `141de52fb MOVSX R9,[RBX+8]` → `141de537b CVTDQ2PS` → `141de53b8 MOVUPS [RBP],XMM1` |
| `cTrnChunkOffsetFlip.y` | `+0x04` | `(float)(int8)chunk+0x09` | chunk `+0x09` | `141de5300 MOVSX R10,[RBX+9]` → same MOVUPS |
| `cTrnChunkOffsetFlip.z` | `+0x08` | `(chunk+0x0a & 1) ? -1.0f : 1.0f` | chunk `+0x0a` bit 0 | `141de5363 TEST AL,1` / `141de5367 MOVAPS XMM3,XMM7` / `141de536c MOVAPS XMM3,XMM6` → same MOVUPS |
| `cTrnChunkOffsetFlip.w` | `+0x0c` | `(chunk+0x0a & 2) ? -1.0f : 1.0f` | chunk `+0x0a` bit 1 | `141de5357 TEST AL,2` / `141de535b MOVAPS XMM4,XMM7` / `141de5360 MOVAPS XMM4,XMM6` → same MOVUPS |
| `cTrnNormalPageParams.x` | `+0x10` | `(float)(int32)chunk+0x60` | chunk `+0x60` | `141de5531 MOVD XMM1,[RBX+0x60]` / `141de5540 CVTDQ2PS` → `141de5559 MOVSD [RDI+0xe0],XMM1` |
| `cTrnNormalPageParams.y` | `+0x14` | `(float)(int32)chunk+0x64` | chunk `+0x64` | `141de5536 MOVD XMM2,[RBX+0x64]` / `141de5549 CVTDQ2PS` → same `MOVSD` |
| `cTrnNormalPageParams.z` | `+0x18` | raw dword copy of `chunk+0x5c` (no conversion) | chunk `+0x5c` | `141de553b MOVSS XMM0,[RBX+0x5c]` → `141de5561 MOV [RDI+0xe8],EAX` |
| `cTrnChunkLevelParams` | `+0x1c` | `((node+0x2c >> 22) & 0xf) \| ((island+0xe4 != 0) << 4)` | node `+0x2c` bits 22..25, island `+0xe4` | `141de5339 MOV EDX,[RBP+0x2c]`, `141de5344 SHR EDX,0x16`, `141de5347 AND EDX,0xf`, `141de533c MOVZX EAX,[R15+0xe4]`, `141de534a NEG AL`, `141de5350 SBB ECX,ECX`, `141de5352 AND ECX,0x10`, `141de5355 OR EDX,ECX`, `141de537e MOV [RDI+0xec],EDX` |
| `cTrnTintPageParams.x` | `+0x20` | `(float)(int32)chunk+0x8c` | chunk `+0x8c` | `141de540e MOVD XMM0,[RBX+0x8c]` / `141de5416 CVTDQ2PS` / `141de5419 MOVSS [RDI+0xf0],XMM0` |
| `cTrnTintPageParams.y` | `+0x24` | `(float)(int32)chunk+0x90` | chunk `+0x90` | `141de5421 MOVD XMM1,[RBX+0x90]` / `141de5429 CVTDQ2PS` / `141de542c MOVSS [RDI+0xf4],XMM1` |
| `cTrnTintPageParams.z` | `+0x28` | raw dword copy of `chunk+0x88` | chunk `+0x88` | `141de5434 MOV EAX,[RBX+0x88]` / `141de543a MOV [RDI+0xf8],EAX` |
| `cTrnTintPageParams.w` | `+0x2c` | `1.0f` if `chunk+0xa0 != 0` and `(*chunk+0xa0)->vtable[0x10]() != 0`, else `0.0f` | chunk `+0xa0` (tint map) | `141de5440 MOV RCX,[RBX+0xa0]`, `141de544c MOV RAX,[RCX]`, `141de544f CALL [RAX+0x10]`, `141de5456/141de5459` (1.0f, `XMM6`), `141de5463/141de5467` (0.0f, `XMM8`) |
| `cTrnFading.x` | `+0x30` | `t = pageset[0x80 + 4*(3*ox+oz)]`; if `pageset[0x98 + (3*ox+oz)] == 0` then `1.0f - t` | pageset `+0x80` float table, `+0x98` byte table, index `3*ox+oz` | `141de5305 LEA RDX,[R9+R9*2]`, `141de5309 ADD RDX,R10`, `141de530c MOVSS XMM2,[RSI+RDX*4+0x80]`, `141de532a TEST R8B,R8B`, `141de532f SUBSS XMM0,XMM2`, `141de5390 MOVSS [RDI+0x100],XMM2` |
| `cTrnFading.y` | `+0x34` | `(float) pageset[0x98 + (3*ox+oz)]` | pageset `+0x98` byte table | `141de5321 MOVZX R8D,[RDX+RSI+0x98]`, `141de539c MOVD XMM0,R8D`, `141de53ad CVTDQ2PS`, `141de53bc MOVSS [RDI+0x104],XMM0` |
| `cTrnBakedTexArrayIndex` | `+0x38` | raw dword `pageset+0x2c` | pageset `+0x2c` | `141de53c4 MOV EAX,[RSI+0x2c]` / `141de53c7 MOV [RDI+0x108],EAX` |

`ox = (int8)chunk+0x08`, `oz = (int8)chunk+0x09` (the same two bytes as `cTrnChunkOffsetFlip.xy`).

### 3.1 Conditions that zero / skip parts of the block

| condition | effect | instruction |
|---|---|---|
| `passId ∈ {3,4}` (`param_5 - 3 <= 1`) | the whole tint-page block is skipped; `+0x20..+0x2c` keep their previous contents | `141de53d4 ADD EAX,-3`, `141de53d7 CMP EAX,1`, `141de53da JBE 0x141de5480` |
| `island+0xd4 < 2` | tint map unbound and `+0x20..+0x2f` zeroed (`MOVUPS`) | `141de53f2 CMP [R15+0xd4],1`, `141de5402 JBE 0x141de5471`, `141de5471/141de5479` |
| `chunk+0x0c & mask` (mask from quality level: `0x10/0x20/0x40/0x2000`) when `viewIdx == 5` | the chunk is skipped entirely | `141de5269 MOV EAX,[RSP+0x38]`, `141de526d TEST [RBX+0xc],EAX`, `141de5270 JZ` |

Note `141de53b8` is one 16-byte `MOVUPS` for all four `cTrnChunkOffsetFlip` lanes; the lane order
is produced by the shuffle chain `141de5389 SHUFPS …,0xe1` → `141de53a1 …,0xc6` →
`141de53a9 …,0x27` → `141de53b4 …,0x39`, which lands `[R9, R10, flipX, flipZ]`.

---

## 4. Where `chunk+0x08/+0x09/+0x0a` come from — the mirroring quadrant

`FUN_141de1e90` (821 B) is the chunk builder. It is called once per map from
`FUN_141da57b0 @141da590c`:

```
141da5905  LEA RCX,[RBX+0xf8]     ; param_1 = map+0xf8 (chunk-builder state; [param_1] = island)
141da5901  LEA RDX,[RDI+0x48]     ; param_2
141da58fd  LEA R8 ,[RDI+0x60]     ; param_3  (chunk vector at +0x20)
141da58f9  LEA R9 ,[RBX+0x30]     ; param_4
141da590c  CALL FUN_141de1e90
```

Inside it:

```
141de1f70  MOV  BL,0xff                     ; oz = -1
141de1f72  MOVSX ESI,DIL                    ; ox
… loop ox, oz over {-1, 0, +1}
141de1f7f..141de1fb1                       ; quadrant mask test
141de1fa8  AND  EAX,[R13+0xf0]              ; island+0xf0 low nibble = allowed quadrants
141de1fb1  JNZ  0x141de210b                 ; skip this quadrant
141de2100  CALL FUN_141de21d0               ; args: (ox, oz, ox!=0, oz!=0)
```

and the non-mirrored case:

```
141de2195  MOV byte ptr [RSP+0x38],0
141de219a  MOV byte ptr [RSP+0x30],0
141de219f  MOV byte ptr [RSP+0x28],0
141de21a4  MOV byte ptr [RSP+0x20],0        ; args 5..8 = 0,0,0,0
141de21a9  CALL FUN_141de21d0
```

which is reached from `FUN_141de1e90`'s first branch when `(*(byte*)(island+0xf0) & 0xf) == 0`
(no mirrored copies).

The mask encoding, read from `141de1f7f..141de1fa8`:

| bit | meaning |
|---|---|
| 0 (`0x1`) | quadrant `ox = +1` exists |
| 1 (`0x2`) | quadrant `ox = -1` exists |
| 2 (`0x4`) | quadrant `oz = +1` exists |
| 3 (`0x8`) | quadrant `oz = -1` exists |

`FUN_141de21d0` (5,633 B) is the chunk constructor. It allocates 0xB8-byte chunks from the pool
`(**(code**)(*param_3 + 8))(param_3, &count)` (`141de221e` / `141de3056` / `141de3295`) and steps
them with `ADD RDI,0xB8` (`141de30da`, `141de331a`) — **chunk size 0xB8**, proven by the stride
instruction. It writes:

| field | value | instruction |
|---|---|---|
| `chunk+0x00` | node record pointer (`*param_1`-derived cell, see §5) | `141de3390 MOV [RBX],R14` |
| `chunk+0x08` | `(char)param_5` = `ox` ∈ {-1,0,+1} | `141de3398 MOV byte [RBX+0x8],AL` |
| `chunk+0x09` | `(char)param_6` = `oz` ∈ {-1,0,+1} | `141de33a2 MOV byte [RBX+0x9],AL` |
| `chunk+0x0a` bit 0 | `param_7` = `(ox != 0)` | `141de33a5 AND byte [RBX+0xa],0xfe` then `141de33be MOV byte [RBX+0xa],CL` |
| `chunk+0x0a` bit 1 | `param_8` = `(oz != 0)` | same `141de33be` (`… & 0xfd \| param_8*2`) |
| `chunk+0x0c` | dword; copied from a stack dword, later tested as a bitmask. Type not established | `141de33c5 MOV [RBX+0xc],EAX` |
| `chunk+0x10`, `+0x14/18`, `+0x1c`, `+0x20/24`, `+0x28` | 9 floats (AABB / patch geometry) | `141de33cb`, `141de33d0`, `141de33da`, `141de33e0`, `141de33e5` |
| `chunk+0x30` | parent chunk | `141de33fd MOV [RBX+0x30],RCX` |
| `chunk+0x5c` | 0 | `141de337f MOV [RBX+0x5c],ESI` |
| `chunk+0x60..0x67` | 0 | `141de335f MOV qword [RBX+0x60],RAX` |
| `chunk+0x88` | 0 | `141de3382 MOV [RBX+0x88],ESI` |
| `chunk+0x8c..0x93` | 0 | `141de3367 MOV qword [RBX+0x8c],RAX` |

So, at instruction level:

```
cTrnChunkOffsetFlip.x = (float)(int8)ox          ox ∈ {-1,0,+1}
cTrnChunkOffsetFlip.y = (float)(int8)oz          oz ∈ {-1,0,+1}
cTrnChunkOffsetFlip.z = (ox != 0) ? -1.0f : 1.0f
cTrnChunkOffsetFlip.w = (oz != 0) ? -1.0f : 1.0f
```

There is **no** cell-size or cell-index arithmetic in this path. The values are the *quadrant
signs* of the mirrored-island layout, and `terrain.fxh:158-180` (`ApplyIslandMirroring`) consumes
them as `posOS.xz += patchOffset.xy * realIslandSize.xy` with `realIslandSize = cTrnIslandSize -
cTrnUnitScale` — i.e. `ox/oz` are whole-island multiples, not cell coordinates. The patch size
`(cellSize << level) * unitScale` is only used by `FUN_141de1e90` for the AABB visibility test
(`141de1f65 MULSS XMM10,[R13+0xb0]`), never stored into b1.

The earlier hypothesis that these bytes are chunk/cell indices is therefore **falsified** by
`141de1e90`'s loop bounds (`ox, oz ∈ {-1,0,1}`) and by `FUN_141de21d0`'s argument mapping.

---

## 5. The four objects involved

| object | proven fields |
|---|---|
| **pass** (`RDI`) | `+0x18` = b0 object (`cbTerrainRenderParams`), `+0x20/+0x28` = subsurface/vegetate textures, `+0x30..0x7f` = b0 block (0x50), `+0x88` = b1 object (`cbTerrainNode`), `+0x90/+0x98/+0xa0/+0xa8/+0xb0/+0xb8/+0xc0/+0xc8` = texture bindings, `+0xd0..0x10b` = b1 block (0x3c) |
| **chunk** (`RBX`, 0xB8 B) | `+0x00` node, `+0x08/+0x09` patch offset x/z, `+0x0a` flip bits, `+0x0c` dword bitmask, `+0x30` parent, `+0x38..0x50` 4 children, `+0x58` child count, `+0x5c` normal-page size, `+0x60/+0x64` normal-page offset x/y, `+0x70` normal map, `+0x78` height map, `+0x80` granularity map, `+0x88` tint-page size, `+0x8c/+0x90` tint-page offset x/y, `+0xa0` tint map |
| **node record** (`RBP`, `*(chunk+0x00)`, 0x30 B) | `+0x10` island, `+0x18`, `+0x20` page set, `+0x28/+0x2a` cell X/Z (shorts), `+0x2c` packed `cellX:11 \| cellZ:11<<11 \| level:4<<22 \| 0x4000000` |
| **page set** (`RSI`, `*(node+0x20)`) | `+0x08/+0x10` page textures, `+0x2c` baked texture-array index, `+0x80` fade-alpha table, `+0x98` fade-type table |

Evidence for the node record layout (it is *not* inferred from neighbours):

* `FUN_141de1aa0` builds it: `141de1d32 MOV qword [RDX+0x10],RAX` (= island, from `*param_1`),
  `141de1d53 MOV dword [RDX+0x2c],EAX` (= `cellX & 0x7ff | (cellZ & 0x7ff) << 0xb | level << 0x16`).
* `FUN_141de5840` reads `param_2+0x10` as the island (`+0xac` cell size, `+0xb0` unit scale,
  `+0x44..0x58` island matrix) and `param_2+0x20` as the page set (`+0x2c` = a pool index that is
  *assigned*, `+0x08`/`+0x10` = page textures).
* `FUN_141de21d0` compares `*(uint*)(cell+0x2c) >> 22 & 0xf` (`141de2dfc`, `141de2e36`) against
  `*(uint*)(island+0xd8)`, i.e. the per-cell LOD against the island's LOD threshold.

`island+0xf0` low nibble = quadrant mask (`141de1fa8`), `island+0xd4` = tint-page enable level
(`141de53f2`), `island+0xe4` = the flag that becomes `cTrnChunkLevelParams` bit 4.

---

## 6. PROVEN / INFERRED / UNKNOWN

**PROVEN**

1. b1 is written by `FUN_141de4da0`, staged at `pass+0xd0`, uploaded with size `0x3c` to
   `pass+0x88` (`141de55b9`, `141de55ef`, `141de55f5`, `141de55fb`, `141de5611`).
2. All 15 scalar members' sources and instructions in §3.
3. `cTrnChunkOffsetFlip.xy` are the mirroring quadrant signs `ox, oz ∈ {-1,0,+1}`, and `.zw` are
   `(ox!=0)?-1:1` / `(oz!=0)?-1:1` (`141de1e90` → `141de21d0 @141de3398/141de33a2/141de33be`).
4. `cTrnChunkLevelParams` = node-record `+0x2c` bits 22..25, plus bit 4 from `island+0xe4`
   (`141de5339`, `141de5344`, `141de5347`, `141de533c`, `141de534a`-`141de5355`, `141de537e`).

**INFERRED**

* The `+0x80` / `+0x98` tables are a 3×3 grid whose centre element is `[1][1]`. The code indexes
  them with the *signed* value `3*ox+oz` (range −4…+4) against base `+0x80` / `+0x98`, which is
  exactly what `float a[3][3]` at `+0x70` / `byte b[3][3]` at `+0x94` compiles to after the `+1`
  offsets fold into the displacement (`+0x70+16 = 0x80`, `+0x94+4 = 0x98`). For a non-mirrored
  island (`ox = oz = 0`) the element read is `+0x80` / `+0x98` either way.
* `chunk+0x5c` / `chunk+0x88` are floats (they are copied as raw dwords with no `CVTDQ2PS`,
  unlike the neighbouring `+0x60/+0x64` and `+0x8c/+0x90` which are int→float converted).

**UNKNOWN**

* The producer of `chunk+0x5c`, `chunk+0x60`, `chunk+0x64`, `chunk+0x88`, `chunk+0x8c`, `chunk+0x90`
  (the two page-param groups). The chunk constructor only **zeroes** them (`141de337f`, `141de335f`,
  `141de3382`, `141de3367`), so they are filled later by the page-streaming code, which was not
  located. Searches performed, all negative:
  - every function in `0x141d00000`–`0x142100000` (9,398 functions) scanned for a single base
    register receiving stores at `[reg+0x88]`, `[reg+0x8c]` **and** `[reg+0x90]` → 26 hits, none in
    the terrain range;
  - same scan for `[reg+0x5c]`, `[reg+0x60]`, `[reg+0x64]` → none;
  - same scan for `{+0x88,+0x8c}` and `{+0x88,+0x8c,+0x08,+0x09,+0x0a}` → only `FUN_141de21d0`;
  - same scan for `{+0xa0,+0x88}`, `{+0xa0,+0x8c}`, `{+0x70,+0x88}`, `{+0x70,+0x8c}` → all hits are
    unrelated structs (verified by dumping their stores: `141de8af0`, `141de6020`, `141ca29a0`,
    `141cd2240` … do not have this layout);
  - whole-corpus text search of `renderer.c` / `named.c` for functions storing both `+0x88` and
    `+0x8c` (53 hits) filtered to those that also store `+0xa0`/`+0x70`/`+0x78`/`+0x80` (49 hits) —
    all are different types.
  A displacement scan cannot see a writer that is handed `&chunk->pageParams` and stores through
  `[reg+0]`, `[reg+4]`, `[reg+8]`; that is the most likely reason for the miss.
* The exact semantic name of `chunk+0x88` vs `chunk+0x5c` (both are the `size` lane of their
  respective page group, one stored raw and one converted).

---

## 7. Binding of the b1 object (context, from the established facts)

`FUN_141de41e0` resolves every shader parameter by name from the pass's parameter tables and
stores the resulting objects into the pass. The b1 lookup:

```
141de4a91  LEA RDX,[0x145201a10]        ; the literal "cbTerrainNode"
141de4a9c  CALL 0x14004f950             ; build the lookup key
141de4b5f  MOV qword ptr [R12+0x88],RSI ; pass+0x88 = the object bound to that name
```

`0x145201a10` holds `63 62 54 65 72 72 61 69 6e 4e 6f 64 65 00` = `"cbTerrainNode"`.
`FUN_141de4da0` then loads that same `pass+0x88` at `141de55b9`. The neighbouring lookups are
`"cbTerrainRenderParams"` (`pass+0x18`), `"cNodeNormalMap"` (`pass+0xb0`), `"cNodeTintMap"`
(`pass+0xb8`), `"cNodeHeightMap"` (`pass+0xc0`), `"cNodeGranularityMap"` (`pass+0xc8`,
`141de4a80`) — matching `constants_terrain.fxh:53-56`.

**Correction to the earlier note:** `141de4a91` is the *string* load, not the store. The store to
`pass+0x88` is `141de4b5f`.

**Do not read the DATA refs as vtables.** `FUN_141de4da0` has DATA refs at `0x159b3b1a8` and
`FUN_141de21d0` at `0x159b3b0e8` / `FUN_141de1e90` at `0x159b3b0ac`. The PE exception table is at
RVA `0x19a52000`, size `0x3330c0`, i.e. VA `0x159a52000`–`0x159d850c0`; all three addresses fall
inside it, so they are `RUNTIME_FUNCTION` entries, not vtable slots. The call edges
(`141de4d2b`, `141de2100`, `141de21a9`, `141da590c`) are what establish the call graph here.

---

## 8. Why the earlier search missed the b1 writer

The b0 pattern is `[*+0x48](obj, pass+0x30, 0x50)` followed by `[*+0x38](obj, 0x50)`. The b1
pattern is the same two slots but with **size 0x3c** and source `pass+0xd0`, ~0x530 bytes later in
the same function (`141de55ef` vs `141de50bd`). A search keyed on `0x50` or on the b0 staging
offset finds b0 and stops. `cTrnChunkOffsetFlip`'s `±1.0f` also *looks* like the `0x3f800000` /
`0xbf800000` immediates that were searched for, but the compiler loaded them once into `XMM6` /
`XMM7` at `141de51c6` / `141de51d0` and then selected them with `MOVAPS`, so no immediate appears
near the store.
