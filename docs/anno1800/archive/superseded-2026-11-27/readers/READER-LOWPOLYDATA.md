# `LowPolyData` — the shipped distance-cluster geometry

Game: 1800        Topic: readers
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

Scope: the `LowPolyData` block a `.brp` (`Prop/LowPolyData`) or `.bfg` (`Config/LowPolyData`) carries —
its field map, how each field was established, its population, and what the viewer does with it. It is
the geometry the distance-cluster pass merges; it is **not** a render LOD.

Companions: `docs/anno1800/island/PROP-MODELS.md` §5 (the `.brp` container),
`docs/audit/READER-UNREAD-2026-11-10.md` §2.5 and §3.4 (the earlier "20-byte stride, 8 bytes not
decoded" state this document replaces), `Rendering/Clusters/*` (the consumer),
`src/IslandEditor.Viewer/Assets/LowPolyData.cs` (the reader).

---

## 1. Where it is read, in the exe

| | |
|---|---|
| `FUN_141cd6b50` | the block reader. It builds the literal `"Vertices"` as an MSVC SSO string (`0x7365636974726556` = `V e r t i c e s`, size 8 at `uStack_a8`, capacity 15 at `uStack_a0`) and looks it up by FNV-1a-64 (`0xcbf29ce484222325`, `*0x100000001b3`) against the document's name table. Same function form as `ProbeGrid.Read` uses for `Occlusion`. |
| `FUN_141cc6140` | descends into the block: `0x141cc697f lea rdx,[0x1451ebc88]` → `FUN_140098f20(doc,"LowPolyData")`. |
| `FUN_141cd51d0` | reads one texture set: `0x1451ec808`→`+0x00` `DiffTexFileName`, `0x1451ec868`→`+0x20` `GlossTexFileName`, `0x1451ec850`→`+0x40` `MetalTexFileName`, `0x1451ec884`→`+0x60` `MinUV`, `0x1451ec87c`→`+0x68` `MaxUV`, then `DiffAlphaData` / `GlossMetalData` by FNV hash. |
| `rd3d::CLowPolyData::Add` `0x141cd9050` | writes the **same 20-byte record** at run time into `*((RCX + 0x20))` with stride `0x14`. This is what pinned the vertex map. |

All of `0x141cd2240`, `0x141cd3010`, `0x141cd3a30`, `0x141cd6b50`, `0x141cd9050`, `0x141cdb240` sit in
one address neighbourhood — the `RenderEngine/Common/DistanceCluster` module (its source path string is
`…\Common\DistanceCluster\LowPolyData.cpp` at `0x1451ec2d0`). The block is therefore the distance
cluster's geometry, not a "fused prop" file format.

## 2. The block

```
Prop/LowPolyData  |  Config/LowPolyData
  Vertices   20·n    see §3
  Indices     2·m    m u16 indices, m divisible by 3
  BoxMin     12      f32×3, exact union of the positions
  BoxMax     12      f32×3, same
  Flags       4      u32 — MEANING NOT FOUND
  TextureSets/None × k   DiffTexFileName (UTF-16LE path), [GlossTexFileName, MetalTexFileName],
                         [MinUV (8)], MaxUV (8), DiffAlphaData, GlossMetalData
  Materials/None  × k    Type (1), [GlossFactor (4)], Color (16 = f32×4), TexSetIdx (4)
```

`GlossFactor` and `MinUV` are **optional** per record: `cypress_tree_02.brp`'s material is
`[Type, Color, TexSetIdx]` with no `GlossFactor`, and neither `cypress_tree_02.brp` nor
`baobab_tree_large_01.brp` ships a `MinUV`. The reader treats a missing gloss as `null` and a missing
`MinUV` as `(0,0)`.

### 2.1 The atlas tiles are the whole mip chain

`DiffAlphaData` is **1,360 B** and `GlossMetalData` **680 B** on every block observed. Those are exactly
the four-level chains of a 32×32 tile: BC3 = 1,024 + 256 + 64 + 16 = 1,360 and BC1 = 512 + 128 + 32 + 8
= 680. That is independent confirmation of the port's `ClusterAtlasMips = 4` (32/16/8/4) and of the
atlas packer's two targets (`cDstTexDiffAlpha` BC3, `cDstTexGlossMetal` BC1). The port still
re-derives the tiles from the prop texture instead of uploading these blocks (see
`RO-CLUSTER-ATLAS`); the byte counts now say the shipped blocks are directly usable.

## 3. The vertex — 0x14 bytes

| offset | type | field | evidence |
|---:|---|---|---|
| `+0x00` | f32 | x | data: box == exact union of positions |
| `+0x04` | f32 | y | same |
| `+0x08` | f32 | z | same |
| `+0x0c` | u16 | u | `0x141cd989e` `[… + 0x3*4] <- TRUNC(clamp(uv, 0.015625f, 0.984375f) * 65535f)` |
| `+0x0e` | u16 | v | `0x141cd98ab` `[… + 0xe] <- TRUNC(clamp(…)*65535f)` |
| `+0x10` | u16 | **not established** | `0x141cd98af` stores `0xffff`; `0x141cda4dd` stores `bitIndex >> 5` |
| `+0x12` | u16 | not written by either path | — |

Positions are **model-local metres, the same frame the `.rdm` uses**: `baobab_tree_large_01.brp`
box `(-6.672,-0.993,-3.473)..(4.684,8.227,6.961)` against its own `.rdm`'s
`(-6.57,-0.993,-3.48)..(4.684,8.508,6.734)`, and **534 of its 1,902 vertices sit at a position an
`.rdm` vertex also has, bit-exactly**.

### 3.1 The UV has to be scaled by the texture set's `MaxUV`

The stored pair is a unorm16 pair over the node's whole texture. The mesh's UV is

```
uv = MinUv + (stored / 65535) * (MaxUv - MinUv)
```

On the same 534 exact-position matches of `baobab_tree_large_01.brp` (`MaxUV = (1, 0.625)`):

```
stored u 43839 -> 0.66894   .rdm u 0.66895     (equal)
stored v 29515 -> 0.45037   .rdm v 0.28149     (0.45037 * 0.625 = 0.28148)
```

and the same on 11 more matched vertices, ratio 0.625 ± 0.0002 every time. The `MinUV ≠ 0` arm is
**INFERRED**: no shipped block was found with a non-zero `MinUV`, so the affine form is applied and a
block that shipped one would be reported.

### 3.2 What is not established

- **`+0x10`** is 0 on the tree impostors and 1, 2 on solid meshes (non-zero on 53,558 of the 67,689
  `.brp` vertices, in 416 files). Tested and rejected as a normal: mean `dot(·, .rdm normal)` is
  −0.03 for `2b/255-1`, −0.03 for `(b−128)/127`, −0.13 for R10G10B10A2 and −0.02 for octahedral
  2×16-bit. Nothing was shown to consume it. The reader keeps it as `Vertex.Unread` and the cluster
  pass does not use it.
- **`Flags`** is `2` on every block examined; `CLowPolyData::Add` ORs its *own* `+0x98` bits
  (`0x8` at `0x141cd913c`, `0x20` at `0x141cd9f47`, `&UNK_1451ebf80[param_6]` at `0x141cda691`), which
  is a different object, so no file field is proven to mean anything.
- **The 0xa8-byte material record** is a *runtime* record, not this block's `Materials/None` (which is
  1+4+16+4 = 25 B). Established: stride `0xa8` (`0x141cda23e` `+= 0xa8`; `lVar15 += 0xa8` in the
  container walk of `FUN_141cd9050`), consumed by the atlas allocator `FUN_141e71830(uVar16, record, 0)`
  at `0x141cda26a`, keyed by `FUN_141cd5070`. Two fields are *reached* — `+0x20` compared to 1 and
  `+0x38` compared to 0 at `0x141cd9f47`'s guard — but their meaning is **not established**, and the
  fill site was not found (a `stores` sweep of `0x141cd9050`, `0x141cd51d0` and
  `FUN_141e71830`/`FUN_141e72ba0`/`FUN_141e725d0` did not produce it).

## 4. Population (whole install, 2026-11-15)

| | |
|---|---|
| `.brp` + `.bfg` scanned | 11,309 |
| carry a `LowPolyData` block | 8,429 |
| carry **non-empty** geometry | **4,358** (606 `.brp`, 67,689 vertices) |
| `.brp` whose `.prp` names an `.rdm` | 595, of which 472 have ≥1 bit-exact vertex match |

Fidelity varies per prop and that is shipped, not a gap:

- most **trees** are **impostor crosses** — `cypress_tree_02.brp` 12 v / 36 i, `tree_fir_01_var0.brp`
  20 v / 30 i, `tree_moderate_0x_varN.brp` 12–13 v / 18–36 i. The whole tree (trunk included) is in the
  texture on three crossed quads, doubled (`0 1 2 / 1 0 3` then the reversed triple) to be double-sided.
- a few are real meshes — `tree_moderate_05_var1.brp` 692 v / 1,764 i, `baobab_tree_large_01.brp`
  1,902 v / 2,259 i.

Two of the files named in the task brief are **empty**, which is why the reader must treat "present"
and "has geometry" as different states:

```
data/dlc03/…/icebergs/iceberg_01.bfg              368 B   Config/LowPolyData Vertices(0) Indices(0)
data/cdlc05/…/canal/irrigation_channel_3way_01.bfg 10,728 B  Config/LowPolyData Vertices(0) Indices(0)
data/dlc03/…/icebergs/iceberg_01.brp            38,632 B   no LowPolyData node at all (ProbeGrid only)
```

## 5. What the viewer does

`LowPolyData.Read` → `ClusterGeometry.FromLowPoly` → `ClusterBuilder` merges it. A model whose block is
absent or empty falls back to the prop's coarsest `_lodN` (the previous behaviour) and the run prints
both counts. On `campaign_moderate_player01_01`: **110 of 286** models on the shipped block (46,276
vertices / 30,395 triangles over 76 unique documents), 176 on a render LOD (120 coarser `_lodN`, 56 base
mesh), reasons printed (116 blocks present but empty, 60 siblings with no block).

The gather rule, the 16 m octree cells, the 8-byte packed vertex, the two atlases, the budget and the
material/tint/gloss terms are unchanged.
