# Anno 1800 — water: data, maths, engine and captures, all regions

Game: 1800        Topic: water
Status: current — the ONE Anno 1800 water document
Supersedes (merged 2026-11-24): OCEAN, FFT-CHAIN-AUDIT, WATER-FFT-NORMAL-SCALE, WATER-PATCH-GEOMETRY-2026-11-14, WATER-COAST-BLOCKINESS, WATER-ANIMATION-SPEC-2026-11-12, ENGINE-REFLECTION, REFLECTION-DESIGN, WATER-REFLECTION-MATH, WATER-REFLECTION-PLAN, EFFECTS, CAUSTICS-PORT, INLAND, RIVER-FLOW-MAP, ENGINE-WATERFALLS, WATERFALL-EFFECT-DATA, DATA, DATA-DESIGN, WATER-ASSETS-2026-11-11, WATER-POPULATION-2026-11-11, ENGINE-WATER-MISSING-PRODUCERS, CROSSREF-1800, PORT-PLAN, ANNO1800-WATER-CAPTURES (all in docs/anno1800/water/)
Supersedes (merged 2026-11-27, part E): anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md, anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md, anno1800/engine/ENGINE-WATER-IMPL.md, anno1800/engine/ENGINE-WATER.md, anno1800/engine/WATER-AMBIENT-CENSUS-2026-11-24.md, anno1800/engine/WATER-ASSET-MAP-2026-11-24.md, anno1800/engine/WATER-COMPLETENESS.md, anno1800/engine/WATER-CROSS-REFERENCE.md, anno1800/engine/WATER-FFT-PORT.md, anno1800/engine/WATER-FFT-RESOURCES.md, anno1800/island/WATER-AUDIT.md, anno1800/water/ANNO1800-INLAND-GATE-2026-11-25.md, anno1800/water/ANNO1800-WATER-READER-AUDIT-2026-11-25.md, audit/DECOMP-WAVES-2026-11-23.md, audit/DELIVERY-WATER-2026-11-10.md, audit/WATER-STENCIL-2026-11-14.md, audit/WAVES-RESULT-2026-11-24.md
Last verified: 2026-11-25 (newest part E source; parts A-R as dated in each part)

Parts: **A** ocean · **B** reflection and effects · **C** inland water and waterfalls · **D** data, regions and status · **K** captures (register, trace plan, evidence, cross-reference) · **S** session height map · **R** engine water readers · **E** (merged 2026-11-27) engine water pass, constants, FFT resources, island water audit, delivery, stencil, waves ledger. Each part starts with a table mapping every old document section to its new section. Where two old documents disagree, both statements are kept and the newer one is marked. Tables, CSVs and scripts stay in `data/`. Add new water findings here; do not start another water document.

## A. Ocean (Anno 1800)

Game: Anno 1800 (`Anno1800.exe`, image base `0x140000000`). Anno 117 is out of scope (deferred, different pass).
Merged from six docs; source dates: OCEAN.md 2026-11-14, FFT-CHAIN-AUDIT.md (undated, after 2026-11-14),
WATER-FFT-NORMAL-SCALE.md 2026-11-13, WATER-PATCH-GEOMETRY-2026-11-14.md 2026-11-14,
WATER-COAST-BLOCKINESS.md 2026-11-13, WATER-ANIMATION-SPEC-2026-11-12.md 2026-11-12 (+ 2026-11-13 corrections).
Where sources disagree both statements are kept and marked **[newer]** / **[superseded]**.

Labels: **CONFIRMED**, **CONFIRMED-2**, **INFERRED**, **UNKNOWN**, **NOT FOUND**, **UNVERIFIED (2026-11-14)** (with the check it still needs). Every claim is `file:line` of a shipped file, `address — instruction`, or a capture measurement.

Source abbreviations: **O** = OCEAN.md, **FA** = FFT-CHAIN-AUDIT.md, **NS** = WATER-FFT-NORMAL-SCALE.md, **PG** = WATER-PATCH-GEOMETRY-2026-11-14.md, **CB** = WATER-COAST-BLOCKINESS.md, **AN** = WATER-ANIMATION-SPEC-2026-11-12.md.

### A0. Section map (old doc § → new A§)

| old | → new | | old | → new |
|---|---|---|---|---|
| O header / scope | A1 | | NS header / method | A1, A8 |
| O §0.0 corrections (#1-#18) | A2.1 | | NS §0 answer (items 1-7) | A8.1 |
| O §0.1 carried corrections (C1-C15) | A2.2 | | NS §1.1 declaration and fill | A4.4 |
| O §1 chain at a glance | A3.1 | | NS §1.2 Phillips spectrum | A8.2 |
| O §2.1 renderer 0x08 | A5.1 | | NS §1.3 scale audit | A8.3 |
| O §2.2 pass 0x12 FFT | A5.2 | | NS §2.1 large-wave map | A8.4 |
| O §2.3 pass 0x10 surface | A5.3 | | NS §2.2 gradient maps | A8.4 |
| O §2.4 sky cube producer | A5.4 | | NS §2.3 consumer | A8.5 |
| O §3 targets and formats | A6.1 | | NS §2.4 unit identity | A8.5 |
| O §4.1 water info and flow | A14.1 | | NS §2.5 world-scale sites | A8.6 |
| O §4.2 displacement and normals | A14.2 | | NS §3.1 literals | A8.7 |
| O §4.3 reflection | A14.3 | | NS §3.2 bytecode readback | A8.7 |
| O §4.4 refraction/depth/absorption | A14.4 | | NS §3.3 numeric reproduction | A8.7 |
| O §4.5 crest glow | A14.5 | | NS §3.4 perlin texture | A8.7 |
| O §4.6 foam | A14.6 | | NS §3.5 A/B | A8.7 |
| O §4.7 specular/transparency/aerial | A14.7 | | NS §4 terms surviving 300+ | A8.8 |
| O §4.8 horizon | A14.8 | | NS §5.1 side-by-side | A8.9 |
| O §5.1 shipped block | A4.1 | | NS §5.2 the change | A8.9 |
| O §5.2 where they land | A4.2 | | NS §5.3 two deviations | A8.10 |
| O §5.3 engine literals | A4.3 | | NS §6 UNKNOWN | A20.2 |
| O §5.5.1 pass order | A3.2 | | NS §7 reproduction | A8.11 |
| O §5.5.2 surface not one grid | A10.1 | | PG §1 defect | A10.2 |
| O §5.5.3 resource list | A6.2 | | PG §2 shipped vertex stage | A10.3 |
| O §5.5.4 sampling order | A6.3 | | PG §3 the port | A10.4 |
| O §5.6.1 reflection run | A15.1 | | PG §4 RenderOmissions | A10.5 |
| O §5.6.2 mirrored camera | A15.2 | | PG §5 measurements | A10.6 |
| O §5.6.3 oblique near plane | A15.3 | | PG §6 build | A10.6 |
| O §5.6.4 culling/winding | A15.4 | | PG §7 still cannot do | A10.7 |
| O §5.6.5 cScreenReflect* | A15.5 | | PG §8 river depth test | A18.6 |
| O §5.6.6 blur | A15.6 | | CB §0 verdict | A13.2 |
| O §5.6.7 port checklist | A15.7 | | CB §1 sampling | A13.1 |
| O §6.1 dispatch sizes | A7.1 | | CB §2.1 our shader | A13.2 |
| O §6.2 buffers | A7.2 | | CB §2.2 not half-cell | A13.3 |
| O §6.3 compute chain | A7.3 | | CB §2.3 the change | A13.4 |
| O §6.4 radix record | A7.4 | | CB §3 the grid | A13.5 |
| O §6.5 bindings | A7.5 | | CB §4.1 channels | A13.6 |
| O §6.6 barriers | A7.6 | | CB §4.2 background cell | A13.7 |
| O §7.1 answers | A8.1 | | CB §4.3 foam line | A13.8 |
| O §7.2 spectrum | A8.2, A8.3 | | CB §4.4 colour ramp | A13.9 |
| O §7.3 maps and world scale | A8.4, A8.6 | | CB §5 deep ocean | A13.10 |
| O §7.4 measurements | A8.7 | | CB §6.1 order | A13.11 |
| O §7.5 sampler lines | A8.9, A8.10 | | CB §6.2 verification | A13.11 |
| O §7.6 terms at 300+ | A8.8 | | CB §6.3 UNKNOWN | A20.3 |
| O §8.1 | A13.1 | | CB §7 evidence ledger | A13.12 |
| O §8.2 | A13.2, A13.3 | | AN §0 starting state | A12.1 |
| O §8.3 | A13.5 | | AN §1.1 small-wave displacement | A12.2 |
| O §8.4 | A13.6 | | AN §1.2 small-wave normal | A12.3 |
| O §8.5 | A13.7 | | AN §1.3 coast/beach waves | A12.4 |
| O §8.6 | A13.8 | | AN §1.4 flow | A12.5 |
| O §8.7 | A13.9 | | AN §1.5 large waves | A12.6 |
| O §8.8 | A13.10 | | AN §1.6 inland water | A18.1 |
| O §8.9 | A13.11, A20.3 | | AN §1.7 waterfalls | A18.2 |
| O §9 weather | A16 | | AN §2 port order | A12.7 |
| O §10 viewer change | A17 | | AN §2.1 implemented first increment | A12.8 (ocean), A18.3 (river/lake) |
| O §11 corrections to earlier notes | A19 | | AN §3 must not happen | A12.9 |
| O §12 not found / not proven (1-22) | A20.1 | | AN §4 sea strobe | A12.10 |
| O "Further evidence" | A20.4 | | AN §5 root-CBV alignment | A12.11 |
| FA header / sources | A1 | | AN §6 surf step | A11 |
| FA §1 what the chain dispatches | A9.1 | | AN §7 next increment | A18.4 |
| FA §2 technique list | A9.2 | | AN §8 refraction/absorption/caustics | A14.9 |
| FA §3(a) wind | A9.3 | | AN §9 river flow field / psRiver | A18.5 |
| FA §3(b) heights | A9.4 | | | |
| FA §3(c) perlin base | A9.5 | | | |
| FA §4 verdict | A9.6 | | | |

---

### A1. Scope, status, sources

- O: Status current, last verified 2026-11-14. Sources: exe, captures, shipped files. O supersedes `anno1800/engine/ENGINE-WATER.md`, `anno1800/engine/ENGINE-WATER-IMPL.md`, `anno1800/water/ENGINE-REFLECTION.md`, `anno1800/water/WATER-REFLECTION-MATH.md`, `anno1800/water/WATER-REFLECTION-PLAN.md`, `anno1800/water/WATER-FFT-NORMAL-SCALE.md`, `anno1800/engine/WATER-FFT-PORT.md`, `anno1800/engine/WATER-FFT-RESOURCES.md`, `anno1800/water/WATER-COAST-BLOCKINESS.md`, and the ocean/weather part of `anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md`.
- PG supersedes the `RenderOmission RO-WATER-PATCH water.patch.displacement` note in O §5.5.4 (status current, last verified 2026-11-14, rendered, frame-diffed).
- CB and AN: status current; CB last verified 2026-11-13 (doc), AN 2026-11-12 (doc). CB: nothing in `src/` was changed; the patch text is A13.4.
- NS: documentation only, no source changed, nothing built (2026-11-13). Method: `tools\annore\ghidra.ps1 --project ghproj_fft` (private clone of `ghproj_anim`, shared project was locked); `const`, `verify`, `decomp`, `fsearch`. The project has no analysed listing (`info`: *analysis none*), so `refs` is **unusable in it** — returned `0 reference(s)` for `0x14550d46c` and `0x14550ded0`, both demonstrably read (`0x141dab2c5`, `0x141dab301`). No absence claim rests on `refs`.
- FA: read-only audit of `ShippedOceanFftChain`; nothing built, no frame rendered. Sources read in full:

| what | file |
|---|---|
| the chain as implemented | `src/IslandEditor.Viewer/Rendering/ShippedOceanFftChain.cs` (1,200 lines) |
| its place in the frame | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Frame.cs:560-622`, `Rendering/Dx12Viewer.OceanFft.cs` |
| the shipped effect | `reference/shaders/1800/data/shaders/fx/water_ocean.fx:834-1212` (kernels), `:1275-1399` (techniques) |
| the surface that samples it | `src/IslandEditor.Rendering/Shaders/Water.hlsl:96-134, 195-246`; `Passes/WaterPass.cs:30-82` |
| the three omissions | `Environment/OceanFftConstants.cs:138-140`, `Environment/WaterSettings.cs:98-106` |
| prior evidence used | `docs/anno1800/engine/WATER-FFT-RESOURCES.md` §3.1, §3.2, §4.3, §8.2; `docs/anno1800/water/DATA.md` §8.2-§8.3; `docs/anno1800/engine/ENGINE-WATER.md` §2.2 |

Summary (O): the ocean surface is not a quad with a colour. It is a **CPU quadtree of 161 displaced patches**, shaded from a colour copy, a depth copy, a planar reflection, a 65 536-texel scattering cube and two gradient maps — one of which is the only wave map the FFT still produces.

---

### A2. Corrections ledger

#### A2.1 Corrections applied 2026-11-14 (capture re-measurement)

Source: `anno-editor-trunk\work\water\DEEPSEEK-ENGINE-WATER-CORRECTIONS.md`. Checked against **15 RenderDoc captures** (New World `anno1800_frame100367/12456/125265/136537/155420`, `day_frame14099`, nine Old World `m01_frame*`) and shipped shader sources. **No Ghidra run** for these — capture resource dumps, `events.jsonl`, pipeline state, shipped `file:line`. Resource ids (547, 774, …) are frame `anno1800_frame100367` unless stated. Section B of the source file is not corrected here; those passages are only labelled `UNVERIFIED (2026-11-14)`. **This table overrides any older statement anywhere.** Body text marks a corrected fact `(corrected 2026-11-14 #n)`.

| # | old claim | corrected statement | evidence |
|---:|---|---|---|
| 1 | the FFT produces `cSmallWaveDisplacementMapXZ/Y (3D)` | Small waves are not simulated. Both are **shipped** 48-slice BC6H 3D textures `waves_small_xz.dds` / `waves_small_y.dds`, indexed by `cWaveTime` as the third coordinate. The FFT produces only the large 2D map. | ocean draw binds vs t5/t6 = resources 1372/1352, BC6H 512²×48, byte-identical to the shipped files. `GetFFTWaveDisplacement` samples them with `float3(uv, cWaveTime)`. |
| 2 | "the five dispatches" of the FFT pass | The frame runs `csUpdateWaveSpectrum` (32×32), `csRadix008A_1` ×5 and `csRadix008A_2` ×1 (768×1×1 each, 128 threads), `csOceanFFTWrapUp` (16×16), `csOceanGradients` and `csOceanGradients2` (32×32), plus 5 `csGenerateMipsTex2D` per map (15). The maps are 6 mips. `InitWaveHeightMap` does not run in any captured frame. | 100367 events 9668-9793 |
| 3 | `FUN_141d14860` issues "the indirect instanced draw … from a GPU-written draw-args buffer" | **161 direct `DrawIndexedInstanced` calls, 1 instance each**, each with its own `cbOceanFFTPerCall` (patch scale/translation, `cUVBase`, `cLocalEye`): a CPU quadtree of 8-128 m patches on one shared 129×129 vertex grid. | 100367 `events.jsonl`, pipelines 1975/1978 |
| 4 | layers 0/1 of `FUN_141d1aa10` are "the two wave-map sets (small/large patch)" | **techniques 0/1**: `WaterFFT_TriStrip` (146 strips, back cull, pipeline 1975) and `WaterFFT_TriList` (15 seam lists, no cull, pipeline 1978). Same shaders and textures; only topology and cull differ. | technique order in water_ocean.fx; pipeline state diff |
| 5 | the sky cube is drawn "six times, one per face" | **5** `cbSkyCube` draws into the cube per frame (100367 events 7704/7712/7720/7728/7736), 5 in all 15 captures. The 64², 3-mip, RGBA16F description is correct. | `events.jsonl`, `rt: [567]` |
| 6 | reflection renders "model / prop / terrain / cloth / particle" | In the captures **only terrain** is drawn into the planar map (100367: 109 `vsTerrain`/`psTerrain#3` draws, mirrored cull). No model, prop or particle draw targets 774. | 100367 events 16102-16656 |
| 7 | reflection "at half res", then "the 10-tap offset blur into a second target" | Map 774 is **3840×2160 = main target size** (scale 1.0), 3 mips. `psWaterReflection` runs twice (6-index draws into 776, no depth, `cMipMapLevel` 0.0 then 1.0); each result is `CopyTextureRegion`'d into **774 mips 1 and 2**. The ocean samples 774, not 776. | events 16669/16673/16681/16685; ocean ps t9 = 774 |
| 8 | which of index 5 / 14 the ocean samples is unproven | Settled: `cReflectionColorMap` = 774 (colour/depth pair, 3 mips), `cReflectionDepthMap` = 775. TEMP is scratch for building mips. | as above |
| 9 | WaterInfos/WaterFlow "64×64", `cWaterInfoCoord = 1/GridWorldX` (island) | Grid is world/2 m per island (64×64 only for a 128 m island). GPU map is **session-wide** RGBA8 at 2 m (1184² for 2368 m session), every island's block placed at its session cell. `cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048). | ocean vs t8/t9 = 178038/178037; `cbWater.cWaterInfoCoord` captured |
| 10 | int16 → 4-channel conversion unknown | Byte reinterpretation. Cell = 4 bytes RGBA8: b0 depth, b1 coast, b2 beach/cliff, b3 static foam. "-1 0" over open sea = bytes (255, 255, 0, 0). Island block byte-identical in the GPU map on 147,426 of 147,456 cells. WaterFlow: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0. | 100367 texture 178037 vs colony01_c_01 `WaterInfos`; 300-island corpus decode |
| 11 | `cWaterFoamMap` probably `foam_0.dds`, BC7 1024², 11 mips | **`foam01_0.dds`, BC7 512², 10 mips** (ocean ps t14, resource 1371). | OCEAN-DRAW-INPUTS bindings |
| 12 | shipped `cWaterColorDeep`/`Shallow` is the raw XML triple | GPU gets XML **^2.2** (caribic XML (0.0784, 0.2275, 0.3961) → `cbWater` (0.003697, 0.038473, 0.130352)); same for Moderate_01 in m01. | `cbWater` captured |
| 13 | `cOceanPatchLength = WaveSize` (800), `WindStrength → cWaveWindSpeed`, `cWaveAmplitude = 0.25`, `cWaveSeed = 13`, `cWaveMinSize = ?` | Fitted from captured H0: `cOceanPatchLength = 4096` (constant), **`cWaveWindSpeed = WaveSize`** (850 caribic), `cWaveAmplitude = WaveAmplitude × 1e-8` (literal `0x14550d410` = 1.0e-8), `cWaveWindDamping = WindDamping`, `cWaveSeed = WaveSeed × 10` (130), `cWaveMinSize = 1000`. `WindStrength` → `cbPerFrame.cWindStrength`, dynamic (1.154 captured vs 1.111), **not read** by the ocean shaders. | H0 inversion: seed match 100 % of 117,601 cells, Phillips log-residual σ 0.0006 |
| 14 | `cGridLen`, `cDisplacementScale`, `cWaterQuality` etc. have no value, stay omissions | Captured, equal in all 15: `cUVScale 0.0625`, `cUVOffset 1/1024`, `cGridLen 0.125`, `cDisplacementScale 1/256`, `cTexelLengthX2 16`, `cPerlinAmplitude (35,39,46)`, `cPerlinOctave (0.45,0.23,1.09)`, `cPerlinGradient (2,2.2,2.6)`, `cPerlinSize 2.6`. `cChoppyScale = WaveChoppiness` (1.4 New World, 1.6 Old World). `cWaterQuality = 1.0`. | `cbOceanFFT`/`cbPerFrame` of 15 captures |
| 15 | water-effects cb `0x14550f130` = `{96, 96, 2304, 1/96}` | `cParticleMapSettings` = **(96, 96, 9216, 0.0104167)**; 9216 = 96², each WaterEffectsRender draw has 9216 instances. | 100367 `water.jsonl`; events 19381/19383/19385 |
| 16 | water surface is "a grid centred on the camera" | Quadtree of 8, 16, 32, 64, 128 m patches (scales 0.125-2), one shared 129×129 VB; index sets supply full and edge-dropped strips and 288/570-index seams. Patch size P used at about [8P, 16P) eye distance (measured). Entirely dry patches culled. | `cbOceanFFTPerCall` of 161/163/315 draws |
| 17 | `displacement = (small3D·(1−depth·0.7) + large2D·depth)·cDisplacementScale` | small waves also scaled **×0.8** before the mix. | `functions_water.fxh:76-77` |
| 18 | TEMP has 3 mips (line 207) / "index 5 has 3 mips" implying 14 does not | O contradicted itself. Only 774 (index 5) is shown to carry 3 mips. | — |

#### A2.2 Corrections carried in from superseded sources (none upgraded)

| # | corrected statement | source | label |
|---:|---|---|---|
| C1 | `1e-8` is a spectrum-amplitude scale applied **once**, on the CPU, to `<WaveAmplitude>`: `0x141d1834b MULSS XMM0,[0x14550d410]` → `0x141d18353` = `cbHeightMapInit.cWaveAmplitude`. Not a height scale, not applied twice. | NS §0.1, §1.3 | CONFIRMED (instruction) |
| C2 | Small-wave volumes are **BC6H_SF16** 512×512×48, 1 mip, 12,583,060 B each; payload 12,582,912 B = 1 B/texel = BC6H block size (16 B per 4×4). "1 B/texel does not match, decode UNKNOWN" superseded. **UNVERIFIED (2026-11-14):** BC formats are not a legal D3D format for a 3D texture; the format the viewer creates for `Texture3D` needs `--debug-device` confirmation. | AN §2.1 correction; `WATER-FFT-PORT.md` §3; engine-water-impl §11.1 superseded | CONFIRMED (header + byte count); legality UNVERIFIED |
| C3 | `cOceanPatchLength` = **4096.0**, first float of the FFT config block (`d_141d157b0.c:88`, `0x45800000`) — not `<WaveSize>`; `<WaveSize>` reaches the spectrum through `cWaveWindSpeed`. | engine-water-impl §12.2; `ANNO1800-WATER-CONSTANTS-TRACE.md` §1, §4b | CONFIRMED (capture fit + literal) |
| C4 | `cWaveSeed` from code literal `0xd` (13), not ambient XML; equals `<WaveSeed>13</WaveSeed>` (`moderate_01.xml:79`). Uploaded `13 × 10 = 130`. | engine-water-impl §12.3 (`d_141ec2550.c:54`, `dump:2985`) | CONFIRMED |
| C5 | `cbOceanFFT` is **80 B** (72 B fields); `cbOceanFFTPerCall` **160 B** (156 B fields). `0x48`/`0x9c` are field bytes. `cWaterInfoDebugMode` at `+68`, missing from the viewer's record. | `WATER-FFT-RESOURCES.md` §7.4, §5 (RDEF) | CONFIRMED (RDEF) |
| C6 | Radix thread count **98,304** (786,432 / 8), 768 groups of 128 — not 32,768. Six-stage table's `cThreadCount` column is `cOStride`, its `cIStride` column is `cPStride`; fetch strides 32768/4096/512/64/8/1. All six stages carry a real twiddle. | `WATER-FFT-RESOURCES.md` §4.3, §7.3, §8.2 | CONFIRMED (instructions + `WaterFftRadixTests`) |
| C7 | H(0)/Ω buffers **264,705 / 264,188 elements** (516-pitch, transposed), not 512²: 512² reads 2,561 elements past the end; padding must be zero. | `WATER-FFT-RESOURCES.md` §3.1 | CONFIRMED |
| C8 | Mirror plane **`y = 0.02`**, not `y = 0`. Fitted 3/3 frames (`h = 0.02000119 / 0.01999980 / 0.01999471`); `cCamPosition.y` = exact negation `−42.6019974` while `cMtxViewInv[3].y = −42.5619812` (`2h` off). `R(0.02)·V_main` reproduces the view to `3.8e-5`. | `WATER-REFLECTION-MATH.md` §0, §1.3, §1.4 | CONFIRMED-2 |
| C9 | Reflection target **full resolution, 3 mips**; ocean samples **raw** colour map (774); blur writes TEMP, copied back into 774 mips 1-2. `cScreenReflectResFactor = 0.5` sizes the **SSR chain** (1920×1080, targets 417-422). `ANNO1800-WATER-CAPTURES.md` §E9's "×0.5 belongs to the mirrored-scene pass" is **superseded**. | ENGINE-WATER §0.0 #7/#8; `ENGINE-REFLECTION.md` §1.4 | CONFIRMED (15 captures) |
| C10 | `cUVScale`/`cUVOffset` **not** per-patch: written once per frame in `0x141daaf70` (`141dab309` = 0.0625, `141dab2f2` = `0x3a800000` = 1/1024). Per-patch pair is `cUVBase`/`cPerlinMovement` in `0x141d1aa10`. | `WATER-CROSS-REFERENCE.md` §4.5 | CONFIRMED |
| C11 | `cWaveTime` and `cTimer.x` are **independent accumulators**: `cWaveTime − 0.1·cTimer.x` = 2.27-3.10 s over nine frames, not a "≈2.3 s constant offset". | `ANNO1800-WATER-CAPTURES.md` §E3.3 | CONFIRMED (capture) |
| C12 | Water colours reach the GPU **gamma-decoded** (`pow(x,2.2)`, `141dab15d/141dab165/141dab16b` deep, `141dab1b9/141dab1be` shallow, exponent `0x14550da78`). Uploading the XML triple as linear is off by up to 0.171 in one channel. | ENGINE-WATER §0.0 #12; `WATER-CROSS-REFERENCE.md` §4.2; `ANNO1800-WATER-CAPTURES.md` §W.3.1 (sRGB→linear residual 0.0042) | CONFIRMED |
| C13 | "3 of 20 water textures bound" (`WATER-COMPLETENESS.md`) is a 2026-11-10/11 snapshot. 2026-11-13: FFT gradient maps, both small-wave volumes, `WaterInfos`, planar reflection, surf maps bound; `WaterFlow`, foam, sky cube, refraction copy, physical-wave *inputs* still missing. Delivery chain: `DATA.md` §7. | `WATER-CROSS-REFERENCE.md` §0 (62 rows); `DELIVERY-WATER-2026-11-10.md` §11 | per-row labels in `DATA.md` §7 |
| C14 | `cWaterFoamMap` = `foam01_0.dds` (BC7 512², 10 mips), not `beach_foam_0.dds`, not `foam_0.dds`. Engine path `data/graphics/effects/water/foam01.psd` (`0x14520d480`), bound by name in `FUN_141ec3510`. | ENGINE-WATER §0.0 #11; `DELIVERY-WATER-2026-11-10.md` §8 | CONFIRMED |
| C15 | Live caustics are **analytic** (`functions_water.fxh:104-167`, called at `water_ocean.fx:509`), read `cSmallWaveGradientMap`; `caustics.dds` loaded by the engine but sampled only by the **commented-out** path (`:181-195`). Do not bind it. | engine-water-impl §12.6; `DELIVERY-WATER-2026-11-10.md` §2 row 4 | CONFIRMED |

---

### A3. Chain overview and pass order

#### A3.1 Chain at a glance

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
   (corrected 2026-11-14, #1)

pass 8     Reflection  141c394e0 / 141c394f0 / 141c39500 / 141c39530 / 141c39540
        |  mirrored terrain only (109 draws in 100367; corrected #6)
        v  RTT_REFLECTION  = RT_REFLECTION_MAP_COLOR + RT_REFLECTION_MAP_DEPTH
           water_reflection.fx tWaterReflection -> RTT_WATER_REFLECTION = RT_REFLECTION_MAP_TEMP

"Sky (after opaque)"  phase 0x02, 141dc2670   sky.fx t2 SkyBoxAtmosphere   (the visible dome)
renderer 0x0b slot 11 141da2760               sky.fx t0 SkyCubeMap  x5     RTT_SKY_CUBEMAP
        |                                     (5 faces per frame, all 15 captures; 6-slice cube; corrected #5)
        |                                                                 (64x64x6, 3 mips, RGBA16F)
        v
pass 0x10  Ocean water rendering  141d1a460 -> 141d1aa10 (2 techniques (strips, seam lists) x N patches; corrected #4)
           water_ocean.fx t0 WaterFFT_TriStrip / t1 WaterFFT_TriList      RTT_DEFAULT

pass 0x03  Render Water Effects  141d1ba30   water_effects.fx t7          RTT_DEFAULT
```

Every water pass is registered by the engine, not the shader file. Pass-IO table for `0x10` (records 84-100, `docs\anno1800\reference\testings\RD3D-TARGETS.md:383-399`): `defaultColorCopy`, `defaultDepthCopy`, `shadowMapDepth`, `shadowInfo`, `fftLargeWaveDisplRead`, `fftLargeWaveDisplCompute`, `fftGradients0/1`, `physWavesNext`, `physWavesNorm`, `waterReflect`, **`skyCubeMap`** (`:394`), `waveHeights0/1`, `defaultColor`, `defaultDepth`, `waveHeightsStaging` (`RD3D-SHADERS.md:326`).
**UNVERIFIED (2026-11-14):** this 16-name table. Check: the ocean draws bind no wave-height target, and `psOceanWaveHeightsDownsample` appears in only 4 captures, reading the fresh wrap-up slot — check the table in the exe.

#### A3.2 Pass order

| # | pass | engine address | writes | dispatch / geometry |
|---:|---|---|---|---|
| 1 | opaque colour + depth | — | `cColorBufferCopy`, `cDepthBufferCopy` | full res |
| 2 | sky cube | `FUN_141da2760` (renderer `0x0b` slot 11) | `RTT_SKY_CUBEMAP` 64²×6×3 mips | 5 faces per frame (A5.4), `sky.fx` tech 0 |
| 3 | planar reflection | `FUN_141c394e0/4f0/500/530/540` (pass 8) | `RT_REFLECTION_MAP_COLOR` + `_DEPTH` | mirrored view-proj, full res, 3 mips |
| 4 | reflection blur | `water_reflection.fx` `tWaterReflection` | `RT_REFLECTION_MAP_TEMP` (copied into colour mips 1-2) | two 6-index draws, `cMipMapLevel` 0 then 1 |
| 5 | FFT simulation | `FUN_141d1a1b0` → `FUN_141d18260` | A7 | 32×32 / 16×16 / 768×1 groups |
| 6 | ocean surface | `FUN_141d1a460` → `FUN_141d1aa10` ×2 | `RTT_DEFAULT` | 161 direct 1-instance draws, tech 0 then tech 1 |
| 7 | water effects | `FUN_141d1ba30` | `RTT_DEFAULT` | `water_effects.fx` t7 |

---

### A4. Inputs: ambient `<Water>` → struct → GPU

#### A4.1 The shipped block

`data/config/engine/ambientsettings/local/moderate_01.xml` (3,008 B):

| line | XML | `CAmbientSettings` field |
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

- Reader `FUN_141c70b20` (name → offset deserialiser), offsets in `docs\anno1800\reference\testings\RD3D-SHADOW-WATER.md:738-786`.
- `<Water>` spans lines 75-92, closes at `:92`; `<WindStrength>` is its **sibling** at `:74`. Struct adjacency (`+0xb2c` next to `+0xb30`) does not prove `WindStrength` is a child of `<Water>` — element path **not proven**. Read `WaveAmplitude`..`WaterColorShallow` from `<Water>`, `WindStrength` from the ambient root.
- `<Water>` element names are the engine's own table: contiguous ASCII in `.xtext` `0x1451e8c28 WaveAmplitude … 0x1451e8ce8 WaterColorDeep` (`WATER-CROSS-REFERENCE.md` §4.1).
- **UNVERIFIED (2026-11-14):** absolute offsets `+0xb2c..+0xb6c`. Relative layout confirmed (parser `FUN_141c713b6`: +0 WaveAmplitude … +0x24 Deep, +0x30 Shallow); confirm the absolute base in `FUN_141c70b20`.
- Other regions (values quoted elsewhere): caribic `WaveSize` 850, `cChoppyScale` 1.4 NW / 1.6 OW; `<CausticsIntensity>` 1.0 Moderate, 0.5 New World/Enbesa, 0.15 Arctic (AN §8). NS quotes `cWaveWindDamping` = **0.3** and amplitude `<WaveAmplitude>` 0.5 → 5e-9 (region not named in NS; differs from moderate_01's 0.5 damping / 0.25 amplitude — see A20.5).

#### A4.2 Where they land

| shader constant | cbuffer | declared at | shipped value |
|---|---|---|---|
| `cWaterColorDeep` | `cbWater` | `constants_water.fxh:19` | XML ^2.2 — caribic (0.0784, 0.2275, 0.3961) → (0.003697, 0.038473, 0.130352); Moderate_01 confirmed in m01 (corrected #12) |
| `cWaterColorShallow` | `cbWater` | `constants_water.fxh:21` | XML ^2.2 (Moderate_01 `(0, 0.77, 0.82)` before the power) |
| `cWaterInfoCoord` | `cbWater` | `constants_water.fxh:23` | 1/session size (A13.1) |
| `cAbsorption`, `cCausticsIntensity`, `cWaterLightDepth`, `cWaterViewDepth` | `cbPerFrame` (b0) | `constants.fxh:170-173` | 3.5 / 1.0 / 10 / 12 |
| `cWaterQuality` | `cbPerFrame` (b0) | `constants.fxh:205` | 0..1 quality scalar; captured 1.0 |
| `cDayNight` | `cbPerFrame` (b0) | `constants.fxh:84` | time-of-day |
| `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed` | `cbHeightMapInit` | `constants_water.fxh:62-70` | 4096 (constant) / WaveAmplitude × 1e-8 / WaveSize 850 (caribic) / WindDamping / 1000 / WaveSeed × 10 = 130 (corrected #13; previously WaveSize 800 / 0.25 / WindStrength / WindDamping / ? / 13) |
| `cUVScale`, `cUVOffset`, `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cWaveTime` | `cbOceanFFT` | `constants_water.fxh:28-42` | 0.0625 / 1/1024 / WaveChoppiness (1.4 NW, 1.6 OW) / 0.125 / 1/256 / frame clock (`cTexelLengthX2 16` also captured) (corrected #14) |
| `cMtxOceanLocal`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement`, `cLocalEye` | `cbOceanFFTPerCall` | `constants_water.fxh:44-51` | — |
| `cScatteringSunColor`, `cScatteringZenithColor`, … | `cbScattering` (b2) | `constants_scattering.fxh:17-33` | ambient `<Atmosphere>` |
| `cMtxViewProjTex`, `cMtxProjInv`, `cMtxViewInv`, `cProjDesc`, `cCamPosition` | `cbCamera` (b1) | `constants.fxh:212-235` | camera |

- The assignment statements `CAmbientSettings+0xb2c..` → `cbWater`/`cbOceanFFT` are **not located in the exe** (`RD3D-SHADOW-WATER.md:788-800`); the capture fit settles the mapping (#13). `WindStrength` does **not** feed the ocean: → `cbPerFrame.cWindStrength`, unread by water shaders.
- Intermediate object: water manager block `DAT_1462bc748`, fields `+0x13c..+0x178` mirror `<Water>` field for field, refreshed every frame by `FUN_141ec4e80` (INFERRED writer; `ANNO1800-WATER-CONSTANTS-TRACE.md` §4b — its inference "WaveSize feeds `cWaveWindSpeed`, patch stays 4096" is ADOPTED by the capture fit).

#### A4.3 Engine literals that shape the pass

| address | value | use |
|---|---|---|
| `DAT_14550ded0` | `512.0` | `FFT_MAP_SIZE` |
| `DAT_1451fb7c8/cc/d0/d4` | 262144 / 512 / 512 / 516 | FFT buffer address offsets and dims |
| `DAT_1451fb8a0` | 524288 | `ADDRESS_OFFSET_DY` |
| `DAT_14550dd64` / `DAT_14550de88` | 35.0 / 320.0 | perlin ↔ FFT patch blend band |
| `DAT_14550d580` | 0.1 | water clock scale (`renderer+0x40`) |
| `DAT_14550dde0` / `DAT_14550d4c0` | 96.0 / 1/96 | `PARTICLE_MAP_SIZE` (water effects) |
| `0x14550f130` | `{96, 96, 9216, 0.0104167}` | water-effects cb = `cParticleMapSettings` (corrected #15; previously {96, 96, 2304, 1/96}) |
| `DAT_14550f350` | four floats | default descriptor `+0x4c..+0x5c` |
| `DAT_1462bc5e8+0xf0` | float | reflection RT resolution scale |
| `DAT_1462bc5e8+0xf5` | bool | `PHYSICAL_WAVES_ENABLED` |
| `DAT_1462bc5e8+0xf8` | int | physical-wave grid (dispatch = `(n+7)>>3`) |
| `DAT_1462bc5e8+0xfc` | uint | cascade LOD scale (shifted per level) |

(`RD3D-SHADOW-WATER.md:806-846`; `renderer.c:272370-272474`.) Patch-level: `DAT_14550d700 = 0.5` (neighbour-lookup step), `DAT_14550dbec = 4.0` (LOD distance factor per level), `DAT_14550d84c/dbe8/da44 = 0.999/3.999/1.999` (LOD hysteresis), read in `renderer.c:462890-463084`.
**UNVERIFIED (2026-11-14):** `0x14550dde0/d4c0`, `0x14550f350`, `settings+0xf0/0xf8/0xfc`. Check: read the literals in Ghidra. The `+0xf8` dispatch `(n+7)>>3` is consistent with the capture (256 groups → 2048² target).

#### A4.4 `cbHeightMapInit` declaration and fill

`shared cbuffer cbHeightMapInit` — `constants_water.fxh:62-70`: `cOceanPatchLength, cWaveAmplitude, cWaveWindSpeed, cWaveWindDamping, cWaveMinSize, uint cWaveSeed`. Filled by `FUN_141d18260` into a 0x18-byte block (`param_5+0x10..+0x24`):

```
141d1833f  LEA R15,[RBX + 0x10]                 ; cbHeightMapInit base = block + 0x10
141d18343  MOV [R15],EAX                        ; +0x00 cOceanPatchLength
141d18346  MOVSS XMM0, dword ptr [RSI + 0x4c]  ; <WaveAmplitude> preset (OceanSim +0x4c)
141d1834b  MULSS XMM0, dword ptr [0x14550d410] ; x 1e-8      <- THE ONE SPECTRUM SCALE
141d18353  MOVSS dword ptr [RBX + 0x14], XMM0  ; +0x04 cWaveAmplitude
141d18358  MOV EAX,[RSI + 0x58] / 141d1835b MOV [RBX+0x20],EAX   ; +0x10 cWaveMinSize
141d1835e  MOV EAX,[RSI + 0x54] / 141d18361 MOV [RBX+0x1c],EAX   ; +0x0c cWaveWindDamping
141d18364  MOV EAX,[RSI + 0x50] / 141d18367 MOV [RBX+0x18],EAX   ; +0x08 cWaveWindSpeed
141d1836a  MOV EAX,[RSI + 0x5c]                                  ; +0x14 cWaveSeed
141d1836d  LEA ECX,[RAX + RAX*0x4] / 141d18370 ADD ECX,ECX       ;   x10
141d18372  MOV dword ptr [RBX + 0x24],ECX
```

- `0x14550d410` = `9.99999993922529e-09` (`const`). It sits in a pool of unrelated tiny constants (`0x14550d40c = 1e-12`, `0x14550d410 = 1e-8`, `0x14550d414 = 1e-7`, `0x14550d418 = 2^-23`, `0x14550d41c = 5e-7`, `0x14550d420 = 2^-20`), so the address alone proves nothing; `0x141d1834b` is the evidence. (`ENGINE-WATER-IMPL.md` §3.3 reached the same instruction.)
- Per `ENGINE-WATER-IMPL.md` §12.3: the presets are code literals handed in by `FUN_141ec2550`. The `WATER_SET_DESC_FFT` message and its consumer `OceanSim_SetDescFFT 0x141c65b50` are decoded in §E7.8; the 2026-11-29 "sender found" match was **withdrawn** — it is OpenSSL TLS state-machine code whose `0xA2` only collides with the water opcode — so at run time these five values come from `manager+0x140..+0x150` copied into the sim by `0x141d17630` (§E7.8), not from the message.

---

### A5. Producers: renderers and passes

#### A5.1 Renderer `0x08` — water (`DAT_1462bc658`, vtable `0x1451fb800`, 0xe8 B)

| off | content | proof |
|---:|---|---|
| `+0x28` | `data/shaders/fx/water_ocean.fx` | `renderer.c:272498` (`FUN_140051850(...,L"data/shaders/fx/water_ocean.fx")` in `FUN_141daa620`); `RD3D-SHADOW-WATER.md:467` |
| `+0x30` | `data/shaders/include/constants_water.fxh` | `renderer.c:272256` |
| `+0x38` | `data/shaders/fx/water_effects.fx` | `renderer.c:272274` |
| `+0x40` | simulation clock, `+0x40 += dt_s * 0.1` | `141daa5b0` (`RD3D-SHADOW-WATER.md:82`) |

16 compile defines for `water_ocean.fx` (`FUN_141daa620`, `renderer.c:272370-272500`): `CS_BLOCK_SIZE_X/Y = 16`, `COHERENCY_GRANULARITY = 128`, `FFT_MAP_SIZE = 512.0` (`DAT_14550ded0`), `FFT_MAP_SIZE_DIV = 256.0` (`DAT_14550de70`), `ACTUAL_DIM = 512` (`DAT_1451fc260`), `IN_WIDTH = 516` (`DAT_1451fb7d4`), `OUT_WIDTH = 512` (`DAT_1451fb7d0`), `OUT_HEIGHT = 512` (`DAT_1451fb7cc`), `ADDRESS_OFFSET_DX = 262144` (`DAT_1451fb7c8`), `ADDRESS_OFFSET_DY = 524288` (`DAT_1451fb8a0`), `PATCH_BLEND_BEGIN = 35.0` (`DAT_14550dd64`), `PATCH_BLEND_END = 320.0` (`DAT_14550de88`), `FFT_WRAPUP_THREAD_GROUPS = 32`, `FFT_GRADIENTS_THREAD_GROUPS = 16`, and `PHYSICAL_WAVES_ENABLED` **only if** `DAT_1462bc5e8+0xf5 != 0` (`renderer.c:272474`). The same 15 values are `LocalDefines` in all 96 DX12 variants, each also a symbolic define in the HLSL consuming it (`WATER-FFT-RESOURCES.md` §1.3).
- **UNVERIFIED (2026-11-14):** the `+0x28/+0x30/+0x38/+0x40` layout and all 16 defines with their `DAT_` addresses. Check: Ghidra `FUN_141daa620`. Confirmed only: CS_BLOCK 16, COHERENCY 128, WRAPUP 32, GRADIENTS 16 (DXBC `dcl_thread_group`), PATCH_BLEND 35/320 (DXBC literals), ACTUAL_DIM 512 and IN_WIDTH 516 (H0 buffer 513×516), the `+0x40` clock (`0x141daa5da` ÷1000, `0x141daa5e2` ×0.1).
- **UNVERIFIED (2026-11-14):** `PHYSICAL_WAVES_ENABLED` set only by `settings+0xf5`. `csPhysicalWaves` runs in 14/15 captures (all with an ocean), so the flag was on in every capture; check the store to `+0xf5` against the graphics option.

#### A5.2 Pass `0x12` — FFT simulation, `141d1a1b0`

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

(`RD3D-SHADOW-WATER-DECOMPILED.txt:2851-2930`; technique numbers at the `FUN_141cdd150` call sites `...:2884` (0xb), `...:3017` (7), `...:3044` (8), `...:3089` (`(side^1)+2`).)
**UNVERIFIED (2026-11-14):** gate lists and SetSRV wrapper offsets of `141d1a1b0` and `141d1a460`. Check: decompile; map wrappers to resources with RenderDoc `GetUsage` on 774/775 and the weather volume.

Technique index = file order in `water_ocean.fx`:

| exe technique | shader technique | file:line | numthreads | dispatch |
|---:|---|---|---|---|
| `0x0b` = 11 | `OceanFFTWrapUp` | `water_ocean.fx:1393-1399` | 32² | 16×16 = 512² |
| 2 | `OceanGradients` | `:1303-1309` | 16² | 32×32 = 512² |
| 3 | `OceanGradients2` | `:1311-1317` | 16² | 32×32 = 512² |
| 7 | `InitWaveHeightMap` | `:1361-1367` | 16² | declared; **never dispatched in a capture** |
| 8 | `UpdateWaveSpectrumCS` | `:1369-1375` | 16² | 32×32 = 512² |

This is not the frame's dispatch list; the captured frame runs about two dozen dispatches (#2).
`FUN_141d18260` binds `sim+0x8080/+0x8082/+0x8084/+0x8086` (the four wave maps) to SRV wrappers `+0x40/+0x48/+0x50/+0x58`, runs t7 (only while `sim+0x1a` is set, then clears it) and t8, then calls `FUN_141d14860`, which is **not** an indirect draw (#3; `RD3D-SHADOW-WATER-DECOMPILED.txt:2937-3065`).

What the FFT computes (shader):
- `csInitWaveHeightMap` (tech 7, never dispatched in a capture) — Phillips, `K.y = (-512/2 + x) * (2π / cOceanPatchLength)` (`water_ocean.fx:1050-1051`), `phil = sqrt(Phillips(K, windDir, v, a, dirDepend, minWaveSize))` (`:1053`, `Phillips` at `functions_water.fxh:330-350`), Gaussian pair packed as two f16 in one uint (`:1057-1061`, `PackFloat16_2` at `:845-848`), `omega = sqrt(g·|K|)`, `GRAV_ACCEL = 981.0` cm/s² (`:1077`, `constants_water.fxh:11`).
- `csUpdateWaveSpectrum` — `H(t)` from `H0(k)`, `H0(-k)`, `sincos(omega·t / 0.13)` (`:1094-1099`), then `Dx(t), Dy(t)` (`:1116-1123`) at `out_index`, `+ADDRESS_OFFSET_DX`, `+ADDRESS_OFFSET_DY`.
- `csRadix008A_1/2` — radix-8 butterflies (`:1129-1192`, `FFT_forward_8` / `TWIDDLE_8` at `functions_water.fxh:400-437`).
- `csOceanFFTWrapUp` — sign correction `cos(π(m1+m2))`, `dx/dy/dz` scaled by `cChoppyScale`, output `float4(dx, dy, dz, 1)` into `cDstDataTex` (`:1196-1212`).
- `csOceanGradients` / `csOceanGradients2` — finite differences of the 3D small-wave maps (`:870-877`) resp. 2D large-wave map (`:914-917`); `gradient = -(dy/dx, dy/dz)` (`:880`), Jacobian `J` (`:883-885`), `fold = max(1-J, 0)`, output `float4(gradient, 0, fold²)` (`:891`) — `.rg` normal gradient, `.a` foam/fold mask.

#### A5.3 Pass `0x10` — ocean surface, `141d1a460`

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
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 0);   // technique 0 = WaterFFT_TriStrip
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 1);   // technique 1 = WaterFFT_TriList
```

(`RD3D-SHADOW-WATER-DECOMPILED.txt:3141-3312`; also `dump:3144-3312`.) `FUN_141d1aa10` walks the cascade vector (stride `0x24`), computes the entry once (`FUN_141ec76d0`) if `+0x10 == -1` and `[5..7]` are `-NaN`, uploads per-cascade constants at `this+0x88..+0x120` (patch rect, `pfVar1[2]/(settings+0xfc >> level)`, UV scale/offset, clock `renderer+0x40`, a 4×4 built by `FUN_141fb2000`), draws with `ctx->vtbl[0xa8]`. Call 0 uses cascade field `[1]`, call 1 field `[4]` (`...:3783-3793`). The two calls are techniques 0/1 (#4).
- Root layouts of the two techniques are identical except `Topology` and state block: `TriStrip` uses `sbWaterFFT` (`water_ocean.fx:1217-1240`, culled), `TriList` uses `sbWaterFFTNoCull` with `CullMode = NONE` (`:1242-1265`). They are the **only** variant-dependent layouts among the seven (2 distinct `WaterFFT_TriList` root layouts, 6 distinct `psWaterFFT` register sets over the 96 DX12 variants, selected by `SHADER_QUALITY` → `RAIN_RIPPLES_ENABLED`, `PHYSICAL_WAVES_ENABLED`) — read pixel/vertex SRV registers from the selected variant's RDEF, never typed (`WATER-FFT-RESOURCES.md` §2.7).
- Technique order in the file: `WaterFFT_TriStrip` `:1275-1287`, `WaterFFT_TriList` `:1289-1301`, `OceanGradients` `:1303`, `OceanGradients2` `:1311`, `OceanWaveHeightsDownsample` `:1319`, `OceanWaveHeightsBlur_1/2` `:1333/:1347`, `InitWaveHeightMap` `:1361`, `UpdateWaveSpectrumCS` `:1369`, `FftCS1` `:1377`, `FftCS2` `:1385`, `OceanFFTWrapUp` `:1393` — 12 techniques, 7 compute.
- Wave-name → wrapper map for the surface pass: `FUN_141ec2550` (`d_141ec2550.c:62-92`), stored at `watermgr+0x38..+0x70`:

```
+0x38 cWaterInfoMap          +0x50 cSmallWaveDisplacementMapXZ   +0x68 cSmallWaveGradientMap
+0x40 cPhysicalWavesMap0     +0x58 cSmallWaveDisplacementMapY    +0x70 cLargeWaveGradientMap
+0x48 cPhysicalWavesMap1     +0x60 cLargeWaveDisplacementMap
```

#### A5.4 Producer of `cSkyRenderTarget` — `RTT_SKY_CUBEMAP`

| fact | proof |
|---|---|
| created at `FUN_141eae440` (vtable slot 3 of `manager[0x1d]`), stored at `param_1+0xb0` | `RD3D-VTABLES.md:1353`; `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4244-4300` |
| descriptor: 64×64, **6 slices**, **3 mips**, kind 5 = cube, colour EFormat `0x1b`, flags `0x300` | `...:4246-4268`: `uStack_e8=0x40, uStack_e4=0x40, uStack_dc=6, uStack_d8=3, uStack_d4=5, uStack_d0=0x1b, uStack_c8=0x300` |
| name `"RT_SKY_CUBEMAP"` at `:4294`, `FUN_141ebe620(..., 0xb)` at `:4304` | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4294-4304` |
| `DAT_1462bc710` is that object | `FUN_141c3dd70` case `0x1d`: `DAT_1462bc710 = puVar6` (`renderer.c:38607`), vtable `0x145206d78` |
| drawn **5 faces per frame** (#5): `FUN_141da2760` loops over 5 faces in every capture (100367 events 7704-7736); per-face 4×4 at `this+0x80..0xbc` uploaded as 0x40 B (`renderer.c:267664`), RT `*(DAT_1462bc710+0xb0)` (`renderer.c:267586`). Why 5 not 6: UNVERIFIED | `events.jsonl`, `rt: [567]` |
| effect = `sky.fx` **technique 0** | `FUN_141cdd150(*(param_1+0x28), 0)` (`renderer.c:267596`); `sky.fx:268-283` = `technique SkyCubeMap { RenderTarget = RTT_SKY_CUBEMAP; … }` |
| pass 0 → `psSkyCubeMap`, writes **only scattering** | `sky.fx:100-105` (`psSkyCubeMap` = `ComputeSkyAndSunColor` = `ComputeSkyColor`, `sky.fx:53-60`); pass 1 → flat grey `sky.fx:107-111` |
| `RTT_SKY_CUBEMAP` is the only cube RT in the 29-entry table | `RD3D-RTT-DEFINITIONS.md:167` |
| visible sky is a *different* technique | `FUN_141dc2670` = "Sky (after opaque)" (phase 2), `BeginTechnique(effect, 2)` = `SkyBoxAtmosphere` (`renderer.c:289515`; `sky.fx:307-320`) |

`sky.fx` `psSkyBox` mixes `atmosphereColor` with `skyBoxColor * 2.0` (cloud box) — so the cube (pass 0) has only the scattering and the water shader re-adds clouds itself (`water_ocean.fx:365-371`).
- **UNVERIFIED (2026-11-14):** "Sky (after opaque)" `141dc2670` using technique 2, and renderer `0x0b` slot 11 being the cube's only producer. Check: technique 2 = `SkyBoxAtmosphere` matches file order; confirm call sites; explain the **5** faces (a skipped −Y face?) by decoding the per-face 4×4 in `cbSkyCube` of events 7704-7736.
- **UNVERIFIED (2026-11-14):** cube flags `0x300` and TEMP descriptor = colour descriptor. Check: RenderDoc resource description of 567 and 776.

---

### A6. Targets, resources, sampling order

#### A6.1 Targets and formats

EFormat → DXGI: `0x1b` = 27 = `R16G16B16A16_FLOAT` (DXGI 10), `3` = `D32_FLOAT_S8X24_UINT`, `0x1d` = 29 = `R32G32B32A32_FLOAT`, `0x12` = 18 = `R16_FLOAT` (`RD3D-TARGETS.md:158-185`, `AGENT-CODEC.md:66-90`).

| engine name | `RTT_*` | resource name | format / size | proof |
|---|---|---|---|---|
| `skyCubeMap` | 11 `RTT_SKY_CUBEMAP` | `RT_SKY_CUBEMAP` | **64×64, 6 faces, 3 mips, R16G16B16A16F**, flags `0x300` | `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4304`; `RD3D-RTT-DEFINITIONS.md:205` |
| `waterReflect` | 14 `RTT_WATER_REFLECTION` | `RT_REFLECTION_MAP_TEMP` | same create descriptor as the colour slice, only the name replaced (backbuffer × `settings+0xf0`, R16G16B16A16F). **Scratch only**; only index 5 (774) is shown to carry 3 mips (#7/#18) | `...:4535-4546`; events 16669-16685 |
| — | 5 `RTT_REFLECTION` | `RT_REFLECTION_MAP_COLOR` + `RT_REFLECTION_MAP_DEPTH` | colour: backbuffer × `settings+0xf0` (captured **full res**, scale 1.0), **3 mips**, R16G16B16A16F, flags 8; depth: D32FS8 | `...:4440-4520` (`uStack_1d0=0x1b`, `uStack_1d8=3`, `uStack_15c=3`); events 16102-16656 |
| `defaultColorCopy` | — | — | copy of main colour (pass IO `a=0,b=0x15`); `DecompressLDR` ×4 when `HDR_ENABLED` off (`functions.fxh:86-101`). **UNVERIFIED (2026-11-14)**: check `HDR_ENABLED` in captured `psWaterFFT` DXBC (×4 / ×0.25); main target 616 is RGBA16F | `RD3D-TARGETS.md:383,114` |
| `defaultDepthCopy` | 8 `RTT_DEFAULT_DEPTH_COPY` | `RT_DEFAULT_DEPTH_COPY` | depth copy | `RD3D-RTT-DEFINITIONS.md:164` |
| `waveHeights0/1` | — | dynamic | **`RenderTarget = R16F`** — the three wave-height techniques declare their target by EFormat name, not RTT (`RD3D-FXO-SCHEMA.md:346`) | `water_ocean.fx:1321,1335,1349` |
| `fftH0`, `fftOmega` | — | — | structured buffer, packed `float16×2` per uint | `water_ocean.fx:1061`; `constants_water.fxh:86-89` |
| `fftLargeWaveDisplCompute` → `fftLargeWaveDisplRead` | — | `cLargeWaveDisplacementMap` | `RWTexture2D<float4>` → `Texture2D` | `water_ocean.fx:891,931`; `constants.fxh:296` |
| `fftGradients0/1` | — | `cSmallWaveGradientMap` / `cLargeWaveGradientMap` | `float4(gradient, 0, fold²)` | `water_ocean.fx:891,931`; `constants.fxh:297-298` |
| `physWavesCur/Next/Norm` | 12/13 | `RT_PHYSICAL_WAVES_0/1` | `RWTexture2D<float4>`, **R16G16B16A16F** (EFormat 27 → DXGI 10) | `water_physical_waves.fx:14-15`; `RD3D-RTT-DEFINITIONS.md:168-169` (pairing inferred, `RD3D-TARGETS.md:656`); `FUN_141ec4440` template `uStack_210 = 0x1b` |
| `waterReflect`/`tmpWaterReflect` (phase 8) | — | — | pass-8 render/read targets | `RD3D-TARGETS.md:72-73` |
| `shadowMapDepth` | 4 `RTT_SHADOW` | `RT_SHADOW_DEPTH` | depth | `RD3D-RTT-DEFINITIONS.md:160` |

- `cReflectionColorMap` / `cReflectionDepthMap` = two slices of `watermgr+0xc8` (`+0xc8+0x08`, `+0xc8+0x48`, bound in `FUN_141d1a460`); `watermgr+0xc8` set in `FUN_141ec3b70` to the texture also stored as `manager[0x59]` = **RTT index 5** (`RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4520`).
- **CONFIRMED (2026-11-14): the large-wave map is a 3-slot ring.** Wrap-up target rotates over resources **548 / 546 / 547 by frame `mod 3`**. The ocean reads the slot written **two frames earlier**; the CPU staging downsample reads the fresh one. 15 captures; no Ghidra run.

#### A6.2 Resource list a port must have

`.fx` declares these as `shared Texture2D/3D` **without** a register (`constants.fxh:271-302`, `constants_water.fxh:74-82`); the compiler assigns slots and the engine binds **by name** (`FUN_141ec2550` resolves `"cWaterInfoMap"`, … by string, `d_141ec2550.c:62-92`). Only `global_table` resources have fixed registers.

| shader name | declared at | type | format / size | source |
|---|---|---|---|---|
| `cWaterInfoMap` | `constants.fxh:291` | 2D | session RGBA8 at 2 m (per-island block placed) | island `rd3d.data` → session map |
| `cWaterFlowMap` | `constants_water.fxh:74` | 2D | same dims, flow dir/coast distance | island `rd3d.data` |
| `cUnderwaterHeightMap` | `constants_water.fxh:75` | 2D | `r` height, `g` chunk mask, `b` blurred mask | island data / shipped DDS |
| `cPropBlurredVisibilityTex` | `constants.fxh:278` | 2D | `.a` blurred visibility | prop grid, engine-generated (DATA §8) |
| `cPerlinNoiseTex` | `constants_water.fxh:79` | 2D | `.w` height, `.xy` gradient | `perlin_noise.dds`, A16B16G16R16F 64²·7 |
| `cSmallWaveDisplacementMapXZ` | `constants.fxh:294` | **3D** | **512×512×48, BC6H_SF16**, 1 mip | `data/graphics/effects/water/waves_small_xz.dds` |
| `cSmallWaveDisplacementMapY` | `constants.fxh:295` | **3D** | **512×512×48, BC6H_SF16**, 1 mip | `…/waves_small_y.dds` |
| `cLargeWaveDisplacementMap` | `constants.fxh:296` | 2D | **512×512 RGBA16F**, `.xyz` | FFT wrap-up, 3-slot ring |
| `cSmallWaveGradientMap` | `constants.fxh:297` | 2D | **512×512 RGBA16F**, `.rg` gradient, `.a` fold² | `csOceanGradients` |
| `cLargeWaveGradientMap` | `constants.fxh:298` | 2D | same | `csOceanGradients2` |
| `cWaterFoamMap` | `constants.fxh:299` | 2D | 4 foam patterns in 4 channels | **`foam01_0.dds`**, BC7 512²·10 |
| `cReflectionColorMap` | `constants_water.fxh:76` | 2D | backbuffer × scale, 3 mips, RGBA16F | RTT 5 `RT_REFLECTION_MAP_COLOR` |
| `cReflectionDepthMap` | `constants_water.fxh:77` | 2D depth | same size, D32FS8 | RTT 5 `RT_REFLECTION_MAP_DEPTH` |
| `cSkyRenderTarget` | `constants_scattering.fxh:35` | **cube** | **64×64×6×3 mips, RGBA16F** | `RTT_SKY_CUBEMAP`, `sky.fx` tech 0 |
| `cColorBufferCopy` | `constants.fxh:301` | 2D | opaque colour copy | pass IO `defaultColorCopy` |
| `cDepthBufferCopy` | `constants.fxh:302` | 2D depth | opaque depth copy | pass IO `defaultDepthCopy` |
| `cNoiseTex3D` | `constants.fxh:272` | 3D | `.r` | `noise_3d.dds`, R8 64³ |
| `cNoiseTex2` | `constants.fxh:312` | 2D | **`register(t7)`** | `noise01_0.dds`, BC7 128² |
| `cCloudBoxSparse` / `cCloudBoxDense` | `constants.fxh:287-288` | cube | cloud boxes | global |
| `cSkyBoxNight` | `constants.fxh:289` | cube | night sky | global |

**Water resource binder `FUN_141d1bc80` (2026-11-28).** For the water object `[0x1462bc658+0x30]` it
binds by name: `cWaterFlowMap` → `+0x18` (`0x141d1bccc`), `cUnderwaterHeightMap` → `+0x20`,
`cReflectionColorMap` → `+0x28`, `cReflectionDepthMap` → `+0x30`, `cPerlinNoiseTex` → `+0x38`,
`cWaveHeightsFFT` → `+0x40`, `cFFTLargeWavesStaging` next. The `WaterFlow` resource is **delivered**: the
engine binds it, the viewer parses the island grid (`IslandWater.cs` `Flow`) and binds `cWaterFlowMap`
(`Dx12Viewer.ShippedTerrainDraw.cs:257` → `WaterPass.FlowSrvSlot`), and the water shader samples it.

**`cUnderwaterHeightMap` builder effect (2026-11-28).** `FUN_141ded750` loads
`data/shaders/fx/underwater_builder.fx` (`0x1452026a0`) through `FUN_141e9b9b0` with the defines
`UNDERWATER_MIN_HEIGHT` (`0x145200270`), `UNDERWATER_CHUNK_SIZE` (`0x145200288`),
`NUM_UNDERWATER_NODE_CONSTANTS` (`0x1452002a0`) and `UNDERWATER_MAX_HEIGHT` (`0x145200320`);
`FUN_141dedaa0` is the builder run (950-line function; its technique/dispatch calls are not isolated yet).
The setup is reached through a `.data2` callback thunk `0x14f9b9890` → `FUN_141ded750`; `FUN_141dedaa0`'s
only non-string helpers are `FUN_141e10670` and `FUN_141ebca50` (a UTF-16 path matcher), so it is a
**string/vector setup**, not the effect dispatch. The setup callback is slot 0 of the water-renderer
vtable `0x145206690` (via thunk `0x141ec1e50` → `0x14f9b9890`); the same vtable's other code slots are 17
(water-map binder `FUN_141ec58c0`), 5 (debug lines `FUN_141ec1e80`), and stubs at 2/16, so there is **no
dispatch slot** in this vtable. The builder dispatch remains OPEN and is not a water-renderer virtual.
`RTT_UNDERWATER_BUILDER` is only a name-table entry (never registered). The builder's data source is the
island height/chunk mask, and the target is `cUnderwaterHeightMap` (bound at `+0x20`).

**Dispatch status (2026-11-28, NOT FOUND — bounded).** The effect is created and stored by `FUN_141ded750`;
`refs` to the effect path give **1** hit (the load), to `FUN_141ded750` **1** (the `.data2` thunk), and to
`FUN_141dedaa0` **1** (inside the load). The 950-line setup contains **no** `141cdd*` technique/dispatch call.
No other consumer of the created effect was traced, so the engine may not generate the map at all; the
viewer must build it. "Class 9 engine-generated" is therefore **not confirmed**.
| `cTerrainHeightTex` | `constants.fxh:318` | 2D | **`register(t11)`**, 2 texels/world unit | terrain bake |
| `cWaterRippleBumpMap` | `constants.fxh:323` | 3D | **`register(t16)`** | global |
| `cPhysicalWavesMap0/1` | `constants.fxh:292-293` | 2D | `RT_PHYSICAL_WAVES_0/1` | physical-wave compute |
| `cShadowMap` | `constants_shadow.fxh` (t0) | 2D depth | `RT_SHADOW_DEPTH` | shadow pass |

#### A6.3 Sampling order

Vertex `vsWaterFFT` (`water_ocean.fx:83-226`): `cMatrixOceanLocal` → `cMatrixOceanWorld` (`:85-86`), `cWaterInfoMap` (`:91`), `cWaterFlowMap` (`:92`), `cPropBlurredVisibilityTex` (`:109`), `cUnderwaterHeightMap` (`:117`), `cPerlinNoiseTex` ×3 (`:140-142`), the three wave maps through `GetFFTWaveDisplacement` (`:148`), `cTerrainHeightTex` (`:154`), `cPhysicalWavesMap1` (`:177`, PHYS only). `GetWaterInfos` is 5 taps (centre + four at ±25 world units, `:98-103`).

Pixel `psWaterFFT` (`:230-832`), first-touch order:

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

### A7. FFT spectrum chain (engine)

#### A7.1 Dispatch sizes

- `InitWaveHeightMap` (tech 7): `(**(code **)(*plVar3 + 200))(plVar3,0x20,0x20,1)` — 32×32 groups (`dump:3026`), `numthreads(16,16,1)` (`water_ocean.fx:1032`) → 512². Never dispatched in a captured frame.
- `UpdateWaveSpectrumCS` (tech 8): same, `dump:3053`.
- `OceanFFTWrapUp` (tech 11): `(plVar5,0x10,0x10,1)` — 16×16 (`dump:2906`), `numthreads(32,32,1)` (`:1196`) → 512².
- 6 radix-8 stages: `FUN_141d14860`, group counts `0x8000, 0x1000, 0x200, 0x40, 8, 1` (`renderer.c:172305-172360`), `numthreads(COHERENCY_GRANULARITY=128,1,1)` (`:1129`). Captured: **768×1×1 at 128 threads** per stage (exe guard 98,304 threads, A7.4).
- `OceanGradients` / `OceanGradients2` (tech 2/3): `(plVar2,0x20,0x20,1)` — 32×32 of 16×16 (`dump:3116`), technique `(param_2 ^ 1) + 2` (`dump:3089`) → 512².
- Captured frame (#2): `csUpdateWaveSpectrum`, 5 × `csRadix008A_1` + 1 × `csRadix008A_2`, wrap-up, both gradients, 5 `csGenerateMipsTex2D` per map (15) → maps 6 mips.

Large-wave displacement, both gradient maps and the wave-height chain are GPU compute at 512², recomputed every frame from `cWaveTime`. The small-wave 3D maps are shipped textures loaded by name (`FUN_141d16800`: `FUN_140051850(...,L"data/graphics/effects/water/waves_small_xz.dds")` at `d_141d16800.c:61`, stored at `param_1+0x170`; `waves_small_y.dds` at `:71` → `+0x178`), called once per frame from `FUN_141ec2550:61`.
There **is** a CPU FFT (`FUN_141d16f00`): writes into mapped staging memory (`*(longlong*)(param_2+2)` / `*(longlong*)(param_3+2)` = mapped base pointers; row pitch `*param_2`, slice pitch `param_2[1]`), `fVar12 = ((float)param_4 / 48.0) * 6.2831855` (`d_141d16f00.c:24` — **48 slices**), six `FUN_141d15260` radix-8 stages (`:29-34`), 4 B/texel RG16F for XZ + 2 B/texel R16F for Y (`:71`, `:111`). It feeds the five `OceanSimulator WaveHeightStagingTexture` (1×1, R16_FLOAT, `FUN_141d16800`) — a **readback path**, not the render.

#### A7.2 Buffers (two larger than 512²)

| # | target | type | size / stride | written by | read by |
|---:|---|---|---|---|---|
| T1 | H(0) height field | `RWStructuredBuffer<uint>` (2 × f16) | **≥ 264,705 elements = 1,058,820 B**; engine create 0x102810 B | `InitWaveHeightMap` p1 (`cDstData` u0) | `UpdateWaveSpectrumCS` p0 (`cSrcData` t0) |
| T2 | Ω (dispersion) | `RWStructuredBuffer<float>` | **≥ 264,188 elements = 1,056,752 B**; engine create 0x102810 B | `InitWaveHeightMap` p3 (`cDstOmega` u1) | `UpdateWaveSpectrumCS` p3 (`cSrcOmega` t1) |
| T3 | FFT scratch (`Fft512Temp`) | `RWStructuredBuffer<uint>` | **786,432 elements = 3,145,728 B** = 3 × 512²: H(t)@0, Dx@262144, Dy@524288; engine creates two, `OceanSim_Ht(SB)` and `OceanSim_Dxy(SB)`, 0x300000 B each | `UpdateWaveSpectrumCS` p1 writes all three blocks; radix ping-pong | radix p1; `OceanFFTWrapUp` p0 |
| T4 | large-wave displacement | `RWTexture2D<float4>` | **R16G16B16A16_FLOAT, 512×512, 1 mip**; 3-slot ring (548/546/547) | `OceanFFTWrapUp` p2 | `OceanGradients2` p1; `vsWaterFFT` |
| T5 | large-wave gradients | `RWTexture2D<float4>` | R16G16B16A16_FLOAT, 512×512, **6 mips in capture** (5 mip dispatches) | `OceanGradients2` p2 | `psWaterFFT` t4, detail `:299` |
| T6 | small-wave gradients | `RWTexture2D<float4>` | same; 6 mips | `OceanGradients` p2 | `psWaterFFT` t11 (t13 with physical waves), caustics at LOD 1 |
| T7 | `cWaveHeightsFFT` | `Texture2D` (`RenderTarget = R16F`) | **size UNKNOWN** | `OceanWaveHeightsBlur_1/2` (render) | no shipped surface (`DATA.md` §8) |

`csInitWaveHeightMap` writes with **row pitch `ACTUAL_DIM + 4 = 516`**, transposed (`water_ocean.fx:1050-1055`); `csUpdateWaveSpectrum` reads with the same pitch and reads the H(−k) mirror from the padding row/column (`:1086-1087`). Max `in_index` = 511·516 + 511 = **264,187**; max `in_mindex` at (0,0) = 512·516 + 512 = **264,704**. 512² is 2,561 elements (10,244 B) short; indices 262,144…264,704 are padding init never writes, so **clear before the first dispatch**. **Do not "normalise" the transpose** — the two passes agree only because init's dot-x is the spectrum's dot-y.

#### A7.3 Chain, resource by resource

```
cbHeightMapInit (6 floats, A4.2)
        │
        ├─ InitWaveHeightMap  → FFT_WAVE_HEIGHTS0/1   (Phillips H0 + omega, water_ocean.fx:1032-1078)
        ├─ UpdateWaveSpectrumCS → Fft512Temp(SB)      (H0 → H(t) → Dx,Dy at +262144, +524288; :1084-1125)
        ├─ FftCS1/FftCS2 ×6   → Fft512Temp(SB) ping-pong (radix-8, :1129-1192)
        ├─ OceanFFTWrapUp     → FFT_LargeWaveDisplacement%d = float4(dx,dy,dz,1) (:1196-1212)
        ├─ OceanGradients     → FFT_GradientsTex0 = float4(gradient, 0, fold²)   (:852-892)
        └─ OceanGradients2    → FFT_GradientsTex1 (same, for the 2D map, :896-932)
```

#### A7.4 Radix record `{cOStride, cIStride, cPStride, cPhaseBase, cThreadCount}`

`FUN_141d14ae0` builds one **0x14-byte** record per stage at `0x141d14c25..0x141d14cd5` (stride proven by the phase stores `+0x14, +0x28, +0x3c, +0x50, +0x64, +0x78`). Immediates in store order:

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

`EAX` = `size << 18 >> 3` (`0x141d14c1a`: `MOV EAX,[RBX]; SHL EAX,0x12; SHR EAX,0x3`), `size = 3` written by the caller at `0x141d158e7` → **98,304**; stored at `[RBX+0x4]` and once per record.

| stage | technique | A = `cOStride` | B = `cIStride` | C = `cPStride` | `cPhaseBase` | `cThreadCount` |
|---|---|---|---|---|---|---|
| 1 | `csRadix008A_1` | 0x8000 | 0x8000 | 0x200 | 0xb7c90fdb | 98,304 |
| 2 | `csRadix008A_1` | 0x8000 | 0x1000 | 0x200 | 0xb9490fdb | 98,304 |
| 3 | `csRadix008A_1` | 0x8000 | 0x0200 | 0x200 | 0xbac90fdb | 98,304 |
| 4 | `csRadix008A_1` | 0x0040 | 0x0040 | 0x001 | 0xbc490fdb | 98,304 |
| 5 | `csRadix008A_1` | 0x0040 | 0x0008 | 0x001 | 0xbdc90fdb | 98,304 |
| 6 | `csRadix008A_1` | 0x0040 | 0x0001 | 0x001 | 0xbf490fdb | 98,304 |

- Phase decode: `0xb7c90fdb = −π/4/32768`, `0xb9490fdb = −π/4/4096`, `0xbac90fdb = −π/4/512`, `0xbc490fdb = −π/4/64`, `0xbdc90fdb = −π/4/8`, `0xbf490fdb = −π/4` (`−π/4 / cIStride`).
- A→`cOStride`, B→`cIStride`, C→`cPStride` forced by the shader: `imod = tid & (cIStride−1)` (`:1140`) fetch stride, `omod = tid & (cOStride−1)` (`:1148`) store stride, `p = tid & (cIStride−cPStride)` (`:1146`) twiddle index.
- Composition: `tests/IslandEditor.Tests/WaterFftRadixTests.TheSixStagesComposedAreADFT` maps a single input plane wave to **one** output bin of height 262,144 = N, no other bin above 5 %; every other A/B/C assignment leaves 34 to 20,479 bins above 5 %; using `csRadix008A_2` (no twiddle) for stages 4-6 leaves 10.
- `cThreadCount` 98,304 not 32,768: computed from the buffer's block count; every stage's address arithmetic repeats per plane — stage 1's `iaddr` covers 0…262,143 for threads 0…32,767, 262,144…524,287 for 32,768…65,535, 524,288…786,431 for the rest. **Each of H(t), Dx, Dy is transformed independently**; `OceanFFTWrapUp` reads the *transformed* Dx/Dy (a spatial field). An **even** number of stages is required (`8⁶` is even). The engine's radix `Dispatch` call site is not located; 768 groups (98,304/128) derived from record + shader guard.
- Table lists stage 6 as `csRadix008A_1`; the capture shows 5 × `_1` + 1 × `_2` (#2). FA: `_2` applies no `TWIDDLE_8` (`water_ocean.fx:1165-1192`) and equals `_1` only where `cIStride − cPStride == 0`, i.e. stage 6 alone.

#### A7.5 Bindings per technique (registers from RDEF)

| technique | p0 | p1 | p2 | p3 |
|---|---|---|---|---|
| `InitWaveHeightMap` | table: CBV b0×8, SRV t0×28, UAV u0×1 (space **1**, global table; only `cbPerFrame` b0 read, for `cWindDirection`) | **root UAV** u0 = `cDstData` | table CBV b0 = `cbHeightMapInit` | table **UAV b1** u1 = `cDstOmega` |
| `UpdateWaveSpectrumCS` | **root SRV** t0 = `cSrcData` | **root UAV** u0 = `cDstData` | table CBV b0 = `cbOceanFFT` | table SRV t1 = `cSrcOmega` |
| `FftCS1` / `FftCS2` | root CBV b0 = `cbFFTPerCall` | root SRV t0 = `cSrcData` | root UAV u0 = `cDstData` | — |
| `OceanFFTWrapUp` | root SRV t0 = `cSrcData` | table CBV b0 = `cbOceanFFT` | table UAV u0 = `cDstDataTex` | — |
| `OceanGradients` | table CBV b0 | table SRV t0×**2** = the two 3D volumes | table UAV u0 | — |
| `OceanGradients2` | table CBV b0 | table SRV t0 = `cLargeWaveDisplacementMap` | table UAV u0 | — |

Resources marked `root_descriptor12` (→ `root_descriptor` under `DIRECTX12`, `defines.fxh:102-107`) become root descriptors; plain `shared` resources become table entries. `cbOceanFFT` has **no** `register()` (`constants_water.fxh:28`), so its register is **per technique**: b0 in every compute technique, b2 in both graphics stages. A binding table keyed by name alone is wrong.

#### A7.6 Barriers

States declared per binding (`ConstantsUAV` items `ResourceStates = 0x08` `UNORDERED_ACCESS`, non-pixel SRVs `0x40`, pixel SRVs `0x80`, both `0xC0`). Use **transition barriers** (a `UAVBarrier` alone does not change state):

| after | resource | from → to | why |
|---|---|---|---|
| Init | T1 | UAV → NON_PIXEL_SHADER_RESOURCE | `cSrcData` in Update |
| Init | T2 | UAV → NON_PIXEL_SHADER_RESOURCE | `cSrcOmega` |
| Update | T3 (dst) | UAV → NON_PIXEL_SHADER_RESOURCE | stage 1's source |
| each radix stage | old dst → new src | UAV → NON_PIXEL_SHADER_RESOURCE | stage *n+1* reads what *n* wrote |
| each radix stage | new dst | NON_PIXEL_SHADER_RESOURCE → UAV | *n−1*'s source is now written |
| stage 6 | T3 (block 0 + Dx/Dy) | UAV → NON_PIXEL_SHADER_RESOURCE | wrap-up |
| wrap-up | T4 | UAV → NON_PIXEL_SHADER_RESOURCE | `OceanGradients2` and `vsWaterFFT` |
| gradients | T5, T6 | UAV → PIXEL_SHADER_RESOURCE | `psWaterFFT` |

T4 needs no pixel transition: the shipped pixel shader never declares `cLargeWaveDisplacementMap` (all 6 `psWaterFFT` variants) — only `vsWaterFFT` reads it, at `0x40`. If a viewer pixel shader samples it, that is a viewer binding needing `PIXEL_SHADER_RESOURCE`. No `UAVBarrier` beyond these.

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

### A8. FFT output, gradients, mips, normal scale

#### A8.1 Answers

#### A8.0 Mip-generator register order — the flat ocean squares (fixed 2026-11-24)

| evidence | value |
|---|---|
| shipped shader | `csGenerateMipsTex2D` in `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_c3fe42e9fe94a7f48be68a110d63612d_f574484e17a1a560e2fdc14c4089ec1d.fxo` (36,296 B), RDEF (SM 5.1): `cMipGenTextureDst` **u0**, `cMipGenTextureSrc` **u1**, `cbMipGenerator` b0 |
| viewer defect | `ShippedOceanFftChain.cs` bound the table as [level L, level L+1], i.e. source in u0: each frame's first step wrote a 256x256 block of stale level-1 data into level 0 of both gradient maps (`cLargeWaveGradientMap` t49, `cSmallWaveGradientMap` t50) |
| symptom | flat, glint-free squares on the open sea, repeating with the gradient texture's tiling; survived every water switch (surf, shadow, reflection, caustics, decals, patch mesh); a debug view of the raw gradient maps showed both flat in the same tiles. The diagnostic readback looked clean because it copies level 0 **before** the mip steps |
| fix | descriptors written from the last level down; step L binds `levels[L+1]` = [L+1 (dst), L (src)] |
| verified | A/B `moderate_s_05 --target 64,-1,-30 --distance 60 --warmup 300 --scene-time 100`: squares present / gone; `--debug-device` 0 validation errors; build 0 warnings; 534/534 tests |


1. **`1e-8` is applied once, on the CPU**, to `<WaveAmplitude>` (`0x141d1834b`; C1). Only other scale in the chain: `cChoppyScale` on `.xz`.
2. **5e-9 (a 0.5 amplitude) is correct.** Height field **±150 FFT units** (rms ≈ 40), gradient map **±18 (rms ≈ 2.5)**, measured twice independently (bytecode in our port, numeric reproduction; A8.7).
3. **One texel of `cOceanGradients*` = 2-texel central difference of height, in FFT units** — not a normal, not a unit slope, **not × `cDisplacementScale`** (`water_ocean.fx:880`, `:920`). `psWaterFFT` divides by `cTexelLengthX2` (`:282`) = the same 2 texels in FFT units (`= 2·patch/512 = 16`, `0x141dab2c1`-`0x141dab2d1`). Normal is **scale-free and dimensionally closed**; no factor missing at `:282`.
4. **World-unit scale applied only on the displacement path**: `cDisplacementScale` (= desc `+0x4`, `0x141dab33a`) in `functions_water.fxh:81`, `:99`, `water_ocean.fx:145`, `:967`, vertex `:160`. Measured: geometry moves ±0.6 unit while the shading normal carries the full 9° slope — sea *deliberately* almost flat geometrically, detailed in shading.
5. **Inside 320 world units the slope comes from the gradient maps; beyond, FFT contributes exactly zero by design.** `blendFactor = AbsPow(saturate((320 − dist2D)/285), 4)` (`:135-136`), `grad = lerp(perlin, grad, blendFactor)` (`:268`). At distance: **perlin gradient** (`:260-268`, ≈3.2° rms); nearer: the mip-filtered gradient map.
6. **Measured: FFT works near, dies at the horizon.** A/B `ISLAND_NO_WATER_FFT=1`: near water up to **116/255** on 18.8 % of pixels; water band at frame top **max 1/255**. Not a missing amplitude factor: (a) `:268` hands over to perlin at 320, (b) mip-selected sample of a zero-mean gradient field is 0.
7. **Actionable shipped-state difference: the sampler.** Engine reads the *large-wave* gradient with `cAnisoWrapSampler` (`:249`; `DEFINESAMPLER(…ANISOTROPIC…, s8)` `constants.fxh:358`, `MaxAnisotropy = MAX_ANISOTROPY = 8` `defines.fxh:241`, `:38`); viewer used isotropic `waterWrap` (`MaxAnisotropy = 1`, `WaterPass.cs:549`). Grazing-view isotropic LOD follows the view axis and destroys across-view detail (the large-wavelength slope). Change in A8.9. **Will not restore a slope at 1 km** — shipped shader has none there (item 5); the horizon needs the reflection/sky path (A14.3; `WATER-CROSS-REFERENCE.md` H7).

#### A8.2 The spectrum as shipped (`functions_water.fxh:330-350`, `water_ocean.fx:1032-1078`)

| term | shipped line | value / form |
|---|---|---|
| amplitude `a` | `functions_water.fxh:340` via `cWaveAmplitude` | `<WaveAmplitude> × 1e-8` (0.5 → **5e-9**; code default 0.35 → 3.5e-9) |
| gravity | `constants_water.fxh:11` | `GRAV_ACCEL 981.0` — comment says **cm/s²** |
| wind speed `v` | `:340` via `cWaveWindSpeed` | `<WaveSize>` = **850** caribic (code default 900) |
| `l = v²/g` | `:333` | 736.5 (length unit of `1/K`) |
| `w = l/minWaveSize` | `:336` | 736.5/1000 = 0.7365 |
| directional damping | `:344` | `cWaveWindDamping` = **0.3**, applied when `K·W < 0` |
| wave vector | `water_ocean.fx:1050-1051` | `K = (i − 256)·2π/4096`, i ∈ [0,512) → \|K\| ≤ 0.3927, **512² modes** |
| `φ = sqrt(Phillips)` | `:1053` | `phil = sqrt(phillips)` |
| gaussian | `functions_water.fxh:307-326` | TEA hash (`functions.fxh:645`), `% cWaveSeed`, seed **130** |
| `H(0)` | `:1058-1059` | `phil · Gauss(...) · HALF_SQRT_2` (0.7071068) |
| dispersion | `:1077` | `ω = sqrt(GRAV · \|K\|)` |
| time | `:1095` | `sincos(ω · cWaveTime / **0.13**)` |
| `H(t)` | `:1098-1099` | `h0(k)e^{iωt} + h0(−k)e^{−iωt}` |
| `Dx, Dy` | `:1116-1117` | `(ht.y·kx, −ht.x·kx)` and `(ht.y·ky, −ht.x·ky)`, `k` normalised |
| wrap-up | `:1206-1211` | `dx = Dx.x·sign·cChoppyScale`, `dy = Ht.x·sign`, `dz = Dy.x·sign·cChoppyScale`, `w = 1` |

Classic Tessendorf/NVIDIA `CSFFT512x512` with a JONSWAP-free Phillips spectrum. **No JONSWAP term** in the water shaders (`grep -i jonswap` over `fx/water_ocean.fx`, `fx/water_physical_waves.fx`, `fx/water_inland_water.fx`, `include/functions_water.fxh`, `include/constants_water.fxh` → 0 hits). Shaping factors: the squared `K·W` directional term and the `exp(−K²w²)` short-wave damping. **Inverse transform unnormalised**: none of `csRadix008A_1`, `csRadix008A_2`, `csOceanFFTWrapUp` divides by N — why measured magnitudes are 100× the "physics" ones.

#### A8.3 Scale audit (every multiply in the five compute functions)

| line | expression | is it a scale? |
|---|---|---|
| `:1050-1051` | `K = (i − dim/2)·(2π/patch)` | geometry of the spectrum |
| `:1058-1059` | `phil · Gauss · HALF_SQRT_2` | normalises the two real gaussians; not a height scale |
| `:1077` | `GRAV · \|K\|` | dispersion |
| `:1095` | `ω·t/0.13` | phase clock |
| `:1114-1117` | `kx·rsqr_k` etc. | unit-vector normalisation |
| `:1206-1208` | `· sign · cChoppyScale` | horizontal only (`.xz`); `dy` not scaled |
| `csOceanGradients(2)` `:880-891`, `:920-931` | `* cGridLen * 0.45` on `Dx/Dy` only | Jacobian fold metric; **not** on `gradient` |

**One spectrum scale (`1e-8`), one horizontal choppiness scale (`cChoppyScale`), one artist fold constant (`0.45`) — nothing else.**

#### A8.4 What each map holds

- `cLargeWaveDisplacementMap` (`:1196-1212`) = `float4(dx, dy, dz, 1)` = (choppy x, **height**, choppy z), all in the **same FFT unit as `cWaveAmplitude`**. Checkerboard `sign_correction` = the FFT's `cos(π(m1+m2))` phase, not a sign convention to "fix".
- `cSmallWaveGradientMap` / `cLargeWaveGradientMap` (`:852-932`):

```hlsl
// water_ocean.fx:879-880 (comment is the engine's own)
// Do not store the actual normal value. Using gradient instead, which preserves two differential values
float2 gradient = {-(displaceRight.y - displaceLeft.y), -(displaceFront.y - displaceBack.y)};
cDstDataTex[dtID.xy] = float4(gradient, 0, fold * fold);
```

One texel = central difference of height over two texels, in FFT units; no `cDisplacementScale`, no division by sample distance. `.a` = `max(1−J,0)²` (Jacobian fold; consumers: sub-surface scatter `:561`, foam crests `water_physical_waves.fx:155-156`).
- Mip count: engine targets **6 mips** in the 2026-11-14 capture (5 mip dispatches per map); target creation in `0x141d1a1b0` not disassembled → a measurement, not a read descriptor. [NS 2026-11-13 "not recovered" is **superseded** by the capture count.]

#### A8.5 The consumer and the unit identity (`psWaterFFT`, `:248-282`)

```hlsl
248 float4 gradientSmall = SAMPLETEXTURE2D_UPSCALED(cSmallWaveGradientMap, cLinearWrapSampler, input.TexCoord.xy);
249 float4 gradientLarge = SAMPLETEXTURE2D_UPSCALED(cLargeWaveGradientMap, cAnisoWrapSampler,  input.TexCoord.xy);
251 float4 gradient = lerp(gradientSmall, gradientLarge, waterDepth);
268 grad = lerp(perlin, grad, blendFactor);
269 grad *= (0.5 + AbsPow(waterInfos.r, 0.1) * 0.5);
282 float3 normal = normalize(float3(grad.x, cTexelLengthX2 * (1.0 + roughnessNoise), grad.y));
```

MATCHES `Shaders/Water.hlsl:231-247`, `:440` (NS, 2026-11-13). `SAMPLETEXTURE2D_UPSCALED` = `SampleBias(…, cUpscaleMipBias)` (`defines.fxh:208`); `cUpscaleMipBias` is 0 for the main scene, so `Sample` is the same.

`cTexelLengthX2` at `0x141dab2c1..0x141dab2d1`:

```
141dab2c1  MOVSS XMM0, [RDX]              ; desc+0x00 = cOceanPatchLength (4096)
141dab2c5  MULSS XMM0, [0x14550d46c]      ; x 0.001953125 = 1/512  (FFT_MAP_SIZE is 512)
141dab2cd  ADDSS XMM0, XMM0               ; x 2  -> two texels
141dab2d1  MOVSS [RDI+0xac], XMM0         ; -> 16
```

Gradient = difference between texels at ±1 texel (`:860-863`). Numerator and denominator are the same quantity in the same unit; `normal` is unit by construction, independent of `cDisplacementScale`, the metre question and the amplitude. **Nothing belongs between `grad` and `cTexelLengthX2`.**

#### A8.6 Where the world scale is applied

| site | expression | effect |
|---|---|---|
| `functions_water.fxh:81` | `return displacement * cDisplacementScale;` | `GetFFTWaveDisplacement` |
| `functions_water.fxh:99` | `return displacement * cDisplacementScale;` | `GetFFTWaveHeight` |
| `water_ocean.fx:145` | `perlin *= cDisplacementScale * wavesBlockedByBuildings;` | far-field height |
| `water_ocean.fx:160` | `posLocal.xyz += displacement.xyz * shallowFac * shallowFac;` | the vertex move |
| `water_ocean.fx:967` | `displacement *= cDisplacementScale * cUVScale;` | FFT unit → **uv** for the height blur |
| `water_ocean.fx:129` | `uvCoords = posLocal.xz * cUVScale + cUVOffset;` | world → map uv |

`cDisplacementScale` is not a literal in the fill function: copied from the ocean descriptor (`0x141dab33a MOV dword ptr [RDI+0xe0],ECX`, `ECX = [desc+0x4]`); `cUVScale` derived from it (`0x141dab2e0`/`0x141dab2e5`/`0x141dab2fc` → `1/(patch · dispScale)`, stored `0x141dab309`). Geometry displaced by `h/256`; shading normal uses `h` against a 2-texel baseline in the same FFT unit. Sea's *shape* ~flat by design, its *look* is the gradient; a viewer with gradient maps but no displacement can still look exactly like the game.

#### A8.7 Measurements

Literals (`const`, first-hand):

| address | value | used at |
|---|---|---|
| `0x14550d410` | `9.99999993922529e-09` | `0x141d1834b` (amplitude ×1e-8) |
| `0x14550d46c` | `0.001953125` = 1/512 | `0x141dab2c5` (texel length) |
| `0x14550ded0` | `512.0` | `0x141dab301` (`cGridLen = 512/patch`) |
| `0x14550d868` | `1.0` | `0x141daaf95` (the 1 in `1/(patch·dispScale)`) |
| `0x14550d520` | `0.04` | `0x141daaff8` (caustics offset clock) |
| `0x14550da78` | `2.2` | `0x141dab0ba` (`pow(colour, 2.2)`) |

Shipped bytecode in our port (`ISLAND_WATER_FFT_READBACK=1`; the game's own fxo `…4a957e53….fxo`, 8 compute pipelines):

```
readback final 3-plane scratch H(t)   min -157.75  max 157.125        (post-FFT height, 512^2)
readback cLargeWaveDisplacementMap    min (-165.875,-157.75,-66.06,1) max (144,140.25,74.69,1)
readback cLargeWaveGradientMap  L0    min (-15.03,-11.31,0,0)         max (17.91,9.81,0,1.584)
readback cSmallWaveGradientMap  L0    min (-15.45,-10.29,0,0)         max (16.05,12.27,0,1.485)
```

Independent numeric reproduction (`%TEMP%\opencode\fft_scale.py`, numpy: `csInitWaveHeightMap` + `csUpdateWaveSpectrum` + unnormalised 2-D inverse DFT + `csOceanGradients2` central difference + `:282`):

| amp | wind | t | rms h | max\|h\| | mean\|grad\| | p99\|grad\| | tilt std | tilt p99 |
|---|---|---|---|---|---|---|---|---|
| 5e-9 | 850 | 0 | 39.2 | 116.6 | 2.23 | 7.10 | 5.34° | 23.9° |
| 5e-9 | 850 | 10 | 42.5 | 129.6 | 2.43 | 6.91 | 4.93° | 23.4° |
| 5e-9 | 850 | 37.5 | 40.9 | 103.4 | 2.51 | 6.39 | 4.71° | 21.8° |
| 3.5e-9 | 850 | 0 | 32.8 | 97.5 | 1.86 | 5.94 | 4.53° | 20.4° |

`3.5e-9` = exe *code default* `<WaveAmplitude> 0.35` (no document), 0.7× the document value (linear in `a`). Reproduction vs readback: max|h| 103-130 vs 157, mean|grad| 2.2-2.5 vs L0 extremes ±18 (a max, not a mean). Same order, two paths → **FFT output magnitude established, and it is plenty.**

Far-field texture `data/graphics/effects/noise/perlin_noise.dds` (extracted `RdaConsole read`, measured `%TEMP%\opencode\perlin_stat.py`; D3DFMT 113 = A16B16G16R16F, 64×64, mip 0):

```
.R  rms 0.15875   .G rms 0.15749   .B 0   .A (height) rms 0.38692
|.xy| of one texel : rms 0.2236  p99 0.4649  max 0.6216
three octaves x cPerlinGradient (2.0,2.2,2.6) -> |grad| ~ 0.88 -> atan(0.88/16) = 3.16 deg
```

Far-field slope (`:268` output) ≈ 3.2° rms vs FFT ≈ 8.9° (`atan(2.5/16)`): horizon meant ~3× smoother than near field, not flat.

A/B `ISLAND_NO_WATER_FFT=1`, same camera and scene time:

| frame | sea diff |
|---|---|
| `--pitch 14 --distance 70` (near) | max **116/255**, mean 1.89, 18.8 % of pixels > 2/255 |
| same frame, water band at the top (y 60..120) | max **1/255**, mean 0.008 |
| `--pitch 4 --distance 700` (far) | max 19/255, mean 0.60, 6.9 % of sea pixels > 1/255 |

Chain not inert, amplitude not 300× too small: near the camera the FFT changes the image by up to 45 %; at the horizon nothing measurable.

#### A8.8 Which surface terms use the FFT; what survives 300+ units

| term | shipped line | FFT input | at 300+ units |
|---|---|---|---|
| vertex displacement | `:148`, `:151`, `:160` | `cLargeWaveDisplacementMap` + the two small volumes, `× cDisplacementScale` | **lerped to the perlin height** (`:151`, `blendFactor^4`); FFT term 0 at 320 |
| wave height fed to terrain sampling | `:154` | same map (`.y`) | same |
| **shading normal** | `:248-251`, `:282` | both gradient maps, auto-mip | **replaced by the perlin gradient** (`:268`); 0 at 320 |
| detail normal | `:298-308` | both gradient maps at `uv*6`, explicit `ddx/ddy` | already 0 beyond 96 units (`:286-287`) |
| foam / crests | `:561` (`gradient.a`), `water_physical_waves.fx:155-156` | Jacobian fold `.a`, **fixed mip 1** | survives: pinned LOD |
| caustics | `functions_water.fxh:145` | small gradient map, **fixed mip 1** | survives as a *seabed* term (fades with depth/distance) |
| perlin far field | `:139-143`, `:260-268` | *not* the FFT | carries the slope from 320 units outward |

Two compounding mechanisms reduce FFT slope with distance:
1. **Designed hand-over** (`:135-136`, `:268`): at 200 units `blendFactor = (0.42)^4 = 0.031`, at 320 exactly 0.
2. **Mip collapse**: zero-mean gradient field (measured L0 ±15, mean ≈ 0) halves its rms per mip level; auto-mip on a grazing horizon reaches the top level, where the sample is the mean. `:247`'s comment *"use auto-mip level, this increases performance and also prevents aliasing of distant waves"* accepts this.

Engine's answer to (2): anisotropic sampler on the *large-wave* map (dominates the open sea: `waterDepth = 1` → `lerp` picks `gradientLarge` at `:251`). Anisotropic filtering keeps across-view detail (the crests) and drops redundant along-view samples.

#### A8.9 `Shaders/Water.hlsl` vs shipped normal path, and the sampler change

(NS, 2026-11-13 viewer state.)

| shipped | ours |
|---|---|
| `:248 SAMPLETEXTURE2D_UPSCALED(cSmallWaveGradientMap, cLinearWrapSampler, input.TexCoord.xy)` | `Water.hlsl:231 smallWaveGradient.Sample(waterWrap, uvCoords)` |
| `:249 SAMPLETEXTURE2D_UPSCALED(cLargeWaveGradientMap, **cAnisoWrapSampler**, input.TexCoord.xy)` | `Water.hlsl:232 largeWaveGradient.Sample(**waterWrap**, uvCoords)` |
| `:251 lerp(gradientSmall, gradientLarge, waterDepth)` | `:233` same |
| `:267-268 grad = lerp(perlin, grad, blendFactor)` | `:234-246` (same, guarded by the perlin-bound flag) |
| `:269 grad *= 0.5 + AbsPow(waterInfos.r,0.1)*0.5` | `:247` same |
| `:282 normalize(float3(grad.x, cTexelLengthX2*(1+roughnessNoise), grad.y))` | `:440` (same, `waterWave2.x` = `OceanFftConstants.TexelLengthX2`) |
| `:298-299 …_UPSCALED_GRAD(cSmallWaveGradientMap, cLinearWrapSampler, …)` / `(cLargeWaveGradientMap, cAnisoWrapSampler, …)` | `:452-453` both `waterWrap` |
| `:129 uvCoords = posLocal.xz * cUVScale + cUVOffset` | `:199-202 WaveCoords(surface.xz)` = `world * 1/16 + 1/1024` |
| `:81` / `functions_water.fxh:76` `cLargeWaveDisplacementMap … cLinearWrapSampler, LOD 0` | `:213` `largeWaveDisplacement.SampleLevel(waterWrap, uv, 0)` — already correct |

`WaterPass.cs:549` declares `s0` as `Filter.MinMagMipLinear … anisotropy 1`; **no anisotropic sampler in the water root signature** (only s0, s1, s3, s4), so the port cannot express `:249`.

The change:
- **(a)** `src/IslandEditor.Viewer/Passes/WaterPass.cs`, after line 556 (after the existing static samplers), add the shipped sampler (`constants.fxh:358`, `defines.fxh:241`, `MaxAnisotropy = MAX_ANISOTROPY = 8`, `defines.fxh:38`):

```csharp
// s5: cAnisoWrapSampler (constants.fxh:358 ANISOTROPIC/WRAP, MaxAnisotropy = MAX_ANISOTROPY
// = 8, defines.fxh:38/:241). The engine reads cLargeWaveGradientMap with it (water_ocean.fx:249);
// without it the LOD of a grazing view follows the view axis and the wave crests vanish.
new StaticSamplerDescription(5, Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap,
    TextureAddressMode.Wrap, 0f, 8, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f,
    float.MaxValue, ShaderVisibility.Pixel, 0),
```

- **(b)** `src/IslandEditor.Rendering/Shaders/Water.hlsl`, after line 145: `SamplerState waterAniso : register(s5);  // cAnisoWrapSampler (constants.fxh:358)`
- **(c)** `Water.hlsl:232`: `largeWaveGradient.Sample(waterWrap, uvCoords);   // :249` → `largeWaveGradient.Sample(waterAniso, uvCoords);  // :249 cAnisoWrapSampler`
- **(d)** same at `:453` (`largeWaveGradient.SampleGrad(waterAniso, …)`, shipped `:299`).

One static sampler, one declaration, two sample calls; nothing else in the normal path deviates. Expected gain in the 35-320 unit band; beyond 320 the answer is perlin (`:268`, ported) and the reflection/sky path (`WATER-CROSS-REFERENCE.md` H7, not implemented) — not a factor on the FFT.

#### A8.10 Two deviations found, not turned into fixes

- (i) `Water.hlsl:199-202` uses **world** XZ for the wave uv; engine `posLocal` is patch-local, scaled by `cMtxOceanLocal` (capture note: scale 0.5, i.e. `uv = (world − patchOrigin)/32` — from the log's `RO-WATER-FFT` text, not re-derived). Factor 2 on wave *frequency* = one mip level, not a slope factor; also moves `cPerlinMovement`'s phase; printed as `RO-WATER-FFT water.fft.cUVBase`. (See A9.5 for FA's equivalence view and A10.4 for PG's patch port, which keeps world xz at `cUVBase = 0`.)
- (ii) `ShippedOceanFftChain.cs:60 GradientMipLevels = 10` is a **viewer choice** ("512 → 1"), not shipped; `:247` proves only auto-mip sampling. Capture shows **6 mips** (#2), so 10 maximises the mip-collapse mechanism; do not change it on this evidence, do not cite it as shipped. [FA view, see A9.6: "not a gap: more levels than the engine, so the sampler's LOD at distance is exact instead of clamped." Both kept; the two readings disagree on whether 10 vs 6 matters.]

#### A8.11 Reproduction (NS)

```powershell
$g = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$gh = "tools\annore\ghidra.ps1"; $p = "--project ghproj_fft"   # clone ghproj_anim ghproj_fft first

# the one spectrum scale
powershell -File $gh $p verify 0x141d18260          # 141d1834b MULSS XMM0,[0x14550d410]
powershell -File $gh $p const 0x14550d410 0x14550d46c 0x14550ded0 0x14550d868
# cbOceanFFT / cbHeightMapInit fill (texel length, uv scale, grid length, displacement scale)
powershell -File $gh $p verify 0x141daaf70
powershell -File $gh $p decomp 0x141c65b50 --create  # OceanSim_SetDescFFT

# the shipped bytecode's own numbers, from our port
$env:ISLAND_WATER_FFT_READBACK="1"
dotnet src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll $g scenario02_s_01 `
    --size 160x90 --no-event-log --screenshot $env:TEMP\fft-probe.png
#   (grep the output for "fft readback cLargeWaveGradientMap L0")

# the A/B that shows where the FFT stops mattering
$env:ISLAND_NO_WATER_FFT="1"; dotnet … --pitch 14 --distance 70 --yaw 40 --scene-time 12 --screenshot $env:TEMP\ocean-near-nofft.png
$env:ISLAND_NO_WATER_FFT="";  dotnet … --pitch 14 --distance 70 --yaw 40 --scene-time 12 --screenshot $env:TEMP\ocean-near.png
python %TEMP%\opencode\fft_ab.py          # per-band max/mean difference

# the spectrum arithmetic and the perlin texture statistics
python %TEMP%\opencode\fft_scale.py
tools\projects\R\\bin\Debug\net10.0\RdaConsole.exe read $g "data/graphics/effects/noise/perlin_noise.dds" $env:TEMP\perlin_noise.dds
python %TEMP%\opencode\perlin_stat.py
```

Shipped files cited: `reference/shaders/1800/data/shaders/fx/water_ocean.fx`, `…/include/{functions_water,constants_water,defines,constants,functions}.fxh`, `…/fx/water_physical_waves.fx`.

---

### A9. FFT chain in the viewer (`ShippedOceanFftChain`) — audit

#### A9.1 What the chain dispatches per frame

`ShippedOceanFftChain.Record` (`ShippedOceanFftChain.cs:825-901`) is the only place recording dispatches; returns early when the wave clock equals the value already in the targets (`:827-830`) — a pure function of `cWaveTime` + island constants.
Frame position: inside the water block, after the opaque pass (`Dx12Viewer.Frame.cs:540`), after the sky pass (`:545-558`), after `CopySceneColourForWater()` (`:570`), after depth → `NON_PIXEL_SHADER_RESOURCE` (`:574`); **before** physical waves (`:591`) and **before** the ocean draw (`:611`). Products left in `PIXEL_SHADER_RESOURCE` (`ShippedOceanFftChain.cs:897-899`). Clock: `SceneSeconds * 0.1` (`Frame.cs:580`, `OceanFftConstants.WaveTimeScale`).

| # | technique | entry point | threads/group | dispatch | threads × groups | target(s) |
|---:|---|---|---|---|---|---|
| 1 | `InitWaveHeightMap` (`:1361`) | `csInitWaveHeightMap` | 16,16,1 | 32x32,1 | 512x512 | `cDstData` u0 = H(0), `RWStructuredBuffer<uint>` 264,705 el (stride 4); `cDstOmega` u1, 264,188 f32 |
| 2 | `UpdateWaveSpectrumCS` (`:1369`) | `csUpdateWaveSpectrum` | 16,16,1 | 32x32,1 | 512x512 | `cDstData` u0 = `scratchA`, 786,432 el: H(t) at 0, Dx +262,144, Dy +524,288 |
| 3-8 | `FftCS1` (`:1377`) x6 | `csRadix008A_1` | 128,1,1 | 768x1,1 | 98,304 | ping-pong `scratchA -> B -> A -> B -> A -> B -> A` |
| 9 | `OceanFFTWrapUp` (`:1393`) | `csOceanFFTWrapUp` | 32,32,1 | 16x16,1 | 512x512 | `cLargeWaveDisplacementMap`, 512x512 `R16G16B16A16_FLOAT`, 1 mip |
| 10 | `OceanGradients2` (`:1311`) | `csOceanGradients2` | 16,16,1 | 32x32,1 | 512x512 | `cLargeWaveGradientMap` level 0 (512x512, 10 levels) |
| 11 | `OceanGradients` (`:1303`) | `csOceanGradients` | 16,16,1 | 32x32,1 | 512x512 | `cSmallWaveGradientMap` level 0 (512x512, 10 levels) |
| 12-20 | `GenerateMipsTex2D` (`generate_mips.fx:30`) x9 | `csGenerateMipsTex2D` | 8,8,1 | 32,16,8,4,2,1,1,1,1 | 256..1 texels | level L → L+1 of `cLargeWaveGradientMap` |
| 21-29 | `GenerateMipsTex2D` x9 | `csGenerateMipsTex2D` | 8,8,1 | as above | | level L → L+1 of `cSmallWaveGradientMap` |

- Constants from code: `FftMapSize` 512, `GroupEdge` 16, `MapGroups` 32, `WrapUpGroups` 16, `RadixThreads` 98,304 / `RadixGroupSize` 128 = 768 (`:87-96`), `GradientMipLevels` 10 (`:60`), `MipGroupEdge` 8 (`:99`). Dispatches per recorded frame **28** (first recorded frame **29**, init only once) = 1 + 1 + 6 + 1 + 2 + 18.
- H(0) cleared to zero once before dispatch 1 (`:836-853`, sizes `:46`, `:49`; WATER-FFT-RESOURCES §3.1). Radix stages carry the exe's record per stage, one 256-byte CBV each (`:172-183`, `:788-796`). Wrap-up reads `scratchA` (`:549-551`), where six even stages leave the result (`:559-573`). Products bound at srv slots 170/171/172 (`Dx12Viewer.OceanFft.cs:148-150` → `WaterPass.cs:49,52,55` → `Water.hlsl:112,116,117` = t48/t49/t50).

#### A9.2 Shipped technique list vs viewer

| shipped technique | `:line` | kind | status in the viewer |
|---|---|---:|---|
| `WaterFFT_TriStrip` | `:1275` | render (surface) | **RUN (default since 2026-11-29)** — shipped `vsWaterFFT`/`psWaterFFT` from the selected variant, on the viewer's patch cascade (`Rendering/Dx12Viewer.ShippedOceanSurface.cs`); the `Water.hlsl` port is the `ISLAND_SHIPPED_OCEAN_SURFACE=0` A/B arm (A9.7) |
| `WaterFFT_TriList` | `:1289` | render (surface) | **RUN (default since 2026-11-29)** — same pass, `CullMode = NONE` state |
| `OceanGradients` | `:1303` | compute | **RUN** — dispatch 11 |
| `OceanGradients2` | `:1311` | compute | **RUN** — dispatch 10 |
| `OceanWaveHeightsDownsample` | `:1319` | render, `R16F` | **NOT RUN** — A9.4 |
| `OceanWaveHeightsBlur_1` | `:1333` | render, `R16F` | **NOT RUN** — A9.4 |
| `OceanWaveHeightsBlur_2` | `:1347` | render, `R16F` | **NOT RUN** — A9.4 |
| `InitWaveHeightMap` | `:1361` | compute | **RUN** — dispatch 1, once per chain |
| `UpdateWaveSpectrumCS` | `:1369` | compute | **RUN** — dispatch 2, every wave-clock change |
| `FftCS1` | `:1377` | compute | **RUN** — dispatch 3-8, all six stages |
| `FftCS2` | `:1385` | compute | **BUILT, NEVER DISPATCHED** — `RadixStages` names `FftCS1` for all six (`:172-183`); `FftCS2` is in the pipeline list (`:376-378`) with no pass using it |
| `OceanFFTWrapUp` | `:1393` | compute | **RUN** — dispatch 9 |

Plus `generate_mips.fx` `GenerateMipsTex2D`: engine 5 per map per capture (15 total), viewer 9 per map. `FftCS2` unused is harmless: `csRadix008A_2` has no `TWIDDLE_8` (`water_ocean.fx:1165-1192`), equals `_1` only where `cIStride − cPStride == 0` = stage 6 (`:182` has 1 − 1). Capture runs 5 × `_1` + 1 × `_2`; viewer runs `_1` six times with the same record — same arithmetic on stage 6, the only correct arithmetic on stages 4-5.

#### A9.3 Omission (a) `water.fft.wind` — `OceanFftConstants.cs:138-140`

- `cWindDirection` read at exactly one place: `csInitWaveHeightMap`, `float2 windDir = cWindDirection;` (`water_ocean.fx:1039`) → `W` of `Phillips(K, W, ...)` (`functions_water.fxh:330-350`): cell scaled by `(K.W)^2` (`:340`), against-wind waves damped by `cWaveWindDamping` (`:343-346`). Bound at `cbPerFrame + 248` (`ShippedOceanFftChain.cs:753-755`).
- **Changes the visible surface: YES.** H(0) feeds every stage; rotating the wind rotates the whole large-wave field — wrap-up xyz (`:1206-1211`) and both gradient maps (`:880-891`, `:920-931`), sampled at `Water.hlsl:214-233`. With `(1, 0)` energy runs along ±x.
- **Not invented**: engine's initial weather state. `FUN_141e73650` initialises direction `(1, 0)` (`+0x2c = 1.0`, `+0x30 = 0.0`, DATA.md §8.3) = `OceanFftConstants.ViewerWindDirection` (`OceanFftConstants.cs:74-75, 132`). Missing: the *animation* — `<Wind><ChangeInterval> 900000`, `<ChangeIntervalRandomDeviation> 300000`, `<BlendInterval> 120000`, `<MaxDirectionChange> 90` degrees (WeatherFeature GUID 140832); `RealWindFeature` 142552 `<RealWindEnabled> 0` — a random turn every 900 ± 300 s of game time by up to 90°, blended over 120 s. No shipped file holds a fixed vector.
- Fix: `Environment/OceanFftConstants.cs:132` (`WindDirection`) — generate the heading from those rules (seed per island + scene time). Omission stays as a label (class 9). FA says do **not** substitute `<WindStrength>`, "that quantity is `cbHeightMapInit.cWaveWindSpeed`" (DATA.md §8.3) — **[superseded by #13: `cWaveWindSpeed = WaveSize`; `WindStrength` → `cbPerFrame.cWindStrength`]**. The "do not confuse the two wind strengths" rule stands.

#### A9.4 Omission (b) `water.fft.heights` — `WaterSettings.cs:98-99`

- Three render passes over a full-screen quad (`water_ocean.fx:1319-1359`): `psOceanWaveHeightsDownsample` reads `cFFTLargeWavesStaging`, displaces by `.xz * cDisplacementScale * cUVScale` (`:963-972`); `psOceanWaveHeightsBlur` reads `cWaveHeightsFFT.x` with a 35-tap Gaussian at `texelSize = 1 / FFT_MAP_SIZE_DIV` (`:1007-1027`), `Blur_2` scaling by 1.1 (`:1357`). Each writes `R16F`.
- **Changes the visible surface: NO.** Exhaustive scan of all 156 shipped shader files (89 `.fx` + 67 `.fxh`, 2,284,401 B): `cWaveHeightsFFT` at exactly three places — declaration (`constants_water.fxh:81`), the blur reading its own ping-pong (`water_ocean.fx:1019`), a commented-out line (`:1026`) (DATA.md §8.2). Viewer `Water.hlsl` declares no such texture (`:96-134`: t40-t58). `GetFFTWaveHeight` (`functions_water.fxh:86-100`) is unrelated: reads `cSmallWaveDisplacementMapY` and `cLargeWaveDisplacementMap`, call sites `prop_decal.fx:224`, `terrain.fxh:1435`.
- "No consumer" is right at surface level, wrong at engine level: render graph names `waveHeights0/1` + `waveHeightsStaging` (`FUN_141c398e0` lines 754/755/762); `FUN_141d16800` creates a ring of five `"OceanSimulator WaveHeightStagingTexture"` — GPU→CPU readback; consumer is gameplay (ship buoyancy). Explains the shipped comment `water_ocean.fx:94-95` on CPU ship movements.
- Fix: nothing in the image. Target size **UNKNOWN** (DATA.md §8.2: "do not assume 512x512 or 128x128"), consumer unrecovered. Keep the omission; reword to name the gap ("the product is a CPU readback, `waveHeightsStaging`; no shipped surface reads it").

#### A9.5 Omission (c) `water.perlin.base` — `WaterSettings.cs:104-106`

- `cUVBase` appears only in `perlinCoords = uvCoords * cPerlinSize + cUVBase` (`water_ocean.fx:139` vertex, `:260` pixel), driving the three-octave perlin beyond `PATCH_BLEND_END = 320` (`:135-143`, `:260-268`).
- **Changes the visible surface: NO — an equivalence.** Engine `uvCoords` patch-local (`:129`), `cUVBase = patchOrigin * cUVScale * cPerlinSize` (capture (353.6, 403.0) for a patch at world (2176, 2480)). Viewer uv is world-anchored — `WaveCoords(worldXZ) = worldXZ * cUVScale + cUVOffset` (`Water.hlsl:199-202`) on a quad at world XZ (`:195`) — so with `cUVBase = 0` it yields `worldXZ * cUVScale * cPerlinSize + cUVOffset * cPerlinSize`: identical field up to a constant 0.0025 uv shift of stationary periodic noise. Far-field detail normal continuous in world space (`Water.hlsl:237-246`, height form `:487-494`).
- Fix: nothing for the image; exact bits would need the per-patch draws (161 patches). Reclassify `Omission` → `Info`, or say "differs by `cUVOffset * cPerlinSize` = 0.00254 uv in a stationary noise".

#### A9.6 Verdict

- **No shipped kernel is missing; nothing ported.** All seven compute techniques compiled from shipped DXBC; six dispatched with the exe's constants; `FftCS2` built and unused (harmless). Not run: the three `OceanWaveHeights*` render passes (no shipped reader; CPU readback). The two surface techniques are now run (A9.7); `Water.hlsl` is the A/B arm only.
- No `Shaders/OceanFft.hlsl` is written: a hand copy of kernels already running as shipped bytecode would be a lower-fidelity second implementation.

| item | where | what it is |
|---|---|---|
| wind heading | `Environment/OceanFftConstants.cs:132` | visible; engine-simulated from shipped rules (omission (a)) |
| heights omission text | `Environment/WaterSettings.cs:98-99` | image-neutral; should name `waveHeightsStaging` / CPU readback |
| perlin baseline wording | `Environment/WaterSettings.cs:104-106` | image-neutral; equivalence |
| mip count 10 vs engine 6 | `ShippedOceanFftChain.cs:60` | FA: not a gap, more levels than the engine (5 `csGenerateMipsTex2D` per map), sampler LOD at distance exact instead of clamped [contrast A8.10 (ii)] |
| dispatch cadence | `ShippedOceanFftChain.cs:827-830` | viewer rule: no re-dispatch for unchanged `cWaveTime`; bits identical |

Everything else (target sizes, 516 pitch, 264,705-element H(0), three-block scratch, six-stage radix record, 256-byte CBV granularity, barriers to `PIXEL_SHADER_RESOURCE`) is the shipped one; evidence in the file's comments (`ShippedOceanFftChain.cs:30-183`, `:99-117`, `:392-405`, `:856-901`) and WATER-FFT-RESOURCES §3-§4, §8.

#### A9.7 The shipped surface pass (2026-11-29)

`Rendering/Dx12Viewer.ShippedOceanSurface.cs` runs the selected `water_ocean` variant's
`WaterFFT_TriStrip`/`WaterFFT_TriList` (`vsWaterFFT`/`psWaterFFT`) on the viewer's patch cascade. The
`Water.hlsl`/`WaterPatch.hlsl` port remains only as `ISLAND_SHIPPED_OCEAN_SURFACE=0` (A/B arm); the
default is the shipped pass. What it took, each a documented deviation from the port:

| item | shipped fact | why the port did not show it |
|---|---|---|
| root signature | the effect's own RDEF: p0 space-1 global table (CBV b0×8, SRV t0×28, UAV u0×1), p1 root CBV `cbOceanFFTPerCall`, p2 root CBV `cbPerContext`, p3 CBV b2×2 pixel, p4 SRV t0×13 pixel, p5 CBV b1×2 vertex, p6 SRV t0×8 vertex (surface doc §2.7) | the port has a hand-built 19-descriptor table at t40..t58 |
| bindings | 34 SRVs including `cSkyRenderTarget`, `cCloudBoxSparse/Dense`, `cSkyBoxNight`, `cUnderwaterHeightMap`, `cPropBlurredVisibilityTex`, `cWaterRippleBumpMap`, `cShadowInformation`, `cBlueNoiseTex`, `cUndiscoveredMask` | the port binds ~19; the rest were the port's `RenderOmission`s |
| per-call block | `cbOceanFFTPerCall` 160 B: `cMtxOceanLocal`@0, `cMtxOceanWorld`@64, `cUVBase`@128, `cPerlinMovement`@136, `cLocalEye`@144. The HLSL declares plain `float4x4` (column-major), so the row-major `Matrix4x4` is transposed on write; `cLocalEye` is `float3` (x, 0, z) | the port's b2 is 16 root-constant dwords carrying one combined row-major matrix |
| vertex input | the shader reads `float2 PositionOS : SV_Position` — the grid's (x, z). The viewer now has a second 129×129 `R32G32_Float` buffer for it (`OceanPatchMesh._shippedVertices`, stride 8) | the port's `P3f` stream is (x, 0, z): feeding it to the shipped shader reads (x, 0) as the 2D grid and collapses every patch to z = 0 (the first test frame had no sea at all) |
| blend | `psWaterFFT` has **one** output (`SV_Target0`, alpha = 1; `water_ocean.fx:73-76`, `:692-693`) and blends the scene colour **inside the shader** from `cColorBufferCopy` (`:686-689`). `sbWaterFFT` leaves `AlphaBlendEnable` unset, so the shipped PSO is **opaque** | the first shipped pass wrongly copied the port's dual-source pair (`One`/`Source1Color`); the source shows no `SV_Target1`, and the effect state block alone was already the engine's state. Removed 2026-11-29 |
| state | `sbWaterFFT`/`sbWaterFFTNoCull` supply depth (LESS, write), stencil, cull (back / none); the shipped PSO applies them | the port uses one CullNone PSO for both |
| tables | a dedicated 1024-slot heap; the space-1 global table is written every frame from `WriteShippedGlobalTables`, the local p3..p6 tables every frame from the water pass's current views. `cWaterRippleBumpMap` is the shipped 256×256×16 BC3 `rainsplash2_bump.dds` at global t16 (sampled only when rain is on); `cPropBlurredVisibilityTex` and `cUnderwaterHeightMap` stay null views and are reported; the shader then reads the same neutrals the port used | the port had no engine global table and no per-patch 160 B block |
| sky cube | the engine's `cSkyRenderTarget` is built by the ocean setup on **every** island (the inland path only builds it when a river/lake exists; `CreateShippedSkyCube` now guards and the inland setup reuses it). The ocean heap owns its descriptor/mip tables when the ocean created it; the inland table allocator skips it. Rendered once per frame before the surface tables, so `psWaterFFT` samples this frame's cube | the port evaluated the scattering function and fake clouds instead; islands without rivers had no cube at all |

Verification so far: the shipped pass creates the PSO for **96/96** DX12 variants (`vsWaterFFT`/`psWaterFFT`,
`P2f` probe; 96/96 for `WaterFFT_TriList` too); a 960×540 frame on `campaign_moderate_pyrphorians01`
draws 331 patches with 0 D3D12 validation errors (`--debug-device`), and the A/B port frame differs on
80.0 % of pixels (>8/255, max 239) — the surface is no longer the same image. One frame per world size
(64/128/192/256/320/384/768) all exit 0 and report the shipped pass; the all-island render gate is
**301/301 exit 0, 0 failed, DX12 true, 0 D3D12 errors**, every log naming the shipped surface and the
sky cube (one E_OUTOFMEMORY at three concurrent viewers was retried alone and passed; re-run after the
one-Map upload as **301/301**, same report shape). Tests 720/720, then **722/722** after the upload
change, then **734/734** after the Water-row grid. The Water row is applied from the preset:
`ISLAND_WATER_TIER=2/1/0` renders a 129×129 / 65×65 / 33×33 shared grid, 331 patches, 0 D3D12 errors
(A10.8).
The no-river island `moderate_dst_01` now creates `cSkyRenderTarget` and draws 326 patches with 0
D3D12 validation errors; before the sky-cube follow-up it bound a null view. `cWaterRippleBumpMap` is
the shipped 256×256×16 BC3 volume (rain only). The per-call blocks are written with **one Map per
frame** instead of one per patch (331 `Map`/`Unmap` pairs removed): 960×540 recorded CPU
77.31 → **61.65 ms/frame**, 13.0 → **16.4 fps**, byte-identical SHA-256, tests 722/722 (A9.7
evidence below). The remaining gaps are the already-named
engine-generated maps, not the shader: `cPropBlurredVisibilityTex` (no producer),
`cUnderwaterHeightMap` (builder dispatch NOT FOUND), no rain state (the shipped ripple volume is
bound, but a dry frame reads no texel), and the seam index packing (`RO-OTHER`). Evidence:
[ANNO1800-WATER-SHIPPED-SURFACE-2026-11-29](../evidence/ANNO1800-WATER-SHIPPED-SURFACE-2026-11-29.md),
[ANNO1800-WATER-SHIPPED-SURFACE-SKY-2026-11-29](../evidence/ANNO1800-WATER-SHIPPED-SURFACE-SKY-2026-11-29.md),
[ANNO1800-WATER-RIPPLE-VOLUME-2026-11-29](../evidence/ANNO1800-WATER-RIPPLE-VOLUME-2026-11-29.md),
[ANNO1800-WATER-POPULATION-GATE-2026-11-29](../evidence/ANNO1800-WATER-POPULATION-GATE-2026-11-29.md),
[ANNO1800-WATER-POPULATION-GATE-OPT-2026-11-29](../evidence/ANNO1800-WATER-POPULATION-GATE-OPT-2026-11-29.md),
[ANNO1800-WATER-PER-CALL-UPLOAD-2026-11-29](../evidence/ANNO1800-WATER-PER-CALL-UPLOAD-2026-11-29.md).

---

### A10. Patch geometry, cascade, PATCH_BLEND

#### A10.1 Engine: the surface is not one grid

`FUN_141ec7a50` pushes one 0x24-byte entry per visible patch into the vector at `watermgr+0x4658` (`renderer.c:463095-463112`); `FUN_141d1aa10` draws one patch per entry with per-patch constants (`dump:3754-3765`). Entries hold `{x, y, size, lodLevel, 4 displacement-table indices, ...}` — `size`, `level` read at `renderer.c:462840-462842`; level clamped to `*(int*)(watermgr+0x1fc) - 2` (`renderer.c:463091-463092`). Measured: patch sizes 8/16/32/64/128 m (scales 0.125-2), one shared 129×129 grid, dry patches culled, seam lists drawn with no cull (#16). Patch size P used at about [8P, 16P) eye distance. Blend band `PATCH_BLEND_BEGIN = 35.0`, `PATCH_BLEND_END = 320.0` (A5.1).

#### A10.2 The viewer defect PG closed (2026-11-14)

The sea was a **flat mesh shaded as if it had waves**: `WaterPS` reconstructed the shaded point per pixel from scene depth and eye ray and added FFT displacement there (`Water.hlsl:526-543`, old lines), because the cascade drawn by `Passes/WaterPass.cs` had no vertex displacement (`Shaders/WaterPatch.hlsl` was `posLocal * M * VP`). Measured: patch mesh vs single quad changed **1 pixel of 921,600**; horizon band 0 px. A crest existing only in shading has no silhouette.

#### A10.3 Shipped vertex stage (`data/shaders/fx/water_ocean.fx`)

```
:85-86    posLocal  = MUL(float4(PositionOS.x, 0, PositionOS.y, 1), cMtxOceanLocal)
          positionWS= MUL(posLocal, cMtxOceanWorld).xyz                       -> PosWS2
:91-105   WaterInfos + 5-tap waterDepthAvg (avgDist 25)
:107-113  wavesBlockedByBuildings = 1 - cPropBlurredVisibilityTex.a
:129      uvCoords  = posLocal.xz * cUVScale + cUVOffset
:132-136  blendFactor from |posLocal.xz - cLocalEye|, AbsPow 4
:139-145  perlin height of the far field, * cDisplacementScale
:148      displacement = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)
:151      displacement = lerp(float3(0, perlin, 0), displacement, blendFactor)
:154-157  terrainHeight = SampleTerrainHeightMap(positionWS + displacement);
          shallowFac = lerp(1, saturate(0.25 + (positionWS.y - terrainHeight)*0.5), WaterInfos.b)
:160      posLocal.xyz += displacement.xyz * shallowFac * shallowFac
:164-183  physWaveHeight = AbsPow(ComputePhysicalWaves(...).x, 0.8) * 0.35; posLocal.y += it;
          posLocal.xz += physWavesChoppiness * 0.5
:190-191  PosWS = MUL(posLocal, cMtxOceanWorld).xyz; Position = MUL(float4(PosWS,1), cMtxViewProj)
```

`GetFFTWaveDisplacement` = `include/functions_water.fxh:67-83`: the two shipped small-wave volumes (`cSmallWaveDisplacementMapXZ`/`_Y`, 512x512x48 BC6H_SF16, `GBuffers t41/t42`) and `cLargeWaveDisplacementMap` (t48), blended by wave-depth channel, scaled by `cDisplacementScale` (0.00390625). The small-wave pair is the `wavesSmall` term of the same function at the same `cWaveTime` slice.

#### A10.4 The port (PG)

- `Shaders/WaterPatch.hlsl` is now `vsWaterFFT`, spliced by `WaterPass.Compile` into `Water.hlsl` at `// @@WATER_PATCH_VS@@` (one translation unit; shares b0/b1, t40..t56, every helper). Only b2 (per-patch `cMtxOceanLocal * cMtxOceanWorld`) declared there.
- `WaterPS` takes a `WaterSurface` input (`SV_Position`, `posWS` displaced, `posWS2` undisplaced), read as `psWaterFFT` reads `input.PositionPS` / `input.PosWS` / `input.PosWS2` (`water_ocean.fx:88, :190-191`).
- **Removed** from `WaterPS`: per-pixel displacement (`GetFFTWaveDisplacement` + perlin lerp + surf height/choppiness offset). Nothing displaced twice. The wave **normal** stays in the pixel stage (`psWaterFFT:248-308`); the vertex stage computes no normal.
- Wave coordinate: world `xz` at `cUVBase = 0`. Engine uses patch-local `:129`, carrying the origin only into perlin; at `cUVBase = 0` same world-anchored field (`water.perlin.base`); world anchoring makes two patches sharing an edge displace it identically. `cLocalEye` not needed (patch transform = scale + translation).
- Depth test: no depth attachment (scene depth sampled at t7); `WaterPS` tests itself. Flat form `bed.y >= sea level` would hide a crest in front of a low shoreline; now `length(bed - eye) < length(surfaceWS - eye)`. 1 mm term = viewer epsilon for depth-reconstruct quantisation.
- Reflection / scene depth: planar lookup already mirrors the *displaced* point (`surfaceWS.x, -max(0, surfaceWS.y), surfaceWS.z`, `:202/:404`) — shipped expression, no change. Scene-depth reads (t7), refraction shift, dual-source blend, scattering unchanged.
- Root signature: t40..t58 table and static samplers s0/s1/s4 `ShaderVisibility.All`. b1 gained `waterTerrain` (dwords 144..147: `cTerrainSize.zw` and the t53 bound flag), `ConstantFloats` 144 → 148.

#### A10.5 RenderOmissions (`WaterPass.ReportPatchOmissions`)

| code | what cannot be reproduced |
|---|---|
| `water.patch.visibilityblock` | `cPropBlurredVisibilityTex` (`:107-113`): none in viewer, `wavesBlockedByBuildings = 1` |
| `water.patch.underwater` | `cUnderwaterHeightMap` (`:115-126`): builder effect **HAVE** (`FUN_141ded750`, `underwater_builder.fx`; dispatch NOT FOUND bounded); viewer build is OPEN; `WaterInfos.r` is the fallback |

`water.patch.displacement` **removed**.

#### A10.6 Measurements (1280x720, `--scene-time 1000`, warm frames, `campaign_moderate_player01_01`)

Binary before = pre-change build, byte-identical to archived `work/gate-full` (`41DE62934A70`). Frames in `work/wave-geo/`. Build: `dotnet build src/IslandEditor.Viewer/IslandEditor.Viewer.csproj -c Debug -o work/wave-geo` — **0 warnings, 0 errors** (MSB3026 avoided by private output dir; no viewer killed).

Near field `--target 170,0,380 --distance 28 --pitch 5 --yaw 25`:

| pair | changed | mean \|ΔRGB\| (sum of 3) |
|---|---|---|
| patch displacement vs flat quad, same binary (`new-near-quad` → `new-near-1`) | **404,394 / 921,600 (43.88 %)** | **17.30** |
| before → after (`base-near-a1` → `new-near-1`) | 471,009 / 921,600 (51.11 %) | 18.91 |

Rows 0..249: **0 px** in both. Geometry arm changes 67.22 % of the water band (rows 250..719).

Silhouette `--target 170,0,300 --distance 60 --pitch 0.3 --yaw 25` (eye ≈ 0.3 m):

| band | changed | mean \|ΔRGB\| |
|---|---|---|
| rows 0..340 | **0 px** | 0 |
| rows 341..360 (waterline / crest band) | **8,797 / 25,600 (34.36 %)** | **239.69** |
| rows 341..719 | 431,660 / 485,120 (88.98 %) | 75.92 |

Far field `--target 170,0,380 --distance 420 --pitch 2 --yaw 25`:

| band | changed | mean \|ΔRGB\| |
|---|---|---|
| rows 0..320 | **0 px** | 0 |
| rows 321..345 | 1,739 / 32,000 (5.43 %) | 8.48 |
| rows 346..719 | 250,948 / 478,720 (52.42 %) | 9.40 |

Horizon untouched; water below it moves < 3 levels/channel on 5 % (perlin fade at 420 m ~0.18 m ≈ 0.1 px). Far shading moves more because the shaded point is now the mesh's, not an eye-ray reconstruction.
Crack at patch joins: pixel **(175,572)** before `(134,147,151)` (sky inside water), after `(15,41,56)`; neighbours `(176,572)=(16,42,58)`, `(174,572)=(17,43,58)`, `(175,571)`, `(175,573)` unchanged. Sub-pixel sky crack **closed**.
`--no-water` before/after **byte-identical** (`E061A6BACAB7`). Determinism (warm pairs): `522F1C84E222` near ×2 · `B8798F99AD90` far ×2 · `9E59E6D1E161` low-angle ×2 · `36FD80387034` low-angle flat quad ×2.
Re-confirmed after the river fix (A18.6): near quad-vs-patch **404,394 px (43.880 %), mean 17.30, rows 250..719, 0 px above 250**; far quad-vs-patch **0 px above row 320**, changes from row 326 (27.788 %, mean 9.54); `--no-water` byte-identical (`E061A6BACAB7`).

#### A10.7 What the patch sea still cannot do (PG, 2026-11-14)

- Wave normal is a per-pixel gradient of `cSmallWaveGradientMap`/`cLargeWaveGradientMap`, not geometric (as shipped); under MSAA and at joins the shading normal is smoother (or sharper) than the triangle.
- `cPropBlurredVisibilityTex` is **inactive** (dead producer, `ANNO1800-11` §4.3a); `cUnderwaterHeightMap` builder effect **HAVE**, viewer build **OPEN**.
- Dry-patch cull and the no-cull seam technique are drawn (`Water/WaterDryCells.cs`; shipped `WaterFFT_TriList`), but the **edge index packing** is still the viewer's binary 2:1 stitch, not the engine's per-side table (A10.8). Cascade extent still the camera far plane (`water.patch.extent`).
- The 8 m .. 128 m ladder resolves the FFT field to ~6 cm at the eye and ~1 m at 128 m; detail shorter than vertex spacing only in shading.
- Omission baseline (`docs/audit/OMISSION-BASELINE-*.json`) needs a rebuild on the next accepted all-island run: one code removed, two added.

#### A10.8 The engine's index-set builder (`FUN_141ec29b0` -> `FUN_141ec6cb0` + `FUN_141ec6530`)

Resolved from the decompilation on 2026-11-29 (the functions the Binary Ninja screenshots show):

| function | what it does |
|---|---|
| `FUN_141ec6cb0` | writes one **serpentine triangle strip** over a rectangle `{x0,y0,x1,y1}` in the shared `(settings+0xfc+1)`-wide vertex grid; alternates row direction and returns the index count. The full-grid count is `2n²+2n` (8,320 at n=64, 33,024 at n=128), matching the captured 8,320/8,190. |
| `FUN_141ec6530` | writes the **four edge triangle lists** for that rectangle. Each side has its own subdivision count `param_2..5` = **0, n/2 or n/4**; a side with 0 is skipped (the strip covers it), n/2 is the 2:1 stitch, n/4 is a **4:1** stitch. This is not the viewer's single `AddStitch` fan. |
| `FUN_141ec29b0` | builds the whole **index-set table** once at n = `settings+0xfc` (32/64/128 for Water tiers 0/1/2): for every LOD level and every 3^4 = 81 per-side combination it stores 6 ints — strip vertex start, strip index count−2, strip index offset, list vertex start, list triangle count, list index offset. The draw then issues one strip (`TriStrip`, cull) or one seam list (`TriList`, no cull) per patch. |

The viewer's `OceanPatchMesh.BuildIndices` caches **16 binary drop masks** and closes a dropped side with
one 2:1 fan. That is geometrically equivalent to the engine for a 2:1 neighbour and is what the
population gate exercises. It does not implement the engine's n/4 (4:1) side, so a patch whose
neighbour is four LODs coarser would not share the engine's edge. The engine's table also gives the
exact 288/570 seam-list counts; the viewer's combined edge list has its own count. This is the last
**geometry** difference; it does not affect the shader, the bindings or the 301/301 gate.

The Water tier itself is `settings+0xfc` = 32/64/128 cells per side (tier 0/1/2, applier
`0x14f8dc270`); the capture's 8,192/8,320 came from n=64 (tier 1), which is why the raw counts differ.
The viewer now applies the engine's **Water row**: `WaterQuality.Tier` is the preset's `Water` option
(`engine.ini` `RenderEngine.<preset>.Water`, read by `GameQualityPreset.From`), `WaterQuality.GridCells`
maps it to 32/64/128, and `WaterPass.Load` constructs `OceanPatchMesh` with that value (the
`ISLAND_WATER_TIER=0|1|2` diagnostic forces a row). The default/no-preset path keeps the captured
tier-2 128; the mesh's shared grid is `(cells+1)²` at every tier.

---

### A11. Surf / physical waves (`csPhysicalWaves`), implemented 2026-11-12

`Shaders/PhysicalWaves.hlsl` + `Passes/PhysicalWavesPass.cs` run the shipped surf sim once per frame between the opaque depth pass and the ocean draws; `Shaders/Water.hlsl` consumes its three targets. Line-for-line port of `data/shaders/fx/water_physical_waves.fx`, not the shipped bytecode.

| fact | value | source |
|---|---|---|
| targets | two 2048x2048 `R16G16B16A16_FLOAT` state maps (ping-pong) + one normals map | captures `anno1800_frame100367` / `frame125265` (RT 525/526/527) |
| dispatch | `Dispatch(256, 256, 1)`, `[numthreads(8,8,1)]` | capture event 9801 |
| `cSettings0` | origin + (256, 256) m; origin = eye + forward × 128 m snapped to 0.125 m | event 9801: (1805.625, 2073.75, 256, 256), 2.4 m from that rule |
| `cSettings1` | (texel offset u, v, 1/2048, 1/2048) | event 9801: (0, 0, 0.0004883, 0.0004883) |
| ocean read | `cPhysicalWaves` = (origin, 1/256); `uv = (worldXZ - origin) / 256` | `cbPerFrame` of event 18847 |
| state layout | .x height, .y previous height, .z FFT foam, .w physical foam | `water_physical_waves.fx:85-107` |
| normals layout | .xy Sobel slope, .zw choppy offset | `:112-120` |
| world scroll | `cSettings1.xy` = per-step texel delta, read at `dtID + offset` | `:52` |
| inputs | `WaterInfos` t40, small-wave volumes t41/t42, flow t44, FFT displacement t48, gradient maps t49/t50, `noise01_0.dds` t52, coarse height t53, scene depth t7 | `:57-171`, `:225-243` |

- Engine side: `PHYSWAVES_THREAD_GROUPS_X/Y` used at `water_physical_waves.fx:34`; dispatch `(settings+0xf8 + 7) >> 3`, so both are 8 — **INFERRED**. `csPhysicalWaves` runs in 14/15 captures.
- Ocean-side terms in `Water.hlsl`: physical height `|h|^0.8 × 0.35` and choppy offset displace the shaded point (`:167-180`, viewer rule: quad at y = 0) [AN 2026-11-12; PG 2026-11-14 moved displacement to the vertex stage, A10.4]; surf height drives turbulence roughness (`:317-327`); Sobel normal combined as `normalize(normal * 2 + physical)` (`:318-326`); crest and physical foam join `isThereFoam` (`:589-593`, `:629-641`); crest glow ported from `:534-578`.
- Verification: `ISLAND_WATER_SURF_READBACK=1` (both targets → one 64 MiB readback), `moderate_l_01`, `--scene-time 100 --warmup 60`: state `.x` min -0.000001 max 1 (clamped) non-zero 534,882/4,194,304 (12.8 %), `.y` 12.6 %, `.z` max 15.02 16.5 %, `.w` max 1 7.9 %, normals -1.2285..1.2148 13.0 %. One step from rest: `.x` 3.6 %, zero normals (expected). `ISLAND_NO_WATER_SURF=1` A/B at `--pitch 0.10 --distance 190 --warmup 60`: 0.65 % of pixels differ (max channel delta 68), all in the water band (`tools/rdc/png_diff.py`).
- Not modelled (`RO-WATER-SURF`): `cPropBlurredVisibilityTex` NOT FOUND (no writer in any capture) — waves spawn under coastal buildings; `cSettings0`'s builder not in the decompiled set (128 m placement is the measured fit); `cTerrainSize.zw`/`cWaterInfoCoord` session-wide in game (1/2368), per-island in viewer — sampling rules identical, extents not (`ANNO1800-WATER-CAPTURES.md` §X4).
- Magnitude vs capture: captured surf map in `frame100367` almost flat (|height| <= 3e-4), its 256 m window over open water — bounds the calm case only. Viewer saturates at the shipped clamp (±1) where coast waves are injected (shipped, `:248`); no captured frame shows the same coast, so visual amplitude **not** compared.
- Coast/beach wave trains live only in `PHYSICAL_WAVES_ENABLED` paths: the ocean's copy is inside `/* */` (`water_ocean.fx:711-747`), the live one is `water_physical_waves.fx:206-253`, loaded only when `settings+0xf5` is set. **UNVERIFIED (2026-11-14):** read those lines in the shipped shader (catalog `fx/water_physical_waves.fx.md`); the `+0xf5` gate also unchecked.

---

### A12. Animation and clocks

#### A12.1 Starting state (AN §0, 2026-11-12)

| claim | evidence |
|---|---|
| scene clock single-source, 1× | `Dx12Viewer.cs:164` `Stopwatch _sceneClock`; `:171` `SceneSeconds => _frozenSceneSeconds ?? _sceneClock.Elapsed.TotalSeconds` |
| screenshot uses `--scene-time` exactly | `Dx12Viewer.Frame.cs:689` `FreezeSceneTime(ScreenshotSceneSeconds ?? 0.0)` |
| **water did not consume the clock** | `--scene-time 0`, `1`, `2` on `moderate_l_01_river_01` (`--no-props`) byte-identical (MD5 `C016BDD0E92707767202C9DE08E19A5F`) |
| props path consumes it | with props: t=0 `6CFF1206…`, t=1 `1916271A…` |
| water was one flat plane | `Terrain.hlsl` `VSMain` transforms `input.position` unchanged |
| island water grids never reached the GPU | `water    grids: WaterInfos 192x192 (4 B/cell), WaterFlow 192x192 (4 B/cell)` printed, then `RO-WATER water.grids` |

**[superseded 2026-11-12, AN §0]**: the sea pass now consumes the clock; `--scene-time 0 / 1 / 2` give three different frames; two runs at the same time are byte-identical.

Clocks (engine):
- Renderer `+0x40 += dt_s * 0.1` (`141daa5b0`; `0x141daa5da` ÷1000, `0x141daa5e2` ×0.1; `DAT_14550d580` = 0.1). Clock update at `0x141daa5da..0x141daa5ef`, code at `0x141daa5b0` — water-renderer vtable slot 9, no `.pdata` record. Viewer: `cWaveTime = 0.1 * SceneSeconds`.
- `cWaveTime` and `cTimer.x` independent (C11): `cWaveTime − 0.1·cTimer.x` 2.27-3.10 s over nine frames.
- Measured `cWaveTime`: **5.3198805** (`frame12456`), **159.0617981** (`frame100367`).
- Spectrum phase `sincos(ω · cWaveTime / 0.13)` (A8.2). Caustics offset clock literal `0x14550d520` = 0.04 at `0x141daaff8`.

#### A12.2 Small-wave displacement

`water_ocean.fx:870-877` — four samples around the position:

```hlsl
displaceLeft.xz  = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapXZ, cLinearWrapSampler, float3(coordsLeft,  cWaveTime), 0).xy;
displaceLeft.y   = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapY,  cLinearWrapSampler, float3(coordsLeft,  cWaveTime), 0).x;
```

| file | dimensions | format | bytes | meaning |
|---|---|---|---|---|
| `data/graphics/effects/water/waves_small_xz.dds` | **512 × 512 × 48**, 1 mip | **BC6H_SF16** (header `dxgiFormat` 96; 16 B per 4×4 = 1 B/texel) | 12,583,060 | XZ displacement, one slice per frame |
| `data/graphics/effects/water/waves_small_y.dds` | **512 × 512 × 48**, 1 mip | **BC6H_SF16** | 12,583,060 | Y displacement |

**48 time slices** selected by Z = `cWaveTime` (seconds); the sampler's wrap plus the scale `coordsLeft` carries turns seconds into a slice. Correction (AN §2.1): the volumes are BC6H_SF16, not R8 (earlier reading superseded); DirectXTex reads `512x512x48 BC6H_SF16 3D`, decoded slice ranges ±23 with a high-frequency pattern; the pass uploads `BC6H_SF16` `Texture3D` and samples `float4` (legality: C2 UNVERIFIED).

#### A12.3 Small-wave normal / detail

`water_ocean.fx:248` samples `cSmallWaveGradientMap` at `input.TexCoord`; `:298` again at `detailTexCoords` with explicit derivatives (`UPSCALED_GRAD`). The 117 source shows the same block scrolling detail coordinates by a **3D noise volume** at `cTimer.x * 0.06` / `0.03`; in 1800 `water_ocean.fx:272` / `:650` also scroll `cNoiseTex3D` by `cTimer.x` — normals time-dependent even where heights come from the FFT.

#### A12.4 Coast waves and beach waves

AN (2026-11-12): `water_ocean.fx:716-739`, driven by `cTimer` and `waterInfos`:

```hlsl
coastWaveNoise1 = … coastWaveNoiseCoords - (int(cTimer.x * 0.3) / 0.3) * 0.4 * cWindDirection …
coastWaveProgress1 = 1.0 - frac(cTimer.x * 0.07)     * 0.95;
beachWaveProgress1 =       frac(cTimer.x * 0.07)     * 0.81;
```

Three coast rings at 0.3 / 0.2 / 0.25 s steps and three beach waves offset by 0.0 / 0.3 / 0.6 in phase — fixed shipped rhythm.
**[newer, O/CB 2026-11-13/14]**: `water_ocean.fx:711-747` is inside `/* … */` — dead code; the live coast trains are `water_physical_waves.fx:206-253` (A11, A13.6).

#### A12.5 Flow

`water_ocean.fx:606`:

```hlsl
flowIntensity = sin(cTimer.x * 0.5) * AbsPow(1.0 - saturate(flowData.b), 3) * (2.0 + waterInfos.b);
```

`flowData` = island `WaterFlow`; `waterInfos.b` = beach-vs-cliff (`functions_water.fxh:45-63`). Needs both grids bound.

#### A12.6 Large waves (FFT)

AN (2026-11-12): `water_ocean.fx:1019` reads `cWaveHeightsFFT`; "the chain that fills it is the ocean FFT" (`WATER-FFT-RESOURCES.md`), driven by `cbOceanFFT` (measured `cWaveTime`, `cChoppyScale 1.4`, `cGridLen 0.125`, `cDisplacementScale 0.0039062`, `cUVScale 0.0625`, `cPerlinAmplitude 35 39 46`, `cPerlinOctave 0.45 0.23 1.09`, `cPerlinGradient 2.0 2.2 2.6`).
**[newer, FA]**: `:1019` is the blur reading its own ping-pong; `cWaveHeightsFFT` has no shipped surface consumer (A9.4). The surface's large waves come from `cLargeWaveDisplacementMap` and the gradient maps.

#### A12.7 Port order (AN §2)

| # | step | evidence | acceptance |
|---|---|---|---|
| 1 | `cTimer` in the water constant block, fed by `SceneSeconds` at 1× | clock single-source | unit test: `SceneSeconds` advances by the wall delta; no frame change yet |
| 2 | upload the two 512×512×48 volumes and bind them | A12.2 | both bound and printed |
| 3 | water VS displacement per `water_ocean.fx:870-877` | A12.2 | t=0 vs t=1 **differs**, t=0 vs t=0 identical |
| 4 | gradient/detail normals per `:248`, `:298` + noise scroll `:272`, `:650` | A12.3 | ditto, normal changes without height change |
| 5 | bind `WaterInfos`/`WaterFlow`; port coast/beach waves `:716-739` + flow `:606` | A12.4, A12.5 | shoreline and river flow bands animate |
| 6 | the ocean FFT chain | `WATER-FFT-RESOURCES.md` | `cWaveHeightsFFT` matches a capture's FFT target |
| 7 | river ribbons from the 536 splines | A18.1 | river visible on `moderate_l_01_river_01`, colour = spline palette entry |
| 8 | waterfall mesh + flow-map scroll | A18.2 | a fall draws on an island that places one |
| 9 | `.rdp` particle pass | A18.2 | **done 2026-11-13** (`Passes/WaterfallPass.cs`, `Shaders/Waterfall.hlsl`; A/B 3,919 px on `colony01_c_01`, `ENGINE-WATERFALLS.md:662-667`) |

Steps 1-3 = first increment (make the sea move; no new shader logic beyond the displacement sample).

#### A12.8 First increment implemented 2026-11-12 (ocean rows)

`Shaders/Water.hlsl` + `Passes/WaterPass.cs` + `Rendering/Dx12Viewer.Water.cs` draw a sea surface for every island (`--no-water` removes it).

| term | shipped line | input | state (2026-11-12) |
|---|---|---|---|
| small-wave height and XZ displacement | `functions_water.fxh:85-102`, `water_ocean.fx:870-877` | `waves_small_xz/y.dds`, `cUVScale` 0.0625 / `cUVOffset` 0.0009766 / `cDisplacementScale` 0.0039062 (measured `cbOceanFFT`), `cWaveTime = 0.1 * SceneSeconds` | **implemented** |
| wave normal | `water_ocean.fx:877-885` (`csOceanGradients`) per pixel | same volume, `cTexelLengthX2` 16 | **implemented**, with footprint filter |
| base colour, night factor | `:245`, `:443`, `:449-450` | `<WaterColorDeep>` `pow(x,2.2)` (`0x141dab15d`), `cDayNight.x` from b0 | **implemented** |
| shallow/deep depth ranges | `:454-455`, `:495-504`, `:517` | `WaterInfos.r` (`cWaterInfoMap`, t40), `<ViewDepth>`, `<LightDepth>`, `<Absorption>` | **implemented** |
| shore transparency + blend | `:675-690`, `:689` | scene depth t7; shipped `psWaterFFT` has one target and lerps `cColorBufferCopy` in-shader (the port's dual-source pair is a port-only deviation, not the shipped pass) | **implemented** |
| sky reflection | `:366-371`, `:528` | scattering registers (packed into b1), reflected view | **implemented** as the scattering function `sky.fx:46-55` along the reflected view, sun disc excluded (engine cube sampled at LOD `roughness*4`) |
| sun spot | `:667-673` | — | **omitted**, printed: `pow(.,350)`/`pow(.,4000)` need the mip-filtered `cSmallWaveGradientMap`; against the raw volume they become single-pixel fireflies |
| large waves / FFT heights | `:1019`, `:963-1027` | engine-generated targets | **omitted** (class 9) **[superseded: FFT chain now runs, A9]** |
| foam, coast/beach waves, flow | `:596-660`, `:711-747` | `cWaterFoamMap`, `cWaterFlowMap`, `WaterInfos.a` | **painted foam implemented** (fine sample, flow drift, `cNoiseTex3D` bubbles, `GetWaterFakeLightingColor`); FFT/physical foam 0 (engine-generated maps); particle beach foam is a separate pass |

- Normal filtering (viewer rule): engine reads mip-mapped `cSmallWaveGradientMap`; the volume ships one mip, so `WaveNormal` averages height over the footprint from `ddx/ddy` (3×3 box) before the central difference — changes resolution, not content.
- Foam and flow: `cWaterFoamMap` = `data/graphics/effects/water/foam01_0.dds` (BC7, 10 mips), `cWaterFlowMap` = island `WaterFlow`, `cNoiseTex3D` = `data/graphics/effects/noise/noise_3d.dds` (64^3 R8, level 0). Painted foam `water_ocean.fx:650-658` gated by `WaterInfos.a` (3,123 of 36,864 cells on `moderate_l_01_river_01`). Visible white surf in game = `water_effects.fx` particle pass, not implemented.
- Detail fade (AN): small-wave normal faded to flat with `detailNormalFac = 1 - saturate(d / 96)` (`:286-291`), because the engine's base normal comes from the large-wave map and the volume tiles every 16 world units. [O A14.2 quotes the shipped form `LinearStep(0.1, 1, (1 - saturate(dist/96))^2.5)` at `:286-287`; the AN form is the viewer's simplification or a misquote — both kept.]
- Population gate (2026-11-12): 301 islands headless with sea + river, no props: **301/301 exit 0, 0 failed, 301 reported `water    pass:`** — `docs/anno1800/water/data/gate-2026-11-12-water-301.txt`. A second full run was in progress for the water-shadow change (`psShadow2Obj` samples `RT_SHADOW_DEPTH`; `d3d12:654` descriptor copy fixed).

#### A12.9 What must not happen

- No invented wave formula: untraceable terms stay out; surface static, omission printed.
- No "it looks like waves" acceptance: frame diff between two scene times + bound-resource log.
- No silent substitution of `waves_small_*` with a 2D approximation (48 slices; one slice = different animation).

#### A12.10 Per-frame sea strobe (fixed)

Symptom (live window, 2026-11-12): sea alternates between normal blue and pale/clear; headless `--screenshot` never showed it (one frame → slot 0). Cause: `WaterPass.WriteConstants` sliced with `ConstantFloats = 120` floats per frame (bytes 0 / 480 / 960) while `Draw` bound `FrameSlotBytes = 512` (0 / 512 / 1024); frames 1 and 2 read a 32-byte-shifted `waterInvViewProj`, `waterDeep`, `waterParams`, … and uninitialised bytes → 2-of-3-frame strobe. Fix: write stride `FrameSlotBytes / sizeof(float)` (128 floats); `ConstantFloats` (120) is only the used length. After fix (windowed, `--debug-device`, 36 s, ~1000 frames, `moderate_l_01` 960x540): `d3d12` errors 2, both pre-existing `NOT FOUND` lines (`flower_earth_diff.psd`, 12 Plant meshes without `.fxo`); alignment flood 0.

#### A12.11 21,370 root-CBV alignment errors (same run, separate defect)

`d3d12:710 SetGraphicsRootConstantBufferView: Pointer ... is incorrectly aligned` 21,370 times in 40 s (all pointers ≡ 80 mod 256; 256 bytes apart). Per-frame plant block `instances*64 + instances*256 + 32784` bound as root CBV per draw; 32784 not a multiple of 256 (one-instance batch gives exactly 80). Frame stride now `AlignRootCbv(...)`. `_shippedFrameBytes` (3072) and the `+2816` per-context block were already aligned. With the debug layer these are hard ERRORs; undefined descriptor reads = a second source of per-frame vegetation/water flicker.

---

### A13. Coast and shallows: the blockiness

#### A13.1 How the engine samples `cWaterInfoMap`

All four channels from one fetch (`functions_water.fxh:45-52`):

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
| sampler | **linear min/mag/mip, clamp** (`DEFINESAMPLER(cLinearClampSampler, LINEAR, CLAMP, NEVER, s3)`) | `include/constants.fxh:353` (declaration); macro in `include/defines.fxh` |
| the fetch | `SAMPLETEXTURE2D_LOD(...)` → `Texture.SampleLevel(Sampler, Coords, MipLevel)` — **bilinear, mip 0, no point fetch** | `defines.fxh:150` (contrast `:160`, `TEXELFETCH2D` = `Load`, "without any filtering") |
| coordinate | **no matrix**: `positionWS.xz * cWaterInfoCoord` (`float2` in `cbWater`) | `functions_water.fxh:51`, `constants_water.fxh:23` (`:16-24`) |
| the scale | `1 / cbPerFrame.cTerrainSize.zw` in **9/9** captured frames — `1/2048` or `1/2368` = reciprocal of the **session** world size | `ANNO1800-WATER-CAPTURES.md` §E3.1 (CB cites `§E:282,303`, `§X:97,122`) |
| format / size | single mip, format id **6** = `R8G8B8A8_UNorm`, dims `*(terrain+8)/2` × `*(terrain+0xc)/2` — 1184×1184 for 2368 WS, **2 WS per cell** | `0x141d193b0` (`MOV dword [RSP+0x58],0x6` at `0x141d19444`), `0x141d18d70` (`MOV EAX,[RDX+8]` / `SAR EAX,1` at `0x141d18dab-0x141d18db1`) |
| past the map | clamp: border cell repeats forever | `:51` + `constants.fxh:353` |
| "past the island grid" case? | **No.** One session-wide grid, `0x141d18d70` sizes it and fills every cell with one dword; `0x141d19000` blits each island's cells, gated per cell by a bitmask | `0x141d18d70` + `0x141d18dd4`/`0x141d18e2e`; `0x141d19000` + `0x141d19126`/`0x141d1912d` |
| ocean bounded? | No — patch cascade in world space, blended to perlin past 320 WS; nothing clips it to an island | `water_ocean.fx:83-86` (`cMtxOceanLocal` → `cMtxOceanWorld`), `:135-136`, `:151` |

5-tap depth average in the vertex shader is the only further smoothing, sampled the same way:

```hlsl
const float avgDist = 25;
float4 waterInfoN = GetWaterInfos(positionWS + float3(0, 0, avgDist));   // …S, E, W
float waterDepthAvg = (output.WaterInfos.r + waterInfoN.r + … ) * 0.2;   // water_ocean.fx:96-103
```

Island document `WaterInfos`/`WaterFlow`: `2 × int16` per cell, `-1 0` over open water (`APPDATA-FINDINGS.md:65,74-75`), read from `rd3d.data` under `WaterInfos/{width,height,map}` (`IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`), `width == height == terrainGrid / 2` measured. Over a 128-unit island that is 64×64 (2 WS/cell) — source of the old tree's 1-2 unit stair-steps (`SEQUENCE-FIRST.md`, "Water — the blocky patches"). Channel decoding: #10. Full layout, two fill dwords and the per-cell layer mask: `DATA.md` §2.

#### A13.2 The blockiness is the viewer's, not the data (2026-11-13)

Shipped grid resolution = engine's (2 WS/cell, same world-aligned lattice), so 384×384 over a 768 WS island is not the cause. Cause: our `WaterInfo` **texel-fetched** (`Texture.Load`, point) while the engine **bilinearly samples with clamp**; and an out-of-grid branch invented a value: the engine's map is pre-filled `(r,g,b,a) = (1,1,0,0)` (`0x141d18d70`, fill dword at `0x141d18dd4`), islands copy only cells their **layer bitmask** marks (`0x141d19000` gated at `0x141d19126` by `0x141dd9610`). No "no cell" case. Ours returned `(1,0,0,0)` (zeroes coast-wave `g`); our flow map had no background (clamp-repeats the island border).

Viewer code at the time (`src/IslandEditor.Rendering/Shaders/Water.hlsl:330-352`):

```hlsl
float4 WaterInfo(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	if (any(worldXZ < waterFootprint.xy) || any(worldXZ >= waterFootprint.zw))
	{
		// … "there is no cell to read" …
		return float4(1.0f, 0.0f, 0.0f, 0.0f);
	}
	uint infoWidth, infoHeight;
	waterInfoTex.GetDimensions(infoWidth, infoHeight);
	return waterInfoTex.Load(int3(int2(worldXZ / max(waterFootprint.zw, 1e-3f) * float2(infoWidth, infoHeight)), 0));
}
```

Three differences, by visual weight:
1. **`Load` (point) vs `SampleLevel` (bilinear).** Hard steps of `r`, `b`, `g`, `a` at 2 WS spacing = the rectangles. `r` drives the wave-set blend (`functions_water.fxh:79`), normal scale (`water_ocean.fx:269`), depth ranges (`:454-455`), transparency ramp (`:680`) — a step in wave amplitude and colour.
2. **Out-of-grid value wrong in `g`; should not be a branch.** Engine background `(1,1,0,0)`, ours `(1,0,0,0)`. `g` = coast-wave weight the surf step multiplies with the flow map's coast distance (`water_physical_waves.fx:229,244-246,253`); zeroed `g` removes the coast-wave envelope everywhere the island grid does not reach.
3. **No layer mask.** Engine never lets an island write a mask-rejected cell (`0x141dd9610` bit test at `0x141d19126`). We uploaded all 147,456 cells and read them unconditionally, so payload 0 reads `(0,0,0,0)` — `r = 0` (small-wave set), `b = 0` (cliff/foam) — instead of `(1,1,0,0)`. *Hypothesis:* on `colony01_c_01` only 203,947 of 589,824 payload bytes are non-zero (`docs/anno1800/water/data/water-islands-1800.csv`, `infosSize 384x384`, `infosBytes 589824`, `infosNonZero 203947`), consistent with a coastal band plus zero filler. Test: A13.11.

`FlowData` (`Water.hlsl:354-362`) same defect class: clamp-sampled, no background; outside the island flow direction and `flowData.b` were the border texel instead of the engine fill `(127,127,255,0)`. `flowData.b` gates open-sea roughness (`:279`, `flowData.b²`), the 90 % scatter fade toward shores (`:569`), foam drift (`:606`), the surf step's coastal mask (`water_physical_waves.fx:174`).

#### A13.3 Not a half-cell offset

- Engine: `uv = world * cWaterInfoCoord`, `cWaterInfoCoord = 1/sessionWorldSize`, map = sessionWorldSize/2 cells → texel coordinate `world/2`, texel centres at integers. Blit: `world = (i+0.5)·m00 + m01·(j+0.5) + t` then `floor(world)/2` (`0x141d1913d`…`0x141d1917d`, `SAR EAX,0x1` at `0x141d1917d`); with `m00 = 2` that is `i+0.5` — cell for cell.
- Ours: `worldXZ / footprint.zw * (384,384)` = `world/2`; `int2()` truncation picks the containing cell — correct *for a `Load`*.
- Missing: the bilinear filter the sampler already has (`WaterPass.cs:551` binds `s1` as `MinMagMipLinear` + `Clamp` = `cLinearClampSampler`), the correct origin, the engine's out-of-layer value.

#### A13.4 The change (CB patch text; not applied in CB's session)

Replace `Water.hlsl:330-352` with:

```hlsl
// functions_water.fxh:45-52: cWaterInfoMap sampled with cLinearClampSampler (LINEAR/CLAMP,
// constants.fxh:353) through SAMPLETEXTURE2D_LOD = SampleLevel (defines.fxh:150). cWaterInfoCoord is
// the world->uv scale (1/session world size in the game: capture 1/2048, 1/2368 = 1/cTerrainSize.zw);
// here the map is the island's layer, so the same scale is 1/(footprint.zw - footprint.xy).
float4 WaterInfo(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	float2 size = max(waterFootprint.zw - waterFootprint.xy, 1e-3f);
	uint infoWidth, infoHeight;
	waterInfoTex.GetDimensions(infoWidth, infoHeight);
	float2 uv = (worldXZ - waterFootprint.xy) / size;
	float4 island = waterInfoTex.SampleLevel(waterClamp, uv, 0);   // linear + clamp, :51

	// Outside the island's layer the engine still has a cell: the session grid is pre-filled with
	// 0x0000ffff = (r,g,b,a) = (1,1,0,0) (0x141d18d70 fill at 0x141d18dd4; assign 0x141d7e7b0 at
	// 0x141d18e2e) and an island overwrites only the cells its layer mask marks (0x141dd9610, called
	// at 0x141d19126). The mask is not read yet, so this is the engine's background value.
	// Viewer rule: the ramp is one texel wide, because in the session grid the fill cell next to the
	// island's border cell is one texel away and the same bilinear filter blends them.
	float2 texel = uv * float2(infoWidth, infoHeight) - 0.5f;
	float2 edge = saturate(min(texel + 1.0f, float2(infoWidth, infoHeight) - texel));
	float inside = saturate(min(edge.x, edge.y));
	return lerp(float4(1.0f, 1.0f, 0.0f, 0.0f), island, inside);
}
```

and `Water.hlsl:354-362` with:

```hlsl
// functions_water.fxh:56-63 GetWaterFlow, same sampler and coordinate as GetWaterInfos.
float4 FlowData(float2 worldXZ)
{
	if (waterEdge.w < 0.5f)
	{
		return float4(0.0f, 0.0f, 0.0f, 0.0f);
	}
	float2 size = max(waterFootprint.zw - waterFootprint.xy, 1.0f);
	float2 uv = (worldXZ - waterFootprint.xy) / size;
	float4 island = waterFlowTex.SampleLevel(waterClamp, uv, 0);
	uint flowWidth, flowHeight;
	waterFlowTex.GetDimensions(flowWidth, flowHeight);
	float2 texel = uv * float2(flowWidth, flowHeight) - 0.5f;
	float2 edge = saturate(min(texel + 1.0f, float2(flowWidth, flowHeight) - texel));
	float inside = saturate(min(edge.x, edge.y));
	// Session fill 0x00ff7f7f = (rg,b,a) = (127,127,255,0)/255 (0x141d18d70 at 0x141d18ed3): flow
	// direction 0 (encoded *0.5+0.5), distance from the coast 1, unused 0.
	return lerp(float4(127.0f / 255.0f, 127.0f / 255.0f, 1.0f, 0.0f), island, inside);
}
```

No C# change needed: `waterFootprint` carries `(minX, minZ, maxX, maxZ)` and is uploaded (`WaterPass.cs:181-184`, `:327-330`); `s1` already linear+clamp (`WaterPass.cs:551`); textures `R8G8B8A8_UNorm` (`Dx12Viewer.Water.cs:479-485`), filter linearly.
Log claim to fix: `WaterSettings.cs:96` prints *"outside the WaterInfos footprint … there is no cWaterInfoMap cell, so … deep end of the r channel (1) with 0 for the coastal terms"* — false. Correct: "session grid pre-filled with (1,1,0,0) (`0x141d18d70`), islands write only masked cells (`0x141dd9610`)"; outside the island `g = 1`, `b = 0`, `a = 0`.

#### A13.5 What the grid actually is

| fact | evidence |
|---|---|
| island `WaterInfos` 384×384 cells over a 768 WS island = **2 WS/cell** | `water-islands-1800.csv` (`colony01_c_01`, `infosSize 384x384`), island grid 384 nodes × `UnitScale` 2 (`TerrainMesh.cs:200-207,249`) |
| engine session grid **also 2 WS/cell** | dims = terrain/2 (`0x141d18dab-0x141d18dbf`), `cWaterInfoCoord` = 1/session world size (9/9 captures) |
| island cells land **1:1**, world-aligned | blit `world = (i+0.5)·m00 + m01·(j+0.5) + t`, `cell = floor(world)/2` (`0x141d1913d-0x141d1917d`) |
| unclaimed cells keep the fill | per-cell gate `CALL 0x141dd9610` / `TEST AL,AL` / `JZ` (`0x141d19126-0x141d1912d`); predicate = 1-bit-per-cell mask on the layer object (`+0x2a0` width, `+0x2a4` height, `+0x2a8` row stride in dwords, `+0x2b0` bits; `BT EAX,ECX; SETC AL` at `0x141dd9690/0x141dd9693`; `MOV AL,0x1` when either dimension is 0 at `0x141dd969a`) |
| grid created and filled when session water is created, before islands composite | fill/resize `0x141d18d70` called from `0x141dbe800` (called from the render-interface create handlers `0x141c63848`, `0x141c63e76`); per-island composite `0x141d19000` called from `0x141dbe330` (`0x141dbe4dc`) and `0x141c65aad` |

Correct per-cell rule: "island data where the layer mask says so, `(1,1,0,0)` everywhere else". The footprint branch is a stand-in for the mask.

#### A13.6 The four channels and every live consumer

Sample `functions_water.fxh:51`; names `:47-50`. `r` after the two vertex adjustments is `waterDepth` in the pixel shader (`water_ocean.fx:240`).

| channel | name | live consumers |
|---|---|---|
| `r` | "Depth / wave-height (small/large wave-set choice)" | 5-tap average `water_ocean.fx:96-105`; visibility damp `:113`; underwater-height correction `:122-125`; FFT displacement blend `functions_water.fxh:79`, `:97`; normal scale `:269`; view/light depth ranges `:454-455`; `viewDepth`/`lightDepth`/`refractionLerpFac` `:501-504,521`; foam crest mix `water_physical_waves.fx:158-162`; transparency ramp `:680`; depth debug view `:794-802` |
| `g` | "Coast waves" | `water_physical_waves.fx:229` `coastDist = saturate(waterInfos.g * flowData.b)`, three travelling bands `:244-246` (`:244-248`) added to the simulated height `:253`; `g·b` → `beachDist` `:232`; debug view `water_ocean.fx:783`. The surface's own copy `water_ocean.fx:711-747` is inside `/* … */` (`/*` at 711, `*/` at 747) — dead. `g` reaches the surface only through the surf step's height and foam |
| `b` | "Beach vs cliffs on coast" | `water_ocean.fx:157` `shallowFac = lerp(1, saturate(0.25 + (PosWS.y − terrainHeight)·0.5), b)` damps FFT displacement on beaches (`:154-160`); `water_physical_waves.fx:70` `coastHeightFac = pow(1 − saturate(−terrainHeight/2), 6) · b` slows the sim on wide beaches; `:182` impact foam `· (1 − b)`; `:192` contact foam `· (1 − b)`; `water_ocean.fx:606` foam drift `· (2 + b)`; `:680` transparency `· (1 − b)·20`; `water_effects.fx:210,613` spray/foam emitter gates |
| `a` | "Static foam" | `water_ocean.fx:586` `isThereFoam = waterInfos.a` (gate for the foam block `:603`); `:654` painted-foam mix `· a·a`, `· a·2.5`; foam gate `water_effects.fx:210` |

#### A13.7 The background cell, exactly

`0x141d18d70`: `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`, then `CALL 0x141d7e7b0` at `0x141d18e2e` = `std::vector<uint32>::assign(n, value)` (fills with `*param_3` over `param_2` elements; body `0x141d7e7b0`). Little-endian `0x0000ffff` = bytes `FF FF 00 00` = **`(1, 1, 0, 0)`**: deep enough for the large-wave set, coast-wave weight 1, no beach, no painted foam.
Flow map, same function: `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`, `CALL 0x141d7e7b0` at `0x141d18f29` = bytes `7F 7F FF 00` = **`(127/255, 127/255, 1, 0)`**: flow direction 0 (`rg·2−1`), coast distance 1, unused 0.
Two methods agree: instruction bytes, and `functions_water.fxh:58-60` (`FlowDir X`, `FlowDir Z`, `Distance from the coast`, `Unused`) with `water_physical_waves.fx:174`'s comment `1 = deep sea, 0 = coastal area`. Ordering (fill first, islands over it) **INFERRED** from the blit's bound check (store needs `uVar3 < width`; 0-sized grid rejects every store — `0x141d19000` guard `if ((uVar3 < *(uint *)(param_1 + 8)) && …`) plus create-path call site `0x141dbe800`.

#### A13.8 The foam line at the shore

1. **Painted/static foam** from `a` — gated `:586`, mixed `:654`: `paintedFoam = |lerp(fine.b, lerp(fine.g, fine.r, animNoise), a·a) · a · 2.5 · animNoise2|²` over `cWaterFoamMap` at `PosWS2.xz · 0.18` (fine) and `· 0.7` (coarse) (`:596,617-618`), lit by `GetWaterFakeLightingColor(shadowFinal, nightFactor)` (`:621`), composited `:648,658`.
2. **Contact foam from the depth buffer** — no map; exists wherever terrain meets water, inside or outside any island grid: `water_physical_waves.fx:170-196` (`:168-196`) `delta = |sceneDepthVS − waterDepthVS|`; `delta < 1` adds impact foam `borderPS · |foamCrestsFFT|^1.5 · (1 − b)` (`:182`); `delta < 0.25` adds the contact strip `borderPS · (1 − b) · (0.33 + flowData.b·0.67) · 0.5 · (0.25 − delta)` (`:192`). Both into `wave.w`/`wave.z`, read by the surface as `physicalFoam`/`waveFoam` (`water_ocean.fx:322-323`), turned into `foam1`/`foam2` at `:633,:636`.

#### A13.9 The colour ramp at the shore

Shallow look is **not** a second surface colour; `cWaterColorShallow` is only the absorption exponent (`:444,517`). The surface is the deep colour; the shore is a *transparency* ramp into the refracted scene:

```hlsl
float3 waterColor = baseWaterColorDeep * (0.5 + nightFactor*0.5) * (0.55 + shadowFinal*0.45);  // :449
… waterColor.g *= 1.25 - 0.25*roughness;                                                       // :450
float viewDepthRange  = cWaterViewDepth  * (1.0 - 0.85*waterInfos.r);                          // :454
float lightDepthRange = cWaterLightDepth * (1.0 - 0.55*waterInfos.r);                          // :455
float viewDepth  = saturate((sceneDepthWS - waterDepthWS) / viewDepthRange);                   // :501
float lightDepth = saturate((refractionHeight / cLgtDirection.y) / lightDepthRange);           // :502
float3 absorption = pow(1 - lightDepth, max(0.01, 2 - baseWaterColorShallow*2) * baseAbsorption); // :517
waterColor.rgb = lerp(refractionColor.rgb, waterColor.rgb, |viewDepth|^0.2);                   // :504,521
float transparency = saturate((PosWS.y - scenePositionWS.y)
	* (2 + min(30, r*r*20 + (1 - b)*20)));                                                     // :680
waterColor.rgb = lerp(colorBuffer.rgb, waterColor.rgb, transparency);                          // :689
```

Ramp driven by bed distance (`sceneDepthWS − waterDepthWS`) and by `r`/`b` only through the two range factors and the 2…32 multiplier — a stepped `r`/`b` gives a stepped colour edge; bilinear sampling removes it.

#### A13.10 The deep ocean

| what | shipped value | evidence |
|---|---|---|
| grid background | `(1,1,0,0)` — deep, coast-wave weight 1, cliff, no foam | `0x141d18dd4` |
| flow background | `(0.498, 0.498, 1, 0)` — no current, far from coast | `0x141d18ed3` |
| wave set | `r = 1` selects the large set: `wavesSmall·(1 − depth·0.7) + wavesLarge·depth` → all large; past `PATCH_BLEND_END` 320 WS the three-octave perlin field | `functions_water.fxh:79,97`; `water_ocean.fx:135-151,251,268` |
| colour | `<WaterColorDeep>` × night × shadow, `.g` roughness term | `:443,449-450`; viewer reads it (`WaterSettings.cs`, `WaterPlane.Color`) |
| reflection / specular | sky-cube reflection (or the planar map when bound) + two sun lobes `pow 350` / `pow 4000` | `:366,427-429,528,668-673` |
| scattering | `ApplyScattering` after the blend | `:702` |

Viewer open sea: `openOcean` → `viewDepth = lightDepth = 1` → absorption 0 → colour = deep, transparency 1 (`Water.hlsl:402,503-507,662`), deep colour from the document (`:535`), specular `:646-655`, scatter `:665-681`. It must stop forcing the made-up grid value and return the engine's `(1,1,0,0)` (the shipped dword, not a substitution).

#### A13.11 Order of work and verification (not run — no build, no frame)

1. A13.4 shader change (bilinear + engine origin + `(1,1,0,0)` / `(127,127,255,0)` backgrounds). Removes rectangles and zeroed-`g` open sea.
2. Re-label the `water.opensea` log claim (`WaterSettings.cs:96`).
3. Read the island's **layer mask** and replace the footprint ramp — makes water *inside* the island rectangle correct; the only way to stop standing in for the session grid.
4. Port `b`'s displacement damping (`:157`, needs `SampleTerrainHeightMap` at the displaced position, `:154`) [ported in PG's vertex stage, A10.3/A10.4] and the surf step's contact foam (`water_physical_waves.fx:182,192`) — the missing "shore treatment"; neither needs the grid.

Verification:
- Data: dump `colony01_c_01`'s `rd3d.data`, compare payload zero cells vs mask bits. If every mask-rejected cell is `00 00 00 00` and every mask-kept cell is not, the A13.2 hypothesis is confirmed and step 3 is mandatory.
- Frame: `colony01_c_01` at the same camera as the 300 m shot, before/after. Acceptance: no straight cell edges in `r` (depth debug `water_ocean.fx:794-802` replicated, or a temporary `1 − r` output); footprint boundary a 2 m ramp, not a line.
- Gates: all-island render smoke must show the new `water.opensea` wording on every island and no new omission code (`python -I tools/omission_baseline.py compare …`).
- "The rectangles are gone" is a prediction from the sampled lines, not a measurement.

#### A13.12 Evidence ledger (CB)

Shipped shaders (`reference/shaders/1800/data/shaders/`):

| claim | file:line |
|---|---|
| `cWaterInfoMap` linear+clamp at `positionWS.xz * cWaterInfoCoord` | `include/functions_water.fxh:45-52` (sample `:51`) |
| channel meanings | `include/functions_water.fxh:47-50` |
| `cWaterFlowMap` same sampler/coordinate | `include/functions_water.fxh:56-63` (sample `:62`) |
| `SAMPLETEXTURE2D_LOD` = `SampleLevel`; `TEXELFETCH2D` = `Load` | `include/defines.fxh:150,160` |
| `cLinearClampSampler` = LINEAR / CLAMP | `include/constants.fxh:353` |
| `cWaterInfoCoord` is a `float2` in `cbWater` | `include/constants_water.fxh:16-24` |
| 5-tap depth average, `avgDist = 25`, `*0.2` | `fx/water_ocean.fx:96-105` |
| `b` → `shallowFac` | `fx/water_ocean.fx:154-160` |
| FFT displacement blend on depth | `include/functions_water.fxh:73-82` |
| normal scale by `r` | `fx/water_ocean.fx:269` |
| open-sea roughness gated by `flowData.b²` | `fx/water_ocean.fx:279` |
| deep/shallow/absorption base, deep colour | `fx/water_ocean.fx:443-450` |
| depth ranges from `r` | `fx/water_ocean.fx:454-455` |
| viewDepth / lightDepth / absorption / refraction lerp | `fx/water_ocean.fx:501-521` |
| reflection mix + sun lobes | `fx/water_ocean.fx:528,668-673` |
| foam: gate `a`, map 0.18/0.7, lighting, painted foam | `fx/water_ocean.fx:586-661` (`:586,596,606,617-621,654`) |
| transparency ramp and colour lerp | `fx/water_ocean.fx:680-689` |
| dead coast/beach-wave block | `fx/water_ocean.fx:711-747` |
| `g` → `coastDist`, three bands, added to height | `fx/water_physical_waves.fx:229,244-248,253` |
| `g·b` → `beachDist` | `fx/water_physical_waves.fx:232` |
| `b` → sim damping; `(1 − b)` → impact + contact foam | `fx/water_physical_waves.fx:70,182,192` |
| contact foam from depth (`delta < 1`, `< 0.25`) | `fx/water_physical_waves.fx:168-196` |
| `r` → crest-foam weight | `fx/water_physical_waves.fx:158-162` |
| ocean patch cascade (unbounded) | `fx/water_ocean.fx:83-86,129-151` |

Executable (`ghproj_anim`):

| claim | address |
|---|---|
| session grid dims = terrain/2 | `0x141d18d70`, `MOV EAX,[RDX+8]` / `CDQ` / `SUB` / `SAR EAX,0x1` at `0x141d18dab-0x141d18db1` (height `0x141d18dbe-0x141d18dc1`) |
| water-info fill `0x0000ffff` = (1,1,0,0) | `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`; `CALL 0x141d7e7b0` at `0x141d18e2e` |
| flow fill `0x00ff7f7f` = (127,127,255,0) | `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`; call at `0x141d18f29` |
| fill = `vector::assign(n, value)` | `0x141d7e7b0` (`*puVar6 = *param_3` over `param_2` elements) |
| texture `R8G8B8A8` (id 6), single mip, uploaded from CPU grid | `0x141d193b0`, `MOV dword [RSP+0x58],0x6` at `0x141d19444`, `MemcpyBytes` at `0x141d1956d` |
| texture name `SessionWater m_pWaterInfoTex` | string `0x1451f6610`, referenced at `0x141d19463` |
| island grid → session cell, +0.5, `floor(world)/2` | `0x141d19000`, `CVTTSS2SI` at `0x141d19171`, `SAR EAX,0x1` at `0x141d1917d` |
| per-cell mask gate | `CALL 0x141dd9610` / `TEST AL,AL` / `JZ 0x141d191b1` at `0x141d19126-0x141d1912d` |
| mask predicate | `0x141dd9610` (`0x141dd9610-0x141dd969c`) |
| grid created/filled from create path | `0x141dbe800` → `0x141d18d70` (`0x141dbe9db`); callers `0x141c63848`, `0x141c63e76` |
| per-island composite | `0x141dbe330` → `0x141d19000` (`0x141dbe4dc`); also `0x141c65aad` |

Viewer (`src/IslandEditor.Viewer/`, 2026-11-13):

| claim | file:line |
|---|---|
| point fetch + rectangle branch + `(1,0,0,0)` | `Shaders/Water.hlsl:330-352` (`Load` `:351`, branch `:338-348`) |
| flow map clamp-sampled, no background | `Shaders/Water.hlsl:354-362` |
| footprint `(0, 0, GridWorldX, GridWorldZ)` | `Passes/WaterPass.cs:181-184` |
| footprint uploaded in `waterFootprint` | `Passes/WaterPass.cs:327-330` |
| `s1` = linear + clamp | `Passes/WaterPass.cs:551` |
| info texture `R8G8B8A8_UNorm` | `Rendering/Dx12Viewer.Water.cs:483-485` |
| false log claim | `Environment/WaterSettings.cs:96` |
| our 5-tap average (matches `:96-105`) | `Shaders/Water.hlsl:410-419` |

---

### A14. Surface shading (`psWaterFFT`, `water_ocean.fx:230-832`)

#### A14.1 Water info and flow (vertex side)

`GetWaterInfos` = one texel of `cWaterInfoMap` at `positionWS.xz * cWaterInfoCoord` (`functions_water.fxh:45-52`), channels `:47-50`: `r` depth, `g` coast waves, `b` beach-vs-cliff, `a` static foam. `GetWaterFlow` = `cWaterFlowMap` at the same UV (`:56-63`): `rg` direction, `b` distance from coast, `a` unused.
Vertex shader averages depth over 5 taps at ±25 units (`water_ocean.fx:96-105`), multiplies by `(1 - blurredVisibility)` so buildings kill large waves (`:108-113`), re-derives depth from `cUnderwaterHeightMap.r` and blends back with the blurred island mask `.b` (`:117-125`). Session map and coordinate: A13.1, #9.

#### A14.2 Displacement and normals

```
uvCoords        = posLocal.xz * cUVScale + cUVOffset                        :129
displacement    = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)           :148
                = (small3D * 0.8 * (1 - depth*0.7) + large2D * depth) * cDisplacementScale
                                                                            functions_water.fxh:67-82
                (small 3D term ×0.8 at :76-77; corrected #17)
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

`roughnessNoise` needs the flow field and physical-wave turbulence (`:272-279`), so it is 0 without `PHYSICAL_WAVES_ENABLED`. Gradient map read with anisotropic `cAnisoWrapSampler` (`constants.fxh:358`, `MaxAnisotropy = 8`) — A8.8/A8.9.

#### A14.3 Reflection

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

- `cSkyRenderTarget` is a **cube** whose every texel is `ComputeSkyColor` of that direction — no clouds, no moon, no panorama (`sky.fx:100-105`). Clouds from `cCloudBoxSparse`/`cCloudBoxDense` (`functions_sky.fxh:34-42`), night sky from `cSkyBoxNight` (`functions_sky.fxh:57-62`).
- **Cube has 3 mips.** `roughness * 4.0` ∈ `[4, 9]`, so LOD always clamps to the last mip: a 16×16-per-face blur (shipped data, not a viewer choice). **UNVERIFIED (2026-11-14):** `[4, 9]`; lower bound holds (roughness ≥ 1); upper depends on `roughnessNoise` range — get it with PixelHistory/DebugPixel. Under either bound the LOD clamps to mip 2.

Planar reflection overrides it where the slope allows:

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

- UV terms (`WATER-REFLECTION-MATH.md` §5.2): `reflectionOffsetFactor = (1 - saturate(dist/256))·0.2 + pow(saturate(-dot(reflV,viewV)),8)·0.5` (`:355-360`); depth-driven slide `reflectionCoordOffset = float2(0, saturate(dot(cCamDirection.xz, n.xz)) * 0.5 * reflectionDepth)` (`:408`) — why `RT_REFLECTION_MAP_DEPTH` is not optional.
- `CROP(x) = x · cViewportCropFactor` (`WATER_COORDINATE_CROPPING = true`, `:31`); viewer's `(1,1)` is a no-op, must be **printed as a skipped engine step**.
- `cMtxViewProjUnmirrored`: "Same as `cMtxViewProj`, but not mirrored during the ocean reflection render pass" (`constants.fxh:235`). Mirrored camera, `y = 0.02` plane, oblique projection: A15.
- Old tree's error: see A19 item 4.

#### A14.4 Refraction, depth, absorption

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

- Opacity the old tree measured = `|viewDepth|^0.2` (`:504`) with `viewDepthRange = cWaterViewDepth * (1 - 0.85·info.r)` (`:454`); shipped value `moderate_01.xml:80` = 12.0 → `CAmbientSettings+0xb44`.
- `CalculateWaterCausticIntensity` (`functions_water.fxh:104-167`): 3×3 refracted rays, fixed light direction `normalize(float3(1, 0.07, 0))` (`:127`), `dot^600` lobe (`:156`), fades `50/(50+distance)` (`:161`) and `saturate(-terrainY)` (`:164`). Ported, instruction-identical — `EFFECTS.md` §10. Analytic, not `caustics.dds` (C15).

#### A14.5 Double-refracted light (crest glow)

`water_ocean.fx:530-582`: `scatterFactor` from wave height `saturate(y*0.25+0.25)` (`:550`), angle between camera→light plane and view (`:553`), `(1 - dot(L,n))^8` (`:556`), crests from `gradient.a` (`:561`), distance fade `100/(100+d)` (`:565`), ×`0.1+0.9·flow.b` (`:569`), ×`cDayNight.z*0.95+0.05` (`:572`), ×0.5 (`:575`), added as `float3(0.1, 0.8, 0.6)` (`:581`). Viewer port of `:534-578` (A11).

#### A14.6 Foam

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

`GetWaterFakeLightingColor` (`functions_water.fxh:199-207`) = `lerp(ambient*night, lerp(luma(total), total, 0.8), shadow*night)`, `ambient = cLgtAmbient*0.2`, `total = ambient + cLgtDiffuse` — warm sun-lit, never white. `cWaterFoamMap`: four foam patterns in four channels (`constants.fxh:299`); bound file `data/graphics/effects/water/foam01_0.dds` (BC7, 512×512, 10 mips; ocean ps t14, resource 1371) (#11, C14). `foam_0.dds` is not bound.

#### A14.7 Specular, transparency, aerial perspective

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

`ComputeScattering`/`ApplyScattering` = `functions_scattering.fxh:60-83`, `:99-128`. `GetWaterSunDirectionWS` = `functions_water.fxh:442-463` (fake fixed direction when `cLgtCamBoundActive`, else `-normalize(cLgtDirectionUncapped + cLgtDirection*0.5)`). `output.a = 1`: water writes **opaque**; transparency baked into colour at `:689`. Do not alpha-blend the surface.

#### A14.8 Horizon: geometry right, atmospheric terms not shipped values (measured 2026-11-13)

DX12 480×270, `colony01_l_06_river_01`, `--scene-time 100 --no-props`:
- Sea reaches the horizon: `WaterVS` (`src\IslandEditor.Viewer\Shaders\Water.hlsl:193-197`) centred the quad on the camera, scaled by `waterEdge.z` = camera far plane. [2026-11-13 state; PG 2026-11-14 replaced the quad by a patch cascade whose extent is still the far plane, A10.7.]
- Shipped water adds aerial perspective (`water_ocean.fx:702` `ApplyScattering` after foam, before `CompressLDR` `:831`); ours applied scattering only to the reflected sky (`ComputeSkyColorHelper`, `Water.hlsl:258-291`).
- Porting changed nothing: per-pixel `ComputeScattering` + `ApplyScattering` (lanes `[2].w` intensity, `[5].xyz` falloff, `[5].w` start, `[6].x` factor), A/B in island view and a 3000 m open-sea view, shader cache cleared per arm: **identical frames** (MD5 `FE7B70BB…`, `40C6FE72…`). Viewer reports `RO-ATMOSPHERE  atmosphere: cScatteringFactor - no producer of cbScattering+0x60 was located`; `cScatteringIntensity = (1 - state+0x7f0 * sky+0x138) * intensity`, `cScatteringStart/Factor = f(state+…)` are **INFERRED viewer values** (`SkyAtmosphere.Report.cs`). Change reverted.
- Consequence: horizon haze needs the real producers of `cbScattering+0x60` (`cScatteringFactor`), start and intensity — a Ghidra item on the ambient/atmosphere block. Until then the water's distance fade stays `RO-ATMOSPHERE`.
- Ghidra lead: `0x141c6e030` stores `CAmbientSettings+0x…` into the block; follow stores into the 28-dword region. **UNVERIFIED (2026-11-14):** that `0x141c6e030` stores into `cbScattering` (Ghidra; not capture evidence).

#### A14.9 Refraction colour, absorption, caustics — viewer, implemented 2026-11-12

The surface used to omit the refracted scene (deep colour × `refractionLerp`, no seabed). Shipped lerps *from the refracted colour* (`water_ocean.fx:505-521`), needing `cColorBufferCopy`.

| piece | shipped | viewer |
|---|---|---|
| `cColorBufferCopy` | opaque scene colour copy before water ("Copy Default" pass, `INVENTORY-1800` pass 43) | `_sceneColorCopy` (R16G16B16A16_FLOAT, client size), resolved from MSAA or copied each frame in `Dx12Viewer.Water.cs CopySceneColourForWater`, bound t57 |
| refraction offset | `:479-487`: `positionTS + normal.xz * reflectionOffsetFactor * 0.4 * saturate(water.y - scene.y)`, fallback when shifted sample is in front | ported; fallback compares against this pixel's depth (≡ `refractionDepth < PositionPS.z`) |
| absorption | `:517` `pow(1 - lightDepth, max(0.01, 2 - shallow*2) * <Absorption>)` | ported (was computed but unused) |
| caustics | `:509-513` + `functions_water.fxh:104-167` | `Shaders/WaterCaustics.hlsl`, spliced at compile time (DXC gets one string, `#include` cannot resolve); `AssemblyDiff`-identical (CAUSTICS-PORT.md) |
| strength | `cCausticsIntensity` = `<CausticsIntensity>` | read by `AmbientWater`/`WaterPlane`, uploaded as `waterPhysFlags.z`: 1.0 Moderate, 0.5 New World/Enbesa, 0.15 Arctic [O §10 (2026-11-13/14) still says `AmbientWater.cs` has no such member — conflict kept, A17] |
| composition | `waterColor = lerp(refractionColor*absorption + caustics, waterColor, refractionLerp)` then `lerp(·, reflection, fresnel*(0.6+0.4*shadow))` | same order; shore blend weight exactly `1 - transparency` |

- **`placeholder bound ... cColorBufferCopy` is an init-order line, not a live black refraction**
  (2026-11-29): the ocean/pass tables are allocated once at init, before the first
  `CopySceneColourForWater`; the per-frame table write (`PrepareShippedOceanTables` →
  `WriteOceanTables` → `WriteInlandDescriptor` case `cColorBufferCopy`) follows the copy. A diagnostic
  frame printed `copy=set view=set` at the draw. Do not read the omission as proof that the surface
  samples the 1x1 fallback; the copy itself was never the missing piece.
- `WaterPS`, `WaterVS`, `RiverPS` compile with `dxc -WX`, with and without MSAA substitutions. Frame at `--pitch 0.10 --distance 190` shows sandy seabed through turquoise water with sun dapple (previously flat blue).
- Caustics magnitude: `ISLAND_WATER_CAUSTIC_VIEW=1` (grey `CausticIntensity`): water mean 0.04 (linear), peak 0.6, p95 0.08. `ISLAND_NO_WATER_CAUSTICS=1` A/B changes water mean by 0.02-0.06 of 255. Reason: 3x3 taps 0.25 m apart (`k * m`), sub-pixel at 190 m, so pow-600 lobes all hit or none. Near-field highlight; no constant changed. **Not verified:** close camera over the shelf vs the game's frame.

---

### A15. Planar reflection

#### A15.1 What starts it, what it draws

`rd3d::CRenderEngine::DefineRenderPassIO` registrar: `FUN_141c389b0 → FUN_141c3d9f0(engine, passIndex, stage, callback, name)`, storing `{stage, callback, name}` into a per-pass vector (`0x141c3daf4 MOV RCX,[RDI+R15*8+0x230]`, `0x141c3daff CALL [RAX+0x80]`, `0x141c3db0a MOV [RAX+8],RBX`).
Five reflection registrations (`0x141c38cc9…0x141c38d69`). `RSI = 0` (shadow-cascade loop ends `0x141c38cbf SUB RSI,0x1` / `JNZ`), so `LEA EDX,[RSI+0x8]` = **pass index 8**:

| stage (`R8B`) | name | callback (`R9`) | instruction |
|---|---|---|---|
| 0 (`XOR R8D,R8D` @ `0x141c38cd0`) | `Model Reflection` `0x1451e3f60` | `0x141c394e0` | `0x141c38ce5 CALL 0x141c3d9f0` |
| 2 (`MOV R8B,0x2` @ `0x141c38cf1`) | `Prop Reflection` `0x1451e3f50` | `0x141c394f0` (thunk → `0x141f07c40`) | `0x141c38d06 CALL` |
| 1 (`MOV R8B,0x1` @ `0x141c38d12`) | `Terrain Reflection` `0x1451e3f90` | `0x141c39500` = `TerrainReflectionPassCallback` | `0x141c38d27 CALL` |
| 5 (`MOV R8B,0x5` @ `0x141c38d33`) | `Cloth Reflection` `0x1451e3f78` | `0x141c39530` | `0x141c38d48 CALL` |
| 10 (`MOV R8B,0xa` @ `0x141c38d54`) | `Particle Reflection` `0x1451e3fc0` | `0x141c39540` (`XOR EDX,EDX` / `JMP 0x141edfa10`) | `0x141c38d69 CALL` |

`stage` = content selector, not order (same numbers on shadow passes: `Terrain Shadow` 1, `Props Shadow` 2, `Cloth Shadow` 5, `Particle` 10): 0=model, 1=terrain, 2=prop, 4=decal, 5=cloth, 10=particle, 0x10=ghost, 0x12=physics.
Pass execution `0x141c42170` (`ExecutePassList`) walks `frame+0x10…+0x18`; per pass `view->vtable[0x248](view, passIndex)`, `pass->vtable[0x28]()`, then every callback whose stage reports "needed" (`0x141c422bb MOV RCX,[R8+RAX*8+0x230]`, `0x141c422cb CALL [RAX+8]`, `0x141c422ce TEST AL,AL`).

> Correction recorded: `0x141c394d0` (pushes state, viewport from target `+0x50/+0x54`, draws props, pops) was first taken as prop reflection. Registration falsifies it: stage 2, name `0x1451e3f30` = **Props Shadow**. Prop *Reflection* = `0x141c394f0` (thunk → `0x141f07c40`).

No separate "begin reflection" sets the target; the *technique* does: `terrain.fxh:2284 technique TerrainReflectionSimple { RenderTarget[0] = RTT_REFLECTION; … }`, `terrain.fxh:2308 TerrainReflectionDetailed`, same in `model_pbr.fx:243-244`, `model_lowpoly.fx:230-231`, `model_vertex_anim.fx:663-664`, `model_water.fx:800-801`, `cloth.fx:1052`, `particle.fx:1184-1186/1223-1225`. `RTT_REFLECTION` is a name in the texture-group enum: `0x145f04b80[17] → 0x1451e4d48 "RTT_REFLECTION"`, `[26] → 0x1451e4e28 "RTT_WATER_REFLECTION"`.

```
TerrainReflectionPassCallback (0x141c39500):
  0x141c39506  MOV EDX,0x3      ; scene group 3
  0x141c3950e  LEA R8D,[RDX+0x4] ; -> 7  (technique index 7)
  0x141c39512  CALL 0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 3, 7)
  0x141c39517  MOV EDX,0x4      ; scene group 4
  0x141c3951f  LEA R8D,[RDX+0x4] ; -> 8  (technique index 8)
  0x141c39528  JMP  0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 4, 8)
```

Technique 7/8 = `TerrainReflectionSimple`/`Detailed` **INFERRED** from `terrain.fxh` order (0 `TerrainDefault`, 1 `…Simple`, 2 `…Detailed`, 3 `TerrainShadow`, 4 `…ShadowDetailed`, 5 `TerrainNormalsDepth`, 6 `…Detailed`, 7 `TerrainReflectionSimple`, 8 `TerrainReflectionDetailed`). Capture corroborates: no hull/domain stage in reflection draws → only *Simple*. Frame 100367 (CONFIRMED, `draws.jsonl`): 109 draws, events 16115…16656, targets 774 + depth 775, all Vertex `ResourceId::1677` / Pixel `1734`; main pass at 16710 uses 1677 / 1703 (hull) / 1704 (domain) / 1705 (pixel). Same terrain geometry, one technique lower, different targets. Pass content list: model → prop → terrain → cloth → particle; frame content: terrain only (#6).

#### A15.2 Mirrored camera — `view ← view · (I − 2nnᵀ)`

`FUN_141c78f00` = camera constructor: `0x141c78f21 LEA RAX,[0x1451f1958]` (vtable), `0x141c78f28 MOV [RCX],RAX`; `+0x134 = 0x3f490fdb` (π/4, fov), `+0x138 = 0x3f000000` (0.5, near), `+0x13c = 0x447a0000` (1000, far), `+0x140 = 0x3faaaaab` (4:3, aspect) and:

```
+0x6d8  byte  flags          ctored as  & 0xf8        (bit0 = mirror, bit1 = needs-update, bit2 = …)
+0x6dc  vec4  mirror plane   (0, 1, 0, 0)             (world +Y plane at height 0 by default)
```

`FUN_141c79520` = position/look-at setter: three `vec3`s into `+0x08/+0x14/+0x20`, normalises `+0x30`, `*(byte*)(param_1+0x6d8) |= 6`.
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

`view ← view · M`, `M = I − 2nnᵀ` about camera-space plane `n·p = d`: applied to the **view only**; geometry, world matrices, `cbTerrainRenderParams` untouched. `FUN_141e4ddd0` (`cbCamera` packer) negates `cCamPosition.y` and `cCamLookAt.y`: `uStack_884 = (uint)uStack_918._4_4_ ^ 0x80000000`, `uStack_874 = (uint)fStack_908 ^ 0x80000000`, `uStack_864 = (uint)uStack_918._4_4_` (the last is bug 1 below).

**Plane `y = 0.02`, not `y = 0`** (CONFIRMED-2; supersedes "exactly `y = 0`"). Row-vector layout:

```
R(h) = [ 1  0  0  0 ]   [ 0 -1  0  0 ]   [ 0  0  1  0 ]   [ 0 2h  0  1 ]      V_refl = R(h) · V_main
```

Measured (100367, main 16710, reflection 16115): `V_main.row1 = (0, 0.9780294, -0.2084669, 0)`, `V_refl.row1 = (0, -0.9780294, 0.2084669, 0)`; `R(0.02)·V_main` vs captured `max |diff| = 3.8e-05` (rows 0-2 exact, row 3 at float32 print noise).

| frame | `Δ row3.y` | `h = Δ/(2·V[1][1])` |
|---|---|---|
| 100367 | +0.0391235 | **0.02000119** |
| 125265 | +0.0399017 | **0.01999980** |
| m01_18345 | +0.0386968 | **0.01999471** |

`up` is **mirrored**: a look-at rebuilt from mirrored eye/look-at with `up = (0,1,0)` gives `row1 = (-0.0203, +0.9780, -0.2075)`, `det = +1`, `max|diff| = 1.0e3` (row 3) / 1.96 (row 1). `R(0.02)·V_main` is the only exact form (`det = -1`). `V_main · P_main` reproduces captured `cMtxViewProj` (max diff 4e-7), `V_refl · P_oblique` the reflection's (7.3e-05).

Two engine bugs, both to be reproduced (not "fixed"):
1. **`cCamDirection.y` is garbage in the reflection pass** — packed as `+eye.y`: `cCamDirection = (0.095324, 42.6019974, 0.9733729, 1)` vs main `(0.095324, -0.2084669, 0.9733729, 1)`. Do not use `cCamDirection` in the reflection run (water not drawn there).
2. **`cCamPosition` and the view disagree by `2h`**: `cCamPosition.y = −42.6019974` exact negation; `cMtxViewInv` translation `−42.5619812 = −42.6019974 + 0.04`. A view vector from `cCamPosition` in that pass is wrong by 0.04.

Mirror camera, not mirrored geometry: `(x,−y,z)·VP ≡ (x,y,z)·(M·VP)` is identical either way, so the capture decides — `cbTerrainRenderParams` (all 11 members, incl. `cTrnIslandMatrix0`) **byte-identical** between the two draws. No mirror matrix literal in the image: 64-byte `diag(1,-1,1,1)` and 48-byte `diag(1,-1,1)` occur **0 times** in 430 MB; float run `(1,0,-1,0)` twice (`0x14550dbc8`, `0x14550dc10`), both in the sorted float pool. Computed.

Port recipe (step 1):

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

`cMtxViewUnmirrored = V`; `cMtxViewProjUnmirrored = V · P_oblique`; the water side uses the **main** camera's `cMtxViewProjTex` (water draws bind the main `cbCamera`).

#### A15.3 Oblique near plane

`FUN_141c6d430(out, projParams, width, height, outSecond, outAspect)` builds the base projection, called from `Update` at `0x141c7a1ae` (`out = [RSP+0x54]`, `projParams = camera+0x130`, `outSecond = camera+0x390` (`0x141c7a173`), `outAspect = camera+0x140`). Non-orthographic path (`param_2[0] & 4 == 0`):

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

Rest = static zero block `0x1462da274…0x1462da2ac` (15 × 0.0, 1.0 at `0x1462da2ac`). Captured main `cMtxProj` **is** `outSecond` — `(2.0324605,0,0,0, 0,3.6132631,0,0, 0,0,1,1, 0,0,-0.5,0)` — so the **infinite-far** variant reaches the cbuffer and `ndc.z = 1 − near/z` (why `cProjDesc.y = 750` never shows in depth).
Reflection projection replaces flat indices **`{2, 6, 10, 14}`** (Lengyel third column), `clip.w` still `z_cam`:

| frame | `P[0][2]` | `P[1][2]` | `P[2][2]` | `P[3][2]` | `P[2][3]` | `P[3][3]` |
|---|---|---|---|---|---|---|
| 100367 | 0 | **−0.9783581** | **+0.2084579** | **−42.5861282** | 1.0 | 0 |
| 125265 | 0 | **−0.9973203** | **−0.0699005** | **−28.3389359** | 1.0 | 0 |
| m01_18345 | 0 | **−0.9676709** | **+0.2522469** | **−30.252346** | 1.0 | 0 |

```
P[2] = 0 ; P[6] = n_cam.y ; P[10] = n_cam.z + 1 - 1 ; P[14] = d_cam
      with   n_cam·p_cam = d_cam   ≡   y_world = 0.02
```

Verification (100367): exact plane through `V_refl⁻¹` `(0, -0.9780294, +0.2084669, -42.5819812)`; captured `(0, -0.9783581, +0.2084579, -42.5861282)` — relative deviation 3.4e-4 (y), 9.1e-6 (z), 9.7e-5 (w). Form confirmed, plane is `y = 0.02`; the 3.4e-4 means the engine computes the plane by a second path. Port: compute the plane exactly from `(0,1,0,0.02)` and its own view (~3e-4 in `clip.z`, below one 16-bit depth step).
Semantics (`ndc.z` via `V_refl`): `y = 0.02` → 0; `y = 0.50` → +0.0045; `y = 1.00` → +0.109; `z_cam = 5000` → +0.200 (asymptote `P[2][2] = 0.2085`); below the plane → **negative**, clipped. Reflection depth compressed into `ndc.z ∈ [0, 0.21]`, **not interchangeable** with main depth; **the oblique projection is the reflection clip** — no separate clip-plane state.

```csharp
// P = the camera's infinite-far projection exactly as FUN_141c6d430 builds it
// n_cam,d_cam = world plane (0,1,0,-0.02) in camera space of the MIRRORED view
P_oblique = P;
P_oblique.M02 = 0f;  P_oblique.M12 = n_cam.y;  P_oblique.M22 = n_cam.z;  P_oblique.M32 = d_cam;
// M23 and M33 stay (1, 0)
```

Assert: `ndc.z(y_world = 0.02) ≈ 0`, `max|P_oblique − captured| < 1e-3` for 100367.

#### A15.4 Culling and winding

```
terrain.fxh:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
terrain.fxh:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
terrain.fxh:2296      SetStateBlock(sbTerrainReflectionCW,  0);
terrain.fxh:2297      SetStateBlock(sbTerrainReflectionCCW, 1);
                                         (identical pair at :2321-2322 in TerrainReflectionDetailed)
```

`CullMode` is a real `.fxo` state-block keyword: parser `FUN_141ce2c30` inserts it (`0x141ce3187 LEA` of `0x1451ecf38 "CullMode"`, with `ZEnable`/`ZFunc`/…). Every terrain technique sets **two** slots (`:2116-2117`, `:2153-2154`, `:2178-2179`, `:2206-2207`, `:2228-2229`, `:2252-2253`, `:2274-2275`, `:2296-2297`, `:2321-2322`). Default `sbTerrain` (`:1984`) has no `CullMode`; `sbTerrainCW` (`:2004`) adds `CullMode = CW`.

```
main / shadow / normals depth :  slot 0 = <Block>,    slot 1 = <Block>CW      (:2116-2117, …)
reflection                   :  slot 0 = <Block>CW,  slot 1 = <Block>CCW     (:2296-2297, :2321-2322)
```

Reflection techniques are the only ones with slot 0 explicit `CW`, slot 1 explicit `CCW` — sides **swapped**, as a determinant `−1` view needs. Port: keep geometry, IBs, `cbTerrainRenderParams`; **flip the cull side** (toggle `FrontCounterClockwise`, or swap `CULL_MODE_BACK` ⟷ `_FRONT`); do not disable culling. Depth = main pass's, `LESS_EQUAL` + writes, oblique range. *Not measured:* concrete `D3D12_CULL_MODE` in the captured list (`draws.jsonl` lacks rasteriser state; needs a RenderDoc replay of the 2.4 GB capture, `tools\rdc\rd_dump_draw.py`, not run).

#### A15.5 `cScreenReflectEnabled` / `cScreenReflectResFactor`

Written into `cbPerFrame` by `PackPerFrameConstants` (`0x141e680dd…0x141e6811b`):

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

Only proven exe consumer of the factor is the cbuffer field (SSR shaders read it). **It does not size the planar map.** Measured (100367):

| target | size | = back buffer × |
|---|---|---|
| `616` / `617` (main colour + depth) | 3840×2160 | 1.0 |
| `2D Render Target 774` (`RT_REFLECTION_MAP_COLOR`) | 3840×2160 | **1.0** |
| `2D Depth Target 775` | 3840×2160 | 1.0 |
| `2D Render Target 776` (`RT_REFLECTION_MAP_TEMP`) | 3840×2160 | 1.0 |
| `417–422` (`cScreenReflectMap` 421, `…NormalMap` 418, post chain) | 1920×1080 | **0.5** |

`cbPerFrame.cBackBufferSize = (3840, 2160)`, `cScreenReflectEnabled = 1.0`, `cScreenReflectResFactor = 0.5`, `cScreenReflectFrameCounter = 100367`. Code multiplying the factor into SSR sizes: **UNKNOWN**.

#### A15.6 The blur, and where its result goes

`water_reflection.fx` loaded at `0x141ec4d9e LEA RDX,[0x14520dfc0]` into the technique set at `waterRenderer+0x80` (`FindTechniqueSetByName`, `0x141ec4c30`).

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

`cMipMapLevel` is a **root constant** (`water_reflection.fx:9-12`, `root_constant12 cbuffer cbWaterReflection { float cMipMapLevel; }`) — why string `cbWaterReflection` (`0x145200bb0`) has **zero** references in the exe: the engine writes root 32-bit constant **slot 12**. Capture: `cbWaterReflection` = `ResourceId::1551`, offset **0** in both blur draws (vs `cbPerFrame` at offset 219283456 in a ~209 MB ring).
Measured: `DrawInstanced`, **6 indices**, 1 instance, no depth, target 776, VS `ResourceId::1552` / PS `1553`, two draws (16669, 16681). `cMipMapLevel` **0.0 then 1.0** in all eight frames that run the pass (`ANNO1800-WATER-CAPTURES.md` §E5.1 — corrects the "single binding, mip 0" record). Each result `CopyTextureRegion`'d into **774 mips 1 and 2** (#7). Blur input is 774 itself. [AN §7 (2026-11-12) "`cbWaterReflection` `cMipMapLevel` 0 (three mips, cropped to water)" — **superseded**.]

10 taps and alpha rule, verbatim (`water_reflection.fx:50-92`; also cited `:44-93`):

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

RGB = mean of taps with alpha ≥ 0.001 (empty taps excluded from the divisor), A = plain mean over 10. **No hidden constant:** `0.001f` occurs 8 times as a float; a scan of every RIP-relative float-load encoding (`F3 0F 10`, `F2 0F 10`, `0F 28`, `66 0F 6F`, `C5 FA 10`, `C5 F8 28`, `mod=00 rm=101`) over all executable sections resolves readers for only one (`0x14550d460`, 42 sites), none in the functions examined (`0x141d1a460`, `0x141d1a1b0`, `0x141d1aa10`, `0x141d1b850`, `0x141ec3b70`, `0x141ec4c30`, `0x141c39500`, `0x141de4c10`). The `0.001`, 10 taps, 2-texel shift, `+0.0001`, `/10` are shader-side only.

Targets created by the water renderer's init/resize `FUN_141ec2550` (called from `0x141ec258e`; resize path `0x141ec5521`); creator `FUN_141ec3b70`:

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

`mip count = 3` confirmed twice (`0x141ec3d44`/`0x141ec3d73` and capture). Format enums (`8`, `0x1b`, `2`)
are now decoded through `0x1451f5920`: `8` → DXGI 29 `R8G8B8A8_UNORM_SRGB`, `0x1b` → DXGI 10
`R16G16B16A16_FLOAT`, `2` → DXGI 45 `D24_UNORM_S8_UINT`; which of the pair a slice uses is the quality
selection, the formats themselves are no longer open. `RT_WATER_PARTICLES_MAP_*` created by the same
function for water spray. The particle group (RTT 15) is separate: `uStack_1d0 = 0x1d` (29 =
`R32G32B32A32F`), 96×96, three slices, gated by `settings+0xf4`; the capture's three R32G32B32A32F targets
are these maps.

#### A15.7 Port checklist

| # | item | assert |
|---|---|---|
| 1 | mirrored view | `V_mirror = R(0.02)·V_main`; `V_mirror.row1 == -V_main.row1`; `det = -1`; `V_mirror.row3 == V_main.row3 + 0.04·V_main.row1` |
| 2 | eye fields | `cbCamera.cCamPosition.y == -eye.y` exactly; `cCamLookAt.y == -lookAt.y`; **`cCamDirection` not used** |
| 3 | `Unmirrored` | `cMtxViewUnmirrored = V_main`; `cMtxViewProjUnmirrored = V_main · P_oblique` |
| 4 | oblique projection | `P[2]=0, P[6]=n_cam.y, P[10]=n_cam.z, P[14]=d_cam`, `P[7]=0, P[11]=1, P[15]=0`; `ndc.z(y=0.02)=0`, `ndc.z(∞)=0.2085` |
| 5 | clip | **no** separate clip plane; `ndc.z < 0` below `y = 0.02` clips |
| 6 | cull | cull side swapped; depth `LESS_EQUAL` + write |
| 7 | content / order | model → prop → terrain(3/7, then 4/8) → cloth → particle into the reflection targets; only terrain drew in every capture |
| 8 | blur | 10 taps + 2-texel shift + `alpha ≥ 0.001` RGB mean, `A/10`; `cMipMapLevel` 0.0 then 1.0; results into colour mips 1-2 |
| 9 | water | A14.3 verbatim, `DecompressLDR` matched to the terrain PS's compress flag, crop factor printed |
| 10 | print | mirror height `0.02` (engine value, not data), the `cCamDirection` bug, the `0.04` inconsistency, `RenderOmission` for anything missing |

Acceptance: low camera shows the island mirrored, shrinking with distance and breaking up on wave slopes; `ISLAND_NO_WATER_REFLECTION=1` removes exactly that; frame diff confined to water. Reproducing the mesh but not these ten assertions is not a port.

---

### A16. Weather

- Ships: ambients `data/config/engine/ambientsettings/local/moderate_01_uncle_rain.xml`, `…_rain_heavy.xml`, `…_jailer_fog.xml`, `fpp_storm_test.xml`; textures `effects/environment/rainstreak.dds`, `rainsplash.dds`, `rainsplash2_bump.dds`, `fog_*.dds`; `effects/clouds/weather*.dds`; pass `"CloudLayer/Rain/Snow"` (transparent phase, `ENGINE-ATMOSPHERE-IMPL.md:406`); snow via `posteffect_snowdrift.fx`, `functions_snow.fxh`, `terrain_arctic.fx`, `effects/water/snow.cfg`.
- Ocean reads: `ApplyRainRipples` (`RAIN_RIPPLES_ENABLED`, quality tier > 1; `water_ocean.fx:335` → `functions_water.fxh:267-269`, three taps of `cWaterRippleBumpMap`) and `cSkyCloudDensity` / cloud boxes (A14.3).
- Wind is live state: `cWindDirection`/`cWindStrength` filled from weather object `_DAT_1462bc7c8` (`FUN_141e73650` ctor: initial `(1,0)` / `0.0`), animated by `<WeatherFeature><Wind>` (`ChangeInterval 900000` ms ± `300000`, `BlendInterval 120000`, `MaxDirectionChange 90`) and `<RealWindFeature>` (`RealWindEnabled 0`, `WindLow 0.5`, `WindLull 1`, `WindMax 1.2`). Do not merge the two wind strengths: `cWindStrength` (cbPerFrame `+0x100`, live) vs `cWaveWindSpeed` (`cbHeightMapInit`). O §9 adds "ambient `<WindStrength>` = 1.111" as `cWaveWindSpeed`'s source — **[superseded by #13: `cWaveWindSpeed = WaveSize`]**.
- Measured: `cWindDirection` changes between frames in one region (`-0.9389989 0.3439203` in three caribic frames, `-0.3835107 -0.9235364` in a fourth), `cWindStrength` 0.9292827…1.2841766.
- `cWetness`/`cSOIntensity` **not** sampled by any water shader (six water effects + both includes → 0 hits). Which ambient the game applies for rain/fog: **NOT FOUND**; the four `local/` files are the only weather-named ambients. Detail: `DATA.md` §8.

---

### A17. The viewer change (O §10 plan)

State at the time of the correction: `WaterPS` returned `pow(deepColor, 1/2.2)`, alpha 1, over a two-triangle quad at `y = 0` (`src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs:113-126`, `:601-618`, `:1306-1315`), coloured from `<Water><WaterColorDeep>` only (`src\IslandEditor.Viewer\Environment\Water.cs:46-58`). Backbuffer **`B8G8R8A8_UNorm`** (non-sRGB) — `Dx12Viewer.cs:818`, `:840`; `ENGINE-WATER-IMPL.md` §12.1 corrects `R8G8B8A8` — gamma in-shader. Since 2026-11-12 a real sea pass exists (`Shaders/Water.hlsl`, `Passes/WaterPass.cs`, `Rendering/Dx12Viewer.Water.cs`): one camera-centred quad, ambient `<Water>` colours, `WaterInfos` at t40, both BC6H volumes at `cWaveTime`, surf maps, scattering sky along the reflected view (`EFFECTS.md` §11 rows). [2026-11-14: patch cascade replaces the quad, A10.]

**A. Data to read**
1. `WaterInfos`, `WaterFlow` from `rd3d.data` (schema `…Rd3d.xml:76-81`). 4 channels = byte reinterpretation (#10); no `RenderOmission` needed for the channels.
2. Whole `<Water>` block: `ViewDepth`, `LightDepth`, `Absorption`, `CausticsIntensity`, `WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed` (`moderate_01.xml:75-91`, plus `WindStrength` from the root at `:74`). `AmbientSettings.cs:78-81` parses four; extend that record instead of the duplicate regex in `Water.cs`. **`<CausticsIntensity>` not parsed** (`AmbientWater.cs` has no such member; exe name string `0x1451e8ca8`). [AN §8 (2026-11-12) says it is now read by `AmbientWater`/`WaterPlane` → `waterPhysFlags.z`; conflict kept, A20.5.]
3. Sky cube inputs: `cScatteringZenithColor`, `cScatteringHorizonColor`, `cScatteringSunColor`, `cScattering*` falloffs from `<Atmosphere>` (`constants_scattering.fxh:17-33`).

**B. Passes to add, in order**

| # | pass | replaces | evidence |
|---:|---|---|---|
| 1 | opaque colour + depth copy | — | `defaultColorCopy` / `defaultDepthCopy` read by water (`water_ocean.fx:469,488,686`) |
| 2 | sky cube: 6-slice, 64×64, 3 mips, RGBA16F, `ComputeSkyColor` per direction (capture draws 5 faces) | the ambient panorama sample | `sky.fx:268-283`, `:100-105`; `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4304` |
| 3 | planar reflection: A15 in full — mirror about `y = 0.02`, oblique near plane, cull swapped, **only terrain** in captures, RGBA16F colour + D32FS8 depth **full res**, 3 mips; two blur draws into TEMP, copied into colour mips 1-2; ocean samples **774** | "terrain only, 1 mip, 10-tap inline" pass | `constants.fxh:235`; `water_reflection.fx:44-93`, `:106-118`; events 16669/16673/16681/16685 (#6/#7) |
| 4 | FFT: A7 — 512² spectrum + radix-8 + wrap-up → 2D large-wave map and gradients, + 5 mip dispatches per map; **3D small-wave maps are shipped** | — | `water_ocean.fx:1032-1212`; t5/t6 = 1372/1352 |
| 5 | surface: CPU quadtree of 8/16/32/64/128 m patches on one 129×129 VB (161 direct 1-instance draws; dry culled), `cOceanPatchLength = 4096`, perlin-blended beyond `PATCH_BLEND_END = 320`, displaced in the VS | the flat quad | `water_ocean.fx:83-226`; `cbOceanFFTPerCall` of 161/163/315 draws (#3/#16; previously camera-centred grid with `cOceanPatchLength = WaveSize 800`) |
| 6 | water pixel shader: A14 in order | `WaterPS` | `water_ocean.fx:230-832` |

**C. Things that will bite**
- 2-unit stair-steps are the mask, not the mesh: keep the shipped **2 m per cell** (64×64 only at 128 m); a smoother coast is a labelled viewer deviation; do not resample the terrain (#9). [CB/A13: the steps come from point-sampling; bilinear sampling of the same grid is the engine's own behaviour.]
- Fresnel drives almost everything: `fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)` — near-vertical mostly refraction, grazing mostly reflection. Old tree's brown streaks vanished with `fresnelFactor` forced to 0; with the real cube and the `min(0.9, …)` cap they should not appear — check the cube's content first.
- 3 mips on sky cube and reflection colour (774). LOD `roughness*4` ∈ `[4, 9]` on a 3-mip cube clamps to mip 2; reproduce that.
- `CompressLDR` is a no-op only when `HDR_ENABLED`; with an LDR main target multiply sampled colour copies by 4 (`functions.fxh:96-101`). **UNVERIFIED (2026-11-14):** the ×4 and HDR no-op (main target 616 RGBA16F; check `HDR_ENABLED` in captured `psWaterFFT` DXBC, ×4 / ×0.25).
- `output.a = 1` (`:692`): opaque; no alpha blending.
- Reflection depth ≠ main depth: `ndc.z ∈ [0, 0.21]`, `cProjDesc` unchanged (`near 0.5 / far 750 / fov 0.54 / aspect 1.7778`), so reusing the main matrix cannot reproduce the crop at `:407-409`.

**D. What stays an omission**
Every value neither in island/session data nor among the captured constants is printed `RenderOmission` each run. No longer omissions: `cUVScale 0.0625`, `cUVOffset 1/1024`, `cGridLen 0.125`, `cDisplacementScale 1/256`, `cTexelLengthX2 16`, `cPerlinAmplitude (35,39,46)`, `cPerlinOctave (0.45,0.23,1.09)`, `cPerlinGradient (2,2.2,2.6)`, `cPerlinSize 2.6`, `cWaterQuality 1.0`, `cParticleMapSettings (96,96,9216,0.0104167)` (15 frames), water-info channels. Remaining: missing island `WaterInfos` block, `cWaterQuality` (no producer), `cPropBlurredVisibilityTex` (class 9, no input list), `cWaveHeightsFFT` (no consumer in this program), any constant outside the captured set. (corrected 2026-11-14)

---

### A18. Inland water, rivers, waterfalls (non-ocean facts carried from AN and PG)

#### A18.1 Inland water geometry and colour (AN §1.6)

- Surface: placed `BezierPath` splines (`River`/`Lake`/`CoastLine`), 536 / 6 / 369 across the population, per-spline `WaterColor` (17 distinct ARGB values; **515 of 536** rivers carry one).
- Shader colour: `cbInlandWater.cInlandWaterColor` measured **`0.0705882 0.6039216 0.6980392`** = palette entry **RGBA(18,154,178)** carried by 165 rivers — the placed river's own `WaterColor`, unmodified (byte-valued).
- Same block: turbidity `0.5`, height offset `0.0`, flags `0/1/3`, cluster-flow texture **251 × 477** at origin `1715 1865` (reciprocal sizes `1/251`, `1/477`).
- 21 rivers on 11 islands carry **no** `WaterColor`; engine fallback not established.

#### A18.2 Waterfalls (AN §1.7)

- Placement: 4,765 effect objects on 100 islands (`waterfall [VisualObject]` 3,093, plus `Spot_Waterfall_*` audio spots) — `water-splines-1800.csv.waterfalls.csv`.
- Effect documents: `data/graphics/effects/water/waterfall_01.cfg` (+ `_01_bttm`, `_02_bttm`, `_03_bttm`), `animated/waterfall_01.cfg`, `animated/water_flow_plane.cfg`, `.rdp` streams under `effects/particles/water/waterfall/` (14 files: falling/middle/top/hit/stream).
- Textures: `waterfall_diff`, `waterfall_flowmap`, `waterfall_flowmap02`, `waterfall_foam`, `waterfall_mask`, `waterplane_mask` — mip chain 0..4 (`_0.dds` 349,700 B down to `_4.dds` 1,540 B), a flow map scrolled by time.
- Mesh: `effects/water/waterfall_01.rdm` (1,748 B), `waterfall_foam_01.rdm` (1,272 B), `fallin_water_plane.rdm` (1,039 B).
- Viewer (corrected 2026-11-13): particle side implemented, mesh side not. `WaterfallScene.Load` resolves the GUID through every `assets.xml` to a `.cfg` and each emitter to its `.rdp`, applying placement `Position`/`Direction`/`Scale` and emitter `Offset`/`Rotation`/`TransformScale`/`Colour`/`Alpha`/`TimeScale` (`Water/WaterfallScene.cs:63-195`). `WaterfallTextures.Build` bakes five textures per distinct `.rdp` (`Water/WaterfallTextures.cs:59-159`): column = frame, row = particle, `(c − start) mod FrameCount`, colour and scale zeroed outside the life, position normalised **`(world − Center) / Extent`** → 0..1 (`:107-116`), decoded `(sample*2 − 1) * Extent + Center` (`Shaders/Waterfall.hlsl:72`; shipped rule `functions_particle.fxh:601-608`). Rotation = half-angle quaternion (`WaterfallTextures.DecodeRotation` `:47-56`), stored `q*0.5+0.5`, decoded `sample*2 − 1` (`Waterfall.hlsl:74`) — quaternion, not Euler (`functions_particle.fxh:615-624` → `functions.fxh:298` `RotateWithQuaternion`). `Passes/WaterfallPass.cs` binds five textures t0..t4, atlas t5, per-material `cropUVWH` row t6 (`:92-123`); **one `DrawInstanced(6, ParticleCount)` per emitter**, no VB, quad from `SV_VertexID` (`:166-173`, `Waterfall.hlsl:59-127`). Draw in `Dx12Viewer.Frame.cs:643-646` after ocean (`:611`), river ribbons (`:625`), transparent props (`:641`) = "Particles After Transparent" (`ENGINE-WATERFALLS.md` §6.3). State: alpha blend, `CullNone`, depth test on, write off (`WaterfallPass.cs:64-72`) = `sbParticleAlpha` (`particle.fx:1126-1132`). A/B `ISLAND_NO_WATERFALLS=1` (`Dx12Viewer.Waterfalls.cs:28-32`): **3,919 pixels** on `colony01_c_01` (`ENGINE-WATERFALLS.md:662-667`).
- Gaps (2026-11-13): age `frac(SceneSeconds / loop)` with placement-stable desync, not the engine's spawn tick + pointer hash (`Program.Viewer.cs:397-398`, `RO-WATERFALL waterfall.clock`); no soft-particle depth fade although `SoftParticlesEnabled 1`; no shadow-map multiply (`ReceiveShadows 1`); no night darkening (`DarkenAtNight 1`); no `ColorBoost`; no scattering (port plan items 13-14, `ENGINE-WATERFALLS.md:636-637`); `Additive` written to `slot[33]`, never read; one fixed alpha-blend PSO (`WaterfallPass.cs:66`, `Waterfall.hlsl:28`); born table uploaded, not sampled (`Waterfall.hlsl:35`); emitter whose `.rdp` path lacks "waterfall" skipped without a log line (`WaterfallScene.cs:140-143`); unresolved atlas DDS → `NF-WATERFALL`, not drawn (`Dx12Viewer.Waterfalls.cs:91-98`); `T_Occlusion` unused (engine has no consumer, `ENGINE-WATERFALLS.md:638`); mesh waterfall (`waterfall_01.rdm`) drawn by no pass.
- **[superseded 2026-11-12 text]:** "What the viewer does: nothing — no particle pass, no waterfall mesh; reported as `RO-WATER` per island (measured: 21 visual objects on `moderate_l_01_river_01`)."
- Correction (2026-11-12): on `moderate_l_01_river_01` placed assets resolve to `waterfall_01.cfg` / `waterfall_01_bttm.cfg` / `waterfall_02_bttm.cfg`, each **particle-only** (`--dump-props`: "config declares no mesh … sections: Particles, Sequences"). Mesh waterfall (`animated/waterfall_01.cfg`, `cWaterFlowTex` + `cFlowSpeed 0.25` + `waterfall_01.rdm`) is a different family. The 2026-11-12 "`.rdp` semantics not recovered" is **superseded 2026-11-13**: recovered (`ENGINE-WATERFALLS.md` §3-§6 from `FUN_141edac80`/`FUN_141edb0f0` and shipped `particle.fx`/`functions_particle.fxh`), pass implemented; mesh conclusion stands.

#### A18.3 River/lake rows of the first increment (AN §2.1)

| term | shipped line | input | state |
|---|---|---|---|
| river ribbon geometry | engine mesh rule from a GPU capture (24 rivers / 376 vertices, error ≤ 0.39 mm): two vertices per knot at `p ± (w/2)·perp`, `perp` = left-hand perpendicular of the normalised bisector of the unit XZ directions, `y = p.y` | `BezierCurve` knots `p` / `w`; per-object `WaterColor` (`0xAARRGGBB`) | **implemented** (`Water/RiverMesh.cs`), rivers only |
| river colour | `water_inland_water.fx:904` (`baseWaterColor = cInlandWaterColor`), `:907` (`* max(cDayNight.x, 0.025)`) | `WaterColor` bytes / 255, no sRGB decode | **implemented** |
| river wave normal | `:659` `GetFFTWavesTexCoords(positionWS * 2)` → same small-wave volume | shipped volume, `cWaveTime` | **implemented** with footprint filter |
| river shore blend | ocean `:680` on the river's own height | scene depth, `WaterInfos` | **implemented** |
| river flow / foam / directional waves / slow water / refraction | `:606-720`, `:904-965` | `cInlandWaterClusterFlowTex`, `cWaterFlowMap`, `cColorBufferCopy` | **omitted** (`RO-WATER water.river.flow` / `water.river.refraction`) [superseded by A18.5] |
| lakes / coastlines | lake rule not recovered (no capture shows a lake) | `Lake`/`CoastLine` splines | **lakes**: knot polygon filled from its centroid (`water.lake.rule`, INFERRED); coastlines omitted (gameplay shoreline paths) |

- Lake: knot carries no width; surface = closed knot polygon from the centroid at the knots' `y` (INFERRED, `RO-WATER water.lake.rule`). Reader bug fixed: `WaterColor` ships as decimal (`-16573390`) and **unprefixed hex** (`321C03FF`); decimal-only parser dropped the two `scenario03_3rdparty04_01` / `colony01_3rdparty04_01` lakes; both now parse (`IslandWater.ParseWaterColor`), 4 rivers + 1 lake each. Four other lake islands have no `WaterColor` → `NF-WATER-RIVER`. Lake-island gate 6/6 exit 0 (`%TEMP%\opencode\lake-gate\lake-gate.csv`).
- River mesh evidence: rule recovered from a GPU capture of `colony01_c_01` (24 rivers, 376 vertices, ≤ 0.39 mm), `anno-editor-trunk/work/AUDIT-INLAND-WATER.md` §2; `tests/IslandEditor.Tests/RiverMeshTests.cs` pins the arithmetic.

#### A18.4 Next increment as written 2026-11-12 (AN §7)

Captures give every constant (`ANNO1800-WATER-CAPTURES.md` §X).
1. River flow field + `psRiver` (`water_inland_water.fx:606-720`, `:904-965`): `cClusterFlowOriginWS` (1715, 1865), `cClusterFlowTextureSize` (251, 477) at **1 texel per world unit** (`recSize = 1/size`), `cInlandWaterTurbidity` 0.5, `cInlandWaterColor` `0x12,0x9A,0xB2`, `cInlandWaterFlags` 0, `MAX_RIVER_FLOW_SPEED` 8.0 (`0x145207e0c`). Build order `vsClusterFlow` + `psClusterFlow` (one quad per cluster, union of `w`-wide squares) then `csDilateFlow`; trunk match 12,176/12,420 texels. → done, A18.5.
2. Caustics — done (A14.9).
3. Planar reflection (`water_reflection.fx`): `cScreenReflectEnabled` 1, `cScreenReflectResFactor` 0.5, `cbWaterReflection` `cMipMapLevel` 0 (three mips, cropped to water) [superseded: 0 then 1, A15.6]; plan `docs/anno1800/water/WATER-REFLECTION-PLAN.md`.

#### A18.5 River flow field and `psRiver`, implemented 2026-11-12 (AN §9)

| piece | shipped | viewer |
|---|---|---|
| cluster flow map | `water_cluster_flow.fx` (`vsClusterFlow` + `psClusterFlow`, then `csDilateFlow`) | `Water/RiverFlowMap.cs` on the CPU: one RGBA8 texel per world unit, `xy = dir*0.5+0.5`, `z = h/8`, `w = speed/8`, `MAX_RIVER_FLOW_SPEED` 8.0 (`0x145207e0c`), bounds = union of w-wide squares; five texels of capture 100367 match **to the byte** |
| binding | `cInlandWaterClusterFlowTex` | t58, plus `cClusterFlowOriginWS` / `RecSizeWS` / `TextureSize` in the water block (floats 128..134) |
| flow sample | `:77-127` 2x2 fetch, bilinear weights | `RiverFlow` / `RiverFlowDirection` |
| directional waves | `:132-207` `GetWaveTexCoord` + `GetDirectionalWaves` | ported; river normal scrolls along the current |
| slow water | `:47-57` | `RiverSlowWaterFactor` |
| foam | `:689-704`, `:855-880` | ported, sampled through `GetDirectionalWaves` at 0.6 speed |
| turbidity | `<Turbidity>` (`cInlandWaterTurbidity`) | per-vertex (`RiverVertex.Turbidity`); 263 shipped rivers lack it, printed `NF-WATER-RIVER` |
| refraction/absorption | `:883-985` on `cColorBufferCopy`, `lerp((refraction+caustics)*absorption, waterColor, saturate(pow(viewDepth,0.08)*turbidity))` | ported on shared t57; caustics 0 (shipped river caustics commented out: `[Frank] Disabled river caustics`) |
| start/end fade | `:630-638` `IWF_BLEND_AT_START/END` | per-vertex fade from `<RenderFlags>` (absent = 3, captured mapping) |
| opacity | `:1030-1036` `saturate((y - scene.y) * 8 * turbidity)` | ported, scaled by the fade |

- `colony01_c_01`: map **605x477 at origin (115, 265)** — origin and 477 rows match the capture; width larger because the viewer unions all 47 rivers where the engine builds one map per connected cluster (INFERRED, printed). Coverage 18,561 texels. Only 215 of 816 ribbon vertices have river above the *coarse* ground (`water_cluster_flow.fx:150-153`): `CoarseHeightMap` is 2 m, does not resolve a narrow channel; engine samples a session BC5 height texture. Other vertices store h <= 0 (shipped rule for dry ground).
- Not verified: animation frame diff; capture comparison of the other 251x477 texels (dump not in repo).
- "Not next" (2026-11-12): waterfalls, `water_effects.fx` splashes, `underwater.fx`, `cPropBlurredVisibilityTex` (`NOT FOUND`). Correction 2026-11-13: waterfall **particle** half recovered from exe + `particle.fx` and implemented (A18.2); no capture in the repo shows a waterfall; the rest remain not next.

#### A18.6 River pass depth test (PG §8)

- Repro: `colony01_l_06_river_01`, `--target 170,0,380 --distance 28 --pitch 5 --yaw 25` (1280x720, `--scene-time 100`, `--no-props`): pale cyan sheets on the cliff, x 0..260, y 55..250, plus a shore band at y≈230. Predates displacement work; `--no-water` removes it.
- Which pass: with `ISLAND_WATER_SURF_VIEW=1` and `ISLAND_WATER_CAUSTIC_VIEW=1` the sea turns black/grey but sheets stay byte-identical (`(120,80)=(99,126,135)`, `(30,200)=(133,166,184)`) → `RiverPS`. Ribbon bounds (`WaterPass.LoadRivers`) `y -0.32..20.08` at 140..270 m → rows ≈55..250.
- Cause: river PSO has no depth attachment; only test was height: `if (depth < 1.0f && bed.y > input.world.y) discard;` — on a slope the rock can be lower than the ribbon. `Water/RiverMesh.cs` draws straight chords between knots (no Bezier subdivision).
- Fix (shipped `water_inland_water.fx` draws in the transparent pass with depth bound; this pass samples depth, so the test runs in the shader):

```hlsl
if (depth < 1.0f && length(bed.xyz - cameraPosition) < length(input.world - cameraPosition) - 1e-3f) discard;
```

- Measurements: x 0..260, y 55..250: **4,759 px, mean |ΔRGB| 271.98** (`(120,80) 99,126,135 → 44,58,38`, `(30,200) 133,166,184 → 101,84,68`); shore band x 0..400, y 220..245: **1,962 px, mean 265.49**; rows 0..54: **0 px**; whole frame 7,576 px (0.822 %), bbox y 65..593; warm frames identical (`430FBF4CC092` ×2). Overhead (`--target 140,6,200 --distance 120 --pitch 55`): **3 px of 921,600**.
- Still wrong: where a river drops steeply the chord is genuinely in front of the rock; needs Bezier knot subdivision in `Water/RiverMesh.cs`.

---

### A19. Corrections to earlier notes (ENGINE-WATER §6 record)

1. **`water_ocean.fx` technique `0x0b` is `OceanFFTWrapUp`, not "spectrum generation".** `RD3D-SHADOW-WATER.md:546-547` labels it "spectrum / initial-wave generation" and 16×16 groups as "256 threads"; dispatch is 16 groups × 32 threads = 512² (`water_ocean.fx:1393-1399`, `:1196`).
2. **Techniques 7 and 8 are `InitWaveHeightMap` and `UpdateWaveSpectrumCS`, not "the two ocean surface layers"** (`RD3D-SHADOW-WATER.md:591-592`). The two surface calls are `FUN_141d1aa10(..., 0)` / `(..., 1)` in pass `0x10` — the two **techniques** (strips, seam lists) (#4).
3. **`RTT_WATER_REFLECTION` (14) is `RT_REFLECTION_MAP_TEMP`, not a "second instance of RT_REFLECTION_MAP_COLOR"** (`RD3D-RTT-DEFINITIONS.md:170`; name at `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4535`, `FUN_141ebe620(..., 0xe)` at `:4545`). Colour+depth pair = RTT **5** (`:4520`, `plVar11[0x59]`).
4. **`cSkyRenderTarget` is not a panorama nor the ambient specular cube.** It is `RTT_SKY_CUBEMAP` (64×64, 6 faces, 3 mips, R16G16B16A16F, `sky.fx` tech 0, `psSkyCubeMap` = scattering only). The old tree's `SampleSkyReflection` (ambient specular cube, panorama, `roughness = 1.0 + roughnessNoise*1.25`) sampled the wrong resource and content; `SEQUENCE-FIRST.md` note confirmed with the producer address.

---

### A20. Open items

#### A20.1 Not found / not proven (O §12)

1. **Resolved 2026-11-14:** `WaterInfos` → `cWaterInfoMap` is a byte reinterpretation (#10); no builder exists — bytes are copied/placed.
2. **`CAmbientSettings+0xb2c..+0xb6c` → `cbWater`/`cbOceanFFT` copy.** Fill instructions named (`0x141daaf70`, manager refresh `FUN_141ec4e80`); producer of the manager block not located. One live read of `*(0x1462bc748)+0x13c..+0x178` vs the XML settles it.
3. **Resolved 2026-11-14:** `cWaterFoamMap` = `foam01_0.dds` (#11); `constants.fxh:299` stands.
4. **Wrapper → resource-name assignment for pass `0x10`.** 16 pass-IO names; `FUN_141d1a460` binds 5 wrappers (`this+0x18/+0x20/+0x28/+0x30/+0x38`) named at registration (not in the captured blocks). Values known (reflection colour, reflection depth, weather volume ×2, `watermgr+0x98`).
5. **Resolved:** ocean samples `RTT_REFLECTION` (5): 774 (t9) / 775; TEMP 776 scratch.
6. **`PHYSWAVES_THREAD_GROUPS_X/Y`** = 8 — INFERRED (A11).
7. **Resolved 2026-11-14 for values; producing statements not located:** `cWaterQuality 1.0`, `cGridLen 0.125`, `cDisplacementScale 1/256`, `cOceanPatchLength 4096` captured; H0 fit for the rest. `cOceanPatchLength = WaveSize` is **wrong**.
8. **Caller of renderer `0x0b` slot 11** (`FUN_141da2760`): vtable slot (`0x1451fbe50 + 0x58`), indirect; no direct call site in the captured blocks. Proven: 5 faces per frame, technique 0, into `DAT_1462bc710+0xb0`.
9. **Instruction writing the oblique `{2,6,10,14}`.** Not produced by `FUN_141c6d430`. Excluded: `FUN_141c7b950` (mirrored branch builds ViewProj from view and `+0x290` projection, rewrites a 24-float block at `+0x678`), `FUN_141c704e0` (camera add), `FUN_141c6feb0` (camera scale), `FUN_141c70b20` (camera *file* reader — parses strings into `+0x2d0`, writes the plane at `+0x6dc`). Lead: packer `FUN_141e4ddd0`, 16 projection floats from a stack block `[RSP+0x430..0x478]` filled by a call the decompiler inlined away. Port does not need it (3e-4).
10. **Instruction setting the plane to `(0,1,0,0.02)` and `+0x6d8 |= 1` for pass 8.** `0.02f` not a readable constant: raw scan for `0A D7 A3 3C` → 5 hits: `0x140c3e5a4/ab/b2` (three `MOV dword ptr [RBP+0x5x], 0x3CA3D70A` storing `(0.02,0.02,0.02)` in an unrelated function) and `0x14550d4e8` (float pool, **0 references**). Computed or read at run time. Scanned: `fsearch 0.02`, `fsearch 0.04` (2 / 3 aligned sites), disp32 scan (`0x6d8/0x6dc/0x6e0/0x6e4/0x6e8`), camera cluster `0x141c6feb0…0x141c7c000`.
11. **`view->vtable[0x248]`** (`0x141c42170`, per-pass camera install) — vtable not identified; `0x1451f18d0` is the *engine* vtable (slot 0 = `ExecutePassList`); view object = `passEntry[3]`.
12. **Rasteriser `CULL_MODE` bound in the reflection draws** — needs a RenderDoc replay (`tools\rdc\rd_dump_draw.py`).
13. **`776 → 774` copy vs target swap.** `CopyTextureRegion` seen (2026-11-14); issuing pass not named.
14. **Blur mip loop:** two draws for a 3-mip target (mip 0, 1); mip 2 built by the copy; loop bound not read in code.
15. **SRV view formats/mip counts for 774/775** — extractor records the resource (`resources.json`); `rd_dump_draw.py` with `RD_EVENT=18847` needs a replay of the 2.4 GB capture.
16. **Which code multiplies `cScreenReflectResFactor` into SSR sizes.** Read site proven; SSR creation (`SSR_MainColor` … from `0x141e4b9e0`) decompiled, descriptor semantics not decoded.
17. **Descriptor format enums** `8`, `0x1b`, `2` in `FUN_141ec3b70`; DXGI formats measured.
18. **Absolute FFT length unit.** `GRAV_ACCEL = 981` commented `cm/s²`, `cWaveWindSpeed = 850` ≈ 8.5 m/s → patch 4096 = 40.96 m; alternative "1 FFT unit = 1/256 world unit, patch = 16 world units". Both close exactly (`cUVScale = 1/(patch·dispScale) = 1/16`, `cTexelLengthX2 = 2·patch/512 = 16`). Tried: `const`/`fsearch` on 4096, 1/256, 1/512, 981, 850; `FUN_141d157b0` descriptor literals; `WATER-CROSS-REFERENCE.md` §4.5 (`cMtxOceanLocal` scale 0.5). Live read of `*(0x1462bc748)+0x4680` would settle it (not done, no game running).
19. **Gradient target mip count:** capture **6**; creation in `0x141d1a1b0` not disassembled.
20. **`cOceanPatchLength` producer.** `0x141dab2c1` reads descriptor `+0x00`; filled by `FUN_141c65b50` (copies **14 floats, 0x38 B**, from the caller's struct — §E7.8) and by a literal block in `FUN_141d157b0` (`0x45800000` = 4096; per `ENGINE-WATER-IMPL.md` §3.3). Which wins at run time not established; viewer's logged 4096 came from an earlier live capture.
21. **`.fxo` variant selection** — which of the 192 compiled variants of each water shader matches a tier (log `table`/`root` words are range types: `WATER-FFT-RESOURCES.md` §1.1).
22. **`cLargeWaveDisplacementMap` vs `cFFTLargeWavesStaging`.** Wrap-up writes `cDstDataTex`; VS reads `cLargeWaveDisplacementMap`; height downsample reads `cFFTLargeWavesStaging` (`:966`). One object or texture + copy not stated in source; the three `FFT_LargeWaveDisplacement%d` instances and the 3-slot ring suggest per-frame rotation.

#### A20.2 NS UNKNOWN list (2026-11-13), not already above

- Why the engine's horizon ocean reads as water: at 320+ units FFT terms are 0 and perlin is a fixed 3.2° slope; remaining structure must come from sky cube, planar reflection, scattering (H1-H7 in `WATER-CROSS-REFERENCE.md`). UNKNOWN, not attributed to the FFT.
- A `refs`-based absence claim is impossible in `ghproj_fft`; any "constant X unused" must be made by disassembling candidates, as `0x141d1834b` was.

#### A20.3 Coast UNKNOWN (CB §6.3 / O §8.9)

- (a) rd3d attribute carrying the layer mask: rule proven (`0x141dd9610`), name not found. Search shipped `rd3d.data` for a sibling of `WaterInfos` with payload `width·height/8` bytes (`0x141dd9610` divides by 8, indexes 32-bit words, `+0x2a8` dwords per row group). Nothing in `docs/` names it.
- (b) Whether the predicate is exactly "layer validity": bit test and "return 1 when either dimension is 0" proven; label from assert strings `SessionWater m_pWaterInfoTex` (`0x1451f6610`, ref `0x141d19463`) and `MissingWaterInfolayer` (`0x1452bbbd8`, ref `0x14fcf3093`) — lead strings, not behaviour.
- (c) `m00` of the blit affine: 2 WS cell follows from the grid (384 cells / 768 WS) and `SAR 1`; runtime value not read.

#### A20.4 Further evidence (kept as files)

Reproduction bundles, per-capture tables and measurement logs live in the sources named in A1; capture-side per-capture tables are `docs/anno1800/water/ANNO1800-WATER-CAPTURES.md` §E2; the numbers used here from them are `ANNO1800-WATER-CAPTURES.md` §D.

#### A20.5 Disagreements kept (not resolved by the sources)

| topic | statement A | statement B | status |
|---|---|---|---|
| `cWaveWindDamping` / `<WaveAmplitude>` values | NS: damping **0.3**, amplitude 0.5 → 5e-9 (region not named) | `moderate_01.xml:78` `WindDamping 0.5`, `:75` `WaveAmplitude 0.25` | different ambients likely; NS region unstated |
| `WindStrength` → `cWaveWindSpeed` | O §9 and FA §3(a) | #13 (`cWaveWindSpeed = WaveSize`) | #13 newer, wins |
| gradient mip count 10 in viewer | NS/O: viewer choice, maximises mip collapse, do not cite as shipped | FA: not a gap, LOD exact instead of clamped | both kept |
| `detailNormalFac` | O: `LinearStep(0.1, 1, (1 - saturate(dist/96))^2.5)` `:286-287` | AN: `1 - saturate(d / 96)` `:286-291` | O quotes the full shipped line |
| `cWaveHeightsFFT` role | AN §1.5 / step 6: large waves via `cWaveHeightsFFT` | FA: no shipped surface consumer; CPU readback | FA newer |
| coast/beach waves `water_ocean.fx:716-739` | AN §1.3 as live animation | O/CB: `:711-747` commented out; live in `water_physical_waves.fx:206-253` | O/CB newer |
| `<CausticsIntensity>` parsing | O §10 A.2: `AmbientWater.cs` has no such member | AN §8 (2026-11-12): read by `AmbientWater`/`WaterPlane`, `waterPhysFlags.z` | unresolved; AN is older-dated but describes an implementation |
| `cMipMapLevel` | AN §7: 0 | O/A15.6: 0.0 then 1.0 (8 frames) | O newer |
| sky scattering citation | AN: `sky.fx:46-55` | O: `ComputeSkyColor` `sky.fx:53-60` | both kept |
| viewer sea geometry | O §4.8/§10, FA §2: camera-centred quad | PG (2026-11-14): patch cascade with vertex displacement | PG newer |

## B. Reflection and effects

Game: **Anno 1800** only (`Anno1800.exe`, image base `0x140000000`, sha256 `c323fd6b…da1e7`).
Sources merged: `ENGINE-REFLECTION.md` (ER, 2026-11-13), `WATER-REFLECTION-MATH.md` (RM, 2026-11-13),
`WATER-REFLECTION-PLAN.md` (RP, 2026-11-12), `REFLECTION-DESIGN.md` (RD, 2026-11-14, port landed
2026-11-14), `EFFECTS.md` (EF, last verified 2026-11-14; its header supersedes `ENGINE-WATERFALLS.md`,
`WATERFALL-EFFECT-DATA.md`, `CAUSTICS-PORT.md`, `WATER-ANIMATION-SPEC-2026-11-12.md`,
`audit/DELIVERY-WATER-2026-11-10.md` §11), `CAUSTICS-PORT.md` (CP, 2026-11-12).

Precedence for the reflection: RD and `docs/anno1800/engine/ENGINE-WATER.md` **§0.0** #6/#7/#8
(2026-11-14) > RM (2026-11-13) > ER (2026-11-13) > RP (2026-11-12). For caustics: EF §13/§14.6 > CP.

### Mapping: old doc § → new B§

| old doc § | new B§ |
|---|---|
| ER header (project, evidence classes) | B1.1, B1.2 |
| ER §0 answers | B1.3 |
| ER §1.1 pass position | B2.1, B2.2 |
| ER §1.2 what starts the run | B2.3, B2.4 |
| ER §1.3 mirror camera (Evidence A-D, oblique) | B3.1-B3.4, B5.1 |
| ER §1.4 `cScreenReflect*` | B7 |
| ER §1.5 targets created by water renderer | B8.1 |
| ER §2.1 register resolution | B9 |
| ER §2.2 formats and sizes | B8.2 |
| ER §2.3 `cMipMapLevel` | B10.4 |
| ER §3, §3.1-§3.3 `water_reflection.fx` | B10.1-B10.3 |
| ER §4 cross-reference + disagreements with plan | B12, B13 |
| ER §5 how to port | B14.2 |
| ER §6 UNKNOWNs | B24.1 |
| RM header (projects, tags, captures) | B1.1, B1.2 |
| RM §0 answers | B1.3 |
| RM §1.1 camera object | B4.1 |
| RM §1.2 `Update` / Householder | B4.2 |
| RM §1.3 captured numbers | B4.3 |
| RM §1.4 packer, two engine bugs | B4.4 |
| RM §1.5 port recipe step 1 | B14.3 |
| RM §2.1 base projection builder | B5.2 |
| RM §2.2 the four entries | B5.3 |
| RM §2.3 port recipe step 2 | B14.3 |
| RM §3.1-§3.3 culling / winding | B6 |
| RM §4.1 registration | B2.1, B2.2 |
| RM §4.2 terrain submissions | B2.4 |
| RM §4.3 capture agreement | B2.5 |
| RM §5, §5.1, §5.2 water-side formula | B11 |
| RM §6 corrections of the plan | B13 |
| RM §7 UNKNOWNs + scans | B24.1 |
| RM §8 port checklist | B16.2 |
| RP header/status | B1.1, B13 |
| RP §1 what the engine does | B1.3, B2, B3, B8, B10, B11, B13 |
| RP §2 port plan | B14.1 |
| RP §3 what must not happen | B14.5 |
| RP §4 acceptance | B16.3 |
| RD header / §0 verdict | B1.1, B15.1 |
| RD §1.1 corrections table | B13.1 |
| RD §1.2 water-side lookup | B11.3 |
| RD §1.3 blur viewport inference | B10.5 |
| RD §2 viewer state before port | B15.2 |
| RD §3 gap list | B15.3 |
| RD §4 steps 1-5 | B14.4 |
| RD §5, §5.1, §5.2 cost | B15.4 |
| RD §6 measurement recipe | B15.5 |
| RD §7 quality gate Q1-Q6 | B16.1 |
| RD §8 NOT FOUND | B24.1 |
| RD §9 evidence ledger | B16.4 |
| RD §10, §10.1-§10.4 port landed | B17 |
| CP header/status | B20.1 |
| CP §1 module contents | B20.2 |
| CP §2 exact lines | B20.3 |
| CP §3.1 `cColorBufferCopy` | B18.1, B20.4 |
| CP §3.2-§3.5 approximations, not ported | B20.4 |
| CP §4 measured constants | B20.5 |
| CP §5 integration contract | B20.6 |
| CP §6 compile proof | B20.7 |
| CP §7 not verified | B24.3 |
| EF header / scope | B1.1, B21.0 |
| EF §0 corrections E1-E10 | B21.1 |
| EF §1 chain | B21.2 |
| EF §2.1-§2.4 who reads `.rdp` | B21.3 |
| EF §3, §3.1 document format, `.rdm` | B21.4 |
| EF §4 fields | B21.5 |
| EF §5 stream layout | B21.6 |
| EF §6 positions | B21.7 |
| EF §7, §7.1, §7.2 channel textures | B21.8 |
| EF §8, §8.1, §8.2 clock, cbuffer, replay rule | B21.9 |
| EF §9 `T_Rotations` | B21.10 |
| EF §10.1-§10.3 `T_Occlusion`, `MaxSH`, `cropUVWH` | B21.11 |
| EF §11.1-§11.5 the draw | B21.12 |
| EF §12 viewer | B21.13 |
| EF §13, §13.1-§13.4 caustics | B20 |
| EF §14.1, §14.2 animation, port order | B22.1, B22.2 |
| EF §14.3 sea strobe | B22.3 |
| EF §14.4 root-CBV alignment | B22.4 |
| EF §14.5 surf step | B19 |
| EF §14.6 refraction/absorption/caustics in surface | B18.2 |
| EF §15 absent / UNKNOWN | B23, B24.2 |
| EF "Further evidence" | B21.14 |

---

### B1. Scope, evidence classes, sources

#### B1.1 Projects and inputs

- ER: `tools\annore\ghidra.ps1 --project ghproj_water_refl` (private clone, 0 instructions analysed;
  every function is a 1-byte stub, so all call edges come from PE byte scans or `.pdata` boundaries;
  every code quote from `decompile`/`disasm` on demand). `role` was not used as evidence anywhere.
- RM: `ghproj_anim` (first pass) and `ghproj_water_refl` (private, symbol-annotated) for disassembly;
  both 1-byte-stub projects. `info`: `functions 213160`, `symbols 214522`, image base `0x140000000`.
- Cross-references: `C:\Users\vadim\Desktop\anno-editor-trunk\work\INVENTORY-1800.md` (pass list),
  `work\captures\anno1800_frame100367.rdc.{draws,blocks,resources}.jsonl`,
  `reference\shaders\1800\data\shaders\**` (shipped `.fx`/`.fxh`).
- Captures (`C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\`): `anno1800_frame100367`
  (events 16115 reflection / 16710 main), `anno1800_frame125265` (17161/24225), `m01_frame18345`
  (8986/12794). Matrices are the flat 16 floats as the extractor prints them = engine layout
  (row-vector, `clip = p · M`, translation in row 3), verified numerically (B4.3).
- ER/RM/RD: analysis only, no `src/` change, no build, no gate, no Ghidra run for RD. RD §10 records the
  port that landed later the same day.
- Viewer files (RD): `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs`, `Shaders/Water.hlsl`.

#### B1.2 Evidence tags (ER, RM)

| tag | meaning |
|---|---|
| **CONFIRMED-2** | two independent methods agree (exe instructions **and** capture values, or exe **and** shipped shader) |
| **CONFIRMED** | one method, instruction-level (address + instruction) or data-level (file + line) |
| **INFERRED** | reasoning from confirmed facts, not contradicted, no second method yet |
| **UNKNOWN** | not established; scans listed in B24 |

RD uses `docs/RULES.md`'s three classes. EF uses VERIFIED / OBSERVED / INFERRED / UNKNOWN / CONFIRMED.

#### B1.3 Answers in one table (reflection)

| question | answer | class |
|---|---|---|
| mirror camera or mirrored geometry? | **Mirror camera.** Eye/lookAt negated in Y, view Y row negated; terrain world matrices **identical** to main pass | **CONFIRMED-2** (capture constants + shipped shader/`cMtxViewProjUnmirrored`) |
| who builds it | camera object (`vtable 0x1451f1958`), mirror flag `+0x6d8` bit 0, mirror plane `+0x6dc` (`nx,ny,nz,d`); `FUN_141c79ff0` (= `Update`) builds view at `+0x150` and, when flag set, rewrites it as a **Householder reflection** about the plane (`0x141c7a1b3 TEST [RSI+0x6d8],0x1` → `0x141c7a33a MULSS XMM0,[0x14550da48]` with `2.0`). Packer `FUN_141e4ddd0` mirrors `cCamPosition`/`cCamLookAt` component-wise | CONFIRMED (RM) |
| which fields negated | every view row whose plane component is non-zero — for `y = h` only **row 1** negated, row 3 gains `2h·row1`. Eye and look-at negated per component. Up is **not** kept `(0,1,0)`: mirrored up = `(up.x, −up.y, up.z)`, det **−1**. Projection not negated; its **z column replaced** (B5) | CONFIRMED (RM) |
| mirror plane | **`y = 0.02`** (RM/RD, newer). ER/RP said `y = 0` (superseded) | B4.3 |
| oblique projection | camera-space water plane becomes the **z column** (`M[2],M[6],M[10],M[14]`), scale 1, depth bias 1 → `ndc.z = (n·p_cam)/z_cam`; 0 at `y = 0.02`, `+0.2085` at infinity, `< 0` below plane (near plane *is* the clip) | CONFIRMED in form/numbers (RM); ER: INFERRED, code not located |
| culling | terrain reflection techniques set `sbTerrainReflectionCW` (slot 0) and `sbTerrainReflectionCCW` (slot 1) — **swapped** vs every other terrain technique (`sbTerrain` slot 0 / `sbTerrainCW` slot 1 at `:2116-2117`) | CONFIRMED (shipped file) |
| what starts the run | Pass **8**, five stage callbacks (stage 0/1/2/5/10 = model/terrain/prop/cloth/particle), each with technique `RenderTarget = RTT_REFLECTION`. Terrain submits scene groups 3 and 4 with techniques 7 and 8 | CONFIRMED (exe registration + capture) |
| run order | registration order **model → prop → terrain → cloth → particle** (`0x141c38cc9…0x141c38d69`); terrain = groups 3 then 4, techniques **7 then 8** (`0x141c39506/0x141c3950e/0x141c39512`, `0x141c39517/0x141c3951f/0x141c39528`). Captured content: terrain only | CONFIRMED |
| reflection targets | `RT_REFLECTION_MAP_COLOR` `R16G16B16A16_FLOAT`, 3 mips, **full** back-buffer size; `RT_REFLECTION_MAP_DEPTH` `D32S8_TYPELESS`, 1 mip; `RT_REFLECTION_MAP_TEMP` same as colour, 3 mips | **CONFIRMED-2** (capture + exe creation) |
| `cScreenReflectResFactor` 0.5 | **not** the planar map: SSR chain (1920×1080 vs 3840×2160 back buffer) | CONFIRMED (capture sizes) + CONFIRMED (exe writes field at `0x141e6810f`) |
| blur (`psWaterReflection`) | 2 full-screen draws of **6 vertices** into `RT_REFLECTION_MAP_TEMP`, `ZEnable=FALSE`, one `cMipMapLevel` per draw, input `cTexture0` = raw colour map. RD (newer): `cMipMapLevel` 0.0 then 1.0, results `CopyTextureRegion`'d into mips 1 and 2 of the colour map | CONFIRMED |
| what the water samples | `cReflectionColorMap` = `RT_REFLECTION_MAP_COLOR` (774), `cReflectionDepthMap` = raw depth (775), LOD = `roughness` ∈ [1.0, 2.25] | CONFIRMED |
| 10 taps / `alpha >= 0.001` | shader-side only, `water_reflection.fx:56-92`; no engine-side threshold | CONFIRMED (shader); CONFIRMED (scan) |
| water side | `water_ocean.fx:202` writes `.xyw` (`PositionReflectTS.z` = `clip.w`), `:404` divides, `:406-411` offsets + samples colour at LOD `roughness`, `:414-427` alpha + lerp over `reflectionSky` | B11 |

---

### B2. Pass registration, run order, terrain submissions

#### B2.1 Registrar

`rd3d::CRenderEngine::DefineRenderPassIO` (`0x141c389b0` → `0x141c3d9f0`, WATER-REFLECTION-PLAN) builds the whole pass table:

```
FUN_141c389b0 → FUN_141c3d9f0(engine, passIndex, stage, callback, name)
```

`FUN_141c3d9f0` stores `{stage, callback, name}` into a per-pass vector:
`0x141c3daf4 MOV RCX,qword ptr [RDI + R15*8 + 0x230]` (stage object for `param_3`),
`0x141c3daff CALL qword ptr [RAX + 0x80]` (stage's entry vector), `0x141c3db0a MOV qword ptr [RAX + 0x8],RBX` (push).

#### B2.2 The five reflection registrations (pass index 8)

`RSI = 0` at `0x141c38cc9` (shadow-cascade loop ends `0x141c38cbf SUB RSI,0x1` / `JNZ` per ER;
`0x141c38cc0 SUB ESI,0x1` / `JNZ` per RM), so `LEA EDX,[RSI+0x8]` = **pass 8**.

| order | stage (`R8B`) | name | callback (`R9`) | call |
|---|---|---|---|---|
| 1st | 0 (`XOR R8D,R8D` @ `0x141c38cd0`) | `Model Reflection` `0x1451e3f60` (`LEA RAX` @ `0x141c38cc9`) | `0x141c394e0` (`LEA R9` @ `0x141c38cd3`) | `0x141c38ce5 CALL 0x141c3d9f0` |
| 2nd | 2 (`MOV R8B,0x2` @ `0x141c38cf1`) | `Prop Reflection` `0x1451e3f50` (@ `0x141c38cea`) | `0x141c394f0` (thunk → `0x141f07c40`; @ `0x141c38cf4`) | `0x141c38d06` |
| 3rd | 1 (`MOV R8B,0x1` @ `0x141c38d12`) | `Terrain Reflection` `0x1451e3f90` (@ `0x141c38d0b`) | `0x141c39500` = `TerrainReflectionPassCallback` (@ `0x141c38d15`) | `0x141c38d27` |
| 4th | 5 (`MOV R8B,0x5` @ `0x141c38d33`) | `Cloth Reflection` `0x1451e3f78` (@ `0x141c38d2c`) | `0x141c39530` (@ `0x141c38d36`) | `0x141c38d48` |
| 5th | 10 (`MOV R8B,0xa` @ `0x141c38d54`) | `Particle Reflection` `0x1451e3fc0` (@ `0x141c38d4d`) | `0x141c39540` (`XOR EDX,EDX` / `JMP 0x141edfa10`; @ `0x141c38d57`) | `0x141c38d69` |

`stage` is the content selector, not the order: shadow passes reuse the numbers (`Terrain Shadow`
stage 1, `Props Shadow` 2, `Cloth Shadow` 5, `Particle` 10, …): 0=model, 1=terrain, 2=prop, 4=decal,
5=cloth, 10=particle, 0x10=ghost, 0x12=physics.

`ExecutePassList` (`0x141c42170`) walks `frame+0x10…+0x18`; per pass `view->vtable[0x248](view,
passIndex)` (per-pass camera install), then `pass->vtable[0x28]()` (needed?), then every registered
callback whose stage reports needed:

```
0x141c422bb  MOV RCX,qword ptr [R8 + RAX*8 + 0x230]   ; stage object for this entry
0x141c422cb  CALL qword ptr [RAX + 0x8]              ; stage->IsNeeded()
0x141c422ce  TEST AL,AL
```

```c
plVar3 = (longlong *)plVar2[3];                       /* the view */
(**(code **)(*plVar3 + 0x248))(plVar3, (int)plVar2[1]);   /* per-pass camera install, passIndex */
cVar9 = (**(code **)(*plVar2 + 0x28))(plVar2);            /* needed? */
... plVar5 = *(param_1 + 0x230 + stage*8); if (stage->IsNeeded()) callback(ctx);
```

Entry vector filled in registration order and walked in order → run order
**model (0) → prop (2) → terrain (1) → cloth (5) → particle (10)**. `AGENTS.md`/capture inventory list
the same sequence. `ExecutePassList` has no direct callers: reached via vtable slot at `0x1451f18d0`,
`0x1451f3fc8`, `0x1451f5648`.

> **Correction (ER):** `0x141c394d0` (pushes state, sets viewport from target `+0x50/+0x54`, draws
> props, pops) is **Props Shadow** (stage 2, name `0x1451e3f30`), not Prop Reflection. Prop Reflection
> is `0x141c394f0`.

#### B2.3 What starts the run — the technique picks the target

No separate "begin reflection" call. Every effect that draws into the reflection declares it:

```
terrain.fxh:2284  technique TerrainReflectionSimple   { RenderTarget[0] = RTT_REFLECTION; RenderTarget[1] = RTT_REFLECTION; … }
terrain.fxh:2308  technique TerrainReflectionDetailed { RenderTarget[0] = RTT_REFLECTION; … }
model_pbr.fx:243-244, model_lowpoly.fx:230-231, model_vertex_anim.fx:663-664, model_water.fx:800-801,
cloth.fx:1052, particle.fx:1184-1186/1223-1225  …  RenderTarget = RTT_REFLECTION
```

`RTT_REFLECTION` is a name in the texture-group enum: pointer table `0x145f04b80`
`[17] → 0x1451e4d48 "RTT_REFLECTION"`, `[26] → 0x1451e4e28 "RTT_WATER_REFLECTION"` (`ptrstr 0x145f04b80 24`).

#### B2.4 Terrain's two submissions (CONFIRMED, disassembly of `0x141c39500`)

```
141c39500  PUSH RBX                      [TerrainReflectionPassCallback]
141c39506  MOV EDX,0x3                   ; scene group 3
141c3950e  LEA R8D,[RDX+0x4]             ; -> technique 7
141c39512  CALL 0x141de4c10              ; SubmitTerrainSceneGroup(ctx, 3, 7)
141c39517  MOV EDX,0x4                   ; scene group 4
141c3951f  LEA R8D,[RDX+0x4]             ; -> technique 8
141c39528  JMP  0x141de4c10              ; SubmitTerrainSceneGroup(ctx, 4, 8)
```

`SubmitTerrainSceneGroup` (`0x141de4c10`) binds the four terrain constant blocks from
`[0x1462bc758]+0x50/+0x58/+0x60/+0x68`, walks the node tree, calls `DrawTerrainNode`
(`0x141de4d2b CALL 0x141de4da0`) for every node whose group is non-empty.

Technique 7/8 = `TerrainReflectionSimple` / `TerrainReflectionDetailed` (`terrain.fxh:2284`, `:2308`)
— **INFERRED** from declaration order: 0 `TerrainDefault`, 1 `…Simple`, 2 `…Detailed`, 3
`TerrainShadow`, 4 `…ShadowDetailed`, 5 `TerrainNormalsDepth`, 6 `…Detailed`, 7
`TerrainReflectionSimple`, 8 `TerrainReflectionDetailed`; corroborated by capture (no hull/domain →
only *Simple* drew).

#### B2.5 Capture agreement (frame 100367, `draws.jsonl`)

```
109 draws, events 16115 … 16656, targets ['2D Render Target 774'] + depth '2D Depth Target 775'
colour 774 = R16G16B16A16_FLOAT 3840×2160, 3 mips
every one: Vertex ResourceId::1677, Pixel ResourceId::1734   (no Hull/Domain)
main pass 16710:  Vertex 1677, Hull 1703, Domain 1704, Pixel 1705   (tessellated variant)
```

RD (`ENGINE-WATER.md:30` #6): 109 `vsTerrain`/`psTerrain#3` draws, events **16102-16656** in 100367;
no model/prop/particle draw targets 774; terrain only **in every capture (15 captures)**. [ER/RM give
first event 16115; RD gives 16102 — both kept.]

The reflection run = same terrain geometry, one technique lower, different target set — not a second
scene graph. RM: "model → prop → terrain → cloth → particle, terrain techniques 7/8" is correct as the
engine's order/content list; "terrain only" is a property of the captured frames, not of the pass.

---

### B3. Mirror camera vs mirrored geometry — capture evidence (ER)

`water_ocean.fx:202`:

```
output.PositionReflectTS = MUL(float4(output.PosWS.x, -max(0, output.PosWS.y), output.PosWS.z, 1.0), cMtxViewProjTex).xyw;
```

is identical for both candidates (`(x,-y,z)·VP ≡ (x,y,z)·(M·VP)`, `M = diag(1,-1,1,1)`); the capture decides.

#### B3.1 Evidence A — constants (CONFIRMED, capture; event 16115 vs 16710, block `cbCamera`)

| field | reflection | main |
|---|---|---|
| `cCamPosition` | `(1920.9884, **-42.6019974**, 2076.7231, 1)` | `(1920.9884, +42.6019974, 2076.7231, 1)` |
| `cCamLookAt` | `(1928.1377, **-26.9669857**, 2149.7261, 1)` | `(1928.1377, +26.9669857, 2149.7261, 1)` |
| `cMtxView` row 1 | `(0, **-0.9780294**, **+0.2084669**, 0)` | `(0, +0.9780294, -0.2084669, 0)` |
| `cMtxViewProj` row 1 | `(0, **-3.5338776**, **+1.0003196**, +0.2084669)` | `(0, +3.5338776, -0.2084669, -0.2084669)` |
| `cMtxProj` | `(2.0324605,0,0,0, 0,3.6132631,**-0.9783581**,0, 0,0,**0.2084579**,1, 0,0,**-42.5861282**,0)` | `(2.0324605,0,0,0, 0,3.6132631,0,0, 0,0,1,1, 0,0,-0.5,0)` |

| block | reflection vs main |
|---|---|
| `cbTerrainRenderParams` (all 11 members incl. `cTrnIslandMatrix0/1`, `cTrnRenderParams`) | **identical** (`cTrnIslandMatrix0` = island→world) |

ER: eye negated exactly (`42.6019974 → -42.6019974`) → "mirror plane `y = 0`, engine sea level, a
renderer constant". **Superseded by RM (B4.3):** `cCamPosition` is the exact negation but the view is
the reflection about `y = 0.02`.

#### B3.2 Evidence B — `cMtxViewUnmirrored` / `cMtxViewProjUnmirrored` (CONFIRMED, shipped)

`cbCamera` carries both (`constants.fxh`, listed in `docs/anno1800/engine/ENGINE-SHADER-FAMILIES.md:217`).
Measured in the reflection draw: `cMtxViewProjUnmirrored` row 1 = `(0, +3.5338776, -1.0000669, -0.2084669)`.

#### B3.3 Evidence C — negatives (CONFIRMED)

- No `-1` on Y in any per-object matrix (`cbTerrainRenderParams` identical; no prop/model blocks into the map on this frame).
- `diag(1,-1,1,1)` row-major (64 B) and `diag(1,-1,1)` (48 B): **0** hits in the 430 MB image. Float run
  `(1, 0, -1, 0)`: 2 hits (`0x14550dbc8`, `0x14550dc10`), both in the sorted float pool (neighbours
  `3.838867, 3.861816, 3.923141 …`) — coincidences. Mirror is **computed**.

#### B3.4 Evidence D — winding (CONFIRMED, data)

```
terrain.fxh:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; … }
terrain.fxh:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  … }
terrain.fxh:2296-2297   SetStateBlock(sbTerrainReflectionCW, 0);
                        SetStateBlock(sbTerrainReflectionCCW, 1);
```

ER reading: a det `-1` view flips winding, so the map is drawn "twice, once per cull side" — support,
not proof (equally consistent with mirrored geometry). RM refines this (B6).

**Verdict:** mirror camera, no geometry mirroring.

---

### B4. Mirrored camera construction (RM)

#### B4.1 Camera object

Constructor `FUN_141c78f00`:

```
0x141c78f21  LEA RAX,[0x1451f1958]               ; camera class vtable
0x141c78f28  MOV qword ptr [RCX],RAX             ; *this = vtable
```

Defaults: `+0x134 = 0x3f490fdb` (0.7853981 = π/4, fov), `+0x138 = 0x3f000000` (0.5, near),
`+0x13c = 0x447a0000` (1000.0, far), `+0x140 = 0x3faaaaab` (1.3333334, aspect), and:

```
+0x6d8  byte  flags          ctored as  & 0xf8        (bit0 = mirror, bit1 = needs-update, bit2 = …)
+0x6dc  vec4  mirror plane   (0, 1, 0, 0)             (= world +Y plane at height 0 by default)
```

(decompiled: `*(undefined4 *)(param_1+0x6dc) = 0; *(param_1+0xdc)=0x3f800000; *(param_1+0x6e4)=0; *(param_1+0xdd)=0;`)

`FUN_141c79520` = position/look-at setter: copies three `vec3`s into `+0x08 / +0x14 / +0x20`,
normalises `vec3` at `+0x30`, then `*(byte *)(param_1 + 0x6d8) |= 6` (decompile line 174).

#### B4.2 `Update` (`FUN_141c79ff0`) — Householder mirror

```
0x141c7a003  TEST byte ptr [RCX + 0x6d8],0x2       ; "dirty" → do the work
0x141c7a132  MOVSS XMM0,[RSI + 0x2c]               ; the 4th camera-space component
0x141c7a137  LEA RDX,[RSI + 0x8]                   ; position
0x141c7a13b  LEA R9,[RDX + 0x18]                   ; ... third vec3 (up/orientation)
0x141c7a145  LEA R8,[RDX + 0xc]                    ; ... second vec3 (look-at)
0x141c7a14e  CALL 0x141fb18e0                      ; build VIEW  -> [RSP+0x54]
0x141c7a16b  MOVUPS [RDI],XMM0                     ; RDI = RSI+0x150  → camera's view matrix
0x141c7a173  LEA R15,[RSI + 0x390]                 ; 2nd projection output
0x141c7a186  MOV [RSP+0x20],R15                    ; = param_5 of the projection builder
0x141c7a1ae  CALL 0x141c6d430                      ; build PROJECTION (B5.2)
0x141c7a1b3  TEST byte ptr [RSI + 0x6d8],0x1       ; MIRRORED?
0x141c7a1ba  LEA RBX,[RSI + 0x210]                 ; destination = camera's projection slot
0x141c7a1c5  MOVUPS [RBX],XMM0 (×4, 0x40 bytes)     ; RBX ← finite-far projection
0x141c7a20e  JZ  0x141c7a87e                       ; not mirrored → done
0x141c7a21f  LEA R14,[RSI + 0x6dc]                 ; mirror plane vec4
0x141c7a24e..0x141c7a2a5  nx²+ny²+nz² → sqrt → 1/len  (normalise)
0x141c7a2b6  MULSS XMM5,dword ptr [R14 + 0xc]       ; × plane.d
0x141c7a33a  MULSS XMM0,dword ptr [0x14550da48]     ; × 2.0f   (const 0x14550da48 = 0x40000000)
0x141c7a33b..                                         1 − 2·n·nᵀ terms, applied to the view rows
```

```c
if ((*(byte *)(param_1 + 0x6d8) & 1) != 0) {          /* mirrored */
    pfVar4 = (float *)(param_1 + 0x6dc);              /* the plane */
    <copy projection 0x210 -> 0x290>                  /* what ViewProj is built from */
    len = sqrt(nx*nx + ny*ny + nz*nz);  k = 1/len;    /* +0x6e8 scale folded in */
    m00 = 1 - 2*nx*nx;  m01 = -2*nx*ny; ...           /* Householder  M = I - 2·n·nᵀ */
    <view at 0x150 := view · M>                       /* + plane.d in the last row */
}
```

`view ← view · M`, `M = I − 2 n nᵀ` about camera-space plane `n·p = d`; view only — geometry, world
matrices, `cbTerrainRenderParams` untouched.

#### B4.3 Captured numbers (CONFIRMED-2)

```
R(h) = [ 1  0  0  0 ]
       [ 0 -1  0  0 ]
       [ 0  0  1  0 ]
       [ 0 2h  0  1 ]            V_reflection = R(h) · V_main
```

Frame 100367 (main 16710, reflection 16115):

```
V_main  row1 = ( 0,  0.9780294, -0.2084669, 0)     row3 = (-1709.434082, -511.5641479, -2195.6611328, 1)
V_refl  row1 = ( 0, -0.9780294,  0.2084669, 0)     row3 = (-1709.434082, -511.5250244, -2195.6694336, 1)
R(0.02)·V_main vs V_refl :   max |diff| = 3.8e-05     (float32 print noise on row 3; rows 0-2 exact)
```

| frame | `Δ row3.y` | `h = Δ/(2·V[1][1])` |
|---|---|---|
| 100367 | +0.0391235 | **0.02000119** |
| 125265 | +0.0399017 | **0.01999980** |
| m01_18345 | +0.0386963 | **0.01999471** |

**`h = 0.02f`.** 3rd component of `Δ row3` matches `2h·V[1][2]` to one float32 ulp → whole row-3
change is `2h·row1`.

Up vector is mirrored, not `(0,1,0)`: look-at from mirrored eye/lookAt with `up = (0,1,0)` gives
`row1 = (-0.0203, +0.9780, -0.2075)`, `det = +1`; capture `row1 = (0, -0.9780294, +0.2084669)`, `det = -1`.

```
look-at(mirror(eye), mirror(lookAt), up=+Y)  vs captured V_refl :  max|diff| = 1.0e3 (row 3), 1.96 (row 1)
look-at(mirror(eye), mirror(lookAt), up=-Y)  vs captured V_refl :  max|diff| = 3.4e3
R(0.02)·V_main                               vs captured V_refl :  max|diff| = 3.8e-5
```

(`up = -1` is close — flipping normal ≈ flipping eye — but translation and `x` column do not match.)

Layout sanity: `V_main · P_main` reproduces captured `cMtxViewProj` (`max diff 4e-7`);
`V_refl · P_oblique` reproduces reflection `cMtxViewProj` (`max diff 7.3e-05`).

#### B4.4 Packer `FUN_141e4ddd0` and two engine bugs

`cbCamera` packer (`dst = param_2`, `camera = param_1`); builds `(xyz,1)` for position/look-at/direction, then:

```c
/* FUN_141e4ddd0, decompiled, the only two sign flips in the whole function */
if ((*(byte *)(param_1 + 0x6d8) & 1) != 0) {
    uStack_884 = (uint)uStack_918._4_4_ ^ 0x80000000;   /* cCamPosition.y := -eye.y   */
    uStack_874 = (uint)fStack_908      ^ 0x80000000;    /* cCamLookAt.y   := -lookAt.y */
    uStack_864 = (uint)uStack_918._4_4_;                /* cCamDirection.y := eye.y   <-- */
}
```

`uStack_918 = *(param_1+8)` (position x,y), `uStack_910 = *(param_1+0x10)` (z,w), `fStack_908 = *(param_1+0x18)` (look-at y).

1. **`cCamDirection.y` is garbage in the reflection pass** (= `+eye.y`): capture `(0.095324,
   42.6019974, 0.9733729, 1)` vs main `(0.095324, -0.2084669, 0.9733729, 1)`; `42.6019974 =
   |cCamPosition.y|`. Never use `cCamDirection` in the reflection run.
2. **`cCamPosition` and the view disagree by `2h`**: `cCamPosition.y = −42.6019974` (exact negation),
   `cMtxViewInv` translation `−42.5619812 = −42.6019974 + 0.04`; same for look-at. View vectors from
   `cCamPosition` in the reflection pass are off by `0.04` (harmless: water/particles not in the map).

RD: reproduce both, do not fix; neither is used by the reflection render; the water-side
`cCamDirection` is the **main** pass's block — do not feed the reflection pass's camera block to the water.

---

### B5. Oblique near plane at the water plane

#### B5.1 ER reading (INFERRED, superseded in detail by B5.3)

Reflection `cMtxProj` is not `P·M` or `M·P`; third column `(0, -0.9783581, 0.2084579, -42.5861282)`
vs main `(0, 0, 1, -0.5)`:

```
ndc.z = ( -0.9783581·y + 0.2084579·z - 42.5861282 ) / z          (main: 1 - 0.5/z)
```

`y` term → near plane is a plane = oblique near-plane clip at the mirror plane. Reflection depth
compressed into roughly `ndc.z ∈ [0, 0.21]`, not interchangeable with main depth; `cProjDesc` (near 0.5
/ far 750 / fov 0.54 / aspect 1.7778) and `cFOV` identical in both draws.

#### B5.2 Base projection builder `FUN_141c6d430` (CONFIRMED)

`FUN_141c6d430(out, projParams, width, height, outSecond, outAspect)`; from `Update` at `0x141c7a1ae`
with `out = [RSP+0x54]`, `projParams = camera+0x130`, width/height = viewport ints,
`outSecond = camera+0x390` (`0x141c7a173 LEA R15,[RSI+0x390]`, `0x141c7a186 MOV [RSP+0x20],R15`),
`outAspect = camera+0x140`. Non-orthographic path (`param_2[0] & 4 == 0`):

```
fVar14 = cos(fov*0.5) / sin(fov*0.5)              ; = cot(fov/2)          (0x141c6d430 decomp l.53-68)
out[0]  = fVar14 / aspect                          ; 3.6132631/1.7777778 = 2.0324605
out[5]  = fVar14                                   ; 3.6132631
out[10] = (b - a)*far/(far-near) + a               ; a = param_2[6] = 0, b = param_2[7] = 1.0
out[11] = 1.0
out[14] = -(far/(far-near))*near*(b-a)
outSecond[10] = (b - a) + a                        ; = 1.0     <-- what the cbuffer gets
outSecond[14] = -near*(b-a)                        ; = -0.5
outSecond[11] = 1.0 ; outSecond[15] = 0
```

Rest from static zero block `0x1462da274…0x1462da2ac` (`0.0` × 15, `1.0` at `0x1462da2ac`):
`out[1..4] = out[6..9] = out[12..13] = out[15] = 0`.

Main `cMtxProj` = `outSecond` = `(2.0324605, 0,0,0, 0, 3.6132631, 0,0, 0,0, 1, 1, 0,0, -0.5, 0)` →
**infinite-far** variant reaches the cbuffer, `ndc.z = 1 − near/z` (why `cProjDesc.y = 750` never shows in depth).

#### B5.3 The four replaced entries (CONFIRMED, RM)

`clip = p · P`; column 2 = `clip.z` coefficients:

| frame | `P[0][2]` | `P[1][2]` | `P[2][2]` | `P[3][2]` | `P[2][3]` | `P[3][3]` |
|---|---|---|---|---|---|---|
| 100367 | 0 | **−0.9783581** | **+0.2084579** | **−42.5861282** | 1.0 | 0 |
| 125265 | 0 | **−0.9973203** | **−0.0699005** | **−28.3389359** | 1.0 | 0 |
| m01_18345 | 0 | **−0.9676709** | **+0.2522469** | **−30.252346** | 1.0 | 0 |

`P[0][0]`, `P[1][1]` unchanged (`2.0324605`, `3.6132631`); `P[2][3] = 1`, `P[3][3] = 0` unchanged →
`clip.w = z_cam`, `clip.z` row replaced. Changed slots = Lengyel third column, flat **`{2, 6, 10, 14}`**.

```
P[2] = 0 ; P[6] = n_cam.y ; P[10] = n_cam.z + 1 - 1 ; P[14] = d_cam
      with   n_cam·p_cam = d_cam   ≡   y_world = 0.02
```

Verification (100367): `y_world = 0.02` through `V_refl⁻¹` (row 1 `(0, −0.9780294, 0.2084669, −42.5619812)`), scale 1:

```
exact plane (scale 1)   : (0, -0.9780294, +0.2084669, -42.5819812)
captured P column       : (0, -0.9783581, +0.2084579, -42.5861282)
relative deviation      : 3.4e-4 (y), 9.1e-6 (z), 9.7e-5 (w)
```

Form confirmed; engine plane vector carries a `3.4e-4` error on one component → computed by a
second independent path (a copy would agree to float32). Port computes the plane exactly from
`(0,1,0,0.02)` and its own view: reproduces engine to ~3e-4 in `clip.z`, far below one 16-bit depth step.

| point | `ndc.z` |
|---|---|
| `y = 0.02` (any x/z) | `+0.001` / `−0.0001` → **0** |
| `y = 0.50` (camera axis) | `+0.0045` |
| `y = 1.00` | `+0.109` |
| `z_cam = 5000` | `+0.200` (asymptote = `P[2][2] = 0.2085`) |
| below plane (`y = 0`) | **negative** → clipped by near-plane test |

Depth compressed into `ndc.z ∈ [0, 0.21]`; **the oblique projection is the reflection clip** — no
separate clip plane / clip-distance state. The packer also hands the plane to the cbuffer under its own
presence bit (`FUN_141e4ddd0`: `puVar32 = param_1+0x6dc; if ((camera+0x6d8 & 1) == 0) puVar32 = NULL;
if (puVar32) { copy 4 floats; mask |= 7 } else mask |= 6`) — no captured pass needs it; do not rely on it.

---

### B6. Culling and winding (RM §3)

```
terrain.fxh
:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
:2296      SetStateBlock(sbTerrainReflectionCW,  0);
:2297      SetStateBlock(sbTerrainReflectionCCW, 1);
                                        (identical pair at :2321-2322 in TerrainReflectionDetailed)
```

`CullMode` is a keyword of the `.fxo` state-block language: parser `FUN_141ce2c30` inserts it
(`0x141ce3187 LEA` of `0x1451ecf38 "CullMode"`, alongside `ZEnable`/`ZFunc`/… numbered 1, 2, …).

Every terrain technique sets two state-block slots (`:2116-2117`, `:2153-2154`, `:2178-2179`,
`:2206-2207`, `:2228-2229`, `:2252-2253`, `:2274-2275`, `:2296-2297`, `:2321-2322`). Default `sbTerrain`
(`:1984`) has no `CullMode`; `sbTerrainCW` (`:2004`) adds `CullMode = CW` → pair = authored winding vs
the other; parts of the mesh drawn with each.

```
main / shadow / normals depth :  slot 0 = <Block>,      slot 1 = <Block>CW        (:2116-2117, :2206-2207, :2252-2253)
reflection                   :  slot 0 = <Block>CW,     slot 1 = <Block>CCW       (:2296-2297, :2321-2322)
```

Reflection techniques are the only ones with explicit `CW` in slot 0 and `CCW` in slot 1 → cull sides
**swapped** — what a det `−1` view needs (draw face `F` with `¬C`, or same cull with opposite
`FrontCounterClockwise`).

Port rule (RM): keep geometry, index buffers, `cbTerrainRenderParams` unchanged; flip cull side
(toggle `D3D12_RASTERIZER_DESC.FrontCounterClockwise` or swap `D3D12_CULL_MODE_BACK` ↔
`D3D12_CULL_MODE_FRONT`); do **not** disable culling (changes what cliffs hide, through-holes); if the
viewer models the nugget slot index, mirror the swap; depth `LESS_EQUAL` + writes on, oblique range.
**Newer (RD, G9/§10):** viewer terrain PSO is `CullNone`, which "covers both windings" and satisfies the
swapped pair trivially; a future `CullBack` would break it. [RM and RD disagree on CullNone; both kept.]

Not measured: concrete `D3D12_CULL_MODE` in the captured command list (`draws.jsonl` has no rasteriser
state; needs RenderDoc replay `tools\rdc\rd_dump_draw.py`, not run).

---

### B7. `cScreenReflectEnabled` / `cScreenReflectResFactor` (ER §1.4)

Written into `cbPerFrame` by `PackPerFrameConstants` (`0x141e680dd…0x141e6811b`):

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

Only proven exe consumer is the cbuffer field. **It does not size the planar map.**

| target | size | × back buffer |
|---|---|---|
| `616` / `617` (main colour + depth, run 8) | 3840×2160 | 1.0 |
| `2D Render Target 774` (`RT_REFLECTION_MAP_COLOR`) | 3840×2160 | **1.0** |
| `2D Depth Target 775` | 3840×2160 | 1.0 |
| `2D Render Target 776` (`RT_REFLECTION_MAP_TEMP`) | 3840×2160 | 1.0 |
| `417–422` (`cScreenReflectMap` 421, `…NormalMap` 418, post chain) | 1920×1080 | **0.5** |

Frame 100367 `cbPerFrame` (event 7704): `cBackBufferSize = (3840, 2160)`, `cScreenReflectEnabled = 1.0`,
`cScreenReflectResFactor = 0.5`, `cScreenReflectFrameCounter = 100367`. Which code multiplies the
factor into SSR sizes: UNKNOWN (B24.1).

---

### B8. Reflection targets

#### B8.1 Created by the water renderer

`FUN_141ec2550` = water renderer init/resize (called from `0x141ec258e`; resize path `0x141ec5521` calls the same):

```
FUN_141ec2550:
  FUN_141ec29b0(this)           ; ?
  FUN_141ec3510(this)           ; ?
  FUN_141ec3b70(this)           ; <- creates RT_REFLECTION_MAP_COLOR / _DEPTH / _TEMP
  FUN_141ec4c30(this)           ; <- loads water_physical_waves.fx (+0x78) and water_reflection.fx (+0x80)
```

`FUN_141ec3b70` (CONFIRMED):

```
0x141ec3cfb  MOV dword ptr [RSP+0x54],0x2        ; descriptor field
0x141ec3d03  MOV dword ptr [RSP+0x60],0x8        ; descriptor field
0x141ec3d0b  MOV qword ptr [RSP+0x58],0x1b       ; 27
0x141ec3ce5  MOVSS XMM0,dword ptr [R12+0xf0]     ; R12 = [0x1462bc5e8], size source
0x141ec3cef  MOVSS dword ptr [RSP+0x64],XMM0     ; size slot A
0x141ec3cf5  MOVSS dword ptr [RSP+0x68],XMM0     ; size slot B
0x141ec3d33  LEA RDX,[0x14520de18]  'RT_REFLECTION_MAP_COLOR'   (name, len 0x17)
0x141ec3d44  MOV dword ptr [RSP+0x50],0x3        ; mip count = 3
0x141ec3d50  MOVSS XMM0,dword ptr [R12+0xf0]
0x141ec3d5a  MOVSS dword ptr [RBP-0x2c],XMM0     ; depth size slot A
0x141ec3d5f  MOVSS dword ptr [RBP-0x28],XMM0     ; depth size slot B
0x141ec3d73  MOV dword ptr [RBP-0x34],0x3        ; mip count = 3
0x141ec3d95  LEA RDX,[0x14520de30]  'RT_REFLECTION_MAP_DEPTH'
0x141ec3ef6  LEA RDX,[0x14520de48]  'RT_REFLECTION_MAP_TEMP'
```

Mip count 3 confirmed twice (`0x141ec3d44`/`0x141ec3d73` + capture `mips: 3` on 774/776). Format enum
values (`8`, `0x1b`, `2`) not decoded; DXGI formats are from the capture. Same function creates
`RT_WATER_PARTICLES_MAP_*` (water spray, not reflection). The pair object is stored at
`*(longlong**)(param_1+0xc8)`. (RD cites the creator as `FUN_141c3b70` at `0x141ec3d33`/`0x141ec3d95`,
as written in RD.)

#### B8.2 Formats and sizes (capture, CONFIRMED)

| SRV name | texture | format | size | mips | view |
|---|---|---|---|---|---|
| `cReflectionColorMap` | `ResourceId::774` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | 2D SRV (view format not reported — B24.1) |
| `cReflectionDepthMap` | `ResourceId::775` | `D32S8_TYPELESS` (read as `Texture2D<float>`, i.e. `D32_FLOAT` view) | 3840×2160 | 1 | 2D depth SRV (view format UNKNOWN) |
| `cTexture0` (blur input) | `ResourceId::774` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | — |
| blur output | `ResourceId::776` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | RTV, no depth |

161 water draws (events 18847–19169) bind 774 + 775 and render into `616`/`617`. All 161 bind **774**;
none binds 776.

---

### B9. Water-side register resolution and bind (ER §2.1)

`FUN_141d1bc80` resolves handles per technique-set; for the main view (`param_2 == [0x1462bc658+0x30]`)
and only when `[param_2+0x150]` is set:

| handle slot | name string | store |
|---|---|---|
| `this+0x18` | `cWaterFlowMap` `0x1451f6c30` | `0x141d1bd70` |
| `this+0x20` | `cUnderwaterHeightMap` `0x1451f6c40` | `0x141d1be30` |
| `this+0x28` | **`cReflectionColorMap` `0x1451f6c00`** (`LEA` at `0x141d1be3e`) | `0x141d1bef0` |
| `this+0x30` | **`cReflectionDepthMap` `0x1451f6c18`** (`LEA` at `0x141d1befe`) | `0x141d1bfb0` |
| `this+0x38` | `cPerlinNoiseTex` `0x1451f6c80` | … |
| `this+0x40` | `cWaveHeightsFFT` `0x1451f6c90` | … |
| `this+0x48` | `cFFTLargeWavesStaging` `0x1451f6c58` | … |

Ocean pass (`0x141c396f0` thunk: `JMP 0x141d1a460`) binds from the group at `[waterRenderer+0xc8]`:

```
0x141d1a4d7  MOV RBP,qword ptr [R8 + 0xc8]        ; R8 = [0x1462bc748] (render globals) → reflection group
0x141d1a61f  MOV RCX,qword ptr [RBX + 0x28]       ; handle = cReflectionColorMap
0x141d1a62b  MOV RDX,qword ptr [RBP + 0x8]        ; group member 0 = colour texture
0x141d1a63b  XOR R8D,R8D                          ; descriptor slot 0
0x141d1a643  CALL qword ptr [RAX + 0x10]          ; bind
0x141d1a646  MOV RCX,qword ptr [RBX + 0x30]       ; handle = cReflectionDepthMap
0x141d1a652  MOV RDX,qword ptr [RBP + 0x48]       ; group member 1 = depth texture
0x141d1a662  MOV R8B,0x1                          ; descriptor slot 1
0x141d1a66a  CALL qword ptr [RAX + 0x10]          ; bind
             (then 0x141d1a66d → +0x18 cWaterFlowMap, 0x141d1a68a → +0x20 cUnderwaterHeightMap,
              0x141d1a6a7 → +0x38 cPerlinNoiseTex)
```

`+0xc8` = where `FUN_141ec3b70` stored the pair → the object that owns the map is the one the water
samples (exe-side confirmation of 774/775). Surface recorded via `0x141d1aa10` (ocean water draw, 23 KB,
builds per-draw `cbWater`) twice:

```
FUN_141d1aa10(param_1, plVar1, lVar5, 0);
FUN_141d1aa10(param_1, plVar1, lVar5, 1);
```

→ 161 `water_ocean.fx` draws from one pass. Shipped (`constants_water.fxh:76-77`):

```
shared Texture2D        cReflectionColorMap;   // Reflection color buffer
shared Texture2D<float> cReflectionDepthMap;   // Reflection depth buffer
```

RD: ocean ps **t9 = 774** (measured register for the colour map); depth register not measured.

---

### B10. `water_reflection.fx` — the blur and the mip chain

Shipped `reference\shaders\1800\data\shaders\fx\water_reflection.fx`. Loaded at
`0x141ec4d9e LEA RDX,[0x14520dfc0]` (UTF-16 `data\shaders\fx\water_reflection.fx`) into the technique
set at `waterRenderer+0x80` (`FindTechniqueSetByName`, `0x141ec4c30`).

#### B10.1 Technique and dispatch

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
water_reflection.fx:36-40   vsWaterReflection: output.Position = float4(input.Position, 1.0)  // full-screen, no transform
```

Measured: `DrawInstanced`, **6 indices**, 1 instance, no depth, target `776`, VS `ResourceId::1552` /
PS `ResourceId::1553`, two draws (16669, 16681).

Exe dispatch site UNKNOWN. Not it: `0x141d1b850` / `0x141d1ba30` / `0x141d1ce40` = **water-effects
(`water_effects.fx`) pass** — bind the second handle set of `0x141d1bc80` (`cParticlesMap0/1/2`
`0x1451f6cf0/…d48/…d58`, `cStencilBuffer` `…d28`, `cDepthBuffer` `…d38`, `cDepthBufferCopy` `…d78`,
`cDiffuseMap0` `…d90`, `cbWaterEffects` `…d68`), gated by the water-particle flag `[0x1462bc5e8+0xf4]`
(`0x141d1ba30`), set `96/96/9216/0.0104167` (= 1/96) at `this+0x1d0…0x1dc`, draw techniques 1,2,3 of the
water-effects set (`0x141d1ce40` → `BeginTerrainTechnique([0x1462bc658]+0x38, 1|2|3)`) = INVENTORY pass
52 (`water_effects.fx`, `RT534–536`).

#### B10.2 The 10 taps (`water_reflection.fx:50-69`)

```
texelSize  = 1/texSize
texCoords  = input.TexCoord + float2(0, texelSize.y * 2.0)      // global +2 texel upward shift
offsets[0] = ( 1,  0)·texel      offsets[5] = (0,  -4)·texel
offsets[1] = ( 0,  1)·texel      offsets[6] = (0,  -7)·texel
offsets[2] = ( 1,  1)·texel      offsets[7] = (0, -10)·texel
offsets[3] = ( 0, -1)·texel      offsets[8] = ( 3,  0)·texel
offsets[4] = ( 0, -2)·texel      offsets[9] = (-3,  0)·texel
```

`SAMPLETEXTURE2D_LOD(cTexture0, cPointClampSampler, RENDERTARGETCOORDS2D(texCoords + offsets[i], false), cMipMapLevel)`
— **point** clamp, LOD = `cMipMapLevel`, crop off. (RP summary: "downward smear (1, 2, 4, 7, 10 texels)".)

#### B10.3 Alpha rule (`water_reflection.fx:71-92`)

```
output.Color = 0;
colorSampleCount = 0;
for i in 0..9:
    s = sample at tap i
    useSample = step(0.001, s.a)          // 1.0 when alpha >= 0.001
    output.Color.rgb += s.rgb * useSample
    colorSampleCount += useSample
    output.Color.a   += s.a               // alpha accumulates over ALL taps
output.Color.rgb /= (colorSampleCount + 0.0001)
output.Color.a   /= 10.0
```

RGB = mean of taps with alpha ≥ 0.001; A = mean over all 10. Comment `:79`: "only use sample colors
where alpha channel is present".

No hidden constant (exe): `0.001f` occurs 8 times (`0x141fb5ba0`, `0x144eeb5d0`,
`0x144f14260/64/68/6c`, `0x14550d460`, `0x145e5d350`). RIP-relative float-load scan (`F3 0F 10`,
`F2 0F 10`, `0F 28`, `66 0F 6F`, `C5 FA 10`, `C5 F8 28` with `mod=00 rm=101`) over all executable
sections: readers only for `0x14550d460`, **42 sites**, none in `0x141d1a460`, `0x141d1a1b0`,
`0x141d1aa10`, `0x141d1b850`, `0x141ec3b70`, `0x141ec4c30`, `0x141c39500`, `0x141de4c10`. The shader
uses only `cbWaterReflection`. `0.001`, 10 taps, 2-texel shift, `+0.0001`, `/10` are shader-side only;
port verbatim.

#### B10.4 `cMipMapLevel` — root constant 12

```
water_reflection.fx:9-12
root_constant12 cbuffer cbWaterReflection
{
    float cMipMapLevel;
}
```

`cbWaterReflection` string (`0x145200bb0`) has **zero** exe references — written as root 32-bit
constant slot 12. Capture: `cbWaterReflection` = `ResourceId::1551`, offset **0** in both blur draws
(vs `cbPerFrame` at offset `219283456` in a ~209 MB ring).

| source | first draw | second draw |
|---|---|---|
| ER (2026-11-13) | `0.0` (`100367` ev 16669, `125265` ev 17395, `m01_frame18345` ev 9453) | not recoverable from `blocks.jsonl` (same buffer+offset, dumped once); RP records 1; loop bound `0..2` vs `0..1` UNKNOWN — 2 draws for a 3-mip target |
| RD (2026-11-14, newer) | **0.0** | **1.0** — CONFIRMED (8 frames for the two draws) |

#### B10.5 Where the blur goes — superseded readings

| reading | doc / date | status |
|---|---|---|
| "run 7 is the soften pass … the water samples the softened map" | RP plan / INVENTORY | wrong (ER) |
| water samples **raw** 774; blur writes 776; no draw samples 776; whether `776 → 774` is copied between 16681 and 18847 UNKNOWN (copies are not draws); matters because `water_ocean.fx:411` samples LOD `roughness ∈ [1.0, 2.25]` needing valid mips 1, 2 | ER, RP §1 (2026-11-12/13) | superseded |
| **each blur result is `CopyTextureRegion`'d back into mips 1 and 2 of the colour map**; events 16669/16673/16681/16685; temp is scratch; ocean samples 774 | RD, `ENGINE-WATER.md:31-32` #7/#8 (2026-11-14) | **current, CONFIRMED** |

Blur viewport (RD §1.3, **INFERRED**): `CopyTextureRegion` does not resample, so each draw must render a
**mip-sized** viewport (mip 1 = 1920×1080, mip 2 = 960×540 at 4K), `cMipMapLevel` selecting the input
LOD from 774. Not in recorded blocks; if both cover full 3840×2160, blur cost ×4. Check: viewport of
events 16669/16681 (`tools\rdc\rd_dump_draw.py`, not run). After the port (B17): consistent with the
copies (a full-res blur would cover the region four times over and the copy would show it), still no replay.

---

### B11. Water-side sampling formula

#### B11.1 Inputs and helpers (RM §5)

| input | source |
|---|---|
| `cMtxViewProjTex` | `constants.fxh:232 float4x4 cMtxViewProjTex;` — **main** camera world→`[0,1]²` texture projection (y flipped) |
| `cCamPosition` | main camera eye |
| `cCamDirection` | main camera direction (bug of B4.4 never reaches water) |
| `cReflectionColorMap` | `RT_REFLECTION_MAP_COLOR` (`R16G16B16A16_FLOAT`, 3 mips) — `constants_water.fxh:76` |
| `cReflectionDepthMap` | `RT_REFLECTION_MAP_DEPTH` (`D32S8_TYPELESS`, read as float) — `constants_water.fxh:77` |
| `cViewportCropFactor` | `constants.fxh:93 float2 cViewportCropFactor;` — water-target crop; **1,1 in the viewer; port prints that it skips the crop** |

```
SAMPLETEXTURE2D_LOD   (defines.fxh:150)  = Tex.SampleLevel(Sampler, coords, mip)
SAMPLEDEPTH           (defines.fxh:167)  = Tex.SampleLevel(Sampler, coords, 0)
RENDERTARGETCOORDS2D  (defines.fxh:193)  = crop ? coords * cViewportCropFactor : coords
WATER_COORDINATE_CROPPING (water_ocean.fx:31) = true      → the crop multiply is ACTIVE in the engine
AbsPow(f,e)           (functions.fxh:27) = pow(abs(f), e)
DecompressLDR         (functions.fxh:90-100) = identity if HDR_ENABLED, else rgb * 4.0
```

#### B11.2 Vertex (`water_ocean.fx:190-202`)

```
PosWS            = (posLocal * cMtxOceanWorld).xyz                      :190
PositionReflectTS = ( float4(PosWS.x, -max(0, PosWS.y), PosWS.z, 1)     :202
                     * cMtxViewProjTex ).xyw
```

`float3 PositionReflectTS : TEXCOORD(7)` (`:65`) → `.xyw` = `(clip.x, clip.y, clip.w)`; PS divides by
`.z` = perspective divide. `-max(0, y)` mirrors about **`y = 0`** while the engine's mirror plane is
`y = 0.02` — a 0.02 discrepancy the shader bakes in; reproduce, do not fix.

#### B11.3 Pixel (`water_ocean.fx:339-427`)

```
pixelToCamWS     = normalize(cCamPosition.xyz - PosWS.xyz)                       :339
reflectedViewWS  = reflect(-pixelToCamWS, normal)                                 :340
roughness        = 1.0 + roughnessNoise * 1.25                                    :352   (1.0 .. 2.25)
reflectionOffsetFactor  = (1.0 - saturate(distToPixelWS / 256.0)) * 0.2           :355-356
reflectionOffsetFactor += pow(saturate(-dot(reflectedViewWS, pixelToCamWS)), 8) * 0.5   :360

PositionReflectTS.xy /= PositionReflectTS.z     ;  == / clip.w, [0,1] texture space  :404
reflectionCoord       = PositionReflectTS.xy + normal.xz * reflectionOffsetFactor           :406
reflectionDepth       = cReflectionDepthMap.SampleLevel(cPointClamp, CROP(reflectionCoord), 0)   :407
reflectionCoordOffset = float2(0, saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth)  :408
reflectionCoord       = CROP(reflectionCoord - reflectionCoordOffset)                       :409
reflectionMap         = DecompressLDR(cReflectionColorMap.SampleLevel(cLinearClamp, reflectionCoord, roughness))  :411
planarReflection      = pow(abs(normal.y), 1.0 + roughness * 32.0)                          :414
reflectionMapAlpha    = min(0.9, reflectionMap.a * planarReflection)                        :415
reflectHorizonFactor  = 1.0 - pow(1.0 - abs(pixelToCamWS.y), 4)                             :423
reflectionMapAlpha   *= reflectHorizonFactor * 0.4 + 0.6                                    :425
reflectionColor       = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)              :427
```

[RP cites the same water-side block as `water_ocean.fx:413-429` and "divide by `.z`" at `:413-414`;
RM/RD cite `:404-427`. RM/RD line numbers are newer.]

Notes:
- `CROP(x) = x * cViewportCropFactor` (`:31` true); `(1,1)` in viewer → print as skipped engine step.
- `reflectionCoordOffset` is a vertical screen-space shift `saturate(dot(cCamDirection.xz, n.xz)) · 0.5 · reflectionDepth`
  (map slides down where the wave tilts away from the view) → `RT_REFLECTION_MAP_DEPTH` not optional.
- `min(0.9, …)` (`:415`) is the engine's clamp; keep, not a viewer parameter. RP: map alpha is the water mask.
- LOD `roughness ∈ [1.0, 2.25]` with 3 mips (0..2). The **sky** cubemap uses `roughness * maxMipMapLevels`
  (4.0, "5 mip levels", `:353`) — different resource, do not mix.
- `DecompressLDR` ×4.0 only without `HDR_ENABLED`. Target is `R16G16B16A16_FLOAT` written by the same
  `psTerrain`; use the same compile flag for terrain compress and this decompress; print choice. Identity
  expected for a float target (INFERRED from the format).
- `reflectionSky` (`:366-401`) = sky-cubemap + fake-cloud approximation; port keeps it and replaces
  `reflectionColour = reflectionSky` with the `lerp`.
- Viewer reflect amount `reflectAmount = fresnel * (0.6 + shadowFinal * 0.4)` matches `water_ocean.fx:528`.

---

### B12. Cross-reference exe ↔ data ↔ capture (ER §4)

| fact | exe | shipped data | capture | agree? |
|---|---|---|---|---|
| planar map is a separate scene run | pass 8, 5 stages (`0x141c38cc9…`) | `RenderTarget = RTT_REFLECTION` in 8 effects | 109 draws, 16115–16656 | **yes** |
| run order | terrain stage first (stage 1 → callbacks) | — | 16115 = first draw, terrain | yes |
| mirror camera | ER: not located (RM: `FUN_141c79ff0`, B4.2) | `cMtxViewProjUnmirrored`, `water_ocean.fx:202` | eye/lookAt Y negated, `cbTerrainRenderParams` identical | **yes** |
| clip at water plane | ER: not located | — | `cMtxProj` has a Y term | consistent, code UNKNOWN |
| colour target | `RT_REFLECTION_MAP_COLOR` `0x14520de18` | `RTT_REFLECTION` | 774 = `R16G16B16A16_FLOAT` 3840×2160, 3 mips | **yes** |
| mip count 3 | `0x141ec3d44 MOV [RSP+0x50],3`, `0x141ec3d73` | — | `mips: 3` on 774 and 776 | **yes** |
| depth target | `RT_REFLECTION_MAP_DEPTH` | — | 775 = `D32S8_TYPELESS` 3840×2160 | yes |
| blur output | `RT_REFLECTION_MAP_TEMP` `0x14520de48` | `RTT_WATER_REFLECTION` | 776, same format/size/mips | **yes** |
| blur input | group member 0 (`[+0xc8]+8`) | `Texture2D cTexture0` | `cTexture0` = 774 | **yes** |
| water samples colour | `[+0xc8]+8` → slot 0 | `constants_water.fxh:76` | 161 draws bind 774 | **yes** |
| water samples depth | `[+0xc8]+0x48` → slot 1 | `constants_water.fxh:77` | binds 775 | **yes** |
| `cScreenReflectEnabled` | `0x141e68100` (`[0x1462bc798]+0x70]+0x8`) | — | 1.0 | yes |
| `cScreenReflectResFactor` | `0x141e6810f` (`…+0xc`) | — | 0.5, planar map 1.0× | yes (re-scopes the field) |
| `cMipMapLevel` | root constant 12, one float | `water_reflection.fx:9-12` | 0.0 on first of 2 draws (RD: 0.0/1.0) | consistent |

[ER row "run order: terrain stage first" vs RM/ER-§5 "model → prop → terrain → cloth → particle":
terrain is the first stage with draws on the captured frame; registration order puts model and prop
before it. Both kept.]

---

### B13. Corrections ledger (reflection)

#### B13.1 Current corrected facts (RD §1.1, 2026-11-14)

| # | fact | evidence | class |
|---|---|---|---|
| 1 | **Only terrain drawn into the reflection** in every capture — 109 `vsTerrain`/`psTerrain#3` draws (events 16102-16656 in 100367); no model/prop/particle draw targets 774. Pass registers five stages, content is terrain | `ENGINE-WATER.md:30` (#6); `OCEAN.md` §5.6.1 (`0x141c38cc9…0x141c38d69`) | CONFIRMED (15 captures) |
| 2 | **Colour map full resolution** (3840×2160, scale 1.0) with **3 mips**; `cScreenReflectResFactor` 0.5 = **SSR** (1920×1080) | `ENGINE-WATER.md:31` (#7); `OCEAN.md` §5.6.5; `0x141ec3d44` / `0x141ec3d73` | CONFIRMED |
| 3 | **`psWaterReflection` runs twice** into temp (no depth), `cMipMapLevel` **0.0 then 1.0**; **each result `CopyTextureRegion`'d into mips 1 and 2 of the colour map** | `ENGINE-WATER.md:31` (#7), `:32` (#8); events 16669/16673/16681/16685 | CONFIRMED (8 frames for the two draws) |
| 4 | **Ocean samples colour map (774), not temp**; `cReflectionColorMap` = 774, `cReflectionDepthMap` = 775 (separate `D32S8`); temp is scratch | `ENGINE-WATER.md:32` (#8); ocean ps t9 = 774; `FUN_141c3b70` at `0x141ec3d33`/`0x141ec3d95` | CONFIRMED |
| 5 | `cMipMapLevel` = **root constant slot 12** | `water_reflection.fx:9-12`; `OCEAN.md` §5.6.6 | CONFIRMED |
| 6 | **Camera** mirror about **`y = 0.02`** (`V_mirror = R(0.02)·V_main`, `det = -1`); projection **oblique-clipped** replacing `P{2,6,10,14}` | `OCEAN.md` §5.6.2-§5.6.3, `h = 0.02000119 / 0.01999980 / 0.01999471`, `max|P_oblique − captured| < 1e-3` | CONFIRMED (capture + `constants.fxh:235`) |
| 7 | Reflection techniques **swap the cull side** (slot 0 `CW`, slot 1 `CCW`) — only terrain techniques that do | `terrain.fxh:2026`, `:2034`, `:2296-2297`, `:2321-2322` | CONFIRMED |
| 8 | Blur = 10 **point** taps, **+2 texel upward shift**, RGB mean of `alpha ≥ 0.001`, A mean of all 10, `+0.0001` epsilon | `water_reflection.fx:50-92` | CONFIRMED |

#### B13.2 Superseded statements (with the doc that corrects them)

| old statement | where | corrected by |
|---|---|---|
| `cScreenReflectResFactor` 0.5 → half-res reflection map; "R16G16B16A16_FLOAT at `0.5 x` the client size" | RP (earlier version §1 table, §2 step 1) | ER: 774/776 = full back buffer; 0.5 = SSR (418/419/421 = 1920×1080). RP current text already says full size |
| "run 7 is the soften pass … water samples the softened map" | RP / INVENTORY | ER: water samples raw 774; then RD: blur → copied into 774 mips 1/2 |
| "two draws … `cMipMapLevel` 0 and 1" | RP | ER: only 0 extracted; RD: 0.0/1.0 CONFIRMED |
| "draw opaque content with world Y negated and culling flipped" (mirror geometry) | RP (earlier §2 step 2) | ER: **falsified**; port camera mirror + oblique near plane + CW/CCW state blocks |
| mirror plane exactly `y = 0` | RP §1, §2 step 2; ER §1.3 | RM: `y = 0.02` (3/3 frames); `cCamPosition` exact negation made 0 look right; engine's own `0.04` inconsistency |
| up "mirrored or kept `(0,1,0)`"; ER §5 recipe `up = (0,-1,0)`, `view = LookAt(...)` recomputed | RP; ER §5 | RM: neither; view = `R(h)·V_main` (det −1); rebuilt look-at does not reproduce capture |
| projection oblique (INFERRED) | RP, ER | RM: confirmed in form and numbers; depth `[0, 0.21]`; near plane = clip |
| `cbTerrainRenderParams` unchanged / mirror camera | ER, RP | reconfirmed (RM) |
| — | — | RM new: engine writes wrong `cCamDirection` (`y = eye.y`); never read it in reflection run |
| — | — | RM new: reflection techniques swap the two terrain state-block slots (`:2296-2297` vs `:2116-2117`) |
| "the planar map content: model → prop → terrain → cloth → particle" | RM, ER | RD: content terrain only in all 15 captures (order list stays correct) |

---

### B14. Port plans

#### B14.1 RP plan (2026-11-12, superseded in parts — see B13.2)

1. Reflection target: `R16G16B16A16_FLOAT` at client size (full back buffer), 3 mips, plus `D32S8`
   depth, plus temp colour target. `cScreenReflectResFactor` does not apply.
2. Reflection run with mirrored camera — eye and look-at `y → -y`, view second row negated,
   `cMtxViewProjUnmirrored` kept — and an oblique near plane at `y = 0` [superseded: 0.02].
   `cbTerrainRenderParams` unchanged. Culling follows the sign flip (`terrain.fxh:2296-2297` draws both).
   Viewer already has the draw loops.
3. Soften: port `psWaterReflection` verbatim into `Shaders/WaterReflection.hlsl`, two draws
   (`cMipMapLevel` 0 and 1, root constant 12) into temp; water samples the raw map [superseded: mips 1/2 copied back].
4. Water binding: raw colour map + reflection depth at two new t-registers; `positionReflectTS` in
   `WaterPS` per `:413-429`; replace `reflectionColour = reflectionSky` with
   `lerp(reflectionSky, reflectionMap, alpha)`.
5. Print: full-res target, three mips, blur target built but not sampled, anything not bound; engine
   crops map to water area — viewer may skip crop and say so.

#### B14.2 ER port order (2026-11-13; step 2 superseded by B14.3)

1. Targets (sizes from `cbPerFrame.cBackBufferSize`, not `cScreenReflectResFactor`):

| target | format | size | mips | use |
|---|---|---|---|---|
| reflection colour | `R16G16B16A16_FLOAT` | back buffer | 3 | raw scene, mip 0 written by the run |
| reflection depth | `D32_FLOAT` (engine: `D32S8_TYPELESS`) | back buffer | 1 | read as `Texture2D<float>` |
| reflection temp | `R16G16B16A16_FLOAT` | back buffer | 3 | blur output, mip per draw |

2. Mirror camera (ER version, superseded):

```
eye    = main.eye;    eye.y    = -eye.y          // plane y = 0, exact negation
lookAt = main.lookAt; lookAt.y = -lookAt.y
up     = (0, -1, 0)                              // reproduces the captured basis and the row-1 negation
view   = LookAt(eye, lookAt, up)                 // recomputed, not copied-and-negated
proj   = main.proj with the near plane = the world plane y = 0 (oblique/near-plane clip)
cbCamera = { view, proj, viewProj = view*proj, viewProjTex, cMtxViewProjUnmirrored = main }
```

   Main per-object matrices (no `-1` scale). CW/CCW pair (`terrain.fxh:2296-2297`).
3. Pass order: model (0) → prop (2) → terrain (1) → cloth (5) → particle (10). Terrain alone covers the
   captured frame: groups 3 and 4, `TerrainReflectionSimple` then `TerrainReflectionDetailed`, both
   `RenderTarget[0..1] = RTT_REFLECTION`.
4. Soften: one full-screen 6-vertex draw per mip; input raw colour; output temp, one RTV per mip;
   `ZEnable = FALSE`, point clamp, no depth; root 32-bit constant slot 12 = float(mip); taps + alpha rule unchanged.
5. Water surface:

```
sample colour : LOD = roughness = 1.0 + roughnessNoise*1.25          (water_ocean.fx:352,411)
sample depth  : SAMPLEDEPTH at (reflectionCoord - offset)            (water_ocean.fx:407-409)
lookup        : positionReflectTS = (x, -max(0,y), z) · MtxViewProjTex, then .xy / .z   (:202, :404)
blend         : reflectionMapAlpha = min(0.9, a·|n.y|^(1+roughness·32)) · (reflectHorizonFactor·0.4+0.6)
                reflectionColor    = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)   (:415-427)
```

6. Print (`RenderOmission`/`Log.Info`): target size and source (`cBackBufferSize`), mip count, per-draw
   `cMipMapLevel`, mirror-plane height (engine constant, not data).

Do not: substitute SSR/cubemap; mirror geometry; size by `cScreenReflectResFactor`; sample raw where
engine samples blurred without saying so.

#### B14.3 RM recipes (exact)

Step 1 — mirrored view:

```csharp
// main camera, engine layout (row-vector, clip = p·V; verified against event 16710)
V = new float4x4(
    right.x, up.x, fwd.x, 0,
    right.y, up.y, fwd.y, 0,
    right.z, up.z, fwd.z, 0,
    -dot(right, eye), -dot(up, eye), -dot(fwd, eye), 1);
//   right = normalize(cross((0,1,0), fwd)); up = cross(fwd, right); fwd = normalize(lookAt - eye)

const float MirrorHeight = 0.02f;                 // engine constant, see B24.1; print it
V_mirror = V * M_mirror;                          // M_mirror below, NOT a re-built look-at
// M_mirror = { 1,0,0,0,  0,-1,0,0,  0,0,1,0,  0,2*MirrorHeight,0,1 }
```

`cMtxViewUnmirrored` = `V`, `cMtxViewProjUnmirrored` = `V · P_oblique` (measured `max diff 0.2` against
`V_main · P_oblique`, i.e. same product with the eye's `+0.04`); `cMtxViewProjTex` for water is the
main camera's (water draws use main `cbCamera`).

Step 2 — oblique projection:

```csharp
// P = the camera's infinite-far projection exactly as FUN_141c6d430 builds it (B5.2)
// n_cam,d_cam = world plane (0,1,0,-0.02) in camera space of the MIRRORED view:
//   n_cam = (0,1,0) · V_mirror.rot ;  d_cam = 0.02 - dot(n_cam, eye_mirror)   -- or reuse the row:
//   n_cam = V_mirror.row1.xyz ; d_cam = -(dot(n_cam, eye_mirror) - 0.02)
P_oblique = P;
P_oblique.M02 = 0f;            // n_cam.x        (=0 for a y-plane; keep the general slot)
P_oblique.M12 = n_cam.y;
P_oblique.M22 = n_cam.z;       // + 1 - bias, bias = 1  ->  the raw z, as measured
P_oblique.M32 = d_cam;
// M23 (clip.w coefficient) and M33 stay (1, 0)  -- the measured P[2][3]=1, P[3][3]=0
```

Assert: `ndc.z(y_world = 0.02) ≈ 0`, `max|P_oblique − captured| < 1e-3` for 100367.

#### B14.4 RD implementation plan (steps 1-5, 2026-11-14)

Step 1 — targets (G2). `Rendering/Dx12Viewer.Water.cs` (or new `Passes/ReflectionTargets.cs`), at `_width × _height`:
- colour `R16G16B16A16_FLOAT`, `MipLevels = 3`, `AllowRenderTarget | AllowSimultaneousAccess`, default heap;
- depth `D32_FLOAT` (1 mip) — engine `D32S8_TYPELESS` read as float; terrain PSO declares `D32_Float`
  (`Pipelines.cs:286`); reflection techniques test no stencil (`terrain.fxh:2026/2034`:
  `ZEnable/ZFunc/ZWriteEnable` only) → behaviourally identical; **print the deviation**;
- temp: same as colour, 3 mips.
Recreate on resize like `_sceneColor`. Cost 0 ms/frame; VRAM 202 MiB at 3840×2160 [§5.1 says ≈200.4],
50 MiB at 1920×1080; one allocation and one clear per frame.

Step 2 — mirrored-camera terrain render (G1):
- `V_mirror = R(0.02) · V_main`, `R(h) = {1,0,0,0, 0,-1,0,0, 0,0,1,0, 0,2h,0,1}`; `P_oblique` = infinite-far
  projection with `P{2,6,10,14}` = plane in mirrored camera space (`OCEAN.md` §5.6.3). Assert
  `ndc.z(y=0.02) ≈ 0`, `ndc.z(∞) ≈ P[2][2]`. In `Rendering/Dx12Viewer.Frame.cs` next to `BuildConstants`.
- Second PSO only when `_msaaSamples > 1`: `SampleDescription(1,0)`, same shaders/formats, `CullNone`;
  at `_msaaSamples == 1` reuse `_terrainPipeline`.
- `DelegatePass("reflection")` in `frame.setup` after `shadow` (`Frame.cs:434-438`): own root signature +
  heap, upload `BuildConstants(aspect, _lightDirection, mirrorViewProjection)`, bind RTV/DSV, clear both,
  `RSSetViewport(0,0,_width,_height)`, `ExtractFrustum(mirrorVP)`, `DrawTerrainGeometry`, transition colour
  to `PixelShaderResource`.
- Content terrain only; print model/prop/cloth/particle not drawn and why (15 captures).
- Cost ≈ one extra terrain pass: viewer's measured span 66–69 ms on `benchmark_island` with per-pixel
  material path (`TERRAIN-BAKE-PORT.md:9-17`, RTX 4090); far below 1 ms with shipped baked path.
  Reflection runs *Simple* (no tessellation) → ≤ main terrain span. Whole cost of the feature.

Step 3 — blur + copies (G3):
- `Shaders/WaterReflection.hlsl`: `vsWaterReflection` (`output.Position = float4(input.Position,1)`),
  `psWaterReflection` verbatim from `water_reflection.fx:50-92`.
- Two draws into temp, viewport mip 1 / mip 2 size, `cMipMapLevel` 0.0 then 1.0 as root 32-bit constant
  (slot 12 in engine → own root constant here).
- Two `CopyTextureRegion(temp, mipN → colour, mipN+1)`, one barrier. Water samples colour map (774), never temp.
- Cost: 10 point fetches over `2.07M + 0.52M` px at 4K = 25.9 M fetches, ~207 MB read, expected ≲0.4 ms;
  copies 20.8 MB, ≲0.05 ms (predicted). Full-res blur ×4.

Step 4 — water side (G4-G7), `Shaders/Water.hlsl`:
- `Texture2D<float4> reflectionColorMap : register(t9)`, `Texture2D<float> reflectionDepthMap : register(t10)`;
  `waterClamp` (linear+clamp, `constants.fxh:353`) and point+clamp. t9 = engine's measured register; t10
  viewer's choice, printed.
- `waterEdge.y` = 1 when both bound (`WaterPass.cs:331`).
- Port B11.3 verbatim; `PositionReflectTS = mul(float4(PosWS.x, -max(0,PosWS.y), PosWS.z, 1), viewProjection).xyw`
  — row-vector as VS (`Water.hlsl:196`), **main** camera matrix.
- `reflect(-pixelToCam, normal)` for `reflectedViewWS` (fix flat-normal at `:581`).
- `CROP` identity printed as skipped; `DecompressLDR` identity for float target, paired with terrain PS compress flag, printed.
- `Passes/WaterPass.cs`: table single range `t40..t58` base 40 (`:545`, `TableDescriptors = 19`, heap
  162..180); add second range base 9, count 2, heap slots **184/185** (181, 183 are surf UAVs, `:89-92`);
  `WriteReflectionSrvs(srvHeap, colour, depth)`; `SetReflectionBound(bool)`; `target[33]`.
- `Environment/WaterSettings.cs:100-101`: replace `water.reflection.sky` omission when bound; keep narrower
  ones for sky cubemap (still unbound) and crop skip.
- Cost: +1 `SampleLevel` (LOD roughness) + 1 point depth fetch per water pixel, inside `sky+water` span.

Step 5 — marks: `Rendering/Dx12Viewer.Diagnostics.cs:92-94`: `GpuMarks` 9 → 11; `GpuSpans` gains
`"reflection"` and `"blur+copy"` (index-parallel, execution order); `Frame.cs` `GpuMark` around steps 2, 3. Cost 0.

#### B14.5 What must not happen (RP §3, ER)

- No SSR or cube-map substitute; no geometry mirroring (camera is mirrored, `cbTerrainRenderParams` unchanged).
- Do not fake the water-side depth offset: it reads the reflection depth.
- No reflection where water is not drawn (map alpha = water mask; `min(0.9, ...)` is engine's clamp).

---

### B15. Viewer state before the port, gaps, cost (RD)

#### B15.1 Verdict (state before port)

Viewer had **no planar reflection** — no target, no second render, no blur, no reflection texture
declared; reflection term = sky scattering along a flat-normal reflected direction + fake cloud noise;
pass sets `target[33] = 0` (`WaterPass.cs:331`). Gap: terrain-only mirrored render at full size (RGBA16F,
3 mips) + separate D32S8 depth; two `psWaterReflection` draws copied into mips 1 and 2; five-term water
lookup (offset, depth slide, LOD = roughness, alpha `min(0.9, a·|n.y|^(1+32r))·(h·0.4+0.6)`). Cost =
one extra full-res terrain pass; VRAM ≈202 MiB at 3840×2160 = viewer default `--size` (`Options.cs:19-20`).

#### B15.2 Viewer sites (read)

| site | content | proves |
|---|---|---|
| `src/IslandEditor.Viewer/Passes/WaterPass.cs:331` | `target[33] = 0f; // no planar reflection target is bound` | `waterEdge.y` flag (`Water.hlsl:44`) hard-coded 0 |
| `Shaders/Water.hlsl:138-140` | comment: planar target terrain-only and not bound, no reflection texture declared | no `Texture2D` for colour/depth |
| `Shaders/Water.hlsl:568-613` | `float3 reflectionColour = colour;` … `reflectionSky = ComputeSkyColorHelper(...)`; `reflectionColour = reflectionSky;` | scattering along `reflect(-pixelToCam, float3(0,1,0))` + fake clouds; flat normal (`:581`) |
| `Shaders/Water.hlsl:583-584` | `reflectAmount = fresnel * (0.6 + shadowFinal * 0.4)` | matches `water_ocean.fx:528` |
| `Environment/WaterSettings.cs:100-101` | `Log.Omission("RO-WATER", "water.reflection.sky", "… cSkyRenderTarget cube … and the planar reflection map are not bound …")` | omission declared |
| `Rendering/Dx12Viewer.Frame.cs:564-635` | water block: `CopySceneColourForWater`, depth to SRV, FFT chain, surf step, `_water.Draw(...)` | slot where reflection must already exist |
| `Rendering/Dx12Viewer.Frame.cs:26-50` | `DrawTerrainGeometry(frustum)` — "Shared by the opaque terrain pass and the reflection pass." | draw loop ready |
| `Rendering/Dx12Viewer.Frame.cs:134-136` | `BuildConstants(aspect, lightOrColor, Matrix4x4? viewProjectionOverride = null)` | mirrored camera uploadable |
| `Rendering/Dx12Viewer.Pipelines.cs:275-290` | terrain PSO: `CullNone`, `R16G16B16A16_Float`, `D32_Float`, `SampleDescription = (max(1,_msaaSamples), 0)` | format matches; CullNone satisfies swapped pair; MSAA = PSO blocker |

Sampled resource: none (procedural: `ComputeSkyColorHelper` + `noise01_0.dds` clouds).

#### B15.3 Gap list

| # | engine | viewer before | severity |
|---|---|---|---|
| G1 | terrain, mirrored camera about `y = 0.02`, oblique near plane, into 774/775 | no second render | **blocking** |
| G2 | colour RGBA16F back-buffer size, 3 mips; depth D32S8 | no target | blocking |
| G3 | two blur draws (0/1), mip-sized, copied into mips 1 and 2 | no blur/mips | high — LOD 1.0-2.25 reads garbage |
| G4 | water lookup (`-max(0,y)`, offset, depth slide, LOD, alpha, lerp) | `reflectionColour = reflectionSky`, flat normal | high — visible result |
| G5 | `reflectionCoordOffset` needs depth map | none | high |
| G6 | `CROP()` active in engine | no crop | low — print as skipped |
| G7 | `DecompressLDR` matched to terrain compress flag | viewer linear, compresses once at end (`Water.hlsl:185-190`, `LDR_COMPRESS_FACTOR`) | low — choose pair together, print |
| G8 | mirror plane `y = 0.02` | sea quad at `y = 0` (viewer rule) | low — 2 cm, print |
| G9 | cull swapped | `CullNone` (`Pipelines.cs:281`) | none — say so; future `CullBack` breaks it |
| G10 | five stages; terrain only in captures | — | scope: port terrain only, print other four drew nothing in 15 captures |

#### B15.4 Cost estimate (arithmetic)

Memory at 3840×2160:

| resource | bytes | MiB |
|---|---|---|
| colour, mip 0 | 3840·2160·8 = 66,355,200 (63.3 MiB) | |
| colour, 3 mips (×4/3) | 88,473,600 | **84.4** |
| temp, same | 88,473,600 | **84.4** |
| depth `D32_FLOAT` | 3840·2160·4 = 33,177,600 | **31.6** |
| **total** | | **≈200.4** |

At 1920×1080 ≈50 MiB (21.1 + 21.1 + 7.9). Water-info map 1184²×4 = 5.6 MB — not a memory concern.

| stage | estimate | basis |
|---|---|---|
| second terrain render | ≤ 1 × "terrain draws" span: 66–69 ms worst (per-pixel, `benchmark_island`, RTX 4090), < 1 ms baked | `TERRAIN-BAKE-PORT.md:9-17` |
| 2 blur draws (mip-sized, INFERRED) | ≲0.4 ms at 4K: 2.59 M px × 10 taps = 25.9 M fetches × 8 B ≈ 207 MB | arithmetic |
| 2 `CopyTextureRegion` | ≲0.05 ms: 16.6 MB + 4.15 MB = 20.8 MB | arithmetic |
| water shader | +1 linear + 1 point sample per water pixel, < 0.2 ms at 4K | arithmetic |
| **total** | dominated by extra terrain pass; +0.5 ms passes + 200 MiB at 4K | — |

If terrain is the bottleneck (66–69 ms) reflection roughly doubles frame time; with baked path it is
sub-ms + memory. Conditional on a measurement not taken in RD §5.

#### B15.5 Measurement recipe

`gputime  <span> <ms>  …  = <total> ms/frame over N frame(s)` (`Diagnostics.cs:90-158`) is the measurement.

```powershell
$viewer = "src\IslandEditor.Viewer\bin\x64\Release\net10.0-windows\IslandViewer.exe"   # do not build here
$game   = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"

# A/B arms, identical camera and scene instant; 4K is the default and the capture's size
& $viewer $game colony01_c_01 --size 3840x2160 --scene-time 100 --pitch 0.10 --distance 190 `
    --warmup 120 --screenshot "$env:TEMP\refl-on.png"    | Tee-Object "$env:TEMP\refl-on.log"
$env:ISLAND_NO_WATER_REFLECTION = "1"
& $viewer $game colony01_c_01 --size 3840x2160 --scene-time 100 --pitch 0.10 --distance 190 `
    --warmup 120 --screenshot "$env:TEMP\refl-off.png"   | Tee-Object "$env:TEMP\refl-off.log"
Remove-Item Env:\ISLAND_NO_WATER_REFLECTION
```

- `--warmup 120` = 120 discarded + 1 captured; at ~50 ms/frame ~6 s, 2-s `gputime` print fires 3-4 times;
  take last three per arm, median, discard first (uploads). Five repetitions per arm.
- `--scene-time` fixed (`RenderScreenshot` freezes it: `Frame.cs:769-771`) → same wave phase, FFT clock, eye adaptation.
- Spans: `shadow`, `setup+clear`, `terrain draws`, `props`, `sky+water`, `scene resolve`, `eye`, `post`;
  after step 5 also `reflection`, `blur+copy`. Report each span's delta and total.
- `DX12  WxH  non-clear …  N ms` (`Frame.cs:819`) is wall clock incl. PNG encode/readback — upper bound only.
- Repeat at `--size 1920x1080`: scales with pixels → fill-bound; else vertex/ALU-bound and low-res is a sound proxy.

---

### B16. Quality gate, checklist, acceptance, evidence ledger

#### B16.1 RD quality gate (`OCEAN.md` §5.6.7: mesh without these assertions is not the feature)

- **Q1 math (printed once, fatal if violated):** `V_mirror = R(0.02)·V_main`; `V_mirror.row1 == −V_main.row1`;
  `det = −1`; `V_mirror.row3 == V_main.row3 + 0.04·V_main.row1`; `ndc.z(y = 0.02) ≈ 0` (|·| < 1e-3);
  `P_oblique` vs 100367 column `{0, −0.9783581, 0.2084579, −42.5861282}` within 1e-3.
- **Q2 resources:** colour = back buffer, `R16G16B16A16_FLOAT`, 3 mips; depth same size 32-bit float; temp
  = colour. Printed at creation, asserted vs `_width/_height` after resize.
- **Q3 mip chain real:** readback colour mips 0/1/2 (plumbing in `OceanFft`/`PhysicalWaves`; copy 774 to
  readback after fence): mips 1, 2 ≠ mip 0; uniform region preserved by blur (10-tap mean of a constant).
- **Q4 frame:** A/B vs `ISLAND_NO_WATER_REFLECTION=1`, same camera and `--scene-time`, `tools\rdc\png_diff.py`;
  changed pixels ⊂ water; island silhouette in sea at `--pitch 0.10`; shrinks with distance, breaks on
  slopes. Report `% changed` and max channel delta.
- **Q5 population:** 301 islands, one frame each + one per world size class; no new omission code
  (`python -I tools/omission_baseline.py compare --since <run start> --baseline <file>`); `--debug-device`
  clean; layer not started → not passed.
- **Q6 cost:** `reflection` and `blur+copy` printed; A/B delta per span; no invented threshold; regression vs
  stored baseline = `FAIL`.

#### B16.2 RM port checklist

| # | item | assert |
|---|---|---|
| 1 | mirrored view | `V_mirror = R(0.02)·V_main`; `V_mirror.row1 == -V_main.row1`; `det = -1`; `V_mirror.row3 == V_main.row3 + 0.04·V_main.row1` |
| 2 | eye fields | `cCamPosition.y == -eye.y` exactly; `cCamLookAt.y == -lookAt.y`; **`cCamDirection` not used** |
| 3 | `Unmirrored` | `cMtxViewUnmirrored = V_main`; `cMtxViewProjUnmirrored = V_main · P_oblique` |
| 4 | oblique projection | `P[2]=0, P[6]=n_cam.y, P[10]=n_cam.z, P[14]=d_cam`, `P[7]=0, P[11]=1, P[15]=0`; `ndc.z(y=0.02)=0`, `ndc.z(∞)=0.2085` |
| 5 | clip | no separate clip plane; `ndc.z < 0` below `y = 0.02` clips |
| 6 | cull | swapped (B6), depth `LESS_EQUAL` + write |
| 7 | content / order | model → prop → terrain(3/7, then 4/8) → cloth → particle into reflection targets |
| 8 | water | B11.3 verbatim, `DecompressLDR` matched, crop printed |
| 9 | print | mirror height `0.02` (engine constant, not data), `cCamDirection` bug, `0.04` inconsistency, `RenderOmission` for missing |

Items 1, 2, 4 are what "mirror the geometry" or "keep `(0,1,0)`" gets wrong; each falsified by a measured number.

#### B16.3 RP acceptance

- Low camera angle: island mirrored in sea, shrinking with distance, breaking on wave slopes.
- A/B `ISLAND_NO_WATER_REFLECTION=1` removes it; diff confined to water.
- Whole-population gate (301 islands) with same exit-code and DX12 columns as the surf gate.

#### B16.4 RD evidence ledger

Shipped/captured (`ENGINE-WATER.md` §0.0 supersedes older prose):

| claim | source |
|---|---|
| reflection terrain only in every capture | `docs/anno1800/engine/ENGINE-WATER.md:30` (#6); events 16102-16656 |
| full-res colour, 3 mips, temp scratch, ocean samples 774, separate D32S8 | `ENGINE-WATER.md:31-32`; `0x141ec3d44`, `0x141ec3d73`, `0x141ec3d33`, `0x141ec3d95` |
| two blur draws 0.0/1.0, copies into mips 1/2 | `ENGINE-WATER.md:31`; events 16669/16673/16681/16685 |
| `cMipMapLevel` root constant 12 | `water_reflection.fx:9-12` |
| 10 taps, +2-texel, `alpha ≥ 0.001`, `/10` | `water_reflection.fx:50-92` |
| mirror = camera, `y = 0.02`, `R(0.02)·V_main`, `det = −1` | `docs/anno1800/water/OCEAN.md` §5.6.2 |
| oblique replaces `P{2,6,10,14}` | `OCEAN.md` §5.6.3; columns for 100367/125265/m01_18345 |
| cull pair swapped; `CullNone` moot | `terrain.fxh:2026/2034/2296-2297/2321-2322`; `Pipelines.cs:281` |
| water-side formulas, `min(0.9, …)` | `WATER-REFLECTION-MATH.md` §5.2; `OCEAN.md` §4.3 |
| two engine camera bugs | `OCEAN.md` §5.6.2 |

Viewer (`src/IslandEditor.Viewer/`):

| claim | file:line |
|---|---|
| no target bound (`waterEdge.y = 0`) | `Passes/WaterPass.cs:331`; `Shaders/Water.hlsl:44` |
| no reflection texture declared | `Shaders/Water.hlsl:138-140` |
| sky scattering + fake clouds, flat normal | `Shaders/Water.hlsl:568-613` (`:581`) |
| omission declared | `Environment/WaterSettings.cs:100-101` |
| shared terrain draw loop | `Rendering/Dx12Viewer.Frame.cs:26-50` |
| mirrored camera upload parameter | `Rendering/Dx12Viewer.Frame.cs:134-136` |
| terrain PSO | `Rendering/Dx12Viewer.Pipelines.cs:275-290` |
| water draw site / pass order | `Rendering/Dx12Viewer.Frame.cs:560-635` |
| default 3840×2160 | `App/Options.cs:19-20` |
| GPU spans / `gputime` | `Rendering/Dx12Viewer.Diagnostics.cs:92-94`, `:150-153` |
| water table t40..t58 base 40, 19 descriptors | `Passes/WaterPass.cs:545` |
| surf UAV heap slots 181/183 (184/185 free) | `Passes/WaterPass.cs:89-92` |
| terrain-pass cost RTX 4090 | `docs/anno1800/engine/TERRAIN-BAKE-PORT.md:9-17` |

---

### B17. Status: port landed 2026-11-14 (RD §10)

Gated by `ISLAND_NO_WATER_REFLECTION=1` for the A/B arm.

| piece | where |
|---|---|
| targets (colour RGBA16F ×3 mips, separate D32 depth, temp RGBA16F ×3 mips), RTV/DSV heaps, blur PSO, two draws + two region copies | `src/IslandEditor.Viewer/Passes/ReflectionPass.cs` |
| `V_mirror = R(0.02)·V_main`, camera-space plane, `P_oblique`, §5.6.7 assertion print | `src/IslandEditor.Viewer/Rendering/ReflectionCamera.cs` |
| mirrored terrain render, wiring, `gputime` marks, readback diagnostic | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Reflection.cs`, `Dx12Viewer.Frame.cs` |
| `vsWaterReflection` / `psWaterReflection` | `src/IslandEditor.Rendering/Shaders/WaterReflection.hlsl` |
| water-side lookup at t9/t10 | `src/IslandEditor.Rendering/Shaders/Water.hlsl`, `Passes/WaterPass.cs` |

Traps found:
1. `ResourceBarrierTransition(resource, before, after)` transitions **subresource 0 only**. Colour/temp
   mips 1/2 never in `RENDER_TARGET` → D3D12 **dropped both blur draws** while `ClearRenderTargetView`
   on the same RTV worked; mips 1/2 read back zeros, water fell back to sky, A/B byte-identical. Now
   transitions every subresource (`uint.MaxValue`). Rule for any multi-mip RT in this viewer.
2. Blur texcoord must come from the viewport the draw covers, not mip 0's size. Shipped `input.TexCoord`
   from `PostEffectVertex` = RT coordinate of the mip written; `SV_Position / GetDimensions()` (mip 0)
   sampled only top-left quarter (mip 1) / one sixteenth (mip 2). Blur carries a second root constant =
   reciprocal of the written mip size (viewer mechanism, stated in shader header); tap texel size still
   from the map's own dimensions as `GET_TEXTURE2D_SIZE`.

Diagnostic `ISLAND_WATER_REFLECTION_DUMP=<png>` copies three colour mips back, prints texels with
`alpha ≥ 0.001`: `colony01_l_06_river_01`, `--pitch 0.18 --distance 470`: mip 0 9,910/129,600 = 7.6 %,
mip 1 10.5 %, mip 2 13.8 % at 480×270.

Deviation from step 2: reflection draw uploads main block with `cCamPosition.y` negated (`OCEAN.md`
§5.6.7 item 2), as captured `cbCamera` does; terrain PS reads `cCamPosition` for its view vector.
`cCamDirection` not read in the pass; water's `cCamDirection` = main pass's, in new `waterCamDir`
constant (`b1` floats 140/141).

Measurement (RTX 4090, `colony01_l_06_river_01`, `--size 480x270`, `--scene-time 100`):

| arm | averaging | `reflection` | `blur+copy` | total |
|---|---|---|---|---|
| on | `--warmup 500`, 468 frames | **0.17 ms** | **0.02 ms** | 1.29 ms/frame |
| off | `--warmup 900`, 587 frames | 0.00 ms | 0.00 ms | 0.82 ms/frame |

First frame's `shadow` span 7–37 ms (uploads), not quotable. VRAM printed at creation with source
addresses: 3.1 MiB at 480×270, **200.4 MiB at 3840×2160**.

Frame hashes (`--size 480x270 --scene-time 100 --warmup 120`, PNG MD5):
- on: `333CC82EFA104C0E46FAE935E5F3F5E5`
- `ISLAND_NO_WATER_REFLECTION=1`: `821BF8653059E4E1E55252FDA77B2ACF`
- 3.16 % pixels differ, max channel delta 31, rows 55–269 / cols 93–362 (sea around island; steep default
  pitch where `reflectAmount` ≈0.12).

`--size 960x540 --pitch 0.18 --distance 470`: mirrored silhouette visible on, absent off (8.49 % changed, max delta 65).

Still missing (each printed): model/prop/cloth/particle reflection (terrain only stage with content in
15 captures, `ENGINE-WATER.md` #6); sky half still scattering approximation (cube not bound) — `RO-WATER
water.reflection.sky` now says map **is** bound and is fallback only where alpha is 0; `CROP()` skipped
(`cViewportCropFactor` = (1,1)); depth register t10 port's choice; blur viewport INFERRED (B10.5);
whole-population gate (Q5) **not run** — A/B is one island.

---

### B18. Refraction and colour copies

#### B18.1 Engine `cColorBufferCopy` (CP §3.1)

`water_ocean.fx:488-489`:

```
float4 refractionColor = DecompressLDR(SAMPLETEXTURE2D_LOD(cColorBufferCopy, cLinearClampSampler, refractionCoord, 0));
       refractionColor = max(0, refractionColor);
```

| property | value | source |
|---|---|---|
| content | opaque scene colour the water has not yet blended into | `water_ocean.fx:488` |
| resource | `Texture2D<float4>`, straight copy of `_sceneColor` (`CopyResource`, only the frame's MSAA resolve) | `Dx12Viewer.Frame.cs:647` resolves scene as `R16G16B16A16_FLOAT`; `WaterPass.cs:438` same format |
| format | `R16G16B16A16_FLOAT` HDR; under `HDR_ENABLED` `DecompressLDR` identity (`functions.fxh:85-91`); LDR `MAIN_MRT_COMPRESS_FACTOR` 4.0 (`functions.fxh:92-101`) **not** applied. `Water.hlsl:153` fixes `LDR_COMPRESS_FACTOR` at 1.0 | as cited |
| sampler | linear clamp (`cLinearClampSampler`); viewer has only `waterClamp = s1` (`Water.hlsl:133`) | `water_ocean.fx:488` |
| UV space | `[0,1]²`, pixel centre: `positionTS.xy / targetSize`; `RENDERTARGETCOORDS2D` (`defines.fxh:193`) multiplies by `cViewportCropFactor` = 1 for full viewport | `water_ocean.fx:477`, `defines.fxh:193` |
| range | `max(0, sample)` (`:489`); no sRGB/gamma | `:489`, `functions.fxh:85-101` |

Host-side shipped steps: `:477` refraction offset `normal.xz * reflectionOffsetFactor * 0.4 *
saturate(PosWS.y - scenePositionWS.y)` (fades to zero at shore), `:480-486` fallback to `sceneCoords`
when the refracted sample lands in front of the water; `:499-502` `refractionHeight`, `viewDepth`,
`lightDepth`, `:517` absorption (`Water.hlsl:474-477` computes `lightDepth`/`absorption` the same way).
CP (2026-11-12): un-offset sampling = documented approximation. **Superseded by EF §14.6:** offset ported.

#### B18.2 In the viewer surface (EF §14.6)

Surface previously omitted refracted scene (multiplied deep colour by `refractionLerp`) → flat sheet.
Shipped lerps *from* refracted colour (`:505-521`).

| piece | shipped | viewer |
|---|---|---|
| `cColorBufferCopy` | colour copy before water (own "Copy Default" pass) | `_sceneColorCopy` (R16G16B16A16_FLOAT, client size), resolved from MSAA or copied each frame |
| refraction offset | `:479-487` + fallback | ported; fallback compares against this pixel's depth |
| absorption | `:517` | ported (was computed but unused) |
| caustics | `:509-513` + `functions_water.fxh:104-167` | `Shaders/WaterCaustics.hlsl`, spliced at compile time; `AssemblyDiff`-identical (B20) |
| strength | `cCausticsIntensity` = region `<CausticsIntensity>` | `waterPhysFlags.z`: 1.0 Moderate, 0.5 New World/Enbesa, 0.15 Arctic |
| composition | `lerp(refractionColor*absorption + caustics, waterColor, refractionLerp)` then `lerp(·, reflection, fresnel*(0.6+0.4*shadow))` | same order |

`WaterPS`, `WaterVS`, `RiverPS` compile with `dxc -WX`, with and without MSAA substitutions. Frame at
`--pitch 0.10 --distance 190`: sandy seabed through turquoise water with sun dapple (was flat blue).
[Offset line range: CP `:477`/`:480-486`, EF `:479-487`; both kept.]

---

### B19. Foam and surf — `csPhysicalWaves` (EF §14.5, implemented 2026-11-12)

`Shaders/PhysicalWaves.hlsl` + `Passes/PhysicalWavesPass.cs` run once per frame between opaque depth and
ocean draws; `Shaders/Water.hlsl` consumes three targets. Line-for-line port of `water_physical_waves.fx`
(not shipped bytecode), each expression cites its line.

| fact | value | source |
|---|---|---|
| targets | two 2048×2048 `R16G16B16A16_FLOAT` state maps (ping-pong) + one normals map | captures 100367 / 125265 (RT 525/526/527) |
| dispatch | `Dispatch(256, 256, 1)`, `[numthreads(8,8,1)]` | capture event 9801 |
| `cSettings0` | origin + (256, 256) m; origin = eye + forward × 128 m snapped to 0.125 m | event 9801: (1805.625, 2073.75, 256, 256), 2.4 m from that rule |
| `cSettings1` | (texel offset u, v, 1/2048, 1/2048) | (0, 0, 0.0004883, 0.0004883) |
| ocean read | `cPhysicalWaves` = (origin, 1/256); `uv = (worldXZ - origin) / 256` | `cbPerFrame` of event 18847 |
| state layout | `.x` height, `.y` previous height, `.z` FFT foam, `.w` physical foam | `water_physical_waves.fx:85-107` |
| normals layout | `.xy` Sobel slope, `.zw` choppy offset | `:112-120` |
| world scroll | `cSettings1.xy` per-step texel delta, read at `dtID + offset` | `:52` |
| inputs | `WaterInfos` t40, small-wave volumes t41/t42, flow t44, FFT displacement t48, gradient maps t49/t50, `noise01_0.dds` t52, coarse height t53, scene depth t7 | `:57-171`, `:225-243` |

Ocean-side terms in `Water.hlsl`: physical height `|h|^0.8 × 0.35` and choppy offset displace the shaded
point (viewer rule: quad at y = 0); surf height drives turbulence roughness; Sobel normal combined
`normalize(normal * 2 + physical)`; crest and physical foam join `isThereFoam`; double-refracted crest
glow ports `:534-578`.

Verification: `ISLAND_WATER_SURF_READBACK=1` copies both targets to one 64 MiB readback; `moderate_l_01`,
`--scene-time 100 --warmup 60`: state `.x` min −0.000001 max 1 (clamped) non-zero 534,882/4,194,304
(12.8 %), `.y` 12.6 %, `.z` max 15.02 16.5 %, `.w` max 1 7.9 %, normals −1.2285..1.2148 13.0 %. One step
from rest: `.x` 3.6 %, zero normals (Sobel reads previous zero map) — expected. A/B
`ISLAND_NO_WATER_SURF=1` at `--pitch 0.10 --distance 190 --warmup 60`: 0.65 % pixels differ (max delta 68),
all in water band.

Not modelled (printed `RO-WATER-SURF`): `cPropBlurredVisibilityTex` NOT FOUND as input list (`DATA.md` §8)
→ waves spawn under coastal buildings/props; `cSettings0` builder not in decompiled set (128 m = measured
fit); `cTerrainSize.zw` and `cWaterInfoCoord` session-wide in game, per-island in viewer (same rules,
different extents). Magnitude: captured surf map in `frame100367` almost flat (`|height| <= 3e-4`), 256 m
window over open water → bounds calm case only; viewer saturates at shipped clamp (±1) where coast waves
are injected (shipped behaviour, not a divergence check).

Water-effects pass (`water_effects.fx`, foam/spray particles, INVENTORY pass 52, `RT534–536`): B10.1.
`RT_WATER_PARTICLES_MAP_*` created by `FUN_141ec3b70` (B8.1). Waterfall foam streams: B21.

---

### B20. Caustics — analytic port

#### B20.1 Status

Module `src/IslandEditor.Rendering/Shaders/WaterCaustics.hlsl` (12,720 bytes, 0 non-ASCII, LF only).

| date / doc | status |
|---|---|
| CP 2026-11-12 | ported and compiles; **not called** (`Water.hlsl:588` comment "Caustics (:513) are omitted"); not wired. CP changed nothing else (`Water.hlsl`, `WaterPass.cs`, `Dx12Viewer*.cs`, `PhysicalWavesPass.cs`, `RiverMesh.cs`, `RiverFlowMap.cs` owned by coordinator/other agents) |
| EF 2026-11-14 (newer) | **called by the water shader as spliced source** (`#include` does not resolve through the embedded-shader loader) |

EF E6 (CONFIRMED, shipped shader): live term is analytic (`functions_water.fxh:104-167`); map path
commented out; `caustics.dds` loaded and never sampled.

#### B20.2 Module contents

| shipped | module | notes |
|---|---|---|
| `functions_water.fxh:104-167` `CalculateWaterCausticIntensity` | `float CausticIntensity(float3 waterPosWS, float3 terrainPosWS, float lerpy, float2 texCoord, float3 physicalNormals, float scale)` (line 123) | argument list/order unchanged |
| `water_ocean.fx:509` fifth argument | `float3 CausticPhysicalNormals(float3 physicalNormalWS, float physWaveHeight)` (line 179) | shipped pre-composition; optional helper |
| `water_ocean.fx:513` | `float3 ApplyCaustics(float3 refractionColor, float causticIntensity, float3 sunColor, float shadowFinal, float causticsIntensity)` (line 188) | caustics vector only; absorption `:517` and lerp `:521` stay in host |
| — | `#ifdef CAUSTICS_SELFTEST` (lines 89-119, 198-218) | module-owned bindings + `CausticSelfTestPS` |

#### B20.3 Exact, line by line (`reference/shaders/1800/data/shaders/include/functions_water.fxh`)

| `:NNN` | shipped | module |
|---|---|---|
| :106 | `distanceToCam = length(cCamPosition.xyz - terrainPosWS)` | 125 |
| :110-112 | `m = 0.3`, `cc = 0`, `k = 0.25` | 127-131 |
| :113 | `water_depth = (0.5 - terrainPosWS.y) * 0.5` | 132 |
| :127 | `pixelToLight = normalize(float3(1, 0.07, 0))` | 136 |
| :129 | `terrainPosWS.xz -= terrainPosWS.y * pixelToLight.xz` | 138 |
| :131 | `pixelToWaterSurface = pixelToLight * water_depth` | 140 |
| :135-141 | `STATIC_LOOP_HINT` + `for (i = -1..1) for (j = -1..1)` | 143-148 (`[unroll]`, `float` counters) |
| :143 | `samplePos = terrainPosWS.xz * scale * cDisplacementScale * 6.0 + float2(i,j) * k * m` | 150 |
| :145 | `SAMPLETEXTURE2D_LOD(cSmallWaveGradientMap, cLinearWrapSampler, samplePos, 1).xy` | 152 (`SampleLevel(..., 1)`) |
| :149 | `grad = gradientSmall` (large-wave term commented out) | 156 |
| :152 | `n = normalize(float3(grad.x, cTexelLengthX2, grad.y) + physicalNormals * 64.0)` | 159 |
| :154 | `pixelToLightRefracted = m * (pixelToWaterSurface + float3(i*k, 0, j*k)) - 0.25 * float3(n.x, 0, n.z)` | 161 |
| :156 | `cc += 0.12 * max(0, pow(max(0, dot(normalize(refracted), normalize(pixelToLight))), 600.0))` | 163 |
| :161 | `cc *= (50.0 / (50.0 + min(4950, distanceToCam)))` | 168 |
| :164 | `cc *= saturate(-terrainPosWS.y)` | 171 |
| :166 | `return cc` | 173 |
| :509 | `physicalNormalWS * saturate(AbsPow(physWaveHeight, 4.0) * 64.0)`, `scale = 1.0` | 179-182 |
| :513 | `dot(refractionColor.rgb, ToFloat3(1.0)) * cScatteringSunColor * causticIntensity * (0.3 + 0.7 * shadowFinal) * cCausticsIntensity` | 190 |

Macros as `defines.fxh` resolves them: `SAMPLETEXTURE2D_LOD` = `Texture.SampleLevel(Sampler, uv, mip)`
(`defines.fxh:150`), `STATIC_LOOP_HINT` = `[unroll]` (`defines.fxh:97`), `ToFloat3(1.0)` = `float3(1,1,1)`
(`functions.fxh:8`), `AbsPow(x, e)` = `pow(abs(x), e)` (`functions.fxh:27-30`, written out at module
line 181, no host helper).

Three dead parameters: `waterPosWS`, `texCoord` (parameter list only), `lerpy` (parameter list + one
commented line `:149`); `refraction_disturbance` (`:108`) never read. Kept for the shipped signature;
module header records it. One active gradient read, one `SampleLevel` ×9 (3×3 loop).

#### B20.4 Approximations (host-supplied inputs only)

- `cColorBufferCopy`: B18.1.
- `physicalNormals` without surf maps: `:509` passes surf normal; `Water.hlsl` builds it inside
  `waterPhysFlags.x > 0.5` (`:441`), host must hoist; engine always has `cPhysicalWavesNormalMap` bound;
  `float3(0,0,0)` (makes `CausticPhysicalNormals` return 0, leaves only W axis of `n`) = **viewer
  substitution**, printed `RenderOmission` CPU-side like surf omissions in `Dx12Viewer.Water.cs:274-314`.
- `water_depth = (0.5 - terrainPosWS.y) * 0.5` (`:113`) verbatim — shipped literal; water plane `y = 0`
  with 0.5 bias, uses **seabed** Y not surface Y; if viewer sea level (`waterParams.y`, island data) is
  not engine's 0, term shifts with it as shipped.
- Mip level 1: `:145` explicit LOD 1 (not auto-mip like `:248-249`); viewer `cSmallWaveGradientMap` is a
  10-level chain (`ShippedOceanFftChain.cs:60`, `generate_mips.fx` `GenerateMipsTex2D`); when the bytecode
  does not resolve, `ShippedOceanFftChain.cs:511/525/609/615` prints a Warning, map single-level,
  caustics read level 0 (blurrier, not wrong).
- Not ported: dead map caustics `functions_water.fxh:171-195` (`cWaterCausticsMap`,
  `cWaterCausticsOffset`; capture `cWaterCausticsOffset` = (0.6837616, 0.0, 0.1837616, 0.4) is the phase
  of that dead path); `cUnderwaterHeightMap` (`water_ocean.fx:117-125`, vertex-stage input); absorption +
  lerp `:517-521` (already in `Water.hlsl`).

#### B20.5 Measured constants (never literals in the module)

| constant | value | source | enters module |
|---|---|---|---|
| `cCausticsIntensity` | **0.5** on frame 100367 (New World, river/colony region) | `docs/anno1800/water/ANNO1800-WATER-CAPTURES.md` §X section 2 (`cbPerFrame`) | `ApplyCaustics(..., causticsIntensity)` |
| `<Water><CausticsIntensity>` | shipped field behind it (`constants.fxh:171`; exe name string `0x1451e8ca8`) | `docs/anno1800/engine/WATER-CROSS-REFERENCE.md` G2 | read from ambient document, not capture |
| `cDisplacementScale` | 0.0039062 | same §X section 1 (`cbOceanFFT`) | `CAUSTIC_DISPLACEMENT_SCALE`, default `waterWave.w` (`WaterPass.cs:334`) |
| `cTexelLengthX2` | 16 | same | `CAUSTIC_TEXEL_LENGTH_X2`, default `waterWave2.x` (`WaterPass.cs:335`) |
| `cCamPosition` | (1920.9884, 42.602, 2076.7231) — per-frame | same | `CAUSTIC_CAMERA_POSITION`, default `cameraPosition` (`b0`) |
| `cScatteringSunColor` | `cbScattering +0x30` | `constants_scattering.fxh:26` | `sunColor` (`waterSun.rgb`) |
| `cAbsorption` 4.0, `cWaterViewDepth` 27.9, `cWaterLightDepth` 13.7 | measured on that frame | same section 2 | in `Water.hlsl:471-477`, not module |

Module literals: shipped ones + (selftest only) 0.0039062, 16, 0.5, each commented with the capture;
selftest unreachable from a pass. Host uploads `_causticsIntensity` to `target[126]` (`WaterPass.cs:377`)
= `waterPhysFlags.z` of `b1` `WaterFrame` (`Water.hlsl:76`). `WaterSettings.cs:78` prints `water.caustics`
omission when no `<CausticsIntensity>`.

#### B20.6 Integration contract

```hlsl
float3 refraction = max(0.0f, sceneCopy.SampleLevel(waterClamp, refractionCoord, 0).rgb);   // :488-489
float3 surfNormal = waterPhysFlags.x > 0.5f ? physicalNormalWS : float3(0.0f, 0.0f, 0.0f);  // :509

float causticIntensity = CausticIntensity(surfaceWS, bed.xyz, waterDepthAvg, uv,
                                         CausticPhysicalNormals(surfNormal, physWaveHeight), 1.0f);
float3 caustics = ApplyCaustics(refraction, causticIntensity, waterSun.rgb, shadowFinal, waterPhysFlags.z);

refraction = (refraction + caustics) * absorption;                        // :519
composed = lerp(refraction, colour, refractionLerp);                      // :521
```

Five file-scope inputs are `#define`s defaulting to `Water.hlsl` identifiers (`smallWaveGradient` t50,
`waterWrap` s0, `cameraPosition`, `waterWave.w`, `waterWave2.x`). Pixel-shader-only (9 gradient reads).

`#include` does not resolve: `Dx12Viewer.CompileShader` passes source string, null include handler,
`name` = bare file name (`Dx12Viewer.Pipelines.cs:515`) → `fatal error: 'WaterCaustics.hlsl' file not
found`; compiles when `name` = absolute path. Options: (1) concatenate module text before
`CompileShader`; (2) pass real path as `name` (one line in `Dx12Viewer.Pipelines.cs`). EF: water pass now
splices the text. Embedded via `Shaders\*.hlsl` (`IslandEditor.Viewer.csproj:54`),
`ShaderSources.Load("WaterCaustics.hlsl")`; `ShaderSourcesTests` ASCII/LF: 0 bytes >= 0x80, 0 CR.

#### B20.7 Compile and equivalence proof

(a) Windows SDK `dxc.exe`:

```
"C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\dxc.exe" -T ps_6_0 ^
  -E CausticSelfTestPS -D CAUSTICS_SELFTEST -Fo %TEMP%\opencode\caust-selftest.dxil ^
  src\IslandEditor.Viewer\Shaders\WaterCaustics.hlsl
  -> exit 0
```

(b) Viewer's DXC call (`Vortice.Dxc 3.8.3`, `DxcCompiler.Compile(stage, source, entry, options, name,
null, null, [])`, `ShaderModel.Model6_0`, as `Dx12Viewer.Pipelines.cs:512-521`), throwaway console project in `%TEMP%`:

| probe | source | entry | result |
|---|---|---|---|
| 1 | module + `#define CAUSTICS_SELFTEST` | `ps_6_0 / CausticSelfTestPS` | PASS, 4,148 bytes |
| 2 | `Water.hlsl` + module + the call | `ps_6_0 / CausticHostPS` | PASS, 5,144 bytes |
| 3 | `Water.hlsl` + module | `WaterPS` / `WaterVS` / `RiverPS` / `RiverVS` | PASS (14,216 / 2,320 / 4,780 / 2,584 bytes) |
| 4 | `Water.hlsl` + `#include "WaterCaustics.hlsl"`, bare name | `ps_6_0 / WaterPS` | **FAIL**: `Water.hlsl:700:10: fatal error: 'WaterCaustics.hlsl' file not found` |
| 5 | same, `name` = absolute path | `ps_6_0 / WaterPS` | PASS, 14,216 bytes |

`dxc.exe` harness on copies (`%TEMP%\opencode\caust-harness`): `CausticHostPS`/`WaterPS`/`WaterVS`/`RiverPS` exit 0.

(c) Equivalence (`%TEMP%\opencode\caust-equiv`): `shipped.hlsl` = `functions_water.fxh:104-167` copied
verbatim by script, shim for `cSmallWaveGradientMap`(t0), `cLinearWrapSampler`(s0), `cCamPosition`,
`cDisplacementScale` 0.0039062, `cTexelLengthX2` 16, `STATIC_LOOP_HINT`/`SAMPLETEXTURE2D_LOD`;
`port.hlsl` = `#define CAUSTICS_SELFTEST` + `#include "WaterCaustics.hlsl"` + same entry.

```
dxc -T ps_6_0 -E Entry -Fc shipped.asm.txt shipped.hlsl   -> exit 0
dxc -T ps_6_0 -E Entry -Fc port.asm.txt    port.hlsl      -> exit 0
Compare-Object (hash/comment/blank lines excluded)        -> 0 differences, 358 asm lines each
```

With `#define CausticIntensity CalculateWaterCausticIntensity` still identical; `.dxil` containers differ
8 bytes (embedded source name). No repo build; a `dotnet test -p:BaseIntermediateOutputPath=%TEMP%\...`
attempt failed with `NETSDK1005` (shared intermediate folder), its `tests\IslandEditor.Tests\artifacts\caust-tests\`
was deleted; `artifacts\wtest-*` untouched.

#### B20.8 Measured magnitude (EF §14.6)

`ISLAND_WATER_CAUSTIC_VIEW=1` writes `CausticIntensity` as grey: mean 0.04 (linear), peak 0.6, p95 0.08 —
sparse highlights. Reason in the shipped formula: 3×3 taps 0.25 m apart, sub-pixel at 190 m; pow-600
lobes all hit a pixel or none. No viewer constant changed.

---

### B21. Waterfalls and water particles (EF §0-§12)

#### B21.0 Scope

Islands' waterfalls/particles, engine replay, viewer draw. Ocean = `OCEAN.md`; river ribbons ending in a
fall = `INLAND.md`; file inventory and placement counts = `DATA.md` §4.

**No simulation.** A `.rdp` *is* the animation: four baked tracks, uploaded once as five textures,
indexed by loop phase in the VS. No velocity, gravity or emitter shape stored.

#### B21.1 Corrections (EF §0)

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| E1 | "no waterfall renderer / `.rdp` semantics not recovered" (`WATERFALL-EFFECT-DATA` header, `WATER-ANIMATION-SPEC` §1.7, 2026-11-12) | recovered 2026-11-13 from exe reader + `particle.fx`; viewer draws them (A/B 3,919 px on `colony01_c_01`) | CONFIRMED |
| E2 | "`T_Rotations` encoding UNKNOWN" | half-angles `h = byte·π/255`, byte0→X, byte1→Y, byte2→Z, all negated, `q = qY(−2h1)·qZ(−2h2)·qX(−2h0)`; stored `q·0.5+0.5` | CONFIRMED (2026-11-13) |
| E3 | "`T_Scales` → world size undecided (`byte/255` vs `byte/255 × MaxScale`)" | **`scale = sample.xyz * MaxScale`** | CONFIRMED (2026-11-13) |
| E4 | "`cropUVWH` order not established; keep `w,x,y,z`" (`WATERFALL-EFFECT-DATA` §9 item 7) | `(u0, v0, du, dv) = (x, y, z, w)`, one-texel inset — even slots ÷ atlas width, odd ÷ height | CONFIRMED (instruction + shader) |
| E5 | "`T_Occlusion` is read" | string absent from `Anno1800.exe`; self-occlusion analytic in VS. Class 1, no consumer. **Do not use** | CONFIRMED (absence scan) |
| E6 | "caustics from `caustics.dds`" | analytic (`functions_water.fxh:104-167`); map path commented out; DDS loaded, never sampled | CONFIRMED |
| E7 | "`FrameTime` seconds / unit unknown" | **milliseconds**; loop = `FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000` | CONFIRMED (division sites) + INFERRED ("ms" step) |
| E8 | "water does not animate" (`WATER-ANIMATION-SPEC` §0, 2026-11-12) | sea pass consumes clock since 2026-11-12: `--scene-time 0/1/2` → three different frames; same time → byte-identical | CONFIRMED |
| E9 | "per-frame sea strobe is blend/colour" | cbuffer slot written at one stride, bound at another (120 floats vs 512 bytes); frames 1, 2 of 3 read 32-byte-shifted block | CONFIRMED (fixed) |
| E10 | "21,370 `d3d12:710` messages are noise" | root CBV at `instances*64 + instances*256 + 32784` misaligned by 80 mod 256 for every frame > 0; stride now multiple of 256 | CONFIRMED (fixed) |

#### B21.2 The chain

```
 .rdp (text, CDATA)  ─┐
 .rdm (binary, "RDM")─┴→ FUN_141edac80  header + dispatch
                          ├→ FUN_141edc370  atlas texture + materials (crop, Additive, LineType…)
                          ├→ FUN_141ede250  P_Starts/P_Ends/P_Materials → per-particle record (0x40 B)
                          └→ FUN_141edb0f0  the four T_ streams → 5 GPU textures
                                               (pos, rot, scale, colour, born)
per emitter instance ─→ FUN_141cb49d0  age = FUN_141cb48f0(now_ms − startTick)
                          → FUN_141cb52f0  age → emitter-matrix index (age×FrameCount)
                          → FUN_141d985a0  FillParticleStructuredBuffers → cbParticle{PerConfig,PerConfigData,PerDrawCall}
                          → FUN_141d96c80  per-pass instance lists → the 5 textures + 3 buffers bound
 data/shaders/fx/particle.fx  (technique ParticleDefault, pass p0)
   pass "Particles After Transparent"   (FUN_141c389b0 registration, list 6)
```

[Chain says per-particle record `0x40 B`; B21.8 says `P+0x70` holds one 6-byte record per particle. Both kept as written.]

#### B21.3 Who reads a `.rdp`

Field-name table `0x14520e008 … 0x14520e578` (`.xtext`): 30 ASCII names, 8/16-byte aligned: `FrameCount`,
`FrameTime`, `MaxScale`, `Looped`, `SelfOcclusion`, `Lighting`, `DoSort`, `Invincible`, `MaxSH`, `Center`,
`Extents`, `TexturePath`, `Order`, `P_Starts`, `P_Ends`, `P_Materials`, `ParticleCount`, `TotalTickCount`,
`T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors`, `cropUVWH`, `ColorBoost`, `ViewAligned`, `Refractive`,
`WaveParticle`, `LineType`, `LineTiling`, `LineLength`, `Additive`.

Each referenced once by `LEA` (`rip-rel op8d`) from one body + three callees: `refs 14520e578 -> 0x141edaef7`
(`FrameCount`), `refs 14520e470 -> 0x141edb194` (`T_Positions`), `refs 14520e140 -> 0x141ede3d4` (`P_Starts`),
`refs 14520e168 -> 0x141edd3ae` (`cropUVWH`) — inside `FUN_141edac80` / `FUN_141edb0f0` / `FUN_141ede250` /
`FUN_141edc370`. No other reference outside `.pdata`. VERIFIED (byte scan).

`FUN_141edac80(out, bytes, length)` — 264 instructions, body `0x141edac80..0x141edb0ec`:
- `0x141edacf0` region: `if (length < 3 || bytes[0] != 'R' || bytes[1] != 'D' || bytes[2] != 'M')` → text arm,
  else binary (`waterfall_01.rdm` starts `52 44 4D 01` = `RDM\x01`). VERIFIED.
- Text arm: pseudo-XML parser (`FUN_140074790`, `FUN_14008a4e0`, `FUN_14008c860`):

```
FUN_1400903e0 (parser, "FrameCount", out+0x04, 0)
ReadFloatProperty (parser, "FrameTime", out+0x08)
ReadFloatProperty (parser, "MaxScale",  out+0x10)
ReadBoolProperty  (parser, "Looped",       out+0x0c)
ReadBoolProperty  (parser, "SelfOcclusion",out+0x41)
ReadBoolProperty  (parser, "Lighting",     out+0x40)
ReadBoolProperty  (parser, "DoSort",       out+0x0d)
ReadBoolProperty  (parser, "Invincible",   out+0x0e)
ReadVectorProperty(parser, "MaxSH",        out+0x44)
FUN_141c240f0     (parser, "Center",       out+0x14)
FUN_141c240f0     (parser, "Extents",      out+0x20)
```

VERIFIED. If `FrameCount < 0x101` (≤ 256; limit `PARTICLE_MAX_FRAME_COUNT_BY_128 × 128`,
`constants_particle.fxh:84`, enforced here) → `FUN_141edc370` → `FUN_141ede250` → `FUN_141edb0f0`,
short-circuit on failure.

`role 141edac80` → READER (`ReadVectorProperty`/`ReadBoolProperty`/`ReadFloatProperty`/`ReadStringProperty`,
no write API). `role 141edc370` → READER. Texture builders → `UNKNOWN` (only API
`CreateTextureFromResourceDesc`); none of `FUN_141edb0f0`, `FUN_141ede250`, `FUN_141edb4b0`, `FUN_141edba50`,
`FUN_141edbe70`, `FUN_141edc110`, `FUN_141ede840` reaches `WriteToFile`/`Serialize`/`Encode` (leaves:
`CreateTextureFromResourceDesc`, `HeapAllocate`/`HeapFree`, `StringInitFromLiteral`, `memcpy`). VERIFIED "not a
writer"; direction = data flow (bytes in → texture out).

Bytes source: `FUN_141e80df0` (72 instr, vtable slot `0x145207650`) → `FUN_141e80f90` →
`FUN_141edac80(particleObject, blob + header, blobLength)`:

```
141e81034:  MemcpyBytes(stack, blob+8+offset, length)
141e81046:  puVar6 = FUN_141e7fa10(manager, name, 0, 0)   // resource cache lookup / create
141e81048:  func_0x000141eda9d0(puVar6)                    // reset
141e8104c:  bVar9 = FUN_141edac80(puVar6, lVar8, iVar2)    // <-- the reader
141e81055:  *puVar6 = 0x101;  *(byte*)(puVar6+1) = bVar9 ^ 1;   // loaded / failed flag
```

Archive blob fed straight in; `.cfg` `FileName` resolved elsewhere. VERIFIED.

| function | body | role | evidence |
|---|---|---|---|
| `FUN_141edac80` | `0x141edac80..141edb0ec` | **READER** | `role`; `RDM` test; every field name |
| `FUN_141edc370` | `0x141edc370..141ede087` | **READER** | reads `TexturePath`, `cropUVWH`, material keys; texture handle + material array |
| `FUN_141ede250` | `0x141ede250..141ede830` | **READER** (packer) | `ParticleCount`/`P_Starts`/`P_Ends`/`P_Materials` → per-particle array |
| `FUN_141edb0f0` | `0x141edb0f0..141edb4xx` | **READER** (packer) | `T_Positions` (n×6), `T_Rotations`/`T_Scales` (n×3), `T_Colors` (n×4) by name + length, 5× `CreateTextureFromResourceDesc` |

Length checks in exe: `*(int*)(lVar13+0x18) != uStackX_18`, `uStackX_18 = TotalTickCount*6`, then
`uVar1*3`, `uVar1*3`, `uVar1*4` (`uVar1 = TotalTickCount`). VERIFIED.

#### B21.4 Document format

`.cfg` and `.rdp` = engine pseudo-XML text:
- `<Name>` … `</>` (innermost) or `</Name>`; `.rdp` uses `</>`, `.cfg` closes `Config` nodes by name;
- leaf value = text up to next `<` (trimmed);
- `.rdp` binary leaf: `CDATA[`, LE `uint32` byte count, raw bytes, `]`. Count mandatory (payloads contain
  `0x00`, `0x0A`, `0x0D`, `0x3C`); byte after declared length must be `]`, else reader refuses and names
  the offset (`WaterfallDocument.Parse`, `WaterfallFormatException`).

`.rdp` = flat top-level list; `.cfg` wraps in one `<Config>` with `<ConfigType>` `MAIN`.

`waterfall_falling_white_new.rdp` (55,436 B, stream `waterfall_01.cfg` plays):

| element | `<` at | payload | content |
|---|---|---|---|
| `FrameCount` | 0x0000 | — | `66` |
| `FrameTime` | 0x0013 | — | `33.333336` |
| `Looped` | 0x002c | — | `1` |
| `ParticleCount` | 0x003a | — | `56` |
| `SelfOcclusion` | 0x0050 | — | `0` |
| `Lighting` | 0x0065 | — | `1` |
| `DoSort` | 0x0075 | — | `0` |
| `Invincible` | 0x0083 | — | `0` |
| `MaxScale` | 0x0095 | — | `0.230400` |
| `Center` | 0x00ac | — | `x 0.650626  y -3.730574  z -0.008494` |
| `Extents` | 0x00eb | — | `x 1.313403  y 3.865170  z 0.501239` |
| `TexturePath` | 0x0129 | — | `data\graphics\effects\particles\maps\static_atlas\effects_particle_atlas_01.psd` |
| `Materials` | 0x018a | — | 4 × `Material` |
| `P_Starts` | 0x059e | 0x05a8 | 112 B = 56 × `uint16` |
| `P_Ends` | 0x0628 | 0x0630 | 112 B = 56 × `uint16` |
| `P_Materials` | 0x06b0 | 0x06bd | 56 B = 56 × `uint8` |
| `TotalTickCount` | 0x0705 | — | `3344` |
| `T_Positions` | 0x071e | 0x072b | 20,064 B = 3,344 × 6 |
| `T_Rotations` | 0x559b | 0x55a8 | 10,032 B = 3,344 × 3 |
| `T_Scales` | 0x7ce8 | 0x7cf2 | 10,032 B = 3,344 × 3 |
| `T_Colors` | 0xa432 | 0xa43c | 13,376 B = 3,344 × 4 |

Offsets differ per file; reader walks elements with declared counts. Second document byte for byte:
`waterfall_bottom_flow.rdp` (4,162 B: `FrameCount` 55, `ParticleCount` 4, `TotalTickCount` 204,
`P_Starts`@0x02a3 8 B, `T_Positions`@0x0321 1,224 B, `T_Rotations`@0x0806 612 B, `T_Scales`@0x0a84 612 B,
`T_Colors`@0x0d02 816 B).

`.rdm` binary arm: `puVar3[1..3]` = `FrameCount`/`FrameTime`/`MaxScale`; `puVar3[4..7]`/`[8..10]`/`[0xb..0xd]`
= `MaxSH`/`Center`/`Extents`. 1,748-byte `waterfall_01.rdm` starts with a document directory
(`52 44 4D 01 | 14 00 00 00 | 00 … 04 00 00 00 | 1C …`); header not located in the bytes. UNKNOWN, not
needed for `.rdp`.

#### B21.5 Fields ("20/20" = every shipped waterfall `.rdp`)

| field | meaning | status |
|---|---|---|
| `FrameCount` | frames per loop (49…114 shipped) | VERIFIED: modulus of `P_Starts`/`P_Ends` |
| `FrameTime` | frame duration; 16.6667, 17.9167, 22.5, 33.3333 ms | OBSERVED; ms INFERRED (33.333336 ≈ 1000/30, 17.916666 ≈ 1000/55.8) + `/1000` divisions (B21.9) |
| `Looped` | repeats (`1` in 20/20) | VERIFIED value, meaning by name |
| `ParticleCount` | particles alive over one loop | VERIFIED |
| `SelfOcclusion` | soft-particle self-occlusion flag (`1` in 4 of 20) | OBSERVED; one of the four ships the matching stream |
| `Lighting`, `DoSort`, `Invincible` | draw-state flags | OBSERVED (`Lighting` 1 in 6 of 10, `DoSort` 0 in 10/10). `Invincible` → `P+0xe`, no consumer |
| `MaxScale` | per-config max particle size (`ParticlePerInstanceScaleMax`), multiplies normalised scale texel | CONFIRMED 2026-11-13 (`functions_particle.fxh:638-651`; `P+0x10` → `+0x120`); 255 byte is the normaliser, not `MaxScale` |
| `Center`, `Extents` | box positions normalised to; `Extents` is **half** size | VERIFIED |
| `TexturePath` | authored atlas (`*.psd`): 8 of 20 carry it; others inherit `MovieTexPath` or none | VERIFIED; `*.psd` → `_0.dds` resolution = texture path's business |
| `Materials/Material` | `ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH`, `Additive`, `MovieFPS`, `MovieTexPath` | VERIFIED values (1–4 per file, 26 total); meaning by name except B21.11 |
| `P_Starts`, `P_Ends` | spawn frame and last alive frame, **wrapping** | VERIFIED |
| `P_Materials` | `uint8` index into `Materials` | VERIFIED (all below count; reader refuses otherwise) |
| `TotalTickCount` | total per-frame samples across particles | VERIFIED |
| `T_Positions` | 3 × `int16` per sample, normalised to `Center ± Extents` | VERIFIED |
| `T_Rotations` | three half-angles | CONFIRMED 2026-11-13 |
| `T_Scales` | 3 bytes, `byte/255` × `MaxScale`; world = `(byte/255)·MaxScale·emitterScale` (ramp OBSERVED: smooth, 0 at birth, 255 full) | CONFIRMED 2026-11-13 |
| `T_Colors` | RGBA8; RGB constant per particle = material tint; alpha 0 → peak → 0 | VERIFIED |
| `T_Occlusion` | 4 bytes/sample, only `waterfall_stream_top.rdp` (9,820 B = 2,455 × 4) | no engine consumer |
| `MaxSH` (`w,x,y,z`) | only `waterfall_stream_top.rdp` | UNKNOWN (read, preserved) |
| `ColorBoost` | `record+0x54 = pow(byte·0.07, 2.1) + 1` | VERIFIED (`FUN_141ede090`, `PowFloat32`, `0x400ccccd` = 2.1); shipped 0 → 1.0 |

`.cfg`: `ConfigType`, `Center.x/y/z`, `Extent.x/y/z`, `Radius` read; `RenderPropertyFlags`, `Mass`, `Drag`,
`MeshCenter.*`, `MeshExtent.*`, `MeshRadius`, `Sequences` preserved in `WaterfallEffect.UnreadFields` with
offsets (11 fields). Each `PARTICLE` node: `FileName` (`.rdp`), `ORIENTATION_TRANSFORM`
`Position`/`Rotation`/`Scale`, `DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice`, `TimeScale`, `WindImpact`,
`ReceiveShadows`, `SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`, `UseDepthBias`,
**`UseVeryHighDepthBias`**, `AdaptTerrainHeight`, `DelayFadeOut`, `AlwaysVisible`, `DarkenAtNight`, `Color`,
`Alpha`, `TextureAtlas` — `null` when absent (`<Name></>` empty in all six configs). Previously missed key:
`UseVeryHighDepthBias` (→ `ParticleFlags` bit 6 → 18-unit depth bias, `particle.fx:218`).

`.cfg` reader `FUN_141cb6070`: `Name`(+0x48), `FileName`(+0x68), `TimeScale`(+0xcc), `WindImpact`(+0xdc),
`ReceiveShadows`(+0xd0), `SoftParticlesEnabled`(+0xd1), `EarlyPass`(+0xd2), `IsEmitterBound`(+0xd3),
`UseDepthBias`(+0xd4), `UseVeryHighDepthBias`(+0xd5), `AdaptTerrainHeight`(+0xd6), `DelayFadeOut`(+0xd7),
`AlwaysVisible`(+0xd8), `DarkenAtNight`(+0xd9), `Color`(+0xe0), `Alpha`(+0xec), `TextureAtlas`(+0xf0),
transformers `ORIENTATION_TRANSFORM` +0x18, `DAYNIGHT_TRANSFORM` +0x30. VERIFIED.

#### B21.6 Stream layout

`TotalTickCount` = **sum of particle lifetimes**.
1. `lifetime(p) = ((P_Ends[p] − P_Starts[p]) mod FrameCount) + 1`; spawn at 65 of 66, die at 56 → 58 frames
   (`waterfall_falling_white_new.rdp` particle 0). VERIFIED 20/20: `max(P_Starts) < FrameCount`,
   `max(P_Ends) < FrameCount`, `Σ lifetime(p) == TotalTickCount`; reader refuses disagreement.
2. `T_` streams = tracks concatenated in particle order, `lifetime(p)` samples each:
   `file length = Σ_p lifetime(p) × stride`. VERIFIED: `waterfall_bottom_flow.rdp` mean in-block step 1,367
   int16 units vs boundary 80,001 (58×); other four documents within-block 565…1,434 vs boundary 47,142…80,001.
3. `P_Starts` = spawn schedule: `waterfall_falling_white_new.rdp` spawns 4 every 5 frames (65, 60, 55, … 0,
   four times, 56 particles).

No spawn rate/velocity/gravity/emitter shape (`Gravity`, `Velocity`, `Speed`, `Acceleration`, `Wind`: zero
occurrences in 20). `velocity = (position[k+1] − position[k]) / (FrameTime/1000)`, acceleration = second
difference; emitter shape = bounding box of `Positions[0]` = a **line**: x, y spans ~0.0–0.3 for falling
streams, z 0.7–1.8 (lip along z). Sheets: `bottom_flow` z 6.21, `foam_wave` z 3.43; horizontal sprays y span
0.01–0.03. Mean y acceleration not −9.81, mostly not constant (`falling_white_new` particle 0 `vy` 0.04 →
−4.5 → −1.3 u/s); average vertical curvature of the art, not a physical constant.

#### B21.7 Positions, colours, scales

`position = Center + (raw / 32767) · Extents` (component-wise, object space). VERIFIED:
- `/32767` only divisor mapping onto the box: all 20 reach 32767, never exceed; reader rejects out-of-box.
- `waterfall_bottom_flow.rdp` x `−2.689 … 2.393` = `−0.147128 ± 2.541557` = `Center.x ± Extents.x` (3
  decimals); y `0.0073 … 0.1140`. `Extents` half size (the `.ifo` `BoundingBox/Extents`).
- `waterfall_falling_white_new.rdp` particle 0 frame 0 raw `(-32766, 32496, 10975)` → `(-0.662737,
  0.102880, 0.159384)`, top-left corner (water leaves lip).

Extents not re-derived per frame; moved effect moves both.

`T_Colors`: RGB constant = material tint (`falling_white_new` 205,205,205; `bottom_flow` 198,147,116;
`stream_top` 255,255,255; `bottom_fog` 255,202,184); alpha 0 → peak 197/48/232/118 → 0.

`T_Scales`: `falling_white_new` 0 → 213 → 246 → 255; `bottom_flow` constant per particle (248, 247, 255,
`MaxScale` 0.869222) → 255 axis = 0.869222 world units before emitter scale.

#### B21.8 The five channel textures

`FUN_141edb0f0` → five builders, names via `FUN_140051850(&desc, "ParticleObject m_p…")` (UTF-16 at
`0x14520e208/3c0/410/4e0/530`):

| builder | field | debug name | content |
|---|---|---|---|
| `FUN_141edb4b0` | `P+0xa8` | `m_pParticlePositionTex` | 3 × 10-bit position |
| `FUN_141edba50` | `P+0xb0` | `m_pParticleRotationTex` | quaternion, 4 × 8-bit |
| `FUN_141edbe70` | `P+0xb8` | `m_pParticleScaleTex` | scale xyz + material, 4 × 8-bit |
| `FUN_141edc110` | `P+0xc0` | `m_pParticleColorTex` | RGBA8 |
| `FUN_141ede840` | `P+0xc8` | `m_pBornTex` | `(material, stagger, lifetime, 1)` |

VERIFIED (`constants_particle.fxh:112-116`: `cParticleBornTex` `Texture1D`, others `Texture2D`).

Layout `width = FrameCount`, `height = ParticleCount`:

```
141edb35e:  uVar1 = (P+0x78 − P+0x70) / 6            // = ParticleCount
141edb37x:  uVar12 = uVar1 * 0x10000 | *(ushort*)(P+4)   // height<<16 | FrameCount
141edb39x:  buffer = alloc((count & 0xffff) * *(ushort*)(P+4) * 4)
```

`P+0x70`: one 6-byte record per particle `u16 P_Starts, u16 P_Ends, u8 P_Materials, u8 pad`
(`FUN_141ede250`: `*(u16*)(rec+0)=start; *(u16*)(rec+2)=end; *(u8*)(rec+4)=material`). VERIFIED. Staging
`ParticleCount × FrameCount × 4` bytes → born builder (`FUN_141ede840`, uses first `ParticleCount` dwords);
other four get stream pointer as 3rd argument (`uStack_98`, `lVar17`, `lVar16`, `lVar13` = `T_Positions`,
`T_Rotations`, `T_Scales`, `T_Colors`). 4th/5th parameters (staging pointer) INFERRED; write indices VERIFIED.

Per particle `i`, every column `c` in `0 … FrameCount-1`:

```
141edb5xx (positions):
   start = rec[i].start ; end = rec[i].end
   alive(c) = (start <= end) ? (start <= c <= end) : (c >= start || c <= end)
   sample   = (c - start) mod FrameCount          // index inside this particle's track
   texel    = track[sample] * (1/32767) * 0.5 + 0.5
   write    at (i * FrameCount + c)               // row-major, row = particle
```

- `1/32767` = `0x14550d434` = `3.0518509447574615e-05`, at `141edb597` region; `0.5` = `0x14550d700`;
  `fStack_b8 = fVar20*0.5 + 0.5`. VERIFIED = `PositionDivisor` of `src/IslandEditor.Sequence/WaterfallEffect.cs:310`.
- Row stride `FrameCount`: `iStack_104 += uStack_fc`, `uStack_fc = *(ushort*)(desc+0xc)`, index
  `(iStack_104 + column) * 4`. VERIFIED.
- Scale writes `mat/255` in 4th channel (`fStack_8c = *(byte*)(rec+4) * 0.00390625`); colour writes `0`
  outside life (`code_r0x000141edc1d2: uVar8 = 0`); scale zero vector. VERIFIED; position out-of-life
  UNKNOWN (B24.2), invisible (colour 0, PS clips on alpha). [`0.00390625` = 1/256 while comment says
  `mat/255`; replay rule uses `material/256`. Kept as written.]

Frame evidence (`anno1800_frame100367.rdc.draws.jsonl` + `.resources.json`):

| # | event | instances | position tex | rotation tex | born tex | `.rdp` |
|---|---|---|---|---|---|---|
| 1 | 19400 | 99 | 51×99 `R10G10B10A2_UNORM` | 51×99 `R8G8B8A8_UNORM` | 1D × 99 | `waterfall_hit_bottom(.rdp/_new)` — 51 / 99 |
| 2 | 19404 | 42 | — | — | — | `waterfall_hit_bottom_02` — 51 / **42** |
| 3 | 19409 | 181 | — | — | — | `waterfall_bottom_vapor` — 102 / **181** |
| 4 | 19422 | 56 | — | — | — | `waterfall_falling_white` — 66 / **56** |
| 5 | 19436 | 54 | — | — | — | `waterfall_falling_white_bottom` — 66 / **54** |

487 particle draws, each `DrawIndexedInstanced(indices = 6, instances = <ParticleCount>)`; width
`FrameCount`, height `ParticleCount`, born 1-D. Formats `R10G10B10A2` (positions), `R8G8B8A8` (other four).

#### B21.9 Clock and constant block

`FUN_141cb48f0(startTick, wrap, instance)` (29 instructions):

```c
P = *(ParticleSystem**)(instance->config + 0x88);
if (!P || !P->loadedOk /*+1*/ || P->failed /*+2*/) return 0.0f;
age = (float)ticks /
      ( (float)P->FrameCount * P->FrameTime * instance->config->TimeScale /*+0xcc*/
                             * instance->timeScaleMul /*+0x4c*/ );
if (P->Looped) age += (float)(((uint)instance & 0xfff) % 0x25) * 0.027027028f;  // 1/37
if (wrap && age > 1.0f && P->Looped) age -= floorf(age);
```

VERIFIED (`[lVar1+4]`, `[lVar1+8]`, `[config+0xcc]`, `[instance+0x4c]`; `0x25` = 37, `0.027027028` = 1/37).
`P+4` FrameCount, `P+8` FrameTime, `P+0xc` Looped.

Unit: `ticks` = `*(int*)(*(DAT_1462bc7d0+0x4d60)+0x34)` (session clock). Sibling `+0x3c` → seconds by
`(float)x / 1000.0f`, clamped 0.1 s, in `FUN_141e82870`; day/night fade in `FUN_141cb49d0` divides the delta
by `1200.0` / `1500.0` (ms fade from `DAYNIGHT_TRANSFORM/FadeTime`). VERIFIED for divisions; "+0x34 is ms"
INFERRED.

`loopSeconds = FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000`: `waterfall_falling_white_new`
(66, 33.333, `TimeScale 3.4` from `waterfall_01.cfg`) = **7.48 s**; `waterfall_03_bttm` (`TimeScale 1`) = 2.2 s.

`FUN_141cb49d0`:

```
if (instance->visible /*+0x27*/) {
    instance->age /*+0x58*/ = FUN_141cb48f0(now_ms /*+0x34*/ - instance->startTick /*+0x48*/, 1, instance);
    FUN_141cb52f0(instance, drawCall);          // age → emitter-matrix index
}
```

VERIFIED (`*(undefined4*)(param_1+0x58) = uVar14`). `FUN_141cb52f0`:
`index = clamp((age − floorf(age)) * FrameCount, 0, FrameCount−1)` VERIFIED.

`FUN_141d985a0` (`FillParticleStructuredBuffers`, 954 instructions), stride **0x130**
(`*param_3 * 0x130 + *(param_1+0x170)`):

```
entry->ParticleCount          (+0x10c) = (P+0x78 − P+0x70)/6      // ParticleCount
entry->ParticleFrameCount     (+0x11c) = *(uint*)(P+4)             // FrameCount
entry->ParticlePerInstanceScaleMax (+0x120) = *(float*)(P+0x10)    // MaxScale
entry->ParticleCenter         (+0x100) = *(vec3*)(P+0x14)
entry->ParticleExtents        (+0x110) = *(vec3*)(P+0x20)
entry->ParticleAge            (+0x74)  = *(float*)(instance+0x58)
entry->ParticleColor          (+0x60)  = instanceRGBA8/255 ⊗ cfg(Color.xyz, Alpha)
entry->ParticleScale          (+0x70)  = instance scale (cfg ORIENTATION_TRANSFORM Scale)
entry->ParticleWindImpactPerFrame (+0x78) = FrameCount·FrameTime·TimeScale·timeScaleMul / FrameCount · WindImpact · min(2, x)
```

VERIFIED (`+0x120` reads `uVar5+0x10`; `+0x11c` reads `uVar5+4`; `+0x74` reads `alStackX_10[0]+0x58`). Matches
`ParticlePerConfigDataCB` (`constants_particle.fxh:23-35`) with `PARTICLE_MAX_MATERIAL_COUNT = 8` (crops
0x00..0x80, params 0x80..0x100, Center 0x100, … MaxScale 0x120, pad 0x124) — VERIFIED by params base
`pfVar22[0x1e] = lVar21 + 8 + 0x78 = +0x80`.

`T_Scales` × `MaxScale` (`functions_particle.fxh:638-651`):

```hlsl
float4 scaleSample = SAMPLETEXTURE2D_LOD(cParticleScaleTex, cLinearWrapSampler, tickCoords, 0);
scale = scaleSample.xyz;
scale *= cParticlePerConfigData[...].ParticlePerInstanceScaleMax;   // <-- MaxScale
materialID = scaleSample.w * 256.0;
```

VERIFIED twice (CPU fill + shader).

Replay rule (engine order):

```
# --- once per .rdp (FUN_141edac80 + stage readers) -------------------------------
P.FrameCount, P.FrameTime(ms), P.MaxScale, P.Center, P.Extents, P.Looped
P.Materials[i] = { crop(u0,v0,du,dv), ViewAligned, Additive, LineType, ColorBoost=pow(b·0.07,2.1)+1 }
P.Particle[j] = { start, end, material }                      # P_Starts/P_Ends/P_Materials
built textures, width = FrameCount, height = ParticleCount:
  for j, for c in 0..FrameCount-1:                            # every column is written
     inLife = start<=end ? start<=c<=end : (c>=start or c<=end)
     k      = (c - start) mod FrameCount
     posTex [c,j] = float4(track.xyz[k] / 32767 * 0.5 + 0.5, 1)       # R10G10B10A2
     rotTex [c,j] = float4(q.xyz, q.w) * 0.5 + 0.5                    # R8G8B8A8, see B21.10
     sclTex [c,j] = float4(track.xyz[k]/255, material/256)            # R8G8B8A8
     colTex [c,j] = inLife ? track.rgba[k]/255 : (0,0,0,0)            # R8G8B8A8
  bornTex1D[j] = (material/255, stagger_j/255, min(lifetime,255)/255, 1)

# --- once per frame, per emitter instance --------------------------------------
loop      = FrameCount * FrameTime_ms * TimeScale * timeScaleMul      # ms
age       = (now_ms - startTick) / loop
if (Looped) age += ((ptr & 0xfff) % 37) / 37                           # per-instance desync
if (Looped) age = frac(age)                                            # else it runs past 1 once
ParticleAge = age

# --- per particle (particle.fx vsParticle/psParticle) --------------------------
uv.x = age (+0.5/FrameCount texel), wrap-sampled        # sub-frame linear interpolation
uv.y = (particleID + 0.5) / ParticleCount
uv.x += -(1/FrameCount) * (1 - bornTex.g)               # "interpolate with last tick"
posOS   = ParticleCenter + (tex2D(posTex,uv).xyz*2-1) * ParticleExtents
q       = tex2D(rotTex,uv)*2-1                          # (x,y,z,w)
scale   = tex2D(sclTex,uv).xyz * MaxScale ; mat = round(w*256)
colour  = tex2D(colTex,uv) * ParticleColor
if (colour.a < 0.02) positionWS = 0                      # degenerate triangle
offsetOS = RotateWithQuaternion(cornerOS, q) * scale
if (ViewAligned) offsetWS = (offsetOS.x, offsetOS.z, 0) in view space
else             offsetWS = offsetOS in emitter/object space
ws      = emitterMatrix * (posOS + offsetWS)  (+ wind, 0 for these streams)
alpha  *= saturate(8·dot(quadNormal,camDir)²)  when not ViewAligned
out     = colour * texture(atlas crop) ; clip(a − 0.002)
```

Shader: `particle.fx:114-130` (`GetTexCoordsForParticleAtAge`, `FetchPositionData`, `FetchRotationData`,
`FetchColorData`, `FetchScaleDataAndMaterialID`), `functions_particle.fxh:439-489` (uv), `:594-651` (fetch),
`:341-435` (offset + quaternion), `particle.fx:206-233` (cull, depth bias), `:817-966` (PS).

#### B21.10 `T_Rotations` — three half-angles

`FUN_141edba50`, `0x141edbb06 … 0x141edbc3x`:

```
141edbb06  MOVSS XMM1,[0x14550dc44]      ; 6.2831855 = 2π
141edbb0e  MOVSS XMM2,[0x14550de68]      ; 255.0
141edbb16  MOVSS XMM12,[0x14550d700]     ; 0.5
141edbb1f  MOVSS XMM13,[0x14550e1b0]     ; -1.0   (the hemisphere flip)
141edbba1  MOVZX EAX,byte [track+0]      ; byte 0
141edbba9  CVTSI2SS XMM9,EAX
141edbbae  MULSS XMM9,XMM1               ; * 2π
141edbbb3  DIVSS XMM9,XMM2               ; / 255
141edbbe4  MULSS XMM9,XMM12              ; * 0.5      -> half-angle h0 = byte0·π/255
141edbbed  CALL 0x144999cf0              ; cosf
141edbbf6..0x141edbc10                   ; same for byte 1 (h1) and byte 2 (h2)
141edbc1c  CALL 0x14499aa00   (×3)       ; sinf
```

`h = byte · π / 255`; full rotation `2h = byte·2π/255` → one byte = one full turn, steps `360/255 ≈ 1.41°`. VERIFIED.

Components (`fVar22, fVar21, fVar26, fVar18` = texel `.r, .g, .b, .a`):

```
qx = s2·s1·c0 − c2·c1·s0
qy = s2·c1·s0 − s1·c2·c0
qz = −c1·s2·c0 − s1·c2·s0
qw = s2·s1·s0 + c2·c1·c0        (si = sin hi, ci = cos hi, i = byte index)
```

Exhaustive search (3! axis assignments × 2³ sign patterns × 3! product orders, `sympy`) → exactly one:

```
byte 0 -> X axis, byte 1 -> Y axis, byte 2 -> Z axis, all three angles negated,
q = qY(−2h1) · qZ(−2h2) · qX(−2h0)          (Hamilton product; X applied first, then Z, then Y)
```

VERIFIED.

- CPU: `texel = (qx,qy,qz,qw) · 0.5 + 0.5` via format vtable slot `+0xb0` (`CALL qword ptr [RAX+0xb0]` at
  `0x141edbd51`) → `R8G8B8A8_UNORM` (OBSERVED in capture).
- Shader: `FetchRotationData` → `sample*2 − 1` (`functions_particle.fxh:615-624`);
  `RotateWithQuaternion(p, q) = p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)` (`functions.fxh:298`) → order (x, y, z, w).
- Hemisphere continuity: `if (uVar14 != 0 && fVar22·prev.x + fVar21·prev.y + fVar26·prev.z < 0) { all *= -1 }`
  (`141edbcxx`). VERIFIED. Needed because shader linearly interpolates (`cLinearWrapSampler`).
- Not normalised after ubJSON → interpolated as 4 channels; port either (a) reproduces 8-bit quantisation +
  linear lerp (what the game does) or (b) slerps (differs slightly).

#### B21.11 `T_Occlusion`, `MaxSH`, `cropUVWH`

`T_Occlusion`: string absent from `Anno1800.exe` (raw ASCII/UTF-16 scan, `inventory/strings.tsv`, 110,261
strings; `find T_Occlusion` → 0). Self-occlusion analytic (`functions_particle.fxh:312-337`):
`saturate(dot(normalize((centerWS−posWS)/|extentsWS|), cLgtDirection)·(−0.5)+0.5) · SELF_OCCLUSION_INFLUENCE(=1.0)`.
VERIFIED. Class 1.

`MaxSH`: `ReadVectorProperty(parser, "MaxSH", P+0x44)` — 4 floats, by member name `"w"` → `+0xc`, `"x"` →
`+0`, `"y"` → `+4`, `"z"` → `+8`; name pointers `0x1450509b8 "x"`, `0x1450509bc "y"`, `0x145050a00 "z"`,
`0x1450509fc "w"` (VERIFIED). No reader of `P+0x44` found (`FillParticleStructuredBuffers` copies `+0x14`,
`+0x20`, `+4`, `+0x10` only; `constants_particle.fxh` no SH field). UNKNOWN; may feed scattering/ambient
outside particle renderer.

`cropUVWH` = `(u0, v0, du, dv)`:
- `ReadVectorProperty(parser, "cropUVWH", …)` → slots `(x, y, z, w)`; material record's first float4
  (`crops[i] ← material[i]+0x00 … +0x10`).
- Shader `cropCoords = crops.rg + uv * crops.ba` (`particle.fx:842`, `:975`, `:1083`).
- Inset: `crops.x += 1/w; crops.y += 1/h; crops.z -= 2/w; crops.w -= 2/h` (`FillParticleStructuredBuffers`,
  `141d97a5x` region, `fVar32 = 1/(uint)(tex+0xac & 0xffff)`, `fVar27 = 1/(uint)((tex+0xac)>>0x10)`). Pairing
  `(slot0, slot2) = (u0, du)`, `(slot1, slot3) = (v0, dv)`. VERIFIED. `waterfall_falling_white.rdp`
  `<x>0.879883 <y>0.253906 <z>0.113281 <w>0.117188` → u 0.880…0.993, v 0.254…0.371.
- Inset when no movie texture (`record+0x18 == 0`, movie speed `record+0x30 == −1.0`) and atlas exists
  (`FUN_141ede090` sets `record+0x11 = 0` in movie branch). VERIFIED condition; movie vs static semantics
  INFERRED (`param_3+0x18` → `record[3]` movie, else `param_3+0x78` → `record[7]` static).
- Movie particle: `crops` = `(speedFactor, movieFrameCount, −hasMotionTex, −motionMultiplier)`
  (`functions_particle.fxh:80-99`). VERIFIED.

#### B21.12 The draw

Technique: `FUN_141cb6f40` → `FindTechniqueSetByName(engine, &this->techniqueSet[mode + 0x12],
"data/shaders/fx/particle.fx", &defines, …)` (`0x141cb756b`: `FUN_140051850(&name, &UNK_1451eb420)`). VERIFIED.

| condition | define |
|---|---|
| any material `+0x58 == 1` and ViewAligned (`+0x11`), or `mode == 0` | `PARTICLE_ADDITIVE` |
| `P.SelfOcclusion` (`P+0x41`), not additive, `mode ∉ {3,6}` | `PARTICLE_ENABLE_SELF_OCCLUSION` |
| `cfg.ReceiveShadows` (`+0xd0`), not additive, `mode ∉ {3,6}` | `PARTICLE_USE_SHADOWMAP` |
| `mode == 3` | `PARTICLE_REFRACTIVE` |
| `P.Lighting` (`P+0x40`), not additive, `mode != 3` | `PARTICLE_ENABLE_LIGHTING` |
| `mode == 2` | `PARTICLE_MESH_PARTICLE` |
| `mode == 4` / `5` / `6` | `PARTICLE_MARCHING_VOLUME_LINE` / `PARTICLE_STATIC_VOLUME_LINE` / `PARTICLE_WAVE_PARTICLE` |

VERIFIED (strings, flags); mode naming INFERRED.

Waterfall data (10 files under `data/graphics/effects/particles/water/waterfall/`, 20 in install):
`Additive = 0` all, `ViewAligned = 1` all, `Lighting = 1` in 6 of 10, `SelfOcclusion = 1` in 4 of 10,
`DoSort = 0` 10/10, `Looped = 1`. `waterfall_01.cfg`: `ReceiveShadows 1`, `SoftParticlesEnabled 1`,
`EarlyPass 0`, `IsEmitterBound 1`, `UseDepthBias 0`, `DarkenAtNight 1`, `Color 3,3,3`, `Alpha 1`,
`TimeScale 3.4` (falling sheet) / `1.0` (rest), `FadeTime 3.0`, `TimeSlice 4`, `TextureAtlas` empty. OBSERVED.
→ mode 1 (alpha), `PARTICLE_ENABLE_LIGHTING` (+ `SELF_OCCLUSION`/`SHADOWMAP` where set), **`ParticleDefault`**, `p0`:

```
renderstateblock sbParticleAlpha {  ZEnable = TRUE;  CullMode = NONE;
                                    ZWriteEnable = FALSE;  STANDARD_ALPHA_BLEND_STATES; }
```

(`particle.fx:1126-1132`), targets `RTT_DEFAULT` + `RTT_REFLECTION` (`:1180-1216`), `TriList`, `VertexLayout = P2f`. VERIFIED.

Pass: `FUN_141c389b0` (515 instructions) registers `"Particles After Transparent"` at `0x141c390e9`
(`FUN_141c3d9f0(param_1, 6, 10, &UNK_141c39790, UNK_1451e3c30)`) VERIFIED. List neighbours: `Transparent
Physics` → `Transparent Light Volumes` → **`Bind ReadOnly Depth`** → `Render Water Effects` → `Transparent
Environment` → **`Particles After Transparent`** → `Unbind ReadOnly Depth` → `Ghost Transparent` → `Misc
(Arrows etc.)` → `Transparent Debug` → `Transparent Physics`(0x12) → `BorderLine` → `Undiscovered` →
`CloudLayer, Rain & Snow etc.` → `Light Lens-Flares` (OBSERVED). 3rd argument = IO/definition id, not order
key (INFERRED; repeats `0xc` twice). `EarlyPass 0` → not in `Early Particles` (`0x1451e40a0`, list 5)
(VERIFIED value, INFERRED mapping).

| fact | value | evidence |
|---|---|---|
| draw call | `DrawIndexedInstanced(indices = 6, instances = ParticleCount)` | 487 draws, `anno1800_frame100367.rdc.draws.jsonl` |
| colour target | `2D Render Target 616` 3840×2160 `R16G16B16A16_FLOAT`, `Texture2DMS` (MSAA 2) | `resources.json` |
| depth target | `2D Depth Target 617` 3840×2160 `D32S8_TYPELESS` as `cReadOnlyDepthBuffer` | same |
| vertex resources | `cParticleBornTex`, `cParticleColorTex`, `cParticlePositionTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleMovieTex`, `cbParticleOffsets`, `cbParticleNonEmitterBound`, `cbParticleSortingIndices`, `cParticlePerConfig`, `cParticlePerConfigData`, `cParticlePerDrawCall` | event 19400 |
| pixel resources | `cParticleMaterialTex` (**1024×1024 BC3**) or `cParticleMovieTex` (**9728×256 BC7**, 9 mips), `cReadOnlyDepthBuffer`, `cShadowMap`, `cShadowInformation` | events 19409 / 19400 |
| atlas vs filmstrip | physical streams name `effects_particle_atlas_01.psd` (→ 1024² BC3); `data/graphics/effects/animated/waterfall_01.rdm` + `waterfall_diff_0…4.dds` = movie form; draw with `cParticleMaterialTex = ResourceId::0` + real `cParticleMovieTex` → movie branch for `waterfall_01.rdm` | draws 19400 vs 19409 |

`cShadowMap`/`cShadowInformation` consistent with `PARTICLE_USE_SHADOWMAP`. `cParticleNonEmitterBound`
bound though `IsEmitterBound 1`; branch by `ParticleFlags` bit 1 (`functions_particle.fxh:10-14`) at run time.

Material record (EF §11.5, headed "`T_Occlusion` in the material record"): `MaxSH`, `cropUVWH`, `Additive`
in the record built by `FUN_141ede090`; `ColorBoost` exponent `0x400ccccd` = 2.1; `LineLength·0.0625` at
`record+0x5c` when additive, tiling at `+0x60`; `LineType`/`LineLength`/`LineTiling` matter only for mode 4/5.

#### B21.13 Viewer (implemented 2026-11-13)

Textures: `src\IslandEditor.Viewer\Water\WaterfallTextures.cs` builds the five per B21.8-B21.10 (width
`FrameCount`, height `ParticleCount`, `(c - start) mod FrameCount`, colour/scale zeroed outside life, born
row `(material, j/N, lifetime, 255)`, half-angle quaternion + hemisphere flip). Deviation: positions
`R16G16B16A16_FLOAT` instead of `R10G10B10A2_UNORM` (same 0..1, more precision; decode `texel*2-1` unchanged).
Four tests in `tests\IslandEditor.Tests\WaterfallTexturesTests.cs` (sizes, track round-trip, out-of-life
zeroing, identity/one-turn quaternion).

Island resolution: `Water\WaterfallScene.cs` — GUID → `assets.xml` → `.cfg` → `.rdp`; placement
`Position`/`Direction`/`Scale`, emitter `Offset`/`Rotation`/`TransformScale`/`Colour`/`Alpha`/`TimeScale`;
one texture set per distinct `.rdp`. `colony01_c_01`:

```
waterfalls 744 particle stream(s) over 3 effect(s) and 6 distinct .rdp, 48,394 particle(s),
           714 KiB of baked textures (one set per .rdp)
```

prints `RO-WATERFALL waterfall.clock`.

Draw: `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl`, one `DrawInstanced(6, ParticleCount)` per
emitter, no VB, scene colour, depth test on / write off, alpha blend (`Additive 0`), after water and
transparent props. A/B `ISLAND_NO_WATERFALLS=1`, `colony01_c_01`, `--target 314,8,404 --distance 25`:
**3,919 pixels** (0.86 % of frame, one waterfall cell at 39 %).

Fixed defects: root signature had sampler + SRV table pixel-only while VS samples tracks (PSO
`E_INVALIDARG`, software rasteriser fallback); billboard used `offsetOS.y` instead of `offsetOS.z` (line);
degenerate particle with `w = 0` (divide by zero, can cover frame).

Approximate: age = scene clock (no spawn event); desync = stable function of placement (engine: pointer
hash); atlas crop applied, not compared to captured sprite. `ISLAND_WATERFALL_NODEPTH=1` separates depth
rejection from missing draw.

Depth bias: `particle.fx:215-226` moves vertex 1 world unit toward `cCamPosition` (18 with
`UseVeryHighDepthBias`), re-projects z only; viewer applies in `WaterfallVS`; no effect on real data — all
six `.cfg` declare `UseDepthBias 0`, none `UseVeryHighDepthBias`:

```
data/graphics/effects/animated/waterfall_01.cfg       <UseDepthBias>0</UseDepthBias> ×3
data/graphics/effects/water/waterfall_01.cfg          <UseDepthBias>0</UseDepthBias> ×5
data/graphics/effects/water/waterfall_01_bttm.cfg     ×3
data/graphics/effects/water/waterfall_02_bttm.cfg     ×1
data/graphics/effects/water/waterfall_03_bttm.cfg     ×2
data/dlc06/graphics/effects/water/waterfall_01_darker.cfg ×5
```

Crops per particle: `particle.fx:842` `cropCoords = CropUVWH[MaterialIndex].rg + TexCoord.xy *
CropUVWH[MaterialIndex].ba`, `MaterialIndex` from scale track w; `waterfall_falling_white_new.rdp` has 4
materials, particles name 0-3. Uploaded per stream as 1 × N `R32G32B32A32_FLOAT` row (t6), loaded by
material index; earlier "first particle's material" wrong. Cells: `waterfall_falling_white_new` = (0.88,
0.254, 0.113, 0.117) all four; `waterfall_bottom_vapor` = (0, 0.126, 0.123, 0.123). Structured buffer
fails: `StructureByteStride = 16` on a stride-less resource reads zero; 16 as *Alignment* → `E_INVALIDARG`
(0 or 64 KiB only); `Texture2D.Load(int3(materialIndex, 0, 0))` used.

Porting traps: row filled for every column, sample index wraps (else sheet pops in); phase sub-frame
interpolated (why hemisphere flip exists).

Mesh half undrawn: `data/graphics/effects/animated/waterfall_01.cfg` (`cWaterFlowTex` + `cFlowSpeed 0.25` +
`waterfall_01.rdm`, 1,748 B), `waterfall_foam_01.rdm` (1,272 B), `fallin_water_plane.rdm` (1,039 B) =
movie/mesh family, no pass. Island placements resolve to `effects/water/waterfall_0*.cfg`, particle-only
(`--dump-props`: "config declares no mesh … sections: Particles, Sequences").

#### B21.14 Population evidence

`SequenceCore --waterfalls <game> [csv]`: **0 failure(s)** over 51 configs, 182 emitter rows.
`EveryShippedWaterfallParticleDocumentDecodes` decodes all **20** `.rdp`, asserts B21.6-B21.7 invariants and
totals (179,348 ticks, 2,349 particles, 1 document with occlusion data). Per-document table lives in the
superseded source docs; file inventory `DATA.md` §4.

---

### B22. Other water effects — animation and frame defects (EF §14)

#### B22.1 What the engine animates

- Small-wave displacement: per vertex four samples, `float3(coords, cWaveTime)` into two 512×512×48 volumes
  (`water_ocean.fx:870-877`, `OCEAN.md` §7). `cWaveTime` in `cbOceanFFT`: **5.3198805** (`frame12456`),
  **159.0617981** (`frame100367`) — seconds. 48 slices, wraps in phase: two `--scene-time` 10 s apart land
  on the same slice; A/B must differ by less than a cycle.
- Small-wave normal/detail: `:248` `cSmallWaveGradientMap` at `input.TexCoord`; `:298` at `detailTexCoords`
  with explicit derivatives; detail coords scroll by a 3D noise volume at `cTimer.x * 0.06` / `0.03`
  (`:272`, `:650`).
- Coast/beach waves: `:716-739` inside `/* … */` in ocean shader; live copy `water_physical_waves.fx:206-253`
  (`OCEAN.md` §11): `coastWaveProgress1 = 1.0 - frac(cTimer.x * 0.07) * 0.95`, `beachWaveProgress1 =
  frac(cTimer.x * 0.07) * 0.81`, three coast rings at 0.3/0.2/0.25 s steps, three beach waves phase
  0.0/0.3/0.6 — shipped rhythm.
- Flow (rivers): `:606` (`INLAND.md`), needs island `WaterFlow` grid (not uploaded); river pass animates
  from cluster flow map.
- Large waves (FFT): `:1019` `cWaveHeightsFFT`; chain `OCEAN.md` §6, `cbOceanFFT` (`cWaveTime`,
  `cChoppyScale 1.4`, `cGridLen 0.125`, `cDisplacementScale 0.0039062`, `cUVScale 0.0625`,
  `cPerlinAmplitude 35 39 46`, `cPerlinOctave 0.45 0.23 1.09`, `cPerlinGradient 2.0 2.2 2.6`).
- Waterfalls: B21.

#### B22.2 Port order

| # | step | evidence | acceptance |
|---:|---|---|---|
| 1 | `cTimer` in water block from `SceneSeconds` at 1× | single-source clock (`Dx12Viewer.cs:171`) | unit test `SceneSeconds` advances by wall delta |
| 2 | upload two 512×512×48 volumes, bind | shipped formats | bound and printed |
| 3 | VS displacement `:870-877` | | t=0 vs t=1 differs, t=0 vs t=0 identical |
| 4 | gradient/detail normals `:248`, `:298` + noise scroll | | ditto; normal changes without height change |
| 5 | `WaterInfos`/`WaterFlow` + coast/beach + flow | | shoreline and river band animate |
| 6 | ocean FFT chain | `OCEAN.md` §6 | `cWaveHeightsFFT` matches reference capture FFT target |
| 7 | river ribbons from 536 splines | `INLAND.md` §2 | river visible, colour = spline palette entry |
| 8 | waterfall mesh + flow-map scroll | `DATA.md` §4 | fall draws on an island that places one |
| 9 | `.rdp` particle pass | B21 | **done 2026-11-13**, A/B 3,919 px |

Steps 1-3 = first increment. Must not: invent wave formulas (untraced term → static surface + omission);
"looks like waves" acceptance (frame diff between scene times + bound-resource log); substitute
`waves_small_*` with a 2D approximation (48 slices).

#### B22.3 Per-frame sea strobe (fixed)

Symptom (live window, 2026-11-12): sea alternated normal blue / pale clear; headless `--screenshot` never
showed it (frame slot 0 only). Cause: `WaterPass.WriteConstants` sliced with `ConstantFloats = 120` (bytes
0 / 480 / 960), `Draw` bound with `FrameSlotBytes = 512` (0 / 512 / 1024); frames 1, 2 read 32-byte-shifted
`waterInvViewProj`, `waterDeep`, `waterParams` + uninitialised bytes. Fix: write stride
`FrameSlotBytes / sizeof(float)` (128 floats); `ConstantFloats` (120) = used length in 512-byte slot. After
(windowed, `--debug-device`, 36 s, ~1000 frames): 2 `d3d12` errors, both pre-existing `NOT FOUND`
(`flower_earth_diff.psd`, 12 Plant meshes without `.fxo`).

#### B22.4 Root-CBV alignment errors (fixed)

`d3d12:710 SetGraphicsRootConstantBufferView: Pointer ... is incorrectly aligned` ×21,370 in 40 s (all ≡ 80
mod 256, 256 apart). Plant block `instances*64 + instances*256 + 32784` bound as root CBV per draw; 32784
not a multiple of 256 → every frame > 0 misaligned (one-instance batch gives 80). Stride now
`AlignRootCbv(...)`; `_shippedFrameBytes` (3072) and `+2816` per-context block already aligned. With debug
layer these are ERRORs; undefined reads → second source of vegetation/water flicker.

---

### B23. Absent from the particle draw (EF §15; `DELIVERY-WATER` §11 dated correction)

- soft-particle depth fade (`SoftParticlesEnabled 1`) — **implemented 2026-11-24**: `Shaders/Waterfall.hlsl` ports `GetSoftParticleFactor` (`functions_particle.fxh:655-695`, `SOFT_DELTA_THRESHOLD 0.2` `particle.fx:2`, inputs `particle.fx:132,250-253`) against the water pass depth copy at t7; A/B on `moderate_c_01` (`--target 644,45,285 --distance 70`, `ISLAND_WATERFALL_NO_SOFT=1` arm): 668 changed pixels, all where spray meets rock, debug layer clean. Viewer rule: `totalScaleX` = scale texel x MaxScale;
- shadow-map multiply (`ReceiveShadows 1`) — **implemented 2026-11-24** with the full `psParticle` lighting block (`particle.fx:874-943`: ambient 0.7 / diffuse 1.0, 40% `cLgtDiffuse`, `SHADOWMAP_INFLUENCE 0.9`, `psShadow2Obj(5,12)` with the exe tap offsets `0x14550e0f8`, nDotL, self-occlusion, additive branch), per-emitter defines as in C10.8; view-aligned quads now scaled by the emitter scale (`functions_particle.fxh:377`), material index `w*256+0.5` (`:648`), edge-on fade `saturate(8*orth^2)` (`particle.fx:187-194`). A/B `moderate_c_01 --target 644,45,285 --distance 70`: 94,349 px (`ISLAND_WATERFALL_NO_LIGHTING=1`), 92,126 px (`ISLAND_WATERFALL_OLD_SCALE=1`), debug layer clean. Omissions: cloud shadow identity, single shadow projection (no cascades), no particle normal map, gamma-to-linear of the sample unverified. The falls stay dot-like until the `LineType 1` volume-line ribbons are drawn (C, `vsVolumeLine`);
- night darkening (`DarkenAtNight 1`, `1 − cDayNight.y·0.65·DarkenAtNight`);
- `ColorBoost` and scattering term;
- `Additive` written to `slot[33]`, never read — one fixed alpha blend PSO;
- born table uploaded, not sampled — stagger replaced by scene clock;
- emitter whose `.rdp` path lacks "waterfall" skipped without log (`WaterfallScene.cs:140-143`);
- atlas DDS unresolved → `NF-WATERFALL`, not drawn;
- `T_Occlusion` unused (correct);
- mesh waterfall (`animated/waterfall_01.cfg` + `waterfall_01.rdm`) drawn by no pass.
- **Fixed 2026-11-24, quad streams:** (1) loop clock `LoopSeconds = System.LoopSeconds * TimeScale` (was `/`): `FUN_141cb48f0` multiplies `config->TimeScale` (+0xcc) into the period, so the sheet (3.4) ran ~11.6x and vapor (5) 25x too fast (`Water/WaterfallScene.cs`); (2) track `u = age + 0.5/FrameCount` (`functions_particle.fxh:439-449`); (3) born row read with point-clamp (`:237`); (4) texture sample `GammaToLinear` = `AbsPow(rgb, 2.2)` (`particle.fx:869`, `functions.fxh:109`) — the atlases/filmstrips are BC3/BC7 `_UNORM`. Verified `moderate_c_01 --target 644,45,285 --distance 40`: soft sheets and misty foam instead of chalky clumps, debug layer clean.
- **Volume-line sheets implemented 2026-11-24:** streams whose first material has `LineType 1` (`waterfall_falling_white_new.rdp`, the main sheet of `waterfall_01.cfg`) draw with the shipped compiled `vsVolumeLine` + `psParticle` (`particle.fx:354-475, 788-804`; variant chosen by locals, `PARTICLE_LINE_SEGMENT_COUNT=16` read at run time), one `DrawIndexedInstanced(96, ParticleCount)` per emitter (`Rendering/Dx12Viewer.WaterfallVolumeLines.cs`). Material params z = LineLength/16, w = LineTiling (`constants_particle.fxh:26`). Strip FadeFactor/index order from capture buffers 646/647 (via anno-editor-trunk `pipelines.rs`), printed `RO-WATERFALL`. A/B `moderate_c_01 --target 644,45,285 --distance 70` (`ISLAND_WATERFALL_NO_VOLUMELINE=1`): 144 emitters move to the ribbon path, 9,026 px change, the falls become continuous sheets. Side effect: `WriteShippedFrame` now fills `cMtxViewInv/cMtxProj/cMtxProjInv/cMtxViewProjInv/cCamDirection` for every shipped draw (were zero).

---

### B24. Open items

#### B24.1 Reflection UNKNOWN / NOT FOUND

1. **Exe code that builds the mirrored camera / oblique projection** (ER). RM located the mirror
   (`FUN_141c79ff0`); the `{2,6,10,14}` replacement remains unlocated. Scanned (ER): `strings` for
   `*Reflect*` (only 5 pass names + resource names); `diag(1,-1,1,1)`/`diag(1,-1,1)` (0), `(1,0,-1,0)` (2
   pool); `.pdata`-mapped refs to `0x1462bc718` (59 sites, none camera setup) and `0x1462d7748` (277,
   render-engine global); `BindFrameConstantBuffers` `0x141e68960` (handles only), `BindCameraConstantBuffer`
   `0x141dac1e0` (handle lookup; inline 8-byte literal `cbCamera` on stack); `ExecutePassList` `0x141c42170`;
   `CRenderEngine::BeginFrame` (`0x141c40ce0`, 16 KB vtable dispatches). Camera state for frame constants
   `[[0x1462d7748]+0x348]+0x40`, read in `BindFrameConstantBuffers` (`BindCameraConstantBuffer(lVar4, …)` at
   `0x141e68b9d`) — next to trace. Excluded (RM): base builder `FUN_141c6d430` (writes all 16 slots from
   `0x1462da274`, `M[6]=0`, `M[10]=1`, `M[14]=−near`); `FUN_141c7b950` (mirrored branch builds ViewProj from
   view + `+0x290` projection, rewrites 24-float block at `+0x678` = plane + 5 negated rows, `0x141c7b2650`);
   `FUN_141c704e0` (camera add); `FUN_141c6feb0` (camera scale); `FUN_141c70b20` (camera *file* reader:
   parses strings into `+0x2d0`, writes plane at `+0x6dc`). Remaining lead: packer `FUN_141e4ddd0`, 16
   projection floats from stack `[RSP+0x430..0x478]` filled by an inlined call. Port does not need it
   (`3e-4`). (`OCEAN.md` §12 #9.)
2. **Instruction setting the plane to `(0,1,0,0.02)` and `+0x6d8 |= 1` for pass 8.** `0.02f` (`0A D7 A3 3C`)
   raw scan: 5 hits — `0x140c3e5a4/0x140c3e5ab/0x140c3e5b2` (three `MOV dword ptr [RBP+0x5x], 0x3CA3D70A`,
   `(0.02,0.02,0.02)` triple in an unrelated function) and `0x14550d4e8` (sorted pool, 0 refs) → computed or
   read at run time. Scanned: `fsearch 0.02`, `fsearch 0.04` (2 / 3 aligned sites), disp32 scan, camera
   cluster `0x141c6feb0…0x141c7c000`. (`OCEAN.md` §12 #10.)
3. **`view->vtable[0x248]`** (per-pass camera install): vtable unidentified; `0x1451f18d0` = engine vtable
   (slot 0 = `ExecutePassList`); view = `passEntry[3]`.
4. **Blur mip loop location / second draw value** (ER; value later settled by RD = 1.0). Executor of
   `waterRenderer+0x80` set not found: `0x141d1a170`, `0x141d1a1b0` (compute, technique 11 of main view),
   `0x141d1aa10`, `0x141d1b850`/`0x141d1ba30`/`0x141d1ce40`, `0x141d1cbe0`, `0x141d1cff0` — none reads `+0x80`.
5. **Blur viewport** mip-sized vs full-res (INFERRED); `draws.jsonl` events 16669/16681 lack viewport;
   `rd_dump_draw.py` `RD_EVENT=16669`.
6. **SRV view formats/mip counts** of 774/775 (extractor records resource); `rd_dump_draw.py`
   `RD_EVENT=18847`, needs replay of the 2.4 GB capture.
7. **Copy `776 → 774`** (ER UNKNOWN) — RD: copies seen (2026-11-14 re-measurement); **issuing pass not
   named** (`OCEAN.md` §12 #13).
8. **Which code multiplies `cScreenReflectResFactor` into SSR sizes.** SSR creation (`SSR_MainColor` …
   names from `0x141e4b9e0`, ends in `RegisterTextureGroup(…, 0, 10)`) decompiled; descriptor fields
   `[+0x178]`/`[+0x194]`/`[+0x198]`, literal `1.0` for the 0.5-sized target, not decoded.
9. **Descriptor format enums** `8`, `0x1b`, `2` in `FUN_141ec3b70`.
10. **Rasteriser `CULL_MODE` bound** in reflection draws — needs replay.
11. **`cViewportCropFactor` writer** — viewer uses (1,1), prints skip.
12. RD: no frame for the design note; §5 ms = arithmetic + measurement of a different pass; §7 pixel claims
    were proposals (since measured, B17).

RM scans performed (not to repeat): displacement scan for `MOVUPS/MOVAPS/MOVSS` stores at `cbCamera`
offsets (`0x50 cMtxView`, `0xd0 cMtxProj`, `0x150 cMtxViewProj`, `0x2d0 cMtxViewProjTex`,
`0x350 cMtxViewUnmirrored`, `0x390 cMtxViewProjUnmirrored`) grouped by `.pdata` → packer `0x141e4ddd0` (12
sites, all five) top; `0x141bf9980`, `0x142519dd0`, `0x141e60ef0` = camera copiers (`MemcpyBytes`); offset
scan for disp32 `0x6d8/0x6dc/0x6e0/0x6e4/0x6e8` → camera cluster (`0x141c78f00` ctor, `0x141c79ff0` update,
`0x141c7b950` view-proj, `0x141c70b20` file reader, `0x141c704e0`/`0x141c6feb0`) plus water-renderer
`0x141ec4e80` building a *shadow-like* camera from a copy (look-at offset `0.9`, fov × `1.5`) — **not** the
planar reflection; float scans `0.02`, `0.04`, `2.0`; numeric reconstruction (`numpy`): `V·P` lifting,
`R(h)·V` fit, up-vector test, plane/`ndc.z` test.

#### B24.2 Particles UNKNOWN

1. `MaxSH` consumer: `P+0x44` written, copied in binary arm; no load in `FillParticleStructuredBuffers`
   (`0x141d985a0..0x141d996e2`, 954 instructions grepped for `0x44`), five builders,
   `constants_particle.fxh` / `particle.fx`. Not proof of absence outside particle renderer.
2. `Invincible` consumer: `P+0xe`; not read by `FillParticleStructuredBuffers`, builders, `FUN_141cb6f40`.
   Likely game-side (culling/LOD).
3. Position stream out-of-life columns: builder `0x141edb5c0..0x141edb690`, two nested range tests,
   decompiler arms unresolved. Invisible (alpha 0 → `clip`); pixel-exact port must decide.
4. Which of four per-pass instance lists (`FUN_141d96c80` passes `param_4 = 3, 2, 1, 0`) is `Particles After
   Transparent` vs `Early Particles` vs reflection. `ParticleFlags` bit 4 (`UseSoftParticles`) only for list
   3 and only with `cfg.SoftParticlesEnabled` (VERIFIED); draws bind `cReadOnlyDepthBuffer` → list 3 =
   after-transparent, INFERRED.
5. `IsEmitterBound` branch: frame binds `cbParticleNonEmitterBound` every draw while cfg says 1;
   `ParticleFlags` bit 1 (`functions_particle.fxh:10-14`, fill at `0x141d994xx`), constant not read.
6. `LineType`/`LineLength`/`LineTiling` beyond mode 4/5: waterfall docs `LineType 1`, `LineLength 0.88`,
   `LineTiling 3`, capture draws quads → `LineType 1` alone does not select a line technique.
   `record+0x5c = LineLength·0.0625` VERIFIED; mode selection not.
7. `_01_darker`/`animated` variants: `animated/waterfall_01.rdm` movie path (`MovieFPS`, 9728×256 BC7);
   frame-index rule (`movieAge` from `cTimer.x·speed` + `particleID·0.27`) read from `particle.fx:271-346`,
   not traced through C++.
8. `.rdm` binary header layout (B21.4). Not needed for `.rdp`.
9. `CInlandWaterCluster` not in decompiled set → per-cluster river flow-map split open (`INLAND.md` §5.6).
10. Six `.rdp` named by no `.cfg`: `waterfall_bottom_flow`, `waterfall_falling_white_middle`,
    `waterfall_falling_white_top`, `waterfall/hit_bottom`, `waterfall/hit_bottom_02`,
    `waterfall_middle_spray`. Not scanned in `.prp` (3,405 files), `.ifo` (10,206), `assets.xml`/
    `templates.xml`, code literals — "unused" not claimed.
11. `.cfg` `Sequences` (`SequenceID`, `Looped`, `Speed`) preserved, not interpreted; which
    `TexturePath`/`MovieTexPath` reaches which sub-sprite not established.

#### B24.3 Caustics not verified (CP §7, EF §13.4)

1. No frame diff of the pattern vs the game (CP: never rendered/not called; EF: spliced since, magnitude
   measured B20.8, close-in camera over shelf vs game not verified). CP: "delivered to the pass", not "to the frame".
2. Capture's `cCausticsIntensity` 0.5 = New World colony region (frame 100367); `WaterSettings.cs:82` notes
   "Moderate 1.0 per REGION-WATER.md"; `Moderate_01` ships 1.0 — data question.
3. `cSmallWaveGradientMap` shipped `DXGI_FORMAT` not re-read; viewer binds `R16G16B16A16_FLOAT`, `.xy` as
   gradient (`Water.hlsl:112`).
4. `reflectionOffsetFactor` (`:477`) not looked up (CP) — needed once refraction offset implemented (EF
   §14.6 says offset now ported).
5. Whether the 0.5 bias in `:113` is a sea-level offset or tuning constant — not established from exe.

## C. Inland water and waterfalls

Game: **Anno 1800**. Merged from `INLAND.md` (last verified 2026-11-14, correction 2026-11-23),
`RIVER-FLOW-MAP.md` (2026-11-12), `ENGINE-WATERFALLS.md` (2026-11-13, edits 2026-11-14),
`WATERFALL-EFFECT-DATA.md` (2026-11-12, edits 2026-11-13).

`INLAND.md` superseded: `anno1800/water/WATER-POPULATION-2026-11-11.md` (shipped-feature and viewer-state
parts), `anno1800/water/RIVER-FLOW-MAP.md`, `anno1800/island/WATER-AUDIT.md` (findings, payload,
draw-state parts), `anno1800/water/WATER-ANIMATION-SPEC-2026-11-12.md` §1.6, §2.1, §9, and the rivers
portion of `anno1800/engine/ANNO1800-WATER-WEATHER-PLAN.md`. Related: ocean = `OCEAN.md`; per-region
colour profiles = `DATA.md` §1; waterfall effects = `EFFECTS.md`.

### Mapping: old doc § → new C§

| old doc § | new |
|---|---|
| INLAND header / scope | C1 |
| INLAND §0 corrections I1-I11 | C0 |
| INLAND §1, §1.1, §1.2, §1.3, §1.4 | C1, C1.1, C1.2, C1.3, C1.4 |
| INLAND §2 | C2.1 |
| INLAND §2.1 | C3.1 |
| INLAND §2.2 | C3.2 |
| INLAND §2.3 | C2.2 |
| INLAND §3 | C4 |
| INLAND §4 | C5 |
| INLAND §5, §5.1-§5.7 | C6, C6.1-C6.7 |
| INLAND §6 | C7 |
| INLAND §7 | C8 |
| INLAND §8 | C13 |
| INLAND §9 | C14.1 |
| INLAND "2026-11-23 correction" | C5.3 (+ C0 row I12) |
| RIVER-FLOW-MAP header/sources | C6 |
| RIVER-FLOW-MAP §1 | C6.1 |
| RIVER-FLOW-MAP §2 | C6.2 |
| RIVER-FLOW-MAP §3 | C6.3 |
| RIVER-FLOW-MAP §4 | C6.4 |
| RIVER-FLOW-MAP §5 | C6.5 |
| RIVER-FLOW-MAP §6 | C6.6 |
| RIVER-FLOW-MAP §7 | C6.6 (two findings) |
| RIVER-FLOW-MAP §8 | C6.6 (build table), C2.1 (population check) |
| RIVER-FLOW-MAP §9 | C6.7 |
| RIVER-FLOW-MAP §10 | C14.2 |
| ENGINE-WATERFALLS header, §0 | C10 (evidence classes) |
| ENGINE-WATERFALLS §1 | C10.1 |
| ENGINE-WATERFALLS §2.1-§2.4 | C10.2 |
| ENGINE-WATERFALLS §3.1-§3.2 | C10.3 |
| ENGINE-WATERFALLS §3.3 | C10.4 |
| ENGINE-WATERFALLS §3.4 | C10.5 |
| ENGINE-WATERFALLS §3.5-§3.6 | C10.6 |
| ENGINE-WATERFALLS §3.7 | C10.7 |
| ENGINE-WATERFALLS §4.1-§4.3 | C11.1 |
| ENGINE-WATERFALLS §5.1-§5.4 | C11.2-C11.5 |
| ENGINE-WATERFALLS §6.1-§6.4 | C10.8-C10.11 |
| ENGINE-WATERFALLS §7 | C11.6 |
| ENGINE-WATERFALLS §8 | C12 |
| ENGINE-WATERFALLS §9 | C14.3 |
| ENGINE-WATERFALLS §10 | C10.12 |
| WATERFALL-EFFECT-DATA header | C9 |
| WATERFALL-EFFECT-DATA §1 (+ "Which config") | C9.1 |
| WATERFALL-EFFECT-DATA §2 | C9.2 |
| WATERFALL-EFFECT-DATA §3 | C9.3 |
| WATERFALL-EFFECT-DATA §4 | C9.4 |
| WATERFALL-EFFECT-DATA §5 | C9.5 |
| WATERFALL-EFFECT-DATA §6 | C9.6 |
| WATERFALL-EFFECT-DATA §7 | C9.7 |
| WATERFALL-EFFECT-DATA §8 | C9.8 |
| WATERFALL-EFFECT-DATA §9 | C14.4 |

---

### C0. Correction ledger (inland)

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| I1 | "`WaterInfos` is not sampled by the pass" (`WATER-AUDIT.md` §5) | ocean pass samples it at `positionWS.xz * cWaterInfoCoord`; viewer binds it (t40). 2026-11-14 correction #9 changed the *grid* (session-wide 2 m), not whether it is sampled. `OCEAN.md` §4.1, §8. | CONFIRMED (shader + capture) |
| I2 | "the inland-water grid is 64×64" | island grid is `terrainGrid / 2` per side — 2 world units per cell at every world size, 64×64 only at 128 m; the **session** map is the one at 2 m with every island placed at its cell | CONFIRMED (`ENGINE-WATER` #9; `WATER-AUDIT` §2 payload sizes 32²…384²) |
| I3 | "the blocky shallow edge is the shipped resolution" | viewer's point fetch + invented out-of-grid value; engine bilinearly samples a pre-filled `(1,1,0,0)` map. `OCEAN.md` §8.2-§8.5. | CONFIRMED (shader + exe fill/`blit`) |
| I4 | "rivers are parsed but never drawn" (`DELIVERY-WATER` row 20, 2026-11-10) | rivers and lakes **are** tessellated and drawn (`Water/RiverMesh.cs`, `Dx12Viewer.Frame.cs:625`); coastlines are not | CONFIRMED (source + lake gate) |
| I5 | "the `.rdp` semantics are not recovered" (`WATER-ANIMATION-SPEC` §1.7, 2026-11-12) | recovered 2026-11-13 and implemented; `EFFECTS.md` | CONFIRMED |
| I6 | "the lake rule is the engine's" | **INFERRED** (no capture shows a lake); printed `water.lake.rule`. **Superseded 2026-11-15**: rule CONFIRMED (C5.1). | INFERRED → superseded |
| I7 | "`WaterFlow` is consumed" | island `WaterFlow` grid parsed, not uploaded; river pass consumes the **CPU-built cluster flow map**. C6, C7. | CONFIRMED (source) |
| I8 | "rivers: 521 paths / 8,217 knots / 114 islands" (2026-11-08 `--water-audit`) | 2026-11-11 spline reader: **536 river paths / 8,357 knots / 114 islands**; the 2026-11-11 audit counted 29,150 knots of all kinds, 515 rivers with `WaterColor`. Difference = reader's path/node split, not new data — quote the spline reader. | CONFIRMED (two readers) |
| I9 | "the ribbon is two vertices per knot, so it is a chord" | true of the **engine's upload** and the capture; viewer now flattens the shipped cubic with the engine's tessellator rule (`0x141fb71d0`, 0.001 / 0.1), two vertices per *ribbon point*. C2.2. | CONFIRMED (instructions) + INFERRED (leaf endpoints, interpolated width) |
| I10 | "opacity: `:1030-1036 saturate((y - scene.y) * 8 * turbidity)`, scaled by the fade" | **river** block is `:1036` `saturate(length(positionWS − scenePositionWS) * 6 * cInlandWaterTurbidity)` used as a **colour lerp** toward the raw scene sample (`:1038`); blend alpha `:1043 output.Color.a = input.Alpha` under `sbInlandWater` (ZEnable/ZWriteEnable TRUE, `:1319-1336`). Vertical `×8` form is `psLake`'s (`:583-589`). Viewer had used the lake form as river blend weight → ~10-20 % colour wash over rock (dry-channel defect). | CONFIRMED (shipped `.fx` + state block); fixed in `Shaders/Water.hlsl RiverPS` |
| I11 | "`<Turbidity>` is a float field" | stored as **IEEE-754 bits** in an `Int32` attribute (`Anno1800Island.GameData.xml:142`): `1056964608` = 0x3F000000 = 0.5, `1069547520` = 0x3FC00000 = 1.5. Captured `cInlandWaterTurbidity` 0.5 on `colony01_c_01` matches its rivers' 0.5. Decimal parse read 1.07e9 and saturated opacity. | CONFIRMED (document bytes + capture) |
| I12 (2026-11-23) | colourless lakes / rivers without `Turbidity` = absent data | serializer defaults: `WaterColor` `0xff0a5596`, `RenderFlags` 3, river `Turbidity` 1.0 (C5.3) | per `anno-editor-trunk/docs/anno1800/WATER.md` |

---

### C1. What ships

Inland water cannot be spline-only: **187 islands have non-zero `WaterInfos` and no `River` spline**;
**295 of 301 have no `Lake` spline**. The 4-byte water-info grid is the only water source on the whole
population. Splines are authoring data and the only carrier of `WaterColor`.

`SequenceCore --water-splines "<game>" <csv>` (added 2026-11-11, `src/IslandEditor.Sequence/IslandWaterSplines.cs`):

| file | rows |
|---|---|
| `data\water-splines-1800.csv` | **3,125 splines** (every `BezierPath`, with water child tag) |
| `data\water-splines-1800.csv.knots.csv` | **29,150 knots** (`p`, `i`, `o`, `w` as stored) |
| `data\water-splines-1800.csv.waterfalls.csv` | **4,765 waterfall placements** (asset, template, container, stored position) |

| kind | count | knots | with `WaterColor` | islands |
|---|---|---|---|---|
| **River** | **536** | **8,357** | 515 | **114** |
| Lake | 6 | 59 | 0 | 6 |
| CoastLine | 369 | 2,968 | 0 | 159 |
| **Waterfall** (placements) | **4,765** | — | — | **100** |
| no water child (roads / paths) | 2,214 | 17,766 | 0 | 152 |

"No water child" rows = Bezier paths declaring no `River`/`Lake`/`CoastLine`; kept with own tag, **not**
water. 0 malformed knots on 301 islands.

#### C1.1 Water features per region

| region | islands | rivers | lakes | coastlines | knots (all kinds) | waterfalls |
|---|---|---|---|---|---|---|
| `data` | 137 | 305 | 5 | 241 | 18,007 | 3,180 |
| `dlc12` | 18 | 100 | 0 | 48 | 4,301 | 670 |
| `scenario03` | 37 | 29 | 1 | 10 | 1,260 | 311 |
| `dlc01` | 18 | 24 | 0 | 4 | 929 | 280 |
| `dlc06` | 27 | 56 | 0 | 37 | 2,145 | 242 |
| `eoy21` | 12 | 11 | 0 | 6 | 1,135 | 64 |
| `scenario04` | 5 | 2 | 0 | 5 | 861 | 18 |
| `dlc03` | 33 | 6 | 0 | 11 | 310 | **0** |
| `scenario02` | 14 | 3 | 0 | 7 | 202 | **0** |
| **total** | **301** | **536** | **6** | **369** | **29,150** | **4,765** |

#### C1.2 River islands per region

**114 of 301** carry ≥1 `River`; all nine regions have rivers (`data\river-islands-1800.csv`: stem,
region, rivers, knots, distinct colours, bundle path):

| region | river islands | rivers |
|---|---:|---:|
| `data` | 67 | 67 |
| `dlc06` | 16 | 16 |
| `dlc12` | 13 | 13 |
| `scenario03` | 8 | 8 |
| `dlc03` | 4 | 4 |
| `dlc01` | 2 | 2 |
| `scenario02` | 2 | 2 |
| `eoy21` | 1 | 1 |
| `scenario04` | 1 | 1 |
| **total** | **114** | **114** |

`data\river-gate.ps1`: one frame per listed island (`320x180`, `--scene-time 100`, `--no-props`);
records exit code, PNG bytes, `water    splines:` counts, `water    grids:` sizes, whether `RO-WATER`
was reported, omission total. Evidence the island loads and draws with its water payload; **not** a GPU
capture (no capture tool attaches on this install), so not proof the water looks like the game.

#### C1.3 Island payload (`rd3d.data` + `gamedata.data`, 301/301)

| grid | islands | payload | sizes |
|---|---|---|---|
| `WaterInfos` (`rd3d`) | 301/301, non-zero on 301 | 4 B/cell | 32²×28, 64²×105, 96²×41, 128²×13, 160²×82, 192²×29, 384²×3 |
| `WaterFlow` (`rd3d`) | 301/301 | 4 B/cell | same as `WaterInfos` |
| `World Water` (`gamedata`) | 301/301 present, non-zero on 299 | 1 bit/cell | 64²×28, 128²×105, 192²×41, 256²×13, 320²×82, 384²×29, 768²×3 |
| `RiverGrid` (`gamedata`) | 301/301 present, non-zero on 68 | 1 bit/cell | same as `World Water` |

`width == height == terrainGrid / 2` always → **2 world units per cell** (32² on 64 WS, 384² on 768 WS).
Per-island table: `data\water-islands-1800.csv` (`--water-audit`). Largest: `colony01_c_01` 384×384 =
589,824 B, 203,947 non-zero (coastal band + zero filler; `OCEAN.md` §8.2). `RiverGrid` non-zero on only
68 islands — second reason a spline-only renderer is wrong.

#### C1.4 Per-island inputs that vary

| input | shipped location | cardinality | viewer |
|---|---|---|---|
| water depth / coast waves / beach / static foam | `.a7m` → `rd3d.data` `<WaterInfos>` (1 cell per 2 WU) | 301/301 grids (192×192 on 384-WS island) | bound as `cWaterInfoMap` (t40), `water_ocean.fx:454-455`, `:517`, `:680` |
| flow direction / coast distance | `<WaterFlow>` | 301/301 | parsed, **not uploaded**; river pass uses cluster flow map (C6) |
| inland water colour | `gamedata.data`, `River`/`Lake` → `<WaterColor>` | **112 islands, 20 distinct values** (`-16573390` = RGB 3,28,50 on 51 islands; `-15557966` = RGB 18,154,178 on 14) | ribbon vertex colour = bytes/255, no decode (matches captured `cInlandWaterColor` 18,154,178) |
| world water mask | `GameSessionManager/WorldManager/Water`, 1 bit/cell | 301/301 | read for audit; **unused by render** (sea quad uses scene depth as coverage) |
| coastline | `CoastLine` spline | 369 | no `WaterColor`; CoastLine template has no water mesh → not drawn |

Frame (960×540, `--scene-time 1`, same camera; four corner tiles = open ocean):

| island | document | corner ocean RGB |
|---|---|---|
| `moderate_3rdparty06_01` (Old World) | `Moderate_01` | 9,35,51 |
| `colony02_l_01` (Enbesa) | `Colony_02` | 8,33,42 |
| `scenario03_l_04` (New World) | `south_america_caribic_01` | 13,41,63 |
| `colony03_a01_02` (Arctic) | `DLC03_01` | 1,39,66 |

Colours differ in document order. Remaining gap is not colour: engine-generated shading (large-wave FFT
normals/displacement, sun/moon spot, planar reflection, caustics) — `RO-WATER` or in port (`OCEAN.md`
§10, `EFFECTS.md` §10).

---

### C2. Spline geometry: the ribbon rule

#### C2.1 Capture rule (engine upload)

From a GPU capture of `colony01_c_01` (24 rivers, 376 vertices, position error ≤ 0.39 mm;
`anno-editor-trunk/work/AUDIT-INLAND-WATER.md` §2); implemented `src/IslandEditor.Viewer/Water/RiverMesh.cs:36-166`:

* **two vertices per knot**, at `p ± (w/2)·perp`, `y = p.y`;
* `perp` = **left-hand perpendicular of the normalised bisector of the unit XZ directions** of the two
  adjacent segments — not a mitre, not the analytic normal;
* one segment at each end (first/last knot not extended);
* width `w` = knot's own `w` (`<BezierCurve><Path>` knots store `p`, `i`, `o`, `w`, `u0`);
* surface height = knot `y` — ribbon follows the authored spline, not terrain.

`tests/IslandEditor.Tests/RiverMeshTests.cs` pins the arithmetic. Engine *builder* address not traced
(`functions_water.fxh:24-33` proves vertex flags `IVF_IS_RIGHT_SHORE`, `IVF_IS_START`, `IVF_IS_END`,
`IWF_BLEND_AT_START/END` — engine builds ribbons from knots, but not which function).

Population check `EveryShippedIslandsRiversFitInsideTheirFlowMapBounds`: all 301 `.a7m` — **111 have
river strips**, 16,276 ribbon vertices, 2,060,735 texels allocated; every vertex inside its flow map's
bounds. Other 190 islands carry no `River` (ocean/session-only and lake-less variants).

#### C2.2 Ribbon follows the shipped spline (2026-11-14; supersedes the chord for the viewer)

The engine buffer is a chord strip (376 vertices for 24 rivers = `2 × 188` knots, matched to 0.39 mm).
A chord cuts through rock on a concave drop and stands in front of the cliff on a convex/steep run
(straight sliver in the air; surface floats/submerges).

Viewer builds the ribbon on the **flattened cubic** (`o` of a knot, `i` of next: `p0, p0 + o, p1 + i, p1`)
with the engine's segmentation rule:

| element | value | evidence |
|---|---|---|
| flatness test | `ABS(1 − dot(chord, C1 − P0)) < thr` and same for `C2 − P0` — **angle** test, 0.001 = 2.56° | `0x141fb71d0` (recursive subdivision, called by `0x141fb6420`), loads object `+0x28` |
| `SegmentThreshold` | `0x3a83126f` = **0.001** at `[0x14550d460]` | `docs/anno1800/BEZIERPATH.md` §4, `Reset` `0x141fb5b10` |
| minimum size | split only while `|P0−C1|`, `|C1−C2|`, `|C2−P3|` all `> SegmentMinimum` | `0x141fb71d0`, three `VSQRTSS` + three `if (min < arm)`, loads `+0x24` |
| `SegmentMinimum` | `0x3dcccccd` = **0.1 WS** at `[0x14550d580]` | same |
| split | de Casteljau at `t = 0.5`, both halves recursed in order | `0x141fb71d0`: every midpoint `(a + b) * 0.5` |
| handles | read from document, **not** recomputed | shipped `i`/`o` reproduce tangent rule `0x141fb5e80` on 6,141 of 6,142 curve ends over 301 islands (BEZIERPATH §6b); 1,813 curves store non-default `TangentScale` (0.3 on 1,632) already carried by stored handles |

No shipped curve overrides the thresholds (`SegmentMinimum`/`SegmentThreshold` as element names in 0 of
3,125 curves) → every river flattened with 0.001 / 0.1. Every **river** knot carries `w` (tag River-only,
8,357 samples = river knot count), so the width filter never drops a knot inside a river; each cubic
spans two adjacent knots.

**INFERRED, printed every run** (`RO-WATER water.river.spline.points`):

* ribbon takes each flat leaf's **endpoint**; engine's approximation list carries `P0, C1, C2, P3`
  (`0x141fb71d0` appends them), which as a ribbon would zig-zag;
* width inside a knot interval = two knots' widths interpolated along curve parameter (no shipped rule);
* subdivision **finer than the engine's vertex buffer** → viewer rendering rule
  (`RO-WATER water.river.spline.diagnostic` names the A/B switch).

Unchanged: two vertices per point at `p ± (w/2)·perp`, bisector perp, one segment at the ends, per-river
`WaterColor / 255`, `Turbidity`, `RenderFlags` fade on first/last point only. **Lakes unchanged** (no
per-knot width).

Measured on `colony01_l_06_river_01` (5 rivers, 108 width-bearing knots, 136 knots all splines):
216 vertices / 206 triangles → **888 vertices / 878 triangles**, 439 flattened sub-segments. Max distance
polyline → shipped cubic: **0.478 WS** (chord) → **0.078 WS**. Per river, |river y − ground y|:

| river | knots | points (chord → spline) | max abs gap (chord → spline) | vertices above ground (chord → spline) |
|---|---:|---|---|---|
| 0 | 13 | 13 → 42 | 0.968 → 1.025 | 5 / 26 → 12 / 84 |
| 1 | 48 | 48 → 221 | 2.117 → 2.117 | 2 / 96 → 6 / 442 |
| 2 | 3 | 3 → 3 | 5.031 → 5.031 | 0 / 6 → 0 / 6 |
| 3 | 29 | 29 → 111 | 2.634 → 2.634 | 1 / 58 → 9 / 222 |
| 4 | 15 | 15 → 67 | 2.311 → 2.775 | 3 / 30 → 12 / 134 |
| **total** | 108 | 444 | — | **11 / 216 → 39 / 888** |

4.1× more vertices; fraction falls 5.1 % → 4.4 %; max-abs-gap can only grow with more samples (rivers 1-3
unchanged: worst point is a knot). River 2 (three knots on a plateau 5 WS above ground) = shipped-data
mismatch. Ground = **coarse height field the shader samples** (2 texels/WS, `water_cluster_flow.fx:150-153`).

Frame evidence (960x540, `--scene-time 1 --warmup 8`, same binary both arms):

| view | diff |
|---|---|
| `--target 170,0,380 --distance 28 --pitch 5 --yaw 25` | **2 px** (open sea 110 m south of last knot; ribbons span x 86..197, z 133..269) |
| `--target 140,6,200 --distance 120 --pitch 55` | **683 px of 518,400 (0.13 %)**, 679 are 1-px edge pixels; banks moved only |
| `--target 158,5,222 --distance 45 --pitch 10 --yaw 250 --no-props` | 1,312 px; chord tongue over rock and pale notch band disappear |
| `--no-water`, first two views | **0 px** |

Whole-population gate (`docs/anno1800/water/data/river-islands-1800.csv`, 320x180 per island per arm,
`--no-props --scene-time 100`; `river-spline-gate.ps1`, report `<gate>\river-spline-gate.csv`):
**114/114 render both arms, 0 failures**; 107 geometry change, 7 identical (single straight 2-3 knot
rivers, or only colourless/lake splines — zero-handle fallback cases). **16,276 → 60,782 ribbon
vertices** (chord arm reproduces 16,276 exactly); **1,567 differing pixels over 114 × 57,600** = 0.024 %,
worst island 159 px (0.28 %). World sizes in river population: 128, 192, 256, 320, 384, 768 WS (no 64 WS
island carries a river strip).

`ISLAND_RIVER_CHORD=1` (diagnostic, printed `RO-WATER water.river.spline.diagnostic`) restores the chord
strip in the same binary.

Not changed: `RiverFlowMap` still rasterises the captured two-per-knot strip (five captured texels of
frame 100367 byte-exact), but its rectangle now also contains the flattened points — otherwise 4 ribbon
vertices on 2 of 301 islands fall outside the map. `WaterPass.LoadRivers` still prints "...a chord
between two knots is drawn straight, not subdivided" — now false; that line is the water pass owner's.

---

### C3. Colour, turbidity, fade and opacity

#### C3.1 Colour a shader sees

`water_inland_water.fx:904` (`baseWaterColor = cInlandWaterColor`), `:907` (`* max(cDayNight.x, 0.025)`).
Value = object `<WaterColor>`, **signed ARGB int**, bytes/255, **no sRGB decode**. Two spellings ship:
decimal (`-16573390`) and **unprefixed hex** (`321C03FF`); decimal-only parser dropped hex — the
`scenario03_3rdparty04_01` / `colony01_3rdparty04_01` lakes. Both parse (`IslandWater.ParseWaterColor`).

Captured `cInlandWaterColor` = `0.0705882 0.6039216 0.6980392` = **18/255, 154/255, 178/255 exactly** =
`-15557966`. Cross-check (`docs/anno1800/water/ANNO1800-WATER-CAPTURES.md` §E4.1):

| capture bytes | signed int | islands carrying it as river colour |
|---|---|---|
| 18, 154, 178 | −15557966 | 14 alone, 11 more alongside another |
| 235, 142, 28 | −1339876 | 6 alone, 4 more alongside another |
| 3, 28, 50 | −16573390 | 51 alone, 19 more alongside another |

`cbInlandWater` colour = document colour unmodified, **unlike** `cbWater` ocean colours (linearised
`^2.2`, `DATA.md` §5). Landing on byte fractions is an **observation, not a decode**; the two must not be
"unified".

`Turbidity` (`cInlandWaterTurbidity`) and `RenderFlags` are per object: 0.5 (A), 1.5 (B), 1.0 (C)
measured; 263 shipped rivers lack `<Turbidity>`, printed `NF-WATER-RIVER`.

Stored as **IEEE-754 bit pattern** in `Int32`
(`AreaObjectManager/EditorObject/objects/None/River/Turbidity Type="Int32"`): `1056964608` = 0x3F000000
= **0.5**, `1069547520` = 0x3FC00000 = **1.5**; `colony01_c_01` rivers store `1056964608`, captured
draws bind 0.5. Viewer decodes bits (`IslandWater.FloatBits`, I11); decimal parse read 1.07e9 and
saturated opacity on those 258 rivers.

Rivers with **no** `<Turbidity>` (263 of 521, e.g. every river of the 3,28,50 family — `moderate_c_01`'s
22, `campaign_moderate_player01_01`'s 5): storage default 0 unusable (`:1038` collapses to raw scene =
bed with no water). Engine draws that family with `cInlandWaterTurbidity = 1.0` (`anno1800_frame21198`,
`anno1800_frame41884`, sets C-1..C-4); viewer uses 1.0, printed `NF-WATER-RIVER water.river.turbidity`
with capture reference — labelled a substitution (2026-11-14). **Newer (2026-11-23):** 1.0 is
`CPropertyRiver`'s serializer default (C5.3), i.e. the document's value, not a substitution.

#### C3.2 Start/end fade and opacity

* start/end fade: `water_inland_water.fx:630-638` `IWF_BLEND_AT_START/END`, per vertex, from
  `<RenderFlags>` (absent = 3, captured mapping).
* shore transparency: `:1036` `opacity = saturate(length(positionWS − scenePositionWS) * 6 * cInlandWaterTurbidity)`,
  `:1038` `waterColor = lerp(refractionColorSample, waterColor, opacity)` — **colour lerp toward raw
  scene sample**; blend alpha `:1043 output.Color.a = input.Alpha` (= start/end fade). `sbInlandWater`
  (`:1319-1336`) = `STANDARD_ALPHA_BLEND_STATES`, `ZEnable`/`ZWriteEnable` TRUE → interior river fragment
  is **opaque, depth-tested**; lake path same with fixed alpha (`:583-589`). Vertical `(y − scene.y) * 8`
  at `:583` is `psLake`'s, not the river's.
* slow water: `:47-57` `RiverSlowWaterFactor`, damps normal, flattens absorption darkening.

**Corrected 2026-11-14 (I10):** lake vertical-delta form used as river blend weight → river colour
×~0.1-0.2, rock at ~0.8-0.9 (dry channel). Surface not buried: on `campaign_moderate_player01_01` ribbon
centre line **0.419 WS above height-page bed on average** (305/334 centre points above ground, 311/334
above the bed of their own width; `Water/RiverMesh.cs SurfaceReport`), matching converter river carve
(`riverbanks.pyc:29-31` `RIVER_DEPTH=0.25`, `RIVER_DEPTH_PER_WIDTH=0.06`, `RIVER_DEPTH_MAX=0.6`). Old
coarse-field report (2 texels/WS) cannot resolve a 2 m channel; not a burial test.

---

### C4. `cbInlandWater` at run time (captures)

Bound in 7 of 9 captured frames (not `anno1800_frame12456`, not `m01_frame18345`; no inland body in view
does not prove none). Colour/turbidity: **three** combinations; cluster-flow rectangle: **six**; flags
**0, 1, 2, 3**; height offset 0 except three draws in one capture.

| set | `cInlandWaterColor` | bytes | `Turbidity` | `HeightOffset` | `cClusterFlowOriginWS` | `cClusterFlowTextureSize` (w, h, 1/w, 1/h) | flags | captures |
|---|---|---|---|---|---|---|---|---|
| **A** | `0.0705882 0.6039216 0.6980392` | 18, 154, 178 | 0.5 | 0.0 | 1715, 1865 | `251 477 0.0039841 0.0020964` | 0, 1, 2, 3 | 100367, 125265, 136537, 155420 |
| **A′** | same as A | 18, 154, 178 | 0.5 | **−12.2299995** | 1715, 1865 | `251 477 …` | 0 | 136537 (3 draws: 19561, 19563, 19565) |
| **B** | `0.9215686 0.5568628 0.1098039` | 235, 142, 28 | **1.5** | 0.0 | 1287, 1709 | `164 148 0.0060976 0.0067568` | 0, 2, 3 | day14099, 155420 |
| **C-1** | `0.0117647 0.1098039 0.1960784` | 3, 28, 50 | **1.0** | 0.0 | 1198, 819 | `192 64 0.0052083 0.015625` | 3 | 21198 |
| **C-2** | same as C | 3, 28, 50 | 1.0 | 0.0 | 1547, 1021 | `33 32 0.030303 0.03125` | 3 | 21198 |
| **C-3** | same as C | 3, 28, 50 | 1.0 | 0.0 | 794, 1592 | `69 73 0.0144928 0.0136986` | 2 | 41884 |
| **C-4** | same as C | 3, 28, 50 | 1.0 | 0.0 | 636, 1515 | `85 27 0.0117647 0.037037` | 2 | 41884 |

* `cClusterFlowTextureSize.zw` = exactly `1/w, 1/h` in 6/6 sets — one texel per WU; `uv = (worldXZ −
  origin) / size`. `cClusterFlowRecSizeWS` repeats `.zw`.
* **Colour is per water body, not per island**: `anno1800_frame155420` binds A and B in one frame.
* Same body with different `cInlandWaterFlags` in one frame (A: 0, 1, 3 in 100367 and 125265; 0, 2, 3 in
  136537 and 155420) → flags are per-draw state.
* Rectangle stable per body: A `1715,1865 251×477` in all four frames; B `1287,1709 164×148` in both. C's
  four rectangles from two frames share none — different islands or view-dependent: **UNKNOWN**.
* `cInlandWaterHeightOffset` not always 0: three draws of A in `anno1800_frame136537` carry −12.23, twelve
  others 0.0.

```
cbInlandWater { float3 cInlandWaterColor; float cInlandWaterTurbidity; float cInlandWaterHeightOffset;
                uint cInlandWaterFlags; float2 cClusterFlowOriginWS; float2 cClusterFlowRecSizeWS;
                float2 cClusterFlowTextureSize }
```

---

### C5. Lakes and coastlines

#### C5.1 Lakes

Lake knots carry **no per-knot width** → river strip cannot build them.

* **Older (INFERRED, I6, INLAND §7/§9):** centroid fan; printed `RO-WATER water.lake.rule`; "needs a
  capture that shows a lake".
* **Newer (CONFIRMED, 2026-11-15):** generator `FUN_141e3f440` (`inland_mesh::lake_mesh`) produces the
  **stored `Lake` path as a polygon — one vertex per stored point at its own `y`, ear-clipped in XZ into
  n−2 triangles**; reproduces shipped path **byte-exact** (identical index sequences, all vertex bytes)
  on **14 lakes, 9 islands, 2 frames** (Claude session, 2026-11-15;
  `docs/anno117/tools/CAPTURE-12088-WATER-PASSES-2026-11-15.md` §"Cross-session additions"). Viewer builds
  exactly that (`RiverMesh`, lake branch); centroid fan and `RO-WATER water.lake.rule` retired (now a
  fact line). Viewer's ear-clipping **triangulation order** not byte-compared with engine's; filled
  polygon is the same.
* Only `psRiver` reads the cluster flow map → lakes contribute no flow texels.

Two of six lakes were invisible until the unprefixed-hex parse (C3.1); those two islands draw their lake
(4 rivers + 1 lake each). Lake-island gate: 6/6 exit 0 (`%TEMP%\opencode\lake-gate\lake-gate.csv`).

#### C5.2 Coastlines

369 `CoastLine` splines, 159 islands, 2,968 knots, **no `WaterColor`**. CoastLine template has no water
mesh; no capture shows one; gameplay shoreline paths → **omitted** (printed, not drawn). Only water
spline family with no pass.

#### C5.3 2026-11-23 correction — colourless lakes are the serializer default and draw

`CPropertyLake` (`FUN_14105e000`) and `CPropertyRiver` (`FUN_140da6080`) write `WaterColor` default
**`0xff0a5596`** (RGB 10, 85, 150), `RenderFlags` default 3, river `Turbidity` default 1.0 before
serialising (`anno-editor-trunk/docs/anno1800/WATER.md` §"serializers", `LakeType` string at
`0x145143cb0`). An omitted `<WaterColor>` *is* `0xff0a5596`, not a viewer substitution.

**Confirmed in the exe 2026-11-24 (Ghidra, `ghproj_anim`, `FUN_140da6080` = CPropertyRiver serializer):** `FUN_1400997c0(stream, "WaterColor" 0x145128740, +0x18, 0xff0a5596)`; `FUN_1400997c0(stream, "RenderFlags" 0x145127b10, +0x1c, 3)`; `Turbidity` (string 0x145128750) at `+0x20`: the writer compares `|Turbidity|` against `1.0` (`0x3f800000`, float-epsilon test) and **omits the field when it equals 1.0** - an absent `<Turbidity>` is 1.0; `FUN_140099720(stream, "RenderOrder" 0x1451286e0, +0x24, 0)` - an absent `<RenderOrder>` is **0**. The viewer's `NF-WATER-RIVER water.river.turbidity` and `water.river.flowmap.order` lines are now information lines citing this.

* **Superseded:** C5.1 "the other four lake islands ship no `WaterColor`; engine fallback not recovered,
  stay `NF-WATER-RIVER`".
* 4 of 6 lakes declare no `<WaterColor>` (`moderate_l_14`, `moderate_s_05`, `moderate_s_11`, and the two
  hex-form ones now parse) — text as in source; population **6 declared / 6 built** (was 2).
* `RiverMesh.DefaultWaterColorArgb` carries the constant; `RiverMesh.Build(..., GameId)` applies it for
  1800 only (117 has no `WaterColor` field); `RiverFlowMap.Build` uses the same rule (now takes the game
  too); run prints `DEF-WATER-COLOUR` with count. Verified frames: `moderate_s_05` (1 declared, 1 built),
  `moderate_s_11`.
* Stale lines flagged by the correction: INLAND §"Lake rule ... INFERRED" and "Lake rule ... remain the
  three open items" predate the 2026-11-15 confirmation.

---

### C6. Cluster flow map (`cInlandWaterClusterFlowTex`)

Map `psRiver` reads for flow direction, height over ground, flow speed. Shipped builder:
`data/shaders/fx/water_cluster_flow.fx`. Viewer: `src/IslandEditor.Viewer/Water/RiverFlowMap.cs`; tests
`tests/IslandEditor.Tests/RiverFlowMapTests.cs`. Wiring into the pass is a separate change
(`Shaders/Water.hlsl`, `Passes/WaterPass.cs`).

Sources: `reference/shaders/1800/data/shaders/fx/water_cluster_flow.fx`;
`reference/shaders/1800/data/shaders/include/defines.fxh`;
`reference/shaders/1800/data/shaders/fx/water_inland_water.fx`;
`docs/anno1800/water/ANNO1800-WATER-CAPTURES.md` §X3 (frame 100367, event 9547);
`work/AUDIT-INLAND-WATER.md` §3–§4 (`anno-editor-trunk`: tangent rule, cluster rule,
`MAX_RIVER_FLOW_SPEED` from exe, dumped map); `src/island/river_flow.rs` (`anno-editor-trunk`, independent
port; five pinned texels reproduced to the byte).

#### C6.1 The texture

| fact | value | source |
|---|---|---|
| size on colony01_c_01, frame 100367 | **251 × 477** texels | capture (`cClusterFlowTextureSize`) |
| world rectangle | anchored **(1715, 1865)** session = (115, 265) island | capture (`cClusterFlowOriginWS`) |
| texels per WU | **1** (`cClusterFlowRecSizeWS` = 1/251, 1/477) | capture |
| format | `R8G8B8A8` | `water_cluster_flow.fx:345` |
| cleared to | 0 | `technique ClusterFlow` has no read of previous content |
| read by | `psRiver` only | `GetFlowDirections` has one call site, `water_inland_water.fx:663` |

#### C6.2 Layout the consumer assumes

`uv = (positionWS.xz - cClusterFlowOriginWS) * cClusterFlowRecSizeWS - halfTexel`, then 2×2 texels at
`floor(uv * textureSize)` with `frac` weights (`water_inland_water.fx:77-111`):

* texel `(x, z)` covers `[origin + (x, z), origin + (x + 1, z + 1))`;
* centre `origin + (x + 0.5, z + 0.5)`;
* row `z` = world Z increasing (`vsClusterFlow` flips Y at `:136`; no further flip).

Channels (`water_cluster_flow.fx:45-61`, `:176`): `R,G = flowDir * 0.5 + 0.5`,
`B = LinearStep(0, MAX_WATER_HEIGHT, h)`, `A = flowSpeed / MAX_RIVER_FLOW_SPEED` (`:174`). `psRiver` reads
`.xy` direction, `.a` speed (`:663-697`); nothing in `water_inland_water.fx` reads `.b` (scan:
`flowSample.[zw]`, `.Sample00.z`, `GetFlowDirection(`, the only `GetFlowDirections` call).

#### C6.3 Pipeline

Per **vertex** (`vsClusterFlow`, `:127-144`) — same strips `RiverMesh.Build` draws (C2.1 rule):

| line | rule |
|---|---|
| `:140` | `FlowDir = Tangent.xz` — tangent = normalised bisector of unit **3D** segment directions, stored round-to-nearest 8 bit (audit §4: 376 of 376 exact with rounding, 46 with truncation) |
| `:141` | `FlowSpeed = min(point.u0, MAX_RIVER_FLOW_SPEED)` (componentwise) |
| `:142` | `ShoreIndex = (Flags & IVF_IS_RIGHT_SHORE) ? 1 : 0` |
| `:143` | `IsStartEnd = (Flags & (IVF_IS_START \| IVF_IS_END)) ? 1 : 0` |
| `:131-136` | position → texel space; `Origin = floor(min)` so offset exact |

Per **texel** (`psClusterFlow`, `:148-180`), at `(x + 0.5, z + 0.5)`:

| line | rule |
|---|---|
| `:150-153` | `h = PositionWS.y - terrainHeight(PositionWS - (0.125, 0, 0.125))` |
| `:84-93`, `:161` | `speed = dot(u0, shoreMask)`, `mask.x = saturate(2s-1)`, `mask.y = 1-2\|s-0.5\|`, `mask.z = saturate(1-2s)` |
| `:163-171` | `h <= 0`: direction and speed 0; else `normalize(FlowDir.xz)` |
| `:174`, `:56-60`, `:176` | `speed /= 8`, direction `*0.5+0.5`, height `saturate(h/8)` |
| `:179` | second target carries `1 - IsStartEnd` |

Blend (`STANDARD_SEPARATE_ALPHA_BLEND_STATES`, `defines.fxh:299-304`): colour `src·f + dst·(1-f)`,
`f = SRC1_ALPHA = 1 - IsStartEnd`; alpha `SrcBlendAlpha = INV_DST_ALPHA`, `DstBlendAlpha = ONE` →
`a = srcA + dstA·(1 - srcA)`. UNORM8 target → round to nearest.

Then **one** `csDilateFlow` (`:290-327`): alpha-0 texel takes unweighted mean of 3×3 neighbours with
alpha ≠ 0 (stays 0 if none); alpha > 0 untouched. Out-of-range neighbour reads 0 (`TEXELFETCH2D` =
`Texture.Load`, `defines.fxh:160`).

#### C6.4 Constants

| constant | value | source |
|---|---|---|
| `MAX_RIVER_FLOW_SPEED` | 8.0 | exe: `FUN_141e76f30` passes the float at **`0x145207e0c`** when compiling this effect (audit §4); used `:141`, `:174` |
| `MAX_WATER_HEIGHT` | 8.0 | `water_cluster_flow.fx:10` |
| terrain sample offset | (0.125, 0, 0.125) | `:150` |
| texels per WU | 1 | capture |
| clear value | 0 | `technique ClusterFlow` (`:343-356`) |
| dilate kernel | 3×3, one pass | `:290-327` |

Nothing else typed in: widths, flow triples, render order, knot positions, terrain heights come from
island data and its `CoarseHeightMap`.

#### C6.5 Cluster bounds rule

Rivers whose squares of side `w` around each path point overlap form one cluster, spanning
`floor(min) .. ceil(max)` (audit §4: on `colony01_c_01` the 41 touching rivers give exactly 251 × 477 at
(115, 265) island / (1715, 1865) session). Square is axis-aligned around the point, not the ribbon's
perpendicular extent → captured bounds 3–8 m wider than vertex extent.

Viewer builds **one** map over the union of all rivers' bounds (one island; consumer needs only `uv`).
`colony01_c_01` union: 605 × 477 at (115, 265) — height and origin captured, width wider (rivers outside
the captured cluster); engine builds one map per connected cluster (**INFERRED**, printed). Coverage
18,561 texels. Draw order `RenderOrder` ascending, ties by spline index; no `RenderOrder` → draws first,
reported `NOT FOUND`.

#### C6.6 Measured / read-from-code / unproven

**Measured:** layout and 1-texel-per-unit scale; origin and height of `colony01_c_01`'s cluster; tangent
rule and 8-bit round-to-nearest (376/376); cluster bounds rule (251 × 477 exact); `MAX_RIVER_FLOW_SPEED`
8.0 (exe); no `csExpandFlow` in shipped map (direction channels match raw raster on 73 % of water texels,
expanded on 7 %, audit §4). Whole build vs frame 100367 — `colony01_c_01` (640 × 480 island, placed at
(1600, 1600) in session), ground = island `CoarseHeightMap`:

| | captured | this build |
|---|---|---|
| origin | (115, 265) island | **(115, 265)** |
| height | 477 | **477** |
| width | 251 (the cluster) | 605 (island union) |
| texel (44, 72) | `1, 111, 0, 76` | `1, 111, 0, 76` |
| texel (88, 90) | `0, 123, 26, 88` | `0, 123, 26, 88` |
| texel (229, 230) | `38, 37, 20, 94` | `38, 37, 20, 94` |
| texel (219, 264) | `10, 176, 16, 159` | `10, 176, 16, 159` |
| texel (175, 334) | `127, 0, 37, 123` | `127, 0, 37, 123` |
| texels without proven ground height | — | 0 |

Test: `Colony01C01FlowMapMatchesTheCapturedTexels`. Captured values from the trunk port's dump measurement
(`river_flow::tests::colony01_c_01_flow_matches_the_games_map`) — independent implementation.

**Read from shipped code, not byte-cross-checked:**

* 1/256 subpixel snap before coverage (D3D fixed-point rasteriser, 8 fractional bits — device rule;
  capture match consistent, does not isolate it).
* fill rule: pixel centre exactly on a shared edge drawn by both triangles; no test pixel hits one
  (untested, not wrong).
* membership: rivers with own `WaterColor` and ≥2 knots with width (= strips `RiverMesh.Build` draws);
  exe membership (colour-independent) not captured → **INFERRED**, printed. (See C5.3: default colour now
  applied in `RiverFlowMap.Build` too.)
* `h` terrain source: island `Terrain/CoarseHeightMap`, standing substitution for the session BC5 height
  texture; `B` matches dump on all five pinned texels (better than trunk's ±4 on 77 %) — one island.

**Unproven:**

* per-cluster split (`CInlandWaterCluster` not in the decompiled set; texture count per island and
  cluster ends not established; union map = same 1 m raster with empty margin, only memory differs);
* river points without `u0`: three speeds 0, reported `NOT FOUND` (17 of 8,219 shipped river points per
  trunk reader; none on `colony01_c_01`); engine value not recovered;
* river without `RenderOrder`: engine default not recovered;
* lakes contribute no flow texels.

**Two findings that changed the code:**

1. **Shore index follows the captured buffer, not the shader comment.** `vsClusterFlow:142` sets
   `ShoreIndex = 1` on `IVF_IS_RIGHT_SHORE`; in the capture that is the vertex at `p + perp·w/2` (frame
   100367 vertex 1 carries the flag); `:88-90` mask is 1 in **x** at shore index 1, so `flowSpeeds.x`
   (comment "speed at left shore", `:105`) is the *flagged* side's. Shipped comment and code disagree;
   code + capture agree. Reversed pair: direction/height bytes identical, every speed byte moves —
   `(88, 90)` and `(219, 264)` read 75 and 210 vs dump 88 and 159.
2. **Alpha does not carry the dual-source factor.** `:179` `1 - IsStartEnd` is only the colour factor
   (`SRC1_ALPHA`); alpha uses `INV_DST_ALPHA`/`ONE` (`defines.fxh:303-304`) → `a = src + dst(1 - src)`.
   Reproduces dump at `(219, 264)` (two rivers overlap). Ribbon first/last rows keep full flow speed; only
   direction and height fade to the previous value (0).

#### C6.7 API

```csharp
// ground: the island's terrain height at a world XZ; false when not proven (the texel stays 0, counted).
// In the viewer this is PropTerrainHeightField.TrySample.
RiverFlowMap map = RiverFlowMap.Build(islandWater.Splines, ground);
map.Origin;        // Vector2, world XZ of texel (0,0)'s corner  -> cClusterFlowOriginWS
map.Width;         // texels                                -> cClusterFlowTextureSize.xy
map.Height;
map.Texels;        // RGBA8, ((z * Width + x) * 4); row 0 = world Z = Origin.Y
map.Uv(x, z);      // (worldXZ - origin) / size, as psRiver computes it
map.TryTexel(...); // the texel holding a world XZ
```

`Build` prints one `water    river flow map: …` line; reports via `RO-WATER` / `NF-WATER-RIVER`: no expand
pass, union-instead-of-cluster, no whole-map dump comparison, texels without proven ground height, river
points without `u0`, rivers without `RenderOrder`, colourless rivers, lakes/coastlines.

---

### C7. `psRiver` and the viewer's river pass

Shipped consumer: `water_inland_water.fx` (55,548 B) + `constants_inland_water.fxh`. Pass
`"Render Inland Waters"` `0x141c39700 → 0x141e42270` (pass 46); `"Inland Water SSR"` `0x141c393c0` on
renderer `0x09`. `0x141e42270` = **pass body / consumer**, not the mesh builder.

**Engine geometry is page-based.** Water manager holds **three lists of 8-byte page pointers**
(`+0x30`/`+0x48`/`+0x60`, stride 0x18; proven both ends: `FUN_1443d612c(+0x30, 0x18, 3, ctor, dtor)` in
ctor; `[+8]-[+0]`/`sar 3`/stride 0x18/loop bound 3 in consumer). `0x141e42910` allocates one `W×H`
resource per page from packed extent at `+0xac` (`mov eax,[rcx+0xac]`, `shr r9d,0x10` = W,
`movzx eax,ax` = H, `imul`, then `[r10+0xa0]` = area, `[rax+0xa8]` = 2-D, `[rax+0x98]` = 1-D). **Nothing
in that path reads knot/tangent data** → spline-lofted mesh inconsistent with engine submit path; body
arrives as caller-supplied vertex blob (`0x141c65c70` → `0x141e77310` → `FUN_141e3e3e0` copies it);
"spline ribbon vs `WaterInfos` grid" decided one hop earlier by whoever posts `INLANDWATER_CREATE`
(`0xa4`). **Who fills the three lists: UNKNOWN** (one writer — ctor — and 13 readers of `0x1462bc7b0`;
fillers receive the manager as argument). No viewer behaviour depends on it.

Vertex formats (`.rdata 0x145f24520`, 25 interleaved `{name, format}` pairs, count by
`0x141d4cf62 cmp r9d,0x19`): `InlandWaterVertex P3f_T4b_T4b_T4b_T2f_T3f_T1u` (46 B, from format
registry unit rule, **INFERRED**), `OceanVertex`/`WaterVertex`/`WaterParticleVertex P2f` (8 B),
`UnderwaterVertex P3f` (12 B). **Open mismatch:** `FUN_141e3e3e0` scans the blob with 28 B stride in one
branch, 36 B in the other — different declaration or compact intermediate. **Do not assume 46 B.**

Viewer state (`WATER-ANIMATION-SPEC` §9, implemented 2026-11-12):

| piece | shipped | viewer |
|---|---|---|
| cluster flow map | `water_cluster_flow.fx` (`vsClusterFlow` + `psClusterFlow`, `csDilateFlow`) | `Water/RiverFlowMap.cs` on CPU (C6); five texels byte-exact |
| binding | `cInlandWaterClusterFlowTex` | t58, + `cClusterFlowOriginWS` / `RecSizeWS` / `TextureSize` in water block (floats 128..134) |
| flow sample | `:77-127` 2×2 fetch, bilinear weights | `RiverFlow` / `RiverFlowDirection`, ported |
| directional waves | `:132-207` `GetWaveTexCoord` + `GetDirectionalWaves` (rotate into flow, scroll by speed, twist, slow water) | ported; normal scrolls along current |
| slow water | `:47-57` | `RiverSlowWaterFactor` |
| foam | `:689-704`, `:855-880` (control-point foam gated by painted mask, three channels, border boost) | ported, sampled via `GetDirectionalWaves` at 0.6 speed |
| turbidity | object `<Turbidity>` | per vertex (`RiverVertex.Turbidity`); 263 rivers lack it, `NF-WATER-RIVER` |
| refraction/absorption | `:883-985` on `cColorBufferCopy`, then `lerp((refraction+caustics)*absorption, waterColor, saturate(pow(viewDepth,0.08)*turbidity))` | ported on shared t57 copy; river caustics 0 (shipped commented out: `[Frank] Disabled river caustics`) |
| start/end fade | `:630-638` | per vertex from `<RenderFlags>` |
| opacity | `:1035-1043` shore lerp toward refracted scene, alpha = fade | `:1036` distance × 6 × turbidity; `:1038` lerp; `:1043` `Color.a = input.Alpha` — **implemented** 2026-11-14 (I10) |

**Not verified:** frame diff of the *animation*; the map's other 251×477 texels (dump not in repo).
**Limitation, printed:** only 215 of 816 ribbon vertices have the river above the *coarse* ground
(`water_cluster_flow.fx:150-153`) — `CoarseHeightMap` 2 m grid does not resolve a narrow channel; engine
samples session BC5 height texture. Others store `h <= 0` (no direction/speed) = shipped dry-ground rule.

---

### C8. River surface animation (as implemented 2026-11-12)

| term | shipped line | input | state |
|---|---|---|---|
| ribbon geometry | capture rule (C2) | `BezierCurve` knots `p`/`w`; per-object `WaterColor` (`0xAARRGGBB`) | **implemented** (`Water/RiverMesh.cs`), rivers only |
| colour | `water_inland_water.fx:904`, `:907` (`* max(cDayNight.x, 0.025)`) | `WaterColor` bytes / 255, no sRGB decode | **implemented** |
| wave normal | `:659` `GetFFTWavesTexCoords(positionWS * 2)` → same small-wave volume | shipped volume, `cWaveTime` | **implemented** with footprint filter |
| shore blend | ocean `:680` formula on the river's own surface height | scene depth, `WaterInfos` | **implemented** |
| flow / foam / directional waves / slow water / refraction | `:606-720`, `:904-965` | `cInlandWaterClusterFlowTex`, `cWaterFlowMap`, `cColorBufferCopy` | **implemented** except island `WaterFlow` lane (C7) |
| lakes | (2026-11-12 text: "engine's lake rule not recovered") | `Lake`/`CoastLine` splines | 2026-11-12 text: "lakes implemented as knot polygon from its centroid"; **superseded** by C5.1 (ear-clipped polygon, 2026-11-15); coastlines omitted |

Ocean flow term (`water_ocean.fx:606`, `flowIntensity = sin(t*0.5)·|1−saturate(flow.b)|³·(2+info.b)`)
needs the **island `WaterFlow` grid**, not uploaded — printed `RO-WATER water.flowgrid`; `OCEAN.md`'s item.

---

### C9. Waterfalls: shipped data

Reader `src/IslandEditor.Sequence/WaterfallEffect.cs` (`WaterfallEffect` / `WaterfallEmitter` /
`WaterfallParticleSystem` / `WaterfallParticle`); audit `src/IslandEditor.Sequence/WaterfallEffectAudit.cs`
(`SequenceCore --waterfalls <game> [csv]`); tests `tests/IslandEditor.Tests/WaterfallEffectTests.cs`.
~~No waterfall renderer exists yet~~ (**superseded 2026-11-13**: `Water/WaterfallTextures.cs` +
`Water/WaterfallScene.cs` + `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl`, C12). Measured from
`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\maindata` (every DLC) via the project RDA index.
Status words (`docs/process/ENGINEERING-STANDARDS.md` §3): **verified** / **observed** / **assumed**.

#### C9.1 What ships

| fact | count | how |
|---|---|---|
| `.cfg` files in install | **7,927** | every one scanned for `waterfall` |
| `.cfg` whose file name carries `waterfall` | **6** | the effect objects |
| `.cfg` mentioning `waterfall` in text | **78** | 6 named + 72 others |
| …naming a waterfall particle document | **51** | 27 mention the word without playing one (`skipped`) |
| `.rdp` whose name carries `waterfall` | **20** | 2,909,114 B, 2,349 particles, 179,348 ticks |
| …named by ≥1 shipped `.cfg` | **14** | audit's 182 emitter rows |
| …named by no `.cfg` | **6** | `waterfall_bottom_flow`, `waterfall_falling_white_middle`, `waterfall_falling_white_top`, `waterfall/hit_bottom`, `waterfall/hit_bottom_02`, `waterfall_middle_spray` |
| islands | **301** | |
| islands placing a waterfall asset | **100** | `assets.xml` GUID → `.cfg`, then island `gamedata.data` |
| waterfall placements | **3,113** | |
| particle streams played | **8,749** | placements × emitters of the selected config |

(INLAND C1 counts 4,765 waterfall placements in the spline CSV; INLAND §8 counts 3,113 visual effect
objects plus 1,652 audio spots, sound-only `RO-AUDIO`.)

| config | bytes | Center | Extent | Radius | emitters | distinct `.rdp` |
|---|---|---|---|---|---|---|
| `data/graphics/effects/water/waterfall_01.cfg` | 6,600 | 0.563978, 2.46506, −0.029898 | 1.562978, 6.028492, 1.693699 | 6.454009 | 5 | 3 |
| `data/graphics/effects/water/waterfall_01_bttm.cfg` | 3,883 | 1.652084, 2.380954, 0.031942 | 3.960287, 3.516716, 2.896043 | 6.036408 | 3 | 3 |
| `data/graphics/effects/water/waterfall_02_bttm.cfg` | 1,660 | same as `_01_bttm` | same as `_01_bttm` | 6.036408 | 1 | 1 |
| `data/graphics/effects/water/waterfall_03_bttm.cfg` | 2,809 | 0.120008, 0.089856, 0.008326 | 0.864153, 0.568848, 1.222642 | 1.601625 | 2 | 2 |
| `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` | 6,636 | same as `_01` | same as `_01` | 6.454009 | 5 | 3 |
| `data/graphics/effects/animated/waterfall_01.cfg` | 6,302 | −2.143782, 3.774853, −0.554913 | 3.788941, 4.449318, 2.30745 | 6.283059 | 3 | 3 |

`waterfall_01.cfg` and `_01_bttm`/`_02_bttm` text says "same `Center`/`Extent`" = sibling `.ifo`
`BoundingBox` (`waterfall_01.ifo`: position `0.5639783, 2.46506, −0.029898`, extents `1.562978, 6.028492,
1.693699`). `_03_bttm` box ten times smaller; `_02_bttm` reuses `_01_bttm`'s box (bottom spray of the same
fall). `data/graphics/effects/animated/waterfall_01.cfg` is **placed by no island**: texture-sheet variant
(`waterfall_01.rdm` + three `waterfall_foam*` documents).

| placements | config |
|---|---|
| 1,308 | `data/graphics/effects/water/waterfall_03_bttm.cfg` |
| 831 | `data/graphics/effects/water/waterfall_01.cfg` |
| 527 | `data/graphics/effects/water/waterfall_02_bttm.cfg` |
| 392 | `data/graphics/effects/water/waterfall_01_bttm.cfg` |
| 55 | `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` |

`waterfall_03_bttm.cfg` (three-second bottom splash) most placed; full fall `waterfall_01.cfg` (text:
"six emitters/streams") placed 831 times.

#### C9.2 Document format

Both `.cfg` and `.rdp` are engine **pseudo-XML**, shipped as text:

* element opens `<Name>`, closes `</>` (innermost) or `</Name>`; `.rdp` uses `</>` everywhere, `.cfg`
  closes `Config` nodes by name;
* leaf value = text up to next `<` (trimmed);
* `.rdp` leaf may carry **binary**: `CDATA[`, little-endian `uint32` **byte count**, that many bytes, `]`.

Count mandatory: payloads contain `0x00`, `0x0A`, `0x0D`, `0x3C` (`<`). Byte after declared length must be
`]`, else refused with offset (`WaterfallDocument.Parse`, `WaterfallFormatException`). `.rdp` = flat list
of top-level elements; `.cfg` wraps all in one `<Config>` with `<ConfigType>` `MAIN`.

Offsets, `waterfall_falling_white_new.rdp` (55,436 B, the stream `waterfall_01.cfg` plays):

| element | `<` at | payload | content |
|---|---|---|---|
| `FrameCount` | 0x0000 | — | `66` |
| `FrameTime` | 0x0013 | — | `33.333336` |
| `Looped` | 0x002c | — | `1` |
| `ParticleCount` | 0x003a | — | `56` |
| `SelfOcclusion` | 0x0050 | — | `0` |
| `Lighting` | 0x0065 | — | `1` |
| `DoSort` | 0x0075 | — | `0` |
| `Invincible` | 0x0083 | — | `0` |
| `MaxScale` | 0x0095 | — | `0.230400` |
| `Center` | 0x00ac | — | `x 0.650626  y -3.730574  z -0.008494` |
| `Extents` | 0x00eb | — | `x 1.313403  y 3.865170  z 0.501239` |
| `TexturePath` | 0x0129 | — | `data\graphics\effects\particles\maps\static_atlas\effects_particle_atlas_01.psd` |
| `Materials` | 0x018a | — | 4 × `Material` |
| `P_Starts` | 0x059e | 0x05a8 | 112 B = 56 × `uint16` |
| `P_Ends` | 0x0628 | 0x0630 | 112 B = 56 × `uint16` |
| `P_Materials` | 0x06b0 | 0x06bd | 56 B = 56 × `uint8` |
| `TotalTickCount` | 0x0705 | — | `3344` |
| `T_Positions` | 0x071e | 0x072b | 20,064 B = 3,344 × 6 |
| `T_Rotations` | 0x559b | 0x55a8 | 10,032 B = 3,344 × 3 |
| `T_Scales` | 0x7ce8 | 0x7cf2 | 10,032 B = 3,344 × 3 |
| `T_Colors` | 0xa432 | 0xa43c | 13,376 B = 3,344 × 4 |

Offsets differ per file; reader walks elements and uses declared counts. Second document measured byte for
byte: `waterfall_bottom_flow.rdp` (4,162 B: `FrameCount` 55, `ParticleCount` 4, `TotalTickCount` 204,
`P_Starts`@0x02a3 8 B, `T_Positions`@0x0321 1,224 B, `T_Rotations`@0x0806 612 B, `T_Scales`@0x0a84 612 B,
`T_Colors`@0x0d02 816 B).

#### C9.3 Field meanings (data doc; "20/20" = every shipped waterfall `.rdp`)

| field | meaning | status |
|---|---|---|
| `FrameCount` | frames in one loop (49…114 shipped) | **verified**: modulus of `P_Starts`/`P_Ends` (C9.4) |
| `FrameTime` | one frame's duration; shipped 16.6667, 17.9167, 22.5, 33.3333 ms | **observed** value; unit ms **inferred** in data doc (33.333336 ≈ 1000/30, 17.916666 ≈ 1000/55.8). **Newer:** engine evidence C10.5 (ms; /1000 and /1200 VERIFIED, last step INFERRED) |
| `Looped` | repeats (`1` in 20/20) | **verified** value, meaning by name |
| `ParticleCount` | particles alive over one loop | **verified**: `P_Starts`/`P_Ends`/`P_Materials` have that many entries |
| `SelfOcclusion` | soft-particle self-occlusion flag | **observed** (`1` in 4 of 20); only one of the four ships the matching stream |
| `Lighting`, `DoSort`, `Invincible` | draw-state flags | **observed** (data doc); engine mapping C11.6 |
| `MaxScale` | per-config max particle size (`ParticlePerInstanceScaleMax`): `scale = sample.xyz * MaxScale` | ~~observed / UNKNOWN~~ **CONFIRMED 2026-11-13** (`functions_particle.fxh:638-651`, filled from `P+0x10`, C10.6). The **255 byte** is the normaliser, not `MaxScale` — the two differ in every file |
| `Center`, `Extents` | box positions are normalised to; `Extents` is a **half** size | **verified** (C9.5) |
| `TexturePath` | authored atlas (`*.psd`, not a shipped `.dds`): 8 of 20 carry it; others inherit material `MovieTexPath` or name none | **verified** value; `*.psd` → `_0.dds` is the texture path's business |
| `Materials/Material` | `ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH`, `Additive`, `MovieFPS`, `MovieTexPath` | **verified** values (1–4 per file, 26 total); meaning **by name only** in data doc. **Newer:** C11.4-C11.6 |
| `P_Starts`, `P_Ends` | spawn frame / last alive frame, **wrapping** | **verified** (C9.4) |
| `P_Materials` | `uint8` per particle, index into `Materials` | **verified** (reader refuses out-of-range) |
| `TotalTickCount` | total per-frame samples across particles | **verified** (C9.4) |
| `T_Positions` | 3 × `int16`, normalised to `Center ± Extents` | **verified** (C9.5) |
| `T_Rotations` | three half-angles `h = byte · π / 255`; byte 0 → X, 1 → Y, 2 → Z, all negated, `q = qY(−2h1) · qZ(−2h2) · qX(−2h0)` (Hamilton, X first); GPU `(qx,qy,qz,qw)·0.5 + 0.5` in `R8G8B8A8_UNORM` | ~~UNKNOWN~~ **CONFIRMED 2026-11-13** (C11.1): `FUN_141edba50` `0x141edbb06…0x141edbc3x`; unique composition; consumer `FetchRotationData` `sample*2 − 1` (`functions_particle.fxh:615-624`) → `RotateWithQuaternion` uses `.w` (`functions.fxh:298`) |
| `T_Scales` | 3 bytes, `byte / 255`, **× `MaxScale`** | ~~multiplication unproven~~ **CONFIRMED 2026-11-13** (`functions_particle.fxh:638-651`); world size = `(byte/255) · MaxScale · emitterScale`; ramp **observed** (0 at birth, 255 at full size) |
| `T_Colors` | RGBA8 | **verified**: RGB constant per particle, identical across its material's sprites; alpha 0 → peak → 0 |
| `T_Occlusion` | 4 bytes/sample, only `waterfall_stream_top.rdp` (9,820 B = 2,455 × 4) | **UNKNOWN** content; engine never reads it (C11.2) |
| `MaxSH` (`w,x,y,z`) | only `waterfall_stream_top.rdp` | **UNKNOWN** (kept in `UnreadFields`) |

`.cfg` side: `ConfigType`, `Center.x/y/z`, `Extent.x/y/z`, `Radius` read; `RenderPropertyFlags`, `Mass`,
`Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius`, `Sequences` **preserved** in
`WaterfallEffect.UnreadFields` with offsets (11 fields). Each `PARTICLE` node: `FileName` (`.rdp`),
`ORIENTATION_TRANSFORM` `Position`/`Rotation`/`Scale`, `DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice`,
`TimeScale`, `WindImpact`, `ReceiveShadows`, `SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`,
`UseDepthBias`, `AdaptTerrainHeight`, `DelayFadeOut`, `AlwaysVisible`, `DarkenAtNight`, `Color`, `Alpha`,
`TextureAtlas` — `null` when absent (`<Name></>` empty in all six configs). Missing key:
`UseVeryHighDepthBias` (C11.6).

#### C9.4 Stream layout: baked animation, one track per particle

`TotalTickCount` = **sum of particle lifetimes**, not ticks per particle.

1. **Lifetime** `lifetime(p) = ((P_Ends[p] − P_Starts[p]) mod FrameCount) + 1` (e.g. spawn 65 of 66, die
   56 → 58 frames, `waterfall_falling_white_new.rdp` particle 0). **Verified** 20/20:
   `max(P_Starts) < FrameCount`, `max(P_Ends) < FrameCount`, `Σ lifetime(p) == TotalTickCount`; reader
   refuses otherwise.
2. **Per-particle blocks**: four `T_` streams = tracks concatenated in particle order, `lifetime(p)`
   samples each; `file length = Σ_p lifetime(p) × stride`. **Verified**: `waterfall_bottom_flow.rdp`
   mean in-block step 1,367 int16 units vs boundary 80,001 (58×); other four documents in-block
   565…1,434 vs boundary 47,142…80,001.
3. **Spawn staggering**: `waterfall_falling_white_new.rdp` spawns 4 particles every 5 frames (65, 60,
   55, … 0, four times, 56 particles).

No spawn rate, velocity, gravity or emitter shape stored (C9.7).

#### C9.5 Positions

```
position = Center + (raw / 32767) · Extents        (component-wise, object space)
```

**Verified**:

* `/32767` only divisor mapping range onto box: in **all 20** the stream reaches 32767, never exceeds;
  reader rejects out-of-box samples.
* `waterfall_bottom_flow.rdp` x `−2.689 … 2.393` = `−0.147128 ± 2.541557` = `Center.x ± Extents.x` (3
  decimals); y `0.0073 … 0.1140` = `Center.y ± Extents.y` → `Extents` is **half size** (`.ifo`
  `BoundingBox/Extents`).
* `waterfall_falling_white_new.rdp` particle 0 frame 0 raw `(-32766, 32496, 10975)` →
  `(-0.662737, 0.102880, 0.159384)`, top-left corner of the box (water leaves the lip).

Extents not re-derived per frame; a moved effect moves both together. Engine divisor confirmed C10.3.

#### C9.6 Colours, scales, rotations, occlusion (data view)

* **`T_Colors`**: RGB constant per track = material tint (`waterfall_falling_white_new` 205,205,205;
  `waterfall_bottom_flow` 198,147,116; `stream_top` 255,255,255; `bottom_fog` 255,202,184). Alpha 0 at
  birth, peak 197/48/232/118 by document, back to 0. **Verified** at block edges.
* **`T_Scales`**: smooth ramp (0 → 213 → 246 → 255 over one lifetime of `falling_white_new`);
  `waterfall_bottom_flow` constant per particle (248, 247, 255, `MaxScale` 0.869222). ~~`byte/255` vs
  `byte/255 × MaxScale` UNKNOWN~~ **CONFIRMED 2026-11-13: `byte/255 × MaxScale`**
  (`scale = scaleSample.xyz; scale *= cParticlePerConfigData[cParticleOffsets.x].ParticlePerInstanceScaleMax`,
  `reference/shaders/1800/data/shaders/include/functions_particle.fxh:638-651`; filled from `P+0x10`).
  `waterfall_bottom_flow`'s 255 axis = `0.869222` WU before emitter scale. Reader still keeps the two
  separate (reader contract).
* **`T_Rotations`**: **CONFIRMED 2026-11-13** (C11.1); one byte = one full turn, steps `360/255 ≈ 1.41°`.
  Viewer: `Water/WaterfallTextures.cs:47-56` (`DecodeRotation`), `Shaders/Waterfall.hlsl:53-57,74`.
  *Superseded 2026-11-12 record:* stream in all 20 documents, 3 bytes/sample, smooth where it varies
  (`waterfall_foam_wave`: 237,119,241 → 236,119,241 → …), constant per particle elsewhere
  (`waterfall_bottom_flow` particle 0: 0,228,0 for all 51 samples). Rejected: normalised direction
  (`(0,228,0)` as int8/127 has length 0.22); Euler angles in `1/256` turns. Both rejections consistent with
  the half-angle answer (values are a quaternion's imaginary parts).
* **`T_Occlusion`**: 4 bytes/sample, only `waterfall_stream_top.rdp` (`SelfOcclusion` 1); three other
  documents set `SelfOcclusion` 1 without it → flag does not imply data. Meaning **UNKNOWN**; reader
  reports `OcclusionSamples`.

#### C9.7 Velocity, gravity, emitter shape — derived, not stored

No `Gravity`, `Velocity`, `Speed`, `Acceleration`, `Wind` in any of the 20 documents.

* velocity = `(position[k+1] − position[k]) / (FrameTime/1000)` — `WaterfallParticle.Velocity`;
* acceleration = second difference; its y is the only "gravity".

| document | frames | ms/frame | particles | ticks | materials | lifetime (frames) | mean accel y (u/s²) | max speed (u/s) | spawn cloud x/y/z |
|---|---|---|---|---|---|---|---|---|---|
| `waterfall_bottom_flow` | 55 | 33.333 | 4 | 204 | 1 | 51–51 | 0.000 | 4.827 | 0.16 / 0.11 / 6.21 |
| `waterfall_bottom_foam` | 102 | 16.667 | 283 | 27,735 | 1 | 98–99 | −0.884 | 0.725 | 2.61 / 0.01 / 2.87 |
| `waterfall_bottom_fog` | 95 | 17.917 | 37 | 3,374 | 1 | 91–92 | 1.037 | 2.030 | 2.38 / 0.00 / 2.46 |
| `waterfall_bottom_vapor` | 102 | 16.667 | 181 | 17,222 | 1 | 90–100 | −0.527 | 3.918 | 1.08 / 0.01 / 2.12 |
| `waterfall_falling_white` | 66 | 33.333 | 56 | 3,344 | 4 | 56–63 | −1.924 | 10.062 | 0.00 / 0.09 / 0.91 |
| `waterfall_falling_white_bottom` | 66 | 33.333 | 54 | 2,970 | 1 | 45–65 | −0.371 | 0.940 | 0.07 / 1.18 / 0.95 |
| `waterfall_falling_white_bottom_new` | 66 | 33.333 | 54 | 2,970 | 1 | 45–65 | −0.371 | 0.940 | 0.07 / 1.18 / 0.95 |
| `waterfall_falling_white_middle` | 98 | 22.500 | 146 | 12,440 | 1 | 74–96 | −0.035 | 2.195 | 0.08 / 4.26 / 1.28 |
| `waterfall_falling_white_new` | 66 | 33.333 | 56 | 3,344 | 4 | 56–63 | −1.906 | 10.082 | 0.00 / 0.09 / 1.00 |
| `waterfall_falling_white_top` | 98 | 22.500 | 156 | 13,270 | 1 | 75–96 | −0.516 | 1.595 | 0.30 / 0.08 / 0.86 |
| `waterfall_foam` | 114 | 17.917 | 93 | 7,361 | 1 | 74–84 | −6.176 | 11.138 | 0.06 / 0.10 / 1.78 |
| `waterfall_foam_02` | 114 | 17.917 | 76 | 6,007 | 1 | 74–84 | −4.965 | 9.203 | 0.05 / 0.10 / 1.78 |
| `waterfall_foam_wave` | 114 | 17.917 | 43 | 2,662 | 1 | 37–83 | −0.009 | 1.058 | 3.52 / 0.01 / 3.43 |
| `waterfall_hit_bottom` | 51 | 33.333 | 99 | 4,706 | 1 | 45–50 | 0.000 | 0.093 | 1.08 / 0.00 / 2.12 |
| `waterfall_hit_bottom_02` | 51 | 33.333 | 42 | 2,005 | 1 | 45–50 | 0.000 | 0.092 | 0.99 / 0.00 / 2.07 |
| `waterfall_hit_bottom_new` | 51 | 33.333 | 99 | 4,706 | 1 | 45–50 | 0.000 | 0.093 | 1.08 / 0.00 / 2.12 |
| `waterfall_hit_bottom_new_02` | 51 | 33.333 | 42 | 2,005 | 1 | 45–50 | 0.000 | 0.092 | 0.99 / 0.00 / 2.07 |
| `waterfall_middle_spray` | 95 | 17.917 | 177 | 16,464 | 1 | 93–94 | −3.609 | 6.224 | 0.30 / 0.11 / 1.21 |
| `waterfall_stream_top` | 49 | 33.333 | 58 | 2,455 | 1 | 36–48 | 0.071 | 1.322 | 0.00 / 0.08 / 0.72 |
| `waterfall_top_spray` | 114 | 17.917 | 593 | 44,104 | 1 | 65–84 | −0.417 | 1.265 | 0.06 / 0.10 / 1.29 |

* Emitter shape = spawn cloud (bbox of `Positions[0]`): a **line** — x/y spans ~0.0–0.3 for falling
  streams, z 0.7–1.8 (lip along z). Sheets: `bottom_flow` z 6.21, `foam_wave` z 3.43. Horizontal sprays:
  y span 0.01–0.03.
* Lifetime 0.66 s … 2.17 s per document; loop 1.7 s … 2.2 s; a particle lives most of one loop.
* Mean y acceleration is not −9.81 and mostly not constant (`falling_white_new` particle 0: vy 0.04 →
  −4.5 → −1.3 u/s): baked art, not a simulation; not a physical constant.

#### C9.8 Reading it

```powershell
# every waterfall config + particle document, the population counts, and a CSV
$exe = "C:\Users\vadim\AppData\Local\Temp\opencode\fall-bin\x64\Debug\net10.0\SequenceCore.exe"
& $exe --waterfalls "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800" "$env:TEMP\waterfalls.csv"
```

```csharp
using GameFileDatabase database = GameFileDatabase.Open(maindata);
RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
using RdaFileSystemReader reader = index.OpenReader();
ArchiveGameDataSource source = new(index, reader);

WaterfallEffect effect = WaterfallEffect.Read(source, "data/graphics/effects/water/waterfall_01.cfg");
foreach (WaterfallEmitter emitter in effect.Emitters)
{
    WaterfallParticleSystem system = emitter.Particle!;   // one .rdp
    foreach (WaterfallParticle particle in system.Particles)
    {
        // particle.Positions[k] is object space, particle.Scales[k] 0..1, particle.Colors[k] RGBA 0..1
    }
}
```

Contracts (violation = `WaterfallFormatException` naming file, element, offset):

* `P_Starts`/`P_Ends`/`P_Materials` for every particle; every material index in range;
* every stream length = `count × stride` (2/2/1, then 6/3/3/4/+4);
* `Σ lifetime(p) == TotalTickCount`, `P_Starts`/`P_Ends` < `FrameCount`;
* every decoded position inside `Center ± Extents`.

`SequenceCore --waterfalls`: **0 failure(s)** over 51 configs, 182 emitter rows.
`EveryShippedWaterfallParticleDocumentDecodes` decodes all **20** documents, asserts the invariants and
totals (179,348 ticks, 2,349 particles, 1 document with occlusion data).

---

### C10. Waterfalls: engine path

Game **Anno 1800** (`Anno1800.exe`, sha256 `c323fd6b…50da1e7`, image base `0x140000000`). Ghidra project
`ghproj_water_fall` (private clone, transient). Data `<game>\maindata` via `RdaConsole`. Frame:
`C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\anno1800_frame100367.rdc.*` (`CATALOG.json`
`"features": ["rivers", "waterfalls", …]`). Analysis only (2026-11-13).

| tag | meaning |
|---|---|
| **VERIFIED** | address **and** instruction (or shipped bytes) named; `verify`/`const` output, or a decompiled statement with all operands shown |
| **OBSERVED** | seen in shipped data or capture; exactly one reading fits |
| **INFERRED** | follows from VERIFIED pieces, last link a decompiler reading |
| **UNKNOWN** | not established; scan named |

Caveat: project listing holds **no instructions** (`info`: `analysis none`); `decomp` is P-code output,
`role`/`callers` are byte scans. Structural claims checked against shipped bytes, shader source or capture.

#### C10.1 Chain

```
 .rdp (text, CDATA)  ─┐
 .rdm (binary, "RDM")─┴→ FUN_141edac80  header + dispatch
                          ├→ FUN_141edc370  atlas texture + materials (crop, Additive, LineType…)
                          ├→ FUN_141ede250  P_Starts/P_Ends/P_Materials → per-particle record (0x40 B)
                          └→ FUN_141edb0f0  the four T_ streams → 5 GPU textures
                                               (pos, rot, scale, colour, born)
 per emitter instance ─→ FUN_141cb49d0  age = FUN_141cb48f0(now_ms − startTick)
                          → FUN_141cb52f0  age → emitter-matrix index (age×FrameCount)
                          → FUN_141d985a0  FillParticleStructuredBuffers → cbParticle{PerConfig,PerConfigData,PerDrawCall}
                          → FUN_141d96c80  per-pass instance lists → the 5 textures + 3 buffers bound
 data/shaders/fx/particle.fx  (technique ParticleDefault, pass p0)
   pass "Particles After Transparent"   (FUN_141c389b0 registration, list 6)
```

**No simulation**: the `.rdp` track is the animation, uploaded once as textures, indexed by loop phase in
the vertex shader. (Diagram says per-particle record "0x40 B"; C10.3 measures 6-byte records at `P+0x70`.)

#### C10.2 Who reads a `.rdp`

Field-name table `0x14520e008 … 0x14520e578` (`.xtext`), 30 ASCII names, 8/16-byte aligned:

| address | string | address | string |
|---|---|---|---|
| `0x14520e578` | `FrameCount` | `0x14520e140` | `P_Starts` |
| `0x1450c5910` | `FrameTime` | `0x14520e14c` | `P_Ends` |
| `0x14520e4a0` | `MaxScale` | `0x14520e158` | `P_Materials` |
| `0x1451127e8` | `Looped` | `0x14520e130` | `ParticleCount` |
| `0x14520e4b0` | `SelfOcclusion` | `0x14520e460` | `TotalTickCount` |
| `0x14515fb68` | `Lighting` | `0x14520e470` | `T_Positions` |
| `0x14520e4c0` | `DoSort` | `0x14520e480` | `T_Rotations` |
| `0x14520e4c8` | `Invincible` | `0x14520e490` | `T_Scales` |
| `0x14520e078` | `MaxSH` | `0x14520e3a8` | `T_Colors` |
| `0x1451c1460` | `Center` | `0x14520e168` | `cropUVWH` |
| `0x1451129e0` | `Extents` | `0x14520e038/48/58/68` | `ColorBoost`/`ViewAligned`/`Refractive`/`WaveParticle` |
| `0x14520e080` | `TexturePath` | `0x14520e178/188/198` | `LineType`/`LineTiling`/`LineLength` |
| `0x14520e0a0` | `Order` | `0x1451e8fe0` | `Additive` |

Each referenced exactly once by `LEA` (`rip-rel op8d`) from one function body plus three callees:

```
refs 14520e578 -> 0x141edaef7      (FrameCount)      } all inside
refs 14520e470 -> 0x141edb194      (T_Positions)     } FUN_141edac80 / FUN_141edb0f0 /
refs 14520e140 -> 0x141ede3d4      (P_Starts)        } FUN_141ede250
refs 14520e168 -> 0x141edd3ae      (cropUVWH)        } FUN_141edc370
```

No other reference outside `.pdata` (`refs`, 14 addresses, 1 hit each). **VERIFIED**.

`FUN_141edac80(out, bytes, length)` — 264 instructions, `0x141edac80..0x141edb0ec`:

* `0x141edacf0` region: `if (length < 3 || bytes[0] != 'R' || bytes[1] != 'D' || bytes[2] != 'M')` →
  **text** arm, else **binary**. `waterfall_01.rdm` starts `52 44 4D 01` = `RDM\x01`. **VERIFIED**.
* Text arm: pseudo-XML parser (`FUN_140074790`, `FUN_14008a4e0`, `FUN_14008c860`), then:

```
FUN_1400903e0 (parser, "FrameCount", out+0x04, 0)
ReadFloatProperty (parser, "FrameTime", out+0x08)
ReadFloatProperty (parser, "MaxScale",  out+0x10)
ReadBoolProperty  (parser, "Looped",       out+0x0c)
ReadBoolProperty  (parser, "SelfOcclusion",out+0x41)
ReadBoolProperty  (parser, "Lighting",     out+0x40)
ReadBoolProperty  (parser, "DoSort",       out+0x0d)
ReadBoolProperty  (parser, "Invincible",   out+0x0e)
ReadVectorProperty(parser, "MaxSH",        out+0x44)
FUN_141c240f0     (parser, "Center",       out+0x14)
FUN_141c240f0     (parser, "Extents",      out+0x20)
```

**VERIFIED**. Then `if (FrameCount < 0x101)` (≤ 256; limit `PARTICLE_MAX_FRAME_COUNT_BY_128 × 128`,
`constants_particle.fxh:84`, enforced here) calls `FUN_141edc370` → `FUN_141ede250` → `FUN_141edb0f0`,
short-circuiting on failure.

`role 141edac80` → **READER** (`ReadVectorProperty`, `ReadBoolProperty`, `ReadFloatProperty`,
`ReadStringProperty`, no write API). `role 141edc370` → **READER**. Texture builders return `UNKNOWN`
(only API `CreateTextureFromResourceDesc`); none of `FUN_141edb0f0`, `FUN_141ede250`, `FUN_141edb4b0`,
`FUN_141edba50`, `FUN_141edbe70`, `FUN_141edc110`, `FUN_141ede840` reaches `WriteToFile`/`Serialize`/
`Encode` (leaves: `CreateTextureFromResourceDesc`, `HeapAllocate/HeapFree`, `StringInitFromLiteral`,
`memcpy`). **VERIFIED** "not a writer"; bytes in → texture out.

Bytes source: `FUN_141e80df0` (72 instr, vtable slot `0x145207650`) → `FUN_141e80f90` →
`FUN_141edac80(particleObject, blob + header, blobLength)`:

```
141e81034:  MemcpyBytes(stack, blob+8+offset, length)
141e81046:  puVar6 = FUN_141e7fa10(manager, name, 0, 0)   // resource cache lookup / create
141e81048:  func_0x000141eda9d0(puVar6)                    // reset
141e8104c:  bVar9 = FUN_141edac80(puVar6, lVar8, iVar2)    // <-- the reader
141e81055:  *puVar6 = 0x101;  *(byte*)(puVar6+1) = bVar9 ^ 1;   // loaded / failed flag
```

Archive blob fed straight in; `.cfg` `FileName` resolved elsewhere. **VERIFIED**.

| function | body | role | direction evidence |
|---|---|---|---|
| `FUN_141edac80` | `0x141edac80..141edb0ec` | **READER** | `role`=READER; `RDM` magic; every field name |
| `FUN_141edc370` | `0x141edc370..141ede087` | **READER** | reads `TexturePath`, `cropUVWH`, material keys; texture handle + material array |
| `FUN_141ede250` | `0x141ede250..141ede830` | **READER** (packer) | reads `ParticleCount`/`P_Starts`/`P_Ends`/`P_Materials`, writes per-particle array |
| `FUN_141edb0f0` | `0x141edb0f0..141edb4xx` | **READER** (packer) | finds `T_Positions` (n×6), `T_Rotations`/`T_Scales` (n×3), `T_Colors` (n×4) by name and length, 5× `CreateTextureFromResourceDesc` |

Length checks in the exe: `*(int*)(lVar13+0x18) != uStackX_18`, `uStackX_18 = TotalTickCount*6`, then
`uVar1*3`, `uVar1*3`, `uVar1*4` (`uVar1 = TotalTickCount`). **VERIFIED** — C9.3/C9.8 stride table is the
engine's own.

#### C10.3 Five textures; layout column = frame, row = particle

`FUN_141edb0f0` allocates staging and calls five builders (UTF-16 names `0x14520e208/3c0/410/4e0/530`,
`FUN_140051850(&desc, "ParticleObject m_p…")`):

| builder | field | debug name | content |
|---|---|---|---|
| `FUN_141edb4b0` | `P+0xa8` | `m_pParticlePositionTex` | 3 × 10-bit position |
| `FUN_141edba50` | `P+0xb0` | `m_pParticleRotationTex` | quaternion, 4 × 8-bit |
| `FUN_141edbe70` | `P+0xb8` | `m_pParticleScaleTex` | scale xyz + material, 4 × 8-bit |
| `FUN_141edc110` | `P+0xc0` | `m_pParticleColorTex` | RGBA8 |
| `FUN_141ede840` | `P+0xc8` | `m_pBornTex` | `(start frame, stagger, lifetime, 1)` — all /255 |

**VERIFIED** (`constants_particle.fxh:112-116`: `cParticleBornTex` `Texture1D`, others `Texture2D`).

**Born row red lane = START FRAME, not material (corrected 2026-11-14).** `FUN_141ede840`
(`0x141ede840..0x141edec64`) walks 6-byte records at `P+0x70`:

```
141ede9xx: bVar2 = *(byte*)(record + 0)                  // low byte of P_Starts
141ede9yy: fVar15 = (float)(index within this start frame / count of that frame) * 255
141ede9zz: uStack_68 = CONCAT44(fVar15/255, bVar2/255)   // .r = start/255, .g = stagger/255
141ede9zz: uStack_60 = CONCAT44(1.0f, lifetime/255)      // .b = lifetime/255, .a = 1
```

`GetCurrentFrameAge` (`functions_particle.fxh:292-294`) reads `.r * 255` as `born`, `.b * 255` as
`lifespan`; `GetEmitterWorldMatrix` (`:237`) reads `.r` as emitter index (frame index in non-emitter-bound
path). Material travels only in scale `w` (`FetchScaleDataAndMaterialID`). Earlier `(material, …)` reading
wrong.

Size packing:

```
141edb35e:  uVar1 = (P+0x78 − P+0x70) / 6            // = ParticleCount
141edb37x:  uVar12 = uVar1 * 0x10000 | *(ushort*)(P+4)   // height<<16 | FrameCount
141edb39x:  buffer = alloc((count & 0xffff) * *(ushort*)(P+4) * 4)
```

`P+0x70` = one **6-byte record per particle**: `u16 P_Starts, u16 P_Ends, u8 P_Materials, u8 pad`
(`FUN_141ede250`: `*(u16*)(rec+0)=start; *(u16*)(rec+2)=end; *(u8*)(rec+4)=material`). `width = low16 =
FrameCount`, `height = high16 = ParticleCount`. **VERIFIED**. Staging = `ParticleCount × FrameCount × 4` B,
handed to born builder (1-D texture uses first `ParticleCount` dwords); other four get their stream as 3rd
argument (`uStack_98`, `lVar17`, `lVar16`, `lVar13` = `T_Positions`, `T_Rotations`, `T_Scales`,
`T_Colors`). 4th/5th parameters (staging pointer) not recovered (no prototypes) → wiring **INFERRED**;
write indices VERIFIED.

Per particle `i`, **every column `c` in `0 … FrameCount-1`**:

```
141edb5xx (positions):
   start = rec[i].start ; end = rec[i].end
   alive(c) = (start <= end) ? (start <= c <= end) : (c >= start || c <= end)
   sample   = (c - start) mod FrameCount          // index inside this particle's track
   texel    = track[sample] * (1/32767) * 0.5 + 0.5
   write    at (i * FrameCount + c)               // row-major, row = particle
```

* `1/32767` = `0x14550d434` = `3.0518509447574615e-05` (`const`), multiplied at `141edb597` region; `0.5`
  = `0x14550d700`; `fStack_b8 = fVar20*0.5 + 0.5`. **VERIFIED** = `PositionDivisor` of
  `src/IslandEditor.Sequence/WaterfallEffect.cs:310`.
* row stride `FrameCount`: `iStack_104 += uStack_fc`, `uStack_fc = *(ushort*)(desc+0xc)`; write index
  `(iStack_104 + column) * 4`. **VERIFIED**.
* scale writes `mat/255` into 4th channel (`fStack_8c = *(byte*)(rec+4) * 0.00390625` = material / 256)
  [text says both /255 and /256]; colour writes `0` outside life (`code_r0x000141edc1d2: uVar8 = 0`); scale
  writes zero vector (`uStack_78 = 0; uStack_70 = 0`). **VERIFIED** colour/scale; position out-of-life
  branch unresolved (C14.3 item 3; `0x141edb5c0..0x141edb690`, invisible because colour 0 and PS clips).

#### C10.4 Frame evidence: sizes = `.rdp` numbers

`anno1800_frame100367.rdc.draws.jsonl` + `.resources.json`:

| # | event | instances | position tex | rotation tex | born tex | matching `.rdp` |
|---|---|---|---|---|---|---|
| 1 | 19400 | 99 | 51×99 `R10G10B10A2_UNORM` | 51×99 `R8G8B8A8_UNORM` | 1D × 99 | `waterfall_hit_bottom(.rdp/_new)` — `FrameCount 51`, `ParticleCount 99` |
| 2 | 19404 | 42 | — | — | — | `waterfall_hit_bottom_02` — 51 / **42** |
| 3 | 19409 | 181 | — | — | — | `waterfall_bottom_vapor` — 102 / **181** |
| 4 | 19422 | 56 | — | — | — | `waterfall_falling_white` — 66 / **56** |
| 5 | 19436 | 54 | — | — | — | `waterfall_falling_white_bottom` — 66 / **54** |

**VERIFIED / OBSERVED**: 487 particle draws, each `DrawIndexedInstanced(indices = 6, instances =
<ParticleCount>)`; width `FrameCount`, height `ParticleCount`, born 1-D of `ParticleCount`. Formats
`R10G10B10A2` (positions), `R8G8B8A8` (other four).

#### C10.5 `FrameTime` is milliseconds; age formula

`FUN_141cb48f0(startTick, wrap, instance)`, 29 instructions:

```c
P = *(ParticleSystem**)(instance->config + 0x88);
if (!P || !P->loadedOk /*+1*/ || P->failed /*+2*/) return 0.0f;
age = (float)ticks /
      ( (float)P->FrameCount * P->FrameTime * instance->config->TimeScale /*+0xcc*/
                             * instance->timeScaleMul /*+0x4c*/ );
if (P->Looped) age += (float)(((uint)instance & 0xfff) % 0x25) * 0.027027028f;  // 1/37
if (wrap && age > 1.0f && P->Looped) age -= floorf(age);
```

**VERIFIED** (operands `[lVar1+4]`, `[lVar1+8]`, `[config+0xcc]`, `[instance+0x4c]`; `0x25` = 37,
`0.027027028` = 1/37).

* `P->FrameCount` = `P+4`, `FrameTime` = `P+8`, `Looped` = `P+0xc` (same slots as C10.2). **VERIFIED**.
* Unit: `ticks` = `*(int*)(*(DAT_1462bc7d0+0x4d60)+0x34)` (session clock). Sibling `+0x3c` of the same
  object → seconds by `(float)x / 1000.0f`, clamped 0.1 s, in `FUN_141e82870`
  (`corpus/range_141e7f000_141ea0300.c` line 2713); day/night fade in `FUN_141cb49d0` divides the same
  clock's delta by `1200.0` / `1500.0` (ms fade lengths from `DAYNIGHT_TRANSFORM/FadeTime`). → `+0x34` ms,
  `FrameTime` ms. **VERIFIED** for /1000, /1200 and shared object; "therefore ms" **INFERRED**.
* `loopSeconds = FrameCount · FrameTime_ms · TimeScale · timeScaleMul / 1000`:
  `waterfall_falling_white_new` (66, 33.333, `TimeScale 3.4` from `waterfall_01.cfg`) = **7.48 s**;
  `waterfall_03_bttm` (`TimeScale 1`) = 2.2 s.

Clock consumer (`FUN_141cb49d0` / `0x141cb4bxx`):

```
if (instance->visible /*+0x27*/) {
    instance->age /*+0x58*/ = FUN_141cb48f0(now_ms /*+0x34*/ - instance->startTick /*+0x48*/, 1, instance);
    FUN_141cb52f0(instance, drawCall);          // age → emitter-matrix index
}
```

**VERIFIED** (`*(undefined4*)(param_1+0x58) = uVar14`, `corpus` line 143-145). `FUN_141cb52f0`:
`index = clamp((age − floorf(age)) * FrameCount, 0, FrameCount−1)` — **VERIFIED**, same
`ParticleAge × FrameCount` relation as the shader.

#### C10.6 Constant block; `T_Scales` × `MaxScale`

`FUN_141d985a0` (`FillParticleStructuredBuffers`, 954 instructions), per-config stride **0x130**
(`*param_3 * 0x130 + *(param_1+0x170)`):

```
entry->ParticleCount          (+0x10c) = (P+0x78 − P+0x70)/6      // ParticleCount
entry->ParticleFrameCount     (+0x11c) = *(uint*)(P+4)             // FrameCount
entry->ParticlePerInstanceScaleMax (+0x120) = *(float*)(P+0x10)    // MaxScale
entry->ParticleCenter         (+0x100) = *(vec3*)(P+0x14)
entry->ParticleExtents        (+0x110) = *(vec3*)(P+0x20)
entry->ParticleAge            (+0x74)  = *(float*)(instance+0x58)
entry->ParticleColor          (+0x60)  = instanceRGBA8/255 ⊗ cfg(Color.xyz, Alpha)
entry->ParticleScale          (+0x70)  = instance scale (cfg ORIENTATION_TRANSFORM Scale)
entry->ParticleWindImpactPerFrame (+0x78) = FrameCount·FrameTime·TimeScale·timeScaleMul / FrameCount · WindImpact · min(2, x)
```

**VERIFIED** (`+0x120` reads `uVar5+0x10`; `+0x11c` reads `uVar5+4`; `+0x74` reads `alStackX_10[0]+0x58`).
Stride and offsets match `ParticlePerConfigDataCB` (`constants_particle.fxh:23-35`) if
`PARTICLE_MAX_MATERIAL_COUNT = 8` (crops 0x00..0x80, params 0x80..0x100, Center 0x100, …MaxScale 0x120,
pad 0x124) — **VERIFIED** by params base `pfVar22[0x1e] = lVar21 + 8 + 0x78 = +0x80`.

`functions_particle.fxh:638-651`:

```hlsl
float4 scaleSample = SAMPLETEXTURE2D_LOD(cParticleScaleTex, cLinearWrapSampler, tickCoords, 0);
scale = scaleSample.xyz;
scale *= cParticlePerConfigData[...].ParticlePerInstanceScaleMax;   // <-- MaxScale
materialID = scaleSample.w * 256.0;
```

**VERIFIED** twice (CPU fill + shader). `worldSize = (T_Scales/255) · MaxScale · emitterScale`,
`emitterScale = cParticlePerConfig[..].ParticleScale · aliveFac` (`functions_particle.fxh:234-243`), also
folded into view-aligned offset (`:372-378`).

#### C10.7 Replay rule (engine order)

```
# --- once per .rdp (FUN_141edac80 + stage readers) -------------------------------
P.FrameCount, P.FrameTime(ms), P.MaxScale, P.Center, P.Extents, P.Looped
P.Materials[i] = { crop(u0,v0,du,dv), ViewAligned, Additive, LineType, ColorBoost=pow(b·0.07,2.1)+1 }
P.Particle[j] = { start, end, material }                      # P_Starts/P_Ends/P_Materials
built textures, width = FrameCount, height = ParticleCount:
  for j, for c in 0..FrameCount-1:                            # every column is written
     inLife = start<=end ? start<=c<=end : (c>=start or c<=end)
     k      = (c - start) mod FrameCount
     posTex [c,j] = float4(track.xyz[k] / 32767 * 0.5 + 0.5, 1)       # R10G10B10A2
     rotTex [c,j] = float4(q.xyz, q.w) * 0.5 + 0.5                    # R8G8B8A8, see §4
     sclTex [c,j] = float4(track.xyz[k]/255, material/256)            # R8G8B8A8
     colTex [c,j] = inLife ? track.rgba[k]/255 : (0,0,0,0)            # R8G8B8A8
  bornTex1D[j] = (start_frame/255, stagger_j/255, min(lifetime,255)/255, 1)

# --- once per frame, per emitter instance --------------------------------------
loop      = FrameCount * FrameTime_ms * TimeScale * timeScaleMul      # ms
age       = (now_ms - startTick) / loop
if (Looped) age += ((ptr & 0xfff) % 37) / 37                           # per-instance desync
if (Looped) age = frac(age)                                            # else it runs past 1 once
ParticleAge = age

# --- per particle (particle.fx vsParticle/psParticle) --------------------------
uv.x = age (+0.5/FrameCount texel), wrap-sampled        # sub-frame linear interpolation
uv.y = (particleID + 0.5) / ParticleCount
uv.x += -(1/FrameCount) * (1 - bornTex.g)               # "interpolate with last tick"
posOS   = ParticleCenter + (tex2D(posTex,uv).xyz*2-1) * ParticleExtents
q       = tex2D(rotTex,uv)*2-1                          # (x,y,z,w)
scale   = tex2D(sclTex,uv).xyz * MaxScale ; mat = round(w*256)
colour  = tex2D(colTex,uv) * ParticleColor
if (colour.a < 0.02) positionWS = 0                      # degenerate triangle
offsetOS = RotateWithQuaternion(cornerOS, q) * scale
if (ViewAligned) offsetWS = (offsetOS.x, offsetOS.z, 0) in view space
else             offsetWS = offsetOS in emitter/object space
ws      = emitterMatrix * (posOS + offsetWS)  (+ wind, 0 for these streams)
alpha  *= saturate(8·dot(quadNormal,camDir)²)  when not ViewAligned
out     = colour * texture(atlas crop) ; clip(a − 0.002)
```

(`§4` in the block = C11.1.) Shader addresses: `particle.fx:114-130` (`GetTexCoordsForParticleAtAge`,
`FetchPositionData`, `FetchRotationData`, `FetchColorData`, `FetchScaleDataAndMaterialID`),
`functions_particle.fxh:439-489` (uv), `:594-651` (fetch), `:341-435` (offset + quaternion),
`particle.fx:206-233` (cull, depth bias), `:817-966` (pixel shader).

#### C10.8 Technique selection

`FUN_141cb6f40` builds a define list and calls `FindTechniqueSetByName(engine,
&this->techniqueSet[mode + 0x12], "data/shaders/fx/particle.fx", &defines, …)` (`0x141cb756b`:
`FUN_140051850(&name, &UNK_1451eb420)` = `particle.fx` path, immediately followed). **VERIFIED** (string
`0x1451eb420`).

| condition (2nd/3rd arg of the `FUN_141cf…` push) | define |
|---|---|
| any material with `+0x58 == 1` and ViewAligned (`+0x11`), or `mode == 0` | `PARTICLE_ADDITIVE` (`0x1451eb2c0`) |
| `P.SelfOcclusion` (`P+0x41`), not additive, `mode ∉ {3,6}` | `PARTICLE_ENABLE_SELF_OCCLUSION` (`0x1451eb308`) |
| `cfg.ReceiveShadows` (`+0xd0`), not additive, `mode ∉ {3,6}` | `PARTICLE_USE_SHADOWMAP` (`0x1451eb368`) |
| `mode == 3` | `PARTICLE_REFRACTIVE` (`0x1451eb3a8`) |
| `P.Lighting` (`P+0x40`), not additive, `mode != 3` | `PARTICLE_ENABLE_LIGHTING` (`0x1451eb338`) |
| `mode == 2` | `PARTICLE_MESH_PARTICLE` (`0x1451eb390`) |
| `mode == 4` / `5` / `6` | `PARTICLE_MARCHING_VOLUME_LINE` / `PARTICLE_STATIC_VOLUME_LINE` / `PARTICLE_WAVE_PARTICLE` (`0x1451eb400/3d0/458`) |

**VERIFIED** strings and flags; `mode` naming (0 additive, 1 alpha, …) **INFERRED**.

#### C10.9 What a waterfall gets

Shipped `waterfall_*.rdp` (10 files in `data/graphics/effects/particles/water/waterfall/`, all 20 in the
install):

```
Additive = 0 for every material in all 10 files      (VA = ViewAligned = 1 in all)
Lighting = 1 in 6 of 10, 0 in 4 ;  SelfOcclusion = 1 in 4 of 10 ;  DoSort = 0 in 10/10 ; Looped = 1
```

`waterfall_01.cfg` emitters: `ReceiveShadows 1`, `SoftParticlesEnabled 1`, `EarlyPass 0`,
`IsEmitterBound 1`, `UseDepthBias 0`, `DarkenAtNight 1`, `Color 3,3,3`, `Alpha 1`, `TimeScale 3.4`
(falling sheet) / `1.0` (rest), `FadeTime 3.0`, `TimeSlice 4`, `TextureAtlas` empty. **OBSERVED**.

→ mode 1 (alpha), `PARTICLE_ENABLE_LIGHTING` (+ `SELF_OCCLUSION` / `SHADOWMAP` where set), technique
**`ParticleDefault`**, pass `p0`:

```
renderstateblock sbParticleAlpha {  ZEnable = TRUE;  CullMode = NONE;
                                    ZWriteEnable = FALSE;  STANDARD_ALPHA_BLEND_STATES; }
```

(`particle.fx:1126-1132`), targets `RTT_DEFAULT` + `RTT_REFLECTION` (`:1180-1216`), `Topology = TriList`,
`VertexLayout = P2f`. **VERIFIED**.

#### C10.10 Pass and its place

`FUN_141c389b0` (515 instructions) = pass **registration**: straight run of
`FUN_141c3d9f0(passList, listIndex, ioId, callback, "Name")` (names `0x1451e3xxx`).
`"Particles After Transparent"` at `0x141c390e9` (`FUN_141c3d9f0(param_1, 6, 10, &UNK_141c39790,
UNK_1451e3c30)`) — **VERIFIED**.

List 6 order (`0x141c39700` region): `Transparent Physics` → `Transparent Light Volumes` →
**`Bind ReadOnly Depth`** → `Render Water Effects` → `Transparent Environment` →
**`Particles After Transparent`** → `Unbind ReadOnly Depth` → `Ghost Transparent` → `Misc (Arrows etc.)` →
`Transparent Debug` → `Transparent Physics`(0x12) → `BorderLine` → `Undiscovered` →
`CloudLayer, Rain & Snow etc.` → `Light Lens-Flares`. **OBSERVED** (`inventory/strings.tsv`). 3rd argument
= IO/definition id, not ordering key — **INFERRED** (repeats `0xc` twice); `Bind ReadOnly Depth` brackets
the particle pass (what soft particles need).

`EarlyPass 0` → not in `Early Particles` (`0x1451e40a0`, list 5) — **VERIFIED** value, **INFERRED** mapping.

#### C10.11 Frame evidence for the draw

| fact | value | evidence |
|---|---|---|
| draw call | `DrawIndexedInstanced(indices = 6, instances = ParticleCount)` | all 487 particle draws, `anno1800_frame100367.rdc.draws.jsonl` |
| colour target | `2D Render Target 616` = 3840×2160 `R16G16B16A16_FLOAT`, `Texture2DMS` (MSAA, 2×) | `resources.json` |
| depth target | `2D Depth Target 617` = 3840×2160 `D32S8_TYPELESS` as `cReadOnlyDepthBuffer` | same |
| vertex resources | `cParticleBornTex`, `cParticleColorTex`, `cParticlePositionTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleMovieTex`, `cbParticleOffsets`, `cbParticleNonEmitterBound`, `cbParticleSortingIndices`, `cParticlePerConfig`, `cParticlePerConfigData`, `cParticlePerDrawCall` | event 19400 |
| pixel resources | `cParticleMaterialTex` (**1024×1024 BC3** atlas) or `cParticleMovieTex` (**9728×256 BC7**, 9 mips), `cReadOnlyDepthBuffer`, `cShadowMap`, `cShadowInformation` | events 19409 / 19400 |
| atlas vs filmstrip | physical streams name `effects_particle_atlas_01.psd` (→ 1024² BC3); `data/graphics/effects/animated/waterfall_01.rdm` + `waterfall_diff_0…4.dds` = movie form; draw with `cParticleMaterialTex = ResourceId::0` and real `cParticleMovieTex` proves `waterfall_01.rdm` uses the movie branch | `find *waterfall*`, draws 19400 vs 19409 |

`cShadowMap`/`cShadowInformation` consistent with `PARTICLE_USE_SHADOWMAP` (`ReceiveShadows 1`).
`cParticleNonEmitterBound` bound although `IsEmitterBound 1`; branch chosen at runtime by `ParticleFlags`
bit 1 (`functions_particle.fxh:10-14`) — C14.3 item 5.

#### C10.12 Evidence index

| address | what |
|---|---|
| `0x141edac80` | `.rdp`/`.rdm` reader: header fields, `RDM` magic, dispatch to 3 stage readers |
| `0x141edc370` | atlas texture + material records (`TexturePath`, `cropUVWH`, `Additive`, …) |
| `0x141ede250` | `ParticleCount` + `P_Starts`/`P_Ends`/`P_Materials` → 6-byte records |
| `0x141edb0f0` | `T_*` lookup + 5 texture creations, `FrameCount × ParticleCount` |
| `0x141edb4b0` | position texture (`1/32767`, `·0.5+0.5`, column = frame) |
| `0x141edba50` | rotation texture (half-angles `byte·π/255`, quaternion, hemisphere flip) |
| `0x141edbe70` | scale texture (`/255`, `w = material/256`) |
| `0x141edc110` | colour texture (`0` outside life) |
| `0x141ede840` | born texture (`Texture1D`, `(start frame, stagger, lifetime, 1)`) |
| `0x141ede090` | material record constructor (thunk to `0x14f9c75a0`): `ColorBoost = pow(b·0.07, 2.1)+1`, movie/static texture trio, `record+0x30` movie-speed sentinel `-1.0` |
| `0x141d985a0` | `FillParticleStructuredBuffers`: per-material `crops` fill (`-1.0` sentinel, `width / height`, `-hasMotion`, `-multiplier`), atlas one-texel inset; cbuffer 0x130 stride, `MaxScale` at `+0x120` |
| `0x141e80df0` / `0x141e80f90` | loader: archive bytes → `FUN_141edac80`, loaded/failed flags |
| `0x141eda5e0` | mesh-particle VB/IB (`ParticleMeshVB/IB`), only `PARTICLE_MESH_PARTICLE` |
| `0x141cb48f0` | age formula (FrameCount · FrameTime · TimeScale · mul, +1/37 desync, wrap) |
| `0x141cb49d0` | per-instance update: `instance+0x58` = age, calls `141cb52f0`; 1200/1500 ms fades |
| `0x141cb52f0` | age → emitter-history index `frac(age)·FrameCount` |
| `0x141cb6070` | `.cfg` `PARTICLE` reader (17 keys + 2 transformers) |
| `0x141cb6f40` | define selection, `FindTechniqueSetByName(… "data/shaders/fx/particle.fx")` |
| `0x141d96c80` | particle renderer prepare: 4 instance lists → `FillParticleStructuredBuffers` |
| `0x141c389b0` | pass registration; `Particles After Transparent` at `0x141c390e9` |
| `0x141cef030` | `ReadVectorProperty`: components by name `x,y,z,w` (`0x1450509b8/bc/…/a00/9fc`) |
| `0x14550d434` | `1/32767` |
| `0x14550dc44` / `0x14550de68` / `0x14550d700` / `0x14550e1b0` | `2π` / `255` / `0.5` / `−1` (rotation) |
| `0x400ccccd` | `ColorBoost` exponent 2.1 |
| shipped | `data/shaders/fx/particle.fx`, `include/functions_particle.fxh`, `include/constants_particle.fxh`, `include/functions.fxh` (`RotateWithQuaternion`) |
| frame | `anno1800_frame100367.rdc.{draws,resources}.jsonl/json` — 487 particle draws, sizes, formats |

---

### C11. Waterfalls: effect parameters

#### C11.1 `T_Rotations` (3 bytes/sample)

`FUN_141edba50`, `0x141edbb06 … 0x141edbc3x`:

```
141edbb06  MOVSS XMM1,[0x14550dc44]      ; 6.2831855 = 2π
141edbb0e  MOVSS XMM2,[0x14550de68]      ; 255.0
141edbb16  MOVSS XMM12,[0x14550d700]     ; 0.5
141edbb1f  MOVSS XMM13,[0x14550e1b0]     ; -1.0   (the hemisphere flip)
141edbba1  MOVZX EAX,byte [track+0]      ; byte 0
141edbba9  CVTSI2SS XMM9,EAX
141edbbae  MULSS XMM9,XMM1               ; * 2π
141edbbb3  DIVSS XMM9,XMM2               ; / 255
141edbbe4  MULSS XMM9,XMM12              ; * 0.5      -> half-angle h0 = byte0·π/255
141edbbed  CALL 0x144999cf0              ; cosf
141edbbf6..141edbc10                     ; same for byte 1 (h1) and byte 2 (h2)
141edbc1c  CALL 0x14499aa00   (×3)        ; sinf
```

Each byte = half-angle `h = byte · π / 255`; full rotation `2h = byte·2π/255` (one byte = one turn, steps
360/255 ≈ 1.41°). **VERIFIED**.

Components (`fVar22, fVar21, fVar26, fVar18` = texel `.r, .g, .b, .a`):

```
qx = s2·s1·c0 − c2·c1·s0
qy = s2·c1·s0 − s1·c2·c0
qz = −c1·s2·c0 − s1·c2·s0
qw = s2·s1·s0 + c2·c1·c0        (si = sin hi, ci = cos hi, i = byte index)
```

Brute force of 3! axis assignments × 2³ sign patterns × 3! product orders (`sympy`): **exactly one**
solution:

```
byte 0 -> X axis, byte 1 -> Y axis, byte 2 -> Z axis, all three angles negated,
q = qY(−2h1) · qZ(−2h2) · qX(−2h0)          (Hamilton product; X applied first, then Z, then Y)
```

**VERIFIED** (formula, order; identification = exhaustive algebra result).

* CPU: `texel = (qx,qy,qz,qw) · 0.5 + 0.5`, packed via format vtable slot `+0xb0`
  (`CALL qword ptr [RAX+0xb0]` at `0x141edbd51`) → `R8G8B8A8_UNORM` (**OBSERVED** in capture).
* Shader: `FetchRotationData` → `rotation = sample*2 − 1` (`functions_particle.fxh:615-624`), then
  `RotateWithQuaternion(p, q)` = `p + 2·cross(q.xyz, cross(q.xyz,p) + q.w·p)`
  (`data/shaders/include/functions.fxh`, `:298`) → float4 order **(x, y, z, w)**.
* Hemisphere continuity: `141edbcxx: if (uVar14 != 0 && fVar22·prev.x + fVar21·prev.y + fVar26·prev.z < 0)
  { all *= -1 }`. **VERIFIED**. Needed because the shader linearly interpolates (`cLinearWrapSampler`)
  between frames.
* Port: quaternion not normalised → interpolated as 4 channels; (a) reproduce 8-bit quantisation + linear
  lerp (what the game does), or (b) slerp — slightly different.

#### C11.2 `T_Occlusion` — never read by the engine

* String `T_Occlusion` **absent** from `Anno1800.exe`: raw ASCII/UTF-16 scan (`inventory/strings.tsv`,
  110,261 strings) no hit; reader table and no other function reference it (`find T_Occlusion` → 0).
* Self-occlusion computed analytically in VS (`functions_particle.fxh:312-337`):
  `saturate(dot(normalize((centerWS−posWS)/|extentsWS|), cLgtDirection)·(−0.5)+0.5) ·
  SELF_OCCLUSION_INFLUENCE(=1.0)`.

**VERIFIED** (absence scan: every ASCII/UTF-16 string in every section; only particle-data lookups are the
30 names). Exporter output with no consumer — delivery class 1 ("reader never reads the resource").

#### C11.3 `MaxSH` — read, no consumer found

`ReadVectorProperty(parser, "MaxSH", P+0x44)` — 4 floats; `ReadVectorProperty` `0x141cef030` maps by
member name: `"w"` → `+0xc`, `"x"` → `+0`, `"y"` → `+4`, `"z"` → `+8`; name pointers `0x1450509b8 "x"`,
`0x1450509bc "y"`, `0x145050a00 "z"`, `0x1450509fc "w"` — **VERIFIED**. `+0x44` copied (binary arm stores
16 bytes), **no reader of `P+0x44`** in the particle renderer (`FillParticleStructuredBuffers` copies
`+0x14`, `+0x20`, `+4`, `+0x10`, nothing at `+0x44`; `constants_particle.fxh` has no SH field).
**UNKNOWN** — scans: full `FillParticleStructuredBuffers` body (`0x141d985a0..0x141d996e2`, every store),
five builders, whole `constants_particle.fxh`. May feed scattering/ambient outside the particle renderer.

#### C11.4 `cropUVWH` = `(u0, v0, du, dv)` with one-texel inset

* `ReadVectorProperty(parser, "cropUVWH", …)` → slots `(x, y, z, w)`; material record's first float4
  (`crops[i] ← material[i]+0x00 … +0x10`).
* Shader: `cropCoords = crops.rg + uv * crops.ba` (`particle.fx:842`, `:975`, `:1083`) → `u = u0 + uv.x·du`,
  `v = v0 + uv.y·dv`.
* Pairing: load-time adjustment divides even slots by atlas width, odd by height:
  `crops.x += 1/w; crops.y += 1/h; crops.z -= 2/w; crops.w -= 2/h` (`141d97a5x` region,
  `fVar32 = 1/(uint)(*(uint*)(tex+0xac)&0xffff)`, `fVar27 = 1/(uint)(*(uint*)(tex+0xac)>>0x10)`).

**VERIFIED**: `u0 = <x>`, `v0 = <y>`, `du = <z>`, `dv = <w>`. `waterfall_falling_white.rdp`
`<x>0.879883 <y>0.253906 <z>0.113281 <w>0.117188` → u 0.880…0.993, v 0.254…0.371.
(**Supersedes** data doc C14.4 item 7: "kept in document order `w,x,y,z`, origin not established".)

* Inset applies when material has **no movie texture** (`record+0x18 == 0`, movie speed
  `record+0x30 == −1.0`) and the atlas exists (`FUN_141ede090` sets `record+0x11 = 0` in movie branch).
  **VERIFIED** condition; movie-vs-static record semantics **INFERRED** from `FUN_141ede090`'s branches
  (`param_3+0x18` → `record[3]` movie texture, else `param_3+0x78` → `record[7]` static).
* Movie particle uses `crops` as `(speedFactor, movieFrameCount, −hasMotionTex, −motionMultiplier)`
  (`functions_particle.fxh:80-99`). **VERIFIED** (shader).

#### C11.5 Movie form — CPU fill (settled 2026-11-14)

Material with `MovieFPS` = **movie particle**: samples animated filmstrip (`MovieTexPath`). Fill in
`FUN_141d985a0` per-material loop; producer `FUN_14f9c75a0`:

```
fVar27 = record[+0x30]                       // movie speed: -1.0 when the .rdp has no <MovieFPS>
if (fVar27 == -1.0) {                        // atlas material
    crops = record[+0x00..0x10]              // cropUVWH
    if (record[+0x18] == 0 && atlas != 0)    // no movie texture, atlas present
        crops += (+1/w, +1/h, -2/w, -2/h)    // the one-texel inset of §5.3
} else {                                     // movie material
    tex    = record[+0x38]
    aspect = (uint)*(ushort*)(tex+0xac) / (uint)*(ushort*)(tex+0xae)   // width / height, integer
    crops  = ( fVar27 / aspect, aspect, record[+0x48] ? -1 : 0, -max(0, record[+0x34]) )
}
```

**VERIFIED** (instruction level, `ghproj_water_fall`): `+0xac/+0xae` width/height; integer division
(`CVTTSS2SI`-free, zero-extended `ushort`s); `+0x48` motion texture; `+0x34` Houdini motion multiplier.
`FUN_14f9c75a0` leaves `+0x34`, `+0x48` zero in movie branch; **no shipped waterfall `.rdp` carries a
motion key** (material attribute table has only `MovieFPS` at `0x14520e120`, `MovieTexPath` at
`0x14520e0c0`) → `crops.z = 0`, `crops.w = 0` for every waterfall movie material.

* `movieFrameCount = floor(filmstripWidth / filmstripHeight)` (square frames):
  `effects_particle_water_02_anim_0.dds` 3328×256 = **13** frames; `effects_particle_water_05_anim_0.dds`
  9728×256 = **38** (both BC7, 9 mips, DDS headers).
* `movieSpeed = MovieFPS / movieFrameCount`. **All six shipped waterfall documents declare `MovieFPS 0`**
  = "play once over the particle's life" (`particle.fx:280-297`):
  `currentFrameAge = (ParticleAge·FrameCount − born) mod FrameCount` (`functions_particle.fxh:282-308`,
  `born`/`lifespan` from born row), `movieAge = currentFrameAge/lifespan`, then
  `ScaleAgeToForbidWrapping` (`:493-505`).
* UVs built in **VS** (`particle.fx:314-345`): half texel into frame, quad spans `(tile − texel)`,
  `TexCoord.z` = sub-frame lerp; PS blends frame and right neighbour in premultiplied alpha
  (`functions_particle.fxh:103-183`).
* Detection `all(crops.zw <= 0)` (`:80-99`); static crop has `dv > 0`; identity crop `(1,0,0,1)` not a
  movie (`w` 1).

(**Supersedes** C14.3 item 7's "frame-index rule `movieAge` from `cTimer.x·speed` + `particleID·0.27`, read
from `particle.fx:271-346`, not traced through C++" for the `MovieFPS 0` case.)

#### C11.6 Exe vs `maindata`: field-by-field

| `.rdp` field | engine | our reader (`WaterfallEffect.cs`) | verdict |
|---|---|---|---|
| `FrameCount` | `P+4`; texture width, span modulus, `PARTICLE_MAX_FRAME_COUNT ≤ 256` | read | **agree** |
| `FrameTime` | `P+8`, **ms**, divides loop | read, unit UNKNOWN | **unit now known: ms** |
| `MaxScale` | `P+0x10` → `ParticlePerInstanceScaleMax`, **multiplies scale texel** | read, not multiplied | **meaning now known** |
| `Looped` | `P+0xc` → wrap + per-instance desync | read | agree |
| `SelfOcclusion` | `P+0x41` → `PARTICLE_ENABLE_SELF_OCCLUSION` | read | agree |
| `Lighting` | `P+0x40` → `PARTICLE_ENABLE_LIGHTING` | read | agree |
| `DoSort` | `P+0xd` → `ParticleFlags` bit 2 → `cSortedParticleIndices` | read | agree |
| `Invincible` | `P+0xe` (no consumer found) | read | **no consumer** (UNKNOWN) |
| `MaxSH` | `P+0x44`, 4 floats, no consumer | UNKNOWN | **still UNKNOWN** |
| `Center`/`Extents` | `P+0x14`/`P+0x20` → cbuffer, `pos = Center + (2v−1)·Extents` | same | **agree, exact** |
| `TexturePath` | material texture via `FUN_141ebc9f0` | read | agree |
| `Materials/Material/ViewAligned` | `record+0x10` → `ParticleMaterialParams.x` | read | agree |
| `…/ColorBoost` | `record+0x54` = **`pow(byte·0.07, 2.1) + 1`** | read as int | **formula known** (`FUN_141ede090`, `PowFloat32`, `0x400ccccd` = 2.1); shipped 0 → factor 1.0 |
| `…/Additive` | `record+0x58` → `PARTICLE_ADDITIVE` + sbParticleAdditive | read | agree |
| `…/LineType`,`LineLength`,`LineTiling` | `record+0x5c` = `LineLength·0.0625` when additive, `+0x60` = tiling → volume-line defines | read | **partly**: stepsize `LineLength/16`; matters only for `mode 4/5` |
| `…/cropUVWH` | `(u0,v0,du,dv)` = `(x,y,z,w)` + inset | UNKNOWN order | **now known** |
| `…/MovieFPS`, `MovieTexPath` | `crops` = `(speed, frames, −hasMotion, −mult)` | read | **meaning known** |
| `…/Refractive`, `WaveParticle` | mode 3 / mode 6 | read | agree (by name) |
| `P_Starts`/`P_Ends` | lifetime `((end−start) mod FrameCount)+1`, row fill + span test | same | **agree** |
| `P_Materials` | → `scaleTex.w = material/256`, `bornTex.r` | same | agree (note: `bornTex.r` = start frame per 2026-11-14, C10.3) |
| `TotalTickCount` | length check (`n×6`, `n×3`, `n×3`, `n×4`) | same | **agree** |
| `T_Positions` | `raw/32767·0.5+0.5` → `R10G10B10A2` | `raw/32767` | **agree** (GPU precision 10 bit) |
| `T_Rotations` | 3 half-angles → quaternion → RGBA8 | UNKNOWN | **now known** |
| `T_Scales` | `/255 · MaxScale`, `w` = material | `/255`, unmultiplied | **now known** |
| `T_Colors` | RGBA8, 0 outside life | same | agree |
| `T_Occlusion` | **never read** | parsed, UNKNOWN | **class 1: no consumer** |

`.cfg` `PARTICLE` reader `FUN_141cb6070`: `Name`(+0x48), `FileName`(+0x68), `TimeScale`(+0xcc),
`WindImpact`(+0xdc), `ReceiveShadows`(+0xd0), `SoftParticlesEnabled`(+0xd1), `EarlyPass`(+0xd2),
`IsEmitterBound`(+0xd3), `UseDepthBias`(+0xd4), **`UseVeryHighDepthBias`(+0xd5)**,
`AdaptTerrainHeight`(+0xd6), `DelayFadeOut`(+0xd7), `AlwaysVisible`(+0xd8), `DarkenAtNight`(+0xd9),
`Color`(+0xe0), `Alpha`(+0xec), `TextureAtlas`(+0xf0), transformers `ORIENTATION_TRANSFORM` +0x18,
`DAYNIGHT_TRANSFORM` +0x30. **VERIFIED**. Key the reader missed (2026-11-13): **`UseVeryHighDepthBias`** →
`ParticleFlags` bit 6 → 18-unit depth bias, `particle.fx:218` (now read, C12).

---

### C12. Waterfalls: port plan and viewer implementation

`M` = mandatory for first correct frame, `O` = optional.

| # | input | source | class |
|---|---|---|---|
| 1 | `FrameCount`, `FrameTime` (ms), `Looped`, `MaxScale`, `Center`, `Extents`, `SelfOcclusion`, `Lighting`, `DoSort` | `.rdp` (`WaterfallParticleSystem`) | **M** |
| 2 | per particle `start`, `end`, `material`, lifetime `((end−start) mod FrameCount)+1` | same | **M** |
| 3 | 4 `T_` tracks, raw | same | **M** |
| 4 | 5 textures `width = FrameCount`, `height = ParticleCount`, C10.7 loop (pos `R10G10B10A2`, rot/scale/colour `R8G8B8A8`, point+linear-wrap) or direct lookup `k = (c − start) mod FrameCount` | derive from 3 | **M** |
| 5 | born `(start frame/255, stagger/255, lifetime/255, 1)`; `stagger = j/N`, `N` = particles born that frame, `j` order | derive from 2 (`FUN_141ede840`) | **M** exact parity, **O** visually |
| 6 | `cfg.TimeScale`, `Color`/`Alpha`, `IsEmitterBound`, `ReceiveShadows`, `UseDepthBias`, `UseVeryHighDepthBias`, `SoftParticlesEnabled`, `DarkenAtNight`, `EarlyPass`, `AdaptTerrainHeight`, `AlwaysVisible`, `DelayFadeOut`, `TextureAtlas`, `ORIENTATION_TRANSFORM` `Position`/`Rotation`/`Scale`, `DAYNIGHT_TRANSFORM` `FadeTime`/`TimeSlice` | `.cfg` (`WaterfallEmitter`, **except `UseVeryHighDepthBias` — add it**; later added, see below) | **M** |
| 7 | clock `age = (now_ms − startTick)/loop`, `loop = FrameCount·FrameTime·TimeScale·timeScaleMul`, `+ ((seed%37)/37)` when Looped, `frac()` | engine rule C10.5 | **M** |
| 8 | per material `(u0,v0,du,dv)` = `cropUVWH` `(x,y,z,w)`, inset with atlas size, `ColorBoost = pow(byte·0.07, 2.1)+1`, `ViewAligned`, `Additive` | `.rdp` | **M** |
| 9 | atlas `effects_particle_atlas_01.psd` → existing `TexturePath`/`MovieTexPath` resolver (1024² BC3) | existing texture path | **M** |
| 10 | quad (`P2f`, 6 indices, `ParticleCount` instances), `positionOffsetPreOS = (x, 0, y)`, `uv = (0.5,0.5) + (x,−y)`, view-aligned when `ViewAligned` | `particle.fx:737-784` | **M** |
| 11 | `RotateWithQuaternion` + quaternion decode (C11.1) | C11.1 | **M** orientation; **O** flat sheet |
| 12 | blend: `ZEnable`, `CullMode NONE`, `ZWrite FALSE`, standard alpha (or additive) | `particle.fx:1103-1175` | **M** |
| 13 | soft-particle fade; shadow-map multiply; night darkening `1 − cDayNight.y·0.65·DarkenAtNight` | `particle.fx:896-926`, `functions_particle.fxh:655-696` | **O** |
| 14 | scattering extinction/inscattering | `ComputeScattering`, `particle.fx:257-259` | **O** |
| 15 | `T_Occlusion` | — | **do not use** |
| 16 | `MaxSH` | — | **UNKNOWN**, do not invent |

**Texture half (2026-11-13).** `src\IslandEditor.Viewer\Water\WaterfallTextures.cs`: width `FrameCount`,
height `ParticleCount`, column = frame, `(c - start) mod FrameCount`, colour/scale zeroed outside life,
born row `(material, j/N, lifetime, 255)` [**superseded 2026-11-14**: red lane = start frame, C10.3],
half-angle quaternion + hemisphere flip. Deviation: positions `R16G16B16A16_FLOAT` instead of
`R10G10B10A2_UNORM` (same 0..1, more precision; `texel*2-1` unchanged). Four tests in
`tests\IslandEditor.Tests\WaterfallTexturesTests.cs` (sizes, track round-trip, out-of-life zeroing,
identity/one-turn quaternion).

**Island resolution.** `src\IslandEditor.Viewer\Water\WaterfallScene.cs`: GUID → `assets.xml` → `.cfg` →
`.rdp`; applies placement (`Position`/`Direction`/`Scale`) and emitter `Offset`/`Rotation`/
`TransformScale`/`Colour`/`Alpha`/`TimeScale`; one texture set per distinct `.rdp`. `colony01_c_01`:

```
waterfalls 744 particle stream(s) over 3 effect(s) and 6 distinct .rdp, 48,394 particle(s),
           714 KiB of baked textures (one set per .rdp)
```

Prints `RO-WATERFALL waterfall.clock` (the one viewer rule).

**Draw.** `Passes/WaterfallPass.cs` + `Shaders/Waterfall.hlsl`: one `DrawInstanced(6, ParticleCount)` per
emitter, no vertex buffer, scene colour, depth test on / write off, alpha blend (`Additive 0`), after water
and transparent props. A/B `ISLAND_NO_WATERFALLS=1`: `colony01_c_01` at `--target 314,8,404 --distance 25`
changes **3,919 pixels** (0.86 %, one waterfall-shaped cell at 39 %).

**Movie form (2026-11-14) and two reporting defects.** Four of six shipped streams are movie particles and
were silently dropped: `waterfall_falling_white_bottom`, `waterfall_falling_white_bottom_new`,
`waterfall_hit_bottom_new`, `waterfall_hit_bottom_new_02` (no `<TexturePath>`; single material with
`MovieTexPath` + `MovieFPS`). Pass matched only `TexturePath`/cfg `TextureAtlas` → one deduplicated
`NOT FOUND (no TextureAtlas)` line, no draw. Now classified (`MovieFPS` present = movie), resolved via
`.psd → <stem>_0.dds`, filmstrip uploaded (`t5`), `t6` = `(MovieFPS/frames, frames, 0, 0)`, VS frame
selection + PS two-frame blend. `campaign_moderate_player01_01` (27 placed objects, 4 effects, 69 emitters,
6 distinct `.rdp`): **25 of 69** → **69 of 69** draws (`2 atlas + 4 filmstrip` texture sets, 5,830
particles). A/B, 1280x720, `--scene-time 100`:

```
frame MD5  before (movie streams skipped)  1ADAC74FE8313B7BCF201AC97CC42496
frame MD5  after                         53CB2A5BDBDB92E8D8D76CF376C3BF37   (71 pixels differ)
close-up --target 148,6,128 --distance 30:  atlas streams 71,672 px, movie streams 19,295 px
```

`ISLAND_NO_WATERFALL_MOVIES=1` reproduces the pre-change frame exactly.

* Draw line overstated the pass: printed `scene.Emitters.Count` (69 when 25 drew); now prints the pass's
  own count and atlas/filmstrip split. Born row corrected to start frame.
* `PropModels.cs` `RO-WATER water.waterfalls` still says "the viewer binds no particle/effect pass, so the
  falls are not drawn" (predates pass); run prints `Log.Info water.waterfalls.draw` (draw/stream/effect
  counts) next to it; correction is that file owner's.
* `NF-WATERFALL waterfall.texture` now names stream and reason instead of bare `(no TextureAtlas)`.

Three defects fixed from first frames: root signature had sampler + SRV table visible to PS only while VS
samples the tracks (PSO `E_INVALIDARG`, fallback to software rasteriser); billboard used `offsetOS.y`
where the quad's second axis is `offsetOS.z` (collapsed to a line); degenerate particle written with
`w = 0` (divide by zero, can cover frame).

Still approximate (by visual weight): age = scene clock (no spawn event); per-instance desync = stable
function of placement (engine: pointer hash); atlas-crop semantics applied but not compared against a
captured sprite. `ISLAND_WATERFALL_NODEPTH=1` separates depth rejection from missing draw.

**Depth bias: implemented; shipped data says off.** `particle.fx:215-226`: no rasteriser bias; vertex
moved 1 WU toward `cCamPosition` (18 with `UseVeryHighDepthBias`), only z re-projected. Viewer reads both
keys (`WaterfallEffect` → `WaterfallEmitter.UseDepthBias`/`UseVeryHighDepthBias` → `emitterFlags.z/.w`),
applies in `WaterfallVS`. No change on real data: **all six `.cfg` declare `UseDepthBias 0`**, none
declares `UseVeryHighDepthBias`; printed per island:

```
data/graphics/effects/animated/waterfall_01.cfg       <UseDepthBias>0</UseDepthBias> ×3
data/graphics/effects/water/waterfall_01.cfg          <UseDepthBias>0</UseDepthBias> ×5
data/graphics/effects/water/waterfall_01_bttm.cfg     ×3
data/graphics/effects/water/waterfall_02_bttm.cfg     ×1
data/graphics/effects/water/waterfall_03_bttm.cfg     ×2
data/dlc06/graphics/effects/water/waterfall_01_darker.cfg ×5
```

**Crops are per particle, not per stream.** `particle.fx:842` `cropCoords =
CropUVWH[MaterialIndex].rg + TexCoord.xy * CropUVWH[MaterialIndex].ba`, `MaterialIndex` from scale `w`;
`waterfall_falling_white_new.rdp` has four materials, particles name 0-3. Uploaded per stream as 1 x N
`R32G32B32A32_FLOAT` row (t6), loaded by the particle's material index; earlier "first particle's material"
shortcut wrong. Cells: `waterfall_falling_white_new` = (0.88, 0.254, 0.113, 0.117) for all four;
`waterfall_bottom_vapor` = (0, 0.126, 0.123, 0.123).

Structured buffer does **not** work: descriptor with `StructureByteStride = 16` on a resource created
without stride → every read zero; 16 as *Alignment* → `E_INVALIDARG` (D3D12 buffer alignment 0 or 64 KiB).
`Texture2D.Load(int3(materialIndex, 0, 0))` used.

Porting traps:

* **row filled for every column**, sample index wraps (`(c − start) mod FrameCount`); writing only the
  alive span → sheet pops in;
* phase **sub-frame interpolated** (linear filter on column axis; hence the hemisphere flip).

---

### C13. What the renderer draws, and what is omitted

| family | read | drawn |
|---|---|---|
| sea surface (`WaterColorShallow/Deep`, `ViewDepth`) | 301/301 | one sea-level quad, widened from island footprint to camera view range (viewer rule; engine ocean unbounded) |
| `WaterInfos` | 301/301 | `cWaterInfoMap` (t40) — `.r`, `.b` consumed; `.g`/`.a` by foam/surf terms (`OCEAN.md` §8.4) |
| `WaterFlow` | 301/301 | **not uploaded**; river pass uses cluster flow map; `RO-WATER water.flowgrid` |
| river/lake/coastline splines | 911 paths (536 + 6 + 369) | rivers + lakes drawn; **coastlines not drawn** |
| waterfall visual effect objects | 100 islands, 3,113 objects | `.rdp` particle streams (`EFFECTS.md`, C12); 1,652 audio spots sound-only (`RO-AUDIO`) |

Each undrawn family printed as `RO-WATER` `RenderOmission` with count. Before the fix: splines read, viewer
silent ("Read here so the scene carries it; the pass that draws it is a renderer concern"); **0 of 602
island logs** of the 2026-11-11 gate had `RO-WATER` (`moderate_l_01_river_01`'s only `WATER` line was
waterfalls). Fix: `Log.Omission("RO-WATER", "water.splines", …)` (bare print does not reach run summary),
after scene load, **before** the `--no-props` branch. Output:

```
water    splines: 5 river(s), 0 lake(s), 3 coastline(s), 122 Bezier knot(s)
RenderOmission  water: 5 river(s), 0 lake(s) and 3 coastline(s) — 122 Bezier knot(s) — are read from
the island document, but no pass draws a placed water spline; …
```

Verified: that island 5/0/3 over 122 knots; `scenario03_s_02` (6 non-water Bezier paths) prints nothing.
**165 of 301 islands** (114 river + 159 coastline + 6 lake, overlapping) carry `RO-WATER` → baseline
rebuilt (`python -I tools/omission_baseline.py build`) before comparisons.

---

### C14. Open items

#### C14.1 Inland (INLAND §9)

Captures on disk from two regions (`frame12456` → `Colony_02`; `frame100367`/`frame125265` →
`south_america_caribic_01`, identified by colour). Water rebuilt per region (`DATA.md` §1), not per island.

| # | region | document | state |
|---:|---|---|---|
| 1 | `dlc06` / `scenario02` | `Colony_02` — confirmed (sRGB→linear deep within 0.0042) | **captured** (`frame12456`, all 403 actions) |
| 2 | base `data` pool | `Moderate_01` — confirmed live (`profileDelta 0.000000`) | **live row recorded** (`water-live-1800.csv`, 2026-11-12T05:31Z) |
| 3 | `dlc01` warm | `Moderate_01_warm` deep `0.0870 0.2464 0.4203` | needed (live read enough) |
| 4 | `dlc03` | `DLC03_01` deep `0.0902 0.1569 0.2235`, `ViewDepth 6.2` | needed (live read enough) |
| 5 | `dlc12` / `eoy21` / `scenario04` | `south_america_caribic_01` — confirmed (0.0038 deep / 0.0066 shallow) | **captured** (`frame100367`) |

RenderDoc route **blocked as measured 2026-11-11 23:29**: `renderdoccmd capture` on `Anno1800.exe`
"finishes" in 2.4 s (exe hands off to launcher); launching through Steam works; `renderdoc.dll` +
`engine.ini` (`RenderEngine.LoadRenderDocDLL = true`) **absent** (no `renderdoc.dll` in `Bin\Win64`, no
`engine.ini`). Works without RenderDoc: read-only live read of `CAmbientSettings`
(`tools\annore\live_read.py`):

```
CAmbientSettings 0x…   doc no shipped match
  wave amp 0.5 chop 1 size 850 damping 0.3 seed 13 viewdepth 12
  +0xB54 deep    ( 0.020000, 0.050000, 0.080000)     <- menu default, not a region
  +0xB60 shallow ( 0.000000, 0.770000, 0.820000)
```

`data\collect-live-water.py`: one CSV row per call (document, deep, shallow, `ViewDepth`, waves, light, pid,
time); five profiles collectable without capture, one save at a time; engine's value, not document's.
Capture still the only route to FFT/pass constants. Closing check: capture `cbWater` deep/shallow must
equal the live row, else region assumed wrongly.

Open (INLAND §9 text): **lake rule** (needs a capture showing a lake — **superseded**, CONFIRMED
2026-11-15, C5.1), **coastlines** (needs a template with a coastline mesh; none found), **island
`WaterFlow` lane** (upload of the grid `cWaterInfoMap` already uses).

#### C14.2 Cluster flow map (RIVER-FLOW-MAP §10 / INLAND §5.7)

1. Whole-map comparison vs dumped 251 × 477 texture (13k texels); dump not in repo.
2. Per-cluster split, if the renderer needs the game's texture count.
3. `EncodeHeightTexBlock`: game samples BC5 session height texture, repo the island `CoarseHeightMap`;
   five pinned texels agree, channel B most likely to differ elsewhere.
4. Engine default for a river point without `u0` and a river without `RenderOrder`.
5. Lake rule (needs a capture showing a lake) — **superseded** by C5.1 (2026-11-15).

Plus (C7): who fills the water manager's three page lists (UNKNOWN); `InlandWaterVertex` 46 B vs 28/36 B
stride mismatch; animation frame diff not done.

#### C14.3 Waterfall engine (ENGINE-WATERFALLS §9)

1. **`MaxSH` consumer**: `P+0x44` written (`ReadVectorProperty`), copied in binary arm; no load of
   `P+0x44` in `FillParticleStructuredBuffers` (`0x141d985a0..0x141d996e2`, all 954 instructions
   decompiled, grepped for `0x44`), five builders, `constants_particle.fxh` / `particle.fx`. Not proof of
   absence outside the particle renderer.
2. **`Invincible` consumer**: read to `P+0xe`; not read by `FillParticleStructuredBuffers`, builders or
   `FUN_141cb6f40`. Most likely game-side (culling/LOD).
3. **Position stream out-of-life columns**: colour writes 0, scale zero vector (VERIFIED); position builder
   (`0x141edb5c0..0x141edb690`) two nested range tests unresolved. Invisible (alpha 0 → `clip`); pixel-exact
   port must decide.
4. **Which of four per-pass instance lists** (`FUN_141d96c80` passes `param_4 = 3, 2, 1, 0` to
   `FillParticleStructuredBuffers`) is drawn by `Particles After Transparent` vs `Early Particles` vs
   reflection. `ParticleFlags` bit 4 (`UseSoftParticles`) only for list `3` and only with
   `cfg.SoftParticlesEnabled` (VERIFIED); capture draws bind `cReadOnlyDepthBuffer` → list 3 is the
   after-transparent one — **INFERRED**.
5. **`IsEmitterBound` runtime branch**: frame binds `cbParticleNonEmitterBound` for every particle draw
   while `waterfall_01.cfg` says `IsEmitterBound 1`; `ParticleFlags` bit 1 selects
   (`functions_particle.fxh:10-14`, fill at `0x141d994xx`); constant not read.
6. **`LineType`/`LineLength`/`LineTiling`** beyond "volume-line mode 4/5": documents set `LineType 1`,
   `LineLength 0.88`, `LineTiling 3`, capture draws *quads* → `LineType 1` alone does not select a line
   technique. `record+0x5c = LineLength·0.0625` VERIFIED (`FUN_141ede090`); mode selection not.
7. **`_01_darker`/`animated` variants**: `data/graphics/effects/animated/waterfall_01.rdm` movie path
   (`MovieFPS`, 9728×256 BC7 filmstrip) only named; frame-index rule (`movieAge` from `cTimer.x·speed` +
   `particleID·0.27`) read from `particle.fx:271-346`, not traced through C++. (**Newer**, 2026-11-14: CPU
   fill and the `MovieFPS 0` per-particle-age rule settled, C11.5.)
8. **`.rdm` binary header layout**: binary arm reads `puVar3[1..3]` as `FrameCount`/`FrameTime`/`MaxScale`,
   `puVar3[4..7]`/`[8..10]`/`[0xb..0xd]` as `MaxSH`/`Center`/`Extents`; 1,748-byte `waterfall_01.rdm`
   starts with a document directory (`52 44 4D 01 | 14 00 00 00 | 00 … 04 00 00 00 | 1C …`); header not
   located in the bytes. Not needed for `.rdp`.

#### C14.4 Waterfall data (WATERFALL-EFFECT-DATA §9)

Items 1 and 4 resolved 2026-11-13 by the shipped shader; numbering kept.

1. ~~`T_Rotations` encoding~~ **RESOLVED 2026-11-13 — CONFIRMED** (C11.1, C9.6).
2. **`T_Occlusion` content** — one document, 4 bytes/sample, meaning not established; engine reads it in
   no shader (C11.2, "do not use").
3. **`MaxSH`** (`w,x,y,z`, one document) — read and preserved, not interpreted.
4. ~~`T_Scales` → world size~~ **RESOLVED 2026-11-13 — CONFIRMED** `scale = sample.xyz * MaxScale` (C10.6).
5. **`FrameTime` unit** — ms by inference in data doc; a different unit rescales every C9.7 velocity and
   acceleration. (Newer engine evidence: C10.5.)
6. **Baked replay** — ~~no engine function traced~~ **superseded 2026-11-13**: reader `FUN_141edac80`,
   builder `FUN_141edb0f0`; engine replays the baked tracks; open only whether any runtime re-simulation is
   layered on top (no evidence found).
7. **Material keys** `LineType`, `LineLength`, `LineTiling`, `Additive`, `Refractive`, `WaveParticle`,
   `ColorBoost`, `ViewAligned`, `MovieFPS`, `MovieTexPath` — meaning by name only; `cropUVWH` kept in
   document order (`w,x,y,z`), cell origin not established. (**Newer**: C11.4-C11.6 settle `cropUVWH`,
   `ColorBoost`, movie keys, `Additive`/`Refractive`/`WaveParticle` defines; `LineType` partly.)
8. **Six `.rdp` named by no `.cfg`** (C9.1). Not scanned: `.prp` (3,405 files), `.ifo` (10,206),
   `assets.xml`/`templates.xml`, code-side literal paths → only "named by no `.cfg`", not "unused".
9. **`Sequences` in `.cfg`** (`SequenceID`, `Looped`, `Speed`) — preserved, not interpreted.
10. **Which `TexturePath`/`MovieTexPath` reaches which sub-sprite** — material list read, atlas-cell rule
    not (data doc). (Newer: per-particle crop by material index, C12.)

### C15. Shipped inland pass — the engine's own river/lake draw (Anno 1800, 2026-11-25)

By default (since 2026-11-25; `ISLAND_SHIPPED_INLAND=0` for the old port) the viewer replaces its ported river shading (`Shaders/Water.hlsl` river path) with
the engine's passes run from their compiled `.fxo` bytecode (`Rendering/Dx12Viewer.ShippedInlandWater.cs`,
`Rendering/Dx12Viewer.ShippedSkyCube.cs`). Each piece follows an engine rule; none is a viewer choice.

| piece | engine rule | evidence |
|---|---|---|
| river mesh | `FUN_141e3fff0`: 2 vertices per stored knot, no Bezier evaluation, T = bisector of the 3D segment directions, B horizontal, N = T x B, uv = running chord, FlowSpeed = `u0`, flags right/first/last | byte-exact on frame 100367 (anno-editor-trunk WATER.md section 2); `InlandWaterStrip117.Build(.., Anno1800)` |
| lake mesh | `FUN_141e3f440`: stored polygon ear-clipped, N/T/B constant (80 ff 80 / 80 80 ff / 00 80 80) | 14 lakes byte-exact (C5.1); `RiverMesh.EarClip` |
| vertex layout | `InlandWaterVertex` `P3f_T4b_T4b_T4b_T2f_T3f_T1u`, stride 48; `T1u` = R16G16_UINT at 44 | registry 0x145f24580; capture 100367 event 19268 input layout (`inland_river_state.json`) |
| flow map | per cluster (rivers whose width squares overlap), 1 texel/WU over floor(min)..ceil(max), RGBA8, cleared 0, `vsClusterFlow`/`psClusterFlow` in RenderOrder order, then one `csDilateFlow`; no `csExpandFlow` | `FUN_141e41340`/`FUN_141e41870`; `MAX_RIVER_FLOW_SPEED` 8.0 from 0x145207e0c; first cluster of colony01_c_01 = 251x477 at (115, 265) = the captured 251x477 at (1715, 1865) minus the 1600 session offset |
| surface | `RiverDefault` pass 0 `vsRiverClearDepth` (depth reset where the ocean set stencil 4), pass 1 `vsRiver`/`psRiver`; lakes `LakeDefault` `vsLake`/`psLake` | frame order 100367: ocean, clear depth, psRiver |
| render states | the compiled blocks, now with stencil (keys 0x0f-0x1b as `SetupRenderState` 0x141d4c330 applies them; defaults 0x145f248a0) | `ShippedPipelines.ApplyStates`; RD3D-PASSBIND.md 6.2/6.3 |
| bindings | every descriptor resolved by the name the compiled shader reflects (`DxbcShader.ReadBindings`); unread registers get a null view silently, read ones with no source are printed | `water.inland.unbound.*` |
| cbInlandWater | colour = ((c >> 16), (c >> 8), c) & 255 / 255 no sRGB; flags = RenderFlags (default 3); turbidity default 1.0; height offset 0 (NOT FOUND writer) | `FUN_141e42910`, `FUN_140da6080` |
| cbOceanFFT / cbWater | the ocean's document-derived values, written by name (`WaterPass.WriteShippedWaterBlocks`); `cWaterInfoCoord` = 1/span (shipped lookup has no origin) | `functions_water.fxh:51` |
| cNoiseTex | `noise_tex_3_16.png` (`<stem>_0.dds`) - same loader as cNoiseTex2/3D, names registered in the same order (pairing INFERRED) | 0x141e6672b / 0x141e668e7 |
| cNoiseTex2 | now bound in the shared global table t7 for every shipped pass | 0x14520ab00 / 0x141e66983 |
| cSkyRenderTarget | `sky.fx` `SkyCubeMap` into a 64x64 RGBA16F cube, 3 mips via `generate_mips.fx` `GenerateMipsTex2DArray` per face and mip (6 x 2 = the captured 12 dispatches), every frame | capture resource 567 (size measured, not decoded from the exe; `skyCubeMap` pass IO at 0x141c3b9ac); +X face matrix row 0 = captured (0, 0, -1, 0) |
| cloud / night boxes | the preset's SkyBoxPath / CloudBoxDensePath / SkyBoxPathNight as loaded by `SkyPass` | ambient reader 0x141c6e214.. |

Still not produced (printed, null views): `cScreenReflectMap` / `cScreenReflectNormalMap` (the inland SSR passes
`ScreenSpaceReflectTriStrip` + blur are not built), `cbWater.cWaterCausticsOffset`, `cWaterInfoDebugMode`,
`cInlandWaterHeightOffset` (0), the LakeType -> LakeDefault/SwampDefault mapping (LakeDefault used), the engine's
lake vertex merge (index sharing only). The capture draws 5 sky faces; the viewer draws 6.

Frame check, `colony01_c_01` 1280x800, `--target 306.42,22.78,491.91 --distance 70 --pitch 30`, debug layer on,
no validation message: `docs/evidence/1800/screens-2026-11-25/inland-colony01_c_01-viewer-vs-shipped.png`
(left viewer port, right shipped). All-island gate: not run yet.

---

### C16. Inland screen-space reflection, the engine's chain (Anno 1800, 2026-11-26)

`Rendering/Dx12Viewer.ShippedInlandSsr.cs` runs the engine's SSR for rivers and lakes from the compiled `.fxo`. Every
input is bound by the name the shader reflects, and every state comes from the compiled blocks (stencil included).

| step | engine (frame 100367) | viewer |
|---|---|---|
| copy | `posteffect_ssr.fx` `SSRCopy` = `csSSRCopyDefault`: the frame's MSAA colour/depth/stencil (sample 0, `cDefaultMRT*`) into `cLastFrameColorMap` 772 (R8G8B8A8_UNORM) and `cLastFrameDepthMap` 773 (R16_UNORM), at `cScreenReflectResFactor` size | after the decals/waterfalls, before the MSAA resolve |
| trace | `water_inland_water.fx` `ScreenSpaceReflectTriStrip` (rivers) / `...TriList` (lakes), `vsScreenSpaceReflect`/`psScreenSpaceReflect`, events 9547-9618: into 417 (R8G8B8A8_SRGB) + 418 (R8G8B8A8_UNORM) with its own D32S8 419, stencil REPLACE ref 1 | before this frame's scene copies, so it reads the previous frame's copy |
| blur X | `SSRBlurX` (`vsSSR` SV_VertexID triangle / `psSSRBlurX`), event 9633, into 420 | same |
| blur Y | `SSRBlurY_TAA`, event 9646, into 421 = `cScreenReflectMap` | same; psRiver/psLake read 421 and 418 |

- **Sizes and factor:** every SSR target is the frame size x `cScreenReflectResFactor`. The value is 0.5 in the
  capture (1920x1080 of 3840x2160). The factor is copied from the screen-reflect settings object (+0x70, +0xc) at
  0x141e6810f; which setting it derives from is **NOT FOUND**, so the measured 0.5 and `cScreenReflectEnabled` 1 are
  used and printed (`water.inland.ssr.factor`). `cScreenReflectFrameCounter` is the frame serial.
- **Fixed for every shipped pass:** `cbPerContext.cViewport`, `cbPerFrame.cBackBufferSize`/`Rec` and
  `cViewportCropFactor` were never written, so they read 0. They now carry the frame target size, (1, 1) and
  (0, 0, w, h). The captured values are FRAME.md:741-742, 820, 1188. The SSR blurs get their own render context with
  the half-size viewport.
- **Check:** grazing view of the colony01_c_01 gorge (`--target 306.42,22.78,491.91 --distance 60 --pitch 10
  --warmup 4`), A/B in one build with `ISLAND_SHIPPED_INLAND_SSR=0`. 65,300 px differ by more than 24. With SSR the
  pool shows a smooth reflection of the cliff and bank (`docs/evidence/1800/screens-2026-11-25/ssr-colony01_c_01-off-on.png`,
  `...-port-off-on.png`). Debug layer clean.
- **Open:** with the SSR chain skipped (diagnostic arm), psRiver shows hard-edged bands. Clearing both SSR maps does
  not change one pixel, so the bands come from other state the skipped chain leaves; this is not traced. The default
  path (chain on) does not show them.

---

## D. Data, regions and status

Game: Anno 1800. Scope: what ships, how it is read, what the GPU receives, where the viewer's chain stops.
Per-feature rendering maths: `OCEAN.md` / `INLAND.md` / `EFFECTS.md`. Capture tables: the captures part (§E, §X, §D, §W).
Labels: CONFIRMED / INFERRED / NOT FOUND / UNKNOWN (`docs/RULES.md`). Evidence classes 1-10 per `AGENTS.md`.

### D0. Old doc § → new D§

| old doc § | new |
|---|---|
| DATA header (Supersedes list) | D0.1 |
| DATA §0 corrections D1-D11 | D0.2 |
| DATA §1, §1.1, §1.2 | D1.0, D1.1-D1.7 |
| DATA §1.3 capture→profile | dropped (pointer; lives in captures §D1) |
| DATA §2.1 | D2.1 |
| DATA §2.2 | D2.2 |
| DATA §2.3 | D2.3 |
| DATA §2.4 | D2.4 |
| DATA §3 | D3.1 |
| DATA §3.1 | D3.2 |
| DATA §4 | D3.3 |
| DATA §4.1 | D3.4 |
| DATA §5.1 | D4.1 |
| DATA §5.2 | D4.2 |
| DATA §5.3 | D4.3 |
| DATA §6 measured ranges | dropped (pointer; captures §D) |
| DATA §7 | D7.1 |
| DATA §7.1 | D7.2 |
| DATA §7.2 (groups A-K) | D7.3 |
| DATA §8, §8.1-§8.4 | D6 (merged with ENGINE-WATER-MISSING-PRODUCERS; duplicates kept once) |
| DATA §9 limits 1-15 | D9.1 |
| DATA §9 remaining unknowns | D9.2 |
| DATA "Further evidence" | D9.3 |
| DATA-DESIGN header, §0 | D5.0 |
| DATA-DESIGN §1 | D5.1 (evidence rows de-duplicated against D2.3) |
| DATA-DESIGN §2, §2.1-§2.3 | D5.2 |
| DATA-DESIGN §3, §3.1-§3.3 | D5.3 |
| DATA-DESIGN §4 | D5.4 |
| DATA-DESIGN §5, §5.1-§5.3 | D5.5 |
| DATA-DESIGN §6 | D5.6 |
| DATA-DESIGN §7 | D5.7 |
| DATA-DESIGN §8 | D5.8 |
| WATER-ASSETS header, Totals | D3.5 |
| WATER-ASSETS Shader pipeline / Effect documents / Water textures / Effect meshes / Island data / Water-named documents | D3.5 (listing, verbatim rows) |
| WATER-POPULATION header, §1 | D1.0 |
| WATER-POPULATION §1.1 | D1.8 |
| WATER-POPULATION §1.2 | D1.8 |
| WATER-POPULATION §2 | D1.1 (same table as DATA §1.1, kept once) |
| WATER-POPULATION §3, §4 | dropped (pointer; captures §W). Note kept in D1.0: §W's "capture route is blocked" (2026-11-11) is superseded by the working launch shim (`docs/anno1800/tools/RENDERDOC-CAPTURE.md`) |
| WATER-POPULATION §5 | D3.1 (same as DATA §3, kept once) |
| WATER-POPULATION §6, §6.1 | D1.0 (same as DATA §1, kept once) |
| WATER-POPULATION §6.2 | D1.9 |
| ENGINE-WATER-MISSING-PRODUCERS header, §0 | D6.0 |
| ENGINE-WATER-MISSING-PRODUCERS §1.1-§1.8 | D6.1 |
| ENGINE-WATER-MISSING-PRODUCERS §2.1-§2.7 | D6.2 |
| ENGINE-WATER-MISSING-PRODUCERS §3.1-§3.6 | D6.3 |
| ENGINE-WATER-MISSING-PRODUCERS §4 | D6.4 |
| ENGINE-WATER-MISSING-PRODUCERS §5 | D6.5 |
| CROSSREF-1800 §1-§6 | D7.4 |
| PORT-PLAN steps table | D8.1 |
| PORT-PLAN §1a | D8.2 |
| PORT-PLAN §1b | D8.3 |
| PORT-PLAN Step 2 | D8.4 |
| PORT-PLAN "What fully means" | D8.5 |
| PORT-PLAN "Known omissions" | D8.6 |
| ANNO1800-WATER-CAPTURES §R, §R.1-§R.4 | D1.0 (capture coverage), D1.2-D1.6 |

#### D0.1 Sources merged

DATA.md (last verified 2026-11-14; supersedes `anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md`,
`anno1800/engine/WATER-COMPLETENESS.md`, `anno1800/engine/WATER-CROSS-REFERENCE.md`, `WATER-ASSETS-2026-11-11.md`,
captures §E, `audit/DELIVERY-WATER-2026-11-10.md`, profile/asset parts of `WATER-POPULATION-2026-11-11.md`,
`ENGINE-WATER-MISSING-PRODUCERS.md`); DATA-DESIGN.md (2026-11-14); WATER-ASSETS-2026-11-11.md (2026-11-11);
WATER-POPULATION-2026-11-11.md (2026-11-11); ENGINE-WATER-MISSING-PRODUCERS.md (2026-11-13); CROSSREF-1800.md;
PORT-PLAN.md (header said `Game: unknown`, `Last verified: mtime`; content is Anno 1800, audit dated 2026-11-14).

#### D0.2 Corrections carried (DATA §0)

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| D1 | "WaterInfos is a 64×64 grid uploaded with `cWaterInfoCoord = 1/GridWorldX`" | island grid is world/2 per cell; GPU map is **session-wide at 2 m** and `cWaterInfoCoord = 1/session size` | CONFIRMED (capture 9/9 + exe) |
| D2 | "the int16 → 4-channel conversion is unknown" | **byte reinterpretation**: b0 depth, b1 coast, b2 beach/cliff, b3 static foam; `-1 0` = `(255,255,0,0)`; 147,426/147,456 cells byte-identical | CONFIRMED |
| D3 | "`cWaterFoamMap` = `beach_foam_0.dds` / `foam_0.dds`" | `foam01_0.dds`, BC7 512², 10 mips (engine path `foam01.psd`) | CONFIRMED (capture + exe) |
| D4 | "the water colours are the raw XML triple" | GPU gets `pow(x, 2.2)`; raw upload is off by up to 0.171 | CONFIRMED (capture + instruction) |
| D5 | "`cOceanPatchLength = WaveSize`, `WindStrength → cWaveWindSpeed`" | `cOceanPatchLength = 4096` constant; `cWaveWindSpeed = WaveSize`; `WindStrength` → `cbPerFrame.cWindStrength`, unread by the water shaders | CONFIRMED (H0 fit) |
| D6 | "11 compute techniques, 0 run; 3 of 20 textures bound" | `water_ocean.fx` has **12** techniques, **7** compute; by 2026-11-13 the FFT maps, both shipped volumes, `WaterInfos`, the planar reflection and the surf maps are bound (D7.1) | CONFIRMED (source + capture) |
| D7 | "`cbOceanFFT` is 0x48 bytes, `cbOceanFFTPerCall` 0x9c" | field bytes, not blocks: **80 B** and **160 B**; `cWaterInfoDebugMode` at +68, missing from `OceanFftConstants` | CONFIRMED (RDEF) |
| D8 | "`cScreenReflectResFactor 0.5` → half-res reflection map" | planar map is full res; 0.5 sizes the SSR chain (1920×1080 targets 417-422) | CONFIRMED (15 captures) |
| D9 | "wave clock carries a constant ≈2.3 s offset from `cTimer`" | offset is 2.27…3.10 s over nine frames — two independent accumulators | CONFIRMED (capture) |
| D10 | "`caustics.dds` / `perlin_noise.dds` are declared in `GameEngineTextureSet`" | it declares `foam01.psd`, `noise_tex_3_16.png`, `noise01.png`, `noise_3d.dds`, `underwater_heightmap_quarter_0.dds`; `caustics.dds` and `perlin_noise.dds` are named by no code (the exe loads both) | CONFIRMED (source) |
| D11 | "`cUnderwaterHeightMap` is read for props" | never loaded anywhere in `src/` (profile declares the path) | CONFIRMED (grep) |

Note on D5 vs D4.1/D6.3: D6.3 (2026-11-13) states `cWaveWindSpeed` ← ambient `<WindStrength>` (`CAmbientSettings+0xb2c`, `1.111` in `moderate_01.xml:74`); D0.2 D5 and D4.3 (H0 fit, 2026-11-14) state `cWaveWindSpeed = WaveSize`. The two disagree; D5/D4.3 are newer.

---

### D1. Regions

#### D1.0 Selection path, population, capture coverage

The ocean colour is **not** an island property; no per-island ocean colour exists in the installation. Selection is data only:

```
<bundle>|gamedata.data
  -> GameSessionManager/SessionSettings/GlobalAmbientName
  -> data/config/engine/ambientsettings/local/<name>.xml
  -> <Water><WaterColorDeep> / <WaterColorShallow> / <ViewDepth>
```

- 301/301 islands resolve a name, a path and a deep colour (0 missing, re-counted from `data\water-islands-1800.csv`).
- 301 islands share **8 documents** → **5 distinct water profiles**: `Moderate_01`, `south_america_caribic_01`, `Colony_02`, `DLC03_01`/`DLC03_02` (identical colours and depth), `Moderate_01_warm`. `Colony_02_scenario02` and `Colony_02_new_sb_horizon_bright` are `Colony_02` variants (same deep colour, different shallow/depth).
- `GlobalAmbientName`, document, `WaterColorDeep`, `WaterColorShallow`, `ViewDepth` present on 301/301; `WaterInfos`, `WaterFlow`, `WorldManager/Water`, `WorldManager/RiverGrid` on 301/301.
- Decode proof: `cbWater.cWaterColorDeep = 0.000550 0.018972 0.029208` in a `Colony_02` session = `sRGB→linear(document)` to **0.0042**; raw document off by **0.171** (`water-live-1800.csv`, captures §W/§3.1). `WaterSettings.Load` applies exactly that (`0x141dab15d`) and prints document + colour every run. `WaterPass` uploads it as `waterDeep`; shader applies shipped `water_ocean.fx:449` and `:517`.
- So 88 Old World islands have the same ocean colour by data; per-island difference in game = shelf, inland water bodies, time of day.
- Values are region-scoped (`AGENTS.md`): a capture proves values for its own region only. One region finished before the next is captured.
- Population source: Anno 1800, `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`, 301/301 islands, 0 failed (2026-11-11). "Shipped water" = what documents declare; "real water" = what the engine binds (capture). A document value is not a guarantee the shader sees it.
- Captures §W's "capture route is blocked" (2026-11-11) is superseded by the working launch shim (`docs/anno1800/tools/RENDERDOC-CAPTURE.md`).

Per document (all 301 islands):

| document | islands | `WaterColorDeep` (sRGB, as shipped) | upload (`pow(x,2.2)`) | `WaterColorShallow` | `ViewDepth` |
|---|---:|---|---|---|---:|
| `Moderate_01` | 88 | 0.054902 0.160784 0.270588 | 0.002 0.018 0.056 | 0.000 0.770 0.820 | 12.0 |
| `south_america_caribic_01` | 123 | 0.078431 0.227451 0.396078 | 0.004 0.038 0.130 | 0.186 0.875 0.930 | 27.9 |
| `Colony_02` | 35 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.629 0.912 0.901 | 17.1 |
| `DLC03_01` | 32 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Moderate_01_warm` | 16 | 0.086965 0.246400 0.420329 | 0.005 0.046 0.149 | 0.000 0.871 0.918 | 12.0 |
| `Colony_02_scenario02` | 5 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.518 0.918 0.808 | 17.1 |
| `DLC03_02` | 1 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Colony_02_new_sb_horizon_bright` | 1 | 0.050980 0.258824 0.274510 | 0.002 0.049 0.055 | 0.671 0.973 0.961 | 22.7 |

Audit tallies (document's own text):
- Deep → islands: `0.078431 0.227451 0.396078` 123; `0.054902 0.160784 0.270588` 88; `0.032988 0.164941 0.200678` 40; `0.090196 0.156863 0.223529` 33; `0.086965 0.2464 0.420329` 16; `0.05098 0.258824 0.27451` 1.
- Shallow → islands: `0.186 0.875294 0.93` 123; `0 0.77 0.82` 88; `0.629012 0.912251 0.901215` 35; `0.58 0.98 1` 33; `0 0.870588 0.917647` 16; `0.517647 0.917647 0.807843` 5; `0.670588 0.972549 0.960784` 1.
- `ViewDepth` → islands: `27.9` 123; `12` 104; `17.1` 40; `6.2` 33; `22.7` 1.

Per-region constants from the GPU side (D4.3; captures):

| constant | `Moderate_01` | `Colony_02` | caribic |
|---|---|---|---|
| `cAbsorption` | 3.5 | 6.5 | 4.0 |
| `cCausticsIntensity` | 1.0 | 0.5 | 0.5 |
| `cWaterViewDepth` | 12 | 17.1 | 27.9 (= document) |
| `cWaterLightDepth` | listed as `10 · 13.1 · 13.7` in the same column order; document `<LightDepth>` is 10, the other two are measured | | |
| `cWaterInfoCoord` | 1/2048 (m01, Old World) | — | 1/2368 |

Capture coverage (captures §R):

| region | island prefix | captures | state |
|---|---|---|---|
| Old World | `moderate_*` | 2026-11-24 set (11 frames) | trace in progress (captures §P) |
| New World | `south_america_*` / colony01 | `anno1800_frame100367` (2026-11-12, file deleted; values in §E, §X) | partial, old set only |
| Arctic | `arctic_*` | none | not captured |
| Enbesa | `africa_*` | none | not captured |
| unknown | — | 2026-11-12 frames with region UNKNOWN (§E) | values kept, region unresolved |

Viewer frame check (960×540, `--scene-time 1`, same camera; four corner tiles = open ocean, island content excluded). Colours differ in the same order as the documents:

| island | document | corner ocean RGB |
|---|---|---|
| `moderate_3rdparty06_01` (Old World) | `Moderate_01` | 9,35,51 |
| `colony02_l_01` (Enbesa) | `Colony_02` | 8,33,42 |
| `scenario03_l_04` (New World) | `south_america_caribic_01` | 13,41,63 |
| `colony03_a01_02` (Arctic) | `DLC03_01` | 1,39,66 |

What still separates the viewer from the game is not the colour but unbound engine-generated shading (large-wave FFT normals/displacement, sun/moon spot, planar/SSR reflection, caustics), printed as `RO-WATER` or being ported (`docs/anno1800/engine/WATER-FFT-PORT.md`).

#### D1.1 Per data folder (path segment before `sessions`)

Same rule as `IslandGeometryAudit`. Colours to 4 decimals; the CSV keeps the document text and is authoritative. Per-distinct-value: `data\water-regions-1800.csv`; per-island: `data\water-islands-1800.csv` (`--water-audit` output).

| folder | islands | ambient document(s) | deep colour | shallow colour | `ViewDepth` | wave size / amplitude / choppiness |
|---|---|---|---|---|---|---|
| `data` | 137 | `Moderate_01`, `south_america_caribic_01` | `0.0549 0.1608 0.2706` / `0.0784 0.2275 0.3961` | `0 0.77 0.82` / `0.186 0.8753 0.93` | 12 / 27.9 | 800 / 0.25 / 1.6 |
| `dlc01` | 18 | `Moderate_01`, `Moderate_01_warm` | `0.0549 0.1608 0.2706` / `0.0870 0.2464 0.4203` | `0 0.77 0.82` / `0 0.8706 0.9176` | 12 | 800 / 0.25 / 1.6 |
| `dlc03` | 33 | `DLC03_01`, `DLC03_02` | `0.0902 0.1569 0.2235` | `0.58 0.98 1` | **6.2** | **380 / 0.63 / 0.49** |
| `dlc06` | 27 | `Colony_02`, `Colony_02_new_sb_horizon_bright` | `0.0330 0.1649 0.2007` / `0.0510 0.2588 0.2745` | `0.6290 0.9123 0.9012` / `0.6706 0.9725 0.9608` | 17.1 / 22.7 | 850 / 0.5 / 1.4 |
| `dlc12` | 18 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | **27.9** | 850 / 0.5 / 1.4 |
| `eoy21` | 12 | `south_america_caribic_01` | same | same | 27.9 | same |
| `scenario02` | 14 | `Colony_02`, `Colony_02_scenario02` | `0.0330 0.1649 0.2007` | `0.5176 0.9176 0.8078` / `0.6290 0.9123 0.9012` | 17.1 | 850 / 0.5 / 1.4 |
| `scenario03` | 37 | `Moderate_01`, `south_america_caribic_01` | both above | both above | 12 / 27.9 | 800-850 / 0.25-0.5 |
| `scenario04` | 5 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | 27.9 | 850 / 0.5 / 1.4 |

Wave rows give one value per folder; `data` mixes two documents but lists only 800/0.25/1.6. Per-document wave values are not stated in the sources (see D1.7).

#### D1.2 Old World (moderate) — `Moderate_01`

- Islands: 88 (folders `data`, `dlc01`, `scenario03`). Prefix `moderate_*`.
- Deep `0.054902 0.160784 0.270588` → GPU `(0.0016869, 0.0179364, 0.056374)`; shallow `(0, 0.77, 0.82)` (GPU same, D4.3). `ViewDepth` 12. `<LightDepth>` 10 (document). `cAbsorption` 3.5. `cCausticsIntensity` 1.0.
- Ambient `<WindStrength>` `1.111000` (`moderate_01.xml:74`).
- Session `cWaterInfoCoord` 1/2048 (m01); template `Size = 2048` exists (D5.2).
- Captures: 2026-11-24 set, 11 frames; trace in progress. §P stage results land in captures §R.1.
- Inland: see D1.8 (folder `data` etc.).

##### D1.2.1 Ocean constants, game vs viewer (2026-11-24, `moderate_wormways_topdown_sea_frame51914`, event 7047 = first ocean patch draw)

| constant | game (capture) | viewer (source) | result |
|---|---|---|---|
| `cUVScale` / `cUVOffset` | 0.0625 / 0.0009766 | 1/16 / 1/1024 (`OceanFftConstants.cs:42`, `0x141dab2f2`) | match |
| `cTexelLengthX2` / `cGridLen` / `cDisplacementScale` | 16 / 0.125 / 0.0039062 | 16 / 0.125 / 1/256 | match |
| `cChoppyScale` | 1.6 | `<WaveChoppiness>` | match |
| `cPerlinAmplitude` / `cPerlinOctave` / `cPerlinGradient` / `cPerlinSize` | (35,39,46) / (0.45,0.23,1.09) / (2,2.2,2.6) / 2.6 | same (`0x141dab340`) | match |
| `cPerlinMovement` | (-10.5492926, 0) at `cWaveTime` 35.1444054 | -0.3 x `cWaveTime` (`WaterPass.cs:817`) | match |
| `cWaterColorDeep` / `cWaterColorShallow` | (0.0016869, 0.0179364, 0.056374) / (0, 0.5731596, 0.638779) | `Moderate_01`, gamma-decoded (`WaterSettings.cs:146-155`) | match |
| `cWaterInfoCoord` | 0.0004883 = 1/2048 (session 2048) | island footprint (viewer rule, equivalent inside the island, D2) | equivalent |
| `cMtxOceanLocal` scale / `cMtxOceanWorld` origin | 0.25 / (1408, 0, 1520) | patch cascade (`WaterPatch.hlsl`) | not yet compared per patch |

No constant explains the viewer's flat ocean squares; next: the textures this draw reads (`rd_dump_draw.py`, event 7047).
Reflection blur and water effects, same frame: `cbWaterReflection.cMipMapLevel` 0.0 (event 5594) then 1.0 (event 5606), both into R16G16B16A16_FLOAT — matches §E5.1 and the viewer's two blur draws. Water-effects pass: event 7274 (full-screen, three R32G32B32A32_FLOAT targets = `RTT_WATER_PARTICLES`
15, 96×96, `FUN_141ec3b70`) then three draws 7287-7291 (R16G16B16A16_FLOAT), `cbWaterEffects.cParticleMapSettings` = (96, 96, 9216, 0.0104167) = a 96x96 particle map (9,216 particles, 1/96), `cDepthBufferSize` (3840, 2160). The viewer has no water-effects particle pass (beach/surf particle foam, §D8.6) — the capture now gives its target formats and map size; its shader and inputs are not yet traced.
##### D1.2.2 Water passes per frame, all 12 Old World captures (`rd_water`, 2026-11-24)

| capture | FFT (`cbOceanFFT`/`cbFFTPerCall`, incl. surf) | surf | reflection blur | ocean patch draws | other draws reading `cbWater` | inland (`cbInlandWater`) | water effects |
|---|---|---|---|---|---|---|---|
| `moderate_wormways_topdown_sea` (both frames) | 11 | 1 | 2 | 59 | 43 | 0 | 4 |
| `moderate_unsettled_coast_z0` | 11 | 1 | 2 | 326 | 234 | 39 | 4 |
| `moderate_unsettled_coast_z1` | 11 | 1 | 2 | 348 | 191 | 45 | 4 |
| `moderate_unsettled_coast_z2` | 11 | 1 | 2 | 328 | 135 | 45 | 4 |
| `moderate_unsettled_coast_z3` | 11 | 1 | 2 | 353 | 93 | 45 | 4 |
| `moderate_unsettled_coast_far` | 11 | 1 | 2 | 326 | 94 | 45 | 4 |
| `moderate_topdown_coast_river_1` / `_2` | 11 | 1 | 2 | 46 / 77 | 136 / 56 | 21 / 36 | 4 |
| `moderate_river_topdown` | 11 | 1 | 2 | 214 | 109 | 57 | 4 |
| `moderate_waterfall_basin` | 11 | 1 | 2 | 3 | 96 | 30 | 4 |
| `trade_routes_ui` | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

Constant in every 3D frame: one FFT chain (10 dispatches + the surf step), exactly **one surf dispatch per frame**, two reflection-blur draws (`cMipMapLevel` 0, 1), and the 4-draw water-effects pass. View-dependent: ocean patch draws (3-353), inland draws (0-57). The UI map frame runs no water pass at all.
Surf window placement, confirmed (2026-11-24): centre = eye.xz + 128 x `cCamDirection`.xz (the full unit view direction, not its normalised horizontal part), snapped to the 0.125 m texel. `moderate_wormways_topdown_sea_frame51914` event 3722: eye (1428.42, 1621.77), dir (-0.143, -0.985, -0.092), `cSettings0` origin (1281.375, 1481.75) -> centre (1409.375, 1609.75), centre - eye (-19.04, -12.02) vs 128 x dir.xz (-18.31, -11.75). `moderate_unsettled_coast_z0_frame27184` event 6983: eye (875.25, 1551.78), dir (0.157, -0.267, 0.951), origin (767.75, 1545.875) -> centre (895.75, 1673.875), centre - eye (20.50, 122.09) vs (20.09, 121.72). The viewer already does this (`PhysicalWavesPass.cs:358-359` with `_camera.Forward` = normalize(target - eye), `Camera.cs:189`); the earlier "128 m ahead, measured fit" is now confirmed on a top-down and a low-angle frame.
Game frame rate, measured (two Old World captures, same session): `moderate_wormways_topdown_sea_b_frame51160` event 6999 `cWaveTime` 34.6052895 and `moderate_wormways_topdown_sea_frame51914` event 7047 `cWaveTime` 35.1444054. `cWaveTime` = 0.1 x seconds (`0x141daa5e2`), so 754 frames took 5.391 s = **139.9 fps** on this machine. The surf steps once per frame in the game too (§A11), so at the viewer's 140-160 fps its surf runs at the game's speed; a 60 fps comparison would be the wrong reference.

#### D1.3 New World — `south_america_caribic_01`

- Islands: 123 (folders `data`, `dlc12`, `eoy21`, `scenario03`, `scenario04`). Prefix `south_america_*` / colony01 (captures §R).
- Deep `0.078431 0.227451 0.396078` → GPU `(0.003697, 0.038473, 0.130352)`; shallow `0.186 0.875294 0.93` → GPU `(0.0247132, 0.7459998, 0.8524374)`. `ViewDepth` 27.9. `cAbsorption` 4.0. `cCausticsIntensity` 0.5.
- Session `cWaterInfoCoord` 1/2368 (caribic session). No `Size = 2368` template in the 71-template sample → 2368 → `Size` pairing INFERRED.
- Does **not** carry `<WindDirection>` (PORT-PLAN §1b).
- Captures: `anno1800_frame100367` (2026-11-12, file deleted). Only those values; recapture after the Old World.
- Ambiguity kept: D2.2/D5.1 tie frame 100367 to `colony01_c_01`'s `WaterInfos`; D1.0 says the measured `cbWater` deep colour is a `Colony_02` session. Which region 100367 belongs to is not resolved by these sources.

#### D1.4 Arctic — `DLC03_01` / `DLC03_02`

- Islands: 32 + 1 = 33 (folder `dlc03`). Example `colony03_a01_02`. Captures §R lists prefix `arctic_*`.
- Deep `0.090196 0.156863 0.223529`; shallow `0.58 0.98 1`; `ViewDepth` **6.2**; waves **380 / 0.63 / 0.49**.
- Absorption, LightDepth, CausticsIntensity: NOT FOUND in these sources (no capture).
- Captures: none.

#### D1.5 Enbesa — `Colony_02` (+ variants)

- `Colony_02` 35 islands (folders `dlc06`, `scenario02`). Example `colony02_l_01`. Captures §R lists prefix `africa_*`.
- Deep `0.032988 0.164941 0.200678` → GPU `(0.00055, 0.0189724, 0.0292078)`; shallow `0.629012 0.912251 0.901215` → GPU `(0.3606198, 0.8170555, 0.7954677)`. `ViewDepth` 17.1. `cAbsorption` 6.5. `cCausticsIntensity` 0.5. Waves 850 / 0.5 / 1.4 (folder rows).
- Captured `cbWater.cWaterColorDeep = 0.000550 0.018972 0.029208` "in a `Colony_02` session" — but captures §R lists Enbesa as **not captured**. Conflict kept; see D1.3 note.
- Captures: none per §R.

#### D1.6 Cape Trelawney

- The `dlc01` pack (18 islands, all `moderate_*`) is the Cape pack: the shipped session map
  `data/dlc01/sessions/maps/sunken_treasures/...` places it, and the island region key is
  **Moderate**, ambient `Moderate_01_warm.xml` (§D1.7). "Cape Trelawney" is the player-facing name of
  the Sunken Treasures region; the string itself is not in these documents, so the name is INFERRED
  from the DLC folder and the Moderate region, but the folder mapping is shipped data. The earlier
  "no source maps a document/folder to it" was wrong (corrected 2026-11-29 with the 301-island scan:
  `dlc01/moderate` = 18 islands, region Moderate; `--list-islands` prints it).

#### D1.7 Region unresolved

| item | value | why unresolved |
|---|---|---|
| `Moderate_01_warm` | 16 islands, folder `dlc01`; deep `0.086965 0.2464 0.420329`; shallow `0 0.870588 0.917647`; `ViewDepth` 12 | **resolved 2026-11-29:** region **Moderate** (Cape pack `dlc01`, session map `sunken_treasures`; `moderate_c_01` loads this document in a headless run) |
| `Colony_02_scenario02` | 5 islands, folder `scenario02`; shallow `0.517647 0.917647 0.807843`; `ViewDepth` 17.1 | **resolved 2026-11-29:** region **Africa** (the `dlc10/scenario02` islands; 14 resolve Africa in `--list-islands`) |
| `Colony_02_new_sb_horizon_bright` | 1 island, folder `dlc06`; deep `0.05098 0.258824 0.27451`; shallow `0.670588 0.972549 0.960784`; `ViewDepth` 22.7 | variant; region not named |
| wave fields per document | 800/0.25/1.6, 850/0.5/1.4, 380/0.63/0.49, 800-850/0.25-0.5 are per folder | folders mix documents |
| `cWaterLightDepth` 13.1, 13.7 | measured | which profile each belongs to is given only by column order |
| 2026-11-12 frames with region UNKNOWN | captures §E | values kept, region unresolved |
| weather ambients | `moderate_01_uncle_rain`, `…_rain_heavy`, `…_jailer_fog`, `fpp_storm_test` | not used by any island profile |
| `<WindDirection>` | ships in 7 of 116 ambient documents | which 7 not listed |

#### D1.8 Inland water and splines per folder

`SequenceCore --water-splines "<game>" <csv>` (`src/IslandEditor.Sequence/IslandWaterSplines.cs`):

| file | rows |
|---|---|
| `data\water-splines-1800.csv` | 3,125 splines (every `BezierPath`, with its water child tag) |
| `data\water-splines-1800.csv.knots.csv` | 29,150 knots (`p`, `i`, `o`, `w` as stored) |
| `data\water-splines-1800.csv.waterfalls.csv` | 4,765 waterfall placements (asset, template, container, stored position) |

| kind | count | knots | with `WaterColor` | islands |
|---|---|---|---|---|
| River | 536 | 8,357 | 515 | 114 |
| Lake | 6 | 59 | 0 | 6 |
| CoastLine | 369 | 2,968 | 0 | 159 |
| Waterfall (placements) | 4,765 | — | — | 100 |
| no water child (roads / paths) | 2,214 | 17,766 | 0 | 152 |

- "no water child" rows: Bezier paths without `River`/`Lake`/`CoastLine`; kept with own tag, not water. 0 malformed knots on 301 islands.
- Waterfalls are placed effect objects (asset GUID → shipped `assets.xml`). 47 shipped records name a waterfall; 13 of those names appear on an island (3,093 × `waterfall` `[VisualObject]`, then `Spot_Waterfall_*` audio spots, `Waterfall_Sound`, `Spot_Waterfall_Addon_Splashes`, `Spot_Waterfall_Addon_Soft_Water`).

| folder | islands | rivers | lakes | coastlines | knots (all kinds) | waterfalls | river islands | rivers (river-island table) |
|---|---|---|---|---|---|---|---:|---:|
| `data` | 137 | 305 | 5 | 241 | 18,007 | 3,180 | 67 | 67 |
| `dlc12` | 18 | 100 | 0 | 48 | 4,301 | 670 | 13 | 13 |
| `scenario03` | 37 | 29 | 1 | 10 | 1,260 | 311 | 8 | 8 |
| `dlc01` | 18 | 24 | 0 | 4 | 929 | 280 | 2 | 2 |
| `dlc06` | 27 | 56 | 0 | 37 | 2,145 | 242 | 16 | 16 |
| `eoy21` | 12 | 11 | 0 | 6 | 1,135 | 64 | 1 | 1 |
| `scenario04` | 5 | 2 | 0 | 5 | 861 | 18 | 1 | 1 |
| `dlc03` | 33 | 6 | 0 | 11 | 310 | **0** | 4 | 4 |
| `scenario02` | 14 | 3 | 0 | 7 | 202 | **0** | 2 | 2 |
| **total** | **301** | **536** | **6** | **369** | **29,150** | **4,765** | **114** | **114** |

- 114 of 301 islands carry ≥1 `River`; all 9 folders have rivers (`data\river-islands-1800.csv`: stem, region, rivers, knots, distinct colours, bundle path). Ambiguity kept: the river-island table's "rivers" column equals the island count (114), while the spline table counts 536 rivers.
- `data\river-gate.ps1`: one frame per river island (`320x180`, `--scene-time 100`, `--no-props`); records exit code, PNG bytes, `water    splines:` counts, `water    grids:` sizes, `RO-WATER` reported, omission total. Report `%TEMP%\opencode\river-gate\water-river-gate.csv`. Evidence the island loads/draws with its water payload; not a GPU capture, not proof of game look.

#### D1.9 Per-island inputs that vary

| input | shipped location | cardinality | viewer |
|---|---|---|---|
| water depth / coast waves / beach / static foam | island `.a7m` → `rd3d.data` `<WaterInfos>` (1 cell per 2 world units) | 301/301 grids (192×192 on a 384-WS island) | bound as `cWaterInfoMap` (t40), `water_ocean.fx:454-455`, `:517`, `:680` |
| flow direction / coast distance | `<WaterFlow>` | 301/301 grids | bound as `cWaterFlowMap` (t44) |
| inland water colour | island `gamedata.data`, `River`/`Lake` → `<WaterColor>` | 112 islands, 20 distinct values (`-16573390` = RGB 3,28,50 on 51 islands; `-15557966` = RGB 18,154,178 on 14) | river/lake ribbon vertex colour = bytes/255, no decode (matches captured `cInlandWaterColor` 18,154,178) |
| world water mask | `GameSessionManager/WorldManager/Water`, 1 bit per cell | 301/301 | read for the audit; unused by the render (sea quad uses scene depth as coverage test) |
| coastline | `CoastLine` spline | 369 | no `WaterColor`; engine's CoastLine template carries no water mesh, so not drawn |

---

### D2. `WaterInfos` / `WaterFlow` layout and the session map

#### D2.1 Island-side document

- `rd3d.data` carries `WaterInfos/{width,height,map}` and `WaterFlow/{width,height,map}`; schema `src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`.
- 4 bytes/cell; `width == height == terrainGrid / 2` (measured) → 2 world units per cell at every world size. `-1 0` over open water is the document's own representation (`APPDATA-FINDINGS.md:65,74-75`).
- Population (2026-11-10, 301 islands, 0 failed): `WaterInfos` 4 B/cell on 301, sizes 32/64/96/128/160/192/384 squared, 8,640,395 non-zero bytes; `WaterFlow` 4 B/cell on 301, same square as `WaterInfos` on 301, 12,450,749 non-zero bytes. Nothing island-side is missing; all gaps are delivery/consumption.

#### D2.2 What the GPU gets — byte reinterpretation

Each cell's 4 bytes are RGBA8, unchanged (2026-11-14 capture re-measurement).

| channel | meaning | `-1 0` over open sea |
|---|---|---|
| b0 (`r`) | depth (distance to seabed) / wave-height (small-vs-large wave-set choice) | 255 |
| b1 (`g`) | coast waves | 255 |
| b2 (`b`) | beach vs cliffs | 0 |
| b3 (`a`) | static foam | 0 |

- `WaterFlow`: b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0.
- Evidence: 100367 texture 178037 vs `colony01_c_01` `WaterInfos` — island block byte-identical on 147,426 of 147,456 cells; plus a 300-island corpus decode. No builder exists; bytes are copied/placed. "Water — the blocky patches" in `SEQUENCE-FIRST.md` is this 2 m cell, not a bug.
- Engine fact as quoted from `ENGINE-WATER.md:33-34` §0.0 #9/#10: "grid is world/2 m per island (64×64 only for a 128 m island). The GPU map is a session-wide RGBA8 texture at 2 m (1184² for a 2368 m session) with every island's block placed at its session cell, and `cWaterInfoCoord = 1/session size` (1/2368; m01 1/2048)" — ocean vs t8/t9 = 178038/178037.

#### D2.3 Session map the shader samples

| fact | value | evidence |
|---|---|---|
| dims | `*(terrain+8)/2` × `*(terrain+0xc)/2` — 1184×1184 for a 2368 WS session | `0x141d18d70`, `MOV EAX,[RDX+8]`/`SAR EAX,1` at `0x141d18dab-0x141d18db1` (height at `:dbe-:dc1`) |
| format | `R8G8B8A8_UNorm` (format id 6 → DXGI 28), single mip | `0x141d193b0`, `MOV dword [RSP+0x58],0x6` at `0x141d19444`, `MemcpyBytes` at `0x141d1956d` |
| fill, water infos | `0x0000ffff` = bytes `FF FF 00 00` = (1,1,0,0) | `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`; fill `CALL 0x141d7e7b0` at `0x141d18e2e` (`vector<uint32>::assign(n,value)`) |
| fill, flow | `0x00ff7f7f` = bytes `7F 7F FF 00` = (127/255, 127/255, 1, 0) | `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`; call at `0x141d18f29` |
| island composite | per cell `world = (i+0.5)·m00 + m01·(j+0.5) + t`, `cell = floor(world)/2`, gated by a 1-bit-per-cell layer mask | `0x141d19000`, `CVTTSS2SI` at `0x141d19171`, `SAR EAX,0x1` at `0x141d1917d`; gate `CALL 0x141dd9610`/`TEST AL,AL`/`JZ` at `0x141d19126-0x141d1912d` |
| mask predicate | `+0x2a0` width, `+0x2a4` height, `+0x2a8` row stride in dwords, `+0x2b0` bits; `/8`, `BT`/`SETC`; `1` when a dim is 0 | `0x141dd9610` (`-0x141dd969c`) |
| texture name | `SessionWater m_pWaterInfoTex` | string `0x1451f6610`, referenced at `0x141d19463` |
| creation path | grid created/filled with session water, before islands composite | `0x141dbe800` → `0x141d18d70` (`0x141dbe9db`); callers `0x141c63848`, `0x141c63e76`; composite `0x141dbe330` → `0x141d19000` (`0x141dbe4dc`), also `0x141c65aad` |
| shader sampling | `SAMPLETEXTURE2D_LOD(cWaterInfoMap, cLinearClampSampler, positionWS.xz * cWaterInfoCoord, 0)` | shipped `include/functions_water.fxh:45-52` (sample `:51`), `defines.fxh:150`, `constants.fxh:353` |
| `cWaterInfoCoord` type | `float2` in `cbWater` | shipped `include/constants_water.fxh:16-24` |
| scale the shader gets | `cWaterInfoCoord = 1/session size` — `1/2048` or `1/2368`, exactly `1/cbPerFrame.cTerrainSize.zw` in 9/9 frames | captures §E3.1 (`§E:282,303`; `§X:97,122`) |

All rows CONFIRMED. Supporting doc: `WATER-COAST-BLOCKINESS.md` §3, §7.

- `cWaterInfoCoord` computed in `0x141daaf70` (`141dab091/141dab0a1 DIVSS` = `1/(w,h)` of the grid object, stored `141dab142 [RDI+0x88]`, `141dab14f [RDI+0x8c]`) = reciprocal of grid dims = session dims.
- Port consequence: per-cell rule is "island data where the layer mask says so, `(1,1,0,0)` elsewhere"; a footprint rectangle is a stand-in; the missing sampler-side operation is the bilinear filter (`OCEAN.md` §8.2).

#### D2.4 Messages that write it

Render-message name table `0x1451f0d10` (8-byte `char*`) indexes the same opcodes as dispatch table `0x141c53648`:

| opcode | name |
|---|---|
| `0x81` | `SESSION_CREATE_TERRAIN` |
| `0xa0` | `WATER_INFO_UPDATE` |
| `0xa1` | `WATER_CHUNKS_UPDATE` |
| `0xa2` | `WATER_SET_DESC_FFT` |
| `0xa3` | `WATER_SET_WATER_INFO_DEBUG_MODE` |
| `0xa4` | `INLANDWATER_CREATE` |
| `0xa5` | `INLANDWATER_UPDATE` |
| `0xa6` | `INLANDWATER_DELETE` |
| `0xa7` | `INLANDWATER_SET_HEIGHT_OFFSET` |

- Three anchors agree (`0x81` = create-terrain, contiguous `0xa0-0xa7` block, computed jump-table entry).
- `WATER_INFO_UPDATE` (`0x141c4d0bd` → `0x141c65a10` → `0x141d19000`) copies each 4-byte cell unchanged (`141d191a3`/`141d191ae`) at `(x >> 1, z >> 1)`; `0x141d193b0` creates one mip of format id 6 → no conversion.
- FFT presets: `WATER_SET_DESC_FFT` (162) → `OceanSim_SetDescFFT 0x141c65b50` inside `RenderEntityExecuteCommand 0x141c46150`.

---

### D3. Water assets and loader status

#### D3.1 Name sweep

13 keywords (`water, ocean, wave, foam, shore, waterfall, river, lake, splash, caustic, ripple, fft, reflection`) over the archive index → **44,392 distinct paths**:

| group | files | bytes |
|---|---:|---:|
| water shaders | 13 (10 `.fx` + 3 `.fxh`) | 271,873 |
| water effect documents (`.cfg`/`.rdp`/`.bfg`/`.ifo`) | 184 | — |
| water textures (`.dds`) | 286 | 134,564,607 |
| water effect meshes (`.rdm`) | 22 | 41,740 |
| island data matched only because the island is named `…_river_01` | 41,276 (`.a7m`, `.ctt`, `rd3d.data`) | — |

- Shaders: `data/shaders/fx/model_planet_water.fx` 25,716 · `model_water.fx` 27,826 · `underwater.fx` 8,408 · `underwater_builder.fx` 15,477 · `water_cluster_flow.fx` 10,439 · `water_effects.fx` 33,491 · `water_inland_water.fx` 55,548 · `water_ocean.fx` 57,960 · `water_physical_waves.fx` 13,423 · `water_reflection.fx` 3,609 · `functions_water.fxh` 16,693 · `constants_water.fxh` 2,775 · `constants_inland_water.fxh` 1,508. Plus `sky.fx` and `particle.fx` (`0x1451eb420`, 9728×256 BC7 filmstrip chain), consumed by water but not water-named.
- Effect documents: waterfall set (`effects/water/waterfall_01*.cfg`, `particles/water/waterfall/*.rdp` — 14 files, `waterfall_foam*`, `waterfall_*_spray*`), splash/foam particles, underwater props.
- Textures include `caustics`, `coast_waves`, `foam`, `foam01`, `foam_noise`, `foam_ramp`, `noise`, `ripples`, `water_animated`, `water_plane_0{1,2}_norm`, `waves_001/002/003`, `waves_small_xz`/`waves_small_y` (12.6 MB each), `algae`, `duckweed`, `beach_foam`, `particles_foam`, `particles_spray`, `still_water_flowmap`, the underwater heightmap/tint chain.
- Meshes: `fallin_water_plane`, `waterfall_01`, `waterfall_foam_01`, `prop_water_decal`, `water_decal_01/02` and the like.
- Island data paths: their water is in `water-islands-1800.csv`.
- Extracted with `SequenceCore --extract` to `anno-editor-trunk\work\water-assets\`: 505 files, 143,080,819 bytes, 0 failures (13 shaders, 184 effect documents, 286 textures, 22 meshes); every file keeps its archive path in its name.
- Listing: `docs/anno1800/water/data/water-assets-1800.csv` (keeps every matched keyword per path), generated by `data\manifest-water-assets.py`; per-family rows in D3.5.

#### D3.2 Loader status per shipped water input

Measured from the 128-byte DDS header + DX10 header:

| file | header | viewer can upload it? |
|---|---|---|
| `effects/water/foam01_0.dds` | 349,700 B · 512² · 10 mips · DX10 BC7_UNORM | yes |
| `effects/water/beach_foam_0.dds` | 1,398,276 B · 1024² · 11 mips · BC7_UNORM | yes (different texture — not `cWaterFoamMap`) |
| `effects/underwater/underwater_heightmap_quarter_0.dds` | 349,700 B · 512² · 10 mips · BC7_UNORM | yes |
| `effects/noise/noise01_0.dds` | 16,532 B · 128² · 1 mip · BC7_UNORM | yes |
| `effects/noise/noise_tex_3_16_0.dds` | 404 B · 16² · 1 mip · BC7_UNORM | yes |
| `effects/water/caustics.dds` | 87,536 B · 256² · 9 mips · DXT5 (BC3) | yes — but no live consumer (`OCEAN.md` §0.1 C15) |
| `effects/noise/perlin_noise.dds` | 43,816 B · 64² · 7 mips · fourCC 0x71 = A16B16G16R16F | no at audit time (`RawDds.cs:50-58` no legacy case; `GpuTextureDecode.cs:109-111` demanded DX10). Closed same day: `RawDds` carries `dwDepth` and legacy formats; `ReportWaterInputs` prints `cPerlinNoiseTex R16G16B16A16_Float 64x64 7 level(s) 43,816 B reader accepts` |
| `effects/noise/noise_3d.dds` | 299,721 B · 64³ volume · 7 mips · uncompressed 8 bpp luminance | now `R8_UNorm 64x64x64 7 level(s) 299,721 B reader accepts` via `UploadRawDdsVolume` |
| `effects/water/waves_small_xz.dds`, `_y.dds` | 12,583,060 B each · 512×512×48 volume · 1 mip · DX10 BC6H_SF16 | `BC6H_Sf16 512x512x48 1 level(s) 12,583,060 B reader accepts`; structural check 512²/16·16·48 = 12,582,912 + 148 header. **UNVERIFIED (2026-11-14):** BC formats are not legal for `Texture3D`; device-accepted format must be confirmed with `--debug-device` (layout check is header arithmetic, not device creation) |

- Acceptance rule: per level per slice, implied byte count = payload exactly (BC7 349,572; BC6H 12,582,912 + 148; R8 64³+32³+…+1³ = 299,593 + 128; perlin 8 B/texel over 7 levels = 43,688 + 128). Run prints `shipped inputs: 5/5 parse and match the layout the header implies`. A decode is finished only when structurally validated.

#### D3.3 Waterfall data inventory

| fact | count | how |
|---|---|---|
| `.cfg` files in the install | 7,927 | read every one for `waterfall` |
| `.cfg` whose file name carries `waterfall` | 6 | the effect objects |
| `.cfg` that mention `waterfall` in text | 78 | 6 named + 72 others |
| …that name a waterfall particle document | 51 | 27 mention the word without playing one |
| `.rdp` whose name carries `waterfall` | 20 | 2,909,114 B, 2,349 particles, 179,348 ticks |
| …named by ≥1 shipped `.cfg` | 14 | the audit's 182 emitter rows |
| …named by no `.cfg` | 6 | `waterfall_bottom_flow`, `waterfall_falling_white_middle`, `waterfall_falling_white_top`, `waterfall/hit_bottom`, `waterfall/hit_bottom_02`, `waterfall_middle_spray` |
| islands in the install | 301 | |
| islands that place a waterfall asset | 100 | `assets.xml` GUID → `.cfg`, then the island's `gamedata.data` |
| waterfall placements | 3,113 | (`WATER-AUDIT`: 3,113 visual + 1,652 sound-only = 4,765 objects) |
| particle streams those placements play | 8,749 | placements × emitters of the selected config |

Ambiguity kept: D1.8 counts 4,765 waterfall placements (all objects) and 3,093 × `waterfall` `[VisualObject]`; this table counts 3,113 visual placements.

| config | bytes | Center | Extent | Radius | emitters | distinct `.rdp` |
|---|---:|---|---|---|---:|---:|
| `effects/water/waterfall_01.cfg` | 6,600 | 0.563978, 2.46506, −0.029898 | 1.562978, 6.028492, 1.693699 | 6.454009 | 5 | 3 |
| `effects/water/waterfall_01_bttm.cfg` | 3,883 | 1.652084, 2.380954, 0.031942 | 3.960287, 3.516716, 2.896043 | 6.036408 | 3 | 3 |
| `effects/water/waterfall_02_bttm.cfg` | 1,660 | same as `_01_bttm` | same as `_01_bttm` | 6.036408 | 1 | 1 |
| `effects/water/waterfall_03_bttm.cfg` | 2,809 | 0.120008, 0.089856, 0.008326 | 0.864153, 0.568848, 1.222642 | 1.601625 | 2 | 2 |
| `dlc06/graphics/effects/water/waterfall_01_darker.cfg` | 6,636 | same as `_01` | same as `_01` | 6.454009 | 5 | 3 |
| `effects/animated/waterfall_01.cfg` | 6,302 | −2.143782, 3.774853, −0.554913 | 3.788941, 4.449318, 2.30745 | 6.283059 | 3 | 3 |

- `waterfall_01.cfg` box = sibling `.ifo` `BoundingBox` (`waterfall_01.ifo`: position `0.5639783, 2.46506, −0.029898`, extents `1.562978, 6.028492, 1.693699`). (Source text says `_01` and `_01_bttm`/`_02_bttm` carry the same Center/Extent; the table shows `_01_bttm` differs from `_01`. Kept as written.) `_03_bttm` box ten times smaller; `_02_bttm` reuses `_01_bttm`'s box — bottom spray of the same fall.
- `effects/animated/waterfall_01.cfg` is placed by no island: texture-sheet variant (`waterfall_01.rdm` + three `waterfall_foam*` documents).

| placements | config |
|---|---|
| 1,308 | `effects/water/waterfall_03_bttm.cfg` |
| 831 | `effects/water/waterfall_01.cfg` |
| 527 | `effects/water/waterfall_02_bttm.cfg` |
| 392 | `effects/water/waterfall_01_bttm.cfg` |
| 55 | `dlc06/graphics/effects/water/waterfall_01_darker.cfg` |

- `waterfall_03_bttm.cfg` (three-second bottom splash) is most placed; full fall `waterfall_01.cfg` (six emitter streams) 831.
- Scan of all 387 `.a7m` bundles (both members, UTF-16 and ASCII): 0 occurrences of `waterfall`; placed as asset GUIDs; `assets.xml` resolves them (`VisualObject 'waterfall'`, `VisualSoundEmitter 'Waterfall_Sound'`, `AudioSpots 'Spot_Waterfall_*'`).
- Per-island placements: `data\water-splines-1800.csv.waterfalls.csv`; per-document derived table (frames, ms/frame, particles, ticks, lifetime, mean accel y, max speed, spawn cloud): `WATERFALL-EFFECT-DATA` §7 (not folded in).
- Not particle streams, no pass: `animated/waterfall_01.cfg` + `waterfall_01.rdm` (1,748 B), `waterfall_foam_01.rdm` (1,272 B), `fallin_water_plane.rdm` (1,039 B); texture ladder `waterfall_diff`, `waterfall_flowmap`, `waterfall_flowmap02`, `waterfall_foam`, `waterfall_mask`, `waterplane_mask`, each `_0.dds` 349,700 B down to `_4.dds` 1,540 B (a flow map scrolled by time). See `EFFECTS.md` §12.

#### D3.4 Water-generated documents

- DATA §4.1: "Four water-named documents ship" (`Water`/`River`/`RiverGrid`-style `gamedata` blocks counted under `WATER-AUDIT`); ambient family `data/config/engine/ambientsettings/local/` (8 water documents used by islands, D1, plus weather ambients `moderate_01_uncle_rain`, `…_rain_heavy`, `…_jailer_fog`, `fpp_storm_test`).
- WATER-ASSETS lists the 4 water-named documents as the underwater XMLs (D3.5, last group). The two descriptions of "four documents" differ; both kept.

#### D3.5 Asset listing (WATER-ASSETS-2026-11-11, verbatim rows)

Generated from `docs/anno1800/water/data/water-assets-1800.csv` (archive index filtered by the 13 keywords). Nothing dropped; groups partition the sweep. A path can match several keywords (`keywords` column). Paths matching only because an island is named `…_river_01` are the last group.

##### D3.5 — Totals

| family | files | bytes |
|---|---|---|
| texture | 20626 | 3,115,145,542 |
| other .ctt | 14712 | 988,230,520 |
| other .data | 96 | 837,344,503 |
| mesh | 7438 | 722,452,415 |
| effect .dds | 286 | 134,564,607 |
| other .a7m | 43 | 124,452,598 |
| effect .rdp | 62 | 7,882,763 |
| object | 766 | 6,008,933 |
| other .a7t | 10 | 1,612,469 |
| other .fc | 19 | 823,185 |
| shader.fx | 10 | 251,897 |
| other .a7te | 10 | 224,542 |
| other .a7minfo | 43 | 181,305 |
| effect .cfg | 42 | 173,892 |
| effect .bfg | 38 | 107,224 |
| other .brp | 97 | 47,304 |
| effect .rdm | 22 | 41,740 |
| effect .ifo | 42 | 37,720 |
| other .pyc | 3 | 28,176 |
| other .py | 3 | 27,627 |
| shader.fxh | 3 | 20,976 |
| other .a7tinfo | 10 | 12,582 |
| other  | 2 | 5,198 |
| document | 4 | 2,657 |
| other .portraitcamright | 2 | 264 |
| other .txt | 1 | 183 |
| other .portraitcamleft | 1 | 132 |
| other .portraitcam | 1 | 132 |

**44392 distinct paths.**

##### D3.5 — Shader pipeline (13 file(s))

| bytes | path |
|---|---|
| 25,716 | `data/shaders/fx/model_planet_water.fx` |
| 27,826 | `data/shaders/fx/model_water.fx` |
| 8,408 | `data/shaders/fx/underwater.fx` |
| 15,477 | `data/shaders/fx/underwater_builder.fx` |
| 10,439 | `data/shaders/fx/water_cluster_flow.fx` |
| 33,491 | `data/shaders/fx/water_effects.fx` |
| 55,548 | `data/shaders/fx/water_inland_water.fx` |
| 57,960 | `data/shaders/fx/water_ocean.fx` |
| 13,423 | `data/shaders/fx/water_physical_waves.fx` |
| 3,609 | `data/shaders/fx/water_reflection.fx` |
| 1,508 | `data/shaders/include/constants_inland_water.fxh` |
| 2,775 | `data/shaders/include/constants_water.fxh` |
| 16,693 | `data/shaders/include/functions_water.fxh` |

##### D3.5 — Effect documents (184 file(s))

| bytes | path |
|---|---|
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.bfg` |
| 2,462 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.ifo` |
| 1,799 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.rdp` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.bfg` |
| 2,468 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.bfg` |
| 2,494 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.bfg` |
| 2,490 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.ifo` |
| 1,799 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.rdp` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.bfg` |
| 2,321 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.cfg` |
| 910 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.bfg` |
| 2,482 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.bfg` |
| 2,319 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.bfg` |
| 2,322 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.bfg` |
| 2,323 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.cfg` |
| 911 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.ifo` |
| 456 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.bfg` |
| 3,430 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.ifo` |
| 3,160 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines.rdp` |
| 3,167 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines_medium.rdp` |
| 3,166 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines_small.rdp` |
| 3,736 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest.rdp` |
| 5,849 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi.rdp` |
| 5,856 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi_medium.rdp` |
| 5,855 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi_small.rdp` |
| 2,045 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_single.rdp` |
| 5,707 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular.rdp` |
| 3,766 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_double.rdp` |
| 5,714 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_medium.rdp` |
| 5,713 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_small.rdp` |
| 248 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.bfg` |
| 2,166 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.cfg` |
| 930 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.ifo` |
| 369,391 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.rdp` |
| 248 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.bfg` |
| 2,171 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.cfg` |
| 929 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.ifo` |
| 640,759 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.rdp` |
| 17,136 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.bfg` |
| 14,180 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.cfg` |
| 867 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.ifo` |
| 4,992 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.bfg` |
| 14,458 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.cfg` |
| 863 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.ifo` |
| 8,800 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.bfg` |
| 3,936 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.cfg` |
| 827 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.ifo` |
| 8,800 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.bfg` |
| 3,945 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.cfg` |
| 867 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.ifo` |
| 10,480 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.bfg` |
| 3,942 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.cfg` |
| 871 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.ifo` |
| 376 | `data/dlc06/graphics/effects/water/waterfall_01_darker.bfg` |
| 6,636 | `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` |
| 923 | `data/dlc06/graphics/effects/water/waterfall_01_darker.ifo` |
| 320 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.bfg` |
| 5,129 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.cfg` |
| 1,030 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.ifo` |
| 5,712 | `data/graphics/effects/animated/water_flow_plane.bfg` |
| 3,534 | `data/graphics/effects/animated/water_flow_plane.cfg` |
| 809 | `data/graphics/effects/animated/water_flow_plane.ifo` |
| 40,624 | `data/graphics/effects/animated/waterfall_01.bfg` |
| 6,302 | `data/graphics/effects/animated/waterfall_01.cfg` |
| 801 | `data/graphics/effects/animated/waterfall_01.ifo` |
| 240 | `data/graphics/effects/debris/splash01.bfg` |
| 1,406 | `data/graphics/effects/debris/splash01.cfg` |
| 882 | `data/graphics/effects/debris/splash01.ifo` |
| 240 | `data/graphics/effects/debris/splash02.bfg` |
| 1,406 | `data/graphics/effects/debris/splash02.cfg` |
| 882 | `data/graphics/effects/debris/splash02.ifo` |
| 240 | `data/graphics/effects/debris/splash03.bfg` |
| 1,406 | `data/graphics/effects/debris/splash03.cfg` |
| 882 | `data/graphics/effects/debris/splash03.ifo` |
| 240 | `data/graphics/effects/debris/splash04.bfg` |
| 1,406 | `data/graphics/effects/debris/splash04.cfg` |
| 881 | `data/graphics/effects/debris/splash04.ifo` |
| 240 | `data/graphics/effects/debris/splash05.bfg` |
| 1,406 | `data/graphics/effects/debris/splash05.cfg` |
| 882 | `data/graphics/effects/debris/splash05.ifo` |
| 344 | `data/graphics/effects/military/explosions/explosion_01_water.bfg` |
| 4,255 | `data/graphics/effects/military/explosions/explosion_01_water.cfg` |
| 879 | `data/graphics/effects/military/explosions/explosion_01_water.ifo` |
| 280 | `data/graphics/effects/military/explosions/water_impact_01.bfg` |
| 2,934 | `data/graphics/effects/military/explosions/water_impact_01.cfg` |
| 925 | `data/graphics/effects/military/explosions/water_impact_01.ifo` |
| 600 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.bfg` |
| 12,919 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.cfg` |
| 1,482 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.ifo` |
| 744 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.bfg` |
| 11,299 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.cfg` |
| 1,478 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.ifo` |
| 312 | `data/graphics/effects/misc/first_person_water_spray.bfg` |
| 4,916 | `data/graphics/effects/misc/first_person_water_spray.cfg` |
| 927 | `data/graphics/effects/misc/first_person_water_spray.ifo` |
| 1,189,013 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01.rdp` |
| 102,335 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_02.rdp` |
| 6,595 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_flames.rdp` |
| 11,238 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_water.rdp` |
| 167,799 | `data/graphics/effects/particles/fire_explosion/hits_fragment/very_large_area_water_miss_01.rdp` |
| 32,152 | `data/graphics/effects/particles/fire_explosion/hits_fragment/very_large_area_water_miss_02.rdp` |
| 411,174 | `data/graphics/effects/particles/water/snow_flakes_slow_fall.rdp` |
| 109,410 | `data/graphics/effects/particles/water/water_effect.rdp` |
| 6,948 | `data/graphics/effects/particles/water/water_effect_animals_01.rdp` |
| 4,949 | `data/graphics/effects/particles/water/water_effect_animals_01_distortion.rdp` |
| 5,001 | `data/graphics/effects/particles/water/water_effect_animals_01_looped.rdp` |
| 551,634 | `data/graphics/effects/particles/water/water_effect_animals_02.rdp` |
| 468,748 | `data/graphics/effects/particles/water/water_fountain01.rdp` |
| 85,287 | `data/graphics/effects/particles/water/water_ship_walk_01.rdp` |
| 4,914 | `data/graphics/effects/particles/water/water_shot_miss_01.rdp` |
| 40,873 | `data/graphics/effects/particles/water/water_shot_miss_01_02.rdp` |
| 19,811 | `data/graphics/effects/particles/water/water_shot_miss_01_03.rdp` |
| 7,871 | `data/graphics/effects/particles/water/water_splash_01.rdp` |
| 77,548 | `data/graphics/effects/particles/water/water_splash_large_01.rdp` |
| 198,107 | `data/graphics/effects/particles/water/water_splash_large_we_01.rdp` |
| 14,862 | `data/graphics/effects/particles/water/water_spray_farms.rdp` |
| 19,699 | `data/graphics/effects/particles/water/water_spray_farms2.rdp` |
| 75,766 | `data/graphics/effects/particles/water/water_spray_farms2_p02.rdp` |
| 34,830 | `data/graphics/effects/particles/water/water_spray_farms_fog.rdp` |
| 3,498 | `data/graphics/effects/particles/water/water_wave_ship_move_01_loop.rdp` |
| 277,296 | `data/graphics/effects/particles/water/waterfall/waterfall_bottom_vapor.rdp` |
| 55,436 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white.rdp` |
| 48,574 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_bottom.rdp` |
| 200,556 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_middle.rdp` |
| 213,886 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_top.rdp` |
| 76,573 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom.rdp` |
| 33,072 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_02.rdp` |
| 76,573 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_new.rdp` |
| 33,072 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_new_02.rdp` |
| 50,295 | `data/graphics/effects/particles/water/waterfall/waterfall_stream_top.rdp` |
| 4,162 | `data/graphics/effects/particles/water/waterfall_bottom_flow.rdp` |
| 445,962 | `data/graphics/effects/particles/water/waterfall_bottom_foam.rdp` |
| 55,007 | `data/graphics/effects/particles/water/waterfall_bottom_fog.rdp` |
| 48,574 | `data/graphics/effects/particles/water/waterfall_falling_white_bottom_new.rdp` |
| 55,436 | `data/graphics/effects/particles/water/waterfall_falling_white_new.rdp` |
| 119,121 | `data/graphics/effects/particles/water/waterfall_foam.rdp` |
| 97,373 | `data/graphics/effects/particles/water/waterfall_foam_02.rdp` |
| 43,646 | `data/graphics/effects/particles/water/waterfall_foam_wave.rdp` |
| 265,094 | `data/graphics/effects/particles/water/waterfall_middle_spray.rdp` |
| 709,406 | `data/graphics/effects/particles/water/waterfall_top_spray.rdp` |
| 3,859 | `data/graphics/effects/underwater/underwater_grasspatch01.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_grasspatch01.ifo` |
| 5,386 | `data/graphics/effects/underwater/underwater_stone01.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone01.ifo` |
| 3,875 | `data/graphics/effects/underwater/underwater_stone02.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone02.ifo` |
| 4,869 | `data/graphics/effects/underwater/underwater_stone03.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone03.ifo` |
| 184 | `data/graphics/effects/water/snow.bfg` |
| 1,220 | `data/graphics/effects/water/snow.cfg` |
| 757 | `data/graphics/effects/water/snow.ifo` |
| 248 | `data/graphics/effects/water/splash_bird_vs_fish.bfg` |
| 1,637 | `data/graphics/effects/water/splash_bird_vs_fish.cfg` |
| 923 | `data/graphics/effects/water/splash_bird_vs_fish.ifo` |
| 280 | `data/graphics/effects/water/splash_fish_vs_fish.bfg` |
| 3,231 | `data/graphics/effects/water/splash_fish_vs_fish.cfg` |
| 932 | `data/graphics/effects/water/splash_fish_vs_fish.ifo` |
| 376 | `data/graphics/effects/water/waterfall_01.bfg` |
| 6,600 | `data/graphics/effects/water/waterfall_01.cfg` |
| 923 | `data/graphics/effects/water/waterfall_01.ifo` |
| 248 | `data/graphics/effects/water/waterfall_01_bttm.bfg` |
| 3,883 | `data/graphics/effects/water/waterfall_01_bttm.cfg` |
| 803 | `data/graphics/effects/water/waterfall_01_bttm.ifo` |
| 184 | `data/graphics/effects/water/waterfall_02_bttm.bfg` |
| 1,660 | `data/graphics/effects/water/waterfall_02_bttm.cfg` |
| 803 | `data/graphics/effects/water/waterfall_02_bttm.ifo` |
| 216 | `data/graphics/effects/water/waterfall_03_bttm.bfg` |
| 2,809 | `data/graphics/effects/water/waterfall_03_bttm.cfg` |
| 809 | `data/graphics/effects/water/waterfall_03_bttm.ifo` |
| 256,105 | `data/jp/graphics/effects/buildings/fireworks/fireworks_ship_water.rdp` |

##### D3.5 — Water textures (286 file(s))

| bytes | path |
|---|---|
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_4.dds` |
| 5,592,580 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_0.dds` |
| 1,398,276 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_1.dds` |
| 349,700 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_2.dds` |
| 349,700 | `data/graphics/effects/animated/still_water_flowmap_0.dds` |
| 87,556 | `data/graphics/effects/animated/still_water_flowmap_1.dds` |
| 22,020 | `data/graphics/effects/animated/still_water_flowmap_2.dds` |
| 5,636 | `data/graphics/effects/animated/still_water_flowmap_3.dds` |
| 1,540 | `data/graphics/effects/animated/still_water_flowmap_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_diff_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_diff_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_diff_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_diff_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_diff_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_flowmap02_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_flowmap02_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_flowmap02_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_flowmap02_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_flowmap02_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_flowmap_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_flowmap_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_flowmap_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_flowmap_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_flowmap_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_foam_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_foam_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_foam_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_foam_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_foam_4.dds` |
| 174,904 | `data/graphics/effects/animated/waterfall_mask_0.dds` |
| 43,832 | `data/graphics/effects/animated/waterfall_mask_1.dds` |
| 11,064 | `data/graphics/effects/animated/waterfall_mask_2.dds` |
| 2,872 | `data/graphics/effects/animated/waterfall_mask_3.dds` |
| 824 | `data/graphics/effects/animated/waterfall_mask_4.dds` |
| 174,904 | `data/graphics/effects/animated/waterplane_mask_0.dds` |
| 43,832 | `data/graphics/effects/animated/waterplane_mask_1.dds` |
| 11,064 | `data/graphics/effects/animated/waterplane_mask_2.dds` |
| 2,872 | `data/graphics/effects/animated/waterplane_mask_3.dds` |
| 824 | `data/graphics/effects/animated/waterplane_mask_4.dds` |
| 22,020 | `data/graphics/effects/cloth/clothripple01_1404_0.dds` |
| 5,636 | `data/graphics/effects/cloth/clothripple01_1404_1.dds` |
| 1,540 | `data/graphics/effects/cloth/clothripple01_1404_2.dds` |
| 516 | `data/graphics/effects/cloth/clothripple01_1404_3.dds` |
| 260 | `data/graphics/effects/cloth/clothripple01_1404_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_4.dds` |
| 1,398,276 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_0.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_1.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_2.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_3.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_4.dds` |
| 1,398,276 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_0.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_1.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_2.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_3.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_4.dds` |
| 16,512 | `data/graphics/effects/environment/rainsplash.dds` |
| 1,048,704 | `data/graphics/effects/environment/rainsplash2_bump.dds` |
| 599,328 | `data/graphics/effects/environment/splash.dds` |
| 207,716 | `data/graphics/effects/environment/splash_0.dds` |
| 53,636 | `data/graphics/effects/environment/splash_1.dds` |
| 15,588 | `data/graphics/effects/environment/splash_2.dds` |
| 86,144 | `data/graphics/effects/inland_waters/ripples.dds` |
| 874,036 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_0.dds` |
| 218,676 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_1.dds` |
| 54,836 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_2.dds` |
| 13,876 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_3.dds` |
| 3,636 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_4.dds` |
| 1,136,212 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_0.dds` |
| 284,244 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_1.dds` |
| 71,252 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_2.dds` |
| 18,004 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_3.dds` |
| 4,692 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_4.dds` |
| 961,428 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_0.dds` |
| 240,532 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_1.dds` |
| 60,308 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_2.dds` |
| 15,252 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_3.dds` |
| 3,988 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_4.dds` |
| 349,780 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_0.dds` |
| 87,636 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_1.dds` |
| 22,100 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_2.dds` |
| 5,716 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_3.dds` |
| 1,620 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_4.dds` |
| 3,320,900 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_0.dds` |
| 830,532 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_1.dds` |
| 207,940 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_2.dds` |
| 52,292 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_3.dds` |
| 13,380 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_4.dds` |
| 3,146,116 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_0.dds` |
| 786,820 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_1.dds` |
| 196,996 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_2.dds` |
| 49,540 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_3.dds` |
| 12,676 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_4.dds` |
| 874,036 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_0.dds` |
| 218,676 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_1.dds` |
| 54,836 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_2.dds` |
| 13,876 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_3.dds` |
| 3,636 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_4.dds` |
| 349,700 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_0.dds` |
| 87,556 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_1.dds` |
| 22,020 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_2.dds` |
| 5,636 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_3.dds` |
| 1,540 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_4.dds` |
| 349,700 | `data/graphics/effects/underwater/terrain_part3_0.dds` |
| 87,556 | `data/graphics/effects/underwater/terrain_part3_1.dds` |
| 22,020 | `data/graphics/effects/underwater/terrain_part3_2.dds` |
| 5,636 | `data/graphics/effects/underwater/terrain_part3_3.dds` |
| 1,540 | `data/graphics/effects/underwater/terrain_part3_4.dds` |
| 22,020 | `data/graphics/effects/underwater/tint_partial02_part_0.dds` |
| 5,636 | `data/graphics/effects/underwater/tint_partial02_part_1.dds` |
| 1,540 | `data/graphics/effects/underwater/tint_partial02_part_2.dds` |
| 516 | `data/graphics/effects/underwater/tint_partial02_part_3.dds` |
| 260 | `data/graphics/effects/underwater/tint_partial02_part_4.dds` |
| 22,369,796 | `data/graphics/effects/underwater/underwater_heightmap_0.dds` |
| 5,592,580 | `data/graphics/effects/underwater/underwater_heightmap_1.dds` |
| 1,398,276 | `data/graphics/effects/underwater/underwater_heightmap_2.dds` |
| 349,700 | `data/graphics/effects/underwater/underwater_heightmap_3.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_4.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_0.dds` |
| 22,020 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_1.dds` |
| 5,636 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_2.dds` |
| 1,540 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_3.dds` |
| 516 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_4.dds` |
| 349,700 | `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_quarter_1.dds` |
| 22,020 | `data/graphics/effects/underwater/underwater_heightmap_quarter_2.dds` |
| 5,636 | `data/graphics/effects/underwater/underwater_heightmap_quarter_3.dds` |
| 1,540 | `data/graphics/effects/underwater/underwater_heightmap_quarter_4.dds` |
| 349,700 | `data/graphics/effects/water/algae_0.dds` |
| 87,556 | `data/graphics/effects/water/algae_1.dds` |
| 22,020 | `data/graphics/effects/water/algae_2.dds` |
| 5,636 | `data/graphics/effects/water/algae_3.dds` |
| 1,540 | `data/graphics/effects/water/algae_4.dds` |
| 349,700 | `data/graphics/effects/water/algae_norm_0.dds` |
| 87,556 | `data/graphics/effects/water/algae_norm_1.dds` |
| 22,020 | `data/graphics/effects/water/algae_norm_2.dds` |
| 5,636 | `data/graphics/effects/water/algae_norm_3.dds` |
| 1,540 | `data/graphics/effects/water/algae_norm_4.dds` |
| 1,398,276 | `data/graphics/effects/water/beach_foam_0.dds` |
| 87,536 | `data/graphics/effects/water/caustics.dds` |
| 65,664 | `data/graphics/effects/water/coast_waves.dds` |
| 1,048,756 | `data/graphics/effects/water/duckweed_0.dds` |
| 262,324 | `data/graphics/effects/water/duckweed_1.dds` |
| 65,716 | `data/graphics/effects/water/duckweed_2.dds` |
| 16,564 | `data/graphics/effects/water/duckweed_3.dds` |
| 4,276 | `data/graphics/effects/water/duckweed_4.dds` |
| 1,048,756 | `data/graphics/effects/water/duckweed_norm_0.dds` |
| 262,324 | `data/graphics/effects/water/duckweed_norm_1.dds` |
| 65,716 | `data/graphics/effects/water/duckweed_norm_2.dds` |
| 16,564 | `data/graphics/effects/water/duckweed_norm_3.dds` |
| 4,276 | `data/graphics/effects/water/duckweed_norm_4.dds` |
| 349,700 | `data/graphics/effects/water/foam01_0.dds` |
| 1,398,276 | `data/graphics/effects/water/foam_0.dds` |
| 349,700 | `data/graphics/effects/water/foam_1.dds` |
| 87,556 | `data/graphics/effects/water/foam_2.dds` |
| 22,020 | `data/graphics/effects/water/foam_3.dds` |
| 5,636 | `data/graphics/effects/water/foam_4.dds` |
| 1,540 | `data/graphics/effects/water/foam_noise_0.dds` |
| 660 | `data/graphics/effects/water/foam_ramp_0.dds` |
| 65,664 | `data/graphics/effects/water/noise.dds` |
| 349,652 | `data/graphics/effects/water/particles_foam.dds` |
| 1,396,864 | `data/graphics/effects/water/particles_spray.dds` |
| 1,573,060 | `data/graphics/effects/water/particles_spray2_0.dds` |
| 348,288 | `data/graphics/effects/water/ripples.dds` |
| 349,780 | `data/graphics/effects/water/water_animated_0.dds` |
| 87,636 | `data/graphics/effects/water/water_animated_1.dds` |
| 22,100 | `data/graphics/effects/water/water_animated_2.dds` |
| 5,716 | `data/graphics/effects/water/water_animated_3.dds` |
| 1,620 | `data/graphics/effects/water/water_animated_4.dds` |
| 87,556 | `data/graphics/effects/water/water_plane_01_norm_0.dds` |
| 22,020 | `data/graphics/effects/water/water_plane_01_norm_1.dds` |
| 5,636 | `data/graphics/effects/water/water_plane_01_norm_2.dds` |
| 1,540 | `data/graphics/effects/water/water_plane_01_norm_3.dds` |
| 516 | `data/graphics/effects/water/water_plane_01_norm_4.dds` |
| 87,556 | `data/graphics/effects/water/water_plane_02_norm_0.dds` |
| 22,020 | `data/graphics/effects/water/water_plane_02_norm_1.dds` |
| 5,636 | `data/graphics/effects/water/water_plane_02_norm_2.dds` |
| 1,540 | `data/graphics/effects/water/water_plane_02_norm_3.dds` |
| 516 | `data/graphics/effects/water/water_plane_02_norm_4.dds` |
| 349,653 | `data/graphics/effects/water/waves_001_0.dds` |
| 1,398,229 | `data/graphics/effects/water/waves_002_0.dds` |
| 1,398,229 | `data/graphics/effects/water/waves_003_0.dds` |
| 12,583,060 | `data/graphics/effects/water/waves_small_xz.dds` |
| 12,583,060 | `data/graphics/effects/water/waves_small_y.dds` |

##### D3.5 — Effect meshes (22 file(s))

- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/1x1_water_plane.rdm` (3,464 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/cutout_irrigation_channel_tripple_corner_bassin_01_lod0.rdm` (921 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/irrigation_channel_tripple_corner_bassin_01_lod0.rdm` (5,437 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/irrigation_system_water_plane_solid_lod0.rdm` (916 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_01_low002.rdm` (1,534 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood.rdm` (1,413 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_big_lod0.rdm` (2,834 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_lod0.rdm` (1,534 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_side_lod0.rdm` (2,727 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_3way_01_lod0.rdm` (1,162 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_cross_01_lod0.rdm` (1,223 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_curv_01_lod0.rdm` (1,024 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_end_01_lod0.rdm` (885 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_long_01_lod0.rdm` (1,066 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_short_01_lod0.rdm` (887 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_single_01_lod0.rdm` (888 B)
- `data/graphics/effects/animated/waterfall_01.rdm` (1,748 B)
- `data/graphics/effects/animated/waterfall_foam_01.rdm` (1,272 B)
- `data/graphics/effects/decals/water_decals/rdm/water_decal_01.rdm` (3,402 B)
- `data/graphics/effects/decals/water_decals/rdm/water_decal_02.rdm` (1,617 B)
- `data/graphics/effects/water/fallin_water_plane.rdm` (1,039 B)
- `data/graphics/effects/water/prop_water_decal.rdm` (4,747 B)

##### D3.5 — Island data matched by island name (41276 file(s))

These are `.ctt`/`.a7m`/`.rd3d.data` members of islands whose own name contains a water
keyword (`moderate_l_01_river_01`, …). They are not water assets in themselves; they are the
islands whose water the other files describe, and their per-island water is in
`water-islands-1800.csv`.

##### D3.5 — Water-named documents (4)

- `data/config/engine/underwater/underwater.xml` (1,788 B)
- `data/dlc03/graphics/landscape/terrain/arctic/p_underwater_01.xml` (167 B)
- `data/graphics/landscape/terrain/moderate/m_underwater_01.xml` (354 B)
- `data/graphics/landscape/terrain/terra/t_underwater_01.xml` (348 B)

---

### D4. Constants: XML → struct → GPU

#### D4.1 The trace (2026-11-08, instruction-read; second method = 2026-11-14 capture fit, captures §D)

Project `ghproj_claude_set`; each row = address + store that proves it. Read-level statements were single-method when written.

`water manager + 0x4680` (`DAT_1462bc748`), allocated `0x20220` bytes at `0x141ec261b`, constructed by `FUN_141d157b0(obj, &a, &b, &c)`. Caller `FUN_141ec2550` (vtable slot `0x1452067e0`) passes literals; constructor stores the same values at `0x141d157f2..0x141d15868`, then copies its arguments over them at `0x141d15981..0x141d159bc`.

| float index | byte offset | value | used as |
|---:|---:|---:|---|
| 0 | 0x00 | 4096 | patch scale; `cOceanPatchLength` |
| 1 | 0x04 | 0.00390625 | `cDisplacementScale` |
| 2 | 0x08 | 1.4 | `cChoppyScale` |
| 3 | 0x0c | 2.6 | `cPerlinSize` |
| 4 | 0x10 | 0.3 | perlin movement speed |
| 5..7 | 0x14 | 35, 39, 46 | `cPerlinAmplitude` |
| 8..10 | 0x20 | 2, 2.2, 2.6 | `cPerlinGradient` |
| 11..13 | 0x2c | 0.45, 0.23, 1.09 | `cPerlinOctave` |
| 14..18 | 0x38 | 0.33, 250, 1, 1000, 0 | first wave set (`&b`) |
| 19..23 | 0x4c | 0.35, 900, 0.3, 1000, 13 | second wave set (`&c`) |

`cbOceanFFT` — `FUN_141daaf70` (`0x48` field bytes from `renderer + 0xa0`; block is 80 B):

| shader field (`constants_water.fxh:28-42`) | store | formula | value |
|---|---|---|---:|
| `cPerlinAmplitude` | `+0xa0` | `sim[5..7]` | 35, 39, 46 |
| `cTexelLengthX2` | `+0xac` | `sim[0]/512 + sim[0]/512` | 16 |
| `cPerlinOctave` | `+0xb0` | `sim[11..13]` | 0.45, 0.23, 1.09 |
| `cUVScale` | `+0xbc` | `1 / (sim[1] * sim[0])` | 0.0625 |
| `cPerlinGradient` | `+0xc0` | `sim[8..10]` | 2, 2.2, 2.6 |
| `cPerlinSize` | `+0xcc` | `sim[3]` | 2.6 |
| `cUVOffset` | `+0xd0` | literal `0x3a800000` | 0.0009765625 |
| `cWaveTime` | `+0xd4` | `renderer + 0x40` (clock) | run time |
| `cChoppyScale` | `+0xd8` | `sim[2]` | 1.4 |
| `cGridLen` | `+0xdc` | `512 / sim[0]` | 0.125 |
| `cDisplacementScale` | `+0xe0` | `sim[1]` | 0.00390625 |
| `cWaterInfoDebugMode` | `+0xe4` | `renderer + 0x44` | −1.0 measured |

`cbHeightMapInit` — `FUN_141d18260`, stores at `0x141d18343..0x141d18372`: `cOceanPatchLength = sim[0]`, `cWaveAmplitude = sim[0x13] * (float 0x322bcc77)` (= 1e-8), `cWaveWindSpeed = sim[0x14]`, `cWaveWindDamping = sim[0x15]`, `cWaveMinSize = sim[0x16]`, `cWaveSeed = sim[0x17] * 10`.

`cbOceanFFTPerCall` — `FUN_141d1aa10` (0x9c field bytes from `this + 0x88`; block is 160 B). Per cascade entry `c` (stride 0x24; `c[0],c[1]` world xz, `c[2]` size, `c[3]` LOD level):
- `s = c[2] / (settings(0x1462bc5e8)+0xfc >> c[3])`
- `cMtxOceanLocal` (`+0x88`) = identity at `0x145e64e90` with x/z scaled by `s`, y zeroed
- `cMtxOceanWorld` (`+0xc8`) = identity with translation `(c[0], 0, c[1])`
- `cUVBase` (`+0x108`) = `(c[0], c[1]) / (sim[1]*sim[0]) * sim[3]`
- `cPerlinMovement` (`+0x110`) = `clock * (-1, 0) * sim[4]`
- `cLocalEye` (`+0x118`) = origin through the inverse (`FUN_141fb2000`) of world × the matrix at `DAT_1462bc808 + 0x158`

Fields refreshed from the water manager every frame — `FUN_141ec4e80` (vtable slot `0x145206808`) compares and copies, sets dirty flag `sim + 0x68`:

| water manager (`DAT_1462bc748`) | simulation | shader slot |
|---|---|---|
| `+0x140` | `+0x4c` (`sim[0x13]`) | `cWaveAmplitude` |
| `+0x144` | `+0x08` (`sim[2]`) | `cChoppyScale` |
| `+0x148` | `+0x50` (`sim[0x14]`) | `cWaveWindSpeed` |
| `+0x14c` | `+0x54` (`sim[0x15]`) | `cWaveWindDamping` |
| `+0x150` (int) | `+0x5c` (`sim[0x17]`) | `cWaveSeed` |
| `DAT_1462bc7c8 + 0x2c, +0x30` | `+0x60` | wind vector (use not read) |

- Constructor wave values are defaults; live values come from the manager block, which matches ambient `<Water>` field for field (INFERRED at the time; capture fit is the second method): `+0x13c` WindStrength (`CAmbientSettings+0xb2c`), `+0x140` WaveAmplitude, `+0x144` WaveChoppiness, `+0x148` WaveSize, `+0x14c` WindDamping, `+0x150` WaveSeed, `+0x154` ViewDepth, `+0x158` LightDepth, `+0x15c` Absorption, `+0x160` CausticsIntensity, `+0x164..+0x16c` deep colour, `+0x170..+0x178` shallow colour.
- Patch length (`sim[0]`) and `sim[0x16]` are not in this copy. Evidence: order and defaults (900 next to shipped `WaveSize` 800; 0.35 next to 0.25).
- `CAmbientSettings` `<Water>` map (`RENDER-FEATURE-INVENTORY.md:640-644`): `+0xb2c WindStrength, +0xb30 WaveAmplitude, +0xb34 WaveChoppiness, +0xb38 WaveSize, +0xb3c WindDamping, +0xb40 WaveSeed, +0xb44 ViewDepth, +0xb48 LightDepth, +0xb4c Absorption, +0xb50 CausticsIntensity, +0xb54 WaterColorDeep, +0xb60 WaterColorShallow`. No water-quality slot.

`cbWater` (`0x38` field bytes from `renderer + 0x58`, same function):
- `cWaterCausticsOffset` = `fract(t*0.04), fract(0), fract(t*0.04+0.5), fract(0.4)`, `t = *(DAT_1462bc7d0+0x4d60+0x34)/1000`
- `cWaterColorDeep` = `pow(manager[0x164..0x16c], 2.2)`; `cWaterColorShallow` = `pow(manager[0x170..0x178], 2.2)`
- `cWaterInfoCoord` = `1/w, 1/h` of the grid texture
- `fract` read as `x - floor(x)` assuming `0x144c0af48` is `floor` (not verified); capture confirms `w = 0.4` and `z = frac(x+0.5)` in 9/9 frames.

Dead ends: `FUN_141de8100` writes the same offsets but its object is the terrain bake pass (`RCX = RSI` in `TerrainBakePassExecute`, `0x141de7398`); `FUN_141e4ddd0` at `0x141e4e8cc..` copies 4×4 matrices.

#### D4.2 Constant-buffer layout, size, register per pass

Values built by `Environment/OceanFftConstants.cs`, printed every run. RDEF is authoritative.

| pass | cbuffer | register | space | size | layout (RDEF offsets) |
|---|---|---|---|---:|---|
| `InitWaveHeightMap` | `cbHeightMapInit` | b0 | 0 | 32 B | `cOceanPatchLength@0, cWaveAmplitude@4, cWaveWindSpeed@8, cWaveWindDamping@12, cWaveMinSize@16, cWaveSeed@20` |
| `InitWaveHeightMap` | `cbPerFrame` | b0 | 1 | 752 B | `cWindDirection@248` only |
| `UpdateWaveSpectrumCS` | `cbOceanFFT` | b0 | 0 | 80 B | `cPerlinAmplitude@0, cTexelLengthX2@12, cPerlinOctave@16, cUVScale@28, cPerlinGradient@32, cPerlinSize@44, cUVOffset@48, cWaveTime@52, cChoppyScale@56, cGridLen@60, cDisplacementScale@64, cWaterInfoDebugMode@68` |
| `FftCS1`, `FftCS2` | `cbFFTPerCall` | b0 | 0 | 32 B | `cThreadCount@0, cOStride@4, cIStride@8, cPStride@12, cPhaseBase@16` |
| `OceanFFTWrapUp`, `OceanGradients(2)` | `cbOceanFFT` | b0 | 0 | 80 B | as above |
| `WaterFFT_TriStrip/TriList` (pixel) | `cbOceanFFTPerCall` / `cbPerContext` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 / b3 | 0 | 160 / 32 / 80 / 64 B | PerCall: `cMtxOceanLocal@0, cMtxOceanWorld@64, cUVBase@128, cPerlinMovement@136, cLocalEye@144`; PerContext: `cViewport@0, cRenderPassHints@16` |
| same (vertex) | `cbOceanFFTPerCall` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 | 0 | 160 / 80 / 64 B | same layouts; `cbWater` declared but covered by no root range in the vertex stage |

- Viewer block: `ConstantBytes = 256`, `ConstantFloats = 56` (D3D12 256-byte CBV alignment).
- `cbWater` = 56 B of fields in a 64-byte block: `float4 cWaterCausticsOffset; float3 cWaterColorDeep; float cWaterPad0; float3 cWaterColorShallow; float cWaterPad1; float2 cWaterInfoCoord;`.

#### D4.3 Constant values as the GPU receives them

| shader constant | cbuffer | shipped value |
|---|---|---|
| `cWaterColorDeep` | `cbWater` | XML ^2.2: caribic (0.0784,0.2275,0.3961) → (0.003697,0.038473,0.130352); `Moderate_01` (0.054902,0.160784,0.270588) → (0.0016869,0.0179364,0.056374); `Colony_02` → (0.00055,0.0189724,0.0292078) |
| `cWaterColorShallow` | `cbWater` | XML ^2.2: caribic → (0.0247132,0.7459998,0.8524374); `Moderate_01` `(0,0.77,0.82)`; `Colony_02` → (0.3606198,0.8170555,0.7954677) |
| `cWaterInfoCoord` | `cbWater` | 1/2048 or 1/2368 = 1/session size |
| `cWaterCausticsOffset` | `cbWater` | x 0.1199188…0.9958344, y = 0 (9/9), z = frac(x+0.5) (9/9), w = 0.4 (9/9) |
| `cAbsorption` | `cbPerFrame` | 3.5 (`Moderate_01`) · 4.0 (caribic) · 6.5 (`Colony_02`) |
| `cCausticsIntensity` | `cbPerFrame` | 0.5 (`Colony_02`/caribic) · 1.0 (`Moderate_01`) |
| `cWaterViewDepth` | `cbPerFrame` | 12 (`Moderate_01`) · 17.1 (`Colony_02`) · 27.9 (caribic) — exactly the document value |
| `cWaterLightDepth` | `cbPerFrame` | 10 · 13.1 · 13.7 (document `<LightDepth>` is 10; other two measured) |
| `cWaterQuality` | `cbPerFrame` | 1.0 in 9/9 (and in all 15) — no producer; keep 1.0 + the omission |
| `cDayNight` | `cbPerFrame` `+0x30` (packer `0x141e67b25`) | time of day; derived from `[0x1462bc7d0+0x4d78]` at `0x141e67b1d` |
| `cWindDirection` / `cWindStrength` | `cbPerFrame` `+0xf8`/`+0x100` | live weather: 5 distinct directions in 9 frames, strength 0.929…1.284 (D6.3) |
| `cTimer.x` | `cbPerFrame` `+0x0` (packer `0x141e679a7`) | session render clock; measured 29.6929798…2162.638916 |
| `cOceanPatchLength` … `cWaveSeed` | `cbHeightMapInit` | 4096 · WaveAmplitude×1e-8 · WaveSize (850/800) · WindDamping · 1000 · WaveSeed×10 = 130 |
| `cUVScale` … `cWaveTime` | `cbOceanFFT` | 0.0625 · 1/1024 · WaveChoppiness (1.4/1.6) · 0.125 · 1/256 · frame clock · `cTexelLengthX2` 16 |
| `cPerlinAmplitude/Octave/Gradient/Size` | `cbOceanFFT` | (35,39,46) · (0.45,0.23,1.09) · (2.0,2.2,2.6) · 2.6 |
| `cParticleMapSettings` | water-effects cb (`0x14550f130`) | (96, 96, 9216, 0.0104167) |
| `cPhysicalWaves` | `cbPerFrame` | xy = surf origin, zw = 1/256, or `(0,0,+Inf,+Inf)` when no sim |

Gamma: `0x141daaf70` stores `cWaterColorDeep` as `pow(manager+0x164..+0x16c, 2.2)` (`141dab15d`, `141dab165`, `141dab16b`) and `cWaterColorShallow` as `pow(+0x170,+0x178, 2.2)` (`141dab1b9`, `141dab1be`); exponent literal `2.2` at `0x14550da78`; `functions.fxh:107` `GammaToLinear(x) = AbsPow(x, 2.2)`. Second method: `colony01` deep `0.0549/0.1608/0.2706` → linear `0.00174/0.0183/0.0560`; capture `cbWater` matches to 0.0042. INFERRED: that `manager+0x164..+0x178` holds the XML triple unchanged — writer not found (D9.2). The decode itself is instruction-proven.

Note: the "`colony01` deep `0.0549/0.1608/0.2706`" here is the `Moderate_01` triple in D1.0; kept as written.

---

### D5. Data design — the water-info map for a single-island viewer (DATA-DESIGN, 2026-11-14)

Engine authority: `docs/anno1800/engine/ENGINE-WATER.md` §0.0 (#9/#10). Nothing in `src/` changed; no build, frame or Ghidra run — every claim is a citation or arithmetic identity.

#### D5.0 Verdict

A single-island viewer is correct with an island-local map; no session data is needed. Engine samples `positionWS.xz * cWaterInfoCoord`, `cWaterInfoCoord = 1/sessionSize`, texture `sessionSize/2` cells → texel = world/2, independent of session size. Island block placed on that lattice by `cell = floor(world)/2` (`0x141d1917d`) → island cells land 1:1 (CONFIRMED, capture + `0x141d19000`/`0x141d1917d`). Re-indexing to the island origin is a pure integer translation, not a resampling. Lost: only neighbouring islands' blocks = session filler `(1,1,0,0)`/`(127,127,1,0)`, which the shader already returns outside the footprint.

| question | answer |
|---|---|
| session size derivable from shipped data the viewer reads? | yes — `.a7tinfo` `MapTemplate/Size` (already parsed, field not read) |
| island's cell offset derivable? | yes for the 176 islands a session template places — `MapTemplate/TemplateElement/Element/Position`, cells; NOT FOUND for pool-only islands (67 shape-B templates carry no `MapFilePath`) |
| either needed to render one island correctly? | no — D5.3 is an identity, not a fallback |
| what does `cWaterInfoCoord` become? | (1/GridWorldX, 1/GridWorldZ), i.e. `1/768` on a 768 WS island; identical sampling inside the block |
| local map exact on the whole population? | 301/301 islands have `WaterInfos = worldWater/2` and 4 B/cell (D5.3) |

The real defect exposed is the layer mask (`0x141dd9610`), which the viewer does not read (D5.4). A session-sized texture before the mask is read only moves the same wrong cells into a bigger texture.

#### D5.1 Engine facts

Quoted engine facts and instruction evidence: D2.2, D2.3 (all rows CONFIRMED; from `WATER-COAST-BLOCKINESS.md` §3, §7, consistent with §0.0).

#### D5.2 Session size and island cell offset in the data

Document: `.a7tinfo` session map template, already parsed (`src/IslandEditor.Viewer/Environment/SessionDayTime.cs:109-158` keeps `MapTemplate/TemplateElement/Element/MapFilePath` → `_mapsOfIsland`). Reads `MapFilePath` only; `Size` and `Position` are not read.

Session size — `MapTemplate/Size`:

| item | value | evidence | class |
|---|---|---|---|
| field | `MapTemplate/Size`, `Int32`, list (8 B = 2 ints) | schema `src/IslandEditor.Formats/…Schemas.Anno1800Island.MapTemplate.xml:10`; `docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md:209` | CONFIRMED (schema + data) |
| shipped values | `1408`, `1536`, `1600`, `1664`, `1856`, `2048`, `2560` on 71/71 templates | `docs/anno1800/island/SESSION-AUDIT-maps.md:133` | CONFIRMED |
| agrees with two documents | `.a7te` `Dimensions` and `TerrainManager/WorldSize` (e.g. `2048` for `moderate_ll_01`) | `SESSION-MAP-ARCHIVES-2026-11-07.md:103-109` | CONFIRMED |
| agrees with capture | m01 (Old World) `cWaterInfoCoord = 1/2048`; a template of that session is `Size = 2048` | `ENGINE-WATER.md:33`; `SESSION-AUDIT-maps.md:133` | CONFIRMED |
| 2368 case | caribic `1/2368`; no `Size = 2368` template in the 71-template sample → pairing INFERRED from 2048 | — | INFERRED |

`sessionWorldSize = MapTemplate/Size` in world units (map cells are 1 WS: height-field edge = `2·Size+1` samples, `SESSION-AUDIT-maps.md:655`). Water-info grid = `Size/2` cells.

Island cell offset — `MapTemplate/TemplateElement/Element/Position`:

| item | value | evidence | class |
|---|---|---|---|
| meaning | lower-left corner of the island square, in cells | `SESSION-AUDIT-maps.md:146` — 71/71 templates, 1,400 values (`104`, `1112`, `112`, `1152`, `1160`, `136`, `408`, `608`), "PROVEN" | CONFIRMED (data) |
| width | 8 B | same; `MapTemplate.xml:18` declares `Int32` list | CONFIRMED |
| owning island | sibling `MapFilePath` of the same `Element` | `SESSION-MAP-ARCHIVES-2026-11-07.md` §4 (shape A); `SessionAudit.cs:189-218` | CONFIRMED |

Defect (blocks implementation): `SessionAudit.cs:206-213` decodes `Position` as two `float32` (`BinaryPrimitives.ReadSingleLittleEndian`); schema says `Int32` list and values are small integers. `104` as int (`68 00 00 00`) read as float = `1.4e-43`. The `--sessions` report's position column is unusable as-is; read two `int32` cells (divide by 2 for the water-info cell). Verify with `SequenceCore --sessions …` against template bytes — not run.

Scope limit (`SESSION-MAP-ARCHIVES-2026-11-07.md:154-182`):

| shape | `Element` attributes | who ships it | island paths |
|---|---|---|---|
| A | `Position`, `MapFilePath` (UTF-16), `Rotation90`, `IslandLabel`, `FertilityGuids`, … | campaign / scenario / DLC / `_benchmark` — 26 templates, 176 island elements, 176 resolved | yes |
| B | `Position`, `Size` + random-island config | `maps/pool/moderate` and `maps/pool/colony01` random generator — 67 templates | none |
| C | `Position`, `Locked`, `Size` | mixed into `_dlc12enlarged` pool templates | none |

`Position` exists for islands a shipped session places; NOT FOUND for pool-only islands (position chosen at run time). Island → position is one-to-many; a viewer would have to choose a session.

#### D5.3 `cWaterInfoCoord` with one island

`cWaterInfoCoord = (1/GridWorldX, 1/GridWorldZ)` — exact, not a fallback.

Identity:
- Engine: `texel = positionWS.xz · cWaterInfoCoord · (sessionSize/2)`, `cWaterInfoCoord = 1/sessionSize` ⟹ `texel = positionWS.xz / 2`.
- Island-local: `texel' = (positionWS.xz − origin) · (1/GridWorld) · (GridWorld/2)` ⟹ `texel' = (positionWS.xz − origin) / 2`.
- Differ by constant `origin/2`. Island block written by `cell = floor((i + 0.5)·m00 + t)/2` (`0x141d1917d`); with `m00 = 2` WS (`WATER-COAST-BLOCKINESS.md` §3) → `cell = i + floor((t+1)/2)` — pure integer shift for every integer `t`. INFERRED (algebra from two CONFIRMED formulas); runtime `m00`/`t` not read (D5.7).

Outside the block the viewer returns the engine fill:
- `Water.hlsl:345-348` returns `(1,1,0,0)` outside the footprint — shipped fill dword (`0x141d18dd4`);
- `Water.hlsl:364-367` returns `(127/255,127/255,1,0)` — shipped flow fill (`0x141d18ed3`).

Inside: `SampleLevel` with linear+clamp sampler (`Water.hlsl:352`, `s1` = `MinMagMipLinear`/`Clamp` at `WaterPass.cs:551`) = shipped `cLinearClampSampler` + `SAMPLETEXTURE2D_LOD`. At the footprint edge the viewer switches to the fill in one step (`Water.hlsl:345-348`) instead of the sampler blending with the neighbouring session cell (one texel, 2 m wide) — a 2 m viewer rule at the island boundary, labelled in code comments; the only non-bit-identical place. Same with a session-sized map (in a single-island session the neighbour is the fill).

Population check (`docs/anno1800/water/data/water-islands-1800.csv`):

```
islands: 301
worldWater width / WaterInfos width = 2 on 301/301 rows
WaterInfos bytes per cell = 4 on 301/301 rows (max 4)
WaterInfos sizes: 32x32 (28) · 64x64 (105) · 96x96 (41) · 128x128 (13) · 160x160 (82) · 192x192 (29) · 384x384 (3)
```

`worldWater` = `GameSessionManager/WorldManager/Water` (`x`×`y` cells, 1 per WS — `SESSION-AUDIT-maps.md:703`) → every installed island is 2 WS/cell, incl. 64 WS and 768 WS classes. CONFIRMED (301/301).

Report wording: origin is derivable (D5.2) and not needed. Not `RenderOmission` (nothing missing/skipped); not a substituted-number viewer rule (same lattice re-indexed); worth an INFO line: "engine: session 2048², `1/2048`; viewer: island 768², `1/768`, same 2 WS cell, block at cell `floor((t+1)/2)`".

#### D5.4 The layer mask gap

Engine writes a cell only when the island's layer mask keeps it (`0x141dd9610`, called at `0x141d19126`); rejected cells keep `(1,1,0,0)`. Viewer uploads every cell (147,456 cells on `colony01_c_01`, 384×384) and reads them unconditionally: payload `00 00 00 00` reads `(0,0,0,0)` instead of `(1,1,0,0)` — `r = 0` selects the small-wave set, `b = 0` selects beach treatment on open sea.

| item | state | evidence |
|---|---|---|
| predicate = 1-bit-per-cell grid (`+0x2a0` w, `+0x2a4` h, `+0x2a8` row stride dwords, `+0x2b0` bits; `/8`, `BT`/`SETC`; 1 when a dim is 0) | CONFIRMED | `0x141dd9610-0x141dd969c` |
| rd3d/gamedata attribute carrying the bit grid | NOT FOUND — searched for a `WaterInfos` sibling with `w·h/8` payload (`WATER-COAST-BLOCKINESS.md` §6.3) | — |
| would a session-wide map fix it? | no — same unmasked cells would be zero there too | consequence |

Order: mask first, extent second (extent is cosmetic for one island).

#### D5.5 Change list

Legend: R = required to state the claim correctly; O = optional (session composition); X = do not.

| # | file | change | risk |
|---|---|---|---|
| R1 | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:95-96` | Replace `Log.Info("water.open-ocean", …)` text. It asserts a false engine fact: "outside the WaterInfos footprint … there is no cWaterInfoMap cell, so … WaterInfo returns the deep end of the r channel (1) with 0 for the coastal terms". Engine grid is session-wide, pre-filled `(1,1,0,0)` (`0x141d18dd4`), islands write only masked cells (`0x141d19126`). Already ordered in `WATER-COAST-BLOCKINESS.md` §2.3 step 2, still in code. | none — `Log.Info` has no omission code; wording only |
| R2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs:495-496` (`UploadWaterInfos`) | Print derivation: `uv scale = (1/GridWorldX, 1/GridWorldZ)`, `cell = GridWorldX/width` WS, `session fill (1,1,0,0) outside`, population rule ("2 WS/cell on 301/301 shipped islands", evidence path) | none — `Console.WriteLine` |
| R3 | `src/IslandEditor.Rendering/Shaders/Water.hlsl:331-334`, `:341-352` | Comment: (a) engine texel = world/2 because `cWaterInfoCoord = 1/sessionSize` and map is `sessionSize/2` cells; (b) block is a translated copy (`0x141d1917d`), so `1/GridWorld` is an identity. No arithmetic change | none — comments; do not change sampling math |
| R4 | `src/IslandEditor.Viewer/Passes/WaterPass.cs:181-184` | Use `WaterPlane.MinX..MaxZ` (computed in `WaterSettings.cs:54-69` from `mesh.Min/Max` + `GridWorld`) or delete those fields | low — agree today (island at origin, `min ≥ 0`); a negative `Min` would diverge |
| R5 | `src/IslandEditor.Sequence/SessionAudit.cs:206-213` | Decode `Position` as two `int32` (schema `MapTemplate.xml:18`; values `104`, `1112`…); print bytes + value with `ReaderTrace` | low — `--sessions` report only; required before O1 (else every island at `1.4e-43`) |

| # | file | change | cost | risk |
|---|---|---|---|---|
| O1 | `src/IslandEditor.Viewer/Environment/SessionDayTime.cs` | Reader for `MapTemplate/Size` and `Element/Position` next to `ReadSessionMap` (`:145-158`), keyed by `MapFilePath`, e.g. `internal (float SessionSize, float CellX, float CellZ)? PlacementOf(string islandBundlePath)` | ~0 (0 B GPU) | medium — one-to-many mapping; shape-B pool islands have no placement; wrong choice shifts the coast band by 2 m per cell. Must be reported, never defaulted |
| O2 | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs` (`UploadWaterInfos`, `UploadFoamAndFlow`) | Allocate `(Size/2)²` RGBA8 (1184² = 5.6 MB at 2368), blit at `floor((t+1)/2)`, pre-fill with the two shipped dwords, `cWaterInfoCoord = 1/Size` + block origin | 5.6 MB VRAM (2368²) / 4.2 MB (2048²); one extra upload | medium — only with O3. Depends on the session, not `--size` |
| O3 | layer-mask reader (NOT FOUND attribute) | Read per-cell bit grid, skip rejected cells | 0 | blocked — attribute not found; search for a `w·h/8` sibling of `WaterInfos` first |

- X1: do not resample, crop, box-filter or pad `WaterInfos`. Engine copies 1:1 (`0x141d191a3`/`0x141d191ae`); sampler is bilinear over the same 2 m lattice.
- X2: do not add a constant (e.g. `0.0004223` for `1/2368`) as a `cbWater` field; `1/2368` only means something with a 1184² map; `1/2048` is the Old World; `1/GridWorld` is the same ratio.
- X3: do not treat a missing `Position` as `(0,0)`; report `NOT FOUND`, keep the local map.

#### D5.6 Acceptance gates

1. Reader: `SequenceCore --sessions "<game>" <out.md>` prints `Position` as two integer cells; check three templates (one `Size = 2048`) against raw 8 bytes. Not run.
2. Data gate: re-run the CSV aggregate on 301 islands, print `2 WS/cell` with count; non-2 ratio = `FAIL`.
3. Render smoke: 301 islands, one headless frame each, plus one per world-size class; no new omission code (`python -I tools/omission_baseline.py compare …`). R1 changes no code path → expected diff 0.
4. Frame diff (only with O2): same camera, same `--scene-time`; island cells byte-identical to today (D5.3 predicts no visible change). A change means placement or fill is wrong.

#### D5.7 Not established

1. Runtime affine `m00`, `t` of the blit (`0x141d19000`). 2 WS cell follows from the shipped grid (384 cells / 768 WS) and `SAR 1`; `m00` not read. D5.3 depends on `m00 = 2` and integer `t`, both INFERRED.
2. `.a7tinfo` attribute carrying the layer mask — NOT FOUND (`WATER-COAST-BLOCKINESS.md` §6.3).
3. A `Size = 2368` template — 2368 is from the capture, not the 71-template sample (`1408…2560`). `Size`→WS CONFIRMED at 2048 only.
4. `Position` provenance for `_dlc12enlarged` shape C — untested.
5. No frame rendered; "no visible change" is algebraic.

#### D5.8 Evidence ledger

| claim | source |
|---|---|
| session-wide RGBA8 at 2 m, `cWaterInfoCoord = 1/session`; byte channels; flow encoding | `docs/anno1800/engine/ENGINE-WATER.md` §0.0 #9/#10 (lines 33-34) |
| grid = terrain/2, format 6, fills, blit cell, mask gate | `docs/anno1800/water/WATER-COAST-BLOCKINESS.md` §3, §7 |
| sampling formula and sampler | shipped `functions_water.fxh:45-52`, `defines.fxh:150`, `constants.fxh:353`, `constants_water.fxh:16-24` |
| `MapTemplate/Size` type and values | `Schemas.Anno1800Island.MapTemplate.xml:10`; `SESSION-AUDIT-maps.md:133`; `SESSION-MAP-ARCHIVES-2026-11-07.md:103-109` |
| `Element/Position` = lower-left, cells, 71/71 | `SESSION-AUDIT-maps.md:146`; schema `:18` |
| shape A/B/C, 176 / 67 split | `SESSION-MAP-ARCHIVES-2026-11-07.md:154-182` |
| viewer already parses `.a7tinfo` | `src/IslandEditor.Viewer/Environment/SessionDayTime.cs:109-158` |
| `Position` decoded as float32 (defect) | `src/IslandEditor.Sequence/SessionAudit.cs:206-213` |
| footprint, upload, sampling, fills | `src/IslandEditor.Viewer/Passes/WaterPass.cs:181-184`, `:327-330`; `Shaders/Water.hlsl:331-370` |
| false open-sea claim | `src/IslandEditor.Viewer/Environment/WaterSettings.cs:95-96` |
| 301/301 at 2 WS/cell, 4 B/cell | `docs/anno1800/water/data/water-islands-1800.csv` |

---

### D6. Missing producers (2026-11-13)

Binary `Anno1800.exe` sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7` (DATA: `c323fd6b…50da1e7`), project copy `ghproj_water_misc`, base `0x140000000`. No analysis in the copy (0 instructions, all functions 1-byte stubs); each function recovered with `DisassembleCommand` over the `.pdata`/next-entry extent and decompiled; constants read back with `disasm`/`hex`. Scripts `work\water-misc\dc.py`, `work\water-misc\win.py`. Classes: confirmed = two independent methods; inferred = one method; UNKNOWN = not found, scan stated. Analysis only.

#### D6.0 Summary

| target | producer found? | creation site | format / size | class |
|---|---|---|---|---|
| `cPropBlurredVisibilityTex` | yes — `prop_visibility.fx` blur of four visibility grids, RTT index 20 | `FUN_141e93760` `0x141e93760`, caller `FUN_141dbe800` `0x141dbe9fa` | `R8G8B8A8_UNORM`, island world size × world size (one texel per terrain cell) | confirmed (shader + exe instructions + RTT table doc) |
| `cWaveHeightsFFT` | yes — `OceanWaveHeightsDownsample`→`Blur_1`→`Blur_2` into pass-graph `waveHeights0/1`, read back through `waveHeightsStaging` | effect-internal; target named at `0x141c398e0` line 762 | `R16_FLOAT` (`.fx` `RenderTarget = R16F`); size UNKNOWN | chain confirmed; size UNKNOWN; "no shipped surface reads it" confirmed |
| `cWindDirection` / `cWindStrength` | yes — live weather state object, filled from data-driven wind rules | `FUN_141e73650` `0x141e73650` (ctor), `_DAT_1462bc7c8` | 2 + 1 floats; initial `(1,0)` / `0.0` | fill confirmed; object identity inferred; animation code UNKNOWN |
| `cWaterQuality` | no producer recovered | — | 0..1 scalar in `cbPerFrame` | UNKNOWN |

#### D6.1 `cPropBlurredVisibilityTex` — class 9, not class 10

Shipped data (`constants.fxh:271-275`):

```
shared Texture2D cPropVisibilityTexR;   ///< Contains the hide grid
shared Texture2D cPropVisibilityTexG;   ///< Contains the remove grid
shared Texture2D cPropVisibilityTexB;   ///< Contains the delete grid
shared Texture2D cPropVisibilityTexA;   ///< Contains the blocking grid
shared Texture2D cPropBlurredVisibilityTex;
```

| file:line | code |
|---|---|
| `water_ocean.fx:108-111` | `texCoordsVis = float2(positionWS.x * cTerrainSize.z, 1.0 - positionWS.z * cTerrainSize.w);` then `visibilitySample = SAMPLETEXTURE2D_LOD(cPropBlurredVisibilityTex, cLinearClampSampler, texCoordsVis, 0).a;` `wavesBlockedByBuildings = 1.0 - visibilitySample` |
| `water_physical_waves.fx:223` | same expression |
| `water_effects.fx:203` | same expression |

`functions_prop.fxh:193` samples it too (prop shader, LOD 0). Water reads the blocking grid, blurred, in world-XZ → [0,1] island space.

Creation — `FUN_141e93760(this, param_2)`, RTT index 20:

```
141e937bd  MOV dword ptr [RSP+0x70],EBX          ; desc+0x20 = width
141e937c1  MOV dword ptr [RSP+0x74],EDI          ; desc+0x24 = height
141e937c5  MOV dword ptr [RSP+0x80],0x1          ; desc+0x30 = 1
141e937d0  MOV dword ptr [RSP+0x84],0x2          ; desc+0x34 = kind 2 (plain 2D)
141e937db  MOV dword ptr [RSP+0x90],EBP          ; desc+0x40 = flags (0)
141e937e2  MOV dword ptr [RSP+0x88],0x6          ; desc+0x38 = colour EFormat 6
141e9380c  LEA RDX,[0x14520be48]                 ; "RT_PROP_VISIBILITY_MAP_BLURRED"
141e9385c  LEA DX,[RSP+0xc0] ...  CALL 0x141ebe620 ; CreatePredefined(..., 0x14)  = index 20
```

- EBX/EDI from `param_2+8` / `param_2+0xc` (`uVar9 = *(u32*)(param_2+8); uVar2 = *(u32*)(param_2+0xc)`).
- RTT table `docs/anno1800/reference/testings/RD3D-RTT-DEFINITIONS.md:176,214`: index 20 `RTT_PROP_VISIBILITY_MAP_BLURRED` → `RT_PROP_VISIBILITY_MAP_BLURRED`, colour `6 R8G8B8A8 → 28`, depth none, kind 2. Two sources agree.

Size — only caller `0x141dbe9fa` inside `FUN_141dbe800(island, param_2, param_3)`:

```
141dbe9fa  CALL 0x141e93760   ; this = _DAT_1462bc738 (texture manager), param_2 = *(island+0x80)
```
```
/* FUN_141dbe800 */  HeapAllocate(0xb0); *plVar3 = island; *(u32*)(plVar3+8) = param_2; *(u32*)(plVar3+0xc) = param_3;
                     *(longlong**)(island+0x80) = plVar3;
                     *(float*)(island+0xd8) = (float)param_2;  *(float*)(island+0xdc) = (float)param_3;
                     ...
                     CALL 0x141e93760(_DAT_1462bc738, *(island+0x80));
```

- Plus an 8-cell prop-grid descriptor `{param_2>>3, param_3>>3, cell = 8}` passed to `FUN_141d0ed00`. `param_2`/`param_3` = island WorldSize in cells (`(x|y)&7 == 0`).
- ⇒ WS × WS, one texel per terrain cell, not screen-sized. Matches `prop_visibility.fx:123` `texelSize = float2(1,1) * cTerrainSize.zw` and water sampling `positionWS.x * cTerrainSize.z`.

Name binding — `FUN_141e8ee40` (`141e8f73d LEA <"cPropBlurredVisibilityTex">` `0x14520b4d0`, then `FindShaderResourceByName` `0x141e676e0`), stored at `this+0x1f0`. Same function:
- builds the technique set for `data\shaders\fx\prop_visibility.fx` (`141e8ee97 LEA <0x14520b3b0>`, `FindTechniqueSetByName` `0x141e9b9b0`), compute define `PROP_VISIBILITY_THREAD_GROUPS_X` via `FUN_141e08cc0`;
- creates `PropVisibilityObjectBuffer` (`this+0x1b0`, `0x14520b3f8`), `PropVisibilityQuadVB` (`this+0x1b8`, `0x14520b320`), `PropVisibilityQuadCoordsVB` (`this+0x1c0`, `0x14520b338`), vertex layout `"P3f_C1f"` (`0x1451e9efc`) — the .fx declares `P3f_C1f,T2f` at `:175`;
- resolves `cPropVisibilityTexR/G/B/A` (`0x14520b358/370/4a0/4b8`) into `this+0x1d0/+0x1d8/+0x1e0/+0x1e8`;
- loads `data/config/engine/prop_sets/prop_sets.xml` (`0x141e8f99x`, `0x14520b4f0`) and the `prop_generate.fx` technique set (`this+0x208`).

Relink `FUN_141e90610`: on (re)load re-resolves `cRWPropVisibilityTexR/G/B/A` (`0x14520bbc8/bbe0/bcd8/bcf0` → `this+0x170/178/180/188`), `cPropVisibilityObjects` (`0x14520bd08` → `this+0x190`), `cbPropVisibility` (`0x14520bd20` → `this+0x168`); sets enable byte `this+0x160 = 0` if any of the five is missing — the "feature off" switch a port must reproduce (print, don't guess).

Identity `cPropBlurredVisibilityTex` = RTT index 20: INFERRED (names never meet in one instruction): (i) `prop_visibility.fx` is the only effect writing `RTT_PROP_VISIBILITY_MAP_BLURRED`; (ii) `FUN_141e8ee40` owns the four grids and this name, in that order; (iii) the blur's layout (four `.r` reads → one RGBA write) is exactly the `.a` the water reads.

The pass — `prop_visibility.fx:163-183`:

```
technique PropVisibilityDefault            // compute, writes the four grids
  pass p0 { SetComputeShader(csPropVisibilityUpdate()); }

technique PropVisibilityBlur               // 2D pass, writes the blurred map
  RenderTarget = RTT_PROP_VISIBILITY_MAP_BLURRED;
  Topology     = TriList;
  VertexLayout = P3f_C1f,T2f;
  pass p0 { SetStateBlock(sbPropVisibilityBlur); SetVertexShader(vsPropVisibilityBlur()); SetPixelShader(psPropVisibilityBlur()); }
```

- Executor: generic render graph. `CEffectFilePass12::SetupRenderTargetFormats` (`0x141d4c010`, `RD3D-RTT-DEFINITIONS.md` §2/§7) resolves `RenderTarget = RTT_*` against `m_predefined[index]` (`0x2a0 + index*8`, written by `ITextureManager::CreatePredefined` `0x141ebe620`), fails the PSO if empty → `0x141e93760` must run first.
- Pass-graph registrations in `FUN_141c398e0` (`DefineRenderPassIO` wrapper `0x141c3db80`); name strings hard-coded to `"rd3d::CRenderEngine::DefineRenderPassIO"` (`0x1451e3d70`); pass nodes next to prop targets: `"Props Shadow"` (`0x1451e3f30`), `"Prop Reflection"` (`0x1451e3f50`), `"Transparent Props"` (`0x1451e4120`).
- UNKNOWN: pass id / renderer scheduling `PropVisibilityDefault`/`PropVisibilityBlur` each frame. `DefineRenderPassIO` stores numeric indices; module's render method is a virtual member of the class whose vtable contains `FUN_141e8ee40` (slot `0x145206ff0`; 76+ slots).

The blur — inside `prop_visibility.fx`: `psPropVisibilityBlur` (`:121-149`), 3×3 Gaussian, `NUM_SAMPLES 9`, weights `0.05 / 0.11 / 0.22` (`:93-95`; 49-tap matrix at `:86-92` commented out), offsets ±1 texel (`:106-108`), normalised by `w`, `texelSize = cTerrainSize.zw` (`:123`). `local_update_mask_blur.fx` refuted: terrain-bake update-mask blur (`data/shaders/fx/local_update_mask_blur.fx`, utf16 name `0x1452008a0`; bake path `RD3D-TERRAIN-BAKE-DECOMPILED.txt:4110`), no reference to `cPropVisibilityTex*`, not included by `prop_visibility.fx`.

| property | value | evidence |
|---|---|---|
| format | `DXGI_FORMAT_R8G8B8A8_UNORM` (EFormat 6 → DXGI 28) | `141e937e2` + `RD3D-RTT-DEFINITIONS.md:214` |
| kind | plain 2D (2), no depth (0), no cube | `141e937d0` + desc default `FUN_141d06890` |
| size | island WorldSize × WorldSize (cells) | `FUN_141dbe800(island, WSx, WSy)` → `0x141e93760` |
| mips | not set by the descriptor | `RD3D-RTT-DEFINITIONS.md` §5 note |
| channels | R hide, G remove, B delete, A blocking | `constants.fxh:271-275` |
| water reads | `.a` (blocking), bilinear clamp, LOD 0 | `water_ocean.fx:109-111`, `water_physical_waves.fx:223`, `water_effects.fx:203` |

Grid producer — `csPropVisibilityUpdate` (`prop_visibility.fx:30-54`):

```
struct PropVisibilityObject { uint2 Position; uint Action; };   // 12 bytes
```

Writes `1.0`/`0.0` at `(Position.x, cPropVisibilityTexHeight - Position.y - 1)` into the grid chosen by `Action`: `0/1` R, `2/3` G, `4/5` B, `6/7` A. `cbPropVisibility` = `{uint cPropVisibilityTexHeight; uint cPropVisibilityObjectCount;}` (`:8-12`). Grids are per-frame, action-list driven, Y-flipped (hence `1.0 - z * cTerrainSize.w`).

Action source (gameplay): prop-grid commands `PROPGRID_MODIFY`, `PROPGRID_ASSIGN_PROPSET`, `PROPGRID_CHUNK_REMAINING_CAPACITY`, `PROPGRID_GET_PROP_AT` (`0x1451e5de0…0x1451e5e58`), class string `PropGrid` (`0x145210010`). Function appending records: UNKNOWN.

In the installation? No. Class 9:
- grids computed from per-frame records by `csPropVisibilityUpdate`; blurred map created in code (`0x141e93760`);
- scan: `inventory\strings.tsv` (110,261 raw strings) has 17 prop-visibility names, all exe-side; `reference\shaders\1800` (156 files, 2,284,401 bytes) declares only the five `shared Texture2D` names; no `prop_visibility*.dds` in shipped asset lists.

A faithful port needs:
1. `WS × WS` `R8G8B8A8_UNORM` target (+ optionally four `R8_UNORM` grids), `WS` from the island — never a constant, never back-buffer size.
2. Per-frame `{uint2 Position; uint Action}` 12 B records, cell coordinates, Y flipped `height - 1 - y` at write; from props the viewer already places (`Dx12Viewer.Props.cs`), classified hide/remove/delete/blocking — only A may drive the water.
3. 3×3 Gaussian (`0.05/0.11/0.22/…`, normalised), texel `1/WS`, then bilinear clamp sample at `(x/WS, 1 - z/WS)`.
4. Until the record source exists keep `NOT FOUND` but change the reason: engine-generated target whose input list is gameplay state (class 9, not 10).

| UNKNOWN item | scan performed |
|---|---|
| pass id / frame scheduler of the two techniques | `refs` on vtable slot `0x145206ff0` (0 refs outside `.pdata`), on `0x1451f4948`, on the name strings (single refs each); class vtable dumped (76+ slots, no name strings); `DefineRenderPassIO` stores numeric indices only |
| function appending `PropVisibilityObject` records | no `PVA_*` strings; `cPropVisibilityObjects` one reference (`0x141e9065d`, relink); `PropVisibilityObjectBuffer` one reference (creation). Pointer-based writer would not match a string search — not an absence claim |
| mip count of index 20 | no mip field written at `0x141e93760`; descriptor default from `FUN_141d06890` |

#### D6.2 `cWaveHeightsFFT` — read only by its own chain and a CPU staging readback

Exhaustive scan: 156 shipped effects (`.fx` + `.fxh`), 2,284,401 bytes under `reference\shaders\1800`:

| site | role |
|---|---|
| `constants_water.fxh:81` | `shared Texture2D cWaveHeightsFFT;` (declaration) |
| `water_ocean.fx:1019` | `psOceanWaveHeightsBlur` reads it — the chain's own ping-pong |
| `water_ocean.fx:1026` | commented out |

No other effect and no water surface reads it; `water_ocean.fx` never samples its own `OceanWaveHeightsBlur_2` output. "No shipped surface reads it" is correct.

Chain — `water_ocean.fx:1319-1359`; technique order inferred from source order (`.fxo` not re-read): `WaterFFT_TriStrip`=0, `WaterFFT_TriList`=1, `OceanGradients`=2, `OceanGradients2`=3, `OceanWaveHeightsDownsample`=4, `OceanWaveHeightsBlur_1`=5, `OceanWaveHeightsBlur_2`=6, `InitWaveHeightMap`=7, `UpdateWaveSpectrumCS`=8, `FftCS1`=9, `FftCS2`=10, `OceanFFTWrapUp`=11.

```
technique OceanWaveHeightsDownsample { RenderTarget = R16F; Topology = TriList; VertexLayout = PostEffectVertex; ... }
technique OceanWaveHeightsBlur_1     { RenderTarget = R16F; ... psOceanWaveHeightsBlur(float2(1,0), 1.0); }
technique OceanWaveHeightsBlur_2     { RenderTarget = R16F; ... psOceanWaveHeightsBlur(float2(0,1), 1.1); }
```

- Downsample reads `cFFTLargeWavesStaging` (FFT wrap-up output, `.y` height, displaced by `.xz * cDisplacementScale * cUVScale`) — `:966-971`.
- Both blurs read `cWaveHeightsFFT` (`.x`), 35-tap Gaussian, `texelSize = 1/FFT_MAP_SIZE_DIV` (`:1007-1027`); `Blur_2` × 1.1. Each writes `R16_FLOAT`.

Engine instantiation — `FUN_141d1bc80` (water-FFT relink, 3,922 B) walks binding tables (`param_2+0x108…+0x110`, `+0x138…+0x140`):

```
141d1c07e  LEA <0x1451f6c90 "cWaveHeightsFFT">      ; cWaveHeightsFFT
141d1c130: *(longlong *)(param_1 + 0x40) = <binding>          ; the chain's SRV slot
(same pattern for cFFTLargeWavesStaging 0x1451f6c58 -> +0x48, fftHt/fftDxyz/fftGradients0/1, cSrcOmega ...)
```

Render graph — `FUN_141c398e0` (12,129-byte `DefineRenderPassIO` table) via `0x141c3db80`:

```
762 |  FUN_141c3db80(param_1,0x10,&uStack_6e8,3,0x16,0,&UNK_1451e41b8)   ; "waveHeightsStaging"
754 |  FUN_141c3db80(param_1,0x10,auStack_488,4,4,0,&UNK_1451e4198)      ; "waveHeights0"
755 |  FUN_141c3db80(param_1,0x10,&uStack_628,4,4,0,&UNK_1451e4188)      ; "waveHeights1"
```

- Neighbour pass nodes `"Water FFT simulation"` (`0x1451e3ec0`), `"Physical waves simulation"` (`0x1451e3ea0`), `"Ocean water rendering"` (`0x1451e40b0`); sibling resources `prevSpray` (`0x1451e41b0`), `physWavesCur/Next` (`0x1451e3e78/0x1451e44f8`); same string cluster as `fftOmega/fftH0/fftTemp/fftHt/fftDxyz/fftGradients0/1`.
- ⇒ `cWaveHeightsFFT` = `waveHeights0/1` ping-pong; final reader `waveHeightsStaging`, a CPU readback staging target. "No consumer" is right at surface level, wrong at engine level.
- Readback: `FUN_141d16800` creates a ring of 5 staging textures `"OceanSimulator WaveHeightStagingTexture"` (utf16 `0x1451f6530`, referenced at `0x141d16895`) via `CreateTextureFromResourceDesc(_DAT_1462bc750, &desc, &name, 0)`, after loading `data/graphics/effects/water/waves_small_xz.dds` (`0x1451f6580` → `+0x170`) and `waves_small_y.dds` (`0x1451f64d0` → `+0x178`). Ring at `oceanSim+0x1d0`, count `+0x1d8` (loop to 5).

Format/size:
- Format `R16_FLOAT` — `RenderTarget = R16F` (`:1321/1335/1349`) is the only format statement; shader reads `.x`, writes a scalar.
- Size UNKNOWN. `FFT_MAP_SIZE`/`FFT_MAP_SIZE_DIV` are the only size inputs (`:1009`); "Downsample" implies smaller than the 512² FFT; no width/height store decoded; pass-graph spec (`0x141c3db80` lines 754/755) fields not decoded; no `RTT_*` index. Do not assume 512² or 128².

Gameplay: staging ring is GPU→CPU, created by the ocean simulator (same object owning the small-wave volumes) → heights reach gameplay, not the surface. Reader UNKNOWN: no `GetWaterHeight`/`Buoyancy`/`WaterLevel` API strings (inventory scan for `aterHeight|WaterLevel|Buoyanc` returns only `cUnderwaterHeightMap`, `cUnderwaterHeightTex`, `WaterLevelColorConfig`, `WaterLevelColor`); gameplay functions not log-named.

A faithful port needs:
1. Not binding it to the water pass is correct; omission text should say "no shipped surface reads it" (verified) rather than "engine-generated target", or both.
2. If run, `R16_FLOAT` ping-pong, readback-only; may stay unbuilt with reason "no consumer in this program", not "not in the installation". If skipped, print `RenderOmission  wave-height downsample/blur chain (consumer not recovered)`.
3. 35-tap weights and `scaleCorrection` are shipped (`:985-1005`, `:1343/1357`); use verbatim if ever needed.

| UNKNOWN item | scan performed |
|---|---|
| target size of `waveHeights0/1` | pass-graph spec at `0x141c3bxxx` not decoded; no `RTT_*` index; no width/height immediate in `FUN_141d1bc80`, `FUN_141d1a460`, `FUN_141d1cbe0` (1,449 B and neighbours, filtered for chain fields) |
| who maps the 5 staging textures | `refs` on `0x1451f6530` (1 site: creation); no readback/`Map` function name; not an absence claim |
| gameplay reader of the heights | no API strings; gameplay functions unnamed |

#### D6.3 `cWindDirection` / `cWindStrength` into `cbPerFrame`

Fill — `PackPerFrameConstants` (`0x141e678a0`, namescan symbol), called by `UpdateFrameConstants` (`0x141e670d0`) at `0x141e67152`:

```
141e67fe1  MOVSS XMM3,dword ptr [RDX + 0x28]     ; wind strength
141e67fe6  MOVSS XMM6,dword ptr [RDX + 0x2c]     ; direction x
141e67feb  MOVSS XMM7,dword ptr [RDX + 0x30]     ; direction y
141e67ff3  MOVSS dword ptr [RDI + 0xf8],XMM6     ; cbPerFrame + 0xf8  cWindDirection.x
141e67ffb  MOVSS dword ptr [RDI + 0xfc],XMM7     ; cbPerFrame + 0xfc  cWindDirection.y
141e68003  MOVSS dword ptr [RDI + 0x100],XMM3    ; cbPerFrame + 0x100 cWindStrength
```

`RDX` = `UpdateFrameConstants`' second argument, passed through; virtual method (vtable slot `0x1451f4948`), no byte-scan callers → call site not resolved.

Live-weather object — `_DAT_1462bc7c8` singleton: `FUN_141e73650` allocates it (only write site `0x141e7374f`, the sole `MOV [rip+…],reg` among 41 references), initialises the fields the packer reads:

```
/* FUN_141e73650 */  *(u64 *)(param_1 + 0x24) = 0;              ; +0x28 = 0.0  wind strength
                     *(u64 *)(param_1 + 0x2c) = 0x3f800000;     ; +0x2c = 1.0, +0x30 = 0.0  direction (1,0)
```

`BlendWeatherIntoAmbient` (`0x141e74050`, namescan) reads `*(float*)(_DAT_1462bc7c8 + 0xc)` and `+8` (`:27`, `:32`), blends into ambient render state (`param_2`, rain/wetness `+0xb04/+0xb0c`), calls `FUN_141e74d10` with the accumulated intensity. ⇒ live runtime state; ctor `(1,0)`/0 is only the first frame (the viewer's value is a stand-in).

Shipped rules, not the value:
- `WeatherFeature` (GUID 140832) — `reference\AnnoAssets\Anno1800\output_xml_anno1800\WeatherFeature\140832 - [ WeatherFeature ].xml`, per preset:

```xml
<Wind>
  <ChangeInterval>900000</ChangeInterval>                      <!-- ms -->
  <ChangeIntervalRandomDeviation>300000</ChangeIntervalRandomDeviation>
  <BlendInterval>120000</BlendInterval>
  <MaxDirectionChange>90</MaxDirectionChange>                  <!-- degrees -->
</Wind>
```

- `RealWindFeature` (GUID 142552, `RealWindBalancing`) — `...\RealWindFeature\142552 - [ RealWindBalancing ].xml`:

```xml
<RealWindEnabled>0</RealWindEnabled>   <WindLow>0.5</WindLow>   <WindLull>1</WindLull>   <WindMax>1.2</WindMax>
<FalloffStart>-0.1</FalloffStart>      <RealWindRandBase>0.05</RealWindRandBase>
<RealWindRandAdd>0.007</RealWindRandAdd>
<RealWindStreamRelation>0.25</RealWindStreamRelation>  <RealWindStreamWidth>0.7</RealWindStreamWidth>
<RealWindStreamStrength>0.95</RealWindStreamStrength>
```

- Direction = random walk: every 900 s ± 300 s a new heading within ±90°, blended over 120 s. Strength oscillates `WindLow`/`WindLull`/`WindMax` with random base/add only when `RealWindEnabled` = 0 in shipped balance → game keeps the preset's constant strength and only rotates direction.
- **Superseded (2026-11-13):** "No shipped file holds a fixed wind vector. `<WindDirection>` exists only in `WorldMapConfig\500475` (`45`, a sailing-map heading) and `MinimapScene\500204`; the ambient settings have no wind direction (grep over `reference\AnnoAssets` for `<WindDirection>`/`<WindStrength>`: 4 hits, none in `ambientsettings`)."
- **Newer (PORT-PLAN, 2026-11-14):** `<WindDirection><x/><y/></>` ships in 7 of 116 ambient documents, always immediately above `<WindStrength>`; `south_america_caribic_01` does not carry it (D8.3).
- Captures: `cWindDirection` 5 distinct directions in 9 frames, `cWindStrength` 0.929…1.284 (D4.3).

Two wind strengths — do not merge:

| constant | source | value | consumer |
|---|---|---|---|
| `cWindStrength` (cbPerFrame `+0x100`) | live weather state `+0x28` | animated, ctor 0.0 | prop/vegetation sway, `cAccumulatedWind` |
| `cWaveWindSpeed` (`cbHeightMapInit`) | ambient `<WindStrength>` `CAmbientSettings+0xb2c` | `1.111000` in `moderate_01.xml:74` | FFT spectrum init (`water_ocean.fx:1042`, `a = WaveAmplitude`, `v = cWaveWindSpeed`) |

Feeding `1.111` into `cbPerFrame.cWindStrength` is wrong although the number is shipped. (See D0.2 D5 note: H0 fit says `cWaveWindSpeed = WaveSize`.)

A faithful port: label both class 9 (file-derived substitute = defect); generate with shipped rules (`RealWindFeature` `WindLow/Lull/Max` + `RealWindRandBase/Add`; `WeatherFeature <Wind>` `ChangeInterval ± Deviation`, `BlendInterval`, `MaxDirectionChange`), starting `(1,0)`/`0.0`; ambient `<WindStrength>` feeds the FFT init only.

| UNKNOWN item | scan performed |
|---|---|
| function advancing direction/strength each frame | weather update is a vtable method; `UpdateFrameConstants` callers = 0 by byte scan (virtual); `funcs Wind` returns only `*Window*`; `funcs Weather` returns only `BlendWeatherIntoAmbient`. Not an absence claim |
| identity `RDX` (packer) == `_DAT_1462bc7c8` | INFERRED: same field triple, same initialisation, same module; call site unresolved |

#### D6.4 `cWaterQuality`

- Shader semantics (shipped, confirmed): 0..1 polluted↔clean split — `baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep, cWaterQuality)`, same for shallow and absorption, `fresnelPower = lerp(50.0, 3.5, cWaterQuality)` (`ENGINE-WATER.md:281,327-329`; `constants_water.fxh`/`water_ocean.fx:39-41,346-347`).
- In `cbPerFrame` (`constants.fxh:205`, field list `ENGINE-SHADER-FAMILIES.md:216`), not `cbWater`.
- Not an ambient region field (no slot in the `CAmbientSettings` map, D4.1).
- Capture reads 1.0; captures §X:79 labels it `clean` — clean end of the lerp, identity for fresnel.
- Writer UNKNOWN (also unresolved in `ANNO1800-WATER-CONSTANTS-TRACE.md` §5.2). Candidates: (a) graphics-quality tier scalar, (b) gameplay pollution state; nothing distinguishes them.
- Port: print `NOT FOUND`, use shader identity 1.0 = clean (`INVENTED-AUDIT.md:335`).

#### D6.5 Corrections for the viewer

1. `cPropBlurredVisibilityTex` has a writer, format, size and meaning; missing is the input list (`PropVisibilityObject` records, gameplay state). Reclassify class 9 + reimplementation task; print size rule (`WS` from the island, not back-buffer).
2. `cWaveHeightsFFT` "no consumer" correct but incomplete: read by the blur chain and a CPU staging readback (`waveHeightsStaging`, 5-texture ring), never a shipped surface. Size UNKNOWN, not assumed.
3. Wind is runtime state with data-driven rules. A labelled unit vector is defensible only because the engine's first frame is `(1,0)`; fix = generate from `<WeatherFeature><Wind>` + `<RealWindFeature>`, class 9.
4. `cWindStrength` vs `cWaveWindSpeed` must not be merged.

---

### D7. Cross-reference: delivery chain, per-feature audit, inland accounting

#### D7.1 Delivery chain — viewer vs engine

Classes (per `AGENTS.md`): 1 reader never reads · 2 reads part · 3 decoder fails · 4 references unresolved · 5 runtime objects not constructed · 6 GPU resources not created · 7 uploaded not bound · 8 pass does not implement · 9 engine-generated · 10 not in the installation. Delivered = a pass binds it and a shipped shader line reads it.

Snapshot 2026-11-10 (2026-11-13 corrections marked):

| | engine expects | viewer delivered |
|---|---:|---:|
| textures sampled by `water_ocean.fx` | 20 | 3 (t40 WaterInfos, t7 depth, t8 reflection) — before 2026-11-12; sea pass then added the two small-wave volumes, gradient maps, surf maps, scene-colour copy |
| techniques in `water_ocean.fx` | 12 (7 compute) | 0 at snapshot; FFT chain + surface now run (`OCEAN.md` §6, `EFFECTS.md` §14) |
| compute techniques run per frame | 7 | 0 at snapshot |
| shipped water textures the loader can upload | 10 | 6 at snapshot (4 blocked by format); three format gaps closed same day (D3.2) |

```
WaterInfos       uploaded -> bound -> shader reads .r/.b (and .g/.a via foam/surf)   consumption gap: g,b,a partial
WaterFlow        read into WaterGrid -> printed -> nothing                          no upload (INLAND.md §8)
foam             uploaded -> bound -> but the SRV slot collided with the terrain bake  D7.2
caustics         file loaded by the engine -> no live shader read                   dead asset
perlin           legacy A16B16G16R16F -> closed by RawDds                           loadable now
noise2           BC7 2D, loadable -> never loaded                                   no loader call
noise3D          volume R8, loader refuses -> closed by UploadRawDdsVolume          loadable now
waves_small      BC6H volume, loader refuses -> closed, layout checked              format legality UNVERIFIED
underwater       BC7 2D, loadable -> never loaded                                   no loader call
reflection col   bound -> terrain only, 1 mip -> full res + 3 mips in the captures   content gap
reflection dep   created + written -> no SRV                                        no view
scene colour     exists as MSAA RT -> resolved only after the water                 ordering
splines          parsed -> ribbon mesh + flow map, drawn by the ocean pass          delivered for rivers/lakes
wave params      parsed -> printed -> cbHeightMapInit                               delivered (OCEAN.md §5.2)
FFT / physical   compute chains run; the displaced patch geometry does not           D7.3
sky cube         the viewer's sky pass is full-screen, not a 64² cube               not bound
```

Ambiguity kept: D1.9 (2026-11-12) lists `WaterFlow` as bound `cWaterFlowMap` (t44); this chain lists `WaterFlow` as "no upload".

#### D7.2 The two slot defects (do not merge as-is)

- `WaterPass.FoamSrvSlot = 31` collided with the terrain bake's level-0 SRV: `Dx12Viewer.cs:933 CreateAlbedoTexture` (foam to slot 31) → `:935 CreateBakePool` → `TerrainBakeTargets.WriteSrvs` overwrites slot 31 with a `Texture2DArray` level-0 view of the baked albedo. Water sampled terrain albedo as `cWaterFoamMap`; no log line said so (the foam line is true when written, false one call later). Fix the slot (a second range in the existing table costs zero root dwords): move `MaterialMapSlot 34 → 40`, water textures at heap 34..39 in one range (foam 34, noise2 35, noise3D 36, perlin 37, underwater 38, spare 39), keep 31/32 as bake views. A later note described the collision as `34 == MaterialMapSlot`; same class of defect, same fix.
- Foam path was a typed literal: `Dx12Viewer.Terrain.cs:578` hardcoded `"data/graphics/effects/water/foam01_0.dds"` while `GameEngineTextureSet.WaterFoam = "data/graphics/effects/water/foam01.psd"` and a `<stem>_0.dds` resolver exists. A mod moving the texture gets `NF-WATER-FOAM` instead of a resolved path.

#### D7.3 Per-feature cross-reference (2026-11-11 snapshot, 62 rows)

12 MATCHES, 15 DEVIATES, 25 NOT IMPLEMENTED, 10 NOT IN DATA — groups A-K. Audit as it was; later implementations: `EFFECTS.md` §14 (surf, caustics, refraction colour, waterfall particles), `INLAND.md` §6-§7 (rivers/lakes, flow map), `OCEAN.md` §6 (FFT).

| row | item | state | detail |
|---|---|---|---|
| A1 | deep colour | DEVIATES | no gamma decode (`Water.cs:68-78`); exe `pow(x,2.2)` at `0x141dab15d/165/16b`, exponent `0x14550da78` |
| A2 | shallow colour | DEVIATES | same decode; use `max(0.01, 2−shallow·2)·absorption` matches `:517` |
| A3 | `cWaterQuality` | NOT IN DATA | keep 1.0 + `RO-WATER-QUALITY` |
| A4 | `nightFactor` | DEVIATES | hardcoded 1 although `cDayNight` is uploaded in the same b0 block (`141e67b25`); `Water.cs:83` "no recovered source" stale for `cDayNight` |
| A5 | shadow term | NOT IMPLEMENTED | hardcoded 1 (`:437`, `:449`, `:528`, `:671`) |
| A6 | polluted-water lerps | NOT IN DATA | `cWaterQuality = 1` makes them identity; constants must stay sourced from `:39-41` if quality lands |
| A7 | green lift | MATCHES | ×1.0 at roughness 1 |
| A8 | `cAbsorption` | MATCHES | `141e684eb` |
| B1 | `.r` → depth ranges | MATCHES | cell copied verbatim `141d191ae` |
| B2 | 5-tap ±25 average | NOT IMPLEMENTED | one texel today |
| B3 | `cUnderwaterHeightMap` correction | NOT IMPLEMENTED | |
| B4 | sampler | DEVIATES | `Load` instead of `SampleLevel`; sampler declared, unused (blockiness, `OCEAN.md` §8.2) |
| B5 | uv scale | DEVIATES | viewer divided by island footprint; engine divides by grid texture dims (`141dab091/0a1`) = session (D2.3) |
| C1 | gradient taps | DEVIATES | viewer targets single-mip → no minification filtering; engine `UPSCALED` + auto-mip |
| C2 | small/large lerp | DEVIATES | viewer lerped by optical `viewDepth`; engine uses `WaterInfos.r` |
| C3 | `grad *= 0.5+\|r\|^0.1·0.5` | MATCHES | |
| C4 | `cTexelLengthX2` | MATCHES | value right, typed twice |
| C5 | `roughnessNoise` | NOT IMPLEMENTED | needs flow + `cNoiseTex3D` |
| C6 | perlin far-field blend | NOT IMPLEMENTED | texture never bound; `PATCH_BLEND_BEGIN/END` 35/320; horizon-only gain |
| C7 | detail normals | NOT IMPLEMENTED | two `SampleGrad` taps; largest near-field gain |
| D1 | the two volumes | MATCHES | bound, consumed by the gradient passes; surface correctly does not tap them |
| D2 | `cUVScale`/`cUVOffset` | MATCHES | not per-patch (`OCEAN.md` §0.1 C10) |
| D3 | per-patch `cUVBase`/`cPerlinMovement` | NOT IMPLEMENTED | needed only with C6 |
| D4 | `gradient.a` fold | NOT IMPLEMENTED | viewer comment claiming it was applied was false |
| E1 | dispatch chain | MATCHES | 11 dispatches at snapshot; capture ~24 with mip generators |
| E2 | displaced surface | NOT IMPLEMENTED | one quad |
| E3 | patch cascade | NOT IMPLEMENTED | cascade source NOT FOUND; only consumer read |
| E4 | `cPhysicalWavesMap0/1` | NOT IMPLEMENTED | now delivered (`EFFECTS.md` §14.5) |
| E5 | coast/trapezoid waves | NOT IN DATA | block commented out in the ocean shader; shore foam is the particle system |
| E6 | `cWaveHeightsFFT` downsample/blur | NOT IN DATA | no shipped surface reads it (D6.2) |
| F1 | painted foam | DEVIATES | no coarse sample, no `flowDir`/`flowIntensity`, no `animNoise`/`animNoise2`, texture not bound |
| F2 | `animNoise` | NOT IMPLEMENTED | `cNoiseTex3D` |
| F3 | binding | NOT IMPLEMENTED | commented out (slot collision) while `ReportWaterInputs` printed that it parses |
| F4 | foam colour | DEVIATES | only through A4/I1 (formula matches) |
| F5 | coast/beach foam particles | NOT IMPLEMENTED | own GPU pass |
| F6 | foam gate `waterInfos.a` | MATCHES | |
| G1 | `CalculateWaterCausticIntensity` | NOT IMPLEMENTED at snapshot | now ported, `EFFECTS.md` §13 |
| G2 | `<CausticsIntensity>` | DEVIATES | not parsed (`AmbientWater.cs` had no field); now uploaded |
| G3 | `cWetness` | NOT IN DATA for water | 0 hits in every water shader; props/terrain |
| G4 | `cSOIntensity` | NOT IN DATA | same scan |
| H1 | planar target | DEVIATES | 1 mip, scale factor has no writer; now full res + 3 mips |
| H2 | 10-tap filter | MATCHES | verbatim |
| H3 | filter mip = `roughness` | DEVIATES | `Load` at mip 0 |
| H4 | reflection depth crop | NOT IMPLEMENTED | depth created, no SRV |
| H5 | `planarReflection`/`reflectionMapAlpha` | DEVIATES | `min(0.9, a)` only → over-reflects where the normal tilts |
| H6 | `reflectionOffsetFactor` | NOT IMPLEMENTED | |
| H7 | sky cube | NOT IMPLEMENTED | horizon gain |
| H8 | props/models in reflection | NOT IMPLEMENTED | captures show the engine draws terrain only there too |
| I1 | `psShadow2Obj(8,10,…)` | NOT IMPLEMENTED | hardcoded 1; feeds A5, absorption path, F4, specular |
| I2 | `cWaterShadow` | NOT IN DATA | identifier in no water shader; do not add |
| I3 | `WATER_STENCIL_REF` write | NOT IMPLEMENTED | no stencil plane; water PSO has no depth-stencil state |
| I4 | decal stencil test | NOT IMPLEMENTED | frame code comment claimed the gate existed |
| J1 | refraction at offset UV | NOT IMPLEMENTED | needs colour copy; now delivered |
| J2 | depth fallback | NOT IMPLEMENTED | |
| J3 | absorption/caustics on refraction | DEVIATES | algebra equivalent for the view-independent case but cannot carry caustics (now delivered) |
| J4 | final lerp / shore transparency | MATCHES | missing `step(1, bed.y)` matters only above sea level |
| J5 | `ApplyScattering` | NOT IMPLEMENTED for water | constants are the blocker (`OCEAN.md` §4.8) |
| J6 | `ApplyUndiscovered` | NOT IN DATA for the editor | |
| K1 | `cTimer.x` | DEVIATES | wall time instead of render time; acceptable as labelled viewer rule, must be the same clock as the FFT chain |
| K2 | `cWaveTime` | MATCHES | rate 0.1 |
| K3 | `cRealTimer` | NOT IN DATA | no water effect reads it |
| K4 | 0.04 caustics phase | NOT IN DATA | live path analytic; block dead |

Cheapest fixes needing no new resource: gamma-decode the two colours; `nightFactor` + `shadowFinal` from values the pass already has; gradient lerp by `WaterInfos.r` plus the `|N.y|` reflection factor.

#### D7.4 Inland water: every declared river and lake accounted for (CROSSREF-1800)

Sources: `SequenceCore --water-audit` (301 islands), the viewer's build accounting, `C:\Users\vadim\AppData\Local\Temp\opencode\water-crossref-1800.csv` (pre-change join).

What was wrong: pre-change join showed 536 rivers declared / 509 built, 6 lakes declared / 2 built. 25 of 27 missing rivers printed `carry no WaterColor`; the rest were silent (degenerate spline, or knots without `<Width>`, dropped without a line). `colony01_c_01` (48 declared / 47 built, 0 no-colour): one river vanished with no reason.

`RiverMesh.Build` now counts every `River`/`Lake` spline and records exactly one reason per unbuilt one:

| reason | meaning |
|---|---|
| `no WaterColor` | `<River>`/`<Lake>` block carries no `WaterColor`; engine fallback colour not recovered |
| `no Width (engine default NOT FOUND)` | no knot carries `<Width>`; engine default not recovered; no width invented |
| `degenerate spline (<3 points / zero length)` | fewer usable knots than the ribbon needs (2 river, 3 lake), or every direction between consecutive points is zero |
| `malformed knots (N)` | N knots unparseable, too few survive |
| `not a River/Lake object` | water role neither; not declared inland water, not counted |

```
water    river/lake not built: River 1001608 at (304.5, 44.31, 647) - degenerate spline (<3 points / zero length)
```
```
water    rivers 48 declared, 47 built, 1 reported (degenerate spline (<3 points / zero length) x1)
water    lakes 0 declared, 0 built, 0 reported
```

`declared = built + reported` is an invariant; `… ACCOUNTING FAIL: …` printed if broken.

`colony01_c_01` (CONFIRMED): the missing river's spline has fewer than two usable knots → degenerate `BezierPath`; now reported with position; no default geometry; stays unbuilt.

Per-island identity — 21 islands with a skip (17 rivers short, 4 lakes short in the pre-change join) plus two reference islands. `work/waves/accounting-focus.ps1`, logs `%TEMP%\opencode\water-accounting-focus\`, CSV `%TEMP%\opencode\water-accounting-focus.csv`:

| island | rivers declared | built | reported | identity | lakes declared | built | reported | identity |
|---|---|---|---|---|---|---|---|---|
| scenario03_storyisland_04 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| scenario03_s_03 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_c_01 | 48 | 47 | 1 | OK | 0 | 0 | 0 | OK |
| campaign_colony01_prologue | 21 | 14 | 7 | OK | 0 | 0 | 0 | OK |
| colony01_l_03 | 4 | 3 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_l_03_river_01 | 10 | 9 | 1 | OK | 0 | 0 | 0 | OK |
| colony01_s_03 | 3 | 2 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_3rdparty08_01 | 3 | 0 | 3 | OK | 0 | 0 | 0 | OK |
| moderate_l_03 | 1 | 0 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_03_river_01 | 6 | 5 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_09 | 6 | 4 | 2 | OK | 0 | 0 | 0 | OK |
| moderate_l_09_river_01 | 10 | 8 | 2 | OK | 0 | 0 | 0 | OK |
| moderate_l_12 | 4 | 3 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_12_river_01 | 8 | 7 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_s_03 | 2 | 1 | 1 | OK | 0 | 0 | 0 | OK |
| moderate_l_14 | 1 | 0 | 1 | OK | 1 | 0 | 1 | OK |
| moderate_l_14_river_01 | 14 | 13 | 1 | OK | 1 | 0 | 1 | OK |
| moderate_s_05 | 0 | 0 | 0 | OK | 1 | 0 | 1 | OK |
| moderate_s_11 | 0 | 0 | 0 | OK | 1 | 0 | 1 | OK |
| campaign_moderate_player01_01 | 5 | 5 | 0 | OK | 0 | 0 | 0 | OK |
| colony01_l_06_river_01 | 5 | 5 | 0 | OK | 0 | 0 | 0 | OK |

21/21 OK. Remaining 280 islands have declared == built in the pre-change join (identity `N = N + 0`); balance line printed on every island.

Totals over 301 (pre-change join; new accounting reproduces declared/built exactly on the 21):

| kind | declared | built | reported |
|---|---|---|---|
| rivers | 536 | 509 | 27 |
| lakes | 6 | 2 | 4 |

Reason histogram (31 per-object lines in the 21-island run; 25 + 6 = 27 rivers + 4 lakes):

| reason | count | where |
|---|---|---|
| `no WaterColor` | 25 | rivers 23, lakes 2 (`moderate_l_14`, `moderate_s_05`) |
| `degenerate spline (<3 points / zero length)` | 6 | rivers 4, lakes 2 (`moderate_l_14`, `moderate_s_11`) |
| `no Width (engine default NOT FOUND)` | 0 | — |
| `malformed knots (N)` | 0 | — |
| `not a River/Lake object` | 0 | counted, never reported: CoastLine is not inland water |

- `no <Width>` hypothesis disproven for this population: short `moderate_l_*_river_01` rivers are `degenerate spline` (fewer than two usable knots). `moderate_l_03`'s single river has no knot, so no position.
- Ambiguity kept: lake histogram lists `moderate_l_14` under both reasons, though the identity table shows it with 1 reported lake.
- Full sweep: `work/waves/accounting.ps1`, all 301, writes `%TEMP%\opencode\water-accounting-1800.csv` (`riversDeclared/riversBuilt/riversReported/riversIdentity/lakes…/lakesIdentity`); ~100 s per island (island load dominates); complete at 301 data rows. Completion not recorded in the source.

---

### D8. Port plan and status (PORT-PLAN)

Goal: viewer's sea = shipped sea (FFT swell, correct data path, engine reflection, quadtree ocean mesh) without regressing frame time. Each step gated by a headless frame at fixed `--scene-time` and a measured cost (`docs/RULES.md`, `docs/process/ENGINEERING-STANDARDS.md`). Shipped-behaviour authority: `docs/anno1800/engine/ENGINE-WATER.md` §0.0 (2026-11-14, 15 RenderDoc captures + shipped shader sources) and §2.2/§3/§5.

#### D8.1 Steps

| # | step | state | cost per frame |
|---|---|---|---|
| 1 | FFT simulation + large-wave map (3-slot ring `548/546/547` by frame mod 3; ocean reads the slot written two frames earlier) | closed — shipped DXBC chain runs (28 dispatches); `cWindDirection` parsed from ambient `<WindDirection>` (7 of 116 documents, always above `<WindStrength>`), written into the chain; `cUVBase` retired as an equivalence; wave-height chain confirmed unused by the surface | ~24 dispatches, sub-millisecond |
| 2 | small-wave `× 0.8` in the displacement mix | already correct — verified, no change | 0 |
| 3 | session-wide 2 m RGBA8 water-info map, `cWaterInfoCoord = 1/session size` | design written (D5) — island-local map texel-identical for one island; open gap is the layer mask | 0 (data only; 1184² RGBA8 ≈ 5.6 MB) |
| 4 | planar reflection: terrain only, full res, 3 mips, blur into mips 1/2, ocean samples the colour map | design written (`water/REFLECTION-DESIGN.md`) — viewer has no reflection (0 targets, 0 passes) | the expensive step — second full-res (3840×2160) terrain render + 2 mip-sized blurs + 2 region copies; ≈200 MiB VRAM at 4K |
| 5 | ocean mesh: CPU quadtree of 8–128 m patches, one 129×129 grid, dry patches culled | not started (source says "what unblocks `cUVBase`"; superseded by D8.2 correction) | ~161 draws, 1 instance each (vs one camera-centred quad) |

Ambiguity kept: step 1 says 28 dispatches and costs "~24 dispatches"; D8.2 says 28 per frame, 29 on the first; D7.3 E1 says 11 at the 2026-11-11 snapshot and ~24 in the capture.

#### D8.2 Real FFT state (audit 2026-11-14, `water/FFT-CHAIN-AUDIT.md`)

All seven compute techniques run shipped DXBC: `InitWaveHeightMap` (32×32, once), `UpdateWaveSpectrumCS` (32×32), `FftCS1` ×6 (768×1×1, A→B→A→B→A→B→A), `OceanFFTWrapUp` (16×16), `OceanGradients2` + `OceanGradients` (32×32), `GenerateMipsTex2D` ×9 per gradient map — 28 dispatches per frame, 29 on the first. No shipped kernel missing; nothing ported.

| item | consequence | verdict |
|---|---|---|
| `cWindDirection` | feeds `Phillips(K, W, …)` in `csInitWaveHeightMap` only → whole large-wave field runs along +x instead of session wind. `(1,0)` is the engine initial state; missing is the shipped animation (900±300 s period, ±90°, 120 s blend) | the only visible gap — fix site `Environment/OceanFftConstants.cs:132` |
| `cUVBase = 0` | equivalence: viewer UV is world-anchored, zero reconstructs the same perlin field | reclassify, do not "fix" |
| `OceanWaveHeightsDownsample` / `Blur_1` / `Blur_2` | not run; surface never samples `cWaveHeightsFFT` (156 shader files); consumer is the `waveHeightsStaging` readback ring | image-neutral |
| `FftCS2` | built, never dispatched; `_2` equals `_1` only at stage 6, which `_1` already runs | harmless |

Correction: the quadtree mesh is not required for `cUVBase` (earlier plan claim disproved by the audit). Still needed for near-shore detail and draw structure.

#### D8.3 Closed: `cWindDirection` parsed, `cUVBase` retired

- `<WindDirection><x/><y/></>` ships in the ambient documents (7 of 116, always immediately above `<WindStrength>`); `AmbientWater.WindDirection` parses it; `OceanFftConstants.From` writes it raw (no normalisation; Phillips reads `Kcos = dot(K, W)`).
- `south_america_caribic_01` does not carry it → omission stays, stating the count and why `(+1, 0)` is neutral: unit length keeps the amplitude scale (zero cancels every wave, non-unit rescales through `Kcos²`); only crest direction is a viewer choice.
- Tests: `tests/IslandEditor.Tests/AmbientWindDirectionTests.cs`, 3/3 pass (parse-with, parse-without, shipped-vector-vs-neutral).
- `cUVBase = patchOrigin/(cDisplacementScale·cOceanPatchLength)·cPerlinSize` (`0x141d1af47/0x141d1af4f`, i.e. `origin × 0.0625 × 2.6`; capture `(353.6, 403.0)` = `(2176, 2480) × 0.1625`) telescopes with patch-local `uvCoords` (`water_ocean.fx:129,139`) into `(world·cUVScale + cUVOffset)·cPerlinSize` = what `cUVBase = 0` gives with world-anchored UV. Nothing uploaded, no quadtree needed.
- Wave-height chain unused by the surface: `GetFFTWaveDisplacement/Height` (`functions_water.fxh:67-100`) sample only the two BC6H volumes and `cLargeWaveDisplacementMap`; `cWaveHeightsFFT` read only by `psOceanWaveHeightsBlur` (`water_ocean.fx:1019`). `RO-WATER-FFT water.fft.heights` omission correct as written.

#### D8.4 Step 2 — no change needed

Shipped `functions_water.fxh:73-74` applies `* 0.8` to both small-wave channels in `GetFFTWaveDisplacement` only; `GetFFTWaveHeight` (`:91,96`) does not. `Shaders/Water.hlsl` matches:

```
wavesSmall.xz = wavesXZ.SampleLevel(...).xy * 0.8;   // :73
wavesSmall.y  = wavesY.SampleLevel(...).x  * 0.8;    // :74
float small   = wavesY.SampleLevel(...).x;           // height: no 0.8   (:91)
```

#### D8.5 What "fully" means for the sea

Delivered only when a pass binds the resource and the shader reads it, evidenced by a frame diff:
- large-wave map: bound by the ocean pixel shader (`cLargeWaveDisplacementMap`), displacement visibly changes between two `--scene-time` values;
- water-info map: the session map bound at `t8/t9`, shore blend matching captured `cWaterInfoCoord`;
- reflection: colour map (not the temp) sampled, mips 1/2 carry the blurred copies;
- mesh: near-shore patches at 8–16 m so the shoreline does not show quad seams.

#### D8.6 Known omissions until their step

`RO-WATER`: no FFT large waves (step 1), no beach particle foam (separate pass), river flow/foam/refraction (`cInlandWaterClusterFlowTex`, `cColorBufferMap`); distance fade is `RO-ATMOSPHERE` until `cScatteringStart/Factor/Intensity` are recovered (Ghidra item, `ENGINE-WATER.md` §4.8).

Note: "no FFT large waves (step 1)" predates step 1's "closed" state in D8.1.

---

### D9. Limits and open unknowns

#### D9.1 What the captures do not show

1. No texture bindings: `rd_event.py` reports `srvs=[]`, `uavs=[]` on the water events checked; for these DXIL shaders `GetShaderReflection().readOnlyResources` is empty → SRV/UAV names/registers unreadable. Only that a draw happened.
2. No resource names: every `targets[].name` is `""` in all nine captures; formats, sizes, mips, MSAA known; which RGBA16F a pass writes is not.
3. No shader identity: stage/shader ids capture-local; "this is `water_ocean.fx`" inferred from the block set.
4. No proof a bound value is used; the shipped shader line is the other half.
5. No per-frame animation rate: `cWaterCausticsOffset`, `cWaveTime` have nine samples at unknown wall-clock times; only the per-frame relation (captures §D, former DATA §6.3) is derivable.
6. No clock origin: two independent accumulators, start unknown; drift over a long session unknown.
7. Five of the eight profiles unobserved — uncaptured, not nonexistent.
8. Only two session grid sizes (2048, 2368); no frame with an island footprint differing from session size — grid question settled by the exe (D2.3).
9. No night, dusk or weather `cbWater`; all day frames.
10. `cbInlandWater` absent ≠ no rivers (two frames bind none).
11. One sample of non-zero `cSettings1.xy` ((544, 560) once); rule not evidenced.
12. `cTexelSize = 0` in 9/9 frames recorded, not explained.
13. A compute stage on a draw event is not a dispatch: `GetShaderReflection(Compute)` reflects the last-bound compute PSO; do not read `cbWaterPhysicalWaves` off a draw event.
14. No pixels: no frame diff; everything is a binding.
15. Per capture ≠ per session: identical `cbWater`, `cWaterInfoCoord` and both inland rectangles → 100367/125265/136537/155420 draw the same two river bodies; 18345/21198/41884 share one `cbWater` and one `cWindDirection` (one session's weather). Nine frames cover at most four sessions and three deep/shallow pairs.

#### D9.2 Remaining data-side unknowns

- Writer of `water manager +0x164..+0x178` (colours) and `+0x24..+0x30` (absorption, caustics, light/view depth). Fill instructions named (D4.1); source INFERRED as ambient `<Water>` from field order and defaults. One live read of `*(0x1462bc748)+0x24..+0x30` and `+0x164..+0x178` vs the XML settles it and the gamma decode. (Offsets `+0x24..+0x30` here vs `+0x154..+0x160` in D4.1 for the same four fields — kept as written.)
- `cWaterQuality`'s writer (D6.4).
- `settings+0xf0` (reflection target scale, `141ec3ce5`) — read live as 1.0 at Water quality 2; writer unfound.
- Cascade list `FUN_141ec76d0` (patch xz/size/lod, stride 0x24) — only consumer `0x141d1aa10` read.
- Per-patch factor `k` in `cUVBase = patchXZ/(patchLen·dispScale)·[RDX+0xc]` and the `cPerlinMovement` multiplier `[RDX+0x10]` — `RDX` identity not established. (D8.3 retires `cUVBase` as a gap.)
- `waves_small_xz_%02u.dds` (`0x1451f65e0`) — per-slice file name for the small-wave volume; dev-time bake/cache writer or runtime path not established; lead for regenerating the volume instead of decoding the DDS.
- `.rdp` files named by no `.cfg` (D3.3) — shipped and decodable, not claimed unused.
- `cPerlinNoiseTex` slot→bind edge: path (`0x14520d6b0`), load (`0x141ec36ff`, manager `+0x98`), name bind (`0x141d1bfbe`) each confirmed; store→load link between manager slot and bind not traced. One live texture-name dump or one `stores` pass closes it.
- Spline→ribbon builder address (`INLAND.md` §2).
- Anno 117 counterpart of `cUnderwaterHeightMap` is `cTerrainSDF`; producing target/bake not traced. No 117 `GameProfile` exists → for 117 every water resource is class A at the outermost stage; report 117 as unsupported, not "missing water data".

#### D9.3 Further evidence (files)

- Captures §E0-§2: reproduction commands and one table per capture (eight captures, ~140 lines); §3 merged ranges, §4-§6 set tables, §7-§9 answers.
- `docs/anno1800/water/WATER-ASSETS-2026-11-11.md` and `docs/anno1800/water/data/water-assets-1800.csv` — 44,392-path listing (41,276 island data).
- `docs/anno1800/reference/testings/RD3D-SHADOW-WATER.md`, `RD3D-RTT-DEFINITIONS.md`, `RD3D-TARGETS.md` — decompiled dumps cited by line.
- Captures §X — exe ↔ capture ↔ data cross-reference; its §5 wave-clock claim is superseded by the former DATA §6.3 (now captures §D).
- Per-capture `<capture>.water.jsonl` files and `data\water-live-1800.csv` — measurements.

## K. Captures (former ANNO1800-WATER-CAPTURES.md; its section ids are kept after "K.": §E5.1 → §K.E5.1)

### K.R. Regions

Values are region-scoped (`AGENTS.md`): a capture proves values for its own region only. One region is finished before the next is captured.

| region | island prefix | captures | state |
|---|---|---|---|
| Old World | `moderate_*` | 2026-11-24 set (11 frames, register below) | **trace in progress** (§P) |
| New World | `south_america_*` / colony01 | `anno1800_frame100367` (2026-11-12, file deleted; values in §E, §X) | partial, old set only |
| Arctic | `arctic_*` | none | not captured |
| Enbesa | `africa_*` | none | not captured |
| unknown | — | 2026-11-12 frames with region UNKNOWN (§E) | values kept, region unresolved |

#### K.R.1 Old World (moderate)

§P stage results land here as they are measured.

#### K.R.2 New World

Only the 2026-11-12 `anno1800_frame100367` values (§E, §X). Recapture after the Old World is finished.

#### K.R.3 Arctic

Not captured.

#### K.R.4 Enbesa

Not captured.

### K.Capture register — every Anno 1800 water capture

The only list of Anno 1800 water captures. Other documents cite a capture by its first-column name.

| set | capture | region / view | `.rdc` on disk | extracted |
|---|---|---|---|---|
| 2026-11-12 | `anno1800_frame100367` | New World, rivers + waterfalls | **deleted** (storage cleanup); values kept in §E1–§E9 and §X | §E1–§E9 |
| 2026-11-12 | `anno1800_frame12456`, `day_frame14099`, `m01_frame18345`, `m01_frame21198`, `m01_frame41884`, `anno1800_frame125265`, `anno1800_frame155420`, `anno1800_frame136537` | region mostly UNKNOWN (`CATALOG.json`) | **deleted**; values kept in §2–§4 | §2–§4 |
| 2026-11-24 | `moderate_wormways_topdown_sea_frame51914` | Old World, small island, open sea top-down — **reference** | yes | `rd_water`: 119 water events of 1131 |
| 2026-11-24 | `moderate_wormways_topdown_sea_b_frame51160` | Old World, Wormways Prison top-down, 754 frames before the reference (F12 by hand) | yes | `rd_water`: 119 water events of 1121 |
| 2026-11-24 | `moderate_unsettled_coast_z0_frame27184` | Old World, close shoreline | yes | `rd_water`: 603 of 3161 water events |
| 2026-11-24 | `moderate_unsettled_coast_z1_frame27446` | Old World, river mouth | yes | `rd_water`: 586 of 2789 water events |
| 2026-11-24 | `moderate_unsettled_coast_z2_frame29402` | Old World, river + waterfall + far sea | yes | `rd_water`: 510 of 2339 water events |
| 2026-11-24 | `moderate_unsettled_coast_z3_frame29852` | Old World, whole coast, open sea | yes | `rd_water`: 493 of 2024 water events |
| 2026-11-24 | `moderate_unsettled_coast_far_frame23022` | Old World, wide view | yes | `rd_water`: 467 of 1992 water events |
| 2026-11-24 | `moderate_waterfall_basin_frame38458` | Old World, waterfall basin (in-game blocky water squares) | yes | `rd_water`: 136 of 1382 water events |
| 2026-11-24 | `moderate_river_topdown_frame41422` | Old World, river top-down (blocky squares) | yes | `rd_water`: 378 of 2718 water events |
| 2026-11-24 | `moderate_topdown_coast_river_1_frame41060` / `_2_frame43061` | Old World, beach + river, two frames apart | yes | `rd_water`: 213 of 1731 / 174 of 1082 water events |
| 2026-11-24 | `trade_routes_ui_frame12410` | UI map (control frame) | yes | `rd_water`: 0 of 204 (no water pass under the UI) water events |

- 2026-11-24 files: `C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures\` (raw `*.water.jsonl` next to each `.rdc`; per-capture inventories in `docs/audit/captures1800/`).
- Taken through the launch shim `tools/rdc/anno1800/` (procedure: `docs/anno1800/tools/RENDERDOC-CAPTURE.md`).
- These are **Old World** values only. Trace plan: §P; results go here and in §X, not in new files.

---

### K.P. The captures (`C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures\`)

| capture | what it shows | primary use |
|---|---|---|
| `moderate_wormways_topdown_sea_frame51914` | small island, open sea all round, top-down, surf ring | **reference frame**: FFT, patches, surf, colour |
| `moderate_unsettled_coast_z0_frame27184` | close shoreline, wet rock, shallow water | surf, wetness, shallow colour, detail normals |
| `moderate_unsettled_coast_z1_frame27446` | river mouth into the coast | river→sea transition, flow map |
| `moderate_unsettled_coast_z2_frame29402` | river, waterfall, mountains, sea behind | waterfalls, river, far sea |
| `moderate_unsettled_coast_z3_frame29852` | whole coast, two waterfalls, open sea with whitecaps | cascade bands, PATCH_BLEND, foam |
| `moderate_unsettled_coast_far_frame23022` | wide island view | far field, perlin blend, horizon |
| `moderate_waterfall_basin_frame38458` | waterfall basin, blocky water squares | waterfall particles, inland water squares |
| `moderate_river_topdown_frame41422` | river top-down, blocky patches | river ribbon, flow tex, inland squares |
| `moderate_topdown_coast_river_1_frame41060` | top-down coast, beach, river | beach wetness, coast fills |
| `moderate_topdown_coast_river_2_frame43061` | same area, later frame | time-step deltas (wave clock, surf cadence) |
| `trade_routes_ui_frame12410` | UI map, no 3D | control: which water passes still run under UI |

### K.P. Phase 0 — inventory (every capture)

- `rd_inventory.py`: marker tree, event ranges, draw/dispatch counts, one full bound state per water marker.
- `rd_water.py`: every event touching a water-named resource, all water constant blocks with values, every water texture's format/size/mips.
- Output: `docs/audit/captures1800/<capture>.json` + `.water.jsonl`.
- Deliverable: one **pass-order table** (marker → events → shader hash → targets) shared by all 11 frames, per-frame differences noted. Every later phase cites it.

### K.P. Phase 1 — the daisy chain, stage by stage

Per stage record: producer event, shader (DXBC hash + matching shipped `.fxo` technique), every input (SRV/CB with values), every output (target/UAV format, size, mips), consumer event. Arrow evidence per link (`AGENTS.md`).

1. **Frame constants** — `cbPerFrame` (`cTimer`, `cWaveTime`, wind, `cWetness`, `cRainDensity`, time of day), `cbScattering`, light direction, camera; time deltas across the two `topdown_coast_river` frames give the clocks' real rates.
2. **Ambient `<Water>` block on the GPU** — every ambient field (`WindStrength`, `WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping`, `WaveSeed`, `LightDepth`, colours, `ViewDepth`) found as a register value; matched to the island's ambient XML and exe offsets `+0xB2C…`.
3. **FFT spectrum chain** — init, `UpdateWaveSpectrumCS`, radix stages, wrap-up, displacement and both gradient maps; dispatch counts, sizes, formats, the 10-mip chain; `cOceanPatchLength`, `cWaveAmplitude`, `cWaveSeed`, `cChoppyScale`, `cUVScale`.
4. **Small-wave volumes** (`cSmallWaveDisplacementMapXZ/_Y`, t41/t42) — producer or shipped file, size, slice count, how the third axis follows `cWaveTime`.
5. **Water-info / flow maps** — `cWaterInfoMap`, `cWaterInfoCoord` (1/2016?), `cWaterFlowMap`, session grid fill, how island grids are copied in (the mask gate), cell size.
6. **Surf simulation** (`MT_WATER` Physical Waves) — dispatches per frame, window size/origin relative to camera, `cPhysicalWaves*` constants, state texture format, spawn/source terms; delta between the two coast frames → step cadence.
7. **Ocean patch cascade** — every ocean surface draw: patch size, `cUVBase`/patch matrix per draw, instance counts, join list, `PATCH_BLEND_BEGIN/END`, perlin constants, cull rules, depth/stencil state, blend state (dual-source).
8. **Ocean pixel stage inputs** — every SRV the surface PS reads, with contents at one picked pixel per capture (`rd_pixel.py` + shader debugger): gradients, detail normals, reflection, refraction copy, depth copy, sky cube, foam, caustics, shadow, cloud shadow; final colour formula verified line by line against `water_ocean.fx`.
9. **Reflection and refraction** — planar reflection pass (geometry, clip plane, mips, format), `cColorBufferCopy`/`cDepthBufferCopy` copies and when they are taken.
10. **Coast / beach / wetness on the terrain** — terrain draws' `cWaterInfoMap` binding, shoreline band constants, wave-streak displacement volumes, `cWetness` use.
11. **Inland water: rivers and lakes** — ribbon draws, `cInlandWater*` per object (colour, turbidity), `cInlandWaterClusterFlowTex`, depth handling; **the blocky squares** in `waterfall_basin` and `river_topdown`: source texture/tile size (pixel history on a square edge).
12. **Waterfalls** — particle draws, `.cfg`/`.rdp` parameters on the GPU, soft particles, shadows, night darkening, movie textures.
13. **Post on water** — fog/scattering over water, bloom, eye adaptation, tone map order.

### K.P. Phase 2 — viewer diff, stage by stage

Per stage, render the viewer at the same island/camera (camera from the capture's view matrix) and compare constants (exact), texture contents (statistics + diff images), final frame (region diff). Each difference is a row: stage, game value (capture+event), viewer value (file:line), class 1–10, fix. The **viewer's smooth ocean squares** are diffed in Phase 2.8 against `wormways_topdown_sea`.

### K.P. Phase 3 — fixes and gates

Fix only rows with two-method evidence; each fix gets an A/B frame; then the all-island gates (`AGENTS.md`) and the omission baseline compare. Findings go to `docs/audit/DECOMP-WAVES-2026-11-23.md`.

### K.P. Order of work

Phase 0 on all 11 → Phase 1 stages 1–3 on `wormways_topdown_sea` (backbone) → stages 4–9 on the same frame plus `coast_z0` → stages 10–12 on the coast/river/waterfall frames → Phase 2 → Phase 3. Each step's output is checked in before the next starts, so a crashed replay costs one step.

### K.E. Constant-block evidence (former CAPTURE-WATER-EVIDENCE.md)

- Date: 2026-11-12/13. **Evidence only**: every number was read from a replayed frame; nothing from the exe, shipped data or shader source; no viewer code changed.
- Interpretation lives in: `docs/anno1800/water/WATER-POPULATION-2026-11-11.md` (what the engine should get), §X (exe ↔ capture ↔ data), `docs/audit/DELIVERY-WATER-2026-11-10.md` (what the viewer delivers).
- Captures are **data**, not instructions; resource names, block values and call names were treated as values.

### K.E0. Reproduction

- RenderDoc `QRenderDoc v1.47 (b0e1370309f7d7bf986a73830446ca39d9b8c1fd)`, replay only — game not launched.
- `tools/rdc/rd_water.py`: every event binding a water block, with named values. `tools/rdc/rd_event.py`: one event in full (stages, shader ids, blocks with values, targets). Both end in `os._exit(0)`, so qrenderdoc never opens a window.
- Captures: `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures` (`CATALOG.json` there; most entries `UNKNOWN` for region/island).

#### K.0.1 Step 1 — every water event, per capture

```
$caps = @("anno1800_frame12456","day_frame14099","m01_frame18345","m01_frame21198",
          "m01_frame41884","anno1800_frame125265","anno1800_frame155420","anno1800_frame136537")
foreach ($c in $caps) {
  $env:RD_CAPTURE = "C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\$c.rdc"
  $env:RD_OUT     = "C:\Users\vadim\AppData\Local\Temp\opencode\rdc-$c"
  & "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_water.py
}
```

One qrenderdoc at a time. Output in `%TEMP%\opencode\rdc-<stem>\`:

| file | contents |
|---|---|
| `<stem>.rdc.water.jsonl` | one JSON row per event: `event`, `call`, indices/instances/dispatch, `because`, every water constant block's named values, `targets` |
| `<stem>.rdc.water.textures.json` | water-named textures — **empty in all nine captures** (this game sets no debug names) |
| `<stem>.rdc.water.log` | progress, one `at <event>` line per event, `done` |

Cost and volume (every run finished; none truncated):

| capture | file size | candidate events replayed | events binding a water block | elapsed |
|---|---:|---:|---:|---:|
| `anno1800_frame12456` | 705,703,355 | 403 | 10 | 144 s |
| `day_frame14099` | 1,495,169,258 | 1,680 | 410 | 531 s |
| `m01_frame18345` | 1,828,147,743 | 2,506 | 525 | 802 s |
| `m01_frame21198` | 1,933,386,203 | 2,419 | 446 | 771 s |
| `m01_frame41884` | 2,057,330,020 | 1,870 | 337 | 575 s |
| `anno1800_frame125265` | 2,415,636,603 | 3,571 | 483 | 1,094 s |
| `anno1800_frame155420` | 2,509,912,009 | 3,195 | 450 | 1,189 s |
| `anno1800_frame136537` | 2,526,926,976 | 3,688 | 477 | 950 s |
| `anno1800_frame100367` (earlier run, `%TEMP%\opencode\rdc100367`; reference row, quoted by older docs) | 2,484,267,790 | 3,360 | 470 | — |

**Reproducibility:** the new `rdc-anno1800_frame12456` run and the earlier `work\captures\anno1800_frame12456.rdc.water.jsonl` are byte-identical (`SHA-256 7923A1432F37E90D6BFB910FCE74BD2CEA5738D6C5F3BE19AFE74F5A4DC22079`, 92,778 B both).

#### K.0.2 Step 2 — one ocean draw and one reflection event, per capture

```
$jobs = @(
  @{c="anno1800_frame12456"; e="2492,2614"},
  @{c="anno1800_frame125265"; e="19812,17395"}, @{c="anno1800_frame136537"; e="19152,15376"},
  @{c="anno1800_frame155420"; e="15990,12060"}, @{c="day_frame14099"; e="7248,5624"},
  @{c="m01_frame18345"; e="12036,9453"},        @{c="m01_frame21198"; e="12060,9142"},
  @{c="m01_frame41884"; e="11295,9127"},        @{c="anno1800_frame100367"; e="18847,16669"}
)
foreach ($j in $jobs) {
  $env:RD_CAPTURE = "C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\$($j.c).rdc"
  $env:RD_OUT     = "C:\Users\vadim\AppData\Local\Temp\opencode\rdc-$($j.c)"
  $env:RD_EVENT   = $j.e
  & "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_event.py
}
```

Output: `%TEMP%\opencode\rdc-<stem>\<stem>.rdc.event-<id>.json` (34–43 s per capture). Event ids from step 1: the first draw binding `cbWater`+`cbOceanFFT` in **both** VS and PS (the surface draw), and the `cbWaterReflection` event. `anno1800_frame12456` has no such draw (§E1.1).

---

### K.E1. What each capture binds

Eight water constant blocks appear in shader reflection. Legend: `W` `cbWater`, `F` `cbOceanFFT`, `P` `cbOceanFFTPerCall`, `C` `cbFFTPerCall`, `S` `cbWaterPhysicalWaves`, `R` `cbWaterReflection`, `E` `cbWaterEffects`, `I` `cbInlandWater`.

| capture | W | F | P | C | S | R | E | I |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| `anno1800_frame12456` | PS | CS+PS | — | — | — | — | PS+VS | — |
| `day_frame14099` | CS+VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `m01_frame18345` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | — |
| `m01_frame21198` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `m01_frame41884` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame125265` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame155420` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame136537` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |
| `anno1800_frame100367` | VS+PS | CS+VS+PS | VS+PS | CS | CS | PS | PS+VS | VS+PS |

Six of eight frames bind **all eight** blocks; `m01_frame18345` binds seven (no `cbInlandWater`); `anno1800_frame12456` binds three.

#### K.1.1 `anno1800_frame12456` has no ocean-surface draw

- Its three `cbWater`/`cbOceanFFT` draws (events 2492, 2498, 2503; 7146 / 2676 / 483 indices) are the **terrain** pass: VS `ResourceId::1714` binds `cbTerrainNode` and `cbTerrainRenderParams`; PS `ResourceId::1842` adds `cbPointLights`/`cbSpotLights`.
- No draw binds `cbOceanFFTPerCall` in VS, i.e. no ocean surface; water constants reach the terrain shader's shoreline terms.
- Corrects §W.3, which lists those three as "ocean surface".
- The 4-vertex draw at 2614 is the water-effects particle simulation: PS `ResourceId::2013`, three `R32G32B32A32_FLOAT` **96×96** targets, no depth target.

---

### K.E2. One table per capture

Values as the capture stores them (7 significant digits); full precision in the `*.water.jsonl` rows (§E0).

#### K.2.1 `anno1800_frame12456`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | PS | 2492, 2498, 2503, 2614 (4) | deep `0.00055 0.0189724 0.0292078`, shallow `0.3606198 0.8170555 0.7954677`, `cWaterInfoCoord 0.0004883 0.0004883`, `cWaterCausticsOffset 0.1877594 0 0.6877594 0.4` |
| `cbOceanFFT` | CS | 2017, 2045, 2073 (3) | see §E3.2 (identical to the PS copies) |
| `cbOceanFFT` | PS | 2492…2614 (4) | `cWaveTime 5.3198805`, `cChoppyScale 1.4`, rest as §E3.2 |
| `cbWaterEffects` | PS | 2614, 2627, 2629, 2631 (4) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 2627, 2629, 2631 (3) | same |
| not bound | `cbOceanFFTPerCall`, `cbFFTPerCall`, `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbInlandWater` | | |

#### K.2.2 `day_frame14099`

`CATALOG.json` game: `UNKNOWN`. Block set, field names and values are the 1800 water pipeline (`cbInlandWater`, not 117's `cbInlandWaterGlobal`); shader ids 1972/1973 differ from the `anno1800_frame*` group (1976/1977), so it is a **different build of the same pipeline** — INFERRED, from block names and ids only.

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 5663…8301 (380 PS, 329 VS) | deep `0.0036972 0.0384727 0.1303519`, shallow `0.0247132 0.7459998 0.8524374`, coord `0.0004223 0.0004223`, caustics `0.1199188 0 0.6199188 0.4` |
| `cbOceanFFT` | CS | 3251, 3298, 3326, 3354, 3384 (5) | `cWaveTime 8.4031916`, `cChoppyScale 1.4` |
| `cbOceanFFT` | VS+PS | 5663…8301 | same |
| `cbOceanFFTPerCall` | VS+PS | 7248…7906 (329 each) | **292 distinct sets** (one per ocean tile), e.g. `cLocalEye`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement` |
| `cbFFTPerCall` | CS | 3259, 3265, 3271, 3277, 3283, 3290 (6) | 6 distinct — one per cascade octave, `cIStride 32768→1`, `cPhaseBase -2.4e-5…-0.7854`, `cThreadCount 98304` |
| `cbWaterPhysicalWaves` | CS | 3384 (1) | `cSettings0 1070.375 1091.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 3384 (1) | same values as the VS/PS copy at that event — the surf compute reads them too |
| `cbWaterReflection` | PS | 5624, 5636 (2) | `cMipMapLevel 0.0` then `1.0` |
| `cbWaterEffects` | PS | 8301, 8314, 8316, 8318 (4) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 8314, 8316, 8318 (3) | same |
| `cbInlandWater` | VS+PS | 3185…7970 (21 VS, 7 PS) | 3 distinct sets — body **B** only, see §E4 |

#### K.2.3 `m01_frame18345`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9494…12761 (509 PS, 315 VS) | deep `0.0016869 0.0179364 0.056374`, shallow `0.0 0.5731596 0.638779`, coord `0.0004883 0.0004883`, caustics `0.2238312 0 0.7238312 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 4891, 4938, 4966, 4994, 5024 · VS+PS 9494…12761 | `cWaveTime 13.3459997`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 12036…12666 (315 each) | 285 distinct sets |
| `cbFFTPerCall` | CS | 4899, 4905, 4911, 4917, 4923, 4930 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5024 (1) | `cSettings0 1255.5 1171.25 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 5024 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9453, 9465 (2) | `cMipMapLevel 0.0`, `1.0` |
| `cbWaterEffects` | PS | 12761 (1) | `cTexelSize 0 0 0 0`, `cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160` |
| `cbWaterEffects` | VS | 12773, 12775, 12777 (3) | same |
| not bound | `cbInlandWater` | | |

#### K.2.4 `m01_frame21198`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9183…12741 (424 PS, 271 VS) | deep `0.0016869 0.0179364 0.056374`, shallow `0.0 0.5731596 0.638779`, coord `0.0004883`, caustics `0.9958344 0 0.4958344 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 4954, 5001, 5029, 5057, 5087 · VS+PS 9183…12741 | `cWaveTime 15.2719431`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 12060…12602 (271 each) | 246 distinct sets |
| `cbFFTPerCall` | CS | 4962, 4968, 4974, 4980, 4986, 4993 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5087 (1) | `cSettings0 1247.5 1116.625 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 5087 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9142, 9154 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 12741 / 12753, 12755, 12757 | as above |
| `cbInlandWater` | VS+PS | 4898…12645 (9 VS, 3 PS) | 2 distinct sets — body **C**, rects `1198,819 192×64` and `1547,1021 33×32` |

#### K.2.5 `m01_frame41884`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 9168…12143 (316 PS, 230 VS) | deep/shallow/coord identical to §E2.4; caustics `0.8478394 0 0.3478394 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 5646, 5693, 5721, 5749, 5779 · VS+PS 9168…12143 | `cWaveTime 32.4014549`, `cChoppyScale 1.6` |
| `cbOceanFFTPerCall` | VS+PS | 11295…11755 (230 each) | 198 distinct sets |
| `cbFFTPerCall` | CS | 5654, 5660, 5666, 5672, 5678, 5685 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 5779 (1) | `cSettings0 638.625 1427.5 256 256`, **`cSettings1 544 560 0.0004883 0.0004883`** |
| `cbWater` | CS | 5779 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 9127, 9139 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 12143 / 12155, 12157, 12159 | as above |
| `cbInlandWater` | VS+PS | 5593…11791 (6 VS, 2 PS) | 2 distinct sets — body **C**, rects `794,1592 69×73` and `636,1515 85×27` |
| extra | PS | 11254 (1) | `cbOceanFFT` alone, target `R16_FLOAT` |

#### K.2.6 `anno1800_frame125265`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 17436…20425 (405 PS, 163 VS) | deep `0.0036972 0.0384727 0.1303519`, shallow `0.0247132 0.7459998 0.8524374`, coord `0.0004223`, caustics `0.1437683 0 0.6437683 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 9522, 9569, 9597, 9625, 9655 · VS+PS 17436…20425 | `cWaveTime 187.7574463`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 19812…20138 (163 each) | 144 distinct sets |
| `cbFFTPerCall` | CS | 9530, 9536, 9542, 9548, 9554, 9561 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 9655 (1) | `cSettings0 1803.875 2099.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 9655 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 17395, 17407 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 20425, 20438, 20440, 20442 / 20438…20442 | as above |
| `cbInlandWater` | VS+PS | 9403…20313 (93 VS, 31 PS) | 3 distinct sets — body **A** only |

#### K.2.7 `anno1800_frame155420`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 12101…16794 (409 PS, 179 VS) | deep/shallow/coord identical to §E2.6; caustics `0.471756 0 0.971756 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 5920, 5967, 5995, 6023, 6053 · VS+PS 12101…16794 | `cWaveTime 218.5971222`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 15990…16348 (179 each) | 158 distinct sets |
| `cbFFTPerCall` | CS | 5928, 5934, 5940, 5946, 5952, 5959 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 6053 (1) | `cSettings0 1696.5 1787.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 6053 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 12060, 12072 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 16794, 16807, 16809, 16811 / 16807…16811 | as above |
| `cbInlandWater` | VS+PS | 5841…16442 (36 VS, 12 PS) | **5 distinct sets — bodies A *and* B in one frame** |
| extra | PS | 15949 (1) | `cbOceanFFT` alone, target `R16_FLOAT` |

#### K.2.8 `anno1800_frame136537`

| block | stage | events (count) | values |
|---|---|---|---|
| `cbWater` | VS+PS | 15417…20053 (421 PS, 151 VS) | deep/shallow/coord identical to §E2.6; caustics `0.623764 0 0.123764 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 8060, 8107, 8135, 8163, 8193 · VS+PS 15417…20053 | `cWaveTime 198.9650421`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 19152…19454 (151 each) | 135 distinct sets |
| `cbFFTPerCall` | CS | 8068, 8074, 8080, 8086, 8092, 8099 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 8193 (1) | `cSettings0 1785.375 1889.875 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 8193 (1) | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 15376, 15388 (2) | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 20053…20070 (4) / 20066…20070 (3) | as above |
| `cbInlandWater` | VS+PS | 7963…19585 (60 VS, 20 PS) | **4 distinct sets — body A, one of them with `cInlandWaterHeightOffset -12.2299995`** |

#### K.2.9 `anno1800_frame100367` (reference)

| block | stage | events | values |
|---|---|---|---|
| `cbWater` | VS+PS | 16710…19368 | deep/shallow/coord as §E2.6; caustics `0.6837616 0 0.1837616 0.4` |
| `cbOceanFFT` | CS / VS+PS | CS 9668, 9715, 9743, 9771, 9801 · VS+PS 16710…19368 | `cWaveTime 159.0617981`, `cChoppyScale 1.4` |
| `cbOceanFFTPerCall` | VS+PS | 18847…19141 | 146 distinct sets |
| `cbFFTPerCall` | CS | 9676, 9682, 9688, 9694, 9700, 9707 (6) | 6 distinct octaves |
| `cbWaterPhysicalWaves` | CS | 9801 | `cSettings0 1805.625 2073.75 256 256`, `cSettings1 0 0 0.0004883 0.0004883` |
| `cbWater` | CS | 9801 | same values as the VS/PS copy at that event |
| `cbWaterReflection` | PS | 16669, 16681 | `0.0`, `1.0` |
| `cbWaterEffects` | PS / VS | 19368…19385 / 19381…19385 | as above |
| `cbInlandWater` | VS+PS | 19189…19348 | 3 distinct sets — body A only |

---

### K.E3. Merged range across the nine frames

#### K.3.0 Every requested field, one line each

| field | block | observed | range / cardinality |
|---|---|---|---|
| `cWaterColorDeep` | `cbWater` | 3 sets | R 0.00055…0.0036972 · G 0.0179364…0.0384727 · B 0.0292078…0.1303519 |
| `cWaterColorShallow` | `cbWater` | 3 sets | R 0.0…0.3606198 · G 0.5731596…0.8170555 · B 0.638779…0.8524374 |
| `cWaterInfoCoord` | `cbWater` | 2 values | {0.0004883, 0.0004223} = 1/2048, 1/2368 |
| `cWaterCausticsOffset` | `cbWater` | 9 values (x), y/w fixed | x 0.1199188…0.9958344 · y = 0 (9/9) · z = frac(x+0.5) (9/9) · w = 0.4 (9/9) |
| `cCausticsIntensity` | `cbPerFrame` | {0.5, 1.0} | 0.5 … 1.0 |
| `cAbsorption` | `cbPerFrame` | {3.5, 4.0, 6.5} | 3.5 … 6.5 |
| `cWaterViewDepth` | `cbPerFrame` | {12, 17.1, 27.9} | 12 … 27.9 |
| `cWaterLightDepth` | `cbPerFrame` | {10, 13.1, 13.7} | 10 … 13.7 |
| `cWaterQuality` | `cbPerFrame` | {1.0} | constant |
| `cPhysicalWaves` | `cbPerFrame` | 8 sets + one `(0,0,+Inf,+Inf)` | xy 638.625…1805.63 / 1091.875…2099.88 · zw 1/256, or ±Inf when no sim |
| `cSettings0` | `cbWaterPhysicalWaves` | 8 sets | xy = `cPhysicalWaves.xy` exactly · zw = 256, 256 |
| `cSettings1` | `cbWaterPhysicalWaves` | 8 sets | xy (0,0) except (544,560) · zw = 1/2048 |
| `cWaveTime` | `cbOceanFFT` | 9 values | 5.3198805 … 218.5971222 |
| `cTimer.x` | `cbPerFrame` | 9 values | 29.6929798 … 2162.638916 |
| `cWaveTime − 0.1 × cTimer.x` | (derived) | 9 values | **2.2672 … 3.1034** |
| `cWindDirection` | `cbPerFrame` | 5 distinct 2-vectors | no ordering — listed in §E3.4; identical in `18345`/`21198`/`41884`, different in `155420` vs `100367` |

#### K.3.1 `cbWater` — the water colour block

| field | per-capture values | range |
|---|---|---|
| `cWaterColorDeep` | A `0.00055 0.0189724 0.0292078` (12456)<br>C `0.0016869 0.0179364 0.056374` (18345, 21198, 41884)<br>B `0.0036972 0.0384727 0.1303519` (100367, 125265, 136537, 155420, day14099) | R 0.00055…0.0036972 · G 0.0179364…0.0384727 · B 0.0292078…0.1303519 |
| `cWaterColorShallow` | A `0.3606198 0.8170555 0.7954677`<br>C `0.0 0.5731596 0.638779`<br>B `0.0247132 0.7459998 0.8524374` | R 0.0…0.3606198 · G 0.5731596…0.8170555 · B 0.638779…0.8524374 |
| `cWaterInfoCoord` | `0.0004883 0.0004883` (2048 frames: 12456, 18345, 21198, 41884)<br>`0.0004223 0.0004223` (2368 frames: 100367, 125265, 136537, 155420, day14099) | exactly `1 / cbPerFrame.cTerrainSize.zw` in **9/9** frames |
| `cWaterCausticsOffset` | x 0.1199188, 0.1437683, 0.1877594, 0.2238312, 0.471756, 0.623764, 0.6837616, 0.8478394, 0.9958344 | x 0.1199188…0.9958344 · **y = 0 in 9/9** · **w = 0.4 in 9/9** · z = `frac(x + 0.5)` in 9/9 (`0.9958344 → 0.4958344`, `0.8478394 → 0.3478394`, …) |
| `cWaterPad0`, `cWaterPad1` | `0` everywhere | constant |

Three distinct deep/shallow pairs, only three. All bindings in a frame agree (9/9): one value per frame.

#### K.3.2 `cbOceanFFT` — wave parameters (identical in 9/9 except the bottom two)

| field | value |
|---|---|
| `cPerlinAmplitude` | `35 39 46` |
| `cPerlinOctave` | `0.45 0.23 1.09` |
| `cPerlinGradient` | `2.0 2.2 2.5999999` |
| `cPerlinSize` | `2.5999999` |
| `cUVScale` | `0.0625` |
| `cUVOffset` | `0.0009766` |
| `cTexelLengthX2` | `16` |
| `cGridLen` | `0.125` |
| `cDisplacementScale` | `0.0039062` |
| `cWaterInfoDebugMode` | `-1.0` |
| `cChoppyScale` | **1.4** in six frames (100367, 12456, 125265, 136537, 155420, day14099) / **1.6** in three (18345, 21198, 41884) |
| `cWaveTime` | 5.3198805 (12456), 8.4031916 (day14099), 13.3459997 (18345), 15.2719431 (21198), 32.4014549 (41884), 187.7574463 (125265), 198.9650421 (136537), 218.5971222 (155420), 159.0617981 (100367) |

#### K.3.3 `cWaveTime` vs `cbPerFrame.cTimer.x`

`cWaveTime` is the same number in the compute `cbOceanFFT` and the per-draw VS/PS copies within a frame (9/9).

| capture | `cWaveTime` | `cTimer.x` | `0.1 × cTimer.x` | `cWaveTime − 0.1 × cTimer.x` |
|---|---:|---:|---:|---:|
| `anno1800_frame12456` | 5.3198805 | 29.6929798 | 2.9692980 | **2.3506** |
| `day_frame14099` | 8.4031916 | 52.9977417 | 5.2997742 | **3.1034** |
| `m01_frame18345` | 13.3459997 | 105.5989075 | 10.5598908 | **2.7861** |
| `m01_frame21198` | 15.2719431 | 124.8997726 | 12.4899773 | **2.7820** |
| `m01_frame41884` | 32.4014549 | 296.1835938 | 29.6183594 | **2.7831** |
| `anno1800_frame125265` | 187.7574463 | 1854.2331543 | 185.4233154 | **2.3341** |
| `anno1800_frame136537` | 198.9650421 | 1966.4007568 | 196.6400757 | **2.3250** |
| `anno1800_frame155420` | 218.5971222 | 2162.6389160 | 216.2638916 | **2.3332** |
| `anno1800_frame100367` | 159.0617981 | 1567.9459229 | 156.7945923 | **2.2672** |

- `cWaveTime / cTimer.x` spans **0.1011 … 0.1792**.
- The offset is 2.27–3.10 s, **not** the constant ≈2.3 s previously recorded (§X5): the wave clock and `cTimer` are independent accumulators, not one scaled from the other.
- The viewer's `cWaveTime = 0.1 × SceneSeconds` matches the engine's *rate* (`0x141daa5b0`: `+= frameMs/1000 · 0.1`) with a different origin; the difference cannot be cancelled by one constant.

#### K.3.4 `cbPerFrame` water fields

| field | values across the nine frames | range |
|---|---|---|
| `cAbsorption` | `3.5` (18345, 21198, 41884) · `4.0` (100367, 125265, 136537, 155420, day14099) · `6.5` (12456) | 3.5 … 6.5 |
| `cCausticsIntensity` | `0.5` (six frames) · `1.0` (18345, 21198, 41884) | 0.5 … 1.0 |
| `cWaterViewDepth` | `12` (Moderate_01) · `17.1000004` (12456) · `27.8999996` (caribic) | 12 … 27.9 |
| `cWaterLightDepth` | `10` · `13.1000004` · `13.6999998` | 10 … 13.7 |
| `cWaterQuality` | `1` in 9/9 | 1 |
| `cPhysicalWaves` | `cSettings0.xy` when the sim ran; `0, 0, +Inf, +Inf` in 12456 | see §E3.5 |
| `cWindDirection` | `0.6367896 0.7710376` (12456)<br>`0.2049771 0.9787668` (day14099)<br>`0.5855566 0.8106315` (18345, 21198, 41884)<br>`-0.9389989 0.3439203` (100367, 125265, 136537)<br>`-0.3835107 -0.9235364` (155420) | unit-ish 2-vectors; **changes within a region** (three different values among the four caribic frames) |
| `cWindStrength` | 0.9292827 … 1.2841766 | — |
| `cScreenReflectEnabled` / `…ResFactor` | `1` / `0.5` in 9/9 | constant |

- Region names (`Moderate_01`, `caribic`, …) are **not** in the capture; they come from the deep/shallow colour match (`WATER-POPULATION-2026-11-11.md` §6.1; §D1). The capture supplies colour, `ViewDepth`, `Absorption`, `CausticsIntensity`; which ambient document they belong to is inference.
- Wind is per-frame live weather, not a region constant: `100367`, `125265`, `136537` agree exactly (`-0.9389989 0.3439203`); `155420` — same deep colour, both inland rectangles — shows `-0.3835107 -0.9235364`.

#### K.3.5 `cbWaterPhysicalWaves` (`cSettings0`/`cSettings1`) and the `csPhysicalWaves` dispatch

| capture | dispatch event | dimension | `cSettings0` | `cSettings1` |
|---|---|---:|---|---|
| `anno1800_frame12456` | — (no dispatch) | — | — | — |
| `day_frame14099` | 3384 | 256×256×1 | `1070.375 1091.875 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame18345` | 5024 | 256×256×1 | `1255.5 1171.25 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame21198` | 5087 | 256×256×1 | `1247.5 1116.625 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame41884` | 5779 | 256×256×1 | `638.625 1427.5 256 256` | **`544 560 0.0004883 0.0004883`** |
| `anno1800_frame125265` | 9655 | 256×256×1 | `1803.875 2099.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame155420` | 6053 | 256×256×1 | `1696.5 1787.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame136537` | 8193 | 256×256×1 | `1785.375 1889.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame100367` | 9801 | 256×256×1 | `1805.625 2073.75 256 256` | `0 0 0.0004883 0.0004883` |

Invariants (9/9 where the dispatch runs):

- dispatch always **256×256×1**, target `R8G8B8A8_SRGB`;
- `cSettings0.zw` = `256 256`; `cSettings0.xy` = `cbPerFrame.cPhysicalWaves.xy` **exactly**;
- `cSettings1.zw` = `0.0004883` = 1/2048; `cbPerFrame.cPhysicalWaves.zw` = `0.0039062` = 1/256;
- `cSettings1.xy` = `0 0` in 7/8 runs, (544, 560) in `m01_frame41884` — the per-step texel offset, non-zero only where the frame's state map had moved.
- The no-dispatch frame (`anno1800_frame12456`) carries `cPhysicalWaves = (0, 0, +Inf, +Inf)` — `1/0`, "no state map". No dispatch and that infinity are the same fact, observed twice in one frame.

---

### K.E4. `cbInlandWater` — every distinct set, and what it varies with

Bound in 7 of 9 frames (not `anno1800_frame12456`, not `m01_frame18345`). Colour+turbidity: **three** combinations; cluster-flow rectangle: **six**; flags **0, 1, 2, 3**; height offset 0 except three draws in one capture.

| set | `cInlandWaterColor` | as bytes | `cInlandWaterTurbidity` | `cInlandWaterHeightOffset` | `cClusterFlowOriginWS` | `cClusterFlowTextureSize` (w, h, 1/w, 1/h) | flags seen | captures |
|---|---|---|---|---|---:|---|---|---|
| **A** | `0.0705882 0.6039216 0.6980392` | 18, 154, 178 | 0.5 | 0.0 | 1715, 1865 | `251 477 0.0039841 0.0020964` | 0, 1, 2, 3 | 100367, 125265, 136537, 155420 |
| **A′** | same as A | 18, 154, 178 | 0.5 | **−12.2299995** | 1715, 1865 | `251 477 …` | 0 | 136537 (3 draws: 19561, 19563, 19565) |
| **B** | `0.9215686 0.5568628 0.1098039` | 235, 142, 28 | **1.5** | 0.0 | 1287, 1709 | `164 148 0.0060976 0.0067568` | 0, 2, 3 | day14099, 155420 |
| **C-1** | `0.0117647 0.1098039 0.1960784` | 3, 28, 50 | **1.0** | 0.0 | 1198, 819 | `192 64 0.0052083 0.015625` | 3 | 21198 |
| **C-2** | same as C | 3, 28, 50 | 1.0 | 0.0 | 1547, 1021 | `33 32 0.030303 0.03125` | 3 | 21198 |
| **C-3** | same as C | 3, 28, 50 | 1.0 | 0.0 | 794, 1592 | `69 73 0.0144928 0.0136986` | 2 | 41884 |
| **C-4** | same as C | 3, 28, 50 | 1.0 | 0.0 | 636, 1515 | `85 27 0.0117647 0.037037` | 2 | 41884 |

Read from the rows (not inferred):

- **`cClusterFlowTextureSize.zw` = `1/w, 1/h` in 6/6 sets** — one texel per world unit, so `uv = (worldXZ − origin) / size`. `cClusterFlowRecSizeWS` repeats `.zw`.
- **Colour is per water body, not per island.** `anno1800_frame155420` binds **A and B in one frame** (5 distinct sets): one island has at least two inland bodies with different colours and turbidities.
- **Flags are per-draw state, not a body property**: A has flags 0, 1, 3 in 100367 and 125265; 0, 2, 3 in 136537 and 155420.
- **Rectangle is stable per body**: A `1715,1865 251×477` in all four frames; B `1287,1709 164×148` in both. C's four rectangles come from two frames that share **no** rectangle — different islands or view-dependent rectangle: UNKNOWN; the captures do not settle it.
- **`cInlandWaterHeightOffset` is not always 0**: three draws of A in `anno1800_frame136537` carry −12.23; twelve other draws of A carry 0.0.

#### K.4.1 The three colours are shipped authored values (two-method check)

Capture bytes match the shipped per-island table's signed ints exactly:

| capture bytes | signed int | islands carrying it as a river colour (in `docs/anno1800/water/data/water-islands-1800.csv`) |
|---|---|---|
| 18, 154, 178 | −15557966 | 14 islands alone, 11 more alongside another colour |
| 235, 142, 28 | −1339876 | 6 islands alone, 4 more alongside another |
| 3, 28, 50 | −16573390 | 51 islands alone, 19 more alongside another |

- `cbInlandWater` colour = island document's `<WaterColor>` carried **unmodified** (byte/255, no gamma); `cbWater`'s ocean colours are linearised.
- 235,142,28 shows more than the two values quoted in `WATER-POPULATION-2026-11-11.md` §6.2 reach a shader.

---

### K.E5. `cbWaterReflection` and `cbWaterEffects`

#### K.5.1 `cbWaterReflection` — bound twice per frame, mip 0 then mip 1

| capture | events | `cMipMapLevel` | target |
|---|---|---|---|
| `day_frame14099` | 5624, 5636 | 0.0, 1.0 | `R16G16B16A16_FLOAT` 3840×2160, no depth |
| `m01_frame18345` | 9453, 9465 | 0.0, 1.0 | same |
| `m01_frame21198` | 9142, 9154 | 0.0, 1.0 | same |
| `m01_frame41884` | 9127, 9139 | 0.0, 1.0 | same |
| `anno1800_frame125265` | 17395, 17407 | 0.0, 1.0 | same |
| `anno1800_frame155420` | 12060, 12072 | 0.0, 1.0 | same |
| `anno1800_frame136537` | 15376, 15388 | 0.0, 1.0 | same |
| `anno1800_frame100367` | 16669, 16681 | 0.0, 1.0 | same |
| `anno1800_frame12456` | — | not bound | — |

- **One** field, `cMipMapLevel`. Two bindings per frame, 12 events apart, each a 6-index draw (fullscreen quad) whose only constant block is `cbWaterReflection`.
- Values 0.0 and 1.0 — never 2.0 — in all eight frames that run the pass.
- Corrects §W.3.2 ("a single binding; … mip 0").

#### K.5.2 `cbWaterEffects` — present in all nine frames, identical values

| field | value (9/9 frames) |
|---|---|
| `cTexelSize` | `0 0 0 0` |
| `cParticleMapSettings` | `96 96 9216 0.0104167` (= 96, 96, 96², 1/96) |
| `cDepthBufferSize` | `3840 2160` |

- Bound in PS on the effect draws (and the 4-vertex particle-simulation draw), and in VS on the three effect draws.
- The 4-vertex draw writes **three 96×96 `R32G32B32A32_FLOAT`** targets = `cParticleMapSettings.xy/z`.
- `cTexelSize` is `0 0 0 0` in every frame despite the 3840×2160 depth buffer in the same block: recorded, not explained.

---

### K.E6. One ocean draw and one reflection event per capture: stages, shader ids, formats

Shader ids are **capture-local resource ids** (stable within a build, not addresses). Groups: `1976/1977` (`100367`, `125265`, `136537`, `155420` — one build), `2392/2393` (`18345`, `21198`, `41884` — another), `1972/1973` (`day_frame14099`, a third); `anno1800_frame12456` has no ocean draw.

#### K.6.1 Ocean surface draw

| capture | event | call | indices | VS shader | PS shader | target | depth |
|---|---|---:|---|---:|---:|---|---|
| `anno1800_frame12456` | **none** (2492 is a terrain draw: VS 1714, PS 1842) | DrawIndexedInstanced | 7146 | 1714 | 1842 | `R16G16B16A16_FLOAT` 3840×2160 msaa 2 | `D32S8_TYPELESS` 3840×2160 msaa 2 |
| `day_frame14099` | 7248 | DrawIndexedInstanced | 32766 | 1972 | 1973 | `R16G16B16A16_FLOAT` 3840×2160 msaa 2 | `D32S8_TYPELESS` msaa 2 |
| `m01_frame18345` | 12036 | DrawIndexedInstanced | 33024 | 2392 | 2393 | `R16G16B16A16_FLOAT` 3840×2160 **msaa 1** | `D32S8_TYPELESS` msaa 1 |
| `m01_frame21198` | 12060 | DrawIndexedInstanced | 8320 | 2392 | 2393 | same, msaa 1 | same |
| `m01_frame41884` | 11295 | DrawIndexedInstanced | 33024 | 2392 | 2393 | same, msaa 1 | same |
| `anno1800_frame125265` | 19812 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame155420` | 15990 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame136537` | 19152 | DrawIndexedInstanced | 8320 | 1976 | 1977 | same, msaa 2 | msaa 2 |
| `anno1800_frame100367` | 18847 | DrawIndexedInstanced | 8190 | 1976 | 1977 | same, msaa 2 | msaa 2 |

- Constant blocks on the surface draw (identical in 8/9): **VS** `cbOceanFFTPerCall`, `cbCamera`, `cbPerFrame`, `cbScattering`, `cbOceanFFT`, `cbWater`; **PS** the same plus `cbPerContext` and `cbShadow`.
- The ocean pass has **two shapes** per frame: the VS+PS one above (displaced surface), and a PS-only one binding `cbOceanFFT`+`cbWater` in PS only, into the same `R16G16B16A16_FLOAT` target. PS-only counts: 210 in 125265, 217 in 155420, 249 in 136537, 193 in 18345, 149 in 21198, 83 in 41884, 43 in day14099. Only the VS+PS shape is tabulated.

#### K.6.2 Reflection (blur) draw

| capture | events | call | indices | VS shader | PS shader | target | depth |
|---|---|---|---:|---|---:|---:|---|---|
| `day_frame14099` | 5624 / 5636 | DrawInstanced | 6 | 836 | 1563 | `R16G16B16A16_FLOAT` 3840×2160 msaa 1 | **none** |
| `m01_frame18345` | 9453 / 9465 | DrawInstanced | 6 | 1862 | 1863 | same | none |
| `m01_frame21198` | 9142 / 9154 | DrawInstanced | 6 | 1862 | 1863 | same | none |
| `m01_frame41884` | 9127 / 9139 | DrawInstanced | 6 | 838 | 1863 | same | none |
| `anno1800_frame125265` | 17395 / 17407 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame155420` | 12060 / 12072 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame136537` | 15376 / 15388 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame100367` | 16669 / 16681 | DrawInstanced | 6 | 1552 | 1553 | same | none |
| `anno1800_frame12456` | — | | | | | | |

- Two 6-index draws: VS binds **no** constant block; PS binds only `cbWaterReflection`. Destination: full-resolution 3840×2160 `R16G16B16A16_FLOAT`, no depth.
- Shader identity is **inferred from the block set**, not a name: `water_reflection.fx` takes exactly one constant, `cMipMapLevel`. The capture cannot name the shader (§E8).

---

### K.E7. Answers to the questions asked

| question | answer | where |
|---|---|---|
| Every water block per capture, with events and values | eight blocks; six frames bind all eight; `m01_frame18345` seven; `anno1800_frame12456` three | §E1, §E2 |
| Range of the requested fields | `cbWater` §E3.1; `cbOceanFFT`/`cWaveTime` §E3.2–3.3; `cbPerFrame` (`cAbsorption`, `cCausticsIntensity`, `cWaterViewDepth`, `cWaterLightDepth`, `cWaterQuality`, `cPhysicalWaves`, `cWindDirection`) §E3.4; `cSettings0/1` §E3.5 | §E3 |
| Does `cbInlandWater` differ per island? | per **water body** and per **draw**, not per island; seven distinct sets; every colour is a shipped `<WaterColor>` | §E4, §E4.1 |
| What `cbWaterReflection` binds | `cMipMapLevel` 0.0 and 1.0, twice per frame, 6-index draw, full-res `R16G16B16A16_FLOAT`, no depth | §E5.1 |
| Does `cbWaterEffects` appear | yes, 9/9, identical values; 96×96 matches the three particle-sim targets | §E5.2 |
| Which captures run `csPhysicalWaves` (256×256×1 with `cbWaterPhysicalWaves`) besides 100367 | **all except `anno1800_frame12456`**: `day_frame14099` (3384), `m01_frame18345` (5024), `m01_frame21198` (5087), `m01_frame41884` (5779), `anno1800_frame125265` (9655), `anno1800_frame155420` (6053), `anno1800_frame136537` (8193). Seven of eight frames, at least four sessions, three deep/shallow pairs — the surf simulation is not New-World-only | §E3.5 |

---

### K.E8. What these captures do NOT show

None of this is absence in the engine.

1. **No texture bindings.** `rd_event.py` reports `srvs=[]`, `uavs=[]` on the water events checked (e.g. `18847` in `100367`, `2492` in `12456`): for these DXIL shaders `GetShaderReflection().readOnlyResources` is empty (`tools/rdc/README.md`), so SRV/UAV names and registers cannot be read. Which textures `water_ocean.fx` samples is not evidenced by any frame.
2. **No resource names.** `*.water.textures.json` is `"textures": []` in all nine; every `targets[].name` is `""`. Format/size/mips/msaa known; identity (e.g. `RT_REFLECTION_MAP_TEMP`) not — §E6's "target" is a format and size.
3. **No shader identity.** §E6 ids are capture-local; "this is `water_ocean.fx`"/"`water_reflection.fx`" is inferred from the block set and marked so.
4. **Bound ≠ used.** No shader decoded, no frame diffed. A block constant *reached the stage*; `docs/audit/DELIVERY-WATER-2026-11-10.md` still needs the shader line.
5. **No per-frame animation rate.** `cWaterCausticsOffset` and `cWaveTime` are nine samples at unknown wall-clock times; only the per-frame relation in §E3.3.
6. **No `cWaveTime`/`cTimer` origin.** Independent accumulators (offsets 2.27–3.10 s); start points unknown, so long-session drift is unknown.
7. **Five of eight shipped ambient water profiles unobserved.** Observed: `Moderate_01` (12), `Colony_02` (17.1), `south_america_caribic_01` (27.9). Not observed: `DLC03_01`/`DLC03_02` (6.2), `Moderate_01_warm`, `Colony_02_scenario02` (same deep, different shallow), `Colony_02_new_sb_horizon_bright` (22.7). Uncaptured, not nonexistent.
8. **Only two session water-grid sizes.** `cWaterInfoCoord` is 1/2048 or 1/2368, = `1/cbPerFrame.cTerrainSize.zw` in 9/9. Cannot distinguish per-island footprint from session grid: in the game it is the session's, and no frame has an island whose footprint differs from the session size.
9. **No night, dusk or weather `cbWater`.** All day frames (`cDayNight`-derived colours not sampled); `cWetness`/`cRainDensity` are `cbPerFrame` fields outside this extraction. Water blocks were not observed to change with weather — not shown not to.
10. **`cbInlandWater` absent ≠ no rivers.** `12456`, `18345` bind none; no body in view does not mean none on the island. Body C's rectangles differ between two frames: two islands or view-dependent (§E4).
11. **One sample of non-zero `cSettings1.xy`.** (544, 560) in `m01_frame41884`; the rule producing it (per-frame camera delta in texels) is not evidenced by one frame.
12. **`cTexelSize = 0` unexplained.** 0 in 9/9 beside a live 3840×2160 depth buffer in the same block: unused, cleared, or written on a path not taken — unknown.
13. **A compute stage on a draw event is not a dispatch.** An earlier extraction (`%TEMP%\opencode\rdc100367\…event-18847.json`) showed `cbOceanFFT`/`cbWaterPhysicalWaves` under `cs` on the ocean *draw*; the 2026-11-13 run reported only `vs`/`ps`. `GetShaderReflection(Compute)` reflects the last-bound compute PSO — tool state, not frame structure. Do not read `cbWaterPhysicalWaves` off a draw event.
14. **No pixels.** No frame diff; everything is a binding, not a rendered result.
15. **"Per capture" ≠ "per session".** Identical `cbWater`, `cWaterInfoCoord` and both inland rectangles: `100367`, `125265`, `136537`, `155420` draw the same two river bodies. `18345`, `21198`, `41884` share one `cbWater` **and** one `cWindDirection` (`0.5855566 0.8106315`) — one session's weather. `155420`'s wind differs from the other three caribic frames, so same-island-different-time and same-region-different-island are both open. Nine frames cover at most four sessions and three deep/shallow pairs; a value missing here may still exist.

---

### K.E9. Corrections this evidence makes to existing documents

| document | recorded | measured here |
|---|---|---|
| §W.3 | `anno1800_frame12456`: "ocean surface: 3 draws (7,146 / 2,676 / 483 indices)" | those three draws are the **terrain** pass (VS `cbTerrainNode`+`cbTerrainRenderParams`); the frame has **no** ocean-surface draw |
| §W.3.2 | `cbWaterReflection` "`cMipMapLevel 0.0` (a single binding)" | **two** bindings per frame, **0.0 then 1.0**, in all eight frames that run the pass |
| §X5 | "the wave clock carries a constant offset of ~2.3 s at this frame" | the offset is 2.27–3.10 s over nine frames; not a constant, so not a phase error that can be cancelled once |
| `WATER-REFLECTION-PLAN.md` (resolution row) | reflection at `0.5 ×` client size | the 6-index blur draws write a **full-resolution** 3840×2160 RGBA16F with no depth; the ×0.5 belongs to the mirrored-scene pass, not among the events examined |
| `WATER-POPULATION-2026-11-11.md` §6.2 | two island river colours named (3,28,50 and 18,154,178) | a third, 235,142,28, reaches a shader (`day_frame14099`, `155420`) |

### K.X. Cross-reference capture ↔ exe ↔ data ↔ viewer (former CAPTURE-CROSSREF-1800.md)

- Date: 2026-11-12. RenderDoc half of the cross-reference: values that **reached a shader register**, not values inferred from code.
- Used with `docs/audit/EXE-DATA-CROSSREF-2026-11-12.md` (exe producers) and shipped data; a viewer value is *confirmed* only when all three agree.
- Extracted **without running the game**: RenderDoc (`C:\Program Files\RenderDoc`, v1.47) replays stored `.rdc` files; tools in `tools/rdc/`.

### K.X0. How to reproduce

```
$env:RD_CAPTURE = "C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\anno1800_frame100367.rdc"
$env:RD_OUT     = "$env:TEMP\opencode\rdc100367"
# every water event with its constant-block values (resumable, minutes for a 2.4 GB capture)
& "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_water.py
# one event in full: constant blocks + values, SRVs/UAVs, formats, sizes
$env:RD_EVENT = "9801,18847"
& "C:\Program Files\RenderDoc\qrenderdoc.exe" --python tools\rdc\rd_event.py
# frame diff of two PNGs, numeric
python tools\rdc\png_diff.py on.png off.png 12 8
```

- `tools/rdc/` = copy of `anno-editor-trunk\tools\capture` (`README-trunk.md` there) plus `rd_event.py` (one event, full bindings) and `png_diff.py`. Scripts end in `os._exit(0)`; qrenderdoc never opens its window.
- Capture list: the register only. The 2026-11-12 `.rdc` files were deleted in a storage cleanup; their values stay valid. The 2026-11-24 Old World set replaces them as live captures.
- Captures used here (2026-11-12, deleted): `anno1800_frame100367` (New World, rivers + waterfalls, 3840×2160, MSAA 2), `anno1800_frame12456`, `anno1800_frame125265`, `anno1800_frame136537`, `anno1800_frame155420`, `day_frame14099`, nine `m01_*` frames. `work/captures/CATALOG.json` records what each shows.

### K.X1. The surf step (`csPhysicalWaves`) — event 9801

`ID3D12GraphicsCommandList::Dispatch()`, dimension **(256, 256, 1)** — the same as both captures.

| block | field | captured value | viewer |
|---|---|---|---|
| `cbWaterPhysicalWaves` | `cSettings0` | **(1805.625, 2073.75, 256, 256)** | `PhysicalWavesPass`: origin, 256 × 256 m |
| `cbWaterPhysicalWaves` | `cSettings1` | **(0, 0, 0.0004883, 0.0004883)** = 1/2048 | 1/2048, plus the per-step texel offset |
| `cbPerFrame` | `cPhysicalWaves` | **(1805.625, 2073.75, 0.0039062, 0.0039062)** = 1/256 | `WaterPass` writes the origin and 1/256 |
| `cbPerFrame` | `cTerrainSize` | (2368, 2368, 0.0004223, 0.0004223) | per-island `CoarseHeightMap` reciprocal (see §X4) |
| `cbWater` | `cWaterInfoCoord` | (0.0004223, 0.0004223) = 1/2368 | island footprint reciprocal (see §X4) |
| `cbOceanFFT` | `cWaveTime` | 159.0618 | `0.1 × scene seconds` (see §X5) |
| `cbOceanFFT` | `cUVScale` | 0.0625 | 0.0625 |
| `cbOceanFFT` | `cUVOffset` | 0.0009766 | 0.0009766 |
| `cbOceanFFT` | `cDisplacementScale` | 0.0039062 | 0.0039062 |
| `cbOceanFFT` | `cTexelLengthX2` | 16 | 16 |
| `cbOceanFFT` | `cChoppyScale` | 1.4 | 1.4 (from `<WaveChoppiness>`) |
| `cbOceanFFT` | `cGridLen` | 0.125 | 0.125 |
| `cbOceanFFT` | `cWaterInfoDebugMode` | **-1.0** | not written; the viewer's shaders do not read it |
| `cbCamera` | `cCamPosition` | (1920.9884, 42.602, 2076.7231) | — |
| `cbCamera` | `cCamDirection` | (0.095324, -0.2084669, 0.9733729) | — |
| `cbCamera` | `cProjDesc` | (0.5, 750, 0.54, 1.7777778) | near 0.5, far 750, fovY 0.54 |

- `cSettings0.xy + 128` = (1933.625, 2201.75); eye + `cCamDirection.xz × 128` (horizontal normalised) = (1933.5, 2204.1): the fit "centre 128 m ahead of the eye" is confirmed on this frame to 2.4 m — what `PhysicalWavesPass` uses and prints.
- Captured `cSettings1.xy` is (0, 0) because the camera was still; it is the per-step texel offset that keeps a moving state map world-anchored (`water_physical_waves.fx:52`).

### K.X2. The ocean surface draw — event 18847

`DrawIndexedInstanced(indexCount 8190, instances 1)`, target `R16G16B16A16_FLOAT 3840×2160`. First water chunk of the frame; the following 230-odd water draws (8320 indices each) repeat it.

Blocks bound by the ocean VS/PS: `cbOceanFFTPerCall`, `cbPerContext`, `cbCamera`, `cbPerFrame`, `cbScattering`, `cbShadow` (pixel only), `cbOceanFFT`, `cbWater`.

`cbPerFrame` water values on this frame (read by `water_ocean.fx`):

| field | captured | note |
|---|---|---|
| `cAbsorption` | 4.0 | the region's `<Absorption>` |
| `cWaterLightDepth` | 13.7 | `<LightDepth>` |
| `cWaterViewDepth` | 27.9 | `<ViewDepth>` |
| `cCausticsIntensity` | **0.5** | needed by the caustics term (`:513`), not yet used |
| `cWaterQuality` | 1.0 | clean |
| `cLgtDirection` | (-0.508269, -0.7309474, 0.4553882) | the capped light direction |
| `cLgtDirectionUncapped` | (-0.5078893, -0.7309593, 0.4557927) | |
| `cLgtCamBoundActive` | 0.0 | the sun is the real sun, not the camera-fake |
| `cDayNight` | (1, 0, 1, 0) | day |
| `cTimer` | (1567.9459, 0.16, 5167.0942, 0) | `cTimer.x` = scene seconds |
| `cWindDirection` | (-0.9389989, 0.3439203) | live weather |
| `cAccumulatedWind` | (-66.673, 930.8954) | live weather |
| `cScreenReflectEnabled` | 1.0 | planar/SSR reflection is on in the game |
| `cScreenReflectResFactor` | 0.5 | |

`cbWater`:

- `cWaterCausticsOffset` = **(0.6837616, 0.0, 0.1837616, 0.4)** — phase clock `fract(t*0.04)` / `fract(t*0.04+0.5)` / 0.4 (`0x141daaf70`, `ANNO1800-WATER-CONSTANTS-TRACE.md:98`); **used only by the commented-out map caustics** at `functions_water.fxh:181`. The live caustics term is procedural, so the surface shader does not need it.
- `cWaterColorDeep` = (0.0036972, 0.0384727, 0.1303519), `cWaterColorShallow` = (0.0247132, 0.7459998, 0.8524374), `cWaterInfoCoord` = (0.0004223, 0.0004223).

### K.X3. Rivers — event 9547 (`vsRiver`/`psRiver`)

`DrawInstanced(indices 24, instances 1)`, two targets (`R8G8B8A8_SRGB`, `R8G8B8A8_UNORM`).

| block | field | captured value |
|---|---|---|
| `cbInlandWater` | `cClusterFlowOriginWS` | (1715.0, 1865.0) |
| `cbInlandWater` | `cClusterFlowTextureSize` | **(251, 477, 0.0039841, 0.0020964)** |
| `cbInlandWater` | `cClusterFlowRecSizeWS` | (0.0039841, 0.0020964) = 1/251, 1/477 |
| `cbInlandWater` | `cInlandWaterColor` | (0.0705882, 0.6039216, 0.6980392) = `0x12,0x9A,0xB2` |
| `cbInlandWater` | `cInlandWaterFlags` | 0 |
| `cbInlandWater` | `cInlandWaterTurbidity` | 0.5 |
| `cbInlandWater` | `cInlandWaterHeightOffset` | 0.0 |

The cluster flow texture is one texel per world unit over a rectangle at `cClusterFlowOriginWS` (`recSize = 1/size`): `uv = (worldXZ − origin) / size` (all sets: §E4). The viewer's rivers still lack this map (§6 of the missing list).

### K.X4. Two coordinate systems the viewer substitutes

Both are session-wide in the game and per-island in the viewer (the viewer loads **one** island, no session):

- `cWaterInfoCoord` = 1/2368: `cWaterInfoMap` covers the 1184-cell session water grid (2 m cells). The viewer uploads the island's own `WaterInfos` (`Width × Height`, 2 m cells) and uses `worldXZ / footprint.zw`. Inside the island the texel is the same; outside, the viewer prints the deep-end rule (`water_ocean.fx` treats the map as clamp-sampled).
- `cTerrainSize.zw` = 1/2368: `cTerrainHeightTex` is the session's 4736² coarse height map. The viewer has the island's `CoarseHeightMap` (769² for a 384-unit island) and uses `(worldXZ + 0.25) · 2/edge` — same sampling rule (`functions_terrain.fxh:210-221`, `prop_simple_pbr.fx:285-289`), different extent.

These are the only two substitutions; both are printed at start-up.

### K.X5. `cWaveTime` phase

- Frame 100367: `cWaveTime` 159.0618, `cTimer.x` 1567.9459, `0.1 × cTimer.x` = 156.79 → wave clock ~2.3 s ahead **at that frame**.
- Over nine captures `cWaveTime − 0.1·cTimer.x` = **2.27 … 3.10 s** (§E3.3; source text cited §E4): **not a constant offset**; two independent accumulators.
- The viewer uses `0.1 × scene seconds`: same *rate*, different drifting *phase* — visually equivalent, recorded so it is not mistaken for a scale error.

Further corrections from the same sweep (details in §E):

- `cbWaterReflection` bound twice per frame, `cMipMapLevel` 0 then 1 (§E5.1); for frame 100367 these are events 16669/16681.
- `anno1800_frame12456` has no ocean draw and is the only capture with no `csPhysicalWaves`; `cPhysicalWaves` = `(0, 0, +Inf, +Inf)` (§E1.1, §E3.5). Any earlier statement that its draws were the ocean surface is wrong.
- `cSettings1.xy` (physical-waves scroll) `(0,0)` in seven of eight captures, **`(544, 560)`** in `m01_frame41884` — a measured whole-texel scroll, the convention `PhysicalWavesPass` implements (§E3.5).
- Inland water is per body and per draw: two bodies in one frame (source text: `m01_frame155420`, i.e. `anno1800_frame155420`), seven distinct sets, turbidity 0.5 / 1.5 / 1.0, three authored colours (18,154,178; 235,142,28; 3,28,50), `cIWHeightOffset` **-12.23** on three draws (§E4; source text cited §E6).

### K.X6. What this changes in the viewer

- `PhysicalWavesPass`: shipped map size/format, dispatch, `cSettings0`/`cSettings1`, `cPhysicalWaves` and the 128 m placement all confirmed by event 9801.
- `cCausticsIntensity` = region's `<CausticsIntensity>` (read into `AmbientWater`/`WaterPlane`, written as the water block's `cCausticsIntensity`): 1.0 in `Moderate_01.xml`, 0.5 in the captured colony region. `cWaterCausticsOffset` is a phase clock for the commented-out map caustics; the surface shader does not need it.
- River cluster-flow map shape (origin, size, 1 texel per unit) is measured; the flow field can be built from the shipped ribbons with the recovered dimensions.
- `cWaterInfoDebugMode = -1` is written by the engine; viewer shaders do not read it, so nothing is missing. Listed so the field is not thought unset.

### K.X7. `CausticsIntensity` against the data, region by region

`<CausticsIntensity>` from the region ambient document (read by `AmbientWater`, printed per run). Four islands, one per climate, rendered headless (`--no-event-log --scene-time 100`), compared with captured `cbPerFrame.cCausticsIntensity`:

| island | region | `<CausticsIntensity>` (data) | `cWaterColorDeep` (viewer, linear) | capture |
|---|---|---|---|---|
| `moderate_l_01` | Old World | 1.0 | (0.002, 0.018, 0.056) | — |
| `colony01_l_01` | New World | **0.5** | (0.004, 0.038, 0.13) | `cWaterColorDeep` (0.0036972, 0.0384727, 0.1303519) and `cCausticsIntensity` **0.5** on 100367 |
| `colony02_l_01` | Enbesa (Region **Africa**, SessionSouthAmerica) | 0.5 | (0.001, 0.019, 0.029) | — |
| `colony03_a01_01` | Arctic | 0.15 | (0.005, 0.017, 0.037) | — |

Captured colour and intensity are reproduced from the shipped documents: the caustics strength is data-driven, not a viewer constant.

**Corrected 2026-11-29 (headless runs):** the `colony02_l_01` row was labelled "Cape". Its shipped
region is **Africa** (`SessionSouthAmerica`, ambient `Colony_02.xml`, caustics 0.5): Enbesa, not the
Cape. The Cape is `moderate_c_01`, which resolves region **Moderate**, ambient `Moderate_01_warm.xml`,
caustics **1.0** — so the old "0.5 New World/Cape" shorthand is now "0.5 New World/Enbesa" in §K.8,
§K.X4 and §K.X7; the Cape belongs with Moderate (1.0). The 0.5 values in this table are unchanged.

### K.D1. Which profile a capture belongs to — by colour (former DATA.md §1.3)

#### K.1.3 Which profile a capture belongs to — by colour, not by metadata

The runtime colour identifies the region with no session metadata:

| capture | `cbWater` deep / shallow | matches | residual |
|---|---|---|---|
| `anno1800_frame12456` | `0.000550 0.018972 0.029208` / `0.360620 0.817056 0.795468` | `Colony_02` (dlc06 / scenario02) | 0.0042 deep, 0.0072 shallow |
| `anno1800_frame100367`, `125265`, `136537`, `155420`, `day_frame14099` | `0.0036972 0.0384727 0.1303519` / `0.0247132 0.7459998 0.8524374` | `south_america_caribic_01` | 0.0038 deep, 0.0066 shallow (next candidate `Moderate_01_warm` is 4.5× further) |
| `m01_frame18345`, `21198`, `41884` | `0.0016869 0.0179364 0.056374` / `0.0 0.5731596 0.638779` | `Moderate_01` | consistent with the document |

`data\compare-water-captures.py` runs this comparison for any `<capture>.water.jsonl`. Unobserved profiles: §E8 item 7.

---

### K.D. Measured constant ranges and capture→profile (former DATA.md §6)

#### K.6. Capture evidence: the measured constant ranges

Nine captures, replay only (`tools/rdc/rd_water.py`, `rd_event.py`). Block bindings: §E1 (`anno1800_frame12456` binds three — `W`, `F`, `E` — because it has no ocean-surface draw; §E1.1). Stages per block in the six full frames: `cbWater` VS+PS, `cbOceanFFT` CS+VS+PS, `cbOceanFFTPerCall` VS+PS, `cbFFTPerCall` CS, `cbWaterPhysicalWaves` CS, `cbWaterReflection` PS, `cbWaterEffects` PS+VS, `cbInlandWater` VS+PS.

#### K.6.1 `cbWater`

See §E3.1.

#### K.6.2 `cbOceanFFT`

See §E3.2.

#### K.6.3 `cWaveTime` vs `cbPerFrame.cTimer.x`

See §E3.3 (table, ratio range, and the `0x141daa5b0` rate note).

#### K.6.4 `cbPerFrame` water fields

See §E3.4 (region names come from §D1 §1.3).

#### K.6.5 `cbWaterPhysicalWaves` and the `csPhysicalWaves` dispatch

See §E3.5.

#### K.6.6 `cbWaterReflection` and `cbWaterEffects`

See §E5.1 and §E5.2.

#### K.6.7 `cbInlandWater`

Every distinct set: `INLAND.md` §3 (three colours, six rectangles, flags 0-3, one non-zero height offset) and §E4. The colour is the island document's `<WaterColor>` carried unmodified (byte/255, no gamma), unlike `cbWater`'s ocean colours (§E4.1).

#### K.6.8 One ocean draw and one reflection event per capture

See §E6. Summary: ocean surface draws are `DrawIndexedInstanced`, 8,190-33,024 indices, target `R16G16B16A16_FLOAT` 3840×2160, MSAA 2 except the three `m01` frames (MSAA 1), depth `D32S8_TYPELESS`; the PS-only shape has 43-249 draws per capture.

---

### K.W. Run-time water and capture needs (former WATER-POPULATION-2026-11-11.md §3–§4)

> §W.4.1 ("capture route is blocked", 2026-11-11) is **superseded**: the launch shim captures Anno 1800 since 2026-11-24 (`docs/anno1800/tools/RENDERDOC-CAPTURE.md`). Kept as the record of the failed routes.

#### K.3. Real water at run time — what the capture must supply

A document value is not what the shader reads. The capture carries **eight water constant blocks** (`anno1800_frame100367.rdc.blocks.jsonl`, 42 blocks total):

```
cbWater  cbWaterEffects  cbWaterPhysicalWaves  cbWaterReflection
cbOceanFFT  cbOceanFFTPerCall  cbFFTPerCall  cbInlandWater
```

`tools\rd_water.py` (new, `anno-editor-trunk\tools\`) replays a capture and writes `<capture>.water.jsonl`: per water event the event, call, output targets and full named values of every water block. Measured on `anno1800_frame12456.rdc` (403 actions replayed, ~30 s):

| | |
|---|---|
| actions in the frame | **403** |
| actions binding a water block | **10** |
| blocks actually bound | `cbOceanFFT` (compute + pixel), `cbWater`, `cbWaterEffects` |
| blocks **not** bound in this frame | `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbInlandWater`, `cbFFTPerCall`, `cbOceanFFTPerCall` — **but all five are bound in other captures we already have; values in §3.2** |
| ocean FFT | 3 dispatches, targets `R8G8B8A8_SRGB` |
| ocean surface | **3 draws** (7,146 / 2,676 / 483 indices), target `R16G16B16A16_FLOAT` — **corrected: terrain pass, no ocean draw (§E1.1, §E9)** |
| water effects | 3 draws, target `R16G16B16A16_FLOAT`, `cDepthBufferSize [3840, 2160]` |
| the 4-vertex draw at event 2614 | 3 × `R32G32B32A32_FLOAT` targets (the simulation-state write), not a surface draw |

`cbOceanFFT` on this frame (identical on all three dispatches):

```
cPerlinAmplitude [35, 39, 46]   cPerlinOctave [0.45, 0.23, 1.09]   cPerlinGradient [2.0, 2.2, 2.6]
cPerlinSize 2.6   cUVScale 0.0625   cUVOffset 0.0009766   cTexelLengthX2 16
cGridLen 0.125    cChoppyScale 1.4   cDisplacementScale 0.0039062   cWaveTime 5.3198805
```

- **No inland-water pass and no reflection pass** in this frame (blocks absent): river water cannot be read from it; river geometry comes from shipped splines (§1); only a capture at a river binds `cbInlandWater`.
- Resources are **unnamed** (0 water-named textures, unlike `frame100367`), so `rd_water.py` replays every draw and dispatch and keeps those binding a water block — the 403 actions above.
- `cChoppyScale 1.4` agrees with the `1.4` of the `Moderate_01` / `south_america_caribic_01` profile.

#### K.3.1 The shader's water colour is the document colour sRGB→linear, not the document colour

`cbWater.cWaterColorDeep/Shallow` are the only water colours a shader reads. Measured on `anno1800_frame12456.rdc` (event 2492, `Pixel.cbWater`):

| | value |
|---|---|
| runtime deep | `0.000550 0.018972 0.029208` |
| runtime shallow | `0.360620 0.817056 0.795468` |
| document `Colony_02` deep / shallow | `0.032988 0.164941 0.200678` / `0.629012 0.912251 0.901215` |
| raw document vs runtime, max abs delta | **0.171** |
| sRGB→linear(document) vs runtime, max abs delta | **0.0042** deep, **0.0072** shallow |

- The engine uploads sRGB→linear(document), not the authored colour (same ≈0.0065 residual already recorded for `WaterColorShallow` in `RUNTIME-CAPTURE.md`). Pasting `WaterColorDeep` straight into the shader is wrong by up to 0.17 in one channel.
- At sRGB→linear this capture matches **`Colony_02`** (`dlc06` / `scenario02` profile) and no other — a region named from a capture without session metadata (§D1). `data\compare-water-captures.py` runs the comparison.

#### K.3.2 The five blocks that frame never showed — recovered from extractions already on disk

Earlier `rd_extract.py` extractions of `anno1800_frame100367` and `anno1800_frame125265` (`<capture>.blocks.jsonl`: one entry per distinct binding, all named values) bind every block `frame12456` left unbound; nothing had to be recaptured. The source does not say which of the two frames each value below comes from.

| block | bindings | distinct sets | what it carries |
|---|---:|---:|---|
| `cbInlandWater` | 40 | 3 | the river/lake water itself |
| `cbFFTPerCall` | 6 | 6 | one set per cascade octave |
| `cbWaterPhysicalWaves` | 1 | 1 | the physical-wave grid |
| `cbWaterReflection` | 1 | 1 | reflection mip level |
| `cbOceanFFTPerCall` | 322 | 146 | per ocean-tile eye/matrix/UV |

**`cbInlandWater`**:

| field | value |
|---|---|
| `cInlandWaterColor` | `0.0705882 0.6039216 0.6980392` (= 18/255, 154/255, 178/255 exactly) |
| `cInlandWaterTurbidity` | `0.5` |
| `cInlandWaterHeightOffset` | `0.0` |
| `cInlandWaterFlags` | `0`, `1`, `3` — three draw sets (6-, 24- and 30-index draws) |
| `cClusterFlowOriginWS` | `1715.0 1865.0` |
| `cClusterFlowRecSizeWS` | `0.0039841 0.0020964` (= 1/251, 1/477) |
| `cClusterFlowTextureSize` | `251 477` with those two reciprocal sizes |

Exact byte fractions are an **observation, not a decode**: a byte-valued authored colour carried unmodified, whereas `cbWater` colours are linearised (§3.1). Do not "unify" the two.

- **`cbFFTPerCall`**: six sets, one per cascade octave: `cIStride` `32768 → 4096 → 512 → 64 → 8 → 1`, `cOStride` `32768` then `64`, `cPStride` `512` then `1`, `cPhaseBase` `-2.4e-5 … -0.7854`, `cThreadCount 98304`, dispatch `768×1×1`.
- **`cbWaterPhysicalWaves`**: `cSettings0 1805.625 2073.75 256 256`, `cSettings1 0 0 0.0004883 0.0004883` (= 1/2048).
- **`cbWaterReflection`**: `cMipMapLevel 0.0` (a single binding; the pass exists but this frame reflects at mip 0) — **corrected: two bindings, 0.0 then 1.0 (§E5.1, §E9)**.
- **`cbOceanFFTPerCall`**: 146 distinct sets over 322 bindings: `cLocalEye` per tile, `cMtxOceanLocal` with a `0.5` (or `1.0`) scale, `cMtxOceanWorld` translation (e.g. `2176 0 2480`), `cPerlinMovement` `-47.7233 0`, `cUVBase` per tile.
- **Region:** `frame100367`'s `cbWater` (deep `0.0036972 0.0384727 0.1303519`, shallow `0.0247132 0.7459998 0.8524374`) through sRGB→linear is `south_america_caribic_01` within **0.0038** deep / **0.0066** shallow; next candidate `Moderate_01_warm` is 4.5× further. The two captures are two regions; runtime water colour is known for **two** profiles.

#### K.3.3 What consumes these values — and a silent drop that was fixed

**Update 2026-11-12:** the sea surface pass exists (`Shaders/Water.hlsl`, `Passes/WaterPass.cs`, `Rendering/Dx12Viewer.Water.cs`): one camera-centred sea quad from the ambient document's gamma-decoded `<Water>` colours, samples `WaterInfos` at `t40`, displaces and shades with the two shipped BC6H_SF16 wave volumes at `cWaveTime = 0.1 x scene seconds`, reflects the sky scattering. `--no-water` removes it. Placed splines and `WaterFlow` are still not consumed, printed as `RO-WATER water.splines` / `RO-WATER water.flowgrid`.

Before that pass:

- The viewer had no water: `Dx12Viewer.cs` had a "terrain + water" comment, but `--no-water` gave a byte-identical frame; nothing consumed the placed splines or the inland-water block.
- It was **unreported**. The splines *are* read — `IslandSceneLoader` builds `IslandWater` into the scene silently ("Read here so the scene carries it; the pass that draws it is a renderer concern").
- `Program.Viewer.cs` had an orphaned `<summary>` claiming "every river/lake/coastline spline it does not draw is an explicit `RO-WATER` omission instead of a silent drop", with no emitter behind it: **0 of 602 island logs** from the 2026-11-11 gate contained `RO-WATER`; on `moderate_l_01_river_01` the only `WATER` line was about waterfalls.

Fix (`src/IslandEditor.Viewer/App/Program.Viewer.cs`, right after the scene loads, **before** the `--no-props` branch so a screenshot gate still reports it): registers via `Log.Omission("RO-WATER", "water.splines", …)`, not a bare print (a print does not reach the run summary — why the first attempt failed). Every island with at least one `River`/`Lake`/`CoastLine` spline prints

```
water    splines: 5 river(s), 0 lake(s), 3 coastline(s), 122 Bezier knot(s)
RenderOmission  water: 5 river(s), 0 lake(s) and 3 coastline(s) — 122 Bezier knot(s) — are read from
the island document, but no pass draws a placed water spline; the sea is the single
WaterColorShallow/Deep surface, so every river/lake/coastline is absent from the frame
```

- Verified both ways: that island reports 5/0/3 over 122 knots; `scenario03_s_02` (6 non-water Bezier paths, 0 water splines) reports nothing — a `BezierPath` without a `River`/`Lake`/`CoastLine` child is a road.
- **Gate consequence:** **165 of the 301 islands** (114 river, 159 coastline, 6 lake) now carry `RO-WATER`, so the next population run differs from the checked-in baseline for all of them. Rebuild the baseline (`python -I tools/omission_baseline.py build`) before reading any comparison as a regression.
- Build and tests: 0 warnings, **408/408**.

#### K.4. What is still missing, and the exact way to get it

Captures on disk are from **two regions' sessions** (`frame12456` → `Colony_02`; `frame100367`/`frame125265` → `south_america_caribic_01`; §3.1–3.2). Water is rebuilt per region (not a per-island override; §2 shows whole regions sharing one document), so each remaining profile needs the game in that region.

| # | region to be in | document to confirm | state |
|---|---|---|---|
| 1 | `dlc06` / `scenario02` | `Colony_02` — **confirmed**: sRGB→linear(deep) matches within 0.0042 | **captured** (`frame12456`, all 403 actions) |
| 2 | base `data` pool | `Moderate_01` — **confirmed live**: deep matches the document exactly (`profileDelta 0.000000`) | **live row recorded** (`water-live-1800.csv`, 2026-11-12T05:31Z) |
| 3 | `dlc01` warm | `Moderate_01_warm` deep `0.0870 0.2464 0.4203` | needed (live read is enough) |
| 4 | `dlc03` | `DLC03_01` deep `0.0902 0.1569 0.2235`, ViewDepth 6.2 | needed (live read is enough) |
| 5 | `dlc12` / `eoy21` / `scenario04` | `south_america_caribic_01` — **confirmed**: sRGB→linear matches within 0.0038 deep / 0.0066 shallow | **captured** (`frame100367`) |

Per region, one capture:

```
# in-game: load a save / start a session in that region, then F12 (captures the NEXT frame)
set RD_CAPTURE=<capture.rdc>
"C:\Program Files\RenderDoc\qrenderdoc.exe" --python <repo>\tools\rd_water.py
```

#### K.4.1 The capture route is blocked in this install — measured, 2026-11-11 23:29

(Superseded — see the note at the top of §W.)

| attempt | result |
|---|---|
| `renderdoccmd capture -w -d <game>\Bin\Win64` on `Anno1800.exe` | exe "finished executing" after **1.2 s, exit 0** — it hands off to the launcher and never runs standalone, so RenderDoc cannot hook it |
| launch through Steam (`steam://rungameid/916440`) | **works** — process up, window "Anno 1800", 6 GB working set |
| the documented game-loads-RenderDoc setup (`renderdoc.dll` in `Bin\Win64` + `engine.ini` `RenderEngine.LoadRenderDocDLL = true`) | **absent**: no `renderdoc.dll` in `Bin\Win64`, and **no `engine.ini` anywhere** (game folder, `%APPDATA%`, `%LOCALAPPDATA%`, `Documents`, `Saved Games`) |

F12 will not capture until that setup is restored; the `engine.ini` path the game expects cannot be inferred from disk (none created at startup).

**Works without RenderDoc:** `tools\annore\live_read.py` reads `CAmbientSettings` from the running game via `ReadProcessMemory` only (no debugger, nothing written) and prints the water state handed to the shader. Verified live at the main menu (23:29, pid 3188):

```
CAmbientSettings 0x…   doc no shipped match
  wave amp 0.5 chop 1 size 850 damping 0.3 seed 13 viewdepth 12
  +0x6F8 light  (-0.780869, -0.624695, 0.000000)
  +0xB54 deep    ( 0.020000, 0.050000, 0.080000)     <- menu default, not a region
  +0xB60 shallow ( 0.000000, 0.770000, 0.820000)
```

- `data\collect-live-water.py` appends one row (document, deep, shallow, ViewDepth, waves, light, pid, time) to `data\water-live-1800.csv` per call: the five profiles can be collected **without** a capture, one loaded save at a time, as the engine's own values.
- Capture remains the only source of FFT/pass constants; the live read gives colours and wave settings.
- Closing check: `cbWater` deep/shallow in `<capture>.water.jsonl` must equal the live row. If not, the region was not the one assumed — the file decides.

**State, 2026-11-12:** three of five profiles settled — `Colony_02` and `south_america_caribic_01` from captures on disk, `Moderate_01` from the live read. Profiles 3 (`Moderate_01_warm`) and 4 (`DLC03_01`) need one loaded save each; the live reader is ready. Capture-only blocks (`cbOceanFFT`, `cbWaterEffects`, `cbInlandWater`, `cbFFTPerCall`, `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbOceanFFTPerCall`) have measured values for both captured regions — §3, §3.1, §3.2.

## S. Session height map (.a7t TerrainManager/HeightMap)

Anno 1800 only. Investigated 2026-11-24 (ghproj_anim, static; no game, no GPU). Data side: `moderate_corners_sm_01.a7t`
`gamedata.data` -> `GameSessionManager/TerrainManager` `WorldSize` = (1408, 1408); `TerrainManager/HeightMap`
`Width` 2817, `Height` 2817, `HeightMap` blob 15,870,978 B = 2817*2817*2.

### S1. Owner and offsets (CONFIRMED, instructions)

Strings (byte search, one hit each): `"HeightMap"` `0x1450763f8`, `"TerrainManager"` `0x145076428`,
`"WorldSize"` `0x145076438`, `"Height"` `0x145106430`; `"Width"` is built inline (`0x6874646957`).

| function (.pdata bounds) | role | evidence |
|---|---|---|
| `0x140287510..0x1402876ad` TerrainManager ctor | name `+0x08` = `"TerrainManager"` (len `0xe`); `+0x6c/+0x70` WorldSize default **(64, 64)**; `+0x78` HeightMap object = 0 | `param_1[1] = 0x145076428` (LEA `0x140287533`); `*(+0x6c) = 0x4000000040` |
| `0x140288360..0x140288447` TerrainManager serialize | switch on mode `[R8+0x10]`; cases 1,2,8,9,0x11,0x12: field `WorldSize` -> `this+0x6c` (2 x int32); then HeightMap child with object `[this+0x78]` | `0x1402883a2 LEA R8,[RBX+0x6c]` / `0x1402883a9 LEA RDX,[0x145076438]` / `0x1402883b0 CALL 0x14025d470`; `0x1402883b5 MOV R8,[RBX+0x78]` / `0x1402883bf CALL 0x1402b64f0` |
| same, cases 0x11/0x12 | WorldSize is overwritten from `[0x1400ea2a0()+0x220/+0x224]` when they differ (reading archive) | decompiled `*(+0x6c) = *(lVar1+0x220)` |
| `0x1402b64f0..0x1402b65d8` `HeightMap` node | branch on archive `+0x40`: 0 = `FileDb_WriteTag 0x140098f20("HeightMap")` ... `WriteEnd 0x140098ec0`; !=0 = enter child `0x140099350`. Modes 8/9 -> `0x14116ed10`, 0xf/0x10/0x13 -> `0x14116df00` | decompiled; LEA `0x1402b6503` |
| `0x14118c410..0x14118c4e6` `HeightMap` blob leaf | **direction branch read**: `+0x40 == 0` writes `count*2` bytes (`0x140098810`); `!= 0` looks the tag up (`0x1400b1f40`), selects the chunk (`0x14009c2d0`) and `memcpy` (`0x1443d82b0`) `min(len, count)*2` bytes -> **u16 per sample** | LEA `0x14118c431` |
| `0x14116df00` HeightMap body (modes 0xf/0x10/0x13) | reads `Width`, `Height` (`0x14116e6b0 CALL 0x140099720` with `0x145106430`), allocates `W*H*2` (`0x14116e6ce IMUL EBX,ESI` ... `0x14116e6ea CALL 0x1443d6124`), fills it (`0x14116e700 CALL 0x14118c410`), rotates by the placement angle in 90-degree steps (`0x14072b7c0` quantises `[param_3+0x18]+0x20` to 0..3; in-place transpose `0x141197e90`), then scatters samples into the target grid | `callargs`, `disasm` |

Target object (the HeightMap object at `TerrainManager+0x78`), from the scatter in `0x14116df00`:
`[+0x00]` = X extent, `[+0x04]` = tiles per row, `[+0x08]` = Y extent, `[+0x10]` = tile array, 16-byte entries
indexed `(y>>4)*tilesPerRow + (x>>4)`; a tile is either one uniform u16 (`+0`) or a pointer (`+8`) to a
16x16 u16 block (`0x200` B, `0x14116eb49 CALL 0x1443d5968(0x200)`). `0x14118bed0` collapses a block whose 256
values are equal back to the uniform form and frees it. INFERRED: Width/Height 2817 = 2*1408+1, i.e. a vertex
grid at 0.5 WS over WorldSize (data arithmetic only; no instruction read for the spacing).

### S2. u16 -> height

**NOT FOUND.** No consumer of the tile grid was traced, so no scale/offset instruction is known. The reader
stores raw u16 (memcpy, no conversion in `0x14118c410` or the scatter).

### S3. Is it `cUnderwaterHeightMap`? (open; evidence against a direct path)

Bind: `0x141d1a68a MOV RCX,[RBX+0x20]` (handle `cUnderwaterHeightMap`, string `0x1451f6c40`) with
`RDX = R15`, `R15 = [[[0x1462bc740]+8]+0xc0]+8` (`0x141d1a601`..`0x141d1a616`), i.e. member `+8` of the object at
render-session `+0xc0`. The writer of render-session `+0xc0` was **not found** in the code paths examined.
The only other `Underwater*` resources in the exe belong to a GPU terrain builder: `0x141def130` resolves
`cUnderwaterTexDst` (`0x145202710`, LEA `0x141def175`), `cUnderwaterTexSrc` (`0x145202798`, `0x141def22e`),
`cChunkIndexMap`, `cExtractedObjects`, `cTerrainHeightTexDst`, and `0x141def950` resolves `cUnderwaterHeightTex`
(`0x145202828`, `0x141def98b`) - class 9 candidate (engine-generated). No `underwater_heightmap` string exists
in the exe (byte search, 0 hits), so the viewer's shipped `underwater_heightmap_quarter_0.dds` binding is
data-side only. Nothing found ties the `.a7t` tile grid (a CPU structure in the gameplay/session layer,
`0x1402xxxxx`/`0x1411xxxxx`) to a GPU upload. GPU format/size: UNKNOWN.

### S4. Other rendering consumers

None found. The serializer lives in the session/gameplay layer next to `rdgs::CSessionLoaderJob`
(`0x14072b7c0` is in the same `0x14072xxxx` block); INFERRED use: gameplay terrain height (placement/pathing).

Next step: `refs`/`searchbytes` for readers of `TerrainManager+0x78` tile array (`[+0x10]`, `>>4`, `&0xf`
pattern) and for stores to render-session `+0xc0`.

### S5. underwater.xml -> underwater builder (follow-up 2026-11-24, static)

Object: vtable `0x1451fa278` (`0x141ded6e0 LEA RAX,[0x1451fa278]`; slot 1 = `0x141def130`), ctor `0x141ded750`,
reached from `0x141ec1e50` -> `FUN_141ded750(param_1 + 8)` (thunk `0x14f9b9890`, `0x14f9b9894 ADD RCX,8`).
Ctor: four shader-define strings (`0x145201ef0`, `0x1452026f0`, `0x145200270`, `0x145200320`), then
`data/shaders/fx/underwater_build...` (UTF-16 `0x1452026a0`, LEA `0x141ded83d`) -> technique set `this+0x08`
(`0x141ded87c CALL 0x141e9b9b0`), then `0x141ded891 CALL 0x141dedaa0`.

Loader `0x141dedaa0` (CONFIRMED string LEAs, decompiled field targets):
- opens `data/config/engine/underwater/underwater.xml` (UTF-16 `0x145202640`, LEA `0x141dedbea`), root `Underwater` `0x1451e3ff8`;
- `SplatHeightmaps` `0x145202748` / `Heightmap` `0x145202738` / `FileName` `0x145050f88`: each name goes to the
  texture manager `[0x1462bc750]` via `0x141ebca50(mgr, name, &out, 3)`; the handle is pushed into the vector
  `this+0xd0/+0xd8`. No `_0.dds` string in the exe: the `.png` -> `_N.dds` mapping is the texture manager's, not this code;
- `GroundTextures` `0x145202728`: names from the table `0x1451fa208` = SandDiffuse, SandNormal, RockDiffuse,
  RockNormal, WeedDiffuse, WeedNormal into six 0x20-byte strings `this+0x118..+0x1d8` (`0x141dedba1`/`0x141dedbaf`);
- `Objects` `0x1450dd398` / `Chance` `0x14520262c` / `FileName`: entries appended by `0x141e10670` to `this+0xe8`.

Release `0x141ded930`: `+0xb8` -> `[0x1462bc750]->vtbl[0xb8]` (texture); **`+0xc0` and `+0xc8` ->
`[0x1462bc810]->vtbl[0xf8]`** (`0x141ded9ce`..`0x141ded9ea`, `0x141ded9f1`..`0x141deda0d`; a second resource manager,
INFERRED render targets); `+0xd0` splat textures returned to `[0x1462bc750]+0x480`.

GPU passes: `0x141def130` (slot 1) resolves `cUnderwaterTexDst` `0x145202710`, `cUnderwaterTexSrc` `0x145202798`,
`cChunkIndexMap`, `cExtractedObjects`, `cTerrainHeightTexDst`, `cbUnderwaterBuilder` (`0x1452027b0`, LEA `0x141def5ee`);
`0x141def950` resolves `cUnderwaterHeightTex` `0x145202828` + Sand/Rock/Weed Diffuse/Normal and `cbUnderwater` `0x145202840`
(underwater terrain shading).

Is `+0xc0` the ocean's `cUnderwaterHeightMap`? **INFERRED, not confirmed.** Shape matches (ocean reads
`[[X]+0xc0]+8`, `0x141d1a60a`/`0x141d1a616`; this object frees `+0xc0` as a manager resource), but the link
`[[0x1462bc740]+8]` == this object, and the creation of `+0xc0` (no non-null store to `+0xc0` found in
`0x141dc0000..0x141e00000` for `48/4C/49/4D 89 ?? C0 00 00 00`; only the release stores), the dispatch, its
constants, the splat placement and any seed are **not traced**. Format/size: UNKNOWN. Class 9 (built by the
`underwater_build` pass from the shipped splat/ground textures) is INFERRED from the resource names.

Viewer source (`src\IslandEditor.Core\Games\GameProfiles.cs:23`) binds `underwater_heightmap_quarter_0.dds` directly as
`cUnderwaterHeightMap`. The exe contains no `heightmap_quarter`, `_quarter` or `effects/underwater` string
(ASCII and UTF-16 byte search, 0 hits); the engine reaches that file only as one of the four `SplatHeightmaps`
inputs of the builder. Binding it directly skips the builder - INFERRED wrong.

Not done: (b) readers of the `TerrainManager+0x78` tile grid and the u16 -> height conversion.

### S6. Owner of the underwater builder; render-session `+0xc0` (follow-up 2026-11-24, static)

- CONFIRMED: `0x14f914309` is not a table entry. It sits in obfuscated push/ret code (`LEA RBP,[0x14f9b9890]`;
  `XCHG [RSP],RBP`; `RET` at `0x14f914309..0x14f914315`) with no `.pdata` entry, so it cannot be traced statically.
- CONFIRMED: owner vtable `0x145206678`: slot 0 `0x141ec1df0` (dtor: `FUN_141ded6e0(param_1+1)`, so the builder is
  **embedded at owner+8**, size `0x1e8`, clears `0x1462bc700`), slot 3 `0x141ec1e50` (init, `FUN_141ded750(param_1+8)`),
  slot 4 `0x141ec1e70`, slot 8 `0x141ec1e80` (slot pointers at `0x145206690` / `0x145206698`, `refs`).
- CONFIRMED: `0x141ec1e80` (owner slot 8) reads `*(*(0x1462bc740+8)+0xc0)`, gated by `owner+0x1e0 & 1` and
  `[0x1462d7748]+0x388 == 0`. It passes `*(that+8)` to `0x141e764d0([0x1462bc7c0], 0, tex, ...)` and then pushes
  screen quads (`10.0`, `394.0` = `0x41200000` / `0x43c50000`). INFERRED: a debug overlay of the same resource the ocean binds.
- INFERRED: `[0x1462bc740]+8` is **not** the builder. The builder is embedded (owner+8), while `[0x1462bc740]+8` is
  loaded as a pointer (`0x141d1a601` `MOV RAX,[R9+8]`). So the builder's `+0xc0` (freed in `0x141ded930`) is a
  different field from the session's `+0xc0`. Their equality is withdrawn (S5 had it as INFERRED).
- NOT FOUND: the writer of `[[0x1462bc740]+8]+0xc0`. Scans run:
  - every rip-relative `MOV r64,[0x1462bc740]` in all executable blocks, followed within 0x180 bytes by
    `48/4C/49/4D 89 modrm C0 00 00 00`: 1 hit (`0x141da5685`), outside its function (`0x141da5590..0x141da5619`), so false;
  - `0x141d10000..0x141d30000`: 3 + 1 hits, not examined;
  - `0x141d18780` (the only `+0x80` store function near the water-info creator) is the 512x512x48 small-wave readback,
    not this resource.
- Format/size: UNKNOWN.
- (b) not done.
- Follow-up on the four stores (2026-11-24):
  - CONFIRMED: `0x141d25624` (function `0x141d24f60..0x141d25cce`) and `0x141d2623a` (`0x141d25cd0..0x141d2666d`)
    are `MOV [RBP+0xc0],RDX`, where `RBP` is the stack frame (locals). They are not the writer.
  - CONFIRMED: `0x141d2f956` (`0x141d2f8f0..0x141d2f9b3`) is a hit in the middle of an instruction. It decodes as junk.
  - CONFIRMED: `0x141d158cd` is `MOV [RCX+0xc0],R15` with `R15 = 0` (`0x141d157ea XOR R15D,R15D`). It is part of
    the zero-init of `+0x70..+0xc8` in the constructor `0x141d157b0`. That constructor is called from `0x141ec2633`,
    its first stores are float settings (`[RCX] = 0x45800000` ...), and it creates textures through `0x141ebdc40` into
    `+0x1a0` (`0x141d16288`), `+0x1a8` (`0x141d162c8`) and `+0x180..+0x190` (loop at `0x141d16342`). The creation
    descriptor shares `0x1b`, `0x2000200` (512x512) and `0x10001`. None of these writes `+0xc0`.
  - INFERRED: `0x141d157b0` may be the constructor of the `[0x1462bc740]+8` object, because the ocean reads that object's
    `+0x90` and `+0xc0` (§A5.3) and this constructor zeroes both. The link is not proven.
  - NOT FOUND: the `+0xc0` writer. A non-zero store is probably made later through a register or `this` that was
    not loaded from `0x1462bc740` nearby. The `0x141dbe800 -> 0x141d18d70` create path was not followed in this pass.
- Follow-up on the owner of `[0x1462bc740]+8` (2026-11-24):
  - CONFIRMED: `0x141ec2633 CALL 0x141d157b0` stores its result into `[RBX+0x4680]` (`0x141ec2639`) after `operator new(0x20220)`
    (`0x141ec2616`). This is `watermgr+0x4680`, the same slot the ocean reads as `RSI` at `0x141d1a5e5`, so the object is
    the ocean FFT simulator. The S6 inference that it is the `[0x1462bc740]+8` object is **withdrawn**.
  - CONFIRMED: the only RIP-relative write of `0x1462bc740` in the executable blocks (full scan) is `0x141c3e82d`. The
    object there gets vtable `0x145207908`, then `0x145207358` (`0x141c3e80d` / `0x141c3e817`), and `+8`, `+0x10`, `+0x18`,
    `+0x20` and `+0x28` are all set to `R14` (`0x141c3e821`..`0x141c3e838`). INFERRED: `R14 = 0` here, so `+8` is filled later.
  - NOT FOUND: a store to `[0x1462bc740]+8` within 0x28 bytes of a load of the global into the same register (full
    scan, 0 hits). INFERRED: `+8` is set through a setter or a `this` pointer. Next step: dump vtable `0x145207358`
    and the functions that take this global as `this`.
  - Not done: the `0x141dbe800 -> 0x141d18d70` path, and (b).

## R. The engine's own water readers and loaders (Anno 1800, 2026-11-24)

Found from the exe without a JVM: every water-related string (555) → the `LEA` sites that load it (632)
→ the `.pdata` function each sits in (299 functions), then the full field list of the key functions
(`ghidra.ps1 whereis --func <addr>`). Each row below is the function, from its instructions.

**R1. Ambient reader `0x141c70b20` — the `<Water>` block, 11 fields, in this order.** One serializer reads
the whole ambient document; inside `Water` (open `0x141c71395 → 0x14008c250`, close `0x141c7148f →
0x14008b280`): `WaveAmplitude`, `WaveChoppiness`, `WaveSize`, `WindDamping` (float, `0x140090960`),
`WaveSeed` (int, `0x1400903e0`), `ViewDepth` (`0x141c71418`), `LightDepth`, `Absorption`,
`CausticsIntensity` (float), `WaterColorDeep`, `WaterColorShallow` (colour, `0x141c240f0`). Shipped data:
89 `AmbientArea` documents carry them (e.g. `ViewDepth` 11.1, `LightDepth` 8.8, `Absorption` 5.2,
`WindDamping` 0.28). **`ShallowWaterDepth` is not read here and has no string anywhere in the exe**; no
Anno 1800 ambient file holds it (the viewer's `AmbientWater.cs`/`WaterSettings.cs` read it for 117).
The same function reads `GlowBrightness` and `NightGlowBrightness` (`0x141c7155b`, `0x141c71571`, float):
the profile constant `GlowBrightness 4.59479` ("measured live, writer not recovered") is the engine's
value after this field, not a free constant — the step from the read field to `cbPerFrame+0x12C` is the
next trace (`stores`/`callargs` on the per-frame packer), and until it is traced the constant stays as is.

**R2. Water texture loader `0x141ec3510` — 9 fixed engine paths (UTF-16), in this order:**
`data/graphics/effects/water/caustics.dds`, `.../water/foam01.psd` (→ `cWaterFoamMap`),
`data/graphics/effects/noise/perlin_noise.dds`, `data/graphics/effects/environment/rainsplash2_bump.dds`
(→ `cWaterRippleBumpMap`), `.../water/duckweed.psd`, `duckweed_norm.psd`, `algae.psd`, `algae_norm.psd`,
`particles_spray2.psd`. These are engine-named, so loading them by these paths is the engine's rule. The
viewer names only `foam01`; `caustics.dds`, `perlin_noise.dds`, `rainsplash2_bump.dds`, `algae*` and
`particles_spray2` are not loaded for water.

**R3. Other water code, by function:**

| function | role (from its strings) |
|---|---|
| `0x1402922e0` | island world grids: `Water`, `RiverGrid`, `AirBlockerGrid`, `FogOfWarGrid` (`0x1402b66a0` reads each) |
| `0x141e423e0` | inland water binds: `cInlandWaterClusterFlowTex`, `cWaterDuckweed(Norm)Map`, `cWaterAlgae(Norm)Map`, `cbInlandWater` |
| `0x141ec2550` | ocean binds: `cWaterInfoMap`, `cPhysicalWavesMap0/1`, `cSmallWaveDisplacementMapXZ/Y`, `cLargeWaveDisplacementMap`, `cSmall/LargeWaveGradientMap` |
| `0x141dedaa0` / `0x141ded750` / `0x141def950` | `underwater.xml` loader, `underwater_builder.fx` builder, underwater shading binds (§S5–S6) |
| `0x141c398e0`, `0x141d157b0`, `0x141daa620` | FFT resources and defines — generated at run time (class 9) |
| `0x141ec3b70` | `RT_WATER_PARTICLES_MAP_*` render targets (generated) |
| `0x141c389b0` | pass names: `Ocean water rendering`, `Render Inland Waters`, `Physical waves simulation`, `Inland Water SSR`, … |

Wave textures `waves_small_xz.dds` / `waves_small_y.dds` are UTF-16 strings at `0x1451f6580` / `0x1451f64d0`,
with a per-slice template `waves_small_xz_%02u.dds` at `0x1451f65e0` that the viewer does not use yet.
`underwater_heightmap_quarter_0.dds` is **not** an exe string (the profile's path is not the engine's).

**R4. The viewer switched to the engine's water inputs (2026-11-24).**
- `src/IslandEditor.Viewer/Water/EngineWaterTextures.cs` holds the 13 engine-named water textures (each
  with its UTF-16 string address and load site) and resolves them by the engine's name rule (named file,
  else `<stem>_0.dds`, `FUN_141ec11f0`/`FUN_141ebca50`). The six literal paths the renderer had
  (`Dx12Viewer.Water.cs`, `Dx12Viewer.OceanFft.cs`) now come from it; `foam01.psd` → `foam01_0.dds` and
  `noise01.png` → `noise01_0.dds` resolve by the rule instead of being hand-written `_0.dds` names.
- Every engine water texture no viewer pass binds is printed as `RenderOmission water.engine.<name>` with
  its exe evidence: `caustics.dds`, `rainsplash2_bump.dds` (`cWaterRippleBumpMap`), `duckweed`, `duckweed_norm`,
  `algae`, `algae_norm`, `particles_spray2` — all seven ship; binding them is the next renderer work.
- `AmbientWater.Parse` prints any `<Water>` field nothing reads (deepseek's census found a 30-field legacy
  block in `local/screenshot_earth_bob.xml`); the engine's reader reads 11 and ignores the rest too.
- `GameProfiles.Anno1800` `UnderwaterHeightMap` is now null (NOT FOUND): no exe string names
  `underwater_heightmap_quarter_0.dds`; only the reference audit used it, and the water pass already reports
  the missing input as `water.patch.underwater`.
- Ambient water: `AmbientWater` already reads all 11 fields of R1 from the island's own ambient document
  (89/89 local documents carry `<Water>`, deepseek's census `docs/anno1800/engine/WATER-AMBIENT-CENSUS-2026-11-24.md`).

Check: `moderate_l_01` renders (DX12, 320×180); its log shows the six bound textures resolved through the
table and the seven unbound ones reported. Tests 563/565 (the 2 failures are the out-of-tree Agility tests).

**R5. What the engine does with the seven textures the viewer does not bind (shipped shader sources,
`data/shaders/fx/water_ocean.fx`, `water_inland_water.fx`, `data/shaders/include/functions_water.fxh`).**

| texture | use in the shipped shaders | verdict |
|---|---|---|
| `caustics.dds` | the `cWaterCausticsMap` code is commented out (`functions_water.fxh:173-194`); live caustics are computed (`CalculateWaterCausticIntensity`, `:104`) | loaded, never sampled — not binding it matches the game |
| `algae.psd`, `algae_norm.psd` | `ComputeAlgae` and all its calls commented out (`functions_water.fxh:283-291`, `water_inland_water.fx:546-563`) | loaded, never sampled — matches the game |
| `rainsplash2_bump.dds` | `ApplyRainRipples` samples it only when `cRainDensity > 0` (`functions_water.fxh:250-275`, `RAIN_RIPPLES_ENABLED`) | the viewer has no rain state, so the engine's branch would be skipped too |
| `particles_spray2.psd` | not in the water surface shaders | a spray particle texture |
| `duckweed.psd`, `duckweed_norm.psd` | **live** in `psLake` (techniques `LakeDefault`, `SwampDefault`): `ComputeDuckweed` (`functions_water.fxh:295-300`, coverage `waterInfos.b`), lit with the normal map (`water_inland_water.fx:568-579`); `psRiver` has none | **the real gap** — lakes and swamps only (`EditorObject/.../Lake` in 6 shipped island documents) |

The viewer prints each verdict on its `RenderOmission water.engine.<name>` line. Closing the duckweed gap means
either porting the `psLake` duckweed block into the viewer's lake shading or running the shipped compiled lake
shader; neither is done.

## E. Merged 2026-11-27: engine water pass, constants, FFT resources, island water audit, delivery, stencil, waves ledger

Anno 1800 only (Anno 117 remarks labelled, pointing to `docs/anno117/`). Sources: ENGINE-WATER, ENGINE-WATER-IMPL, WATER-FFT-PORT, WATER-FFT-RESOURCES (E1-E2); DECOMP-WAVES-2026-11-23, WAVES-RESULT-2026-11-24 (E3); island/WATER-AUDIT, ANNO1800-WATER-READER-AUDIT-2026-11-25, ANNO1800-INLAND-GATE-2026-11-25 (E4); WATER-CROSS-REFERENCE, WATER-COMPLETENESS, DELIVERY-WATER-2026-11-10 (E5); ANNO1800-WATER-CONSTANTS-TRACE, WATER-AMBIENT-CENSUS-2026-11-24, WATER-ASSET-MAP-2026-11-24, ANNO1800-WATER-WEATHER-PLAN, WATER-STENCIL-2026-11-14 (E6-E8). Facts already in parts A-R are cited in E0, not repeated.

### E0. Section map (old doc § → new §)

| old doc § | → new § |
|---|---|
| EW = `anno1800/engine/ENGINE-WATER.md` (2026-11-14) header, scope | A1 (O supersedes EW); E1.1 |
| EW §0.0 corrections applied 2026-11-14 | A2.1 |
| EW §0 how the files were obtained | E1.1 |
| EW §1 chain at a glance | A3.1 |
| EW §2.1 renderer `0x08` | A5.1 |
| EW §2.2 pass `0x12` FFT | A5.2 |
| EW §2.3 pass `0x10` surface | A5.3 |
| EW §2.4 producer of `cSkyRenderTarget` | A5.4 |
| EW §3 targets and formats | A6.1; residue E1.1 |
| EW §4.1-§4.8 pixel shader formula by formula | A14.1-A14.8; residue E1.9 |
| EW §5.1-§5.3 constants XML → struct → GPU | A4.1-A4.3 |
| EW §6 corrections to earlier notes | A19 |
| EW §7 the viewer change | A17; residue E1.9 |
| EW §8 not found / not proven | A20.1; residue E1.10 |
| EI = `anno1800/engine/ENGINE-WATER-IMPL.md` (2026-11-07) header, scope | E1.0 |
| EI §1 the whole pass on one page | A3.1, E1.2 |
| EI §2.1 textures sampled | A6.2; residue E1.2 |
| EI §2.2 buffers | A7.2; residue E1.3 |
| EI §3.1 `cbWater` | A4.2; E1.4 |
| EI §3.2 `cbOceanFFT` | A4.2, A2.1 #14; E1.4 |
| EI §3.3 `cbHeightMapInit` | A4.4; E1.4 |
| EI §3.4 `cbPerFrame` | E1.4 |
| EI §3.5 `cbCamera` | E1.4 |
| EI §3.6 `cbScattering` | E1.4 |
| EI §3.7 `cbFFTPerCall` | A7.4; E1.4 (superseded table, EC) |
| EI §3.8 engine literals | A4.3; E1.4 |
| EI §4.1 vertex shader sampling order | A6.3; E1.5 |
| EI §4.2 pixel shader first-touch order | A6.3; E1.5 |
| EI §5 pass order | A3.2; E1.6 |
| EI §6.1 compute dispatch sizes | A7.1; E1.7 |
| EI §6.2 CPU-generated maps | A2.2 C2, A7; E1.7 |
| EI §6.3 compute chain resource by resource | A7.3; E1.7 |
| EI §7 reflection/refraction targets | A15, A2.2 C9; E1.8 |
| EI §8 64² sky cube | A5.4; E1.8 |
| EI §9 what the viewer already has | E1.9 (historical) |
| EI §10 DX12 checklist steps 1-10 | E1.9 (historical) |
| EI §11 UNKNOWN 1-9 | E1.10 |
| EI §12 corrections to ENGINE-WATER 1-6 | EC |
| FP = `anno1800/engine/WATER-FFT-PORT.md` (2026-11-12) §1 passes | A9.2; E2.1 |
| FP §2 `cbOceanFFT` | A4.2; E2.2 |
| FP §3 shipped formats | E2.3 |
| FP §4 prerequisites | E2.3 |
| FP §5 order / milestones | A9.1; E2.4 |
| FR = `anno1800/engine/WATER-FFT-RESOURCES.md` (2026-11-12) header, status labels | E2.5 |
| FR §0 what was read (reproduction) | E2.5 |
| FR §1.1 `table`/`root` log words | A2.2; E2.5 |
| FR §1.2 registers from two places | E2.5 |
| FR §1.3 compile defines | A4.3; E2.5 |
| FR §2.1-§2.6 per-technique root parameters | A7.5; E2.6 |
| FR §2.7 `WaterFFT_TriList` | A7.5; E2.6 |
| FR §2.8 HLSL vs `.fxo` | E2.6 |
| FR §3 targets T1-T7 | A7.2; E2.7 |
| FR §3.1 sizes larger than 512² | A7.2, A2.2 C7 |
| FR §3.2 ping-pong parity | A7.4; E2.7 |
| FR §4.1-§4.3 order, numthreads, radix stages | A7.1, A7.4 |
| FR §4.4 barriers | A7.6 |
| FR §5 constant buffer registers | A7.5, A2.2 C5; E2.8 |
| FR §6 still unknown 1-10 | E2.9 |
| FR §7 corrections 1-6 | EC |
| FR §8.1-§8.3 recovered radix table, allocations | A7.4; E2.10 |
| FR §8.4 measured readback | E2.10 |
| FR §8.5 A/B arm | E2.10 |
| FR §8.6 population gate | E2.10 |
| DW (DECOMP-WAVES-2026-11-23) §0 Why this exists | E3.1 |
| DW §0.1 Corrections and supersessions | E3.1 (table), EC |
| DW §1.1 `water_physical_waves.fx` contract + 2026-11-24 disposition | E3.2 |
| DW §1.2 `constants_water.fxh` contract | E3.2 |
| DW §1.3 Anno 117 (second pass) | E3.12 (Anno 117, parked) |
| DW §2 Where the viewer stands | E3.3 |
| DW §3 Leads (strings) | E3.3 |
| DW §4 Projects and method | E3.3 |
| DW §5 Status | E3.3 |
| DW §6 Session 20:20-20:40 (tooling) | E3.3 |
| DW §6.1 surf pass class and resources | E3.4 (+ part S §S5-S6 for the +8 sub-object; EC) |
| DW §6.2 water-manager default profiles | E3.4 (EC: constructor identity, part S §S6) |
| DW §6.3 `cWaterInfoCoord` | E3.6 |
| DW §6.4 / §7.3 / §8.5 / §11.3 / §13.3 Next queries | E3.11 (superseded by later rounds; kept as history in EO) |
| DW §7.1 surf pass is class id 0x21 (factory) | E3.4 |
| DW §7.2 sampling rule, clamp vs fill (port bug) | E3.5 |
| DW §7.4 surf state readback | E3.7 |
| DW §8.1 normal paths agree | E3.5 |
| DW §8.2 NaN guard | E3.5 |
| DW §8.3 pass creation chain | E3.4 |
| DW §8.4 artifact state (honest) | E3.7 |
| DW §9 ambient `<Water>` wave-input fields (parser) | E3.6 |
| DW §9 Coverage question | E3.11 |
| DW §10 Round 4: energy is 100 % spawn | E3.7 |
| DW §11.1 grid channel distributions | E3.6 |
| DW §11.2 frozen-clock correction | E3.7, EC |
| DW §12 Round 6: warm-up clock fixed | E3.7 |
| DW §13.1 FFT constants are the shipped ones | E3.6 |
| DW §13.2 `cWaterInfoCoord` equivalence | E3.6 |
| DW §14.1 pass descriptor block, binder family, `.xtext` | E3.4, EC |
| DW §14.2 gradient-mip suspect | E3.6, EC (falsified by §15.1) |
| DW §15.1 both games build the mip chain | E3.6 |
| DW §15.2 / §16 Gate status / §17.3 / §22.3 / §23.3 / §24.3 / §30-§32 Gates (in flight) | E3.10 (only final results kept) |
| DW §15.3, §16, §17.1, §17.2 Anno 117 band contract/spec | E3.12 |
| DW §18.1 surf CS faithful port | E3.5 |
| DW §18.2 117 band blend implemented (`OceanBlend117`) | E3.12 |
| DW §18.3 "is 1800 finished?" | E3.11 |
| DW §19 order ruling + 1800 completion checklist | E3.11 |
| DW §20 gate 1 result | E3.10 |
| DW §21 patch cascade / band fades | E3.8 |
| DW §22.1 cascade measurement-derived | E3.8 (sizes already in part A, A10 / A2.1 #16) |
| DW §22.2 gate 4 list | E3.10 |
| DW §23.1 vertex displacement path | E3.8 |
| DW §23.2 omission-baseline pass | E3.10 |
| DW §24.1-§24.2 / §26 1/16 s step period | E3.7, EC (falsified by §27) |
| DW §25 gate 2 result | E3.10 |
| DW §27 CORRECTION: one step per frame | E3.7 |
| DW §28 pixel-side FFT consumers; sampler defect | E3.8 |
| DW §29 visible artifact = coastal bands | E3.9 |
| DW §30 consolidated status | E3.11 |
| DW §31 why no steady-state reference (RenderDoc dead) | E3.9 |
| DW §32 wind-direction hypothesis closed | E3.9 |
| DW §33 inland population inventory | E3.10, EC (189 → 4, §44.2) |
| DW §34 coast/beach spawn saturates; FFT displacement 0.5 m | E3.9 |
| DW §35 surf state picture: thin ring | E3.9 |
| DW §36 ring → banded annulus | E3.9 |
| DW §37.1 omission-baseline dry run | E3.10 |
| DW §37.2 / §38 exposure-clamp side effect and fix | E3.10 |
| DW §39 waterfall shading review | E3.10 (waterfall data/engine: part C §C9-C12) |
| DW §40 gate 4 result | E3.10 |
| DW §41 frame diffs consolidated | E3.9 |
| DW §42, §42.1, §42.2 terrain node seams from below | E3.13 (terrain, not water — belongs to the terrain group) |
| DW §42.3 `--dump-props` literal gate | E3.10 |
| DW §42.4 partial inland inventory | E3.10 |
| DW §42.5 / §42.6 wave and spectrum population checks | E3.10 |
| DW §43 final state of session | E3.11 |
| DW §44.1 omission pass done | E3.10 |
| DW §44.2 correction 4 islands not 189 | E3.10, EC |
| DW §44.3 uncoded 1800 omissions fixed | E3.10 |
| DW §45 all four 1800 gates PASS | E3.10 |
| DW §46, §46.1-§46.3 Anno 117 phase | E3.12 (Anno 117) |
| WR (WAVES-RESULT-2026-11-24) §The four complaints | E3.1 |
| WR §What was verified against shipped code | E3.6, E3.8 |
| WR §All-island gates | E3.10 |
| WR §The one open question | E3.9, EO |
| WR §Build | E3.10 |
| WA (island/WATER-AUDIT.md, 2026-11-07) header / scope | E4.1 |
| WA §0 Findings | E4.1 |
| WA §1 Ambient documents (+ deep, shallow, ViewDepth tables) | E4.2 (region values also D1) |
| WA §2 Island water payload | E4.9 (compacted) |
| WA §3 Islands with placed water splines | E4.10 (compacted) |
| WA §4 Waterfall placements | E4.11 (compacted); waterfall data also C9 |
| WA §5 What the renderer draws | E4.3 (historical, 2026-11-07; superseded by C15, C16, E4.8) |
| WA §6 Reproduce | E4.3 |
| RA (water/ANNO1800-WATER-READER-AUDIT-2026-11-25.md) header, How it was measured | E4.4 |
| RA Summary | E4.4 |
| RA §1 Island water objects, Bug 1, Silent shapes | E4.5 |
| RA §1b BezierPath for every object kind | E4.5 |
| RA §2 Water grids | E4.6 (layout also D2) |
| RA §3 Waterfall effects (.cfg, .rdp, loader bugs) | E4.7 (engine path C10/C11) |
| RA §4 Ambient `<Water>` block, Bug 2 | E4.6 (XML→GPU also D4) |
| RA §5 Engine water textures | E4.6 (engine readers also R) |
| RA §6 Loader | E4.6 |
| RA Gaps left open | EO |
| IG (water/ANNO1800-INLAND-GATE-2026-11-25.md) gate summary, read by session | E4.8 (pass itself C15) |
| IG Follow-up: two null flow maps | E4.8 |
| IG Measured lakes/rivers against ground | E4.8 |
| IG Engine strip against ground | E4.8 |
| IG Gate 2 (shipped inland + SSR chain, 2026-11-26) | E4.8 (SSR chain C16) |
| WC (WATER-COMPLETENESS, 2026-11-10) §1 every place the viewer touches water | E5.1 |
| WC §2 twenty engine textures | D7.1 (counts), E5.1 (row list), corrected in EC |
| WC §3 missing passes | A3/A7 (chain), E5.1 |
| WC §4 missing features | D7.3, E5.1 |
| WC §5 data never used | E5.1 |
| WC §6 order of work | D8, E5.1 (historical) |
| XR (WATER-CROSS-REFERENCE, 2026-11-11) header / sources / layer legend | E5.2 |
| XR §0 answer in one page | D7.3 (counts), E5.2 |
| XR §1 pass engine vs viewer | A3.2, E5.2 |
| XR §2 groups A–K (62 rows) | D7.3 (summary), E5.3 (evidence lines per row) |
| XR §3.1–3.3 hardcoded numbers | E5.4 |
| XR §4.1 `<Water>` field names | E5.5 |
| XR §4.2 gamma-encoded colours | E5.5 |
| XR §4.3 nightFactor | E5.5 |
| XR §4.4 painted foam not bound | E5.5, D7.2 |
| XR §4.5 cUVScale/cUVOffset not per-patch | A4.3, E5.5 |
| XR §4.6 cWaterShadow absent | E5.5 |
| XR §4.7 FFT not wired to | E5.5 |
| XR §4.8 stale claims | EC |
| XR §5 reproduction | E5.6 |
| XR §6 ranked fix list | E5.6 |
| XR §7 unknowns | EO |
| DW (DELIVERY-WATER-2026-11-10, verified 2026-11-13) scope / classes / snapshot | E5.7 |
| DW §1 headline | D7.1, E5.7 |
| DW §2 chain rows 1–21 | D7.1 (one-liners), E5.8 |
| DW §3 where each disappears | D7.1 |
| DW §4.1–4.4 defects | D7.2, E5.9 |
| DW §5 loader gaps | D3.2, E5.10 |
| DW §6 Anno 117 | E5.11 (Anno 117, compact) |
| DW §7 ranked fix list | E5.12 |
| DW §8 corrections | EC |
| DW §9 unknowns | EO |
| DW §10 re-verify | E5.12 |
| DW §11 corrections 2026-11-13 (waterfalls) | E5.8 row 21, EC, C12 |
| CT (ANNO1800-WATER-CONSTANTS-TRACE, 2026-11-08, update 2026-11-24) header / update note | E6.1 |
| CT §1 simulation object | A4.3 (values), E6.1 |
| CT §2 `cbOceanFFT` | A4.3, E6.1 |
| CT §3 `cbHeightMapInit` | A4.3, E6.1 |
| CT §4 `cbOceanFFTPerCall` | A4.3, E6.1 |
| CT §4b refresh from water manager, `cbWater` | A4.3/D4, E6.1 |
| CT §5 not established | E6.1, EO |
| AC (WATER-AMBIENT-CENSUS-2026-11-24) §1 shape | D1, E6.2 |
| AC §2 the 11 fields | D1/D4, E6.2 |
| AC §3 older water model | E6.2 |
| AC §4 does / does not settle | E6.2 |
| AC §5 reproduction | E6.2 |
| AM (WATER-ASSET-MAP-2026-11-24) §1 what ships | D3, E6.3 |
| AM §2 engine readers string → site → callee | R, E6.3 |
| AM §2a the three loader functions | R, E6.3 |
| AM §3 "engine keeps all the math" | E6.3 |
| AM §4 still missing | E6.3, EO |
| AM §5 reproduction | E6.3 |
| WP (ANNO1800-WATER-WEATHER-PLAN, 2026-11-07/08) §1 what exists | E7.1 |
| WP §1b step 1 status | E7.2 |
| WP §1b.1 population measurement | D3, E7.2 |
| WP §1b factory / water object | C10/C1 (inland), E7.3 |
| WP §1b.3 consumer: page lists | E7.4 |
| WP §1b.4 UNKNOWN who fills the lists | E7.4, EO |
| WP §1b.2 table writer | E7.5 |
| WP §1b texture build `WATER_INFO_UPDATE` | D2, E7.5 |
| WP §2 order of work, step 2 chain (object, consumer, body, vertex format, registry, producers, opcodes, binder, search log) | E7.6 |
| WP §2 steps 3-7 | E7.7 |
| WS (WATER-STENCIL-2026-11-14) header | E8 |
| WS §1.1 depth copy | E8.1 |
| WS §1.2 two state blocks | E8.2 |
| WS §1.3 river clear-depth pass | E8.2 |
| WS §1.4 decal test | E8.3 |
| WS §1.5 stencil clear | E8.3 |
| WS §1.6 Anno 117 haze | E8.5 |
| WS §2 omission line | E8.3 |
| WS §3.1-§3.5 verification | E8.4 |
| WS §4 still open | EO |

### E1. The engine water pass — build-sheet residue (ENGINE-WATER 2026-11-14, ENGINE-WATER-IMPL 2026-11-07)

Anno 1800 only. Parts A3-A7 hold the chain (merged from OCEAN, which superseded both sources). This section keeps
only what those parts do not already carry. EI is the oldest water source (2026-11-07); where A disagrees, A is
newer and wins (rows in EC).

#### E1.0 Line-number conventions of EI

Shader lines in EI are the extracted `%TEMP%\opencode\shaders-src\data\shaders\...` copies; `renderer.c:NNNNN`
(also `renderer.c:nnnnn`, `renderer.c:2723xx`) = `%TEMP%\opencode\annore\corpus\renderer.c`; `dump:NNNN`
(`dump:nnnn`) = `docs\anno1800\reference\testings\RD3D-SHADOW-WATER-DECOMPILED.txt`; `d_<addr>.c:N` = per-function
decompile files. Corpus files: `corpus\named.c`, `corpus\renderer.c`. EI claimed to add the build sheet over
`docs\anno1800\engine\ENGINE-WATER.md` and to correct six of its statements (EC).

#### E1.1 How the shader files were obtained (EW §0, CONFIRMED by byte counts)

`SequenceCore --find <game> "shaders/fx/water"` (6 files) and `--extract` per file; `--find` is `Program.cs:354-368`,
`--extract` is `Program.cs:333-353`. `water_ocean.fx` = 57,960 B and **1,401 lines**, `functions_water.fxh`
16,693 B, `constants_water.fxh` 2,775 B; `RdaConsole.exe extract` returns the same bytes
(`tools\projects\R\\README.md`); extracted files go to `%TEMP%`, never the repo
(`docs\anno1800\reference\testings\README.md`). EW also confirmed the `cSkyRenderTarget` note in
`docs\anno1800\process\SEQUENCE-FIRST.md` with the producer address. EFormat id table source:
`docs\anno1800\reference\testings\RD3D-TARGETS.md:158-185`; engine pass-IO names come from `DefineAllRenderPassIO`.
`cReflectionColorMap`/`cReflectionDepthMap` are the two slices of `watermgr+0xc8` (`watermgr+0xc8+0x08`, `+0xc8+0x48`,
bound in `FUN_141d1a460`). `WaterInfos`/`WaterFlow` = `2 × int16` per cell, `-1 0` over open water
(`docs\anno1800\reference\testings\APPDATA-FINDINGS.md:65,74-75`); the island grid is half the terrain grid; the
viewer's `Terrain.cs:289-290` gives `GridWorldX` (island, not session), so `cWaterInfoCoord = 1/session size`
(A13.5). Physical-wave thread groups: dispatch `(settings+0xf8 + 7) >> 3` (`RD3D-SHADOW-WATER.md:674`) → 8, **INFERRED**.
Surface rules quoted by EW §7: `fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)` (`water_ocean.fx:346-347`);
`output.a = 1` (`water_ocean.fx:692`) — opaque write, transparency baked by the `lerp` at `:689`.

#### E1.2 Resource list residue (EI §1, §2.1; 2026-11-07)

Shipped static inputs named on EI's one-page diagram: `waves_small_xz.dds`, `waves_small_y.dds`, `foam01.psd`,
`caustics.dds` under `data/graphics/effects/water/`. Engine binds by name (`FUN_141ec2550`, `d_141ec2550.c:62-92`):

| shader name | decl | source / proof |
|---|---|---|
| `cWaterInfoMap` | `constants.fxh:291` | `functions_water.fxh:47-51` |
| `cWaterFlowMap` | `constants_water.fxh:74` | `functions_water.fxh:56-62` |
| `cUnderwaterHeightMap` | `constants_water.fxh:75` | r height, g chunk mask, b blurred mask, `water_ocean.fx:117-120` |
| `cPerlinNoiseTex` | `constants_water.fxh:79` | `.w` height, `.xy` gradient, `water_ocean.fx:140-143`, `:261-264` |
| `cLargeWaveDisplacementMap` | `constants.fxh:296` | written by `OceanFFTWrapUp` `water_ocean.fx:1211` |
| `cLargeWaveGradientMap` | `constants.fxh:298` | `FFT_GradientsTex1`, `water_ocean.fx:931` (`FFT_GradientsTex0/1` the pair) |
| `cWaterFoamMap` | `constants.fxh:299` | `FUN_141ec3510`: `FUN_140051850(...,L"data/graphics/effects/water/foam01.psd")` then `FUN_14004f950(...,"cWaterFoamMap")` (`0x14004f950`) |
| `cReflectionColorMap` | `constants_water.fxh:76` | RTT 5, descriptor `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4463-4471` |
| `cColorBufferCopy` / `cDepthBufferCopy` | `constants.fxh:301-302` | `water_ocean.fx:488,686` / `water_ocean.fx:469,478,485` |
| `cNoiseTex2` | `constants.fxh:312`, `register(t7)` | `water_ocean.fx:382` |
| `cCloudBoxSparse`/`Dense`, `cSkyBoxNight` | `constants.fxh:287-289` | `functions_sky.fxh:72-73`, `functions_sky.fxh:84` |
| `cTerrainHeightTex` | `constants.fxh:318`, `register(t11)` | `SampleTerrainHeightMapEx` |
| `cPhysicalWavesMap0/1` | `constants.fxh:292-293` | `water_ocean.fx:318-319` |
| `cShadowMap` | `constants_shadow.fxh` t0 | `functions_shadow.fxh:58` |

The `WaterInfos` grid is `terrainGrid/2` square (A13.5). EI listed the small-wave volumes as **R16G16_FLOAT /
R16_FLOAT**, `r16g16_float` / `r16_float` — superseded by BC6H_SF16 (A2.2 C2, EC). Ocean patch VB:
`float2 PositionOS : SV_Position` → one `R32G32_FLOAT` stream (`r32g32_float`), 8 B stride (`water_ocean.fx:50-53`).

#### E1.3 Buffers (EI §2.2)

- `"Fft512Temp(SB)"` name at `0x1451f63b0`; 3 MB = `*param_1 << 0x14` with `*param_1 = 3` (`d_141d157b0.c:123`), stride 4
  (`renderer.c:172392-172394`). CONFIRMED; superseded in naming by `OceanSim_Ht(SB)`/`OceanSim_Dxy(SB)` (A7.2).
- `FFT_WAVE_HEIGHTS0` / `FFT_WAVE_HEIGHTS1` (`fft_wave_heights1`) names at `0x1451f63c0`, `0x1451f6400`; `OceanSim_H0(SB)`,
  `OceanSim_Ht(SB)`, `OceanSim_Omega(SB)` ASCII table `0x1451f63d8..0x1451f6420` (`0x1451f6420` last).
- `OceanSimulator WaveHeightStagingTexture` × 5: `FUN_141d16800` descriptor dwords `0x00000012` (R16_FLOAT) and
  `0x00010001` (1×1, **INFERRED**), loop to 5 (`d_141d16800.c:26-58`).
- `FFT_GradientsTex0/1` and three `FFT_LargeWaveDisplacement%d` share a descriptor `uStack_188 = 0x1b`,
  `uStack_184 = 0x200`, then `FUN_141ebdc40(DAT_1462bc750,&puStack_c8,&puStack_88,0)` (`d_141d157b0.c:369-398`); the
  three-instance loop `d_141d157b0.c:400-428`.

#### E1.4 Constant table residue (EI §3; values superseded where A2.1 #14 lists captured values)

- `cbWater` (`constants_water.fxh:16-24`): `cWaterCausticsOffset` unused (only the commented `ComputeCaustics`,
  `functions_water.fxh:181`, `computecaustics`); `cWaterColorDeep` = `<Water><WaterColorDeep>` (`moderate_01.xml:84-87`,
  0.054902/0.160784/0.270588); `cWaterColorShallow` = `<Water><WaterColorShallow>` (`moderate_01.xml:88-91`, 0/0.77/0.82);
  64-byte block, 56 B of fields.
- `cbOceanFFT` (EI 2026-11-07): one **0x9c**-byte block from pass `+0x88`, `dump:3989-3990`. EI said `cPerlinAmplitude`/
  `cPerlinOctave` NOT FOUND: the pass reads only identity defaults at `0x145e64e90..0x145e64ecc` (`dump:3824-3901`,
  `DAT_145e64e9x/ax/bx` 0.0 or 1.0); values at `0x145e64ed0..` (`0x145e64ed0`) unreferenced. `cUVScale`/`cUVOffset` at
  `+0x88`/`+0x108/+0x10c` (`dump:3807`, `dump:3903-3904`); `cWaveTime` `+0x110` (`dump:3905-3908`); matrix
  `+0x118..0x120` (`dump:3966-3969`). **Superseded**: all built-ins captured (A2.1 #14; E2.2).
  `cWaterInfoDebugMode` 0 unless `ENABLE_TOOL_DEBUG_SHADERS`.
- `cbHeightMapInit` (`FUN_141d18260`, `dump:2980-2985`, `dump:2981` = amplitude `× DAT_14550d410`): `sim+0x00` =
  `0x45800000` 4096; `sim+0x4c` × 1e-8 = `0x3eb33333` 0.35 (code literal); `sim+0x50` = `0x44610000` 900; `sim+0x54` =
  `0x3e99999a` 0.3; `sim+0x58` = `0x447a0000` 1000; `sim+0x5c` × 10 = `0xd`. Literals handed in by
  `FUN_141ec2550:37-58`. `dat_14550d410` = 1e-08 (u32 `0x322bcc77`). See A4.4 for the newer reading (ambient values
  arrive via `WATER_SET_DESC_FFT`; EC).
- `cbPerFrame` b0 (`constants.fxh:168-173`): `cAbsorption` `<Water><Absorption>` 3.5 (`moderate_01.xml:82`),
  `cCausticsIntensity` 1.0, `cWaterLightDepth` 10.0, `cWaterViewDepth` `<Water><ViewDepth>` 12.0 (`constants.fxh:173`);
  `cWaterQuality` `:205`; `cTimeOfDay` (`ctimeofday`) used by the sky cube; `cMtxSkyRotDay/Night` (`cmtxskyrotday/night`).
- `cbCamera` b1 (`constants.fxh:212-236`): sky dome at `cProjDesc.y - 3.0` (`sky.fx:90`), `cMtxViewProjUnmirrored` (`:235`).
- `cbScattering` b2 (`constants_scattering.fxh:18-33`): `cScatteringZenithColor`, `…HorizonColor`,
  `cScatteringHorizonFalloff`, `cScatteringSunColor`, `cScatteringSunFalloff`, `cScatteringSunCosOuterAngle`,
  `cScatteringSunFactor`, `cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor`, `cScatteringIntensity`,
  `cScatteringDistanceFalloff`, `cScatteringStart`, `cScatteringFactor`; fed from `<Atmosphere>` (`ENGINE-ATMOSPHERE.md`).
- `cbFFTPerCall` (`constants_water.fxh:53-60`): written in `FUN_141d14860` (`renderer.c:172299-172303`) from the table at
  `renderer.c:172421-172451`; phase step quoted as −1.5708·2⁻ⁿ (π/2 = 1.5708). Its column labels are wrong (EC; A7.4).
- Engine literals (EI §3.8): `DAT_14550d700` 0.5 neighbour step (`renderer.c:462890-462903`), `DAT_14550dbec` 4.0 LOD factor
  (`renderer.c:463049-463084`), `DAT_14550d84c`/`dbe8`/`da44` 0.999/3.999/1.999 hysteresis (`renderer.c:462912-462919`).
  Patch entries `{x, y, size, level}` at `renderer.c:462840-463112`. Perlin↔FFT blend band `PATCH_BLEND_BEGIN/END = 35/320` (`water_ocean.fx:135-136`); `cGridLen` only enters as `cGridLen * 0.45` in the Jacobian (`water_ocean.fx:883-884`, `:923-924`). EI step 1: `cDepthBufferCopy` as `R32_Float` to match the viewer's depth.

#### E1.5 Sampling order residue (EI §4)

VS: `cMtxOceanLocal/World` (`cmtxoceanlocal/world`) place the patch; 5 `GetWaterInfos` taps (centre ±25 units);
`GetFFTWaveDisplacement` samples the 3D maps at `float3(uvCoords, cWaveTime)` (`x,z` from XZ ×0.8, y ×0.8), blended
`wavesSmall*(1-0.7·depth) + wavesLarge·depth`. PS first touch: gradients `:248-249`, perlin, `cNoiseTex3D`, phys
waves `water_ocean.fx:318-319`, ripple bump, sky cube `water_ocean.fx:366`, sky boxes `water_ocean.fx:369-371`, noise2
`water_ocean.fx:382`, reflection depth/colour, shadow, depth copy ×3 (`water_ocean.fx:469,478,485`), colour copy, caustics
3×3, foam, painted foam, coast fade (`water_ocean.fx:488,686`). Polluted-water lerps `water_ocean.fx:443-445`; shading
normal y = `cTexelLengthX2` (`water_ocean.fx:282`); foam channel names undocumented (`water_ocean.fx:654`).

#### E1.6 Pass order residue (EI §5)

Pass 0x10 bind block (`dump:3144-3312`): `SetSRV(this+0x28, *(watermgr+0xc8 + 0x08), 0)` reflection colour, `+0x30`
depth, weather volume `+0x18`, `+0x20`, `watermgr+0x98`; cbuffers at `watermgr+0x4670`/`+0x4678`; then
`FUN_141d1aa10` tech 0 then 1. Wave-name wrapper map at `watermgr+0x38..+0x70` (`"cSmallWaveDisplacementMapXZ"` at `+0x50`).
Wave-heights chain drawn by `FUN_141d1cbe0` with technique 0 of `water_effects.fx` (`DAT_1462bc658+0x38`).

#### E1.7 FFT CPU/GPU split (EI §6, 2026-11-07)

Dispatches: `(...)(plVar5,0x10,0x10,1)` wrap-up (`dump:2906`); init/spectrum `0x20×0x20`; gradients technique
`(param_2 ^ 1) + 2`. Small-wave maps loaded in `FUN_141d16800` (`FUN_141d16800:61-80`; `+0x170`/`+0x178`) and bound by
`FUN_141ec7e00` (`0x141ec7e00`, `renderer.c:463148-463154`). CPU FFT `FUN_141d16f00` (`d_141d16f00.c:24-116`): 48 slices,
phase `2π·s/48` (`2π·slice/48`), six `FUN_141d15260` stages, butterfly `FUN_141d14d00` (`fun_141d14d00`, `0x141d14d00`)
with `DAT_14550d79c` (`0x14550d79c`) = 0.70710677 twiddles. Wrap-up writes `float4(dx,dy,dz,1)`. DDS header caps2
`0x200000` (VOLUME). EI's "payload decode UNKNOWN" superseded by BC6H_SF16 (A2.2 C2).
Compute scratch `"fft512temp(sb)"` = 3 × 512² uint (`ADDRESS_OFFSET_DX/DY` element offsets).

#### E1.8 Reflection and sky cube residue (EI §7-§8)

Reflection colour = backbuffer × `*(float*)(DAT_1462bc5e8+0xf0)` (read `RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4463`),
3 mips, `0x1b`, flags 8 — scale value superseded: full resolution (A2.2 C9). Sky cube descriptor
`RD3D-RTT-DEFINITIONS-DECOMPILED.txt:4246-4268`; `psSkyCubeMap` `sky.fx:97-101`, `ComputeSkyAndSunColor` `sky.fx:48-55`,
`ComputeSkyColor` `functions_scattering.fxh:49-52` → helper `functions_scattering.fxh:9-52`; `vsSkyCubeMap` uses
`cMtxSkyCubeFace` (`cmtxskycubeface`, `sky.fx:88`). LOD `roughness*4` clamps to mip 2 (A5.4).

#### E1.9 Viewer state and DX12 checklist (EI §9-§10, historical 2026-11-07; all superseded by A17/A10/A9)

Then: `AmbientSettings.cs:33` deep colour (written as pixel colour), `AmbientSettings.cs:34` shallow (parsed, unused),
`AmbientSettings.cs:35` ViewDepth, `AmbientSettings.cs:36` Absorption; flat quad `Dx12Viewer.cs:974-988` with a 12-byte
stream (`Dx12Viewer.cs:826-829`); depth `D32_Float` `Dx12Viewer.cs:819`; plane margin `Water.cs:69-78`. EI said
`<WaveAmplitude>`/`<WaveChoppiness>`/`<WaveSize>`/`<WindDamping>`/`<WaveSeed>` were "not needed" (code literals) —
superseded (EC). Checklist: colour/depth copies; LDR ×4 or RGBA16F main target; `cbWater`; info/flow textures; sky
cube; planar reflection; small waves (shipped or generated); large-wave + gradients compute; quadtree patches;
verbatim surface port; omissions printed with neutral values.

#### E1.10 EI §11 UNKNOWN list — current state

| # | EI item (2026-11-07) | state now |
|---|---|---|
| 1 | small-wave DDS payload | CLOSED: BC6H_SF16 (A2.2 C2; E2.3) |
| 2 | reflection scale `DAT_1462bc5e8+0xf0` (EI proposed 0.5) | CLOSED: full res (A2.2 C9) |
| 3 | patch tessellation (EI proposed 32×32) | CLOSED: 129×129 VB (A10) |
| 4 | `cbOceanFFT` field values | CLOSED by capture (A2.1 #14) |
| 5 | six sky-cube face matrices `this+0x80..0xbc` | see A5.4 |
| 6 | `cWaterQuality` | captured 1.0 (A19 #7) |
| 7 | `WaterInfos` int16 → channels | CLOSED: byte reinterpretation (A13.6) |
| 8 | foam channel authorship | open, keep shader arithmetic |
| 9 | `OceanWaveHeights*` chain consumer (`water_ocean.fx:963-1027`) | engine-level consumer named (A9, line "No consumer…") |

### E2. FFT port contract and resource map (WATER-FFT-PORT 2026-11-12, WATER-FFT-RESOURCES 2026-11-12)

Anno 1800. A7 carries the engine chain; A9 the viewer audit. Residue here.

#### E2.1 Passes and shipped technique order (FP §1)

7 compute + 4 full-screen render passes + the surface. Machine-read 2026-11-11 with
`ISLAND_SHIPPED_PSO="water_ocean;*;0;C4u_C4c_C4c"`: `WaterFFT_TriStrip[vsWaterFFT/psWaterFFT]`,
`WaterFFT_TriList[vsWaterFFT/psWaterFFT]`, `OceanGradients[/]`, `OceanGradients2[/]`,
`OceanWaveHeightsDownsample[vsOceanWaveHeights/psOceanWaveHeightsDownsample]`,
`OceanWaveHeightsBlur_1[vsOceanWaveHeights/psOceanWaveHeightsBlur]`,
`OceanWaveHeightsBlur_2[vsOceanWaveHeights/psOceanWaveHeightsBlur]`, `InitWaveHeightMap[/]`, `UpdateWaveSpectrumCS[/]`,
`FftCS1[/]`, `FftCS2[/]`, `OceanFFTWrapUp[/]` (render shaders `psOceanWaveHeights*`; `waterfft_*`).

#### E2.2 `cbOceanFFT` printed per run (FP §2, `constants_water.fxh:27+`)

On `colony01_dggj_11`: amplitude 0.000000005 (`<WaveAmplitude>` 0.5 × 1e-8), seed 130, choppy 1.4, wind 850, perlin
amplitude (35,39,46), octave (0.45,0.23,1.09), gradient (2,2.2,2.6), size 2.6, texelLengthX2 16, uvScale 0.0625,
uvOffset 0.000977 (1/1024), gridLen 0.125, displacementScale 0.003906. FP labels the preset sources PROVEN:
`<Water><WaveAmplitude>` → `+0x4c`, `<Water><WaveSize>` → `+0x50` (850/800), `<Water><WindDamping>` → `+0x54`,
`<Water><WaveSeed>` → `+0x5c` (×10), `<Water><WaveChoppiness>` → `cChoppyScale`. (Agrees with A4.4/A2.1 #13; conflicts
with EI, EC.)

#### E2.3 Shipped formats; decoder gap closed (FP §3-§4)

foam `foam01_0.dds` BC7 512² 10 mips; noise2 BC7 128²; underwater heightmap BC7 512²; caustics DXT5 256²; perlin
A16B16G16R16F (D3DFMT 113, 64×64, 7 levels, 43,816 B); noise3d R8 64³ (7 levels, 299,721 B); waves_small BC6H volume
512×512×48 (12,583,060 B). 2026-11-11: `RawDds` carries `dwDepth`, `UploadRawDdsTexture` (`uploadrawddstexture`)
dispatches volumes to `UploadRawDdsVolume`; `ReportWaterInputs` prints `5/5 parse`. Determinism: two runs differ only on
plants, 9,185 of 230,400 pixels; `--scene-time 1000 --no-props` bit-identical. Sources: `OceanSim_SetDescFFT 0x141c65b50`,
`Ocean_UpdateConstantBuffers 0x141daaf70`, `Ocean_CompileShaders 0x141daa620`, `Ocean_AdvanceWaveTime 0x141daa5b0`,
`anno-editor-trunk/tools/analysis/frame-features.md` §FFT.

#### E2.4 Order and milestones (FP §5)

Step 0 (2026-11-11): BC6H volumes bound at t42/t43 (`WaterPass.WaveXZSrvSlot` / `WaveYSrvSlot`) and sampled with the
`csOceanGradients` rule (`water_ocean.fx:856-891`); phase 0.0 vs 0.3 changed **52,830 of 230,400** pixels (max delta
268). Step 3: `Dx12Viewer.ShippedOceanFft.cs`, `CreateShippedOceanFft`, `5/5 compute pipeline(s) create`. Step 4
(2026-11-11/12): 29 dispatches per frame; `ISLAND_WATER_FFT_READBACK=1` readback: H(t) min -6.34 max 22.88, non-zero
523,106/524,288; radix 6 max 101.25, 524,282/524,288; gradient L0 262,136/262,144. A/B 33,482 of 230,400 pixels;
`frame.oceanfft` 16-20 ms; `--debug-device` only `d3d12:989`. Remaining omission then: `cWindDirection`.

#### E2.5 How FR was read (FR §0-§1, 2026-11-12)

Labels: verified = HLSL + compiled artifact agree; observed = one source. Artifact `…_03d0bb85fb871514592db48a7259a601.fxo`;
index `%TEMP%\IslandEditor\fxo-index-4578C4338E4D8A81D2437CD62A159839.tsv` (192 variants, 96 with `DIRECTX12=`, chosen by
`FxoFamily.Find(["DIRECTX12="])`); parser `FxoDocument.Read` → `Techniques[i].Parameters[j].Ranges`, `Passes[0].Bindings`,
`DxbcShader.ReadBindings`; loads `IslandEditor.Formats.dll`, no device. Sources:
`reference/shaders/1800/data/shaders/include/constants_water.fxh`, `.../constants.fxh`, `.../functions_water.fxh`.
Log printer `Dx12Viewer.ShippedOceanFft.cs:112` prints `range.Type` (`D3D12_DESCRIPTOR_RANGE_TYPE` 0 SRV/1 UAV/2 CBV/3
SAMPLER) as "table"/"root", not `D3D12_ROOT_PARAMETER_TYPE`; grouping from `FxoRootParameter.RangeCount`; `ShippedPipelines.RootSignature`
(`ShippedPipelines.cs:121-138`) maps correctly (`RootDescriptorTable1`, `RootConstants`, `RootDescriptor1`). Table ranges carry
`BaseRegister` and pass items (`ConstantsSRV`/`ConstantsUAV`) a `ShaderRegister`; root descriptors carry no register.
Space 1 = global table (`constants.fxh:340`). `cSrcData`/`cDstData` (`constants_water.fxh:88`, `constants_water.fxh:89`)
are `root_descriptor12`. Defines include `FFT_MAP_SIZE=512.000000`, `FFT_MAP_SIZE_DIV=256.000000`,
`PATCH_BLEND_BEGIN=35.000000`, `PATCH_BLEND_END=320.000000`.

#### E2.6 Root-parameter residue (FR §2)

`InitWaveHeightMap` p0 global table reads only `cbPerFrame` (`constants.fxh:78`, `cWindDirection` `constants.fxh:109`,
offsets `constants.fxh:78,109`); p3 `cDstOmega` (`constants_water.fxh:87`). The surface pixel `cbPerContext` is
`constants.fxh:241`, b1. `.fxo` items carry no stage; stage from `ResourceStates` or RDEF. `cbOceanFFT` has no
`register()`: b0 in compute, b2 in graphics. `p0..p2` / `p0..p3` are the per-technique groupings.

#### E2.7 Target residue (FR §3)

T1 H(0) = 2 × f16 per uint (`PackFloat16_2`/`UnpackFloat16_2`); T2 Ω written to index 264,187 (`water_ocean.fx:1055`);
T4 `DXGI_FORMAT_R16G16B16A16_FLOAT`; T5/T6 consumers `water_ocean.fx:248-249` (`SampleBias`); T7 `cWaveHeightsFFT` R16F, no
consumer at surface level. Format cite `ENGINE-WATER.md:200`; doc cites `ENGINE-WATER-IMPL.md:106-111`,
`ENGINE-WATER-IMPL.md:629-634`, `ENGINE-WATER-IMPL.md:371-379` (group counts, doc not re-read). Radix scratch `scratchB`
vs `scratchA` binding defect (E2.10). Spectrum offsets `water_ocean.fx:1083-1125` (`ADDRESS_OFFSET_DX/DY` at :1122-1123). Radix guards `if (thread_id.x >= cThreadCount)` at :1132 / :1168; techniques :1361-1391; largest guarded thread tid = 98,303 reads/writes element 786,431. Three `FFT_LargeWaveDisplacement%d` per `ENGINE-WATER-IMPL.md:110-111` (per-cascade, engine-set aliasing). `RangeType` = `D3D12_DESCRIPTOR_RANGE_TYPE` in the FR tables.

#### E2.8 Constant-buffer registers (FR §5)

Layouts in A7.5. `cWaterInfoDebugMode` at +68, `constants_water.fxh:41`; `OceanGradients(2)` read `cGridLen@60`.

#### E2.9 FR §6 unknowns, current state

1 allocation sizes: H(0)/Ω `0x102810` B = 264,708 elements, scratch `0x300000` (A7.2) — heap still unread. 2 zeroing of T1:
not established. 3 which of Ht/Dxy is stage 1's source: dispatch site not located. 4 `cPStride` RESOLVED (`csRadix008A_1:1146`).
5 group count 768 derived, `Dispatch(...)` call site not located. 6 `cLargeWaveDisplacementMap` vs `cFFTLargeWavesStaging`
aliasing: engine-set. 7 mip count T4-T6: see A8.0. 8 `EFormat 0x1b` not re-read (FR). 9 global-table descriptors other
than `cWindDirection` unread. 10 T7 consumer (A9).

#### E2.10 Radix table, readback, gate (FR §8, 2026-11-12)

Records start at `+0xd8`; `[+0xd0] = 3`, `[+0xd4]` = 98,304 (`[+0xd4]`); sixth record's `+0x7c` unwritten. Name literals at
`0x141d15d..` (`0x141d15d`). Readback (`moderate_l_01`, `--scene-time 100`): H(0) -12.97…18.47, 523,198/529,410; Ω 0…23.34,
262,143/264,188; H(t) before the fix 0/524,288, after -6.34…22.88, 523,106; stages 1-6: -22.88…22.88 (523,250), -23.05…23.05
(523,259), -34.47…34.47 (523,256), -34.56…34.56 (524,285), -35.47…35.47 (523,917), -101.0…101.25 (524,282).
Cause: spectrum `cDstData` resolved stage index 0 → `scratchB` while radix stage 1 read `scratchA`. A/B: 33,482 of
230,400 (14.5%, mean 2.5, max 66). Gate: 301/301 PASS, `IslandViewer.dll` SHA-256 `C3B02B48…`, `8 compute pipeline(s)`,
`cPhaseBase -2.396845E-005`, regions data 137 / dlc01 18 / dlc03 33 / dlc06 27 / dlc12 18 / eoy21 12 / scenario02 14 /
scenario03 37 / scenario04 5; omissions `cWindDirection`, `OceanWaveHeights`, `cUVBase`; `water.fft.spectrum` gone.
Report `%TEMP%\opencode\water-fft-gate-301\report.csv`, `result.txt` = `TOTAL=301 FAILED=0 CHAIN=301`.
### E3. Wave pipeline decompilation ledger and result (2026-11-23/24)

Sources: **DW** = `docs/audit/DECOMP-WAVES-2026-11-23.md` (decompilation target ledger, rounds 1-51,
2026-11-23 20:12 → 2026-11-24 23:20, last updated 2026-11-24); **WR** = `docs/audit/WAVES-RESULT-2026-11-24.md`
(result summary; the interactive checklist it names is `docs/audit/WAVES-TEST-GUIDE-2026-11-24.md`). Game: Anno 1800
unless a line says **Anno 117**. Projects: `ghproj_anim` (Anno1800.exe), `ghproj_117`. DW is chronological; only the
final state of each question is kept here, and every superseded round is in EC.

#### E3.1 Why the ledger exists, and the outcome (DW §0, §0.1; WR)

The remaining ocean-wave errors were engine **code**, not data: the shipped files give the sea state; the wave field is
generated per frame (AGENTS.md class 9). Starting defect: the 1800 open sea showed a large oval/band of wave normals
and foam. A/B on one camera: `ISLAND_NO_WATER_SURF=1` removes it completely; `ISLAND_NO_WATER_FFT=1` and
`ISLAND_WATER_NO_GRADIENTS=1` leave it; it survives `--warmup 40` → the owner is the surf layer (physical-waves sim and
its 256 m window), not the FFT.

Final outcome (WR, 2026-11-24), per user complaint:

| complaint | finding | state |
|---|---|---|
| ocean waves wrong in the Old World | the surface shows the **surf layer's own coast bands**: the shipped coast/beach spawn deposits into an integrator that never damps a constant field, so bands accumulate as the phase sweeps; no transcription error in the chain | mechanism explained and measured; shipped cadence restored (one step per frame) |
| lakes | 6 lake splines on 6 islands all build; the real gap was inland water splines without `<WaterColor>`, skipped before → now drawn with the property serializer default `0xFF0A5596`, counted as `DEF-WATER-COLOUR` | fixed (WR says "189 of 301 islands" — **corrected to 4 islands** by DW §44.2, see E3.10 / EC) |
| waterfalls | night/boost shading (`DarkenAtNight`, `ColorBoost = pow(byte*0.07, 2.1)+1`, additive vs normal night forms) matches the shipped particle code; `ReceiveShadows`, `SoftParticles` read and printed as omissions | fixed to the shipped lines |
| regions, many islands | wave inputs = the island's own ambient `<Water>` for both games; 1800 FFT constants, scales, mip chain and `cWaterInfoCoord` grid verified; 117 band rule ported and tested (parked) | verified |

#### E3.2 The shipped contract and how each question was settled (DW §1.1, §1.2)

`data/shaders/fx/water_physical_waves.fx` (`cbWaterPhysicalWaves`):

| member | shipped line | meaning | disposition (2026-11-24) |
|---|---|---|---|
| `cSettings0.xy` | :27, :41 | window origin, world XZ | **capture only**: origins (1606.875, 1161.125), (1805.625, 2073.75) lie 125.7 m / 128.2 m ahead of the eye → viewer's measured fit 128 m (`PhysicalWavesPass` remark, `CentreAhead`); fill code not in the image |
| `cSettings0.zw` | :27, :41 | window size | capture: 2048 texels over 256 m (1800; RT names + origins on the 0.125 m grid); 1440 over 180 m (Anno 117); producer not in the image |
| `cSettings1.xy` | :28, :39 | whole-texel scroll offset | whole-texel by construction; viewer rounds `round((origin_new - origin_old)/texel)`; captured origins on the grid |
| `cSettings1.zw` | :28, :37 | reciprocal size (1/2048) | capture; no code path to attribute it |
| `borderSizePS` | :138 | `48 * cSettings1.z` (24-texel projection border) | shipped line copied |
| record cadence | — | — | **resolved by capture (E3.7): one dispatch / one event per frame** |

The fill writers of `cbWaterPhysicalWaves`, `cbHeightMapInit`, `cbOceanFFT` and `cWaterInfoCoord` lie in the
obfuscated region (`.xtext` / `.text1`, E3.4): values verified from the ambient fields + shipped constants, not from a
decompiled writer — `UNVERIFIABLE (obfuscated)` per docs/RULES.md #7.

`data/shaders/include/constants_water.fxh`: `cbWater.cWaterInfoCoord` (:26) = capture 12088 **exactly 1/2016**
(float `0x3A020821`); `cbOceanFFT` `cUVScale` (:35), `cGridLen` (:41), `cDisplacementScale` (:42), `cChoppyScale` (:40),
`cWaveTime` (:39), perlin set (:32-38); `cbHeightMapInit` `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`,
`cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed` (:60-68; units cm/s, GRAV_ACCEL 981 cm/s^2); `cbFFTPerCall`
`cThreadCount`, `cOStride`, `cIStride`, `cPStride`, `cPhaseBase` (:48-56; the viewer re-runs the shipped bytecode with
its own layout).

#### E3.3 Viewer state, leads, method (DW §2-§6 tooling)

- Viewer: `PhysicalWavesPass.cs` (2048^2 map, 256 m window, centre `CentreAhead` = 128 m ahead, origin snapped to the
  0.125 m texel, `cSettings1.xy` whole-texel, `cState.z/w` = displacement/UV scale); `OceanFftConstants.cs` (wind, seed
  x10, choppiness from the ambient `<Water>`; `WindDirection` NOT FOUND for 109 of 116 documents, printed);
  `Dx12Viewer.OceanFft.cs` (1800 runs the shipped FFT bytecode chain, 29 dispatches; Anno 117 the viewer's own 512^2 chain).
- String leads (raw scan, file offsets, leads only): Anno1800.exe `cbWaterPhysicalWaves` ascii 0x520d540;
  `water_physical_waves` utf16 0x520d590 (Anno117.exe 0x559c6b0); `cbOceanFFT` ascii 0x51f6300, 0x52001d8;
  `cbHeightMapInit` 0x51f62e0; `water_ocean` utf16 0x5200158 (117: 0x559d808); `ocean_simulation` 117 0x559c9a0;
  `PhysicalWaves` ascii 0x51e925d, 0x520c8e1, 0x520c8f9, 0x520d547 (117: 0x559c859, 0x559c919).
- Method: projects created 2026-11-23 (`ghproj_anim` from `tools/Anno1800.exe`, `ghproj_117`; logs
  `%TEMP%\opencode\annore\logs\import-{1800,117}.log`), imported **without auto-analysis** (52 s / 46 s; full analysis of
  the 1.3 GB `.text1` does not finish); `decomp <addr> --create` defines a function from `.pdata`. Session then ran on
  `tools/ghidra_12.2_PUBLIC` (retired 2026-11-24 for `tools/Ghidra_12.3-DEV_2026-11-24`, `tools/ANNO_GHIDRA_UPDATE.md`);
  driver `python tools/annore/ghidra_cli.py <cmd>` with `ANNO_PROJECT=ghproj_anim|ghproj_117`,
  `ANNO_PROGRAM=/Anno1800.exe|/Anno117.exe` (leading `/` required), `ANNO_JVM_MAX=6g`, `MAXMEM=12G`.
  Anno1800.exe imported 2026-11-23 20:12:30 (x86:LE:64, base unchanged). Project path `%TEMP%\opencodennore\ghproj_anim`;
  env `ANNO_GHIDRA_INSTALL_DIR=tools/Ghidra_12.3-DEV_2026-11-24` (then `ANNO_GHIDRA_INSTALL_DIR` pointed at a non-existent
  12.3), `GHIDRA_INSTALL_DIR`, `ANNO_PROJECT_ROOT`, `ANNO_GHIDRA_PYTHON` → PyGhidra 3.3.0 venv on Python 3.15.2 (installed
  offline from `Ghidra/Features/PyGhidra/pypkg/dist`), `JAVA_HOME`. Query order: `find` → `grep`/`xref` on names →
  `stores`/`callargs` → `const`/`fsearch` for literals (2016, 0.000496) → `emu` → `verify`.
  Local 1800 capture dumps: none on disk (only `anno117-water-captures`).

#### E3.4 The surf pass object (DW §6.1, §7.1, §8.3, §14.1) — CONFIRMED (decompiled)

- Factory `FUN_141c3dd70` (switch on class id). **Case 0x21** allocates `0x1e8` B, writes base vtable `0x145207908`,
  then **`0x145206678`**, stores `[+8] = &UNK_1451fa278`, constructs two 0x18-byte containers. Two callers, both
  wrappers: `FUN_141d1d0b0` (call `0x141d1d416`, size 0x3c7) and `FUN_141d378e0` (call `0x141d37db7`, size 0x523, with
  an inlined copy of the switch incl. case 0x21). Who calls them with 0x21 and how often: not answered statically.
- Vtable `0x145206678` (slot → target, `.pdata` size): 0 `FUN_141ec1df0` 0x5d destructor (frees 0x1e8); 8
  `FUN_141ec1e80` 0x8a debug quads at (10,10) and 394 px; 19 `FUN_141ec5850` release (zeroes `+0xe0..+0x130`); 20
  `FUN_141ec58c0` 0x585 binder; 23 `FUN_141ec1f10` 0x8d destructor of the auxiliary object (vtable `0x145207908`, 0x48 B);
  26 `FUN_141ec1fa0` 0x35c resolves `cUndiscoveredMask` (bytes `63 55 6e 64 69 73` at 0x141ec20xx); 42 `FUN_141ec24e0`
  0x6b accessor; 45 `FUN_141ec2550` 0x2a9 water/FFT binder (`FUN_141ec25e0` body) incl. `cWaterInfoMap`
  (`0x14520d3f0`), creates the 0x20220-byte object `FUN_141d157b0` (see EC: part S §S6 identifies it as the ocean FFT
  simulator at `watermgr+0x4680`).
- `FUN_141ec58c0` binds six names by string compare into `this+0xe8/0xf0/0xf8/0x100/0x108/0x110`, ready flag
  `this+0xe0` only when all six are non-null: +0xf0 `cPhysicalWavesMap` `0x14520e008`; +0xf8 `cWaterFlowMap`
  `0x1451f6c30`; +0x100 `cPhysWavesRT0` `0x14520e020`; +0x108 `cPhysWavesRT1` `0x14520df30`; `cDepthBuffer`
  `0x1451f6d38`; `cbWaterPhysicalWaves` `0x14520df40` at +0x110; the read map at +0xe8. Binder tail
  `FUN_141dac450(engine, effect)` is a name/parameter walk, not the fill.
- `FUN_141ec4c30` creates the two shader objects and adds the named constants `PHYSWAVES_THREAD_GROUPS_X` and `PHYSWAVES_THREAD_GROUPS_Y` **= 8 each**
  (`lStackX_8._0_4_ = 8; FUN_141e08cc0(...,&UNK_14520de78,&lStackX_8)`) → 8x8 groups; dispatch `ceil(map/8)`, viewer `Dispatch(256,256,1)` for
  2048 is right. `FUN_141ec4440` builds `RT_PHYSICAL_WAVES_NORMAL` (len 0x18), `RT_PHYSICAL_WAVES_0`,
  `RT_PHYSICAL_WAVES_1` (0x13) via `FUN_14004f460(dst, &UNK_14520def8, 0x18)`.
- No `cSettings0`/`cSettings1` string exists in the image: the per-frame fill writes the raw struct. `UNK_1451fa278`
  slot 1 `FUN_141def130` resolves eight names from `0x145202710` into `this+0x20..`; slot 9 `FUN_141de6020` resolves a
  family at `0x145201a00` (DW: "effect-binder vtable family"; part S §S5 identifies `0x1451fa278` as the **underwater
  builder** and `0x145202710` as `cUnderwaterTexDst` — EC). Remaining slots point into `.xtext` (`0x1456796d8`,
  `0x1456797f0`, `0x14567b910`, `0x14567b960`, `0x14567b9b0`), which does not disassemble:

| section | raw size | zero bytes | entropy (first 200 KB) |
|---|---:|---:|---:|
| `.text` | 0x4ec8000 | 7.8 % | 6.30 bits/B |
| `.xtext` | 0xf8b400 | **32.8 %** | **4.90 bits/B** |
| `.text1` | 0x131fc600 | 5.2 % | 6.77 bits/B |

  → the per-frame record is `UNVERIFIABLE (obfuscated)` (RULES #7); cadence settled by capture instead (E3.7).

#### E3.5 Surf compute port vs shipped (DW §7.2, §8.1, §8.2, §18.1) — CONFIRMED (source read)

- `data/shaders/include/functions_water.fxh:45-52` `GetWaterInfos`, `:56-63` `GetWaterFlow` sample `positionWS.xz * cWaterInfoCoord`
  (session grid); uncovered cells carry fills `0x0000ffff` = (1,1,0,0) and `0x00ff7f7f` = (127,127,255,0)
  (`0x141d18dd4`, `0x141d18ed3`). `data/shaders/include/constants.fxh` `float4 cPhysicalWaves; // [Position x, Position z, reciprocal width,
  reciprocal height]`; `ComputePhysicalWaves` (`functions_water.fxh:211-221`) = `(positionWS.xz - cPhysicalWaves.xy) *
  cPhysicalWaves.zw`, `RENDERTARGETCOORDS2D(..., false)` identity (`defines.fxh`); viewer `PhysicalCoords` matches.
- **Port bug fixed (round 1):** `Shaders/PhysicalWaves.hlsl` sampled `positionWS.xz / max(cFootprint.zw, …)` with a
  **clamp** sampler (outside cells read the border texel); now the footprint-relative UV of `Shaders/Water.hlsl
  WaterInfo/FlowData` plus the two shipped fills. A/B `moderate_s_05` 1280x720 `--scene-time 100 --target 64,-1,64
  --distance 187`: before `9533D8BC…` / after `B3C106B2…`, 0 pixels > 8/255 — correctness fix, not the artifact.
- Normal path `water_ocean.fx:313-329`: `physicalNormalWS = (x, sqrt(1 - dot(xy,xy)), y)`, `normal = normalize(normal *
  2.0 + physicalNormalWS)`; `:318-319` normal pair from `cPhysicalWavesMap1`, state/foam from `cPhysicalWavesMap0`
  (`water_ocean.fx:318-319`; `ENGINE-WATER-IMPL.md:364-365` binds both at `+0x40/+0x48`). Viewer `Water.hlsl:563-600` reproduces it; viewer
  guard (round 2): normalise the Sobel pair when |xy| > 1 (readback reaches ±1.3, shipped expression NaN) — viewer
  rule; A/B `--warmup 40`: pre `6607A96C…` / post `E4BCCF35…`, max delta 3/255, 0 px > 8.
- Round 12 term-by-term read of `Shaders/PhysicalWaves.hlsl` vs `water_physical_waves.fx:30-270`: every expression
  matches — texCoord/pixelCoord/posWSXZ (:37-41), water-info/flow (:44-46, :65-68), `GetFFTWavesTexCoords` =
  `positionWS.xz * cUVScale` (:49), `GetFFTWaveDisplacement(.., waterDepth, 1)` (:52; viewer displacement map is
  single-level so mip 1 clamps to 0, documented), `positionWS += displacement` (:55), TS/PS reconstruction (:58-64),
  `coastHeightFac = pow(1 - saturate(-terrainHeight/2), 6) * waterInfos.b` (:70-77), four neighbour fetches (:81-86),
  `c2 = 64`, `dt = 1/(16 + coastHeightFac*64)`, verlet `1.99 h - 0.99 h_old + 0.5 a dt^2` (`water_physical_waves.fx:80-100`, :94-103; `wave.x` has no decay), foam decay
  0.93/0.91, Sobel + `choppyOffset` (:112-120), depth / `sceneDepthVS` (:124-144), border fades (:146-153), foam noise
  (:155-163), `foamCrestsLarge/Small` at mip 1 and FFT/Pys mixes (:166-171), foam adds (:173-178), contact spawn
  (:180-205), slim foam border (:208-216), `foster` (:218-223), coast/beach noises and spawn (:225-246), clamp and
  `wave *= borderTS` (:248-252). Three documented substitutions: `cMtxViewProj` + manual TS/PS for `cMtxViewProjTex`;
  view z as `dot(p - eye, forward)` for `cMtxView.z`; island grid + fills for the session grid (E3.6).

#### E3.6 Wave inputs, FFT constants, grids, mips (DW §6.3, §9, §11.1, §13, §14.2, §15.1; WR) — CONFIRMED

- **Ambient `<Water>` parser** `FUN_141c70b20` (`.pdata` 0x1c70b20..0x1c719e7, 0xec7 B; field serializer; typed readers
  `FUN_140090960` float, `FUN_1400903e0` int, `FUN_141c240f0` colour/float4, `FUN_140077d90` bool, `FUN_141ceeed0`
  block; `lea` pairs 0x141c7137c..0x141c71481):

| field | string VA | offset | reader |
|---|---|---:|---|
| `WindStrength` | 0x1451e8ea0 | **+0xB2C** | float (`lea` 0x141c71383) |
| `WaveAmplitude` | 0x1451e8c28 | **+0xB30** | float (`lea` 0x141c713b6) |
| `WaveChoppiness` | 0x1451e8c58 | **+0xB34** | float |
| `WaveSize` | 0x1451e8c48 | **+0xB38** | float |
| `WindDamping` | 0x1451e8c78 | **+0xB3C** | float |
| `WaveSeed` | 0x1451e8c68 | **+0xB40** | int |
| (`ViewDepth` family) | 0x1451e8c98 | +0xB44 | float |
| `LightDepth` | 0x1451e8c88 | +0xB48 | float |
| water colour pair | 0x1451e8ce8 / 0x1451e8cd0 | +0xB54 / +0xB60 | colour |

  The user's list entries `0x141c71385`/`0x141c713b8` are these two `lea` sites; River/Lake entries
  (`0x140da6047/…/0x14105dfc7`) are the inland property serializers (part C §C1). Viewer `AmbientSettings.cs:57-62`
  reads all; `ShippedOceanFftChain.cs:804-807` writes them (amplitude `1e-8`, `OceanFftConstants.cs:24`). Not the fill:
  `FUN_141c6feb0` (0x1c6feb0..0x1c704d4) is an ambient **blend** (`memcpy(param_2, param_1, 0xfa8)`, scales
  `+0x90..+0xbC`, `+0x6d4..+0x70c`).
- **FFT constants** (`moderate_s_05` load line): `patch 4096`, amplitude 0.000000003 (= `<WaveAmplitude>` 0.25 x 1e-8),
  wind 800, damping 0.5, seed 130 (= 13 x 10), choppy 1.6; built-ins texelLengthX2 16, uvScale 0.0625, uvOffset
  0.00097656, gridLen 0.125, displacementScale 0.00390625. `uvScale = 1/(4096 x 1/256) = 1/16` = the `0x141dab309`
  value → 16x scale hypothesis falsified. Offsets `+0xB2C..+0xB40` = the six wave fields.
- **Constructor defaults** in `FUN_141ec25e0` passed to `FUN_141d157b0(0x20220 obj, A, B, extra)`: A `0.33`
  (`0x3ea8f5c3`), `250.0` (`0x437a0000`), `1.0`, `1000.0` (`0x447a0000`), 0; B `0.35` (`0x3eb33333`), `900.0`
  (`0x44610000`), `0.3` (`0x3e99999a`), `1000.0`, 13 (`0xd`, matches `<WaveSeed>13`). Field meaning INFERRED (not
  established by `stores`). Probe literals proposed for the fill scan: `0x43000000` = 128.0, `0x43800000` = 256.0,
  `0x3A000000` = 1/2048.
- **`cWaterInfoCoord` = 1/2016**: exact float at **VA 0x148036020 in `.text1`** (bytes `21 08 02 3A`; instruction-level
  writer not found, obfuscated). 2016 m at 2 m/cell = 1008x1008 cells; island `WaterInfos`/`WaterFlow` grids are 64x64
  over 128 m = same 2 m/cell → `positionWS.xz * (1/2016)` and the viewer's `(positionWS.xz - min)/(max - min)` address
  the same cell inside the footprint; outside, the engine fills are returned; session-wide part = printed `RO-WATER`.
  CONFIRMED equivalence.
- **Grid statistics** (`ISLAND_WATER_GRID_STATS=1`, `ReportGridChannels`, `Dx12Viewer.Water.cs`; `moderate_s_05`, 4,096
  cells): WaterInfos .r min 0 max 255 mean 168.4 zero 1,181 full 2,531; .g mean **251.8** zero 1 full 3,964; .b mean
  2.67 zero 4,019 full 23; .a mean 24.9 zero 3,051 full 175; WaterFlow .r 107..147 mean 126.3; .g 107..147 mean 127.1;
  .b mean 134.6 zero 1,313 full 1,816. The beach gate is closed almost everywhere; coast contours sweep the footprint.
  The "unpopulated cells pump the sim" hypothesis is falsified.
- **Gradient mips** (round 9 correction of round 8): both games build the shipped 10-mip chain — 1800 `fft
  GenerateMipsTex2D  root cbv | table(uav r0s0x2)  from ...f574484e...fxo`, `gradients 32x32 x2, mips 9 x2`,
  `displacement + 2 gradient maps 512^2 R16G16B16A16_FLOAT (mip levels 10)`; Anno 117 `Shaders/Ocean117.hlsl`, 14
  dispatches (displacement 1 mip, gradient 10). The `Dx12Viewer.OceanFft.cs:227` "single-level" text is the fallback arm.

#### E3.7 Surf state dynamics and cadence (DW §7.4, §8.4, §10-§12, §24, §26, §27)

- Readback `ISLAND_WATER_SURF_READBACK=1`, `moderate_s_05` 640x360 (Origin (-64, -26.125)): 2 frames height -0.000732..
  0.031, 2.2 % non-zero, normals ±0.018; 41 frames frozen clock min -0.000008, max 1.0 (clamp), 6.9 %, -1.06..1.29; 41 frames
  advancing min -0.017, max 1.0, -1.27..1.29 (bbox x 13..130.6, z 7..117).
- **Energy is 100 % source terms** (round 4, `ISLAND_WATER_SURF_NO_SPAWN=1` in the unused `cTerrain.w`, float 55;
  skips `water_physical_waves.fx:180-205` contact spawn, `:208-216` contact foam, `:245-246` coast/beach spawn): spawn
  off → all zero (0/4194304 normals); inputs left: `delta`, `borderPS`, `waterInfos`/`flowData`, the FFT foam crest
  (`*.a` of both gradient maps, `foamCrestsFFT/Pys`, `water_physical_waves.fx:218-246`) and `(1 + displacement.y * 3)`
  (`water_physical_waves.fx:246`). Frame diff spawn on/off: 0.41 % > 8/255 (max 93).
- Warm-up: `Dx12Viewer.SceneSeconds` (`Dx12Viewer.cs:192`) returned `_frozenSceneSeconds`; `FreezeSceneTime`
  (`Dx12Viewer.Frame.cs:1071`) fed identical coast/beach progress `1 - frac(cCamera.w * 0.07) * 0.95` (`water_physical_waves.fx:225-246`); `FreezeSceneTime()` held for the whole warm-up.
  Fixed (round 6): warm-up advances 1/60 s per discarded frame; 1 frame -0.0158..0.0147 (8.0 %); 40 frames advancing
  **-1.66..1.33** (13.0 %) → growth is real with the clock advancing too (EC).
- **Cadence — CLOSED (round 27): one step per frame.** Anno 117 capture
  `docs/anno117/audit/capture-12088-water-passes-2026-11-15.csv` row `MT_WATER (Physical Waves Simulation),12402,12402,
  1,0,1,3777,...,cbPerFrame;cbWater;cbWaterPhysicalWaves` = 1 dispatch / 1 event per frame, and the same single
  dispatch is in the 1800 captures frame100367 / frame125265. Constant `dt` (`water_physical_waves.fx:91`) → the shipped
  sim is frame-rate dependent. The round-16 1/16 s step period (`StepPeriodSeconds`, A/B throttled ~10 steps -0.257..
  0.241, unthrottled 40 steps -1.656..1.332, `--warmup 300` ~80 steps -1.270..0.966) was **reverted**; it survives only
  as `ISLAND_WATER_SURF_THROTTLE=1` (`ISLAND_WATER_SURF_UNTHROTTLED=1` was its old opt-out). After revert: 40-frame
  normals -1.656..1.332 = pre-round-16 default.

#### E3.8 FFT consumers and patch cascade (DW §21, §22.1, §23.1, §28; WR) — CONFIRMED (source read)

- Vertex `water_ocean.fx:118-191` vs `Shaders/WaterPatch.hlsl`: `uvCoords = posLocal.xz * cUVScale + cUVOffset` (:129) →
  world-anchored `WaveCoords(posWS2.xz)` (header :26-37); `dist2D` (:133) → `WaterPatch.hlsl:97`; `blendFactor` saturate + `AbsPow(...,4)`
  (:135-136, whole block `water_ocean.fx:132-151`) → `WaterPatch.hlsl:98-99` (also `Water.hlsl:555-556`), band edges 35/320 carried in `cbOceanFFT` `PatchBlendBegin/End`
  (`Water.hlsl:73`); perlin `uvCoords * cPerlinSize + cUVBase` + three octaves (:139-142) → `WaterPatch.hlsl:101-109`, `cUVBase = 0`
  printed; `perlin *= cDisplacementScale * wavesBlockedByBuildings` (:145) → `:110-111`, unbound visibility map printed
  `RO-WATER-PATCH water.patch.visibilityblock`, neutral 1.0; displacement at mip 0 (:148) → `:115`; lerp (:151) →
  `:118`; terrain height (:154) → `:122`; `shallowFac = lerp(1, saturate(0.25 + (positionWS.y - terrainHeight) * 0.5),
  WaterInfos.b)` (:157) → `:123`, `posLocal.xyz += displacement * shallowFac * shallowFac` (:160) → `:126`; 25-unit
  depth average (:91-105) → `:83-91`. No discrepancy.
- Pixel `water_ocean.fx:236-330` vs `Shaders/Water.hlsl`: `gradientSmall` with `cLinearWrapSampler`, `gradientLarge`
  with `cAnisoWrapSampler` (:248-249), `lerp(..., waterDepth)` (:251) → `WaveGradient` (:296-300). **Defect fixed:** the
  small map used the aniso sampler; now `waterWrap` (`Water.hlsl:182`); diff 0 px > 8/255, max 6, mean 0.005. Perlin
  (:260-263), far-field `grad = lerp(perlin, grad, blendFactor)` (:268), `grad *= 0.5 + AbsPow(waterInfos.r, 0.1) * 0.5`
  (:269) → `:302-313`; `animNoise` `cNoiseTex3D` at `PosWS2.xz*0.2`, `cTimer.x*0.06`, `AbsPow(^3)*3` (:272-274) →
  `AnimNoise`; `physTurbulence`, roughness, normal `normalize(grad.x, cTexelLengthX2*(1+roughness), grad.y)` (:277-282) →
  `Water.hlsl:571-582`; detail normals (:286-309) `SampleGrad(waterWrap, ...)`, `grad2` lerp, `microbumpNormal`, 96-unit fade; physical combine
  (:318-327) with the length guard.
- Cascade (`Water/OceanPatchMesh.cs`): sizes 8/16/32/64/128 m and `cMtxOceanLocal` scales 0.125..2 from
  `cbOceanFFTPerCall` over 161/163/315 draws (part A §A2.1 #16); 64 m base from `patchSize / (settings+0xfc >> level)`
  (8/0.125 = 128/2 = 64); quadtree "subdivide while eye closer than 8*P" → a P leaf for d in [8P, 16P), the measured band.

#### E3.9 The visible artifact: coastal bands at full amplitude (DW §29, §31, §32, §34-§36, §41; WR open question)

- Surf on/off pair `docs/audit/water-2026-11-23/1800-wave-artifact-surf-*` (`-on`/`-off`.png) (300x300): 29.3 % of pixels >
  8/255 (26,388 px, max 39, mean 4.71), a broad oval (centroid x 196, y 151), **no straight edge** → window-edge
  hypothesis ruled out.
- Source split (`cTerrain.w` 1/2/3; `ISLAND_WATER_SURF_NO_CONTACT` / `_NO_COAST` / `_NO_SPAWN`), 40 frames: default
  -1.656..1.332 (13.0 %); no contact -1.655..1.332 (12.9 %); **no coast -0.022..0.015 (2.0 %)**; no spawn 0 → the
  **coast/beach spawn** (`:225-246`) saturates, not the contact spawn (`:180-216`).
- FFT displacement readback `cLargeWaveDisplacementMap`: x -123.2..143.9, y -98.4..101.3, z -52.9..65.0 FFT units →
  x 1/256 ≈ **-0.48..+0.56 m** vertical; factor `(1 + displacement.y * 3)` ≈ 2.5.
- Mechanism: band `|1 - |progress - coastDist||^150`, `progress = 1 - frac(cCamera.w * 0.07) * 0.95`; a 0.67 s warm-up
  moves progress ~0.047 → one contour fed ~0.05 per step → clamp in ~20 steps; interactively the band sweeps in ~14 s,
  and `1.99 h - 0.99 h_old` preserves a constant field exactly (no decay) → deposits accumulate. CONFIRMED as shipped
  equations.
- State pictures (`ISLAND_WATER_SURF_DUMP=<path>`, 16-bit PGM, -1..1 → 0..65535): 40 frames height -0.00002..+1.0 (min
  32767 = zero), mean 0.0036, a **thin closed ring** (`docs/audit/water-2026-11-23/surf-state-ring-moderate_s_05.png`,
  900x900 of 2048^2); 120 frames (2 s) 0..+1.0, mean 0.0135, 9.7 %, normals -1.06..1.37; 300 frames (5 s)
  **-0.372..+1.0**, mean 0.0124, 18.1 %, -1.14..1.09 — a banded annulus with negative lobes
  (`docs/audit/water-2026-11-23/surf-state-over-time-moderate_s_05.png`; progress moves 0.07*5*0.95 ≈ 0.33).
- Frame diffs (> 8/255 / share / max / mean): surf on/off complaint camera 26,388 / 29.32 % / 39 / 4.71; 40 vs 300 frames
  3,499 / 1.52 % / 120 / 0.58; surf on/off at 40 frames 946 / 0.41 % / 93 / 0.15; contact-only 1,552 / 0.67 % / 116 /
  0.25; coast-only 858 / 0.37 % / 112 / 0.12; sampler fix 0 / 0.00 % / 6 / 0.005. Visible weight is state-dependent.
- Population spectrum check would print `NF-OCEAN` for a missing ambient field (none seen, E3.10).
- **Wind direction closed (round 21):** `<WindDirection>` is global (`AmbientSettings.cs:70-73,635-670`) →
  `cbPerFrame.cWindDirection`, ships in 7 of 116 documents; its only ocean use (`water_ocean.fx:713-730`) is inside a
  block comment (`//return;` above it); `water_physical_waves.fx:144-147` use `cTimer.x` without it. No missing input.
- **Open (WR "the one open question"):** does the engine's per-frame record code clear/damp the surf state? It is in the
  `.xtext` region; RenderDoc route dead: `LoadRenderDocDLL` stored at `0x140a6f8bd` in `FUN_140a6f7a0` and never consumed;
  `refs 0x1451f6b20` ("renderdoc.dll") finds only `GetModuleHandleW` probes, no `LoadLibraryW`; `renderdoccmd capture`
  exits in 1.2 s (Ubisoft launcher hand-off); Steam under `--opt-hook-children` no `steamwebhelper`, no window after 2.5 min; `AppInit_DLLs`
  needs secure boot off (not done unasked; `docs/anno1800/tools/RENDERDOC-CAPTURE.md`). **One in-game coast screenshot
  answers it.**

#### E3.10 Gates, population checks, omissions (DW §20, §22.2, §23.2, §25, §33, §37-§40, §42.3-§42.6, §44-§45; WR)

| gate | result | report (under `%TEMP%\opencode\water-fix-2026-11-16\gate1800\`) |
|---|---|---|
| 1 reader audit | **301/301 PASS**, 1 allowed finding (the `data/sessions/_benchmark/...` fixture): `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` `Terrain/MinMeshLevel`, `Terrain/Levels/None/HasMeshArray` substituted with 0 | `%TEMP%\opencode\water-fix-2026-11-16\gate1800
eader-audit-all.csv` (`gate1800
eader-audit-all.csv`) |
| 2 placements | `--scan-placements`, two runs (210 + 91; "Done in 69 s: 91 clean"); 301 rows, 0 non-ok, 0 unresolved, 0 bad transform, 0 unshipped | `gate1800\placements-scan.log`, `gate1800\placements-scan-2.log` (`gate1800\placements-scan*.log`), `%TEMP%\opencode\placements-scan\report.md` |
| 3 render smoke | **301/301**, 0 failures, every frame ≥ 99.9 % non-clear (64x64, `%TEMP%\opencode\water-fix-2026-11-16\gate1800.ps1`, GPU lock) | `%TEMP%\opencode\water-fix-2026-11-16\gate1800\island-render-all.csv` (`gate1800\island-render-all.csv`) |
| 4 size classes | **7/7**, 640x360, 100.0 % non-clear: 64 `moderate_dst_08` (28 islands), 128 `moderate_3rdparty06_01` (105), 192 `moderate_dst_01` (41), 256 `moderate_battlesite_01` (13), 320 `moderate_strandedsailor_01` (82), 384 `colony02_l_05` (29), 768 `moderate_c_01` (3) | `gate1800\size-classes.csv`, `gate1800\size-classes.txt` |
| omission baseline | `docs/audit/OMISSION-BASELINE-2026-11-24.json`: **302 islands / 61 codes**; 3 intentional new codes `CLAMP-exposure`, `DEF-WATER-COLOUR`, `NF-ATMOSPHERE`; 0 uncoded on 1800 (2 records on `celtic_island_3rdparty_trader_02`, Anno 117: `NF-OTHER x7`, `RO-OTHER x8`); 239 deltas; 144 missing = 117 | `gate1800inish-gates.ps1`, `gate1800\gate-omissions.ps1`, `post-gates.ps1`; all reports `gate1800\*.csv` |

- `--dump-props` per island measured ~45 s (≈3.8 h for 301) and stopped; superseded by gate 2; partial
  `gate1800\dumpprops-all.csv` (`benchmark_island 3567 placements, 0 unresolved, 1 NOT FOUND`).
- Omission pass: render-smoke ran with `--no-event-log` (no `summary.json`), so a second pass ran: 149 runs, 301
  `om-*.log` (`om-<island>.log`, full text log per island); first post-gates build 163 islands / 60 codes vs `OMISSION-BASELINE-2026-11-16.json`; dry run before it
  (`--since 2026-11-23T20:00`, 105 islands): 17 new codes, 2 uncoded, 65 deltas, 341 missing; deltas `RO-WATERFALL 1 -> 3`,
  `NF-WATER-RIVER 3 -> 2`, `RO-WATER-FFT 5 -> 7` (117), `RO-CLUSTER-DEFAULT` (earlier session).
- Exposure side effect (round 27/28): advancing warm-up kept the adaptive eye from settling → `CLAMP-exposure` NEW on 14
  islands; fix = last **12 frames at the requested instant** (viewer convergence window). Re-run: cleared on
  `colony01_d_11`, `colony01_d_14`, `colony01_d_18`, `colony01_d_19`, `colony02_3rdparty10_01`, `colony02_d_03`,
  `colony02_d_04`, `colony02_d_06`, `colony02_l_03`; `colony02_l_01` still `CLAMP-exposure=1` (no other `CLAMP-*` code anywhere): a **true clamp** (at scene time 0 and 100;
  exposure 0.67, tone map on, `Colony_02.xml`).
- `NF-ATMOSPHERE`: `SkyAtmosphere.Report.cs` two uncoded `NOT FOUND` lines (`<SlopeScatteringFactor>`, `<Rain>/<Snow>`)
  now `Log.NotFound("NF-ATMOSPHERE", ...)`; five islands report `NF-ATMOSPHERE=2`.
- Inland population (`docs/anno1800/water/data/water-islands-1800.csv`): 301 islands, **536 rivers on 114 islands**,
  **6 lakes on 6 islands**, 369 coast lines, 116 islands with rivers or lakes. Colourless inland water: **4 islands**
  (`moderate_3rdparty08_01` 3 rivers, `moderate_l_14` 1 river + 1 lake, `moderate_s_05` 1 lake, `moderate_s_11` 1 lake);
  default `0xFF0A5596` from `CPropertyRiver`/`CPropertyLake` `FUN_140da6080` / `FUN_14105e000`. Built: rivers 324/325
  (1 reported, `water-population.ps1` harvest: `colony01_c_01` "rivers 48 declared, 47 built, 1 reported (degenerate spline (<3 points / zero length)
  x1)"), lakes 1/1; partial (12 islands) 22/22 rivers.
- Wave pipeline population (`gate1800\wave-population.ps1`, detector needs a `water    fft|surf` / `water.fft|surf` line; earlier
  false positives from `cModelDiffTex` and `cPropBlurredVisibilityTex is NOT FOUND`): **152/152 FFT, 152/152 surf, 0
  wave-side failures** (partial 8/8). Spectrum (`gate1800\spectrum-population.ps1`, `fft cbOceanFFT:` line): 152 islands, **0
  zero/missing input** (partial: patch 4096, amplitude 2.5e-9..5e-9 from `<WaveAmplitude>` 0.25..0.5, wind 800/850,
  damping 0.3/0.5, seed 130, choppy 1.4/1.6). Other parsers: `gate1800\water-population.ps1`. Uncoded shim classes are `NF-OTHER`/`RO-OTHER` (`*OTHER`).
- Waterfall shading review (round 30; data/engine in part C §C9-C12): `emitterShading` x = `nightFactor *
  DarkenAtNight` (`cDayNight.y`), y = `ColorBoost = pow(byte*0.07, 2.1) + 1` (`FUN_141ede090`, literal 2.1), z =
  `ReceiveShadows` (read, not applied), w = additive; PS normal `1 - 0.65*night` or additive `lerp(1, 0.3, night)`
  (`particle.fx:896-903`, `:930-940`); printed `RO-WATERFALL waterfall.softparticles` / `waterfall.receiveshadows`
  (`Dx12Viewer.Waterfalls.cs:193,198`); files `Waterfall.hlsl`, `WaterfallScene.cs`, `WaterfallPass.cs`.
- Build: 0 warnings, suite 534/534 (2026-11-24).

#### E3.11 Final 1800 status (DW §9 coverage, §18.3, §19, §30, §43; WR)

Verified: ambient fields + offsets (E3.6); FFT constants/scales; vertex + pixel consumers (E3.8); surf inputs, window
(measured fit), cadence (one step per frame, E3.7); mechanism (E3.9); `cWaterInfoCoord`/`cWaterInfoMap`; cascade + band
fades; frame diffs; all four gates (E3.10). The 2026-11-23 completion checklist items 10 (window placement rule) and 11
(record cadence) were `UNVERIFIABLE (obfuscated)`; 11 closed by capture, 10 kept as the measured fit; item 12 (surf
steady-state amplitude vs engine) **open**, needs one game frame. Anno 117 parked by user order (2026-11-23 23:45)
until 1800 closed; 1800 signed off as gated 2026-11-24 23:20.

#### E3.12 Anno 117 (parked; see `docs/anno117/`)

**Anno 117**, parked by user order; detail lives in `docs/anno117/` (`docs/anno117/tools/HANDOFF-117-WATER-2026-11-15.md`).
`ocean_simulation.fx`: 2 simulations x 4 bands x 256^2, `cBand0..3PatchDims` = 2521 / 1201 / 211 / 31 m (capture
12088), `cTerrainSDF` (class 9, no producer), `cWavesElevation` time-sliced `Texture3D<float>`
(`constants_inland_water.fxh:95`). Blend rule `ComputeFFTBlendInfo` (`functions_water.fxh:343-407`): 8-slice
`Texture2DArray` (Sim0 0..3, Sim1 4..7, slice = band + 4*sim), band UV `positionWS.xz * METERS_PER_WORLD_UNIT /
cBand{n}PatchDims` (`cWaveGradients`/`cWaveDx|Dy|Dz`, `SAMPLETEXTURE2DARRAY_UPSCALED`; :426-496, :638-670, :748-759), `cAnisoWrapSampler` / `cLinearWrapSampler`; `coastDist <= -5` → all
0 (:352-358); bands 1-3 `saturate(1 - camDist2D / BANDn_FADEOUT_DIST)` with `BAND1_FADEOUT_DIST 3750.0`,
`BAND2_FADEOUT_DIST 1450.0`, `BAND3_FADEOUT_DIST 200.0` (`data/shaders/include/constants_water.fxh:19-21`; `BAND1..3_FADEOUT_DIST`); depth fades (spec form `lerp(0.12,1,smoothstep(0,0.8,depth))`, `lerp(0.40,1,smoothstep(0,0.4,depth))`) `lerp(0.12, 1,
smoothstep(0, 0.8, waterDepth))`, `lerp(0.40, 1, smoothstep(0, 0.4, waterDepth))`, 1, 1; `GetSimulationFade(coastDist)
= saturate((coastDist - cOffshoreDistance) / cOffshoreTransitionDist)` (`functions_water.fxh:255-266`; fields read at
`AmbientWater.cs:59-62,134-135`, unconsumed); `OCEAN_TILING_AND_BLENDING` forces fade 0 (`functions_water.fxh:386-392`; sim fades first cited as `functions_water.fxh:255-262`, :388-402); `OCEAN_DEBUG`
`cDebugFlags`; displacement summed `*= WORLD_UNITS_PER_M` (:534-546); `METERS_PER_WORLD_UNIT 4.0`, `WORLD_UNITS_PER_M
0.25` (`data/shaders/include/defines.fxh:27-28`). Spec: resources `OceanWaves117` (R16G16B16A16_FLOAT, 10 mips/slice), spectra (8 = 2 sets x 4 band k-ranges, `<Wave*>`-style) from
`<CoastalWave*>`/`<OffshoreWave*>` (`OceanSpectrum117.From`; `Ocean113` band rule), `cbWater` additions incl.
`cWaveScatterScale0/1` (`WaterSettings`/`WaterPass`). Parked code: `src/IslandEditor.Viewer/Water/OceanBlend117.cs`
(`ComputeFactors`, `GetSimulationFade`, `BandFade`) + `OceanBlend117Tests` (6 tests), not wired. Viewer 117: own 512^2
chain, 14 dispatches, band-2 small map, surf 1440^2 / 180 m. 117 gates: reader audit 146/146, 0 findings
(`gate117\reader-audit-117.csv`); render smoke `gate117\gate117.ps1` → `islands117-render-all.csv`; placements "Done in
260 s: 70 clean, 76 need a look, 0 failed, 1 name an unshipped file", drawn 130,971, without mesh 144,447; every
"needs a look" = `SkinGuid selection is not resolved` (1 to 2,572 on `roman_island_3rdparty_trader_02`; one
`position '' is not three numbers` on `egypt_dlc_03_valley_deco_01`) from `IslandAssetIndex.cs:198-208` (skin-GUID
branch deliberately unresolved; `AreaObjectPlacement.SkinGuids`, `GameDataTree.cs:118`); log
`gate117\placements-117.log`.

#### E3.13 Terrain seams from below (DW §42-§42.2; terrain, not water)

User report 2026-11-24 ("stitched square by square"), `--pitch -60 --distance 120`, `moderate_s_05`: a grey slab with a
dotted grid that survives `--no-water` (terrain), in both LOD arms (`ISLAND_TERRAIN_LOD_FLOOR=1` vs the default `min()` rule of 2026-11-15, 3.4 %
differ); evidence `docs/audit/terrain-2026-11-24/` (5 images: `docs/audit/terrain-2026-11-24/below-water-vs-nowater.png`, `below-lod-min-vs-max.png`,
`above-crops-min-noprops-quality0.png`, ...). Hypothesis "coarse-clip line" (`TerrainBuilder.Coverage.cs:73-98`, `lod
mosaic`, `CreateTerrainQuadNode 0x141de21d0`) tested and reverted (no clip-line boundary on this camera,
`AppendCoarseClipped` not exercised, pixel-identical). **Final (CONFIRMED by log + engine):** the grid is the shipped
page-border skirt walls — "19,198 shipped skirt triangle(s) kept over level(s) 2, 5" (dropped by the shipped `skirtDrop`), the same walls the engine draws
(`0x141ddf4c0` uploads the page verbatim, `0x141de4da0` takes the with-skirt index buffer, AGENT-SKIRT §3.1); invisible
in game because the camera stays above water. Not a defect. Belongs to the terrain document group.
### E4. Island water audit, reader/loader audit and inland render gate (Anno 1800, 2026-11-07 / 2026-11-25 / 2026-11-26)

Sources: **WA** = `island/WATER-AUDIT.md` (2026-11-07, 301 islands, CSV `%TEMP%\opencode\water-audit-all-c.csv`);
**RA** = `water/ANNO1800-WATER-READER-AUDIT-2026-11-25.md` (2026-11-25, all 301 islands, 89 ambient docs with `<Water>`, 6 waterfall configs, 20 waterfall `.rdp`);
**IG** = `water/ANNO1800-INLAND-GATE-2026-11-25.md` (gates 2026-11-25 and 2026-11-26). All counts are data counts (CONFIRMED by data) unless marked.

#### E4.1 What every island ships (WA §0, 2026-11-07)

- `GlobalAmbientName` resolves on 301/301; the ambient document is found on 301/301; `WaterColorDeep`, `WaterColorShallow`, `ViewDepth` present on 301/301.
- `WaterInfos`, `WaterFlow`, `WorldManager/Water`, `WorldManager/RiverGrid` present on 301/301.
- Splines: 536 river paths on 114 islands, 6 lake paths on 6 islands, 369 coastline paths on 159 islands; 29,150 Bezier knots, 0 malformed.
- Waterfalls are **not** named by the bundles: a scan of all 387 `.a7m` bundles (both members, UTF-16 and ASCII) found 0 `waterfall`. They are placed as asset GUIDs, which `assets.xml` resolves to `VisualObject 'waterfall'`, `VisualSoundEmitter 'Waterfall_Sound'` and the `Spot_Waterfall_*` AudioSpots family. 100 islands place 4,765 waterfall asset objects: 3,113 visual effect objects + 1,652 sound-only audio spots (a fall is many `waterfall` objects; each fall carries top/stream/bottom spots).

#### E4.2 Ambient documents per island (WA §1)

| ambient | islands | `WaterColorDeep` | `WaterColorShallow` | `ViewDepth` |
|---|---:|---|---|---|
| `south_america_caribic_01` | 123 | `0.078431 0.227451 0.396078` (123) | `0.186 0.875294 0.93` (123) | `27.9` (123) |
| `Moderate_01` | 88 | `0.054902 0.160784 0.270588` (88) | `0 0.77 0.82` (88) | `12` (104 = 88 + 16) |
| `Colony_02` | 35 | `0.032988 0.164941 0.200678` (40) | `0.629012 0.912251 0.901215` (35) | `17.1` (40) |
| `DLC03_01` | 32 | `0.090196 0.156863 0.223529` (33) | `0.58 0.98 1` (33) | `6.2` (33) |
| `Moderate_01_warm` | 16 | `0.086965 0.2464 0.420329` (16) | `0 0.870588 0.917647` (16) | (in the 104) |
| `Colony_02_scenario02` | 5 | (in the 40) | `0.517647 0.917647 0.807843` (5) | (in the 40) |
| `DLC03_02` | 1 | (in the 33) | (in the 33) | (in the 33) |
| `Colony_02_new_sb_horizon_bright` | 1 | `0.05098 0.258824 0.27451` (1) | `0.670588 0.972549 0.960784` (1) | `22.7` (1) |

The value→ambient pairing of the shared rows is INFERRED from the island counts (WA lists the value tables separately). Deep colour is reached at `ViewDepth` (`water_ocean.fx:443`). Region profiles: D1.

#### E4.3 What the renderer drew on 2026-11-07 (WA §5, §6) — historical

Sea surface 301/301 as one sea-level quad widened to the camera's view range (viewer rule); `WaterInfos`/`WaterFlow` read but not sampled (`cWaterInfoCoord` store then not recovered); 911 spline paths not drawn; 3,113 waterfall visual objects on 100 islands not drawn, the 1,652 audio spots are sound-only (RO-AUDIO); every undrawn family printed as `RO-WATER` `RenderOmission` with its count. **Superseded** by the shipped inland pass (C15), inland SSR (C16) and the gates in E4.8. Reproduce: `SequenceCore --water-audit "<game>" %TEMP%\opencode\water-audit-all-d.csv`; `IslandViewer "<game>" <island> --screenshot out.png --size 320x180`.

#### E4.4 Reader audit 2026-11-25: method and summary (RA)

Data side only (`Rendering/`, `Passes/`, `Shaders/` unchanged); every count re-measured, nothing carried from this doc without a re-count. Tools: scratch census `%TEMP%\claude\wateraudit-tool` through `GameDataTree.Read` + `IslandWater.Read`, run `python -I tools/run_limited.py -- WaterCensus.exe "<game>" %TEMP%\claude\wateraudit-out` → `water-object-fields.tsv`, `bezier-knots.tsv` (29,150 knots), `water-grids.tsv`, `water-kind-values.tsv`, `ambient-water.tsv`, `anomalies.tsv`; `%TEMP%\claude\wateraudit-scripts\bezier.py`; 38 files extracted with `SequenceCore --extract` to `%TEMP%\claude\wateraudit-extract`, walked by `wateraudit-scripts\pxml.py` (`CDATA[`+u32 rule); `SequenceCore --waterfalls "<game>"` = 100 islands, 3,113 placements, 8,749 streams over 5 configs, 0 decode failures; `SequenceCore --water-audit` seqbuild8 vs `%TEMP%\claude\build-wateraudit\seq` → `water-audit-before.csv` / `-after.csv` / `-after.log`: 301 read, 0 failed, CSV identical; loader `%TEMP%\claude\load-islands-auto\references.tsv` (886,720 refs), `unresolved.tsv`; shaders extracted to `%TEMP%\claude\wateraudit-shaders`. `src/` line refs are to the tree after the audit.

| source | shipped field paths | read | not read, now printed | bugs | fixed |
|---|---|---|---|---|---|
| island objects (River/Lake/CoastLine) | 24 leaf paths (River 12, Lake 6, CoastLine 6) | 16 | 8 | 1 (Lake `WaterColor` byte order) + 3 silent shapes | all |
| BezierPath, all kinds | 3,125 paths / 10 GUIDs; `Closed`, `SegmentMinimum`, `SegmentThreshold` ship 0 | p,i,o,w,u0 | Minimum, Maximum, `TangentScale`, d, `PathColor` | 0 | - |
| WaterInfos/WaterFlow/gamedata grids | 12 | 12 | 0 | 0 | - |
| waterfall cfg/rdp | 6 cfg (19 PARTICLE emitters), 20 rdp (26 materials) | all but 3 | 3 transformer keys + MAIN keys, `MaxSH` | 1 + 2 silent skips | all |
| ambient `<Water>` | 11 on 88 docs (+21 on 1 test doc) | 11 (+2 outside) | the 21 | 1 (vector component → 0) | yes |
| engine water textures | 13 exe names | 13/13 | - | 0 | - |
| loader | 890,213 refs | 0 water ref unresolved | **ambient reached: `AmbientName` 301, `AmbientGlobal` 301, 0 document errors** | 1 ambient texture named but not shipped (`TempVignettePath`) | resolved 2026-11-29 |

#### E4.5 Island water objects and BezierPath (RA §1, §1b)

Reader `src/IslandEditor.Sequence/IslandWater.cs` `ReadSplines` (`:196-276`), objects from every `AreaObjectManager` container (`GameDataTree.cs:65-131`). Population: 521 + 15 rivers (EditorObject + GameObject, 112 + 5 islands), 6 lakes, 369 coastlines (159 islands); 0 objects with a kind but no `BezierPath`, 0 with two kinds, 0 malformed knots.

| field | occ. / islands | read by | consumer / verdict |
|---|---|---|---|
| River knot `p` | 8,357 / 113 | `IslandWater.cs:238` | `RiverMesh.cs`, `RiverSpline.cs:77` OK |
| River `i`, `o` | 8,229 each | `:246-247` | `RiverSpline.cs:77-79`; absent on 128 knots = 10 paths with no handles |
| River `w` | 8,357 (752 as integer `10`) | `:248` | ribbon width (`float.Parse`) |
| River `u0` | 8,340 (absent on 17, 14 a path end) | `:249` | `RiverFlowMap.cs:389` → `FlowSpeed` (`water_inland_water.fx:220`); prints `NF-WATER-RIVER water.river.flowmap.speeds` |
| River Path Minimum/Maximum | 536 each / 114 | not read | printed `RenderOmission water reader` |
| River `PathColor` | 1 (`-14600374`) | not read | editor display colour per trunk lead, not verified |
| River `WaterColor` | 515 decimal Int32, all alpha 0xFF / 112 | `:204`, `ParseWaterColor :341` | `RiverMesh.cs:221` → `cInlandWaterColor` (`constants_inland_water.fxh:16`, `water_inland_water.fx:904`) |
| River `Turbidity` | 258 (IEEE bits; 12 distinct 0.4…3.0, 0.5 on 160) / 51 | `:229` `FloatBits` | `RiverMesh.cs:267` → `cInlandWaterTurbidity` (`water_inland_water.fx:1036`) |
| River `RenderFlags` | 306 (0×138, 1×11, 2×157) / 80 | `:230` | `RiverMesh.cs:275` → `cInlandWaterFlags` (`water_inland_water.fx:630-638`) |
| River `RenderOrder` | 350 (1…52) / 76 | `:231` | `RiverFlowMap.cs:348` draw order |
| empty River node / empty BezierCurve | 10 / 2 | - | defaults / "degenerate" |
| Lake `p,i,o` | 59 each / 6 | `:238-247` | `RiverMesh` lake branch |
| Lake Min/Max | 6 each | not read | printed |
| Lake `WaterColor` | 2 (`321C03FF`) | `ParseWaterColor :341` | **bug, fixed** |
| Lake `LakeType` | **0** | - | `LakeDefault` vs `SwampDefault` (`water_inland_water.fx:1391/1458`) NOT FOUND from data |
| CoastLine `p,i,o` | 2,968 / 2,659 / 2,659 / 159 | `:238-247` | no water pass (reported, not drawn) |
| CoastLine `d` (float2, e.g. `0 -1`) | 2,968 | not read | printed |
| CoastLine Min/Max, empty node | 369 each | not read / - | printed |

Shipped field paths as RA names them (objects under `AreaObjectManager/*/objects`): `River/BezierPath/Path/BezierCurve/None/p`, `.../None/i`, `.../None/o`, `.../None/w`, `.../None/u0`, `River/BezierPath/Path/Minimum`, `River/BezierPath/Path/PathColor`, `River/River/WaterColor`, `River/River/Turbidity`, `River/River/RenderFlags`, `River/River/RenderOrder`, `River/River` (empty), `River/BezierPath/Path/BezierCurve` (empty), `Lake/BezierPath/Path/BezierCurve/None/p,i,o`, `Lake/BezierPath/Path/Minimum`, `Lake/Lake/WaterColor`, `Lake/Lake/LakeType`, `CoastLine/BezierPath/Path/BezierCurve/None/p,i,o`, `CoastLine/.../None/d`, `CoastLine/BezierPath/Path/Minimum`, `CoastLine/CoastLine`; grids `WaterFlow/width,height,map`, `WorldManager/RiverGrid/x,y,bits`; ambient `WaterColorDeep/x,y,z`, `WaterColorShallow/x,y,z`; waterfall `PARTICLE/FileName`, `PARTICLE/UseVeryHighDepthBias`, `PARTICLE/Transformer/ORIENTATION_TRANSFORM/Position.*`, `.../ORIENTATION_TRANSFORM/Conditions`, `.../DAYNIGHT_TRANSFORM/FadeTime`, `.../DAYNIGHT_TRANSFORM/Conditions`. Textures `effects/water/duckweed.psd`, `effects/water/algae.psd`, `effects/water/particles_spray2.psd`. `WaterfallScene` formerly caught `FileNotFoundException`, `InvalidDataException`, `FormatException` only; the silent skip was a `continue`. RA re-counted rather than trusting `ANNO1800-WATER.md`.

Anno 117 kind fields (`ScatterColor`, `ColorDeep`, … `AbsorptionShallow`, `IslandWater.cs:209-225`) ship 0 times in Anno 1800; kept in the read set (Anno 117: see `docs/anno117/`).

**Bug 1 (fixed, CONFIRMED by two checks).** The schema types `…/River/WaterColor` Int32 (`IslandEditor.Formats.FileDb.Schemas.Anno1800Island.GameData.xml:143/206`) but has no `…/Lake/WaterColor`, so the converter prints raw bytes (`FileDbXmlConverter.cs:64`, `Convert.ToHexString`); `ParseWaterColor` read `321C03FF` as `0x321C03FF` (alpha 0x32, RGB 1C,03,FF, pure blue) on `colony01_3rdparty04_01`, `scenario03_3rdparty04_01`. (1) LE Int32 `0xFF031C32` = -16573390, the River colour of the same islands; (2) all 515 decimal colours have alpha 0xFF. The same rule decodes the 81 hex `TangentScale` to 0.3/0.31/0.33 (`9A99993E` = 0.3). Fix `IslandWater.cs:341` (8 hex digits = LE Int32; 6-digit/`0x` forms null, counted); test `WaterReaderAuditTests.RawHexWaterColorIsTheLittleEndianInt32`. Residual: an all-digit raw dump would parse as decimal (none ships); root fix is a schema entry (Formats).

**Silent shapes (fixed).** `IslandWater.Census` (`IslandWater.cs:88`) + `WaterFieldReport.Print` (`:423`) print unread paths, objects without `BezierPath`, multi-kind objects, unparsable `WaterColor`. Shipped: one `RenderOmission  water reader:` line per island with water objects (167 islands), code `RO-WATER`; test `WaterReaderAuditTests.UnreadBezierAndKindFieldsAreCounted`.

**BezierPath kinds** (3,125 paths, 29,150 knots, 301 islands):

| GUID | object | paths / islands | container | knots | path fields |
|---|---|---|---|---|---|
| 1000253 | work area (Building, RandomMapObject) | 995 / 129 | GameObject | p,i,o | Min, Max (995), `TangentScale` 880 (0.3×803, 0.4×21, 0.333×21, 0.33×17, 0.35×11, …) |
| 100419 | work area | 977 / 118 | GameObject | p,i,o (6 p only) | Min, Max, `TangentScale` 816 (0.3×770, 0.4×36, …) |
| 1001608 | River | 521 / 112 | EditorObject | p,i,o,w,u0 (128 p,w,u0; 17 p,i,o,w) | Min, Max, `PathColor` (1) |
| 1003910 | CoastLine | 369 / 159 | EditorObject | p,i,o,d (309 p,d) | Min, Max |
| 618 | work area | 121 / 39 | EditorObject | p,i,o (38 p only) | Min, Max, `TangentScale` (81 raw hex) |
| 1001475 | plain BezierPath | 83 / 14 | EditorObject | p,i,o (43 p only) | Min, Max |
| 117742 | work area (Blocking, Building) | 37 / 14 | GameObject | p,i,o | `TangentScale` 0.3 (35) |
| 80066 | River | 15 / 5 | GameObject | p,i,o,w,u0 | Min, Max |
| 1001607 | Lake | 6 / 6 | EditorObject | p,i,o | Min, Max |
| 129384 | work area | 1 / 1 | GameObject | p,i,o | `TangentScale` 0.3 |

Trunk lead (`anno-editor-trunk/docs/anno1800/WATER.md` §1.2) counts 985/965/520/366/81/37+1; this census is 1-12 higher per GUID (all containers, river variants, `_mp`). The `assets.xml` `Values/BezierPath/CreatedInPathEditor`, `StartPositionDummyName`, `TransformOnlyStartPoint` (2 files) is a template property; not read.

- `i`,`o`: 28,630 each; absent on 520 knots = 52 paths with no handle (10 River, 34 CoastLine, 2 plain, 6 work area) → polyline; consistent with trunk lead "default 0, not written when equal" (`FUN_141fb5480`, not re-checked).
- Minimum/Maximum: 3,123 paths (2 have no knots); equal to `p` bounds (1e-3) on 3,122/3,123; exception `colony01_m_04` GUID 618 (Min y/z 2.375/226.0 vs 2.302/225.5); exe recomputes after load per trunk lead (`FUN_141fb5d50`, not re-checked).
- `TangentScale`: 1,813 paths, work areas only (`SceneCapture.cs:143-152` copies it into captures), values 0.25-0.4. `Closed`: 0 everywhere (lakes stored open, 6/6, closed by ear-clipping). `SegmentMinimum`/`SegmentThreshold`: 0; `RiverSpline.cs` uses 0.1 / 0.001 as exe defaults.
- **Tangent rule** (trunk lead `FUN_141fb5e80`: end `(cur - nb)·s`/`(nb - cur)·s`; interior `prev - next`/`next - prev` shortened only if longer than `|nb - cur|·s`; `s` = `TangentScale`, else 1/6) reproduces stored handles within 2e-3 on 3,122/3,123 (exception the same stale path, max error 0.167); "always rescale" matches one fewer. CONFIRMED by data (exe side INFERRED from the lead). The viewer uses stored handles; `IslandEditor.Core/Paths/BezierPath.cs` (`RecomputeTangents`, an Anno 117 port) is off the 1800 path.

#### E4.6 Grids, ambient `<Water>`, engine textures, loader (RA §2, §4, §5, §6)

| grid | files | islands | shape | read by | consumer |
|---|---|---|---|---|---|
| rd3d `WaterInfos/width,height,map` | 602 | 301/301 | (WS/2)², 4 B/cell, 1 chunk | `IslandWater.cs:53` | `Dx12Viewer.Water.cs:625` → `cWaterInfoMap` (`water_ocean.fx:454-455`) |
| rd3d `WaterFlow` | 602 | 301/301 | same | `:54` | `Dx12Viewer.Water.cs:135` (`cWaterFlowMap`, `constants_water.fxh:74`) |
| gamedata `WorldManager/Water/x,y,bits` | 788 | 301/301 | WS² bits; 2 islands all zero | `:55` | none (no shader input, `constants_water.fxh:74-90`, `constants_inland_water.fxh:24-31`); engine consumer NOT FOUND in paths examined |
| gamedata `WorldManager/RiverGrid` | 788 | 301/301 | same; 233 all zero | `:56` | none |
| gamedata `GameSessionManager/WaterManager` | 82 | - | empty node | - | - |

Seven world sizes (64,128,192,256,320,384,768); every grid length = width × height × bytesPerCell, one chunk.

Ambient: reader `src/IslandEditor.Sequence/AmbientWater.cs`; 89 docs carry `<Water>`, all in `data/config/engine/ambientsettings/local`; islands name 8 (301/301 resolve), all 8 carry all 11 fields. `WaterColorDeep` 88 (`AmbientWater.cs:112` → `cWaterColorDeep`, `constants_water.fxh:19`, `water_ocean.fx:443`); `WaterColorShallow` 88 (`:113`, `:21`, `water_ocean.fx:444`); `ViewDepth` 89 (`:114`, `water_ocean.fx:454`); `LightDepth` 89 (`:122`, `water_ocean.fx:455`); `Absorption` 88 (`:115`, `water_ocean.fx:445`, `water_inland_water.fx:905`); `CausticsIntensity` 73 (absent on 15 test/old docs, none used; `:123`, `water_ocean.fx:513`); `WaveAmplitude` 88 (`:117`, `constants_water.fxh:65`, `water_ocean.fx:1041`); `WindDamping` 88 (`:119` → `cWaveWindDamping`, `:67`, `water_ocean.fx:1044`); `WaveSeed` 88 (`:121`, `:69`, `water_ocean.fx:1058`); `WaveSize` 88 (`:116` → `cOceanPatchLength`, `:64`, `water_ocean.fx:1047`, INFERRED by name); `WaveChoppiness` 88 (`:118` → `cChoppyScale`, `constants_water.fxh:38`, `water_ocean.fx:1206`, INFERRED by name); `WindStrength` outside `<Water>` 89 (`:120`); `WindDirection` 7, none used (`:124`). Unread on `screenshot_earth_bob.xml` only (`Version`, `WaterColor`, `CausticColor`, `ViewDepthExponent`, `WaveAmplitudes0-2`, `WaveVelocities0-2`, `WaveFrequencies0-2`, `WaveChoppiness0-2`, `FoamCreationThreshold`, `FoamCreationStrength`, `FoamStreaking`), printed by `ReportUnreadWaterFields` (`:167`). Every first regex match lies inside `<Water>` in 89/89. **Bug 2 (fixed):** `Rgb`/`Vector2OrNull` turned an unparsable component into `0f`; now the vector is null → NOT FOUND (`AmbientWater.cs:225`, `:239`, `:258`); test `WaterReaderAuditTests.AmbientColourWithAnUnparsableComponentIsAbsent`.

Engine textures (`src/IslandEditor.Viewer/Water/EngineWaterTextures.cs`, rule named file else `<stem>_0.dds`, `EngineTextureName.Read`): `effects/water/waves_small_xz.dds` (12,583,060 B) bound; `waves_small_y.dds` bound; `caustics.dds` not bound (shaders never sample); `foam01.psd`→`foam01_0.dds` bound; `effects/noise/perlin_noise.dds` bound; `effects/environment/rainsplash2_bump.dds` not bound; `duckweed.psd`/`duckweed_norm.psd`→`*_0.dds` not bound (psLake gap); `algae.psd`/`algae_norm.psd` not bound; `particles_spray2.psd`→`particles_spray2_0.dds` not bound; `effects/noise/noise01.png`→`noise01_0.dds` bound (the `.png` does not ship); `noise_3d.dds` bound. 13/13 ship and resolve.

Loader (`GameLoader.cs`, `SequenceCore --load`, 301 islands): waterfall `guid` → `assets.xml` → `.cfg` → `Config/Particles/Config/FileName` (1,753 exact), `.rdp` `TexturePath` (14), `MovieTexPath` (471, rule `TextureMip0`), `cWaterFlowTex` (34), `cWaterDetailNormTex` (34), `cWaterDetailTex` (28); 0 water refs unresolved. **Fixed 2026-11-29:** the loader now follows the two name-typed ambient fields through `GamePathTable` — `GameSessionManager/SessionSettings/GlobalAmbientName` → `ambientsettings/local/<name>.xml` (`ReferenceRule.AmbientName`) and the local document's `<GlobalName>` → `ambientsettings/global/<name>.xml` (`ReferenceRule.AmbientGlobal`). The all-island run loads **301/301** local and **301/301** global ambient documents with 0 document errors (`references.tsv`: `AmbientName 301`, `AmbientGlobal 301`), so the `<Water>` block is in the loaded graph, not only read later by `AmbientWater.Read`. `IslandSceneLoader.ReadAmbient` now parses that block into `IslandAmbient.Water` with the same reader (`AmbientWater.Parse`), so the loader's scene carries the values field for field. The one new NOT FOUND is the ambient's `TempVignettePath` (`data/graphics/effects/vignette/vignette_heat wave.psd`, named by 75 local documents): the installation ships no `vignette_heat`/`effects/vignette` path (UTF-16 scan of `file.db`), the engine's vignette pass is unimplemented, and the field is not water — a class-10 absence, reported, not substituted. Evidence: [ANNO1800-WATER-LOADER-AMBIENT-2026-11-29](../evidence/ANNO1800-WATER-LOADER-AMBIENT-2026-11-29.md).

#### E4.7 Waterfall cfg / rdp reader (RA §3)

Reader `src/IslandEditor.Sequence/WaterfallEffect.cs`, loader `src/IslandEditor.Viewer/Water/WaterfallScene.cs`. 6 configs named `*waterfall*`, 9 distinct `.rdp` named, 20 waterfall `.rdp` ship.

- cfg `MAIN/Center.*`, `Extent.*`, `Radius` (6/6) read `WaterfallEffect.cs:84-86`, not consumed. `MAIN/RenderPropertyFlags`, `Mass`, `Drag`, `MeshCenter.*`, `MeshExtent.*`, `MeshRadius` kept in `WaterfallEffect.UnreadFields` (`:72`), printed `water.waterfall.unread`; `MAIN/Sequences/SEQUENCE/*` (2/2), `MAIN/AdditionalData` (1/1), `MAIN/Models/MODEL/*` (rdm + 46 material keys incl. `cWaterFlowTex`, `cFlowSpeed`; `effects/animated/waterfall_01.cfg`, drawn by the prop path) kept.
- PARTICLE (19 emitters / 6): `FileName`, `Name`, `TimeScale`, `WindImpact`, `ReceiveShadows`, `SoftParticlesEnabled`, `EarlyPass`, `IsEmitterBound`, `UseDepthBias`, `AdaptTerrainHeight` (16), `DelayFadeOut` (16), `AlwaysVisible` (15), `DarkenAtNight` (15), `Color/x,y,z`, `Alpha`, `TextureAtlas` read `:110-151`; `EarlyPass`, `DelayFadeOut`, `AdaptTerrainHeight`, `AlwaysVisible`, `Name`, `WindImpact` (all 0/empty) no viewer consumer. `UseVeryHighDepthBias` 0 ships (`:144`, `particle.fx:218`). `ORIENTATION_TRANSFORM/Position.*`, `Rotation.*`, `Scale` (19; `:112`, `:128-130`); its `Conditions` (19, all 0) was dropped, now `WaterfallEmitter.UnreadFields` (`:178`). `DAYNIGHT_TRANSFORM/FadeTime`, `TimeSlice` (4/2; `:113`, `:131-132`) not consumed; `Conditions`, `ApplyRandomOffset` (4 each, 0) were dropped, now kept.
- rdp (20): `FrameCount`, `FrameTime`, `Looped`, `ParticleCount`, `TotalTickCount`, `SelfOcclusion`, `Lighting`, `DoSort`, `Invincible` (not consumed), `MaxScale`, `Center/xyz`, `Extents/xyz` via `WaterfallParticleSystem.Parse`; `TexturePath` 8 (other 12 `MovieTexPath`); `P_Starts`, `P_Ends`, `P_Materials`, `T_Positions`, `T_Rotations`, `T_Scales`, `T_Colors` (CDATA, lengths checked); `T_Occlusion` 1; `MaxSH/w,x,y,z` 1 in `UnreadFields` (`:509`); `Materials/Material/*` 26 materials, 12 keys (`ViewAligned`, `Order`, `ColorBoost`, `Refractive`, `WaveParticle`, `LineType`, `LineLength`, `LineTiling`, `cropUVWH/wxyz`, `Additive`, `MovieFPS`, `MovieTexPath`) via `WaterfallMaterial.Read` (`:700-710`); `Refractive`/`WaveParticle` unconsumed. The two 4-material rdp (`waterfall_falling_white_new`, `waterfall/waterfall_falling_white`) differ only in `Order`, so taking the first material loses nothing.
- Loader fixes: (1) `WaterfallFormatException` escaped the load — now caught in `WaterfallScene.TryReadEffect` (`WaterfallScene.cs:302`), test `WaterReaderAuditTests.MalformedWaterfallConfigIsSkippedNotThrown`; (2) non-waterfall streams skipped silently — now printed `water.waterfall.other-streams` (`:189`), 0 shipped; (3) unread fields printed per config (`ReportUnread`, `:321`), missing `Color` added to `water.waterfall.emitter` (`:283`), test `WaterReaderAuditTests.ShippedWaterfallEmitterKeepsItsUnreadTransformerKeys`.
- Open: filter `ConfigPath.Contains("waterfall")` excludes 45 other configs playing waterfall `.rdp` (fountains, irrigation, dams; generic particle omission `IslandPlacementAssets.cs:625`); 72 configs mention "waterfall", 27 name no waterfall `.rdp`.

#### E4.8 Inland render gates (IG, 2026-11-25 / 2026-11-26)

**Gate 1** (finished 2026-11-25 02:03:05; build `%TEMP%\claude\build-gate`, shipped inland pass default, `ISLAND_SHIPPED_INLAND=0` = old port; `tools/render-gate.ps1` 320x180; output `%TEMP%\claude\gates\render-inland`, `report.csv`): 301 frames, exit 0 on 301, DX12 301, 0 firstFail. 115 islands built water: 530 river strips, 6 lakes, 205 flow clusters, all 115 logged a draw line. Null inputs: `cCloudBoxDense` 115 (no preset names one), `cScreenReflectMap` 115, `cScreenReflectNormalMap` 115 (SSR not yet built), `cInlandWaterClusterFlowTex` 2. NOT FOUND lines: 115× `cInlandWaterHeightOffset` = 0 (object +0x68, 0 in every captured inland draw; runtime writer = river-level animation NOT FOUND); 6× every lake drawn `LakeDefault`, the `LakeType` → `LakeDefault`/`SwampDefault` mapping NOT FOUND (both run vsLake). Size classes (islands, with inland water): 64 (28,0), 128 (105,5), 192 (41,17), 256 (13,5), 320 (82,65), 384 (29,21), 768 (3,2).

**Null flow maps:** `moderate_s_05`, `moderate_s_11`, lake-only (0 rivers, 1 lake, 0 clusters). The river technique/tables were built with no river; the engine's flow pass draws rivers only (descriptor type 1, `FUN_141e41870`) and `psLake` reads no flow map → false report. Fix `Dx12Viewer.ShippedInlandWater.cs`: river technique, flow raster and dilate only when rivers exist. Re-rendered under the debug layer with `colony01_c_01` (47 rivers, 4 flow maps): no validation message.

**Lakes against ground** (`RiverMesh.LakeSurfaceReport`, from `Dx12Viewer.Water.cs`; engine draws a lake at each path point's y, `FUN_141e3f440`, offset 0; ground = `.ctt` height pages, 32 texels/WS, 0.25 WS grid):

| island | centre, size | surface y | ground inside | ground above water |
|---|---|---|---|---|
| moderate_s_05 | (81.33, 89.34), 4.27 x 5.17 | 0.86 | 1.182..2.833 | 246/246 — wholly under ground |
| moderate_s_11 | (75.14, 83.56), 4.93 x 5.47 | 0.384 | -0.452..2.074 | 137/279 |
| moderate_l_14 (+ river_01) | (116.16, 276.17), 16.77 x 16.09 | 15.445 | 14.062..20.422 | 2398/3158 |
| colony01_3rdparty04_01, scenario03_3rdparty04_01 | (125.33, 162.76), 6.86 x 5.41 | 5.298..5.302 | 3.349..12.347 | 222/384 |

The invisible `moderate_s_05` lake (13 points, 13 vertices, 11 triangles; close-up `--target 81.3,0.86,89.3 --distance 14 --pitch 50`, 0 px differ old vs shipped) is under ground in the game too — closed by data, not a viewer defect.

**Rivers against ground.** Flattened-spline ribbon (`RiverMesh.SurfaceReport`, 113 river islands): 28,640 / 31,051 centre points (92.2 %) above ground, 94.2 % above the bed of their width; mostly-buried: `campaign_moderate_pyrphorians01` (0/6, to -16.87), `colony03_3rdparty09_01` (0/3), `colony03_a01_04` (0/3), `colony03_a01_02` and `_mp` (23/72), `benchmark_island` and `campaign_moderate_enemy01_01` (10/22), `moderate_l_11` (4/7). Engine strip (`Dx12Viewer.ShippedInlandWater.ReportEngineStripAgainstGround`, `FUN_141e3fff0`, stored knots only; 113 islands at 64x36 `--no-props`, `%TEMP%\claude\strip-report`): **7,425 / 8,353 (88.9 %)** above ground over 530 rivers, 7,573 / 8,353 (90.7 %) above the bed. 11 rivers wholly under ground: `campaign_moderate_pyrphorians01` (-16.87), `colony01_m_07` and `colony01_m_07_river_01` (-3.11), `colony03_a01_04` (-2.05), `colony02_storyisland_01` (-2.03), `colony02_3rdparty10_01` (four, -0.04 to -0.39), `colony03_3rdparty09_01` (-0.18), `colony01_c_01` (-0.012). Lowest share: `colony03_a01_02` (+`_mp`) 4/23, `colony01_m_07` 6/14, `colony01_m_10` 5/11, `benchmark_island`/`campaign_moderate_enemy01_01` 4/7, `moderate_l_12` 11/17 (one knot -17.88). Shipped data, not a viewer defect. Fixed: with `--no-props` the pass stood down silently; it now uses `ShippedArchive` (set by `ViewerSession`) and prints `NF-WATER-INLAND water.inland.source`.

**Gate 2** (2026-11-26; build `%TEMP%\claude\build-gate2`, 320x180 `--warmup 2`, output `%TEMP%\claude\gates\render-ssr`): 301/301 exit 0 DX12, 0 firstFail, all size classes; 115 water islands, 530 strips, 6 lakes, 205 clusters; SSR chain (copy, trace, blur X, blur Y) on all 115, 536 inland meshes traced. Null only `cCloudBoxDense` (115). Printed gaps: `cScreenReflectResFactor` settings source NOT FOUND (115), `cInlandWaterHeightOffset` 0 (115), LakeType mapping (6).

#### E4.9 Per-island payload (WATER-AUDIT §2, generated; compacted)

Every island's grids follow the rule WaterInfos = WaterFlow = (WS/2)², World Water = RiverGrid = WS² (a row that breaks it is marked [grids]). Format: `island WS rivers/lakes/coastlines/knots/waterfalls`.

**Islands with water payload:** `moderate_3rdparty06_01` WS128 2/0/1/22/10; `moderate_c_01` WS768 22/0/3/907/270; `colony03_3rdparty09_01` WS192 1/0/1/5/0; `colony03_a01_01` WS320 0/0/1/37/0; `colony03_a01_02` WS320 2/0/1/62/0; `colony03_a01_02_mp` WS320 2/0/1/62/0; `colony03_a01_03` WS320 0/0/2/44/0; `colony03_a01_04` WS320 1/0/1/42/0; `colony03_a01_05` WS128 0/0/1/19/0; `colony03_a01_06` WS128 0/0/1/14/0; `colony03_a01_07` WS128 0/0/1/14/0; `colony03_a01_08` WS128 0/0/1/11/0; `colony02_3rdparty10_01` WS320 8/0/4/663/11; `colony02_l_01` WS320 2/0/3/92/11; `colony02_l_03` WS320 7/0/3/94/18; `colony02_l_05` WS384 2/0/3/139/11; `colony02_l_06` WS384 8/0/3/149/34; `colony02_m_02` WS320 2/0/2/82/14; `colony02_m_04` WS320 2/0/2/78/14; `colony02_m_05` WS320 2/0/2/44/6; `colony02_m_09` WS256 4/0/3/137/21; `colony02_settlement_01` WS192 3/0/2/131/18; `colony02_storyisland_01` WS192 2/0/1/90/0; `colony02_storyisland_02` WS192 0/0/1/63/0; `colony02_storyisland_03` WS192 8/0/1/193/31; `colony02_s_01` WS192 2/0/2/57/20; `colony02_s_02` WS192 1/0/2/40/16; `colony02_s_03` WS256 2/0/1/51/8; `colony02_s_05` WS192 1/0/2/42/9; `scenario02_l_01` WS320 2/0/3/116/0; `scenario02_s_01` WS192 1/0/2/57/0; `scenario02_s_02` WS192 0/0/2/29/0; `scenario03_3rdparty04_01` WS256 4/1/1/62/41; `scenario03_l_04` WS320 7/0/3/311/56; `scenario03_m_01` WS320 1/0/0/109/24; `scenario03_m_01_river_01` WS320 7/0/0/241/102; `scenario03_storyisland_02` WS128 0/0/1/3/0; `scenario03_storyisland_03` WS192 2/0/2/83/18; `scenario03_storyisland_04` WS192 3/0/2/103/26; `scenario03_storyisland_05` WS192 0/0/1/78/0; `scenario03_s_01` WS192 2/0/0/57/18; `scenario03_s_02` WS192 0/0/0/37/0; `scenario03_s_03` WS192 3/0/0/90/26; `scenario03_s_04` WS192 0/0/0/86/0; `hub_island_01` WS192 0/0/1/154/0; `hub_island_02` WS192 0/0/1/56/0; `hub_island_03` WS192 0/0/1/77/0; `trader_island_01` WS256 2/0/1/552/18; `trader_island_02` WS192 0/0/1/22/0; `colony01_c_01` WS768 48/0/5/1860/266; `colony01_l_06` WS320 1/0/2/155/0; `colony01_l_06_river_01` WS320 5/0/2/268/37; `colony01_l_07` WS320 4/0/3/172/45; `colony01_l_07_river_01` WS320 9/0/3/294/92; `colony01_l_08` WS384 0/0/5/126/0; `colony01_l_08_river_01` WS384 2/0/5/188/19; `colony01_m_07` WS320 3/0/2/109/9; `colony01_m_07_river_01` WS320 12/0/2/223/43; `colony01_m_08` WS320 0/0/3/108/0; `colony01_m_08_river_01` WS320 3/0/3/173/28; `colony01_m_09` WS320 2/0/2/87/27; `colony01_m_09_river_01` WS320 5/0/2/127/46; `colony01_m_10` WS320 2/0/2/108/13; `colony01_m_10_river_01` WS320 4/0/2/186/45; `colony01_s_05` WS192 0/0/2/17/0; `colony01_s_06` WS192 0/0/2/71/0; `colony01_s_07` WS192 0/0/1/29/0; `ggj_l_01` WS384 11/0/6/1135/64; `campaign_colony01_la_isla_01` WS320 10/0/2/283/99; `campaign_colony01_prosperity_01` WS320 8/0/2/231/66; `campaign_colony01_prologue` WS320 21/0/0/150/86; `campaign_moderate_enemy01_01` WS320 1/0/3/208/0; `campaign_moderate_player01_01` WS320 5/0/2/235/45; `campaign_moderate_pyrphorians01` WS192 1/0/0/3/0; `colony01_3rdparty04_01` WS256 4/1/1/62/41; `colony01_3rdparty05_01` WS128 0/0/1/3/14; `colony01_l_01` WS320 3/0/3/205/55; `colony01_l_01_river_01` WS320 7/0/3/269/83; `colony01_l_02` WS384 0/0/4/225/0; `colony01_l_02_river_01` WS384 4/0/4/306/78; `colony01_l_03` WS384 4/0/4/253/35; `colony01_l_03_river_01` WS384 10/0/4/378/79; `colony01_l_04` WS320 1/0/3/198/0; `colony01_l_04_river_01` WS320 7/0/3/346/56; `colony01_l_05` WS320 0/0/4/183/0; `colony01_l_05_river_01` WS320 9/0/4/404/99; `colony01_m_01` WS320 1/0/2/121/24; `colony01_m_01_river_01` WS320 7/0/2/253/102; `colony01_m_02` WS320 4/0/2/189/39; `colony01_m_02_river_01` WS320 8/0/2/268/67; `colony01_m_03` WS320 0/0/4/162/0; `colony01_m_03_river_01` WS320 7/0/4/302/88; `colony01_m_04` WS320 2/0/2/194/20; `colony01_m_04_river_01` WS320 6/0/2/312/76; `colony01_m_05` WS320 5/0/2/171/52; `colony01_m_05_river_01` WS320 10/0/2/303/99; `colony01_m_06` WS320 0/0/2/118/0; `colony01_m_06_river_01` WS320 5/0/2/230/30; `colony01_s_01` WS192 2/0/2/83/18; `colony01_s_02` WS192 0/0/1/42/0; `colony01_s_03` WS192 3/0/2/103/26; `colony01_s_04` WS192 0/0/1/92/0; `community_island` WS320 1/0/3/143/9; `community_island_river_01` WS320 5/0/3/236/55; `moderate_3rdparty02_01` WS128 1/0/1/6/0; `moderate_3rdparty03_01` WS192 1/0/1/17/9; `moderate_3rdparty07_01` WS128 0/0/1/3/0; `moderate_3rdparty08_01` WS128 3/0/1/57/21; `moderate_l_01` WS384 2/0/3/202/20; `moderate_l_01_river_01` WS384 5/0/3/271/52; `moderate_l_02` WS320 0/0/3/187/0; `moderate_l_02_river_01` WS320 3/0/3/253/31; `moderate_l_03` WS384 1/0/3/178/0; `moderate_l_03_river_01` WS384 6/0/3/284/63; `moderate_l_04` WS384 0/0/3/200/0; `moderate_l_04_river_01` WS384 3/0/3/282/70; `moderate_l_05` WS384 0/0/3/193/0; `moderate_l_05_river_01` WS384 2/0/3/217/29; `moderate_l_06` WS384 0/0/3/131/0; `moderate_l_06_river_01` WS384 2/0/3/206/36; `moderate_l_07` WS320 0/0/3/149/0; `moderate_l_07_river_01` WS320 3/0/3/264/19; `moderate_l_08` WS320 0/0/3/229/0; `moderate_l_08_river_01` WS320 7/0/3/359/54; `moderate_l_09` WS320 6/0/3/225/111; `moderate_l_09_river_01` WS320 10/0/3/294/137; `moderate_l_10` WS384 1/0/3/188/22; `moderate_l_10_river_01` WS384 8/0/3/334/99; `moderate_l_11` WS384 1/0/3/213/0; `moderate_l_11_river_01` WS384 15/0/3/338/143; `moderate_l_12` WS384 4/0/4/209/28; `moderate_l_12_river_01` WS384 8/0/4/271/89; `moderate_l_13` WS320 0/0/4/253/0; `moderate_l_13_river_01` WS320 3/0/4/300/41; `moderate_l_14` WS384 1/1/3/192/15; `moderate_l_14_river_01` WS384 14/1/3/430/175; `moderate_m_01` WS320 0/0/2/136/0; `moderate_m_01_river_01` WS320 1/0/2/162/15; `moderate_m_02` WS320 0/0/3/122/0; `moderate_m_02_river_01` WS320 7/0/3/191/53; `moderate_m_03` WS320 2/0/2/147/29; `moderate_m_03_river_01` WS320 4/0/2/206/72; `moderate_m_04` WS320 1/0/3/134/8; `moderate_m_04_river_01` WS320 3/0/3/165/29; `moderate_m_05` WS320 0/0/2/110/0; `moderate_m_05_river_01` WS320 1/0/2/156/23; `moderate_m_06` WS320 1/0/3/188/8; `moderate_m_06_river_01` WS320 5/0/3/294/49; `moderate_m_07` WS320 0/0/2/113/0; `moderate_m_07_river_01` WS320 3/0/2/161/29; `moderate_m_08` WS320 0/0/2/117/0; `moderate_m_08_river_01` WS320 2/0/2/145/14; `moderate_m_09` WS320 0/0/2/170/0; `moderate_m_09_river_01` WS320 1/0/2/197/35; `moderate_s_01` WS128 0/0/1/59/0; `moderate_s_02` WS192 0/0/2/110/0; `moderate_s_03` WS192 2/0/1/52/11; `moderate_s_04` WS128 0/0/2/63/0; `moderate_s_05` WS128 0/1/1/23/0; `moderate_s_06` WS192 0/0/2/64/0; `moderate_s_07` WS128 0/0/1/51/0; `moderate_s_08` WS128 0/0/2/46/0; `moderate_s_09` WS128 0/0/1/72/0; `moderate_s_10` WS192 0/0/2/86/0; `moderate_s_11` WS128 0/1/1/56/0; `moderate_s_12` WS128 0/0/1/5/0; `benchmark_island` WS320 1/0/3/207/0

**WS 64, no splines/waterfalls (28):** `moderate_dst_08`, `moderate_dst_09`, `moderate_dst_10`, `colony03_d_01`, `colony03_d_02`, `colony03_d_03`, `colony03_d_04`, `colony03_d_05`, `colony03_d_06`, `colony03_d_07`, `colony03_d_08`, `colony03_d_09`, `colony03_d_10`, `colony03_d_11`, `colony03_d_12`, `colony03_d_13`, `colony03_d_14`, `colony03_d_15`, `colony03_d_16`, `colony03_d_17`, `colony03_d_18`, `scenario03_d_07`, `colony01_dggj_02`, `colony01_dggj_03`, `colony01_d_07`, `moderate_d_01`, `moderate_d_02`, `moderate_d_04`

**WS 128, no splines/waterfalls (87):** `moderate_dst_02`, `moderate_dst_03`, `moderate_dst_11`, `colony02_d_01`, `colony02_d_02`, `colony02_d_03`, `colony02_d_04`, `colony02_d_05`, `colony02_d_06`, `colony02_d_07`, `colony02_d_08`, `colony02_d_09`, `colony02_d_10`, `scenario02_d_01`, `scenario02_d_02`, `scenario02_d_03`, `scenario02_d_05`, `scenario02_d_06`, `scenario02_d_07`, `scenario02_d_08`, `scenario02_d_09`, `scenario02_d_10`, `scenario02_d_11`, `scenario03_d_01`, `scenario03_d_01_aa`, `scenario03_d_02`, `scenario03_d_02_aa`, `scenario03_d_03`, `scenario03_d_04`, `scenario03_d_04_aa`, `scenario03_d_05`, `scenario03_d_09`, `scenario03_d_10`, `scenario03_d_11`, `scenario03_d_12`, `scenario03_d_12_aa`, `scenario03_d_13`, `scenario03_d_14`, `scenario03_d_15`, `scenario03_d_16`, `scenario03_d_17`, `scenario03_d_17_aa`, `scenario03_d_18`, `scenario03_d_19`, `scenario03_d_20`, `scenario03_d_20_aa`, `scenario03_storyisland_01`, `colony01_dggj_01`, `colony01_dggj_04`, `colony01_dggj_05`, `colony01_dggj_06`, `colony01_dggj_07`, `colony01_dggj_08`, `colony01_dggj_09`, `colony01_dggj_10`, `colony01_dggj_11`, `colony01_d_01`, `colony01_d_02`, `colony01_d_03`, `colony01_d_04`, `colony01_d_05`, `colony01_d_06`, `colony01_d_08`, `colony01_d_09`, `colony01_d_10`, `colony01_d_11`, `colony01_d_12`, `colony01_d_13`, `colony01_d_14`, `colony01_d_15`, `colony01_d_16`, `colony01_d_17`, `colony01_d_18`, `colony01_d_19`, `colony01_d_20`, `moderate_d_03`, `moderate_d_05`, `moderate_d_06`, `moderate_d_07`, `moderate_d_08`, `moderate_d_09`, `moderate_d_10`, `moderate_d_11`, `moderate_d_12`, `moderate_d_13`, `moderate_d_14`, `moderate_d_15`

**WS 192, no splines/waterfalls (7):** `moderate_dst_01`, `moderate_dst_04`, `moderate_dst_05`, `moderate_dst_06`, `moderate_dst_07`, `scenario02_blocker_01`, `campaign_colony01_burnt_island_01`

**WS 256, no splines/waterfalls (8):** `moderate_battlesite_01`, `moderate_battlesite_02`, `moderate_battlesite_03`, `moderate_encounter_01`, `colony03_a02_01`, `colony03_a02_02`, `colony03_a02_03`, `colony03_a02_04`

**WS 320, no splines/waterfalls (1):** `moderate_strandedsailor_01`

**WS 384, no splines/waterfalls (2):** `campaign_colony01_atoll_01`, `campaign_colony01_prologue_deco`

**WS 768, no splines/waterfalls (1):** `colony03_a03_01`

#### E4.10 Islands with placed splines (WATER-AUDIT §3, generated; compacted)

Format: `island` rivers/knots/lakes/coastlines, river width min..max, River WaterColor Int32(s).

`moderate_3rdparty06_01` 2/22/0/1 w 0.522..10 c -13684722; `moderate_c_01` 22/907/0/3 w 0.99..184.854 c -16573390; `colony03_3rdparty09_01` 1/5/0/1 w 10..12.91 c -16573390; `colony03_a01_01` 0/37/0/1 w —..— c —; `colony03_a01_02` 2/62/0/1 w 1.169..23.276 c -16573390 -15195346; `colony03_a01_02_mp` 2/62/0/1 w 1.169..23.276 c -16573390 -15195346; `colony03_a01_03` 0/44/0/2 w —..— c —; `colony03_a01_04` 1/42/0/1 w 13.912..23.445 c -16573390; `colony03_a01_05` 0/19/0/1 w —..— c —; `colony03_a01_06` 0/14/0/1 w —..— c —; `colony03_a01_07` 0/14/0/1 w —..— c —; `colony03_a01_08` 0/11/0/1 w —..— c —; `colony02_3rdparty10_01` 8/663/0/4 w 2.234..15.949 c -14600374 -16573390; `colony02_l_01` 2/92/0/3 w 1.457..21.562 c -14600374; `colony02_l_03` 7/94/0/3 w 0.855..71.59 c -14600374 -16573390; `colony02_l_05` 2/139/0/3 w 0.998..13.254 c -14600374; `colony02_l_06` 8/149/0/3 w 0.624..13.893 c -14600374 -16573390; `colony02_m_02` 2/82/0/2 w 1.51..26.437 c -14600374; `colony02_m_04` 2/78/0/2 w 1.748..10 c -14600374 -16573390; `colony02_m_05` 2/44/0/2 w 1.709..29.565 c -14600374; `colony02_m_09` 4/137/0/3 w 0.921..33.332 c -14600374; `colony02_settlement_01` 3/131/0/2 w 0.412..10 c -14600374 -12632257; `colony02_storyisland_01` 2/90/0/1 w 0.64..9.012 c -12632257 -16573390; `colony02_storyisland_02` 0/63/0/1 w —..— c —; `colony02_storyisland_03` 8/193/0/1 w 0.367..26.39 c -13014105 -11970252 -14600374 -9132318; `colony02_s_01` 2/57/0/2 w 0.412..7.701 c -14600374; `colony02_s_02` 1/40/0/2 w 1.219..7.451 c -14600374; `colony02_s_03` 2/51/0/1 w 1.233..23.576 c -14600374; `colony02_s_05` 1/42/0/2 w 1.08..10 c -14600374; `scenario02_l_01` 2/116/0/3 w 1.868..18.805 c -3512039; `scenario02_s_01` 1/57/0/2 w 1.424..7.749 c -3512039; `scenario02_s_02` 0/29/0/2 w —..— c —; `scenario03_3rdparty04_01` 4/62/1/1 w 0.675..10 c -16573390 321C03FF; `scenario03_l_04` 7/311/0/3 w 2.206..12.364 c -1339876 -15557966; `scenario03_m_01` 1/109/0/0 w 1.395..2.702 c -16573390; `scenario03_m_01_river_01` 7/241/0/0 w 1.034..10 c -15557966 -16573390; `scenario03_storyisland_02` 0/3/0/1 w —..— c —; `scenario03_storyisland_03` 2/83/0/2 w 1.126..10 c -16573390; `scenario03_storyisland_04` 3/103/0/2 w 1.031..5.53 c -16573390; `scenario03_storyisland_05` 0/78/0/1 w —..— c —; `scenario03_s_01` 2/57/0/0 w 1.126..10 c -16573390; `scenario03_s_03` 3/90/0/0 w 1.031..5.53 c -16573390; `hub_island_01` 0/154/0/1 w —..— c —; `hub_island_02` 0/56/0/1 w —..— c —; `hub_island_03` 0/77/0/1 w —..— c —; `trader_island_01` 2/552/0/1 w 1.034..10 c -15557966; `trader_island_02` 0/22/0/1 w —..— c —; `colony01_c_01` 48/1860/0/5 w 1.838..91.177 c -15557966; `colony01_l_06` 1/155/0/2 w 6.968..12.364 c -15557966; `colony01_l_06_river_01` 5/268/0/2 w 2.206..12.364 c -1339876 -15557966; `colony01_l_07` 4/172/0/3 w 1.442..8.073 c -15557966; `colony01_l_07_river_01` 9/294/0/3 w 1.442..10 c -15557966 -16573390; `colony01_l_08` 0/126/0/5 w —..— c —; `colony01_l_08_river_01` 2/188/0/5 w 2.4..10 c -1339876; `colony01_m_07` 3/109/0/2 w 1.02..2.512 c -16573390; `colony01_m_07_river_01` 12/223/0/2 w 0.873..61.206 c -16573390 -15557966; `colony01_m_08` 0/108/0/3 w —..— c —; `colony01_m_08_river_01` 3/173/0/3 w 2.781..10 c -1339876; `colony01_m_09` 2/87/0/2 w 2.296..8.073 c -15557966; `colony01_m_09_river_01` 5/127/0/2 w 2.296..10 c -15557966 -16573390; `colony01_m_10` 2/108/0/2 w 1.447..5.978 c -15557966; `colony01_m_10_river_01` 4/186/0/2 w 1.447..10 c -15557966; `colony01_s_05` 0/17/0/2 w —..— c —; `colony01_s_06` 0/71/0/2 w —..— c —; `colony01_s_07` 0/29/0/1 w —..— c —; `ggj_l_01` 11/1135/0/6 w 0.103..35.294 c -16225917 -15557966 -15464446 -16573390; `campaign_colony01_la_isla_01` 10/283/0/2 w 1.442..10 c -15557966 -16573390; `campaign_colony01_prosperity_01` 8/231/0/2 w 1.33..11.229 c -15557966; `campaign_colony01_prologue` 21/150/0/0 w 1.38..35.662 c -220104 -16573390 -5214925 -16376269; `campaign_moderate_enemy01_01` 1/208/0/3 w 1.181..2.983 c -10855364; `campaign_moderate_player01_01` 5/235/0/2 w 0.768..10 c -16573390; `campaign_moderate_pyrphorians01` 1/3/0/0 w 10..10 c -16573390; `colony01_3rdparty04_01` 4/62/1/1 w 0.675..10 c -16573390 321C03FF; `colony01_3rdparty05_01` 0/3/0/1 w —..— c —; `colony01_l_01` 3/205/0/3 w 1.841..28.313 c -15557966; `colony01_l_01_river_01` 7/269/0/3 w 1.841..28.313 c -1339876 -15557966; `colony01_l_02` 0/225/0/4 w —..— c —; `colony01_l_02_river_01` 4/306/0/4 w 2.128..16.763 c -1339876; `colony01_l_03` 4/253/0/4 w 2.026..30.411 c -16573390 -15557966; `colony01_l_03_river_01` 10/378/0/4 w 1.273..30.411 c -16573390 -15557966 -1339876; `colony01_l_04` 1/198/0/3 w 6.968..12.364 c -15557966; `colony01_l_04_river_01` 7/346/0/3 w 2.206..12.364 c -15557966 -1339876; `colony01_l_05` 0/183/0/4 w —..— c —; `colony01_l_05_river_01` 9/404/0/4 w 1.17..11.294 c -1339876; `colony01_m_01` 1/121/0/2 w 1.395..2.702 c -16573390; `colony01_m_01_river_01` 7/253/0/2 w 1.034..10 c -16573390 -15557966; `colony01_m_02` 4/189/0/2 w 1.445..11.229 c -15557966; `colony01_m_02_river_01` 8/268/0/2 w 1.33..11.229 c -15557966 -16573390; `colony01_m_03` 0/162/0/4 w —..— c —; `colony01_m_03_river_01` 7/302/0/4 w 1.303..15.256 c -1339876; `colony01_m_04` 2/194/0/2 w 3.134..14.552 c -15557966; `colony01_m_04_river_01` 6/312/0/2 w 1.546..14.552 c -15557966; `colony01_m_05` 5/171/0/2 w 1.442..8.073 c -15557966; `colony01_m_05_river_01` 10/303/0/2 w 1.442..10 c -15557966 -16573390; `colony01_m_06` 0/118/0/2 w —..— c —; `colony01_m_06_river_01` 5/230/0/2 w 1.323..10.606 c -1339876; `colony01_s_01` 2/83/0/2 w 1.126..10 c -16573390; `colony01_s_02` 0/42/0/1 w —..— c —; `colony01_s_03` 3/103/0/2 w 1.031..5.53 c -16573390; `colony01_s_04` 0/92/0/1 w —..— c —; `community_island` 1/143/0/3 w 1.667..9.657 c -16573390; `community_island_river_01` 5/236/0/3 w 1.038..10.583 c -16573390; `moderate_3rdparty02_01` 1/6/0/1 w 5.403..14.608 c -16573390; `moderate_3rdparty03_01` 1/17/0/1 w 1.498..8.083 c -16573390; `moderate_3rdparty07_01` 0/3/0/1 w —..— c —; `moderate_3rdparty08_01` 3/57/0/1 w 0.733..4.703 c —; `moderate_l_01` 2/202/0/3 w 1.453..10.697 c -16573390; `moderate_l_01_river_01` 5/271/0/3 w 1.453..11.329 c -16573390; `moderate_l_02` 0/187/0/3 w —..— c —; `moderate_l_02_river_01` 3/253/0/3 w 0.768..10 c -16573390; `moderate_l_03` 1/178/0/3 w —..— c -16573390; `moderate_l_03_river_01` 6/284/0/3 w 1.298..8.118 c -16573390; `moderate_l_04` 0/200/0/3 w —..— c —; `moderate_l_04_river_01` 3/282/0/3 w 0.993..11.68 c -16573390; `moderate_l_05` 0/193/0/3 w —..— c —; `moderate_l_05_river_01` 2/217/0/3 w 2.145..10 c -16573390; `moderate_l_06` 0/131/0/3 w —..— c —; `moderate_l_06_river_01` 2/206/0/3 w 1.445..10.26 c -16573390; `moderate_l_07` 0/149/0/3 w —..— c —; `moderate_l_07_river_01` 3/264/0/3 w 1.508..22.551 c -16573390; `moderate_l_08` 0/229/0/3 w —..— c —; `moderate_l_08_river_01` 7/359/0/3 w 0.63..10.157 c -16573390; `moderate_l_09` 6/225/0/3 w 0.655..12.094 c -16573390; `moderate_l_09_river_01` 10/294/0/3 w 0.655..32.652 c -16573390; `moderate_l_10` 1/188/0/3 w 1.145..9.709 c -16573390; `moderate_l_10_river_01` 8/334/0/3 w 1.145..15.68 c -16573390; `moderate_l_11` 1/213/0/3 w 2.519..2.978 c -16573390; `moderate_l_11_river_01` 15/338/0/3 w 1.837..19.506 c -16573390; `moderate_l_12` 4/209/0/4 w 1.168..13.205 c -16573390; `moderate_l_12_river_01` 8/271/0/4 w 1.168..15.247 c -16573390; `moderate_l_13` 0/253/0/4 w —..— c —; `moderate_l_13_river_01` 3/300/0/4 w 1.355..15.488 c -16573390; `moderate_l_14` 1/192/1/3 w 4..7.328 c —; `moderate_l_14_river_01` 14/430/1/3 w 0.484..19.228 c -16573390; `moderate_m_01` 0/136/0/2 w —..— c —; `moderate_m_01_river_01` 1/162/0/2 w 1.655..13.156 c -16573390; `moderate_m_02` 0/122/0/3 w —..— c —; `moderate_m_02_river_01` 7/191/0/3 w 1.504..10 c -16573390; `moderate_m_03` 2/147/0/2 w 0.986..10.555 c -16573390; `moderate_m_03_river_01` 4/206/0/2 w 0.986..10.555 c -16573390; `moderate_m_04` 1/134/0/3 w 1.169..10.143 c -16573390; `moderate_m_04_river_01` 3/165/0/3 w 1.168..10.143 c -16573390; `moderate_m_05` 0/110/0/2 w —..— c —; `moderate_m_05_river_01` 1/156/0/2 w 0.873..10 c -16573390; `moderate_m_06` 1/188/0/3 w 1.293..5.336 c -16573390; `moderate_m_06_river_01` 5/294/0/3 w 0.979..10 c -16573390; `moderate_m_07` 0/113/0/2 w —..— c —; `moderate_m_07_river_01` 3/161/0/2 w 1.155..15.048 c -16573390; `moderate_m_08` 0/117/0/2 w —..— c —; `moderate_m_08_river_01` 2/145/0/2 w 3.674..24.745 c -16573390; `moderate_m_09` 0/170/0/2 w —..— c —; `moderate_m_09_river_01` 1/197/0/2 w 2.329..10 c -16573390; `moderate_s_01` 0/59/0/1 w —..— c —; `moderate_s_02` 0/110/0/2 w —..— c —; `moderate_s_03` 2/52/0/1 w 0.679..11.479 c -16573390; `moderate_s_04` 0/63/0/2 w —..— c —; `moderate_s_05` 0/23/1/1 w —..— c —; `moderate_s_06` 0/64/0/2 w —..— c —; `moderate_s_07` 0/51/0/1 w —..— c —; `moderate_s_08` 0/46/0/2 w —..— c —; `moderate_s_09` 0/72/0/1 w —..— c —; `moderate_s_10` 0/86/0/2 w —..— c —; `moderate_s_11` 0/56/1/1 w —..— c —; `moderate_s_12` 0/5/0/1 w —..— c —; `benchmark_island` 1/207/0/3 w 1.181..2.983 c -10855364

#### E4.11 Waterfall placements (WATER-AUDIT §4, generated; compacted)

Format: `island` placed: family×count (V = `waterfall [VisualObject]`, other names are `Spot_Waterfall_* [AudioSpots]` with the prefix dropped, or as shipped).

`moderate_3rdparty06_01` 10: V ×7, Small_Top ×1, Mid_Stream ×1, Mid_Top ×1; `moderate_c_01` 270: V ×224, Mid_Bottom ×16, Mid_Stream ×9, Small_Bottom ×9, Small_Stream ×6, Big_Bottom ×4, Big_Top ×1, Big_Stream ×1; `colony02_3rdparty10_01` 11: V ×8, Small_Bottom ×3; `colony02_l_01` 11: V ×8, Big_Stream ×1, Big_Bottom ×1, Mid_Stream ×1; `colony02_l_03` 18: V ×14, Mid_Stream ×3, Big_Bottom ×1; `colony02_l_05` 11: V ×7, Mid_Stream ×2, Mid_Top ×1, Mid_Bottom ×1; `colony02_l_06` 34: V ×31, Big_Bottom ×1, Mid_Bottom ×1, Mid_Stream ×1; `colony02_m_02` 14: V ×11, Mid_Stream ×2, Mid_Bottom ×1; `colony02_m_04` 14: V ×12, Mid_Top ×1, Mid_Stream ×1; `colony02_m_05` 6: V ×5, Mid_Bottom ×1; `colony02_m_09` 21: V ×14, Mid_Stream ×3, Mid_Bottom ×2, Big_Bottom ×1, Big_Top ×1; `colony02_settlement_01` 18: V ×16, Mid_Top ×1, Mid_Bottom ×1; `colony02_storyisland_03` 31: V ×26, Small_Bottom ×3, Small_Top ×2; `colony02_s_01` 20: V ×18, Mid_Stream ×1, Small_Bottom ×1; `colony02_s_02` 16: V ×13, Mid_Bottom ×1, Mid_Top ×1, Mid_Stream ×1; `colony02_s_03` 8: V ×6, Small_Top ×2; `colony02_s_05` 9: V ×7, Mid_Stream ×1, Mid_Bottom ×1; `scenario03_3rdparty04_01` 41: V ×20, Small_Top ×4, Small_Bottom ×4, Small_Stream ×4, Mid_Bottom ×3, Mid_Top ×3, Mid_Stream ×3; `scenario03_l_04` 56: V ×34, Small_Bottom ×4, Small_Top ×4, Small_Stream ×4, Addon_Splashes ×3, Addon_Soft_Water ×1, Mid_Stream ×1, Big_Stream ×1, Big_Top ×1, Big_Bottom ×1, Mid_Top ×1, Mid_Bottom ×1; `scenario03_m_01` 24: V ×14, Addon_Splashes ×1, Small_Bottom ×1, Big_Stream ×1, Big_Bottom ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1, Small_Top ×1, Small_Stream ×1, Big_Top ×1; `scenario03_m_01_river_01` 102: V ×59, Small_Bottom ×9, Small_Top ×9, Small_Stream ×9, Mid_Top ×3, Mid_Bottom ×3, Mid_Stream ×3, Big_Stream ×2, Big_Bottom ×2, Big_Top ×2, Addon_Splashes ×1; `scenario03_storyisland_03` 18: V ×9, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2, Small_Bottom ×1, Small_Top ×1, Small_Stream ×1; `scenario03_storyisland_04` 26: V ×12, Mid_Top ×2, Small_Bottom ×2, Mid_Bottom ×2, Mid_Stream ×2, Small_Top ×2, Small_Stream ×2, Addon_Soft_Water ×2; `scenario03_s_01` 18: V ×9, Mid_Stream ×2, Mid_Bottom ×2, Mid_Top ×2, Small_Bottom ×1, Small_Top ×1, Small_Stream ×1; `scenario03_s_03` 26: V ×12, Mid_Top ×2, Small_Bottom ×2, Mid_Bottom ×2, Mid_Stream ×2, Small_Top ×2, Small_Stream ×2, Addon_Soft_Water ×2; `trader_island_01` 18: V ×12, Big_Bottom ×1, Big_Stream ×1, Small_Top ×1, Small_Bottom ×1, Small_Stream ×1, Big_Top ×1; `colony01_c_01` 266: V ×230, Mid_Top ×15, Mid_Bottom ×13, Small_Bottom ×8; `colony01_l_06_river_01` 37: V ×22, Addon_Splashes ×3, Small_Bottom ×2, Small_Stream ×2, Small_Top ×2, Mid_Top ×1, Big_Top ×1, Big_Bottom ×1, Big_Stream ×1, Mid_Bottom ×1, Mid_Stream ×1; `colony01_l_07` 45: V ×24, Small_Stream ×3, Small_Bottom ×3, Small_Top ×3, Big_Stream ×2, Mid_Stream ×2, Big_Top ×2, Big_Bottom ×2, Mid_Bottom ×2, Mid_Top ×2; `colony01_l_07_river_01` 92: V ×50, Small_Top ×9, Small_Stream ×9, Small_Bottom ×9, Addon_Splashes ×3, Big_Stream ×2, Mid_Stream ×2, Big_Top ×2, Big_Bottom ×2, Mid_Bottom ×2, Mid_Top ×2; `colony01_l_08_river_01` 19: V ×12, Small_Top ×2, Small_Stream ×2, Small_Bottom ×2, Addon_Splashes ×1; `colony01_m_07` 9: V ×9; `colony01_m_07_river_01` 43: V ×23, `Waterfall_Sound [VisualSoundEmitter]` ×20; `colony01_m_08_river_01` 28: V ×19, Small_Top ×2, Small_Stream ×2, Small_Bottom ×2, Big_Top ×1, Big_Bottom ×1, Big_Stream ×1; `colony01_m_09` 27: V ×18, Big_Bottom ×1, Big_Stream ×1, Big_Top ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1, Small_Top ×1, Small_Bottom ×1, Small_Stream ×1; `colony01_m_09_river_01` 46: V ×30, Small_Top ×3, Small_Bottom ×3, Small_Stream ×3, Big_Bottom ×1, Big_Stream ×1, Big_Top ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1, Addon_Splashes ×1; `colony01_m_10` 13: V ×7, Mid_Stream ×1, Mid_Top ×1, Mid_Bottom ×1, Small_Stream ×1, Small_Top ×1, Small_Bottom ×1; `colony01_m_10_river_01` 45: V ×25, Small_Stream ×5, Small_Top ×5, Small_Bottom ×5, Addon_Splashes ×2, Mid_Stream ×1, Mid_Top ×1, Mid_Bottom ×1; `ggj_l_01` 64: V ×46, Small_Bottom ×5, Small_Stream ×5, Small_Top ×5, Big_Bottom ×1, Big_Stream ×1, Big_Top ×1; `campaign_colony01_la_isla_01` 99: V ×54, Small_Stream ×10, Small_Top ×10, Small_Bottom ×10, Addon_Splashes ×3, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2, Big_Bottom ×2, Big_Stream ×2, Big_Top ×2; `campaign_colony01_prosperity_01` 66: V ×37, Mid_Bottom ×4, Mid_Stream ×4, Mid_Top ×4, Small_Top ×3, Small_Bottom ×3, Small_Stream ×3, Big_Stream ×2, Big_Bottom ×2, Addon_Splashes ×2, Big_Top ×2; `campaign_colony01_prologue` 86: V ×44, Mid_Top ×9, Mid_Stream ×9, Mid_Bottom ×9, Big_Bottom ×4, Big_Top ×4, Big_Stream ×4, Small_Bottom ×1, Small_Top ×1, Small_Stream ×1; `campaign_moderate_player01_01` 45: V ×27, Mid_Stream ×3, Mid_Top ×3, Mid_Bottom ×3, Addon_Splashes ×3, Big_Top ×2, Big_Bottom ×2, Big_Stream ×2; `colony01_3rdparty04_01` 41: V ×20, Small_Bottom ×4, Small_Stream ×4, Small_Top ×4, Mid_Bottom ×3, Mid_Stream ×3, Mid_Top ×3; `colony01_3rdparty05_01` 14: V ×8, Mid_Stream ×2, Mid_Top ×2, Mid_Bottom ×2; `colony01_l_01` 55: V ×31, Small_Stream ×7, Small_Bottom ×7, Small_Top ×7, Big_Stream ×1, Big_Top ×1, Big_Bottom ×1; `colony01_l_01_river_01` 83: V ×46, Small_Stream ×8, Small_Bottom ×8, Small_Top ×8, Mid_Stream ×4, Mid_Bottom ×4, Mid_Top ×2, Big_Stream ×1, Big_Top ×1, Big_Bottom ×1; `colony01_l_02_river_01` 78: V ×49, Small_Bottom ×6, Small_Stream ×6, Small_Top ×6, Mid_Top ×3, Mid_Stream ×3, Mid_Bottom ×2, Big_Stream ×1, Big_Bottom ×1, Big_Top ×1; `colony01_l_03` 35: V ×17, Big_Top ×2, Small_Top ×2, Small_Bottom ×2, Small_Stream ×2, Mid_Top ×2, Mid_Stream ×2, Mid_Bottom ×2, Big_Bottom ×2, Big_Stream ×2; `colony01_l_03_river_01` 79: V ×42, Small_Bottom ×7, Small_Top ×7, Small_Stream ×7, Mid_Top ×3, Mid_Stream ×3, Mid_Bottom ×3, Big_Top ×2, Big_Bottom ×2, Big_Stream ×2, Addon_Splashes ×1; `colony01_l_04_river_01` 56: V ×34, Small_Top ×4, Small_Bottom ×4, Small_Stream ×4, Addon_Splashes ×3, Big_Stream ×1, Big_Top ×1, Big_Bottom ×1, Addon_Soft_Water ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1; `colony01_l_05_river_01` 99: V ×67, Mid_Top ×5, Mid_Bottom ×5, Mid_Stream ×5, Addon_Splashes ×4, Small_Bottom ×3, Small_Stream ×3, Small_Top ×3, Big_Top ×1, Addon_Soft_Water ×1, Big_Bottom ×1, Big_Stream ×1; `colony01_m_01` 24: V ×14, Small_Bottom ×1, Big_Stream ×1, Big_Bottom ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1, Small_Top ×1, Small_Stream ×1, Big_Top ×1, Addon_Splashes ×1; `colony01_m_01_river_01` 102: V ×59, Small_Top ×9, Small_Bottom ×9, Small_Stream ×9, Mid_Top ×3, Mid_Bottom ×3, Mid_Stream ×3, Big_Stream ×2, Big_Bottom ×2, Big_Top ×2, Addon_Splashes ×1; `colony01_m_02` 39: V ×20, Big_Bottom ×3, Big_Top ×3, Big_Stream ×3, Small_Top ×2, Small_Stream ×2, Small_Bottom ×2, Mid_Top ×1, Mid_Stream ×1, Addon_Splashes ×1, Mid_Bottom ×1; `colony01_m_02_river_01` 67: V ×38, Big_Bottom ×4, Small_Top ×4, Small_Stream ×4, Small_Bottom ×4, Big_Top ×4, Big_Stream ×4, Addon_Splashes ×2, Mid_Top ×1, Mid_Stream ×1, Mid_Bottom ×1; `colony01_m_03_river_01` 88: V ×60, Small_Top ×4, Small_Bottom ×4, Small_Stream ×4, Big_Top ×4, Big_Stream ×4, Big_Bottom ×4, Addon_Splashes ×1, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1; `colony01_m_04` 20: V ×12, Addon_Splashes ×2, Mid_Top ×2, Mid_Bottom ×2, Mid_Stream ×2; `colony01_m_04_river_01` 76: V ×46, Small_Top ×6, Small_Bottom ×6, Small_Stream ×6, Addon_Splashes ×3, Mid_Top ×3, Mid_Bottom ×3, Mid_Stream ×3; `colony01_m_05` 52: V ×28, Small_Stream ×4, Small_Top ×4, Small_Bottom ×4, Mid_Bottom ×2, Big_Top ×2, Mid_Stream ×2, Big_Stream ×2, Big_Bottom ×2, Mid_Top ×2; `colony01_m_05_river_01` 99: V ×54, Small_Stream ×10, Small_Top ×10, Small_Bottom ×10, Addon_Splashes ×3, Mid_Bottom ×2, Big_Top ×2, Mid_Stream ×2, Big_Stream ×2, Big_Bottom ×2, Mid_Top ×2; `colony01_m_06_river_01` 30: V ×19, Small_Top ×2, Small_Bottom ×2, Addon_Splashes ×2, Small_Stream ×2, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1; `colony01_s_01` 18: V ×9, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2, Small_Stream ×1, Small_Bottom ×1, Small_Top ×1; `colony01_s_03` 26: V ×12, Addon_Soft_Water ×2, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2, Small_Top ×2, Small_Stream ×2, Small_Bottom ×2; `community_island` 9: V ×9; `community_island_river_01` 55: V ×40, Small_Bottom ×3, Small_Stream ×3, Small_Top ×3, Mid_Stream ×2, Mid_Bottom ×2, Mid_Top ×2; `moderate_3rdparty03_01` 9: V ×9; `moderate_3rdparty08_01` 21: V ×17, Mid_Bottom ×2, Mid_Top ×1, Mid_Stream ×1; `moderate_l_01` 20: V ×8, Small_Stream ×3, Small_Bottom ×3, Small_Top ×3, Mid_Stream ×1, Mid_Bottom ×1, Mid_Top ×1; `moderate_l_01_river_01` 52: V ×21, Small_Stream ×6, Small_Bottom ×6, Small_Top ×6, Addon_Soft_Water ×4, Mid_Bottom ×2, Mid_Stream ×2, Mid_Top ×2, Big_Bottom ×1, Big_Top ×1, Big_Stream ×1; `moderate_l_02_river_01` 31: V ×18, Addon_Splashes ×4, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2, Small_Bottom ×1, Small_Stream ×1, Small_Top ×1; `moderate_l_03_river_01` 63: V ×33, Small_Bottom ×8, Small_Stream ×7, Small_Top ×7, Addon_Splashes ×2, Mid_Bottom ×2, Mid_Top ×2, Mid_Stream ×2; `moderate_l_04_river_01` 70: V ×44, Small_Stream ×9, Small_Top ×6, Small_Bottom ×5, Mid_Top ×2, Mid_Stream ×2, Mid_Bottom ×2; `moderate_l_05_river_01` 29: V ×19, Small_Top ×2, Small_Bottom ×2, Small_Stream ×2, Big_Bottom ×1, Big_Top ×1, Addon_Splashes ×1, Big_Stream ×1; `moderate_l_06_river_01` 36: V ×23, Addon_Splashes ×4, Small_Bottom ×2, Small_Stream ×2, Small_Top ×2, Big_Stream ×1, Big_Top ×1, Big_Bottom ×1; `moderate_l_07_river_01` 19: V ×9, Small_Stream ×3, Small_Top ×3, Small_Bottom ×3, Addon_Splashes ×1; `moderate_l_08_river_01` 54: V ×33, Mid_Stream ×4, Mid_Top ×4, Mid_Bottom ×4, Addon_Splashes ×3, Big_Top ×1, Small_Stream ×1, Big_Bottom ×1, Small_Top ×1, Big_Stream ×1, Small_Bottom ×1; `moderate_l_09` 111: V ×80, Small_Bottom ×5, Small_Top ×5, Small_Stream ×5, Mid_Bottom ×4, Mid_Stream ×4, Mid_Top ×4, Addon_Splashes ×1, Big_Top ×1, Big_Bottom ×1, Big_Stream ×1; `moderate_l_09_river_01` 137: V ×96, Small_Top ×7, Mid_Bottom ×6, Small_Bottom ×6, Mid_Stream ×6, Mid_Top ×6, Small_Stream ×6, Addon_Splashes ×1, Big_Top ×1, Big_Bottom ×1, Big_Stream ×1; `moderate_l_10` 22: V ×13, Small_Bottom ×2, Small_Stream ×2, Small_Top ×2, Mid_Top ×1, Mid_Bottom ×1, Mid_Stream ×1; `moderate_l_10_river_01` 99: V ×59, Small_Bottom ×9, Small_Top ×8, Small_Stream ×8, Mid_Top ×3, Mid_Bottom ×3, Mid_Stream ×3, Big_Stream ×2, Big_Top ×2, Big_Bottom ×2; `moderate_l_11_river_01` 143: V ×105, Small_Stream ×5, Mid_Bottom ×5, Mid_Top ×5, Mid_Stream ×5, Small_Top ×4, Small_Bottom ×4, Big_Stream ×3, Big_Bottom ×3, Big_Top ×3, Addon_Splashes ×1; `moderate_l_12` 28: V ×18, Big_Bottom ×2, Mid_Top ×2, Mid_Bottom ×2, Mid_Stream ×2, Big_Top ×1, Big_Stream ×1; `moderate_l_12_river_01` 89: V ×60, Big_Bottom ×4, Big_Stream ×3, Small_Stream ×3, Small_Top ×3, Mid_Stream ×3, Mid_Bottom ×3, Mid_Top ×3, Big_Top ×3, Small_Bottom ×3, Addon_Splashes ×1; `moderate_l_13_river_01` 41: V ×30, Addon_Splashes ×7, Mid_Bottom ×1, Small_Bottom ×1, Small_Top ×1, Small_Stream ×1; `moderate_l_14` 15: V ×12, Small_Bottom ×1, Small_Stream ×1, Small_Top ×1; `moderate_l_14_river_01` 175: V ×132, Addon_Splashes ×10, Small_Top ×10, Small_Stream ×10, Small_Bottom ×10, Mid_Top ×1, Mid_Stream ×1, Mid_Bottom ×1; `moderate_m_01_river_01` 15: V ×8, Mid_Bottom ×2, Mid_Stream ×2, Mid_Top ×2, Addon_Splashes ×1; `moderate_m_02_river_01` 53: V ×36, Addon_Splashes ×8, Small_Bottom ×3, Small_Top ×3, Small_Stream ×3; `moderate_m_03` 29: V ×16, Small_Bottom ×2, Small_Top ×2, Small_Stream ×2, Big_Top ×1, Big_Bottom ×1, Mid_Bottom ×1, Mid_Top ×1, Addon_Splashes ×1, Mid_Stream ×1, Big_Stream ×1; `moderate_m_03_river_01` 72: V ×38, Small_Top ×6, Small_Bottom ×6, Small_Stream ×6, Mid_Stream ×4, Mid_Top ×4, Mid_Bottom ×4, Big_Top ×1, Big_Bottom ×1, Addon_Splashes ×1, Big_Stream ×1; `moderate_m_04` 8: V ×4, Mid_Top ×1, Mid_Bottom ×1, Addon_Splashes ×1, Mid_Stream ×1; `moderate_m_04_river_01` 29: V ×19, Mid_Top ×2, Mid_Bottom ×2, Mid_Stream ×2, Small_Bottom ×1, Small_Stream ×1, Small_Top ×1, Addon_Splashes ×1; `moderate_m_05_river_01` 23: V ×14, Small_Top ×2, Small_Stream ×2, Small_Bottom ×2, Mid_Stream ×1, Mid_Bottom ×1, Mid_Top ×1; `moderate_m_06` 8: V ×8; `moderate_m_06_river_01` 49: V ×33, Addon_Splashes ×4, Small_Bottom ×3, Small_Stream ×3, Small_Top ×3, Mid_Stream ×1, Mid_Bottom ×1, Mid_Top ×1; `moderate_m_07_river_01` 29: V ×18, Addon_Splashes ×2, Mid_Top ×2, Mid_Stream ×2, Mid_Bottom ×2, Small_Top ×1, Small_Bottom ×1, Small_Stream ×1; `moderate_m_08_river_01` 14: V ×11, Addon_Splashes ×3; `moderate_m_09_river_01` 35: V ×25, Small_Bottom ×2, Small_Top ×2, Small_Stream ×2, Addon_Splashes ×1, Big_Top ×1, Big_Bottom ×1, Big_Stream ×1; `moderate_s_03` 11: V ×5, Mid_Bottom ×1, Mid_Top ×1, Small_Bottom ×1, Small_Top ×1, Mid_Stream ×1, Small_Stream ×1
### E5. Runtime delivery chain, completeness and viewer↔shader↔exe cross-reference (2026-11-10 … 2026-11-13)

Anno 1800 (`Anno1800.exe`, base `0x140000000`, forward `fx/water_ocean.fx` 57 KB). Sources: WATER-COMPLETENESS (WC, 2026-11-10),
WATER-CROSS-REFERENCE (XR, 2026-11-11, docs-only, `ghproj_anim` 213,160 symbols / no instructions, every function disassembled on demand),
DELIVERY-WATER (DW, 2026-11-10, corrections 2026-11-13). All three are **viewer snapshots**: line numbers of `src/` files are of that
day and many items have since been implemented (see D7.3 "later implementations", A/B/C parts). Read them as the audit of that date.
Shipped shader copies: `reference/shaders/1800/data/shaders/{fx,include}/…`; Anno 117 copies `reference/shaders/117/`.

#### E5.1 Completeness snapshot (WC, 2026-11-10)

Viewer water files then: `src/IslandEditor.Viewer/Passes/WaterPass.cs` (sea quad, b1, root sig, PSO), `src/IslandEditor.Rendering/Shaders/Terrain.hlsl:1180-1380`
(`WaterVS`/`WaterPS`/`PSReflect`/`WaterReflectionFilter`), `Passes/ReflectionPass.cs` (planar target, terrain only),
`src/IslandEditor.Viewer/Environment/Water.cs` (`<Water>` colours, `ViewDepth`, `Absorption`, `LightDepth`), `src/IslandEditor.Sequence/IslandWater.cs`
(`WaterInfos`, `WaterFlow`, `Water`/`RiverGrid`, splines, waterfalls), `src/IslandEditor.Sequence/IslandWaterAudit.cs` (`--water-audit`),
`src/IslandEditor.Viewer/App/Program.Viewer.cs:325-363` (`water` lines, `RO-WATER`), `src/IslandEditor.Viewer/Environment/AmbientSettings.cs`
(`WaveSize/Amplitude/Choppiness/Seed`, read but unused). Bound then: t40 `waterInfoTex`, t7 depth, t8 reflection = **3 of 20** (D7.1).
Missing-feature table (wave normals, displacement, foam, caustics, refraction, reflection offset, sky, props in reflection, underwater depth,
algae/polluted water `algae_*.dds`/`algae_norm_*`/`POLLUTED_WATER_*`, rain ripples, physical waves) → D7.3 rows. Data parsed but unused then:
`WaterInfos.g/.a`, `WaterFlow`, 3,125 splines with `p/i/o/w/d/u0`, `<Water>` `WaveSize/Amplitude/Choppiness/Seed/WindDamping/WindStrength`.
Order of work then: foam+caustics+normals → WaterFlow+splines → reflection crop+sky → props in reflection → FFT + patch geometry (done later, A7/A10).
Anno 117 note: deferred, `ZEnable = TRUE`, `PatchInner`/`PatchBoundary`, separate `ocean_simulation.fx` — see `docs/anno117/`.
Corrections to WC (foam file, underwater "read for props", caustics file, "11 compute") are in EC.

#### E5.2 Cross-reference frame (XR, 2026-11-11)

Layer legend: `data` · `shader-lit` (literal with `file:line`) · `derived` · `viewer` · `VIEWER-CONST` (defect) · `class 9`.
Verdict counts 12 MATCHES / 15 DEVIATES / 25 NOT IMPLEMENTED / 10 NOT IN DATA (D7.3). Engine per frame: `Ocean_UpdateConstantBuffers 0x141daaf70`
(cbWater+cbOceanFFT once per frame) → pass 0x12 `0x141d1a1b0` → pass 8 reflection (`FUN_141ec3b70`, 3 mips, `water_reflection.fx` 10-tap) →
renderer 0x0b slot 11 `FUN_141da2760` (sky cube) → pass 0x10 `0x141d1a460`→`0x141d1aa10` per patch, technique 0 then 1 → water effects `0x141d1ba30`.
Viewer then (`Dx12Viewer.Frame.cs:592-608`): ocean-fft 11 dispatches, sky-pass, `DrawReflectionPass` (terrain, 1 mip), `WaterPass.Draw` quad, decal pass.
`WaterPass.cs:133` printed that the surface is a hand port, not `psWaterFFT`/`vsWaterFFT`. **Resolved 2026-11-29:** the shipped surface is the default (A9.7); the port is the A/B arm only.

#### E5.3 Per-row evidence lines (XR §2), only what D7.3 does not already hold

| row | evidence (CONFIRMED unless noted) |
|---|---|
| A1/A2 colours | `0x141daaf70`: `141dab15d`/`165`/`16b` stores `[RDI+0x68..0x70]` = `pow(manager+0x164..0x16c, 2.2)`, exponent `141dab0ba MOVSS XMM9,[0x14550da78]`, applied by `CALL 0x1443fe4c0` at `141dab0d8`…`141dab158`; shallow `141dab1b9 MOVSD [RDI+0x78]` (`pow(+0x170,+0x174)`), `141dab1be [RDI+0x80]` (`pow(+0x178)`). Data names `0x1451e8ce8` deep, `0x1451e8cd0` shallow. Viewer `Environment/Water.cs:68-78` → `WaterPass.cs:207-209` → `Terrain.hlsl:1369`; shallow `Water.cs:58` → `Terrain.hlsl:1368`; use matches `water_ocean.fx:517` |
| A3 `cWaterQuality` | `constants.fxh:205`; lerps `water_ocean.fx:443-445`; `lerp(50,3.5,cWaterQuality)` `:347`; NOT FOUND (EO); viewer `Terrain.hlsl:1343-1344`; proposed `RO-WATER-QUALITY` |
| A4 `nightFactor` | `water_ocean.fx:245` `clamp(x*x,0.2,1)` of `cDayNight.x`, used `:449`, `:621`; `0x141e678a0`: `141e67b1d MOVUPS XMM0,[R8+0x4d78]`, `141e67b25 MOVUPS [RDI+0x30]` (base `0x1462bc7d0`); viewer b0 `Terrain.hlsl:34`, filled `Dx12Viewer.Frame.cs:236-239` |
| A5/A6/A7 | shadow `(0.55+shadowFinal*0.45)` `water_ocean.fx:437`, `:449`, `:528`, `:671`; `POLLUTED_WATER_*` `:39-41`; green lift `:450` |
| A8 `cAbsorption` | `:445`, `:517`; `constants.fxh:170`; name `0x1451e8cc0`; `141e684eb MOV EAX,[RCX+0x24]`, `141e684ee MOV [RDI+0x240]`; viewer `Water.cs:77-78` → `WaterPass.cs:211` |
| B1 `.r` depth | `functions_water.fxh:45-52`; `water_ocean.fx:454-455` `*(1-0.85*r)`, `*(1-0.55*r)`; reader `TerrainHeader.cs:88` → `IslandWater.ReadInfos`; `0x141d19000`: `141d191ae MOV [RCX+RDX*4],EAX`, `141d191b3 ADD EDI,0x2`, `141d1917d SAR EAX,0x1`; viewer `Dx12Viewer.Terrain.cs:513-565`, `Terrain.hlsl:1334-1345` |
| B2 5-tap average | `water_ocean.fx:96-105` (`avgDist = 25`, `*0.2`) — NOT IMPLEMENTED then |
| B3 underwater | `water_ocean.fx:117-125`, name `0x1451f6c40`; proposed `t46` |
| B4 sampler | `Terrain.hlsl:1340` used `Load` (point); `cLinearClampSampler` LOD 0 in shader |
| B5 `cWaterInfoCoord` | `141dab091`/`141dab0a1 DIVSS` = `1/(w,h)`, stored `141dab142 [RDI+0x88]`, `141dab14f [RDI+0x8c]`; viewer `Terrain.hlsl:1336-1340` used the footprint; `1/gridDim` vs `1/GridWorld` NOT ESTABLISHED (EO); suggested `Log.Check` |
| C1 gradient maps | `water_ocean.fx:248-249` UPSCALED auto-mip; `FFT_GradientsTex0/1`; viewer `Terrain.hlsl:1354-1358`, bound `t44/t45` by `Dx12Viewer.ShippedOceanFft.cs:186-198`; targets single-mip `ShippedOceanFftChain.cs:430` |
| C2 lerp | `water_ocean.fx:251` by `MixedData.z` = `WaterInfos.r`; viewer `Terrain.hlsl:1359` used `saturate(viewDepth)` |
| C3 | `:269`, viewer `Terrain.hlsl:1362` MATCHES |
| C4 `cTexelLengthX2` | `:282`, `constants_water.fxh:31`; `141dab2c1`, `141dab2c5 MULSS [0x14550d46c]` (0.001953125), `141dab2cd ADDSS`, `141dab2d1 [RDI+0xac]` → 16 = `patchLen/256`; viewer `WaterPass.cs:240`, `Terrain.hlsl:1364` |
| C5 roughness noise | `water_ocean.fx:272-282` (`animNoise`, `physTurbulence`, `flowData.b²`); needs `cWaterFlowMap` `t47` |
| C6 perlin | `water_ocean.fx:139-143`, `:260-268`, `PATCH_BLEND_BEGIN/END = 35/320`; `perlin_noise.dds` name `0x14520d6b0`; `141dab340..141dab37b` (`cPerlinSize` = 2.6); `cUVBase` `141d1af47`/`141d1af4f`, `cPerlinMovement` `141d1af7e` (−1.0 = `0x14550e1b0`); proposed `t48` |
| C7 detail normals | `water_ocean.fx:286-309` (`1-saturate(d/96)`, `LinearStep(0.1,1,f^2.5)`, `TexCoord*6`) |
| D1 small waves | `water_ocean.fx:870-877`, `functions_water.fxh:67-82`; names `0x1451f6580`, `0x1451f64d0`; 512×512×48; `FUN_141d16800`; bound `t42/t43` `Dx12Viewer.Terrain.cs:644-674` |
| D2 `cUVScale`/`cUVOffset` | `constants_water.fxh:33,36`; `141dab2e0`, `141dab2e5`, `141dab2fc DIVSS`, `141dab309 [RDI+0xbc]` = `1/(patchLen·displacementScale)`; `141dab2f2 MOV [RDI+0xd0],0x3a800000`; viewer `WaterPass.cs:234-236` |
| D3 per-patch | `141d1af35 DIVSS`, `141d1af3d MULSS [RDX+0xc]` → `141d1af47 [RDI+0x10c]`, `141d1af4f [RDI+0x108]`; `141d1af5f MULSS [0x14550e1b0]` → `141d1af7e [RDI+0x110]`; `cUVBase = patchXZ/(4096·1/256)` |
| D4 fold | `water_ocean.fx:883-891`, consumed only `:561`; `max(1-J,0)²`; viewer comment `Terrain.hlsl:1370-1371` false |
| E1 chain | `water_ocean.fx:1032-1078`, `:1084-1125`, `:1129-1192`, `:1196-1212`, `:852-932`; radix `FUN_141d14860`; viewer `Dx12Viewer.ShippedOceanFft.cs:32-33` |
| E2 surface | `water_ocean.fx:83-226`, technique `:1275-1287`; `141d1b6e3 MOV EDX,[RSI+4]`, `141d1b6e9 ADD EDX,0x2`, `141d1b6f0 CALL [R10+0xa8]`; viewer `WaterPass.cs:141-149`, `Terrain.hlsl:1251-1255` |
| E3 cascade | `141d1ad32 [RDI+0x88]` `cMtxOceanLocal` (`size/2^lod`), `141d1ae38..141d1ae82` `cMtxOceanWorld` (`cMtxOceanLocal/World`); list `FUN_141ec76d0` stride 0x24 (`141d1b6fe` = /36); cascade source NOT FOUND |
| E4 physical waves | `water_ocean.fx:166-188`, `:315-331`, `:588-590`; `functions_water.fxh:211-218`; `water_physical_waves.fx:11-15`, technique `:279`; `141e684e0`, `141e684e4 [RDI+0x230]` |
| E5 coast waves | `water_ocean.fx:711-747` inside `/* */` — NOT IN DATA |
| E6 wave-height chain | `water_ocean.fx:963-1027`, `:1319-1359`; `FUN_141d1cbe0`; proposed `RO-WATER-WAVEHEIGHTS` |
| F1 foam | `water_ocean.fx:596-600`, `:616-618`, `:653-660`; name `0x14520d480`; `FUN_141ec3510`; viewer `Terrain.hlsl:1404-1418` |
| F2 `animNoise` | `water_ocean.fx:272-273` (`PosWS2*0.2`, `cTimer.x*0.06`, `pow(x,3)*3`), `:650`; `cNoiseTex3D` `data/graphics/effects/noise/…` 64³; proposed `t49` |
| F3 foam binding | `UploadWaterFoam()` commented out `Dx12Viewer.Terrain.cs:726-730`; `FoamSrvSlot = 34` = `MaterialMapSlot` `Dx12Viewer.cs:391` (see E5.5) |
| F4 foam colour | `functions_water.fxh:199-207` (`:201-206` literals), viewer `Terrain.hlsl:1414-1417` |
| F5 beach foam | `water_effects.fx:503-589` (`psFoamUpdate`), `:752` (`psFoamRender`), `:949 BeachFoamRender`, stencil `:550`; pass `0x141d1ba30` |
| F6 gate | `water_ocean.fx:586`, `:603`; viewer `Terrain.hlsl:1404` (`waterMedia.w > 0.5`) |
| G1 caustics | `functions_water.fxh:104-167`, `water_ocean.fx:509-513` (`(0.3+0.7*shadowFinal)`); viewer omission `Water.cs:84` stale |
| G2 `CausticsIntensity` | `constants.fxh:171`; name `0x1451e8ca8`; `141e684f4 MOV EAX,[RCX+0x28]`, `141e684f7 [RDI+0x244]`; not parsed `AmbientWater.cs:22-35` |
| G3 `cWetness` | `constants.fxh:118`, `functions_wetness.fxh`, `[+0xba0]`, `141e68045 [RDI+0x110]` — no water shader reads it |
| G4 `cSOIntensity` | `constants.fxh:102`; `141e67e0a MOV EAX,[RCX+0x7b4]`, `141e67e17 [RDI+0xe8]` — not read by water |
| H intro | `cScreenReflect*` `constants.fxh:113-115`, `:304` not read by ocean; "Inland Water SSR" pass name `0x1451e3a20` (C16) |
| H1 planar | `FUN_141ec3b70`: `141ec3ce5 MOVSS XMM0,[R12+0xf0]`, `141ec3d0b MOV [RSP+0x58],0x1b` (RGBA16F), `141ec3d44 MOV [RSP+0x50],0x3` (3 mips); viewer `ReflectionPass.cs:25` `MeasuredScale = 1.0` |
| H2 filter | `water_reflection.fx:54-92` (`:60-69`, `:80`, `:91-92`); viewer `Terrain.hlsl:1275-1295` (`+int2(0,2)`, `step(0.001,a)`, `/(n+1e-4)`) MATCHES |
| H3/H4 | `samplelevel(roughness)` missing; `water_ocean.fx:407-409` crop; reflection depth created `ReflectionPass.cs:100-104` |
| H5 | `water_ocean.fx:414-415` `abs(N.y)^(1+roughness·32)`; viewer `Terrain.hlsl:1387`, false comment `:1378` |
| H6 | `water_ocean.fx:355-360`, applied `:406`, `:477` |
| H7 sky | `water_ocean.fx:363-401` (cube LOD `roughness·4`, `cNoiseTex2`, `DarkenCloudsAtNight`, `ApplyCloudIllumination`); `RTT_SKY_CUBEMAP` 64²×6×3; `FUN_141da2760`; viewer `ReflectionPass.cs:129` |
| H8 props | `water_ocean.fx:403-427`; viewer `Dx12Viewer.Frame.cs:29-38`, `ReflectionPass.cs:128` |
| I1 shadow | `water_ocean.fx:432-437` `psShadow2Obj(8,10,…)` (`functions_shadow.fxh`), `:434`; viewer `ShadowPass` exists |
| I3 stencil | `water_ocean.fx:1237-1239` (NOT_EQUAL, `CUTOUT\|WATER`, `StencilMask`/`WriteMask`), `0x04` `defines.fxh:73`; viewer `WaterPass.cs:117` no DSS, depth `D32_Float` (fix: `D32_Float_S8X8_UInt`) — later work E8 |
| I4 decal | `prop_decal.fx:317-334` (EQUAL); comment `Dx12Viewer.Frame.cs:603-607` claimed a gate |
| J1–J6 | `water_ocean.fx:476-489`, `:482-486`, `:517-521` (viewer `Terrain.hlsl:1423` `absorption*(1-refractionLerp)*t`), `:675-690` + `step(1,sceneY)` (viewer `Terrain.hlsl:1420-1423`, dual-source `WaterPass.cs:112`), `ApplyScattering` `:702`, `ApplyUndiscovered` `:695` |
| K1 `cTimer` | `constants.fxh:81`; `141e679a7 MOVUPS XMM0,[RAX+0x48]`, `141e679ad`; viewer `WaterPass.cs:226` (`Stopwatch`, `Dx12Viewer.cs:174`), label `:225` |
| K2 `cWaveTime` | `constants_water.fxh:37`; `0x141daa5b0`: `141daa5d2`, `141daa5da DIVSS [0x14550df10]` (1000), `141daa5e2 MULSS [0x14550d580]` (0.1), `141daa5ea`, `141daa5ef`; viewer `WaterPass.cs:236` `waterTime*0.1`, `OceanFftConstants.WaveTimeAfter` |
| K3 `cRealTimer` | `constants.fxh:82`, `[+0x3d8]`, `141e679b0`, `141e679b7` — not read |
| K4 0.04 clock | `constants_water.fxh:18`; `141daaff8 MULSS XMM9,[0x14550d520]`, `fract()` via `CALL 0x144c0af48`, `141dab14b [RDI+0x58]`; dead (map caustics commented out `functions_water.fxh:181`) |

#### E5.4 Hardcoded numbers in the viewer (XR §3, 2026-11-11 snapshot)

`WaterPass.cs`: stride 12, 256 B / 56 floats fine; `:112` dual-source `Blend.One, Source1Color` (substitute for `water_ocean.fx:689`);
`:141-149` quad; sea level 0 (`water_ocean.fx:157`, `:550`, `:680`); **defects typed twice**: `1f/16f` (`0x141dab309`), `1f/1024f`
(`0x141dab2f2`), `0.125f` cGridLen = `512/patchLen` (`0x141dab31b`, `OceanFftConstants.GridLength`), `0.1f` (`0x141daa5e2`), `16f` (`0x141dab2d1`)
→ should come from `OceanFftConstants.UVScale/UVOffset` etc.; `:27` `FoamSrvSlot = 34` collision. `Water.cs`: `:58` silent shallow fallback;
`:59/:77/:78` `?? 0f`; `:83` `1` for quality and nightFactor; `:98-99` stale omission text. `Terrain.hlsl` lines 1202-1425 (water section): every literal
cites a shipped line (`water_reflection.fx:54`, `:60-69`, `:80`, `:91-92`; `water_ocean.fx:454-455`, `:501-502`, `:269`, `:504`, `:517`, `:346-349`,
`:415`, `:423`, `:425`, `:596`, `:599`, `:654`, `:680`; `functions.fxh:283`, `:85-101`; `functions_water.fxh:201-206`); viewer lines then: 1279-1280,
1287, 1290, 1292-1293, 1334-1341, 1345-1346, 1347-1349, 1362, 1367, 1368, 1376-1384, 1386, 1387-1389, 1406-1411, 1414-1417, 1420, 1311-1419.
Full cites of the shipped lines above (one per element): `water_ocean.fx:282` (C4), `water_ocean.fx:346-349` (fresnel), `water_ocean.fx:415` and `water_ocean.fx:434` (H5/I1),
`water_ocean.fx:444`, `water_ocean.fx:445`, `water_ocean.fx:450` (A2/A8/A7), `water_ocean.fx:482-486` (J2), `water_ocean.fx:501-502`, `water_ocean.fx:504`,
`water_ocean.fx:517-521` (J3), `water_ocean.fx:675-690` (J4), `water_ocean.fx:695` (J6), `water_ocean.fx:98-105` (B2 vertex 5-tap), `water_reflection.fx:80` (alpha gate,
`step(0.001,a)`), `water_physical_waves.fx:279` (`tPhysicalWavesSimulation`), `WaterPass.cs:225` (clock label), `WaterPass.cs:27` (foam slot const), `Water.cs:99`
(stale FFT text), `Terrain.hlsl:1376-1378` (false planarReflection comment), `Terrain.hlsl:1404-1419` (foam block never runs while `waterMedia.w` = 0),
`TerrainBakeTargets.cs:23,281` (`TerrainBakeTargets.cs:281`), `GameWaterFieldNames.cs:1-27` (field names, cDayNight/quality unrecovered then).
Further expressions: foam `a*a`; filter shift `int2(0,2)`; mip-0 `Load(int3(p,0))`; `+cPerlinMovement`; `OceanFftConstants.UVOffset`; `WaterFlow.b` (distance to
coast); `RO-PARTICLES` (props absent from reflection); `DdsImage` decode is not delivery; `RawDds.TryParse` ignored `dwDepth`.
Only viewer stand-ins: `float3(0,1,0)` flat normal at 1353 and the `shadow = 1`/`nightFactor = 1` pair at 1412-1414 (printed).

#### E5.5 Questions answered (XR §4)

- **`<Water>` names are the exe's table** (CONFIRMED): `0x1451e8c28 WaveAmplitude`, `…c48 WaveSize`, `…c58 WaveChoppiness`, `…c68 WaveSeed`,
  `…c78 WindDamping`, `…c88 LightDepth`, `…c98 ViewDepth`, `0x1451e8ca8 CausticsIntensity`, `0x1451e8cc0 Absorption`, `0x1451e8cd0 WaterColorShallow`,
  `0x1451e8ce8 WaterColorDeep` (`<Water><Absorption>`, `<Water><WaterColorShallow>`).
- **Gamma**: decode CONFIRMED (`0x14550da78` = 2.2, `functions.fxh:107 GammaToLinear`); arithmetic check colony01 `0.0549/0.1608/0.2706` → `0.00174/0.0183/0.0560`.
  That `manager+0x164..0x178` holds the XML unchanged is INFERRED (writer not found).
- **nightFactor** available: `cbPerFrame+0x30` at `141e67b25`; viewer binds the same b0 (`WaterPass.cs:181`).
- **Foam not bound** (2026-11-11): heap `34 + 128 + 4 = 166`, slots `162..165` = wave volumes + gradients, none free; `MaterialMapSlot + map*32 + id` at `:949`;
  `ReportWaterInputs` (`:573-637`) printed "reader accepts". (DW 2026-11-10 recorded the same chain with slot 31 — see EC.)
- **`cUVScale`/`cUVOffset` not per-patch** (CONFIRMED-2 with CONSTANTS-TRACE §2): fill `ocean+0xa0`, 0x48 bytes (`141dab3bf MOV R8D,0x48`, `141dab3cb CALL [RAX+0x48]`);
  `141dab31b DIVSS` / `141dab31f [RDI+0xdc]` cGridLen 0.125. Detail in A4.3.
- **`cWaterShadow` absent**: identifier scan over `water_ocean.fx`, `water_effects.fx`, `water_inland_water.fx`, `water_physical_waves.fx`, `water_cluster_flow.fx`,
  `water_reflection.fx`, `functions_water.fxh`, `constants_water.fxh` → 0 hits (also `cWetness`, `cSOIntensity`).
- **FFT not wired to** (2026-11-11): `cLargeWaveDisplacement` written but unread; no patch geometry, physical waves, blur chain, VS use of `cSmallWaveDisplacementMap*`.

#### E5.6 Reproduction and XR fix list

`ghidra.ps1 disasm 141daaf70 141dab470` (constant fill), `141daa5b0 141daa610` (clock), `141d1aa10 141d1b6f7` (surface draw), `141d19000 141d191e7`
(WaterInfos), `141e684d0 141e68520` + `141e679a0 141e67b30` (cbPerFrame), `141ec3ce0 141ec3d60` (reflection); `const 0x14550d46c 0x14550d580 0x14550da78
0x14550ded0 0x14550df10 0x14550e1b0`; `find waves_small/foam01/perlin_noise/ViewDepth`. Batched `py-query` scripts were throwaway
(`C:\Users\vadim\AppData\Local\Temp\opencode\water_probe*.py`). XR ranked list (gamma → nightFactor/shadow → detail normals → C2/H5 → foam → mips →
crop → caustics → perlin → sky cube → scattering → patch geometry → stencil (`NO_POST_COLORIZATION`, `APPLY_SSAO` also unimplemented) → stale text):
historical; current status D8.

#### E5.7 Delivery chain frame (DW, 2026-11-10)

Chain `archive/rd3d block → reader → decoded → GPU upload → descriptor → shader read`; classes **A** not read · **B** not fully consumed · **C** not
bound · **D** not in any file (`docs/audit/RUNTIME-DELIVERY.md`). Snapshot files: `WaterPass.cs` 11,590 B, `Dx12Viewer.Frame.cs` 30,955 B,
`Terrain.hlsl` 73,007 B, `Dx12Viewer.Terrain.cs` 64,601 B. No frame diff taken. Headline: 20 textures (18 `SAMPLETEXTURE*` + `cWaterInfoMap`
`functions_water.fxh:51` + `cDepthBufferCopy` `water_ocean.fx:469,478,485`); 12 techniques (`:1275-1397`). Population (`%TEMP%\opencode\water-audit-1800.csv`,
301 islands): WaterInfos 301/301, 4 B/cell, sizes 32…384², 8,640,395 non-zero bytes; WaterFlow 301/301, 12,450,749 non-zero bytes; 536 river + 6 lake +
369 coastline paths, 29,150 knots, 0 malformed; `<Water>` wave params 301/301.

#### E5.8 Chain rows (DW §2) — evidence not already in D7.1

| # | resource | class | evidence lines |
|---:|---|---|---|
| 1 | `cWaterInfoMap` | B | `IslandWater.cs:45,58-74`; `TerrainHeader.cs:151` → `TerrainBuilder.BuildState.cs:99`; SRV `WaterPass.cs:20` slot 33; sampled `Terrain.hlsl:1307`; channels `water_ocean.fx:103,269,454` / `.g :728,783` / `.b :157,606,680` / `.a :586,654`; `:98-105`, `:122-125` |
| 2 | `cWaterFlowMap` | C | `IslandWater.cs:51,58-74`; printed `Program.Viewer.cs:341`; `functions_water.fxh:56-63`; `water_ocean.fx:92`, `:606`, `:728-730` |
| 3 | `cWaterFoamMap` | C | `foam01_0.dds` 349,700 B 512² 10 mips BC7; engine `foam01.psd` `0x14520d480`, loaded `0x141ec35b9`, name `0x14520d698`, lookup `0x141ec36c7`; `Dx12Viewer.Terrain.cs:572-598`, call `:609`, `SetFoamBound(true)` `:595-596`; sampled `Terrain.hlsl:1351-1366`; `constants.fxh:299`; `water_ocean.fx:617-618` |
| 4 | caustics | A dead | `caustics.dds` 87,536 B 256² 9 mips DXT5; path `0x14520d420`, loaded `0x141ec353e`; reads commented out `functions_water.fxh:184-185` |
| 5 | `cPerlinNoiseTex` | A | 43,816 B 64² 7 mips fourCC `0x71` (113, `A16B16G16R16F`); `0x14520d6b0`, loaded `0x141ec36ff` → manager `+0x98`; bind `0x141d1bfbe` (`FUN_141d1bc80`); `constants_water.fxh:79`; `water_ocean.fx:140-143`, `:261-264`; `RawDds.cs:35-58`; file→constant INFERRED |
| 6 | `cNoiseTex2` | A | `data/graphics/effects/noise/noise01_0.dds` 16,532 B 128² BC7; `noise01.png` `0x14520ab00`; `constants.fxh:312` (t7); `water_ocean.fx:382`, `:716-722` |
| 7 | `cNoiseTex3D` | A | `noise_3d.dds` 299,721 B 64³ 7 mips `DDPF_LUMINANCE`; `constants.fxh:272`; `GpuTextureDecode.cs:109-111` refused |
| 8 | `cPhysicalWavesMap0/1` | D | `RTT_PHYSICAL_WAVES_0/1` `0x14520df18`, `0x14520de60`; `constants.fxh:292-293`; `water_ocean.fx:177,318-319`; `tPhysicalWavesSimulation`, `CompressWaterInfo2xBC5`/BC1 |
| 9 | `cUnderwaterHeightMap` | A | `underwater_heightmap_quarter_0.dds` 349,700 B BC7, `GameProfiles.cs:22`; `constants_water.fxh:75`; never loaded |
| 10 | `cReflectionColorMap` | B | `ReflectionPass.cs` 97-99/107-118 → heap 30 → t8 `Terrain.hlsl:1229`; filter `Terrain.hlsl:1235-1256`; `constants_water.fxh:76` |
| 11 | `cReflectionDepthMap` | C | `ReflectionPass.cs:100-104` `D32_Float`, no SRV; `constants_water.fxh:77`; `water_ocean.fx:407` `SAMPLEDEPTH(cReflectionDepthMap,…)`, port `:403-425` |
| 12 | `cSkyRenderTarget` | D | `Dx12Viewer.Frame.cs:570-583`; `constants_scattering.fxh:35`; `water_ocean.fx:366-400` |
| 13 | `cPropBlurredVisibilityTex` | D | `constants.fxh:278`; `water_ocean.fx:109-111` |
| 14 | `cColorBufferCopy` | C | `_msaaColor` resolved after water `Dx12Viewer.Frame.cs:609-610`; dual-source `WaterPass.cs:90`; `constants.fxh:301`; `water_ocean.fx:488`, `:686`, `:513` |
| 15 | `cDepthBufferCopy` | delivered | `CreateDepthSrv` `Dx12Viewer.cs:1093-1130` (`R32_Typeless`); `WaterPass.cs:17` slot 7 → `Terrain.hlsl:1219`, sampled `:1302`; `Texture2DMS` `Dx12Viewer.Pipelines.cs:269-273`; `constants.fxh:302`; no DSV bound `WaterPass.cs:95` |
| 16 | `cWaveHeightsFFT`, `cFFTLargeWavesStaging` | D | `constants_water.fxh:81-82`; `water_ocean.fx:966,971,1019,1033` |
| 17 | gradients + large displacement | D | `FFT_LargeWaveDisplacement%d`, format `0x1b`, size `0x200`; `constants.fxh:296-298`; `water_ocean.fx:248-249,298-299`; caustics `functions_water.fxh:145`; `:914-917` |
| 18 | `waves_small_xz/_y` | A | 12,583,060 B each, 512×512×48, BC6H_SF16; loaded `0x141d169a0`; `waves_small_xz_%02u.dds` `0x1451f65e0`; `constants.fxh:294-295`; `water_ocean.fx:73-74,870-877`; `RawDds.cs:23-31` ignored `dwDepth` |
| 19 | `<Water>` wave params | C | `AmbientWater.cs:61-77` → `AmbientSettings.cs:57-62,191-196`; `TerrainBuilder.Ambient.cs:157-169`; printed `Water.cs:86`; `cbHeightMapInit` `constants_water.fxh:62-70` |
| 20 | splines | C (coastlines only, 2026-11-13) | `BezierPath/Path/BezierCurve`; `IslandWater.cs:90-127`; `Program.Viewer.cs:342-352`; ribbon `Water/RiverMesh.cs:36-166`, `Rendering/Dx12Viewer.Frame.cs:625` (`_water.DrawRivers`), `Water/RiverFlowMap.cs:144-226`; flags `functions_water.fxh:24-33` (`IVF_IS_RIGHT_SHORE/_START/_END`, `IWF_BLEND_AT_*`) |
| 21 | waterfall `.rdp` streams (added 2026-11-13) | delivered | `Water/WaterfallScene.cs:63-195`, `Water/WaterfallTextures.cs:59-159`, `Passes/WaterfallPass.cs:92-173` (`DrawInstanced` `WaterfallPass.cs:172`), `Shaders/Waterfall.hlsl:59-147`, `Rendering/Dx12Viewer.Frame.cs:643-646`; `functions_particle.fxh:594-651`, `functions.fxh:298`, `particle.fx:737-784`, `:842`, `:1126-1132`; A/B 3,919 px on `colony01_c_01` (see C12) |

Tally 2026-11-10: B 2, C 5, A 6, D 5, delivered 1; superseded 2026-11-13 for rows 20/21.

#### E5.9 Defects (DW §4, 2026-11-10)

- Foam slot 31 vs `TerrainBakeTargets.cs:23` `AlbedoLevel0SrvSlot = 31` (written `:281`), `TerrainBakeTargets.cs:24` `NormalLevel0SrvSlot = 32`; order
  `Dx12Viewer.cs:933` → `Dx12Viewer.cs:935`; foam written `Dx12Viewer.Terrain.cs:592-595`, log `Dx12Viewer.Terrain.cs:597`; zero-cost second range
  `WaterPass.cs:216-222` (64 dwords); proposed `Dx12Viewer.cs:373-375` `MaterialMapSlot` 34 → 40, water textures 34..39 at t41. Table base
  `ReflectionPass.SrvSlot = 30`. (Full text D7.2.)
- Foam path literal `Dx12Viewer.Terrain.cs:578` vs `GameEngineTextureSet.WaterFoam` (`GameProfiles.cs:20`), resolver `PropModels.cs:157-166`,
  `IslandSceneLoader.cs:209`; `NF-WATER-FOAM`; `EngineTextures.WaterFoam`.
- FFT constants single-method (`Water.cs:91` stale): `cUVScale` 0.0625, `cUVOffset` 0.0009765625, `cDisplacementScale` 0.00390625, `cWaveTime` =
  `renderer+0x40`; live read of `*(0x1462bc748)+0x13c..+0x178` proposed.
- Stale comments `WaterPass.cs:65-70`, `:20-27`.

#### E5.10 Loader gaps (DW §5, headers via `%TEMP%\opencode\watertex\hdrs.py`)

`foam01_0.dds` yes (`RawDds.cs:47`); `beach_foam_0.dds` 1,398,276 B 1024² 11 mips BC7 yes; underwater yes; `noise01_0.dds` yes;
`noise_tex_3_16_0.dds` 404 B 16² BC7 yes; caustics BC3 yes (no consumer); perlin no; `noise_3d.dds` no; `waves_small_*` no. Format gaps closed
later (D3.2).

#### E5.11 Anno 117 (DW §6, compact) — see `docs/anno117/`

Anno 117, 2026-11-10: viewer could not open 117 (`GameProfiles.All` single element `GameProfiles.cs:41`, `GameId.cs`, `GameInstallLocator`,
`GameRendererKind.Deferred117` `GameRendererKind.cs:6` unused). 117 `water_ocean.fx` samples 12 textures (`cLocalWaterColorTex`, `cOceanFoamMap`,
`cPrefilteredSpecularCube`, `cTerrainSDF`, `cWaveDy`, `cWaveGradients` …; no `underwater_heightmap*`); 9 VS/PS techniques (`PatchInner :1178`,
`PatchBoundary :1192`, `OceanWetnessMask :1292`); `sbWaterFFT` `:1035`/`sbWaterFFTNoCull` `:1060` leave `ZEnable` default TRUE vs 1800
`sbOceanNeutral` `water_ocean.fx:1269`; `OCEAN_CUTOUT_STENCIL_REF`; `ocean_simulation.fx` 8 compute (`InitWaveSpectrum`, `OceanWaveGradients`,
`OceanWaveHeightsWriteReadback`, `OceanWaveIFFTVertical/Horizontal`, `OceanIDFTRadix2Vertical/Horizontal`); `water_reflection.fx` compute
`tWaterReflection` (`:70-76`, `:16`); 14 compute total; `model_water.fx` deferred (`:817-825`, `:380-398` `SampleReflectionMap` under `ENABLE_SSR` /
`ENABLE_RAYTRACED_REFLECTIONS`); root `data/base/graphics/engine/...` (`foam01_0.dds` 5,592,580 B, `noise/perlin_noise_and_gradients.dds`); needs
its own `GamePathTable`. Viewer filter then `Terrain.hlsl:1235-1256`.

#### E5.12 DW fix list and re-verify

Order then: loader formats → WaterInfos `.g/.a` → WaterFlow → foam slot → underwater + noise2 → noise3D + perlin → reflection completion → scene-colour
copy → spline ribbons (911 paths) → physical waves + FFT → caustics via gradients → Anno 117 profile. Historical; status D8.
Commands: `RdaConsole list/find/read` on the 1800 and 117 installs (`data/graphics/effects/...`), `hdrs.py`, `ghidra.ps1 refs 0x14520d420 0x14520d480
0x14520d6b0 0x1451f64d0 0x1451f6c80`, `decomp 0x141ec3510`, `disasm 0x141d1bf90 0x141d1c010`; re-run `SequenceCore --water-audit` before quoting
population numbers. 2026-11-13 correction references `docs/anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md` (831 particle paths) and
`docs/audit/DOC-CORRECTIONS-2026-11-13B.md`.
### E6. Ocean constants trace, ambient `<Water>` census, water asset map (Anno 1800)

Sources: CT 2026-11-08 (update 2026-11-24: values now machine-read by `tools/annore/engine_constants.py`, 48/48 PASS on the 2026-11-24 exe, `docs/anno1800/engine/ENGINE-CONSTANTS.md`; CT stays the provenance), AC 2026-11-24 23:50 CST, AM 2026-11-24 23:40 CST. Project `ghproj_claude_set`. CT labels: instruction-read (decompiled `stores`), **second method pending** — not upgraded here.

#### E6.1 Constants trace (CT)

- Simulation object = water manager `+0x4680` (`DAT_1462bc748`), alloc `0x20220` B at `0x141ec261b`, ctor `FUN_141d157b0(obj,&a,&b,&c)`; caller `FUN_141ec2550` (vtable slot `0x1452067e0`) passes literals; ctor stores defaults `0x141d157f2..0x141d15868`, then copies args `0x141d15981..0x141d159bc`. Float table (index: value): 0 = 4096 patch scale; 1 = 0.00390625 `cDisplacementScale`; 2 = 1.4 `cChoppyScale`; 3 = 2.6 `cPerlinSize`; 4 = 0.3 perlin speed; 5..7 = 35,39,46 `cPerlinAmplitude`; 8..10 = 2,2.2,2.6 `cPerlinGradient`; 11..13 = 0.45,0.23,1.09 `cPerlinOctave`; 14..18 = 0.33,250,1,1000,0 (set `&b`); 19..23 = 0.35,900,0.3,1000,13 (set `&c`). Full table also in A4.3.
- `cbOceanFFT` = `FUN_141daaf70` (0x48 B from `renderer + 0xa0`, `renderer` = `DAT_1462bc658`, reached by `jmp` from `0x141ec54fb`): `cTexelLengthX2 = sim[0]/512*2` = 16; `cUVScale = 1/(sim[1]*sim[0])` = 0.0625; `cUVOffset` literal `0x3a800000` = 0.0009765625; `cWaveTime` = `renderer+0x40`; `cGridLen = 512/sim[0]` = 0.125; `cWaterInfoDebugMode` = `renderer+0x44`. Names by position vs `constants_water.fxh:28-42`.
- `cbWater` (0x38 B from `renderer + 0x58`, same function, vs `constants_water.fxh:16-24`): `cWaterCausticsOffset` = `fract(t*0.04), fract(0), fract(t*0.04+0.5), fract(0.4)`, `t = *(DAT_1462bc7d0+0x4d60+0x34)/1000`; deep/shallow colour = `pow(manager[0x164..0x16c]/[0x170..0x178], 2.2)`; `cWaterInfoCoord = 1/*(tex+8), 1/*(tex+0xc)`, `tex = *(*(DAT_1462bc740+8)+0x80)`. Fract read assuming `0x144c0af48` is floor (not verified).
- `cbHeightMapInit` = `FUN_141d18260`, stores `0x141d18343..0x141d18372`: `cOceanPatchLength = sim[0]`, `cWaveAmplitude = sim[0x13]*float 0x322bcc77`, `cWaveWindSpeed = sim[0x14]`, `cWaveWindDamping = sim[0x15]`, `cWaveMinSize = sim[0x16]`, `cWaveSeed = sim[0x17]*10` (check instruction). Which layer uses set 14..18: **INFERRED**.
- `cbOceanFFTPerCall` = `FUN_141d1aa10` (0x9c B from `this + 0x88`), cascade stride 0x24: `s = c[2]/(settings(0x1462bc5e8)+0xfc >> c[3])`; `cMtxOceanLocal` (+0x88, identity `0x145e64e90` scaled), `cMtxOceanWorld` (+0xc8), `cUVBase` (+0x108) `= c.xz/(sim[1]*sim[0])*sim[3]`, `cPerlinMovement` (+0x110) `= clock*(-1,0)*sim[4]`, `cLocalEye` (+0x118) via inverse `FUN_141fb2000` of world × matrix at `DAT_1462bc808 + 0x158`. Draws `vtbl[0xa8]` layer 0 `(puVar[1]+2, puVar[2], puVar[0], 0)`, layer 1 `(puVar[4]*3, …)`. Cascades from `FUN_141ec76d0` (not read).
- Per-frame refresh `FUN_141ec4e80` (slot `0x145206808`), dirty flag `sim + 0x68`: manager `+0x140`→sim `+0x4c` WaveAmplitude, `+0x144`→`+0x08` choppy, `+0x148`→`+0x50` wind speed, `+0x14c`→`+0x54` damping, `+0x150` (int)→`+0x5c` seed, `DAT_1462bc7c8 + 0x2c, +0x30`→`+0x60` wind vector. So ctor wave values are defaults. **INFERRED, writer not found:** manager `+0x13c..+0x178` = ambient `<Water>` order (`+0x13c` WindStrength `CAmbientSettings+0xb2c`, …, `+0x154` ViewDepth, `+0x158` LightDepth, `+0x15c` Absorption, `+0x160` CausticsIntensity, `+0x164..` deep, `+0x170..` shallow) → `WaveSize` feeds `cWaveWindSpeed`, not patch length (contradicts ENGINE-WATER §5.2; see EC).
- Dead ends: `FUN_141de8100` (terrain bake object, `RCX = RSI` in `TerrainBakePassExecute` `0x141de7398`); `FUN_141e4ddd0` at `0x141e4e8cc..` copies matrices. Writer scan of `0x141000000..0x142100000` for encodings of `+0xb2c..+0xb38` hit `FUN_141c704e0`, `FUN_141c70b20`, `0x141c52174` (stack var in `ProcessRenderMessage`) — not an absence claim. Live check: read `*(0x1462bc748)+0x13c..+0x178` and `*(*(0x1462bc7d0)+0x4d60)+0x1048+0xb2c..`.

#### E6.2 Ambient `<Water>` census (AC, all 116 documents, 465,766 B)

**CONFIRMED (data counts):** PseudoXML (close tag `</>`). 89 local documents, every one with `<Water>`; 27 global, none (loader path `GlobalAmbientName` → `ambientsettings/local/<name>.xml`; `<GlobalName>` points local→global). 11 fields, docs / range (median): `ViewDepth` 89, 5.3..48 (12.7); `LightDepth` 89, 0.1..23.8 (10); `WaterColorDeep` 88 x 0..0.2856 y 0..0.4; `WaterColorShallow` 88 x 0..0.9333 y 0..0.9804; `WaveSize` 88, 370..1500 (850); `WaveAmplitude` 0.25..1.3 (0.5); `WaveChoppiness` 0.49..1.6 (1.4); `WindDamping` 0.28..0.63 (0.3); `Absorption` 1..12 (3.5); `WaveSeed` 13..15 (13); `CausticsIntensity` 73, 0.1..2.9 (0.5) — missing on 16 → `RO-WATER water.caustics`. All read by `AmbientWater`. `local/screenshot_earth_bob.xml`: 30-field block, 19 extra (`Version WaterColor ViewDepthExponent CausticColor WaveAmplitudes0..2 WaveChoppiness0..2 WaveFrequencies0..2 WaveVelocities0..2 FoamCreationStrength FoamCreationThreshold FoamStreaking`) — older model, no island names it (**INFERRED**); reader should report unconsumed fields. Anno 117 vocabulary (`data/base/config/engine/ambientsettings/amb_*`, `<ShallowWaterDepth>`, `<ScatterColor>`) out of scope → docs/anno117/. Tool `tools/annore/ambient_water_census.py` (`--fields`); extract via `dump.cs`.

#### E6.3 Water asset map and loaders (AM)

Shipped (archive index, 14 terms; `--water-audit` 301/301, 0 failed): 14 shader files (`water_ocean.fx` 57,960 B …); ocean UI icons `bg_ocean_*` are not sea assets; grids 4 B/cell and 1 bit/cell (detail D3/E7.2); splines 911 paths / 14,266 knots (`River` 521/8,217, `CoastLine` 369/2,968, `Lake` 6/59, `GameObject/River` 15/140, 2,214 non-water; 517 with `WaterColor`; 0 malformed); waterfalls 69 paths, 6 `.cfg` + 20 `.rdp`; 4,765 placements on 100 islands; `caustics.dds`, `ripples.dds`, `waterfall_foam_*` / `effects_water_foam_01_*`. "river": 41,639 path hits are mostly island bundles `data/sessions/islands/pool/...river...a7m` and their pages (`.ctt` 14,712, `.tmc` 6,852, `.dds` 19,641) — no separate river asset. Example names `EditorObject/River`, `moderate_l_01_river_01.a7m`.

| data | string | site | callee | status |
|---|---|---|---|---|
| `WaterInfos` | `0x145201038` | `0x14f99d38e` (obfuscated `0x14f…`) | `0x140099350` | PROVEN resolver; chain `FUN_141DBEEB0` by FNV-1a (`IslandWater.cs`, `ENGINE-SEQUENCE-ISLANDS.md` §4) |
| `cWaterFlowMap` | `0x1451f6c30` | `0x141d1bccc`, `0x141ec59c1` | `0x14004f950` | LOCATED (water manager `0x141d1…`, `0x141ec…`) |
| `SessionWater m_pWaterFlowTex` | `0x1451f6bc0` | `0x141d196e7` | `0x140051850` | LOCATED, debug name |
| `RiverGrid` | `0x145076a40` | `0x14029235b`, `0x1402923ba`, `0x1402924f6` | `0x1402b66a0` | PROVEN |
| `CausticsIntensity` | `0x1451e8ca8` | `0x141c71451` | `0x140090960` | PROVEN |
| caustics path | `0x14520d420` | `0x141ec353e` | `0x140051850` | PROVEN hardcoded engine path |
| `EFT_PARTICLE` / `EFT_INLANDWATER` | `0x14507c2d0` / `0x14507c2e0` | `0x1415ed3a8` / `0x1415ed393` | `0x14160a920` | LOCATED effect factory |
| shader paths | `0x1451eb420` | `0x141cb756b` | `0x140051850` | PROVEN literals; `water_ocean.fx` name is composed |

Instruction reads 2026-11-24: `0x140090960` — `140090983 CMP byte ptr [RCX+0x91],0x0` / `14009098a JNZ 0x1400909f7`; write arm `14009098c CALL 0x14008b120` → `0x14008bb90`, `0x14008b280`; read arm walks `[RCX+0x20]`, compares name, match → `0x14008bb90` return 1, else `0x14008c070` (`+0x91` read/write flag). `0x1402b66a0` — `1402b66aa CMP byte ptr [RCX+0x40],0x0` / `1402b66b4 JZ 0x1402b66f0`; read `1402b66b6 CALL 0x140099350`, link `1402b66c5 CALL 0x141f7aa60`, `1402b66ca DEC dword ptr [RBX+0x78]`; write reaches `0x140098f20`/`0x140098ec0` (`FileDb_WriteTag` / `FileDb_WriteEnd`). `0x140099350` — `140099366 CALL 0x14004f950` name, `140099374 CALL 0x1400b1f40` index (-1 = none), walks nodes comparing `*(short *)(node+0x10)+4`, pushes onto vector `param_1+0x88`, count `+0x78`. So the grids load through the generic FileDB named-field machinery. Math layers: data (ambient, grids per `functions_water.fxh:45-63`, splines, `.cfg`/`.rdp`), shipped shaders, exe (`0x141daa620` / `0x141daaf70`, `0x141d18260`, particles). Still missing (AM §4): decode-verify `0x14160a920`; exe-side `.rdp` field order; where `water_ocean.fx`'s name is composed. Artifacts `%TEMP%\phx\water-assets\*.txt`, `%TEMP%\phx\water-audit-all.csv`; `ghidra.ps1 whereis --raw`.

### E7. Water, rivers, waterfalls and weather survey and port plan (WP, 2026-11-07/08)

#### E7.1 What ships (one island, `moderate_l_01_river_01.a7m`; `RdaConsole find` 11 wildcards, 53,109 hits)

`data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01_river_01.a7m`: `<WaterInfos>` 192×192 at offset 18,178,261; `<WaterFlow>` 192×192 at 18,401,697 (pairs e.g. `-31355 255`); 32 `<BezierPath><Path><BezierCurve>` (knots `p i o w u0`), 5 `<River><WaterColor>` (signed ARGB `-16573390`); `<Water>`/`<RiverGrid>` 384×384 bits at 3,507,853 / 3,557,601. Inland shading `water_inland_water.fx` (55,548 B); passes "Render Inland Waters" `0x141c39700 → 0x141e42270`, "Inland Water SSR" `0x141c393c0` (`docs/anno1800/engine/ENGINE-PASS-INVENTORY.md:190,263`). Textures `data/graphics/shared_textures/water/` (`water_flow_01`, `water_flow_large_foam(_norm)`, `water_flowmap_twirl01`, `water_normal`), `effects/water/`. Waterfalls `data/graphics/effects/water/waterfall_*.cfg`: `MeshExtent 0`, `<Particles>` → `.rdp` (`…/waterfall/waterfall_falling_white_bottom.rdp`), `fallin_water_plane.rdm`. 39 `.rdp` under `particles/water/`, ~85 total (`docs/evidence/1800/audit/ARCHIVE-FILES-2026-11-07.csv`). Water decals 52, canal props `dlc06/graphics/props/water_canal/` 60. Weather: `moderate_01_uncle_rain.xml`, `…_rain_heavy.xml`, `…_jailer_fog.xml`, `fpp_storm_test.xml`; `rainstreak`, `rainsplash`, `fog_*`, `weather*` textures; pass "CloudLayer/Rain/Snow" (`docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md:406`); snow `posteffect_snowdrift.fx`, `functions_snow.fxh`, `snow.cfg`. Weather ambient selector **NOT FOUND**. Raw lists `%TEMP%\opencode\water-weather-files.txt`, `%TEMP%\opencode\water-families.txt`, dump `%TEMP%\opencode\river-dump\`.

#### E7.2 Step 1 (reader) and population (301/301, 0 failed, 2026-11-08)

Reader `src/IslandEditor.Sequence/IslandWater.cs`, `SequenceCore --water-audit`; report `%TEMP%\opencode\water-audit-all.csv` / `%TEMP%\opencode\water-audit-all.log`. Leads `0x1451f6610` m_pWaterInfoTex, `0x14520d3f0` cWaterInfoMap, `0x1452bbbd8` MissingWaterInfolayer. Grids: `WaterInfos` 301/301 non-zero, 32²×28, 64²×105, 96²×41, 128²×13, 160²×82, 192²×29, 384²×3; `World Water` non-zero 299; `RiverGrid` non-zero 68. Splines: River 521/8,217 on 114 islands (500 knots with `WaterColor`), Lake 6/59 on 6, CoastLine 369/2,968 on 159, other 2,214/17,766 (204 `EditorObject` + 2,010 `GameObject`). Waterfalls: 47 asset records. **187 islands have non-zero `WaterInfos` and no River spline; 295/301 no Lake** → inland cannot be spline-only (CONFIRMED, counts).

#### E7.3 Render-object factory and the water manager (CONFIRMED, instructions)

`INLANDWATER_CREATE` lookup `0x141c65c70` (`0x141c65cb4` `and cl,0x1f` / `0x141c65cb7` `cmp cl,0xc`, table `+0x178`/`+0x180`, bytes `+0x190`) → `0x141e77310`. `0xc` is the handler category byte, not the type; type space `0..0x26` (`FUN_141d1d0b0`, tables `0x141d1d430` / `0x141d1d450`), others fall to `RenderObjectFactoryCreate` `0x141c3dd70` = `NFW`'s `ZDU` vtable `0x1451f18f0` slot 1 (`0x1451f18f8`; slots `[0] 0x141c3e920`, `[2]`/`[3]` (`0x1451f1900`, `0x1451f1908`) `0x1443d7da0` abort). `(this, uint8 type)`, `cmp rdx,0x27`; refs `0x141d1d416`, `0x141d37db7`, `0x141d57e8e`, `0x141d1ddb0`. Switch `jump_table_141c3e874` (`.text` 0x141c3e874, 35 refs): `0x141c3dd94` lea base, `0x141c3dd9b` `mov ecx,[rdx + type*4 + 0x1c3e874]`, `0x141c3dda2` add, `0x141c3dda5` jmp. Cases: 0,2-6,0x26 → `0x141c3e85a`; 1 `0x141c3dda7`; 7 `0x141c3e7ff`; 8 `0x141c3defe`; 9 `0x141c3ddc5`; 0xa `0x141c3df1c`; 0xb `0x141c3dde3`; 0xc `0x141c3e128`; 0xd `0x141c3e146`; 0xe `0x141c3e164`; 0xf `0x141c3e1f7`; 0x10 `0x141c3e7e4`; 0x1b `0x141c3e215`; **0x1c water `0x141c3e233`**; 0x1d `0x141c3e327` (0xb8 B); 0x1e `0x141c3e50b`; 0x1f `0x141c3e529`; 0x20 `0x141c3e581`; 0x22 `0x141c3e6ae`; 0x25 `0x141c3e7c9`; 0x27 `0x141c3e841`. Bases written `DABU`/`ZJ5` (`DABU::VTable***`, `arg_20`).

Water case: `0x141c3e233 mov ecx,0xe8` (not `0x4b8` misread, not 0x188); vtables `0x141c3e244..0x141c3e26a`; sub-object `0x141c3e26e mov ecx,0x20` / `0x141c3e273 call 0x1443d5968`, `0x141c3e286..` → `[rbx+0x10]`; `0x141c3e2ac lea rcx,[rbx+0x30]`, `0x141c3e2c3 mov edx,0x18`, `0x141c3e2cc call 0x1443d612c` (three vectors, ctor/dtor `0x140053fc0`/`0x1400afaa0`); `0x141c3e2d2..` zero `+0x80..+0xcf`; `0x141c3e2ff` store global `0x1462bc7b0`; `0x141c3e306..`. Vtables `[obj+0]` `0x145207eb0` (slot 0 `0x141e76e80` deleting dtor; earlier `0x145207908`), `[obj+8]` `0x145207f48` (`0x141e77810`; earlier `0x1451fd280`), `[obj+0x10]` `0x145203a10` (`0x141f23110`). Dtor: `mov edx,0xe8`, `0x1443d619c(obj+0x30, 0x18, 3, dtor)`. Field map `+0x30/+0x48/+0x60` vectors; `+0x18/+0x20/+0x28` free list; `+0x78` technique (`BeginTerrainTechnique(lVar16=b7b0+0x78,0)`); `+0x80` ready byte; `+0x88` CB object (`0x141e41870`); `+0x90` target (`0x141e420b0`); `+0xa8..+0xc8` world rect + reciprocals; `+0xd0` reflection RT `(x+0x7f)&~0x7f` (`0x141e77570`); `+0xd8` texture (`0x141e41340`); `+0xe0` enable byte.

#### E7.4 Consumer: three lists of page pointers; who fills them (OPEN)

`0x141e422b9` loops 3 vectors (`[rcx+rsi]` / `[rcx+rsi+8]`) calling `0x141e42910`; `0x141e420ca` walks `+0x10/+0x18`, items' `+0x80`; `0x141e4237a` same loop with 4. In `0x141e42910`: `141e42ac6`..`141e42ae7` `(index+2)*3`, `sar 3` → 8-byte elements; `141e42dea mov eax,[rcx+0xac]`, `shr 0x10` W / `movzx` H, `141e42e13 call [r10+0xa0]` area, `141e42e1c [rax+0xa8]` 2-D, `141e42e3d [rax+0x98]` 1-D, `141e42e4b` next; release `[rbx+0x130]` via `[rax+0x30]`, zero `[rbx+0x168]` (`0x141e42e91..0x141e42eb0`), `rbx` from `[0x1560 + tls]`, gate `[tls+0x14]`. Shape PROVEN, pointee INFERRED: page-based geometry. `0x1462bc7b0`: 14 refs in `.text` (WP §1b.4; 24 in the step-2 count) — one writer `0x141c3e2ff`, readers in `0x141e414d0..0x141e423c0`. Fill code UNKNOWN: vtables only ctor/dtor `lea`; the three `create(0x1c)` sites `0x141cd4b65`, `0x141e0dc4d`, `0x141e7285c` (`edx=0x1c`, write `+0..+0x1b` = 28-byte records, withdrawn as creators); 25 callers of `vector<void*>::resize` `0x1402479a0` none pass `+0x30/0x48/0x60`; remaining: boot table walk or `.text1`.

#### E7.5 Registry writer and texture build

`0x141c54a60` `SetObject(reg, id, ptr, kind)`: `0x141c54a77 lea rsi,[rcx+0x178]`, `0x141c54a99` id+1, `0x141c54aad call 0x1402479a0`, `0x141c54ab5 lea rcx,[rbp+0x190]`, `0x141c54abc call 0x140092240`, `0x141c54b0d` `ptrs[id]`, `0x141c54b1d` `types[id] = r9b` (no literal store to `[object+0x190]`; grows to `index+1`). 22 sites/kinds: `0x14110841b` 6, `0x141c55002` 3, `0x141c5cfcc`/`0x141c5d0dc` 4, `0x141c5da1a` 0x10, `0x141c5dc2e` 0x11, `0x141c5ddd2` 9, `0x141c5f763` 0, `0x141c623b6`/`0x141c6314c` 1, `0x141c633d6` 0xc, `0x141c65cf5` 0xa (water body from `0xa4`), `0x141c65f46` 7, `0x141c666ba` 5, `0x141c68254` 6, `0x141c6a6ac` 0xe, `0x141c6ab9f` 0xf, `0x141d09561` 8. Kind 0xc: `0x141c633b9` singleton `0x1462bc740`, `0x141c633c0 call 0x141e96c20` (0x118 B, vtable `0x1451f4d98`, `std::string` +8, list +0x28), `0x141c633ca mov r9b,0xc`. Texture build `WATER_INFO_UPDATE` 0xa0: `0x141c4d0bd` → `0x141c65a10` → `0x141d19000`, cells copied unchanged (`141d191a3`/`141d191ae`) at `(x >> 1, z >> 1)`, `0x141d193b0` one mip format id 6 `RF_R8G8B8A8` (`141d19444`). Viewer 2026-11-08: `r` → `viewDepthRange` (`water_ocean.fx:454`); later status D2/D8.

#### E7.6 Step 2 chain (2026-11-08; `0x141e42270` = pass 46 body, consumer, `ENGINE-PASS-INVENTORY.md:263`)

Consumer `0x141e42270` resolves `0x1462bc748` (`call [rax+8]`), `0x1462bc650` (`+0x30` element, `+0x151` flag), `0x1462bc7b0`. Water body (0x70 B, `0x141e77380: lea rax,[rcx+0x70]`) by `0x141e77310` (`arg2` container, `arg3` desc, `arg4` count, `arg5` `int32_t*` vertices): `+0x14` `0xff031c32` (code default, signed -16,442,318 — not the river colour `-16573390`), `+0x18` 3, `+0x1c` 1.0f, `+0x24/+0x28/+0x2c` `+FLT_MAX`, `+0x30/+0x34/+0x38` `-FLT_MAX`, `+0x40/+0x48/+0x50` VB, `+0x58..+0x68`; pushes into `[container+0xa0]`, `[owner+0x38] = 1`, `body[0]` dirty. `FUN_141e3e3e0` copies caller blob (stride 7 dwords if desc[0]==1, else 9) — not 46/48. Vertex registry `.rdata` `0x145f24520`, 25 pairs (`0x141d4cf62 cmp r9d,0x19`; format qword `0x141d4d01e`; one ref `0x141d4cf01`), `docs/anno1800/engine/engine-vertex-formats.tsv`; missed first: `StreetTangentVertex` (`0x5f24610`, `G3f_B3f`), `DClusterVertex` (`0x5f246a0`, `P1d_T1d`). `InlandWaterVertex P3f_T4b_T4b_T4b_T2f_T3f_T1u` 46 B **INFERRED** (`u=2` from `NuggetsVertex` 16-B `.tmc` stride `141ddf2dd` / `141ddf2e3`, `C4u`; earlier 48 from `u=4`); `OceanVertex`/`WaterVertex`/`WaterParticleVertex` `P2f`; `UnderwaterVertex P3f`.
Registry lookup (verified `ProcessSessionCreateTerrain` `0x141c63620` and `0x141c65c70`): index -1 → `*(0x1462bc740+0x10)`; `tag & 0x20` skip; `tag & 0x1f == 0xc` session (`ptrs[i]`). Log `"Creating terrain for session '{}'"` `0x1451e5228` (`object+0x48`, SSO `0xf < [obj+0x60]`) → `FUN_141dbe800`. Strings `rd3d::CRenderInterface::ProcessSessionCreateTerrain` `0x1451e51f0`, `ProcessSessionCreate` `0x1451e5160`, `ProcessSessionDelete` `0x1451e51a8`, `ProcessSessionDeleteTerrain` `0x1451e5250`, `ProcessSessionCreateEmptyIsland` `0x1451e52b0`, `...\RenderEngine\Common\RenderInterface.cpp` `0x1451e5050` (all `Process*` handlers). `0x141c65c70` callers `0x141c4d5c2`, twin `0x14f8ee2dd`; `0x141c65d10` = `jmp 0x14f8fbb80` (`FUN_14f8fbb80` calls `FUN_141e3e3e0`).
`ProcessRenderMessage 0x141c46150` (55,876 B, decomp failed), table `0x141c53648` RVAs: `0xa3` `0x141c4d450`, **`0xa4` `0x141c4d4a9`** (ret `0x141c4d5d6`), `0xa5` `0x141c4d5d7`. Name table `0x1451f0d10`: 0x81 SESSION_CREATE_TERRAIN, 0xa0 WATER_INFO_UPDATE, 0xa1 WATER_CHUNKS_UPDATE, 0xa2 WATER_SET_DESC_FFT, 0xa3 WATER_SET_WATER_INFO_DEBUG_MODE, 0xa4 INLANDWATER_CREATE, 0xa5 INLANDWATER_UPDATE, 0xa6 INLANDWATER_DELETE, 0xa7 INLANDWATER_SET_HEIGHT_OFFSET (wrong base `0x1451f0c00` corrected). Payload `{id, desc, count, vertices, index}` via `[rdi+0xa8]` `vtable[0x50]`. Slot `+0x38` on `rd3d::CMessageQueue` (`0x1451f1a60`) is append, not `Create(type)`; factory = `obj->vtable[7]` computed. Poster of 0xa4 OPEN: 115 `mov edx,0xa4` hits; post helper `0x141c5a060` callers `0x1402885d8`, `0x1411763a8`, computed opcode (`FUN_1408949c0` / `FUN_1402a84a0(…,5)`); `FUN_1411762d0` same form. Binder `FUN_141e423e0` (BN): guard `*(arg2+0x150)`, `cInlandWaterClusterFlowTex` via `sub_14004f950`, vectors `arg2+0x108..+0x110` and `arg2+0x138..+0x140`, `sub_14004e920`, fallback `sub_141e676e0`. Search log: engine singleton `0x1462d7748` (`ZDU` ctor `0x141c376e0` at `0x141c37783`), variant `0x1462d7888` by `0x141c43a20` (`ZFH` `0x1451f3fb8` / `ZIX` `0x1451f5638`); managers `+0xf0` (40×0x28), renderers `+0x230` (26×0x28), `0x141c41305` walks `vtable[0x50]`; `mov edx,0x1c` sites `0x141cd4b6d`, `0x141e0dc55`, `0x141e72864` are byte sizes. Later inland status: C10/C15.

#### E7.7 Remaining plan steps (WP §2, historical 2026-11-07)

3 flow/foam (`water_cluster_flow.fx` + `shared_textures/water`); 4 `.rdp` reader + particle pass; 5 waterfalls (`.cfg` + `fallin_water_plane.rdm`, `model_water.fx`); 6 weather selector, "CloudLayer/Rain/Snow", snow; 7 ocean completion. Current status in C12/D8.

#### E7.8 `WATER_SET_DESC_FFT` (0xA2): consumer decoded; the 2026-11-29 "sender" was OpenSSL and is withdrawn (Anno 1800, 2026-11-28/29)

Read on `ghproj_anim` (`Anno1800.exe` sha256 `c323fd6b…a1e7`). Replaces the one-line row in §E7.6 and corrects §A4.3 ("document values arrive through the `WATER_SET_DESC_FFT` message") and §A20 #20 ("copies 12 floats").

**Dispatch.** Table `0x141c53648` entry `0xa2` is the 4-byte RVA `0x1c4d399` (`hex 141c538d0` = `99 d3 c4 01`) → case `0x141c4d399` inside `ProcessRenderMessage 0x141c46150`; name table `0x1451f0d10[0xa2]` = `WATER_SET_DESC_FFT`. The case pops **three blobs** from the message object at `[RDI+0xa8]` (the object the drain stores there: `141c45f60 MOV [RCX+0xa8],RDX`) through its `vtable[0x50]`:

| pop | count dest | pointer dest | consumer use |
|---:|---|---|---|
| 1 | `[RBP+0x6dc]` | `[RBP+0x1a50]` | `RDX` = desc |
| 2 | `[RBP+0x6e0]` | `[RBP+0x1a48]` | `R8` = five-dword set |
| 3 | `[RBP+0x6e4]` | `[RBP+0x1a40]` | `R9B = byte [ptr]` = flag |

```
141c4d3c5  CALL qword ptr [RAX+0x50]      ; pop 1
141c4d3f2  CALL qword ptr [RAX+0x50]      ; pop 2
141c4d41f  CALL qword ptr [RAX+0x50]      ; pop 3
141c4d422  MOV RAX,qword ptr [RBP+0x1a40]
141c4d429  MOVZX R9D,byte ptr [RAX]       ; flag = blob 3 byte 0
141c4d42d  MOV R8,qword ptr [RBP+0x1a48]
141c4d434  MOV RDX,qword ptr [RBP+0x1a50]
141c4d43b  CALL 0x141c65b50               ; OceanSim_SetDescFFT
```

**Consumer `OceanSim_SetDescFFT 0x141c65b50`.** `refs` finds exactly one reference, `0x141c4d43b`, so the handler is its only caller. It ignores `RCX`, takes `manager = [0x1462bc748]`, `sim = [manager+0x4680]` (`141c65b50`/`141c65b5e`), and:

| instruction | effect |
|---|---|
| `141c65b65`, `141c65b71` | compares `desc[0]` with `sim[0]` and `desc[2]` with `sim[8]` |
| `141c65b79`..`141c65b81` | on difference: `r10b = sim[0x1fc]`, `sim[0x68] = 1` (dirty) |
| `141c65b85`..`141c65ba0` | copies **0x38 B = 14 floats** `desc → sim+0x00..+0x37` (three `MOVUPS` + one `MOVSD`) |
| `141c65baf`..`141c65bfe` | flag ≠ 0: four floats + int `arg3 → sim+0x38..+0x48` (set **A**) |
| `141c65c03`..`141c65c4e` | flag = 0: the same `arg3 → sim+0x4c..+0x5c` (set **B**); difference only sets dirty |
| `141c65c51`..`141c65c56` | if `r10b`: `sim[0x1f8] = 0x168` (360) |

So the message is `{desc14, set5, flag}` — 14 floats, not the 12 §A20 #20 records — and the flag selects which of two adjacent five-dword wave sets is overwritten. The 14 floats are the block the sim constructor `FUN_141d157b0` also writes (`0x141d157f2..0x141d15868`: patch, `1/256`, choppy, Perlin size/speed/amplitude/gradient/octave, §E6.1); set A is the constructor's `{0.33, 250, 1, 1000, 0}` and set B its `{0.35, 900, 0.3, 1000, 13}` (`sim+0x38` / `sim+0x4c`, §E6.1 table indices 14-18 / 19-23). The 360 countdown is armed when `desc[0]`/`desc[2]` change (only those two of the 14 are compared) or when a set-A value changes; a set-B-only change marks dirty without arming it.

**Sender: WITHDRAWN (2026-11-29, later same day) — the match was OpenSSL, not game code.** The function described
below is part of the **OpenSSL TLS state machine**: its callee `sub_14476a960` embeds the source path
`D:\Projects\AnnoEngine\Source\ExternalComponents\Ubiservices\external\harbourcommon\libraries\_fetch\openssl\ssl\statem\statem.c`,
and the neighbouring driver `sub_14477a920` embeds `...\statem\statem_srvr.c`. The constants `0xA2`/`0xA1` passed to
`[[obj+8]+0xc0][+0x20]` are OpenSSL identifiers that merely **collide** with the water opcodes; they are not
render-message posts. `WATER_SET_DESC_FFT` therefore still has **no sender in game code**. The analysis below is kept
only as the record of what was examined; none of it may be cited as the message's producer.

<details><summary>Superseded analysis (kept for the record)</summary>

**Sender: FOUND (2026-11-29, BN `view_1`) — later withdrawn, see above.** `FUN_144778040` is a
session-state handler: it switches on `[obj+0x5c]` (states `0x13..0x2a`, jump table `0x144783b0`) and in **case `0x23`**
posts the two water messages back-to-back:

```
14477816f  MOV RAX,[RBX+0x8]                 ; render interface set
144778173  MOV EDX,0xa2                      ; opcode 0xA2 (WATER_SET_DESC_FFT)
144778178  MOV RCX,RBX
14477817b  MOV R8,[RAX+0xc0]                 ; interface at [obj+8]+0xc0
144778182  CALL qword ptr [R8+0x20]          ; post 0xA2
144778186  TEST EAX,EAX / JZ 0x14477831f
14477818e  CMP dword [RBX+0x7d0],0x2 / JZ    ; skip the update when state2 == 2
144778197  MOV RAX,[RBX+0x8]
14477819b  MOV EDX,0xa1                      ; opcode 0xA1 (WATER_CHUNKS_UPDATE)
1447781a3  MOV R8,[RAX+0xc0]
           CALL qword ptr [R8+0x20]          ; post 0xA1
```

The same case first posts **`0x22`** through a different interface (`[obj+8]+0x30`, slot `+0x20`), guarded by the
interface flag `[+0x60] & 8`, the version check `[obj] >= 0x304 && [obj] != 0x10000`, and `[obj+0x598] == 1`. So the
water init is a **state-driven pump in the session load**: set-desc, then chunks-update.

**The handler is a session-state machine.** `FUN_144778040` switches on `[obj+0x5c] - 0x13` (0..0x17 → states
`0x13..0x2a`, jump table `0x144783b0`) and returns 0/2/3 to its caller. Cases read from the decompile:

| state | action |
|---:|---|
| `0x13`, `0x15`, `0x24`, `0x2a` | `FUN_14476a960(obj)` must return 1, else return 3 |
| `0x16` | return 2 when the interface flag `[+0x60] & 8` is set |
| `0x19` | `[obj+0x22c] == 3` gate, then a shared block (`code_r0x1447782da`) |
| `0x1a` | shares the `code_r0x1447782e0` tail with `0x21` |
| `0x21` | calls the import thunk `data_144ec9988` (target `0x5e51d3e`) with 0 |
| **`0x23`** | **the water pair: `0xA2` then `0xA1`** (above), after the `0x22` post |
| shared tail | `[obj+0x28] = 1`, return 2 |

**How the handler is reached — registration found (2026-11-29).** It is not a virtual method and has no `E8` caller; the
single 4-byte RVA occurrence (`0x4778040`) is at `0x159cfd568`, i.e. the **`.pdata` entry**, not a dispatch table. The
address is instead **loaded as a value** once: `0x14476aa26 LEA RBP,[0x144778040]` inside **`sub_14476a9e0`**
(`.pdata 0x476a9e0..0x476adec`), which builds the state table on the stack. Every state contributes a **variant pair**
chosen by the same flag (`TEST EAX,EAX` / `CMOVZ`):

| state slot | default variant | alternative |
|---|---|---|
| `R15` | `0x144777c60` | `0x144788100` |
| `RBP` | **`0x144778040`** | `0x144788440` |
| `R14` | `0x144778410` | `0x1447887b0` |
| `RSI` | `0x144778de0` | `0x144789440` |

(BN disassembly of `sub_14476a9e0`: `0x14476aa16 lea r15,[sub_144777c60]`, `0x14476aa26 lea rbp,[sub_144778040]`,
`0x14476aa31 lea r14,[sub_144778410]`, `0x14476aa43 lea rsi,[sub_144778de0]`, with the four `cmove` alternatives
`sub_144788100` / `sub_144788440` / `sub_1447887b0` / `sub_144789440`.)

The table is handed to the engine's **`sll` state system** — the source path string `..\sll\state\state.c` is loaded at
`0x14476ad57` (`data_144f34210`), and the same function calls the state registrar with the stack block
(`0x14476aa6a MOV dword [rsp],0x780`). So the `0xA2` sender is a state handler of the sll state machine, installed with a
normal/alternative variant — consistent with a load path that has two engine configurations.

**What remains for the payload path.** The object at `[obj+8]` is injected: `+0x30` and `+0xc0` are the two posting
interfaces (opcodes `0x22` and `0xA2`/`0xA1`), `+0x60` the flag byte, `+0x0` a version checked against `0x304` and
`0x10000`. It is **not** `DAT_1462d6d58` (`rd3d::CRenderInterface`), whose `+0xb0/+0xb8/+0xc0` are per-thread counters
(`ANNO1800-08` §4.1/§5). Naming that object is the remaining step; the sender, its state, and its registration are now
all located.

**Binary Ninja confirmation (2026-11-29, view_1 `Anno1800.exe.bndb`, 349,785 functions).** With the 117 agent gone the
shared BN is back on `view_1`; it confirms and extends the above:

- `sub_14476a580` is the **state driver**: it sets `[obj+0x5c] = 0` (state reset), stores `[obj+0xe] = arg2`, and then
  reads the same nested interface — `rcx = *(obj+8); if (*(*(rcx+0xc0)+0x60) & 8) …`.
- Its two callers are `sub_144769f40` (`0x144769f40`) and `0x14476a030` (`sub_14476a030`). Their addresses appear as qwords in
  the descriptor at `0x144f32640` (below); they are state methods, not a per-state table.
- BN's RTTI names the library: `. ?AVSLL` and `. ?AVSLM` (SLM vtable `0x145109528`), so the sender is an `SLL` state
  handler of the `SLM`-derived state machine.

**Correction (2026-11-29): the record table is 8 records, not 24 state entries.** The qword pair
`{sub_144769f40, sub_14476a030}` occurs exactly **8 times** in `.xtext` — at `0x144f32658`, `0x144f32738`,
`0x144f32818`, `0x144f328f8`, `0x144f329d8`, then after a **0x9a0 gap** at `0x144f33378`, `0x144f33458`,
`0x144f33538` (strides `e0 e0 e0 e0 9a0 e0 e0`). Every occurrence sits at **+0x18 of a 0xe0-byte record**, and every
record begins with the identical six-qword prologue:

```
0x144f32640: 0x144775570 0x1447751c0 0x144775210
0x144f32658: 0x144769f40 0x14476a030 0x144781e10   ; the pair, then a sixth pointer
```

A header precedes the first record at `0x144f32600` (`"SERVERINFO FOR "`, `"SERVERINFOV2 FOR "`, flags `0x00010000`).
**Withdrawn:** "entry 16 = state `0x23` at `0x144f33400`", the 24-entry `index = state - 0x13` mapping, and the
per-entry method/data/version triplets. The three methods `0x144784b90`/`0x1447843b0`/`0x144784730` were read
independently and stand as session-loading helpers; the `A2` post stays in `FUN_144778040` case `0x23`.

The descriptor is reached by a getter: `sub_144766490` is `lea rax,[0x144f32630]; ret`, and its only caller
`sub_14476e200` selects versioned tables — `data_144f34570` when `[version] == 0x10000`, `data_144f34600` when it is
`0x1ffff` — and iterates entries calling a callback through `sub_14476eae0(arg1, callback())`. So this region is a
versioned "server info" record table (8 records, two groups), not the water state machine.

**Class hierarchy closed, factory found (2026-11-29, Binary Ninja `view_1`).** RTTI gives `NJF ← SLM ← SLL`
(`SLM`-for-`NJF` vtable `0x145109508`, `SLL`-for-`SLM` vtable `0x145109528`). **BN disassembly** of `sub_140bd0da0`
(`0x228` bytes) shows the **state-worker factory**:

```
0x140bd0e62  mov ecx,0x40                  ; allocate 0x40-byte worker
0x140bd0e67  call sub_1443d5968
0x140bd0e90  mov [r15],rax   {.?AVSLM::`vftable'{for `.?AVNJF'}}
0x140bd0e98  movups [r15+0x18],xmm0        ; four descriptor dwords
0x140bd0ea4  mov [r15],rax   {.?AVSLL::`vftable'{for `.?AVSLM'}}   ; final vtable
0x140bd0ea7  mov word [r15+0x30],bx
0x140bd0eac  mov qword [r15+0x38],rdi
0x140bd0f45 / 0x140bd0f77  call sub_1400dd790   ; run the worker
```

BN's **decompiler** returns only 15 lines for this function (it bails after the early-return path); the body above is
read from BN's disassembly, which is complete. So `SLL` is a 0x40-byte state worker, built and executed per request —
not the session object that owns `[obj+8]`.

The single reference to `0x145109528` in the image is this factory's `mov [r15],rax` — an object under construction, not
a stack-temporary thunk.

**Status of the payload builder.** `[[obj+8]+0xc0]` slot `+0x20` is the poster called with `0xA2`/`0xA1`. Its
implementation is not yet identified: the `SLL` path above is the state-worker factory, the state-`0x23` entry methods are
loading helpers (`0x144784b90` allocates a 0x210-byte object, `0x1447843b0` saves/copies a 0xb0-backed buffer), and
`[obj+8]` is not `CRenderInterface`. That is the one remaining unknown in this chain.

**Why the first scan could not see it.** Every check below looks for a `CMessageQueue::begin` site (`[vtbl+0x30]`,
`EDX = opcode`). This sender uses a **different interface slot** — `[[obj+8]+0xc0][+0x20](obj, opcode)` — so a begin-only
scan is blind to it by construction. The negatives below stand for that method, not for the message:

- A look-back of 48 B before every `begin` in the two executable blocks (`.text` `0x140001000-0x144ec8fff`, `.text1` `0x14682d000-0x159a29fff`) finds 1,469 sites with a `mov edx,imm32` (≤ `0x152`), 217 distinct values. Water range: `0xA0` 0, `0xA1` 0, **`0xA2` 0**, `0xA3` 0, `0xA4` 0, `0xA5` 1 (`0x141c5a230`), `0xA6` 1 (`0x141c5a2f0`), `0xA7` 0. Bases covered `rax..rdi`, `r8..r15` and `r12` (SIB form `41 ff 54 24 30`); the terrain (`0x81`) and inland (`0xA5`/`0xA6`) sites were disassembled and confirmed.
- `BA A2 00 00 00` occurs 19× overall: 15 in `.text`, 2 in `.text1`, 2 in `.link` (data, not code). None of the 15 `.text` sites is within 64 B of a `begin` (a poster sets `EDX` immediately before it), and the two `.text1` sites (`0x14b0b7f17 mov edx,0xa2`, `0x14c2ab272 41 BA… mov r10d,0xa2`) are each followed by `or edx,0x5d` / `or r10d,0x5d` inside control-flow-flattened code — opaque-predicate constants, not opcodes.
- Computed-opcode `begin` sites exist and were read: `0x141c45015 MOV EDX,R14D` in `FUN_141c44f20` (switch on the document type `[RDI]` = 0..8), `0x141c5cc54 LEA EDX,[RDI+4]` in `FUN_141c5cbd0` (`RDI` = 0 after the `0x28`-entry manager loop → `begin(4)`), `0x141c5e825 LEA EDX,[R15+8]` in `FUN_141c5e740` (`R15` = 0 → `begin(8)`). None is `0xA2` and none carries a `0x38 + 0x14 + 1` payload.

**What does drive the sea.** The manager's vtable slot 5 (`0x145206808 → FUN_141ec4e80`) tail-jumps at `0x141ec5343 JMP 0x141d17630`, whose stores copy the manager's live wave state into the sim:

| sim field | source | load / store |
|---|---|---|
| `+0x8` | `manager+0x144` (choppiness) | `141d176db` / `141d17726` |
| `+0x4c` | `manager+0x140` (amplitude, set B) | `141d176eb` / `141d17731` |
| `+0x50` | `manager+0x148` (wind speed) | `141d176fb` / `141d1773a` |
| `+0x54` | `manager+0x14c` (damping) | `141d1770b` / `141d17743` |
| `+0x5c` | `manager+0x150` (seed) | `141d1771b` / `141d1774c` |
| `+0x60` | weather `[0x1462bc7c8]+0x2c` (wind) | `141d176ac`..`141d176cb` |
| `+0x1f8` | `0` when 1 (then calls `141d16dd0`), else `-1` when > 1 | `141d1768d` / `141d1769f` |

The same function decrements the 360 counter `SetDescFFT` arms — and that setter **does** have a caller now: the
state-0x23 post above (`FUN_144778040` case `0x23`). The transition machinery is therefore live end to end: state `0x23`
→ post `0xA2`/`0xA1` → handler → `OceanSim_SetDescFFT` → armed counter → sync decrements it.

**Where the five values come from (round 2, same day).** `manager+0x140` is not a loose field block: the constructor `FUN_141ec2320` (which stores the global at `141ec2423`) builds a descriptor sub-object there (`141ec2399 ADD RCX,0x140` / `141ec23a0 CALL 0x141c6ea30`). That initialiser writes the defaults:

</details>

**Class identity (2026-11-29, BN).** `sub_141ec2320` writes the vtable sequence; BN decompiles it as:

```
*arg1 = &.?AVZJS::`vftable';
*arg1 = &.?AVBADM::`vftable'{for `.?AVZJS'};
arg1[1] = &.?AVBADM::`vftable'{for `.?AVZJE'};
data_1462bc748 = arg1;
```

So the manager is **class `BADM`** (bases `ZJS` and `ZJE`), and the global at `0x1462bc748` receives the object. An earlier
note read the class as `AVZJE` from a vtable cross-reference list; BN's decompile of the constructor is authoritative and
the class is `BADM`. The descriptor initialiser call is `141ec23a0 → 0x141c6ea30`.

Caller census of the shared initialiser `0x141c6ea30` (**BN `callers`, real xrefs, not a byte scan**): exactly **two** —
`0x141ec23a0` in `sub_141ec2320` (the manager constructor, `RCX = manager+0x140`) and `0x14f9070d9` in `sub_14f906fc0`
(the ambient apply, `RCX = ambient+0xb30`). An earlier byte scan reported four hits; the other two (`141c6fb10`,
`141c3e226`) land on misaligned bytes and are **not** callers. So the initialiser has exactly the two descriptor users
already known; it does not perform the manager copy either.

**Do we even expect a copy? (2026-11-29).** The evidence now points to **no**: the manager descriptor is initialised
from the constructor's literals (`0.5, 1.0, 850, 0.3, 13, 12, 10, 3.5, 1`), no function that names the manager writes
`+0x140` (34 decompiled), the shared initialiser only writes `manager+0x140` at construction and `ambient+0xb30` in the
ambient apply, and the per-frame path's candidate access (`FUN_141ec4e80`) is **unconfirmed in BN**: its `[rbp+0x140]`
store is a frame local, and the "comparator" reading came from a Ghidra decompile. What is solid is `manager→sim`:
`0x141d17630` copies `manager+0x140..+0x150` into the sim. The ambient descriptor therefore stays with the ambient object
and feeds the scattering blocks.

A displacement-level scan for other `+0xb30` users was attempted and **discarded**: 111 byte hits in 69 functions, but
instruction-aligned spot checks decode as garbage (`AND EAX,[RAX]`, `IRETD`) — the hits are disp32-shaped bytes inside
other instructions, not references. Absence claims here rest on decompiled function bodies, not on disp32 greps.

Consequence: `manager+0x140` = its literal preset is a **conclusion**, not a missing link. The live `sim+0x08` read
remains the only discriminator between "sim keeps its own 1.4 preset" and "manager preset 1.0 wins" (the sync writes
`manager+0x144` into `sim+0x08` when it runs).

| off | value | instruction | off | value | instruction |
|---:|---|---|---:|---|---|
| `+0x00` | `0.5` | `141c6ea8c` | `+0x10` | `13` (seed) | `141c6eaa7` |
| `+0x04` | `1.0` | `141c6ea92` | `+0x14` | `12.0` | `141c6eaae` |
| `+0x08` | `850.0` | `141c6ea99` | `+0x18` | `10.0` | `141c6eab5` |
| `+0x0c` | `0.3` | `141c6eaa0` | `+0x1c` | `3.5`, `+0x20` `1.0` | `141c6eabc`, `141c6eac3` |

Those are exactly the `<Water>` census medians (WaveAmplitude 0.5, WaveSize 850, WindDamping 0.3, WaveSeed 13), so a captured value alone cannot tell a document value from the default. The **same initialiser** builds the ambient document's water descriptor: `14f9070d2 LEA RCX,[RBX+0xb30]` / `14f9070d9 CALL 0x141c6ea30` inside `FUN_14f906fc0` (readable `.text1`), and `sub_141c70b20` then overwrites `ambient+0xb2c..` from the XML. Ambient and manager therefore carry the same 20-byte descriptor at `+0xb30` and `+0x140`, and `0x141d17630` copies the manager's `+0x00/+0x04/+0x08/+0x0c/+0x10` into `sim+0x4c/+0x8/+0x50/+0x54/+0x5c`.

The **copy** `ambient+0xb30 → manager+0x140` is not in the readable code: the 34 functions that reference `[0x1462bc748]` were disassembled and contain no store to `+0x140..+0x150`; the manager create `FUN_141ec2550` has no `+0x1xx` store at all and the constructor only initialises the descriptor; 1,253 byte hits for the ambient displacements `+0xb2c..+0xb60` confirm instructions only inside the ambient objects (`sub_141c70b20`, `FUN_141c704e0` and neighbours). The remaining candidate is the `.text1` apply path — the same place a `0xA2` sender would hide.

**Descriptor-writer search, re-run with instruction evidence (2026-11-29).** A second, stronger pass gives the same negative with its scope:

- RIP-relative scan for the manager global: **66 references in 34 functions**; all 34 decompiled (`bn_function_decompile`) — **no store into `+0x140..+0x16c`** in any of them.
- Byte-level store scan for vector stores into that offset (`0F 11`/`0F 29` with `mod = 10` and `disp32 = 0x140`, any register): **102 sites** in `.text`/`.text1`, **none inside those 34 functions**.
- **BN covers the whole tail** (`at 0x141ec525d` → `sub_141ec4e80 (0x141ec4e80..0x141ec5347)`); the earlier
  `function_not_found` was the MCP's exact-start requirement, not missing analysis. The `movups [rbp+0x140]` at
  `0x141ec525d` is a **frame local**, not the manager: the prologue sets `lea rbp,[rax-0x798]`, and BN names the target
  `var_658_1`. BN's decompile (173 lines) contains no `arg1+0x140` or `0x1462bc748` access. The "comparator" reading
  (`manager->0x140 != live->0x4c`) came from a Ghidra decompile and is therefore **not confirmed in BN** — treat it as
  unverified until re-read in BN.
- The global is a **pointer**: `0x141ec2400` decompiles to `puRam00000001462bc748 = param_1`, so `manager+0x140` means `(*0x1462bc748)+0x140`, not a field of the static.

So the arrow is still open, but bounded: the copy into `manager+0x140` is not in any function that names the manager, and within those functions the field is only ever compared. Tooling note: for this function the Ghidra decompiler covers the region BN splits — use it when the BN function ends early.

**Round 3 — the sim's own descriptors are literals too.** `FUN_141ec2550` (manager vtable[0], the session init) builds three descriptors on the stack from code literals and passes them to the sim constructor (`141ec262c LEA RDX`, `141ec2633 CALL 0x141d157b0`, result stored at `141ec2639 [RBX+0x4680]`):

| stack | size | literal | values |
|---|---|---|---|
| `[RBP+0x1f]` | 0x38 | `0x14550f780`/`0x14550f7e0`/`0x14550f1f0` (0x10 each) + `0x14550d610` + `0x14550d894` | `{4096, 1/256, 1.4, 2.6, 0.3, 35, 39, 46, 2.0, 2.2, 2.6, 0.45, 0.23, 1.09}` |
| `[RBP-0x19]` | 0x14 | `0x14550f830` (0x10) + int `0` | set A `{0.33, 250, 1.0, 1000, 0}` |
| `[RBP+0x7]` | 0x14 | `0x14550f820` (0x10) + int `0xd` | set B `{0.35, 900, 0.3, 1000, 13}` |

These equal the constructor's own defaults (`FUN_141d157b0` writes the same 14 floats and both sets at `141d157f2..141d1588d`), so a new sim starts at one fixed preset. The manager's descriptor at `+0x140` is a **different** preset (`{0.5, 1.0, 850, 0.3, 13, 12, 10, 3.5, 1}`), and the per-frame sync makes that the live set B — so the wave set the FFT build reads (`cbHeightMapInit`) is the manager's literal preset, not the sim's own.

This leaves two open items and one viewer flag:

- the copy that would write `manager+0x140` (and possibly the sim's 14-float header) from the ambient document is still missing — §EO;
- captured `cChoppyScale` 1.4/1.6 is in tension with the code, not a proof of either side: `sim+0x08` is written from `manager+0x144` by the sync (`141d17726`), the manager descriptor default at `+0x04` is `1.0` (`141c6ea92`), and the executable contains exactly **one** 14-float descriptor literal block — the 1.4 one (`searchbytes 00 00 80 45 00 00 80 3b 33 33 b3 3f` → 1 hit at `0x14550f780`; the 1.6 prefix `cd cc cc 3f` → 0 hits). If the sync ran every frame, a capture would read `1.0`; a capture reading 1.4/1.6 therefore means either the manager descriptor is overwritten (transport not found) or the sync is not per-frame. The live read of `sim+0x08` separates the two — neither is proven here;
- the viewer reads `<WaveAmplitude>`/`<WaveSize>`/`<WindDamping>`/`<WaveSeed>` for this block, which the capture evidence supports. The literal preset is the pre-apply default, not the intended value. No viewer change.

**Consequence.** `0xA2` is a dispatcher case with a complete consumer **and a located sender**: `FUN_144778040`
(session-state handler, case `0x23`) posts `0xA2` and then `0xA1` through `[[obj+8]+0xc0][+0x20](obj, opcode)` during the
session load. The earlier "NOT FOUND" was a scope error — the sender does not use `CMessageQueue::begin`. The run-time
sea state reaches the sim through `manager+0x140..+0x150` (whose own writer is still unknown, §E6.1/§EO), and the first five of those fields are the `<Water>` values the viewer already reads. The viewer must not expect a `WATER_SET_DESC_FFT` post at island load: the five-dword set it would carry is the same data the manager sync writes. The inland counterpart of this table is in §E7.6 (`0xA4` poster still OPEN; only `0xA5`/`0xA6` have literal posters).

**The dispatch cases are thin (2026-11-28).** `0xa1 WATER_CHUNKS_UPDATE`'s case (`0x141c4d25f`) calls `0x141c65ac0` (143 B, 12 blocks, no unwind entry), which does the chunk work; `0xa2` is the exception that calls its consumer `SetDescFFT` directly. The 34 such render-message work functions (opcodes `0x58`–`0x14b`) are tabled in `docs/evidence/ENGINE-FUNCTION-INVENTORY.md` §14.6.

**Manager vtable slots identified (2026-11-28).** Slot 2 `0x141ec2970` is the readiness predicate (four pointers at `+0x78..+0x88`, each non-null with `[ptr+0x151]`, then `[+0xe8]`); slot 10 `0x141ec53c0` advances the sim's 3-slot ring (`[sim+0x198]` and `[sim+0x19c]` mod 3). Neither has an unwind entry, so both were absent from the `.pdata` inventory (`docs/evidence/ENGINE-FUNCTION-INVENTORY.md` §14.8).

### E8. Water stencil: depth copy, state blocks, decal test (WS, 2026-11-14)

Runs: Anno 1800 `campaign_moderate_player01_01` and Anno 117 `celtic_island_medium_01`, 1280x720, MSAA 2x (`engine.ini` UltraHigh, `Anti-Aliasing` 1); follows `docs/audit/STENCIL-FORMAT-2026-11-14.md` §6. Viewer snapshot.

#### E8.1 `cDepthBufferCopy`
`psWaterFFT` samples depth at t7 (`water_ocean.fx:443`), engine reads copy `cDepthBufferCopy` (`constants.fxh:302`) from "Copy Default" (`vs 2062 / ps 2063`). `Dx12Viewer.CreateDepthCopy()`: `R32G8X24_Typeless`, SRV `R32_Float_X8X24_Typeless` at heap slot 187 (`WaterPass.DepthCopySrvSlot`). `CopyDepthForWater()` after opaque: `DEPTH_WRITE → COPY_SOURCE`, `CopyResource`, → PSR; surf keeps live depth. MSAA kept (no `R32G8X24` resolve); `WaterPass.Draw` binds root 1.

#### E8.2 State blocks (`defines.fxh:71,73`: `WATER_CUTOUT_STENCIL_REF` 1, `WATER_STENCIL_REF` 4; `OMSetStencilRef` per draw)
Ocean `PipelineDescription` (`water_ocean.fx:1228-1239`): engine-default depth LESS/write; stencil `NOT_EQUAL`, read 1, write 4, ref 5 (`CUTOUT\|WATER`), pass REPLACE. River `RiverPipelineDescription` (`water_inland_water.fx:1330-1336`): ALWAYS, write 4, ref 4. `RiverClearDepthPipelineDescription` (`water_inland_water.fx:1347-1363`, `sbInlandWaterClearDepthOnOcean`): DepthFunc ALWAYS, colour mask 0, EQUAL read 4 ref 4; `RiverDefault` p0 `vsRiverClearDepth` z = w, `psRiverClearDepth`, p1 ribbon (`water_inland_water.fx:1424-1442`), `WaterPass.DrawRivers`.

#### E8.3 Decal test, clear, log
`prop_decal.fx:317-334` (`sbProp`): `StencilEnable`, EQUAL ref/mask 4, `ZWriteEnable FALSE`, `OMSetStencilRef(4)`. `.cfg` terrain decals keep ungated `PropPass.PipelineTerrainDecal` (`TerrainBakeDecal`, `RO-SHIPPED-BAKE-STAGES`; per mesh `PropGpuMesh.TerrainDecal`, `Passes/PropPass.cs`). Clear depth+stencil. The `prop.decal` omission was replaced by Info lines.

#### E8.4 Verification (measured)
1800 frame `20C794AC1408FAE5EE5FD91AF0809EBC` → `830D615F81039E155B2F3CFD21FD6FA7`: 897 px = 0.097 %, mean 14.41, max 70; 882 inside water mask (98.33 %), 15 outside (1.67 %, MSAA edge, net −10 px). 117: `881BA4BC40BAA3A3DEA10E844071BC05` → `E13C9B99A290E7B639B00987EB4DBB78`, 991 px = 0.108 %, mean 15.47, 991 inside (100.00 %). Later tree `BD49362A74C15F29296A19A94DE50F9D` / `AC886F51B6544725B403927F2F016B5A`. Cause: `Water.hlsl:601-611` 1 mm epsilon replaced by PSO LESS; `DepthWriteMask` ZERO control gives the same 897. `--debug-device`: unchanged 29×`d3d12:538`, 1×646, 8×989 (1800), 21/9/8 (117), exit 4; later 1027×538, 23×654, 3×1001 from cluster work. 538 = resource state PSR vs non-pixel in compute table; 646 = SRV in UAV range (heap offset 185, param 3); fix (`ALL_SHADER_RESOURCE`) in `Rendering/ShippedOceanFftChain.cs`, `Passes/PhysicalWavesPass.cs`, not done. Build 0 warnings; concurrent tree (`Rendering/Clusters/*`, `Rendering/GpuTimers.cs`, `OceanSpectrumModel`) failed `cluster-pso` and `Dx12Viewer.Clusters.cs:633` (`CS0841`). Sea: `moderate_l_01` t100 vs t103 363,202 px (39.4 %), reference 43,696 did not reproduce; surf `Dispatch(256,256,1)`. Rivers `colony01_l_06_river_01` 5 rivers 888 vertices 878 triangles.

#### E8.5 Anno 117 (labelled; see docs/anno117/)
Anno 117: `RecordAerialPerspective` samples `_depthCopy`, mirror plane `ReflectionCamera.MirrorHeight`, haze unchanged.

### E9. Who references the `WaterInfos` / `WaterFlow` tags in the exe (RD3D-TERRAIN §7, 2026-11-03)

Source: `reference/testings/RD3D-TERRAIN.md` §7. Grid sizes and channel meanings are in A2.1 #9/#10 and §EC row EC-T1.
- The tag literals `WaterInfos` and `WaterFlow` are referenced **only** in `FUN_141dbeeb0` (island data-resource
  serializer, `__FILE__` `...\Common\Session\Session.cpp`, log tag `rd3d::CSession::ProcessResource`), which calls
  `CTerrainIsland::SerializeBinary` `0x141dd6890` at `0x141dbefac`. CONFIRMED (string xref, 2026-11-03).
- No function in the terrain range `0x141dc0000..0x141e40000` references either tag: the terrain renderer does not read
  the water grids. CONFIRMED for that range only.
- `SerializeBinary`'s own tag set (`STR:` list): `Terrain`, `Version`, `MaterialSetFileName`, `MaterialIDs2`,
  `MaterialAlphas2`, `TintsMap`, `GritMap2`, `SlushMap`, `ActiveMap`, `Tints`, `GritMap`, `AllNormalMapLevels`,
  `TintMapLevels`, `CoarseHeightMap` — no `WaterInfos`/`WaterFlow`/`Heightmap`; `Deltas`/`Downsampled` come from the
  nested `CHeightPage::Serialize` / `ByteMap::Serialize`.
- The consumer is the water pass (`cWaterInfoMap` / `cWaterFlowMap`, A-part and §R); RD3D-TERRAIN NOT FOUND #6 is
  answered there.

### EC. Corrections (contradictions kept, newer marked)

| older claim | newer claim | evidence | dates |
|---|---|---|---|
| EW: backbuffer `R8G8B8A8_UNorm` (2026-11-07 view) | EI §12.1: `B8G8R8A8_UNorm` (`Dx12Viewer.cs:818`, `:840`) | viewer source | 2026-11-07 |
| EW §5.2/§8.7: `cOceanPatchLength = WaveSize` (800) | EI §12.2: 4096.0, `0x45800000` (`d_141d157b0.c:88`) | literal | 2026-11-07; A2.2 C3 agrees |
| EI §12.3/§9 (2026-11-07): `cWaveSeed`, amplitude 0.35, wind 900, damping are code literals; preset keys "not needed" | FP §2 (2026-11-12) and A4.4/A2.1 #13: preset values arrive via `WATER_SET_DESC_FFT` → `OceanSim_SetDescFFT 0x141c65b50`; literals are defaults (wind 900 code default, 850 caribic) | captures + H0 fit | newer wins |
| EI §6.2/§11.1: small-wave payload UNKNOWN, volumes RG16F/R16F | FP §3-§4, A2.2 C2: BC6H_SF16, structural check 12,582,912 B | layout check | 2026-11-11 wins |
| EI §7/§11.2: reflection scale NOT FOUND, use 0.5 | A2.2 C9: full resolution, 3 mips; 0.5 is SSR | 15 captures | 2026-11-14 wins |
| EI §3.2: `cPerlinAmplitude`… NOT FOUND | A2.1 #14 / FP §2: captured (35,39,46) etc. | captures | newer wins |
| EI §3.7 (2026-11-07): six-stage table `cThreadCount` 0x8000/0x40, `cIStride` 512/1, 32,768 threads | FR §7.3/§8 (2026-11-12): record `{cOStride, cIStride, cPStride, cPhaseBase, cThreadCount}`, fetch strides 32768/4096/512/64/8/1, 98,304 threads | `0x141d14c1a` stores + DFT test | newer wins (A2.2 C6) |
| FP §5 (2026-11-11): `table`/`root` words are root-parameter kinds (`WATER-FFT-PORT.md:156-158`) | FR §1.1: descriptor-range types | `.fxo` + printer code | 2026-11-12 |
| FP:45, EI:132-133, CONSTANTS-TRACE:29: blocks `0x48`/`0x9c` (`WATER-FFT-PORT.md:45`, `ENGINE-WATER-IMPL.md:132-133`, `ANNO1800-WATER-CONSTANTS-TRACE.md:29`) | FR §7.4: field bytes; blocks 80 B / 160 B | RDEF | 2026-11-12 (A2.2 C5) |
| EI:100 scratch 3×512²×4 (`ENGINE-WATER-IMPL.md:100`) | FR §7.2: correct, but H(0) is 264,705 elements | index arithmetic | 2026-11-12 |
| EI:220-227 (`ENGINE-WATER-IMPL.md:220-227`) radix table | FR §7.3 | as above | 2026-11-12 |
| FP:134-136 (`WATER-FFT-PORT.md:134-136`) volumes at t42/t43 | FR §7.6: viewer slots; shipped `OceanGradients` uses t0/t1 — both true | RDEF | 2026-11-12 |
| FR §3.2 first draft: radix passes write only block 0 | FR §3.2 corrected: all three planes | thread count 98,304 | 2026-11-12 |
| EI §12.4 / EW §1: all five wave maps from compute | EI: two 3D maps shipped (`FUN_141d16800:61-80`) | load code | 2026-11-07 |
| EW §8.3: `cWaterFoamMap` = `foam_0.dds` | EI §12.5: `foam01.psd` (`foam01_0.dds` 349,700 B) | bind call | 2026-11-07 (A2.2 C14) |
| — | EI §12.6: `caustics.dds` loaded/bound (256² DXT5, 9 mips), live shader analytic | `RdaConsole list` | 2026-11-07 |
| DW §0 (2026-11-23): the band "does not belong to the sea state" | DW §29/§35/§36 (2026-11-24): it is the shipped coast-wave spawn's contour accumulated by an undamped integrator | spawn split readback + state pictures (E3.9) | 2026-11-23 → 2026-11-24 |
| DW §14.2 (2026-11-23 22:10): gradient maps have no mip chain | DW §15.1 (22:25): both games build the shipped 10-mip chain | viewer load lines `GenerateMipsTex2D`, `mips 9 x2` | 2026-11-23 |
| DW §7.4/§10 (2026-11-23): surf saturates in normal operation | DW §11.2 (21:25): scoped to frozen-clock warm-up | `Dx12Viewer.cs:192`, `Dx12Viewer.Frame.cs:1071` | 2026-11-23 |
| DW §11.2: saturation is a frozen-clock effect | DW §12 / §27.3 / §34 (2026-11-23/24): grows with the clock advancing too | 40 frames advancing -1.66..1.33 | 2026-11-23 → 2026-11-24 |
| DW §24/§26 (2026-11-24): shipped dt implies a 16 Hz record; 1/16 s throttle default | DW §27 (2026-11-24): one step per frame; reverted, `ISLAND_WATER_SURF_THROTTLE=1` diagnostic | capture row `MT_WATER (Physical Waves Simulation)` 1 dispatch/1 event | 2026-11-24 |
| DW §33 + WR (2026-11-24): 189 of 301 islands ship colourless inland water | DW §44.2 (2026-11-24, later): 4 islands; 185 of the 189 have no inland water | `water-islands-1800.csv` re-count | 2026-11-24 |
| DW §19 completion matrix | DW §30 / §43 consolidated status | later rounds | 2026-11-23 → 2026-11-24 |
| DW §19 items 10/11: window rule and cadence UNVERIFIABLE | DW §27: cadence CLOSED (one step per frame); window = measured fit | capture | 2026-11-24 |
| DW §14.1 (2026-11-23): `UNK_1451fa278` at surf-pass `+8` is the "effect-binder vtable family" | part S §S5-S6 (2026-11-24): `0x1451fa278` is the **underwater builder** vtable (slot 1 `0x141def130` resolves `cUnderwaterTexDst` `0x145202710`), embedded at owner+8 of the `0x145206678` object; slot 8 `0x141ec1e80` debug overlay. Both kept: DW's binder `FUN_141ec58c0` (surf names) and S's underwater builder are on the same 0x1e8 object (INFERRED: one water-pass object owning both) | `0x141ded6e0 LEA RAX,[0x1451fa278]`; DW decompile of `FUN_141ec58c0` | 2026-11-23 → 2026-11-24 |
| DW §6.2 (2026-11-23): `FUN_141d157b0` = "water manager" constructor (0x20220 B) | part S §S6 (2026-11-24, newer): `0x141ec2633 CALL 0x141d157b0` result stored at `[RBX+0x4680]` (`watermgr+0x4680`) = the ocean FFT simulator | `0x141ec2616` `operator new(0x20220)`, `0x141ec2639` store | 2026-11-23 → 2026-11-24 |
| DW §42.1 (2026-11-24): seams = LOD mosaic clip lines | DW §42.2 (2026-11-24): shipped page-border skirt walls | log 19,198 skirt triangles; pixel-identical revert | 2026-11-24 |
| WA 2026-11-07: splines and waterfalls "not drawn", `WaterInfos`/`WaterFlow` "not sampled" | IG 2026-11-25/26: shipped inland pass draws 530 strips, 6 lakes, 205 flow clusters on 115 islands; SSR chain on 115 | gate report.csv 301/301 exit 0 | 2026-11-07 → 2026-11-26 |
| WA 2026-11-07: 536 river paths on 114 islands | RA 2026-11-25: 521 + 15 rivers on 112 + 5 islands (113 islands with river knots); IG: 113 river islands, 530 strips drawn | different counting (paths vs islands with knots vs strips built); both kept | 2026-11-07 / 2026-11-25 |
| IG gate 1: `cInlandWaterClusterFlowTex` bound null on 2 islands (open) | IG follow-up: false report, lake-only islands; fixed | `FUN_141e41870` flow pass rivers only; re-render under debug layer | 2026-11-25 |
| IG gate 1: `moderate_s_05` lake not on screen, open | IG: lake wholly under ground (246/246), hidden in game too | `.ctt` height pages vs surface y 0.86 | 2026-11-25 |
| IG: ribbon 92.2 % above ground | IG: engine strip (knots only) 88.9 % — the ribbon overstated | `FUN_141e3fff0` knot-only strip | 2026-11-25 |
| RA reader: Lake `WaterColor` parsed big-endian (blue) | LE Int32 = -16573390 | two checks, E4.5 Bug 1 | 2026-11-25 |
| WC §2: `cUnderwaterHeightMap` "read for props" (2026-11-10) | never loaded in `src/` (DW §8, 2026-11-10) | grep: only profile + `GameEngineTextureSet` | 2026-11-10 |
| WC §2: foam = `beach_foam_0.dds` (2026-11-10) | foam = `foam01.psd`/`foam01_0.dds` (DW §8) | `0x14520d480` → `cWaterFoamMap` | 2026-11-10 |
| WC §4: caustics = `caustics.dds` (2026-11-10) | live caustics read `cSmallWaveGradientMap` (DW §8) | `functions_water.fxh:145`; `:184-185` commented | 2026-11-10 |
| WC §3/master index: "11 compute techniques" | 12 techniques, 7 compute (DW §8) | technique list `:1275-1397` | 2026-11-10 |
| DW §8: start claim "`GameEngineTextureSet` declares foam01_0/caustics/perlin/noise_3d" | declares `foam01.psd`, `noise_tex_3_16.png`, `noise01.png`, `noise_3d.dds`, underwater | `GameEngineTextureSet.cs:5-29`, `GameProfiles.cs:20-22` | 2026-11-10 |
| DW §4.1: `FoamSrvSlot = 31`, collides with bake slot 31 (2026-11-10) | XR §4.4: `FoamSrvSlot = 34` = `MaterialMapSlot`, upload commented out (2026-11-11, newer) | snapshot difference; both kept | 2026-11-10 / 11 |
| `Water.cs:83` cDayNight no source | producer `141e67b25` (XR §4.8) | instruction | 2026-11-11 |
| `Water.cs:84` gradient maps not bound | bound t44/t45 | `Dx12Viewer.ShippedOceanFft.cs:186-198` | 2026-11-11 |
| `Water.cs:98`/`:99`, `Water.cs:91` cUVScale/cUVOffset not recovered, FFT not bound | recovered (A4.3), chain runs 11 dispatches | `0x141daaf70` | 2026-11-11 |
| `Terrain.hlsl:1370-1371`, `:1376-1378`, `:1343-1344` comments | fold term unused; planarReflection ≠1 on tilt; quality=1 does not skip gamma | XR §4.8 | 2026-11-11 |
| `Dx12Viewer.Frame.cs:603` decal tests stencil | no stencil plane | `WaterPass.cs:117` | 2026-11-11 |
| `WaterPass.cs:23-27` slot 31 comment; `Dx12Viewer.Terrain.cs:708` `// (kept)` | slot 34; residue | XR §4.8 | 2026-11-11 |
| ENGINE-WATER-IMPL §3.2 five constants NOT FOUND | stored in `0x141daaf70` (`141dab2d1`/`141dab31f`/`141dab309`/`141dab315`/`141dab33a`) | instructions | 2026-11-11 |
| ENGINE-WATER-IMPL §6.2 small-wave decode UNKNOWN | BC6H_Sf16 512×512×48 (WATER-FFT-PORT §3) | header | 2026-11-11 |
| DW row 20 "no tessellation, no mesh, no pass" (2026-11-10) | rivers/lakes drawn, coastlines not (2026-11-13) | `Water/RiverMesh.cs:36-166` etc. | 2026-11-13 |
| DW: no waterfall row | `.rdp` streams drawn; still absent: soft fade, shadow, night, `ColorBoost`, scattering, `waterfall_01.rdm` mesh | E5.8 row 21, C12 | 2026-11-13 |
| `WaveSize` → `cOceanPatchLength` (ENGINE-WATER §5.2) | `WaveSize` → `cWaveWindSpeed`, patch stays 4096 (CT §4b, 2026-11-08) — INFERRED | order of manager fields vs ambient block; writer not found | 2026-11-08 |
| water manager alloc `0x4b8` / 0x188 (interim) | `0xe8` (WP §1b) | `0x141c3e233 mov ecx,0xe8`, dtor `mov edx,0xe8` | 2026-11-08 |
| three `create(0x1c)` sites are manager creators (interim) | 28-byte descriptor records, withdrawn (WP §1b.4) | 28-byte write at `+0` overwrites vtables | 2026-11-08 |
| `0x141e42270` = mesh builder | pass 46 body, consumer (WP §2) | corpus + BN HLIL | 2026-11-08 |
| name table base `0x1451f0c00` | `0x1451f0d10` (WP §2) | three opcode anchors agree | 2026-11-08 |
| `InlandWaterVertex` 48 B (`u=4`) | 46 B INFERRED (`u=2`) | `NuggetsVertex` 16-B stride | 2026-11-08 |
| vertex registry 23 entries | 25 (`cmp r9d,0x19`) | loop bound + all pairs read | 2026-11-08 |
| `+0x38` slot = `Create(type)` | `+0x38` = `CMessageQueue` append | byte-count args | 2026-11-08 |
| AM §4: four readers only LOCATED | three PROVEN in AM §2a (2026-11-24) | instruction reads | 2026-11-24 |
| WS §3.5 reference 43,696 px | 363,202 px this tree | not reproduced | 2026-11-14 |
| EC-T1. RD3D-TERRAIN §7: terrain never reads "the 64×64 × 2 × int16 water grid" | grid is world/2 per island (64×64 only on a 128 m island); GPU map is session-wide RGBA8 (A2.1 #9/#10). The "not read by terrain" half stands (E9) | A2.1 #9 captures + corpus decode | 2026-11-03 → 2026-11-13 |
| A4.3: document wave values arrive through the `WATER_SET_DESC_FFT` (0xA2) message | §E7.8: consumer decoded; the 2026-11-29 "sender" match was **withdrawn** (OpenSSL `statem` code, `0xA2` value collision) | the live wave set is copied from `manager+0x140..+0x150` into the sim by `0x141d17630` | 2026-11-28; corrected 2026-11-29 |

### EO. Open

| item | state | what was tried | source |
|---|---|---|---|
| reflection/sky face matrices `this+0x80..0xbc` values | OPEN (see A5.4) | not extracted in EI | EI §11.5 |
| T1 zero-clear by the engine | OPEN | not read | FR §6.2 |
| radix `Dispatch(...)` call site; Ht/Dxy source order | OPEN | not located | FR §6.3, §6.5 |
| `cLargeWaveDisplacementMap` / `cFFTLargeWavesStaging` aliasing | OPEN | source silent | FR §6.6 |
| foam channel semantics | OPEN | `water_ocean.fx:654` only r/g/b/a | EI §11.8 |
| engine record code resetting/damping the surf state | OPEN | `.xtext` unreadable (E3.4); RenderDoc dead (E3.9) | DW §31, §43; WR |
| surf steady-state amplitude vs engine | OPEN (needs one in-game coast screenshot or `RT_PHYSICAL_WAVES` capture) | no 1800 capture/RT dump on disk (RT 525/526/527 in `anno1800_frame100367` / `frame125265` recorded, dumps gone) | DW §19 #12, §30 |
| per-frame fill of `cbWaterPhysicalWaves` (`cSettings0/1`), window-centre function | UNVERIFIABLE (obfuscated); measured fit 128 m used | vtable slots, binder tail `FUN_141dac450`, map helper for `this+0x110` | DW §6.1, §7.1, §14.1 |
| `WATER_SET_DESC_FFT` (0xA2) sender | **NOT FOUND** — the 2026-11-29 match was withdrawn: `FUN_144778040` is OpenSSL `statem` code (`sub_14476a960` embeds `...\openssl\ssl\statem\statem.c`), and its `0xA2`/`0xA1` are OpenSSL identifiers, not render posts | begin-only scans (1,469 literal `begin` sites, `BA A2 00 00 00` census, computed-opcode posters); a value-collision match in the TLS state machine, disproved by the embedded source paths | E7.8 |
| writer of `manager+0x140..+0x150` (live wave set) | **CONCLUDED: no writer beyond the constructor** — `manager+0x140` is a descriptor built by `FUN_141c6ea30` with defaults `{0.5, 1.0, 850, 0.3, 13, …}`; the sim gets literal descriptors `{4096, 1/256, 1.4, …}` + sets A/B in `FUN_141ec2550`; the sync then makes the manager preset live. No ambient→manager copy exists in the analysed code | 34 manager-referrers decompiled, no `+0x140..+0x150` store; 102 vector-store sites at `[reg+0x140]` checked, none in those functions; shared initialiser has exactly 2 real callers (ctor, ambient apply); disp32 `0xb30` scan discarded as misaligned noise | E7.8 rounds 2-4 |
| writers of `cbHeightMapInit` / `cbOceanFFT` / `cWaterInfoCoord` | UNVERIFIABLE (obfuscated) | `0x148036020` in `.text1` not reachable as code | DW §1.1, §6.3 |
| field meaning of the `FUN_141d157b0` default profiles | INFERRED only | `stores FUN_141d157b0` not run | DW §6.2 |
| Anno 117 two-simulation blend (needs `cTerrainSDF` producer) | parked | Sim0-only `OCEAN_TILING_AND_BLENDING` variant planned | DW §17.2 (Anno 117) |
| Anno 117 SkinGuid branch | open (117 props) | `IslandAssetIndex.cs:198-208` | DW §46.3 (Anno 117) |
| coarse-clip line wall (terrain) | open if a frame ever exercises it | prototype reverted | DW §42.2 |
| Minimum/Maximum (3,123 paths), CoastLine `d` (2,968), `PathColor` (1), `TangentScale` (1,813) not read | printed every load; no consumer needs them | RA census | RA |
| `LakeType` ships on 0 lakes → Lake vs Swamp technique | NOT FOUND | data census; viewer draws `LakeDefault` | RA, IG |
| gamedata `Water`/`RiverGrid` bit grids | read, not consumed; engine consumer NOT FOUND | shader inputs checked | RA |
| 45 non-`waterfall`-named configs with waterfall streams | not drawn by the waterfall pass | `--waterfalls` | RA |
| loader does not reach the ambient document | **RESOLVED 2026-11-29** (`GameLoader.NamedReference`: `GlobalAmbientName` → local, `<GlobalName>` → global; `IslandSceneLoader` parses the block into `IslandAmbient.Water`) | 301/301 `AmbientName`, 301/301 `AmbientGlobal`, 0 document errors (all-island `--load`, `%TEMP%\water-load-all`); E4.6 | RA |
| Lake `WaterColor` schema entry | open (Formats scope) | - | RA |
| `cInlandWaterHeightOffset` runtime writer (river-level animation) | NOT FOUND | captures all 0 | IG |
| `cScreenReflectResFactor` settings source | NOT FOUND | - | IG |
| `FUN_141fb5480`, `FUN_141fb5d50`, `FUN_141fb5e80` (trunk lead tangent/bounds rule) | not re-checked in the exe | data cross-check only | RA |
| `cWaterQuality` producer | NOT FOUND | string 0 hits; `AMBIENT_SET_WATER_QUALITY` `0x1451e7c78` no xref via `string_xrefs` (API unusable in project); bit field of `constants.fxh:205` not isolated | XR §7.1, DW §9.3 |
| writer of manager `+0x164..+0x178` and `+0x24..0x30` (`manager+0x164..0x178`) | INFERRED = ambient `<Water>` | live read of `*(0x1462bc748)+0x24..0x30` proposed, not done | XR §7.2 |
| `cWaterInfoCoord` unit | OPEN | world units vs cells (B5) | XR §7.3 |
| `settings+0xf0` reflection scale writer | NOT FOUND | live 1.0 (`ReflectionPass.cs:21-25`) | XR §7.4 |
| cascade list `FUN_141ec76d0` | OPEN | only consumer read | XR §7.5 |
| per-patch `k` `[RDX+0xc]`, `[RDX+0x10]` | OPEN | RDX object unidentified | XR §7.6 |
| wave-height blur consumer | OPEN | surface does not read it | XR §7.7 |
| `waves_small_xz_%02u.dds` writer vs runtime | OPEN | `0x1451f65e0` | XR §7.8 |
| physical-wave producer (`cPhysWavesRT0/1`, manager `+0x14`) | OPEN | not traced | XR §7.9 |
| perlin slot→bind edge | OPEN | path/load/bind each confirmed, link not traced | DW §9.1 |
| Anno 117 `cTerrainSDF` producer | OPEN (Anno 117) | not traced | DW §9.2 |
| spline→ribbon builder address | OPEN | flags proven only | DW §9.4 |
| `settings+0xfc` / LOD clamp | OPEN | CONSTANTS-TRACE §5 item 3 | DW §9.5 |
| writer of water manager `+0x13c..+0x178` | OPEN | encoding scan `0x141000000..0x142100000` | CT §5 |
| `cWaterQuality`; `FUN_141ec76d0`, `settings + 0xfc`; variant per tier (192 variants); `cWaterFoamMap`/`cNoiseTex3D`/`cNoiseTex2`/`cWaterRippleBumpMap` files | OPEN | — | CT §5 |
| two unnamed `.fxo` shaders (2,940 B, 2,116 B) = `csOceanGradients`/`csOceanFFTWrapUp` | INFERRED by bindings | — | CT §5 |
| who fills the three page lists | UNKNOWN | refs, vtables, ctor/dtor, resize callers | WP §1b.4 |
| poster of `0xa4`; `0x141e96c20` read | OPEN | 115-hit scan, post helper callers | WP §2 |
| 28/36-B blob stride vs 46-B declaration | OPEN | — | WP §2 |
| weather ambient selector | NOT FOUND | four local files only | WP §1 |
| effect factory `0x14160a920`; `.rdp` exe field order; `water_ocean.fx` name source | OPEN | — | AM §4 |
| water decal pixel case (0 `prop_decal.fx` decals; 355 / 67 terrain decals); crest rejects sea-level decal (`cAlignOnWater`); omission baseline rebuild; `d3d12:538`/646 fix | OPEN | needs `Type=Decal` prop on sea | WS §4 |

### EN. Not carried

| token(s) | reason |
|---|---|
| `<water><absorption>`, `<water><viewdepth>`, `<water><watercolorshallow>`, `+0x7c`, `0x141d15d..`, `[+0xd4]` | carried in E1.4/E2.10 under the same text |
| `--find`, `dump:nnnn`, `renderer.c:nnnnn`, `t43`, `x,z`, `float4(dx,dy,dz,1)`, `dispatch(...)`, `p0..p2`, `p0..p3`, `waterfft_*`, `c3b02b48…`, `directx12=`, `result.txt` | label/placeholder text, carried verbatim in E1/E2 |
| `0x14550d79c` | carried in E1.7 |
| `%TEMP%\opencode\annore\logs\import-{1800,117}.log`, `tools/ghidra_12.2_PUBLIC`, `ghidra_cli.py` env names, `MAXMEM=12G` | tooling paths of 2026-11-23; 12.2 install retired (kept in E3.3 for provenance only) |
| DW §6.4 / §7.3 / §8.5 / §11.3 / §13.3 "Next" query lists | superseded by later rounds (each item closed or listed in EO) |
| per-round gate progress counts (4/301, 6/301, 12/301, 13/301, 36/301, 41/301, 47/301, 76/301, 79/301, 81/301, 98/301, 117/301, 122/301, 184 islands ~77 min, ~39 min, 18 s/island, ~85 minutes, 5.6 GB JVM / 5.4 GB viewer) | intermediate progress of gates whose final results are in E3.10 |
| `%TEMP%\opencode\annore\ghproj_anim`, `%TEMP%\opencode\water-fix-2026-11-16\gate1800\reader-audit-all.csv`, `gate1800\reader-audit-all.csv`, `gate1800\finish-gates.ps1`, `docs/audit/water-2026-11-23/1800-wave-artifact-surf-{on,off}.png`, `docs/anno1800/water/ANNO1800-WATER.md` | tool/report paths (temp folders, scripts) and a self-reference; the results they hold are in E3.10 / E3.9 |
| per-island rows of WA §2-§4 | carried compacted in E4.9-E4.11 (generated from the CSV `%TEMP%\opencode\water-audit-all-c.csv`) |
| `0xaddress`, `viewer-const`, `shader-lit`, `log.notfound`, `log.check` | legend/placeholder words of the XR header, not facts |
| `anno1800-cbperframe-fill.md`, `docs/audit/runtime-delivery.md`, `shaders/terrain.hlsl`, `environment/water.cs`, `reference/shaders/117/`, `data/graphics/effects/...`, `data/base/graphics/engine/...` | doc/tool paths cited in E5 headers; kept as references only |
| `n:1202` … `n:1423`, `n:1093`, `n:1130`, `n:1178`, `n:1219`, `n:1229`, `n:1256`, `n:1269`, `n:1302`, `n:1307`, `n:1351`, `n:1366`, `n:1380`, `n:1397`, `n:966971`, `n:469478485`, `n:96128160192384`, `n:16384` | line numbers / list digits already carried as `file:line` cites in E5 |
| `n:103269454`, `n:157606680`, `n:177318`, `n:23281`, `n:249298`, `n:586654`, `n:62191`, `n:728783`, `n:74870` | digit runs of comma-separated line lists (`:103,269,454` etc.), carried as cites |
| `190263` (n-token from `:190,263`) | line list, carried as `ENGINE-PASS-INVENTORY.md:190,263` |
| `n:256256` | digits of `Dispatch(256,256,1)`, carried |
| CUTOUT|WATER (ref 5, markdown-escaped pipe in the source) | carried in E8.2 |
| `docs/anno1800/water/ANNO1800-WATER.md` | self-reference to this document |

### EZ. Proposed ledger rows

| item | state | evidence | owner DS/VW |
|---|---|---|---|
| `cWindDirection` producer (weather state) for `InitWaveHeightMap` | missing (omission printed) | FP §5, FR §6.9; weather object A16 | VW |
| engine H(0) clear before first dispatch | **HAVE** (2026-11-29) — `ShippedOceanFftChain.Record` transitions H(0) to `CopyDest`, copies `_zeroFill`, then dispatches `InitWaveHeightMap` (`ShippedOceanFftChain.cs:945-953`); the 117 arm uploads H(0)/Omega instead | FR §6.2 | VW |
| surf state reset/damp in engine record code | missing (needs one in-game coast frame) | DW §31, WR | VW |
| Anno 1800 water/ocean wave chain all-island gates 2026-11-24 | have (301/301, 7/7, baseline 302/61) | E3.10 | VW |
| inland colourless-water default `0xFF0A5596` (`DEF-WATER-COLOUR`, 4 islands) | have | DW §44.2 | DS |
| Anno 117 4-band ocean (`OceanBlend117` wired into render) | missing (parked) | DW §18.2 | VW |
| Lake `LakeType` → technique mapping | NOT FOUND | 0 lakes store it; IG 6 NOT FOUND lines | VW |
| loader graph reaches ambient document | have (2026-11-29): 301/301 local + global ambient, `<Water>` parsed into the scene | all-island `--load` `AmbientName 301` / `AmbientGlobal 301`; `IslandAmbient.Water` | DS |
| non-`waterfall` configs with waterfall `.rdp` (45) | missing | RA §3 | VW |
| `cWaterQuality` producer | NOT FOUND | XR §7.1 | VW |
| `cWaterInfoCoord` unit (grid dim vs world extent) | OPEN | `141dab142` | VW |
| perlin manager slot `+0x98` → bind `0x141d1bfbe` link | OPEN | DW §9.1 | DS |
| writer of ambient → water manager `+0x13c` block | missing | CT §4b live check | VW |
| weather ambient selection | missing | WP §1 NOT FOUND | DS |
| inland water page-list filler | missing | WP §1b.4 | VW |


