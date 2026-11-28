# Anno 117 — `gamedata.data`: the session-document schema

Game: 117        Topic: data
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
The element and attribute vocabulary of the island `gamedata.data` documents, measured from every
shipped document, with the Anno 1800 population measured the same way for comparison.

Read-only survey. Nothing under either install was written. Every number is a measurement with the
document and the element it came from; anything inferred is marked `INFERRED`. Absence claims state
the scan. Scratch scripts, extractions and the raw census live in `%TEMP%\opencode\anno117\gamedata\`
(§11).

Companion file: **[gamedata-fields.csv](data/gamedata-fields.csv)** — one row per `(element, parent)` pair
of the 117 population, 173 rows, no sample.

| column | meaning |
|---|---|
| `element` | the tag name from the document's own tag dictionary; `None` is tag id 1, which no document names (`FileDbNames.cs:7`) |
| `parent` | the name of the enclosing element; **empty** = the implicit level-0 root (only `GameSessionManager`) |
| `documents` | how many of the 196 documents contain at least one such element |
| `occurrences` | total element records with that name under that parent |

---

## 0. Method and what was measured

| step | how | coverage |
|---|---|---|
| enumerate | `\|gamedata.data` over the index dump (`%TEMP%\opencode\anno117\islands\index.tsv`, 452,477 live records) | **196/196** (145 island `.a7m` members + 51 `.a7t` members — matches `04-ISLANDS.md` §1.1) |
| extract | scratch `IslProbe batch` over `RdaFileSystem` + `RdaArchive.FromBytes` (`RdaConsole`'s own types) | **196 extracted, 0 failed**, 5,117,974,208 B |
| parse | `gamedata_census.py` (FileDB v1/v2/v3), body walk byte-exact to the tag table, plus the footer node-count check on v3 | **196/196 walk exact**, **196/196 node count exact** |
| census | streaming walk, one pass per document, no tree kept | 1,184,517 element records, 4,450,496 attribute records |
| 1800 side | same extraction and parser over all 301 `gamedata.data` members of the 1800 `.a7m` set | **301 extracted, 0 failed**, 258,857,917 B, **301/301 walk exact** |
| the four fields of §8 | `scan_fields.py` over the 145 `rd3d.data` and 145 `.a7minfo` already extracted in `04-ISLANDS.md` §8, plus 301 1800 `rd3d.data` | 145 + 145 + 301 documents |
| `.cfg` / `.prp` sample | 10 + 10 files read with `RdaConsole read` into `%TEMP%` | sample, stated in §8.4 |

**Independent check of the parser.** For `060_celtic_island_deco_08.gamedata.data` (80,008 B) the
project's own reader (`IslProbe describe-file` → `FileDbDocument.Read`, 1800 profile) prints exactly
**206** element lines; the census of the same file reports **206** elements. On the 1800 v1 side the
same check was run on `002_moderate_battlesite_01.gamedata.data`: the decoded tree matches
`describe-file` line for line (§1).

**Deviation from the brief, stated:** `RdaConsole read "<game>" "<path>|gamedata.data"` cannot work —
its `read` resolves the path against the *top-level* entry table only (`tools\projects\RdaConsole\Program.cs`,
`Read`), and `gamedata.data` is a member of an inner `RdaArchive` (the `.a7m`/`.a7t` bundle), not a
top-level entry. The measured result is `not found: …a7m|gamedata.data`. The extraction therefore used
the scratch `IslProbe batch` that `04-ISLANDS.md` §0 already used for the 35-island sample; it calls
the same `RdaFileSystem`/`RdaArchive` code that `RdaConsole` wraps. No tool was modified.

---

## 1. Framing — 117 is 100 % FileDB v3; 1800 is a mix, and v1 had to be derived here

| game | documents | FileDB version (last `u32`) | body walk lands on the tag table |
|---|---:|---|---:|
| 117 | 196 | **v3 196** (sentinel `0xFFFFFFFD`, 24-byte footer) | 196/196 |
| 1800 | 301 | **v1 209, v2 30, v3 62** | 301/301 |

v3 is `docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.3–§1.5 (record `u32 size, u16 id, u16 0`, value
padded to 8, footer `-0x14` = node count including the root). Measured on all 196 117 documents:
`tag records + attribute records + 1 == footer node count` on **196/196**, body ends exactly at
`tagTableOffset` on **196/196**.

The 1800 mix matters because the comparison in §7 needs all 301 documents, and 209 of them are v1,
whose framing is not written down anywhere in the repository. It was derived from the bytes here and
validated against the project's own reader:

```
v1 record        := u16 id
                    id == 0            -> end of the current level
                    id in 1 .. 0x7FFF  -> tag, opens a level, NO size field
                    id in 0x8000..     -> attribute: LEB128 size, then that many value bytes,
                                          no padding
v1 dictionaries  := u8 tagCount,  tagCount  × (name\0 + u16 id)
                    u8 attrCount, attrCount × (name\0 + u16 id)
                    u32 tag-table offset   (the last 4 bytes of the file)
```

Evidence, `data/sessions/islands/pool/moderate/moderate_battlesite_01/moderate_battlesite_01.a7m|gamedata.data`
(825,916 B, file `gd1800/002_moderate_battlesite_01.gamedata.data`):

* last `u32` = `0x000C9444` = 824,388; at that offset `0x4B` = 75 tag entries, and after them
  `0x17` = 23 attribute entries (`0x0C9958`), which end exactly at 824,388 + 4 = the file end;
* first record `01 80 04 08 00 00 00` = attribute `0x8001`, size 4, value 8 (FileVersion);
* `0x8002` with a 1-byte size `20` = 32 = the `GlobalAmbientName` length the project's reader reports
  for that document, and the attribute at `0x64` carries LEB128 size `82 90 20` = 526,338, the length
  `describe-file` reports for `TerrainManager/HeightMap`;
* the decoded tree is line-for-line the tree `IslProbe describe-file` prints through
  `FileDbDocument.Read` (1800 profile): `GameSessionManager` → `SessionSettings
  [GlobalAmbientName(32), PlayableArea(16)]`, `SessionRandomManager`, `TerrainManager [WorldSize(8)]`
  → `HeightMap [Width(4), Height(4), HeightMap(526338)]`, `SessionCameraManager` …

The v2 variant is the 16-byte footer (`tagTableOffset, attributeTableOffset, 8, 0xFFFFFFFE`) with the
v3 record framing; 30 of the 301 1800 documents use it.

---

## 2. The document at a glance

| fact | 117 | 1800 |
|---|---|---|
| documents | 196 | 301 |
| bytes | 5,117,974,208 (80,008 … 133,909,176) | 258,857,917 |
| root element | `GameSessionManager` on **196/196** | `GameSessionManager` on **301/301** |
| first record | `FileVersion`, attribute `0x8001`, 4 B, on **196/196** | same, on **301/301** |
| `FileVersion` values | **8 ×22, 9 ×79, 10 ×95** | **8 ×301** |
| direct children of the root | 46 names; **42 on all 196** | 44 names; **35 on all 301** |
| element records per document | 206 … 28,792 (mean 6,043) | 348 … 35,946 (mean 3,542) |
| tag dictionary size | 81 … 121 | 70 … 93 |
| attribute dictionary size | 30 … 74 | 23 … 58 |
| deepest element | depth **11** | depth **8** |
| tag records that carry a value | **0** | **0** |

Two facts worth stating plainly:

* **No tag record carries a value in either game.** Every tag record has `size == 0` (0 of 1,184,517
  in 117, 0 of 1,066,129 in 1800). All content is in attributes. A reader never has to look at a tag
  payload.
* `FileVersion` is a *document* version, not an island/template discriminator: 117 islands are
  8 ×19, 9 ×51, 10 ×75 and 117 templates are 8 ×3, 9 ×28, 10 ×20 (first record of each of the 196
  extracted files). The 35-island sample in `04-ISLANDS.md` §3.3 (8 ×4, 9 ×14, 10 ×17) is the same
  distribution restricted to islands.

The 46 managers of a 117 session (`GameSessionManager` children, with the number of the 196 documents
that carry each): `SessionSettings`, `AreaIDs`, `AreaManagerData`, `SessionEffectManager`,
`SessionRandomManager`, `TerrainManager`, `CameraManager`, `CSelectionCursorManager`, `MessageManager`,
`GameObjectManager`, `SessionParticipantManager`, `IslandManager`, `MinimapManager`,
`SessionCoastManager`, `WorldManager`, `PathManager`, `SessionMiscRenderManager`, `SessionUnitManager`,
`DiscoveryManager`, `RegrowManager`, `SessionSoundManager`, `ActiveTradeManager`,
`StreetOverlayManager`, `SelectionManager`, `IncidentManager`, `CameraSequenceManager`, `AIUnitManager`,
`AIConstructionManager`, `AnimalManager`, `CSlotManager`, `ItemSessionManager`, `ObjectSpawnManager`,
`BlueprintManager`, `LoadingPierManager`, `SessionFreeAreaProductivityManager`, `IrrigationManager`,
`CoopPingManager`, `MemorizeManager`, `SeasonManager`, `SessionCooldownManager`, `RomanizationManager`,
`AreaManager` — all on **196/196** — then `WeatherManager` (111), `VolcanoEruptionManager` (111),
`DummyVisualEffectsManager` (62), `SessionGoodsOverflowManager` (37).

---

## 3. Element census

**143 distinct element names, 173 distinct `(element, parent)` pairs, 1,184,517 element records** over
the 196 documents. The full table is `gamedata-fields.csv`; this section is the shape of it.

### 3.1 The 20 most common elements

Ranked by occurrences. `per doc` = occurrences ÷ documents that have the element.

| # | element | parent | documents | occurrences | per doc |
|---:|---|---|---:|---:|---:|
| 1 | `block` | `AreaIDs` | 196 | 1,132,856 | 5,779.9 |
| 2 | `block` | `ForestChunkMap` | 145 | 7,891 | 54.4 |
| 3 | `GridPerSubId` | `None` | 196 | 3,332 | 17.0 |
| 4 | `None` | `StaticSpawnAreaGrids` | 196 | 3,332 | 17.0 |
| 5 | `None` | `None` | 16 | 2,254 | 140.9 |
| 6 | `block` | `m_StaticTileGrid` | 196 | 1,995 | 10.2 |
| 7 | `None` | `EditorSavedCameraStates` | 196 | 1,960 | 10.0 |
| 8 | `Projection` | `None` | 196 | 1,960 | 10.0 |
| 9 | `View` | `None` | 196 | 1,960 | 10.0 |
| 10 | `DangerPoints` | `None` | 112 | 1,283 | 11.5 |
| 11 | `None` | `HerdAreas` | 112 | 1,283 | 11.5 |
| 12 | `None` | `AllKeyframes` | 16 | 1,185 | 74.1 |
| 13 | `Filter` | `None` | 70 | 744 | 10.6 |
| 14 | `None` | `Filter` | 70 | 744 | 10.6 |
| 15 | `GameObjects` | `None` | 53 | 504 | 9.5 |
| 16 | `None` | `ObjectGroups` | 53 | 504 | 9.5 |
| 17 | `None` | `WeatherEffects` | 111 | 333 | 3.0 |
| 18 | `Type` | `None` | 111 | 333 | 3.0 |
| 19 | `value` | `Type` | 111 | 333 | 3.0 |
| 20 | `None` | `AreaManagerData` | 196 | 331 | 1.7 |

Ranked by document count instead, the top of the list is the same (`block/AreaIDs`,
`None/StaticSpawnAreaGrids`, `GridPerSubId/None`, `block/m_StaticTileGrid`, `None/EditorSavedCameraStates`,
`View/None`, `Projection/None`, `None/AreaManagerData` — each on 196/196), followed by the 42 managers.

### 3.2 How universal is each name

| in N documents | `(element, parent)` pairs |
|---:|---:|
| 196 (all) | **80** |
| 145 | 6 |
| 112 | 2 |
| 111 | 9 |
| 110 | 3 |
| 109 | 3 |
| 102 | 2 |
| 94 | 1 |
| 93 | 1 |
| 89 | 1 |
| 70 | 16 |
| 67 | 4 |
| 62 | 1 |
| 53 | 2 |
| 37 | 3 |
| 16 | 7 |
| 13 | 1 |
| 11 | 3 |
| 8 | 6 |
| 5 | 3 |
| 4 | 4 |
| 3 | 5 |
| 1 | 10 |

So the schema is not "a fixed set of elements": 80 of 173 pairs are on every island, and the rest are
capability-driven (`WeatherManager`/`VolcanoEruptionManager` 111, `AreaManager` children 67–70,
`ObjectGroups` 53, the camera-sequence block 16). A reader must treat a missing manager as "this
island does not have that system", not as a broken document.

### 3.3 Depth histogram

`depth 0` = a child of the implicit level-0 root (i.e. `GameSessionManager`).

| depth | 117 elements | share | 1800 elements | share |
|---:|---:|---:|---:|---:|
| 0 | 196 | 0.02 % | 301 | 0.03 % |
| 1 | 8,553 | 0.72 % | 11,481 | 1.08 % |
| 2 | **1,140,329** | **96.27 %** | 27,287 | 2.56 % |
| 3 | 18,962 | 1.60 % | 17,273 | 1.62 % |
| 4 | 9,955 | 0.84 % | 10,029 | 0.94 % |
| 5 | 2,026 | 0.17 % | 1,977 | 0.19 % |
| 6 | 3,017 | 0.25 % | 373,064 | 34.99 % |
| 7 | 710 | 0.06 % | 291,393 | 27.33 % |
| 8 | 412 | 0.03 % | 333,324 | 31.26 % |
| 9 | 315 | 0.03 % | — | — |
| 10 | 21 | 0.00 % | — | — |
| 11 | 21 | 0.00 % | — | — |

The 117 depth-2 peak is the `AreaIDs/block` grid (§5): 1,132,856 of the 1,140,329. The 1800 peak is at
depths 6–8, which is where its own grid arrays live (`counts/None`, `m_AreaRect/None`).

### 3.4 Children of the repeated elements

Each entry is `child (documents that have it)`. `(leaf)` = the element has attributes only.

| element | children |
|---|---|
| `GameSessionManager` | the 46 managers listed in §2 |
| `SessionSettings` | (leaf — 6 attributes, §4.1) |
| `TerrainManager` | `HeightMap`(196), `DisplacementHeightMap`(196) |
| `WorldManager` | `Water`(196), `RiverGrid`(196), `FordGrid`(196), `EnvironmentGrid`(196) |
| `AreaIDs` | `block`(196) — 1,132,856 of them |
| `AreaManagerData` | `None`(196) |
| `AreaManager` | `AreaStreetManager`(70), `AreaObjectManager`(70), `AreaAqueductManager`(70), `AreaWallManager`(70), `AreaPolygonObjectManager`(67), `AreaHedgeManager`(5) |
| `Graph` | `Nodes`(70), `Edges`(70) |
| `Root` | `Filter`(70) |
| `SessionUnitManager` | `UnitCommandBuffer`(196), `UnitSystem`(196), `BattleTracker`(196) |
| `SeasonManager` | `CurrentSeason`(196), `NextSeason`(196), `UsedSeasons`(196), `OverwriteSeasons`(196), `ActiveSeasonEffects`(93), `SeasonCount`(13) |
| `WeatherManager` | `WindBlending`(111), `WeatherEffects`(111) |
| `VolcanoEruptionManager` | `ActiveEffects`(111), `CurrentOverdriveFactors`(111), `ScheduledRocks`(110), `ScheduledRocksTimestamp`(110), `AbortModifier`(110), `LastPhaseStartedTimes`(109), `TriggerIntervalIncidentsAtPhaseTime`(109), `ReplenishLimitedLodeCooldowns`(89), `VolcanoInactiveTime`(11) |
| `SelectionManager` | `UnselectableObjects`(196) |
| `ItemSessionManager` | `ItemMap`(196), `UniqueItemExists`(196) |
| `RegrowManager` | `TreeMap`(145), `ForestChunkMap`(145) |
| `ObjectSpawnManager` | `StaticSpawnAreaGrids`(196) |
| `CameraManager` | `EditorSavedCameraStates`(196) → `None`(196) |
| `SessionCooldownManager` | `MonumentEventCooldown`(196), `MonumentEventArea`(102) |
| `ActiveTradeManager` | `GoodsThatCanNotBeSold`(109) |
| `SessionGoodsOverflowManager` | `ParticipantData`(37), `GovernorDecisions`(37), `OverflowDecisionParticipants`(3), `GoodRemovalDecisionParticipants`(3) |

The element named `None` (tag id 1) is the generic array item — `INFERRED` from its use, not proven:
`EditorSavedCameraStates/None` (1,960), `StaticSpawnAreaGrids/None` (3,332), `HerdAreas/None` (1,283),
`AllKeyframes/None` (1,185), `Filter/None` (744), `ObjectGroups/None` (504), `WeatherEffects/None` (333),
`AreaManagerData/None` (331), and `None/None` (2,254 — a `None` inside a `None`, on 16 documents).

---

## 4. Attribute census

**108 distinct attribute names, 177 `(element, attribute)` pairs, 4,450,496 attribute records** over the
196 documents.

### 4.1 The attributes each element carries

Counts are per element name, over all its occurrences (an element with three parents shows the union;
the parents are in the CSV).

| element | documents | occurrences | attributes (occurrences) |
|---|---:|---:|---|
| `block` | 196 | 1,132,856 | `y` 1,131,630, `x` 1,131,628, `mode` 982,856, `default` 982,319, `values` 159,886 |
| `DangerPoints` | 112 | 1,283 | `None` 11,661, `size` 1,183 |
| `GameObjects` | 53 | 504 | `None` 5,689 |
| `None` (keyframes/curves) | 16 | 2,254 | `TangentIn` 2,254, `TangentOut` 2,242, `Interpolation` 2,239, `ManualTangentMode` 1,971, `Value` 1,729, `Time` 1,297 |
| `View` | 196 | 1,960 | `From` 1,960, `Up` 1,960, `Direction` 1,960 |
| `Projection` | 196 | 1,960 | `Flags` 1,960, `NearClip` 1,960 |
| `HerdAreas`→`None` | 112 | 1,283 | `RandomPoint` 1,283, `BBox` 1,283, `CellsCount` 1,283 |
| `SessionSettings` | 196 | 196 | `GlobalAmbientName` 196, `PlayableArea` 196, `VegetationPropSetName` 196, `EditorSessionGUID` 16, `SouthAmbientName` 1, `NorthAmbientName` 1 |
| `TerrainManager` | 196 | 196 | `WorldSize` 196 |
| `HeightMap`, `DisplacementHeightMap` | 196 | 196 each | `Width`, `Height`, `HeightMap` 196 each |
| `AreaIDs`, `m_StaticTileGrid` | 196 | 196 each | `SparseEnabled`, `x`, `y` (the grid size) |
| `Water`, `RiverGrid`, `FordGrid`, `EnvironmentGRid`, `TreeMap`, `HerdGrid` | 196 / 145 | 196 / 145 | `x`, `y`, `bits` (and `val` for `EnvironmentGRid`) |
| `AreaManagerData`→`None` | 196 | 331 | `ByteCount` 331, `Data` 331 |
| `WeatherEffects`→`None` | 111 | 333 | `MinDensityChange`, `MaxDensityChange`, `MaxDensity`, `MinTimeUntilNextDensityUpdate`, `MaxTimeUntilNextDensityUpdate`, `LastDensityUpdateTime`, `FadeState`, `MinDensity` — 333 each |
| `SeasonManager` | 196 | 196 | `SeasonStartTime`, `SeasonEndTime`, `ActiveSeasonEffectIDs` 103, `ActiveSeasonPool` 57, `SeasonCount` 22 |
| `VolcanoEruptionManager` | 111 | 111 | `PhaseStartTimestamp`, `CurrentAmbient`, `LavaStartTimeTimeStamp` 110, `TimeLeftForInterimAmbient` 2, `PhaseTime` 2, `PhaseEndTime` 2 |

### 4.2 Attribute ids are document-local — bind by name, never by id

| measure | 117 | 1800 |
|---|---|---|
| distinct attribute-id maps | **61** over 196 documents | **114** over 301 |
| distinct tag-id maps | **38** over 196 | **71** over 301 |
| attribute names with a constant id | **15 of 107** | 11 of 68 |
| tag names with a constant id | **33 of 142** | 15 of 109 |
| attribute id range | `0x8001` … `0x804A` | `0x8001` … `0x803A` |
| tag id range | 2 … 122 | 2 … 94 |

Only the names written first get a stable id, because ids are handed out in first-use order:

| name | id |
|---|---|
| `FileVersion` | `0x8001` on 196/196 |
| `GlobalAmbientName` | `0x8002` on 196/196 |
| `PlayableArea` | `0x8003` on 194, `0x8004` on 2 |
| `VegetationPropSetName` | `0x8004` on 178, `0x8005` on 18 |
| `WorldSize` | `0x800C` on 55, `0x800D` on 132, `0x800E` on 9 |
| `x` | `0x8006` on 178, `0x8007` on 18 |
| tag `GameSessionManager` | 2 on 196/196 |
| tag `SessionSettings` | 3 on 196/196 |
| tag `AreaIDs` | 4 on 196/196 |
| tag `block` | 5 on 196/196 |
| tag `GridPerSubId` | 62 … 79, 15 different ids |

This is the same trap `02-INDEX.md` and `04-ISLANDS.md` §3.2 record for the index and for
`rd3d.data`, now measured on the session documents: a reader keyed on ids works on the island it was
written against and on nothing else.

### 4.3 Arrays are repeated attributes, not repeated elements

In 117 the same attribute id appears several times on one element to express an array:

| element | attribute | records | elements carrying it | mean per element |
|---|---|---:|---:|---:|
| `DangerPoints` | `None` (`0x8000`) | 11,661 | 1,283 | 9.1 |
| `GameObjects` | `None` | 5,689 | 504 | 11.3 |
| `ObjectGroups` | `None` | 504 | 504 | 1.0 |
| `AreaManagerData` | `None` | 331 | 331 | 1.0 |

`DangerPoints/None` and `GameObjects/None` are 8-byte payloads read as two `int32` (11,661 and 5,689
records) — i.e. a coordinate pair per record. The 1800 reader already reads repeated attributes
(`IslandSceneLoader.Contents` → `FileDbDocument.Attributes(path)`), so this idiom is not a new
mechanism; it is a new *placement* (see §7.3).

---

## 5. `block` — 96 % of the element records

`block` (lowercase, the dictionary name) is the only child of `AreaIDs`, and it is what makes a 117
`gamedata.data` 80 KB … 134 MB.

| parent | documents | occurrences | note |
|---|---:|---:|---|
| `AreaIDs` | 196 | 1,132,856 | the area-id grid |
| `ForestChunkMap` | 145 | 7,891 | regrow / forest chunks |
| `m_StaticTileGrid` | 196 | 1,995 | static tile grid (`IrrigationManager`) |

Attributes, measured over all 1,132,856 `block` occurrences (the three parents together):

| attribute | payload | records | reading |
|---|---|---:|---|
| `x` | **2 B** | 1,131,628 | `int16` |
| `y` | **2 B** | 1,131,630 | `int16` |
| `mode` | **1 B** | 982,856 | byte |
| `default` | 2 B (981,978) / 1 B (341) | 982,319 | `int16` / byte |
| `values` | 256 B ×7,601, 512 B ×150,682, 1,024 B ×1,603 | 159,886 | byte array |

`mode` and `default` are absent on 150,000 and 150,537 of the 1,132,856 blocks, `values` on 972,970 —
the fields are optional per block, so a reader must not assume all five are present.

Coordinates, measured on three islands of different sizes: `x`/`y` start at **16**, step by **16**, and
stop at `MapSize − 16`:

| document | blocks | x range | distinct x | step | `values` lengths |
|---|---:|---|---:|---:|---|
| `001_roman_island_deco_06` (128 WS) | 59 | 16 … 112 | 7 | 16 | none |
| `003_celtic_island_medium_03` (256 WS) | 323 | 16 … 240 | 15 | 16 | 512 ×79, 256 ×61, 1,024 ×19 |
| `002_egypt_dlc_03_valley_large_06` (384 WS) | 628 | 16 … 368 | 23 | 16 | 512 ×352, 256 ×47, 1,024 ×26 |

`INFERRED`: `block` is a 16-WS tile of the island, `(x, y)` its world-unit origin, `mode`/`default`
the sparse encoding and `values` the per-cell bytes. The *lengths* (256 = 16², 512, 1,024 = 32²) are
measured; **what a `values` byte means is UNKNOWN** — the three lengths occur inside one document, so
"one byte per 1-WS cell of a fixed 16×16 tile" does not explain them, and no 117 reader was
decompiled for this survey.

---

## 6. Value shapes — the 20 most common

A FileDB value is untyped (`READER-FILEDB.md` §1.5): the shape below is a reading of the bytes, by
this rule (`gamedata_census.py`, `shape_of`):

* 0 B `empty`, 1 B `byte`, 2 B `int16` (a one-character UTF-16 string is indistinguishable and is
  counted here);
* ≥6 B with every high byte zero and all printable → `utf16-text`, or `path` / `text-with-separator`
  when it contains `/` or `\`;
* ≥4 B all-printable with at least two letters → `ascii-text` / `path` / `text-with-separator`;
* 4 B → `int32` unless the float reading is finite and not denormal; 8 B → `int32x2` / `float32x2`;
  12 B → `float32x3` or `12-byte`; 16 B → `int32x4` / `float32x4` / `16-byte`; otherwise `N-byte`
  (N ≤ 64, N % 4 == 0) or `blob`.

| # | shape (117) | records | share | shape (1800) | records | share |
|---:|---|---:|---:|---|---:|---:|
| 1 | `int16` | 3,246,035 | 72.94 % | `byte` | 685,787 | 60.07 % |
| 2 | `byte` | 989,855 | 22.24 % | `int32` | 350,318 | 30.69 % |
| 3 | `blob` | 162,025 | 3.64 % | `int16` | 37,963 | 3.33 % |
| 4 | `int32x2` | 21,785 | 0.49 % | `int32x2` | 17,841 | 1.56 % |
| 5 | `int32` | 12,218 | 0.27 % | `blob` | 13,894 | 1.22 % |
| 6 | `float32x3` | 5,880 | 0.13 % | `int32x4` | 13,833 | 1.21 % |
| 7 | `float32` | 4,910 | 0.11 % | `float32x3` | 9,069 | 0.79 % |
| 8 | `float32x2` | 4,515 | 0.10 % | `float32` | 6,721 | 0.59 % |
| 9 | `int32x4` | 1,479 | 0.03 % | `float32x2` | 2,966 | 0.26 % |
| 10 | `ascii-text` | 1,213 | 0.03 % | `12-byte` | 518 | 0.05 % |
| 11 | `empty` | 363 | 0.01 % | `ascii-text` | 473 | 0.04 % |
| 12 | `utf16-text` | 198 | 0.00 % | `utf16-text` | 301 | 0.03 % |
| 13 | `text-with-separator` | 11 | — | `20-byte` | 264 | 0.02 % |
| 14 | `path` | 5 | — | `36-byte` | 262 | 0.02 % |
| 15 | `24-byte` | 2 | — | `24-byte` | 245 | 0.02 % |
| 16 | `20-byte` | 1 | — | `28-byte` | 173 | 0.02 % |
| 17 | `64-byte` | 1 | — | `32-byte` | 146 | 0.01 % |
| 18 | — | — | — | `48-byte` | 142 | 0.01 % |
| 19 | — | — | — | `44-byte` | 116 | 0.01 % |
| 20 | — | — | — | `40-byte` | 113 | 0.01 % |

The 20 most common `(element.attribute, shape)` in 117 — the leaves a reader actually has to decode:

| element.attribute | shape | records |
|---|---|---:|
| `block.y` | int16 | 1,131,630 |
| `block.x` | int16 | 1,131,628 |
| `block.mode` | byte | 982,856 |
| `block.default` | int16 | 981,978 |
| `block.values` | blob | 159,886 |
| `DangerPoints.None` | int32x2 | 11,661 |
| `GameObjects.None` | int32x2 | 5,689 |
| `None.TangentIn` | float32x2 | 2,254 |
| `None.TangentOut` | float32x2 | 2,242 |
| `None.Interpolation` | byte | 2,239 |
| `None.ManualTangentMode` | byte | 1,971 |
| `View.From` | float32x3 | 1,960 |
| `View.Up` | float32x3 | 1,960 |
| `View.Direction` | float32x3 | 1,960 |
| `Projection.Flags` | int32 | 1,960 |
| `Projection.NearClip` | float32 | 1,960 |
| `None.Value` | float32 | 1,699 |
| `KeyframeTypeVisibility.None` | byte | 1,386 |
| `None.Time` | int32 | 1,297 |
| `None.RandomPoint` | int32x2 | 1,283 |

Two shapes worth naming explicitly because they are *not* what the field name suggests:

* the fields called `GUID` (`SeasonGUID` 114 records, `Asset.GUID` 49, `SessionSettings.EditorSessionGUID`
  16, `guid` 3, `AssetCreationGUIDOverride` 2) are **4 bytes** — a 32-bit id, not a 16-byte GUID;
  `objectlink` is 8 bytes.
* `GlobalAmbientName` is **UTF-16** (24 B = 12 chars on the common islands), while
  `VegetationPropSetName` is **single-byte ASCII** (`ls_egypt_01`, 11 B). The two strings on the same
  element use different encodings; a reader that decodes both the same way gets one of them wrong.

Measured values of the fields the island reader uses:

| field | documents | distinct values | values |
|---|---:|---:|---|
| `SessionSettings/GlobalAmbientName` | 196/196 | 9 | `amb_roman_01` ×74, `amb_celtic_01` ×53, `amb_egypt_01` ×49, `amb_egypt_04` ×9, `amb_celtic_03` ×4, `pbr_wetlands_rain_light_cold_02` ×4, `amb_roman_01_pressversion` ×1, `amb_default_01` ×1, `amb_roman_dlc01_volcanicwinter_01` ×1 |
| `SessionSettings/VegetationPropSetName` | 196/196 | 7 | `ls_egypt_01` ×57, `ls_heartlands_test_01` ×41, `ls_wetlands_01` ×41, `ls_heartlands_01` ×25, `ls_wetlands_test_01` ×21, `ls_heartlands_01_volcanic` ×6, `ls_heartlands_01_arid` ×5 |
| `SessionSettings/PlayableArea` | 196/196 | 17 | 16 B = 4 × int32; e.g. `0 0 512 512` ×29, `0 0 256 256` ×25, `0 0 128 128` ×23 |
| `TerrainManager/WorldSize` | 196/196 | 16 | 8 B = 2 × int32; e.g. `2048 2048` ×34, `512 512` ×29, `256 256` ×25 |

---

## 7. Anno 1800, measured the same way

**Sample: 301/301 `gamedata.data` — every member of every 1800 `.a7m`** (286 under
`data/sessions/islands/pool/`, 9 under `data/sessions/islands/campaign/` and
`data/dlc12/scenario04/`, 1 `data/sessions/_benchmark/islands/benchmark_island/`), 258,857,917 B,
extracted and walked with the same parser. The 1800 `.a7t` templates (93 more `gamedata.data`) were
not extracted: the comparison is island-session to island-session.

| measure | 117 | 1800 |
|---|---:|---:|
| documents | 196 | 301 |
| element records | 1,184,517 | 1,066,129 |
| attribute records | 4,450,496 | 1,141,582 |
| element names | **143** | **110** |
| `(element, parent)` pairs | **173** | **132** |
| attribute names | **108** | **69** |

### 7.1 Names only in one game

| set | 117 | 1800 | shared | only 117 | only 1800 |
|---|---:|---:|---:|---:|---:|
| element names | 143 | 110 | **76** | **67** | **34** |
| `(parent/child)` paths | 173 | 132 | **83** | **90** | **49** |
| attribute names | 108 | 69 | **59** | **49** | **10** |

**Only in 117 — all 67 element names.** The pattern is the new systems: weather and seasons, the
volcano, units and battles, the six area managers, the object spawner, plus the 117 spelling of the
camera manager.

`AbortModifier`, `ActiveEffects`, `ActiveRenderCondition`, `ActiveSeasonEffects`,
`AreaAqueductManager`, `AreaHedgeManager`, `AreaObjectManager`, `AreaPolygonObjectManager`,
`AreaStreetManager`, `AreaWallManager`, `BattleIdToBattle`, `BattleTracker`, `CameraManager`,
`Constraint`, `CurrentOverdriveFactors`, `Data`, `DefaultType`, `DisplacementHeightMap`,
`DummyVisualEffectsManager`, `Edge`, `Edges`, `Filter`, `FordGrid`, `ForestChunkMap`, `GameObject`,
`GameObjects`, `GoodRemovalDecisionParticipants`, `GoodsThatCanNotBeSold`, `GovernorDecisions`,
`Graph`, `Grid`, `GridPerSubId`, `HealthGridObjectIds`, `LastPhaseStartedTimes`, `MeshGraphAreaHealth`,
`Node`, `Nodes`, `ObjectGroupCollection`, `ObjectGroupFilterCollection`, `ObjectSpawnManager`,
`ObjectToBattleId`, `OverflowDecisionParticipants`, `Polygons`, `RecentBattleCasualties`,
`ReplenishLimitedLodeCooldowns`, `RomanizationManager`, `Root`, `ScheduledRocks`,
`ScheduledRocksTimestamp`, `SeasonCount`, `SequenceConstraint`, `SessionEffectManager`,
`SessionGoodsOverflowManager`, `SessionMiscRenderManager`, `SessionUnitManager`, `StaticSpawnAreaGrids`,
`TriggerIntervalIncidentsAtPhaseTime`, `Type`, `UniqueItemExists`, `UnitCommandBuffer`, `UnitSystem`,
`UnselectableObjects`, `VolcanoEruptionManager`, `VolcanoInactiveTime`, `WeatherEffects`,
`WeatherManager`, `WindBlending`.

**Only in 1800 — all 34 element names.**

`AdditionalAreaEffects`, `AdditionalSessionEffects`, `AirBlockerGrid`, `AmbientMoodGrid`,
`AmbientMoodSoundHandler`, `AreaBuffs`, `AreaLinks`, `DatasetCountGrid`,
`DynamicObjectGroupCollection`, `DynamicRangeSources`, `MilitaryManager`, `Owner`, `ProductItem`,
`SelectionGroupController`, `SessionBuffs`, `SessionCameraManager`, `SessionEconomyManager`,
`SetBuffs`, `SpawnAreaPoints`, `StoredSelections`, `StreetID`, `StreetMap`, `TrackedPaths`,
`V2_VarMapData`, `VarMapData`, `VisitorManager`, `WaterManager`, `WorkforceTransferManager`,
`counts`, `default`, `m_AreaPointGrid`, `m_AreaRect`, `val`, `values`.

**Only in 117 (49 attribute names)** are the weather/season/volcano state, the unit/battle ids, the
selection and overflow state and the `GUID`/`guid`/`variation` ids; **only in 1800**
(10) are `AspectRatio`, `At`, `FOV`, `FarClip` (the old camera fields), `TimeOfDay`, `HasAirGrid`,
`data`, `m_XSize`, `m_YSize`, `m_QuayReplacementExecuted`.

### 7.2 What did *not* change — the 76 shared element names

`AIConstructionManager`, `AIUnitManager`, `Action`, `ActiveTradeManager`, `AllKeyframes`,
`AnimalManager`, `AreaIDs`, `AreaManager`, `AreaManagerData`, `Asset`, `BlueprintManager`,
`CSelectionCursorManager`, `CSlotManager`, `Cam`, `CameraSequenceManager`, `CamerasAtTime`,
`CoopPingManager`, `CurrentSeason`, `DangerPoints`, `DiscoveryManager`, `EditorSavedCameraStates`,
`EnvironmentGRid`, `EnvironmentGrid`, `EnvironmentHandler`, `GameObjectLabelMap`, `GameObjectManager`,
`GameSessionManager`, `HeightMap`, `HerdAreas`, `HerdGrid`, `IncidentManager`, `IrrigationManager`,
`IslandManager`, `ItemMap`, `ItemSessionManager`, `KeyframeTypeVisibility`, `LoadingPierManager`,
`MemorizeManager`, `MessageManager`, `MinimapManager`, `MonumentEventArea`, `MonumentEventCooldown`,
`NextSeason`, `None`, `ObjectGroups`, `OverwriteSeasons`, `ParticipantData`, `PathManager`,
`PlannedSettlements`, `PreviewAudio`, `Projection`, `RegrowManager`, `RiverGrid`, `SeasonManager`,
`SelectionManager`, `Sequence`, `SequenceAction`, `SessionCoastManager`, `SessionCooldownManager`,
`SessionFreeAreaProductivityManager`, `SessionParticipantManager`, `SessionRandomManager`,
`SessionSettings`, `SessionSoundManager`, `SnapPartner`, `StreetOverlayManager`, `TerrainManager`,
`TreeMap`, `UsedSeasons`, `View`, `Water`, `WorldManager`, `animationStarts`, `block`,
`m_StaticTileGrid`, `value`.

These 76 include everything the existing island reader touches: `SessionSettings` with
`GlobalAmbientName`/`PlayableArea`/`VegetationPropSetName`, `TerrainManager` with `WorldSize`,
`HeightMap` with `Width`/`Height`/`HeightMap`, `AreaIDs`, `block`, `View`/`Projection`,
`DangerPoints`, `ItemSessionManager`, `SelectionManager`, `IslandManager`, `WorldManager`,
`RegrowManager`, `SessionCooldownManager` — 59 of the 69 1800 attribute names are shared too.

### 7.3 Three structural changes, not just renames

1. **Arrays moved from child elements to repeated attributes.** The element `None` (tag id 1) is
   **718,352 of 1,066,129** 1800 element records (67.4 %) and only **11,952 of 1,184,517** in 117
   (1.0 %). 1800's `counts/None` alone is 291,264 element records, and `SpawnAreaPoints/None` is
   4,924; 117 has no `counts` element at all and stores the equivalent data as repeated `None`
   *attributes* — `DangerPoints.None` 11,661 records under 1,283 elements, `GameObjects.None` 5,689
   under 504 (§4.3).
2. **Grid blocks gained attributes and lost children.** Both games have `block` with `x`, `y`,
   `mode`, `default`, `values`, but 1800 also has `values` and `default` as *child elements* of
   `block` (`values/block` 313, `default/block` 300) and only 14,700 `block` under `AreaIDs` in 62
   documents, against 1,132,856 under `AreaIDs` in 196 documents in 117. 117 puts the whole grid in
   `AreaIDs`; 1800 splits it across `AreaIDs`, `VarMapData`, `V2_VarMapData` and `m_StaticTileGrid`.
3. **The camera manager was renamed** `SessionCameraManager` → `CameraManager`, and its
   `EditorSavedCameraStates` moved with it (1800: `EditorSavedCameraStates/SessionCameraManager`,
   301; 117: `EditorSavedCameraStates/CameraManager`, 196).

---

## 8. The four fields `04-ISLANDS.md` named — where they actually live

Scan for §8: all **196** 117 documents and all **301** 1800 documents, every element name
(143 + 110) and every attribute name (108 + 69) of both censuses.

| name | in `gamedata.data` (117) | in `gamedata.data` (1800) | where it is |
|---|---:|---:|---|
| `SourceMap` / `MapSource` | **0 of 196** | **0 of 301** | `.a7minfo` only — `MapSource/SourceMap`, 145/145 |
| `PropGrid` / `FileNames` | **0 of 196** | **0 of 301** | `rd3d.data` only — `PropGrid/FileNames`, 145/145 |
| `HasMeshArray` | **0 of 196** | **0 of 301** | `rd3d.data` only — 1,385 level records over 145 islands |
| `ActiveMapGrid` | **0 of 196** | **0 of 301** | `.a7minfo` only — 145/145 |

That is the direct answer to "the schema of the session document": the session document carries no
terrain, no prop list and no editor-map pointer. Those three things are in `rd3d.data` (terrain and
props) and `.a7minfo` (editor map, active grid). The session document carries the *session state* —
managers, areas, grids of area ids, weather/season/volcano, units, camera states.

### 8.1 `MapSource/SourceMap` (`.a7minfo`, 145/145)

| measure | value |
|---|---|
| records | 145 (one per island) |
| distinct values | 132 |
| encoding | UTF-16, **backslash**-separated (`/` in 0 of 145, `\` in 145 of 145) |
| extension | `.a7me` on 145/145 |
| not in the index | **56** (43 distinct paths) — every one of the 56 egypt islands, as `04-ISLANDS.md` §1.3 records |

Example: `data\base\provinces\celtic\islands\3rdparty\celtic_island_3rdparty_pirate_01\celtic_island_3rdparty_pirate_01.a7me`.

### 8.2 `ActiveMapGrid` (`.a7minfo`, 145/145)

`x` and `y` = `MapSize / 8` on all 145 (`320 WS → 40`), `bits` = `y × align4(ceil(x / 8))` bytes
(`40 × 8 = 320 B`; a 128 WS island: `16 × 4 = 64 B`). Same length rule `04-ISLANDS.md` §2.2 states;
re-measured here on all 145.

### 8.3 `PropGrid/FileNames` (`rd3d.data`) and `HasMeshArray`

`PropGrid/FileNames` carries its paths as **repeated `None` (`0x8000`) attributes, one UTF-16 path
each** — not as child elements, in both games:

| measure | 117 | 1800 |
|---|---:|---:|
| documents with `PropGrid/FileNames` | **145/145** | **301/301** |
| path entries | **9,086** | **16,005** |
| distinct paths | **604** | **653** |
| extensions | **`.cfg` 9,086 (100 %)** | **`.prp` 15,927 (99.5 %), `.brp` 78 (0.5 %)** |
| entries per island | 0 … 161 (1 island with 0) | 0 … 226 (14 islands with 0) |

`HasMeshArray`: 1,385 records over 145 islands (7 … 11 per island, one per terrain level), attributes
`x`, `y` (the level's node grid, e.g. `320 × 320` at L0) and `bits` (`y × align4(ceil(x / 8))` bytes,
e.g. `12,800 B`). 1800: 2,655 records over 301 islands, same three attributes.

### 8.4 Is 117's `.cfg` a renamed `.prp`? — the data side

**The names are disjoint and the documents are different schemas.** Measured:

* 0 of the 604 distinct 117 `.cfg` paths occurs in the 1800 set, and 0 of them matches an 1800 `.prp`
  path after substituting `.cfg` → `.prp`. The directory roots differ:
  `data/base/graphics/<culture>/environment/props/…` and `…/environment/decals/…` in 117 against
  `data/graphics/props/…` and `data/dlc01/graphics/props/…` in 1800.
* **Content, sample 10 `.cfg` vs 10 `.prp`** (first ten distinct names of each population, read with
  `RdaConsole read` into `%TEMP%`):

| measure | 117 `.cfg` | 1800 `.prp` |
|---|---|---|
| root element | `<Config>` 10/10 | `<Prop>` 10/10 |
| distinct element names | 119 | 77 |
| shared element names | **26** (`Common`, `Materials`, `VertexFormat`, `DIFFUSE_ENABLED`, `cDiffuseColor.*`, `NORMAL_ENABLED`, `cModelDiffTex`, `TerrainAdaption`, `Colors`, `Glow`, …) | |
| 117-only | 93 (`ConfigType`, `RenderPropertyFlags`, `SimplygonFlags`, `Center.*`, `Extent.*`, `Radius`, `Mass`, `Density`, `Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius`, `Models`, `MaterialLODInfos`, `Indices`, …) | |
| 1800-only | 51 (`Prop`, `Type`, `MeshFileName`, `AlwaysVisible`, `Indestructible`, `ForceHighResShadow`, `ForceZPrePass`, `EnableReflection`, …) | |
| mesh reference | **none** — no `MeshFileName`, no `.rdm` string in 10/10 | `<MeshFileName>…rdm` 10/10 |
| texture paths | `.tga` (`cModelDiffTex`, `cModelMetallicTex`, `cModelNormalTex`) | `.psd` (`cPropDiffuseTex`, `cPropNormalTex`) |
| sections | `ConfigType` = `MAIN`, `MODEL`, `MATERIAL` (nested `<Models><Config>`, `<Materials><Config>`) | flat `<Prop><Materials><Material>` |

So 117 did not rename `.prp` to `.cfg`: it ships a *Config* document (the same pseudo-XML dialect,
`READER-FILEDB.md` §3, with a different vocabulary) where 1800 ships a *Prop* document. Only the
material sub-block is shared.

> **Correction (same day, after this section was written).** The mesh **is** named — as
> `Config/Models/Config/FileName`, not `MeshFileName`. Measured on
> `…/egypt_river_weeds/egypt_river_weeds_plant_single_01.cfg`:
> `<FileName>data/base/graphics/library/environment/props/vegetation/waterplants/river_weeds_01/rdm/river_weeds_plant_04.fbx</FileName>`,
> and `[13-PROP-DESCRIPTOR.md](ANNO117-13-PROP-DESCRIPTOR.md)` finds 481/626 `MODEL` values ending in `.fbx`
> with a same-stem `.rdm` shipped beside 479 of them. So the 1800 resolution path has a 117
> counterpart after all: follow `FileName`, then prefer the same-stem `.rdm` (INFERRED, not yet
> traced in the engine).

**Where the 117 prop gets its mesh from** was recorded here as UNKNOWN from a 10-file sample that
looked only for `MeshFileName`; the correction above resolves it.

---

## 9. What a 117 reader has to do (all INFERRED from the measurements above)

1. **Detect v3 and walk it exactly** as `READER-FILEDB.md` §1.5 says — 196/196 documents, byte-exact,
   node count exact. No 117-specific framing exists.
2. **Bind every tag and attribute by name.** 61 attribute-id maps and 38 tag-id maps over 196
   documents; only 15 of 107 attribute names and 33 of 142 tag names keep one id.
3. **Read repeated attributes** for arrays (`DangerPoints/None` ×9.1, `GameObjects/None` ×11.3).
4. **Treat a missing manager as absent capability**, not as damage: 80 of 173 pairs are universal,
   the other 93 are not.
5. **Read `block` as a sparse grid**: `x`/`y` are 2-byte, `mode`/`default` optional, `values` optional
   and 256/512/1,024 bytes. Its *semantics* are not established here.
6. **Do not decode every string as UTF-16**: `GlobalAmbientName` is UTF-16, `VegetationPropSetName` is
   ASCII, on the same element.
7. **Do not look for props, terrain or the editor map in `gamedata.data`** — §8.

---

## 10. Not established

| question | status |
|---|---|
| what a `block.values` byte means, and why 256/512/1,024 B occur in one document | UNKNOWN — no 117 reader decompiled; lengths measured, meaning not |
| what `block.mode` selects (values 0, 1, 2 observed on one island) | UNKNOWN — 982,856 records, three values, no reader |
| whether the 117 engine reads `gamedata.data` through `SerializeBinary` (as `rd3d.data` does) | UNKNOWN — no decompilation in this pass |
| what `FileVersion` 8 vs 9 vs 10 gates | UNKNOWN — both islands and templates use all three; no per-version schema difference was looked for |
| where a 117 prop's mesh comes from (`.cfg` has no mesh path) | UNKNOWN — 10 of 604 `.cfg` sampled |
| whether the 51 `.a7t` template sessions differ in schema from the 145 island sessions | not separated here: the census covers all 196 together. The pool split is in `04-ISLANDS.md` §1.3 |
| the meaning of the reserved attribute id `0x8000` (`None`) per element | UNKNOWN — the id is the reader's `NoneAttributeId`; its per-element type comes from the external schema, which is not in this survey |
| the 1800 `.a7t` templates (93 more `gamedata.data`) | not extracted; the comparison sample is the 301 island sessions |

---

## 11. Evidence index

Scratch, `%TEMP%\opencode\anno117\gamedata\`:

| artifact | what it holds |
|---|---|
| `manifest.tsv`, `extract.log` | the 196 117 `gamedata.data` members and the extraction log (`batch 196 ok 0 failed`) |
| `001_…196_*.gamedata.data` | the 196 extracted documents, 5,117,974,208 B |
| `census117.json`, `census117.log` | the full 117 census: per-document footer/version/walk check, and the aggregated element, attribute, shape, depth and value tables |
| `manifest1800.tsv`, `extract1800.log`, `gd1800/` | the 301 1800 island `gamedata.data`, 258,857,917 B |
| `census1800.json`, `census1800.log` | the same census for 1800 |
| `manifest_rd3d1800.tsv`, `rd3d1800/` | the 301 1800 `rd3d.data`, 1,435,302,180 B |
| `fields_rd3d117.json`, `fields_rd3d1800.json`, `fields_a7minfo117.json` | `PropGrid`/`FileNames`/`HasMeshArray`/`ActiveMapGrid`/`MapSource` per document |
| `cfg117/`, `prp1800/`, `cfg10.txt`, `prp10.txt` | the 10 + 10 `.cfg`/`.prp` sample |
| `gamedata_census.py` | the parser (v1/v2/v3) and the shape rule |
| `scan_fields.py` | the targeted field scanner |
| `dicts.py` | the id-map stability measurement |
| `analyze.py`, `tables.txt` | every table in this document, as printed; `elements.txt` and `attrs.txt` are the raw element/attribute dumps |
| `a7m1800.txt`, `members1800.txt` | the 301 1800 `.a7m` paths and the member census (`gamedata.data` 301 in `.a7m`, 93 in `.a7t`; `rd3d.data` 301) |
| `desc060.txt` | the project reader's `describe-file` output used as the independent element-count check |
| `q1.py` … `q14.py` | the ad-hoc measurements quoted in §2, §4, §5, §8 |

The 145 117 `rd3d.data` and 145 `.a7minfo` read in §8 are the ones `04-ISLANDS.md` §8 lists
(`islands\rd3d_all\`, `islands\a7minfo\`); this survey re-read them, it did not re-extract them.
