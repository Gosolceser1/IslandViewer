# Anno 117 / Anno 1800 — what the engine requires for a *foreign* island, and what breaks it

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Question: **for an island that did not ship with the game, what has to exist for the engine to load
it at all — and what would make a ported one invisible, refused or crash?**

Read-only audit, 2026-11-07. Installs measured:

- `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`
- `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`

Nothing under either install was written, moved or renamed. No Ghidra session, no game launch and no
viewer run was performed for this document. Scratch scripts and outputs are in
`%TEMP%\opencode\anno117\port\` (`island_assets.py`, `island_reg.py`, `tinfo_scan.py`,
`registration_cover.py`, `verify_mod.py`, `a7minfo_fields.py`, `rd3d_compare.py`, plus the log/tree
files named per section).

This document does **not** re-derive what [04-ISLANDS.md](ANNO117-04-ISLANDS.md),
[08-MODS.md](ANNO117-08-MODS.md), [10-GHIDRA.md](ANNO117-10-GHIDRA.md), [11-PATHS.md](ANNO117-11-PATHS.md),
[17-PORT-TOOLING.md](ANNO117-17-PORT-TOOLING.md) and [20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md) already
establish; it cites them and adds the registration and acceptance evidence.

---

## 0. What was measured, and what was not

| measurement | method | sample |
|---|---|---|
| 117 registration records | regex over every `<Asset>` of the extracted `data/base/config/export/assets.xml` (46,440,056 B) | **all 42,359 assets / 579 templates** |
| 1800 registration records | same over `data/config/export/main/asset/assets.xml` (289,292,488 B) | **all 96,102 assets / 645 templates** |
| 117 `.a7tinfo` island paths | UTF-16 + ASCII scan for `data/…*.a7m` over every extracted template | **51/51** |
| 117 `.a7minfo` field presence | FileDB v3 walk | **145/145** |
| 1800 `.a7minfo` field presence | FileDB v3 walk | **92/301** (the other 209 are v1 / 16-byte-footer and the v3 parser refuses them) |
| 117 mod package | `os.walk`, every file sized, compared to the survey's 452,477-record `index.tsv` | **8,047 files / 3,355,775,881 B** |
| 1800 mods present | `os.walk` of `<install>\-mods` and `Documents\Anno 1800\mods`, filtered on island extensions | **all files** |
| game logs | read line by line | 2 × 117 (`141`/`48` lines), 15 × 1800 (largest 794,703 B) |

Not done: no Ghidra, no game run, no viewer run, no frame rendered; the 1800 `.a7t`/`.a7tinfo`
population was **not** enumerated (only 5 `.a7tinfo` exist in the scratch folder); 209 of 301 1800
`.a7minfo` were not parsed; no ported island was loaded by either engine.

The extracted `assets.xml` copies used here are the survey's:
`%TEMP%\opencode\anno117\config\extract\…` (117) and `…\extract1800\…` (1800).

---

## 1. Island injection mechanics — both games

### 1.1 There is no folder enumeration in the data path; there is a path list

The single most important structural fact is that **neither game finds an island by listing
`…/islands/pool/`**. Both find it by resolving a *path string* through a flat file index, and both
get that path string from an explicit record.

- **117**: the index `maindata\file_h.db` is a flat `ArchiveMap > FileMap` with **452,477 records**;
  its `FileTree` and `PathMap` sections are **empty stubs** ([02-INDEX.md](ANNO117-02-INDEX.md) §"the real
  tree is the flat `ArchiveMap > FileMap`", lines 660-662). There is no directory tree to walk.
- **1800**: `maindata\file.db` does carry a real `FileTree` (459 MB, **1,048,916** file entries,
  **0** duplicate paths) but it is a path trie that is *looked up*, not enumerated
  ([ENGINE-BOOT-ORDER.md](../anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) §3 lines 200, 290, §5.4).
- **1800 also has a mod overlay**: `vfs+0x198`, enabled by `vfs+0x252`, is checked **before** the
  archive trie by `VFS_Exists` `0x140080500`, `VFS_Stat` `0x140080910`, `VFS_Size` `0x140080e20` and
  `VFS_Open` `0x140080740`; a plain filesystem `stat` fallback follows the trie
  (ENGINE-BOOT-ORDER §6, lines 513-526). So on 1800 a loose file can satisfy any path the engine asks
  for, without the archive being touched.
- **117** applies the same idea one layer up: the mod archive is "an overlay applied per path, not a
  second data source" ([08-MODS.md](ANNO117-08-MODS.md) §1, lines 89-91), and the only game-data input is
  `maindata`.

Consequence: **the folder is a convention for where the path strings point.** `…/islands/pool/…`
has no power of its own. What gives an island power is a record that names its `.a7m` path.

### 1.2 The registration chain, proven in both games

Both games use the *same* asset schema for sessions and island pools. The chain is:

```
Session* asset (GUID)
  └─ Session/MapTemplate ──► MapTemplate asset (GUID)
        ├─ MapTemplate/TemplateFilename            ──► <province>.a7t
        ├─ MapTemplate/EnlargeDLC + EnlargedTemplateFilename ──► <province>_expanded.a7t   (if that DLC is active)
        ├─ MapTemplate/IslandFilename / ReducedIslandFilename  ──► .a7m   (117 only; 12+12 records)
        └─ MapTemplate/HorizonIslands/Item/HorizonIslandFile    ──► horizon .cfg
              │
              └─ sibling <province>.a7tinfo
                    └─ TemplateElement/Element/MapFilePath  ──► .a7m          (fixed placement)
                    └─ TemplateElement/Element/Config/{Type,Difficulty} + RandomIslandConfig
                                                              └─ picks from the RandomIsland list
RandomIsland asset (GUID)
  └─ RandomIsland/FilePath ──► .a7m          (the random-map pool)
```

Measured record counts (all assets, not a sample):

| record | 117 | 1800 | fields that carry a path |
|---|---:|---:|---|
| `Template=RandomIsland` | **74** | **187** | `RandomIsland/FilePath`, plus `IslandRegion`, `IslandDifficulty`, `IslandType` |
| `Template=MapTemplate` | **38** | **67** | `TemplateFilename` (38/38, 67/67) |
| … with `EnlargedTemplateFilename` | **16** | **10** | `EnlargeDLC` gates it |
| … with `IslandFilename` / `ReducedIslandFilename` | **1** record (12 + 12 paths) | **0** | Egyptian "reduced" island pair |
| `Template=Island` | **65** | **52** | **none** — `Standard/GUID` + `Island/NameOfIsland` only |
| `Template=SessionModerate` / `SessionModerateRandom` / `SessionMeta` (117) / `SessionArctic`, `SessionSouthAmerica` (1800) | 6 + 4 + 2 | 5 + 2 + 1 + 6 | `Session/MapTemplate` (GUID) |

Three consequences, each checkable in the data:

1. **`RandomIsland` is the pool.** It is a list of `.a7m` paths with the exact three discriminators a
   province template filters on (`RandomIslandConfig` → `Config/Type`, `Config/Difficulty`,
   `IslandDifficulty`/`IslandType`). Example, 117 GUID 31655:
   `<Name>roman_small01</Name> <FilePath>data/base/provinces/roman/islands/pool/roman_island_small_01/roman_island_small_01.a7m</FilePath> <IslandRegion>Roman</IslandRegion> <IslandDifficulty>Normal;Hard</IslandDifficulty> <IslandType>Normal</IslandType>`.
   1800 GUID 140363 is the same shape under `data/sessions/islands/pool/moderate/…`.
2. **`Template=Island` is a display-name registry, not a loader record.** All 65 (117) and 52 (1800)
   records were checked: **0** carry a path or a filename. `Island/NameOfIsland` is a string that
   scenario/quest/UI code looks up by GUID (e.g. 117's `ActionSetIslandName`,
   `CameraSequenceIsland`, `Achievement` records reference GUID 145426). It cannot make a file load.
3. **`.a7tinfo` `MapFilePath` is the fixed-placement route.** Measured: 117 **21 of 51** templates
   carry `MapFilePath`, **21 of 51** carry `RandomIslandConfig`; values are full paths
   (`data/base/provinces/celtic/islands/pool/celtic_island_small_06/celtic_island_small_06.a7m`).
   1800 is documented at 26 shape-A templates with `MapFilePath` and 67 shape-B/C without
   ([SESSION-MAP-ARCHIVES-2026-11-07.md](../anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) §4).

**How much of the shipped population is actually registered** (117, measured against
`islands-117.csv`, all 145):

| mechanism | islands named |
|---|---:|
| `RandomIsland/FilePath` + `MapTemplate/IslandFilename`/`ReducedIslandFilename` | 98 paths |
| plus `.a7tinfo` `MapFilePath` | **139 / 145** |
| not named by any of the three | **6** |

The six are `celtic_island_deco_09` and five `data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x*_y*` files (four quadrant bases plus one `_layer01`). They are either reached by a
path composed at run time or by a mechanism outside `assets.xml`/`.a7tinfo` — **not found in the paths
examined**, not proven absent.

The converse was also measured: **one named path is not shipped** —
`data/dev/provinces/event/islands/press_version/roman_island_camaign_player_01_pv/roman_island_camaign_player_01_pv.a7m`
(117 `MapTemplate` GUID 99986, `Latium_Template_Gamescom25`). A dangling pool entry exists in retail
data, so a dangling entry is not by itself a load error.

**Answer to the open question in [20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md) §"Open questions"**
("does an island need an `assets.xml`/`templates.xml` record at all, or is the pool folder scan
enough?"): **the record is required; the folder is not scanned.** Three independent reasons:

1. both games ship an explicit pool list with the exact filter fields the generator uses
   (74 / 187 `RandomIsland` records);
2. 117's index has no directory tree at all (§1.1), so a folder scan would have to be a linear scan of
   452,477 flat records, and no such scan is evidenced;
3. the 6 shipped islands with no record are the only ones this audit cannot explain, which is the
   expected shape if the record is the mechanism and those 6 use a fourth, unfound route.

The remaining caveat is that **139/145 is a measurement, not a proof of absence**: a folder scan
running *in addition* to the list cannot be excluded from the data alone.

### 1.3 What does **not** register an island

| candidate | verdict | evidence |
|---|---|---|
| the pool folder name | no | §1.1: no enumeration; folder is where the path points |
| the `.a7minfo` | no for loading | 1800's runtime island path is `…a7m\|rd3d.data` (§4.1); 1800 ships 860 `.a7m` against 301 `.a7minfo` ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §5), so 559 shipped `.a7m` have no `.a7minfo` at all |
| `MapSource/SourceMap` | no | it names the island's own `.a7me`, not a map ([SESSION-MAP-ARCHIVES](../anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) §5); 117 ships **56/145** islands whose `SourceMap` points at an `.a7me` that is not in the index ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §1.3) and the game still ships and plays them, so a dangling `SourceMap` is tolerated by construction |
| a GUID | only as a key | the GUID keys the asset record; it is not written into the `.a7m` |
| `.a8s` | no | 117's `.a8s` are **3 benchmark script bundles** (`data/script/benchmark/*.a8s`) holding 12 zlib `.a7s` members; 1800 ships **no** `.a8s` at all ([03-FORMATS.md](ANNO117-03-FORMATS.md) lines 189, 193, 242-243, 330). `.a7s` is a save-game bundle member in 1800 ([FILEIO-TRACE.md](../anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) line 235). Neither is a session or island record |

One naming point, because the question lists both spellings: the **tag** is `MapSource`, its
**attribute** is `SourceMap` ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §2.2), and the 117 executable contains
the string `MapSource` but **not** `SourceMap` ([10-GHIDRA.md](ANNO117-10-GHIDRA.md) lines 173-175).

### 1.4 The path roots differ, and a mod must respect them

| | 117 | 1800 |
|---|---|---|
| base game content | `data/base/…` (+ `data/shared/…`, 46,110 records) | `data/…` with `data/config/…` for config |
| island pool | `data/base/provinces/<culture>/islands/pool/…`, `data/dlc0N/provinces/…` | `data/sessions/islands/pool/…`, `data/dlcNN/sessions/islands/pool/…` |
| map template | `data/base/provinces/<culture>/templates/pool/…` | `data/sessions/maps/pool/…` |
| assets | `data/base/config/export/assets.xml` | `data/config/export/main/asset/assets.xml` |

([11-PATHS.md](ANNO117-11-PATHS.md) mapping table; [04-ISLANDS.md](ANNO117-04-ISLANDS.md) §1.3 pool table.)
`20-MODLOADER-RULES.md` states the same split for mod authors (`data/base/...` vs `data/config/...`)
and adds the mod-content root `data/<name>/**` — a loader convention, not an engine rule
(INFERRED as to enforcement; not tested here).

### 1.5 The `.lnk` redirect — a real 117 example, and the 1800 route to a second path

The loader docs call link files a 1800 feature ("useful to duplicate islands under a different path")
and say the 117 form is "currently untested" ([20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md) line 19).
**The 117 install shows the format in use**: two `.lnk` files ship in the user mods tree, and they are
plain text, not Windows shortcuts.

```
mods\-temp disable current mods\-Mods Do Not Delete\TESTS MODS\-[Misc] AmbientClearView (Ixam97)\
  data\base\config\engine\ambientsettings\amb_celtic_01.xml.lnk    59 B
      content: data/base/config/engine/ambientsettings/amb_celtic_01.noxml
  data\base\config\engine\ambientsettings\amb_celtic_01.noxml   4,676 B   (the real payload)
  data\base\config\engine\ambientsettings\amb_roman_01.xml.lnk     58 B   (same shape)
  data\base\config\engine\ambientsettings\amb_roman_01.noxml    4,754 B
```

Its `modinfo.json` says so in the author's own words: *"Uses .xml.lnk → .noxml (non-standard ambient
XML), same as Ubisoft example."*

What that establishes:

- the **format** is a one-line text file holding a target path (both files read out; 58/59 B);
- the redirect sits at `<asked-for path>.lnk` and may point at **any extension** — the `.noxml` is what
  makes the file bypass the loader's "`.xml` at this path is a patch" rule;
- a `.lnk` whose target does not exist would make a path resolve to nothing — **INFERRED** from the
  redirect semantics; the shipped pair points at a file that does exist.

What it does **not** establish: that *this build* honours `.lnk` at load. The files sit under
`-temp disable current mods`, so they were never loaded here, and the redirect was not exercised. It
also does not establish that an **`.a7m.lnk`** is honoured — the proven case is `.xml.lnk`.
**INFERRED**: the overlay is path-based and extension-agnostic, so an `.a7m.lnk` would behave the same.

For a port this is the difference between *replacing* an island and *adding* one: with `.lnk` you can
serve a foreign `.a7m` at a vanilla island's registered path without overwriting the archive (1800
documents exactly this use case; 117 has the primitive but no island example). It does **not** remove
the need for a registration record (§1.2) — a `.lnk` changes what a path resolves to, not whether
anything asks for that path.

---

## 2. The 117 worked example: `wm-island-native_wm_import_010941`

Path: `<117 install>\mods\-temp disable current mods\wm-island-native_wm_import_010941`
(dash-prefixed parent, so the loader does not scan it — [08-MODS.md](ANNO117-08-MODS.md) §7, INFERRED).

### 2.1 Structure, verified

| item | value | note |
|---|---:|---|
| files / bytes (whole mod) | **8,047 / 3,355,775,881** | reproduced exactly from [08-MODS.md](ANNO117-08-MODS.md) §8.1 |
| `modinfo.json` | 375 B | `"Anno": 8`, `RequiresNewGame: true`, `SafeToRemove: false`, `Multiplayer: true`, `Campaign: false` |
| `data\` | 8,043 files | |
| `data\dlc01\provinces\roman\islands\pool\roman_dlc01_island_continental_01\` | 8,041 files | the island package |
| `data\base\config\export\assets.xml` | 536 B | 1 `ModOp` + 1 `Asset` |
| `data\base\config\engine\ambientsettings\NATIVE_AMBIENT_PROVENANCE.txt` | 466 B | note only, no ambient XML |

Package by extension: `.xml` 2,514 (2,438,717,608 B), `.dds` 2,999 (644,275,232), `.tmc` 775
(129,681,280), `.ctt` 1,737 (56,907,548), `.a7m` 1 (42,924,688), `.data` 2 (42,922,744 — the
`.a7m_unpacked\` debug extracts, not a game path), `.png` 4, `.a7minfo` 1, `.a7me` 1, `.txt` 7.
Identical to 08-MODS §8.1.

### 2.2 Which vanilla paths it overrides — verified, and one correction

Measured against all 5,548 vanilla records under the prefix in `index.tsv`:

| | 08-MODS §8.2 | measured here |
|---|---:|---:|
| vanilla records under the prefix | 5,548 | **5,548** |
| paths in both (overwritten) | 5,518 | **5,518** (874,129,119 B on the mod side) |
| paths only in the mod | 2,523 | **2,525** in all of `data\` — 2,523 in the island package |
| paths only in vanilla | 30 | **28** non-member paths, **all `.ctt`** (+ the 2 `.a7m` member records = 08-MODS's 30) |

The 2-path and 1,002-byte differences are fully explained: `assets.xml` (536 B) and
`NATIVE_AMBIENT_PROVENANCE.txt` (466 B) are under `data\base\…`, not under the island prefix.
536 + 466 = 1,002 = the exact byte difference. **08-MODS is correct; the two counts use different
scopes.**

Content actually changed (size comparison only, as 08-MODS states): **9** overwritten paths differ in
size — the `.a7m` (42,924,688 vs 17,898,714), 4 `.png`, 4 `.dds`. Every `.tmc` (775) and every `.ctt`
(1,737) is size-identical.

**New finding — the `.a7minfo` is not unchanged.** 08-MODS records `.a7minfo`/`.a7me` as
"size-identical" and says hashes were not compared. Compared now:

| file | size | SHA-256 (first 16 hex) |
|---|---:|---|
| mod `roman_dlc01_island_continental_01.a7minfo` | 6,240 | `18e65721fb78f224…` |
| vanilla (extracted) same island | 6,240 | `b7679cdf87077ff3…` |

The document tree is identical (`SequenceCore --doc-tree` on both: same 13 attribute keys, same
structure). A field-by-field byte diff of the 13 attribute keys finds exactly **two** differing values,
both 4-byte entries under the `AreaTiles` tag (`0x63a61`→`0x63a62`, `0x3c4`→`0x3c3`). `MapSize`,
`ActiveMapGrid/bits`, `ActiveMapRect`, `MapSource/SourceMap` and `Version` are **identical**. So a
replaced island at the same world size keeps its grid; only the area-tile map moved.

### 2.3 The `assets.xml` patch is a name lock, not a registration

The 536 B file is:

```xml
<ModOps>
  <ModOp Add="/AssetList/Groups[last()]"><Group><Assets /></Group></ModOp>
  <Asset>
    <BaseAssetGUID>145426</BaseAssetGUID>
    <Values>
      <Standard><GUID>145426</GUID><Name>roman_dlc01_island_continental_01</Name></Standard>
      <Island><NameOfIsland>roman_dlc01_island_continental_01</NameOfIsland></Island>
    </Values>
  </Asset>
</ModOps>
```

Checked against the vanilla 117 `assets.xml`: GUID **145426 already is** a `Template=Island` record
with exactly `<Name>roman_dlc01_island_continental_01</Name>` and
`<NameOfIsland>roman_dlc01_island_continental_01</NameOfIsland>`. The patch re-declares it with the
same values. The `AssetList/Groups` `ModOp` is the 117 loader's documented workaround for a direct
`<Asset>` ([20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md) line 25) — it is required for the patch to
parse, not a value change.

**There is no `RandomIsland` record for this island** — the 74 `RandomIsland` paths were listed and
`roman_dlc01_island_continental_01` is not among them.

### 2.4 How the island is actually reached

It is reached by **fixed placement in an enlarged province template**. 16 `.a7tinfo` files name it
twice each, all of them the `_dlc01expanded` variants:

```
174_roman_province_campaign_01_dlc01expanded.a7tinfo
175…178, 179, 180, 181, 182, 183, 184, 185, 186, 187, 188, 189   (all *_dlc01expanded)
```

and those variants are selected by `MapTemplate/EnlargedTemplateFilename` + `EnlargeDLC`, e.g. 117
GUID 3377 (`Map Template Roman Default 01 - Easy`):

```
<TemplateFilename>data/base/provinces/roman/templates/pool/roman_province_default_01_easy/…a7t</TemplateFilename>
<EnlargeDLC>67902</EnlargeDLC>
<EnlargedTemplateFilename>data/dlc01/provinces/roman/templates/pool/roman_province_default_01_easy_dlc01expanded/…_dlc01expanded.a7t</EnlargedTemplateFilename>
```

So the full chain that makes this island appear is
`Session* → MapTemplate(3377) → EnlargedTemplateFilename → *_dlc01expanded.a7t → sibling .a7tinfo →
MapFilePath → …/roman_dlc01_island_continental_01.a7m`, and the mod works by **overwriting the files
at that already-registered path**.

### 2.5 What this example proves, and what it does not

**Proves**

- A 117 island's content can be replaced by shipping the package at the existing path: `.a7m` (RDA
  V2.2, exactly 2 members — `rd3d.data` and `gamedata.data`, one UTF-16 occurrence of each in the
  42.9 MB bundle), `.tmc` pages, `.ctt` pages, tint `.dds` pages and the map images.
- The `.a7m` bundle's members and the page naming (`meshes/<level>/<x>x<y>.tmc`,
  `normalmaps/<level>/<x>x<y>.ctt`, `tintmaps/<level>/<x>x<y>.dds`) are unchanged by the replacement —
  775 `.tmc` and 1,737 `.ctt` size-identical.
- The `.a7minfo` may be re-emitted for the same island with the same `MapSize` and `ActiveMapGrid`;
  only `AreaTiles` moved.
- A 117 `assets.xml` patch can be a pure re-declaration; it is not automatically a registration.

**Does not prove**

1. **That a *new* island can be added.** No new path is registered. The island name, the `.a7m` path
   and the `MapTemplate`/`EnlargedTemplateFilename` records are all vanilla.
2. **That the replacement is visible.** The mod's own `PLAYTEST_README.txt` says "Island is
   RandomIsland pool entry — may appear when roman XL random pool picks it"; the data says otherwise:
   it is a fixed `MapFilePath` placement in the DLC01-enlarged province templates, and there is no
   `RandomIsland` entry for it. The mod's `MAPTEMPLATE_SESSION_BLOCKED.md` claims it emits
   "`RandomIsland`/`Island` ModOps"; the shipped `assets.xml` contains **no** `RandomIsland` `ModOp`.
   The two statements in the package disagree, and neither is the mechanism the data shows.
3. **That the remaining 28 vanilla `.ctt` pages are harmless.** They are not shipped by the mod and
   the heightmap above them changed ([08-MODS.md](ANNO117-08-MODS.md) §8.2). Visual consequence untested.
4. **That a `.a7t`/session change is possible.** The package explicitly blocks it
   (`MAPTEMPLATE_SESSION_BLOCKED.md`), so it is not an example of session-level registration either.
5. **Anything about 1800.** The package contains no `.lnk`, no `.prp`, no 1800 path.

---

## 3. The 1800 side: what exists on this machine

**Scan.** `Get-ChildItem -Recurse` over `<1800 install>\-mods` (a dash-prefixed collection: one `-MODS`
folder holding **60** sub-folders plus one loose mod) and `Documents\Anno 1800\mods` (empty), filtered on
`.a7m`, `.a7minfo`, `.a7me`, `.a7t`, `.a7tinfo`, `.a7te`, `.rd3d`, `.data`:

- **No 1800 mod ships an island.** The only session-level artifacts are one mod's map triple.
- `<1800 install>\mods` does not exist; the collection is `<1800 install>\-mods`.

The one worked example is **`[Map] Kingsgrove`** (`-mods\-MODS\[Map] Kingsgrove`,
47 files / 80,083,306 B, `modinfo.json` 1,702 B, `ModID` `KreitaniTaludas_Kingsgrove`, no `"Anno"`
key at all).

| path | bytes | what it is |
|---|---:|---|
| `data\sessions\maps\kingsgrove\kingsgrove.a7t` | 325,914 | new session map bundle |
| `…\kingsgrove.a7te` | 45,382 | new editor level |
| `…\kingsgrove.a7tinfo` | 28,808 | new map template |
| `data\config\export\main\asset\assets.xml` | 97,081 | `<ModOps>` patches |
| `…\templates.xml` | 4,061 | |
| `data\graphics\ui\3d_objects\world_map\…` | ~51 MB | world-map model, `.cfg`/`.fc`/`.rdm`/`.dds` |
| `data\config\gui\texts_*.xml` | 13 files | |
| `data\ui\2kimages\…` | icons | |

It registers itself exactly as §1.2 predicts, with two `ModOp`s:

```xml
<ModOp Type="addNextSibling" GUID="110933">          <!-- add a MapTemplate -->
  <Asset><Template>MapTemplate</Template>
    <Values><Standard><GUID>2121101</GUID><Name>Kingsgrove</Name></Standard>
      <MapTemplate>
        <TemplateFilename>data/sessions/maps/kingsgrove/kingsgrove.a7t</TemplateFilename>
        <TemplateSize>Large</TemplateSize><TemplateRegion>Moderate</TemplateRegion>
        …
```

```xml
<ModOp Type="addNextSibling" GUID="180014">          <!-- add a SessionModerate -->
  <Asset><Template>SessionModerate</Template>
    <Values><Standard><GUID>2121100</GUID><Name>kingsgrove_Session</Name></Standard>
      <Session><MapTemplate>2121101</MapTemplate> …
```

Its `.a7tinfo` then places **20 island elements / 15 distinct vanilla islands by path**, all
`data/sessions/islands/pool/moderate/<name>/<name>.a7m` (extracted from the UTF-16 strings, e.g.
`moderate_l_01` … `moderate_l_14` and `community_island`; `moderate_l_13` appears four times,
`moderate_l_05` and `moderate_l_09` twice each).

**What it proves**: a new session can be added with (a) three files at a new path and (b) two
`assets.xml` records — and its islands are still vanilla `.a7m` files named by `MapFilePath`.

**What it does not prove**: that a new *island* can be added. It ships no `.a7m`, no `.a7minfo`, no
island page. It is a map mod.

A second, smaller example: `-mods\-MODS\TEST\data\config\export\main\asset\assets.xml` (430 B) — a
bare patch with no manifest, i.e. not a mod the loader will load.

---

## 4. Validation the engine performs

### 4.1 What the 1800 engine actually opens for an island

From a real 1800 session log
(`Documents\Anno 1800\log\Anno1800_LOGFILE_…_2026-11-06-23-04-51.log`, 794,703 B, **420** island
lines):

```
[23:06:35] rd3d::CRenderInterface::ProcessSessionCreate: Creating session 'SouthAmerica_Session (180025)'
[23:06:35] rd3d::CRenderInterface::ProcessSessionCreateTerrain: Creating terrain for session 'SouthAmerica_Session (180025)'
[23:06:36] rd3d::CSession::LoadIsland: Starting island loading ('data/sessions/islands/pool/colony01/colony01_l_05/colony01_l_05.a7m|rd3d.data')
[23:06:37] rd3d::CSession::ProcessResource: Serializing island file...
```

Three facts fall out of those lines alone:

1. The session is identified by its **asset GUID** (`180025`, `180023`, `110934`, `180045`, `112132`
   appear in the log and are the session GUIDs in `assets.xml`).
2. The island is requested as a **bundle member**: `…a7m|rd3d.data`. A mod must supply the `.a7m`
   bundle at that path; a bare `rd3d.data` at a different path will not be found.
3. **`.a7minfo` never appears.** It is not in the load path.

The engine-side order is `gamedata.data` first, then `rd3d.data`, then terrain, then one
`LoadIsland` per island, then `.ctt` chunks streamed at finalize
([ENGINE-SEQUENCE-ISLANDS.md](../anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) §2-§3, steps 4-14).

### 4.2 The one proven rejection: `Terrain/Version`

`rd3d::CTerrainIsland::SerializeBinary` (`0x141dd6890`) reads `Version` with a default of **2** and
aborts the whole header read when a *present* value differs:

```
0x141dd6f79  CMP R14D,0x2
0x141dd6f7d  JNZ 0x141dd7c2b      ; read & Version != 2 -> return without reading
```

([READER-RD3D-HEADER.md](../anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) §4, lines 276-290.) Both games
ship `Version = 2` — 117 on **145/145** ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §3.2) and 1800 on the decoded
`moderate_l_01` ([RDA-DATA-00-11.md](../evidence/RDA-DATA-00-11.md) line 660) — so this gate
passes for a port in either direction, but it is the one field a port must not touch.

### 4.3 Everything else is read with a default, and the sizes are *derived*

The header block ([READER-RD3D-HEADER.md](../anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) §2, field table A)
reads 19 fields; a missing name or a non-int node leaves the field at its default
(`0x1400997d4 MOV EDI,R9D`, line 120). Then the engine **derives** array sizes from those fields:

| derived quantity | expression | where |
|---|---|---|
| `MaterialIDs2` count | `(MaterialMapWidth / MaterialIDBlockSize)²` | corpus 317972-317974 |
| `MaterialAlphas2` count | `MaterialMapWidth²` | corpus 317975 |
| `CoarseHeightMap` dims | `(GridWidth·UnitScale)·2+1` × `(GridHeight·UnitScale)·2+1` | corpus 318011-318054 |
| level count | `log2(max(GridWidth,GridHeight)/NodeSize)+1` | corpus 309783-309802 |
| per-level `NodeSizeWS` | `NodeSize·UnitScale`, doubled per level | corpus 309786, 309877-309879 |

**Sizes are derived; the contents are not a function of the size — measured.** Two shipped 128 WS
islands (`moderate_3rdparty06_01` and `moderate_dst_02`) carry the same `GridWidth` 4096,
`MaterialMapWidth` 256 and `MaterialIDBlockSize` 2, so the derived counts are identical:
`MaterialIDs2` **16,384** values (256²/2²) and `MaterialAlphas2` **65,536** (256²) in both. Their
**contents differ**: 3,029 distinct material IDs against 104, different SHA-1, and a different
`CoarseHeightMap`.

That proves the shipped contents are not generated from `GridWidth`/`NodeSize`. It does **not** yet
prove the engine reads them — it could rebuild them from other island data (the heights, for
example). The instruction that allocates and copies the payload settles it, and it needs the 1800
Ghidra project, which is off-limits while the render gate runs. Until then: contents are
**measured not derived from size**, and "the engine reads them" stays unproven.

This is the real consistency requirement, and it is **internal to `rd3d.data`**, not a comparison
against `.a7minfo`. The "never reads `.a7minfo`" statement elsewhere in this document is scoped to the
**island load path that was traced** (`…a7m|rd3d.data`, §4.2); the editor or the session builder may
still read it, and that was not traced.

- `GridWidth`, `GridHeight`, `NodeSize`, `UnitScale`, `MaterialMapWidth`, `MaterialIDBlockSize` and the
  length of `MaterialIDs2`/`MaterialAlphas2` must agree, or the arrays are allocated for a size the
  document does not carry.
- The `Levels` array must contain exactly the computed number of level records, or the reader walks off
  the array.
- `CoarseHeightMap` must be `(GridWidth·UnitScale)·2+1` square. 117 ships exactly that on **145/145**
  (`width = GridWidth/16 + 1`, e.g. 257² for a 128 WS island) and 1800 on `moderate_l_01`
  (769² for `GridWidth` 12288) — the same rule.
- **`TerrainManager`** is in the *other* document: `gamedata.data` carries
  `GameSessionManager/TerrainManager/WorldSize` as 8 bytes (two u32) — `2048<<32|2048` and
  `384<<32|384` in the 1800 samples ([SESSION-MAP-ARCHIVES](../anno1800/ANNO1800-01-CONTAINERS-FILEDB.md) §2), and it equals `.a7minfo`
  `MapSize` on **35/35** 117 islands ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §3.3). 1800 also puts
  `TerrainManager/HeightMap` (769²) there. So the three-way agreement is
  `.a7minfo MapSize` = `gamedata TerrainManager/WorldSize` = `rd3d GridWidth·UnitScale`. Nothing was
  found that *compares* them; each document is read by a different subsystem. Note also that
  `TerrainManager` has **no FNV-1a32 field lookup** in the 117 binary
  ([10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4.2), so the 117 reader of that field is not the hash-keyed one.

That three-way agreement (`MapSize` = `GridWidth·UnitScale` = `gamedata TerrainManager/WorldSize`) is a
*property of the shipped data*, proven 35/35 for 117 ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §6.3) and on
`moderate_l_01` for 1800
(384 = 12288·0.03125 = 384, [RDA-DATA-00-11.md](../evidence/RDA-DATA-00-11.md) lines 660-677) —
not a check that was located in the engine. **INFERRED**: the engine tolerates a mismatch that the
shipped data never exhibits; the reader that *would* notice is the map generator/UI, not
`SerializeBinary`.

### 4.4 Mesh level and page sets

`MinMeshLevel = 2` in both games (117: 145/145; 1800: `moderate_l_01`). The page census proves why it
must stay 2: **100 % of L0 and L1 `.tmc` pages are exactly 65,736 B placeholders** (24,556 + 6,139
pages) and the first real geometry is L2 ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §4.2). A port that set
`MinMeshLevel = 0` while shipping placeholder L0/L1 pages would have the engine load empty pages at the
levels the camera sees first — an island that is present in the session and invisible up close. That is
the most plausible "invisible ported island" mechanism found; it is **INFERRED** from the data pattern
plus the field name, not from a decompiled LOD selector.

Tint pages are the opposite: every tint `.dds` at **every** level is 131,200 B = 512×512 DXT1
(85,075 pages, [04-ISLANDS.md](ANNO117-04-ISLANDS.md) §4.3), and `TintMapLevels/Flags` declared exactly the
indexed page count on 35/35 sampled islands. So a tint page set is level-complete, and a port that
copies only level 0 loses the far levels.

### 4.5 What the engine does with a missing file

Two independent facts:

1. **The 117 executable ships a fallback island path**:
   `data/dev/provinces/minimal_sessions/islands/island_not_found.a7m`, UTF-16 at `0x1457c2c10`
   (`%TEMP%\opencode\annore\inventory-117\strings.tsv`). A path named like an island and living under
   `data/dev/` is a placeholder. **INFERRED**: a resolvable-but-absent island is substituted rather
   than fatal. Not proven — the use site was not decompiled, and no such file ships in the index.
2. **The missing-file log class is proven** from the 117 game log:

```
[20:22:21.686][31004][SDK][ERROR] rdsdk::CLogger::TraceLastError: Failed to open file
  data/base/graphics/celtic/buildings/ornaments/cultural/ornament_test_celtic_1x1_02.ifo
  failed with error 3: The system cannot find the path specified.
```

(`Documents\Anno 117 - Pax Romana\log\Anno117_LOGFILE_…_2026-11-07-14-21-58.log` line 49, 8 such lines.)
That is the line a missing island file would produce.

### 4.6 There is **no** island rejection in any log on this machine

- **117**: two logs exist (18,472 B and 21,185 B). Both stop at
  `rd3d::CSessionManager::CreateSession: Created session ID -1:'Default'` — the main menu. Neither
  contains the string `island`, `a7m`, `a7minfo` or `province` at all (grep, case-insensitive), and
  neither has a mod line beyond `Enabled mods: 0 (plus 0 nested)`.
- **1800**: 15 logs; the largest has 420 island-load lines and **zero** lines matching
  `a7m|a7minfo|island` **and** `ERROR|WARN|fail|not found|missing`.

So: **no rejection was observed**, and this audit cannot quote one. What can be quoted is the class of
line a rejection would use (§4.5) and the one hard gate (§4.2).

`ifo_checksum.db` is **not** a per-island gate: it is 10 bytes holding one value (`3368597954`) and its
coverage is UNKNOWN ([02-INDEX.md](ANNO117-02-INDEX.md) §8, [GAPS.md](ANNO117-32-GAPS.md) #1). There is no per-file hash
for any island in either install.

### 4.7 What the loader adds, and what it does not prove

The loader rules ([20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md), from the mod-loader docs) constrain
*delivery*, not engine acceptance:

| rule | 117 | 1800 | status |
|---|---|---|---|
| `"Anno"` in `modinfo.json` | **8** | **7** | 117: the loader's own message (`Expected "Anno": 8`, [08-MODS.md](ANNO117-08-MODS.md) §6.1) and all 28,976 modinfo files. 1800's 7: loader doc only, not measured here |
| `"Difficulty"` | required (mods load without it, log error) | — | loader doc, **INFERRED** for this build |
| link files (`.lnk`) | **in use**: 2 plain-text `.xml.lnk` files, §1.5 (loader doc says "untested") | supported — "useful to duplicate islands under a different path" | format proven; honouring **INFERRED** (the files sit in a disabled folder); no `.a7m.lnk` anywhere |
| zip mods | — | supported, but "island files are known to have problems when loaded from .zip files" | loader doc; **INFERRED** |
| `.cfg` / `.fc` patching (same name + `.xml`) | documented for 1800 only | documented | **UNKNOWN for 117**; do not assume — 117 ships `.cfg` prop descriptors |
| GUID / LineID safe range | 1,337,471,142 – 2,147,483,647 (117 text uses LineIDs) | same | loader doc; **not checked** against either executable |

None of these is evidence about what the engine validates. They are evidence about what the loader will
put in front of the engine.

---

## 5. What the other game cannot supply

### 5.1 `rd3d.data` — field-by-field

117 measured on 145/145 ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §3.2); 1800 measured on `moderate_l_01`
(384 WS, `GridWidth` 12288) ([RDA-DATA-00-11.md](../evidence/RDA-DATA-00-11.md) lines 660-672).

| field | 117 | 1800 | consequence for a port |
|---|---|---|---|
| `Version` | 2 (145/145) | 2 | must stay 2 (§4.2) |
| `GridWidth`/`GridHeight` | `32 × MapSize` | 12288 for 384 WS | same rule |
| `NodeSize` / `UnitScale` | 32 / 0.03125 | 32 / 0.03125 | same |
| `PageSize` / `TintPageSize` | 512 / 512 | 512 / 512 | same |
| `NodesPerMeshCluster` | 32 | 32 | same |
| `MinMeshLevel` | 2 | 2 | must stay 2 (§4.4) |
| `MaxMeshLevel` | **12** (145/145) | absent (default 8) | 117-only; 1800 reads it if present |
| **`MaterialMapWidth`** | **`GridWidth / 4`** (2,560 at `GridWidth` 10,240) | **`GridWidth / 16`** (768 at 12,288) | **4× denser in 117**; drives `MaterialIDs2`/`MaterialAlphas2` lengths (§4.3) |
| `MaterialIDBlockSize` | 2 | 2 | same |
| `GritMapWidth/Height` | `GridWidth / 16` | `GridWidth / 16` (768) | same rule |
| **`TintMapWidth`/`TintMapHeight`** | **absent 145/145** | **present** (1536 = `GridWidth / 8`) | 1800 reader gets the int32 default; 117 binary has no lookup for the names at all |
| **`TintsMap`** | **absent 145/145** | present (384×384, 4 int16/texel) | 1800 has no island-wide tint raster from a 117 island |
| **`SlushMap`** | **absent 145/145** | present (192×192) | 1800 declares it but `BlendTerrainSlush` has no caller, so it is not drawn anyway ([ENGINE-TERRAIN-SURFACE.md](../anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) §5.4 line 515) |
| `MaterialSetFileName` | present 145/145 (a 117 path) | **203 of 301** declare a 1800 path; 98 have the attribute absent ([AUDIT-MATERIALS.md](../anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) §3) | a 117 material set does not exist in 1800 and vice versa |
| `NumMaterialCoverageLevels` | 4 (144) / 3 (1) | absent | 117-only |
| `CoarseDisplacementMap` | present 145/145 | absent | 117-only |
| `Fog` (root attribute) | present (8,192 B) | absent | 117-only |
| `NodeSizeWS` | per level, not a `Terrain` attribute | `Terrain/NodeSizeWS` = 1 **and** per level | 1800 recomputes it (§4.3), so the 117 placement is tolerated |
| `AllNormalMapLevels/BaseTextureData` | **absent** | present (384×384) | 1800-only |
| `TintMapLevels/BaseTextureData` | present | **absent** | 117-only |
| `Levels/None/HasMeshArray` | 1,385/1,385 levels | present | same rule |
| `.tmc` `GroundObjects` | **empty on every sampled page** | carries batches | 117 ships no ground objects on mesh pages |

The four `TintsMap`/`SlushMap`/`TintMapWidth`/`TintMapHeight` absences are not a data-only change: the
**117 binary has no FNV-1a32 lookup for any of the four names** (0 hits over 396,163,064 B,
[10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4.2). So a 1800 island's tint raster would be ignored by 117, not
misread.

**What 1800 does without them** (INFERRED, from the reader + bindings): `TintMapWidth`/`TintMapHeight`
land on int32 fields at defaults; `TintsMap` and `SlushMap` are 2-D map children read by
`FUN_141e0e820` into `CTerrainIsland+0x1f8`/`+0x248`, and the island-wide tint texture
`cTerrainTintTex` has a **1×1 fallback** created once by `CreateTerrainMaterialGlobalBindings`
`0x141eb7590` ([TINT-COMPOSITION.md](../anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) line 318). So the island
still renders, with a constant island-wide tint instead of a baked one. The per-node tint pages
(`TintMapLevels` + `tintmaps/*.dds`) are present in 117 and are what the shader actually samples per
node, so most of the tint survives.

### 5.2 The pages themselves are portable

| artifact | 117 | 1800 | portable? |
|---|---|---|---|
| `.a7m` container | RDA V2.2, 792 B header, 2 members | same | **yes**, same container |
| `.tmc` mesh page | FileDB v3, 1,024 chunks, `Meshes/{width,height,map}`, `Vertices`/`Indices`/`UsedMaterialBits` | same, plus `GroundObjects` content | **structurally yes**; `GroundObjects` differ |
| `.ctt` height page | `_CTT` + zlib + FileDB, **27 elements, 0 differences** vs 1800 | same | **yes** ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §4.3) |
| tint `.dds` | 512×512 DXT1, 131,200 B, every level | same page size | **yes** |
| `.a7me` | `<AnnoEditorLevel>` v4 | v3 | text, transformable |
| `.a7minfo` | FileDB v3, 145/145 | mixed v1/v3 | reader-level difference, not a content difference |
| `.a7t` | RDA V2.2, one `gamedata.data` | same | yes as a container; the gameplay document inside is not |

The project's writer re-encodes both schemas **byte-identically** (7 documents across both games,
[17-PORT-TOOLING.md](ANNO117-17-PORT-TOOLING.md)), so nothing in the container or the FileDB layer blocks a
transform.

### 5.3 The non-document content a port needs

| dependency | 117 | 1800 | port consequence |
|---|---|---|---|
| material set | `data/base/graphics/library/environment/material_sets/<x>.xml` (18 files) | `data/config/engine/material_sets/…` | a 117 island names a set that does not exist in 1800 (and vice versa) |
| ambient | `data/base/config/engine/ambientsettings/<name>.xml` (101 docs, flat) | `data/config/engine/ambientsettings/local/<name>.xml` | path table differs; `GlobalAmbientName` will not resolve |
| prop set | `data/base/config/engine/prop_sets.xml` | `data/config/engine/prop_sets/prop_sets.xml` | differs |
| prop descriptor | **`.cfg`** (`PropGrid/FileNames`) | **`.prp`** (70/71) + `.brp` (1) | the descriptor format is not interchangeable by path alone; whether 117's `.cfg` *is* 1800's `.prp` under another name is **UNKNOWN** ([04-ISLANDS.md](ANNO117-04-ISLANDS.md) §7, [10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4.3) |
| horizon islands | `.cfg` (`HorizonIslands` on 32 `MapTemplate` records, 720 `HorizonIslandFile` entries) | `HorizonIslands` count in `assets.xml`: **0** | 117-only |
| ground objects | none | `.tmc` `GroundObjects` batches | 117 loses them; 1800 ships them |

---

## 6. Verdict per direction

### 6.1 117 → 1800 — **document transform + a registration record** (not a file copy, not a rebuild)

What can be copied unchanged: the `.a7m` container, every `.tmc` page, every `.ctt` page, every tint
`.dds` page, the `.a7me` (text).

What must be transformed: `rd3d.data` — add `TintMapWidth`/`TintMapHeight` (or accept the defaults and
lose the island-wide tint), decide on `TintsMap`/`SlushMap` (both may be omitted: `SlushMap` is not
drawn, `TintsMap` falls back to 1×1), and re-point `MaterialSetFileName` at a 1800 material set. The
`MaterialMapWidth` ratio (117 `GridWidth/4` vs 1800 `GridWidth/16`) is self-describing, so it need not
change — but if it is kept, the material map is 4× denser than any 1800 island, and `MaterialIDs2`
lengths must match whatever `MaterialMapWidth` the header states (§4.3).

What must be added: a `RandomIsland` record (or a `MapFilePath` in a `.a7tinfo`) naming the new `.a7m`
path. **Placement alone is not enough** — §1.1 and §2.5.

What must be replaced: the prop descriptors (`.cfg` → `.prp`), the ambient name, the prop set, the
material set.

### 6.2 1800 → 117 — **content rebuild**

The 117 reader requires fields 1800 does not carry (`MaxMeshLevel`, `MaterialSetFileName` on 145/145,
`NumMaterialCoverageLevels`, `CoarseDisplacementMap`, `Fog`) and its binary has no lookup for fields
1800 does carry. The `MaterialMapWidth` density differs by 4×, so `MaterialIDs2`/`MaterialAlphas2` must
be re-baked at the 117 ratio; the mesh-level ladder must be re-derived against `MaxMeshLevel = 12`; the
material set, ambient, prop set and prop descriptors must be 117 ones. The pages (`.tmc`/`.ctt`/tint
`.dds`) can be reused, which is what keeps this short of "rebuild from heightmap" — but the documents
that index them cannot be transformed field-by-field without re-baking the material map.

Plus a registration record: a `RandomIsland` entry (with a GUID from the safe range
1,337,471,142–2,147,483,647, per [20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md)) or a `MapFilePath` in
a 117 province template.

### 6.3 Neither direction is **not possible**

Both are mechanically possible: the container is identical, the page formats are identical, the FileDB
writer round-trips both schemas byte-identically, and both engines resolve an island from a path string
that a mod can supply. What is *not* possible is a **file copy**: in both directions the `.a7m`'s
`rd3d.data` is a different schema, and in both directions a registration record must exist.

Placement and registration are separable, and the order matters:

- **registration** = a record that names a `.a7m` path (`RandomIsland/FilePath`, `.a7tinfo`
  `MapFilePath`, or `MapTemplate.IslandFilename`);
- **placement** = the file existing at that path — by shipping it under `data/<name>/…`, or (1800, and
  the 117 `.lnk` form of §1.5) by redirecting a registered path at it.

A mod that only does placement adds nothing; a mod that only does registration produces a dangling path
(which retail 117 itself has one of, §1.2). Both are needed, and neither is a conversion.

### 6.4 The four failure modes, ranked by evidence

| failure | mechanism | status |
|---|---|---|
| **invisible: no registration record** | the `.a7m` is shipped but no `RandomIsland`/`MapFilePath` names it, so nothing ever asks for it | **proven mechanism** (§1.2: 139/145 of 117's own islands are named; the 6 unnamed ones are the only ones not explained) |
| **invisible: a `.lnk` whose target is missing** | the registered path still resolves, but to nothing — the redirect is a delete primitive (§1.5) | **proven format, effect INFERRED** |
| **invisible: `MinMeshLevel` / page ladder** | L0/L1 placeholders presented as real geometry | **INFERRED** (§4.4) |
| **refused: `Terrain/Version ≠ 2`** | header read aborts | **proven** (§4.2) |
| **crash: internal size mismatch** | `MaterialIDs2`/`MaterialAlphas2`/`CoarseHeightMap`/`Levels` lengths vs the derived sizes | **proven derivation, crash untested** (§4.3) |

Not found: any per-island checksum, any GUID range check inside the engine, any `.a7minfo`↔`.a7m`
cross-check. Those are absences in the paths examined, not proofs.

---

## 7. Evidence index

| claim | source |
|---|---|
| 117 index flat, `FileTree`/`PathMap` empty | [02-INDEX.md](ANNO117-02-INDEX.md) lines 660-662 |
| 1800 `FileTree` 1,048,916 entries, 0 duplicates | [ENGINE-BOOT-ORDER.md](../anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) §3 |
| 1800 mod overlay before trie | ENGINE-BOOT-ORDER §6 lines 513-526 |
| 117 mods = per-path overlay, `maindata` only | [08-MODS.md](ANNO117-08-MODS.md) §1 lines 89-91 |
| 117: 74 `RandomIsland`, 38 `MapTemplate` (16 enlarged), 65 `Island`, 12+12 `IslandFilename` | regex over all 42,359 assets of the extracted `assets.xml` (`island_reg.py`, `island_assets.py`) |
| 1800: 187 `RandomIsland`, 67 `MapTemplate` (10 enlarged), 52 `Island`, 0 `IslandFilename` | same over all 96,102 assets |
| `Template=Island` has no path (65/65, 52/52) | `island_assets.py` field-presence count |
| 117: 21/51 `.a7tinfo` with `MapFilePath`, 21/51 `RandomIslandConfig` | `tinfo_scan.py`, 51/51 files |
| 117: 139/145 islands named; 6 unnamed; 1 named path unshipped | `registration_cover.py` |
| 1800: 187/187 `RandomIsland` paths exist; 187 of the 301 `.a7minfo`-paired `.a7m` | same script against `a7m1800.list` |
| 1800 island load path `…a7m\|rd3d.data`, 420 lines | `Documents\Anno 1800\log\…2026-11-06-23-04-51.log` lines 73-139 |
| 117 missing-file log class | `Documents\Anno 117 - Pax Romana\log\…2026-11-07-14-21-58.log` line 49 |
| 117 `island_not_found.a7m` literal | `inventory-117\strings.tsv`, `0x1457c2c10` |
| mod: 8,047 files / 3,355,775,881 B; 5,518 both; 28 vanilla-only `.ctt`; 9 size-differing | `verify_mod.py` vs `index.tsv` |
| mod `.a7minfo` same size, different bytes, 2 `AreaTiles` values | SHA-256 + FileDB v3 attribute diff |
| mod `assets.xml` re-declares an existing GUID with the same values | regex on both the mod's and the vanilla `assets.xml` |
| Kingsgrove: 47 files / 80,083,306 B, `MapTemplate` 2121101, `SessionModerate` 2121100, 20 island elements / 15 distinct vanilla paths | directory walk + `modinfo.json` + `assets.xml` + UTF-16 scan of `kingsgrove.a7tinfo` |
| 117 `.lnk`: 2 plain-text redirects `amb_*_01.xml.lnk` → `…noxml` | file read of both, 58/59 B, under `…\TESTS MODS\-[Misc] AmbientClearView (Ixam97)\data\base\config\engine\ambientsettings\` |
| `Version != 2` aborts the header | [READER-RD3D-HEADER.md](../anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md) §4 |
| derived array sizes and level count | READER-RD3D-HEADER §4.1 lines 292-302 |
| 117: 145/145 field presence, `TintsMap`/`SlushMap`/`TintMap*` absent | [04-ISLANDS.md](ANNO117-04-ISLANDS.md) §3.2 |
| 1800 `moderate_l_01` header values (768/1536/384²/192²/769²) | [RDA-DATA-00-11.md](../evidence/RDA-DATA-00-11.md) lines 660-672 |
| 117 binary has no lookup for the four tint names | [10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4.2 |
| `SlushMap` not drawn | [ENGINE-TERRAIN-SURFACE.md](../anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) §5.4 |
| 1×1 fallback for `cTerrainTintTex` | [TINT-COMPOSITION.md](../anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md) line 318 |
| writer round-trips both schemas byte-identically | [17-PORT-TOOLING.md](ANNO117-17-PORT-TOOLING.md) |
| loader rules (Anno 8/7, `.lnk`, zip, `.cfg`, GUID range) | [20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md) |

---

## 8. Unresolved

1. **The six unnamed 117 islands** (§1.2). Reached by a composed path or a mechanism outside
   `assets.xml`/`.a7tinfo`; not found in the paths examined.
2. **Whether a *new* `RandomIsland` record + a new `.a7m` path actually spawns an island.** No mod on
   this machine does it, and the audit is read-only. The mechanism is proven as the *pool list*; the
   end-to-end spawn is INFERRED.
3. **Whether the 1800 `.lnk` route can register as well as place.** The loader doc says it duplicates
   islands under a different path; **no `.lnk` exists in the 1800 mods folder** (0 files found), and
   the engine's `.lnk` handling was not traced. It cannot remove the need for a registration record.
4. **Whether an `.a7m.lnk` is honoured.** The proven 117 case is `.xml.lnk` → `.noxml` (§1.5); the
   redirect was never exercised (its mod sits in a disabled folder), and no island `.lnk` exists.
5. **Whether this 117 build honours `.lnk` at all.** The two files exist and the author documents the
   behaviour, but they were never loaded here. Loader doc still calls it untested.
6. **Whether 117 supports `.cfg` patching.** Loader doc badges it 1800-only; 117 ships `.cfg` prop
   descriptors, so a 117 port that must change one may have to ship the whole file.
7. **The 117 reader's own defaults.** No 117 function was decompiled for this audit, so whether
   `MaxMeshLevel`, `MaterialSetFileName`, `NumMaterialCoverageLevels`, `CoarseDisplacementMap` and
   `Fog` are required or defaulted is **UNKNOWN**. The 1800 side is known (§4.3).
8. **Whether 1800's `MaterialMapWidth` ratio is a rule or a choice.** 117 is `GridWidth/4` on 145/145;
   1800 is `GridWidth/16` on the one island decoded here. The 1800 population was not swept.
9. **`.a7minfo` read sites.** The 1800 string `.a7minfo` has no xref in the analysed image
   ([ENGINE-SEQUENCE-ISLANDS.md](../anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md) §0); 117's does exist as
   a literal (`0x1457c2e60`) but was not xref-scanned. Who reads `.a7minfo`, and when, is UNKNOWN in
   both games.
10. **`data/*.a7m`, `data/*.a7t`, `data/*.ifo` glob literals** in 117 at `0x14637be50`-`0x14637be80`,
    next to `filewatcher` and tinyxml. They are the only wildcard paths found and would be the signature
    of a directory scan — but they sit in a tooling block, so they are a **lead**, not evidence of pool
    enumeration.
11. **The 28 un-overridden `.ctt` pages** of the 117 example (§2.5) — visual consequence untested.
12. **`ifo_checksum.db` coverage** (10 B, one value) — still UNKNOWN; not per-island as far as the
    format allows.
13. **The 209 1800 `.a7minfo` not parsed here** (v1 / 16-byte footer). Their `MapSize` presence is
    untested; the 92 v3 documents all carry it.

## Later evidence (same day)

Two items above were settled after this document was written.

- **Item 4 (`.cfg` patching on 117) — answered: it exists.** A minimal probe mod in
  `<user>/Anno 117/mods/` shipping `…egypt_decal_mud_edge_01_a.cfg.xml` was loaded and evaluated;
  `mod-loader.log` reports `No matching node for Path "/DeepseekProbeNotPresent"` with the exact
  `.cfg` path and line, then `Patching completed in 0s`. The code path is `FUN_14040c950`
  (`.cfg.xml` at `0x1454a14d0`, `.fc.xml` at `0x1454a1508`, `export.bin.xml` at `0x1454a14e8`).
  Detail: [20-MODLOADER-RULES.md](ANNO117-20-MODLOADER-RULES.md).
- **Item 5 (`.lnk`) — the 117 install does ship examples.** Two plain-text redirects exist in the
  `AmbientClearView` mod (`amb_celtic_01.xml.lnk`), so the format is real in 117; whether this build
  honours them at load, and whether an `.a7m.lnk` works, remain INFERRED.

### Correction: the material raster runs the other way

The table above says `MaterialMapWidth` is 4× larger in 117, which is true of the **field**, but the
**word raster** measured from the documents is 4× *smaller* in 117: `(GridWidth/64)²` ID words
against `(GridWidth/32)²` in 1800 (4,096 vs 16,384 words at `GridWidth` 4096), because
`MaterialMapWidth / ID-words` is 16 in 117 and 2 in 1800. So the 4:1 merge of material cells runs
**1800 → 117**, not 117 → 1800; the reverse direction is a 4× expansion, not a merge. The consequence
for a port is unchanged (IDs are categories and some must be dropped when more than six meet), but
the direction matters and is recorded in [14-PORT-SCHEMA.md](ANNO117-14-PORT-SCHEMA.md) §6.5/§8.
