# Planar reflection: current state, gap list, cost, and the quality gate

Game: **Anno 1800** (`Anno1800.exe`, base `0x140000000`). Date: 2026-11-14.
Scope: the water surface's planar reflection (`RT_REFLECTION_MAP_COLOR` / `_DEPTH` / `_TEMP`,
`psWaterReflection`, `cReflectionColorMap` / `cReflectionDepthMap`) and the viewer's
`src/IslandEditor.Viewer/Rendering/Dx12Viewer.Water.cs` + `Shaders/Water.hlsl`.

Authoritative for the engine behaviour: `docs/anno1800/engine/ENGINE-WATER.md` **§0.0** #6/#7/#8
(2026-11-14). Where a detail is not in §0.0 it is taken from `docs/anno1800/water/OCEAN.md` §4.3 and
§5.6, which §0.0 does not contradict, and `docs/anno1800/water/WATER-REFLECTION-MATH.md` §5 — and is
labelled with `docs/RULES.md`'s three classes.

**Nothing in `src/` was changed. No build, no frame, no Ghidra run was made for this note.** Every
cost below is arithmetic over measured sizes plus the viewer's own measured GPU spans; §6 is the
recipe that turns the estimate into a measurement.

> **Port landed 2026-11-14 — see §10.** The feature is implemented (targets, mirrored terrain pass,
> the two blur draws and mip copies, the water-side lookup) and measured; §10 records what the port
> had to get right that this note did not anticipate, the A/B frame hashes, the GPU spans and what is
> still missing. §2 and §3 describe the state *before* the port.


---

## 0. Verdict in one paragraph

The viewer has **no planar reflection at all** — not a reduced one. There is no target, no second
render, no blur, and the water shader declares no reflection texture: its reflection term is the sky
scattering function evaluated along a flat-normal reflected direction plus the fake cloud noise, and
the pass tells the shader so with `target[33] = 0` (`WaterPass.cs:331`). Against the engine
(corrected 2026-11-14) the gap is: **terrain-only mirrored-camera render at full back-buffer size
(RGBA16F, 3 mips) + a separate D32S8 depth**, **two `psWaterReflection` draws whose results are
copied into mips 1 and 2 of that colour map**, and **a five-term water-side lookup** (offset, depth
slide, LOD = roughness, alpha = `min(0.9, a·|n.y|^(1+32r))·(h·0.4+0.6)`). The cost is dominated by
**one extra full-resolution terrain pass**; the blur and the copies are small *if* the blur writes a
mip-sized result (INFERRED, §1.3). VRAM is the second cost: **≈202 MiB at 3840×2160**, which is the
viewer's default `--size` (`Options.cs:19-20`).

---

## 1. What the engine does (corrected facts, with their evidence)

### 1.1 The corrections that matter

| # | fact | evidence | class |
|---|---|---|---|
| 1 | **Only terrain is drawn into the reflection** in every capture — 109 `vsTerrain`/`psTerrain#3` draws (events 16102-16656 in 100367); no model, prop or particle draw targets 774. The pass *registers* five stages (model 0 / terrain 1 / prop 2 / cloth 5 / particle 10), but the content is terrain | `ENGINE-WATER.md:30` (#6); `OCEAN.md` §5.6.1 (registration addresses `0x141c38cc9…0x141c38d69`) | CONFIRMED (15 captures) |
| 2 | **The colour map is full resolution** (3840×2160 = the main target, scale 1.0 in that capture) with **3 mips**; `cScreenReflectResFactor` 0.5 belongs to the **SSR** chain (1920×1080), not to this map | `ENGINE-WATER.md:31` (#7); `OCEAN.md` §5.6.5 table; creation `0x141ec3d44` / `0x141ec3d73` (`mip count = 3`) | CONFIRMED |
| 3 | **`psWaterReflection` runs twice** into the temp target (no depth), `cMipMapLevel` **0.0 then 1.0**; **each result is `CopyTextureRegion`'d back into mips 1 and 2 of the colour map** | `ENGINE-WATER.md:31` (#7) and `:32` (#8); events 16669/16673/16681/16685 | CONFIRMED (8 frames for the two draws) |
| 4 | **The ocean samples the colour map (774), not the temp**; `cReflectionColorMap` = 774, `cReflectionDepthMap` = 775 (a separate `D32S8` target); the temp is scratch for building the mips | `ENGINE-WATER.md:32` (#8); ocean ps t9 = 774; `FUN_141c3b70` at `0x141ec3d33`/`0x141ec3d95` | CONFIRMED |
| 5 | `cMipMapLevel` is **root constant slot 12**, not a descriptor (`root_constant12 cbuffer cbWaterReflection`) | shipped `water_reflection.fx:9-12`; `OCEAN.md` §5.6.6 | CONFIRMED |
| 6 | The mirror is a **camera** mirror about **`y = 0.02`** (`V_mirror = R(0.02)·V_main`, `det = -1`), not mirrored geometry; the projection is **oblique-clipped** by replacing `P{2,6,10,14}` | `OCEAN.md` §5.6.2-§5.6.3, fitted `h = 0.02000119 / 0.01999980 / 0.01999471` on 3 frames, `max|P_oblique − captured| < 1e-3` | CONFIRMED (capture + shipped `constants.fxh:235`) |
| 7 | The reflection techniques **swap the cull side** (slot 0 `CW`, slot 1 `CCW`) — the only terrain techniques that do | shipped `terrain.fxh:2026`, `:2034`, `:2296-2297`, `:2321-2322` | CONFIRMED (shipped file) |
| 8 | The blur is 10 **point** taps with a global **+2 texel upward shift**, RGB = mean of taps with `alpha ≥ 0.001`, A = mean over all 10, `+0.0001` epsilon on the divisor | shipped `water_reflection.fx:50-92` | CONFIRMED (shipped file) |

### 1.2 The water-side lookup (the port target)

Shipped `water_ocean.fx`, reproduced in `WATER-REFLECTION-MATH.md` §5.2:

```
PositionReflectTS = MUL(float4(PosWS.x, -max(0,PosWS.y), PosWS.z, 1), cMtxViewProjTex).xyw   :202
reflectionCoord  = PositionReflectTS.xy / PositionReflectTS.z + normal.xz * reflectionOffsetFactor
                                                                                            :404-406
reflectionDepth  = cReflectionDepthMap.SampleLevel(cPointClamp, CROP(reflectionCoord), 0)    :407
reflectionCoord -= float2(0, saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth)
                                                                                            :408-409
reflectionMap    = DecompressLDR(cReflectionColorMap.SampleLevel(cLinearClamp, reflectionCoord, roughness))
                                                                                            :411
planarReflection = pow(abs(normal.y), 1.0 + roughness * 32.0)                               :414
reflectionMapAlpha = min(0.9, reflectionMap.a * planarReflection)                           :415
reflectionMapAlpha *= (1 - pow(1 - abs(pixelToCamWS.y), 4)) * 0.4 + 0.6                     :423-425
reflectionColor  = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)                   :427
reflectionOffsetFactor = (1 - saturate(distToPixelWS / 256.0)) * 0.2
                       + pow(saturate(-dot(reflectedViewWS, pixelToCamWS)), 8) * 0.5        :355-360
roughness = 1.0 + roughnessNoise * 1.25                                                     :352
```

Two engine bugs to **reproduce, not fix** (`OCEAN.md` §5.6.2): `cCamDirection.y` is garbage inside
the reflection pass (`(0.095324, 42.6019974, 0.9733729)` vs the main pass's `(0.095324,
-0.2084669, 0.9733729)`), and `cMtxViewInv`'s translation is `2h` off `cCamPosition`. Neither is used
by the reflection *render*, and the water-side `cCamDirection` is the **main** pass's block — so the
port must not feed the reflection pass's camera block to the water. `CROP(x) = x · cViewportCropFactor`
is a no-op in the viewer — print it as a skipped engine step (`WATER-REFLECTION-MATH.md` §5.2).

### 1.3 The one inference the cost depends on

The blur pass **cannot** write a full-resolution result that is then `CopyTextureRegion`'d into a
half-resolution mip: `CopyTextureRegion` does not resample. So each of the two draws must render into
a **mip-sized** viewport (mip 1 = 1920×1080, mip 2 = 960×540 at 4K), with `cMipMapLevel` selecting
the *input* LOD from 774. **INFERRED** — the arithmetic is certain, the viewport is not in the
recorded blocks. If instead both draws cover the full 3840×2160, the blur cost is 4× the figure in
§5. The check is one RenderDoc replay: the viewport of events 16669/16681
(`tools\rdc\rd_dump_draw.py`, not run).

---

## 2. Current viewer state (read, not assumed)

**There is no planar reflection: zero targets, zero passes, zero bindings.**

| site | current content | proves |
|---|---|---|
| `src/IslandEditor.Viewer/Passes/WaterPass.cs:331` | `target[33] = 0f; // no planar reflection target is bound` | `waterEdge.y` — the shader's "reflection target bound" flag (`Water.hlsl:44`) is **hard-coded 0** |
| `src/IslandEditor.Viewer/Shaders/Water.hlsl:138-140` | comment: "The planar reflection target (RT_REFLECTION_MAP_COLOR) is terrain-only and **not bound by this build, so no reflection texture is declared**" | no `Texture2D` for the colour or depth map exists in the shader |
| `Shaders/Water.hlsl:568-613` | `float3 reflectionColour = colour;` … `reflectionSky = ComputeSkyColorHelper(...)`; `reflectionColour = reflectionSky;` | the term is **the scattering function along `reflect(-pixelToCam, float3(0,1,0))`** plus the fake cloud noise — the reflected direction uses the **flat** normal, not the wave normal (`:581`) |
| `Shaders/Water.hlsl:583-584` | `reflectAmount = fresnel * (0.6 + shadowFinal * 0.4)` | this one term already matches `water_ocean.fx:528` |
| `Environment/WaterSettings.cs:100-101` | `Log.Omission("RO-WATER", "water.reflection.sky", "… the engine's cSkyRenderTarget cube … and the planar reflection map are not bound, so the surface reflects the scattering function alone")` | the omission is declared, with the same two gaps |
| `Rendering/Dx12Viewer.Frame.cs:564-635` | the water block: `CopySceneColourForWater`, depth to SRV, the FFT chain, the surf step, `_water.Draw(...)` | the slot where the reflection must already have been produced |
| `Rendering/Dx12Viewer.Frame.cs:26-50` | `DrawTerrainGeometry(frustum)` — *"Shared by the opaque terrain pass and the reflection pass."* | the draw loop was written for this pass; only the pass is missing |
| `Rendering/Dx12Viewer.Frame.cs:134-136` | `BuildConstants(aspect, lightOrColor, Matrix4x4? viewProjectionOverride = null)` | the mirrored camera can already be uploaded |
| `Rendering/Dx12Viewer.Pipelines.cs:275-290` | terrain PSO: `RasterizerState = CullNone`, `RenderTargetFormats = R16G16B16A16_Float`, `DepthStencilFormat = D32_Float`, `SampleDescription = (max(1,_msaaSamples), 0)` | the colour format already matches the engine's; the terrain is **not culled**, which satisfies the engine's swapped cull pair trivially; MSAA is a PSO blocker (§4 step 2) |

So: **size = none (no resource exists)**, **sampled resource = none** (the reflection is procedural:
`ComputeSkyColorHelper` + `noise01_0.dds` clouds). There is nothing to "reduce" — the gap is the whole
feature.

---

## 3. Gap list against the engine

| # | engine behaviour | viewer today | severity |
|---|---|---|---|
| G1 | the reflection run: terrain geometry, **mirrored camera** about `y = 0.02`, **oblique near plane** at that plane, into `774`/`775` | no second render at all | **blocking** — everything else consumes its output |
| G2 | colour target `R16G16B16A16_FLOAT` at **back-buffer size**, **3 mips**; depth `D32S8` at the same size | no target | blocking |
| G3 | two `psWaterReflection` draws (`cMipMapLevel` 0/1) writing mip-sized results, copied into **mips 1 and 2** of 774 | no blur, no mips | high — without valid mips the water's LOD 1.0-2.25 reads garbage |
| G4 | water lookup: `PositionReflectTS` from `-max(0,y)`, `+normal.xz·offsetFactor`, depth-driven vertical slide, LOD = roughness, alpha `min(0.9, a·|n.y|^(1+32r))·(0.6+0.4h)`, `lerp` over `reflectionSky` | `reflectionColour = reflectionSky`; flat-normal reflect; no depth slide, no LOD, no alpha | high — this is the visible result |
| G5 | `reflectionCoordOffset` needs `cReflectionDepthMap` | no depth map, so the slide cannot exist | high (same resource as G2) |
| G6 | `CROP()` = `coords · cViewportCropFactor` (active in the engine) | no crop | low — print it as a skipped engine step, do not silently drop |
| G7 | `DecompressLDR` matched to the terrain PS's compress flag | the viewer keeps the scene linear and compresses once at the end (`Water.hlsl:185-190`, `LDR_COMPRESS_FACTOR`) | low — but the pair must be chosen **together** and printed |
| G8 | mirror plane `y = 0.02` | viewer's sea quad is at `y = 0` (viewer rule) | low — 2 cm; but it must be printed, not silently replaced by 0 |
| G9 | cull side swapped for the reflection run | `CullNone` on the terrain PSO (`Pipelines.cs:281`) covers both windings | **none** — but say so, because a future `CullBack` would break it |
| G10 | the pass draws model/prop/terrain/cloth/particle; every capture shows **terrain only** | — | scope decision: port terrain only, print that the other four stages drew nothing in 15 captures |

---

## 4. Implementation plan, step by step, with cost

Each step is separately verifiable, in the order that keeps the frame valid at every commit.

### Step 1 — the reflection targets (G2)

`Rendering/Dx12Viewer.Water.cs` (or a new `Passes/ReflectionTargets.cs`): create, at `_width × _height`,

* colour: `R16G16B16A16_FLOAT`, `MipLevels = 3`, flags `AllowRenderTarget | AllowSimultaneousAccess`, default heap;
* depth: `D32_FLOAT` (1 mip) — the engine's is `D32S8_TYPELESS` read as float; the viewer's terrain PSO
  already declares `D32_Float` (`Pipelines.cs:286`) and the reflection techniques test no stencil
  (`terrain.fxh:2026/2034`: `ZEnable/ZFunc/ZWriteEnable` only), so `D32_Float` is behaviourally
  identical. **Print the deviation**;
* temp: same description as the colour, 3 mips (engine: same create descriptor as the colour slice).

Recreate on resize, with the same lifetime discipline as `_sceneColor`.

**Cost:** 0 ms/frame; **VRAM 202 MiB at 3840×2160** (see §5), 50 MiB at 1920×1080. One allocation and
one clear per frame (the clear is inside the pass' measured span).

### Step 2 — the mirrored-camera terrain render (G1)

* Camera math (`Rendering/Dx12Viewer.Frame.cs`, next to `BuildConstants`): `V_mirror = R(0.02) · V_main`
  with `R(h) = {1,0,0,0, 0,-1,0,0, 0,0,1,0, 0,2h,0,1}`; `P_oblique` = the camera's infinite-far
  projection with `P{2,6,10,14}` replaced by the plane in mirrored camera space
  (`OCEAN.md` §5.6.3 recipe). Assert `ndc.z(y=0.02) ≈ 0`, `ndc.z(∞) ≈ P[2][2]`.
* A second PSO **only when `_msaaSamples > 1`**: `SampleDescription(1,0)` with the same shaders,
  formats and `CullNone`. At `_msaaSamples == 1` reuse `_terrainPipeline`.
* A `DelegatePass("reflection")` in the `frame.setup` set, right after `shadow` (`Frame.cs:434-438`):
  set root signature + heap itself (the frame-level binds happen later), upload
  `BuildConstants(aspect, _lightDirection, mirrorViewProjection)`, bind the reflection RTV/DSV,
  clear both, `RSSetViewport(0,0,_width,_height)`, `ExtractFrustum(mirrorVP)`, `DrawTerrainGeometry`
  — then transition the colour map to `PixelShaderResource`.
* Content: **terrain only**. Print that model/prop/cloth/particle are not drawn and why (15 captures).

**Cost:** ≈ **one extra terrain pass**. The viewer's own measured span for that pass is **66–69 ms**
on `benchmark_island` with the per-pixel material path (`TERRAIN-BAKE-PORT.md:9-17`, RTX 4090); with
the shipped baked path the same span is far below 1 ms. The reflection runs the *Simple* technique
(no tessellation — no hull/domain stage in any capture), so it is ≤ the main terrain span. **This is
the whole cost of the feature**; everything below is noise by comparison.

### Step 3 — the two blur draws + the two region copies (G3)

* New shader `Shaders/WaterReflection.hlsl`: `vsWaterReflection` (`output.Position = float4(input.Position,1)`)
  and `psWaterReflection` ported verbatim from shipped `water_reflection.fx:50-92` (10 point taps,
  +2-texel shift, `alpha ≥ 0.001` mean for RGB, `/10` for A, `+0.0001` divisor).
* Two draws into the temp, viewport = mip 1 size and mip 2 size, `cMipMapLevel` 0.0 then 1.0 as a
  root 32-bit constant (slot 12 in the engine's root signature → a root constant of its own here).
* Two `CopyTextureRegion(temp, mipN → colour, mipN+1)`, then one barrier.
* The water samples the **colour map** (774), never the temp.

**Cost:** the blur is 10 point fetches over `2.07M + 0.52M` pixels at 4K = **25.9 M fetches, ~207 MB
read** — a fill-rate-bound pair, **expected ≲0.4 ms**; the two copies move **20.8 MB**, **expected
≲0.05 ms**. Both numbers are predicted, not measured (§6 measures them). If §1.3 is wrong and both
draws are full-res, ×4 the blur.

### Step 4 — the water side (G4, G5, G6, G7)

`Shaders/Water.hlsl`:

* declare `Texture2D<float4> reflectionColorMap : register(t9)` and
  `Texture2D<float> reflectionDepthMap : register(t10)`, sampled with `waterClamp` (linear+clamp,
  `constants.fxh:353`) and a point+clamp sampler respectively. **t9 is the engine's measured register
  for the colour map** (ocean ps t9 = 774); the depth map's register was not measured, so t10 is the
  viewer's choice and the run must print it as such.
* `waterEdge.y` becomes 1 when both are bound (`WaterPass.cs:331`).
* port the §1.2 block verbatim, replacing `reflectionColour = reflectionSky;` with the final `lerp`.
  `PositionReflectTS = mul(float4(PosWS.x, -max(0,PosWS.y), PosWS.z, 1), viewProjection).xyw` — the
  same row-vector convention the vertex shader already uses (`Water.hlsl:196`), and the **main**
  camera's matrix (the water pass uploads it).
* `reflect(-pixelToCam, normal)` for `reflectedViewWS` (fix the flat-normal substitute at `:581`).
* `CROP` = identity but printed as a skipped step; `DecompressLDR` = identity for a float target —
  pair it with the terrain PS's compress flag and print the choice.

`Passes/WaterPass.cs`:

* the descriptor table is a single range `t40..t58` at base register 40 (`:545`, `TableDescriptors = 19`,
  heap 162..180). Add a **second range at base register 9, count 2** to the same root parameter and
  feed it two new heap slots — **184/185**, because 181 and 183 are the surf UAVs (`:89-92`);
* `WriteReflectionSrvs(srvHeap, colour, depth)`; `SetReflectionBound(bool)`; `target[33]`.

`Environment/WaterSettings.cs:100-101`: replace the `water.reflection.sky` omission when the map is
bound; keep a narrower one for the sky cubemap (still not bound) and for the crop skip.

**Cost:** one extra `SampleLevel` on the colour map (LOD = roughness) plus one point depth fetch per
**water pixel**; the arithmetic is the same amount the engine does. It lands inside the existing
`sky+water` span; measure the delta.

### Step 5 — the frame marks and the report

`Rendering/Dx12Viewer.Diagnostics.cs:92-94`: `GpuMarks` 9 → 11 and `GpuSpans` gains
`"reflection"` and `"blur+copy"` (the array is index-parallel with the marks, so the names must be
inserted in execution order). `Frame.cs` gains `GpuMark` calls around steps 2 and 3.

**Cost:** 0; it is what makes step 6 possible.

---

## 5. Cost estimate (arithmetic, not a vibe)

### 5.1 Memory at 3840×2160 (the viewer's default size, `Options.cs:19-20`)

| resource | bytes | MiB |
|---|---|---|
| colour, mip 0 | 3840·2160·8 = 66,355,200 (63.3 MiB) | |
| colour, 3 mips (×4/3) | 88,473,600 | **84.4** |
| temp, same description | 88,473,600 | **84.4** |
| depth `D32_FLOAT` | 3840·2160·4 = 33,177,600 | **31.6** |
| **total** | | **≈200.4** |

At 1920×1080 the same set is **≈50 MiB** (21.1 + 21.1 + 7.9). Formatting note: 1184²×4 for the
water-info map is 5.6 MB — a session-sized water map is *not* a memory concern; the reflection is.

### 5.2 Per-frame

| stage | estimate | basis |
|---|---|---|
| second terrain render, full res | **≤ 1 × the "terrain draws" span**: 66–69 ms worst case (per-pixel material path, `benchmark_island`, RTX 4090), < 1 ms on the baked path | `TERRAIN-BAKE-PORT.md:9-17` — the viewer's own `gputime` measurement |
| 2 blur draws (mip-sized, INFERRED) | **≲0.4 ms** at 4K: 2.59 M px × 10 point taps = 25.9 M fetches × 8 B ≈ 207 MB of reads | arithmetic; fill-rate bound |
| 2 `CopyTextureRegion` | **≲0.05 ms**: 16.6 MB + 4.15 MB = 20.8 MB moved | arithmetic |
| water shader | +1 linear sample + 1 point sample per water pixel; expect **< 0.2 ms** at 4K | arithmetic over water pixels |
| **total added** | **dominated by the extra terrain pass**; +0.5 ms of passes + 200 MiB at 4K | — |

The honest summary: **the feature costs one more terrain pass per frame.** If the terrain pass is the
bottleneck (66–69 ms in the measurement above), the reflection roughly doubles frame time at that
build; if the shipped baked path is active, the reflection is a sub-millisecond addition plus memory.
Both statements are conditional on a measurement this note did not take — §6 is how.

---

## 6. Measurement recipe (headless, fixed scene time, N frames, ms per stage)

The viewer already records GPU timestamps between the passes of `RecordFrame` and prints them as
`gputime  <span> <ms>  …  = <total> ms/frame over N frame(s)` (`Diagnostics.cs:90-158`). That line is
the measurement; nothing new is needed except the two marks from step 5.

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

* **Frames:** `--warmup 120` renders 120 discarded frames plus the captured one. At ~50 ms/frame that
  is ~6 s of GPU work, so the 2-second `gputime` print fires 3-4 times; take the **last three prints**
  per arm and report their **median**, discarding the first (it includes first-frame uploads). Five
  repetitions per arm.
* **`--scene-time` is fixed** for both arms (`RenderScreenshot` freezes it: `Frame.cs:769-771`), so the
  wave phase, the FFT clock and eye adaptation are identical. Without it the two runs are different
  instants and no ms or pixel comparison is meaningful.
* **Per-stage:** the `gputime` line's spans are `shadow`, `setup+clear`, `terrain draws`, `props`,
  `sky+water`, `scene resolve`, `eye`, `post`; after step 5 it also has `reflection` and
  `blur+copy`. Report **each span's delta between arms**, plus the total.
* **Cross-check:** the `DX12  WxH  non-clear …  N ms` line (`Frame.cs:819`) is wall clock including
  the PNG encode and the readback — an **upper bound only**, never the number to quote.
* **Resolution sweep (one number that matters):** repeat at `--size 1920x1080`. If the added span
  scales with pixels, the pass is fill-bound (likely, and it then scales with the back buffer exactly
  as the target does); if it does not, the cost is vertex/ALU-bound and the low-resolution gate is a
  sound proxy for the full-size one.

---

## 7. Quality gate proposal

A port that reproduces the mesh but not these assertions is not the feature (`OCEAN.md` §5.6.7).

**Q1 — math identities (printed once, fatal if violated):**
`V_mirror = R(0.02)·V_main`; `V_mirror.row1 == −V_main.row1`; `det = −1`;
`V_mirror.row3 == V_main.row3 + 0.04·V_main.row1`; `ndc.z(y = 0.02) ≈ 0` (|·| < 1e-3);
`P_oblique` vs the captured 100367 column `{0, −0.9783581, 0.2084579, −42.5861282}` within 1e-3.

**Q2 — resources:** colour = back buffer, `R16G16B16A16_FLOAT`, 3 mips; depth = same size, 32-bit
float; temp = same as colour. Printed at creation and asserted against `_width/_height` after a resize.

**Q3 — the mip chain is real:** a readback of colour mips 0/1/2 (the pass already has readback
plumbing in `OceanFft`/`PhysicalWaves`; copy 774 to a readback buffer after the fence):
mip 1 and mip 2 must **not** equal mip 0; a uniform-colour region must be preserved by the blur (the
10-tap mean of a constant is the constant) — that is the check that distinguishes "the pass ran" from
"the pass read the right mip".

**Q4 — the frame:** A/B against `ISLAND_NO_WATER_REFLECTION=1` at the same camera and `--scene-time`,
diffed with `tools\rdc\png_diff.py`. Criteria: changed pixels **⊂ water pixels**; the island silhouette
visible in the sea at `--pitch 0.10`; the reflection shrinking with distance and breaking up on wave
slopes. Report `% changed` and max channel delta, not "looks right".

**Q5 — whole population:** 301 islands, one headless frame each + one render per world size class
(`AGENTS.md`); no new omission code (`python -I tools/omission_baseline.py compare --since <run start>
--baseline <file>`); `--debug-device` clean (a new target, a new PSO and a new descriptor range are
exactly what the validation layer catches) — and if the layer cannot start, **do not** report the
gate as passed.

**Q6 — cost:** the `reflection` and `blur+copy` spans printed; the A/B delta reported per span. No
invented threshold: the gate is "the number is printed beside the estimate in §5, and a regression
against a stored baseline run is a `FAIL`".

---

## 8. NOT FOUND / not proven

1. **The blur's viewport** (mip-sized vs full-res). §1.3 is INFERRED from "`CopyTextureRegion` cannot
   resample"; the recorded blocks carry `cMipMapLevel`, not the viewport. Scan: `draws.jsonl` for
   events 16669/16681 has no viewport column; `rd_dump_draw.py` with `RD_EVENT=16669` would.
2. **The SRV *view* formats/mip counts** of 774/775 (the extractor records the resource, not the
   descriptor view). `rd_dump_draw.py` with `RD_EVENT=18847`.
3. **Which pass issues the two copies** — the 2026-11-14 re-measurement saw them; the issuing pass is
   not named (`OCEAN.md` §12 #13).
4. **The instruction that sets the mirror plane to `(0,1,0,0.02)`** and `+0x6d8 |= 1` — the plane is
   measured on three frames; `0.02f` is not a readable constant in the image (`OCEAN.md` §12 #10).
5. **The instruction that writes the oblique projection's `{2,6,10,14}`** — the values and form are
   reproduced from the plane to 3e-4; the code is not located (`OCEAN.md` §12 #9). The port does not
   need it.
6. **`cViewportCropFactor`'s writer** — the viewer uses (1,1) and will print that it skips the crop.
7. **No frame was rendered for this note**, so every ms in §5 is arithmetic + a cited measurement of a
   *different* pass, and every pixel claim in §7 is a proposed assertion, not a result.

---

## 9. Evidence ledger

Shipped / captured (`ENGINE-WATER.md` §0.0 supersedes the older prose):

| claim | source |
|---|---|
| reflection is terrain only in every capture | `docs/anno1800/engine/ENGINE-WATER.md:30` (#6); events 16102-16656 |
| full-res colour map, 3 mips, temp is scratch, ocean samples 774, separate D32S8 depth | `ENGINE-WATER.md:31-32` (#7/#8); `0x141ec3d44`, `0x141ec3d73`, `0x141ec3d33`, `0x141ec3d95` |
| two blur draws, `cMipMapLevel` 0.0/1.0, copies into mips 1/2 | `ENGINE-WATER.md:31`; events 16669/16673/16681/16685 |
| `cMipMapLevel` is root constant 12 | shipped `water_reflection.fx:9-12` |
| 10 taps, +2-texel shift, `alpha ≥ 0.001`, `/10` | shipped `water_reflection.fx:50-92` |
| mirror = camera, plane `y = 0.02`, `V_mirror = R(0.02)·V_main`, `det = −1` | `docs/anno1800/water/OCEAN.md` §5.6.2 (fits on 3 frames) |
| oblique projection replaces `P{2,6,10,14}` | `OCEAN.md` §5.6.3; captured columns for 100367/125265/m01_18345 |
| cull pair swapped; `CullNone` makes it moot in the viewer | shipped `terrain.fxh:2026/2034/2296-2297/2321-2322`; `Pipelines.cs:281` |
| water-side formulas and the `min(0.9, …)` clamp | `docs/anno1800/water/WATER-REFLECTION-MATH.md` §5.2; `OCEAN.md` §4.3 |
| the two engine camera bugs to reproduce | `OCEAN.md` §5.6.2 |

Viewer (`src/IslandEditor.Viewer/`):

| claim | file:line |
|---|---|
| no reflection target is bound (`waterEdge.y = 0`) | `Passes/WaterPass.cs:331`; `Shaders/Water.hlsl:44` |
| no reflection texture declared | `Shaders/Water.hlsl:138-140` |
| reflection term is the sky scattering + fake clouds, flat normal | `Shaders/Water.hlsl:568-613` (`:581`) |
| the omission is declared | `Environment/WaterSettings.cs:100-101` |
| terrain draw loop shared with the (missing) reflection pass | `Rendering/Dx12Viewer.Frame.cs:26-50` |
| mirrored camera upload is already a parameter | `Rendering/Dx12Viewer.Frame.cs:134-136` |
| terrain PSO: RGBA16F, D32_Float, CullNone, MSAA sample count | `Rendering/Dx12Viewer.Pipelines.cs:275-290` |
| the water draw site and pass order | `Rendering/Dx12Viewer.Frame.cs:560-635` |
| default back buffer 3840×2160 | `App/Options.cs:19-20` |
| GPU spans and the `gputime` line | `Rendering/Dx12Viewer.Diagnostics.cs:92-94`, `:150-153` |
| water descriptor table t40..t58 at base 40, 19 descriptors | `Passes/WaterPass.cs:545` |
| surf UAV heap slots 181/183 (so 184/185 are free) | `Passes/WaterPass.cs:89-92` |
| measured terrain-pass cost, RTX 4090 | `docs/anno1800/engine/TERRAIN-BAKE-PORT.md:9-17` |

---

## 10. Port landed (2026-11-14) — what the implementation needed, and the measurement

The five steps of §4 are in the viewer, gated by `ISLAND_NO_WATER_REFLECTION=1` for the A/B arm:

| piece | where |
|---|---|
| targets (colour RGBA16F ×3 mips, separate D32 depth, temp RGBA16F ×3 mips), RTV/DSV heaps, blur PSO, the two draws + the two region copies | `src/IslandEditor.Viewer/Passes/ReflectionPass.cs` |
| mirror `V_mirror = R(0.02)·V_main`, the camera-space plane, `P_oblique`, the §5.6.7 assertion print | `src/IslandEditor.Viewer/Rendering/ReflectionCamera.cs` |
| the mirrored terrain render, the pass wiring, the `gputime` marks, the readback diagnostic | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Reflection.cs`, `Dx12Viewer.Frame.cs` |
| `vsWaterReflection` / `psWaterReflection` (10 taps, +2-texel shift, `alpha ≥ 0.001` RGB mean, `A/10`) | `src/IslandEditor.Viewer/Shaders/WaterReflection.hlsl` |
| the water-side lookup (§1.2 verbatim) at t9/t10 | `src/IslandEditor.Viewer/Shaders/Water.hlsl`, `Passes/WaterPass.cs` |

### 10.1 Two traps this note did not anticipate (each cost a full diagnosis)

1. **`ResourceBarrierTransition(resource, before, after)` transitions subresource 0 only.** With it
   the colour map's mips 1/2 and the temp map's mips 1/2 were never in `RENDER_TARGET`, and D3D12
   **dropped both blur draws** — while `ClearRenderTargetView` on the very same RTV still worked. The
   symptom was "the clears land, the draws do not", and colour mips 1/2 read back as zeros, so the
   water correctly fell back to the sky and the A/B was byte-identical. The pass now transitions
   every subresource (`uint.MaxValue`). Any future multi-mip render target in this viewer inherits
   the rule.
2. **The blur's texture coordinate must come from the viewport the draw covers, not from mip 0's
   size.** The shipped pass takes `input.TexCoord` from its `PostEffectVertex` quad, i.e. the render
   target coordinate of the *mip it writes*; deriving it from `SV_Position / GetDimensions()` (which
   returns mip 0) sampled only the top-left quarter of the map for mip 1 and one sixteenth for mip 2.
   The blur therefore carries a second root constant, the reciprocal of the mip being written (a
   viewer mechanism, stated in the shader header); the *texel size* of the 10 taps still comes from
   the map's own dimensions, exactly as the shipped `GET_TEXTURE2D_SIZE` does.

Both were found with the readback diagnostic `ISLAND_WATER_REFLECTION_DUMP=<png>`, which copies all
three colour mips back after the frame and prints how many texels carry `alpha ≥ 0.001` (on
`colony01_l_06_river_01`, `--pitch 0.18 --distance 470`: mip 0 9,910/129,600 = 7.6 %, mip 1 10.5 %,
mip 2 13.8 % at 480×270).

### 10.2 One deviation from §4 step 2, and why

The reflection draw uploads the main block with `cCamPosition.y` negated (`OCEAN.md` §5.6.7 item 2),
not only the mirrored view-projection: the captured `cbCamera` does exactly that and the terrain PS
reads `cCamPosition` for its view vector. `cCamDirection` is **not** read in the pass (the engine's
is garbage there); the water's `cCamDirection` is the main pass's, carried in a new `waterCamDir`
constant (`b1` floats 140/141).

### 10.3 Measurement (RTX 4090, `colony01_l_06_river_01`, `--size 480x270`, `--scene-time 100`)

| arm | averaging | `reflection` | `blur+copy` | total |
|---|---|---|---|---|
| on | `--warmup 500`, 468 frames | **0.17 ms** | **0.02 ms** | 1.29 ms/frame |
| off | `--warmup 900`, 587 frames | 0.00 ms | 0.00 ms | 0.82 ms/frame |

The first frame's `shadow` span is 7–37 ms (uploads) and must not be quoted. VRAM is the §5.1
arithmetic, printed at creation with its source addresses: 3.1 MiB at 480×270,
**200.4 MiB at 3840×2160**.

Frame hashes (`--size 480x270 --scene-time 100 --warmup 120`, PNG MD5):

* with the reflection: `333CC82EFA104C0E46FAE935E5F3F5E5`
* `ISLAND_NO_WATER_REFLECTION=1`: `821BF8653059E4E1E55252FDA77B2ACF`
* 3.16 % of pixels differ, max channel delta 31, rows 55–269 / cols 93–362 — the sea around the
  island, at the steep default pitch where `reflectAmount` is only ≈0.12.

At `--size 960x540 --pitch 0.18 --distance 470` the island's mirrored silhouette is visible in the
sea with the reflection on and absent with it off (8.49 % of pixels changed, max delta 65).

### 10.4 Still missing (each printed by the run)

* model / prop / cloth / particle reflection: not drawn — the terrain is the only stage with content
  in all 15 captures (`ENGINE-WATER.md` #6);
* the sky half of the reflection is still the scattering approximation (the sky cube is not bound);
  the `RO-WATER water.reflection.sky` text now says the planar map **is** bound and is the fallback
  only where the map's alpha is 0;
* `CROP()` is skipped (`cViewportCropFactor` = (1,1)), printed;
* the depth map's engine register was not measured: t10 is this port's choice, printed;
* the blur's mip-sized viewport is still INFERRED (§1.3) — now consistent with the copies (a
  full-resolution blur would have covered the region four times over and the copy would show it), but
  no RenderDoc replay of events 16669/16681 was run;
* the whole-population gate (§7 Q5: 301 islands, one frame each, one per world-size class,
  `--debug-device`) was **not** run for this port — the A/B above is one island.

