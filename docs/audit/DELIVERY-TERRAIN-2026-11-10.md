# TERRAIN — runtime delivery audit (game file → reader → decoded → GPU → descriptor → shader)

Game: both        Topic: audit
Status: current
Last verified: 2026-11-10 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-10. Game audited first: **Anno 1800** (`<game>\maindata`, build 916440).
Anno 117 is a separate section (§7) because the viewer has **no 117 profile at all**
(`src/IslandEditor.Core/Games/GameProfiles.cs:44` — `All = new ReadOnlySingleElementList<GameProfile>(Anno1800)`),
so no 117 terrain resource can be delivered by this codebase today.

`src/` was **not** modified. This document is the terrain member of
`docs/audit/RUNTIME-DELIVERY.md` (master index).

## 0. The one-paragraph answer

The **geometry and the material map are delivered**: 52,547 `.ctt` height pages and 26,339 `.tmc`
mesh pages are read, the `.tmc` topology reaches the GPU as vertex/index buffers, the `.ctt`
heights overwrite the vertex Y (the engine's own `PositionWS.y = SampleTerrainHeightMap +
UnpackTerrainNodeHeightMap` rule), `MaterialIDs2`/`MaterialAlphas2` are uploaded as two
`R32_UINT` textures and sampled per pixel, `GritMap2` and the material set's diffuse/normal/spec/
height maps are uploaded and sampled, and the viewer's own 2-array bake is bound and sampled.

What **disappears** is the three things the engine streams *around* that base:

1. **the low-resolution tint and normal base rasters** — `TintsMap`, `TintMapLevels/BaseTextureData`,
   `AllNormalMapLevels/BaseTextureData` (3 × 149,127,168 B = 447 MB of the 1,462 MB island header)
   are read by nothing, so where a page is missing or not resident the viewer substitutes the
   **neutral tint (128,128,128)** and the **vertex normal** for what the engine fills from a
   4 px/WS block texture (`CStreamedTexture::GetBaseLevel`, `0x141dcf890`);
2. **most of the per-node normal pages, on the larger islands** — 34,816 finest-level page cells exist
   across 301 islands and one island may hold **80** RGBA8 slices at a time (80 MiB budget /
   1,048,576 B). **132 of 301 islands** ship more cells than that: 30,448 cells there, 10,560
   resident at best, so **19,888 cells (65 % of them)** are never resident while the camera is on
   that island; on `moderate_c_01` (768 WS) it is **80 of 1,206**;
3. **the tint atlas itself, on the three 768 WS islands** — a coverage-mask defect draws **576 of
   2,189** level-0 pages and skips **every** level-1 page (0 of 554), so the tint reaches only the
   world rectangle `[0,384)²` of a 768 WS island: **the other three quarters are the neutral
   `(128,128,128)` fill** (measured on the current build, §4.3).

Plus two smaller ones: the bake stores **2 uncompressed RGBA8 arrays** where the engine stores
**4 BC1/BC4 arrays**, so the same ~310 MiB buys **118** baked nodes instead of **763**, and every
node past the pool falls back to the per-pixel composite; and the material set's `ShaderType` is
honoured only by the env-gated shipped diagnostic, so **33 arctic islands (ice/`SubSurfaceTexture`)
and 41 Enbesa islands (vegetate shading)** run the temperate composition.

## 1. Vocabulary

Every row is exactly one of:

| class | meaning |
|---|---|
| **A** | the data exists in the shipped files and is **not read** |
| **B** | it is read but **not completely decoded** (a field, a level, a format, a validation is missing) |
| **C** | it is decoded but **not uploaded / bound / consumed** by the pass that needs it |
| **D** | it does not exist in the files: the engine generates it at load/frame time, or it is genuinely absent and `NOT FOUND` is the correct answer |
| **—** | no gap: the resource is read, uploaded, bound and sampled. Listed for completeness only |

"Delivered" always means: a pass binds it and a shader reads it. Extraction, decoding or a PNG is
not delivery.

**Evidence classes used below** — `PROVEN` (a shipped file/field, a `src` file:line, or an exe
address + instruction), `MEASURED` (a population count from a run, with the run named), `INFERRED`,
`UNKNOWN` with what was tried.

**Runs cited** (all on `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`):

| run | build | command | what it measures |
|---|---|---|---|
| `c8ee3e46` | `src/.../bin/Release/net10.0-windows` @ 2026-11-10 19:54 | `IslandViewer <game> moderate_3rdparty06_01 --size 64x64` | 128 WS island, all terrain stages |
| `cae61de2` | same build @ 2026-11-10 20:29 | `IslandViewer <game> moderate_c_01 --size 64x64` | **768 WS island**, 1,206 normal cells, tint fallback |
| `all-island-logs` | 2026-11-08 build | 302 logs, one per island (`%TEMP%\opencode\all-island-logs\*.out.txt`) | per-island population totals (tint levels, page counts) |

The 2026-11-08 build predates this source tree. Where a population number comes from it, the row
says so and the current build's rule is checked separately (the two rules are identical for page
residency and tint level selection; the 768 WS island was re-run today to confirm).

---

## 2. Pages and LOD (Anno 1800)

### T1 — `.ctt` height pages → vertex Y, normals

| field | value |
|---|---|
| resource | height page bands: `Downsampled` (66², u16) + 3 × `Deltas` (528²/264²/132², u8), `ScaleFactor`, `QuantBits` |
| archive path | `data/<root>/sessions/islands/.../<island>/_gamedata/<island>/normalmaps/<L>/<x>x<y>.ctt` — **52,547** files, L0-L6 |
| reader | `src/IslandEditor.Sequence/IslandPages.cs:54-80` (`HeightPageReader`, `_CTT`/zlib at `:310-341`) → `src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:112-262` |
| decode | `IslandEditor.Viewer/Terrain/HeightPageSynthesis.cs:13-91` = shipped `terrain_compress.fx:110-128, 214-222` `csSynthesize`; `TerrainHeightPages.Page.cs:51-76` (`h·256−128`) |
| last stage | `TerrainBuilder.NearPath.cs:40-96` overwrites every vertex Y from the page field, then `Dx12Viewer.Terrain.cs:283-303` (`Load`) → `ID3D12Resource` vertex buffer, drawn at `Dx12Viewer.Terrain.cs:1346-1356` |
| engine | `terrain.fxh:733-745` `PositionWS.y = SampleTerrainHeightMap(xz) + UnpackTerrainNodeHeightMap(...)`; the stored `.tmc` Y is "effectively overwritten"; bands uploaded as a 16-bit mip chain by `CHeightPage::UploadPages 0x141dd41c0` |
| class | **—** (delivered) |
| measured | `moderate_3rdparty06_01`: 63 pages (L0 44, L1 14, L2 4, L3 1), 17,563,392 texels, 32 texel/WS at L0; `moderate_c_01`: 1,787 pages, **1,822,348/1,822,348 vertices** take their Y from the pages, 0 from the coarse map, 0 from `.tmc`; page vs `CoarseHeightMap` mean \|Δ\| **0.009 WS** max 1.51 WS (4,225 samples) |
| change | none for delivery. The `.ctt`→page reconstruction is a CPU port of a GPU kernel (2-4 s/768 WS island); a compute pass would remove the CPU cost, not a gap |

### T2 — the GPU height texture the engine builds from those bands

| field | value |
|---|---|
| resource | 16-bit height texture (band 0 as mip 0, bands 1-2 as mips) |
| exists in files | **no** — `D` by definition: built at load from T1's bands |
| reader | none in `src` (no height texture is created anywhere: `grep ID3D12Resource` over `Terrain/*.cs` finds vertex buffers, normal pages, tint, material maps, grit only) |
| engine | `CHeightPage::UploadPages 0x141dd41c0` (cited `READER-CTTPAGE.md` §3.3); sampled through `cLinearMirrorSampler` (`functions_terrain.fxh:216-224`) |
| class | **D** |
| change | none required — the viewer consumes the same numbers on the CPU. Record in the reader doc that the GPU height texture is engine-runtime, not a missing asset |

### T3 — per-node normal pages (`csComputeNormalMap` → BC5 in the engine, RGBA8 here)

| field | value |
|---|---|
| resource | per-node tangent/object-space normal page, `PageSize`² per `PageSize·2^L·UnitScale` WS |
| archive path | derived from T1; engine target `TerrainCompress.NormalTexBC5` (`0x1c`, BC5) |
| reader | `TerrainHeightPages.Sampling.cs:17-49` (`BuildNormalPage`, shipped kernel `terrain_compress.fx:297-304`), `TerrainHeightPages.cs:126-134` (`FinestPageCells`/`FinestPageInterior`) |
| GPU | `Dx12Viewer.Terrain.cs:25-79` — `Texture2DArray` **`R8G8B8A8_UNorm`**, `_pageInterior`², `_pageSlices` slices; indirection `R16_UInt`; residency fill `:87-197` |
| descriptor | heap slots 24/25 → `t23`/`t24` (`Dx12Viewer.Pipelines.cs:60`), declared `Terrain.hlsl:143-144` |
| shader | `Terrain.hlsl:794-832` (normal overwrite + `FIX_BACKWARD_NORMALS` + cavity from 4 taps), `:1150-1158` (bake), `:819-829` |
| engine | `terrain.fxh:857-886` samples `cNodeNormalMap` (`BC5`), the streamed page or the base level (`GetBaseLevel 0x141dcf890`); `csComputeNormalMap` writes BC5 at page resolution |
| class | **B** (two findings: the RGBA8-vs-BC5 format, and the levels that get no page) + **C** (one finding: residency/base fallback) — see `why` |
| why | (a) **format (B)**: RGBA8 = 4 B/texel vs BC5 = 1 B/texel, so the same byte budget holds 1/4 of the pages; (b) **levels (B)**: only `FinestLevel` cells get a page (`Sampling.cs:19-22` returns `null` for any other level) — on `moderate_3rdparty06_01` that is **44 of 64** L0 cells (the island declares 22 cells with no file: 20 L0 + 2 L1), and those 20 L0 cells get **no** page normal even though a coarser page covers them; (c) **residency (C)**: `_pageSlices = min(shipped, 80 MiB / 1,048,576 B) = 80` (`Dx12Viewer.Terrain.cs:58`); (d) **no base fallback (C)**: cell with slice 0 = no per-pixel normal at all |
| measured | `moderate_c_01`: **1,206** finest-level cells, **80** resident → 1,126 cells (93 %) sample the vertex normal. `moderate_3rdparty06_01`: 44/44 resident, 20 of 64 L0 cells have no page. Population (2026-11-08 logs, same rule): 34,816 finest-level cells over 301 islands; **132/301 islands** ship more cells than the 80-slice budget (30,448 cells, 10,560 resident at best, **19,888 never resident**) |
| change | (1) upload `AllNormalMapLevels/BaseTextureData` as the slice-0 fallback (R2 below) — it is the engine's own base level; (2) build pages for coarser levels instead of returning `null` (`Sampling.cs:19`); (3) store BC5 instead of RGBA8 (`Dx12Viewer.Terrain.cs:64,68`) — 4× the slices for the same budget, which is what makes (1) and (2) cheap |

### T4 — `.tmc` mesh chunk pages → vertex/index buffers

| field | value |
|---|---|
| resource | 1,024 clusters per page, 16-byte vertex (`NuggetVertexCodec`), u16 indices, ground-object records |
| archive path | `.../meshes/<L>/<x>x<y>.tmc` — **26,339** files, L0-L10; 3,501 with geometry, 22,838 shipped-empty (86.7 %) |
| reader | `src/IslandEditor.Sequence/IslandPages.cs:103-186` (`MeshPageReader`) → `TerrainBuilder.MeshPages.cs:121-278` (`DecodePage`, `AppendChunk` `:247`, `ReadGroundObjects` `:180-244`) |
| decode | `src/IslandEditor.Core/Data/NuggetVertexCodec.cs:81-89` (shipped stride proof `0x141ddf2dd..0x141ddf2fb`) |
| last stage | `TerrainBuilder.Partition.cs` → `TerrainChunk` → `Dx12Viewer.Terrain.cs:283-303` `Load()` → `StaticBufferUploader`, drawn `Dx12Viewer.Frame.cs` (indexed instanced) |
| engine | `0x141ddecd0` reads the page (16-byte vertex, 2-byte index, no field interpretation); the node's own chunk is drawn at its quadtree level (`CreateTerrainQuadNode 0x141de21d0`) |
| class | **—** for the `.tmc` → vertex/index delivery (the LOD loss is T5) |
| measured | `moderate_c_01`: 775 mesh pages, **36 used at L2**, 1,865,602 triangles, 77,498,192 B resident (budget 83,886,080 B) |
| change | none for the drawn level. See T5 for the levels that are decoded and not drawn |

### T5 — LOD levels (mesh + height) and the per-node LOD draw

| field | value |
|---|---|
| resource | mesh levels L0-L10 and height levels L0-L6 |
| reader | `TerrainBuilder.MeshPages.cs:20-67` (`DecodeMeshLevels`: `break` at `level > finestLevel`), `:75-118` (`RecordCoarseRawChunks`, L≥finest+1) |
| last stage | coarse chunks stored as `TerrainMesh.RawChunks` (`MeshPages.cs:113`) — consumed **only** by the env-gated shipped paths (`Dx12Viewer.ShippedTerrainBake.cs:395-396`, `Dx12Viewer.ShippedTerrainBakeLive.cs:140-160`); the merged mesh draws one level |
| engine | per-node quadtree LOD: `CreateTerrainQuadNode 0x141de21d0` (`ENGINE-TERRAIN-SCENE-GRAPH.md` §2.1, `TERRAIN-BAKE-PORT.md` §9); each drawn node owns a bake slice at its own level (512 texel/WS near the camera, `TERRAIN-BAKE-PORT.md` §8) |
| class | **C** (decoded, never drawn — except in the shipped diagnostic) |
| measured | `moderate_c_01`: L2 36 pages used; **11,630 coarse chunks from 19 pages** kept and not drawn; "lod levels emitted 1: 2" |
| change | draw the selected level per node from `RawChunks` (the pool and the selection already exist: `TerrainNodeSelection.Select`, `Dx12Viewer.Terrain.cs:1279`), or state that the merged single level is the accepted design and drop `RawChunks` from the default path. Height levels are *not* affected: `TerrainHeightPages.Sampling.cs:108-128` walks all levels finest-first |

### T6 — `AllNormalMapLevels/Levels/None/Flags`, `TintMapLevels/Levels/None/Flags`

| field | value |
|---|---|
| resource | per-level page-occupancy bitmaps (`map` Int8, `width`, `height`) |
| reader | `IslandSceneLoader.cs:671-695` (`FlagPages`) — every byte of every level decoded into `TerrainPageKey` |
| last stage | page sets (`IslandSceneLoader.cs:47-52`, `:209`), cross-checked by `IslandGeometryAudit.cs:280-320` |
| class | **—** |
| change | none. (The *contents* are decoded; only the page file presence is cross-checked, which is the correct use) |

---

## 3. `rd3d.data` terrain blocks (Anno 1800)

All blocks live in `<island>.a7m|rd3d.data`; the offsets below are `CTerrainIsland` fields
(`READER-RD3D-HEADER.md` §4) not file offsets.

### R1 — `Terrain/MaterialIDs2` + `Terrain/MaterialAlphas2` (the material map)

| field | value |
|---|---|
| resource | 6 × 5-bit ids per 2×2 block (`MaterialIDs2`, 74.6 MB) and 6 × 5-bit weights per texel (`MaterialAlphas2`, 298.3 MB) |
| reader | `IslandSceneLoader.cs:202-203` → `Core/Data/TerrainMaterialMap.cs` (block/texel unpack, `functions_terrain_internal.fxh:54-83`) |
| GPU | `Dx12Viewer.Terrain.cs:751-752` → `UploadUIntTexture` (`:910-942`), `R32_UINT`, `t14`/`t15` |
| descriptor | heap slots 14/15 (`Terrain.hlsl:134-135`), inside the pixel table `Dx12Viewer.Pipelines.cs:53-65` |
| shader | `Terrain.hlsl:410, 530, 614-625` (block fetch + 4-tap bilerp + 5-bit unpack) |
| engine | `cMaterialIDTex`/`cMaterialAlphaTex` = `island+0x498/+0x4A0` (`RD3D-TERRAIN-BAKE.md` §7.4/§8.3), same one-word-per-texel packing |
| class | **—** (delivered), with one **B** sub-item |
| B item | `MaterialMapWidth/Height` and `MaterialIDBlockSize` are *not* cross-checked against the packed array lengths (`IslandSceneLoader.cs:160-164` reads them; `READER-RD3D-HEADER.md` finding 5). A short payload would render a misaligned map with no message. `TerrainMaterialMap` throws on an out-of-range read (`:218,229,286`), which is a crash, not an omission |
| measured | `moderate_c_01`: 1536² material map, block 2, ids 589,824/589,824 and alphas 2,359,296/2,359,296; uploaded as `ids 768x768 R32_UINT`, `alphas 1536x1536 R32_UINT` |
| change | assert `(MaterialMapWidth/MaterialIDBlockSize)² == ids.Length` and `MaterialMapWidth² == alphas.Length` and print `RenderOmission` on mismatch |

### R2 — `Terrain/AllNormalMapLevels/BaseTextureData` (the normal base raster)

| field | value |
|---|---|
| resource | `width`/`height` = **world size** (64…768), `map` = `w·h·8` B (one 8-byte BC1 block per world-unit cell ⇒ **4 px/WS**) |
| population | present 301/301; the block (`width` + `height` + `map`) totals **149,127,168 B**, read by **nothing** |
| reader | none (`grep BaseTextureData src` finds only the schema XML and doc comments) |
| engine | the base level of the streamed node-normal texture: `CStreamedTexture::GetBaseLevel 0x141dcf890` returns `this->texture` when no page is ready (`RD3D-TEXTURES.md` §3.2); `IslandBaseTexture` is created BC1, `4·w × 4·h` px, 1 mip (`RD3D-TEXTURES.md` §3.1). It is what `cNodeNormalMap` samples outside a resident page |
| class | **A** |
| change | read `width/height/map`, wrap as BC1 (the repo's own `DdsTexture`/`RawDds` handles `DXT1`), upload as a second texture and sample it where the page indirection is 0 (`Terrain.hlsl:802-809` else-branch). That single change closes the 1,126/1,206 non-resident cells of T3 with the engine's own data instead of the vertex normal |

### R3 — `Terrain/TintMapLevels/BaseTextureData` (tint base raster of the streamed tint texture)

| field | value |
|---|---|
| resource | same shape as R2: `w·h·8` B map; block total **149,127,168 B**, 301/301 |
| reader | none |
| engine | base level of the streamed tint texture (`cNodeTintMap`), read by `terrain.fxh:1398-1401` `SAMPLETEXTURE2D_UPSCALED(cNodeTintMap…)` + `UncompressTintColor` |
| class | **A** |
| change | same as R2 but for `t0`: fill the tint atlas's missing cells from it (see §4.5) |

### R4 — `Terrain/TintsMap` (the island-wide low-res tint)

| field | value |
|---|---|
| resource | `width`/`height` = world size, `map` = 4 words (8 B) per **4×4 block** (`READER-CODE-DEFAULTS.md` §4.1: `0x141e277d1 and r8d,0xfffffff8`, consumer `0x141dd724d mov rdx,[rax+rcx*8]`); grid = `(TintMapWidth>>2)²` (`0x141dd7187..0x141dd71a2`). **149,127,168 B total** |
| reader | none. Only the provenance ledger names it (`GameProfiles.cs:23,61-63`) |
| engine | the block palette the engine converts into `TerrainIsland TintTex` (`0x141dd5f60`, `island+0x4a8`, format `0x21` BC1, `TintMapWidth × TintMapHeight` px = **4 px/WS**), the global `cTerrainTintTex` resolved once at `0x141eb7590`; sampled by `terrain.fxh:1415-1417 SampleTintMap(nonMirroredPosWS)` = the shader's own "Old low-res tint map" branch |
| class | **A** |
| change | read it and build the low-res tint texture; it is the *whole-island* tint the viewer's neutral fill stands in for. 8 B per 4×4 block is exactly one BC1 block: upload the payload as BC1 with no re-encode |
| UNKNOWN | whether `TintsMap` and `TintMapLevels/BaseTextureData` are the same raster: same payload size on every island, same leading values, different content after them (`READER-BUNDLE-2026-11-10.md` §3.2/§3.4). Both are unread; the low-res texture needs one of them, and the engine builds two different textures from them, so **both** are probably needed (documented as UNKNOWN, not guessed) |

### R5 — `Terrain/SlushMap` (37,281,792 B)

| field | value |
|---|---|
| resource | `width`/`height` + `map`; the element stride is 8 B (`READER-CODE-DEFAULTS.md` §4.1 — same helper as `TintsMap`, `and r8d,0xfffffff8`); block total **37,281,792 B** over 301 islands |
| reader | none |
| engine | `cTerrainSlushTex` is sampled only by `SampleSlushMap` → `BlendTerrainSlush` (`functions_terrain.fxh:184-190, 488-537`), and **that function has no caller in any of the 156 shipped 1800 shader sources**; `ENABLE_TUNDRA_SHADING` appears only in a `#ifdef` (`terrain.fxh:1259`) and is defined nowhere in those 156 files. Same conclusion as `RENDER-GAPS-2026-11-10.md` §0 |
| class | **D** (correctly unread) |
| change | none. Print one `RenderOmission` line naming the block as engine-dead, so a future reader does not "fix" it. Caveat: the compiled `.fxo` local-define lists were not re-dumped in this session — if a shipped variant defines `ENABLE_TUNDRA_SHADING`, re-open this |

### R6 — `Terrain/GritMap2` (grit `.r`, cliff `.g`)

| field | value |
|---|---|
| resource | `width`/`height` = world size blocks, `map` = 16 B/block, BC5 payload |
| reader | `IslandEditor.Viewer/Terrain/TerrainGritMap.cs:185-272` (wraps the payload in a BC5U DDS header and decodes with the repo decoder `:281-301`) |
| GPU | `Dx12Viewer.Terrain.cs:1076-1087` → RGBA8 `t21` (`grit, cliff, 0, 255`); prop table slot 11/12 (`Dx12Viewer.Props.cs:1058`) |
| shader | terrain `Terrain.hlsl:710` (`gritMapTex.Sample(anisoMirrorSampler…)`) inside the cliff/grit composite `:684-760`; props `Prop.hlsl:54` |
| engine | `cTerrainGritTex` = `island+0x4b0` format `0x27` (`RD3D-TERRAIN-BAKE.md` §7.4), `BlendTerrainGrit` (`functions_terrain.fxh:316-479`) |
| class | **—**, with one **B** note |
| B note | the prop path samples the coverage with a **wrap** sampler where the shipped code uses `cLinearMirrorSampler` (the viewer's own `RenderOmission` says so; identical inside the island, so no visible loss today) |
| measured | `moderate_c_01`: 384×384 blocks → 1536² texels (2 px/WS), grit 12.6 % non-zero, cliff 5.8 % |

### R7 — `Terrain/CoarseHeightMap` (149.7 MB)

| field | value |
|---|---|
| resource | `(2·WS+1)²` int16, 0.5 WS/texel |
| reader | `Core/Data/CoarseHeightMap.cs`, `CoarseHeightSampler.cs`, `Terrain/PropTerrainHeight.cs:90-141`, `TerrainBuilder.HeightSources.cs:19-46` |
| GPU | `Dx12Viewer.Props.cs:1159-1189` → `R32_Float` prop height texture (`t5` of the prop table, read by the prop **vertex** shader `prop_simple_pbr.fx:285-289`); `Dx12Viewer.ShippedTerrainBake.cs:285` slot 11 |
| other consumers | terrain Y fallback where no page covers a point (`TerrainBuilder.NearPath.cs:65-69`), normal fallback (`TerrainBuilder.Colors.cs:75` warning), prop-terrain cull bounds |
| engine | `CTerrainIsland::GetHeight 0x141dd8730` (`ix = (int)(2x+0.5f)`), `SampleTerrainHeightMap` in the terrain VS (`terrain.fxh:733-745`) |
| class | **—** |
| measured | `moderate_c_01`: 1537² field; used for **0** of 1,822,348 vertices (the pages cover everything) but for prop adaptation (9,531 `prop/instance/adapt` ops in `trace.tsv`) |

### R8 — `Terrain/ActiveMap` (`x`,`y`,`bits`; 54,048 B total)

| field | value |
|---|---|
| resource | active-area bit grid, one bit per cell (32 cells per u32) |
| reader | **none.** `Core/Data/ActiveMapGridMaskCodec.cs` exists and has **no caller** (`grep ActiveMapGridMaskCodec src`) |
| engine | read by the island serializer at `0x141dd7101` (`READER-RD3D-HEADER.md` §4) into the island object; its *consumer* is not established in any doc — the codec's own comment infers 8 WS/cell |
| class | **A** |
| change | read + print the mask; then either consume it (if a consumer is found) or record it with a `RenderOmission`. Do not invent a use |
| UNKNOWN | the consumer. Not established by `READER-RD3D-HEADER.md`, `ISLAND-DATA-AUDIT.md` or `READER-CODE-DEFAULTS.md`; a Ghidra pass on the reader's `this+0x298` would be needed |

### R9 — `Terrain/CoarseDisplacementMap`

| field | value |
|---|---|
| 1800 | **absent**: 0 of 15 sampled documents carry it (`docs/anno117/19-PORT-PROTOTYPE.md` §2, `14-PORT-SCHEMA.md:219`) — nothing to read, nothing to print |
| 117 | present **145/145** (`u8` map + `width`/`height`), never read by this tree — see §7 |
| class | **D** for 1800 |

---

## 4. Tint pages and the tint atlas (Anno 1800)

### 4.1 The resource

| field | value |
|---|---|
| resource | tint page: `DXT1` (BC1) 512×512, **one mip**, YCC-packed (the shader decodes with `UncompressTintColor`, `functions_terrain.fxh:95-126`) |
| archive path | `.../tintmaps/<L>/<x>x<y>.dds` — **69,658** files, L0-L6 |
| reader | `Terrain/TintAtlas.cs:318` (`DdsTexture.Decode` — mip 0 only, harmless: these files ship exactly 1 level, `READER-DDS-2026-11-10.md` §1.1) |
| GPU | `Dx12Viewer.Terrain.cs:448-507` → **`R8G8B8A8_UNorm`, whole-island, 1 mip**, `t0` (heap slot 0) |
| descriptor | `Terrain.hlsl:99`, table `Dx12Viewer.Pipelines.cs:53`; also prop table slot 0 (`Dx12Viewer.Props.cs`) |
| shader | `Terrain.hlsl:1043-1062` (YCC decode + `saturate(albedo*tint)`), props `prop_plant.fx:473-490` / `prop_terrain.fx:564-568` |
| engine | per-node streamed page `cNodeTintMap` (`cTrnTintPageParams.w != 0`, `terrain.fxh:1395-1401`) **or** the island-wide 4 px/WS `cTerrainTintTex` (`terrain.fxh:1414-1417`); which one the retail build takes is UNKNOWN (`TINT-COMPOSITION.md` §8) |
| class | **C** (see 4.2-4.4: the atlas is bound and sampled, but a large part of the island never reaches it) |

### 4.2 Level selection — 3 of 301 islands lose level 0

`TintAtlas.cs:159-179` picks the **finest shipped level whose whole-island atlas fits the D3D12
16384 edge**. MEASURED: **299 islands use L0, 3 use L1** (`005-moderate_c_01-ws768`,
`033-colony03_a03_01-ws768`, `135-colony01_c_01-ws768`), all at 12,288². The engine streams level 0
per node at every size, so on those three islands the tint base is **half the resolution** the
shipped data allows.

### 4.3 The coverage mask drops three quarters of the island — MEASURED defect

`TintAtlas.cs:245` computes `blocksPerPage = max(1, round(span / finestTintSpan))`. When
`finestTint = 1` (the 3 islands above) `span(L0) = 16 WS` and `finestTintSpan = 32 WS`, so
`blocksPerPage = max(1, 0) = 1`. Two consequences, both in `TintAtlas.cs:246-304`:

* the mask's block coordinate is the **page index** (`pageX * 1`), while the mask grid is the
  **32-WS cell grid** (24 × 24 for 768 WS). Pages with `pageX ≥ 24` or `pageZ ≥ 24` fall outside the
  mask (`blockX1 <= blockX0`), so `allCovered` stays true and they are skipped;
* after the first 576 pages every one of the 24 × 24 cells is marked covered (`:298-304`), so every
  L1 page — one per cell — is skipped as well.

`Draw` itself places a page at its own world rectangle (`TintAtlas.cs:405-431`), so the pages that
survive land correctly: level-0 tint covers `[0, 24·16) = [0,384) WS` in x and z, i.e. **one quarter
of the island**. The other three quarters keep the neutral fill written at `TintAtlas.cs:200-216`.

Run `cae61de2` (`moderate_c_01`, 768 WS, current build):

```
tint  per level: L0 found 2189 drawn 576 missing 115  L1 found 554 drawn 0 missing 22  L2 found 140 drawn 0 …
tint  atlas 12288x12288  2933 page(s) at tint LOD 0/1/2/3/4/5/6  141 page(s) missing
timing tint atlas: … 576 drawn page(s)
```

576 = 24 × 24 = the number of atlas cells, i.e. exactly the pages whose index fits the mask. The
2026-11-08 build produced the identical line for the same island, so this is not a regression. The
encoded mean (`0.503, 0.507, 0.503`, `128/255 = 0.502`) is *consistent* with a majority-neutral atlas
but is not proof — the shipped tint is close to neutral on average; the proof is the count and the
code path above.

### 4.4 Pages found but not drawn elsewhere: none

MEASURED over the 302 all-island logs: only those 3 islands have `L0 drawn < L0 found`; the other
299 draw 100 % of the L0 pages they find. Coarser levels are legitimately skipped where a finer
level covers the cell (L1 13,983 found / 3,138 drawn, L2 4,221 / 1,406, …).

### 4.5 Missing pages fall back to *neutral*, not to the shipped low-res tint

Declared grid cells with no shipped page: **16,717** across 301 islands (e.g. 141 on
`moderate_c_01`, 5 on `moderate_3rdparty06_01`). `TintAtlas.cs:264` counts them, `:348-356` logs
one `NF-TINT`, and the atlas keeps `(128,128,128)`. The engine fills that area from
`TintsMap`/`TintMapLevels/BaseTextureData` (R3/R4) — 4 px/WS of real tint that is shipped on every
island and read by nothing.

### 4.6 Cost (not a gap, but relevant to the fix)

| island | atlas | VRAM (RGBA8) | build time |
|---|---|---|---|
| `moderate_3rdparty06_01` (128 WS, L0) | 4096² | 67 MB | 131 ms |
| `moderate_c_01` (768 WS, L1) | 12288² | **604 MB** | 1798 ms |

The engine's equivalent is BC1 (0.5 B/texel) + streamed pages. Uploading the atlas as **BC1** would
cut the 12,288² case from 604 MB to **76 MB** (and 4096² from 67 MB to 8.4 MB). BC1 alone does not
fix 4.2: 768 WS at level 0 is 24,576², still past the 16,384 edge, and even as BC1 it would be
302 MB — so the L0 option needs the 2×2 split (or per-node streaming), but BC1 makes that split
affordable.

### 4.7 Change

1. Fix the mask grid (`TintAtlas.cs:186-187, 245-246`): size `covered` (and `atlasPagesX/Z` used by
   it) in units of the **finest shipped** span, not the chosen atlas span, and convert a page rect to
   that unit with `round(span / finestShippedSpan)`. A 16-WS page then marks one 16-WS block out of
   the 48 × 48 grid and L1 marks four, so L1 fills only the gaps. (3 islands; 1,613 L0 + 554 L1
   pages currently dropped.)
2. Fill page-less cells from `TintsMap` (R4) instead of the neutral 128 (16,717 cells, every island).
3. Upload the atlas as BC1 (or a Texture2DArray of pages) instead of RGBA8 (`:461`), and account it
   in `TextureMemoryBudget` — 604 MB is currently outside every budget line.
4. Consider 2×2 atlases on the three 768 WS islands so level 0 fits; or stream pages per node as the
   engine does. Either is a bigger change than (1) and should follow it.

---

## 5. Material set XML (Anno 1800)

`data/config/engine/material_sets/<region>_01.xml` (+ `data/dlc03/config/...` for arctic).
Population (2026-11-08 logs): `south_america_01` 126 islands, `terra_01` 99, `arctic_01` **33**,
`colony02_01` 26 + `colony_02_dlc10_scenario02` 14 + 1 story island (**41**), `terra_01_campaign_uncle`
2, `terra_01_st` 1.

| field | reader | GPU / shader | engine | class | change |
|---|---|---|---|---|---|
| `<DiffuseFileName>` (+ `_0.._4.dds` ladder) | `TerrainMaterialColors.cs:308-350`, `IslandTextureMipChain`, `TextureQuality` | `t0 space1` map 0 (`Dx12Viewer.Terrain.cs:780-811`), sampled `Terrain.hlsl:207` | `cDiffuseTexture` = `m+0x100` (`RD3D-TERRAIN-BAKE.md` §8.5) | **—** | none; 28/28 decoded on both sampled islands; the 112 map textures (BC1/BC4/BC7, 109.8 MiB) upload as block-compressed bytes unchanged |
| `<NormalFileName>` | `:357-373` | `t0 space1` map 1, triplanar `Terrain.hlsl:120-206` | `cNormalTexture` = `m+0x118`, gated on `+0x175` | **—** | none; 28/28 |
| `<SpecFileName>` | `:380-390` | `t0 space1` map 2 | `cSpecTexture` = `m+0x110`; its **.r** is the gloss in the baked spec array (`GroundBake.hlsl:260`) | **B** | the viewer uses only one scalar gloss per texel and never builds a spec array (§6). The map is delivered for the per-pixel path but lost in the bake |
| `<HeightFileName>` | `:393-403` | `t0 space1` map 3; `CompositeHeightAt` + 4-tap bump `Terrain.hlsl:890-975` | `cHeightTexture` = `m+0x108`; baked into the 256² BC4 height array | **B** | height is evaluated per pixel instead of baked (`Dx12Viewer.Terrain.cs:1141-1175` writes it into `normal.a` at 512²) |
| `<Repetition>` | `MaterialSetParser.cs:28` | `t19` param table `.x` (`Dx12Viewer.Terrain.cs:989`) | `cTrnBakeSplatData.y` per material (`0x141de7470`) | **—** | none |
| `<AlphaSharpness>` | `:29` | `t19` `.y` | `cTrnBakeSplatData.z` | **—** | none |
| `<GritEnabled>` / `<GritDirection>` / `<GritSlopeThreshold>` | `:33-43` | `t19` `.z` bit0 + `t19` second row (`:969-975`) | two splat loops `0x141de6f50` / `0x141de70be`; `GetGritCoverage` (`functions_terrain_internal.fxh:183-190`) | **—** | none; splat order implemented (`:976-988`) |
| header `<CliffDiffuseTexture>` + `CliffTiling/AlphaSharpness/Slope` | `SlopeLayers.cs:118-143` | `cliffTex t2` (`Terrain.hlsl:716-717`), `_cliffTilingRec` | `cCliffDiffuseTex` + `BlendTerrainGrit` (`terrain.fxh:1098-1167`, `cCliffTilingRec` `:1104`) | **—** | none |
| `<CliffNormalTexture>` + `CliffTiling` | `SlopeLayers.cs:22-65` | `cliffNormalMap t20` (`Dx12Viewer.Terrain.cs:864-871`) | `cCliffNormalTex`, blended into the **baked tangent-space normal** `terrain.fxh:1090-1187` | **C** | the viewer composites it in **world** space and has no baked tangent-space normal (its own `RO-CLIFF` line). Fixed by §6.4 (a tangent-space normal array) |
| header `<GritDiffuseTexture>` + `GritTiling/AlphaSharpness/Slope` | `SlopeLayers.cs:118-143` | `gritTex t22` (`:880-887`) | `cGritDiffuseTex` + `BlendTerrainGrit` | **—** | none |
| header `SlushDiffuse/Normal/HeightTexture`, `SlushTiling/AlphaSharpness/Slope` | **not read** | — | `BlendTerrainSlush` has **no caller** in 156 shipped sources | **D** | none; print the same one-line `RenderOmission` as R5 |
| `<ShaderType>` | `TerrainMaterialColors.cs` (`ShaderType`, `SetPath`) → `Terrain/TerrainVariant.cs:For` (selector, printed every run: `variant  <set>  ShaderType n -> <effect>`) | **Arctic delivered**: `ENABLE_ARCTIC_SHADING` define on `PSMain`/`PSReflect`/`PSBake` (`Dx12Viewer.Pipelines.cs:CompileTerrainShader`) with the shipped `GetArcticTerrainGloss` + `AdjustArcticTerrainSpecOnGrit` (`Terrain.hlsl` in `ComposeTerrainMaterials`) | effect table `0x1451f56f0` = `terrain` / `terrain_arctic` / `terrain_africa`; `arctic_01.xml` = 1, `colony02_01.xml` = 2 (`ANNO1800-SHIPPED-TERRAIN-EFFECT.md:22-24`) | **B** for 1, **C** for 2 | `ShaderType 1`: gloss is now the shipped ice/snow pair instead of reading `spec.r` as gloss. Still not drawn on Arctic: `AddArcticTerrainIceEffect` (needs `cTerrainSubSurfaceTex` + `VtxToCamTS`; no free descriptor slot at the 64-dword root cost and no tangent on the terrain vertex) and `GetArcticTerrainSubSurfaceScattering` (needs `GetShadowDelta`) — both printed per run. `ShaderType 2` (Enbesa, 41 islands by set) stays temperate and printed: its overlay multiplies `cTerrainVegetateMask`, a session texture with no island-side source. See §5b for the measured A/B |
| `<SubSurfaceTexture>`, `SubSurfaceTiling/Distortion/Depth` | **only** in the env-gated shipped path (`Dx12Viewer.ShippedTerrainDraw.cs:114-116,132-134`) | never bound by the viewer's terrain PS | `cTerrainSubSurfaceTex` under `ENABLE_ARCTIC_SHADING` (`terrain.fxh:1304-1318`); ice `spec.r`, snow `spec.g` (`:1296-1302`) | **C** | the *gloss* half of the Arctic model is delivered (above). The ice sub-surface is blocked on the **spec channel at surface time**: psTerrain reads `ice` from `cBakedSpecTexArray` (`terrain.fxh:1296-1302`), and the viewer's bake stores 2 arrays where the engine stores 4 — computing the blend inside the composite instead would bake the camera-dependent parallax offset and the glint with the top-down bake view. Delivered with §6.4 item 1 (a spec array); a descriptor slot is not the blocker (ranges are free at 1 DWORD per root parameter, and heap slot 26 / `t25` is unclaimed) |
| header `<VegetateDiffuseTexture>` (exe string `0x1451f6208`) | only `ShippedTerrainDraw.cs:137-139`; the viewer's own path never reads it | never bound | `ENABLE_AFRICA_SHADING` (`terrain.fxh:1323-1331`, `SampleVegetateMask` + `cTerrainVegetateDiffTex`) | **A** | bind it and port the Africa block; needed by the Enbesa sets. The mask it multiplies (`cTerrainVegetateMask`, `session+0x78`) is a **session** texture with no island-side block — that half is **D** (UNKNOWN source) |
| `<ObjectFileName>` | read, skipped | — | `.prp` documents, not terrain layers | **D** (by design) | none (already a printed `RenderOmission`) |
| per-material `DetailTexture` / `DETAIL_TEXTURE_ENABLED` block | n/a | missing from `Terrain.hlsl` | `terrain.fxh:1272-1294` high-passes `cCliffDiffuseTex` | **C** | port the block; the texture is already bound at `t2` |

---

## 5b. The surface-model selector — how one viewer serves every region

Date added: 2026-11-11. This is the mechanism behind the `<ShaderType>` row above.

**Selector.** `TerrainMaterialColors.Load` now reads the material set's `<ShaderType>` into
`TerrainMaterialColors.ShaderType` (`TerrainMaterialColors.cs`), and `Terrain/TerrainVariant.cs`
turns it into the model the run uses: `0 -> terrain`, `1 -> terrain_arctic`, `2 -> terrain_africa`
(the engine's own table `0x1451f56f0`, indexed by `island+0x2f0`). The value comes from the
island's own `rd3d Terrain/MaterialSetFileName`, so no region name is written anywhere in `src/`
and a new material set needs no code change. Every run prints one line:

```
variant  data/dlc03/config/engine/material_sets/arctic_01.xml  ShaderType 1 -> terrain_arctic (ENABLE_ARCTIC_SHADING: ...)
```

An island whose set has no `<ShaderType>` prints `NOT FOUND  variant: <ShaderType> is not in …`
and runs the temperate composition — labelled, never assumed.

**What is compiled.** `Dx12Viewer.TerrainShaderSource` prefixes the island's defines to the terrain
shader source; `CompileTerrainShader` is used for `VSMain`, `PSMain`, `PSReflect` and `PSBake`, so the
bake stores the same surface the beauty pass draws. The water entry points keep the undefined source
(`water_ocean.fx` has no such branch). For `ShaderType 1` the define turns on the shipped blocks:
`GetArcticTerrainGloss` (`functions_terrain.fxh:671-679`) and `AdjustArcticTerrainSpecOnGrit`
(`:662-667`) called where `terrain.fxh:1264`/`:1296-1302` call them — the spec map's `.r`/`.g` are
*iciness*/*snowness*, not a gloss channel, so the gloss becomes the fixed 0.75 (snow) / 0.8 (ice) pair.

**Measured (frame diff, deterministic).** Two runs of the same build differ on the plants (wind clock)
but not on terrain, so the A/B uses `--scene-time 1000 --no-props`:

| island | set / ShaderType | sampled pixels | differing (>6/765) | max delta |
|---|---|---|---|---|
| `colony01_dggj_11` | `south_america_01`, 0 | 230,400 | **0** | 0 |
| `colony03_3rdparty09_01` | `arctic_01`, 1 | 230,400 | **7,264 (3.15 %)** | 56 |

So the define is provably inert on a temperate island and provably changes an Arctic one.

**D3D12 debug layer** (`--debug-device`, layer reported enabled): both islands exit 0 with no
error/warning message; the only non-zero row is the informational `d3d12:989`
(CheckFeatureSupport superseded by CheckFeatureSupport1), which the temperate build emitted before
this change as well.

**Still not drawn on Arctic** (printed per run, `terrain.arcticIce` / `terrain.arcticSss`):
`AddArcticTerrainIceEffect` needs the spec channel (`ice`) *at surface time*, and `psTerrain` reads it
from `cBakedSpecTexArray` (`terrain.fxh:1296-1302`). The viewer's bake stores two arrays where the
engine stores four, so computing the blend inside the composite would bake the camera-dependent
parallax offset and the `glintFactor` with the top-down bake view. It therefore waits for the spec
array of §6.4 item 1 — the descriptor is *not* the blocker (a range costs 1 DWORD per root parameter
and heap slot 26 / `t25` is unclaimed). `GetArcticTerrainSubSurfaceScattering` needs
`GetShadowDelta` over the shadow map. Both are the next Arctic items, not silent substitutions.

**Not drawn on Enbesa** (printed per run, `terrain.africa`): the vegetate overlay multiplies
`SampleVegetateMask` = `cTerrainVegetateMask`, a session texture (`session+0x78`) with no island-side
block, so the overlay is exactly zero. Porting the block without a source would only add dead code.

**Caveat on judging the Arctic look.** At the shipped framing the Arctic frame is still overexposed
(white cliffs), which is a separate, already-recorded defect: the island's own `gamedata.data` names
`DLC03_01.xml` while `ANNO1800-SHIPPED-TERRAIN-EFFECT.md:137` records the game using `dlc03_02`. Until
that is resolved the gloss difference is hard to see by eye even though it is in the pixels.

---

## 5c. The tangent frame is the game's own (2026-11-11)

The shipped `.tmc` vertex carries a tangent (`COLOR(2)`, `terrain.fxh:486`), and `NuggetVertexCodec`
already decodes it. It is now part of the GPU vertex (`TerrainVertex.Tangent`, stride 44 -> **56**,
input element `TANGENT` at offset 44), and `Terrain.hlsl` builds the engine's frame verbatim from it
(`terrain.fxh:561-572`: bitangent = `cross(T, N)`, both axes damped by their vertical component and by
`|N.y|`). The bump (`terrain.fxh:1172-1185`), the self-shadow trace (`:943-978`) and **parallax**
(`:918-936`, now ON, `PARALLAX_ENABLED` as the shipped High/Ultra variants compile it) all use it; the
inferred `T = -X` frame is gone from those blocks.

Verified: build 0 warnings; the frame renders with the D3D12 debug layer clean (only `d3d12:989`, the
CheckFeatureSupport deprecation notice); no smearing at the same camera where the old inferred frame
was left off.

Still on the inferred frame: the **cliff normal** inside `ComposeTerrainMaterials` (that function takes
world position + normal only, and `PSBake` calls it too), and `FIX_BACKWARD_NORMALS` compares against
the camera vector, not the frame. Both are listed rather than hidden.

---

## 6. The terrain bake (`terrain_baking.fx` / `terrain_compress.fx`)

### 6.1 What the engine bakes, per node

| stage | shipped source | output |
|---|---|---|
| `TerrainBakeSplat` (`vsBaking`→`psBakeSplat`), **once per material** with `cTrnBakeSplatData=(ID, Repetition, AlphaSharpness, 0)`, alpha blend, 4 MRT | `terrain_baking.fx` | albedo / height / gloss / normal 512²×4 |
| materials actually baked: `m+0x84==0` and bit `m` of the job's 32-bit "used material" mask | `RD3D-TERRAIN-BAKE.md` §8.4 | — |
| `TerrainBakeGritSplat` (`psBakeGritSplat`, reads the baked normal) | `terrain_baking.fx:445-459` | grit overlay |
| `TerrainBakeDecal` | `terrain_baking.fx` | terrain decals |
| `TerrainGenerateMip` (point copy, the source's own TODO) | `:679-684, 1155-1167` | mips 1..2 |
| `TerrainCompressDiffuse/Height/Spec/Normal` (`csCompressBC1/BC4`, YCC for diffuse) | `:1169-1205` | **4 arrays**: Diffuse 512² BC1×3, Height 256² BC4×2, Spec 256² BC1×2, Normal 512² BC1×3 — 425,984 B/slice |
| slice pool | `0x141eba720`; N = `trunc(settings+0x164 × +0xb0)/425,984` | 1,068 at constructor defaults, **763 live** (`ENGINE-TERRAIN-BAKE-ARRAYS.md` §1.3, §5) |

Surface consumption: `cBakedDiffTexArray` `terrain.fxh:1060,1078`; `cBakedHeightTexArray`
`:1180-1185` (bump), `:927,949` (parallax/shadow); `cBakedSpecTexArray` `:1246`;
`cBakedNormalTexArray` `:1093` (tangent space).

### 6.2 What the viewer bakes

| stage | viewer | class |
|---|---|---|
| bake pass | viewer-written `PSBake` (`Shaders/Terrain.hlsl:1141-1175`), one ortho rect per selected node (`Dx12Viewer.Terrain.cs:1288-1302, 1333-1359`), drawing the **resident merged mesh** | works, different source geometry (the engine draws the node's own `.tmc` chunk) |
| targets | **2** arrays, `R8G8B8A8_UNorm` 512² × 3 mips: `albedo.rgb+gloss`, `world normal*0.5+0.5 + height` (`TerrainBakeTargets.cs:59, 257-266`) | **B**: uncompressed, world-space normal, no spec array, height at 512² and in `.a` |
| grit splat | not run in the default path (`DX12Viewer.ShippedTerrainBake.cs:349` `RO-SHIPPED-BAKE-STAGES`) | **C** |
| decal bake | not run | **C** |
| mip gen | viewer `MipSource` point copy (`TerrainBakeTargets.cs:38-56, 145-197`) | equivalent to the shipped `psGenerateMip` |
| compression | none (RGBA8) | **B** |
| slice pool | `_bakeSlices = trunc(209,715,200 × 1.55) / 2,752,512 = 118` (`Dx12Viewer.Terrain.cs:1217-1222`) = **309.7 MiB** for 118 nodes | engine: **763** nodes in 309.9 MiB (× 425,984 B) → 6.5× more baked nodes per byte |
| **is it bound?** | **yes**: heap slots 27/28/29 → `t26`/`t27`/`t28` (`Dx12Viewer.Pipelines.cs:61`, `Terrain.hlsl:154-156`), sampled `Terrain.hlsl:885-886`, indirection `:169-198` | **—** |
| fallback when unbaked | `BakedLookup` false → full per-pixel splat (`Terrain.hlsl:1025-1033`), 66-69 ms/frame measured (`TERRAIN-BAKE-PORT.md` §1) | **C** in the sense that most distant/off-pool nodes never get a slice |

MEASURED (run `cae61de2`): `bake slice pool 118 slice(s) … 512^2, indirection 192x192 cells of 4 WS`;
`9 node(s) selected by level {8:9}` and 9 baked. Run `c8ee3e46`: `28 node(s) selected by level
{4:16 5:12}, 28 baked`, pool 28/118.

### 6.3 The shipped alternative exists but is off by default

`ISLAND_SHIPPED_TERRAIN=1` (`Dx12Viewer.ShippedTerrainBakeLive.cs:21`) builds the **engine's own**
4-array layout with BC1/BC4 (`ShippedTerrainCompress.cs:26-32`), runs the shipped
`TerrainGenerateMip`/`csCompressBC1/BC4` techniques, and draws the game's own `TerrainDefault` +
`TerrainNormalsDepth` from the shipped `.fxo` (`ShippedTerrainDraw.cs:72-213`, `_liveBakeArrays` →
`cBaked*TexArray` by reflected register name `:173-190`). `ISLAND_SHIPPED_DIAG=bake` bakes 4 nodes to
PNGs. These are diagnostics: no gate runs them, and the default path never touches them.

### 6.4 Change

1. Add the **spec array** (`cBakedSpecTexArray`, 256² BC1×2) and put the **normal into tangent space**
   in the bake, so the cliff-normal blend and the shipped bump block can run on the engine's terms.
   That is the fix for the `RO-CLIFF` omission and for §5's `CliffNormalTexture` **C**.
2. Compress: BC1 for albedo/normal/spec, BC4 for height at 256² — 425,984 B/slice instead of
   2,752,512 B ⇒ **6.5× more baked nodes** in the same budget, which is the difference between
   "most nodes run the per-pixel composite" and "most nodes sample one array".
3. Run the two missing shipped stages (`TerrainBakeGritSplat`, `TerrainBakeDecal`) — the pipeline
   builder for them already exists in `ShippedTerrainCompress.cs`/`ShippedPipelines.cs`.
4. Either promote `ISLAND_SHIPPED_TERRAIN=1` to a gate or delete it; a path that only a manual env
   var reaches is not delivery.

---

## 7. Anno 117

**No 117 terrain resource is delivered, because there is no 117 profile.** One row, then the
per-resource facts (all from `docs/anno117/04-ISLANDS.md`, measured on 145 islands):

| field | value |
|---|---|
| resource | every row of §2-§6, plus 117-only fields |
| reader | none — `GameProfiles.All` has one entry (`GameProfiles.cs:44`), `GameId` has no 117 member, `GameFileDbFormat`/schema set are 1800 |
| class | **A** (all of it) |
| 117 header, for the profile that has to be written | `GridWidth = 32·MapSize` (2,048…30,720); `UnitScale 0.03125`; `PageSize 512`; `NodesPerMeshCluster 32`; `MinMeshLevel 2`, **`MaxMeshLevel 12`**; `TintPageSize 512`; `HeightPageBorderTexels 8`; `MaterialMapWidth = GridWidth/4` (**4× finer than 1800**); `GritMapWidth = GridWidth/16`; `CoarseHeightMap` = `GridWidth/16+1`; `UsingSplitImageHeightMaps True` |
| 117-only blocks | `CoarseDisplacementMap` (u8 map, 145/145), `MaxMeshLevel`, `NumMaterialCoverageLevels` (4 on 144), `NumUsedMatBitsMips`, `UsedMaterialBits`, `Fog` (8,192 B root attribute) |
| 1800-only blocks absent in 117 | `TintsMap`, `SlushMap`, `TintMapWidth/Height`, `AllNormalMapLevels/BaseTextureData` (117 has `TintMapLevels/BaseTextureData` instead) |
| 117 renderer | deferred (`psTerrainDeferred`, `gbuffer.fxh`), `ZEnable = TRUE` water, separate `ocean_simulation.fx` — a 1800 finding does **not** transfer (`RUNTIME-DELIVERY.md` §intro) |
| change | write the 117 profile + schema + block map, then re-run this audit's rows for 117. Until then every 117 terrain row is A and no claim about 117 rendering is possible |

`CoarseDisplacementMap` (117): **A** — present on 145/145, read by nothing here. Its consumer in the
117 binary is **UNKNOWN** (no 117 shader source for it in `reference/shaders/117`,
no Ghidra pass in this session; `docs/anno117/16-PORT-ENGINE.md:685` records only that the 1800
binary has no lookup for it).

---

## 8. Ranked fix list — runtime delivery first

Rank = visual consequence per unit of work, delivery before appearance.

| # | fix | where | class | islands / bytes affected | why it is here |
|---:|---|---|---|---|---|
| 1 | **Tint coverage mask**: index the mask in the finest *shipped* page span, not the chosen atlas span | `TintAtlas.cs:186-187, 245-304` | C | **3 islands** (768 WS), 1,613 L0 + 554 L1 pages dropped; 3/4 of a 12,288² atlas | cheapest real pixels: those three islands paint three quarters of their ground with the *identity* tint today |
| 2 | **Read `TintsMap`** (+ `TintMapLevels/BaseTextureData` for the second texture) and fill page-less cells from it | new reader; `TintAtlas.cs:264, 348-356`; `Dx12Viewer.Terrain.cs:461` | A | **16,717** declared cells over 301 islands; **298 MB** unread (two blocks) | the engine's own low-res tint; replaces the neutral fill with shipped data. 8 B per 4×4 block = one BC1 block, no re-encode |
| 3 | **Read `AllNormalMapLevels/BaseTextureData`** as the slice-0 normal fallback | new reader; `Terrain.hlsl:802-809` else-branch; `Dx12Viewer.Terrain.cs:54-58` | A | 1,126 of 1,206 cells on one island; **19,888 of 30,448** cells on the 132 larger islands; **149 MB** unread | the single largest lighting error: the vertex normal instead of a per-pixel page |
| 4 | Build normal pages for **coarser levels** too, not only `FinestLevel` | `TerrainHeightPages.Sampling.cs:19-22`; `TerrainHeightPages.cs:127-134` | B | 20 of 64 cells on the 128 WS island; every island with an incomplete L0 grid | 31 % of a small island has no page normal at all |
| 5 | Store page normals as **BC5**, not RGBA8 (4× pages per byte), or raise the budget to the measured live 200 MiB | `Dx12Viewer.Terrain.cs:58, 64, 68` | B | 80 → 320 slices per 80 MiB | turns (3) and (4) from "sometimes" into "usually" |
| 6 | Bake **4 arrays in BC1/BC4** with tangent-space normal + spec array | `TerrainBakeTargets.cs:59, 257-266`; `Terrain.hlsl:1141-1175` | B | 118 → 763 slices in the same ~310 MiB | the per-pixel fallback is 66-69 ms/frame; also fixes the cliff-normal frame |
| 7 | Run `TerrainBakeGritSplat` + `TerrainBakeDecal` in the default bake | `Dx12Viewer.ShippedTerrainBake.cs:349` (currently an omission) | C | every baked node | the grit *splat* is the engine's own second pass; the pipelines exist |
| 8 | Honour material-set `<ShaderType>` | **done for `ShaderType 1`** (§5b): selector in `Terrain/TerrainVariant.cs`, `ENABLE_ARCTIC_SHADING` gloss in `Terrain.hlsl`. Left: `SubSurfaceTexture` (no free descriptor dword) and the Enbesa overlay (no mask source) | B / C / D | 33 arctic (proven) → gloss correct now; up to 41 Enbesa (set-name inferred) → printed, still temperate | the model is no longer global: two of the three shipped surface models are selected from the data and reported per run |
| 9 | Read `Terrain/ActiveMap` and print it (consumer still UNKNOWN) | `ActiveMapGridMaskCodec.cs` has no caller | A | 301 islands, 54 kB | cheap honesty; prevents a future "we read everything" claim |
| 10 | Draw the selected **per-node LOD** from `RawChunks` (or delete `RawChunks` from the default path) | `TerrainBuilder.MeshPages.cs:20-38, 75-118` | C | 11,630 coarse chunks on one 768 WS island | delivery *and* triangle budget |
| 11 | Assert the material-map dimensions against `MaterialMapWidth/Height/BlockSize` | `IslandSceneLoader.cs:160-164` | B | 301 islands, 372.9 MB of packed ids/alphas | a short payload currently renders misaligned or throws |
| 12 | Write the **Anno 117 profile** | `GameProfiles.cs:44`, schema set, block map | A | all 145 117 islands | nothing in §2-§6 is even reachable for 117 |

Not to be "fixed": `SlushMap` (D — the shipped shader never calls `BlendTerrainSlush`),
`CoarseDisplacementMap` in 1800 (D — 0/15 documents carry it), `ObjectFileName` (D — `.prp`
documents), `Meshes.width/height` and `UsedMaterialBits` (2 + 24 attributes per 26,339 pages, engine
does not read them either).

---

## 9. UNKNOWN, and documentation conflicts found while tracing

1. **`TintsMap` vs `TintMapLevels/BaseTextureData`** — same total payload (149,127,168 B each), same
   leading values on `moderate_l_01_river_01`, different content after them
   (`READER-BUNDLE-2026-11-10.md` §3.2). Fix 2 needs one of them; the engine builds two textures
   (`TintTex` `0x141dd5f60` from the former, the streamed base from the latter), so presumably both.
   Not proven. Tried: both reader docs, `READER-CODE-DEFAULTS.md` §4, the port schema CSVs.
2. **Doc conflict on `island+0x1F8`.** `READER-RD3D-HEADER.md:266` assigns `+0x1f8` to `TintsMap`;
   `RD3D-TERRAIN-BAKE.md` §8.1 says `MaterialIDs2`/`MaterialAlphas2` "land in the island's
   8-byte-per-texel map `island+0x1F8`". Both cannot be right. `+0x1c8`/`+0x1e0` are the ID/alpha
   arrays (`READER-RD3D-HEADER.md:264-265`), so the `RD3D-TERRAIN-BAKE.md` sentence is the stale one —
   recorded as a **conflict**, not corrected here (no Ghidra read in this session).
3. **Which tint texture the retail build binds** (streamed page vs island-wide) —
   `TINT-COMPOSITION.md` §8, needs a debugger, forbidden. Does not change the composition, only the
   source, and both sources are shipped.
4. **`Terrain/ActiveMap`'s consumer** — not established anywhere in the docs examined.
5. **`ENABLE_TUNDRA_SHADING` in the compiled variants** — my "never defined" is a scan of the 156
   shipped `.fx`/`.fxh` sources plus `RENDER-GAPS-2026-11-10.md` §0; the `.fxo` local-define lists were
   not re-dumped.
6. **The 1,126 non-resident normal cells' visual weight** was not measured with a frame diff — the
   count is from the log line, the visual claim ("vertex normal instead of page") is from
   `Terrain.hlsl:802-809` reading `slice > 0`.
7. **`AllNormalMapLevels/BaseTextureData` as BC1** is INFERRED from `RD3D-TEXTURES.md` §3.1
   (`IslandBaseTexture` BC1, `4·w × 4·h`, 8 B per block) and the payload arithmetic
   (`w·h·8` on every island). The 1,800 texture's own format id `0x21` is the same enum the same doc
   maps to BC1.

## 10. Reproduce

```
# the whole population, per island (tint levels, page counts, material sets)
%TEMP%\opencode\all-island-logs\*.out.txt            # 302 logs, 2026-11-08 build

# current build, 128 WS
src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.exe "<game>" moderate_3rdparty06_01 --size 64x64 --screenshot 128.png
# current build, 768 WS (the tint-mask defect)
src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.exe "<game>" moderate_c_01 --size 64x64 --screenshot 768.png

# the shipped 4-array bake + the game's own terrain effect (env-gated, diagnostics)
$env:ISLAND_SHIPPED_TERRAIN = "1"
$env:ISLAND_SHIPPED_DIAG   = "bake"    # or "livedump"

# run artefacts (events.jsonl, report.md, trace.tsv)
%LOCALAPPDATA%\IslandEditor\log\runs\<session>\
```

Every claim above cites a `src` file:line that was current on 2026-11-10 (checked after the runs);
`Dx12Viewer.*.cs`, `TerrainBuilder.HeightSources.cs` and `Terrain.hlsl` are being edited by other
sessions, so re-check a line number before relying on it.
