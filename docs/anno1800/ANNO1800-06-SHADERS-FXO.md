# Anno 1800 — Shaders and the `.fxo` effect cache

Game: 1800        Topic: shaders
Status: current
Last verified: 2026-11-08 (newest source)
Supersedes: anno1800/archive/testings/FXO-RENDER-TARGETS.md, anno1800/engine/ENGINE-SHADER-CACHE-HASH3.md,        Superseded by: -
  anno1800/engine/ENGINE-SHADER-CACHE-KEY.md, anno1800/engine/ENGINE-SHADER-FAMILIES.md,
  anno1800/engine/ENGINE-SHADER-RUNTIME-CACHE.md, anno1800/engine/ENGINE-TECHNIQUE-SETS.md,
  anno1800/engine/SHADER-DEFINE-TABLE.md, anno1800/engine/SHADER-SOURCE-MAP.md, anno1800/engine/TERRAIN-DEFINES-RE.md,
  anno1800/readers/READER-FXO.md, anno1800/reference/testings/AGENT-MATSHADER.md,
  anno1800/reference/testings/AUDIT-SHADERS.md, anno1800/reference/testings/RD3D-FXO-SCHEMA.md,
  anno1800/reference/testings/RD3D-PSO-CACHE.md, anno1800/reference/testings/RD3D-SHADERMANAGER.md,
  anno1800/reference/testings/RD3D-SHADERS.md, anno1800/tools/SHADER-DECODE.md
Primary elsewhere: [readers/ENGINE-READERS-CATALOG.md](ANNO1800-23-READERS-CATALOG.md) §2c (precompiled-shader
  RDEF/cbuffer contract), §7.3 (`ParseDefinesString`), §11 (`.fxo` define chunk, `TERRAIN_BAKED_TEX_SIZE` population);
  generated tables in `engine/`: `engine-shader-cache.tsv`, `engine-shader-families.tsv`, `engine-shader-hash3.tsv`,
  `engine-shader-localdefines.tsv`, `engine-shader-runtime-cache.tsv`, `engine-cfg-shaderid.tsv`,
  `engine-cfg-shaderid-vertexformat.tsv` (ShaderID → effect: `ANNO1800-03-CFG-OBJECT-CONFIG.md`)
Ledger rows: none yet — proposed rows in §Z

Labels: **CONFIRMED** (address + instruction, or data counts), **INFERRED**, **OPEN**, **NOT FOUND** — kept as the
sources stated them. Everything is Anno 1800. Viewer-side cites (`src/…`, `Dx12Viewer.cs:…`, `ShaderSource:…`) are
viewer code references as of their source date, may have moved.

## 0. Section map

| old doc § | new § |
|---|---|
| READER-FXO §0, §1, §3a, §4 | §1.1–§1.4 |
| READER-FXO §2 (naming), §5 (unknowns) | §3 (solved), §C, §O |
| READER-FXO §3 (what this replaces) | §1 intro |
| AUDIT-SHADERS §1–§7 | §1.1, §1.5 |
| SHADER-DECODE (research, container, proven output, tool, unlocks) | §1.2, §1.3, §12 |
| RD3D-FXO-SCHEMA §0–§1.2 | §2.1 |
| RD3D-FXO-SCHEMA §2–§4.2 | §2.2 |
| RD3D-FXO-SCHEMA §5.1–§5.4, §6, §9 | §2.3, §O |
| RD3D-FXO-SCHEMA §7, §8, §10 | §2.5, §2.1–§2.2 (function index merged inline) |
| FXO-RENDER-TARGETS (all sections) | §2.4, §C |
| ENGINE-SHADER-CACHE-KEY (shape, hash1, hash2, population, hash3, builder, viewer) | §3.1–§3.3, §1.4 |
| ENGINE-SHADER-CACHE-HASH3 (rule, call chain, MD5, producers, init sites, limits, LocalDefines, result, unblocks) | §3.3, §O |
| ENGINE-SHADER-FAMILIES §1–§8 | §4.1–§4.5 |
| ENGINE-SHADER-RUNTIME-CACHE (all) | §5 |
| SHADER-DEFINE-TABLE §1–§8 | §6.1–§6.5 |
| TERRAIN-DEFINES-RE §0–§7 | §6.6, §O |
| RD3D-SHADERMANAGER §0–§10 | §7.1–§7.6, §O |
| RD3D-SHADERS §0–§10 | §7.7, §7.8, §2.3 (EFormat), §O |
| ENGINE-TECHNIQUE-SETS §1–§6 | §8 |
| RD3D-PSO-CACHE §0–§9 | §9 |
| AGENT-MATSHADER §0–§8 | §10 |
| SHADER-SOURCE-MAP §0–§12 | §11 |

## 1. The shipped compiled shaders — population, container, reader

Sources: `readers/READER-FXO.md` (2026-11-07), `reference/testings/AUDIT-SHADERS.md` (2026-11-02),
`tools/SHADER-DECODE.md` (2026-11-02). Primary for the FileDB framing of the define chunk:
[`readers/ENGINE-READERS-CATALOG.md` §11](ANNO1800-23-READERS-CATALOG.md) (live). The container framing is the
FileDB dialect A of `ANNO1800-01-CONTAINERS-FILEDB.md`.

The game does **not** compile its shipped shaders at run time from `.fx`: the cache ships compiled DXBC, so the viewer
can bind the game's own shaders instead of hand ports (`Shaders/Terrain.hlsl`, `Prop.hlsl`, `Post.hlsl` were copies).

### 1.1 Population (CONFIRMED by data counts)

| measure | value | source |
|---|---:|---|
| `.fxo` entries in the live index (`RdaConsole find "<game>" "data/shaders/cache/*.fxo"`) | **56,832** (all ending `.fxo`) | AUDIT |
| effects decoded / unreadable (`ShaderAudit --catalog`, 91.96 s, catalogue 7,937,486 B, last line `Decoded 56,832 effect(s), 0 unreadable.`) | 56,832 / **0** | AUDIT |
| stored bytes | 9,202,344,272 B (8.57 GiB), all live in `data1.rda` | READER-FXO, DEFINE-TABLE |
| effects with DXBC | **55,104** | both |
| shader nodes | **520,608** (avg 9.16 per effect) | AUDIT (READER-FXO's "329,472 shader records" — §C) |
| bytecode | **6,089,211,620 B (5.671 GiB)**; avg 107,144 B per effect, 11,696 B per node, median 104,076 B; 0 – 732,848 B per effect | AUDIT |
| shaders per effect | 0 – 62 | AUDIT |
| nodes per effect | 40 – 3,263 | AUDIT |
| defines per effect | 22 – 42 (mode 30, 7,218 effects) | AUDIT |
| `.fxo` paths in the stale `filedb_leaves.tsv` | 605,409 (not the live install, §6.1) | READER-FXO |

Patches do not override the cache — every later archive carries 0-byte tombstones:

| archive | `.fxo` records | 0-byte | live |
|---|---:|---:|---:|
| `data1.rda` | 56,832 | 0 | 56,832 |
| `data19.rda` | 48,288 | 48,288 | 0 |
| `data22.rda` | 50,208 | 50,208 | 0 |
| `data24.rda` | 50,688 | 50,688 | 0 |
| `data33.rda` | 0 | 0 | 0 |

So `file.db` (which drops deleted records) resolves every `.fxo` to `data1.rda`.

Stage sets (two-letter prefixes of shader node names):

| stages | effects | % | nodes | bytecode | MiB |
|---|---:|---:|---:|---:|---:|
| `ps,vs` | 48,960 | 86.15 | 394,272 | 4,724,436,244 | 4,505.6 |
| `gs,ps,vs` | 2,784 | 4.90 | 95,712 | 1,061,270,208 | 1,012.1 |
| *(none)* | 1,728 | 3.04 | 0 | 0 | 0.0 |
| `cs` | 1,152 | 2.03 | 4,320 | 22,977,264 | 21.9 |
| `cs,ps,vs` | 864 | 1.52 | 6,528 | 36,878,608 | 35.2 |
| `ds,hs,ps,vs` | 864 | 1.52 | 13,824 | 199,652,832 | 190.4 |
| `cs,ds,hs,ps,vs` | 288 | 0.51 | 3,744 | 28,442,112 | 27.1 |
| `ds,gs,hs,ps,vs` | 96 | 0.17 | 2,112 | 15,492,912 | 14.8 |
| `ps` | 96 | 0.17 | 96 | 61,440 | 0.1 |

75.73 % of nodes (77.59 % of bytecode) are `ps,vs`; no `gs` without `vs`, no tessellation without `ps,vs`.
Shaders per effect: 0→1,728; 1→480; 2→3,744; 3→672; 4→1,056; 5→576; 6→9,216; 7→2,208; 8→6,816; 9→5,088; 10→19,680;
11→2,400; 13→576; 15→96; 16→960; 22→96; 23→96; 56→448; 62→896. Defines per effect: 22→309, 23→1,674, 24→2,613,
25→1,896, 26→3,333, 27→4,299, 28→5,619, 29→6,834, 30→7,218, 31→6,327, 32→5,331, 33→4,338, 34→3,018, 35→2,007,
36→1,116, 37→495, 38→219, 39→102, 40→42, 41→24, 42→18. The `ps`-only effects: 48 at 628 B, 48 at 652 B.

### 1.2 The container — a FileDB v3 `EffectFile` document

Readable with the editor's `FileDbDocument` (version 3 accepted). Tree (SHADER-DECODE):

```
EffectFile
  GlobalDefines/None            [Name, Value]
  LocalDefines/None             [Name]
  Shaders/None                  [Name, Values, Type, Type, NextType, SourceHash, ByteCodeSize, ByteCode]
  RenderStateBlocks/None        [Name]  + States/None [Type, Value]
  SamplerStateBlocks/None       [Name]  + States/None [Type, Value]
  LocalResourceConstants / GlobalResourceConstants
  LocalConstantBuffers / GlobalConstantBuffers / TemplateConstantBuffers
  Techniques/…                  Passes, VertexShader, PixelShader, RenderTargets0..7, StateBlocks, ConstantBuffers
  RootSignature/…               RootSignatureName, RootFlags, TableType, Ranges, Visibility, Register, Space,
                                ShaderRegister, RegisterSpace, ResourceStates
```

`ByteCode` is a DXBC blob; `SourceHash` links it to the source; `ByteCodeSize` its declared length. The define table is
the exact `#define` set of the variant, including `DIRECTX12` / `DIRECTX11` (DX11 and DX12 builds are separate
containers). The engine-side schema (serializer field offsets) is §2.

Byte level (READER-FXO, measured): a flat list of 4-byte-aligned tagged records, LE `u32` tag in the `0x8000` range.

| tag | payload | meaning |
|---|---|---|
| `0x8001` | NUL-terminated ASCII | a name: define or shader entry point |
| `0x8002` | NUL-terminated ASCII or 4 bytes | value of the preceding `0x8001` define (absent for name-only defines, §3.3) |
| `0x8003` | NUL-terminated ASCII | profile / annotation |
| `0x8004` | 16 bytes | four `u32` (meaning: see §2 schema; byte-level label UNKNOWN) |
| `0x8005` | 12 bytes | three `u32` |
| `0x8006` | 12 bytes | 8-byte hash + `u32` (`SourceHash`, INFERRED from §2) |
| `0x8007` | 12 bytes, or the DXBC blob | size pair `u64 + u32` (DX12, `DX_VERSION 120`) / the blob itself (DX11, `DX_VERSION 110`, no `0x8008`) |
| `0x8008` | DXBC blob | compiled shader (DX12) |

The catalog §11 describes the define chunk in dialect-A terms (`tag 0x0001` opens, `0x8001` name, `0x8002` value,
`0x0000` closes). First shader record of the ghost sample at file offset `0x548` (`1348:`):

```
1348: 05 00 00 00 00 00 00 00 01 00 00 00 07 00 00 00
1364: 01 80 00 00 "vsGhost\0" 07 00 00 00
1380: 03 80 00 00 "0.00.00\0" 04 00 00 00
1396: 04 80 00 00 00*16        04 00 00 00
1420: 04 80 00 00 00*16        05 00 00 00
1428: 05 80 00 00 04 00 00 00 00 00 00 00 08 00 00 00
1444: 06 80 00 00 9d d1 39 94 4e 9f ca ca 04 00 00 00
1460: 07 80 00 00 70 30 00 00 00 00 00 00 70 30 00 00
1476: 08 80 00 00 44 58 42 43 …            ("DXBC", 0x3070 = 12,400 B)
```

The reader is **blob-driven**: walk `DXBC` magics (size at `+24`, chunk count at `+28`) and read the entry name
backwards from the blob — works on both versions. DXBC chunks present: `DXBC`, `RDEF`, `ISGN`, `OSGN`, `SHEX`, `STAT`.

### 1.3 The ghost sample (`1322b0ad…_841c580b…_8600c8cb….fxo`, 882,408 B)

Full name `1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8600c8cb1d41881ec04734a0d6ce92c8.fxo`.
`ShaderAudit` (SHADER-DECODE): shaders 62, bytecode 732,848 B, stages gs,ps,vs, defines 25, nodes 2,848; 62/62
disassembled with `fxc`. READER-FXO's earlier byte walk counted 56 DXBC blobs (§C). Entry points `vsGhost`,
`psGhostDepth`, `psGhostSolid`, `gsGhostLines`, `psGhostLines`, `psDiffuseHighlight`, `vsConstructionShadow`, …, in
`ps_5_1`/`vs_5_1`. Defines: `AA_SAMPLES=8`, `DIRECTX12`, `DISABLE_EYE_ADAPTATION=1`, `DS_VERSION=51`, `DX_VERSION=120`,
`FX_VERSION=51`, `GS_VERSION=51`, `HDR_ENABLED`, `HS_VERSION=51`, `MSAA_ENABLED=1`, `PREZ_NORMAL_RT_ENABLED`,
`PS_VERSION=51`, `RD_FX_VERSION=0_131`, `SHADER_AA_SAMPLES=2`, `SHADER_LEAN=1`, `SHADER_QUALITY=1`,
`USE_COMPLEX_LIGHTING`, `VS_VERSION=51`, `ds_max=ds_5_1`, `gs_max=gs_5_1`, `hs_max=hs_5_1`, `ps_max=ps_5_1`,
`vs_max=vs_5_1`, `SKINNING_ENABLED`, `ADJUST_TO_TERRAIN_HEIGHT`. `fxc /dumpbin` on `vsGhost`: `cbGhost { float4
cGhostParam0[4] (0, 64, [unused]); cGhostParam1[4] (64); cGhostParam2[4] (128); cGhostParam3[4] (192) }`, `cbCamera {
cCamPosition (0); cMtxViewProj (336); … }`. 58 distinct entry points in the ghost-only extraction.

### 1.4 Reader, indexer, catalogue (tooling)

- `src/IslandEditor.Formats/Effects/FxoEffect.cs` — `0x8001` → name, `0x8002` → value, `0x8008` + `DXBC` → blob (size
  from DXBC `+24`, cross-checked against `0x8007`).
- `src/IslandEditor.Formats/Effects/FxoCatalog.cs` — scans the cache for entry-point names (O(56,832) on first use;
  cached index `%TEMP%\IslandEditor\fxo-catalog.tsv`). The hash3 rule (§3.3) allows direct lookup for the
  reproducible families; the scan remains the fallback for the rest.
- `python tools/fxo/index_fxo.py dir <cache> <out.tsv>` (extracted tree) / `python tools/fxo/index_fxo.py scan
  <maindata> <regex> <out.tsv>` (stream every `.rda`).
- `SequenceCore --shader-audit <game> <entry...> [--csv <path>]` → define set + RDEF bindings through `DxbcShader`.
- `tools\ShaderAudit` (`EffectFile.Read` → `FileDbDocument`; `--catalog`, `--dump`, `--file`; §12).

Ocean pass contract (`psWaterFFT`, `data1.rda`, 38,888 B of bytecode): `cbCamera` 976 B b0, `cbPerFrame` 752 B b1,
`cbScattering` 112 B b2, `cbShadow` 416 B b3, `cbOceanFFT` 80 B b4, `cbOceanFFTPerCall` 160 B b5, `cbPerContext` 32 B
b6, `cbWater` 64 B b7; textures t0..t19 `cBlueNoiseTex`, `cNoiseTex2`, `cShadowMap`, `cUndiscoveredMask`,
`cCloudBoxDense`, `cCloudBoxSparse`, `cColorBufferCopy`, `cDepthBufferCopy`, `cLargeWaveGradientMap`, `cNoiseTex3D`,
`cPerlinNoiseTex`, `cPhysicalWavesMap0/1`, `cReflectionColorMap`, `cReflectionDepthMap`, `cSkyBoxNight`,
`cSkyRenderTarget`, `cSmallWaveGradientMap`, `cWaterFoamMap`, `cShadowInformation`; samplers s0..s11.
`vsWaterFFT`/`psWaterFFT` ship in **192 variants**, `vsWaterReflection`/`psWaterReflection` in **96**.

Shipped terrain bake (duplicated by the viewer's C# `BakeAlbedo` + `TerrainBakeTargets`): `psBakeSplat` 288 variants
(`cbPerFrame` 752 B b0, `cbTerrainBaking` 256 B b1, 12 resources), `psBakeGritSplat` 288, `psGenerateMip` 288 (4
resources, no cbuffer); `hsBaking` / `dsBaking` / `vsBaking` **NOT FOUND** by that entry-point scan (but listed in a
decoded `terrain_baking` container, §10.4 — see §C).

### 1.5 The five audited dumps (AUDIT, DX11 builds)

`RdaConsole read "<game>" "data/shaders/cache/<name>.fxo" "%TEMP%\shader-audit\fxo\<name>.fxo"` then `ShaderAudit
--file … --dump "%TEMP%\shader-audit\dump\caseN"`. All headers `// Generated by Microsoft (R) HLSL Shader Compiler
10.1`; every blob `DXBC`, no `DXIL` (`Disassembler.IsDxil` routes to `dxc` only on `DXIL`), SM 5.0. "techniques" = count
of `EffectFile/Techniques/None`, one `RenderTargets0` group each.

| # | stages | `.fxo` B | shaders | bytecode | defines | nodes | techniques | dump |
|---|---|---:|---:|---:|---:|---:|---:|---|
| 1 | `cs` | 32,552 | 1 | 1,616 | 28 | 665 | 1 | `dump\case1` |
| 2 | `ps,vs` | 36,088 | 2 | 3,620 | 24 | 701 | 1 | `dump\case3` |
| 3 | `gs,ps,vs` | 79,248 | 7 | 42,856 | 23 | 805 | 3 | `dump\case2` |
| 4 | `ds,hs,ps,vs` | 273,312 | 16 | 199,616 | 27 | 1,580 | 9 | `dump\case4` |
| 5 | `ds,gs,hs,ps,vs` | 214,912 | 22 | 157,016 | 30 | 1,276 | 7 | `dump\case5` |

1. `…_246c6a56c1d595b4a759d1a55070604d_7b0603e4af95a325e740516143073a9e.fxo`: `csBlurUndiscovered` 1,616 B
   `7ecb8ba590b24e1b`, `cs_5_0`; `cUndiscoveredMaskIn` t0 → `cUndiscoveredMaskBlurred` u0; `cbBlurUndiscovered { int4
   cUndiscoveredChunks[1024]; // Size 16384 }`, `dcl_constantbuffer CB0[1024], dynamicIndexed`, `dcl_thread_group 8, 8,
   1`; define `NUM_UNDISCOVERED_BLUR_CHUNK_CONSTANTS = 1024`.
2. `…_4fb6e3b6f677e40945141a6ffbd3c8ad_fbf34061c4c5ff2d17e7a313af09d9db.fxo`: `vsImGui` 1,148 B `e1de897dd48a59ad`,
   `psImGui` 2,472 B `1add9b9b2b75c417`; `cbImGui` (cb0) `cImGuiUseCustomSampling` 0, `cImGuiTextureType` 4,
   `cImGuiChannelMask` 8, `cImGuiMip` 12, `cImGuiSlice` 16, `cImGuiRangeMin` 20, `cImGuiRangeMax` 24; `cPointClampSampler`
   s0, `cLinearClampSampler` s3, `cImGuiTex` t0, `cImGuiTex3D` t1, `cImGuiTexArray` t2.
3. `…_3da8f6fbf20a6753528f2cd9c04d7d5d_a92b4a3731a1ceab44f9cdd5314955bd.fxo`: `vsArrow` 7,492 `0c90beb51a71f643`,
   `gsArrow` 4,732 `dc2412eaeb8cf2f2`, `psArrow` 8,904 `d822abb5efd6377b`, `psArrowOpaque` 7,772 `d1622e11eb9a232a`,
   `vsPointArrow` 7,568 `744fd3820855a270`, `gsPointArrow` 4,672 `406a7b0412ada539`, `psPointArrow` 1,716
   `d5804a7b7a7ab339`; `cbArrow` 96 B: `cArrowColor` 0, `cArrowBackColor` 16, `cArrowStartWS` 32, `cArrowThickness` 44
   (only live field in `gsArrow`), `cArrowEndWS` 48, `cArrowTiling` 60, `cArrowZenithOffsetWS` 64, `cArrowScrollSpeed`
   76, `cArrowIsTwoWay` 80, `cArrowIsTextured` 84, `cArrowIsPointGlow` 88, `cArrowPointCount` 92; geometry shaders also
   bind `cbCamera`.
4. `…_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo` (terrain): `vsTerrain` 12,856
   `de255e7ef5f800df` (×2), `psTerrain` 23,212 `b5626bfb16d6957d`, 17,104 `6b0f134de431be5c`, 23,212
   `e83b32b6fd9baa66`, 17,104 `b094b2588a61408d`, 17,104 `e8ed9e25e2a0866e`, `hsTerrain` 13,168 `29d5637803d8d3f8`,
   `dsTerrain` 12,320 `06e2516f50940c37`, `vsShadow` 9,956 `d7996a565b613eee` (×2), `psShadow` 1,760
   `bf133490244d36a3`, `hsShadow` 14,840 `07acb16344704810`, `dsShadow` 11,132 `9492d9b88157b1c9`,
   `psTerrainNormalsDepth` 1,632 `74521f8dc74ff0df`, `hsTerrainSimple` 1,404 `73d0e0aefb20fcba` — 16 nodes, **14
   distinct source hashes**. `cbTerrainRenderParams` 80 B as `psTerrain` sees it: `cTrnRenderParams` 0, `cTrnUnitScale`
   16, `cSubSurfaceTiling` 20, `cSubSurfaceDistortion` 24, `cSubSurfaceDepth` 28, `cTrnIslandMatrix0` 32,
   `cTrnIslandMatrix1` 48, `cTrnIslandSize` 64, `cTrnHeightPageUVFactor` 72, `cTrnHeightPageUVOffset` 76 (island
   transform = two `float4` + `float2`, not `float4x4`); also binds `cbCamera` (live: `cCamPosition` 0, `cMtxView` 80),
   `cbPerFrame`, `cbPerContext`, `cbShadow`, `cbTerrainNode`.
5. `…_d982ce534a604a1bd6cc942e8a73a2ea_c03456833bcf34747954cfda37056c68.fxo` (build-mode overlays): `vsGridFlash`
   2,708 `33f5b9c384c6f60a`, `psGridFlash` 7,640 `3d11391c333bdc62`, `vsGridHighlight` 2,600 `10bff2a12b800879`,
   `psGridHighlight` 8,376 `c583b2d0c257b05a`, `vsWireLine` 9,924 `e33b64f6a68a3245`, `gsWireLine` 10,588
   `1641e89e16c4ac02`, `psWireLine` 13,944 `4f79a7d8969d6ce3`, `vsRoute` 9,900 `b6bd94840341dcc3`, `gsRoute` 10,924
   `af788ec8d5311770`, `psRoute` 6,868 `5331da1024aa6420`, `vsTerrainLine` 7,040 `e41f364fd3ac7fda`, `hsTerrainLine`
   840 `43862dd6362b30cc`, `dsTerrainLine` 7,204 `86e7feff59349146`, `gsTerrainLine` 4,020 `0544095bf5c4beda`,
   `psTerrainLine` 6,984 `9457ad216fb3169c`, `vsBuildGrid` 2,736 `771e79da757f0469`, `gsBuildGrid` 12,324
   `ba72bed7f158edfd` and 10,800 `bd3fd47d0522ac9e`, `psBuildGrid` 900 `bdfdf28461a21a79`, `vsDecalOutline` 10,576
   `542e3b3940236d71`, `gsDecalOutline` 9,576 `4f46a046d0712aef`, `psDecalOutline` 544 `1ff9204cec7dca4e`.
   `cbMiscBuildGrids` (2,848 B): `cBuildGridInstanceData[128]` 0/2048, `cBuildGridStyles[48]` 2048/768,
   `cBuildGridBorderColor` 2816, `cBuildGridBorderThickness` 2832, `cBuildGridLineThickness` 2836,
   `cBuildGridTexOffset` 2840 (vs keeps instance data + tex offset live; gs keeps styles/border/line).

Per-target census of the 48: `cs_5_0` 1, `ds_5_0` 3, `gs_5_0` 8, `hs_5_0` 4, `ps_5_0` 18, `vs_5_0` 14; 46 distinct
`SourceHash`. Zero-shader check: `…_0149259f6ac9ea4e31a6d42d97e98883_015af8df2b6b6d823c3f762cd93a96c4.fxo` → `0
shader(s), 0 B bytecode, 24 define(s)`, empty `Shaders`/`Techniques`, two global cbuffers, four resource constants,
`SHADER_QUALITY = 0` (explained by §4). Every dump declares `*_max = *_5_0` even without that stage: the define table is
the compiler ceiling; the `stages` column is the content. Artefacts: `%TEMP%\shader-catalog.md`,
`%TEMP%\shader-audit\fxo\` (5 files, 636,112 B), `%TEMP%\shader-audit\dump\case1..case5`, `dump\zero`; binaries
`C:\Users\vadim\AppData\Local\Temp\opencode\build-shaderaudit\x64\Debug\net10.0\ShaderAudit.exe`,
`…\build-seqcore5\x64\Debug\net10.0\SequenceCore.exe`, `…\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe`.
The DXBC/SM 5.0 statement is a 48-blob sample on DX11 builds; DX12 builds carry `*_5_1` (§1.3).

## 2. The effect-document schema (engine side)

Sources: `reference/testings/RD3D-FXO-SCHEMA.md` (2026-11-07; Ghidra 12.2, project
`C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_fxo`, read-only; raw decompiles
`RD3D-FXO-SCHEMA-DECOMPILED.txt`), `archive/testings/FXO-RENDER-TARGETS.md` (2026-11-03, measured on a shipped
document). Function addresses only; no RTTI class names asserted. **Direction:** these are serializers that branch on
`fdb+0x40` (0 = write, non-zero = read); the field tables below are the write path, the read path mirrors it — the
branch was read (CONFIRMED direction-polymorphic for these functions).

### 2.1 The FileDB serialisation framework

`fdb` context (proven in `FUN_141cdd660`, `FUN_141cf2d40`, `FUN_141e2b030`): `+0x40` u8 mode; `+0x48` `u16*` current
chunk type id; `+0x50` per-document string intern table (FNV-1a → `u16`); `+0x58` output byte vector (cursor `+0x70`);
`+0x70` u32 write cursor; `+0x74` u32 attribute counter; `+0x78` i32 nesting depth; `+0x88`/`+0x90` chunk stack.

| addr | signature | meaning |
|---|---|---|
| `0x140098f20` | `FileDb_WriteTag(fdb, char* name)` | open a named chunk |
| `0x140098ec0` | `FileDb_WriteEnd(fdb)` | close chunk |
| `0x14009c350` | `FileDb_SelectChunk(fdb, u16 id)` | select child chunk by id |
| `0x140099350` | `f(fdb, char* name)` | intern + select by name (`..1400993ab`) |
| `0x14009d930` | string attribute (defaulted) | `..14009da53` |
| `0x14009db90` | string attribute, byte-length form (counts UTF-8 chars) | `..14009dc98` |
| `0x140098810` | raw blob attribute by interned id (pads to 8) | `..1400988a5` |
| `0x14009bc00` | raw blob attribute by name | |
| `0x1400997c0` | `u32` attribute | |
| `0x140099680` | `u64` attribute | |
| `0x14009c2d0` | string-table getter → `{i32 len; i32 pad; char* data}` | `..14009c341` |
| `0x1400b1f40` | intern name → `u16` (`0xffffffff` = absent) | `..1400b2098` |
| `0x1400b2ac0` / `0x1400b2b40` | hash-map find / insert | `..1400b2b3f` |
| `0x141c43310` | **enum attribute** name ↔ index | `..141c434b6` |
| `0x140421310` | repeated string attribute | |
| `0x141f11720` | `WriteTag(name)` + slot serialiser `0x141f31e80` | `..141f11792` |

`0x14504cb43` is the shared empty-string literal. `FUN_14009c2d0` walks `chunk_frame[-0x10]` (count `+0x28`, first
`+0x18`, next `+8`, payload `+0x10`, `u16` key at payload `+4`, cursor cached at frame `-8`) — a plain id→string lookup
used by every attribute reader (`FUN_14009d930`, `FUN_14009db90`, `FUN_141db3d40`, `FUN_141e2b030`, `FUN_141d4f340`,
`FUN_141e31310`, …); no schema-name comparison.

**Enum attribute `FUN_141c43310`:** write — if `*field < count` emit `table[*field]` as text, else nothing; read —
`strcmp` loop (`FUN_14004f950`) over `count`, set index. Tables: render-target names `0x145f04be0` (`0x1d` = 29,
`RTT_BACKBUFFER … RTT_UNKNOWN`), pixel formats `0x145f04a70` (`0x2e` = 46, `EFormat`), topology `0x145f04710` (`0x12` =
18, entry 0 `PointList`). So shipped documents store **text** (`RenderTargets0/Predefined = "RTT_DEFAULT"`,
`DynamicColor0 = "R32G32B32A32F"`); 0..28 / 0..45 are engine-side indices.

**Lists** (`FUN_141cf2d40` Techniques, `FUN_141f117a0` Passes, `FUN_141cfa4b0` Shaders, `FUN_141cfab90`/`FUN_141cfb270`
state blocks, `FUN_141cfb950` resource constants, `FUN_141cf2590` defines, `FUN_141cf2660` constant buffers):
`WriteTag(list)`; per element an 8-byte header `(u64)type_id << 32`, the element serialiser, 8 zero bytes; `WriteEnd`.
Read: `FileDb_SelectChunk(fdb, 1)` per element, factory `adapter_vtable[1]`, append to a `std::vector` **in chunk order**.
Adapters (5 slots; shared `0x141f1460` reset, `0x141f1470` next, `0x141f1480`, `0x141f1490` create-for-write):

| adapter | list | factory (slot 1) |
|---|---|---|
| `0x145209500` | Shaders | `0x141e2d1a0` (`..141e2d1f7`, device `vt[0xb8]`; `*plVar1 = obj; param_3[1] += 8;`) |
| `0x145209348` | RenderStateBlocks | `0x141e2d200` |
| `0x145209318` | SamplerStateBlocks | same shape |
| `0x1452093a8` | Techniques | `0x141e2d390` |
| `0x1452093d8` | Passes | `0x141e2d330` |
| `0x1452090c0` | Resource constants | `0x141e2eca0` |
| `0x145209378` | *ConstantBuffers | `0x141cf2660` args |

### 2.2 The tree — `FUN_141cdd660` = `CEffectFile12::Serialize` (`0x141cdd660..0x141cddba1`)

| # | literal | addr | call | field |
|---:|---|---|---|---|
| — | `EffectFile` | `0x1451eacf8` | `FileDb_WriteTag` | root |
| 1 | `GlobalDefines` | `0x1451ec398` | `FUN_141cf2590` | `effect+0x88` |
| 2 | `LocalDefines` | `0x1451ec388` | `FUN_141cf2590` | `effect+0xa0` |
| 3 | `Shaders` | `0x1451ec3c0` | `FUN_141cfa4b0` | — |
| 4 | `RenderStateBlocks` | `0x1451ec3a8` | `FUN_141cfab90` | — |
| 5 | `SamplerStateBlocks` | `0x1451ec3d8` | `FUN_141cfb270` | — |
| 6 | `LocalResourceConstants` | `0x1451ec2b8` | `FUN_141cfb950` | `effect+0x138` |
| 7 | `GlobalResourceConstants` | `0x1451ec340` | `FUN_141cfb950` | `effect+0x120` |
| 8 | `LocalConstantBuffers` | `0x1451ec328` | `FUN_141cddbb0` (kind 0) | `effect+0x108` |
| 9 | `GlobalConstantBuffers` | `0x1451ec370` | `FUN_141cddbb0` (kind 1) | `effect+0xd8` |
| 10 | `TemplateConstantBuffers` | `0x1451ec358` | `FUN_141cddbb0` (kind 2) | `effect+0xf0` |
| 11 | `Techniques` | `0x1451ec3c8` | `FUN_141cf2d40` | — |

Elements: defines `{Name 0x145050348, Value 0x14507044c (default "")}` via `FUN_141db3d40` (`..141db4659`; writer
`0x141cf9bb0`..`141cfa4a3` stride `0x40`, reader `0x141d04810`..`141d04889`; list `0x141cf2590`..`141cf265f`); shaders via
`FUN_141d4e5e0` (`..141d4eddc`) / `FUN_141d2ab10` (`..141d2b323`): `Name`, `Values` (repeated string), `Type`
`0x145058714` (u32), `NextType` `0x145209778` (u32), `SourceHash` `0x1452097a0` (u64) — those four corpus-confirmed,
not re-decompiled — `ByteCodeSize` `0x1451f6e90` (u32) and `ByteCode` `0x1451f6ea0` (blob) verified; Shaders list
`0x141cfa4b0`..`141cfab8c`; state blocks `Name` + `States/*` (`0x1451f8660`) `{Type, Value (4-byte blob)}` via
`FUN_141f31db0` (`..141f31e73`), lists `0x141cfab90`..`141cfb26c`, `0x141cfb270`..`141cfb94c`; resource constants via
`FUN_141e31310` (`..141e31c24`) `{Name, Format (u32 enum, default 0x13 — a resource *view* format), Type (+0x24),
Index (+0x28)}`, list `0x141cfb950`..`141cfbff4`; constant buffers via `0x141cddbb0` (`..141cddc87`) →
`FUN_141cf2660` (`Elements` `0x145209a48`; element serialiser not decompiled); Techniques list
`0x141cf2d40`..`141cf3411`, element `FUN_141d4f340` (`..141d4fcca`, vtable `0x1451f38c0` slot 2).

**Technique** — `FUN_141e30890` (`0x141e30890..0x141e312d5`, base `Serialize`, first statement of `FUN_141d4f340`):
`Name` (via `FUN_140098810`; read mirror via `FUN_14009c2d0` into `obj+0x10`); `VertexLayout` (`0x1451ed5c8`, ref
`0x141e3119a`, string list `obj+0x50`); `Topology` (`0x1451ed540`, ref `0x141e311bc`, enum `obj+0x48`,
`PTR_s_PointList_145f04710`); `RenderTargets0..7` at `obj+0x68`, `+0x90`, `+0xb8`, `+0xe0`, `+0x108`, `+0x130`,
`+0x158`, `+0x180` (stride `0x28`; literals `0x1452096f8` ref `0x141e311cf`, `0x145209708`, `0x145209718`,
`0x145209988`, `0x145209998`, `0x1452099a8`, `0x1452099b8`, `0x145209950` ref `0x141e31269`); then `Passes`
(`0x145209960`, tail-call `0x141e312a0` to `FUN_141f117a0`, `..141f11e71`). `FUN_141d4f340` adds `RootSignatureName`
(`0x1451f8570`) and `RootSignature` (`0x1451ed580`, chunk `0x141d73b60`..`141d73bde`, serialiser `FUN_141d643b0`
`..141d64d57`: `TemplateName` `0x1451f8d50`, `RootFlags` `0x1451f8d78`, `Parameters/*`, `ContainsGlobalDescTable`
`0x1451f8d88`; per-parameter `TableType`, `Ranges`, `Visibility`, `Register`, `Space`, `ShaderRegister`,
`RegisterSpace`, `ResourceStates` from the corpus only). `0x141e312e0` (`..141e3130a`) tests
`(*vector@obj+0x30)[0]->field_0xe8 != 0` (has root signature), result feeds `0x141d63bc0`.

**Pass** — `FUN_141e2b030` (`0x141e2b030..0x141e2bdb4`, vtable `0x1451f3a68` slot 10): `Name`; six stage chunks from the
table at `0x145209650` (base `0x145209358 + 0x2f8`, slot `pass+0x2f8 + i*8`): `VertexShader` `0x145209968`,
`HullShader` `0x145209978`, `DomainShader` `0x145209a08`, `GeometryShader` `0x145209a18`, `PixelShader` `0x145209a28`,
`ComputeShader` `0x145209a38`, each `{Name, PrecompiledShaderFileName 0x145209758, NextType, UniformParameterValues
0x145209788, SourceHash}` (DX11: `PrecompiledBinaryFileName` `0x145209728`), object built by `FUN_141cdd080`;
`StateBlocks` with `StateBlockName0..7` (table `0x145209560`: `0x1452099c8`, `0x1452099d8`, `0x1452099e8`,
`0x1452099f8`, `0x145209a88`, `0x145209a98`, `0x145209aa8`, `0x145209ab8`); the device PSO object at `pass+0x328`
(vtable slot 5, created by `(*DAT_1462bc728)[0xa0]`; class **NOT FOUND**).

### 2.3 `RenderTargetsN` — a closed 40-byte slot (`FUN_141f31e80`, `0x141f31e80..0x141f32027`)

```c
FUN_141c43310(fdb, "Type", slot+0, &PTR_s_RTT_BACKBUFFER_145f04be0, 0x1d);   /* Type itself via the RTT table */
if (slot[0] == 1) { FUN_141c43310(fdb, "Predefined", slot+1, RTT table, 0x1d); return; }
if (slot[0] == 2) { DynamicColor0..7 (slot+1..+8), DynamicDepth (slot+9) via &PTR_s_UNKNOWN_145f04a70, 0x2e }
```

Instructions: `141f31e8d MOV dword ptr [RSP+0x20],0x1d`, `141f31e95 MOV R8,RDX`, `141f31e98 LEA R9,[0x145f04be0]`,
`141f31e9f LEA RDX,[0x145058714]`, `141f31ea9 CALL 0x141c43310`, `141f31eae MOV EAX,[RBX] / CMP EAX,0x1`. Slot: `+0x00`
`Type` (0 unset, 1 Predefined, 2 Dynamic; written as the RTT name at that index, so a predefined slot reads `Type =
"RTT_DEFAULT"` + `Predefined = "RTT_…"` — consumers should decide by which of `Predefined` / `DynamicColor0` exists);
`+0x04` `Predefined` or `DynamicColor0`; `+0x08`..`+0x20` `DynamicColor1..7`; `+0x24` `DynamicDepth` (engine accepts
`1..4` = `D16`, `D24S8`, `D32FS8`, `D32F`). Literals `Predefined` `0x145209a58`, `DynamicColor0` `0x145209a68`,
`DynamicColor1` `0x145209a78`, `DynamicColor6` `0x145209ac8`; call sites `0x141f31ef7` (DynamicColor0), `0x141f31f19`,
`0x141f31f3b`, `0x141f31f5d`, `0x141f31f7f`, `0x141f31fa1`, `0x141f31fc3`, `0x141f31fe5` (DynamicColor7), `0x141f32007`
(DynamicDepth). Exactly 11 enum calls, no other writer: **no size, mip, sample, clear or load-op field exists**
(CONFIRMED; `AA_SAMPLES`/`MSAA_ENABLED` are only global defines). `0x141f11720` is the only caller of `0x141f31e80` and is
called only by `0x141e30890`.

`RTT_*` index (table `0x145f04be0`): 0 `RTT_BACKBUFFER`, 1 `RTT_DEFAULT`, 2 (name not dumped), 3 `RTT_NORMALS`, 4
`RTT_SHADOW`, 5 `RTT_REFLECTION`, 6 `RTT_SSR`, 7 `RTT_OVERDRAW`, 8 `RTT_DEFAULT_DEPTH_COPY`, 9 `RTT_POST_INTERMEDIATE`, 10
`RTT_SSR_BLUR`, 11 `RTT_SKY_CUBEMAP`, 12 `RTT_PHYSICAL_WAVES_COLOR_0`, 13 `RTT_PHYSICAL_WAVES_COLOR_1`, 14
`RTT_WATER_REFLECTION`, 15 `RTT_WATER_PARTICLES`, 16 `RTT_FOAM_PARTICLES`, 17 `RTT_TERRAIN_BAKE`, 18
`RTT_TERRAIN_GRIT_BAKE`, 19 `RTT_TERRAIN_BAKE_COMPRESS`, 20 `RTT_PROP_VISIBILITY_MAP_BLURRED`, 21
`RTT_PROP_DENSITY_MAP`, 22 `RTT_PROP_DENSITY_MAP_BLURRED`, 23 `RTT_SCATTERING_VOLUMES`, 24
`RTT_SCATTERING_VOLUMES_DEPTH`, 25 `RTT_UNDERWATER_BUILDER`, 26 `RTT_EQUIRECTANGULAR_COLOR`, 27 `RTT_GI_SAMPLE`, 28
`RTT_UNKNOWN`. Every index uses the same path `EffectFile/Techniques/<n>/RenderTargets<i>/Predefined` (`<i>` = MRT slot)
and stores no format.

`EFormat` (46 entries at `0x145f04a70`; pool `0x1451e8d80..0x1451e9355`, engine order, not DXGI):

| idx | name | addr | idx | name | addr |
|---:|---|---|---:|---|---|
| 0 | `UNKNOWN` | `0x145096778` | 23 | `R32G32F` | `0x1451e9250` |
| 1 | `D16` | `0x1451e8da4` | 24 | `R32G32_UINT` | `0x1451e9270` |
| 2 | `D24S8` | `0x1451e8dbc` | 25 | `R32G32B32F` | `0x1451e9260` |
| 3 | `D32FS8` | `0x1451e8db4` | 26 | `R32G32B32_UINT` | `0x1451e9290` |
| 4 | `D32F` | `0x1451e8dd4` | 27 | `R16G16B16A16F` | `0x1451e9280` |
| 5 | `R8G8B8X8` | `0x1451e8dc8` | 28 | `R16G16B16A16_UINT` | `0x1451e92b0` |
| 6 | `R8G8B8A8` | `0x1451e8df8` | 29 | `R32G32B32A32F` | `0x1451e92a0` |
| 7 | `RF_R8G8B8A8_SNORM` | `0x1451e8de0` | 30 | `R32G32B32A32_UINT` | `0x1451e92d8` |
| 8 | `R8G8B8A8_SRGB` | `0x1451e8e18` | 31 | `R10G10B10A2` | `0x1451e92c8` |
| 9 | `B8G8R8A8` | `0x1451e8e08` | 32 | `R11G11B10F` | `0x1451e92f0` |
| 10 | `A8` | `0x1451e8e2c` | 33 | `BC1` | `0x1451e92ec` |
| 11 | `R8` | `0x1451e8e28` | 34 | `BC1_SRGB` | `0x1451e9300` |
| 12 | `R8G8` | `0x1451e91f8` | 35 | `BC2` | `0x1451e92fc` |
| 13 | `R8G8B8` | `0x1451e91f0` | 36 | `BC2_SRGB` | `0x1451e9310` |
| 14 | `R5G6B5` | `0x1451e9208` | 37 | `BC3` | `0x1451e930c` |
| 15 | `R24X8` | `0x1451e9200` | 38 | `BC3_SRGB` | `0x1451e9320` |
| 16 | `R8_UINT` | `0x1451e9218` | 39 | `BC4` | `0x1451e931c` |
| 17 | `R16` | `0x1451e9210` | 40 | `BC5` | `0x1451e9340` |
| 18 | `R16F` | `0x1451e922c` | 41 | `BC6H_UNSIGNED` | `0x1451e9330` |
| 19 | `R16_UINT` | `0x1451e9220` | 42 | `BC6H_SIGNED` | `0x1451e9348` |
| 20 | `R32F` | `0x1451e9244` | 43 | `BC7` | `0x1451e9344` |
| 21 | `R32_UINT` | `0x1451e9238` | 44 | `BC7_SRGB` | `0x1451e9018` |
| 22 | `R16G16F` | `0x1451e9258` | 45 | `NULL` | `0x1451e900c` |

**The `.fx` source parser is a different function:** `FUN_141ce8a10` also references the RTT table (`0x141ce8b68`) and
`EFormat` table (`0x141ce8bab`) and emits the source-grammar errors ("Too many RT formats specified!", "Unknown render
target type '%s'!", …); its only caller `FUN_141ce86d0` (call `0x141ce88e5`) parses the text tokens `Topology`
(`0x141ce8756`, `0x141ce8867`), `VertexLayout` (`0x141ce8972`), `RootSignature` (`0x141ce890a`). The comma-separated
form (`"R32G32B32A32F, D32F"`) belongs to `.fx`; do not apply it to `.fxo` nodes.

### 2.4 Measured on a shipped document (`FXO-RENDER-TARGETS.md`)

`--extract <game> "data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_841c580b28ff881fc755537f46559adc_8600c8cb1d41881ec04734a0d6ce92c8.fxo"
big.fxo` → 882,408 B. Every technique has 8 slots (`EffectFile/Techniques/None/RenderTargets0 [Type(11), Predefined(11)]`,
`RenderTargets1..7 [Type(14)]`); node 0 `Type = RTT_DEFAULT`, `Predefined = RTT_DEFAULT`; node 3 `Predefined =
RTT_SHADOW` (len 10). All 38 attribute names in that document: `BindGlobalDescriptorTable ByteCode ByteCodeSize
ContainsGlobalDescTable Count Dimension Name NextType None NumGlobalConstantsCB NumGlobalConstantsSR Predefined Qualifier
RangeCount RangeIndex RangeOffset Ranges Register RegisterSpace ResourceBindFlag ResourceStates RootFlags
RootSignatureName ShaderRegister Shared Size SourceHash Space StateBlockName0 TableIndex TableOffset TableType Topology
Type UniformParameterValues Value Values Visibility` — no `Format`, `Width`, `Height`, `Sample`, `Mip` or `Clear`
(`Size` belongs to `Constants/Desc`). Ruled out as format sources: the `.fxo` (predefined slots), a `rendertarget*.xml`
(no shipped path contains `rendertarget`, `render_target`, `RTT_` or `targets.xml`), an exe descriptor table
(`RD3D-TARGETS.md`). Formats of predefined targets come from the PSO cache (`RTVFormats[8]` / `DSVFormat`, §9) and the
per-pass setup `CEffectFilePass12::SetupRenderTargetFormats` `0x141d4c010` / pass binder `0x141cdd150` family
(→ `ANNO1800-16-RENDERER-CORE.md`); size/mips/samples come from the render-target manager (`Resize` `0x144221a60` passes
`6, 3` + w,h; `CreateDynamic` `0x144221e50` takes the `EFormat` from its caller — another agent's decompile, not
re-verified). Tooling fix: `--doc-attrs` used `FileDbDocument.Attributes(path)`, blind to repeated element names (every
item is `None`); it now walks `Nodes()` matching `node.Path`. Reproduce: `--extract <game> "<fxo path>" big.fxo`;
`--doc-tree big.fxo`; `--doc-attrs big.fxo "EffectFile/Techniques/None/RenderTargets0"`.

### 2.5 Technique / pass numbering

`N` in `BeginTechnique(effect, N)` is the **0-based ordinal** of the technique chunk inside `EffectFile/Techniques`;
the pass index is the ordinal inside `Passes` (factories append in chunk order, element selected by the type id in the
record header — CONFIRMED). The technique `Name` is what code keys on elsewhere (`FUN_141d4f340` compares it). The
`BeginTechnique` API function itself is **NOT FOUND** by this source (no literal); the shader-manager doc names
`FUN_141cdd150` as BeginTechnique (§7, §10.1).

Recipe: decode FileDB v3 → for each technique read `RenderTargets0..7`; `Predefined` → identity only (format from the
engine); `DynamicColor0` → `DynamicColor0..7` + `DynamicDepth` are the formats in MRT order; `Passes/<p>/<Stage>Shader`
gives entry `Name`, `SourceHash` → `Shaders/*/ByteCode`, `StateBlocks/StateBlockName0..7` → `RenderStateBlocks/*` /
`SamplerStateBlocks/*`.

## 3. The cache filename — `<hash1>_<hash2>_<hash3>.fxo`

Sources: `engine/ENGINE-SHADER-CACHE-KEY.md`, `engine/ENGINE-SHADER-CACHE-HASH3.md` (both 2026-11-08). Per-container
evidence: [`engine/engine-shader-hash3.tsv`](engine/engine-shader-hash3.tsv) (exact hashed text per row + one summary
row per unreproduced family), [`engine/engine-shader-localdefines.tsv`](engine/engine-shader-localdefines.tsv) (family
list + per-define conditions), [`engine/engine-shader-cache.tsv`](engine/engine-shader-cache.tsv). Not pasted.

Shape: `data/shaders/cache/<hash1>_<hash2>_<hash3>.fxo`, three 32-hex (128-bit) values. **CONFIRMED** on the shipped
set (56,832 names).

### 3.1 hash1 — a constant salt (CONFIRMED by data; input NOT FOUND)

`1322b0adf14ac311be950389d1a13dc9` in **all 56,832** shipped containers and in 81/81 runtime-cache files (§5). Read by
`FUN_141e99d80` from the `std::string` at `*(manager+0x48)+0x50`. Its input string is **NOT FOUND**: not the MD5 of
22 candidate strings (`Anno1800`, `rd3d`, `shader`, `0_131`, `18.4.1412158.165273`, the build timestamp, the cache
paths, …) in UTF-8, UTF-8-BOM, UTF-16LE, UTF-16BE, UTF-16 or UTF-32 — 132 digests, no match. Treat as a hardcoded
salt; not needed to reproduce hash3.

### 3.2 hash2 — MD5 of the shipped `.fx` bytes (CONFIRMED by data, 96.96%)

`hash2 = MD5(bytes of data/shaders/fx/<effect>.fx)` over the shipped bytes, not preprocessed text. Code: the hash2
source-registry lookup is `0x141e99e77 CALL FUN_141e99a50` (name + extension); `FUN_140088a30(..., 1)` combines the path
object's `+0x68` and `+0x88` (INFERRED: file name and extension) — the key behaves as `<stem>.fx`.

| effect | MD5 of the shipped `.fx` | matches the `.fxo` name |
|---|---|---|
| `water_ocean.fx` | `4578c4338e4d8a81d2437cd62a159839` | yes |
| `terrain_baking.fx` | `c157893f0d9d77dfcc568379919ef096` | yes |
| `water_reflection.fx` | `7b84ffb77acaa70fd852c156913a8f00` | yes |
| `ghost.fx` | `841c580b28ff881fc755537f46559adc` | yes |
| `phoenix_gui.fx` | `e1c0cff2adaf8a9c7b202f290dab22c0` | runtime cache only (§5) |

Whole population:

| item | value |
|---|---:|
| shipped `.fx` sources | **89** |
| shipped `.fxo` containers | **56,832** |
| distinct `hash1` | **1** |
| distinct `hash2` | **98** |
| `hash2` equal to a shipped `.fx` MD5 | **80** |
| containers covered by those 80 | **55,104 (96.96%)** |
| `.fx` with no container | **9**: `eye_adaptation`, `local_update_mask_blur`, `misc_cubic2equi`, `model_impostor`, `model_vertex_anim`, `model_video`, `phoenix_gui`, `prop_impostor`, `prop_pebble` |
| containers with no shipped `.fx` of that MD5 | **1,728 (3.04%)** = 18 families × 96 — the bytecode-less families (§4) |

A normalisation test over all 89 sources (raw, comments stripped, whitespace runs collapsed, both, lowercase, CR
removed) produced **none** of the 18 unknown hashes. Whether they come from an unshipped source revision or a different
build input is **OPEN** (§4 classifies them by content instead). The largest family is `model_pbr.fx` with **19,488**
containers. A compiled family (`copy`) has DXBC in all 96, sizes 35,008–36,152 B; the 18 bytecode-less families are
1,976–30,408 B with zero DXBC and zero entry points.

### 3.3 hash3 — `MD5(stem|variant|GlobalDefines|LocalDefines)` (CONFIRMED: code + 8,736 containers)

```
hash3 = MD5( stem + "|" + variant + "|" + GlobalDefines + "|" + LocalDefines )
```

| term | value | where it comes from |
|---|---|---|
| `stem` | source file name without directory and extension (`copy` for `data/shaders/fx/copy.fx`) | `EffectFile+0x08` (path); the code takes the path object's `+0x68` member (`FUN_140088a30(..., 0)`); the data confirms it is the stem on every reproduced row (CONFIRMED by data, not by a producer trace) |
| `variant` | optional, **empty** on every reproduced row | 5th argument of `FindTechniqueSetByName` (`0x141e9b9b0`) → `EffectFile+0xb8` |
| `GlobalDefines` | every engine define in `.fxo` define-table order, `NAME=VALUE`, joined by `;`; a name-only define is written `NAME=` | `EffectFile+0x88` ← `*(CShaderManager+0x58)+8` |
| `LocalDefines` | caller-supplied, same spelling | `EffectFile+0xa0` ← parameter 4 of `FindTechniqueSetByName` |

No trailing `;`; the text always contains three `|`, so with an empty `LocalDefines` it ends with `|`. The decisive
detail earlier attempts missed: **name-only defines** (`DIRECTX11`, `HDR_ENABLED`, `USE_COMPLEX_LIGHTING`,
`DISABLE_GLOBAL_ILLUMINATION`, …) participate as `NAME=` even though the `.fxo` has no `0x8002` value record for them;
and the empty fourth field.

Example (first `copy` container, `hash3 = 06ab586bc665bf862990bd0926853f2b`):

```
copy||AA_SAMPLES=8;DIRECTX11=;DISABLE_EYE_ADAPTATION=1;DS_VERSION=50;DX_VERSION=110;FX_VERSION=50;GS_VERSION=50;HDR_ENABLED=;HS_VERSION=50;MSAA_ENABLED=1;PREZ_NORMAL_RT_ENABLED=;PS_VERSION=50;RD_FX_VERSION=0_131;SHADER_AA_SAMPLES=4;SHADER_LEAN=1;SHADER_QUALITY=2;USE_COMPLEX_LIGHTING=;VS_VERSION=50;ds_max=ds_5_0;gs_max=gs_5_0;hs_max=hs_5_0;ps_max=ps_5_0;vs_max=vs_5_0|
```

#### Call chain (instruction evidence)

```
FUN_141e9c410 / FUN_141e9ca70      load / build one effect
  └─ FUN_141e99d80  0x141e99d80    builds "<hash1>_<hash2>_<hash3>"
       ├─ 0x141e99e77  CALL FUN_141e99a50   hash2 (source registry lookup, name+extension)
       ├─ 0x141e99eaf  CALL FUN_141e99c20   hash3
       └─ 0x141e99ef3  LEA RDX,[0x14520b850]  "%hs_%hs_%hs"   (UTF-16)
          0x141e99efa  CALL FUN_140052fe0    format
   caller FUN_141e9c410 appends ".fxo" with "%ls%ls%ls" (0x14520b970, 0x14520b868)

FUN_141e99c20  hash3 producer (returns hex string)
  0x141e99c68  LEA R9,[RDX+0xa0]      arg4 = EffectFile+0xa0  (LocalDefines)
  0x141e99c6f  LEA R8,[RDX+0x88]      arg3 = EffectFile+0x88  (GlobalDefines)
  0x141e99c7d  LEA RCX,[RAX+0x8]      arg1 = EffectFile+0x08  (name/path)
  0x141e99c8b  CALL FUN_141db4be0     compose the text
  0x141e99c9a  CALL FUN_140091b10     MD5(text) -> 32 hex chars

FUN_141db4be0  composes the hashed text (std::string append)
  0x141db4c16  CALL FUN_1400883d0     build path object from EffectFile+0x08
  0x141db4c28  CALL FUN_140088a30     path's file-name member (+0x68, flag 0) — the stem
  0x141db4caf  CALL [0x144ec9408]     CP_UTF8 size query (8 args, INFERRED WideCharToMultiByte)
  0x141db4d5c  CALL [0x144ec9408]     CP_UTF8 conversion
  0x141db4d7c  CALL FUN_14004f460     append the UTF-8 stem
  0x141db4dd8  LEA RDX,[0x1450ca1f8]  "|"   0x141db4de2 append
  0x141db4dfc  CALL FUN_14004f460     append effect+0xb8 (variant)
  0x141db4e07  LEA RDX,[0x1450ca1f8]  "|"   0x141db4e11 append
  0x141db4e4b  LEA RDX,[0x1451eb9d0]  ";"  (between global defines)
  0x141db4e7d  LEA RDX,[0x14506c774]  "="  (name/value)
  0x141db4ed0  LEA RDX,[0x1450ca1f8]  "|"  (before local defines)
  0x141db4f0d  LEA RDX,[0x1451eb9d0]  ";"   0x141db4f3f  LEA RDX,[0x14506c774] "="

FUN_140091b10  MD5 wrapper: MD5 object vtable 0x145050ad8, size 0x70; string size 0x140091b46 MOV R12D,[RDX+0x10]
  0x140091bf5  CALL 0x144416a40   MD5_Init
  0x140091c08  CALL 0x144416a90   MD5_Update(obj, data, size)
  0x140091c35  CALL 0x1444168e0   MD5_Final -> 16 bytes
  0x140091c89  CALL 0x140091d70   digest -> 32 lowercase hex
```

#### The MD5 implementation (plain RFC 1321; `hashlib.md5` reproduces every value)

| role | address | instruction evidence |
|---|---|---|
| `MD5_Init` | `0x144416a40` (leaf, no `.pdata`) | `0x144416a61 MOV dword [RCX],0x67452301`; `a67 +4 0xefcdab89`; `a6e +8 0x98badcfe`; `a75 +0xc 0x10325476`; zeroes `+0x10..+0x50`, `+0x58 = 0` |
| `MD5_Update` | `0x144416a90` | 64-bit bit counter `+0x10`/`+0x14` (`144416abc MOV EAX,[RCX+0x10]`, `144416ac2 LEA EDX,[RAX+R8*8]`), 64-byte blocks, tail copy into `+0x18` |
| `MD5_Final` | `0x1444168e0` | `144416902 MOV byte [RBX+RDI],0x80`, pad to `0x38`, 8-byte length, transform `0x144416bb0/0x144416bd4` |
| transform | `0x144416bd4`..`0x144417627` | K table: `0x144416c68 ADD EAX,0xd76aa478` (K[0]) |
| hex encode | `0x140091d70` | `0x140091dcc..0x140091e02`: nibble `+0x30` for 0–9, `+0x57` for 10–15 |

The nine MD5/SHA-1 init sites from the byte search — only `0x144416a63/0x144416a6a` is on the shader-cache path:

| pair | owning code | kind |
|---|---|---|
| `0x14403ae8f/0x14403ae96` | `FUN_14403ac40` (constructor, hash object at `+0xd0`) | MD5 |
| `0x144044d39/0x144044d40` | `FUN_144044ca0` (constructor, hash object at `+0xc8`) | MD5 |
| `0x1440457f9/0x144045800` | leaf `0x144045f0` (`[RCX+0xc8]`) | MD5 |
| `0x144416a63/0x144416a6a` | **`MD5_Init 0x144416a40`** | **MD5 — shader-cache hash3** |
| `0x14487a2ab/0x14487a2b3`, `0x14487a38b/0x14487a393`, `0x14487a4e3/0x14487a4eb` | `FUN_14487a210` | SHA-1 (5th IV `0xc3d2e1f0`) |
| `0x1448bae92/0x1448bae9e` | `FUN_1448bad20` (fragment `0x1448bad43`) | SHA-1 |
| `0x144af4493/0x144af449a` | `FUN_144af42e0` | SHA-1 |

#### The producer of the two define vectors — `rd3d::CShaderManager::FindTechniqueSetByName` `0x141e9b9b0`

```
0x141e9ba22  CALL FUN_141e9b890      path normaliser
0x141e9bc64  LEA RCX,[RBX+0x8]       EffectFile+0x08 = name/path
0x141e9bc11  MOV RDX,[RSI+0x58]      CShaderManager+0x58
0x141e9bc23  MOV R8,[RDX+0x8]        -> GlobalDefines vector
0x141e9bc4c  CALL FUN_141f2a370      copy of parameter 4 -> LocalDefines vector
0x141e9bc8b  LEA RCX,[RBX+0x88]      EffectFile+0x88 = GlobalDefines
0x141e9bcab  LEA RCX,[RBX+0xa0]      EffectFile+0xa0 = LocalDefines
0x141e9bcc6  CALL FUN_141cfe320      store the vector
0x141e9bcf0  CALL FUN_14004f350      EffectFile+0xb8 = parameter 5 (variant)
```

The field names are the engine's own: the EffectFile serializer `FUN_141cdd660` reads/writes `"GlobalDefines"` into
`+0x88` (`0x141cf2590` call, string `0x1451ec398`) and `"LocalDefines"` into `+0xa0` (string `0x1451ec388`). In the
`.fxo` the local table is the first define run after the global table.

#### LocalDefines producer 1 — terrain technique sets, `RegisterTerrainTechnique` `0x141da5990`

```
0x141da625d  LEA RDX,[0x1451f56f0]   path table: terrain.fx, terrain_arctic.fx, terrain_africa.fx
0x141da6296  LEA R9,[RBP-0x40]       parameter 4 = the vector
0x141da62a5  CALL 0x141e9b9b0        FindTechniqueSetByName
```

| # | define | condition | evidence |
|---:|---|---|---|
| 1 | `TERRAIN_BAKED_TEX_SIZE` `512` | always (initialiser) | `0x141da5a2a LEA R9,[0x1451fd3c0]` (u32 512), `0x141da5a31 LEA R8,[0x145200718]`, `0x141da5a40 CALL FUN_141e09d10` |
| 2 | `DIFFUSE_ENABLED` | set `+0x29` | `0x141da5a5a CMP byte [RDI+0x29],0`; `0x141da5a7a LEA RDX,[0x1451eac70]` |
| 3 | `BUMP_ENABLED` | settings `+0x174` | `0x141da5b07 CMP byte [R14+0x174],0`; `0x141da5b28 LEA RDX,[0x145200778]` |
| 4 | `NORMAL_ENABLED` | set `+0x2a` AND settings `+0x175` | `0x141da5bb5`; `0x141da5bbf`; `0x141da5be0 LEA RDX,[0x1451ec8f0]` |
| 5 | `PARALLAX_ENABLED` | set `+0x2b` AND settings `+0x176` | `0x141da5c6d`, `0x141da5c77`, `0x141da5c98 LEA RDX,[0x145200760]` |
| 6 | `SELF_SHADOWING_ENABLED` | set `+0x2c` AND settings `+0x177` | `0x141da5d25`, `0x141da5d2f`, `0x141da5d50 LEA RDX,[0x145200748]` |
| 7 | `TINT_MAP_ENABLED` | set `+0x2d` | `0x141da5ddd`; `0x141da5df1 LEA RDX,[0x145200730]` |
| 8 | `GRIT_ENABLED` | set `+0x2e` | `0x141da5e7e`; `0x141da5e92 LEA RDX,[0x1452007d0]` |
| 9 | `CAVITY_MAP_ENBLED` (sic) | set `+0x2f` AND settings `+0x178` | `0x141da5f1f`, `0x141da5f29`, `0x141da5f41 LEA RDX,[0x1452007b8]` |
| 10 | `DISABLE_CLUSTERED_SHADING` | set `+0x30` == 0 | `0x141da5fce`; `0x141da5fe2 LEA RDX,[0x145200798]` |
| 11 | `SHOW_WIREFRAME` | set `+0x31` | `0x141da606f`; `0x141da6083 LEA RDX,[0x145200788]` |
| 12 | `SHOW_TERRAIN_SLOPES` | set `+0x32` | `0x141da6110`; `0x141da6124 LEA RDX,[0x145200258]` |
| 13 | `SHOW_TERRAIN_ELEVATION` | set `+0x33` | `0x141da61b1`; `0x141da61c5 LEA RDX,[0x145200240]` |
| 14 | `USE_FACE_NORMALS` | set `+0x34` | `0x141da6247`; `0x141da624d LEA RDX,[0x145200228]`; `0x141da6258 CALL FUN_141cb03f0` |

All values empty except `TERRAIN_BAKED_TEX_SIZE` (serialized `512`). The serialized local table of every `terrain*`
container is exactly this vector in this order. Over all 960 terrain-cluster containers only rows 1–9 ship; rows 10–14
are not taken by any shipped container. Settings bytes: `CEngineSettingsCtor` `0x141c34cd0` writes
`0x141c34f42 MOV dword ptr [RDI+0x174],0x01010101` (`+0x174` BUMP, `+0x175` NORMAL, `+0x176` PARALLAX, `+0x177`
SELF_SHADOWING, `+0x178` CAVITY). Their per-frame writer is **OPEN** (INFERRED `UpdateFrameConstants` `0x141e670d0`,
which copies 4 bytes from another object's `+0x440`; listing body is a 1-byte stub, store not isolated).

#### LocalDefines producer 2 — `terrain_baking`, `InitTerrainBakingPass` `0x141de8900`

```
0x141de895c  XORPS XMM0,XMM0 / 0x141de8965 MOV [RSP+0x50],0    empty vector
0x141de897c  CMP byte [RAX+0x174],0 ; 0x141de8985 CMP [RAX+0x176] ; 0x141de898e CMP [RAX+0x177]
0x141de899a  LEA R8,[0x145201bd0]   "BAKE_HEIGHT_MAP"   0x141de89ab CALL 0x141cf16d0 push
0x141de89b7  CMP byte [RAX+0x175],0
0x141de89c8  LEA R8,[0x145201f88]   "BAKE_NORMAL_MAP"   0x141de89e8 CALL 0x141cf16d0 push
0x141de8a13  LEA R9,[RSP+0x40]      parameter 4         0x141de8a28 CALL 0x141e9b9b0
```

`BAKE_HEIGHT_MAP` iff `+0x174 || +0x176 || +0x177`; `BAKE_NORMAL_MAP` iff `+0x175`; order height then normal, empty
values. Shipped combinations: `{}` 96, `{BAKE_NORMAL_MAP}` 96, `{BAKE_HEIGHT_MAP, BAKE_NORMAL_MAP}` 96 —
**288/288 reproduce**; a height-only vector does not occur.

#### LocalDefines producer 3 — a model material's parameters (CONFIRMED by data + the shipped declaration, 2026-11-28)

Every family whose `LocalDefines` are not empty and are not terrain (`decal_pbr`, `model_pbr`, `model_water`, `model_glass`,
`model_decal`, `model_cutout`, `prop_plant`, `cloth`, `model_lowpoly`, …) has its local vector built from the **material**
the pass draws. The vector is the set of bare defines the material asks for, and "asks for" includes the value the
**shipped schema declaration** gives a parameter the material does not name:

```
data/shaders/include/model_materials.fxh:191-197   define PARALLAX_MAPPING_ENABLED { …, default = true,  };
                               :245-254   define cUseLocalEnvironmentBox   { …, default = true,  };
                               :267-273   define GLOW_ENABLED             { …, default = true,  };
```

so a material that names neither `PARALLAX_MAPPING_ENABLED` nor `cUseLocalEnvironmentBox` still compiles with both defines.
The shipped cache is the proof of the rule, not the declaration alone: the `decal_pbr` family ships **47 distinct local
define sets** (`SequenceCore --fxo-family decal_pbr.fx`: 5,184 `.fxo`), and **all 39 sets that carry
`cUseLocalEnvironmentBox` also carry `PARALLAX_MAPPING_ENABLED`** — the tags in the `.cfg` never imply that pairing
(`mining_01_decal_03.cfg` names `cUseLocalEnvironmentBox=1` and no parallax tag; its derived set is shipped exactly).

A define name the schema does not declare is off when absent; a value the material carries wins (`0`/empty = off). `type`,
`name`, `desc`, `min`/`max` and the texture/`define = X` associations are not part of the vector.

The same declaration gives the **constant** defaults, which is the other half of the rule: a parameter the material omits
takes the schema's `default` (`cParallaxScale` 1.0 `:182-189`, `cWindRippleTiling` 0.2 `:325-333`, `cWindRippleSpeed` 1.0
`:335-343`, `cWindRippleNormalIntensity` 0.2 `:345-353`, `cWindRippleMeshIntensity` 0.2 `:355-363`), then the compiled
variant's RDEF default bytes if the effect compiler recorded an initializer; writing 0 was a viewer value, not a shipped one.

Viewer: `Rendering/MaterialSchema.cs` (parser, `IsOn`, `ScalarDefaultOf`), `ShippedModelLocals` (define set) and
`WriteModelWaterBlock` (constant block) in `Rendering/Dx12Viewer.ShippedModelWater.cs`, used by the decal/pbr/water/glass/
cutout writers. This is the input the `decal_pbr` 96/5,184 and `model_pbr` 0 reproductions below were missing.

#### Reproduction result

| family | reproduced | how |
|---|---:|---|
| `terrain`, `terrain_africa`, `terrain_arctic` | 288 each | producer 1, every row |
| `terrain_baking` | 288 | producer 2, every row |
| `terrain_compress` | 96 | serialized table (`TERRAIN_COMPRESS_THREAD_GROUPS_X=8`, `..._Y=8`, `HEIGHT_COMPRESS_DELTA_COUNT=3`), producer not traced |
| `particle` | 1,632 | serialized table |
| `water_ocean` | 192 | serialized table |
| `ambient_ssao` | 192 | serialized table |
| 20 further families | 96 each | serialized table |
| the 30 empty-local families | 2,880 | empty local vector |
| **total** | **8,736 / 55,104** source-mapped, **58** of 89 families complete | |

The 30 empty-local families (96/96): `copy`, `debug_overdraw`, `debug_post`, `decal_generate_detail`, `generate_mips`,
`gui_font`, `gui_icon`, `misc_arrow`, `posteffect_aa_bloom`, `posteffect_blur`, `posteffect_cas`,
`posteffect_colorgrade`, `posteffect_colorize`, `posteffect_debugview`, `posteffect_fisheye`, `posteffect_godrays`,
`posteffect_lensflare`, `posteffect_mirage`, `posteffect_motionblur`, `posteffect_overdraw`, `posteffect_radialblur`,
`posteffect_snowdrift`, `posteffect_ssr`, `posteffect_vignette`, `posteffect_worldend`, `probe_gi`, `sky`, `street`,
`water_inland_water`, `water_reflection`. `terrain_baking` is the control: with an empty local list exactly 96/288
matched — same family name and global spelling — so the remaining input had to be the local list (it was, see producer 2).

Partial / unreproduced, per family in `engine-shader-hash3.tsv`:

| family | matched / rows | meaning |
|---|---:|---|
| `cloth` | 96 / 1,056 containers (96/97 TSV rows) | only the no-defines group (`NUM_BONES_PER_VERTEX=0`); 864 of 1,056 carry material names (`NORMAL_ENABLED`, `DYE_MASK_ENABLED`, `LOGO_ATLAS_ENABLED`, `RIPPLES_ENABLED`) that do not form the hashed vector — all subsets, values `""`/`0`/`1`, source and sorted order tested |
| `model_lowpoly` | 288 / 1,440 (288/289) | no-defines group only |
| `prop_plant` | 192 / 6,336 (192/193) | no-defines group only |
| `decal_pbr` | 96 / 5,184 (96/97) | no-defines group only |
| `prop_decal`, `prop_terrain`, `model_pbr`, `model_decal` | **0** | not reproduced |

**46,368** source-mapped containers remain unmatched; the 18 families without a shipped source (1,728) were also tested
against all 89 shipped stems: **0 hits**. **Consequence for the viewer:** only terrain and water can move to the shipped
bytecode by direct lookup; props and models keep the scan (`FxoCatalog`, §1.4) / ported shaders until the local vector
is derivable.

#### The compiler-job name (`+0x60`) — a different object

- `FUN_141e9a040` (974 instructions) composes `data/shaders/cache/<name>` from a 0x60-byte field of the effect object
  and appends the path to six other buffers at `+0xc0 … +0x160`.
- `FUN_141e97d00` (78 instructions) is its only caller outside `.pdata` and registers a qword slot at `0x145207208`
  (a **virtual method** of the effect compiler/manager); sets up the include/glob strings around `0x14520b9c0`:
  `data/shaders/`, `data/shaders/cache/`, `data/shaders/include/`, `*.fxh`, `*.fx`, `preprocessed`, `binaries`,
  `sources`.
- The `+0x60` producer is **OPEN**; not needed for hash3 (which reads `EffectFile+0x08`, produced by `FUN_141e9b890`).

Reproduce (game installed):

```
dotnet run --project tools\annore\shipped\ShaderCacheProbe -- "<game>" fx.tsv fxo.tsv
python tools\annore\re\compare_shader_cache.py fx.tsv fxo.tsv docs\anno1800\engine
dotnet run --project tools\annore\shipped\FxoDefs -- "<game>" fxo-defs.tsv     # every define incl. name-only NAME=
python tools\annore\re\hash3_rule.py fx.tsv fxo-defs.tsv --tsv engine-shader-hash3.tsv
dotnet run --project tools\annore\shipped\FxoDump -- "<game>" <hash2> family.tsv
python tools\annore\re\crack_hash3.py family.tsv [source-name]
```

Measured from `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata` (exe SHA-256 `c323fd6b…da1e7`,
identical to the analysed copy).

## 4. The 18 bytecode-less families — constant-layout descriptions

Source: `engine/ENGINE-SHADER-FAMILIES.md` (2026-11-08). Rows + full `shared_names`:
[`engine/engine-shader-families.tsv`](engine/engine-shader-families.tsv).

**CONFIRMED by data (18/18, 0 candidate, 0 unknown):** each of the 1,728 containers (§3.2) is a constant-layout
description whose constant buffers, member names, member order and resources match **exactly one** shipped constant
header under `data/shaders/include/`. The 18 families are precisely the 18 constant headers that declare a `cbuffer`.
Not a rendering claim; data reading + text comparison only.

### 4.1 The table

All file names: `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_<hash2>_<hash3>.fxo`; "first" = first container
as shipped.

| hash2 | size range (B) | first hash3 (size) | subsystem | header | .fx users | top .fx |
|---|---|---|---|---|---:|---|
| `0149259f6ac9ea4e31a6d42d97e98883` | 4,416–4,632 | `015af8df2b6b6d823c3f762cd93a96c4` (4,472) | shadow | `constants_shadow.fxh` | 1 | `shadow.fx` |
| `0b02804d8ff5a3587223cc8af65a9f98` | 5,752–6,016 | `02b60e101068ec581f245ebb332af44d` (5,880) | particle | `constants_particle.fxh` | 1 | `particle.fx` |
| `0c774f30275e9a7df57d46b56d89a156` | 3,488–3,776 | `022d2cd58acf17db2c95eee11d802b6e` (3,616) | model (prop draw) | `constants_model.fxh` | 21 | `model_volume_cutout.fx` +20 |
| `1c9d4ff2d8e2fc92aea26735664b7223` | 1,976–2,216 | `035dafbe944a152f8d1f87854517ea0f` (2,032) | decal | `constants_decal.fxh` | 2 | `decal_terrain.fx` +1 |
| `2ab11ba8ef82f74e96763b02301633bc` | 5,368–5,608 | `01ec95018e0fdacc526aaf65966f5542` (5,440) | post | `constants_posteffect.fxh` | 17 | `posteffect_colorgrade.fx` +16 |
| `2bcb25e7cf302d1bc9f82ccd74610aab` | 2,512–2,752 | `026423af4af7936c93cf98e866a0fe51` (2,648) | ghost | `constants_ghost.fxh` | 1 | `ghost.fx` |
| `2c951660a506c8a65f6d5dc328d3d8a9` | 2,616–2,864 | `07a38b78d9fd0f76f23c2e84e98a7566` (2,832) | prop | `constants_prop.fxh` | 9 | `prop_generate.fx` +8 |
| `3b7d205ae3c56f94664d6b8da18cfd19` | 3,720–3,952 | `009f53ebe64a74412c56bd7bb6bd59b3` (3,880) | light (clustered) | `constants_light.fxh` | 34 | `distance_cluster.fx` +33 |
| `6b6e2ec50d1f57f4b50c09ffd6631cca` | 30,176–30,408 | `00d1cee1f234335e2f00e6b5e4ec2770` (30,248) | global (per-frame/camera/context) | `constants.fxh` | 88 | `misc_cubic2equi.fx` +87 |
| `8515bfe8bc84343657702701cab0814b` | 3,856–4,096 | `008780a4bbd439cb81cbd599e9b7e002` (3,912) | water (inland) | `constants_inland_water.fxh` | 1 | `water_inland_water.fx` |
| `9e86a9e7611483cbfc109a8c382418f7` | 2,312–2,568 | `0005ff9145a075ac0fdaf4adc4ac3f72` (2,408) | cloth | `constants_cloth.fxh` | 1 | `cloth.fx` |
| `b74effe9bddd94e48327bd6a805b14a2` | 2,496–2,736 | `0373103294bcc465ac232474d59b9128` (2,648) | ui (GUI sprites) | `constants_gui.fxh` | 2 | `gui_icon.fx` +1 |
| `c2403afd0ebc3aed91bfb5da6906f4e1` | 5,864–6,112 | `00828688fa97bfcc7c54cf09679fded5` (5,896) | terrain | `constants_terrain.fxh` | 3 | `terrain.fx` +2 |
| `cb890964bd91c7904da6656fb0836fd3` | 3,664–3,880 | `05f56079b8fda5f4a536b067e3e0fbe4` (3,664) | sky (scattering → `cSkyRenderTarget`) | `constants_scattering.fxh` | 19 | `sky.fx` +18 |
| `d98fbb93a51dad2a0c588027856498f3` | 7,552–7,792 | `00a321cb13f0bf9a06d10fe0817d1b80` (7,632) | post (SSAO) | `constants_ssao.fxh` | 1 | `ambient_ssao.fx` |
| `e4031696d6b499716631c5a02d274f38` | 2,840–3,080 | `02884b3657a6f3afa0aaef62661499f0` (3,056) | debug draw | `constants_debug.fxh` | 1 | `debug.fx` |
| `e8d0c6899a25bc989228de39bd8037b3` | 8,184–8,472 | `00135831c35acf55112812113f82f3f3` (8,312) | water (ocean) | `constants_water.fxh` | 14 | `water_ocean.fx` +13 |
| `ece7a6c54f0d57003567bbeb77550950` | 8,248–8,480 | `0000dfdb31a7f5c6430a6d988c24f884` (8,360) | ui (Phoenix GUI) | `constants_phoenix_gui.fxh` | 1 | `phoenix_gui.fx` |

"+N" = N further `.fx` include the same header; the named file is a representative, not a unique owner. Unique `.fx`
only for the 8 single-user headers (`shadow`, `particle`, `ghost`, `inland_water`, `cloth`, `ssao`, `debug`,
`phoenix_gui`); for the other 10 the `.fx` column is a representative (2–88 users). Totals (dominant shape): **1,728
containers**, 1,976–30,408 B, **37 constant buffers**, **306 named members**, **94 resource constants**, **4 samplers**
(all in `global`), 0 techniques, 0 shaders.

### 4.2 What one container is

FileDB v3 document, root `EffectFile`, children only: `GlobalDefines/None {Name, Value}`, `LocalDefines/None
{Name, Value}` (incl. array extents), `Shaders` (empty in all 1,728), `RenderStateBlocks` (empty), `SamplerStateBlocks`
(4 samplers in `global`, else empty), `LocalResourceConstants` (empty), `GlobalResourceConstants/None/Desc {Name, Type,
Count, Dimension, ResourceBindFlag}`, `GlobalConstantBuffers/None {Name, Size, Shared, Qualifier} / Constants/None/Desc
{Name, …}`, `LocalConstantBuffers` (empty), `TemplateConstantBuffers/None` (only `cbPerContext`), `Techniques`
(empty). No DXBC — the only thing that names the effect is the constant vocabulary.

### 4.3 Per-family members (document order)

- **shadow** — `cbShadow` (10): `cUsedShadowPartitions`, `cPadding__`, `cShadowMapSize`, `cVecShadowVPDP`, `cVecShadowVPDN`, `cShadowSampleOffsets`, `cShadowPartitionDivision`, `cCloudShadows`, `cCloudShadowsDeltas`, `cInvertCloudShadows`; `cbShadowPartition` (3): `cMtxShadowVP`, `cShadowPartitionRecSize`, `cCurrentCascade`; res `cShadowMap`, `cShadowDepthMap`, `cShadowStencil`, `cShadowInformation`; local `DECLARE_SHARED_TEXTURES`.
- **particle** — `cbParticleOffsets` (`cParticleOffsets`), `cbParticleNonEmitterBound` (`cParticleEmitterPosWSRotY`), `cbParticleSortingIndices` (`cSortedParticleIndices`), `cbParticleWaveConstants` (`cParticlePhysicalWavesArea`); res `cParticlePerConfigData`, `cParticlePerDrawCall`, `cParticlePerConfig`, `cParticleNormalTex`, `cParticleMeshTex`, `cParticleMaterialTex`, `cParticleMovieTex`, `cParticleMovieMotionTex`, `cParticlePositionTex`, `cParticleColorTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleBornTex`; local `PARTICLE_MAX_MATERIAL_COUNT`, `PARTICLE_MAX_FRAME_COUNT`, `PARTICLE_MAX_FRAME_COUNT_BY_128`, `PARTICLE_MAX_SORTED_PARTICLE_COUNT_BY_4`, `PARTICLE_LINE_SEGMENT_COUNT`.
- **model** — `cbModelFast` (`cModelBatchDataOffset`), `cbModelConfigData` (`cModelDamageImpacts`, `cModelVoxelStartOS`, `cModelVoxelSizeOS`, `cModelVoxelDim`), and in 48 of 96 also `cbModel`; res `cModelMatrixBuffer`, `cVoxelTex`, `cModelGPUCulledInstanceData`, `cModelInstanceDataBuffer`; local `FAST_DX12_MODEL_RENDER_PATH`. Split 48/48: the 48 with `FAST_DX12_MODEL_RENDER_PATH` lack `cbModel`; that the define causes it is **INFERRED** (perfect correlation, compiler branch not read).
- **decal** — `cbDecal` (`cDecalInstanceData`).
- **post** — `cbPostEffect` (24): `cPostBlur`, `cBloomBias`, `cBloomBrightness`, `cDebugViewMode`, `cPlayableArea`, `cWindBlendLastParams`, `cWindBlendFactor`, `cWindBlendNextParams`, `cFishEyeStrength`, `cAperture`, `cFocalLength`, `cFocusDistance`, `cDoFDebugView`, `cLensFlareIntensity`, `cLensStarRot`, `cOverdrawDivisor`, `cUsedLUTTextures`, `cLUTWeights`, `cRadialBlurIntensity`, `cRadialBlurCenterPS`, `cBlurRadius`, `cVignetteAlpha`, `cUseEyeAdaptation`, `cDarkeningFactor`; res `cVignetteTexture`, `cLUTTexture0`, `cLUTTexture1`, `cLUTTexture2`, `cExposureBuffer`. All 17 users declare the whole buffer — cannot be split per `.fx`.
- **ghost** — `cbGhost` (`cGhostParam0`..`cGhostParam3`); res `cGhostDiffuseTex`.
- **prop** — `cbProp` (`cPropInstanceData`, `cPropFadeType`), `cbPropCulledRender` (`cPropCulledInstanceOffset`); res `cPropGPUCulledInstanceData`.
- **light** — `cbPointLights` (`cPointLights`), `cbSpotLights` (`cSpotLights`), `cbDecals` (`cDecals`); res `cLightClusterBuffer`, `cLightIndexTex`, `cDecalDiffuseTex`, `cDecalNormalTex`, `cDecalMetallicTex`.
- **global** — `cbPerFrame` (91): `cTimer`, `cRealTimer`, `cTimeOfDay`, `cDayNight`, `cMtxSkyRotDay`, `cMtxSkyRotNight`, `cSkyCloudDensity`, `cSSAOOffset`, `cViewportCropFactor`, `cBackBufferSize`, `cBackBufferSizeRec`, `cSunAO`, `cAOIntensity`, `cSOIntensity`, `cDepthBiasFactor`, `cAccumulatedWind`, `cWindDirection`, `cWindStrength`, `cScreenReflectEnabled`, `cScreenReflectResFactor`, `cScreenReflectFrameCounter`, `cWetness`, `cRainDensity`, `cWeatherPadding__`, `cUndiscoveredMaxHeight`, `cUndiscoveredColor`, `cGlowBrightness`, `cLgtDirection`, `cNightGlowBrightness`, `cLgtDirectionInv`, `cLgtCamBoundActive`, `cLgtDirectionBound`, `cPrefilteredCubeMapLerpFac`, `cLgtDirectionUncapped`, `cPrefilteredSpecCubeSizeLog2`, `cLgtAmbient`, `cLightingDisplayMode`, `cLgtDiffuse`, `cExposure`, `cToneMappingEnabled`, `cToneMappingMaxLinear`, `cToneMappingWhite`, `cInvGammaAdjusted`, `cGammaAdjust`, `cUpscaleFactor`, `cUpscaleMipBias`, `cUpscaleMipBiasGrad`, `cTerrainSize`, `cGrassViewDistance`, `cGritTilingRec`, `cGritAlphaSharpness`, `cGritSlope`, `cCliffTilingRec`, `cCliffAlphaSharpness`, `cCliffSlope`, `cSlushTilingRec`, `cSlushAlphaSharpness`, `cSlushSlope`, `cTintUVScale`, `cMtxEnvironmentRotation`, `cPhysicalWaves`, `cAbsorption`, `cCausticsIntensity`, `cWaterLightDepth`, `cWaterViewDepth`, `cOverrideDiffuseColor`, `cOverrideDiffuseEnabled`, `cOverrideGlossinessEnabled`, `cOverrideMetallicEnabled`, `cOverrideMetallicValue`, `cOverrideGlossinessValue`, `cFilmicToneMapEnabled`, `cSunCamAmbientFactor`, `cSunCamAngleSharpness`, `cPaddingOverride__`, `cProbeTexOriginGS`, `cLSAOMaximum`, `cProbeTexSizeRec`, `cLSAOFactor`, `cProbeFading`, `cGIFactor`, `cDbgCursorPos`, `cDbgCursorPosClicked`, `cDbgCursorPosShiftClicked`, `cDbgCursorPosCtrlClicked`, `cDbgCursorPosAltClicked`, `cLeafTint`, `cAirQuality`, `cTrunkTint`, `cWaterQuality`, `cGrassTint`; `cbCamera` (19): `cCamPosition`, `cCamLookAt`, `cCamDirection`, `cProjDesc`, `cFOV`, `cMtxView`, `cMtxViewInv`, `cMtxProj`, `cMtxProjInv`, `cMtxViewProj`, `cMtxViewPrev`, `cMtxProjPrev`, `cMtxViewProjPrev`, `cMtxViewProjPrevMotionBlur`, `cMtxViewProjInv`, `cMtxViewProjTex`, `cMtxViewProjInvOrigin`, `cMtxViewUnmirrored`, `cMtxViewProjUnmirrored`; `cbPerContext` (`cViewport`, `cRenderPassHints`); samplers `cAnisoBorderSampler`, `cAnisoWrapSampler`, `cPointClampSampler`, `cPointMirrorSampler` (the `DEFINESAMPLER` calls at `constants.fxh:350-360`); res `cShaderDebugPrintBuffer`; local `DECLARE_SHARED_TEXTURES`.
- **water (inland)** — `cbInlandWater` (7): `cClusterFlowOriginWS`, `cClusterFlowRecSizeWS`, `cClusterFlowTextureSize`, `cInlandWaterColor`, `cInlandWaterFlags`, `cInlandWaterTurbidity`, `cInlandWaterHeightOffset`; res `cInlandWaterClusterFlowTex`, `cSmallWaveGradientMap`, `cWaterDuckweedMap`, `cWaterDuckweedNormMap`, `cWaterAlgaeMap`, `cWaterAlgaeNormMap`.
- **cloth** — `cbCloth` (`cClothWorldMtx`, `cClothConstant`); res `cClothSimVertices`.
- **ui (GUI)** — `cbGUI` (`cGUIHighlightColor`, `cGUITextureSize`); res `cGUITexture`, `cGUIMaskTexture`.
- **terrain** — `cbTerrainRenderParams` (10): `cTrnRenderParams`, `cTrnUnitScale`, `cSubSurfaceTiling`, `cSubSurfaceDistortion`, `cSubSurfaceDepth`, `cTrnIslandMatrix0`, `cTrnIslandMatrix1`, `cTrnIslandSize`, `cTrnHeightPageUVFactor`, `cTrnHeightPageUVOffset`; `cbTerrainNode` (6): `cTrnChunkOffsetFlip`, `cTrnNormalPageParams`, `cTrnChunkLevelParams`, `cTrnTintPageParams`, `cTrnFading`, `cTrnBakedTexArrayIndex`; res `cNodeNormalMap`, `cNodeTintMap`, `cNodeHeightMap`, `cNodeGranularityMap`, `cBakedDiffTexArray`, `cBakedHeightTexArray`, `cBakedSpecTexArray`, `cBakedNormalTexArray`, `cTerrainSubSurfaceTex`, `cTerrainVegetateDiffTex`.
- **sky** — `cbScattering` (13): `cScatteringZenithColor`, `cScatteringRelativeCameraHeight`, `cScatteringHorizonColor`, `cScatteringCameraHeightFactor`, `cScatteringHorizonFalloff`, `cScatteringIntensity`, `cScatteringSunColor`, `cScatteringSunCosOuterAngle`, `cScatteringSunFalloff`, `cScatteringSunFactor`, `cScatteringDistanceFalloff`, `cScatteringStart`, `cScatteringFactor`; res `cSkyRenderTarget`.
- **SSAO** — `cbSSAOGlobal` (18): `cInvQuarterRes`, `cInvFullRes`, `cUVToView0`, `cUVToView1`, `cLinearizeDepth0`, `cLinearizeDepth1`, `cNegInvRadius2`, `cRadiusToScreen`, `cNDotVBias`, `cPowerExponent`, `cBlurSharpnessFar`, `cBlurSharpnessNear`, `cBlurSharpnessNearDepth`, `cBlurSharpnessFarDepth`, `cSmallScaleAOFac`, `cLargeScaleAOFac`, `cForegroundRadiusPixels`, `cBackgroundRadiusPixels`; `cbSSAOPerDraw` (`cJitter`, `cOffset`, `cSliceIndex`); res `cDepthBuffer`, `cSceneNormalsBuffer`, `cLinearDepthTex`, `cAOZTex`, `cDeInterleavedDepthTex`, `cDeInterleavedAOTex`, `cOutViewDepthTex`, `cOutQuarterSizeViewDepthTex0`..`cOutQuarterSizeViewDepthTex7` (`cOutQuarterSizeViewDepthTex1`, `cOutQuarterSizeViewDepthTex2`, `cOutQuarterSizeViewDepthTex3`, `cOutQuarterSizeViewDepthTex4`, `cOutQuarterSizeViewDepthTex5`, `cOutQuarterSizeViewDepthTex6`), `cOutQuarterSizeAOTex`, `cOutAOZTex`.
- **debug** — `cbDebug` (7): `cDebugInstanceData`, `cDebugColor`, `cDebugMtxWorld`, `cDebugDepthBias`, `cDebugFlags`, `cDebugLineCapStyle`, `cDebugLineWidth`; res `cDebugTex`.
- **water (ocean)** — `cbWater` (`cWaterCausticsOffset`, `cWaterColorDeep`, `cWaterPad0`, `cWaterColorShallow`, `cWaterPad1`, `cWaterInfoCoord`); `cbOceanFFT` (12): `cPerlinAmplitude`, `cTexelLengthX2`, `cPerlinOctave`, `cUVScale`, `cPerlinGradient`, `cPerlinSize`, `cUVOffset`, `cWaveTime`, `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cWaterInfoDebugMode`; `cbOceanFFTPerCall` (`cMtxOceanLocal`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement`, `cLocalEye`); `cbFFTPerCall` (`cThreadCount`, `cOStride`, `cIStride`, `cPStride`, `cPhaseBase`); `cbHeightMapInit` (`cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed`); res `cWaterFlowMap`, `cUnderwaterHeightMap`, `cReflectionColorMap`, `cReflectionDepthMap`, `cPerlinNoiseTex`, `cWaveHeightsFFT`, `cFFTLargeWavesStaging`, `cSrcOmega`, `cDstOmega`, `cSrcData`, `cDstData`, `cDstDataTex`.
- **ui (Phoenix)** — `cbPhoenixGUI` (`cPhoenixCombinedMtx`, `cPhoenixFlags`, `cSoftMaskCount`, `cPackedAddressModes`, `cAlphaTestEnabled`, `cAlphaTestThreshold`); `cbPhoenixSoftMask` (`cSoftMaskParams0`..`cSoftMaskParams3`: `cSoftMaskParams1`, `cSoftMaskParams2`); `cbPhoenixEffects` (23): `cPhoenixDistField0`, `cPhoenixDistField1`, `cPhoenixDistField2`, `cPhoenixDistField3`, `cColorizationGrayScale`, `cColorizationContrast`, `cColorizationBrightness`, `cColorizationAlphaGamma`, `cColorizationColor1`, `cColorizationMixFactor`, `cColorizationColor2`, `cColorizationOpacity`, `cDropShadowSampleOffset`, `cDropShadowStrength`, `cOuterGlowStrength`, `cOuterGlowColor`, `cInnerGlowStrength`, `cInnerGlowColor`, `cGlowBlendMode`, `cScreenOffset`, `cBlurStrength`, `cTextureScrollSpeed`, `cBlinkIntensity`; `cbPhoenixSprites` (`cPhoenixSpriteInstanceData`, `cPhoenixSpriteTargetSize`); res `cPhoenixGUITex`, `cSceneColorTex`, `cPhoenixSoftMaskTex0`..`cPhoenixSoftMaskTex7` (`cPhoenixSoftMaskTex1`, `cPhoenixSoftMaskTex2`, `cPhoenixSoftMaskTex3`, `cPhoenixSoftMaskTex4`, `cPhoenixSoftMaskTex5`, `cPhoenixSoftMaskTex6`); local `MAX_NUM_PHOENIX_SPRITE_CONSTANTS`, `MAX_SIMULTANEOUS_PHOENIX_SOFTMASKS`.

### 4.4 The rule: 21 constant headers, 18 with a `cbuffer`, 18 families

| header | cbuffers | family |
|---|---:|---|
| `constants.fxh` | 3 (`cbPerFrame`, `cbCamera`, `cbPerContext`) | `6b6e2ec5…` |
| `constants_cloth.fxh` | 1 (`cbCloth`) | `9e86a9e7…` |
| `constants_debug.fxh` | 1 (`cbDebug`) | `e4031696…` |
| `constants_decal.fxh` | 1 (`cbDecal`) | `1c9d4ff2…` |
| `constants_ghost.fxh` | 1 (`cbGhost`) | `2bcb25e7…` |
| `constants_gui.fxh` | 1 (`cbGUI`) | `b74effe9…` |
| `constants_inland_water.fxh` | 1 (`cbInlandWater`) | `8515bfe8…` |
| `constants_light.fxh` | 3 (`cbPointLights`, `cbSpotLights`, `cbDecals`) | `3b7d205a…` |
| `constants_model.fxh` | 3 (`cbModelFast`, `cbModel`, `cbModelConfigData`) | `0c774f30…` |
| `constants_particle.fxh` | 4 | `0b02804d…` |
| `constants_phoenix_gui.fxh` | 4 (`cbPhoenixGUI`, `cbPhoenixSoftMask`, `cbPhoenixEffects`, `cbPhoenixSprites`) | `ece7a6c5…` |
| `constants_posteffect.fxh` | 1 (`cbPostEffect`) | `2ab11ba8…` |
| `constants_prop.fxh` | 2 (`cbProp`, `cbPropCulledRender`) | `2c951660…` |
| `constants_scattering.fxh` | 1 (`cbScattering`) | `cb890964…` |
| `constants_shadow.fxh` | 2 (`cbShadow`, `cbShadowPartition`) | `0149259f…` |
| `constants_ssao.fxh` | 2 (`cbSSAOGlobal`, `cbSSAOPerDraw`) | `d98fbb93…` |
| `constants_terrain.fxh` | 2 (`cbTerrainRenderParams`, `cbTerrainNode`) | `c2403afd…` |
| `constants_water.fxh` | 5 (`cbWater`, `cbOceanFFT`, `cbOceanFFTPerCall`, `cbFFTPerCall`, `cbHeightMapInit`) | `e8d0c689…` |
| `constants_eye_adaptation.fxh` | **0** — only *reads* `cExposureBuffer`, declared at `constants_posteffect.fxh:75` | — |
| `constants_impostor.fxh` | **0** — `cbImpostor` sits inside a `/* … */` comment (lines 11–17) | — |
| `constants_probe.fxh` | **0** — one `#define GI_CONVOLVE_GROUP_SIZE 16` | — |

The three no-buffer headers are exactly the three with no family (count-level corroboration on 21 items, not proof).
Second corroboration: `phoenix_gui.fx` has **no** shipped container (§3.2), so the 96 `ece7a6c5…` containers cannot be
its permutations — they are its header's layout.

### 4.5 Method and variant grid

Tool `tools/annore/shipped/FxoDoc` (opens `<game>\maindata` via `GameFileDatabase` → `RdaFileSystem` →
`ArchiveGameDataSource`, `FileDbDocument.Read`, one TSV row per node attribute `path, bytes, node, node_path, attribute,
text`). The 89 `.fx` name 52 distinct `#include "../include/*.fxh"`; transitively 59 shipped `.fxh`, 21 match
`constants*.fxh`; `ffx_a.h` / `ffx_cas.h` (AMD FidelityFX) **NOT FOUND** at `data/shaders/include/`. Match rule: every
buffer the container declares exists in the header with the identical member list and order, and buffer order equals
header order. `.fx` scoring: include-resolved, tokenised, IDF-weighted; ties broken by fewest foreign buffers.

```
dotnet build tools\annore\shipped\FxoDoc -c Release -o %TEMP%\opencode\build-fxodoc
%TEMP%\opencode\build-fxodoc\FxoDoc.exe "<game>" <hash2> fam\<hash2>.tsv
%TEMP%\opencode\build-fxodoc\FxoDoc.exe "<game>" --extract inc-list.txt include\
```

All 18 families carry the **same** 96-row variant grid: `DX_VERSION` 110/120 (with `DIRECTX11`/`DIRECTX12` flags);
`SHADER_QUALITY` 0/1/2; `AA_SAMPLES` 1/2/4/8; `SHADER_AA_SAMPLES` 1/2/4 — set by `SHADER_QUALITY`, independent of
`AA_SAMPLES`; `MSAA_ENABLED` present when `AA_SAMPLES > 1`; `DS_VERSION`/`FX_VERSION`/`GS_VERSION`/`HS_VERSION`/
`PS_VERSION`/`VS_VERSION` and `*_max` = 50/`*_5_0` on DX11, 51/`*_5_1` on DX12; `RD_FX_VERSION` `0_131`; `SHADER_LEAN`
1. 24 value combinations × 4 flag sets drawn from 8 flags (`DISABLE_GLOBAL_ILLUMINATION`, `DISABLE_CLUSTERED_SHADING`,
`DISABLE_LSAO_SAMPLING`, `DISABLE_SSAO_SAMPLING`, `HDR_ENABLED`, `PREZ_NORMAL_RT_ENABLED`, `USE_COMPLEX_LIGHTING`,
`DISABLE_EYE_ADAPTATION`); identical distribution in every family; one layout per family across all 96 rows (except the
model split). Which flag set pairs with which row is in `%TEMP%\opencode\fxodoc\<hash2>.tsv`, not explained.

**INFERRED** (not proven): the engine compiles each shared constant header as a "layout-only" effect whose product is
the reflection table (binding slots, sizes, shared-table membership), caching it under the same key scheme — consistent
with the headers marking tables `shared global_table` / `root_descriptor12` / `root_constant12`. Proof would be the
engine path that writes a zero-shader container (not opened). Limits: members compared by name and order only —
`Type`, `Count`, `Size` are binary and were **not** decoded (Names matched 100% in 96/96 of all 18); hash2 of the
families not recovered; hash3 of the layout rows not decoded here.

## 5. The runtime shader cache (`Documents\Anno 1800\shaders\precompiled`)

Sources: `engine/ENGINE-SHADER-RUNTIME-CACHE.md` (2026-11-08); primary for the RDEF/cbuffer measurement:
[`readers/ENGINE-READERS-CATALOG.md` §2c](ANNO1800-23-READERS-CATALOG.md) (live, not duplicated here). Data:
[`engine/engine-shader-runtime-cache.tsv`](engine/engine-shader-runtime-cache.tsv) (81 rows).

When a variant has no shipped `.fxo`, the game compiles it and writes it to the user's Documents directory. **User
state, not shipped data**; same container format, same naming rule. The viewer may read it as a cache but must never
present a runtime-compiled `.fxo` as shipped game data; a missing runtime file is not a missing asset.

| item (2026-11-08 count) | value |
|---|---:|
| path | `C:\Users\vadim\OneDrive\Documents\Anno 1800\shaders\precompiled` |
| `.fxo` files | **81** |
| distinct `hash1` | **1** (`1322b0adf14ac311be950389d1a13dc9`) |
| distinct `hash2` | **5**, all equal to a shipped `.fx` MD5 (81/81) |
| empty-`LocalDefines` hash3 matches | **0 / 81** (compiled for the user's material/renderer state → non-empty local vector; consistent with §3.3, not a counterexample) |

Families: `phoenix_gui` 55, `street` 18, `model_pbr` 4, `local_update_mask_blur` 2, `debug` 2. So two of the nine
"no shipped container" sources (§3.2) are compiled on demand: `phoenix_gui` and `local_update_mask_blur`; the other
seven were not exercised in this cache (an absence in the cache, not a missing source). A later count (catalog §2c,
2026-11-27) found **182** files, 74.7 MB, plus a 58 MB `pso_cache.xml` (§9) — the cache grows with play; see §C.

Corroboration (lead only): a public crash log shows
`Documents\Anno 1800\shaders\precompiled\1322b0adf14ac311be950389d1a13dc9_e1c0cff2adaf8a9c7b202f290dab22c0_<hash3>.fxo`;
`e1c0cff2…` is the MD5 of `data/shaders/fx/phoenix_gui.fx` in this install. Reproduce: list the directory, run `FxoProbe`
on each file; hash `MD5(stem||GlobalDefines|)`.

The catalog §2c parses the RDEF chunk of each DXBC (`tools/annore/fxo_cbuffers.py`; 24-byte cbuffer entries, 40-byte
variable entries) — `cbPerFrame` 752 bytes / 91 variables identical across variants, `cGlowBrightness` at `+0x12C`,
`cTerrainSize` at `+0x1B0`, `cbShadow` offsets. Those figures live there.

## 6. The per-effect `#define` table

Sources: `engine/SHADER-DEFINE-TABLE.md` (2026-11-07), `engine/TERRAIN-DEFINES-RE.md` (2026-11-05, §6.6). Primary for
the define-table framing and the population count of `TERRAIN_BAKED_TEX_SIZE`:
[`readers/ENGINE-READERS-CATALOG.md` §11 and §7.3](ANNO1800-23-READERS-CATALOG.md) (live; `ParseDefinesString`
`0x141eecb50` splits on space, `=` and `,`).

Question: 84 macros used by shipped shader code are defined in none of the 156 shipped `.fx`/`.fxh`
(`NUM_BONES_PER_VERTEX`, `CONSTANTS_PER_FOG_INSTANCE`, `SNOW_CELL_SIZE`, …). **Answer (CONFIRMED, three layers):**
(1) the table is **code** in `Anno1800.exe` — one function per effect group calling typed add-define helpers; (2) the
resolved copy is serialised into every `.fxo` under `EffectFile/GlobalDefines/*` and `LocalDefines/*` (`Name` +
`Value`); (3) the compiled blobs ship (56,832 `.fxo`, 9,202,344,272 B = 8.57 GiB, in `maindata\data1.rda`).

### 6.1 What was searched

| # | target | method | result |
|---|---|---|---|
| 1 | `%TEMP%\opencode\annore\filedb_leaves.tsv` (118,742,221 B, 1,048,916 lines) | full line scan | no define table; index is **not** the live install (605,409 cache entries, 15 first / 299 second hashes vs live 56,832 / 1 / 98) — do not use |
| 2 | extracted dumps under `%TEMP%\opencode` | `Select-String` for 3 sample names | only sources (`shaders-src`), `annore\anim.log`, `annore\s2*.txt`, `shader-closure-report.json`, `shader-compile-results.diags.json` |
| 3 | `Anno1800.exe`, 430,808,600 B | chunked byte scan (64 MB chunks, 256 B overlap) for 146 names, ASCII and UTF-16LE | 101 of 146 as ASCII, all in one 0x24,120-byte band; **0** UTF-16LE |
| 4 | live index | `RdaConsole find <game> "data/shaders/cache/*.fxo"` | 56,832 entries, 9,202,344,272 B |
| 5 | Ghidra `ghproj_anim` | `xref` per literal + `decomp` | six emitter functions (§6.3) |
| 6 | 98 extracted `.fxo` (one per family) | byte scan + `ShaderAudit --file --dump` | `GlobalDefines` holds name+value |

PE layout: `.text va 0x00001000 rawptr 0x00000600 rawsize 0x04ec8000`; `.xtext va 0x04ec9000 rawptr 0x04ec8600 rawsize
0x00f8b400`; `.rdata va 0x05e55000 rawptr 0x05e53a00 rawsize 0x0043f600` (18 sections); in `.xtext` file offset +
0xA00 + 0x140000000 = VA. Every literal here is inside **`.xtext`** (code and literals).

### 6.2 The literal pool

All 101 names in file `0x51ea190`–`0x520e2b0` (VA `0x1451eab90`–`0x14520e2b0`) with **46 UTF-16LE
`data/shaders/fx/<effect>.fx` literals** (file `0x51eaa20`–`0x520e080`). `environment.fx` group via `hex`:
`1451fd760 DEBRIS_CELL_SIZE`, `1451fd778 RAIN_CELL_EXTENDS`, `1451fd790 RAIN_CELL_SIZE`, `1451fd7a0 SNOW_CELL_EXTEND…`,
`1451fd7b8 CONSTANTS_PER_FO…`, `1451fd7d8 NUM_SCATTERING_V…`, `1451fd7f8 NUM_FOG_CONSTANT…`, `1451fd810
DEBRIS_CELL_EXTE…`, `1451fd828 d.a.t.a./.s.h.a.`, `1451fd868 DOWNSAMPLE_FACTO…`. Layout is neither source order nor one
block per effect (`SNOW_CELL_SIZE` is at `0x1451fdeb8`): adjacency is never evidence; every name was tied to its emitter
by `xref`, and the xref addresses ascend in add order (holds for all five tables). **Bounded negative:** no 8-byte
pointer or 4-byte RVA to `0x1451eab90`, `0x1451fd760`, `0x1451fd828` in all 430,808,600 B — code reaches them by
RIP-relative `lea`. The 45 absent names are HLSL function names (`SampleShadowMap`, `GetPointLighting`,
`SampleGlobalIllumination`, `AdjustToTerrainHeight`, `MatrixFromRowVectors`, …), cbuffer members
(`cTrnIslandMatrix0`, `cScatteringSunColor`, `cPropInstanceData`, `cShadowPartitionDivision`, …), the five
`BRDF_FLAG_*` (`static uint` at `include/functions_lighting_base.fxh:90-94`), and two names that exist nowhere
(`ESM_EXPONENT`, `cExponentialShadowMap`).

### 6.3 The emitters (CONFIRMED by decompile + xref)

Shape (`FUN_141d8a4d0`): `if (*(longlong *)(param_1 + 0x28) == 0)` ("not built yet") → add-define calls →
`FUN_140051850(dst, L"data/shaders/fx/environment.fx")` (source path) → `FUN_141e9b9b0(DAT_1462bc728, param_1 + 0x28,
path, &defines, &DAT_14504cb43, 0, param_1 + 0x20, 0)` (register; 4th arg = define vector, `misc_arrow.fx` passes 0,
`misc.fx` passes `&lStack_158`). Helpers (each with a grow companion, 0x40-byte record):

| helper | grow | payload | values seen |
|---|---|---|---|
| `FUN_141e09f60` | `FUN_141e09ea0` | float | `0x41200000` = 10.0, `0x3f800000` = 1.0 |
| `FUN_141e08cc0` | `FUN_141e08c10` | integer | `5`, `0x100`, `0x30`, `0x200` |
| `FUN_141e08f00` | `FUN_141e08e50` | integer | `2`, `3`, `4`, `7` |
| `FUN_141e09d10` | `FUN_141e09c60` | integer from a rodata word | `0x400`, `0x100` |

Signed vs unsigned difference of the two integer helpers: **OPEN**.

**`environment.fx` — `FUN_141d8a4d0`** (body `0x141d8a4d0`–`0x141d8b909`; path literal `0x1451fd828`, ref `0x141d8a836`):

| define | literal | xref | value |
|---|---|---|---|
| `SNOW_CELL_SIZE` | `0x1451fdeb8` | `0x141d8a542` | `0x41200000` **10.0** |
| `SNOW_CELL_EXTENDS` | `0x1451fd7a0` | `0x141d8a56e` | `0x41f00000` **30.0** |
| `RAIN_CELL_SIZE` | `0x1451fd790` | `0x141d8a5b7` | `0x41000000` **8.0** |
| `RAIN_CELL_EXTENDS` | `0x1451fd778` | `0x141d8a5fa` | **30.0** |
| `DEBRIS_CELL_SIZE` | `0x1451fd760` | `0x141d8a643` | `0x40800000` **4.0** |
| `DEBRIS_CELL_EXTENDS` | `0x1451fd810` | `0x141d8a68c` | `0x42700000` **60.0** |
| `NUM_FOG_CONSTANTS` | `0x1451fd7f8` | `0x141d8a6cf` | **512** |
| `NUM_SCATTERING_VOLUME_CONSTANTS` | `0x1451fd7d8` | `0x141d8a712` | **1024** |
| `CONSTANTS_PER_FOG_INSTANCE` | `0x1451fd7b8` | `0x141d8a752` | **2** |
| `CONSTANTS_PER_SCATTERING_VOLUME` | `0x1451fd8a0` | `0x141d8a795` | **4** |
| `POLLUTION_MAP_RESOLUTION` | `0x1451fd880` | `0x141d8a7ce` | `DAT_1451fcfe0` = `0x3e800000` (`00 00 80 3e`) **0.25** |
| `DOWNSAMPLE_FACTOR` | `0x1451fd868` | `0x141d8a811` | **4** |

**`misc.fx` — `FUN_141d90840`** (registers `misc_arrow.fx` with a null vector and `misc.fx` with this one: granularity is
one function per effect *group*): `NUM_GRID_HIGHLIGHT_CONSTANTS` `0x1451fe450`/`0x141d91256` **5**;
`NUM_WIRELINE_VERTEX_CONSTANTS` `0x1451fe4f8`/`0x141d91282` **256**; `CONSTANTS_PER_BUILD_GRID` `0x1451fe4d8`/`0x141d912c5`
**2**; `MAX_BUILD_GRID_CONSTANTS` `0x1451fe4b8`/`0x141d91308` **128**; `CONSTANTS_PER_BUILD_GRID_STYLE`
`0x1451fe498`/`0x141d9134b` **3**; `NUM_BUILD_GRID_STYLE_CONSTANTS` `0x1451fe578`/`0x141d9138e` **48**;
`TERRAIN_LINE_SUBDIVISION_LENGTH` `0x1451fe558`/`0x141d913d7` **1.0**.

**`light.fx` — `FUN_141d8d180`** (`L"data\\shaders\\fx\\light.fx"`): `NUM_LIGHT_CONSTANTS` `0x1451fdb30`/`0x141d8d1b8`
**256**; `CONSTANTS_PER_POINT_LIGHT` `0x1451fdb10`/`0x141d8d1dc` **3**; `CONSTANTS_PER_POINT_LIGHT_LENSFLARE`
`0x1451fdae8`/`0x141d8d215` **3**; `CONSTANTS_PER_SPOT_LIGHT` `0x1451fe300`/`0x141d8d24e` **4**;
`CONSTANTS_PER_QUAD_LIGHT` `0x1451fe2e0`/`0x141d8d287` **3**; `CONSTANTS_PER_PROJECTOR_LIGHT` `0x1451fe2c0`/`0x141d8d2c0` **7**.

**`borderline.fx` — `FUN_141d84940`**: `MAX_INTERSECTING_CIRCLES` `0x1451fd740`/`0x141d84989` **24**;
`NUM_INTERSECTION_AREA_CONSTANTS` `0x1451fd720`/`0x141d849ac` **24**; `CONSTANTS_PER_INTERSECTION_AREA`
`0x1451fdc00`/`0x141d849e5` **2**.

**`shadow.fx` — `FUN_141da1ba0`**: `NUM_GRID_HIGHLIGHT_CONSTANTS` `0x141da1bd4` **5** (shared name, values agree);
`Z_REDUCTION_THREADGROUP_DIM` `0x1451ffc18`/`0x141da1bf3` `DAT_1451fd490` **16**; `Z_REDUCTION_THREADGROUP_SIZE`
`0x1451ffbf8`/`0x141da1c27` `DAT_1451fd488` **256**; `Z_REDUCTION_TILE_SIZE` `0x1451ffbe0`/`0x141da1c5b` `DAT_1451fd48c`
**128**; `SHADOW_MAP_CASCADE_COUNT` `0x1451ffbc0`/`0x141da1c93` **4**; `SDSM_LIGHTSPACE_ARRAY_SIZE`
`0x1451ffca0`/`0x141da1cc7` `DAT_1451fd484` **1024**. `0x1451fd480`…`0x1451fd490` = `00 08 00 00 | 00 04 00 00 | 00 01
00 00 | 80 00 00 00 | 10 00 00 00`.

**`NUM_BONES_PER_VERTEX` — `FUN_141ca86b0`** (per mesh/skinning state, not per effect): literal `0x1451eab90`; xrefs
`0x141ca87b7` and `0x141ca8b25` (`FUN_141ca8a90`, read-back). `NUM_BONES_PER_VERTEX = min(byte[obj+0x68], 16)` printed
with `"%d"` (`0x145050934` = `25 64 00 00 25 69 00 00`), decimal 0..16; 16 is a clamp.

**Terrain** — `RegisterTerrainTechnique` `0x141da5990` builds the terrain LocalDefines (§3.3, the 14-row table).
`TERRAIN_BAKED_TEX_SIZE=512` is in all 288 variants each of `terrain`, `terrain_arctic`, `terrain_africa` (864) and no
other effect (catalog §11, population read 2026-11-24); the viewer reads it via `ShippedTerrainDefines.BakedTexSize` →
`FxoFamily` → `LocalDefines` and prints `NOT FOUND` if variants disagree. Further terrain-define evidence: §6.6.

### 6.4 The resolved table in an `.fxo`

`ShaderAudit --file … --dump` on `1322b0ad…_358e92648ebabe58f51b4ed41f25a575_….fxo` (63,008 B, `vsDecal`/`psDecal`): 26
defines (`AA_SAMPLES = 1`, `DIRECTX11`, `DISABLE_CLUSTERED_SHADING`, `DISABLE_EYE_ADAPTATION = 1`, …,
`NUM_BONES_PER_VERTEX = 0`, `NORMAL_ENABLED`, `HEIGHT_MAP_ENABLED`); tree `EffectFile/GlobalDefines/None [Name(10),
Value(1)]`, `[Name(25)]`. A 4,472-byte `…_0149259f…_….fxo` carries 24 defines incl. `RD_FX_VERSION = 0_131`,
`SHADER_LEAN = 1`, `ps_max = ps_5_0`. Coverage over one `.fxo` per family (98): `NUM_BONES_PER_VERTEX` 14/98,
`CONSTANTS_PER_BUILD_GRID` 1/98, `NUM_LIGHT_CONSTANTS` 1/98, `SNOW_CELL_SIZE` 1/98, `ESM_EXPONENT` **0/98**. The `.fx`
source path is **not** stored in an `.fxo` (five files + all 98 searched for `data/shaders/fx/`, `shaders`, `.fx`,
ASCII and UTF-16LE: 0 hits; the `fxoscan` premise in `%TEMP%\opencode\fxoscan\Program.cs` is wrong).

Blob facts: 56,832 entries, 0 unreadable; 6,089,211,620 B of DXBC; 9 stage sets incl. `ds,hs,ps,vs` and
`ds,gs,hs,ps,vs`; 22–42 defines per effect (mode 30); `fxc`, SM 5.x DXBC
(`// Generated by Microsoft (R) HLSL Shader Compiler 10.1`). `RdaConsole info "<game>" data1.rda` → 57,000 entries,
9,204,721,249 B; `9,204,721,249 − 9,202,344,272 = 2,376,977 B` = the 156 sources (2,284,401 B) + twelve
`data/shaders/binaries/*.fxb` (92,576 B) — **INFERRED** from arithmetic: `data1.rda` (plain, uncompressed) holds cache
and sources.

### 6.5 Bounded negatives and the "84 macros" caveat

- No shipped data file holds the define table: path index has 605,409 `.fxo`, 90 `.fx`, 67 `.fxh`, 12 `.fxb`, no
  `effectdef`/`shaderdef`/`technique` file; 3,791 `effect|technique|…` matches outside `data/shaders/` are
  particle/graphics assets (`.bfg`, `.rdp`, `.cfg`, `.ifo`, `.dds`) plus 12 `.pfx` post-effect configs.
- `include/defines.fxh` (21,030 B) defines only `PI`, `TWOPI`, `SPECULAR_EXPONENT_DEFAULT`, `SHADER_QUALITY`,
  `MAX_ANISOTROPY`, `BRDF_SHADOW_*`, `RPH_*`, `*_STENCIL_REF`.
- `ESM_EXPONENT` / `cExponentialShadowMap`: 0 in the exe, 0 in 98 `.fxo`, only their use sites `fx/environment.fx:1337`
  and `:1338`. **INFERRED:** `SampleExponentialShadowMap` (`fx/environment.fx:1335-1341`) is never compiled.
- Registry shape **OPEN**: `FUN_141d8a4d0`'s address appears as data at `0x1451fd020` and `0x159b38034`; region
  `0x1451fcef0`–`0x1451fd140` mixes function pointers (`0x141d8a4d0`, `0x141d8b9a0`, …), rodata pointers and a shared
  stub `0x14004ee00`; no iteration site found.
- Not every emitter read: `MAX_RIVER_FLOW_SPEED`, `UNDERWATER_*`, `PARTICLE_*`, `FFT_*`, `DCLUSTER_*` pending (same recipe).
- `%TEMP%\opencode\shader-compile-results.diags.json` lists **146** undeclared symbols, not 84; several are declared in
  shipped headers (harness include-closure failure): `cTrnIslandMatrix0` `include/constants_terrain.fxh:34`,
  `cTrnHeightPageUVFactor` `include/constants_terrain.fxh:37`, `cScatteringSunColor` `include/constants_scattering.fxh:26`,
  `cPropInstanceData` `include/constants_prop.fxh:20` (+ `constants_impostor.fxh:13`), `cShadowPartitionDivision`
  `include/constants_shadow.fxh:27`, `cWindRippleSpeed` `include/functions_environment.fxh:31`, `cVoxelTex`
  `include/constants_model.fxh:69`, `cHeightMap` `include/model_materials.fxh:17`, `BRDF_FLAG_DISABLE_AO` / `_SHADOW` /
  `_GI` / `_CLUSTERED_SHADING` / `_UNDISCOVERED`. The engine's own set is the 101 exe literals.

Use: for a recompile take §6.3 values or `xref` a pool name → `decomp`, or read the variant's `.fxo`; never invent
(values can be computed). For the viewer the `.fxo` route removes the need for the table.

```powershell
.\tools\annore\ghidra.ps1 xref 0x1451fd7b8        # CONSTANTS_PER_FOG_INSTANCE -> FUN_141d8a4d0
.\tools\annore\ghidra.ps1 decomp 141d8a4d0
.\tools\annore\ghidra.ps1 hex 0x1451fd760 0x120
RdaConsole read "<game>" "data/shaders/cache/<hash>_<hash>_<hash>.fxo" out.fxo
ShaderAudit --file out.fxo --dump outdir
```

### 6.6 Terrain defines and the global define list (`TERRAIN-DEFINES-RE.md`, 2026-11-05) — CONFIRMED by instructions

**Shader manager** `DAT_1462bc728`, written only by `FUN_141e97670` (`0x141e9790b MOV qword ptr [0x1462bc728],RAX`) and
`FUN_141e97b50` (`0x141e97b74`).

| manager field | meaning | proof |
|---|---|---|
| `+0x58` | `std::vector` of 0x40-byte `{std::string name, std::string value}` — the **global define list** | `0x141e78f3a MOV RAX,[0x1462bc728]` / `0x141e78f41 MOV RCX,[RAX+0x58]` / `0x141e78f53 SUB RDI,RSI` / `0x141e78f56 SAR RDI,0x6` |
| `+0x180` | "defines changed" byte | `0x141e7908c MOV byte ptr [R13+0x180],0x1` |
| `+0x188` | 3 effect pointers (one per terrain variant) | `0x141da5a0f MOV qword ptr [RDI+R12*0x8+0x188],R13` |

**Effect object** — 0x170 bytes: `0x141e9bbd1 MOV ECX,0x170`, `0x141e9bbd6 CALL 0x1443d5968` (new), `0x141e9bbe3 CALL
0x141cdc110` (ctor). `+0x88` = copy of manager `+0x58` (`0x141e9bc11` → `0x141e9bc2f CALL 0x141cfe320` → `0x141e9bc8b`
→ `0x141e9bca6 CALL 0x141cfe320`); `+0xa0` = per-effect list (`0x141e9bc4c CALL 0x141f2a370` → `0x141e9bcab` →
`0x141e9bcc6`); `+0x8` name (`0x141e9bc64`, `0x141e9bc83 CALL 0x14004eec0`); `+0x152` = arg 6 byte (`0x141e9bc54 MOVZX
ECX,byte [RBP+0xb8]` / `0x141e9bc5b MOV [RAX+0x152],CL`). Update path (`param_8 != 0`): `0x141e9bfb0` → `0x141e9bff3` →
`0x141e9c00e`, then `0x141e9c013` → `0x141e9c02e`. So **anything in manager `+0x58` becomes a define of every effect
created or refreshed through `FUN_141e9b9b0`** (~65 call sites).

Primitives: `FUN_141db4800` search by name (`0x141db4819`, `0x141db4823 SAR RDI,0x6`; body `FUN_14004e920(uVar3*0x40+
lVar1,param_2)`); `FUN_141db46f0` insert-if-absent (`0x141db470b CALL 0x141db4800` / `0x141db4710` / `0x141db4712 JNZ
0x141db47e5`, append via `FUN_141e0d800` / `0x141c37080`); `FUN_141e99930` erase by name (`FUN_141e11700` shift-down,
then vtable `+0x10`); `FUN_141e997c0` insert decimal string (`FUN_1443f1e34(param_3,acStack_50,0x32,10,0)` =
`_itoa_s`); `FUN_141cf18f0` / `FUN_141cb03f0` append one element.

**Global settings → define sync `FUN_141e78ef0`** (1384 bytes, `0x141e78ef0..0x141e79457`): reads three bytes of
`CEngineSettings` (`DAT_1462bc5e8`; ctor `FUN_141c34cd0` stores it `0x141c34fa2`; read `0x141e78f15`) and adds/removes
global entries (value = empty string `0x14504cb43`):

| define | literal | defined when | add / remove |
|---|---|---|---|
| `DISABLE_CLUSTERED_SHADING` | `0x145200798` | `+0xe8 == 0` | `0x141e78f23 CMP [RAX+0xe8],R14B` / `0x141e78f2a JZ 0x141e78fbe`; insert `0x141e790a0`; remove `0x141e78fab` (polarity: `0x141e791e2 XOR BL,BL`, `0x141e79010 MOV BL,0x1`, `0x141e7901d JZ 0x141e790c9`; `0x141e78f89 JZ 0x141e790c9`) |
| `HDR_ENABLED` | `0x14520ade8` | `+0xe9 != 0` | `0x141e790db` / `0x141e790e2 JZ 0x141e791f0`; insert `0x141e791c0`; remove `0x141e7926b` (`0x141e79240`, `0x141e7924d JZ 0x141e7927d`) |
| `USE_COMPLEX_LIGHTING` | `0x14520adf8` | `+0xea != 0` | `0x141e7928f` / `0x141e79296 JZ 0x141e793a0`; insert `0x141e79370`; remove `0x141e79417` (`0x141e793ec`, `0x141e793f9 JZ 0x141e79429`) |

Callers of `FUN_141e78ef0`: **none by code**; only data word `0x145207e90` in a shader-manager table (neighbours
`0x145207e58 FUN_141e78ed0`, `0x145207e78 FUN_141e794b0`, `0x145207ea0 FUN_141e79460`, `0x145207eb0 FUN_141e76e80`) —
INFERRED settings-change callback; selector **OPEN** (bases probed in `0x145207c00..0x145207ef8`: `0x145207c00`,
`0x145207c98`, `0x145207cb0`, `0x145207cd8`, `0x145207d00`, `0x145207d68`, `0x145207d88`, `0x145207da8`, `0x145207dc0`,
`0x145207de8`, `0x145207df0`, `0x145207e18`, `0x145207eb0`; none attributable).

State from one integer `CEngineSettings+0x50` (`0x141c35034 CALL 0x141c35c60` → `FUN_14f8db900`; `0x14f8db933`,
`0x14f8db954`, `0x14f8db956 JZ 0x14f8dba1e`, `0x14f8db95c MOV [RDI+0xea],1`, `0x14f8db96c MOV word [RDI+0xe8],0x101`,
`0x14f8db9d6 … 0x100`, `0x14f8dba1e … 0`, `0x14f8dba27 MOV [RDI+0xea],0`):

| `+0x50` | `+0xe8` | `+0xe9` | `+0xea` | `DISABLE_CLUSTERED_SHADING` | `HDR_ENABLED` | `USE_COMPLEX_LIGHTING` |
|---|---|---|---|---|---|---|
| 0 | 0 | 0 | 0 | defined | — | — |
| 1 | 0 | 1 | 1 | defined | defined | defined |
| ≥ 2 | 1 | 1 | 1 | — | defined | defined |

Ctor default `+0x50 = 0x7fffffff` (`0x141c34d78`) → "≥ 2"; config applier `0x141c35959 MOV [RBX+0x50],EAX` (`EAX =
[RDI+0x10]` at `0x141c35956`). **`USE_COMPLEX_LIGHTING` is defined for `fx/terrain.fx` unless `+0x50` is 0** (via the
`+0x88` copy; the terrain registrar never emits it).

**`FUN_141e98260`** (same manager vector and `+0x180` byte; callers `0x141d2ea42` with `R13` — `0x141d2e9ff`,
`0x141d2ea0f`, `0x141d2ea13 CALL 0x141db46f0` — and `0x141d59ad2` from the shader-version builder that emits
`DX_VERSION`, `VS_VERSION`, `HS_VERSION`, `DS_VERSION`, `GS_VERSION`, `PS_VERSION`, `FX_VERSION`, entry `0x141d58204
MOV RBX,RCX`, strings `0x141d5846c … 0x141d59a3f`; same instance INFERRED):

| define | literal | value | evidence |
|---|---|---|---|
| `RD_FX_VERSION` | `0x14520be80` | `"0_131"` (`"%d_%d"`, 0, 0x83) | `0x141e9840c MOV R9D,0x83` / `0x141e98412` / `0x141e98415 LEA RDX,[0x145076d14]` / `0x141e98420` / `0x141e98480` |
| `SHADER_QUALITY` | `0x14520be90` | decimal of `CEngineSettings+0x68` | `0x141e9871c` / `0x141e98723 MOV EBX,[RAX+0x68]` / `0x141e98741 CALL 0x141e997c0`; refs `0x141e98517`, `0x141e986f5`, `0x141e98726`; found by raw byte scan of all initialised blocks (not a defined string) |
| `SHADER_AA_SAMPLES` | `0x14520b878` | `1 << min(q, 2)` | `0x141e98777 MOV ECX,0x2` / `0x141e9877c` / `0x141e9877e CMOVC` / `0x141e98786 SHL EBX,CL` |
| `MSAA_ENABLED` | `0x14520b8a0` | empty | `0x141e989ad` |
| `SHADER_LEAN` | `0x14520b820` | empty | `0x141e98c84` |
| `ENABLE_TOOL_DEBUG_SHADERS` | `0x14520b830` | empty | `0x141e98d40` |

`+0x68`: ctor `0x141c34da2 = 0x7fffffff`; applier `0x141c3597b MOV [RBX+0x68],R8D` clamped `0x141c358b3 CMOVLE` against
`0x141c35845 MOV R8D,0x2` (INFERRED `min(config,2)` → 0/1/2); re-add on dirty bit `0x141c3590b OR dword ptr
[RBX+0x1b0],0x100` (compare `0x141c35905`). Runtime value not read.

**Terrain registrar `FUN_141da5990`** (= `RegisterTerrainTechnique`, §3.3 table): callers `0x141c647e7`
(`FUN_141c647c0`, writes `DAT_1462bc670+0x28/+0x2c/+0x30/+0x34` from `param_2[0..3]`, so flags `+0x29..+0x34` are bytes of
that block — meanings OPEN), `0x141da4ff5` (`FUN_141da4f80`, also registers `constants_terrain.fxh`), `0x141da5795`
(`FUN_141da5770`, only if `DAT_1462bc5e8 + 0x1b0 & 0x20`; that bit's writer OPEN). R14 = settings (`0x141da5a17`);
`TERRAIN_BAKED_TEX_SIZE` formatted by `FUN_141e09c60` → `FUN_140050d00(…,&DAT_1451e3b3c,"%u")`. A **feature** virtual
call gates defines 2–6: `0x141da5a45 MOV RCX,[0x1462bc5e0]`, `0x141da5a4c`, `0x141da5a51 CALL [RAX+0x80]`, `0x141da5a57
MOVZX ESI,AL` (checks `0x141da5a5e`, `0x141da5a64`, `0x141da5a66`, `0x141da5b0f`, `0x141da5b15`, `0x141da5bcd`,
`0x141da5c85`, `0x141da5d3d`); target **OPEN** (`DAT_1462bc5e0` null statically, written in `FUN_141cd0d80`,
`FUN_141cd0e30`, `FUN_141cd0ea0`, `FUN_141d1fcd0`, `FUN_141d445f0`). Emission sites: `0x141da5a85 CALL 0x14004f950`
(DIFFUSE), `0x141da5b33`, `0x141da5beb`, `0x141da5ca3`, `0x141da5d5b`, `0x141da5dfc`, `0x141da5e9d`, `0x141da5f4c`,
`0x141da5fed` (DISABLE_CLUSTERED_SHADING, inverted: `0x141da5fd2 JNZ 0x141da606f`), `0x141da608e`, `0x141da612f`,
`0x141da61d0`; jumps `0x141da5de1`, `0x141da5e82`, `0x141da6073`, `0x141da6114`, `0x141da61b5`, `0x141da624b`; name
selection `0x141da6264 MOV RDX,[RDX+R12*0x8]`, `0x141da626c CALL 0x140051850`, `0x141da629e MOV RCX,[0x1462bc728]`.
No `SHADER_QUALITY`, `USE_COMPLEX_LIGHTING` or `HDR_ENABLED` is emitted by it.

Separate string: `FUN_141e9b9b0` builds (`0x141e9ba4e CALL 0x141db4870`) a string for `FUN_141f78140`
(`FUN_141f78140(DAT_1462da2d8, …, param_6 + 0x10 | 2, 0)`) holding only the effect name, an empty default and the
**per-effect** pairs (`|`, `;`, `=`); the global list stays at `+0x88`. This is a different string from the hash3 text
(`FUN_141db4be0`, §3.3), which does include the globals — see §C.

## 7. The shader manager and the DX12 load path — `rd3d::CShaderManager12`

Source: `reference/testings/RD3D-SHADERMANAGER.md` (2026-11-02; Ghidra 12.2 headless, `ghproj_shadermgr`,
`-readOnly -noanalysis`; scripts `DecompS.java`, `AsciiFind.java`, `RipScan.java`, `PtrTo.java`, `ByteFind.java`,
`CallScan.java`, `Callers.java`, `CallersSym.java`, `Vtable.java`, `Ctx.java`, `HexDump.java`; 53 raw decompiles in
`RD3D-SHADERMANAGER-DECOMPILED.txt`). Markers: **named** (`rd3d::Class::Method` literal), **file-attributed**
(`.cpp` + line), **inferred**, **observed**. Only two methods are literal-named; everything else is structural
(INFERRED names, CONFIRMED bodies).

### 7.1 Identity

| item | value |
|---|---|
| manager id | **4** in `CRenderEngine12::CreateManager(int id)` |
| factory | `0x141d378e0` (`switch (id)`, cases `0, 2, 3, 4, 5, 6, 0x26`, default → `0x141c3dd70`), vtable slot **7** of `0x1451f3fb8` |
| ctor | inline in case 4 (no separate symbol); base ctor `CShaderManager::CShaderManager` `0x141e97670` |
| size | **`0x260`** |
| vtables | primary **`0x1451f2fa0`** (28 slots, COL `0x1451f3080`), secondary **`0x1451f3088`** (15 slots, COL `0x1451f3100`, at `+0x08`) |
| singletons | `DAT_1462d7880` (`CShaderManager12`), `DAT_1462bc728` (`CShaderManager` base), device `DAT_1462bc600` (`+0x1f8` = `ID3D12Device*`) |

Named: `rd3d::CShaderManager12::GetD3DRootSignature` `0x141d5a0d0` (`ShaderManager12.cpp` lines `0x1cf` / `0x1d9`),
`rd3d::CShaderManager::InitDirectories` `0x141e9a040` (`ShaderManager.cpp` lines `0x38a` / `0x391` / `0x3a3`). TU
literal pool `0x1451f8e78 … 0x1451f9030`: `0x1451f8ef8 "CShaderManager12"` (name, not a `__FUNCTION__` tag),
`0x1451f8f10 "DIRECTX12"`, `0x1451f8f20 "Root signature creation failed!"`, `0x1451f8f48` the named tag, `0x1451f8f78
"Root signature serialization failed: {}"`, `0x1451f8fb0
"D:\Projects\Anno7\Source\Components\RenderEngine\DirectX12\Manager\ShaderManager12.cpp"`, `0x1451f9008` next TU.

Render-engine vtable `0x1451f3fb8`: [0] `0x141d376e0` deleting dtor (0x410), [2] `0x141c42170` pass loop, [4]
`0x140068c00` `return 0`, [5] `0x141d37730` CreateDevice (new 0x330, vtable `0x1451f3b70`, sets `DAT_1462bc600`), [6]
`0x141d1d0a0` → `0x141c3e920`, [7] `0x141d378e0` CreateManager, [8] `0x141d37e10` (vtable `0x1451f2de8`), [9]
`0x141d37ed0` (new 0x18, vtable `0x1451f3288`), [10] `0x14566bb40` COL. Manager slot **INFERRED** `CRenderEngine +
0xf0 + 4*8 = +0x110` (40-entry table `+0xf0 .. +0x230`; `+0x230 .. +0x300` is the 26-entry **renderer** table indexed
in `0x141c42170`); the fill loop is NOT FOUND (`ByteFind` of ten `488984dff0000000`-style encodings and
`488b84??f0000000` → 0 hits; no caller of `0x141d378e0`). Contradicts `archive/testings/CRENDERENGINE.md` §3 (§C).

Case-4 body: `new(0x260)` (`FUN_1443d5968`) → `FUN_141e97670` → vtables; `+0x208` effect list (sentinel 0x28),
`+0x210` size; mutex new(0x30) (`DAT_144ec95c0`) + name `FUN_1443f16a0(…, 0x11, "CShaderManager12")` at `+0x220`;
`+0x228` effect map (0x48 sentinel); `+0x238` root-sig map (0x38); `+0x248/+0x250/+0x258` sampler vector;
`DAT_1462d7880 = this`; `+0x200 = 0`; `+0x218 &= 0xfe`.

### 7.2 Object layout

Base `0x000 … 0x1ff` (from `0x141e97670`): `+0x000` vtable (base `0x1452071f0`), `+0x008` secondary (base
`0x1452072d8`), `+0x010` `L"CShaderManager"`; `+0x048` `CShaderIncludes*` (new 0x70, vtable `0x1451fa800`); `+0x050`
`CShaderFiles*` (new 0x50, vtable `0x1451faaf8`); `+0x058` `CShaderDefines*` (new 0x20, vtable `0x1451fabf8`; 0x40-byte
`{name, value}` vector — the global define list of §6.6); `+0x060` nine directory strings `+0x60, +0x80, +0xa0, +0xc0,
+0xe0, +0x100, +0x120, +0x140, +0x160`; `+0x180` defines-changed byte; `+0x184` async request id (`FUN_1400c9920`, -1
idle); `+0x188` shader-file map (node 0x48, key node+0x20, `CShaderFile*` node+0x40); `+0x198` include map (node 0x28);
`+0x1a0` count; `+0x1a8/+0x1b0/+0x1b8` loaded-object vector; `+0x1c0/+0x1c8/+0x1d0` second vector; `+0x1d8`, `+0x1e8`
maps (node 0x40); `+0x1f8` u16 reload flags.

`CShaderManager12` `0x200 … 0x25f`: `+0x200` `CPSOCreator12*` (new 0x90, vtable `0x1451f34a0`, lazy in slot 3);
`+0x208`/`+0x210` pending-effect list; `+0x218` dirty bit0; `+0x220` one mutex for both maps; `+0x228`
`std::map<wstring, CEffectFile*>` **compiled-effect cache**; `+0x238` `std::map<u64, RootSigEntry>` **root-signature
cache**; `+0x240` size; `+0x248` `vector<D3D12_SAMPLER_DESC>` (stride 0x34) static samplers.

`CPSOCreator12` (from `0x141d57a40`, `0x141d4b880`): `+0x08` live PSO map (node 0x30), `+0x18` retired map, `+0x30`
list, `+0x50` disk-cache state (`+0x08` dirty, `+0x10` file name), `+0x58` last-save frame, `+0x60` / `+0x64` async ids,
`+0x68` name `"CPSOCreator12"`, `+0x80` count, `+0x84` cache valid.

### 7.3 Primary vtable `0x1451f2fa0`

| # | target | meaning |
|---:|---|---|
| 0 | `0x141d57930` | deleting dtor (clears singleton; `FUN_140e64f70`, `FUN_1408fb9b0`, `FUN_140091650`, `_Mtx_destroy`, `FUN_140078790`, `FUN_141e97b50`) |
| 1, 2, 5 | `0x14006b010` | stub `return this` |
| 3 | `0x141d57a40` | **Create** — `FUN_141e97d00` PreCreate, then `CPSOCreator12` (sentinels, async reqs, vtable `0x1451f4010` helper) and `FUN_141d51e90` Init (§9.2) |
| 4 | `0x141d57c60` | **Release** — `FUN_141e97e60`, `FUN_141d511d0`, drains root-sig cache (only place it is destroyed) |
| 6–9, 13, 14 | `0x14004ee00` | `_guard_check_icall` placeholders |
| 10 | `0x141e98090` | base per-frame update (reload scan, compile pump) |
| 11 | `0x141e98230` | `GetResourceCount` = `(1c8-1c0)/8 + (1b0-1a8)/8 + *(u32*)(+0x1a0)` |
| 12 | `0x141d57d80` | **Update** — finalise effects, re-scan files if `+0x218 & 1`, tick creator `FUN_141d51410`, flush `pso_cache.xml` (§9.2) |
| 15 | `0x141d581e0` | **SetShaderModelDefines** |
| 16, 17 | `0x140068c00` | `return 0` |
| 18 | `0x141d59b00` | new(0x48), vtable `0x1451f3930` |
| 19 | `0x141d59b60` | new(0x88), vtable `0x1451f3970` (`+0x40 = -1`) |
| 20 | `0x141d59be0` | new(0xa8), vtable `0x1451f3878` |
| 21 | `0x141d59c80` | new(0x1b0), vtable `0x1451f38c0` — **`CEffectFile12`** (base ctor `FUN_141e306b0`) |
| 22 | `0x141d59cc0` | new(0x370), vtable `0x1451f3a68` — **`CEffectFilePass12`** (base ctor `FUN_141e2ab30`) |
| 23 | `0x141d59d30` | new(0x88), vtable `0x1451f38f0` — technique/state-block node |
| 24 | `0x141d59dd0` | new(0x1b0), vtable `0x1451f36f8` (`FUN_141cdde10`) |
| 25 | `0x141d59e80` | `InvalidateShaderCache` — `+0x218 \|= 1` |
| 26 | `0x141d5a6b0` | **CollectStaticSamplers** → `D3D12_SAMPLER_DESC` at `+0x248` (slot = sampler byte `+0x41`; Filter `+0x48`, AddressU/V/W `+0x4c/+0x50/+0x54`, MipLODBias `+0x58`, MaxAnisotropy `+0x5c`, ComparisonFunc `+0x60`, BorderColor from `+0x64`/`+0x70` vs `DAT_14550d868`, MinLOD `+0x74`, MaxLOD `+0x78`; resize via `FUN_141d7aaa0`) |
| 27 | `0x141d5a820` | **UnloadEffect** (`FUN_141d6e610`; cancel `FUN_1400c9fe0`) |

Secondary `0x1451f3088`: [0] `0x141d81454` adjustor dtor, [1] `0x141fbef30`, [6] `0x141e98e30` init/attach, [10]
`0x141fbefc0` release, [11] `0x141e98f90`, [12] and [14] `0x1400783c0`; others placeholders. `0x1451f3108` starts the
next class (`0x141d57680`).

### 7.4 Defines set by the manager

`SetShaderModelDefines` `0x141d581e0`: returns if `"DIRECTX12"` already present; else adds it and switches on feature
level `*(int*)(DAT_1462bc600 + 0x200)`: `0xb000` → `DX_VERSION` `DAT_1451f6ecc`, versions `DAT_1450dfe28`, `*_5_0`;
`0xb100` → `DAT_1451f6f8c`, `5_0`; `0xc000` → `DAT_1451f8ef0` / `DAT_1451f8ef4`, `*_5_1`; `0xc100` → `DAT_1451f8f74`,
`5_1`. So 5_0 vs 5_1 depends only on the feature level, and the defines select the `.fxo` variant (§3.3). Every write
via `CShaderManager::SetDefine` `0x141e99740` (`FUN_141db4800` present? → `+0x180 = 1` → `FUN_141db46f0` → notify
`vtable+0x10`). `InitQualityDefines` `0x141e98260` (§6.6) adds `RD_FX_VERSION`, `SHADER_QUALITY`, `SHADER_AA_SAMPLES`,
`MSAA_ENABLED`, `DISABLE_EYE_ADAPTATION`, `SHADER_LEAN`, `ENABLE_TOOL_DEBUG_SHADERS`.

### 7.5 Directories — `InitDirectories` `0x141e9a040` (named)

`base` = application dir (`FUN_14007b0c0` / `FUN_14004e610`); if `base + L"data/shaders/"` exists (`FUN_14007c610`)
`this[0x60] = base`; log `"Effect file root dir: '{}'"` (line `0x38a`); without an override path (`this[0x20] == 0`)
log `"Using precompiled shader path: '...'"` (line `0x3a3`) and set the six slots `+0xc0, +0xe0, +0x100, +0x120,
+0x140, +0x160` = `this[0x60] + L"data/shaders/"`; else take the engine path `this[0x10]`, normalise `\` → `/`, strip
drive, make absolute, copy to the six slots; append trailing separators. `+0xe0` builds `pso_cache.xml` (§9.2).
`PreCreate` `0x141e97d00`: async handle, `InitDirectories`, include dir `data/shaders/include/` + `*.fxh`, three setup
calls. Release `0x141e97e60`; dtor `0x141e97b50`.

### 7.6 Load path: `.fxo` record → effect cache → root signature → PSO

1. The `.fxo` FileDB v3 record is walked; the `CEffectFile12` node visitor (vtable `0x1451f3780`): [4] `0x141d4a4c0`
   RootSignature assignment (`"RootSignature assignment must have exactly one assignment value!"`), [5] `0x141d4a660`
   **LoadEffect**, [6] `0x141d24e90`, [7] `0x141d48f10`.
2. `LoadEffect` `0x141d4a660`: name = child(0) (`vtbl+0x70` / `+0xb8`); lock `+0x220`; `GetEffect` `0x141d59e90`; if
   new: OR root-signature flag `u16`s looked up in `effect + 0x190` (`0xffff` = all; miss logs `"Invalid root-signature
   flag: %s"`) into stage mask `+0x58`; root-sig element list `+0x60` from child(2) via `FUN_141d4adc0` /
   `FUN_141d4abc0` / `FUN_141d4afc0`.
3. `GetEffect` `0x141d59e90`: map `+0x228` hit, or `new(0xa0)` + `FUN_141d63bc0(e, name, hasOwnRootSig, 0)`, reserve 6.
4. Passes: slot 22 makes `CEffectFilePass12`; its deserializer `0x141e2b030` (§2.2) fills blobs at `+0x2f8` / `+0x300`
   / `+0x308` / `+0x310` / `+0x318` / `+0x320` (ID3DBlob-like: `vtbl+0x18` pointer, `vtbl+0x20` size).
5. `CEffectFile12::Finalize` `0x141d4ef90` (vtable[2] of `0x1451f38c0`): compiled effect `+0x1a8` (shared flag `+0x5d`);
   name `"%ls | %s[ | %u passes]"`; `FUN_141d652e0` copies root-sig decl; stage mask from `0x3f` clearing bit i+1 per
   absent blob (`0x02` VS … `0x20` PS); `FUN_141d475d0` (AddPass) per pass on `+0x328`; `FUN_141d63cc0` builds the
   root signature; then per-pass `(*(*p + 0x18))(p, owner)`.
6. `BuildRootSignature` `0x141d63cc0`: skip if mask `0xffff`, shared, or own (`+0x40`); `NumParameters` `+0x70`;
   per element (stride 0x28) copy into `D3D12_ROOT_PARAMETER`, root cost at `+0x5a` (table +1, constants +N, CBV/SRV/UAV
   +2), de-duplicate ranges by (type, count, base register, space); `compiled+0x48 = GetD3DRootSignature(&desc,
   &compiled+0x50)`; bindings table `+0x78` (0x30 stride), list `+0x90`; merge via `FUN_141d654d0` (kind 1/2/3).

`GetD3DRootSignature` `0x141d5a0d0` (uses `DAT_1462d7880`, ignores `this`): FNV-1a-32 (`0x811c9dc5`, `0x1000193`) over
`Flags` (`desc+0x20`), all static samplers (13 dwords each), every parameter (table: `ShaderVisibility` + 5 dwords per
range; else 8 dwords); lock; map find; miss → `FUN_141d6d0b0` inserts `{valid=0, sig=0}`, `D3D12SerializeRootSignature(…,
VERSION_1, …)`, device `vtbl[0x80/8]` CreateRootSignature (nodeMask 1, `IID_ID3D12RootSignature` `0x1451f2e28` =
`{C54A6B66-72DF-4EE8-8BE5-A946A1429214}`, bytes `66 6b 4a c5 df 72 e8 4e 8b e5 a9 46 a1 42 92 14`); failures log at
`ShaderManager12.cpp:0x1cf` / `0x1d9`. No size cap, no eviction; identical descriptors share one root signature.

DXBC consumption: `CShaderFiles` vtable `0x1451faaf8` — [0] `0x141db5020` dtor, [6] `0x141db5570` compile/parse one
file, [10] `0x141fbefc0`, [11] `0x141db5860` path split. Slot 6: if `file+0x41` valid and blob `+0x38`, wrap in a stream
object (vtable `0x145050ad8`, init `FUN_144416a90`) and call `FUN_141e15820(this + 0x40, …, file->+0x58, …, 4, stream)` —
the DXBC container reader (RDEF/ISGN/OSGN/STAT/SHDR → input layout, cbuffer map). (Note: `0x145050ad8` / `0x144416a90`
are the MD5 object vtable / `MD5_Update` in §3.3 — the "stream" reading here is INFERRED and conflicts; §C.)
`CShaderIncludes` holds the `*.fxh` set.

**No `ID3D12Device::Create*Shader`** exists in this layer: the blobs go straight into the PSO desc
(`CreateGraphicsPipelineStateObject` `0x141d4ba70`). `D3DCompile` / `D3DCreateBlob` are imported (IAT `0x159a44190` /
`0x159a44180`) but their thunks `0x159a3b146` / `0x159a3b154` have no caller (`CallScan`, `RipScan`) — dead imports.
`"// Referencing precompiled binary file \""` (`0x1451ec538`): even source mode only references the `.fxo` blob.

| blob | pass offset | stage |
|---|---|---|
| 0 | `+0x2f8` | VS |
| 1 | `+0x300` | HS |
| 2 | `+0x308` | DS |
| 3 | `+0x310` | GS |
| 4 | `+0x318` | PS |
| 5 | `+0x320` | extra (compute / custom PSO, `0x141d4b620` → `FUN_141d51bc0`), not in the graphics hash |

Input layout `CEffectFilePass12::BuildInputLayout` `0x141d4d050` (586 bytes, `EffectFilePass12.cpp`): `FUN_141d4cdc0`
declaration → `FUN_141db6a70` 0x24-byte records → `D3D12_INPUT_ELEMENT_DESC` (0x20): semantic table **`0x1451fd4a0`**
(0 `SV_POSITION` `0x1451ec520`, 1 `NORMAL` `0x1451ec570`, 2 `TANGENT` `0x1451ec568`, 3 `BINORMAL` `0x1451ec5c0`, 4
`TEXCOORD` `0x1451ec5b0`, 5 COLOR-class `0x1451ec644`, 6 `BLENDWEIGHT` `0x1451ec638`, 7 `BLENDINDICES` `0x1451ec658`),
format via `0x1451f4f30` (EFormat → DXGI), slot class `0x1451f4038`. Owned by the effect-pass TU, not the manager.
`DebugCheckRenderTargetFormat` `0x141d4d2a0` (file-attributed).

Singleton sites (`RipScan 0x1462d7880`, 12 total): `0x141d37c4b` (`0x141d378e0`), `0x141d4a54d` (`0x141d4a4c0`),
`0x141d4a6d2` (`0x141d4a660`), `0x141d4b73c` (`0x141d4b620` CreatePSOs), `0x141d4b8bc` (`0x141d4b880` ReleasePSOs),
`0x141d4bf52` (`0x141d4ba70`), `0x141d59ebd` (`0x141d59e90`), `0x141d5a101` (`0x141d5a0d0`), `0x141d63e11` and
`0x141d63ec8` (`0x141d63cc0`), `0x141d660d9` and `0x141d6611a` (`0x141d65f60`).

PSO lifetime: `ReleasePSOs` `0x141d4b880` decrements `PSO+0x50`, moves to the retired map with frame stamp
`DAT_1462bc608+0x5b0`; `CreatePSOs` `0x141d4b620` builds 8 PSOs at `+0x330..+0x368` (one per state block). Hot reload:
`0x141e98090` every frame; if `+0x1f8 != 0` walk `+0x188`, files whose name lacks `L"gui"` (`0x14520be78`; tested via
`FUN_140051850` / `FUN_140051a30`) get `+0x150` cleared → reload; pump `FUN_141e9c9d0(this, *(u32*)(DAT_1462d7748+0xdc))`;
slot 25 invalidates. Base methods and roles also: `0x141c376e0` `CRenderEngine::CRenderEngine` (0x410, zeroes
`+0xf0..+0x2f8`); `0x141d63bc0` 0xa0 initialiser; `0x141d652e0` CopyRootSignatureDecl; `0x141d475d0` AddPass.
`CShaderDefines` internals and the `BeginTechnique` call chain beyond `FUN_141cdd150` (§10.1) are OPEN.

### 7.7 The effect pass, render state, binding model and post DSL (`RD3D-SHADERS.md`, 2026-11-02)

Source: `reference/testings/RD3D-SHADERS.md` (binary `…\Anno 1800\Bin\Win64\Anno1800.exe`, MD5
`0b7edc7a7b1e1ce32ead3745c2cac177`; Ghidra 12.2 headless `ghproj_shaders`, `-readOnly -noanalysis`; scripts
`DecompS.java`, `AsciiFind.java`, `CallScan.java`, `Trace.java`, `Ctx.java`, `Bytes.java`, `Strings.java`,
`PtrTo4.java`; 62 raw decompiles in `RD3D-SHADER-DECOMPILED.txt`). 14 **named** methods (one log site per TU); the rest
structural. The render-pass graph it also contains belongs to `ANNO1800-16-RENDERER-CORE.md`; it is carried here in
compact form (§7.8) because this source is merged here.

Named: `0x141c3db80` `rd3d::CRenderEngine::DefineRenderPassIO` (×149 from `0x141c398e0`); `0x141c3f7b0`
`rd3d::CRenderEngine::Create` (from `0x141c42600`?); `0x141c40930` `rd3d::CRenderEngine::TestDevice` (retries
`EssentialsLoaded`, 1 s sleep); `0x141c40ce0` `rd3d::CRenderEngine::BeginFrame`; `0x141d4ba70`
`rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject` (from `0x141d4b620`); `0x141d4d2a0`
`rd3d::CEffectFilePass12::DebugCheckRenderTargetFormat` (from `0x141d4b4b0`); `0x141d5a0d0` GetD3DRootSignature;
`0x141e9a040` InitDirectories; `0x141eeafe0` `rd3d::CPostSequenceCompiler::GetGlobalTexture` (from `0x141ee5940`,
`0x141ee5b90`); `0x141eecb50` `rd3d::CPostSequenceCompiler::ParseDefinesString` (from `0x141eebef0`); `0x141eed980`
`rd3d::CPostSequenceCompiler::MarkError` (9 sites); `0x141eef780` `rd3d::CPostSequenceLexer::MarkError` (from
`0x141eee480`, `0x141eef560`); `0x141ef21c0` and `0x141ef23c0` `rd3d::CPostSequenceParser::MarkError` (from
`0x141ef01d0`, `0x141ef05c0`, `0x141ef0840`, `0x141ef11e0`; `0x141ef1bd0`).

**`CEffectFilePass12`** — size **0x370** (`thunk_FUN_1443e9800(param_1, 0x370)`), vtable **`0x1451f3a68`** (class
descriptor `0x1451f3a60`): [0] `0x141d4b370` deleting dtor, [1] `0x141d4b3d0` dtor, [2] `0x141d4b3f0` → `0x141e2ad90`,
[3] `0x141d4b400` Initialize (owner at `+8`, releases 6 blobs, CreatePSOs), [4] `0x141d4b480` IsReady (8 PSOs non-null,
`+0x54` clear), [5] `0x141d4b4b0` SetStateBlock (pick + bind PSO, DebugCheckRenderTargetFormat; helper `0x141e2aed0`),
[6] `0x141d4b5f0` release, [7] `0x141d291b0` notify (via `+0x328`), [8]/[9] `0x14006b010` shared stub, [10] `0x141e2b030`
deserializer (§2.2), [11] `0x141d4b610` → `0x141d4b620` CreatePSOs. Layout: `+0x08` owner, `+0x10` pass definition
(`+0x48` enum, `+0x152` bool), `+0x18` key half, `+0x1c8 + i*0x20` 8 state-block descriptors, `+0x2f8 … +0x320` blobs,
`+0x328` aux object, `+0x330 … +0x368` 8 PSOs, `+0x54` rebuild flag. Others: `0x141d4cdc0` GetVertexSemantics,
`0x141d51bc0` get-or-create, `0x141d53950` invalidate, `0x141d53aa0` cached-blob loader.

`CreateGraphicsPipelineStateObject` `0x141d4ba70` (1427 bytes): no VS/HS/GS → 0; zero a `0x1e4`-byte block
(`FUN_1443d8b60`); FNV-1a 32 over the five blobs (key struct `uStack_2b0/uStack_2a8`, `uStack_280/0x278`,
`uStack_290/0x288`, `uStack_270/0x268`, `uStack_2a0/0x298`); `uStack_7c = (&DAT_1451f4060)[*(int*)(passdef + 0x48) *
4]` ∈ `{1,3,4,4,4}`; `FUN_141d4c010(&DAT_1451f4060, &desc, stateBlock)` (formats, §9.5); `FUN_141d4c330` (render
state); `FUN_141d4d050` (input layout, `>> 5`); `FUN_141d51900(shaderManager+0x200, …)` get-or-create; failure logs
`EffectFilePass12.cpp` line `0x180`. Then `FUN_141d53710`, IID `0x1451f35d0` (see §C on graphics vs compute).
`SetupRenderTargetFormats` `param_3[1]==0` → default framebuffer `DAT_1462bc5e0+0x10` (count), `+0x14` (DSV);
`!=0` → global target `DAT_1462bc750+0x2a0+i*8`, RTV formats from view `+0x38`, DSV `+0x3c`, MSAA from
`DAT_1462bc600+0x318/+0x31c` when `+0x34==6`.

`SetupRenderState` `0x141d4c330`: defaults from `DAT_145f248a4 … DAT_145f24924` through `DAT_1451f39a0`; overrides
`param_3+0x28 .. +0x30`, 0xC-byte `{stateId, value, index}`: 1 `+0x1f0`, 2 `+0x1f8`, 3 `+0x1f4`, 4 `+0x1c4`, 5 `+0x1c8`,
6 `+0x80 + i*0x28` blend enable, 7 `+0x7c`, 8 `+0x78`, 9 `+0x88 + i*0x28` src blend, 0xa `+0x8c` dest, 0xb `+0x90` op,
0xc `+0x94` src α, 0xd `+0x98` dest α, 0xe `+0x9c` op α, 0xf `+0x1fc`, 0x11 `+0x204`, 0x12 `+0x208`, 0x13 `+0x20c`,
0x14 `+0x210`, 0x16 `+0x200`, 0x17 `+0x201`, 0x18 `+0x214`, 0x19 `+0x218`, 0x1a `+0x21c`, 0x1b `+0x220`, 0x1c `+0x1e0`,
0x1f `+0x1d8` (raw), 0x20 `+0x1d0` (raw), 0x21 `+0xa4 + i*0x28` write mask (all `i < 8`). StateId enum emitted from
`EF_RENDER_STATE_BLOCK` / `EF_SETSTATEBLOCK`. (Field labels of this source differ from the D3D12 desc mapping in §9.5 —
§C.) `DAT_1451f39a0` is a shared 192-dword multi-table remapper; first 48: `0, 1, 1, 2, 3, 4, 5, 6, 7, 8, 1, 2, 3, 4, 5,
1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 16, 17, 18, 19, 2, 3, 1, 1, 3, 7, 8, 6, 3, 2, 1, 3, 2, 4, 0, 21, 85, 0`; per-value
names NOT FOUND. `+0x1c0` = `0xffffffff`.

Input-layout format table `DAT_1451f4f30` (DXGI): `R32_FLOAT 41, R32G32_FLOAT 16, R32G32B32_FLOAT 6, R32G32B32A32_FLOAT
2, R16G16_FLOAT 34, R16G16B16A16_FLOAT 10, R8G8B8A8_UNORM 28, R16G16_SINT 38, R16G16B16A16_SINT 14, R16G16_UINT 36,
R16G16B16A16_UINT 12, R32_SINT 43, R32G32_SINT 18, R32G32B32_SINT 8, R32G32B32A32_SINT 4, R32_UINT 42, R32G32_UINT 17,
R32G32B32_UINT 7, R32G32B32A32_UINT 3, 0`; class table `DAT_1451f4038` = `0,1,2,2,3,3,4,3,3`; semantic table
`PTR_s_SV_POSITION_1451fd4a0`.

`DebugCheckRenderTargetFormat`: compares `(&DAT_1451f5920)[view+0x38 / +0x3c]` with the PSO desc; mismatch logs `"Color
render target {} not set in technique '{}' for state block {}. Expected {}!"` (`EffectFilePass12.cpp` lines `0x52` /
`0x57`) with `(&PTR_s_UNKNOWN_145f04a70)[fmt]`.

**`EFormat` → DXGI (`DAT_1451f5920`, `u32[48]`) + names (`PTR_s_UNKNOWN_145f04a70`):** 0 UNKNOWN 0; 1 D16 55; 2 D24S8 45;
3 D32FS8 20; 4 D32F 40; 5 R8G8B8X8 88; 6 R8G8B8A8 28; 7 RF_R8G8B8A8_SNORM 31; 8 R8G8B8A8_SRGB 29; 9 B8G8R8A8 87; 10 A8
65; 11 R8 61; 12 R8G8 49; 13 R8G8B8 88; 14 R5G6B5 85; 15 R24X8 46; 16 R8_UINT 62; 17 R16 56; 18 R16F 54; 19 R16_UINT 57;
20 R32F 41; 21 R32_UINT 42; 22 R16G16F 34; 23 R32G32F 16; 24 R32G32_UINT 17; 25 R32G32B32F 6; 26 R32G32B32_UINT 7; 27
R16G16B16A16F 10; 28 R16G16B16A16_UINT 12; 29 R32G32B32A32F 2; 30 R32G32B32A32_UINT 3; 31 R10G10B10A2 24; 32 R11G11B10F
26; 33 BC1 71; 34 BC1_SRGB 72; 35 BC2 74; 36 BC3 77 (name order 35–38 disputed, §C); 37 BC2_SRGB 75; 38 BC3_SRGB 78;
39 BC4 80; 40 BC5 83; 41 BC6H_UNSIGNED 95; 42 BC6H_SIGNED 96; 43 BC7 98; 44 BC7_SRGB 99; 45 NULL 0; 46 RTT_BACKBUFFER 0;
47 RTT_DEFAULT 0. DXGI checks: `D16_UNORM=55`, `D24_UNORM_S8_UINT=45`, `D32_FLOAT_S8X24_UINT=20`, `D32_FLOAT=40`,
`B8G8R8X8_UNORM=88`, `R8G8B8A8_UNORM=28`, `R8G8B8A8_SNORM=31`, `R8G8B8A8_UNORM_SRGB=29`, `B8G8R8A8_UNORM=87`,
`A8_UNORM=65`, `R8_UNORM=61`, `R8G8_UNORM=49`, `B5G6R5_UNORM=85`, `R24_UNORM_X8_TYPELESS=46`, `R8_UINT=62`,
`R16_UNORM=56`, `R16_FLOAT=54`, `R16_UINT=57`, `R32_FLOAT=41`, `R32_UINT=42`, `R16G16_FLOAT=34`, `R32G32_FLOAT=16`,
`R32G32_UINT=17`, `R32G32B32_FLOAT=6`, `R32G32B32_UINT=7`, `R16G16B16A16_FLOAT=10`, `R16G16B16A16_UINT=12`,
`R32G32B32A32_FLOAT=2`, `R32G32B32A32_UINT=3`, `R10G10B10A2_UNORM=24`, `R11G11B10_FLOAT=26`, `BC1=71`, `BC1_SRGB=72`,
`BC2=74`, `BC2_SRGB=75`, `BC3=77`, `BC3_SRGB=78`, `BC4=80`, `BC5=83`, `BC6H_UF16=95`, `BC6H_SF16=96`, `BC7=98`,
`BC7_SRGB=99`. Past index 47 unrelated data (a second table at index 52: `1,2,3,4,5,10,11,12,33,34,35,36`).

**Binding model (CONFIRMED by strings + decompile):** the effect-language token list is one string at `0x145210570`
(`EF_TECHNIQUE EF_PASS EF_RENDER_STATE_BLOCK EF_SETSTATEBLOCK EF_SETVERTEXSHADER EF_SETHULLSHADER EF_SETDOMAINSHADER
EF_SETGEOMETRYSHADER EF_SETPIXELSHADER EF_SETCOMPUTESHADER EF_CBUFFER EF_CONSTANT_BUFFER EF_STRUCTURED_BUFFER
EF_APPEND_STRUCTURED_BUFFER EF_RW_STRUCTURED_BUFFER EF_BYTE_ADDRESS_BUFFER EF_RW_BYTE_ADDRESS_BUFFER EF_TEXTURE1D
EF_TEXTURE1DARRAY EF_TEXTURE2D EF_TEXTURE2DARRAY EF_TEXTURE2DMS EF_TEXTURE2DMSARRAY EF_TEXTURE3D EF_TEXTURECUBE
EF_TEXTURECUBEARRAY EF_RW_TEXTURE1D EF_RW_TEXTURE1DARRAY EF_RW_TEXTURE2D EF_RW_TEXTURE2DARRAY EF_RW_TEXTURE3D
EF_SAMPLER_STATE_BLOCK EF_DESCRIPTOR_TABLE EF_ROOT_CONSTANT EF_ROOT_DESCRIPTOR EF_ROOTSIG EF_ROOTSIG_FLAGS
EF_ROOTSIG_PARAM_CBV EF_ROOTSIG_PARAM_SRV EF_ROOTSIG_PARAM_UAV EF_ROOTSIG_PARAM_SAMPLER EF_ROOTSIG_PARAM_CONSTANT
EF_ROOTSIG_PARAM_CONSTANT_BITS EF_ROOTSIG_PARAM_DESCTABLE EF_ROOTSIG_DESCTABLE_NUMDESCS EF_ROOTSIG_REGISTER_SPACE
EF_ROOTSIG_SHADER_VISIBILITY EF_ROOTSIG_STATIC_SAMPLER EF_REGISTER EF_SHARED_CONTEXT EF_SHARED_GLOBAL EF_GLOBAL_TABLE
EF_MATERIAL EF_UNIFORM EF_CONST EF_EXTERN EF_STATIC EF_STRUCT EF_ENUM EF_SCOPE EF_OFTEN_CHANGED EF_PASS_FUNC_STATS
EF_RAYTRACE_ACCEL_STRUCTURE EF_GROUP_SHARED EF_IN EF_OUT EF_INOUT EF_RETURN EF_VOID EF_TYPE EF_INT EF_FLOAT EF_STRING
EF_ID EF_UNORM EF_SNORM EF_LANG_CHAR EF_WS EF_COMMENT EF_ASSIGN …EF_SEMICOLON`; `Strings ".fxo"` → 0 hits). **No
hard-coded `b/t/s/u` register map in the binary**: slots come from the compiled effect. Root-signature builder
`0x141d63cc0` reads the declaration vector `+0x60 .. +0x68` (stride 0x28: `+0x08` type 0…4 = table / 32-bit constants /
CBV / SRV / UAV, `+0x10` range count, `+0x18` ranges stride 0x14, `+0x20` space/visibility), parameter stride 0x20,
cost at `+0x5a`, signature at `+0x48`, built flag `+0x40`; static samplers `+0x10`/`+0x18`, stride 0x34. Constant
buffers are resolved **by name**: `0x141e68960` (`cbPerFrame`, `cbCamera`; vectors `+0xd8/+0xe0`, `+0xf0/+0xf8`,
`+0x108/+0x110`), `0x141d1d620` (`cbPerContext`, `FUN_141e67170(manager, name, …)`, cached `+0x148`, valid `+0x140`),
`0x141e7bdb0` / `0x141e7c1a0` (`cbMaterial<X>` ↔ `bMaterial<X>`, 0x38 stride), `0x141de41e0` (`cbTerrainRenderParams`,
`cbTerrainNode`, `cTerrainSubSurfaceTex`, `cTerrainVegetateDiffTex`, baked arrays, node maps); comparison
`FUN_14004e920(entry+8, name)`. Post uses positional `cTexture%i` (`0x141eea1e0`).

**Post-sequence DSL** (`PostSequenceCompiler.cpp`, `PostSequenceLexer.cpp`, `PostSequenceParser.cpp`; the chain is data,
no C++ per post effect): `new <w> <h> <RF_format> [..6]` (`0x141eea7c0`; "Currently only rendertarget-creation function
>new< supported."); `shade <dest> <technique> "<DEFINES>"` (`0x141eebef0`, graphics, MRT0 only; defines quote parsed by
`ParseDefinesString` — "Malformed Defines-List : \"{}\"."); `execute <dest> <input>` (`0x141eec500`, compute);
`setTexture <n> <fileName|rendertarget|g_Input>` (`0x141eea1e0`); `timeQuery { … }`; `if (var)` / `if (!var)`
(`0x141ef05c0`); `{ }` blocks (`0x141ef11e0`, close `0x141ef1bd0` "Did not close Block:"); `x[i]` with i in [0,9];
`&directive`; globals `g_Input`, `g_Result` (ping-pong, `GetGlobalTexture`); assignment form `dest = shade(...)` /
`dest = execute(...)` (`0x141eebc10`, lvalue `0x141eee2f0`); "No executable Statements found in sequence", "You exceeded
the maximum local- or the maximum input-MRT count" (top compiler `0x141ee93f0`, inferred); block dispatch `0x141ee9ef0`
("Unknown BlockType."); lexer `0x141eee480`, number lexer `0x141eef560`; expect-token `0x141ef01d0`; rvalue
`0x141ef0840`. Settings keys found by `AsciiFind` (`BloomBrightness`, `BloomBias`, `ToneMappingEnabled`, `Exposure`,
`ToneMappingWhite`, `ToneMappingMaxLinear`, `GlowBrightness`, `NightGlowBrightness`, `SMAA`, `Anti-Aliasing`,
`PostEffects`, `LUTTexturePath`) sit in the `CEngineSettings` table `0x1451e8f08…0x1451e9118` with no code refs
(→ `ANNO1800-17-GRAPHICS-SETTINGS.md`). Wrappers `0x141e97d00` / `0x141ee5940` / `0x141ee5b90`: 345 / 187 / 644 bytes.

### 7.8 Render-pass graph (compact; owner `ANNO1800-16-RENDERER-CORE.md`)

`CRenderEngine::Create` `0x141c3f7b0` → `FUN_141c37c30` (26 renderers, `RenderEngine.cpp`) → `FUN_141c389b0` (70
`AddRenderPass(engine, passId, materialId, callback, name)` calls through `FUN_141c3d9f0`, frame order; 91 after the 4×
shadow expansion) → `FUN_141c398e0` (75 global targets, 149 `DefineRenderPassIO`). Pass list (passId/material:
name callback): `0xe`/2 Dynamic vegetation generation (none); `0xb` Z pre-pass — Terrain `0x141c39320`, Streets
`0x141c39330`, Decals `0x141c39340`, CutOut `0x141c39350`, Model `0x141c39360`, Props `0x141c39370`; `0xd`/0x18 SDSM
`0x141c39380`; 9/10 Wave Particles `0x141c39390`; 10 Model SSR (Z) `0x141c393a0`, Model SSR `0x141c393b0`, Inland Water
SSR `0x141c393c0`; `0x12` Water FFT `0x141c393d0`, Physical waves `0x141c393e0`, SSAO `0x141c393f0`; 4–7 shadows ×4
partitions (Terrain/CutOut/Cloth/Physics/Ghost/Model/Props Shadow, `0x141c39400…`); 8 Model `0x141c394e0`, Prop
`0x141c394f0`, Terrain `0x141c39500`, Cloth `0x141c39530`, Particle `0x141c39540` Reflection; 2 Terrain `0x141c39550`,
Decals before Streets `0x141c39590`, Streets `0x141c395a0`, Decals after Streets `0x141c395b0`, Debug `0x141c395c0`,
Models `0x141c395e0`, Props `0x141c395f0`, Cloth `0x141c39600`, Distance Cluster `0x141c39610`, Underwater
`0x141c39620`, Physics `0x141c39630`, Opaque Ghost `0x141c39640`, Sky `0x141c39680`, Transparent Models before Water
`0x141c39690`, Early Particles `0x141c396a0`, Opaque Arrows `0x141c396b0`, Copy Default `0x141c396e0`; 16/8 Ocean
`0x141c396f0`; 3 Inland Waters `0x141c39700`, Transparent Models `0x141c39710`, Props `0x141c39720`, Cloth
`0x141c39730`, Physics `0x141c39740`, Light Volumes `0x141c39750`, Bind ReadOnly Depth `0x141c39760`, Water Effects
`0x141c39770`, Environment `0x141c39780`, Particles After Transparent `0x141c39790`, Unbind ReadOnly Depth
`0x141c397a0`, Ghost Transparent `0x141c397b0`, Misc (Arrows) `0x141c397c0`, Transparent Debug `0x141c397d0`,
BorderLine `0x141c39800`, Undiscovered `0x141c39810`, Lens-Flares `0x141c39820`, CloudLayer/Rain/Snow `0x141c39830`; 1
Post Effects `0x141c39880`, Phoenix `0x141c39890`, ImGui `0x141c398a0` (+ second registration), Post-GUI Post Effects
`0x141c398b0`, Copy Depth After Transparent `0x141c398c0`, Copy SSR Source Targets `0x141c398d0`. Phases: 1 post, 2
opaque, 3 transparent, 4–7 shadow partitions (SDSM), 8 reflection, 9 wave particles, `0xa` SSR, `0xb` Z pre-pass, `0xd`
SDSM analysis, `0xe` vegetation, `0x10` ocean, `0x12` compute. Forward renderer with Z pre-pass (AGENTS.md: Anno 1800 is
forward-shaded).

`DefineRenderPassIO` `0x141c3db80` (`..0x141c3dcc5`, 326 bytes): pass vector `engine+0x348 .. +0x350`; IO vector at
pass `+0xd8/+0xe0/+0xe8`, 0x40-byte records; dedup on (`desc[0]` 0…4, 8 bytes at `desc+8`); grow `FUN_140c29410`.
Record: `+0x00..+0x0c` desc words, `+0x10` arg4 ∈ {0,2,3,4}, `+0x14` arg5 ∈ {4,5,8,0x15,0x16}, `+0x18` arg6 ∈
{0,1,2,4,6}, `+0x20` target name, `+0x28` the function-name literal, `+0x30` source line (`0x27f` = 639 first), `+0x38`
/ `+0x3c` = 3. First call `Trace`: `141c3a23c MOV [RSP+0x20],0x15`, `141c3a244 CALL 0x141c3db80`, `141c3a251 LEA
R14,[0x1451e3db0] ["clothSimVertexSB"]`, `141c3a261 MOV [RSP+0x40],0x27f`, `141c3a269`, `141c3a275`, `141c3a27d LEA
EDX,[R12+0xb]`, `141c3a282`, `141c3a285`. arg5 is **not** the format (`defaultColor` and `shadowMapDepth` both `(3,4,0)`
in pass 2); the 16-byte descriptor is NOT FOUND (label stores render as `&LAB_141c3c8xx`; `0x141c3c850` is `0xCCCCCCCC`
filler + code). Targets (75): `modelMatrices`, `clothSimVertexSB`, `defaultDepth`, `defaultNormals`,
`depthAfterTransparent`, `shadowInfoLastFrame`, `shadowInfoTemp`, `shadowInfo`, `particlePerConfigData`,
`particlePerConfig`, `particlePerDrawCall`, `physWavesCur`, `physWavesNorm`, `ssrBlurLastFrame`, `ssrCopy`, `ssrBlur0`,
`ssrMain`, `ssrBlurCurFrame`, `fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz`, `fftLargeWaveDisplCompute`,
`fftGradients0`, `fftGradients1`, `fftLargeWaveDisplRead`, `physWavesNext`, `ssaoViewDepth`, `ssaoQuarterViewDepth`,
`ssaoQuarterAO`, `ssaoZTex0`, `ssaoZTex1`, `shadowMapDepth`, `modelGpuCullInput[i]`, `modelGpuCullInputDrawArgs[i]`,
`modelGpuCullOutput[i]`, `modelGpuCullDrawArgs[i]`, `propGpuCullInput[i]`, `propGpuCullInputDrawArgs[i]`,
`propGpuCullOutput[i]`, `propGpuCullDrawArgs[i]` (one set per shadow partition), `tmpWaterReflect`, `waterReflect`,
`defaultColor`, `defaultColorCopy`, `defaultDepthCopy`, `skyCubeMap`, `waveHeights0`, `waveHeights1`,
`waveHeightsStaging`, `prevSpray`, `rainLastParticlePos`, `rainLastParticleVel`, `scattVolumeDownsampleColor`,
`scattVolumeDownsampleDepth`, `scattVolume`, `rainCurrParticlePos`, `rainCurrParticleVel`, `curSpray`,
`imGuiSelectedTextureInUI`, `intermediate0`, `intermediate1`, `postCASScaledTex`, `postCASResultTex`, `postSeqMRT0` …
`postSeqMRT8` (`postSeqMRT1`, `postSeqMRT2`, `postSeqMRT3`, `postSeqMRT4`, `postSeqMRT5`, `postSeqMRT6`, `postSeqMRT7`),
`finalMRT`. Records per pass: 0xb 4, 0xd 5, 9 5, 0xa 6, 0x12 20, 4/5/6/7 4 each, cull sets 8, reflection-extra 6, 8 4, 2
14, 0x10 20, 3 31, 1 12. The full 149-row `(pass, a4, a5, a6, target)` table stays in the source file (§N) and is the
input for `ANNO1800-16-RENDERER-CORE.md`.

## 8. Technique sets and passes — the engine's pass contract

Source: `engine/ENGINE-TECHNIQUE-SETS.md` (2026-11-07). Decompiles: `%TEMP%\opencode\passes\techniques.c` (1,019 lines,
six functions). **CONFIRMED** (decompile + instruction addresses).

### 8.1 A technique set is an array of pass objects

`BeginTerrainTechniquePass 0x141cdd240`:

```
0x141cdd247  ctx  = *(*(TLS)+0x1560) + 0x28
0x141cdd24f  set  = *(ctx + 0x128)
0x141cdd252  if (index < (set->end - set->begin) >> 3)        ; set+0x30 / set+0x38 = pass* vector
0x141cdd26b  pass = set->begin[index]
0x141cdd2d0  ok   = pass->vtable[0x28](pass, a, b, c, d)      ; BEGIN
0x141cdd2e3  ctx+0x130 = pass                                 ; current pass
```

`EndTerrainTechniquePass 0x141cdd310`: `0x141cdd33f pass = *(ctx+0x130)`; `0x141cdd34e pass->vtable[0x30]()` (END);
`0x141cdd353 ctx+0x130 = 0`; `0x141cdd35a ctx+0x168 = 0`.

| slot | meaning | arguments |
|---|---|---|
| `vt[0x28]` | **Begin** | 4 opaque values, returns `bool`; false = pass did not start, current-pass pointer stays null |
| `vt[0x30]` | **End** | none |

### 8.2 Three techniques per set, looked up by name

`InitTerrainTechniques 0x141da4f80`: `string_assign(&name, 0x1452001d0)` (wide
`"data/shaders/include/constants_terrain.fxh"`); `FindTechniqueSetByName(0x1462bc728, ctx+0x1a0, &name, 0, "", 0,
ctx+0x20, 0)`; `for (i = 0; i < 3; i++) RegisterTerrainTechnique(ctx, i)`. `FindTechniqueSetByName 0x141e9b9b0`
resolves a set by effect-file name (§3.3, §7); `RegisterTerrainTechnique 0x141da5990` binds pass index `i`. **The count
3 is a property of the set**, not a constant to hardcode.

### 8.3 Submitting a scene group — `SubmitTerrainSceneGroup 0x141de4c10`

```
0x141de4c13  if (ctx+0x80 == 0) return                       ; scene enabled
0x141de4c1a  groupRec = 0x1462bc670 + group*0x10
0x141de4c2a  if (groupRec+0x120 == 0) return                 ; group empty
             bind four textures through vt[0x10] on ctx+0x90/0x98/0xa0/0xa8 (the four baked arrays: diffuse, height, spec, normal)
0x141de4c5*  for (node in groupRec+0x118 list) DrawTerrainNode(ctx, node, nodeList, group, a)
```

Unit of work: **one group, one node list, four bound arrays**. A pass is data plus two callbacks; adding a shadow
cascade, reflection group or Z-pre pass is registering another pass object — the mechanism that runs seven scene groups
through one draw path (INFERRED generalisation from the terrain case).

### 8.4 How the viewer adopts it (viewer code reference as of 2026-11-07, may have moved)

Before: no technique set, no Begin/End, linear sequence in `Render`; group → node → draw was
`foreach (ResidentChunk …)` at `Dx12Viewer.cs:8458`; the four arrays bound once per frame. Frame anchors then:
`8409 DrawShadowPass()`, `8410 BakeFrame(screenshot)`, `8453 SetPipelineState(_terrainPipeline)` + `8456..` chunk loop,
`8479 DrawProps(...)`, `8542 DrawPostEffects()`.

Applied (`src/IslandEditor.Rendering/Passes/RenderPass.cs` + three call sites in `Dx12Viewer`): interfaces `IRenderPass`
(`Begin()` ↔ `vt[0x28]`, `End()` ↔ `vt[0x30]`), `TechniqueSet` (↔ `ctx+0x128`, passes ↔ `set+0x30/+0x38`),
`PassRegistry` (↔ `FindTechniqueSetByName` + `RegisterTerrainTechnique`; `Run(set)` keeps `CurrentSet`/`CurrentPass`
↔ `ctx+0x130`).

| set | passes | replaced |
|---|---|---|
| `frame.setup` | `shadow`, `terrain-bake` | `DrawShadowPass(); BakeFrame(screenshot);` |
| `frame.opaque` | `terrain`, `props`, `failure-markers` | inline chunk loop + `DrawProps` + `DrawFailureMarkers` |
| `frame.post` | `bloom-combine` | `DrawPostEffects()` |

Smoke at the time: build 0 warnings, `moderate_s_01` at 320×200 unchanged — 43 nodes, 3,985/4,007 props, screenshot
104,461 B (a single-island smoke check, not a gate). Not done: `PassContext` does not exist (`Begin()` parameterless;
the engine passes four opaque values); passes are closures rebuilt per frame; the terrain pass still reads
`_chunks`/`_resident`. Universality also needs settings from `enginesettings`, a texture pool (763-slice budget, LRU)
and the proven quadtree LOD rule (→ `ANNO1800-09-TERRAIN-PAGES-MESH.md`, `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`).

## 9. The PSO cache — `pso_cache.xml`

Source: `reference/testings/RD3D-PSO-CACHE.md` (2026-11-07; Ghidra `ghproj_psocache`, image base `0x140000000`,
read-only; decompiles `RD3D-PSO-CACHE-DECOMPILED.txt`, 28 functions; stats `reference/testings/PSO-CACHE-STATS.txt`).
Artefact measured: `C:\Users\vadim\OneDrive\Documents\Anno 1800\shaders\precompiled\pso_cache.xml`, 69 475 307 bytes,
1 588 `<PSO>` records, 69 319 076 payload bytes (user state, like §5; a later 58 MB measurement is in catalog §2c).

**Result (CONFIRMED, code + all 1,588 records):** a disk cache of D3D12 pipeline blobs. `<Data>` is the verbatim
`ID3D12PipelineState::GetCachedBlob()` output, **not** a `D3D12_GRAPHICS_PIPELINE_STATE_DESC`. `NumRenderTargets`,
`RTVFormats[8]`, `DSVFormat`, `SampleDesc`, blend/raster/depth state, topology type, `SampleMask`, `IBStripCutValue` and
the root signature are **not in the file** — the engine rebuilds the desc from the effect at load time and passes the
blob as `D3D12_CACHED_PIPELINE_STATE`.

### 9.1 XML framing

`FUN_14008dfe0` (compact mode, writer `+0x48 == 0`): `"CDATA["` (6 B), `u32` length (`element+0x18`), raw bytes
(`element+0x10`), 1 terminator byte `DAT_14504d394`; `FUN_14008e0c0` same for elements with attributes. Element
machinery in `rdsdk::CInOut` (`FUN_14008b120` `<name>`, `FUN_14008b280` `</name>`/`</>`; strings `"<"`@`0x14504d33c`,
`">"`@`0x14504d348`, `"</"`@`0x145050920`, `"</>"`@`0x145050930`, `"error! Tag not found!"`,
`"D:\Projects\Anno7\Source\Components\RDSdk\IO\InOut.cpp"`). Record:
`<PSO><Hash>H</><LastUsage>L</><Size>N</><Data>CDATA[ u32 N | N bytes | 0x5D`. Checks: `<Size>` = prefix 1588/1588;
byte after payload `0x5D` 1588/1588 (not `]]>`); 1588 distinct hashes `0x2E27CCF3D20746` … `0xFFB7F929FFA5007F`;
`<LastUsage>` 1721 … 3308. (Same CDATA form as PseudoXML → `ANNO1800-02-PSEUDOXML.md`.)

### 9.2 Writer and reader

Trigger `CShaderManager::Update` `0x141d57d80` (vtable `0x1451f2fa0` slot 12): frame counter `DAT_1462d7748 + 0x3d0`;
flush when `+0x58 + 10000U <= frame` (≥ 10 000 frames); clears dirty `+0x84`; disk-cache object `CPSOCreator12+0x50`;
in-progress byte `+8`; path = manager `+0xe0` (`FUN_14004e7f0`) + `L"pso_cache.xml"` (`FUN_14004e610`, len 0xd;
`FUN_14004e6a0`); `FUN_1400ca070(DAT_1462bc210, …)` is a task-queue submit (`FUN_1400cc820` allocates,
`FUN_1400ca250` completion), not the writer.

Reader **and** writer: `CPSOCreator12::Init` `0x141d51e90`, called from the manager create slot `0x141d57a40` (vtable slot
3) after `new(0x90)` + vtable `0x1451f34a0` at `manager+0x200`. `FUN_14007b620(dst, DAT_1462bc728+0xe0,
L"pso_cache.xml")`, `FUN_14007ee90` loads, `FUN_14008a4e0` opens output; flag `cStack_427` != 0 read / == 0 write (the
mode predicate — CONFIRMED). Read: root `"CachedPSOs"` (`DAT_1451f8db0`); children `Hash` `0x1451f8dbc`, `LastUsage`
`0x1451f8da0`, `Size` `0x145050510`, `Data` `0x145050db4` (`FUN_14008e6d0` → `FUN_14008e0c0`/`FUN_14008dfe0`); 0x20-byte
node, copy `FUN_14009e7d0`, `node[3] = LastUsage`, insert into map `+0x70` (`FUN_141d6cb70`), max frame `+0x88`; cap
`while (*(ulonglong *)(param_1+0x78) < 0x640)` = 1600 (file has 1588). No desc deserialisation.

### 9.3 Use at PSO creation — `FUN_141d534c0` (graphics) / `FUN_141d53710` (compute)

`CPSOCreator12::GetOrCreatePSO` (`FUN_141d51900`; compute `FUN_141d51bc0`) hashes the desc, looks up map `+0x18`; on a
miss `FUN_141d53aa0` copies the cached blob → `desc+0x278` / `+0x280` → device `vtable+0x50`
(`CreateGraphicsPipelineState`); failure evicts (`FUN_141d53950`) and retries with null; then `GetCachedBlob`
(`pso+0x40`), `GetBufferSize` (`+0x20`), `vector::resize` `FUN_140092240`, `GetBufferPointer` (`+0x18`), memcpy
`FUN_1443d82b0`, `node[3] = ++counter`, insert, dirty = 1. Compute: `CachedPSO` at `+0x20`/`+0x28`, `vtable+0x58`
(`CreateComputePipelineState`); `FUN_141d53b80` prunes to 1500. No compute PSO in the file (3 298 containers, kinds 0..3).

Cache key `FUN_141d53ea0`: FNV-1a-style 64-bit (`0x811C9DC5`, `0x1000193`) over the 0x290-byte desc (`0xa4` dwords)
with pointers/sizes zeroed (`0x278`, `0x288`, `0x00`..`0x20`, `0x28`..`0x60`, `0x228`, `0x68/0x6c`) plus 3 dwords from
arguments; not reproducible offline; `fnv64(payload)` ≠ `<Hash>`. Separate 32-bit FNV in `FUN_141d4ba70` over the five
bytecodes (`effect+0x2f8, +0x300, +0x308, +0x310, +0x318`) is creator-internal.

### 9.4 Payload layout

`954-byte header (0x000..0x3BA) | shader section S = u64@0x330 | state section T = u64@0x338`, `954 + S + T == N` for
1588/1588. Header: `0x000` GUID `DC7AFF3D 1A9BF748 B0E80281 52AFD8A3` (constant); `0x010` sub-magic `00 00 E5 94 55 02
04 00`; `0x018` 9; `0x01C` 1; `0x020` 1; `0x024..0x038` = `4318` (`0x10DE`), `9860` (`0x2684`), `6510` (`0x196E`),
`5037` (`0x13AD`), `161` (`0xA1`), 1 — **constant in all records, not shader sizes** (an earlier reading trap); `0x03C`
`0x2E4` zero; `0x320` `0,1,2,0`; `0x330` S (716 values, 1592 … 45460); `0x338` T (576 values, 624 … 41576); `0x340` hash A
(1580 distinct); `0x350` `616` (`0x268`); `0x354` `D717CBAC AB2C3944 98689820 29E5156B` (constant); `0x364` 0; `0x368`
hash C (1507 distinct); `0x378`/`0x388` zero; `0x390` 8×5 container offsets (`-1` absent; 1710/1710 non-`-1` values are
container starts; slots 0/3/4 always `-1`); `0x3B8` 0. First 0x330 bytes identical in all records.

Shader section: back-to-back `DXBC` containers (`DXIL`, `PSV0`, `ISGN`, `OSGN`, `SFI0`, `OSG5` ×128) — **DXIL, i.e. SM
6.x runtime-compiled**, unlike the shipped DXBC (§1). `PSV0+0x04` kind 0/1/2/3 = pixel/vertex/geometry/hull (1575 /
1686 / 9 / 28; INFERRED — 107 PSOs report two kind-1 containers, exactly those with `OSG5`). State section: `+0x00`
sub-magic, `+0x08` `402` (`0x192`), `+0x0C` `161`, `+0x10` 1, `+0x18` per-record hash (15 distinct); rest opaque driver
data with no DXGI format runs.

Statistics: containers per PSO 2→1454, 3→128, 1→6; fourcc `DXIL 3298, PSV0 3298, ISGN 3298, SFI0 3298, OSGN 3170, OSG5
128`. Kind sequences (records / avg shader / state / DXIL B): vertex/pixel 1438 / 24224 / 19613 / 22581;
vertex/vertex/pixel 91 / 20534 / 16228 / 19227; vertex/hull/pixel 26 / 23000 / 11742 / 21197; vertex/vertex 16 / 5666
/ 2792 / 4915; vertex/geometry/pixel 8 / 16291 / 9044 / 14538; pixel 6 / 3770 / 3453 / 3554; pixel/hull/pixel 2 /
26238 / 23696 / 24184; pixel/geometry/pixel 1 / 21560 / 13980 / 19952. Payload size bins: 0…20 000 → 210 (7444 / 4249);
20 000…40 000 → 429 (16602 / 11273); 40 000…60 000 → 550 (26790 / 22337); 60 000…80 000 → 375 (35098 / 30024); 80 000…120
000 → 24 (43185 / 37982). Payload min 3 170 / median 46 034 / max 86 558 / mean 43 651; 807 distinct shader sections,
1209 state sections, 1580 distinct payloads. Negative scan over every 4-byte offset of every payload: strict desc 0,
loose desc 0, PSS subobject `0d 00 00 00 28 00 00 00` 0, PSS `0e/0c/07/08/09` 0; DXGI-range dwords `0x0A..0x5B` only
sporadic (`11`, `23`, `36`).

### 9.5 The in-memory desc (0x290 bytes, stack only)

Built by `FUN_141d4c010` (`SetupRenderTargetFormats`), `FUN_141d4c330` (`SetupRenderState`), `FUN_141d4ba70`
(`CEffectFilePass12::CreateGraphicsPipelineStateObject`, base `&uStack_2b8`): `+0x000` root sig
(`*(rootSigObj+8)`); `+0x008` VS (effect `+0x2f8`); `+0x018` PS (`+0x318`); `+0x028` DS (`+0x308`); `+0x038` HS
(`+0x300`); `+0x048` GS (`+0x310`); `+0x058` StreamOutput (32 B); `+0x078` BlendState (0x148; `+0x78`, `+0x7c`, RT[0]
`+0x80` stride `0x28`; writes `+0x88`,`+0x8c`,`+0x90`,`+0x94`,`+0x98`,`+0x9c`,`+0xa4+i*0x28`); `+0x1c0` SampleMask
`0xFFFFFFFF`; `+0x1c4` Rasterizer (FillMode via `DAT_1451f39a0`, `+0x1c8` Cull, `+0x1cc` FCCW 0, `+0x1d0` DepthBias,
`+0x1d4` clamp 0, `+0x1d8` slope, `+0x1dc` DepthClip 1, `+0x1e0` MSAA, `+0x1e4` AA line 0, `+0x1e8` forced count 0,
`+0x1ec` conservative); `+0x1f0` DepthStencil (`+0x1f4` write mask, `+0x1f8` func, `+0x1fc` stencil, `+0x200`/`+0x201`
masks, front `+0x204..0x213`, back `+0x214..0x223`, `+0x204…+0x220`); `+0x228` InputLayout (`FUN_141d4d050`,
`FUN_141d65d70` deep copy of 0x20-byte elements); `+0x238` IBStripCut; `+0x23c` topology type; **`+0x240`
NumRenderTargets, `+0x244` RTVFormats[8], `+0x264` DSVFormat, `+0x268` SampleDesc.Count (default 1), `+0x26c` Quality
(default 0)**; `+0x270` NodeMask; `+0x278`/`+0x280` CachedPSO; `+0x288` Flags. `FUN_141d4c010`: if `formats[0] == 2`
(explicit) DSV = `(&DAT_1451f5920)[formats[9]]`, RTVs from `formats[1..8]` through the same `0x1451f5920` EFormat→DXGI
table (§10.2); if `== 1` from the bound targets; MSAA sub-target (`+0x34 == 6`) takes count/quality from
`DAT_1462bc600 + 0x318` / `+0x31c`. → render-target ownership: `ANNO1800-16-RENDERER-CORE.md`.

Parser: `C:\Users\vadim\AppData\Local\Temp\opencode\annore\pso_cache_parse.py` (`python pso_cache_parse.py`, `--dump 0`,
`--dump 1587`), writes `PSO-CACHE-STATS.txt`; helpers `explore_pso.py`, `explore2.py` … `explore7.py`, `scan_desc.py`,
`scan2.py`, `diff.py`, `groups.py`, `hdr.py`, `hashtest.py`, `stage.py`, `merge_decomp.py`. OPEN: state-section layout;
meaning of `0x340`/`0x368`/`0x354`/`0x350`/`0x024..0x038`; per-stage mapping of the offset table; exact `PSV0+0x04`
semantics; `<Hash>` re-derivation.

## 10. Terrain effects in the cache — material sampling through `terrain_baking` / `l_terrain`

Source: `reference/testings/AGENT-MATSHADER.md` (2026-11-07). CPU side from Ghidra (`ghproj_terrain`, read-only);
GPU side from shipped `.fxo` decoded with `tools\ShaderAudit` and disassembled with `fxc` (compiler output). The
subsystem owner is `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`; this section keeps the shader/technique facts.

**Result (CONFIRMED):** the opaque terrain does not blend the six packed slots per pixel. A per-material **splat bake**
(`psBakeSplat`, `terrain_baking.fx` techniques 0/1) computes coverage for one material ID from the six packed 5-bit
IDs/alphas, samples that material's diffuse, computes `BlendSplat(diffuse.a, coverage, AlphaSharpness)` and writes RGB
+ coverage; draws blend in descriptor order. `psTerrain` (`l_terrain.fx` techniques 0/1/2) samples the per-node baked
array; **`psTerrain` never sees the ID maps.** Bake input is the material XML `<ID>`, not its list position.

### 10.1 Pass callback → renderer → effect → technique

Pass 2 "Terrain" callback `0x141c39550`: `141c39556 MOV EDX,0x2` / `141c3955e` / `141c39561 CALL 0x141de4c10`
(renderer,2,2); `141c39566`/`141c39569`/`141c3956e` (0,0); `141c39573`/`141c3957e`/`141c39583 JMP 0x141de4c10` (1,1).
`FUN_141de4c10(renderer, layer, technique)` (= `SubmitTerrainSceneGroup`, §8.3): gates `*(char*)(param_1+0x80)`
(`m_bTexturesValid`, set in `FUN_141de41e0`) and the layer's node list; binds four slots `+0x90/+0x98/+0xa0/+0xa8`
from `*(DAT_1462bc758 + 0x50/+0x58/+0x60/+0x68)`; walks the `std::map` at `DAT_1462bc670 + param_2*0x10 + 0x118` →
`FUN_141de4da0(renderer, island, nodeVector, layer, technique)`, which picks the effect
`*(DAT_1462bc670 + 0x188 + *(int*)(island+0x2f0) * 8)` — `island+0x2f0` = material set `ShaderType` (`terra_01.xml`:
`ShaderType 0`) — and calls `FUN_141cdd150(effect, technique)` (BeginTechnique, §7). Effect array: `FUN_141da4f80`
registers `constants_terrain.fxh` (`FUN_141e9b9b0(DAT_1462bc728, param_1+0x1a0, …, 0, &DAT_14504cb43, …)`) then
`FUN_141da5990(this, i)` for i<3, storing at `param_1 + (i + 0x31) * 8` = `+0x188+8i` the i-th path from
`PTR_u_data_shaders_fx_terrain_fx_1451f56f0` (`terrain.fx`, `terrain_arctic.fx`, `terrain_africa.fx`). Linked name
`L"l_terrain.fx"` at `0x145201b40` is the cached surface effect.

| pass | callback | layer → technique |
|---|---|---|
| opaque `0x141c39550` | `(2,2) (0,0) (1,1)` | 2→**2**, 0→**0**, 1→**1** |
| z-prepass `0x141de4180` | `(2,6) (0,5) (1,5)` | 2→6, 0/1→5 |
| shadow `0x141c39400` | `(6,4) (5,3)` | 6→4, 5→3 |
| reflection `0x141c39500` | `(3,7) (4,8)` | 3→7, 4→8 |

Opaque = `TerrainDefault`, `TerrainDefaultSimple`, `TerrainDefaultDetailed` (layer 2 Patch4 `Topology(6)`; 0/1 TriList
`Topology(7)`). Per-node constants in `FUN_141de4da0`: `param_1+0x30` 0x50 B → `cbTerrainRenderParams` (bound `+0x18`;
light dir `DAT_1462bc670+0x38/+0x3c/+0x40/+0x44`, view `job+0xb0`, `job+0x44…0x58`, `job+0x468…0x470`, `job+0xa4/0xa8 ×
job+0xb0` at `+0x70/+0x74`, atlas split `job+0x51c/0x528` at `+0x78/+0x7c`); `param_1+0xd0` 0x3c B → `cbTerrainNode`
(bound `+0x88`; `+0xd0` chunk (X,Y,±1,±1), `+0xe0..0xe8` normal page, `+0xec` level, `+0xf0..0xfc` tint page,
`+0x100/0x104` fading, **`+0x108` = `*(u32*)(groundMaterial+0x2c)` = `cTrnBakedTexArrayIndex`**,
`lVar12 = *(longlong*)(job+0x20)`).

### 10.2 Bindings

Bake time — `FUN_141de7470` (`BakeMaterialDiffuse`): `cbTerrainBaking +0x00..+0x0F` = (id `param_2+0x80`, Repetition
`+0xa8`, AlphaSharpness `+0xac`, 0) at `param_1+0x98`; `cDiffuseTexture` ← `+0x100`, `cSpecTexture` ← `+0x110`,
`cHeightTexture` ← `+0x108` (if BUMP/NORMAL/SELF_SHADOWING), `cNormalTexture` ← `+0x118` (if NORMAL); upload
`FUN_141e0f100`. Slot names from `CTerrainBakeNode::BindMaterial` `0x141de6020` (`+0x20/+0x28/+0x30/+0x38`).
Evidence lines `0x141de751d MOV EAX,[RBP+0x80]`, `0x141de7523 CVTSI2SS`, `0x141de7544 MOVUPS [RBX+0x98]`;
`FUN_141de6d00` walks descriptors in vector order (`0x141de6f43`..`0x141de6f89`).

Draw time — `01_psTerrain.asm`: `cBakedDiffTexArray` t14, `cBakedSpecTexArray` t15 (2darray), `cNodeNormalMap` t0,
`cNodeTintMap` t1, `cGritDiffuseTex` t2, `cNoiseTex2` t3, `cTerrainGritTex` t9, `cTerrainHeightTex` t10,
`cTerrainTintTex` t11, `cUndiscoveredMask` t12. Slice per draw: `329: utof r5.z, cb1[3].z` (`cbTerrainNode+0x38`),
`331: sample_b_indexable … t14, s9, cb3[26].z`, `349: … t15, s5`. Per-material records use `arraySize = 1` (desc
`+0x10 = 0x0001_0001`).

Material maps — `01_psBakeSplat.asm` `182: dcl_resource_texture2d (uint…) t3` (`cMaterialAlphaTex`), `183: … t4`
(`cMaterialIDTex`); engine format `0x15` (created in `CTerrainIsland::Init` `0x141dd5f60`) → index 21 of the table at
`0x1451f5920` = `42` = `R32_UINT` (entries 0…15 `0,55,45,20,40,88,28,31,29,87,65,61,49,88,85,46`). Texel space:
`194: div r0.yz, v1.xxzx, cb1[2].wwww` (`cbTerrainBaking+0x2C` = `cTrnBakeMatTexelSizeWS`), clamp `197:`; ID texel
`204: udiv … cb1[8].zzzz` (`cbTerrainBaking+0x88` = `cTrnMatIDBlockSize`, data value 2); alpha texel `211:
ld_indexable … t3`. Sizes: ID = `(island+0xb4/island+0xbc) × (island+0xb8/island+0xbc)`, alpha = `island+0xb4 ×
island+0xb8`. Packing: `207: and r3.x, r0.y, l(31)`; `208: ubfe r4.xyzw, l(5,5,5,5), l(5,10,15,20)`; `209: ubfe r5.z,
l(5), l(25)` — **six** 5-bit fields LSB first (corrects "4 ids per word" in `TERRAIN-MATERIAL-SET.md`); alphas
`212-219` × 0.032258 (1/31).

### 10.3 UV, mip and blend math (`psBakeSplat`)

`376: div r1.xyz, r1.yxzy, cb1[0].yyyy` (uv = pos / Repetition, `cbTerrainBaking+0x04` ← `mat+0xa8`); `379:
sample_b_indexable … t1, s8, l(-0.500000)` (+ `380-387`): triplanar `A = (x/s, -h/s)`, `B = (x/s, -z/s)`, `C = (z/s,
-h/s)`, LOD bias −0.5, `cAnisoWrapSampler`. `FUN_141d0a770` parses `"Repetition"` → `entry+0x28`, `"AlphaSharpness"` →
`entry+0x2c` (`FUN_140090960`), entry copied at `material+0x80`. Projection weights `388: mul … l(16.000000)`,
`389-392` `|n_k|^(16·a_k)`, `394` normalise, `395-397` sums.

`W = Σ_taps Σ_k bilin · (id_k == materialID ? alpha_k/31 : 0)` (`198: frc`, `200: mul`, taps `220-270`, `276: ieq` and
`293`, `311`, `331`, `281: mul`, `345: add`); **discard if W < 0.02** (`346-348`); no normalisation by ΣW;
`cov = sat(AlphaSharpness·(sat(diffuse.a) − 1) + W·(AlphaSharpness + 1))` (5.0 for `m_beach_01`;
`terrain_baking.fx:360-365`; DX12 swizzle `03a73a...asm:449-454,487-496` — the earlier DX11 reading of red-as-mask /
`GBA` output was wrong); outputs `o0.rgb = diffuse.rgb`, `o0.a = cov`, `o1` height, `o2` gloss/spec, `o3` normal
(`terrain_baking.fx:363-367`). `sbTerrainSplatBaking`: blend on, RGB `SRC_ALPHA / INV_SRC_ALPHA`, alpha `INV_DST_ALPHA /
ONE`, write mask `0x07`; registration `FUN_141ce2c30` (`0x141ce32b1-0x141ce32d0`), routing `FUN_141d4c330`
(`0x141d4cb9e-0x141d4cc75`). ⇒ `dst = lerp(dst, diffuse.rgb, cov)` in descriptor order. Surface decode
`01_psTerrain.asm:332-345` (signed-square, `0.701 / 0.886 / 0.172 / 0.357`, pow 2.2; colour-space meaning INFERRED);
grit `351-352` `sample_l(v2.xy * cb3[27].zw, t9)`.

### 10.4 Technique tables (DX11 builds, `DX_VERSION=110`, `PS_VERSION=50`)

`terrain_baking.fx` — `1322b0ad…_c157893f…_02e78b44….fxo`, 13 shaders (`vsBaking`, `psBakeSplat`, `hsBaking`,
`dsBaking`, `psBakeGritSplat`, `vsBakeDecal`, `psBakeDecal`, `vsGenerateMip`, `psGenerateMip`, `csCompressBC1` ×2,
`csCompressBC4`); 10 techniques: 0 `TerrainBakeSplat`, 1 `TerrainBakeSplatDetailed`, 2 `TerrainBakeGritSplat`, 3
`TerrainBakeGritSplatDetailed`, 4 `TerrainBakeDecal`, 5 `TerrainGenerateMip`, 6 `TerrainCompressDiffuse`, 7
`TerrainCompressNormal`, 8 `TerrainCompressHeight`, 9 `TerrainCompressSpec`. (Note §1: `hsBaking`/`dsBaking`/`vsBaking`
were reported NOT FOUND by entry-point scan in another doc — see §C.)

`l_terrain.fx` — `1322b0ad…_8bff39b8…_0094032c….fxo`, 16 shaders (`vsTerrain` ×2, `psTerrain` ×3, `hsTerrain`,
`dsTerrain`, `vsShadow` ×2, `psShadow`, `hsShadow`, `dsShadow`, `psTerrainNormalsDepth`, `hsTerrainSimple`); 9
techniques: 0 `TerrainDefault` TriList, 1 `TerrainDefaultSimple` TriList, 2 `TerrainDefaultDetailed` Patch4, 3
`TerrainShadow`, 4 `TerrainShadowDetailed` Patch4, 5 `TerrainNormalsDepth`, 6 `TerrainNormalsDepthDetailed` Patch4, 7
`TerrainReflectionSimple`, 8 `TerrainReflectionDetailed` Patch4. State blocks `sbTerrain`, `sbTerrainCW`,
`sbTerrainReflectionCCW`, `sbTerrainReflectionCW`, `sbTerrainShadow`, `sbTerrainShadowCW`, `sbTerrainNormalsDepth`,
`sbTerrainNormalsDepthCW`, `sbTexDebug`. Technique → PS blob (INFERRED from node order and size): 0 and 2 → 23,212 B
(`b5626bfb16d6957d`), 1 → 17,104 B (`6b0f134de431be5c`), 5 → `psTerrainNormalsDepth` 1,632 B, 6/7/8 → 17,104 B.

OPEN (from this source): array size of `cBakedDiffTexArray`/`cBakedSpecTexArray` (writer of
`*(DAT_1462bc758+0x50…0x68)` not traced); runtime variant/PSO selection; meaning of `groundMaterial+0x2c`; RT identity
of `psBakeSplat` outputs (`RenderTargets0 [Type(11), Predefined(16)]`, `Predefined(21)` for grit — ids do not match
`RD3D-RTT-DEFINITIONS.md`); layer assignment (`FUN_141ddf4c0` / culling slot 9 not decompiled); absolute
`MaterialIDs2` dimensions.

## 11. Shader source map — viewer shader functions ↔ the shipped HLSL

Source: `engine/SHADER-SOURCE-MAP.md` (2026-11-07). Every shipped cite is a `file:line` in the archive's own HLSL
(**CONFIRMED by reading the shipped source**). **Viewer cites (`:NN`, `Dx12Viewer.cs:…`, `Terrain.cs:…`,
`ShaderSource:…`, `PropShaderSource:…`, `src\…`) are viewer code references as of 2026-11-07 (the 21:08 revision),
may have moved**; each row quotes the viewer expression so it can be matched by text. Where the viewer has since been
fixed the row says so — the derivation stays so it is not re-broken. The viewer's adoption of shipped `.fxo`
shaders (memory rule: run the shipped compiled shaders, no new ports) makes many rows historical for the viewer, but
the shipped-side facts stand.

### 11.0 Obtaining the sources, and which entry point the engine binds

```powershell
$sc   = "src\IslandEditor.Sequence\bin\x64\Release\net10.0\SequenceCore.exe"
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\shaders-src"
& $sc --find $game "data/shaders/fx/"        # 89 lines
& $sc --find $game "data/shaders/include/"   # 67 lines
# then one --extract per listed path
```

**89 `.fx` + 67 `.fxh` = 156 files, 2,284,401 B** under `%TEMP%\opencode\shaders-src\data\shaders\`. `--extract`
takes **one exact path** and writes one file (`Program.cs:333-353`, `extractIndex.TryFind(args[2], …)` →
`File.WriteAllBytes(args[3], bytes)`) — corrects `ENGINE-WATER.md` §0's directory form (→ `water/ANNO1800-WATER.md`);
its sizes are right (`water_ocean.fx` = 57,960 B, `functions_water.fxh` = 16,693 B, `constants_water.fxh` = 2,775 B).

| viewer function | shipped entry point | file:line |
|---|---|---|
| `PSMain` (terrain) | `psTerrain` | `data/shaders/include/terrain.fxh:839` (effect `fx/terrain.fx` is a 51-line wrapper; it adds only `#include "../include/global.fxh"` and `functions_shadow.fxh`, `fx/terrain.fx:29-30`) |
| `PropPS` — `Type Plant` | `psPlant` | `data/shaders/fx/prop_plant.fx:547` |
| `PropPS` — `Type SimplePBR` | `psProp` → `psPbrDefault` → `psBaseDiffuse` | `prop_simple_pbr.fx:180` → `include/functions_pbr.fxh:144` → `include/model_common.fxh:316` |
| `PropPS` — `Type Terrain` | `psProp` | `data/shaders/fx/prop_terrain.fx:383` |
| `WaterPS` | `psWaterFFT` | `data/shaders/fx/water_ocean.fx:230` |
| tone-map block | `ToneMappingLite` | `data/shaders/fx/posteffect_aa_bloom.fx:41` (called `:477`; `psBloomCombineAA` starts `:298`, live branch `:405-501`) |
| colour grade (absent in viewer) | `psColorGrade` | `data/shaders/fx/posteffect_colorgrade.fx:38` |
| sky (absent in viewer) | `psSkyBox`, `psSkyCubeMap` | `data/shaders/fx/sky.fx:216`, `:97` |
| shadow sampling (absent) | `SampleShadowMap` → `psShadow2Obj` → `GetShadow` → `SampleCascadedShadowmap` → `SampleShadowmap` | `include/functions_lighting_base.fxh:974` → `include/functions_shadow.fxh:189` → `:196` → `:328` → `:36` |

`Type` → effect mapping (9-entry table `0x1451fd340`) is proven in `ENGINE-PROP-SHADING.md` §2
(→ `ANNO1800-12-PROPS-RENDER.md`).

### 11.1 `PSMain` — the terrain surface (`include/terrain.fxh:839-1732`)

Effect-wide defines in the include: `BRDF_SHADOW` `:125`, `BRDF_AO` `:126`, `BRDF_FIX_NORMALMAP_LIGHT_LEAKS` `:131`,
`BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` `:134`, `SELF_SHADOWING_ENABLED → BRDF_SELF_SHADOW` `:121-123`.

| viewer | viewer expression | shipped | shipped expression / difference |
|---|---|---|---|
| `:93` | `materialDiffuseTex.Sample(anisoWrapSampler, float3(texCoordZY, slice))` | `include/terrain.fxh:1058-1079` | `SAMPLETEXTURE2D_ARRAY_UPSCALED(cBakedDiffTexArray, cAnisoMirrorSampler, texCoord, cTrnBakedTexArrayIndex)`. Both read an array: engine = node's baked array at `cTrnBakedTexArrayIndex`; viewer = shipped material array (`t16`) at the material id with the same triplanar weights (`terrain_baking.fx:77-137`) |
| `:94` | `albedoSrgb = baked.a > 0.5f ? baked.rgb : input.color` | — | **Invented.** `VSInputTerrain` (`terrain.fxh:482-487`) has only `COLOR(0..2)` carrying packed `PositionOS/Normal/Tangent/UV`; `DIFFUSE_ENABLED` always samples (`:1056-1083`); `#else` is `GammaToLinear(float3(0.5))` (`:1082`) |
| `:97` | `albedo = pow(max(albedoSrgb, 0), 2.2f)` | `include/functions.fxh:108` (`GammaToLinear` = `AbsPow(x, ToFloat3(2.2))`) | matches; the engine's baked array is YCC-compressed and decoded before the pow (`terrain.fxh:1058-1075`), the viewer's material array is RGB |
| `:100-115` | YCC tint decode, `tint = pow(max(tintRgb,0)*2, 2.2); albedo = max(albedo*tint, 0)` | `include/functions_terrain.fxh:95-126` (`UncompressTintColor`), `:102-106` (`TINT_POW2`), `:109`, `include/functions.fxh:900-913` | matches line for line (per-channel `float3`, `×2` inside the pow). Deviation: engine `saturate(albedo.rgb * tint.rgb)` (`terrain.fxh:1403`) vs viewer `max(·,0)` |
| `:117-119` | `EnvIrradiance(n)*albedo*cLgtAmbient` + `PI*albedo*cLgtDiffuse*max(N.L,0)*shadow` | ambient `include/functions_pbr_lighting.fxh:54` (`* GetSunCamAmbientFactor(V)` `:58`); sun `:328`, radiance `include/functions_lighting_base.fxh:1005` | matches incl. `PI` and shadow radiance (`Dx12Viewer.cs:2830-2833`); GI, clustered lights, glow omitted (§11.9) |
| `:118` | `dot(n, lightOrColor)`, `lightOrColor = normalize(terrain.LightDirection)` | `include/functions_lighting_base.fxh:1006` | engine `lightDirWS = -cLgtDirection.xyz`; same only if `Terrain.LightDirection` is already `-cLgtDirection` (OPEN) |
| `:119` | `shade` × whole albedo | `include/terrain.fxh:1560` + `include/functions_lighting_base.fxh:226-283` | `litResult = ambient + GI + directional*invCloudShadowFac + point + spot + Glow` (terrain `Glow = 0`, `terrain.fxh:1538`) |
| `:125` | `float cliffWeight = 0.0f;` | `include/terrain.fxh:1264` | correct, because `sampleCliff = false` (§11.2) |
| `:126` | `cliffTex.Sample(tintSampler, input.world.xz * cliffTilingRec)` | `include/functions_terrain.fxh:333` | shipped cliff albedo is tiled with `cGritTilingRec` (`:333` feeds `:359`) and is dead code; only the cliff normal uses `cCliffTilingRec` (`terrain.fxh:1104-1105`), gated on `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` (`:1098`), not defined by `terrain.fx` |
| `:130` | `pow(max(albedo*shade, 0), 1/2.2)` | `include/functions.fxh:116` (`LinearToGamma`), from `fx/posteffect_aa_bloom.fx:465` | matches (`AbsPow` = `pow(abs(x),e)`, `functions.fxh:29`) |
| `:131` | `gamma *= exposure` | `fx/posteffect_aa_bloom.fx:473` | `color.rgb *= cExposure` — matches incl. order (after gamma, before tone map) |
| `:132-140` | gated `ToneMappingLite` | `fx/posteffect_aa_bloom.fx:41-89`, `:475-478` | `p = -(w*(o-1.0)-(o*o)+o)/(w-1)`; per channel (`TONE_MAPPING_LITE_PER_CHANNEL` `:34`) — matches exactly |
| `:141` | `return float4(saturate(gamma), 1.0f)` | `fx/posteffect_aa_bloom.fx:486,500` | missing `FixBanding` ±1/128 blue-noise dither (`:102`) and `pow(abs(x), cGammaAdjust)` (`functions.fxh:124`); `saturate` is a viewer addition |

Tint decode, shipped (`functions_terrain.fxh:95-126` + `functions.fxh:900-913`): `ycc.xz = ss(2*sample.xz-1)`
(`ss(v)=v*abs(v)`); `ycc.xz = ycc.xz*0.5+0.5`; `rgb = max(YCCtoRGB(ycc.yxz),0)`; `return GammaToLinear(rgb*2)`.
`YCCtoRGB` body `rgb.x = y + 1.402*cr; rgb.y = y - 0.344*cb - 0.714*cr; rgb.z = y + 1.772*cb;` is fed `(G,R,B)`, so its
`cb` is **R** and `cr` is **B**: with `ch(x)=0.5*ss(2x-1)`: `r = G + 1.402*ch(B)`, `g = G - 0.344*ch(R) - 0.714*ch(B)`,
`b = G + 1.772*ch(R)` — channel order `R = Cb, G = Y, B = Cr`, confirmed by the packer `terrain_baking.fx:773-776`
(`ycc = RGBtoYCC(rgb); ycc = ycc.yxz;`). The viewer's old `0.701 / -0.172 / -0.357 / 0.886` were the constants /2
(arithmetically fine); the defect was collapsing three channels through one `max()` into a scalar gain, and the `×2`
outside the pow — both fixed in the viewer since (viewer convention reference `Dx12Viewer.cs:92-93`).

Lighting, shipped (`include/functions_pbr_lighting.fxh:40-77`, `:292-333`; `include/functions_lighting_base.fxh:1003-1021`):

```
ambient = EnvIrradiance(MUL(N, cMtxEnvironmentRotation)) * albedo * cLgtAmbient * aoFactor * GetSunCamAmbientFactor(V)
sun     = PI * albedo * (shadow * cLgtDiffuse) * max(dot(N, -cLgtDirection), 0.0001) * sunAOFactor + specular  // (PI/4)*D*Vis*nDotL, :324
lit     = ambient + GI + sun*invCloudShadowFac + point + spot + Glow
```

`EnvIrradiance` = `float3(0.30, 0.37, 0.40)` without `USE_COMPLEX_LIGHTING` (`functions_pbr_lighting.fxh:358-361`,
`:360`), prefiltered diffuse cube at mip 100 otherwise (`:365-370`); `nDotL` clamp `:299`;
`sunAOFactor = lerp(1.0, aoFactor, cSunAO)` (`functions_lighting_base.fxh:217`). The viewer's `lightScale` has no
shipped counterpart (folded the missing `PI` and `shadow` into one knob).

### 11.2 Cliff/grit — the cliff albedo is dead in the whole shipped corpus (CONFIRMED, compiler-level)

`psTerrain` calls `BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, parallaxOffset, 0.0, false,
false/*true*/, invertCliff)` (`terrain.fxh:1264`). Signature without `TRI_PLANAR_TERRAIN_GRIT`
(`functions_terrain.fxh:316-327`): `(albedo, gloss, positionWS, normalWS, parallaxOffset, skirtHeight, applyTintMap,
sampleCliff, invertCliff)` — 9 params, 9 args. So `sampleCliff = false`; `invertCliff` = `ENABLE_TUNDRA_SHADING` (never
defined). The cliff-albedo block `functions_terrain.fxh:353-402` (`cCliffDiffuseTex` sample `:359`, `BlendSplat`
`:369`, lerp `:399`) does not execute; only grit (`:406-475`) runs. `TRI_PLANAR_TERRAIN_GRIT` cannot be defined for
`terrain.fx` (10 params, `vertexNormalWS` inserted at `:322`; declared at `functions_terrain.fxh:314`).

| `BlendTerrainGrit` call site | args | `sampleCliff` |
|---|---|---|
| `include/terrain.fxh:1264` | 9 | `false` |
| `fx/prop_terrain.fx:444` | 10 (`TRI_PLANAR`) | `false` |
| `fx/prop_decal.fx:278` | 9 | `false` |
| `include/functions_pbr.fxh:165` (`TERRAIN_GRIT_ENABLED`) | 9 | `false` |

No other occurrence in 89 `.fx` + 67 `.fxh`; `prop_plant.fx` never calls it. Second confirmation: in the cliff-normal
block (samples `cCliffDiffuseTex` at `terrain.fxh:1120-1121` for the blend weight only) the albedo blend is commented out
in the shipped source (`//terrain.fxh:1161` `//albedo.rgb = lerp(albedo.rgb, cliffAlbedo.rgb, cliffCoverage);`;
`normalSampleTS.xyz = lerp(…, cliffNormal.xyz, cliffCoverage)` `:1162`). Terrain layer model:

```
grit  (flat layer)  = GammaToLinear(cGritDiffuseTex @ world.xz * cGritTilingRec)
                      BlendSplat(alpha, gritMap.r, cGritAlphaSharpness) * pow(sat(N.y + cGritSlope), 16) → albedo lerp, gloss → 0
cliff (slope layer) = NORMAL ONLY (terrain.fxh:1098-1167). No albedo, no gloss, in any shipped effect.
```

This corrects `ENGINE-TERRAIN-SURFACE.md` §3.9/§10.1 (→ `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`; §C).

### 11.3 Terrain blocks the viewer had no code for (each a `RenderOmission`)

Baked normal and dual-planar cliff normal have a world-space implementation since (R3 A1).

| shipped block | file:line | needs |
|---|---|---|
| LOD cross-fade dither | `terrain.fxh:841-849` | `cTrnFading`, `SV_Position` |
| node normal page + backward-normal fix | `terrain.fxh:857-886` | `cNodeNormalMap`, `cTrnNormalPageParams` |
| tangent basis | `terrain.fxh:888-891` | `TangentWS`/`BitangentWS` |
| parallax, 3 steps | `terrain.fxh:920-936` | `cBakedHeightTexArray` |
| height-field self-shadow, 6 steps | `terrain.fxh:943-978` | `cBakedHeightTexArray`, `cTrnRenderParams.zw` |
| baked normal + bump from height | `terrain.fxh:1090-1187` | `cBakedNormalTexArray`, height array |
| cliff normal, dual-planar | `terrain.fxh:1098-1167` | `cCliffNormalTex`, `cCliffTilingRec` |
| gloss | `terrain.fxh:1245-1251` | `cBakedSpecTexArray` |
| detail texture (`cCliffDiffuseTex` as high-pass detail) | `terrain.fxh:1272-1294` | `cCliffDiffuseTex` |
| grit | `functions_terrain.fxh:406-475` | `cGritDiffuseTex`, GritMap2 |
| tint | `terrain.fxh:1393-1419` | done in the viewer |
| shoreline wetness | `terrain.fxh:1421-1460` | `cWaterInfoMap`, `cWaterFlowMap` |
| cavity | `terrain.fxh:1462-1491` | node normal page |
| `PbrLighting` | `terrain.fxh:1527-1560` | §11.1 |
| `ApplyUndiscovered` | `terrain.fxh:1586` | `cUndiscoveredMask` |
| `ApplyScattering` | `terrain.fxh:1712` | `cbScattering` |
| `CompressLDR` | `terrain.fxh:1731` | identity iff `HDR_ENABLED` (`functions.fxh:85-91`) |

### 11.4 `PropPS` — three shipped entry points, one viewer shader

Viewer (as of 2026-11-07): `:207` diffuse sample (matches `prop_plant.fx:563` / `model_common.fxh:325` /
`prop_terrain.fx:387`, all `GammaToLinear(SAMPLETEXTURE2D_UPSCALED(…))`, via `:217`); `:210`
`if (texel.a < diffuseColor.w) discard;` (one cutout for three families — Plant `prop_plant.fx:573` then `:639`;
SimplePBR `model_common.fxh:374` with `ALPHA_REF`; Terrain none); `:214-216` shade = same missing factors as §11.1;
`:217` `albedo = pow(…)*diffuseColor.rgb` (matches SimplePBR `model_common.fxh:385`; Plant gates tint on
`foliageMask > 0` `prop_plant.fx:578`; Terrain does not apply `cDiffuseColor`); `:218-228` gamma → exposure → gated tone
map (`posteffect_aa_bloom.fx:465-478`), enable flag in `ambientShare.w` (`:220`).

**Plant — `prop_plant.fx:547-648`:** diffuse `:563`; foliage mask `:567` = `input.Attributes.x` (`COLOR0.x`);
camera-angle alpha `:325-339` (`faceNormal = normalize(cross(ddx(ws), ddy(ws)))`, `pow(abs(dot(faceNormal,
normalize(camPos-ws))), 1.0*foliageMask)`, `edgeAlphaIntensity = 1.0` `:334`); early cutout `:573`
`AlphaTest(diffuseSample.a*cameraAlpha, alphaRef*0.25)` = `clip(a*camA - aRef*0.25)` (`functions.fxh:146-149`); alpha
ref `:570` `AirQualityAlphaRefModify(input.IsTree, foliageMask, cAlphaRef)` (identity at high air quality,
`functions_environment.fxh:100-111`); albedo `:575-581`; sun-lit spot `:611` `saturate(albedo*(1+SpotLighting))`, spot
`pow(dot(normalOS,lightOS),8.0)*0.4` (`:517-518`, `SUN_LIT_SPOT_INTENSITY 0.4` `:40`, `SUN_LIT_SPOT_SIZE 8.0` `:41`);
normal `:584-595` (`MatrixFromRowVectors(T,B,N)`, `ts.z = sqrt(1-sat(ts.xy·ts.xy))`, gloss = `n.a`); gloss `:576,595`
(0 unless `NORMAL_MAP_ENABLED`); lighting `:622-626` (Metallic 0); final cutout `:639`; alpha `:627-629`
(`ObjectColor.a`, `AirQualityAlphaModify`); premultiply `:645`; scattering `:642`; compress `:647`.

**SimplePBR — `prop_simple_pbr.fx:180-239` → `model_common.fxh:316-563`:** cutout `model_common.fxh:374` +
`model_materials.fxh:39` — `AlphaTest(Diffuse.a, ALPHA_REF)` with `#define ALPHA_REF 0.3` (**hardcoded in the shipped
shader**; `cAlphaRef` never read); albedo `:385,562` (`Diffuse.rgb * cDiffuseColor * ObjectColor.rgb`); normal
`:394,435-460`; glow mask `:428,472,516` (`mean(FixBC7GlowArtifacts(n.b)) * effectsEnabled`, `Glow.rgb = Diffuse.rgb`
`:466`); glow colour `:520,527` (`*= cEmissiveColor.rgb`; 0 unless `GLOW_ENABLED`); gloss `:532,538`
(`saturate(Gloss*cGlossinessFactor)`, `min(Gloss, GetMaxGeometryGloss(N))` `functions.fxh:768-778`); albedo reduced by
glow `functions_lighting_base.fxh:178` (before metallic split `:180-182`); glow added `functions_lighting_base.fxh:283`
(`litResult += Glow.rgb * Glow.a * cGlowBrightness`); alpha `model_common.fxh:579` (`cOpacity`); output
`:633-634,642-647`.

**Terrain-type prop — `prop_terrain.fx:383-624`:** diffuse `:387`; normal `:405-412` with row order `(T,N,B)` and
`.rbg` swizzle; terrain material replaces albedo+normal `:416-436` (`texCoord = PositionWS / cTerrainTexRepetition;
texCoord.y = -texCoord.y; SampleTerrainTextures(...)`); grit `:438-451` (`BlendTerrainGrit(…, cNormalSkirtHeight, false,
false, false)`); 8× high-pass re-injection `:468-491` (`(diffuse.g - GammaToLinear(texLod(…,7).g))*0.5+0.5`,
`lerp(0.5,·,8.0)`); terrain normal adaption `:494-506` (`shadowFix = saturate(lerp(0.2, abs(dot(N, cLgtDirectionInv)),
4))`); tint `:564-568`; object colour `:575`; lighting `:584-600`; **no `AlphaTest` at all**; output `:616-623`.

### 11.5 `WaterPS` — `water_ocean.fx:230-832` (`psWaterFFT`; file 1,401 lines)

Shipped base colour `water_ocean.fx:443,449-450`: `baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep,
cWaterQuality); waterColor = deep * (0.5 + nightFactor*0.5) * (0.55 + shadowFinal*0.45); waterColor.g *= 1.25 -
0.25*roughness`; `nightFactor = clamp(cDayNight.x*cDayNight.x, 0.2, 1.0)` (`:245`); `POLLUTED_WATER_DEEP_COLOR =
float3(0.14,0.117,0.0)` (`:40`), `POLLUTED_WATER_SHALLOW_COLOR = float3(0.466,0.62,0.278)` (`:39`),
`POLLUTED_WATER_ABSORPTION = 10.0` (`:41`). `shadowFinal = saturate(shadow * invCloudShadowFac)` (`:437`); the shipped
water sets `cloudShadowNoise = 0` (`:433`, cloud shadows disabled on water per the source comment). Viewer then (`:137-140`,
`WaterPS:156`): `pow(saturate(deepColor), 1/2.2)` only — gamma-encoded but neither exposure-scaled nor tone-mapped,
unlike terrain/props; `output.Color.a = 1` (`:692`) matches (transparency baked by the lerp at `:689`).

Blocks absent in the viewer (each a `RenderOmission`; detail → `water/ANNO1800-WATER.md`): FFT displacement
`:148-160`, `functions_water.fxh:67-82`; perlin blend beyond `PATCH_BLEND_END = 320` `:135-143`; gradient → normal
`:247-309`; fresnel (`fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)`) `:346-349`,
`functions.fxh:283-294`; sky cube reflection `SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, …, roughness*4.0)` `:366`; fake
clouds `:369-401`; planar reflection + `min(0.9, ·)` `:403-427`; refraction/depth/absorption/caustics `:469-525`; crest
glow `:532-582`; foam `:586-661`; sun specular `^350` / `^4000` `:665-673`; shoreline transparency `|viewDepth|^0.2`
`:504`, `:680-689`; `ApplyUndiscovered`/`ApplyScattering`/`CompressLDR` `:695`, `:702`, `:831`.

### 11.6 Sky / atmosphere (no viewer shader) — detail → `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`

Viewer stand-in then: `ClearColor` (`Dx12Viewer.cs:239`, `new(140f/255f, 173f/255f, 209f/255f, 1f)`, labelled a viewer
constant); `SkyCube.Average` (`src\IslandEditor.Viewer\Passes\SkyCube.cs:27`).

| shipped | file:line | expression |
|---|---|---|
| sky PS | `fx/sky.fx:216-234` | `lerp(ComputeSkyAndSunColor(dir), skyBoxColor.rgb*2.0, saturate(skyBoxColor.a*(1 - AbsPow(1 - PositionOS.y, 64))))`, `CompressLDR` |
| sky = scattering, `depth = 1` | `fx/sky.fx:48-55` | `ComputeSkyColor(normalize(dir), float3(1,1,1), viewDotLight)` |
| horizon/zenith gradient | `include/functions_scattering.fxh:9-45` | verbatim in `ENGINE-ATMOSPHERE.md` §2.1 |
| aerial perspective | `include/functions_scattering.fxh:60-83` | `depth = saturate((dist - cScatteringStart)*cScatteringFactor)`; `amount = AbsPow(saturate(depth*cScatteringIntensity), cScatteringDistanceFalloff)`; `extinction = 1-amount; inscattering = amount*sky`; uses `cCamPosition` (`functions_scattering.fxh:63`) |
| apply | `include/functions_scattering.fxh:99-128` | `color*extinction + inscattering*(sample+0.5)`, `sample = 0.5` without `VOLUMETRIC_SCATTERING` (`:124`); quoted lines `functions_scattering.fxh:127`, `terrain.fxh:610` confirmed |
| cloud box | `include/functions_sky.fxh:34-63` | needs `cCloudBoxSparse`, `cCloudBoxDense`, `cSkyBoxNight`, `cMtxSkyRotDay/Night`, `cSkyCloudDensity` |
| camera-height hack | `include/constants_scattering.fxh:12-13` | `#define SKY_SCATTERING_OPTIMIZATION_FACTOR_FLOAT cCamPosition.y * 0.0008` |

### 11.7 The tone-map tail — `posteffect_aa_bloom.fx:405-501`, once per frame

| # | shipped | file:line | viewer verdict |
|---|---|---|---|
| 1 | `DecompressLDR(SAMPLETEXTURE2D(cTexture2, …))` | `:405` | identity with `HDR_ENABLED` (`functions.fxh:85-91`); on UNORM targets `CompressLDR`/`DecompressLDR` are ×4 / ÷4 — the viewer never compresses |
| 2 | `if (cUseEyeAdaptation) color.rgb *= cExposureBuffer[0]` | `:409-413` | viewer prints `RenderOmission` (`Terrain.cs:612`) |
| 3 | bloom combine | `:419-444` | `BLOOM_ENABLED` only |
| 4 | `max(color, 0)` | `:447` | equivalent |
| 5 | `FilmicToneMapping` if `cFilmicToneMapEnabled && cLightingDisplayMode==0` | `:452-455` | off in every shipped ambient file |
| 6 | `color.rgb *= cDarkeningFactor` (stencil-gated) | `:458-462` | missing; declared `constants_posteffect.fxh:64`, value NOT FOUND |
| 7 | `LinearToGamma` | `:465` → `functions.fxh:116` | identical |
| 8 | `*= cExposure` | `:473` | identical, same place |
| 9 | `if (cToneMappingEnabled) ToneMappingLite` | `:475-478` → `:41-89` | identical, per channel |
| 10 | `FixBanding(color, pos)` | `:486` → `:93-103` | missing: `color.rgb += ((noise*2 - 1)/128.0) * color.a`; needs `cBlueNoiseTex`, `BLUE_NOISE_TEX_SIZE` (`posteffect_aa_bloom.fx:98`; blue noise per comment `:97`) |
| 11 | `GammaAdjust(color)` | `:500` → `functions.fxh:124` | missing: `pow(abs(x), cGammaAdjust)`; value NOT FOUND |

Viewer copies then: `ShaderSource` `:130-141`, `PropShaderSource` `:218-229`. Structure: the engine runs 1–11 once per
frame on the composed HDR target (`default.pfx`: `BloomCombineAA` is technique 5 of the post chain, then `ColorGrade`
technique 0 of `posteffect_colorgrade.fx`); per-pixel tone mapping is equivalent only while nothing blends.

### 11.8 Colour grade and shadow sampling (no viewer code)

Colour grade: `fx/posteffect_colorgrade.fx:38-60` (`originalWeight = 1 - cLUTWeights[0] - cLUTWeights[1] -
cLUTWeights[2]`; up to 3 × `SAMPLETEXTURE3D(cLUTTexture0, cLinearClampSampler, originalColor.rgb).rgb * cLUTWeights[0]`
gated on `cUsedLUTTextures`); declarations `include/constants_posteffect.fxh:47-48`, `:71-73`; the LUT is a `Texture3D`
addressed by tone-mapped gamma-space RGB. Viewer omission `Terrain.cs:771`.

Shadow chain: entry `include/functions_lighting_base.fxh:218` (`SampleShadowMap(baseInput, cloudShadowNoise)`);
`SampleShadowMap` `:974-998` (early-out `BRDF_FLAG_DISABLE_SHADOW`, `psShadow2Obj(BRDF_SHADOW_RADIUS,
BRDF_SHADOW_SAMPLES, …)`, `min(shadow, SelfShadow)` with `BRDF_SELF_SHADOW`); defaults `include/defines.fxh:41-46`
(`BRDF_SHADOW_RADIUS 1.5`, `BRDF_SHADOW_SAMPLES 6`); `psShadow2Obj` `include/functions_shadow.fxh:189-192`; `GetShadow`
`:196-220` (`CalculateCloudShadow(cloudNoise, cInvertCloudShadows) + (1 - cInvertCloudShadows)`, `min(shadow,
cloudShadow)`); cascade pick `:232-302` (loop `j = 3..0` on `cShadowInformation[j].SplitDistance`, `.y *= -1; *0.5+0.5`,
`*= cShadowPartitionDivision[i].zw; += .xy`); sampling `:36-124` (`HARDWARESHADOW_ENABLED` + `SOFTSHADOWS_ENABLED`: 1
`SAMPLETEXTURE2D_CMP` + `sampleCount-1` Poisson taps `cShadowSampleOffsets[i].xy * filterRadius`); constants
`include/constants_shadow.fxh:26,27,58`, `include/functions_shadow.fxh:32` (`float4 cShadowSampleOffsets[16]`,
`float4 cShadowPartitionDivision[4]`, `cShadowMap : register(t0)`, `StructuredBuffer<ShadowInformation>
cShadowInformation : register(t1)`, struct at `constants_shadow.fxh:45`), `SHADOW_MAP_CASCADE_COUNT 4`
(`functions_shadow.fxh:9`), `MAX_SHADOW_DISTANCE_WS 500.0` (`:12`), `cInvertCloudShadows` (`constants_shadow.fxh:30`).
`shadow` multiplies the sun radiance only (`functions_lighting_base.fxh:1005`). → `ANNO1800-15-SHADOWS.md`.

### 11.9 Invented viewer lines (as of 2026-11-07) and the `RenderOmission` list

Invented (no shipped counterpart): `ShaderSource:34` dual-purpose `lightOrColor` (terrain `-cLgtDirection`
`functions_lighting_base.fxh:1006`; water `cWaterColorDeep` after the `cWaterQuality` lerp `water_ocean.fx:443`, `:40`);
`ShaderSource:46-48` `cliffTilingRec`/`cliffSlope`/`cliffSharpness` as cliff-albedo mask (`cCliffSlope` is only the
cliff-normal slope, `terrain.fxh:1154`, `functions_terrain.fxh:387`); `ShaderSource:53` `lightScale`
(`functions_pbr_lighting.fxh:328`); `ShaderSource:119` shade formula; `ShaderSource:94` baked.a fallback;
`ShaderSource:115` `max` vs `saturate`; `ShaderSource:125` cliffWeight comment; `ShaderSource:141` / `:229`
`saturate(gamma)` and alpha 1 (terrain `output.Color.a = 1` `terrain.fxh:1563` ✓, props must be `ObjectColor.a` then
premultiply `prop_plant.fx:627-645`); `PropShaderSource:171` `cAlphaRef` in `.w` (Plant `prop_plant.fx:570`;
SimplePBR 0.3 `model_materials.fxh:39`; Terrain none); `PropShaderSource:200` world 3×3 normal; `PropShaderSource:216`;
`PropShaderSource:220` flag in `ambientShare.w` (engine has `float cToneMappingEnabled`, `constants.fxh:140`);
`ShaderSource:42-45` `cameraPosition` needed, `fogDensity`/`fogColor` dead (no engine fog colour/density model,
`ENGINE-ATMOSPHERE.md` §0.1).

`RenderOmission`s the map implies: node normal page (`terrain.fxh:857-886`, `terrain_compress.fx:290-308`; needs
`cNormalScale`, literal NOT FOUND); baked normal array (`terrain_baking.fx:366-368`, world-space only); baked height
array (`terrain.fxh:920-978`, `:1172-1187`); grit/cliff/slush coverage (`functions_terrain.fxh:174-202`, GritMap2 /
SlushMap encoding not decoded); baked gloss (`terrain.fxh:1245-1251`); cavity; shoreline wetness; slush
(`functions_terrain.fxh:488-539`, `BlendTerrainSlush` has no caller); scattering (`functions_scattering.fxh:99-128`,
`terrain.fxh:1712`, `water_ocean.fx:702`); sky (`sky.fx:216-234`, `functions_scattering.fxh:9-45`); LUT (32³
`Texture3D`, `posteffect_colorgrade.fx:38-60`); shadow map (`functions_shadow.fxh:36-361`); clustered lights
(`functions_lighting_base.fxh:550-660`, `cLightClusterBuffer` + `cLightIndexTex`); GI (`functions_lighting_base.fxh:228-240`);
env cubemap (`functions_pbr_lighting.fxh:54`, `:180-370`, `cPrefilteredDiffuseCube0/1`); AO/LSAO/SSAO
(`functions_lighting_base.fxh:811`, `:848`); undiscovered (`functions_undiscovered.fxh:39-58`); eye adaptation
(`posteffect_aa_bloom.fx:409-413`, `eye_adaptation.fx`); FixBanding (`posteffect_aa_bloom.fx:93-103`); GammaAdjust;
`cDarkeningFactor` (`posteffect_aa_bloom.fx:458-462`); prop glow (`model_common.fxh:465-528`); plant foliage mask
(`prop_plant.fx:567`; viewer `RdmVertex` dropped `COLOR0/COLOR1` and tangent/bitangent, `ENGINE-PROP-SHADING.md`
§13.1); `isTree` (`functions_prop.fxh:114-117`, `packed & 0x40`); LOD fade dither (`terrain.fxh:841-849`,
`prop_simple_pbr.fx:183`, use `FadeState = 1`); water except base colour.

### 11.10 Absence claims (scan: `Select-String` over all 156 sources, 2,284,401 B)

| claim | hit count |
|---|---|
| `BlendTerrainSlush` has no caller | **1** hit, its definition `functions_terrain.fxh:488` |
| `ENABLE_TUNDRA_SHADING` never defined | **1** hit, `#ifdef` at `terrain.fxh:1259` |
| `BlendTerrainGrit` never called with `sampleCliff = true` | **5** call sites (four distinct rows above + definition), all `false` |
| `psTerrain` in exactly one include | **6** hits, all `terrain.fxh`: `:839` + `:2120, :2157, :2184, :2300, :2327` (`SetPixelShader(psTerrain(...))`) |
| `ToneMappingLite` defined once | **3** hits in `posteffect_aa_bloom.fx`: `:41`, `:392`, `:477` |
| `TerrainYCCToRGB` has no caller | **1** hit, `functions_terrain.fxh:543` (dead variant) |

One-line summary (as of 2026-11-07): `PSMain ≈ psTerrain` (matches GammaToLinear, per-channel tint, LinearToGamma,
exposure after gamma, gated ToneMappingLite; missing normal page, parallax, self-shadow, baked height/spec, bump,
wetness, cavity, PbrLighting, scattering, undiscovered); `PropPS ≈ psPlant / psBaseDiffuse / prop_terrain.psProp`;
`WaterPS ≈ water_ocean.fx:443-450` without the `cWaterQuality` lerp, night and shadow factors; `tonemap =
posteffect_aa_bloom.fx:465-478` exactly, missing `:461` darkening, `:486` dither, `:500` GammaAdjust and ColorGrade.

## 12. How to decode the compiled shaders (tooling)

Source: `tools/SHADER-DECODE.md` (2026-11-02). No Anno-specific `.fxo` decoder exists publicly (as of 2026); the
general DXBC/DXIL tools work. GitHub search then: `anno 1800 shader` 0 repos, `anno 2070 shader` 0, `fxo shader` 2
unrelated (SweetFX Oculus, Ragnarok Online 2 D3D9 `.fxo`); `anno-mods/FileDBReader` has 21 interpreters in
`FileFormats/` (`ctt`, `tmc`, `a7tinfo`, `map_Gamedata`, `Island_RD3D`, …) and none for `.fxo`;
`anno-mods/asset-extractor` stops at RDA → XML / DDS / CFG; `anno-mods/AssetViewer` has no shader decode.

| tool | does | note |
|---|---|---|
| `fxc.exe /dumpbin` | DXBC (SM 5.x) → assembly + cbuffer layout | Windows SDK 10.0.22621 / 10.0.26100 installed |
| `dxc.exe -dumpbin` | DXIL (SM 6.x) → disassembly | needed for `pso_cache.xml` blobs (§9.4) |
| YYadorigi/HLSL-Decompiler | DXBC / DXIL / SPIR-V → HLSL, as a RenderDoc custom tool (`{input} -dxbc` / `-dxil`) | 113 stars |
| `javelinlinV2/HLSLDecompiler` | DXBC → HLSL (3Dmigoto fork) | |
| `Kalmarv/iridia` | DXBC / DXIL / SM2-3 → naga → WGSL | |
| RenderDoc | capture the game (DX11/DX12): PSO, bindings, shader text | one GPU job at a time (AGENTS.md) |

`tools\ShaderAudit`:

```powershell
ShaderAudit "<game folder>" --catalog --out docs\SHADER-CATALOG.md          # every live .fxo (56,832)
ShaderAudit "<game folder>" --dump "data/shaders/cache/<hash>_<hash>_<hash>.fxo" <outDir>   # effect.txt + shaders/NN_name.dxbc + .asm
ShaderAudit --file <effect.fxo> --dump <outDir>
```

`fxc`/`dxc` are ground truth (compiler output); a decompiler is checked against them. What the `.fxo` gives: cbuffer
names/offsets/sizes (RDEF via `fxc`), the variant's defines (`GlobalDefines` / `LocalDefines`), stage and entry
(`Shaders/None/Name`), DX12 root signature, registers, spaces, resource states (`RootSignature`), render/sampler state
per pass (`RenderStateBlocks`, `Techniques`), exact instructions (disassembly). That was the missing piece for
`Dx12Shader`: PSO layout and cbuffer contract read from the game instead of guessed.

## A. Evidence addendum (slot addresses, ranges and counts not repeated in the body)

- **`CShaderManager12` primary vtable slot addresses** (slot → address of the slot): 0 `0x1451f2fa0`, 1 `0x1451f2fa8`,
  2 `0x1451f2fb0`, 3 `0x1451f2fb8`, 4 `0x1451f2fc0`, 5 `0x1451f2fc8`, 6–9 `0x1451f2fd0`…`0x1451f2fe8`, 10 `0x1451f2ff0`,
  11 `0x1451f2ff8`, 12 `0x1451f3000`, 13/14 `0x1451f3008`…`0x1451f3010`, 15 `0x1451f3018`, 16/17
  `0x1451f3020`…`0x1451f3028`, 18 `0x1451f3030`, 19 `0x1451f3038`, 20 `0x1451f3040`, 21 `0x1451f3048`, 22 `0x1451f3050`,
  23 `0x1451f3058`, 24 `0x1451f3060`, 25 `0x1451f3068`, 26 `0x1451f3070`, 27 `0x1451f3078`. Secondary: 0 `0x1451f3088`,
  1 `0x1451f3090`, 2 `0x1451f3098`, 3 `0x1451f30a0`, 4/5 `0x1451f30a8`…`0x1451f30b0`, 6 `0x1451f30b8`, 7–9
  `0x1451f30c0`…`0x1451f30d0`, 10 `0x1451f30d8`, 11 `0x1451f30e0`, 12 `0x1451f30e8`, 13 `0x1451f30f0`, 14 `0x1451f30f8`.
  Shared targets live in the manager base TUs `0x141e98xxx` / `0x141fbexxx`. `CreateManager` dispatch would be through
  `0x1451f3fb8+0x38` (call site not located).
- **Manager `Update` phase 1** (`0x141d57d80`): per pending node `node[4]`; `effect+0x150 == 0` → skip; else
  `FUN_141cddc90(effect)` + `thunk_FUN_14f922d00(effect)` (`0x141cddc90`, `0x14f922d00`), erase if `+0x151 != 0`,
  otherwise append to `+0x1a8` (or move via `FUN_140090f10`, `0x140090f10`); phase 2 uses `node[8]`; the creator tick is
  `0x141d51410`. Manager `+0x1f9` is part of the same layout seen by both `FUN_141e98260` callers.
- **Function ranges (RD3D-FXO-SCHEMA)**: `0x14009c2d0..0x14009c341` (string getter, end `0x14009c341`),
  `0x141f11720..0x141f11792` (end `0x141f11792`), `0x141cdd660..141cddba1`, `0x141cf2590..141cf265f`,
  `0x141cf2d40..141cf3411`, `0x141cf9bb0..141cfa4a3`, `0x141cfa4b0..141cfab8c`, `0x141cfab90..141cfb26c`,
  `0x141cfb270..141cfb94c`, `0x141cfb950..141cfbff4`, `0x141d04810..141d04889`, `0x141d73b60..141d73bde`,
  `0x141e2b030..141e2bdb4`, `0x141e30890..141e312d5`, `0x141f31e80..141f32027`; functions `0x141d2ab10`, `0x141d4e5e0`,
  `0x141d4f340`, `0x141d643b0`, `0x141db3d40`, `0x141e31310`, `0x141f117a0`, `0x141f31db0`.
- **RD3D-SHADERS**: renderer factory `0x141c37c30`, pass table builder `0x141c389b0`, first IO call `0x141c3a244`;
  `DefineRenderPassIO` body `0x141c3db80..0x141c3dcc5`; record masks `& 0xffffff00` / `0xffffff00ffffffff`; 28,122 `.?AV`
  RTTI strings (short ids such as `.?AVBAB`); `0x141d53710` (compute, §C 11).
- **Counts**: 52,128 containers need a non-empty `LocalDefines` vector (the 2,976-era figure; now 46,368 unmatched, §3.3);
  520,560 nodes not checked for DXIL (520,608 − 48 dumped).
- **Technique-set decompile anchors**: the `InitTerrainTechniques` lines `0x141da4f8*`, `0x141da4f9*` (`FindTechniqueSetByName`,
  i.e. `0x141da4f9`…) and `0x141da4fc*` (loop, `0x141da4fc`…). Viewer: `IRenderPass.Begin()` parameterless;
  `PassRegistry.Run(set)`.
- **Source-map values**: `-0.344`, `-0.714` (YCC constants, signed); `constants.fxh:144` (`cGammaAdjust`), `constants.fxh:205`
  (`cWaterQuality`), `functions_pbr_lighting.fxh:299` (nDotL clamp), `functions_pbr_lighting.fxh:360` (`float3(0.30,0.37,0.40)`),
  `terrain.fxh:1082` (`#else` 0.5), `terrain.fxh:121-123` (`BRDF_SELF_SHADOW`), `water_ocean.fx:443-445` (water palette lerp),
  `model_common.fxh:385,562`, `Dx12Viewer.cs:100-115` (viewer, as of 2026-11-07).
- **AGENT-MATSHADER**: discard threshold `-0.020000` (W < 0.02); `dr3d.data` / `rd3d.data` block size 2 (as spelled in the
  source); `materialalphas2` = `MaterialAlphas2` corpus example `0x1F`.

## C. Corrections

| # | older claim | newer / better claim | evidence that decided | dates |
|---:|---|---|---|---|
| 1 | hash inputs of the cache name UNKNOWN; effects located by entry point only (READER-FXO §2, §5.2); "hash function was not recovered" (SHADER-DEFINE-TABLE §4.4) | hash1 constant salt, hash2 = MD5(`.fx` bytes), hash3 = MD5(`stem|variant|Global|Local`) | code chain §3.3 + 8,736 reproduced containers | 2026-11-07 → 2026-11-08 |
| 2 | 2,976 containers / 30 families reproduce; "LocalDefines is not stored" (HASH3 limits §1, KEY) | 8,736 / 58 families; the serialized local table *is* the vector for terrain and many families, not for `cloth` | HASH3 §LocalDefines (self-superseding note in the source) | 2026-11-08 |
| 3 | ghost sample has 56 DXBC blobs (READER-FXO byte walk) | 62 shader nodes, 732,848 B (SHADER-DECODE `ShaderAudit`) | node count vs DXBC magic walk measure different things; 62 is the decoder's count. Not re-measured | 2026-11-02 / 2026-11-07 |
| 4 | 329,472 shader records (READER-FXO §4) | 520,608 shader nodes (AUDIT-SHADERS, full catalogue, 0 unreadable) | full-population catalogue; READER-FXO's count method not stated — kept as the earlier figure | 2026-11-02 / 2026-11-07 |
| 5 | shipped blobs are SM 5.0 DXBC (AUDIT, DEFINE-TABLE §5) | DX11 variants are `*_5_0`, DX12 variants `*_5_1` (ghost sample `ps_5_1`/`vs_5_1`; manager picks by feature level §7.4) | AUDIT sampled 48 DX11 blobs only | 2026-11-02 / 2026-11-07 |
| 6 | runtime cache: 81 `.fxo` (RUNTIME-CACHE) | 182 files, 74.7 MB + 58 MB `pso_cache.xml` (catalog §2c); `pso_cache.xml` 69,475,307 B (PSO-CACHE) | user state grows with play; all three are point-in-time counts | 2026-11-07 / 2026-11-08 / 2026-11-27 |
| 7 | predefined-target formats "must come from the PSO cache" (FXO-RENDER-TARGETS) | `pso_cache.xml` holds no RTV/DSV formats; formats are set at PSO creation by `SetupRenderTargetFormats` `0x141d4c010` from the effect slot / bound targets | PSO-CACHE §6 negative scan over 1,588 payloads | 2026-11-03 → 2026-11-07 |
| 8 | `FUN_141e30890` resolves an `RTT_*` string and asks for a descriptor via `FUN_14009c2d0` | technique serialiser; `FUN_14009c2d0` is the `Name` string read; RTT lookup is `FUN_141c43310` | RD3D-FXO-SCHEMA §2–§3 decompile | 2026-11-07 |
| 9 | `pso_cache.xml` schema not decoded; `FUN_1400ca070` is the writer (SHADERMANAGER §9.7) | schema decoded (§9.1); `FUN_1400ca070` is a task-queue submit; reader/writer is `CPSOCreator12::Init` `0x141d51e90` | PSO-CACHE §2 | 2026-11-02 → 2026-11-07 |
| 10 | PSO key = FNV-1a-32 over the 5 shader blobs (RD3D-SHADERS §4.2, SHADERMANAGER §5.1) | the map key is a 64-bit FNV over the zeroed 0x290-byte desc (`FUN_141d53ea0`); the 32-bit blob FNV in `0x141d4ba70` is creator-internal | PSO-CACHE §4.2 | 2026-11-02 → 2026-11-07 |
| 11 | `CreateGraphicsPipelineState` = device `vtbl+0x58`, called by `FUN_141d53710` (RD3D-SHADERS §4.2, SHADERMANAGER §6) | graphics = `+0x50` via `FUN_141d534c0`; `+0x58` = `CreateComputePipelineState` via `FUN_141d53710` (ID3D12Device derives from ID3D12Object) | PSO-CACHE §4.1 | 2026-11-02 → 2026-11-07 |
| 12 | `pso_cache.xml` lives in `<shader root>data/shaders/` (`+0xe0`, SHADERMANAGER §4.4) | the observed file is in `Documents\Anno 1800\shaders\precompiled`; `+0xe0` is set from the engine path when an override is configured (§7.5) — which applies on this install is INFERRED | file location (PSO-CACHE) vs code default | 2026-11-02 / 2026-11-07 |
| 13 | `CRenderEngine+0x230` is the manager table (`archive/testings/CRENDERENGINE.md` §3) | `+0x230` is the renderer table; manager table INFERRED `+0xf0` | `0x141c42170` indexing + factory id range (SHADERMANAGER §1) | 2026-11-02 |
| 14 | `FUN_141e9a040` composes `data/shaders/cache/<name>` (CACHE-KEY) | `FUN_141e9a040` is the named `InitDirectories` (directory strings); `FUN_141e97d00` is `PreCreate` | `rd3d::CShaderManager::InitDirectories` literal (SHADERMANAGER, RD3D-SHADERS) | 2026-11-02 / 2026-11-08 |
| 15 | the `FindTechniqueSetByName` string carries only per-effect pairs (TERRAIN-DEFINES §2b, `FUN_141db4870`) | that is a different string from the hash3 text (`FUN_141db4be0`), which does include the globals; both stand | different composer functions | 2026-11-05 / 2026-11-08 |
| 16 | terrain defines 2–6 gated only by technique-set/settings bytes (HASH3 table) | also gated by the virtual `feature` flag `0x141da5a51 CALL [RAX+0x80]` (TERRAIN-DEFINES §3) | instruction list in TERRAIN-DEFINES; the HASH3 table omits it | 2026-11-05 / 2026-11-08 |
| 17 | `0x145050ad8` / `0x144416a90` = memory-stream vtable / init in `CShaderFiles` slot 6 (SHADERMANAGER §5.3) | same addresses are the MD5 object vtable / `MD5_Update` (HASH3) | HASH3 instruction evidence; the slot-6 reading is likely an MD5 of the blob — OPEN | 2026-11-02 / 2026-11-08 |
| 18 | EFormat names 35–38 = `BC2`, `BC3`, `BC2_SRGB`, `BC3_SRGB` (RD3D-SHADERS §7) | 35 `BC2`, 36 `BC2_SRGB`, 37 `BC3`, 38 `BC3_SRGB` (pointer array dereferenced, RD3D-FXO-SCHEMA §5.4); the DXGI column of RD3D-SHADERS is unaffected | RD3D-FXO-SCHEMA read each pointer; table count also differs (46 named vs 48 DXGI entries) | 2026-11-02 → 2026-11-07 |
| 19 | DX11 `psBakeSplat` reads diffuse red as mask and writes `GBA` | DX12 swizzle restores RGB; coverage from sampled alpha | AGENT-MATSHADER §5 (`03a73a...asm:449-454,487-496`) | 2026-11-07 |
| 20 | "4 ids per word" (`TERRAIN-MATERIAL-SET.md`) | six 5-bit ids / alphas per word | `01_psBakeSplat.asm:207-209` | 2026-11-07 |
| 21 | cliff albedo is lerped into the terrain (`ENGINE-TERRAIN-SURFACE.md` §3.9/§10.1) | cliff is normal-only; all 5 `BlendTerrainGrit` calls pass `sampleCliff = false` | §11.2 shipped source, compiler arity | 2026-11-07 |
| 22 | `--extract` takes a directory (`ENGINE-WATER.md` §0) | one exact path | `Program.cs:333-353` | 2026-11-07 |
| 23 | `hsBaking` / `dsBaking` / `vsBaking` NOT FOUND in the shipped cache (READER-FXO §3a) | listed in a decoded `terrain_baking` container (AGENT-MATSHADER §6) | the entry-point scan and the decode disagree; OPEN which one is right for DX12 variants | 2026-11-07 |
| 24 | "The 20 / 7 / 3 / 1.5 numbers" (old catalogue) | unattributed; do not use | catalog §11 (primary) | 2026-11-27 |

## O. Open

| item | state | tried |
|---|---|---|
| hash1 input string | NOT FOUND | 22 strings × 6 encodings = 132 digests |
| hash2 of the 18 bytecode-less families | OPEN | raw + 5 normalisations of 89 sources; 89 stems for hash3 → 0 |
| LocalDefines producer for non-terrain families; `cloth`, `model_lowpoly`, `prop_plant`, `decal_pbr` partial; `prop_decal`, `prop_terrain`, `model_pbr`, `model_decal` 0 | OPEN | serialized tables, all subsets / values / orders for `cloth` |
| variant string `EffectFile+0xb8` | OPEN | empty in all reproduced rows |
| `+0x60` compiler-job name producer | OPEN | `FUN_141e9a040` / `FUN_141e97d00` |
| per-frame writer of settings `+0x174..+0x178` | INFERRED `UpdateFrameConstants` `0x141e670d0` | listing body is a 1-byte stub |
| `FUN_141e78ef0` dispatch selector; `0x141da5a51` feature target; `terrain+0x29..+0x34` meanings; `settings+0x1b0 & 0x20` writer; runtime `+0x50` / `+0x68` values | OPEN | table bases probed; no live read |
| emitters for `MAX_RIVER_FLOW_SPEED`, `UNDERWATER_*`, `PARTICLE_*`, `FFT_*`, `DCLUSTER_*`; effect-registry array shape | OPEN | same recipe not run |
| tags `0x8004`/`0x8005` byte meaning; DXBC 5.0 vs 5.1 per variant | OPEN (partly answered by §2) | — |
| `.fxo` loader site: `*.fxo` string at `0x14520bb10`, referenced at `0x141e9b2ae` (containing function not decompiled then — `NO FUNCTION`) | OPEN | the hash chain (§3.3) reaches the loader through `FUN_141e9c410` / `FUN_141e9ca70` |
| engine path writing zero-shader containers (proof of §4.7 inference) | OPEN | not opened |
| `BeginTechnique` API; class of the `pass+0x328` PSO object; `CShaderDefines` internals | NOT FOUND / OPEN | no literal; vtable unresolved |
| `DefineRenderPassIO` 16-byte descriptor, `a4`/`a5` enums; per-value names of `DAT_1451f39a0` | NOT FOUND | `Trace` of stack stores |
| `pso_cache.xml` state-section layout, header hashes, `PSV0+0x04` exact meaning, `<Hash>` re-derivation | OPEN | MD5/FNV tests |
| `cBakedDiffTexArray` slice count; `groundMaterial+0x2c`; `psBakeSplat` RT identities; terrain layer assignment | OPEN | §10 |
| `cDarkeningFactor`, `cGammaAdjust`, `cWaterQuality`, `BLUE_NOISE_TEX_SIZE` values; sign of `Terrain.LightDirection`; per-prop technique/state block | NOT FOUND / OPEN | §11 |
| `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` in the global table | OPEN | not recovered |

## N. Not carried (coverage-gate tokens dropped on purpose)

Each line: source — reason — tokens. Facts behind these tokens are in the named section in another spelling; nothing below is a
fact that was dropped. Duplicate tokens across sources are listed once per source.

- **FXO-RENDER-TARGETS** — notation/wording variant (range, expression, glob, label) of a fact carried in §2.4: `char*[29]`
- **FXO-RENDER-TARGETS** — standard C++/D3D12 type or API name, not a game fact: `d3d12_graphics_pipeline_state_desc.rtvformats[8]`
- **FXO-RENDER-TARGETS** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `rd3d-passbind.md`
- **ENGINE-SHADER-CACHE-HASH3** — notation/wording variant (range, expression, glob, label) of a fact carried in §3.3: `0x144416a40/a90/8e0/bd4` `settings+0x174..+0x178` `settings+0x175`
- **ENGINE-SHADER-CACHE-HASH3** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs/anno1800/engine/engine-shader-hash3.tsv` `docs/anno1800/engine/engine-shader-localdefines.tsv`
- **ENGINE-SHADER-CACHE-KEY** — notation/wording variant (range, expression, glob, label) of a fact carried in §3: `cshadowpartition*` `gui_*` `hash1_md5_hash3.fxo` `md5(stem|""|globals|"")` `posteffect_*`
- **ENGINE-SHADER-FAMILIES** — notation/wording variant (range, expression, glob, label) of a fact carried in §4: `cshadowmap*` `top_source`
- **ENGINE-SHADER-FAMILIES** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs/anno1800/engine/engine-shader-families.tsv`
- **ENGINE-SHADER-RUNTIME-CACHE** — notation/wording variant (range, expression, glob, label) of a fact carried in §5: `data/shaders/fx/*.fx`
- **SHADER-DEFINE-TABLE** — notation/wording variant (range, expression, glob, label) of a fact carried in §6.1-§6.5: `"%d\0%i\0"` `0x1451fcfe0` `0x51e…` `0x520…` `data/shaders/fx/misc.fx` `data/shaders/fx/misc_arrow.fx` `effectfile/localdefines/none`
- **SHADER-DEFINE-TABLE** — tool / scratch path or tool internals: `anno-shaders` `indexof`
- **SHADER-DEFINE-TABLE** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs\anno1800\reference\testings\audit-shaders.md`
- **SHADER-SOURCE-MAP** — notation/wording variant (range, expression, glob, label) of a fact carried in §11: `+clgtdirection` `.ctt` `1/samplecount` `140173209` `airqualityalphamodify(...)` `compressldr(color)` `computecloudboxcolor` `computeskyboxcolor` `data/shaders/fx/*.fx` `data/shaders/include/*.fxh` `gammatolinear(cpropdiffusetex)` `min()` `normalfilename` `normalsample.a` `polluted_water_*` `pow(·,2.2)` `prop/type` `use_alpha_ref` `−clgtdirection`
- **SHADER-SOURCE-MAP** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs/anno1800/engine/engine-atmosphere.md` `docs/anno1800/engine/engine-prop-shading.md` `docs/anno1800/engine/engine-terrain-surface.md` `docs/anno1800/engine/engine-water.md`
- **TERRAIN-DEFINES-RE** — notation/wording variant (range, expression, glob, label) of a fact carried in §6.6: `(*vtable[0x10])(vec)` `*(byte*)pppuvar1=0` `*(longlong*)(param_1+0x58)` `.data2` `.sdata` `0x141cb03f0` `0x141cf18f0` `0x141e99930` `b"shader_quality"` `bl=0` `bl=1` `cenginesettings+0x1b0` `cenginesettings+0xea` `fun_140050d00(param_2+4,&dat_1451e3b3c,"%u")` `fun_141cdc110` `key=value` `l"data/shaders/include/constants_terrain.fxh"` `pppuvar1[3]=0xf` `rbx=rcx` `rcx=r13` `rcx=rbx` `settings+0x176` `settings+0x177` `settings+0x178` `terrain+0x2b` `terrain+0x2c` `terrain+0x2f`
- **READER-FXO** — notation/wording variant (range, expression, glob, label) of a fact carried in §1: `data/shaders/cache/1322b0ad…_841c580b…_8600c8cb….fxo` `data/shaders/fx/terrain_baking.fx`
- **READER-FXO** — tool / scratch path or tool internals: `gameshaders`
- **AGENT-MATSHADER** — notation/wording variant (range, expression, glob, label) of a fact carried in §10: `1/materialidblocksize` `2c−1` `<repetition>` `blendop` `data/shaders/cache/1322b0ad…_8bff39b8…_0094032c….fxo` `data/shaders/cache/1322b0ad…_c157893f…_02e78b44….fxo` `data/shaders/fx/terrain*.fx` `floor(pos)` `island+0xb4/0xb8/0xbc` `islandsize-1` `material+0x100..0x118` `o0.xyz` `o0/o1/o2` `param_1+0x108` `param_1+0x90/+0x98/+0xa0/+0xa8` `r,g,b` `this+0x29…+0x34` `…/fx/terrain*.fx` `…detailed` `…simple`
- **AGENT-MATSHADER** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs/anno1800/engine/engine-terrain-surface.md`
- **AUDIT-SHADERS** — notation/wording variant (range, expression, glob, label) of a fact carried in §1.5: `ctrnislandmatrix0/1` `data\shaders\cache` `disable_*` `effectfile/shaders`
- **AUDIT-SHADERS** — tool / scratch path or tool internals: `maindata\*.rda` `maindata\file.db` `shaderaudit.program.catalog` `shaders\*.asm` `shaders\*.dxbc`
- **RD3D-FXO-SCHEMA** — notation/wording variant (range, expression, glob, label) of a fact carried in §2: `"d32f"` `"name"` `"stateblocks"` `*puvar4` `*resourceconstants/*/format` `adapter[1]` `ceffectfile12::serialize(fdb)` `ceffectfiletechnique` `dynamiccolor2` `dynamiccolor2..5` `dynamiccolor3` `dynamiccolor4` `dynamiccolor5` `dynamiccolorn` `effectfile/rendertargets` `filedb_writetag(name)` `fun_1400b1f40` `fun_141f11720` `local/globalresourceconstants` `rendertargets0..rendertargets7` `rendertargets2` `rendertargets3` `rendertargets4` `rendertargets5` `rendertargets6` `rendertargets7` `rendertargetsn/dynamiccolor0..7` `rendertargetsn/dynamicdepth` `stateblockname1` `stateblockname2` `stateblockname3` `stateblockname4` `stateblockname5` `stateblockname6` `stateblockname7` `techniques/*` `techniques/<n>/passes` `vt[2]` `w,h` `{begin,end}` `…/type`
- **RD3D-FXO-SCHEMA** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `docs/anno1800/tools/shader-decode.md`
- **RD3D-FXO-SCHEMA** — tool / scratch path or tool internals: `tools/shaderaudit/effectfile.cs`
- **RD3D-PSO-CACHE** — notation/wording variant (range, expression, glob, label) of a fact carried in §9: `(**(code**)(*param_3+8))` `.antialiasedlineenable` `.conservativeraster` `.cullmode` `.depthbias` `.depthbiasclamp` `.depthclipenable` `.depthenable` `.depthfunc` `.depthwritemask` `.fillmode` `.forcedsamplecount` `.frontcounterclockwise` `.multisampleenable` `.quality` `.slopescaleddepthbias` `.stencilenable` `.stencilreadmask` `.stencilwritemask` `0x02c` `0x034` `0x390..0x3b8` `0x3ba+s` `1≤samplecount≤16` `1≤u32[x+0x240]≤8` `<hash>%d` `<lastusage>%d` `<size>%d` `alphatocoverageenable` `annoengine` `blob->vtable[+0x18/+0x20]` `cachedpso.cachedblobsizeinbytes` `cachedpso.pcachedblob` `d717cbac…` `dat_1451f39a0[...]` `depthstencilstate` `independentblendenable` `numentries` `numrt` `numrt/rtv/dsv/sample` `numstrides` `pbufferstrides` `primitivetopologytype` `prootsignature` `pso->vtable[+0x40]` `psodeclaration` `rasterizedstream` `rasterizerstate` `rd3d::cpsocreator12::init` `rendertarget[0]` `sampledesc.count/quality` `sampledesc.quality` `shader_version_type` `uvar8` `vs/hs/ds/gs/ps` `vtable[+0x58]` `x+0x240/0x244/0x264/0x268` `{ptr,size}`
- **RD3D-PSO-CACHE** — standard C++/D3D12 type or API name, not a game fact: `d3d12_compute_pipeline_state_desc` `i64` `id3d12devicechild`
- **RD3D-PSO-CACHE** — tool / scratch path or tool internals: `rdsdk/io/inout.cpp`
- **RD3D-SHADERMANAGER** — notation/wording variant (range, expression, glob, label) of a fact carried in §7.1-§7.6: `"rd3d::class::method"` `*outhash` `+0x040` `+0x6c` `0x1451f2fd0…e8` `0x1451f3008…10` `0x1451f3020…28` `0x1451f30a8…b0` `0x1451f30c0…d0` `4.10` `4.11` `cdevice3d12` `ceffectfile12::addpass` `ceffectfile12::buildrootsignature` `ceffectfile12::copyrootsignaturedecl` `ceffectfile12::deserialize` `ceffectfile12::loadeffect` `ceffectfilepass12::createpsos` `ceffectfilepass12::releasepsos` `cpsocreator12+0x08` `createmanager(i)` `crenderengine+0x3d0` `crenderengine12::createmanager(int)` `cshadermanager+0x50` `cshadermanager12+0x228` `cshadermanager12+0x238` `cshadermanager12::collectstaticsamplers` `cshadermanager12::cshadermanager12` `cshadermanager12::geteffect` `cshadermanager12::unloadeffect` `cshadermanager12::~cshadermanager12` `cshadermanager::initqualitydefines` `cshadermanager::precreate` `cshadermanager::release` `d:\projects\anno7\source\...\x.cpp` `getresourcecount()` `invalidateshadercache()` `l"cshaderfiles"` `l"cshaderincludes"` `mgr+0x200` `new(0x20)` `new(0x28)` `new(0x50)` `new(0x70)` `setshadermodeldefines()` `unloadeffect(effect*)` `vs/hs/ds/gs/ps_version` `vtable+0x248` `vtbl+0x80` `…def0…` `…eff0…` `…f1f0…` `…f3f0…` `…f5f0…` `…f7f0…` `…fbf0…` `…fdf0…` `…fef0…`
- **RD3D-SHADERMANAGER** — doc path — old name; links use the plan's new names (ANNO1800-NN-…): `..\..\archive\testings\crenderengine.md`
- **RD3D-SHADERMANAGER** — standard C++/D3D12 type or API name, not a game fact: `addref` `collectstaticsamplers(vector<csampler*>)` `createpixelshader` `d3d12_root_signature_desc` `d3d12_sampler_desc[]` `id3d12device::createvertexshader` `id3d12pipelinestate*` `id3d12shader*` `sizeof(d3d12_sampler_desc)` `std::list` `std::map::operator[]` `std::mutex` `std::string*` `std::wstring` `vector<void*>` `void**` `x86:le:64`
- **RD3D-SHADERS** — notation/wording variant (range, expression, glob, label) of a fact carried in §7.7-§7.8: `"bloom"` `"quotes"` `"rd3d::class::method"` `"rd3d::crenderengine::definerenderpassio"` `"smaa"` `"timequery"` `"tonemap"` `"unknown"` `"…\source\components\renderengine\…\file.cpp"` `+0x2f8/+0x300/+0x310` `.xdata` `0x1451ec520…0x1451ec658` `1…0x21` `>g_result<` `[rsp+0x28]` `b0..bn` `called-from` `cb<name>` `cbaked*texarray` `cbakeddiff/height/spec/normaltexarray` `cbmaterial*` `cdevice3d12` `ceffectfilepass12::createpsos` `ceffectfilepass12::getvertexsemantics` `ceffectfilepass12::initialize` `ceffectfilepass12::isready` `ceffectfilepass12::releasepsos` `ceffectfilepass12::setstateblock` `ceffectfilepass12::setuprenderstate` `char*[48]` `cnode*map` `cnodenormalmap/tintmap/heightmap/granularitymap` `csessionterrain` `cshadermanager12+0x238` `ctexture0` `ctexture1` `ctexture<n>` `depthstencilstate` `desc+0x20/+0x28` `desc+0x240` `desc+0x244..0x263` `desc+0x264` `desc+0x268/0x26c` `desc[0..3]` `desc[1]` `desc[2]` `desc[3]` `entry+0x08` `entry+0x10` `entry+0x18` `expecteddxgiformat` `fftgradients0/1` `fun_141c3db80` `fun_141d53aa0(0,&blob)` `fun_141d5a0d0` `fun_1443d8b60(buf,0,0x1e4)` `getbufferpointer()` `getbuffersize()` `intermediate0/1` `iorecord` `modelgpucull*` `numdescriptorranges` `particleperconfig*` `pass+0x5a` `physwavescur/norm` `postcas*` `postseqmrt0..8` `propgpucull*` `rasterizerstate` `rf_*` `s0..sn` `sampledesc.count/quality` `scattvolume*` `shadowinfo*` `ssaoquarter*` `ssaoztex0/1` `t0..tn` `u0..un` `u32[192]` `view+0x3c` `waveheights0/1` `{4,5,8,0x15,0x16}`
- **RD3D-SHADERS** — standard C++/D3D12 type or API name, not a game fact: `d3d12_blend_desc` `d3d12_descriptor_range[]` `d3d12_root_parameter[0x20]` `d3d12_root_parameter_type` `id3d12device::creategraphicspipelinestate` `id3d12device::createrootsignature` `purecall` `sizeof(d3d12_root_parameter)` `sizeof(d3d12_static_sampler_desc)` `vector<iorecord>` `vector<renderpassobject*>` `x86:le:64`
- **SHADER-DECODE** — notation/wording variant (range, expression, glob, label) of a fact carried in §12: `data/shaders/cache/1322b0ad…841c580b…8600c8cb….fxo`
## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `.fxo` cache name rule (hash1/hash2/hash3) | have — 8,736 / 55,104 reproduced, 58 families | §3.3, `engine/engine-shader-hash3.tsv` | DS |
| direct `.fxo` lookup for terrain + water by hash3 | have (rule) / viewer use unverified | §3.3 | VW |
| LocalDefines vector for props/models (`prop_*`, `model_*`, `decal_pbr`, `cloth`) | missing | §3.3, §O | DS |
| 18 bytecode-less layout families → constant headers | have — 18/18 | §4, `engine/engine-shader-families.tsv` | DS |
| per-effect `#define` emitters (6 decompiled) | partial — remaining emitters not read | §6.3, §6.5 | DS |
| global define state machine (`+0x50`, `+0x68`) | have (code) / runtime values missing | §6.6 | DS |
| `.fxo` schema serializer field map | have | §2 | DS |
| predefined render-target formats | missing (not in `.fxo`, not in `pso_cache.xml`) | §2.4, §9 | DS |
| shipped shader bytecode bound by the viewer per pass | missing / to verify per family | §1, §11 | VW |
| source-map `RenderOmission` list (§11.9) printed by the viewer | to verify | §11.9 | VW |

