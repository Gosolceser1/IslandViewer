# Anno 1800 — terrain material blocks: format, coverage and compositing (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Render-side input for the island-port work (`docs/anno117/14-PORT-SCHEMA.md`,
`docs/anno1800/engine/ANNO1800-PORT-VALIDATOR-DESIGN.md` rule 7). Everything here is read from the
shipped shader `data/shaders/include/functions_terrain_internal.fxh` and from the viewer's port of the
bake (`src/IslandEditor.Viewer/Shaders/Terrain.hlsl`, citing `terrain_baking.fx`), unless marked.

## 1. Format (proven, shipped shader)

| array | resolution | one value holds | source |
|---|---|---|---|
| `MaterialIDs2` | one `R32_UINT` per **block** of `MaterialIDBlockSize`² material texels | 6 slots × 5-bit material ID (`>> 0, 5, 10, 15, 20, 25`, `& 31`) | `functions_terrain_internal.fxh` `SampleMaterialIDs` (texel / blockSize) |
| `MaterialAlphas2` | one `R32_UINT` per **material texel** | 6 slots × 5-bit alpha, `/ 31.0` — slot *k* is the alpha of the block's ID slot *k* | `SampleMaterialAlphas` |

So a texel can mix at most the six materials its block names; the alpha is per texel, the ID list per
block. ID 31 is the largest addressable material; IDs index the island's **material set**.

## 2. Coverage of one material (proven, shipped shader)

`GetCoverageFromInfo(id)` = Σ over the 2×2 neighbour texels (bilinear weights) Σ over the 6 slots
`[slotID == id] · alpha`. Consequences:

- **slot position does not matter** for a material's coverage — only which IDs the block lists and the
  alphas;
- the same ID in two slots simply **adds**;
- a material the block does not list has coverage 0 in every texel of that block.

## 3. Compositing order (proven: viewer port of `terrain_baking.fx:361-364`; order from the exe)

The six IDs of a block are **sorted by the material set's splat order** and composited sequentially
("over": `value = lerp(value, material, BlendSplat(alpha, coverage, AlphaSharpness))`, a material
under coverage 0.02 skipped, `terrain_baking.fx:107`). The splat order is
**GritEnabled = 0 materials first, then GritEnabled = 1** (`0x141de6f50` / `0x141de70be`;
`TerrainMaterialColors.SplatOrder`). So the **material set**, not the slot or the ID number, decides
which material paints over which.

## 4. What this means for a port

| question | answer | status |
|---|---|---|
| Can IDs be averaged or filtered? | No — categories; choose, never blend | proven by §1 |
| Does slot order need preserving? | No for coverage (§2); the composite re-sorts by splat order (§3) | proven |
| Does the **material set** need porting with the IDs? | Yes — the same ID is a different texture and a different splat position in another set; an ID-remapping table between sets is required | proven by §1/§3 |
| 117 → 1800 (map 4× wider per axis, `GridWidth/4` vs `/16`): how to merge 16 source texels into one 1800 texel and their IDs into one block of ≤ 6 | alphas: per material, the merged coverage is the average of the 16 source coverages (coverage is linear, §2) — **INFERRED** as the right target; IDs: the block must list the ≤ 6 materials with the most coverage in that block | **INFERRED** — the engine/editor's own drop rule when > 6 materials meet is **NOT FOUND** |
| 1800 → 117 (upsample 4× per axis) | each 117 texel inherits its 1800 parent's IDs and alphas (nearest); bilinear alpha upsampling is possible per material because coverage is linear | **INFERRED**; the 117 block format itself needs proof from the 117 shaders/exe |
| Is anything order-dependent left? | Only the material set's splat order (§3), which travels with the set | proven |

## 4b. Measured saturation and the two rasters (deepseek, 2026-11-07)

Shipped 1800 blocks are near-full: 6 distinct IDs in 70.5 % (`moderate_3rdparty06_01`) and 93.8 %
(`moderate_dst_02`) of blocks, never fewer than 5; 117 `celtic_island_3rdparty_pirate_01`: 2.5 % full.
One island each — not yet a population claim.

The map has **two rasters**: IDs per block, alphas per texel. Measured from the **array counts**
(not from `MaterialMapWidth`, which in 117 does not describe the alpha raster: 2,560 in the field
against a 320² array; `docs/anno117/14-PORT-SCHEMA.md` §8):

| island | extent | `MaterialIDs2` | ID blocks / WS / axis | `MaterialAlphas2` | alpha texels / WS / axis |
|---|---|---:|---:|---:|---:|
| 1800 `moderate_3rdparty06_01` | 4096 × 0.03125 = 128 WS | 16,384 | 1.00 | 65,536 (256²) | 2.00 |
| 1800 `moderate_dst_02` | 128 WS | 16,384 | 1.00 | 65,536 | 2.00 |
| 117 `celtic_island_3rdparty_pirate_01` | 10,240 × 0.03125 = 320 WS | 25,600 | 0.50 | 102,400 (320²) | 1.00 |

117 is **2× coarser per axis on both rasters**. (An earlier version of this section said 117's alphas
were finer; that compared `MaterialMapWidth` fields and was wrong.)

| | IDs | alphas |
|---|---|---|
| 117 → 1800 | 1 block → 2×2 blocks, no overflow (≤ 6 inherited) | 1 texel → 2×2 (upsample) |
| 1800 → 117 | 2×2 near-full blocks → 1: up to 24 materials for 6 slots (overflow is the normal case) | 2×2 → 1, summed per material (§2 linear) |

The exact ratios must be computed per island from the **array counts** and the extent, never from
117's `MaterialMapWidth`.

**Merge rule.** The writer of `MaterialIDs2` may not be in the game exe (maps are authored in the editor
and shipped baked). If a Ghidra scan finds no writer, the engine's rule is unrecoverable and a port uses
a **documented port rule**: keep the 6 materials with the largest summed coverage in the block and
renormalise the alphas, reported per island as the coverage it discards. Labelled ours, never the
engine's.

## 4c. Anno 117's material map, from its own shipped shaders (2026-11-07)

Read through the 117 index (`file_h.db`, verified against `checksum_h.db`; archive 27):
`data/shaders/include/functions_terrain_internal.fxh` (11,490 B, sha256 `78098e8c…`) and
`data/shaders/fx/terrain_baking.fx` (74,643 B, sha256 `19dc84c1…`). The 117 exe names the same fields
(`MaterialIDs2` `0x1455ea718`, `MaterialAlphas2` `0x1455ea6c8`, `MaterialIDBlockSize`, `MaterialMapWidth`,
`cMaterialIDTex`, `cMaterialAlphaTex` in `inventory-117\strings.tsv`).

| | Anno 1800 | Anno 117 | port impact |
|---|---|---|---|
| ID word | 6 × 5-bit, `>> 0,5,10,15,20,25`, `R32_UINT` | **identical bits**; stored as `R16G16_UINT` and recombined `(g << 16) \| r` — the shader notes it "works for old R32_UINT textures, too" | **none**: the packed values copy as they are |
| alpha word | 6 × 5-bit `/ 31`, per texel | identical | none |
| coverage | bilinear 2×2, Σ alpha · weight | bilinear kept, plus `GetMaterialCoverageBicubic` (the bake uses it: "bi-linear was good enough in Anno 1800, but for displacement mapping we need C1 continuity") | same data, smoother look in 117 |
| coverage cut | `< 0.02` skipped (`terrain_baking.fx:107`) | `< 0.001` skipped | a 1800 island in 117 shows faint layers 1800 dropped, and vice versa |
| splat blend | `BlendSplat` | `BlendSplatSmooth` | look difference only |
| composite order | material set splat order, grit-free first (`0x141de6f50`) | sequential "over" in `cSplatsBuffer` order, uploaded by the CPU (`terrain_baking.fx` 117, splat loop) | order is a **CPU rule in each exe**; the 117 one is NOT TRACED |
| per-splat data | `Repetition`, `AlphaSharpness`, grit flag | plus `DisplacementFloor/Ceil`, `TSF_DISPLACEMENT_ADD`, `TSF_USE_BICUBIC_ALPHA_AND_HEIGHT_SAMPLING` | 117 material sets carry displacement fields 1800 has no equivalent for |

So the **material map data is binary-compatible** between the games; what is not compatible is the
raster density (§4b), the material **set** the IDs index, the splat order and the 117-only displacement
parameters.

## 5. Open, and what would settle it

1. **Who builds a block, and the > 6 rule** — the editor/bake that writes `MaterialIDs2`. Settle by
   tracing the writer in `Anno1800.exe` (Ghidra `role` must say WRITER), or measure on shipped
   islands: does any block list 6 distinct non-zero IDs, and are the listed IDs always the six largest
   coverages of the block's texels?
2. **The 117 material format** — 117's `functions_terrain_internal.fxh` equivalent (slot count, bit
   width, block size), from the 117 shipped shaders.
3. **Engine reads the arrays' contents** — already recorded: `rd3d::CTerrainIsland::SerializeBinary`
   fills `MaterialIDs2` into `CTerrainIsland+0x1c8` at `0x141dd7040 CALL FUN_1400978b0` and
   `MaterialAlphas2` into `+0x1e0` at `0x141dd7056` (`docs/anno1800/readers/READER-RD3D-HEADER.md`
   :264-265). That function reaches both read and write primitives (`AGENTS.md`, "direction not
   established"), so "this path reads" stays INFERRED until the mode flag for the island-load call is
   traced. The engine also cross-checks the sizes (`MaterialIDs2 = (MaterialMapWidth/BlockSize)²`,
   `MaterialAlphas2 = MaterialMapWidth²`, `0x141c72aaa…0x141c72b3b`), so a port must make
   `MaterialMapWidth` the real alpha edge (117 ships 2,560 against 320²).
4. **The writer of the block content.** The exe's write side is the same serializer
   (`FileDb_WriteTag`, `0x141dd6ba5`), which writes the in-memory arrays back; nothing found so far
   *builds* a block from painted coverage, which is consistent with the maps being authored in the
   editor and shipped baked. Absence not proven (no exhaustive scan) — until one is found, the port
   uses the documented coverage-max rule of §4b.
