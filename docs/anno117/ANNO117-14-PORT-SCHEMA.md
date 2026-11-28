# 14 — The port schema: an Anno 117 island document against an Anno 1800 one

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Answer to: **field by field, what differs between an Anno 117 island document and an Anno 1800 one,
and what would a converter have to synthesize, drop or transform in each direction?**

Companion: **[port-schema.csv](data/port-schema.csv)** — 407 rows, one per `(document, element, parent)`,
with the measured occurrence counts on each side, the verdict and the conversion note.

Read-only. Nothing under either install was written. Scratch tooling and every intermediate dump live in
`%TEMP%\opencode\anno117\port\` (§10). Every number below is a measurement with the document and the
element it came from; anything not measured is marked `INFERRED` or `UNKNOWN`.

**Scope note.** This document is the *data* half of a port. The render-side rules that decide whether a
structurally valid port looks right are in [21-PORT-RENDER-RULES.md](ANNO117-21-PORT-RENDER-RULES.md) (Claude).
Where the two disagree, §6 states both and gives the measurement; it does not silently pick one.

---

## 0. The answer in one page

| | 1800 | 117 | consequence |
|---|---|---|---|
| **FileDB version of every island document** | mixed: `.a7minfo` v1 209 / v2 30 / v3 62; `rd3d.data` v1 or v2 in 6/6 sampled; `gamedata.data` v1 or v2 | **v3 on every document of the family** | a converter must *emit* the target's framing, not copy bytes (§3) |
| **Document names** | the same 7 names in both (`.a7minfo`, `rd3d.data`, `gamedata.data`, `.a7me`, `.a7tinfo`, `.tmc`, `.ctt`) | same | the family is shared; the *fields* are not |
| **`.a7minfo`** | 301/301 `MapSize`, `ActiveMapRect`, `ActiveMapGrid`, `ObjectMetaInfo/SlotObjects`, `MapSource` | 145/145 the same, except `RandomSlotObjects` instead of `SlotObjects`, plus `StartCoastDirection` (145/145), `AreaTiles` (74/145), `AreaIndexes` (6/145), `DefaultSessionGUID` (6/145) | 3 containers differ; the rest copies |
| **`rd3d.data` `Terrain` attributes** | **21** (`Flags` on 1/6 makes 22) | **23** | 4 added, 3 removed, 3 change value, 2 change width (§4) |
| **material block** | `MaterialIDs2` 4 bytes/word × `(GridWidth/32)²`; `MaterialAlphas2` 4 bytes/word × `(GridWidth/16)²` | `MaterialIDs2` `(GridWidth/64)²` words; `MaterialAlphas2` `(GridWidth/32)²` words — **both are 6 × 5-bit u32 words** | same packing, different raster size, **and the ID namespace itself must be remapped** (§6) |
| **`gamedata.data`** | 40 manager names in the 2-island sample | 43 in the 2-island sample; 33 shared | the simulation tree is content, not schema — copy verbatim, expect unknown managers |
| **`.a7me`** | `FileVersion` 3 (204/258) or 4 (54/258) | `FileVersion` 4 on 89/89 | one integer, plus `ScenarioGuid` on the v4 documents of both |
| **`.a7tinfo`** | 93 documents, mixed **v1 76 / v2 1 / v3 16** | 51 documents, **v3 on 51/51**; adds `EnlargementOffset`, `IslandShift`, `IslandSize`, `FertilitySetGUIDs`, `FertilitiesPerAreaIndex`, `TypePerConstructionArea`, and renames `MineSlotMapping` → `MineSlotActivation` | the template layer changed more than the island layer |
| **`.ctt` height page** | 1 document decoded | 2 documents decoded | **identical**, element for element, length for length |
| **`.tmc` mesh page** | 2 documents decoded | 3 documents decoded | identical except `GroundObjects`, which 117 leaves empty |

Three things a converter cannot get from the data at all: the **material-ID remapping table**, a
**material set** the target install can resolve, and a **prop-GUID mapping**. All three are marked
`NOT FOUND` and are not estimated anywhere in this document.

---

## 1. The files actually used

World size is the pair's only selection criterion. **Anno 1800 ships no 512 WS island** — the 301
`.a7minfo` are 64 WS ×28, 128 ×105, 192 ×41, 256 ×13, 320 ×82, 384 ×29, 768 ×3 — so the second pair is
**320 WS**, which both games have. 117's own 512 WS islands (29 of them) therefore have no 1800
counterpart size, which is a content fact, not a schema one.

| role | Anno 1800 | Anno 117 |
|---|---|---|
| 128 WS island | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01` | `data/base/provinces/celtic/islands/campaign/celtic_island_campaign_deco_01/celtic_island_campaign_deco_01` |
| 320 WS island | `data/dlc01/sessions/islands/pool/moderate_strandedsailor_01/moderate_strandedsailor_01` | `data/base/provinces/celtic/islands/3rdparty/celtic_island_3rdparty_pirate_01/celtic_island_3rdparty_pirate_01` |
| `.a7m` members | `rd3d.data` 1,334,376 B + `gamedata.data` 685,240 B (2 members, bundle 493,984 B) | `rd3d.data` 879,160 B + `gamedata.data` 293,680 B (2 members, bundle 495,174 B) |
| `.a7minfo` | 1,104 B, **v2** (16-byte footer) | 1,216 B, **v3** (24-byte footer) |
| `.a7me` | 382 B, `FileVersion 3` | 416 B, `FileVersion 4` |
| `.ctt` | `_gamedata/moderate_3rdparty06_01/normalmaps/0/0x2.ctt` 6,926 B → 374,861 B | `_gamedata/celtic_island_campaign_deco_01/normalmaps/0/4x5.ctt` 49,694 B → 375,136 B |
| `.tmc` | `_gamedata/moderate_3rdparty06_01/meshes/2/0x0.tmc` 828,347 B | `_gamedata/celtic_island_campaign_deco_01/meshes/2/0x0.tmc` 883,696 B |
| `.a7t` / `.a7tinfo` / `.a7te` | `data/dlc06/sessions/maps/land_of_lions/colony02_01/colony02_01.*` | `data/base/provinces/celtic/templates/pool/celtic_province_chain_01_easy/celtic_province_chain_01_easy.*` |

The second pair also contributed a `.ctt` (`normalmaps/0/0x14.ctt`, 26,804 B → 375,136 B) and a `.tmc`
(`meshes/2/0x1.tmc`, 249,456 B), so the page comparison is not one page per game.

### 1.1 Sample sizes, stated once

| document | 1800 documents read | 117 documents read |
|---|---|---|
| `.a7minfo` | **301 / 301 shipped** | **145 / 145 shipped** |
| `rd3d.data` | 6 (all sizes except 192/256/768) | **145 / 145 shipped** |
| `gamedata.data` | 2 | 2 |
| `.a7me` | **258 / 258 shipped** | **89 / 89 shipped** |
| `.a7tinfo` | **93 / 93 shipped** (v1 76 / v2 1 / v3 16) | **51 / 51 shipped** (v3 51/51) |
| `.ctt` | 1 | 2 |
| `.tmc` | 2 | 3 |
| prop descriptor | 2 `.prp` | 1 `.cfg` |

The `.a7minfo`, `.a7me` and `.a7tinfo` rows are whole-population. The `rd3d`, `gamedata`, `.ctt`,
`.tmc` and prop rows are samples, and every claim that rests on them says so. In particular
**1800 `rd3d.data` is a 6-document sample of 860 shipped `.a7m`**; the 1800 element list is
cross-checked against the project's own 1800 schema
(`src/IslandEditor.Formats/IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml`), which was
generated from 93 vanilla islands.

### 1.2 How each document was walked

`FileDbDocument`/`BBDom` (the depended-on tool) parses v1, v2 and v3 and **refuses any document that
does not re-serialise byte-identically**, so a successful walk is proof the parse is exact. A scratch
dumper (`DocDump`, §10) emitted every tag and every attribute with its raw payload length; the 117
side additionally went through an independent v3 walker written from
`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §1.5. Both agree on all 145 `rd3d.data` and all 145
`.a7minfo`.

`Describe()`-style dumps and the CSV's `type` column report the **payload length**, because a FileDB
document carries **no type byte** (`READER-FILEDB.md` §1.5: the high `u16` of every record header is 0
in all 1,107,472 tag records walked). The type in the CSV is therefore "what fits the observed
length", cross-checked against the 1800 schema XML where one exists.

---

## 2. The FileDB framing, and what a converter must emit

### 2.1 v3 — the only version 117 uses, and one of the three 1800 uses

```
record := u32 size ; u16 id ; u16 0 ; value[size] padded up to 8
next   = offset + 8 + ((size + 7) & ~7)
id == 0                -> end of the current level
id in 1 .. 0x7FFF      -> tag      (opens a level)
id in 0x8000 .. 0xFFFF -> attribute of the current node
```

Footer, last 24 bytes, verified on all 145 117 `.a7minfo` and all 145 117 `rd3d.data`:

```
-0x18 u32 reserved (0)
-0x14 u32 node count, including the root
-0x10 u32 tag-table offset
-0x0C u32 attribute-table offset
-0x08 u32 8            (meaning UNKNOWN, READER-FILEDB.md §6.1)
-0x04 u32 0xFFFFFFFD
```

Measured on `102_celtic_island_campaign_deco_01.a7minfo` (1,216 B): `(0, 41, 984, 1104, 8, 0xFFFFFFFD)`.

### 2.2 v2 — a 16-byte footer, no node count

`001_moderate_3rdparty06_01.a7minfo` (1,104 B), last 16 bytes
`(912, 1000, 8, 0xFFFFFFFE)` = tag-table offset, attribute-table offset, `8`, sentinel `-2`. The record
framing is v3's; only the footer loses `reserved` and `nodeCount`. 30 of the 301 1800 `.a7minfo` are
this shape, and one of the six sampled 1800 `rd3d.data` (`moderate_3rdparty06_01`) is too.

### 2.3 v1 — id first, LEB128 length, no alignment

`018_moderate_strandedsailor_01.a7minfo` (982 B) and 5 of the 6 sampled 1800 `rd3d.data`. From the
bytes of `moderate_l_01.a7minfo`:

```
01 80 | 08 | 80 01 00 00 80 01 00 00     id 0x8001 (MapSize), LEB128 len 8, value 128,128
02 00                                    id 0x0002 = tag ActiveMapGrid, no length
02 80 | 04 | 30 00 00 00                 id 0x8002 (x), len 4, value 48
04 80 | 80 03 | <384 bytes>              id 0x8004 (bits), LEB128 len 384
```

So a v1 record is `u16 id`, then — **for attributes only** — a LEB128 length, then the payload with
**no 8-byte alignment**. There is no 24-byte footer, no node count and no sentinel: the document ends
with the two dictionaries and a trailing `u32` that `FileDbDocument.DetectVersion` range-checks against
the file length. `Deltas`/`QuantBits`-style documents and the `.ctt` height pages ship in **both**
serialisations in 1800 (`READER-CTTPAGE.md` §2: 288 size-first / 296 id-first of 584 pages), so a
converter that assumes one framing will fail on the other.

### 2.4 What a converter must emit

| direction | must emit |
|---|---|
| 117 → 1800 | v3 is accepted by the 1800 profile (`GameFileDbFormat.AcceptedVersions` = 1, 2, 3) and by the engine (`FileDb_ParseFooter` handles `-3`, `-2` and the v1 tail). **v3 is therefore the safe output**, and it is also what every 117 input already is — so a 117→1800 converter can copy the framing unchanged. |
| 1800 → 117 | 117 ships **v3 only** (145/145 `.a7minfo`, 145/145 `rd3d.data`, 35/35 sampled `gamedata.data`, 51/51 `.a7tinfo`, all sampled `.tmc`/`.ctt`). A v1 or v2 input must be **re-framed to v3**: size-first records, 8-byte-aligned payloads, 24-byte footer with the real node count and the `-3` sentinel. Whether the 117 engine *rejects* v1 is not established (Anno117.exe was not decompiled), so this is a correctness requirement of the shipped set, not a proven engine rule. |

**Binding rule from the README, which the measurements confirm:** bind by **name**, never by id. The
attribute-id map is document-local — 5 distinct id maps across the 145 117 `rd3d.data` and 9 across the
145 `.a7minfo` — and a converter that hard-codes `0x8001 = Version` will write the wrong field.

---

## 3. `.a7minfo` — the island index record

Whole population on both sides (301 / 145). The complete table is the `a7minfo` block of
`port-schema.csv`; the deltas are:

| element | 1800 | 117 | verdict |
|---|---|---|---|
| `MapSize` (root attribute) | 301/301, 2 × i32, 64…768 | 145/145, 2 × i32, 64…960 | **direct copy** |
| `ActiveMapRect` (root attribute) | 301/301, 4 × i32 | 145/145, 4 × i32 | **direct copy** |
| `ActiveMapGrid/{x,y}` | 301/301, = `MapSize / 8` | 145/145, = `MapSize / 8` | **direct copy** |
| `ActiveMapGrid/bits` | 301/301, `y × align4(ceil(x/8))` | 145/145, same rule | **direct copy** (recompute only if the grid changes) |
| `MapSource/SourceMap` | 301/301, UTF-16, 166 B | 145/145, UTF-16, 170…262 B | **transform: rewrite the path** |
| `MapSource/SourceLayerGridName`, `/SourceLayerGridUUID` | 43/301 | 13/145 | **optional in both**; copy when present |
| `Version/VersionList/None/{FileTypeName,FileVersion}` | 2,709 records / 301 docs, 9 entries | 1,305 / 145, the same 9 in the same order | **direct copy** |
| `ObjectMetaInfo/SlotObjects/None/None/{ObjectGuid,ObjectId,Position}` | 5,677 records / 301 | — | **only 1800** |
| `ObjectMetaInfo/SlotObjects/None/value/id` | 417 records | — | **only 1800** |
| `ObjectMetaInfo/RandomSlotObjects/None/None/{ObjectId,Position}` | — | 1,233 records / 94 docs | **only 117** |
| `ObjectMetaInfo/StartCoastDirection/value` | — | 87/145 (tag present 145/145), f32 | **only 117** |
| `AreaTiles`, `AreaIndexes` | — | 74/145, 6/145 | **only 117** |
| `DefaultSessionGUID` (root attribute) | — | 6/145, i32 = 6627 on all 6 | **only 117** |

Two corrections to earlier notes, both measured:

* `Version/VersionList/None/FileTypeName` is **`Utf8`, one byte per character, in both games**
  ("EditorFile" is 10 bytes on both sides; the 1800 schema says `Type="Utf8"`). `04-ISLANDS.md` §2.2
  says "UTF-16 string + int32"; that is wrong for `FileTypeName`.
* `04-ISLANDS.md` §2.3 says "the field names are identical; only the record framing differs". That
  holds for the fields `IslandCatalog` reads, but the three containers above do differ.

`SlotObjects` ↔ `RandomSlotObjects` is not a rename with the same payload: 1800 carries an `ObjectGuid`
per entry and a sibling `value/id`, 117 carries neither and adds an unnamed 4-byte attribute on the
container (227 records over 145 documents). A converter can copy `ObjectId` and `Position` and must
synthesize or drop the rest.

---

## 4. `rd3d.data` — the terrain document

Whole population for 117 (145/145), a 6-document sample for 1800. Every 117 document shares one tag set
(19 names) and one of 5 attribute-id maps (40 distinct attribute names).

### 4.1 The header fields the question names

| field | 1800 (6 sampled) | 117 (145) | verdict |
|---|---|---|---|
| `Terrain/Version` | **2** (6/6) | **2** (145/145) | direct copy — and the engine refuses any other value (`READER-RD3D-HEADER.md` §4: `0x141dd6f79 CMP R14D,0x2`) |
| `GridWidth`, `GridHeight` | `32 × MapSize` | `32 × MapSize` | direct copy |
| `MapSize` | see §3 (root of `.a7minfo`) | see §3 | direct copy |
| `NodeSize` | **32** (6/6) | **32** (145/145) | direct copy |
| `PageSize` | **512** (6/6) | **512** (145/145) | direct copy |
| `UnitScale` | **0.03125** (6/6) | **0.03125** (145/145) | direct copy |
| `NodesPerMeshCluster` | **32** (6/6) | **32** (145/145) | direct copy |
| `MinMeshLevel` | **2** (6/6) | **2** (145/145) | direct copy |
| `MaxMeshLevel` | **absent** (0/6); engine default **8** | **12** (145/145) | **only 117** — write 12 for a 1800 target only if that build accepts it; 8 is the 1800 default |
| `TintPageSize` | **512** (6/6) | **512** (145/145) | direct copy |
| `TintMapWidth`, `TintMapHeight` | `GridWidth/8` (6/6) | **absent** (0/145) | **only 1800** — derive as `GridWidth/8` |
| `TerrainManager` (in `gamedata.data`) | `GameSessionManager/TerrainManager/WorldSize` = 2 × i32 | same | direct copy |
| `MaterialSetFileName` | 2/6, root `data/config/engine/material_sets/` | **145/145**, root `data/base/graphics/library/environment/material_sets/` | **different value, and a LOSS** — §6.2 |
| `CoarseDisplacementMap` | **absent** (0/6) | 145/145 (`width`,`height`,`map` u8) | **only 117** |
| `PropGrid/FileNames` | 5/6, `.prp` ×98 + `.brp` ×1 in the 128 sample | 145/145, `.cfg` in the 128 sample | **copy the array, rewrite every path** — §5 |
| `Terrain/Levels/None/HasMeshArray` | 6/6, `y × align4(ceil(x/8))` bytes | 145/145, same rule on all 1,385 level bitmaps | direct copy |
| `Terrain/ActiveMap` | 5/6 | 145/145 | direct copy |
| `MapSource` | in `.a7minfo`, not here | in `.a7minfo` | direct copy |

### 4.2 Attributes only one game has

| 117 only (145/145 unless stated) | 1800 only (5–6/6) |
|---|---|
| `MaxMeshLevel` (12) | `TintMapWidth`, `TintMapHeight` |
| `NumMaterialCoverageLevels` (4 on 144, 3 on 1) | `NodeSizeWS` at `Terrain` level (value 1; 117 carries it per level only) |
| `NumUsedMatBitsMips` (8…11) | `Terrain/TintsMap` (8 bytes/texel) |
| `UsedMaterialBits` | `Terrain/SlushMap` (8 bytes/texel) |
| root attribute `Fog` (8,192 B at 128 WS, 51,200 B at 320 WS) | `Terrain/AllNormalMapLevels/BaseTextureData` (8 bytes/texel) |
| `Terrain/CoarseDisplacementMap` | — |

`Terrain/MaterialSetFileName` is **not** in either column: it exists in both, but 145/145 in 117 against
2/6 in 1800, and under different path roots (§6.2).
`Terrain/Flags` exists in both but rarely (1800 1/6, 117 14/145); it is optional on both sides.

### 4.3 The tint base texture changed resolution

| | 117 | 1800 |
|---|---|---|
| `TintMapLevels/BaseTextureData` grid | `GridWidth/128` → **32 × 32** at 128 WS | `GridWidth/32` → **128 × 128** at 128 WS |
| payload | 8,192 B = 8 bytes/texel | 131,072 B = 8 bytes/texel |

Same 8-byte texel, **4 × coarser per axis in 117**. A 117 → 1800 port must resample this up; a
1800 → 117 port down. 1800 also carries the same bytes a second time in `Terrain/TintsMap`
(128 × 128 × 8 = 131,072 B, byte-identical prefix in the sampled island), so the 1800 → 117 direction
has a source for the field and the 117 → 1800 direction has to synthesize `TintsMap` from
`BaseTextureData`. `SlushMap` (64 × 64 × 8 = 32,768 B at 128 WS) has **no** 117 counterpart at all.

---

## 5. `gamedata.data`, `.a7me`, `.a7tinfo`, `.ctt`, `.tmc`, prop descriptors

### 5.1 `gamedata.data` — the simulation tree

Root `GameSessionManager` in both. Root `FileVersion` 8 or 9 in 117, 8 in the 1800 sample. The four
fields an island reader uses exist on both sides:

| field | 1800 | 117 |
|---|---|---|
| `SessionSettings/WorldSize` | 2 × i32 = the `.a7minfo` `MapSize` | same |
| `SessionSettings/PlayableArea` | 4 × i32 | same |
| `SessionSettings/GlobalAmbientName` | UTF-16 (`Moderate_01`) | UTF-16 (`amb_celtic_01`, `pbr_wetlands_rain_light_cold_02`) |
| `SessionSettings/VegetationPropSetName` | Utf8 | Utf8 (`ls_wetlands_test_01`) |
| `TerrainManager/WorldSize` | 2 × i32 | 2 × i32 |

The **manager set** is the real difference. Direct children of `GameSessionManager`, union over the two
sampled documents per game:

* **33 shared** (`TerrainManager`, `WorldManager`, `SessionSettings`, `AreaManager`, `AreaIDs`, …).
* **only in 117 (10)**: `CSelectionCursorManager`, `CameraManager`, `ObjectSpawnManager`,
  `RomanizationManager`, `SeasonManager`, `SessionCooldownManager`, `SessionEffectManager`,
  `SessionMiscRenderManager`, `SessionUnitManager`, `WeatherManager`.
* **only in 1800 (7)**: `AreaLinks`, `MilitaryManager`, `SessionCameraManager`, `SessionEconomyManager`,
  `SpawnAreaPoints`, `VisitorManager`, `WorkforceTransferManager`.

This corrects `04-ISLANDS.md` §3.3, which lists `AnimalManager` and `IrrigationManager` as 117
additions: both appear in the 1800 sample too. Sample size: 2 documents per game, so a name in neither
list is simply absent from those four documents, not absent from the game.

A converter copies the tree verbatim. An unknown manager name on the target is a **content** risk
(the engine's manager registry `0x1402a4d80` has no such class — `READER-GAMEDATA.md` §3.3), not a
schema risk, and it is not repairable from the island data.

### 5.2 `.a7me` — the editor map

Whole population, both games. **The element set is identical**: `AnnoEditorLevel`, `FileVersion`,
`ScenarioGuid`, `Dimensions/X|Z`, `ChunkSize/X|Z`, `Chunks/Column/Chunk`. The only differences:

* `FileVersion` is **4 on 89/89** 117 documents; **3 on 204/258 and 4 on 54/258** 1800 documents.
* `ScenarioGuid` appears **exactly on the `FileVersion` 4 documents** in both games (117 76/89,
  1800 54/258), so the two fields move together and a converter must write them as a pair.

### 5.3 `.a7tinfo` — the session template

Whole population (93 / 51). This is where the largest set of renames lives:

| element | 1800 | 117 | verdict |
|---|---|---|---|
| `MapTemplate/Size` | 93/93 | 51/51 | direct copy |
| `MapTemplate/PlayableArea` | 93/93 | 51/51 | direct copy |
| `MapTemplate/InitialPlayableArea` | 15/93 | 51/51 | present in both, different coverage |
| `MapTemplate/IsEnlargedTemplate` | 13/93 | 16/51 | present in both |
| `MapTemplate/ElementCount` | 93/93 | 51/51 | recompute from the child count |
| `MapTemplate/EnlargementOffset` | — | 30/51 | **only 117** |
| `MapTemplate/IslandShift` | — | 20/51 | **only 117** |
| `TemplateElement/Element/MapFilePath` | 26/93 | 21/51 | copy, rewrite the path |
| `TemplateElement/Element/MineSlotMapping` | 25/93 (1,590 child records) | — | **renamed in 117** |
| `TemplateElement/Element/MineSlotActivation` | — | 21/51 | **renamed in 1800** |
| `TemplateElement/Element/IslandSize/value/id` | — | 17/51 | **only 117** |
| `TemplateElement/Element/FertilitySetGUIDs` | — | 17/51 | **only 117** |
| `TemplateElement/Element/FertilitiesPerAreaIndex` | — | 17/51 | **only 117** |
| `Element/Config/TypePerConstructionArea` | — | 29/51 | **only 117** |
| `RandomIslandConfig/value/TypePerConstructionArea` | — | 17/51 | **only 117** |

`MineSlotMapping` ↔ `MineSlotActivation` is a **rename, not a copy**: the two never co-occur, and the
117 side's payload was not compared field by field. Marked `INFERRED` as the same concept.

### 5.4 `.ctt` — the height page: identical

3 pages decoded (2 × 117, 1 × 1800), every one a 66 × 66 `Downsampled` u16 grid plus three `Deltas`
bands at 528² / 264² / 132² with `ScaleFactor` 2048/1024/512 and `QuantBits` 6/7 (the third band's
record is absent in both games; the engine default is 8). **Zero element differences, zero payload-length
differences.** A `.ctt` copies between the games unchanged. The only wrapper difference is the FileDB
version inside the `_CTT`+zlib envelope (117 v3, 1800 v1 or v3).

### 5.5 `.tmc` — the mesh page: identical except ground objects

5 pages decoded (3 × 117, 2 × 1800). Same elements: `Meshes/{width,height,map}`,
`Meshes/map/None/{Vertices,Indices,UsedMaterialBits,GroundObjects}`, 1,024 chunk nodes per page on both
sides. `Vertices` and `Indices` are `i16` arrays whose lengths differ because the islands differ, not
because the format does.

The one structural difference: 1800's `GroundObjects` carries batches
(`FileName` UTF-16, `ID` i32, `PositionsXZ` f32[], `RotationsY` u8[], `Coverages` u8[]); **117's
`GroundObjects` tag is present but empty on all 3 decoded pages** (04-ISLANDS §4.2 found the same on 8
pages). So 1800 → 117 must drop ground-object batches, and 117 → 1800 cannot synthesize them.

### 5.6 Prop descriptors — a different document family

`PropGrid/FileNames` names the descriptor of each prop:

| | 117 | 1800 |
|---|---|---|
| extension | `.cfg` (4/4 in the 128 WS sample) | `.prp` (98) + `.brp` (1) in the 128 WS sample |
| root element | `<Config><ConfigType>MAIN</ConfigType>` | `<Prop><Type>SimplePBR</>` |
| mesh reference | `<FileName>` → `….fbx` inside `<Models>` | `<MeshFileName>` → `….rdm` |
| materials | inline `<Materials><Config><ConfigType>MATERIAL</ConfigType>…<ShaderID>` | `<Materials><Material>` naming a `.rdm`'s material |
| path root | `data/base/graphics/<culture>/environment/props/…` | `data/graphics/props/…`, `data/dlcNN/graphics/props/…` |

Sample: **1 `.cfg` and 2 `.prp`**. That is enough to say the grammar changed and not enough to write a
converter — see §9. The 1800 `.prp` grammar is recovered in `READER-FILEDB.md` §3 (tokeniser
`0x14008eb40`, tree builder `0x14008c860`, `.prp` serialiser `0x141f05280`); the 117 `.cfg` grammar was
**not** decompiled, and `04-ISLANDS.md` §7 lists it as open. The `.cfg` root and the `ConfigType`
values are the same dialect as the 1800 `.cfg` **material-set** files, which is a lead, not a proof.

---

## 6. The material block — where a port stops being mechanical

This section folds in the render-side rules from [21-PORT-RENDER-RULES.md](ANNO117-21-PORT-RENDER-RULES.md)
(Claude) and states, for each, what the bytes show. Two of his statements are confirmed; one is
corrected; one is softened.

### 6.1 Measured shape

| | 117 @128 WS | 1800 @128 WS | 117 @320 WS | 1800 @320 WS |
|---|---|---|---|---|
| `MaterialMapWidth` (field) | 1,024 = `GridWidth/4` | 256 = `GridWidth/16` | 2,560 | 640 |
| `MaterialIDBlockSize` | 2 | 2 | 2 | 2 |
| `MaterialIDs2` bytes | 16,384 | 65,536 | 102,400 | 409,600 |
| `MaterialIDs2` words | **4,096** = 64² | **16,384** = 128² | **25,600** = 160² | **102,400** = 320² |
| `MaterialAlphas2` bytes | 65,536 | 262,144 | 409,600 | 1,638,400 |
| `MaterialAlphas2` words | **16,384** = 128² | **65,536** = 256² | **102,400** = 320² | **409,600** = 640² |

Both arrays are **u32 words of six 5-bit slots, bits 30–31 clear**, in both games: verified
4,096/4,096 and 16,384/16,384 words (117), 16,384/16,384 and 65,536/65,536 (1800), and the same on the
320 WS pair. Decoding `moderate_3rdparty06_01` with that rule reproduces the published histogram
exactly (id 1 = 16,344 slots, id 30 = 15,695, id 29 = 10,756, id 28 = 10,108, id 27 = 9,249 — compare
`docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` §3), which is an independent check that the 117 decode uses
the same algorithm.

Consequences, all arithmetic on the table above:

* ID word raster = `(GridWidth/64)²` in 117, `(GridWidth/32)²` in 1800 → **117 has 4× fewer ID words**.
* Alpha word raster = `(GridWidth/32)²` in 117, `(GridWidth/16)²` in 1800 → **117 has 4× fewer alpha words**.
* Both are consistent with one u32 per *block* (IDs) and one u32 per *texel* (alphas) only if 117's
  **effective** material-map grid is `MaterialMapWidth/8` (= `GridWidth/32`) while 1800's is
  `MaterialMapWidth` (= `GridWidth/16`). `INFERRED` — it is the only reading in which
  `MaterialMapWidth / ID-words == MaterialIDBlockSize` holds on both sides (1800: 256/128 = 2 = the
  block size; 117: 1,024/64 = 16, which is 8 × the block size).

### 6.2 The material set is a LOSS, not a missing optional field

**Correction to 21-PORT-RENDER-RULES.md line 9.** That line says "117 has no such field". The field is
there: `Terrain/MaterialSetFileName` is present on **145/145** 117 `rd3d.data`, with 12 distinct values,
e.g. `data/base/graphics/library/environment/material_sets/celtic_materialset_01.xml`
(156 B at 128 WS) and `data/dlc03/graphics/library/environment/material_sets/egypt_materialset_01.xml`.
`04-ISLANDS.md` §6.3 also records the 1800-profile loader resolving it on 35/35 islands (9 sets, 23–32
materials each).

What *is* true, and is the render-side consequence Claude describes, is that the two installs'
material-set namespaces are **disjoint**:

| scan | result |
|---|---|
| 117 install, `data/base/graphics/library/environment/material_sets/*` | **15 files**; 5 of the 12 sets named by the 145 islands were looked up individually and all 5 are present |
| 117 install, `data/dlc01` + `data/dlc03` `graphics/library/environment/material_sets/*` | the `dlc01` and `dlc03` sets the islands name are present (2 looked up individually) |
| 117 install, `data/config/engine/material_sets/*` | **0** |
| 1800 install, `data/config/engine/material_sets/*` | **19** |
| 1800 install, `data/base/graphics/library/environment/material_sets/*` | **0** |

So a 117 island ported into 1800 keeps a path that resolves to nothing. **Verdict: LOSS with
consequence** — the island's material IDs index a set that is not there. What the engine does without
one is `UNKNOWN`: the 1800 engine defaults the field to `data/config/engine/material_sets/terra_01.xml`
(`0x141dd6ffb`, `MATERIAL-ID-SPACE.md` §6), so the *loader* does not fail, but every ID then points into
`terra_01` instead of the 117 set. `INFERRED` consequence: wrong textures on every painted surface. A
1800 → 117 port has the same problem mirrored, and 117 has no traced default.

The only fixes are outside the island document: ship the 117 set into the 1800 install, or remap the
IDs (§6.3). Neither is a field rename.

### 6.3 The IDs are a namespace, not numbers — TRANSFORM, and the table does not exist

Confirmed from the shipped shader and binary: a `MaterialIDs2` 5-bit value is the material set's
`<Material><ID>` integer, compared 1:1 by `GetCoverageFromInfo`
(`functions_terrain_internal.fxh:155`, `terrain_baking.fx:287-293`, `0x141de751d` →
`MATERIAL-ID-SPACE.md` §1.2). It is **not** an array position, and it is **not** portable:

* the 117 set and the 1800 set are different files with different `<ID>` assignments;
* the same 5-bit value therefore denotes a different material after a port;
* a value with no counterpart in the target set is silently a material the target does not declare.

So `MaterialIDs2` is **TRANSFORM**, and the transform needs a **117 ↔ 1800 material-ID remapping
table**. **That table does not exist**, is not derivable from either island document, and is not
estimated here. `NOT FOUND`.

### 6.4 Resampling rule 1 — IDs are categories, never numbers

Averaging ID 3 and ID 7 yields 5, which is a third material. Any resample of `MaterialIDs2` must
**choose** a value — majority or nearest — and the choice is a **rule to be defined**, not a numeric
transform. Recorded as a rule with no implementation.

### 6.5 Resampling rule 2 — IDs and alphas are coupled, and the merge can overflow six slots

One ID word carries six 5-bit slots; the alphas are per texel and per slot. Because 117's effective
material map is coarser than 1800's (§6.1), **1800 → 117 merges 4 source ID words into 1 target word**
(2×2), i.e. up to 24 source slots into 6. When more than six distinct materials meet in that
neighbourhood, some **must** be dropped, and **which** ones is `NOT FOUND` — nobody has measured it.
The safest source for that rule is how the 1800 engine or the editor builds a block, not a guess.

Claude's rule states the merge as "4 × 4 = 16 source cells into one 1800 block" with 117's map 4×
wider. The field values support "4× wider" (1,024 vs 256) but the *word rasters* run the other way
(4,096 vs 16,384 words), so the 16:1 reduction is at the **texel** level and the 4:1 word merge happens
on **1800 → 117**, not 117 → 1800. The consequence he draws — that >6 materials force a drop and the
drop rule is unmeasured — is right; the direction is the reverse of the one written. Both readings are
recorded here so the renderer's implementation can be checked against §6.1 rather than against prose.

### 6.6 Softened: the arrays are *carried*, and their contents are not derived from the grid

It is **not** established that the engine *reads* `MaterialIDs2`/`MaterialAlphas2` as stored rather than
rebuilding them. What is measured is only this: two 1800 islands of the **same** size carry different
contents, so the bytes are not a function of `GridWidth`/`NodeSize`.

* `moderate_3rdparty06_01` (128 WS): 16,384 words, **3,029 distinct words**, 29 distinct 5-bit IDs
  (measured here by an independent byte decode).
* a second same-size island: **104 distinct words** (Claude's figure, cited not re-measured).

The copy instruction from the FileDb buffer to the texture has not been shown, so every statement in
this document says "the document carries" and never "the engine reads". Marked `UNKNOWN`.

---

## 7. Lossless, transformable, unrepresentable

### 7.1 117 → 1800

**Lossless (byte-for-byte copy of the field, no interpretation):**
`Terrain/{Version,GridWidth,GridHeight,NodeSize,UnitScale,PageSize,TintPageSize,NodesPerMeshCluster,MinMeshLevel,UsingSplitImageHeightMaps,HeightPageBorderTexels,GritMapWidth,GritMapHeight,MaterialIDBlockSize}`;
`Terrain/ActiveMap`, `Terrain/CoarseHeightMap`, `Terrain/GritMap2`, `Terrain/Levels` (all of
`LevelSizeX/Z`, `NodeSizeWS`, `Version`, `MinYArray`, `MaxYArray`, `HasMeshArray`),
`Terrain/AllNormalMapLevels/Levels`, `Terrain/TintMapLevels/Levels`, `WaterInfos`, `WaterFlow`;
`PropGrid/Instances/None/{Index,Position,Rotation,Scale,Color,AdaptTerrainHeight}`;
`.a7minfo` `MapSize`, `ActiveMapRect`, `ActiveMapGrid`, `Version/VersionList`;
all of `.a7me` except `FileVersion`/`ScenarioGuid`; the whole `.ctt` page; the whole `.tmc` page minus
`GroundObjects`.

**Transformable (state the transform):**

| field | transform |
|---|---|
| `MaterialMapWidth`, `MaterialMapHeight` | `÷ 4` |
| `MaterialIDs2` | resample the word raster 2× up per axis (4,096 → 16,384 words at 128 WS) **and** remap every 5-bit ID through the 117↔1800 table that does not exist. Resample by *choosing*, never by averaging. |
| `MaterialAlphas2` | resample the word raster 2× up per axis |
| `Terrain/TintMapLevels/BaseTextureData` | resample 4× up per axis (32² → 128² at 128 WS), 8 bytes/texel both sides |
| `TintMapWidth`, `TintMapHeight` | synthesize as `GridWidth/8` |
| `Terrain/TintsMap` | synthesize from `TintMapLevels/BaseTextureData` (1800 ships the same bytes twice) |
| `PropGrid/FileNames` | rewrite each path (`.cfg` → `.prp`), keep the array sorted (`Index` is a binary-search position) |
| `MapSource/SourceMap` | rewrite the path for the 1800 install |
| `GameSessionManager/SessionSettings/GlobalAmbientName` | keep the value, rewrite the path root |
| `.a7tinfo` `Element/Config/TypePerConstructionArea`, `IslandSize`, `FertilitySetGUIDs`, `FertilitiesPerAreaIndex` | no 1800 field — drop, and report it |
| `.a7tinfo` `MineSlotActivation` | rename to `MineSlotMapping` (`INFERRED`) |
| `.a7tinfo` `EnlargementOffset`, `IslandShift` | no 1800 field — drop |
| `.a7minfo` `RandomSlotObjects` | rename to `SlotObjects`; `ObjectId`/`Position` copy, `ObjectGuid`/`value/id` cannot be synthesized |
| `.a7me` `FileVersion` 4 | write 3 unless the target accepts 4; `ScenarioGuid` moves with it |

**Unrepresentable in 1800 (no counterpart, must be dropped and reported):**
`Terrain/MaxMeshLevel` (12), `Terrain/NumMaterialCoverageLevels`, `Terrain/NumUsedMatBitsMips`,
`Terrain/UsedMaterialBits`, `Terrain/CoarseDisplacementMap`, root `Fog`,
`ObjectMetaInfo/StartCoastDirection`, `AreaTiles`, `AreaIndexes`, `DefaultSessionGUID`,
`PropGrid/FileNames` entries whose `.cfg` has no `.prp` counterpart (all of them until a converter
exists), and every `.tmc` ground object (there are none to lose, 117 ships none).

**Losses with a consequence (the data is there, the meaning is not):**
the **material set** (§6.2) and the **material-ID namespace** (§6.3). Both make the ground textures
wrong while the document stays structurally valid.

### 7.2 1800 → 117

**Lossless:** the same header block, `Terrain/Levels`, `ActiveMap`, `CoarseHeightMap`, `GritMap2`,
`WaterInfos`, `WaterFlow`, `PropGrid/Instances/None` (all six fields), `.a7minfo`
`MapSize`/`ActiveMapRect`/`ActiveMapGrid`/`Version/VersionList`, the `.ctt` page, the `.tmc` page minus
`GroundObjects`.

**Transformable:**

| field | transform |
|---|---|
| `MaterialMapWidth`, `MaterialMapHeight` | `× 4` |
| `MaterialIDs2` | merge 4 words → 1 (2×2), keeping ≤ 6 slots; **which** IDs survive is `NOT FOUND`; every ID must be remapped through the 117↔1800 table |
| `MaterialAlphas2` | merge 4 words → 1 |
| `Terrain/TintMapLevels/BaseTextureData` | resample 4× down per axis |
| `Terrain/TintsMap`, `Terrain/SlushMap` | no 117 field — fold into the tint base texture or drop; `SlushMap` has no 117 destination at all |
| `Terrain/AllNormalMapLevels/BaseTextureData` | no 117 field — drop |
| `Terrain/NodeSizeWS` | drop (117 carries it per level only) |
| `PropGrid/FileNames` | rewrite each path (`.prp`/`.brp` → `.cfg`) — and no `.cfg` exists until one is written |
| `.a7minfo` `SlotObjects` | rename to `RandomSlotObjects`; drop `ObjectGuid` and `value/id` |
| `.a7tinfo` `MineSlotMapping` | rename to `MineSlotActivation` (`INFERRED`) |
| `.a7me` `FileVersion` 3 | write 4; add `ScenarioGuid` |

**Unrepresentable in 117:** `Terrain/TintMapWidth`, `Terrain/TintMapHeight`, `Terrain/TintsMap`,
`Terrain/SlushMap`, `Terrain/AllNormalMapLevels/BaseTextureData`, `Terrain/NodeSizeWS`,
`ObjectMetaInfo/SlotObjects` (`ObjectGuid`, `value/id`), `.tmc` `GroundObjects` batches, `.a7tinfo`
`RandomlyPlacedThirdParties/None/value/id`.

**Losses with a consequence:** the material set (§6.2, mirrored — 1800's `data/config/engine/…` root
does not exist in 117) and the material-ID namespace (§6.3).

### 7.3 The blockers, in order

1. **Prop GUIDs** — 117 GUIDs do not exist in 1800 and vice versa (21-PORT-RENDER-RULES.md line 13).
   Every prop is unresolved by default. No mapping table exists.
2. **Material-ID remapping** (§6.3). No table exists.
3. **Material set** (§6.2). Not a table: a file the target install does not have.
4. **The >6-material merge rule** (§6.5) for 1800 → 117. Not measured.
5. **The `.cfg` ↔ `.prp` grammar** (§5.6). Not decompiled on the 117 side.

Items 1–4 make a port *structurally valid and visually wrong*. That is the honest state.

---

## 8. What this document corrects

| document | claim | correction |
|---|---|---|
| `04-ISLANDS.md` §2.2 | `.a7minfo` `FileTypeName` is "UTF-16 string + int32" | it is **Utf8** (one byte per character) in **both** games; 1800 schema `Type="Utf8"`, and "EditorFile" is 10 bytes on both sides |
| `04-ISLANDS.md` §2.3 | "the field names are identical; only the record framing differs" | true for the fields `IslandCatalog` reads; `SlotObjects`↔`RandomSlotObjects`, `StartCoastDirection`, `AreaTiles`/`AreaIndexes` and `DefaultSessionGUID` differ |
| `04-ISLANDS.md` §3.2 | `MaterialSetFileName` has "no 1800 counterpart" | 1800 has the field on 2/6 sampled islands (different path root); 117 has it 145/145 |
| `04-ISLANDS.md` §3.3 | 117 adds `AnimalManager`, `IrrigationManager` | both appear in the 1800 sample too |
| `04-ISLANDS.md` §5 | 117 adds `EnlargementOffset`, `IslandShift`, `InitialPlayableArea`, `TypePerConstructionArea` | `InitialPlayableArea` is in **both** (117 51/51, 1800 15/93); the 117-only set is larger than listed (§5.3) |
| `21-PORT-RENDER-RULES.md` line 9 | "117 has no such field" (`MaterialSetFileName`) | the field exists 145/145; the *namespace* is disjoint — the LOSS conclusion stands (§6.2) |
| `21-PORT-RENDER-RULES.md` line 10 | "117's material map is 4× wider … merges 4×4 = 16 source cells into one 1800 block" | the field is 4× larger, the word raster is 4× **smaller**; the 4:1 merge is **1800 → 117** (§6.5). The drop rule is still `NOT FOUND`. |
| this document, first draft | "1 byte/cell (117) vs 4 bytes/cell (1800)" | wrong: **both are u32 words of 6 × 5-bit slots**; the rasters differ in size, not in element width (§6.1) |

---

## 9. Unresolved

1. **The 117 material-map unit.** `MaterialMapWidth/ID-words` is 16 in 117 and 2 in 1800. Either 117's
   field is 8× its effective grid (the reading used here, `INFERRED`) or 117's `MaterialIDBlockSize`
   means something different. Settling it needs `Anno117.exe`, which was not decompiled.
2. **Which IDs survive a >6-material merge** (§6.5). `NOT FOUND`. The candidate source is the 1800
   engine's or editor's own block builder.
3. **The 117 ↔ 1800 material-ID table** and the **prop GUID table**. Neither exists.
4. **Whether the engine reads or rebuilds `MaterialIDs2`/`MaterialAlphas2`** (§6.6). The copy
   instruction has not been shown.
5. **The `.cfg` grammar.** 1 document read. Is it the 1800 `.cfg` material-set grammar reused, or a new
   one? Not established.
6. **`MineSlotMapping` ↔ `MineSlotActivation`** — assumed the same concept from the rename; payloads not
   compared.
7. **`Terrain/Flags`** (i32, 1800 1/6, 117 14/145) and **`NumMaterialCoverageLevels`** (117 only): what
   they gate was not established.
8. **1800 `rd3d.data` is a 6-document sample of 860 `.a7m`.** Every "only in 1800"/"only in 117" in the
   `rd3d` block of the CSV is a statement about those 6 documents plus the 93-island schema, not about
   all 860.
9. **`gamedata.data` is a 2-document sample per game.** The manager lists are unions over two islands.
10. **`.a7t`/`.a7te` payloads** — the bundles were not decoded beyond one per game (04-ISLANDS §5).

---

## 10. Evidence index

Scratch, `%TEMP%\opencode\anno117\port\`:

| artifact | contents |
|---|---|
| `DocDump/` | scratch C# dumper: every tag and attribute of a FileDB document with its raw payload length; validates the byte-identical round trip |
| `docs.tsv`, `docs2.tsv`, `docs3.tsv`, `docs4.tsv` | the dump of every document in §1 |
| `t_1800info_all.tsv`, `t_117tinfo_all.tsv`, `t_1800tinfo_all.tsv`, `t_1800rd3d6.tsv`, `t_ms.tsv` | population dumps (`.a7minfo` 301, `.a7tinfo` 51 + 93, `rd3d` 6) |
| `parse_filedb.py`, `census.py` | independent v3 walker and name census (145/145 `rd3d`, 145/145 `.a7minfo`) |
| `matid.py` | the 6 × 5-bit word check on `MaterialIDs2`/`MaterialAlphas2` |
| `build_csv.py` | generates `port-schema.csv`; the only hand-written columns are `verdict` and `conversion_note` |
| `x117/`, `xb1800/`, `x1800all/` | the extracted `.ctt`, `.tmc`, `.a7me` and `.a7tinfo` used above |
| `infl_*.ctt.bin` | the `_CTT`+zlib payloads, inflated |
