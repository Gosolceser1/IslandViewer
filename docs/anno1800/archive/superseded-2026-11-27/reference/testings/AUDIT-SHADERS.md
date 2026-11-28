# Compiled shader audit — every `.fxo` under `data/shaders/cache`

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (mtime)
Supersedes: -        Superseded by: -

Short version: **56,832 effects in the index, 56,832 decoded, 0 unreadable. 520,608 shader
nodes, 6,089,211,620 bytes of bytecode (5.671 GiB), 9 distinct stage sets, 22–42 defines per
effect.** Five effects spanning the stage sets were extracted and dumped; all 48 of their shaders
disassembled with the Windows SDK's `fxc` as Shader Model 5.0 DXBC.

Nothing was edited and nothing was built. The four existing debug binaries were used as-is:

```
C:\Users\vadim\AppData\Local\Temp\opencode\build-shaderaudit\x64\Debug\net10.0\ShaderAudit.exe
C:\Users\vadim\AppData\Local\Temp\opencode\build-seqcore5\x64\Debug\net10.0\SequenceCore.exe
C:\Users\vadim\AppData\Local\Temp\opencode\build-tool-RdaConsole\x64\Debug\net10.0\RdaConsole.exe
game: C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
```

`SequenceCore` was not needed for this task and was not run.

## 1. Corpus and run

The shaders are not loose on disk; `data\shaders\cache` exists only inside `maindata\*.rda`, so the
corpus was enumerated through the index:

```
RdaConsole find "<game>" "data/shaders/cache/*.fxo"
```

56,832 lines, all 56,832 ending in `.fxo` — no non-`.fxo` entries matched, so the wildcard count and
the path-filter count agree.

The catalogue opens `maindata\file.db` once and decodes each FileDB effect through the same reader
the editor uses (`EffectFile.Read` → `FileDbDocument`), summing each shader node's `ByteCode`
payload:

```
ShaderAudit "<game>" --catalog --out "%TEMP%\shader-catalog.md"
```

| | |
|---|---|
| wall clock | 91.96 s |
| catalogue size | 7,937,486 B |
| last line of catalogue | `Decoded 56,832 effect(s), 0 unreadable.` |

The raw catalogue is `%TEMP%\shader-catalog.md` (one row per effect: name, shaders, bytecode,
stages, defines, nodes). It is 7.9 MB of table rows, so only the aggregates are reproduced here.

## 2. Totals

| metric | value |
|---|---:|
| `.fxo` entries in index | 56,832 |
| effects decoded | 56,832 |
| effects unreadable | 0 |
| shader nodes (total shaders) | 520,608 |
| total bytecode | 6,089,211,620 B (5.671 GiB) |
| distinct stage sets | 9 (including the empty set) |
| defines per effect | 22 – 42 |
| shaders per effect | 0 – 62 |
| bytecode per effect | 0 – 732,848 B |
| nodes per effect | 40 – 3,263 |
| average shaders per effect | 9.16 |
| average bytecode per effect | 107,144 B |
| average bytecode per shader node | 11,696 B |
| median bytecode per effect | 104,076 B |
| effects with at least one shader | 55,104 |

`0 unreadable` is a real result, not a skipped check: the loop in `ShaderAudit.Program.Catalog`
increments `failed` on any exception from `EffectFile.Read` or the RDA read and still exits 0 only
when that counter is zero. Every one of the 56,832 blobs parsed as FileDB v3 and yielded the
`EffectFile` root.

## 3. Stage combinations

Stages are the two-letter prefixes of the shader node names (`vs`, `hs`, `ds`, `gs`, `ps`, `cs`),
deduplicated and sorted per effect.

| stages | effects | % of effects | shader nodes | bytecode | MiB |
|---|---:|---:|---:|---:|---:|
| `ps,vs` | 48,960 | 86.15 | 394,272 | 4,724,436,244 | 4,505.6 |
| `gs,ps,vs` | 2,784 | 4.90 | 95,712 | 1,061,270,208 | 1,012.1 |
| *(none — no shader nodes)* | 1,728 | 3.04 | 0 | 0 | 0.0 |
| `cs` | 1,152 | 2.03 | 4,320 | 22,977,264 | 21.9 |
| `cs,ps,vs` | 864 | 1.52 | 6,528 | 36,878,608 | 35.2 |
| `ds,hs,ps,vs` | 864 | 1.52 | 13,824 | 199,652,832 | 190.4 |
| `cs,ds,hs,ps,vs` | 288 | 0.51 | 3,744 | 28,442,112 | 27.1 |
| `ds,gs,hs,ps,vs` | 96 | 0.17 | 2,112 | 15,492,912 | 14.8 |
| `ps` | 96 | 0.17 | 96 | 61,440 | 0.1 |

Two things the table shows plainly:

- 75.73 % of all shader nodes (77.59 % of all bytecode) sit in the plain `ps,vs` bucket.
- No effect uses `gs` without `vs`, and no effect uses tessellation (`hs`/`ds`) without `ps,vs`.
  The three combinations with four or five stages all include tessellation.

### Shader count per effect

| shaders | effects | | shaders | effects |
|---:|---:|---|---:|---:|
| 0 | 1,728 | | 9 | 5,088 |
| 1 | 480 | | 10 | 19,680 |
| 2 | 3,744 | | 11 | 2,400 |
| 3 | 672 | | 13 | 576 |
| 4 | 1,056 | | 15 | 96 |
| 5 | 576 | | 16 | 960 |
| 6 | 9,216 | | 22 | 96 |
| 7 | 2,208 | | 23 | 96 |
| 8 | 6,816 | | 56 | 448 |
| | | | 62 | 896 |

The distribution is not smooth — it clusters on 6, 8, 9 and 10. That is the shape of an effect
shipping several entry points per stage rather than a single pair, and effects 3 and 4 below are
exactly that: one `vs`/`gs`/`ps` triple for arrows plus a second triple for point arrows, or a
terrain set plus a shadow set plus a normals/depth pass.

### Define count per effect

| defines | effects | | defines | effects |
|---:|---:|---|---:|---:|
| 22 | 309 | | 33 | 4,338 |
| 23 | 1,674 | | 34 | 3,018 |
| 24 | 2,613 | | 35 | 2,007 |
| 25 | 1,896 | | 36 | 1,116 |
| 26 | 3,333 | | 37 | 495 |
| 27 | 4,299 | | 38 | 219 |
| 28 | 5,619 | | 39 | 102 |
| 29 | 6,834 | | 40 | 42 |
| 30 | 7,218 | | 41 | 24 |
| 31 | 6,327 | | 42 | 18 |
| 32 | 5,331 | | | |

Mode is 30 defines (7,218 effects); the range is 22–42. The floor of 22 is consistent with the
shared header block every dump inspected carries (`*_VERSION = 50`, `DX_VERSION = 110`,
`RD_FX_VERSION = 0_131`, the `DISABLE_*` toggles) plus per-effect feature defines, but the
catalogue does not list define names, so the names are only quoted for the dumps in §4.

## 4. The five dumps

Five effects were chosen from the catalogue to cover five different stage sets — `cs`, `ps,vs`,
`gs,ps,vs`, `ds,hs,ps,vs` and `ds,gs,hs,ps,vs`. Two non-empty sets were left out: the 96 `ps`-only
effects (one pixel shader each, 48 at 628 B and 48 at 652 B) and the 288 `cs,ds,hs,ps,vs` effects,
which add a compute stage to the tessellation set already shown as effect 4. Each chosen effect was
extracted to `%TEMP%` and dumped from the extracted file (not through the index), so the `--file`
path was exercised as well:

```
RdaConsole read "<game>" "data/shaders/cache/<name>.fxo" "%TEMP%\shader-audit\fxo\<name>.fxo"
ShaderAudit --file "%TEMP%\shader-audit\fxo\<name>.fxo" --dump "%TEMP%\shader-audit\dump\caseN"
```

All five printed `disassembled n/n with fxc/dxc`. The header of every `.asm` is
`// Generated by Microsoft (R) HLSL Shader Compiler 10.1`, i.e. **`fxc`**, and every `.dxbc` carries
the `DXBC` magic with no `DXIL` string — these are Shader Model 5.0 DXBC blobs, not DXIL, so `dxc`
was never the tool that ran.

| # | stages | `.fxo` bytes | shaders | bytecode | defines | nodes | techniques | dump |
|---|---|---:|---:|---:|---:|---:|---:|---|
| 1 | `cs` | 32,552 | 1 | 1,616 | 28 | 665 | 1 | `dump\case1` |
| 2 | `ps,vs` | 36,088 | 2 | 3,620 | 24 | 701 | 1 | `dump\case3` |
| 3 | `gs,ps,vs` | 79,248 | 7 | 42,856 | 23 | 805 | 3 | `dump\case2` |
| 4 | `ds,hs,ps,vs` | 273,312 | 16 | 199,616 | 27 | 1,580 | 9 | `dump\case4` |
| 5 | `ds,gs,hs,ps,vs` | 214,912 | 22 | 157,016 | 30 | 1,276 | 7 | `dump\case5` |

"techniques" is the number of `EffectFile/Techniques/None` nodes in the decoded document, and each
of those has exactly one `RenderTargets0` group, so technique count and pass count are the same
number here.

### Effect 1 — `cs` only

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_246c6a56c1d595b4a759d1a55070604d_7b0603e4af95a325e740516143073a9e.fxo`

| # | shader | stage | bytecode | source hash |
|---|---|---|---:|---|
| 00 | `csBlurUndiscovered` | cs | 1,616 B | `7ecb8ba590b24e1b` |

1/1 disassembled by `fxc`, target `cs_5_0`. Its resource names say what it does: `cUndiscoveredMaskIn`
(t0, unorm 2d) in, `cUndiscoveredMaskBlurred` (u0, unorm 2d) out, and the constant buffer is one
flat array indexed by chunk id.

```
// cbuffer cbBlurUndiscovered
// {
//
//   int4 cUndiscoveredChunks[1024];    // Offset:    0 Size: 16384
//
// }
```

with `dcl_constantbuffer CB0[1024], dynamicIndexed` and `dcl_thread_group 8, 8, 1` in the body.
The define `NUM_UNDISCOVERED_BLUR_CHUNK_CONSTANTS = 1024` in the same effect matches the array
length exactly.

### Effect 2 — `vs` + `ps`

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_4fb6e3b6f677e40945141a6ffbd3c8ad_fbf34061c4c5ff2d17e7a313af09d9db.fxo`

| # | shader | stage | bytecode | source hash |
|---|---|---|---:|---|
| 00 | `vsImGui` | vs | 1,148 B | `e1de897dd48a59ad` |
| 01 | `psImGui` | ps | 2,472 B | `1add9b9b2b75c417` |

2/2 disassembled by `fxc`, targets `vs_5_0` and `ps_5_0`. The pixel shader's constant buffer is
small enough to quote whole — seven scalars, no padding:

```
// cbuffer cbImGui
// {
//
//   uint cImGuiUseCustomSampling;      // Offset:    0 Size:     4
//   uint cImGuiTextureType;            // Offset:    4 Size:     4
//   uint cImGuiChannelMask;            // Offset:    8 Size:     4
//   uint cImGuiMip;                    // Offset:   12 Size:     4
//   uint cImGuiSlice;                  // Offset:   16 Size:     4
//   float cImGuiRangeMin;              // Offset:   20 Size:     4
//   float cImGuiRangeMax;              // Offset:   24 Size:     4
//
// }
```

Resource bindings in the same shader: `cPointClampSampler` (s0), `cLinearClampSampler` (s3),
`cImGuiTex` (t0, 2d), `cImGuiTex3D` (t1, 3d), `cImGuiTexArray` (t2, 2darray), `cbImGui` (cb0).
One `cbImGui` serves a shader that binds all three texture shapes, and it carries a
`cImGuiTextureType` field at offset 4.

### Effect 3 — `vs` + `gs` + `ps`

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_3da8f6fbf20a6753528f2cd9c04d7d5d_a92b4a3731a1ceab44f9cdd5314955bd.fxo`

| # | shader | stage | bytecode | source hash |
|---|---|---|---:|---|
| 00 | `vsArrow` | vs | 7,492 B | `0c90beb51a71f643` |
| 01 | `gsArrow` | gs | 4,732 B | `dc2412eaeb8cf2f2` |
| 02 | `psArrow` | ps | 8,904 B | `d822abb5efd6377b` |
| 03 | `psArrowOpaque` | ps | 7,772 B | `d1622e11eb9a232a` |
| 04 | `vsPointArrow` | vs | 7,568 B | `744fd3820855a270` |
| 05 | `gsPointArrow` | gs | 4,672 B | `406a7b0412ada539` |
| 06 | `psPointArrow` | ps | 1,716 B | `d5804a7b7a7ab339` |

7/7 disassembled by `fxc` — 2× `vs_5_0`, 2× `gs_5_0`, 3× `ps_5_0`. All seven source hashes are
distinct, so these are seven separately compiled programs; the names split into an arrow set and a
point-arrow set, plus `psArrowOpaque`, spread over three techniques. The effect's own constant
buffer is `cbArrow` (12 fields, 96 B total):

```
// cbuffer cbArrow
// {
//
//   float4 cArrowColor;                // Offset:    0 Size:    16 [unused]
//   float4 cArrowBackColor;            // Offset:   16 Size:    16 [unused]
//   float3 cArrowStartWS;              // Offset:   32 Size:    12 [unused]
//   float cArrowThickness;             // Offset:   44 Size:     4
//   float3 cArrowEndWS;                // Offset:   48 Size:    12 [unused]
//   float cArrowTiling;                // Offset:   60 Size:     4 [unused]
//   float3 cArrowZenithOffsetWS;       // Offset:   64 Size:    12 [unused]
//   float cArrowScrollSpeed;           // Offset:   76 Size:     4 [unused]
//   float cArrowIsTwoWay;              // Offset:   80 Size:     4 [unused]
//   float cArrowIsTextured;            // Offset:   84 Size:     4 [unused]
//   float cArrowIsPointGlow;           // Offset:   88 Size:     4 [unused]
//   int cArrowPointCount;              // Offset:   92 Size:     4 [unused]
//
// }
```

The `[unused]` markers are `fxc`'s, not the reader's: in `gsArrow` only `cArrowThickness` is live,
which is why the other eleven fields are tagged. In the same effect `vsArrow` and `psArrow` bind
`cbPerFrame` (plus `cbArrow`); the two geometry shaders are the ones that also bind `cbCamera`.

### Effect 4 — `vs` + `hs` + `ds` + `ps`

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo`

| # | shader | stage | bytecode | source hash |
|---|---|---|---:|---|
| 00 | `vsTerrain` | vs | 12,856 B | `de255e7ef5f800df` |
| 01 | `psTerrain` | ps | 23,212 B | `b5626bfb16d6957d` |
| 02 | `psTerrain` | ps | 17,104 B | `6b0f134de431be5c` |
| 03 | `vsTerrain` | vs | 12,856 B | `de255e7ef5f800df` |
| 04 | `hsTerrain` | hs | 13,168 B | `29d5637803d8d3f8` |
| 05 | `dsTerrain` | ds | 12,320 B | `06e2516f50940c37` |
| 06 | `psTerrain` | ps | 23,212 B | `e83b32b6fd9baa66` |
| 07 | `vsShadow` | vs | 9,956 B | `d7996a565b613eee` |
| 08 | `psShadow` | ps | 1,760 B | `bf133490244d36a3` |
| 09 | `vsShadow` | vs | 9,956 B | `d7996a565b613eee` |
| 10 | `hsShadow` | hs | 14,840 B | `07acb16344704810` |
| 11 | `dsShadow` | ds | 11,132 B | `9492d9b88157b1c9` |
| 12 | `psTerrainNormalsDepth` | ps | 1,632 B | `74521f8dc74ff0df` |
| 13 | `psTerrain` | ps | 17,104 B | `b094b2588a61408d` |
| 14 | `hsTerrainSimple` | hs | 1,404 B | `73d0e0aefb20fcba` |
| 15 | `psTerrain` | ps | 17,104 B | `e8ed9e25e2a0866e` |

16/16 disassembled by `fxc` — 4× `vs_5_0`, 3× `hs_5_0`, 2× `ds_5_0`, 7× `ps_5_0`. This is the
richest case and the one that shows why node count is not program count: 16 nodes but only **14
distinct source hashes** — `vsTerrain` appears twice with the identical hash `de255e7ef5f800df`, and
`vsShadow` twice with `d7996a565b613eee`, so one compiled blob is referenced from two nodes. The
effect holds nine techniques, and its node names cover terrain, terrain shadow, normals/depth and a
simplified hull.

Quoted layout, the effect-specific terrain buffer as seen by `psTerrain`:

```
// cbuffer cbTerrainRenderParams
// {
//
//   float4 cTrnRenderParams;           // Offset:    0 Size:    16 [unused]
//   float cTrnUnitScale;               // Offset:   16 Size:     4 [unused]
//   float cSubSurfaceTiling;           // Offset:   20 Size:     4 [unused]
//   float cSubSurfaceDistortion;       // Offset:   24 Size:     4 [unused]
//   float cSubSurfaceDepth;            // Offset:   28 Size:     4 [unused]
//   float4 cTrnIslandMatrix0;          // Offset:   32 Size:    16
//   float4 cTrnIslandMatrix1;          // Offset:   48 Size:    16
//   float2 cTrnIslandSize;             // Offset:   64 Size:     8
//   float cTrnHeightPageUVFactor;      // Offset:   72 Size:     4 [unused]
//   float cTrnHeightPageUVOffset;      // Offset:   76 Size:     4 [unused]
//
// }
```

80 B. Structurally the island transform is two `float4`s (`cTrnIslandMatrix0/1`) plus a `float2`
size, not a `float4x4`. The same shader also binds `cbCamera`, `cbPerFrame`, `cbPerContext`,
`cbShadow` and `cbTerrainNode`; in its `cbCamera` block only `cCamPosition` (offset 0) and
`cMtxView` (offset 80) are live, the other 17 fields are tagged `[unused]`.

### Effect 5 — `vs` + `hs` + `ds` + `gs` + `ps`

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_d982ce534a604a1bd6cc942e8a73a2ea_c03456833bcf34747954cfda37056c68.fxo`

| # | shader | stage | bytecode | source hash |
|---|---|---|---:|---|
| 00 | `vsGridFlash` | vs | 2,708 B | `33f5b9c384c6f60a` |
| 01 | `psGridFlash` | ps | 7,640 B | `3d11391c333bdc62` |
| 02 | `vsGridHighlight` | vs | 2,600 B | `10bff2a12b800879` |
| 03 | `psGridHighlight` | ps | 8,376 B | `c583b2d0c257b05a` |
| 04 | `vsWireLine` | vs | 9,924 B | `e33b64f6a68a3245` |
| 05 | `gsWireLine` | gs | 10,588 B | `1641e89e16c4ac02` |
| 06 | `psWireLine` | ps | 13,944 B | `4f79a7d8969d6ce3` |
| 07 | `vsRoute` | vs | 9,900 B | `b6bd94840341dcc3` |
| 08 | `gsRoute` | gs | 10,924 B | `af788ec8d5311770` |
| 09 | `psRoute` | ps | 6,868 B | `5331da1024aa6420` |
| 10 | `vsTerrainLine` | vs | 7,040 B | `e41f364fd3ac7fda` |
| 11 | `hsTerrainLine` | hs | 840 B | `43862dd6362b30cc` |
| 12 | `dsTerrainLine` | ds | 7,204 B | `86e7feff59349146` |
| 13 | `gsTerrainLine` | gs | 4,020 B | `0544095bf5c4beda` |
| 14 | `psTerrainLine` | ps | 6,984 B | `9457ad216fb3169c` |
| 15 | `vsBuildGrid` | vs | 2,736 B | `771e79da757f0469` |
| 16 | `gsBuildGrid` | gs | 12,324 B | `ba72bed7f158edfd` |
| 17 | `psBuildGrid` | ps | 900 B | `bdfdf28461a21a79` |
| 18 | `gsBuildGrid` | gs | 10,800 B | `bd3fd47d0522ac9e` |
| 19 | `vsDecalOutline` | vs | 10,576 B | `542e3b3940236d71` |
| 20 | `gsDecalOutline` | gs | 9,576 B | `4f46a046d0712aef` |
| 21 | `psDecalOutline` | ps | 544 B | `1ff9204cec7dca4e` |

22/22 disassembled by `fxc` — 7× `vs_5_0`, 6× `gs_5_0`, 1× `hs_5_0`, 1× `ds_5_0`, 7× `ps_5_0`
(the per-target census at the end of this section is the total for all five dumps). All 22 source
hashes are distinct. The names are the build-mode overlay set — grid flash, grid highlight, wire
line, route, terrain line, build grid, decal outline — and this is the only one of the five dumps
that contains geometry *and* tessellation stages in the same file (`gsTerrainLine` alongside
`hsTerrainLine`/`dsTerrainLine`).

Quoted layout, the build-grid buffer read by `vsBuildGrid` (2,848 B):

```
// cbuffer cbMiscBuildGrids
// {
//
//   float4 cBuildGridInstanceData[128];// Offset:    0 Size:  2048
//   float4 cBuildGridStyles[48];       // Offset: 2048 Size:   768 [unused]
//   float4 cBuildGridBorderColor;      // Offset: 2816 Size:    16 [unused]
//   float cBuildGridBorderThickness;   // Offset: 2832 Size:     4 [unused]
//   float cBuildGridLineThickness;     // Offset: 2836 Size:     4 [unused]
//   uint2 cBuildGridTexOffset;         // Offset: 2840 Size:     8
//
// }
```

128 instances × 16 B of per-instance data, then 48 style slots × 16 B. The two build-grid shaders in
this effect split the buffer between them and the compiler's tags show it exactly: `vsBuildGrid` keeps
`cBuildGridInstanceData` and `cBuildGridTexOffset` live and tags the styles and border/line fields
`[unused]`, while `gsBuildGrid` tags `cBuildGridInstanceData` and `cBuildGridTexOffset` `[unused]`
and keeps `cBuildGridStyles`, `cBuildGridBorderColor`, `cBuildGridBorderThickness` and
`cBuildGridLineThickness` live.

### Per-target census of the 48 dumped shaders

| target | shaders |
|---|---:|
| `cs_5_0` | 1 |
| `ds_5_0` | 3 |
| `gs_5_0` | 8 |
| `hs_5_0` | 4 |
| `ps_5_0` | 18 |
| `vs_5_0` | 14 |

48 files, 48 headers `HLSL Shader Compiler 10.1`, 48 `DXBC` containers, 0 `DXIL`. `dxc` was
present in the SDK but never selected, because `Disassembler.IsDxil` only routes a blob to `dxc`
when the bytes contain `DXIL`.

## 5. The 1,728 effects with no shader nodes

3.04 % of the corpus decodes to an `EffectFile` with an empty `EffectFile/Shaders` container. One
was dumped to check that this is a real property of the file and not a reader failure:

```
ShaderAudit "<game>" --dump "data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0149259f6ac9ea4e31a6d42d97e98883_015af8df2b6b6d823c3f762cd93a96c4.fxo" "%TEMP%\shader-audit\dump\zero"
  0 shader(s), 0 B bytecode, 24 define(s)
  disassembled 0/0 with fxc/dxc
```

Its document tree contains `EffectFile/Shaders` and `EffectFile/Techniques` as containers with **no
children at all**, while `GlobalDefines`, `GlobalConstantBuffers` and `GlobalResourceConstants` are
fully populated — 24 defines, two global constant buffers, four global resource constants. So the
file is structurally complete (defines, global buffers, resource constants) but carries no shader
and no technique. The sampled file has `SHADER_QUALITY = 0` and `SHADER_LEAN = 1` in its define
table, which is consistent with a variant compiled out, but the file alone cannot prove that; the
1,728 count is from the catalogue, which does not record why each is empty.

## 6. What these numbers do and do not say

- **Every live effect decodes.** 56,832 of 56,832, with the failure counter at zero. There is no
  subset of the cache that the FileDB reader cannot open.
- **Shader node count is not shader program count.** Within the five dumps, 48 nodes carry 46
  distinct `SourceHash` values; effect 4 repeats two programs in two node pairs. The corpus-wide
  520,608 is a node count, and the distinct-program count is lower — the catalogue does not record
  hashes, so it is not measured here.
- **All bytecode inspected is DXBC / SM 5.0.** Verified on all 48 dumped blobs (container magic and
  `fxc` header agree), not assumed from the `DX_VERSION = 110` define. The other 520,560 nodes were
  not checked for DXIL, so this is a 48-blob sample, not a corpus-wide claim.
- **The stage sets are consistent with the defines.** All six dumps inspected (the five above plus
  the zero-shader one) carry `vs_max/ps_max/gs_max/hs_max/ds_max = *_5_0` even where the effect has
  no such shader node — e.g. effect 1 has no `vs` node yet still declares `vs_max = vs_5_0`. The
  define table describes the compiler's ceiling, not the effect's content, so the catalogue's
  `stages` column is the only per-effect statement of what is actually inside.
- **`fxc` is the authority for the layouts.** Every `// cbuffer` block quoted above is verbatim from
  the `.asm` the SDK compiler produced; no offset, size or `[unused]` tag was computed here.

## 7. Where the artefacts went

Nothing was written into this repository except this file.

| artefact | path |
|---|---|
| raw catalogue (7.9 MB) | `%TEMP%\shader-catalog.md` |
| extracted `.fxo` (5 files, 636,112 B) | `%TEMP%\shader-audit\fxo\` |
| dumps (`effect.txt`, `shaders\*.dxbc`, `shaders\*.asm`) | `%TEMP%\shader-audit\dump\case1..case5`, `dump\zero` |

Per case the dump holds `effect.txt` (source, counts, defines, shader list, full node tree), the
raw `.dxbc` per shader and the `fxc` `.asm` next to it, named `<index>_<shader name>`.
