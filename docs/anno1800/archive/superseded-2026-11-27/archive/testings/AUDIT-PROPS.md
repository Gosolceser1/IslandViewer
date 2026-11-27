# Island props audit — every prop the shipped islands place

Short version: **301 island `.a7m` files, 15,927 prop-file entries, 2,181,668 instances, 0
out-of-range instance indices, 3 unresolvable prop paths (all on two New World variants of the
same island).** The 3 dead paths are `.prp` files whose `.brp` sibling still ships.

Everything below is a measurement. The game was not run. No source was edited and nothing was
built; the two existing debug binaries were used as-is:

```
C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore\x64\Debug\net10.0\SequenceCore.exe
C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe
game: C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
```

## 1. What the prop grid actually holds

The `<island>.a7m|rd3d.data` document carries two attribute arrays, read by
`src/IslandEditor.Sequence/IslandSceneLoader.cs` (`ReadPropGrid`):

| Attribute | Read as | Used for |
|---|---|---|
| `PropGrid/FileNames/None` | UTF-16 path strings, `\` → `/` | the prop file list |
| `PropGrid/Instances/None/Index` | int32 little-endian | instance → prop-file index |

The check passes only when the list is non-empty, every name resolves in `file.db`, and every
instance index is `0 <= index < count`. That third clause is the "objects fully read" test: an
index past the end would mean the reader lost part of the file list.

## 2. Island inventory

```
RdaConsole find "<game>" "*.a7m"
```

301 lines, 301 distinct stems, 301 distinct paths — no duplicates to dedupe.

| Region | Folder | Islands |
|---|---|---:|
| Old World | `data/sessions/islands/pool/moderate/` + `data/dlc01/.../pool/moderate_*` | 95 |
| New World | `data/sessions/islands/pool/colony01/` + `data/dlc12/.../colony01_*` + `data/eoy21/.../colony01_dggj_*` | 77 |
| Enbesa | `data/dlc06/sessions/islands/pool/colony02_*` | 27 |
| Arctic | `data/dlc03/sessions/islands/pool/colony03_*` | 33 |
| scenario02 | `data/dlc11/scenario02/sessions/islands/pool/` | 14 |
| scenario03 | `data/dlc11/scenario03/sessions/islands/pool/` | 37 |
| campaign | `data/sessions/islands/campaign/` | 9 |
| hub / trader / community / benchmark / eoy21 | misc pools | 3 / 2 / 2 / 1 / 1 |

**There is no `south_america*` island stem.** `south_america` is the New World's *region name*,
not an island name — `colony01_m_05` reports ambient `south_america_caribic_01`, and B6 lists
`south_america_01.xml` among the material-set candidates. The New World (`colony01*`) is the
`south_america` region, and it is covered both in the full sweep and as one of the three deep
checks.

## 3. Full sweep — 301 islands

Each island's prop grid was read and its counts recorded.

| Metric | Value |
|---|---:|
| Islands read | 301 |
| Prop-file entries | 15,927 |
| Instances | 2,181,668 |
| Islands with a missing prop | 2 |
| Islands with an out-of-range instance index | **0** |
| Islands with an empty prop grid | 14 |
| Islands whose grid resolves completely | 285 |
| Islands whose grid has an empty or dead slot | 16 |

Per-region:

| Region | Islands | Prop files | Instances | Missing | Out of range | Empty grid |
|---|---:|---:|---:|---:|---:|---:|
| Old World (moderate) | 95 | 5,690 | 841,425 | 0 | 0 | 0 |
| New World (colony01) | 77 | 4,936 | 976,842 | **2** | 0 | 3 |
| Enbesa (colony02) | 27 | 1,112 | 26,777 | 0 | 0 | 0 |
| Arctic (colony03) | 33 | 628 | 17,725 | 0 | 0 | 10 |
| scenario02 | 14 | 407 | 15,455 | 0 | 0 | 1 |
| scenario03 | 37 | 1,583 | 106,450 | 0 | 0 | 0 |
| campaign | 9 | 715 | 113,917 | 0 | 0 | 0 |
| hub | 3 | 215 | 3,141 | 0 | 0 | 0 |
| trader | 2 | 163 | 1,616 | 0 | 0 | 0 |
| community | 2 | 173 | 38,751 | 0 | 0 | 0 |
| benchmark | 1 | 79 | 13,547 | 0 | 0 | 0 |
| eoy21 event (`ggj_l_01`) | 1 | 226 | 26,022 | 0 | 0 | 0 |
| **total** | **301** | **15,927** | **2,181,668** | **2** | **0** | **14** |

Range: 0–226 prop files per island (median 55), 0–161,484 instances per island
(`colony01_c_01`, 119 files, 161,484 instances).

## 4. Every island whose prop grid is empty or dead

16 islands have a grid that does not resolve completely. They split into two groups that mean very
different things.

### 4a. Empty prop grid — 14 islands (an empty island, not a read failure)

An island that places no props at all ships an empty grid. The arrays are genuinely empty:
`--doc-tree` shows the nodes exist with no attributes.

```
PropGrid
PropGrid/FileNames
PropGrid/Instances
```

`colony03_d_02` and `colony01_dggj_03` both answer `0 attribute(s) at 'PropGrid/FileNames/None'`
and `0 attribute(s) at 'PropGrid/Instances/None/Index'`. Neighbour `colony03_d_05` answers
`1 attribute(s)` for both, so the reader is not silently dropping a non-empty array.

Counted as resolved, the whole-game result is **299 clean / 2 failing**; the 285 / 16 split above
is only because the original check also required `count > 0`.

- `colony03_d_02` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_04` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_06` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_07` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_09` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_10` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_11` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_12` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_14` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony03_d_15` — Arctic (colony03)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony01_dggj_03` — New World (colony01)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony01_dggj_05` — New World (colony01)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `colony01_dggj_07` — New World (colony01)

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

- `scenario02_blocker_01` — scenario02

  ```
  prop files 0, missing [], instances 0, out of range 0
  ```

### 4b. Three tombstoned `.prp` files — 2 islands (a real content gap)

`colony01_m_06` and its river variant are the only islands in the game that reference prop paths
that do not exist:

- `colony01_m_06` — New World (colony01)

  ```
  prop files 87, 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], instances 17,767, out of range 0
  ```

- `colony01_m_06_river_01` — New World (colony01)

  ```
  prop files 90, 3 missing [data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp, data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp], instances 17,915, out of range 0
  ```

Asked for those three paths directly:

```
RdaConsole gameindex "<game>" "data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp"
data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: NOT FOUND
data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp: NOT FOUND
data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp: NOT FOUND
```

Those are tombstones, not a reader miss. The same folder still ships the `.brp` twins and the
full texture sets:

```
     1,372 | data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.brp
     1,165 | data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.brp
     3,994 | data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.brp
 5,592,580 | data/graphics/props/terrain_props/rocks/rocks_coast/maps/rock_coast_01_lg_diff_0.dds
```

(30 `.dds` files in `rocks_coast/maps/` — 5 mip levels × diff/norm × `_01`/`_02`/`_03`.)

`find "*rock_coast*"` returns **no `.prp` in that folder at all** — the shipped build replaced
them with `.brp`, and these two islands were not updated.

Impact, measured from the instance arrays (index → `FileNames` slot):

| Island | Prop files | Instances | Dead indices | Instances on dead props |
|---|---:|---:|---|---:|
| `colony01_m_06` | 87 | 17,767 | 1, 2, 3 | 20 |
| `colony01_m_06_river_01` | 90 | 17,915 | 1, 2, 3 | 20 |

So 40 of 2,181,668 instances (0.002 %) point at content that is not in the build. Every other
instance index in the game is inside `[0, count)`.

## 5. Deep check — three islands, three regions

Picked to cover three of the four shipped region families: Old World, New World
(`south_america`), Arctic. (Enbesa/`colony02` is covered by the full sweep but not by this deep
check.)

| Island | Region | a7m | FileNames | Instances | index min…max | distinct | out of range |
|---|---|---|---:|---:|---|---:|---:|
| `moderate_3rdparty06_01` | Old World | `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` | 99 | 1,848 | 0…98 | 99 | 0 |
| `colony01_m_05` | New World | `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7m` | 87 | 15,866 | 0…86 | 87 | 0 |
| `colony03_a01_01` | Arctic | `data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m` | 42 | 1,975 | 0…41 | 42 | 0 |

Every `FileNames` slot is referenced by at least one instance (`distinct == count`) and the
maximum index is exactly `count - 1` — the reader is seeing the whole array, not a prefix.

`rd3d.data` was extracted per island, then read back:

```
RdaConsole gameindex "<game>" "<a7m>|rd3d.data" --out=<island>.rd3d
SequenceCore --doc-attrs <island>.rd3d "PropGrid/FileNames/None"
SequenceCore --doc-attrs <island>.rd3d "PropGrid/Instances/None/Index"
```

Verbatim tails:

```
=== moderate_3rdparty06_01
99 attribute(s) at 'PropGrid/FileNames/None'
1848 attribute(s) at 'PropGrid/Instances/None/Index'
=== colony01_m_05
87 attribute(s) at 'PropGrid/FileNames/None'
15866 attribute(s) at 'PropGrid/Instances/None/Index'
=== colony03_a01_01
42 attribute(s) at 'PropGrid/FileNames/None'
1975 attribute(s) at 'PropGrid/Instances/None/Index'
```

### 5a. Extensions — `.cfg` / `.ifo` / `.prp` / `.bfg`

`--doc-attrs` truncates the text column to 48 characters, so each of the 99/87/42 attributes was
dumped whole with `--doc-save <rd3d> "PropGrid/FileNames/None" <out> <i>` and decoded as UTF-16.
Full names, counted:

| Island | `.prp` | `.brp` | `.cfg` | `.ifo` | `.bfg` | total |
|---|---:|---:|---:|---:|---:|---:|
| `moderate_3rdparty06_01` | 98 | 1 | 0 | 0 | 0 | 99 |
| `colony01_m_05` | 87 | 0 | 0 | 0 | 0 | 87 |
| `colony03_a01_01` | 42 | 0 | 0 | 0 | 0 | 42 |
| **total** | **227** | **1** | **0** | **0** | **0** | **228** |

**No `.cfg`, `.ifo` or `.bfg` appears in any prop grid.** The prop grid only ever names `.prp`
and, once in the whole sample, `.brp`.

### 5b. Resolution

Every distinct path was resolved with `RdaConsole gameindex`:

| Island | distinct paths | resolve | `NOT FOUND` |
|---|---:|---:|---:|
| `moderate_3rdparty06_01` | 99 | 99 | 0 |
| `colony01_m_05` | 87 | 87 | 0 |
| `colony03_a01_01` | 42 | 42 | 0 |

Sample resolved entries (the reader is returning real content, not a zero-length stub):

```
data/graphics/props/vehicles/high_wheeler.prp
  archive=8 offset=11,592,468,498 stored=865 size=865 flags=None resident=-1 sha256=03818c65f93b3d89
  head=<Prop><Type>SimplePBR</>..<VertexFormat>P4h_N4b_

data/graphics/props/terrain_props/vegetation/trees/moderate/tree_moderate_06_var1.brp
  archive=22 offset=592,496,752 stored=3,680 size=3,680 flags=None resident=-1 sha256=cc0dcc9e5e3f1b47
  head=..........................................;>.6.>
```

`.prp` opens with a `<Prop>` text header; `.brp` opens with binary. Per
`docs/anno1800/engine/ENGINE-FILE-RULES.md`, the object model (`<part>.prp` / `.rdm` / `.bfg` / `.ifo` named by a
`.cfg`) is a separate resolution path and is not exercised by `PropGrid`.

## 6. Whole-game cross-check — 653 distinct prop paths

All 301 `rd3d.data` documents were extracted and their `PropGrid/FileNames` arrays read at byte
level (UTF-16LE `data/…` strings terminated at a known prop extension). The method was validated
against the `--doc-save` ground truth on the three deep-check islands: **228 / 228 paths, 0
differences.** Applied to all 301 documents it reproduces the recorded prop counts on **every
single island** (301 / 301, 0 mismatches), which is what makes the extension totals below
trustworthy.

| | Distinct paths | Referenced entries |
|---|---:|---:|
| `.prp` | 652 | 15,849 |
| `.brp` | 1 | 78 |
| `.cfg` | 0 | 0 |
| `.ifo` | 0 | 0 |
| `.bfg` | 0 | 0 |
| **total** | **653** | **15,927** |

Resolving all 653 distinct paths in four `gameindex` batches:

```
batch 0   : 0 not found
batch 200 : 0 not found
batch 400 : 3 not found
batch 600 : 0 not found
total NOT FOUND: 3
```

The 3 are the `rocks_coast` `.prp` trio. **650 of 653 distinct prop files the game references
exist; 15,924 of 15,927 entries resolve.**

## 7. What this proves, and what it does not

Proven:

- Every one of the 301 shipped island `.a7m` files has a readable `PropGrid/FileNames` array and
  a matching `PropGrid/Instances` array.
- 0 instance indices fall outside the prop list on any island, so no island's object placement
  was read from a truncated file list.
- 15,927 prop entries reference 653 distinct files; all but 3 exist.
- Prop grids name only `.prp` (and one `.brp`). `.cfg` / `.ifo` / `.bfg` never appear there.

Not covered:

- The `.cfg` → `<part>.prp/.rdm/.bfg/.ifo` object-model resolution is a separate path and is not
  measured here.
- `PropGrid` is the terrain prop layer. Objects placed by the asset/session layer
  (`gamedata.data`) are outside it.
- Fourteen islands were flagged only because their prop grid is empty; that is a checker
  precondition, not evidence of an unread file.

## 8. Appendix — all 301 islands

`files` / `instances` are the measured `PropGrid` counts per island.

| # | island | region | prop files | instances |
|---:|---|---|---:|---:|
| 1 | `benchmark_island` | benchmark | 79 | 13,547 |
| 2 | `campaign_colony01_atoll_01` | campaign | 73 | 7,563 |
| 3 | `campaign_colony01_burnt_island_01` | campaign | 73 | 1,727 |
| 4 | `campaign_colony01_la_isla_01` | campaign | 87 | 15,946 |
| 5 | `campaign_colony01_prologue` | campaign | 134 | 25,961 |
| 6 | `campaign_colony01_prologue_deco` | campaign | 15 | 13,592 |
| 7 | `campaign_colony01_prosperity_01` | campaign | 110 | 12,990 |
| 8 | `campaign_moderate_enemy01_01` | campaign | 83 | 16,905 |
| 9 | `campaign_moderate_player01_01` | campaign | 94 | 17,954 |
| 10 | `campaign_moderate_pyrphorians01` | campaign | 46 | 1,279 |
| 11 | `colony01_3rdparty04_01` | New World (colony01) | 125 | 5,712 |
| 12 | `colony01_3rdparty05_01` | New World (colony01) | 101 | 3,986 |
| 13 | `colony01_c_01` | New World (colony01) | 119 | 161,484 |
| 14 | `colony01_d_01` | New World (colony01) | 37 | 996 |
| 15 | `colony01_d_02` | New World (colony01) | 33 | 846 |
| 16 | `colony01_d_03` | New World (colony01) | 20 | 702 |
| 17 | `colony01_d_04` | New World (colony01) | 40 | 635 |
| 18 | `colony01_d_05` | New World (colony01) | 28 | 979 |
| 19 | `colony01_d_06` | New World (colony01) | 11 | 237 |
| 20 | `colony01_d_07` | New World (colony01) | 21 | 254 |
| 21 | `colony01_d_08` | New World (colony01) | 4 | 111 |
| 22 | `colony01_d_09` | New World (colony01) | 23 | 156 |
| 23 | `colony01_d_10` | New World (colony01) | 23 | 371 |
| 24 | `colony01_d_11` | New World (colony01) | 13 | 260 |
| 25 | `colony01_d_12` | New World (colony01) | 35 | 767 |
| 26 | `colony01_d_13` | New World (colony01) | 30 | 499 |
| 27 | `colony01_d_14` | New World (colony01) | 27 | 263 |
| 28 | `colony01_d_15` | New World (colony01) | 27 | 365 |
| 29 | `colony01_d_16` | New World (colony01) | 13 | 114 |
| 30 | `colony01_d_17` | New World (colony01) | 12 | 49 |
| 31 | `colony01_d_18` | New World (colony01) | 24 | 157 |
| 32 | `colony01_d_19` | New World (colony01) | 32 | 328 |
| 33 | `colony01_d_20` | New World (colony01) | 22 | 152 |
| 34 | `colony01_dggj_01` | New World (colony01) | 28 | 979 |
| 35 | `colony01_dggj_02` | New World (colony01) | 4 | 23 |
| 36 | `colony01_dggj_03` | New World (colony01) | 0 | 0 |
| 37 | `colony01_dggj_04` | New World (colony01) | 55 | 670 |
| 38 | `colony01_dggj_05` | New World (colony01) | 0 | 0 |
| 39 | `colony01_dggj_06` | New World (colony01) | 23 | 156 |
| 40 | `colony01_dggj_07` | New World (colony01) | 0 | 0 |
| 41 | `colony01_dggj_08` | New World (colony01) | 33 | 846 |
| 42 | `colony01_dggj_09` | New World (colony01) | 2 | 24 |
| 43 | `colony01_dggj_10` | New World (colony01) | 35 | 773 |
| 44 | `colony01_dggj_11` | New World (colony01) | 6 | 7 |
| 45 | `colony01_l_01` | New World (colony01) | 89 | 29,713 |
| 46 | `colony01_l_01_river_01` | New World (colony01) | 91 | 29,951 |
| 47 | `colony01_l_02` | New World (colony01) | 85 | 32,424 |
| 48 | `colony01_l_02_river_01` | New World (colony01) | 87 | 33,683 |
| 49 | `colony01_l_03` | New World (colony01) | 93 | 24,204 |
| 50 | `colony01_l_03_river_01` | New World (colony01) | 93 | 24,789 |
| 51 | `colony01_l_04` | New World (colony01) | 125 | 37,871 |
| 52 | `colony01_l_04_river_01` | New World (colony01) | 126 | 38,218 |
| 53 | `colony01_l_05` | New World (colony01) | 86 | 20,694 |
| 54 | `colony01_l_05_river_01` | New World (colony01) | 91 | 20,220 |
| 55 | `colony01_l_06` | New World (colony01) | 101 | 28,366 |
| 56 | `colony01_l_06_river_01` | New World (colony01) | 99 | 27,958 |
| 57 | `colony01_l_07` | New World (colony01) | 98 | 20,485 |
| 58 | `colony01_l_07_river_01` | New World (colony01) | 98 | 20,098 |
| 59 | `colony01_l_08` | New World (colony01) | 94 | 24,032 |
| 60 | `colony01_l_08_river_01` | New World (colony01) | 95 | 24,136 |
| 61 | `colony01_m_01` | New World (colony01) | 81 | 12,296 |
| 62 | `colony01_m_01_river_01` | New World (colony01) | 82 | 12,573 |
| 63 | `colony01_m_02` | New World (colony01) | 91 | 13,586 |
| 64 | `colony01_m_02_river_01` | New World (colony01) | 92 | 13,227 |
| 65 | `colony01_m_03` | New World (colony01) | 86 | 21,742 |
| 66 | `colony01_m_03_river_01` | New World (colony01) | 90 | 21,207 |
| 67 | `colony01_m_04` | New World (colony01) | 98 | 22,002 |
| 68 | `colony01_m_04_river_01` | New World (colony01) | 99 | 22,650 |
| 69 | `colony01_m_05` | New World (colony01) | 87 | 15,866 |
| 70 | `colony01_m_05_river_01` | New World (colony01) | 88 | 16,039 |
| 71 | `colony01_m_06` | New World (colony01) | 87 | 17,767 |
| 72 | `colony01_m_06_river_01` | New World (colony01) | 90 | 17,915 |
| 73 | `colony01_m_07` | New World (colony01) | 102 | 14,571 |
| 74 | `colony01_m_07_river_01` | New World (colony01) | 105 | 15,105 |
| 75 | `colony01_m_08` | New World (colony01) | 100 | 16,162 |
| 76 | `colony01_m_08_river_01` | New World (colony01) | 95 | 15,914 |
| 77 | `colony01_m_09` | New World (colony01) | 124 | 12,406 |
| 78 | `colony01_m_09_river_01` | New World (colony01) | 96 | 12,118 |
| 79 | `colony01_m_10` | New World (colony01) | 98 | 14,652 |
| 80 | `colony01_m_10_river_01` | New World (colony01) | 98 | 14,164 |
| 81 | `colony01_s_01` | New World (colony01) | 58 | 3,284 |
| 82 | `colony01_s_02` | New World (colony01) | 69 | 4,446 |
| 83 | `colony01_s_03` | New World (colony01) | 61 | 3,658 |
| 84 | `colony01_s_04` | New World (colony01) | 55 | 7,705 |
| 85 | `colony01_s_05` | New World (colony01) | 85 | 4,845 |
| 86 | `colony01_s_06` | New World (colony01) | 85 | 7,825 |
| 87 | `colony01_s_07` | New World (colony01) | 77 | 3,374 |
| 88 | `colony02_3rdparty10_01` | Enbesa (colony02) | 65 | 2,764 |
| 89 | `colony02_d_01` | Enbesa (colony02) | 19 | 129 |
| 90 | `colony02_d_02` | Enbesa (colony02) | 21 | 136 |
| 91 | `colony02_d_03` | Enbesa (colony02) | 26 | 162 |
| 92 | `colony02_d_04` | Enbesa (colony02) | 20 | 184 |
| 93 | `colony02_d_05` | Enbesa (colony02) | 25 | 107 |
| 94 | `colony02_d_06` | Enbesa (colony02) | 27 | 259 |
| 95 | `colony02_d_07` | Enbesa (colony02) | 16 | 97 |
| 96 | `colony02_d_08` | Enbesa (colony02) | 25 | 237 |
| 97 | `colony02_d_09` | Enbesa (colony02) | 28 | 200 |
| 98 | `colony02_d_10` | Enbesa (colony02) | 27 | 233 |
| 99 | `colony02_l_01` | Enbesa (colony02) | 55 | 2,644 |
| 100 | `colony02_l_03` | Enbesa (colony02) | 55 | 2,636 |
| 101 | `colony02_l_05` | Enbesa (colony02) | 37 | 1,479 |
| 102 | `colony02_l_06` | Enbesa (colony02) | 48 | 1,018 |
| 103 | `colony02_m_02` | Enbesa (colony02) | 55 | 3,306 |
| 104 | `colony02_m_04` | Enbesa (colony02) | 44 | 1,804 |
| 105 | `colony02_m_05` | Enbesa (colony02) | 55 | 1,362 |
| 106 | `colony02_m_09` | Enbesa (colony02) | 41 | 875 |
| 107 | `colony02_s_01` | Enbesa (colony02) | 43 | 725 |
| 108 | `colony02_s_02` | Enbesa (colony02) | 33 | 1,187 |
| 109 | `colony02_s_03` | Enbesa (colony02) | 36 | 710 |
| 110 | `colony02_s_05` | Enbesa (colony02) | 38 | 1,388 |
| 111 | `colony02_settlement_01` | Enbesa (colony02) | 46 | 598 |
| 112 | `colony02_storyisland_01` | Enbesa (colony02) | 80 | 659 |
| 113 | `colony02_storyisland_02` | Enbesa (colony02) | 122 | 1,811 |
| 114 | `colony02_storyisland_03` | Enbesa (colony02) | 25 | 67 |
| 115 | `colony03_3rdparty09_01` | Arctic (colony03) | 62 | 191 |
| 116 | `colony03_a01_01` | Arctic (colony03) | 42 | 1,975 |
| 117 | `colony03_a01_02` | Arctic (colony03) | 59 | 2,807 |
| 118 | `colony03_a01_02_mp` | Arctic (colony03) | 59 | 2,807 |
| 119 | `colony03_a01_03` | Arctic (colony03) | 44 | 2,390 |
| 120 | `colony03_a01_04` | Arctic (colony03) | 51 | 2,850 |
| 121 | `colony03_a01_05` | Arctic (colony03) | 41 | 822 |
| 122 | `colony03_a01_06` | Arctic (colony03) | 45 | 569 |
| 123 | `colony03_a01_07` | Arctic (colony03) | 37 | 626 |
| 124 | `colony03_a01_08` | Arctic (colony03) | 31 | 1,657 |
| 125 | `colony03_a02_01` | Arctic (colony03) | 13 | 181 |
| 126 | `colony03_a02_02` | Arctic (colony03) | 12 | 227 |
| 127 | `colony03_a02_03` | Arctic (colony03) | 12 | 170 |
| 128 | `colony03_a02_04` | Arctic (colony03) | 11 | 56 |
| 129 | `colony03_a03_01` | Arctic (colony03) | 33 | 239 |
| 130 | `colony03_d_01` | Arctic (colony03) | 3 | 5 |
| 131 | `colony03_d_02` | Arctic (colony03) | 0 | 0 |
| 132 | `colony03_d_03` | Arctic (colony03) | 3 | 6 |
| 133 | `colony03_d_04` | Arctic (colony03) | 0 | 0 |
| 134 | `colony03_d_05` | Arctic (colony03) | 1 | 1 |
| 135 | `colony03_d_06` | Arctic (colony03) | 0 | 0 |
| 136 | `colony03_d_07` | Arctic (colony03) | 0 | 0 |
| 137 | `colony03_d_08` | Arctic (colony03) | 4 | 6 |
| 138 | `colony03_d_09` | Arctic (colony03) | 0 | 0 |
| 139 | `colony03_d_10` | Arctic (colony03) | 0 | 0 |
| 140 | `colony03_d_11` | Arctic (colony03) | 0 | 0 |
| 141 | `colony03_d_12` | Arctic (colony03) | 0 | 0 |
| 142 | `colony03_d_13` | Arctic (colony03) | 3 | 3 |
| 143 | `colony03_d_14` | Arctic (colony03) | 0 | 0 |
| 144 | `colony03_d_15` | Arctic (colony03) | 0 | 0 |
| 145 | `colony03_d_16` | Arctic (colony03) | 4 | 6 |
| 146 | `colony03_d_17` | Arctic (colony03) | 3 | 10 |
| 147 | `colony03_d_18` | Arctic (colony03) | 55 | 121 |
| 148 | `community_island` | community | 89 | 19,727 |
| 149 | `community_island_river_01` | community | 84 | 19,024 |
| 150 | `ggj_l_01` | eoy21 event | 226 | 26,022 |
| 151 | `hub_island_01` | hub | 80 | 1,548 |
| 152 | `hub_island_02` | hub | 62 | 596 |
| 153 | `hub_island_03` | hub | 73 | 997 |
| 154 | `moderate_3rdparty02_01` | Old World (moderate) | 96 | 2,242 |
| 155 | `moderate_3rdparty03_01` | Old World (moderate) | 115 | 3,991 |
| 156 | `moderate_3rdparty06_01` | Old World (moderate) | 99 | 1,848 |
| 157 | `moderate_3rdparty07_01` | Old World (moderate) | 48 | 522 |
| 158 | `moderate_3rdparty08_01` | Old World (moderate) | 115 | 1,471 |
| 159 | `moderate_battlesite_01` | Old World (moderate) | 66 | 962 |
| 160 | `moderate_battlesite_02` | Old World (moderate) | 47 | 907 |
| 161 | `moderate_battlesite_03` | Old World (moderate) | 66 | 1,532 |
| 162 | `moderate_c_01` | Old World (moderate) | 115 | 62,306 |
| 163 | `moderate_d_01` | Old World (moderate) | 23 | 210 |
| 164 | `moderate_d_02` | Old World (moderate) | 23 | 216 |
| 165 | `moderate_d_03` | Old World (moderate) | 35 | 430 |
| 166 | `moderate_d_04` | Old World (moderate) | 28 | 202 |
| 167 | `moderate_d_05` | Old World (moderate) | 28 | 206 |
| 168 | `moderate_d_06` | Old World (moderate) | 33 | 297 |
| 169 | `moderate_d_07` | Old World (moderate) | 22 | 129 |
| 170 | `moderate_d_08` | Old World (moderate) | 26 | 210 |
| 171 | `moderate_d_09` | Old World (moderate) | 31 | 488 |
| 172 | `moderate_d_10` | Old World (moderate) | 19 | 200 |
| 173 | `moderate_d_11` | Old World (moderate) | 49 | 432 |
| 174 | `moderate_d_12` | Old World (moderate) | 17 | 82 |
| 175 | `moderate_d_13` | Old World (moderate) | 34 | 200 |
| 176 | `moderate_d_14` | Old World (moderate) | 20 | 154 |
| 177 | `moderate_d_15` | Old World (moderate) | 23 | 192 |
| 178 | `moderate_dst_01` | Old World (moderate) | 6 | 235 |
| 179 | `moderate_dst_02` | Old World (moderate) | 8 | 140 |
| 180 | `moderate_dst_03` | Old World (moderate) | 9 | 154 |
| 181 | `moderate_dst_04` | Old World (moderate) | 7 | 245 |
| 182 | `moderate_dst_05` | Old World (moderate) | 20 | 423 |
| 183 | `moderate_dst_06` | Old World (moderate) | 18 | 259 |
| 184 | `moderate_dst_07` | Old World (moderate) | 9 | 240 |
| 185 | `moderate_dst_08` | Old World (moderate) | 17 | 201 |
| 186 | `moderate_dst_09` | Old World (moderate) | 43 | 380 |
| 187 | `moderate_dst_10` | Old World (moderate) | 23 | 361 |
| 188 | `moderate_dst_11` | Old World (moderate) | 16 | 71 |
| 189 | `moderate_encounter_01` | Old World (moderate) | 58 | 1,702 |
| 190 | `moderate_l_01` | Old World (moderate) | 71 | 17,213 |
| 191 | `moderate_l_01_river_01` | Old World (moderate) | 76 | 16,851 |
| 192 | `moderate_l_02` | Old World (moderate) | 92 | 18,487 |
| 193 | `moderate_l_02_river_01` | Old World (moderate) | 91 | 17,737 |
| 194 | `moderate_l_03` | Old World (moderate) | 66 | 14,798 |
| 195 | `moderate_l_03_river_01` | Old World (moderate) | 72 | 14,228 |
| 196 | `moderate_l_04` | Old World (moderate) | 58 | 17,353 |
| 197 | `moderate_l_04_river_01` | Old World (moderate) | 66 | 17,294 |
| 198 | `moderate_l_05` | Old World (moderate) | 79 | 21,553 |
| 199 | `moderate_l_05_river_01` | Old World (moderate) | 81 | 21,448 |
| 200 | `moderate_l_06` | Old World (moderate) | 64 | 18,193 |
| 201 | `moderate_l_06_river_01` | Old World (moderate) | 67 | 17,980 |
| 202 | `moderate_l_07` | Old World (moderate) | 82 | 21,614 |
| 203 | `moderate_l_07_river_01` | Old World (moderate) | 82 | 20,950 |
| 204 | `moderate_l_08` | Old World (moderate) | 68 | 21,945 |
| 205 | `moderate_l_08_river_01` | Old World (moderate) | 70 | 21,318 |
| 206 | `moderate_l_09` | Old World (moderate) | 70 | 17,407 |
| 207 | `moderate_l_09_river_01` | Old World (moderate) | 70 | 16,661 |
| 208 | `moderate_l_10` | Old World (moderate) | 73 | 21,626 |
| 209 | `moderate_l_10_river_01` | Old World (moderate) | 76 | 19,995 |
| 210 | `moderate_l_11` | Old World (moderate) | 89 | 22,525 |
| 211 | `moderate_l_11_river_01` | Old World (moderate) | 91 | 21,508 |
| 212 | `moderate_l_12` | Old World (moderate) | 82 | 17,605 |
| 213 | `moderate_l_12_river_01` | Old World (moderate) | 83 | 17,514 |
| 214 | `moderate_l_13` | Old World (moderate) | 68 | 17,112 |
| 215 | `moderate_l_13_river_01` | Old World (moderate) | 76 | 16,660 |
| 216 | `moderate_l_14` | Old World (moderate) | 72 | 17,400 |
| 217 | `moderate_l_14_river_01` | Old World (moderate) | 81 | 16,668 |
| 218 | `moderate_m_01` | Old World (moderate) | 80 | 11,692 |
| 219 | `moderate_m_01_river_01` | Old World (moderate) | 74 | 11,434 |
| 220 | `moderate_m_02` | Old World (moderate) | 62 | 9,092 |
| 221 | `moderate_m_02_river_01` | Old World (moderate) | 67 | 9,165 |
| 222 | `moderate_m_03` | Old World (moderate) | 68 | 10,885 |
| 223 | `moderate_m_03_river_01` | Old World (moderate) | 70 | 10,675 |
| 224 | `moderate_m_04` | Old World (moderate) | 74 | 11,637 |
| 225 | `moderate_m_04_river_01` | Old World (moderate) | 73 | 11,447 |
| 226 | `moderate_m_05` | Old World (moderate) | 68 | 12,349 |
| 227 | `moderate_m_05_river_01` | Old World (moderate) | 73 | 12,336 |
| 228 | `moderate_m_06` | Old World (moderate) | 67 | 13,147 |
| 229 | `moderate_m_06_river_01` | Old World (moderate) | 69 | 12,801 |
| 230 | `moderate_m_07` | Old World (moderate) | 78 | 11,294 |
| 231 | `moderate_m_07_river_01` | Old World (moderate) | 83 | 10,816 |
| 232 | `moderate_m_08` | Old World (moderate) | 81 | 11,308 |
| 233 | `moderate_m_08_river_01` | Old World (moderate) | 76 | 11,156 |
| 234 | `moderate_m_09` | Old World (moderate) | 95 | 11,145 |
| 235 | `moderate_m_09_river_01` | Old World (moderate) | 74 | 10,773 |
| 236 | `moderate_s_01` | Old World (moderate) | 62 | 2,692 |
| 237 | `moderate_s_02` | Old World (moderate) | 65 | 3,181 |
| 238 | `moderate_s_03` | Old World (moderate) | 67 | 3,969 |
| 239 | `moderate_s_04` | Old World (moderate) | 67 | 2,627 |
| 240 | `moderate_s_05` | Old World (moderate) | 56 | 1,618 |
| 241 | `moderate_s_06` | Old World (moderate) | 73 | 3,022 |
| 242 | `moderate_s_07` | Old World (moderate) | 64 | 2,365 |
| 243 | `moderate_s_08` | Old World (moderate) | 60 | 1,279 |
| 244 | `moderate_s_09` | Old World (moderate) | 71 | 2,262 |
| 245 | `moderate_s_10` | Old World (moderate) | 58 | 3,784 |
| 246 | `moderate_s_11` | Old World (moderate) | 66 | 2,749 |
| 247 | `moderate_s_12` | Old World (moderate) | 59 | 1,645 |
| 248 | `moderate_strandedsailor_01` | Old World (moderate) | 62 | 1,597 |
| 249 | `scenario02_blocker_01` | scenario02 | 0 | 0 |
| 250 | `scenario02_d_01` | scenario02 | 19 | 129 |
| 251 | `scenario02_d_02` | scenario02 | 21 | 145 |
| 252 | `scenario02_d_03` | scenario02 | 23 | 159 |
| 253 | `scenario02_d_05` | scenario02 | 25 | 103 |
| 254 | `scenario02_d_06` | scenario02 | 26 | 258 |
| 255 | `scenario02_d_07` | scenario02 | 16 | 95 |
| 256 | `scenario02_d_08` | scenario02 | 25 | 269 |
| 257 | `scenario02_d_09` | scenario02 | 26 | 238 |
| 258 | `scenario02_d_10` | scenario02 | 28 | 239 |
| 259 | `scenario02_d_11` | scenario02 | 27 | 169 |
| 260 | `scenario02_l_01` | scenario02 | 79 | 8,528 |
| 261 | `scenario02_s_01` | scenario02 | 45 | 2,796 |
| 262 | `scenario02_s_02` | scenario02 | 47 | 2,327 |
| 263 | `scenario03_3rdparty04_01` | scenario03 | 125 | 5,649 |
| 264 | `scenario03_d_01` | scenario03 | 37 | 996 |
| 265 | `scenario03_d_01_aa` | scenario03 | 37 | 976 |
| 266 | `scenario03_d_02` | scenario03 | 33 | 846 |
| 267 | `scenario03_d_02_aa` | scenario03 | 36 | 835 |
| 268 | `scenario03_d_03` | scenario03 | 20 | 702 |
| 269 | `scenario03_d_04` | scenario03 | 40 | 635 |
| 270 | `scenario03_d_04_aa` | scenario03 | 44 | 617 |
| 271 | `scenario03_d_05` | scenario03 | 28 | 979 |
| 272 | `scenario03_d_07` | scenario03 | 21 | 254 |
| 273 | `scenario03_d_09` | scenario03 | 23 | 156 |
| 274 | `scenario03_d_10` | scenario03 | 23 | 371 |
| 275 | `scenario03_d_11` | scenario03 | 13 | 260 |
| 276 | `scenario03_d_12` | scenario03 | 35 | 767 |
| 277 | `scenario03_d_12_aa` | scenario03 | 41 | 752 |
| 278 | `scenario03_d_13` | scenario03 | 30 | 499 |
| 279 | `scenario03_d_14` | scenario03 | 27 | 263 |
| 280 | `scenario03_d_15` | scenario03 | 27 | 365 |
| 281 | `scenario03_d_16` | scenario03 | 13 | 114 |
| 282 | `scenario03_d_17` | scenario03 | 12 | 49 |
| 283 | `scenario03_d_17_aa` | scenario03 | 19 | 59 |
| 284 | `scenario03_d_18` | scenario03 | 24 | 157 |
| 285 | `scenario03_d_19` | scenario03 | 32 | 328 |
| 286 | `scenario03_d_20` | scenario03 | 22 | 152 |
| 287 | `scenario03_d_20_aa` | scenario03 | 26 | 164 |
| 288 | `scenario03_l_04` | scenario03 | 96 | 33,950 |
| 289 | `scenario03_m_01` | scenario03 | 82 | 9,293 |
| 290 | `scenario03_m_01_river_01` | scenario03 | 84 | 12,449 |
| 291 | `scenario03_s_01` | scenario03 | 56 | 3,297 |
| 292 | `scenario03_s_02` | scenario03 | 70 | 4,160 |
| 293 | `scenario03_s_03` | scenario03 | 62 | 3,589 |
| 294 | `scenario03_s_04` | scenario03 | 54 | 7,646 |
| 295 | `scenario03_storyisland_01` | scenario03 | 67 | 828 |
| 296 | `scenario03_storyisland_02` | scenario03 | 50 | 872 |
| 297 | `scenario03_storyisland_03` | scenario03 | 58 | 3,039 |
| 298 | `scenario03_storyisland_04` | scenario03 | 61 | 3,345 |
| 299 | `scenario03_storyisland_05` | scenario03 | 55 | 7,037 |
| 300 | `trader_island_01` | trader | 97 | 950 |
| 301 | `trader_island_02` | trader | 66 | 666 |


---

## How the current reader treats the two classes

- **Empty prop grid** (14 islands): 0 files + 0 instances is a valid island, not a failure.
- **.prp -> .brp** (2 islands): the prop grid names the authoring `.prp`; the shipped runtime file is `.brp` (FileDBReader ships `brp.xml` for that format). The reader falls back to the same stem with `.brp` and reports how many it resolved that way (`src/IslandEditor.Sequence/IslandSceneLoader.cs`, `src/IslandEditor.Sequence/LinkageAudit.cs:120`). The `rocks_coast_01/02/03` trio is therefore resolved, not missing.

The 653 distinct prop paths and the 650/653 result in this report are the state *before* that rule; with it, the three misses resolve. Current whole-population placement gate: `IslandViewer --dump-props` over the full island list, 0 unresolved reference(s) or a classified `RenderOmission` (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`).
