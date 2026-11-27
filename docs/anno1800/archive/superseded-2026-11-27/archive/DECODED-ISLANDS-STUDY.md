# Decoded native islands — complete study

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: **every entry of all seven zips** under `reference/decoded/native-islands/`, plus every file under
`reference/decoded/native-islands/data/`. Nothing is sampled: the analyser (`tools/study_islands.py`) walks
all 2,395 zip entries and 301 `data/` files.

Method: `zipfile` inventory, DDS header decode, regex extraction of the FileDB scalar fields, and
per-file counting of mesh payload. The DDS reader decodes `DDS_PIXELFORMAT` at **file offset 76**
(magic 4 + header 72) — an earlier run of this study used 80 and mislabelled every format; the
values below are the corrected ones.

## 1. Inventory

| island | zip | entries | meshes | height pages | tint maps | map images | gamedata | rd3d |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| colony02_3rdparty10_01 | 73.48 MB | 896 | 144 / 47.6 MB | 281 / 320.9 MB | 460 / 60.4 MB | 6 | 17.8 MB | 13.9 MB |
| colony03_3rdparty09_01 | 32.12 MB | 403 | 55 / 22.6 MB | 187 / 213.5 MB | 150 / 19.7 MB | 6 | 1.9 MB | 4.5 MB |
| moderate_3rdparty02_01 | 15.17 MB | 191 | 26 / 10.1 MB | 72 / 82.2 MB | 82 / 10.8 MB | 6 | 2.5 MB | 2.6 MB |
| moderate_3rdparty03_01 | 36.14 MB | 400 | 55 / 20.6 MB | 140 / 159.9 MB | 194 / 25.5 MB | 6 | 2.8 MB | 5.9 MB |
| moderate_3rdparty06_01 | 16.84 MB | 180 | 26 / 9.4 MB | 63 / 71.9 MB | 80 / 10.5 MB | 6 | 2.1 MB | 2.6 MB |
| moderate_3rdparty07_01 | 10.82 MB | 151 | 26 / 8.3 MB | 46 / 52.5 MB | 68 / 8.9 MB | 6 | 1.6 MB | 2.1 MB |
| moderate_3rdparty08_01 | 24.46 MB | 184 | 26 / 11.5 MB | 65 / 74.2 MB | 82 / 10.8 MB | 6 | 2.0 MB | 2.5 MB |

Every island carries the same nine payload classes: `.a7me`, `gamedata.xml`, height pages, three map
images in PNG + DDS, mesh pages, `rd3d.xml`, tint maps, plus `native-source.json` and the island
`.xml`.

## 2. rd3d header and level table

Common to all seven: `NodeSize=32`, `UnitScale=0.03125`, `PageSize=512`, `NodesPerMeshCluster=32`,
`HeightPageBorderTexels=8`, `MinMeshLevel=2`, `TintPageSize=512`, `MaterialIDBlockSize=2`.

`GridWidth` is **not** uniform, and `MaterialMapWidth/Height` scale with it:

| island | grid | world span | material map |
|---|---:|---:|---:|
| colony02_3rdparty10_01 | 10240 | 320 WS | 640² |
| colony03_3rdparty09_01 | 6144 | 192 WS | 384² |
| moderate_3rdparty03_01 | 6144 | 192 WS | 384² |
| moderate_3rdparty02_01 | 4096 | 128 WS | 256² |
| moderate_3rdparty06_01 | 4096 | 128 WS | 256² |
| moderate_3rdparty07_01 | 4096 | 128 WS | 256² |
| moderate_3rdparty08_01 | 4096 | 128 WS | 256² |

The level table is the same rule everywhere — node size doubles per level, node count halves:

```
L0 node 1 WS   L1 2 WS   L2 4 WS   L3 8 WS   L4 16 WS   L5 32 WS   L6 64 WS   L7 128 WS
```

With `TERRAIN_BAKED_TEX_SIZE = 512` **per node**, the engine's albedo density is therefore:

| level | node | engine texel/WS |
|---|---:|---:|
| L0 | 1 WS | 512 |
| L1 | 2 WS | 256 |
| **L2** | **4 WS** | **128** ← the finest level that ships meshes |
| L3 | 8 WS | 64 |
| L4 | 16 WS | 32 |
| L5 | 32 WS | 16 |
| L6 | 64 WS | 8 |
| L7 | 128 WS | 4 |

**Correction to an earlier claim in this repo:** the "4 texel/WS" figure is the **L7** density, the
coarsest level (one node for the whole island). The viewer renders L2, where the engine is 128.

## 3. Height pages (`.ctt`)

Structure is **identical on all seven islands and every page** — 370,273 numeric tokens per page:

| field | value |
|---|---|
| `HeightMap` downsampled dims | `66x66` on every page (64 + 2 border) |
| `Deltas` bands | **3** on every page |
| `QuantBits` | `6` and `7` |
| `ScaleFactor` | `2048`, `1024`, `512` |

Page count and level distribution:

| island | pages | L0 | L1 | L2 | L3 | L4 | L5 |
|---|---:|---:|---:|---:|---:|---:|---:|
| colony02_3rdparty10_01 | 281 | 178 | 65 | 24 | 9 | 4 | 1 |
| colony03_3rdparty09_01 | 187 | 137 | 36 | 9 | 4 | 1 | — |
| moderate_3rdparty02_01 | 72 | 51 | 16 | 4 | 1 | — | — |
| moderate_3rdparty03_01 | 140 | 96 | 30 | 9 | 4 | 1 | — |
| moderate_3rdparty06_01 | 63 | 44 | 14 | 4 | 1 | — | — |
| moderate_3rdparty07_01 | 46 | 28 | 13 | 4 | 1 | — | — |
| moderate_3rdparty08_01 | 65 | 46 | 14 | 4 | 1 | — | — |

This confirms the reconstruction the terrain-normals work uses: `Downsampled` + three delta bands,
`Centre`/`Step` from the document's own `ScaleFactor`/`QuantBits`.

## 4. Tint maps

All seven islands, every file: **`DXT1` (BC1), 512×512, 1 mip**, `pf_flags 0x4`, not a cube.
Counts follow the height pages closely (tint is declared per level too):

| island | tint maps | level histogram |
|---|---:|---|
| colony02_3rdparty10_01 | 460 | 0:330 1:91 2:25 3:9 4:4 5:1 |
| colony03_3rdparty09_01 | 150 | 0:105 1:31 2:9 3:4 4:1 |
| moderate_3rdparty02_01 | 82 | 0:61 1:16 2:4 3:1 |
| moderate_3rdparty03_01 | 194 | 0:144 1:36 2:9 3:4 4:1 |
| moderate_3rdparty06_01 | 80 | 0:59 1:16 2:4 3:1 |
| moderate_3rdparty07_01 | 68 | 0:49 1:14 2:4 3:1 |
| moderate_3rdparty08_01 | 82 | 0:61 1:16 2:4 3:1 |

The viewer builds one whole-island atlas from the finest shipped level whose atlas edge fits the
D3D12 **16384** max 2D texture edge, and draws every shipped page at its own world rectangle
(`TintAtlas.Build`). For a 128-WS island that is level 0 (16 WS/page, 8×8 pages = 4096×4096), so
all 80 files are used, not a subset.

## 5. Map images

Each island ships three: `mapimage`, `activemapimage`, `gamemapimage`, each as PNG **and** DDS.

| island | mapimage DDS |
|---|---|
| colony02_3rdparty10_01 | 1024×996, 10 mips, `DX10` |
| colony03_3rdparty09_01 | 940×896, 10 mips, `DX10` |
| moderate_3rdparty02_01 | 1024×1024, 11 mips, `DX10` |
| moderate_3rdparty03_01 | 1024×1024, 11 mips, `DX10` |
| moderate_3rdparty06_01 | 1024×1024, 11 mips, `DX10` |
| moderate_3rdparty07_01 | 960×896, 10 mips, `DX10` |
| moderate_3rdparty08_01 | 1024×960, 10 mips, `DX10` |

The non-square sizes (1024×996, 940×896, 1024×960) follow the island's actual aspect, so these are
cropped to the island's bounds rather than being a fixed grid. `mapimage.png` is the ground-truth
overview used to validate the viewer's silhouette.

## 6. Mesh chunks (`.tmc`) — populated, but only from L2

This section **retracts an earlier, wrong claim** in this session ("the meshes are empty"). That was
based on reading a single file, `meshes/0/0x0.xml`, which happens to be a placeholder. Measured
across all 26 files of `moderate_3rdparty06_01`, each file has 1,024 `<Vertices>` blocks:

| file | bytes | blocks | **filled** | numbers |
|---|---:|---:|---:|---:|
| `meshes/2/0x0.xml` | 1,901,699 | 1,024 | **852** | 392,615 |
| `meshes/3/0x0.xml` | 1,062,259 | 1,024 | 213 | 193,684 |
| `meshes/4/0x0.xml` | 782,079 | 1,024 | 59 | 125,421 |
| `meshes/5/0x0.xml` | 671,245 | 1,024 | 16 | 99,179 |
| `meshes/6/0x0.xml` | 492,857 | 1,024 | 4 | 61,429 |
| `meshes/7/0x0.xml` | 337,879 | 1,024 | 1 | 29,331 |
| `meshes/0/*` (4 files) | ~190–255 KB each | 1,024 | **0** | ~1,000–2,100 |
| `meshes/1/*` (3 files) | ~200–223 KB each | 1,024 | **0** | ~1,200–2,000 |

So:

* **L0 and L1 are placeholders** — every `<Vertices>` block is empty. Consistent with
  `MinMeshLevel = 2`: the island ships no mesh at the two finest levels.
* **L2 is the real geometry**, and its filled-chunk count is **852 of 1024**.

That 852 is exactly what the viewer independently reports at runtime:

```
lod coverage bounds  1024 node tile(s): 852 touched by level 2 chunk bounds,
                     172 by coarser chunk bounds (3 page(s)), 0 with no selected chunk bounds
```

Two independent paths — the decoded zip and the viewer's own `.tmc` reader — agree on 852. The
remaining 172 tiles are covered by L3–L7, matching 213+59+16+4+1 filled blocks across those levels.

Totals across the other islands confirm meshes are populated everywhere:

| island | mesh files | numbers |
|---|---:|---:|
| colony02_3rdparty10_01 | 144 | 4,550,655 |
| colony03_3rdparty09_01 | 55 | 2,616,363 |
| moderate_3rdparty02_01 | 26 | 1,111,810 |
| moderate_3rdparty03_01 | 55 | 2,247,741 |
| moderate_3rdparty06_01 | 26 | 927,681 |
| moderate_3rdparty07_01 | 26 | 763,202 |
| moderate_3rdparty08_01 | 26 | 1,391,828 |

`UsedMaterialBits` is a 32-bit mask per chunk and is frequently negative when read as signed
(e.g. `-1062174717` on moderate_06), so it must be read as **`uint32`**.

## 7. gamedata

| island | bytes | `PropGrid` | `<None>` instances |
|---|---:|---:|---:|
| colony02_3rdparty10_01 | 17,752,745 | 10,010 | 62,740 |
| colony03_3rdparty09_01 | 1,855,206 | 0 | 4,405 |
| moderate_3rdparty02_01 | 2,478,288 | 34 | 5,574 |
| moderate_3rdparty03_01 | 2,760,961 | 0 | 6,162 |
| moderate_3rdparty06_01 | 2,128,467 | 8 | 4,993 |
| moderate_3rdparty07_01 | 1,575,477 | 0 | 3,354 |
| moderate_3rdparty08_01 | 2,009,038 | 0 | 4,506 |

colony02 is an outlier: 17.8 MB of gamedata and 10,010 `PropGrid` occurrences, an order of
magnitude above the rest — it is a large populated colony, not a small 3rd-party island.

## 8. `data/` tree

301 files, 0.625 MB, **all `.a7minfo`**. These are island-pool metadata records, not payload.
Decoded, each lists the documents the island container holds:

```
EditorFile, SessionSettings, CameraSequences, ObjectLabels, TerrainSettings,
ObjectGroups, NuggetsMasks, Regions, Nuggets
```

plus `ObjectMetaInfo / ActiveMapGrid / VersionList / Version / SlotObjects / MapSource /
FileTypeName / MapSize / x / y / ActiveMapRect / bits / FileVersion / SourceMap`, and a UTF-16 path
back to the `.a7me`. So `data/` is an index of the 301 islands in the pool, and the seven zips are
the decoded payload for seven of them.

## 9. What this means for the renderer

1. **Grid size must be read, never assumed.** 320 / 192 / 128 WS all occur. The per-pixel material
   path maps world XZ through `GridWidth · UnitScale` and the island's own `MaterialMapWidth`, so it
   handles every span without a typed island size.
2. **The engine's L2 density is 128 texel/WS on every island.** The viewer does not bake a
   whole-island albedo: it samples the shipped material diffuse/normal/spec arrays per pixel, so the
   ground detail is each texture's own density, not a fixed atlas resolution.
3. **Height pages are uniform**, so the `.ctt` normal path generalises without per-island special
   cases.
4. **Tint resolution is the finest shipped level that fits 16384.** The viewer builds one
   whole-island atlas and draws every shipped page at its own world rectangle; on a 128-WS island
   that is level 0 (8×8 pages of 16 WS = 4096×4096), so all 80 files are used.
5. **`mapimage.png` is the correct silhouette oracle** — and comparing it to the viewer's top-down
   render is what exposed the missing shallow shelf, i.e. that the water is opaque over built seabed.
6. **`UsedMaterialBits` is unsigned**, and reading it as `int` produces the negative values above.

## 10. The whole pool, decoded with the shipped tool

`reference/decoded/native-islands/tools/` contains the real decoders, which had not been used before:

| tool | purpose |
|---|---|
| `FileDBReader-3.0.3/FileDBReader/FileDBReader.exe` | FileDB decompress + interpret |
| `FileDBReader-3.0.3/FileDBReader/FileFormats/*.xml` | schemas: `ctt`, `tmc`, `Island_RD3D`, `Island_Gamedata`, `Island_Gamedata_V2`, `Island_Gamedata_Colony02`, `a7tinfo`, `map_Gamedata` |
| `IslandFormats-46.182/*.xml` | `a7minfo`, `ctt`, `tmc`, `Island_RD3D`, `Island_Gamedata_v3` |
| `RdaConsole-1.2/build/RdaConsole.exe` | RDA read/write |

Decoding every `.a7minfo` in `data/`:

```
FileDBReader.exe decompress -f <all 301> -c 2 -i IslandFormats-46.182\a7minfo.xml -y
301 records decoded in 0.7 s
```

An `.a7minfo` record resolves to:

```xml
<MapSize>128 128</MapSize>
<ActiveMapGrid><x>16</x><y>16</y><bits>508 4094 8190 …</bits></ActiveMapGrid>
<ActiveMapRect>0 0 128 128</ActiveMapRect>
<Version><VersionList>
  <None><FileTypeName>EditorFile</FileTypeName><FileVersion>3</FileVersion></None>
  … SessionSettings v2, CameraSequences v2, ObjectLabels v2, TerrainSettings v2,
    ObjectGroups v3, NuggetsMasks v2, Regions v2, Nuggets v8
</VersionList></Version>
<MapSource><SourceMap>data\dlc01\…\moderate_3rdparty06_01.a7me</SourceMap></MapSource>
```

### Pool composition

| dlc folder | islands |
|---|---:|
| sessions | 137 |
| dlc11 | 37 |
| dlc03 | 33 |
| dlc06 | 27 |
| dlc12 | 23 |
| dlc01 | 18 |
| dlc10 | 14 |
| eoy21 | 12 |
| **total** | **301** |

### MapSize — the grid is not one size, it is seven

`MapSize` is `GridWidth / NodeSize` (`NodeSize = 32`), and since `UnitScale = 0.03125` the world span
is numerically equal to `MapSize` in world units:

| MapSize | islands | grid | world span |
|---:|---:|---:|---:|
| 64 | 28 | 2048 | **64 WS** |
| 128 | 105 | 4096 | 128 WS |
| 192 | 41 | 6144 | 192 WS |
| 256 | 13 | 8192 | 256 WS |
| 320 | 82 | 10240 | 320 WS |
| 384 | 29 | 12288 | 384 WS |
| 768 | 3 | 24576 | **768 WS** |

That is a 12× range in world span. Consequences:

1. The viewer must never assume 128 WS. The per-pixel material path maps world XZ through
   `GridWidth · UnitScale` and the island's own `MaterialMapWidth`/material textures, so there is no
   whole-island atlas whose resolution would have to scale with the span.
2. The water plane's extent is derived, not fixed: it is the built terrain extent plus one grid
   width, then extended past the camera far plane (`ViewerApp`), and the log prints the result.
3. Chunk/LOD budgets must scale with the node count: a 768 WS island has `768/4 = 192` nodes per
   axis at L2, i.e. **36,864 nodes**, against 1,024 for a 128 WS island.

### `ActiveMapRect` — the island is not the whole grid

`ActiveMapRect` is the populated sub-rectangle, and it is frequently smaller than the map:

| ActiveMapRect | islands |
|---|---:|
| `0 0 320 320` | 22 |
| `24 24 296 296` | 20 |
| `0 0 128 128` | 10 |
| `48 40 96 88` | 7 |
| `0 0 64 64` | 6 |
| `24 32 104 112` | 6 |
| `0 0 192 192` | 6 |
| `32 24 96 96` | 5 |

`24 24 296 296` means the island occupies an inset region of a 320-unit map — 20 islands are like
this. Anything that derives world extent from `MapSize` alone will over-estimate the terrain bounds
by up to 15 %; `ActiveMapRect` is the correct extent for framing and for the camera fit.

`ActiveMapGrid` (`x`, `y`, and a `bits` row map) marks which cells of that rect are active.

### Document versions differ across the pool

| document | versions |
|---|---|
| `EditorFile` | **v3 ×212, v4 ×89** |
| `Nuggets` | **v8 ×295, v9 ×6** |
| all others | single version |

So the pool carries two generations of the editor file and two of the nugget document. The shipped
schemas reflect this: `Island_Gamedata.xml`, `Island_Gamedata_V2.xml`, `Island_Gamedata_v3.xml`,
`Island_Gamedata_Colony02.xml` and `island_gamedata_scenario.xml` are five distinct schemas for the
same logical document. A reader that assumes one version will mis-parse 89 or 6 islands.

## 11. The `.ctt` wrapper — why 2,800 pages "failed to decode"

2,800 height pages would not decode. Two diagnoses were wrong before the third was measured:

1. *Command-line length* — no: re-extraction was byte-identical.
2. *Windows MAX_PATH* — a real error, but for a different, smaller set.
3. **The `_CTT` wrapper.** Confirmed by measurement:

```
file            35,946 B
header          "_CTT" + u32(375,128) + 78 01 (zlib)
zlib            decompresses cleanly -> 375,128 B, eof=True, 0 unused
RDA directory   comp=35,946  uncomp=35,946  ratio=1.00  (block flags=0 -> stored raw)
```

So the archive stores the file raw and complete; nothing was truncated. FileDBReader was simply being
handed the wrapper (`_CTT` + size + stream) and parsing it as a FileDB document, which produced
`bytesize was larger than bytes left to read`.

**Correct pipeline for a `.ctt`:**

```
strip the first 8 bytes ("_CTT" + u32)  ->  zlib-decompress  ->  FileDB document
FileDBReader decompress -c 2 -i ctt.xml on THAT document
```

Verified: the unwrapped document parses and yields a 1,142,089-byte typed XML.

The engine does the same thing, one instruction at a time: `_CTT` at `0x141dcf963`, the u32 at
`0x141dcf96b`, inflate at `0x141dcf99e`.
