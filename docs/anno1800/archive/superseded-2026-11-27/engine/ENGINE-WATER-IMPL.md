# The engine's water pass — implementation checklist

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: `Anno1800.exe` (image base `0x140000000`) and the shipped shaders. Every claim is either
`file:line` in an extracted shipped file, or `address — the line that proves it`. Inferred
statements are marked **inferred**. Nothing here is a guess about "how a game would do it".

**What this adds over `docs\anno1800\engine\ENGINE-WATER.md`.** That document proves *what* the pass is and corrects
the old tree. This one is the build sheet: the exact resource list, every constant with its
`file:line`, the sampling order with the lines quoted, the pass order with dispatch sizes, a
step-by-step DX12 checklist, and an explicit list of what is still unknown. It also **corrects six
statements** in `ENGINE-WATER.md` (§12).

Shader line numbers are the extracted `%TEMP%\opencode\shaders-src\data\shaders\...` copies
(extraction method: `ENGINE-WATER.md` §0). Decompiler line numbers `renderer.c:NNNNN` refer to
`%TEMP%\opencode\annore\corpus\renderer.c`; `dump:NNNN` refers to
`docs\anno1800\reference\testings\RD3D-SHADOW-WATER-DECOMPILED.txt`.

---

## 1. The whole pass on one page

```
                          ┌── shipped, static ──────────────────────────────────────┐
                          │ data/graphics/effects/water/waves_small_xz.dds          │
                          │ data/graphics/effects/water/waves_small_y.dds           │
                          │ data/graphics/effects/water/foam01.psd                  │
                          │ data/graphics/effects/water/caustics.dds                │
                          └────────────────────────────────────────────────────────┘
ambient XML <Water>  ──► cbWater (b?)            constants_water.fxh:16-24
                     ──► cbPerFrame (b0)         constants.fxh:168-173, :205
                     ──► cbHeightMapInit         constants_water.fxh:62-70   ← 6 literals, §3.3

pass 0x12  "Water FFT simulation"  FUN_141d1a1b0
   InitWaveHeightMap    (tech 7)   dispatch 32×32 groups of 16×16    → FFT_WAVE_HEIGHTS0/1
   UpdateWaveSpectrumCS (tech 8)   dispatch 32×32 groups of 16×16    → Fft512Temp(SB)
   FftCS1 / FftCS2      (tech 9,10) 6 radix-8 stages, 32768/4096/512/64/8/1 groups
   OceanFFTWrapUp       (tech 11)  dispatch 16×16 groups of 32×32    → FFT_LargeWaveDisplacement%d
   OceanGradients       (tech 2)   dispatch 32×32 groups of 16×16    → FFT_GradientsTex0
   OceanGradients2      (tech 3)   dispatch 32×32 groups of 16×16    → FFT_GradientsTex1

pass 8     reflection      mirrored opaque scene → RT_REFLECTION_MAP_COLOR + _DEPTH
                           water_reflection.fx 10-tap blur → RT_REFLECTION_MAP_TEMP

renderer 0x0b slot 11      sky cube, 6 faces × 64² × 3 mips, sky.fx tech 0  → RTT_SKY_CUBEMAP

pass 0x10  "Ocean water rendering"  FUN_141d1a460 → FUN_141d1aa10 (tech 0, then tech 1)
           water_ocean.fx  vsWaterFFT / psWaterFFT  → RTT_DEFAULT
```

The surface is **not one grid**. `FUN_141ec7a50` pushes one 0x24-byte entry per visible ocean patch
into the vector at `watermgr+0x4658` (`renderer.c:463095-463112`), and `FUN_141d1aa10` walks that
vector and draws one patch per entry with per-patch constants (`dump:3754-3765`). Patch entries hold
`{x, y, size, lodLevel, 4 displacement-table indices, ...}` — `size` and `level` are read at
`renderer.c:462840-462842` and the level is clamped to `*(int*)(watermgr+0x1fc) - 2`
(`renderer.c:463091-463092`).

---

## 2. (a) Resource list

### 2.1 Textures sampled by `water_ocean.fx`

Register column: the `.fx` declares these as `shared Texture2D/3D` **without** an explicit register
(`constants.fxh:271-302`, `constants_water.fxh:74-82`), so the compiler assigns slots and the engine
binds **by name** — `FUN_141ec2550` resolves `"cWaterInfoMap"`, `"cSmallWaveDisplacementMapXZ"`, …
by string (`d_141ec2550.c:62-92` = `renderer.c` function `141ec2550`). Only the `global_table`
resources have fixed registers.

| shader name | declared at | type | format / size | where it comes from | proof |
|---|---|---|---|---|---|
| `cWaterInfoMap` | `constants.fxh:291` | 2D | `WaterInfos` grid, 2×int16 per cell, `terrainGrid/2` square | island `rd3d.data` → texture | `functions_water.fxh:47-51`; grid proof in `ENGINE-WATER.md` §4.1 |
| `cWaterFlowMap` | `constants_water.fxh:74` | 2D | `WaterFlow` grid, same dims | island `rd3d.data` | `functions_water.fxh:56-62` |
| `cUnderwaterHeightMap` | `constants_water.fxh:75` | 2D | `r` height, `g` chunk mask, `b` blurred mask | island data | `water_ocean.fx:117-120` |
| `cPropBlurredVisibilityTex` | `constants.fxh:278` | 2D | `.a` = blurred visibility | prop grid | `water_ocean.fx:109-111` |
| `cPerlinNoiseTex` | `constants_water.fxh:79` | 2D | `.w` height, `.xy` gradient | shipped noise | `water_ocean.fx:140-143`, `:261-264` |
| `cSmallWaveDisplacementMapXZ` | `constants.fxh:294` | **3D** | **512 × 512 × 48, R16G16_FLOAT**, 1 mip | `data/graphics/effects/water/waves_small_xz.dds` | see §6.2 |
| `cSmallWaveDisplacementMapY` | `constants.fxh:295` | **3D** | **512 × 512 × 48, R16_FLOAT**, 1 mip | `data/graphics/effects/water/waves_small_y.dds` | see §6.2 |
| `cLargeWaveDisplacementMap` | `constants.fxh:296` | 2D | **512 × 512, RGBA16F**, `.xyz` used | `FFT_LargeWaveDisplacement%d`, written by `OceanFFTWrapUp` | `water_ocean.fx:1211`; descriptor §6.3 |
| `cSmallWaveGradientMap` | `constants.fxh:297` | 2D | **512 × 512, RGBA16F**, `.rg` gradient, `.a` fold² | `FFT_GradientsTex0` | `water_ocean.fx:891` |
| `cLargeWaveGradientMap` | `constants.fxh:298` | 2D | same | `FFT_GradientsTex1` | `water_ocean.fx:931` |
| `cWaterFoamMap` | `constants.fxh:299` | 2D | 4 foam patterns in 4 channels | **`data/graphics/effects/water/foam01.psd`** | `renderer.c` `FUN_141ec3510`: `FUN_140051850(...,L"data/graphics/effects/water/foam01.psd")` then `FUN_14004f950(...,"cWaterFoamMap")` |
| `cReflectionColorMap` | `constants_water.fxh:76` | 2D | backbuffer × `settings+0xf0`, 3 mips, R16G16B16A16F | RTT 5 `RT_REFLECTION_MAP_COLOR` | `ENGINE-WATER.md` §3; descriptor `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4463-4471` |
| `cReflectionDepthMap` | `constants_water.fxh:77` | 2D depth | same size, D32FS8 | RTT 5 `RT_REFLECTION_MAP_DEPTH` | `...:4484` |
| `cSkyRenderTarget` | `constants_scattering.fxh:35` | **cube** | **64 × 64 × 6 faces × 3 mips, R16G16B16A16F** | `RTT_SKY_CUBEMAP`, `sky.fx` tech 0 | `ENGINE-WATER.md` §2.4 |
| `cColorBufferCopy` | `constants.fxh:301` | 2D | opaque colour copy | pass IO `defaultColorCopy` | `water_ocean.fx:488,686` |
| `cDepthBufferCopy` | `constants.fxh:302` | 2D depth | opaque depth copy | pass IO `defaultDepthCopy` | `water_ocean.fx:469,478,485` |
| `cNoiseTex3D` | `constants.fxh:272` | 3D | `.r` | global | `water_ocean.fx:272`, `:650` |
| `cNoiseTex2` | `constants.fxh:312` | 2D | **`register(t7)`** | global | `water_ocean.fx:382` |
| `cCloudBoxSparse` / `cCloudBoxDense` | `constants.fxh:287-288` | cube | cloud boxes | global | `functions_sky.fxh:72-73` |
| `cSkyBoxNight` | `constants.fxh:289` | cube | night sky | global | `functions_sky.fxh:84` |
| `cTerrainHeightTex` | `constants.fxh:318` | 2D | **`register(t11)`**, 2 texels/world unit | terrain bake | `functions_terrain.fxh` `SampleTerrainHeightMapEx` |
| `cWaterRippleBumpMap` | `constants.fxh:323` | 3D | **`register(t16)`** | global | `functions_water.fxh:267` |
| `cPhysicalWavesMap0/1` | `constants.fxh:292-293` | 2D | `RT_PHYSICAL_WAVES_0/1` | physical-wave compute | `water_ocean.fx:318-319` |
| `cShadowMap` | `constants_shadow.fxh` (t0) | 2D depth | `RT_SHADOW_DEPTH` | shadow pass | `functions_shadow.fxh:58` |

### 2.2 Buffers

| resource | size | format | proof |
|---|---|---|---|
| `Fft512Temp(SB)` — the FFT scratch buffer | **3 MB** = 3 × 512² × 4 B, stride 4 | `StructuredBuffer<uint>` = 2 × f16 per element | created `FUN_141d14ae0`: `aiStack_60[0] = *param_1 << 0x14` with `*param_1 = 3` (set at `d_141d157b0.c:123`), `aiStack_60[1] = 4` (`renderer.c:172392-172394`); name `"Fft512Temp(SB)"` @ `0x1451f63b0`. The three 1 MB blocks are `ADDRESS_OFFSET_DX = 262144` and `ADDRESS_OFFSET_DY = 524288` **elements** |
| `FFT_WAVE_HEIGHTS0`, `FFT_WAVE_HEIGHTS1` | — | structured, used as the wave-height target (`RenderTarget = R16F` in the technique) | `FUN_141d157b0` name strings `0x1451f63c0`, `0x1451f6400`; `water_ocean.fx:1321,1335,1349` |
| `OceanSim_H0(SB)`, `OceanSim_Ht(SB)`, `OceanSim_Omega(SB)` | — | structured | ASCII name table `0x1451f63d8..0x1451f6420` |
| `OceanSimulator WaveHeightStagingTexture` × 5 | **1 × 1** each (**inferred** from the two `0x00010001` dwords) | **R16_FLOAT** (`0x12` = 18) | `FUN_141d16800`: descriptor dwords `0x00000012`, `0x00010001`, loop to 5 (`d_141d16800.c:26-58`) |
| ocean patch vertex buffer | one patch per draw | **`float2 PositionOS : SV_Position`** → one `R32G32_FLOAT` stream, 8 B stride | `water_ocean.fx:50-53` |

`FFT_GradientsTex0/1` and `FFT_LargeWaveDisplacement%d` are created from one descriptor whose
format dword is `0x1b` and whose size dword is `0x200` = 512 (`FUN_141d157b0`:
`uStack_188 = 0x1b`, `uStack_184 = 0x200`, then `FUN_141ebdc40(DAT_1462bc750,&puStack_c8,&puStack_88,0)`
at `d_141d157b0.c:369-398`). `0x1b` is the same format id the RTT table uses for
`R16G16B16A16_FLOAT` (`ENGINE-WATER.md` §3). Three `FFT_LargeWaveDisplacement%d` are created
(`d_141d157b0.c:400-428`, loop `while (uVar13 < 3)`).

---

## 3. (b) Constant table

Every entry: what the shader calls it, where it is declared, and where the value comes from. A
constant whose value is **not** recovered is marked NOT FOUND and must be printed as
`RenderOmission` on every run.

### 3.1 `cbWater` — `constants_water.fxh:16-24`

| constant | decl | source | value |
|---|---|---|---|
| `cWaterCausticsOffset` | `:18` | unused by `water_ocean.fx` (only the commented-out `ComputeCaustics` at `functions_water.fxh:181`) | — |
| `cWaterColorDeep` | `:19` | ambient `<Water><WaterColorDeep>` `moderate_01.xml:84-87` | (0.054902, 0.160784, 0.270588) |
| `cWaterColorShallow` | `:21` | ambient `<Water><WaterColorShallow>` `moderate_01.xml:88-91` | (0.0, 0.77, 0.82) |
| `cWaterInfoCoord` | `:23` | `1 / waterInfoGridSize` | derived, see §9 |

### 3.2 `cbOceanFFT` — `constants_water.fxh:28-42` (uploaded with `cbOceanFFTPerCall`)

The pass uploads one **0x9c-byte** block from the pass object at `+0x88`:
`cVar42 = (**(code**)(*plVar16 + 0x48))(plVar16, param_1 + 0x88, 0x9c);` (`dump:3989-3990`).
Field-by-field assignment of that block is **not** fully recovered (see §11.4). What *is* proven:

| constant | decl | proven value / source |
|---|---|---|
| `cPerlinAmplitude` | `:30` | **NOT FOUND.** The pass reads only the 4×4 identity-matrix defaults at `0x145e64e90..0x145e64ecc` (`dump:3824-3901`, every `DAT_145e64e9x/ax/bx` in that range is 0.0 or 1.0). The `0.25, 0.25, 0.5, 1, 2, 5` values at `0x145e64ed0..` are **not** referenced by any captured function (grep for those addresses over `corpus\named.c` + `corpus\renderer.c`: zero hits) |
| `cPerlinOctave` | `:32` | **NOT FOUND**, same reason |
| `cUVScale`, `cUVOffset` | `:33`, `:36` | written per patch at `+0x88`/`+0x108`/`+0x10c` from `patchSize / level` (`dump:3807`, `:3903-3904`) — NOT FOUND as a formula |
| `cWaveTime` | `:37` | `+0x110 = (renderer+0x40 clock) * -1.0 * sim+0x10` (`dump:3905-3908`); the clock is `+0x40 += dt*0.1` (`DAT_14550d580 = 0.1`) |
| `cChoppyScale` | `:38` | **NOT FOUND** as a value |
| `cGridLen` | `:39` | **NOT FOUND** as a value; only used as `cGridLen * 0.45` in the Jacobian (`water_ocean.fx:883-884`, `:923-924`) |
| `cDisplacementScale` | `:40` | **NOT FOUND** as a value |
| `cWaterInfoDebugMode` | `:41` | 0 unless `ENABLE_TOOL_DEBUG_SHADERS` |
| `cTexelLengthX2` | `:31` | **NOT FOUND** as a value; it is the y of the shading normal (`water_ocean.fx:282`) |

### 3.3 `cbHeightMapInit` — `constants_water.fxh:62-70`  ✔ values recovered (name mapping inferred)

`FUN_141d18260` writes exactly six dwords into the pass constant staging area at `+0x10..+0x24`
(`dump:2980-2985`):

```c
*(undefined4 *)pcVar1              = *param_1;                                  // +0x10
*(float *)(param_5 + 0x14) = (float)param_1[0x13] * DAT_14550d410;              // +0x14
*(undefined4 *)(param_5 + 0x20)    = param_1[0x16];                             // +0x20
*(undefined4 *)(param_5 + 0x1c)    = param_1[0x15];                             // +0x1c
*(undefined4 *)(param_5 + 0x18)    = param_1[0x14];                             // +0x18
*(int *)(param_5 + 0x24)           = param_1[0x17] * 10;                        // +0x24
```

`param_1` is the OceanSim object, whose config block is filled by `FUN_141d157b0` from three literal
blocks handed in by `FUN_141ec2550:37-58` (`d_141ec2550.c`). Those literals, decoded:

| cbuffer field (`constants_water.fxh`) | object field | literal | value |
|---|---|---|---|
| `cOceanPatchLength` | `sim+0x00` | `0x45800000` (`d_141d157b0.c:88`) | **4096.0** |
| `cWaveAmplitude` | `sim+0x4c` × `1e-8` | `0x3eb33333`, `DAT_14550d410 = 1e-08` | **0.35 × 1e-8 = 3.5e-9** |
| `cWaveWindSpeed` | `sim+0x50` | `0x44610000` | **900.0** |
| `cWaveWindDamping` | `sim+0x54` | `0x3e99999a` | **0.3** |
| `cWaveMinSize` | `sim+0x58` | `0x447a0000` | **1000.0** |
| `cWaveSeed` | `sim+0x5c` × 10 | `0xd` | **13 × 10 = 130** |

`DAT_14550d410 = 1e-08` was read at `0x14550d410` (`u32 0x322bcc77`). The field→name mapping is
**inferred** from the six-field shape of `cbHeightMapInit` plus the fact that the sixth literal is
`0xd = 13`, the same value the ambient ships as `<WaveSeed>13</WaveSeed>` (`moderate_01.xml:79`) —
but note §12.3: the 13 is a **code literal**, not read from the XML.

### 3.4 `cbPerFrame` (b0) — `constants.fxh`

| constant | decl | value |
|---|---|---|
| `cAbsorption` | `:170` | ambient `<Water><Absorption>` = 3.5 (`moderate_01.xml:82`) |
| `cCausticsIntensity` | `:171` | `<CausticsIntensity>` = 1.0 (`:83`) |
| `cWaterLightDepth` | `:172` | `<LightDepth>` = 10.0 (`:81`) |
| `cWaterViewDepth` | `:173` | `<ViewDepth>` = 12.0 (`:80`) |
| `cWaterQuality` | `:205` | **NOT FOUND** (0..1 quality scalar; set per quality tier) |
| `cPhysicalWaves` | `:169` | xy = origin, zw = 1/size |
| `cTimer` | `:81` | x = render time |
| `cDayNight` | `:84` | x day ratio, y night ratio, z day value, w night value |
| `cTimeOfDay` | `:83` | used by the sky cube |
| `cWindDirection` | `:109` | from ambient `<WindStrength>` block |
| `cTerrainSize` | `:150` | xy size, zw reciprocal |
| `cViewportCropFactor` | `:93` | used by `RENDERTARGETCOORDS2D` (`defines.fxh:193`) |
| `cLgtDirection` / `Uncapped` / `Ambient` / `Diffuse` / `cLgtCamBoundActive` | `:128-138`, `:131` | light |
| `cSkyCloudDensity`, `cMtxSkyRotDay/Night` | `:87`, `:85-86` | sky cube + fake clouds |

### 3.5 `cbCamera` (b1) — `constants.fxh:212-236`

`cCamPosition`, `cCamDirection`, `cProjDesc` (y = far plane — the sky cube places its dome at
`cProjDesc.y - 3.0`, `sky.fx:90`), `cMtxView`, `cMtxViewInv`, `cMtxProjInv`, `cMtxViewProj`,
`cMtxViewProjTex` (`:232`), `cMtxViewProjUnmirrored` (`:235`, "not mirrored during the ocean
reflection render pass").

### 3.6 `cbScattering` (b2) — `constants_scattering.fxh:18-33`

`cScatteringZenithColor`, `cScatteringHorizonColor`, `cScatteringHorizonFalloff`,
`cScatteringSunColor`, `cScatteringSunFalloff`, `cScatteringSunCosOuterAngle`,
`cScatteringSunFactor`, `cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor`,
`cScatteringIntensity`, `cScatteringDistanceFalloff`, `cScatteringStart`, `cScatteringFactor`.
Fed from the ambient `<Atmosphere>` block (`ENGINE-ATMOSPHERE.md`).

### 3.7 `cbFFTPerCall` — `constants_water.fxh:53-60`  ✔ fully recovered

`{uint cThreadCount, uint cOStride, uint cIStride, uint cPStride, float cPhaseBase}` is written from
the six-entry stage table built in `FUN_141d14ae0` and read back in `FUN_141d14860`
(`*(uint *)(param_5 + 0x10) = param_1[1]; … +0x20 = param_1[5];`, `renderer.c:172299-172303`).
The six stages (`renderer.c:172421-172451`), as (threadCount, oStride, iStride, pStride, phase):

| # | `cThreadCount` | `cOStride` | `cIStride` | `cPStride` | `cPhaseBase` | dispatch groups |
|---:|---|---|---|---|---|---|
| 1 | 0x8000 | 0x8000 | 0x200 | 0xb7c90fdb | −1.5708·2⁻¹⁶ | 0x8000 |
| 2 | 0x8000 | 0x1000 | 0x200 | 0xb9490fdb | −1.5708·2⁻¹⁴ | 0x1000 |
| 3 | 0x8000 | 0x200 | 0x200 | 0xbac90fdb | −1.5708·2⁻¹³ | 0x200 |
| 4 | 0x40 | 0x40 | 1 | 0xbc490fdb | −1.5708·2⁻¹² | 0x40 |
| 5 | 0x40 | 8 | 1 | 0xbdc90fdb | −1.5708·2⁻¹¹ | 8 |
| 6 | 0x40 | 1 | 1 | 0xbf490fdb | −1.5708·2⁻¹⁰ | 1 |

(0x3f490fdb = π/4, so 0xb7c90fdb = −π/4·2⁻¹⁵ and each stage doubles the phase step.) The dispatch
group counts are the literals `0x8000, 0x1000, 0x200, 0x40, 8, 1` at `renderer.c:172305-172360`.
8⁶ = 262144 = 512² — one 262144-point transform laid out linearly.

### 3.8 Engine literals that shape the pass

| address | value | use | proof |
|---|---|---|---|
| `DAT_14550ded0` | 512.0 | `FFT_MAP_SIZE` | compile define, `renderer.c:2723xx` |
| `DAT_14550de70` | 256.0 | `FFT_MAP_SIZE_DIV` | " |
| `DAT_14550dd64` / `DAT_14550de88` | 35.0 / 320.0 | perlin↔FFT blend band | `water_ocean.fx:135` |
| `DAT_14550d580` | 0.1 | water clock scale | `ENGINE-WATER.md` §5.3 |
| `DAT_14550d700` | 0.5 | patch step for the 4 neighbour lookups | `renderer.c:462890-462903` |
| `DAT_14550dbec` | 4.0 | LOD distance factor per level | `renderer.c:463049-463084` |
| `DAT_14550d84c` / `dbe8` / `da44` | 0.999 / 3.999 / 1.999 | LOD hysteresis thresholds | `renderer.c:462912-462919` |
| `DAT_14550d410` | 1e-08 | amplitude scale | `dump:2981` |

---

## 4. Sampling order, with the lines quoted

### 4.1 Vertex shader `vsWaterFFT` (`water_ocean.fx:83-226`)

```hlsl
float4 posLocal   = MUL(float4(input.PositionOS.x, 0, input.PositionOS.y, 1), cMtxOceanLocal);  // :85
float3 positionWS = MUL(posLocal, cMtxOceanWorld).xyz;                                          // :86
output.WaterInfos = GetWaterInfos(positionWS);   // 1. cWaterInfoMap                            // :91
output.FlowData   = GetWaterFlow(positionWS);    // 2. cWaterFlowMap                             // :92
...
float  visibilitySample = SAMPLETEXTURE2D_LOD(cPropBlurredVisibilityTex, cLinearClampSampler, texCoordsVis, 0).a;  // 3.  :109
...
float3 underwaterSample = SAMPLETEXTURE2D_LOD(cUnderwaterHeightMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0).rgb;  // 4. :117
...
float  perlin0 = SAMPLETEXTURE2D_LOD(cPerlinNoiseTex, cLinearWrapSampler, perlinCoords * cPerlinOctave.x + cPerlinMovement, 0).w;  // 5,6,7  :140-142
...
float3 displacement = GetFFTWaveDisplacement(uvCoords, waterDepth, 0);                          // 8,9,10 :148
float terrainHeight = SampleTerrainHeightMap(positionWS + displacement);                        // 11. cTerrainHeightTex :154
float2 physWavesChoppiness = SAMPLETEXTURE2D_LOD(cPhysicalWavesMap1, cLinearBorderSampler, output.TexCoord.zw, 0).zw;  // 12 (PHYS only) :177
```

`GetWaterInfos` is 5 taps in total — the centre plus four at ±25 world units (`:98-103`).

`GetFFTWaveDisplacement` (`functions_water.fxh:67-82`) is where the three FFT maps are read, in this
order and with these weights:

```hlsl
wavesSmall.xz = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapXZ, cLinearWrapSampler, float3(uvCoords, cWaveTime), mipLevel).xy * 0.8;  // :73
wavesSmall.y  = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapY,  cLinearWrapSampler, float3(uvCoords, cWaveTime), mipLevel).x  * 0.8;  // :74
wavesLarge    = SAMPLETEXTURE2D_LOD(cLargeWaveDisplacementMap, cLinearWrapSampler, uvCoords, mipLevel).xyz;                            // :76
float3 displacement = wavesSmall * (1.0 - waterDepth * 0.7) + wavesLarge * waterDepth;                                                // :79
return displacement * cDisplacementScale;                                                                                             // :81
```

Note the `float3(uvCoords, cWaveTime)` — **the third texture coordinate is the wave clock**, i.e. the
3D map is a stack of time slices.

### 4.2 Pixel shader `psWaterFFT` (`water_ocean.fx:230-832`), in first-touch order

| # | resource | line |
|---:|---|---|
| 1 | `cSmallWaveGradientMap` | `:248` |
| 2 | `cLargeWaveGradientMap` | `:249` |
| 3 | `cPerlinNoiseTex` ×3 (`.xy`) | `:261-263` |
| 4 | `cNoiseTex3D` (`.r`, anim noise) | `:272` |
| 5 | `cSmallWaveGradientMap` + `cLargeWaveGradientMap` (detail, `ddx/ddy`) | `:298-299` |
| 6 | `cPhysicalWavesMap1`, `cPhysicalWavesMap0` (PHYS only) | `:318-319` |
| 7 | `cWaterRippleBumpMap` ×3 (rain only) | `:335` → `functions_water.fxh:267-269` |
| 8 | **`cSkyRenderTarget`** (cube, LOD `roughness*4`) | `:366` |
| 9 | `cCloudBoxSparse`, `cCloudBoxDense`, `cSkyBoxNight` (via `ComputeSkyBoxColor`) | `:369` |
| 10 | `cNoiseTex2` (fake clouds) | `:382` |
| 11 | `cReflectionDepthMap` | `:407` |
| 12 | `cReflectionColorMap` (LOD `roughness`) | `:411` |
| 13 | `cShadowMap` (via `psShadow2Obj(8, 10, …)`) | `:434` |
| 14 | `cDepthBufferCopy` ×3 | `:469`, `:478`, `:485` |
| 15 | `cColorBufferCopy` (refraction) | `:488` |
| 16 | `cSmallWaveGradientMap` ×9 (caustics 3×3) | `:509` → `functions_water.fxh:145` |
| 17 | `cWaterFoamMap` ×2 | `:617-618` |
| 18 | `cNoiseTex3D` (painted foam) | `:650` |
| 19 | `cColorBufferCopy` (coast fade) | `:686` |

The quoted core of the reflection/refraction block, because it defines the targets the viewer must
produce:

```hlsl
float4 reflectionSky = SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, cLinearClampSampler, reflectedViewWS, roughness * maxMipMapLevels);  // :366
float  reflectionDepth = SAMPLEDEPTH(cReflectionDepthMap, cPointClampSampler, RENDERTARGETCOORDS2D(reflectionCoord, WATER_COORDINATE_CROPPING));  // :407
float4 reflectionMap   = DecompressLDR(SAMPLETEXTURE2D_LOD(cReflectionColorMap, cLinearClampSampler, reflectionCoord, roughness));  // :411
float4 refractionColor = DecompressLDR(SAMPLETEXTURE2D_LOD(cColorBufferCopy, cLinearClampSampler, refractionCoord, 0));  // :488
```

`DecompressLDR` multiplies by 4 when `HDR_ENABLED` is off (`functions.fxh:86-101`) — the viewer must
match this to its own target format (§10, step 2).

---

## 5. (c) Pass order

| # | pass | engine address | what it writes | dispatch / geometry |
|---:|---|---|---|---|
| 1 | opaque colour + depth | — | `cColorBufferCopy`, `cDepthBufferCopy` | full res |
| 2 | sky cube | `FUN_141da2760` (renderer `0x0b` slot 11) | `RTT_SKY_CUBEMAP` 64²×6×3 mips | 6 draws, `sky.fx` tech 0 |
| 3 | planar reflection | `FUN_141c394e0/4f0/500/530/540` (pass 8) | `RT_REFLECTION_MAP_COLOR` + `_DEPTH` | mirrored view-proj, full scene subset |
| 4 | reflection blur | `water_reflection.fx` `tWaterReflection` | `RT_REFLECTION_MAP_TEMP` | 10-tap, `cMipMapLevel` from the cb |
| 5 | FFT simulation | `FUN_141d1a1b0` → `FUN_141d18260` | see §6 | 32×32 / 16×16 groups |
| 6 | ocean surface | `FUN_141d1a460` → `FUN_141d1aa10` ×2 | `RTT_DEFAULT` | one indirect draw per cascade entry, tech 0 then tech 1 |
| 7 | water effects | `FUN_141d1ba30` | `RTT_DEFAULT` | `water_effects.fx` t7 |

Pass 6 binds, in `FUN_141d1a460` (`dump:3144-3312`):

```c
SetSRV(this+0x28, *(watermgr+0xc8 + 0x08), 0);   // reflection colour
SetSRV(this+0x30, *(watermgr+0xc8 + 0x48), 1);   // reflection depth
SetSRV(this+0x18, *(weather+0x90 + 0x60), 0);    // weather volume
SetSRV(this+0x20, *(weather+0xc0 + 0x08), 0);
SetSRV(this+0x38, watermgr+0x98, 0);
... the two cbuffers resolved at watermgr+0x4670 and watermgr+0x4678 (both ->vtbl[0x50])
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 0);   // technique 0 = WaterFFT_TriStrip
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 1);   // technique 1 = WaterFFT_TriList
```

Technique order in the file: `WaterFFT_TriStrip` `:1275-1287`, `WaterFFT_TriList` `:1289-1301`,
`OceanGradients` `:1303`, `OceanGradients2` `:1311`, `OceanWaveHeightsDownsample` `:1319`,
`OceanWaveHeightsBlur_1/2` `:1333/:1347`, `InitWaveHeightMap` `:1361`, `UpdateWaveSpectrumCS`
`:1369`, `FftCS1` `:1377`, `FftCS2` `:1385`, `OceanFFTWrapUp` `:1393`.

The wave-name → wrapper map for the surface pass is `FUN_141ec2550` (`d_141ec2550.c:62-92`), which
stores the resolved objects at `watermgr+0x38..+0x70`:

```
+0x38 cWaterInfoMap          +0x50 cSmallWaveDisplacementMapXZ   +0x68 cSmallWaveGradientMap
+0x40 cPhysicalWavesMap0     +0x58 cSmallWaveDisplacementMapY    +0x70 cLargeWaveGradientMap
+0x48 cPhysicalWavesMap1     +0x60 cLargeWaveDisplacementMap
```

---

## 6. The FFT — the answer is "both, for different maps"

### 6.1 What is a compute pass

`pass 0x12` (`FUN_141d1a1b0`) dispatches `water_ocean.fx` compute techniques. Proven dispatch sizes:

* `InitWaveHeightMap` (tech 7): `(**(code **)(*plVar3 + 200))(plVar3,0x20,0x20,1)` — 32×32 groups
  (`dump:3026`), `numthreads(16,16,1)` (`water_ocean.fx:1032`) → 512×512.
* `UpdateWaveSpectrumCS` (tech 8): same, `dump:3053`.
* `OceanFFTWrapUp` (tech 11): `(...)(plVar5,0x10,0x10,1)` — 16×16 groups (`dump:2906`),
  `numthreads(32,32,1)` (`:1196`) → 512×512.
* The 6 radix-8 stages: `FUN_141d14860`, group counts `0x8000, 0x1000, 0x200, 0x40, 8, 1`
  (`renderer.c:172305-172360`), `numthreads(COHERENCY_GRANULARITY=128,1,1)` (`:1129`).
* `OceanGradients` / `OceanGradients2` (tech 2/3): `(plVar2,0x20,0x20,1)` — 32×32 groups of 16×16
  (`dump:3116`), technique index `(param_2 ^ 1) + 2` (`dump:3089`) → 512×512.

So the **large-wave displacement map, both gradient maps and the wave-height chain are GPU compute,
512×512**, and they are re-computed every frame from `cWaveTime`.

### 6.2 What is CPU-generated, and why the 3D maps need no FFT at all

The two *small-wave* 3D maps are **shipped textures**, loaded by name — they are never computed at
runtime for rendering:

```c
FUN_140051850(auStack_38,L"data/graphics/effects/water/waves_small_xz.dds");   // d_141d16800.c:61
uVar5 = FUN_141ebca50(DAT_1462bc750,auStack_38,&uStack_78,0);
*(undefined8 *)(param_1 + 0x170) = uVar5;                                     // = cSmallWaveDisplacementMapXZ
FUN_140051850(auStack_38,L"data/graphics/effects/water/waves_small_y.dds");    // :71
*(undefined8 *)(param_1 + 0x178) = uVar5;                                     // = cSmallWaveDisplacementMapY
```

`FUN_141d16800` is called once per frame from `FUN_141ec2550:61`, and `+0x170`/`+0x178` are the
objects `FUN_141ec7e00` binds to the surface pass (`renderer.c:463148-463154`).

There **is** a CPU FFT. It writes into **mapped staging memory** (`*(longlong *)(param_2 + 2)` and
`*(longlong *)(param_3 + 2)` are the mapped base pointers; the index maths uses a row pitch
`*param_2`, a slice pitch `param_2[1]` and 4 resp. 2 bytes per texel). What consumes that readback is
not in the captured blocks — the only staging resources this object owns are the five
`OceanSimulator WaveHeightStagingTexture` (**inferred**: CPU wave-height queries such as ship
buoyancy):

```c
fVar12 = ((float)param_4 / 48.0) * 6.2831855;                 // d_141d16f00.c:24  — 48 slices
uVar13 = FUN_141d15260(uVar13,lVar1,param_1 + 0xa0,param_1 + 0xd4,lVar16,lVar17,fVar12);  // :29
... five more FUN_141d15260 calls, one per stage ...                                       // :30-34
do { do { ... } while (uVar10 < 0x200); } while (uVar8 < 0x200);                           // :114-116
*(ushort *)(uVar11 + lVar16)     = <f16 of x>;   // 4 B/texel: RG16F                       // :71
*(ushort *)(uVar11 + 2 + lVar16) = <f16 of z>;
*(ushort *)(...)                 = <f16 of y>;   // 2 B/texel: R16F                        // :111
```

The write pattern fixes the layout of the data the shader reads from the two 3D textures:
**512 × 512 × 48 slices**, XZ at 4 B/texel (R16G16F), Y at 2 B/texel (R16F), slice `s` carrying
phase offset `2π·s/48`. Six radix-8 stages (`FUN_141d15260`, butterfly `FUN_141d14d00` = a plain
float radix-8 with `DAT_14550d79c = 0.70710677` twiddles).

The shipped DDS headers agree on the geometry and not on the payload:

| file | size | header | payload |
|---|---|---|---|
| `waves_small_xz.dds` | 12,583,060 B | 512 × 512, depth **48**, mips 1, DX10 `dxgiFormat 96`, `resourceDimension 4` (TEXTURE3D), caps2 `0x200000` (VOLUME) | 12,582,912 B = 512·512·48·**1** |
| `waves_small_y.dds` | 12,583,060 B | identical | identical |

1 byte/texel matches `BC6H_SF16`'s block size but block formats are illegal on 3D textures, and it
does not match the RG16F/R16F volumes the CPU path writes. **The payload decode is UNKNOWN (§11.1).**
The build sheet therefore says: *generate* the 48 slices with the proven CPU formula (§10 step 7),
do not depend on the DDS bytes.

### 6.3 The compute chain, resource by resource

```
cbHeightMapInit (6 floats, §3.3)
        │
        ├─ InitWaveHeightMap  → FFT_WAVE_HEIGHTS0/1   (Phillips H0 + omega, water_ocean.fx:1032-1078)
        ├─ UpdateWaveSpectrumCS → Fft512Temp(SB)      (H0 → H(t) → Dx,Dy at +262144, +524288; :1084-1125)
        ├─ FftCS1/FftCS2 ×6   → Fft512Temp(SB) ping-pong (radix-8, :1129-1192)
        ├─ OceanFFTWrapUp     → FFT_LargeWaveDisplacement%d = float4(dx,dy,dz,1) (:1196-1212)
        ├─ OceanGradients     → FFT_GradientsTex0 = float4(gradient, 0, fold²)   (:852-892)
        └─ OceanGradients2    → FFT_GradientsTex1 (same, for the 2D map, :896-932)
```

Address offsets for the three interleaved outputs inside `Fft512Temp(SB)` are compile defines:
`ADDRESS_OFFSET_DX = 262144`, `ADDRESS_OFFSET_DY = 524288`, `IN_WIDTH = 516`, `OUT_WIDTH = 512`,
`ACTUAL_DIM = 512` (`ENGINE-WATER.md` §2.1, verified at `renderer.c:272370-272500`). Those are
**element** offsets into the 3 MB buffer — three 512² blocks of `uint`, exactly the
`3 << 20` byte allocation in §2.2. `OceanSim_H0(SB)` / `OceanSim_Ht(SB)` / `OceanSim_Omega(SB)` are
the separate H0 and omega buffers the spectrum pass reads.

---

## 7. Reflection and refraction — which targets, what resolution

| target | content | size / format | proof |
|---|---|---|---|
| `RT_REFLECTION_MAP_COLOR` (RTT 5) | mirrored opaque scene colour, alpha = coverage | **backbuffer × `*(float*)(DAT_1462bc5e8+0xf0)`**, **3 mips**, `0x1b` = RGBA16F, flags 8 | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4463-4471` (`uStack_1c4 = *(undefined4 *)(lVar4 + 0xf0)`, `uStack_1d0 = 0x1b`, `uStack_1d8 = 3`) |
| `RT_REFLECTION_MAP_DEPTH` (RTT 5) | mirrored depth | same size, D32FS8 | `...:4484` |
| `RT_REFLECTION_MAP_TEMP` (RTT 14) | the 10-tap blurred colour | same descriptor, name swapped | `...:4535-4546` |
| refraction | **no separate target** — the pass reads the opaque **colour copy** with an offset UV | backbuffer | `water_ocean.fx:488` |

The reflection scale factor at `DAT_1462bc5e8+0xf0` is a runtime float whose value is **NOT FOUND**
(§11.2) — no shipped config file carries it.

The blur kernel is fully specified and must be reproduced exactly (`water_reflection.fx:56-92`): 10
taps at `(+1,0), (0,+1), (+1,+1), (0,−1), (0,−2), (0,−4), (0,−7), (0,−10), (+3,0), (−3,0)` texels,
plus a **+2 texel upward shift** (`:54`), RGB averaged over taps with `alpha >= 0.001` only, alpha
averaged over all 10 (`:91-92`).

---

## 8. The 64² sky scattering cube

* **Producer:** `FUN_141da2760`, renderer `0x0b` vtable slot 11; six faces, per-face 4×4 uploaded at
  `this+0x80..0xbc` (`renderer.c:267664`), target `*(DAT_1462bc710+0xb0)`, effect = `sky.fx`
  technique 0 (`FUN_141cdd150(*(param_1+0x28), 0)`, `renderer.c:267596`).
* **Descriptor:** 64×64, 6 slices, 3 mips, kind 5 = cube, `0x1b` = RGBA16F, flags `0x300`
  (`RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4268`), name `"RT_SKY_CUBEMAP"` (`:4294`).
* **Input:** only `cbScattering` (b2) plus `cbCamera` and `cMtxSkyCubeFace`. The pixel shader is

  ```hlsl
  void psSkyCubeMap(...) { output.Color.rgb = ComputeSkyAndSunColor(input.ViewDirectionWS); output.Color.a = 1.0; }  // sky.fx:97-101
  float3 ComputeSkyAndSunColor(in float3 normViewDirection) {                                                       // sky.fx:48-55
      float3 outColor = ComputeSkyColor(normalize(normViewDirection), float3(1.0,1.0,1.0), viewDotLight); }
  ```

  and `ComputeSkyColor` (`functions_scattering.fxh:49-52`) → `ComputeSkyColorHelper`
  (`:9-45`): zenith↔horizon lerp by `(1 - saturate((dir.y + cScatteringRelativeCameraHeight) *
  cScatteringCameraHeightFactor))^cScatteringHorizonFalloff`, times `0.5 + dirLight³(cDayNight.z +
  cDayNight.w*1.2)`, plus the sun lobe `cScatteringSunColor * saturate(dotOuter)^cScatteringSunFalloff`.
  **No clouds, no moon, no panorama** — clouds are re-added by the water itself
  (`water_ocean.fx:369-371`, `:375-401`).
* **Per-face matrices:** `vsSkyCubeMap` does `SpherePosOS = MUL(float4(normalize(cubePosOS),0), cMtxSkyCubeFace)`
  (`sky.fx:88`) and places the dome at `cProjDesc.y - 3.0` (`sky.fx:90`). The six matrices are
  written by the engine at `this+0x80..0xbc`; their values are **not** extracted (§11.5) — build
  standard cube-face view matrices with a 90° FOV, which is what the shader's math requires.
* **How the water samples it:** `SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, cLinearClampSampler,
  reflectedViewWS, roughness * 4.0)` (`water_ocean.fx:366`). `roughness ∈ [1, 2.25]`, so the LOD is
  always ≥ 4 and hardware clamps to mip 2 of a 3-mip cube → a 16²-per-face blur. That clamp is
  correct behaviour, not a bug.

---

## 9. What the viewer already has, and where it plugs in

| viewer value today | engine constant / use | action |
|---|---|---|
| `<Water><WaterColorDeep>` (`Water.cs:46-58`, `AmbientSettings.cs:33`) | `cWaterColorDeep`, `constants_water.fxh:19`; used at `water_ocean.fx:443` and `:449` | keep the value, **stop** writing it directly as the pixel colour; it is the *base* colour multiplied by night/shadow (`:449`) |
| `<Water><WaterColorShallow>` (`AmbientSettings.cs:34`) | `cWaterColorShallow`, `constants_water.fxh:21`; used in `:444` (shallow colour) and `:517` (absorption exponent) | **currently parsed but unused** — it must feed both places |
| `<Water><ViewDepth>` (`AmbientSettings.cs:35`) | `cWaterViewDepth`, `constants.fxh:173`; `viewDepthRange = cWaterViewDepth * (1 - 0.85*info.r)` `water_ocean.fx:454` | feed `cbPerFrame`; this is the single most visible constant (it sets opacity via `:501`, `:504`) |
| `<Water><Absorption>` (`AmbientSettings.cs:36`) | `cAbsorption`, `constants.fxh:170`; `:445`, `:517` | feed `cbPerFrame` |
| the flat quad at `y = 0` (`Dx12Viewer.cs:974-988`) | the ocean patch geometry, vertex = `float2 PositionOS : SV_Position` (`water_ocean.fx:50-53`) | replace the 12-byte `POSITION : R32G32B32_Float` stream (`Dx12Viewer.cs:826-829`) with a `R32G32_Float` xz grid; `cMtxOceanLocal/World` place it |
| `y = 0` as "sea level" | `PosWS.y` in `:157`, `:550`, `:680` | correct: the engine's ocean is at y = 0 and the shader uses `PosWS.y` as wave height above it |
| the terrain depth buffer (`D32_Float`, `Dx12Viewer.cs:819`) | `cDepthBufferCopy` (`:469`) and `cColorBufferCopy` (`:488`, `:686`) | must be **copied** before the water draws (step 1 of §10); the water samples the copy, not the live target |
| water plane extent (one grid width of margin, `Water.cs:69-78`) | patches are unbounded (cascade vector) | keep the margin, but drive it from a patch quadtree (step 8) rather than a fixed rectangle |
| no `<WaveAmplitude>`/`<WaveChoppiness>`/`<WaveSize>`/`<WindDamping>`/`<WaveSeed>` | `cbHeightMapInit` | **not needed**: §3.3 shows all six values are code literals, not ambient values |

---

## 10. (d) DX12 implementation checklist

Order matters: each step is testable before the next one lands.

**Step 1 — the two copies.** Create `cColorBufferCopy` (same format as the main target) and
`cDepthBufferCopy` (`R32_Float` to match `Dx12Viewer.cs:819`). After the opaque pass, `CopyResource`
both. Evidence: `water_ocean.fx:469`, `:488`, `:686` sample them; the pass IO declares
`defaultColorCopy` / `defaultDepthCopy`.

**Step 2 — LDR scale.** If the main target stays `B8G8R8A8_UNorm` (`Dx12Viewer.cs:818`, `:840` —
note: **B8G8R8A8**, not R8G8B8A8), then every `DecompressLDR` sample must be multiplied by 4 and the
final colour divided by 4, i.e. `CompressLDR` (`functions.fxh:86-101`). Simplest correct fix: make the
main target `R16G16B16A16_Float` and let `CompressLDR`/`DecompressLDR` be no-ops.

**Step 3 — `cbWater`.** The field list, in order (`constants_water.fxh:16-24`): `float4
cWaterCausticsOffset; float3 cWaterColorDeep; float cWaterPad0; float3 cWaterColorShallow; float
cWaterPad1; float2 cWaterInfoCoord;` — 56 bytes of fields, so a 64-byte cbuffer. Feed
`cWaterInfoCoord = 1.0f / gridSize` (the `WaterInfos` grid is `terrainGrid / 2` per side, measured
from the shipped `rd3d.data`).

**Step 4 — the water info / flow textures.** Upload `WaterInfos` and `WaterFlow` from `rd3d.data`
(schema `…Rd3d.xml:76-81`) as two 2D textures at the shipped 64²-per-128-unit resolution. The int16 →
4-channel conversion is still **UNKNOWN** (`ENGINE-WATER.md` §8.1): until it is recovered, fill
`r` (depth) from the decoded int16, set `g`/`b`/`a` to 0 **and print
`RenderOmission  cWaterInfoMap channels g,b,a (WaterInfos int16 decode not recovered)`**.

**Step 5 — the sky cube.** 64×64×6, 3 mips, `R16G16B16A16_Float`, `RTV` per face per mip.
`ComputeSkyColor` per direction (`functions_scattering.fxh:9-52`), 6 faces with standard cube-face
view matrices at 90° FOV. Generate mips (3 levels). Fill `cbScattering` (b2) from the ambient
`<Atmosphere>` block. Nothing else samples this target.

**Step 6 — the planar reflection.** Half-resolution (or `settings+0xf0` when found) RGBA16F colour +
D32FS8 depth; mirror `cMtxViewProj` about y = 0 and render the opaque scene with the mirrored
`cMtxViewProjTex` (`constants.fxh:235` explains why `cMtxViewProjUnmirrored` exists). Then the
`water_reflection.fx` 10-tap blur with the +2-texel upward shift (§7) into a second target. Sample
the **blurred** one and label the choice (`ENGINE-WATER.md` §8.5).

**Step 7a — the small-wave 3D maps** (512×512×48, the ones that carry the close-range detail). Two
options, in order of fidelity:
1. **Shipped** (what the engine renders with): load `waves_small_xz.dds` / `waves_small_y.dds`,
   create two 3D textures `512×512×48` as `R16G16_Float` / `R16_Float`, sample at
   `float3(uv, cWaveTime)`. The payload decode is UNKNOWN (§11.1) — if it fails, fall back to 2 and
   print `RenderOmission  waves_small_xz/y.dds payload (dxgiFormat 96 vs 1 B/texel, not decoded)`.
2. **Generate** with the engine's own CPU path: 6 radix-8 stages (`FUN_141d15260` /
   `FUN_141d14d00`), phase `2π·slice/48`, pack `x,z` as two f16 and `y` as one f16 per texel
   (`d_141d16f00.c:24-116`). Fully decompiled, needs no GPU compute.

**Step 7b — the large-wave map and the two gradient maps** (needed whichever 7a option is taken).
GPU compute, all 512²: `InitWaveHeightMap` → `UpdateWaveSpectrum` → 6 radix-8 stages →
`OceanFFTWrapUp` (writes `float4(dx,dy,dz,1)`), then `OceanGradients` and `OceanGradients2`
(write `float4(gradient, 0, fold²)`). Parameters from §3.3, stage table from §3.7, dispatch sizes
from §6.1.

**Step 8 — the patch geometry.** Build a camera-centred quadtree of patches; each patch is a regular
grid of xz vertices (`R32G32_Float`, `SV_Position`), drawn with per-patch
`cMtxOceanLocal`/`cMtxOceanWorld`/`cUVScale`/`cUVOffset` and the patch rect. LOD stepping uses
`DAT_14550dbec = 4.0` per level, `PATCH_BLEND_BEGIN/END = 35/320` for the perlin blend
(`water_ocean.fx:135-136`). The engine draws one indirect draw per patch (`FUN_141d1aa10`,
`dump:3754-3765`); a direct draw per patch is equivalent. Grid resolution is UNKNOWN (§11.3).

**Step 9 — the surface shader.** Port `vsWaterFFT` (`:83-226`) then `psWaterFFT` (`:230-832`)
verbatim, in the §4 sampling order. Keep these exactly as written or the look diverges:
`fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)` (`:346-347`),
`maxMipMapLevels = 4.0` (`:353`), `min(0.9, reflectionMap.a * planarReflection)` (`:415`),
`refractionLerpFac = |viewDepth|^0.2` (`:504`), `output.a = 1` (`:692`).

**Step 10 — omissions.** Every constant in §3.2 that says NOT FOUND, plus the §11 items, must be
printed once per run as `RenderOmission  <constant> (<why>)` and fed the neutral value 0 / 1 /
identity. Do not tune them.

---

## 11. (e) UNKNOWN — what is not recovered, and the smallest honest approximation

1. **`waves_small_xz.dds` / `waves_small_y.dds` payload encoding.** Header: 512×512, depth 48,
   1 mip, DX10 `dxgiFormat 96`, `resourceDimension 4`, caps2 `0x200000`; payload 12,582,912 B
   (1 B/texel). 1 B/texel matches BC6H's block size, which is illegal on a 3D texture, and does not
   match the RG16F/R16F volumes `FUN_141d16f00` writes (4 B and 2 B/texel).
   *Approximation:* generate the 48 slices with the CPU formula (§10 step 7a.2).
   *Omission text:* `RenderOmission  waves_small_xz/y.dds payload (dxgiFormat 96 vs 1 B/texel, not decoded)`.
2. **Reflection RT scale** `*(float*)(DAT_1462bc5e8+0xf0)`. Read at
   `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4463`, value not found in any shipped config.
   *Approximation:* 0.5 of the backbuffer.
   *Omission text:* `RenderOmission  water reflection scale (DAT_1462bc5e8+0xf0) not recovered; using 0.5`.
3. **Ocean patch grid resolution** (vertices per patch) and the cascade/quadtree node count. The
   engine's per-patch data is `{x, y, size, level}` (`renderer.c:462840-463112`) and the level count
   is `*(int*)(watermgr+0x1fc)` (`:463091`); the mesh tessellation is not in the captured blocks.
   *Approximation:* a fixed 32×32-vertex patch grid, LOD factor 4.0.
   *Omission text:* `RenderOmission  ocean patch tessellation (per-patch grid resolution not recovered)`.
4. **`cbOceanFFT` field-by-field assignment.** The pass uploads one 0x9c-byte block from `+0x88`
   (`dump:3989-3990`); only `cWaveTime` (`+0x110`, `dump:3905-3908`), `cUVBase` (`+0x108/+0x10c`,
   `dump:3903-3904`) and the matrix (`+0x118..0x120`, `dump:3966-3969`) are pinned to an offset.
   `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cTexelLengthX2` have **no** recovered value.
   *Approximation:* neutral values (1.0 for scale terms, 0 for `cGridLen`), each printed.
5. **The six sky-cube face matrices** written at `this+0x80..0xbc` (`renderer.c:267664`). Values not
   extracted. *Approximation:* standard cube-face matrices, 90° FOV.
6. **`cWaterQuality`.** A 0..1 quality scalar (`constants.fxh:205`) that gates the polluted-water
   lerps (`water_ocean.fx:443-445`) and the fresnel exponent (`:347`). No shipped file found.
   *Approximation:* 1.0 (= the non-polluted, low-fresnel-exponent branch), printed.
7. **`WaterInfos` int16 → 4 float channels.** Still open from `ENGINE-WATER.md` §8.1; this document
   adds nothing. The map is at 2 world units per cell over a 128-unit island, and that stair-step is
   the data, not a bug.
8. **`cWaterFoamMap`'s authored content.** The file is now proven (`foam01.psd`,
   `renderer.c` `FUN_141ec3510`), but `water_ocean.fx:654` documents which channel is which pattern
   only as `r`/`g`/`b`/`a` with no names. Keep the shader's own channel arithmetic; do not
   re-author.
9. **`OceanWaveHeightsDownsample` / `Blur_1` / `Blur_2` chain (`water_ocean.fx:963-1027`).** It is
   drawn by `FUN_141d1cbe0` with technique 0 of `water_effects.fx` (`DAT_1462bc658+0x38`) into
   `cWaveHeightsFFT` (`RenderTarget = R16F`, `:1321/1335/1349`). `water_ocean.fx` never samples the
   result (it only reads `cFFTLargeWavesStaging` at `:966` and its own target at `:1019`), and the
   consumer is not in the captured blocks. The viewer may skip the chain, and must then print
   `RenderOmission  wave-height downsample/blur chain (consumer not recovered)`.

---

## 12. Corrections to `docs\anno1800\engine\ENGINE-WATER.md`

1. **The backbuffer is `B8G8R8A8_UNorm`, not `R8G8B8A8_UNorm`** (`Dx12Viewer.cs:818` and `:840`).
   The `CompressLDR`/×4 consequence in its §7C stands, but the format name does not.
2. **`cOceanPatchLength` is 4096.0, not `<WaveSize>` = 800.** It is the first literal of the FFT
   config block (`d_141d157b0.c:88`, `0x45800000`), and `<WaveSize>` is not read by the FFT path at
   all. Its §5.2 inference "`WaveSize → cOceanPatchLength`" is wrong, as is §8.7's
   "`cOceanPatchLength = WaveSize` is inferred".
3. **`cWaveSeed` comes from a code literal (`0xd`), not from the ambient XML.** The value 13 at
   `d_141ec2550.c:54` happens to equal `<WaveSeed>13</WaveSeed>` (`moderate_01.xml:79`); the code
   never reads the XML for it, and the uploaded value is `13 * 10 = 130` (`dump:2985`).
4. **The small-wave 3D maps are shipped textures, not runtime FFT output.** The §1 chain diagram
   and §2.2 of `ENGINE-WATER.md` present all five wave maps as outputs of the compute chain;
   `FUN_141d16800:61-80` shows the two 3D ones are `waves_small_xz.dds` / `waves_small_y.dds`, and
   the compute chain only produces the 2D large-wave map and the two gradient maps. The CPU FFT
   (`FUN_141d16f00`) exists for the readback/staging path, not for rendering.
5. **`cWaterFoamMap` is `foam01.psd`, not `foam_0.dds`.** Its §8.3 guessed `foam_0.dds`; the actual
   bind is `FUN_140051850(...,L"data/graphics/effects/water/foam01.psd")` followed by
   `FUN_14004f950(...,"cWaterFoamMap")` in `FUN_141ec3510`. (`data/graphics/effects/water/foam01_0.dds`,
   349,700 B, is the DDS the texture pipeline produces from it.)
6. **`caustics.dds` is loaded and bound** (`data/graphics/effects/water/caustics.dds`, 256×256 DXT5,
   9 mips — `RdaConsole list` + header read), even though the live `water_ocean.fx` computes caustics
   analytically (`functions_water.fxh:104-167`). The old `ComputeCaustics` that sampled the map is
   commented out (`:173-195`). Bind nothing for it; do not implement the map path.
