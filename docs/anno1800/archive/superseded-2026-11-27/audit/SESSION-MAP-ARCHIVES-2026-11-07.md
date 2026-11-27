# `.a7t` / `.a7te` / `.a7tinfo` — what they are, and why they are not island gaps

Game: 1800        Topic: audit
Status: superseded
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

> **Superseded 2026-11-07.** The regex and reader table quoted below are historical. The current audit
> derives island folders from the shipped `.a7minfo` (`IslandFileAudit.IslandOwner`), classifies
> `.a7t`/`.a7te`/`.a7tinfo` as `NOT RENDER` with reasons, and reports 258 folders / 301 islands / 0
> unread island families. See `ARCHIVE-SCAN-2026-11-07.md`.

Evidence for the three families `SequenceCore --island-files` reports as unread
(`docs/anno1800/audit/ISLAND-FILES-2026-11-07.csv`, 81 folders). Every statement below is from the shipped
bytes, read with `SequenceCore --extract` / `--archive` / `--doc-tree` / `--doc-attrs` against
`<game>\maindata`. No viewer file was modified.

## Verdict

These three are **map (session-world) artifacts, not island artifacts**.

- Not one `.a7t`, `.a7te` or `.a7tinfo` exists in any `sessions/islands/` folder. All 92 of each
  live under `sessions/**maps**/`; the 93rd set is the `_benchmark/template` fixture
  (`benchmark_session.a7t` / `.a7te` / `.a7tinfo`).
- The 81 folders the audit flags are folders whose path happens to be
  `sessions/maps/pool/<x>/<y>` — the audit's island regex treats `maps/pool` and `islands/pool`
  identically, so map folders are being counted as islands.
- A `.a7t` carries a whole-world gameplay state (terrain height field, water/river bitmaps, area-ID
  grid, spawn slots) and **no render geometry**: 92/92 have exactly one `gamedata.data` member and
  **zero** `rd3d.data` members. An island's `.a7m` is the opposite: `gamedata.data` **and**
  `rd3d.data`.
- Rendering a single island from `sessions/islands/pool/...` reads only that folder. Nothing in it
  points at a `.a7t`, and the map's `gamedata.data` names no island.

**Recommendation: classify all three as session-level in the audit, not island-level.** Detail and
the exact change in §7.

## 1. The three formats, from the bytes

| file | container | member(s) | root document |
|---|---|---|---|
| `.a7t` | **RDA V2.2 archive** (`"Resource File V2.2"` at offset 0, 792-byte header) | one entry `gamedata.data`, zlib-compressed | FileDB V2, root `GameSessionManager` |
| `.a7te` | **not a container** — plain XML text, CRLF, UTF-8 | — | `<AnnoEditorLevel>` |
| `.a7tinfo` | **not a container** — FileDB V2 document | — | `MapTemplate` |

Sample, `data/sessions/maps/pool/moderate/moderate_ll_01/`:

```
moderate_ll_01.a7t       209,537 B
  --archive → 47,467,930  stored 208,669  Compressed  off 792  gamedata.data
moderate_ll_01.a7te       29,182 B
moderate_ll_01.a7tinfo     1,300 B
```

`SequenceCore --archive` rejects the other two with
`InvalidDataException: ... n'est pas une archive RDA V2.2` — they are not archives.

### 1.1 `.a7t` — RDA V2.2, one member

Confirmed on all 92 shipped `.a7t` (`--find` for `|gamedata.data` under `maps/`):

```
.a7t          92
|gamedata.data 92
|rd3d.data      0
```

The compression ratio is real, not a misread `usize`: extracting the member gives a
47,467,930-byte file that decodes as FileDB V2. The ratio is high because most of the member is
the world-scale arrays (`HeightMap` 33,570,818 B, `AreaIDs`, `Water`/`RiverGrid` bitmaps), which
compress to almost nothing — consistent with the content, not assumed from it.

### 1.2 `.a7te` — XML editor level

```
<AnnoEditorLevel>
  <FileVersion>3</FileVersion>
  <Dimensions><X>2048</X><Z>2048</Z></Dimensions>
  <ChunkSize><X>64</X><Z>64</Z></ChunkSize>
  <Chunks>
    <Column><Chunk>0x0</Chunk> ... </Column>
    ...
```

A chunk-residency list: which 64×64 chunks of the world are populated. 32×32 chunk IDs for a
2048 world; `moderate_c_01.a7te` has `<X>1920</X><Z>1920</Z>` and is 25,692 B.

This is the **map counterpart of the island's `.a7me`**, which is byte-for-byte the same schema:

```
island moderate_l_01.a7me, 1,330 B, offset 0:
3C 41 6E 6E 6F 45 64 69 74 6F 72 4C 65 76 65 6C   <AnnoEditorLevel
...  <Dimensions><X>384</X> ...
```

### 1.3 `.a7tinfo` — FileDB V2, root `MapTemplate`

Not a session archive and not an island record: a **placement template**. Two shapes ship, and the
`Element` attribute set tells them apart (§4).

## 2. The island/map pairing, proven by three agreeing files

For one artifact, three independent documents agree on the world size:

| | island `moderate_l_01` | map `moderate_ll_01` | map `moderate_c_01` |
|---|---|---|---|
| render container | `.a7m` 3,222,729 B — `gamedata.data` 1,852,314 + **`rd3d.data` 11,038,181** | `.a7t` 209,537 B — `gamedata.data` only, **no `rd3d.data`** | `.a7t` — `gamedata.data` only |
| editor level | `.a7me` `<AnnoEditorLevel>` Dimensions **384** | `.a7te` Dimensions **2048** | `.a7te` Dimensions **1920** |
| info doc | `.a7minfo` root `MapSource` | `.a7tinfo` root `MapTemplate` | `.a7tinfo` root `MapTemplate` |
| world size in `gamedata.data` | `TerrainManager/WorldSize` = **384** | **2048** | — |
| `.a7tinfo` `MapTemplate/Size` | — | **2048** | **1920** |

`WorldSize` is two little-endian `u32`. `8796093024256 = 2048<<32 | 2048`;
`1649267442048 = 384<<32 | 384`.

So the naming is exact and symmetric: **`X.a7t` + `X.a7te` + `X.a7tinfo`** is the map triple;
**`Y.a7m` + `Y.a7me` + `Y.a7minfo`** is the island triple.

## 3. Does the map carry island content? No — the decisive comparison

Same document root on both sides (`GameSessionManager`, same manager skeleton), so the extension is
not what decides it. The content is.

`data/sessions/maps/pool/moderate/moderate_ll_01/moderate_ll_01.a7t|gamedata.data`
vs
`data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m|gamedata.data`

| | map | island |
|---|---|---|
| size | 47,467,930 B | 1,852,314 B |
| nodes | **146** | **8,449** |
| `TerrainManager/WorldSize` | 2048 × 2048 | 384 × 384 |
| `TerrainManager/HeightMap` | 33,570,818 B | 1,182,722 B |
| `WorldManager` nodes | 12 | 1,044 |
| `SessionSoundManager` nodes | 3 | 7,219 |
| `IslandManager` | **0 attributes, 0 children** | **0 attributes, 0 children** |
| ASCII strings | 80 — all manager/schema names | 147 — incl. `GameObjects`, `Building`, `BezierPath`, `SoundEmitter`, `HerdAreas` |
| UTF-16 strings | **1**: `Moderate_01_day_night` (the `GlobalAmbientName`) | 482 (mostly height/tint binary, one real: `Moderate_01`) |

The map's node budget is one blob per world-scale array — `HeightMap` (33.5 MB), `AreaIDs`, `Water`,
`RiverGrid`, `StreetMap/StreetID` — not objects:

```
GameSessionManager/HeightMap                  HeightMap(33570818)
GameSessionManager/WorldManager/Water         x(4), y(4), bits(524288)
GameSessionManager/WorldManager/RiverGrid     x(4), y(4), bits(524288)
GameSessionManager/AreaIDs                    x(4), y(4), val(8388608)
GameSessionManager/SpawnAreaPoints            48 × unnamed 1-byte slot id (12, 10, 9, 14 …)
```

The largest map in the population shows the same thing. `colony01_l_01_dlc12enlarged.a7t`
(53,993,312 B member, 22,069 nodes) is **21,906 `AreaIDs` nodes** plus the same empty manager
skeleton — 97 ASCII strings, every one a schema name.

**No island is named.** The map's `gamedata.data` contains exactly one UTF-16 string, the ambient
graph name. There is no `.a7m` substring, no `sessions/islands` path, no island label, and
`IslandManager` is empty. The island placement lives in `.a7tinfo` (§4), not here.

## 4. `.a7tinfo` has three `Element` shapes, and only one names islands

Across 93 shipped `.a7tinfo` (`SequenceCore --sessions`, 176 island elements, **176 resolved,
0 missing**):

| shape | `Element` attributes | who ships it | island paths |
|---|---|---|---|
| **A** | `Position(8)`, `MapFilePath(128…146)` UTF-16, `Rotation90(1)`, `IslandLabel`, `FertilityGuids`, `RandomizeFertilities(1)`; plus `MineSlotMapping`, `RandomIslandConfig/value/{Type,Difficulty}` | campaign, scenario, DLC01/03/06/10/11/12, `_benchmark` | **yes** |
| **B** | `Position(8)`, `Size(2)`; plus `Difficulty`, `Config/Type[id(2)]`, `Config/Difficulty` | the whole `maps/pool/moderate/*` and `maps/pool/colony01/*` random-map generator | **none** |
| **C** | `Position(8)`, `Locked(1)`, `Size(2)` | mixed into the `_dlc12enlarged` pool templates | none |

- **26 templates are shape A**, **67 are shape B** (`maps/pool`, zero `MapFilePath`).
- Of the **81 folders the audit flags**, **67** have a shape-B template (no island path at all) and
  **14** have a shape-A template (exactly one `.a7m` path, e.g.
  `colony01_l_01_dlc12enlarged.a7tinfo` → `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m`).

Shape A is therefore the **session → island link, by path, not GUID**:

```
moderate_c_01.a7tinfo  Element:
  MapFilePath   "data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7m"
  IslandLabel   "continental_island"
  Rotation90    1
  FertilityGuids 4 × u32
```

But that link is not needed to render an island: `IslandCatalog` already enumerates **every**
`.a7minfo` in the index directly and takes the sibling `.a7m` of the same stem. The template is a
*session*'s island selection, not an island's own record.

## 5. What the island's own `.a7minfo` says

`MapSource/SourceMap` names the island's **own `.a7me`**, not a map:

```
moderate_l_01.a7minfo  MapSource/SourceMap
  "data\sessions\islands\pool\moderate\moderate_l_01\moderate_l_01.a7me"
```

So there is no island → map dependency to satisfy either. The chain is:

```
map triple (a7t/a7te/a7tinfo) --(a7tinfo MapFilePath, session templates only)--> island .a7m
island .a7minfo --(SourceMap)--> island's own .a7me
```

Neither direction requires reading `.a7t` to draw one island.

## 6. `.a7tinfo` vs `.a7minfo` field lists — different schemas

Not the same schema, not the same root, not the same purpose.

### `.a7tinfo` — root `MapTemplate` (1,300 B pool / 8,412 B session sample)

```
MapTemplate                                  [Size(8), PlayableArea(16), ElementCount(4)]
MapTemplate/RandomlyPlacedThirdParties       (present, empty in every sample)
MapTemplate/TemplateElement                  [ElementType(4)]
MapTemplate/TemplateElement/Element          shape A / B / C above
MapTemplate/TemplateElement/Element/MineSlotMapping        [None(8), None(4) …]
MapTemplate/TemplateElement/Element/RandomIslandConfig/value/Type      [id(2)]
MapTemplate/TemplateElement/Element/RandomIslandConfig/value/Difficulty[id(2)]
MapTemplate/TemplateElement/Element/Difficulty             (leaf)
MapTemplate/TemplateElement/Element/Config/Type            [id(2)]
MapTemplate/TemplateElement/Element/Config/Difficulty      (leaf)
```

### `.a7minfo` — roots `MapSource`, `Version`, `ObjectMetaInfo`, `ActiveMapGrid` (3,171 B / 6,248 B)

```
MapSource                                    [SourceMap(len)]        UTF-16 path to the .a7me
Version/VersionList/None                     [FileTypeName(7..15), FileVersion(4)]
ObjectMetaInfo/SlotObjects/None              [value(id)]
ObjectMetaInfo/SlotObjects/None/None         [ObjectId(8), ObjectGuid(4), Position(12)]
ActiveMapGrid                                [x(4), y(4), bits(n)]
```

Shared: nothing but the FileDB V2 container. `MapTemplate` never appears in `.a7minfo`, and
`MapSource` / `ObjectMetaInfo` / `ActiveMapGrid` never appear in `.a7tinfo`.

`MapSize` is declared in the `.a7minfo` name table but the element is **absent** in all four sampled
islands (`moderate_l_01`, `moderate_s_01`, `colony01_l_01`, `colony01_c_01`); the `.a7minfo` grid is
`ActiveMapGrid`. Flagged as an observation only — the viewer's `IslandCatalog` returns 0 for it, and
world size is taken from the island's `gamedata.data` anyway. Not changed here (viewer is read-only
for this task).

## 7. Recommendation

**Do not read these three for island rendering. Classify them session-level in the audit.**

The gap is an attribution bug in `IslandFileAudit`, not a missing reader. Two things combine.

**1. The folder regex counts maps as islands.** Unchanged as of this writing:

```csharp
@"^(?<folder>.*?/(?:pool/[^/]+|_benchmark)/[^/]+)/"
```

It matches `sessions/maps/pool/<x>/<y>` exactly as it matches `sessions/islands/pool/<x>/<y>`, so 81
map folders enter the island population with three unread families each.

**2. `null` in the reader table means NOT READ, not "out of scope".** The table already carries the
right intent —

```csharp
[".a7t"]     = null,   // session archive; session-level, not island
[".a7te"]    = null,
[".a7tinfo"] = null,
```

— but the accounting reads `null` as a gap:

```csharp
int unreadIslands = byIsland.Count(p => p.Value.Keys.Any(k =>
    !Readers.TryGetValue(k, out string? r) || r == null));
```

Smallest correct change, in `src/IslandEditor.Sequence/IslandFileAudit.cs` (my project, **not
applied** — the mission asked for a recommendation, and this file was being edited concurrently by
another agent):

- guard the `IslandFolder` match so an entry under `/sessions/maps/` is classified **session-level**
  and kept out of `byIsland` (report it in its own counter, or drop it);
- then `.a7t`, `.a7te`, `.a7tinfo` leave `unread_families` entirely, and the CSV's island set is
  `sessions/islands/**` only.

If a "session-level, not a gap" state is preferred over removing them from the table, add a third
state (`null` = not read **and in scope**, `SessionLevel` = deliberately not read) so the comment and
the accounting agree. Either way the trio stops being reported as an island gap.

A `.a7t`-aware reader is *not* required. If map rendering is ever wanted, the work is a new
capability (`GameSessionManager` world terrain + `.a7te` chunk residency), not an island gap, and
it would still lack `rd3d.data` — maps ship no meshes or textures.

## 8. Population and coverage

- `--find "/maps/"` on `<game>\maindata`: **92** `.a7t`, **92** `.a7te`, **92** `.a7tinfo`,
  **92** `|gamedata.data`, **0** `|rd3d.data`.
- `--sessions` over the whole install: **93** `.a7tinfo` (the 93rd is
  `data/sessions/_benchmark/template/benchmark_session.a7tinfo`), **176** island elements, **176**
  resolved `.a7m`, **0** missing, **0** malformed, **0** unreadable.
- 81 of the 93 are the folders the audit flags (67 shape B, 14 shape A).
- Map `gamedata.data` decoded for: `moderate_ll_01` (146 nodes), `moderate_ss_01` (144),
  `colony01_l_01_dlc12enlarged` (22,069). Island `gamedata.data` decoded for `moderate_l_01` (8,449).

## 9. Undecoded / limits

- `.a7te` is fully read as XML; I did not verify that every listed chunk ID is inside
  `Dimensions/ChunkSize` for all 92 files — only that the three sampled files are consistent
  (2048/64 and 1920/64).
- `MapTemplate/PlayableArea(16)` is 4 floats; I did not establish whether it is
  `(minX, minZ, maxX, maxZ)` or `(minX, minZ, sizeX, sizeZ)`. No reader needs it here.
- `FertilityGuids` is a `u32` array of unknown semantics (GUIDs per the field name, not resolved to
  a table).
- `ObjectMetaInfo/SlotObjects/None/value[id(2)]` is a slot-type id; the id → name table was not
  looked up.
- `ActiveMapGrid/bits` length does not equal `ceil(x*y/8)` on the sample
  (`moderate_l_01`: x=y=48, bits=384 B = 3,072 bits vs 2,304 cells). Either the grid is not
  `x*y` bits or there is padding. Not resolved; no reader depends on it.
