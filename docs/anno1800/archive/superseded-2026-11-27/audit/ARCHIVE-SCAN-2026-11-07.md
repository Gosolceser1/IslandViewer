# Archive scan — every file family, archive by archive (2026-11-07)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

What this answers: of the 436,789 files in the 38 shipped `.rda` archives plus the 5,278 files stored inside `file.db` itself (442,067 live records), which ones does this build read,
which does it deliberately not read, and which ones is it silently skipping? Every number below comes
from the shipped `<game>\maindata`, not from a table typed by hand.

Commands (all read-only):

```
SequenceCore --archive-files "<game>" docs/anno1800/audit/ARCHIVE-FILES-2026-11-07.csv
SequenceCore --island-files  "<game>" docs/anno1800/audit/ISLAND-FILES-2026-11-07.csv
SequenceCore --xml-audit     "<game>" docs/anno1800/audit/XML-AUDIT-ALL-2026-11-07.csv
SequenceCore --verify-all    "<game>"        # 442,067/442,067 readable, 0 failed
```

## Headline

```
archives 38 .rda (100,006,387,261 B on disk) + file.db (589,185,296 B, 5,278 resident records)
records 442,067   record bytes (uncompressed) 80,587,678,611
extensions 117   families 121   READ 15   NOT RENDER 105   UNKNOWN 1 (1 documented, 0 new)
sample failures 0
island folders 258   .a7minfo islands 301   folders carrying an UNKNOWN family 0
families inside island folders that are not READ: 0
container members: 2 names (rd3d.data, gamedata.data)
```

`records` is the live file index: 442,067 paths, of which 5,278 are stored inside `file.db` and 695
are container members (301 `rd3d.data` + 394 `gamedata.data`). `record bytes` sums the uncompressed
`Entry.Size`, so it is not the on-disk archive size; the 38 `.rda` files occupy 100,006,387,261 B.

A *family* is an extension, or — for a suffix-less file — the directory that names it. The 117
extensions are 121 families because `(none)` splits across five directories.

Both commands are gates: **0** when every family is classified or a documented unknown is present at
its documented path and byte length; **1** for a new UNKNOWN family; **2** for invalid input.
`--island-files` additionally fails on an unreadable sample (it sniffs one real file per family);
`--archive-files` reads no sample, so it fails only on a new UNKNOWN. The one `.sp` below is on the
documented list by exact path and length, so a second `.sp` — or a replaced file at the same path —
still fails.

Duplicate paths across `.rda` files are **not** checked here: `index.Files` holds one live record per
path, so a shadowed copy is already invisible at this layer. `SequenceCore --latest-audit` is the
command that reads every archive directory and reports stale/missing occurrences.

`--archive-files` prints one line per archive with that archive's own UNKNOWN list, so a family that
only exists in `data25.rda` cannot hide inside the global total. The result: **every archive except
`data0.rda` has no unclassified family**, and `data0.rda` ships 5,384 files of which exactly one
(`.sp`) is unclassified.

## The one remaining UNKNOWN: `data/config/game/2052503.sp`

| field | value |
|---|---|
| files | 1 (409 B) |
| bytes | `8d 01 00 00 00 00 2f 73 57 2f 84 b1 …` |
| content | length-prefixed opaque blob (`0x18d` = 397 = 409 − 12); no zlib/PNG/DDS/FileDB magic, no ASCII string |
| references | no `.sp` string anywhere in `Anno1800.exe`; the directory holds `camera.xml`, `meta_background_camera.a6cam`, `vanilla.txt` |

It stays `UNKNOWN` on purpose. Nothing read here identifies it, and an identification invented from
the name would be worse than the honest gap. It is one 409-byte file in `data/config/game/`; it is in
no island folder and nothing in the island path references it.

## Four families identified in this pass

Each was identified by dumping one shipped file and reading its first bytes.

| family | files | bytes | first bytes | what it is |
|---|---:|---:|---|---|
| `.rdp` | 307 | 54.7 MB | `<FrameCount>141</>` `<FrameTime>33.333332</>` `<Looped>1</>` `<ParticleCount>24</>` `<SelfOcclusion>0</>` `<Lighting>0</>` `<DoSort>0</>` | **particle effect document**. 304 of 307 sit under `graphics/effects/particles/`; the other three are `factory_11/excavator_dust_01/_02` and `excavator_rubble_falling`, which carry the same header. The header is pseudo-XML-readable; **no `.rdp` reader exists in the viewer** (no particle pass), so it is `NOT RENDER`, not unread. |
| `.a6cam` | 1 | 6,764 B | FileDB-tagged binary, ASCII run `Sequence 2` | camera sequence; the one shipped file is `data/config/game/meta_background_camera.a6cam`, the meta background camera, not an island camera (docs/anno1800/engine/CAMERA-SEQUENCES.md). |
| `.g` | 1 | 1,994 B | `grammar TCD;` | ANTLR grammar source for the UI script parser — a development artifact that ships in `data/config/gui/`. |
| `.bin` | 17 | 31.2 MB | `00 03 00 03 00 01 …` (15×512 B); `04 00 00 00 01 80 …` (infotips); `Trie Language Model` | three unrelated payloads: 15 street/decal mask blobs (`data/config/street/*.txt.bin`, 512 B each), the UI infotips FileDB export (1.98 MB), and the speech-to-text language model (29.2 MB). None is a render input. |

All four are now in the audit's `NOT RENDER` table with the evidence above
(`src/IslandEditor.Sequence/IslandFileAudit.cs`), so the classification is reproducible rather than a
line in a report.

## The suffix-less family `(none)`

6,439 files ship with no extension at all. They are classified by **directory**, not by name, and the
census groups them by that directory — one row per directory, each with its own count and reason:

| directory | files | sample | class |
|---|---:|---|---|
| `data/ui/studio/generated/…` | 6,357 | `…/<guid>` | UI Studio / CEF page asset |
| `data/script/…` | 56 | `data/script/lib/ctypes/macholib/fetch_macholib` | Python runtime data |
| `data/config/defaultstamp/…` | 16 | `…/enbesa/default/marketplace` | default stamp document |
| `data/sound/stt/…` | 7 | `…/acoustics/mdef` | audio |
| `data/config/http/…` | 3 | `…/libs/d3/license` | CEF web asset |

`Classify(extension, samplePath)` falls back to `UNKNOWN` for any suffix-less file in a directory not
listed here, so a new layout prints a gap instead of inheriting a guess.

## Container members: only two names exist

`.a7m` / `.a7t` are containers; the render data is inside them, so the audit now counts **member
names**, not just the container file:

```
rd3d.data      301   (one per island .a7m)
gamedata.data  394   (301 island .a7m + 93 .a7t session maps)
```

No third member name exists in any shipped container. The 93 extra `gamedata.data` belong to
`.a7t` session-world archives, which carry a world-scale `HeightMap` and **no** `rd3d.data`; that is
already documented with the byte evidence in
[docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md](SESSION-MAP-ARCHIVES-2026-11-07.md) §1.1.

## Island folders: the old census was wrong, now derived from the data

The previous island check used a regex that only matched
`sessions/islands/pool/<world>/<island>`. That missed three shipped layouts and covered 243 folders
instead of 258:

- `dlc11/scenario03/sessions/islands/pool/<island>` (island directly under `pool/`);
- `sessions/islands/campaign/moderate/chapter01` and `…/campaign/colony01/chapter03` (two levels);
- `dlc12/scenario04/sessions/islands/colony01/…`.

The audit now derives an island folder from the shipped `.a7minfo` itself, so the set is complete by
construction: **301 `.a7minfo` in 258 folders** (some folders ship a base island and a
`_dlc12enlarged` variant). Result: **no island folder contains a file family this build does not
read.**

## `gamedata.data`: 12 top-level managers, which ones are consumed

One island `gamedata.data` (`moderate_l_01`, 1,852,314 B) expands to these managers:

| manager | nodes | read by the viewer |
|---|---:|---|
| `SessionSoundManager` | 4,910 | no — audio grid |
| `WorldManager` | 59 | **no** — `StreetMap`, `Water`, `RiverGrid`, `EnvironmentGrid` grids |
| `AnimalManager` | 33 | no |
| `SpawnAreaPoints` | 32 | no |
| `SessionCameraManager` | 20 | no — editor saved camera states |
| `IrrigationManager` | 4 | no — gameplay |
| `AreaManagerData` | 3 | **yes** — static object placements (`GameDataTree`, `PropModels`) |
| `TerrainManager` | 2 | **yes** — `HeightMap` size is cross-checked (`IslandGeometryAudit`); render heights come from the `.ctt` pages |
| `SessionSettings` | 1 | **yes** — `GlobalAmbientName` (`IslandAmbient`), `VegetationPropSetName` (recorded only, see the `prop_sets.xml` task) |
| `RegrowManager`, `SelectionManager`, `AreaIDs` | 1 each | no — gameplay/editor state |

`WorldManager/Water` is the engine's land bit grid. It is not read, and that is a recorded decision,
not an oversight: `docs/anno1800/audit/VIEWER-VS-PREVIEW-AUDIT.md:339` and
`docs/anno1800/preview/PREVIEW-ISLAND-DATA.md:1074` establish that the reference preview does not use it either
and that water is decided by geometry/sea level. If that ever changes, this table is where the gap is.

## Binary siblings: `.brp` / `.bfg` (the binary forms of `.prp` / `.cfg`)

An island names `.prp`, `.cfg` and `.rdm` (the reference kinds in `IslandReferenceAudit`), never the
binary form. Both binary families are mostly paired with their text sibling, so the text reader wins:

| family | files | with a same-stem text sibling | without |
|---|---:|---:|---:|
| `.brp` (binary Prop) | 3,424 | 3,398 `.prp` | 26 |
| `.bfg` (binary Config) | 7,885 | 7,848 `.cfg` | 37 |

The 26 lone `.brp` are `rock_coast_01..03`, `rock_mountain_01..03`, `rocks_decoration_11`,
`rocks_decoration_jungle_11`, `pebbles_01_64tris`, `sth_stone_01..05`, `rock_anno_union_01`,
`dead_tree_snow_ground_01`, `tree_dead_stump_snow_01`, `bulb`, `fence_01/_02`, `pot_03/_04`,
`umbrella_01`, `advertiser_atole`, `orchid_plant_small_01_01/_02_01`. Dumping one
(`rock_coast_01.brp`, 1,372 B) shows the whole document is `Prop/ProbeGrid` — SH light probes, no
`FileName`, no mesh, no material. So there is genuinely nothing to draw from it; the viewer prints

```
RenderOmission  prop <path>: the .prp display descriptor is not shipped; only <path> is,
                and a .brp names no display mesh, so this PropGrid prop is not drawn
```

That message appears for exactly `rock_coast_01..03` on `colony01_m_06` and
`colony01_m_06_river_01` (39 events across the run logs).

The 37 lone `.bfg` are the same shape: sizes run from 41 B to 114,610 B, and the two sampled
(`barrel_pile_01`, 73 B; `wooden_box`, 6,210 B) hold only `ConfigType` / `PropContainers` /
`ProbeGrid` — no model tree and no `FileName`. They are probe documents, not geometry. **Sample size
2 of 37:** the two largest lone `.bfg` — `cultural_01_module_06test` (114,610 B) and `colony_ship`
(95,924 B) — were **not** sampled, so this generalisation covers the two small files only.

**INFERRED, not proven:** where the engine gets the `rock_coast` geometry (the `.tmc` ground objects
are the candidate) and whether the lone `.bfg` probes are consumed at all. What is proven is the
reference side: `--island-refs` reports 302 unresolved references and **none** is a `.brp` or `.bfg`
path, and the only island documents that name a lone-`.brp` prop are the `rock_coast_01..03` entries
above, where the declared `.prp` resolves to the `.brp` fallback.

## What this scan does not prove

- It proves **file-level** coverage, not field-level. A file counted `READ` can still have a field
  the viewer ignores; that is what `--island-refs`, `--dump-props` and the omission baseline gate.
- `READ` means **a reader exists for the family**, not that this particular file is opened. Mixed
  families exist (65 of 864 `.json` are Wwise bank metadata, 65 `.xml` are soundbank documents, some
  `.png` are CEF icons); the family row cannot distinguish them.
- `2052503.sp` is unidentified. One file, 409 B, outside every island folder. It is on the
  documented-unknown list by **exact path and count**, so a second `.sp` still fails the census.
- `.rdp` is decoded but not rendered: there is no particle pass. That is a feature gap, printed as a
  `RenderOmission`, not a reader defect.
