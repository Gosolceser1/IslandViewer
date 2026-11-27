# Water FFT — the resource map a dispatch needs

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

Scope: Anno 1800, `data/shaders/fx/water_ocean.fx`. This document answers exactly one question — **for
each compute technique of the shipped ocean FFT, which named resource sits in which register/root
parameter, at what size and format, and in what order with which barrier** — so a dispatch can be written
without guessing. It adds no values of its own.

Status of every statement: **verified** when two independent read sources agree (shipped HLSL source and
the compiled artifact); **observed** when read from one source only; **inferred** where marked. Where an
existing document is contradicted, §7 says so.

## 0. What was read, and how (reproduction)

Nothing was built and no frame was rendered. The three primary sources:

1. **Shipped HLSL** — `reference/shaders/1800/data/shaders/fx/water_ocean.fx`,
   `reference/shaders/1800/data/shaders/include/constants_water.fxh`, `.../constants.fxh`,
   `.../functions_water.fxh` (the extracted copies; line numbers below are those files).
2. **The compiled artifact** — the DX12 variant of the effect:
   `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_4578c4338e4d8a81d2437cd62a159839_03d0bb85fb871514592db48a7259a601.fxo`.
   That is the file `FxoFamily.Find(["DIRECTX12="])` falls through to: the index
   `%TEMP%\IslandEditor\fxo-index-4578C4338E4D8A81D2437CD62A159839.tsv` lists 192 variants, of which
   **96 carry `DIRECTX12=`**, and this one is the first such index line (line 4).
   Read through the project's own parser (`FxoDocument.Read` → `Techniques[i].Parameters[j].Ranges`,
   `Passes[0].Bindings`, `LocalDefines`) and through `DxbcShader.ReadBindings` (the DXBC `RDEF` chunk of
   each compiled entry point).
3. **Consistency sweep over the whole family**: all 96 DX12 variants were parsed and compared. Every
   technique's root layout and every compute shader's register set below is **identical in all 96**
   variants — one distinct signature each, except `WaterFFT_TriList`/`WaterFFT_TriStrip` (§2.7).

The FFT targets' engine-side creation (format id, byte size) was **not** re-read from the exe here; those
sentences quote `ENGINE-WATER-IMPL.md` / `ENGINE-WATER.md` and are marked **doc**.

Reproduction (read-only; loads the already-built `IslandEditor.Formats.dll`, opens no device):

```powershell
# extract the family (prebuilt tool, no build): FxoRaw <gameFolder> <hash2> <outDir>
$h = (Get-FileHash -Algorithm MD5 "reference\shaders\1800\data\shaders\fx\water_ocean.fx").Hash
& FxoRaw.exe "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" $h.ToLowerInvariant() $env:TEMP\water-fxo
# then FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, name) and DxbcShader.ReadBindings(shader.ByteCode)
```

## 1. How to read the numbers (§1.1 is a correction you need before trusting any printout)

### 1.1 The `fft <technique>` line in the log prints range *types* as "table"/"root"

`Dx12Viewer.ShippedOceanFft.cs:112` formats each range as

```
{(range.Type == 0 ? "table" : "root")} t{BaseRegister}s{Space} x{Count}
```

`range.Type` is `D3D12_DESCRIPTOR_RANGE_TYPE` (**0 = SRV, 1 = UAV, 2 = CBV, 3 = SAMPLER**), not
`D3D12_ROOT_PARAMETER_TYPE`. So in the log
`InitWaveHeightMap 4 params (root t0s1 x8 | table t0s1 x28 | root t0s1 x1 | root t0s0 x1 | root t1s0 x1)`
the words are wrong but the numbers are right: it is a **table** whose ranges are *CBV b0×8, SRV t0×28,
UAV u0×1 in space 1*, then **root UAV (u0)**, **table CBV b0×1 space 0**, **table UAV u1×1 space 0**.
Also note the print flattens parameters, so the parameter grouping must come from
`FxoRootParameter.RangeCount` (§2), and `tN sM xC` is printed for every range type, including CBV/UAV.

`ShippedPipelines.RootSignature` (`ShippedPipelines.cs:121-138`) already translates these correctly
(`0` → `RootDescriptorTable1`, `1` → `RootConstants`, else `RootDescriptor1` with `Register` defaulting
to 0), so the created root signature is right; only the log text misleads.

### 1.2 Registers come from two different places, and only one of them is in the `.fxo`

- **Descriptor tables** carry the register in the `.fxo` range (`BaseRegister`/`Space`/`Count`) *and*
  redundantly per resource in the pass node (`ConstantsSRV`/`ConstantsUAV`/`ConstantBuffers` items, each
  with a 2-byte `ShaderRegister`). Both agree; the tables below quote both.
- **Root descriptors** (CBV/SRV/UAV) carry **no register field at all** in the `.fxo` (the parameter has
  the single attribute `Type`). The register is the shader's own `register()`, recoverable only from the
  compiled blob — that is what the `RDEF` column below is (and why it matters: it is the only proof that
  `InitWaveHeightMap`'s root UAV is `u0` = `cDstData` and not `cDstOmega`).
- **Space 1 is the engine's global descriptor table** (`constants.fxh:340`: "GLOBAL_DESCRIPTOR_TABLE_RVS
  needs to be adjusted when adding/removing any register(t…) from global_table resources"). Only
  `InitWaveHeightMap` and the two graphics techniques declare it.

**The HLSL explains the table/root split by itself**, which is the second independent confirmation of every
"root" row below: resources the source marks `root_descriptor12` (→ `root_descriptor` under `DIRECTX12`,
`defines.fxh:102-107`) become root descriptors, plain `shared` resources become descriptor-table entries.
In `constants_water.fxh`:

- `cSrcData` / `cDstData` (`:88-89`) and `cbOceanFFTPerCall` / `cbFFTPerCall` (`:44`, `:53`) are
  `root_descriptor12` → root descriptors (and indeed these are exactly the root parameters in §2);
- `cSrcOmega` / `cDstOmega` / `cDstDataTex` (`:86-87`, `:90`) and `cbOceanFFT` / `cbHeightMapInit` /
  `cbWater` are plain `shared` → table entries (again exactly as in §2).

### 1.3 Compile defines (authority for `numthreads`, grid size and offsets)

`.fxo` `LocalDefines` of the variant above (identical in all 96 DX12 variants):

```
CS_BLOCK_SIZE_X=16  CS_BLOCK_SIZE_Y=16  COHERENCY_GRANULARITY=128
FFT_MAP_SIZE=512.000000  FFT_MAP_SIZE_DIV=256.000000
ACTUAL_DIM=512  IN_WIDTH=516  OUT_WIDTH=512  OUT_HEIGHT=512
ADDRESS_OFFSET_DX=262144  ADDRESS_OFFSET_DY=524288
FFT_WRAPUP_THREAD_GROUPS=32  FFT_GRADIENTS_THREAD_GROUPS=16
PATCH_BLEND_BEGIN=35.000000  PATCH_BLEND_END=320.000000
```

Every one of these is also a symbolic define in the HLSL that *consumes* it (§3), so the pair
`define = value` is verified in both directions.

## 2. Per-technique root parameters → the named resource

Notation: `pN` = root parameter index in `FxoRootParameter` order (what the code must set);
`RangeType` = `D3D12_DESCRIPTOR_RANGE_TYPE`; `Vis` = `Visibility` (0 = all, 1 = vertex, 5 = pixel);
`RDEF` = the register the compiled entry point declares (authority for register, §1.2).

### 2.1 `InitWaveHeightMap` — `csInitWaveHeightMap` (water_ocean.fx:1032-1078, technique :1361-1367)

| p | root param kind | ranges | register the shader uses | name (HLSL) |
|---|---|---|---|---|
| 0 | DescriptorTable, Vis 0 | CBV b0 ×8 space **1**; SRV t0 ×28 space **1**; UAV u0 ×1 space **1** | `cbPerFrame` b0 space1 | global table — the **only** slot this shader reads is `cbPerFrame` (`cWindDirection`, used at `water_ocean.fx:1039`; decl `constants.fxh:78`, `cWindDirection` `constants.fxh:109`, RDEF offset 248 B) |
| 1 | **Root UAV** (Type 4) | — | u0 | `cDstData` — `RWStructuredBuffer<uint>`, `constants_water.fxh:89` |
| 2 | DescriptorTable, Vis 0 | CBV b0 ×1 space 0 | `cbHeightMapInit` b0 | `cbHeightMapInit`, `constants_water.fxh:62-70` |
| 3 | DescriptorTable, Vis 0 | **UAV b1 ×1** space 0 | u1 | `cDstOmega` — `RWStructuredBuffer<float>`, `constants_water.fxh:87` |

* Verified four ways: `.fxo` ranges, `.fxo` binding names + `ShaderRegister` (0 and 1), RDEF (u0/u1), and
  the HLSL declarations. `.fxo` count 4 parameters / 5 ranges (p0 holds three ranges) — exactly the
  4-param line the viewer prints.

### 2.2 `UpdateWaveSpectrumCS` — `csUpdateWaveSpectrum` (water_ocean.fx:1083-1125, technique :1369-1375)

| p | kind | ranges | register | name |
|---|---|---|---|---|
| 0 | **Root SRV** (Type 3) | — | t0 | `cSrcData` — `StructuredBuffer<uint>`, `constants_water.fxh:88` |
| 1 | **Root UAV** (Type 4) | — | u0 | `cDstData` — `RWStructuredBuffer<uint>`, `:89` |
| 2 | DescriptorTable | CBV b0 ×1 space 0 | `cbOceanFFT` b0 | `cbOceanFFT`, `:28-42` |
| 3 | DescriptorTable | **SRV t1 ×1** space 0 | t1 | `cSrcOmega` — `StructuredBuffer<float>`, `:86` |

### 2.3 `FftCS1` / `FftCS2` — `csRadix008A_1` / `csRadix008A_2` (:1129-1161 / :1165-1192, techniques :1377-1391)

Both techniques have **three root descriptors and no tables**: `p0` root CBV, `p1` root SRV, `p2` root UAV.

| p | kind | register (RDEF) | name |
|---|---|---|---|
| 0 | Root CBV | b0 | `cbFFTPerCall`, `constants_water.fxh:53-60` (32 B: `cThreadCount@0`, `cOStride@4`, `cIStride@8`, `cPStride@12`, `cPhaseBase@16`) |
| 1 | Root SRV | t0 | `cSrcData` (`:88`) |
| 2 | Root UAV | u0 | `cDstData` (`:89`) |

Same for both shaders — the only difference is the *per-stage constants*, not the bindings (RDEF sets are
identical; `.fxo` layouts identical).

### 2.4 `OceanFFTWrapUp` — `csOceanFFTWrapUp` (:1196-1212, technique :1393-1399)

| p | kind | ranges | register | name |
|---|---|---|---|---|
| 0 | **Root SRV** (Type 3) | — | t0 | `cSrcData` (`:88`) |
| 1 | DescriptorTable | CBV b0 ×1 space 0 | `cbOceanFFT` b0 | `cbOceanFFT` (`:28-42`) |
| 2 | DescriptorTable | UAV u0 ×1 space 0 | u0 | `cDstDataTex` — `RWTexture2D<float4>`, `:90` |

### 2.5 `OceanGradients` — `csOceanGradients` (:852-892, technique :1303-1309)

| p | kind | ranges | register | name |
|---|---|---|---|---|
| 0 | DescriptorTable | CBV b0 ×1 space 0 | `cbOceanFFT` b0 | `cbOceanFFT` |
| 1 | DescriptorTable | SRV t0 ×**2** space 0 | t0, t1 | `cSmallWaveDisplacementMapXZ` (`constants.fxh:294`, `Texture3D`, sampled `water_ocean.fx:870-877`), `cSmallWaveDisplacementMapY` (`constants.fxh:295`) |
| 2 | DescriptorTable | UAV u0 ×1 space 0 | u0 | `cDstDataTex` (`:90`, written :891) |

### 2.6 `OceanGradients2` — `csOceanGradients2` (:896-932, technique :1311-1317)

| p | kind | ranges | register | name |
|---|---|---|---|---|
| 0 | DescriptorTable | CBV b0 ×1 space 0 | `cbOceanFFT` b0 | `cbOceanFFT` |
| 1 | DescriptorTable | SRV t0 ×1 space 0 | t0 | `cLargeWaveDisplacementMap` (`constants.fxh:296`, sampled :914-917) |
| 2 | DescriptorTable | UAV u0 ×1 space 0 | u0 | `cDstDataTex` (`:90`, written :931) |

### 2.7 `WaterFFT_TriList` (the surface) — `vsWaterFFT`/`psWaterFFT` (:1275-1301)

`WaterFFT_TriList` and `WaterFFT_TriStrip` have the **same root layout**; they differ only in `Topology`
(`TriList` vs `TriStrip`, `.fxo` technique field) and in the state block: `TriStrip` uses `sbWaterFFT`
(:1217-1240, culled), `TriList` uses `sbWaterFFTNoCull` with `CullMode = NONE` (:1242-1265).

| p | kind / Vis | ranges | what it covers |
|---|---|---|---|
| 0 | table, 0 | CBV b0×8 s1, SRV t0×28 s1, UAV u0×1 s1 | global table (`cbPerFrame` b0 s1, `cbCamera` b1 s1, `cbScattering` b2 s1, `cbShadow` b3 s1; `cTerrainHeightTex` t11 s1, `cShadowMap` t0 s1, `cNoiseTex2` t7 s1 …) |
| 1 | root CBV, 0 | — | `cbOceanFFTPerCall` (**vs b0 and ps b0**), `constants_water.fxh:44-51` |
| 2 | root CBV, 5 (pixel) | `Register`=1 | `cbPerContext` (ps b1), `constants.fxh:241` |
| 3 | table, 5 | CBV b2 ×2 s0 | `cbOceanFFT` (ps b2), `cbWater` (ps b3) |
| 4 | table, 5 | SRV t0 ×13 s0 (**15** in the physical-waves variants) | the pixel SRV block, in this variant: `cCloudBoxDense` t0, `cCloudBoxSparse` t1, `cColorBufferCopy` t2, `cDepthBufferCopy` t3, `cLargeWaveGradientMap` t4, `cNoiseTex3D` t5, `cPerlinNoiseTex` t6, `cReflectionColorMap` t7, `cReflectionDepthMap` t8, `cSkyBoxNight` t9, `cSkyRenderTarget` t10, `cSmallWaveGradientMap` t11, `cWaterFoamMap` t12. With `PHYSICAL_WAVES_ENABLED` the two `cPhysicalWavesMap0/1` enter at t7/t8, everything declared after them shifts by 2 (`cReflectionColorMap` t9 … `cSmallWaveGradientMap` t13, `cWaterFoamMap` t14) |
| 5 | table, 1 (vertex) | CBV b1 ×2 s0 | `cbOceanFFT` (vs b1), `cbWater` (vs b2) |
| 6 | table, 1 | SRV t0 ×8 s0 (**10** with physical waves) | `cLargeWaveDisplacementMap` t0, `cPerlinNoiseTex` t1, `cPropBlurredVisibilityTex` t2 (t4 when physical waves are on), `cSmallWaveDisplacementMapXZ` t3, `…Y` t4, `cUnderwaterHeightMap` t5, `cWaterFlowMap` t6, `cWaterInfoMap` t7 |

**These two techniques are the only variant-dependent layouts** among the seven: the sweep over 96 DX12
variants found 2 distinct `WaterFFT_TriList` root layouts and 6 distinct `psWaterFFT` register sets
(`SHADER_QUALITY` → `RAIN_RIPPLES_ENABLED`, `PHYSICAL_WAVES_ENABLED`). Consequence: **the pixel/vertex
SRV register numbers must be taken from the selected variant's RDEF, not typed in.** The five compute
techniques and `OceanGradients(2)` are variant-invariant.

### 2.8 Where HLSL and `.fxo` disagree (or look like they do)

1. **`cbOceanFFT` has no `register()` in the source** (`constants_water.fxh:28`: `shared cbuffer
   cbOceanFFT`) — its register is *per technique*: **b0** in every compute technique, **b2** in both
   graphics stages of `WaterFFT_*` (`.fxo` `ShaderRegister` 2 + RDEF). Same name, different register. A
   binding table keyed by name alone is therefore wrong.
2. **`cbPerContext`** is declared `shared_context root_descriptor12 cbuffer cbPerContext` with **no**
   register (`constants.fxh:241`) and lands on **b1, pixel only** (RDEF).
3. **The graphics pass node lists 6 constant buffers for 4 pixel + 3 vertex slots** because
   `cbOceanFFTPerCall` is shared by both stages at b0 and the vertex stage's `cbWater` (b3) is declared
   but covered by no range (root param 5 is b1×2). The *root signature* is authoritative: bind b0, b1,
   b2, b3 for the pixel stage and b0, b1, b2 for the vertex stage.
4. **`.fxo` binding items carry no stage**, so "which of the two `cPerlinNoiseTex` entries is the pixel
   one" is answerable only from `ResourceStates` (0x40 = non-pixel/vertex, 0x80 = pixel, 0xC0 = both) or
   from the RDEF. This document used the RDEF.

## 3. The targets the chain needs (producer → consumer)

Sizes are **not** choices: `FFT_MAP_SIZE = 512` (§1.3) and the engine's dispatch counts fill exactly
512×512 = 262,144 elements. Element counts for the buffers are the **minimum implied by the shader's own
index arithmetic** — they are *not* all 512², which is the trap this section exists to prevent.

| # | target | HLSL type (source) | D3D12 form | size / stride | written by (slot) | read by (slot) |
|---|---|---|---|---|---|---|
| T1 | H(0) height field | `RWStructuredBuffer<uint>` → `StructuredBuffer<uint>` (`constants_water.fxh:89` / `:88`); each element = 2 × f16 via `PackFloat16_2`/`UnpackFloat16_2` (:845-848 / :837-840) | structured buffer, `StructureByteStride = 4`, no DXGI format | **≥ 264,705 elements = 1,058,820 B** (see 3.1) | `InitWaveHeightMap` p1 (`cDstData` u0) | `UpdateWaveSpectrumCS` p0 (`cSrcData` t0) |
| T2 | Ω (dispersion) | `RWStructuredBuffer<float>` / `StructuredBuffer<float>` (`:87` / `:86`) | structured buffer, stride 4 | **≥ 264,188 elements = 1,056,752 B** (writes at `index` 0…264,187, :1055) | `InitWaveHeightMap` p3 (`cDstOmega` u1) | `UpdateWaveSpectrumCS` p3 (`cSrcOmega` t1) |
| T3 | FFT scratch (`Fft512Temp`) | `RWStructuredBuffer<uint>` / `StructuredBuffer<uint>` | structured buffer, stride 4 | **≥ 786,432 elements = 3,145,728 B** = 3 blocks of 512² uints: H(t) at **0**, Dx at **262144**, Dy at **524288** (`ADDRESS_OFFSET_DX/DY`, :1122-1123, read :1206-1208) | `UpdateWaveSpectrumCS` p1 (u0) writes all three blocks; the radix passes p2 write **only block 0** | radix passes p1 (`cSrcData`); `OceanFFTWrapUp` p0 (`cSrcData`) reads block 0 + both offsets |
| T4 | large-wave displacement | `RWTexture2D<float4>` (`:90`, write :1211) → `Texture2D` `cLargeWaveDisplacementMap` (`constants.fxh:296`) | **`DXGI_FORMAT_R16G16B16A16_FLOAT` (10)**, 512×512, 1 mip | 512 × 512 × 8 B | `OceanFFTWrapUp` p2 (u0) | `OceanGradients2` p1 (t0); `vsWaterFFT` p6 (`cLargeWaveDisplacementMap` t0, `functions_water.fxh:76`) |
| T5 | large-wave gradients | `RWTexture2D<float4>` → `cLargeWaveGradientMap` (`constants.fxh:298`) | `R16G16B16A16_FLOAT`, 512×512, 1 mip | 512 × 512 × 8 B | `OceanGradients2` p2 (u0) | `psWaterFFT` pixel block **t4** (t4 in every variant: it sits before the physical-wave insertion point), `water_ocean.fx:249`, detail normals `:299` |
| T6 | small-wave gradients | `RWTexture2D<float4>` → `cSmallWaveGradientMap` (`constants.fxh:297`) | `R16G16B16A16_FLOAT`, 512×512, 1 mip | 512 × 512 × 8 B | `OceanGradients` p2 (u0) | `psWaterFFT` pixel block **t11** (**t13** with `PHYSICAL_WAVES_ENABLED`) `:248`, detail `:298`; caustics sample it at LOD 1 in a 3×3 loop (`functions_water.fxh:145`; the large-wave variant at `:146` is commented out) |
| T7 | `cWaveHeightsFFT` (Blur chain) | `Texture2D` (`:81`), technique `RenderTarget = R16F` (`:1321`) | `R16_FLOAT`, size from the render pass (not declared) | — | `OceanWaveHeightsBlur_1/2` (render) | `OceanWaveHeightsBlur_2`; **no consumer recovered** (`ENGINE-WATER-IMPL.md:629-634`) |

Format evidence for T4-T6: engine `EFormat 0x1b` = `R16G16B16A16_FLOAT`
(`ENGINE-WATER.md:200`), and the descriptors for `FFT_GradientsTex0/1` + `FFT_LargeWaveDisplacement%d`
are created with format dword `0x1b` and size dword `0x200` = 512 (`ENGINE-WATER-IMPL.md:106-111`) —
**doc**, not re-read here. The shader constrains it independently: `RWTexture2D<float4>` writes and the
consumer reads `.xy` gradient, `.a` fold² (`:891`, `:931`, `:249`) — an untyped UAV with a 4-component
float write.

T7 is **not** in the chain this document maps (its consumer is unrecovered); it is listed so nobody binds
the gradient maps to it by name similarity.

### 3.1 The two sizes that are larger than 512² (this is the part a hand-written dispatch gets wrong)

`csInitWaveHeightMap` writes with a **row pitch of `ACTUAL_DIM + 4 = 516`**, transposed:

```
uint index = DTid.x * (heightMapDim + 4) + DTid.y;      // water_ocean.fx:1055, heightMapDim = ACTUAL_DIM = 512 (:1046)
K.y = (-heightMapDim / 2.0 + DTid.x) * (2*PI/patchLength);   // :1050  (x feeds K.y)
K.x = (-heightMapDim / 2.0 + DTid.y) * (2*PI/patchLength);   // :1051  (y feeds K.x)
```

`csUpdateWaveSpectrum` reads with the same pitch, **row-major in the other axis**, and reads the H(−k)
mirror from the padding row/column:

```
int in_index  = DTid.y * IN_WIDTH + DTid.x;                              // :1086
int in_mindex = (ACTUAL_DIM - DTid.y) * IN_WIDTH + (ACTUAL_DIM - DTid.x); // :1087
```

- max `in_index` = 511·516 + 511 = **264,187** → T2 needs 264,188 floats.
- max `in_mindex` at `DTid = (0,0)` = 512·516 + 512 = **264,704** → T1 needs **264,705** elements. A
  1 MB (512² = 262,144 element) allocation is **2,561 elements (10,244 B) short** and reads past the end.
- indices 262,144…264,704 are the **padding row/column that `InitWaveHeightMap` never writes** (its
  maximum is 264,187). The pass still reads them, so those elements must be **zero**, and since every
  frame overwrites only the written part, a one-time clear is enough **but the buffer must be cleared
  before the first dispatch** or `H(−k)` on the k = 0 axis is whatever the allocation contained.
  (verified by index arithmetic on both shaders; the engine's own allocation is not recorded — see §6)

**Do not "normalise" the transpose**: the two passes agree only because init's dot-x is the spectrum's
dot-y. Either formula alone looks like a bug and is not.

### 3.2 Ping-pong parity (T3) — corrected 2026-11-12: every stage transforms all three planes

`cThreadCount` is **98,304**, not 32,768: the exe computes it from the buffer's block count
(`FUN_141d14ae0` `0x141d14c1a`: `MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3` = `size << 18 >> 3`) and
the caller writes `size = 3` at `0x141d158e7`, i.e. 786,432 elements / 8. The address arithmetic of
every stage then repeats per plane: stage 1's `iaddr` covers 0…262,143 for threads 0…32,767,
262,144…524,287 for 32,768…65,535 and 524,288…786,431 for the rest, and the write stride `cOStride`
0x8000 does the same, so each of H(t), Dx and Dy is transformed independently (§8).

Therefore:

- the six stages must ping-pong between **two** buffers (the engine's `OceanSim_Ht(SB)` and
  `OceanSim_Dxy(SB)`, 0x300000 B each — §8), because a stage's write offsets are not its read
  offsets;
- an **even** number of stages is required. `8⁶ = 262,144` (six radix-8) is even, so it works;
- **both** choppy planes are transformed too, so `OceanFFTWrapUp` reads the *transformed* Dx and Dy
  (a spatial field), not raw spectra. The earlier claim that the radix passes "only write block 0"
  was an artifact of assuming 32,768 threads.

## 4. Dispatch order, threads and barriers

### 4.1 Order

```
1  InitWaveHeightMap     32×32×1 groups  → T1 (u0), T2 (u1)
2  UpdateWaveSpectrumCS  32×32×1 groups  → T3 (u0)     reads T1 (t0), T2 (t1)
3  radix stage 1 … 6     (per §4.3)      → T3 block 0, ping-pong A/B
4  OceanFFTWrapUp        16×16×1 groups  → T4 (u0)     reads T3 (t0): block 0 + Dx + Dy
5  OceanGradients2       32×32×1 groups  → T5 (u0)     reads T4 (t0)
6  OceanGradients        32×32×1 groups  → T6 (u0)     reads the shipped 3D volumes (t0,t1) — independent of 1-5
7  WaterFFT_TriList      draw            reads T4 (vertex), T5 + T6 (pixel)
```

Group counts for steps 1, 2, 4, 5, 6 are recorded in `ENGINE-WATER-IMPL.md:371-379` (**doc**, exe-side:
`dump:3026` init 0x20×0x20, `dump:3053` spectrum 0x20×0x20, `dump:2906` wrap-up 0x10×0x10, `dump:3116`
gradients 0x20×0x20). They follow from `numthreads` × `FFT_MAP_SIZE` alone: steps 1/2/5/6 use 32 groups ×
16 threads = 512, step 4 uses 16 groups × 32 threads = 512. Steps 5 and 6 have no order relative to each
other, but 5 must follow step 4 (it reads T4) while 6 may run as soon as its two shipped 3D volumes are
resident.

### 4.2 `numthreads` (from the HLSL, values from §1.3)

| shader | thread group | source |
|---|---|---|
| `csInitWaveHeightMap` | **(16, 16, 1)** = `CS_BLOCK_SIZE_X/Y` | `water_ocean.fx:1032` |
| `csUpdateWaveSpectrum` | **(16, 16, 1)** = `CS_BLOCK_SIZE_X/Y` | `:1083` |
| `csRadix008A_1` / `_2` | **(128, 1, 1)** = `COHERENCY_GRANULARITY` | `:1129` / `:1165` |
| `csOceanFFTWrapUp` | **(32, 32, 1)** = `FFT_WRAPUP_THREAD_GROUPS`² | `:1196` |
| `csOceanGradients(2)` | **(16, 16, 1)** = `FFT_GRADIENTS_THREAD_GROUPS`² | `:852` / `:896` |

### 4.3 The six radix stages: 98,304 threads each, 768 groups

Both radix shaders guard on a thread count (`if (thread_id.x >= cThreadCount) return;` `:1132`, `:1168`)
and each thread transforms **8** complex values. The guarded count is the scratch's element count / 8 =
**786,432 / 8 = 98,304 threads = 768 groups of 128**, which is what the exe stores in every record (§8).
Checked against the shader's own address formulas with `tid = 98,303` (the largest guarded thread):
stage 1 reads and writes 786,431, the last element of the third plane, and every one of the 786,432
elements is read once and written once (§8 and
`tests/IslandEditor.Tests/WaterFftRadixTests.EveryStageCoversTheWholeScratchExactlyOnce`).

| stage | shader | `cOStride` | `cIStride` | `cPStride` | max read | max write | covered |
|---|---|---|---|---|---|---|---|
| 1 | `csRadix008A_1` | 32768 | 32768 | 512 | 786,431 | 786,431 | ✔ |
| 2 | `_1` | 32768 | 4096 | 512 | 786,431 | 786,431 | ✔ |
| 3 | `_1` | 32768 | 512 | 512 | 786,431 | 786,431 | ✔ |
| 4 | `_1` | 64 | 64 | 1 | 786,431 | 786,431 | ✔ |
| 5 | `_1` | 64 | 8 | 1 | 786,431 | 786,431 | ✔ |
| 6 | `_1` | 64 | 1 | 1 | 786,431 | 786,431 | ✔ |

All six stages twiddle: `csRadix008A_2` applies no `TWIDDLE_8` (`:1165-1192`) and is only equivalent
where `cIStride − cPStride == 0`, which stage 6 alone satisfies (1 − 1); stages 4 and 5 carry real
phases (−π/4/64, −π/4/8) and are only a transform with the twiddle. The CPU reproduction in
`tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT` confirms it: all six with the
twiddling shader map a single input plane wave to one bin of height N, and using `_2` for stages 4-6
leaves ten bins above 5% of the peak.

Recorded `cPhaseBase` (float bit patterns, §8) and their decode:

`0xb7c90fdb = −π/4/32768`, `0xb9490fdb = −π/4/4096`, `0xbac90fdb = −π/4/512`,
`0xbc490fdb = −π/4/64`, `0xbdc90fdb = −π/4/8`, `0xbf490fdb = −π/4`.

They equal `−π/4 / cIStride` (the **fetch** stride, the field the twiddle index `p` is masked with), not
`−π/4 / cOStride`; the two agree only for stage 1, where both are 32768. The identity is forced
arithmetically: for stage 1, `p = tid & (cIStride − cPStride) = tid & 0x7e00 = 512·(tid>>9)`, so
`−π/4/32768 · p = −π/4 · r/64` with `r = tid>>9`, exactly the twiddle a 64-row butterfly needs. The same
identity holds for stage 4 (`p = tid & 0x3f`, `−π/4/64 · p = −π/4·(col mod 64)/64`).

### 4.4 Barriers

States are the ones the shipped artifact declares per binding: `ConstantsUAV` items carry
`ResourceStates = 0x08` (`UNORDERED_ACCESS`), non-pixel SRVs `0x40`, pixel SRVs `0x80`, both `0xC0`. Use
**transition barriers** (one per resource per role change) — a `UAVBarrier` alone does not change state
and is therefore not sufficient. Every consecutive pair of passes in §4.1 needs exactly this:

| after | resource | from → to | why |
|---|---|---|---|
| 1 | T1 | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | read as `cSrcData` (t0) in 2 |
| 1 | T2 | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | read as `cSrcOmega` (t1) in 2 |
| 2 | T3 (dst buffer) | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | that buffer is stage 1's source (§3.2), so this transition is what lets stage 1 read it |
| each radix stage | old dst → new src | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | stage *n+1* reads what stage *n* wrote |
| each radix stage | new dst | `NON_PIXEL_SHADER_RESOURCE` → `UNORDERED_ACCESS` | the buffer that was staged *n−1*'s source is now written |
| 6 | T3 (final, block 0 + Dx/Dy) | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | read by 4 |
| 4 | T4 | `UNORDERED_ACCESS` → `NON_PIXEL_SHADER_RESOURCE` | read by 5 (t0) and by `vsWaterFFT` |
| 5 | T5 | `UNORDERED_ACCESS` → `PIXEL_SHADER_RESOURCE` | read by `psWaterFFT` (0x80) |
| 6 | T6 | `UNORDERED_ACCESS` → `PIXEL_SHADER_RESOURCE` | read by `psWaterFFT` (0x80) |

T4 needs no pixel-stage transition: the shipped pixel shader never declares
`cLargeWaveDisplacementMap` (checked in all 6 `psWaterFFT` variants) — only `vsWaterFFT` reads it, at
`0x40`. If the viewer's own water pixel shader ever samples it, that is a viewer binding and needs
`PIXEL_SHADER_RESOURCE` for the draw, chosen for the whole frame phase, not a second state mid-frame.

No `UAVBarrier` is needed in this chain beyond those transitions, because no resource is written by two
consecutive dispatches while staying a UAV (the radix ping-pong always changes role). If the viewer
starts and ends every frame with the buffers in `COMMON`, the first transition per frame is
`COMMON → UNORDERED_ACCESS`.

## 5. Where each constant buffer lives (register, space) — no values repeated

`cbOceanFFT` values are built by `Environment/OceanFftConstants.cs` and are not repeated here. What the
dispatch must know is **which register and which byte layout each pass expects**, taken from the RDEF
(authoritative; `cWaterInfoDebugMode` is at +68 and **not** in the `OceanFftConstants` record — 0 unless
`ENABLE_TOOL_DEBUG_SHADERS`, `constants_water.fxh:41`).

| pass | constant buffer | register | space | size | layout (RDEF offsets) |
|---|---|---|---|---|---|
| `InitWaveHeightMap` | `cbHeightMapInit` | b0 | 0 | **32 B** | `cOceanPatchLength@0, cWaveAmplitude@4, cWaveWindSpeed@8, cWaveWindDamping@12, cWaveMinSize@16, cWaveSeed@20` (`constants_water.fxh:62-70`) |
| `InitWaveHeightMap` | `cbPerFrame` | b0 | **1** | 752 B | `cWindDirection@248` only (`constants.fxh:78,109`) |
| `UpdateWaveSpectrumCS` | `cbOceanFFT` | b0 | 0 | **80 B** | `cPerlinAmplitude@0, cTexelLengthX2@12, cPerlinOctave@16, cUVScale@28, cPerlinGradient@32, cPerlinSize@44, cUVOffset@48, cWaveTime@52, cChoppyScale@56, cGridLen@60, cDisplacementScale@64, cWaterInfoDebugMode@68` (`constants_water.fxh:28-42`) |
| `FftCS1`, `FftCS2` | `cbFFTPerCall` | b0 | 0 | **32 B** | `cThreadCount@0, cOStride@4, cIStride@8, cPStride@12, cPhaseBase@16` (`constants_water.fxh:53-60`) |
| `OceanFFTWrapUp` | `cbOceanFFT` | b0 | 0 | 80 B | as above (`cChoppyScale@56` is the one it reads, `:1206-1208`) |
| `OceanGradients`, `OceanGradients2` | `cbOceanFFT` | b0 | 0 | 80 B | as above (`cWaveTime@52` `:870-877`, `cGridLen@60` `:883-884`) |
| `WaterFFT_TriList` (pixel) | `cbOceanFFTPerCall` / `cbPerContext` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 / b3 | 0 | 160 / 32 / 80 / 64 B | PerCall: `cMtxOceanLocal@0, cMtxOceanWorld@64, cUVBase@128, cPerlinMovement@136, cLocalEye@144` (`constants_water.fxh:44-51`); PerContext: `cViewport@0, cRenderPassHints@16` (`constants.fxh:241`) |
| `WaterFFT_TriList` (vertex) | `cbOceanFFTPerCall` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 | 0 | 160 / 80 / 64 B | same layouts; `cbWater` (`constants_water.fxh:16-24`) is declared but covered by no root range in the vertex stage (§2.8.3) |

`cbOceanFFT` is **80 B (72 B of fields)** — the `0x48` figure in older notes is the field bytes, not the
block; see §7.4 for the same distinction on `cbOceanFFTPerCall`.

## 6. Still unknown (each one blocks a *correct* dispatch, not a compiling one)

1. **Engine allocation sizes for T1/T2/T3.** The minima in §3 are proven (index arithmetic), and §8 now
   records the sizes the exe's constructor passes to its buffer create: H(0) `0x102810` B and Ω
   `0x102810` B (264,708 elements each, the minimum rounded up to 16 bytes) and the two scratch buffers
   `0x300000` B each. Which allocator/heap they land in, and whether H(0) is zeroed first (item 2), is
   still not read.
2. **Whether the engine zeroes T1** before `InitWaveHeightMap` (§3.1: the spectrum pass reads the padding
   row/column that init never writes). Not established; a clear is required either way for a defined
   result.
3. **The radix ping-pong buffer identities** (§3.2): the engine has `OceanSim_H0(SB)`, `OceanSim_Omega(SB)`,
   `OceanSim_Ht(SB)` and `OceanSim_Dxy(SB)`, and the six stages must alternate two 3-plane buffers — but
   which of Ht/Dxy is stage 1's source is set by the dispatch site, which is not located (the record
   order makes either assignment an equivalent transform, so the viewer starts in Ht = its scratch A).
4. **`cPStride` per stage — RESOLVED (§8).** `cPStride` is the record's third field: 0x200, 0x200, 0x200,
   0x1, 0x1, 0x1. `csRadix008A_1:1146` computes `p = thread_id.x & (cIStride − cPStride)`, which yields
   the twiddle index `r` (stage 1) / `r mod 8` (stage 2) / `col mod 64` (stage 4) exactly.
5. **The dispatch group counts — RESOLVED to 768 and the `0x40` explained (§8).** `0x40` in the rows 4-6
   of that table is `cOStride` (the store stride of the row-pass group), not a thread count: the record is
   `{cOStride, cIStride, cPStride, cPhaseBase, cThreadCount}` and the thread count is 98,304 in every
   record. The engine's own `Dispatch(...)` call site is still not located, so 768 groups (98,304 / 128,
   the guard exactly) is derived from the record and the shader's guard, not read from a call.
6. **`cLargeWaveDisplacementMap` vs `cFFTLargeWavesStaging`.** The wrap-up writes `cDstDataTex`; the
   surface's vertex stage reads `cLargeWaveDisplacementMap`; `OceanWaveHeightsDownsample` reads
   `cFFTLargeWavesStaging` (`:966`). Nothing in the shipped source says whether these are the same object
   or the displacement texture plus a copy. The three `FFT_LargeWaveDisplacement%d` instances
   (`ENGINE-WATER-IMPL.md:110-111`) suggest per-cascade objects, so the aliasing is set by the engine.
7. **Mip count of T4-T6.** No record; the consumers sample with `SampleBias`
   (`water_ocean.fx:248-249`) and with explicit LOD 1 (`functions_water.fxh:145`). 1 mip is legal (those
   requests clamp); anything else must come from the engine's descriptor.
8. **The engine's `EFormat 0x1b`** is quoted from `ENGINE-WATER.md:200`; the descriptor create in
   `FUN_141d157b0` was not re-read for this document.
9. **`cbPerFrame` for the compute pass.** `csInitWaveHeightMap` reads `cWindDirection` from space 1; the
   global table's other 36 descriptors (28 SRV, 1 UAV, 7 CBV) are addressable but unread (RDEF). Whether
   the engine also binds `cbCamera`/`cbScattering` for this pass is not observable from the shader.
10. **The `OceanWaveHeights*` render chain's consumer** (T7) — unchanged from
    `ENGINE-WATER-IMPL.md:629-634`.

## 7. Corrections to existing documents

1. **`WATER-FFT-PORT.md:156-158`** reads the log line's `table`/`root` words as root-parameter kinds. They
   are descriptor *range* types (§1.1); the parameter grouping is `p0..p3` / `p0..p3` / `p0..p2` / … as in
   §2.
2. **`ENGINE-WATER-IMPL.md:100`** sizes the scratch as "3 × 512² × 4 B". Correct — but the H(0) buffer the
   same pass writes is *not* 512²: see §3.1 (264,705 elements minimum, transposed 516 pitch, padding
   read).
3. **`ENGINE-WATER-IMPL.md:220-227`** (the six-stage table): its `cThreadCount` column is not a thread
   count (it is `cOStride`), and its `cPStride` column holds `cPhaseBase`'s float bits. Its `cOStride` and
   phase columns are right; its `cIStride` column (512/512/512/1/1/1) is **not** — those are `cPStride`,
   and the fetch strides are 32768/4096/512/64/8/1 (§8). Its "32,768 threads" is one plane's worth; the
   engine's count is 98,304 (§4.3, §8).
4. **`WATER-FFT-PORT.md:45` / `ENGINE-WATER-IMPL.md:132-133` / `ANNO1800-WATER-CONSTANTS-TRACE.md:29`**
   quote `0x48` and `0x9c` for the constant blocks. Both are *field* bytes, not block sizes: `cbOceanFFT`
   has 72 B of fields in an **80 B** block; `cbOceanFFTPerCall` has 156 B of fields in a **160 B** block
   (§5, RDEF). `cWaterInfoDebugMode` (+68) is part of `cbOceanFFT` and missing from
   `OceanFftConstants`.
5. **Any document that calls the FFT targets "512² RGBA16F"** should add: correct for T4-T6, wrong for
   T1-T3, which are 4-byte structured buffers at the sizes in §3.
6. **`WATER-FFT-PORT.md:134-136`** binds the small-wave volumes "at `t42`/`t43`" for the *viewer's own*
   water pixel shader; the shipped compute pass `OceanGradients` needs them at **t0/t1 of its own table**
   (§2.5). These are different binding spaces and both statements are true.

## 8. The recovered radix table (2026-11-12) and the measured chain

### 8.1 The record the exe stores

`FUN_141d14ae0` builds one **0x14-byte** record per stage at `0x141d14c25..0x141d14cd5`. The stride is
proven by the five phase stores (`+0x14, +0x28, +0x3c, +0x50, +0x64, +0x78`, one per record), so a record
is five dwords: `{ uint A, uint B, uint C, float phase, uint threadCount }`. Every immediate, in store
order:

```
0x141d14c25 [RBX+0x08]=0x8000  0x141d14c2c [RBX+0x0c]=0x8000  0x141d14c33 [RBX+0x10]=0x200  0x141d14c3a [RBX+0x14]=0xb7c90fdb
0x141d14c41 [RBX+0x18]=EAX     0x141d14c44 [RBX+0x1c]=0x8000  0x141d14c4b [RBX+0x20]=0x1000  0x141d14c52 [RBX+0x24]=0x200
0x141d14c59 [RBX+0x28]=0xb9490fdb  0x141d14c60 [RBX+0x2c]=EAX  0x141d14c63 [RBX+0x30]=0x8000  0x141d14c6a [RBX+0x34]=0x200
0x141d14c71 [RBX+0x38]=0x200  0x141d14c78 [RBX+0x3c]=0xbac90fdb  0x141d14c7f [RBX+0x40]=EAX  0x141d14c82 [RBX+0x44]=0x40
0x141d14c89 [RBX+0x48]=0x40   0x141d14c90 [RBX+0x4c]=0x1  0x141d14c97 [RBX+0x50]=0xbc490fdb  0x141d14c9e [RBX+0x54]=EAX
0x141d14ca1 [RBX+0x58]=0x40   0x141d14ca8 [RBX+0x5c]=0x8  0x141d14caf [RBX+0x60]=0x1  0x141d14cb6 [RBX+0x64]=0xbdc90fdb
0x141d14cbd [RBX+0x68]=EAX    0x141d14cc0 [RBX+0x6c]=0x40  0x141d14cc7 [RBX+0x70]=0x1  0x141d14cce [RBX+0x74]=0x1
0x141d14cd5 [RBX+0x78]=0xbf490fdb
```

`EAX` is `size << 18 >> 3` (`0x141d14c1a`: `MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3`) with `size = 3`
written by the caller at `0x141d158e7` — 98,304. It is stored at `[RBX+0x4]` and then once per record; the
sixth record's fifth slot (`+0x7c`) is the one the constructor leaves unwritten.

### 8.2 The five values per stage, and which CB field each one is

| stage | technique | A = `cOStride` | B = `cIStride` | C = `cPStride` | `cPhaseBase` | `cThreadCount` |
|---|---|---|---|---|---|---|
| 1 | `csRadix008A_1` | 0x8000 | 0x8000 | 0x200 | 0xb7c90fdb | 98,304 |
| 2 | `csRadix008A_1` | 0x8000 | 0x1000 | 0x200 | 0xb9490fdb | 98,304 |
| 3 | `csRadix008A_1` | 0x8000 | 0x0200 | 0x200 | 0xbac90fdb | 98,304 |
| 4 | `csRadix008A_1` | 0x0040 | 0x0040 | 0x001 | 0xbc490fdb | 98,304 |
| 5 | `csRadix008A_1` | 0x0040 | 0x0008 | 0x001 | 0xbdc90fdb | 98,304 |
| 6 | `csRadix008A_1` | 0x0040 | 0x0001 | 0x001 | 0xbf490fdb | 98,304 |

The assignment A→`cOStride`, B→`cIStride`, C→`cPStride` is not a guess; the shader fixes the roles and the
numbers then have to be a transform:

- `imod = tid & (cIStride - 1)` (:1140) fixes the **fetch** stride, `omod = tid & (cOStride - 1)` (:1148)
  the **store** stride, `p = tid & (cIStride - cPStride)` (:1146) the twiddle index. Only B as `cIStride`
  makes stage 1 read 512-element pages 32,768 apart (the 64-row butterfly), and only C as `cPStride` then
  makes `p` the right mask.
- The phases divide by B: 0xb7c90fdb…0xbf490fdb are exactly -π/4/B with B = 32768, 4096, 512, 64, 8, 1.
- **Composition:** a CPU reproduction of both shaders' arithmetic (the reference is
  `tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT`) turns a single input plane
  wave of the 512x512 spectrum into **one** output bin of height 262,144 = N, with no other bin above 5%.
  Every other assignment of A/B/C leaves 34 to 20,479 bins above 5%, and using `csRadix008A_2` for stages
  4-6 (no twiddle) leaves 10.
- `cOStride` is why the table's `0x40` in stages 4-6 is not a thread count: it is the store stride of the
  row-pass group (8 outputs 64 apart inside a 512-element page), while the column-pass group stores 8
  outputs 32,768 apart. Both groups carry the same 98,304-thread count.

### 8.3 The chain the engine allocates (`FUN_141d157b0`, the owner's constructor)

The constructor creates, in order: `OceanSim_H0(SB)` 0x102810 B, `OceanSim_Omega(SB)` 0x102810 B,
`OceanSim_Ht(SB)` 0x300000 B, `OceanSim_Dxy(SB)` 0x300000 B (the names are the literals at
`0x141d15d..`), then two 512² format-0x1b textures with a shared descriptor and three
`FFT_LargeWaveDisplacement%d` textures. The stage table lives at object `+0xd0` (`[+0xd0] = 3` blocks,
`[+0xd4]` = 98,304 threads, records from `+0xd8`).

### 8.4 Measured, with `ISLAND_WATER_FFT_READBACK=1`

`Rendering/ShippedOceanFftChain` copies every intermediate to a READBACK buffer inside the frame's command
list and prints it after the frame fence. `moderate_l_01`, `--scene-time 100`, 512²:

| slot | before (old table + old binding) | after |
|---|---|---|
| H(0) after `InitWaveHeightMap` | -12.97 … 18.47, 523,198 / 529,410 word-halves | unchanged |
| Ω after `InitWaveHeightMap` | 0 … 23.34, 262,143 / 264,188 | unchanged |
| H(t) after `UpdateWaveSpectrumCS` | **0 … 0, 0 / 524,288** | **-6.34 … 22.88, 523,106 / 524,288** |
| radix stage 1 | 0 | -22.88 … 22.88, 523,250 |
| radix stage 2 | 0 | -23.05 … 23.05, 523,259 |
| radix stage 3 | 0 | -34.47 … 34.47, 523,256 |
| radix stage 4 | 0 | -34.56 … 34.56, 524,285 |
| radix stage 5 | 0 | -35.47 … 35.47, 523,917 |
| radix stage 6 | 0 | -101.0 … 101.25, 524,282 |
| final 3-plane scratch H(t) / Dx / Dy | 0 | ±101 / ±89.9 / ±40.7, all 100% |
| `cLargeWaveDisplacementMap` (t48) | **0 / 262,144 texels** | (-123.2,-98.4,-52.9) … (143.9,101.3,65.0), **262,144 / 262,144** |
| `cLargeWaveGradientMap` L0 (t49) | 0 | ±10.6 / ±5.8, 262,136 / 262,144 |

So the field died **before the first radix stage**, in `UpdateWaveSpectrumCS`: the pass's `cDstData` UAV
was resolved from a stage index of 0, which selected `scratchB`, while `scratchA` was the buffer the chain
transitioned and radix stage 1 read. The radix table was a second, independent defect: with the old
strides the six stages were not a DFT even with a live input.

### 8.5 The A/B arm

`ISLAND_NO_WATER_FFT=1` skips the chain. `moderate_l_01` at `--pitch 0.15 --distance 700`, 640x360,
`--scene-time 100`: 33,482 of 230,400 pixels differ (14.5% of the frame, all of them in the sea band, mean
|ΔRGB| 2.5, max 66). The open sea now carries the large-wave displacement and its gradient normal instead
of a flat surface, because `Shaders/Water.hlsl` `WaterInfo` returns the deep end of the r channel (1) out-
side the island's WaterInfos footprint, which selects the large-wave set in the shipped blend.

### 8.6 The population gate (2026-11-12)

One headless 320x180 frame per shipped island, `--scene-time 100`, `--no-props`, with the chain enabled and
the binary frozen before the run (`IslandViewer.dll` SHA-256 `C3B02B48…`): **301/301 PASS** — every island
exits 0 with a non-empty, distinct PNG, creates the chain (`8 compute pipeline(s)`) and prints the recovered
stage-1 record (`cOStride 32768 cIStride 32768 cPStride 512 cPhaseBase -2.396845E-005 (0xb7c90fdb)`). All
nine regions are represented (data 137, dlc01 18, dlc03 33, dlc06 27, dlc12 18, eoy21 12, scenario02 14,
scenario03 37, scenario04 5). The only water-FFT omissions in the 301 logs are the three known ones
(`cWindDirection`, `OceanWaveHeights`, `cUVBase`); `water.fft.spectrum` is gone. Report:
`%TEMP%\opencode\water-fft-gate-301\report.csv`, `result.txt` = `TOTAL=301 FAILED=0 CHAIN=301`.
This gate proves load/render/chain-creation for the whole population, not that the water matches the game
frame by frame (no per-island baseline exists).
