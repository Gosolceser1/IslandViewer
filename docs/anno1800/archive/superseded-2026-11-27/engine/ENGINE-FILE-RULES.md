# Engine file rules — the map, without extracting anything

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-02 (mtime)
Supersedes: -        Superseded by: -

This is the engine's file map as the shipped data defines it: which classes of file
exist, where they live, and which field names the file to read. Everything below was
read from `maindata\file.db` (the engine's own index) or from the shipped documents
themselves — no asset was extracted to produce this.

## 1. The one rule that resolves everything

```
virtual path  ->  file.db record  ->  (ArchiveFileIndex, Position, CompressedSize,
                                       UncompressedSize, Flags, ResidentBufferIndex)
              ->  archive at Position, CompressedSize bytes
              ->  zlib if Flags & 1, resident slice if Flags & 4
```

Every other rule in this document only decides **which path string** to ask for.

Measured: 442,067 live paths, 606,849 tombstones, 38 archives, 5,278 memory-resident
records, 4 embedded resident buffers.

## 2. The file classes (measured)

| Class | Path | Count | Size |
|---|---|---:|---:|
| Asset definitions | `data/config/export/main/asset/*.xml` | 8 | 515 MB |
| Game config | `data/config/game/*.xml` | 2 | — |
| Engine settings | `data/config/engine/enginesettings/*.xml` | 2 | — |
| Ambient areas (per island) | `data/config/engine/ambientsettings/local/*.xml` | **89** | — |
| Ambient areas (global) | `data/config/engine/ambientsettings/global/*.xml` | 27 | — |
| Terrain material sets | `data/config/engine/material_sets/*.xml` | **19** | — |
| Prop sets | `data/config/engine/prop_sets/prop_sets.xml` | 1 | 62 KB |
| Other engine config | `data/config/engine/**` | 140 | — |
| Island bundles | `data/sessions/islands/pool/**/*.a7m` | 127 | 214 MB |
| Island bundles (DLC) | `data/dlc*/**/*.a7m` | 152 | 154 MB |
| Object configs | `data/graphics/**/*.cfg` | 3,360 | 46 MB |
| Props | `data/graphics/**/*.prp` | 1,525 | 1 MB |
| Animations | `data/graphics/**/*.rdm` | 10,104 | 617 MB |
| Geometry | `data/graphics/**/*.bfg` | 3,315 | 87 MB |
| Object info | `data/graphics/**/*.ifo` | 4,366 | 17 MB |
| Terrain chunk meshes | `data/**/*.tmc` | 26,339 | 2.5 GB |
| Terrain height mips | `data/**/*.ctt` | 52,547 | 3.4 GB |
| Particle systems | `data/**/*.rdp` | 307 | 52 MB |
| Textures | `data/**/*.dds` | 160,374 | 37 GB |
| Shaders | `data/shaders/**` | 57,000 | — |
| Sound | `data/sound/**` | 71,259 | 5.4 GB |

`data/` by top folder: `sessions` 85,252 · `sound` 71,259 · `shaders` 57,000 ·
`graphics` 50,897 · `ui` 43,005 · `dlc06` 26,072 · `dlc12` 24,888 · `dlc03` 20,641.

## 3. Which field names which file

| Context | Field that decides the path | Rule | Evidence |
|---|---|---|---|
| Island ambient | the island's ambient name (`GlobalAmbientName` in its gamedata / ambient block) | `data/config/engine/ambientsettings/local/<name>.xml` | 301/301 islands resolve to their own file, 0 fallbacks (earlier audit) |
| Island terrain materials | the island/session's material-set name | `data/config/engine/material_sets/<name>.xml` | 19 files; see the dev/test note below |
| Props | the prop-set name | `data/config/engine/prop_sets/prop_sets.xml` (single root list) | one file only |
| Camera | fixed | `data/config/game/camera.xml` | boot literal, `0x50E0330` |
| Island bundle | island id + region | `data/sessions/islands/pool/<region>/<island>/<island>.a7m` | 279 bundles, `LoadIsland` log line |
| Island contents | inside the bundle (RDA 2.2) | `gamedata.data`, `rd3d.data` | format spec + log `…a7m|rd3d.data` |
| Object model | the `.cfg` names its parts | `<part>.prp`, `<part>.rdm`, `<part>.bfg`, `<part>.ifo` next to it | editor resolution, 0 misses |
| Terrain | the island's chunk coordinates | `<chunk>.tmc`, `<chunk>.ctt` | page pass reads 26 + 63 pages per island |
| Sound | language + event | `data/sound/generatedsoundbanks/windows/<lang>/*.bnk` + `.wem` | 59 banks, 70,997 `.wem`, per language |

## 4. The material-set trap

`data/config/engine/material_sets/` holds 19 files, and **most are developer leftovers**:

```
terra_01.xml                     <- Old World (the real one)
south_america_01.xml             <- New World
colony02_01.xml                  <- Africa
arctic_01_test.xml               <- Arctic (still named "_test")
andre_wip.xml  a_test_01_bjoern.xml  a_test_rolf.xml  p_test_01.xml
splatting_test_01.xml  terra_01_johannes_test.xml  terra_01_old.xml
terra_01_rolf_test.xml  terra_01_grit_test_01.xml  terra_01_campaign_uncle.xml
terra_01_reu_michael.xml  terra_01_st.xml  southamerica_test.xml
colony02_01_storyisland_03.xml  colony_02_dlc10_scenario02.xml
```

A name-based guess would pick a test set. The only correct rule is the one the engine
uses: **take the name from the island/session data**, never from the file list.

## 5. What is proven by the binary, and what is proven by the data

| Rule | Proven by |
|---|---|
| path → archive/offset/size/flags | `file.db` bytes + `CFileTree_Load` / `CFileIO_LoadAndHash` |
| boot order of the global configs | call sites in `boot_load_index_checksum_config` |
| island bundle contents | `LoadIsland` log line + RDA 2.2 / FileDB specs |
| ambient name → file | 301/301 island resolution, 0 fallbacks |
| material set / prop set / camera names | shipped fields (data-side), engine-side order still being traced |
| object part resolution | editor resolution, 0 misses across 1,300 reads |

## 6. Why this removes the manual hunting

Every path in this map is a **field in a shipped document**, and every field is read
through the same `file.db` rule. There is no per-island list to maintain and no
"known file" table to curate: change the island, the fields change, the paths follow.

The remaining unknown is not *which* file — it is *what the engine does with it*
(assembly, simulation, rendering). That is the part the Ghidra tracing covers, and it
is a different problem from the map above.
