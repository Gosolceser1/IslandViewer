# Anno 117 — when an island is ported to the other game, what still exists?

Game: 117        Topic: port
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -
Read-only survey. Nothing under either install was written, moved or renamed; every game file is
opened `rb`. Scratch lives in `%TEMP%\opencode\anno117\port\`.

Install measured: `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana` and
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` (2026-11-07).

This document answers one question — *how much of an island's reference chain exists in the other
game* — and takes as given what [04-ISLANDS.md](ANNO117-04-ISLANDS.md) (the island family),
[05-CONFIG.md](ANNO117-05-CONFIG.md) (the config tree), [11-PATHS.md](ANNO117-11-PATHS.md) (the path table) and
[13-PROP-DESCRIPTOR.md](ANNO117-13-PROP-DESCRIPTOR.md) (the descriptor schemas) already establish. It does
not re-derive them; where it uses one of their numbers it says so.

Companion file: **[port-assets.csv](data/port-assets.csv)** — 9,666 rows, one per resolved reference of
the 29 sampled islands (4,313 rows 117→1800, 5,353 rows 1800→117), columns
`direction,island,reference,class,source_present,target_present,mapping,note`.

---

## 0. The answer, in one paragraph

**Almost none of an island's *external* references survive the crossing, and all of its *own* data
does.** A 117 island's terrain pages, tint pages, height pages, mesh pages and map images are
ordinary files inside the island's own folder — they move with the island and cost nothing. The
things it *names* elsewhere (prop descriptors, prop meshes and textures, the terrain material set
and its materials, the ambient document, the vegetation prop set) exist in Anno 1800 at the same
path in **0 of 4,215 references**, and in any form — same name, moved folder, other extension — in
**130 (3.1 %)**. Per island the median is **2.5 %** (range 1.7–7.3 %). In the other direction an
Anno 1800 island's external references are present in 117 in **423 of 5,248 (8.1 %)**, median
**8.0 %** (4.1–11.4 %), and most of that is the engine layer: sky panoramas, colour-grading LUTs,
noise and default model textures, plus the handful of generic props both games kept
(`wood_log_pile_*`, `ladder_*`, `pebbles_*`, `barrel_01`, `well_01`). The *content* layer — region
art, terrain materials, ambients, prop sets — is a clean break in both directions.

The share that does cross is not random: it is exactly the assets that live under the 117
`graphics/library` and `graphics/engine` families, i.e. the ones 117 inherited from 1800. Everything
117 authored per province (`graphics/celtic`, `graphics/roman`, `dlc03/graphics/egypt`) has no
counterpart at all.

---

## 1. What was measured

### 1.1 Sample

**14 Anno 117 islands** — every region, 10 world sizes, all four pool kinds:

| region | islands |
|---|---|
| celtic (6) | `celtic_island_campaign_deco_01` (128), `celtic_island_deco_01` (128), `celtic_island_medium_01` (256), `celtic_island_campaign_player_02` (512), `celtic_island_large_01` (512), `celtic_island_3rdparty_pirate_01` (320) |
| roman (4) | `roman_island_small_02` (192), `roman_island_medium_02` (256), `roman_island_extralarge_02` (448), `roman_dlc01_island_continental_01` (768) |
| egypt (4) | `egypt_dlc_03_valley_deco_09` (256), `egypt_dlc_03_valley_large_05` (704), `egypt_island_quadrant_01_x0_y0` (960), `egypt_dlc_03_valley_sectorproject_01` (640) |

World sizes: 128, 192, 256, 320, 448, 512, 640, 704, 768, 960 (10 distinct). Bundles: campaign,
deco, pool, 3rdparty, dlc01, dlc03. The `WS` column is `Terrain/GridWidth × Terrain/UnitScale`
read from each island's own `rd3d.data`, and it equals the `.a7minfo` `MapSize` on all 14.

**15 Anno 1800 islands** — 8 pool roots, 6 world sizes:

| pool root | islands |
|---|---|
| `data/sessions/islands/pool/moderate` (5) | `moderate_s_01` (128), `moderate_m_01` (320), `moderate_l_01` (384), `moderate_d_01` (64), `moderate_3rdparty02_01` (128) |
| `data/sessions/islands/pool/colony01` (3) | `colony01_s_01` (192), `colony01_m_01` (320), `colony01_l_01` (320) |
| `data/dlc01/sessions/islands/pool` (2) | `moderate_3rdparty06_01` (128), `moderate_c_01` (768) |
| `data/dlc03/…`, `data/dlc06/…`, `data/dlc12/…`, `data/eoy21/…`, campaign (1 each) | `colony03_a01_01` (320), `colony02_m_02` (320), `colony01_m_07` (320), `ggj_l_01` (384), `campaign_moderate_player01_01` (320) |

World sizes: 64, 128, 192, 320, 384, 768 (6 distinct).

The sample is 14/145 (9.7 %) of the 117 islands and 15/301 (5.0 %) of the 1800 islands. It is not
weighted by anything except region, pool and size — it is not a random sample, and §6 shows the
spread rather than a single number.

### 1.2 Tools and commands

| step | command | coverage |
|---|---|---|
| both indexes, with `Flags` and byte location | `python -I %TEMP%\opencode\anno117\port\walk_index_flags.py <file_h.db\|file.db> <out.tsv>` — the walk of `tools/FileDbDiff/filedb_path_lookup.py::main`, plus `Flags/ArchiveFileIndex/Position/CompressedSize/UncompressedSize` | **452,477** 117 records (429,641 live), **1,048,916** 1800 records (442,067 live) |
| cross-check of the walk | `python -I tools\FileDbDiff\filedb_path_lookup.py --profile 1800 --grep assets.xml` vs the dump | agrees exactly: 13 records, 3 of them `Flags 8` — the count `05-CONFIG.md` §1.1 states |
| single-path resolution, both games | `python -I tools\FileDbDiff\filedb_path_lookup.py --profile {117,1800} "<path>"` | used for spot checks (`assets.xml`, `terra_01.xml`, `material_sets`, island members) |
| member bytes of a `.a7m` | `python -I %TEMP%\opencode\anno117\port\read_record.py <maindata> <index.tsv> "<bundle>\|rd3d.data" <out>` — seeks to the index record's `Position`, inflates `CompressedSize`, checks `UncompressedSize` | 30/30 members of the 15 1800 islands |
| byte-for-byte validation of that reader | `RdaConsole read "<game>" "<entry>" <out>` on one 117 `.cfg` and one 1800 `.prp`, md5 compared | **2/2 identical** (`324eed32…`, `fe652307…`) |
| 1800 documents decoded with the project's own FileDB reader | `RdaConsole filedb "<game>" "<bundle>.a7m" <dir>` | 15/15 islands, 30/30 members (the 1800 documents are FileDB v1/v2; the scratch v3 parser used for the 117 survey cannot read them) |
| 117 documents | `%TEMP%\opencode\anno117\islands\parse_filedb.py` over the already-extracted 145 `rd3d.data` and 35 `gamedata.data` | 145/145 and 35/35, as `04-ISLANDS.md` §0 records |
| chain resolution and target test | `python -I %TEMP%\opencode\anno117\port\analyze.py` → `rows.json`, `islands.json` | 9,666 rows |
| aggregation | `summary.py`, `facts.py`, `tables.py`, `export.py` | every number in this document |
| GUIDs | `guids.py`, `guid_names.py` | both `assets.xml` in full |

`RdaConsole read` cannot address an archive member (`<bundle>|rd3d.data` returns *not found*), which
is why the index record is used for members; the two paths were proved equivalent on 2/2 entries
above.

### 1.3 What "the reference chain" means here

It is the set of files `IslandSceneLoader.Load` actually resolves
(`src/IslandEditor.Sequence/IslandSceneLoader.cs`), not a guess about what an island "uses":

| step | code | what it yields |
|---|---|---|
| `PropGrid/FileNames` | `ReadPropGrid` :216-222 | the prop descriptor list (`.cfg` in 117, `.prp`/`.brp` in 1800) |
| each descriptor | `ReadPropResources` :271-402 | every `>value<` that starts with `data/`; `.psd`/`.tga`/`.dds`/image → `<stem>_<n>.dds` chain; `.rdm` → its embedded `data/…` strings, recursively (depth 2) |
| `Terrain/MaterialSetFileName` | `ReadMaterialSet` :521-549 | the material set; then each `<Material>/<FileName>` (and `ObjectFileName`), then each of `DiffuseFileName`/`HeightFileName`/`SpecFileName`/`NormalFileName` → `<stem>_<n>.dds` |
| `SessionSettings/GlobalAmbientName` | `ReadAmbient` :592-602 | `AmbientLocalFolder/<name>.xml` |
| `SessionSettings/VegetationPropSetName` | `ReadVegetation` :604-619 | the `prop_sets.xml` document, and the named `<PropSet>`'s `<Prop><FileName>` list |
| island page folder | `GameIsland.Open` :59-68 | `<bundle folder>/_gamedata/<island>/{tintmaps,meshes,normalmaps}/…` |
| map images | `ReadMapImages` :93-124 | `activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`, `mapimage*.png` |
| editor level | `EditorLevelFile.Report` | `<island>.a7me` |
| camera | `GamePathTable.CameraFile` | one per game (`config/game/camera.xml`), not per island |

Two details the resolver must have and which the measurement therefore had to reproduce:

* **`data/` ↔ `shared/` alternatives** (`GamePathTable.ArchiveAlternatives`). 117 splits content
  between `data/base/…` and `shared/base/…` — the `shared_configs.rda` population is 32,725 `.rdm`,
  6,696 `.bfg` and 6,687 `.cfg` (`05-CONFIG.md` §1) — so a `data/base/…` reference can resolve to
  `shared/base/…`. This matters for *source* resolution (a 117 mesh named in a `data/base/…`
  descriptor is often shipped under `shared/base/…`); as a *cross-game* rung it produced **0** hits,
  because 1800 has no `shared/` root and 117's shared tree is `shared/base/…`, which 1800 does not
  have either.
* **case-insensitivity.** A 1800 island's `GlobalAmbientName` is `Moderate_01` while the shipped
  file is `moderate_01.xml`; before the lookup was made case-insensitive 10 of 15 1800 islands
  appeared to have no ambient. There are **0 case collisions** in either index (117 and 1800), so a
  case-insensitive map is exact.

---

## 2. The mapping ladder used for the target test

Presence in the other game is decided in this order; the first hit wins and is recorded in the
`mapping` column. `source` is always the path the source game actually ships (after the viewer's own
resolution), never the raw string.

| # | mapping | rule | strength |
|---|---|---|---|
| 1 | `exact` | identical path | certain |
| 2 | `base-strip` | 117 `data/base/…` → `data/…`; 1800 `data/…` → `data/base/…` | certain |
| 3 | `shared-swap` | `data/` ↔ `shared/` on the candidate | certain |
| 4 | `folder-move` | the four moves `11-PATHS.md` measured on both installs: `graphics/effects/{sky,color_grading}` ↔ `graphics/library/ambient/{sky,color_grading}`, `graphics/effects/{water,noise}` ↔ `graphics/engine/{water,noise}` | certain (documented both sides) |
| 5 | `ext-swap` | same folder+stem, other extension: `.cfg`/`.prp`/`.brp`, `.psd`/`.tga`/`.dds`, `<stem>_0.dds` | strong |
| 6 | `basename` | same file name in any folder, best by trailing-segment agreement | weak alone |
| 7 | `stem-anywhere` | same stem, different extension, any folder (the `.prp` ↔ `.cfg` question) | weak alone |

The `tail` column of the CSV is the number of **trailing path segments the two paths share**. It is
the evidence behind "same asset moved" versus "same file name, different asset": `tail>=2` means the
file name *and* its folder agree; `tail=1` means only the name does. §3–§4 report them separately
because a `basename` hit is not proof.

**Which rungs actually fired** (9,666 rows, both directions): `folder-move` 120, `basename` 379,
`stem-anywhere` 54. `exact`, `base-strip`, `shared-swap` and `ext-swap` fired **0 times** — there is
no path, no `base`-prefix rewrite, no `shared` rewrite and no same-folder extension swap that maps a
reference from one game onto the other.

---

## 3. Results — 117 island ported to Anno 1800

**4,215 external references** (rows, 14 islands) + 98 bundle rows; **1,367 distinct** external
references.

| class | refs | source exact | source renamed | same path | tail>=3 | tail=2 | name only | absent |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `prop_descriptor` | 1010 | 1010 | 0 | 0 | 8 | 2 | 4 | 996 |
| `prop_mesh` | 922 | 141 | 781 | 0 | 3 | 4 | 0 | 915 |
| `prop_texture` | 1046 | 976 | 59 | 0 | 19 | 16 | 48 | 963 |
| `prop_other` | 10 | 10 | 0 | 0 | 6 | 0 | 0 | 4 |
| `material_set` | 14 | 14 | 0 | 0 | 0 | 0 | 0 | 14 |
| `material_document` | 277 | 277 | 0 | 0 | 0 | 0 | 0 | 277 |
| `material_texture` | 579 | 579 | 0 | 0 | 0 | 0 | 6 | 573 |
| `ambient` | 14 | 12 | 0 | 0 | 0 | 0 | 0 | 14 |
| `ambient_texture` | 44 | 44 | 0 | 0 | 0 | 0 | 0 | 44 |
| `prop_set` | 14 | 14 | 0 | 0 | 0 | 0 | 14 | 0 |
| `prop_set_prop` | 285 | 285 | 0 | 0 | 0 | 0 | 0 | 285 |
| **total** | **4215** | **3362** | **840** | **0** | **36** | **22** | **72** | **4085** |

* **Same path: 0 of 4,215.** No 117 reference string is a live path in Anno 1800. This is not an
  artefact of the ladder: `exact`, `base-strip` and `shared-swap` are all tried first and all miss
  (the 117 `base/` segment and the `shared/` root do not exist in 1800's tree).
* **In the target in any form: 130 rows (3.1 %); 42 of 1,367 distinct (3.1 %).** Of those, 58 rows
  (29 distinct) share at least two trailing segments with the target file — i.e. same name *and*
  folder, moved.
* **`source renamed` 840** is a property of 117 itself, not of the port: a 117 prop descriptor names
  its mesh as `.fbx` (`…/rdm/tree_beech_02_a.fbx`) and 117 ships `…/rdm/tree_beech_02_a.rdm` — the
  same stem with the shipped extension. 781 of the 922 prop-mesh references are that case
  (781 `.fbx`, 141 `.rdm`). The same holds for textures: 59 `.tga`/`.psd` references resolve to
  `<stem>_0.dds` (or to a `lodN` variant).
* **`prop_set` is the one file that "exists" by name**: 117 `data/base/config/engine/prop_sets.xml`
  → 1800 `data/config/engine/prop_sets/prop_sets.xml` (14/14 rows, name-only). The *set inside it*
  does not: see §5.

### 3.1 By path family — where the 3 % lives

| path family (source side) | refs | exists in 1800 | of which tail>=2 |
|---|---:|---:|---:|
| `data/base/graphics/roman` | 1062 | 9 (0.8 %) | 9 (0.8 %) |
| `data/dlc03/graphics` | 953 | 1 (0.1 %) | 0 (0.0 %) |
| `data/base/graphics/celtic` | 846 | 2 (0.2 %) | 2 (0.2 %) |
| `data/base/graphics/library` | 843 | 50 (5.9 %) | 40 (4.7 %) |
| `data/cdlc02/graphics` | 355 | 4 (1.1 %) | 4 (1.1 %) |
| `data/dlc01/graphics` | 72 | 0 (0.0 %) | 0 (0.0 %) |
| `data/base/graphics/engine` | 50 | **50 (100.0 %)** | 3 (6.0 %) |
| `data/base/config` | 28 | 14 (50.0 %) | 0 (0.0 %) |
| `data/graphics/props` | 5 | 0 (0.0 %) | 0 (0.0 %) |
| `data/dummy` | 1 | 0 (0.0 %) | 0 (0.0 %) |

The 100 % row is 5 distinct engine textures repeated across islands
(`default_model_mask_0.dds`, `default_height_0.dds`, `default_model_normal_0.dds`,
`default_model_transparent_diff_0.dds`, `clothripple01_1404_0.dds`) — 117 keeps them at
`data/base/graphics/engine/…`, 1800 ships them at `data/graphics/effects/…` (and
`…/effects/cloth/…`). Only 3 of the 50 rows also agree on the folder, because the folder *name*
changed (`engine` → `effects`). This is a systematic rename that `11-PATHS.md` does not list (it
lists the water/noise/sky/colour-grading moves, not this one) — **INFERRED** as a rule from the
5/5 name agreement plus the 50/50 presence.

The province families (`celtic`, `roman`, `dlc03/graphics` = egypt, `cdlc02`, `dlc01`) are ~0.1–1 %:
essentially the handful of coincidental name matches (`bush_01_diff_0.dds`,
`all_trees_atlas_diff_0.dds`, `tree_dead_stump_large02_diff_0.dds`). The one
`grass_01_norm_0.dds` hit is in the `library` row and lands in a `cdlc12` building folder — a
different asset with the same name.

---

## 4. Results — Anno 1800 island ported to Anno 117

**5,248 external references** (rows, 15 islands) + 105 bundle rows; **1,339 distinct** external
references.

| class | refs | source exact | source renamed | same path | tail>=3 | tail=2 | name only | absent |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `prop_descriptor` | 1293 | 1293 | 0 | 0 | 0 | 0 | 53 | 1240 |
| `prop_mesh` | 1009 | 1009 | 0 | 0 | 13 | 97 | 0 | 899 |
| `prop_texture` | 975 | 961 | 0 | 0 | 24 | 70 | 31 | 850 |
| `material_set` | 15 | 15 | 0 | 0 | 0 | 0 | 0 | 15 |
| `material_document` | 482 | 482 | 0 | 0 | 0 | 0 | 0 | 482 |
| `material_texture` | 1184 | 1184 | 0 | 0 | 0 | 0 | 0 | 1184 |
| `ambient` | 15 | 15 | 0 | 0 | 0 | 0 | 0 | 15 |
| `ambient_texture` | 145 | 130 | 0 | 0 | 90 | 30 | 0 | 25 |
| `prop_set` | 15 | 15 | 0 | 0 | 0 | 0 | 15 | 0 |
| `prop_set_prop` | 115 | 115 | 0 | 0 | 0 | 0 | 0 | 115 |
| **total** | **5248** | **5219** | **0** | **0** | **127** | **197** | **99** | **4825** |

* **Same path: 0 of 5,248**, for the same reason (117 has no `data/config/`, no
  `data/graphics/props/`).
* **In the target in any form: 423 rows (8.1 %); 84 of 1,339 distinct (6.3 %).** 324 rows
  (57 distinct) share ≥2 trailing segments.
* 120 of the 423 rows are the documented `folder-move` (sky panoramas and colour-grading LUTs).
* **`.prp` ↔ `.cfg` is real but rare**: 22 of 458 distinct 1800 descriptors have a 117 `.cfg` with
  the same stem — and they are exactly the shared library props:
  `data/graphics/props/terrain_props/rocks/rocks_pebbles/pebbles_01.prp` →
  `data/base/graphics/library/props/terrain_props/rocks/pebbles_01.cfg` (folder flattened),
  `data/graphics/props/decoration/ladder_01.prp` → `…/library/props/decoration/ladder_01.cfg`,
  `data/graphics/props/decoration/well_01.prp` → `…/library/props/ornamental/well_01.cfg`.
  The other 436 distinct descriptors (95 %) have no 117 file under any extension.

### 4.1 By path family

| path family (source side) | refs | exists in 117 | of which tail>=2 |
|---|---:|---:|---:|
| `data/graphics/props` | 3189 | 235 (7.4 %) | 188 (5.9 %) |
| `data/graphics/landscape` | 1398 | **0 (0.0 %)** | 0 (0.0 %) |
| `data/dlc06/graphics` | 227 | 7 (3.1 %) | 3 (1.3 %) |
| `data/graphics/effects` | 178 | **153 (86.0 %)** | 122 (68.5 %) |
| `data/dlc03/graphics` | 168 | 0 (0.0 %) | 0 (0.0 %) |
| `data/config` | 44 | 15 (34.1 %) | 0 (0.0 %) |
| `data/graphics/campaign` | 19 | 0 (0.0 %) | 0 (0.0 %) |
| `data/dlc01/graphics` | 12 | 4 (33.3 %) | 2 (16.7 %) |
| `data/graphics/shared_textures` | 9 | 9 (100.0 %) | 9 (100.0 %) |
| `data/graphics/buildings` | 3 | 0 (0.0 %) | 0 (0.0 %) |
| `data/dlc03/config` | 1 | 0 (0.0 %) | 0 (0.0 %) |

`data/graphics/landscape` is 1,398 references — the whole terrain material layer (material set,
material documents, their 4 textures each) — and **not one of them exists in 117**. That single row
is most of the difference between 8 % and 100 %.

---

## 5. Missing by class — can a mechanical substitution be made?

"Mechanical" here means: a rule that needs no new art, only a rename. Verdicts are per class, and
each is measured, not assumed.

| class | source population (distinct) | verdict | evidence |
|---|---|---|---|
| `prop_descriptor` | 117 424 (`.cfg`), 1800 458 (`.prp`/`.brp`) | **partial, ~5 %** | 1800→117: 22 distinct by `.prp`→`.cfg` same stem, all under `library/props`; 117→1800: 10 distinct, of which 1 is a `.cfg`→`.brp` (`wood_log_pile_04`). No rule exists for the rest. The descriptor *schemas* are the subject of [13-PROP-DESCRIPTOR.md](ANNO117-13-PROP-DESCRIPTOR.md); this row is only about paths. |
| `prop_mesh` | 117 304, 1800 290 | **partial, ~2 %** | 117→1800: 4 distinct shared (`wood_log_pile_0{2,3,4}.rdm`, `palm_bush_02.rdm`); 1800→117: 28 distinct (pebbles, ladder, well, barrel, cloth bundles, palm trees, haystack, iron bar, stool). All by name; the folder changes (`props/storage/rdm/` → `library/props/storage/rdm/` or `shared/…`). |
| `prop_texture` | 117 377, 1800 175 | **partial, ~6 % / ~14 %** | 117→1800: 22 distinct; 1800→117: 24 distinct. Mostly `prop_atlas_4k_*`, `default_*` engine maps, `grass_01_norm_0.dds`, `bush_01_*`. The `.psd`→`_0.dds` mip-chain rule is mechanical and works *inside* each game (117: 976 exact + 59 renamed of 1,046; 1800: 961 of 975). |
| `material_set` | 117 6, 1800 5 | **no** | 117 sample: `celtic_materialset_01`, `celtic_materialset_02`, `celtic_materialset_02_voada`, `roman_materialset_02`, `roman_materialset_02_volcanic` (dlc01), `egypt_materialset_01` (dlc03). 1800 sample: `terra_01`, `terra_01_st`, `south_america_01`, `arctic_01` (dlc03), `colony02_01`. Zero name overlap; the folders differ (`graphics/library/environment/material_sets/` vs `config/engine/material_sets/`). |
| `material_document` | 117 77, 1800 115 | **no** | 117 `beach_01.xml`, `mud_01_darker_wet_dummy.xml`, `grass_01_b_light.xml`; 1800 `m_beach_01.xml`, `s_beach_02.xml`, `c_gravle_01.xml`, `a_beach_02.xml` under `graphics/landscape/terrain/{moderate,terra,arctic,…}`. 0/115 distinct match. A prefix rule (`a_`/`c_`/`m_`/`s_` = arctic/colony/moderate/south-america) would recover some — **INFERRED, not implemented, not counted**. |
| `material_texture` | 117 148, 1800 287 | **no** | 1 of 148 coincidental (`grass_01_norm_0.dds` in a `cdlc12` building folder); 0 of 287 in the 1800→117 direction. The 117 set is a different grass/beach/mud family. |
| `ambient` | 117 4, 1800 5 | **no** | 117: `amb_roman_01`, `amb_celtic_01`, `amb_egypt_01`, `pbr_wetlands_rain_light_cold_02` (the last ships nowhere, `04-ISLANDS.md` §6.4). 1800: `Moderate_01`, `Moderate_01_warm`, `south_america_caribic_01`, `DLC03_01`, `Colony_02`. Zero overlap, different folders, and the document schema differs (physical atmosphere vs time-of-day graphs, `05-CONFIG.md` §6.2). |
| `ambient_texture` | 117 7, 1800 12 | **partial, 1800→117 only** | 9 of 12 distinct 1800 ambient textures exist in 117 by the documented folder move (`effects/sky/daytimes/panorama_*`, `skybox_earth2048_0{1,4}*`). The 117 LUTs (`lut_unique/roman_01_hdr.exr`, `cloud_unique/roman/roman_01.png`, celtic/egypt equivalents) have no 1800 file. |
| `prop_set` | 1 file per game | **file yes, set no** | The document exists in both (`data/base/config/engine/prop_sets.xml` ↔ `data/config/engine/prop_sets/prop_sets.xml`) but 117's set names are `ls_heartlands_01`, `ls_wetlands_01`, `ls_egypt_01`, … and 1800's are `Moderate`, `Colony`, `Arctic`, `Colony02`, `ls_si_test_01`, … Only `Default`, `Debug`, `None` are shared (`05-CONFIG.md` §6.5). Every sampled 117 island names an `ls_*` set; every 1800 island names `Moderate`/`Colony`/`Arctic`/`Colony02` or none. |
| `prop_set_prop` | 117 65, 1800 39 | **no** | 0 of 65 and 0 of 39. Follows from the set names. |
| `camera` | 1 file per game | **file yes, presets no** | `config/game/camera.xml` exists in both (117: 8,456 B / 33 presets, 1800: 6,563 B / 27 presets, `05-CONFIG.md` §6.6). The file is not island-scoped, so it is not a per-island reference; no island names a preset. |
| bundle: `tint_page`, `mesh_page`, `height_page`, `map_image`, `editor_level` | 13,612 + 4,678 + 9,422 + 38 + 10 files (117 sample) | **carried** | These are files in the island's own folder. They are not looked up in the target at all — they move with the island. See §8. |

---

## 6. Per-island distribution

"refs" = external references; "in target" = any mapping; "%" = in target / refs; "bundle files" =
the island's own pages + map images + `.a7me` that travel with it.

**117 → 1800**

| island | WS | props | refs | source ok | in target | % | bundle files |
|---|---:|---:|---:|---:|---:|---:|---:|
| `celtic_island_campaign_deco_01` | 128 | 4 | 85 | 84 | 2 | 2.4 % | 186 |
| `celtic_island_deco_01` | 128 | 24 | 154 | 153 | 4 | 2.6 % | 185 |
| `celtic_island_medium_01` | 256 | 64 | 267 | 267 | 7 | 2.6 % | 581 |
| `celtic_island_campaign_player_02` | 512 | 58 | 265 | 264 | 5 | 1.9 % | 2007 |
| `celtic_island_large_01` | 512 | 78 | 298 | 295 | 9 | 3.0 % | 1661 |
| `celtic_island_3rdparty_pirate_01` | 320 | 85 | 329 | 327 | 24 | 7.3 % | 780 |
| `roman_island_small_02` | 192 | 60 | 254 | 253 | 13 | 5.1 % | 269 |
| `roman_island_medium_02` | 256 | 65 | 275 | 275 | 10 | 3.6 % | 507 |
| `roman_island_extralarge_02` | 448 | 74 | 300 | 299 | 5 | 1.7 % | 1367 |
| `roman_dlc01_island_continental_01` | 768 | 124 | 457 | 455 | 17 | 3.7 % | 5503 |
| `egypt_dlc_03_valley_deco_09` | 256 | 43 | 255 | 255 | 6 | 2.4 % | 432 |
| `egypt_dlc_03_valley_large_05` | 704 | 134 | 489 | 488 | 12 | 2.5 % | 1881 |
| `egypt_island_quadrant_01_x0_y0` | 960 | 108 | 426 | 426 | 10 | 2.3 % | 9764 |
| `egypt_dlc_03_valley_sectorproject_01` | 640 | 83 | 361 | 361 | 6 | 1.7 % | 2637 |

min 1.7 % · median **2.5 %** · max 7.3 % (n = 14). The two 5 %+ islands are not a size effect: they
are `celtic_island_3rdparty_pirate_01` and `roman_island_small_02`, which use more of the shared
`library` props (waterfalls, wood piles, decals) than the pool islands do.

**1800 → 117**

| island | WS | props | refs | source ok | in target | % | bundle files |
|---|---:|---:|---:|---:|---:|---:|---:|
| `moderate_s_01` | 128 | 62 | 274 | 272 | 22 | 8.0 % | 170 |
| `moderate_m_01` | 320 | 80 | 319 | 317 | 28 | 8.8 % | 755 |
| `moderate_l_01` | 384 | 71 | 315 | 313 | 23 | 7.3 % | 1111 |
| `moderate_d_01` | 64 | 23 | 219 | 217 | 9 | 4.1 % | 48 |
| `moderate_3rdparty02_01` | 128 | 96 | 360 | 358 | 41 | 11.4 % | 184 |
| `colony01_s_01` | 192 | 58 | 295 | 293 | 26 | 8.8 % | 247 |
| `colony01_m_01` | 320 | 81 | 345 | 343 | 27 | 7.8 % | 799 |
| `colony01_l_01` | 320 | 89 | 356 | 354 | 26 | 7.3 % | 985 |
| `moderate_3rdparty06_01` | 128 | 99 | 401 | 399 | 37 | 9.2 % | 173 |
| `moderate_c_01` | 768 | 115 | 426 | 424 | 36 | 8.5 % | 5499 |
| `colony03_a01_01` | 320 | 42 | 258 | 257 | 18 | 7.0 % | 581 |
| `colony02_m_02` | 320 | 55 | 262 | 260 | 26 | 9.9 % | 700 |
| `colony01_m_07` | 320 | 102 | 391 | 389 | 27 | 6.9 % | 678 |
| `ggj_l_01` | 384 | 226 | 660 | 658 | 55 | 8.3 % | 1278 |
| `campaign_moderate_player01_01` | 320 | 94 | 367 | 365 | 22 | 6.0 % | 996 |

min 4.1 % · median **8.0 %** · max 11.4 % (n = 15). The spread is much narrower than the 117 side
because the 1800 pool islands all draw on the same shared prop library.

---

## 7. The GUID question

The premise needs correcting before it can be answered. **An island's prop placements do not carry
GUIDs.** `PropGrid/Instances` stores one `Index` per instance into `PropGrid/FileNames`, and the
index is in range on the four islands checked — `celtic_island_campaign_deco_01`: 4 file names, 306
instances, index 0..3; `celtic_island_deco_01`: 24 / 266 / 0..23; `roman_island_campaign_calidus_01`:
23 / 136 / 0..22; `roman_island_deco_01`: 43 / 237 / 0..42. This is the same in both games and is
what `IslandSceneLoader.ReadPropGrid` reads. GUID-bearing placements live in `gamedata.data`, one
level up from the viewer's prop grid.

**GUID formats.** Both games use plain integers in `<GUID>`, not UUIDs:

| | 117 | 1800 |
|---|---:|---:|
| `<GUID>` elements in `assets.xml` | 47,220 | 103,900 |
| distinct values | 42,443 | 98,343 |
| `<Asset>` records carrying a GUID | 42,356 | 96,094 |
| min / max | 34 / 2,101,190,451 | 7 / 2,144,842,823 |

(The element count exceeds the record count because nested `<Asset>` references inside `<Values>`
also carry a `<GUID>` — `05-CONFIG.md` §4.1 counts 10,635 nested `<Asset>` elements in 117.)

**Overlap between the two `assets.xml`.** 1,584 GUID values exist in both files (3.7 % of 117's
42,443, 1.6 % of 1800's 98,343). **1,417 of the 1,584 have the identical record `<Name>` in both
games**, which makes them carried-over assets rather than numeric coincidences:

```
1001475   BezierPath        BezierPath
102416    AudioSpots        Spot_Cliff
102436    Herd              Herd Donkey
102439    Herd              Herd Panther
102444    Flock             FishFlock Small
1001608   River             River
102547    VisualObject      ornamental_flag
100504    PositionMarker    ShipSellPositionMarker
```

**100-GUID sample per direction** (seeded `random.Random(117)`, sample in
`guid-samples.tsv`):

| direction | sample | also in the other `assets.xml` |
|---|---:|---:|
| 117 `assets.xml` → 1800 | 100 | **4** |
| 1800 `assets.xml` → 117 | 100 | **4** |

consistent with the 3.7 % / 1.6 % population rates.

**The island side is the interesting part.**

* 1800: the 15 sampled islands' `gamedata.data` carry **13,346 `<guid>` elements, 544 distinct**.
  **544 of 544 (100 %) are in the 1800 `assets.xml`** — so those really are asset GUIDs. **58
  (10.7 %) are also in the 117 `assets.xml`, and all 58 have the same asset `<Name>` in both**
  (`BezierPath`, `River`, `Herd Donkey`, `FishFlock Small`, `ornamental_flag`, …). A 100-GUID sample
  of the island-side set gives 13 in 117 — again consistent.
* 117: the 35 extracted `gamedata.data` carry only **23 guid-valued attributes, 4 distinct 4-byte
  values** (`SeasonGUID` 150490/150491, one area-wall edge `guid` 79917, one `EditorSessionGUID`).
  These are internal object ids, not asset references: 4 of 4 happen to fall in the 117 asset range
  and 0 of 4 are in 1800.

So: **a 1800 island's placements are ~11 % portable by GUID** (and 100 % of them resolve in their
own game); a 117 island's `gamedata` exposes no asset GUIDs at all through this chain, so there is
nothing to match.

---

## 8. What travels with the island

These are files in the island's own folder, not references into a shared tree. They are counted
separately and marked `carried` in the CSV.

| class | 117 sample | 1800 sample |
|---|---:|---:|
| tint pages (`_gamedata/<name>/tintmaps/**/*.dds`) | 13,612 | 7,004 |
| height pages (`normalmaps/**/*.ctt`) | 9,422 | 4,816 |
| mesh pages (`meshes/**/*.tmc`) | 4,678 | 2,324 |
| map images (`activemapimage.png`, `gamemapimage_0.dds`, `mapimage_0.dds`) | 38 of 42 | 45 of 45 |
| editor level (`.a7me`) | 10 of 14 | 15 of 15 |

The 4 missing map-image sets and 4 missing `.a7me` are the same four egypt islands — the known
dangling `MapSource` of `04-ISLANDS.md` §1.3, not a port problem. Page counts are files, not rows;
the CSV keeps one row per class per island with the count in `note`.

**Consequence for the port:** the terrain (geometry, heights, tint) is 100 % portable because it is
the island. The *look* is not, because it is produced by material sets, ambients and props that do
not exist on the other side.

---

## 9. The four findings worth acting on

1. **The 117 `base/` segment and the `shared/` root are the whole reason nothing matches by path.**
   117 = `data/base/graphics/<region>/environment/props/…`; 1800 = `data/graphics/props/…`. A port
   needs a *content* mapping, not a prefix rewrite: `exact` and `base-strip` together matched 0 of
   9,463 references. `11-PATHS.md`'s four documented folder moves are the only path rules that pay
   off (120 rows, all 1800→117 sky/LUT).

2. **117's `graphics/library` and `graphics/engine` are 1800's asset library.** 5.9 % of
   `graphics/library` and 100 % of `graphics/engine` exist in 1800; 0.1–0.8 % of the three province
   families do. This is the only predictable porting seam: whatever 117 kept from 1800 is under
   `library/` or `engine/`, and it is where a mechanical mapping is worth building.

3. **The `.cfg` ↔ `.prp` rename is not a rule.** It holds for 22 of 458 distinct 1800 descriptors
   (4.8 %) and 1 of 424 117 ones (0.2 %) — and in every hit the *folder* also changed
   (`props/<group>/x.prp` → `library/props/<group>/x.cfg`, or `shared/…`). A port that renames
   extensions without remapping folders finds nothing.

4. **A 117 prop descriptor names its mesh as `.fbx`, and 117 ships `.rdm`.** 781 of 922 prop-mesh
   references (85 %) are that rename, resolved *inside* 117 by stem; the other 141 already name
   `.rdm`. Any port must apply it first, or 85 % of the 117 mesh references look missing when they
   are present. Population-wide, [13-PROP-DESCRIPTOR.md](ANNO117-13-PROP-DESCRIPTOR.md) §7 measures the same
   rule on all 626 distinct mesh values: 481 are `.fbx`, and **479 of the 481 have a same-stem
   `.rdm`** (the 2 exceptions are outside this sample).

Also measured, and worth knowing: the 1800 index contains **606,849 `Flags 8` tombstone records**
against 442,067 live ones (58 %), so a presence test that ignores `Flags` over-reports the 1800 side
by more than a factor of two. The walk reproduces `05-CONFIG.md`'s `assets.xml` count exactly
(13 records, 3 tombstones), which is the check that the flags are being read correctly.

---

## 10. What is not established

| question | status |
|---|---|
| whether a 117 island *renders* in the 1800 viewer after a mechanical rename | not tested — no frame was rendered, no device created (same limit as `04-ISLANDS.md` §6.5) |
| whether the 117 `material_document` prefix rule (`m_beach_01.xml` ↔ `beach_01.xml`) is real | **INFERRED** from 4 name pairs (`a_`, `c_`, `m_`, `s_`); not counted, not implemented |
| whether `data/base/graphics/engine/*` ↔ `data/graphics/effects/*` is a rule or 5 coincidences | **INFERRED**: 5/5 distinct names present, 50/50 rows; no shipped document states the move |
| the `basename`-only band (72 rows 117→1800, 99 rows 1800→117) | not proof of the same asset; kept in the CSV with `tail=1` so a consumer can drop it |
| what a 117 prop's `.fbx` name means | 781 of 922 prop-mesh references name `.fbx` and every one has a same-stem `.rdm`; the other 141 already name `.rdm`. The `.fbx` is an authoring path; whether the engine also reads the `.ifo`/`.bfg` beside it is `UNKNOWN` |
| whether `assets.xml` GUIDs are *semantically* stable across the two games (same number, same template, different balance) | 1,417 share name and GUID; template equality was not compared record by record |
| the 4-byte `guid` in 117's area-wall graph (79,917) | value is in the 117 asset range; what it names is `UNKNOWN` |
| the port cost of the 56 egypt islands' missing `.a7me` | they ship none in 117 itself, so there is nothing to port — but the viewer prints `not shipped for this island` |
| 1800's 606,849 tombstones — why the index keeps them | out of scope; the `Flags` semantics are the shipped reader's (`RdaFileSystem.Merge` drops `entry.IsDeleted`) |

---

## 11. Evidence index

`%TEMP%\opencode\anno117\port\`:

| artifact | what it holds |
|---|---|
| `walk_index_flags.py`, `index117.tsv`, `index1800.tsv` | every index record with `Flags`, archive, `Position`, `CompressedSize`, `UncompressedSize` |
| `read_record.py` | index-record extractor (validated against `RdaConsole read`, 2/2 md5-identical) |
| `extract1800.py`, `bin1800/` | 30/30 members of the 15 sampled 1800 islands |
| `filedb1800.py`, `xml1800/` | `RdaConsole filedb` XML for the same 15 islands |
| `paths.py` | the two indexes as case-insensitive path sets; the source resolver and the target ladder |
| `analyze.py`, `rows.json`, `islands.json` | the chain walk and both verdicts, 9,666 rows |
| `summary.py`, `facts.py`, `tables.py`, `export.py` | every table and number in this document |
| `guids.py`, `guid_names.py`, `guid-summary.txt`, `guid-samples.tsv` | the GUID census, the two 100-GUID samples, and the name comparison behind the 1,417 |
| `validate/` | the two files used for the `RdaConsole read` cross-check |
| `analyze.log` | the per-island run log |
