# Anno 1800 — terrain material-set selection audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Read-only audit of which terrain material set each shipped island names, and whether that choice can be derived from the shipped files instead of the profile default `terra_01.xml`. Nothing under `src/` was edited; the two prebuilt tools named below were run against the retail install.

The set the viewer renders is resolved by `IslandSceneLoader.ReadMaterialSet` (the island's named set, else the profile default, with the source printed), and `SequenceCore --island-audit` reports a `materialSetFileName` column for every island. This document covers the material-set problem only.

## Method

```
SequenceCore  C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore\x64\Debug\net10.0\SequenceCore.exe
RdaConsole    C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe
game folder   C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
```

Install identity, from `RdaConsole gameindex`:

```
file.db v3  live=442,067  deleted=606,849  resident=5,278  buffers=4  archives=38  parse=3335 ms
md5(file.db) 4e72cc883480ea26b719089537dd6981
checksum.db Verified  salt=5443083368c9be33b50e3fdb3a8fa287  expected=5c95022cd1c0dc28055f03187bc14774  computed=5c95022cd1c0dc28055f03187bc14774
```

1. Island list:

   ```powershell
   & "<RdaConsole>" find "<game folder>" "*.a7m"
   ```

   301 `*.a7m` entries, 301 unique file stems (no duplicates). All 301 were tested.

2. The whole population was audited with the current reader gate, which reports whether the
   island's `rd3d.data` carries `Terrain/MaterialSetFileName`:

   ```powershell
   & "<SequenceCore>" --island-audit "<game folder>" "<csv>"
   ```

   301 islands audited; the `materialSetFileName` column is `present` on 203 and `absent` on 98
   (the `_benchmark` fixture is the one FINDING, for unrelated missing fields).

3. The island's own documents were pulled out of the live index (the `.a7m` is a nested archive, so the member is addressed with the `|` syntax the tools use):

   ```powershell
   & "<RdaConsole>" gameindex "<game folder>" "<path>.a7m|rd3d.data"     "--out=<stem>.rd3d"
   & "<RdaConsole>" gameindex "<game folder>" "<path>.a7m|gamedata.data" "--out=<stem>.gamedata"
   ```

   301 `rd3d.data` and 301 `gamedata.data` documents on disk. `--doc-tree` and `--doc-attrs` were then run over those documents.

4. `Terrain/MaterialIDs2` was extracted from every island and unpacked independently (six 5-bit
   ids per little-endian `u32`, per `data/shaders/include/functions_terrain_internal.fxh`) so the
   declared sets could be tested against the ids. The unpacking is the same rule
   `TerrainMaterialColors.GetCell` uses; it reproduces the per-island `N id(s) used` count and the
   `unknown [...]` list on all 301 islands.

5. Every material set shipped in the index was extracted and parsed for `<ID>` values:

   ```powershell
   & "<RdaConsole>" find "<game folder>" "*material*"
   & "<RdaConsole>" extract "<game folder>" "data/config/engine/material_sets/" "<dir>"
   & "<RdaConsole>" extract "<game folder>" "data/dlc03/config/engine/material_sets/" "<dir>"
   ```

   20 set files (`19` + `1`), 156,527 + 9,193 bytes.

6. Session maps (`.a7t`) were checked for a material-set name:

   ```powershell
   & "<RdaConsole>"  gameindex "<game folder>" "<path>.a7t" "--out=<map>.a7t"
   & "<SequenceCore>" --archive "<map>.a7t" gamedata.data "<map>.gamedata"
   ```

   93 `.a7t` entries, 93 `gamedata.data` extracted (22.4 MB – 74.2 MB each, 3.8 GB total), scanned for `MaterialSet`, `terra_`, `material_sets`, `south_america` as ASCII and UTF-16, then deleted.

## 1. What the shipped files say

- **203 of 301** island `rd3d.data` documents carry `Terrain/MaterialSetFileName` (UTF-16, a full
  game path). The values partition the pool along regional lines (§3).
- **98 of 301** carry no such field. For those, the viewer falls back to the profile default
  `terra_01.xml` and prints `profile default` as the source.
- `terra_01.xml` declares 37 of the 42 ids `0–41`; it covers the ids actually used by only **2**
  of the 301 islands (`campaign_moderate_player01_01`, `moderate_3rdparty08_01`).
  `south_america_01.xml` and `terra_01_old.xml` each cover all 301 id sets on their own (§4).
- The profile default is therefore demonstrably the wrong source for 203 islands, and the id data
  alone cannot choose between two legacy sets for the other 98.

## 2. Distinct unknown-id sets against the profile default

Grouping all 301 islands by the set of ids they use that `terra_01.xml` does not declare:

| # | ids used but not declared by `terra_01.xml` | islands | example |
|---:|---|---:|---|
| 1 | `[27,28,29]` | 244 | `moderate_3rdparty06_01` |
| 2 | `[28,29]` | 29 | `colony01_c_01` |
| 3 | `[22,27,28,29]` | 24 | `benchmark_island` |
| 4 | `[28]` | 2 | — |
| 5 | `[]` | 2 | `moderate_3rdparty08_01` |

Only four non-empty unknown-id sets occur: `[27,28,29]` (244), `[28,29]` (29), `[22,27,28,29]`
(24), `[28]` (2), plus the empty set on the 2 islands `terra_01.xml` covers.

The unknown ids are not padding noise. Occurrence counts in `moderate_3rdparty06_01`'s 98,304
five-bit slots: id 27 → 9,249, id 28 → 10,108, id 29 → 10,756, id 30 → 15,695, id 31 → 12,108.
The undeclared ids are among the most-used materials on the map.

## 3. The shipped island document *does* name a material set

`IslandSceneLoader.ReadMaterialSet` reads it, and the island's `rd3d.data` carries
`Terrain/MaterialSetFileName`. `--doc-tree` of the shipped document (`colony02_d_01`), complete line:

```
Terrain  [Version(4), GridWidth(4), GridHeight(4), NodeSize(4), UnitScale(4), MaterialMapWidth(4), MaterialMapHeight(4), MaterialIDBlockSize(4), TintMapWidth(4), TintMapHeight(4), GritMapWidth(4), GritMapHeight(4), PageSize(4), MinMeshLevel(4), TintPageSize(4), NodesPerMeshCluster(4), UsingSplitImageHeightMaps(1), HeightPageBorderTexels(4), NodeSizeWS(4), MaterialSetFileName(96), MaterialIDs2(65536), MaterialAlphas2(262144)]
```

and the value, from `--doc-save` on that attribute (UTF-16, 96 bytes):

```
data/config/engine/material_sets/colony02_01.xml
```

**203 of the 301 islands declare a set this way; 98 do not.** On the 98, the attribute is absent from the document entirely — not empty, absent. `--doc-tree` on `moderate_3rdparty06_01` prints the same `Terrain` node with no `MaterialSetFileName` at all:

```
Terrain  [Version(4), GridWidth(4), GridHeight(4), NodeSize(4), UnitScale(4), MaterialMapWidth(4), MaterialMapHeight(4), MaterialIDBlockSize(4), TintMapWidth(4), TintMapHeight(4), GritMapWidth(4), GritMapHeight(4), PageSize(4), MinMeshLevel(4), TintPageSize(4), NodesPerMeshCluster(4), UsingSplitImageHeightMaps(1), HeightPageBorderTexels(4), NodeSizeWS(4), MaterialIDs2(65536), MaterialAlphas2(262144)]
```

and `--doc-attrs` on that path answers:

```
0 attribute(s) at 'Terrain/MaterialSetFileName'
```

The 203 declarations are region-coherent, which is strong evidence that the field is the engine's real selector and not editor leftovers:

| `Terrain/MaterialSetFileName` | islands | island families (prefix → count) | ids used but not declared by that set |
|---|---:|---|---|
| `data/config/engine/material_sets/south_america_01.xml` | 126 | `colony01` 77, `scenario03` 37, `campaign` 6, `hub` 3, `trader` 2, `ggj` 1 | *(none — the set covers)* |
| `data/dlc03/config/engine/material_sets/arctic_01.xml` | 33 | `colony03` 33 | `17,18,30,31` (29 islands), `30,31` (4 islands) |
| `data/config/engine/material_sets/colony02_01.xml` | 26 | `colony02` 26 | `19,20,28,29,30,31` |
| `data/config/engine/material_sets/colony_02_dlc10_scenario02.xml` | 14 | `scenario02` 14 | `20,26,28,29,30,31` (12), `26,28,29,30,31` (1), `20,28,29,30,31` (1) |
| `data/config/engine/material_sets/terra_01_campaign_uncle.xml` | 2 | `benchmark` 1, `campaign` 1 | `27,28,29` |
| `data/config/engine/material_sets/colony02_01_storyisland_03.xml` | 1 | `colony02` 1 | `20,28,29,30,31` |
| `data/config/engine/material_sets/terra_01_st.xml` | 1 | `moderate` 1 (`moderate_c_01`) | `27,28,29` |
| *(attribute absent)* | 98 | `moderate` 94, `campaign` 2, `community` 2 | n/a |

The four regional families map one-to-one onto the game's regions (`colony01` → `south_america_01`, `colony03` → `arctic_01`, `colony02` → `colony02_01`, `scenario02` → `colony_02_dlc10_scenario02`). Every `moderate_*` island and both `community_*` islands have no declaration.

A profile default therefore names a set for 203 islands that ship a different one.

### The value is a full path, not a bare file name

The sequence surfaces the field (step 5) and resolves it (step 8). `GamePathTable.MaterialSetFile`
returns a complete path unchanged and prefixes only a bare file name
(`src/IslandEditor.Core/Games/GamePathTable.cs:108-112`); `SequenceVerification` applies the same
two-line rule (`SequenceVerification.cs:74-101`), so step 8 passes on the 203 declaring islands
and on the 98 that fall back to the profile default:

```
    PASS  5. rd3d header typed by schema          GridWidth=4096, GridHeight=4096, UnitScale=0.03125, MaterialMapWidth=256, MaterialMapHeight=256, MaterialIDBlockSize=2, MaterialSetFileName=data/config/engine/material_sets/colony02_01.xml
    PASS  8. material set resolves to its file    data/config/engine/material_sets/colony02_01.xml  (rd3d Terrain/MaterialSetFileName)
```

(`SequenceCore "<game folder>" colony02_d_01`.) The field is declared by the shipped schema
(`Anno1800Island.Rd3d.xml:52`, `<Field Path="Terrain/MaterialSetFileName" Type="Utf16" />`), so the
reader already knows about it; `IslandSceneLoader.ReadMaterialSet` resolves it and prints the
source.

## 4. Does the declared set actually resolve the ids?

Testing each island's `Terrain/MaterialIDs2` ids against the set its own `rd3d.data` names:

| outcome | islands |
|---|---:|
| declared set alone declares every used id | 126 |
| declared set insufficient, but declared ∪ `terra_01.xml` (the profile default) covers | 33 (`colony03`/`arctic_01`) |
| declared set insufficient, but declared ∪ `south_america_01.xml` covers | 44 (`colony02`, `scenario02`, and the 3 `terra_01_*` islands) |
| no declared set (only id-coverage can pick) | 98 |
| still uncovered after the above | 0 |

Measured facts, no interpretation:

* `south_america_01.xml` (37 materials, ids `0–36`) covers **all 301** islands' id sets on its own.
* `terra_01_old.xml` (33 materials, ids `0–32`) covers **all 301** islands' id sets on its own.
* `a_test_01_bjoern.xml` (36 materials) covers 103; `terra_01_grit_test_01.xml` covers 6; `terra_01.xml`, `terra_01_st.xml` and `terra_01_campaign_uncle.xml` cover 2 each.
* Of the 98 islands with no declaration, `terra_01.xml` covers 2 (`campaign_moderate_player01_01`, `moderate_3rdparty08_01` — the two islands with an empty unknown set); `south_america_01.xml` and `terra_01_old.xml` cover all 98.

So the id data alone narrows the choice to two sets, and both are legacy-named sets with a lower id ceiling (36/32) than the modern `terra_01.xml`, which declares 37 of the 42 ids 0–41 and omits 22, 27, 28, 29 and 40.

All 20 shipped sets, with the ids each declares:

| set | materials | ids |
|---|---:|---|
| `terra_01.xml` (profile default) | 37 | 0–21, 23–26, 30–39, 41 |
| `terra_01_st.xml` | 37 | 0–21, 23–26, 30–39, 41 |
| `terra_01_campaign_uncle.xml` | 38 | 0–26, 30–39, 41 |
| `terra_01_reu_michael.xml` | 38 | 0–22, 24–27, 29–30, 32–39, 41 |
| `south_america_01.xml` | 37 | 0–36 |
| `terra_01_old.xml` | 33 | 0–32 |
| `a_test_01_bjoern.xml` | 36 | 0–11, 13–36 |
| `arctic_01.xml` (`data/dlc03/…`) | 29 | 0–16, 19–29, 32 |
| `arctic_01_test.xml` | 21 | 0–20 |
| `colony02_01.xml` | 21 | 0–18, 26–27 |
| `colony02_01_storyisland_03.xml` | 22 | 0–19, 26–27 |
| `colony_02_dlc10_scenario02.xml` | 22 | 0–19, 21, 27 |
| `terra_01_grit_test_01.xml` | 31 | 0–16, 18–31 |
| `southamerica_test.xml` | 31 | 0–20, 22–23, 26–27, 30–35 |
| `p_test_01.xml` | 32 | 0–29, 32–33 |
| `terra_01_rolf_test.xml` | 16 | 0–13, 21, 27 |
| `a_test_rolf.xml` | 14 | 0–11, 32–33 |
| `splatting_test_01.xml` | 17 | 0–15, 32 |
| `andre_wip.xml` | 12 | 1–12 |
| `terra_01_johannes_test.xml` | 3 | 1, 10, 26 |

## 5. Evidence for and against a document-named material set

### For

* 203/301 island `rd3d.data` documents contain `Terrain/MaterialSetFileName` (UTF-16 full path), and the values partition the islands exactly along regional lines (see §3).
* The shipped FileDB schema declares the field: `Anno1800Island.Rd3d.xml:52` — `<Field Path="Terrain/MaterialSetFileName" Type="Utf16" />`.
* The sequence reads it (`SequenceVerification.cs:49`, `:74-101`) and resolves the full-path form (§3).
* `SequenceCore` step 5 prints it as a normal typed field: `MaterialSetFileName=data/config/engine/material_sets/colony02_01.xml`.
* **Correction (2026-11-04):** the following older array-index claim is superseded. The packed IDs compare directly to material XML `<ID>`; see `docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md` for binary evidence.
* Current finding: `MaterialIDs2` values compare directly to the material XML `<ID>` (`FUN_141de7470 @ 0x141de751d-0x141de7544`; `terrain_baking.fx:287,293`). The commented `cMaterialSetParams[matRefIndex].w` helper is a separate ref-index-to-ID path.
* The terrain shader treats materials as one flat array indexed by the map id — `constants_terrain.fxh:30`: `// 	float4 cMaterialSetParams[32];		///< Parameters for every material, passed to the shader` — so the id space is bounded by whichever set is bound, and the set is what defines it.

### Against / limits

* 98/301 islands carry no `Terrain/MaterialSetFileName` at all (94 `moderate_*`, 2 `community_*`, 2 `campaign_moderate_*`). For these, nothing in the shipped island document names a set.
* `gamedata.data` has no material-set field. `--doc-tree` of an island gamedata shows the only session settings:

  ```
  GameSessionManager/SessionSettings  [GlobalAmbientName(48), PlayableArea(16), VegetationPropSetName(6)]
  ```

  A raw scan of all 301 island `gamedata.data` documents for `MaterialSet`, `terra_`, `material_sets` found none. The `south_america` hits (123 documents) are ambient names, e.g. `GlobalAmbientName` = `south_america_caribic_01`, not a material set.
* No `.a7t` session map names one either. All 93 maps' `gamedata.data` were extracted and scanned: **0** contain `MaterialSet`, `terra_` or `material_sets` (ASCII or UTF-16). The only `south_america` hits (30 maps) are again ambient names.
* No engine config document references a set. All 154 entries under `data/config/engine/` were extracted (1,039,041 B); **0** mention `MaterialSet`, `material_sets` or `terra_01` outside the `material_sets` folder itself.
* **Old material-ID coverage result superseded:** the earlier 77-island mismatch count used a non-spatial join of the block-sized ID raster and full-resolution alpha raster. The corrected join maps each block to the matching alpha texel coordinates, which is what `TerrainMaterialColors` does (`GetCell` + `CountDominantMaterials`); see `docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md`.
* `find "*material*"` returns the 20 set XMLs plus unrelated art/shaders (`material_temple.*`, `model_materials.fxh`, `icon_pruning_material_*`). There is no index, manifest or asset that maps an island to a set.

### Conclusion (as far as the shipped files go)

A material set is named by a shipped document for **203 of 301** islands, so the profile default is demonstrably the wrong source for those. For the remaining **98** (`moderate_*`, `community_*`, `campaign_moderate_*`) no shipped document names a set; the only shipped evidence is the id-coverage test, which narrows it to `south_america_01.xml` or `terra_01_old.xml` (both cover all 301 islands; the profile default `terra_01.xml` covers 2).

Whether `arctic_01.xml` etc. are meant to be layered over a base set is not stated by any shipped file — the measurement is only that `declared ∪ south_america_01.xml` covers every declaring island and `declared ∪ terra_01.xml` covers the 33 `colony03` ones.

## Appendix A — all 301 islands

`unknown vs terra_01` is the ids the island uses that the profile default does not declare;
`unknown vs declared` tests the same ids against the set the island's own `rd3d.data` names (`—`
when no set is named, `none` when the declared set covers).

| # | Island | unknown vs terra_01 | rd3d `Terrain/MaterialSetFileName` | unknown vs declared |
|---:|---|---|---|---|
| 1 | `benchmark_island` | 22,27,28,29 | terra_01_campaign_uncle.xml | 27,28,29 |
| 2 | `campaign_colony01_atoll_01` | 27,28,29 | south_america_01.xml | none |
| 3 | `campaign_colony01_burnt_island_01` | 27,28,29 | south_america_01.xml | none |
| 4 | `campaign_colony01_la_isla_01` | 27,28,29 | south_america_01.xml | none |
| 5 | `campaign_colony01_prologue` | 27,28,29 | south_america_01.xml | none |
| 6 | `campaign_colony01_prologue_deco` | 27,28,29 | south_america_01.xml | none |
| 7 | `campaign_colony01_prosperity_01` | 27,28,29 | south_america_01.xml | none |
| 8 | `campaign_moderate_enemy01_01` | 22,27,28,29 | terra_01_campaign_uncle.xml | 27,28,29 |
| 9 | `campaign_moderate_player01_01` | — | *absent* | — |
| 10 | `campaign_moderate_pyrphorians01` | 27,28,29 | *absent* | — |
| 11 | `colony01_3rdparty04_01` | 27,28,29 | south_america_01.xml | none |
| 12 | `colony01_3rdparty05_01` | 28,29 | south_america_01.xml | none |
| 13 | `colony01_c_01` | 28,29 | south_america_01.xml | none |
| 14 | `colony01_d_01` | 27,28,29 | south_america_01.xml | none |
| 15 | `colony01_d_02` | 27,28,29 | south_america_01.xml | none |
| 16 | `colony01_d_03` | 27,28,29 | south_america_01.xml | none |
| 17 | `colony01_d_04` | 27,28,29 | south_america_01.xml | none |
| 18 | `colony01_d_05` | 27,28,29 | south_america_01.xml | none |
| 19 | `colony01_d_06` | 27,28,29 | south_america_01.xml | none |
| 20 | `colony01_d_07` | 27,28,29 | south_america_01.xml | none |
| 21 | `colony01_d_08` | 27,28,29 | south_america_01.xml | none |
| 22 | `colony01_d_09` | 27,28,29 | south_america_01.xml | none |
| 23 | `colony01_d_10` | 27,28,29 | south_america_01.xml | none |
| 24 | `colony01_d_11` | 27,28,29 | south_america_01.xml | none |
| 25 | `colony01_d_12` | 27,28,29 | south_america_01.xml | none |
| 26 | `colony01_d_13` | 27,28,29 | south_america_01.xml | none |
| 27 | `colony01_d_14` | 27,28,29 | south_america_01.xml | none |
| 28 | `colony01_d_15` | 27,28,29 | south_america_01.xml | none |
| 29 | `colony01_d_16` | 27,28,29 | south_america_01.xml | none |
| 30 | `colony01_d_17` | 27,28,29 | south_america_01.xml | none |
| 31 | `colony01_d_18` | 27,28,29 | south_america_01.xml | none |
| 32 | `colony01_d_19` | 27,28,29 | south_america_01.xml | none |
| 33 | `colony01_d_20` | 27,28,29 | south_america_01.xml | none |
| 34 | `colony01_dggj_01` | 27,28,29 | south_america_01.xml | none |
| 35 | `colony01_dggj_02` | 27,28,29 | south_america_01.xml | none |
| 36 | `colony01_dggj_03` | 27,28,29 | south_america_01.xml | none |
| 37 | `colony01_dggj_04` | 27,28,29 | south_america_01.xml | none |
| 38 | `colony01_dggj_05` | 27,28,29 | south_america_01.xml | none |
| 39 | `colony01_dggj_06` | 27,28,29 | south_america_01.xml | none |
| 40 | `colony01_dggj_07` | 27,28,29 | south_america_01.xml | none |
| 41 | `colony01_dggj_08` | 27,28,29 | south_america_01.xml | none |
| 42 | `colony01_dggj_09` | 27,28,29 | south_america_01.xml | none |
| 43 | `colony01_dggj_10` | 27,28,29 | south_america_01.xml | none |
| 44 | `colony01_dggj_11` | 27,28,29 | south_america_01.xml | none |
| 45 | `colony01_l_01` | 27,28,29 | south_america_01.xml | none |
| 46 | `colony01_l_01_river_01` | 27,28,29 | south_america_01.xml | none |
| 47 | `colony01_l_02` | 27,28,29 | south_america_01.xml | none |
| 48 | `colony01_l_02_river_01` | 27,28,29 | south_america_01.xml | none |
| 49 | `colony01_l_03` | 27,28,29 | south_america_01.xml | none |
| 50 | `colony01_l_03_river_01` | 27,28,29 | south_america_01.xml | none |
| 51 | `colony01_l_04` | 28,29 | south_america_01.xml | none |
| 52 | `colony01_l_04_river_01` | 28,29 | south_america_01.xml | none |
| 53 | `colony01_l_05` | 27,28,29 | south_america_01.xml | none |
| 54 | `colony01_l_05_river_01` | 27,28,29 | south_america_01.xml | none |
| 55 | `colony01_l_06` | 28,29 | south_america_01.xml | none |
| 56 | `colony01_l_06_river_01` | 28,29 | south_america_01.xml | none |
| 57 | `colony01_l_07` | 28,29 | south_america_01.xml | none |
| 58 | `colony01_l_07_river_01` | 28,29 | south_america_01.xml | none |
| 59 | `colony01_l_08` | 28,29 | south_america_01.xml | none |
| 60 | `colony01_l_08_river_01` | 28,29 | south_america_01.xml | none |
| 61 | `colony01_m_01` | 27,28,29 | south_america_01.xml | none |
| 62 | `colony01_m_01_river_01` | 27,28,29 | south_america_01.xml | none |
| 63 | `colony01_m_02` | 27,28,29 | south_america_01.xml | none |
| 64 | `colony01_m_02_river_01` | 27,28,29 | south_america_01.xml | none |
| 65 | `colony01_m_03` | 28,29 | south_america_01.xml | none |
| 66 | `colony01_m_03_river_01` | 28,29 | south_america_01.xml | none |
| 67 | `colony01_m_04` | 27,28,29 | south_america_01.xml | none |
| 68 | `colony01_m_04_river_01` | 27,28,29 | south_america_01.xml | none |
| 69 | `colony01_m_05` | 28,29 | south_america_01.xml | none |
| 70 | `colony01_m_05_river_01` | 27,28,29 | south_america_01.xml | none |
| 71 | `colony01_m_06` | 27,28,29 | south_america_01.xml | none |
| 72 | `colony01_m_06_river_01` | 27,28,29 | south_america_01.xml | none |
| 73 | `colony01_m_07` | 28,29 | south_america_01.xml | none |
| 74 | `colony01_m_07_river_01` | 28,29 | south_america_01.xml | none |
| 75 | `colony01_m_08` | 28,29 | south_america_01.xml | none |
| 76 | `colony01_m_08_river_01` | 28,29 | south_america_01.xml | none |
| 77 | `colony01_m_09` | 28,29 | south_america_01.xml | none |
| 78 | `colony01_m_09_river_01` | 28,29 | south_america_01.xml | none |
| 79 | `colony01_m_10` | 28,29 | south_america_01.xml | none |
| 80 | `colony01_m_10_river_01` | 28,29 | south_america_01.xml | none |
| 81 | `colony01_s_01` | 27,28,29 | south_america_01.xml | none |
| 82 | `colony01_s_02` | 27,28,29 | south_america_01.xml | none |
| 83 | `colony01_s_03` | 27,28,29 | south_america_01.xml | none |
| 84 | `colony01_s_04` | 27,28,29 | south_america_01.xml | none |
| 85 | `colony01_s_05` | 28,29 | south_america_01.xml | none |
| 86 | `colony01_s_06` | 28,29 | south_america_01.xml | none |
| 87 | `colony01_s_07` | 28 | south_america_01.xml | none |
| 88 | `colony02_3rdparty10_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 89 | `colony02_d_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 90 | `colony02_d_02` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 91 | `colony02_d_03` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 92 | `colony02_d_04` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 93 | `colony02_d_05` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 94 | `colony02_d_06` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 95 | `colony02_d_07` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 96 | `colony02_d_08` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 97 | `colony02_d_09` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 98 | `colony02_d_10` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 99 | `colony02_l_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 100 | `colony02_l_03` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 101 | `colony02_l_05` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 102 | `colony02_l_06` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 103 | `colony02_m_02` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 104 | `colony02_m_04` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 105 | `colony02_m_05` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 106 | `colony02_m_09` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 107 | `colony02_s_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 108 | `colony02_s_02` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 109 | `colony02_s_03` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 110 | `colony02_s_05` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 111 | `colony02_settlement_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 112 | `colony02_storyisland_01` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 113 | `colony02_storyisland_02` | 27,28,29 | colony02_01.xml | 19,20,28,29,30,31 |
| 114 | `colony02_storyisland_03` | 27,28,29 | colony02_01_storyisland_03.xml | 20,28,29,30,31 |
| 115 | `colony03_3rdparty09_01` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 116 | `colony03_a01_01` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 117 | `colony03_a01_02` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 118 | `colony03_a01_02_mp` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 119 | `colony03_a01_03` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 120 | `colony03_a01_04` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 121 | `colony03_a01_05` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 122 | `colony03_a01_06` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 123 | `colony03_a01_07` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 124 | `colony03_a01_08` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 125 | `colony03_a02_01` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 126 | `colony03_a02_02` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 127 | `colony03_a02_03` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 128 | `colony03_a02_04` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 129 | `colony03_a03_01` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 130 | `colony03_d_01` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 131 | `colony03_d_02` | 27,28,29 | arctic_01.xml | 30,31 |
| 132 | `colony03_d_03` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 133 | `colony03_d_04` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 134 | `colony03_d_05` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 135 | `colony03_d_06` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 136 | `colony03_d_07` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 137 | `colony03_d_08` | 27,28,29 | arctic_01.xml | 30,31 |
| 138 | `colony03_d_09` | 27,28,29 | arctic_01.xml | 30,31 |
| 139 | `colony03_d_10` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 140 | `colony03_d_11` | 27,28,29 | arctic_01.xml | 30,31 |
| 141 | `colony03_d_12` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 142 | `colony03_d_13` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 143 | `colony03_d_14` | 27,28,29 | arctic_01.xml | 17,18,30,31 |
| 144 | `colony03_d_15` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 145 | `colony03_d_16` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 146 | `colony03_d_17` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 147 | `colony03_d_18` | 22,27,28,29 | arctic_01.xml | 17,18,30,31 |
| 148 | `community_island` | 27,28,29 | *absent* | — |
| 149 | `community_island_river_01` | 27,28,29 | *absent* | — |
| 150 | `ggj_l_01` | 28,29 | south_america_01.xml | none |
| 151 | `hub_island_01` | 28,29 | south_america_01.xml | none |
| 152 | `hub_island_02` | 28,29 | south_america_01.xml | none |
| 153 | `hub_island_03` | 28,29 | south_america_01.xml | none |
| 154 | `moderate_3rdparty02_01` | 27,28,29 | *absent* | — |
| 155 | `moderate_3rdparty03_01` | 27,28,29 | *absent* | — |
| 156 | `moderate_3rdparty06_01` | 27,28,29 | *absent* | — |
| 157 | `moderate_3rdparty07_01` | 27,28,29 | *absent* | — |
| 158 | `moderate_3rdparty08_01` | — | *absent* | — |
| 159 | `moderate_battlesite_01` | 27,28,29 | *absent* | — |
| 160 | `moderate_battlesite_02` | 27,28,29 | *absent* | — |
| 161 | `moderate_battlesite_03` | 27,28,29 | *absent* | — |
| 162 | `moderate_c_01` | 27,28,29 | terra_01_st.xml | 27,28,29 |
| 163 | `moderate_d_01` | 27,28,29 | *absent* | — |
| 164 | `moderate_d_02` | 27,28,29 | *absent* | — |
| 165 | `moderate_d_03` | 27,28,29 | *absent* | — |
| 166 | `moderate_d_04` | 27,28,29 | *absent* | — |
| 167 | `moderate_d_05` | 27,28,29 | *absent* | — |
| 168 | `moderate_d_06` | 27,28,29 | *absent* | — |
| 169 | `moderate_d_07` | 27,28,29 | *absent* | — |
| 170 | `moderate_d_08` | 27,28,29 | *absent* | — |
| 171 | `moderate_d_09` | 27,28,29 | *absent* | — |
| 172 | `moderate_d_10` | 27,28,29 | *absent* | — |
| 173 | `moderate_d_11` | 27,28,29 | *absent* | — |
| 174 | `moderate_d_12` | 27,28,29 | *absent* | — |
| 175 | `moderate_d_13` | 27,28,29 | *absent* | — |
| 176 | `moderate_d_14` | 27,28,29 | *absent* | — |
| 177 | `moderate_d_15` | 27,28,29 | *absent* | — |
| 178 | `moderate_dst_01` | 27,28,29 | *absent* | — |
| 179 | `moderate_dst_02` | 27,28,29 | *absent* | — |
| 180 | `moderate_dst_03` | 27,28,29 | *absent* | — |
| 181 | `moderate_dst_04` | 27,28,29 | *absent* | — |
| 182 | `moderate_dst_05` | 27,28,29 | *absent* | — |
| 183 | `moderate_dst_06` | 27,28,29 | *absent* | — |
| 184 | `moderate_dst_07` | 27,28,29 | *absent* | — |
| 185 | `moderate_dst_08` | 27,28,29 | *absent* | — |
| 186 | `moderate_dst_09` | 27,28,29 | *absent* | — |
| 187 | `moderate_dst_10` | 27,28,29 | *absent* | — |
| 188 | `moderate_dst_11` | 27,28,29 | *absent* | — |
| 189 | `moderate_encounter_01` | 27,28,29 | *absent* | — |
| 190 | `moderate_l_01` | 27,28,29 | *absent* | — |
| 191 | `moderate_l_01_river_01` | 27,28,29 | *absent* | — |
| 192 | `moderate_l_02` | 27,28,29 | *absent* | — |
| 193 | `moderate_l_02_river_01` | 27,28,29 | *absent* | — |
| 194 | `moderate_l_03` | 27,28,29 | *absent* | — |
| 195 | `moderate_l_03_river_01` | 27,28,29 | *absent* | — |
| 196 | `moderate_l_04` | 27,28,29 | *absent* | — |
| 197 | `moderate_l_04_river_01` | 27,28,29 | *absent* | — |
| 198 | `moderate_l_05` | 27,28,29 | *absent* | — |
| 199 | `moderate_l_05_river_01` | 27,28,29 | *absent* | — |
| 200 | `moderate_l_06` | 27,28,29 | *absent* | — |
| 201 | `moderate_l_06_river_01` | 27,28,29 | *absent* | — |
| 202 | `moderate_l_07` | 27,28,29 | *absent* | — |
| 203 | `moderate_l_07_river_01` | 27,28,29 | *absent* | — |
| 204 | `moderate_l_08` | 27,28,29 | *absent* | — |
| 205 | `moderate_l_08_river_01` | 27,28,29 | *absent* | — |
| 206 | `moderate_l_09` | 27,28,29 | *absent* | — |
| 207 | `moderate_l_09_river_01` | 27,28,29 | *absent* | — |
| 208 | `moderate_l_10` | 27,28,29 | *absent* | — |
| 209 | `moderate_l_10_river_01` | 27,28,29 | *absent* | — |
| 210 | `moderate_l_11` | 27,28,29 | *absent* | — |
| 211 | `moderate_l_11_river_01` | 27,28,29 | *absent* | — |
| 212 | `moderate_l_12` | 27,28,29 | *absent* | — |
| 213 | `moderate_l_12_river_01` | 27,28,29 | *absent* | — |
| 214 | `moderate_l_13` | 27,28,29 | *absent* | — |
| 215 | `moderate_l_13_river_01` | 27,28,29 | *absent* | — |
| 216 | `moderate_l_14` | 27,28,29 | *absent* | — |
| 217 | `moderate_l_14_river_01` | 27,28,29 | *absent* | — |
| 218 | `moderate_m_01` | 27,28,29 | *absent* | — |
| 219 | `moderate_m_01_river_01` | 27,28,29 | *absent* | — |
| 220 | `moderate_m_02` | 27,28,29 | *absent* | — |
| 221 | `moderate_m_02_river_01` | 27,28,29 | *absent* | — |
| 222 | `moderate_m_03` | 27,28,29 | *absent* | — |
| 223 | `moderate_m_03_river_01` | 27,28,29 | *absent* | — |
| 224 | `moderate_m_04` | 27,28,29 | *absent* | — |
| 225 | `moderate_m_04_river_01` | 27,28,29 | *absent* | — |
| 226 | `moderate_m_05` | 27,28,29 | *absent* | — |
| 227 | `moderate_m_05_river_01` | 27,28,29 | *absent* | — |
| 228 | `moderate_m_06` | 27,28,29 | *absent* | — |
| 229 | `moderate_m_06_river_01` | 27,28,29 | *absent* | — |
| 230 | `moderate_m_07` | 27,28,29 | *absent* | — |
| 231 | `moderate_m_07_river_01` | 27,28,29 | *absent* | — |
| 232 | `moderate_m_08` | 27,28,29 | *absent* | — |
| 233 | `moderate_m_08_river_01` | 27,28,29 | *absent* | — |
| 234 | `moderate_m_09` | 27,28,29 | *absent* | — |
| 235 | `moderate_m_09_river_01` | 27,28,29 | *absent* | — |
| 236 | `moderate_s_01` | 27,28,29 | *absent* | — |
| 237 | `moderate_s_02` | 27,28,29 | *absent* | — |
| 238 | `moderate_s_03` | 27,28,29 | *absent* | — |
| 239 | `moderate_s_04` | 27,28,29 | *absent* | — |
| 240 | `moderate_s_05` | 27,28,29 | *absent* | — |
| 241 | `moderate_s_06` | 27,28,29 | *absent* | — |
| 242 | `moderate_s_07` | 27,28,29 | *absent* | — |
| 243 | `moderate_s_08` | 27,28,29 | *absent* | — |
| 244 | `moderate_s_09` | 27,28,29 | *absent* | — |
| 245 | `moderate_s_10` | 27,28,29 | *absent* | — |
| 246 | `moderate_s_11` | 27,28,29 | *absent* | — |
| 247 | `moderate_s_12` | 27,28,29 | *absent* | — |
| 248 | `moderate_strandedsailor_01` | 27,28,29 | *absent* | — |
| 249 | `scenario02_blocker_01` | 27,28,29 | colony_02_dlc10_scenario02.xml | 26,28,29,30,31 |
| 250 | `scenario02_d_01` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 251 | `scenario02_d_02` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 252 | `scenario02_d_03` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 253 | `scenario02_d_05` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 254 | `scenario02_d_06` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 255 | `scenario02_d_07` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 256 | `scenario02_d_08` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 257 | `scenario02_d_09` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 258 | `scenario02_d_10` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 259 | `scenario02_d_11` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,28,29,30,31 |
| 260 | `scenario02_l_01` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 261 | `scenario02_s_01` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 262 | `scenario02_s_02` | 27,28,29 | colony_02_dlc10_scenario02.xml | 20,26,28,29,30,31 |
| 263 | `scenario03_3rdparty04_01` | 27,28,29 | south_america_01.xml | none |
| 264 | `scenario03_d_01` | 27,28,29 | south_america_01.xml | none |
| 265 | `scenario03_d_01_aa` | 27,28,29 | south_america_01.xml | none |
| 266 | `scenario03_d_02` | 27,28,29 | south_america_01.xml | none |
| 267 | `scenario03_d_02_aa` | 27,28,29 | south_america_01.xml | none |
| 268 | `scenario03_d_03` | 27,28,29 | south_america_01.xml | none |
| 269 | `scenario03_d_04` | 27,28,29 | south_america_01.xml | none |
| 270 | `scenario03_d_04_aa` | 27,28,29 | south_america_01.xml | none |
| 271 | `scenario03_d_05` | 27,28,29 | south_america_01.xml | none |
| 272 | `scenario03_d_07` | 27,28,29 | south_america_01.xml | none |
| 273 | `scenario03_d_09` | 27,28,29 | south_america_01.xml | none |
| 274 | `scenario03_d_10` | 27,28,29 | south_america_01.xml | none |
| 275 | `scenario03_d_11` | 27,28,29 | south_america_01.xml | none |
| 276 | `scenario03_d_12` | 27,28,29 | south_america_01.xml | none |
| 277 | `scenario03_d_12_aa` | 27,28,29 | south_america_01.xml | none |
| 278 | `scenario03_d_13` | 27,28,29 | south_america_01.xml | none |
| 279 | `scenario03_d_14` | 27,28,29 | south_america_01.xml | none |
| 280 | `scenario03_d_15` | 27,28,29 | south_america_01.xml | none |
| 281 | `scenario03_d_16` | 27,28,29 | south_america_01.xml | none |
| 282 | `scenario03_d_17` | 27,28,29 | south_america_01.xml | none |
| 283 | `scenario03_d_17_aa` | 27,28,29 | south_america_01.xml | none |
| 284 | `scenario03_d_18` | 27,28,29 | south_america_01.xml | none |
| 285 | `scenario03_d_19` | 27,28,29 | south_america_01.xml | none |
| 286 | `scenario03_d_20` | 27,28,29 | south_america_01.xml | none |
| 287 | `scenario03_d_20_aa` | 27,28,29 | south_america_01.xml | none |
| 288 | `scenario03_l_04` | 28,29 | south_america_01.xml | none |
| 289 | `scenario03_m_01` | 27,28,29 | south_america_01.xml | none |
| 290 | `scenario03_m_01_river_01` | 27,28,29 | south_america_01.xml | none |
| 291 | `scenario03_s_01` | 27,28,29 | south_america_01.xml | none |
| 292 | `scenario03_s_02` | 27,28,29 | south_america_01.xml | none |
| 293 | `scenario03_s_03` | 27,28,29 | south_america_01.xml | none |
| 294 | `scenario03_s_04` | 27,28,29 | south_america_01.xml | none |
| 295 | `scenario03_storyisland_01` | 27,28,29 | south_america_01.xml | none |
| 296 | `scenario03_storyisland_02` | 27,28,29 | south_america_01.xml | none |
| 297 | `scenario03_storyisland_03` | 27,28,29 | south_america_01.xml | none |
| 298 | `scenario03_storyisland_04` | 27,28,29 | south_america_01.xml | none |
| 299 | `scenario03_storyisland_05` | 27,28,29 | south_america_01.xml | none |
| 300 | `trader_island_01` | 28,29 | south_america_01.xml | none |
| 301 | `trader_island_02` | 28 | south_america_01.xml | none |
