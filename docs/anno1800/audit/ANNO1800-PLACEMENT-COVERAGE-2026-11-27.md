# Anno 1800 — placement coverage of campaign_colony01_prosperity_01, from the file to the draw (2026-11-27)

Game: **Anno 1800** only. No Ghidra was run; exe facts are the ones already cited in the code (ParticleGate,
FeedbackActors). Source: `IslandViewer --island campaign_colony01_prosperity_01 --dump-props`, run `07b973c1`
(`%LOCALAPPDATA%\IslandEditor\log\runs\07b973c1\placements.jsonl` + `report.md` §6). Independent check: the island's
`gamedata.xml` was decoded with `SequenceCore --dump-island` and counted on its own (260 `AreaObjectManager/*/objects`
entries: 219 GameObject + 41 EditorObject; `WorldManager/StreetMap/StreetID` 320×320 with 557 non-zero cells). Both
counts match the ledger.

## 1. What the island declares

| source | count | consumer |
|---|---:|---|
| gamedata `AreaObjectManager/GameObject|EditorObject/objects` | 260 | `GameDataTree.ReadStaticPlacements` -> `IslandPlacementAssets.ResolveInstances` |
| rd3d PropGrid (`.prp` instances) | 12,990 instances of 113 props | `PropScene` PropGrid path, all built (0 NOT FOUND) |
| feedback actors from the placed objects' `.fc` | 353 placed, 58 held (no loop for the running sequence) | `FeedbackActors.Expand` |
| `WorldManager/StreetMap/StreetID` | 557 cells in 6 street ids | **nothing** (was silent before this change) |
| session-level object files for this campaign island | none found (`SequenceCore --find colony01/chapter03`, `--find prosperity`) | — |

## 2. Coverage table (sorted by visible impact)

Stages: read (gamedata entry) -> resolved (assets.xml + .cfg chain) -> built (draw instances created; every built model
is uploaded with the scene). Per-frame frustum/distance/screen-size culling is not attributed per object.

| template / type | declared | drawn | missing | stage where it dies | class | evidence |
|---|---:|---:|---:|---|---|---|
| streets and quays (StreetMap ids 31, 1, 32, 10, 19, 30) | 557 cells | 0 | 557 | no reader | 8 (no street pass) | `RO-PL-STREET`, one line per id: 31 x294, 1 x138, 32 x80, 10 x30, 19 x11, 30 x4. This is the bare ground under the houses and the unfinished-looking quay edges in the user's screenshots |
| waterfall particle objects (`VisualObject`) | 37 | 0 | 37 | resolved: the config has only `Particles` | 8 (no particle pass) | `RO-PL-PARTICLE-ONLY`, e.g. 100961 `waterfall_03_bttm.cfg` |
| terrain decals, `Type Terrain` (`VisualObjectEditor`: rockface) | 3 | 3 | 0 | built | — | **2026-11-27 decal pass:** `PL-DECAL-TERRAIN` → `PL-DRAWN`, drawn with the compiled `decal_pbr` variant (`TerrainDecal`, `sbDecal`, after the terrain; `Dx12Viewer.ShippedDecals.cs`), e.g. 101760 `rockface_decal_01.cfg` |
| terrain decals, `Type Terrain-Baked` (`VisualObjectEditor`: underwater corals) | 4 | 0 | 4 | resolved: decal-only config, no `Type Terrain` DECAL | 9/8 (baked by `TerrainBakeDecal`, not in the viewer bake) | `RO-PL-DECAL-BAKED`, e.g. 101814 `underwater_01.cfg`; decode job DECAL-4 (`DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md`) |
| state-gated parts inside drawn objects | 127 entries / 12 configs | — | 127 | built: `ParticleGate` mesh rule | engine behaviour (not a loss) | harbour/kontor `plane.rdm` and `1x1_ground_decal` held at `Conditions 33554432`; actors' carried `bucket_potato_01.prp` at `Conditions 2048`; one `COLOR_TRANSFORM` alpha 0. Printed per config as `placement state-gated  xN` |
| feedback actors with no loop for the running sequence | 58 | 0 | 58 | built | 8 / runtime (sequence player not decoded) | `RO-FEEDBACK` |
| audio spots, position markers, rivers, coastline | 101 | 0 | 0 (correct) | resolved: `Mesh/OnlyVisibleInEditor = 1` | engine behaviour | `PL-EDITOR-ONLY` (Info) |
| work-area slots, quest objects | 18 | 0 | 0 (correct) | resolved: `Mesh/InitialVisibility = 0` | engine behaviour | `PL-INVISIBLE-ON-LOAD` (Info) |
| terrain cutout sphere | 1 | cutout pass | 0 | built | — | `RO-PL-CUTOUT-ONLY` |
| residences (`ResidenceBuilding7_Colony`) | 37 | 37 | 0 | built | — | `PL-DRAWN-PARTIAL`: the held entries are their feedback actors' carried props, not the house |
| oil pumps, slots, factories, harbour/kontor (DynamicVariation, no template), institution | 59 | 59 | 0 | built | — | `PL-DRAWN` / `PL-DRAWN-PARTIAL` (harbour: state-gated decal planes only) |
| rd3d PropGrid | 12,990 | 12,990 | 0 | built | — | `props PropGrid 113 prop file(s) ... 12,990 instance(s)` |
| LIGHT configs (lamps, oil-fire lights) named inside .cfg chains | — | — | — | no mesh by design | — | `RenderOmission placement non-drawable config ... LIGHT` |

Totals for gamedata placements: 260 declared, 96 drawn (any part), 1 cutout-only, 163 not drawn; of those 163, 119 are
the engine's own rule (editor-only / invisible on load) and 44 are viewer gaps (37 particle, 7 decal). Streets add 557
undrawn cells.

## 3. Fixes

No class 1-8 loss on this island has a clear, sourced render fix outside the excluded street pass and the decal pass
owned by another agent: every gamedata placement and every PropGrid instance is resolved, and every non-drawn one has
a shipped reason. The changes are therefore to the accounting, so nothing is dropped silently:

1. **Streets were a silent drop.** `WorldManager` was listed as "read" (for rivers) and its `StreetMap` was never
   mentioned. Now one `RO-PL-STREET` omission per street id with its cell count, and one `placements.jsonl` record per id.
2. **Placement ledger** (`PlacementLedgerLog`): one record per declared placement with GUID, container, template, asset
   name, variation, position, config, final stage, code, reason and the part tally (declared, drawn, held, invisible at
   start, no draw model, cutout, feedback actors and their draws). Written every run to `placements.jsonl` next to
   `events.jsonl`; one coded line per (stage, code) with count and first examples (`RO-PL-*` / `NF-PL-*` / Info for
   engine behaviour); per-template table as report.md §6.
3. **`--why <guid|name|template|config|code>`**: loads the island like `--dump-props` and prints the matching ledger
   records (and street ids for `--why street`).
4. **State-gated parts per config**: `placement state-gated  xN <config>  first: <entry and reason>`.
5. LIGHT-only configs get their own code `PL-LIGHT-ONLY` instead of the generic `PL-NO-MESH`.

Before/after frames: the render path is unchanged (the ledger only counts), so before and after are the same frame.

## 4. Other islands (ledger, `--dump-props`)

| island | world size | declared | drawn (any part) | not drawn | street cells |
|---|---|---:|---:|---:|---:|
| moderate_s_01 | 128 | 79 | 17 | 62 (37 decal, 16 editor-only, 9 invisible on load) | 0 |
| moderate_3rdparty06_01 | 128 | 1,208 | 1,111 | 97 (68 light/no mesh, 18 editor-only, 7 particle, 4 cutout) | 6 |
| moderate_m_01 | 320 | 113 | 23 | 90 (37 decal, 37 editor-only, 16 invisible) | 0 |
| colony01_l_01 | 320 | 257 | 60 | 197 (80 decal, 71 editor-only, 31 particle, 15 invisible) | 0 |
| colony02_3rdparty10_01 | 320 | 11,157 | 10,802 | 355 (146 decal, 129 editor-only, 53 light/no mesh, 10 particle, 10 cutout, 4 non-graphic, 2 invisible, 1 file missing) | 51 |
| moderate_l_01 | 384 | 146 | 32 | 114 (57 editor-only, 25 decal, 24 invisible, 8 particle) | 0 |
| campaign_colony01_prosperity_01 | 320 | 260 | 96 | 164 | 557 |

Every island: declared = recorded (0 placements reach no outcome). Not the all-island gate; 7 of 301 islands.

## 5. Open

- Street pass (557 cells here) — the largest visible loss; a separate job.
- Decals (2026-11-27): `Type Terrain` decal-only configs now draw with the compiled `decal_pbr` variant (3 of 7 here; on
  colony02_3rdparty10_01 84 of 146: beach, sand, grass 3rd-party, green grass; 2 `sand_decal_02` parts have no shipped variant
  for their define set and keep the generic decal path, `NF-DECAL`). The `Terrain-Baked` rest (4 here, 62 there:
  underwater, cobblestone, crack, `gras_decal_02`) stays `PL-DECAL-BAKED` until decode job DECAL-4.
- Particle emitters (waterfall bottoms).
- The feedback sequence player (58 actors held).
- Per-frame cull attribution per object is not in the ledger.
