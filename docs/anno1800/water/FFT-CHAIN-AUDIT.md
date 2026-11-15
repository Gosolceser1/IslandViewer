# Ocean FFT chain audit — shipped techniques vs. what the viewer dispatches

Scope: Anno 1800, `data/shaders/fx/water_ocean.fx`. The question is not "what could be ported" but
"what does `ShippedOceanFftChain` actually run, and is anything the shipped effect does missing from
it". Every statement below is read from the two files named in it; nothing was built and no frame was
rendered for this audit, and no value is repeated from older documents without saying so.

Sources read in full for this document:

| what | file |
|---|---|
| the chain as implemented | `src/IslandEditor.Viewer/Rendering/ShippedOceanFftChain.cs` (1,200 lines) |
| its place in the frame | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Frame.cs:560-622`, `Rendering/Dx12Viewer.OceanFft.cs` |
| the shipped effect | `reference/shaders/1800/data/shaders/fx/water_ocean.fx:834-1212` (kernels), `:1275-1399` (techniques) |
| the surface that samples it | `src/IslandEditor.Viewer/Shaders/Water.hlsl:96-134, 195-246`; `Passes/WaterPass.cs:30-82` |
| the three omissions | `Environment/OceanFftConstants.cs:138-140`, `Environment/WaterSettings.cs:98-106` |
| prior evidence used, and marked as such | `docs/anno1800/engine/WATER-FFT-RESOURCES.md` §3.1, §3.2, §4.3, §8.2; `docs/anno1800/water/DATA.md` §8.2-§8.3; `docs/anno1800/engine/ENGINE-WATER.md` §2.2 |

---

## 1. What the chain dispatches, per frame

`ShippedOceanFftChain.Record` (`ShippedOceanFftChain.cs:825-901`) is the only place that records
dispatches. It returns early and records nothing when the wave clock equals the value already in the
targets (`:827-830`) — the chain is a pure function of `cWaveTime` plus the island's constants.

Where in the frame: inside the water block, after the opaque pass (`Dx12Viewer.Frame.cs:540`), after
the sky pass (`:545-558`), after `CopySceneColourForWater()` (`:570`) and after the depth target is
made `NON_PIXEL_SHADER_RESOURCE` (`:574`); **before** the physical-waves step (`:591`) and **before**
the ocean surface draw (`:611`). The chain leaves its three products in `PIXEL_SHADER_RESOURCE`
(`ShippedOceanFftChain.cs:897-899`). Clock: `SceneSeconds * 0.1` (`Frame.cs:580`,
`OceanFftConstants.WaveTimeScale`).

| # | technique (shipped name) | entry point | threads / group | dispatch (groups) | threads x groups | target(s) |
|---:|---|---|---|---|---|---|
| 1 | `InitWaveHeightMap` (`:1361`) | `csInitWaveHeightMap` | 16,16,1 | 32x32,1 | 512x512 | `cDstData` u0 = H(0), `RWStructuredBuffer<uint>` 264,705 el (stride 4); `cDstOmega` u1, 264,188 f32 |
| 2 | `UpdateWaveSpectrumCS` (`:1369`) | `csUpdateWaveSpectrum` | 16,16,1 | 32x32,1 | 512x512 | `cDstData` u0 = `scratchA`, 786,432 el: H(t) at 0, Dx at +262,144, Dy at +524,288 |
| 3-8 | `FftCS1` (`:1377`) x6 | `csRadix008A_1` | 128,1,1 | 768x1,1 | 98,304 | ping-pong `scratchA -> scratchB -> A -> B -> A -> B -> A` |
| 9 | `OceanFFTWrapUp` (`:1393`) | `csOceanFFTWrapUp` | 32,32,1 | 16x16,1 | 512x512 | `cLargeWaveDisplacementMap`, 512x512 `R16G16B16A16_FLOAT`, 1 mip |
| 10 | `OceanGradients2` (`:1311`) | `csOceanGradients2` | 16,16,1 | 32x32,1 | 512x512 | `cLargeWaveGradientMap` level 0 (512x512, 10 levels) |
| 11 | `OceanGradients` (`:1303`) | `csOceanGradients` | 16,16,1 | 32x32,1 | 512x512 | `cSmallWaveGradientMap` level 0 (512x512, 10 levels) |
| 12-20 | `GenerateMipsTex2D` (`generate_mips.fx:30`) x9 | `csGenerateMipsTex2D` | 8,8,1 | 32,16,8,4,2,1,1,1,1 | 256..1 texels | level L -> L+1 of `cLargeWaveGradientMap` |
| 21-29 | `GenerateMipsTex2D` x9 | `csGenerateMipsTex2D` | 8,8,1 | as above | | level L -> L+1 of `cSmallWaveGradientMap` |

Counts and sizes, all from the code: `FftMapSize` 512, `GroupEdge` 16, `MapGroups` 32,
`WrapUpGroups` 16, `RadixThreads` 98,304 / `RadixGroupSize` 128 = 768 (`:87-96`), `GradientMipLevels`
10 (`:60`), `MipGroupEdge` 8 (`:99`). Dispatches per recorded frame: **28** (init runs only in the
first one, so the first recorded frame is **29**) - 1 + 1 + 6 + 1 + 2 + 18.

Bindings and targets (not repeated per row above): H(0) is cleared to zero once before dispatch 1
because the spectrum pass reads a padding row/column init never writes (`:836-853`, sizes at `:46`,
`:49`; WATER-FFT-RESOURCES §3.1). The radix stages carry the exe's own record per stage, one 256-byte
CBV each (`:172-183`, `:788-796`). The wrap-up reads `scratchA` (`:549-551`) - the buffer six even
stages leave the result in (`:559-573`). The products are bound to the surface at srv slots 170/171/172
(`Dx12Viewer.OceanFft.cs:148-150` -> `WaterPass.cs:49,52,55` -> `Water.hlsl:112,116,117` = t48/t49/t50).

## 2. The shipped technique list, one row each

The effect declares 12 techniques; the `.fx` order is the exe's technique index
(`WATER-FFT-RESOURCES` §2.2).

| shipped technique | `:line` | kind | status in the viewer |
|---|---|---:|---|
| `WaterFFT_TriStrip` | `:1275` | render (surface) | **N-A** - the viewer draws its own camera-centred quad with `Shaders/Water.hlsl` (`WaterPass.cs:9`); this technique is the engine's patch grid |
| `WaterFFT_TriList` | `:1289` | render (surface) | **N-A** - same surface, `CullMode = NONE` variant of the row above |
| `OceanGradients` | `:1303` | compute | **RUN** - dispatch 11 |
| `OceanGradients2` | `:1311` | compute | **RUN** - dispatch 10 |
| `OceanWaveHeightsDownsample` | `:1319` | render, `R16F` | **NOT RUN** - see omission (b) |
| `OceanWaveHeightsBlur_1` | `:1333` | render, `R16F` | **NOT RUN** - see omission (b) |
| `OceanWaveHeightsBlur_2` | `:1347` | render, `R16F` | **NOT RUN** - see omission (b) |
| `InitWaveHeightMap` | `:1361` | compute | **RUN** - dispatch 1, once per chain |
| `UpdateWaveSpectrumCS` | `:1369` | compute | **RUN** - dispatch 2, every wave-clock change |
| `FftCS1` | `:1377` | compute | **RUN** - dispatch 3-8, all six stages |
| `FftCS2` | `:1385` | compute | **BUILT, NEVER DISPATCHED** - `RadixStages` names `FftCS1` for all six stages (`:172-183`); `FftCS2` is in the pipeline list (`:376-378`) and has no pass that uses it |
| `OceanFFTWrapUp` | `:1393` | compute | **RUN** - dispatch 9 |

Plus one technique the effect does not own: `generate_mips.fx` `GenerateMipsTex2D`, which the engine
also dispatches (5 per map per capture, 15 total, ENGINE-WATER.md §2.2) and the viewer dispatches 9 per
map.

`FftCS2` being unused is not a loss: `csRadix008A_2` applies no `TWIDDLE_8` (`water_ocean.fx:1165-1192`)
and equals `_1` only where `cIStride - cPStride == 0`, i.e. stage 6 alone (`:182` has 1 - 1). The
capture runs 5 x `csRadix008A_1` + 1 x `csRadix008A_2` (ENGINE-WATER.md §2.2); the viewer runs
`_1` six times with the same record, which is the same arithmetic on stage 6 and the only correct
arithmetic on stages 4-5.

## 3. The three `RO-WATER-FFT` omissions, precisely

### (a) `water.fft.wind` - `OceanFftConstants.cs:138-140`

**What the value does.** `cWindDirection` is read at exactly one place in the whole chain:
`csInitWaveHeightMap`, `float2 windDir = cWindDirection;` (`water_ocean.fx:1039`), which becomes the
`W` of `Phillips(K, W, ...)` (`functions_water.fxh:330-350`): the spectrum cell is scaled by
`(K.W)^2` (`:340`) and waves running against the wind are damped by `cWaveWindDamping` (`:343-346`).
It is bound at `cbPerFrame + 248` (`ShippedOceanFftChain.cs:753-755`).

**Does it change the visible surface: YES.** H(0) is the input of every stage after it, so rotating the
wind rotates the *whole* large-wave field - the wrap-up displacement xyz (`:1206-1211`) and both
gradient maps (`:880-891`, `:920-931`), which the surface samples at `Water.hlsl:214-233`. With
`(1, 0)` the wave energy is distributed along +/-x, so the open sea's crests and normals are oriented
along x instead of along the session's wind.

**Is the value invented?** No - it is the engine's own initial weather state. `FUN_141e73650`
initialises the weather-state object with direction `(1, 0)` (`+0x2c = 1.0`, `+0x30 = 0.0`,
DATA.md §8.3), which is what `OceanFftConstants.ViewerWindDirection` passes
(`OceanFftConstants.cs:74-75, 132`). What is missing is the *animation*: the shipped rules are
`<Wind><ChangeInterval> 900000`, `<ChangeIntervalRandomDeviation> 300000`, `<BlendInterval> 120000`,
`<MaxDirectionChange> 90` degrees (WeatherFeature GUID 140832), and `RealWindFeature` 142552 has
`<RealWindEnabled> 0` - a random turn every 900 +/- 300 s of game time by up to 90 degrees, blended
over 120 s (DATA.md §8.3). No shipped file holds a fixed vector.

**What would fix it.** `Environment/OceanFftConstants.cs:132` (`WindDirection`): generate the heading
from those shipped rules (seed per island + scene time) instead of the constant. The omission must stay
as a label - the value is class 9 (engine-simulated), never a file. Do **not** substitute
`<WindStrength>`: that quantity is `cbHeightMapInit.cWaveWindSpeed` (`v` in `Phillips`), a different
constant (DATA.md §8.3, "do not confuse the two wind strengths").

### (b) `water.fft.heights` - `WaterSettings.cs:98-99`

**What the chain is.** Three render passes over a full-screen quad (`water_ocean.fx:1319-1359`):
`psOceanWaveHeightsDownsample` reads `cFFTLargeWavesStaging` and displaces by `.xz * cDisplacementScale
* cUVScale` (`:963-972`); `psOceanWaveHeightsBlur` reads `cWaveHeightsFFT.x` with a 35-tap Gaussian at
`texelSize = 1 / FFT_MAP_SIZE_DIV` (`:1007-1027`), `Blur_2` scaling by 1.1 (`:1357`). Each writes an
`R16F` target.

**Does it change the visible surface: NO.** The shipped surface never samples the product. An
exhaustive scan of all 156 shipped shader files (89 `.fx` + 67 `.fxh`, 2,284,401 B) finds
`cWaveHeightsFFT` at exactly three places: its declaration (`constants_water.fxh:81`), the blur reading
its own ping-pong (`water_ocean.fx:1019`), and a commented-out line (`:1026`) - DATA.md §8.2. The
viewer's `Water.hlsl` declares no such texture (`:96-134`: t40-t58, none of them a wave height).
`GetFFTWaveHeight` (`functions_water.fxh:86-100`) is also unrelated: it reads
`cSmallWaveDisplacementMapY` and `cLargeWaveDisplacementMap`, not the height chain, at its two call
sites (`prop_decal.fx:224`, `terrain.fxh:1435`).

The omission's wording ("no consumer") is right at the *surface* level and wrong at the *engine*
level: the render graph names the chain's targets `waveHeights0/1` + `waveHeightsStaging`
(`FUN_141c398e0` lines 754/755/762) and `FUN_141d16800` creates a ring of five
`"OceanSimulator WaveHeightStagingTexture"` staging textures - a GPU->CPU readback, i.e. the consumer is
gameplay (ship buoyancy), not the image (DATA.md §8.2). That also explains the shipped comment at
`water_ocean.fx:94-95`, which speaks of the CPU ship movements.

**What would fix it.** Nothing in the image: there is no wrong pixel to correct, so no fix belongs in
`Shaders/Water.hlsl`. Reproducing the engine's behaviour would need the three render passes plus the
staging readback, but the target size is **UNKNOWN** (DATA.md §8.2: "do not assume 512x512 or 128x128")
and the consumer is unrecovered, so the result cannot be validated by a frame diff. Recommended
action: keep the omission, reword it to name the real gap ("the product is a CPU readback,
`waveHeightsStaging`; no shipped surface reads it") and stop pointing at the surface.

### (c) `water.perlin.base` - `WaterSettings.cs:104-106`

**What the value does.** `cUVBase` appears only in `perlinCoords = uvCoords * cPerlinSize + cUVBase`
(`water_ocean.fx:139` vertex, `:260` pixel), which drives the three-octave perlin detail that takes
over beyond `PATCH_BLEND_END = 320` (`:135-143`, `:260-268`).

**Does it change the visible surface: NO - the zero is an equivalence, not a defect.** In the engine
`uvCoords` is patch-local (`posLocal.xz * cUVScale + cUVOffset`, `:129`) and `cUVBase` is
`patchOrigin * cUVScale * cPerlinSize` (the capture's (353.6, 403.0) for a patch at world (2176, 2480)),
so `uv * cPerlinSize + cUVBase` reconstructs the world-anchored field. The viewer's uv is already
world-anchored - `WaveCoords(worldXZ) = worldXZ * cUVScale + cUVOffset` (`Water.hlsl:199-202`) on a quad
placed at world XZ (`:195`) - so with `cUVBase = 0` the same expression yields
`worldXZ * cUVScale * cPerlinSize + cUVOffset * cPerlinSize`, i.e. the identical field up to a constant
0.0025 uv shift of a stationary periodic noise. The far-field detail normal is therefore continuous in
world space exactly as in the engine (`Water.hlsl:237-246`, and the height form at `:487-494`).

**What would fix it.** Nothing for the image. The exact shipped bits would require the engine's
per-patch draws (161 patches, ENGINE-WATER.md §2.3) so that `cUVBase` has a patch origin to name; the
viewer has one quad and needs no offset. Recommended action: keep the numbers and the address, but
reclassify the line from `Omission` to `Info` (equivalence), or say "differs by
`cUVOffset * cPerlinSize` = 0.00254 uv in a stationary noise".

## 4. Verdict

**No shipped kernel is missing from the chain, so nothing is ported.** All seven compute techniques of
`water_ocean.fx` are compiled from the shipped DXBC and six of them are dispatched with the exe's own
constants; `FftCS2` is built and unused, which is arithmetically harmless (stage 6 is the only stage
where it equals `FftCS1`). The only shipped passes the viewer does not run are the three
`OceanWaveHeights*` render passes plus the two surface techniques, and:

* the surface techniques are replaced by the viewer's own quad (`WaterPass.cs:9`), which does consume
  the chain's real products (t48/t49/t50);
* the height chain's product has no reader in any shipped shader and its consumer is a CPU readback
  (`DATA.md` §8.2), so skipping it cannot change a pixel.

Therefore no `Shaders/OceanFft.hlsl` is written: a hand-written copy of kernels that already run as
shipped bytecode would be a second, lower-fidelity implementation of the same functions.

What an "audit" of this chain can still improve, all outside the kernels:

| item | where | what it is |
|---|---|---|
| wind heading | `Environment/OceanFftConstants.cs:132` | visible; engine-simulated from shipped rules, not a file (omission (a)) |
| heights omission text | `Environment/WaterSettings.cs:98-99` | image-neutral; the reason should name `waveHeightsStaging` / the CPU readback |
| perlin baseline wording | `Environment/WaterSettings.cs:104-106` | image-neutral; an equivalence, not an omission |
| mip count 10 vs the engine's 6 | `ShippedOceanFftChain.cs:60` | not a gap: more levels than the engine (5 `csGenerateMipsTex2D` per map, ENGINE-WATER.md §2.2), so the sampler's LOD at distance is exact instead of clamped |
| dispatch cadence | `ShippedOceanFftChain.cs:827-830` | viewer rule: nothing is re-dispatched for an unchanged `cWaveTime`; the chain is a pure function of it, so the bits are the same as re-running |

Everything else in the chain - target sizes, the 516 pitch and its 264,705-element H(0) buffer, the
three-block scratch, the six-stage radix record, the 256-byte CBV granularity, the barriers to
`PIXEL_SHADER_RESOURCE` - is the shipped one, with the evidence in the file's own comments
(`ShippedOceanFftChain.cs:30-183`, `:99-117`, `:392-405`, `:856-901`) and in WATER-FFT-RESOURCES
§3-§4, §8.
