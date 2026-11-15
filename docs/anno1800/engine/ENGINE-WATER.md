# The engine's water pass — pass chain, targets, constants, and the viewer change

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-14 (mtime)
Supersedes: -        Superseded by: -

Scope: `Anno1800.exe` (base `0x140000000`) and the shipped shaders. Everything below is either
`file:line` in an extracted shipped file or `address — the line that proves it`. Inferred
statements are labelled **inferred**. Anything not established is in §8.

This is what `src\IslandEditor.Viewer\Environment\Water.cs` has to be replaced with. It also corrects three
statements in `docs\anno1800\reference\testings\RD3D-SHADOW-WATER.md` / `RD3D-RTT-DEFINITIONS.md` and confirms
the `cSkyRenderTarget` note in `docs\anno1800\process\SEQUENCE-FIRST.md` with the producer address (§6).

---

## 0.0 Corrections applied 2026-11-14 (capture re-measurement)

Source: `anno-editor-trunk\work\water\DEEPSEEK-ENGINE-WATER-CORRECTIONS.md`. Checked against **15
RenderDoc captures** of the shipped game (New World `anno1800_frame100367/12456/125265/136537/155420`,
`day_frame14099`, nine Old World `m01_frame*`) and the **shipped shader sources**. **No Ghidra run
was made for these corrections** — they rest on capture resource dumps, `events.jsonl`, pipeline
state and shipped `file:line`. Resource ids (547, 774, …) are from frame `anno1800_frame100367`
unless stated. Section B of the source file is **not** corrected here: those passages are only
labelled `UNVERIFIED (2026-11-14)` in the body, with the check they still need.

| # | old claim (this doc) | corrected statement | evidence |
|---:|---|---|---|
| 1 | the FFT produces `cSmallWaveDisplacementMapXZ/Y (3D)` | Small waves are not simulated. Both are **shipped** 48-slice BC6H 3D textures `waves_small_xz.dds` / `waves_small_y.dds`, indexed by `cWaveTime` as the third coordinate. The FFT produces only the large 2D map. | ocean draw binds vs t5/t6 = resources 1372/1352, BC6H 512²×48, byte-identical to the shipped files. `GetFFTWaveDisplacement` samples them with `float3(uv, cWaveTime)`. |
| 2 | "the five dispatches" of the FFT pass | The frame runs `csUpdateWaveSpectrum` (32×32), `csRadix008A_1` ×5 and `csRadix008A_2` ×1 (768×1×1 each, 128 threads), `csOceanFFTWrapUp` (16×16), `csOceanGradients` and `csOceanGradients2` (32×32), plus 5 `csGenerateMipsTex2D` per map (15). That makes the maps 6 mips. `InitWaveHeightMap` does not run in any captured frame. | 100367 events 9668-9793 |
| 3 | `FUN_141d14860` issues "the indirect instanced draw of the ocean surface from a GPU-written draw-args buffer" | The ocean surface is **161 direct `DrawIndexedInstanced` calls, 1 instance each**. Each has its own `cbOceanFFTPerCall` (patch scale/translation, `cUVBase`, `cLocalEye`). That is a CPU quadtree of 8-128 m patches on one shared 129×129 vertex grid. | 100367 `events.jsonl`, pipelines 1975/1978 |
| 4 | layers 0/1 of `FUN_141d1aa10` are "the two wave-map sets (small/large patch)" | The two groups are **techniques 0/1**: `WaterFFT_TriStrip` (146 strips, back cull, pipeline 1975) and `WaterFFT_TriList` (15 seam lists, no cull, pipeline 1978). They use the same shaders and textures. Only the topology and cull differ. | technique order in water_ocean.fx; pipeline state diff |
| 5 | the sky cube is drawn "six times, one per face" | Each frame has **5** `cbSkyCube` draws into the cube (100367 events 7704/7712/7720/7728/7736), and the count is 5 in all 15 captures. The 64², 3-mip, RGBA16F description is correct. | `events.jsonl`, `rt: [567]` |
| 6 | the reflection pass renders "model / prop / terrain / cloth / particle" / "terrain/props" | In the captures **only terrain** is drawn into the planar map (100367: 109 `vsTerrain`/`psTerrain#3` draws with mirrored cull). No model, prop or particle draw targets 774. | 100367 events 16102-16656 |
| 7 | the reflection is "at half res", then "the 10-tap offset blur into a second target" | Map 774 is **3840×2160 = the main target size** (scale 1.0 in that capture) and has 3 mips. `psWaterReflection` runs twice (6-index draws into 776 with no depth, `cMipMapLevel` 0.0 then 1.0). Each result is `CopyTextureRegion`'d back into **774 mips 1 and 2**. The ocean samples 774, not 776. | events 16669/16673/16681/16685; ocean ps t9 = 774 |
| 8 | which of index 5 / 14 the ocean samples is unproven, so "sample the blurred target" | It is settled. `cReflectionColorMap` = 774 (the colour/depth pair, 3 mips) and `cReflectionDepthMap` = 775. The TEMP target is only scratch space for building the mips. | as above |
| 9 | WaterInfos/WaterFlow are "64×64", uploaded with `cWaterInfoCoord = 1/GridWorldX` (island) | The grid is world/2 m per island (64×64 only for a 128 m island). The GPU map is a **session-wide** RGBA8 texture at 2 m (1184² for a 2368 m session) with every island's block placed at its session cell. `cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048). | ocean vs t8/t9 = 178038/178037; `cbWater.cWaterInfoCoord` captured |
| 10 | the int16 → 4-channel conversion is unknown | It is a byte reinterpretation. Each cell is 4 bytes = RGBA8: b0 depth, b1 coast, b2 beach/cliff, b3 static foam. "-1 0" over open sea is bytes (255, 255, 0, 0), which is what the session map holds there. The island block is byte-identical in the GPU map on 147,426 of 147,456 cells. WaterFlow: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0. | 100367 texture 178037 vs colony01_c_01 `WaterInfos`; 300-island corpus decode |
| 11 | `cWaterFoamMap` is probably `foam_0.dds`, BC7 1024², 11 mips | The bound texture is **`foam01_0.dds`, BC7 512², 10 mips** (ocean ps t14, resource 1371). | OCEAN-DRAW-INPUTS bindings |
| 12 | the shipped value of `cWaterColorDeep`/`Shallow` is the raw XML triple | The GPU gets the XML colour raised **^2.2** (caribic: XML (0.0784, 0.2275, 0.3961) → `cbWater` (0.003697, 0.038473, 0.130352)). The same holds for Moderate_01 in m01. | `cbWater` captured |
| 13 | `cOceanPatchLength = WaveSize` (800), `WindStrength → cWaveWindSpeed`, `cWaveAmplitude = 0.25`, `cWaveSeed = 13`, `cWaveMinSize = ?` | Fitted from the captured H0 buffer: `cOceanPatchLength = 4096` (constant), **`cWaveWindSpeed = WaveSize`** (850 caribic), `cWaveAmplitude = WaveAmplitude × 1e-8` (literal `0x14550d410` = 1.0e-8), `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed × 10` (130), `cWaveMinSize = 1000`. `WindStrength` goes to `cbPerFrame.cWindStrength`, which is dynamic (1.154 captured vs 1.111) and is **not read** by the ocean shaders. | H0 inversion: seed match 100 % of 117,601 cells, Phillips log-residual σ 0.0006 |
| 14 | `cGridLen`, `cDisplacementScale`, `cWaterQuality` etc. have no value and must stay omissions | Captured, and equal in all 15 captures: `cUVScale 0.0625`, `cUVOffset 1/1024`, `cGridLen 0.125`, `cDisplacementScale 1/256`, `cTexelLengthX2 16`, `cPerlinAmplitude (35,39,46)`, `cPerlinOctave (0.45,0.23,1.09)`, `cPerlinGradient (2,2.2,2.6)`, `cPerlinSize 2.6`. `cChoppyScale = WaveChoppiness` (1.4 New World, 1.6 Old World). `cWaterQuality = 1.0`. | `cbOceanFFT`/`cbPerFrame` of 15 captures |
| 15 | water-effects cb `0x14550f130` = `{96, 96, 2304, 1/96}` | Captured `cParticleMapSettings` = **(96, 96, 9216, 0.0104167)**. 9216 = 96², and each WaterEffectsRender draw has 9216 instances. | 100367 `water.jsonl`; events 19381/19383/19385 |
| 16 | the water surface is "a grid centred on the camera" | It is a quadtree of 8, 16, 32, 64 and 128 m patches (scales 0.125-2). All patches share one 129×129 VB, and index sets supply the full and edge-dropped strips and the 288/570-index seams. Patch size P is used at about [8P, 16P) eye distance (measured). Patches that are entirely dry are culled. | `cbOceanFFTPerCall` of 161/163/315 draws |
| 17 | `displacement = (small3D·(1−depth·0.7) + large2D·depth)·cDisplacementScale` | The small waves are also scaled **×0.8** before the mix. | `functions_water.fxh:76-77` |
| 18 | the TEMP target has 3 mips (line 207) / "index 5 has 3 mips", implying 14 does not | The doc contradicted itself. Only 774 (index 5) is shown to carry 3 mips. | — |

---

## 0. How the files were obtained (reproducible)

The documented method is the sequence tool, and it works:

```powershell
$sc   = "src\IslandEditor.Sequence\bin\x64\Release\net10.0\SequenceCore.exe"
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"

& $sc --find    $game "shaders/fx/water"          # 6 files, sizes listed
& $sc --extract $game "data/shaders/fx/water_ocean.fx"                 "$env:TEMP\w\water_ocean.fx"
& $sc --extract $game "data/shaders/include/functions_water.fxh"       "$env:TEMP\w\functions_water.fxh"
& $sc --extract $game "data/shaders/include/constants_water.fxh"       "$env:TEMP\w\constants_water.fxh"
& $sc --extract $game "data/shaders/fx/water_physical_waves.fx"        "$env:TEMP\w\water_physical_waves.fx"
& $sc --extract $game "data/shaders/fx/water_reflection.fx"            "$env:TEMP\w\water_reflection.fx"
& $sc --extract $game "data/shaders/fx/sky.fx"                         "$env:TEMP\w\sky.fx"
& $sc --extract $game "data/shaders/include"                           "$env:TEMP\w"   # 67 includes
& $sc --extract $game "data/shaders/fx"                                "$env:TEMP\w"   # 89 effects
```

* `--find` is `Program.cs:354-368`, `--extract` is `Program.cs:333-353`.
* Verified output: `data/shaders/fx/water_ocean.fx` = **57,960 B**; `functions_water.fxh` =
  **16,693 B**; `constants_water.fxh` = **2,775 B**. `RdaConsole.exe extract` returns the same
  bytes (`tools\RdaConsole\README.md`).
* No game file is copied into the repo (`docs\anno1800\reference\testings\README.md`: extracted files go to
  `%TEMP%`).

Line numbers below are the extracted file's line numbers. `water_ocean.fx` is 1,401 lines.

---

## 1. The chain at a glance

```
ambient XML <Water>            CAmbientSettings +0xb2c..+0xb6c      cbPerFrame / cbWater / cbOceanFFT
        |                              (141c70b20)                        |
        v                                                                  v
pass 0x12  Water FFT simulation  141d1a1b0   water_ocean.fx t7,t8,t11   fftH0, fftOmega, fftHt, fftDxyz,
        |                                                                 fftLargeWaveDisplCompute
        |-> 141d185b0 (x2)        water_ocean.fx t2,t3 (gradients)        fftGradients0/1
        v
   cSmallWaveDisplacementMapXZ/Y = SHIPPED 48-slice BC6H 3D textures
   (waves_small_xz.dds / waves_small_y.dds, indexed by cWaveTime),
   cLargeWaveDisplacementMap (the only FFT-produced wave map),
   cSmallWaveGradientMap, cLargeWaveGradientMap, cWaveHeightsFFT (R16F)
   (corrected 2026-11-14; previously: FFT produced the 3D small-wave maps)

pass 8     Reflection  141c394e0 / 141c394f0 / 141c39500 / 141c39530 / 141c39540
        |  mirrored terrain only (109 draws in 100367; corrected 2026-11-14;
        |  previously: mirrored model / prop / terrain / cloth / particle)
        v  RTT_REFLECTION  = RT_REFLECTION_MAP_COLOR + RT_REFLECTION_MAP_DEPTH
           water_reflection.fx tWaterReflection -> RTT_WATER_REFLECTION = RT_REFLECTION_MAP_TEMP

"Sky (after opaque)"  phase 0x02, 141dc2670   sky.fx t2 SkyBoxAtmosphere   (the visible dome)
renderer 0x0b slot 11 141da2760               sky.fx t0 SkyCubeMap  x5     RTT_SKY_CUBEMAP
        |                                     (5 faces drawn per frame, all 15 captures;
        |                                      6-slice cube. corrected 2026-11-14;
        |                                      previously: drawn six times, one per face)
        |                                                                 (64x64x6, 3 mips, RGBA16F)
        v
pass 0x10  Ocean water rendering  141d1a460 -> 141d1aa10 (2 techniques (strips, seam lists) x N patches; corrected 2026-11-14, previously: "x2 layers x N cascades")
           water_ocean.fx t0 WaterFFT_TriStrip / t1 WaterFFT_TriList      RTT_DEFAULT

pass 0x03  Render Water Effects  141d1ba30   water_effects.fx t7          RTT_DEFAULT
```

Every water pass is registered by the engine, not by the shader file: the pass-IO table for
`0x10` (records 84-100, `docs\anno1800\reference\testings\RD3D-TARGETS.md:383-399`) lists `defaultColorCopy`,
`defaultDepthCopy`, `shadowMapDepth`, `shadowInfo`, `fftLargeWaveDisplRead`,
`fftLargeWaveDisplCompute`, `fftGradients0/1`, `physWavesNext`, `physWavesNorm`, `waterReflect`,
**`skyCubeMap`** (`:394`), `waveHeights0/1`, `defaultColor`, `defaultDepth`, `waveHeightsStaging`
(`RD3D-SHADERS.md:326`).

**UNVERIFIED (2026-11-14):** the 16-name pass-IO table of `0x10` above. How to check: the ocean
draws bind no wave-height target, and `psOceanWaveHeightsDownsample` appears in only 4 captures,
reading the fresh wrap-up slot — check the table in the exe.

---

## 2. Producer side: the three renderers

### 2.1 Renderer `0x08` — water (`DAT_1462bc658`, vtable `0x1451fb800`, 0xe8 B)

| off | content | proof |
|---:|---|---|
| `+0x28` | `data/shaders/fx/water_ocean.fx` | `renderer.c:272498` (`FUN_140051850(...,L"data/shaders/fx/water_ocean.fx")` inside `FUN_141daa620`); `RD3D-SHADOW-WATER.md:467` |
| `+0x30` | `data/shaders/include/constants_water.fxh` | `renderer.c:272256` |
| `+0x38` | `data/shaders/fx/water_effects.fx` | `renderer.c:272274` |
| `+0x40` | simulation clock, `+0x40 += dt_s * 0.1` | `141daa5b0` (`RD3D-SHADOW-WATER.md:82`) |

The 16 defines the engine emits when compiling `water_ocean.fx` (`FUN_141daa620`, verified line by
line at `renderer.c:272370-272500`): `CS_BLOCK_SIZE_X/Y = 16`, `COHERENCY_GRANULARITY = 128`,
`FFT_MAP_SIZE = 512.0` (`DAT_14550ded0`), `FFT_MAP_SIZE_DIV = 256.0` (`DAT_14550de70`),
`ACTUAL_DIM = 512` (`DAT_1451fc260`), `IN_WIDTH = 516` (`DAT_1451fb7d4`), `OUT_WIDTH = 512`
(`DAT_1451fb7d0`), `OUT_HEIGHT = 512` (`DAT_1451fb7cc`), `ADDRESS_OFFSET_DX = 262144`
(`DAT_1451fb7c8`), `ADDRESS_OFFSET_DY = 524288` (`DAT_1451fb8a0`), `PATCH_BLEND_BEGIN = 35.0`
(`DAT_14550dd64`), `PATCH_BLEND_END = 320.0` (`DAT_14550de88`), `FFT_WRAPUP_THREAD_GROUPS = 32`,
`FFT_GRADIENTS_THREAD_GROUPS = 16`, and `PHYSICAL_WAVES_ENABLED` **only if**
`DAT_1462bc5e8+0xf5 != 0` (`renderer.c:272474`).

**UNVERIFIED (2026-11-14):** the `+0x28/+0x30/+0x38/+0x40` layout above and all 16 compile defines
with their `DAT_` addresses. How to check: Ghidra `FUN_141daa620` — read each define string and its
source literal. Only these are confirmed: CS_BLOCK 16, COHERENCY 128, WRAPUP 32, GRADIENTS 16 (DXBC
`dcl_thread_group`), PATCH_BLEND 35/320 (DXBC literals), ACTUAL_DIM 512 and IN_WIDTH 516 (H0 buffer
513×516), and the `+0x40` clock (`0x141daa5da` ÷1000, `0x141daa5e2` ×0.1).

**UNVERIFIED (2026-11-14):** `PHYSICAL_WAVES_ENABLED` being set only by `settings+0xf5`. How to
check: `csPhysicalWaves` runs in 14/15 captures (all with an ocean), so the flag was on in every
capture; check the store to `+0xf5` against the graphics option.

### 2.2 Pass `0x12` — the FFT simulation, `141d1a1b0`

```c
gates: this+0x10, this+0x128, this+0x150, weather(*(DAT_1462bc740+8)+0x90),
       waterfx(+0x151), renderer+0x90
sim = *(DAT_1462bc748 + 0x4680);                       // the FFT object
if (cascadeVector non-empty) FUN_141d18260(sim, waterfx, ...);
n = BeginTechnique(waterfx, 0xb);
SetSRV(this+0x70, *(sim + 0x180 + sim[0x19c]*8), 0);   // per-cascade displacement target
SetSRV(this+0x60, *(sim + 0x20218), 3);                // spectrum buffer
for each pass: Dispatch(0x10, 0x10, 1);                // 512x512 (numthreads 32x32)
FUN_141d185b0(sim, 1, waterfx, ...);                   // technique (1^1)+2 = 2
FUN_141d185b0(sim, 0, waterfx, ...);                   // technique (0^1)+2 = 3
```

(`RD3D-SHADOW-WATER-DECOMPILED.txt:2851-2930`; technique numbers read at the `FUN_141cdd150`
call sites `...:2884` (0xb), `...:3017` (7), `...:3044` (8), `...:3089` (`(side^1)+2`).)

**UNVERIFIED (2026-11-14):** the gate lists and the SetSRV wrapper offsets of `141d1a1b0` (above)
and `141d1a460` (§2.3). How to check: decompile those functions; map the wrappers to resources with
RenderDoc `GetUsage` on 774/775 and the weather volume.

**Technique index = file order in `water_ocean.fx`**, so the technique selection is:

| exe technique | shader technique | file:line | numthreads | dispatch |
|---:|---|---|---|---|
| `0x0b` = 11 | `OceanFFTWrapUp` | `water_ocean.fx:1393-1399` | `FFT_WRAPUP_THREAD_GROUPS`² = 32² | 16×16 = 512² |
| 2 | `OceanGradients` | `:1303-1309` | `FFT_GRADIENTS_THREAD_GROUPS`² = 16² | 32×32 = 512² |
| 3 | `OceanGradients2` | `:1311-1317` | 16² | 32×32 = 512² |
| 7 | `InitWaveHeightMap` | `:1361-1367` | `CS_BLOCK_SIZE_X/Y` = 16² | declared; **never dispatched in a capture** |
| 8 | `UpdateWaveSpectrumCS` | `:1369-1375` | 16² | 32×32 = 512² |

That table is not the frame's dispatch list. A captured frame runs **about two dozen** compute
dispatches: `csUpdateWaveSpectrum` (32×32), `csRadix008A_1` ×5 and `csRadix008A_2` ×1 (768×1×1,
128 threads), `csOceanFFTWrapUp` (16×16), `csOceanGradients` and `csOceanGradients2` (32×32), plus
5 `csGenerateMipsTex2D` per map (15), which makes the wave maps 6 mips. `InitWaveHeightMap` (technique
7) never runs in a captured frame. (corrected 2026-11-14; previously: "the five dispatches" of the FFT
pass) — 100367 events 9668-9793.

`FUN_141d18260` binds `sim+0x8080/+0x8082/+0x8084/+0x8086` (the four wave maps) to the SRV
wrappers `+0x40/+0x48/+0x50/+0x58`, runs t7 (only while `sim+0x1a` is set, then clears it) and
t8, then calls `FUN_141d14860`. That call is **not** an indirect draw from a GPU-written draw-args
buffer: the capture shows **161 direct `DrawIndexedInstanced` calls, one instance each**, every one
with its own `cbOceanFFTPerCall` (patch scale/translation, `cUVBase`, `cLocalEye`) — a CPU quadtree
of 8-128 m patches over one shared 129×129 grid (`RD3D-SHADOW-WATER-DECOMPILED.txt:2937-3065`).
(corrected 2026-11-14; previously: indirect instanced draw from a GPU draw-args buffer) — 100367
`events.jsonl`, pipelines 1975/1978.

What the FFT actually computes, from the shader:

* `csInitWaveHeightMap` *(technique 7 — never dispatched in a captured frame; §2.2)* — Phillips
  spectrum, `K.y = (-512/2 + x) * (2π / cOceanPatchLength)`
  (`water_ocean.fx:1050-1051`), `phil = sqrt(Phillips(K, windDir, v, a, dirDepend, minWaveSize))`
  (`:1053`, `Phillips` at `functions_water.fxh:330-350`), Gaussian pair packed as two f16 in one
  uint (`:1057-1061`, `PackFloat16_2` at `:845-848`), and `omega = sqrt(g·|K|)` with
  `GRAV_ACCEL = 981.0` cm/s² (`:1077`, `constants_water.fxh:11`).
* `csUpdateWaveSpectrum` — `H(t)` from `H0(k)`, `H0(-k)` and `sincos(omega·t / 0.13)`
  (`:1094-1099`), then `Dx(t), Dy(t)` (`:1116-1123`) written at
  `out_index`, `+ADDRESS_OFFSET_DX`, `+ADDRESS_OFFSET_DY`.
* `csRadix008A_1/2` — the radix-8 butterflies (`:1129-1192`, `FFT_forward_8` /
  `TWIDDLE_8` at `functions_water.fxh:400-437`).
* `csOceanFFTWrapUp` — sign correction `cos(π(m1+m2))`, `dx/dy/dz` scaled by `cChoppyScale`,
  output `float4(dx, dy, dz, 1)` into `cDstDataTex` (`:1196-1212`).
* `csOceanGradients` / `csOceanGradients2` — finite differences of the 3D small-wave maps
  (`:870-877`) resp. the 2D large-wave map (`:914-917`); `gradient = -(dy/dx, dy/dz)`
  (`:880`), Jacobian `J` (`:883-885`), `fold = max(1-J, 0)`, output
  `float4(gradient, 0, fold²)` (`:891`) — i.e. `.rg` = normal gradient, `.a` = foam/fold mask.

### 2.3 Pass `0x10` — the ocean surface, `141d1a460`

```c
gates: thumbnail-mode != 4, weather+0x90, cascadeVector count != 0, waterfx+0x151,
       watermgr+0x4670 / +0x4678 / +0x98, this+0x78, this+0x10, weather+0x60,
       renderer+0x48, renderer+0x90
SetSRV(this+0x28, *(watermgr+0xc8 + 0x08), 0);   // reflection colour
SetSRV(this+0x30, *(watermgr+0xc8 + 0x48), 1);   // reflection depth
SetSRV(this+0x18, *(weather+0x90 + 0x60), 0);    // weather volume
SetSRV(this+0x20, *(weather+0xc0 + 0x08), 0);
SetSRV(this+0x38, watermgr+0x98, 0);
... debug branch: per-cascade FFT displacement, indirect draw, ctx->vtbl[0x150]
bind cbWater (watermgr+0x4670->vtbl[0x50]), cbWaterReflection (watermgr+0x4678->vtbl[0x50])
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 0);   // layer 0
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 1);   // layer 1
```

(`RD3D-SHADOW-WATER-DECOMPILED.txt:3141-3312`.) `FUN_141d1aa10` walks the cascade vector
(stride `0x24`), computes the entry once (`FUN_141ec76d0`) if `+0x10 == -1` and `[5..7]` are
`-NaN`, uploads per-cascade constants at `this+0x88..+0x120` (patch rect, `pfVar1[2]/(settings+0xfc >> level)`,
UV scale/offset, clock `renderer+0x40`, and a 4×4 built by `FUN_141fb2000`), and draws with
`ctx->vtbl[0xa8]`. Layer 0 uses cascade field `[1]`, layer 1 uses field `[4]`
(`...:3783-3793`). The two groups are **techniques 0/1**, not two wave-map sets: technique 0
`WaterFFT_TriStrip` draws 146 strips with back-face culling (pipeline 1975), technique 1
`WaterFFT_TriList` draws 15 seam lists with no culling (pipeline 1978). They use the same shaders
and textures; only the topology and the cull differ. (corrected 2026-11-14; previously: the two
wave-map sets (small/large patch)) — technique order in `water_ocean.fx`; pipeline state diff.

### 2.4 Producer of `cSkyRenderTarget` — `RTT_SKY_CUBEMAP`

| fact | proof |
|---|---|
| created at `FUN_141eae440` (vtable slot 3 of `manager[0x1d]`), stored at `param_1+0xb0` | `RD3D-VTABLES.md:1353`; `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4244-4300` |
| descriptor: 64×64, **6 slices**, **3 mips**, kind 5 = cube, colour EFormat `0x1b`, flags `0x300` | `...:4246-4268`: `uStack_e8=0x40, uStack_e4=0x40, uStack_dc=6, uStack_d8=3, uStack_d4=5, uStack_d0=0x1b, uStack_c8=0x300` |
| name `"RT_SKY_CUBEMAP"` at `:4294`, `FUN_141ebe620(..., 0xb)` at `:4304` | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4294-4304` |
| `DAT_1462bc710` is that object | `FUN_141c3dd70` case `0x1d`: `DAT_1462bc710 = puVar6` (`renderer.c:38607`), vtable `0x145206d78` |
| the cube is drawn **5 faces per frame**, not 6 | `FUN_141da2760` loops over 5 faces in every capture (100367 events 7704/7712/7720/7728/7736); per-face 4×4 at `this+0x80..0xbc` uploaded as 0x40 B (`renderer.c:267664`), render target `*(DAT_1462bc710+0xb0)` (`renderer.c:267586`). Why 5 and not the declared 6 slices is UNVERIFIED (2026-11-14) — see the note under this table. (corrected 2026-11-14; previously: six times, one per face) | `events.jsonl`, `rt: [567]` |
| effect = `sky.fx` **technique 0** | `FUN_141cdd150(*(param_1+0x28), 0)` (`renderer.c:267596`); `sky.fx:268-283` = `technique SkyCubeMap { RenderTarget = RTT_SKY_CUBEMAP; … }` |
| pass 0 → `psSkyCubeMap`, which writes **only scattering** | `sky.fx:100-105` (`psSkyCubeMap` = `ComputeSkyAndSunColor` = `ComputeSkyColor`, `sky.fx:53-60`); pass 1 → flat grey `sky.fx:107-111` |
| `RTT_SKY_CUBEMAP` is the only cube RT in the 29-entry table | `RD3D-RTT-DEFINITIONS.md:167` vs. the rest of §4 |
| the visible sky is a *different* technique | `FUN_141dc2670` = registered "Sky (after opaque)" (phase 2) uses `BeginTechnique(effect, 2)` = `SkyBoxAtmosphere` (`renderer.c:289515`; `sky.fx:307-320`) |

`sky.fx` `psSkyBox` mixes `atmosphereColor` with `skyBoxColor * 2.0` (cloud box) — that is why the
cube (pass 0) has "the scattering, only" and the water shader re-adds clouds itself
(`water_ocean.fx:365-371`).

**UNVERIFIED (2026-11-14):** "Sky (after opaque)" `141dc2670` using technique 2, and renderer
`0x0b` slot 11 being the cube's only producer. How to check: technique 2 = `SkyBoxAtmosphere`
matches the shader file order; confirm the call sites in Ghidra, then explain why the capture shows
**5** faces (a skipped −Y face?): decode the per-face 4×4 in `cbSkyCube` of events 7704-7736.

**UNVERIFIED (2026-11-14):** the cube flags `0x300` and the TEMP descriptor being the colour
descriptor. How to check: the RenderDoc resource description of 567 and 776 (mips, flags).

---

## 3. Targets and formats

EFormat ids → DXGI: `0x1b` = 27 = `R16G16B16A16_FLOAT` (DXGI 10), `3` = `D32_FLOAT_S8X24_UINT`,
`0x1d` = 29 = `R32G32B32A32_FLOAT`, `0x12` = 18 = `R16_FLOAT`
(`docs\anno1800\reference\testings\RD3D-TARGETS.md:158-185`, `AGENT-CODEC.md:66-90`).

| engine name (`DefineAllRenderPassIO`) | `RTT_*` | resource name | format / size | proof |
|---|---|---|---|---|
| `skyCubeMap` | 11 `RTT_SKY_CUBEMAP` | `RT_SKY_CUBEMAP` | **64×64, 6 faces, 3 mips, R16G16B16A16F**, flags `0x300` | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4304`; independently `RD3D-RTT-DEFINITIONS.md:205` |
| `waterReflect` | 14 `RTT_WATER_REFLECTION` | `RT_REFLECTION_MAP_TEMP` | same create descriptor as the colour slice — only the name string is replaced before the create (backbuffer × `settings+0xf0`, R16G16B16A16F). **Scratch only:** the captures show it receiving two 6-index blur draws whose results are copied back into colour mips 1 and 2; only index 5 (774) is shown to carry 3 mips. (corrected 2026-11-14; previously: TEMP has 3 mips like the colour target) | `...:4535-4546`; events 16669-16685 |
| — | 5 `RTT_REFLECTION` | `RT_REFLECTION_MAP_COLOR` + `RT_REFLECTION_MAP_DEPTH` | colour: backbuffer × `settings+0xf0` (captured at **full res**, scale 1.0), **3 mips**, R16G16B16A16F, flags 8; depth: D32FS8 | `...:4440-4520` (`uStack_1d0=0x1b`, `uStack_1d8=3`, `uStack_15c=3`); events 16102-16656 |
| `defaultColorCopy` | — | — | copy of the main colour target (declared by the pass IO, `a=0,b=0x15`); `DecompressLDR` applies ×4 when `HDR_ENABLED` is off (`functions.fxh:86-101`) — **UNVERIFIED (2026-11-14)**: check the `HDR_ENABLED` define in the captured `psWaterFFT` DXBC (×4 / ×0.25); the main target 616 is RGBA16F | `RD3D-TARGETS.md:383,114` |
| `defaultDepthCopy` | 8 `RTT_DEFAULT_DEPTH_COPY` | `RT_DEFAULT_DEPTH_COPY` | depth copy | `RD3D-RTT-DEFINITIONS.md:164` |
| `waveHeights0/1` | — | dynamic | **`RenderTarget = R16F`** — the three wave-height techniques declare their target by *EFormat name*, not by RTT (`RD3D-FXO-SCHEMA.md:346`) | `water_ocean.fx:1321,1335,1349` |
| `fftH0`, `fftOmega` | — | — | structured buffer, packed `float16×2` per uint | `water_ocean.fx:1061`; `constants_water.fxh:86-89` |
| `fftLargeWaveDisplCompute` → `fftLargeWaveDisplRead` | — | `cLargeWaveDisplacementMap` | `RWTexture2D<float4>` → `Texture2D` | `water_ocean.fx:891,931`; `constants.fxh:296` |
| `fftGradients0/1` | — | `cSmallWaveGradientMap` / `cLargeWaveGradientMap` | `float4(gradient, 0, fold²)` | `water_ocean.fx:891,931`; `constants.fxh:297-298` |
| `physWavesCur/Next/Norm` | 12/13 | `RT_PHYSICAL_WAVES_0/1` | `RWTexture2D<float4>` | `water_physical_waves.fx:14-15`; `RD3D-RTT-DEFINITIONS.md:168-169` (name pairing inferred, `RD3D-TARGETS.md:656`) |
| `waterReflect`/`tmpWaterReflect` (phase 8) | — | — | pass-8 render/read targets | `RD3D-TARGETS.md:72-73` |
| `shadowMapDepth` | 4 `RTT_SHADOW` | `RT_SHADOW_DEPTH` | depth | `RD3D-RTT-DEFINITIONS.md:160` |

`cReflectionColorMap` / `cReflectionDepthMap` are the two slices of `watermgr+0xc8`
(`watermgr+0xc8+0x08`, `+0xc8+0x48`, bound in `FUN_141d1a460`), and `watermgr+0xc8` is set in
`FUN_141ec3b70` to the texture that is also stored as `manager[0x59]` = **RTT index 5**
(`RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4520`).

**CONFIRMED (2026-11-14): the large-wave map is a 3-slot ring.** The wrap-up target rotates over
resources **548 / 546 / 547 by frame `mod 3`**. The ocean reads the slot written **two frames
earlier**, while the CPU staging downsample reads the fresh one. Evidence: 15 RenderDoc captures —
`fftLargeWaveDisplCompute`/`fftLargeWaveDisplRead` resolve to 548, 546 or 547 according to the frame
index, and the ocean's bound slot is never the one written in the same frame. No Ghidra run was made
for this fact.

---

## 4. The pixel shader, formula by formula (`psWaterFFT`, `water_ocean.fx:230-832`)

### 4.1 Water info and flow (vertex side)

`GetWaterInfos` = one texel of `cWaterInfoMap` at `positionWS.xz * cWaterInfoCoord`
(`functions_water.fxh:45-52`), documented channel use at `functions_water.fxh:47-50`:
`r` depth, `g` coast waves, `b` beach-vs-cliff, `a` static foam.
`GetWaterFlow` = `cWaterFlowMap` at the same UV (`functions_water.fxh:56-63`): `rg` direction,
`b` distance from coast, `a` unused.

The vertex shader averages depth over 5 taps at ±25 units (`water_ocean.fx:96-105`), multiplies it
by `(1 - blurredVisibility)` so buildings kill large waves (`:108-113`), then re-derives depth from
`cUnderwaterHeightMap.r` and blends back with the blurred island mask `.b` (`:117-125`).

Grid: the island document's `WaterInfos`/`WaterFlow` are `2 × int16` per cell, `-1 0` over open
water (`docs\anno1800\reference\testings\APPDATA-FINDINGS.md:65,74-75`), read from `rd3d.data`
under `WaterInfos/{width,height,map}`
(`src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`), with
`width == height == terrainGrid / 2` measured from the shipped `rd3d.data`. Over a 128-unit island
that is 64×64, i.e. **2 world units per cell** — the source of the old tree's 1–2 unit stair-steps
(`docs\anno1800\process\SEQUENCE-FIRST.md`, "Water — the blocky patches"). **64×64 is only the 128 m
island case.** The GPU map the shader actually samples is session-wide, one RGBA8 texel per 2 m
(1184² for a 2368 m session), with every island's block placed at its session cell, and
`cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048), not `1/GridWorldX`. (corrected 2026-11-14;
previously: WaterInfos are 64×64 with cWaterInfoCoord = 1/GridWorldX) — ocean vs t8/t9 =
178038/178037; `cbWater.cWaterInfoCoord` captured.

### 4.2 Displacement and normals

```
uvCoords        = posLocal.xz * cUVScale + cUVOffset                        :129
displacement    = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)           :148
                = (small3D * 0.8 * (1 - depth*0.7) + large2D * depth) * cDisplacementScale
                                                                            functions_water.fxh:67-82
                (the small 3D term is additionally scaled ×0.8 at :76-77;
                 corrected 2026-11-14; previously: the small term was unscaled)
displacement    = lerp(float3(0, perlin, 0), displacement, blendFactor)     :151
blendFactor     = saturate((320 - dist2D) / (320 - 35))^4                   :135-136
perlin          = 3 octaves of cPerlinNoiseTex.w * cPerlinAmplitude         :139-143
shallowFac      = lerp(1, saturate(0.25 + (y - terrainHeight)*0.5), info.b) :157
posLocal.xyz   += displacement * shallowFac²                                :160
```

```
gradientSmall   = cSmallWaveGradientMap   (auto mip)                        :248
gradientLarge   = cLargeWaveGradientMap   (auto mip)                        :249
gradient        = lerp(small, large, waterDepth)                            :251
grad            = lerp(perlinGradient, gradient.xy, blendFactor)            :264-268
grad           *= 0.5 + |info.r|^0.1 * 0.5                                  :269
normal          = normalize(float3(grad.x, cTexelLengthX2*(1+roughnessNoise), grad.y))
                                                                            :282
detailNormalFac = LinearStep(0.1, 1, (1 - saturate(dist/96))^2.5)           :286-287
normal          = normalize(normal + microbumpNormal * detailNormalFac)     :308
```

`roughnessNoise` needs the flow field and the physical-wave turbulence
(`:272-279`), so it is 0 without `PHYSICAL_WAVES_ENABLED`.

### 4.3 Reflection — the part the old tree got wrong

```
pixelToCamWS      = normalize(cCamPosition - PosWS)                          :339
reflectedViewWS   = reflect(-pixelToCamWS, normal)                           :340
fresnel0 = 0.2, fresnelPower = lerp(50.0, 3.5, cWaterQuality)                :346-347
fresnelFactor     = lerp(fresnel0, 1, (1 - saturate(N·V))^fresnelPower)      functions.fxh:283-294
roughness         = 1.0 + roughnessNoise * 1.25                              :352
maxMipMapLevels   = 4.0                                                      :353
reflectionSky     = SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, LinearClamp,
                                          reflectedViewWS, roughness*4.0)    :366
reflectionSkyBox  = ComputeSkyBoxColor(reflectedViewWS, max(2, roughness*4)) * cloudBrightness
                                                                            :363-369
reflectionSky.rgb = lerp(reflectionSky.rgb, reflectionSkyBox.rgb, reflectionSkyBox.a)
                                                                            :371
reflectionSky     = lerp(reflectionSky, cloudColor, finalCloudMask * 0.25)   :400
```

`cSkyRenderTarget` is a **cube** whose every texel is `ComputeSkyColor` of that direction — no
clouds, no moon, no panorama (`sky.fx:100-105`). The clouds come from
`cCloudBoxSparse`/`cCloudBoxDense` (`functions_sky.fxh:34-42`), the night sky from
`cSkyBoxNight` (`functions_sky.fxh:57-62`).

**The cube has 3 mips.** `roughness * 4.0` is in `[4, 9]`, so the LOD is always clamped to the last
mip: the sky reflection the water sees is a 16×16-per-face blur. That is a property of the shipped
data, not a viewer choice.

**UNVERIFIED (2026-11-14):** that `roughness*4` really lies in `[4, 9]`. How to check: the lower
bound of 4 holds (roughness ≥ 1); the upper bound depends on the range of `roughnessNoise` — get it
with PixelHistory/DebugPixel on an ocean pixel. Under either bound the LOD clamps to mip 2.

Planar reflection then overrides it where the wave slope allows:

```
PositionReflectTS = MUL(float4(PosWS.x, -max(0, PosWS.y), PosWS.z, 1), cMtxViewProjTex).xyw
                                                                            :202
reflectionCoord   = PositionReflectTS.xy/z + normal.xz * reflectionOffsetFactor
                                                                            :404-406
reflectionDepth   = SAMPLEDEPTH(cReflectionDepthMap, …)                      :407
reflectionMap     = DecompressLDR(SAMPLETEXTURE2D_LOD(cReflectionColorMap, …, roughness))
                                                                            :411
planarReflection  = |normal.y|^(1 + roughness*32)                            :414
reflectionMapAlpha= min(0.9, reflectionMap.a * planarReflection)             :415
reflectionMapAlpha*= reflectHorizonFactor * 0.4 + 0.6                        :423-425
reflectionColor   = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)   :427
```

`cMtxViewProjUnmirrored` exists for exactly this pass: "Same as `cMtxViewProj`, but not mirrored
during the ocean reflection render pass" (`constants.fxh:235`) — the reflection render mirrors the
view-projection.

### 4.4 Refraction, depth, absorption

```
shadowFinal     = saturate(psShadow2Obj(8, 10, PosWS, 0, Position.xy))       :434-437
baseWaterColorDeep    = lerp(POLLUTED_WATER_DEEP_COLOR,    cWaterColorDeep,    cWaterQuality)
baseWaterColorShallow = lerp(POLLUTED_WATER_SHALLOW_COLOR, cWaterColorShallow, cWaterQuality)
baseAbsorption        = lerp(POLLUTED_WATER_ABSORPTION=10, cAbsorption,        cWaterQuality)
                                                                            :443-445
waterColor = baseWaterColorDeep * (0.5 + nightFactor*0.5) * (0.55 + shadow*0.45)
waterColor.g *= 1.25 - 0.25 * roughness                                     :449-450
nightFactor = clamp(cDayNight.x², 0.2, 1.0)                                  :245

viewDepthRange  = cWaterViewDepth  * (1 - 0.85 * info.r)                     :454
lightDepthRange = cWaterLightDepth * (1 - 0.55 * info.r)                     :455

sceneDepthPS  = min(0.999999, SAMPLEDEPTH(cDepthBufferCopy, …, sceneCoords))  :469
scenePositionWS = MUL(MUL(float4(PositionPS.xy, sceneDepthPS, 1), cMtxProjInv)/w,
                      cMtxViewInv).xyz                                       :471-474
refractionCoord = RENDERTARGETCOORDS2D(positionTS
                  + normal.xz * reflectionOffsetFactor * 0.4
                    * saturate(PosWS.y - scenePositionWS.y))                 :477
if (refractionDepth < PositionPS.z) refractionCoord = sceneCoords            :482-486
refractionColor = max(0, DecompressLDR(SAMPLETEXTURE2D_LOD(cColorBufferCopy, …, 0)))
                                                                            :488-489

sceneDepthWS   = length(refractionPositionVS.xyz)                            :495
waterDepthWS   = distToPixelWS                                               :496
refractionHeight = refractionPositionWS.y - PosWS.y                          :499
viewDepth      = saturate((sceneDepthWS - waterDepthWS) / viewDepthRange)    :501
lightDepth     = saturate((refractionHeight / cLgtDirection.y) / lightDepthRange)
                                                                            :502
refractionLerpFac = |viewDepth|^0.2                                          :504

caustics    = dot(refractionColor.rgb, 1) * cScatteringSunColor
              * CalculateWaterCausticIntensity(...) * (0.3 + 0.7*shadow)
              * cCausticsIntensity                                           :513
absorption  = |1 - lightDepth|^(max(0.01, 2 - baseWaterColorShallow*2) * baseAbsorption)
                                                                            :517
refractionColor.rgb = (refractionColor.rgb + caustics) * absorption          :519
waterColor.rgb = lerp(refractionColor.rgb, waterColor.rgb, refractionLerpFac) :521
waterColor = lerp(waterColor, reflectionColor.rgb, fresnelFactor*(0.6+shadow*0.4))
                                                                            :528
```

So the **opacity** the old tree measured is `|viewDepth|^0.2` (`:504`) with
`viewDepthRange = cWaterViewDepth * (1 - 0.85·info.r)` (`:454`) — the same formula, now with the
shipped value that feeds it (`moderate_01.xml:80` = 12.0 → `CAmbientSettings+0xb44`; the copy into
the cbuffer is §8.2).

`CalculateWaterCausticIntensity` (`functions_water.fxh:104-167`) traces 3×3 refracted rays with a
fixed light direction `normalize(float3(1, 0.07, 0))` (`:127`), a `dot^600` lobe (`:156`), and
fades with `50/(50+distance)` (`:161`) and `saturate(-terrainY)` (`:164`).

### 4.5 Double-refracted light (the crest glow)

`water_ocean.fx:530-582`: `scatterFactor` from wave height `saturate(y*0.25+0.25)`
(`:550`), the angle between the camera→light plane and the view (`:553`), `(1 - dot(L,n))^8`
(`:556`), crests from `gradient.a` (`:561`), distance fade `100/(100+d)` (`:565`), ×`0.1+0.9·flow.b`
(`:569`), ×`cDayNight.z*0.95+0.05` (`:572`), ×0.5 (`:575`), added as `float3(0.1, 0.8, 0.6)`
(`:581`).

### 4.6 Foam

```
isThereFoam  = info.a                                    (+ waveFoam + physicalFoam^1.5)   :586-590
foamTexCoords= PosWS2.xz * 0.18                                                           :596
flowIntensity= sin(t*0.5) * |1 - saturate(flow.b)|³ * (2 + info.b)                        :606
flowDir      = normalize(flow.rg*2-1) * min(0.03, |flow.rg*2-1|) * flowIntensity          :609-612
fakeDisplace = lerp(WaveDisplace.xz, 0, WaveDisplace.w)                                   :614
foamFine     = cWaterFoamMap @ (foamTexCoords + flowDir + fakeDisplace*0.0007)             :617
foamCoarse   = cWaterFoamMap @ (foamTexCoords*0.7 + flowDir + fakeDisplace*0.0005) * 0.8   :618
foamColor    = GetWaterFakeLightingColor(shadowFinal, nightFactor)                        :621
waterColor   = lerp(waterColor, foamColor, saturate(finalFoam))                           :648
paintedFoam  = |lerp(fine.b, lerp(fine.g, fine.r, animNoise), info.a²) * info.a*2.5
                * animNoise2|²                                                            :654
waterColor   = lerp(waterColor, foamColor, saturate(paintedFoam))                         :658
```

`GetWaterFakeLightingColor` (`functions_water.fxh:199-207`) is
`lerp(ambient*night, lerp(luma(total), total, 0.8), shadow*night)` with
`ambient = cLgtAmbient*0.2`, `total = ambient + cLgtDiffuse` — warm sun-lit light, never white.

`cWaterFoamMap` is one texture whose four channels are four different foam patterns
(`constants.fxh:299`). The bound file is **`data/graphics/effects/water/foam01_0.dds`** (BC7,
512×512, 10 mips; ocean ps t14, resource 1371). (corrected 2026-11-14; previously: probably
foam_0.dds, BC7 1024², 11 mips) — OCEAN-DRAW-INPUTS bindings. `foam_0.dds` is not the bound texture.

### 4.7 Specular, transparency, aerial perspective

```
specIntensity = saturate(dot(reflectedViewWS, GetWaterSunDirectionWS()))                  :665-666
waterColor += specColor * specSoft*0.1 + specColor * specHard*4.0    (^350 / ^4000)       :668-673
transparency  = saturate((PosWS.y - scenePositionWS.y)
                * (2 + min(30, info.r²*20 + (1-info.b)*20)))                              :680
transparency  = saturate(transparency + step(1, scenePositionWS.y))                        :683
waterColor    = lerp(colorBuffer.rgb, waterColor, transparency)                           :689
output.a = 1                                                                              :692
ApplyUndiscovered(rgb, PosWS)                                                             :695
ApplyScattering(rgb, Extinction, Inscattering, PosWS)                                     :702
output.Color = CompressLDR(output.Color)                                                  :831
```

`ComputeScattering`/`ApplyScattering` are `functions_scattering.fxh:60-83` and `:99-128`;
`GetWaterSunDirectionWS` is `functions_water.fxh:442-463` (a fake fixed direction when
`cLgtCamBoundActive`, else `-normalize(cLgtDirectionUncapped + cLgtDirection*0.5)`).

---

### 4.8 The horizon: geometry is right, the atmospheric terms are not shipped values

Measured 2026-11-13 (DX12 480×270, `colony01_l_06_river_01`, `--scene-time 100 --no-props`):

* **The sea reaches the horizon.** `WaterVS` (`src\IslandEditor.Viewer\Shaders\Water.hlsl:193-197`)
  centres the quad on the camera and scales it by `waterEdge.z` = the camera far plane
  ("the sea has no edge"), so there is no geometric horizon gap.
* **The shipped water adds aerial perspective and ours did not.** `water_ocean.fx:702` runs
  `ApplyScattering(rgb, Extinction, Inscattering, PosWS)` after the foam and before `CompressLDR`
  (`:831`), `functions_scattering.fxh:60-83` / `:99-128`. Our water applied scattering only to the
  *reflected sky* (`ComputeSkyColorHelper`, `Water.hlsl:258-291`), never to the surface.
* **Porting it changes nothing, and the reason is upstream.** The term was implemented (per-pixel
  `ComputeScattering` + `ApplyScattering`, register lanes `[2].w` intensity, `[5].xyz` falloff,
  `[5].w` start, `[6].x` factor) and A/B tested in two framings — island view and a 3000 m
  open-sea view — with the shader cache cleared for each arm. **Both arms produced identical
  frames** (MD5 `FE7B70BB…` and `40C6FE72…`), so the term is a no-op with the constants the viewer
  supplies. That is expected: the viewer already reports
  `RO-ATMOSPHERE  atmosphere: cScatteringFactor - no producer of cbScattering+0x60 was located`, and
  `cScatteringIntensity = (1 - state+0x7f0 * sky+0x138) * intensity`, `cScatteringStart/Factor = f(state+…)`
  are **INFERRED viewer values, not shipped ones** (`SkyAtmosphere.Report.cs`). The change was
  reverted, and the tree is back to the verified frame.
* **Consequence for the queue:** the game's horizon haze cannot be reproduced by porting the shader
  alone. It needs the real producers of `cbScattering+0x60` (`cScatteringFactor`), the start and the
  intensity — a Ghidra item on the ambient/atmosphere block, not a shader item. Until those are
  recovered, the water's distance fade stays `RO-ATMOSPHERE`.

Ghidra note for whoever takes it: the report says no producer of `cbScattering+0x60` was located;
`0x141c6e030` stores `CAmbientSettings+0x…` into the block, so start there and follow the stores into
the 28-dword region.

**UNVERIFIED (2026-11-14), appended after §4.8 so the section above stays untouched:** that
`0x141c6e030` stores into the `cbScattering` block. How to check: Ghidra — follow the stores; this is
not part of the capture evidence. (§4.8's own A/B results are viewer measurements, out of scope for
the capture re-measurement.)

## 5. Constants: XML → struct → GPU

### 5.1 The shipped block

`data/config/engine/ambientsettings/local/moderate_01.xml` (3,008 B), extracted and read:

| line | XML | engine field (`CAmbientSettings`) |
|---:|---|---|
| 74 | `<WindStrength>1.111000</>` | `+0xb2c` |
| 75 | `<Water><WaveAmplitude>0.250000</>` | `+0xb30` |
| 76 | `<WaveChoppiness>1.600000</>` | `+0xb34` |
| 77 | `<WaveSize>800.000000</>` | `+0xb38` |
| 78 | `<WindDamping>0.500000</>` | `+0xb3c` |
| 79 | `<WaveSeed>13</>` | `+0xb40` (int) |
| 80 | `<ViewDepth>12.000000</>` | `+0xb44` |
| 81 | `<LightDepth>10.000000</>` | `+0xb48` |
| 82 | `<Absorption>3.500000</>` | `+0xb4c` |
| 83 | `<CausticsIntensity>1.000000</>` | `+0xb50` |
| 84-87 | `<WaterColorDeep><x>0.054902</><y>0.160784</><z>0.270588</>` | `+0xb54` (float3) |
| 88-91 | `<WaterColorShallow><x>0.000000</><y>0.770000</><z>0.820000</>` | `+0xb60` (float3) |

The reader is `FUN_141c70b20` (name → offset deserialiser), offsets proven in
`docs\anno1800\reference\testings\RD3D-SHADOW-WATER.md:738-786`. In the shipped file `<Water>` spans lines
75-92 and closes at `:92`; `<WindStrength>` is its **sibling** at `:74`, so the struct adjacency
(`+0xb2c` next to `+0xb30`) does not by itself prove that `WindStrength` is a child of `<Water>` —
its element path is **not proven**. Read `WaveAmplitude`..`WaterColorShallow` from `<Water>` and
`WindStrength` from the ambient root.

### 5.2 Where they land

| shader constant | cbuffer | declared at | shipped value |
|---|---|---|---|
| `cWaterColorDeep` | `cbWater` | `constants_water.fxh:19` | XML ^2.2 — caribic (0.0784, 0.2275, 0.3961) → (0.003697, 0.038473, 0.130352); Moderate_01 confirmed in m01 (corrected 2026-11-14; previously: the raw XML triple) |
| `cWaterColorShallow` | `cbWater` | `constants_water.fxh:21` | XML ^2.2, same rule (Moderate_01 `(0, 0.77, 0.82)` before the power) |
| `cWaterInfoCoord` | `cbWater` | `constants_water.fxh:23` | 1/session size — see §4.1 |
| `cAbsorption`, `cCausticsIntensity`, `cWaterLightDepth`, `cWaterViewDepth` | `cbPerFrame` (b0) | `constants.fxh:170-173` | 3.5 / 1.0 / 10 / 12 |
| `cWaterQuality` | `cbPerFrame` (b0) | `constants.fxh:205` | 0..1 quality scalar |
| `cDayNight` | `cbPerFrame` (b0) | `constants.fxh:84` | time-of-day |
| `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed` | `cbHeightMapInit` | `constants_water.fxh:62-70` | 4096 (constant) / WaveAmplitude × 1e-8 / WaveSize 850 (caribic) / WindDamping / 1000 / WaveSeed × 10 = 130 (corrected 2026-11-14; previously: WaveSize 800 / 0.25 / WindStrength / WindDamping / ? / 13) |
| `cUVScale`, `cUVOffset`, `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cWaveTime` | `cbOceanFFT` | `constants_water.fxh:28-42` | 0.0625 / 1/1024 / WaveChoppiness (1.4 NW, 1.6 OW) / 0.125 / 1/256 / frame clock (`cTexelLengthX2 16` also captured). `cWaterQuality 1.0` (corrected 2026-11-14; previously: —, "no value") |
| `cMtxOceanLocal`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement`, `cLocalEye` | `cbOceanFFTPerCall` | `constants_water.fxh:44-51` | — |
| `cScatteringSunColor`, `cScatteringZenithColor`, … | `cbScattering` (b2) | `constants_scattering.fxh:17-33` | ambient `<Atmosphere>` |
| `cMtxViewProjTex`, `cMtxProjInv`, `cMtxViewInv`, `cProjDesc`, `cCamPosition` | `cbCamera` (b1) | `constants.fxh:212-235` | camera |

The exact assignment statements from `CAmbientSettings+0xb2c..` into `cbWater`/`cbOceanFFT` are
**still not located in the exe** (`RD3D-SHADOW-WATER.md:788-800`, §8), but the capture settles the
mapping by fitting the values: `cOceanPatchLength = 4096` (constant), `cWaveWindSpeed = WaveSize`,
`cWaveAmplitude = WaveAmplitude × 1e-8`, `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed
× 10`, `cWaveMinSize = 1000`. `WindStrength` does **not** feed the ocean: it goes to
`cbPerFrame.cWindStrength` and is unread by the water shaders. (corrected 2026-11-14; previously:
inferred naming with WaveSize → cOceanPatchLength) — H0 inversion: seed match 100 % of 117,601
cells, Phillips log-residual σ 0.0006.

**UNVERIFIED (2026-11-14):** the absolute offsets `CAmbientSettings+0xb2c..+0xb6c` in §5.1. How to
check: the *relative* layout is confirmed (our parser `FUN_141c713b6`: +0 WaveAmplitude … +0x24
Deep, +0x30 Shallow, the same order and spacing); confirm the absolute base in `FUN_141c70b20`.

### 5.3 Engine literals that shape the pass

| address | value | use |
|---|---|---|
| `DAT_14550ded0` | `512.0` | `FFT_MAP_SIZE` |
| `DAT_1451fb7c8/cc/d0/d4` | 262144 / 512 / 512 / 516 | FFT buffer address offsets and dims |
| `DAT_1451fb8a0` | 524288 | `ADDRESS_OFFSET_DY` |
| `DAT_14550dd64` / `DAT_14550de88` | 35.0 / 320.0 | perlin ↔ FFT patch blend band |
| `DAT_14550d580` | 0.1 | water clock scale (`renderer+0x40`) |
| `DAT_14550dde0` / `DAT_14550d4c0` | 96.0 / 1/96 | `PARTICLE_MAP_SIZE` (water effects) |
| `0x14550f130` | `{96, 96, 9216, 0.0104167}` | water-effects cb = `cParticleMapSettings`; 9216 = 96², one instance per draw (corrected 2026-11-14; previously: {96, 96, 2304, 1/96}) |
| `DAT_14550f350` | four floats | default descriptor `+0x4c..+0x5c` |
| `DAT_1462bc5e8+0xf0` | float | reflection RT resolution scale |
| `DAT_1462bc5e8+0xf5` | bool | `PHYSICAL_WAVES_ENABLED` |
| `DAT_1462bc5e8+0xf8` | int | physical-wave grid (dispatch = `(n+7)>>3`) |
| `DAT_1462bc5e8+0xfc` | uint | cascade LOD scale (shifted per level) |

(`RD3D-SHADOW-WATER.md:806-846`; `renderer.c:272370-272474`.)

**UNVERIFIED (2026-11-14):** the literals at `0x14550dde0/d4c0`, `0x14550f350` and
`settings+0xf0/0xf8/0xfc`. How to check: read the literals in Ghidra. The `+0xf8` dispatch
`(n+7)>>3` is consistent with the capture (256 groups → 2048² target).

---

## 6. Corrections to earlier notes

1. **`water_ocean.fx` technique `0x0b` is `OceanFFTWrapUp`, not "spectrum generation".**
   `RD3D-SHADOW-WATER.md:546-547` labels it "spectrum / initial-wave generation" and 16×16 groups as
   "256 threads"; the dispatch is 16 groups × 32 threads = 512² (`water_ocean.fx:1393-1399`,
   `:1196`), which matches the FFT map size exactly.
2. **Techniques 7 and 8 are `InitWaveHeightMap` and `UpdateWaveSpectrumCS`, not "the two ocean
   surface layers".** `RD3D-SHADOW-WATER.md:591-592`. The two surface layers are the two
   `FUN_141d1aa10(..., 0)` / `(..., 1)` calls in pass `0x10`.
3. **`RTT_WATER_REFLECTION` (index 14) is `RT_REFLECTION_MAP_TEMP`, not a "second instance of
   RT_REFLECTION_MAP_COLOR".** `RD3D-RTT-DEFINITIONS.md:170`; the name is set at
   `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4535` and passed to `FUN_141ebe620(..., 0xe)` at `:4545`.
   The color+depth pair is RTT index **5** (`:4520`, `plVar11[0x59]`).
4. **`cSkyRenderTarget` is not a panorama and not the ambient specular cube.** It is
   `RTT_SKY_CUBEMAP`: 64×64, 6 faces, 3 mips, R16G16B16A16F, written by `sky.fx` technique 0 with
   `psSkyCubeMap` = scattering only. The old tree's `SampleSkyReflection` (ambient specular
   panorama, `roughness = 1.0 + roughnessNoise*1.25`) sampled the wrong resource **and** the wrong
   content; the `docs\anno1800\process\SEQUENCE-FIRST.md` note about it is confirmed here with the producer address.

Still true from `docs\anno1800\process\SEQUENCE-FIRST.md`: the coast/beach wave trains live only in the
`PHYSICAL_WAVES_ENABLED` paths — now located exactly: the ocean's copy is inside a `/* */` block
(`water_ocean.fx:711-747`) and the live one is in the physical-wave compute shader
(`water_physical_waves.fx:206-253`), which is only loaded when `settings+0xf5` is set.

**UNVERIFIED (2026-11-14):** that the live coast trains are only in
`water_physical_waves.fx:206-253` and that the ocean's copy is commented out. How to check: read
those lines in the shipped shader; our catalog has it (`fx/water_physical_waves.fx.md`). The
`settings+0xf5` gate itself is also unchecked — `csPhysicalWaves` runs in 14/15 captures (all with
an ocean), so the flag was on in every capture; check the store to `+0xf5`.

---

## 7. The viewer change

Current state: `WaterPS` returns `pow(deepColor, 1/2.2)` with alpha 1 over a two-triangle quad at
`y = 0` (`src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs:113-126`, `:601-618`, `:1306-1315`), coloured from
`<Water><WaterColorDeep>` only (`src\IslandEditor.Viewer\Environment\Water.cs:46-58`). Backbuffer is
`R8G8B8A8_UNorm` (non-sRGB), so gamma is done in-shader.

The engine's water is not a quad with a colour; it is a displaced grid shaded from a colour copy, a
depth copy, a planar reflection and a scattering cube. The change, in dependency order:

**A. Data the viewer must read (no new rendering yet)**

1. `WaterInfos` and `WaterFlow` from `rd3d.data` — already schema'd
   (`IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`), the island grid being half
   the terrain grid per side as measured from the shipped document (2 m per cell). The game uploads
   a **session-wide** RGBA8 map at the same 2 m, with the island block at its session cell, and
   `cWaterInfoCoord = 1/session size` — not `1/GridWorldX` (`Terrain.cs:289-290` gives
   `GridWorldX`, which is the island, not the session). (corrected 2026-11-14; previously: upload
   with cWaterInfoCoord = 1/GridWorldX).
   **The 4 channels are a byte reinterpretation, not a conversion:** each cell's 4 bytes are RGBA8
   with b0 depth, b1 coast, b2 beach/cliff, b3 static foam; `-1 0` over open sea is
   (255, 255, 0, 0). WaterFlow: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0.
   No `RenderOmission` is needed for these channels any more. (corrected 2026-11-14; previously: the
   int16 → 4-channel conversion is not recovered, report g/b/a as an omission) — 100367 texture
   178037 vs colony01_c_01 `WaterInfos`; 300-island corpus decode.
2. The whole `<Water>` block, not just the colour: `ViewDepth`, `LightDepth`, `Absorption`,
   `CausticsIntensity`, `WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed`
   (`moderate_01.xml:75-91`, plus `WindStrength` from the ambient root at `:74`).
   `AmbientSettings.cs:78-81` already parses four of them; extend that record instead of the
   duplicate regex in `Water.cs`.
3. The sky cube inputs: `cScatteringZenithColor`, `cScatteringHorizonColor`,
   `cScatteringSunColor`, `cScattering*` falloffs from the ambient `<Atmosphere>` block
   (`constants_scattering.fxh:17-33`, offsets in `RD3D-SHADOW-WATER.md:738-786`).

**B. Passes to add, in this order**

| # | pass | replaces | evidence to follow |
|---:|---|---|---|
| 1 | opaque colour + depth copy | — | `defaultColorCopy` / `defaultDepthCopy` are read by the water (`water_ocean.fx:469,488,686`) |
| 2 | sky cube: 6-slice cube, 64×64, 3 mips, RGBA16F, `ComputeSkyColor` per direction (the capture draws 5 faces per frame — §2.4) | the ambient panorama sample | `sky.fx:268-283`, `:100-105`; descriptor at `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4304` |
| 3 | planar reflection: mirror `cMtxViewProj` about `y = 0`, draw **only terrain** (109 mirrored `vsTerrain`/`psTerrain#3` draws) into RGBA16F colour + D32FS8 depth at **full resolution** (3840×2160, scale 1.0, 3 mips); then `psWaterReflection` runs twice into the TEMP target and each result is copied back into colour mips 1 and 2 — the ocean samples the colour map (774), not the TEMP | — | `constants.fxh:235`; `water_reflection.fx:44-93`, `:106-118`; events 16669/16673/16681/16685 (corrected 2026-11-14; previously: terrain/props, half res, 10-tap blur into a second target) |
| 4 | FFT: 512² spectrum + radix-8 butterflies + wrap-up producing the 2D large-wave map and gradients; the 3D small-wave maps are **shipped textures**, not simulated | — | `water_ocean.fx:1032-1212`; dispatch sizes in §2.2; t5/t6 = 1372/1352 |
| 5 | water surface: a CPU quadtree of 8/16/32/64/128 m patches on one shared 129×129 VB (161 direct 1-instance draws; dry patches culled), `cOceanPatchLength = 4096`, perlin-blended beyond `PATCH_BLEND_END = 320`, displaced in the vertex shader | the flat quad | `water_ocean.fx:83-226`; `cbOceanFFTPerCall` of 161/163/315 draws (corrected 2026-11-14; previously: a grid centred on the camera with cOceanPatchLength = WaveSize 800) |
| 6 | water pixel shader: §4 in order | `WaterPS` | `water_ocean.fx:230-832` |

**C. Things that will bite, and what to do about them**

* **The 2-unit water-info stair-steps are the mask, not the mesh.** Keep the depth/wave mask at
  the shipped **2 m per cell** (the island grid is terrainGrid/2, 64×64 only at 128 m) and, if a
  smoother coast is wanted, mark it as a deliberate viewer deviation — do not "fix" it by resampling
  the terrain. (corrected 2026-11-14; previously: keep the shipped 64×64 resolution).
* **Fresnel drives almost everything.** `fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)`
  (`water_ocean.fx:346-347`) means a near-vertical view is mostly refraction and a grazing view is
  mostly reflection. The old tree's brown streaks disappeared when `fresnelFactor` was forced to 0 —
  with the real cube and the real `min(0.9, …)` alpha cap they should not appear, but the first
  thing to check if they do is the cube's content, not the fresnel.
* **3 mips on both the sky cube and the reflection colour map (774, the one the ocean samples).** The
  shader asks for LOD `roughness*4`
  ∈ `[4, 9]` on a 3-mip cube; hardware clamps to mip 2. Reproducing that clamp is correct.
* **`CompressLDR` is a no-op only when `HDR_ENABLED`.** If the viewer keeps an LDR main target,
  the water must multiply sampled colour copies by 4 (`functions.fxh:96-101`).
  **UNVERIFIED (2026-11-14):** the ×4 and the HDR no-op. How to check: the main target 616 is
  RGBA16F; check the `HDR_ENABLED` define in the captured `psWaterFFT` DXBC for the ×4 / ×0.25.
* **`output.a = 1`** (`water_ocean.fx:692`): the water writes opaque; transparency is baked into the
  colour by the `lerp` at `:689`. Do not use alpha blending for the surface.

**D. What stays an omission**

Every value that is neither in the island/session data nor among the captured constants must be
printed as `RenderOmission` on each run, per `AGENTS.md` — not tuned to look right. The examples
previously listed here are no longer omissions: `cUVScale 0.0625`, `cUVOffset 1/1024`, `cGridLen
0.125`, `cDisplacementScale 1/256`, `cTexelLengthX2 16`, `cPerlinAmplitude (35,39,46)`,
`cPerlinOctave (0.45,0.23,1.09)`, `cPerlinGradient (2,2.2,2.6)`, `cPerlinSize 2.6`,
`cWaterQuality 1.0` and `cParticleMapSettings (96,96,9216,0.0104167)` were read from the captured
cbuffers of 15 frames, and the water-info channels are a byte reinterpretation (§7.A.1). What
remains an omission is what the run genuinely cannot source: a missing island `WaterInfos` block,
and any constant outside the captured set. (corrected 2026-11-14; previously: cGridLen,
cDisplacementScale, cWaterQuality "have no value and must stay omissions") — `cbOceanFFT`/
`cbPerFrame` of 15 captures.

---

## 8. Not found / not proven

1. **Resolved 2026-11-14: `WaterInfos` (2 × int16) → `cWaterInfoMap` (4 channels) is a byte
   reinterpretation.** Each cell's 4 bytes are RGBA8: b0 depth, b1 coast, b2 beach/cliff, b3 static
   foam; `-1 0` over open sea is (255,255,0,0), and the island block matches the GPU map on
   147,426 of 147,456 cells. WaterFlow: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`,
   b3 = 0. (corrected 2026-11-14; previously: no function builds that texture, conversion unknown)
   — 100367 texture 178037 vs colony01_c_01 `WaterInfos`; 300-island corpus decode. The old corpus
   scan found no *builder* because there is no builder: the bytes are copied/placed as they are.
2. **The `CAmbientSettings+0xb2c..+0xb6c` → `cbWater`/`cbOceanFFT` copy.** Not located
   (same scan; also `RD3D-SHADOW-WATER.md:788-800`).
3. **Resolved 2026-11-14: `cWaterFoamMap` is `foam01_0.dds`, BC7 512², 10 mips** (ocean ps t14,
   resource 1371) — not `foam_0.dds` 1024²/11 mips. `constants.fxh:299` (four patterns in four
   channels) stands. (corrected 2026-11-14; previously: probably foam_0.dds, BC7 1024², 11 mips) —
   OCEAN-DRAW-INPUTS bindings.
4. **The wrapper → resource-name assignment for pass `0x10`.** The pass-IO table
   (`RD3D-TARGETS.md:383-399`) names 16 resources; `FUN_141d1a460` binds 5 wrappers
   (`this+0x18/+0x20/+0x28/+0x30/+0x38`) whose names are assigned at pass registration, which is
   not in the captured blocks. The five *values* are known (reflection colour, reflection depth,
   weather volume ×2, `watermgr+0x98`); only the name→wrapper mapping is open.
5. **Resolved: the ocean samples `RTT_REFLECTION` (5), not `RTT_WATER_REFLECTION` (14).**
   `cReflectionColorMap` is resource 774 (ocean ps t9) and `cReflectionDepthMap` is 775. The TEMP
   target 776 is scratch space: `psWaterReflection` writes it twice (`cMipMapLevel` 0.0 then 1.0)
   and each result is `CopyTextureRegion`'d back into 774 mips 1 and 2. Only 774 is shown to carry
   3 mips. (corrected 2026-11-14; previously: which handle receives is not proven, sample the blurred
   target) — events 16669/16673/16681/16685; ocean ps t9 = 774.
6. **`PHYSWAVES_THREAD_GROUPS_X/Y`.** `water_physical_waves.fx:34` uses them; the dispatch is
   `(settings+0xf8 + 7) >> 3` (`RD3D-SHADOW-WATER.md:674`), so both are 8 — **inferred**.
7. **Resolved 2026-11-14 for the values; the producing statements are still not located.**
   `cWaterQuality 1.0`, `cGridLen 0.125`, `cDisplacementScale 1/256` and `cOceanPatchLength 4096`
   are captured (constant in all 15 frames) and `cWaveWindSpeed = WaveSize`, `cWaveAmplitude =
   WaveAmplitude × 1e-8`, `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed × 10`,
   `cWaveMinSize = 1000` are fitted from the H0 buffer (seed match 100 % of 117,601 cells, Phillips
   log-residual σ 0.0006). `cOceanPatchLength = WaveSize` is **wrong**; the patch length is the
   constant 4096. (corrected 2026-11-14; previously: cOceanPatchLength = WaveSize is inferred from
   the spectrum) — `cbOceanFFT`/`cbPerFrame` of 15 captures.
8. **The caller of renderer `0x0b` slot 11** (`FUN_141da2760`, the cube render). It is a vtable
   slot (`0x1451fbe50 + 0x58`), so it is called indirectly; no direct call site is in the captured
   blocks. What is proven is what it does (5 faces drawn per frame, technique 0, into
   `DAT_1462bc710+0xb0`; corrected 2026-11-14; previously: six faces).
