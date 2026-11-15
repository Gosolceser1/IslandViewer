# Capture ↔ exe ↔ data ↔ viewer cross-reference (Anno 1800 water)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. This is the RenderDoc half of the cross-reference: the values that **reached a
shader register** on a captured frame, not values inferred from code. It is used together with
`docs/audit/EXE-DATA-CROSSREF-2026-11-12.md` (the exe producers) and the shipped data; a viewer value
is only called *confirmed* when all three agree.

Everything here was extracted **without running the game**: RenderDoc replays the stored `.rdc`
files on this machine (`C:\Program Files\RenderDoc`, v1.47), and the tools live in `tools/rdc/`.

## 0. How to reproduce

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

`tools/rdc/` is a copy of the capture toolkit from `anno-editor-trunk\tools\capture`
(`README-trunk.md` there), plus `rd_event.py` (one event, full bindings) and `png_diff.py`. The
scripts end in `os._exit(0)`, so qrenderdoc never opens its window.

Captures available: `anno1800_frame100367` (New World, rivers + waterfalls, 3840×2160, MSAA 2),
`anno1800_frame12456`, `anno1800_frame125265`, `anno1800_frame136537`, `anno1800_frame155420`,
`day_frame14099`, and nine `m01_*` frames. `work/captures/CATALOG.json` records what each shows.

## 1. The surf step (`csPhysicalWaves`) — event 9801

`ID3D12GraphicsCommandList::Dispatch()`, dimension **(256, 256, 1)** — the same as both captures.

| block | field | captured value | viewer |
|---|---|---|---|
| `cbWaterPhysicalWaves` | `cSettings0` | **(1805.625, 2073.75, 256, 256)** | `PhysicalWavesPass`: origin, 256 × 256 m |
| `cbWaterPhysicalWaves` | `cSettings1` | **(0, 0, 0.0004883, 0.0004883)** = 1/2048 | 1/2048, plus the per-step texel offset |
| `cbPerFrame` | `cPhysicalWaves` | **(1805.625, 2073.75, 0.0039062, 0.0039062)** = 1/256 | `WaterPass` writes the origin and 1/256 |
| `cbPerFrame` | `cTerrainSize` | (2368, 2368, 0.0004223, 0.0004223) | per-island `CoarseHeightMap` reciprocal (see §4) |
| `cbWater` | `cWaterInfoCoord` | (0.0004223, 0.0004223) = 1/2368 | island footprint reciprocal (see §4) |
| `cbOceanFFT` | `cWaveTime` | 159.0618 | `0.1 × scene seconds` (see §5) |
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

`cSettings0.xy + 128` = (1933.625, 2201.75), and the eye + `cCamDirection.xz × 128` (horizontal
normalised) = (1933.5, 2204.1): the measured fit "centre 128 m ahead of the eye" is confirmed on this
frame to 2.4 m, which is what `PhysicalWavesPass` uses and prints.

The captured `cSettings1.xy` is (0, 0) because the frame's camera was still; it is the per-step texel
offset that keeps a moving state map world-anchored (`water_physical_waves.fx:52`).

## 2. The ocean surface draw — event 18847

`DrawIndexedInstanced(indexCount 8190, instances 1)`, target `R16G16B16A16_FLOAT 3840×2160`. The
first water chunk of the frame; the following 230-odd water draws (8320 indices each) repeat it.

Constant blocks the ocean's vertex and pixel stages bind: `cbOceanFFTPerCall`, `cbPerContext`,
`cbCamera`, `cbPerFrame`, `cbScattering`, `cbShadow` (pixel only), `cbOceanFFT`, `cbWater`.

Water values in `cbPerFrame` on this frame (read by `water_ocean.fx`):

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
`cWaterCausticsOffset` = **(0.6837616, 0.0, 0.1837616, 0.4)** — a phase clock,
`fract(t*0.04)` / `fract(t*0.04+0.5)` / 0.4 (`0x141daaf70`, `ANNO1800-WATER-CONSTANTS-TRACE.md:98`),
**used only by the commented-out map caustics** at `functions_water.fxh:181`; the live caustics term is
procedural, so this field is not needed by the surface shader,
`cWaterColorDeep` = (0.0036972, 0.0384727, 0.1303519),
`cWaterColorShallow` = (0.0247132, 0.7459998, 0.8524374),
`cWaterInfoCoord` = (0.0004223, 0.0004223).

## 3. Rivers — event 9547 (`vsRiver`/`psRiver`)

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

So the cluster flow texture is **one texel per world unit** over a rectangle anchored at
`cClusterFlowOriginWS` (`recSize = 1/size`), i.e. `uv = (worldXZ − origin) / size`. The viewer's rivers
still lack this map (§6 of the missing list).

## 4. Two coordinate systems the viewer substitutes

Both are session-wide in the game and per-island in the viewer, because the viewer loads **one**
island and has no session:

- `cWaterInfoCoord` = 1/2368: `cWaterInfoMap` covers the 1184-cell session water grid (2 m cells).
  The viewer uploads the island's own `WaterInfos` (`Width × Height`, still 2 m cells) and uses
  `worldXZ / footprint.zw`. Inside the island the texel a coordinate lands on is the same; outside it
  the viewer prints the deep-end rule (`water_ocean.fx` treats the map as clamp-sampled).
- `cTerrainSize.zw` = 1/2368: `cTerrainHeightTex` is the session's 4736² coarse height map. The viewer
  has the island's `CoarseHeightMap` (769² for a 384-unit island) and uses
  `(worldXZ + 0.25) · 2/edge` — the same sampling rule (`functions_terrain.fxh:210-221`,
  `prop_simple_pbr.fx:285-289`), a different extent.

These are the only two substitutions; both are printed at start-up.

## 5. `cWaveTime` phase

The capture's `cWaveTime` is 159.0618 while `cTimer.x` is 1567.9459; `0.1 × cTimer.x` would be 156.79,
so the engine's wave clock runs ~2.3 s ahead of `0.1 × cTimer.x` **at that frame**. Nine captures
measured together (`docs/audit/CAPTURE-WATER-EVIDENCE.md` §4) put `cWaveTime − 0.1·cTimer.x` at
**2.27 … 3.10 s**, so it is **not a constant offset**: the two are independent accumulators that start
and advance separately. The viewer uses `0.1 × scene seconds`, so the sea is at the same *rate* and a
different, drifting *phase* — visually equivalent, recorded so it is not mistaken for a scale error.

Two further corrections from the same sweep:

- **`cbWaterReflection` is bound twice per frame, at `cMipMapLevel` 0 and then 1** (about 12 events
  apart, 6-index quad, full-resolution `RGBA16F`, no depth), in all eight frames that run the pass —
  not a single binding at mip 0. That is the two draws `rd_event.py` reports for frame 100367
  (events 16669/16681).
- **`anno1800_frame12456` has no ocean draw at all.** Its three water-block draws are the *terrain*
  pass (`cbTerrainNode`/`cbTerrainRenderParams`), and its `cbPerFrame.cPhysicalWaves` is
  `(0, 0, +Inf, +Inf)`; it is the only capture with no `csPhysicalWaves`. Any earlier statement that
  its draws were the ocean surface is wrong.
- `cSettings1.xy` (the physical-waves scroll) is `(0,0)` in seven of eight captures and **`(544, 560)`**
  in `m01_frame41884` — a real, measured whole-texel scroll, which is the convention
  `PhysicalWavesPass` implements.
- Inland water is **per water body and per draw**, not per island: `m01_frame155420` binds two bodies in
  one frame, and seven distinct `cbInlandWater` sets are observed with turbidity 0.5 / 1.5 / 1.0, three
  authored colours (18,154,178; 235,142,28; 3,28,50) and one `cIWHeightOffset` of **-12.23** on three
  draws (`CAPTURE-WATER-EVIDENCE.md` §6).

## 6. What this changes in the viewer

- `PhysicalWavesPass` (this change): the shipped map size/format, dispatch, `cSettings0`/`cSettings1`,
  `cPhysicalWaves` and the 128 m placement are all confirmed by event 9801.
- `cCausticsIntensity` is the region's `<CausticsIntensity>` (now read into `AmbientWater`/`WaterPlane`
  and written as the water block's `cCausticsIntensity`): 1.0 in `Moderate_01.xml`, 0.5 in the captured
  colony region. `cWaterCausticsOffset` was also measured but is a phase clock for the commented-out
  map caustics, so the surface shader does not need it.
- The river cluster-flow map's shape (origin, size, 1 texel per unit) is measured, so the flow field
  can be built from the shipped ribbons with the recovered dimensions.
- `cWaterInfoDebugMode = -1` is written by the engine; the viewer's shaders do not read it, so nothing
  is missing, but it is listed so a future reader does not think the field is unset.

## 7. `CausticsIntensity` against the data, region by region

The field is the region ambient document's `<CausticsIntensity>` (now read by `AmbientWater`), and the
viewer prints it per run. Four islands, one per climate, rendered headless
(`--no-event-log --scene-time 100`) and compared with the captured `cbPerFrame.cCausticsIntensity`:

| island | region | `<CausticsIntensity>` (data) | `cWaterColorDeep` (viewer, linear) | capture |
|---|---|---|---|---|
| `moderate_l_01` | Old World | 1.0 | (0.002, 0.018, 0.056) | — |
| `colony01_l_01` | New World | **0.5** | (0.004, 0.038, 0.13) | `cWaterColorDeep` (0.0036972, 0.0384727, 0.1303519) and `cCausticsIntensity` **0.5** on 100367 |
| `colony02_l_01` | Cape | 0.5 | (0.001, 0.019, 0.029) | — |
| `colony03_a01_01` | Arctic | 0.15 | (0.005, 0.017, 0.037) | — |

The captured colour and intensity are reproduced from the shipped documents, so the caustics term's
strength is a data-driven input rather than a viewer constant.
