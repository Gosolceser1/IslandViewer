# Viewer support — verified island features vs. the editor

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

This is the read-only audit of what the 3D viewer can consume, followed by the data plumbing
that was added. It covers the feature set verified by the per-step island audit (B1–B14, 301
islands) recorded below, `AUDIT-PROPS.md`, `docs/anno1800/audit/AUDIT-MATERIALS.md`, `AUDIT-SHADERS.md`,
`docs/anno1800/engine/TERRAIN-BAKE.md`, `docs/anno1800/island/STREAMING.md`, `docs/anno1800/island/CONTENT-LAYERS.md` and `docs/anno1800/island/ISLAND-PAGES.md`.

**Scope of the status column.** Status measures the **data plumbing** the viewer needs — readers,
models, resolved paths — not whether a GPU pass exists. The DX12 renderer is
`src\IslandEditor.Viewer` (`Dx12Viewer.cs`, `Win32Window.cs`):

| status | meaning |
|---|---|
| **SUPPORTED** | the data is read from the shipped documents and exposed by `src` in a form the renderer can consume |
| **PARTIAL** | some of the data is read/exposed, but a required piece is absent, still NOT FOUND, or lives only in a tool/exe that `src` does not reference |
| **MISSING** | no reader or model exists in `src` |

The data-side source change is the scene model described at the end; the renderer is the separate
`src\IslandEditor.Viewer` project.

## Audit baseline

The audits are not uniform in their verdicts, so the raw numbers are kept here rather than flattened
into "all clean":

| step | verified result | note |
|---|---|---|
| B1 rd3d header | 301/301 PASS | grid, material map, tint page, node/page/cluster, unit scale |
| B2 ambient | 301/301 PASS | `GlobalAmbientName` resolves to `config/engine/ambientsettings/local/<name>.xml` |
| B3 material set | 301/301 PASS | 203 islands name a set in `rd3d`; 98 fall back to the profile value `terra_01.xml` |
| B4 materials | 301/301 PASS | 37 materials for the profile set `terra_01.xml` (the old run's uniform line); the 20 shipped sets declare 3–38 |
| B5 textures | 301/301 PASS | 112 slots / 560 `.dds` for `terra_01.xml`; `.psd` → `<stem>_0..4.dds` |
| B6 material-map refs | 2/301 under the old id-resolution check | the map stores 5-bit refs; refs above the set size are empty slots, not unknown materials. Current code reads the map and reports the refs |
| B7 height pages | 301/301 PASS | `AllNormalMapLevels` flags equal the `.ctt` index set |
| B8 tint pages | 301/301 PASS | `TintMapLevels` flags equal the `.dds` index set |
| B9 mesh pages | 46/301 under the old equality check | shipped pages include empty slots; current code checks the declared set is a subset of the index set |
| B10 tint page size | 301/301 PASS | DDS width/height equal `Terrain/TintPageSize` |
| B11 props | 285/301 pre-fix, 301/301 after the follow-up | 14 empty grids are valid; 3 tombstoned `.prp` resolve to `.brp` twins |
| B12 pages | 301/301 decode, 0 page failures, 0 bad height maps, **0 bad mesh chunks** | vertex stride is 16 B (8 x int16), proved by the maximal stride that fits every chunk; each chunk's indices are checked against its own vertex count |
| B13 rasters | 301/301 ids/alphas lengths match | the log shows ids/alphas byte counts equal to the declared sizes on every island; the old "match dimensions" verdict failed on its stricter check, not on a lost raster |
| B14 prop math | 301/301 PASS | 0 non-finite scales; negative scales are legitimate mirroring (`colony02_m_02` range -0.136..5.494) |

Negative scale is a mirror transform and must be kept, not rejected. Only NaN/Inf is rejected; the
final sweep found none on any island.

## Support matrix

| feature | data source (path/field) | viewer requirement | status | evidence |
|---|---|---|---|---|
| rd3d header | `<island>.a7m` member `rd3d.data`: `Terrain/GridWidth`, `GridHeight`, `MaterialMapWidth`, `MaterialMapHeight`, `MaterialIDBlockSize`, `TintMapWidth`, `TintMapHeight`, `TintPageSize`, `NodeSize`, `PageSize`, `MinMeshLevel`, `NodesPerMeshCluster`, `UnitScale`, `UsingSplitImageHeightMaps`, `HeightPageBorderTexels`, `MaterialSetFileName` | read all header fields; `null` = NOT FOUND, never a default | **SUPPORTED** | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadHeader`); `src\IslandEditor.Sequence\IslandSceneHeader.cs:8-25` |
| terrain material map (IDs / alphas / block) | `Terrain/MaterialIDs2` (u32 per ID block, six 5-bit ids), `Terrain/MaterialAlphas2` (u32 per texel, six 5-bit alphas), `Terrain/MaterialIDBlockSize` | upload the packed map and resolve ids through the material set; refs above the set are empty slots | **SUPPORTED** | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadMaterialMap`); `src\IslandEditor.Core\Data\TerrainMaterialMap.cs:8-28` |
| tint pages + `TintPageSize` | `Terrain/TintMapLevels/Levels/None/Flags` (one byte per page, per level); `tintmaps/<level>/<x>x<y>.dds`; `Terrain/TintPageSize` | enumerate declared and actual pages, upload the `.dds`; the page must be `TintPageSize²` | **SUPPORTED** — pages and declared size are exposed; `src\IslandEditor.Viewer\Terrain\TintAtlas.cs` composites the whole-island atlas | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadTintPages`); `src\IslandEditor.Sequence\IslandTintPageSet.cs:9-33` |
| height pages (`.ctt`) incl. `Downsampled` / `Deltas` | `normalmaps/<level>/<x>x<y>.ctt`: `_CTT` magic, u32 uncompressed size, zlib; FileDB root `HeightMap`, `HeightMap/Downsampled` (`width`, `height`, `map`), `HeightMap/Deltas/None/Data` | stream, inflate, decode the FileDB document; read the 16-bit `Downsampled` map and the delta pages | **PARTIAL** — page offset proved: `raw/65535*2 - 1` (shader `UnpackTerrainNodeHeightMap`, `TERRAIN_COMPACTED_HEIGHT_MAP_RANGE = 1`); coarse map world height `raw/65535*256 - 128` (`UnpackTerrainHeightSample`); the `Deltas` quantisation formula is still NOT FOUND | `src\IslandEditor.Sequence\IslandPages.cs:47-76`; `include\functions_terrain.fxh:207,599` |
| mesh pages (`.tmc`) with 16-byte vertices and indices | `meshes/<level>/<x>x<y>.tmc`: FileDB root `Meshes`, `Meshes/map/None/Vertices` (Int16 list), `Meshes/map/None/Indices` (Int16 list), `UsedMaterialBits` | upload a 16-byte vertex stride and Int16 indices; skip chunks whose indices exceed the chunk's vertex count | **SUPPORTED** — stride 16 B, layout `u16 x, u16 heightRaw, u16 z, u16 u, u32 normalRGBA8, u32 tangentRGBA8`; world = `(x*UnitScale, heightRaw/256-128, z*UnitScale)`; proved by unit normals on 30,554 vertices; 0 bad chunks on 301 islands | `src\IslandEditor.Core\Data\NuggetVertex.cs`; `src\IslandEditor.Core\Data\NuggetVertexCodec.cs`; `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`MeshPages`); `src\IslandEditor.Viewer\Terrain\Terrain.cs` |
| prop grid (files + instances + transforms) | `PropGrid/FileNames/None` (UTF-16 paths); `PropGrid/Instances/None/Index` (int32); `Position` (3 floats), `Rotation` (4 floats), `Scale` (3 floats) | resolve each path (`.prp` falls back to `.brp`); build one transform per instance; reject NaN/Inf, keep negative scale | **SUPPORTED** — all three transform arrays and the file list are exposed; 0 non-finite, negative = mirror | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadPropGrid`, `ReadPropResources`); `src\IslandEditor.Sequence\IslandPropInstance.cs:13-16`; `src\IslandEditor.Viewer\PropModels.cs` |
| material set + material descriptors + texture mip chains | `Terrain/MaterialSetFileName` (full path) or profile default `terra_01.xml`; material set `<Material><ID>`, `FileName`, `ObjectFileName`; material document `DiffuseFileName`, `HeightFileName`, `SpecFileName`, `NormalFileName`; shipped `<stem>_N.dds` | resolve the set, parse each material, resolve all four texture slots and their contiguous mip chains | **SUPPORTED** — each declared slot and its chain are exposed; the profile set has 37 materials / 112 slots / 560 `.dds`, the 20 shipped sets declare 3–38 materials; 98 islands use the profile fallback | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadMaterialSet`, `ReadTextures`); `src\IslandEditor.Sequence\IslandMaterialSet.cs:10-14`; `src\IslandEditor.Sequence\IslandTextureMipChain.cs:8-11` |
| ambient settings | `gamedata.data`: `GameSessionManager/SessionSettings/GlobalAmbientName`; `config/engine/ambientsettings/local/<name>.xml` | resolve the name to its local ambient document; parse sun/sky/fog/time-of-day | **SUPPORTED** — the loader exposes the name and resolved path; `src\IslandEditor.Viewer\Environment\AmbientSettings.cs` parses `<LightDirection>`, the `<Water>` block (`WaterColorDeep`/`WaterColorShallow`/`ViewDepth`) and the ambient/diffuse graph. The graph evaluation and the scattering distances are not recovered (`RenderOmission`) | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadAmbient`); `src\IslandEditor.Sequence\IslandAmbient.cs:8-12`; `src\IslandEditor.Viewer\Environment\AmbientSettings.cs` |
| vegetation prop set | `gamedata.data`: `GameSessionManager/SessionSettings/VegetationPropSetName`; `config/engine/prop_sets/prop_sets.xml` | resolve the name, confirm it is listed, parse the set's prop list and place it | **PARTIAL** — name, file and listed flag are exposed; the prop-set contents are not parsed | `src\IslandEditor.Sequence\SequenceVerification.cs:103-131`; `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`ReadVegetation`); `src\IslandEditor.Sequence\IslandVegetationPropSet.cs:8-12` |
| water infos / flow | `rd3d.data` `WaterInfos` block; `WaterFlow` chunk written next to it | read the per-island water body and its flow field, then upload the flow texture | **MISSING** — no reader; the engine chain names the block but no shipped-file field layout is decoded | `docs\anno1800\engine\ENGINE-SEQUENCE-ISLANDS.md:308-314`; no `WaterInfos`/`WaterFlow` reader under `src` |
| DDS formats | every `.dds`: `DDS_HEADER` + optional `DDS_HEADER_DXT10`; DXGI_FORMAT, FourCC, D3DFORMAT number, or channel masks | classify the format, decode BC1/BC4/BC5/BC7/BC6H, upload mips/slices | **SUPPORTED** in the viewer — `src\IslandEditor.Viewer\Assets\DdsTexture.cs` decodes BC1/BC2/BC3/BC4/BC5 and the uncompressed 32/24-bit fallback; `GpuTextureDecode.cs` decodes BC7 through a D3D12 fullscreen sample (`CopyTextureRegion` returns `E_INVALIDARG` for BC7→R8G8B8A8). BC6H is classified but the water wave pages are not sampled | `src\IslandEditor.Viewer\Assets\DdsTexture.cs`; `src\IslandEditor.Viewer\Assets\GpuTextureDecode.cs`; `src\IslandEditor.Dds\DdsHeader.cs:77-181`; `src\IslandEditor.Dds\DdsFormatTables.cs:11-14` |
| compiled shaders (`.fxo`, DXBC/DXIL) | `data/shaders/cache/*.fxo`: FileDB `EffectFile`, `GlobalDefines`/`LocalDefines`, `Shaders/None` (`Name`, `ByteCodeSize`, `SourceHash`, `ByteCode`), techniques, root signature | decode the effect, extract per-stage bytecode, create the PSO; route DXBC to `fxc` and DXIL to `dxc` | **PARTIAL** — the decoder and disassembler exist in `tools\ShaderAudit`, not in `src`; 48/48 dumped blobs are DXBC/SM5, 0 DXIL, but the corpus-wide DXIL claim is a sample | `tools\ShaderAudit\EffectFile.cs:49-53`; `tools\ShaderAudit\Disassembler.cs:17-25`; `AUDIT-SHADERS.md:393-395`; `AUDIT-SHADERS.md:424-426` |
| streaming / residency | page index entries, `PageResidency`, `IslandPageStreamer`; editor budget 8 MiB | stream a page under a fixed budget, evict LRU, re-read byte-identically; then upload and release the CPU copy | **PARTIAL** — CPU-side LRU, budget and determinism are proven; no GPU upload/eviction | `src\IslandEditor.Sequence\PageResidency.cs:11-90`; `src\IslandEditor.Sequence\IslandPageStreamer.cs:11-53`; `src\IslandEditor.Sequence\StreamingSequence.cs:128-198` |
| page LOD sets (flags) | `Terrain/AllNormalMapLevels/Levels/None/Flags`; `Terrain/TintMapLevels/Levels/None/Flags`; `Terrain/Levels/None/HasMeshArray/bits` grouped by `NodesPerMeshCluster` | keep declared and actual page sets separate; select LOD and cull from them | **SUPPORTED** — declared vs actual sets are exposed for height, tint and mesh | `src\IslandEditor.Sequence\IslandSceneLoader.cs` (`FlagPages`, `MeshPages`); `src\IslandEditor.Sequence\IslandPageSet.cs:10-37` |
| session template (`.a7t`) | `*.a7t` bundle, `gamedata.data` member | read the session → island list and session settings; bind the renderer to a session | **PARTIAL** — `.a7t`/`.a7tinfo` are enumerated and the island elements resolved (`SessionAudit`); the template body is not interpreted | `src\IslandEditor.Sequence\SessionAudit.cs:40`; `src\IslandEditor.Sequence\NameCatalog.cs:98` |
| camera sequences (`.a6cam`) | `data/config/game/meta_background_camera.a6cam`: FileDB v1 `CameraSequence`, `CamerasAtTime`, `Cam`, `AllKeyframes`, `Asset`, `SequenceAction` | read the document and play the camera track | **MISSING** — no reader/model; the document structure is decoded in the docs, but the channel order (position/rotation/FOV) is NOT FOUND | `docs\anno1800\engine\CAMERA-SEQUENCES.md:58-116`; `docs\anno1800\engine\CAMERA-SEQUENCES.md:111-116`; no `a6cam` string under `src` |

## What was implemented

The CPU-side data plumbing is a scene model in `src\IslandEditor.Sequence`. It builds on the
existing verified readers (`GameIsland`, `HeightPageReader`, `MeshPageReader`,
`TerrainMaterialMap`) rather than re-reading the formats, and adds no renderer, no DX12 type and no
hardcoded island/material/ambient. The height and mesh page sets are `GameIslandPage` lists, so the
existing `IslandPageStreamer` can read and decode them unchanged; the tint page set carries the same
level/x/y/path information for the texture loader.

| file | type | purpose |
|---|---|---|
| `src\IslandEditor.Sequence\IslandScene.cs` | `IslandScene` | aggregate the renderer consumes: bundle, header, material map, tint/height/mesh page sets, prop files/instances, material set, ambient, vegetation |
| `src\IslandEditor.Sequence\IslandSceneHeader.cs` | `IslandSceneHeader` | nullable typed `rd3d.data` header; `null` = NOT FOUND |
| `src\IslandEditor.Sequence\IslandPageSet.cs` | `IslandPageSet` | declared `rd3d` flags vs. actual index pages for one LOD set |
| `src\IslandEditor.Sequence\IslandTintPage.cs` | `IslandTintPage` | one `tintmaps/<level>/<x>x<y>.dds` page with its archive location |
| `src\IslandEditor.Sequence\IslandTintPageSet.cs` | `IslandTintPageSet` | declared tint flags vs. actual tint pages |
| `src\IslandEditor.Sequence\IslandPropInstance.cs` | `IslandPropInstance` | one prop-grid transform: file index, position, quaternion, scale |
| `src\IslandEditor.Sequence\IslandTextureMipChain.cs` | `IslandTextureMipChain` | one material texture slot: source `.psd` and its contiguous `_N.dds` chain |
| `src\IslandEditor.Sequence\IslandMaterial.cs` | `IslandMaterial` | one material set entry: id, terrain file, object file, texture chains |
| `src\IslandEditor.Sequence\IslandMaterialSet.cs` | `IslandMaterialSet` | resolved set name/path, selection source, materials |
| `src\IslandEditor.Sequence\IslandAmbient.cs` | `IslandAmbient` | `GlobalAmbientName` and its resolved local document |
| `src\IslandEditor.Sequence\IslandVegetationPropSet.cs` | `IslandVegetationPropSet` | `VegetationPropSetName`, `prop_sets.xml`, listed flag |
| `src\IslandEditor.Sequence\IslandSceneLoader.cs` | `IslandSceneLoader` | builds the scene from `rd3d.data`, `gamedata.data`, the material set and the live index |

The loader applies one rule for the material set: `Terrain/MaterialSetFileName` wins, the profile
default is only the fallback, and every missing field stays `null`. The field is treated as a full
path when it already starts with `data/`, so the loader does not reproduce the
`GamePathTable.MaterialSetFile` double-prefix (`src\IslandEditor.Core\Games\GamePathTable.cs:108-111`).
Prop paths are exposed verbatim; the `.prp` → `.brp` fallback is applied when the prop resource is
resolved (`IslandSceneLoader.ReadPropResources`).

The entry point is one call on the index the viewer already opens:

```csharp
using GameFileDatabase database = GameFileDatabase.Open(maindata);
RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
using RdaFileSystemReader reader = index.OpenReader();
GameInstall install = GameInstall.Detect(gameFolder);
IslandScene scene = IslandSceneLoader.Load(install, index, reader, islandPath);
```

## Modules still missing

The renderer itself exists: `src\IslandEditor.Viewer` holds the DX12 device, swapchain and frame
loop (`Dx12Viewer.cs`, `Win32Window.cs`), the upload path and texture decode (`DdsTexture.cs`,
`GpuTextureDecode.cs`), the terrain build (`Terrain.cs`, `TerrainHeightPages.cs`,
`TerrainMaterialColors.cs`, `TerrainNormals.cs`, `TerrainGritMap.cs`), tint (`TintAtlas.cs`),
props (`PropModels.cs`, `RdmMesh.cs`, `PlacementGraphic.cs`), water (`Water.cs`), sky
(`SkyPass.cs`, `SkyAtmosphere.cs`), shadows (`ShadowPass.cs`) and the shipped post pass
(`ShippedPost.cs`).

What still has no reader under `src`:

| module | current state |
|---|---|
| water flow (`WaterInfos`/`WaterFlow` → flow texture) | no reader; the field layout is NOT FOUND |
| vegetation placement (`prop_sets.xml` → instances) | name/file/listed flag only; set contents not parsed |
| session template (`.a7t` → island list/settings) | `.a7t`/`.a7tinfo` are listed by `SessionAudit`; the template body is not interpreted |
| camera sequence playback (`.a6cam`) | no reader; channel order NOT FOUND |

## NOT FOUND / open data gaps

These are not reader bugs and must not be filled with defaults:

| item | status | evidence |
|---|---|---|
| height-map delta `QuantBits` / `ScaleFactor` formula | **NOT FOUND** (page offset and coarse height are proved; only the fine delta remains) | `include\functions_terrain.fxh` |
| ~~vertex component packing~~ | **RESOLVED** — `NuggetVertexCodec`, proved by unit normals | `src\IslandEditor.Core\Data\NuggetVertexCodec.cs` |
| mesh `GroundObjects` content | **NOT DECODED** | `docs\anno1800\island\ISLAND-PAGES.md:209` |
| water `WaterInfos` / `WaterFlow` field layout | **NOT FOUND** | `docs\anno1800\engine\ENGINE-SEQUENCE-ISLANDS.md:308-314` |
| `.a6cam` channel order (position / rotation / FOV) | **NOT FOUND** | `docs\anno1800\engine\CAMERA-SEQUENCES.md:111-116` |
| `.a7t` material-set field | **NOT FOUND** — no `.a7t` names a set | `docs\anno1800\audit\AUDIT-MATERIALS.md:240` |
| DXIL in the shader corpus | **sample only** — 48/48 dumped blobs are DXBC, 0 DXIL; the other 520,560 nodes were not checked | `AUDIT-SHADERS.md:424-426` |
| material set for 98 islands (`moderate_*`, `community_*`, `campaign_moderate_*`) | **no document names it**; profile fallback `terra_01.xml` is the only rule | `docs\anno1800\audit\AUDIT-MATERIALS.md:232-247` |
| negative prop scales | legitimate mirroring, not a defect (0 non-finite on 301 islands) | `docs/anno1800/audit/ALL-ISLAND-TESTS.md` |

## Build

```
dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug -p:Platform=x64 `
  -p:BaseOutputPath="$env:TEMP\opencode\build-viewer\" --nologo
```

Result: **Build succeeded, 0 errors** (the two existing nullable warnings in
`GameArchiveFiles.cs` are unchanged).
