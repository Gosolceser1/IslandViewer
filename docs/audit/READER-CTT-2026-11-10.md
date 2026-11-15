# `.ctt` / `.tmc` page readers — partial-read audit

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-10. Scope: the island page readers in `src/IslandEditor.Sequence` (`HeightPageReader`,
`MeshPageReader`, `IslandPageInfo`, `IslandDump`) and the decoders they feed
(`HeightPageTerrainDecoder`, `HeightPageTerrain`, `TerrainHeightPages`, `TerrainBuilder.MeshPages`).
`src/` was **not** modified by this audit.

Question asked: what do these readers read *partially*, silently, or not at all — per page kind, per
LOD level, and per field — and which of the pack/unpack formulas are proven rather than inferred.

Every claim below is one of:

* **PROVEN** — a shipped file/field, a `src` file:line, or an exe address + instruction re-read in
  this session;
* **MEASURED** — a population count produced by a run described in §8 (the CSV is the evidence);
* **INFERRED** / **UNKNOWN** — marked, with what was tried.

---

## 0. The one-paragraph answer

There are **52,547 `.ctt` height pages and 26,339 `.tmc` mesh pages** in `Anno 1800/maindata`
(78,886 page files, 301 islands). The current readers open **all 78,886** and none fails: 52,547/52,547
height pages decode with the full 3-band structure, and 26,339/26,339 mesh pages parse. **Zero** page
produces a zero-byte or empty output, and the historical "49,747 empty `_CTT` pages" no longer has a
code path — the wrapper strip, the declared-size check and the XML root make that failure mode
impossible. What *is* partial is narrower and structural: the viewer draws **only the finest mesh
LOD** (all coarser `.tmc` levels are decoded but never drawn), the page readers **never open the
69,658 `tintmaps/*.dds`** (they are DDS, read elsewhere), the mesh reader's cluster filter is a
**literal tag name** the engine does not require, the height decoder has **three silent
neutral-zero / skipped-band paths** that no shipped page exercises but which would report nothing if
one ever did, and the same page is reconstructed **twice** — once with the shipped `csSynthesize`
arithmetic (the field the renderer uses), once with a nearest-neighbour approximation (computed on
load, read only by a diagnostic) — their means 14.4-73.3 raw apart at the same texels.

---

## 1. Population — how many pages, how many parsed, how many empty

MEASURED, full index (no island filter), §8 commands:

| kind | shipped in `maindata` | opened by the page reader | decoded | empty output |
|---|---:|---:|---:|---:|
| height `.ctt` (`normalmaps/<L>/<x>x<y>.ctt`) | **52,547** | 52,547 | **52,547 (0 FAIL)** | **0** |
| mesh `.tmc` (`meshes/<L>/<x>x<y>.tmc`) | **26,339** | 26,339 | **26,339 (0 FAIL)** | **22,838** shipped-empty |
| tint `.dds` (`tintmaps/<L>/<x>x<y>.dds`) | 69,658 | **0** | — | — |
| island map images (`mapimage*`, `gamemapimage*`, `activemapimage*` `.png`/`.dds`) | 2,217 | 0 | — | — |

* 302 islands have a `_gamedata/<island>/` folder; 301 of them hold pages. The one exception,
  `scenario03_l_04_river_01`, ships only the nine map images (no `normalmaps`, `meshes` or
  `tintmaps` folder), so no page reader ever runs for it.
* `storedBytes` is never 0: height pages are 1,879 … 293,386 B, mesh pages 21,615 … 12,132,404 B
  (2.69 GB of mesh pages, 1.0 GB of that vertex payload).
* **Height output is never empty**: every page has `Downsampled` 66 × 66 (4,356 samples, 0 shape
  mismatches in 52,547) and exactly **3 `Deltas` bands, 528² | 264² | 132²** (all 52,547 identical).
  The reconstruction produces 278,784 samples on every page (sampled: 2,101/2,101 pages), and
  `Omissions` is empty on every sampled page — no band is ever dropped.
* **Mesh "empty" means the page is present but every one of its 1,024 clusters declares
  `Vertices`/`Indices` with zero payload** — the shipped placeholder, already classified as a
  `RenderOmission` (`TerrainBuilder.MeshPages.cs:143-155`). It is **22,838 of 26,339** pages
  (86.7 %); 3,501 pages carry geometry.

* **Independent confirmation of the total from a different run.** The 2026-11-08 all-island render
  gate's logs (`%TEMP%\opencode\all-island-logs\*.out.txt`) contain one
  `normals height pages <N> page(s)` line per island; summed over the 302 logs (301 islands, one
  island run twice) they report **52,610 = 52,547 + 63**, and **0** of them contain
  "rejected" — i.e. the viewer's own per-island decode reached the same count and the same zero
  failures on 2026-11-08.

### 1.1 Where the old "49,747 empty pages" figure comes from

`52,547 − 49,747 = 2,800`, and `docs/anno1800/archive/DECODED-ISLANDS-STUDY.md:331-357` records
exactly **2,800 height pages that would not decode** because `FileDBReader` was handed the `_CTT`
wrapper instead of the inner document (its worked example is a page whose header declares
**375,128** bytes). In the current population, 375,128 is precisely the document size of the
**3,250 FileDB-v2 height pages** (36 islands). The count therefore reconciles, and the "all empty"
half of the story is explained by `FileDBReader` writing a 0-byte file on parse failure.

**INFERRED** (count-matched, not set-matched): that the 2,800 undecodable pages are a subset of the
3,250 v2 pages. What is **PROVEN** is that the current pipeline cannot repeat it:

* `IslandPageBytes.DecompressCtt` rejects a file shorter than 8 bytes, a missing `_CTT` magic, and
  a zlib stream whose produced length differs from the declared length
  (`src/IslandEditor.Sequence/IslandPages.cs:319-340`, the equality at `:336`);
* `IslandDump.TryXml` writes no file at all on failure and records the exception text in
  `manifest.xml` instead (`src/IslandEditor.Sequence/IslandDump.cs:160-176`, `:115-124`);
* `FileDbXmlConverter.ToXml` always emits a `<Content>` root, so even a document with no nodes
  produces 19 bytes, not 0 (`src/IslandEditor.Formats/FileDb/FileDbXmlConverter.cs:470-483`).

Measured on the dump path: `--dump-island moderate_3rdparty06_01` wrote **89/89 pages with an
`xml=` attribute and 0 with `error=`**; the 89 XML files are 168,053 … 1,898,259 B, none 0 B
(`%TEMP%\opencode\dump-m3p06\manifest.xml`). Across the sampled 3,154 pages (2,101 height, 1,053
mesh) the smallest XML is 168,053 chars and the smallest leaf-text count is 1,028 — no page converts
to an empty document.

**What still *can* be silent** is a different class — see §6. It is not the 0-byte bug.

---

## 2. Page-kind coverage table (what is opened, what is not)

| page kind | files | reader | header/container read | document fields read | never opened by this reader |
|---|---:|---|---|---|---|
| height `.ctt` levels 0-6 | 34,753 / 11,785 / 3,998 / 1,378 / 507 / 123 / 3 | `HeightPageReader` → `HeightPageTerrainDecoder` | `_CTT`, u32 declared size, zlib (`IslandPages.cs:317-341`) | `Downsampled{width,height,map}`, `Deltas/None{Data{width,height,map}, ScaleFactor, QuantBits}` | nothing in the document (see §3) |
| mesh `.tmc` levels 0-10 | 18,204 / 4,551 / 1,456 / 658 / 310 / 301 / 301 / 273 / 168 / 114 / 3 | `MeshPageReader` | plain FileDB (also accepts `_CTT`, §6.5) | node count of `Meshes/map/None`, `Vertices`, `Indices` bytes (`IslandPages.cs:162-185`) | `Meshes/width`, `Meshes/height` (2 per page, 26,339 pages) |
| mesh `.tmc` ground objects | 280,881 records | `TerrainBuilder.ReadGroundObjects` (not `MeshPageReader`) | — | `ID`, `FileName`, `PositionsXZ`, `RotationsY`, `Coverages` (`TerrainBuilder.MeshPages.cs:180-244`) | — |
| tint `.dds` | 69,658 | `TintAtlas` / `DdsTexture` — **not a page reader** | — | — | whole kind (by design; `.dds` is not a FileDB) |
| island map images | 2,217 | not opened | — | — | whole kind |

Level coverage is complete on both sides — height levels **0-6** and mesh levels **0-10** all exist
and all were decoded by this audit. The deepest levels are rare but real: 633 height pages at level
≥ 4 (3 at level 6, on `colony01_c_01`, `colony03_a03_01`, `moderate_c_01`) and 3 mesh pages at level
10 (same three islands).

There is **no separate arctic / DLC page kind**. The page folders across all eight data roots
(`data/sessions`, `dlc01`, `dlc03` — arctic, `dlc06`, `dlc10`, `dlc11`, `dlc12`, `eoy21`) are exactly
`normalmaps/`, `meshes/`, `tintmaps/` plus the map images; arctic islands are ordinary islands with
the same three folders, and the scan covers them (12,783 entries under `dlc03`). No page file in any
root escapes the `(normalmaps|meshes)/<L>/<x>x<y>.(ctt|tmc)` grammar except the kinds listed above.

FileDB versions, MEASURED (this corrects the single-version assumption in
`docs/anno1800/island/ISLAND-PAGES.md` §3/§5):

| kind | v1 | v2 | v3 |
|---|---:|---:|---:|
| height | 32,050 | 3,250 | 17,247 |
| mesh | 16,438 | 1,809 | 8,092 |

So the v2/v3 top-level scan that `ISLAND-PAGES.md` §5 lists as **NOT EXERCISED** is now exercised on
**30,398 pages** (20,497 height + 9,901 mesh), all with `TopLevelTags = 1`.

---

## 3. Fields the file contains vs fields the reader reads

### 3.1 Height page — complete

Distinct node/attribute names over all 52,547 pages (MEASURED, `pages.ctt.names.tsv`):

```
path  52,547  HeightMap                       attr  52,547  HeightMap/Downsampled @width
path  52,547  HeightMap/Downsampled           attr  52,547  HeightMap/Downsampled @height
path  52,547  HeightMap/Deltas                attr  52,547  HeightMap/Downsampled @map
path 157,641  HeightMap/Deltas/None           attr 157,641  HeightMap/Deltas/None @ScaleFactor
path 157,641  HeightMap/Deltas/None/Data      attr 157,641  HeightMap/Deltas/None/Data @width/height/map
                                              attr 105,094  HeightMap/Deltas/None @QuantBits
```

`157,641 = 3 × 52,547` and `105,094 = 2 × 52,547`: **the third band carries no `QuantBits` in any
page**. The decoder reads every one of these fields and substitutes the engine table for the absent
`QuantBits` (`HeightPageTerrain.cs:186-189`, `:226-238`). There is **no field in a shipped height page
that the decoder does not read**, and no page whose band count differs from 3.

Existing-doc corrections this forces:

* `READER-CTTPAGE.md` §3.6 samples 584 pages; the population is 52,547 and every one confirms the
  same structure. The claims hold, the sample size was 1.1 %.
* `ISLAND-PAGES.md` §1 "all 63 pages = 374,861" is per-island: three document sizes exist
  (374,861 ×32,050; 375,136 ×17,247; 375,128 ×3,250), one per FileDB version.

### 3.2 Mesh page — two structural fields unread, one optional attribute unconsumed

Distinct names over all 26,339 pages (MEASURED, `pages.tmc.names.tsv`):

```
path 26,971,136  Meshes/map/None                                attr 26,971,136  …/None @Vertices, @Indices
path 26,971,136  Meshes/map/None/GroundObjects                   attr 26,971,112  …/None @UsedMaterialBits
path    280,881  Meshes/map/None/GroundObjects/None              attr    280,881  …/GroundObjects/None @{ID, FileName, PositionsXZ, RotationsY, Coverages}
path     26,339  Meshes                                          attr     26,339  Meshes @width, @height
path     26,339  Meshes/map
```

* `26,971,136 = 26,339 × 1,024` exactly: **every** mesh page, empty or not, declares a 32 × 32
  cluster grid. No shipped page has a different cluster count and none has 0 chunk nodes.
* `Meshes/width` and `Meshes/height` are read by nothing in the render path (the engine's reader
  counts `map` children too — `READER-TMC-MESH.md` §6.4/UNKNOWN 5). They are **2 unread fields per
  page, 52,678 attributes total**. Not a defect; the values are redundant with the node count.
* `UsedMaterialBits` is present on 26,971,112 of 26,971,136 clusters — **24 clusters omit it**, which
  is the documented `0xffffffff` "absent" sentinel (`READER-TMC-MESH.md` §6.1). Nothing consumes it;
  its bit meanings are UNKNOWN, which is an accepted gap, not a partial read.
* `GroundObjects` is present (empty) on **every** cluster and carries 280,881 actual records. The
  page reader does not read it; `TerrainBuilder.ReadGroundObjects` does, all five fields. So the kind
  is covered, by a different class than the one the brief names.

### 3.3 The `.ctt` container: our check is stricter than the engine's

PROVEN by re-reading `FUN_141dcf910` this session:

```
0x141dcf95a  CMP EBP,0x8                    ; file length >= 8            (EBP = [RAX+8] at 0x141dcf957)
0x141dcf963  CMP dword ptr [RDI],0x5454435f ; "_CTT"
0x141dcf96b  MOV EDX,[RDI+0x4]              ; declared uncompressed size -> resize(out, EDX) at 0x141dcf977
0x141dcf980  LEA R8,[RDI+0x8]               ; zlib input = magic + 8
0x141dcf997  LEA EAX,[RBP-0x8]              ; input length = filelen - 8
0x141dcf99e  CALL 0x140166520               ; rdsdk inflate
0x141dcf9bd  CALL 0x141dd11e0               ; decode the FileDB document
```

The engine sizes the buffer from the header and inflates into it; it **does not compare the produced
length with the declared one**. Our reader does (`IslandPages.cs:336`) and fails the page when they
differ. That is the right call (it is what makes a truncated page loud), but it is a deliberate
divergence and should be documented where the container is described.

---

## 4. LOD levels — all read, but the drawn mesh is one level only

### 4.1 Height pages: every level is read and used

`TerrainHeightPages.Load` decodes **every** height page of the island, all levels, in parallel
(`src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Load.cs:33-53`), and `TryLocate` walks the
levels **finest first**, falling back to a coarser page for a point the finer level does not ship
(`TerrainHeightPages.Sampling.cs:108-128`). Nothing is dropped: the 52,547-page scan above is the
same decode, and levels 4-6 (633 pages) are read like level 0.

Loss: none on the height side. The viewer's field is denser than the engine's own normal pass needs
(it reconstructs the 528² grid with the shipped `csSynthesize` arithmetic — `HeightPageSynthesis.cs`,
`TerrainHeightPages.Page.cs:51-76`; the engine uploads the `.ctt` bands as a 16-bit mip chain —
`READER-CTTPAGE.md` §3.3). Note that the same load path also builds a second, nearest-neighbour
field that nothing consumes (§6.7).

### 4.2 Mesh pages: all levels decoded, **only the finest drawn**

* `DecodeMeshLevels` loops from `finestLevel` and `break`s at `level > s.finestLevel`
  (`src/IslandEditor.Viewer/Terrain/TerrainBuilder.MeshPages.cs:22-38`) — one drawn level.
* `RecordCoarseRawChunks` then decodes **every** page at `finestLevel + 1` and above
  (`:66`, `:75-118`) but files them as `RawChunks`, "never added to the merged mesh"
  (`:71-73`), consumed only by the shipped-terrain bake
  (`Dx12Viewer.ShippedTerrainBake.cs:395-396`).
* `ChooseFinestLevel` picks the start level from the engine LOD table (`EngineQualitySettings`) when
  that level actually has geometry, else the finest page level that does
  (`TerrainBuilder.Header.cs:54-105`, `HasGeometry` in `TerrainBuilder.PageText.cs:61-97`). On the
  measured island `moderate_3rdparty06_01` the start level is **2** (16 empty L0 pages, 4 empty L1
  pages, 0 vertices in either).

What the viewer loses by drawing one level:

1. **The engine's distance LOD.** The engine selects a coarser page per node at distance; the viewer
   draws the finest level everywhere. That is a cost (triangle count), not a hole.
2. **Geometry that exists only at a coarser level.** If a tile has no triangles at the finest level
   but does at a coarser one, the merged mesh leaves it empty. The build reports this per island
   (`TerrainBuilder.Coverage.cs:24`, "`N with no selected chunk bounds`"); it is not silent.
3. **8 of the 11 mesh levels on the deepest islands.** MEASURED: 3,501 pages carry geometry, of which
   108 are at L0/L1 (85 at L0, 23 at L1 — so L0/L1 are *not* uniformly placeholders, contrary to the
   generalisation in `docs/anno1800/archive/DECODED-ISLANDS-STUDY.md:150`). Every one of those 3,501
   pages is read by some code path; only the finest per island reaches the drawn mesh.
4. **Nothing is skipped as a file**: `RecordCoarseRawChunks` starts at `finest+1`, `HasGeometry` reads
   pages while choosing the level, so all 26,339 `.tmc` files are opened at least once per build.

Also MEASURED: **mesh levels 9 and 10 are entirely empty** (114 and 3 pages, 0 with payload), and 48
L2 + 26 L3 pages are empty. A "empty page" is a shipped state, not a lost one.

---

## 5. Pack / unpack: proven vs inferred

### 5.1 Height value in a mesh vertex — PROVEN

`reference/shaders/1800/data/shaders/include/functions_terrain_internal.fxh:8`:

```hlsl
#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))
```

so `worldY = raw/256 − 128`, i.e. the stored `uint16` is `(worldY + 128) · 256` and raw **32768 is
world 0**. The reader side is proven by the 16-byte stride, re-read this session:

```
141ddf2db  MOV EAX,[RAX]        ; Vertices attribute byte length
141ddf2dd  TEST AL,0xf          ; must be a multiple of 16
141ddf2df  JNZ  (leave empty)   ; else the cluster keeps no vertices
141ddf2e1  MOV EDX,EAX
141ddf2e3  SHR RDX,0x4          ; element count = bytes / 16
141ddf2eb  CALL 0x1400d6c40     ; resize(count)
141ddf2f7  MOV RCX,[R14+0x28]
141ddf2fb  CALL 0x1443d82b0     ; memcpy — no field is interpreted by the reader
```

`NuggetVertexCodec.Decode` applies exactly that (`src/IslandEditor.Core/Data/NuggetVertexCodec.cs:81`,
`:89`). Note the texcoord-v subtlety: the shader's `UNPACK_TEXCOORD_V(low, high) = (low + high·256)·255/65535`
takes **normalised** colour components, so the byte-level equivalent is `(low + high·256)/65535`,
which is what the viewer uses. Both forms agree; the `·255` is a normalisation artefact, not a bug.

### 5.2 Height value in a `.ctt` page — decode and composition both PROVEN, two viewer ports

* PROVEN (`FUN_141dd11e0`, re-read this session):

  ```
  141dd1a65  MOVZX ECX,byte ptr [RAX + RDX*0x1]   ; one stored byte
  141dd1a69  SHL   CX,0x8                         ; -> high half
  141dd1a72  MOV   word ptr [RAX + RDX*0x2],CX    ; 16-bit page texel
  ```

  So `page16 = (uint16)byte << 8` for all three `Deltas` bands; `Downsampled` is already `uint16`.

* PROVEN: the per-band constants are engine `.rdata`, re-read with `ghidra.ps1 const` this session:
  `0x1451fd3b0` = 2048.0f, `0x1451fd3b4` = 1024.0f, `0x1451fd3b8` = 512.0f; `0x1451fd3c8` = 6,
  `0x1451fd3cc` = 7, `0x1451fd3d0` = 8. The third band's `QuantBits` is absent from all 52,547 files,
  so the engine's `8` is the only value that slot can have.

* PROVEN — **the composition is the shipped compute shader**, not a fitted formula.
  `reference/shaders/1800/data/shaders/fx/terrain_compress.fx`:

  ```hlsl
  // :110-128 Dequantize(val, mip): halfRange = 1 << (Q-1);  v = val*255 - halfRange;
  //                                  dequant = v / (ScaleFactor * halfRange)
  // :214-222 csSynthesize:  lo = SampleBicubic(dtID.xy*0.5 - 0.25, cSrc2, cSrc2Size);
  //                         hi = Dequantize(TEXELFETCH2D(cSrc1, dtID.xy, 0).r, cCurrentMip);
  //                         cDstFloat[dtID.xy] = lo + hi;
  ```

  i.e. `level = bicubicHermite(next coarser, x·0.5−0.25) + (byte − 2^(Q−1)) / (ScaleFactor·2^(Q−1))`,
  recursing from the 66² `Downsampled` grid (read as unorm16) up through the three bands. The
  viewer ports this verbatim in `src/IslandEditor.Viewer/Terrain/HeightPageSynthesis.cs:13-42`
  (Hermite `a = −0.5` at `:56-70`, `SampleBicubic` at `:73-91`, mirror-once edges at `:45-53`), and
  `TerrainHeightPages.Page.WorldHeightAt` converts with `h·256 − 128`
  (`TerrainHeightPages.Page.cs:69-76`).

* **A second, cruder reconstruction still exists in the same tree.**
  `HeightPageTerrain.Reconstruct` (`src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:112-165`)
  upsamples **nearest-neighbour** and sums the bands — it is the arithmetic the older
  `READER-CTTPAGE.md` §3.5 called "INFERRED (the GPU's job)". Its `FineSamples` /
  `WorldHeightAt` / `MeshRawAt` have **no viewer consumer** (grep: only
  `SequenceCore --height-page` / `--height-field` in `Program.cs:575-607`), yet
  `TerrainHeightPages.Load` still calls the decoder for every page
  (`TerrainHeightPages.Load.cs:47`), paying a full 528² reconstruction per page.

  Independent check performed here — the same vertices compared against both arithmetics
  (unique world XZ only; a cliff carries several vertices at one XZ and a page has one sample
  there):

  | island | vertices | `Reconstruct` (nearest) mean / max | **`csSynthesize` (shipped) mean / max** |
  |---|---:|---:|---:|
  | `moderate_3rdparty06_01` (128 WS) | 8,344 | 36.1 / 1,077 raw (0.141 / 4.21 WS) | **14.4 / 533 raw (0.056 / 2.08 WS)** |
  | `moderate_c_01` (768 WS) | 682,695 | 73.3 / 2,027 raw (0.286 / 7.92 WS) | **14.9 / 478 raw (0.058 / 1.87 WS)** |

  The shipped arithmetic is 2.5-4.9× closer to the mesh on the same samples, and its error is the
  same on both islands (0.056-0.058 WS) — the quantisation floor. That is the two-method agreement
  the rules ask for: the shader source says what the arithmetic is, the mesh data confirms it.

* INFERRED: `HeightPageTerrain.PageRawZero = 32768` and `RawUnitsPerWorldUnit = 256`
  (`HeightPageTerrain.cs:59,63`) — the page's zero. It is the mesh packing's own zero
  (`(worldY + 128)·256`, 128·256 = 32768), and the cross-check above would be off by 32,768 raw if
  it were wrong; but the constant itself is a viewer literal, not read from the exe.

### 5.3 Normals — kernel PROVEN, gain PROVEN, one normalisation INFERRED

* Kernel, PROVEN from the shipped source
  `reference/shaders/1800/data/shaders/fx/terrain_compress.fx:297-304`:

  ```
  float h0 = TEXELFETCH2D(cSrc1, coord,             0).r;
  float hx = TEXELFETCH2D(cSrc2, coord + int2(1,0), 0).r;
  float hz = TEXELFETCH2D(cSrc3, coord + int2(0,1), 0).r;
  float3 dx = float3(1, (hx - h0) * cNormalScale, 0);
  float3 dz = float3(0, (hz - h0) * cNormalScale, 1);
  float3 n  = normalize(cross(dz, dx));
  ```

  This is a **forward** difference of one texel, and `n.y` is always positive — the viewer's CPU
  evaluation matches it term for term (`TerrainNormals.cs:18-31`,
  `TerrainHeightPages.Sampling.cs:40`).

* Gain, PROVEN (re-read this session in `FUN_141dd4610` and `FUN_141dda370`):

  ```
  0x141dd471f  MOV EDX,0x1              ; EAX = 1
  0x141dd4724  MOV ECX,[RBP+0x10]      ; page mip level k
  0x141dd4727  MOV EAX,EDX
  0x141dd4729  SHL EAX,CL              ; 1 << k
  0x141dd4746  CVTDQ2PS XMM6,XMM6
  0x141dd475c  MULSS XMM6,XMM7         ; (float)(1<<k) * UnitScale  (4th arg)
  0x141dd4867  MOVSS XMM0,[0x14550de70]; 256.0f (const dump: 00 00 80 43)
  0x141dd487a  DIVSS XMM0,XMM6
  0x141dd488e  MOVSS [RSI+0x100],XMM0  ; cNormalScale
  0x141dda52b  MOVSS XMM3,[R14+0xb0]   ; R14 = island -> UnitScale
  0x141dda521  MOV EAX,[R14+0xe8]      ; HeightPageBorderTexels -> 5th arg
  ```

  `cNormalScale = 256 / (2^mip · UnitScale)`. The viewer's `texelsPerWorldUnit` form is equal only if
  `256` is the engine height texture's normalisation, which is **INFERRED**
  (`TerrainHeightPages.Sampling.cs:66-71` says so).

* The normal *page* the engine produces (`TerrainCompress.NormalTexBC5`, `0x1c` =
  BC5_UNORM by DXGI numbering — INFERRED) is not produced by the viewer; the viewer evaluates the
  kernel on the CPU and says so (`TerrainBuilder.Colors.cs:71`). The unpack `b/255·2−1` for the mesh
  vertex normals follows from `GetColor(...).rgb*2-1` in the shader; the BC5 unpack
  (`normalize(sample.xzy*2-1)`) is cited, not re-derived here.

---

## 6. Silent / partial paths that remain

Ranked by how likely they are to hide a real failure. None of them fires on the shipped population;
each is a place where a *future* variant would produce nothing instead of a message.

### 6.1 Height decoder returns 0 for an absent dimension without an omission

`HeightPageTerrainDecoder.ReadInt` returns **0** when the attribute is absent
(`src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:275-283`). A page without
`Downsampled/width` yields `DownsampledWidth = 0`, `Reconstruct` returns an empty array, and `Decode`
returns a `HeightPageTerrain` with `Width = 0` and **`Omissions` empty** (`:248-262`). The caller does
catch it (`TerrainHeightPages.Load.cs:70-79` builds an error string), so the *viewer* reports it —
but the decoder itself violates the project rule that a neutral value must be printed as
`NOT FOUND`/`RenderOmission`. Compare the explicit handling it already has for a missing
`ScaleFactor`/`QuantBits` (`:230-236`).

### 6.2 Height decoder silently drops a band with no declared size

`if (width <= 0 || height <= 0) continue;` (`HeightPageTerrain.cs:216-219`) — a `Deltas` element whose
`Data/width` or `Data/height` is missing or 0 is skipped with **no omission and no error**, and the
page then reconstructs from fewer bands as if that were the file's content. All 157,641 shipped
`Data` nodes carry both fields, so nothing is affected today.

### 6.3 Mesh cluster filter is a literal `None` the engine does not require

`MeshPageReader.Measure` counts nodes whose path is exactly `"Meshes/map/None"`
(`IslandPages.cs:167`) and sums attributes at `"Meshes/map/None/Vertices"` (`:172-173`);
`TerrainBuilder.AppendChunk` / `ReadGroundObjects` / `HasGeometry` / `RecordCoarseRawChunks` use the
same literal (`TerrainBuilder.MeshPages.cs:249,184,93`; `PageText.cs:69`). The engine walks **all**
children of `map` and never compares a name (`READER-TMC-MESH.md` §3, difference 8).

MEASURED: all 26,971,136 shipped cluster nodes are named `None`, so the filter is correct **today**.
If a page ever names its clusters differently, every counter reads 0 chunks / 0 bytes and the page
becomes "empty" with no diagnostic — the exact shape of the bug this audit is looking for.

`colony01_m_06/meshes/0/0x0.tmc` is the known oddity (its name table lacks `Meshes`/`map`,
`READER-TMC-MESH.md` §3.1/UNKNOWN 6). It still parses here (0 FAIL) because the *nodes* are `None`;
only the tag dictionary is short.

### 6.4 `IslandDump` skips a page it cannot resolve, silently

`if (!index.TryFind(page.Path, out RdaFileSystemEntry entry)) { continue; }`
(`src/IslandEditor.Sequence/IslandDump.cs:101-104`). A page listed by `GameIsland` but not resolvable
at read time leaves the dump with **no manifest entry at all** — neither a file nor an `error=`, so a
consumer counting `<Pages>` sees a complete dump. The page count printed at the end only counts what
was found. No shipped page triggers it (89/89 present), but the skip is invisible.

### 6.5 `_CTT` acceptance on `.tmc` is unexercised viewer behaviour

`MeshPageReader.Decode` inflates a `.tmc` that starts with `_CTT` (`IslandPages.cs:113-117`).
MEASURED: **0 of 26,339** mesh pages are wrapped (`docBytes == storedBytes` on every row), and the
engine has no such branch (`READER-TMC-MESH.md` §3.7). Harmless, but it is a second parser for a
format that does not exist, and it is not printed when used.

### 6.6 Gate 1 does not decode a height page, and gate 3 does not assert that pages decoded

`SequenceCore --island-audit` (gate 1) decodes **at most 4 mesh pages per island** — `Take(1)` per
level, budget 4 (`src/IslandEditor.Sequence/IslandGeometryAudit.cs:56`, `:478-495`) — and **no height
page at all** (the file contains no `HeightPageReader` reference). Its "301/301 PASS" is a
grid/metadata result.

The render gate (gate 3) *does* decode every page of every island through
`TerrainHeightPages.Load`, and its 2026-11-08 logs agree with this audit's totals (§1). But its PASS
criteria are exit code, a non-empty PNG, a parsed `report` line and 0 failed invariants
(`docs/audit/ALL-ISLAND-RENDER-2026-11-08.md`) — none of which is "every page decoded". A `.ctt`
that failed to decode would change one island's terrain status line and nothing else the gate reads.

### 6.7 Two reconstructions of the same page, one unused

`TerrainHeightPages.Load` decodes every page through `HeightPageTerrainDecoder.Decode`
(`TerrainHeightPages.Load.cs:47`), which builds the full 528² nearest-neighbour field
`FineSamples` (`HeightPageTerrain.cs:250`). No viewer consumer reads it — the field the renderer and
the normals use is `TerrainHeightPages.Page.Synthesize` (csSynthesize, `TerrainHeightPages.Page.cs:51-60`),
computed lazily. So the load pays ~278,784 samples per page (≈ 14.6 × 10⁹ over the population) for a
field nothing draws, and the tree carries two answers to "what is the height at texel (i,j)" that
differ by 14.4-73.3 raw at the mean (§5.2). Only `SequenceCore --height-page` / `--height-field` read
`FineSamples` (`Program.cs:575-607`).

### 6.8 Documentation that the population contradicts

* `docs/anno1800/island/ISLAND-PAGES.md:50` — "FileDB version 1 in 63/63" is one island; three
  versions exist (§2).
* `ISLAND-PAGES.md:210` — "FileDB v2/v3 top-level scan NOT EXERCISED": 30,398 pages exercise it.
* `ISLAND-PAGES.md:161` — "every page in this island has the same grid, so the size is constant": true
  per island; three document sizes exist across the pool.
* `docs/anno1800/readers/READER-CTTPAGE.md:396` — "584 files" is 1.1 % of the 52,547-page population
  (the structural claims all reproduce on it).
* `docs/anno1800/archive/DECODED-ISLANDS-STUDY.md:150` — "L0 and L1 are placeholders — every
  `<Vertices>` block is empty": 108 L0/L1 pages do carry geometry (85 + 23 of 22,755).

---

## 7. Ranked fix list

| # | fix | file:line | severity | why |
|---:|---|---|---|---|
| 1 | Decode one page per level **per kind** in `--island-audit` (heights included), or add a `--pages-audit` mode that runs the §8 scan | `src/IslandEditor.Sequence/IslandGeometryAudit.cs:56`, `:478-495` | high | gate 1 decodes no `.ctt` and ≤4 `.tmc` per island, so "301/301 PASS" is a grid result; gate 3 decodes the pages but its PASS criteria (exit code, PNG, invariant count) do not include "every page decoded", so a page that failed would only show if it moved the frame |
| 2 | Report an absent/short `Downsampled` field as `NOT FOUND` + `RenderOmission` instead of returning 0 | `src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:275-283`, `:248-262` | high | a page that loses its width/height currently decodes to a 0 × 0 field with no omission |
| 3 | Report a dropped `Deltas` band instead of `continue` | `HeightPageTerrain.cs:216-219` | medium | a band with no declared size vanishes from the reconstruction silently |
| 4 | Stop computing the nearest-neighbour `FineSamples` in the load path, or mark it as diagnostic-only and keep one arithmetic (csSynthesize) per page | `src/IslandEditor.Viewer/Terrain/TerrainHeightPages.Load.cs:47`; `src/IslandEditor.Formats/FileDb/HeightPageTerrain.cs:112-165,250` | medium | two reconstructions of the same data, 14.4-73.3 raw apart at the mean; the one the renderer never reads is the one the loader pays for |
| 5 | Count `map` children by parentship, not by the literal name `None` (measure + render + ground objects + HasGeometry) | `src/IslandEditor.Sequence/IslandPages.cs:167,172-173`; `src/IslandEditor.Viewer/Terrain/TerrainBuilder.MeshPages.cs:93,184,249`; `PageText.cs:69` | medium | the engine never compares names; a renamed child turns a full page into "0 chunks, 0 B" with no message (0 shipped cases today) |
| 6 | Record an unresolvable page in the dump manifest instead of `continue` | `src/IslandEditor.Sequence/IslandDump.cs:101-104` | medium | a missing page currently leaves no trace in `manifest.xml` |
| 7 | Print when the `_CTT` branch is taken for a `.tmc`, or delete it | `src/IslandEditor.Sequence/IslandPages.cs:113-117` | low | not engine behaviour, 0/26,339 shipped, silent when used |
| 8 | Document the deliberate liveness check on the declared size | `IslandPages.cs:336` | low | stricter than `FUN_141dcf910` (which never compares); a future reader must not "fix" it away |
| 9 | Correct the five stale doc statements in §6.8, and re-label `Reconstruct` as the approximation | `ISLAND-PAGES.md:50,161,210`; `READER-CTTPAGE.md:396` (`§3.5` "INFERRED"); `DECODED-ISLANDS-STUDY.md:150`; `TerrainHeightPages.Page.cs:5-11` ("bilinear-sampled") | low | a 63-page or single-version sample is being read as the population, and the old formula is still described as unknown when the shipped shader proves it |
| 10 | Give `HeightPageTerrain.PageRawZero`/`RawUnitsPerWorldUnit` an address or the measured cross-check as their provenance | `HeightPageTerrain.cs:59,63` | low | the constants are right (§5.2) but their comment cites a data address that was not re-read |

No fix is proposed for: `Meshes.width/height` (redundant with the node count, engine does not read
them either), `UsedMaterialBits` (semantics UNKNOWN, present on all but 24 clusters), the tint `.dds`
kind (different reader, out of scope), or the one-level draw (a deliberate, reported decision with
the gap-filler slabs recorded in `TerrainBuilder.MeshPages.cs:29-38`).

---

## 8. What was measured, and on what

* Game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800` — `maindata` only.
* Reader build: `dotnet build src\IslandEditor.Sequence\IslandEditor.Sequence.csproj -c Debug
  -p:Platform=x64 -p:BaseOutputPath=%TEMP%\opencode\build-cttaudit\` — 0 warnings, 0 errors.
* Population scan: `%TEMP%\opencode\cttscan` (temporary harness, links the project's own
  `IslandEditor.Core/Formats/Sequence` assemblies; `src` untouched). It iterates every index entry
  matching `…/_gamedata/<island>/(normalmaps|meshes)/<L>/<x>x<y>.(ctt|tmc)`, decodes it through
  `HeightPageReader`/`MeshPageReader`, then through `FileDbDocument.Read`, and records per page:
  stored bytes, FileDB version, top-level tags, dictionary sizes, `Downsampled` dimensions, band
  count/dimensions/`ScaleFactor`/`QuantBits`, chunk counts, vertex/index bytes, and the XML length
  of the `IslandDump` output. Output: `%TEMP%\opencode\cttscan\pages.csv` (78,886 rows) plus
  `pages.ctt.names.tsv` / `pages.tmc.names.tsv` (node-path and attribute histograms).
* Reconstruction was evaluated on every 25th page of each kind (3,154 pages) — the full 528²
  expansion on all 52,547 would have been ~15 × 10⁹ samples for no additional coverage; the
  structure read (bands, dims, fields) covers all 52,547.
* Height-vs-mesh cross-check: `%TEMP%\opencode\cttscan2` on `moderate_3rdparty06_01` and
  `moderate_c_01` (§5.2). It compares the mesh page's own vertex heights with the page field at the
  same world XZ, for **both** the viewer's nearest-neighbour reconstruction and a copy of the shipped
  `csSynthesize` port (the copy is marked as such in the harness).
* Island dump: `SequenceCore --dump-island "<game>" moderate_3rdparty06_01 %TEMP%\opencode\dump-m3p06`
  → 89 pages, 89 XML, 0 errors, 80 tint textures.
* Population gates run: `SequenceCore --island-audit "<game>" %TEMP%\opencode\cttaudit-island-audit.csv`
  → `islands 301  audited 301  with findings 1  failed 0`, the single finding being the
  `data/sessions/_benchmark/...` fixture with `Terrain/MinMeshLevel` and
  `Terrain/Levels/None/HasMeshArray` absent (expected, audited, not hidden).
* Cross-check of the total against gate 3: the 302 `*.out.txt` logs under
  `%TEMP%\opencode\all-island-logs\` (301 islands, one re-run) sum to 52,610 decoded height pages
  and contain 0 "rejected" (§1).
* Every `src` file cited here was last written on or before 2026-11-09 (checked after the run), so the
  line numbers are stable as of this audit; the viewer tree is being edited by other sessions
  (`IslandCatalog.cs`, `PropModels.cs`, `Dx12Viewer.*`, `TerrainBuilder.HeightSources.cs` changed
  during 2026-11-10), so a later reader should re-check any line that has moved.
* exe checks re-read this session in `ghproj_anim` (`/Anno1800.exe`, base `0x140000000`):
  `0x141dcf950-0x141dcf9ef`, `0x141dd1a60-0x141dd1a7d`, `0x141ddf2d0-0x141ddf2fb`
  (`verify 0x141ddecd0`), `0x141dd4610`/`0x141dd48xx` (`verify`), `0x141dda518-0x141dda53e`
  (`verify 0x141dda370`), `const 0x14550de70 0x1451fd3b0 0x1451fd3b8 0x1451fd3c8 0x1451fd3d0`.

## 9. UNKNOWN

1. **Whether the 2,800 undecodable pages are exactly a subset of the 3,250 v2 pages.** The count
   `52,547 − 49,747 = 2,800` matches and the study's example document size (375,128) is the v2 size,
   but the historical failing file list was not kept, so set membership cannot be checked.
2. **The engine's tolerance for a `.ctt` whose inflate length differs from the declared size.** The
   branch at `0x141dcf9c2` (`CMP byte ptr [R14+0x6c],0`) frees the buffer after the decode; the return
   value of the inflate at `0x141dcf99e` is not compared with `[+4]`. What the engine then does with a
   short buffer was not traced.
3. **`cNormalScale`'s `256.0f` meaning.** The value and the formula are proven; that it normalises
   the 16-bit height texture (rather than, say, a `[0,1]` unorm read) is INFERRED, so the viewer's
   `dh · texelsPerWorldUnit` equivalence is INFERRED with it.
4. **`UsedMaterialBits` bit meanings.** No consumer found (unchanged from `READER-TMC-MESH.md`
   UNKNOWN 2); 24 clusters omit it, which fixes the sentinel but not the meaning.
5. **Why 22,210 of 30,554 vertices on `moderate_3rdparty06_01`'s level-2 page share an XZ with a
   different height** (and 1,139,652 of 1,822,347 on `moderate_c_01`), while no vertex has
   `normal.Y < 0` (the shader's skirt flag). Measured here; not explained. It is why the §5.2
   comparison is restricted to single-valued XZ positions.
6. **The world-space coverage loss from drawing only the finest mesh level, in tiles.** The build
   prints `N with no selected chunk bounds` per island (`TerrainBuilder.Coverage.cs:24`); this audit
   did not run the render gate to total it across 301 islands.
7. **Whether any code path other than `TerrainBuilder` consumes `MeshPage`/`HeightPage` and would
   skip a level.** Only the viewer and `SequenceCore`'s diagnostics were inspected; `Probe.cs`,
   `TerrainBuilder.PageText.cs` and `HeightFieldCheck.cs` were read, and all of them use the same
   literal path filter (fix 4).



