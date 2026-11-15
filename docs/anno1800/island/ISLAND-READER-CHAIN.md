# The engine's island reader chain

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Why this file exists: the viewer has its own decoders for `rd3d.data`, `.ctt`, `.tmc` and the tint
pages, and they were validated against the shipped bytes. That is **not** the same as having found
the engine's readers. This document records the engine's actual chain, so the viewer can be checked
against it instead of against itself.

Every entry below was found by xref-ing a format string in `Anno1800.exe` and decompiling the
referencing function.

## The chain

`FUN_141dbeeb0` is the **per-page island loader**. It is the function that decides what a page is
made of, and it is the anchor for everything else:

```c
FUN_141dbeeb0(page, ..., param_4, param_5, param_6, ..., param_8)
  // "/normalmaps/"
  uVar6 = FUN_141dd96a0(&path, pageName);              // build the path
  cVar3 = FUN_141dd00d0(page + 0x4c0, &path);          // -> height pages at page+0x4c0

  // "/tintmaps/"
  uVar6 = FUN_141dd96a0(&path, pageName);
  cVar3 = FUN_141dd00d0(page + 0x5a0, &path);          // -> tint pages   at page+0x5a0

  // ".tmc"
  if (param_4 == 0 || (cVar3 = FUN_141ddcf40(page + 0x148), cVar3 != 0))   // -> meshes at page+0x148
```

So a page holds its three payloads at fixed offsets:

| offset | payload | reader |
|---|---|---|
| `page + 0x148` | mesh chunks (`.tmc`) | `FUN_141ddcf40` |
| `page + 0x4c0` | height pages (`.ctt`) | `FUN_141dd00d0` → `CHeightPage::DeserializeCTT` |
| `page + 0x5a0` | tint pages (`.dds`) | `FUN_141dd00d0` |

## Reader inventory

| format string | function | role | status |
|---|---|---|---|
| `/normalmaps/`, `/tintmaps/` | `FUN_141dbeeb0` `0x141dbeeb0` | per-page loader, all three payloads | **mapped** (structure above) |
| `.ctt` | `FUN_141dd00d0` `0x141dd00d0` | builds the `L".ctt"` path, dispatches the decode | **mapped** (path + call site) |
| `.ctt` | `CHeightPage::DeserializeCTT` `0x141dd11e0` | height page decode | **mapped** (used by the normals work) |
| `.tmc` | `FUN_141ddcf40` `0x141ddcf40` | mesh chunk reader, 461 lines | **identified, internals not yet mapped** |
| `.tmc` | `FUN_141ddc8f0`, `FUN_141dde030`, `FUN_141dde330` | mesh iteration / path | identified |
| path building | `FUN_141dd96a0` | composes `<dir>/<level>/<x>x<y>` | identified |
| `rd3d.data` | `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890` | **the real header reader** | **mapped** — see `docs/anno1800/readers/READER-RD3D-HEADER.md` |
| `rd3d.data` | `FUN_1411763e0` `0x1411763e0` | NOT a reader: walks a document list, filters by `vtable[8] ∈ {0,3,4}`, fetches the `rd3d.data` blob and hands it to a render job | corrected |
| `rd3d.data` | `FUN_140288470` `0x140288470` | property setter, not a reader | corrected |
| `gamedata.data` | `FUN_14072f230` `0x14072f230` | simulation data reader | identified |
| session entry | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` `0x141c63620` | creates the terrain for a session | named in the corpus |
| session entry | `rd3d::CRenderInterface::ProcessSessionCreateEmptyIsland` `0x141c63c20` | empty-island path | named in the corpus |

## What this already settles

1. **A page is a three-part structure** (`+0x148` mesh, `+0x4c0` height, `+0x5a0` tint). The viewer's
   loaders treat these as independent files; the engine treats them as one page object with three
   payloads. Any page-level streaming decision (what to load, what to evict) belongs at this level,
   not per-file.
2. **The height and tint pages go through the same reader** (`FUN_141dd00d0`). They differ only by
   directory and by the destination offset, which is consistent with both being `.ctt`/`.dds` pages
   decoded into a page-local block.
3. **`param_4` gates the mesh load** (`if (param_4 == 0 || ...)`), i.e. the mesh payload is optional
   per load. That is the engine's own mechanism for loading a page's height/tint without geometry,
   and it is why L0/L1 pages can exist with empty mesh blocks.

## What is still missing

The two functions that were listed here as "identified but not understood" are now resolved, and both
premises were wrong:

- **`FUN_141ddcf40` is the `.tmc` SERIALIZER**, not the reader: `0x141ddd787 CALL 0x14009c9a0` =
  `rdsdk::CInOutBinary::WriteToFile`, and its only caller is the island save routine. The real read
  path is `0x141ddcbe0` (FileDb_ParseFooter) → `0x141ddbe80` ("Meshes") → `0x141e238b0` ("map",
  `(end-begin)/0x60` cluster records) → `0x141ddecd0` (per-cluster `Indices`/`Vertices`/
  `UsedMaterialBits`) → `0x141e0ed00` (`GroundObjects`, 0x70-byte records). The vertex is **16 bytes**
  (uint16 xyz, uint16 u, unorm8 normal, byte v-low, unorm8 tangent, byte v-high) and indices are
  **uint16**. See `docs/anno1800/readers/READER-TMC-MESH.md`.
- **`FUN_1411763e0` is NOT the `rd3d.data` header reader.** It walks a document list and hands the
  blob to a render job. The real reader is `rd3d::CTerrainIsland::SerializeBinary` at `0x141dd6890`:
  settings base `CTerrainIsland+0xa4`, `Terrain/Version` must be **2** (`0x141dd6f79 CMP R14D,0x2` /
  `0x141dd6f7d JNZ`, otherwise the whole read aborts), `LevelSizeX/Z` at `level+0x18/+0x1c`,
  `NodeSizeWS` at `level+0x20`, `HasMesh` = bit 26 of `node+0x2c` (`0x141ddeb68`),
  `AllNormalMapLevels`→`+0x4c0`, `TintMapLevels`→`+0x5a0`, `CoarseHeightMap`→`+0x270`. See
  `docs/anno1800/readers/READER-RD3D-HEADER.md`.

Still genuinely open: the **uint16 position scale** for `.tmc` vertices. There are no bounds, centre
or radius in a `.tmc` (0 hits for `MinY`/`MaxY`/`BoxMin`/`BoxMax` across 4 shipped name tables); they
live in the node-tree document read at `0x141de0c00` (`MinYArray`/`MaxYArray`/`HasMeshArray`,
0x30-byte nodes). Until that is decoded, uint16→world is unproven.

## The shipped interpreter schemas

`reference/decoded/native-islands/tools/IslandFormats-46.182/` carries the official field definitions, which
state the on-disk types directly. These are the strongest available statement of the format and
they contradict the viewer's own representation in one important way.

### `tmc.xml` — terrain mesh chunk

```xml
<Convert Path="//FileName"         Type="String" />
<Convert Path="//PositionsXZ"      Type="Single" Structure="List" />
<Convert Path="//RotationsY"       Type="Byte"   Structure="List" />
<Convert Path="//Coverages"        Type="Byte"   Structure="List" />
<Convert Path="//UsedMaterialBits" Type="Int32" />
<Convert Path="//Indices"          Type="Int16"  Structure="List" />
<Convert Path="//Vertices"         Type="Int16"  Structure="List" />
```

A chunk therefore stores its vertices in `Vertices`, a list of **`Int16`** words. `PositionsXZ`,
`RotationsY` and `Coverages` are the `GroundObjects` fields of the same document (one batch per
prop), not the mesh vertex: the mesh vertex is **16 bytes = 8 `int16` words** (uint16 xyz, uint16
texcoord u, unorm8 normal, byte v-low, unorm8 tangent, byte v-high), which the read path proves at
`141ddf2dd TEST AL,0xf` / `141ddf2e3 SHR RDX,0x4` and the vertex shader's input signature
(`terrain.fxh:482-487`) confirms. `Indices` are `uint16`.

The viewer decodes exactly those 16 bytes (`NuggetVertexCodec.Stride = 16`) and then builds a
**44-byte** GPU vertex carrying world XYZ, normal, tint UV and colour (`Dx12Viewer` terrain vertex).
That is a reimplementation of the engine's decoded vertex, not the engine's layout: the engine's Y is
a *height-page sample at the vertex's XZ* applied in the vertex shader, not the stored coordinate.

### `ctt.xml` — height page

```xml
<Convert Path="//Downsampled/map" Type="UInt16" Structure="List" />
<Convert Path="//Data/map"        Type="Byte"   Structure="List" />
<Convert Path="//ScaleFactor"     Type="Single" />
```

Confirms the structure measured from the decoded pages: a `UInt16` downsampled grid plus `Byte`
delta bands plus a float `ScaleFactor`.

### `Island_RD3D.xml` — island header

```xml
<Convert Path="//*[not(self::Flags)]/map"           Type="Int16"  Structure="List" />
<Convert Path="//FileNames/None"                     Type="String" Encoding="UTF-16" />
<Convert Path="//Position"  Type="Single" Structure="List" />
<Convert Path="//Rotation"  Type="Single" Structure="List" />
<Convert Path="//Color"     Type="Single" Structure="List" />
<Convert Path="//Scale"     Type="Single" Structure="List" />
<Convert Path="//bits"      Type="Byte"   Structure="List" />
<Convert Path="//MaterialSetFileName" Type="String" Encoding="UTF-16" />
<Convert Path="//MaterialIDs2"        Type="Int32"  Structure="List" />
<Convert Path="//MaterialAlphas2"     Type="Int32"  Structure="List" />
<Convert Path="//UnitScale"           Type="Single" />
<Convert Path="//UsingSplitImageHeightMaps" Type="Boolean" />
<Convert Path="//AllNormalMapLevels/Levels/None/Flags/map" Type="Byte" Structure="List" />
<Convert Path="//TintMapLevels/Levels/None/Flags/map"      Type="Byte" Structure="List" />
<Convert Path="//AdaptTerrainHeight"  Type="Boolean" />
```

This is the authoritative type list for the island header, including the prop-grid parallel arrays
(`Position` / `Rotation` / `Color` / `Scale` as float lists, `FileNames` as UTF-16) and the two
level-flag bitmaps.

### `a7minfo.xml` — island record

```xml
<Convert Path="//MapSize"        Type="Int32"  Structure="List" />
<Convert Path="//ActiveMapGrid/bits" Type="Int32" Structure="List" />
<Convert Path="//ActiveMapRect"  Type="Int32"  Structure="List" />
<Convert Path="//None/value/id"  Type="Int16" />
<Convert Path="//None/ObjectId"  Type="Int64" />
<Convert Path="//None/Position"  Type="Single" Structure="List" />
<Convert Path="//FileTypeName"   Type="String" Encoding="UTF-8" />
<Convert Path="//SourceMap"      Type="String" Encoding="UTF-16" />
```

### Consequence for the viewer

The `.tmc` vertex is 16 bytes and the viewer decodes it faithfully. What it does **not** reproduce is
where the engine takes the height and normal from:

1. the stored `PositionOS.y` is overwritten by the vertex shader with `lo + hi` — the coarse height
   sample plus the node page height (`terrain.fxh:735-745`), so the stored Y never reaches world
   space;
2. the normal comes from the `.ctt` height page through `csComputeNormalMap` into a BC5 node page
   (`terrain_compress.fx:290-308`), not from the mesh;
3. indices are `uint16` and the viewer reads them as such.

The viewer approximates 1 and 2 on the CPU (page-gradient normals, near-grid heights) and prints the
difference as `RenderOmission`.

