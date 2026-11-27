# RDA audit — `data0.rda` … `data11.rda`

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-06 (doc)
Supersedes: -        Superseded by: -

Audit of the first twelve Anno 1800 content archives under
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`.
Every number below was read from the shipped archives with the project's own reader; nothing is
estimated or typed in from a guess.

- **Date:** 2026-11-06
- **Reader:** `dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll`
- **Commands:** `--archive "<maindata>\dataN.rda"` (member dump), `--doc` / `--doc-tree` /
  `--doc-attrs` (FileDB v1 decode), `--archive "<rda>" "<path>" "<out>"` (single-member extract),
  `--dump-island "<game>" "moderate_l_01" <out>` (island bundle expansion),
  `--db-info` and `--find` (file.db resolution).
- **No source code was modified.**

---

## 1. Method and two different counts that must not be confused

`--archive` prints one line per **member** of the RDA index:

```
   3,218,459  stored    3,218,459  None        off 4,251,979,493  data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m
   ^ size               ^ stored size  ^ flags   ^ offset          ^ path
```

Two counts appear throughout this report and they are **not** the same thing:

| count | source | meaning |
|---|---|---|
| **members** | `--archive` | physical entries in that `.rda` index, live or not |
| **live records** | `--db-info` | `file.db` records whose archive index points at that `.rda` |

`--db-info` on this install reports:

```
file.db  version 3  md5 4e72cc883480ea26b719089537dd6981
archives 38  last 'maindata/ru_ru0.rda'
files 442,067  deleted 606,849  resident 5,278
distinct paths 442,067  duplicate paths 0
```

So the install is a **patched** install: 442,067 live paths spread over 38 archives (12 of them
covered here), 606,849 records marked deleted, and **exactly one live record per path** — no path is
live in two archives at once. `data0..data11` therefore hold both live content and superseded
copies; a member being present in an archive says nothing about the game using it.

**Compression.** For all 239,663 members across the twelve archives the `flags` column reads `None`
and the stored size equals the size on every single line. The archives are uncompressed containers;
`file bytes = sum of member bytes + path table`. No zlib-compressed member exists in `data0..data11`.

---

## 2. Whole-set summary

| archive | file bytes | members | live records | member bytes | header bytes |
|---|---:|---:|---:|---:|---:|
| `data0.rda` | 228,816,703 | 5,640 | 5,384 | 225,657,415 | 3,159,288 |
| `data1.rda` | 9,236,642,073 | 57,000 | 57,000 | 9,204,721,249 | 31,920,824 |
| `data2.rda` | 2,237,322,755 | 42,008 | 14,353 | 2,213,797,195 | 23,525,560 |
| `data3.rda` | 9,092,788,436 | 65 | 58 | 9,092,751,212 | 37,224 |
| `data4.rda` | 45,536,721 | 32 | 24 | 45,517,945 | 18,776 |
| `data5.rda` | 26,336,816 | 213 | 88 | 26,216,712 | 120,104 |
| `data6.rda` | 9,173,515,828 | 83,487 | 69,256 | 9,126,762,284 | 46,753,544 |
| `data7.rda` | 146,604,611 | 859 | 862 | 146,122,747 | 481,864 |
| `data8.rda` | 11,612,792,894 | 34,177 | 21,031 | 11,593,652,470 | 19,140,424 |
| `data9.rda` | 897,921,784 | 391 | 26 | 897,702,000 | 219,784 |
| `data10.rda` | 535,930,895 | 3,536 | 971 | 505,323,719 | 30,607,176 |
| `data11.rda` | 2,569,343,237 | 12,255 | 10,106 | 2,540,174,909 | 29,168,328 |
| **total** | **45,803,552,753** | **239,663** | **179,159** | **45,618,399,857** | **185,152,896** |

Derived facts:

- `data0..data11` = **45.80 GB**, 239,663 members, **235,196 distinct paths** (3,171 paths occur in
  more than one of these archives; 4,467 duplicate occurrences).
- **179,159 of the 442,067 live paths (40.5 %)** are live in these twelve archives. The remaining
  59.5 % live in `data12..data33` and the four localization archives (`de_de0`, `en_us0`, `fr_fr0`,
  `ru_ru0`).
- The two giants are not islands: `data1` (shaders, 9.20 GB) and `data3` (movies, 9.09 GB).
  `data8` (graphics, 11.59 GB) is the single largest archive.
- `data9` is 897 MB of audio with only **26 live records** out of 391 members — nearly the whole
  archive is superseded.
  `data2` is 2.21 GB with 14,353 live records (34 %); `data5` 88/213 (41 %); `data6` 69,256/83,487
  (83 %); `data8` 21,031/34,177 (62 %); `data10` 971/3,536 (27 %); `data11` 10,106/12,255 (82 %).
- **`data1` is 100 % live** (57,000/57,000): no shader in this install has ever been replaced by a
  later archive.

### 2.1 Content matrix (member counts)

| archive | islands | maps | graphics | config | shaders | gamedata | loc | audio | video | ui | script |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `data0` | – | – | – | 294 | – | 3 | 13 | – | – | – | 4,848 |
| `data1` | – | – | – | – | 57,000 | – | – | – | – | – | – |
| `data2` | – | – | – | – | – | – | – | – | – | 42,008 | – |
| `data3` | – | – | – | – | – | – | – | – | 65 | 65 | – |
| `data4` | – | – | – | – | – | – | – | – | – | – | – |
| `data5` | – | 213 | – | – | – | – | – | – | – | – | – |
| `data6` | 83,487 | – | – | – | – | – | – | – | – | – | – |
| `data7` | 1\* | – | – | – | – | – | – | – | – | – | – |
| `data8` | – | – | 34,177 | – | – | – | – | – | – | – | – |
| `data9` | – | – | – | – | – | – | – | 391 | – | – | – |
| `data10` | 133 | 110 | 1,355 | 31 | – | 6 | 11 | – | – | 1,863 | – |
| `data11` | 8,581 | 92 | 1,601 | 34 | – | 6 | 21 | 53 | – | 1,834 | – |

`islands` = `sessions/islands/`; `maps` = `sessions/maps/`; `graphics` = `…/graphics/`;
`gamedata` = `config/export/main/asset/`; `loc` = `config/gui/texts_*` or `data/sound/stt/`;
`audio` = `data/sound/`; `ui` = `data/ui/`.
\* `data7`'s single island lives under `data/sessions/_benchmark/islands/`, which the
`sessions/islands/` filter does not match.

`data4` matches none of these categories — it is fonts and text blacklists only.

### 2.2 Override layering inside `data0..data11`

3,171 paths exist in more than one of these twelve archives:

| archive set | paths |
|---|---:|
| `data2 + data10 + data11` | 1,076 |
| `data8 + data10` | 603 |
| `data2 + data11` | 379 |
| `data8 + data11` | 304 |
| `data2 + data10` | 290 |
| `data10 + data11` | 158 |
| `data6 + data10 + data11` | 101 |
| `data5 + data10 + data11` | 87 |
| `data9 + data11` | 43 |
| `data6 + data10` | 32 |
| `data0 + data10` | 25 |
| `data0 + data10 + data11` | 24 |
| other combinations | 56 |

Of those 3,171 duplicated paths, **1,058 have identical sizes** in every archive that carries them
(plain re-shipment) and **2,113 have different sizes** (a real override). Example:
`data/config/engine/material_sets/p_test_01.xml` is 6,752 B in `data10` and 9,796 B in `data11`.

Because `file.db` has `duplicate paths 0`, exactly one of those copies is live. `data10` and
`data11` are the overriding layer **within this range**; they re-ship UI atlases, building `.cfg`
files, map templates and island bundles that also exist in `data2`/`data5`/`data6`/`data8`.

### 2.3 Which copy is live — measured, not assumed

`--find "<game>" "<path>"` prints the live record's size. Matching that size against the per-archive
copies tells which archive is authoritative (a size match is only ambiguous when two archives carry
the same size, which is noted):

| path | live size | copies in `data0..data11` | live copy |
|---|---:|---|---|
| `data/config/engine/material_sets/terra_01.xml` | 11,606 | `data0` 11,606 | **`data0`** |
| `data/config/engine/underwater/underwater.xml` | 1,788 | `data0` 1,788 | **`data0`** |
| `data/shaders/fx/terrain.fx` | 2,809 | `data1` 2,809 | **`data1`** |
| `data/shaders/include/terrain.fxh` | 79,545 | `data1` 79,545 | **`data1`** |
| `data/graphics/landscape/terrain/moderate/m_beach_01.xml` | 339 | `data8` 339 | **`data8`** |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7minfo` | 3,171 | `data6` 3,171 | **`data6`** |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` | 3,222,729 | `data6` 3,218,459 | **not in `data0..11`** |
| `data/config/engine/ambientsettings/local/moderate_01.xml` | 3,008 | `data0` 2,801 | **not in `data0..11`** |
| `data/config/game/camera.xml` | 6,563 | `data0` 3,062 · `data11` 4,280 | **not in `data0..11`** |
| `data/config/engine/enginesettings/default.xml` | 3,863 | `data0` 2,908 · `data11` 3,822 | **not in `data0..11`** |
| `data/config/engine/prop_sets/prop_sets.xml` | 61,715 | `data0` 21,864 · `data11` 23,512 | **not in `data0..11`** |
| `data/config/engine/unit_scales/unit_scales.xml` | 6,080 | `data0` 2,759 · `data10` 2,847 · `data11` 2,898 | **not in `data0..11`** |
| `data/config/export/main/asset/assets.xml` | 289,292,488 | `data0` 90,951,631 · `data10` 94,703,756 · `data11` 100,107,100 | **not in `data0..11`** |
| `data/sound/generatedsoundbanks/windows/soundbanksinfo.json` | 97,994,431 | `data9` 96,891,748 · `data11` 25,937,428 | **not in `data0..11`** |

Consequence for anyone reading a value out of these archives: a path being present in `data0..11` is
**not** proof that the value is what the game loads. The ambient graph, camera presets, engine
settings, prop sets, unit scales, the exported `assets.xml` and the audio bank manifests are all
superseded by later archives. `data12` was checked as a control (outside this report's scope) and
does **not** contain those newer sizes either, so the live copies are in `data13..data33` or the
localization archives. Which archive holds each of them is **not established** — the current tool
does not expose the archive index per `file.db` record, only the aggregate `--db-info` counts.

### 2.4 Island inventory in `data0..data11`

`.a7m` island bundles: **153 members, 151 distinct paths** (2 paths are shipped twice — see below).

| region / group | members | distinct | bundle bytes |
|---|---:|---:|---:|
| `pool/moderate` (base game, moderate climate, incl. `community_island`) | 80 | 79 | 148,146,195 |
| `pool/colony01` (New World) | 44 | 44 | 75,158,486 |
| `campaign/colony01` | 6 | 6 | 14,777,826 |
| `campaign/moderate` | 4 | 3 | 9,922,099 |
| `pool/moderate_c_01` (dlc01) | 1 | 1 | 17,707,036 |
| `pool/moderate_dst_01 … _11` (dlc01) | 11 | 11 | 1,207,915 |
| `pool/moderate_battlesite_01 … _03` (dlc01) | 3 | 3 | 1,170,837 |
| `pool/moderate_encounter_01` (dlc01) | 1 | 1 | 947,922 |
| `pool/moderate_3rdparty06_01` (dlc01) | 1 | 1 | 468,630 |
| `pool/moderate_strandedsailor_01` (dlc01) | 1 | 1 | 400,475 |
| `_benchmark/benchmark_island` | 1 | 1 | 3,174,290 |

- **116 distinct island directories**; **35** of them ship a second `_river_01.a7m` variant, which
  is why 116 directories give 132 bundles in `data6` (116 + 35 = 151 distinct paths).
- **116 `.a7me`** files — exactly one per island directory.
- **151 `.a7minfo`** files — one per bundle path (the two overridden bundles in `data10` reuse the
  same path).
- `.a7m` per archive: `data6` 132, `data11` 18 (all under `data/dlc01/sessions/islands/`),
  `data10` 2 (overrides of `campaign_moderate_enemy01_01.a7m` and `moderate_3rdparty02_01.a7m`),
  `data7` 1 (benchmark).
- Session/map templates: **162 `.a7t` members, 73 distinct paths** (`data5` 71, `data10` 55,
  `data11` 35, `data7` 1) plus 73 `.a7te` and 183 `.a7tinfo`.

This is **only the part of the island set that lives in `data0..data11`**. The install's island
population continues in `data12..data33`; the counts here must not be read as the total shipped
island count.

### 2.5 Container and document formats observed (from the bytes, not from names)

| extension | magic / first bytes | meaning |
|---|---|---|
| `.a7m`, `.a7t` | `52 65 73 6F 75 72 63 65 20 46 69 6C 65 20 56 32 2E 32` = `Resource File V2.2` | bundle container (same family as the `.rda`) |
| `.a7minfo`, `.a7tinfo` | FileDB v1 | metadata document, decodes with `--doc` / `--doc-tree` |
| `.a7te` | `<AnnoEditorLevel>` + CRLF | plain XML editor-level layout |
| `data/ui/studio/generated/*` (no extension) | `50 48 58 53` = `PHXS` | compiled Phoenix UI scene |
| `.rdm` | `52 44 4D 01` = `RDM\x01`, version field `0x14` | render mesh / animation |
| `.bk2` | `4B 42 32 6A` = `KB2j` | Bink 2 video |
| `.dds` | `DDS ` + a legacy `DDS_PIXELFORMAT` or a `DX10` header | DDS texture — BC7 for the UI atlases in `data2`, DXT1 for the 512×512 tint pages, plus the rest of the shipped format set (`docs/anno1800/ANNO1800-05-TEXTURES-DDS-PNG.md`) |
| `.cfg`, `.ifo`, `.prp` | `<Config>`, `<Info>`, `<Prop>` | XML object / material / bounding-box / prop documents |
| `.fx`, `.fxh` | HLSL source | shipped shader source |
| `.fxo` | opaque | compiled shader cache |
| `.tmc`, `.ctt` | not decoded here | terrain mesh chunk / height page — counted only |

`file.db` also contains **695 virtual records** of the form
`<bundle>.a7m|<member>` (e.g.
`data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data`),
i.e. the documents *inside* an island bundle are individually addressable. That is why `data7`
reports 862 live records against 859 physical members.

---
## 3. Per-archive records

Each block gives the archive's file size, member count, live-record count, the two directory
levels that actually split it, the full extension census, the ten largest members, and the key
documents decoded out of that archive.

## 3.1  `data0.rda`

**Role: engine/game configuration, the scripting layer, the exported gamedata and the language text databases.**

5,640 members / 225,657,415 B, of which 5,384 are live. 4,848 members are Python (`.py` 2,187 +
`.pyc` 2,151) under `data/script/`, so most of the archive by count is the game's scripting layer,
while most of it by bytes is two XML documents (`assets.xml` 90.9 MB and the `texts_*` set).

Decoded documents (extracted with `--archive "…\data0.rda" <path> <out>`, then inspected):

- `data/config/export/main/asset/assets.xml` (90,951,631 B) — `<AssetList>` containing
  **51,260 `<Asset>`** and **58,562 `<Template>`** elements: the exported gamedata (buildings,
  production chains, needs, buffs, …). **Superseded**: the live `assets.xml` is 289,292,488 B (§2.3).
- `data/config/engine/material_sets/terra_01.xml` (11,606 B) — the temperate **terrain material set**.
  Header: `GritDiffuseTexture` `m_gras_02_diff.psd`, `GritTiling` 4, `GritAlphaSharpness` 8,
  `GritSlope` 0.2; `CliffDiffuseTexture` `m_underwater_01_diff.psd`,
  `CliffNormalTexture` `t_mountain_01_norm.png`, `CliffTiling` 4, `CliffAlphaSharpness` 5,
  `CliffSlope` 0.15; `Slush*` tiling 8 / sharpness 5 / slope 0.2; `SubSurfaceTiling` 16,
  `SubSurfaceDistortion` 1, `SubSurfaceDepth` 0.3. Then **37 `<Material>` blocks with IDs
  0–21, 23–26, 30–39, 41**, each carrying `FileName`, `Repetition`, `AlphaSharpness`, `GroundType`,
  `ObjectFileName`, `GritEnabled`, `GritDirection`, `GritSlopeThreshold`. This is the document that
  binds a 5-bit material ID to a `data/graphics/landscape/terrain/**.xml` material and to its look
  constants. **Live copy = `data0`.**
- `data/config/engine/ambientsettings/global/moderate_global__.xml` (12,598 B) —
  `GlobalAmbientInfo` named `Moderate_Global` with a **7-point `AmbientGraph`**
  (`<t>` plus `c.r/c.g/c.b/c.a`) at t = 0, 0.162444, 0.199702, 0.5, 0.727273, 0.852459, 1.0.
  An island selects one of these by name from its `gamedata` (see `data6`).
- `data/config/engine/enginesettings/default.xml` (2,908 B) — five `QualityLevel` blocks, each with
  `ViewDistance`, `ObjectViewDistance`, `TerrainCacheSizeFactor`, `MinimumObjectSizeInPixels`,
  `PropFadeDistanceMultiplier` and a 5-entry `LODDistances` ladder.
- `data/config/game/camera.xml` (3,062 B) — presets `ID="-1" … "14"`: `Height` 10 → 135,
  `Pitch` 0.875, `MinPitch` −0.375, `MaxPitch` 1.40, `Fov` 0.675 → 0.50, plus `Settings`
  (`MinZoomPreset`, `MaxZoomPreset`, `DefaultPreset="9"`, `ZoomDuration`, `MouseRotSpeed`,
  `MinFromHeight`).
- `data/config/engine/unit_scales/unit_scales.xml` (2,759 B) — `UnitScale` entries (`Inhabitants`
  2.0→1.3 over 60→15 m, `Wildlife`, `Quest_Units`, `Quest_Units_DM`, …) with the `Path` roots each
  applies to.
- `data/config/engine/underwater/underwater.xml` (1,788 B) — `Grass`/`Rock` prop lists plus the
  `SplatHeightmaps`. **Live copy = `data0`.**
- `data/config/gui/texts_english.xml` (3,869,738 B) — `<TextExport>` with `<GUID>`/`<Text>` pairs;
  one such file per language (13 `texts_*.xml`, plus `credits_as.html`, `credits_eu.html`,
  `tcd.g`).

Contains: config ✔, gamedata ✔, localization ✔, scripts ✔. No islands, graphics, shaders or audio.


- archive file: 228,816,703 B
- members: 5,640
- live records in file.db: 5,384
- total member bytes: 225,657,415  (equals the archive file minus 3,159,288 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/config/export` | 3 | 92,064,181 |
| `data/script/lib` | 4,630 | 68,682,814 |
| `data/config/gui` | 16 | 52,041,462 |
| `data/config/http` | 74 | 7,736,119 |
| `data/infotips` | 498 | 3,345,847 |
| `data/script/pydevd` | 191 | 1,363,077 |
| `data/config/engine` | 89 | 350,107 |
| `data/config/game` | 7 | 15,258 |
| `data/script/scripts` | 2 | 11,947 |
| `data/config/street` | 34 | 10,067 |
| `data/config/portraitcam` | 68 | 8,976 |
| `data/script/flow` | 9 | 7,993 |
| `data/script/benchmark` | 7 | 7,318 |
| `data/script/support` | 3 | 4,157 |
| `data/config/online` | 2 | 2,601 |
| `data/script/system` | 4 | 2,036 |
| `data/script/__pycache__` | 1 | 1,472 |
| `data/config` | 1 | 1,156 |
| `data/script/predefs` | 1 | 827 |

| extension | members | bytes |
|---|---:|---:|
| `.py` | 2,187 | 30,579,087 |
| `.pyc` | 2,151 | 27,262,390 |
| `.json` | 507 | 3,293,796 |
| `.txt` | 160 | 422,642 |
| `.dectest` | 143 | 4,451,447 |
| `.xml` | 100 | 144,113,194 |
| `(none)` | 58 | 230,228 |
| `.portraitcamleft` | 25 | 3,300 |
| `.pem` | 25 | 756,954 |
| `.png` | 23 | 174,839 |
| `.portraitcam` | 22 | 2,904 |
| `.js` | 21 | 3,170,311 |
| `.exe` | 21 | 2,989,056 |
| `.portraitcamright` | 20 | 2,640 |
| `.gif` | 14 | 12,977 |
| `.css` | 12 | 112,790 |
| *64 other extensions* (`.bin .pfx .html .rst .au .0 .wav .zip .aiff .pck .def .md .bat .aifc .map .vbs .pickle .cfg .whl .bfg .ifo .ini .eslintrc .csv .crl .ctypes .aif .sndt .tar .webp .gitignore .1 .sp .xbm .icns .bmp .pgm .dll .tmpl .hcom .ras .jpg .sample .8svx .db .portraitcamlef .types .2 .tiff .g .3 .sgi .out .pyw .ppm .exr .pypredef .a6cam .ps1 .ico .fish .pbm .voc .csh`) | 151 | 8,078,860 |

| largest members | bytes |
|---|---:|
| `data/config/export/main/asset/assets.xml` | 90,951,631 |
| `data/config/gui/texts_russian.xml` | 5,086,144 |
| `data/config/gui/texts_japanese.xml` | 4,363,553 |
| `data/config/gui/texts_korean.xml` | 4,269,377 |
| `data/config/gui/texts_german.xml` | 4,225,407 |
| `data/config/gui/texts_french.xml` | 4,184,640 |
| `data/config/gui/texts_polish.xml` | 4,085,338 |
| `data/config/gui/texts_italian.xml` | 4,069,450 |
| `data/config/gui/texts_spanish.xml` | 3,990,150 |
| `data/config/gui/texts_english.xml` | 3,869,738 |


## 3.2  `data1.rda`

**Role: every shipped shader — source, include, prebuilt FSR/RCAS binaries and the compiled cache.**

57,000 members / 9,204,721,249 B and **57,000 live records: 100 % of this archive is live**. It is
the only archive in the range with no superseded member.

- `data/shaders/cache` — **56,832 `.fxo`** compiled variants, 9,202,344,272 B. The names are three
  hex hashes joined by `_` (e.g. `1322b0ad…_841c580b…_b751456e….fxo`), i.e. a
  shader × define-set × permutation cache. Largest single member 882,408 B.
- `data/shaders/fx` — 89 `.fx` sources (1,357,107 B).
- `data/shaders/include` — 67 `.fxh` includes (927,294 B).
- `data/shaders/binaries` — 12 `.fxb` (FSR 1/2 and RCAS for DX11/DX12, fp16/fp32), 92,576 B.

Decoded documents:

- `data/shaders/fx/terrain.fx` (2,809 B) — a wrapper: it lists the toggles
  (`DIFFUSE_ENABLED`, `BUMP_ENABLED`, `NORMAL_ENABLED`, `PARALLAX_ENABLED`, `SELF_SHADOWING_ENABLED`,
  `TINT_MAP_ENABLED`, `GRIT_ENABLED`, `CAVITY_MAP_ENBLED`) and debug switches
  (`ENABLE_LOD_COLORING`, `SHOW_NODE_BOUNDARIES`, `SHOW_NORMAL_PAGE_BOUNDARIES`,
  `SHOW_TINT_PAGE_BOUNDARIES`, `SHOW_MATERIAL_GRID`, `COLORIZE_QUAD_SKIRTS`), then
  `#include "../include/terrain.fxh"`. **Live copy = `data1`.**
- `data/shaders/include/constants_terrain.fxh` (3,954 B) — the terrain constant buffers:
  `cbTerrainRenderParams` (`cTrnRenderParams` = normal/parallax/self-shadow intensity + length,
  `cTrnUnitScale`, `cSubSurfaceTiling/Distortion/Depth`, `cTrnIslandMatrix0/1`,
  `cTrnIslandSize`, `cTrnHeightPageUVFactor`, `cTrnHeightPageUVOffset`) and `cbTerrainNode`
  (`cTrnChunkOffsetFlip`, `cTrnNormalPageParams`, `cTrnChunkLevelParams` with LOD level in bits
  0..3 and an "old normal map format" bit 4). The file still carries a **commented-out**
  `float4 cMaterialSetParams[32]` declaration documenting the per-material packing
  (`x` = Repetition, `y` = AlphaSharpness, `z` = GritDirection/Threshold/Enabled, `w` = material ID).
- `data/shaders/include/terrain.fxh` (79,545 B) — the terrain pixel/vertex shader body.
  **Live copy = `data1`.**
- `data/shaders/include/functions_terrain_internal.fxh` (7,022 B) — internal helpers, the file the
  project cites for the 5-bit material-ID packing.
- Also present: `terrain_baking.fx` (42,828 B), `terrain_compress.fx` (23,271 B),
  `prop_terrain.fx` (27,489 B), `water_ocean.fx` (57,960 B), `water_inland_water.fx` (55,548 B),
  `decal_terrain.fx`, `terrain_africa.fx` / `terrain_arctic.fx` (515 B each).

Contains: shaders only.


- archive file: 9,236,642,073 B
- members: 57,000
- live records in file.db: 57,000
- total member bytes: 9,204,721,249  (equals the archive file minus 31,920,824 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/shaders/cache` | 56,832 | 9,202,344,272 |
| `data/shaders/fx` | 89 | 1,357,107 |
| `data/shaders/include` | 67 | 927,294 |
| `data/shaders/binaries` | 12 | 92,576 |

| extension | members | bytes |
|---|---:|---:|
| `.fxo` | 56,832 | 9,202,344,272 |
| `.fx` | 89 | 1,357,107 |
| `.fxh` | 67 | 927,294 |
| `.fxb` | 12 | 92,576 |

| largest members | bytes |
|---|---:|
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_b751456e9893a0bfa7bbb2199d05a2b8.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8ca161d3e1820153d80ea2ebaf12f7ed.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_aafb27d160b4397cd8bb99cc8bf2f6fe.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8600c8cb1d41881ec04734a0d6ce92c8.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_9d00a549d38bea667180e7c73c27f34f.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_6674c315b4045d6bb6b7a676ee3e2e13.fxo` | 882,408 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_367ead5c6e11e918c90a9ce0f4eae082.fxo` | 882,352 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8eb50acee306b705710d569dbcbe826f.fxo` | 882,352 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_83e3ec975ef32692affb1a157de4d501.fxo` | 880,560 |
| `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_620b333151cf1e3e7a60bba10f73ce6e.fxo` | 880,560 |


## 3.3  `data2.rda`

**Role: all 2D UI artwork — icon atlases, backgrounds, and the compiled Phoenix UI scenes.**

42,008 members / 2,213,797,195 B, but only **14,353 live** (34 %): two thirds of this archive has
been re-shipped by `data10`/`data11`.

- `data/ui/2kimages` — 35,536 members, 2,057,093,876 B.
- `data/ui/studio` — 6,415 members, 144,732,916 B (atlases + `generated/` scenes).
- `data/ui/runtimepng` 18, `data/ui/credits` 36, `data/ui/placeholderimgages` 2, one
  `data/ui/*.json` (2,551,430 B).
- Extensions: `.dds` 35,622 (2,176,658,908 B), extension-less 6,374 (29,240,240 B), `.png` 11,
  `.json` 1.

Decoded documents:

- `data/ui/2kimages/main/3dicons/machine_items/icon_pruning_material_1_0.dds` (22,020 B) — DDS
  header: `DDS ` magic, `dwFlags` 0x000A1007, height 128, width 128, pitch/linear-size 16,384,
  `mipMapCount` 8, `fourCC` `DX10`, DX10 header `dxgiFormat = 98` (`DXGI_FORMAT_BC7_UNORM`),
  `resourceDimension = 3` (`TEXTURE2D`), `arraySize = 0`. So the UI atlases are **BC7 with a full
  mip chain**, not plain BGRA.
- `data/ui/studio/generated/worldmapscene` (8,950 B) — no extension, magic `50 48 58 53` = `PHXS`,
  i.e. a compiled Phoenix UI scene (`phoenix_gui.fx` is the matching shader in `data1`). The 6,374
  extension-less members are these scenes.

Contains: ui ✔ only. No islands, graphics, config, shaders or audio.


- archive file: 2,237,322,755 B
- members: 42,008
- live records in file.db: 14,353
- total member bytes: 2,213,797,195  (equals the archive file minus 23,525,560 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/ui/2kimages` | 35,536 | 2,057,093,876 |
| `data/ui/studio` | 6,415 | 144,732,916 |
| `data/ui/runtimepng` | 18 | 7,644,913 |
| `data/ui` | 1 | 2,551,430 |
| `data/ui/credits` | 36 | 1,373,033 |
| `data/ui/placeholderimgages` | 2 | 401,027 |

| extension | members | bytes |
|---|---:|---:|
| `.dds` | 35,622 | 2,176,658,908 |
| `(none)` | 6,374 | 29,240,240 |
| `.png` | 11 | 5,346,617 |
| `.json` | 1 | 2,551,430 |

| largest members | bytes |
|---|---:|
| `data/ui/studio/atlases/insession_0.dds` | 22,369,796 |
| `data/ui/studio/atlases/icons_3dicons_0.dds` | 22,369,796 |
| `data/ui/2kimages/fpp/icons/icons_0.dds` | 22,368,384 |
| `data/ui/studio/atlases/gamecreationprofiles_0.dds` | 11,184,996 |
| `data/ui/studio/atlases/icons_3dspecialist_0.dds` | 11,184,996 |
| `data/ui/studio/atlases/icons_dlc06_africa_0.dds` | 5,592,580 |
| `data/ui/studio/atlases/icons_3dicons_1.dds` | 5,592,580 |
| `data/ui/studio/atlases/icons_3dicons02_0.dds` | 5,592,580 |
| `data/ui/2kimages/console/assets/backgrounds/bg_transition_clouds_0.dds` | 5,592,580 |
| `data/ui/studio/atlases/icons_dlc08_dlc09_tourismhighlife_0.dds` | 5,592,580 |


## 3.4  `data3.rda`

**Role: every movie — campaign cinematics, credits, UI video.**

65 members / 9,092,751,212 B (58 live). All under `data/ui/video`.

- `.bk2` 59 files, 8,807,056,844 B; `.bik` 6 files, 285,694,368 B.
- Largest: `credits_eng.bk2` 2,031,803,008 B, `credits_ger.bk2` 2,013,740,272 B,
  `campaign/campaign_movie_02.bk2` 570,099,340 B, `campaign_movie_07.bk2` 478,187,680 B,
  `campaign_movie_08.bk2` 412,310,836 B.

Decoded: `data/ui/video/work_in_progress_2k.bk2` (589,880 B) header —
`4B 42 32 6A` = `KB2j`, version field `0x00090030`, then width `0x780` = 1920 and height `0x438` =
1080 at offsets 0x14/0x18, and `0x7530` = 30000 at 0x1C (frame count — INFERRED from the value and
the file name, not from a documented Bink 2 layout).

9.09 GB, **19.9 % of the 45.80 GB in `data0..data11`**, for content that has nothing to do with the
island. Any full-install size estimate that includes this archive is dominated by video.

Contains: video ✔ only.


- archive file: 9,092,788,436 B
- members: 65
- live records in file.db: 58
- total member bytes: 9,092,751,212  (equals the archive file minus 37,224 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/ui/video` | 65 | 9,092,751,212 |

| extension | members | bytes |
|---|---:|---:|
| `.bk2` | 59 | 8,807,056,844 |
| `.bik` | 6 | 285,694,368 |

| largest members | bytes |
|---|---:|
| `data/ui/video/credits_eng.bk2` | 2,031,803,008 |
| `data/ui/video/credits_ger.bk2` | 2,013,740,272 |
| `data/ui/video/campaign/campaign_movie_02.bk2` | 570,099,340 |
| `data/ui/video/campaign/campaign_movie_07.bk2` | 478,187,680 |
| `data/ui/video/campaign/campaign_movie_06.bk2` | 453,735,944 |
| `data/ui/video/campaign/campaign_movie_08.bk2` | 412,310,836 |
| `data/ui/video/campaign/campaign_movie_09.bk2` | 392,851,624 |
| `data/ui/video/campaign/campaign_movie_03.bk2` | 338,097,300 |
| `data/ui/video/campaign/campaign_movie_05.bk2` | 336,311,964 |
| `data/ui/video/campaign/campaign_movie_12.bk2` | 285,097,732 |


## 3.5  `data4.rda`

**Role: fonts and text blacklists. Nothing else.**

32 members / 45,517,945 B (24 live).

- `data/fonts` 20 files: `.ttf` 15 (20,986,548 B), `.ttc` 5 (24,461,806 B).
  Largest: `dfpt_b5.ttf` 8,144,116 B, `dfhei5a.ttf` 8,062,792 B, `df-soukaisho-w7.ttc` 7,667,606 B,
  `df-kyoukasho-w4.ttc` 6,090,242 B, `31df-udmarugothic-w4.ttc` 4,090,762 B,
  `32df-udmarugothic-w6.ttc` 4,072,378 B (CJK faces), plus the Latin `kelvinch*` family.
- `data/blacklists` 12 `.txt` (69,591 B).

Decoded: `data/blacklists/english.txt` (16,669 B) is one case-insensitive word regex per line —
`(?i)\bwww[^\s]*\b`, `(?i)\bzipperhead\b`, `(?i)\bwixer\b`, … — a chat/name profanity filter.
Note `brazilian.txt`, `chinese.txt`, `japanese.txt`, `korean.txt`, `taiwanese.txt` are **0 bytes** in
this archive; only 8 of the 12 language blacklists carry content.

Contains: none of the content categories — fonts and filters only.


- archive file: 45,536,721 B
- members: 32
- live records in file.db: 24
- total member bytes: 45,517,945  (equals the archive file minus 18,776 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/fonts` | 20 | 45,448,354 |
| `data/blacklists` | 12 | 69,591 |

| extension | members | bytes |
|---|---:|---:|
| `.ttf` | 15 | 20,986,548 |
| `.txt` | 12 | 69,591 |
| `.ttc` | 5 | 24,461,806 |

| largest members | bytes |
|---|---:|
| `data/fonts/dfpt_b5.ttf` | 8,144,116 |
| `data/fonts/dfhei5a.ttf` | 8,062,792 |
| `data/fonts/df-soukaisho-w7.ttc` | 7,667,606 |
| `data/fonts/df-kyoukasho-w4.ttc` | 6,090,242 |
| `data/fonts/31df-udmarugothic-w4.ttc` | 4,090,762 |
| `data/fonts/32df-udmarugothic-w6.ttc` | 4,072,378 |
| `data/fonts/df-udgothic-w6.ttc` | 2,540,818 |
| `data/fonts/kelvinch-italic.ttf` | 777,924 |
| `data/fonts/kelvinch-bolditalic.ttf` | 723,256 |
| `data/fonts/kelvinch-bold.ttf` | 662,452 |


## 3.6  `data5.rda`

**Role: session/map templates — the layouts that place island bundles on a world map.**

213 members / 26,216,712 B (88 live). All under `data/sessions/maps`: **71 `.a7t` + 71 `.a7tinfo` +
71 `.a7te`** — exactly three files per template.

- Largest: `campaign/moderate/campaign_chapter01_moderate_01.a7t` 6,785,923 B,
  `campaign/colony01/campaign_prologue_colony01.a7t` 4,475,186 B, then the `pool/moderate/*` set at
  ~325,9xx B each and `pool/colony01/*` at ~210,388 B.
- 73 distinct `.a7t` paths exist across `data0..data11`; `data5` holds 71 of them, `data10` 55 and
  `data11` 35 overrides (162 members total).

Decoded documents:

- `…/moderate_ll_01.a7tinfo` (1,300 B) — FileDB **v1**, 7 tag names / 6 attribute names:
  tags `MapTemplate`, `RandomlyPlacedThirdParties`, `TemplateElement`, `Element`, `Difficulty`,
  `Config`, `Type`; attributes `Size` (8 B), `PlayableArea` (16 B), `ElementCount` (4 B),
  `ElementType` (4 B), `Position` (8 B), `id` (2 B). Tree: `MapTemplate[Size, PlayableArea,
  ElementCount]` → `RandomlyPlacedThirdParties` and repeated `TemplateElement[ElementType]` →
  `Element[Position, Size]` → `Difficulty` / `Config` → `Type[id]` / `Difficulty`. That is the map's
  playable rectangle plus the list of third-party/region slots.
- `…/moderate_ll_01.a7te` (29,182 B) — plain XML `<AnnoEditorLevel>`, `FileVersion` 3,
  `Dimensions` X/Z 2048 × 2048, `ChunkSize` 64 × 64, then `Chunks/Column/Chunk` lists (`0x0`,
  `0x1`, …). This is the editor-level chunk grid.
- `…/moderate_ll_01.a7t` (209,420 B) — **not** FileDB (`--doc` rejects it). First bytes are
  `Resource File V2.2`, i.e. the same bundle container as `.a7m`.

Contains: maps ✔ only.


- archive file: 26,336,816 B
- members: 213
- live records in file.db: 88
- total member bytes: 26,216,712  (equals the archive file minus 120,104 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/sessions/maps` | 213 | 26,216,712 |

| extension | members | bytes |
|---|---:|---:|
| `.a7t` | 71 | 24,269,718 |
| `.a7tinfo` | 71 | 93,289 |
| `.a7te` | 71 | 1,853,705 |

| largest members | bytes |
|---|---:|
| `data/sessions/maps/campaign/moderate/campaign_chapter01_moderate_01/campaign_chapter01_moderate_01.a7t` | 6,785,923 |
| `data/sessions/maps/campaign/colony01/campaign_prologue_colony01/campaign_prologue_colony01.a7t` | 4,475,186 |
| `data/sessions/maps/pool/moderate/moderate_snowflake_ll_01/moderate_snowflake_ll_01.a7t` | 325,916 |
| `data/sessions/maps/pool/moderate/moderate_atoll_ll_01/moderate_atoll_ll_01.a7t` | 325,916 |
| `data/sessions/maps/pool/moderate/moderate_islandarc_ll_01/moderate_islandarc_ll_01.a7t` | 325,915 |
| `data/sessions/maps/pool/moderate/moderate_atoll_ls_01/moderate_atoll_ls_01.a7t` | 325,915 |
| `data/sessions/maps/pool/moderate/moderate_corners_ll_01/moderate_corners_ll_01.a7t` | 325,914 |
| `data/sessions/maps/pool/moderate/moderate_islandarc_lm_01/moderate_islandarc_lm_01.a7t` | 325,914 |
| `data/sessions/maps/pool/moderate/moderate_atoll_lm_01/moderate_atoll_lm_01.a7t` | 325,914 |
| `data/sessions/maps/pool/moderate/moderate_islandarc_ls_01/moderate_islandarc_ls_01.a7t` | 325,914 |


## 3.7  `data6.rda`

**Role: the island content itself — every island bundle plus its terrain pages, meshes and map images.**

83,487 members / 9,126,762,284 B; **69,256 live** (83 %). Everything is under
`data/sessions/islands`. The archive is dominated by three extensions — `.dds` 39,152 members /
5.35 GB, `.ctt` 29,421 / 2.03 GB, `.tmc` 14,157 / 1.19 GB — with 132 `.a7m` bundles and 132
`.a7minfo` files on top.

Split by role inside each island's `_gamedata/<island>/` folder (counted over `data6`, `data7`,
`data10`, `data11`):

| sub-folder | files | bytes |
|---|---:|---:|
| `tintmaps/<level>/<x>x<y>.dds` | 43,244 | 5,673,612,800 |
| `normalmaps/<level>/<x>x<y>.ctt` | 32,410 | 2,297,418,792 |
| `meshes/<level>/<x>x<y>.tmc` | 16,041 | 1,426,078,040 |
| island root (`activemapimage_*`, `gamemapimage_*`, `mapimage_*`) | 483 `.dds` + 459 `.png` | 673,147,262 |

Decoded documents — `moderate_l_01.a7m` expanded with
`--dump-island "<game>" "moderate_l_01" <out>` (564 files: `bundle/` + `pages/`):

- **`rd3d.xml`** (23,523,277 B) — the terrain document, `<Terrain>` version 2:
  `GridWidth`/`GridHeight` **12288**, `NodeSize` **32**, `UnitScale` **0.03125**,
  `MaterialMapWidth`/`Height` **768**, `MaterialIDBlockSize` **2**, `TintMapWidth`/`Height`
  **1536**, `GritMapWidth`/`Height` **768**, `PageSize` **512**, `MinMeshLevel` **2**,
  `TintPageSize` **512**, `NodesPerMeshCluster` **32**, `UsingSplitImageHeightMaps` True,
  `HeightPageBorderTexels` **8**, `NodeSizeWS` **1**. `Levels` then holds **10** levels with
  `LevelSizeX/Z` 384, 192, 96, 48, 24, 12, 6, 3, 2, 1 and `NodeSizeWS` 1, 2, 4, 8, 16, 32, 64,
  128, 256, 512.
  After the levels: `MaterialIDs2` (bit-packed `uint32` per material cell), `MaterialAlphas2`
  (one `uint32` per cell), `TintsMap` 384×384, `GritMap2` 192×192, `SlushMap` 192×192,
  `AllNormalMapLevels`, `TintMapLevels` (per-level `Flags` masks at 24, 12, 6, 3, 2, 1 plus a
  384×384 `BaseTextureData`), `CoarseHeightMap` **769×769**, and `WaterInfos` / `WaterFlow`
  (192×192 each).
- **`rd3d.data`** (11,038,181 B) — the binary side of the same document.
- **`gamedata.xml`** (5,273,630 B) — `FileVersion` 8, `GameSessionManager/SessionSettings`:
  **`GlobalAmbientName` = `Moderate_01`**, `PlayableArea` `0 0 384 384`,
  **`VegetationPropSetName` = `Moderate`**; `TerrainManager/WorldSize` `384 384` and
  `HeightMap` **769×769**; `SessionCameraManager/EditorSavedCameraStates`;
  `AreaManagerData` → `AreaObjectManager` → `ObjectGroupFilterCollection` +
  `ObjectGroupCollection/ObjectGroups` (groups named `New Group`, `New Group 1`, … holding
  `GameObjects` GUID lists). This is where the island's ambient set and prop set are chosen —
  `Moderate_01` resolves to `data0`'s `ambientsettings/local/moderate_01.xml`, `Moderate` to
  `data0`'s `prop_sets/prop_sets.xml`.
- **`gamedata.data`** (1,852,314 B) — binary side of the gamedata document.
- `…/moderate_l_01.a7minfo` (3,171 B) — FileDB v1: tags `ActiveMapGrid`, `ObjectMetaInfo`,
  `SlotObjects`, `value`, `Version`, `VersionList`, `MapSource`; attributes `MapSize`, `x`, `y`,
  `bits`, `ActiveMapRect`, `id`, `ObjectId`, `ObjectGuid`, `Position`, `FileTypeName`,
  `FileVersion`, `SourceMap`. `MapSource` holds the island's own archive path. **Live copy = `data6`.**
- The `_gamedata/…/meshes/<level>/<x>x<y>.tmc` files are the terrain mesh chunks the
  `meshes` folder name and the `Levels` ladder above describe; `normalmaps/*.ctt` are the height
  pages. (This matches the project's existing note that `L0/L1` pages ship as placeholders while
  `L2` is filled — the level ladder in `rd3d.xml` is where `MinMeshLevel = 2` comes from.)

Contains: islands ✔ only. No config, shaders, audio, video.


- archive file: 9,173,515,828 B
- members: 83,487
- live records in file.db: 69,256
- total member bytes: 9,126,762,284  (equals the archive file minus 46,753,544 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/sessions/islands` | 83,487 | 9,126,762,284 |

| extension | members | bytes |
|---|---:|---:|
| `.dds` | 39,152 | 5,353,284,080 |
| `.ctt` | 29,421 | 2,027,113,173 |
| `.tmc` | 14,157 | 1,187,266,265 |
| `.png` | 396 | 314,205,182 |
| `.a7m` | 132 | 244,547,733 |
| `.a7minfo` | 132 | 276,433 |
| `.a7me` | 97 | 69,418 |

| largest members | bytes |
|---|---:|
| `data/sessions/islands/pool/colony01/colony01_l_03/colony01_l_03_river_01.a7m` | 4,203,317 |
| `data/sessions/islands/pool/colony01/colony01_l_02/colony01_l_02_river_01.a7m` | 4,189,237 |
| `data/sessions/islands/pool/colony01/colony01_l_03/colony01_l_03.a7m` | 4,125,965 |
| `data/sessions/islands/pool/colony01/colony01_l_02/colony01_l_02.a7m` | 4,102,921 |
| `data/sessions/islands/pool/colony01/colony01_l_04/colony01_l_04_river_01.a7m` | 3,811,920 |
| `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01_river_01.a7m` | 3,779,630 |
| `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_atoll_01/campaign_colony01_atoll_01.a7m` | 3,775,878 |
| `data/sessions/islands/pool/colony01/colony01_l_04/colony01_l_04.a7m` | 3,750,257 |
| `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7m` | 3,741,738 |
| `data/sessions/islands/pool/moderate/moderate_l_05/moderate_l_05_river_01.a7m` | 3,699,797 |


## 3.8  `data7.rda`

**Role: a development benchmark fixture, not gameplay content.**

859 members / 146,122,747 B; **862 live records**, i.e. three more than physical members — those are
virtual `*.a7m|<member>` records (see §2.5), which is also why this archive shows live > physical.

All under `data/sessions/_benchmark`:

- `islands/benchmark_island/benchmark_island.a7m` 3,174,290 B, `.a7minfo` 2,336 B, `.a7me` 1,015 B
- `template/benchmark_session.a7t` 2,943,908 B, `.a7te` 29,182 B, `.a7tinfo` 1,759 B
- 446 `.dds` (60,940,236 B), 260 `.ctt` (18,536,178 B), 144 `.tmc` (57,924,943 B), 3 `.png`

Decoded: `benchmark_island.a7minfo` (2,336 B) decodes as the same FileDB v1 layout as every other
island (`MapSource`, `Version/VersionList`, `ObjectMetaInfo/SlotObjects`).

The island is structurally complete (a real `rd3d`/`gamedata` bundle plus pages and meshes), so it
can be used as a fixed-size render fixture, but it is **not** a shipped island — its path is
`data/sessions/_benchmark/`, and the project's audit rules already treat it as the one allowed
non-PASS island fixture.

Contains: islands (benchmark) ✔, maps (benchmark template) ✔.


- archive file: 146,604,611 B
- members: 859
- live records in file.db: 862
- total member bytes: 146,122,747  (equals the archive file minus 481,864 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/sessions/_benchmark` | 859 | 146,122,747 |

| extension | members | bytes |
|---|---:|---:|
| `.dds` | 446 | 60,940,236 |
| `.ctt` | 260 | 18,536,178 |
| `.tmc` | 144 | 57,924,943 |
| `.png` | 3 | 2,568,900 |
| `.a7t` | 1 | 2,943,908 |
| `.a7me` | 1 | 1,015 |
| `.a7m` | 1 | 3,174,290 |
| `.a7te` | 1 | 29,182 |
| `.a7tinfo` | 1 | 1,759 |
| `.a7minfo` | 1 | 2,336 |

| largest members | bytes |
|---|---:|
| `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` | 3,174,290 |
| `data/sessions/_benchmark/template/benchmark_session.a7t` | 2,943,908 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/activemapimage.png` | 1,530,725 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/activemapimage_0.dds` | 1,398,276 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/meshes/3/0x0.tmc` | 1,285,594 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/gamemapimage_0.dds` | 1,070,660 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/meshes/4/0x0.tmc` | 879,120 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/meshes/2/0x1.tmc` | 744,129 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/meshes/2/1x1.tmc` | 732,743 |
| `data/sessions/_benchmark/islands/benchmark_island/_gamedata/benchmark_island/meshes/1/1x3.tmc` | 722,827 |


## 3.9  `data8.rda`

**Role: all 3D graphics assets — building/prop/vehicle/unit models, their materials, the terrain
material XMLs and the sky/effect textures.**

34,177 members / 11,593,652,470 B (21,031 live, 62 %). The largest archive in the range, and 93 % of
its bytes are `.dds` (13,749 members, 10,827,442,572 B). After that: `.rdm` 8,307 (568,434,629 B),
`.ifo` 3,897, `.cfg` 3,024, `.bfg` 2,972, `.prp` 1,271, `.fc` 565, `.rdp` 222, `.xml` 114,
`.png` 31, `.ani` 25.

Largest: `effects/sky/skybox_earth2048_01_night.dds` 33,554,720 B,
`effects/sky/skybox_earth2048_01.dds` 33,554,720 B,
`effects/sky/anno_panorama_large_with_sun.dds` 33,554,528 B, then many 22,369,796 B 4k maps.

Decoded documents:

- `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.cfg` (5,801 B) — `<Config>`
  `ConfigType` MAIN, `RenderPropertyFlags` **131456**, `Center` (0, 0.5, 0), `Extent`
  (1.014648, 0.5, 1.875), `Radius` 2.189780, `Mass`/`Drag` 1.0, then `Models/Config`
  (`ConfigType` MODEL) → `Materials/Config` (`ConfigType` MATERIAL) with `ShaderID` **8**,
  `VertexFormat` **`P4h_N4b_G4b_B4b_T2h`**, `METALLIC_TEX_ENABLED` 0, `cMetallic` 0,
  `cAmbientOcclusion` 1, **`cUseTerrainTinting` 0**, **`cUseTerrainGrit` 0**,
  `SEPARATE_AO_TEXTURE` 0, `NIGHT_GLOW_ENABLED` 0, `DIFFUSE_ENABLED` 0 / `NORMAL_ENABLED` 0 with the
  `default_model_*` fallbacks, `cDiffuseColor` 0.85/0.85/0.85, `cGlossinessFactor` 1,
  `cAlphaRef` 0.5, `cOpacity` 1. This is the per-object material document: the shader id, the
  vertex layout and the terrain-tinting/grit switches a prop inherits.
- `data/graphics/buildings/3rd_party/3rd_party_01/3rd_party_01.ifo` (1,405 B) — `<Info>` with
  `BoundingBox`/`MeshBoundingBox` (`Position`, `Rotation` quaternion, `Extents`).
- `data/graphics/buildings/3rd_party/3rd_party_01/rdm/3rd_party_01_lod0.rdm` (105,669 B) — magic
  `52 44 4D 01` (`RDM\x01`), version field `0x14` (20), then counts. The `.rdm` set is the
  per-LOD mesh; the same extension is also used for animation under
  `data/graphics/portraits/<name>/anim/*.rdm`.
- `data/graphics/landscape/terrain/{moderate,terra,texture_pool,…}/*.xml` — the 336–354 B material
  documents that `data0`'s `terra_01.xml` points at (e.g. `moderate/m_beach_01.xml` 339 B,
  `terra/s_beach_02.xml` 351 B). **Live copy = `data8`.** Without this archive the material set in
  `data0` cannot be resolved.

Contains: graphics ✔ only.


- archive file: 11,612,792,894 B
- members: 34,177
- live records in file.db: 21,031
- total member bytes: 11,593,652,470  (equals the archive file minus 19,140,424 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/graphics/buildings` | 16,166 | 6,458,066,874 |
| `data/graphics/portraits` | 930 | 1,302,678,395 |
| `data/graphics/landscape` | 1,673 | 961,408,086 |
| `data/graphics/props` | 4,116 | 792,662,938 |
| `data/graphics/effects` | 1,456 | 497,773,565 |
| `data/graphics/campaign` | 1,248 | 492,361,653 |
| `data/graphics/ui` | 982 | 429,989,352 |
| `data/graphics/vehicle` | 1,762 | 418,898,524 |
| `data/graphics/units` | 4,267 | 94,963,022 |
| `data/graphics/quest` | 1,394 | 84,490,435 |
| `data/graphics/shared_textures` | 166 | 60,307,315 |
| `data/graphics/cutout_objects` | 8 | 38,414 |
| `data/graphics/particles` | 3 | 10,655 |
| `data/graphics/emptydummy` | 6 | 3,242 |

| extension | members | bytes |
|---|---:|---:|
| `.dds` | 13,749 | 10,827,442,572 |
| `.rdm` | 8,307 | 568,434,629 |
| `.ifo` | 3,897 | 18,036,182 |
| `.cfg` | 3,024 | 41,817,526 |
| `.bfg` | 2,972 | 52,332,121 |
| `.prp` | 1,271 | 1,618,886 |
| `.fc` | 565 | 17,535,987 |
| `.rdp` | 222 | 46,830,923 |
| `.xml` | 114 | 39,151 |
| `.png` | 31 | 16,723,195 |
| `.ani` | 25 | 2,841,298 |

| largest members | bytes |
|---|---:|
| `data/graphics/effects/sky/skybox_earth2048_01_night.dds` | 33,554,720 |
| `data/graphics/effects/sky/skybox_earth2048_01.dds` | 33,554,720 |
| `data/graphics/effects/sky/anno_panorama_large_with_sun.dds` | 33,554,528 |
| `data/graphics/ui/3d_objects/world_map/maps/world_spec_0.dds` | 22,369,796 |
| `data/graphics/buildings/public/monument_01/monument_01_02/maps/monument_01_02_metal_0.dds` | 22,369,796 |
| `data/graphics/ui/3d_objects/world_map/maps/polar_01_normal_0.dds` | 22,369,796 |
| `data/graphics/ui/3d_objects/world_map/maps/afric_01_diff_0.dds` | 22,369,796 |
| `data/graphics/buildings/3rd_party/3rd_party_06/maps/3rd_party_06_norm_0.dds` | 22,369,796 |
| `data/graphics/ui/3d_objects/world_map/maps/africa_01_normal_0.dds` | 22,369,796 |
| `data/graphics/ui/3d_objects/world_map/maps/south_america_01_normal_0.dds` | 22,369,796 |


## 3.10  `data9.rda`

**Role: the Wwise audio banks.**

391 members / 897,702,000 B, but only **26 live records** — 26 of 391 members. Almost all of this
archive is superseded by `data11` and later archives. All under
`data/sound/generatedsoundbanks/windows`.

- `.bnk` 51 (536,854,948 B), `.wem` 180 (148,258,845 B), `.json` 54 (107,778,051 B),
  `.xml` 54 (98,116,014 B), `.txt` 52 (6,694,142 B).
- Largest: `2949497804.bnk` 100,675,669 B, `soundbanksinfo.json` 96,891,748 B,
  `soundbanksinfo.xml` 88,315,085 B, `626315635.bnk` 82,280,101 B, `3315413841.bnk` 47,654,411 B.
- Each bank ships a per-bank `.json`/`.xml`/`.txt` triple (event/media lists) next to the `.bnk`.

Decoded: `soundbanksinfo.json` (96,891,748 B) is a Wwise `SoundBanksInfo` document —
`Platform` `Windows`, `BasePlatform` `Windows`, `SchemaVersion` `12`, `SoundbankVersion` `135`.
The `.bnk`/`.wem` payload is Wwise-encoded and not decoded here.

**Live check:** `--find` reports `soundbanksinfo.json` = **97,994,431 B**, which is neither
`data9`'s 96,891,748 B nor `data11`'s 25,937,428 B. The audio the game actually loads is therefore
assembled from a later archive, and this archive's 897 MB is mostly dead weight on disk.

Contains: audio ✔ only.


- archive file: 897,921,784 B
- members: 391
- live records in file.db: 26
- total member bytes: 897,702,000  (equals the archive file minus 219,784 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/sound/generatedsoundbanks` | 391 | 897,702,000 |

| extension | members | bytes |
|---|---:|---:|
| `.wem` | 180 | 148,258,845 |
| `.json` | 54 | 107,778,051 |
| `.xml` | 54 | 98,116,014 |
| `.txt` | 52 | 6,694,142 |
| `.bnk` | 51 | 536,854,948 |

| largest members | bytes |
|---|---:|
| `data/sound/generatedsoundbanks/windows/2949497804.bnk` | 100,675,669 |
| `data/sound/generatedsoundbanks/windows/soundbanksinfo.json` | 96,891,748 |
| `data/sound/generatedsoundbanks/windows/soundbanksinfo.xml` | 88,315,085 |
| `data/sound/generatedsoundbanks/windows/626315635.bnk` | 82,280,101 |
| `data/sound/generatedsoundbanks/windows/3315413841.bnk` | 47,654,411 |
| `data/sound/generatedsoundbanks/windows/461860370.bnk` | 43,069,769 |
| `data/sound/generatedsoundbanks/windows/1420252963.bnk` | 25,751,588 |
| `data/sound/generatedsoundbanks/windows/13263509.bnk` | 25,479,517 |
| `data/sound/generatedsoundbanks/windows/1667115064.bnk` | 19,591,513 |
| `data/sound/generatedsoundbanks/windows/3095918452.bnk` | 14,911,769 |


## 3.11  `data10.rda`

**Role: a content-overlay archive — it re-ships gamedata, UI, graphics and island/map files that also
exist in `data0`/`data2`/`data5`/`data6`/`data8`, and adds a `data/dm/` model tree.**

3,536 members / 505,323,719 B, but only **971 live** (27 %): most of it is an override layer whose
records are themselves partly superseded by `data11`. The two biggest blocks are the gamedata export
(`data/config/export`, 6 members, 95,835,498 B) and a model tree under `data/dm/graphics`
(585 members, 72,106,812 B). Extensions: extension-less 1,301, `.dds` 522 (292,196,584 B),
`.xml` 335 (142,802,221 B), `.cfg` 286, `.bfg` 272, `.ifo` 245, `.rdm` 209 (20,256,701 B),
`.ctt` 72, `.a7t` 55, `.a7tinfo` 55, `.fc` 51, `.prp` 43, `.json` 43, `.tmc` 26, `.a7m` 2,
`.a7minfo` 2.

Decoded documents:

- `data/config/export/main/asset/assets.xml` (94,703,756 B) — **50,580 `<Asset>` / 59,087
  `<Template>`**, i.e. *fewer* assets and *more* templates than `data0`'s copy (51,260 / 58,562).
  So this is not a superset of `data0`; it is a different export snapshot. Superseded (live
  `assets.xml` = 289,292,488 B).
  Siblings: `properties.xml` 445,830 B, `templates.xml` 685,816 B, plus `.checksum` files (32 B).
- `data/config/engine/material_sets/p_test_01.xml` (6,752 B) — a **test** material set whose every
  texture path is under `test_data/graphics/landscape/terrain/polar/…`
  (`p_grit_01_diff.png`, `p_mountain_01_diff.png`, `p_mountain_01_norm.png`,
  `p_refraction_01.png`), `GritTiling` 4, `GritAlphaSharpness` 5, `GritSlope` 0.2, `CliffTiling` 4,
  `CliffAlphaSharpness` 5, `CliffSlope` 0.2, `SubSurfaceTiling` 8, `SubSurfaceDistortion` 0.5,
  `SubSurfaceDepth` 0.2, empty `Slush*`. **`test_data/` does not exist in any of `data0..data11`**
  (0 members), so these paths are `NOT FOUND` at runtime — a `RenderOmission` if such a set is ever
  selected. Byte-identical to `data11`'s `arctic_01_test.xml`.
- `data/dm/graphics/...` — `.bfg`/`.cfg`/`.ifo` model sets prefixed `dm_`
  (`dm_big_mine_projectile`, `dm_regular_mine_projectile`, `dm_propaganda_impact_01/02`, …).
  `data0`'s `unit_scales.xml` references `data/dm/graphics/quest/new_quest_units` as a scale root, so
  `data/dm/` is a parallel graphics tree for content added after the base set (INFERRED from that
  reference; the `dm` prefix is not documented in anything read).
- Overrides inside `data0..11`: 2 island bundles (`campaign_moderate_enemy01_01.a7m`,
  `moderate_3rdparty02_01.a7m`), 55 map templates, 1,076 UI files shared with `data2`+`data11`,
  603 building files shared with `data8`.

Contains: config ✔, gamedata ✔, graphics ✔, islands ✔, maps ✔, ui ✔, localization (texts) ✔.
No shaders, no audio.


- archive file: 535,930,895 B
- members: 3,536
- live records in file.db: 971
- total member bytes: 505,323,719  (equals the archive file minus 30,607,176 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/config/export` | 6 | 95,835,498 |
| `data/dm/graphics` | 585 | 72,106,812 |
| `data/graphics/props` | 20 | 66,071,742 |
| `data/ui/2kimages` | 244 | 53,958,256 |
| `data/ui/studio` | 1,617 | 52,464,135 |
| `data/config/gui` | 13 | 46,948,452 |
| `data/sessions/islands` | 133 | 37,664,523 |
| `data/graphics/buildings` | 608 | 36,269,286 |
| `data/graphics/portraits` | 22 | 26,907,602 |
| `data/sessions/maps` | 110 | 10,505,780 |
| `data/ui` | 2 | 2,574,238 |
| `data/graphics/quest` | 91 | 1,461,184 |
| `data/infotips` | 42 | 1,255,326 |
| `data/graphics/ui` | 5 | 495,489 |
| `data/config/http` | 1 | 319,653 |
| `data/graphics/vehicle` | 5 | 310,607 |
| `data/graphics/units` | 7 | 86,447 |
| `data/config/engine` | 7 | 30,263 |
| `data/graphics/effects` | 11 | 29,426 |
| `data/blacklists` | 2 | 26,652 |
| `data/config/online` | 1 | 1,304 |
| `data/graphics/shared_textures` | 1 | 648 |
| `data/config/portraitcam` | 3 | 396 |

| extension | members | bytes |
|---|---:|---:|
| `(none)` | 1,301 | 7,395,680 |
| `.dds` | 522 | 292,196,584 |
| `.xml` | 335 | 142,802,221 |
| `.cfg` | 286 | 4,747,073 |
| `.bfg` | 272 | 2,908,135 |
| `.ifo` | 245 | 1,761,437 |
| `.rdm` | 209 | 20,256,701 |
| `.ctt` | 72 | 4,734,219 |
| `.a7t` | 55 | 10,442,543 |
| `.a7tinfo` | 55 | 63,237 |
| `.fc` | 51 | 920,894 |
| `.prp` | 43 | 28,839 |
| `.json` | 43 | 2,661,185 |
| `.tmc` | 26 | 2,804,676 |
| `.png` | 6 | 6,286,183 |
| `.checksum` | 3 | 96 |
| *9 other extensions* (`.txt .a7m .html .portraitcamleft .bin .dat .ini .portraitcamright .portraitcam`) | 12 | 5,314,016 |

| largest members | bytes |
|---|---:|
| `data/config/export/main/asset/assets.xml` | 94,703,756 |
| `data/ui/studio/atlases/gamecreationprofiles_0.dds` | 22,369,796 |
| `data/ui/studio/atlases/icons_3dicons_0.dds` | 22,369,796 |
| `data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds` | 22,369,796 |
| `data/graphics/props/shared_textures/prop_atlas_4k_norm_0.dds` | 22,369,796 |
| `data/dm/graphics/portraits/narrative/anarchist/maps/anarchist_norm_0.dds` | 5,592,580 |
| `data/dm/graphics/portraits/narrative/anarchist/maps/anarchist_metal_0.dds` | 5,592,580 |
| `data/graphics/props/shared_textures/prop_atlas_4k_diff_1.dds` | 5,592,580 |
| `data/graphics/props/fences/maps/hedges_v02_diff_0.dds` | 5,592,580 |
| `data/dm/graphics/portraits/narrative/anarchist/maps/anarchist_diff_0.dds` | 5,592,580 |


## 3.12  `data11.rda`

**Role: DLC01 — "Sunken Treasures" — plus the next content-overlay layer (gamedata, camera, audio,
speech model, UI, buildings).**

12,255 members / 2,540,174,909 B (10,106 live, 82 %). The DLC content sits under `data/dlc01/`
(9,398 members, 1,790,955,559 B across `sessions` 8,483, `graphics` 886, `effects` 27, `ui` 2); the
rest is the overlay layer (gamedata export 101,322,796 B, sound banks 258,448,637 B, speech model
39,219,373 B, buildings, props, UI).

Extensions: `.dds` 4,801 (1,132,097,920 B), `.ctt` 2,657, `.tmc` 1,714, extension-less 1,370,
`.rdm` 645, `.xml` 251 (172,605,320 B), `.ifo` 157, `.cfg` 132, `.bfg` 130, `.png` 64,
`.a7tinfo` 56, `.prp` 51, `.rdp` 40, `.json` 38, `.a7t` 35, `.wem` 19, `.a7minfo` 18, `.a7m` 18,
`.a7me` 18, `.fc` 14.
Largest: `data/dlc01/ui/video/dlc01_movie_01.bk2` 240,826,716 B, `dlc01_movie_02.bk2`
166,705,788 B, `assets.xml` 100,107,100 B, `sound/…/2558193660.bnk` 45,564,444 B.

**Why this is DLC01 / Sunken Treasures:** the archive ships
`data/dlc01/sessions/maps/sunken_treasures/moderate_continental_01.a7t` (7,887,709 B) and 18 island
bundles under `data/dlc01/sessions/islands/pool/` (`moderate_c_01`, `moderate_dst_01…11`,
`moderate_battlesite_01…03`, `moderate_encounter_01`, `moderate_strandedsailor_01`,
`moderate_3rdparty06_01`). The `dlc01` root and the `sunken_treasures` folder name are shipped data.

Decoded documents:

- `data/config/engine/material_sets/terra_01_st.xml` (11,606 B) — the temperate material set again,
  but **not identical** to `data0`'s: 428 lines each, and exactly **one line differs** — the
  `GritSlopeThreshold` of **material ID 14** (`data/graphics/landscape/terrain/moderate/m_mountain_03.xml`,
  `Repetition` 4, `AlphaSharpness` 5, `GritEnabled` 1, `GritDirection` 1) is **0.100000** in
  `data0`'s `terra_01.xml` and **0.300000** here. Same 37 material IDs (0–21, 23–26, 30–39, 41).
- `data/config/engine/material_sets/arctic_01_test.xml` (6,752 B) — byte-identical (same SHA-256) to
  `data10`'s `p_test_01.xml`; again every texture path is `test_data/…/polar/…`, which is not
  shipped.
- `data/config/export/main/asset/assets.xml` (100,107,100 B) — **53,007 `<Asset>` / 62,312
  `<Template>`**, the largest of the three copies in `data0..11` (+1,747 assets, +3,750 templates
  over `data0`). Superseded (live = 289,292,488 B).
- `data/config/game/camera.xml` (4,280 B) — a larger camera preset set than `data0`'s 3,062 B copy;
  superseded by a 6,563 B live version.
- `data/sound/stt/en-us/` — 10 files: `acoustics/` (`feat.params`, `mdef` 2,959,176 B, `means`,
  `noisedict`, `readme`, `sendump` 1,969,024 B, `transition_matrices`, `variances`), plus
  `lang.dict` 3,401,298 B and `lang.lm.bin` 29,208,442 B — a Sphinx-style acoustic model and
  language model for speech recognition. This is the only speech model in `data0..11`.
- `data/sound/generatedsoundbanks/windows/` — 43 members (`.bnk`/`.wem` + manifests), 258,448,637 B,
  the audio override layer that supersedes most of `data9`.

Contains: islands ✔ (dlc01), maps ✔, graphics ✔, config ✔, gamedata ✔, audio ✔, localization ✔,
ui ✔. No shaders.


- archive file: 2,569,343,237 B
- members: 12,255
- live records in file.db: 10,106
- total member bytes: 2,540,174,909  (equals the archive file minus 29,168,328 B of path table)

| `data/<dir>` | members | bytes |
|---|---:|---:|
| `data/dlc01/sessions` | 8,483 | 1,034,492,730 |
| `data/dlc01/ui` | 2 | 407,532,504 |
| `data/dlc01/graphics` | 886 | 348,241,840 |
| `data/sound/generatedsoundbanks` | 43 | 258,448,637 |
| `data/graphics/props` | 91 | 159,874,756 |
| `data/config/export` | 6 | 101,322,796 |
| `data/graphics/buildings` | 553 | 63,823,972 |
| `data/config/gui` | 13 | 49,943,605 |
| `data/sound/stt` | 10 | 39,219,373 |
| `data/ui/2kimages` | 250 | 38,004,024 |
| `data/sessions/maps` | 89 | 12,497,738 |
| `data/sessions/islands` | 101 | 9,636,573 |
| `data/ui/studio` | 1,582 | 7,889,629 |
| `data/ui` | 2 | 2,845,765 |
| `data/graphics/effects` | 3 | 1,835,532 |
| `data/graphics/ui` | 15 | 1,792,593 |
| `data/infotips` | 31 | 1,364,524 |
| `data/dlc01/effects` | 27 | 688,485 |
| `data/config/http` | 1 | 320,179 |
| `data/graphics/units` | 41 | 243,528 |
| `data/config/engine` | 11 | 79,442 |
| `data/dm/graphics` | 8 | 58,670 |
| `data/graphics/campaign` | 3 | 12,697 |
| `data/config/game` | 1 | 4,280 |
| `data/graphics/shared_textures` | 1 | 773 |
| `data/config/portraitcam` | 2 | 264 |

| extension | members | bytes |
|---|---:|---:|
| `.dds` | 4,801 | 1,132,097,920 |
| `.ctt` | 2,657 | 247,035,222 |
| `.tmc` | 1,714 | 178,082,156 |
| `(none)` | 1,370 | 14,318,490 |
| `.rdm` | 645 | 33,077,686 |
| `.xml` | 251 | 172,605,320 |
| `.ifo` | 157 | 820,953 |
| `.cfg` | 132 | 1,813,319 |
| `.bfg` | 130 | 3,795,275 |
| `.png` | 64 | 30,621,519 |
| `.a7tinfo` | 56 | 74,617 |
| `.prp` | 51 | 56,793 |
| `.rdp` | 40 | 601,999 |
| `.json` | 38 | 29,433,876 |
| `.a7t` | 35 | 20,319,242 |
| `.wem` | 19 | 18,882,182 |
| *15 other extensions* (`.a7minfo .a7m .a7me .fc .bnk .txt .checksum .bin .portraitcam .html .bk2 .params .dat .a7te .dict`) | 95 | 656,538,340 |

| largest members | bytes |
|---|---:|
| `data/dlc01/ui/video/dlc01_movie_01.bk2` | 240,826,716 |
| `data/dlc01/ui/video/dlc01_movie_02.bk2` | 166,705,788 |
| `data/config/export/main/asset/assets.xml` | 100,107,100 |
| `data/sound/generatedsoundbanks/windows/2558193660.bnk` | 45,564,444 |
| `data/sound/generatedsoundbanks/windows/2949497804.bnk` | 44,484,837 |
| `data/sound/generatedsoundbanks/windows/626315635.bnk` | 34,686,746 |
| `data/sound/generatedsoundbanks/windows/1757759854.bnk` | 32,871,526 |
| `data/sound/generatedsoundbanks/windows/1037333703.bnk` | 32,871,526 |
| `data/sound/stt/en-us/lang.lm.bin` | 29,208,442 |
| `data/sound/generatedsoundbanks/windows/soundbanksinfo.json` | 25,937,428 |


## 4. Synthesis — what `data0..data11` collectively hold

**They are not a "base game" archive plus DLC archives. They are a content-type partition of one
early patch level, with a second, newer layer stacked on top in `data10`/`data11`.**

Each archive is essentially one asset class, and the class boundary is exact: 57,000/57,000 members
of `data1` are shaders, 83,487/83,487 members of `data6` are islands, 34,177/34,177 of `data8` are
graphics, 65/65 of `data3` are video, 391/391 of `data9` are audio, 213/213 of `data5` are session
maps. Only `data0` (config + scripts + gamedata + text), `data2` (UI) and the two overlay archives
`data10`/`data11` mix classes.

| archive | bytes | what it is | layer |
|---|---:|---|---|
| `data0` | 0.23 GB | engine/game config, exported gamedata (`assets.xml`), language texts, Python scripts | base config |
| `data1` | 9.24 GB | all shaders: `.fx`, `.fxh`, `.fxb`, 56,832 `.fxo` | base shaders, 100 % live |
| `data2` | 2.24 GB | UI artwork (BC7 atlases, Phoenix scenes) | base UI, 34 % live |
| `data3` | 9.09 GB | movies (`.bk2`/`.bik`) | base video |
| `data4` | 0.05 GB | fonts + profanity blacklists | base text |
| `data5` | 0.03 GB | session/map templates (`.a7t`/`.a7tinfo`/`.a7te`) | base maps, 41 % live |
| `data6` | 9.17 GB | island bundles + tint/normal/mesh pages | base islands, 83 % live |
| `data7` | 0.15 GB | benchmark island + benchmark session | dev fixture |
| `data8` | 11.61 GB | 3D graphics: buildings, props, landscape, effects, terrain materials | base graphics, 62 % live |
| `data9` | 0.90 GB | Wwise sound banks | base audio, **1 % live** |
| `data10` | 0.54 GB | overlay: gamedata export, UI, buildings, islands, maps, `data/dm/` models | **patch/overlay** |
| `data11` | 2.57 GB | **DLC01 "Sunken Treasures"** (`data/dlc01/…`) + overlay: gamedata, camera, audio, speech model, UI, buildings | **DLC + patch/overlay** |

Three observations that change how these archives must be used:

1. **A member's presence is not proof of use.** `data9` is 897 MB of audio with 26 live records.
   `data2` has 27,655 dead members. `data5` has 125 dead of 213. The live copy of `assets.xml`,
   `camera.xml`, `enginesettings/default.xml`, `prop_sets.xml`, `unit_scales.xml`,
   `ambientsettings/local/moderate_01.xml` and the sound-bank manifests is **not in `data0..data11`**
   (§2.3). Anything read from these archives has to be checked against `--find` before it is treated
   as the game's value.
2. **`data10`/`data11` override `data2`/`data5`/`data6`/`data8` in place.** Same paths, different
   bytes: 2,113 paths disagree in size. Two island bundles, 55 map templates, 1,076 UI files and 603
   building files are affected inside this range alone.
3. **`data11` is where the DLC boundary becomes visible**: everything under `data/dlc01/` is new
   content (8,483 session files, 886 graphics files, 18 islands, 1 map template, 2 DLC movies), while
   the rest of `data11` is a newer copy of base files.

## 5. Which archive is the base content, which are DLC / patch / audio / graphics

- **Base content** — `data0` (config/gamedata/text), `data1` (shaders), `data2` (UI), `data3`
  (video), `data4` (fonts), `data5` (maps), `data6` (islands), `data8` (graphics), `data9` (audio).
  Evidence: each holds one class only, and for `data1` every member is live.
- **Graphics** — `data8` (11.61 GB) and, inside `data11`, `data/dlc01/graphics` (348 MB) +
  `data/graphics/{props,buildings,effects,ui,units,shared_textures}`. `data2` is 2D UI graphics
  (BC7 atlases), not 3D.
- **Audio** — `data9` (Wwise banks), superseded by `data11`'s 43-member sound override and later
  archives. `data11` additionally ships the only speech model (`data/sound/stt/en-us`).
- **Patch / overlay** — `data10` (27 % live) and `data11` (82 % live). Both re-ship gamedata and
  content that also exists in earlier archives.
- **DLC** — `data11` = DLC01 "Sunken Treasures" (proven by the shipped
  `data/dlc01/sessions/maps/sunken_treasures/moderate_continental_01.a7t`). `data10`'s DLC identity is
  **not established**: it has no `dlcNN` root, only `data/dm/` and overrides. Whether `data/dm/` is a
  DLC tree or a base-game tree added in a patch is **INFERRED** (the only evidence is
  `data0`'s `unit_scales.xml` listing `data/dm/graphics/quest/new_quest_units` as a scale root).
- **Dev fixture** — `data7` (`data/sessions/_benchmark/`).
- **Out of scope but relevant**: `data12..data33` and `de_de0`/`en_us0`/`fr_fr0`/`ru_ru0` hold the
  remaining 59.5 % of the live tree. Localization is split: `data0` carries the 13 base
  `texts_*.xml`, the four language archives carry the patched/DLC text.

## 6. The archive/file pattern that matters for island rendering

This is the chain an island renderer has to follow, with the shipped path and field at each step.

**6.1 Session → map template** (`data5`, overridden by `data10`/`data11`)

```
data/sessions/maps/<pool>/<region>/<name>/<name>.a7t      "Resource File V2.2" bundle
data/sessions/maps/<pool>/<region>/<name>/<name>.a7tinfo  FileDB v1: MapTemplate{Size, PlayableArea,
                                                          ElementCount} + TemplateElement{ElementType}
                                                          → Element{Position, Size}
data/sessions/maps/<pool>/<region>/<name>/<name>.a7te    XML: Dimensions X/Z, ChunkSize X/Z, Chunk grid
```

**6.2 Island bundle** (`data6`; 18 more in `data11` under `data/dlc01/sessions/islands/`)

```
data/sessions/islands/<pool>/<region>/<island>/<island>.a7m        "Resource File V2.2" bundle
   └─ rd3d.xml      / rd3d.data      terrain document + binary side
   └─ gamedata.xml  / gamedata.data  session settings, heightmap, object groups
data/sessions/islands/<pool>/<region>/<island>/<island>.a7minfo    FileDB v1 metadata (MapSource, …)
data/sessions/islands/<pool>/<region>/<island>/<island>.a7me       one per island directory
data/sessions/islands/<pool>/<region>/<island>/_gamedata/<island>/tintmaps/<level>/<x>x<y>.dds
data/sessions/islands/<pool>/<region>/<island>/_gamedata/<island>/normalmaps/<level>/<x>x<y>.ctt
data/sessions/islands/<pool>/<region>/<island>/_gamedata/<island>/meshes/<level>/<x>x<y>.tmc
data/sessions/islands/<pool>/<region>/<island>/_gamedata/<island>/{active,game,}mapimage_{0.dds,.png}
```

`rd3d.xml` `<Terrain>` v2 gives every grid constant the viewer needs — read from the file, never
assumed:

| field | value in `moderate_l_01.a7m` |
|---|---|
| `GridWidth` / `GridHeight` | 12288 / 12288 |
| `NodeSize` | 32 |
| `UnitScale` | 0.03125 |
| `MaterialMapWidth` / `Height` | 768 / 768 |
| `MaterialIDBlockSize` | 2 |
| `TintMapWidth` / `Height` | 1536 / 1536 |
| `GritMapWidth` / `Height` | 768 / 768 |
| `PageSize` | 512 |
| `TintPageSize` | 512 |
| `MinMeshLevel` | 2 |
| `NodesPerMeshCluster` | 32 |
| `HeightPageBorderTexels` | 8 |
| `NodeSizeWS` | 1 |
| `Levels` | 10 levels, `LevelSizeX/Z` 384, 192, 96, 48, 24, 12, 6, 3, 2, 1; `NodeSizeWS` 1, 2, 4, 8, 16, 32, 64, 128, 256, 512 |
| `MaterialIDs2` / `MaterialAlphas2` | bit-packed material cells |
| `TintsMap` | 384 × 384 |
| `TintMapLevels` | `Flags` 24, 12, 6, 3, 2, 1 + 384 × 384 `BaseTextureData` |
| `CoarseHeightMap` | 769 × 769 |
| `WaterInfos` / `WaterFlow` | 192 × 192 each |

`gamedata.xml` gives the three names that pull in the look from `data0`:

```
GlobalAmbientName      = Moderate_01   → data/config/engine/ambientsettings/local/moderate_01.xml
VegetationPropSetName  = Moderate      → data/config/engine/prop_sets/prop_sets.xml
PlayableArea/WorldSize = 0 0 384 384   → TerrainManager/WorldSize + HeightMap 769×769
```

**6.3 Material set → per-material document → textures** (`data0` → `data8`)

```
data/config/engine/material_sets/terra_01.xml        (data0, live)
    <GritDiffuseTexture>  data\graphics\landscape\terrain\moderate\m_gras_02_diff.psd
    <CliffDiffuseTexture> data\graphics\landscape\terrain\moderate\m_underwater_01_diff.psd
    <CliffNormalTexture>  data\graphics\landscape\terrain\terra\t_mountain_01_norm.png
    <Material><ID>14</><FileName>data/graphics/landscape/terrain/moderate/m_mountain_03.xml</>
data/graphics/landscape/terrain/moderate/m_mountain_03.xml   (data8, live, 348 B)
data/graphics/landscape/terrain/moderate/m_mountain_03_{diff,norm,height}_{0,1,2}.dds   (data8)
```

The names in the material set end in `.psd` / `.png`, but **no `.psd` member exists in
`data0..data11`** (0 of 239,663). The shipped textures are a **split-mip chain**, one DDS file per
starting level:

| file | header |
|---|---|
| `m_gras_02_diff_0.dds` | 1024 × 1024, 11 mips, DX10 `dxgiFormat 98` (BC7) |
| `m_gras_02_diff_1.dds` | 512 × 512, 10 mips, BC7 |
| `m_gras_02_diff_2.dds` | 256 × 256, 9 mips, BC7 |

So `<base>_diff.psd` resolves to `<base>_diff_<N>.dds`. This material ships three files; others
ship further levels (`_3` 128 × 128, `_4` 64 × 64 — measured on `a_hill_01_diff` in
`RDA-DATA-12-22.md` §13.3, where 689 materials ship only their `_3`/`_4` files). Which level the
engine picks, and when, is **not established** by these archives — the selection rule is not in any
file read here, so a viewer must not hard-code one, and must probe the levels rather than assume a
three-entry ladder.

The material set is also **region-specific and version-specific**: `data0` ships `terra_01.xml`
(temperate), `south_america_01.xml`, plus test variants; `data11` ships `terra_01_st.xml` — the same
37 material IDs but material 14's `GritSlopeThreshold` is 0.3 instead of 0.1. Any viewer that assumes
one material set for all islands is wrong. The island does name its set: `Terrain/MaterialSetFileName`
in `rd3d.data` (`south_america_01.xml` for the colony01 islands, `RDA-DATA-23-33.md` §4.3; the
viewer reads the same field at `IslandSceneLoader.cs:164`). One trap: the `rd3d.xml` export of the
same document does **not** carry the attribute (0 occurrences in `moderate_l_01`'s dump), so a reader
that only looks at the XML sees no material set at all. `gamedata.xml` names the ambient and
vegetation prop sets only.

**6.4 Shaders** (`data1`, 100 % live)

```
data/shaders/fx/terrain.fx                       wrapper + feature toggles
data/shaders/include/terrain.fxh                 body (79,545 B)
data/shaders/include/constants_terrain.fxh       cbTerrainRenderParams / cbTerrainNode
data/shaders/include/functions_terrain_internal.fxh   5-bit-per-material-ID unpacking
data/shaders/fx/terrain_baking.fx, terrain_compress.fx, decal_terrain.fx, prop_terrain.fx
data/shaders/fx/water_ocean.fx, water_inland_water.fx, underwater.fx
data/shaders/include/constants_water.fxh, functions_water.fxh, prop_terrain_object.fxh
```

`functions_terrain_internal.fxh` (193 lines, 7,022 B) is the file that documents the packed terrain
vertex format and the material-ID packing: `UNPACK_POSITION(v)` = `v * float3(cTrnUnitScale,
1/256, cTrnUnitScale) + float3(0, -128, 0)`, `UNPACK_TEXCOORD_U(v)` = `v / 65535`,
`UNPACK_TEXCOORD_V(low, high)` = `(low + high*256) * 255/65535`, plus the `MaterialParams` struct
(`Repetition`, `AlphaSharpness`, `GritEnable`, `GritDirection`, `GritSlopeThreshold`) and the
commented `GetMaterialParams` that unpacks them from `cMaterialSetParams[matID]` with
`GritDirection = ((z >> 9) & 0xff)/255` and `GritSlopeThreshold = ((z >> 17) & 0xff)/255`.

It also holds the shipped unpacking of `MaterialIDs2`, which is the link between the island document
and the shader:

```hlsl
texelPos /= matIDBlockSize;
uint packedMatIDs = TEXELFETCH2D(cMaterialIDTex, texelPos, 0).r; // Texture format is RF_R32_UINT
// Unpack (5 bit per material ID)
matIDsPart1.x = (packedMatIDs      ) & uint(31);
matIDsPart1.y = (packedMatIDs >>  5) & uint(31);
matIDsPart1.z = (packedMatIDs >> 10) & uint(31);
matIDsPart2.x = (packedMatIDs >> 15) & uint(31);
matIDsPart2.y = (packedMatIDs >> 20) & uint(31);
matIDsPart2.z = (packedMatIDs >> 25) & uint(31);
```

So `MaterialIDBlockSize` = 2 in `rd3d.xml` is the `matIDBlockSize` divisor here, `MaterialIDs2` is
the `RF_R32_UINT` texture, and the 5-bit field width plus the 0/5/10/15/20/25 shifts are shipped
constants, not viewer choices.

**6.5 The rest of the look**

```
data/config/engine/enginesettings/default.xml     view distance, LOD ladder per quality level (superseded)
data/config/game/camera.xml                       16 presets (ID -1…14), Fov 0.675→0.50 (superseded)
data/config/engine/underwater/underwater.xml      underwater props + splat heightmaps (live in data0)
data/config/engine/unit_scales/unit_scales.xml    unit scaling by distance (superseded)
data/config/engine/prop_sets/prop_sets.xml        vegetation prop sets (superseded)
data/graphics/props/**.{prp,cfg,ifo,rdm,bfg}      the props those sets point at (data8)
data/config/export/main/asset/assets.xml          gamedata: what each building/prop *is* (superseded)
```

A `.prp` is a plain XML prop document — `data/graphics/props/terrain_props/vegetation/grass/grass_moderate_01.prp`
(985 B) reads `<Prop><Type>Grass</>`, `VertexFormat` `P4h_N4b_G4b_B4b_T2h_C4b_C4b`, `MeshFileName`
`…/grass/rdm/grass_earth_02_lod0.rdm`, `AlwaysVisible` 0, `Indestructible` 0,
`ForceHighResShadow` 0, then `Materials/Material` with `cPropDiffuseTex`
`…/grass/maps/grass_moderate_01_diff.psd`, `cDiffuseColor` 1.1 / 1.052549 / 0.953333 and
`cAlphaRef` 0.01. The same `.psd` → `_0/_1/_2.dds` resolution applies to props: the archive ships
`grass_moderate_01_diff_{0,1,2}.dds` and `grass_moderate_01_norm_{0,1,2}.dds` with the same three
sizes as the terrain set (1,398,276 / 349,700 / 87,556 B).

**6.6 What does *not* matter for island rendering**

`data3` (9.09 GB of movies, 19.9 % of the range), `data4` (fonts, blacklists), `data9` (audio),
`data2` (UI atlases) and `data7` (benchmark fixture) contain nothing the terrain/prop/material path
reads. Together they are **12.42 GB of the 45.80 GB** in `data0..data11` (27.1 %).

## 7. Proven vs inferred, and the gaps

**Proven (read from the archives or from `file.db`):** every member count, byte total, extension
count, directory total and "largest member" list in §3; the absence of compression; the 3,171
duplicated paths and their size disagreement; the `file.db` totals (442,067 live, 606,849 deleted,
0 duplicate paths, 38 archives); the 695 `*.a7m|<member>` virtual records; the 151 `.a7m` /
116 island directories / 35 river variants / 73 `.a7t` inventory; every decoded document field
quoted above; the DDS/BK2/RDM/PHXS/`Resource File V2.2` magic bytes; the `terra_01.xml` vs
`terra_01_st.xml` single-field difference; the `p_test_01.xml` == `arctic_01_test.xml` hash equality;
the 0 `.psd` members.

**Inferred (stated as such above):**
- that `data10`/`data11` are "patch/overlay" archives — from the duplicate-path and live-record
  counts, not from a manifest;
- that `data/dm/` is a DLC/added-content graphics tree — only from `unit_scales.xml` referencing
  `data/dm/graphics/quest/new_quest_units`;
- that the `.bk2` field at +0x1C is a frame count;
- that the engine selects one of `_0/_1/_2` texture levels by view distance or quality;
- that the `.fxo` names are a shader × define-set × permutation hash (three hex groups is the only
  evidence).

**Not established / open:**
- Which archive holds the live copy of `assets.xml`, `camera.xml`, `enginesettings/default.xml`,
  `prop_sets.xml`, `unit_scales.xml`, the `moderate_01.xml` ambient and `soundbanksinfo.json`. `--find`
  gives the size, `--db-info` gives only aggregate counts, so the archive index per record is not
  exposed by the current tool. The live copies are in `data13..data33` or the language archives
  (`data12` was checked as a control and does not hold them). `RDA-DATA-23-33.md` §3.1 later resolved
  `camera.xml` (data25), `unit_scales.xml` (data26), `prop_sets.xml` (data25), `assets.xml` (data33),
  `properties.xml` (data31) and `templates.xml` (data27) by size.
- The `.ctt` height-page format beyond "29,421 `.ctt` members under `normalmaps/`"; this report did
  not decode a page (the project's `--height-field` path exists for that and was not run here).
- `data10`'s DLC identity.
- The full island population: 151 bundles here is only what `data0..data11` carry; `data12..data33`
  hold more, and the project's all-island gate must enumerate through `file.db`, not through this
  range. Sibling audits in this directory cover the rest of the range
  (`docs/anno1800/audit/RDA-DATA-12-22.md`, `docs/anno1800/audit/RDA-DATA-23-33.md`); they were not used as evidence
  for the measurements above.

**Reproduce:**

```
SequenceCore --archive "<maindata>\dataN.rda" > dataN.txt         # 12 dumps, 239,663 lines
SequenceCore --db-info  "<game>"                                  # live/deleted/duplicate counts
SequenceCore --find     "<game>" "<path>"                         # live size for one path
SequenceCore --archive  "<maindata>\dataN.rda" "<path>" "<out>"   # extract one member
SequenceCore --doc / --doc-tree / --doc-attrs "<extracted file>"  # FileDB v1 decode
SequenceCore --dump-island "<game>" "moderate_l_01" <out>         # bundle expansion
```

