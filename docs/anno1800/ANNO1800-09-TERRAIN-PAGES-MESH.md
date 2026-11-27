# Anno 1800 — terrain pages, mesh, node tree and LOD

Game: 1800        Topic: terrain pages (`.ctt` height pages, `.tmc` mesh pages, node tree, `cbTerrainNode`, skirts, LOD)
Status: current — the ONE Anno 1800 terrain-pages/mesh document (merged 2026-11-27)
Last verified: 2026-11-10 (newest source: `audit/READER-CTT-2026-11-10.md`)
Supersedes: `anno1800/archive/testings/AGENT-LOD.md`, `anno1800/archive/testings/AGENT-LODFN.md`,
`anno1800/archive/testings/AGENT-SKIRT.md`, `anno1800/island/GROUND-OBJECTS.md`, `anno1800/island/HEIGHT-PAGE.md`,
`anno1800/island/ISLAND-PAGES.md`, `anno1800/island/TERRAIN-VERTEX-TRANSFORM.md`,
`anno1800/readers/READER-CBTERRAINNODE.md`, `anno1800/readers/READER-CTTPAGE.md`, `anno1800/readers/READER-NODE-TREE.md`,
`anno1800/readers/READER-TMC-DIRECTION.md`, `anno1800/readers/READER-TMC-MESH.md`, `anno1800/readers/READER-TMC.md`,
`anno1800/reference/testings/HEIGHT-PAGE-PROOF.md`, `audit/READER-CTT-2026-11-10.md`
Primary elsewhere: `anno1800/readers/ENGINE-READERS-CATALOG.md` §6.2 (CTT reader `0x141dcf910`, 1,314-page sample) —
linked, not duplicated. Neighbours: `ANNO1800-01-CONTAINERS-FILEDB.md` (FileDB grammar), `ANNO1800-07-ISLAND-DOCUMENTS.md`
(`rd3d.data` `Terrain/*` fields), `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` (command stream, page streaming),
`ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` (tint atlas, material ids, `UsedMaterialBits` consumers),
`ANNO1800-11-VEGETATION.md` (grass shading of `GroundObjects`), `ANNO1800-06-SHADERS-FXO.md`, `ANNO1800-16-RENDERER-CORE.md`.
Ledger rows: none yet — proposed rows in §Z

All addresses: `Anno1800.exe`, image base `0x140000000`, projects `ghproj` / `ghproj_anim` / `ghproj_claude`
(Ghidra 12.2 at the time of the sources). Labels: **CONFIRMED** (address + instruction, or data counts), **INFERRED**,
**OPEN**, **NOT FOUND**. Source labels `PROVEN`/`MEASURED` are kept as CONFIRMED.

---

## 0. Section map

| old doc § | new § |
|---|---|
| `island/ISLAND-PAGES.md` intro, §1, §2, §3, §4, §5, §6, §7 | §1.1, §3.1, §6.1, §1.3, §13.4, §3.7 / §13, §13.4, §1.2 |
| `island/HEIGHT-PAGE.md` "Three stores", `GetHeight`, `GetHeightEx`, "Height pages", "Retraction", "What the mesh agrees with", "Open" | §4.1, §4.2, §4.3, §3.4–§3.5, §C, §4.4, §O |
| `reference/testings/HEIGHT-PAGE-PROOF.md` banner, §1–§6 | §C (retraction), §3.6 (measurements kept), §3.8 (code table), §3.3 (`None` pairing) |
| `readers/READER-CTTPAGE.md` §0 | §2.1 (+ §C writer/reader corrections) |
| `READER-CTTPAGE.md` §1.1–§1.4 | §2.2–§2.5 |
| `READER-CTTPAGE.md` §2, §3.1–§3.6 | §3.1–§3.6 |
| `READER-CTTPAGE.md` §4, §5, §6 | §5.1, §5.2, §5.3 |
| `READER-CTTPAGE.md` §7, §8, §9 | facts in place; viewer comparison §13.2; §O |
| `audit/READER-CTT-2026-11-10.md` §0–§1.1 | §1.4–§1.5 |
| audit §2, §3 | §1.4, §3.7, §6.9 |
| audit §4 | §13.1 |
| audit §5.1–§5.3 | §8.2, §3.5, §5.2 |
| audit §6, §7, §8, §9 | §13.3, §13.5, §13.6, §O |
| `readers/READER-TMC.md` | §6 (see §6.0 map) |
| `readers/READER-TMC-MESH.md` | §6 |
| `readers/READER-TMC-DIRECTION.md` | §7 |
| `island/GROUND-OBJECTS.md` | §7.4–§7.6 |
| `island/TERRAIN-VERTEX-TRANSFORM.md` | §8 |
| `readers/READER-NODE-TREE.md` | §9 |
| `readers/READER-CBTERRAINNODE.md` | §10 |
| `archive/testings/AGENT-SKIRT.md` | §11 |
| `archive/testings/AGENT-LOD.md`, `AGENT-LODFN.md` | §12 |
| `reference/testings/RD3D-TERRAIN.md` §4.1–§4.6 (height sampler, `.ctt` pyramid, upload/free, no CPU page sampler) | §4.2, §4.3, §3.4–§3.6, §4.5 (§7 water → `water/ANNO1800-WATER.md` E9; rest → `ANNO1800-10` §11) |

---

## 1. Page inventory, folders and grids

### 1.1 Where pages live — CONFIRMED (one island, then population)

Pages are **not** inside the island bundle. The bundle `<island>.a7m` is RDA 2.2 with two members (`gamedata.data`,
`rd3d.data`); the pages are live `file.db` index entries beside it under `…/<island>/_gamedata/<island>/`:

```
data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m
  archive 21  offset 1,291,509,660  stored 493,984  size 493,984
meshes/<level>/<x>x<y>.tmc        26 files   2,531,721 B
normalmaps/<level>/<x>x<y>.ctt    63 files   3,817,159 B
tintmaps/<level>/<x>x<y>.dds      (BC1, read by the tint path, §5.3)
```

The island name is a command-line argument only; nothing hardcodes an island, region, ambient or material name. Every
page is read through `RdaFileSystemReader` from the live `file.db` index, on demand. Per-level sizes on
`moderate_3rdparty06_01` (SequenceCore section `[8]`): meshes L0 16 pages 435,968 B, L1 4 / 132,376 B, L2 1 / 828,347 B,
L3 1 / 418,844 B, L4 1 / 277,547 B, L5 1 / 217,963 B, L6 1 / 142,440 B, L7 1 / 78,236 B; heights L0 44 / 2,383,230 B,
L1 14 / 973,339 B, L2 4 / 349,223 B, L3 1 / 111,367 B. The island's live files also include 83 `.dds` entries
(12,593,676 B) — read by `TintAtlas` / `DdsTexture`, not by `IslandPages`.

### 1.2 The two page grids — CONFIRMED 301/301 islands

A mesh page and a height/tint page with the same `(level, x, y)` key are **not** the same area.
`SequenceCore --island-audit "<gameFolder>" <out.md>` re-derives both grids from each island's own `rd3d.data`:

| grid | cells per axis | evidence | islands |
|---|---|---|---|
| mesh page | `ceil(LevelSize(L) / NodesPerMeshCluster)` | `Terrain/Levels/None/HasMeshArray` `x`/`y` | 301/301 |
| height page | `GridWidth / (PageSize · 2^L)` | `Terrain/AllNormalMapLevels/Levels/None/Flags` `width`/`height` | 301/301 |
| tint page | `GridWidth / (PageSize · 2^L)` | `Terrain/TintMapLevels/Levels/None/Flags` `width`/`height` | 301/301 |

They differ by `NodesPerMeshCluster · NodeSizeWS(L) / (PageSize · UnitScale)` = **2 on all 301 islands**. The index
holds a `.tmc` for every mesh cluster cell including empty ones: on `moderate_battlesite_01`, `meshes/0/0x0.tmc` and
`meshes/0/0x7.tmc` each carry 1,024 chunk nodes and no `Indices`/`Vertices` at all (`--mesh-stats`: `max index -1`),
which is why the index count (90) exceeds the `HasMeshArray` count (43). `Terrain/MinMeshLevel` = 2 there and the first
page with geometry is `meshes/2/0x0.tmc` (`max index 90`). Vertex `x`/`z` of page `(L, x, y)` sit inside
`[x·span, (x+1)·span]` and inside `[0, GridWidth · UnitScale]` on 301/301 islands — no page offset is ever added (§8.3).

### 1.3 FileDB header facts used by the page readers — CONFIRMED

`FileDbDocument.Read` supplies the version and validates by re-serialising and requiring byte equality. Version
detection (`AnnoMods.BBDom.VersionDetector`): v2 = last 8 bytes `08 00 00 00 FE FF FF FF`; v3 = `08 00 00 00 FD FF FF FF`;
v1 = neither. For v1 the last 4 bytes are the tag-dictionary offset (height page `374,764`; first mesh page `21,528`).
Node grammar: v1 `uint16 id` / terminator `uint16 0` / attribute `uint16 id >= 0x8000` + 7-bit length + bytes;
v2/v3 `int32 size` + `int32 id` / 8 zero bytes / `int32 id >= 0x8000`, content padded to 8. A tag is any id in
`1…0x7FFF`; `0` closes. The top-level scanner counts tags while `level == 0` and stops at the root terminator. `None`
(ID 1) is the implicit array tag with no dictionary entry. Full grammar: `ANNO1800-01-CONTAINERS-FILEDB.md`.

### 1.4 Population — CONFIRMED (2026-11-10 scan of all of `maindata`)

**52,547 `.ctt` height pages and 26,339 `.tmc` mesh pages** (78,886 page files, 301 islands). All 78,886 open; 0 fail.

| kind | shipped | opened by page reader | decoded | empty output |
|---|---:|---:|---:|---:|
| height `.ctt` (`normalmaps/<L>/<x>x<y>.ctt`) | **52,547** | 52,547 | **52,547 (0 FAIL)** | **0** |
| mesh `.tmc` (`meshes/<L>/<x>x<y>.tmc`) | **26,339** | 26,339 | **26,339 (0 FAIL)** | **22,838** shipped-empty |
| tint `.dds` (`tintmaps/<L>/<x>x<y>.dds`) | 69,658 | **0** (DDS, read by `TintAtlas`) | — | — |
| map images (`mapimage*`, `gamemapimage*`, `activemapimage*`) | 2,217 | 0 | — | — |

* 302 islands have a `_gamedata/<island>/` folder; 301 hold pages. `scenario03_l_04_river_01` ships only nine map images.
* `storedBytes` is never 0: height pages 1,879 … 293,386 B; mesh pages 21,615 … 12,132,404 B (2.69 GB mesh pages,
  1.0 GB of that vertex payload).
* Every height page: `Downsampled` 66 × 66 (4,356 samples, 0 shape mismatches) and exactly **3 `Deltas` bands 528² |
  264² | 132²**. Reconstruction produces 278,784 samples on every sampled page (2,101/2,101), `Omissions` empty.
* Mesh "empty" = all 1,024 clusters declare `Vertices`/`Indices` with zero payload — **22,838 of 26,339** (86.7 %);
  3,501 pages carry geometry. Classified `RenderOmission` (`TerrainBuilder.MeshPages.cs:143-155`).
* Levels: height **0-6** = 34,753 / 11,785 / 3,998 / 1,378 / 507 / 123 / 3; mesh **0-10** = 18,204 / 4,551 / 1,456 /
  658 / 310 / 301 / 301 / 273 / 168 / 114 / 3. 633 height pages at level ≥ 4 (3 at level 6 on `colony01_c_01`,
  `colony03_a03_01`, `moderate_c_01`); 3 mesh pages at level 10 (same islands). Mesh levels 9 and 10 are entirely empty
  (114 and 3 pages, 0 with payload); 48 L2 + 26 L3 pages are empty.
* Of the 3,501 geometry pages, 108 are at L0/L1 (85 L0, 23 L1, of 22,755 L0/L1 pages).
* No separate arctic/DLC page kind: across `data/sessions`, `dlc01`, `dlc03` (arctic, 12,783 entries), `dlc06`, `dlc10`,
  `dlc11`, `dlc12`, `eoy21` the folders are exactly `normalmaps/`, `meshes/`, `tintmaps/` plus map images.
* FileDB versions: height v1 32,050 / v2 3,250 / v3 17,247; mesh v1 16,438 / v2 1,809 / v3 8,092. v2/v3 is exercised on
  **30,398 pages** (20,497 height + 9,901 mesh), all `TopLevelTags = 1`.
* Height document sizes: **374,861 ×32,050 (v1); 375,136 ×17,247 (v3); 375,128 ×3,250 (v2)** — one per version.
* Independent total: the 2026-11-08 render gate logs (`%TEMP%\opencode\all-island-logs\*.out.txt`, 302 logs, one island
  run twice) sum `normals height pages <N>` to **52,610 = 52,547 + 63**, 0 "rejected".

### 1.5 The old "49,747 empty `_CTT` pages" — reconciled

`52,547 − 49,747 = 2,800`; `anno1800/archive/DECODED-ISLANDS-STUDY.md:331-357` records exactly 2,800 height pages that
would not decode because `FileDBReader` was handed the `_CTT` wrapper (worked example header declares **375,128** = the
v2 document size, 3,250 v2 pages on 36 islands). "All empty" = `FileDBReader` writing a 0-byte file on failure.
INFERRED (count-matched, not set-matched): the 2,800 are a subset of the 3,250 v2 pages. CONFIRMED the current pipeline
cannot repeat it: `IslandPageBytes.DecompressCtt` rejects < 8 bytes, a missing `_CTT`, and produced ≠ declared length
(`src/IslandEditor.Sequence/IslandPages.cs:319-340`, equality at `:336`); `IslandDump.TryXml` writes no file on failure and
records the exception in `manifest.xml` (`IslandDump.cs:160-176`, `:115-124`); `FileDbXmlConverter.ToXml` always emits a
`<Content>` root (19 bytes minimum, `FileDbXmlConverter.cs:470-483`). `--dump-island moderate_3rdparty06_01` wrote 89/89
pages with `xml=`, 0 `error=`, XML 168,053 … 1,898,259 B (`%TEMP%\opencode\dump-m3p06\manifest.xml`); over 3,154
sampled pages (2,101 height, 1,053 mesh) the smallest XML is 168,053 chars, smallest leaf-text count 1,028.

---

## 2. The island page object (`rd3d::CTerrainIsland`) — CONFIRMED unless marked

### 2.1 Load vs save chains (the once-misnamed "readers" are writers)

```
SAVE   FUN_141dbeeb0 (island page serializer — ends in rdsdk__CInOutBinary__WriteToFile(auStack_118, param_2, 1))
         -> FUN_141ddcf40 (+0x148 mesh page set serializer)
         -> FUN_141dd00d0 (per page-set save; callers 0x141dbeffb, 0x141dbf057, both in FUN_141dbeeb0)
              -> +0x65 == 0 : rdsdk__WriteBC1ImageToDDS        tintmaps/<l>/<x>x<y>.dds
              -> +0x65 != 0 : FUN_141dd2540 (CTT writer)        normalmaps/<l>/<x>x<y>.ctt
LOAD   FUN_141dbe330 (island load)
         -> FUN_141dd7c70 (caller 0x141dbe43f; sets the two dir strings, then loads meshes FUN_141ddcd00(island+0x148))
              -> FUN_141dcfb40 (per-cell request; callers incl. rd3d::CSession::DoFinalizeLoading 0x141dbfbbd, 0x141dbfc03)
                   -> +0x65 == 0 : FUN_141dd1d50 (".dds") + FUN_141ebca50(DAT_1462bc750, …)  tint
                   -> +0x65 != 0 : FUN_141f78490 (".ctt" async load)
                        -> FUN_141dcf910  (_CTT + zlib)
                             -> FUN_141dd11e0  (FileDB HeightMap document; only caller 0x141dcf9bd)
                             -> FUN_141dd1b30  (Materialize)
                                  -> FUN_141dd41c0 (UploadPages; caller 0x141dd1bf4)
                                  -> FUN_141dd4610 (BC5 normal; callers 0x141dda53e in FUN_141dda370, 0x141dd1d16)
```

`FUN_141dd00d0` never calls `FUN_141dd11e0`: the two are opposite directions of one format. See §C rows 1–3.

### 2.2 The three sub-objects

The island is `*(island_owner+0xf8)` (`FUN_141dbe330` passes `*(longlong *)(uStack_118 + 0xf8)` to `FUN_141dd7c70`).

| offset | object | proof |
|---:|---|---|
| `+0x148` | mesh page set (`.tmc`) | `FUN_141ddcd00(param_1 + 0x148, param_2)` in `0x141dd7c70`; writer `FUN_141ddcf40(lVar16 + 0x148, param_2)` in `FUN_141dbeeb0` |
| `+0x4c0` | `CHeightPage` #1, dir `/normalmaps/` | `FUN_141dd00d0(lVar16 + 0x4c0, &ppppuStack_1a0)` after `FUN_14007b620(…, L"/normalmaps/")` |
| `+0x5a0` | `CHeightPage` #2, dir `/tintmaps/` | `FUN_141dd00d0(lVar16 + 0x5a0, …)` after `L"/tintmaps/"` |

`0x5a0 - 0x4c0 = 0xe0`; `0x141dd7c70` writes `island+0x530 <- L"/normalmaps/"` and `island+0x610 <- L"/tintmaps/"`
(`FUN_14004eec0`), i.e. page `+0x70` — the proof of both bases and of the dir `std::wstring` at `+0x70`.

### 2.3 `CHeightPage` (size `0xe0`)

| off | type | meaning | proof |
|---:|---|---|---|
| `+0x10` | int | mip/level index used by the normal pass | `0x141dd4724 MOV ECX,[RBP+0x10]` → `SHL EAX,CL` |
| `+0x58` | float | texel-size scale for tile UVs | `0x141dda4f0 MULSS XMM2,[R14+0x518]` |
| `+0x5c` | int | mip shift for the same | `0x141dda4ae MOV EDX,[R14+0x51c]` |
| `+0x64` | byte | copied into the load request | `FUN_141dcfb40`: `*(byte *)(param_1 + 100) \| … \| 0xffff00` |
| `+0x65` | char | **1 = `.ctt` height page, 0 = `.dds` BC1 tint page** | `FUN_141dd00d0` `if (*(char *)(param_1 + 0x65) == '\0')`; same in `FUN_141dcfb40` |
| `+0x70` | `std::wstring` (cap `+0x88`) | directory | `FUN_141dcfb40`: `if (7 < *(ulonglong *)(param_1 + 0x88)) …` |
| `+0xb8`/`+0xc0`/`+0xc8` | `vector<PageDesc>` | page grid, stride `0x50` | `FUN_141dd00d0`; `0x141dda38f MOV R11,[R14+0x578]` / `0x141dda399 MOV R10,[R14+0x580]` |
| `+0xd8` | int | load-request throttle (frame stamp) | `*(int *)(param_1 + 0xd8) = *(int *)(DAT_1462d7748 + 1000) + 2;` |

`PageDesc` (`0x50`, from `FUN_141dda370`): `+0x00` cells wide (`0x141dda3d1 CMP EBX,[RCX]`), `+0x04` cells high
(`0x141dda3d5`), `+0x10` `Cell*` (stride `0x90`), `+0x28` valid-mask row stride (`0x141dda3db IMUL R8D,[RCX+0x28]`),
`+0x38` valid-mask, bit 0 = has data (`0x141dda3e6 ADD RBX,[RCX+0x38]`). `Cell` (`0x90`): `+0x38` DDS/BC1 source
(`+0x65 == 0`), `+0x50` `.ctt` source (`+0x65 != 0`, → `FUN_141dd2540(uVar13, lVar8, …)`).

### 2.4 The decoded page object is a different allocation

`FUN_141dd11e0`'s `param_1` is `*(request+0x58)`, not `island+0x4c0`:
`0x141dcf910: lVar3 = *(longlong *)(param_2 + 0x58); FUN_141dd11e0(lVar3, *(lVar3 + 0x20), *(int*)(lVar3+0x28) - *(int*)(lVar3+0x20));`

| off | type | meaning | proof |
|---:|---|---|---|
| `+0x20` | `vector<byte>` | zlib target / FileDB image | `0x141dcf977 CALL 0x140092240` with `RCX = RSI+0x20` |
| `+0x50` | texture | `StreamedPage.pCompressedHeightTex` | `FUN_141dd3640`: `FUN_141dd5580(L"StreamedPage.pCompressedHeightTex", param_2+0x50, …)` |
| `+0x58` | `vector<Page>` ×4, `0x28` each | four decoded grids | `0x141dd1721 LEA RDI,[R15+0x58]` → `0x141dd172f CALL 0x141e069c0` |
| `+0x70` | float `ScaleFactor[3]` | per band | `0x141dd173e MOVUPS [R15+0x70],XMM0` (zero-fill), written at decompile line 404 |
| `+0x7c` | int `QuantBits[3]` | per band | same zero-fill `+0x70..+0x87` (`0x141dd1749 MOVSD [R15+0x80],XMM0`); line 405 |

`Page` (`0x28`): `+0x00 int w`, `+0x04 int h`, `+0x08 int count`, `+0x10 vector<uint16> data`.

### 2.5 The terrain settings block `island+0xa4`

`SerializeBinary` `0x141dd6890`: `0x141dd6f86 LEA RCX,[RDI + 0xa4]` / `0x141dd6f8d CALL 0x141c72510`. `FUN_141c72510`
names each field via `FUN_1400997c0(param_2,"<tag>",param_1+off,0)`:

| island off | tag | | island off | tag |
|---:|---|---|---:|---|
| `+0xa4` | `GridWidth` | | `+0xc8` | `GritMapWidth` |
| `+0xa8` | `GridHeight` (`&DAT_14514c4f8`) | | `+0xcc` | `GritMapHeight` |
| `+0xac` | `NodeSize` | | `+0xd0` | **`PageSize`** |
| `+0xb0` | **`UnitScale` (float)** — tag built from immediates `0x74696e55`+`0x6c616353`+`0x65`, length 9 | | `+0xd4` | **`TintPageSize`** |
| `+0xb4` | `MaterialMapWidth` | | `+0xd8` | `MinMeshLevel` |
| `+0xb8` | `MaterialMapHeight` | | `+0xdc` | `MaxMeshLevel` |
| `+0xbc` | `MaterialIDBlockSize` | | `+0xe0` | `NodesPerMeshCluster` |
| `+0xc0` | `TintMapWidth` | | `+0xe4` | `UsingSplitImageHeightMaps` |
| `+0xc4` | `TintMapHeight` | | `+0xe8` | **`HeightPageBorderTexels`** |

The default material set is `L"data/config/engine/material_sets/terra_01.xml"`, read into `+0x2b8` via
`FileDb_ReadStringField(…, "MaterialSetFileName", …)` in `0x141dd6890`. Full header: `ANNO1800-07-ISLAND-DOCUMENTS.md`.

---

## 3. `.ctt` height page — container, document, decode

### 3.1 Container — CONFIRMED (code + 52,547 files); reader `0x141dcf910` (catalogue §6.2)

`FUN_141dcf910` is the only reader of a `.ctt` (235 bytes):

```
0x141dcf957  EBP = [RAX+8]                  ; file length
0x141dcf95a  CMP EBP,0x8                    ; file length >= 8
0x141dcf963  CMP dword ptr [RDI],0x5454435f ; "_CTT" = 5F 43 54 54
0x141dcf96b  MOV EDX,dword ptr [RDI + 0x4]  ; declared uncompressed size
0x141dcf977  CALL 0x140092240               ; resize out-buffer (RSI+0x20) to EDX
0x141dcf980  LEA R8,[RDI + 0x8]             ; zlib input = magic+8
0x141dcf984  MOV EAX,[RSI+0x28] / SUB EAX,ECX
0x141dcf993  MOV dword ptr [RSP+0x50],EAX   ; (0x141dcf997 LEA EAX,[RBP-0x8]) input length = filelen - 8
0x141dcf99e  CALL 0x140166520               ; rdsdk inflate(out, &outlen, in, &inlen)
0x141dcf9bd  CALL 0x141dd11e0               ; decode the FileDB image
0x141dcf9c2  CMP byte ptr [R14+0x6c],0      ; frees the buffer after the decode
```

Layout: offset 0 magic `_CTT`; offset 4 `uint32` LE **uncompressed document size**; offset 8 zlib (RFC 1950, deflate
level 1, header `78 01`, 32 K window, no dict), no checksum, no trailing bytes. Examples:
`moderate_3rdparty06_01/normalmaps/0/0x2.ctt` (archive 11 offset 1,115,524,310, stored 6,926, sha256 `43ead04307cc8148`)
header `5F 43 54 54 4D B8 05 00` = `0x0005B84D` = 374,861; `colony01_d_06/normalmaps/0/2x3.ctt` 9703 B on disk,
`60 b9 05 00` = `0x0005b960` = 375136 declared = actual. 63/63 on `moderate_3rdparty06_01`: magic, `78 01`, declared ==
actual, FileDB v1, 1 top-level tag. The engine does **not** compare produced length with declared; the viewer does
(`IslandPages.cs:336`) — a deliberate, stricter divergence (§13.5 fix 8).

### 3.2 Document — CONFIRMED

```xml
<Content><HeightMap>
  <Downsampled><width>66</width><height>66</height><map>…</map></Downsampled>
  <Deltas>
    <None><Data><width>528</width><height>528</height><map>…</map></Data>
          <ScaleFactor>2048</ScaleFactor><QuantBits>6</QuantBits></None>
    <None>… 264 × 264 … 1024 / 7</None>
    <None>… 132 × 132 … 512 / (QuantBits absent)</None>
  </Deltas>
</HeightMap></Content>
```

Tag dictionary 4 names (`HeightMap`, `Downsampled`, `Deltas`, `Data`; `None` implicit), attribute dictionary 5 (`width`,
`height`, `map`, `ScaleFactor`, `QuantBits`). Head of `0x2.ctt`: `02 00` HeightMap, `03 00` Downsampled,
`01 80 04 42 00 00 00` width = 66, `02 80 04 42 00 00 00` height = 66, `03 80 88 44 …` map, 7-bit length 8712 = 66·66·2.

| id | name | where the name lives |
|---:|---|---|
| `0x0002` | `HeightMap` | immediates `0x614d746867696548` + `0x70` in `FUN_141dd11e0` / `FUN_141dd2540` |
| `0x0003` | `Downsampled` | string `0x145202088` (`FileDb_WriteTag(param_2,&DAT_145202088,…)` in `FUN_141debb60`) |
| `0x0004` | `Deltas` | immediates `0x746c6544` + `0x7361746c65` (len 6) in `FUN_141debb60` |
| `0x0005` | `Data` | document tag table |
| `0x0001` | (unnamed `None`) | per-band container |
| `0x8001`/`0x8002`/`0x8003` | `width`/`height`/`map` | document attribute table |
| `0x8004` | `ScaleFactor` | string `0x1452020a8` |
| `0x8005` | `QuantBits` | string `0x145202098` |

`.rdata` `145202070..` = `"Spec\0Deltas\0Downsampled\0QuantBits\0ScaleFactor\0512\01024\0"`. Two serializations ship
(584-page 2026-11-07 sample): size-first (`u32 size; u16 id; u16 0;` payload padded to 8) 288 of 584, id-first (`u16 id`,
LEB128 length) 296 of 584; tables in the 24-byte footer or at the end.

Population (all 52,547, `pages.ctt.names.tsv`): `HeightMap`, `HeightMap/Downsampled`, `HeightMap/Deltas` and
`Downsampled @width/@height/@map` 52,547 each; `Deltas/None` and `Deltas/None/Data` 157,641 (= 3 × 52,547); `@ScaleFactor`
157,641; `@QuantBits` **105,094 (= 2 × 52,547)** — the third band carries no `QuantBits` in any page. No shipped field
is unread by the viewer decoder (`HeightPageTerrain.cs:186-189`, `:226-238` substitute the engine table for the absent
`QuantBits`). 584-page sample (2026-11-07): `map` sizes `8712` (66²·2), `278784` (528²), `69696` (264²), `17424` (132²);
**370,273 numeric tokens** = `66² + 528² + 264² + 132² = 370,260` samples `+ 2` (Downsampled w,h) `+ 9` (3 × w,h,SF)
`+ 2` (2 × QuantBits).

### 3.3 Codec `FUN_141debb60` (both directions) and the band count

`*(char *)(param_2 + 0x40)` is the FileDb read/write flag. It selects `Downsampled` (`FileDb_SelectChunk` →
`FUN_141e26950`), then `Deltas`, and resizes the band vector from the chunk's own count (48-byte stride, count at chunk
header `+0x28`):

```c
uVar10 = (ulonglong)*(uint *)(*(longlong *)(*(longlong *)(param_2 + 0x90) + -0x10) + 0x28);
FUN_141e06760(param_1 + 0x28, uVar10);        /* band count is DATA, not a constant */
for (; uVar10 != 0; uVar10 = uVar10 - 1) FUN_141e20ab0(param_2);
```

The writer pins 3 (`FUN_141dd2540`: `FUN_141e06760(pppppuVar16, 3)`, loop `if (2 < uVar23) break;`). One band element
`0x141deb370` writes `Data`, then `ScaleFactor` only when `|scale − 1| > 2·FLT_EPSILON`, then `QuantBits` (constants
`14550d868` = 1.0f default ScaleFactor, `14550f880` = `0x7fffffff` abs mask, `14550d418` = 1.1920929e-07f). 2D byte-array
serializer `0x141e26e40`: `{width:int, height:int, byte[]}`, count = `width * height`. All three bands are named `None`:
a path query `HeightMap/Deltas/None/Data/map` returns all three (278,784 + 69,696 + 17,424 = 365,904 B) — the viewer pairs
`Deltas/None` with its `Data` child **by document order**, not by path.

### 3.4 Decode `FUN_141dd11e0` (`CHeightPage::DeserializeCTT`) — CONFIRMED

1. Wrap the inflated buffer into a FileDB (`FUN_1400982f0`, `FileDb_ParseFooter`).
2. Round-trip `HeightMap` through `FUN_141debb60`, select it back.
3. Read `Downsampled` via `FUN_141e26950`; read the three `Deltas` children.
4. Resize the page vector to `bands + 1 = 4` (`0x141dd1721`/`0x141dd172f`), zero SF/QB (`0x141dd173e`, `0x141dd1749`).
   Pages `[0..2]` = the bands in file order (finest first); page `[3]` = `Downsampled` (`lVar18 - 0x28`, end of vector).
5. Copy `ScaleFactor`/`QuantBits` per band (lines 404–405: `+0x28`→`+0x70/74/78`, `+0x2c`→`+0x7c/80/84`).

The only arithmetic:

```
0x141dd1a65  MOVZX ECX, byte ptr [RAX + RDX*0x1]   ; band byte
0x141dd1a69  SHL   CX, 0x8
0x141dd1a72  MOV   word ptr [RAX + RDX*0x2], CX    ; page[k].data[i] = (uint16)delta[k].map[i] << 8, k = 0..2
```

`page[3].data = Downsampled.map` (already uint16). Writer side emits one byte per texel
(`0x141dd2a07 MOVZX ECX,byte ptr […+RDX*2]`; `0x141dd2a10 MOV byte ptr […],CL`) — byte asymmetry, §O.

### 3.5 Mip chain, upload, free — CONFIRMED; composition on the GPU — CONFIRMED from the shipped shader

`FUN_141dd41c0` (`CHeightPage::UploadPages`): `uVar8 = uVar1 >> k`, `uVar9 = uVar2 >> k` (page[0] dims), row copy
`FUN_1443d82b0(…, uVar8 * 2)` (raw 16-bit), then `(*plVar3 + 0x158)(plVar3, param_2, k, 0, plVar5, 0, 0, 1)` =
`CopyTextureSubresource(tex, cell, k, …)`. So page index = mip: 0 = 528² (`delta[0]<<8`), 1 = 264², 2 = 132², 3 = 66²
(`Downsampled`). `FUN_141dd1b30` (`Materialize`) frees every page buffer right after (lines 35–54,
`FUN_14009d580(lStackX_18 + 0x10)` per page, `*(param_2 + 0x60) = lVar7`). **No CPU copy survives.**

Composition is the shipped compute shader `reference/shaders/1800/data/shaders/fx/terrain_compress.fx`:
`:110-128` `Dequantize(val, mip)`: `halfRange = 1 << (Q-1); v = val*255 - halfRange; dequant = v / (ScaleFactor * halfRange)`;
`:214-222` `csSynthesize`: `lo = SampleBicubic(dtID.xy*0.5 - 0.25, cSrc2, cSrc2Size); hi = Dequantize(TEXELFETCH2D(cSrc1,
dtID.xy, 0).r, cCurrentMip); cDstFloat[dtID.xy] = lo + hi;` — i.e. `level = bicubicHermite(next coarser, x·0.5−0.25) +
(byte − 2^(Q−1)) / (ScaleFactor·2^(Q−1))`, recursing from the 66² grid (unorm16). Viewer port:
`src/IslandEditor.Viewer/Terrain/HeightPageSynthesis.cs:13-42` (Hermite `a = −0.5` `:56-70`, `SampleBicubic` `:73-91`,
mirror-once edges `:45-53`); `TerrainHeightPages.Page.WorldHeightAt` = `h·256 − 128` (`TerrainHeightPages.Page.cs:69-76`).

Two-method check (unique world XZ only):

| island | vertices | nearest `Reconstruct` mean / max | **`csSynthesize` mean / max** |
|---|---:|---:|---:|
| `moderate_3rdparty06_01` (128 WS) | 8,344 | 36.1 / 1,077 raw (0.141 / 4.21 WS) | **14.4 / 533 raw (0.056 / 2.08 WS)** |
| `moderate_c_01` (768 WS) | 682,695 | 73.3 / 2,027 raw (0.286 / 7.92 WS) | **14.9 / 478 raw (0.058 / 1.87 WS)** |

Shipped arithmetic is 2.5-4.9× closer; its error (0.056-0.058 WS) is the quantisation floor. INFERRED:
`HeightPageTerrain.PageRawZero = 32768`, `RawUnitsPerWorldUnit = 256` (`HeightPageTerrain.cs:59,63`) — the mesh packing's
own zero (128·256); viewer literal, not read from the exe.

### 3.6 `ScaleFactor` / `QuantBits` — CONFIRMED (table + document field)

`.rdata` (`ghidra.ps1 const`): `0x1451fd3b0` = 2048.0f, `0x1451fd3b4` = 1024.0f, `0x1451fd3b8` = 512.0f
(`00 00 00 45 | 00 00 80 44 | 00 00 00 44`); `0x1451fd3c8` = 6, `0x1451fd3cc` = 7, `0x1451fd3d0` = 8. Loaded at
`0x141dda459 MOVSD XMM0,[0x1451fd3b0]`, `0x141dda466 MOV EAX,[0x1451fd3b8]`, `0x141dda479 MOVSD XMM0,[0x1451fd3c8]`,
`0x141dda485 MOV EAX,[0x1451fd3d0]`. A third copy is inlined in `FUN_141dd3640` (Synthesize): `+0x80 = 0x45000000`,
`+0x90 = 0x44800000`, `+0xa0 = 0x44000000`, `+0xb0 = 6`, `+0xc0 = 7`, `+0xd0 = 8`. `FUN_141dd3ae0` (`CompressPages`)
writes the document's `ScaleFactor[3]`/`QuantBits[3]` into `cbTerrainCompress` `+0x80/+0x90/+0xa0` and `+0xb0/+0xc0/+0xd0`
for GPU techniques 4/5 — the only reader of `+0x70`/`+0x7c` (a full-image scan for `mov r32,[reg+0x7c]` /
`movss xmm,[reg+0x70]` in the terrain module found zero other hits). Shipped files: SF 2048/1024/512 bit-identical in
every page; QuantBits `6` and `7` only — band 2's value is the table's **8** (bias measures 128 = 2^7). ScaleFactor is a
**float**. Band bias, `colony01_d_06/normalmaps/0/2x3.ctt`:

| band | dims | min | max | mean | `2^(q-1)` | step `SF/2^q` (raw) |
|---|---:|---:|---:|---:|---:|---:|
| 0 | 528² | 24 | 42 | **32.00** | 32 (q=6) | 32 |
| 1 | 264² | 49 | 84 | **64.01** | 64 (q=7) | 8 |
| 2 | 132² | 100 | 167 | **128.01** | 128 (q=8) | 2 |

`moderate_3rdparty06_01/0x3.ctt` (31,290 B → 374,861 B): L0 n=278784 mean 32.00 min 10 max 62; L1 n=69696 mean 64.01
min 27 max 119; L2 n=17424 mean 128.02 min 65 max 217; downsampled raw int16 30725..31608 (world 120.020..123.469).
Cross-island: 15 pages on 5 islands (`colony01_m_06`, `colony03_a01_01`, `colony01_d_06`, `colony03_d_02`,
`moderate_3rdparty06_01`) all 528²/66², 2048/6 · 1024/7 · 512/8.

### 3.7 What the `.ctt` is not

* It is stored under `normalmaps/` but its root is `HeightMap` — naming only; the normal map is *produced* from it (§5.2).
* It is not the CPU height source (§4) and not a delta pyramid read by the CPU (§C row 4).

### 3.8 Supporting code table (from `HEIGHT-PAGE-PROOF.md` §4, `ghproj` 272,473 functions / 37,889,831 instructions)

| address | recovered as | proves |
|---|---|---|
| `0x141debb60` | height page codec | `Downsampled` then `Deltas`; count at `+0x28`, 48-byte stride |
| `0x141deb370` | one delta element | `Data`, conditional `ScaleFactor`, `QuantBits` |
| `0x141e26e40` | 2D byte-array serializer | `{width,height,byte[]}` |
| `0x141dd11e0` | `.ctt` loader | `<< 8`; copies SF (`+0x28`) and QB (`+0x2c`) per level |
| `0x141dd2540` | `.ctt` writer | 3 levels; writes `_CTT` + zlib |
| `0x141dd8a00` | coarse height sampler/writer side | `heightRaw = (short)(int)(height * 256.0f)`; step `0.5`; dims `floor(nodes·NodeSizeWS)·2 + 1`; `14550de70` = 256.0f, `14550d700` = 0.5f |

---

## 4. Height stores and the CPU sampler

### 4.1 Three separate stores — CONFIRMED

| store | where | format | used for |
|---|---|---|---|
| `CoarseHeightMap` | `rd3d.data Terrain/CoarseHeightMap`; `CTerrainIsland+0x270` | int16, `(cells·NodeSizeWS)·2+1` per axis → 257 × 257 | the **only** CPU height sampler |
| height pages `.ctt` | `normalmaps/<level>/<x>x<y>.ctt` | §3 | GPU only — uploaded, then freed |
| mesh `.tmc` | `meshes/<lod>/<x>x<y>.tmc` | 16-byte vertices, `heightRaw` uint16 | rendered geometry |

The mesh is not generated from the `.ctt` pages.

### 4.2 `CTerrainIsland::GetHeight` `0x141dd8730` — CONFIRMED

```c
int w = *(int*)(this+0x270); int h = *(int*)(this+0x274); short *data = *(short**)(this+0x280);
if (data == 0) return DAT_14550e26c;              // -12.0f
int ix = (int)(2.0f * x + 0.5f);                  // DAT_14550d700 == 0.5f
int iy = (int)(2.0f * y + 0.5f);
ix = clamp(ix, 0, w - 1); iy = clamp(iy, 0, h - 1);
return (float)data[w * iy + ix] * (1.0f/256.0f);  // DAT_14550d480 == 0x3b800000
```

Nearest neighbour, 2 samples per world unit, 1/256 WS per raw step (signed), missing map → −12.0f.
`SerializeBinary` `0x141dd6890` writes the tag through `0x141e13680` with size `(int)(cells · NodeSizeWS) · 2 + 1` = 257,
matching the shipped 257 × 257 map. Port `src/IslandEditor.Core/Data/CoarseHeightSampler.cs`; `--height-mesh <game>
<island>` asserts exactly: heightmap 257 × 257 MATCH; missing map −12; scale 0.00390625; 2 texels/unit; `(0,0)` → −2048;
`(127.9,127.9)` → −2048; `x=18` → texel 36 (−2048); `x=18.5` → texel 37 (−2047); PASS. The coarse map of
`moderate_3rdparty06_01` ranges `-2048 … 5077` raw.

### 4.3 `CTerrainIsland::GetHeightEx` `0x141dd87c0` — bilinear, CONFIRMED by disassembly

The decompiler shows two bare `FUN_144c0af48()` calls; `FUN_144c0af48` is `floorf`.
`ix=(int)2x; iy=(int)2y; fx=2x-floorf(2x); fy=2y-floorf(2y); A,B,C,D = data[clamp(iy..iy+1)*w + clamp(ix..ix+1)];
return (A*(1-fx)*fy + B*(1-fx)*(1-fy) + C*(1-fy)*fx + D*fy*fx) * (1/256)`. Port
`CoarseHeightSampler.GetHeightBilinear`; bilinear agrees better than nearest on every LOD (all-LOD mean 31.08 vs 41.37
raw). See §C row 5 for the older "not recovered" line.

### 4.4 Mesh heights vs coarse map — CONFIRMED measurement

Mesh `heightRaw − 32768` is the coarse map's int16. `moderate_3rdparty06_01`, 67,833 vertices, nearest:

| LOD | vertices | mean abs delta | max | within 1 raw |
|---:|---:|---:|---:|---:|
| 2 | 30,554 | 25.94 | 553 | 27.05 % |
| 3 | 14,541 | 38.34 | 553 | 22.57 % |
| 4 | 9,100 | 49.95 | 553 | 18.55 % |
| 5 | 7,177 | 58.62 | 553 | 16.36 % |
| 6 | 4,409 | 87.47 | 839 | 12.13 % |
| 7 | 2,052 | 95.06 | 1,331 | 9.50 % |

LOD 2 bilinear 18.79 (p99 56 vs 134). The mesh comes from a **finer field**; the coarse map is a 2-samples-per-unit
downsample. The producer of `island+0x270` is `CTerrainIsland::SetHeightmapBlock` `0x141dd9320` (virtual, no resolved
caller); the `.ctt` path never writes it (§O).

### 4.5 Session-level height chain, ray-cast fallback and page-pyramid negatives (from `reference/testings/RD3D-TERRAIN.md` §4)

Source: `reference/testings/RD3D-TERRAIN.md` §4.1–§4.6 (2026-11-03, `ghproj`). `GetHeight` (§4.2), `GetHeightEx` (§4.3,
corrects the source's "arithmetic NOT recovered", §C row 20), the `.ctt` decode (§3.4), the upload/free (§3.5) and
`ScaleFactor`/`QuantBits` (§3.6) are already carried; this adds the session layer and the evidence lines. Labels as in the
source (decompiled verbatim = CONFIRMED decompile; not re-verified on instructions here).

Chain: `CSessionTerrain::BuildHeightTexture` `0x141dcd420` → `CSessionTerrain::GetHeight` `0x141dccee0` → (analytic
plane) or `FindIsland` `0x141dccad0` → `CTerrainIsland::GetHeight` `0x141dd8730` → (map empty, `+0x278 == 0`)
`GetHeightWithRaycast` `0x141dd8a00` → `RayCast` `0x141dd7df0` → `RayCastNode` `0x141dd7fd0`.

- **`CSessionTerrain::GetHeight` `0x141dccee0`** (this, worldX, worldZ): if `m_bAnalytic` (`this+0xa0`) returns
  `((x − (sizeX>>1))·[+0xac] − (z − (sizeZ>>1))·[+0xa8])·[+0xa4]`; else `FindIsland(x,z)` (null → −12.0f
  `DAT_14550e26c`) and calls the island sampler with `localX = x·M[0x5c] + z·M[0x60] + M[0x64]`, `localZ = x·M[0x68] +
  z·M[0x6c] + M[0x70]`. The island transform lives in the island object at `+0x44..+0x70` (two 2×2 blocks, translation
  `+0x64`/`+0x70`, third row `+0x50/+0x54/+0x58`: `worldY = localZ·M[0x54] + localX·M[0x50] + M[0x58]`, used by the
  ray-cast path). `FindIsland` (120 B) is a linear scan of `m_islands` with a world-space AABB test, result a
  `CTerrainIsland*`. `0x141dccf90` (and `0x141dd8b50`) use `(float)FUN_141dd87c0(...)` (the bilinear `GetHeightEx`).
- **`CSessionTerrain::BuildHeightTexture` `0x141dcd420`**: float texture, `texW = sizeX·2`, `texH = sizeZ·2`, vector
  at `+0x60` resized keeping the overlapping top-left corner; `+0x50/+0x54/+0x58` = W/H/W·H;
  `data[iy·texW+ix] = GetHeight(ix·0.5f, iy·0.5f)` (`DAT_14550d700` = 0.5f) over the dirty rect; upload
  `FUN_141dce140` into `m_pHeightTexture` (`+0x80`). Texel `(ix,iy)` ↔ world `(ix/2, iy/2)`, the inverse of the island
  sampler's `round(2x)`.
- **Heightmap dimensions** `SetHeightmapBlock` `0x141dd9320`: `(int)(sizeX·unitScale)·2+1` × `(int)(sizeZ·unitScale)·2+1`
  int16 (`this+0xa4/+0xa8/+0xb0`) — the 257 × 257 of §4.1. The island sampler clamps `ix = min(max((int)(2x+0.5), 0), w-1)`, i.e. round-half-up for `x>=0`.
- **Ray-cast fallback** `0x141dd8a00`: three rays from `y = 256.0f` (`DAT_14550de70`), direction `(0,−1,0)`
  (`DAT_14550e1b0` = −1.0f), at `(x,z)`, `(x+0.1,z+0.1)`, `(x−0.1,z−0.1)` (`DAT_14550d580` = 0.1f); −12.0f if all miss.
  `0x141dd7fd0` walks the cluster tree: node stride `0x30`, children at `node+0x28`, counts `+0x18/+0x1c`; leaf `+0x18`
  mesh, `+0x28/+0x2a` int16 min/max heights, `+0x2c` packed AABB (`x = bits 0..10`, `z = bits 11..21`, level
  `bits 22..25`, size `NodeSizeWS << level`, `this+0x100`); slab test, then per triangle `FUN_1411a5640(origin, dir, v0,
  v1, v2, &t, &bary)`. Vertex decode there: `posX = u16·unitScale (+0xb0)`, `posY = u16·(1/256) − 128.0f`
  (`DAT_14550d480`, `DAT_14550de08` = `0x43000000`), `posZ = u16·unitScale` — matches `UNPACK_POSITION` (§8).
- **`GetNormal` `0x141dd8b50`**: 4-tap central difference, `eps = DAT_14550d604` = 0.2f, normalised.
- **`ChunkLoadCTT` `0x141dcf910`** checks the magic `0x5454435f` (`"_CTT"`) in the blob at `cell+0x38` and decodes into
  `cell+0x58` (§3.4). Source struct view: `PageA` = 0x28 B `{w, h, count, pad, vector<uint16> data}` (`PageA::data`);
  `Delta` = 0x30 B (`0x141deb370` + `0x141e26e40`; tags `DAT_14509636c` w, `DAT_14512aaac` h, `DAT_145202ba4` `"Data"`,
  `+0x28` ScaleFactor, `+0x2c` QuantBits default 8); `Pages.resize(nLevels+1)` via `FUN_141e069c0`, accepted only when
  `2 < nLevels`. `0x141dd00d0` picks `.dds` vs `.ctt` by `ChunkLevels::m_bEnabled` (`this+0x65`), name
  `"%ls%d/%d%s%d%s"` (§5.3).
- **Upload `0x141dd41c0`**: destination must match `w0` (`tex+0xac & 0xffff`), `h0` (`>>16`) and level count
  (`tex+0xb8 & 0x3ff`); per level `CreateUploadTexture` `0x141dd56b0`, row memcpy of `2·(w0>>k)` bytes, Unlock (vtable
  `+0xb8`), `CopyTextureSubresource` (vtable `+0x158`) — the only reader of the uint16 page arrays.
- **Free `0x141dd1b30`**: lookup `FUN_141dd4a00` (mgr `+0x6c` clear) or `FUN_141dd5580(…, 0x11)` (set); after the upload
  each `PageA.data` is freed (`FUN_14009d580`) and `Pages.end = Pages.begin` (`0x141e07770` / `0x141e07880`); then
  `FUN_141dd3ae0` (cb), `texelSizeWorld(level) = (float)(PageSizeCells << level) · unitScale` (mgr `+0x5c`, `+0x58`), and
  if mgr `+0x40`: `FUN_141dd3e00`, `FUN_141dd4610`, `FUN_141dd43f0`.
- **No CPU sampler over the page pyramid** (negatives, CONFIRMED byte scan): `Pages` readers are only `0x141dd11e0`,
  `0x141dd2540`, `0x141dd41c0` in `0x141dc0000..0x141e40000`; a full-image scan for `mov r32,[reg+0x7c]` (`8b417c 8b437c
  8b457c 8b487c 8b507c 8b467c 8b477c 8b497c 8b4a7c 8b4d7c 8b4e7c 8b4f7c 8b517c 8b527c 8b537c 8b557c 8b567c 8b577c`) hits
  only `0x141ee6030`, `0x141e3dc80`, `0x141eaceb0`, `0x141ee3200`, `0x141ee7980` (unrelated); `movss xmm,[reg+0x70]` hits
  only `0x141de8100` (bake node) and `0x141e5fc20`. The GPU side is `cHeightPageTex`, `cTrnHeightPageUVFactor`,
  `cTrnHeightPageUVOffset`, `cTrnUnitScale` (formerly documented in `..\..\archive\testings\RD3D-CLASSES.md`).

---

## 5. Border texels, normal-map production, tint pages

### 5.1 `HeightPageBorderTexels` — CONFIRMED code, value from data

`0x141dda521 MOV EAX,[R14 + 0xe8]` → `0x141dda53a MOV [RSP + 0x20],EAX` (5th arg of `FUN_141dd4610`), subtracted twice:

```c
uVar9  = (*(uint *)(param_3 + 0xac) >> 0x10) + param_5 * -2;   /* height - 2*border */
uVar10 = (*(uint *)(param_3 + 0xac) & 0xffff) + param_5 * -2;  /* width  - 2*border */
if (((uVar9 | uVar10) & 3) != 0) return 0;                      /* BC5 needs /4 */
FUN_141dd5580(uVar2, param_1 + 0x130, uVar10, uVar9, 1, 6);                         /* height texture */
FUN_141dd5580(L"TerrainCompress.NormalTexBC5", param_1 + 0x138, uVar10 >> 2, uVar9 >> 2, 1, 0x1c);
```

`PageSize 512 + 2·8 = 528` stored; normal target 512 × 512, BC5 128 × 128 blocks (`0x141dd4786`/`0x141dd478a SHR …,0x2`,
`0x141dd477e MOV [RSP+0x28],0x1c`). The border lets the forward difference fetch `+int2(1,0)`/`+int2(0,1)` unclamped.
The 66 grid is `528 / 8` (1 coarse texel per 8 page texels); its "+2" is its own ring. The value 8 is
`Terrain/HeightPageBorderTexels` measured by the viewer (`GridWidth` 4096 nuggets, `PageSize` 512, `UnitScale = 1/32`;
`CoarseHeightMap` 257² over 4096 nuggets = 16 nuggets per coarse cell).

### 5.2 Normal pass and `cNormalScale` — CONFIRMED

Chain `FUN_141dd1b30` → `FUN_141dd3ae0` (`CompressPages`) → `FUN_141dd4610`; `FUN_141dda370` is the single-cell variant.
Binds: `param_1+0x130` height source (`0x141dd4760`, format id 6); `+0x138` `TerrainCompress.NormalTexBC5`
(`LEA RCX,[0x145201250]` at `0x141dd4765`, created `0x141dd4796`, format `0x1c` = 28 = `DXGI_FORMAT_BC5_UNORM`, INFERRED by
DXGI numbering); `+0x20/+0x28/+0x30` → `cSrc1/cSrc2/cSrc3` via vtable `+0x10` (`0x141dd47dc`, `0x141dd4820`,
`0x141dd4864`); `+0x50` destination (`0x141dd48a6`). Dispatch `FUN_141dd53d0(param_1, 7, w, h)` (`0x141dd48bc MOV EDX,0x7`,
`0x141dd48c4 CALL 0x141dd53d0`), then technique `10` after the BC5 block pass. Kernel `terrain_compress.fx:297-304`:
`h0=fetch(cSrc1,c); hx=fetch(cSrc2,c+int2(1,0)); hz=fetch(cSrc3,c+int2(0,1)); dx=(1,(hx-h0)*cNormalScale,0);
dz=(0,(hz-h0)*cNormalScale,1); n=normalize(cross(dz,dx))` — forward difference, `n.y > 0`; the viewer's CPU evaluation
matches term for term (`TerrainNormals.cs:18-31`, `TerrainHeightPages.Sampling.cs:40`).

```
0x141dd4638  MOVAPS XMM7,XMM3                 ; param_4
0x141dd471f  MOV EDX,0x1
0x141dd4724  MOV ECX,[RBP+0x10]               ; mip k
0x141dd4729  SHL EAX,CL                       ; 1 << k
0x141dd4746  CVTDQ2PS XMM6,XMM6
0x141dd475c  MULSS XMM6,XMM7                  ; (1<<k) * UnitScale
0x141dd4867  MOVSS XMM0,[0x14550de70]         ; 256.0f (00 00 80 43)
0x141dd487a  DIVSS XMM0,XMM6
0x141dd488e  MOVSS [RSI+0x100],XMM0           ; cNormalScale (cbTerrainCompress + 0xA0)
0x141dd487e  MOV   [RSI+0x104],EAX            ; border texels
0x141dda37e  MOV R14,RCX ; 0x141dda52b MOVSS XMM3,[R14+0xb0]   ; caller: UnitScale
```

**`cNormalScale = 256.0f / ((float)(1 << mip) · UnitScale)`**; at mip 0 with `UnitScale = 0.03125` (INFERRED per island
from `PageSize 512` over 16 WS) = 8192. The viewer's `256 · texelsPerWorldUnit` is identical at mip 0
(`TerrainNormals.cs:46-53` cites the address); that 256 normalises the 16-bit height texture is INFERRED
(`TerrainHeightPages.Sampling.cs:66-71`). The engine's BC5 normal page is not produced by the viewer
(`TerrainBuilder.Colors.cs:71`); mesh normal unpack `b/255·2−1` follows `GetColor(...).rgb*2-1`; BC5 unpack
`normalize(sample.xzy*2-1)` cited, not re-derived. OPEN: subresource of each `cSrc` view; format id `0x14` of the
4-byte intermediate in `FUN_141dd3640`.

### 5.3 Tint pages (`+0x65 == 0`) — CONFIRMED

| | `/normalmaps/` (`island+0x4c0`) | `/tintmaps/` (`island+0x5a0`) |
|---|---|---|
| `+0x65` | `!= 0` | `== 0` |
| ext / format | `.ctt` FileDB `HeightMap` + zlib, 4-level mip chain | `.dds` **BC1/DXT1** |
| writer | `FUN_141dd2540` | `rdsdk__WriteBC1ImageToDDS(auStack_60, lStack_100, uVar7)` |
| reader | `FUN_141f78490` → `FUN_141dcf910` → `FUN_141dd11e0` | `FUN_141ebca50(DAT_1462bc750, …)` |
| cell field / source | `Cell+0x50`, one byte per texel | `Cell+0x38`, BC1 blocks, one per `0x28`-byte record |

`colony01_d_06/tintmaps/0/2x2.dds` 131200 B: `"DDS "` hdr 124, 512 × 512, mipmaps 1, `DXT1`, pf.flags 0x4, caps
0x4001000 — single-mip, **no border ring** (512 = `PageSize`). Path builder `FUN_141dd1d50`:
`pwVar1 = L".dds"; if (param_7) pwVar1 = L".ctt"; FUN_1400537f0(param_2, L"%ls%d/%d%s%d%s", dir, level, x, &DAT_1452018e4, y, ext)`;
`0x1452018e4` = `"x"` → `<dir><level>/<x>x<y>.<ext>`. Tint level-0 cell span 16 WS = `PageSize · UnitScale` — INFERRED
(no code computing a tint rectangle found). Tint atlas and consumers: `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`.

---

## 6. `.tmc` mesh page — the recovered reader chain

### 6.0 Map of the old `.tmc` notes

`READER-TMC.md` (2026-11-07, `ghproj_terrain`) §1–§9 and `READER-TMC-MESH.md` (2026-11-08) §1–§10 describe the same
reader; facts are merged here once. `READER-TMC.md` §7 (code diff) and §8 (verification run) → §6.10; UNKNOWN lists → §O.

### 6.1 File — CONFIRMED

`meshes/<lod>/<x>x<y>.tmc`, **no container, no compression**: the stored bytes are the FileDB document. On
`moderate_3rdparty06_01` all 26 pages start `02 00` (v1 tag id 2 = `Meshes`; see §C row 7) and none starts `_CTT`.
First page `meshes/0/0x0.tmc`: archive 11 offset 1,112,992,589, stored 21,622, sha256 `c1427dbd88029eca`, head
`02 00 01 80 04 20 00 00 00 02 80 04 20 00 00 00 03 80 …` (width 32, height 32). Population: 0 of 26,339 mesh pages are
`_CTT`-wrapped (`docBytes == storedBytes` on every row); the engine has no such branch. The viewer's
`MeshPageReader.Decode` `_CTT` acceptance (`IslandPages.cs:113-117`) is a viewer affordance (§13.3).

Path literal `"%ls%d/%d%s%d.tmc"` at **`0x145201d38`**, built by `0x141dde330` (`FUN_1400537f0(param_1,L"%ls%d/%d%s%d.tmc",
param_2,param_5,param_3,&DAT_1452018e4,param_4)`) and by the per-page loader `0x141dde030`; `0x1452018e4` = `L"x"`
(`78 00`); root `"/meshes/"` at **`0x145201d60`** (UTF-16LE), used by `0x141ddcd00` (`FUN_14004e610(puVar1,L"/meshes/",8)`)
and `0x141ddcf40`. Argument placement in `0x141dde330` (`0x141dde34f`..`0x141dde377`): `arg1 = c` (`141dde365 MOV
R9D,[RSP+0x80]`), `arg2 = a` (`141dde360 MOV [RSP+0x20],R8D`), `arg3 = "x"` (`141dde354 LEA RAX,[0x1452018e4]`), `arg4 = b`
(`141dde34f MOV [RSP+0x30],R9D`), format `141dde370 LEA RDX,[0x145201d38]` → `<root>/meshes/<level>/<x>x<y>.tmc`. In
`0x141ddcf40`: `0x141dde330(out, "/meshes/", iVar16, iVar15, uVar12)` (x inner over `piVar1[0]`, y outer over `piVar1[1]`,
level = index into the per-level array `page+0x48`, stride `0x28`). `0x141dde030(page, x, y, level, immediate)` builds the
path and calls the async reader `0x141f78490`. A loaded chunk object stores `+0xc` x, `+0x10` y, `+0x14` level
(`0x141ddc8f0` path rebuild); destructor `0x141dde190` clears the grid slot at `level*0x28 + …`.

### 6.2 Document shape — CONFIRMED

```
Meshes                                  [width(4), height(4)]           ("Meshes" literal 0x145201c9c, 4D 65 73 68 65 73 00)
  map                                                                  ("map" 0x145202ba4)
    None                                [Indices(0), Vertices(0), UsedMaterialBits(4)]
      GroundObjects
    None                                [Indices(144), Vertices(272), UsedMaterialBits(4)]
      GroundObjects
    … (1,024 clusters = 32 × 32)
```

`moderate_3rdparty06_01/meshes/0/0x0.tmc`: FileDB v1, 1 top-level tag, tag dictionary `Meshes`, `map`, `GroundObjects`;
attributes `width`, `height`, `Vertices`, `Indices`, `UsedMaterialBits`. `width`/`height` = 32 at all eight LOD levels
(`--doc-attrs` on `meshes/{0..7}/0x0.tmc`): the cluster grid does not shrink with LOD. Population: `Meshes/map/None`
**26,971,136 = 26,339 × 1,024** exactly (every page, empty or not); `@Vertices`, `@Indices` on all; `@UsedMaterialBits`
26,971,112 (**24 clusters omit it** = the `0xffffffff` sentinel); `GroundObjects` present (often empty) on every cluster,
**280,881** `GroundObjects/None` records; `Meshes @width/@height` 26,339 each.

Shipped name tables (byte scan, `packages\`):

| file | bytes | tag names | attribute names |
|---|---:|---|---|
| `moderate_3rdparty06_01/meshes/2/0x0.tmc` | 828,347 | `GroundObjects`, `map`, `Meshes` | `RotationsY`, `Coverages`, `FileName`, `ID`, `Vertices`, `Indices`, `PositionsXZ`, `UsedMaterialBits`, `height`, `width` |
| `moderate_3rdparty06_01/meshes/7/0x0.tmc` | 78,236 | same | `Vertices`, `Indices`, `UsedMaterialBits`, `height`, `width` |
| `colony03_a01_01/meshes/0/0x0.tmc` | 21,622 | same | same |
| `colony01_m_06/meshes/0/0x0.tmc` | 65,736 | `GroundObjects` only | `width`, `Indices`, `height`, `Vertices`, `UsedMaterialBits` |

`"None"` occurs 0 times in all four tables — clusters are unnamed (tag id 1). `IndexCount`, `VertexCount`, `HasMesh`,
`MinY`, `MaxY`, `BoxMin`, `BoxMax`, `LevelSizeX`, `LevelSizeZ`, `NodeSizeWS` occur 0 times: a `.tmc` cluster carries **no
bounds, centre or radius** (those belong to the node-tree document, §9); the viewer computes them from vertices
(`TerrainChunk.Min/Max`, `Center`). `colony01_m_06/meshes/0/0x0.tmc` lacks `Meshes`/`map` names — provenance OPEN
(a FileDB round-trip that drops unnamed tags would produce it); not an engine variant. It still parses in the viewer
(0 FAIL) because its nodes are `None`.

### 6.3 The read chain — CONFIRMED (recovered 2026-11-08)

`0x141ddcbe0 → 0x141ddbe80 → 0x141e14700 → 0x141e280e0 → 0x141ddecd0` (plus `0x141e0ed00` for `GroundObjects`). The
older chain wording `0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0` (AGENTS.md) names `0x141e238b0`, which is the
write-side iterator — see §C row 9.

| address | role | proof |
|---|---|---|
| `0x141ddcbe0` | read entry: parse bytes as FileDB, hand to page handler | `puVar1 = *(longlong **)(param_2 + 0x38); FileDb_ParseFooter(alStack_e8, *puVar1, *(undefined4*)(puVar1+1)); FUN_141ddbe80(*(param_2+0x58), alStack_e8)` |
| `0x141ddbe80` | open `"Meshes"`, dispatch | `141ddbed8 MOV EAX,[0x145201c9c]` + `141ddbee1 MOVZX EAX,word ptr [0x145201ca0]` + `141ddbed0 MOV qword ptr [RBP-0x11],0x6`; also `141ddc12a`; FNV-1a → `FileDb_SelectChunk`; `FUN_141e14700(page+0x18, doc)`; write arm `FileDb_WriteTag(doc,"Meshes",…)` |
| `0x141e14700` | page handler on `doc+0x40` (registry populated at runtime, pointer table in BSS) | `141e14767 CMP byte ptr [R14+0x40],DIL`; read: hash `"map"`, select, resize, `141e149f1 CALL 0x141e12730`, per entry `141e14a09 CALL 0x141e280e0`; write: `141e14a44 CALL 0x141e238b0` |
| `0x141e280e0` | per-cluster read wrapper | read `sub_140099350(arg1,"map")` at `0x141e280fd`, write `FileDb_WriteTag(arg1,"map")` `0x141e28137`; `141e2810c CALL 0x141ddecd0` |
| `0x141e238b0` | **write-side** iterator over the in-memory cluster array | `141e238f0 LEA RDX,[0x145202ba4]` / `141e238f7 CALL 0x140098f20` (`FileDb_WriteTag`); loop `(param_3[1]-param_3[0])/0x60` (`IMUL RDX`/`SAR RDX,0x4` at `141e23917`/`141e2391a`); `141e23930 LEA R14,[R8+R8*0x2]`, `141e23934 SHL R14,0x5` (stride `0x60`), `141e23938 ADD R14,R9`, `141e23949 CMP byte ptr [RSI+0x40],0x0`; per record `FUN_141ddecd0`; `FileDb_WriteEnd` |
| `0x141ddecd0` | per cluster: `Indices`, `Vertices`, `UsedMaterialBits` (bidirectional on `doc+0x40`) | §6.4–§6.6 |
| `0x141e0ed00` → `0x141e1fbe0` → `0x141dea000` | per cluster: `GroundObjects` | §7.3 |
| `0x1400997c0` | 4-byte int accessor | §6.6 |

`0x141ddcbe0` is **virtual**: whole-image scan finds 0 `E8`, 0 `E9`, 0 absolute pointers, 0 RVA entries; its only
reference is `.xtext 0x1451fa488` = slot 5 of vtable `0x1451fa460` (class `.?AVZLF`, 15 slots). Guards:
`page && page[+0x38] && page[+0x40]`, then `page[+0x58]`. It ensures the document owns both FileDB dictionaries — two
0x98-byte objects via `FUN_1400b18b0(obj, base)` with **id bases 1 and 0x8000** (tag / attribute dictionaries, as
`0x1400988b0` at construction, `READER-FILEDB.md:67`), reused via `FUN_1400b1990`. Nodes are selected by **name hash**
(FNV-1a 64, `0x100000001b3`, offset `0xcbf29ce484222325`; idiom repeated in `0x141ddbe80`, `0x141dde390`, `0x141ddecd0`); a
name absent from the document's table ⇒ id `0xffffffff` ⇒ `return 1` with nothing loaded (a page without `"Meshes"` is
silently skipped). Attribute block: `[+0x0] u32 byte size`, `[+0x4] u32 tag id`, `[+0x8] payload`.

Literals the per-cluster reader knows (the only fields):

| literal | address | used at |
|---|---|---|
| `"Vertices"` | `0x1451ec9e8` | `141ddf302 LEA RDX,[0x1451ec9e8]`, `141ddf1ac MOV RAX,[0x1451ec9e8]` |
| `"Indices"` | `0x1451ea450` | `FUN_141cf8770(param_2,&DAT_1451ea450,chunk+0x10,…)` |
| `"UsedMaterialBits"` | `0x145201dc8` | `141ddf353 LEA RDX,[0x145201dc8]` |
| `"GroundObjects"` | `0x145201db8` | `0x141e0ed00`: `FUN_14004f950(auStack_28,"GroundObjects")` |
| `"map"` | `0x145202ba4` | `141e238f0` |

`"width"`/`"height"` are never referenced from the terrain module (`0x141dd0000`–`0x141e30000`): of 8 `width\0` and 4
`height\0` in the image, the only referenced ones are `0x14509636c` (from `0x141f7edf0`, `0x141f83e60`, `0x141f7f1e0`,
`0x140c7ad40`, `0x140c79fe0`, `0x1407766d0`, `0x140364290`) and `0x14512aaac` (from `0x141f83e60`, `0x141f7f1e0`,
`0x142470fd0`, `0x144359fe0`, `0x144359bc0`); corpus grep `renderer.c`/`named.c`: `"width"` 0, `"height"` 2 unrelated
(`renderer.c:355533`, `:458358`). The **writer** `0x141ddcf40` does consume the page-set grid structurally: it walks
`arg1+0x48..+0x50` as `0x28`-stride `{u32 width @+0x00, u32 height @+0x04, ptr array @+0x10}`, indexing `ptr[width*j+i]`
(`0x141ddcfe4`, `0x141ddcff9`, `0x141ddd00f`). Whether the render path reads them: OPEN. Their meaning (cluster grid) is
INFERRED from 32 × 32 = 1,024.

### 6.4 Cluster record (in memory, `0x60` bytes) — CONFIRMED

| off | field | instruction |
|---:|---|---|
| `+0x10` | `Indices` vector (24 B, 2-byte elements) | `141ddf15d MOV R9,[RSI]`, `141ddf160 MOV RAX,[RSI+0x8]`, `141ddf167 SAR RAX,0x1` |
| `+0x28` | `Vertices` vector (24 B, 16-byte elements) | `141ddf32b MOV R9,[R14+0x28]`, `141ddf32f MOV R8,[R14+0x30]`, `141ddf333 SUB R8,R9`, `141ddf336 AND R8D,0xfffffff0` |
| `+0x40` | `UsedMaterialBits` int32 | `141ddf349 LEA R8,[R14+0x40]` |
| `+0x48` | `GroundObjects` vector (24 B, 0x70-byte records) | `141ddf362 LEA R8,[R14+0x48]` |

The remaining bytes are runtime state, never serialised (OPEN; the 2026-11-07 note counted "0x48 other bytes", the
2026-11-08 note "0x4c" before `+0x48` was mapped — both just mean "not serialised").

### 6.5 Vertices and indices — CONFIRMED (stride from the loader, packing from the shader: two methods)

Read branch (`doc+0x40 != 0`, `141ddf2c8..141ddf2fb`):

```
141ddf2db  MOV EAX,dword ptr [RAX]      ; attribute byte size
141ddf2dd  TEST AL,0xf                  ; multiple of 16
141ddf2df  JNZ  0x141ddf2bb             ; otherwise leave the cluster's vector EMPTY (no message)
141ddf2e1  MOV EDX,EAX
141ddf2e3  SHR RDX,0x4                  ; count = size / 16
141ddf2e7  LEA RCX,[R14 + 0x28]
141ddf2eb  CALL 0x1400d6c40             ; resize(count)
141ddf2f0  MOV R8D,dword ptr [RBX] ; 141ddf2f3 LEA RDX,[RBX + 0x8] ; 141ddf2f7 MOV RCX,[R14 + 0x28]
141ddf2fb  CALL 0x1443d82b0             ; memcpy — no vertex field is interpreted
```

Write branch: `141ddf302` builds `"Vertices"`, `1400b1cc0` maps name → id, `141ddf336 AND R8D,0xfffffff0`,
`141ddf340 CALL 0x140098810` appends. Byte-accounting helper `0x141ddc1a0` charges indices `(end-begin >> 1) * 2` and
vertices `(end-begin) & ~0xf`. `Indices` read via the shared `uint16` array accessor `0x141cf8770`
(`renderer.c:154327-154351`):

```
154343  if ((puVar3 != 0) && ((*puVar3 & 1) == 0)) {      // odd byte count -> attribute dropped
154344      FUN_1401b85a0(param_3, *puVar3 >> 1);          // resize(bytes / 2)
154345      FUN_1443d82b0(*param_3, puVar3 + 2, *puVar3);  // memcpy
154349  param_3[1] = *param_3;                             // else: empty
```

Indices are 16-bit LE and **local to their cluster** (each cluster resizes its own vectors; nothing rebases). Topology is
not set by the reader; triangle list is INFERRED: `moderate_3rdparty06_01` 26 pages total 692,730 B = 346,365 indices =
3 × 115,455; vertices 1,085,328 B = 67,833 × 16; sample cluster 144 indices (48 triangles), 272 B vertices (17 × 16).
`meshes/2/0x0.tmc` (largest): 1,024 chunks, `Vertices` 488,864 B = **30,554 vertices** (`/16`; the older diagnostic
printed 244,432 = `/2` "values"), `Indices` 289,794 B = 144,897. `meshes/0/0x0.tmc`: 0 B / 0. Terrain line on that island:
`4 page(s), 864 chunk(s), 35,461 vertices, 48,361 triangles`.

The 16-byte stride belongs to this page type only: `0x141cd6b50` reads `Vertices` (`141cd6b85`) / `Indices`
(`141cd72a9`) with a **0x14 = 20-byte** stride (`… == (… / 0x14) * 0x14`); `0x141c9be40` reads `Indices` (`141c9be6c`,
`141c9be73`). Their page types: OPEN.

### 6.6 `UsedMaterialBits` — uint32, optional, default `0xffffffff` — CONFIRMED

```
141ddf349  LEA R8,[R14 + 0x40]
141ddf34d  MOV R9D,0xffffffff          ; default
141ddf353  LEA RDX,[0x145201dc8]       ; "UsedMaterialBits"
141ddf35d  CALL 0x1400997c0
```

`0x1400997c0`: write `if (default != *value) FUN_140098e50(doc, name, 4, value)`; read `if (blk && *blk == 4) *value =
blk[2]`. Written only when ≠ `0xffffffff`; on read a size ≠ 4 keeps the default. Bit meanings: **OPEN** (no consumer of
cluster `+0x40` in `renderer.c`, `named.c`, `range_141dd8000_141de4000.c`). The viewer does not consume it.

### 6.7 Vertex layout — 16 bytes, one stream (`NuggetsVertex = C4u_C4c_C4c`) — CONFIRMED

Shipped `data/shaders/include/terrain.fxh:482-487`:

```hlsl
struct VSInputTerrain {
    VTX_UINT4 PositionOS : COLOR(0);   ///< [Position-x, Position-y, Position-z, Texcoord-u]
    float4    NormalWS   : COLOR(1);   ///< [Normal-x, Normal-y, Normal-z, Texcoord-v low byte]
    float4    TangentWS  : COLOR(2);   ///< [Tangent-x, Tangent-y, Tangent-z, Texcoord-v high byte]
};
```

`functions_terrain_internal.fxh:8-10`: `UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) +
float3(0.0, -128.0, 0.0))`, `UNPACK_TEXCOORD_U(v) (float(v) / 65535.0)`, `UNPACK_TEXCOORD_V(lowByte, highByte) ((lowByte +
highByte * 256.0) * 255.0 / 65535.0)`. Skirt flag `terrain.fxh:552-554` (`output.NormalWS.w = normalOS.y < 0.0;
normalOS.y = abs(normalOS.y);`, line 553). Normal/tangent decode `GetColor(x).rgb * 2.0 - 1.0` (`terrain.fxh:549-550`);
`GetColor` (`functions.fxh:153-160`) is only a `bgra` swizzle on DX10+. Texcoord U `:582`, V `:583`.

| off | size | field | format | decode |
|---:|---:|---|---|---|
| `+0x0` | 2 | `PositionOS.x` | uint16 | `x · cTrnUnitScale` |
| `+0x2` | 2 | `PositionOS.y` | uint16 | `raw / 256 − 128` WS |
| `+0x4` | 2 | `PositionOS.z` | uint16 | `z · cTrnUnitScale` |
| `+0x6` | 2 | `PositionOS.w` | uint16 | texcoord u `/ 65535` |
| `+0x8..+0xA` | 1 each | `NormalWS.xyz` | unorm8 | `b/255 · 2 − 1`; sign of y before `abs` = skirt flag |
| `+0xB` | 1 | `NormalWS.w` | uint8 | texcoord v **low** byte |
| `+0xC..+0xE` | 1 each | `TangentWS.xyz` | unorm8 | `b/255 · 2 − 1` |
| `+0xF` | 1 | `TangentWS.w` | uint8 | texcoord v **high** byte |

No floats, no half, no snorm. `v = (low + high·256) · 255 / 65535` on normalised components equals `(low + high·256)/65535`
on bytes (viewer form `(normalAlpha + tangentAlpha * 256) * 255 / 65535`; the `·255` is a normalisation artefact).
`NuggetVertexCodec.Decode` (`src/IslandEditor.Core/Data/NuggetVertexCodec.cs:81`, `:89`) applies exactly this.

Engine side: shipped technique declares `VertexLayout = NuggetsVertex` (`terrain_baking.fx:1085/1099`); registry entry
`NuggetsVertex = C4u_C4c_C4c` (`engine-vertex-formats.tsv`, `.rdata 0x145f245a0`), consumed at `0x141d4cf01` (loop bound
`0x141d4cf62 cmp r9d,0x19`, format read `0x141d4d01e`). 16 = **8 + 4 + 4**: `C4u` = 4 unsigned components in 8 bytes,
`C4c` = 4 × unorm8 in 4 bytes; `COLOR(1)`/`COLOR(2)` sit at `+8`/`+12` of the same buffer (one vector, one `memcpy`). The
token → `DXGI_FORMAT` mapping is OPEN (format-string parser not located; `uint4` names four components, not
`R32G32B32A32_UINT`). See §C row 8 for the withdrawn "separate streams" reading.

Input-layout machinery (CONFIRMED addresses, 2026-11-08): no static `D3D11_INPUT_ELEMENT_DESC` (`"vsTerrain"`,
`"hsTerrain"`, `"psTerrain"` 0 occurrences; 16 `"COLOR"` strings, none in a 0x20-stride record; `renderer.c:138455` is
generic shader reflection). Reflection builder `0x141ce2090` (2,936 B; only caller `0x141cdc7f0` at site `0x141cdc8f1`,
1 `E8`/0 `E9`/0 qword) emits a `0x30` internal record (`0x141ce2838`) and a **`0x20` `D3D11_INPUT_ELEMENT_DESC`**
(`0x141ce294d`, grow `0x141ce295e`); push helpers `0x141cf5be0` / `0x141cf5610`; ordering `0x141ce4520`; semantics
upper-cased at `0x141ce2473`. Semantic enum: `SV_POSITION` 0, `NORMAL` 1, `TANGENT` 2, `BINORMAL`/`BLENDWEIGHT` 3,
`TEXCOORD` 4, `COLOR` 5, `BLENDINDICES` 7. Format index: `float` → `n-1`; 3-char type at `data_1451ea76c` → `n+0xa`;
`uint` → `n+0xe` — `PositionOS` `uint4` → 0x11, `float4` → 3; do **not** read those as byte widths (OPEN which side supplies
the formats). `0x141cdc7f0` is the per-technique PSO loop (`0x141cdc827` `tech->vtable[0x28]`; up to **six** stream-name
slots at `tech+0x38+0x20*j` (`0x141cdc8cd`), per-slot `0x141cdc9f0` (`0x141cdc8c3`); PSO call `tech->vtable[0x10]` at
`0x141cdc909`). `0x141cdc9f0`: slots are `std::string` names (presence = length at `+0x10`); key built at
`0x141cdca8b..0x141cdcb00`, `0x141cdca5d..0x141cdca74`, `sub_141ce8220` at `0x141cdcb69`; FNV1a32 (`0x811c9dc5`,
`0x01000193`) at `0x141cdcc9a..0x141cdccbb`; cache at `arg1+0x70` (`0x141cdcf18`, fields set at `0x141cdcea3`);
`0x141cdd080` is a cache probe only; `label_141cdce30` calls `[rax+0xb8]` on `*(0x1462bc728)` (`0x141cdce23`,
`0x141cdce2a`, `0x141cdce2d`, `0x141cdce30`; 124 reference sites) — the singleton's only store is `0x141e9790b`
(`0x141e97912 + 0x4424e16`) in `0x141e97670` (1,169 B), BN type `?AVZAWREZ` (six-letter, not in `engine-vtables.tsv`);
slot `0x1452072a8` = `sub_1443d7da0` = pure-virtual `abort()` (beside `0x1443d7d98`), so that path is an error path; the
`0x1462bc6a8`–`0x1462bc828` block is zero (BSS). `0x141ce0f80` is the shader/technique compiler (name lookup `0x141ce0fd7`;
ordering `0x141ce11b2` → `0x141ce4520`; five lists `0x141ce11c4`–`0x141ce1278`; precompiled-binary fallback `0x141ce1552`,
`0x141ce15cb`, stub-source literal at `0x141ce1612`/`0x141ce1628`; stage emitters `0x141ce192e`, `0x141ce1943`,
`0x141ce1958`, `0x141ce196d`; link `0x141ce1af4` → `0x141cea190`). Renderer-core detail of this machinery belongs to
`ANNO1800-16-RENDERER-CORE.md`.

### 6.8 LOD framing — CONFIRMED

The level is the directory; one file per (level, x, y); one cluster grid per file, no mip chain (the `.ctt` `w0 >> k`
rule has no `.tmc` analogue). Coarsening is in world space via `rd3d.data` `LevelSizeX/NodeSizeWS` per level. A mesh page
spans `NodesPerMeshCluster · NodeSizeWS(level)` WS (shipped `rd3d`; `Terrain.cs:172-176` `PageWorld`; CITED
`anno1800/archive/HARDCODE-SWEEP.md:45-46`, `island/ISLAND-PAGES.md:235`). Vertex XZ are absolute island-grid integers,
so the mesh itself needs no page origin (§8.3).

### 6.9 Fields shipped vs read (2026-11-10 audit)

`Meshes/width`/`height`: read by nothing in the render path — 2 per page, 52,678 attributes, redundant with the node
count. `UsedMaterialBits`: unconsumed (§6.6). `GroundObjects`: not read by `MeshPageReader`, read (all five fields) by
`TerrainBuilder.ReadGroundObjects` (`TerrainBuilder.MeshPages.cs:180-244`). Mesh reader reads node count of
`Meshes/map/None` and `Vertices`/`Indices` bytes (`IslandPages.cs:162-185`).

### 6.10 Viewer vs engine (`READER-TMC-MESH.md` §8, `READER-TMC.md` §7–§8)

Agreements: stride 16, `bytes/16` (`Terrain.cs:492-498`, `NuggetVertexCodec.Stride`); index 2 bytes (`Terrain.cs:572-577`);
cluster-local indices rebased by `baseVertex` (`Terrain.cs:541,582`); per-level page sets; page span from `rd3d`.

| # | viewer | engine | evidence |
|---|---|---|---|
| 1 | 44-byte GPU vertex `TerrainVertex {Position; Color; TintUV; Normal}` (`POSITION R32G32B32_FLOAT @0`, `COLOR @12`, `TEXCOORD R32G32_FLOAT @24`, `NORMAL @32`) | file stride 16, uploaded verbatim | `Terrain.cs:20-26`, `Dx12Viewer.cs:2450-2455` vs `141ddf2dd`, `141ddf2fb` |
| 2 | 32-bit indices (`uint[]`) | 16-bit per cluster | `Terrain.cs:33,582` vs `141ddc1a0` |
| 3 | all clusters merged into one buffer | one buffer set per cluster | `Terrain.cs:541-583` vs `LEA RCX,[R14+0x28]` |
| 4 | tangent decoded then dropped | tangent is `COLOR(2)` | `Terrain.cs:1123` vs `terrain.fxh:482-487` |
| 5 | `TintUV` recomputed `Position.XZ / atlasWorld` | packed u (`+0x6`), v (`+0xB`/`+0xF`) | `Terrain.cs:564` |
| 6 | skirt flag inferred from duplicate XZ | sign of `normal.Y` before decode | `Terrain.cs:542-568` vs `terrain.fxh:552-554` |
| 7 | tangent normalised | not normalised (`terrain.fxh:565` normalises only `normalWS`; `:568-572` shortens tangent); packed tangent length 0.994…1.006 | `NuggetVertexCodec.cs:92,108-112` |
| 8 | clusters by literal `"Meshes/map/None"` | all children of `map`, names never compared | `Terrain.cs:476` vs `141e238b0` |
| 9 | `Meshes.width/height` only on the model (`MeshPage.DeclaredWidth/Height`) | never read by any engine reader found | `MeshPage.cs:46-52` |
| 10 | `% 16` failure skips the page with a message | cluster silently left empty | `Terrain.cs:492-496` vs `141ddf2df` |
| 11 | `UsedMaterialBits` unconsumed | read into `+0x40` | §6.6 |

1, 2, 3, 5, 6, 7 are viewer engineering to be labelled as viewer formats; 4, 8, 9, 11 discard engine data or rely on a
detail the engine does not require. The 56-byte prop vertex (`Dx12Viewer.cs:2572-2580`, `POSITION @0`, `NORMAL @12`,
`TEXCOORD @24`, `TANGENT @32`, `BINORMAL @44`, 14 floats of `RdmMesh.RdmVertex`; stride from the `.rdm`, `RdmMesh.cs:13`) is
not a `.tmc` matter. Recommendations: keep `NuggetVertexCodec` as the only vertex interpretation; drop the literal-name
filter; don't use `width/height` load-bearing; compute bounds; keep `UsedMaterialBits` and print a `RenderOmission`; on
`% 16`/`% 2` failure leave that cluster empty and continue.

2026-11-07 reader change (`READER-TMC.md` §7): `src/IslandEditor.Sequence/IslandPages.cs` `MeshPageReader.Measure` counts
cluster **nodes** (`Meshes/map/None`), not the optional `UsedMaterialBits` attribute; vertex guard
`vertexBytes & (NuggetVertexCodec.Stride - 1)` (16, was 2); `MeshBuffers(chunks, vertexBytes, vertexBytes /
NuggetVertexCodec.Stride, …)`; doc comments in `NuggetVertexCodec.cs`, `MeshPage.cs`, `MeshCluster.cs` (offsets
`+0x10/+0x28/+0x40`, sentinel `0xffffffff` not 0), `MeshVertex.cs` (NOT the `.tmc` vertex — 8 × int32, vestigial).
`MeshPage.cs`, `MeshCluster.cs`, `MeshVertex.cs` are dead code (only `IslandProject.MeshPages` holds `MeshPage`).
Verification (`dotnet build … -o …\annore\viewer_tmc`, control tree `annore\tmc_ctrl` byte-identical outside the five
files): vertices 1,085,328 B / 67,833; indices 692,730 B / 346,365; screenshot `non-background` `645,026/921,600 (70.0 %)`
both trees (task expected 902,025; a 22:47 baseline gave 890,915 before other agents' edits to `Dx12Viewer.cs`/
`DebugLog.cs`/`TerrainMaterialColors.cs`), SHA-256 `20704EEF…CFB6EC`, 528,903 B — the render change was outside this
scope. Acceptance for reader changes is the population gates (`anno1800/audit/ALL-ISLAND-TESTS.md`).

---

## 7. `.tmc` direction gating and the `GroundObjects` record

Project `ghproj_tmcdir` (`ghidra.ps1 info`: sha256 `c323fd6b…50da1e7`, imagebase `140000000`, 272,536 functions, coverage
5,446/5,446 corpus functions match, verdict OK). No shipped-data cross-check was done for this section (a v2 tree walker
over `isles_pages` was abandoned) — field facts are from code; field names from the binary's rdata.

### 7.1 The predicate `doc+0x40` — CONFIRMED

`!= 0` = LOAD, `== 0` = STORE (`0x1400997c0`: `1400997dd CMP byte ptr [RCX+0x40],0x0` / `1400997e1 JZ` /
`140099825 MOV EDI,[RAX+0x8]` load vs `14009983a CALL 0x140098e50` store). Four compiled forms: `CMP [reg+0x40],0x0`
(`141e0ed1b`, `141e1fbea`, `141e23949`, `141ddf181`); `CMP [reg+0x40],CL` with `XOR ECX,ECX` (`141ddbea7`+`141ddbeac`);
`CMP [reg+0x40],DIL` with `MOV EDI,R15D` (`141ddecf6`+`141dded05`, `141e14767`); `MOVZX`/`TEST AL,AL`
(`141ddcc01`+`141ddcc05`, a host object, §7.2).

| function | role | predicate | STORE arm | LOAD arm | reachable |
|---|---|---|---|---|---|
| `0x141ddcbe0` | READ entry (creates the doc) | — | — | `141ddcc35 CALL 0x140099120` sets `+0x40 = 1` | LOAD only |
| `0x141ddbe80` | polymorphic | `141ddbeac` / `141ddbeaf JZ 0x141ddc12a` | `141ddc134 CALL 0x140098f20` | `141ddc11f CALL 0x14009c350` | LOAD only (caller `141ddcc4a`) |
| `0x141e14700` | polymorphic | `141e14767` | `141e14a44 CALL 0x141e238b0` | hash `"map"` (`0x70616d`) → `141e149f1` → `141e14a09` | both (callers `141ddc140` LOAD, `141ddd701` STORE) |
| `0x141e238b0` | writer in practice | `141e23949` / `141e2394d JZ 0x141e23c87` | `141e24148 FUN_1400987a0` + `141e24159 CALL 0x141ddecd0` + `141e24161 CALL 0x140098ec0` | `141e23c44` + `141e23c57` (unreachable) | STORE only |
| `0x141e280e0` | polymorphic (`141e280e0..141e28159`) | decompiled | WriteTag(unnamed)+`141ddecd0`+WriteEnd | `141e2810c` | LOAD only (caller `141e14a09`) |
| `0x141ddecd0` | polymorphic, two gates | (1) `141dded05`/`141dded09 JZ 0x141dded22`; (2) `141ddf181`/`141ddf186 JZ 0x141ddf302` | (1) `141ddf174 CALL 0x140098810` Indices; (2) `141ddf340` Vertices | (1) `141dded18 CALL 0x141cf8770`; (2) `141ddf2ce CALL 0x14009c2d0` → `141ddf2eb` → `141ddf2fb` | both |
| `0x141e0ed00` | polymorphic | `141e0ed1b` / `141e0ed1f JZ 0x141e0ee46` | `141e0ee46 CALL 0x141e162e0` | `141e0ed29 LEA RDX,[0x145201db8]` → select → `141e0ee1a CALL 0x141e1fbe0` | both |
| `0x141e162e0` | GroundObjects writer | in loop | WriteTag + per-record WriteEnd | — | STORE only |
| `0x141e1fbe0` | polymorphic | `141e1fbea` / `141e1fbfb JZ 0x141e1fc37` | WriteTag(unnamed) `0x141e1fc37` + `141dea000` | `141e1fbfd CALL 0x140099350` + `141dea000` | both |
| `0x141dea000` | polymorphic per field | `141dea0f3` (RotationsY), `141dea56a` (Coverages) | `FUN_140098810` (`LAB_141dea4f7`) | `FUN_1400b17a0` | both |

Primitives are not polymorphic: `0x140098f20 FileDb_WriteTag` (8-byte TLV `tagid << 32`, advances `doc+0x70`, no `+0x40`),
`0x140098ec0 FileDb_WriteEnd` (zero TLV, decrements `doc+0x78`), `0x14009c350`, `0x1400987a0`, `0x140098810`;
`0x1400b17a0` is read-only (`1400b17a0..1400b1833`). Polymorphic accessors: `0x1400997c0` (`1400997dd`),
`0x14009da60 FileDb_ReadStringField` (`14009da86`), `0x14009dca0 FileDb_ReadString` (`14009dcb5`), `0x140a76b90`
PositionsXZ (`140a76ba9`), `0x140099720` int. `0x141e238b0`'s only other reference `0x159b3d5e4` is in the PE exception
table (dir 3: `e_lfanew = 0xE0`, RVA `0x19A52000`, size `0x3330C0` → `0x159A52000..0x159D850C0`); likewise `0x141e162e0`
(`0x159b3cdb0`) and `0x141ddcbe0` (`0x159b3af44`). `ghidra.ps1 role` is unusable here (WRITER for `0x141ddbe80`,
`0x141e14700`, `0x141e238b0`, `0x141e0ed00`; MIXED `0x141e1fbe0`; READER `0x141dea000`; UNKNOWN `0x141ddecd0`) because
every write arm names the pure write primitives.

```
LOAD  0x141ddcbe0 -> 0x1400982f0 (new doc) -> 0x140099120 (ParseFooter, +0x40=1) -> 0x141ddbe80 -> 0x141e14700
      -> 0x141e280e0 xN -> 0x141ddecd0 -> 0x141e0ed00 -> 0x141e1fbe0 -> 0x141dea000
STORE 0x141ddcf40 (inlined ctor, +0x40=0 at 141ddd525) -> 0x141e14700 -> 0x141e238b0 -> 0x141ddecd0 -> 0x141e0ed00
      -> 0x141e162e0 -> 0x141e1fbe0 -> 0x141dea000
```

### 7.2 Who sets `doc+0x40` — CONFIRMED

`0x141ddcbe0`: `141ddcbf6 CMP qword ptr [RDX+0x38],0x0` / `141ddcc01` / `141ddcc05` / `141ddcc07 JZ 0x141ddcce7` test the host;
`141ddcc23 CALL 0x1400982f0`; `141ddcc29`/`141ddcc2d` blob; `141ddcc35 CALL 0x140099120`; `141ddcc4a CALL 0x141ddbe80`.
The ctor `0x1400982f0` (`1400982f0..140098390`, 0xd8 bytes via `FUN_1443d5968(0xd8)` in `0x14009d090`) never writes `+0x40`.

| instruction | function | value | direction |
|---|---|---|---|
| `1400991f2 MOV byte ptr [RBX+0x40],0x1` | `FileDb_ParseFooter` `0x140099120` | 1 | LOAD (sentinel `0xFFFFFFFE` path) |
| `140099314 MOV byte ptr [RBX+0x40],0x1` | same | 1 | LOAD (other footer path) |
| `1400984ac MOV byte ptr [RBX+0x40],0x1` | `FUN_1400983e0` copy-ctor | 1 | LOAD |
| `14009d2e7 MOV byte ptr [RDI+0x40],CL` (`14009d2e0`) | `FUN_14009d090` | 0 | STORE (`+0x42 = 0x101`; queue `+0xa0` "Data Dependent Jobs" / `+0xb0` "Data Independent Jobs") |
| `1400e0e76 MOV byte ptr [RBX+0x40],0x1` | `boot_load_filedb_and_config` `0x1400e0db0` | 1 | LOAD |
| `141ddd43c MOV dword ptr [RBP+0x50],0x1` | `FUN_141ddcf40` | 1 | transient |
| `141ddd525 MOV byte ptr [RBP+0x50],0x0` | `FUN_141ddcf40` | 0 | STORE |
| `141ddd529 MOV byte ptr [RBP+0x52],0x1` | `FUN_141ddcf40` | `+0x42 = 1` | — |

`0x141ddcf40`'s doc base is `RBP+0x10` (`141ddd395 LEA RAX,[0x145050f58]`, `141ddd39c MOV [RBP+0x10],RAX`,
`141ddd787 CALL 0x14009c9a0`); its test `141ddd706 CMP byte ptr [RBP+0x50],0x0`. Rule: classify a call by the
document's construction. FileDB module scanned `0x140080000..0x1400b0000`.

### 7.3 `GroundObjects` record (0x70 bytes) — CONFIRMED

`0x141e0ed00` read: `141e0ed35` name, `141e0ed43 CALL 0x1400b1f40` (name→id), `141e0ed63 CALL 0x14009c350`,
`141e0ed7b` count `[*(rcx+0x90)-0x10+0x28]` (from the chunk header, not the record), `141e0ee1a`, stride `141e0ee1f ADD RBX,0x70`;
vector helpers `0x141e117d0`, `0x141e22cb0`, `0x141e24f50`. Byte accounting `0x141ddc1a0`:
`(*(cluster+0x58) - *(cluster+0x48)) / 0x70 * 0x70`.

| off | size | type | field | proof |
|---|---|---|---|---|
| `+0x00` | 4 | int32 (default `0xffffffff`) | `ID` | `FUN_1400997c0(doc, &DAT_14506f2d8 ("ID"), rec, 0xffffffff)` |
| `+0x08` | `0x20` | `std::string` | `FileName` | `FileDb_ReadStringField(doc,"FileName",rec+0x08)` |
| `+0x28` | `0x18` | `vector<vec2f>` | `PositionsXZ` | `FUN_140a76b90(doc,"PositionsXZ",rec+0x28)` (`renderer.c:315008`); resize `>>3`, rejects `& 7` |
| `+0x40` | `0x18` | `vector<uint8>` | `RotationsY` | `sub_1400b17a0(doc,"RotationsY",rec+0x40)` |
| `+0x58` | `0x18` | `vector<uint8>` | `Coverages` | `sub_1400b17a0(doc,"Coverages",rec+0x58)` |

Consumer `0x141ddf610` (`141ddf610..141ddfdcd`, only caller `0x141da6d90` at `141da6f17`): `141ddf850`/`141ddf855`/`141ddf85b`
x,z float32; `141ddf861`/`141ddf866` rotation byte; `141ddf870`/`141ddf875` coverage byte. Steps: model
`141ddf7e9 LEA RDX,[R15+0x8]` → `141ddf7f7 CALL 0x141e91ed0(DAT_1462bc738, name)`; count `min(PositionsXZ/8, RotationsY,
Coverages)` (`141ddf811`/`141ddf816`/`141ddf820`/`141ddf82a`, clamp `141ddf833`–`141ddf83d`); placement `141ddf883..141ddf8ac`
`X = x·m[+0x44] + z·m[+0x48] + m[+0x4c]`, `Z = x·m[+0x50] + z·m[+0x54] + m[+0x58]` (matrix at `lVar4+0x40`); culling masks
`+0x158`/`+0x178`/`+0x198` of `*(DAT_1462bc740+8)+0x88`, index `z·width + (X>>5)`, bit `X & 0x1f`; yaw
`141ddf7bf MOVSS XMM12,[0x14550de68]` 255.0f, `141ddf7c8 MOVSS XMM15,[0x14550dc44]` 6.2831855f, `141ddfa00`, `141ddfa03 DIVSS`,
`141ddfa08 MULSS`, `141ddfa0d MULSS [0x14550d700]` 0.5 (half angle), `141ddfa18 CALL 0x144999cf0` cos, `141ddfa2f CALL
0x14499aa00` sin → **yaw = byte/255 · 2π**; coverage `141ddfadd DIVSS` → `byte/255`, stored `{handle, float}` 0x10 stride
(`141ddfcf1`, `141ddfcf6`), also into `FUN_141e0ee70`; transform `141ddfb44 MOVUPS [R13+0x40]`, `141ddfb5f MOVUPS [R13+0x60]`,
random value folded into flags `+0x80`. `ID` consumer NOT FOUND. Yaw divisor vs the preview's /256: §C row 10.

### 7.4 GroundObjects — data and the viewer path

```xml
<GroundObjects>
  <None><ID>33</ID>
    <FileName>data\graphics\props\terrain_props\vegetation\grass\grass_moderate_01.prp</FileName>
    <PositionsXZ>43 14 …</PositionsXZ><RotationsY>106 …</RotationsY><Coverages>39 …</Coverages></None>
</GroundObjects>
```

Zero, one or several batches per cluster; long arrays are stored as **repeated attributes** that must be concatenated.
`ID` = the material-set `<ID>` (on `terra_01.xml` grass ids `32,33,34,35,36,37,38,39,41`; 33 = `grass_moderate_01.prp`);
`FileName` UTF-16LE = the material's `ObjectFileName`. Worked example (`meshes/2/0x0.xml`): one instance at (43, 14),
`RotationsY` 106, `Coverages` 39 (39/255 = 0.153). Population: 280,881 records. `moderate_3rdparty06_01`: **502**
instances over 4 `.prp` (`grass_moderate_01/02/04`, `grass_reed_moderate_01`); the viewer reports the same 502 from `.rda`.
Viewer: `src/IslandEditor.Viewer/Terrain/Terrain.cs` (`ConcatAttributes`) and `App/Program.cs` (`AddGroundObjects`) emit
`IslandPropInstance` with `Scale = (1,1,1)`, `AdaptTerrainHeight = true`, layer `ObjectLayers.Grass` (or `Effects`),
transform `R_yaw · T(x, 0, z)` (decompiled `ObjectSceneBuilder.Build`, preview `PreviewSceneReader.GroundObjectYawRadians`
= `PI * -2 * (clamp(v,0,255) / 256)`, −2.601 rad for 106). LOD: the preview keeps the finest LOD with `GroundObjects`
(`list.Min()`); the viewer reads its finest drawn page. Height snap: shipped `AdjustToTerrainHeight`
(`functions_terrain.fxh:295-303`); `PropModels.AdaptInstancesToTerrainHeight` instance lift is a `RenderOmission`
deviation. Not applied: `Coverage` (grass shader, `ANNO1800-11-VEGETATION.md`), `ID`. Verified against
`IslandEditor.Formats/IslandEditor.Formats.Readers/MeshPageReader.cs` and `reference/decoded/native-islands/…` (lookup only).

---

## 8. Vertex transform: `.tmc` uint16 → world — CONFIRMED (shipped shader)

`include/terrain.fxh:540-547`: `positionOS = UNPACK_POSITION(input.PositionOS.xyz); nonMirroredPosWS =
IslandPositionToWS(positionOS); positionWS = IslandPositionToWS(mirroredPosOS);`.

1. uint16 → island: `functions_terrain_internal.fxh:8`; x,z `· cTrnUnitScale` (`0 .. 65535 * 0.03125 = 2048` range),
   y `/256 − 128` (`-128 .. +127.996`). `cTrnUnitScale` (`constants_terrain.fxh`, "nuggets → world") = `island+0xb0`.
2. island → world: `functions_terrain.fxh:605` `IslandPositionToWS`: `x = dot(p.xz, cTrnIslandMatrix0.xy) + .z`,
   `z = dot(p.xz, cTrnIslandMatrix1.xy) + .z`, y pass-through (`(rotA, rotB, transX)`, `(rotC, rotD, transZ)`). Runtime
   values OPEN (CPU producer not traced; per-island placement).
3. mirroring `ApplyIslandMirroring` (`terrain.fxh:160`) with `cTrnIslandSize`, `cTrnUnitScale`, `cTrnChunkOffsetFlip`
   (`xy` chunk offset, `zw` flip −1).
4. stored Y discarded: `terrain.fxh:735-755` `PositionWS.y = SampleTerrainHeightMap(nonMirrored) +
   UnpackTerrainNodeHeightMap(cNodeHeightMap…)`; skirt `if (o.NormalWS.w > 0.0) y -= max((float)(GetChunkLevelSizeFactor()
   >> 6), 0.25)` (`:751`); `GetChunkLevelSizeFactor() = 1 << GetChunkLevel()`, `GetChunkLevel() = cTrnChunkLevelParams & 0xf`
   (`terrain.fxh:144`). (§11.)
5. `PositionPS = MUL(float4(PositionWS,1), cMtxViewProj)`.

### 8.3 Data check

`moderate_3rdparty06_01/meshes/2/0x0.tmc`: 852 filled `<Vertices>` / 30,554 vertices; X 0/1792/**4096**, Z 0/2136/4096,
Y 30679/32052/37833 (−8.2 … +19.8 WS), U 0/36863/65535. So XZ are island-grid integers (×0.03125 → 0..128 WS) — format
must be `R16_UINT`-like, not UNORM; node-relative encoding `nodeOrigin + (u/65535)·nodeSize` refuted; no per-node origin;
seams cannot disagree. Raw 32768 = world 0. Viewer consequences: 44-byte vertex is wrong in kind; per-vertex Y
unnecessary; `TintUV` should come from packed u/v; skirt = `NormalWS.w`.

---

## 9. The terrain node tree (`0x141de0c00`, `0x141de37e0`, `0x141dde390`)

Project `ghproj_nt` (copy of `ghproj_anim`, 272,536 functions). Data check originally on
`%TEMP%\opencode\isles_decoded\benchmark_island\rd3d.xml` (1 of 301), then population (§9.4).

### 9.1 Direction — CONFIRMED

Predicate `doc+0x40` in the int accessor `0x1400997c0` (`1400997dd CMP`, `1400997e1 JZ 0x14009982c`, `140099825 MOV
EDI,[RAX+0x8]`, `140099828 MOV [RSI],EDI` LOAD; `14009982c CMP R9D,[R8]`, `14009983a CALL 0x140098e50` STORE). Same
family: `0x140099860` int16, `0x140099a40` bool, `0x140099720` int32, `0x1402b66a0` bit array.

| function | verdict | predicate | write arm | read arm |
|---|---|---|---|---|
| `0x141dd6890` `CTerrainIsland::SerializeBinary` | direction-polymorphic (14 tests, first `141dd6bb9 CMP byte ptr [RSI+0x40],0x0`) | `141dd7085` / `141dd7089 JZ 0x141dd70bf` | `141dd70bf CALL 0x140098f20`, `141dd70d2 CALL 0x140098ec0`, `141dd6f30 CALL 0x1400987a0` + `141dd6f6b CALL 0x140099560`, `141dd717f CALL 0x140098810` | `141dd708b CALL 0x140099350`, `141dd713d CALL 0x140245120` ("Tints"), `141dd737d` builds the node tree |
| `0x141de0c00` level record | direction-polymorphic | `141de0ed6` / `JZ 0x141de13f9`, `141de1432 JNZ 0x141de17af`, `141de17ec JZ 0x141de1922` | `141de13b1 CALL 0x1400987a0`, `141de13f1 CALL 0x140099560`; array ← node (`renderer.c:309679-309700`) | `141de17bd CALL 0x141e0f080` ("MinYArray"), `141de17e3 CALL 0x1402b66a0` ("HasMeshArray"); node ← array (`renderer.c:309618-309640`) |
| `0x141dde390` per-node record | polymorphic, delegated | accessors + `141ddeb6d / 141ddebae / 141ddec0b CMP byte ptr [R13+0x40],0x0 / JZ 0x141ddeca8` | accessors' store arms | `141ddeb78 AND [R14+0x2c],0xf8000000` … `141ddebaa OR [R14+0x2c],ECX` |

`role` returns WRITER for `0x141dd6890` only from its symbol name — not evidence. The setter of `doc+0x40` (UNKNOWN in
the node-tree note) is now known: §7.2.

### 9.2 Objects — CONFIRMED

```
CTerrainIsland (+0xa4 settings, +0x44 island→world matrix, +0xb0 UnitScale)
 └─ node tree at +0xf8: +0x00 island*, +0x08 int32 NodeSizeWS(L0), +0x10/+0x18 vector<level> (stride 0x28)
      └─ level (0x28): +0x00/+0x08/+0x10 vector<node> (stride 0x30), +0x18 LevelSizeX, +0x1c LevelSizeZ, +0x20 NodeSizeWS
```

`0x141dd6890` parse arm (`renderer.c:302541-302546`): `*(param_1 + 0xf8) = param_1; FUN_141de1aa0(param_1 + 0xf8,
GridWidth, GridHeight, NodeSize, UnitScale); FUN_141de37e0(param_1 + 0xf8, param_2)`. Picker reads `141dd9c68 MOV
R11,[RCX+0x108]`, `141dd9c72 MOV RDX,[RCX+0x110]`; `141dd7fd0` reads `[+0x100]`. `tree+0x08`: `141de3807 LEA R8,[RCX+0x8]`,
`141de380e LEA RDX,[0x145201e60]`, `141de3818 CALL 0x1400997c0`. Level stride: `141dd9c79 MOV RAX,0x6666666666666667` /
`141dd9c89 IMUL RDX`; builder `0x141de1aa0` `141de1c15`/`141de1c18`/`141de1c20`. Node stride: `141dd9cdd LEA
RBX,[RAX+RAX*0x2]` / `141dd9ce1 SHL RBX,0x4` / `141dd9ce5 ADD RBX,[R11+RCX*0x8]`. `NodeSizeWS(L0) = (int)((float)NodeSize *
UnitScale)` (`141de1ae4 CVTSI2SS`, `141de1ae9 MULSS [RSP+0xb0]`, `141de1af2 CVTTSS2SI`), doubled per level
(`renderer.c:309879`). Data (`benchmark_island`): `GridWidth 10240`, `GridHeight 10240`, `NodeSize 32`, `UnitScale 0.03125`,
`NodeSizeWS 1`, `NodesPerMeshCluster 32`, `PageSize 512`; levels 320/160/80/40 with NodeSizeWS 1/2/4/8.

Node (0x30):

| off | type | meaning | evidence |
|---:|---|---|---|
| `+0x00` | 16 B | UNKNOWN, zeroed only (`141de1ca1..141de1cb4`) | 12 functions read in full (`141dd9c60`, `141dd9e30`, `141ddda30`, `141dde390`, `141de0c00`, `141de1aa0`, `141de21d0`, `141de37e0`, `141de4da0`, `141de5840`, `141efed20`, `141dd7fd0`) — none indexes it |
| `+0x10` | `CTerrainIsland*` | owner | written `renderer.c:309860`, `renderer.c:311199`; `141efee10 MOV R11,[RBX+0x10]` → `141efee3f MOV EAX,[R11+0xac]` |
| `+0x18` | cluster record* (0x60) | written `0x141ddda30` (`renderer.c:307208`) | `141dd9cef`; `0x141de21d0`/`0x141de5840` gate on it |
| `+0x20` | resource* (int at `+0x2c` pool id `renderer.c:312262`, byte `+0x48`) | `0x141dd9e30` | `141dd9de8` / `141dd9df1 CALL 0x141ddfdd0` |
| `+0x28` | int16 `MinY` (WS) | `141dd9df6 CVTTSS2SI EAX,[RBP]` / `141dd9dfb MOV [RBX+0x28],AX`; record default `0xfffffc19` (−999) | bounds only |
| `+0x2a` | int16 `MaxY` (WS) | `141dd9e04 CALL 0x14499c1dc` (**`ceilf`**) / `141dd9e12` | bounds only |
| `+0x2c` | packed u32 | `x` 0..10, `z` 11..21, `level` 22..25, `HasMesh` 26, 27..31 preserved | `141de1cfa AND R9D,0x7ff`, `141dd9d3a SHL EAX,0x1a` / `141dd9d45 XOR`, `141ddebaa`; read `141dde3ba`…`141dde3e8` (`141dde3c1`, `141dde3cd`, `141dde3d0`, `141dde3db`, `141dde3de`, `141dde3e4`), `141efee38`…`141efee7c`, `141de5a2c` |

Empty key `x = z = 0x7ff`, level 0, HasMesh 0 (`141de1cbc AND EAX,0xc03fffff` / `141de1cc1 OR EAX,0x3fffff`). Index
`node = level.begin + (LevelSizeX * z + x) * 0x30` (`141dd9cad`, `141dd9cb2`, `141dd9cc2`, `141dd9cd2`, `141dd9cd5`,
`141dd9cd8`; `renderer.c:309618`), x fast axis.

### 9.3 Level document — CONFIRMED

```
Terrain/Levels/<unnamed>
  Nodes / <unnamed> { x, z, l (int32, written when non-zero), MinY, MaxY (int16, always, default -999),
                      HasMesh (when true), IndexCount, VertexCount (only when HasMesh) }
  LevelSizeX -> +0x18, LevelSizeZ -> +0x1c, NodeSizeWS -> +0x20
  MinYArray, MaxYArray {int32 width; int32 height; uint16 map[w*h]}, HasMeshArray (bit grid)
```

Write arm `141de1981 LEA R8,[R14+0x18]` / `141de1988 LEA RDX,[0x145201df0]` / `141de1992 CALL 0x140099720` (…`141de19be`).
Literals: `"LevelSizeX"` `0x145201df0`, `"LevelSizeZ"` `0x145201e70`, `"NodeSizeWS"` `0x145201e60`, `"MinYArray"`
`0x145201e20`, `"MaxYArray"` `0x145201e10`, `"HasMeshArray"` `0x145201e00`, `"MinY"` `0x145201db0`, `"MaxY"` `0x145201da8`,
`"HasMesh"` `0x145201da0`, `"IndexCount"` `0x145201d90`, `"VertexCount"` `0x145201de0`, `"Nodes"` `0x1450cc440`, `"Levels"`
`0x1451f6bb4`, `"width"` `0x14509636c`, `"height"` `0x14512aaac`, `"map"` `0x145202ba4`, `"x"` `0x1450509b8` (`78 00`;
neighbour `0x1450509bc` = `"y"`; copied at `renderer.c:307420-307430`, `141ddeb00`/`141ddeb16`), `"z"` `0x145050a00`
(`7a 00`), `"l"` `0x145201d34` (`6c 00`). Record element unnamed (`141e1fc6e LEA RDX,[0x14504cb43]`). `Nodes` opened only
when a 7-byte tag (`0x145050318` = `"Version"`, INFERRED selector) gives no non-zero 4-byte value
(`renderer.c:309458-309469`, resize `FUN_141e05910`, per node `FUN_141e1fc60`). Arrays: `141e136ba`/`141e136c4` width,
`141e136d7`/`141e136e1` height, `141e136f7`/`141e13701 CALL 0x140960fb0` map; element 2 bytes (`renderer.c:309640` /
`309690`). Bit grid `{width@+0x08, height@+0x0C, wordsPerRow@+0x10, bits@+0x18}` (`141f7a9b4`, `141f7a9bb`,
`141f7a9be..141f7a9d3` ceil(w/32), `141f7a9d6`), created `141f7a980(obj, LevelSizeX, LevelSizeZ, 1)`
(`renderer.c:309655`); bit `(x>>5) + z*wordsPerRow`, mask `1 << (x&31)` (`141de1763`, `141de1766`, `141de176b`, `141de176e`,
`141de1778`, `141de1780`). Chain: `0x141e1fce0` (per level, `141e1fd0c`) → `0x141de0c00` → `0x141e1fc60` → `0x141dde390`
(`141e1fc8c` write, `141e1fcc2` read); record fields target the same node (`141ddeb2e`, `141ddeaf5`, `141ddeb44`).
`IndexCount`/`VertexCount` (`141ddebdc`, `141ddebf2`) gated `141ddebb9 TEST [R14+0x2c],0x4000000` / `141ddebc1 JNZ
0x141ddec0b`; two more elements at `141ddec56 LEA RDX,[0x1451eca04]`, `141ddec7c LEA RDX,[0x1451eca44]` (names OPEN).
Default `141ddeb25 MOV R12D,0xfffffc19` into `0x140099860`.

### 9.4 The arrays in shipped data — CONFIRMED (population + live)

`MinYArray`/`MaxYArray`/`HasMeshArray` ship on **300 of 301** islands; only `benchmark_island` (the fixture) lacks them
(`Nodes` records with `<MinY>0000</MinY><MaxY>0000</MaxY>`, no `HasMesh`). Live: 59 loaded islands, **2,604,348 nodes**
via `ReadProcessMemory`, **100.0000 % equal** to the file arrays. Rule **`MinY = trunc(min)`, `MaxY = ceilf(max)`**
(`0x14499c1dc` = `ceilf`); also matched the CoarseHeightMap on 372,736 nodes of 5 islands (AGENTS.md method 9). The read
arm returns untouched when a tag is absent (`141e0f080`). See §C row 11.

### 9.5 Node → world, bounds-only heights — CONFIRMED

Culler `0x141efed20` (tail jump `141c62bb3 JNZ 0x141efed20` from `0x141c62b50`): `141efee38`, `141efee3f`, `141efee65`,
`141efee6d`, `141efee70`, `141efee73`, `141efee7c`, `141efee77`, `141efee83 MULSS [R11+0xb0]`, `141efee8c`, `141efee94 SHL
EDX,CL`, `141efee96`, `141efee99`, `141efeea2`, `141efeeaa`, `141efeeb5 ADDSS +0.5` (`[0x14550d700]`, `0000003f`),
`141efeee2`, `141efeef6`, `141efef25 ADDSS [R11+0x4c]`, `141efef02 ADDSS [R11+0x58]` (`141efeee2..efef2b`):
`cell = (int)((float)NodeSize·UnitScale) << level`; `x0 = nodeX·cell`, `x1 = x0 + cell`; `Wx = p.x·[0x44] + p.z·[0x48] +
[0x4c]`, `Wz = p.x·[0x50] + p.z·[0x54] + [0x58]`. `0x141de5840` computes the uninflated box `(NodeSize << level)·UnitScale`
(`141de5a35`, `141de5a3e`, `141de5a40`, `141de5a5c`, `141de5a65`, `141de5a83`) into `param_1+0x1f8/+0x1fc/+0x200/+0x204`,
cell `+0x220`, AABB `+0x208..+0x21c` (`renderer.c:312302-312313`); equality of the two spellings INFERRED (holds for
`UnitScale = 2^-5`). Entry list at `DAT_1462bc758+0xa8` carries the node key at member `+0x2c`.

`MinY`/`MaxY` consumers — all bounds: `0x141efed20` (`141efef31 CVTTSS2SI EAX,XMM9`), `0x141de21d0` (8 box corners),
`0x141de5840` (AABB `+0x208`/`+0x214`), `0x141dd7fd0` (pick slab). The picker's vertex decode is the CPU twin of
`UNPACK_POSITION`: `141dd83fd MOVSS XMM15,[0x14550d480]` (1/256), `141dd83ec MOVSS XMM1,[0x14550de08]` (128.0),
`141dd842a`/`141dd8433`/`141dd8440` `MOVZX` x/y/z, `141dd8410 MOVSS XMM0,[R15+0xb0]`, `141dd84ec MULSS`, `141dd84f5 MULSS`,
`141dd84ff SUBSS`, `141dd84fa MULSS XMM9,XMM0` (stride 16 via `[RSI + RCX*0x8]`). `IslandPositionToWS` CPU twin
`0x141dccb50` (`renderer.c:295625-295626`; inverse `island+0x5c..0x70`, `renderer.c:295601-295604`).

### 9.6 `cbTerrainRenderParams` (b0, space3) — CONFIRMED

`FUN_141de41e0` binds `"cbTerrainRenderParams"` (`0x145201ec8`, xref `141de438e`) → `pass+0x18` and `"cbTerrainNode"`
(`0x145201a10`, xref `141de4a91`) → `pass+0x88`. Fill `FUN_141de4da0`: `141de4f2e`, `141de4f3e`, `141de4f5f`, `141de4f65`,
`141de4f6b`, `141de4f96`, `141de4f9a`, `141de4fdc`, `141de4fe0`, `141de4fe7`, `141de4ff5`, `141de5001`, `141de5005`,
`141de500d`, `141de500f`, `141de501d`, `141de503b`, `141de506b`, `141de5080`; upload `141de50b9`, `141de50bd MOV R8D,0x50`,
`141de50c6 CALL [RAX+0x48]` (SetData), `141de50d0`, `141de50d8 CALL [RAX+0x38]` (Map), `141de50e8` copy.

| constant | CB off | source |
|---|---:|---|
| `cTrnRenderParams` | 0 | `DAT_1462bc670+0x38..0x44` |
| `cTrnUnitScale` | 16 | `island+0xb0` |
| `cTrnIslandMatrix0` | 32 | `island+0x44/0x48/0x4c` |
| `cTrnIslandMatrix1` | 48 | `island+0x50/0x54/0x58` |
| `cTrnIslandSize` | 64 | `(int)(GridWidth·UnitScale)`, `(int)(GridHeight·UnitScale)` |
| `cTrnHeightPageUVFactor` / `Offset` | 72 / 76 | `island+0x51c`, `+0x528` ratios |

`cTrnUnitScale` is per island, not per node/level. Second copy in `0x141de5840` (`renderer.c:312322-312345`: `+0xc0`,
`+0xc8/+0xcc/+0xd0`, `+0xd8/+0xdc/+0xe0`, `+0xb0/+0xb4`). b1 → §10.

---

## 10. `cbTerrainNode` (b1, space 3) — producer `FUN_141de4da0` — CONFIRMED

Project `ghproj_anim` (sha256 `c323fd6b…`, 272,536 functions). Layout from `shaders-src/data/shaders/include/
constants_terrain.fxh:41-49`: `cTrnChunkOffsetFlip` +0x00 (16), `cTrnNormalPageParams` +0x10 (12), `cTrnChunkLevelParams`
+0x1c (4), `cTrnTintPageParams` +0x20 (16), `cTrnFading` +0x30 (8), `cTrnBakedTexArrayIndex` +0x38 (4) = **60 = `0x3c`**, the
upload size — independent confirmation. Textures `constants_terrain.fxh:53-56`.

Walker `FUN_141de4c10` (394 B): red-black tree at `DAT_1462bc670 + viewIdx*0x10` (`141de4c3d SHL RBX,0x4`, `141de4c41 ADD
RBX,[0x1462bc670]`), gate `+0x120` (`141de4c48`), root `+0x118`; per tree node with chunks (`+0x28 != +0x30`)
`141de4d2b CALL FUN_141de4da0(pass, island, &chunks, viewIdx (0..4), passId)`. Per chunk: `RBX` = chunk, `RBP` = node record,
`RSI` = `*(node+0x20)` page set; staging `141de5374 LEA RBP,[RDI+0xd0]`; constants `141de51c6 MOVSS XMM6,[0x14550d868]` 1.0f,
`141de51d0 MOVSS XMM7,[0x14550e1b0]` −1.0f, `141de4ef6 XORPS XMM8,XMM8`. Upload: `141de55b9 MOV RBX,[RDI+0x88]`,
`141de55c0 TEST byte ptr [RBX+0xe9],0x1` (re-upload bit), `141de55e7` → `141daf4f0` lazy init, `141de55ef MOV R8D,0x3c`,
`141de55f5`, `141de55fb CALL [RAX+0x48]` SetData, `141de5609`, `141de5611 CALL [RAX+0x38]` Map, `141de561c … 141de5676` copy,
`141de567d CALL [RAX+0x40]` Unmap, `141de5686 CALL [RAX+0x50]` submit. Binding: `141de4a91 LEA RDX,[0x145201a10]` (string
`63 62 54 65 72 72 61 69 6e 4e 6f 64 65 00`), `141de4a9c CALL 0x14004f950`, **store `141de4b5f MOV [R12+0x88],RSI`**;
neighbours `"cNodeNormalMap"` `pass+0xb0`, `"cNodeTintMap"` `+0xb8`, `"cNodeHeightMap"` `+0xc0`, `"cNodeGranularityMap"`
`+0xc8` (`141de4a80`).

| member | src | instruction |
|---|---|---|
| `cTrnChunkOffsetFlip.x/.y` | `(float)(int8)chunk+0x08` / `+0x09` (ox, oz) | `141de52fb MOVSX R9,[RBX+8]`, `141de5300 MOVSX R10,[RBX+9]`, `141de537b CVTDQ2PS`, `141de53b8 MOVUPS [RBP],XMM1` (shuffles `141de5389`, `141de53a1`, `141de53a9`, `141de53b4`) |
| `.z/.w` | `chunk+0x0a` bit 0 / bit 1 ? −1 : 1 | `141de5363`, `141de5367`, `141de536c`; `141de5357`, `141de535b`, `141de5360` |
| `cTrnNormalPageParams.x/.y` | `(float)chunk+0x60` / `+0x64` | `141de5531`, `141de5540`, `141de5536`, `141de5549`, `141de5559 MOVSD [RDI+0xe0]` |
| `.z` | raw `chunk+0x5c` | `141de553b`, `141de5561 MOV [RDI+0xe8]` |
| `cTrnChunkLevelParams` | `((node+0x2c >> 22) & 0xf) \| ((island+0xe4 != 0) << 4)` | `141de5339`, `141de5344`, `141de5347`, `141de533c`, `141de534a`, `141de5350`, `141de5352`, `141de5355`, `141de537e MOV [RDI+0xec]` |
| `cTrnTintPageParams.x/.y/.z` | `(float)chunk+0x8c`, `(float)+0x90`, raw `+0x88` | `141de540e`, `141de5416`, `141de5419`, `141de5421`, `141de5429`, `141de542c`, `141de5434`, `141de543a` |
| `.w` | 1.0 if `chunk+0xa0` tint map `vtable[0x10]()` ≠ 0 | `141de5440`, `141de544c`, `141de544f`, `141de5456/141de5459`, `141de5463/141de5467` |
| `cTrnFading.x` | `t = pageset[0x80 + 4*(3*ox+oz)]`, `1 − t` if `pageset[0x98 + …] == 0` | `141de5305`, `141de5309`, `141de530c`, `141de532a`, `141de532f`, `141de5390 MOVSS [RDI+0x100]` |
| `cTrnFading.y` | `(float)pageset[0x98 + (3*ox+oz)]` | `141de5321`, `141de539c`, `141de53ad`, `141de53bc` |
| `cTrnBakedTexArrayIndex` | raw `pageset+0x2c` | `141de53c4`, `141de53c7 MOV [RDI+0x108]` |

Skips: `passId ∈ {3,4}` skips the tint block (`141de53d4`, `141de53d7`, `141de53da JBE 0x141de5480`); `island+0xd4 < 2`
zeroes `+0x20..+0x2f` (`141de53f2`, `141de5402 JBE 0x141de5471`, `141de5471/141de5479`); `viewIdx == 5` with
`chunk+0x0c & mask` (`0x10/0x20/0x40/0x2000` by quality) skips the chunk (`141de5269`, `141de526d`, `141de5270`).

Quadrants: chunk builder `FUN_141de1e90` (821 B), called once per map from `FUN_141da57b0 @141da590c` (`141da5905`,
`141da5901`, `141da58fd`, `141da58f9`); loop `ox, oz ∈ {-1,0,+1}` (`141de1f70 MOV BL,0xff`, `141de1f72`,
`141de1f7f..141de1fb1`, `141de1fa8 AND EAX,[R13+0xf0]` — `island+0xf0` low nibble bit 0 `ox=+1`, bit 1 `ox=−1`, bit 2
`oz=+1`, bit 3 `oz=−1`; `141de1fb1 JNZ 0x141de210b`; `141de2100 CALL FUN_141de21d0(ox, oz, ox!=0, oz!=0)`); non-mirrored
`141de2195`, `141de219a`, `141de219f`, `141de21a4`, `141de21a9`. Patch AABB test `141de1f65 MULSS XMM10,[R13+0xb0]` only.
Chunk ctor `FUN_141de21d0` (5,633 B), **0xB8-byte chunks** (pool `141de221e`/`141de3056`/`141de3295`; `ADD RDI,0xB8` at
`141de30da`, `141de331a`): `+0x00` node (`141de3390`), `+0x08` ox (`141de3398`), `+0x09` oz (`141de33a2`), `+0x0a` flip
bits (`141de33a5`, `141de33be`), `+0x0c` dword bitmask (`141de33c5`), `+0x10..+0x28` 9 floats (`141de33cb`, `141de33d0`,
`141de33da`, `141de33e0`, `141de33e5`), `+0x30` parent (`141de33fd`), `+0x38..0x50` 4 children, `+0x58` child count,
`+0x5c`/`+0x60..0x67`/`+0x88`/`+0x8c..0x93` zeroed (`141de337f`, `141de335f`, `141de3382`, `141de3367`), `+0x70` normal map,
`+0x78` height map, `+0x80` granularity map, `+0xa0` tint map. LOD test `141de2dfc`, `141de2e36` (`node+0x2c >> 22 & 0xf`
vs `island+0xd8`). Node record built by `FUN_141de1aa0` (`141de1d32 MOV [RDX+0x10],RAX`, `141de1d53 MOV [RDX+0x2c],EAX`).
Pass object: `+0x18` b0, `+0x20/+0x28` subsurface/vegetate textures, `+0x30..0x7f` b0, `+0x88` b1 obj,
`+0x90…+0xc8` textures, `+0xd0..0x10b` b1. Page set: `+0x08/+0x10` textures, `+0x2c` baked index, `+0x80` fade table,
`+0x98` fade type. `ApplyIslandMirroring` (`terrain.fxh:158-180`) does `posOS.xz += patchOffset.xy · realIslandSize.xy`,
`realIslandSize = cTrnIslandSize − cTrnUnitScale` — whole-island multiples (§C row 12). DATA refs `0x159b3b1a8`,
`0x159b3b0e8`, `0x159b3b0ac` are `.pdata` (RVA `0x19a52000`, size `0x3330c0`), not vtables. The earlier b1 search missed it
because it keyed on `0x50` (`141de55ef` vs `141de50bd`) and on `0x3f800000`/`0xbf800000` immediates.

INFERRED: `+0x80`/`+0x98` are `float a[3][3]` at `+0x70` / `byte b[3][3]` at `+0x94` indexed `3*ox+oz` (−4…+4);
`chunk+0x5c`/`+0x88` are floats. OPEN: producer of `chunk+0x5c/+0x60/+0x64/+0x88/+0x8c/+0x90` — 9,398 functions in
`0x141d00000`–`0x142100000` scanned (26 hits for `{+0x88,+0x8c,+0x90}`, none terrain; others in `141de8af0`, `141de6020`,
`141ca29a0`, `141cd2240` unrelated; corpus 53 → 49 hits, all other types); likely written through `&chunk->pageParams`.
Page streaming that fills them: `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`.

---

## 11. Skirts (LOD crack fill)

Project `ghproj_bake` (`-noanalysis -readOnly`). Data: `moderate_3rdparty06_01` (`SequenceCore --extract "<game>"
"…/moderate_3rdparty06_01.a7m|rd3d.data" <out>`; 8 mesh pages, 1,148 chunks, 67,833 vertices; `UnitScale = 0.03125`,
`NodeSize = 32`, `NodesPerMeshCluster = 32`, `GridWidth/Height = 4096`, `MinMeshLevel = 2`, `NodeSizeWS = 1,2,…,128` for
levels 0..7). Measured with `--doc-attrs` / `--doc-save-all`, node = `(minX, minZ) / (32 << level)`.

### 11.1 Vertex/index buffers and the marker — CONFIRMED

`0x141eb9400` `TerrainNodeVB`: `size = next_pow2(count) * 0x10`, stride `0x10`, layout `FUN_14004f460(&…, "C4u_C4c_C4c",
0xb)`, created via `(*DAT_1462bc810 + 0x98)`; `0x141eb9650` `TerrainNodeIB`, 2-byte indices. No flag field. The runtime
generator `0x141de0160` (height `FUN_141dd87c0`, normal `FUN_141dd8b50`) flips normal.Y when `param_10 != 0`: `fVar1 ^
DAT_14550f8c0` (`0x14550f8c0` = `00 00 00 80`). Call sites in `0x141de0410`: `0x141de05f6` grid `(i,j)` 17×17, param 0
(`0x141de05c8`); skirt rows `0x141de0667` `(i,0)` (`0x141de0639`), `0x141de06b1` `(i,16)` (`0x141de0680`), `0x141de06f3`
`(0,i)` (`0x141de06c6`), `0x141de073c` `(16,i)` (`0x141de070c`), param 1. Shader side: `terrain.fxh:552-554` moves the
sign into `NormalWS.w` and `abs()`es y; `:751` lowers skirt vertices by `max((float)(GetChunkLevelSizeFactor() >> 6),
0.25)` (§8 step 4). **Shipped pages never set it**: normal.Y byte range 138..255 over all 67,833 vertices of the island;
2026-11-10 audit: 0 vertices with `normal.Y < 0` on `moderate_3rdparty06_01` and `moderate_c_01`. The viewer's
`skirt = normal.Y < 0` therefore matches only runtime meshes.

### 11.2 Shipped skirts are geometry in the `.tmc` — CONFIRMED (code + data)

Upload job `0x141ddf4c0` (from `CTerrainBakeQueue::RunPending` `0x141da5590` at `0x141da5669`) copies node `+0x18` page
data verbatim: `vertexCount = (*(+0x30) - *(+0x28)) >> 4` → `FUN_141eb9400` → memcpy; `indexCount = (*(+0x18) - *(+0x10))
>> 1` → `FUN_141eb9650` → memcpy. Data: one lower duplicate per open-boundary vertex (same X/Z, normal/tangent/UV
byte-identical), appended after the top vertices; skirt triangles are the **trailing index range** of every chunk
(852/213/59/16/4/1 chunks at L2..L7); quad `(topA, topB, skirtB, skirtA)`. Drop = **0.04 × NodeSizeWS**:

| level | NodeSizeWS | drop raw | world |
|---:|---:|---|---:|
| 2 | 4 | 41 (10,718×), 40 (387×) | 0.1602 / 0.1563 |
| 3 | 8 | 82 / 81 | 0.3203 |
| 4 | 16 | 164 / 163 | 0.6406 |
| 5 | 32 | 328 / 327 | 1.2813 |
| 6 | 64 | 655 / 656 | 2.5586 |
| 7 | 128 | 1311 / 1310 | 5.1211 |

(≈ 10.24 raw per NodeSizeWS unit; no 0.04 constant found in the exe — OPEN, likely the offline baker.) The 2026-11-10 audit
counted 22,210 of 30,554 L2 vertices sharing an XZ with a different height (1,139,652 of 1,822,347 on `moderate_c_01`) —
consistent with these duplicates (INFERRED; the audit left it unexplained).

### 11.3 Runtime generator `0x141de0410` — CONFIRMED

VB **0x165 = 357** (`0x141de0542 MOV dword [R12+0x20],0x165`) = 289 + 68; IB A **0x500 = 1280** (`0x141de076b`, with
skirt, 4 indices per quad); IB B **0x600 = 1536** (grid only, 6 per quad); `0x141de045e MOV byte ptr [RCX+0x48],0x1`.
Skirt ranges `0x121..0x131` (289..305, z=0), `0x132..0x142` (306..322, z=16), `0x143..0x153` (323..339, x=0),
`0x154..0x164` (340..356, x=16). Depth `0x141de04c6..0x141de04d7`: `(float)(island+0xac << lod) * island+0xb0`, negated,
`× [0x14550d4cc]` (`0x3C800000` = 1/64) → **NodeSizeWS / 64** (0.0625 at L2). Gate in `0x141ddf4c0`: `FUN_141eb74d0() &&
island+0xe4 != 0 && (job+0x2c & 0x3c00000) < 0x1000001` (LOD < 4); `0x141eb74d0` = `~((terrainManager+0xb8 >> 2) & 1) & 1`,
quality `DAT_1462bc5e8+0x179`. `island+0xe4` is `UsingSplitImageHeightMaps` in the settings block (§2.5) and also feeds
`cTrnChunkLevelParams` bit 4 (§10) — meaning INFERRED from the tag name.

### 11.4 Draw — CONFIRMED

`0x141de4da0` (from pass callbacks `0x141c39550 / 0x141c39500 / 0x141c39400` → `0x141de4c10`): `141de52bf MOV EAX,[RSI+0x24]`,
`141de52c2 MOV RCX,[RSI+0x10]` IB A; `141de52d4 CMP byte ptr [0x1451fa2d0 + R13],0`, `141de52d9 JNZ 141de52ec`,
`141de52db CMP byte ptr [RSI+0x48],0`, `141de52df JZ 141de52ec`; `141de52e1`/`141de52e4` IB B; `141de56d3 CALL [RAX+0xa8]`.
`R13` = technique (`0x141de4e2f MOV R13D,[RSP+0x110]`, `0x141de4e3a CALL 0x141cdd150` BeginTechnique). `0x1451fa2d0` =
`00 00 01 00 01 00 01 00 01 00 …` → techniques 2/4/6/8 = 1. Shipped meshes have only IB A and `mesh+0x48 = 0` (ctor
`0x141ddf3a0`, `0x141ddf3c9`; clear `0x141ddf477`; scans `C6 4? 48 01` / `88 4? 48` from `0x141d00000`): **shipped skirts are
always drawn**. Runtime meshes: techniques 2/4/6/8 draw IB A, others IB B (per technique, not per edge).

### 11.5 Per-node LOD selection `0x141de21d0` (`CTerrainMeshClusterTree::CollectNodes`) — CONFIRMED

`nodeLOD = node+0x2c >> 0x16 & 0xf` vs `island+0xd8` (`MinMeshLevel`, §2.5); if `minLod < nodeLod` it inspects the four
LOD−1 children and collects the coarse node only where finer children are absent; missing pages are streamed with
`FUN_141dde030(island+0x148, x/nodeCells, z/nodeCells, lod, …)` (format `0x145201d38`). Data guarantee (boundary edge,
outside tile classified):

| level | open+below | open+above | neigh+below | neigh+above |
|---:|---:|---:|---:|---:|
| 2 | 279 | **0** | 7,312 | 3,514 |
| 3 | 194 | **0** | 2,266 | 1,464 |
| 4 | 56 | **0** | 903 | 610 |
| 5 | 41 | **0** | 410 | 274 |
| 6 | 29 | **0** | 186 | 188 |
| 7 | 18 | **0** | 91 | 0 |

No skirt facing an uncovered tile is above sea level (`heightRaw ≥ 32768`). No per-vertex side/stitch field exists.

### 11.6 Viewer rule (2026-11-07 proposal, not engine code)

Detect skirt vertices as lower XZ-duplicates and skirt triangles as those referencing one (exact at L2/L3: 852/852,
213/213; at L4–L7 some interior-hole boundary vertices lack a duplicate, e.g. L6 chunk 0: 87 for 89 — classify per
triangle; or take `indices[3*T .. end]`, all 1,148 chunks). Keep a skirt quad only where the outside tile is covered by a
coarser chunk and not at the same/finer level. The "two dark slabs" in `shot-moderate_3rdparty06_01.png` are not shipped
skirts (no vertex gets the 0.85 skirt tint); suspect the water quad extent (`GridWidth × GridHeight = 128 × 128` WS,
terrain edge ~8 WS below). Per the memory rule "no invented viewer rules" such a rule must trace to engine data before use.

---

## 12. `LODDistances` storage and the distance → LOD rule

Scope note: this is the engine-settings object LOD (`rd3d::CEngineSettings`, global `DAT_1462bc5e8`, file
`data/config/engine/enginesettings/default.xml`); its proven caller is the object/prop path (`0x141DA7036`). The terrain
**node** level is chosen by `CollectNodes` (§11.5) from `island+0xd8`; no link between `LODDistances` and terrain nodes
was found. Settings-wide detail: `ANNO1800-17-GRAPHICS-SETTINGS.md`.

### 12.1 Storage — CONFIRMED

Strings (not defined in the Ghidra DB, `TOTAL_STRINGS=1157`; found by raw scan, `.xtext` VA `0x04EC9000`, raw
`0x4EC8600`): `LODDistances` `0x1451E90E8` (file `0x51E86E8`), `LOD%d` `0x1451E90DC` (`0x51E86DC`), `ViewDistance`
`0x14515FE80`, `ObjectViewDistance` `0x1451E9028` (`0x51E8628`), `ClusterStartDistance` `0x1451E9058`,
`ClusterViewDistance` `0x1451E9040`, `TerrainCacheSizeFactor` `0x1451E9088`, `DClusterCacheSizeFactor` `0x1451E9070`,
`MinimumObjectSizeInPixels` `0x1451E90C0`, `PropFadeDistanceMultiplier` `0x1451E90A0`, `QualityLevel%d` `0x1451E3A80`,
`EngineSettings` `0x1451E3A60`.

Chain: `CRenderEngine::Create 0x141C3F7B0` → `ReadEngineSettingsXml 0x141C35170` (group thunks `0x141C35A80→0x14F8DA980`,
`0x141C35B60→0x14F8DB090`, `0x141C35C60→0x14F8DB900`, `0x141C35DC0→0x14F8DC270`, `0x141C35EB0→0x14F8DCD00`,
`0x141C35FF0→0x14F8DD560`, all into `.text1`, not decompiled) → `0x141C352E0` (`"EngineSettings"` @ `0x141C35308`) →
per-tier loop `0x141C35339..0x141C354BC` (`"QualityLevel%d"` @ `0x141C3539D`) → `0x141C72190` (one block; LEA of
`LODDistances` at `0x141C72252`, `0x141C723A1`; `LOD%d` at `0x141C72283`). Also `FUN_141CF6A00` (`0x141CF6A13`,
`0x141CF6A33`), single-tier variant.

Tier struct (0x58):

| off | field | evidence | | off | field | evidence |
|---|---|---|---|---|---|---|
| +0x00 | `ViewDistance` | `0x141C721B5`, `0x141C721B8` | | +0x28 | `MinimumObjectSizeInPixels` | `0x141C72229` |
| +0x04 | ² | `0x141C723E2`–`0x141C723EB` | | +0x2C | `PropFadeDistanceMultiplier` | `0x141C7223C` |
| +0x08 | `ObjectViewDistance` | `0x141C721C7` | | +0x30..+0x40 | `LOD0..LOD4` | `0x141C7226B lea r14,[r15+0x30]`, `0x141C7238B add r14,4` |
| +0x0C | ² | `0x141C723F1`–`0x141C723FB` | | +0x44 | LOD0² | `0x141C7241F`–`0x141C72429` |
| +0x10 | `ClusterStartDistance` | `0x141C721DA` | | +0x48 | LOD1² | `0x141C7242F`–`0x141C72439` |
| +0x14 | ² | `0x141C72401`–`0x141C7240B` | | +0x4C | LOD2² | `0x141C7243F`–`0x141C72449` |
| +0x18 | `ClusterViewDistance` | `0x141C721ED` | | +0x50 | LOD3² | `0x141C7244F`–`0x141C72459` |
| +0x1C | ² | `0x141C72411`–`0x141C72419` | | +0x54 | LOD4² | `0x141C7245F`–`0x141C72469` |
| +0x20 | `TerrainCacheSizeFactor` | `0x141C72203` | | | | |
| +0x24 | `DClusterCacheSizeFactor` | `0x141C72216` | | | | |

LOD loop `0x141C7224F`–`0x141C72392` (`0x141C7225C`, `0x141C72263`, `0x141C72280`, `getFloat` `0x141C722ED` → `0x14008BB90`,
`sprintf` `0x1400514D0`, `0x141C72389`, `0x141C7238F`): 5 floats, LOD0 lowest. Squaring block `0x141C723D5`–`0x141C72469`
guarded `cmp byte ptr [rdi+0x91],0 / je 0x141C7246F` — `+0x91` is the read-vs-write flag (AGENTS.md, `FUN_141c72190`), so
the squares are recomputed on every load (§C row 14). Vector: `0x141C352E0` `r12d = 5` (`0x141C35339`), count
`([r13+0x1A0]-[r13+0x198])/0x58` (`0x141C3533F`, `0x141C35346`, magic `0x2E8BA2E8BA2E8BA3` at `0x141C3534D`), `min(count, 5)`
(`0x141C35368`, `0x141C3536B`), `tier = [+0x198] + i*0x58` (`0x141C35390`, `0x141C35397`, `0x141C354B8`), call
`0x141C35416`. So `CEngineSettings+0x198/+0x1A0/+0x1A8` = vector begin/end/capacity.

Embedded default tier at `settings+0x90`, written once by `0x141C720F0` (`0x141C720F0`–`0x141C7218C`) from the ctor
`0x141C34CD0` (`0x141C34DF2`, sole xref): ViewDistance 800/640000 (`0x44480000`/`0x491C4000`), ObjectViewDistance 800,
ClusterStart 200/40000 (`0x43480000`/`0x471C4000`), ClusterView 800, cache factors 1.4/1.0 (`0x3FB33333`/`0x3F800000`),
MinSize 16.0 (`0x41800000`), PropFade 0.01 (`0x3C23D70A`), **LOD 20/60/140/200/400** (`0x41A00000 0x42700000 0x430C0000
0x43480000 0x43C80000`), squares 400/3600/19600/40000/160000 (`0x43C80000 0x45610000 0x46992000 0x471C4000 0x481C4000`).
Shipped tiers: Low 0/0/40/110/375, Medium 0/20/40/130/425, High 20/40/70/150/450, VeryHigh 20/50/90/180/525, UltraHigh
30/60/100/200/600. `ReadEngineSettingsXml`: `[+0x5C]` → `[+0x180]` with 0→2, 1→1, 2→0 (`0x141C351A5`–`0x141C351CB`), dirty
`[+0x1B0] |= 0x40` (`0x141C351D2`); six bools `[+0x184]..[+0x189]` = `([+0x6C] != 0)` (`0x141C351DE`–`0x141C351FC`), dirty
`0x200` (`0x141C35208`). `+0x180` is copied to `[renderer+0x48]` (`0x141EBC305`) and does not index the vector.

### 12.2 The selector `FUN_141e50380` — CONFIRMED (created in `ghproj_cfg` with `0x141E4FFF0`, `0x141C352E0`, `0x141EBC2B0`)

Body `0x141E50380..0x141E50497`, `int f(ctx, char bAllowCull, float dist2, float objSize, float *fadeOut)`:

```
0x141E50384  MOV R9,[0x1462bc5e8]
0x141E50397  MOV EAX,[R9+0x84] ; 0x141E5039E TEST ; 0x141E503A0 JNS 0x141E50493   ; forced level >= 0 -> return it
0x141E503AA  LEA RAX,[R9+0xD4]                ; embedded tier LOD0² (0x90 + 0x44)
0x141E503B1  MOV EBX,0x5 ; 0x141E503B6 XOR EDX,EDX ; 0x141E503B8 MOV R11D,EBX ; 0x141E503BB XOR ECX,ECX
0x141E503C0  MOVSS XMM0,[RAX] ; 0x141E503C4 COMISS XMM0,XMM2 ; 0x141E503C7 JA 0x141E503D9
0x141E503C9  INC EDX ; 0x141E503CB INC RCX ; 0x141E503CE ADD RAX,4 ; 0x141E503D2 CMP RCX,RBX ; 0x141E503D5 JL 0x141E503C0
0x141E503D7  JMP 0x141E503DC ; 0x141E503D9 MOV R11D,EDX
```

**`level = min{ i in 0..4 : dist2 < d[i]² }`, 5 if none** — `d[i]` is the distance at which LOD *i* is left; scan from 0,
first match wins. Post: `0x141E503DC MOV EAX,[R9+0x80]` / `0x141E503E6 CMOVGE` (floor); if `!bAllowCull`
(`0x141E503ED JNZ 0x141E503F9`) `0x141E503EF CMP EAX,EBX` / `0x141E503F6 CMOVE EAX,ECX` (5 → 4). Fade (only with fadeOut &&
bAllowCull): `0x141E50403 MOVSS XMM1,[R9+0x9C]` (ObjectViewDistance²), `0x141E50412 SUBSS XMM0,[0x14550DF94]` (9999.0,
`0x461C3C00`), `0x141E5040C COMISS` (> → fade 0, return 5), `0x141E50441 DIVSS`, `0x141E5044D MAXSS/MINSS`, `0x141E50455`,
`0x141E50465 UCOMISS` / `0x141E5046C`. Min-size cull: `0x141E50477`, `0x141E5047B`, `0x141E50480 MOVSS XMM0,[R9+0xB8]`,
`0x141E50489 COMISS`, `0x141E5048C CMOVA EAX,EBX`; `0x141E5048F`. Caller `0x141DA7036 CALL`, `0x141DA703B CMP EAX,5 / JGE`;
`0x141DA700E MULSS XMM2,[RAX+0xBC]` (PropFadeDistanceMultiplier), `0x141DA701B`, `0x141DA7020` (`bAllowCull = !(flags&1)`),
`0x141DA702A` fadeOut = 0. `+0x84` writers `0x141C40F13` (value), `0x141C41A0D` (`0xFFFFFFFF` = auto) — INFERRED
debug/benchmark override; `+0x80` INFERRED minimum clamp. Answers: Low at distance 0 → **2** (would-be); compiled
defaults at distance 0 → **0**; 5 = not drawn (fall-through, view distance, fade 0, min size).

Other `[0x1462bc5e8]` readers (41 NOFUNC sites, `xrefd`): `0x141C4264D TEST [RDX+0x1B0],0x80`, `0x141C42670 TEST
[RDX+0x1B0],0x400`, `0x141D1375F` (`+0xA4`/`+0xAC` cluster²), `0x141D1471C` / `0x141DA6DBF` (`+0x9C`, `DIVSS [+0xBC]`),
`0x141DE3B82` (`+0xB0` TerrainCacheSizeFactor), `0x141DA64D5` (`+0x170`), `0x141EE3207` (`+0x7C`, jump table 0..5). Earlier
negative scans (still valid): no SIB `[base+idx*4+0x30/0x44]` (2+6 hits); 171 `comiss/ucomiss [reg+disp8]` with
`disp8 ∈ 0x30..0x54` grouped — AABB code `0x141D0FB6C`–`0x141D10215`, `0x141D11001`, `0x141E3E515`, `0x141E3F015`,
`0x141D065A2`, `0x141FCC6A8`, `0x1449DA5AF`; struct compare `0x1440ED73B`; 6-float copy `0x141DD403B`; sorts `0x141E20672`,
`0x141E284F0`, `0x141E1778B`, `0x141F35212`; tile test `0x14105E2E9`; unrelated/obfuscated `0x140B912F8`, `0x141DCABEF`,
`0x14B0604B3`, `0x14C09A858`, `0x150E37FB6`, `0x1598C1D96`, `0x14FAF1F90`, `0x14FD5D6D1`, `0x14B705F10`, `0x14FD5D651`;
false `+0x198` sites `0x141DE5FDA`, `0x141D1BBD2`, `0x141DE781D`, `0x141E86AC1`, `0x141EC5EE7`; 27 `0F 2F 04` sites, none
in `0x141C0000..0x14200000`; tier-shaped consumer `0x141C72490` (from `0x141CA07D1`, scene node, fade scale `[r8+0x1C]`);
dtor `0x141C35110`; `.text1` refs `0x14F967050`, `0x14F9B28A0` (getters `[settings+0x180] → [rcx+0x48]`,
`[settings+0x104..0x114] → [rcx+0x1E0]`). Earlier NOFUNC sites `0x141C408F6`, `0x141D1246B`, `0x141EB74DD`.

**OPEN (load-bearing):** the selector reads the embedded compiled defaults (`+0xD4`); no copy vector → `+0x90` was found in
`.text` (the six `.text1` thunks not excluded). If none exists, shipped `LODDistances` have no effect and 20/60/140/200/400
apply at every quality level.

---

## 13. Viewer state and the 2026-11-10 partial-read audit

Scope: `src/IslandEditor.Sequence` (`HeightPageReader`, `MeshPageReader`, `IslandPageInfo`, `IslandDump`) and decoders
`HeightPageTerrainDecoder`, `HeightPageTerrain`, `TerrainHeightPages`, `TerrainBuilder.MeshPages`; `src/` untouched. Files
cited were last written ≤ 2026-11-09; re-check moved lines (`IslandCatalog.cs`, `PropModels.cs`, `Dx12Viewer.*`,
`TerrainBuilder.HeightSources.cs` changed 2026-11-10).

### 13.1 LOD use

Height pages: all levels decoded in parallel (`TerrainHeightPages.Load.cs:33-53`), finest-first fallback
(`TerrainHeightPages.Sampling.cs:108-128`); field via `csSynthesize` (`HeightPageSynthesis.cs`,
`TerrainHeightPages.Page.cs:51-76`). Mesh: `DecodeMeshLevels` draws only `finestLevel` (`TerrainBuilder.MeshPages.cs:22-38`);
`RecordCoarseRawChunks` decodes `finest+1…` as `RawChunks` (`:66`, `:75-118`, "never added", `:71-73`) for the shipped
bake (`Dx12Viewer.ShippedTerrainBake.cs:395-396`); `ChooseFinestLevel` (`TerrainBuilder.Header.cs:54-105`, `HasGeometry`
`TerrainBuilder.PageText.cs:61-97`) — start level 2 on `moderate_3rdparty06_01`. Losses: engine distance LOD; tiles with
geometry only at a coarser level (reported `N with no selected chunk bounds`, `TerrainBuilder.Coverage.cs:24`); all 26,339
files opened at least once. Gap-filler slabs `TerrainBuilder.MeshPages.cs:29-38`.

### 13.2 Height-page viewer comparison (`READER-CTTPAGE.md` §8)

Decoder `src\IslandEditor.Formats\FileDb\HeightPageTerrain.cs` (`src\IslandEditor.Viewer\HeightPageTerrain.cs` does not
exist); viewer `TerrainHeightPages.cs`, `TerrainNormals.cs`. Correct: `Centre => 1 << (QuantBits - 1)` (`:24`),
`Step => ScaleFactor / (1 << QuantBits)` (`:27`), `<< 8` (`:48-49`), SF/QB on the decoded object (`:50`), band dims
(`:45-46`), upload (`:54`), 528 (`:33`), normal target (`:37-41`), kernel (`:19-25`), `Reconstruct` viewer-only (`:52-53`).
Absent-band handling names `0x1451fd3b0/0x1451fd3c8` (`HeightPageTerrain.cs:179-234`).

### 13.3 Silent / partial paths (none fires on shipped data)

1. `HeightPageTerrainDecoder.ReadInt` returns 0 for an absent dimension (`HeightPageTerrain.cs:275-283`, `:248-262`; caller
   catches it `TerrainHeightPages.Load.cs:70-79`; compare `:230-236`).
2. A `Deltas` band with no size is dropped silently (`HeightPageTerrain.cs:216-219`); all 157,641 `Data` nodes have both.
3. Literal `"Meshes/map/None"` filter (`IslandPages.cs:167`, `:172-173`; `TerrainBuilder.MeshPages.cs:249,184,93`;
   `PageText.cs:69`) — all 26,971,136 nodes are `None` today.
4. `IslandDump` skips an unresolved page with no trace (`IslandDump.cs:101-104`).
5. `_CTT` on `.tmc` (`IslandPages.cs:113-117`), 0/26,339.
6. Gate 1 decodes ≤ 4 mesh pages per island and no height page (`IslandGeometryAudit.cs:56`, `:478-495`); gate 3 decodes
   all but its PASS criteria (`docs/audit/ALL-ISLAND-RENDER-2026-11-08.md`) don't include "every page decoded".
7. Two reconstructions: `HeightPageTerrain.Reconstruct` (`HeightPageTerrain.cs:112-165`, `FineSamples` `:250`) computed on
   load (`TerrainHeightPages.Load.cs:47`, ≈ 14.6 × 10⁹ samples) but read only by `SequenceCore --height-page` /
   `--height-field` (`Program.cs:575-607`).

### 13.4 Old SequenceCore run (`ISLAND-PAGES.md` §4, §6)

Build `dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug -p:Platform=x64
-p:BaseOutputPath=…\build-pages\`; run `SequenceCore.exe "<game folder>" moderate_3rdparty06_01`; sections `[8]` (§1.1),
`[9]` height page (§3.1), `[10]` mesh page `0x0` (magic none, 21,622 B, 1,024 chunks, 0 B), `[10b]` largest page (§6.5).
Files: `src\IslandEditor.Sequence\IslandPages.cs` (`HeightPageReader`, `MeshPageReader`, `IslandPageInfo`,
`IslandPageHeader` / `HeightPage` / `MeshPage` / `MeshBuffers` / `FileDbPageInfo`), `GameIsland.cs` (`ReadPage`,
`index.TryFind` + `reader.Read`), `Program.cs` (`WriteDocumentInfo`, `WriteBuffers`). The readers report structure only.

### 13.5 Ranked fix list (2026-11-10)

| # | fix | where | sev |
|---:|---|---|---|
| 1 | decode one page per level per kind in `--island-audit` (or `--pages-audit`) | `IslandGeometryAudit.cs:56`, `:478-495` | high |
| 2 | absent `Downsampled` → `NOT FOUND` + `RenderOmission` | `HeightPageTerrain.cs:275-283`, `:248-262` | high |
| 3 | report a dropped band | `HeightPageTerrain.cs:216-219` | medium |
| 4 | stop the nearest-neighbour `FineSamples` on load | `TerrainHeightPages.Load.cs:47`; `HeightPageTerrain.cs:112-165,250` | medium |
| 5 | count `map` children by parentship | `IslandPages.cs:167,172-173`; `TerrainBuilder.MeshPages.cs:93,184,249`; `PageText.cs:69` | medium |
| 6 | record unresolved pages in the manifest | `IslandDump.cs:101-104` | medium |
| 7 | print or delete the `.tmc` `_CTT` branch | `IslandPages.cs:113-117` | low |
| 8 | document the declared-size check | `IslandPages.cs:336` | low |
| 9 | fix stale doc statements (now §C rows 6, 15–17) and relabel `Reconstruct`; `TerrainHeightPages.Page.cs:5-11` "bilinear-sampled" | docs | low |
| 10 | give `PageRawZero`/`RawUnitsPerWorldUnit` provenance | `HeightPageTerrain.cs:59,63` | low |

No fix for `Meshes.width/height`, `UsedMaterialBits`, tint `.dds`, or the one-level draw.

### 13.6 How it was measured

Game `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` (`maindata` only). Build `-p:BaseOutputPath=%TEMP%\opencode\
build-cttaudit\` (0 warnings). Harness `%TEMP%\opencode\cttscan` → `pages.csv` (78,886 rows), `pages.ctt.names.tsv`,
`pages.tmc.names.tsv`; reconstruction on every 25th page (3,154; full would be ~15 × 10⁹ samples). Cross-check
`%TEMP%\opencode\cttscan2`. `--dump-island … %TEMP%\opencode\dump-m3p06` → 89 pages, 89 XML, 0 errors, 80 tint textures.
Gate 1 `--island-audit … %TEMP%\opencode\cttaudit-island-audit.csv` → `islands 301 audited 301 with findings 1 failed 0`
(the `_benchmark` fixture: `Terrain/MinMeshLevel`, `Terrain/Levels/None/HasMeshArray` absent). exe re-read in `ghproj_anim`:
`0x141dcf950-0x141dcf9ef`, `0x141dd1a60-0x141dd1a7d`, `0x141ddf2d0-0x141ddf2fb` (`verify 0x141ddecd0`),
`0x141dd4610`/`0x141dd48xx`, `0x141dda518-0x141dda53e` (`verify 0x141dda370`), `const 0x14550de70 0x1451fd3b0 0x1451fd3b8
0x1451fd3c8 0x1451fd3d0`.

---

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| 1 | `FUN_141dbeeb0` is "the per-page loader" | page **serializer** | ends in `rdsdk__CInOutBinary__WriteToFile` | brief → 2026-11-07 (AGENTS.md table) |
| 2 | `FUN_141dd00d0` is the `.ctt` reader / dispatcher | page **saver** (`WriteBC1ImageToDDS`, `FUN_141dd2540`); never calls `FUN_141dd11e0`; reader is `0x141dcf910 → 0x141dd11e0` | §2.1 | 2026-11-07 |
| 3 | `FUN_141ddcf40` is the `.tmc` reader | **serializer** — `0x141ddd787 CALL 0x14009c9a0` WriteToFile; reader is `0x141ddcbe0` | §6.3 | 2026-11-08 |
| 4 | `.ctt` = delta pyramid reconstructed on CPU (`fine_raw = -32768 + upsample(Downsampled) + Σ …`, fit to page `(0,3)` at 1.20 raw mean, `HEIGHT-PAGE-PROOF.md`) | withdrawn as CPU code (2026-11-06/07: mip chain uploaded and freed); **then** the composition is the shipped `csSynthesize` compute shader (bicubic + dequantize), confirmed by `terrain_compress.fx:110-128,214-222` and the 14.4 raw mesh agreement | §3.5 | 2026-11-02 → 2026-11-06 → 2026-11-10 |
| 5 | `GetHeightEx` arithmetic "not recovered" (`HEIGHT-PAGE.md` §Open) | bilinear, recovered by disassembly (`floorf` = `FUN_144c0af48`) — same file, body section | §4.3 | 2026-11-06 |
| 6 | "all 63 pages 374,861 B; FileDB v1 63/63; v2/v3 NOT EXERCISED" | three sizes/versions; v2/v3 on 30,398 pages | §1.4 | 2026-11-07 → 2026-11-10 |
| 7 | `.tmc` `02 00` = "FileDB version 2" (`READER-TMC.md` §1, `READER-TMC-MESH.md` §3) | `02 00` is v1 tag id 2 (`Meshes`); `moderate_3rdparty06_01` pages are v1; population v1/v2/v3 = 16,438/1,809/8,092 | §1.3, §1.4 | 2026-11-07/08 → 2026-11-10 |
| 8 | normal/tangent are separate vertex streams 1/2 ("RESOLVED 2026-11-08") | one 16-byte stream, `C4u_C4c_C4c` = 8+4+4 at `+0/+8/+12`; one vector, one memcpy | §6.7, `0x141eb9400` | 2026-11-08 (same doc, replaced text) |
| 9 | read chain `0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0` (AGENTS.md, `READER-TMC-MESH.md` early) | `0x141e238b0` is the write-side iterator (single call site `141e14a44` in the STORE arm); read goes `0x141e14700 → 0x141e280e0` | §6.3, §7.1 | 2026-11-08 |
| 10 | GroundObjects yaw = `PI * -2 * v/256`, XZ = world (preview `PreviewSceneReader`, `GROUND-OBJECTS.md`) | engine `0x141ddf610`: yaw = `v/255 · 2π` (`0x14550de68` = 255.0f), XZ mapped through the page/island matrix at `lVar4+0x40` | §7.3 — viewer still uses the preview's /256 and sign; flagged, not resolved | 2026-11-07 → 2026-11-08 |
| 11 | node-tree level files carry no `MinYArray/MaxYArray/HasMeshArray` (1 island) | 300/301 islands ship them; live 100 % equal | §9.4 | 2026-11-07 |
| 12 | `MaxY` "round"; `+0x2c` bits 0..10 "unnamed" (`READER-TMC-MESH.md` §7.3); `node+0x28/+0x2a` = "cell X/Z shorts" (`READER-CBTERRAINNODE.md` §5); `cTrnChunkOffsetFlip` "texturing/culling, not moving vertices" (`TERRAIN-VERTEX-TRANSFORM.md`) | `MaxY` = `ceilf` `0x14499c1dc`; bits 0..10 = `"x"` (`0x1450509b8`); `+0x28/+0x2a` = MinY/MaxY int16 (writers `141dd9dfb`/`141dd9e12`, live check); OffsetFlip = mirroring quadrant signs that **do** offset `posOS` by whole island sizes in `ApplyIslandMirroring` | §9.2, §10 | 2026-11-05/07 |
| 13 | `doc+0x40` setter UNKNOWN (`READER-NODE-TREE.md`) | set by the constructing path (`FileDb_ParseFooter` 1, `0x14009d090` / `0x141ddcf40` 0) | §7.2 | 2026-11-08 |
| 14 | `+0x91` gates the squared-LOD caches for "one parser mode" (UNKNOWN 6) | `+0x91` is read-vs-write in `FUN_141c72190`; squares recomputed every load | AGENTS.md §"decompiler is an interpretation" | 2026-11-06 → later |
| 15 | LOD selector UNKNOWN; Low tier at 0 → level 1 or 2 | `FUN_141e50380`: `min{i : dist2 < d[i]²}`; reads embedded defaults `+0xD4` | §12.2 | 2026-11-06 (same day, later pass) |
| 16 | "L0/L1 are placeholders — every `<Vertices>` empty" (`DECODED-ISLANDS-STUDY.md:150`; AGENTS.md sampling: L0/L1 1,024 empty, L2 852/1,024 filled) | holds for `moderate_3rdparty06_01`; population: 108 L0/L1 pages carry geometry (85 + 23 of 22,755) | §1.4 | 2026-11-10 |
| 17 | `READER-CTTPAGE.md` §3.6 "584 files", "`terrain_compress.fx` not in repo", ScaleFactor/QuantBits "only engine constants" | 52,547 pages (same structure; sample was 1.1 %); shader at `reference/shaders/1800/…`; values are both table and document field | §1.4, §3.5, §3.6 | 2026-11-07 → 2026-11-10 |
| 18 | shipped skirt flag = `normal.Y < 0` (viewer `NuggetVertexCodec`, `READER-TMC.md`) | shader flag exists but no shipped vertex sets it; shipped skirts are lower XZ duplicates | §11.1 | 2026-11-07 |
| 19 | HEIGHT-PAGE-PROOF "QuantBits L2 absent → engine default 8"; Retraction "should be softened" | band-2 value 8 from `0x1451fd3d0` and bias 128 (still INFERRED as a file value); retraction superseded by row 4 | §3.6 | 2026-11-07 |
| 20 | RD3D-TERRAIN §4.1.2: `0x141dd87c0` "arithmetic NOT recovered" (NOT FOUND #1) | bilinear `GetHeightEx`, `floorf` = `FUN_144c0af48` | disassembly (§4.3), same as row 5 | 2026-11-03 → 2026-11-06 |
| 21 | RD3D-TERRAIN §4.2: `.ctt` layout "`Pages[k]` = `map<<8`" plus the CPU reconstruction formula, "given as ground truth, not re-derived" | the shift-by-8 fill is the loader; the composition runs on the GPU (`csSynthesize`) — row 4 | §3.4–§3.5 | 2026-11-03 → 2026-11-10 |

## O. Open

| item | state | tried |
|---|---|---|
| `.ctt` writer/reader byte asymmetry (`SHL 8` at `0x141dd1a69` vs stride-2 byte read at `0x141dd2a07`) | OPEN | both loops disassembled; no reconciling path |
| engine behaviour on short inflate (`0x141dcf99e` return not compared; `0x141dcf9c2`) | OPEN | not traced |
| 2,800 undecodable pages ⊂ 3,250 v2 pages | INFERRED (count match) | old file list not kept |
| `256.0f` in `cNormalScale` normalises 16-bit height | INFERRED | — |
| `cSrc1/2/3` subresources; format id `0x14` in `FUN_141dd3640` | OPEN | decompiler loses args |
| `HeightPageBorderTexels`/`UnitScale` per island from the exe side | measured by viewer (8, 0.03125); `.a7m` sections compressed, `b'HeightPageBorderTexels'` not at a plain offset | — |
| producer of `island+0x270` (`SetHeightmapBlock` `0x141dd9320`, virtual, no caller) | OPEN | — |
| `WaterInfos`/`WaterFlow` written only by `0x141dbeeb0`; no terrain reader | NOT FOUND (reader) | → `water/ANNO1800-WATER.md` |
| tint cell world span 16 WS | INFERRED | no rectangle code found |
| `cTrnIslandMatrix0/1` runtime values | OPEN | CPU fill known (§9.6), values per island |
| `UsedMaterialBits` meaning | OPEN | no consumer of `+0x40` |
| cluster record runtime bytes; `node+0x00..0x0F`; `node+0x20` layout | OPEN | 12 node functions read |
| `Meshes.width/height` render-path reader | NOT FOUND in paths examined | corpus grep, byte scan |
| `0x141cd6b50` (20-byte), `0x141c9be40` page types | OPEN | BSS handler table |
| DXGI formats for `C4u`/`C4c`; who supplies element formats | OPEN | reflection builder read, table not read |
| index topology (triangle list) | INFERRED | divisibility by 3 only |
| `colony01_m_06/meshes/0/0x0.tmc` name table | OPEN | — |
| `+0x42/+0x43` doc flags; `FUN_140099350` unnamed-child select; `ID` consumer; `0x141ddf610` frame position | OPEN | — |
| node record trailing names `0x1451eca04`, `0x1451eca44`; `"Version"` selector role | OPEN | — |
| `chunk+0x5c/+0x60/+0x64/+0x88/+0x8c/+0x90` producer | OPEN | displacement scans (§10) |
| skirt 0.04 × NodeSizeWS constant; producer of shipped `.tmc`; IB topology; main technique of `0x1451fa2d0`; other `mesh+0x48` writers; missing duplicates at L4–L6 | OPEN | §11 |
| whether parsed `LODDistances` reach `settings+0x90`; meaning of `+0x80`/`+0x84`; six bools / dirty bits; tier selection | OPEN | §12; `.text1` thunks not decompiled. (The old suggestion of a hardware read breakpoint is not carried: AGENTS.md forbids breaking in the render loop — use method 10 live reads.) |
| why 22,210/30,554 L2 vertices share XZ | INFERRED skirt duplicates (§11.2) | — |
| total tile loss from one-level draw | OPEN | render gate not run |
| other consumers of `MeshPage`/`HeightPage` (`Probe.cs`, `TerrainBuilder.PageText.cs`, `HeightFieldCheck.cs` read) | same literal filter | — |

## N. Not carried

| token(s) | reason |
|---|---|
| `%TEMP%\opencode\annore\ctt\` decompile cache, `annore\corpus\renderer.c`, `range_141dd8000_141de4000.c` corpus paths | tooling paths, may no longer exist; facts carried |
| `%LOCALAPPDATA%\Anno Island Editor\cache\native-islands\interpreted\D744B3…D29.zip`, `reference\decoded\moderate_3rdparty06_01\pages\…` | old cache/decoded paths; the viewer reads only `maindata` |
| HEIGHT-PAGE-PROOF reconstruction numbers (`-2080..-7`, `meshRaw 30688..32761`, `-704.0..960.0`, `-296.0..440.0`, `-126.0..178.0`, alignment sweep `(-1, 1535)`, 1,024 cells, per-page reconstructed world ranges, clamp floor −128) | measurements of the withdrawn CPU formula — superseded by §3.5 (§C row 4) |
| READER-CTTPAGE §3.5 reconstructed ranges (`30720.0…32260.0`, mean `|dx|` 2.2 / 8.9) | INFERRED nearest-sum reconstruction, superseded by `csSynthesize` (§C row 4) |
| `READER-TMC.md` §7 diff lines verbatim; screenshot numbers beyond §6.10 | code-change history; summarised in §6.10 |
| `READER-TMC-MESH.md` withdrawn "streams 1/2" table | wrong, §C row 8 |
| AGENT-LOD "next steps" (hardware breakpoint, create functions) | done (§12.2) or forbidden by AGENTS.md |
| AGENT-LOD file-offset arithmetic `VA − 0x140000000 − 0x1000 + 0x4EC8600` | tooling note; mapping kept in §12.1 |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `.ctt` container + `<< 8` decode | have | `0x141dcf910`, `0x141dd1a69`; 52,547/52,547 | DS |
| `.ctt` composition = `csSynthesize` | have (viewer port) | `terrain_compress.fx:214-222`; 14.4 raw | VW |
| `cNormalScale = 256/(2^mip·UnitScale)` | have | `0x141dd488e` | VW |
| CPU `GetHeight`/`GetHeightEx` | have | `0x141dd8730`, `0x141dd87c0` | VW |
| `.tmc` reader chain + 16-byte vertex | have | `0x141ddcbe0…0x141ddecd0`, `NuggetsVertex` | DS |
| GroundObjects 0x70 record + consumer | have (yaw /255 vs viewer /256 mismatch) | `0x141dea000`, `0x141ddf610` | VW |
| node tree MinY/MaxY arrays as cull bounds | missing in viewer | `0x141de0c00`; 300/301 | VW |
| `cbTerrainNode` b1 fill | have (page params producer missing) | `FUN_141de4da0` | DS |
| skirt handling per engine (shipped skirts always drawn) | missing (viewer uses heuristic) | §11 | VW |
| distance LOD for terrain nodes / `LODDistances` | missing | `0x141de21d0`, `0x141e50380` | VW |
| `UsedMaterialBits` consumer | missing (UNKNOWN) | §6.6 | DS |
| page-audit gate decoding all pages | missing | §13.5 fix 1 | VW |

### N.2 Residual coverage tokens (grouped by reason)

| group | reason | tokens |
|---|---|---|
| hex | addresses/instruction sites inside ranges or combined spellings already carried in §2–§12 (e.g. `0x141ddf2db..2fb` listed as `141ddf2db`); same fact, other spelling | 0x1400997dd 0x1400a76b90 0x141c35341 0x141dbf963 0x141dd4727 0x141dd4736 0x141dd9c60 0x141ddf2db 0x141ddf2dd 0x141ddf2e3 0x141ddf32b 0x141ddf336 0x141ddf349 0x141ddf35d 0x141de56d3 0x141e1fbfd 0x43800000 0x45df8fe 0x80000000 0xfbffffff |
| d | decimals of the withdrawn CPU reconstruction / per-page world ranges (§C row 4) and worked-example values; superseded by §3.5 | -0.10 -128.000 -2.601 -8.125 0.0047 0.027 0.0400 0.082 0.484 1.785 1.934 1.984 12.168 128.000 22.285 4.09 4.168 4.34 4.89 5.199 5.703 5.734 6.02 6.180 6.664 6.820 8.000 8.688 |
| fl | file:line cites of stale doc lines (fixed in §C) or viewer lines carried in neighbouring spellings in §13 | functions_terrain_internal.fxh:9-10 heightpageterrain.cs:24 heightpageterrain.cs:250 island-pages.md:161 island-pages.md:210 island-pages.md:50 islandpages.cs:317-341 reader-cttpage.md:396 reader-tmc-direction.md:169 renderer.c:287354 renderer.c:287362 renderer.c:287368 renderer.c:295626 renderer.c:307425-307432 renderer.c:309469 terrain.fxh:735-745 terrain.fxh:751 terrainheightpages.page.cs:51-60 |
| n | big numbers: renderer.c line numbers (corpus, tooling), FileDB attribute ids 32769–32771 (= `0x8001..0x8003`, §3.2), withdrawn reconstruction ranges, concatenated line refs | 1047 1111 1252 1512 1540 1544 287354 287362 287368 307425 307432 31767 31831 31972 32769 32770 32771 50161210 565568 64128 |
| t | backticked expressions/paths: decompiler variable names, offset shorthands, tooling/doc paths and C++ type spellings whose facts are carried in §2–§13 under other notation; old doc paths are listed in Supersedes | "meshes/map/none/vertices" "terrainnodeib" "unitscale" %temp%\opencode\annore\corpus\renderer.c %temp%\opencode\cttscan\pages.csv &node->chunks &tier[0x30] &tier[0x44] &vector (*param_3)[i] (char)param_5 (char)param_6 (end-begin)/0x60 (float)(int)*(short*) (float)(int32)chunk+0x60 (float)(int32)chunk+0x64 (float)(int32)chunk+0x8c (float)(int32)chunk+0x90 (float)(int8)chunk+0x09 (int)(gridheight*unitscale) (int)(gridwidth*unitscale) (lvar5-lvar6)/0x70 (normalmaps\|meshes)/<l>/<x>x<y>.(ctt\|tmc) (ox!=0)?-1:1 (oz!=0)?-1:1 (param_3[1]-*param_3)/0x60 *(chunk+0x00) *(u64*)rdi_2 *(uint*)(*(*(doc+0x90)-0x10)+0x28) *(uint*)(island+0xd8) *.ctt +0x00..+0x0f +0x00…+0x0f +0x08..+0x28 +0x08/+0x09 +0x14/18 +0x18…+0x27 +0x20..+0x2c +0x20/24 +0x30..+0x54 +0x30…+0x3f +0x34 +0x41 +0x44+4*i +0x44..+0x54 +0x44..0x58 +0x44/48/4c +0x48…+0x5f +0x4c0+0x58 +0x68 +0x80/0x90/0xa0 +0x90..+0xe7 +0x90/+0x98/+0xa0/+0xa8/+0xb0/+0xb8/+0xc0/+0xc8 +0xb0/0xc0/0xd0 +0xd8..+0xe4 --doc-tree ...\annore\ghproj_cfg .text/.xtext/.text1 .zw /anno1800.exe 0.0f 0x1400983e0 0x1400997dd 0x1400a76b90 0x141c351a5..0x141c351cb 0x141c35341 0x141c3… 0x141dbeeb0..0x141dbf963 0x141dd1a65/69/72 0x141dd1b30 0x141dd3640 0x141dd3ae0 0x141dd41c0 0x141dd9c60 0x141ddf2db 0x141ddf2dd 0x141ddf2e3 0x141ddf32b 0x141ddf336 0x141ddf349 0x141ddf35d 0x141de56d3 0x141e1fbfd 0x141e503c0..0x141e503d5 0x141ee… 0x14f8xxxx 0x14fdxxxx 0x80000000 140099350..1400993ab 141dd8410/842a/8433/8440/84ec/84f5/84ff 141dd9c68/9c72 141dd9cad/9cc2 141dd9cd5/9cd8 141ddeb00/141ddeb16 141ddeb2e/44/78 141ddeb78..141ddebaa 141ddf… 141de1981..19be 141de1ae4/1ae9/1af2 141de1c15/1c18/1c20 141de1f7f..141de1fa8 141de3807/380e/3818 141de4f3e/4f96/4fdc/501d/503b 141de50c6/50d8 141de5a35/5a3e/5a40/5a5c 141e1fc8c/1fcc2 141efee83/8c/94/96 2^(quantbits-1) 2^k 2·(w0>>k) <addr>_<name>.c <enginesettings> <pages> <root><lod>/<x>x<y>.tmc ?avzawrez::vtable [0x1462bc5e8]+0x198 [0x60] [0x68] [dat_1462bc5e8]+0x198 [obj+0x180] [obj+0x184]..[obj+0x189] [obj+0x5c] [param_1+0x100] [r13+0xe0] [r9+disp] [rax+0x44..0x58] [rcx+0x14] [rcx+0x198] [rcx+4] [rdi+0]…[rdi+0xc] [rdx+0x40] [reg+0] [reg+0x198] [reg+0x5c] [reg+0x60] [reg+0x64] [reg+0x88] [reg+0x8c] [reg+0x90] [reg+4] [reg+8] [rsp+0x48] [settings+0x198] [settings+0x1b0] [x+0x198] [xmlnode+0x91] _gamedata/.../meshes/<level>/0x0.tmc _gamedata/moderate_3rdparty06_01/meshes/2/0x0.tmc _guard_check_icall a-z accumulator afstackx_18[0] aistack_168 archivegamedatasource arg1+0x27 benchmark_island/rd3d.xml buf/ptr byte<<8 c:\users\vadim\desktop\islandeditor-old cheightpage::compresspages cheightpage::materialize chunk+0x00 chunk+0x08/+0x09/+0x0a chunk+0x09 chunk+0x28 chunk+0x30 chunk+0x60..0x67 chunk+0x64 chunk+0x88 chunk+0x88/+0x8c/+0x90 chunk+0x8c..0x93 chunk+0x90 cluster+0x10 cluster+0x28 colony01_m_06/normalmaps/0/10x16 color(0..2) color@12 computenormalmap corpus\named.c creategraphicspipelinestate ctrnchunkoffsetflip.w ctrnchunkoffsetflip.xy ctrnchunkoffsetflip.y ctrnchunkoffsetflip.z ctrnnormalpageparams.y ctrnnormalpageparams.z ctrntintpageparams.w ctrntintpageparams.y ctrntintpageparams.z d+0x10 d2[0]=0 d2[1]=0 d3d12_graphics_pipeline_state_desc d3d12_input_element_desc dat_1450509b8 data/height data/sessions/_benchmark/... data/shaders/include/functions_terrain_internal.fxh:8-10 data/width docs/anno1800/archive/decoded-islands-study.md:150 docs/anno1800/archive/decoded-islands-study.md:331-357 docs/anno1800/audit/all-island-tests.md docs/anno1800/island/ground-objects.md docs/anno1800/island/height-page.md docs/anno1800/island/island-pages.md docs/anno1800/island/island-pages.md:235 docs/anno1800/island/island-pages.md:50 docs/anno1800/readers/reader-cbterrainnode.md docs/anno1800/readers/reader-cttpage.md:396 docs/anno1800/readers/reader-filedb.md docs/anno1800/readers/reader-node-tree.md docs/anno1800/readers/reader-rd3d-header.md docs/anno1800/readers/reader-tmc-direction.md docs/anno1800/readers/reader-tmc-mesh.md docs/anno1800/readers/reader-tmc.md docs\anno1800\island\height-page.md downsampled/width downsampled{width,height,map} enginequalitysettings filedb_parsefooter(...) filedb_parsefooter(blob) filedb_readstringfield(doc,"filename",record+0x08) filedb_writetag("groundobjects") filedb_writetag(param_1,"groundobjects",…) filedb_writetag(param_1,&dat_145202ba4,…) filedb_writetag(unnamed) filedb_writetag(…,0x145202ba4,…) fstack_d0 fstack_d8 fun_140098e50(…,4,…) fun_140099560 fun_1400997c0(param_2,"gridwidth",param_1,0,0) fun_1400997c0(param_2,"heightpagebordertexels",param_1+0x44,0) fun_1400997c0(param_2,"materialmapwidth",param_1+0x10,0) fun_1400997c0(param_2,"nodesize",param_1+8,0) fun_1400997c0(param_2,&dat_14514c4f8,param_1+4,0) fun_14009c2d0 fun_140a76b90(doc,"positionsxz",record+0x28) fun_141c35110 fun_141c352e0 fun_141cf8770(doc,&dat_1451ea450=…"indices",cluster+0x10,…) fun_141dd53d0(param_1,10,uvar10,uvar9) fun_141ddbe80(...) fun_141ddcbe0 fun_141dde330 fun_141ddf610 fun_141de5840 fun_141dea000 fun_141e1fbe0 fun_141e1fbe0(doc) func_info functions_terrain_internal.fxh:9-10 grid*unitscale groundbytes.y groundobjectinstance.id heightpageterrain.cs:24 heightpageterrain.cs:250 heightpageterraindecoder.decode include/constants_terrain.fxh include/functions_terrain.fxh:605 include/functions_terrain_internal.fxh:8 index*3*16 input.normalws input.tangentws int2(0,1) island+0x44..0x58 island+0xe8 island+0xf8 island-pages.md:161 island-pages.md:210 island-pages.md:50,161,210 island-pipeline-master.md islandeditor.core/formats/sequence islandpages.cs:317-341 isskirt ivar23 len-16 len/16 level+0x00 loddistances/lod0 m0/m1 meshes.height meshes/height meshes/map/<child> meshes/map/<cluster>/groundobjects meshes/map/none/groundobjects/none meshrawat node+0x00..+0x0f node+0x18 node+0x2a node+0x2c>>22&0xf normal@32 normalmaps/… normalws.y normalws.z nuggetvertex.cs numelements obj+0x48+slot*8 objectscenebuilder.groundobjects occupied ox/oz packages/ param_1+0xc0 param_2+0x10 param_2+0x20 param_6 param_8 param_9 pass+0xb8 pass+0xc0 pass+0xc8 pass+0xd0 pinputelementdescs position@0 positionos.x/z r13+0x50..0x5c r16_unorm r16g16b16a16_uint rd3d__cterrainisland__serializebinary rdi_2[j*4+9] rdsdk::cinoutbinary::writetofile reader-cttpage.md:396 reader-tmc-direction.md:169/174 record+0x00 reference/decoded/native-islands/*__interpreted_*.zip reference/decoded/native-islands/…/meshes/2/0x0.xml reference/shaders/1800/data/shaders/fx/terrain_compress.fx:297-304 reference/shaders/1800/data/shaders/include/functions_terrain_internal.fxh:8 renderer.c:287354 renderer.c:287362 renderer.c:287368 renderer.c:307425-307432 rotationsy[i] runtime_function select-string settings+0x184..0x189 settings+0x1b0 settings+0x80 settings+0x84 settings+0xd4 settings+0xd4+4*i shaders-src/data/shaders/include/constants_terrain.fxh:41-49 sizeof(std::string) sqrt src/islandeditor.formats/filedb/filedbxmlconverter.cs:470-483 src/islandeditor.formats/filedb/heightpageterrain.cs:112-165 src/islandeditor.formats/filedb/heightpageterrain.cs:112-165,250 src/islandeditor.formats/filedb/heightpageterrain.cs:275-283 src/islandeditor.sequence/islanddump.cs:101-104 src/islandeditor.sequence/islanddump.cs:160-176 src/islandeditor.sequence/islandgeometryaudit.cs:56 src/islandeditor.sequence/islandpages.cs:113-117 src/islandeditor.sequence/islandpages.cs:167,172-173 src/islandeditor.viewer/app/program.cs src/islandeditor.viewer/terrain/terrainbuilder.meshpages.cs:22-38 src/islandeditor.viewer/terrain/terrainbuilder.meshpages.cs:93,184,249 src/islandeditor.viewer/terrain/terrainheightpages.load.cs:33-53 src/islandeditor.viewer/terrain/terrainheightpages.load.cs:47 src\islandeditor.core\data\coarseheightsampler.cs src\islandeditor.sequence\gameisland.cs src\islandeditor.sequence\program.cs src\islandeditor.viewer\terrain\terrain.cs src\islandeditor.viewer\terrain\terrain.cs:20-26 src\islandeditor.viewer\terrain\terrainheightpages.cs std::vector std::vector<16-byte> std::vector<chunk*> std::vector<groundobject> std::vector<tier>::begin std::vector<uint16> std::vector<uint8> std::vector<vec2f> table[2]=table[4]=table[6]=table[8]=1 take(1) tangentws.y tangentws.z terrain.fxh:565,568-572 terrain.fxh:735-745 terrain.fxh:751 terrain/levels/none/nodesizews terrain/nodespermeshcluster terrainbuilder.appendchunk terrainbuilder.build terrainheightpages.page.cs:51-60 terrainheightpages.page.synthesize texcoord@24 tier+0x30 tier+0x44 tier+0x44..0x54 tintmaps/*.dds trylocate uint16* undefined8* uvar8*2 var_1f4 var_1f8 var_78 vtable[0x38] width*2 width·height world→island x*unitscale x*x y/256-128 z*unitscale {+0x70,+0x88} {+0x70,+0x8c} {+0x88,+0x8c,+0x08,+0x09,+0x0a} {+0x88,+0x8c} {+0xa0,+0x88} {+0xa0,+0x8c} {0x44,0x48,0x4c,0x50,0x54} ±1.0f …/_gamedata/<island>/(normalmaps\|meshes)/<l>/<x>x<y>.(ctt\|tmc) …/moderate_3rdparty06_01/_gamedata/moderate_3rdparty06_01/ |

Comma/pipe-bearing call spellings (same reason as group t; facts in §2, §6, §7):

- `{0x44,0x48,0x4C,0x50,0x54}`
- `{+0x88,+0x8c}`
- `{+0x88,+0x8c,+0x08,+0x09,+0x0a}`
- `{+0xa0,+0x88}`
- `{+0xa0,+0x8c}`
- `{+0x70,+0x88}`
- `{+0x70,+0x8c}`
- `FUN_1400997c0(param_2,"GridWidth",param_1,0,0)`
- `FUN_1400997c0(param_2,&DAT_14514c4f8,param_1+4,0)`
- `FUN_1400997c0(param_2,"NodeSize",param_1+8,0)`
- `FUN_1400997c0(param_2,"MaterialMapWidth",param_1+0x10,0)`
- `FUN_1400997c0(param_2,"HeightPageBorderTexels",param_1+0x44,0)`
- `int2(0,1)`
- `FUN_141dd53d0(param_1,10,uVar10,uVar9)`
- `FileDb_WriteTag(param_1,"GroundObjects",…)`
- `FileDb_ReadStringField(doc,"FileName",record+0x08)`
- `FUN_140a76b90(doc,"PositionsXZ",record+0x28)`
- `FileDb_WriteTag(param_1,&DAT_145202ba4,…)`
- `FUN_141cf8770(doc,&DAT_1451ea450=…"Indices",cluster+0x10,…)`
- `terrain.fxh:565,568-572`
- `FileDb_WriteTag(…,0x145202ba4,…)`
- `FUN_140098e50(…,4,…)`
- `Downsampled{width,height,map}`
- `(normalmaps|meshes)/<L>/<x>x<y>.(ctt|tmc)`
- `src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:112-165,250`
- `src/IslandEditor.Sequence/IslandPages.cs:167,172-173`
- `src/IslandEditor.Viewer/Terrain/TerrainBuilder.MeshPages.cs:93,184,249`
- `ISLAND-PAGES.md:50,161,210`
- `…/_gamedata/<island>/(normalmaps|meshes)/<L>/<x>x<y>.(ctt|tmc)`
