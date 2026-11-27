# Anno 1800 ⇄ Anno 117 — island port transform spec (draft, 2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

What happens to each piece of island data when an island moves between the games. Companion to the
validator (`ANNO1800-PORT-VALIDATOR-DESIGN.md`, *is the result valid?*) and the surveys
(`docs/anno117/PORT-SURVEY-*.md`, *which islands?*). This file answers *how each field converts*.
Nothing here is implemented; it is the specification a converter must follow.

Status labels: **PROVEN** (shipped data, shipped shader line or exe address), **INFERRED** (consistent
with evidence, not traced), **NOT FOUND** (no rule known — the converter must report, never invent).
Kinds: **DIRECT** (copy bits), **TRANSFORM** (computed from the source), **REBUILD** (needs new content
or a mapping table), **DROP** (source has it, target has no use for it — reported), **GAP** (target
needs it, source has nothing — reported as NOT FOUND, never defaulted).

## 1. Container and documents

| item | 117 → 1800 | 1800 → 117 | status / evidence |
|---|---|---|---|
| `.a7m` bundle (RDA 2.2 with `gamedata.data`, `rd3d.data`) | DIRECT container | DIRECT container | PROVEN: both decode and re-encode byte-identically (deepseek, writer round-trip) |
| FileDB documents | re-encode with the target schema (field ids by FNV-1a32 of the name in 117) | same | PROVEN: 117 binds fields by FNV-1a32 of the ASCII name, 14/14 (deepseek) |
| `.a7minfo` | TRANSFORM (sizes) | TRANSFORM | the 1800 island-load path does not read it (traced path only, deepseek); editor/session may — keep it consistent anyway |
| `.tmc` mesh pages, `.ctt` height pages, tint `.dds` | DIRECT | DIRECT | PROVEN interchangeable: `.ctt` 27 elements, 0 differences (deepseek) |
| registration | REBUILD: `RandomIsland` record in a mod `assets.xml` patch, selectors matching a target template, GUID in 2,001,000,000–2,001,009,999 | same, in `data/base/config/export/assets.xml` path | PROVEN record shape (187 / 74 shipped records); modloader reference |

## 2. `rd3d.data` Terrain header

| field | 117 → 1800 | 1800 → 117 | status |
|---|---|---|---|
| `Terrain/Version` | must be **2** in 1800 | 117 value NOT FOUND | PROVEN 1800 gate `0x141dd6f79`; 117 gate not traced |
| `GridWidth`, `GridHeight`, `UnitScale`, `NodeSize`, `PageSize`, `NodesPerMeshCluster`, `Levels` | DIRECT if the extent stays the same | DIRECT | PROVEN fields exist in both; LOD ladder must satisfy `ceil(GridWorld/NodeSizeWS)` (validator rule 3) |
| `MaterialMapWidth` | **TRANSFORM**: set to the real alpha edge (the 117 field is not the alpha raster: 2,560 vs a 320² array) | TRANSFORM to whatever 117 expects (meaning NOT FOUND) | PROVEN 1800 cross-check `MaterialAlphas2 = MaterialMapWidth²` (`0x141c72aaa…0x141c72b3b`) |
| `MaterialIDBlockSize` | DIRECT (2 in all measured islands) | DIRECT | observed on 3 islands |
| `MaterialSetFileName` | **GAP**: 117 has none; a 1800 set must be chosen or built | DROP (117 schema lacks it) — but the 117 island then needs its set from the region/default (see §4) | PROVEN absent from the 117 schema |
| `TintsMap`, `SlushMap`, `TintMapWidth/Height` | GAP (117 ships no tint) | DROP | PROVEN absent from 117 |
| `CoarseDisplacementMap`, `MaxMeshLevel` (117-only) | DROP | GAP | PROVEN absent from 1800 schema |
| `CoarseHeightMap` | DIRECT if the grid is unchanged | DIRECT | contents are island data (same-size islands differ, deepseek) |

## 3. Material map (`MaterialIDs2` / `MaterialAlphas2`)

| aspect | 117 → 1800 | 1800 → 117 | status |
|---|---|---|---|
| packing (6 × 5-bit IDs per block word, 6 × 5-bit alphas / 31 per texel word) | DIRECT bits (117 stores R16G16, same 32 bits) | DIRECT | PROVEN both shipped `functions_terrain_internal.fxh` |
| ID raster (1 block/WS in 1800, 0.5 in 117) | 1 block → 2×2, each inherits the source's ≤ 6 IDs | 2×2 near-full blocks → 1: up to 24 materials for 6 slots | PROVEN densities (array counts, 3 islands) |
| alpha raster (2 texels/WS in 1800, 1 in 117) | 1 texel → 2×2 (bilinear on each material's coverage is valid — coverage is linear) | 2×2 → 1, coverage summed per material, then renormalised | PROVEN coverage is linear (`GetCoverageFromInfo`) |
| > 6 materials in a merged block | n/a | keep the 6 with the largest summed coverage, renormalise, **report discarded coverage per island** | port rule (ours); engine/editor rule NOT FOUND (no block builder in the 1800 exe found so far) |
| IDs (categories) | never averaged | never averaged | PROVEN (§1 of the block rules) |
| ID meaning | **REBUILD**: remap 117 IDs to the target set's IDs (an ID-mapping table per set pair) | REBUILD the other way | needed because IDs index the set |
| composite order | follows the target set's splat order (1800: GritEnabled = 0 first, `0x141de6f50`) | 117 order from `cSplatsBuffer` — NOT FOUND (gap 12) | |
| coverage cut and blend | 1800 drops layers < 0.02 and uses `BlendSplat` | 117 keeps layers ≥ 0.001 and uses `BlendSplatSmooth`, bicubic | PROVEN shaders; a **look** difference, not data |

## 4. Material set

| item | 117 → 1800 | 1800 → 117 | status |
|---|---|---|---|
| where the set comes from | island field `MaterialSetFileName` (1800) | 117: region/default — `default_materialset.xml` (4 materials, IDs 1, 26, 7, 10) exists; when it is used NOT FOUND (gap 13, `LoadMaterialSet`) | INFERRED |
| per-material fields | `Repetition`, `AlphaSharpness`, `GritEnabled`, `GritDirection`, `GritSlopeThreshold`, set-level Grit/Cliff | 117 adds `DisplacementFloor/Ceil`, `DisplacementAdd`, a `FileName` per material (material XML) | PROVEN from both shipped files |
| displacement | DROP (reported) | GAP — NOT FOUND per island, never 0 | agreed rule |

## 5. Water and rivers

| item | 117 → 1800 | 1800 → 117 | status |
|---|---|---|---|
| `WaterInfos`, `WaterFlow` (4 B/cell; depth/waves/beach/foam, flow X/Z/coast distance) | DIRECT if the extent is unchanged (1800: width = extent/2) | DIRECT; 117 grid relation NOT FOUND | PROVEN 1800 channels (`functions_water.fxh:45-63`), 301/301 read |
| `River`/`Lake`/`CoastLine` splines | DIRECT (knots p/i/o/w, `WaterColor`) | DIRECT | 1800 PROVEN (536 rivers); 117 schema check owed |
| water look (colour, ViewDepth) | from the **target session's** ambient | same | PROVEN session field (`ENGINE-SEQUENCE-ISLANDS.md` §5) |

## 6. Placements and props

| item | 117 → 1800 | 1800 → 117 | status |
|---|---|---|---|
| placement records (position, rotation, scale) | DIRECT geometry | DIRECT | |
| asset GUIDs | **REBUILD**: GUID mapping table 117 → 1800 per asset; unmapped = reported, not placed | REBUILD the other way | survey lists the distinct unmapped GUIDs |
| nested `<Asset>` | references, never definitions | same | PROVEN (deepseek step 2, 15 islands regained props) |

## 7. Look rules that do not travel with the island

Light, sky, fog, colour-grading LUT and water colours belong to the **session** the island is placed in,
not to the island. A ported island takes the target region's look. Data cannot decide whether that
looks right; only a render can.

## 8. Open items, in the order they block a converter

1. 117 header gate (`Terrain/Version` or equivalent) — 117 exe.
2. 117 `MaterialMapWidth` meaning and the 117 water-grid relation.
3. 117 splat order (`cSplatsBuffer`, gap 12) and when the default material set applies (gap 13).
4. ID-mapping tables between material sets, and GUID-mapping tables between asset sets — content work,
   sized by the surveys.
5. The > 6-materials merge: keep the port rule unless an engine/editor rule is found.
