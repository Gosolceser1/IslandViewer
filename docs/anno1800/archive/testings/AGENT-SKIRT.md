# AGENT-SKIRT — Anno 1800 terrain skirt (LOD crack) geometry

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Program: `Anno1800.exe`, Ghidra project `ghproj_bake`, `-noanalysis -readOnly`.
Shipped data: the `moderate_3rdparty06_01` bundle, extracted with
`SequenceCore --extract "<game>" "data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data" <out>` (8 mesh pages, 1,148 chunks, 67,833 vertices) plus
the `_gamedata/.../meshes/<level>/0x0.tmc` pages
(`Terrain/UnitScale = 0.03125`, `Terrain/NodeSize = 32`, `Terrain/NodesPerMeshCluster = 32`,
`Terrain/GridWidth/Height = 4096`, `Terrain/MinMeshLevel = 2`,
`Terrain/Levels/None[i].NodeSizeWS = 1,2,4,8,16,32,64,128` for i = 0..7).

---

## 0. Headline

1. **There is no "IsSkirt bit".** The engine's terrain vertex is 16 bytes with no flag field
   (`C4u_C4c_C4c`, stride 0x10, `0x141eb9400`). The runtime mesh generator marks skirt vertices
   by **flipping the sign bit of the vertex normal's Y component** (`0x141de0160`). That marker
   is written **only** by the runtime generator; **none of the 67,833 shipped vertices has a
   negative normal Y**, so our decoder's `skirt = normal.Y < 0` matches nothing in the shipped
   pages.
2. **Skirts are shipped in the `.tmc` pages.** They are one extra vertex per open mesh-boundary
   vertex, placed at the same X/Z and dropped by `0.04 × NodeSizeWS` (40/41 raw units at LOD 2,
   doubling per level). The skirt triangles are the **trailing index range** of every chunk at
   every level. The engine uploads those buffers verbatim (`0x141ddf4c0`).
3. **The engine does not clip skirts per border edge at draw time for shipped meshes.** It draws
   the single index buffer, skirts included (`0x141de4da0`). What keeps skirts out of open water
   is the data: **at every level, 100 % of skirt edges that face a node with no same-level chunk
   are entirely below the water plane** (measured: L2 279/279, L3 194/194, L4 56/56, L5 41/41,
   L6 29/29, L7 18/18). Above-water skirts exist only on edges whose neighbour exists at the same
   level, where the neighbour's surface hides them.
4. **The only engine-side "clip" is the two-index-buffer path for runtime-generated meshes**
   (`0x141de0410`): IB A (with skirt) and IB B (no skirt); the draw picks IB B when
   `table[0x1451fa2d0 + technique] == 0 && mesh+0x48 != 0` (`0x141de4da0`). It is per-technique,
   not per-border-edge.
5. **Viewer rule** (see §5): detect skirt vertices as lower duplicates of boundary vertices, and
   draw a skirt quad only where the tile just outside its boundary edge is covered by a **coarser**
   LOD chunk (a real crack). Drop it when that tile is uncovered (open water) or covered at the
   same/finer level.

---

## 1. The vertex format and the "flag"

### 1.1 Vertex buffer: 16 bytes, three elements, no flag field — PROVEN

`0x141eb9400` builds the terrain vertex buffer (`FUN_141eb9400(param_1, count)`):

```
uVar12 = next_pow2(count);
aiStack_38[0] = uVar12 * 0x10;          // byte size
aiStack_38[1] = 0x10;                   // STRIDE = 16
aiStack_38[2] = 0;
FUN_14004f460(&uStack_28, "C4u_C4c_C4c", 0xb);   // element layout, 11 chars
...
FUN_14004f950(auStack_58, "TerrainNodeVB");
lVar10 = (*(code **)(*DAT_1462bc810 + 0x98))(DAT_1462bc810, aiStack_38, auStack_58, 0);
```

`0x141eb9650` builds the index buffer with `aiStack_38[1] = 2` (2-byte indices) and the name
`"TerrainNodeIB"`.

`C4u_C4c_C4c` is consistent with the bytes: 4 unsigned components (4 × u16 = 8 bytes: x, heightRaw,
z, u), then 4 bytes (normal RGB + UV-V low), then 4 bytes (tangent RGB + UV-V high) = 16 bytes.
The layout is independently proven by the shipped data (unit normals/tangents, `NuggetVertexCodec`)
and by the engine's own position decode in the ray-cast path (`posX = u16[0] * unitScale`,
`posY = u16[1]/256 − 128`, `posZ = u16[2] * unitScale`, `0x141dd7fd0`).

**There is no separate flag byte, bit or field in the vertex.**

### 1.2 The skirt marker is the sign of normal.Y — PROVEN

`0x141de0160` (`FUN_141de0160(param_1, ix, iz, origin, ..., param_9, param_10, out)`) is the
runtime terrain-vertex generator. It samples the height (`FUN_141dd87c0`) and the normal
(`FUN_141dd8b50`), then:

```
fVar1 = uStack_f8._4_4_;                 // normal.Y from FUN_141dd8b50
...
if (param_10 != '\0') {
    fVar1 = (float)((uint)fVar1 ^ DAT_14550f8c0);
}
```

`DAT_14550f8c0` is `00 00 00 80` = **0x80000000** (hex dump at `0x14550f8c0`), i.e. an IEEE sign-bit
flip. So `param_10 != 0` ⇒ **normal.Y is negated**.

`param_10` is the 10th argument (stack `[RSP+0x48]`). At the call sites in `0x141de0410`:

| call site | coordinates | `[RSP+0x48]` = param_10 |
|---|---|---|
| `0x141de05f6` | `(i, j)` 17×17 grid | `0` (`0x141de05c8 MOV byte [RSP+0x48],0x0`) |
| `0x141de0667` | `(i, 0)` | `1` (`0x141de0639 MOV byte [RSP+0x48],0x1`) |
| `0x141de06b1` | `(i, 16)` | `1` (`0x141de0680`) |
| `0x141de06f3` | `(0, i)` | `1` (`0x141de06c6`) |
| `0x141de073c` | `(16, i)` | `1` (`0x141de070c`) |

So: **grid vertices have normal.Y ≥ 0; the four skirt rows have normal.Y ≤ 0.** The marker means
"this vertex is part of a vertical skirt wall, use |normal.Y|" — i.e. a *skirt* marker, not an
edge-direction or stitching-level field. (The shader's `abs()` is not proven here; see UNKNOWN.)

### 1.3 The shipped pages do not carry the marker — MEASURED

Decoding all 8 `.tmc` pages of `moderate_3rdparty06_01` (67,833 vertices):
`normal.Y` byte range is **138..255**, i.e. **0 vertices with normal.Y < 0** at every level.
The shipped skirt vertices have *byte-identical* normal/tangent/UV to their partner grid vertex;
only the two height bytes differ.

⇒ Our decoder's `NuggetVertexCodec.Decode` (`skirt = normal.Y < 0`) is wrong for shipped pages.
It is right only for runtime-generated meshes.

---

## 2. Are skirts baked into the pages or generated at runtime? — BOTH, proven

### 2.1 The shipped pages contain them — MEASURED + code

`0x141ddf4c0` is the mesh upload job (called from `CTerrainBakeQueue::RunPending` `0x141da5590`
at `0x141da5669`). It reads the page data object at `node+0x18` and copies the two vectors
straight into GPU buffers:

```
lVar1 = *(longlong *)(*param_1 + 0x18);                 // page cell (source data)
uVar3 = (*(lVar1+0x30) - *(lVar1+0x28)) >> 4;           // vertexCount = (end-begin)/16
plVar4 = FUN_141eb9400(lVar5, uVar3);                   // TerrainNodeVB, stride 16
memcpy(VB, *(lVar1+0x28), vertexCount*16);
*(u32*)(job+0x24) = (*(lVar1+0x18) - *(lVar1+0x10)) >> 1;   // indexCount = (end-begin)/2
plVar4 = FUN_141eb9650();                               // TerrainNodeIB, 2-byte indices
memcpy(IB, *(lVar1+0x10), indexCount*2);
```

No index is rewritten and no skirt is synthesised on this path. The skirts are in the file.

Measured structure of the shipped chunks (all 1,148 chunks of the island):

* at LOD 2/3 each chunk's top mesh covers its full node rectangle; at coarser levels some chunks
  have interior holes, but the boundary-edge rule below still holds;
* **skirt vertex = one duplicate of each open-boundary vertex** (same X/Z, lower height), appended
  after the top vertices;
* the duplicate has the same normal, tangent and UV as its partner (raw bytes differ only in the
  two height bytes);
* **all skirt triangles are the trailing index range** of the chunk (verified for every chunk at
  every level: 852/213/59/16/4/1);
* a skirt quad is `(topA, topB, skirtB, skirtA)` — 2 triangles per boundary edge.

Skirt height drop (top minus bottom, raw units; world = raw/256; `NodeSizeWS(L) = 2^L`):

| level | NodeSizeWS | measured drop (raw) | world | drop / NodeSizeWS |
|---:|---:|---|---:|---:|
| 2 | 4 | 41 (10,718×), 40 (387×) | 0.1602 / 0.1563 | 0.0400 |
| 3 | 8 | 82 / 81 | 0.3203 | 0.0400 |
| 4 | 16 | 164 / 163 | 0.6406 | 0.0400 |
| 5 | 32 | 328 / 327 | 1.2813 | 0.0400 |
| 6 | 64 | 655 / 656 | 2.5586 | 0.0400 |
| 7 | 128 | 1311 / 1310 | 5.1211 | 0.0400 |

i.e. the offline baker used **drop = 0.04 × NodeSizeWS world units** (≈ 10.24 raw units per
NodeSizeWS unit). No float 0.04 constant tied to this was found in the exe (see UNKNOWN).

### 2.2 The engine can also generate them at runtime — PROVEN

`0x141de0410` (called from `0x141ddf4c0` when the gate below is true) builds a node mesh from the
height map:

* **VB: 0x165 = 357 vertices** (`0x141de0542 MOV dword [R12+0x20],0x165`) = 17×17 grid (289) +
  4×17 skirt rows (68);
* **IB A: 0x500 = 1280 indices** (`0x141de076b`) = 16×16 quads × 4 indices (1,024) + 4 sides ×
  16 quads × 4 indices (256);
* **IB B: 0x600 = 1536 indices** = 16×16 quads × 6 indices, grid only, no skirt;
* `0x141de045e MOV byte ptr [RCX+0x48],0x1` marks the object as "has the two-IB layout".

Skirt-row index ranges (from the IB-A index arithmetic in `0x141de0410`):
`0x121..0x131` = 289..305 (z=0 side), `0x132..0x142` = 306..322 (z=16 side),
`0x143..0x153` = 323..339 (x=0 side), `0x154..0x164` = 340..356 (x=16 side).

Skirt depth in the runtime generator (`0x141de04c6..0x141de04d7`):

```
XMM10 = (float)(island+0xac << lod)     // node size in cells (32 << lod)
XMM10 *= island+0xb0                    // × unitScale  -> NodeSizeWS in world units
XMM10 ^= [0x14550f8c0]                  // negate (sign bit)
XMM10 *= [0x14550d4cc]                  // × 1/64   (0x3C800000)
```

⇒ runtime drop = **NodeSizeWS / 64** (0.0625 world at LOD 2) — a *different* constant from the
shipped pages' 0.04 × NodeSizeWS.

Gate (in `0x141ddf4c0`):

```
if (FUN_141eb74d0() != 0 &&
    *(char *)(island+0xe4) != 0 &&
    (*(uint *)(job+0x2c) & 0x3c00000) < 0x1000001)   // LOD < 4
        FUN_141de0410(job);
else
        upload the serialized arrays;
```

`FUN_141eb74d0` (`0x141eb74d0`) returns `~((terrainManager+0xb8 >> 2) & 1) & 1`, gated by the
quality setting `DAT_1462bc5e8+0x179` — a global "runtime mesh generation" toggle. So both paths
exist: shipped pages (default/fallback) and runtime generation for LOD < 4 when enabled.

---

## 3. When does the engine draw a skirt? — PROVEN

### 3.1 Shipped meshes: always, the whole buffer

`0x141de4da0` is the per-list terrain draw (reached from the opaque/reflection/shadow pass
callbacks `0x141c39550 / 0x141c39500 / 0x141c39400` → `0x141de4c10` → `0x141de4da0`).
The index-buffer choice is:

```
141de52bf MOV EAX,[RSI+0x24]        ; countA
141de52c2 MOV RCX,[RSI+0x10]        ; IB A   (with skirt)
141de52d4 CMP byte ptr [0x1451fa2d0 + R13],0
141de52d9 JNZ 141de52ec             ; table[tech] != 0 -> keep IB A
141de52db CMP byte ptr [RSI+0x48],0
141de52df JZ  141de52ec             ; mesh+0x48 == 0 -> keep IB A
141de52e1 MOV EAX,[RSI+0x28]        ; countB
141de52e4 MOV RCX,[RSI+0x18]        ; IB B   (no skirt)
141de56d3 CALL qword ptr [RAX+0xa8] ; indexed draw: idxCount=[RSP+0x54], vtxCount=[RSI+0x20]
```

`R13` is the technique id: `0x141de4e2f MOV R13D,[RSP+0x110]` (the 5th argument) and
`0x141de4e3a CALL 0x141cdd150` (`BeginTechnique(effect, technique)`).

`0x1451fa2d0` bytes: `00 00 01 00 01 00 01 00 01 00 ...` ⇒ `table[2]=table[4]=table[6]=table[8]=1`,
all other listed techniques 0.

Consequences:

* For a **shipped** mesh, only IB A exists. `0x141ddf4c0` creates `+0x10` (IB A) and never touches
  `+0x18`; `mesh+0x48` is zero (constructor `0x141ddf3a0` `MOV byte ptr [RCX+0x48],AL` with EAX=0,
  and no other writer of `+0x48` was found in the terrain module — scans listed in §7). So the draw
  always takes IB A: **the shipped skirt triangles are always drawn**, for every technique.
* For a **runtime-generated** mesh, `+0x48` is 1, so techniques 2/4/6/8 draw IB A (with skirt) and
  the other techniques draw IB B (no skirt). This is a per-technique, not per-edge, decision.

### 3.2 The per-node LOD selection that makes unconditional skirts work — PROVEN

`0x141de21d0` (`CTerrainMeshClusterTree::CollectNodes`) is where the engine decides which level is
drawn per node:

```
uVar33 = *(uint *)(node+0x2c);          // packed: x | z<<11 | lod<<22
uVar34 = uVar33 >> 0x16 & 0xf;          // this node's LOD
uStack_530 = *(uint *)(island+0xd8);    // minimum LOD for this island
...
if (uStack_530 < nodeLOD) {             // look at the four LOD-1 children
    childLod = (nodeLod) - 1;
    child = levelArray[childLod] + (x*2, z*2) ...
    bVar13 = child has a loaded mesh;
}
...
if ((minLod < nodeLod) && (bVar13)) {   // only if all finer children are absent
    ... collect this coarse node ...
}
```

and it streams a missing page with `FUN_141dde030(island+0x148, x/nodeCells, z/nodeCells, lod, ...)`,
which builds `"%ls%d/%d%s%d.tmc"` (`0x141dde030`, format string `0x145201d38`) and queues the load.

So a node is drawn at the finest level that has a mesh; a coarse node is drawn only where the finer
level left a hole. The skirt of the drawn node is then exactly the vertical wall that closes the
step to the neighbouring (finer) surface.

### 3.3 What the shipped data guarantees — MEASURED

For every chunk, for every boundary edge (edge used by exactly one top-mesh triangle), the tile just
outside the edge (1 cell past the midpoint along the outward normal) was classified:

* `neigh` = a chunk exists at the same level in that tile;
* `open` = no chunk at that level;
* `above` = the edge's top height is ≥ 32768 (world y ≥ 0, sea level); `below` otherwise.

| level | open+below | open+above | neigh+below | neigh+above |
|---:|---:|---:|---:|---:|
| 2 | 279 | **0** | 7,312 | 3,514 |
| 3 | 194 | **0** | 2,266 | 1,464 |
| 4 | 56 | **0** | 903 | 610 |
| 5 | 41 | **0** | 410 | 274 |
| 6 | 29 | **0** | 186 | 188 |
| 7 | 18 | **0** | 91 | 0 |

**No shipped skirt edge that faces an uncovered tile is above the water plane, at any level.**
That is why the engine can draw every skirt unconditionally: open-water skirts are submerged by
construction, and internal skirts are hidden by the same-level neighbour.

---

## 4. Is there a per-vertex edge direction or stitch level? — NO, proven

* **Runtime generator:** the four sides are encoded purely by **vertex index range** in the
  appended rows (289..305 = z=0, 306..322 = z=16, 323..339 = x=0, 340..356 = x=16; §2.2). There is
  no per-vertex side/level field — the only extra per-vertex datum is the normal sign (§1.2).
* **Shipped meshes:** one duplicate per open-boundary vertex, appended after the top vertices; the
  side is implied by the X/Z position. The skirt depth is baked into the height, not stored as a
  separate value. There is no stitch-level attribute and no second UV channel carrying one.
* The chunk document has only `Vertices`, `Indices`, `UsedMaterialBits` per chunk
  (`docs/anno1800/island/ISLAND-PAGES.md`; reader path `0x141ddecd0` looks up exactly those names).

---

## 5. What rule should the viewer use?

### 5.1 Detection (replace `normal.Y < 0`)

For each chunk, decode the 16-byte vertices and build the edge list from the **terrain** triangles
(triangles that contain no skirt vertex). Then:

* **boundary edge** = an edge used by exactly one triangle;
* **skirt vertex** = a vertex whose (X,Z) equals another vertex's (X,Z) and whose height is lower;
* **skirt triangle** = a triangle that references a skirt vertex.

This is exact on the shipped data: at LOD 2/3 it matches the boundary-edge endpoints for
852/852 and 213/213 chunks. At LOD 4–7 a handful of *interior-hole* boundary vertices lack a
duplicate (e.g. LOD 6 chunk 0: 87 duplicates for 89 boundary vertices), so do not assume
`skirtCount == boundaryCount`; classify per triangle.

A cheaper equivalent that also works: in every chunk the terrain triangles come first and the skirt
triangles are the trailing run (verified on all 1,148 chunks), so the skirt triangles are
`indices[3*T .. end]` where `T` is the number of terrain triangles. But the duplicate test is more
robust to future re-bakes.

### 5.2 Clipping (the rule the engine's data implies)

For each boundary edge of a chunk at level `L`:

1. Compute the outward direction in XZ (edge normal, pointing away from the chunk's top-mesh
   centroid).
2. Step just outside the edge (e.g. one cell at level `L`) and floor to the level-`L` tile grid.
3. Keep the edge's skirt quad (2 triangles) **iff that tile is covered by a chunk at a coarser
   level (`> L`) and not covered at level `L` or finer**.
4. Drop it if the tile is uncovered (open water) **or** covered at the same/finer level.

In our viewer, "covered" is already tracked: the build keeps a `occupied` tile set at the finest
level and emits coarse chunks only where finer tiles are empty. The same occupancy, evaluated at
the chunk's own level, gives the keep/drop decision.

Simplest safe variant that removes exactly the reported artefact and cannot remove a needed crack
filler: **drop any skirt triangle whose boundary edge is at or above sea level and whose outside
tile is not covered by a coarser chunk**. The shipped data guarantees such a triangle can only be
overdraw (there are none at all in the shipped pages).

### 5.3 Why this is the correct rule (engine evidence)

* The engine never has to clip because the shipped open-boundary skirts are all below sea level
  (§3.3) and the internal ones are covered by the same-level neighbour.
* The only engine mechanism that suppresses skirts is the runtime two-IB switch, and it is
  per-technique (§3.1), not per-edge.
* Therefore a viewer that draws *all* levels at once must do explicitly what the engine's LOD
  selection does implicitly: a skirt is only justified where a coarser surface meets a finer one.

### 5.4 About the two dark slabs

The shipped data rules out an above-water skirt on an uncovered boundary at every level (§3.3),
and our `IsSkirt` predicate is false for all 67,833 shipped vertices (so the 0.85 skirt tint is not
being applied to them). The slabs in `shot-moderate_3rdparty06_01.png` are therefore not explained
by shipped skirt geometry. They are consistent with the sea floor at the terrain-grid edge being
visible past the water quad's projected silhouette (water quad spans `GridWidth × GridHeight =
128 × 128` world; the terrain edge is ~8 world units below it). Check the water quad extent and the
camera projection before changing skirt logic; the skirt rule in §5.2 is still required for a
correct viewer.

---

## 6. Evidence index

| address | what it proves |
|---|---|
| `0x141eb9400` | TerrainNodeVB, stride 0x10, layout literal `C4u_C4c_C4c` |
| `0x141eb9650` | TerrainNodeIB, 2-byte indices |
| `0x141de0160` | `param_10` flips normal.Y sign (`^ DAT_14550f8c0`); height offset `param_9` |
| `0x14550f8c0` | `0x80000000` (sign-bit mask) |
| `0x14550d4cc` | `0x3C800000` = 1/64 (runtime skirt depth factor) |
| `0x141de0410` | runtime node mesh: 357 verts = 17×17 + 4×17; IB 0x500 with skirt, 0x600 without; `mesh+0x48 = 1`; 4 skirt rows with param_10=1 and drop = NodeSizeWS/64 |
| `0x141ddf4c0` | shipped upload: verbatim memcpy of the page's vertex/index vectors; runtime-generation gate |
| `0x141ddf3a0` | mesh-object constructor: `+0x48 = 0` |
| `0x141de4da0` | draw: IB A by default, IB B iff `table[0x1451fa2d0+tech]==0 && mesh+0x48!=0`; indexed draw at `0x141de56d3` |
| `0x1451fa2d0` | `table[2,4,6,8] = 1`, others 0 |
| `0x141de21d0` | per-node LOD: `node+0x2c>>22&0xf`, `island+0xd8` min LOD, LOD-1 child lookup, page request |
| `0x141dde030` | streams `%ls%d/%d%s%d.tmc` for a missing (x,z,lod) |
| `0x141de1aa0` | cluster-node grid, stride 0x30, packs `x | z<<11 | lod<<22` into `+0x2c` |
| `0x141eb74d0` | global runtime-mesh toggle (terrain manager `+0xb8` bit 2, quality `+0x179`) |
| `0x141c39550 / 0x141c39500 / 0x141c39400` | terrain opaque/reflection/shadow pass callbacks → `0x141de4c10` → `0x141de4da0` |

Measurement method (reproducible): `.tmc` chunks dumped with `SequenceCore --doc-attrs` (per-chunk
lengths) and `--doc-save-all` (concatenated `Vertices`/`Indices`), split by the per-chunk lengths,
then decoded with `u16 x, u16 heightRaw, u16 z, u16 u, u32 normal, u32 tangent`
(`world = heightRaw/256 − 128`, `normal = byte/255*2−1`). Node = `(minX, minZ) / (32 << level)`.

---

## 7. UNKNOWN

1. **UNKNOWN — which effect technique is the "main" one.** The table `0x1451fa2d0` is indexed by the
   technique id and is 1 for techniques 2/4/6/8, but the technique names/roles live in the compiled
   effect file, which was not decoded here. What is proven: techniques 2/4/6/8 draw the with-skirt
   IB for runtime meshes, the others the no-skirt IB.
2. **UNKNOWN — the primitive topology of the two runtime IB layouts.** IB A stores 4 indices per
   quad (strip/4-control-point) and IB B 6 indices per quad (triangle list); `0x141de4da0` does not
   set a topology, so it is set elsewhere (not found).
3. **UNKNOWN — where the shipped bake constant 0.04 × NodeSizeWS comes from.** It is measured
   exactly (40/41 raw at LOD 2, doubling per level) but no matching float constant tied to the mesh
   baker was located in the code paths examined; it may live in the offline build tool.
4. **UNKNOWN — whether the shipped `.tmc` pages were written by this exe.** The exe contains a
   FileDB mesh writer (`0x141e238b0` / `0x141ddecd0`, names `Vertices`/`Indices`/`UsedMaterialBits`)
   and the runtime generator, but the shipped pages were not traced to a specific producer.
5. **UNKNOWN — the exact meaning of `island+0xe4`** (the second gate on the runtime generator).
6. **UNKNOWN — the shader's handling of the negative normal Y** (the `abs()` claim in
   `NuggetVertex.cs` is not proven here; no shader bytecode was decoded in this pass).
7. **UNKNOWN — other writers of `mesh+0x48`.** Scans run in `.text` from `0x141d00000`:
   `C6 4? 48 01` (found only `0x141de045e`, the `+1` store in the runtime generator) and
   `88 4? 48` (found only `0x141ddf3c9` in the constructor and `0x141ddf477` in the clear, both
   zeroing). A register-indexed store would not be caught by these scans.
8. **UNKNOWN — why 2 interior-hole boundary vertices at LOD 6 lack a skirt duplicate** (and a few
   similar at LOD 4/5). The offline baker is not fully uniform at coarse levels; the per-triangle
   classification in §5.1 is unaffected.
