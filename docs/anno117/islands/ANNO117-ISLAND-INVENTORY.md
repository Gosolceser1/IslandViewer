# Anno 117 — island inventory, header diff, profile values, renderer gap

Game: 117        Topic: island
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Everything below is measured on the local install, read-only:

```
C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana
  Bin\Win64\Anno117.exe            396,163,064 B
  maindata\file_h.db               148,229,944 B
  maindata\checksum_h.db                    32 B
  maindata\ifo_checksum.db                  10 B
  maindata\*.rda                     42 files
```

and on the Anno 1800 install next to it (`...\common\Anno 1800\maindata\file.db`) for the diff. Nothing
under either install was written. No frame was rendered, the viewer was not started, and the 301-island
gate was not run — §5 and §8 say exactly how far the data goes and where the rendering stops.

The reader used for every number is the project's own: `GameFileDatabase.Open` → `RdaFileSystem.FromFileDatabase`
→ `ArchiveGameDataSource` (the same three calls `GameArchiveFiles.BuildFromGameIndex`
`src\IslandEditor.Sequence\GameArchiveFiles.cs:74-90` makes), then `IslandCatalog.Read` and
`IslandSceneLoader.Load` unmodified. Probe: `%TEMP%\opencode\a117\probe` (§10).

> **The premise in the task needs one correction before the rest is read.** The viewer does **not** fail on
> the 117 index. `GameFileDatabase.Open` reads `maindata\file_h.db` today — 429,641 live records, 42
> archives, 1,156 ms — because `IndexFileNames` already lists it (`GameFileDatabase.cs:50`) and every
> per-record attribute is looked up optionally (`GameFileDatabase.cs:374-383`). The refusal the user saw
> comes from **`GameProfiles.All` containing only Anno 1800**, so `GameInstall.TryDetect` matches the 117
> folder against the 1800 archive pattern `^data0\.rda$` and reports
> "This folder does not hold the archives of any supported game (Anno 1800)"
> (`src\IslandEditor.Core\Games\GameInstall.cs:47`, `GameProfiles.cs:20`). The island *format* is not the
> first blocker; the profile row is. §7 and §9 are written accordingly.

---

## 1. What the install contains

`GameFileDatabase.Open` on the 117 `maindata` (probe command `index`):

| quantity | value | source |
|---|---:|---|
| index file | `maindata\file_h.db`, 148,229,944 B | `GameFileDatabase.FindIndex` |
| FileDB version | **3** (`0xFFFFFFFD` at `-0x04`) | `FileDbDocument.Read` → `version=3` |
| tag dictionary | **6** entries | `GameFileDatabase` / my walk (§4) |
| attribute dictionary | **8** entries | same |
| live records | **429,641** | `db.Files.Count` |
| tombstone records (`Flags & 8`) | 22,836 | `db.DeletedRecords` |
| memory-resident records | **0** | `db.ResidentRecords` — 117 has no `ResidentBufferIndex` attribute |
| archives | **42**, in `ArchiveFiles` order | `db.ArchiveNames` |
| total `UncompressedSize` | 173,867,010,399 | sum over `db.Files` |
| index MD5 (stage 1) | `1166739437647760a2cfba312cbc1693` | `db.Md5Hex` |
| checksum | **Verified** | §6.2 |
| parse time | 1,156 ms (`FileDbDocument.Read` on the same bytes: 1,573 ms, ~1.5 GB working set) | probe |

Path prefixes over the 429,641 live records:

| prefix | records | meaning |
|---|---:|---|
| `data/` | 383,068 | game content (the 117 analogue of 1800's `data/`) |
| `shared/` | 46,110 | shared content; **32,172 of these exist only here** (e.g. every `…/rdm/*.rdm` mesh) |
| `filebrowsercache/` | 463 | `file_browse_patterns.rda` cache blobs, not content |

The `data/`↔`shared/` pairing is a real 117 property, not a guess: of the 46,110 `shared/…` paths,
13,938 have an identical suffix under `data/…` and 32,172 do not (measured by suffix set difference over
the whole index). That is what `GamePathTable.SharedFolder` is for (§6.4).

### 1.1 Island-family record counts (whole index, no sample)

| extension | records | what it is |
|---|---:|---|
| `.a7minfo` | **145** | the island's own document (world size, active grid, version list, map source) |
| `.a7m` | **145** | the island bundle (RDA V2.2) with members `rd3d.data` + `gamedata.data` |
| `rd3d.data` | **145** | the terrain document (member of `.a7m`) |
| `gamedata.data` | **196** | 145 in `.a7m` + 51 in `.a7t` |
| `.a7me` | **89** | island editor map (`<AnnoEditorLevel>`, not shipped for the 56 egypt islands) |
| `.a7t` | **51** | session-template bundle |
| `.a7tinfo` | **51** | session-template description |
| `.a7te` | **50** | template editor map (one template ships none) |
| `.tmc` | 33,802 | terrain mesh pages |
| `.ctt` | 50,548 | height pages |

`IslandCatalog.Read` over all 145 `.a7minfo`: **145 entries, 0 unreadable, 0 without container**, and
`FileDbDocument.Read` accepted every document with the *1800* `GameFileDbFormat` (versions 1–3).
The `.a7minfo` container version over the population: `0xFFFFFFFD` (v3) on **145/145** (probe `scaninfo`;
Anno 1800 for contrast: v3 84, v2 37, v1 180 of its 301).

---

## 2. Island inventory — the whole population

Ranked by `MapSize` (the `.a7minfo` root attribute `0x8001`, 2 × int32 at offset `0x00`; see §4). Every row
is one shipped island; the `.a7m` and `rd3d.data` columns are the index's `UncompressedSize`.

Pools: `data/base/provinces/celtic/islands` 45, `data/base/provinces/roman/islands` 38,
`data/dlc01/provinces/roman/islands` 6, `data/dlc03/provinces/egypt/islands` 56 = **145**.

| # | island | pool (index folder) | WS | ActiveMapGrid | .a7m B | rd3d.data B |
|---:|---|---|---:|---|---:|---:|
| 1 | egypt_island_quadrant_01_x0_y0 | data/dlc03/provinces/egypt/islands/pool | 960 | 120x120 | 27429065 | 60554736 |
| 2 | egypt_island_quadrant_01_x0_y1 | data/dlc03/provinces/egypt/islands/pool | 960 | 120x120 | 25809584 | 54018328 |
| 3 | egypt_island_quadrant_01_x1_y0 | data/dlc03/provinces/egypt/islands/pool | 960 | 120x120 | 24285570 | 53047424 |
| 4 | egypt_island_quadrant_01_x1_y1 | data/dlc03/provinces/egypt/islands/pool | 960 | 120x120 | 24537596 | 63788952 |
| 5 | egypt_island_quadrant_01_x1_y1_layer01 | data/dlc03/provinces/egypt/islands/pool | 960 | 120x120 | 24608421 | 57341808 |
| 6 | roman_dlc01_island_continental_01 | data/dlc01/provinces/roman/islands/pool | 768 | 96x96 | 17898714 | 35774136 |
| 7 | egypt_dlc_03_valley_large_05 | data/dlc03/provinces/egypt/islands/pool | 704 | 88x88 | 4416035 | 29629760 |
| 8 | egypt_dlc_03_valley_large_05_layer01 | data/dlc03/provinces/egypt/islands/pool | 704 | 88x88 | 4467159 | 29115056 |
| 9 | egypt_dlc_03_valley_sectorproject_01 | data/dlc03/provinces/egypt/islands/pool | 640 | 80x80 | 6614416 | 21482824 |
| 10 | egypt_dlc_03_valley_deco_14 | data/dlc03/provinces/egypt/islands/pool | 576 | 72x72 | 3036448 | 17341256 |
| 11 | egypt_dlc_03_valley_large_09 | data/dlc03/provinces/egypt/islands/pool | 576 | 72x72 | 3892571 | 20686592 |
| 12 | egypt_dlc_03_valley_deco_07 | data/dlc03/provinces/egypt/islands/pool | 576 | 72x72 | 3297135 | 17368624 |
| 13 | egypt_dlc_03_valley_large_03 | data/dlc03/provinces/egypt/islands/pool | 576 | 72x72 | 3069465 | 20257600 |
| 14 | egypt_dlc_03_valley_large_03_layer01 | data/dlc03/provinces/egypt/islands/pool | 576 | 72x72 | 3025075 | 19223880 |
| 15 | celtic_island_campaign_player_02 | data/base/provinces/celtic/islands/campaign | 512 | 64x64 | 7535416 | 15138760 |
| 16 | celtic_island_large_01 | data/base/provinces/celtic/islands/pool | 512 | 64x64 | 7366239 | 16591376 |
| 17 | celtic_island_large_02 | data/base/provinces/celtic/islands/pool | 512 | 64x64 | 7265303 | 15337936 |
| 18 | celtic_island_large_04 | data/base/provinces/celtic/islands/pool | 512 | 64x64 | 7164763 | 15134728 |
| 19 | celtic_island_large_05 | data/base/provinces/celtic/islands/pool | 512 | 64x64 | 7241130 | 15138760 |
| 20 | roman_island_campaign_player_01 | data/base/provinces/roman/islands/campaign | 512 | 64x64 | 6220713 | 15078088 |
| 21 | roman_island_extralarge_01 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6711482 | 15918880 |
| 22 | roman_island_extralarge_03 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6436107 | 15588368 |
| 23 | roman_island_extralarge_04 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6578154 | 15782864 |
| 24 | roman_island_large_01 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6512002 | 15292552 |
| 25 | roman_island_large_02 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6156444 | 15365272 |
| 26 | roman_island_large_03 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6268323 | 15478528 |
| 27 | roman_island_large_04 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6460759 | 15009848 |
| 28 | roman_island_large_05 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 5956961 | 14916592 |
| 29 | roman_island_large_07 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6500949 | 15147192 |
| 30 | roman_island_large_09 | data/base/provinces/roman/islands/pool | 512 | 64x64 | 6001186 | 14871664 |
| 31 | egypt_dlc_03_valley_large_08 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3598860 | 17499856 |
| 32 | egypt_dlc_03_valley_large_08_layer01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3289103 | 15625192 |
| 33 | egypt_dlc_03_valley_medium_04 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3065286 | 14797704 |
| 34 | egypt_dlc_03_valley_medium_04_layer01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 2941230 | 14049992 |
| 35 | egypt_dlc_03_valley_deco_02 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 1480592 | 13340368 |
| 36 | egypt_dlc_03_valley_deco_03 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 2269903 | 13904552 |
| 37 | egypt_dlc_03_valley_medium_01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3546685 | 14613296 |
| 38 | egypt_dlc_03_valley_medium_01_layer01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3475260 | 14231248 |
| 39 | egypt_dlc_03_valley_small_01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 4092956 | 14483440 |
| 40 | egypt_dlc_03_valley_large_07 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 2637805 | 15074104 |
| 41 | egypt_dlc_03_valley_large_07_layer01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 2624536 | 14343416 |
| 42 | egypt_dlc_03_valley_medium_02 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3825789 | 14896016 |
| 43 | egypt_dlc_03_valley_medium_02_layer01 | data/dlc03/provinces/egypt/islands/pool | 512 | 64x64 | 3921391 | 14556664 |
| 44 | roman_island_extralarge_02 | data/base/provinces/roman/islands/pool | 448 | 56x56 | 5519674 | 12329048 |
| 45 | egypt_dlc_03_valley_large_10 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 4004233 | 12620936 |
| 46 | egypt_dlc_03_valley_large_10_layer01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3951900 | 11891384 |
| 47 | egypt_dlc_03_valley_pirate_01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2873611 | 10386752 |
| 48 | egypt_dlc_03_valley_vilage_03 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2523270 | 10600800 |
| 49 | egypt_dlc_03_valley_large_01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2053765 | 11679096 |
| 50 | egypt_dlc_03_valley_large_01_layer01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2010579 | 11217520 |
| 51 | egypt_dlc_03_valley_large_02 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2698004 | 11976056 |
| 52 | egypt_dlc_03_valley_large_02_layer01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2717351 | 11636040 |
| 53 | egypt_dlc_03_valley_deco_08 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3640511 | 10324776 |
| 54 | egypt_dlc_03_valley_deco_10 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2149585 | 10300592 |
| 55 | egypt_dlc_03_valley_medium_03 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3494523 | 11537920 |
| 56 | egypt_dlc_03_valley_medium_03_layer01 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3440546 | 11106464 |
| 57 | egypt_dlc_03_valley_small_03 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3436331 | 10773008 |
| 58 | egypt_dlc_03_valley_small_04 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2939026 | 10777272 |
| 59 | egypt_dlc_03_valley_deco_05 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 3001680 | 11502616 |
| 60 | egypt_dlc_03_valley_large_04 | data/dlc03/provinces/egypt/islands/pool | 448 | 56x56 | 2573476 | 13128112 |
| 61 | celtic_island_large_03 | data/base/provinces/celtic/islands/pool | 384 | 48x48 | 4521266 | 9515304 |
| 62 | celtic_island_large_06 | data/base/provinces/celtic/islands/pool | 384 | 48x48 | 4587013 | 9853632 |
| 63 | celtic_island_large_08 | data/base/provinces/celtic/islands/pool | 384 | 48x48 | 4671710 | 9851128 |
| 64 | roman_island_large_06 | data/base/provinces/roman/islands/pool | 384 | 48x48 | 4546212 | 9455344 |
| 65 | egypt_dlc_03_valley_deco_13 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 1390155 | 7551000 |
| 66 | egypt_dlc_03_valley_deco_15 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 2571705 | 8107088 |
| 67 | egypt_dlc_03_valley_deco_04 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 1323233 | 7727536 |
| 68 | egypt_dlc_03_valley_deco_11 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 1550926 | 7509272 |
| 69 | egypt_dlc_03_valley_large_06 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 2474027 | 8938608 |
| 70 | egypt_dlc_03_valley_large_06_layer01 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 2529487 | 8518776 |
| 71 | egypt_dlc_03_valley_deco_06 | data/dlc03/provinces/egypt/islands/pool | 384 | 48x48 | 2232700 | 7837280 |
| 72 | celtic_island_3rdparty_pirate_01 | data/base/provinces/celtic/islands/3rdparty | 320 | 40x40 | 3260721 | 5398440 |
| 73 | celtic_island_campaign_player_01 | data/base/provinces/celtic/islands/campaign | 320 | 40x40 | 3192576 | 6699184 |
| 74 | celtic_island_campaign_player_03 | data/base/provinces/celtic/islands/campaign | 320 | 40x40 | 3034613 | 5937848 |
| 75 | celtic_island_large_07 | data/base/provinces/celtic/islands/pool | 320 | 40x40 | 3202260 | 6705008 |
| 76 | celtic_island_medium_05 | data/base/provinces/celtic/islands/pool | 320 | 40x40 | 2776001 | 6093496 |
| 77 | celtic_island_medium_06 | data/base/provinces/celtic/islands/pool | 320 | 40x40 | 2963449 | 5917800 |
| 78 | roman_island_3rdparty_pirate_01 | data/base/provinces/roman/islands/3rdparty | 320 | 40x40 | 2788637 | 5388824 |
| 79 | roman_island_medium_01 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 2882604 | 5893504 |
| 80 | roman_island_medium_03 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 2789721 | 6004280 |
| 81 | roman_island_medium_04 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 2918552 | 5976888 |
| 82 | roman_island_medium_06 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 3006551 | 5930392 |
| 83 | roman_island_medium_07 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 2895018 | 5998152 |
| 84 | roman_island_medium_08 | data/base/provinces/roman/islands/pool | 320 | 40x40 | 2935414 | 6128872 |
| 85 | roman_dlc01_island_medium_01 | data/dlc01/provinces/roman/islands/pool | 320 | 40x40 | 2661004 | 5767360 |
| 86 | roman_dlc01_island_medium_02 | data/dlc01/provinces/roman/islands/pool | 320 | 40x40 | 2646568 | 5703888 |
| 87 | roman_dlc01_island_medium_03 | data/dlc01/provinces/roman/islands/pool | 320 | 40x40 | 2865089 | 5958000 |
| 88 | egypt_dlc_03_valley_deco_12 | data/dlc03/provinces/egypt/islands/pool | 320 | 40x40 | 1729584 | 5331880 |
| 89 | egypt_dlc_03_valley_deco_01 | data/dlc03/provinces/egypt/islands/pool | 320 | 40x40 | 1384155 | 5217416 |
| 90 | egypt_dlc_03_valley_trader_02 | data/dlc03/provinces/egypt/islands/pool | 320 | 40x40 | 1509159 | 5400560 |
| 91 | egypt_dlc_03_valley_small_02 | data/dlc03/provinces/egypt/islands/pool | 320 | 40x40 | 1809882 | 7046888 |
| 92 | celtic_island_medium_01 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1807522 | 3864016 |
| 93 | celtic_island_medium_02 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1966632 | 4197296 |
| 94 | celtic_island_medium_03 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 2029183 | 4572768 |
| 95 | celtic_island_medium_04 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1932054 | 4078136 |
| 96 | celtic_island_medium_07 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1903096 | 4142200 |
| 97 | celtic_island_small_01 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1815533 | 3734248 |
| 98 | celtic_island_small_02 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1797942 | 4046968 |
| 99 | celtic_island_small_03 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1745614 | 4030512 |
| 100 | celtic_island_small_04 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1888479 | 3812856 |
| 101 | celtic_island_small_05 | data/base/provinces/celtic/islands/pool | 256 | 32x32 | 1755712 | 3693352 |
| 102 | roman_island_3rdparty_trader_01 | data/base/provinces/roman/islands/3rdparty | 256 | 32x32 | 1784544 | 3392680 |
| 103 | roman_island_3rdparty_trader_02 | data/base/provinces/roman/islands/3rdparty | 256 | 32x32 | 1895370 | 3523536 |
| 104 | roman_island_medium_02 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1946370 | 4153168 |
| 105 | roman_island_medium_05 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1969836 | 4009352 |
| 106 | roman_island_small_01 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1659591 | 3541304 |
| 107 | roman_island_small_03 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1496195 | 3528912 |
| 108 | roman_island_small_04 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1846642 | 3701144 |
| 109 | roman_island_small_05 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1729675 | 3654664 |
| 110 | roman_island_small_06 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1762567 | 3707472 |
| 111 | roman_island_small_07 | data/base/provinces/roman/islands/pool | 256 | 32x32 | 1743184 | 3633736 |
| 112 | roman_dlc01_island_small_02 | data/dlc01/provinces/roman/islands/pool | 256 | 32x32 | 1705762 | 3663944 |
| 113 | roman_dlc_01_island_small_01 | data/dlc01/provinces/roman/islands/pool | 256 | 32x32 | 1533431 | 3518632 |
| 114 | egypt_dlc_03_valley_deco_09 | data/dlc03/provinces/egypt/islands/pool | 256 | 32x32 | 1081575 | 3510888 |
| 115 | egypt_dlc_03_valley_village_02 | data/dlc03/provinces/egypt/islands/pool | 256 | 32x32 | 1543778 | 3624096 |
| 116 | egypt_dlc_03_valley_village_01 | data/dlc03/provinces/egypt/islands/pool | 256 | 32x32 | 1124978 | 4213104 |
| 117 | celtic_island_3rdparty_trader_01 | data/base/provinces/celtic/islands/3rdparty | 192 | 24x24 | 979638 | 1986728 |
| 118 | celtic_island_3rdparty_trader_02 | data/base/provinces/celtic/islands/3rdparty | 192 | 24x24 | 1184389 | 2188464 |
| 119 | celtic_island_small_06 | data/base/provinces/celtic/islands/pool | 192 | 24x24 | 1036969 | 2205160 |
| 120 | celtic_island_small_07 | data/base/provinces/celtic/islands/pool | 192 | 24x24 | 1137720 | 2397912 |
| 121 | roman_island_small_02 | data/base/provinces/roman/islands/pool | 192 | 24x24 | 1036003 | 2145480 |
| 122 | celtic_island_campaign_deco_01 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 495174 | 879160 |
| 123 | celtic_island_campaign_deco_02 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 483337 | 896696 |
| 124 | celtic_island_campaign_deco_03 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 490696 | 911800 |
| 125 | celtic_island_campaign_legioneagle_01 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 544844 | 894192 |
| 126 | celtic_island_campaign_pirateoutpost_01 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 494633 | 924576 |
| 127 | celtic_island_campaign_pirateoutpost_02 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 511969 | 946736 |
| 128 | celtic_island_campaign_pirateoutpost_03 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 550943 | 1097704 |
| 129 | celtic_island_campaign_stonehenge_01 | data/base/provinces/celtic/islands/campaign | 128 | 16x16 | 484957 | 869224 |
| 130 | celtic_island_deco_01 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 483834 | 881496 |
| 131 | celtic_island_deco_02 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 463318 | 890792 |
| 132 | celtic_island_deco_03 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 493453 | 889432 |
| 133 | celtic_island_deco_04 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 482498 | 883416 |
| 134 | celtic_island_deco_05 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 458649 | 910344 |
| 135 | celtic_island_deco_06 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 448310 | 891304 |
| 136 | celtic_island_deco_07 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 431761 | 856744 |
| 137 | celtic_island_deco_09 | data/base/provinces/celtic/islands/deco | 128 | 16x16 | 378224 | 864280 |
| 138 | roman_island_campaign_calidus_01 | data/base/provinces/roman/islands/campaign | 128 | 16x16 | 489952 | 861488 |
| 139 | roman_island_deco_01 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 430612 | 878376 |
| 140 | roman_island_deco_02 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 458125 | 886408 |
| 141 | roman_island_deco_03 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 440783 | 851552 |
| 142 | roman_island_deco_04 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 412889 | 878784 |
| 143 | roman_island_deco_05 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 466348 | 903544 |
| 144 | roman_island_deco_06 | data/base/provinces/roman/islands/deco | 128 | 16x16 | 422757 | 873840 |
| 145 | celtic_island_deco_08 | data/base/provinces/celtic/islands/deco | 64 | 8x8 | 176254 | 276176 |

World-size distribution over 145 islands (both axes equal on 145/145):

| WS | 64 | 128 | 192 | 256 | 320 | 384 | 448 | 512 | 576 | 640 | 704 | 768 | 960 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| islands | 1 | 23 | 5 | 25 | 20 | 11 | 17 | 29 | 5 | 1 | 2 | 1 | 5 |

Cross-check: `rd3d Terrain/GridWidth = 32 × MapSize` on 145/145 (measured in §5's census), and
`GridWidth × UnitScale = MapSize` with `UnitScale` = `0x3D000000` = 0.03125 on 145/145.

---

## 3. The extra-large islands

117's ceiling is **960 × 960 WS** (30,720 × 30,720 grid cells). 1800 stops at 768 WS (three islands:
`moderate_c_01`, `colony03_a03_01`, `colony01_c_01`), so the largest 117 island is 1.25× the largest 1800
island per axis and 1.5625× in area, with 2.6× the `rd3d.data`.

| # | island | WS | GridWidth | `rd3d.data` B | `.a7m` B | MaterialMap | GritMap2 | CoarseHeightMap |
|---:|---|---:|---:|---:|---:|---|---|---|
| §2 #5 | `egypt_island_quadrant_01_x1_y1_layer01` | 960 | 30,720 | 57,341,808 | 24,608,421 | 7680² | 480×480·16 B | 1921²·2 B |
| §2 #4 | `egypt_island_quadrant_01_x1_y1` | 960 | 30,720 | 63,788,952 | 24,537,596 | 7680² | 480×480·16 B | 1921²·2 B |
| §2 #1 | `egypt_island_quadrant_01_x0_y0` | 960 | 30,720 | 60,554,736 | 27,429,065 | 7680² | 480×480·16 B | 1921²·2 B |
| §2 #2 | `egypt_island_quadrant_01_x0_y1` | 960 | 30,720 | 54,018,328 | 25,809,584 | 7680² | 480×480·16 B | 1921²·2 B |
| §2 #3 | `egypt_island_quadrant_01_x1_y0` | 960 | 30,720 | 53,047,424 | 24,285,570 | 7680² | 480×480·16 B | 1921²·2 B |
| §2 #6 | `roman_dlc01_island_continental_01` | 768 | 24,576 | 35,774,136 | 17,898,714 | 6144² | 384×384·16 B | 1537²·2 B |

Pool for all five: `data/dlc03/provinces/egypt/islands/pool/egypt_island_quadrant_01_x?_y?/<island>/`.
§2 #5 is a `_layer01` variant of §2 #4 (same quadrant, same `MapSize`, smaller `.a7m`); §2 #1
(`egypt_island_quadrant_01_x0_y0`) is the one whose bytes are used for every offset in §4 and §5.

The numbers used for the ranking are the declared `MapSize` (960) and the `rd3d` `GridWidth` (30,720), which
agree on all six rows. `UsedMaterialBits` on each 960 island is 19,660,736 B, and
`CoarseDisplacementMap` is 1921² × 1 B = 3,690,241 B — both new in 117 (§5).

**A note the viewer must not lose:** the 960-WS islands are one DLC03 province cut into four quadrants
(`egypt_island_quadrant_01_x0_y0` … `_x1_y1`); each quadrant is itself a full, independent 960 WS island with
its own `.a7m`, `.a7minfo` and `rd3d.data`. Nothing in the data links them beyond the naming.

---

## 4. The `.a7minfo` header — 117 vs 1800, with byte offsets

Both documents below are FileDB **v3**, so the record framing is identical and the offsets are comparable
record for record. The 117 file is `egypt_island_quadrant_01_x0_y0.a7minfo` (5,280 B, archive index 10 = `dlc03_provinces_01.rda`); the 1800 file is `moderate_3rdparty02_01.a7minfo` (1,120 B, archive index 24 = `data24.rda`).
The walk is byte-exact on both: **158 records** against footer `nodeCount-1 = 158` for 117, **39** against
`39` for 1800, no error (probe `dump`).

Framing (from `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` §1.5, re-verified by landing on the tag table):

```
record := u32 size ; u16 id ; u16 0            (8 bytes)
          value[size], padded up to a multiple of 8
id == 0 -> end of level; 1..0x7FFF -> tag; 0x8000..0xFFFF -> attribute
footer @ len-0x18: reserved, nodeCount, tagTableOffset, attributeTableOffset, 8, 0xFFFFFFFD
```

| 117 offset | len | id | element | value | 1800 offset | 1800 id | difference |
|---:|---:|---|---|---|---:|---|---|
| `0x000000` | 8 | `0x8001` | `MapSize` | `960, 960` | `0x000000` | `0x8001` | **none** — same place, same shape |
| `0x000010` | 0 | `0x0002` | tag `ActiveMapGrid` | — | `0x000010` | `0x0002` | none |
| `0x000018` | 4 | `0x8002` | `…/x` | 120 (= MapSize/8) | `0x000018` | `0x8002` | none |
| `0x000028` | 4 | `0x8003` | `…/y` | 120 | `0x000028` | `0x8003` | none |
| `0x000038` | 1,920 | `0x8004` | `…/bits` | 120 rows × align4(15) B | `0x000038` | `0x8004` | same rule, 64 B at 128 WS |
| `0x0007C8` | 16 | `0x8005` | `ActiveMapRect` | `0,0,960,960` | `0x000088` | `0x8005` | none (offset moves with `bits`) |
| `0x0007E0` | 0 | `0x0003` | tag `ObjectMetaInfo` | — | `0x0000A0` | `0x0003` | none |
| `0x0007E8` | 0 | `0x0004` | tag `RandomSlotObjects` | — | `0x0000A8` | `0x0004` | **renamed**: 1800 `SlotObjects` |
| `0x000800`…`0x001010` | — | `0x0001` | slot objects (children) | — | `0x0000B8` | `0x0004` | 117 nests two arrays of `None` |
| `0x001018` | 0 | `0x0005` | tag `StartCoastDirection` | — | — | — | **new root tag** |
| `0x001020` | 4 | `0x8008` | `…/value` | `0x401A7E3A` = 2.4142 | — | — | **new attribute** |
| `0x001040` | 0 | `0x0006` | tag `Version` | — | `0x0000C0` | `0x0005` | tag id **+1** |
| `0x001048` | 0 | `0x0007` | tag `VersionList` | — | `0x0000C8` | `0x0006` | tag id **+1** |
| `0x001050` | 0 | `0x0001` | `None` (EditorFile) | — | `0x0000D0` | `0x0001` | none |
| `0x001058` | 10 | `0x8009` | `FileTypeName` | `"EditorFile"` | `0x0000D8` | `0x8006` | attribute id **+3** |
| `0x001070` | 4 | `0x800A` | `FileVersion` | **4** | `0x0000F0` | `0x8007` | attribute id **+3**, value equal |
| … 8 more `VersionList` rows … | | | | EditorFile 4, SessionSettings 2, CameraSequences 2, ObjectLabels 2, TerrainSettings 2, ObjectGroups 3, NuggetsMasks 2, Regions 2, **Nuggets 10** | | | 1800 order identical; 1800 `Nuggets` = **8** |
| `0x001248` | 0 | `0x0008` | tag `AreaTiles` | 72 B of children | — | — | **new root tag** |
| `0x001298` | 0 | `0x0009` | tag `MapSource` | — | `0x0002C8` | `0x0007` | tag id **+2** |
| `0x0012A0` | 212 | `0x800B` | `SourceMap` | `data\dlc03\…\egypt_island_quadrant_01_x0_y0.a7me` (UTF-16) | `0x0002D0` | `0x8008` | attribute id **+3** |
| footer `-0x10` | | | tag table | `0x1390` | | | `0x398` |
| footer `-0x0C` | | | attribute table | `0x1410` | | | `0x3F0` |
| footer `-0x14` | | | node count | 159 | | | 40 |

What that says, in the order it matters:

1. **The fields the 1800 reader asks for are byte-identical in position and shape**: `MapSize` @`0x00`
   (8 B, two int32), `ActiveMapGrid` @`0x10` with `x` @`0x18`, `y` @`0x28`, `bits` @`0x38` and the
   `y × align4(ceil(x/8))` rule, `ActiveMapRect` @`0x05`-attribute id, `VersionList` with
   `FileTypeName`/`FileVersion` per entry, `MapSource/SourceMap` as UTF-16. `IslandCatalog.Read` therefore
   returns the world size for 117 exactly as for 1800 (145/145 non-zero, §2).
2. **`MapSize` is not a 117 invention.** It sits at `0x000000` in the 1800 v3 document too, and the
   `IslandCatalog` class comment claiming "the element occurs on 0 of 301 shipped documents" is **wrong**:
   measured over all 301 1800 `.a7minfo` (v1 180, v2 37, v3 84) `MapSize` is present and non-zero on
   **301/301** (probe `catalog` on the 1800 install: `mapSizeX` never 0; e.g. `moderate_3rdparty02_01`
   → 128, `moderate_c_01` → 768).
3. **Everything after `ActiveMapRect` shifts**, because 117 inserts two root tags (`StartCoastDirection`,
   `AreaTiles`) and three attributes (`ObjectId`, `Position`, `value`) in the middle of the id space. Ids
   are document-local (`docs\anno117\README.md`): bind by **name**, never by id. A reader that hardcodes
   `0x8006 = FileTypeName` reads `ObjectId` on 117.
4. Only one *value* differs inside the shared ladder: `VersionList/Nuggets/FileVersion` is 10 in 117 and 8
   in 1800. `EditorFile` is 4 in both.

---

## 5. The `rd3d.data` header — 117 vs 1800, with offsets

117 sample: `egypt_island_quadrant_01_x0_y0.a7m|rd3d.data`, 60,554,736 B, FileDB v3, 649,339 records
(footer `649,340`), walk byte-exact. 1800 sample: `moderate_3rdparty02_01.a7m|rd3d.data`, 1,384,456 B,
v3, 14,122 records (footer 14,123), byte-exact.

### 5.1 `Terrain` attributes, in file order

| 117 offset | id | name | 117 value (960 WS) | 1800 offset | 1800 id | 1800 value (128 WS) |
|---:|---|---|---|---:|---|---|
| `0x000008` | `0x8001` | `Version` | **2** | `0x000008` | `0x8001` | **2** |
| `0x000018` | `0x8002` | `GridWidth` | 30,720 | `0x000018` | `0x8002` | 4,096 |
| `0x000028` | `0x8003` | `GridHeight` | 30,720 | `0x000028` | `0x8003` | 4,096 |
| `0x000038` | `0x8004` | `NodeSize` | 32 | `0x000038` | `0x8004` | 32 |
| `0x000048` | `0x8005` | `UnitScale` | `0x3D000000` = 0.03125 | `0x000048` | `0x8005` | 0.03125 |
| `0x000058` | `0x8006` | `MaterialMapWidth` | 7,680 | `0x000058` | `0x8006` | 256 |
| `0x000068` | `0x8007` | `MaterialMapHeight` | 7,680 | `0x000068` | `0x8007` | 256 |
| `0x000078` | `0x8008` | `MaterialIDBlockSize` | **2** | `0x000078` | `0x8008` | 2 |
| `0x000088` | `0x8009` | **`GritMapWidth`** | 1,920 | `0x000088` | `0x8009` | **`TintMapWidth` = 512** |
| `0x000098` | `0x800A` | **`GritMapHeight`** | 1,920 | `0x000098` | `0x800A` | **`TintMapHeight` = 512** |
| `0x0000A8` | `0x800B` | **`PageSize`** | 512 | `0x0000A8` | `0x800B` | **`GritMapWidth` = 256** |
| `0x0000B8` | `0x800C` | **`MinMeshLevel`** | 2 | `0x0000B8` | `0x800C` | **`GritMapHeight` = 256** |
| `0x0000C8` | `0x800D` | **`MaxMeshLevel`** | **12** | `0x0000C8` | `0x800D` | **`PageSize` = 512** |
| `0x0000D8` | `0x800E` | `TintPageSize` | 512 | `0x0000D8` | `0x800E` | `MinMeshLevel` = 2 |
| `0x0000E8` | `0x800F` | `NodesPerMeshCluster` | 32 | `0x0000E8` | `0x800F` | `TintPageSize` = 512 |
| `0x0000F8` | `0x8010` | `Flags` | 10 | `0x0000F8` | `0x8010` | `NodesPerMeshCluster` = 32 |
| `0x000108` | `0x8011` | `NumMaterialCoverageLevels` | 4 (1 byte) | `0x000108` | `0x8011` | `UsingSplitImageHeightMaps` = 1 |
| `0x000118` | `0x8012` | `UsingSplitImageHeightMaps` | 1 (1 byte) | `0x000118` | `0x8012` | `HeightPageBorderTexels` = 8 |
| `0x000128` | `0x8013` | `HeightPageBorderTexels` | 8 | `0x000128` | `0x8013` | **`NodeSizeWS` = 1** (terrain-level) |
| `0x000138` | `0x8014` | `MaterialSetFileName` | `data/dlc03/graphics/library/environment/material_sets/egypt_materialset_01.xml` (156 B UTF-16) | — | — | absent |
| `0x0001E0` | `0x0003` | tag `ActiveMap` | x @`0x1E8`, y @`0x1F8`, bits @`0x208` (1,920 B) | `0x09EA20` | `0x000A` | same block, tag id **3 vs 0x0A**; the 1800 id is document-local |

Reading of that table:

* **From `0x88` on the two headers diverge**: 117 drops `TintMapWidth`/`TintMapHeight` from the header,
  moves `GritMapWidth/Height` up by two slots, inserts `MaxMeshLevel` and `Flags`, adds
  `NumMaterialCoverageLevels` and `MaterialSetFileName`, and moves `NodeSizeWS` down into each level.
  These are **attribute records in document order**, so their file offsets are only stable within one
  game. Any offset-based reader (the exe's `FUN_141c72510`, which reads `settings+0x00…+0x4c` in a fixed
  order, `docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` §1) must be re-derived for 117.
* **The viewer's reader is name-based**, so the shift is harmless: `IslandSceneLoader.ReadHeader`
  (`src\IslandEditor.Sequence\IslandSceneLoader.cs:157-176`) resolves `Terrain/<name>` and leaves
  `TintMapWidth`/`TintMapHeight` `null` on 117. That is a `NOT FOUND`, not a crash, and no render path
  consumes the two names (`IslandGeometryAudit` reports them only).
* `Flags` at `0x8010` is **optional**: on the 320 WS island `celtic_island_3rdparty_pirate_01` the first
  attribute after `NodesPerMeshCluster` is `NumMaterialCoverageLevels` (39 attributes, not 40), so the id
  map differs per document — the same trap as everywhere else in this format.

### 5.2 Block census over **all 145** `rd3d.data` (no sample)

Probe `scanrd3d` read and walked every shipped `rd3d.data` (1.47 GB decompressed, 145/145 parsed, 0 read
failures) and hashed the presence of each block by name:

| measurement | result | verdict |
|---|---|---|
| `Terrain/Version` = 2 | **145/145** | unchanged from 1800 |
| `MaterialIDBlockSize` = 2 | **145/145** | 1800's engine default is 4 (`0x141c72ad3`) but 1800 islands also ship 2 — not a 117 change |
| `NumMaterialCoverageLevels` | 4 on **144**, 3 on **1** | 117-only field |
| tag `GritMap2` present | **145/145** | kept |
| tag `SlushMap` present | **0/145** | **removed in 117** |
| tag `TintsMap` present | **0/145** | **removed in 117** |
| `Terrain/TintMapWidth`, `TintMapHeight` | **0/145** | **removed in 117** |
| tag `CoarseDisplacementMap` present | **145/145** | **new block** |
| `Terrain/UsedMaterialBits` + `NumUsedMatBitsMips` | **145/145** | **new blocks** |
| `MaterialMapWidth = GridWidth/4` | **145/145** | unchanged |
| `GritMap2` bytes = `w × h × 16` (8 int16 per block) | **145/145** | **same words-per-block as 1800** (`Rd3dBlockMapFormat("GritMap2", 8)`) |
| `CoarseHeightMap` w = `GridWidth/16 + 1`, bytes = `w × h × 2` | **145/145** | unchanged |
| `CoarseDisplacementMap` bytes = `w × h × 1` | **145/145** | new, 8-bit per sample |

Tag set, 117 (18) vs 1800 (19), both at `Terrain`'s document level:

```
117: Terrain ActiveMap AllNormalMapLevels Levels Flags TintMapLevels BaseTextureData CoarseHeightMap
     CoarseDisplacementMap MinYArray MaxYArray HasMeshArray GritMap2 WaterInfos WaterFlow PropGrid
     FileNames Instances
1800: Terrain Levels MinYArray MaxYArray HasMeshArray TintsMap GritMap2 SlushMap ActiveMap
     AllNormalMapLevels Flags BaseTextureData TintMapLevels CoarseHeightMap WaterInfos WaterFlow
     PropGrid FileNames Instances
```

117 also moves `BaseTextureData`: it is a child of **`TintMapLevels` only** (`0x003380`), while 1800 has one
under `AllNormalMapLevels` (`0x09EC30`) *and* one under `TintMapLevels` (`0x0BEE08`). The 1800 reader asks
for `Terrain/AllNormalMapLevels/BaseTextureData`, which is absent on 117 — a second silent `NOT FOUND` in
the same category as `TintMapWidth`.

### 5.3 The material-map arrays do not follow the 1800 count rule

Measured (`Terrain/MaterialIDs2`, `Terrain/MaterialAlphas2`, both depth-1 attributes):

| island | MaterialMapWidth | block | `MaterialIDs2` B | `MaterialAlphas2` B | `(w/b)²·4` (1800 rule) | `w²·4` (1800 rule) |
|---|---:|---:|---:|---:|---:|---:|
| 117 `…pirate_01` (320 WS) | 2,560 | 2 | **102,400** | **409,600** | 6,553,600 | 26,214,400 |
| 117 `…x0_y0` (960 WS) | 7,680 | 2 | **921,600** | **3,686,400** | 58,982,400 | 235,929,600 |
| 1800 `moderate_3rdparty02_01` | 256 | 2 | **65,536** | **262,144** | 65,536 ✔ | 262,144 ✔ |

On 1800 the shipped lengths are exactly the documented counts (`(w/b)²` and `w²`, both u32 —
`docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` §4). On 117 they are **16× and 64× smaller** and equal to
`MapSize²` bytes and `MapSize² × 4` bytes on both sampled islands (102,400 = 320², 921,600 = 960²;
409,600 = 4·320², 3,686,400 = 4·960²). So `TerrainMaterialMap`'s `ExpectedPackedMaterialIdCount`
(`src\IslandEditor.Core\Data\TerrainMaterialMap.cs:30`) would be 16× the shipped array on 117, and
`GetCell` would index past the end. **What the 117 packing means is UNKNOWN** — the two islands are
consistent with "1 byte per cell of a `MapSize²` grid" for the ids and "1 u32 per cell" for the alphas, but
that is a derivation from two documents, not a proven rule. `TerrainMaterialColors.cs:281` already prints
`ids {len}/{expected}`, which is the diagnostic that would expose it on a render.

---

## 6. Profile values (Anno 117)

Field for field against `GameProfiles.Anno1800` (`src\IslandEditor.Core\Games\GameProfiles.cs:20-25`).
Every value is either **PROVEN** (file/field named) or **NOT FOUND**.

### 6.1 `GameInstallEvidence`

| member | 1800 value | 117 value | proof |
|---|---|---|---|
| `ExecutablePath` | `Bin/Win64/Anno1800.exe` | **`Bin/Win64/Anno117.exe`** | file exists, 396,163,064 B; named by `anno8_install_script.vdf` (`"Firewall" "Anno 117 - Pax Romana (Steam)" %INSTALLDIR%\Bin\Win64\Anno117.exe`) |
| `ArchiveFolder` | `maindata` | **`maindata`** | same layout: 42 `.rda` + `file_h.db` live there |
| `ConfirmingArchivePatterns` | `^data0\.rda$` | **`^…\.rda$` (see 6.3)** | 42/42 shipped names match; 0/6 1800 names match |
| `SteamAppId` | 916440 | **3274580** | `steamapps\appmanifest_3274580.acf`: `"appid" "3274580"`, `"name" "Anno 117: Pax Romana"`, `"installdir" "Anno 117 - Pax Romana"` |
| `UserConfigFolder` | `Anno 1800` | **NOT FOUND** | `%USERPROFILE%\Documents\Anno 117\` and `…\Anno 117 - Pax Romana\` both exist and contain **only `mods\`**; no `config\engine.ini` anywhere under either (recursive scan, 0 files). The install ships no `*.ini` at depth ≤ 2 either. `Anno 117 - Pax Romana` is the folder name the launcher recorded, so it is the likely name, but "likely" is not a proof and the member stays NOT FOUND (see §11). |

### 6.2 Index and checksum

| item | 1800 | 117 | proof |
|---|---|---|---|
| index file | `maindata\file.db` | **`maindata\file_h.db`**, 148,229,944 B | `GameFileDatabase.IndexFileNames` already contains both (`GameFileDatabase.cs:50`); `FindIndex` returns `file_h.db` on this install |
| index DocumentType | FileDB v?, 11 attributes | FileDB **v3**, **8** attributes, 6 tags | attribute table: `FileName, ArchiveFileIndex, UncompressedSize, Position, CompressedSize, Flags, ModificationTime, LastArchiveFile` — no `ResidentBufferIndex`, no `Size`/`Buffer` |
| opens with the current reader | yes | **yes** — 429,641 files, 42 archives, 0 resident, 22,836 deleted, 1,156 ms | `GameFileDatabase.Open` |
| checksum file | `checksum.db`, 32 B | **`checksum_h.db`, 32 B** = `7d64bdc36396306b25a8149c6e61a2da` | `GameFileChecksum.PathOf` already returns it (`GameFileChecksum.cs:50,81`) |
| checksum status | Verified | **Verified** — stage-2 = `7d64bdc…`, salt `5443083368c9be33b50e3fdb3a8fa287` | `GameFileChecksum.Verify(maindata, Anno117.exe, db.Md5Hex)`; the same salt is present in **both** executables |
| `ifo_checksum.db` | not shipped | 10 B, ASCII `3368597954` | no code reads it; meaning **UNKNOWN** |

**Correction to the brief:** `checksum_h.db` is **not** 0 bytes — it is 32 bytes of lowercase hex, the same
shape as 1800's `checksum.db`, and it verifies against `file_h.db` through the *existing* code with the
*existing* salt. The checksum layer needs no change at all.

### 6.3 `GameArchiveSet`

42 `.rda` in `maindata`. `ArchiveFiles` order (index order) is authoritative — the engine reads that list,
and `RdaFileSystem.FromFileDatabase` keeps it:

`cdlc01_graphics, cdlc02_graphics, cdlc03_graphics, config, de_de0, dlc01_graphics, dlc01_provinces,
dlc02_graphics, dlc03_graphics_01, dlc03_graphics_02, dlc03_provinces_01, dlc03_provinces_02, en_us0,
fr_fr0, graphics_celtic, graphics_engine, graphics_library, graphics_misc, graphics_portrait,
graphics_roman_celtic, graphics_roman, graphics_skins, graphics_ui, infotips, provinces_celtic,
provinces_roman, script, shaders, shared_configs, sound, ui, video, zh_cn0, zz_patchfiles_150, _151, _152,
_160, _161, _200, _210, _300, file_browse_patterns` (+ `.rda`).

Data archives are all of them except the four locales (`de_de0`, `en_us0`, `fr_fr0`, `zh_cn0`) and
`file_browse_patterns` (a UI cache, 463 `filebrowsercache/*.dat`). A pattern that selects exactly the
shipped set and none of the 1800 names:

```
^(?:(?<locale>[a-z]{2}_[a-z]{2})(?<order>\d+)|zz_patchfiles_?(?<order>\d+)|(?:c?dlc\d+_)?(?:graphics|provinces)(?:_[a-z0-9]+)*|config|shared_configs|shaders|ui|infotips|script|sound|video|file_browse_patterns)\.rda$
```

Tested: matches **42/42** shipped names; does **not** match `data0.rda`, `data14.rda`, `benchmark.rda`,
`file.db`, `checksum_h.db`. The index paths use the same `data/` prefix as 1800 (`data/…` 383,068 paths) —
plus `shared/…`, which 1800's path table has no slot for (§6.4).

Ordering caveat: `GameArchiveSet.Order` sorts `dataN` / locale / benchmark; 117 has neither `dataN` nor a
benchmark, and the patch archives' order matters. The regex is only *selection*; the order must keep coming
from `file_h.db`'s `ArchiveFiles` list (`GameArchiveFiles.BuildFromGameIndex` already does that).

### 6.4 `GamePathTable`

`GamePathTable` is positional: `(DataFolder, SharedFolder, BaseContentFolder, AssetsFile,
AssetTemplatesFile, AssetPropertiesFile, EngineConfigFolder, MaterialSetsFolder, AmbientLocalFolder,
AmbientGlobalFolder, EngineSettingsFile, EngineGlobalsFile, PropSetsFile, CameraFile, GraphicsFolder,
TerrainMaterialsFolder, SkyCubeFolder, ColorGradingFolder, EngineTextures, ModdedIslandPoolFolder,
PostEffectsFile, ColorGradingPattern, PostEffectsPattern)`. With `DataFolder="data"` and
`BaseContentFolder="base"`, `GamePath(x)` = `data/base/<x>`.

| slot | 1800 value | 117 value (content-relative) | resolved 117 path | status |
|---|---|---|---|---|
| `DataFolder` | `data` | **`data`** | — | PROVEN (383,068 paths) |
| `SharedFolder` | `null` | **`shared`** | — | PROVEN (46,110 paths; 32,172 shared-only) |
| `BaseContentFolder` | `""` | **`base`** | — | PROVEN (every content path is `data/base/…` or `shared/base/…`) |
| `AssetsFile` | `config/export/main/asset/assets.xml` | **`config/export/assets.xml`** | `data/base/config/export/assets.xml` | PROVEN (1 file) |
| `AssetTemplatesFile` | `…/templates.xml` | **`config/export/templates.xml`** | `data/base/config/export/templates.xml` | PROVEN |
| `AssetPropertiesFile` | `…/properties.xml` | **`config/export/properties.xml`** | `data/base/config/export/properties.xml` | PROVEN |
| `EngineConfigFolder` | `config/engine` | **`config/engine`** | `data/base/config/engine` | PROVEN (`globals.xml`, `prop_sets.xml`, `unit_scales.xml`, `imageinfos.dat`, `animations.db`) |
| `MaterialSetsFolder` | `config/engine/material_sets` | **`graphics/library/environment/material_sets`** | `data/base/graphics/library/environment/material_sets` | PROVEN (17 files) |
| `AmbientLocalFolder` | `config/engine/ambientsettings/local` | **`config/engine/ambientsettings`** | `data/base/config/engine/ambientsettings` | PROVEN (101 XMLs, **no `local/` or `global/` subdirectory**) |
| `AmbientGlobalFolder` | `config/engine/ambientsettings/global` | **NOT FOUND** (null) | — | one flat folder; no global set exists |
| `EngineSettingsFile` | `config/engine/enginesettings/default.xml` | **`config/engine/enginesettings/default.xml`** | same | PROVEN (with `extended.xml` next to it) |
| `EngineGlobalsFile` | `null` | **`config/engine/globals.xml`** | exists | PROVEN (1800 passes null; 117 ships one) |
| `PropSetsFile` | `config/engine/prop_sets/prop_sets.xml` | **`config/engine/prop_sets.xml`** | `data/base/config/engine/prop_sets.xml` | PROVEN (1 file, one level up from 1800) |
| `CameraFile` | `config/game/camera.xml` | **`config/game/camera.xml`** | same | PROVEN |
| `GraphicsFolder` | `graphics` | **`graphics`** | `data/base/graphics` (+ `shared/base/graphics`, 32,315 paths) | PROVEN |
| `TerrainMaterialsFolder` | `graphics/landscape/terrain` | **NOT FOUND** | — | 117 has **no** `landscape/` directory at all (0 paths); not consumed anywhere in `src\` |
| `SkyCubeFolder` | `graphics/effects/sky` | **`graphics/engine/sky`** | `data/base/graphics/engine/sky` | PROVEN (moon, stars, `moon_phases/`) |
| `ColorGradingFolder` | `graphics/effects/color_grading` | **`graphics/library/ambient/color_grading`** | `data/base/graphics/library/ambient/color_grading` | PROVEN (17 `.exr` LUTs, `lut_unique/`) |
| `ModdedIslandPoolFolder` | `sessions/islands/pool/modded` | **NOT FOUND** (null) | — | 117 has **no** `sessions/` island pool (0 paths); islands live under `provinces/<nation>/islands/pool` |
| `PostEffectsFile` | `config/engine/posteffects/post/default.pfx` | **`config/engine/posteffects/default.pfx`** | `data/base/config/engine/posteffects/default.pfx` | PROVEN (11 `.pfx`, no `post/` level) |
| `ColorGradingPattern` | `[^/]*\.png` | **`[^/]*\.exr`** | — | 117 LUTs are `.exr` (`lut_neutral.exr`, `roman_01_hdr.exr`, …); the 1800 `.png` pattern matches **0** |
| `PostEffectsPattern` | `null` | `null` | — | not needed |

`ModdedIslandPoolFolder = null` is fine for opening an island: `GameProfile` only requires it when
`ModPackaging` is non-null (`GameProfile.cs:86-89`).

### 6.5 `GameEngineTextureSet`

The 1800 record is `(WaterFoam, Noise, Noise2, Noise3D)` plus `UnderwaterHeightMap`, `WaveSmallXZ`,
`WaveSmallY`. Measured on the 117 index:

| member | 1800 path | 117 path | status |
|---|---|---|---|
| `WaterFoam` | `data/graphics/effects/water/foam01.psd` | **`data/base/graphics/engine/water/foam01_0.dds`** | PROVEN — name kept, folder and extension changed (`.psd` → `_0.dds`) |
| `Noise` | `data/graphics/effects/noise/noise_tex_3_16.png` | **`data/base/graphics/engine/noise/noise_tex_3_16_0.dds`** | PROVEN |
| `Noise2` | `data/graphics/effects/noise/noise01.png` | **`data/base/graphics/engine/noise/noise01_0.dds`** | PROVEN |
| `Noise3D` | `data/graphics/effects/noise/noise_3d.dds` | **`data/base/graphics/engine/noise/noise_3d.dds`** | PROVEN — identical file name |
| `UnderwaterHeightMap` | `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` | **NOT FOUND** | 0 hits for `underwater_heightmap` in 429,641 records |
| `WaveSmallXZ` | `data/graphics/effects/water/waves_small_xz.dds` | **NOT FOUND** | 0 hits for `waves_small_xz`; only `…/water/waves_small_y.dds` ships |
| `WaveSmallY` | `data/graphics/effects/water/waves_small_y.dds` | **`data/base/graphics/engine/water/waves_small_y.dds`** | PROVEN |

`BlueNoise` is not set on 1800; 117 ships a candidate (`data/base/graphics/engine/noise/blue_noise_32_0.dds`,
`…/blue_noise_64_r8g8_0.dds`) but nothing yet ties it to `cBlueNoise`, so it stays unset.

### 6.6 `GameFileDbFormat` and `GameIslandValidation`

| member | 1800 | 117 | proof |
|---|---|---|---|
| `AcceptedVersions` | `[1, 2, 3]` | **`[1, 2, 3]`** (unchanged) | every 117 island document measured is v3 (`.a7minfo` 145/145, `rd3d.data` 145/145, `gamedata.data` v10; sample), so nothing outside 1–3 is needed |
| container magic | `0xFFFFFFFD` at `len-4` | **`0xFFFFFFFD`** | footer of every 117 document walked |
| `SchemaSet` | `Anno1800Island` | **`Anno117Island`** (six embedded XMLs, shipped 2026-11-14) | `FileDbSchemaLibrary.For` **is** on the ordinary load path: `IslandSceneLoader.Load:68` → `GameDataTree.Read:61` → `ReadStaticPlacements:67` asks for `GameData` for every island, and `IslandDump`/`TypedDocument`/`SessionXmlDecode` ask for `Rd3d`, `HeightPage`, `MeshPage`, `IslandInfo`, `MapTemplate`. Before the 117 set existed, `--island-audit` was **145/145 failed** with "Aucun schéma FileDB GameData pour Anno117Island". The set is measured, not inherited: `ANNO117-SCHEMA-SET.md` |
| `RequiredGameplayBlocks` | `TerrainManager, RegrowManager, AreaManager, AreaManagerData, AreaIDs, SpawnAreaPoints` | **`TerrainManager, RegrowManager, AreaManager, AreaManagerData, AreaIDs` + one 117 spawn block** | measured direct children of `GameSessionManager` in the 960 WS `gamedata.data` (95 tags, 19,095 records walked byte-exact): all five shared names present; **`SpawnAreaPoints` absent** — the 117 spawn blocks are `ObjectSpawnManager` (tag 66) with `StaticSpawnAreaGrids`/`GridPerSubId` (67/68) |
| `NormalMapMeshLodLimit` | `null` | **`null`** | still NOT FOUND for either game |

The 117 `gamedata.data` root adds managers 1800 has no equivalent for (`SeasonManager`, `WeatherManager`,
`IrrigationManager`, `SessionUnitManager`, `RomanizationManager`, `VolcanoEruptionManager`,
`DummyVisualEffectsManager`) and drops some 1800 ones; the four fields the island reader uses
(`SessionSettings/WorldSize`, `PlayableArea`, `GlobalAmbientName`, `VegetationPropSetName`) exist on both
sides (04-ISLANDS §3.3).

### 6.7 `GameRd3dBlockMaps`

| member | 1800 | 117 | proof |
|---|---|---|---|
| `GritMap` | `Rd3dBlockMapFormat("GritMap2", 8)` | **`("GritMap2", 8)`** — unchanged | `GritMap2` map bytes = `w·h·16` on **145/145** (§5.2); e.g. 480×480 → 3,686,400 B on the 960 island, 384×384 → 2,359,296 B on the 768 island |
| `SlushMap` | `("SlushMap", 4)` | **NOT FOUND (null)** | tag absent on **145/145** |
| `TintMap` | `("TintsMap", 4)` | **NOT FOUND (null)** | tag absent on **145/145**; `GameRd3dBlockMaps` already accepts null for both (`GameRd3dBlockMaps.cs:6`) |

The 1800 `DeclareLiterals` loop that registers `words_per_block` for each map (`GameProfiles.cs:79-84`) must
therefore declare only `GritMap2` for 117 — its current wording ("64x64x8 / 64x64x4 / 128x128x4") is 1800's.

### 6.8 `ObjectShaderFamily`

1800 maps `ShaderID → family` for ids 0,1,2,6,7,8,9,14,16,17,18. What 117's `.cfg` files carry — sample of
**130 of 19,439** `.cfg` (every 150th path by ordinal), 891 `<ShaderID>` records:

| ShaderID | records | in the 1800 map? | | ShaderID | records | in the 1800 map? |
|---:|---:|---|---|---:|---:|---|
| **8** | 473 | yes (Model) | | 20 | 9 | **no** |
| **22** | 49 | **no** | | 21 | 7 | **no** |
| **1** | 42 | yes (Model) | | 19 | 5 | **no** |
| **6** | 18 | yes (TextureAtlas) | | 0 | 5 | yes (Cloth) |
| **23** | 9 | **no** | | 14 | 5 | yes (Interface) |
| **7** | 4 | yes (Water) | | 18 | 3 | yes (LowPoly) |
| **2** | 2 | yes (Glass) | | 24 | 2 | **no** |
| **4** | 1 | **no** | | 5, 9, 16, 17 | 0 seen | 9/16/17 in 1800, not seen here |

The family is not stated by the file; the `.cfg` names the shader *material* instead, and those names are
117's: `Common [PhysicallyBasedSubstance]` 105, `Common [ModelCommon]` 17, `Common [LowPoly]` 2,
`Common [TerrainDecal]` 1, `Common [ModelWater]` 1 (same sample; one extracted example:
`data/base/graphics/celtic/environment/props/rocks/celtic_cliff_01/celtic_cliff_01_a.cfg`, 5,189 B,
`<ShaderID>24</ShaderID>`, `<VertexFormat>P4h_N4b_G4b_B4b_T2h</VertexFormat>`).
**Which family ids 4, 5, 19–24 are is UNKNOWN** — the mapping is this project's decoding and must be
re-derived from 117's `model_*.fx`, not copied from 1800.

### 6.9 `GameWaterFieldNames`, material set, `MaterialMapStorageKind`

| member | 1800 | 117 | proof |
|---|---|---|---|
| `ShaderOnlyFields[0]` | `cDayNight` | **`cDayNight`** | `reference\shaders\117\data\shaders\include\constants.fxh:67` |
| `…[1]` | `cWaterQuality` | **NOT FOUND** | **0** occurrences across all 273 shipped `.fx`/`.fxh` (§10) |
| `…[2]` | `cLgtDirectionUncapped` | **`cLgtDirectionUncapped`** | `constants.fxh:120` |
| `…[3]` | `cLgtCamBoundActive` | **NOT FOUND** | 0 occurrences |
| `…[4]` | `cInlandWaterHeightOffset` | **NOT FOUND** | 0 occurrences; 117 has `cbInlandWater` with `cIWHeightOffset` instead (`constants_inland_water.fxh:19-25`) |
| `ScatteringSunColourField` | `cScatteringSunColor` | **NOT FOUND (null)** | 0 occurrences; 117's atmosphere is `cbAtmosphere` (`constants_atmosphere.fxh:30-63`) — no single sun-colour scalar |
| `DefaultMaterialSetName` | `terra_01.xml` | **`null`** | `terra_01` appears **0** times in the 117 index; every 117 island carries its own `Terrain/MaterialSetFileName` (145/145), so no fallback name is needed or provable |
| `MaterialMapStorageKind` | `Rd3dRaster` | **`Rd3dRaster`** | `Terrain/MaterialIDs2` + `MaterialAlphas2` are rd3d attributes on 145/145 (§5.3) |

Two of the five water names survive; three do not. The viewer's water path looks those names up in a
captured cbuffer, so on 117 it would be blind on water quality, camera-bound light and inland height — a
`NOT FOUND` per field, not a guess.

### 6.10 `GameRendererKind.Deferred117`

**Confirmed from 117's own shipped shader source** (the same files `shaders.rda` ships:
`data/shaders/fx/terrain.fx`, 2,953 B, and `data/shaders/include/terrain.fxh`, 107,814 B / 3,062 lines; both
are index records — `shaders.rda` carries 119 `.fx`, 154 `.fxh`, 34,619 `.fxo`):

| fact | 117 | 1800 |
|---|---|---|
| `psTerrainDeferred` | **`terrain.fxh:2017`** — `void psTerrainDeferred(in VSOutputTerrain, out GBufferOut output, …)`, body `TerrainShading(...)` → `PackGBuffer(gbuffer)` | **absent** — 0 occurrences in the whole 1800 source set |
| bindings | `SetPixelShader(psTerrainDeferred(…))` at `terrain.fxh:2575`, `:2607`, `:2642` | `SetPixelShader(psTerrain(…))` at `2120`, `2157`, `2184` |
| depth prepass | `psTerrainDeferredPreZ` `terrain.fxh:2042`, bound at `:2674`, `:2695`, `:2718` | no pre-Z variant |
| G-buffer | `gbuffer.fxh` — `GBufferOut { Dst0..Dst3 }` (Dst3 = velocity), `GBUFFER_MATERIAL_ID_STANDARD/PLANT/TERRAIN/CLOTH/ARCTIC/DAMAGE/INFOLAYER`, `DeferredShaderPermutation DSP_BASIC/LIGHTS/CLOTH/ARCTIC` | **no `gbuffer.fxh` in the 1800 source set** |
| deferred lighting | `deferred_shading.fx` (28,904 B): compute uber-shader, "Standard Deferred" + "Tiled Deferred", `COMPUTE_SHADER_LIGHTING`, `BRDF_AO`/`BRDF_SELF_SHADOW` for terrain | forward only |
| atmosphere / water | `cbAtmosphere` (physically based sky), `cbWater` (`cWaterColorDeep`, `cViewDepth`, `cScatterColor`…), `ocean_simulation.fx`, `water_physical_waves.fx` | 1800's `constants.fxh` water/scattering fields of §6.9 |
| upscaling / AA | `fsr3upscaler.fx`, `smaa.fx` (104,299 B), `ssr.fx`, `raytrace_ao/gi/reflections`, `pathtrace.fx` | different set |

So `Deferred117` is not a label someone chose: 117 compiles `psTerrainDeferred` and a `gbuffer.fxh`, and
1800 does not. (Compiled-effect side, measured in `docs\anno117\06-SHADERS.md:424-435`: `USING_DEFERRED_SHADING=1`
appears in 17,310 of the 34,619 `.fxo`, `USING_FORWARD_SHADING` in 17,309 — the two are exactly
complementary, i.e. both permutations are built and the runtime picks.)

### 6.11 The remaining profile members

| member | 117 | why |
|---|---|---|
| `GameIslandFormats` | **`(2, 1)`** — unchanged | the 117 `.a7m` is read by `RdaArchive` as resource file V2.2 (members extracted in §5/§6), so the magic value is the same 2; the zlib level stays the editor's own non-game value 1 |
| `GameEngineConstants` | `SeaLevelWorldMetres 0` **NOT FOUND**, `TerrainBakedTexSize 512` **NOT FOUND for 117**, `TerrainNormalMapIntensity`, `TerrainParallaxIntensity`, `TerrainSelfShadowIntensity`, `TerrainSelfShadowLength`, `GlowBrightness` — **all NOT FOUND** | every one of them is a 1800 live-read or a defining of a 1800 `.fxo`; none has been measured on `Anno117.exe`. Copying them would be exactly the defect the ledger exists to catch. `Engine` is therefore a `GameEngineConstants` of NOT FOUNDs, or `GameFeature.TerrainConstants` stays unsupported |
| `GameModPackaging` | `null` | no 117 mods folder has a shipped island pool; `Documents\Anno 117 - Pax Romana\mods` exists but nothing states its layout |
| `Post` (`GamePostConstants`) | **null** | not measured for 117 |
| `WaterFields` | see 6.9 | — |

**A consequence worth stating plainly:** with `Engine` unsupported, `GameProfile.Engine` throws
`GameFeatureNotSupportedException`, so any code path that reads terrain render constants would report the
feature as unsupported rather than draw with 1800 numbers. That is the intended behaviour, not a bug.

---

## 7. Profile gap list — what actually breaks, in order

| # | where | what breaks | class |
|---|---|---|---|
| 1 | `GameProfiles.All` | no 117 row → `GameInstall.TryDetect` cannot confirm the folder → "This folder does not hold the archives of any supported game (Anno 1800)" (`GameInstall.cs:47`) | profile |
| 2 | `GameArchiveSet` | 1800 pattern `^data0\.rda$` matches **0** of 117's 42 archives; `GameInstall.Archives()` would throw "aucune archive de données" for 117 (`GameInstall.cs:16`) | profile |
| 3 | `GameId` | enum has only `Anno1800` → a 117 profile cannot be constructed at all (`GameId.cs`) | code |
| 4 | `GamePathTable` | 5 of 21 slots point at paths 117 does not ship: `AmbientGlobalFolder`, `TerrainMaterialsFolder`, `ModdedIslandPoolFolder`, `ColorGradingFolder`, `ColorGradingPattern` | profile |
| 5 | `GameIslandValidation` | `SpawnAreaPoints` is absent from 117's `GameSessionManager` → a required-block check would fail every island | profile |
| 6 | `GameRd3dBlockMaps` | `SlushMap`/`TintsMap` absent on 145/145 → a non-null entry would make the viewer expect a block that is not there | profile |
| 7 | `ObjectShaderFamily` | ids 4, 5, 19–24 unknown, 9/16/17 not observed → prop shading families would be wrong (or `NOT FOUND`) | profile (needs RE) |
| 8 | `GameWaterFieldNames` | 3 of 6 names absent from 117's shaders | profile |
| 9 | `IslandSceneLoader.ReadMaterialMap` | the 1800 count rule `(w/b)²` / `w²` is 16× / 64× the shipped 117 arrays (§5.3) → `GetCell` index range | reader (needs the 117 packing rule) |
| 10 | `IslandSceneLoader.ReadPropResources` | every 117 prop descriptor is a `.cfg` (plain `<Config>` text); the loader tries FileDB first and reports `NOT FOUND` for **all** of them (measured on the 960 island: every prop document, e.g. `…/celtic_cliff_01_a.cfg`, `FileDbFormatException: fin de fichier invalide`) | reader |
| 11 | ambient resolution | `GlobalAmbientName` + `AmbientLocalFolder` now resolve (117 path is one level up), so this is *fixed* by the path table; `pbr_wetlands_rain_light_cold_02` (2 islands) has no file in the index (**NOT FOUND**) | data |
| 12 | `EngineIni.DefaultPath` | `DefaultPathFor(GameProfiles.All[0])` (`EngineIni.cs:54`) always reads the first profile's Documents folder; with 117 second in `All`, a 117 session would still read `Anno 1800\config\engine.ini` unless the call site passes the session's profile | code |
| 13 | `Program.Viewer.cs:109` | `renderer != Forward1800` → `NOT FOUND game.renderer`, `SetResult("unsupported-renderer")`, **exit 4**, before the island is loaded | code (deliberate) |
| 14 | `ViewerSession.cs:82` | the "not in the index" message spells `maindata\file.db` for both games | cosmetic |
| 15 | `FileDbSchemaSet` | only `Anno1800Island`; the XML-decode tooling (`filedb`, `IslandDump`) would emit 1800 element names for a 117 document | tooling |

Classes 1–8, 12 are profile/code; 9–10 are reader work; 13–15 do not block *opening*.

---

## 8. Rendering reality check — what a faithful 117 island view needs

The data reaches the renderer as far as the reader takes it, and the reader takes it all the way to a loaded
scene: `IslandSceneLoader.Load` on the 960 WS island returns **without an exception** (probe `scene`, exit 0;
`rd3d` 649,339 records, `gamedata` 19,095 records, material set `egypt_materialset_01.xml` resolved from the
document, `mapimages 2/4 resolved` from the `_gamedata` sibling folder, all props `NOT FOUND` per §7.10).
No frame was produced: the viewer refuses before loading (`Program.Viewer.cs:109`).

Concretely, to shade it the way 117 does, a `Deferred117` renderer needs at least:

1. **A G-buffer and a deferral**. 117's terrain pixel shader *writes* `GBufferOut` (`terrain.fxh:2017`,
   `PackGBuffer`), 4 render targets including velocity (`gbuffer.fxh:104-110`), then a compute uber-shader
   lights them (`deferred_shading.fx`). The 1800 renderer's terrain pixel shader lights in place
   (`psTerrain` → `PSOutRTTDefault`). These are not the same pipeline, and no amount of constant-wrangling
   makes one produce the other.
2. **A depth prepass** (`psTerrainDeferredPreZ`, `terrain.fxh:2042`) — 117 dithers and depth-writes before
   shading; the 1800 forward path does not.
3. **Material-id-driven shading** (`GBUFFER_MATERIAL_ID_TERRAIN/PLANT/CLOTH/ARCTIC/DAMAGE/INFOLAYER`,
   `DSF_LIGHTS/CLOTH/ARCTIC`, `DSP_BASIC/LIGHTS/CLOTH/ARCTIC`) instead of the `ObjectShaderFamily`
   forward switch.
4. **The 117 atmosphere** — `cbAtmosphere` (sun/moon irradiance, Rayleigh/Mie/ozone, multiscatter LUT),
   not 1800's ambient XML constants; this alone changes every pixel's light.
5. **The 117 water model** — `cbWater` + `ocean_simulation.fx` + `water_physical_waves.fx`
   (`NUM_OCEAN_BANDS=4`), with `cSmallWaveDisplacementMapXZ/_Y` volumes for which 117 ships only the `_Y`
   file (§6.5) — the XZ half is missing, so even a perfect port cannot reproduce the surface.
6. **Occlusion/reflection/AA**: 117 builds `ssr.fx`, `raytrace_ao.fx`, `raytrace_gi.fx`,
   `raytrace_reflections.fx`, `smaa.fx`, `fsr3upscaler.fx`. Any preview that omits them differs from the
   game, and must print that as an omission rather than silently look "close enough".
7. **The 117 material map** (§5.3) — without the packing rule the splat weights are not readable, so
   terrain colour is wrong even before lighting.

What a *faithful-enough-for-editing* 117 view could legitimately be is a separate, smaller claim: the same
**geometry** (`.tmc` mesh pages, 33,802 of them; `MinMeshLevel = 2`, so L2+ carries the geometry) and the
same **height field** (`.ctt` pages, whose decoded element set is identical to 1800's — 04-ISLANDS §4.3).
That is a viewer decision, and it should be stated as one per AGENTS.md, not smuggled in as "the 117
renderer".

---

## 9. The smallest set of changes that lets the viewer *open* one 117 island

Ordered, minimal, and each one verifiable on its own:

1. **`GameId` += `Anno117`** (`src\IslandEditor.Core\Games\GameId.cs`). One enum member; nothing else in
   `src\` switches exhaustively on it (checked: `GameId.Anno1800` appears only in `GameProfiles.cs`).
2. **Fill `GameProfiles.Anno117`** (`src\IslandEditor.Core\Games\GameProfiles.Anno117.cs:32`, currently
   `=> []`) with one `new GameProfile(GameId.Anno117, "Anno 117", …)` carrying §6.1–6.7 and §6.9 values, and
   the members that are NOT FOUND left out (which is what makes `Supports(...)` report them). No 1800 value
   is copied; `Engine` and `Post` stay absent.
3. **Extend `DeclareLiterals`** (`GameProfiles.cs:76-110`) from `GameProfile profile = Anno1800;` to a loop
   over `All`, so the 117 numbers land in the provenance ledger instead of being undeclared.
4. That is the whole set for *opening*. With it, on this install:
   - `GameInstall.TryDetect` confirms the folder (42/42 archives match);
   - `GameFileDatabase.Open` reads `file_h.db` (already works);
   - `GameFileChecksum.Verify` returns **Verified** (already works);
   - `IslandCatalog.Read` lists **145 islands** with their real world sizes (already works — measured);
   - the island chooser would show them, and `--list-islands` would print them;
   - `IslandSceneLoader.Load` loads one (already works — measured, exit 0).

   and then `Program.Viewer.cs:109` stops with `NOT FOUND game.renderer` / exit 4, because the 117 renderer
   is not implemented. That is the honest boundary: **the viewer can be made to open, list and load a 117
   island; it cannot be made to draw one faithfully** without §8.

Steps 1–3 are ~1 enum member, one profile file, and a loop. Everything else on the list — the material-map
packing rule (§5.3, #9), the `.cfg` prop descriptor (#10), the shader-family mapping (#7), the 117 renderer
(§8) — is real work that no profile value can substitute for.

### 9.1 Implemented 2026-11-13

Steps 1–3 are in, each in its own file so the two games cannot drift into one another:

| change | file |
|---|---|
| `GameId.Anno117` | `src\IslandEditor.Core\Games\GameId.cs` |
| the profile, §6 values only, `Engine`/`ModPackaging`/`Post`/shader families absent | `src\IslandEditor.Core\Games\GameProfiles.Anno117.cs` (its own file, `GameProfiles` is now `partial`) |
| `FileDbSchemaSet.Anno117Island` (no schema XML: an XML decode fails loudly instead of using 1800's element names) | `src\IslandEditor.Core\Games\FileDbSchemaSet.cs` |
| 117's provenance declarations (`game117.*`, not `game.*`) | `GameProfiles.Anno117.cs` `DeclareAnno117Literals`, called from the static ctor |
| `All` aggregates 1800 first, then 117 | `GameProfiles.cs` |

Measured after the change:

```
--list-islands <117>   145 islands, exit 0   (e.g. egypt_island_quadrant_01_x1_y1  960x960 WS  grid 120x120  editor v4)
--list-islands <1800>  300 + benchmark, exit 0   (unchanged)
open a 117 island      exit 4, "NOT FOUND renderer: Anno 117 - Pax Romana declares Deferred117;
                       this build has only the Anno 1800 forward renderer (Forward1800)"
tests                  451/451, build 0 warnings
```

One trap found while wiring it: the 117 **confirmation** pattern must not use the locale names
(`de_de0.rda` etc.) or a broad archive pattern — 1800 ships locale archives too, and
`GameInstall.TryDetect` then reports "several games" for an 1800 folder. Confirmation is now the two
117-only names `^provinces_roman\.rda$` + `^provinces_celtic\.rda$`; the broad pattern stays where it
belongs, in `GameArchiveSet` (selection).

---

## 10. Evidence index

Scratch (`%TEMP%\opencode\a117\`, nothing in the repository was modified):

| path | what it is |
|---|---|
| `probe\` | `a117probe` — C# console referencing the built `IslandEditor.Formats.dll`, `IslandEditor.Core.dll`, `SequenceCore.dll`; commands `index`, `catalog`, `ext`, `dump`, `scaninfo`, `scanrd3d`, `verify`, `scene`, `shaderids` |
| `index117.tsv` | all 429,641 live 117 records: path, archive, position, stored size, size, flags |
| `index1800.tsv` | the same for Anno 1800 (442,067 records) |
| `catalog117.csv` / `catalog1800.csv` | `IslandCatalog.Read` output: 145 / 301 entries |
| `a7minfo117.csv` / `a7minfo1800.csv` | container version + first 64 bytes of every `.a7minfo` |
| `rd3d117.csv` | the 145 × block census of §5.2 |
| `ext117\` | `q_x0_y0.{a7minfo,rd3d.data,gamedata.data}`, `pirate.rd3d.data`, two `.cfg` |
| `ext1800\` | `moderate_3rdparty02_01.{a7minfo,rd3d.data}`, `moderate_l_01.a7minfo` |
| `dump117_a7minfo.txt`, `dump1800v3_a7minfo.txt` | the offset-by-offset record dumps of §4 |
| `dump117_rd3d.txt`, `dump117_pirate_rd3d.txt`, `dump1800v3_rd3d.txt` | the header dumps of §5 |
| `dump117_gamedata.txt` | the 95-tag `GameSessionManager` tree of §6.6 |
| `scene960.log` | `IslandSceneLoader.Load` on the 960 WS island |
| `shaderids117.csv` | the `.cfg` `ShaderID`/`Common[…]` sample of §6.8 |

In-repo documents this one leans on (cited, not re-measured): `docs\anno117\04-ISLANDS.md` (island family,
page census), `docs\anno1800\ANNO1800-01-CONTAINERS-FILEDB.md` §1.3-1.6 (record framing, footer),
`docs\anno1800\ANNO1800-07-ISLAND-DOCUMENTS.md` §1/§4 (the 1800 field table and the material count rule),
`docs\anno117\06-SHADERS.md` §1/§3 (shader archive facts, `USING_DEFERRED_SHADING` histogram).

Note on the brief: the file `docs\anno1800\readers\READER-ISLAND-HEADER.md` it names **does not exist** in
this tree. The 1800 island-header layout lives in `READER-RD3D-HEADER.md` (for `rd3d.data`) and in
`IslandCatalog.cs` (for `.a7minfo`); both were used above.

---

## 11. UNKNOWN

| question | status | what was checked |
|---|---|---|
| the 117 Documents config folder (`UserConfigFolder`) | UNKNOWN | both candidate folders exist and hold only `mods\`; no `engine.ini` under either (recursive), none under the install (depth 2). Not guessed. |
| `ifo_checksum.db` (10 B, ASCII `3368597954`) | UNKNOWN | no reader in `src\` reads it; not mentioned in `docs\anno117\02-INDEX.md` |
| the 117 material-map packing (`MaterialIDs2`/`MaterialAlphas2`, `UsedMaterialBits`, `NumUsedMatBitsMips`) | UNKNOWN | two islands consistent with `MapSize²` bytes / `MapSize²` u32; the rule is **not** proven, and the 1800 rule does not reproduce it |
| `ObjectShaderFamily` for ShaderID 4, 5, 19–24 | UNKNOWN | sample of 130 `.cfg`; ids observed, families not established |
| what 117's `.cfg` prop descriptor contains vs 1800's `.prp` (field by field) | UNKNOWN | both are `<Config>` pseudo-XML; only the file extension and the reader's attempt were checked |
| `GameEngineConstants` for 117 (sea level, baked tex size, terrain intensities, glow) | NOT FOUND | none measured on `Anno117.exe`; not copied from 1800 |
| whether the number 3 vs 4 in `NumMaterialCoverageLevels` (1 island of 145) correlates with anything | UNKNOWN | one island differs; not investigated |
| the 117 `.a7m`'s own bundle version string | PROVEN only as "readable as RDA V2.2" | `RdaArchive` opened and extracted both members; the literal first bytes were not printed here |
