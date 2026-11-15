# Anno 1800 sequence reader — every island, page-set audit

Read-only measurements of every island bundle shipped in the retail install: the terrain header,
the material set and its material-map ids, the height/tint/mesh page sets and the prop grid. No
project source was built or edited and the game was not launched.

Current whole-population reader gate: `SequenceCore --island-audit "<game>" <csv>` with no island
filter — **300 PASS, 1 FINDING** (the `data/sessions/_benchmark/` fixture); see
`docs/anno1800/audit/ALL-ISLAND-TESTS.md` for the gate table.

## Method

Tooling (prebuilt, unmodified):

```
SequenceCore  C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore\x64\Debug\net10.0\SequenceCore.exe
RdaConsole    C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe
game folder   C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
```

1. Island list:

   ```powershell
   & "<RdaConsole>" find "<game folder>" "*.a7m"
   ```

   The listing returned **301** `*.a7m` entries; the file stem was taken from each and **301 unique stems** remained (no duplicates).

2. Per island, the bundle's `rd3d.data` and its page sets were read and the `[B]` block captured
   verbatim. The island is resolved by substring match on the indexed path, so the tint-page line
   of B10 was also checked: in **301/301** runs it named `…/_gamedata/<stem>/tintmaps/…`, i.e.
   every stem resolved to its own bundle and not to a longer sibling (e.g. `moderate_l_07` did not
   resolve to `moderate_l_07_river_01`).

3. For each island, lines `B1`–`B11` of the `[B]` block were parsed into PASS/FAIL plus the exact
   detail text, and aggregated.

## Totals per step

| step | check | PASS | FAIL | total |
|---|---|---:|---:|---:|
| `B1` | rd3d terrain header | 301 | 0 | 301 |
| `B2` | island ambient resolves | 301 | 0 | 301 |
| `B3` | material set resolves | 301 | 0 | 301 |
| `B4` | material set lists resolvable materials | 301 | 0 | 301 |
| `B5` | material textures resolve (.psd -> _N.dds) | 301 | 0 | 301 |
| `B6` | material map ids resolve in the set | 2 | 299 | 301 |
| `B7` | height pages match rd3d flags | 301 | 0 | 301 |
| `B8` | tint pages match rd3d flags | 301 | 0 | 301 |
| `B9` | mesh pages match HasMeshArray | 46 | 255 | 301 |
| `B10` | tint page size matches rd3d | 301 | 0 | 301 |
| `B11` | prop files and instances resolve | 285 | 16 | 301 |

B1, B2, B3, B4, B5, B7, B8 and B10 passed on every one of the 301 islands. Only B6, B9 and B11 have failures.

## Per-step failure table

| step | check | failing islands | distinct detail texts |
|---|---|---:|---:|
| `B6` | material map ids resolve in the set | 299 | 126 |
| `B9` | mesh pages match HasMeshArray | 255 | 125 |
| `B11` | prop files and instances resolve | 16 | 3 |

Failure signatures (which steps fail together):

| failing steps | islands |
|---|---:|
| B6 + B9 | 250 |
| B6 | 33 |
| B6 + B11 | 12 |
| B6 + B9 + B11 | 4 |
| (none — all 11 passed) | 1 |
| B9 | 1 |

## Exact failures

Detail text is quoted from the tool output. No detail line exceeded 300 characters, so nothing below is cut.

### B6 — material map ids resolve in the set: FAIL on 299/301 islands

The set of unknown ids is always a subset of `{22, 27, 28, 29}`, and the declared id list is identical on all 301 islands. Grouping the 299 failures by the exact `unknown [...]` text:

| unknown ids | islands |
|---|---:|
| `[27,28,29]` | 244 |
| `[28,29]` | 29 |
| `[22,27,28,29]` | 24 |
| `[28]` | 2 |

Two islands pass this step: `campaign_moderate_player01_01` and `moderate_3rdparty08_01` (both print `unknown []`).

First 15 failing islands, verbatim detail:

```
benchmark_island: 409,600 B ids (102,400 blocks), 30 id(s) used, unknown [22,27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_atoll_01: 589,824 B ids (147,456 blocks), 29 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_burnt_island_01: 147,456 B ids (36,864 blocks), 28 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_la_isla_01: 409,600 B ids (102,400 blocks), 26 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_prologue: 409,600 B ids (102,400 blocks), 28 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_colony01_prologue_deco: 589,824 B ids (147,456 blocks), 9 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_colony01_prosperity_01: 409,600 B ids (102,400 blocks), 29 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
campaign_moderate_enemy01_01: 409,600 B ids (102,400 blocks), 30 id(s) used, unknown [22,27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
campaign_moderate_pyrphorians01: 147,456 B ids (36,864 blocks), 23 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
colony01_3rdparty04_01: 262,144 B ids (65,536 blocks), 26 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_3rdparty05_01: 65,536 B ids (16,384 blocks), 24 id(s) used, unknown [28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_c_01: 2,359,296 B ids (589,824 blocks), 28 id(s) used, unknown [28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_d_01: 65,536 B ids (16,384 blocks), 22 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
colony01_d_02: 65,536 B ids (16,384 blocks), 22 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: a_test_01_bjoern.xml, south_america_01.xml, terra_01_old.xml
colony01_d_03: 65,536 B ids (16,384 blocks), 20 id(s) used, unknown [27,28,29], declared [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31,32,33,34,35,36,37,38,39,41]  candidates: south_america_01.xml, terra_01_old.xml
```

### B9 — mesh pages match HasMeshArray: FAIL on 255/301 islands

In **255/255** failures the derived `rd3d` page count is strictly smaller than the index count (`index` is a strict superset); no failure has `rd3d > index`, and none has equal counts. One island, `benchmark_island`, derives 0 pages. Derived counts range 0–749, index counts 26–775, per-island `diff` 1–144.

The 46 islands that pass this step:

```
campaign_colony01_prologue, campaign_moderate_pyrphorians01, colony01_3rdparty05_01, colony01_d_07, colony01_dggj_02, colony01_dggj_03, colony02_s_05, colony03_a01_08, colony03_d_01, colony03_d_02, colony03_d_03, colony03_d_04, colony03_d_05, colony03_d_06, colony03_d_07, colony03_d_08, colony03_d_09, colony03_d_10, colony03_d_11, colony03_d_12, colony03_d_13, colony03_d_14, colony03_d_15, colony03_d_16, colony03_d_17, colony03_d_18, moderate_3rdparty02_01, moderate_3rdparty03_01, moderate_3rdparty06_01, moderate_3rdparty08_01, moderate_d_01, moderate_d_02, moderate_d_04, moderate_dst_08, moderate_dst_09, moderate_dst_10, moderate_s_01, moderate_s_04, moderate_s_05, moderate_s_07, moderate_s_09, moderate_s_11, moderate_s_12, scenario02_blocker_01, scenario03_d_07, trader_island_02
```

First 15 failing islands, verbatim detail:

```
benchmark_island: rd3d 0 page(s), index 144 page(s), diff 144 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
campaign_colony01_atoll_01: rd3d 188 page(s), index 199 page(s), diff 11 (+0:10x10,+0:10x11,+0:11x10,+0:11x11)
campaign_colony01_burnt_island_01: rd3d 33 page(s), index 55 page(s), diff 22 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
campaign_colony01_la_isla_01: rd3d 121 page(s), index 144 page(s), diff 23 (+0:0x0,+0:0x1,+0:0x2,+0:0x7)
campaign_colony01_prologue_deco: rd3d 132 page(s), index 199 page(s), diff 67 (+0:0x0,+0:0x1,+0:0x10,+0:0x11)
campaign_colony01_prosperity_01: rd3d 126 page(s), index 144 page(s), diff 18 (+0:0x0,+0:0x1,+0:0x7,+0:0x8)
campaign_moderate_enemy01_01: rd3d 127 page(s), index 144 page(s), diff 17 (+0:0x0,+0:0x6,+0:0x7,+0:0x8)
campaign_moderate_player01_01: rd3d 137 page(s), index 144 page(s), diff 7 (+0:0x7,+0:0x8,+0:0x9,+0:1x8)
colony01_3rdparty04_01: rd3d 61 page(s), index 90 page(s), diff 29 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_c_01: rd3d 746 page(s), index 775 page(s), diff 29 (+0:0x0,+0:0x1,+0:0x9,+0:14x0)
colony01_d_01: rd3d 19 page(s), index 26 page(s), diff 7 (+0:0x0,+0:0x2,+0:0x3,+0:1x3)
colony01_d_02: rd3d 16 page(s), index 26 page(s), diff 10 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_d_03: rd3d 19 page(s), index 26 page(s), diff 7 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
colony01_d_04: rd3d 21 page(s), index 26 page(s), diff 5 (+0:0x0,+0:0x3,+0:2x0,+0:3x0)
colony01_d_05: rd3d 18 page(s), index 26 page(s), diff 8 (+0:0x0,+0:0x1,+0:0x2,+0:0x3)
```

### B11 — prop files and instances resolve: FAIL on 16/301 islands

Two distinct causes: **14** islands declare no prop files at all (the step requires `propFiles.Count > 0`), and **2** islands name prop files that are not in the index.

The 14 empty-prop-grid islands all print the *same* detail text, so it is quoted once:

```
0 prop file(s), 0 missing [], 0 instance(s), 0 out of range
```

Islands with that detail:

```
colony01_dggj_03, colony01_dggj_05, colony01_dggj_07, colony03_d_02, colony03_d_04, colony03_d_06, colony03_d_07, colony03_d_09, colony03_d_10, colony03_d_11, colony03_d_12, colony03_d_14, colony03_d_15, scenario02_blocker_01
```

The 2 islands with missing prop files, verbatim detail:

```
colony01_m_06: 87 prop file(s), 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], 17,767 instance(s), 0 out of range
colony01_m_06_river_01: 90 prop file(s), 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], 17,915 instance(s), 0 out of range
```



---

## How the shipped data explains B6, B9 and B11

- **B6**: the island document names its set in `rd3d Terrain/MaterialSetFileName` (`moderate_c_01 -> terra_01_st.xml`, `colony01_c_01 -> south_america_01.xml`); 98 of the 301 islands carry no such field and fall back to the profile default `terra_01.xml` (`src/IslandEditor.Sequence/SequenceVerification.cs:90`). The map stores 5-bit refs, so refs above the set size (e.g. 30/31 in a 29-material set) are empty slots, not unknown ids.
- **B9**: all 255 failures were strict subsets - shipped pages include empty slots. The rule is `expected subset of actual`.
- **B11**: the 14 empty grids are valid islands; the 2 islands with `rock_coast_0{1,2,3}.prp` resolve to the shipped `.brp` twins.

Current reader state for the same population: `SequenceCore --island-audit` reports 300 PASS and one
FINDING (the benchmark fixture, which omits `Terrain/MinMeshLevel` and
`Terrain/Levels/None/HasMeshArray`) — `docs/anno1800/audit/ALL-ISLAND-TESTS.md`.
