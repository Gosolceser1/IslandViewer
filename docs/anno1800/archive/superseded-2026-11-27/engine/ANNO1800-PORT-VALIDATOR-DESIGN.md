# Anno 1800 — island port validator (design, 2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The user's question: can an island taken from Anno 117 (or from another Anno 1800 region) be ported
into an Anno 1800 slot and still obey the rules the 1800 engine relies on? The user chose a
**validator, not a renderer** (option a): it reads converted island documents from a folder and
reports every rule they break. The viewer stays `<game>\maindata`-only (`AGENTS.md`); the validator
never feeds the renderer and never takes part in the population gates.

## Command

```
SequenceCore --validate-island <1800 game folder> <island folder> [report.md]
```

- `<island folder>` holds one island in the shipped layout: `<name>.a7minfo`, `<name>.a7m` (or its
  members `gamedata.data`, `rd3d.data` as loose files), `_gamedata/<name>/{meshes,normalmaps,tintmaps}/...`.
- The **1800 install** is still read, through the normal index, for everything the island refers to:
  the material set, `assets.xml`, `.cfg`/`.prp`/`.rdm` files, ambient documents.
- Exit 0 = no rule broken; 1 = at least one FAIL; 2 = the folder could not be read.

## Data source

A small read-only `FolderIslandSource` (validator-only) serves the island's own files from the folder
and **everything else from the 1800 index**, so a reference that only exists in 117 is reported as
missing in 1800 — that is the point of the test. It is a separate class, never constructed by the
viewer; the viewer's `ViewerSession`/`ArchiveGameDataSource` are unchanged.

The folder is presented as `data/<name>.a7m` with its pages beside it under
`data/_gamedata/<name>/`; `IslandSceneLoader` derives that page folder from the bundle name and reads
`tintmaps/`, `meshes/` and `normalmaps/` under it. `SequenceCore --dump-island` therefore writes
`_gamedata/<name>/…` **and** the `<name>.a7minfo`; writing pages under `pages/` without the info file
made every dumped island fail rules 2 and 8 on re-read (found 2026-11-07 on the first two islands of
the all-island run, fixed in `IslandDump.cs`).

## Rules (each one PASS / FAIL / NOT CHECKED, with the field and the reader that relies on it)

| # | rule | source of the rule |
|---|---|---|
| 0 | `rd3d.data` `Terrain/Version == 2` — the only header value the engine **refuses** on: `0x141dd6f79 CMP R14D,0x2 / JNZ` aborts the header read on any other present value (deepseek engine audit, `docs/anno117/16-PORT-ENGINE.md`) | engine (enforced) |
| 1 | every `rd3d.data` header field the readers query is present (`GridWidth`, `UnitScale`, `PageSize`, `NodesPerMeshCluster`, `MinMeshLevel`, `TintPageSize`, `MaterialMap*`, `CoarseHeightMap`, `Levels`, …) | `IslandGeometryAudit.CheckedFields` / `SilentDefaultFields` |
| 2 | `GridWidth · UnitScale` = `.a7minfo` `MapSize` = `gamedata TerrainManager/WorldSize` | extent identity, `IslandGeometryAudit` |
| 3 | LOD ladder: `LevelSize(L) = ceil(GridWorld / NodeSizeWS(L))` | same |
| 4 | mesh page grid = `ceil(LevelSize / NodesPerMeshCluster)`; every declared `HasMeshArray` cluster has a `.tmc` page | same |
| 5 | height and tint `Flags` grids = `GridWidth / (PageSize · 2^L)`; every declared cell has a page | same |
| 6 | `CoarseHeightMap` `(width − 1) / 2` = extent | same |
| 7a | material array sizes: `MaterialIDs2` length = `(MaterialMapWidth / MaterialIDBlockSize)²` and `MaterialAlphas2` = `MaterialMapWidth²` — the engine's own cross-check (`0x141c72aaa…0x141c72b3b`, `docs/anno1800/readers/READER-RD3D-HEADER.md` row 5); 117's `MaterialMapWidth` (2,560 against a 320² array) would fail it, so a 117 → 1800 port must rewrite the field to the real alpha edge. Effect of a mismatch at load: NOT TRACED (consumed until proven enforced) | engine |
| 7 | `MaterialSetFileName` present **and** resolves in the 1800 index; every material ID used by `MaterialIDs2` exists in that set | `TerrainMaterialColors` loader |
| 8 | `TintMapLevels` / tint pages present (117 ships none) — reported as NOT FOUND with what the viewer does instead (neutral tint) | `TintAtlas` |
| 9 | every placement GUID resolves in the **1800** `assets.xml`, and its `.cfg`/`.prp`/`.rdm` chain exists | `IslandPlacementAssets` / `PropModels` |
| 10 | `WaterInfos` / `WaterFlow` grid sizes match the island extent, `River` splines parse | `IslandWater` |
| 11 | every document re-encodes byte-identically through the shipped FileDB writer | `filedb-roundtrip` |
| 12 | the island is **registered**: a `RandomIsland` record in the 1800 `assets.xml` whose `FilePath` names the island's `.a7m`, with `IslandRegion` / `IslandDifficulty` / `IslandType` set (the three fields a province template filters on), or a template route (`.a7tinfo` `MapFilePath`). A file without a record never appears in a session. Reported with the record's GUID or as NOT REGISTERED | 1800 `assets.xml` (187 `RandomIsland` records; deepseek engine audit) |

For a port the registration normally lives in the **mod's own** `assets.xml` patch, not in the game
index (Anno modloader reference, jakobharder.github.io/anno-mod-loader: mods overlay `data/`; a
`modinfo.json` is required; in 117 an `<Asset>` can be added without a ModOp; personal-use GUID range
2,001,000,000–2,001,009,999). So rule 12 also reads `<island folder>/data/**/assets.xml` (the mod
patch) and reports where the record came from (game index or mod patch), and warns when a new record's
GUID is outside the personal-use range (10,000 IDs in total, so a multi-island port must budget them).
A registered record is only useful if a template **selects** it: rule 12 also checks that the record's
`IslandRegion` / `IslandDifficulty` / `IslandType` values are ones at least one shipped province
template filters on (`docs/anno117/16-PORT-ENGINE.md` §1), and reports "registered but never
selected" otherwise. 1800 `.lnk` link files (a documented way to place an island
under another path) count as a route; in 117 `.lnk` is "currently untested" per the same reference.

Rules are labelled **enforced** (the engine refuses: only rule 0 is proven so far), **consumed** (a
reader uses the value; a violation gives a wrong island, not an abort) or **ours** (a check of our own
readers' assumptions). A report never calls a consumed-rule failure a load failure.

## Render-side rule definitions (Claude, 2026-11-07)

Exact checks for the three rules that touch the renderer, with what the 1800 viewer does when they fail
(the engine's behaviour is NOT TRACED unless an address is given).

**Rule 7 — material set and IDs.**
1. `rd3d Terrain/MaterialSetFileName` present; the path resolves in the 1800 index
   (`TerrainMaterialColors.cs:214` prints `NOT FOUND material set …` otherwise).
2. Every ID used by any slot of `MaterialIDs2` (6 × 5-bit, `functions_terrain_internal.fxh` `SampleMaterialIDs`)
   whose alpha is non-zero in at least one texel of its block is a material of that set
   (`<ID>` in the set XML; `MATERIAL-ID-SPACE.md`). An ID with no material renders nothing
   (`Repetition` 0 = "no material", `Dx12Viewer.Terrain.cs` `UploadMaterialParams`).
3. Every material of the set used by the island resolves its `DiffuseFileName` (required) and reports
   `NormalFileName` / `SpecFileName` / `HeightFileName` as present or absent (absent = that contribution is
   skipped, never substituted).
4. Report per island: IDs used, IDs missing from the set, and the set's splat order (GritEnabled = 0
   first, `0x141de6f50`), because the composite paints in that order (`ANNO1800-MATERIAL-BLOCK-RULES.md` §3).

**Rule 8 — tint.** `rd3d Terrain/TintMapLevels` present with `TintPageSize`, and every cell its `Flags`
bitmap declares has a `tintmaps/<level>/<x>x<y>.dds` page. A missing level or page: the viewer keeps the
neutral encoded tint there and prints `NOT FOUND` (`TintAtlas.cs:12,117-183`). 117 ships no tint, so a
117 → 1800 port fails this rule unless pages are generated; that is a **consumed** rule (wrong colour,
no abort) until the engine's behaviour is traced.

**Rule 10 — water.** `rd3d WaterInfos` and `WaterFlow` are present, `width × height` cells with 4 bytes
each (`IslandWater.cs`, 301/301 shipped islands: sizes 32–384, always 4 B/cell), and the grid covers the
island extent at the same ratio as the shipped islands (`width = extent / 2` on every shipped island —
the survey must confirm this per island rather than assume it). `gamedata WorldManager/Water` and
`RiverGrid` are `x × y` bits; `River` splines parse with 0 malformed knots. The channel meanings
(`functions_water.fxh:45-63`: depth / coast waves / beach-vs-cliff / foam; flow X / flow Z / coast
distance) mean a port must carry the maps, not regenerate them, unless a generator is written and labelled.

What the validator **cannot** decide, printed in every report: anything that depends on the session
the island is placed in (ambient, light, sky, LUT, water colours — `GlobalAmbientName` is a session
field, `ENGINE-SEQUENCE-ISLANDS.md` §5), and the engine's behaviour where our readers fall back (missing
material set, missing tint) — those are marked "engine behaviour NOT TRACED".

## Acceptance before use

1. Run it on **all 301 shipped 1800 islands** copied out of the index: every one must PASS (the
   validator must not invent failures). The benchmark fixture is reported, not hidden.
2. Run it on a few 117 islands: the expected FAILs are 7, 8, 9 (material set, tint, GUIDs) — each
   with the field named.
3. Only then is it used to judge real ports.
