# Anno 117 — the configuration tree

Game: 117        Topic: settings
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
What the engine's configuration archives actually contain, measured from the shipped bytes. Every
number below names the file and the field, offset or element it came from; anything not measured is
marked `INFERRED`, and anything absent states the scan that established it.

Install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`, measured 2026-11-07.
Comparison install: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` (same machine).

Read-only throughout: every game file is opened `rb`/`FileAccess.Read`. Nothing under either install
was written, moved or renamed. Scratch is `%TEMP%\opencode\anno117\config\`.

## 0. Method, and what was and was not used

| step | how | validation |
|---|---|---|
| archive census | block walk of the five `.rda` (792-byte header, u64 first-block offset at `+0x310`, 32-byte descriptor, 560-byte entry — the layout `src/IslandEditor.Formats/Archive/RdaDirectory.cs` implements and [FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §2 proves for 117) | all five entry counts and byte sums reproduce `RdaConsole info` **exactly** (5/5) |
| path lists | the same walk emits every live path with its uncompressed size | 49,303 paths, **0** collisions across the five archives |
| index cross-check | `python -I tools\FileDbDiff\filedb_path_lookup.py --profile 117 --grep …` (full 452,477-record walk of `file_h.db`) | agrees with the archive walk on every `data/base/config` path, **once tombstones are excluded** (see §1.1) |
| extraction | `RdaConsole extract <game> <path> <dir>` | every extracted size equals the census size |
| XML structure | `xml.etree.ElementTree.iterparse` (both games' export documents are well-formed) and a comment-stripping tag scanner for the `</>` dialect, which is not XML | element multisets recomputed two ways; both agree |

`RdaConsole survey` was **not** used: `tools/projects/RdaConsole/FileInspector.cs` (`SurveyCommand`) groups by
extension and decodes a sample per extension — it emits `extension,files,checked,decoded,kinds,…`,
not paths. Path enumeration had to come from the directory entries.

## 1. The five archives

`RdaConsole info` and the block walk, 5/5 agreement:

| archive | file bytes | blocks | entries | uncompressed bytes | tombstones |
|---|---:|---:|---:|---:|---:|
| `config.rda` | 170,847,848 | 1 | 194 | 170,717,991 | 0 |
| `shared_configs.rda` | 5,332,969,344 | 4 | 46,110 | 5,261,000,591 | 0 |
| `script.rda` | 23,694,848 | 6 | 2,535 | 22,107,550 | 0 |
| `infotips.rda` | 2,396,104 | 1 | 1 | 2,394,704 | 0 |
| `file_browse_patterns.rda` | 10,623,840 | 1 | 463 | 10,363,736 | 0 |
| **total** | **5,540,531,984** | **13** | **49,303** | **5,466,584,572** | **0** |

All five are `"Resource File V2.2"`, all five are stored **uncompressed** — every block descriptor
carries `flags = 0` (neither compressed `1`, nor resident `4`, nor deleted `8`), so `RdaConsole info`
prints the same stored and plain sum for each — and **none carries a single `flags=8` tombstone**; the
23,247 tombstones the container survey counted live in the other 37 archives.

Contents by extension, from the entry names (the whole archive, not a sample):

| archive | extensions |
|---|---|
| `config.rda` | `xml` 134 · `portraitcam` 29 · `pfx` 11 · `ini` 6 · `checksum` 4 · `txt` 3 · `bat` 1 · `dat` 1 · `db` 1 · `md` 1 · `p4ignore` 1 · `portraitcamleft` 1 · `portraitcamright` 1 |
| `shared_configs.rda` | `rdm` 32,725 · `bfg` 6,696 · `cfg` 6,687 · `ifo` 2 |
| `script.rda` | `lua` 2,530 · `a8s` 3 · `clip` 2 |
| `infotips.rda` | `bin` 1 |
| `file_browse_patterns.rda` | `dat` 463 |

Two of those rows contradict what the archive names suggest:

- **`shared_configs.rda` contains no configuration file at all.** 46,110 entries, zero `.xml`, zero
  images; it is the shared *graphics library* (`shared/base/graphics/…` 32,315 files,
  `shared/dlc03/graphics/…` 10,760, `shared/cdlc02/graphics/…` 2,072, `shared/dlc01` 438,
  `shared/cdlc03` 413, `shared/dlc02` 77, `shared/cdlc01` 35 — seven roots, no other). Every
  `data/base/config/...` file in 117 comes from `config.rda` alone.
- **`infotips.rda` and `file_browse_patterns.rda` hold FileDB documents, not XML** — see §9.

### 1.1 The index also lists a deleted config path

`file_h.db` has 195 records containing `data/base/config`; `config.rda` has 194 files; the difference
is exactly one record:

```
path                data/base/config/engine/posteffects/snowdrift.pfx
ArchiveFileIndex    33
Flags               8
deleted             True
```

So the live config population is 194, and the extra index record is a tombstone (`Flags & 8`). Any
count taken from `--grep` on the 117 index includes tombstones: state the flag filter or the number
will be too high. `snowdrift.pfx` is also one of the 1800 post-effects that 117 dropped (§8.3), so the
tombstone and the file set agree.

The same trap exists in the 1800 index: `--grep assets.xml` returns 13 records there, but only 5
`assets.xml` are live and 3 of the 13 are tombstones (§4). Where a 1800 count in this document came
from `--grep`, the `Flags` field was checked; where it came from `RdaConsole list`/`extract`,
tombstones are already excluded, because `RdaFileSystem.Merge` drops `entry.IsDeleted` before the
file system is built (`src/IslandEditor.Formats/Archive/RdaFileSystem.cs:76-84`). A 1800 **absence**
claim is unaffected either way: a tombstone could only add a hit.

## 2. The path tree

[`config-tree.csv`](data/config-tree.csv) — 2,834 rows, columns `prefix,files,bytes,archives`:

- `prefix` — every distinct directory path under `data/`, `shared/`, `filebrowsercache/`, ancestors
  included;
- `files`, `bytes` — **cumulative**: files whose path starts with `prefix + "/"`, and their
  uncompressed sizes, so `data/base/config/export` answers "how big is that directory";
- `archives` — the archives contributing at least one of those files, `;`-joined.

2,541 of the prefixes hold files directly and 1,281 are leaves. No path appears in more than one of
the five archives, so cumulative counts are exact sums, not deduplicated estimates.

The three roots:

| root | files | bytes | archives |
|---|---:|---:|---|
| `data/` | 2,730 | 195,220,245 | config.rda; infotips.rda; script.rda |
| `shared/` | 46,110 | 5,261,000,591 | shared_configs.rda |
| `filebrowsercache/` | 463 | 10,363,736 | file_browse_patterns.rda |

`data/` splits into three unrelated trees:

| prefix | files | bytes | what |
|---|---:|---:|---|
| `data/base/config` | 194 | 170,717,991 | the configuration tree proper (all of `config.rda`) |
| `data/script` | 2,535 | 22,107,550 | Lua: `types/generated/{rdui/gameobjects 1,175, datasets 611, rdgs 470, halo/enums 229}`, `types/*.lua` 12, `types/generated/*.lua` 3, `benchmark` 9, `content/cheats` 9, `version` 8, `modules` 6, `core` 2 |
| `data/infotips` | 1 | 2,394,704 | `export.bin`, a FileDB document (§9) |

### 2.1 The `base` segment is the whole difference from 1800

Every 117 configuration path carries an extra `base` segment:

```
Anno 1800   data/config/export/main/asset/assets.xml
Anno 117    data/base/config/export/assets.xml
```

The `base` segment is not a cosmetic prefix — it is the *provenance* level, and 117 uses it
consistently: `data/base/...`, `data/dlc01/...`, `data/dlc03/...` are siblings (§6.4 shows the
material sets split across exactly those). A 117 path resolver that hardcodes `data/config/` finds
nothing; one that strips `base` from 1800 paths finds the wrong tree.

## 3. The 1800 reader's config paths, and their 117 equivalents

The 1800 reader (`src/IslandEditor.Core/Games/GameProfiles.cs`, `GamePathTable`, root `data/`)
uses the paths in the left column. The right column is what ships in 117 — extracted and read, not
inferred.

| 1800 path | 117 path | status |
|---|---|---|
| `config/export/main/asset/assets.xml` | `data/base/config/export/assets.xml` | **moved** (no `main/asset` level) |
| `config/export/main/asset/templates.xml` | `data/base/config/export/templates.xml` | **moved** |
| `config/export/main/asset/properties.xml` | `data/base/config/export/properties.xml` | **moved** |
| `config/engine` (folder) | `data/base/config/engine` | **moved** |
| `config/engine/material_sets` (folder) | `data/base/graphics/library/environment/material_sets` | **moved out of config** |
| `config/engine/ambientsettings/local` | `data/base/config/engine/ambientsettings` | **merged, `local`/`global` levels removed** |
| `config/engine/ambientsettings/global` | — | **does not exist** |
| `config/engine/enginesettings/default.xml` | `data/base/config/engine/enginesettings/default.xml` | **moved** |
| `config/engine/prop_sets/prop_sets.xml` | `data/base/config/engine/prop_sets.xml` | **moved, `prop_sets/` level removed** |
| `config/game/camera.xml` | `data/base/config/game/camera.xml` | **moved** |

Files that exist in 1800 and **do not exist anywhere in 117**:

| 1800 path | 1800 size | scan that establishes the absence |
|---|---:|---|
| `data/config/engine/underwater/underwater.xml` | 1,788 | `RdaConsole find "*underwater.xml"` over the merged 42-archive file system → 0 entries |
| `data/config/export/main/asset/assetspc.xml` | 243,712,968 | `filedb_path_lookup --profile 117 --grep assets.xml` → 2 hits, both `data/base/config/export/assets.xml(.checksum)` |
| `data/config/export/main/asset/propertiespc.xml` | 614,411 | `--grep propertiespc` → 0 hits |
| `data/config/export/main/asset/templatespc.xml` | 1,300,578 | `--grep templatespc` → 0 hits |
| `data/config/export/main/asset/properties-toolone.xml` | 3,060,022 | `--grep properties-toolone` → 0 hits |
| `data/config/export/main/asset/datasets.xml` | 562,617 | `--grep "export/main"` → 0 hits (117 moves it to `data/base/config/game/datasets.xml`) |
| `data/config/game/meta_background_camera.a6cam` | 6,764 | `find "*.a6cam"` → 0 entries |
| `data/config/game/2052503.sp` | 409 | `find "*.sp"` → 0 entries |
| the four scenario `assets.xml` exports (`data/dlc1{0,1,2}/scenario0{2,3,4}/…` and `data/eoy21/…`) | 892,959–934,474 each | the index has 223 `/scenario/` paths, **all** under `data/ui/2kimages/main/…`, and 0 of them contain `config/`; `--grep assets.xml` returns only the base file |

The blanket statement behind that table: **no 117 path contains `data/config/`** — the full
452,477-record walk of `file_h.db` with `--grep "data/config/"` returns 0, and every one of the 195
`config/`-bearing records sits under `data/base/config` (194 live + the tombstone in §1.1).

Files that exist in 117 and have no 1800 counterpart (measured — 0 hits in the 1800 index for each name):

| 117 path | size |
|---|---:|
| `data/base/config/export/properties-meta.xml` | 2,781,495 |
| `data/base/config/export/audio_generated.xml` | 15,872,361 |
| `data/base/config/engine/globals.xml` | 2,347 |
| `data/base/config/game/engine.ini` | 1,827 |
| `data/base/config/luna/game/engine.ini` | 2,420 |
| `data/base/config/console/**` (9 files) | 349,765 |
| `data/base/config/pc/bloomberg/bloomberg_settings.ini` | 5,835 |

Two entries that look new but are not — they moved and changed size:

| 117 | 1800 |
|---|---|
| `data/base/config/game/datasets.xml` (615,716) | `data/config/export/main/asset/datasets.xml` (562,617) |
| `data/base/config/portraitcam/**` 31 files, 6,760 B | `data/config/portraitcam/**` **84** files |
| `data/base/config/online/{storm,storm_debug}.ini` | `data/config/online/{storm,storm_debug}.ini` |

## 4. `assets.xml`

`data/base/config/export/assets.xml`, 46,440,056 B, in `config.rda`. It is the **only** `assets.xml`
in the whole install (`--grep assets.xml` → 2 records: the file and its `.checksum`). 1800 has 13 such
records — and **3 of them are tombstones**: 5 live `assets.xml` (the main file plus `dlc10/scenario02`,
`dlc11/scenario03`, `dlc12/scenario04` and `eoy21`), their 5 `.checksum` sidecars, and 3 deleted
records (`data/addon01/…`, `data/scenarios/annotrade/…`, `data/scenarios/testscenario/…`, all
`Flags 8`). In 117 every DLC asset is merged into the one live file.

### 4.1 Counts

| measure | 117 | 1800 (main file) |
|---|---:|---:|
| bytes | 46,440,056 | 289,292,488 |
| well-formed XML | **yes** (`iterparse` completes) | yes |
| `<Asset>` open tags | 52,994 | 104,190 |
| `<Asset>` records (direct child of `<Assets>`) | **42,359** | **96,102** |
| records carrying their own `<Template>` | 41,397 | 95,546 |
| distinct record template names | **579** | **645** |
| record `<Values>/<Standard>/<GUID>` present | 42,359 | 96,102 |
| distinct GUIDs | **42,359** (no duplicates) | **96,102** (no duplicates) |
| `<Groups>` / `<Group>` elements | 2,469 / 7,296 | — / 18,077 |
| distinct element names | **10,280** | **9,873** |
| total open tags | 1,425,822 | 3,514,216 |
| lines | 2,126,916 | 5,150,940 |

The record count is not the tag count: 10,635 `<Asset>` elements in 117 (8,088 in 1800) are *nested*
asset references inside `<Values>`. Only the 42,359 direct children of `<Assets>` are records, and
each carries a unique GUID, which is what makes 42,359 a defensible number rather than a guess.

`assets.xml` alone does **not** hold all 117 assets. `export/audio_generated.xml` adds 17,202 more
records (9 templates: `Audio` 16,448, `StateChoice`, `SwitchChoice`, `WwiseBus`, `GameParameter`,
`StateGroup`, `SwitchGroup`, `SoundBank`, `WwiseTrigger`), and the console fragment
`console/console.xml` adds 21. Total across `config.rda`: **59,582** records.

### 4.2 Why 46 MB against 1800's 289 MB

Not a schema change in the document, a **split**. 1800 inlines localisation and audio into
`assets.xml`; 117 moves both out:

| template | 117 `assets.xml` | 1800 `assets.xml` |
|---|---:|---:|
| `Text` | 44 | 26,843 |
| `Audio` | **0** | 22,600 |
| `AudioText` | **0** | 15,464 |

The text lives in `data/base/config/gui/texts_*.xml` (13 files, 97,646,089 B in total) and the audio
assets in `audio_generated.xml`. `English` occurs 2× in 117's `assets.xml` and 78,314× in 1800's;
`German` 6× against 19,706×. Per record the documents are the same size class — 33.7 tags/record in
117, 36.6 in 1800 — so the byte difference is the record count (42,359 vs 96,102) and the absent
localisation blocks, not a denser or sparser format.

### 4.3 The dialect

`assets.xml` is **well-formed XML with no attributes and no XML declaration**:

| property | 117 | 1800 |
|---|---|---|
| UTF-8 BOM | **no** | yes |
| `<?xml version="1.0" encoding="utf-8"?>` | **absent** | present |
| line ending | CRLF (2,126,916) | CRLF (5,150,940) |
| indented lines | **0 of 2,126,917** | 5,150,938 of 5,150,941 (two spaces) |
| attributes in tags | 0 | 0 |
| `<X />` self-closing (space before `/`) | 140,345 | 438,109 |
| `</>` short close | **0** | 0 |
| comments / CDATA | 0 / 0 | 0 / 0 |
| entities | 169 (`&amp;` 139, `&gt;` 30) | 29,655 (`&gt;` 14,883, `&lt;` 14,514, `&amp;` 258) |

So the `</>` "pseudo-XML" dialect is **not** used by `assets.xml` in either game. It is used by the
runtime documents (§6) — `prop_sets.xml` 3,935 `</>`, each ambient file one per element, each
material set one per element, `globals.xml` 98. A 117 parser needs two modes: a real XML parser for
`export/`, `game/`, `enginesettings/`, `console/`, and a `</>`-tolerant scanner for
`engine/prop_sets.xml`, `engine/globals.xml`, `engine/ambientsettings/**`, and the material sets.

Formatting is the one thing a line-oriented reader must not assume: 117's `assets.xml` has **zero**
leading whitespace, so "a record starts at indentation level 5" (an 1800 habit) never matches.

### 4.4 Element-name comparison

Full multisets were extracted from both files (comments stripped; both files have none).

| | count |
|---|---:|
| distinct names, 117 | 10,280 |
| distinct names, 1800 | 9,873 |
| **shared** | **3,154** |
| only in 117 | 7,126 |
| only in 1800 | 6,719 |
| Jaccard | 0.1855 |

That headline number is misleading on its own: the element set is dominated by one-off *content*
field names (notification, quest and balancing fields), so most names occur once or twice. At
frequency thresholds the overlap is stable, not better:

| threshold | 117 names | 1800 names | shared | Jaccard |
|---|---:|---:|---:|---:|
| ≥1 | 10,280 | 9,873 | 3,154 | 0.1855 |
| ≥10 | 2,698 | 2,934 | 954 | 0.2039 |
| ≥100 | 939 | 1,092 | 350 | 0.2082 |
| ≥1,000 | 177 | 260 | 84 | 0.2380 |
| top 100 by frequency | 100 | 100 | 45 | 0.2903 |

The structural spine is shared — `AssetList`, `Groups`, `Group`, `Assets`, `Asset`, `Template`,
`Values`, `Standard`, `GUID`, `Name`, `Item`, `VectorElement`, `InheritedIndex`, `IconFilename`,
`ObjectFilter`, `PreConditionList`, `Notification`, `BaseNotification`, `CharacterNotification`,
`AudioText`, `Condition`, `Amount`, `Profile`, `Text`, `InfoTip` all occur in both.

The measured differences that matter to a reader:

| element | 117 | 1800 | reading |
|---|---:|---:|---|
| `Component` | 22,362 | **0** | 117-only container |
| `QuestComponent` | 20,759 | **0** | 117-only container |
| `Sequence` | 9,478 | 10 | 117 rewrote the sequence model |
| `Output` | 6,687 | 2 | 117-only |
| `OasisId` | 7,932 | 0 | 117-only |
| `Action` | 26,990 | 31,392 | both, different weight |
| `ActionList` | 2,991 | 49,648 | 1800 keeps action lists |
| `LocaText` | **0** | 57,975 | 1800 localisation container |
| `LineID` | **0** | 53,892 | 1800 localisation key |
| `English` | 2 | 78,314 | localisation moved out |
| `DurationMaximum` / `DurationMinimum` | 0 / 0 | 79,442 / 79,381 | 1800-only |
| `WwiseID` / `WwiseStandard` / `AudioLink` | 0 / 0 / 0 | 23,696 / 23,696 / 22,945 | audio moved out |
| `TemplateName` / `Entry` / `Index` / `InheritanceMapV2` | 0 | 20,296 / 20,464 / 20,296 / 16,671 | 1800 inheritance map removed |
| `IsBaseAutoCreateAsset` | 19,884 | 171,558 | both, 0.47 vs 1.78 per record |

`INFERRED`: the `Component`/`QuestComponent`/`Sequence` block replacing `LocaText`/`LineID`/
`InheritanceMapV2` is a schema generation change, not a rename — the counts do not pair up
(22,362 + 20,759 against 57,975 + 53,892) and no 117 element carries the 1800 name. What would settle
it is the 117 exporter's own template list, which is `templates.xml` (§5).

## 5. `templates.xml`, `properties.xml`, and the two new export documents

All four sit in `data/base/config/export/`. Three of them (`templates.xml`, `properties.xml`,
`properties-meta.xml`) carry a UTF-8 BOM and an `<?xml …?>` declaration — the only files in the tree
that do. `audio_generated.xml` has **neither**.

| file | bytes | root | records | distinct record names | distinct element names | open tags |
|---|---:|---|---:|---:|---:|---:|
| `templates.xml` | 903,456 | `<Templates>` | **1,046** `<Template>` under `<Group>` | 1,046 | 2,148 | 18,367 |
| `properties.xml` | 432,889 | `<Properties>` | **90** `<Group>` under `<Groups>` | 84 | 3,441 | 7,921 |
| `properties-meta.xml` | 2,781,495 | `<Properties>` | **90** `<Group>` + **1,057** `<Property>` | 1,057 property names | 3,454 | — |
| `audio_generated.xml` | 15,872,361 | `<Group>` (!) | 17,202 `<Asset>` | 9 templates | 54 | 466,546 |

Against 1800 (`data/config/export/main/asset/`):

| file | 117 | 1800 | note |
|---|---:|---:|---|
| `templates.xml` | 903,456 B, 1,046 records, 2,148 names | 1,446,449 B, 988 records, 2,153 names | 117 has more templates, fewer bytes |
| `properties.xml` | 432,889 B, 90 groups, 3,441 names | 629,867 B, 82 groups, 6,212 names | 117 has more groups, far fewer property names |
| `properties-meta.xml` | 2,781,495 B | **absent** | 0 hits in the 1800 index |
| `audio_generated.xml` | 15,872,361 B | **absent** | 0 hits in the 1800 index |

`templates.xml` element names: 873 shared with 1800, 1,275 only in 117, 1,280 only in 1800 — but
in this file almost every name is a *template type* used exactly once (`ConditionRangeCheckProps`,
`ComponentLocation`, `ObjectFilter`, …), so the set difference is content, not schema. The schema
elements are the shared ones: `Templates`, `Group`, `Name`, `Template`, `Properties`.

`properties.xml` names: 1,675 shared, 1,766 only 117, 4,537 only 1800 — again property type names.
The container schema (`Properties`, `Groups`, `Group`, `Name`, `DefaultContainerValues`) is shared.

`properties-meta.xml` is a **type-metadata** document: the same `Properties/Groups/Group/Property`
skeleton as `properties.xml`, but every `<Property>` carries `<ValueDefinition>` records of
`<DataType>` / `<Name>` / `<Items>` and no default value:

```xml
<Property>
  <Name>AudioTextPool</Name>
  <ValueDefinition>
    <DataType>Vector</DataType>
    <Name>AudioTextList</Name>
    <Items>
      <ValueDefinition><DataType>ScriptId</DataType><Name>AudioText</Name></ValueDefinition>
    </Items>
  </ValueDefinition>
```

`audio_generated.xml` is the odd one: its **root element is `<Group>`**, not `<AssetList>` — the file
is an `AssetList` *fragment* written to disk as a standalone document (its last line is `</Group>`,
and `iterparse` accepts it because it has exactly one root). A reader that requires `<AssetList>` as
the root will reject it; a reader that accepts any root and counts `<Asset>` under `<Assets>` reads
17,202 records. Both files were verified well-formed, not assumed.

The four `.checksum` sidecars are 32 bytes of lowercase hex each and are **not** the md5 of the file
they sit beside (§11, open question 1).

## 6. Engine settings, ambient, camera, material sets, prop sets

### 6.1 Engine settings — `data/base/config/engine/enginesettings/`

| file | 117 bytes | 1800 bytes |
|---|---:|---:|
| `default.xml` | 4,386 | 3,863 |
| `extended.xml` | 4,393 | 3,868 |

Element names: 23 in 117, 20 in 1800, 19 shared. 117 **adds** `LODAreas`, `LODMinDistances`,
`LODBias`, `FadeDistanceMultiplier`; 1800 has `PropFadeDistanceMultiplier`, which 117 does not.
Both files are indented XML (mixed tabs and spaces — 106 of 108 lines indented) with **no** `</>`
and no declaration. Sample, `default.xml`:

```xml
<EngineSettings>
  <ViewDistance>
    <LODAreas>
        <LOD0>0.250000</LOD0> … <LOD4>0.000000</LOD4>
    </LODAreas>
    <LODMinDistances>
        <LOD0>0.000000</LOD0> … <LOD4>20.000000</LOD4>
    </LODMinDistances>
    <QualityLevel0>
      <ViewDistance>450.000000</ViewDistance>
      <ObjectViewDistance>375.000000</ObjectViewDistance>
      <ClusterStartDistance>180.000000</ClusterStartDistance>
      <ClusterViewDistance>400.000000</ClusterViewDistance>
      <LODDistances><LOD0>0.000000</LOD0> … <LOD4>375.000000</LOD4></LODDistances>
    </QualityLevel0>
    … QualityLevel1..4 …
  </ViewDistance>
</EngineSettings>
```

### 6.2 Ambient settings — `data/base/config/engine/ambientsettings/`

101 files, 351,488 B, **flat**: 1800's `local/` (89) and `global/` (27) levels are gone and its
`GlobalAmbientInfo` document type does not exist in 117. Element names: **177** in 117 against
**150** in 1800 — **80 shared, 97 only in 117, 70 only in 1800**.

**This is a schema change, not a rename.** [FORMAT-SURVEY.md](ANNO117-34-FORMAT-SURVEY.md) §2 records that 117
"keeps 1800's … ambient element names", on the evidence of one file (`amb_celtic_01.xml`, read
verbatim). Measured across all 101 files, that holds for the container only:

| element | 117 files using it | 1800 files using it |
|---|---:|---:|
| `AmbientArea` | **101** | **89** |
| `StaticLightDir` | **100** | **0** |
| `SunDirection` | **100** | **0** |
| `MieStrength` | **100** | **0** |
| `AmbientLightFactor` | **97** | **0** |
| `AmbientLightFactorOcean` | 70 | 0 |
| `PhysicalAtmosphere` | 100 | 0 |
| `RayleighStrength` / `RayleighScattering` / `RayleighScaleHeight` | 70 / 70 / 70 | 0 |
| `OzoneStrength` / `MieG` / `MieScaleHeight` | 70 / 70 / 70 | 0 |
| `SunIrradiance` / `SunStrength` / `UseAtmosphere` | 70 / 70 / 99 | 0 |
| `MoonDirection` / `MoonLight` / `MoonSkyStrength` | 100 / 36 / 30 | 0 |
| `LightColor` / `GroundColorAmbient` / `MinSunElevation` / `MaxSunElevation` | 99 / 81 / 100 / 100 | 0 |
| `AmbientGraph` / `DiffuseGraph` / `SunColorGraph` | **0** | 27 / 27 / 26 |
| `HorizonColorGraph` / `ZenithColorGraph` / `Scattering{Intensity,Start,FallOff}Graph` | **0** | 27 / 27 / 27 each |
| `ColorBalance{Highlights,Midtones,Shadows}Graph` | **0** | 6 each |
| `SecondLightColorGraph` / `ThirdLightColorGraph` | **0** | 5 / 5 |
| `GrassTint` / `LeafTint` / `TrunkTint` | **0** | 3 / 3 / 3 |
| `SSAOStrength` / `SSAORadius` / `SSAOFadeout` / `SSAOBlurRadius` | **0** | 7 each |
| `WeatherFogColor` / `WeatherFogDensity` / `WindDirection` / `ViewDepthExponent` | **0** | 36 / 36 / 7 / 1 |
| `GlobalAmbientInfo` (root) | **0** | 27 |
| `AmbientVariance` / `DiffuseVariance` / `LightDirection` / `Time` / `GlobalName` | **1** | 89 each |
| `SpecularCubePath0` / `DiffuseCubePath0` | **1** | 82 each |
| `UndiscoveredColor` + 7 more `Undiscovered*` | 99 | **0** |
| `CloudShadowIntensity` / `CloudShadowIntensityNgt` | 99 | 0 |
| `PuddleColor` / `PuddleAlpha` / `MinWetness` / `MaxTerrain*Glossiness` | 99 | 0 |
| `LightningStrength` / `LightningTimeOfDay` / `AshGlow*` / `UseAsh` | 97 / 97 / 37 / 37 | 0 |

In words: **117 replaced 1800's time-of-day graph system** (`AmbientGraph`, `DiffuseGraph`,
`SunColorGraph`, the colour-balance and scattering graphs, the grass/leaf/trunk tint graphs, SSAO)
**with a physical atmosphere model** (`PhysicalAtmosphere` with Mie/Rayleigh/Ozone coefficients,
`SunDirection`/`MoonDirection`, `AmbientLightFactor`, an `Undiscovered*` block, puddle/glossiness and
lightning/ash parameters). The graph machinery survives in exactly **one** 117 file.

Sample, `amb_roman_01.xml` (4,024 B) — the 117 shape, one element per line, `</>` for every close,
no indentation, **no declaration**:

```
<AmbientArea><Name>amb_roman_01</>
<Info><StaticLightDir>0</>
<UseAtmosphere>1</>
<SunDirection><x>0</><y>-1</><z>0</></>
<LightColor><x>4.197</><y>3.597429</><z>3.197714</></>
<MoonDirection><x>0</><y>-1</><z>0</></>
<MinSunElevation>-0.2</><MaxSunElevation>0.644444</>
<AmbientLightFactor>1</><AmbientLightFactorOcean>1</>
<PhysicalAtmosphere><GroundAlbedo><x>0.439216</><y>0.756863</><z>0.866667</></>
<MieStrength>3e-06</><NearFadeDist>30</><Scale>20</><RayleighStrength>1e-04</>
<OzoneStrength>1e-06</><MieG>0.8</><MieScaleHeight>1200</><RayleighScaleHeight>8000</>
<SunStrength>15</>
</>
<WindStrength>1.111</>
<Water><CoastalWaveFetch>16000</>…<ViewDepth>9</>…</>
<Exposure>0.55</><ToneMappingEnabled>1</><ToneMappingWhite>1.7</>
<LUTTexturePath>data\base\graphics\library\ambient\color_grading\lut_unique\roman_01_hdr.exr</>
<WeatherMap>data\base\graphics\library\ambient\clouds\cloud_unique\roman\roman_01.png</>
<Position><x>0</><y>0</></>
<RadiusInner>50</><RadiusOuter>100</>
</>
```

Two operational details in that sample: texture paths use **backslashes** (`data\base\graphics\…`),
and `TempVignettePath` / `EnvironmentMapPath` are present but **empty** (`<TempVignettePath></>`), so
"empty means not set" must be honoured rather than turned into a default.

Dialect census of all 101 files (markers counted in the bytes, comments stripped):

| shape | files | markers |
|---|---:|---|
| physical (new) | **97** | `StaticLightDir`, `SunDirection`, `PhysicalAtmosphere`, `AmbientLightFactor`, `MieStrength`, `MoonDirection` |
| physical without `AmbientLightFactor` | **3** | same minus `AmbientLightFactor`; these use `<AmbientFactor>` (`pbr_default_day_night_overcast_01.xml`, `campaign_movie_2_shot_01.xml`, `portrait_light_.xml`) |
| legacy (1800 shape) | **1** | `GlobalName`, `Time`, `AmbientVariance`, `DiffuseVariance`, `SpecularCubePath0-2`, `DiffuseCubePath0-2`, `LightDirection`, `Atmosphere` — `bob_sreenshots_back.xml` |

So a 117 ambient reader must handle **two** shapes, and the legacy one is a single leftover file.
All 116 1800 ambient files classify as legacy (89 `AmbientArea`, 27 `GlobalAmbientInfo`).

Only **4 of 101** file names exist in both games: `bob_sreenshots_back.xml`,
`bob_sreenshots_front.xml`, `portrait_light_.xml`, `ui_world_map.xml`. The populations were renamed
with the regions: 117 ships `amb_roman_*`, `amb_celtic_*`, `amb_egypt_*`, `portrait_light_*`,
`ui_world_map*`; 1800 ships `moderate_*`, `colony_0*`, `south_america_*`, `dlc03_*`, `global.xml`.

### 6.3 `globals.xml` — the 1800 `GlobalAmbientInfo` replacement

`data/base/config/engine/globals.xml`, 2,347 B, 67 element names, 98 `</>`, no declaration, no
indentation. 1800 has no file of this name (0 hits in its index). It is a **flat constant list** where
1800's `GlobalAmbientInfo` held graphs:

```
<LightFactor>0.04</>
<NightGlowFactor>0.1</>
<GlowFactor>10</>
<Base Color Overlay Min>20</>          <- element names contain spaces
<Base Color Overlay Max>220</>
<RTGIEndLight>0.3</><NoRTAmbientFactor>0.7</>
<MaxLightRange>6</><LightFalloffEps>0.008</>
<LSAOFactor>1.076</><LSAOMaximum>0.457</>
<DLC03_InlandWater_DrySeason><WaveSize>5.02</>…<ViewDepth>7.73</>…</>
<StarStrength>0.512</><AuroraChance>0</><MinimumSkyLight>0.07</>
<Wetness><MaxPuddleness>0.2</><PuddleFadeRange>0.2</>…</>
<Rain><StrengthNear>0.005</><StrengthFar>0.01</><FarDist>90</>…</>
<Fog><FadeInStart>0.13</><FadeInEnd>0.19</><FadeOutStart>0.21</><FadeOutEnd>0.3</>
<TonemapLowEdge>0.1</><TonemapLowPower>0.7</>
```

Two traps for a parser: element names contain spaces (`Base Color Overlay Min`), and
`INFERRED` the `DLC03_*` names are per-DLC overrides keyed by an element name rather than an
attribute — the file gives no other structure.

### 6.4 Material sets — `data/base/graphics/library/environment/material_sets/`

**17 files, 3 archives**, not in `config.rda` at all:

| archive | files |
|---|---:|
| `graphics_library.rda` | 15 |
| `dlc01_graphics.rda` | 1 (`roman_materialset_02_volcanic.xml`) |
| `dlc03_graphics_01.rda` | 1 (`egypt_materialset_01.xml`) |

Names: `default_materialset`, `roman_materialset_01`, `_01_grass`, `_01_militaryshowcase`,
`_01_volcano`, `_02`, `_02_3rdparty`, `_02_3rdparty_pirate`, `_02_arid`, `celtic_materialset_01`,
`_01_geirr`, `_01_test`, `_02`, `_02_manx`, `_02_voada`, plus the two DLC files. 1800 keeps 19 under
`data/config/engine/material_sets/` plus 1 under `data/dlc03/config/engine/material_sets/` (20 in
total), including the `terra_01.xml` family the 1800 profile names as its default.

Element names: 28 of 32 shared with 1800's `terra_01.xml`. 117 adds `DisplacementAdd`,
`DisplacementCeil`, `DisplacementFloor`, `ImportLabel`, `VegetateDiffuseTexture`,
`VegetateNormalTexture`, `VegetateTransitNormTexture`; 1800 has `SubSurfaceDepth`,
`SubSurfaceDistortion`, `SubSurfaceTexture`, `SubSurfaceTiling`, which 117 does not. Sample,
`roman_materialset_01.xml` (8,424 B, `</>` dialect, 18 `Material` records):

```
<MaterialSet><ShaderType>0</>
<GritDiffuseTexture>data\base\graphics\library\environment\materials\dummy\grass_01_dummy\grass_01_dummy_diff.psd</>
<GritTiling>4.000000</><GritAlphaSharpness>5.000000</><GritSlope>0.200000</>
<CliffDiffuseTexture></><CliffNormalTexture></><CliffTiling>4.000000</><CliffSlope>0.200000</>
<Material><ID>7</>
<Type>0</>
<FileName>data/base/graphics/library/environment/materials/dummy/beach_04_dummy/beach_04_dummy.xml</>
<ImportLabel></>
<Repetition>4.000000</><AlphaSharpness>2.500000</>
<GroundType></><ObjectFileName></>
<GritEnabled>0</><GritDirection>1.000000</><GritSlopeThreshold>0.200000</>
<DisplacementFloor>-0.028000</><DisplacementCeil>0.020000</><DisplacementAdd>0</>
</>
```

The `ID` values are the material ids the terrain shader indexes (5 bits; cited for Anno 1800 as
`functions_terrain_internal.fxh:62-68`). Whether 117's shader keeps the same field width is **not
checked here** — the set is content the viewer must read, never a list.

### 6.5 Prop sets — `data/base/config/engine/prop_sets.xml`

137,036 B, 44 element names, 3,935 `</>`, 2-space indentation, **BOM present, no declaration**.
1800: 61,715 B, 20 element names. **117 is a strict superset**: all 20 of 1800's names plus 24 —
`BladeFlexibility`, `BladeFlexibilityVariation`, `BladeHeight`, `BladeHeightVariation`, `BladeWidth`,
`BladeWidthVariation`, `BushelHeightVariation`, `ColorBase1`, `ColorBase2`, `ColorTop1`, `ColorTop2`,
`Density`, `DensityVariation`, `Glossiness`, `Grass`, `GrassMaterial`, `RimFadeFactor`,
`SpreadAmplitude`, `SpreadFrequency`, `SpreadOffset` (+ `w/x/y/z` for the colour vectors).

| measure | 117 | 1800 |
|---|---:|---:|
| `<PropSet>` blocks | 12 | 12 |
| `<GroundType>` | 341 | 242 |
| `<Prop>` | 273 | 227 |
| `GroundTypes` entries | **19** | **15** |

The prop-set **names are all different except `Default`, `Debug`, `None`**:

```
117  Default, Debug, ls_heartlands_test_01, ls_heartlands_01, ls_heartlands_01_arid,
     ls_heartlands_01_volcanic, ls_wetlands_test_01, ls_wetlands_01,
     ls_wetlands_prydein_some_flowers, ls_wetlands_prydein_many_flowers, ls_egypt_01, None
1800 Default, Moderate, Colony, Arctic, Colony02, DLC10_Scenario02, Debug, ls_si_test_01,
     ls_sb_test_01, ls_ni_test_01, ls_ni_si_combined_test_01, None
```

`VegetationPropSetName` values copied from 1800 (the viewer's `Moderate`, `Colony`, …) therefore
resolve to **nothing** in 117. The ground-type list, by contrast, is **backwards compatible**: 117's
first 15 entries are 1800's 15 in the same order, then `Marsh`, `MarshGreen`, `Flowers`, `GrassOnly`.

Sample record (note the backslash path and the `</>` closes):

```
  <PropSet>
    <Name>Default</>
    <Large>
      <Radius>0.7</><ThresholdMin>100</><ThresholdMax>250</>
      <Prop>
        <FileName>data\base\graphics\roman\environment\props\vegetation\grass\grass_02_a\grass_02_a.cfg</>
        <GroundType>Grass</><Probability>50</><AdaptTerrainHeight>1</>
        <MinScaleFactor>1</><MaxScaleFactor>2</>
      </>
```

### 6.6 Camera — `data/base/config/game/camera.xml`

8,456 B (1800: 6,563 B). Same **5 element names** in both games — `Normal`, `Simple`, `Presets`,
`Preset`, `Settings` — the only config document whose element set is identical across the two
versions.

| measure | 117 | 1800 |
|---|---:|---:|
| active `<Preset …/>` | **33** (28 under `<Normal>`, 5 under `<Simple>`) | 27 (23 + 4) |
| commented-out presets | 4 | 0 |
| `<Settings>` elements | 2 (one per camera mode) | 2 |
| attributes in tags | 39 | — |
| comments | 6 | — |

`</>` is not used here: it is real XML with attributes and HTML-style comments. The `Settings`
attributes are multi-line, which breaks a naive `<Settings>` search:

```xml
	<Settings
		DefaultPreset="13"
		MouseRotSpeed="0.1"
		MinFromHeight="4"
		MinTerrainDistance="2.0"
		MovementFriction="0.78"
		RotationFriction="0.67"
		ZoomSpeed="7.5"
		ZoomStep="2.0"
		HeightSoftness="0.3"
		TiltStep="0.04"
		GamepadZoomSpeed="20.0"
		GamepadYawSpeed="90.0"
		GamepadPitchSpeed="70.0">
	</Settings>
```

Presets carry `ID`, `Height`, `Pitch`, `MinPitch`, `MaxPitch`, `Fov`, `ExtendedZoom`,
`EdgeScrollingSpeed`, `GamepadPanningSpeed`, and on the highest levels `WorldMapTransition`. The
file's own header comment warns that campaign movies end on zoom ids `9` (`<Normal>`) and `2`
(`<Simple>`).

### 6.7 `unit_scales.xml`

`data/base/config/engine/unit_scales.xml`, 2,917 B, 8 element names, indented XML, no `</>`.
1800: `data/config/engine/unit_scales/unit_scales.xml`, 6,080 B. 117 records: `Feedback_Units`,
`Counters_Distance_Scale_For_Feedback_Units_On_Ships`, `Wildlife`, `Infolayer_Icons`, `Projectiles`,
`Unit_Inworld_Feedback`. Sample:

```xml
<UnitScales>
	<UnitScale>
		<Name>Feedback_Units</Name>
		<ScaleStart>1.54</ScaleStart><ScaleEnd>1.000</ScaleEnd>
		<DistanceStart>60.000000</DistanceStart><DistanceEnd>15.00000</DistanceEnd>
		<Path>data/base/graphics/roman/units/inhabitants</Path>
		…
	</UnitScale>
```

Paths here use **forward** slashes, unlike the ambient and prop-set paths — both separators ship.

## 7. JSON configuration

### 7.1 No `.json` file exists in any of the five archives

Scan: all 49,303 entry paths of `config.rda`, `shared_configs.rda`, `script.rda`, `infotips.rda`,
`file_browse_patterns.rda`, matched against `\.json(c)?$` → **0**. The only string `json` anywhere in
them is `data/script/modules/json.lua` (10,024 B, a Lua JSON codec), which is a script, not config.

For completeness: the whole 117 index contains **142** `.json` records — `data/ui/pwl/**` 89,
`data/ui/studio/**` 29, `data/sound/generatedsoundbanks/**` 23, `data/script/.mcp.json` 1 — none
under `data/base/config`, and `data/script/.mcp.json` is itself a tombstone (`Flags 8`, not present in
any archive). `data/base/config/defaultstamp/*.json` is named by a browse pattern (§8.2) but **ships
no file**: `--grep defaultstamp` over the full 452,477-record index → 0.

### 7.2 Four files are JSON with an `.ini` extension

This is where the JSON configuration actually is:

| file | bytes | valid JSON | top-level keys | keys in sections | duplicates |
|---|---:|---|---:|---:|---|
| `data/base/config/game/engine.ini` | 1,827 | **yes** | 5 | 42 | **`EnableGeneratedConfigs` twice in `RenderEngine`** |
| `data/base/config/luna/game/engine.ini` | 2,420 | **yes** | 6 | 51 | none |
| `data/base/config/online/storm.ini` | 1,304 | **yes** | 8 | 30 | none |
| `data/base/config/online/storm_debug.ini` | 1,299 | **yes** | 8 | 30 | none |

The other two `.ini` files (`pc/bloomberg/bloomberg_settings.ini`, `console/bloomberg/…`) are classic
INI with `[Game]` sections and `;` comments.

Schema by example, `game/engine.ini` — the renderer's own settings document:

```json
{
  "FileSystem":   { "InitFileVersion": 19, "PreferLocalFiles": false },
  "RenderEngine": {
      "Adapter": 0, "PreloadConfigs": true, "EnableShaderCache": true,
      "DisablePublicShaderCache": true, "EnablePropLoading": true, "LoadRenderDocDLL": false,
      "EnableAnimationPruning": true, "ExtendedCameraDistance": false,
      "EnableGeneratedConfigs": true,
      "EnableDebugValidation": "Default", "EnableGPUValidation": "Default",
      "EnableDRED": "Default", "EnableBreakOnWarnings": "Default",
      "EnableStablePowerState": "Default",
      "QualitySetting": "Custom",
      "Custom": { "Water": 2, "Lighting": 3, "Shadow": 4, "Terrain": 2, "Texture": 2,
                  "AA": 0, "Object": 4, "ViewDistance": 3, "Raytracing": 0,
                  "FeedbackQualityLevel": 2 },
      "Upscaling": { "Upscaling": 0, "DLSS": 3, "XeSS": 4, "FSR": 3, "DLSSModel": 0,
                     "DLSSRayReconstruction": 0 },
      "EnableHDR": false, "HDRMaxLuminance": 1100, "HDRExposure": 0.0,
      "EnableGeneratedConfigs": true
  },
  "Window":    { "ScreenXSize": 0, "ScreenYSize": 0, "RefreshRate": 0, "FullscreenType": 2,
                 "VSync": 1, "NoWindowFrame": false, "Resizeable": true, "Gamma": 1 },
  "Capture":   { "Autostart": false, "FixedFPS": 30, "Prefix": "Frame_", "Format": "bmp",
                 "VideoCompression": 100, "ScreenshotFormat": "jpg" },
  "Debugging": { "DisableFailureHighlighting": false, "DisableTestDataHighlighting": false,
                 "OptimizeOutInactiveMeshes": false,
                 "PauseCallInThreadDuringLoading": true,
                 "DisableInputWhenClientIsNotFocused": false, "SimulateConsole": false }
}
```

The duplicate key is in the shipped bytes: `EnableGeneratedConfigs` is emitted twice inside
`RenderEngine`, with 11 other keys between the two occurrences. A strict JSON reader that rejects
duplicates rejects a shipped file; Python's `json` and every last-wins parser accept it. Both values
are `true`, so the value is unambiguous — the duplication is not.

`luna/game/engine.ini` is the same schema at a **later version** and with more keys
(`InitFileVersion` **33** against **19**), plus a `Camera` section:

```json
"Camera":   { "FOV": 0.7853981852531433, "NearClip": 0.5, "FarClip": 1000.0 },
"Window":   { … "EnableMaxFps": …, "MaxFPS": … },
"RenderEngine": { "GPUVendorID": 4318, "GPUDeviceID": 10118,
                  "AdapterName": "NVIDIA GeForce RTX 4070", … }
```

`FOV` is exactly **π/4 rounded to float32** (`0.7853981852531433` = `float32(0.7853981633974483)`).
This is the only **clip-plane** statement in the config tree (`camera.xml` states no near/far plane),
but it is not the only field of view: every `camera.xml` preset carries `Fov="0.7"`, so the two
documents disagree (0.785 vs 0.7) and which one the engine applies is `UNKNOWN` (§11, question 2).

`GPUVendorID` 4318 = `0x10DE` and `GPUDeviceID` 10118 = `0x2786` — the shipped `AdapterName` string
says `NVIDIA GeForce RTX 4070`, and the numeric pair is consistent with it (`INFERRED`: the PCI id
decode is external knowledge, the name string is the shipped evidence). A developer's machine state
was shipped by accident in the `luna/` profile.

`online/storm.ini` is the networking document (8 top-level keys): `InitFileVersion` 2, `Relay`,
`VoiceChat`, `Security`, `PunchClient`, `Connection`, `MatchMaking`, `Testing`. Its
`PunchClient.UPNPPortDescription` is still the string **`"Anno1800"`** — a leftover from the previous
title.

117 **fixed a malformed document here**. 1800's `data/config/online/storm.ini` (1,307 B) begins
`7B 0D 0A 7B 0D 0A` — two opening braces — and is therefore **not valid JSON**
(`json.loads`: *Expecting property name enclosed in double quotes: line 2 column 1*). 117's file
(1,304 B) begins `7B 0D 0A 20 20 20 20 22` and parses. 1800's `storm_debug.ini` was already correct,
so the defect was in that one file, not the format.

## 8. The rest of `config.rda`

### 8.1 `game/` and `gui/`

| file | bytes | note |
|---|---:|---|
| `game/camera.xml` | 8,456 | §6.6 |
| `game/datasets.xml` | 615,716 | `<DataSets><Group><DataSet><Name><Id><Items><Item>`; 1800 keeps the same document at `config/export/main/asset/datasets.xml` (562,617 B) |
| `game/engine.ini` | 1,827 | JSON, §7.2 |
| `game/feedbackconfigdata.xml` | 29 | literally `<AssetGroups></AssetGroups>` |
| `game/vanilla.txt` | 4,767 | the DLC-removal debug list; byte-identical size to 1800's `config/game/vanilla.txt` |
| `gui/texts_*.xml` ×13 | 97,646,089 total | 6.7–9.2 MB each; `texts_english.xml` 6,784,986 B (the whole `gui/` directory is 97,807,590 B in 16 files) |
| `gui/credits.txt`, `licenses.md`, `.p4ignore` | 105,935 / 55,544 / 22 | |

### 8.2 `file_browser_patterns.xml` — the engine's own browse list

`data/base/config/file_browser_patterns.xml`, 76,097 B, root `<BrowserPatterns>`, **458**
`<BrowsePattern>` records, all with a distinct `<Pattern>`, plus `<SearchSubDirs>`. This is the
engine's own statement of where its config lives:

```
/app0/data/script/modules/*.lua
data/*.a7m
data/base/config/defaultstamp/*.json
data/base/config/engine/ambientsettings/*.xml
data/base/config/engine/posteffects/*.pfx
data/base/graphics/celtic/buildings/ornaments/fields/celtic_garden_01/*.cfg
```

Two things follow. First, it independently corroborates the paths measured in §3 and §6
(`ambientsettings/*.xml`, `posteffects/*.pfx`, `data/*.a7m`). Second, `file_browse_patterns.rda`
holds **463** cache documents for those **458** patterns — five more than there are patterns, so the
cache is not a 1:1 projection of the shipped pattern list (§11, open question 3).

### 8.3 `engine/posteffects/` — 11 files, and one of them is a tombstone

117: `blur`, `default`, `depth_of_field`, `fisheye`, `heat`, `mirage`, `motionblur`, `radialblur`,
`tilt_shift`, `vignette`, `world_end` (`.pfx`, 8,332 B total). 1800: 12 files under
`config/engine/posteffects/post/` — the same list **minus** `heat`, `mirage`, `tilt_shift`, **plus**
`default_post_gui`, `godrays`, `lensflare`, `snowdrift`. `snowdrift.pfx` is exactly the deleted index
record of §1.1, so the tombstone and the file set agree.

### 8.4 The `console/` tree — 9 files, ToolOne fragments

`console/console.xml` (17,656 B), `console/achievements/achievements.xml` (145 B),
`console/balancing/balancing.xml` (323,054 B), `console/ui/{infotips,scenes,ui}.xml` (56/70/70 B),
`console/bloomberg/{_bloombergconfig.bat,bloomberg_config.txt,bloomberg_settings.ini}` (2,853/26/5,835 B).

All five XMLs are `<Group>`-rooted **ToolOne asset fragments**, not documents with an `AssetList`
root, and each declares `<ToolOneVersion>10</ToolOneVersion>`:

```xml
<Group>
  <ToolOneVersion>10</ToolOneVersion>
  <Groups>
    <Group>
      <Name>Balancing</Name>
```

`ToolOneVersion 10` is the ToolOne exporter version stamped into 117's console fragments. It is a
useful cross-check for which 1800-era export assumptions still apply, but it is **not** a 117-only
signal: the value is written by the exporter, and whether 1800's live exports carry 9 or 10 was not
established here.

`console/balancing/balancing.xml` is 323,054 B and 906 element names. 117 has **no**
`data/base/config/game/asset/` tree (0 records contain `game/asset`). 1800 does not ship one either:
its per-category fragments (`data/addon01/config/game/asset/{balancing,economy,items,objects,quests,
regions,texts,ui}.xml` and the two `data/scenarios/…` exports) survive only as **tombstoned** index
records (`Flags 8`), and `RdaConsole list … "config/game/asset/"` returns 0 live entries. So the
category split is history in both games, and 117 keeps only the console fragment of it.

### 8.5 `portraitcam/` — 31 files, down from 1800's 84

29 `.portraitcam` + `default.portraitcamleft` + `default.portraitcamright`, 6,760 B total, 224 B each
for the numbered ones. 1800 ships the same family at `data/config/portraitcam/` with **84** files
(`.portraitcam`, `.portraitcamleft`, `.portraitcamright`); 117 keeps 31 under
`data/base/config/portraitcam/`. Same format, same directory role, fewer presets — so a 1800 portrait
camera name does not necessarily exist in 117.

### 8.6 `luna/`, `online/`, `pc/`

`luna/game/engine.ini` (2,420 B, JSON), `online/{storm,storm_debug}.ini` (JSON, moved from
`data/config/online/`), `pc/bloomberg/bloomberg_settings.ini` (5,835 B, INI). `luna` is a
platform/profile folder name; what selects it is `UNKNOWN` (no `luna` string in the config tree other
than the path itself, and 0 hits in the 1800 index). `pc/` and `console/` are new: 1800 has 0 records
containing `config/console` and 0 containing `bloomberg`.

## 9. Two archives hold FileDB documents, not text

`infotips.rda` and `file_browse_patterns.rda` are not XML archives. Both hold **FileDB v3**
documents — the same container `file.db` uses: `u32 payloadSize, u32 tagId` framing, 8-byte-aligned
payloads, and the footer `08 00 00 00 FD FF FF FF` at EOF−8 followed by the two dictionary offsets.

| archive | entry | bytes | FileDB v3 footer | tags | attributes |
|---|---|---:|---|---|---|
| `infotips.rda` | `data/infotips/export.bin` | 2,394,704 | yes | 21 (`InfoTipData`, `InfoElement`, `VisibilityElement`, `ElementType`, `Subline`, `OperatorType`, `RightIcon`, `Icon`, `Text`, `Style`, `BackgroundType`, `Variables`, `SubText`, `CompareOperator`, `ResultType`, `LeftIcon`, `Value`, `Warning`, `ImageSize`, `Headline`, `Name`) | 36 (`InfoTipCount`, `TemplateCount`, `Guid`, `TemplateGUID`, `ChildCount`, `Owner`, `TextId`, `IconGUID`, `ExpectedValue{Float,Int,Bool,Dataset}`, `ColorValue`, `TutorialGuid`, `IsTemplate`, `WarningTextSource`, …) |
| `file_browse_patterns.rda` | `filebrowsercache/<id>.dat` ×463 | 80 – 7,200,832 each | yes (checked structurally on one sample) | 1 (`BrowseFiles`) | **0** |

The `filebrowsercache` documents hold UTF-16LE paths — the cached result of one browse pattern:

```
00 00 00 00 | 02 00 00 00          u32 size 0, tag 2 = BrowseFiles
ba 00 00 00 | 00 80 00 00          u32 size 186, id 0x8000
64 00 61 00 74 00 61 00 2f 00 …    "data/base/graphics/celtic/buildings/…/dye_plant_field_01x01_v1.cfg"
```

so the cache is `{BrowseFiles: [{0x8000: utf16 path}, …]}` with **no attributes at all** — the
attribute dictionary is empty, which is why the generic FileDB reader must tolerate a document with
zero attributes (117's `file_h.db` needs the same tolerance, see [FORMAT-COMPARISON.md](ANNO117-35-FORMAT-COMPARISON.md)).

`INFERRED`: the numeric file names are a hash of the pattern they cache. Not proven — the mapping
from pattern to id was not recovered, and 463 ids against 458 patterns means it is not a plain
1:1 index.

## 10. Evidence index

| claim | source |
|---|---|
| archive sizes, entry counts, blocks, plain/stored | `RdaConsole info "<game>" <archive>` ×5; block walk in `%TEMP%\opencode\anno117\config\enumerate.py` (5/5 identical) |
| 0 tombstones in the five archives | same walk: `deleted_entries` = 0 for all five (`census.tsv`) |
| extension counts per archive | the same 49,303 entry paths |
| `config-tree.csv` | `build_tree.py` over the five path lists; 2,834 prefixes, 0 cross-archive collisions |
| every `data/base/config` path | `filedb_path_lookup.py --profile 117 --grep "data/base/config"` (452,477 records) = 195, minus the `Flags 8` record = 194 |
| `snowdrift.pfx` is a tombstone | `filedb_path_lookup.py --profile 117 "data/base/config/engine/posteffects/snowdrift.pfx"` → `Flags 8`, `deleted True` |
| no `data/config/` in 117 | `--grep "data/config/"` → 0 records |
| assets record/GUID counts | `analyze_assets.py`, `guid_census.py` (`iterparse`, direct-child test) on both files |
| element multisets | `xmlshape.py` + `compare_elements.py` (tag regex over both files) |
| dialect (BOM, declaration, indentation, `</>`, entities) | `shapes.py`, `dialect.py`, `xmlshape.py` |
| ambient dialect classification | `ambient_dialect.py` over 101 117 files and 116 1800 files |
| prop-set and material-set names | regex over the two `prop_sets.xml` and `roman_materialset_01.xml` / `terra_01.xml` |
| camera preset counts | comment-stripped `<Preset\s` count in both `camera.xml` |
| JSON key counts | `json_census.py` (`object_pairs_hook` records duplicate keys) |
| FileDB footer, tag and attribute dictionaries | `byte_probe.py` on `export.bin` and one `filebrowsercache` document |

Scratch scripts and intermediate TSVs: `%TEMP%\opencode\anno117\config\` (`census.tsv`,
`entries/*.tsv`, `config-tree*.csv`, `assets-11{7,80}0.json`, `elements-*.tsv`, `names-*-ambient.tsv`).

## 11. Unresolved questions

1. **What is `*.xml.checksum` a hash of?** It is 32 lowercase hex characters (so md5-shaped), but it
   is **not** the md5 of the shipped bytes under any of six derivations (raw, LF-normalised,
   CRLF-normalised, BOM-stripped, UTF-16-LE of the text, trailing-newline-stripped). 1800 behaves the
   same way (`templates.xml.checksum` `81fa5a3d…` against a file md5 of `28a05121…`), so this is a
   shared, unexplained mechanism, not a 117 change. → belongs in [GAPS.md](ANNO117-32-GAPS.md).
2. **Which `engine.ini` wins, and which FOV?** `game/engine.ini` (`InitFileVersion` 19, no `Camera`
   section) and `luna/game/engine.ini` (33, with a developer GPU and `Camera.FOV` 0.785398) are both
   shipped; every `camera.xml` preset states `Fov="0.7"`. Which file the engine loads, what selects
   `luna/`, and which of the two FOV numbers applies are all `UNKNOWN` — nothing in the config tree
   names the selection rule.
3. **Why 463 browse caches for 458 patterns?** Five cache documents have no shipped pattern. Whether
   they are stale entries from a removed pattern (like `snowdrift.pfx`), or patterns injected at
   runtime, is `UNKNOWN`.
4. **Where did the ambient time-of-day graphs go?** 1800's ambient documents carry `AmbientGraph`,
   `DiffuseGraph`, `SunColorGraph` and the tint graphs; 117 has **0** occurrences of any of them in
   101 files, and only one leftover file (`bob_sreenshots_back.xml`) still carries the 1800
   `<Atmosphere>` block with `AmbientVariance`/`DiffuseVariance`. Whether 117 moved the graphs into
   engine code, folded them into `globals.xml` constants, or dropped the feature is `UNKNOWN` — the
   config tree contains no 117 graph container.
5. **`data/base/config/engine/animations.db` (53,914 B) and `imageinfos.dat` (4,840,928 B)** —
   neither is XML and neither was decoded here. `animations.db` starts `FD 02 00 00` then a
   16-byte-looking id block; `imageinfos.dat` starts `E0 CA 11 7A …` with no ASCII magic. Their
   layouts are `UNKNOWN`. 1800 ships the same two names at `data/config/engine/animations.db`
   (22,576 B) and `data/config/engine/imageinfos/imageinfos.dat` (305,856 B) — the 117
   `imageinfos.dat` is **15.8× larger**, so a 1800 parser would have to be re-checked even if the
   header matched.
6. **`ifo_checksum.db` and the two `shared_configs` `.ifo` files** — unrelated, but the same
   extension; the `.ifo` here are per-building info objects
   (`shared/base/graphics/roman/buildings/production/heavy/iron/heavy_iron.ifo`, 1,301 B), which is
   *not* what `ifo_checksum.db` checksums. Do not conflate them.
7. **Does any 117 code read `properties-meta.xml`?** It duplicates the type metadata already
   implied by `properties.xml` and `templates.xml`. Which consumer needs it, and whether the viewer
   needs it at all, is `UNKNOWN`.
