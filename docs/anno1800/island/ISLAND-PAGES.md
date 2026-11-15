# Island pages: `.ctt` height pages and `.tmc` mesh pages

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

This note records what was actually decoded from one island's page set, with offsets and
sizes. It is read-only on the game folder: every page is read through `RdaFileSystemReader`
from the live `file.db` index, on demand.

The island used for the run is `moderate_3rdparty06_01`. The name is only a command-line
argument; nothing in the code hardcodes an island, region, ambient or material name.

```
data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m
  archive 21  offset 1,291,509,660  stored 493,984  size 493,984
```

The bundle itself is RDA 2.2 with two members (`gamedata.data`, `rd3d.data`). The pages are
**not** in the bundle: they are live index entries next to it under
`…/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/`:

```
meshes/<level>/<x>x<y>.tmc        26 files   2,531,721 B
normalmaps/<level>/<x>x<y>.ctt    63 files   3,817,159 B
```

## 1. Height page `.ctt`

The stored layout is 8 bytes of page header followed by a zlib stream:

| offset | size | meaning | evidence |
|---|---|---|---|
| 0 | 4 | ASCII magic `_CTT` = `5F 43 54 54` | all 63 pages |
| 4 | 4 | `uint32` little-endian **uncompressed document size** | all 63 pages = `374,861` (`4D B8 05 00`) |
| 8 | n | zlib stream (RFC 1950), deflate level 1, header `78 01` | all 63 pages |

The decompressed payload is a **FileDB document**, and its length is exactly the value at
offset 4. There is no separate checksum and no trailing bytes after the zlib stream.

> Correction to the brief: the magic is `5F 43 54 54` (`_CTT`), not `5F 42 54 54`.
> The next four bytes are not a second magic: `4D B8 05 00` little-endian is
> `0x0005B84D` = **374,861**, the uncompressed document size. On all 63 pages this
> field equals the number of bytes the zlib stream actually produces.

All 63 height pages were extracted and checked independently of the new reader:

| property | result |
|---|---|
| magic | `_CTT` in 63/63 |
| declared uncompressed size | `374,861` in 63/63 |
| actual decompressed size | `374,861` in 63/63 (declared == actual) |
| zlib header | `78 01` in 63/63 |
| FileDB version | 1 in 63/63 |
| top-level tags | 1 in 63/63 (root `HeightMap`) |
| tag dictionary | 4 names: `HeightMap`, `Downsampled`, `Deltas`, `Data` |
| attribute dictionary | 5 names: `width`, `height`, `map`, `ScaleFactor`, `QuantBits` |

`None` is the implicit FileDB array tag (ID 1) and is not stored in the tag dictionary; that
is why the dictionary count is 4 while the XML shows a `None` element.

The first page in index order is `normalmaps/0/0x2.ctt` (this island has no `0x0`/`0x1`
height page at level 0):

```
archive 11  offset 1,115,524,310  stored 6,926  size 6,926  sha256 43ead04307cc8148
```

Decompressed document head:

```
02 00                    tag id 2          -> HeightMap
03 00                    tag id 3          -> Downsampled
01 80 04 42 00 00 00     attrib 32769 (width)  = 66
02 80 04 42 00 00 00     attrib 32770 (height) = 66
03 80 88 44 …            attrib 32771 (map), 7-bit length 8712 = 66 × 66 × 2 (UInt16 list)
```

So the document is a FileDB v1 document whose root is `HeightMap`; `Downsampled` carries a
66 × 66 map, and `Deltas` carries the delta pages. The page is stored under a folder named
`normalmaps`, but the document root is `HeightMap`; the run reports only what the bytes say.

## 2. Mesh page `.tmc`

A `.tmc` has **no container**: the stored bytes are the FileDB document directly. All 26
pages start with `02 00` (FileDB v1 tag id 2 = `Meshes`) and none starts with `_CTT`. The
reader still accepts a `_CTT` wrapper, so a compressed mesh could not be silently misread,
but no such page exists in this island.

First page `meshes/0/0x0.tmc`:

```
archive 11  offset 1,112,992,589  stored 21,622  size 21,622  sha256 c1427dbd88029eca
head: 02 00 01 80 04 20 00 00 00 02 80 04 20 00 00 00 03 80 …
```

| property | result |
|---|---|
| FileDB version | 1 in 26/26 |
| top-level tags | 1 in 26/26 (root `Meshes`) |
| tag dictionary | 3 names on `0x0`: `Meshes`, `map`, `GroundObjects` (`None` implicit) |
| attribute dictionary | 5 names on `0x0`: `width`, `height`, `Vertices`, `Indices`, `UsedMaterialBits` |

Structure of the document: `Meshes` → `width` (32), `height` (32), `map`; `map` contains
1024 `None` chunk tags (32 × 32). Each chunk carries `Indices`, `Vertices`,
`UsedMaterialBits` and, when present, `GroundObjects`.

Buffer sizes are read from the attributes, not guessed from the file size:

| page | chunks | `Vertices` | `Indices` |
|---|---|---|---|
| `meshes/0/0x0.tmc` (first) | 1,024 | 0 B / 0 values | 0 B / 0 values |
| `meshes/2/0x0.tmc` (largest) | 1,024 | 488,864 B / 244,432 values | 289,794 B / 144,897 values |

The value counts are the schema's `Int16` list element counts (`bytes / 2`). They match an
independent count of the same lists through the schema-decoded XML of `meshes/2/0x0.tmc`
(244,432 vertex values and 144,897 index values), so the byte sums are not off by a block or
a header.

The first mesh page is an empty chunk grid: it declares the 32 × 32 map but has no geometry.
The run therefore also measures the largest page so the buffer path is exercised on non-zero
data.

## 3. FileDB header used for version and top-level tags

`FileDbDocument.Read` supplies the version and validates the document by re-serialising it
and requiring the bytes to match. The top-level tag count is then read from the node stream
itself, with the same grammar the FileDB parser uses.

Version detection (from `AnnoMods.BBDom.VersionDetector`):

| version | test |
|---|---|
| 2 | last 8 bytes = `08 00 00 00 FE FF FF FF` |
| 3 | last 8 bytes = `08 00 00 00 FD FF FF FF` |
| 1 | neither of the above |

All page documents here are version 1. For version 1 the last 4 bytes are the offset of the
tag dictionary (the height page's is `374,764`, the first mesh page's is `21,528`).

Node grammar:

| version | node | terminator | attribute content |
|---|---|---|---|
| 1 | `uint16 id` | `uint16 0` | `uint16 id >= 0x8000`, 7-bit encoded length, then length bytes |
| 2 / 3 | `int32 size` + `int32 id` | 8 zero bytes | `int32 id >= 0x8000`, content padded up to a multiple of 8 bytes |

A tag is any id in `1…0x7FFF`; `0` closes the current tag. The scanner starts at level 0,
counts tags while `level == 0`, and stops at the root terminator. It never reads the tag
dictionary after it.

`None` (ID 1) is the implicit array tag and has no dictionary entry. The "tag name(s)" and
"attribute name(s)" columns in the run are dictionary sizes, not recursive node counts.

## 4. Run output

Build (isolated output so concurrent builds do not collide):

```powershell
dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug -p:Platform=x64 `
  -p:BaseOutputPath=C:\Users\vadim\AppData\Local\Temp\opencode\build-pages\ --nologo -v:q
```

Run:

```powershell
C:\Users\vadim\AppData\Local\Temp\opencode\build-pages\x64\Debug\net10.0\SequenceCore.exe `
  "<game folder>" moderate_3rdparty06_01
```

Sections `[8]`–`[10b]` of the actual output (the BBDom parser prints its own timing lines
between these sections; they are library output, not part of this report):

```
[8] GameIsland  'moderate_3rdparty06_01'  26 mesh page(s), 63 height page(s)
    meshes  level 0:  16       435,968 B
    meshes  level 1:   4       132,376 B
    meshes  level 2:   1       828,347 B
    meshes  level 3:   1       418,844 B
    meshes  level 4:   1       277,547 B
    meshes  level 5:   1       217,963 B
    meshes  level 6:   1       142,440 B
    meshes  level 7:   1        78,236 B
    heights level 0:  44     2,383,230 B
    heights level 1:  14       973,339 B
    heights level 2:   4       349,223 B
    heights level 3:   1       111,367 B
[9] height page  level 0  0x2  data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/normalmaps/0/0x2.ctt
    magic          _CTT (5F 43 54 54)  header 5F 43 54 54 4D B8 05 00
    zlib           78 01
    compressed            6,926 B
    uncompressed        374,861 B
    filedb         version 1  374,861 B  1 top-level tag(s)  4 tag name(s)  5 attribute name(s)
[10] mesh page  level 0  0x0  data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/meshes/0/0x0.tmc
    magic          none (plain FileDB document)  head 02 00 01 80 04 20 00 00
    compressed           21,622 B
    uncompressed         21,622 B
    filedb         version 1  21,622 B  1 top-level tag(s)  3 tag name(s)  5 attribute name(s)
    buffers         1,024 chunk(s)  vertices          0 B /         0 value(s)  indices          0 B /         0 value(s)
[10b] largest mesh page  level 2  0x0  data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/meshes/2/0x0.tmc
    buffers         1,024 chunk(s)  vertices    488,864 B /   244,432 value(s)  indices    289,794 B /   144,897 value(s)
```

## 5. What the page readers do and do not report

The two page readers report structure and buffer sizes only; they never interpret the payload.

| item | status |
|---|---|
| Height-map value semantics | **decoded.** The page is a 66 × 66 `UInt16` `Downsampled` grid plus three byte `Deltas` bands at 528², 264² and 132² with `ScaleFactor` 2048/1024/512 and `QuantBits` 6/7/8; the bands are a mip chain, not a delta pyramid (`docs/anno1800/island/HEIGHT-PAGE.md` §"Height pages"). `ScaleFactor`/`QuantBits` are read only by the GPU compress pass. |
| Why every height page is 374,861 B | **explained by that structure**: 66²·2 B downsampled + 528² + 264² + 132² bytes of bands + the FileDB tags. Every page in this island has the same grid, so the size is constant. |
| Vertex packing | **16 bytes per vertex**, 8 `Int16` words (uint16 xyz, uint16 u, unorm8 normal, byte v-low, unorm8 tangent, byte v-high); 244,432 / 8 = 30,554 vertices. Proved at `141ddf2dd`/`141ddf2e3` and by `terrain.fxh:482-487` (`docs/anno1800/readers/READER-TMC-MESH.md`, `ISLAND-PIPELINE-MASTER.md` §6). |
| Ground objects | **decoded.** `GroundObjects/None/{ID, FileName, PositionsXZ, RotationsY, Coverages}`, one batch per `.prp`, concatenating repeated attributes; the viewer appends them to the prop scene (`docs/anno1800/island/GROUND-OBJECTS.md`). |
| FileDB v2/v3 top-level scan | **NOT EXERCISED.** The scanner implements the v2/v3 node grammar from the BBDom parser, but every page in this island is v1. |
| Texture / normal-map `.dds` pages | **NOT TOUCHED** by the page readers: the island's live files include 83 `.dds` entries (12,593,676 B); they are read by `TintAtlas` / `DdsTexture`, not by `IslandPages`. |
| `normalmaps` folder vs `HeightMap` root | **NAMING ONLY.** The page lives under `normalmaps/…` and its document root is `HeightMap`; the run does not claim what the engine uses the page for. |
| Region / ambient / material names | **NOT USED.** The island is the command-line argument; all page paths come from `file.db`. |

## 6. Files

| file | change |
|---|---|
| `src\IslandEditor.Sequence\IslandPages.cs` | new: `HeightPageReader`, `MeshPageReader`, `IslandPageInfo`, `IslandPageHeader` / `HeightPage` / `MeshPage` / `MeshBuffers` / `FileDbPageInfo` |
| `src\IslandEditor.Sequence\GameIsland.cs` | `ReadPage` extracted so the readers share one lazy `index.TryFind` + `reader.Read` path |
| `src\IslandEditor.Sequence\Program.cs` | sections `[9]`, `[10]`, `[10b]`; `WriteDocumentInfo` and `WriteBuffers` |

## 7. The two page grids (checked on every island)

A mesh page and a height/tint page with the same `(level, x, y)` key are **not** the same area.
`SequenceCore --island-audit "<gameFolder>" <out.md>` re-derives both grids from each island's own
`rd3d.data` for all 301 islands in the index and prints the per-island row plus a CSV:

| grid | cells per axis | evidence | islands |
|---|---|---|---|
| mesh page | `ceil(LevelSize(L) / NodesPerMeshCluster)` | `Terrain/Levels/None/HasMeshArray` `x`/`y` | 301/301 |
| height page | `GridWidth / (PageSize · 2^L)` | `Terrain/AllNormalMapLevels/Levels/None/Flags` `width`/`height` | 301/301 |
| tint page | `GridWidth / (PageSize · 2^L)` | `Terrain/TintMapLevels/Levels/None/Flags` `width`/`height` | 301/301 |

The two differ by `NodesPerMeshCluster · NodeSizeWS(L) / (PageSize · UnitScale)`, which is **2 on all
301 islands**. The index holds a `.tmc` for every mesh cluster cell, including the empty ones: on
`moderate_battlesite_01`, `meshes/0/0x0.tmc` and `meshes/0/0x7.tmc` each carry 1,024 chunk nodes and
no `Indices`/`Vertices` index at all (`--mesh-stats`: `max index -1`), which is why the index count
(90) is larger than the `HasMeshArray` count (43) there. `Terrain/MinMeshLevel` = 2 on that island
and the first page with geometry is `meshes/2/0x0.tmc` (`max index 90`).

Vertex `x`/`z` are island-grid coordinates: every vertex of page `(L, x, y)` sits inside
`[x·span, (x+1)·span]` on both axes and inside `[0, GridWidth · UnitScale]` — 301/301 islands, so no
page offset is ever added.
