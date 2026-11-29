# Anno 1800 — the shipped island index: 301 records, grouped by pack and session (2026-11-29)

Game: **Anno 1800** only. This scan answers "are all islands accounted for and named right" after the
viewer was seen loading an **Arctic** map (`colony03_a03_01`) under a label the session had called
"Cape". The island is Arctic: it ships under `data/dlc03/...`, i.e. The Passage. The Cape's islands are
`moderate_*` under `data/dlc01/...` (Sunken Treasures).

## 1. The count

| record | count |
|---|---:|
| playable islands in the shipped `.a7minfo` index (viewer `--list-islands`, `_benchmark` excluded) | **300** |
| `data/sessions/_benchmark/...` engine fixture (not a session island) | **1** |
| **total shipped `.a7minfo` records** | **301** |

Names are unique: 300 distinct names over the 300 playable islands, 0 duplicates. Every island path is
`data/<pack>/.../sessions/islands/pool/<island>/<island>.a7minfo` (some scenario packs insert one more
folder before `sessions`), and every island's parent folder is `pool` — which is *not* a group.

## 2. The catalog, grouped the way the picker and File > Open Island now group it

The group key is `IslandCatalog.GroupOf`: the shipped data folder (first component under `data`, or
`data` itself for `<data>/sessions/...`) plus the island name's own prefix. Counts are the whole index.

| group | islands | shipped pack / session map folder | region |
|---|---:|---|---|
| `data/moderate` | 77 | `data/sessions/maps/pool/moderate/...` | Old World |
| `data/colony01` | 48 | `data/sessions/maps/pool/colony01/...` | New World (base) |
| `data/campaign/prologue` | 2 | `.../islands/campaign/colony01/prologue/...` | campaign prologue (+ its `_deco` double) |
| `data/campaign/chapter01` | 2 | `.../islands/campaign/moderate/chapter01/...` | campaign chapter 1 (player and enemy island) |
| `data/campaign/chapter03` | 4 | `.../islands/campaign/colony01/chapter03/...` | campaign chapter 3 (La Isla, atoll, prosperity, burnt island) |
| `data/campaign/chapter04` | 1 | `.../islands/campaign/moderate/chapter04/...` | campaign chapter 4 (Pyrphorian island) |
| `data/community` | 2 | `data/sessions/islands/pool/moderate/...` | community islands |
| `dlc01/moderate` | 18 | `data/dlc01/sessions/maps/sunken_treasures/...` | **Cape Trelawney** |
| `dlc03/colony03` | 33 | `data/dlc03/sessions/maps/colony_03_sp/...` | **The Passage / Arctic** |
| `dlc06/colony02` | 27 | `data/dlc06/sessions/maps/land_of_lions/...` | **Land of Lions / Enbesa** |
| `dlc10/scenario02` | 14 | `data/dlc10/scenario02/sessions/maps/scenario_02_colony_01/...` | scenario 2 |
| `dlc11/scenario03` | 37 | `data/dlc11/scenario03/sessions/maps/scenario_03_colony_01/...` | scenario 3 |
| `dlc12/colony01` | 18 | `data/dlc12/scenario04/sessions/maps/scenario_04_colony_01/...` | New World (scenario 4) |
| `dlc12/hub` | 3 | `data/dlc12/scenario04/...` | scenario 4 hub |
| `dlc12/trader` | 2 | `data/dlc12/scenario04/...` | scenario 4 trader |
| `eoy21/colony01` | 11 | `data/eoy21/sessions/maps/green_game_jam/...` | Green Game Jam event |
| `eoy21/ggj` | 1 | `data/eoy21/sessions/maps/green_game_jam/...` | Green Game Jam event |
| **total** | **300** | | |

The `_benchmark` fixture (`data/sessions/_benchmark/template/benchmark_session.a7minfo`) is the 301st
record; the picker and the menu exclude it, and so does the render list.

The map folders above are read from the shipped `.a7tinfo` session templates
(`SequenceCore --archive-files`); the region names are the game's own names for those sessions. The
pack ids are the shipped folder names; no region name is typed into the viewer.

## 3. The defect that was fixed

`IslandPicker.Folder` and `Win32Window.IslandGroup` both built the group as
`parts[^3]` — the third component from the end of the `.a7minfo` path. For every shipped island that
is `pool`:

```
data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7minfo
                                  ^^^^ parts[^3]
```

So the picker's "Folder" column and every File > Open Island submenu showed one group, `pool (300)`,
which is why the Arctic island had no region label. Both now call
`IslandCatalog.GroupOf(entry)`, which returns `pack/session` (`dlc03/colony03`,
`dlc01/moderate`, `data/moderate`, ...). The picker's column is "Data folder / session", and it also
shows the shipped `.a7tinfo` `IslandLabel` role when the island has one (45 playable islands; see
`docs/evidence/ANNO1800-CAMPAIGN-STAGES-2026-11-29.md` §5). It also shows the shipped **region key**
(`SessionDayTime.RegionOf`: `RandomIsland/IslandRegion`, else the session map's `TemplateRegion`):
**291 of the 300** islands resolve one — Arctic 33, Africa 41 (Enbesa's shipped key), Colony01 117,
Moderate 100; the 9 without one (6 eoy21/scenario event islands, scenario03_m_01, the prologue pair)
show none rather than a typed name. The Cape pack `dlc01/moderate` resolves `Moderate` (the Cape is a
map of the Moderate region), so the region key does not replace the group.

Evidence for the fix:
- `tests/IslandEditor.Tests/IslandCatalogGroupingTests.cs`: 11 tests (10 shipped path/name pairs + the
  "never pool" regression), all pass.
- Code: `src/IslandEditor.Sequence/IslandCatalog.cs` (`GroupOf`), `Window/IslandPicker.cs`,
  `Window/Win32Window.Islands.cs`.
- A scan of all 300 playable names: 300 unique, 0 names whose group is `pool`, 0 unparsed paths, and
  the table above sums to 300.

## 4. Correction to the earlier record

`docs/evidence/ANNO1800-SIZE-CLASS-GATE-2026-11-29.md` labelled `colony03_a03_01` "(Cape)" and "the
768 WS Cape island". That label was wrong — the island is **The Passage (Arctic)**. The frame, the
counts and the gate result in that report are unchanged; only the region label is corrected there.
