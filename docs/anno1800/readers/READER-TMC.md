# `.tmc` — the terrain chunk-mesh page reader

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **corrected against the decompiled engine.** Before this note the `.tmc` reader had zero
decompiled citations and every field width was inferred from the bytes. The engine's reader is now
recovered, and it turns out to be deliberately dumb: it copies the two buffers verbatim and
interprets **no** vertex field. That is the important finding — the field order lives in the vertex
shader, not in the reader.

Everything below is either an address plus the instruction that proves it, or a shipped file plus
the bytes that prove it. Anything else is in the UNKNOWN list at the end.

Project: `ghproj_terrain` (disposable copy; the authoritative `ghproj` was never opened for writing).

---

## 1. The file is a plain FileDB document

`meshes/<lod>/<x>x<y>.tmc`, no container and no compression:

* All **26** `.tmc` files of `moderate_3rdparty06_01` start at offset 0 with the FileDB header —
  `02 00` = FileDB version 2. Zero of them begin with `_CTT`.
* The path format is a literal in the exe: `"%ls%d/%d%s%d.tmc"` at **`0x145201d38`**, built by
  `0x141dde330` (`FUN_141dde330`, decompiled body line
  `FUN_1400537f0(param_1,L"%ls%d/%d%s%d.tmc",param_2,param_5,param_3,&DAT_1452018e4,param_4)`) and
  by `0x141dde030` (the per-page loader). `DAT_1452018e4` is `L"x"` — the bytes at `0x1452018e4`
  are `78 00`, so the format expands to `<root><lod>/<x>x<y>.tmc`.
* The root prefix is `"/meshes/"` at **`0x145201d60`** (UTF-16LE), used by `0x141ddcd00`
  (`FUN_14004e610(puVar1,L"/meshes/",8)`) and `0x141ddcf40`.

The reader in this repo (`MeshPageReader.Decode`) also accepts a `_CTT`-wrapped page. **That is a
viewer affordance, not engine behaviour** — no shipped `.tmc` uses it.

## 2. Document shape

Proved by `SequenceCore --doc-tree` on
`_gamedata/moderate_3rdparty06_01/meshes/2/0x0.tmc`:

```
Meshes                                  [width(4), height(4)]
  map
    None                                [Indices(0), Vertices(0), UsedMaterialBits(4)]
      GroundObjects
    None                                [Indices(144), Vertices(272), UsedMaterialBits(4)]
      GroundObjects
    …
    (1,024 clusters)
```

`Meshes` is the literal at **`0x145201c9c`** (bytes `4D 65 73 68 65 73 00`). It is read at
`141ddd557 MOV EAX,dword ptr [0x145201c9c]` + `141ddd561 MOVZX EAX,word ptr [0x145201ca0]` inside
the page serializer `0x141ddcf40`, and at `141ddbed8` / `141ddc12a` inside **`0x141ddbe80`**, which is
the node opener for this page type:

```
141ddbe80  if (write) FileDb_WriteTag(doc, "Meshes", …);
           else { build "Meshes"; FileDb_SelectChunk(doc, id); }
           FUN_141e14700(page + 0x18, doc);        // dispatch the node handler
```

So the full reader chain is:

| address | role |
|---|---|
| `0x141ddbe80` | opens the `Meshes` tag and dispatches the handler |
| `0x141e14700` | node-handler registry (populated at runtime; the pointer table is BSS) |
| `0x141e238b0` | opens `map`, walks the cluster array in 0x60-byte records |
| `0x141ddecd0` | per-cluster: `Indices`, `Vertices`, `UsedMaterialBits` |
| `0x141e0ed00` → `0x141e162e0` | per-cluster: the `GroundObjects` child |
| `0x141dde030` | loads one page: builds the path, calls the async reader `0x141f78490` |
| `0x141ddcf40` | the page-set serializer (writes `Meshes` + every cluster) |

`map` is opened by **`0x141e238b0`**, first statement of the function:

```
141e238f0  LEA RDX,[0x145202ba4]      ; "map"
141e238f7  CALL 0x140098f20
```

The per-cluster attributes are read by **`0x141ddecd0`**. The three attribute names are literals
and their addresses are the proof that these are the only fields the reader knows:

| literal | address | used at |
|---|---|---|
| `"Vertices"` | `0x1451ec9e8` | `141ddf302 LEA RDX,[0x1451ec9e8]`, `141ddf1ac MOV RAX,qword ptr [0x1451ec9e8]` |
| `"Indices"` | `0x1451ea450` | `0x141ddecd0`, read branch: `FUN_141cf8770(param_2,&DAT_1451ea450,chunk+0x10,…)` |
| `"UsedMaterialBits"` | `0x145201dc8` | `141ddf353 LEA RDX,[0x145201dc8]` |
| `"GroundObjects"` | `0x145201db8` | `0x141e0ed00`: `FUN_14004f950(auStack_28,"GroundObjects")` |
| `"map"` | `0x145202ba4` | `141e238f0` |

`"width"` and `"height"` are **never referenced from the mesh-page module**. A byte scan of the
whole program image finds 8 occurrences of `width\0` and 4 of `height\0`; the only ones with any
code reference are `0x14509636c` (referenced from `0x141f7edf0`, `0x141f83e60`, `0x141f7f1e0`,
`0x140c7ad40`, `0x140c79fe0`, `0x1407766d0`, `0x140364290`) and `0x14512aaac` (from `0x141f83e60`,
`0x141f7f1e0`, `0x142470fd0`, `0x144359fe0`, `0x144359bc0`) — none of them in the terrain module
(`0x141dd0000`–`0x141e30000`). The engine writes these two attributes (`--doc-tree` shows them on
`Meshes`) but this reader never names them, so it never reads them.

## 3. Field table

### 3.1 Page level — `Meshes`

| field | width | shipped value | meaning | provenance |
|---|---:|---|---|---|
| `width` | 4 B int | `32` | cluster grid columns | shipped document; meaning **inferred** from `32 × 32 = 1,024` clusters |
| `height` | 4 B int | `32` | cluster grid rows | same |
| `map` | node | — | the cluster array | `0x141e238b0` |
| cluster children | node × `width·height` | 1,024 | one per terrain cluster | counted by `--doc-tree`; engine walks `(end-begin)/0x60` records at `0x141e238b0` |

`width`/`height` are `32` at **every** one of the eight LOD levels of this island (checked with
`--doc-attrs` on `meshes/{0..7}/0x0.tmc`). The cluster grid does **not** shrink with the LOD.

### 3.2 Cluster level — one `Meshes/map/<child>` node

| field | kind | width | meaning | proof |
|---|---|---:|---|---|
| `Indices` | attribute | **2 B** per element | triangle list, 16-bit | `0x141cf8770`: `if ((*puVar3 & 1) == 0) { FUN_1401b85a0(param_3,*puVar3 >> 1); … }` — odd size ⇒ empty, count = bytes/2 |
| `Vertices` | attribute | **16 B** per element | raw vertex (§4) | `141ddf2dd TEST AL,0xf` then `141ddf2e3 SHR RDX,0x4` |
| `UsedMaterialBits` | attribute, **optional** | **4 B** | material bit mask; `0xffffffff` = absent | `0x1400997c0`: read path checks `*piVar3 == 4` and takes `piVar3[2]`; write path emits 4 bytes only when `param_4 != *param_3`, called with `param_4 = 0xffffffff` (`141ddf34d MOV R9D,0xffffffff`) |
| `GroundObjects` | **child node** | one child per object; 0x70 B per record in memory | ground objects on this cluster | `0x141e162e0`: `FileDb_WriteTag(param_1,"GroundObjects",…)`, loop `uStack_130 * 0x70 + lVar3`, per record `FUN_141dea000` |

The in-memory cluster record is **0x60 bytes**. The instruction that fixes that stride is in the
page walker `0x141e238b0`:

```
141e23930  LEA R14,[R8 + R8*0x2]      ; R14 = R8 * 3
141e23934  SHL R14,0x5                ; R14 = R8 * 0x60   <- cluster record stride
141e23938  ADD R14,R9                 ; + array base
141e23949  CMP byte ptr [RSI + 0x40],0x0   ; read/write direction flag
```

and the record count `(param_3[1] - param_3[0]) / 0x60` is the `IMUL RDX` / `SAR RDX,0x4` pair at
`141e23917`/`141e2391a`.

Inside that 0x60-byte record the three fields sit at:

| offset | field | instruction |
|---:|---|---|
| `+0x10` | `Indices` vector (begin/end pointers, 2-byte elements) | `141ddf15d MOV R9,qword ptr [RSI]`, `141ddf160 MOV RAX,qword ptr [RSI+0x8]`, `141ddf167 SAR RAX,0x1` |
| `+0x28` | `Vertices` vector (begin/end pointers, 16-byte elements) | `141ddf32b MOV R9,qword ptr [R14+0x28]`, `141ddf32f MOV R8,qword ptr [R14+0x30]`, `141ddf336 AND R8D,0xfffffff0` |
| `+0x40` | `UsedMaterialBits` (int32) | `141ddf349 LEA R8,[R14+0x40]` |

### 3.3 The two code paths, and why they matter

`0x141ddecd0(cluster, document)` is **bidirectional**, selected by `*(char*)(document + 0x40)`:

* `== 0` — **serialise**. `141ddf302` builds `"Vertices"`, `1400b1cc0` maps the name to a tag id,
  `141ddf336 AND R8D,0xfffffff0` truncates the buffer length to a multiple of 16, and
  `141ddf340 CALL 0x140098810` appends those bytes to the output buffer.
* `!= 0` — **deserialise**. `141ddf2c8..141ddf2fb`:

```
141ddf2db  MOV EAX,dword ptr [RAX]      ; attribute byte size
141ddf2dd  TEST AL,0xf                  ; must be a multiple of 16
141ddf2df  JNZ  0x141ddf2bb             ; otherwise leave the vector empty
141ddf2e1  MOV EDX,EAX
141ddf2e3  SHR RDX,0x4                  ; element count = size / 16
141ddf2e7  LEA RCX,[R14 + 0x28]         ; cluster->vertices
141ddf2eb  CALL 0x1400d6c40             ; resize(count)
141ddf2f0  MOV R8D,dword ptr [RBX]      ; size
141ddf2f3  LEA RDX,[RBX + 0x8]          ; attribute payload
141ddf2f7  MOV RCX,qword ptr [R14 + 0x28]
141ddf2fb  CALL 0x1443d82b0             ; memcpy — the whole attribute, no field access
```

`Indices` on the read path goes through the shared helper **`0x141cf8770`**:

```
uVar2 = name -> tag id
puVar3 = attribute block            ; [0] = byte size, [2..] = payload
if (puVar3 != 0 && (*puVar3 & 1) == 0) {
    FUN_1401b85a0(param_3, *puVar3 >> 1);   // resize(count = size/2)
    FUN_1443d82b0(*param_3, puVar3 + 2, *puVar3);  // memcpy
}
```

**There is no per-vertex field access anywhere in `0x141ddecd0`.** `chunk+0x28` is touched exactly
twice — once to resize+memcpy (read) and once to measure the length (write). The reader keeps the
16 bytes opaque.

### 3.4 The 16-byte stride belongs to *this* page type only

The names `Vertices` / `Indices` are reused by other page types with a different vertex width, so
nothing may generalise from 16:

* `0x141cd6b50` reads the same two attribute names (`Vertices` at `141cd6b85`,
  `Indices` at `141cd72a9`) but requires a **0x14 = 20-byte** stride:
  `else if ((ulonglong)*puVar4 == ((ulonglong)*puVar4 / 0x14) * 0x14) { … FUN_1443d82b0(…); }`.
* `0x141c9be40` reads `Indices` too (`141c9be6c`, `141c9be73`, …).

Neither is the terrain chunk mesh; which page type each belongs to was **not identified** (see
UNKNOWN 10).

## 4. Vertex layout — 16 bytes, proved by the shipped vertex shader

Because the reader is opaque, the field order has to come from the consumer. It is the terrain
vertex shader's input signature, shipped with the game
(`data/shaders/include/terrain.fxh:482-487`):

```hlsl
struct VSInputTerrain
{
	VTX_UINT4 PositionOS	: COLOR(0);		///< [Position-x, Position-y, Position-z, Texcoord-u]
	float4	  NormalWS		: COLOR(1);		///< [Normal-x,   Normal-y,   Normal-z,   Texcoord-v low byte]
	float4	  TangentWS		: COLOR(2);		///< [Tangent-x,  Tangent-y,  Tangent-z,  Texcoord-v high byte]
};
```

and the arithmetic (`data/shaders/include/functions_terrain_internal.fxh:8-10`):

```hlsl
#define UNPACK_POSITION(v)					(v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))
#define UNPACK_TEXCOORD_U(v)				(float(v) / 65535.0)
#define UNPACK_TEXCOORD_V(lowByte, highByte)	((lowByte + highByte * 256.0) * 255.0 / 65535.0)
```

The skirt flag is `terrain.fxh:552-554`:

```hlsl
// Note: Vertex normal Y's sign is used for packing an is-skirt-vtx flag. Remove it here.
output.NormalWS.w = normalOS.y < 0.0;
normalOS.y        = abs(normalOS.y);
```

Resulting byte map of one vertex:

| offset | width | field | decode |
|---:|---:|---|---|
| `+0x0` | 2 B | `PositionOS.x` | `x · cTrnUnitScale` |
| `+0x2` | 2 B | `PositionOS.y` | `raw / 256 − 128` world units |
| `+0x4` | 2 B | `PositionOS.z` | `z · cTrnUnitScale` |
| `+0x6` | 2 B | `PositionOS.w` | `u / 65535` |
| `+0x8` | 1 B | `NormalWS.x` | `b / 255 · 2 − 1` |
| `+0x9` | 1 B | `NormalWS.y` | `b / 255 · 2 − 1`; the sign before the decode is the skirt flag |
| `+0xA` | 1 B | `NormalWS.z` | `b / 255 · 2 − 1` |
| `+0xB` | 1 B | `NormalWS.w` | texcoord-v **low** byte |
| `+0xC` | 1 B | `TangentWS.x` | `b / 255 · 2 − 1` |
| `+0xD` | 1 B | `TangentWS.y` | `b / 255 · 2 − 1` |
| `+0xE` | 1 B | `TangentWS.z` | `b / 255 · 2 − 1` |
| `+0xF` | 1 B | `TangentWS.w` | texcoord-v **high** byte |

`GetColor(x).rgb * 2.0 - 1.0` (`terrain.fxh:549-550`) is the UNORM8 decode, so `b / 255 · 2 − 1`.
`GetColor` itself is defined in an include that is not in the extracted shader set — see UNKNOWN.

`v = (low + high · 256) · 255 / 65535` reproduces our
`(normalAlpha + tangentAlpha * 256) * 255 / 65535` exactly.

## 5. Index layout

16-bit, little endian, triangle list, **indices are local to their cluster** (each cluster carries
its own `Vertices`, and the deserialiser resizes the cluster's own vector from the attribute size).
Count = `bytes / 2`; an odd byte count means the attribute is dropped.

## 6. LOD — the `.ctt` mip rule has no `.tmc` analogue

The `.ctt` reader proved `Pages[k].w == w0 >> k` — one mip chain inside one file
(`docs/anno1800/island/HEIGHT-PAGE.md` §"Height pages"). **`.tmc` does not work that way.**

* The LOD is the first path component: `"%ls%d/%d%s%d.tmc"` = `meshes/<lod>/<x>x<y>.tmc`
  (`0x141dde330`). One file per LOD per tile.
* A `.tmc` file contains exactly one cluster grid — no mip chain, no per-level array, nothing that
  could be indexed by `k`. The reader (`0x141ddecd0`) reads one `Indices`, one `Vertices`, one
  `UsedMaterialBits` per cluster and nothing else.
* The cluster grid does not shrink with the level either: `Meshes.width`/`height` are `32` at all
  eight levels on this island, and every page carries 1,024 clusters.
* Coarsening happens in world space, through `rd3d.data`'s `LevelSizeX/NodeSizeWS` per level, not
  inside the page.

So there is nothing to port from the `.ctt` `w0 >> k` rule. `Terrain.cs` already treats each level
as a separate page set, which matches the engine.

## 7. What changed in the reader

Diff-style, per file. Three of the changes are executable; the rest are citations.

```
src/IslandEditor.Sequence/IslandPages.cs  —  MeshPageReader.Measure
-  FileDbAttribute[] chunks = document.Attributes("Meshes/map/None/UsedMaterialBits").ToArray();
+  // count the cluster NODES, not the optional UsedMaterialBits attribute
+  foreach (FileDbNode node in document.Nodes())
+      if (node.Path == "Meshes/map/None") chunks++;
-  if ((vertexBytes & 1) != 0 || (indexBytes & 1) != 0) throw …
+  if ((vertexBytes & (NuggetVertexCodec.Stride - 1)) != 0) throw …   // 16, not 2
+  if ((indexBytes & 1) != 0) throw …                                 // 2, unchanged
-  return new MeshBuffers(chunks.Length, vertexBytes, vertexBytes / 2, indexBytes, indexBytes / 2);
+  return new MeshBuffers(chunks, vertexBytes, vertexBytes / NuggetVertexCodec.Stride, indexBytes, indexBytes / 2);

src/IslandEditor.Sequence/IslandPages.cs  —  MeshPageReader / MeshBuffers docs
+ engine field table, the five attribute-name literals, the two stride instructions, the
+ 0x60-byte cluster record, the `_CTT`-is-viewer-only note

src/IslandEditor.Core/Data/NuggetVertexCodec.cs
-  "The stride and field order are proved against the shipped bytes: 30,554 vertices … which no
-   other 16-byte split produces."
+  stride proved at 141ddf2dd / 141ddf2e3; field order proved by terrain.fxh:482-487; arithmetic
+  proved by functions_terrain_internal.fxh:8-10; skirt flag by terrain.fxh:552-554; per-field
+  byte offsets; the tangent-normalisation deviation recorded
   (Decode's arithmetic is unchanged — see §8)

src/IslandEditor.Core/Data/MeshPage.cs      — doc comment: document shape, addresses, and the
                                              provenance of DeclaredWidth/Height (data, not reader)
src/IslandEditor.Core/Data/MeshCluster.cs   — doc comment: cluster record offsets +0x10/+0x28/+0x40,
                                              and that the absent-UsedMaterialBits sentinel is
                                              0xffffffff, not 0
src/IslandEditor.Core/Data/MeshVertex.cs    — doc comment: this is NOT the .tmc vertex (8 × int32);
                                              points at NuggetVertexCodec. Vestigial, no consumers.
```

Three of these files (`MeshPage.cs`, `MeshCluster.cs`, `MeshVertex.cs`) are **dead code** — nothing
in the render path references `MeshCluster` or `MeshVertex`, and `MeshPage` is only held by
`IslandProject.MeshPages`. They were left in place (saved-project compatibility) but now say what
the engine actually does, so the wrong 32-byte "vertex" cannot be picked up by mistake.

## 8. Verification

Build:

```
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Debug -p:Platform=x64 `
  -o "C:\Users\vadim\AppData\Local\Temp\opencode\annore\viewer_tmc"
```

Because other agents were editing `Dx12Viewer.cs` / `DebugLog.cs` / `TerrainMaterialColors.cs`
during this session, a plain before/after run is not a valid control. A **control tree** was built
instead: the whole `src` tree mirrored to `annore\tmc_ctrl` with only the five files above reverted
to their previous content, and a hash comparison confirms the two trees are **byte-identical outside
those five files**. Both trees were then built back to back and run back to back on
`moderate_3rdparty06_01` with `IslandViewer --screenshot`.

The acceptance gates for a reader change are the population gates, not this one frame:
`SequenceCore --island-audit` over every `.a7minfo`, `IslandViewer --dump-props` over the full
island list, one headless frame per island and at least one render per world size — see
`docs/anno1800/audit/ALL-ISLAND-TESTS.md`.

| measurement | control (pre-change code) | after | expected from the task |
|---|---|---|---|
| geometry vertices | `1,085,328 B` = **67,833** × 16 | `1,085,328 B` = **67,833** × 16 | 67,833 ✔ |
| geometry indices | `692,730 B` = **346,365** × 2 | `692,730 B` = **346,365** × 2 | 346,365 ✔ |
| screenshot `non-background` | `645,026/921,600 (70.0 %)` | `645,026/921,600 (70.0 %)` | 902,025 ✘ |
| screenshot SHA-256 | `20704EEF…CFB6EC` | `20704EEF…CFB6EC` | — |
| screenshot size | `528,903 B` | `528,903 B` | — |
| terrain line | `4 page(s), 864 chunk(s), 35,461 vertices, 48,361 triangles` | identical | — |

**The pixel count is 645,026, not 902,025, and it was already 645,026 before this change.** The
screenshot is byte-identical between the control tree and the changed tree (same SHA-256), so the
difference is not mine. `Dx12Viewer.cs` (22:50), `DebugLog.cs` (22:54) and
`TerrainMaterialColors.cs` (22:54) were all modified by another agent while this session ran, and my
first baseline run (22:47) predates those edits and did report `890,915`. Neither 890,915 nor
902,025 reproduces on the current tree; 645,026 is what the current tree produces with the `.tmc`
reader both old and new. **Reported loudly: the render changed for a reason outside this scope.**

The one visible output change is the mesh-page buffer diagnostic, which is now correct:

```
before   buffers  1,024 chunk(s)  vertices 488,864 B / 244,432 value(s)  indices 289,794 B / 144,897 value(s)
after    buffers  1,024 chunk(s)  vertices 488,864 B /  30,554 value(s)  indices 289,794 B / 144,897 value(s)
```

`488,864 / 16 = 30,554` — the vertex count the previous comment in `NuggetVertexCodec.cs` had
measured on that page by other means. `244,432` was `bytes / 2`.

## 9. UNKNOWN

Recorded so nobody fills these in from plausibility.

1. **The GPU input layout for the terrain mesh.** The shader declares `COLOR(0..2)` with
   `VTX_UINT4`/`float4` types, which would be a 48-byte vertex; the `.tmc` buffer is 16 bytes.
   Whether the engine uploads the 16 bytes directly with a `R16G16B16A16_UINT + R8G8B8A8_UNORM +
   R8G8B8A8_UNORM` layout at offsets 0/8/12, or expands to 48 bytes, was **not found**. No
   `D3D12_INPUT_ELEMENT_DESC` table matching those semantics was located. Both readings produce the
   same shader result, so the decode in §4 is unaffected.
2. **`GetColor`.** It is used by `terrain.fxh:549-550` but defined in an include that is not in the
   extracted shader set. `b / 255` is the standard UNORM8 read of a `COLOR` semantic; not proved
   from source.
3. **The other 0x48 bytes of the 0x60-byte cluster record** (`+0x00…+0x0F`, `+0x18…+0x27`,
   `+0x30…+0x3F`, `+0x48…+0x5F`). Never serialised, so never seen by the reader; runtime state.
   Not recovered.
4. **The `GroundObjects` record layout.** `0x141e162e0` walks 0x70-byte records and hands each to
   `FUN_141dea000`. That record was not analysed here — it is the ground-object reader, a separate
   reader, and out of this scope.
5. **Whether the engine reads `Meshes.width` / `Meshes.height` anywhere.** No reference to either
   literal comes from the terrain module (evidence in §2), so this reader does not; their meaning
   (cluster-grid dimensions) is **inferred** from `32 × 32 = 1,024` clusters, not proved.
6. **The cluster child tag name.** The engine resolves the child by tag id from the stream, never by
   comparing a name, so any name would work. Every shipped page names them `None`; our reader
   filters on `Meshes/map/None`.
7. **`_CTT`-wrapped `.tmc`.** Does not occur in the shipped corpus (0 of 26). Whether the engine
   would accept one is not established — our reader does, defensively.
8. **The FileDB version-2 node-header layout** beyond what `FileDbDocument` already parses. Not
   re-derived here; the `.tmc` bytes at offset 0 are `02 00` and the existing parser reproduces the
   document exactly (verified by `--doc-tree` and `--doc-attrs`).
9. **A viewer deviation that was recorded, not fixed:** `NuggetVertexCodec.Decode` normalises the
   tangent, the shader does not (`terrain.fxh:565` normalises only `normalWS`; `:568-572` merely
   shortens the tangent). The packed tangent already decodes to length 0.994…1.006, and the
   consumer is `Terrain.cs`, which is outside this scope — changing it would move shading without a
   verification budget.
10. **Which page types `0x141cd6b50` (20-byte stride) and `0x141c9be40` belong to.** Both read
    `Vertices`/`Indices` with different widths. Their node-handler registration is done at runtime
    into a BSS function-pointer table, and the name that selects them was not traced.
