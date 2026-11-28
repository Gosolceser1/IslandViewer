# 18 — Port rules: which island rules survive a port between Anno 117 and Anno 1800

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Question: **for every island in both games, which of its own game's rules would survive a port to the
other game?** This is a static rule matrix over the shipped documents. Nothing is converted, nothing
is rendered, and no engine is run.

Companion data: **[port-rules.csv](data/port-rules.csv)** — 7,582 rows = 446 islands × 17 rules, no
sample. Columns `island,game,region,size,rule,value,expressible_in_other,note`.

Read-only. Nothing under either install was written. Scratch scripts and every intermediate table
live in `%TEMP%\opencode\anno117\portrules\` (§8). No file under `tools/`, `src/` or another doc was
modified. Ghidra, the game and the viewer were not run; the only executable used is the project's own
`SequenceCore --island-audit` (the whole-population reader gate, §2.4).

---

## 0. The answer

| | 117 → 1800 | 1800 → 117 |
|---|---|---|
| rules that survive unchanged (**DIRECT**) | 10 of 17 | 10 of 17 |
| rules that need a rewrite (**TRANSFORM**) | 3 of 17 | 2 of 17 (+1 for 203 islands) |
| rules that are **LOST** | 4 of 17 | 4 of 17 (+1 for 98 islands) |
| islands with at least one LOSS | **145 / 145** | **301 / 301** |
| rows | 1,450 DIRECT / 435 TRANSFORM / 580 LOSS | 3,010 DIRECT / 805 TRANSFORM / 1,302 LOSS |

1. **The geometry, page and LOD core ports unchanged.** `GridWidth = 32 × MapSize`, `UnitScale
   0.03125`, the `ceil(log2(MapSize)) + 1` ladder, `MinMeshLevel`, `NodeSize 32`, `PageSize 512`,
   `NodesPerMeshCluster 32`, `TintPageSize 512`, the `ladder − 4` height/tint level count and the
   bitmap length rule are the same field with the same meaning in both games — 10 rules, DIRECT,
   145/145 on the 117 side and 301/301 on the 1800 side, except that the 1800 benchmark fixture
   ships neither `MinMeshLevel` nor `HasMeshArray`.
2. **Four rules are lost in both directions, on every island, for schema reasons only**:
   `MaxMeshLevel` (117 has it, 1800's documents do not), `TintsMap`/`SlushMap` (1800 has them, 117
   does not), `TintMapWidth`/`TintMapHeight` (same), `CoarseDisplacementMap` (117 has it, 1800 does
   not). No island, size or region escapes them.
3. **`MaterialSetFileName` is not 117-only.** 04-ISLANDS §3.2 measured it on one 1800 document
   (`moderate_l_01`, which does not carry it) and described it as a 117 addition; over the population
   it is an **era** addition on the 1800 side too. 1800's own documents carry the field on **203 of
   301** islands; the 98 that do not are the base-game `moderate` pool (94), two campaign islands and
   two special islands. That is the **only** rule whose outcome varies by region, and the only
   per-island variation in the matrix that changes a verdict.
4. **The 65,736 B L0/L1 placeholder is a 117 signature, not a shared rule.** 1800's L0 pages measure
   21,622 B on 92 islands, 65,728 B on 28, 65,736 B on 24, and the other 113 islands each have their
   own value — 113 distinct L0 sizes over the 257 islands that ship mesh pages. The rule that survives
   is "L0/L1 carry no geometry, L2 does"; the byte count does not.
5. **Size predicts nothing; region predicts exactly one rule.** All 13 117 world sizes (64…960) and
   all 7 1800 world sizes (64…768) produce identical verdicts. The only regional effect is
   `MaterialSetFileName` in the 1800 → 117 direction, and it tracks *pool era* (base game vs DLC),
   not climate: every `colony01/02/03` and `scenario02/03` island has it, 94 of 95 `moderate` islands
   do not.

---

## 1. Population and coverage

| game | islands | how counted | source |
|---|---:|---|---|
| Anno 117 | **145** | 145 `.a7m`, 145 `.a7minfo`, 145 `rd3d.data` (1:1) | `docs/anno117/islands-117.csv`, 04-ISLANDS §1.1 |
| Anno 1800 | **301 live** | 301 `.a7m` with `flags=0` in `maindata\file.db`; 3 further `.a7m` records carry `flags=8` (tombstones) = 304 index records | this pass, `index1800.tsv`; agrees with `SequenceCore --island-audit` ("islands 301 audited 301") and with `docs/evidence/1800/audit/SCALE-CROSSREF-2026-11-07.csv` (301 rows) |

**The 1800 count does not match 04-ISLANDS §5.** That document states "1800 ships 860 `.a7m` against
301 `.a7minfo`". The index walk cannot reproduce 860: it finds 304 `.a7m` records, 3 of them deleted,
and 301 live `.a7minfo` — and the project's own reader resolves exactly 301 islands. The 860 is most
likely a directory-walk count over the 34 `.rda` files that includes superseded copies re-shipped by
`zz_patchfiles_*` (INFERRED — not re-run here). Every number in this document uses the 301 live
index islands. Recorded as an open question in §7.

Regions, as the pool paths and island names state them (not a climate guess):

| game | region | islands | sizes present |
|---|---|---:|---|
| 117 | celtic | 45 | 64, 128, 192, 256, 320, 384, 512 |
| 117 | roman | 44 | 128, 192, 256, 320, 384, 448, 512, 768 |
| 117 | egypt | 56 | 256, 320, 384, 448, 512, 576, 640, 704, 960 |
| 1800 | moderate | 95 | 64, 128, 192, 256, 320, 384, 768 |
| 1800 | colony01 (New World) | 77 | 64, 128, 192, 256, 320, 384, 768 |
| 1800 | colony02 (Arctic) | 27 | 128, 192, 256, 320, 384 |
| 1800 | colony03 (Enbesa) | 33 | 64, 128, 192, 256, 320, 768 |
| 1800 | scenario02 | 14 | 128, 192, 320 |
| 1800 | scenario03 | 37 | 64, 128, 192, 256, 320 |
| 1800 | campaign | 9 | 192, 320, 384 |
| 1800 | special (`community_island`, `ggj_*`, `hub_*`, `trader_*`) | 8 | 192, 256, 320, 384 |
| 1800 | benchmark fixture (`data/sessions/_benchmark/...`) | 1 | 320 |

117 world sizes (13): 64×1, 128×23, 192×5, 256×25, 320×20, 384×11, 448×17, 512×29, 576×5, 640×1,
704×2, 768×1, 960×5. 1800 world sizes (7): 64×28, 128×105, 192×41, 256×13, 320×82, 384×29, 768×3.

### 1.1 FileDB version is an island-level property in 1800, and uniform in 117

Measured on the shipped bytes (last `u32` of each document, §2.2):

| document | 117 | 1800 |
|---|---|---|
| `.a7minfo` | v3 on 145/145 (04-ISLANDS §2.1) | 180 unpadded-varint, 84 sentinel `-3`, 37 sixteen-byte `-2` footer |
| `rd3d.data` | v3 on 145/145 (04-ISLANDS §3.2) | **the same split as the island's `.a7minfo`** — 180 / 84 / 37 |

The two documents of one 1800 island always share a version: 301/301 by the framing test and 71/71 by
full decode. So an island is v1-or-v3 as a unit, and a converter must handle both framings per island
rather than per game. This is a *new* measurement: 04-ISLANDS §2.1 classifies the 301 `.a7minfo` as
"v1 209, v3 62, -2 30", which does not reproduce here (§7).

---

## 2. Method, and what was actually read

### 2.1 I/O budget

| read | volume | coverage |
|---|---:|---|
| `maindata\file.db` (589,185,296 B), mmap streaming walk | 5 passes ≈ 2.9 GB | every one of the 1,048,916 records; 156,133 island-family records kept |
| `.a7minfo`, whole file | **625,331 B** (641–7,088 B each) | 301/301 |
| `rd3d.data`, **prefix only** — at most 64 KB of the member, inflating at most 32 KB | **19.1 MB** total | 301/301 headers |
| `.a7m`, whole bundle — for the fields that only exist at the *end* of the document | **140.8 MB** | **71 of 301**, stratified: 41 (region, size) cells, up to 2 islands per cell |
| `SequenceCore --island-audit` on the 1800 install | one full-population run | 301/301, the sanctioned reader gate |
| Anno 117 install | **0 bytes** | the 145 rows come from `docs/anno117/islands-117.csv` and 04-ISLANDS, as instructed |

No `.a7m` was extracted for the whole population: reading all 301 bundles would be 418.6 MB, and the
only fields that need the document tail (the dictionaries, `PropGrid/FileNames`, the tag set) were
sampled instead and are reported as sampled.

### 2.2 The two document framings (needed to reproduce any of this)

The 1800 `rd3d.data` documents are not all v3. Two framings ship, and the difference is not cosmetic:

```
v3  (last u32 == 0xFFFFFFFD, or 0xFFFFFFFE for the 16-byte footer)
    record := u32 size ; u16 id ; u16 0 ; value[size] padded to a multiple of 8
    tag    := id in 1..0x7FFF, size 0 ; id == 0 closes the level
    dictionaries at len-16 (tag) and len-12 (attribute): u32 count, u16 id[count], names

v1  (last u32 is the dictionary offset — no sentinel)
    record := u16 id ; varint size ; value[size]      <- NO padding, odd offsets are normal
    tag    := u16 id only, no size field
    dictionaries at the offset held in the last u32: u8 count, then (name NUL, u16 id) * count, twice
```

Worked example — `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` →
`rd3d.data`, 11,038,181 B, v1 framing:

```
0    02 00                          tag 2 = Terrain
2    01 80 04 02 00 00 00           Version = 2
9    02 80 04 00 30 00 00           GridWidth = 12288
16   03 80 04 00 30 00 00           GridHeight = 12288
23   04 80 04 20 00 00 00           NodeSize = 32
30   05 80 04 00 00 00 3d           UnitScale = 0x3D000000 (0.03125)
58   09 80 04 00 06 00 00           TintMapWidth = 1536
132  03 00                          tag 3 = Levels
134  01 00                          tag 1 = None (level 0)
136  01 80 04 01 00 00 00           per-node Version = 1
143  04 00 14 80 04 80 01 00 00    MinYArray, 384 x 384
...  16 80 80 80 12                map, varint 0x48000 = 294,912 B  (384 x 384 x 2)
608468  LevelSizeX = 384 ; LevelSizeZ = 384 ; NodeSizeWS = 1
```

The varint is little-endian 7-bit groups with bit 7 as the continuation flag (`80 80 12` = 294,912;
`80 c0 04` = 73,728; `80 80 24` = 589,824). The level node's `Version = 1` is a per-node field
(INFERRED: it is the same attribute id as `Terrain/Version`, which is 2 at the root).

### 2.3 Validation (so the prefix parse is not taken on trust)

| check | result |
|---|---|
| prefix header vs `SequenceCore --island-audit`, 13 fields (`GridWidth`, `GridHeight`, `NodeSize`, `PageSize`, `MinMeshLevel`, `NodesPerMeshCluster`, `TintPageSize`, `TintMapWidth`, `TintMapHeight`, `MaterialMapWidth`, `MaterialMapHeight`, `MaterialIDBlockSize`, `HeightPageBorderTexels`) | **301/301 agree**, except the benchmark fixture, where the audit itself reports `MinMeshLevel` and `HasMeshArray` absent |
| `MapSize(.a7minfo) × 32 == GridWidth(rd3d)` | **301/301** |
| `ActiveMapGrid` bitmap length `== y × align4(ceil(x/8))` | **301/301** |
| `TintMapWidth == GridWidth / 8` and `TintMapWidth == TintMapHeight` | **301/301** |
| dictionary parse vs the reader's `MaterialSetFileName` presence | **71/71** |
| 117 per-island ladder/grid/unit from `islands-117.csv` against the rule formulas | **145/145** |

### 2.4 What "the project's reader says" means here

`SequenceCore --island-audit "<Anno 1800>" <out>` printed `islands 301 audited 301 with findings 1
failed 0`. The one finding is the documented benchmark fixture
(`data/sessions/_benchmark/islands/benchmark_island`, "field(s) absent, substituted with 0 by the
reader: Terrain/MinMeshLevel, Terrain/Levels/None/HasMeshArray"). CSV:
`%TEMP%\opencode\anno117\portrules\audit1800.csv`. This is the same gate whose 117-side result is
04-ISLANDS §6.3.

---

## 3. The 17 rules, one at a time

`value` in the CSV is the island's own measurement. `expressible_in_other` means: *can the other
game's document express this rule as this island states it?*

* **DIRECT** — the other game has the same field with the same meaning and the same value.
* **TRANSFORM** — the other game has a field that carries the rule, but the representation or the
  value namespace differs; the transform is named.
* **LOSS** — the other game's schema cannot carry it: either the field does not exist there
  (present → nothing to write), or it does and this island has nothing to put in it
  (absent → the port must invent a value). Both are losses of shipped information.

| # | rule | 117 document (source) | 1800 document (source) | 117→1800 | 1800→117 |
|---|---|---|---|---|---|
| 1 | `grid_width_32x_mapsize` | `GridWidth = 32 × MapSize` 145/145 (04-ISLANDS §3.2) | 301/301, `MapSize` from `.a7minfo` | DIRECT | DIRECT |
| 2 | `unit_scale` | `0.03125` (`0x3D000000`) 145/145 | 301/301, same bit pattern | DIRECT | DIRECT |
| 3 | `lod_ladder` | `ceil(log2(MapSize))+1` 145/145 (§4.1) | 301/301, `levelGrid` 7…11 levels | DIRECT | DIRECT |
| 4 | `min_mesh_level` | 2, 145/145 | 2, 300/301 (benchmark absent) | DIRECT | DIRECT |
| 5 | `max_mesh_level` | 12, 145/145 | **no such field**: 0/71 sampled documents carry the name | **LOSS** | **LOSS** |
| 6 | `node_size` | 32, 145/145 | 32, 301/301 | DIRECT | DIRECT |
| 7 | `page_size` | 512, 145/145 | 512, 301/301 | DIRECT | DIRECT |
| 8 | `nodes_per_mesh_cluster` | 32, 145/145 | 32, 301/301 | DIRECT | DIRECT |
| 9 | `tint_page_size` | 512, 145/145 | 512, 301/301 | DIRECT | DIRECT |
| 10 | `height_tint_levels` | `ceil(log2(MapSize/16))+1` = ladder−4, 145/145 | 301/301 (tint level count from the index census) | DIRECT | DIRECT |
| 11 | `l0_l1_placeholder` | L0+L1 are 100 % 65,736 B, L2 carries geometry, 145/145 (§4.2) | L0/L1 empty; 113 distinct L0 sizes, 21,622…73,516 B | **TRANSFORM** | **TRANSFORM** |
| 12 | `tints_slush_map` | **absent** 145/145 (and 0 hash hits in `Anno117.exe`, 10-GHIDRA §4.2) | `TintsMap` + `SlushMap` present 71/71 sampled | **LOSS** | **LOSS** |
| 13 | `tint_map_width_height` | **absent** 145/145 | `GridWidth/8` × `GridWidth/8`, 301/301 | **LOSS** | **LOSS** |
| 14 | `material_set_file_name` | present 145/145 | present **203/301**, absent 98/301 | **TRANSFORM** | **TRANSFORM** (203) / **LOSS** (98) |
| 15 | `coarse_displacement_map` | present 145/145 | **no such tag**: 0/71 sampled | **LOSS** | **LOSS** |
| 16 | `propgrid_filenames_ext` | `.cfg`, 35/35 islands sampled (04-ISLANDS §6.4) | `.prp` 57, `.brp`+`.prp` 11, no entries 3 (71 sampled) | **TRANSFORM** | **TRANSFORM** |
| 17 | `hasmesharray_activemapgrid` | `HasMeshArray` 1,385/1,385 levels + `ActiveMapGrid` 145/145 | `ActiveMapGrid` bits 301/301; `HasMeshArray` 300/301 | DIRECT | DIRECT |

Precondition, not in the CSV because both games pass it identically: **`Terrain/Version` must be 2**,
or the reader aborts (1800: `0x141dd6f79`; 117: 145/145 at 2, measured here 301/301 for 1800). It is
DIRECT in both directions — and it is the first thing a converter must preserve.

### 3.1 The four LOSS rules

**`max_mesh_level` (117 → 1800).** 117 carries `Terrain/MaxMeshLevel = 12` on 145/145 (§3.2) and
`Anno117.exe` looks the name up (`fnv1a32 = 29375b36`, one hit, 10-GHIDRA §4.2). No 1800 `rd3d.data`
carries the name in 71 sampled documents across every region and size. The 1800 engine's settings
block *does* have a `MaxMeshLevel` slot at `+0x38` read at `0x141c72b80`
(ISLAND-PIPELINE-MASTER §3), so the value is derived there rather than read — **INFERRED**, the
derivation itself is not established. Consequence: a 117 island's 12 cannot be written into an 1800
document; the port must let the target derive it.

**`tints_slush_map` (1800 → 117).** `Terrain/TintsMap` (384×384 int16 on `moderate_l_01`, 294,912 B)
and `Terrain/SlushMap` (192×192×4 words, 294,912 B) are 1800-only. 117's documents have neither name
in any of the 145 dictionaries, and the binary has no hash for either (`ad05e7b9`, `5dc6d170`, both
0 hits over 396,163,064 B). So a 117 port cannot carry them. Note what is *not* lost: the per-level
tint `.dds` pages exist in both games (512×512 DXT1, exactly 131,200 B per page — 04-ISLANDS §4.3
for 117, and here all 1,197 island-level tint groups on 257 islands are exactly 131,200 B/page).
`TintsMap` is an extra low-resolution raster on top.

**`tint_map_width_height` (1800 → 117).** `Terrain/TintMapWidth`/`Height` are `GridWidth/8`
(= 4 × MapSize) on 301/301 — 256, 512, 768, 1024, 1280, 1536, 3072 for the seven sizes. 117 has
neither field, so the 1800 reader's two nullable header fields (§6.4 of 04-ISLANDS: "the first field
the 1800 reader asks for and does not find") have no counterpart. The tint *data* still has a home in
both games — `TintMapLevels` per level — so this is a field loss, not a tint loss.

**`coarse_displacement_map` (117 → 1800).** `Terrain/CoarseDisplacementMap` is a 117 tag (tag 10 in
the 117 tag table, 04-ISLANDS §3.2; hash `f9e10c5f`, one hit). 0 of 71 sampled 1800 documents carry
the tag. Nothing in the 1800 schema holds it.

### 3.2 The three TRANSFORM rules

**`l0_l1_placeholder`.** The shared rule is structural: `MinMeshLevel = 2`, so L0 and L1 mesh pages
carry no geometry and L2 is the first level with vertices. 117: every L0/L1 page is exactly 65,736 B
(24,556 of 24,556 at L0, 6,139 of 6,139 at L1) and every decoded L0 page has 0 of 1,024 chunks filled
(04-ISLANDS §4.2). 1800: the invariant holds but the size does not — over 257 islands with mesh pages
the L0 page measures 21,622 B on 92 islands, 65,728 B on 28, 65,736 B on 24, and the remaining 113
islands have their own value — **113 distinct L0 sizes** over 257 islands, 21,622…73,516 B. One island
(`moderate_3rdparty06_01`) is structurally decoded: L0 `0x0.tmc` = 21,622 B, "1,024 chunk(s),
vertices 0 B / 0 value(s), indices 0 B" (ISLAND-PAGES §4), and its first page with geometry is
`meshes/2/0x0.tmc`. **Transform**: the port check must be "0 vertices at L0/L1", not "65,736 B".
The population-wide part of the 1800 claim is INFERRED from the size census (only two islands have
vertex-level evidence: ISLAND-PAGES §4 and §7).

**`material_set_file_name`.** Same name, same meaning (a path to a material-set XML) — but a
different namespace and no 1:1 correspondence: 117 points into
`data/base/graphics/library/environment/material_sets/<set>.xml` (e.g. `celtic_materialset_01.xml`),
1800 into `data/config/engine/material_sets/<set>.xml` (`terra_01.xml` = temperate,
`south_america_01.xml`, …). The 117 sets are celtic/roman/egypt and have no 1800 counterpart, so the
value must be re-pointed and the material IDs remapped; the field itself survives. **Transform**:
rewrite the path and the material ID space (`docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`).

**`propgrid_filenames_ext`.** `Terrain/PropGrid/FileNames` is the same field in both games — a list of
UTF-16 paths whose index is the instance's `Index` (ISLAND-PIPELINE-MASTER §9). The values differ:
117 names `.cfg` descriptors (35/35 islands, 04-ISLANDS §6.4), 1800 names `.prp` (57 islands), `.brp`
plus `.prp` (11 islands) or nothing (3 islands). **Transform**: re-point every entry at the target's
prop namespace. Whether a 117 `.cfg` and an 1800 `.prp` are the same document with a different
extension is still open (GAPS Q43) — if they are, the transform is a rename; if not, it is a
re-authoring.

---

## 4. What actually varies per island

The verdict column is a function of the game's schema, with exactly one exception. Everything that
varies per island varies inside a DIRECT or TRANSFORM rule:

| variation | count | effect on the matrix |
|---|---|---|
| `MaterialSetFileName` absent from an 1800 document | **98 of 301** (94 `moderate`, 2 campaign, 2 special) | the only verdict that changes: TRANSFORM → LOSS |
| `MinMeshLevel` + `HasMeshArray` absent | 1 of 301 (`benchmark_island`, a test fixture) | none — the reader substitutes 0, the audit reports it |
| no mesh pages in the index at all | 44 of 301 | rule 11's value becomes "no mesh pages"; verdict unchanged |
| no tint pages in the index | 1 of 301 (benchmark) | rule 10's value becomes "no tint pages"; verdict unchanged |
| L0 page size not one of 21,622 / 65,728 / 65,736 | 113 of 257 | none — rule 11 is already TRANSFORM |
| `NumMaterialCoverageLevels = 3` instead of 4 | 1 of 145 (117; 04-ISLANDS §3.2, island not named there) | not one of the 17 rules |
| `.brp` in `PropGrid/FileNames` | 11 of 71 sampled 1800 | none — rule 16 is already TRANSFORM |
| 117 `MapSource` dangling (no `.a7me` shipped) | 56 of 145 (all egypt) | not a port rule; recorded in 04-ISLANDS §1.3 |
| `.a7m` index tombstones | 3 of 304 (1800) | excluded from the population |

---

## 5. Region mixing — does the region change the answer?

Per-region LOSS counts (from `port-rules.csv`):

| game | region | islands | LOSS rows | LOSS rules | islands with ≥1 LOSS |
|---|---|---:|---:|---|---:|
| 117 | celtic | 45 | 180 | 4 (rules 5, 12, 13, 15) | 45/45 |
| 117 | roman | 44 | 176 | 4 | 44/44 |
| 117 | egypt | 56 | 224 | 4 | 56/56 |
| 1800 | moderate | 95 | 474 | 4 + rule 14 on 94 | 95/95 |
| 1800 | colony01 | 77 | 308 | 4 | 77/77 |
| 1800 | colony02 | 27 | 108 | 4 | 27/27 |
| 1800 | colony03 | 33 | 132 | 4 | 33/33 |
| 1800 | scenario02 | 14 | 56 | 4 | 14/14 |
| 1800 | scenario03 | 37 | 148 | 4 | 37/37 |
| 1800 | campaign | 9 | 38 | 4 + rule 14 on 2 | 9/9 |
| 1800 | special | 8 | 34 | 4 + rule 14 on 2 | 8/8 |
| 1800 | benchmark | 1 | 4 | 4 | 1/1 |

**Region changes exactly one rule, and only in the 1800 → 117 direction.** `MaterialSetFileName` is
present on every DLC-era island (colony01/02/03, scenario02/03, and 7 of 9 campaign islands) and
absent on 94 of 95 base-game `moderate` islands — i.e. the split follows the *shipping era* of the
pool, not the climate. A 117 island always has the field (145/145), so the 117 → 1800 direction never
sees this.

**Size changes nothing.** The 13 117 sizes and the 7 1800 sizes produce identical verdicts for every
rule; the values scale with size exactly as the formulas say (`GridWidth = 32·WS`, `TintMapWidth =
GridWidth/8`, ladder = `ceil(log2 WS)+1`, tint levels = ladder − 4) with 0 exceptions in 145 + 301
islands. There is no size class that ports better or worse.

---

## 6. Summary per direction

**117 → 1800** — 145/145 islands lose something.
* LOST, on all 145: `MaxMeshLevel`, `TintsMap`/`SlushMap`, `TintMapWidth`/`Height`,
  `CoarseDisplacementMap` (580 rows).
* TRANSFORM, on all 145: the 65,736 B placeholder signature, the material-set path, the `.cfg` prop
  paths (435 rows).
* DIRECT: the ten geometric/page/ladder rules (1,450 rows).

**1800 → 117** — 301/301 islands lose something.
* LOST, on all 301: `MaxMeshLevel` (117 requires it, 1800 has nothing to give),
  `TintsMap`/`SlushMap`, `TintMapWidth`/`Height`, `CoarseDisplacementMap` (1,204 rows).
* LOST, on 98 of 301: `MaterialSetFileName` (the base-game `moderate` pool).
* TRANSFORM: the placeholder signature, the prop paths (602 rows), and the material-set path on the
  203 islands that have one.
* DIRECT: the same ten rules (3,010 rows).

**Which rules are lost most often** — a four-way tie at 100 % in each direction, then one regional
exception:

| rule | 117 islands losing it | 1800 islands losing it |
|---|---:|---:|
| `max_mesh_level` | 145/145 | 301/301 |
| `tints_slush_map` | 145/145 | 301/301 |
| `tint_map_width_height` | 145/145 | 301/301 |
| `coarse_displacement_map` | 145/145 | 301/301 |
| `material_set_file_name` | 0/145 | 98/301 (32.6 %) |

**Does size or region predict it?** No for size (no size class deviates, in either game), and region
only through `MaterialSetFileName`, which is a pool-era marker. The predictor that matters is the
**game**: four schema-level LOSS rules are invariant across every island of a game, so the port's
outcome is decided by the pair of schemas, not by which island is ported.

---

## 7. Unresolved

| question | status |
|---|---|
| why the 1800 index has 301 live `.a7m` while 04-ISLANDS §5 states 860 | **UNKNOWN**. The index walk is complete (1,048,916 records, matching `filedb_path_lookup.py`'s own total) and `SequenceCore` resolves 301. Most likely a directory-walk count including superseded copies in `zz_patchfiles_*` — INFERRED, not re-run. |
| 04-ISLANDS §2.1's `.a7minfo` version split (v1 209 / v3 62 / −2 30) vs this pass (180 / 84 / 37) | **UNKNOWN**. This pass classifies by the document's last `u32` and by which framing actually parses; both agree with each other (301/301 and 71/71), and every island's `.a7minfo` and `rd3d.data` share a version. Which count is "the version" is a labelling question; the *behaviour* is settled. |
| does the 1800 engine read `MaterialSetFileName`, or is it only our reader? | **INFERRED only.** The name is in 203 shipped 1800 documents; the 1800 binary was not scanned for `fnv1a32("MaterialSetFileName") = 587613a5`. The 117 binary has 1 hit (10-GHIDRA §4.2). |
| `MaxMeshLevel` in the 1800 settings block (`+0x38`) with no document field | the slot and its read site are PROVEN (ISLAND-PIPELINE-MASTER §3); how the value is derived is **UNKNOWN**. |
| `TintsMap`/`SlushMap` on the 230 unsampled 1800 islands | the names are in the 1800 schema and present on 71/71 sampled islands covering all 9 regions and all 7 sizes; the remaining 230 are reported as `not sampled` in the CSV, not as `present`. |
| is a 117 `.cfg` prop descriptor the same document as an 1800 `.prp`? | **UNKNOWN** (04-ISLANDS §7, GAPS Q43). The port's rule 16 is TRANSFORM either way, but whether it is a rename or a re-authoring is not settled. |
| does the 117 engine *require* `TintsMap`/`SlushMap`, or merely not know them? | not knowing them is proven (145/145 documents, 0 binary hash hits); whether their absence changes 117's rendering is **UNKNOWN**. The LOSS is stated as lost data, not as a proven visual defect. |
| "L0/L1 carry no geometry" on all 301 1800 islands | PROVEN on 1 island at vertex level (ISLAND-PAGES §4) and on 8 pages for 117; for the other 256 1800 islands it is INFERRED from the page-size census. |
| the one 117 island with `NumMaterialCoverageLevels = 3` | counted in 04-ISLANDS §3.2 (4 on 144, 3 on 1); the island is not named there and was not re-read here. |

---

## 8. Evidence index

Scratch, `%TEMP%\opencode\anno117\portrules\`:

| artifact | contents |
|---|---|
| `index1800.tsv` | 156,133 island-family records from `file.db`: path, uncompressed size, flags, archive, position, compressed size |
| `islands1800.csv` | 301 rows: `.a7minfo` `MapSize`/`ActiveMapGrid`/`bits` + the 19 `rd3d.data` header attributes, parsed from the prefix |
| `audit1800.csv`, `audit1800.md` | `SequenceCore --island-audit` output for the 1800 install (301 rows, 1 finding) |
| `pages1800.csv` | per-island, per-level page census (`.tmc` / `.ctt` / tint `.dds`) from the index: count, 65,736-B count, bytes |
| `sample1800.csv` | 71 full `rd3d.data` decodes: dictionaries, `TintsMap`/`SlushMap`/`CoarseDisplacementMap`/`MaxMeshLevel`/`MaterialSetFileName` presence, `PropGrid/FileNames` extensions |
| `probe.py`, `fdb.py`, `v1walk.py` | RDA member reader, both FileDB framings, dictionary readers |
| `index_dump.py`, `batch1800.py`, `sample1800.py`, `pages.py`, `build_rules.py` | the scripts that produced the tables above; `build_rules.py` writes `docs/anno117/port-rules.csv` |
| `trace.py`, `info_tree.py`, `info_probe.py`, `l0.py`, `budget.py`, `check_rules.py` | the byte-level probes quoted in §2.2 and the consistency checks of §2.3 |

Deliverables: **[18-PORT-RULES.md](ANNO117-18-PORT-RULES.md)** (this file) and
**[port-rules.csv](data/port-rules.csv)** (7,582 rows).
