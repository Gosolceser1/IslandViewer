# `.tmc` — the terrain mesh chunk reader, recovered

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Scope: the engine's decode path for a terrain mesh page (`meshes/<lod>/<x>x<y>.tmc`), the
vertex/index layout it yields, the per-chunk metadata, and the page/LOD framing. Written so the
viewer's own mesh decode can be replaced by the engine's logic instead of a hand-written one.

Companion: `docs/anno1800/readers/READER-TMC.md` (document shape and the field table, written earlier). This note
re-derives the decode chain independently, **corrects the entry point the task named**, and adds the
shipped-document name tables and the stride verdict for `Dx12Viewer.cs`.

Every claim is `PROVEN <address> <instruction>` or `INFERRED`/`UNKNOWN`. Where a fact comes from
`docs/anno1800/readers/READER-TMC.md` or a shipped shader that is not in this workspace, it is marked
`CITED, not re-verified`.

Method: corpus first (`%TEMP%\opencode\annore\corpus\renderer.c`,
`range_141dd8000_141de4000.c`), then targeted headless `disasm` / `hex` / `decomp` for the
instructions that carry the proof, then a byte-level scan of the shipped `.tmc` files under
`packages\`. No `.cs` file was modified; the viewer was not run.

---

## 1. Correction: `0x141ddcf40` is the **writer**, not the reader

The task named `FUN_141ddcf40` as the `.tmc` reader. It is the serializer.

`PROVEN 0x141ddd787` — `CALL 0x14009c9a0`, which Ghidra resolves to
`rdsdk__CInOutBinary__WriteToFile`; `RCX = [RBP+0x10]` (a FileDB document being built),
`RDX = [RBP+0x110]` (the path string built by `0x141dde330`), `R8D = 0`. The function builds the
`"Meshes"` tag (`141ddd557 MOV EAX,dword ptr [0x145201c9c]`,
`141ddd561 MOVZX EAX,word ptr [0x145201ca0]`, length `6`), hands the document to the page handler
(`141ddd701 CALL 0x141e14700`, `RCX = page+0x18`), then writes it to disk.

Its only caller is the island save/export routine `FUN_141dbeeb0` (`renderer.c:287368`):

```
if ((param_4 == '\0') || (cVar5 = FUN_141ddcf40(lVar1 + 0x148, param_2), cVar5 != '\0'))
```

with the sibling blocks in the same function gated the same way writing `L"/normalmaps/"`
(`renderer.c:287354`) and `L"/tintmaps/"` (`renderer.c:287362`). `param_4` is the "save meshes"
flag. So `FUN_141ddcf40` is the mesh-page **serializer** in a save that also exports normal maps
and tint maps.

Consequence for the task: the `.tmc` **read** path is `0x141ddcbe0` → `0x141ddbe80` (§2), and the
vertex/index bytes are only ever *copied* (§4). There is no per-vertex decode in the engine.

## 2. The decode path

| address | role | proof |
|---|---|---|
| `0x141ddcbe0` | read entry: parse the file bytes as a FileDB document, hand it to the page handler | `puVar1 = *(longlong **)(param_2 + 0x38);` then `FileDb_ParseFooter(alStack_e8, *puVar1, *(undefined4 *)(puVar1 + 1))` then `FUN_141ddbe80(lVar2, alStack_e8)` with `lVar2 = *(longlong *)(param_2 + 0x58)` |
| `0x141ddbe80` | open the `"Meshes"` node and dispatch the page handler | `141ddbed8 MOV EAX,dword ptr [0x145201c9c]` + `141ddbee1 MOVZX EAX,word ptr [0x145201ca0]` + `141ddbed0 MOV qword ptr [RBP-0x11],0x6` ⇒ `"Meshes"`, 6 chars; name is FNV-1a-hashed and resolved with `FileDb_SelectChunk`; then `FUN_141e14700(page+0x18, doc)` |
| `0x141e14700` | page handler, branches on `doc+0x40`: read arm hashes `"map"`, selects the chunk, resizes the cluster vector and calls `0x141e280e0` per entry; write arm calls `0x141e238b0` | `141e14767 CMP byte ptr [R14+0x40],DIL`; read `141e149f1 CALL 0x141e12730`, `141e14a09 CALL 0x141e280e0`; write `141e14a44 CALL 0x141e238b0` |
| `0x141e280e0` | per-cluster read wrapper: opens the child chunk **`"map"`** and calls `0x141ddecd0` | `141e2810c CALL 0x141ddecd0`; read side `sub_140099350(arg1,"map")` at `0x141e280fd`, write side `FileDb_WriteTag(arg1,"map")` at `0x141e28137` |
| `0x141e238b0` | **write-side** iterator: opens `"map"` with `FileDb_WriteTag` and walks the in-memory cluster array | `FileDb_WriteTag(param_1,&DAT_145202ba4,…)`; loop `uStack_138 < (param_3[1] - *param_3) / 0x60`; record `uStack_138 * 0x60 + base`; per record `FUN_141ddecd0(rec, doc)`; `FileDb_WriteEnd` |
| `0x141ddecd0` | per cluster: `Indices`, `Vertices`, `UsedMaterialBits` | `141ddf302 LEA RDX,[0x1451ec9e8]` (`"Vertices"`), `141ddf353 LEA RDX,[0x145201dc8]` (`"UsedMaterialBits"`), `FUN_141cf8770(doc,&DAT_1451ea450=…"Indices",cluster+0x10,…)` |
| `0x141e0ed00` | per cluster: the `GroundObjects` child | `FUN_14004f950(auStack_28,"GroundObjects")`, `FileDb_SelectChunk`, count `*(uint*)(*(node+0x90 - 0x10) + 0x28)`, stride `0x70`, per record `FUN_141e1fbe0(doc)` |
| `0x1400997c0` | the 4-byte integer attribute accessor used by the mesh pages | see §6 |

The read path therefore does **not** pass through `0x141e238b0`: `0x141ddbe80` calls
`0x141e14700`, whose read arm calls `0x141e280e0` per cluster. `0x141e238b0` is the write-side
iterator over the in-memory cluster array (`docs/anno1800/readers/READER-TMC-DIRECTION.md` §3 has the full
instruction-level argument).

In-memory cluster record = **0x60 bytes** (`0x141e238b0` loop above). Field offsets that are
serialised: `+0x10` `Indices` vector (24 B: begin/end/capacity), `+0x28` `Vertices` vector (24 B),
`+0x40` `UsedMaterialBits` (4 B, `141ddf349 LEA R8,[R14 + 0x40]`), `+0x48` `GroundObjects` vector
(24 B, `141ddf362 LEA R8,[R14+0x48]`). The remaining bytes are runtime state and are never written
to or read from the file.

## 3. Container framing

* Plain **FileDB version 2**, no container, no compression: shipped pages start at offset 0 with
  `02 00`. (`CITED docs/anno1800/readers/READER-TMC.md` §1 — 26 of 26 pages of `moderate_3rdparty06_01`; not
  re-measured here.)
* Nodes are selected **by name hash**, never by comparing strings at read time: the reader builds
  the literal, FNV-1a's it (`0x100000001b3`, offset `0xcbf29ce484222325`) and resolves the tag id
  from the document's own name table (`0x141ddbe80`, `0x141dde390`, `0x141ddecd0` all repeat this
  idiom).
* A name that is not in the document's tag table ⇒ tag id `0xffffffff` ⇒ `return 1` with nothing
  loaded. A page without a `"Meshes"` tag is silently skipped.
* Attribute block layout used by the accessors: `[+0x0] uint32 byte size`, `[+0x4] uint32 tag id`,
  `[+0x8] payload`. `PROVEN 0x1400997c0`: `if ((piVar3 != 0) && (*piVar3 == 4)) param_4 = piVar3[2];`
  and the writer `FUN_140098e50(doc, name, 4, value)`.

### 3.1 What a shipped page actually contains (measured here)

The FileDB name table sits at the end of the file. Extracted with a byte scan (Latin-1, NUL
separators) from the shipped pages under `packages\`:

| file | bytes | tag names | attribute names |
|---|---:|---|---|
| `moderate_3rdparty06_01/meshes/2/0x0.tmc` | 828,347 | `GroundObjects`, `map`, `Meshes` | `RotationsY`, `Coverages`, `FileName`, `ID`, `Vertices`, `Indices`, `PositionsXZ`, `UsedMaterialBits`, `height`, `width` |
| `moderate_3rdparty06_01/meshes/7/0x0.tmc` | 78,236 | `GroundObjects`, `map`, `Meshes` | `Vertices`, `Indices`, `UsedMaterialBits`, `height`, `width` |
| `colony03_a01_01/meshes/0/0x0.tmc` | 21,622 | `GroundObjects`, `map`, `Meshes` | `Vertices`, `Indices`, `UsedMaterialBits`, `height`, `width` |
| `colony01_m_06/meshes/0/0x0.tmc` | 65,736 | `GroundObjects` only | `width`, `Indices`, `height`, `Vertices`, `UsedMaterialBits` |

Notes that follow from this measurement:

* The stable attribute set of a mesh page is exactly
  **`Vertices`, `Indices`, `UsedMaterialBits`, `height`, `width`**, plus `GroundObjects` as a child
  and the ground-object attributes `FileName`, `ID`, `PositionsXZ`, `RotationsY`, `Coverages` in
  pages that place objects.
* `"None"` occurs **0 times** in all four name tables. The cluster children are *unnamed* (tag id
  1); `None` is the FileDB parser's placeholder for an empty name, not file content.
* `IndexCount`, `VertexCount`, `HasMesh`, `MinY`, `MaxY`, `BoxMin`, `BoxMax`, `LevelSizeX`,
  `LevelSizeZ`, `NodeSizeWS` occur **0 times** in these name tables. They belong to a different
  document type (the node tree, §7.3) and must not be looked for in a `.tmc`.
* `colony01_m_06/meshes/0/0x0.tmc` has **no `Meshes` and no `map` tag name**. Provenance is not
  established — a FileDB round-trip (which drops unnamed tags) would produce exactly this — so this
  is reported as a measurement, not as a shipped variant. Either way the engine and the viewer both
  skip such a page (the name hash misses, §3).

## 4. Vertex layout — **16 bytes**, and it is opaque to the reader

### 4.1 The stride

`PROVEN 0x141ddecd0`, read branch (`0x141ddf2db`..`0x141ddf2fb`):

```
141ddf2db  MOV EAX,dword ptr [RAX]     ; attribute byte length
141ddf2dd  TEST AL,0xf                 ; length must be a multiple of 16
141ddf2df  JNZ  0x141ddf2bb            ; otherwise leave the cluster's vertex vector empty
141ddf2e1  MOV EDX,EAX
141ddf2e3  SHR RDX,0x4                 ; element count = length / 16
141ddf2e7  LEA RCX,[R14 + 0x28]        ; cluster->vertices
141ddf2eb  CALL 0x1400d6c40            ; resize(count)
141ddf2f0  MOV R8D,dword ptr [RBX]     ; length
141ddf2f3  LEA RDX,[RBX + 0x8]         ; attribute payload
141ddf2f7  MOV RCX,qword ptr [R14 + 0x28]
141ddf2fb  CALL 0x1443d82b0            ; memcpy(length)  -- the whole blob, no field access
```

Write branch, same rule (`0x141ddf32b`..`0x141ddf336`):

```
141ddf32b  MOV R9,qword ptr [R14 + 0x28]
141ddf32f  MOV R8,qword ptr [R14 + 0x30]
141ddf333  SUB R8,R9
141ddf336  AND R8D,0xfffffff0          ; length & ~0xf
```

Corroboration in the byte-accounting helper `0x141ddc1a0`: indices are charged
`(end-begin >> 1) * 2` (2-byte elements) and vertices `(end-begin) & ~0xf`.

**The reader never touches a vertex field.** `cluster+0x28` is written exactly twice: once to
`resize` and once as the `memcpy` source. The field order is therefore the consumer's — the shipped
vertex shader — not the reader's.

### 4.2 The layout (shader-proved, `CITED, not re-verified`)

`data/shaders/include/terrain.fxh:482-487` and
`data/shaders/include/functions_terrain_internal.fxh:8-10`, as recorded in `docs/anno1800/readers/READER-TMC.md` §4.
Those files are not in this workspace, so the per-field split below is **not** re-derived here; the
*stride* and the *opacity* are (above), and they are the parts that constrain the viewer.

```
struct VSInputTerrain {
    VTX_UINT4 PositionOS : COLOR(0);   // [Position-x, Position-y, Position-z, Texcoord-u]
    float4    NormalWS   : COLOR(1);   // [Normal-x, Normal-y, Normal-z, Texcoord-v low byte]
    float4    TangentWS  : COLOR(2);   // [Tangent-x, Tangent-y, Tangent-z, Texcoord-v high byte]
};
```

| offset | size | field | format | components | decode |
|---:|---:|---|---|---|---|
| `+0x0` | 2 | `PositionOS.x` | `uint16` | 1 | `x · cTrnUnitScale` |
| `+0x2` | 2 | `PositionOS.y` | `uint16` | 1 | `raw / 256 − 128` world units |
| `+0x4` | 2 | `PositionOS.z` | `uint16` | 1 | `z · cTrnUnitScale` |
| `+0x6` | 2 | `PositionOS.w` | `uint16` | 1 | texcoord u, `u / 65535` |
| `+0x8` | 1 | `NormalWS.x` | `unorm8` | 1 | `b/255 · 2 − 1` |
| `+0x9` | 1 | `NormalWS.y` | `unorm8` | 1 | `b/255 · 2 − 1`; **sign before decode = is-skirt flag** |
| `+0xA` | 1 | `NormalWS.z` | `unorm8` | 1 | `b/255 · 2 − 1` |
| `+0xB` | 1 | `NormalWS.w` | `uint8` | 1 | texcoord v, **low** byte |
| `+0xC` | 1 | `TangentWS.x` | `unorm8` | 1 | `b/255 · 2 − 1` |
| `+0xD` | 1 | `TangentWS.y` | `unorm8` | 1 | `b/255 · 2 − 1` |
| `+0xE` | 1 | `TangentWS.z` | `unorm8` | 1 | `b/255 · 2 − 1` |
| `+0xF` | 1 | `TangentWS.w` | `uint8` | 1 | texcoord v, **high** byte |

**Total stride = 16 bytes. No floats, no packed half, no snorm anywhere in a `.tmc` vertex.**
`v = (low + high·256) · 255 / 65535`; skirt flag from `normal.Y < 0` before the `abs`
(`terrain.fxh:552-554`).

### 4.3 Verdict on the viewer's 44-byte terrain vertex — **refuted as a file format**

`src\IslandEditor.Viewer\Terrain\Terrain.cs:20-26` declares `TerrainVertex`
`{ Vector3 Position; Vector3 Color; Vector2 TintUV; Vector3 Normal; }` = 44 B, and
`Dx12Viewer.cs:2450-2455` binds it as `POSITION R32G32B32_FLOAT @0`, `COLOR R32G32B32_FLOAT @12`,
`TEXCOORD R32G32_FLOAT @24`, `NORMAL R32G32B32_FLOAT @32`.

* The engine's file stride is **16** (PROVEN §4.1). 44 is not a `.tmc` stride and cannot be: 16 is
  enforced by `TEST AL,0xf` / `SHR RDX,0x4`, and 44-byte records would fail that test for every
  count that is not a multiple of 4.
* 44 is the viewer's **GPU expansion**, and it carries data the file does not contain at all
  (`Color` is a CPU-computed bake result; `TintUV` is recomputed from world position, §8).
* The engine's own GPU input-layout stride was **not located** — see UNKNOWN 1. What *is* proven is
  that the engine uploads the 16 bytes verbatim (§4.1), which is only consistent with an IA layout
  of stride 16.

### 4.4 Verdict on the viewer's 56-byte prop vertex

`Dx12Viewer.cs:2572-2580` = `POSITION @0`, `NORMAL @12`, `TEXCOORD @24`, `TANGENT @32`,
`BINORMAL @44` = 56 B, i.e. 14 floats, matching `RdmMesh.RdmVertex`
(`Position, Normal, Uv, Tangent, Bitangent`). Props do **not** come from `.tmc` — `RdmMesh.cs:13`
reads the vertex stride from the `.rdm` file's own format descriptors, so 56 is likewise a viewer
GPU expansion, not an engine stride. Out of scope for this reader; no `.tmc` claim depends on it.

## 5. Index format

`PROVEN` — **16-bit, little-endian, per-cluster**.

* Element width: `0x141ddc1a0` charges `(end - begin >> 1) * 2` bytes. `0x141ddecd0` reads
  `Indices` through the shared helper `0x141cf8770` (`renderer.c:154327-154351`), which is the
  **`uint16` array accessor** — `PROVEN`:

  ```
  154343  if ((puVar3 != 0) && ((*puVar3 & 1) == 0)) {   // odd byte count -> attribute dropped
  154344      FUN_1401b85a0(param_3, *puVar3 >> 1);       // resize(count = bytes / 2)
  154345      FUN_1443d82b0(*param_3, puVar3 + 2, *puVar3);  // memcpy(bytes)
  154349  param_3[1] = *param_3;                          // else: leave the vector empty
  ```

  Note the contrast with `Vertices`: the index accessor validates `& 1` (2-byte element) and the
  vertex path validates `& 0xf` (16-byte element). Two different element widths, two different
  guards, same file.
* Indices are **local to their cluster**: each cluster carries its own `Vertices` and its own
  `Indices`, and the deserialiser resizes that cluster's own vector from that attribute's size.
  Nothing in the reader rebases indices.
* Primitive topology is **not set by the reader** — it copies the buffer opaquely. Triangle list is
  `INFERRED`: the recorded totals for all 26 shipped pages of `moderate_3rdparty06_01` are
  692,730 B = 346,365 indices = 3 × 115,455, and the per-cluster counts recorded with `--doc-tree`
  are 144 indices (= 48 triangles) and 272 vertices (= 17 × 16 bytes), each consistent with the
  respective element width. A strip would not produce an exact multiple of 3 across 26 pages.
  `CITED docs/anno1800/readers/READER-TMC.md` §8; not re-measured.

## 6. Per-chunk metadata

### 6.1 `UsedMaterialBits` — **uint32, optional, default `0xffffffff`**

`PROVEN 0x141ddecd0` (`0x141ddf349`..`0x141ddf35d`):

```
141ddf349  LEA R8,[R14 + 0x40]         ; &cluster->usedMaterialBits
141ddf34d  MOV R9D,0xffffffff          ; default
141ddf353  LEA RDX,[0x145201dc8]       ; "UsedMaterialBits"
141ddf35d  CALL 0x1400997c0            ; 4-byte int accessor
```

and `PROVEN 0x1400997c0` (decompiled in full):

```
if (doc+0x40 == 0) { if (default != *value) FUN_140098e50(doc, name, 4, value); }   // write
else { id = lookup(name); blk = attr(id); if (blk && *blk == 4) *value = blk[2]; }  // read
```

so the attribute is written as exactly 4 bytes **only when it differs from `0xffffffff`**, and on
read the block size must be exactly 4 or the default is kept. Stored at cluster `+0x40`.

Bit meanings: **UNKNOWN**. The mask is 32 bits and the name says "used material bits", but no
consumer was found — see UNKNOWN 2. Do not assume bit *i* is material *i* without a reader that
indexes it.

### 6.2 `GroundObjects`

`PROVEN 0x141e0ed00` (read branch): the child is selected by name, its element count comes from the
FileDB block header `*(uint *)(*(node+0x90 - 0x10) + 0x28)`, and the in-memory records are
**0x70 bytes** each (`(lVar5 - lVar6) / 0x70`, `uVar7 * 0x70`), one `FUN_141e1fbe0(doc)` call per
record. The write branch is `0x141e162e0`
(`FileDb_WriteTag(param_1,"GroundObjects",…)`).

Its attributes are the ground-object ones measured in §3.1: `FileName`, `ID`, `PositionsXZ`,
`RotationsY`, `Coverages`. `PositionsXZ` is read by the engine at `renderer.c:315008`
(`FUN_140a76b90(param_2,"PositionsXZ",param_1 + 0x28)`); `RotationsY` and `Coverages` have **no
name reference** in the corpora searched. The 0x70-byte record layout is **UNKNOWN** (UNKNOWN 4).

### 6.3 Chunk bounds / centre / radius — **do not exist in a `.tmc`**

Measured (§3.1): `MinY`, `MaxY`, `BoxMin`, `BoxMax`, `IndexCount`, `VertexCount`, `HasMesh` occur
**0 times** in the name tables of all four shipped pages examined. The engine reader `0x141ddecd0`
reads exactly three attributes per cluster, and `0x141e238b0` reads no per-cluster header at all.
So a `.tmc` chunk carries **no bounds, no centre and no radius**; anything the viewer needs must be
computed from the vertices, which is what `Terrain.cs` does (`TerrainChunk.Min/Max`, `Center`).

Those field names *do* exist, but in the **node-tree document** (§7.3), which is not a `.tmc`.

## 7. LOD and page coordinate framing

### 7.1 File name → (level, x, y)

`PROVEN 0x141dde330` (`0x141dde34f`..`0x141dde377`), a 5-argument function
`f(out, prefix, a, b, c)` whose varargs are placed as `arg0 = prefix`,
`arg1 = c` (`141dde365 MOV R9D,[RSP+0x80]`), `arg2 = a` (`141dde360 MOV [RSP+0x20],R8D`),
`arg3 = "x"` (`141dde354 LEA RAX,[0x1452018e4]`), `arg4 = b` (`141dde34f MOV [RSP+0x30],R9D`),
against the format at `0x145201d38` (`141dde370 LEA RDX,[0x145201d38]`):

```
"%ls%d/%d%s%d.tmc"  ->  <prefix><c>/<a>x<b>.tmc
```

`0x1452018e4` is `"x"` (bytes `78 00`), `0x145201d60` is `"/meshes/"` (UTF-16LE). Both callers pass
`(x, y, level)`, so the path is

```
<root>/meshes/<level>/<x>x<y>.tmc
```

* `0x141dde330(out, "/meshes/", iVar16, iVar15, uVar12)` inside `0x141ddcf40`, where `iVar16` is
  the inner loop over `piVar1[0]` (x), `iVar15` the outer loop over `piVar1[1]` (y) and `uVar12` the
  index into the per-level record array (`page+0x48`, stride `0x28`).
* `0x141dde030(page, x, y, level, immediate)` — `FUN_1400537f0(…,"%ls%d/%d%s%d.tmc", prefix,
  param_4=level, param_2=x, "x", param_3=y)`.

The same triple is what a loaded chunk object stores: `+0xc` = x, `+0x10` = y, `+0x14` = level
(`0x141ddc8f0`: `FUN_1400537f0(auStack_60,L"%ls%d/%d%s%d.tmc",prefix,*(u32*)(lVar2+0x14),
*(u32*)(lVar2+0xc),"x",*(u32*)(lVar2+0x10))`; the destructor `0x141dde190` clears the grid slot at
`level*0x28 + …`).

The directory index is therefore the **LOD level**, and `<x>x<y>` is the page index inside that
level. This is a per-level page set, not a mip chain: one file per (level, x, y).

### 7.2 Page index → world space

The `.tmc` itself stores no origin. Two independent inputs give the framing:

* **From the file**: the vertex position *is* the grid coordinate — `PositionOS.x/z` are the raw
  island-grid integers (`x · cTrnUnitScale`), so a page's world extent is implied by its own
  vertices. The engine never needs a page origin for the mesh itself.
* **From shipped `rd3d.data`**: `Terrain/NodesPerMeshCluster` and
  `Terrain/Levels/None/NodeSizeWS`, so a mesh page spans
  `NodesPerMeshCluster · NodeSizeWS(level)` world units. `CITED docs/anno1800/archive/HARDCODE-SWEEP.md:45-46`,
  `docs/anno1800/island/ISLAND-PAGES.md:235`; `Terrain.cs:172-176` (`PageWorld`) already uses exactly this.
* **Engine-side counterpart of the same numbers**: the node-tree serializer `0x141de0c00` writes
  `"LevelSizeX"` (`FUN_140099720(param_2,"LevelSizeX",param_1 + 3,0)`), `"LevelSizeZ"` (`+0x1c`)
  and `"NodeSizeWS"` (`FUN_1400997c0(param_2,"NodeSizeWS",param_1 + 4,0)`), and indexes its node
  array as `(LevelSizeX·row + col) · 0x30 + base` — i.e. **0x30-byte nodes**, one per grid cell.

### 7.3 The node tree (not a `.tmc`, but the culling metadata that a `.tmc` lacks)

`0x141de0c00` maintains, per grid node (`0x30` bytes):

| offset | field | instruction |
|---:|---|---|
| `+0x28` | `MinY` (int16) | `*(undefined2 *)(lVar21 + 0x28) = …` |
| `+0x2a` | `MaxY` (int16) | `*(undefined2 *)(lVar21 + 0x2a) = …` |
| `+0x2c` bit 26 | `HasMesh` | `& 0xfbffffff` then `| uVar16 << 0x1a` |

and serialises them as `"MinYArray"`, `"MaxYArray"`, `"HasMeshArray"` — **bit arrays**, one bit per
node. This is where "which page has geometry" and "vertical extent" live. `0x141dde390` is the
serializer for the same node shape at page granularity: it reads **only** `+0x28`, `+0x2a` and
`+0x2c` of its object and writes `"MinY"` (`+0x28`), `"MaxY"` (`+0x2a`, default `0xfffffc19` = −999)
and `"HasMesh"`, plus two small attributes `"z"` (`0x145050a00`, bytes `7a 00`) and `"l"`
(`0x145201d34`, bytes `6c 00`). The 32-bit word at `+0x2c` is packed as (`0x141dde390`, read side
`uVar18 >> 0xb & 0x7ff` / `>> 0x16 & 0xf` / `>> 0x1a & 1`, write side
`(((hasMesh << 4 | l) << 0xb | z) << 0xb) | bits0_10` with `& 0xf8000000` preserved):

| bits | field | width |
|---|---|---|
| `0..10` | unnamed, written as a separate 4-byte value (`FUN_1400987a0` / `FUN_140099560`) | 11 |
| `11..21` | `"z"` | 11 |
| `22..25` | `"l"` | 4 |
| `26` | `"HasMesh"` | 1 |
| `27..31` | preserved (`& 0xf8000000`) | 5 |

**This is not the `.tmc` format** — none of `z`, `l`, `MinY`, `MaxY`, `HasMesh` appears in any
shipped `.tmc` name table (§3.1). Do not implement them as `.tmc` fields.

## 8. Comparison with the viewer's decoder

Files: `src\IslandEditor.Viewer\Terrain\Terrain.cs` (mesh build), `NuggetVertexCodec.cs` (vertex decode),
`Dx12Viewer.cs` (GPU layout), `PropModels.cs` / `RdmMesh.cs` (props).

**Agreements** — keep these:

1. Stride **16** and count `bytes / 16` (`Terrain.cs:492-498`, `NuggetVertexCodec.Stride`) — matches
   `0x141ddf2dd` / `0x141ddf2e3`.
2. Index element **2 bytes**, `count = bytes / 2` (`Terrain.cs:572-577`) — matches
   `(end-begin >> 1) * 2`.
3. Indices treated as **cluster-local** and rebased by `baseVertex` (`Terrain.cs:541,582`) — matches
   "each cluster resizes its own vector".
4. Per-level page sets, no mip chain (`Terrain.cs` iterates levels) — matches §7.1.
5. Page span `NodesPerMeshCluster · NodeSizeWS(level)` from shipped `rd3d` — matches the engine's
   `LevelSizeX/NodeSizeWS` pair (§7.2).

**Differences** — concrete, each with its evidence:

| # | viewer | engine | evidence |
|---|---|---|---|
| 1 | **44-byte** GPU vertex: `POSITION@0`, `COLOR@12`, `TEXCOORD@24`, `NORMAL@32` | file stride **16**; bytes uploaded verbatim | `Terrain.cs:20-26`, `Dx12Viewer.cs:2450-2455` vs `141ddf2dd`, `141ddf2fb` |
| 2 | **32-bit** indices (`uint[]`, `baseVertex + value`) | **16-bit** per cluster | `Terrain.cs:33,582` vs `141ddc1a0` `>>1*2` |
| 3 | all clusters of all pages merged into **one** vertex+index buffer | one buffer set per **cluster** (0x60-byte record owns its own vectors) | `Terrain.cs:541-583` vs `141ddecd0` `LEA RCX,[R14+0x28]` |
| 4 | **tangent decoded then dropped** (viewer bakes world-space normals, no TBN) | tangent is a real vertex attribute (`COLOR(2)`) and the shader consumes it | `Terrain.cs:1123` vs `terrain.fxh:482-487` (CITED) |
| 5 | `TintUV` **recomputed** as `Position.XZ / atlasWorld` | texcoord comes from the packed `u` (`+0x6`) and `v` (`+0xB`/`+0xF`) bytes | `Terrain.cs:564` vs §4.2 |
| 6 | skirt flag **inferred** by duplicate-XZ/lower-height detection ("shipped pages carry no skirt flag") | skirt flag is the **sign of normal.Y before decode** | `Terrain.cs:542-568` vs `terrain.fxh:552-554` (CITED) |
| 7 | tangent **normalised** in `NuggetVertexCodec.Decode` | shader does not normalise the tangent | `NuggetVertexCodec.cs:92,108-112` vs `terrain.fxh:565,568-572` (CITED) |
| 8 | clusters selected by the literal path `"Meshes/map/None"` | walks **all** children of the `map` tag (`(end-begin)/0x60`), names never compared | `Terrain.cs:476` vs `141e238b0` |
| 9 | `Meshes.width` / `Meshes.height` are **not** read by the render path; `MeshPage.DeclaredWidth/Height` exist only on the document model | **never read** by any engine code found; the reader counts `map` children instead | `MeshPage.cs:46-52` vs §3.1 + `141e238b0` |
| 10 | vertex byte length must be `% 16 == 0`, else the page is skipped with a message | same rule, but the cluster is silently left empty (`JNZ` to the clear path) | `Terrain.cs:492-496` vs `141ddf2df` |
| 11 | `UsedMaterialBits` not consumed at all in the render path | read into cluster `+0x40`, 4 bytes, default `0xffffffff` | §6.1 |

Differences 1, 2, 3, 5, 6, 7 are GPU/CPU-expansion choices and are legitimate viewer engineering;
they should be *labelled* as viewer formats rather than presented as engine layouts. Differences
4, 8, 9, 11 are places where the viewer either discards engine data (4, 11) or relies on a
document detail the engine does not require (8, 9).

`PropModels.cs` / `RdmMesh.cs` are a different reader (`.rdm`, stride read from the file's own
format descriptors, `RdmMesh.cs:13`). The 56-byte prop vertex is a viewer GPU expansion of
`RdmVertex`'s 14 floats and has no `.tmc` counterpart.

## 9. PROVEN / INFERRED / UNKNOWN

### PROVEN (address + instruction)

| claim | proof |
|---|---|
| `0x141ddcf40` writes the `.tmc` (it is the serializer) | `141ddd787 CALL 0x14009c9a0` = `rdsdk__CInOutBinary__WriteToFile` |
| read entry parses a FileDB and dispatches the page handler | `0x141ddcbe0`: `FileDb_ParseFooter(...)` → `FUN_141ddbe80(...)` |
| the page node is `"Meshes"` | `141ddbed8` + `141ddbee1` + `141ddbed0` (len 6) |
| the cluster array is `"map"`, records **0x60** bytes | `0x141e238b0`: `FileDb_WriteTag(…,0x145202ba4,…)`, `(param_3[1]-*param_3)/0x60` |
| **vertex stride 16**, count `len/16`, opaque copy | `141ddf2dd TEST AL,0xf`, `141ddf2e3 SHR RDX,0x4`, `141ddf2fb memcpy` |
| vertex blob written as `len & ~0xf` | `141ddf336 AND R8D,0xfffffff0` |
| **index element 2 bytes**, odd length drops the attribute | `0x141ddc1a0` `(>>1)*2`; `0x141ddecd0` → `0x141cf8770` `& 1` |
| `UsedMaterialBits` = 4-byte int at cluster `+0x40`, default `0xffffffff`, omitted when equal | `141ddf349`/`141ddf34d`/`141ddf353`/`141ddf35d`; `0x1400997c0` `*piVar3 == 4`, `FUN_140098e50(…,4,…)` |
| `GroundObjects` = child node, **0x70**-byte records | `0x141e0ed00` `(lVar5-lVar6)/0x70`, per record `FUN_141e1fbe0` |
| path = `meshes/<level>/<x>x<y>.tmc` | `141dde34f`..`141dde377` + format at `0x145201d38` + `"x"` at `0x1452018e4` |
| shipped `.tmc` attribute set | byte scan of the name table, §3.1 |
| `"None"` is not in the file | 0 occurrences in 4 shipped name tables |
| no bounds/centre/radius in a `.tmc` | 0 occurrences of `MinY`/`MaxY`/`BoxMin`/`BoxMax` in 4 shipped name tables |

### INFERRED

1. **Index topology = triangle list.** The reader never sets topology; the divisibility-by-3 of the
   26-page total is the only evidence (CITED). A draw-call proof was not found.
2. **The vertex field split** (§4.2). Forced by the engine's opaque copy plus the shipped shader;
   the shader source itself is not in this workspace, so the file:line citations are CITED.
3. **`UsedMaterialBits` semantics** — "mask of material slots" is a reading of the name only.
4. **Engine GPU input-layout stride = 16.** Follows from the verbatim upload; the IA descriptor was
   not located.
5. **`height`/`width` are 4-byte ints** — CITED `--doc-tree`; no engine code names them, so the
   width is not code-proved.
6. **Page world span** `NodesPerMeshCluster · NodeSizeWS(level)` — shipped `rd3d` data (CITED).

### UNKNOWN (what was tried)

1. **~~The engine's GPU input layout for the terrain mesh.~~ PARTLY RESOLVED 2026-11-08 — element
   sizes yes, DXGI enum no.** The earlier "RESOLVED" text below contradicted itself (16-byte
   position + two 16-byte float4 = 48 B, against a proven 16-byte stride), so it is replaced.

   What is proven, on both sides:

   - the element is **16 bytes** — `141ddf2dd TEST AL,0xf` / `141ddf2e3 SHR RDX,0x4` (§4.1), and
     the shipped technique declares `VertexLayout = NuggetsVertex` (`terrain_baking.fx:1085/1099`);
   - the registry entry is `NuggetsVertex = C4u_C4c_C4c` (`engine-vertex-formats.tsv`, `.rdata
     0x145f245a0`), consumed at `0x141d4cf01` (loop bound `0x141d4cf62 cmp r9d,0x19`, format read
     at `0x141d4d01e`);
   - `data/shaders/include/terrain.fxh:482` declares three elements:

   ```hlsl
   struct VSInputTerrain
   {
       VTX_UINT4 PositionOS : COLOR(0);   ///< [Position-x, Position-y, Position-z, Texcoord-u]
       float4    NormalWS   : COLOR(1);   ///< [Normal-x, Normal-y, Normal-z, Texcoord-v low byte]
       float4    TangentWS  : COLOR(2);   ///< [Tangent-x, Tangent-y, Tangent-z, Texcoord-v high byte]
   };
   ```

   16 = **8 + 4 + 4**, so `C4u` is 4 unsigned components in 8 bytes (uint16 each) and each `C4c`
   is 4 × unorm8 in 4 bytes. The decode macro is
   `#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))`
   (`functions_terrain_internal.fxh:8`), so:

   | component | world value |
   |---|---|
   | `x` | `x * cTrnUnitScale` |
   | `y` | **`y / 256 - 128`** (1/256 quantum, −128 bias) |
   | `z` | `z * cTrnUnitScale` |
   | `w` | texcoord **u** |

   **There is no second and third stream.** `COLOR(1)`/`COLOR(2)` are elements 1 and 2 of the
   *same* stride-16 buffer, at `+8` and `+12`; the loader never splits the blob (§4.1: one vector,
   one `memcpy`). The old task "bind terrain streams 1/2" is dissolved, not answered.

   **Not proven:** the token → `DXGI_FORMAT` mapping. The parser of the format string was not
   located, so `C4u` is *4 unsigned components in 8 bytes*, **not** the enum `R16G16B16A16_UINT`
   as a read fact. In particular the previous claim that `uint4` means `R32G32B32A32_UINT` is
   wrong — `uint4` names four uint *components*; the component width comes from the layout.

   **No static `D3D11_INPUT_ELEMENT_DESC` exists in the image** (scan 2026-11-08): `"vsTerrain"`,
   `"hsTerrain"`, `"psTerrain"` have **0** occurrences; 16 `"COLOR"` strings exist but none is
   referenced in an input-desc-shaped 0x20-stride record. That agrees with the earlier finding that
   `renderer.c:138455` is generic **shader reflection** — the layout is produced from the compiled
   shader's own input signature, so there is no CPU-side struct to cite.

   **The reflection builder `0x141ce2090` (2,936 B) — decompiled 2026-11-08.** It emits **two**
   parallel lists per shader input, and the second is the D3D12 layout itself:

   | list | element size | push site |
   |---|---|---|
   | internal attribute record | `0x30` | `0x141ce2838` (`var_130 + 8 += 0x30`) |
   | **`D3D11_INPUT_ELEMENT_DESC`** | **`0x20`** | **`0x141ce294d`** (`arg3[1] += 0x20`), grow path `0x141ce295e` |

   Push helpers: **`0x141cf5be0`** (construct in place) and **`0x141cf5610`** (grow + construct).
   Descriptor ordering/validation: **`0x141ce4520`**. Semantic literals are compared after
   upper-casing (`0x141ce2473`, `a-z` → `A-Z`), so the comparison is case-insensitive.

   | semantic | enum (`var_1f4`) |
   |---|---|
   | `SV_POSITION` | 0 |
   | `NORMAL` | 1 |
   | `TANGENT` | 2 |
   | `BINORMAL` | 3 |
   | `BLENDWEIGHT` | 3 |
   | `TEXCOORD` | 4 |
   | `COLOR` | 5 |
   | `BLENDINDICES` | 7 |

   The format index (`var_1f8`) is derived from the declared **type name** and the component count
   `n` (capped at 4): `float` → `n-1` (0…3); the 3-character type at `data_1451ea76c` → `n+0xa`
   (0xa…0xd); `uint` → `n+0xe` (0xe…0x11). Any other type name aborts that element. So for
   `VSInputTerrain`: `PositionOS` is `uint4` → **0x11**, `NormalWS`/`TangentWS` are `float4` → **3**.

   **Caution.** If those indices selected 32-bit formats the stride would be 48 B, which cannot
   consume the 16-byte `.tmc` buffer. So either the terrain path takes its element *formats* from the
   `NuggetsVertex` declaration (the format string) and uses reflection only for the *semantics*, or
   the index table's low entries are narrower than they look. Which one supplies the formats is the
   open question; **do not read `0x11`/`3` as byte widths**. The table itself was not read.

   This is the direct answer to "where is the D3D12 input layout": the descriptor vector is built in
   `arg3` of `0x141ce2090`, and nothing is static in the image.

   **Its only caller is `0x141cdc7f0`, at site `0x141cdc8f1`** (whole-image scan: 1 `E8`, 0 `E9`,
   0 absolute qword). The call setup is

   ```asm
   0x141cdc8f1  ...  lea rdx,[rdi+0x38]    ; arg2 = shader/technique side
                     lea r8,[rsp+0x30]    ; arg3 = the element vector (frame-local)
                     mov rcx,r15          ; arg1 = the object
                     call 0x141ce2090
   ```

   So the `D3D11_INPUT_ELEMENT_DESC` array is a **stack vector at `[rsp+0x30]` inside
   `0x141cdc7f0`**, which is the function to read for the `pInputElementDescs` / `NumElements` store
   and the `CreateGraphicsPipelineState` submission.

   **`0x141cdc7f0` is the per-technique PSO loop (decompiled 2026-11-08).**

   ```
   0x141cdc827   (*(tech->vtable[0x28]))(arg3)                 begin
   count = (arg2[0x38] - arg2[0x30]) / 8                        technique count
   for each technique:
       for j in 0..5                                            SIX streams max
           if (tech + 0x48 + 0x20*j)                            stream j present
               var_60[j] = sub_141cdc9f0(..., tech + 0x38 + 0x20*j, j)   0x141cdc8c3
       if (tech[9])  sub_141ce2090(arg3, tech + 0x38, &layout)  0x141cdc8f1
       tech->vtable[0x10](tech, &var_60, arg1, &layout, ...)     0x141cdc909  <- PSO
   ```

   So the vertex-stream table is **`tech + 0x38`, stride `0x20`, up to 6 entries**, with the
   presence field at `+0x10` inside each entry, and the built input layout is passed as the 4th
   argument of `tech->vtable[0x10]`. The next hop for the actual `D3D12_GRAPHICS_PIPELINE_STATE_DESC`
   write is **the implementation of vtable slot `0x10` on the technique class**.

   **RESOLVED 2026-11-08 — they are separate vertex streams, not synthesised.** `GetColor`
   (`functions.fxh:153-160`) is **only** a `bgra` swizzle on DX10+, so `input.NormalWS` /
   `input.TangentWS` are genuine attributes, not derivations of the position stream. The complete
   terrain vertex:

   | stream | semantic | content | decode |
   |---|---|---|---|
   | 0 | `COLOR(0)` | `uint4 {x, y, z, u}` — **16 B = the `.tmc` record** | `x*UnitScale`, `y/256-128`, `z*UnitScale`, `u/65535` |
   | 1 | `COLOR(1)` | `float4 NormalWS` | `.rgb*2-1` → normal (after `bgra` swap); **`.a` = texcoord-v low byte** |
   | 2 | `COLOR(2)` | `float4 TangentWS` | `.rgb*2-1` → tangent; **`.a` = texcoord-v high byte** |

   Shader lines: `549-550` normal/tangent decode, `553` `output.NormalWS.w = normalOS.y < 0.0`
   (Y sign carried as a bool), `582` texcoord U from `PositionOS.w`, `583` texcoord V from the two
   alpha bytes. Macros: `UNPACK_TEXCOORD_U(v) = v/65535`, `UNPACK_TEXCOORD_V(lo,hi) =
   (lo + hi*256)*255/65535` (`functions_terrain_internal.fxh:9-10`).

   So the terrain page carries **one 16-byte position stream plus at least two float4 streams**. The
   engine side allows it: the PSO loop walks **six** stream slots at `tech+0x38 + 0x20*j`
   (`0x141cdc8cd`, per-stream setup `0x141cdc9f0`). **Still open: which chunk supplies streams 1/2.**

   **`0x141cdc9f0` resolved: the six slots are `std::string` NAMES, not buffers (2026-11-08).**
   `0x20` bytes per slot is exactly MSVC `sizeof(std::string)` (`buf/ptr` at `+0x00`, **size at
   `+0x10`**, capacity at `+0x18`), so the "presence" test in `0x141cdc7f0` (`rdi_2[j*4+9]` = the
   qword at `D+0x10`) is the **string length**: a slot is occupied iff its name is non-empty. The
   function's own SSO checks confirm the type (`rdi_2[3] >= 0x10`, `*(u64*)rdi_2` = data pointer).

   What it does:

   ```c
   i_4 = next non-empty slot after arg6 (scan D + 0x20*i, i < 6)     0x141cdca5d..0x141cdca74
   key = technique[+0x18] + descriptor_name(D+0x00) + D[+0xc0]     0x141cdca8b..0x141cdcb00
   for k = 0.. : sub_141ce8220(cache, key, k, &part); key += part   0x141cdcb69
   switch (streamKind) {                                             rdx_11
     case 0/1: linear search of cached objects in arg1+0x70 by
               (index==arg6, name, slot==i_4), else create;
     case 2:   hash = FNV1a32(key)  (0x811c9dc5, 0x01000193)       0x141cdcc9a..0x141cdccbb
               result = sub_141cdd080(arg1, D, &key, arg6, i_4, .., hash)
   }
   on success: object cached in the vector at arg1+0x70             0x141cdcf18
   object fields: +0x68 = stream index arg6, +0x6c = slot i_4,
                  +0x08 / +0x28 / +0x48 = three std::strings            0x141cdcea3
   ```

   So a technique names its streams; this function turns **names into cached stream objects**. The
   cache root is `arg1+0x70`. **Correction 2026-11-08:** `0x141cdd080` is a **cache probe only** — it
   walks `arg1+0x70` matching `(obj+0x68==streamIndex, name(obj+8)==arg2, obj+0x6c==slot,
   s(obj+0x28)==arg3, c(obj+0x48)==arg6, (obj+0x70==arg7 || !arg7))` and returns the object or null.
   Creation is the generic path `label_141cdce30`, and the factory is now located — it is a **core
   render singleton**, not a local:

   ```asm
   0x141cdce23  mov  rcx, [rip + 0x45df8fe]   ; rcx = *(0x1462bc728)
   0x141cdce2a  mov  rax, [rcx]               ; rax = vtable
   0x141cdce2d  mov  edx, [rbp + 0x7f]        ; edx = stream index (arg6)
   0x141cdce30  call [rax + 0xb8]             ; slot 0xb8 -> creates the stream object
   ```

   **`0x1462bc728`** is referenced from **124** sites across `0x141c3…`–`0x141ee…`, with exactly one
   **store**: **`0x141e9790b mov qword ptr [rip+0x4424e16], rdi`** — RIP target verified as
   `0x141e97912 + 0x4424e16 = 0x1462bc728` — inside **`0x141e97670`** (1,169 B). Binary Ninja types the
   stored object as **`?AVZAWREZ`**, so the stream factory is **slot `0xb8` of the `?AVZAWREZ`
   vtable**. Note that `?AVZAWREZ` is a six-letter RTTI code and does **not** match the four-letter
   codes in `engine-vtables.tsv`, so the vtable must be taken from the constructor's vtable store (or
   from BN's `?AVZAWREZ::VTable` symbol), not by name lookup in that TSV.

   **CONCLUSION 2026-11-08: that slot is a pure-virtual `abort()`, so this is NOT a factory.** Binary
   Ninja's listing of the same vtable confirms it: at `0x1452072a8` (= `vtable + 0xb8`) the entry is
   `sub_1443d7da0`, which BN itself shows as `void sub_1443d7da0() __noreturn { abort(); }`, sitting
   beside `0x1443d7d98 _pure { return 0; }`. The constructor also stores the same object
   (`0x141e9790b data_1462bc728 = result`, i.e. `rdi == result == arg1`), so there is no sub-object
   confusion to resolve: the dispatched slot is genuinely `abort()`.

   Therefore `label_141cdce30` in `0x141cdc9f0` is an **error/unsupported path**, reached only when a
   stream is neither in the cache nor resolvable by `0x141ce0f80`. **Streams are never created here.**
   Whatever fills the cache at `arg1+0x70` does so by another route — the candidates are now
   `0x141ce0f80` (the resolver that fills `var_78`) and the technique's PSO call
   `tech->vtable[0x10]` at `0x141cdc909`, not this vtable slot.

   **`0x141ce0f80` is the shader/technique compiler, not a stream source (2026-11-08).** It takes
   `(arg1, pathString, extraString, name, index, slot, out)`, resolves the name through the map at
   `arg1+0x27`, and then builds the program:

   | step | address |
   |---|---|
   | map lookup by name | `0x141ce0fd7` |
   | descriptor ordering (input layout) | `0x141ce11b2` → `0x141ce4520` |
   | allocate 5 intrusive lists (0x40/0x40/0x40/0x48/0x48) | `0x141ce11c4`–`0x141ce1278` |
   | **precompiled-binary fallback** — query size, fetch, then synthesise a stub source | `0x141ce1552`, `0x141ce15cb`, literal `"// Referencing precompiled binary file. The shader below is just a stub.\n\n"` at `0x141ce1612`/`0x141ce1628` |
   | per-stage emitters | `vtable[0x38]` `0x141ce192e`, `[0x58]` `0x141ce1943`, `[0x60]` `0x141ce1958`, `[0x68]` `0x141ce196d` |
   | final link/emit | `0x141ce1af4` → `0x141cea190` |

   So this is where the input-layout elements are *ordered and attached to the program*; it is **not**
   where vertex buffers are bound. The `.fxo` fallback is genuine engine behaviour — the stub-shader
   comment is shipped text, not an artefact.

   The `0x1462bc728` block (`0x1462bc6a8`–`0x1462bc828`) is **all zeros in the shipped file** — `.rdata`
   BSS, runtime-populated, which is why no static initialiser appears for it.

   **Correction 2026-11-08:** `0x141e0ed00` — previously named here as the prime candidate — is **not**
   an attribute block. It is the **`GroundObjects`** reader (see UNKNOWN 4), so it cannot be the
   normal/tangent source. The stream-1/2 supplier remains unidentified.

   **Independent corroboration of the 16-byte record — two methods now agree.** The *reader* treats the
   vertex block as opaque: `0x141ddecd0` read branch copies it verbatim (`0x141ddf2fb memcpy`) with the
   element count computed as `length >> 4` (`0x141ddf2e3 SHR RDX,0x4`, after `0x141ddf2dd TEST AL,0xf`
   rejects non-multiples). The *shader* declares the same record as `uint4` and decodes it
   (`UNPACK_POSITION`). So the stride 16 is confirmed from the loader and the packing from the shader,
   which is the two-independent-methods bar `AGENTS.md` requires. Neither alone would have settled it:
   the loader says only "16 bytes, opaque", the shader says only "4 uints" — together they give the
   layout and the transform.
2. **`UsedMaterialBits` bit meanings.** No consumer of cluster `+0x40` was found in the corpora
   searched (`renderer.c`, `named.c`, `range_141dd8000_141de4000.c`).
3. **The other 0x4c bytes of the 0x60-byte cluster record.** Only `+0x10`, `+0x28` and `+0x40` are
   ever serialised, so the rest is never observable from a file.
4. **The 0x70-byte `GroundObjects` record layout.** `0x141e1fbe0` was not decompiled here; the
   attribute names (`FileName`, `ID`, `PositionsXZ`, `RotationsY`, `Coverages`) are known from the
   name table, the field offsets are not.

   **Dispatch and count now proven (2026-11-08), record fields still open.** `0x141e0ed00` branches on
   `doc+0x40` and dispatches `GroundObjects`:

   ```asm
   141e0ed35  lea  rcx,[var_28] / "GroundObjects"
   141e0ed43  call 0x1400b1f40          ; name -> id
   141e0ed63  call 0x14009c350          ; SelectChunk(doc, id)
   141e0ed7b  mov  eax,[*(rcx+0x90)-0x10+0x28]   ; element count, from the current-chunk object
   141e0ee1a  call 0x141e1fbe0          ; per record, stride 0x70
   ```

   Vector helpers: `0x141e117d0` (trim/erase), `0x141e22cb0` (append n), `0x141e24f50` (grow).
   Write arm is **`0x141e162e0`** (`0x141e0ee46`). So the count is **not** stored in the record —
   it is read from the chunk header at `currentChunk - 0x10 + 0x28`, which is why the 0x70-byte
   records carry no count field.

   **`0x141e1fbe0` is only a wrapper (2026-11-08).** It opens an **unnamed** child
   (`FileDb_WriteTag(doc, ""/*data_14504cb40+3*/)` at `0x141e1fc37` on write; `sub_140099350(doc, "")`
   at `0x141e1fbfd` on read) and delegates to **`0x141dea000(record, doc)`** — which is where the
   `0x70`-byte field offsets (`FileName`, `ID`, `PositionsXZ`, `RotationsY`, `Coverages`) must be read.
   So the remaining address for this item is **`0x141dea000`**, not `0x141e1fbe0`.

   **`0x141dea000` read — the 0x70-byte record is now fully mapped (2026-11-08).**

   | offset | field | reader |
   |---|---|---|
   | `+0x00` | **`ID`** (u32, default `0xffffffff`) | `sub_1400997c0(doc, &data_14506f2d8, rec, 0xffffffff)` |
   | `+0x08` | `FileName` — **`std::string`** (0x20 bytes, `+0x08..+0x28`) | `sub_14009da60(doc, "FileName", rec+0x08, …)` |
   | `+0x28` | `PositionsXZ` | `sub_140a76b90(doc, "PositionsXZ", rec+0x28)` |
   | `+0x40` | `RotationsY` — `{void* ptr @+0x40, uint64 end @+0x48}` | `sub_1400b17a0(doc, "RotationsY", rec+0x40)` |
   | `+0x58` | `Coverages` — `{void* ptr @+0x58, uint64 end @+0x60}` | `sub_1400b17a0(doc, "Coverages", rec+0x58)` |

   Byte lengths on the write side confirm the shapes: `RotationsY` writes `end - ptr` bytes
   (`rec[0x48] - *(u32*)(rec+0x40)`), `Coverages` writes `rec[0x60] - ptr`. So the record ends at
   `0x70` exactly, with no padding and no count field — the count comes from the chunk header (§ above).

   Note the same idiom as the cluster wrapper `0x141e280e0`: a per-element child chunk whose name is
   effectively empty, resolved through the LOAD-side helper `0x140099350`.
5. **Whether the engine ever reads `Meshes.width` / `Meshes.height`.** Scan: `Select-String` over
   `corpus\renderer.c` (all functions in the dumped range) and `corpus\named.c` (all named
   functions) for `"width"` → **0** matches, `"height"` → 2 matches, both capitalised and unrelated
   (`renderer.c:355533`, `:458358`). Conclusion limited to those corpora: not found in the code
   paths examined.

   **Half-answered 2026-11-08: the WRITER reads them.** `FUN_141ddcf40` (`0x141ddcf40`, the `.tmc`
   serializer — not a reader, see `READER-TMC-DIRECTION.md:169/174`) walks the page set at
   `arg1+0x48..+0x50` as `0x28`-stride entries `{u32 width @+0x00, u32 height @+0x04, ptr array
   @+0x10}` and indexes the grid as `ptr[width * j + i]` for `j < height`, `i < width`
   (`0x141ddcfe4`, `0x141ddcff9`, `0x141ddd00f`). So the fields are structurally consumed on the
   **STORE** side; whether the **render** path reads them is still open.
6. **Provenance of `colony01_m_06/meshes/0/0x0.tmc` lacking the `Meshes`/`map` tag names.** Could be
   a shipped variant or a FileDB round-trip that dropped unnamed tags. Both engine and viewer skip
   such a page (name-hash miss), so it does not change behaviour — but it should not be cited as an
   engine format variant.
7. **~~Whether `FUN_141ddcbe0` is the only read entry. Its callers were not traced.~~ CLOSED
   2026-11-08.** It is the only read entry, and it is **virtual**. Scanning the whole image for the
   address: **0 `E8` callers, 0 `E9` jumps, 0 absolute 8-byte pointers, 0 RVA-pointer table entries** —
   the single reference is `.xtext 0x1451fa488`, which is **slot 5 of vtable `0x1451fa460`
   (class `.?AVZLF`, 15 slots)**. So no code calls it directly; it is reached only as
   `obj->vtable[5](obj, page)`. Two guards precede the work, both from the pseudo-C:
   `page != 0 && page[+0x38] != 0 && page[+0x40] != 0`, then `page[+0x58] != 0`; only then
   `FileDb_ParseFooter(blob)` → `FUN_141ddbe80(page[+0x58], doc)`. It then ensures the document owns
   **both FileDB dictionaries**: two 0x98-byte objects created through `FUN_1400b18b0(obj, base)` with
   bases **1** and **0x8000** — the tag dictionary and the attribute dictionary of
   `READER-FILEDB.md:67` (`0x1400988b0` does the same at document construction), reusing them via
   `FUN_1400b1990` when already present. **Correction:** an earlier revision of this item called these
   "nodes with capacities 1 and 0x8000"; the second argument is an **id base**, not a capacity.

## 10. What replacing the viewer's decode with the engine's logic means

The engine's logic is small, and the viewer already matches it on the parts that matter for
correctness. The actionable deltas:

1. Keep `NuggetVertexCodec` as the *only* vertex interpretation — it is the shader's layout, and the
   engine has none. Document 44/56 in `Dx12Viewer.cs` as **viewer GPU formats**, never as `.tmc`
   strides.
2. Drop the `"Meshes/map/None"` literal-path filter in favour of "every child of the node named
   `map`" (or, equivalently, accept any child name). The engine's `0x141e238b0` never compares
   names.
3. Stop reading `Meshes.width` / `Meshes.height` for anything load-bearing: the engine counts the
   `map` children. If they are kept, label them as data the engine writes but never reads.
4. Do not look for bounds/centre/radius in a `.tmc`; compute them (§6.3). If culling metadata is
   wanted, it lives in the node-tree document (`MinYArray`/`MaxYArray`/`HasMeshArray`), which this
   viewer does not read.
5. Keep `UsedMaterialBits` (4 B, default `0xffffffff`) even if unused, and print a `RenderOmission`
   for it rather than silently dropping it, since its semantics are UNKNOWN.
6. Keep the `% 16` and `% 2` guards, but match the engine's behaviour on failure: leave that cluster
   empty and continue, rather than skipping the page (difference 10).
