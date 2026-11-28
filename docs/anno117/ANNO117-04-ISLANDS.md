# Anno 117 — the island family

Game: 117        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
What Anno 117 ships for islands and session templates, in what container, with which fields, and
what the existing Anno 1800 reader does with it.

Read-only survey. Nothing under the install was written. Every number below is a measurement with
the file and the field or offset it came from; anything inferred is marked `INFERRED`. Absence
claims state the scan. Scratch scripts and extractions live in
`%TEMP%\opencode\anno117\islands\` (listed in §8).

The companion file **[islands-117.csv](data/islands-117.csv)** is the complete enumeration: one row per
shipped record of the family, 872 rows, no sample.

| column | meaning |
|---|---|
| `path` | the index path, `|` separating an archive member |
| `extension` | `.a7m`, `.a7minfo`, `.a7me`, `.a7t`, `.a7te`, `.a7tinfo`, `rd3d.data`, `gamedata.data` |
| `bytes` | uncompressed size from the index record |
| `world_size` | the island's `.a7minfo` `MapSize`, or the template's `.a7tinfo` `MapTemplate/Size` |
| `file_version` | the document's own version field: `.a7minfo` `EditorFile` = 4; `.a7m`/`rd3d.data` `Terrain/Version` = 2; `gamedata.data` 8/9/10 (sample only); `.a7me`/`.a7te` `<FileVersion>` = 4; empty where the document has none (`.a7t`, `.a7tinfo`) |
| `has_rd3d`, `has_gamedata` | whether the bundle (or the record itself) carries that member; empty where the question does not apply |
| `blocks` | the document's top-level tags, or the container's members, as measured |
| `notes` | FileDB version, index flags/archive, dangling references, level counts, and anything not measured |

---

## 0. Method and what was measured

| step | tool | coverage |
|---|---|---|
| every record of the index | `walk_index.py` (scratch), FileDB v3 walk of `maindata\file_h.db` | **452,477/452,477 live records**, 173,867,010,399 B — both totals equal the earlier `format_audit.py --profile 117` pass, so the walk is complete |
| cross-check of the top-level counts | `RdaConsole find "<game>" "*.a7m"` (directory walk of all 42 `.rda`) | identical counts for all six `.a7*` extensions (§1.2) |
| every `.a7minfo` | extracted 145/145, parsed with a FileDB v3 reader written for this survey | 145 parsed, 0 failed, 145/145 byte-exact walk + footer node count |
| every `rd3d.data` | extracted 145/145 from the `.a7m` members | 145 parsed, 0 failed, 145/145 byte-exact |
| `gamedata.data` | extracted the 35-island sample | 35 parsed, 0 failed |
| page census | `.tmc` / `.ctt` / `.dds` counts per level, from the index | 33,802 `.tmc`, 50,576 `.ctt`, 85,075 tint `.dds` |
| page documents | 8 `.tmc` + 1 `.ctt` + 1 `.dds` decoded structurally | 9/9 |
| `.a7me` / `.a7te` / `.a7tinfo` | all 89 + 50 + 51 extracted and read | 190/190 |
| the project's own 1800 reader | `IslandCatalog.Read` and `IslandSceneLoader.Load` fed the 117 bytes through a scratch `IGameDataSource` built from the index dump | catalog 145/145, scene 35/35 |
| 1800 comparison | 301 `.a7minfo` version-classified, 6 `rd3d.data` + 2 `gamedata.data` + `.a7me`/`.a7te`/`.a7t`/`.a7tinfo`/`.tmc`/`.ctt` decoded with the same reader | see §2, §5 |

The extraction harness (`%TEMP%\opencode\anno117\islands\probe`, `IslProbe`) references the built
`IslandEditor.Formats.dll`, `IslandEditor.Core.dll` and `SequenceCore.dll` from
`src\...\bin\Release\net10.0` and opens the install read-only. No repository file was modified; the
scratch project lives outside the repository.

---

## 1. Inventory — the whole population

### 1.1 Counts per extension

Index: `maindata\file_h.db`, 148,229,944 B, 452,477 live records. Extension = the last `.` of the
record's leaf name, so `x.a7m|rd3d.data` counts as `rd3d.data` (the `|` is the archive-member
separator the index uses).

| extension | records | bytes | shape |
|---|---:|---:|---|
| `.a7m` | **145** | 522,044,942 | RDA V2.2 bundle, 2 members |
| `.a7minfo` | **145** | 312,568 | FileDB v3 document |
| `rd3d.data` | **145** | 1,471,361,064 | FileDB v3 document, member of `.a7m` |
| `gamedata.data` | **196** | 5,117,974,208 | FileDB v3 document; 145 in `.a7m`, 51 in `.a7t` |
| `.a7me` | **89** | 92,365 | `<AnnoEditorLevel>` pseudo-XML text |
| `.a7t` | **51** | 110,495,645 | RDA V2.2 bundle, 1 member (`gamedata.data`) |
| `.a7tinfo` | **51** | 260,576 | FileDB v3 document |
| `.a7te` | **50** | 1,793,964 | `<AnnoEditorLevel>` pseudo-XML text |
| **total** | **872** | 7,224,335,332 | |

Two facts follow directly from the counts:

* **145 islands, one `.a7m` per `.a7minfo`.** 145 of each, and every `.a7m` has exactly the two
  members `rd3d.data` and `gamedata.data` (member census over the index: 145 + 145 member records,
  no other member name under a `.a7m`). Anno 1800 ships 860 `.a7m` against 301 `.a7minfo`, so the
  1:1 pairing is a 117 property, not a 1800 one.
* **196 `gamedata.data` = 145 island sessions + 51 template sessions.** The extra 51 are the
  members of the 51 `.a7t` bundles.

### 1.2 Cross-check with a directory walk

`RdaConsole find "<game>" "<pattern>"` walks the 42 archive directories, not the index. Exact
counts agree with §1.1: `*.a7m` 145, `*.a7minfo` 145, `*.a7me` 89, `*.a7t` 51, `*.a7te` 50,
`*.a7tinfo` 51. (`RdaConsole list` with a substring filter over-counts — `.a7m` also matches
`.a7minfo` and `.a7me` — so `find`'s anchored wildcard is the one used here.)

### 1.3 Per session/pool folder

`pool` = the path up to and including the folder under `islands/` or `templates/`. Every record of
the family, no sample.

| pool | .a7m | .a7minfo | rd3d.data | gamedata.data | .a7me | .a7t | .a7tinfo | .a7te |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `data/base/provinces/celtic/islands/3rdparty` | 3 | 3 | 3 | 3 | 3 | · | · | · |
| `data/base/provinces/celtic/islands/campaign` | 11 | 11 | 11 | 11 | 11 | · | · | · |
| `data/base/provinces/celtic/islands/deco` | 9 | 9 | 9 | 9 | 9 | · | · | · |
| `data/base/provinces/celtic/islands/pool` | 22 | 22 | 22 | 22 | 22 | · | · | · |
| `data/base/provinces/celtic/templates/campaign` | · | · | · | 1 | · | 1 | 1 | 1 |
| `data/base/provinces/celtic/templates/events` | · | · | · | 1 | · | 1 | 1 | 1 |
| `data/base/provinces/celtic/templates/pool` | · | · | · | 15 | · | 15 | 15 | 15 |
| `data/base/provinces/roman/islands/3rdparty` | 3 | 3 | 3 | 3 | 3 | · | · | · |
| `data/base/provinces/roman/islands/campaign` | 2 | 2 | 2 | 2 | 2 | · | · | · |
| `data/base/provinces/roman/islands/deco` | 6 | 6 | 6 | 6 | 6 | · | · | · |
| `data/base/provinces/roman/islands/pool` | 27 | 27 | 27 | 27 | 27 | · | · | · |
| `data/base/provinces/roman/templates/campaign` | · | · | · | 1 | · | 1 | 1 | 1 |
| `data/base/provinces/roman/templates/events` | · | · | · | 1 | · | 1 | 1 | 1 |
| `data/base/provinces/roman/templates/pool` | · | · | · | 15 | · | 15 | 15 | 15 |
| `data/dlc01/provinces/roman/islands/pool` | 6 | 6 | 6 | 6 | 6 | · | · | · |
| `data/dlc01/provinces/roman/templates/campaign` | · | · | · | 1 | · | 1 | 1 | 1 |
| `data/dlc01/provinces/roman/templates/pool` | · | · | · | 15 | · | 15 | 15 | 15 |
| `data/dlc03/provinces/egypt/islands/pool` | 56 | 56 | 56 | 56 | **·** | · | · | · |
| `data/dlc03/provinces/egypt/templates/pool` | · | · | · | 1 | · | 1 | 1 | **·** |

Two gaps in the shipped set, both counted rather than assumed:

* **No `.a7me` for any of the 56 egypt islands** (`data/dlc03/...`: 0 of 56), while every celtic and
  roman island ships one (89 of 89). Each egypt `.a7minfo` still names an `.a7me` in
  `MapSource/SourceMap`; that path is **not in the index** — 56/56 of those islands have a dangling
  `SourceMap`. The 1800 reader prints this as `not shipped for this island` (observed in the scene
  run, §6.3).
* **One template ships no `.a7te`**: `egypt_province_default_01` (`.a7tinfo` and `.a7t` present,
  `.a7te` absent) — 51 `.a7t`/`.a7tinfo` against 50 `.a7te`.

### 1.4 World sizes

`MapSize` from each island's `.a7minfo` (root attribute, §2.2). 145/145 islands:

| world size (WS) | 64 | 128 | 192 | 256 | 320 | 384 | 448 | 512 | 576 | 640 | 704 | 768 | 960 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| islands | 1 | 23 | 5 | 25 | 20 | 11 | 17 | 29 | 5 | 1 | 2 | 1 | 5 |

Larger islands are egypt DLC: every size above 512 WS except 768 (a `dlc01` roman island) is in
`data/dlc03/provinces/egypt/islands/pool`.

---

## 2. `.a7minfo` — the island index record

### 2.1 Format

All 145 are **FileDB v3**: 24-byte footer, `u32 reserved, u32 nodeCount, u32 tagTableOffset,
u32 attributeTableOffset, u32 8, u32 0xFFFFFFFD`. The walk consumes the body byte-for-byte to
`tagTableOffset` and its tag+attribute+root count equals the footer's `nodeCount` on **145/145**
islands. Sizes 1,136–6,240 B.

The 1800 file at `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7minfo`
(3,171 B) is **FileDB v1**, a different on-disk shape (id-first records, no sentinel; the 1800
profile accepts versions 1, 2 and 3, `GameProfiles.Anno1800.FileDb`). So the two are *not* the same
shape, but the difference is a FileDB **version**, not a 117 invention — Anno 1800 itself ships
mixed versions. Classification by the last `u32` over **all 301** 1800 `.a7minfo`: v1 209, v3 62,
`-2` (16-byte footer) 30. Over all 145 117 `.a7minfo`: v3 145, nothing else.

First 64 bytes, side by side:

```
117  data/base/provinces/celtic/islands/3rdparty/celtic_island_3rdparty_pirate_01/…a7minfo
     08 00 00 00 01 80 00 00 40 01 00 00 40 01 00 00 00 00 00 00 02 00 00 00 04 00 00 00
     02 80 00 00 28 00 00 00 00 00 00 00 04 00 00 00 03 80 00 00 28 00 00 00 00 00 00 00
     40 01 00 00 04 80 00 00
     -> record 1: size 8, attribute 0x8001 = MapSize, value 320, 320
     -> record 2: terminator (id 0), then tag 2 = ActiveMapGrid, attribute 0x8002 = x = 40
1800 data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7minfo
     01 80 08 80 01 00 00 80 01 00 00 02 00 02 80 04 30 00 00 00 03 80 04 30 00 00 00
     04 80 80 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
     00 00 00 00 00 00 00 00
     -> FileDB v1: the attribute id comes first and the value length is packed beside it
```

The field *names* are identical; only the record framing differs (§2.3).

### 2.2 Fields, as the 1800 reader reads them

`IslandCatalog.Read` (`src\IslandEditor.Sequence\IslandCatalog.cs`) reads `MapSize`,
`ActiveMapGrid/x`, `ActiveMapGrid/y`, `Version/VersionList/None/FileTypeName` + `FileVersion` and
`MapSource/SourceMap`. The table adds the two root fields the other shipped readers see
(`ActiveMapRect`, `StartCoastDirection`). Measured over 145/145:

| field | where | width | value in 117 | present |
|---|---|---|---|---|
| `MapSize` | root **attribute** 0x8001 | 8 B = 2 × int32 | 64…960 per axis (both axes equal on 145/145) | 145/145 |
| `ActiveMapGrid/x`, `/y` | tag `ActiveMapGrid`, attributes | 4 B each | `MapSize / 8` on all 145 (e.g. 320 WS → 40) | 145/145 |
| `ActiveMapGrid/bits` | attribute | `y × align4(ceil(x/8))` B | one bit per grid cell, each row padded to a 4-byte boundary — **145/145** | 145/145 |
| `Version/VersionList/None/FileTypeName`, `FileVersion` | tag id 1 (`None`) under `VersionList` | UTF-16 string + int32 | 9 entries in the same order as 1800; `EditorFile` = **4** on 145/145 | 145/145 |
| `MapSource/SourceMap` | attribute | UTF-16 string | the island's `.a7me`, backslash-separated | 145/145 (56 dangling, §1.3) |
| `ActiveMapRect` | root attribute 0x8005 | 16 B = 4 × int32 | e.g. `24 0 312 320` | 145/145 |
| `ObjectMetaInfo/StartCoastDirection/value` | attribute | 4 B | a float bit pattern | 145/145 |

The nine `VersionList` entries on all 145 islands are `EditorFile=4, SessionSettings=2,
CameraSequences=2, ObjectLabels=2, TerrainSettings=2, ObjectGroups=3, NuggetsMasks=2, Regions=2,
Nuggets=10` — the same list and order as the 1800 `moderate_l_01` document (`EditorFile=4` there
too).

`MapSize` is world units, not cells: `MapSize × 32 = GridWidth` in every `rd3d.data` (§3.3), and
`GridWidth × UnitScale = MapSize` on all 35 sampled islands (§6.3).

### 2.3 Nothing the reader asks for is missing; two 1800-only shapes

A schema-free comparison of the tag/attribute names (`IslProbe describe`, both documents, no schema
filter) shows the 117 `.a7minfo` carries every name `IslandCatalog` reads. The differences are
outside that reader's fields:

* 1800 has `ObjectMetaInfo/SlotObjects`; 117 has `ObjectMetaInfo/RandomSlotObjects` (a different
  child tag under the same parent).
* 117 documents use tag ids 2…9 where 1800 uses 2…8 (`AreaTiles` / `AreaIndexes` appear in 80 of
  145 islands), and attribute ids are document-local: 9 different attribute-id maps across the 145
  `.a7minfo`. **Bind by name, never by id** — the same rule the README states for `file_h.db`, and
  it holds for island documents too.

---

## 3. `.a7m` — the island bundle

### 3.1 Container

Every `.a7m` starts with `"Resource File V2.2"` — the same 792-byte RDA header, 32-byte block
descriptor and 560-byte entry as Anno 1800 (container work is in `01-CONTAINER.md`; this survey
re-reads the same bytes with the project's `RdaArchive`). Sizes 176,254–27,429,065 B, `flags=0` in
the index on 145/145.

Members, from the bundle directory (each of the 35 sampled bundles was opened with
`RdaArchive.FromBytes` and both members read; the index lists the same two member records for all
145):

| member | count | stored | flags |
|---|---:|---|---|
| `rd3d.data` | 145 | 276,176–63,788,952 B plain | `flags=1` (zlib) on 145/145 |
| `gamedata.data` | 145 (islands) + 51 (`.a7t`) | 80,008–133,909,176 B plain | `flags=1` (zlib) on 196/196 |

`gamedata.data` also appears as the single member of every `.a7t` template bundle (§5).

### 3.2 `rd3d.data` — the terrain document

**FileDB v3, 145/145** (footer `-3`; body walk byte-exact, node count equal to the footer's on all
145). The first 24 bytes (the `Terrain` tag and the `Version` record) are identical on all 35 sampled
islands; the following `GridWidth`/`GridHeight` records differ only in their 4-byte values.

```
00 00 00 00 02 00 00 00   tag 2 = Terrain, size 0
04 00 00 00 01 80 00 00   02 00 00 00   attribute 0x8001 = Version = 2
04 00 00 00 02 80 00 00   00 10 00 00   attribute 0x8002 = GridWidth = 4096
04 00 00 00 03 80 00 00   00 10 00 00   attribute 0x8003 = GridHeight = 4096
04 00 00 00 04 80 00 00   …            attribute 0x8004 = NodeSize
```

**Chunk ids.** The document carries its own two dictionaries in the footer (tag table at
`footer -0x10`, attribute table at `footer -0x0C`), exactly as `READER-FILEDB.md` §1.4 describes.
All 145 share one tag set:

```
2 Terrain, 3 ActiveMap, 4 AllNormalMapLevels, 5 Levels, 6 Flags, 7 TintMapLevels,
8 BaseTextureData, 9 CoarseHeightMap, 10 CoarseDisplacementMap, 11 MinYArray, 12 MaxYArray,
13 HasMeshArray, 14 GritMap2, 15 WaterInfos, 16 WaterFlow, 17 PropGrid, 18 FileNames,
19 Instances
```

The attribute table is **not** stable: 5 distinct id maps across the 145 documents (80 / 51 / 11 / 2
/ 1 islands), because ids are assigned in first-use order and not every document uses every name
(e.g. `Flags` is 0x8010 where `NumMaterialCoverageLevels` is absent, and 0x8011 where it is
present). The union of names is 40; ids range 0x8001–0x8028. This is the same trap the README
records for `file_h.db`.

**Blocks.** All 145 have the same four roots: `Terrain`, `WaterInfos`, `WaterFlow`, `PropGrid`, and
one root attribute `Fog` (8,192 B). `Terrain` holds `ActiveMap`, `AllNormalMapLevels`,
`TintMapLevels`, `CoarseHeightMap`, `CoarseDisplacementMap`, `Levels`, `GritMap2`;
`PropGrid` holds `FileNames` and `Instances`.

**Header fields** (what `IslandSceneLoader.ReadHeader` asks for), 145/145:

| field | value in 117 | note |
|---|---|---|
| `Terrain/Version` | **2** | 145/145 |
| `Terrain/GridWidth`, `GridHeight` | `32 × MapSize` (2,048…30,720) | 145/145 |
| `Terrain/UnitScale` | **0.03125** (float `0x3D000000`) | 145/145 |
| `Terrain/NodeSize` | **32** | 145/145 |
| `Terrain/PageSize` | **512** | 145/145 |
| `Terrain/NodesPerMeshCluster` | **32** | 145/145 |
| `Terrain/MinMeshLevel` | **2** | 145/145 |
| `Terrain/MaxMeshLevel` | **12** | 145/145 (no 1800 counterpart) |
| `Terrain/TintPageSize` | **512** | 145/145 |
| `Terrain/MaterialIDBlockSize` | **2** | 145/145 |
| `Terrain/MaterialMapWidth`, `Height` | `GridWidth / 4`, 512…7,680 | 145/145 |
| `Terrain/GritMapWidth`, `Height` | `GridWidth / 16`, 128…1,920 | 145/145 |
| `Terrain/HeightPageBorderTexels` | **8** | 145/145 |
| `Terrain/NumMaterialCoverageLevels` | **4** on 144, **3** on 1 | 145/145 |
| `Terrain/UsingSplitImageHeightMaps` | `True` | 145/145 |
| `Terrain/MaterialSetFileName` | e.g. `data/base/graphics/library/environment/material_sets/celtic_materialset_01.xml` | 145/145 (no 1800 counterpart) |
| `Terrain/CoarseHeightMap/width`, `height` | `GridWidth / 16 + 1`, 129…1,921; `map` = `width × height × 2` bytes (16-bit samples: 257² × 2 = 132,098 on a 128 WS island) | 145/145 |
| `Terrain/MaterialIDs2`, `MaterialAlphas2` | present, lengths divide by the block size | 145/145 |
| `Terrain/Levels/None` | `ceil(log2(MapSize)) + 1` levels | 145/145 |
| `Terrain/Levels/None/HasMeshArray` | `x`, `y`, `bits` on **1,385/1,385** levels | 145/145 |
| `Terrain/AllNormalMapLevels/Levels/None/Flags` | one `Flags` per level | 145/145 |
| `Terrain/TintMapLevels/Levels/None/Flags` | one `Flags` per level | 145/145 |
| **`Terrain/TintMapWidth`, `TintMapHeight`** | **absent** | **145/145 absent** |
| `Terrain/TintsMap`, `Terrain/SlushMap` | **absent** | 145/145 absent |
| `Terrain/AllNormalMapLevels/BaseTextureData` | **absent** (117 has `TintMapLevels/BaseTextureData`) | 145/145 |

Absence statement: the names above were checked as *tag or attribute names* in the document's own
dictionaries of all 145 `rd3d.data`, and separately in a schema-free `Describe()` dump of the 117
and the 1800 document (17,277 tag records in the 1800 file). `TintMapWidth`/`TintMapHeight`/
`TintsMap`/`SlushMap` occur in the 1800 document and in none of the 145 117 documents.

117 adds, compared with the 1800 `moderate_l_01` document: `MaxMeshLevel`,
`MaterialSetFileName`, `NumMaterialCoverageLevels`, `NumUsedMatBitsMips`, `UsedMaterialBits`,
`CoarseDisplacementMap`, `Fog`. 1800 adds `NodeSizeWS` as a *Terrain* attribute (117 has it per
level), `TintsMap`, `SlushMap`, `AllNormalMapLevels/BaseTextureData`, `TintMapWidth/Height`.

`HasMeshArray/bits` follows the same bitmap rule as the `.a7minfo` grid: `y × align4(ceil(x/8))`
bytes, verified on all **1,385** level bitmaps of all 145 islands.

### 3.3 `gamedata.data` — the session document

Extracted for the 35-island sample: 35/35 parse as **FileDB v3**, one root `GameSessionManager`,
93–115 tags and 34–74 attributes per document.

| field | where | value |
|---|---|---|
| root `FileVersion` | first record, attribute 0x8001 | **8** ×4, **9** ×14, **10** ×17 islands |
| `GameSessionManager/SessionSettings/WorldSize` | attribute | equals the `.a7minfo` `MapSize` (35/35) |
| `.../SessionSettings/PlayableArea` | attribute | 16 B, e.g. `0 0 128 128` |
| `.../SessionSettings/GlobalAmbientName` | UTF-16 | `amb_roman_01` ×14, `amb_celtic_01` ×10, `amb_egypt_01` ×9, `pbr_wetlands_rain_light_cold_02` ×2 |
| `.../SessionSettings/VegetationPropSetName` | UTF-16 | present on all 35 |
| `GameSessionManager/TerrainManager/WorldSize` | attribute | 8 B (117-only location) |

The session managers themselves changed (117 adds `SeasonManager`, `WeatherManager`,
`IrrigationManager`, `SessionUnitManager`, `RomanizationManager`; 1800 has `AnimalManager`,
`MilitaryManager`, `StreetMap`, `QuestObject`…), but the four fields the island reader uses exist on
both sides.

---

## 4. Pages and levels — the LOD ladder

### 4.1 The ladder is a pure power-of-two halving, from 1 WS nodes

`Terrain/Levels/None[i]` carries `LevelSizeX`, `LevelSizeZ`, `NodeSizeWS`, and children `MinYArray`,
`MaxYArray`, `HasMeshArray`. On **145/145** islands:

* level count = `ceil(log2(MapSize)) + 1` (64→7, 128→8, 192/256→9, 320/384/448/512→10,
  576/640/704/768/960→11);
* `NodeSizeWS = 2^level`, `LevelSize = ceil(MapSize / 2^level)` (L0 = 1 WS nodes, last level 1 node);
* height and tint level count = `ceil(log2(MapSize / 16)) + 1` = ladder count − 4, because one
  height/tint page spans `PageSize × UnitScale = 512 × 0.03125 = 16 WS`.

The height/tint page grid is `GridWidth / (PageSize · 2^L)` and matches the `Flags` width/height at
every level (e.g. 128 WS: 8×8, 4×4, 2×2, 1×1).

### 4.2 Mesh pages: L0 and L1 are placeholders, L2 onward carries geometry

Page census over **all 145** islands (33,802 `.tmc` in the index):

| level | pages | of which exactly 65,736 B | share |
|---|---:|---:|---:|
| L0 | 24,556 | 24,556 | **100 %** |
| L1 | 6,139 | 6,139 | **100 %** |
| L2 | 1,737 | 0 | 0 % |
| L3 | 523 | 0 | 0 % |
| L4 | 187 | 0 | 0 % |
| L5 | 145 | 0 | 0 % |
| L6 | 145 | 0 | 0 % |
| L7 | 144 | 0 | 0 % |
| L8 | 121 | 0 | 0 % |
| L9 | 91 | 0 | 0 % |
| L10 | 14 | 0 | 0 % |

That is exactly the 1800 pattern the project already knows: `MinMeshLevel = 2`, so L0/L1 pages are
uniform placeholders and the first real geometry is L2.

Structural proof (not size alone). A `.tmc` is a FileDB v3 document with `Meshes/width`,
`Meshes/height` and `Meshes/map` holding 1,024 chunk nodes, each with `Vertices`, `Indices`,
`UsedMaterialBits` attributes and a `GroundObjects` child. Decoded pages:

| page | island (world) | chunk nodes | chunks with non-empty `Vertices` | vertices B | indices B |
|---|---|---:|---:|---:|---:|
| `meshes/0/0x1.tmc` | celtic_island_deco_08 (64) | 1,024 | **0** | 0 | 0 |
| `meshes/0/6x3.tmc` | celtic_island_medium_01 (256) | 1,024 | **0** | 0 | 0 |
| `meshes/0/14x9.tmc` | celtic_island_campaign_player_02 (512) | 1,024 | **0** | 0 | 0 |
| `meshes/0/1x19.tmc` | egypt_island_quadrant_01_x0_y0 (960) | 1,024 | **0** | 0 | 0 |
| `meshes/0/2x3.tmc` | celtic_island_campaign_deco_01 (128) | 1,024 | **0** | 0 | 0 |
| `meshes/2/0x0.tmc` | celtic_island_campaign_deco_01 (128) | 1,024 | 708 | 507,280 | 308,712 |
| `meshes/2/0x2.tmc` | celtic_island_3rdparty_pirate_01 (320) | 1,024 | 148 | 113,952 | 69,336 |
| `meshes/2/0x4.tmc` | egypt_island_quadrant_01_x0_y0 (960) | 1,024 | 1,024 | 717,200 | 436,230 |

Five L0 pages from five different world sizes: 0 of 1,024 chunks filled. Three L2 pages: 148–1,024
filled. Sample: 8 `.tmc` of 33,802.

The mesh page count per level is the same grid rule as 1800: `ceil(LevelSize / NodesPerMeshCluster)²`
— **145/145** islands at L2 (e.g. 512 WS → L2 = 128 WS nodes → 4×4 = 16 pages).

`.tmc` differs from 1800 in one respect: 117's `GroundObjects` child is empty (no `FileName`, `ID`,
`PositionsXZ`, `RotationsY`, `Coverages` elements), where the 1800 page carries ground-object
batches. Element comparison on one page per game: 1800 5,173 elements / 117 5,125; the five names
above occur only in 1800.

### 4.3 Height pages and tint pages

* `.ctt` (50,576 in the index): `_CTT` magic + `u32` uncompressed size + zlib. The decoded body is a
  FileDB document. Measured: 49,694 B → 375,136 B decoded, header size field equals the decoded
  length. The decoded element/attribute set is **identical** to an 1800 height page (27 elements
  each, 0 differences; XML 1,142,072 vs 1,142,090 chars for the two compared pages).
* tint `.dds` (85,075 under `tintmaps/`): **every** page at **every** level is exactly 131,200 B =
  128-byte header + 512×512 DXT1 (`fourcc DXT1`, `height 512`, `width 512`, `mipCount 1`). So unlike
  the mesh pages, tint pages carry data at all levels.
* Height pages per level (all 145): L0 28,294, L1 14,976, L2 4,924, L3 1,736, L4 499, L5 133,
  L6 14. A page exists only where the level's `Flags` bit is set; on the 35 sampled islands the
  scene loader reports index page count == declared page count on 34/35 (§6.3).

---

## 5. `.a7me`, `.a7t`, `.a7te`, `.a7tinfo`

| extension | n (117) | what it is | magic / first bytes | version field | in Anno 1800 |
|---|---:|---|---|---|---|
| `.a7me` | 89 | island editor map | `3C 41 6E 6E 6F 45 64 69 74 6F 72 4C 65 76 65 6C 3E` = `<AnnoEditorLevel>` | `<FileVersion>4</FileVersion>` on 89/89 | yes, 258 files; 1 decoded: `FileVersion 3` |
| `.a7te` | 50 | template editor map | same text | `4` on 50/50 | yes, 93 files; 1 decoded: `FileVersion 3` |
| `.a7tinfo` | 51 | session-template description | FileDB v3 (`00 00 00 00 02 00 00 00 …`) | no version field; `MapTemplate` `Size` 2048² (34), 2560² (1), 2688² (16) | yes, 93 files; 1 decoded: **FileDB v1** |
| `.a7t` | 51 | session-template bundle | `Resource File V2.2` | one member `gamedata.data` (FileDB v3) | yes, 279 files; 1 decoded: FileDB v1 member |

* `.a7me`/`.a7te` are the same pseudo-XML dialect in both games; only `FileVersion` moved 3 → 4.
  The 1800 reader already reads them (`EditorLevelFile`), and it read every sampled 117 island's
  `.a7me`: `FileVersion 4  Dimensions 128x128 WS = rd3d GridWidth*UnitScale 128x128  ChunkSize 64 WS
  chunks 2x2` (one line per island in the scene run, 35/35).
* `.a7tinfo` is the same document shape as 1800 (`MapTemplate` with `Size`, `PlayableArea`,
  `ElementCount`, `TemplateElement/Element/Config…`), FileDB v3 instead of v1. 117 adds
  `EnlargementOffset`, `IslandShift`, `InitialPlayableArea`, `TypePerConstructionArea`. All 51 parse
  with the project's `FileDbDocument.Read` (1800 profile).
* `.a7t` is a bundle exactly like `.a7m` but with one member. Decoded one 117 template session
  (70,291,280 B, FileDB v3, root `GameSessionManager`) and the 1800 counterpart (47,468,253 B,
  FileDB v1, same root). Sample: 1 + 1.

1800 ships the whole family too — `.a7m` 860, `.a7minfo` 301, `.a7me` 258, `.a7t` 279, `.a7te` 93,
`.a7tinfo` 93 — so 117 did not introduce these extensions; it changed their FileDB versions.

---

## 6. Can the existing Anno 1800 reader read a 117 island?

Three layers, three different answers.

### 6.1 Install / index level — **no, and it fails before any island field**

`RdaConsole gameindex "<Anno 117>"`:

```
error: '…\maindata\file_h.db' has no 'ResidentBufferIndex' attribute in its dictionary.
```

`GameFileDatabase.Open` refuses `file_h.db` (FileDB v3, 8 attributes, flat `ArchiveMap > FileMap`;
`02-INDEX.md`). There is also no `Anno117` row in `GameProfiles.All` — only `Anno1800`
(`GameProfiles.cs:41`). So the *first* break is the index schema, not an island field: no island is
ever resolved, and no `.a7minfo` is read. This matches the state recorded in the README.

### 6.2 Document level — **yes**, with the same `FileDbDocument.Read`

The 1800 profile accepts FileDB versions 1, 2 and 3 (`GameFileDbFormat.AcceptedVersions`), and
every 117 island document is v3. Measured with the project's own reader (1800 profile, 1800 schema
set):

| document | result |
|---|---|
| 145 `.a7minfo` via `IslandCatalog.Read` | **145 entries, 0 unreadable, 0 without container**; `MapSize` 64…960, `ActiveMapGrid` = MapSize/8, `EditorFile` version 4, `MapSource` decoded |
| `.a7minfo` → XML (`RdaConsole filedb`) | 1,965 chars, all fields named as in 1800 |
| `rd3d.data` (145) | parse byte-exact; header fields as §3.2 |
| `gamedata.data` (35) | parse; `GlobalAmbientName`/`VegetationPropSetName`/`WorldSize` present |
| `.a7tinfo` (51) | parse; `MapTemplate` as in 1800 |
| `.tmc`, `.ctt` | decode with `FileDbIslandCodec` (`RdaConsole filedb`), 1 + 1 sampled |

### 6.3 Scene level — **yes**, 35/35 islands

`IslandSceneLoader.Load(GameProfiles.Anno1800, source, islandPath)` over the 117 index dump
(`IslProbe scene`), sample: **35 islands covering all 13 world sizes and all 10 pools**:

* `SCENE OK` on **35/35**, exit 0, no exception.
* `GridWidth × UnitScale == MapSize` (the `.a7minfo` value) on **35/35**.
* material set resolved from the island's own `Terrain/MaterialSetFileName` on **35/35**
  (9 different sets, 23–32 materials each).
* height/mesh/tint page sets: declared ⊆ index on **35/35** for all three. Height is equal on 34/35
  (`roman_dlc01_island_continental_01`: 1,765 indexed pages, 1,737 declared); tint is equal on
  35/35; mesh is equal on 6/35 and lower on 29/35 (by 1…413 pages) — the index holds a `.tmc` for
  every page slot, while `HasMeshArray` marks only the slots that carry a mesh (§4.2).
* props: `PropGrid/FileNames` and the per-instance arrays parse (306…102,276 instances), but see
  §6.4.

### 6.4 What *does* fail on a 117 island, in order

1. **`Terrain/TintMapWidth` and `Terrain/TintMapHeight` are absent** from every 117 `rd3d.data`
   (§3.2). This is the first *field* the 1800 reader asks for and does not find. It is not fatal:
   the two are nullable in `IslandSceneHeader`, the reader leaves them `NOT FOUND`, and no render
   path consumes them (`IslandGeometryAudit` reports them only). The scene summary prints
   `tintMap x` on 35/35.
2. **Every prop descriptor fails to decode.** 117's `PropGrid/FileNames` names **`.cfg`** files;
   1800's names `.prp` (70 of 71) and `.brp` (1). `IslandSceneLoader.ReadPropResources` treats
   `.prp` as text and everything else as FileDB, so a 117 `.cfg` is fed to `FileDbDocument.Read` and
   rejected (`fin de fichier invalide` — it is plain `<Config><ConfigType>MAIN</ConfigType>` text,
   5,769 B sampled). Result: **unresolved prop descriptors == prop file count on 35/35 islands**
   (e.g. 4/4, 65/65, 134/134). The instances and their transforms are read; only the descriptor
   (mesh + textures) is lost.
3. **Ambient file path.** The 1800 path table looks under
   `data/config/engine/ambientsettings/local/<name>.xml`. 117 ships **0** files under that prefix
   and 101 documents directly in `data/base/config/engine/ambientsettings/`. Three of the four
   `GlobalAmbientName` values in the sample resolve at the 117 path (`amb_roman_01`,
   `amb_celtic_01`, `amb_egypt_01`); the fourth (`pbr_wetlands_rain_light_cold_02`, 2 islands) has
   **no file anywhere in the index**.
4. **Prop-set path.** 1800 uses `data/config/engine/prop_sets/prop_sets.xml`; 117 ships
   `data/base/config/engine/prop_sets.xml` (one file). The vegetation prop set therefore resolves to
   `NOT FOUND` through the 1800 path table.
5. **`.tmc` ground objects are empty in 117** (§4.2) — not a failure, a content change.

None of 1–5 is a crash. The reader loads the island, its terrain header, its material set and all
page sets; what it loses is props (descriptor), ambient and vegetation.

### 6.5 What was **not** run

No frame was rendered and no DX12 device was created. The viewer's own geometry/height decoders
(`TerrainBuilder`, `HeightPageTerrain`) were not executed; only the *documents* they consume were
decoded. A claim that a 117 island renders correctly in the 1800 viewer is therefore **not** made
here.

---

## 7. What is not established

| question | status |
|---|---|
| why 117 uses FileDB v3 for every island document while 1800 mixes v1/v2/v3 | UNKNOWN — could be an export-tool change; no 117 reader decompiled |
| the 16-byte FileDB footer variant (`-2`) in 30 of 301 1800 `.a7minfo` | layout not proven (out of scope; `FileDbDocument` accepts it) |
| what `.cfg` is as a *prop* descriptor | the bytes are the same pseudo-XML dialect as 1800 `.cfg`; whether 117 renamed `.prp`→`.cfg` with the same element names was not compared field by field |
| why 56 egypt islands ship no `.a7me` but still name one | UNKNOWN (dangling `SourceMap`); the 1800 docs say the retail exe does not read `.a7me` |
| whether the 117 engine reads `.a7minfo`/`rd3d.data` through the same `SerializeBinary` path | UNKNOWN — `Anno117.exe` was not decompiled in this pass |
| the bit meaning inside `HasMeshArray` (one bit per node; 69 % of L0 nodes set on one 128 WS island) | the *length* rule is proven (145/145, 1,385 bitmaps); the semantics are INFERRED from the 1800 use |
| `ActiveMapGrid/bits` semantics | same: length rule proven 145/145, meaning INFERRED |
| whether all 51 `.a7t` sessions decode | 1 of 51 decoded (117) + 1 of 279 (1800) |
| the 28-file difference between this walk's 50,576 `.ctt` and `FORMAT-SURVEY.md`'s 50,548 | totals agree exactly (452,477 records, 173,867,010,399 B), so it is an extension-classification artifact in the earlier pass, not a missing file — INFERRED |
| `ifo_checksum.db` | unchanged, still UNKNOWN (`FORMAT-SURVEY.md` §7) |

---

## 8. Evidence index

Scratch, `%TEMP%\opencode\anno117\islands\`:

| artifact | what it holds |
|---|---|
| `index.tsv` | all 452,477 live records: path, uncompressed bytes, flags, archive, compressed bytes |
| `a7minfo/`, `a7minfo.csv` | 145 extracted `.a7minfo` + every field, tag set and attribute set |
| `rd3d_all/`, `rd3d_header_all.csv` | 145 extracted `rd3d.data` + header, LOD ladder, page-grid fields, dictionaries |
| `members/`, `page_census.csv` | 35 `rd3d`+`gamedata` and the per-island, per-level page census |
| `pages/`, `pages2/` | the 9 decoded page files |
| `ext_all/` | all 89 `.a7me`, 50 `.a7te`, 51 `.a7tinfo` |
| `scene_sweep.csv`, `scenes/` | the 35-island `IslandSceneLoader` run, one log per island |
| `rd3d1800/`, `gd1800/`, `ext1800/`, `a7minfo1800/`, `xml1800*`, `xml117*`, `desc*.txt` | the 1800 counterparts and the schema-free field dumps |
| `probe/` | `IslProbe` (scratch C#): `batch`, `members`, `list`, `describe`, `describe-file`, `catalog`, `scene` |
| `walk_index.py`, `parse_filedb.py`, `parse_a7minfo.py`, `islands_table.py`, `page_census.py`, `rd3d_header.py`, `build_csv.py`, `compare_desc.py`, `tables.py` | the scripts that produced every table above |

Every value in `islands-117.csv` comes from `index.tsv` (path, bytes, flags, archive) plus the
document that owns it (`.a7minfo` MapSize/editor version, `rd3d.data` Version/levels/grid,
`gamedata.data` FileVersion/blocks, `.a7tinfo` template size). A value that was not measured is
empty and the `notes` column says why.
