# RDA archives `data12.rda` … `data22.rda` — inventory and content audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Scope: the eleven RDA V2.2 containers `data12.rda` … `data22.rda` in
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata`, read through the project's own
reader (`IslandEditor.Formats.Archive`, `RdaArchive` / `RdaDirectory`). No source file was changed.

Everything below is read from the shipped bytes. Anything that is a conclusion rather than a
measurement is marked **INFERRED**. Marketing names for DLCs are only used where a shipped path
proves them; otherwise the archive is described by its content.

---

## 1. Method

### 1.1 Listing

```
dotnet src\IslandEditor.Sequence\bin\Debug\net10.0\SequenceCore.dll --archive "<maindata>\dataN.rda"
```

prints one line per member (`RdaArchive.Files`, ordered by path):

```
{entry.Size,12:N0}  stored {entry.StoredSize,12:N0}  {entry.Flags,-10}  off {entry.Offset,12:N0}  {entry.Path}
```

(`src/IslandEditor.Sequence/Program.cs:397-400`). Each archive was redirected to
`%TEMP%\opencode\rda\dataN.txt` and parsed with a regex on the last column, so the tables below are
generated from the listing and not transcribed by hand.

Result: **144,443 members, 0 unparsed lines** across the eleven archives.

### 1.2 "stored" is not a compressed size — read this before using the numbers

Every one of the 144,443 entries reports `Size == StoredSize` and `Flags == None`. That is not a
parser artefact:

* The directory entry carries two u64 sizes at `+528` / `+536`, and the reader's own comment records
  that they are **equal on every shipped entry examined** (`RdaDirectory.cs:36-39`, measured on
  `data0`/`data1`, 57,294 entries).
* Per-member compression would have to show `StoredSize < Size`; it never does.
* A whole archive's bytes are fully accounted for by header + directory + member payloads. For the
  smallest archive, `data20.rda`:

  ```
  548,538,771 (file length) − 547,482,587 (sum of member sizes) = 1,056,184
  792 (V2.2 header) + 1,876 members × 560 (directory entry) + 151 blocks × 32 (block descriptor) = 1,056,184
  ```

  i.e. no compressed payload exists anywhere in that file.

Consequence: **the "total stored bytes" of an archive equals its total uncompressed bytes**, and the
two columns in this report are the same number. Compression, where it exists in this engine, is a
block-level property (the block descriptor at `RdaDirectory.cs:22-29` carries block
compressed/uncompressed sizes); it is not exposed per member by these archives. Any earlier claim of
a compression ratio for `data12`…`data22` would be wrong.

### 1.3 Index cross-check

```
dotnet … --archive-audit "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
file.db 442,067 live record(s)
merged  441,372 live record(s)
missing in merge 0  virtual .a7m member 695  extra in merge 0  different location 0  resident skipped 5,278
```

`file.db` and a fresh merge of all 38 archives agree exactly (0 missing, 0 extra, 0 different
location). This matters for §1.4 and §6.

`--db-info` also gives the archive list and the live/dead split:

```
archives 38  last 'maindata/ru_ru0.rda'
files 442,067  deleted 606,849  resident 5,278
distinct paths 442,067  duplicate paths 0
```

Index order is `0 = data0.rda` … `33 = data33.rda`, then `34 = de_de0.rda`, `35 = en_us0.rda`,
`36 = fr_fr0.rda`, `37 = ru_ru0.rda`. **`duplicate paths 0`**: `file.db` holds exactly one record per
path, so the archive that serves a path is never ambiguous at read time.

**Read the per-archive tables as *physical* inventories.** An archive's directory keeps every entry it
was ever shipped with; `file.db` marks the superseded ones deleted. For the eleven archives in scope:

| archive | directory entries (tables below) | live records in `file.db` | dead |
|---|---:|---:|---:|
| `data12` | 7,323 | 3,149 | 4,174 |
| `data13` | 22,658 | 19,343 | 3,315 |
| `data14` | 4,457 | 2,026 | 2,431 |
| `data15` | 4,249 | 1,951 | 2,298 |
| `data16` | 27,478 | 24,149 | 3,329 |
| `data17` | 3,581 | 2,608 | 973 |
| `data18` | 19,611 | 18,483 | 1,128 |
| `data19` | 20,451 | 16,073 | 4,378 |
| `data20` | 1,876 | 1,626 | 250 |
| `data21` | 16,644 | 8,118 | 8,526 |
| `data22` | 16,115 | 9,999 | 6,116 |
| **total** | **144,443** | **107,525** | **36,918** |

So **25.6 % of the members listed below (36,918 of 144,443) are already superseded** by a later layer.
A tool that walks the archives directly (as `--archive` does) sees them; the game and
`--find`/`--extract` do not.

### 1.4 Duplicate paths: which archive wins is decided by `file.db`, not by archive order

12,999 paths occur in more than one of `data12`…`data22` alone (physical copies; `file.db` itself has
0 duplicate paths, §1.3). Some copies differ in content, e.g.
`data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` is
3,218,850 B in `data13.rda` and 3,222,729 B in `data16.rda`; `data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7m`
has **three** different sizes (17,714,401 B in `data12`, 17,709,902 B in `data13`, 17,690,560 B in
`data14`); `data/cdlc04/graphics/vehicles/airship/airship.bfg` is 110,620 B in `data17.rda` and
56,024 B in `data22.rda`.

`file.db` records, per path, `ArchiveFileIndex` and `LastArchiveFileName`
(`GameFileDatabase.cs:288,295`), so the winning copy is explicit:

```
--find "…\Anno 1800" "moderate_l_01.a7m"   →   3,222,729  …/moderate_l_01.a7m
```

3,222,729 is the `data16.rda` copy; within `data12`…`data22` the only other copy is `data13.rda`'s
3,218,850 B, and `data6.rda` ships an older 3,218,459 B copy (`RDA-DATA-00-11.md` §2.3), so this
path has at least three physical copies. For `airship.bfg` the index answers 211,176 B, which
matches **neither** `data17` nor `data22` — the winner is an archive outside this scan.
**INFERRED (and consistent with §13.1):** the newest layer wins, and the newest layers are
`data23`…`data33`.

### 1.5 Documents decoded

`--doc` / `--doc-tree` / `--doc-attrs` on members extracted with `--archive <rda> <path> <out>`.
FileDB is the engine's tag/attribute format; the same reader decodes `.a7minfo`, `rd3d.data` and
`gamedata.data` (all three start with the same bit-packed tag stream, e.g. `02 00 01 80 04 02 …`).

---

## 2. `data12.rda`

**Role (proven by paths):** DLC01 content — four island bundles under
`data/dlc01/sessions/islands/pool/` (including `moderate_c_01.a7m`, 17,714,401 B, the largest island
bundle in this range, plus `moderate_battlesite_02/03` and `moderate_3rdparty06_01`), a 7.8 MB
`data/dlc01/sessions/maps/sunken_treasures/…a7t` map template, and DLC01 buildings — plus one campaign
colony01 island (`campaign_colony01_la_isla_01.a7m`), eight base-pool islands (colony01 ×4,
moderate 3rd-party ×4), and DLC02 *Botanica* assets
(`data/dlc02/ui/video/dlc02_botanica_temperate.bk2`, `…_south_america.bk2`).

Contains: **islands yes** (13 `.a7m`, 495 members under `sessions/islands`, 92 under `sessions/maps`
including 58 `.a7t` map templates); **graphics yes** (4,130 members, 1.62 GB); **config yes**
(38 members, 168 MB); **shaders no** (0 `.fx`/`.fxh` in any of `data12`…`data22`); **gamedata** via
`_gamedata` (480 members, 93 MB); **localization yes** (11 `config/gui/texts_*.xml`, 52 MB);
**audio yes** (18 `.bnk`/`.wem`, 223 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 7,323 | 2,383,981,916 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/graphics | 2,927 | 1,172,366,969 |
| data/dlc02 | 1,163 | 533,199,328 |
| data/sound | 53 | 291,676,855 |
| data/config | 38 | 168,234,977 |
| data/sessions | 531 | 92,403,920 |
| data/dlc01 | 95 | 69,648,302 |
| data/ui | 2,478 | 54,741,434 |
| data/infotips | 35 | 1,615,095 |
| data/dm | 3 | 95,036 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 2,022 | 1,620,740,428 |
| .bnk | 14 | 220,070,921 |
| .xml | 1,159 | 198,940,782 |
| .bk2 | 4 | 102,013,952 |
| .json | 47 | 39,350,067 |
| .a7m | 13 | 27,387,699 |
| .a7t | 58 | 25,550,780 |
| .bfg | 650 | 23,997,770 |
| .ctt | 268 | 22,884,136 |
| .rdm | 414 | 22,291,292 |
| .png | 26 | 19,641,690 |
| .cfg | 717 | 19,053,172 |
| .tmc | 114 | 14,880,621 |
| .ifo | 551 | 11,330,584 |
| (none) | 1,126 | 7,185,275 |
| .wem | 4 | 3,028,992 |
| .txt | 13 | 2,010,740 |
| .dat | 1 | 1,287,648 |
| .fc | 16 | 1,142,270 |
| .bin | 1 | 399,047 |
| .html | 3 | 344,908 |
| .rdp | 4 | 213,655 |
| .ani | 1 | 128,888 |
| .a7tinfo | 34 | 41,303 |
| .prp | 55 | 39,644 |
| .css | 2 | 11,264 |
| .js | 1 | 11,019 |
| .a7minfo | 2 | 3,273 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 114,210,109 | data/config/export/main/asset/assets.xml |
| 50,993,080 | data/dlc02/ui/video/dlc02_botanica_temperate.bk2 |
| 50,992,668 | data/dlc02/ui/video/dlc02_botanica_south_america.bk2 |
| 47,350,761 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 45,564,721 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 43,874,733 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 34,848,781 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 33,554,720 | data/graphics/effects/sky/skybox_earth2048_04.dds |
| 29,108,209 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 28,171,552 | data/sound/generatedsoundbanks/windows/461860370.bnk |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7minfo` (2,626 B) | FileDB, 5 top-level nodes | Island *instance* metadata, not geometry: `Version`, `MapSource`, `ActiveMapGrid` (`x`, `y`, `bits`), `ObjectMetaInfo/SlotObjects` (6 slot groups, each with `ObjectId`/`ObjectGuid`/`Position` per placed object). |
| `data/config/engine/material_sets/p_test_01.xml` (9,796 B) | plain XML | A **test** terrain material set: `ShaderType 0`, `GritDiffuseTexture test_data\…\p_grit_01_diff.png`, `GritTiling 4`, `GritAlphaSharpness 5`, `GritSlope 0.2`, `Cliff*`, `Slush*`, `SubSurface*`, then 32 `<Material>` entries with `ID`, `Type`, `FileName`, `Repetition`, `AlphaSharpness`, `GritEnabled`… Material IDs run **0…33**. Its `test_data\…` paths do not ship — this file cannot be used as content. |
| `data/config/engine/ambientsettings/global/moderate_global_day_night.xml` (9,925 B) | plain XML | `GlobalAmbientInfo/Name = Moderate_Global_day_night` plus a 12-entry `AmbientGraph` of time `t` → `c.r/g/b/a` keyframes. This is the shipped ambient light graph for the moderate region. |
| `data/dlc01/graphics/buildings/public/cultural/cultural_01/cultural_01_module_01/cultural_01_module_01.cfg` (24,350 B) | plain XML | Per-model render config: `ConfigType MAIN`, `RenderPropertyFlags 134348928`, bounding volume (`Center.*`, `Extent.*`, `Radius 4.058542`), `Mass`, `Drag`, `MeshCenter/MeshExtent/MeshRadius`, then a `<Files>` list of `FILE` configs with `ORIENTATION_TRANSFORM` entries. |
| `data/dlc01/graphics/buildings/3rd_party/3rd_party_06_kontor_01/3rd_party_06_kontor_01.ifo` (1,538 B) | plain XML | `<Info><BoundingBox>` with `Position`, `Rotation` (quaternion), `Extents` — the object's info/bounds record. |

---

## 3. `data13.rda`

**Role:** the arctic content DLC — `data/dlc03/graphics/landscape/terrain/arctic/`,
`data/dlc03/graphics/effects/sky/skybox_arctic2048.dds` (402 MB single texture), the
`dlc03_snow_storm_polar` videos and `data/dlc03/sessions/islands/pool/colony03_*`. This is the
largest of the eleven by member count after `data16`, and 82 % of its bytes are `dlc03`.

Contains: **islands yes** (38 `.a7m`, 12,927 members under `sessions/islands` = 1.45 GB of `.ctt`
normal-map pages, `.tmc` meshes and `.dds` tint maps); **graphics yes** (6,891 members, 3.31 GB);
**config yes** (42); **shaders no**; **gamedata yes** (12,821 `_gamedata` members, 1.40 GB);
**localization yes** (11, 55 MB); **audio yes** (34 `.bnk`, 347 MB); **video yes** (13 `.bk2`, 687 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 22,658 | 6,185,170,421 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/dlc03 | 18,623 | 5,068,692,328 |
| data/sound | 133 | 405,390,264 |
| data/graphics | 1,118 | 250,480,316 |
| data/ui | 2,527 | 211,676,908 |
| data/config | 41 | 170,591,371 |
| data/dlc01 | 12 | 28,321,499 |
| data/sessions | 38 | 24,291,233 |
| data/dlc02 | 35 | 23,456,357 |
| data/infotips | 130 | 2,267,830 |
| data/script | 1 | 2,315 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 8,847 | 4,092,200,628 |
| .bk2 | 13 | 687,395,632 |
| .bnk | 34 | 346,525,894 |
| .ctt | 4,803 | 320,196,216 |
| .tmc | 2,202 | 199,067,277 |
| .xml | 408 | 194,806,384 |
| .png | 110 | 83,846,784 |
| .rdm | 1,421 | 77,848,186 |
| .bfg | 655 | 52,233,431 |
| .a7m | 38 | 50,048,944 |
| .json | 163 | 34,269,076 |
| .cfg | 676 | 12,436,114 |
| (none) | 1,742 | 9,516,746 |
| .ifo | 957 | 7,728,099 |
| .a7t | 1 | 5,611,644 |
| .fc | 128 | 4,666,237 |
| .txt | 35 | 3,892,942 |
| .dat | 1 | 1,407,328 |
| .prp | 339 | 497,005 |
| .bin | 1 | 451,075 |
| .html | 2 | 342,625 |
| .rdp | 1 | 80,422 |
| .a7minfo | 35 | 35,573 |
| .a7te | 1 | 25,692 |
| .a7me | 33 | 19,426 |
| .a7tinfo | 1 | 10,077 |
| .css | 1 | 6,588 |
| .py | 1 | 2,315 |
| .ini | 1 | 1,305 |
| .portraitcamleft | 2 | 264 |
| .portraitcam | 2 | 264 |
| .portraitcamright | 1 | 132 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 402,653,312 | data/dlc03/graphics/effects/sky/skybox_arctic2048.dds |
| 239,995,856 | data/dlc03/ui/video/dlc03_movie_03.bk2 |
| 168,097,236 | data/dlc03/ui/video/dlc03_movie_01.bk2 |
| 164,990,376 | data/dlc03/ui/video/dlc03_movie_02.bk2 |
| 112,989,788 | data/config/export/main/asset/assets.xml |
| 53,679,823 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 52,489,663 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 51,103,652 | data/dlc03/ui/video/dlc03_snow_storm_polar.bk2 |
| 34,556,460 | data/ui/video/ui_alpha/fx_flying_bubbles_a.bk2 |
| 33,554,720 | data/graphics/effects/sky/skybox_earth2048_04.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7minfo` (1,770 B) | FileDB | Same schema as the base islands (`Version`, `MapSource`, `ActiveMapGrid`, `ObjectMetaInfo`); this one carries no slot objects. |
| `data/dlc03/config/engine/material_sets/arctic_01.xml` (9,193 B) | plain XML | The **real** arctic terrain material set (`ShaderType 1`): grit/cliff/slush/subsurface slots, then 29 `<Material>` entries with **IDs 0…32**. `GritTiling 4`, `GritAlphaSharpness 5`, `CliffSlope 0.2`, `SubSurfaceTiling 6`, `SubSurfaceDistortion 0.8`. |
| `data/config/engine/ambientsettings/global/dlc03_global_01.xml` (9,917 B) | plain XML | Arctic `GlobalAmbientInfo` with `Atmosphere` (`ScatteringStartGraph`, `ScatteringIntensityGraph`, `ScatteringFallOffGraph`, `HorizonColorGraph`, `HorizonFallOffGraph`, `ZenithColorGraph`), `AmbientGraph`, `DiffuseGraph`, `SunColorGraph`. |
| `data/dlc03/graphics/landscape/terrain/arctic/a_beach_02.xml` (343 B) | plain XML | One terrain material: four `*FileName` slots — `DiffuseFileName`, `HeightFileName`, `SpecFileName`, `NormalFileName`. Note the *cross-region* references: arctic diffuse, but `m_beach_02_height.psd` / `m_beach_02_norm.psd` from the moderate set. |
| `data/dlc03/graphics/landscape/terrain/arctic/a_beach_02_diff_{0..4}.dds` | DDS headers read | A single material's diffuse ships as a **mip ladder split over five files**: `_0` 1024×1024 (11 mips), `_1` 512×512 (10), `_2` 256×256 (9), `_3` 128×128, `_4` 64×64. See §13.3. |

---

## 4. `data14.rda`

**Role:** a content DLC plus a re-shipped config layer. `data/dlc04` is 477 graphics members
(440 building files, 25 props, 12 units) and `data/dlc01`/`data/dlc02`/`data/dlc03` add a few dozen
members each. It ships **two complete base islands** (`moderate_l_08.a7m` 3.13 MB and
`moderate_l_08_river_01.a7m` 3.15 MB) but **no `.a7minfo`** — the info files for those islands are in
another archive.

Contains: **islands yes** (12 `.a7m`, 41 members); **graphics yes** (1,868, 341 MB); **config yes**
(40, 173 MB); **shaders no**; **gamedata yes** (29 members); **localization yes** (11, 56 MB);
**audio yes** (39 `.bnk`, 355 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 4,457 | 1,065,019,337 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/sound | 153 | 414,329,177 |
| data/graphics | 1,072 | 178,089,369 |
| data/config | 40 | 172,507,890 |
| data/dlc04 | 477 | 147,550,253 |
| data/ui | 2,306 | 69,633,566 |
| data/dlc01 | 42 | 33,294,648 |
| data/sessions | 9 | 23,188,748 |
| data/dlc03 | 26 | 13,610,565 |
| data/dlc02 | 283 | 10,706,618 |
| data/infotips | 40 | 2,086,563 |
| data/blacklists | 8 | 19,621 |
| data/script | 1 | 2,319 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 991 | 377,557,964 |
| .bnk | 39 | 355,202,177 |
| .xml | 72 | 196,632,015 |
| .a7m | 12 | 41,429,624 |
| .json | 81 | 34,347,947 |
| .rdm | 384 | 23,001,028 |
| (none) | 1,742 | 10,121,071 |
| .bfg | 237 | 5,833,273 |
| .cfg | 316 | 5,505,156 |
| .png | 6 | 4,657,038 |
| .txt | 43 | 3,709,746 |
| .ifo | 313 | 3,266,966 |
| .dat | 1 | 1,551,216 |
| .bin | 2 | 508,624 |
| .tmc | 5 | 432,274 |
| .bik | 1 | 423,164 |
| .fc | 23 | 369,253 |
| .html | 2 | 347,525 |
| .prp | 183 | 120,861 |
| .py | 1 | 2,319 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 113,952,259 | data/config/export/main/asset/assets.xml |
| 53,655,911 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 52,492,007 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 28,554,583 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 28,041,870 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 25,286,241 | data/sound/generatedsoundbanks/windows/13263509.bnk |
| 23,801,302 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 22,511,446 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_metal_0.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/config/engine/material_sets/colony02_01.xml` (6,706 B) | plain XML | Terrain material set for the colony02 region (`ShaderType 2`), 20 materials with IDs 0…27. `GritDiffuseTexture colony02_grass_07_diff.psd`, `GritTiling 8`, `GritAlphaSharpness 10`, `GritSlope 0.1`, `CliffNormalTexture …terra/t_mountain_01_norm.png` (cross-region reference). |
| `data/config/engine/ambientsettings/global/colony_02_global.xml` (9,243 B) | plain XML | colony02 `GlobalAmbientInfo`, same `Atmosphere` graph set as §3. |
| `data/config/export/main/asset/templates.xml` (801 KB) | plain XML | The asset **template** catalogue (schema-level definitions the `assets.xml` instances refer to). Re-shipped in every one of the eleven archives, growing 801 KB → 994 KB. |

---

## 5. `data15.rda`

**Role:** content DLC `data/dlc05` (713 building files, 158 vehicle files, 16 props, 4 farm-field
props, 4 UI files) plus one campaign island (`campaign_moderate_enemy01_01.a7m`, 2.89 MB) and one
`.a7t` map. It also shows
the **single-file override** pattern: `data/dlc01/sessions/islands/pool/moderate_dst_01/_gamedata/moderate_dst_01/gamemapimage_0.dds`
is the only member of that island directory in this archive — one replaced map image, not a bundle.

Contains: **islands yes** (1 `.a7m`); **graphics yes** (2,104, 447 MB); **config yes** (28, 174 MB);
**shaders no**; **gamedata yes** (6 members only); **localization yes** (11, 57 MB); **audio yes**
(13 `.bnk`, 218 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 4,249 | 1,024,246,505 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/sound | 131 | 295,798,549 |
| data/graphics | 1,188 | 267,156,659 |
| data/config | 28 | 173,847,862 |
| data/dlc05 | 895 | 156,697,903 |
| data/ui | 1,942 | 94,995,960 |
| data/dlc04 | 16 | 22,947,256 |
| data/sessions | 2 | 9,394,209 |
| data/infotips | 36 | 1,869,719 |
| data/dlc01 | 6 | 1,374,760 |
| data/dlc02 | 5 | 163,628 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 966 | 493,834,836 |
| .bnk | 13 | 217,948,963 |
| .xml | 63 | 207,188,169 |
| .json | 78 | 43,759,199 |
| .rdm | 448 | 24,261,900 |
| (none) | 1,661 | 11,061,738 |
| .a7t | 1 | 6,506,248 |
| .cfg | 293 | 4,987,939 |
| .txt | 36 | 3,998,422 |
| .bfg | 263 | 3,315,953 |
| .a7m | 1 | 2,887,961 |
| .dat | 1 | 1,614,320 |
| .ifo | 302 | 1,403,780 |
| .fc | 57 | 919,448 |
| .bin | 1 | 513,190 |
| .prp | 60 | 42,122 |
| .ini | 1 | 1,304 |
| .png | 1 | 917 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 115,031,845 | data/config/export/main/asset/assets.xml |
| 52,494,267 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 44,849,697 | data/sound/generatedsoundbanks/windows/3315413841.bnk |
| 37,486,237 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 31,299,603 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 29,622,157 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 28,649,684 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_norm_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_metal_0.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/config/engine/material_sets/terra_01_reu_michael.xml` (11,922 B) | plain XML | An **author/test** material set (38 materials, IDs 0…41). Names like `*_reu_michael`, `*_rolf_test`, `a_test_01_bjoern` recur in `data14`/`data21`/`data12`; they are working files, not shipped content. Material IDs above 31 cannot be addressed by a 5-bit material-map field (see §13.4). |
| `data/config/engine/ambientsettings/global/global.xml` (9,233 B) | plain XML | The fallback/global ambient settings: `GlobalAmbientInfo` with `Atmosphere`, `AmbientGraph`, `DiffuseGraph`, `SunColorGraph`. |
| `data/dlc05/graphics/buildings/special/fuel_station/fuel_station_test.cfg` (135,867 B) | plain XML, 318 `ConfigType` nodes | The full `.cfg` scene graph, and the best example of what a `.cfg` actually is: `MAIN` → 7 `FILE` entries containing 9 `MODEL`, 14 `MATERIAL`, 87 `PROP`, 84 `PROPCONTAINER`, 1 `DECAL`, 2 `LIGHT`, 2 `PARTICLE`, 2 `SEQUENCE` nodes and 105 `ORIENTATION_TRANSFORM` + 4 `VISIBILITY_TRANSFORM` nodes. The same record type therefore covers a building's whole prop/light/particle composition, not just a bounding box. |

---

## 6. `data16.rda`

**Role:** the largest content layer in this range — the colony02 (Enbesa-shaped) content DLC
(`data/dlc06/...`, 22,900 members, 5.33 GB) **and** a complete copy of the base moderate island pool
(1,400 members under `data/sessions/islands/pool/moderate` plus 202 campaign members). This archive's
`moderate_l_01.a7m` is the copy `file.db` selects (§1.4).

Contains: **islands yes** (30 `.a7m`, 28 `.a7minfo`, 12,911 members, 1.34 GB); **graphics yes**
(12,598, 3.65 GB); **config yes** (43, 238 MB); **shaders no**; **gamedata yes** (12,821 members,
1.30 GB); **localization yes** (11, 77 MB); **audio yes** (31, 404 MB); **video yes** (13 `.bk2`,
805 MB, the `dlc06_movie_*` set).

| members | bytes (sum of member sizes) |
|---|---|
| 27,478 | 6,752,127,938 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/dlc06 | 22,900 | 5,334,411,575 |
| data/sound | 152 | 482,765,032 |
| data/ui | 1,644 | 325,218,070 |
| data/config | 43 | 238,263,182 |
| data/graphics | 972 | 206,776,769 |
| data/sessions | 1,602 | 157,403,829 |
| data/infotips | 120 | 3,819,900 |
| data/dlc05 | 28 | 2,270,439 |
| data/dlc03 | 14 | 1,186,635 |
| data/dlc04 | 2 | 9,761 |
| data/blacklists | 1 | 2,746 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 10,427 | 4,383,399,820 |
| .bk2 | 13 | 805,477,892 |
| .bnk | 26 | 404,075,011 |
| .xml | 89 | 270,470,446 |
| .ctt | 4,496 | 254,469,554 |
| .rdm | 3,026 | 185,611,616 |
| .tmc | 2,501 | 183,668,449 |
| .png | 90 | 68,136,490 |
| .json | 163 | 46,444,324 |
| .cfg | 1,449 | 41,616,554 |
| .a7m | 30 | 34,937,208 |
| .bfg | 1,441 | 33,737,616 |
| .fc | 295 | 8,869,341 |
| .ifo | 1,835 | 7,743,114 |
| .a7t | 2 | 7,041,373 |
| (none) | 924 | 6,667,887 |
| .txt | 46 | 4,892,526 |
| .dat | 1 | 1,791,392 |
| .rdp | 2 | 1,010,150 |
| .prp | 543 | 718,522 |
| .bin | 2 | 684,182 |
| .html | 2 | 359,342 |
| .mem_bnk | 5 | 196,341 |
| .a7te | 2 | 58,364 |
| .a7minfo | 28 | 28,114 |
| .a7me | 27 | 17,861 |
| .a7tinfo | 2 | 3,297 |
| .portraitcamleft | 3 | 396 |
| .portraitcamright | 3 | 396 |
| .portraitcam | 2 | 264 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 339,712,224 | data/dlc06/ui/video/dlc06_movie_04.bk2 |
| 240,590,864 | data/dlc06/ui/video/dlc06_movie_01.bk2 |
| 158,926,048 | data/config/export/main/asset/assets.xml |
| 131,920,520 | data/dlc06/ui/video/dlc06_movie_02.bk2 |
| 79,202,183 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 71,282,257 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 52,897,540 | data/ui/video/ui_alpha/fx_falling_particles_a.bk2 |
| 45,247,677 | data/sound/generatedsoundbanks/windows/3315413841.bnk |
| 37,713,500 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 36,948,659 | data/sound/generatedsoundbanks/windows/461860370.bnk |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` member `rd3d.data` (11,038,181 B) | FileDB, 17,213-instance prop grid | **The island render document.** `Terrain` carries 21 attributes: `Version 2`, `GridWidth 12288`, `GridHeight 12288`, `NodeSize 32`, `UnitScale 0.03125`, `MaterialMapWidth/Height 768`, `MaterialIDBlockSize 2`, `TintMapWidth/Height 1536`, `GritMapWidth/Height 768`, `PageSize 512`, `MinMeshLevel 2`, `TintPageSize 512`, `NodesPerMeshCluster 32`, `UsingSplitImageHeightMaps 1`, `HeightPageBorderTexels 8`, `NodeSizeWS 1`, `MaterialIDs2` (589,824 B), `MaterialAlphas2` (2,359,296 B). Children: `CoarseHeightMap` 769×769 int16 (1,182,722 B), `ActiveMap` 48×48 bits, `TintsMap` 384×384, `TintMapLevels` 6 levels, `AllNormalMapLevels` 6 levels, `Levels` 10 levels with `MinYArray`/`MaxYArray`/`HasMeshArray`, `GritMap2` 192×192×4, `SlushMap` 192×192×4, `PropGrid` (71 `FileNames` + 17,213 `Instances`), `WaterInfos` and `WaterFlow` 192×192×4. |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` member `gamedata.data` (1,852,314 B) | FileDB | The island's gameplay document (island name `Moderate_01`, ids, gameplay layers). Separate member of the same bundle. |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7minfo` (3,171 B) | FileDB | Island instance metadata, same schema as §2. |
| `data/dlc06/graphics/landscape/terrain/colony02/colony02_beach_02.xml` (392 B) | plain XML | colony02 terrain material with all four `*FileName` slots pointing inside `data/dlc06/graphics/landscape/terrain/colony02/`. |
| `data/config/engine/material_sets/colony02_01.xml` (7,069 B) | plain XML | colony02 material set, 21 materials, IDs 0…27 (a later revision than `data14`'s 20-material copy). |

---

## 7. `data17.rda`

**Role:** cosmetic DLC04 (vehicle skins — `data/cdlc04/graphics/vehicles/`, 915 members, 605 MB,
dominated by `airship`/`command_ship` maps) plus content DLC07 (957 members of buildings, vehicles,
quest props, portraits). **No island bundles and no `_gamedata`**: its 18 `sessions/islands` members
are partial asset drops (three files per island directory).

Contains: **islands no** (0 `.a7m`); **graphics yes** (2,706, 800 MB); **config yes** (28, 244 MB);
**shaders no**; **gamedata no**; **localization yes** (11, 78 MB); **audio yes** (20 `.bnk`, 402 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 3,581 | 1,583,334,563 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/cdlc04 | 915 | 605,077,226 |
| data/sound | 110 | 480,326,600 |
| data/config | 28 | 243,771,553 |
| data/dlc07 | 957 | 127,758,098 |
| data/graphics | 523 | 52,829,985 |
| data/ui | 664 | 42,528,231 |
| data/dlc06 | 183 | 21,281,590 |
| data/sessions | 6 | 4,795,288 |
| data/infotips | 55 | 3,002,201 |
| data/dlc03 | 127 | 1,513,084 |
| data/dlc05 | 6 | 329,539 |
| data/dlc01 | 4 | 111,540 |
| data/dlc04 | 3 | 9,628 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 1,014 | 790,331,064 |
| .bnk | 19 | 400,722,055 |
| .xml | 45 | 275,958,143 |
| .json | 87 | 45,935,216 |
| .rdm | 969 | 33,682,553 |
| .bfg | 195 | 10,230,622 |
| .cfg | 201 | 6,990,547 |
| .ifo | 321 | 4,347,216 |
| .txt | 33 | 4,296,356 |
| (none) | 447 | 3,595,673 |
| .fc | 88 | 2,242,927 |
| .dat | 1 | 1,848,512 |
| .wem | 1 | 1,433,358 |
| .bin | 4 | 723,062 |
| .prp | 149 | 434,529 |
| .html | 2 | 361,734 |
| .ani | 1 | 197,592 |
| .png | 1 | 3,308 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 163,125,462 | data/config/export/main/asset/assets.xml |
| 79,202,225 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 71,290,450 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 45,522,498 | data/sound/generatedsoundbanks/windows/3315413841.bnk |
| 38,127,575 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 36,948,643 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 36,167,429 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 30,431,224 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 25,286,256 | data/sound/generatedsoundbanks/windows/13263509.bnk |
| 20,591,385 | data/sound/generatedsoundbanks/windows/1420252963.bnk |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/cdlc04/graphics/vehicles/airship/airship.cfg` (46,833 B) | plain XML | Vehicle render config, same schema as a building `.cfg`: `RenderPropertyFlags 201458304`, `Center`/`Extent`/`Radius 11.957307`, `MeshCenter`, and a long `<Files>` transform list. |
| `data/dlc07/graphics/buildings/ornamental/docks_lighthouse_01_2x2.cfg` (17,800 B) | plain XML | Building render config for a DLC07 ornament (footprint `2x2` is in the file name, not the config). |
| `data/config/export/main/asset/templates.xml` (893 KB) | plain XML | Re-shipped asset template catalogue. |

---

## 8. `data18.rda`

**Role: a graphics layer whose payload is dominated by low mip levels, plus content DLC08.** Of its
16,717 `.dds`, **7,754 end in `_3` and 7,754 in `_4`**, spread over `data/graphics` (10,069),
`data/dlc06` (2,471), `data/dlc03` (1,516) and `data/dlc08` (654). The suffix is a mip level (§13.3,
measured on the DDS headers below), so this archive completes texture ladders whose upper levels ship
in other archives. **INFERRED:** that division of labour is the archive's purpose; the suffix and
header measurements are not inferred. `data/dlc08` itself is 1,739 members (buildings 1,275, props
332, units 218, quest 181).

Contains: **islands no**; **graphics yes** (18,329, 935 MB); **config yes** (21, 254 MB);
**shaders no**; **gamedata no**; **localization yes** (11, 82 MB); **audio yes** (140 `.bnk`/`.wem`,
589 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 19,611 | 2,133,638,638 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/sound | 277 | 716,034,550 |
| data/dlc08 | 1,739 | 588,371,908 |
| data/config | 21 | 253,672,172 |
| data/ui | 882 | 226,345,881 |
| data/graphics | 10,877 | 201,272,507 |
| data/dlc06 | 2,490 | 51,884,801 |
| data/dlc03 | 1,519 | 36,909,916 |
| data/cdlc04 | 339 | 33,660,265 |
| data/dlc02 | 349 | 8,490,388 |
| data/dlc01 | 241 | 5,491,895 |
| data/dlc05 | 350 | 4,466,634 |
| data/infotips | 102 | 2,314,541 |
| data/dlc04 | 163 | 2,062,015 |
| data/dlc07 | 154 | 1,790,845 |
| data/dm | 108 | 870,320 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 16,717 | 1,091,215,568 |
| .bnk | 46 | 527,690,885 |
| .xml | 64 | 309,733,142 |
| .json | 151 | 69,878,850 |
| .wem | 94 | 61,208,596 |
| .rdm | 676 | 43,357,060 |
| .cfg | 369 | 7,813,803 |
| .txt | 42 | 5,436,235 |
| .ifo | 306 | 4,142,607 |
| (none) | 465 | 3,817,339 |
| .bfg | 367 | 3,111,696 |
| .fc | 50 | 2,123,927 |
| .dat | 1 | 1,944,800 |
| .bik | 1 | 1,284,408 |
| .bin | 1 | 552,997 |
| .prp | 255 | 192,429 |
| .bk2 | 3 | 134,200 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 170,207,103 | data/config/export/main/asset/assets.xml |
| 79,634,834 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 73,001,235 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 56,528,520 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 49,879,947 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 48,719,414 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 47,654,310 | data/sound/generatedsoundbanks/windows/3315413841.bnk |
| 37,204,724 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 25,479,517 | data/sound/generatedsoundbanks/windows/13263509.bnk |
| 22,369,796 | data/ui/studio/atlases/icons_3dicons_0.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/config/engine/material_sets/splatting_test_01.xml` (5,815 B) | plain XML | A splatting test set: 17 materials, IDs 0…32. Test/authoring file. |
| `data/graphics/landscape/terrain/texture_pool/a_hill_01_diff_3.dds` (22,020 B) | DDS header | 128×128, 8 mips, `DXGI_FORMAT 98` (BC7_UNORM). With `_4` (64×64, 7 mips) this is the tail of a ladder whose `_0` is 1024×1024/11 mips (1,398,276 B) in another archive. |
| `data/dlc08/graphics/buildings/ornamental/tourism/cherry_tree_01.cfg` (6,329 B) | plain XML | DLC08 ornament render config (`Radius 1.657867`), same schema as every other `.cfg`; the archive's only non-texture content besides its 1,739-member DLC08 set. |
| `data/config/export/main/asset/templates.xml` (927 KB) | plain XML | Re-shipped asset template catalogue. |

---

## 9. `data19.rda`

**Role:** content DLC09 (2,130 members, 813 MB) **plus a 2K UI image layer and a web UI**.
`data/ui` holds 17,975 members (532 MB), of which 13,953 are `data/ui/2kimages/main` and 3,772
`data/ui/studio/generated`. `data/config/http` ships an entire browser UI (`js`, `css`, `less`,
`woff`/`woff2`/`eot`/`ttf`, `d3-sunburst`, `fontawesome`, `.eslintrc`, `.gitignore`, `.md`). Its `.dds`
mip suffixes are `_1`/`_2` (7,173 each) — the same split-ladder pattern as `data18`, for UI images.

Contains: **islands no**; **graphics yes** (2,373, 941 MB); **config yes** (99, 278 MB);
**shaders no**; **gamedata no**; **localization yes** (12, 89 MB); **audio yes** (11, 204 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 20,451 | 2,127,691,982 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/dlc09 | 2,130 | 812,914,244 |
| data/ui | 17,940 | 531,380,442 |
| data/sound | 37 | 376,647,081 |
| data/config | 99 | 277,854,101 |
| data/graphics | 144 | 118,754,488 |
| data/dlc08 | 49 | 4,586,599 |
| data/dlc06 | 37 | 4,033,142 |
| data/infotips | 1 | 1,018,144 |
| data/cdlc04 | 10 | 349,307 |
| data/dlc07 | 3 | 143,759 |
| data/blacklists | 1 | 10,675 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 14,864 | 1,380,444,060 |
| .xml | 28 | 350,790,800 |
| .bnk | 7 | 199,519,868 |
| .json | 13 | 92,343,904 |
| .rdm | 756 | 60,763,675 |
| (none) | 3,775 | 15,351,106 |
| .cfg | 240 | 4,695,882 |
| .wem | 4 | 4,369,250 |
| .fc | 139 | 3,462,979 |
| .bfg | 257 | 3,316,283 |
| .dat | 1 | 2,001,104 |
| .ifo | 247 | 1,884,731 |
| .svg | 3 | 1,820,802 |
| .js | 16 | 1,801,422 |
| .txt | 11 | 1,614,191 |
| .bin | 1 | 1,018,144 |
| .csv | 1 | 600,929 |
| .eot | 3 | 371,410 |
| .ttf | 3 | 370,520 |
| .md | 5 | 323,223 |
| .woff | 3 | 207,988 |
| .ani | 1 | 197,592 |
| .woff2 | 3 | 168,236 |
| .css | 6 | 93,513 |
| .png | 3 | 91,163 |
| .prp | 35 | 37,743 |
| .less | 14 | 19,401 |
| .html | 4 | 6,394 |
| .pfx | 2 | 5,247 |
| .eslintrc | 1 | 249 |
| .checksum | 3 | 96 |
| .yml | 1 | 62 |
| .gitignore | 1 | 15 |

**Ten largest members**

| bytes | path |
|---:|---|
| 179,166,796 | data/config/export/main/asset/assets.xml |
| 87,189,699 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 79,467,250 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 71,670,188 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 58,868,338 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 47,654,275 | data/sound/generatedsoundbanks/windows/3315413841.bnk |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_metal_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_norm_0.dds |
| 12,583,108 | data/dlc09/graphics/buildings/public/monument_05/maps/monument_05_ground_01_diff_0.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/dlc09/graphics/buildings/ornamental/airballoon/ornaments_airballoon_01.cfg` (23,773 B) | plain XML | Building render config (`Center.y 7.804821`, `Radius 9.413909`) — a tall ornament, same schema. |
| `data/config/export/main/asset/templates.xml` (944 KB) | plain XML | Re-shipped asset template catalogue. |
| `data/config/gui/texts_russian.xml` (9,681,686 B) | plain XML | Full localization table, re-shipped per archive (5.8 MB in `data12` → 11.5 MB in `data33`). |

---

## 10. `data20.rda`

**Role:** cosmetic DLC05 (canal/irrigation ornaments, `data/cdlc05/graphics/buildings/ornamental/canal/…`,
1,685 members) plus the re-shipped config layer. Smallest of the eleven: 1,876 members, 547 MB, of
which 266 MB is `data/config` (`assets.xml` 179 MB + eleven `texts_*.xml`) and 104 MB is two
sound-bank files.

Contains: **islands no**; **graphics yes** (1,739, 165 MB); **config yes** (17, 266 MB);
**shaders no**; **gamedata no**; **localization yes** (11, 85 MB); **audio no** (0 `.bnk`/`.wem`;
the 104 MB is `soundbanksinfo.json`/`.xml`).

| members | bytes (sum of member sizes) |
|---|---|
| 1,876 | 547,482,587 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/config | 17 | 266,293,229 |
| data/cdlc05 | 1,685 | 154,346,414 |
| data/sound | 2 | 104,153,061 |
| data/ui | 118 | 12,371,938 |
| data/dlc09 | 54 | 10,317,945 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .xml | 15 | 314,467,946 |
| .dds | 594 | 164,546,552 |
| .json | 1 | 55,978,248 |
| .rdm | 727 | 5,905,000 |
| .dat | 1 | 2,010,352 |
| .cfg | 165 | 1,956,886 |
| .bfg | 163 | 1,831,520 |
| .ifo | 171 | 402,880 |
| .fc | 27 | 337,486 |
| (none) | 6 | 42,070 |
| .prp | 3 | 3,551 |
| .checksum | 3 | 96 |

**Ten largest members**

| bytes | path |
|---:|---|
| 179,406,049 | data/config/export/main/asset/assets.xml |
| 55,978,248 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 48,174,813 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 9,688,910 | data/config/gui/texts_russian.xml |
| 8,218,912 | data/config/gui/texts_japanese.xml |
| 7,983,271 | data/config/gui/texts_korean.xml |
| 7,873,575 | data/config/gui/texts_german.xml |
| 7,756,633 | data/config/gui/texts_french.xml |
| 7,562,305 | data/config/gui/texts_polish.xml |
| 7,555,728 | data/config/gui/texts_italian.xml |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/cdlc05/graphics/buildings/ornamental/canal/irrigation_channel_3way_01.cfg` (4,586 B) | plain XML | Building render config (`Radius 1.823295`, `MeshExtent`), same schema. |
| `data/cdlc05/graphics/buildings/ornamental/canal/canal_side_random_props.cfg` (1,361 B) | plain XML | Minimal `.cfg` — the smallest form of the same record. |
| `data/config/gui/texts_*.xml` (11 files, 85 MB) | plain XML | Localization tables; the archive's dominant payload after `assets.xml`. |

---

## 11. `data21.rda`

**Role:** the 2021 event content (`data/eoy21`, 4,414 members, 855 MB, including 2,359
`sessions/islands` members and its own `data/eoy21/sessions/maps`), cosmetic DLC06 (2,342 members,
871 MB) and cosmetic DLC07 (926 members, 87 MB), plus `data/dlc01`…`dlc09` patches and the
re-shipped config layer. It carries the only island *pool* additions outside the content DLCs:
`data/eoy21/sessions/islands/pool/colony01_dggj_*` and `ggj_l_01`, plus the base
`data/sessions/islands/pool/colony01` set (431 members).

Contains: **islands yes** (21 `.a7m`, 21 `.a7minfo`, 2,798 members, 315 MB); **graphics yes**
(8,965, 1.72 GB); **config yes** (32, 280 MB); **shaders no**; **gamedata yes** (2,740, 302 MB);
**localization yes** (11, 88 MB); **audio yes** (29, 452 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 16,644 | 3,104,682,583 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/cdlc06 | 2,342 | 870,518,522 |
| data/eoy21 | 4,414 | 854,914,938 |
| data/sound | 146 | 645,370,254 |
| data/config | 28 | 278,793,464 |
| data/graphics | 2,423 | 169,850,113 |
| data/ui | 4,691 | 139,229,522 |
| data/cdlc07 | 926 | 87,089,986 |
| data/sessions | 431 | 47,285,193 |
| data/dlc01 | 22 | 5,313,664 |
| data/dlc07 | 140 | 2,016,982 |
| data/dlc08 | 96 | 1,929,734 |
| data/infotips | 1 | 1,052,352 |
| data/cdlc05 | 12 | 465,530 |
| data/dlc06 | 541 | 360,663 |
| data/dlc03 | 315 | 268,796 |
| data/cdlc04 | 2 | 153,121 |
| data/dlc02 | 45 | 25,048 |
| data/dlc09 | 29 | 19,775 |
| data/script | 2 | 12,383 |
| data/dlc05 | 34 | 9,304 |
| data/dlc04 | 4 | 3,239 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 4,265 | 1,902,231,220 |
| .bnk | 28 | 451,385,185 |
| .xml | 64 | 368,677,208 |
| .json | 40 | 98,629,330 |
| .tmc | 609 | 64,771,048 |
| .rdm | 1,720 | 54,911,651 |
| .ctt | 905 | 50,873,006 |
| .png | 60 | 34,068,935 |
| (none) | 3,980 | 17,027,046 |
| .cfg | 564 | 15,362,804 |
| .a7m | 21 | 12,758,657 |
| .bfg | 552 | 9,519,109 |
| .ifo | 609 | 7,514,727 |
| .fc | 171 | 6,669,798 |
| .txt | 37 | 5,087,753 |
| .brp | 2,774 | 2,474,442 |
| .bin | 1 | 1,052,352 |
| .wem | 1 | 532,583 |
| .html | 2 | 368,318 |
| .dat | 1 | 244,032 |
| .prp | 185 | 163,980 |
| .a7t | 1 | 122,570 |
| .ani | 1 | 103,124 |
| .rdp | 1 | 59,535 |
| .a7minfo | 21 | 33,640 |
| .a7te | 1 | 16,566 |
| .lua | 1 | 10,024 |
| .a7me | 16 | 6,842 |
| .py | 7 | 5,138 |
| .a7tinfo | 1 | 1,800 |
| .checksum | 5 | 160 |

**Ten largest members**

| bytes | path |
|---:|---|
| 188,964,537 | data/config/export/main/asset/assets.xml |
| 90,527,800 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 82,483,741 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 82,279,987 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 81,341,413 | data/sound/generatedsoundbanks/windows/2558193660.bnk |
| 71,118,069 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 37,204,724 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 25,543,525 | data/sound/generatedsoundbanks/windows/1420252963.bnk |
| 25,479,517 | data/sound/generatedsoundbanks/windows/13263509.bnk |
| 22,369,796 | data/graphics/buildings/3rd_party/3rd_party_06/maps/3rd_party_06_norm_0.dds |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/eoy21/sessions/islands/pool/ggj_l_01/ggj_l_01.a7minfo` (4,416 B) | FileDB | Event island metadata: 6 slot groups, 39 placed objects (`ObjectId`/`ObjectGuid`/`Position`) — same schema as the base islands. |
| `data/config/engine/material_sets/a_test_01_bjoern.xml` (11,243 B) | plain XML | Another author/test terrain material set (same family as §5). |
| `data/cdlc06/graphics/buildings/public/logistic_01_01/cart_01.cfg` (12,361 B) | plain XML | Small-prop render config (`Radius 0.509731`), same schema. |

---

## 12. `data22.rda`

**Role:** content DLC10 — `data/dlc10` 5,084 members (873 MB) of which 3,364 are
`data/dlc10/scenario02/…` (a full scenario: its own islands, maps, config and terrain) — plus the
`eoy21` tail (364 members) and the last re-shipped config layer in this range (`assets.xml`
246,235,120 B, the largest copy in `data12`…`data22`). Its `data/config` is 338 MB, 17 % of the
archive.

Contains: **islands yes** (17 `.a7m`, 14 `.a7minfo`, 3,062 members, 340 MB — scenario02 islands,
`colony01_d_15…20`, `colony01_m_06`); **graphics yes** (11,727, 805 MB); **config yes** (36, 338 MB);
**shaders no**; **gamedata yes** (3,017, 329 MB); **localization yes** (11, 90 MB); **audio yes**
(70 `.wem`/`.bnk`, 281 MB).

| members | bytes (sum of member sizes) |
|---|---|
| 16,115 | 2,027,778,325 |

**Top-level directories (first two path segments), by size**

| directory | members | bytes |
|---|---:|---:|
| data/dlc10 | 5,084 | 873,494,326 |
| data/sound | 96 | 466,186,903 |
| data/config | 30 | 338,314,884 |
| data/graphics | 5,177 | 179,940,288 |
| data/ui | 1,177 | 74,817,481 |
| data/eoy21 | 364 | 31,847,082 |
| data/dlc06 | 1,820 | 24,902,351 |
| data/dlc03 | 805 | 7,438,374 |
| data/dlc09 | 216 | 5,198,480 |
| data/sessions | 21 | 3,716,000 |
| data/dlc07 | 159 | 3,460,440 |
| data/cdlc06 | 171 | 2,970,547 |
| data/dlc08 | 245 | 2,929,880 |
| data/dlc02 | 141 | 2,654,744 |
| data/cdlc04 | 45 | 2,576,913 |
| data/dlc01 | 106 | 1,817,592 |
| data/cdlc05 | 152 | 1,328,269 |
| data/infotips | 1 | 1,254,768 |
| data/dlc05 | 115 | 1,113,306 |
| data/dm | 103 | 716,768 |
| data/dlc04 | 39 | 678,400 |
| data/cdlc07 | 46 | 417,688 |
| data/script | 2 | 2,841 |

**Extensions, by size (all extensions present are listed)**

| extension | members | bytes |
|---|---:|---:|
| .dds | 2,970 | 885,806,980 |
| .xml | 46 | 426,485,688 |
| .bnk | 8 | 214,386,500 |
| .bfg | 6,657 | 111,719,816 |
| .json | 9 | 95,776,638 |
| .tmc | 594 | 71,759,528 |
| .wem | 62 | 66,398,544 |
| .ctt | 997 | 49,960,340 |
| .png | 54 | 30,102,527 |
| .rdm | 548 | 20,298,558 |
| .brp | 2,735 | 16,788,251 |
| .a7m | 17 | 10,471,213 |
| .cfg | 336 | 10,221,433 |
| (none) | 563 | 4,632,864 |
| .fc | 74 | 4,578,028 |
| .ifo | 311 | 3,408,943 |
| .txt | 8 | 2,522,079 |
| .bin | 1 | 1,254,768 |
| .a7t | 2 | 464,336 |
| .html | 2 | 369,308 |
| .dat | 1 | 252,224 |
| .prp | 71 | 60,252 |
| .a7minfo | 14 | 19,272 |
| .a7te | 1 | 16,566 |
| .a7me | 14 | 6,458 |
| .a7tinfo | 2 | 6,424 |
| .lua | 11 | 5,966 |
| .pfx | 1 | 4,629 |
| .checksum | 6 | 192 |

**Ten largest members**

| bytes | path |
|---:|---|
| 246,235,120 | data/config/export/main/asset/assets.xml |
| 91,841,608 | data/sound/generatedsoundbanks/windows/soundbanksinfo.json |
| 83,684,404 | data/sound/generatedsoundbanks/windows/soundbanksinfo.xml |
| 82,280,109 | data/sound/generatedsoundbanks/windows/626315635.bnk |
| 70,035,841 | data/sound/generatedsoundbanks/windows/2949497804.bnk |
| 43,069,769 | data/sound/generatedsoundbanks/windows/461860370.bnk |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_diff_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_metal_0.dds |
| 22,369,796 | data/graphics/props/shared_textures/prop_atlas_4k_norm_0.dds |
| 10,156,065 | data/config/gui/texts_russian.xml |

**Decoded documents**

| member | decoded | what it defines |
|---|---|---|
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_l_01/scenario02_l_01.a7minfo` (3,040 B) | FileDB | Scenario island metadata (4 slot groups, 21 placed objects). |
| `data/dlc10/scenario02/…/scenario02_l_01.a7m` member `rd3d.data` (7,876,896 B) | FileDB | Same `Terrain` schema; `GridWidth/Height 10240`, `NodeSize 32`, `UnitScale 0.03125`, `MaterialMapWidth/Height 640`, `PageSize 512`, `MinMeshLevel 2`, `NodesPerMeshCluster 32`. |
| `data/dlc10/graphics/landscape/terrain/scenario_02/texture_pool/dlc10_scenario02_grass_01_dirty.xml` (480 B) | plain XML | Scenario terrain material; reuses `colony02_mud_05_height.psd` as its height slot — terrain materials are assembled across regions. |
| `data/config/engine/ambientsettings/global/dlc10_scenario02.xml` (9,243 B) | plain XML | Scenario ambient graph set, same `Atmosphere`/`AmbientGraph`/`SunColorGraph` schema. |
| `data/dlc10/graphics/buildings/ornaments/hacienda/hacienda_ornaments_arcade_01.cfg` (9,017 B) | plain XML | Building render config; adds `SimplygonFlags 0` to the usual schema. |

---

## 13. Synthesis

### 13.1 What `data12`…`data22` hold collectively

| | |
|---|---|
| members (physical directory entries) | **144,443**, of which **107,525 live** in `file.db` |
| bytes (sum of member sizes = uncompressed) | **28,935,154,795** (28.9 GB) |
| of which `data/config` | 2,584,604,238 B (2.58 GB) — 11 × `assets.xml` + 11 × `templates.xml` + 11 × 11 `texts_*.xml`, i.e. **re-shipped** global config |
| of which audio (`.bnk`/`.wem`) | 405 members, 3,474,695,123 B |
| of which video (`.bk2`/`.bik`) | 35 members, 1,596,729,248 B |
| island bundles (`.a7m`) | 132 of the install's **301** |
| terrain pages | 11,469 `.ctt` (normal-map pages), 6,025 `.tmc` (mesh pages) |

The eleven archives are **incremental content/patch layers**, not a partition of the game by type:

* Each one re-ships the same global config paths (`data/config/export/main/asset/assets.xml`,
  `templates.xml`, `data/config/gui/texts_*.xml`). `assets.xml` grows monotonically
  114,210,109 → 246,235,120 B across `data12`…`data22`, and the copy `file.db` actually serves is
  289,292,488 B — **larger than any copy in this range**, i.e. it comes from a later layer
  (`data33.rda` holds exactly 289,292,488 B; `data23`…`data33` were listed to check this).
* Content is added per DLC directory (`data/dlcNN`, `data/cdlcNN`, `data/eoy21`), not by file type.
* Island bundles are frequently *split* across archives: `data15` ships a single
  `gamemapimage_0.dds` for `moderate_dst_01`, `data13` and `data16` both ship
  `moderate_l_01.a7m` with different sizes, and `data18` ships only the `_3`/`_4` mip tails of
  textures whose `_0`…`_2` live elsewhere.

### 13.2 Which archive is which

| archive | role | evidence |
|---|---|---|
| `data12` | base island pool (colony01 + campaign), DLC01 *Sunken Treasures*, DLC02 *Botanica* | `data/dlc01/sessions/maps/sunken_treasures/…a7t`; `data/dlc02/ui/video/dlc02_botanica_*.bk2`; 495 `sessions/islands` members |
| `data13` | DLC03 arctic content | `data/dlc03/graphics/landscape/terrain/arctic/`, `skybox_arctic2048.dds`, `dlc03_snow_storm_polar.bk2`, 38 `colony03_*` islands |
| `data14` | DLC04 content + config layer | `data/dlc04/graphics/{buildings,props,units}`; two whole `moderate_l_08*.a7m` |
| `data15` | DLC05 content + campaign island + one-file override | `data/dlc05/graphics/{buildings,vehicle,farm_field_props}`; `campaign_moderate_enemy01_01.a7m`; single `gamemapimage_0.dds` |
| `data16` | DLC06 (colony02) **+ full base moderate island pool** | 22,900 `data/dlc06` members; 1,400 `pool/moderate` members; `colony02_01.xml` material set; its `moderate_l_01.a7m` is the `file.db` winner |
| `data17` | cosmetic DLC04 (vehicles) + DLC07 | `data/cdlc04/graphics/vehicles/airship/`, `data/dlc07/graphics/{buildings,vehicle,quest,portraits}`; 0 `.a7m` |
| `data18` | **graphics layer**: low-mip tail for the whole game + DLC08 | 7,754 `_3` + 7,754 `_4` DDS over `data/graphics`, `dlc03`, `dlc06`; `data/dlc08` 1,739 members |
| `data19` | DLC09 + 2K UI images + web UI | `data/ui/2kimages/main` 13,953; `data/config/http` js/css/woff; `_1`/`_2` DDS tails |
| `data20` | cosmetic DLC05 (canal) + config layer | `data/cdlc05/graphics/buildings/ornamental/canal/`; 0 islands, 0 audio |
| `data21` | 2021 event (`eoy21`) + cosmetic DLC06/07 | `data/eoy21/sessions/islands/pool/colony01_dggj_*`, `ggj_l_01`; 2,342 `cdlc06`, 926 `cdlc07` |
| `data22` | DLC10 scenario02 + eoy21 tail + final config layer | `data/dlc10/scenario02/{sessions,graphics,config}`; 246 MB `assets.xml` |

**INFERRED, not proven:** the marketing titles of DLC04/05/06/07/08/09/10 and of `cdlc04`…`cdlc07`.
Only DLC01/02/03 names are proven by shipped path or file names. `dlc11`/`dlc12` exist in the install
(`--find` shows `data/dlc11/scenario03/…`, `data/dlc12/scenario04/…`) but have **no** members in
`data12`…`data22`.

### 13.3 The archive/file pattern that matters for island rendering

**Island bundle** — `data/sessions/islands/<pool|campaign>/<region>/<island>/` (DLC islands use
`data/<dlc>/sessions/islands/...`). The `.a7m` is **compressed internally**, unlike the RDA around it:
`colony03_a03_01.a7m` is 9,349,582 B but yields a 38,674,475 B `rd3d.data`; `moderate_l_01.a7m` is
3,222,729 B and yields 1,852,314 B `gamedata.data` + 11,038,181 B `rd3d.data`. So bundle file size is
not payload size.

```
<island>.a7m              bundle, 2 virtual members:
    |gamedata.data            FileDB — gameplay document (island name, ids, layers)
    |rd3d.data                FileDB — the render document (see below)
<island>.a7minfo          FileDB — instance metadata: Version, MapSource, ActiveMapGrid(x,y,bits),
                          ObjectMetaInfo/SlotObjects (ObjectId, ObjectGuid, Position)
<island>.a7me             small extra meta (258 in the whole install; 1,015 B typical)
_gamedata/<island>/meshes/<lod>/<x>x<y>.tmc         mesh pages, LOD 0…9 (`Levels`, 10 levels)
_gamedata/<island>/normalmaps/<level>/<x>x<y>.ctt   normal-map pages, levels 0…5 (`AllNormalMapLevels`, 6 levels)
_gamedata/<island>/tintmaps/<level>/<x>x<y>.dds     tint pages (131,200 B typical)
_gamedata/<island>/mapimage{,_0}.png/.dds, gamemapimage*, activemapimage*
```

**`rd3d.data` is the island.** Its `Terrain` node carries the numbers the viewer must not invent
(`data16.rda`, `moderate_l_01.a7m|rd3d.data`): `GridWidth/Height 12288`, `NodeSize 32`,
`UnitScale 0.03125`, `MaterialMapWidth/Height 768`, `MaterialIDBlockSize 2`, `TintMapWidth/Height 1536`,
`GritMapWidth/Height 768`, `PageSize 512`, `TintPageSize 512`, `MinMeshLevel 2`,
`NodesPerMeshCluster 32`, `UsingSplitImageHeightMaps 1`, `HeightPageBorderTexels 8`, `NodeSizeWS 1`,
plus the payloads `MaterialIDs2` (589,824 B), `MaterialAlphas2` (2,359,296 B), `CoarseHeightMap`
(769×769 int16), `TintsMap`, `GritMap2`, `SlushMap`, `WaterInfos`/`WaterFlow` (192×192×4 each),
`Levels` (10), `TintMapLevels` (6), `AllNormalMapLevels` (6), `PropGrid` (71 file names,
17,213 instances).

Measured size classes (same reader, same fields):

| island | archive | GridWidth | GridWidth × UnitScale | MaterialMapWidth |
|---|---|---|---|---|
| `moderate_l_01` | `data16` | 12,288 | 384 | 768 |
| `colony01_m_05` | `data12` | 10,240 | 320 | 640 |
| `colony02_3rdparty10_01` | `data16` | 10,240 | 320 | 640 |
| `ggj_l_01` | `data21` | 12,288 | 384 | 768 |
| `scenario02_l_01` | `data22` | 10,240 | 320 | 640 |
| `colony03_a03_01` | `data13` | 24,576 | 768 | 1,536 |

`MaterialMapWidth = GridWidth / 16` in all six; `NodeSize`, `UnitScale`, `PageSize`,
`MinMeshLevel`, `NodesPerMeshCluster` are identical in all six. (Sample size: 6 islands, one per
region; the values are read, the ratio is arithmetic on them.)

**Terrain materials** are three layers:

1. `<region>/<material>.xml` — four `*FileName` slots (`DiffuseFileName`, `HeightFileName`,
   `SpecFileName`, `NormalFileName`), pointing at `.psd`/`.png` source names.
2. `<region>/<material>_{diff,norm,height,spec}_<N>.dds` — the actual textures, **split by mip level**
   into separate DDS files (see the paragraph after this list).
3. `data/config/engine/material_sets/<region>.xml` — the material *set*: grit/cliff/slush/subsurface
   parameters plus `<Material>` entries with `ID`, `FileName`, `Repetition`, `AlphaSharpness`,
   `GritEnabled`, `GritSlopeThreshold`, …

The `_<N>` suffix is a **mip level, not a variation**: each `_N` file is a standalone DDS whose top
level is level N of the full chain, and the files are distributed across archives. Measured on
`a_hill_01_diff`: `_0` 1024×1024 / 11 mips (1,398,276 B), `_1` 512×512 / 10 mips, `_2` 256×256 /
9 mips, `_3` 128×128 / 8 mips, `_4` 64×64 / 7 mips (all `DXGI_FORMAT 98`, BC7_UNORM). Inside
`data12`…`data22` the `_0`…`_2` levels of the arctic and colony02 materials live in `data13`/`data16`/
`data22`, while **689 terrain material textures ship only their `_3`/`_4` levels, in `data18`**; the
corresponding `_0`…`_2` of those materials are outside this range (`--find` resolves
`texture_pool/a_hill_01_diff_0.dds` to 1,398,276 B, a file that is not in `data12`…`data22`).
Reading only `_0`, or only one archive, therefore gives an incomplete or missing texture.

Real (non-test) sets inside this range: `arctic_01.xml` (`data13`) and `colony02_01.xml`
(`data14`/`data15`/`data16`). The base `moderate`/`terra`/`south_america` sets are **not** in
`data12`…`data22`.

**Lighting**: `data/config/engine/ambientsettings/global/<region>.xml` +
`local/<dlc>_<nn>.xml`, each a `GlobalAmbientInfo` with time-keyed `AmbientGraph`, `DiffuseGraph`,
`SunColorGraph` and an `Atmosphere` block (`ScatteringStart/Intensity/FallOff`,
`HorizonColor/FallOff`, `ZenithColor`). This range holds 56 of them: 14 `global/` and 42 `local/`.

### 13.4 Two traps this audit found

1. **`stored` ≠ compressed.** §1.2. Reporting "stored bytes" as a compressed total is not an
   understatement — the two are equal, and any ratio computed from the listing is 1.000 by
   construction.
2. **Material IDs above 31 exist in shipped XML.** `arctic_01.xml` declares ID 32;
   `terra_01_reu_michael.xml` declares up to 41; `p_test_01.xml` up to 33. The terrain material map
   stores IDs in a 5-bit field (`functions_terrain_internal.fxh:62-68`, per `AGENTS.md`), so an ID ≥ 32
   cannot be encoded in `MaterialIDs2`. **INFERRED:** those sets are author/test files (their names
   and their `test_data\…` paths say so) and are not the sets the shipped islands reference; a reader
   must therefore not assume "the material set I loaded is the one the island uses", and must not
   assume IDs fit in 5 bits without checking.

### 13.5 Not examined here (do not read absence as proof)

* Payload internals of `.rdm`, `.tmc`, `.ctt`, `.bfg`, `.fc`, `.a7t`, `.a7m` bundle framing — only
  `rd3d.data`/`gamedata.data`/`.a7minfo` were decoded as FileDB.
* Which archive wins for each of the 12,999 duplicate paths — only two were checked by hand (§1.4).
* `data0`…`data11` and `data23`…`data33` beyond the two facts quoted in §13.1 (`data1` holds the 89
  `.fx` and 67 `.fxh` shaders; `data33` holds the winning `assets.xml`/`texts_russian.xml`).
* 6 of the 132 island bundles were opened (`moderate_l_01`, `colony01_m_05`,
  `colony02_3rdparty10_01`, `ggj_l_01`, `scenario02_l_01`, `colony03_a03_01` — one per region).
