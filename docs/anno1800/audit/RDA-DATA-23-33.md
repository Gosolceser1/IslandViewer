# RDA `data23.rda` … `data33.rda` — archive audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

**Scope.** The eleven archives `data23.rda` … `data33.rda` under
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`, read member-by-member with the
project's own reader, plus `file.db` resolution through `RdaFileSystem`.

**Tool (not modified, not rebuilt).**

```
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll --archive "<maindata>\dataN.rda"   # member list
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll --db-info "<game>"                 # per-archive live records
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll --find    "<game>" <substring>     # live path resolution
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll "<game>" <island>                  # island bundle + rd3d header
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll --doc-tree / --doc / --doc-attrs <file>
```

**Conventions used below.**

* *members* = directory entries in the RDA (`RdaArchive.Files`); *live* = records `file.db` still
  resolves to (from `--db-info`). Members minus live are copies a later archive supersedes
  (`RdaFileSystem.Merge` overwrites by path in load order, `src/IslandEditor.Formats/Archive/RdaFileSystem.cs`).
* `stored` and `uncompressed` are the reader's `RdaEntry.StoredSize` and `RdaEntry.Size`. **Every one
  of the 85,475 members in these eleven archives reports `Size == StoredSize` and flags `None`**, and
  `stored` accounts for 99.17–99.94 % of each file, so these archives are *stored uncompressed*; the
  remainder is the 792-byte header plus 560-byte directory entries. Compression only appears *inside*
  a member (e.g. `.a7m` sub-entries report `flags Compressed`, `defaultstamp` members start `78 DA`).
* Sizes are bytes. `INFERRED` marks anything not directly printed by the tool or a shipped file.

---

## 1. Summary

| archive | members | live | uncompressed (=stored) | on disk | index+header | dominant content (shipped path) |
|---|---:|---:|---:|---:|---:|---|
| data23 | 1,073 | 978 | 407,586,283 | 408,195,315 | 609,032 | `data/cdlc08` industrial ornaments |
| data24 | 33,071 | 30,767 | 5,824,108,709 | 5,872,876,173 | 48,767,464 | `data/dlc11` + base `data/sessions` island pool + `data/graphics` |
| data25 | 34,072 | 30,517 | 6,150,447,124 | 6,174,416,172 | 23,969,048 | `data/dlc12` + `assetspc.xml` + `camera.xml` |
| data26 | 861 | 805 | 761,105,671 | 761,600,575 | 494,904 | `data/cdlc10` dragon-garden |
| data27 | 6,831 | 6,755 | 1,610,584,973 | 1,616,931,701 | 6,346,728 | `data/cdlc09` + campaign islands + live `templates.xml` |
| data28 | 981 | 951 | 822,322,156 | 822,884,900 | 562,744 | `data/cdlc11` fiesta |
| data29 | 2,204 | 2,174 | 855,346,217 | 856,613,105 | 1,266,888 | `data/cdlc12` park + `colony01_m_05` |
| data30 | 1,504 | 1,481 | 930,531,315 | 931,385,803 | 854,488 | `data/cdlc13` eldritch |
| data31 | 1,473 | 1,443 | 991,449,243 | 992,290,243 | 841,000 | `data/cdlc14` steampunk + live `properties.xml` |
| data32 | 1,612 | 1,589 | 984,500,684 | 985,416,292 | 915,608 | `data/cdlc15` pirate |
| data33 | 1,793 | 1,793 | 987,104,482 | 988,121,770 | 1,017,288 | `data/cdlc16` end + live `assets.xml`/`datasets.xml` |
| **total** | **85,475** | **79,253** | **20,325,086,857** | **20,410,732,049** | | 17.93 % of the 442,067 live paths; 20.41 % of the 100,006,387,261 B of the 38 `.rda` files |

`--db-info` also reports `distinct paths 442,067`, `duplicate paths 0`: `file.db` stores exactly one
live record per path, so a path that appears in several of these archives has exactly one winner.

Combined extension census over all 85,475 members:

| ext | count | bytes | ext | count | bytes |
|---|---:|---:|---|---:|---:|
| `.dds` | 28,668 | 8,794,376,761 | `.prp` | 679 | 676,892 |
| `.ctt` | 19,105 | 1,338,622,424 | `.fc` | 495 | 21,232,708 |
| *(no extension)* | 10,836 | 64,625,927 | `.png` | 300 | 243,109,514 |
| `.tmc` | 8,950 | 1,204,154,216 | `.xml` | 228 | 5,312,584,911 |
| `.bfg` | 6,730 | 321,491,922 | `.a7m` | 99 | 219,887,291 |
| `.rdm` | 4,927 | 263,951,808 | `.a7minfo` | 98 | 365,056 |
| `.ifo` | 1,773 | 14,993,515 | `.a7me` | 70 | 51,792 |
| `.cfg` | 1,497 | 35,343,083 | `.json` | 42 | 929,726,362 |
| `.brp` | 713 | 750,104 | `.bnk` | 30 | 1,485,842,630 |

**Not present in any of the eleven: `.fx`, `.fxh`, `.fxb`, or any `data/shaders/…` path.**
The shader sources and binaries are in `data1.rda` (89 `.fx` / 1,357,107 B, 67 `.fxh` / 927,294 B,
12 `.fxb` / 92,576 B, first entries `data/shaders/binaries/fsr_dx11_fp16.fxb`).

---

## 2. Per-archive records

### data23.rda — cosmetic DLC 08 ("industrial")

* 1,073 members, 407,586,283 B uncompressed, 978 live (95 superseded), file 408,195,315 B.
* Top-level directories (`data/<seg>`):

| dir | members | bytes | dir | members | bytes |
|---|---:|---:|---|---:|---:|
| `data/config` | 18 | 337,247,679 | `data/eoy21` | 2 | 848,684 |
| `data/cdlc08` | 830 | 58,560,531 | | | |
| `data/ui` | 223 | 10,929,389 | | | |

* Extensions: `.dds` 411 / 62,700,920 · `.rdm` 340 / 4,654,254 · `.ifo` 79 / 178,907 · `.bfg` 55 /
  610,376 · `.cfg` 55 / 766,463 · `.brp` 41 / 13,072 · `.prp` 41 / 38,873 · `.fc` 24 / 425,106 ·
  `.xml` 14 / 337,473,515 · *(none)* 7 / 101,949 · `.checksum` 3 / 96 · `.html` 2 / 370,016 ·
  `.dat` 1 / 252,736.
* Largest members: `data/config/export/main/asset/assets.xml` 246,448,240 ·
  `data/config/gui/texts_russian.xml` 10,166,229 · `texts_japanese.xml` 8,616,708 ·
  `texts_korean.xml` 8,382,460 · `texts_german.xml` 8,260,514 · `texts_french.xml` 8,138,325 ·
  `texts_polish.xml` 7,935,244 · `texts_italian.xml` 7,931,222 · `texts_spanish.xml` 7,806,915 ·
  `texts_english.xml` 7,534,063.
* Presence: **no** `sessions/islands`, **no** `data/sound`, **no** shaders, **no** `_gamedata`.
  Graphics = `data/cdlc08/graphics/buildings/ornamental/…` (construction sites, copper pipes,
  railway platform). Identity proof: `data/ui/2kimages/main/assets16/dlc/cosmetic_dlc08/bgr_dlc_cosmetic_industrial_0.dds`.
* Documents decoded:
  1. `data/config/export/main/asset/assets.xml` — 120,461 `<Template>` entries, 787 distinct templates;
     top templates `Text` 22,594, `Audio` 21,384, `AudioText` 14,754. Full asset registry snapshot.
  2. `data/config/gui/texts_english.xml` — 102,004 `<Text>` entries (localisation shipped *inside*
     the DLC archive, not only in `en_us0.rda`).
  3. `data/cdlc08/graphics/buildings/ornamental/construction_const_site/construction_site.cfg` (13,138 B,
     XML) — object render metadata: `RenderPropertyFlags 134348928`, `Center`, `Extent`, `Radius
     1.835134`, `Mass`, `Drag`, `MeshCenter`. This is the per-object `.cfg` the placement code needs.
  4. `data/eoy21/config/game/assets/scenario/config/export/main/asset/assets.xml` (848,652 B) — the
     scenario asset list (`<Template>ScenarioInformationInternal</Template>`), i.e. `eoy21` carries its
     own small asset registry.

### data24.rda — content/update: `dlc11` + base island pool + graphics + sound

* 33,071 members, 5,824,108,709 B, 30,767 live (2,304 superseded), file 5,872,876,173 B.
* Directories: `data/dlc11` 9,589 / 2,750,742,113 · `data/sessions` 11,823 / 1,240,630,104 ·
  `data/graphics` 3,659 / 432,199,800 · `data/config` 27 / 366,826,980 · `data/sound` 28 / 319,833,157 ·
  `data/dlc03` 512 / 199,350,744 · `data/dlc06` 1,670 / 170,109,040 · `data/ui` 3,258 / 145,755,992 ·
  `data/eoy21` 895 / 79,238,058 · `data/cdlc04` 77 / 31,941,928 · `data/dlc08` 176 / 22,776,561 ·
  `data/grand_gallery` 216 / 17,901,597 · `data/dlc09` 208 / 11,086,641 · `data/dlc10` 136 / 7,956,515 ·
  `data/dlc07` 101 / 4,729,242 · `data/dlc02` 96 / 4,694,464 · `data/cdlc06` 110 / 4,389,567 ·
  `data/dlc01` 56 / 4,037,920 · `data/cdlc05` 136 / 2,264,064 · `data/dlc05` 77 / 1,756,512 ·
  `data/infotips` 1 / 1,664,792 · `data/dm` 63 / 1,294,835 · `data/dlc04` 33 / 1,202,696 ·
  `data/cdlc08` 86 / 883,024 · `data/cdlc07` 37 / 841,672 · `data/script` 1 / 691.
* Extensions: `.ctt` 11,208 / 735,126,353 · `.dds` 6,703 / 3,105,956,644 · `.bfg` 5,566 / 274,579,106 ·
  `.tmc` 5,350 / 678,784,472 · *(none)* 2,220 / 17,010,368 · `.rdm` 773 / 76,126,077 · `.cfg` 314 /
  8,346,786 · `.ifo` 305 / 2,267,036 · `.png` 189 / 131,360,028 · `.fc` 69 / 3,958,320 · `.a7minfo` 63 /
  208,808 · `.a7m` 63 / 96,468,778 · `.brp` 61 / 80,952 · `.a7me` 51 / 33,048 · `.prp` 50 / 50,068 ·
  `.xml` 32 / 458,360,441 · `.lua` 10 · `.rdp` 9 · `.json` 7 / 98,359,742 · `.bnk` 6 / 129,558,154 ·
  `.txt` 6 · `.wem` 2 · `.html` 2 · `.dat` 1 · `.a7te` 1 · `.a7t` 1 / 2,441,522 · `.a7tinfo` 1.
* Largest: `assets.xml` 268,012,739 · `data/sound/generatedsoundbanks/windows/soundbanksinfo.json`
  95,014,124 · `soundbanksinfo.xml` 86,647,166 · `2949497804.bnk` 85,845,631 ·
  `data/dlc03/graphics/props/terrain_props/vegetation/ice/giant_ice_elements/giant_ice_element_02.bfg`
  36,160,280 · `giant_ice_element_01.bfg` 23,701,256 · `data/graphics/props/shared_textures/prop_atlas_4k_norm_0.dds`,
  `…_metal_0.dds`, `…_diff_0.dds` 22,369,796 each · `2216599767.bnk` 14,827,703.
* Presence: **islands yes** — `data/sessions/islands` 11,823 members / 1,240,630,104 B, 63 `.a7m`
  (56 of which are the *live* copy); `_gamedata` 20,203 members / 2,049,445,873 B; graphics 9,091
  members / 2,820,933,240 B; sound yes; shaders no.
* Documents decoded:
  1. `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7minfo` (`--doc-tree`, 6,248 B) —
     FileDB document: `MapSource → SourceMap "data\sessions\islands\pool\colony01\colony01_l_01\colony01_l_01.a7me"`,
     `Version/VersionList` (9 `{FileTypeName, FileVersion}` pairs), `ObjectMetaInfo/SlotObjects` with
     **65** `{ObjectId, ObjectGuid, Position}` records, `ActiveMapGrid {x=40, y=40, bits=320}`,
     `ActiveMapRect`, `Regions`, `Nuggets`, `NuggetsMasks`, `TerrainSettings`, `ObjectGroups`,
     `CameraSequences`, `ObjectLabels`, `SessionSettings`, `EditorFile`. This is the island's placed-object
     manifest, not its geometry.
  2. `data/config/engine/ambientsettings/global/new_global_ambient.xml` (1,369 B) — `GlobalAmbientInfo`
     with `AmbientGraph` and `DiffuseGraph` arrays of `{t, c.r, c.g, c.b, c.a}`. Light/ambient input.
  3. `data/config/engine/unit_scales/unit_scales.xml` (5,983 B) — `UnitScale` rows
     (`Name Inhabitants`, `ScaleStart 2.000`, `ScaleEnd 1.3`, `DistanceStart 60`, `DistanceEnd 15`,
     plus per-pack `Path` roots). data24's copy is superseded (data25 6,037 B, data26 6,080 B live).
  4. `data/config/engine/prop_sets/prop_sets.xml` (55,259 B) — `PropSets/GroundTypes` (`All`, `None`,
     `Grass`, `Bushes`, …). The vegetation prop-set registry the island `VegetationPropSetName` resolves
     against. Live copy is data25's (61,715 B).

### data25.rda — content/update: `dlc12` + PC asset overrides + camera

* 34,072 members, 6,150,447,124 B, 30,517 live (3,555 superseded), file 6,174,416,172 B.
* Directories: `data/dlc12` 24,764 / 3,801,476,467 · `data/config` 32 / 629,122,703 ·
  `data/eoy21` 503 / 479,996,145 · `data/sound` 25 / 421,221,891 · `data/graphics` 367 / 211,400,299 ·
  `data/cdlc09` 858 / 204,198,801 · `data/ui` 6,623 / 167,906,672 · `data/dlc11` 373 / 78,198,027 ·
  `data/sessions` 68 / 51,002,680 · `data/dlc10` 155 / 38,422,189 · `data/dlc06` 5 / 25,809,095 ·
  `data/cdlc07` 71 / 21,244,806 · `data/cdlc06` 10 / 10,002,168 · `data/grand_gallery` 189 / 3,314,585 ·
  `data/dlc08` 8 / 3,013,148 · `data/infotips` 1 / 1,911,264 · `data/dlc07` 12 · `data/dlc09` 7 ·
  `data/dlc03` 1.
* Extensions: `.dds` 14,901 / 3,654,196,336 · `.ctt` 7,392 / 562,566,591 · *(none)* 5,344 / 25,694,612 ·
  `.tmc` 3,404 / 495,636,008 · `.rdm` 1,097 / 119,052,052 · `.ifo` 437 · `.cfg` 386 / 8,905,744 ·
  `.bfg` 376 / 19,246,968 · `.brp` 153 · `.fc` 151 / 9,932,857 · `.prp` 145 · `.png` 89 / 85,714,860 ·
  `.xml` 33 / 724,021,439 · `.a7m` 29 / 87,834,279 · `.a7minfo` 28 · `.a7me` 16 · `.a7tinfo` 15 ·
  `.a7t` 15 / 17,760,289 · `.a7te` 15 · `.lua` 11 · `.json` 7 / 101,212,979 · `.bnk` 6 / 225,967,970 ·
  `.txt` 6 · `.html` 2 · `.db` 1 / 22,576 · `.dat` 1 · `.bin` 1 / 1,911,264.
* Largest: `assets.xml` 281,104,265 · **`data/config/export/main/asset/assetspc.xml` 243,712,968** ·
  `2949497804.bnk` 99,749,342 · `soundbanksinfo.json` 96,930,015 · `soundbanksinfo.xml` 88,356,026 ·
  `626315635.bnk` 82,280,101 · `1420252963.bnk` 25,751,588 ·
  `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` 23,363,037 ·
  `3rd_party_06_diff_0.dds` / `prop_atlas_4k_diff_0.dds` 22,369,796.
* Presence: islands 68 members (29 `.a7m`, 26 live) · graphics 5,618 / 2,205,349,333 B · sound yes ·
  `_gamedata` 21,445 / 2,611,842,372 B · shaders no.
* Documents decoded:
  1. `data/config/game/camera.xml` (6,563 B, XML) — the **only** copy in the whole install
     (`--find camera.xml` → 6,563 B). `<Normal><Presets>` ladder `Preset ID="-1" … ID="14"` with
     `Height`, `Pitch 0.875`, `MinPitch -0.375`, `MaxPitch 1.40`, `Fov 0.675 → 0.50`,
     `EdgeScrollingSpeed`, `GamepadPanningSpeed`; header comment warns that campaign movies end on
     zoom IDs 9 (`<normal>`) and 2 (`<simple>`). This is the shipped camera preset source.
  2. `data/config/export/main/asset/assetspc.xml` (243,712,968 B) — second full asset registry
     (`<AssetList>`), PC-specific. Only in data25.
  3. `data/eoy21/sessions/islands/pool/ggj_l_01/ggj_l_01.a7minfo` (`--doc-tree`, 4,424 B) — same
     FileDB layout as data24's island info; `SourceMap(110)`. The island is the live `ggj_l_01.a7m`
     (4,178,801 B, 2,914,800 B gamedata + 13,132,288 B rd3d).
  4. `data/config/engine/animations.db` (22,576 B, binary, magic `DA 01 00 00 DA 21 90 D3`) — animation
     database, not FileDB.

### data26.rda — cosmetic DLC 10 ("dragon_garden") + scenario03 island

* 861 members, 761,105,671 B, 805 live (56 superseded), file 761,600,575 B.
* Directories: `data/config` 19 / 383,612,586 · `data/sound` 6 / 290,192,240 · `data/cdlc10` 689 /
  64,136,227 · `data/ui` 129 / 10,008,796 · `data/dlc11` 7 / 8,422,063 · `data/infotips` 1 / 1,912,376 ·
  `data/eoy21` 2 · `data/dlc10` 2 · `data/dlc12` 2 · `data/cdlc09` 4.
* Extensions: `.dds` 427 / 69,719,052 · `.rdm` 173 / 2,431,206 · `.ifo` 61 · `.bfg` 45 / 734,632 ·
  `.cfg` 45 / 888,588 · `.prp` 21 · `.xml` 21 / 476,913,949 · `.brp` 21 · `.fc` 17 · *(none)* 12 ·
  `.checksum` 7 · `.png` 3 / 3,679,881 · `.json` 2 / 98,773,932 · `.txt` 1 · `.a7minfo` 1 ·
  `.bnk` 1 / 100,159,682 · `.a7m` 1 / 3,881,678 · `.dat` 1 · `.bin` 1.
* Largest: `assets.xml` 282,589,392 · `2949497804.bnk` 100,159,682 · `soundbanksinfo.json` 96,929,212 ·
  `soundbanksinfo.xml` 88,354,984 · `texts_russian.xml` 11,180,819 · `texts_japanese.xml` 9,480,532 ·
  `texts_korean.xml` 9,239,694 · `texts_german.xml` 9,089,625 · `texts_french.xml` 8,967,201 ·
  `texts_polish.xml` 8,745,695.
* Presence: islands 5 members — the **single live** `data/dlc11/scenario03/sessions/islands/pool/scenario03_l_04/scenario03_l_04.a7m`
  (3,881,678 B) · graphics 693 / 64,292,664 B · sound yes · shaders no.
* Documents decoded:
  1. `data/config/engine/unit_scales/unit_scales.xml` (6,080 B) — **the live copy** (`--find` → 6,080).
  2. `data/sound/generatedsoundbanks/windows/soundbanksinfo.json` (96,929,212 B) — Wwise 12/135 bank
     index; `RootPaths.ProjectRoot "D:\Projects\Anno7\Game\Tools\WwiseSoundSolution\Anno1800\"`
     (build path recorded in the shipped file).
  3. `data/dlc11/scenario03/sessions/islands/pool/scenario03_l_04/scenario03_l_04.a7minfo`
     (`--doc-tree`, 5,120 B) — `SourceMap(160)`; same `VersionList`/`ObjectMetaInfo`/`ActiveMapGrid`
     structure.
  4. `data/config/export/main/asset/assets.xml` — 138,021 `<Template>` entries, 887 distinct.

### data27.rda — content/update: `cdlc09` + campaign islands + live `templates.xml`

* 6,831 members, 1,610,584,973 B, 6,755 live (76 superseded), file 1,616,931,701 B.
* Directories: `data/config` 44 / 391,565,340 · `data/sound` 23 / 367,649,394 · `data/cdlc09` 1,163 /
  209,215,502 · `data/ui` 3,505 / 185,893,772 · `data/sessions` 769 / 103,009,325 · `data/dlc12` 139 /
  78,889,842 · `data/cdlc04` 60 / 78,840,301 · `data/jp` 365 / 66,781,636 · `data/dlc06` 42 /
  29,594,755 · `data/dlc11` 111 / 27,118,384 · `data/graphics` 315 / 23,645,668 · `data/dlc03` 77 /
  16,476,640 · `data/dlc10` 46 / 11,441,142 · `data/eoy21` 25 / 8,489,266 · `data/dlc09` 19 ·
  `data/dm` 3 · `data/infotips` 1 · `data/grand_gallery` 70 · `data/cdlc06` 11 · `data/dlc08` 6 ·
  `data/dlc01` 7 · `data/dlc05` 5 · `data/cdlc07` 6 · `data/cdlc05` 13 · `data/dlc02` 6.
* Extensions: *(none)* 3,218 / 21,168,824 · `.dds` 1,414 / 651,823,829 · `.ctt` 505 / 40,929,480 ·
  `.rdm` 365 / 12,707,459 · `.cfg` 244 / 7,462,497 · `.ifo` 239 / 3,327,552 · `.bfg` 236 / 16,511,472 ·
  `.tmc` 196 / 29,733,736 · `.brp` 125 · `.prp` 110 · `.fc` 68 / 2,532,407 · `.xml` 24 / 486,318,381 ·
  `.rdp` 16 / 2,825,111 · `.png` 16 / 19,655,227 · `.txt` 7 · `.json` 6 / 100,720,608 · `.bnk` 5 /
  173,043,165 · `.a7minfo` 5 · `.a7m` 5 / 29,497,559 · `.portraitcamright` 4 · `.a7me` 3 · `.html` 2 ·
  `.portraitcamleft` 2 · `.a7tinfo` 2 · `.a7t` 2 / 6,942,967 · `.a7te` 1 · `.bin` 1 · `.ini` 1 ·
  `.ani` 1 · `.dat` 1.
* Largest: `assets.xml` 287,917,921 · `2949497804.bnk` 100,675,669 · `soundbanksinfo.json` 96,891,748 ·
  `soundbanksinfo.xml` 88,315,085 · `3315413841.bnk` 47,654,411 ·
  `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` 23,235,009 ·
  `data/jp/graphics/buildings/public/monument_01/monument_01_05/maps/monument_01_05_e_diff_0.dds`
  22,369,796 · `data/ui/studio/atlases/icons_3dicons_0.dds` 22,369,796 ·
  `monument_02_light_0.dds` 19,661,124 · `2216599767.bnk` 14,831,137.
* Presence: islands 889 members (5 `.a7m`, all live) incl. the **campaign** islands
  `data/sessions/islands/campaign/moderate/chapter01/…` · graphics 2,286 / 470,479,568 B · sound yes ·
  `_gamedata` 876 / 152,036,546 B · shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/templates.xml` (1,446,449 B) — **the live template schema**
     (`--find templates.xml` → 1,446,449; `SequenceCore "<game>" …` prints `templates.xml archive 27`).
     `<Templates><Group><Name>Actions</Name><Template><Name>ActionAddGoodsToItemContainer</Name>…`
     This is the schema the asset registry (`assets.xml`) is typed against.
  2. `data/config/defaultstamp/the_old_world/default/marketplace` (314 B, zlib `78 DA`, inflates to
     1,616 B FileDB) — `RailwayInfos/StreetInfo` rows; per-building default street layout. 16 such
     files in data27 (`data/config/defaultstamp/{the_old_world,the_new_world,the_arctic,enbesa}/default/…`).
  3. `data/sessions/islands/campaign/moderate/chapter01/campaign_moderate_player01_01/campaign_moderate_player01_01.a7minfo`
     (`--doc-tree`, 5,776 B) — `SourceMap(228)`; live bundle 3,100,184 B.
  4. `data/config/export/main/asset/assets.xml` — 141,266 `<Template>` entries, 900 distinct.

### data28.rda — cosmetic DLC 11 ("fiesta")

* 981 members, 822,322,156 B, 951 live (30 superseded), file 822,884,900 B.
* Directories: `data/config` 15 / 389,947,215 · `data/sound` 8 / 291,258,396 · `data/cdlc11` 744 /
  122,580,735 · `data/ui` 200 / 11,975,969 · `data/dm` 3 / 3,633,644 · `data/infotips` 1 / 1,983,560 ·
  `data/dlc11` 2 / 892,773 · `data/graphics` 8 / 49,864.
* Extensions: `.dds` 555 / 132,041,484 · `.rdm` 177 / 3,337,243 · `.ifo` 59 · `.bfg` 52 / 822,872 ·
  `.cfg` 52 / 672,482 · `.fc` 28 / 1,037,067 · `.xml` 16 / 480,577,465 · `.brp` 12 · `.prp` 12 ·
  *(none)* 8 · `.wem` 2 / 588,728 · `.json` 2 / 98,751,200 · `.checksum` 2 · `.txt` 1 · `.dat` 1 ·
  `.bnk` 1 / 100,679,626 · `.bin` 1.
* Largest: `assets.xml` 288,129,704 · `2949497804.bnk` 100,679,626 · `soundbanksinfo.json` 96,896,534 ·
  `soundbanksinfo.xml` 88,319,343 · `texts_russian.xml` 11,435,867 · `texts_japanese.xml` 9,694,552 ·
  `texts_korean.xml` 9,449,276 · `texts_german.xml` 9,297,007 · `texts_french.xml` 9,175,660 ·
  `texts_polish.xml` 8,949,007.
* Presence: **no islands**, graphics 755 / 126,264,243 B, sound yes, shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/datasets.xml` (561,628 B) — `<DataSets><Group><Name>Global</Name>
     <DataSet><Name>AchievementCategory</Name><Id>251</Id><Items>…`. First of six cumulative copies.
  2. `data/cdlc11/graphics/buildings/ornamental/bench/bench_01.cfg` (7,746 B) — `RenderPropertyFlags
     134348928`, `Extent 1.3/1.3/1.3`, `Radius 2.251666`.
  3. `data/config/export/main/asset/assets.xml` — 141,357 entries, 901 distinct.
  4. `data/sound/generatedsoundbanks/windows/soundbanksinfo.json` 96,896,534 B (Wwise index).

### data29.rda — cosmetic DLC 12 ("park") + one base island

* 2,204 members, 855,346,217 B, 2,174 live (30 superseded), file 856,613,105 B.
* Directories: `data/config` 17 / 393,437,637 · `data/sound` 18 / 334,000,506 · `data/cdlc12` 1,949 /
  108,304,577 · `data/ui` 209 / 10,462,855 · `data/sessions` 8 / 7,140,287 · `data/infotips` 1 /
  1,983,560 · `data/cdlc11` 2 / 16,795.
* Extensions: `.dds` 948 / 105,671,568 · `.rdm` 451 / 10,139,033 · `.ifo` 175 · `.bfg` 148 / 1,937,776 ·
  `.cfg` 147 / 1,873,744 · `.prp` 123 · `.brp` 123 · `.fc` 29 / 622,137 · *(none)* 19 · `.xml` 19 /
  450,745,654 · `.txt` 5 · `.json` 5 / 66,808,825 · `.bnk` 4 / 207,302,914 · `.png` 3 / 2,699,518 ·
  `.dat` 1 · `.bin` 1 · `.checksum` 1 · `.a7minfo` 1 · `.a7m` 1 / 2,204,997.
* Largest: `assets.xml` 288,432,696 · `2949497804.bnk` 109,277,651 · `626315635.bnk` 85,520,801 ·
  `soundbanksinfo.json` 62,643,060 · `soundbanksinfo.xml` 53,969,289 · `262733697.bnk` 12,455,155 ·
  `texts_russian.xml` 11,451,355 · `texts_japanese.xml` 9,706,908 · `texts_korean.xml` 9,461,540 ·
  `texts_german.xml` 9,308,343.
* Presence: islands 8 members, **one** `.a7m` —
  `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7m` (2,204,997 B) — and it is the
  live copy. Graphics 1,951 / 108,321,372 B. Sound yes. Shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/properties-toolone.xml` (3,059,598 B) — `<Properties><ToolOneVersion>10</ToolOneVersion>`
     with `ValueDefinition` types (`Vector`, `Asset`, …). Superseded by data31's 3,060,022 B copy.
  2. `data/config/street/ornamentlake_var.txt` (183 B, text) — street/ornament variant table
     (`S <id> <from> <to> <weight>`), e.g. `S 2 24 2 1`.
  3. `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7minfo` (`--doc-tree`, 5,104 B) —
     `SourceMap(136)`; same island metadata layout.
  4. `data/config/export/main/asset/assets.xml` — 141,511 entries, 900 distinct.

### data30.rda — cosmetic DLC 13 ("eldritch")

* 1,504 members, 930,531,315 B, 1,481 live (23 superseded), file 931,385,803 B.
* Directories: `data/config` 15 / 390,639,118 · `data/cdlc13` 1,357 / 291,926,394 · `data/sound` 8 /
  233,120,543 · `data/ui` 123 / 12,861,436 · `data/infotips` 1 / 1,983,824.
* Extensions: `.dds` 1,053 / 292,059,724 · `.rdm` 225 / 9,844,588 · `.ifo` 52 · `.bfg` 43 / 913,928 ·
  `.cfg` 43 / 891,228 · `.fc` 26 / 836,737 · `.prp` 19 · `.brp` 19 · `.xml` 16 / 446,030,229 ·
  `.json` 3 / 64,512,975 · `.txt` 1 · `.bnk` 1 / 111,615,732 · `.dat` 1 · `.checksum` 1 · `.bin` 1.
* Largest: `assets.xml` 288,621,283 · `2949497804.bnk` 111,615,732 · `soundbanksinfo.json` 62,531,866 ·
  `soundbanksinfo.xml` 53,865,541 · `texts_russian.xml` 11,459,627 · `texts_japanese.xml` 9,714,087 ·
  `texts_korean.xml` 9,468,240 · `texts_german.xml` 9,314,564 · `texts_french.xml` 9,193,416 ·
  `texts_polish.xml` 8,966,130.
* Presence: **no islands**, graphics 1,357 / 291,926,394 B, sound yes, shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/datasets.xml` (562,112 B) — cumulative copy #3.
  2. `data/cdlc13/graphics/buildings/ornamental/bench/bench.cfg` (1,865 B) — `Extent 0.5/0.290894/0.5`,
     `Radius 0.764604`; the small-object `.cfg` variant.
  3. `data/infotips/export.bin` (1,983,824 B) — **the live copy** (`--find` → 1,983,824; data30's size).
  4. `data/config/export/main/asset/assets.xml` — 141,595 entries, 900 distinct.

### data31.rda — cosmetic DLC 14 ("steampunk") + live `properties.xml`

* 1,473 members, 991,449,243 B, 1,443 live (30 superseded), file 992,290,243 B.
* Directories: `data/config` 20 / 395,119,744 · `data/sound` 12 / 306,271,217 · `data/cdlc14` 1,260 /
  268,913,625 · `data/ui` 140 / 12,025,378 · `data/cdlc13` 39 / 8,226,288 · `data/dlc11` 2 / 892,991.
* Extensions: `.dds` 886 / 270,928,684 · `.rdm` 342 / 14,286,231 · `.ifo` 63 · `.bfg` 62 / 2,070,456 ·
  `.cfg` 62 / 1,105,872 · `.xml` 20 / 485,565,945 · `.fc` 18 · `.json` 4 / 99,151,107 · `.checksum` 3 ·
  `.bnk` 2 / 115,257,191 · `.brp` 2 · `.html` 2 / 535,674 · `.prp` 2 · `.txt` 2 · *(none)* 1 ·
  `.rdp` 1 / 20,205 · `.dat` 1 / 302,240.
* Largest: `assets.xml` 288,822,078 · `2949497804.bnk` 115,208,096 · `soundbanksinfo.json` 97,097,450 ·
  `soundbanksinfo.xml` 88,498,745 · `texts_russian.xml` 11,465,373 · `texts_japanese.xml` 9,719,149 ·
  `texts_korean.xml` 9,473,316 · `texts_german.xml` 9,319,286 · `texts_french.xml` 9,198,318 ·
  `texts_polish.xml` 8,970,672.
* Presence: **no islands**, graphics 1,299 / 277,139,913 B, sound yes, shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/properties.xml` (629,867 B) — **the live property schema**
     (`--find` → 629,867; `SequenceCore` prints `properties.xml archive 31`). `<Properties><Groups>…
     <DefaultContainerValues><AudioTextPool>…`.
  2. `data/cdlc14/graphics/buildings/ornamental/aquarium/anim/aquarium_work.rdm` (18,654 B, magic
     `52 44 4D 01` = `RDM\x01`) — render-mesh chunk with an animation payload.
  3. `data/config/export/main/asset/datasets.xml` (562,318 B) — cumulative copy #4.
  4. `data/config/export/main/asset/assets.xml` — 141,688 entries, 900 distinct.

### data32.rda — cosmetic DLC 15 ("pirate")

* 1,612 members, 984,500,684 B, 1,589 live (23 superseded), file 985,416,292 B.
* Directories: `data/config` 17 / 391,714,304 · `data/sound` 7 / 311,010,999 · `data/cdlc15` 1,450 /
  270,034,544 · `data/ui` 130 / 11,648,604 · `data/cdlc14` 4 / 86,005 · `data/dlc12` 4 / 6,228.
* Extensions: `.dds` 698 / 271,833,000 · `.rdm` 473 / 4,891,751 · `.ifo` 128 · `.prp` 73 · `.brp` 72 ·
  `.cfg` 56 / 1,664,961 · `.bfg` 54 / 1,875,616 · `.fc` 27 / 826,910 · `.xml` 15 / 482,112,998 ·
  *(none)* 7 · `.json` 2 / 100,027,840 · `.html` 2 / 551,596 · `.dat` 1 · `.wem` 1 / 198,678 ·
  `.txt` 1 · `.checksum` 1 · `.bnk` 1 / 118,140,217.
* Largest: `assets.xml` 289,027,528 · `2949497804.bnk` 118,140,217 · `soundbanksinfo.json` 97,955,262 ·
  `soundbanksinfo.xml` 89,340,219 · `data/cdlc15/graphics/props/maps/batch01_metal_0.dds`,
  `batch01_norm_0.dds`, `batch01_diff_0.dds` 12,583,108 each · `texts_russian.xml` 11,472,278 ·
  `texts_japanese.xml` 9,724,850 · `texts_korean.xml` 9,479,036.
* Presence: **no islands**, graphics 1,458 / 270,126,777 B, sound yes, shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/datasets.xml` (562,517 B) — cumulative copy #5.
  2. `data/cdlc15/graphics/buildings/ornamental/boat/boat.cfg` (16,047 B) — `Extent 0.643614/0.25/0.644111`,
     `Radius 0.944255`.
  3. `data/config/export/main/asset/assets.xml` — 141,771 entries, 900 distinct.
  4. `data/sound/generatedsoundbanks/windows/2949497804.json` 2,072,578 B + `…xml` 1,913,655 B
     (per-bank metadata).

### data33.rda — cosmetic DLC 16 ("end") + the live asset registry

* 1,793 members, 987,104,482 B, **1,793 live (nothing superseded)**, file 988,121,770 B. This is the
  last gameplay archive in `file.db` order, so it is the final word for every path it contains.
* Directories: `data/sound` 16 / 402,188,757 · `data/config` 15 / 391,504,931 · `data/cdlc16` 1,538 /
  172,982,797 · `data/ui` 216 / 12,371,408 · `data/dlc12` 1 / 7,078,196 · `data/dlc10` 2 / 934,506 ·
  `data/cdlc15` 2 / 41,948 · `data/graphics` 3 / 1,939.
* Extensions: `.dds` 672 / 177,445,520 · `.rdm` 511 / 6,481,914 · `.ifo` 175 · `.cfg` 93 / 2,764,718 ·
  `.bfg` 93 / 2,188,720 · `.brp` 84 · `.prp` 83 · `.fc` 38 / 506,173 · `.xml` 18 / 484,464,895 ·
  `.rdp` 11 / 2,599,944 · `.json` 4 / 101,407,154 · `.bnk` 3 / 204,117,979 · `.wem` 3 / 2,277,102 ·
  `.checksum` 2 · `.txt` 2 / 2,055,144 · `.dat` 1 / 305,856.
* Largest: `assets.xml` 289,292,488 · `2949497804.bnk` 118,548,078 · `soundbanksinfo.json` 97,994,431 ·
  `soundbanksinfo.xml` 89,375,959 · `626315635.bnk` 85,520,801 · `data/cdlc16/graphics/props/maps/batch01_diff_0.dds`,
  `batch01_normal_0.dds`, `batch01_metal_0.dds` 12,583,108 each · `texts_russian.xml` 11,480,730 ·
  `texts_japanese.xml` 9,731,833.
* Presence: **no islands**, graphics 1,544 / 180,104,880 B, sound 402,188,757 B (largest sound share of
  the eleven), shaders no.
* Documents decoded:
  1. `data/config/export/main/asset/assets.xml` (289,292,488 B) — **the live registry** (`--find` →
     289,292,488; `SequenceCore "<game>" …` prints `assets.xml archive 33 offset 306,648`). 141,882
     `<Template>` entries, 900 distinct templates.
  2. `data/config/gui/texts_english.xml` (8,527,337 B) — **the live English text table**, 117,364 `<Text>`
     entries.
  3. `data/config/export/main/asset/datasets.xml` (562,617 B) — **the live dataset table**.
  4. `data/config/engine/imageinfos/imageinfos.dat` (305,856 B) — **`--doc` rejects it**
     (`FileDbFormatException … fin de fichier invalide`); header `AF D1 58 56 89 8E F6 15`, then records
     beginning `01 40 40 00 1C 00 00 00` with a repeated `90 2B 06 00` (405,392). It is a custom binary
     image-info table, **not** a FileDB document (28-byte stride INFERRED from the `0x1C` field).
  5. `data/cdlc16/graphics/buildings/ornaments/balloon_arch/balloonarch_v1.cfg` (27,145 B) — `Extent
     2.071257³`, `Radius 3.587523`; a large ornament's bounds.

---

## 3. Cross-archive mechanics

### 3.1 These archives are a versioned stack, not eleven disjoint packs

`RdaFileSystem.Merge` walks directories in load order and does `dictionary[entry.Path] = …`, so **the
last archive in `file.db` order wins**. Proof, printed by `SequenceCore "<game>" <island>` itself:

```
assets.xml       archive 33  offset      306,648  stored  289,292,488
properties.xml   archive 31  offset  292,747,482  stored      629,867
templates.xml    archive 27  offset  288,852,439  stored    1,446,449
```

Three shared config documents therefore come from three *different* archives. Confirmed by `--find`
(size identifies the owner): `templates.xml` live 1,446,449 = data27's copy (data24 1,347,953,
data25 1,435,896, data26 1,426,288, data27 1,446,449); `properties.xml` live 629,867 = data31's
(only data23 582,097 / data24 616,091 / data25 624,867 / data26 624,939 / data27 629,782 / data31
629,867 ship it, so data31's is last); `datasets.xml` live 562,617 = data33's (data28
561,628 → data33 562,617); `unit_scales.xml` live 6,080 = data26's; `prop_sets.xml` live 61,715 =
data25's; `imageinfos.dat` live 305,856 = data33's; `infotips/export.bin` live 1,983,824 = data30's.

The superseded-member counts in §1 are exactly this mechanism: e.g. data24 has 33,071 members but
30,767 live, because data25/26/27/29/30/31/32/33 overwrite 2,304 of its paths. data33 has zero
superseded members: `--db-info` reports 1,793 members and 1,793 live, i.e. none of its paths is
overridden by the four `*_0.rda` language archives that load after it.

### 3.2 Each `assets.xml` is a full cumulative snapshot

`data/config/export/main/asset/assets.xml` exists in **all eleven** archives and grows monotonically:

| archive | bytes | `<Template>` entries | distinct templates |
|---|---:|---:|---:|
| data23 | 246,448,240 | 120,461 | 787 |
| data24 | 268,012,739 | 130,619 | 823 |
| data25 | 281,104,265 | 137,089 | 844 |
| data26 | 282,589,392 | 138,021 | 887 |
| data27 | 287,917,921 | 141,266 | 900 |
| data28 | 288,129,704 | 141,357 | 901 |
| data29 | 288,432,696 | 141,511 | 900 |
| data30 | 288,621,283 | 141,595 | 900 |
| data31 | 288,822,078 | 141,688 | 900 |
| data32 | 289,027,528 | 141,771 | 900 |
| data33 | 289,292,488 | 141,882 | 900 |

Template-name set comparison data23 vs data33: **786 of data23's 787 template names survive in
data33** (only `TargetGroup` is dropped) and data33 adds 114. So each copy is the whole registry at
that build, not a delta. Consequence: all eleven copies together are 3,098,398,334 B (15.2 % of the
range); 2,809,105,846 B of that is superseded and only data33's 289,292,488 B copy is read.

### 3.3 Inner compression is separate from archive storage

Archive members are stored raw (`flags None`), but **sub-entries and some members are zlib**:

* `.a7m` sub-entries report `flags Compressed`, e.g. `colony01_l_01.a7m|gamedata.data` stored
  546,760 / size 1,536,296 and `|rd3d.data` stored 3,286,737 / size 10,656,944 (data24).
* `data/config/defaultstamp/*` members start `78 DA` and inflate (data27, 314 → 1,616 B).

A reader that only trusts the RDA block flags will hand the renderer zlib bytes for these.

---

## 4. The island file pattern (what matters for rendering)

### 4.1 Live island inventory

`--find ".a7m"` over the merged `file.db` returns **301 live island bundles**, each with a matching
`.a7minfo` (301) and 258 `.a7me` editor side-cars (the 43 without one are mostly `*_river_01`
variants), plus 602 indexed sub-entries (`…a7m|gamedata.data`, `…a7m|rd3d.data`). By path token:
`sessions/islands/pool/…` 286, `campaign/…` 9, `colony01/…` 5 (dlc12 scenario04 hub/trader islands),
1 `_benchmark`.

Attribution by exact path + size match over the eleven archives:

| archive | live island bundles it holds | examples |
|---|---:|---|
| data24 | 56 | `data/sessions/islands/pool/colony01/colony01_l_01/…`, 36 `data/dlc11/scenario03/sessions/islands/pool/…`, `data/dlc06/sessions/islands/pool/colony02_3rdparty10_01/…` |
| data25 | 26 | 16 `data/dlc12/sessions/islands/pool/colony01/…`, 5 `data/dlc12/scenario04/sessions/islands/colony01/{hub,trader}_island_*`, 1 `data/eoy21/sessions/islands/pool/ggj_l_01/…`, 4 base `data/sessions/islands/pool/colony01/…` |
| data26 | 1 | `data/dlc11/scenario03/sessions/islands/pool/scenario03_l_04/…` |
| data27 | 5 | `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/…`, `colony01_m_07`, `data/sessions/islands/campaign/moderate/chapter01/campaign_moderate_player01_01/…` |
| data29 | 1 | `data/sessions/islands/pool/colony01/colony01_m_05/…` |
| **total** | **89 / 301** | the other 212 are held by `data0…data22` (outside this report; arithmetic on the full 301) |

This is the single most important structural fact of the range: **the base island pool is re-shipped
and overwritten by later archives.** `colony01_l_01.a7m` is present in data24 (3,834,439 B) and that
copy is live; `colony01_m_05.a7m` is present in data24 (2,205,104 B) *and* data29 (2,204,997 B) and
**data29's copy is live**; `colony01_c_01.a7m` is present in data25 (23,363,037 B) and data27
(23,235,009 B) and **data27's is live** (the loader prints `archive 27`).

### 4.2 One island is a bundle plus a tree of loose files

`SequenceCore "<game>" colony01_l_01` (island in data24) reports:

```
island   data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7m
  gamedata.data  archive 24  stored 546,760   size 1,536,296   flags Compressed
  rd3d.data      archive 24  stored 3,286,737 size 10,656,944  flags Compressed
  island bundle: 2 entries (3,834,439 B)   → 1,536,296 + 10,656,944 = 12,193,240 B decoded
  live files containing 'colony01_l_01': 2,048
     .dds 1,014 / 137,886,872 B   e.g. …/_gamedata/colony01_l_01/activemapimage_0.dds
     .ctt   723 /  50,397,371 B   e.g. …/_gamedata/colony01_l_01/normalmaps/0/0x16.ctt
     .tmc   288 /  43,332,408 B   e.g. …/_gamedata/colony01_l_01/meshes/0/0x0.tmc
     .data    6 / 117,402,525 B   e.g. data/dlc12/sessions/maps/pool/colony01/colony01_l_01/colony01_l_01_dlc12enlarged.a7t|gamedata.data
     .a7m     2 /   7,723,316 B
```

So the render path for one large island touches **2,048 files**: the `.a7m` container (metadata
`gamedata.data` + terrain `rd3d.data`), a `_gamedata/<name>/` tree of `.ctt` compressed-texture pages,
`.tmc` meshes and `.dds` maps, and a `.a7t` session map.

### 4.3 `rd3d.data` header — the values the terrain builder must read

Typed with the shipped schema (not typed by hand), five islands probed:

| island (archive) | GridWidth/Height | MaterialMap | TintMap | MaterialSetFileName |
|---|---:|---:|---:|---|
| `colony01_l_01` (24) | 10,240 | 640×640 | 1,280×1,280 | `data/config/engine/material_sets/south_america_01.xml` |
| `colony01_m_05` (29) | 10,240 | 640×640 | 1,280×1,280 | `…/south_america_01.xml` |
| `scenario03_l_04` (26) | 10,240 | 640×640 | 1,280×1,280 | `…/south_america_01.xml` |
| `campaign_moderate_player01_01` (27) | 10,240 | 640×640 | 1,280×1,280 | *(not printed)* |
| `colony01_c_01` (27) | **24,576** | **1,536×1,536** | **3,072×3,072** | `…/south_america_01.xml` |

Identical across all probes: `NodeSize 32`, `UnitScale 0.03125`, `MaterialIDBlockSize 2`,
`PageSize 512`, `MinMeshLevel 2`, `NodesPerMeshCluster 32`, `UsingSplitImageHeightMaps True`,
`HeightPageBorderTexels 8`. Arithmetic on the shipped numbers: `MaterialMapWidth = GridWidth / 16`
and `TintMapWidth = GridWidth / 8` hold for both 10,240 and 24,576 — useful as a cross-check, not as
an input. `colony01_c_01` is the only 24,576-grid island seen; a viewer tuned to 10,240 fails on it.

`gamedata.data` (FileDB) gives the per-island look inputs: `GlobalAmbientName`
`south_america_caribic_01` (colony01 islands) vs `Moderate_01` (campaign / benchmark),
`VegetationPropSetName` `Colony` (colony01) vs `None` (benchmark).

### 4.4 Session maps: `.a7t`

93 live `.a7t` session maps (68,288,722 B), 80 under `sessions/maps/pool/…`, plus
`land_of_lions` 2, `campaign` 4, `colony_03_sp` 1, `green_game_jam` 1, `scenario_02/03/04_colony_01`
1 each, `sunken_treasures` 1. data25's `data/dlc12` ships **enlarged** variants for the New World,
e.g. `data/dlc12/sessions/maps/pool/colony01/colony01_l_01/colony01_l_01_dlc12enlarged.a7t`
(285,950 B) and `data/dlc12/sessions/maps/campaign/colony01/campaign_chapter03_colony01/campaign_chapter03_colony01_dlc12enlarged.a7t`
(10,139,928 B). Island *placement* lives in these maps; island *content* lives in `.a7m`.

### 4.5 File magics observed (one sample per extension, data24/25/27/33)

| ext | magic | meaning |
|---|---|---|
| `.a7m`, `.a7t` | `52 65 73 6F 75 72 63 65 20 46 69 6C 65 20 56 32 2E 32` | `"Resource File V2.2"` container (holds `gamedata.data` + `rd3d.data`) |
| `.a7me`, `.a7te` | `<AnnoEditorL…` | XML editor side-car |
| `.a7minfo`, `.a7tinfo` | `08 00 00 00 01 80 00 00` | FileDB binary |
| `.ctt` | `5F 43 54 54` | `"_CTT"` compressed texture page |
| `.rdm` | `52 44 4D 01` | `"RDM\x01"` render mesh |
| `.bfg`, `.tmc`, `.brp` | `00 00 00 00 02 00 00 00 …` | geometry container family |
| `.prp` | `<Prop>` | XML prop definition |
| `.ifo` | `<Info>` | XML object info |
| `.fc` | `<DummyRoot>` | XML placement/anchor tree |
| `.dds` | `DDS ` | DDS texture |
| `.png` | `89 50 4E 47` | PNG |
| `.bnk` | `42 4B 48 44` | `"BKHD"` Wwise bank |
| `.wem` | `00 04 02 00` | Wwise media |
| `.db` | `DA 01 00 00 DA 21 90 D3` | `animations.db`, custom |
| *(none)* | `50 48 58 57 49` | `data/ui/studio/generated/<guid>` UI Studio binary |

---

## 5. Classification of the eleven

| archive | class | evidence (shipped path) |
|---|---|---|
| data23 | cosmetic DLC 08 "industrial" | `data/cdlc08/…` + `data/ui/2kimages/main/assets16/dlc/cosmetic_dlc08/bgr_dlc_cosmetic_industrial_0.dds` |
| data24 | **content/update** (biggest gameplay pack) | 2.75 GB `data/dlc11` (airport/airship), 11,823 `data/sessions` members incl. base island pool, 3,659 `data/graphics`, 319 MB `data/sound` |
| data25 | **content/update** + cosmetic 09 | 3.8 GB `data/dlc12`, `assetspc.xml` 243 MB, `data/config/game/camera.xml`, `cosmetic_dlc09/bgr_dlc_cosmetic_oldtown_0.dds` |
| data26 | cosmetic DLC 10 "dragon_garden" + one scenario island | `data/cdlc10/…` 689 members, `cosmetic_dlc10/bgr_dlc_cosmetic_dragon_garden_0.dds`, `data/dlc11/scenario03/…/scenario03_l_04.a7m` |
| data27 | **content/update** (cumulative) | `data/cdlc09` 1,163, `data/sessions` 769 (campaign islands), `data/jp` 365, `templates.xml` live, `data/config/defaultstamp` |
| data28 | cosmetic DLC 11 "fiesta" | `data/cdlc11/…`, `cosmetic_dlc11/bgr_dlc_cosmetic_fiesta_0.dds` |
| data29 | cosmetic DLC 12 "park" + `colony01_m_05` | `data/cdlc12/…` 1,949, `cosmetic_dlc12/bgr_dlc_cosmetic_park_0.dds` |
| data30 | cosmetic DLC 13 "eldritch" | `data/cdlc13/…` 1,357, `cosmetic_dlc13/bgr_dlc_cosmetic_eldritch_0.dds` |
| data31 | cosmetic DLC 14 "steampunk" + live `properties.xml` | `data/cdlc14/…` 1,260, `cosmetic_dlc14/bgr_dlc_cosmetic_steampunk_0.dds` |
| data32 | cosmetic DLC 15 "pirate" | `data/cdlc15/…` 1,450, `cosmetic_dlc15/bgr_dlc_cosmetic_pirate_0.dds` |
| data33 | cosmetic DLC 16 "end" + **live config** | `data/cdlc16/…` 1,538, `cosmetic_dlc16/bgr_dlc_cosmetic_end_0.dds`, live `assets.xml`/`datasets.xml` |

* **Audio** is present in ten of eleven (data23 has none): Wwise banks
  `data/sound/generatedsoundbanks/windows/*.bnk|*.wem|*.json|*.xml`. Each of the ten re-ships the big
  `2949497804.bnk` (85–118 MB, growing), so the live copy is data33's 118,548,078 B.
* **Localization** is present in all eleven as `data/config/gui/texts_<language>.xml` (12 languages,
  7.5 → 11.5 MB each). These are superseded by data33's copies (live `texts_english.xml` 8,527,337 B).
* **Shaders are absent** from all eleven; they are in `data1.rda` (`data/shaders/binaries/*.fxb`, 89
  `.fx` + 67 `.fxh`).
* **Gameplay DLC payload** (`data/dlc01…dlc12`) is carried mainly by data24 (dlc01–dlc11), data25
  (dlc12), data27 (dlc01–dlc12) — these are the archives that hold building/prop geometry for the
  paid content, plus `data/grand_gallery`, `data/dm`, `data/jp`, `data/eoy21`.

---

## 6. What these archives do *not* contain

Verified by scanning all 85,475 member paths (no sampling):

* no `data/shaders/**`, no `.fx`, `.fxh`, `.fxb`;
* no `data/config/engine/material_sets/*.xml` — the 12 shipped material sets
  (`south_america_01.xml` 11,407 B, `terra_01.xml` 11,606 B, `colony02_01.xml` 7,069 B, …) are **not**
  in data23–data33; the island header names them, so they must come from `data0…data22`;
* no `data/config/game/*` other than data25's `camera.xml` and `vanilla.txt`;
* no `.a7minfo` outside the `sessions/islands` and `sessions/maps` trees (98 members, all in
  data24/25/26/27/29);
* no FileDB document other than `.a7minfo`/`.a7tinfo`, the zlib-wrapped `defaultstamp` files, and the
  FileDB blobs *inside* `.a7m` (`gamedata.data`, `rd3d.data`). `imageinfos.dat` and
  `data/ui/studio/generated/*` both fail `--doc-tree` (proved above), so they are not FileDB.

---

## 7. Open items / UNKNOWN

1. **Where the 212 other live island bundles live.** Arithmetic says `data0…data22`; not enumerated
   here because it is outside the requested range. No claim made about their version history.
2. **`data/jp`, `data/dm`, `data/grand_gallery`, `data/eoy21` pack identity.** Described only by
   shipped paths (`data/jp/graphics/buildings/ornamental/celebration_ornament/…`,
   `data/dm/graphics/quest/poster/newspaper_anarchist_0.dds`, `data/grand_gallery/graveyard/…`,
   `data/eoy21/config/game/assets/scenario/…` + `ggj_l_01`). Their marketing names are **INFERRED**,
   not proven.
3. **`imageinfos.dat` record layout.** Header `AF D1 58 56 89 8E F6 15` + records beginning
   `01 40 40 00 1C 00 00 00` with a repeated `90 2B 06 00` (405,392). The 28-byte stride is
   **INFERRED** from the `0x1C` field; the file was not decoded.
4. **`data/config/engine/animations.db`** magic `DA 01 00 00 DA 21 90 D3` — format not identified.
5. **Why data24/data25/data27 carry no cosmetic banner.** They look like game-update archives that
   bundle several DLCs plus shared config (INFERRED from content spread and from the fact that they
   re-ship base islands and shared config at a later version).
6. **`colony01_m_05` has 4 live `.data` members** (20,513,424 B) while its `.a7m` holds 2 entries
   (1,338,976 + 8,817,344 B) — the other two are the `colony01_m_05_river_01.a7m` pair
   (1,504,104 + 8,853,000 B). Verified with `--find colony01_m_05`; not further analysed.

---

## Appendix A — commands used (all read-only)

```
$md = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata"
$seq = "src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll"

foreach ($i in 23..33) { dotnet $seq --archive "$md\data$i.rda" > "$tmp\data$i.txt" }   # 85,475 lines total
dotnet $seq --db-info "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
dotnet $seq --find   "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" ".a7m"   # 301 live
dotnet $seq --find   "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" ".a7t"   # 93 live
dotnet $seq "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" colony01_l_01
dotnet $seq --archive "$md\data24.rda" "<path>" "$tmp\x"        # member extraction
dotnet $seq --doc-tree "$tmp\x"                                  # FileDB structure
dotnet $seq --doc      "$tmp\x"                                  # FileDB tags/attributes
```

No source file, archive or tool was modified.
