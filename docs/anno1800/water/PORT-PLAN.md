# Real-water port — plan and status (Anno 1800)

Game: unknown        Topic: ?
Status: current
Last verified: mtime
Supersedes: -        Superseded by: -

Goal: make the viewer's sea the shipped sea — the FFT swell, the correct data path, the engine's
reflection, and the quadtree ocean mesh — without regressing frame time. Every step below is gated by
a headless frame at a fixed `--scene-time` and a measured cost, per `docs/RULES.md` and
`docs/process/ENGINEERING-STANDARDS.md`.

Authoritative source for the shipped behaviour: `docs/anno1800/engine/ENGINE-WATER.md` §0.0
(the 2026-11-14 corrections, from 15 RenderDoc captures + the shipped shader sources) and §2.2/§3/§5.

## Steps, in order, with the measured cost

| # | step | state | cost per frame |
|---|---|---|---|
| 1 | FFT simulation + large-wave map (3-slot ring `548/546/547` by frame mod 3; ocean reads the slot written two frames earlier) | **closed** — shipped DXBC chain runs (28 dispatches); `cWindDirection` now parsed from the ambient `<WindDirection>` (ships in 7 of 116 documents, always above `<WindStrength>`), written into the chain; `cUVBase` retired as an equivalence; wave-height chain confirmed unused by the surface | ~24 dispatches, sub-millisecond |
| 2 | small-wave `× 0.8` in the displacement mix | **already correct — verified, no change** | 0 |
| 3 | session-wide 2 m RGBA8 water-info map, `cWaterInfoCoord = 1/session size` | **design written** (`water/DATA-DESIGN.md`) — verdict: the island-local map is texel-identical for one island; the open gap is the layer mask, not the extent | 0 (data only; 1184² RGBA8 ≈ 5.6 MB) |
| 4 | planar reflection: terrain only, full resolution, 3 mips, blur into mips 1/2, ocean samples the colour map | **design written** (`water/REFLECTION-DESIGN.md`) — viewer has **no** reflection at all (0 targets, 0 passes) | **the expensive step** — a second full-res (3840×2160) terrain render + 2 mip-sized blurs + 2 region copies; ≈200 MiB VRAM at 4K |
| 5 | ocean mesh: CPU quadtree of 8–128 m patches, one 129×129 grid, dry patches culled | not started — **and it is what unblocks `cUVBase`** | ~161 draws, 1 instance each (vs one camera-centred quad today) |

### 1a. The real FFT state (audit, 2026-11-14 — `water/FFT-CHAIN-AUDIT.md`)

The chain executes the shipped DXBC for **all seven compute techniques**: `InitWaveHeightMap` (32×32,
once), `UpdateWaveSpectrumCS` (32×32), `FftCS1` ×6 (768×1×1, A→B→A→B→A→B→A), `OceanFFTWrapUp`
(16×16), `OceanGradients2` + `OceanGradients` (32×32), plus `GenerateMipsTex2D` ×9 per gradient map —
**28 dispatches per frame, 29 on the first**. No shipped kernel is missing, so nothing was ported.

| item | consequence for the image | verdict |
|---|---|---|
| **`cWindDirection`** | it feeds `Phillips(K, W, …)` in `csInitWaveHeightMap` **only**, so the whole large-wave field (displacement + both gradients) runs along **+x** instead of the session's wind. `(1,0)` is the engine's *initial* state, not an invented value; what is missing is the shipped animation (900±300 s period, ±90°, 120 s blend) | **the only visible gap** — fix site `Environment/OceanFftConstants.cs:132` |
| `cUVBase = 0` | an **equivalence**, not a defect: the viewer's UV is world-anchored, so zero reconstructs the same perlin field; the shipped value only cancels a patch-local uv | **reclassify, do not "fix"** |
| `OceanWaveHeightsDownsample` / `Blur_1` / `Blur_2` | not run, but the surface **never samples** `cWaveHeightsFFT`; in all 156 shipped shader files it is read only by the blur's own ping-pong, and its real consumer is the `waveHeightsStaging` CPU readback ring | **image-neutral** |
| `FftCS2` | built but never dispatched; `_2` equals `_1` only at stage 6, which `_1` already runs correctly | harmless |

**Correction to the earlier plan:** the quadtree mesh is **not** required to make `cUVBase` correct —
that claim was mine and the audit disproves it. The quadtree is still needed for near-shore detail and
draw structure (§5), not for the FFT inputs.



### 1b. Closed: `cWindDirection` parsed, `cUVBase` retired

**`cWindDirection`** now comes from data where the data has it: `<WindDirection><x/><y/></>` ships in
the ambient documents (7 of 116, always immediately above `<WindStrength>`); `AmbientWater.WindDirection`
parses it and `OceanFftConstants.From` writes it raw — no normalisation, because Phillips reads it as
`Kcos = dot(K, W)`. `south_america_caribic_01` does **not** carry it, so on those islands the omission
stays, now stating the count and why `(+1, 0)` is the neutral choice: unit length keeps the spectrum's
amplitude scale (zero would cancel every wave, a non-unit vector would rescale through `Kcos²`), so
only the crest direction is a viewer choice. Tests: `tests/IslandEditor.Tests/AmbientWindDirectionTests.cs`,
3/3 pass (parse-with, parse-without, shipped-vector-vs-neutral).

**`cUVBase` is not a gap** — retired. `cUVBase = patchOrigin/(cDisplacementScale·cOceanPatchLength)·cPerlinSize`
(`0x141d1af47/0x141d1af4f`, i.e. `origin × 0.0625 × 2.6`; the capture's `(353.6, 403.0)` is `(2176, 2480) × 0.1625`)
telescopes with the patch-local `uvCoords` (`water_ocean.fx:129,139`) into
`(world·cUVScale + cUVOffset)·cPerlinSize` — exactly what `cUVBase = 0` already produces with the
viewer's world-anchored UV. Nothing is uploaded, and no quadtree is needed for it.

**Wave-height chain** — confirmed unused by the surface: `GetFFTWaveDisplacement/Height`
(`functions_water.fxh:67-100`) sample only the two BC6H volumes and `cLargeWaveDisplacementMap`;
`cWaveHeightsFFT` is read only by `psOceanWaveHeightsBlur` (`water_ocean.fx:1019`). The existing
`RO-WATER-FFT water.fft.heights` omission is therefore correct as written.



## Step 2 — why no change was needed

Shipped `functions_water.fxh:73-74` applies `* 0.8` to **both** small-wave channels inside
`GetFFTWaveDisplacement` only; `GetFFTWaveHeight` (`functions_water.fxh:91,96`) does **not** scale.
Our `Shaders/Water.hlsl` matches both, line for line:

```
wavesSmall.xz = wavesXZ.SampleLevel(...).xy * 0.8;   // :73
wavesSmall.y  = wavesY.SampleLevel(...).x  * 0.8;    // :74
float small   = wavesY.SampleLevel(...).x;           // height: no 0.8   (:91)
```

So the "small waves are not scaled" item in the correction set is a statement about the *engine*, and
the viewer already implements it. Nothing to port; recorded here so it is not re-done.

## What "fully" means for the sea

Delivered only when a pass binds the resource **and** the shader reads it, evidenced by a frame diff:

- large-wave map: bound by the ocean pixel shader (`cLargeWaveDisplacementMap`) and the displacement
  visibly changes between two `--scene-time` values — not just "the dispatch ran";
- water-info map: the *session* map bound at `t8/t9`, with a shore blend that matches the captured
  `cWaterInfoCoord`;
- reflection: the colour map (not the temp) sampled, with mips 1/2 carrying the blurred copies;
- mesh: near-shore patches at 8–16 m so the shoreline does not show the quad's seams.

## Known omissions that stay until their own step

`RO-WATER` today: no FFT large waves (step 1), no beach particle foam (separate pass), river
flow/foam/refraction (`cInlandWaterClusterFlowTex`, `cColorBufferMap`), and the distance fade is
`RO-ATMOSPHERE` until `cScatteringStart/Factor/Intensity` are recovered (Ghidra item, see
`ENGINE-WATER.md` §4.8).
