# Ocean — the sea surface: pass chain, targets, constants, the pixel shader, the corrections

Game: 1800        Topic: water/ocean
Status: current
Sources: exe, captures, shipped files
Last verified: 2026-11-14
Supersedes: `anno1800/engine/ENGINE-WATER.md`, `anno1800/engine/ENGINE-WATER-IMPL.md`,
`anno1800/water/ENGINE-REFLECTION.md`, `anno1800/water/WATER-REFLECTION-MATH.md`,
`anno1800/water/WATER-REFLECTION-PLAN.md`, `anno1800/water/WATER-FFT-NORMAL-SCALE.md`,
`anno1800/engine/WATER-FFT-PORT.md`, `anno1800/engine/WATER-FFT-RESOURCES.md`,
`anno1800/water/WATER-COAST-BLOCKINESS.md`, and the ocean/weather part of
`anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md`

Scope: `Anno1800.exe` (base `0x140000000`) and the shipped shaders. Every claim below is either
`file:line` in an extracted shipped file, `address — the line that proves it`, or a capture
measurement. Inferred statements are labelled **INFERRED**; unproven ones are **UNVERIFIED (2026-11-14)**
with the check they still need. The open items are §12.

The ocean surface is not a quad with a colour. It is a **CPU quadtree of 161 displaced patches**, shaded
from a colour copy, a depth copy, a planar reflection, a 65 536-texel scattering cube and two gradient
maps — one of which is the only wave map the FFT still produces.

---

## 0.0 Corrections applied 2026-11-14 (capture re-measurement)

Source: `anno-editor-trunk\work\water\DEEPSEEK-ENGINE-WATER-CORRECTIONS.md`. Checked against **15
RenderDoc captures** of the shipped game (New World `anno1800_frame100367/12456/125265/136537/155420`,
`day_frame14099`, nine Old World `m01_frame*`) and the **shipped shader sources**. **No Ghidra run
was made for these corrections** — they rest on capture resource dumps, `events.jsonl`, pipeline
state and shipped `file:line`. Resource ids (547, 774, …) are from frame `anno1800_frame100367`
unless stated. Section B of the source file is **not** corrected here: those passages are only
labelled `UNVERIFIED (2026-11-14)` in the body, with the check they still need.

**This table overrides any older statement anywhere in this document, in its sources, or in any
document that cites them.** Where the body below carries a corrected fact it repeats the marker
`(corrected 2026-11-14)` next to it.

| # | old claim | corrected statement | evidence |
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

### 0.1 Corrections this document carries in from its other sources

Each is a statement elsewhere that a source in the `Supersedes` list corrects; the winning evidence is
named. None of them is upgraded.

| # | corrected statement | source of the correction | label |
|---:|---|---|---|
| C1 | `1e-8` is a spectrum-amplitude scale applied **once**, on the CPU, to `<WaveAmplitude>`: `0x141d1834b MULSS XMM0,[0x14550d410]` → `0x141d18353` = `cbHeightMapInit.cWaveAmplitude`. It is not a height scale and not applied twice. | `WATER-FFT-NORMAL-SCALE.md` §0.1, §1.3 (every multiply in the five compute functions accounted for) | CONFIRMED (instruction) |
| C2 | The two small-wave volumes are **BC6H_SF16** 512×512×48, 1 mip, 12,583,060 B each; payload = 12,582,912 B = 1 B/texel, which is BC6H's block size (16 B per 4×4). The earlier "1 B/texel does not match, decode UNKNOWN" reading is superseded. **UNVERIFIED (2026-11-14):** BC block formats are not a legal D3D texture format for a 3D texture, so the format the viewer actually creates for `Texture3D` needs `--debug-device` confirmation; the header and the payload arithmetic agree on BC6H_SF16. | `WATER-ANIMATION-SPEC-2026-11-12.md` §2.1 correction; `WATER-FFT-PORT.md` §3; engine-water-impl §11.1 superseded | CONFIRMED (header + byte count); format legality UNVERIFIED |
| C3 | `cOceanPatchLength` is **4096.0**, the first float of the FFT config block (`d_141d157b0.c:88`, `0x45800000`) — **not** `<WaveSize>`. `<WaveSize>` reaches the spectrum through `cWaveWindSpeed`. | engine-water-impl §12.2; `ANNO1800-WATER-CONSTANTS-TRACE.md` §1, §4b (same inference from a different project) | CONFIRMED (capture fit + literal) |
| C4 | `cWaveSeed` comes from a code literal `0xd` (13), not from the ambient XML; the value happens to equal `<WaveSeed>13</WaveSeed>` (`moderate_01.xml:79`). Uploaded as `13 × 10 = 130`. | engine-water-impl §12.3 (`d_141ec2550.c:54`, `dump:2985`) | CONFIRMED |
| C5 | `cbOceanFFT` is an **80-byte** block (72 B of fields); `cbOceanFFTPerCall` is **160 B** (156 B of fields). The `0x48` / `0x9c` figures quoted earlier are field bytes, not block sizes. `cWaterInfoDebugMode` sits at `+68` and is missing from the viewer's record. | `WATER-FFT-RESOURCES.md` §7.4, §5 (RDEF) | CONFIRMED (RDEF) |
| C6 | The radix thread count is **98,304** (786,432 elements / 8), 768 groups of 128 — not 32,768. The six-stage table's `cThreadCount` column is `cOStride`, its `cIStride` column is `cPStride`; the fetch strides are 32768/4096/512/64/8/1. All six stages carry a real twiddle. | `WATER-FFT-RESOURCES.md` §4.3, §7.3, §8.2 (record bytes + CPU reproduction of the shader arithmetic) | CONFIRMED (instructions + `WaterFftRadixTests`) |
| C7 | The H(0)/Ω buffers are **264,705 / 264,188 elements** (516-pitch, transposed), not 512²: a 512² allocation reads 2,561 elements past the end and the padding row/column must be zero. | `WATER-FFT-RESOURCES.md` §3.1 | CONFIRMED (index arithmetic on both shaders) |
| C8 | The reflection **mirror plane is `y = 0.02`**, not `y = 0`. Fitted 3/3 frames (`h = 0.02000119 / 0.01999980 / 0.01999471`); `cCamPosition.y` is the exact negation `−42.6019974` while `cMtxViewInv[3].y = −42.5619812`, i.e. the engine's own `cCamPosition` is `2h` off its view. `R(0.02)·V_main` reproduces the captured view to `3.8e-5`. | `WATER-REFLECTION-MATH.md` §0, §1.3, §1.4 | CONFIRMED-2 (exe Householder + capture fit) |
| C9 | The reflection target is **full resolution with 3 mips**, the ocean samples the **raw** colour map (774), and the 10-tap blur writes a TEMP target whose results are copied back into 774's mips 1-2. `cScreenReflectResFactor = 0.5` sizes the **SSR chain** (1920×1080 targets 417-422), not this map. | ENGINE-WATER §0.0 #7/#8 (2026-11-14); `ENGINE-REFLECTION.md` §1.4; `CAPTURE-WATER-EVIDENCE.md` §9's "×0.5 belongs to the mirrored-scene pass" is **superseded** | CONFIRMED (15 captures) |
| C10 | `cUVScale` / `cUVOffset` are **not** per-patch. They are written once per frame in `0x141daaf70` (`141dab309` = 0.0625, `141dab2f2` = `0x3a800000` = 1/1024). The per-patch pair is a different pair of fields, `cUVBase`/`cPerlinMovement`, in `0x141d1aa10`. | `WATER-CROSS-REFERENCE.md` §4.5 (two methods: these instructions and the constants trace) | CONFIRMED |
| C11 | The wave clock (`cWaveTime`) and `cTimer.x` are **independent accumulators**: `cWaveTime − 0.1·cTimer.x` is 2.27-3.10 s over nine frames, not the "≈2.3 s constant offset" once recorded. | `CAPTURE-WATER-EVIDENCE.md` §3.3 (nine frames) | CONFIRMED (capture) |
| C12 | The water colours reach the GPU **gamma-decoded** (`pow(x,2.2)`, `141dab15d/141dab165/141dab16b` deep, `141dab1b9/141dab1be` shallow, exponent `0x14550da78`). A viewer that uploads the XML triple as linear is off by up to 0.171 in one channel. | ENGINE-WATER §0.0 #12; `WATER-CROSS-REFERENCE.md` §4.2; `WATER-POPULATION-2026-11-11.md` §3.1 (sRGB→linear residual 0.0042) | CONFIRMED (capture + instruction) |
| C13 | "3 of 20 water textures bound" (`WATER-COMPLETENESS.md`) is a 2026-11-10/11 snapshot. The 2026-11-13 state is: FFT gradient maps, both shipped small-wave volumes, `WaterInfos`, the planar reflection and the surf maps are bound; `WaterFlow`, foam, sky cube, refraction copy and the physical-wave *inputs* are still missing. The delivery chain is `DATA.md` §7. | `WATER-CROSS-REFERENCE.md` §0 (62 rows); `DELIVERY-WATER-2026-11-10.md` §11 | per-row labels live in `DATA.md` §7 |
| C14 | `cWaterFoamMap` is `foam01_0.dds` (BC7 512², 10 mips), **not** `beach_foam_0.dds` and not `foam_0.dds`. The engine path is `data/graphics/effects/water/foam01.psd` (`0x14520d480`), bound by name in `FUN_141ec3510`. | ENGINE-WATER §0.0 #11; `DELIVERY-WATER-2026-11-10.md` §8 | CONFIRMED (capture bind + exe path) |
| C15 | The live caustics are **analytic** (`functions_water.fxh:104-167`, called at `water_ocean.fx:509`) and read `cSmallWaveGradientMap`; `caustics.dds` is loaded by the engine but sampled only by the **commented-out** path (`:181-195`). Do not bind it. | engine-water-impl §12.6; `DELIVERY-WATER-2026-11-10.md` §2 row 4 | CONFIRMED (shipped shader) |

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
   (corrected 2026-11-14, #1; previously: the FFT produced the 3D small-wave maps)

pass 8     Reflection  141c394e0 / 141c394f0 / 141c39500 / 141c39530 / 141c39540
        |  mirrored terrain only (109 draws in 100367; corrected 2026-11-14 #6;
        |  previously: mirrored model / prop / terrain / cloth / particle)
        v  RTT_REFLECTION  = RT_REFLECTION_MAP_COLOR + RT_REFLECTION_MAP_DEPTH
           water_reflection.fx tWaterReflection -> RTT_WATER_REFLECTION = RT_REFLECTION_MAP_TEMP

"Sky (after opaque)"  phase 0x02, 141dc2670   sky.fx t2 SkyBoxAtmosphere   (the visible dome)
renderer 0x0b slot 11 141da2760               sky.fx t0 SkyCubeMap  x5     RTT_SKY_CUBEMAP
        |                                     (5 faces drawn per frame, all 15 captures;
        |                                      6-slice cube. corrected 2026-11-14 #5;
        |                                      previously: drawn six times, one per face)
        |                                                                 (64x64x6, 3 mips, RGBA16F)
        v
pass 0x10  Ocean water rendering  141d1a460 -> 141d1aa10 (2 techniques (strips, seam lists) x N patches;
           corrected 2026-11-14 #4, previously: "x2 layers x N cascades")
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
`DAT_1462bc5e8+0xf5 != 0` (`renderer.c:272474`). The same 15 values are present as `LocalDefines` in
all 96 DX12 variants of the compiled effect, and every one is also a symbolic define in the HLSL that
consumes it — so the pair `define = value` is verified in both directions (`WATER-FFT-RESOURCES.md`
§1.3). **UNVERIFIED (2026-11-14):** the `+0x28/+0x30/+0x38/+0x40` layout above and all 16 compile
defines with their `DAT_` addresses. How to check: Ghidra `FUN_141daa620` — read each define string and
its source literal. Only these are confirmed: CS_BLOCK 16, COHERENCY 128, WRAPUP 32, GRADIENTS 16 (DXBC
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
7) never runs in a captured frame. (corrected 2026-11-14 #2; previously: "the five dispatches" of the
FFT pass) — 100367 events 9668-9793.

`FUN_141d18260` binds `sim+0x8080/+0x8082/+0x8084/+0x8086` (the four wave maps) to the SRV
wrappers `+0x40/+0x48/+0x50/+0x58`, runs t7 (only while `sim+0x1a` is set, then clears it) and
t8, then calls `FUN_141d14860`. That call is **not** an indirect draw from a GPU-written draw-args
buffer: the capture shows **161 direct `DrawIndexedInstanced` calls, one instance each**, every one
with its own `cbOceanFFTPerCall` (patch scale/translation, `cUVBase`, `cLocalEye`) — a CPU quadtree
of 8-128 m patches over one shared 129×129 grid (`RD3D-SHADOW-WATER-DECOMPILED.txt:2937-3065`).
(corrected 2026-11-14 #3; previously: indirect instanced draw from a GPU draw-args buffer) — 100367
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
and textures; only the topology and the cull differ. (corrected 2026-11-14 #4; previously: the two
wave-map sets (small/large patch)) — technique order in `water_ocean.fx`; pipeline state diff.

The two techniques' root layouts are identical and differ only in `Topology` and the state block:
`TriStrip` uses `sbWaterFFT` (`water_ocean.fx:1217-1240`, culled), `TriList` uses
`sbWaterFFTNoCull` with `CullMode = NONE` (`:1242-1265`). They are the **only** variant-dependent
layouts among the seven (2 distinct `WaterFFT_TriList` root layouts, 6 distinct `psWaterFFT` register
sets over the 96 DX12 variants, selected by `SHADER_QUALITY` → `RAIN_RIPPLES_ENABLED`,
`PHYSICAL_WAVES_ENABLED`) — so the pixel/vertex SRV registers must be read from the selected
variant's RDEF, never typed (`WATER-FFT-RESOURCES.md` §2.7).

### 2.4 Producer of `cSkyRenderTarget` — `RTT_SKY_CUBEMAP`

| fact | proof |
|---|---|
| created at `FUN_141eae440` (vtable slot 3 of `manager[0x1d]`), stored at `param_1+0xb0` | `RD3D-VTABLES.md:1353`; `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4244-4300` |
| descriptor: 64×64, **6 slices**, **3 mips**, kind 5 = cube, colour EFormat `0x1b`, flags `0x300` | `...:4246-4268`: `uStack_e8=0x40, uStack_e4=0x40, uStack_dc=6, uStack_d8=3, uStack_d4=5, uStack_d0=0x1b, uStack_c8=0x300` |
| name `"RT_SKY_CUBEMAP"` at `:4294`, `FUN_141ebe620(..., 0xb)` at `:4304` | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4294-4304` |
| `DAT_1462bc710` is that object | `FUN_141c3dd70` case `0x1d`: `DAT_1462bc710 = puVar6` (`renderer.c:38607`), vtable `0x145206d78` |
| the cube is drawn **5 faces per frame**, not 6 — `FUN_141da2760` loops over 5 faces in every capture (100367 events 7704/7712/7720/7728/7736); per-face 4×4 at `this+0x80..0xbc` uploaded as 0x40 B (`renderer.c:267664`), render target `*(DAT_1462bc710+0xb0)` (`renderer.c:267586`). Why 5 and not the declared 6 slices is UNVERIFIED (2026-11-14) — see the note under this table. (corrected 2026-11-14 #5; previously: six times, one per face) | `events.jsonl`, `rt: [567]` |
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
| `waterReflect` | 14 `RTT_WATER_REFLECTION` | `RT_REFLECTION_MAP_TEMP` | same create descriptor as the colour slice — only the name string is replaced before the create (backbuffer × `settings+0xf0`, R16G16B16A16F). **Scratch only:** the captures show it receiving two 6-index blur draws whose results are copied back into colour mips 1 and 2; only index 5 (774) is shown to carry 3 mips. (corrected 2026-11-14 #7/#18; previously: TEMP has 3 mips like the colour target) | `...:4535-4546`; events 16669-16685 |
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
`cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048), not `1/GridWorldX`. (corrected 2026-11-14
#9; previously: WaterInfos are 64×64 with cWaterInfoCoord = 1/GridWorldX) — ocean vs t8/t9 =
178038/178037; `cbWater.cWaterInfoCoord` captured. The full layout, the two fill dwords and the
per-cell layer mask are `DATA.md` §2; the coast/shallow consequences are §9 below.

### 4.2 Displacement and normals

```
uvCoords        = posLocal.xz * cUVScale + cUVOffset                        :129
displacement    = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)           :148
                = (small3D * 0.8 * (1 - depth*0.7) + large2D * depth) * cDisplacementScale
                                                                            functions_water.fxh:67-82
                (the small 3D term is additionally scaled ×0.8 at :76-77;
                 corrected 2026-11-14 #17; previously: the small term was unscaled)
displacement    = lerp(float3(0, perlin, 0), displacement, blendFactor)     :151
blendFactor     = saturate((320 - dist2D) / (320 - 35))^4                   :135-136
perlin          = 3 octaves of cPerlinNoiseTex.w * cPerlinAmplitude         :139-143
shallowFac      = lerp(1, saturate(0.25 + (y - terrainHeight)*0.5), info.b) :157
posLocal.xyz   += displacement * shallowFac²                                :160
```

```
gradientSmall   = cSmallWaveGradientMap   (auto mip)                        :248
gradientLarge   = cLargeWaveGradientMap   (anchored: cAnisoWrapSampler)     :249
gradient        = lerp(small, large, waterDepth)                            :251
grad            = lerp(perlinGradient, gradient.xy, blendFactor)            :264-268
grad           *= 0.5 + |info.r|^0.1 * 0.5                                  :269
normal          = normalize(float3(grad.x, cTexelLengthX2*(1+roughnessNoise), grad.y))
                                                                            :282
detailNormalFac = LinearStep(0.1, 1, (1 - saturate(dist/96))^2.5)           :286-287
normal          = normalize(normal + microbumpNormal * detailNormalFac)     :308
```

`roughnessNoise` needs the flow field and the physical-wave turbulence
(`:272-279`), so it is 0 without `PHYSICAL_WAVES_ENABLED`. The gradient map is read with the
**anisotropic** sampler `cAnisoWrapSampler` (`constants.fxh:358`, `MaxAnisotropy = 8`); an isotropic
sampler loses the across-view detail at grazing angles — see §8.5.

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

Two more terms feed the UVs (`WATER-REFLECTION-MATH.md` §5.2):
`reflectionOffsetFactor = (1 - saturate(dist/256))·0.2 + pow(saturate(-dot(reflV,viewV)),8)·0.5`
(`:355-360`), and the depth-driven vertical slide
`reflectionCoordOffset = float2(0, saturate(dot(cCamDirection.xz, n.xz)) * 0.5 * reflectionDepth)`
(`:408`) — which is why `RT_REFLECTION_MAP_DEPTH` is not optional. `CROP(x) = x · cViewportCropFactor`
(`WATER_COORDINATE_CROPPING = true`, `:31`); with the viewer's `(1,1)` it is a no-op that must be
**printed as a skipped engine step**.

`cMtxViewProjUnmirrored` exists for exactly this pass: "Same as `cMtxViewProj`, but not mirrored
during the ocean reflection render pass" (`constants.fxh:235`) — the reflection render mirrors the
view-projection. The mirrored camera, its `y = 0.02` plane and the oblique projection are
`§5.2`'s subject; the geometry of the reflection run is §5.1.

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
viewDepth      = saturate((sceneDepthWS - waterDepthWS) / viewDepthRange)     :501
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
the cbuffer is §5.2).

`CalculateWaterCausticIntensity` (`functions_water.fxh:104-167`) traces 3×3 refracted rays with a
fixed light direction `normalize(float3(1, 0.07, 0))` (`:127`), a `dot^600` lobe (`:156`), and
fades with `50/(50+distance)` (`:161`) and `saturate(-terrainY)` (`:164`). It is ported and proven
instruction-identical — `EFFECTS.md` §10.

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
512×512, 10 mips; ocean ps t14, resource 1371). (corrected 2026-11-14 #11; previously: probably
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

`output.a = 1` (`:692`): the water writes **opaque**; transparency is baked into the colour by the
`lerp` at `:689`. Do not use alpha blending for the surface.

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

---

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
`WindStrength` from the ambient root. The `<Water>` element names are the engine's own table —
contiguous ASCII in `.xtext` at `0x1451e8c28 WaveAmplitude … 0x1451e8ce8 WaterColorDeep`
(`WATER-CROSS-REFERENCE.md` §4.1), so a name that parses in the document is a name the engine reads.

**UNVERIFIED (2026-11-14):** the absolute offsets `CAmbientSettings+0xb2c..+0xb6c` in the table above.
How to check: the *relative* layout is confirmed (our parser `FUN_141c713b6`: +0 WaveAmplitude … +0x24
Deep, +0x30 Shallow, the same order and spacing); confirm the absolute base in `FUN_141c70b20`.

### 5.2 Where they land

| shader constant | cbuffer | declared at | shipped value |
|---|---|---|---|
| `cWaterColorDeep` | `cbWater` | `constants_water.fxh:19` | XML ^2.2 — caribic (0.0784, 0.2275, 0.3961) → (0.003697, 0.038473, 0.130352); Moderate_01 confirmed in m01 (corrected 2026-11-14 #12; previously: the raw XML triple) |
| `cWaterColorShallow` | `cbWater` | `constants_water.fxh:21` | XML ^2.2, same rule (Moderate_01 `(0, 0.77, 0.82)` before the power) |
| `cWaterInfoCoord` | `cbWater` | `constants_water.fxh:23` | 1/session size — see §4.1 |
| `cAbsorption`, `cCausticsIntensity`, `cWaterLightDepth`, `cWaterViewDepth` | `cbPerFrame` (b0) | `constants.fxh:170-173` | 3.5 / 1.0 / 10 / 12 |
| `cWaterQuality` | `cbPerFrame` (b0) | `constants.fxh:205` | 0..1 quality scalar |
| `cDayNight` | `cbPerFrame` (b0) | `constants.fxh:84` | time-of-day |
| `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed` | `cbHeightMapInit` | `constants_water.fxh:62-70` | 4096 (constant) / WaveAmplitude × 1e-8 / WaveSize 850 (caribic) / WindDamping / 1000 / WaveSeed × 10 = 130 (corrected 2026-11-14 #13; previously: WaveSize 800 / 0.25 / WindStrength / WindDamping / ? / 13) |
| `cUVScale`, `cUVOffset`, `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cWaveTime` | `cbOceanFFT` | `constants_water.fxh:28-42` | 0.0625 / 1/1024 / WaveChoppiness (1.4 NW, 1.6 OW) / 0.125 / 1/256 / frame clock (`cTexelLengthX2 16` also captured). `cWaterQuality 1.0` (corrected 2026-11-14 #14; previously: —, "no value") |
| `cMtxOceanLocal`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement`, `cLocalEye` | `cbOceanFFTPerCall` | `constants_water.fxh:44-51` | — |
| `cScatteringSunColor`, `cScatteringZenithColor`, … | `cbScattering` (b2) | `constants_scattering.fxh:17-33` | ambient `<Atmosphere>` |
| `cMtxViewProjTex`, `cMtxProjInv`, `cMtxViewInv`, `cProjDesc`, `cCamPosition` | `cbCamera` (b1) | `constants.fxh:212-235` | camera |

The exact assignment statements from `CAmbientSettings+0xb2c..` into `cbWater`/`cbOceanFFT` are
**still not located in the exe** (`RD3D-SHADOW-WATER.md:788-800`, §12), but the capture settles the
mapping by fitting the values: `cOceanPatchLength = 4096` (constant), `cWaveWindSpeed = WaveSize`,
`cWaveAmplitude = WaveAmplitude × 1e-8`, `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed
× 10`, `cWaveMinSize = 1000`. `WindStrength` does **not** feed the ocean: it goes to
`cbPerFrame.cWindStrength` and is unread by the water shaders. (corrected 2026-11-14 #13; previously:
inferred naming with WaveSize → cOceanPatchLength) — H0 inversion: seed match 100 % of 117,601
cells, Phillips log-residual σ 0.0006. The intermediate object is the water manager block
(`DAT_1462bc748`), whose fields `+0x13c..+0x178` mirror `<Water>` field for field and are refreshed
every frame by `FUN_141ec4e80` (INFERRED writer; `ANNO1800-WATER-CONSTANTS-TRACE.md` §4b — its
inference "WaveSize feeds `cWaveWindSpeed`, not `cOceanPatchLength`, patch stays 4096" is now
ADOPTED by the capture fit).

### 5.3 Engine literals that shape the pass

| address | value | use |
|---|---|---|
| `DAT_14550ded0` | `512.0` | `FFT_MAP_SIZE` |
| `DAT_1451fb7c8/cc/d0/d4` | 262144 / 512 / 512 / 516 | FFT buffer address offsets and dims |
| `DAT_1451fb8a0` | 524288 | `ADDRESS_OFFSET_DY` |
| `DAT_14550dd64` / `DAT_14550de88` | 35.0 / 320.0 | perlin ↔ FFT patch blend band |
| `DAT_14550d580` | 0.1 | water clock scale (`renderer+0x40`) |
| `DAT_14550dde0` / `DAT_14550d4c0` | 96.0 / 1/96 | `PARTICLE_MAP_SIZE` (water effects) |
| `0x14550f130` | `{96, 96, 9216, 0.0104167}` | water-effects cb = `cParticleMapSettings`; 9216 = 96², one instance per draw (corrected 2026-11-14 #15; previously: {96, 96, 2304, 1/96}) |
| `DAT_14550f350` | four floats | default descriptor `+0x4c..+0x5c` |
| `DAT_1462bc5e8+0xf0` | float | reflection RT resolution scale |
| `DAT_1462bc5e8+0xf5` | bool | `PHYSICAL_WAVES_ENABLED` |
| `DAT_1462bc5e8+0xf8` | int | physical-wave grid (dispatch = `(n+7)>>3`) |
| `DAT_1462bc5e8+0xfc` | uint | cascade LOD scale (shifted per level) |

(`RD3D-SHADOW-WATER.md:806-846`; `renderer.c:272370-272474`.) Patch-level constants add
`DAT_14550d700 = 0.5` (neighbour-lookup step), `DAT_14550dbec = 4.0` (LOD distance factor per level)
and `DAT_14550d84c/dbe8/da44 = 0.999/3.999/1.999` (LOD hysteresis), all read in
`renderer.c:462890-463084`.

**UNVERIFIED (2026-11-14):** the literals at `0x14550dde0/d4c0`, `0x14550f350` and
`settings+0xf0/0xf8/0xfc`. How to check: read the literals in Ghidra. The `+0xf8` dispatch
`(n+7)>>3` is consistent with the capture (256 groups → 2048² target).

---

## 5.5 Pass order, resource list and sampling order

### 5.5.1 Pass order

| # | pass | engine address | what it writes | dispatch / geometry |
|---:|---|---|---|---|
| 1 | opaque colour + depth | — | `cColorBufferCopy`, `cDepthBufferCopy` | full res |
| 2 | sky cube | `FUN_141da2760` (renderer `0x0b` slot 11) | `RTT_SKY_CUBEMAP` 64²×6×3 mips | 5 faces per frame (§2.4), `sky.fx` tech 0 |
| 3 | planar reflection | `FUN_141c394e0/4f0/500/530/540` (pass 8) | `RT_REFLECTION_MAP_COLOR` + `_DEPTH` | mirrored view-proj, full res, 3 mips |
| 4 | reflection blur | `water_reflection.fx` `tWaterReflection` | `RT_REFLECTION_MAP_TEMP` (copied back into colour mips 1-2) | two 6-index draws, `cMipMapLevel` 0 then 1 |
| 5 | FFT simulation | `FUN_141d1a1b0` → `FUN_141d18260` | §7 | 32×32 / 16×16 / 768×1 groups |
| 6 | ocean surface | `FUN_141d1a460` → `FUN_141d1aa10` ×2 | `RTT_DEFAULT` | 161 direct 1-instance draws, tech 0 then tech 1 |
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
`:1369`, `FftCS1` `:1377`, `FftCS2` `:1385`, `OceanFFTWrapUp` `:1393` — 12 techniques, 7 of them
compute.

The wave-name → wrapper map for the surface pass is `FUN_141ec2550` (`d_141ec2550.c:62-92`), which
stores the resolved objects at `watermgr+0x38..+0x70`:

```
+0x38 cWaterInfoMap          +0x50 cSmallWaveDisplacementMapXZ   +0x68 cSmallWaveGradientMap
+0x40 cPhysicalWavesMap0     +0x58 cSmallWaveDisplacementMapY    +0x70 cLargeWaveGradientMap
+0x48 cPhysicalWavesMap1     +0x60 cLargeWaveDisplacementMap
```

### 5.5.2 The surface is not one grid

`FUN_141ec7a50` pushes one 0x24-byte entry per visible ocean patch into the vector at
`watermgr+0x4658` (`renderer.c:463095-463112`), and `FUN_141d1aa10` walks that vector and draws one
patch per entry with per-patch constants (`dump:3754-3765`). Patch entries hold
`{x, y, size, lodLevel, 4 displacement-table indices, ...}` — `size` and `level` are read at
`renderer.c:462840-462842` and the level is clamped to `*(int*)(watermgr+0x1fc) - 2`
(`renderer.c:463091-463092`). Measured: patch sizes 8/16/32/64/128 m (scales 0.125-2), one shared
129×129 vertex grid, dry patches culled, seam lists drawn with no cull (corrected 2026-11-14 #16).

### 5.5.3 Resource list a port must have

Register column: the `.fx` declares these as `shared Texture2D/3D` **without** an explicit register
(`constants.fxh:271-302`, `constants_water.fxh:74-82`), so the compiler assigns slots and the engine
binds **by name** — `FUN_141ec2550` resolves `"cWaterInfoMap"`, `"cSmallWaveDisplacementMapXZ"`, …
by string (`d_141ec2550.c:62-92` = `renderer.c` function `141ec2550`). Only the `global_table`
resources have fixed registers.

| shader name | declared at | type | format / size | where it comes from |
|---|---|---|---|---|
| `cWaterInfoMap` | `constants.fxh:291` | 2D | session RGBA8 at 2 m (per-island block placed) | island `rd3d.data` → session map → texture |
| `cWaterFlowMap` | `constants_water.fxh:74` | 2D | same dims, flow dir/coast distance | island `rd3d.data` |
| `cUnderwaterHeightMap` | `constants_water.fxh:75` | 2D | `r` height, `g` chunk mask, `b` blurred mask | island data / shipped DDS |
| `cPropBlurredVisibilityTex` | `constants.fxh:278` | 2D | `.a` = blurred visibility | prop grid, engine-generated (DATA §8) |
| `cPerlinNoiseTex` | `constants_water.fxh:79` | 2D | `.w` height, `.xy` gradient | `perlin_noise.dds`, A16B16G16R16F 64²·7 |
| `cSmallWaveDisplacementMapXZ` | `constants.fxh:294` | **3D** | **512 × 512 × 48, BC6H_SF16** (header), 1 mip | `data/graphics/effects/water/waves_small_xz.dds` |
| `cSmallWaveDisplacementMapY` | `constants.fxh:295` | **3D** | **512 × 512 × 48, BC6H_SF16**, 1 mip | `…/waves_small_y.dds` |
| `cLargeWaveDisplacementMap` | `constants.fxh:296` | 2D | **512 × 512, RGBA16F**, `.xyz` used | FFT wrap-up, 3-slot ring |
| `cSmallWaveGradientMap` | `constants.fxh:297` | 2D | **512 × 512, RGBA16F**, `.rg` gradient, `.a` fold² | `csOceanGradients` |
| `cLargeWaveGradientMap` | `constants.fxh:298` | 2D | same | `csOceanGradients2` |
| `cWaterFoamMap` | `constants.fxh:299` | 2D | 4 foam patterns in 4 channels | **`foam01_0.dds`**, BC7 512²·10 |
| `cReflectionColorMap` | `constants_water.fxh:76` | 2D | backbuffer × scale, 3 mips, RGBA16F | RTT 5 `RT_REFLECTION_MAP_COLOR` |
| `cReflectionDepthMap` | `constants_water.fxh:77` | 2D depth | same size, D32FS8 | RTT 5 `RT_REFLECTION_MAP_DEPTH` |
| `cSkyRenderTarget` | `constants_scattering.fxh:35` | **cube** | **64 × 64 × 6 × 3 mips, RGBA16F** | `RTT_SKY_CUBEMAP`, `sky.fx` tech 0 |
| `cColorBufferCopy` | `constants.fxh:301` | 2D | opaque colour copy | pass IO `defaultColorCopy` |
| `cDepthBufferCopy` | `constants.fxh:302` | 2D depth | opaque depth copy | pass IO `defaultDepthCopy` |
| `cNoiseTex3D` | `constants.fxh:272` | 3D | `.r` | `noise_3d.dds`, R8 64³ |
| `cNoiseTex2` | `constants.fxh:312` | 2D | **`register(t7)`** | `noise01_0.dds`, BC7 128² |
| `cCloudBoxSparse` / `cCloudBoxDense` | `constants.fxh:287-288` | cube | cloud boxes | global |
| `cSkyBoxNight` | `constants.fxh:289` | cube | night sky | global |
| `cTerrainHeightTex` | `constants.fxh:318` | 2D | **`register(t11)`**, 2 texels/world unit | terrain bake |
| `cWaterRippleBumpMap` | `constants.fxh:323` | 3D | **`register(t16)`** | global |
| `cPhysicalWavesMap0/1` | `constants.fxh:292-293` | 2D | `RT_PHYSICAL_WAVES_0/1` | physical-wave compute |
| `cShadowMap` | `constants_shadow.fxh` (t0) | 2D depth | `RT_SHADOW_DEPTH` | shadow pass |

### 5.5.4 Sampling order

Vertex, `vsWaterFFT` (`water_ocean.fx:83-226`): `cMatrixOceanLocal` → `cMatrixOceanWorld`
(`:85-86`), `cWaterInfoMap` (`:91`), `cWaterFlowMap` (`:92`), `cPropBlurredVisibilityTex` (`:109`),
`cUnderwaterHeightMap` (`:117`), `cPerlinNoiseTex` ×3 (`:140-142`), the three wave maps through
`GetFFTWaveDisplacement` (`:148`), `cTerrainHeightTex` (`:154`), `cPhysicalWavesMap1` (`:177`,
PHYS only). `GetWaterInfos` is 5 taps in total — the centre plus four at ±25 world units
(`:98-103`).

Pixel, `psWaterFFT` (`:230-832`), in first-touch order:

| # | resource | line |
|---:|---|---|
| 1 | `cSmallWaveGradientMap` | `:248` |
| 2 | `cLargeWaveGradientMap` (aniso) | `:249` |
| 3 | `cPerlinNoiseTex` ×3 (`.xy`) | `:261-263` |
| 4 | `cNoiseTex3D` (`.r`, anim noise) | `:272` |
| 5 | both gradient maps again (detail, `ddx/ddy`) | `:298-299` |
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

---

## 5.6 Planar reflection — the run, the math, the state

### 5.6.1 What starts it, and what it draws

`rd3d::CRenderEngine::DefineRenderPassIO` is the registrar. One function builds the whole pass table:
`FUN_141c389b0 → FUN_141c3d9f0(engine, passIndex, stage, callback, name)`; the latter stores
`{stage, callback, name}` into a per-pass vector (`0x141c3daf4 MOV RCX,[RDI+R15*8+0x230]`,
`0x141c3daff CALL [RAX+0x80]`, `0x141c3db0a MOV [RAX+8],RBX`).

The five reflection registrations, read as instructions (`0x141c38cc9…0x141c38d69`). At that point
`RSI = 0` (the shadow-cascade loop before it ends with `0x141c38cbf SUB RSI,0x1` / `JNZ`), so
`LEA EDX,[RSI+0x8]` gives **pass index 8** for all five:

| stage (`R8B`) | name (`RDX` string) | callback (`R9`) | instruction |
|---|---|---|---|
| 0 (`XOR R8D,R8D` @ `0x141c38cd0`) | `Model Reflection` `0x1451e3f60` | `0x141c394e0` | `0x141c38ce5 CALL 0x141c3d9f0` |
| 2 (`MOV R8B,0x2` @ `0x141c38cf1`) | `Prop Reflection` `0x1451e3f50` | `0x141c394f0` (thunk → `0x141f07c40`) | `0x141c38d06 CALL` |
| 1 (`MOV R8B,0x1` @ `0x141c38d12`) | `Terrain Reflection` `0x1451e3f90` | `0x141c39500` = `TerrainReflectionPassCallback` | `0x141c38d27 CALL` |
| 5 (`MOV R8B,0x5` @ `0x141c38d33`) | `Cloth Reflection` `0x1451e3f78` | `0x141c39530` | `0x141c38d48 CALL` |
| 10 (`MOV R8B,0xa` @ `0x141c38d54`) | `Particle Reflection` `0x1451e3fc0` | `0x141c39540` (`XOR EDX,EDX` / `JMP 0x141edfa10`) | `0x141c38d69 CALL` |

`stage` is the *content selector*, not the order: the same numbers appear on the shadow passes
(`Terrain Shadow` stage 1, `Props Shadow` stage 2, `Cloth Shadow` stage 5, `Particle` stage 10, …),
so 0=model, 1=terrain, 2=prop, 4=decal, 5=cloth, 10=particle, 0x10=ghost, 0x12=physics.

Pass execution (`0x141c42170`, `ExecutePassList`) walks `frame+0x10…+0x18`; per pass it calls
`view->vtable[0x248](view, passIndex)`, then `pass->vtable[0x28]()`, then every registered callback
whose stage object reports "needed" (`0x141c422bb MOV RCX,[R8+RAX*8+0x230]`,
`0x141c422cb CALL [RAX+8]`, `0x141c422ce TEST AL,AL`).

> **Correction recorded, so it is not repeated.** `0x141c394d0` pushes render state, sets the viewport
> from the target's `+0x50/+0x54` size, draws props and pops state — it reads like the prop reflection
> and was first taken as such. The registration table falsifies it: `0x141c394d0` is registered with
> stage 2 and the name `0x1451e3f30` = **Props Shadow**. Prop *Reflection* is `0x141c394f0`
> (thunk → `0x141f07c40`).

There is **no separate "begin reflection" call that sets the target**. The target is chosen by the
*technique*: every effect that draws into the reflection declares it in the shipped data —
`terrain.fxh:2284 technique TerrainReflectionSimple { RenderTarget[0] = RTT_REFLECTION; … }`,
`terrain.fxh:2308 TerrainReflectionDetailed`, and the same declaration in `model_pbr.fx:243-244`,
`model_lowpoly.fx:230-231`, `model_vertex_anim.fx:663-664`, `model_water.fx:800-801`,
`cloth.fx:1052`, `particle.fx:1184-1186/1223-1225`. `RTT_REFLECTION` is a *name* in the engine's
texture-group enum: `0x145f04b80[17] → 0x1451e4d48 "RTT_REFLECTION"`, `[26] → 0x1451e4e28
"RTT_WATER_REFLECTION"`.

The terrain stage is the only one that draws on the captured frame, and it is the first thing that
touches the target:

```
TerrainReflectionPassCallback (0x141c39500):
  0x141c39506  MOV EDX,0x3      ; scene group 3
  0x141c3950e  LEA R8D,[RDX+0x4] ; -> 7  (technique index 7)
  0x141c39512  CALL 0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 3, 7)
  0x141c39517  MOV EDX,0x4      ; scene group 4
  0x141c3951f  LEA R8D,[RDX+0x4] ; -> 8  (technique index 8)
  0x141c39528  JMP  0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 4, 8)
```

Technique indices 7/8 = `TerrainReflectionSimple` / `TerrainReflectionDetailed` **INFERRED** from the
declaration order in `terrain.fxh` (0 `TerrainDefault`, 1 `…Simple`, 2 `…Detailed`, 3
`TerrainShadow`, 4 `…ShadowDetailed`, 5 `TerrainNormalsDepth`, 6 `…Detailed`, 7
`TerrainReflectionSimple`, 8 `TerrainReflectionDetailed`). The capture corroborates: the reflection
draws use one shader pair with **no hull/domain stage**, i.e. only the *Simple* (untessellated)
variant produced draws on that frame. Frame 100367 (CONFIRMED, `draws.jsonl`): 109 draws, events
16115…16656, targets 774 + depth 775, every one Vertex `ResourceId::1677` / Pixel `1734`; the main
pass at 16710 uses 1677 / 1703 (hull) / 1704 (domain) / 1705 (pixel). So the reflection run is *the
same terrain geometry, one technique lower in the ladder, into a different target set* — not a second
scene graph. **The pass's content list is** model → prop → terrain → cloth → particle; **that frame's
content** is terrain only (corrected 2026-11-14 #6; previously: model/prop/terrain/cloth/particle
rendered).

### 5.6.2 The mirrored camera — `view ← view · (I − 2nnᵀ)`

`FUN_141c78f00` is the camera constructor: `0x141c78f21 LEA RAX,[0x1451f1958]` (the camera class
vtable), `0x141c78f28 MOV [RCX],RAX`; it sets `+0x134 = 0x3f490fdb` (π/4, fov), `+0x138 = 0x3f000000`
(0.5, near), `+0x13c = 0x447a0000` (1000, far), `+0x140 = 0x3faaaaab` (4:3, aspect) and the two fields
that matter:

```
+0x6d8  byte  flags          ctored as  & 0xf8        (bit0 = mirror, bit1 = needs-update, bit2 = …)
+0x6dc  vec4  mirror plane   (0, 1, 0, 0)             (world +Y plane at height 0 by default)
```

`FUN_141c79520` is the position/look-at setter: three `vec3`s into `+0x08/+0x14/+0x20`, normalises the
`vec3` at `+0x30`, then `*(byte*)(param_1+0x6d8) |= 6`.

`Update` (`FUN_141c79ff0`):

```
0x141c7a003  TEST byte ptr [RCX + 0x6d8],0x2       ; "dirty" → do the work
0x141c7a132  MOVSS XMM0,[RSI + 0x2c]
0x141c7a137  LEA RDX,[RSI + 0x8]                   ; position
0x141c7a13b  LEA R9,[RDX + 0x18]                   ; ... third vec3 (up/orientation)
0x141c7a145  LEA R8,[RDX + 0xc]                    ; ... second vec3 (look-at)
0x141c7a14e  CALL 0x141fb18e0                      ; build VIEW  -> [RSP+0x54]
0x141c7a16b  MOVUPS [RDI],XMM0                     ; RDI = RSI+0x150  → camera's view matrix
0x141c7a173  LEA R15,[RSI + 0x390]                 ; 2nd projection output
0x141c7a186  MOV [RSP+0x20],R15
0x141c7a1ae  CALL 0x141c6d430                      ; build PROJECTION
0x141c7a1b3  TEST byte ptr [RSI + 0x6d8],0x1       ; <-- MIRRORED?
0x141c7a1ba  LEA RBX,[RSI + 0x210]                 ; destination = the camera's projection slot
0x141c7a1c5  MOVUPS [RBX],XMM0 (×4, 0x40 bytes)
0x141c7a20e  JZ  0x141c7a87e                       ; not mirrored → done
0x141c7a21f  LEA R14,[RSI + 0x6dc]                 ; <-- the mirror plane vec4
0x141c7a24e..0x141c7a2a5  nx²+ny²+nz² → sqrt → 1/len
0x141c7a2b6  MULSS XMM5,[R14 + 0xc]                ; × plane.d
0x141c7a33a  MULSS XMM0,[0x14550da48]              ; × 2.0f
0x141c7a33b..                                         1 − 2·n·nᵀ terms, applied to the view rows
```

So `view ← view · M` with `M = I − 2nnᵀ` about the camera-space plane `n·p = d`: a *matrix product*
applied to the **view only**. Geometry, world matrices and `cbTerrainRenderParams` are untouched.
`FUN_141e4ddd0` (the `cbCamera` packer) then negates `cCamPosition.y` and `cCamLookAt.y` per
component: `uStack_884 = (uint)uStack_918._4_4_ ^ 0x80000000`, `uStack_874 = (uint)fStack_908 ^
0x80000000`, `uStack_864 = (uint)uStack_918._4_4_` (the last one is the bug below).

**The plane is `y = 0.02`, not `y = 0`** (CONFIRMED-2; this supersedes "exactly `y = 0`"). For the
plane `y = h` in the engine's row-vector layout,

```
R(h) = [ 1  0  0  0 ]   [ 0 -1  0  0 ]   [ 0  0  1  0 ]   [ 0 2h  0  1 ]      V_refl = R(h) · V_main
```

Measured (100367, main 16710, reflection 16115): `V_main.row1 = (0, 0.9780294, -0.2084669, 0)`,
`V_refl.row1 = (0, -0.9780294, 0.2084669, 0)`; `R(0.02)·V_main` vs captured: `max |diff| = 3.8e-05`
(rows 0-2 exact, row 3 at float32 print noise). The height fits on three frames:

| frame | `Δ row3.y` | `h = Δ/(2·V[1][1])` |
|---|---|---|
| 100367 | +0.0391235 | **0.02000119** |
| 125265 | +0.0399017 | **0.01999980** |
| m01_18345 | +0.0386968 | **0.01999471** |

The `up` vector is **mirrored**, not kept `(0,1,0)`: a look-at rebuilt from the mirrored eye/look-at
with `up = (0,1,0)` gives `row1 = (-0.0203, +0.9780, -0.2075)`, `det = +1` — `max|diff| = 1.0e3`
(row 3) / 1.96 (row 1) against the capture. `R(0.02)·V_main` is the only exact form (`det = -1`).
`V_main · P_main` reproduces the captured `cMtxViewProj` (max diff 4e-7) and `V_refl · P_oblique`
the reflection's (7.3e-05), so the multiplication order is settled.

**Two engine bugs, both visible in the capture, both to be reproduced (not "fixed"):**

1. **`cCamDirection.y` is garbage in the reflection pass** — packed as `+eye.y`, and the capture reads
   `cCamDirection = (0.095324, 42.6019974, 0.9733729, 1)` against the main pass's
   `(0.095324, -0.2084669, 0.9733729, 1)`. **A port must not use `cCamDirection` inside the
   reflection run.** Water is not drawn there, so the engine never notices.
2. **`cCamPosition` and the view disagree by `2h`**: `cCamPosition.y = −42.6019974` is the exact
   negation, while `cMtxViewInv`'s translation is `−42.5619812 = −42.6019974 + 0.04`. Anything that
   derives a view vector from `cCamPosition` in that pass is wrong by 0.04.

Why "mirror camera" and not "mirrored geometry", besides the matrix product: the shader's lookup
`(x,−y,z)·VP ≡ (x,y,z)·(M·VP)` is identical for both readings, so the capture decides — and
`cbTerrainRenderParams` (all 11 members, including `cTrnIslandMatrix0`, the island→world matrix) is
**byte-identical** between the two draws. There is also no mirror matrix literal in the image: the
64-byte `diag(1,-1,1,1)` and 48-byte `diag(1,-1,1)` patterns occur **0 times** in 430 MB; the float
run `(1,0,-1,0)` occurs twice (`0x14550dbc8`, `0x14550dc10`), both inside the sorted float pool. The
mirror is computed.

**Port recipe (step 1, no guessing):**

```csharp
// main camera, engine layout (row-vector, clip = p·V; verified against event 16710)
V = new float4x4(
    right.x, up.x, fwd.x, 0,
    right.y, up.y, fwd.y, 0,
    right.z, up.z, fwd.z, 0,
    -dot(right, eye), -dot(up, eye), -dot(fwd, eye), 1);
const float MirrorHeight = 0.02f;                 // engine constant; print it
V_mirror = V * M_mirror;                          // NOT a re-built look-at
// M_mirror = { 1,0,0,0,  0,-1,0,0,  0,0,1,0,  0,2*MirrorHeight,0,1 }
```

`cMtxViewUnmirrored = V`; `cMtxViewProjUnmirrored = V · P_oblique`; the water side uses the **main**
camera's `cMtxViewProjTex` (the water draws bind the main `cbCamera`).

### 5.6.3 The oblique near plane

`FUN_141c6d430(out, projParams, width, height, outSecond, outAspect)` builds the base projection,
called from `Update` at `0x141c7a1ae` with `out = [RSP+0x54]`, `projParams = camera+0x130`,
`outSecond = camera+0x390` (`0x141c7a173 LEA R15,[RSI+0x390]`), `outAspect = camera+0x140`. The
non-orthographic path (`param_2[0] & 4 == 0`):

```
fVar14 = cos(fov*0.5) / sin(fov*0.5)              ; = cot(fov/2)
out[0]  = fVar14 / aspect                          ; 3.6132631/1.7777778 = 2.0324605
out[5]  = fVar14
out[10] = (b - a)*far/(far-near) + a               ; a = 0, b = 1.0
out[11] = 1.0
out[14] = -(far/(far-near))*near*(b-a)
outSecond[10] = (b - a) + a                        ; = 1.0     <-- what the cbuffer gets
outSecond[14] = -near*(b-a)                        ; = -0.5
outSecond[11] = 1.0 ; outSecond[15] = 0
```

Everything else is the static zero block `0x1462da274…0x1462da2ac` (15 × 0.0, 1.0 at `0x1462da2ac`).
The captured main `cMtxProj` **is** `outSecond` — `(2.0324605,0,0,0, 0,3.6132631,0,0, 0,0,1,1,
0,0,-0.5,0)` — so the **infinite-far** variant reaches the cbuffer and `ndc.z = 1 − near/z`. (That is
why `cProjDesc.y = 750` never shows up in depth.)

The reflection projection replaces exactly the four flat indices **`{2, 6, 10, 14}`** (the Lengyel
"third column"), with `clip.w` still `z_cam`:

| frame | `P[0][2]` | `P[1][2]` | `P[2][2]` | `P[3][2]` | `P[2][3]` | `P[3][3]` |
|---|---|---|---|---|---|---|
| 100367 | 0 | **−0.9783581** | **+0.2084579** | **−42.5861282** | 1.0 | 0 |
| 125265 | 0 | **−0.9973203** | **−0.0699005** | **−28.3389359** | 1.0 | 0 |
| m01_18345 | 0 | **−0.9676709** | **+0.2522469** | **−30.252346** | 1.0 | 0 |

```
P[2] = 0 ; P[6] = n_cam.y ; P[10] = n_cam.z + 1 - 1 ; P[14] = d_cam
      with   n_cam·p_cam = d_cam   ≡   y_world = 0.02
```

Verification (100367): the exact plane (scale 1) through `V_refl⁻¹` is
`(0, -0.9780294, +0.2084669, -42.5819812)`; the captured column is
`(0, -0.9783581, +0.2084579, -42.5861282)` — relative deviation 3.4e-4 (y), 9.1e-6 (z), 9.7e-5 (w).
The *form* is confirmed; the plane *is* `y = 0.02`; the 3.4e-4 on one component means the engine
computes the plane by a second path, not by copying the view row. **The port should compute the plane
exactly from `(0,1,0,0.02)` and its own view**; that reproduces the engine to ~3e-4 in `clip.z`, far
below one 16-bit depth step.

Semantics (`ndc.z` through `V_refl`): `y = 0.02` → 0; `y = 0.50` → +0.0045; `y = 1.00` → +0.109;
`z_cam = 5000` → +0.200 (asymptote `P[2][2] = 0.2085`); below the plane → **negative**, clipped. So
the reflection depth buffer is compressed into `ndc.z ∈ [0, 0.21]`, is **not interchangeable** with
the main one, and **the oblique projection is the reflection clip** — there is no separate
clip-plane state to port.

**Port recipe (step 2):**

```csharp
// P = the camera's infinite-far projection exactly as FUN_141c6d430 builds it
// n_cam,d_cam = world plane (0,1,0,-0.02) in camera space of the MIRRORED view
P_oblique = P;
P_oblique.M02 = 0f;  P_oblique.M12 = n_cam.y;  P_oblique.M22 = n_cam.z;  P_oblique.M32 = d_cam;
// M23 and M33 stay (1, 0)
```

Assert: `ndc.z(y_world = 0.02) ≈ 0` and `max|P_oblique − captured| < 1e-3` for 100367.

### 5.6.4 Culling and winding

```
terrain.fxh:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
terrain.fxh:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
terrain.fxh:2296      SetStateBlock(sbTerrainReflectionCW,  0);
terrain.fxh:2297      SetStateBlock(sbTerrainReflectionCCW, 1);
                                         (identical pair at :2321-2322 in TerrainReflectionDetailed)
```

`CullMode` is a real keyword of the engine's `.fxo` state-block language: the parser `FUN_141ce2c30`
inserts it (`0x141ce3187 LEA` of `0x1451ecf38 "CullMode"`, alongside `ZEnable`/`ZFunc`/…).

Every terrain technique sets **two** state-block slots (`:2116-2117`, `:2153-2154`, `:2178-2179`,
`:2206-2207`, `:2228-2229`, `:2252-2253`, `:2274-2275`, `:2296-2297`, `:2321-2322`). The default
block `sbTerrain` (`:1984`) has **no `CullMode`**; the companion `sbTerrainCW` (`:2004`) adds
`CullMode = CW`. The pair is "authored winding" vs "the other winding". What is special in the
**reflection** pair is the *order*:

```
main / shadow / normals depth :  slot 0 = <Block>,    slot 1 = <Block>CW      (:2116-2117, …)
reflection                   :  slot 0 = <Block>CW,  slot 1 = <Block>CCW     (:2296-2297, :2321-2322)
```

The reflection techniques are the **only** ones that give slot 0 an explicit `CW` and slot 1 an
explicit `CCW` — the two sides are **swapped** relative to every other terrain pass, which is exactly
what a determinant `−1` view needs.

Port rule: keep geometry, index buffers and `cbTerrainRenderParams` unchanged; **flip the cull side**
in the reflection run (toggle `FrontCounterClockwise`, or swap `CULL_MODE_BACK` ⟷ `_FRONT`). Do not
disable culling to "make it look right". Depth state is the main pass's, `LESS_EQUAL` with writes on,
in the oblique range. *Not measured:* the concrete `D3D12_CULL_MODE` values in the captured command
list — `draws.jsonl` does not record rasteriser state, and getting it needs a RenderDoc replay of the
2.4 GB capture (`tools\rdc\rd_dump_draw.py`, not run). The shipped-file evidence gives the rule.

### 5.6.5 `cScreenReflectEnabled` / `cScreenReflectResFactor`

Both are written into `cbPerFrame` by `PackPerFrameConstants` (`0x141e680dd…0x141e6811b`):

```
0x141e680dd  MOV RBX,qword ptr [0x1462bc798]     ; settings singleton
0x141e680e4  MOV RAX,qword ptr [RBX + 0x70]      ; screen-reflect settings object
0x141e680e8  CMP byte ptr [RAX + 0x8],0x0        ; enabled flag
0x141e680ee  MOVAPS XMM0,XMM15                   ; (1.0f) when set
0x141e680f4  XORPS XMM0,XMM0                     ; else 0.0f
0x141e68100  MOVSS dword ptr [RDI + 0x104],XMM0  ; cbPerFrame.cScreenReflectEnabled
0x141e6810c  MOV EAX,dword ptr [RAX + 0xc]       ; resource factor
0x141e6810f  MOV dword ptr [RDI + 0x108],EAX     ; cbPerFrame.cScreenReflectResFactor
0x141e68115  MOV EAX,dword ptr [RSI + 0x3e8]     ; frame counter
0x141e6811b  MOV dword ptr [RDI + 0x10c],EAX     ; cbPerFrame.cScreenReflectFrameCounter
```

So the only proven exe consumer of the factor is the constant-buffer field (the SSR shaders read it).
**It does not size the planar reflection map.** Measured (100367):

| target | size | = back buffer × |
|---|---|---|
| `616` / `617` (main colour + depth) | 3840×2160 | 1.0 |
| `2D Render Target 774` (`RT_REFLECTION_MAP_COLOR`) | 3840×2160 | **1.0** |
| `2D Depth Target 775` | 3840×2160 | 1.0 |
| `2D Render Target 776` (`RT_REFLECTION_MAP_TEMP`) | 3840×2160 | 1.0 |
| `417–422` (`cScreenReflectMap` 421, `…NormalMap` 418, post chain) | 1920×1080 | **0.5** |

`cbPerFrame.cBackBufferSize = (3840, 2160)`, `cScreenReflectEnabled = 1.0`,
`cScreenReflectResFactor = 0.5`, `cScreenReflectFrameCounter = 100367`. Which code multiplies the
factor into the SSR target sizes is **UNKNOWN**; the planar map is not scaled by it.

### 5.6.6 The blur, and where its result goes

`water_reflection.fx` is loaded at `0x141ec4d9e LEA RDX,[0x14520dfc0]` into the technique set at
`waterRenderer+0x80` (`FindTechniqueSetByName`, `0x141ec4c30`).

```
water_reflection.fx:98-118
renderstateblock sbWaterReflection { ZEnable = FALSE; }
technique tWaterReflection
{
    RenderTarget = RTT_WATER_REFLECTION;      // = RT_REFLECTION_MAP_TEMP, 776
    Topology     = TriList;
    VertexLayout = PostEffectVertex;
    pass p0 { SetStateBlock(sbWaterReflection); SetVertexShader(vsWaterReflection()); SetPixelShader(psWaterReflection()); }
}
water_reflection.fx:36-40   vsWaterReflection: output.Position = float4(input.Position, 1.0)
```

`cMipMapLevel` is a **root constant, not a descriptor** (`water_reflection.fx:9-12`,
`root_constant12 cbuffer cbWaterReflection { float cMipMapLevel; }`) — which is why the string
`cbWaterReflection` (`0x145200bb0`) has **zero** references in the exe: the engine writes root 32-bit
constant **slot 12** as one float. The capture confirms a dedicated buffer rather than a ring slice:
`cbWaterReflection` = `ResourceId::1551`, offset **0** in both blur draws (compare `cbPerFrame` at
offset 219283456 inside a ~209 MB ring buffer).

Measured dispatch: `DrawInstanced`, **6 indices**, 1 instance, no depth, target 776, VS
`ResourceId::1552` / PS `1553`, two draws (16669, 16681). `cMipMapLevel` is **0.0 then 1.0** in all
eight frames that run the pass (`CAPTURE-WATER-EVIDENCE.md` §5.1 — this corrects the "single binding,
mip 0" record). Each result is `CopyTextureRegion`'d back into **774 mips 1 and 2** (corrected
2026-11-14 #7). The blur input is 774 itself.

The 10 taps and alpha rule must be ported verbatim (`water_reflection.fx:50-92`):

```
texelSize  = 1/texSize
texCoords  = input.TexCoord + float2(0, texelSize.y * 2.0)      // global +2 texel upward shift
offsets[0] = ( 1,  0)·texel      offsets[5] = (0,  -4)·texel
offsets[1] = ( 0,  1)·texel      offsets[6] = (0,  -7)·texel
offsets[2] = ( 1,  1)·texel      offsets[7] = (0, -10)·texel
offsets[3] = ( 0, -1)·texel      offsets[8] = ( 3,  0)·texel
offsets[4] = ( 0, -2)·texel      offsets[9] = (-3,  0)·texel

output.Color = 0; colorSampleCount = 0;
for i in 0..9:
    s = SAMPLETEXTURE2D_LOD(cTexture0, cPointClampSampler, RENDERTARGETCOORDS2D(texCoords + offsets[i], false), cMipMapLevel)
    useSample = step(0.001, s.a)
    output.Color.rgb += s.rgb * useSample
    colorSampleCount += useSample
    output.Color.a   += s.a
output.Color.rgb /= (colorSampleCount + 0.0001)
output.Color.a   /= 10.0
```

**RGB = mean of the taps whose alpha is ≥ 0.001** (empty taps excluded from the divisor), **A = plain
mean over all 10**. **No hidden constant:** `0.001f` occurs 8 times as a float; a scan of every
RIP-relative float-load encoding (`F3 0F 10`, `F2 0F 10`, `0F 28`, `66 0F 6F`, `C5 FA 10`, `C5 F8 28`
with `mod=00 rm=101`) over all executable sections resolves readers for only one (`0x14550d460`, 42
sites), none inside the reflection/water functions examined (`0x141d1a460`, `0x141d1a1b0`,
`0x141d1aa10`, `0x141d1b850`, `0x141ec3b70`, `0x141ec4c30`, `0x141c39500`, `0x141de4c10`). The
`0.001`, the 10 taps, the 2-texel shift, the `+0.0001` epsilon and the `/10` are shader-side only.

The targets are created by the water renderer's init/resize `FUN_141ec2550` (called from
`0x141ec258e`; resize path `0x141ec5521`); `FUN_141ec3b70` is the creator:

```
0x141ec3cfb  MOV dword ptr [RSP+0x54],0x2        ; descriptor field
0x141ec3d03  MOV dword ptr [RSP+0x60],0x8        ; descriptor field
0x141ec3d0b  MOV qword ptr [RSP+0x58],0x1b       ; 27 = RGBA16F
0x141ec3ce5  MOVSS XMM0,dword ptr [R12+0xf0]     ; R12 = [0x1462bc5e8], size source
0x141ec3cef  MOVSS dword ptr [RSP+0x64],XMM0     ; size slot A
0x141ec3cf5  MOVSS dword ptr [RSP+0x68],XMM0     ; size slot B
0x141ec3d33  LEA RDX,[0x14520de18]  'RT_REFLECTION_MAP_COLOR'
0x141ec3d44  MOV dword ptr [RSP+0x50],0x3        ; mip count = 3
0x141ec3d50  MOVSS XMM0,dword ptr [R12+0xf0]
0x141ec3d5a  MOVSS dword ptr [RBP-0x2c],XMM0     ; depth size slot A
0x141ec3d5f  MOVSS dword ptr [RBP-0x28],XMM0
0x141ec3d73  MOV dword ptr [RBP-0x34],0x3        ; mip count = 3
0x141ec3d95  LEA RDX,[0x14520de30]  'RT_REFLECTION_MAP_DEPTH'
0x141ec3ef6  LEA RDX,[0x14520de48]  'RT_REFLECTION_MAP_TEMP'
```

`mip count = 3` is confirmed twice: by `0x141ec3d44`/`0x141ec3d73` and by the capture. The format
enum values (`8`, `0x1b`, `2`) are written but their enum meaning is not decoded — the DXGI formats
above are measured. `RT_WATER_PARTICLES_MAP_*` is created by the same function for water spray, not
for the reflection.

### 5.6.7 Port checklist (each line verifiable on its own)

| # | item | assert |
|---|---|---|
| 1 | mirrored view | `V_mirror = R(0.02)·V_main`; `V_mirror.row1 == -V_main.row1`; `det = -1`; `V_mirror.row3 == V_main.row3 + 0.04·V_main.row1` |
| 2 | eye fields | `cbCamera.cCamPosition.y == -eye.y` exactly; `cCamLookAt.y == -lookAt.y`; **`cCamDirection` is not used** |
| 3 | `Unmirrored` | `cMtxViewUnmirrored = V_main`; `cMtxViewProjUnmirrored = V_main · P_oblique` |
| 4 | oblique projection | `P[2]=0, P[6]=n_cam.y, P[10]=n_cam.z, P[14]=d_cam`, `P[7]=0, P[11]=1, P[15]=0`; `ndc.z(y=0.02)=0`, `ndc.z(∞)=0.2085` |
| 5 | clip | there is **no** separate clip plane; `ndc.z < 0` below `y = 0.02` does the clipping |
| 6 | cull | cull side swapped for the reflection run; depth `LESS_EQUAL` + write |
| 7 | content / order | model → prop → terrain(3/7, then 4/8) → cloth → particle, all into the reflection targets; only terrain drew in every capture |
| 8 | blur | 10 taps + 2-texel shift + `alpha ≥ 0.001` RGB mean, `A/10`; `cMipMapLevel` 0.0 then 1.0; results copied into colour mips 1-2 |
| 9 | water | §4.3 verbatim, `DecompressLDR` matched to the terrain PS's compress flag, crop factor printed |
| 10 | print | mirror height `0.02` (engine value, not data), the `cCamDirection` bug, the `0.04` inconsistency, and `RenderOmission` for anything missing |

**Acceptance:** a low camera shows the island mirrored in the sea, shrinking with distance and breaking
up on wave slopes; `ISLAND_NO_WATER_REFLECTION=1` removes exactly that; the frame diff is confined to
water. A run that reproduces the mesh but not these ten assertions is not a port of this feature.

---

## 6. The FFT: what runs, on what, in what order

### 6.1 Proven dispatch sizes

* `InitWaveHeightMap` (tech 7): `(**(code **)(*plVar3 + 200))(plVar3,0x20,0x20,1)` — 32×32 groups
  (`dump:3026`), `numthreads(16,16,1)` (`water_ocean.fx:1032`) → 512×512. Never dispatched in a
  captured frame.
* `UpdateWaveSpectrumCS` (tech 8): same, `dump:3053`.
* `OceanFFTWrapUp` (tech 11): `(...)(plVar5,0x10,0x10,1)` — 16×16 groups (`dump:2906`),
  `numthreads(32,32,1)` (`:1196`) → 512×512.
* The 6 radix-8 stages: `FUN_141d14860`, group counts `0x8000, 0x1000, 0x200, 0x40, 8, 1`
  (`renderer.c:172305-172360`), `numthreads(COHERENCY_GRANULARITY=128,1,1)` (`:1129`). The captured
  dispatch is **768×1×1 at 128 threads** per stage (corrected: the exe's guard is 98,304 threads —
  §6.4).
* `OceanGradients` / `OceanGradients2` (tech 2/3): `(plVar2,0x20,0x20,1)` — 32×32 groups of 16×16
  (`dump:3116`), technique index `(param_2 ^ 1) + 2` (`dump:3089`) → 512×512.

The **large-wave displacement map, both gradient maps and the wave-height chain are GPU compute,
512×512**, re-computed every frame from `cWaveTime`. The two *small-wave* 3D maps are shipped
textures, loaded by name (`FUN_141d16800`: `FUN_140051850(...,L"data/graphics/effects/water/
waves_small_xz.dds")` at `d_141d16800.c:61`, stored at `param_1+0x170`; `waves_small_y.dds` at `:71`
→ `+0x178`), called once per frame from `FUN_141ec2550:61`. There **is** a CPU FFT
(`FUN_141d16f00`): it writes into mapped staging memory (`*(longlong*)(param_2+2)` /
`*(longlong*)(param_3+2)` are the mapped base pointers; row pitch `*param_2`, slice pitch
`param_2[1]`), `fVar12 = ((float)param_4 / 48.0) * 6.2831855` (`d_141d16f00.c:24` — **48 slices**),
six `FUN_141d15260` radix-8 stages (`:29-34`), and 4 B/texel RG16F for XZ plus 2 B/texel R16F for Y
(`:71`, `:111`). It feeds the five `OceanSimulator WaveHeightStagingTexture` (1×1, R16_FLOAT,
`FUN_141d16800`), i.e. a **readback path**, not the render.

### 6.2 The buffers, and the two sizes larger than 512²

| # | target | type | size / stride | written by | read by |
|---:|---|---|---|---|---|
| T1 | H(0) height field | `RWStructuredBuffer<uint>` (2 × f16 per element) | **≥ 264,705 elements = 1,058,820 B**; engine create 0x102810 B | `InitWaveHeightMap` p1 (`cDstData` u0) | `UpdateWaveSpectrumCS` p0 (`cSrcData` t0) |
| T2 | Ω (dispersion) | `RWStructuredBuffer<float>` | **≥ 264,188 elements = 1,056,752 B**; engine create 0x102810 B | `InitWaveHeightMap` p3 (`cDstOmega` u1) | `UpdateWaveSpectrumCS` p3 (`cSrcOmega` t1) |
| T3 | FFT scratch (`Fft512Temp`) | `RWStructuredBuffer<uint>` | **786,432 elements = 3,145,728 B** = 3 × 512² uints: H(t)@0, Dx@262144, Dy@524288; engine creates two, `OceanSim_Ht(SB)` and `OceanSim_Dxy(SB)`, 0x300000 B each | `UpdateWaveSpectrumCS` p1 writes all three blocks; the radix passes ping-pong the whole buffer | radix p1; `OceanFFTWrapUp` p0 |
| T4 | large-wave displacement | `RWTexture2D<float4>` | **R16G16B16A16_FLOAT, 512×512, 1 mip**; 3-slot ring (548/546/547) | `OceanFFTWrapUp` p2 | `OceanGradients2` p1; `vsWaterFFT` |
| T5 | large-wave gradients | `RWTexture2D<float4>` | R16G16B16A16_FLOAT, 512×512, **6 mips in the capture** (5 mip-generator dispatches) | `OceanGradients2` p2 | `psWaterFFT` t4, detail `:299` |
| T6 | small-wave gradients | `RWTexture2D<float4>` | same; 6 mips | `OceanGradients` p2 | `psWaterFFT` t11 (t13 with physical waves), caustics at LOD 1 |
| T7 | `cWaveHeightsFFT` | `Texture2D` (`RenderTarget = R16F`) | **size UNKNOWN** | `OceanWaveHeightsBlur_1/2` (render) | no shipped surface (`DATA.md` §8) |

`csInitWaveHeightMap` writes with a **row pitch of `ACTUAL_DIM + 4 = 516`**, transposed
(`water_ocean.fx:1050-1055`); `csUpdateWaveSpectrum` reads with the same pitch and reads the H(−k)
mirror from the padding row/column (`:1086-1087`). Max `in_index` = 511·516 + 511 = **264,187**;
max `in_mindex` at (0,0) = 512·516 + 512 = **264,704**. A 512² allocation is 2,561 elements (10,244 B)
short and reads past the end; indices 262,144…264,704 are the padding that init never writes, so the
buffer must be **cleared before the first dispatch**. **Do not "normalise" the transpose** — the two
passes agree only because init's dot-x is the spectrum's dot-y.

### 6.3 The compute chain, resource by resource

```
cbHeightMapInit (6 floats, §5.2)
        │
        ├─ InitWaveHeightMap  → FFT_WAVE_HEIGHTS0/1   (Phillips H0 + omega, water_ocean.fx:1032-1078)
        ├─ UpdateWaveSpectrumCS → Fft512Temp(SB)      (H0 → H(t) → Dx,Dy at +262144, +524288; :1084-1125)
        ├─ FftCS1/FftCS2 ×6   → Fft512Temp(SB) ping-pong (radix-8, :1129-1192)
        ├─ OceanFFTWrapUp     → FFT_LargeWaveDisplacement%d = float4(dx,dy,dz,1) (:1196-1212)
        ├─ OceanGradients     → FFT_GradientsTex0 = float4(gradient, 0, fold²)   (:852-892)
        └─ OceanGradients2    → FFT_GradientsTex1 (same, for the 2D map, :896-932)
```

### 6.4 The radix record — `{cOStride, cIStride, cPStride, cPhaseBase, cThreadCount}`

`FUN_141d14ae0` builds one **0x14-byte** record per stage at `0x141d14c25..0x141d14cd5` (stride proven
by the five phase stores `+0x14, +0x28, +0x3c, +0x50, +0x64, +0x78`). Every immediate, in store order:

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

`EAX` is `size << 18 >> 3` (`0x141d14c1a`: `MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3`) with
`size = 3` written by the caller at `0x141d158e7` — **98,304**. It is stored at `[RBX+0x4]` and once
per record.

| stage | technique | A = `cOStride` | B = `cIStride` | C = `cPStride` | `cPhaseBase` | `cThreadCount` |
|---|---|---|---|---|---|---|
| 1 | `csRadix008A_1` | 0x8000 | 0x8000 | 0x200 | 0xb7c90fdb | 98,304 |
| 2 | `csRadix008A_1` | 0x8000 | 0x1000 | 0x200 | 0xb9490fdb | 98,304 |
| 3 | `csRadix008A_1` | 0x8000 | 0x0200 | 0x200 | 0xbac90fdb | 98,304 |
| 4 | `csRadix008A_1` | 0x0040 | 0x0040 | 0x001 | 0xbc490fdb | 98,304 |
| 5 | `csRadix008A_1` | 0x0040 | 0x0008 | 0x001 | 0xbdc90fdb | 98,304 |
| 6 | `csRadix008A_1` | 0x0040 | 0x0001 | 0x001 | 0xbf490fdb | 98,304 |

Phase decode: `0xb7c90fdb = −π/4/32768`, `0xb9490fdb = −π/4/4096`, `0xbac90fdb = −π/4/512`,
`0xbc490fdb = −π/4/64`, `0xbdc90fdb = −π/4/8`, `0xbf490fdb = −π/4` (i.e. `−π/4 / cIStride`). The
A→`cOStride`, B→`cIStride`, C→`cPStride` assignment is forced by the shader: `imod = tid & (cIStride−1)`
(`:1140`) fixes the fetch stride, `omod = tid & (cOStride−1)` (`:1148`) the store stride,
`p = tid & (cIStride−cPStride)` (`:1146`) the twiddle index. **Composition:** the CPU reproduction in
`tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT` maps a single input plane
wave to **one** output bin of height 262,144 = N, with no other bin above 5 %; every other assignment
of A/B/C leaves 34 to 20,479 bins above 5 %, and using `csRadix008A_2` (no twiddle) for stages 4-6
leaves 10.

`cThreadCount` is 98,304, not 32,768: the exe computes it from the buffer's block count, the caller
writes `size = 3`, and the address arithmetic of every stage repeats per plane — stage 1's `iaddr`
covers 0…262,143 for threads 0…32,767, 262,144…524,287 for 32,768…65,535 and
524,288…786,431 for the rest. So **each of H(t), Dx and Dy is transformed independently**, both
choppy planes are transformed too, and `OceanFFTWrapUp` reads the *transformed* Dx/Dy (a spatial
field), not raw spectra. An **even** number of stages is required (`8⁶` is even). The engine's
`Dispatch` call site for the radix passes is still not located, so 768 groups (98,304/128, the guard
exactly) is derived from the record and the shader's guard.

### 6.5 Bindings per technique (registers from the RDEF, not from the source)

| technique | p0 | p1 | p2 | p3 |
|---|---|---|---|---|
| `InitWaveHeightMap` | table: CBV b0×8, SRV t0×28, UAV u0×1 (space **1**, the global table; only `cbPerFrame` b0 is read, for `cWindDirection`) | **root UAV** u0 = `cDstData` | table CBV b0 = `cbHeightMapInit` | table **UAV b1** u1 = `cDstOmega` |
| `UpdateWaveSpectrumCS` | **root SRV** t0 = `cSrcData` | **root UAV** u0 = `cDstData` | table CBV b0 = `cbOceanFFT` | table SRV t1 = `cSrcOmega` |
| `FftCS1` / `FftCS2` | root CBV b0 = `cbFFTPerCall` | root SRV t0 = `cSrcData` | root UAV u0 = `cDstData` | — |
| `OceanFFTWrapUp` | root SRV t0 = `cSrcData` | table CBV b0 = `cbOceanFFT` | table UAV u0 = `cDstDataTex` | — |
| `OceanGradients` | table CBV b0 | table SRV t0×**2** = the two 3D volumes | table UAV u0 | — |
| `OceanGradients2` | table CBV b0 | table SRV t0 = `cLargeWaveDisplacementMap` | table UAV u0 | — |

The HLSL explains the table/root split by itself: resources marked `root_descriptor12`
(→ `root_descriptor` under `DIRECTX12`, `defines.fxh:102-107`) become root descriptors, plain
`shared` resources become descriptor-table entries — and those are exactly the root parameters above.
`cbOceanFFT` has **no** `register()` in the source (`constants_water.fxh:28`), so its register is
**per technique**: b0 in every compute technique, b2 in both graphics stages. A binding table keyed by
name alone is therefore wrong.

### 6.6 Barriers

States are the ones the shipped artifact declares per binding (`ConstantsUAV` items carry
`ResourceStates = 0x08` `UNORDERED_ACCESS`, non-pixel SRVs `0x40`, pixel SRVs `0x80`, both `0xC0`).
Use **transition barriers** (one per resource per role change) — a `UAVBarrier` alone does not change
state. Every consecutive pair in the order below needs exactly this:

| after | resource | from → to | why |
|---|---|---|---|
| Init | T1 | UAV → NON_PIXEL_SHADER_RESOURCE | read as `cSrcData` in Update |
| Init | T2 | UAV → NON_PIXEL_SHADER_RESOURCE | read as `cSrcOmega` |
| Update | T3 (dst) | UAV → NON_PIXEL_SHADER_RESOURCE | stage 1's source |
| each radix stage | old dst → new src | UAV → NON_PIXEL_SHADER_RESOURCE | stage *n+1* reads what *n* wrote |
| each radix stage | new dst | NON_PIXEL_SHADER_RESOURCE → UAV | the buffer that was *n−1*'s source is now written |
| stage 6 | T3 (block 0 + Dx/Dy) | UAV → NON_PIXEL_SHADER_RESOURCE | read by wrap-up |
| wrap-up | T4 | UAV → NON_PIXEL_SHADER_RESOURCE | read by `OceanGradients2` and `vsWaterFFT` |
| gradients | T5, T6 | UAV → PIXEL_SHADER_RESOURCE | read by `psWaterFFT` |

T4 needs no *pixel* transition: the shipped pixel shader never declares `cLargeWaveDisplacementMap`
(checked in all 6 `psWaterFFT` variants) — only `vsWaterFFT` reads it, at `0x40`. If the viewer's own
pixel shader samples it, that is a viewer binding and needs `PIXEL_SHADER_RESOURCE` for the draw.
No `UAVBarrier` is needed beyond those transitions.

Order (each step independently checkable):

```
1  InitWaveHeightMap     32×32×1 groups  → T1 (u0), T2 (u1)
2  UpdateWaveSpectrumCS  32×32×1 groups  → T3 (u0)     reads T1 (t0), T2 (t1)
3  radix stage 1 … 6     (98,304 threads = 768 groups) → T3, ping-pong A/B
4  OceanFFTWrapUp        16×16×1 groups  → T4 (u0)     reads T3: block 0 + Dx + Dy
5  OceanGradients2       32×32×1 groups  → T5 (u0)     reads T4 (t0)
6  OceanGradients        32×32×1 groups  → T6 (u0)     reads the shipped 3D volumes — independent of 1-5
   (+ 5 csGenerateMipsTex2D per map, in the captured frame)
7  WaterFFT_TriStrip/TriList  draw        reads T4 (vertex), T5 + T6 (pixel)
```

---

## 7. FFT output and world scale

### 7.1 Answers

1. **`1e-8` is applied once, on the CPU**, to `<WaveAmplitude>` (`0x141d1834b`, §0.1 C1).
2. **5e-9 (a 0.5 amplitude) is correct.** With `a = 5e-9` the shipped spectrum produces a height field
   of **±150 FFT units** (rms ≈ 40) and a gradient map of **±18 (rms ≈ 2.5)**, measured twice:
   the shipped bytecode in our own port and a numeric reproduction of the shipped formulas (§7.3).
3. **One texel of `cOceanGradients*` holds the 2-texel central difference of the height field, in FFT
   units** — not a normal, not a unit slope, and **not multiplied by `cDisplacementScale`**
   (`water_ocean.fx:880`, `:920`). `psWaterFFT` divides it by `cTexelLengthX2` (`:282`), which is
   *exactly the same 2 texels expressed in FFT units* (`= 2·patch/512 = 16`, `0x141dab2c1`-`d1`). The
   normal is **scale-free and dimensionally closed**; no factor is missing at `:282`.
4. **The world-unit scale is applied in one place only — the displacement path**:
   `cDisplacementScale` (= desc `+0x4`, `0x141dab33a`) in `functions_water.fxh:81`, `:99`,
   `water_ocean.fx:145`, `:967`, and the vertex displacement `:160`. The gradient/normal path never
   sees it. Measured consequence: the geometry moves ±0.6 unit while the shading normal carries the
   full 9° slope — the sea is *deliberately* almost flat geometrically and detailed in shading.
5. **Inside 320 world units the slope must come from the gradient maps; beyond it the FFT contributes
   exactly zero, by design.** `blendFactor = AbsPow(saturate((320 − dist2D)/285), 4)` (`:135-136`),
   `grad = lerp(perlin, grad, blendFactor)` (`:268`). What is left at distance is the **perlin
   gradient** (`:260-268`, ≈3.2° rms) and nearer than that the *mip-filtered* gradient map.
6. **Measured state: the FFT works near and dies at the horizon.** A/B with `ISLAND_NO_WATER_FFT=1`:
   near water changes by up to **116/255** on 18.8 % of pixels; the water band at the top of the same
   frame changes by **max 1/255**. The port is not missing an amplitude factor — the far field gets no
   slope because (a) `:268` hands over to perlin at 320 units, and (b) the mip-selected sample of a
   zero-mean gradient field is 0.
7. **The one shipped-state difference we can act on is the sampler**: the engine reads the *large-wave*
   gradient with `cAnisoWrapSampler` (`:249`; `DEFINESAMPLER(…ANISOTROPIC…, s8)` `constants.fxh:358`,
   `MaxAnisotropy = 8` `defines.fxh:241`), we read it with an isotropic sampler
   (`MaxAnisotropy = 1`, `WaterPass.cs:549`). At a grazing view the isotropic LOD follows the view axis
   and destroys the across-view detail — exactly the large-wavelength slope. §7.5 gives the two-line
   change. **It will not restore a slope at 1 km** — nothing can, the shipped shader has none there
   (item 5) — the horizon needs the reflection / sky path (§4.3).

### 7.2 The spectrum as shipped

| term | shipped line | value / form |
|---|---|---|
| amplitude `a` | `functions_water.fxh:340` via `cWaveAmplitude` | `<WaveAmplitude> × 1e-8` (0.5 → **5e-9**; code default 0.35 → 3.5e-9) |
| gravity | `constants_water.fxh:11` | `GRAV_ACCEL 981.0` — the comment says **cm/s²** |
| wind speed `v` | `:340` via `cWaveWindSpeed` | `<WaveSize>` = **850** caribic (code default 900) |
| `l = v²/g` | `:333` | 736.5 (in the length unit of `1/K`) |
| `w = l/minWaveSize` | `:336` | 736.5/1000 = 0.7365 |
| directional damping | `:344` | `cWaveWindDamping` = **0.3**, applied when `K·W < 0` |
| wave vector | `water_ocean.fx:1050-1051` | `K = (i − 256)·2π/4096`, i ∈ [0,512) → \|K\| ≤ 0.3927, **512² modes** |
| `φ = sqrt(Phillips)` | `:1053` | `phil = sqrt(phillips)` |
| gaussian | `functions_water.fxh:307-326` | TEA hash (`functions.fxh:645`), `% cWaveSeed`, seed **130** |
| `H(0)` | `:1058-1059` | `phil · Gauss(...) · HALF_SQRT_2` (0.7071068) |
| dispersion | `:1077` | `ω = sqrt(GRAV · \|K\|)` |
| time | `:1095` | `sincos(ω · cWaveTime / **0.13**)` |
| `H(t)` | `:1098-1099` | `h0(k)e^{iωt} + h0(−k)e^{−iωt}` |
| `Dx, Dy` | `:1116-1117` | `(ht.y·kx, −ht.x·kx)` and `(ht.y·ky, −ht.x·ky)` with `k` normalised |
| wrap-up | `:1206-1211` | `dx = Dx.x·sign·cChoppyScale`, `dy = Ht.x·sign`, `dz = Dy.x·sign·cChoppyScale`, `w = 1` |

This is the classic Tessendorf/NVIDIA `CSFFT512x512` formulation with a JONSWAP-free Phillips
spectrum. **There is no JONSWAP term anywhere in the water shaders** (scan: `grep -i jonswap` over
`fx/water_ocean.fx`, `fx/water_physical_waves.fx`, `fx/water_inland_water.fx`,
`include/functions_water.fxh`, `include/constants_water.fxh` → 0 hits). The two shaping factors are
the `K·W` squared directional term and the `exp(−K²w²)` short-wave damping. The **inverse transform is
unnormalised**: none of `csRadix008A_1`, `csRadix008A_2`, `csOceanFFTWrapUp` divides by N — which is
why the measured magnitudes below are 100× the "physics" ones.

Every multiply in the five compute functions, and what it is:

| line | expression | is it a scale? |
|---|---|---|
| `:1050-1051` | `K = (i − dim/2)·(2π/patch)` | geometry of the spectrum |
| `:1058-1059` | `phil · Gauss · HALF_SQRT_2` | normalises the two real gaussians; not a height scale |
| `:1077` | `GRAV · \|K\|` | dispersion |
| `:1095` | `ω·t/0.13` | phase clock |
| `:1114-1117` | `kx·rsqr_k` etc. | unit-vector normalisation |
| `:1206-1208` | `· sign · cChoppyScale` | horizontal only (`.xz`); `dy` is *not* scaled |
| `csOceanGradients(2)` `:880-891`, `:920-931` | `* cGridLen * 0.45` on `Dx/Dy` only | Jacobian fold metric; **not** on `gradient` |

So: **one spectrum scale (`1e-8`), one horizontal choppiness scale (`cChoppyScale`), one artist fold
constant (`0.45`) — nothing else.**

### 7.3 What each map holds, and where the world scale is applied

`cLargeWaveDisplacementMap` (`:1196-1212`) = `float4(dx, dy, dz, 1)` = (choppy x, **height**, choppy
z), all three in the **same FFT unit as `cWaveAmplitude`**. The checkerboard `sign_correction` is the
FFT's `cos(π(m1+m2))` phase, not a sign convention to be "fixed".

`cSmallWaveGradientMap` / `cLargeWaveGradientMap` (`:852-932`):

```hlsl
// water_ocean.fx:879-880 (comment is the engine's own)
// Do not store the actual normal value. Using gradient instead, which preserves two differential values
float2 gradient = {-(displaceRight.y - displaceLeft.y), -(displaceFront.y - displaceBack.y)};
cDstDataTex[dtID.xy] = float4(gradient, 0, fold * fold);
```

One texel = the **central difference of the height channel over two texels, in FFT units**. `.a` =
`max(1−J,0)²` (Jacobian fold; consumers: the sub-surface scatter at `:561` and the foam crests in
`water_physical_waves.fx:155-156`).

The world scale sites:

| site | expression | effect |
|---|---|---|
| `functions_water.fxh:81` | `return displacement * cDisplacementScale;` | `GetFFTWaveDisplacement` |
| `functions_water.fxh:99` | `return displacement * cDisplacementScale;` | `GetFFTWaveHeight` |
| `water_ocean.fx:145` | `perlin *= cDisplacementScale * wavesBlockedByBuildings;` | far-field height |
| `water_ocean.fx:160` | `posLocal.xyz += displacement.xyz * shallowFac * shallowFac;` | the vertex move |
| `water_ocean.fx:967` | `displacement *= cDisplacementScale * cUVScale;` | FFT unit → **uv** for the height blur |
| `water_ocean.fx:129` | `uvCoords = posLocal.xz * cUVScale + cUVOffset;` | world → map uv |

`cDisplacementScale` is copied from the ocean descriptor (`0x141dab33a MOV [RDI+0xe0],ECX`,
`ECX = [desc+0x4]`), and `cUVScale` is derived from it (`0x141dab2e0`/`:e5`/`:fc` →
`1/(patch · dispScale)`, stored `0x141dab309`). **Consequence:** the geometry is displaced by `h/256`
while the shading normal uses `h` against a 2-texel baseline in the same FFT unit. The sea's *shape*
is ~flat by design; its *look* is the gradient. A viewer with the gradient maps but no displacement
can still look exactly like the game.

### 7.4 Measurements

Literals (`const`, all first-hand):

| address | value | used at |
|---|---|---|
| `0x14550d410` | `9.99999993922529e-09` | `0x141d1834b` (amplitude ×1e-8) |
| `0x14550d46c` | `0.001953125` = 1/512 | `0x141dab2c5` (texel length) |
| `0x14550ded0` | `512.0` | `0x141dab301` (`cGridLen = 512/patch`) |
| `0x14550d868` | `1.0` | `0x141daaf95` (the 1 in `1/(patch·dispScale)`) |
| `0x14550d520` | `0.04` | `0x141daaff8` (caustics offset clock) |
| `0x14550da78` | `2.2` | `0x141dab0ba` (`pow(colour, 2.2)`) |

Shipped bytecode in our own port (`ISLAND_WATER_FFT_READBACK=1`, the game's own `.fxo`):

```
readback final 3-plane scratch H(t)   min -157.75  max 157.125        (post-FFT height, 512^2)
readback cLargeWaveDisplacementMap    min (-165.875,-157.75,-66.06,1) max (144,140.25,74.69,1)
readback cLargeWaveGradientMap  L0    min (-15.03,-11.31,0,0)         max (17.91,9.81,0,1.584)
readback cSmallWaveGradientMap  L0    min (-15.45,-10.29,0,0)         max (16.05,12.27,0,1.485)
```

Independent numeric reproduction of the shipped formulas (numpy: `csInitWaveHeightMap` +
`csUpdateWaveSpectrum` + an unnormalised 2-D inverse DFT + `csOceanGradients2`'s central difference +
`:282`):

| amp | wind | t | rms h | max\|h\| | mean\|grad\| | p99\|grad\| | tilt std | tilt p99 |
|---|---|---|---|---|---|---|---|---|
| 5e-9 | 850 | 0 | 39.2 | 116.6 | 2.23 | 7.10 | 5.34° | 23.9° |
| 5e-9 | 850 | 10 | 42.5 | 129.6 | 2.43 | 6.91 | 4.93° | 23.4° |
| 5e-9 | 850 | 37.5 | 40.9 | 103.4 | 2.51 | 6.39 | 4.71° | 21.8° |
| 3.5e-9 | 850 | 0 | 32.8 | 97.5 | 1.86 | 5.94 | 4.53° | 20.4° |

(The `3.5e-9` rows are the exe's *code default* amplitude — 0.35 — i.e. what the engine would use with
no document; 0.7× the document value, as expected for a linear-in-`a` spectrum.) Reproduction vs
readback: max|h| 103-130 vs 157, mean|grad| 2.2-2.5 vs L0 extremes ±18 (a max, not a mean). Same
order, two independent paths → **the FFT output magnitude is established, and it is plenty.**

The shipped far-field texture `data/graphics/effects/noise/perlin_noise.dds` (D3DFMT 113 =
A16B16G16R16F, 64×64, mip 0, measured): `.R` rms 0.15875, `.G` rms 0.15749, `.B` 0, `.A` (height) rms
0.38692; `|.xy|` of one texel rms 0.2236 / p99 0.4649 / max 0.6216; three octaves × `cPerlinGradient`
(2.0, 2.2, 2.6) → `|grad| ≈ 0.88` → `atan(0.88/16) = 3.16°`. So the shipped **far-field** slope
(`:268` output) is ≈3.2° rms against the FFT's ≈8.9° (`atan(2.5/16)`): the horizon is meant to be
about 3× smoother than the near field, not flat.

A/B, `ISLAND_NO_WATER_FFT=1`, same camera and scene time:

| frame | sea diff |
|---|---|
| `--pitch 14 --distance 70` (near) | max **116/255**, mean 1.89, 18.8 % of pixels > 2/255 |
| same frame, water band at the top (y 60..120) | max **1/255**, mean 0.008 |
| `--pitch 4 --distance 700` (far) | max 19/255, mean 0.60, 6.9 % of sea pixels > 1/255 |

The chain is not inert and the amplitude is not 300× too small: near the camera the FFT changes the
image by up to 45 %. **At the horizon it changes nothing measurable** — which is the reported
symptom, and §7.1 explains why it is not an amplitude bug.

### 7.5 The two sampler lines

**(a)** `Passes/WaterPass.cs`, after the existing static samplers, add the shipped one
(`constants.fxh:358` with `defines.fxh:241`, `MaxAnisotropy = MAX_ANISOTROPY = 8`, `defines.fxh:38`):

```csharp
// s5: cAnisoWrapSampler. The engine reads cLargeWaveGradientMap with it (water_ocean.fx:249);
// without it the LOD of a grazing view follows the view axis and the wave crests vanish.
new StaticSamplerDescription(5, Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap,
    TextureAddressMode.Wrap, 0f, 8, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f,
    float.MaxValue, ShaderVisibility.Pixel, 0),
```

**(b)** `Shaders/Water.hlsl`: `SamplerState waterAniso : register(s5);  // cAnisoWrapSampler`, then the
two large-gradient samples (`:232` and `:453`) use it instead of `waterWrap`.

Two deviations found and **not** turned into fixes: (i) `Water.hlsl:199-202` uses **world** XZ for
the wave uv while the engine's `posLocal` is patch-local and scaled by `cMtxOceanLocal` (capture note:
scale 0.5, i.e. `uv = (world − patchOrigin)/32`) — a factor 2 on wave *frequency*, i.e. one mip level,
not a slope factor; it also moves `cPerlinMovement`'s phase and is printed as
`RO-WATER-FFT water.fft.cUVBase`. (ii) `ShippedOceanFftChain.cs:60 GradientMipLevels = 10` is a
**viewer choice** ("512 → 1"), not a shipped number: the shipped comment at `:247` proves only that
the engine samples with auto-mip. The capture now shows **6 mips** on the real maps (§0.0 #2), so 10
maximises the mip-collapse mechanism above; do not change it on this evidence, and do not cite it as
shipped.

### 7.6 Which surface terms use the FFT, and what survives 300+ world units

| term | shipped line | FFT input | at 300+ units |
|---|---|---|---|
| vertex displacement | `:148`, `:151`, `:160` | `cLargeWaveDisplacementMap` + the two small volumes, `× cDisplacementScale` | **lerped to the perlin height** (`:151`, `blendFactor^4`); the FFT term is 0 at 320 |
| wave height fed to terrain sampling | `:154` | same map (`.y`) | same |
| **shading normal** | `:248-251`, `:282` | both gradient maps, auto-mip | **replaced by the perlin gradient** (`:268`); 0 at 320 |
| detail normal | `:298-308` | both gradient maps at `uv*6`, explicit `ddx/ddy` | already 0 beyond 96 units (`:286-287`) |
| foam / crests | `:561` (`gradient.a`), `water_physical_waves.fx:155-156` | Jacobian fold `.a`, **fixed mip 1** | survives: `.a` is sampled at a pinned LOD |
| caustics | `functions_water.fxh:145` | small gradient map, **fixed mip 1** | survives as a *seabed* term |
| perlin far field | `:139-143`, `:260-268` | *not* the FFT | this is what carries the slope from 320 units outward |

Two mechanisms reduce the FFT's slope with distance and they compound: the designed hand-over
(`:135-136`, `:268`; at 200 units `blendFactor` is already `(0.42)^4 = 0.031`) and mip collapse (a
zero-mean field halves its rms per level; `:247`'s own comment — *"use auto-mip level, this increases
performance and also prevents aliasing of distant waves"* — is the engine accepting exactly this).
What the engine does about the second is the anisotropic sampler on the *large-wave* map, the one that
dominates the open sea (`waterDepth = 1` → `lerp` picks `gradientLarge` at `:251`).

---

## 8. Coast and shallows

### 8.1 How the engine samples `cWaterInfoMap`

All four channels come from one texture fetch (`functions_water.fxh:45-52`):

```hlsl
float4 GetWaterInfos(in float3 positionWS)
{
	// WaterInfoData: Depth			Water depth (distance to the seabed) / wave-height (small/large wave-set choice)
	//				  Waves			Coast waves
	//				  Beach			Beach vs cliffs on coast
	//				  Foam			Static foam
	return SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0);
}
```

| property | shipped behaviour | evidence |
|---|---|---|
| sampler | **linear min/mag/mip, clamp** (`DEFINESAMPLER(cLinearClampSampler, LINEAR, CLAMP, NEVER, s3)`) | `include/constants.fxh:353`; `defines.fxh` macro |
| the fetch | `SAMPLETEXTURE2D_LOD(...)` → `Texture.SampleLevel` — **bilinear, mip 0, no point fetch** | `defines.fxh:150` (contrast `:160`, `TEXELFETCH2D` = `Load`, "without any filtering") |
| coordinate | **no matrix**: `positionWS.xz * cWaterInfoCoord` | `functions_water.fxh:51`, `constants_water.fxh:23` |
| what the scale is | `1 / cbPerFrame.cTerrainSize.zw` in **9/9** captured frames — `1/2048` or `1/2368`, the reciprocal of the **session** world size | `CAPTURE-WATER-EVIDENCE.md` §3.1 |
| format / size | single mip, format id **6** = `R8G8B8A8_UNorm`, dims = `*(terrain+8)/2` × `*(terrain+0xc)/2` — 1184×1184 for a 2368 WS session, i.e. **2 WS per cell** | `0x141d193b0` (`MOV dword [RSP+0x58],0x6` at `0x141d19444`), `0x141d18d70` (`MOV EAX,[RDX+8]` / `SAR EAX,1` at `0x141d18dab-0x141d18db1`) |
| past the map | clamp: the border cell repeats forever | `:51` + `constants.fxh:353` |
| is there a "past the island grid" case? | **No.** One session-wide grid, every cell filled, islands blit in masked cells | `0x141d18d70` + `0x141d18dd4`; `0x141d19000` + `0x141d19126` |
| is the ocean bounded? | No — a patch cascade in world space, blended to a perlin height field past 320 WS | `water_ocean.fx:83-86`, `:135-136`, `:151` |

The 5-tap depth average in the vertex shader is the only place the grid is smoothed further, sampled
the same way (`water_ocean.fx:96-103`, `avgDist = 25`, `*0.2`).

### 8.2 The blocky shallow edge is the viewer's, not the data

The shipped grid resolution is exactly what the engine uses (2 WS per cell, same lattice), so the
384×384 grid over a 768 WS island is not the cause. The cause was our `WaterInfo` **texel-fetching**
the map (`Load`, point, no filtering) while the engine **bilinearly samples it with a clamp sampler**,
plus an out-of-grid branch that invented a value the engine never produces. The engine's map is a
session-wide grid **pre-filled with `(r,g,b,a) = (1,1,0,0)`** (`0x141d18d70`, fill dword at
`0x141d18dd4`), into which each island copies only the cells its **layer bitmask** marks (`0x141d19000`
gated at `0x141d19126` by `0x141dd9610`). There is no "no cell" case. Our branch returned
`(1,0,0,0)`, i.e. it also zeroed the coast-wave term `g`; our flow map had no background at all (it
clamp-repeats the island border).

Three differences, in order of visual weight:

1. **`Load` (point) instead of `SampleLevel` (bilinear).** Every cell boundary is a hard step of `r`,
   `b`, `g`, `a` at 2 WS spacing; on screen those are the rectangles. `r` drives the wave-set blend
   (`functions_water.fxh:79`), the normal scale (`:269`), the depth ranges (`:454-455`) and the
   transparency ramp (`:680`), so the step is a step in wave amplitude *and* colour.
2. **The out-of-grid value is wrong in `g`, and the branch should not be a branch.** The engine's
   background is `(1,1,0,0)`; ours was `(1,0,0,0)`. `g` is the coast-wave weight the surf step
   multiplies with the flow map's coast distance (`water_physical_waves.fx:229,244-246,253`), so a
   zeroed `g` removes the coast-wave envelope everywhere the island grid does not reach.
3. **No layer mask.** The engine never lets an island write a cell its mask rejects
   (`0x141dd9610` bit test at `0x141d19126`), so cells the island does not claim keep the fill. We
   uploaded all 147,456 cells and read them unconditionally, so wherever the payload is 0 we read
   `(0,0,0,0)` — `r = 0` (small-wave set), `b = 0` (cliff/foam) — instead of `(1,1,0,0)`.
   *Hypothesis, marked as such:* on `colony01_c_01` only 203,947 of 589,824 payload bytes are non-zero
   (`data/water-islands-1800.csv`, `infosSize 384x384`, `infosBytes 589824`, `infosNonZero 203947`),
   consistent with a populated coastal band plus zero filler. The test that settles it is in §8.5.

`FlowData` had the same defect class: it clamp-sampled the flow map with no background, so outside the
island the flow direction and `flowData.b` were the island's border texel instead of the engine's fill
`(127,127,255,0)`. `flowData.b` gates the open-sea roughness (`:279`), the 90 % scatter fade toward
shores (`:569`), the foam drift (`:606`) and the surf step's coastal mask
(`water_physical_waves.fx:174`).

It is **not** a half-cell offset: the mapping is right to the texel on both sides. The engine's
`cWaterInfoCoord = 1/sessionWorldSize` with a map of `sessionWorldSize/2` cells gives texel coordinate
`world/2`, and the island blit computes `world = (i+0.5)·m00 + m01·(j+0.5) + t` then `floor(world)/2`
(`0x141d1913d`…`0x141d1917d`, `SAR EAX,0x1` at `0x141d1917d`); with the 2 WS cell of a shipped island
(`m00 = 2`) that is `i+0.5` — cell for cell. Ours: `worldXZ / footprint.zw * (384,384)` = `world/2`,
and `int2()` truncation picks the containing cell, correct *for a `Load`*. The missing operation is the
bilinear filter the sampler already has (`WaterPass.cs:551` binds `s1` as `MinMagMipLinear` + `Clamp`,
exactly `cLinearClampSampler`) — plus the correct origin and the engine's out-of-layer value.

### 8.3 What the grid actually is (so nobody "fixes" the resolution)

| fact | evidence |
|---|---|
| the island's `WaterInfos` is 384×384 cells over a 768 WS island = **2 WS/cell** | `data/water-islands-1800.csv` (`colony01_c_01`, `infosSize 384x384`), island grid 384 nodes × `UnitScale` 2 (`TerrainMesh.cs:200-207,249`) |
| the engine's session grid is **also 2 WS/cell** | dims = terrain/2 (`0x141d18dab-0x141d18dbf`) and `cWaterInfoCoord` = 1/session world size (9/9 captures) |
| an island's cells land **1:1** on that lattice, world-aligned | blit `world = (i+0.5)·m00 + m01·(j+0.5) + t`, `cell = floor(world)/2` (`0x141d1913d-0x141d1917d`) |
| cells the island does **not** claim keep the fill | per-cell gate `CALL 0x141dd9610` / `TEST AL,AL` / `JZ` before the store (`0x141d19126-0x141d1912d`); the predicate is a 1-bit-per-cell mask on the layer object (`+0x2a0` width, `+0x2a4` height, `+0x2a8` row stride in dwords, `+0x2b0` bits; `BT EAX,ECX; SETC AL` at `0x141dd9690/0x141dd9693`, and `MOV AL,0x1` when either dimension is 0 at `0x141dd969a`) |
| the grid is created and filled when session water is created, before islands composite | fill/resize `0x141d18d70` called from `0x141dbe800` (itself called from `0x141c63848`, `0x141c63e76`); per-island composite `0x141d19000` called from `0x141dbe330` (`0x141dbe4dc`) and `0x141c65aad` |

Consequence: the correct per-cell rule is not a rectangle test at all — "island data where the layer
mask says so, `(1,1,0,0)` everywhere else". Our footprint branch is a stand-in for the mask.

### 8.4 The four channels and every live consumer

Sample `functions_water.fxh:51`; names `:47-50`. `r` after the two vertex adjustments is `waterDepth`
in the pixel shader (`water_ocean.fx:240`).

| channel | name | live consumers |
|---|---|---|
| `r` | "Depth / wave-height (small/large wave-set choice)" | 5-tap average `:96-105`; visibility damp `:113`; underwater-height correction `:122-125`; FFT displacement blend `functions_water.fxh:79`, `:97`; normal scale `:269`; view/light depth ranges `:454-455`; `viewDepth`/`lightDepth`/`refractionLerpFac` `:501-504,521`; foam crest mix `water_physical_waves.fx:158-162`; transparency ramp `:680`; depth debug view `:794-802` |
| `g` | "Coast waves" | `water_physical_waves.fx:229` `coastDist = saturate(waterInfos.g * flowData.b)`, then the three travelling bands `:244-246` added to the simulated wave height `:253`; debug view `water_ocean.fx:783`. **The surface shader's own copy of this block, `water_ocean.fx:711-747`, is inside `/* … */` — dead code.** So `g` reaches the surface only through the surf step's wave height and foam, never directly |
| `b` | "Beach vs cliffs on coast" | `:157` `shallowFac` damps the FFT displacement on beaches; `water_physical_waves.fx:70` `coastHeightFac` slows the wave sim on wide beaches; `:182` impact foam `· (1 − b)`; `:192` contact foam `· (1 − b)`; `:606` foam drift `· (2 + b)`; `:680` transparency `· (1 − b)·20`; `water_effects.fx:210,613` spray/foam emitter gates |
| `a` | "Static foam" | `:586` `isThereFoam = waterInfos.a` (the gate for the whole foam block `:603`); `:654` painted-foam mix `· a·a`, `· a·2.5`; foam gate in `water_effects.fx:210` |

### 8.5 The background cell, exactly

`0x141d18d70` (`MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`, then `CALL 0x141d7e7b0` at
`0x141d18e2e`, which is `std::vector<uint32>::assign(n, value)`). Little-endian `0x0000ffff` = bytes
`FF FF 00 00` = **`(r,g,b,a) = (1, 1, 0, 0)`**: deep enough for the large-wave set, coast-wave weight
1, no beach, no painted foam — the open sea.

Flow map, same function: `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`, `CALL 0x141d7e7b0` at
`0x141d18f29` = bytes `7F 7F FF 00` = **`(127/255, 127/255, 1, 0)`**: flow direction 0 (`rg·2−1`),
coast distance 1 ("far from coast"), unused 0. Two independent methods agree on the meaning: the
instruction bytes, and the channel semantics of `functions_water.fxh:58-60` with
`water_physical_waves.fx:174`'s own comment `1 = deep sea, 0 = coastal area`. The *ordering* (fill
first, islands composite over it) is INFERRED from the blit's bound check — a store needs
`uVar3 < width`, and a 0-sized grid rejects every store (`0x141d19000` guard) — plus the create-path
call site `0x141dbe800`.

### 8.6 The foam line at the shore

Two independent sources, both textually present in the shipped files:

1. **Painted/static foam** from `a` — gated at `:586`, mixed at `:654` (formula in §4.6), over
   `cWaterFoamMap` at `PosWS2.xz · 0.18` (fine) and `· 0.7` (coarse), lit by
   `GetWaterFakeLightingColor(shadowFinal, nightFactor)`, composited at `:648,658`.
2. **Contact foam from the depth buffer** — no map needed, so it exists wherever terrain meets water,
   inside *or* outside any island grid: `water_physical_waves.fx:170-196`
   `delta = |sceneDepthVS − waterDepthVS|`; `delta < 1` adds wave-coast impact foam
   `borderPS · |foamCrestsFFT|^1.5 · (1 − b)` (`:182`); `delta < 0.25` adds the slim contact strip
   `borderPS · (1 − b) · (0.33 + flowData.b·0.67) · 0.5 · (0.25 − delta)` (`:192`). Both go into
   `wave.w`/`wave.z`, which the surface reads as `physicalFoam`/`waveFoam` (`:322-323`) and turns into
   `foam1`/`foam2` bands at `:633,:636`.

### 8.7 The colour ramp at the shore

The shallow look is **not** a second surface colour; `cWaterColorShallow` is only the absorption
exponent (`:444,517`). The surface is the deep colour, and the shore is a *transparency* ramp into the
refracted scene — exactly §4.4's block (`:449-450`, `:454-455`, `:501-502`, `:517`, `:521`, `:680`,
`:689`). A stepped `r`/`b` therefore shows up as a stepped colour edge, which is why bilinear sampling
of the grid removes it.

### 8.8 The deep ocean

| what | shipped value | evidence |
|---|---|---|
| grid background | `(1,1,0,0)` — deep, coast-wave weight 1, cliff, no foam | `0x141d18dd4` |
| flow background | `(0.498, 0.498, 1, 0)` — no current, far from coast | `0x141d18ed3` |
| wave set | `r = 1` selects the large set → all large; past `PATCH_BLEND_END` 320 WS the three-octave perlin field | `functions_water.fxh:79,97`; `water_ocean.fx:135-151,251,268` |
| colour | `<WaterColorDeep>` × night × shadow, `.g` roughness term | `:443,449-450` |
| reflection / specular | sky-cube reflection (or the planar map when bound) + the two sun lobes `pow 350` / `pow 4000` | `:366,427-429,528,668-673` |
| scattering | `ApplyScattering` after the blend | `:702` |

The viewer already walks this path in the open sea (`openOcean` → `viewDepth = lightDepth = 1` →
absorption 0 → colour = deep, transparency 1, `Water.hlsl:402,503-507,662`), deep colour from the
document (`:535`), specular `:646-655`, scatter `:665-681`. What it must stop doing is forcing the
grid value it made up: it should return the engine's own `(1,1,0,0)` — the shipped dword — and let the
existing deep-colour/reflection/specular path run unchanged.

### 8.9 Order of work, verification, unknowns

1. The §8.2 shader change (bilinear sample + engine origin + `(1,1,0,0)` / `(127,127,255,0)`
   backgrounds). Removes the rectangles and the zeroed-`g` open sea without touching anything else.
2. Re-label the `water.opensea` log claim (`WaterSettings.cs:96`) to the engine's actual rule.
3. Read the island's **layer mask** and replace the footprint ramp with it — the only way to stop
   standing in for the session grid.
4. Port `b`'s displacement damping (`:157`, needs `SampleTerrainHeightMap` at the displaced position,
   `:154`) and the surf step's contact foam (`water_physical_waves.fx:182,192`) — the actual "shore
   treatment" the frame is missing, and neither needs the grid.

Verification (not run when this was written — no build, no frame): dump `colony01_c_01`'s `rd3d.data`
and compare payload zero cells against mask bits (if every mask-rejected cell is `00 00 00 00` and
every mask-kept cell is not, §8.2-3's hypothesis is confirmed and step 3 is mandatory); then one frame
before/after at the same camera, acceptance "no straight cell edges in `r`, the footprint boundary is a
2 m ramp"; then the all-island smoke, which must show the new wording and no new omission code.

**UNKNOWN / not established:** (a) the rd3d attribute that carries the layer mask — the rule is proven
in the exe (`0x141dd9610`), the attribute name is not found; search the shipped `rd3d.data` for a
sibling of `WaterInfos` whose payload length is `width·height/8` bytes (`0x141dd9610` divides by 8 and
indexes 32-bit words). (b) Whether the predicate is exactly "layer validity": the bit test and the
"return 1 when either dimension is 0" fallback are proven, the *label* comes from the object's assert
strings `SessionWater m_pWaterInfoTex` (`0x1451f6610`, referenced at `0x141d19463`) and
`MissingWaterInfolayer` (`0x1452bbbd8`, referenced at `0x14fcf3093`) — lead strings, not behaviour.
(c) `m00` of the blit affine: the 2 WS cell follows from the grid and the `SAR 1`; the runtime affine
value was not read.

---

## 9. Weather

What ships: ambient documents `data/config/engine/ambientsettings/local/moderate_01_uncle_rain.xml`,
`…_rain_heavy.xml`, `…_jailer_fog.xml`, `fpp_storm_test.xml`; textures
`effects/environment/rainstreak.dds`, `rainsplash.dds`, `rainsplash2_bump.dds`, `fog_*.dds`;
`effects/clouds/weather*.dds`; pass `"CloudLayer/Rain/Snow"` (transparent phase,
`ENGINE-ATMOSPHERE-IMPL.md:406`); snow via `posteffect_snowdrift.fx`, `functions_snow.fxh`,
`terrain_arctic.fx`, `effects/water/snow.cfg`.

What the ocean surface reads of it: `ApplyRainRipples` (`RAIN_RIPPLES_ENABLED`, quality tier > 1;
`water_ocean.fx:335` → `functions_water.fxh:267-269`, three taps of `cWaterRippleBumpMap`) and
`cSkyCloudDensity` / the cloud boxes (§4.3). The **wind** is live state, not a document value —
`cWindDirection`/`cWindStrength` are filled from the weather object `_DAT_1462bc7c8`
(`FUN_141e73650` ctor: initial `(1,0)` / `0.0`), animated by the rules in `<WeatherFeature><Wind>`
(`ChangeInterval 900000` ms ± `300000`, `BlendInterval 120000`, `MaxDirectionChange 90`) and
`<RealWindFeature>` (`RealWindEnabled 0`, `WindLow 0.5`, `WindLull 1`, `WindMax 1.2`). The two wind
strengths must not be merged: `cWindStrength` (cbPerFrame `+0x100`, live) vs `cWaveWindSpeed`
(`cbHeightMapInit`, ambient `<WindStrength>` = 1.111). Measured: `cWindDirection` changes between
frames in one region (`-0.9389989 0.3439203` in three caribic frames, `-0.3835107 -0.9235364` in a
fourth), `cWindStrength` 0.9292827…1.2841766. `cWetness`/`cSOIntensity` are **not** sampled by any
water shader (scan over all six water effects + both includes → 0 hits). Which ambient the game
applies for rain/fog (a session field, a quest trigger, a weather manager) is **NOT FOUND**; the four
`local/` files are the only weather-named ambients. Full detail: `DATA.md` §8.

---

## 10. The viewer change

Current state at the time of the correction: `WaterPS` returns `pow(deepColor, 1/2.2)` with alpha 1
over a two-triangle quad at `y = 0` (`src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs:113-126`,
`:601-618`, `:1306-1315`), coloured from `<Water><WaterColorDeep>` only
(`src\IslandEditor.Viewer\Environment\Water.cs:46-58`). Backbuffer is **`B8G8R8A8_UNorm`** (non-sRGB)
— `Dx12Viewer.cs:818`, `:840`; `ENGINE-WATER-IMPL.md` §12.1 corrects the earlier `R8G8B8A8` — so gamma
is done in-shader. Since 2026-11-12 a real sea pass exists (`Shaders/Water.hlsl`,
`Passes/WaterPass.cs`, `Rendering/Dx12Viewer.Water.cs`): one camera-centred quad, the ambient
`<Water>` colours, `WaterInfos` at t40, the two shipped BC6H volumes at `cWaveTime`, the surf maps,
and the scattering sky along the reflected view (`EFFECTS.md` §11 has the implemented/omitted rows).

The change, in dependency order:

**A. Data the viewer must read (no new rendering yet)**

1. `WaterInfos` and `WaterFlow` from `rd3d.data` — already schema'd
   (`IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`). **The 4 channels are a byte
   reinterpretation, not a conversion:** each cell's 4 bytes are RGBA8 with b0 depth, b1 coast,
   b2 beach/cliff, b3 static foam; `-1 0` over open sea is `(255, 255, 0, 0)`. WaterFlow: b0/b1 = flow
   direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0. No `RenderOmission` is needed for these
   channels any more. (corrected 2026-11-14 #10) — 100367 texture 178037 vs colony01_c_01
   `WaterInfos`; 300-island corpus decode.
2. The whole `<Water>` block, not just the colour: `ViewDepth`, `LightDepth`, `Absorption`,
   `CausticsIntensity`, `WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed`
   (`moderate_01.xml:75-91`, plus `WindStrength` from the ambient root at `:74`).
   `AmbientSettings.cs:78-81` already parses four of them; extend that record instead of the duplicate
   regex in `Water.cs`. **`<CausticsIntensity>` is a shipped field the viewer does not parse**
   (`AmbientWater.cs` has no such member; exe name string `0x1451e8ca8`).
3. The sky cube inputs: `cScatteringZenithColor`, `cScatteringHorizonColor`, `cScatteringSunColor`,
   `cScattering*` falloffs from the ambient `<Atmosphere>` block (`constants_scattering.fxh:17-33`).

**B. Passes to add, in this order**

| # | pass | replaces | evidence to follow |
|---:|---|---|---|
| 1 | opaque colour + depth copy | — | `defaultColorCopy` / `defaultDepthCopy` are read by the water (`water_ocean.fx:469,488,686`) |
| 2 | sky cube: 6-slice cube, 64×64, 3 mips, RGBA16F, `ComputeSkyColor` per direction (the capture draws 5 faces per frame — §2.4) | the ambient panorama sample | `sky.fx:268-283`, `:100-105`; descriptor at `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4304` |
| 3 | planar reflection: §5.6 in full — mirrored camera about `y = 0.02`, oblique near plane, cull side swapped, **only terrain** in the captures, RGBA16F colour + D32FS8 depth at **full resolution**, 3 mips; then two blur draws into the TEMP target with the results copied into colour mips 1-2; the ocean samples the **colour map (774)** | the "terrain only, 1 mip, 10-tap inline" pass | `constants.fxh:235`; `water_reflection.fx:44-93`, `:106-118`; events 16669/16673/16681/16685 (corrected 2026-11-14 #6/#7) |
| 4 | FFT: §6 — 512² spectrum + radix-8 butterflies + wrap-up producing the 2D large-wave map and gradients, plus the 5 mip dispatches per map; **the 3D small-wave maps are shipped textures, not simulated** | — | `water_ocean.fx:1032-1212`; dispatch sizes §6.1; t5/t6 = 1372/1352 |
| 5 | water surface: a CPU quadtree of 8/16/32/64/128 m patches on one shared 129×129 VB (161 direct 1-instance draws; dry patches culled), `cOceanPatchLength = 4096`, perlin-blended beyond `PATCH_BLEND_END = 320`, displaced in the vertex shader | the flat quad | `water_ocean.fx:83-226`; `cbOceanFFTPerCall` of 161/163/315 draws (corrected 2026-11-14 #3/#16; previously: a grid centred on the camera with cOceanPatchLength = WaveSize 800) |
| 6 | water pixel shader: §4 in order | `WaterPS` | `water_ocean.fx:230-832` |

**C. Things that will bite**

* **The 2-unit water-info stair-steps are the mask, not the mesh.** Keep the depth/wave mask at the
  shipped **2 m per cell** (the island grid is terrainGrid/2, 64×64 only at 128 m) and, if a smoother
  coast is wanted, mark it as a deliberate viewer deviation — do not "fix" it by resampling the
  terrain. (corrected 2026-11-14 #9; previously: keep the shipped 64×64 resolution).
* **Fresnel drives almost everything.** `fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)`
  means a near-vertical view is mostly refraction and a grazing view is mostly reflection. The old
  tree's brown streaks disappeared when `fresnelFactor` was forced to 0 — with the real cube and the
  real `min(0.9, …)` alpha cap they should not appear, but the first thing to check if they do is the
  cube's content, not the fresnel.
* **3 mips on both the sky cube and the reflection colour map (774, the one the ocean samples).** The
  shader asks for LOD `roughness*4` ∈ `[4, 9]` on a 3-mip cube; hardware clamps to mip 2.
  Reproducing that clamp is correct.
* **`CompressLDR` is a no-op only when `HDR_ENABLED`.** If the viewer keeps an LDR main target, the
  water must multiply sampled colour copies by 4 (`functions.fxh:96-101`).
  **UNVERIFIED (2026-11-14):** the ×4 and the HDR no-op. How to check: the main target 616 is
  RGBA16F; check the `HDR_ENABLED` define in the captured `psWaterFFT` DXBC for the ×4 / ×0.25.
* **`output.a = 1`** (`:692`): the water writes opaque; transparency is baked into the colour by the
  `lerp` at `:689`. Do not use alpha blending for the surface.
* **The reflection depth is not the main depth.** `ndc.z ∈ [0, 0.21]` and `cProjDesc` is unchanged
  (`near 0.5 / far 750 / fov 0.54 / aspect 1.7778` in the captured frame), so a port that reuses the
  main matrix cannot reproduce the crop at `:407-409`.

**D. What stays an omission**

Every value that is neither in the island/session data nor among the captured constants must be
printed as `RenderOmission` on each run, per `AGENTS.md` — not tuned to look right. The examples
previously listed here are no longer omissions: `cUVScale 0.0625`, `cUVOffset 1/1024`, `cGridLen
0.125`, `cDisplacementScale 1/256`, `cTexelLengthX2 16`, `cPerlinAmplitude (35,39,46)`,
`cPerlinOctave (0.45,0.23,1.09)`, `cPerlinGradient (2,2.2,2.6)`, `cPerlinSize 2.6`,
`cWaterQuality 1.0` and `cParticleMapSettings (96,96,9216,0.0104167)` were read from the captured
cbuffers of 15 frames, and the water-info channels are a byte reinterpretation. What remains an
omission is what the run genuinely cannot source: a missing island `WaterInfos` block, `cWaterQuality`
(no producer), `cPropBlurredVisibilityTex` (class 9, no input list), `cWaveHeightsFFT` (no consumer in
this program), and any constant outside the captured set. (corrected 2026-11-14; previously:
`cGridLen`, `cDisplacementScale`, `cWaterQuality` "have no value and must stay omissions")

---

## 11. Corrections to earlier notes

These four were ENGINE-WATER §6; they describe documents that still exist, so they are kept here as
the record of what changed, not as a live claim:

1. **`water_ocean.fx` technique `0x0b` is `OceanFFTWrapUp`, not "spectrum generation".**
   `RD3D-SHADOW-WATER.md:546-547` labels it "spectrum / initial-wave generation" and 16×16 groups as
   "256 threads"; the dispatch is 16 groups × 32 threads = 512² (`water_ocean.fx:1393-1399`, `:1196`),
   which matches the FFT map size exactly.
2. **Techniques 7 and 8 are `InitWaveHeightMap` and `UpdateWaveSpectrumCS`, not "the two ocean surface
   layers".** `RD3D-SHADOW-WATER.md:591-592`. The two surface layers are the two
   `FUN_141d1aa10(..., 0)` / `(..., 1)` calls in pass `0x10` — and those two calls are the two
   **techniques** (strips, seam lists), not layers (corrected 2026-11-14 #4).
3. **`RTT_WATER_REFLECTION` (index 14) is `RT_REFLECTION_MAP_TEMP`, not a "second instance of
   RT_REFLECTION_MAP_COLOR".** `RD3D-RTT-DEFINITIONS.md:170`; the name is set at
   `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4535` and passed to `FUN_141ebe620(..., 0xe)` at `:4545`. The
   color+depth pair is RTT index **5** (`:4520`, `plVar11[0x59]`).
4. **`cSkyRenderTarget` is not a panorama and not the ambient specular cube.** It is
   `RTT_SKY_CUBEMAP`: 64×64, 6 faces, 3 mips, R16G16B16A16F, written by `sky.fx` technique 0 with
   `psSkyCubeMap` = scattering only. The old tree's `SampleSkyReflection` (ambient specular cube,
   panorama, `roughness = 1.0 + roughnessNoise*1.25`) sampled the wrong resource **and** the wrong
   content; the `docs\anno1800\process\SEQUENCE-FIRST.md` note about it is confirmed here with the
   producer address.

Still true from `SEQUENCE-FIRST.md`: the coast/beach wave trains live only in the
`PHYSICAL_WAVES_ENABLED` paths — the ocean's copy is inside a `/* */` block
(`water_ocean.fx:711-747`) and the live one is in the physical-wave compute shader
(`water_physical_waves.fx:206-253`), which is only loaded when `settings+0xf5` is set.

**UNVERIFIED (2026-11-14):** that the live coast trains are only in `water_physical_waves.fx:206-253`
and that the ocean's copy is commented out. How to check: read those lines in the shipped shader; our
catalog has it (`fx/water_physical_waves.fx.md`). The `settings+0xf5` gate itself is also unchecked —
`csPhysicalWaves` runs in 14/15 captures (all with an ocean), so the flag was on in every capture;
check the store to `+0xf5`.

---

## 12. Not found / not proven

1. **Resolved 2026-11-14: `WaterInfos` (2 × int16) → `cWaterInfoMap` (4 channels) is a byte
   reinterpretation.** Each cell's 4 bytes are RGBA8: b0 depth, b1 coast, b2 beach/cliff, b3 static
   foam; `-1 0` over open sea is (255,255,0,0), and the island block matches the GPU map on
   147,426 of 147,456 cells. WaterFlow: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`,
   b3 = 0. — 100367 texture 178037 vs colony01_c_01 `WaterInfos`; 300-island corpus decode. The old
   corpus scan found no *builder* because there is no builder: the bytes are copied/placed as they are.
2. **The `CAmbientSettings+0xb2c..+0xb6c` → `cbWater`/`cbOceanFFT` copy.** The fill instructions are
   named (`0x141daaf70`, and the manager block's refresh `FUN_141ec4e80`), the *producer of the
   manager block* is not located. One live read of `*(0x1462bc748)+0x13c..+0x178` against the XML
   settles it.
3. **Resolved 2026-11-14: `cWaterFoamMap` is `foam01_0.dds`, BC7 512², 10 mips** (ocean ps t14,
   resource 1371) — not `foam_0.dds` 1024²/11 mips. `constants.fxh:299` (four patterns in four
   channels) stands.
4. **The wrapper → resource-name assignment for pass `0x10`.** The pass-IO table names 16 resources;
   `FUN_141d1a460` binds 5 wrappers (`this+0x18/+0x20/+0x28/+0x30/+0x38`) whose names are assigned at
   pass registration, which is not in the captured blocks. The five *values* are known (reflection
   colour, reflection depth, weather volume ×2, `watermgr+0x98`); only the name→wrapper mapping is
   open.
5. **Resolved: the ocean samples `RTT_REFLECTION` (5), not `RTT_WATER_REFLECTION` (14).**
   `cReflectionColorMap` is resource 774 (ocean ps t9) and `cReflectionDepthMap` is 775. The TEMP
   target 776 is scratch space: `psWaterReflection` writes it twice (`cMipMapLevel` 0.0 then 1.0) and
   each result is `CopyTextureRegion`'d back into 774 mips 1 and 2. Only 774 is shown to carry 3 mips.
6. **`PHYSWAVES_THREAD_GROUPS_X/Y`.** `water_physical_waves.fx:34` uses them; the dispatch is
   `(settings+0xf8 + 7) >> 3`, so both are 8 — **INFERRED**.
7. **Resolved 2026-11-14 for the values; the producing statements are still not located.**
   `cWaterQuality 1.0`, `cGridLen 0.125`, `cDisplacementScale 1/256` and `cOceanPatchLength 4096` are
   captured (constant in all 15 frames) and `cWaveWindSpeed = WaveSize`, `cWaveAmplitude =
   WaveAmplitude × 1e-8`, `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed × 10`,
   `cWaveMinSize = 1000` are fitted from the H0 buffer. `cOceanPatchLength = WaveSize` is **wrong**.
8. **The caller of renderer `0x0b` slot 11** (`FUN_141da2760`, the cube render). It is a vtable slot
   (`0x1451fbe50 + 0x58`), called indirectly; no direct call site is in the captured blocks. What is
   proven is what it does (5 faces drawn per frame, technique 0, into `DAT_1462bc710+0xb0`).
9. **The instruction that writes the oblique projection's `{2,6,10,14}`.** The values, the form and
   the plane are established (§5.6.3), and they are *not* produced by the base builder
   `FUN_141c6d430`. Candidates examined and excluded: `FUN_141c7b950` (its mirrored branch builds
   ViewProj from the view and the camera's `+0x290` projection and rewrites a 24-float block at
   `+0x678`), `FUN_141c704e0` (camera add), `FUN_141c6feb0` (camera scale), `FUN_141c70b20` (camera
   *file* reader — it parses strings into `+0x2d0` and writes the plane at `+0x6dc`). Remaining lead:
   the packer `FUN_141e4ddd0`, whose 16 projection floats come from a stack block at
   `[RSP+0x430..0x478]` filled by a call the decompiler inlined away. **The port does not need it**:
   §5.6.3 reproduces the captured matrix to 3e-4 from the plane alone.
10. **The instruction that sets the mirror plane to `(0,1,0,0.02)` and `+0x6d8 |= 1` for pass 8.**
    `0.02f` does **not** exist as a readable constant: a raw byte scan for `0A D7 A3 3C` gives exactly
    5 hits — `0x140c3e5a4/ab/b2` (three `MOV dword ptr [RBP+0x5x], 0x3CA3D70A` storing a
    `(0.02,0.02,0.02)` triple in an unrelated function) and `0x14550d4e8` (sorted float pool, **0
    references**). So the plane height is computed or read at run time, not typed into the renderer.
    Scanned: `fsearch 0.02`, `fsearch 0.04` (2 / 3 aligned sites), the disp32 scan
    (`0x6d8/0x6dc/0x6e0/0x6e4/0x6e8`), and the camera cluster `0x141c6feb0…0x141c7c000`.
11. **`view->vtable[0x248]`** (`0x141c42170`, the per-pass camera install) — the vtable is not
    identified; `0x1451f18d0` is the *engine* vtable (slot 0 = `ExecutePassList`), the view object is
    `passEntry[3]`. Not resolved.
12. **The rasteriser `CULL_MODE` actually bound in the reflection draws** — needs a RenderDoc replay
    (`tools\rdc\rd_dump_draw.py`). The shipped state blocks give the rule (§5.6.4).
13. **Whether `776 → 774` is a copy or a target swap.** The 2026-11-14 re-measurement saw
    `CopyTextureRegion` from 776 into 774's mips 1 and 2; which pass issues it is not named.
14. **The `0..2` mip loop of the blur: the engine issues two draws for a 3-mip target** (mip 0 and 1),
    so mip 2 is built by the copy, not a third draw. The loop bound is not read in code.
15. **SRV *view* formats/mip counts** for 774/775. The extractor records the *resource*
    (`resources.json`), not the descriptor view; `rd_dump_draw.py` with `RD_EVENT=18847` would give it
    and needs a RenderDoc replay of the 2.4 GB capture.
16. **Which code multiplies `cScreenReflectResFactor` into the SSR target sizes.** The factor's read
    site in `PackPerFrameConstants` is proven; the SSR creation path (`SSR_MainColor` … from
    `0x141e4b9e0`) was decompiled but its descriptor field semantics did not decode.
17. **The descriptor format enums** `8`, `0x1b`, `2` in `FUN_141ec3b70`. The DXGI formats in §3 are
    measured, not derived from those numbers.
18. **The absolute length unit of the FFT.** `GRAV_ACCEL = 981` is commented `cm/s²` and
    `cWaveWindSpeed = 850` is a plausible 8.5 m/s wind, which would make the 4096-unit patch 40.96 m.
    The alternative reading is "1 FFT unit = 1/256 world unit, patch = 16 world units". Both close
    *exactly* on the same relations (`cUVScale = 1/(patch·dispScale) = 1/16`,
    `cTexelLengthX2 = 2·patch/512 = 16`), so no shipped number distinguishes them; nothing here
    depends on the choice, and a live read of `*(0x1462bc748)+0x4680` would settle it.
19. **The mip count of the engine's two gradient targets.** The 2026-11-14 capture shows **6** (5 mip
    dispatches per map); the target *creation* in `0x141d1a1b0` was not disassembled, so the number is
    a measurement, not a read descriptor.
20. **`cOceanPatchLength`'s producer.** `0x141dab2c1` reads it from the ocean descriptor at `+0x00`;
    the descriptor is filled by `FUN_141c65b50` (12 floats copied from the caller's struct) and by a
    literal block in `FUN_141d157b0` (`0x45800000` = 4096). Which wins at run time is not established.
21. **The `.fxo` variant selection** — which of the 192 compiled variants of each water shader matches
    a given settings tier (the log's `table`/`root` words are range *types*, not parameter kinds:
    `WATER-FFT-RESOURCES.md` §1.1).
22. **`cLargeWaveDisplacementMap` vs `cFFTLargeWavesStaging`.** The wrap-up writes `cDstDataTex`; the
    surface's vertex stage reads `cLargeWaveDisplacementMap`; the wave-height downsample reads
    `cFFTLargeWavesStaging` (`:966`). Nothing in the shipped source says whether these are one object
    or a texture plus a copy; the three `FFT_LargeWaveDisplacement%d` instances and the 3-slot ring
    suggest per-frame rotation, so the aliasing is set by the engine.

---

### Further evidence (kept as files, not folded in)

Reproduction command bundles, the per-capture tables and the measurement logs live in the sources
named in the header; the capture-side per-capture tables are `docs/audit/CAPTURE-WATER-EVIDENCE.md`
§2, and the numbers this document uses from them are `DATA.md` §6.
