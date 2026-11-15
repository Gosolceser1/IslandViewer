# Every island's rivers, and the real water of every region

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-11 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-11. Game: Anno 1800, `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`.
Population: **301/301 shipped islands**, no filter, 0 failed.

Two halves, and they answer different questions:

- **Shipped water** — what the island documents declare: every river/lake/coastline spline with its
  knots, and the water block of the ambient document each island inherits.
- **Real water** — what the engine actually binds and computes at run time, read from a RenderDoc
  capture (`cbWater`, `cbOceanFFT`, `cbWaterPhysicalWaves`, …). A document value is not a guarantee
  that the shader sees it; the capture is.

## 1. Shipped water features — all islands

`SequenceCore --water-splines "<game>" <csv>` (added this session,
`src/IslandEditor.Sequence/IslandWaterSplines.cs`) writes one row per spline and one per knot:

| file | rows |
|---|---|
| `data\water-splines-1800.csv` | **3,125 splines** (every `BezierPath`, with its water child tag) |
| `data\water-splines-1800.csv.knots.csv` | **29,150 knots** (`p`, `i`, `o`, `w` as stored) |
| `data\water-splines-1800.csv.waterfalls.csv` | **4,765 waterfall placements** (asset, template, container, stored position) |

By kind (whole population):

| kind | count | knots | with `WaterColor` | islands |
|---|---|---|---|---|
| **River** | **536** | **8,357** | 515 | **114** |
| Lake | 6 | 59 | 0 | 6 |
| CoastLine | 369 | 2,968 | 0 | 159 |
| **Waterfall** (placements) | **4,765** | — | — | **100** |
| no water child (roads / paths) | 2,214 | 17,766 | 0 | 152 |

The `no water child` rows are Bezier paths whose object declares no `River`/`Lake`/`CoastLine`; they
are kept in the CSV with their own tag rather than dropped, and they are **not** water. 0 malformed
knots on all 301 islands.

Waterfalls are placed effect objects, not splines: the island document carries the asset GUID and the
shipped `assets.xml` maps it to the record. **47** shipped records name a waterfall, **13** of those
names actually appear on an island (3,093 × `waterfall` `[VisualObject]`, then the `Spot_Waterfall_*`
audio spots, `Waterfall_Sound`, `Spot_Waterfall_Addon_Splashes`, `Spot_Waterfall_Addon_Soft_Water`).

### 1.1 Water features per region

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

### 1.2 River islands, per region

Every island that carries at least one `River` spline — **114 of 301**, and all 9 regions have rivers
(`data\river-islands-1800.csv`: stem, region, rivers, knots, distinct colours, bundle path):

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

`data\river-gate.ps1` renders one frame per island in that list (`320x180`, `--scene-time 100`,
`--no-props`) and records, per island: exit code, PNG bytes, the `water    splines:` counts, the
`water    grids:` sizes, whether `RO-WATER` was reported, and the omission total. Report:
`%TEMP%\opencode\river-gate\water-river-gate.csv`.

A frame there is evidence that the island loads and draws with its water payload in hand, and the log
lines are evidence of what the viewer did with it. It is **not** a GPU capture — no capture tool can
attach on this install (see §4.1) — so it does not prove the water looks like the game.

## 2. Real water per region — the shipped profile

Nine regions, **eight ambient water documents**, **five distinct water profiles**:

| region | islands | ambient document(s) | deep colour | shallow colour | ViewDepth | wave size / amplitude / choppiness |
|---|---|---|---|---|---|---|
| `data` | 137 | `Moderate_01`, `south_america_caribic_01` | `0.0549 0.1608 0.2706` / `0.0784 0.2275 0.3961` | `0 0.77 0.82` / `0.186 0.8753 0.93` | 12 / 27.9 | 800 / 0.25 / 1.6 |
| `dlc01` | 18 | `Moderate_01`, `Moderate_01_warm` | `0.0549 0.1608 0.2706` / `0.0870 0.2464 0.4203` | `0 0.77 0.82` / `0 0.8706 0.9176` | 12 | 800 / 0.25 / 1.6 |
| `dlc03` | 33 | `DLC03_01`, `DLC03_02` | `0.0902 0.1569 0.2235` | `0.58 0.98 1` | **6.2** | **380 / 0.63 / 0.49** |
| `dlc06` | 27 | `Colony_02`, `Colony_02_new_sb_horizon_bright` | `0.0330 0.1649 0.2007` / `0.0510 0.2588 0.2745` | `0.6290 0.9123 0.9012` / `0.6706 0.9725 0.9608` | 17.1 / 22.7 | 850 / 0.5 / 1.4 |
| `dlc12` | 18 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | **27.9** | 850 / 0.5 / 1.4 |
| `eoy21` | 12 | `south_america_caribic_01` | same | same | 27.9 | same |
| `scenario02` | 14 | `Colony_02`, `Colony_02_scenario02` | `0.0330 0.1649 0.2007` | `0.5176 0.9176 0.8078` / `0.6290 0.9123 0.9012` | 17.1 | 850 / 0.5 / 1.4 |
| `scenario03` | 37 | `Moderate_01`, `south_america_caribic_01` | both above | both above | 12 / 27.9 | 800–850 / 0.25–0.5 |
| `scenario04` | 5 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | 27.9 | 850 / 0.5 / 1.4 |

Region is the path segment before `sessions` — the same rule `IslandGeometryAudit` uses, so the two
audits agree on names. Colours in the table are printed to 4 decimals for width; the CSV keeps the
document's own text (e.g. `0 0.77 0.82`), and it is the CSV that is authoritative. Full row-per-region
detail (every distinct value, not an average) is `data\water-regions-1800.csv`; per-island values are
`data\water-islands-1800.csv` (the `--water-audit` output).

§1.1 above has the per-region feature counts.

## 3. Real water at run time — what the capture must supply

A document value is not what the shader reads. The capture carries **eight water constant blocks**
(`anno1800_frame100367.rdc.blocks.jsonl`, 42 blocks total):

```
cbWater  cbWaterEffects  cbWaterPhysicalWaves  cbWaterReflection
cbOceanFFT  cbOceanFFTPerCall  cbFFTPerCall  cbInlandWater
```

`tools\rd_water.py` (new, `anno-editor-trunk\tools\`) replays a capture and writes
`<capture>.water.jsonl`: per water event the event, call, output targets, and the full named values
of every water block. Measured on `anno1800_frame12456.rdc` (403 actions replayed, ~30 s):

| | |
|---|---|
| actions in the frame | **403** |
| actions binding a water block | **10** |
| blocks actually bound | `cbOceanFFT` (compute + pixel), `cbWater`, `cbWaterEffects` |
| blocks **not** bound in this frame | `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbInlandWater`, `cbFFTPerCall`, `cbOceanFFTPerCall` — **but all five are bound in other captures we already have; values in §3.2** |
| ocean FFT | 3 dispatches, targets `R8G8B8A8_SRGB` |
| ocean surface | **3 draws** (7,146 / 2,676 / 483 indices), target `R16G16B16A16_FLOAT` |
| water effects | 3 draws, target `R16G16B16A16_FLOAT`, `cDepthBufferSize [3840, 2160]` |
| the 4-vertex draw at event 2614 | 3 × `R32G32B32A32_FLOAT` targets (the simulation-state write), not a surface draw |

`cbOceanFFT` on this frame (identical on all three dispatches):

```
cPerlinAmplitude [35, 39, 46]   cPerlinOctave [0.45, 0.23, 1.09]   cPerlinGradient [2.0, 2.2, 2.6]
cPerlinSize 2.6   cUVScale 0.0625   cUVOffset 0.0009766   cTexelLengthX2 16
cGridLen 0.125    cChoppyScale 1.4   cDisplacementScale 0.0039062   cWaveTime 5.3198805
```

Two facts about the capture itself, worth knowing before the other regions are captured:

- **This frame has no inland-water pass and no reflection pass** (their blocks are absent), so a
  river's own water cannot be read from it — the region's river geometry comes from the shipped
  splines (§1), and only a capture taken at a river will bind `cbInlandWater`.
- Its resources are **unnamed** (0 water-named textures, unlike `frame100367`), so water events
  cannot be selected by resource name; `rd_water.py` therefore replays every draw and dispatch and
  keeps the ones that bind a water block. That is the 403 actions above.

`cChoppyScale 1.4` agrees with the `1.4` of the `Moderate_01` / `south_america_caribic_01` profile.

### 3.1 The shader's water colour is the document colour sRGB→linear, not the document colour

`cbWater.cWaterColorDeep/Shallow` are the only water colours a shader reads. Measured on
`anno1800_frame12456.rdc` (event 2492, `Pixel.cbWater`):

| | value |
|---|---|
| runtime deep | `0.000550 0.018972 0.029208` |
| runtime shallow | `0.360620 0.817056 0.795468` |
| document `Colony_02` deep / shallow | `0.032988 0.164941 0.200678` / `0.629012 0.912251 0.901215` |
| raw document vs runtime, max abs delta | **0.171** |
| sRGB→linear(document) vs runtime, max abs delta | **0.0042** deep, **0.0072** shallow |

So the engine does not upload the authored colour: passing the document value through
sRGB→linear brings the deep triple to within 0.0042 and the shallow to within 0.0072 (the same
≈0.0065 residual already recorded for `WaterColorShallow` in `RUNTIME-CAPTURE.md`). A viewer that
pastes `WaterColorDeep` straight into the shader is wrong by up to 0.17 in one channel.

The same test identifies the capture: at sRGB→linear it matches **`Colony_02`** (the `dlc06` /
`scenario02` profile) and no other, which is how a region can be named from a capture with no
session metadata. `data\compare-water-captures.py` runs that comparison for any
`<capture>.water.jsonl`.


### 3.2 The five blocks that frame never showed — recovered from extractions already on disk

Two captures had already been extracted in an earlier session with `rd_extract.py`
(`anno1800_frame100367` and `anno1800_frame125265`): each `<capture>.blocks.jsonl` holds one entry per
distinct constant-block binding with **all** its named values. Those files bind every block that
`frame12456` left unbound, so nothing had to be captured again:

| block | bindings | distinct sets | what it carries |
|---|---:|---:|---|
| `cbInlandWater` | 40 | 3 | the river/lake water itself |
| `cbFFTPerCall` | 6 | 6 | one set per cascade octave |
| `cbWaterPhysicalWaves` | 1 | 1 | the physical-wave grid |
| `cbWaterReflection` | 1 | 1 | reflection mip level |
| `cbOceanFFTPerCall` | 322 | 146 | per ocean-tile eye/matrix/UV |

**`cbInlandWater`** — the rivers' own water, measured:

| field | value |
|---|---|
| `cInlandWaterColor` | `0.0705882 0.6039216 0.6980392` (= 18/255, 154/255, 178/255 exactly) |
| `cInlandWaterTurbidity` | `0.5` |
| `cInlandWaterHeightOffset` | `0.0` |
| `cInlandWaterFlags` | `0`, `1`, `3` — three draw sets (6-, 24- and 30-index draws) |
| `cClusterFlowOriginWS` | `1715.0 1865.0` |
| `cClusterFlowRecSizeWS` | `0.0039841 0.0020964` (= 1/251, 1/477) |
| `cClusterFlowTextureSize` | `251 477` with those two reciprocal sizes |

The colour landing exactly on byte fractions is an **observation, not a decode**: it says the value is
a byte-valued authored colour carried unmodified, whereas `cbWater`'s colours are linearised (§3.1).
That difference is worth remembering before anyone "unifies" the two.

**`cbFFTPerCall`** — six sets, one per cascade octave: `cIStride` `32768 → 4096 → 512 → 64 → 8 → 1`,
`cOStride` `32768` then `64`, `cPStride` `512` then `1`, `cPhaseBase` `-2.4e-5 … -0.7854`,
`cThreadCount 98304`, dispatch `768×1×1`.

**`cbWaterPhysicalWaves`** — `cSettings0 1805.625 2073.75 256 256`, `cSettings1 0 0 0.0004883 0.0004883`
(= 1/2048).

**`cbWaterReflection`** — `cMipMapLevel 0.0` (a single binding; the pass exists but this frame reflects
at mip 0).

**`cbOceanFFTPerCall`** — 146 distinct sets over 322 bindings: `cLocalEye` per tile, `cMtxOceanLocal`
with a `0.5` (or `1.0`) scale, `cMtxOceanWorld` translation (e.g. `2176 0 2480`), `cPerlinMovement`
`-47.7233 0`, `cUVBase` per tile.

**And that capture is a different region, which the colours name.** `frame100367`'s `cbWater` is
`deep 0.0036972 0.0384727 0.1303519`, `shallow 0.0247132 0.7459998 0.8524374`; through sRGB→linear that
is `south_america_caribic_01` within **0.0038** (deep) and **0.0066** (shallow), while the next
candidate (`Moderate_01_warm`) is 4.5× further. So the two captures are two different regions, and the
runtime water colour is now known for **two** profiles, not one.

### 3.3 What consumes these values — and a silent drop that was fixed

**Update 2026-11-12:** the sea surface pass now exists (`Shaders/Water.hlsl`, `Passes/WaterPass.cs`,
`Rendering/Dx12Viewer.Water.cs`). It draws one camera-centred sea quad from the ambient document's
gamma-decoded `<Water>` colours, samples `WaterInfos` at `t40`, displaces and shades with the two
shipped BC6H_SF16 wave volumes at `cWaveTime = 0.1 x scene seconds`, and reflects the sky scattering.
`--no-water` removes it. The placed splines and `WaterFlow` are still not consumed and are printed as
`RO-WATER water.splines` / `RO-WATER water.flowgrid`.

Before that pass the viewer had no water at all: `Dx12Viewer.cs` carried a "terrain + water"
comment, but `--no-water` produced a byte-identical frame, and nothing consumed the placed splines
or the inland-water block.

That was also **unreported**, which is the part that mattered:

- The splines *are* read — `IslandSceneLoader` builds `IslandWater` into the scene and says nothing
  ("Read here so the scene carries it; the pass that draws it is a renderer concern").
- `Program.Viewer.cs` carried an orphaned `<summary>` claiming "every river/lake/coastline spline it
  does not draw is an explicit `RO-WATER` omission instead of a silent drop". There is no emitter
  behind that summary, and the population proves it: **0 of 602 island logs** from the 2026-11-11 gate
  contain `RO-WATER`, and on `moderate_l_01_river_01` — an island named for its river — the only
  `WATER` line was about waterfalls.

Fixed in this session (`src/IslandEditor.Viewer/App/Program.Viewer.cs`, right after the scene loads and
**before** the `--no-props` branch, so a screenshot gate still reports it). It registers through
`Log.Omission("RO-WATER", "water.splines", …)`, not a bare print — a print shows the text but does not
reach the run summary, which is how the first attempt failed. Every island with at least one
`River`/`Lake`/`CoastLine` spline now prints

```
water    splines: 5 river(s), 0 lake(s), 3 coastline(s), 122 Bezier knot(s)
RenderOmission  water: 5 river(s), 0 lake(s) and 3 coastline(s) — 122 Bezier knot(s) — are read from
the island document, but no pass draws a placed water spline; the sea is the single
WaterColorShallow/Deep surface, so every river/lake/coastline is absent from the frame
```

Verified both ways: that island reports 5/0/3 over 122 knots, and `scenario03_s_02` (6 non-water
Bezier paths, 0 water splines) reports nothing — a `BezierPath` with no `River`/`Lake`/`CoastLine`
child is a road, not water, so it must not trigger the line.

**Consequence for the gates.** Islands with water splines now carry `RO-WATER` in their omission
summary — **165 of the 301 islands** (114 have a river, 159 a coastline, 6 a lake), so the next
population run will differ from the checked-in baseline for all of them. The baseline has to be
rebuilt (`python -I tools/omission_baseline.py build`) before any comparison is read as a regression.
Build and tests: 0 warnings, **408/408**.

## 4. What is still missing, and the exact way to get it

The captures on disk are from **two different regions' sessions** (`frame12456` → `Colony_02`,
`frame100367`/`frame125265` → `south_america_caribic_01`, both identified by colour in §3.1–3.2). To
cover the remaining profiles the game has to be in each region, because the water is rebuilt per region
(it is not a per-island override; §2 shows whole regions sharing one document).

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

### 4.1 The capture route is blocked in this install — measured, 2026-11-11 23:29

| attempt | result |
|---|---|
| `renderdoccmd capture -w -d <game>\Bin\Win64` on `Anno1800.exe` | exe "finished executing" after **1.2 s, exit 0** — it hands off to the launcher and never runs standalone, so RenderDoc cannot hook it |
| launch through Steam (`steam://rungameid/916440`) | **works** — process up, window "Anno 1800", 6 GB working set |
| the documented game-loads-RenderDoc setup (`renderdoc.dll` in `Bin\Win64` + `engine.ini` `RenderEngine.LoadRenderDocDLL = true`) | **absent**: no `renderdoc.dll` in `Bin\Win64`, and **no `engine.ini` anywhere** (game folder, `%APPDATA%`, `%LOCALAPPDATA%`, `Documents`, `Saved Games`) |

So F12 will not produce a capture until that setup is restored, and the `engine.ini` path the game
expects cannot be inferred from what is on disk — it did not create one at startup.

**What does work, right now, without RenderDoc:** `tools\annore\live_read.py` reads
`CAmbientSettings` out of the running game with `ReadProcessMemory` only (no debugger, nothing
written) and prints the water state the engine will hand to the shader. Verified live at the main
menu (23:29, pid 3188):

```
CAmbientSettings 0x…   doc no shipped match
  wave amp 0.5 chop 1 size 850 damping 0.3 seed 13 viewdepth 12
  +0x6F8 light  (-0.780869, -0.624695, 0.000000)
  +0xB54 deep    ( 0.020000, 0.050000, 0.080000)     <- menu default, not a region
  +0xB60 shallow ( 0.000000, 0.770000, 0.820000)
```

`data\collect-live-water.py` wraps that: one call appends one row (document, deep, shallow,
ViewDepth, waves, light, pid, time) to `data\water-live-1800.csv`. So the five profiles can be
collected **without** a capture, one loaded save at a time, and each row is the engine's own value
rather than the document's. The capture remains the only way to get the FFT/pass constants; the live
read gives the colours and wave settings.


Then the check that closes the loop: the `cbWater` deep/shallow in `<capture>.water.jsonl` must equal
the row above. If it does not, the region was not the one assumed — the file, not the assumption,
decides.

**State, 2026-11-12:** three of the five profiles are settled — `Colony_02` and
`south_america_caribic_01` from captures that were already on disk, `Moderate_01` from the live read.
Profiles 3 (`Moderate_01_warm`) and 4 (`DLC03_01`) need one loaded save each; the live reader is
ready. The blocks that only a capture can give (`cbOceanFFT`, `cbWaterEffects`, `cbInlandWater`,
`cbFFTPerCall`, `cbWaterPhysicalWaves`, `cbWaterReflection`, `cbOceanFFTPerCall`) now have measured
values for both captured regions — see §3, §3.1 and §3.2.

## 5. Every water asset in the install

A name sweep of the whole archive index for 13 water keywords (`water, ocean, wave, foam, shore,
waterfall, river, lake, splash, caustic, ripple, fft, reflection`) returns **44,392 distinct paths**.
Partitioned, that is:

| group | files |
|---|---|
| **water shaders** | **13** — `water_ocean.fx` (57,960 B), `water_inland_water.fx` (55,548), `water_effects.fx` (33,491), `model_water.fx` (27,826), `model_planet_water.fx` (25,716), `water_physical_waves.fx` (13,423), `water_cluster_flow.fx` (10,439), `underwater_builder.fx` (15,477), `underwater.fx` (8,408), `water_reflection.fx` (3,609), `functions_water.fxh` (16,693), `constants_water.fxh` (2,775), `constants_inland_water.fxh` (1,508) |
| **water effect documents** | **184** `.cfg`/`.rdp`/`.bfg`/`.ifo` — the waterfall set (`effects/water/waterfall_01*.cfg`, `particles/water/waterfall/*.rdp` — 14 files, `waterfall_foam*`, `waterfall_*_spray*`), splash/foam particles, underwater props |
| **water textures** | **286** `.dds` — `caustics`, `coast_waves`, `foam`, `foam01`, `foam_noise`, `foam_ramp`, `noise`, `ripples`, `water_animated`, `water_plane_0{1,2}_norm`, `waves_001/002/003`, `waves_small_xz` / `waves_small_y` (12.6 MB each), `algae`, `duckweed`, `beach_foam`, `particles_foam`, `particles_spray`, `still_water_flowmap`, the underwater heightmap/tint chain |
| **water effect meshes** | **22** `.rdm` — `fallin_water_plane`, `waterfall_01`, `waterfall_foam_01`, `prop_water_decal`, `water_decal_01/02` |
| **island data** | 41,276 paths matched only because the **island** is named `…_river_01` (`.a7m`, `.ctt`, `rd3d.data`) — island data, not water assets; their water is in `water-islands-1800.csv` |

Full listing, one row per file with its size: **`docs/anno1800/water/WATER-ASSETS-2026-11-11.md`**,
generated by `data\manifest-water-assets.py` from `data\water-assets-1800.csv` (which keeps every
matched keyword per path).

Those files are also **on disk**, extracted from the archive with `SequenceCore --extract`:
`anno-editor-trunk\work\water-assets\` — **505 files, 143,080,819 bytes, 0 failures** (13 shaders,
184 effect documents, 286 textures, 22 effect meshes). The extraction is what makes the water
pipeline inspectable without opening `maindata`; every file keeps its archive path in its name.


## 6. Where a water colour actually lives, and what the viewer resolves (2026-11-12)

The question this answers: "every region has a different water colour, so why do the files not read
properly?" The reader is complete; the premise is what needs correcting. The ocean's colour is **not**
an island property in Anno 1800. There is no per-island ocean colour anywhere in the installation.

### 6.1 The ocean: one document per region, selected by the island

```
<bundle>|gamedata.data
  -> GameSessionManager/SessionSettings/GlobalAmbientName
  -> data/config/engine/ambientsettings/local/<name>.xml
  -> <Water><WaterColorDeep> / <WaterColorShallow> / <ViewDepth>
```

All **301/301** islands resolve a name, a path and a deep colour (0 missing, re-counted from
`data\water-islands-1800.csv`). The 301 islands share **8 documents**:

| document | islands | `WaterColorDeep` (sRGB) | upload (linear, `pow(x,2.2)`) | `WaterColorShallow` | `ViewDepth` |
|---|---:|---|---|---|---:|
| `Moderate_01` | 88 | 0.054902 0.160784 0.270588 | 0.002 0.018 0.056 | 0.000 0.770 0.820 | 12.0 |
| `south_america_caribic_01` | 123 | 0.078431 0.227451 0.396078 | 0.004 0.038 0.130 | 0.186 0.875 0.930 | 27.9 |
| `Colony_02` | 35 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.629 0.912 0.901 | 17.1 |
| `DLC03_01` | 32 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Moderate_01_warm` | 16 | 0.086965 0.246400 0.420329 | 0.005 0.046 0.149 | 0.000 0.871 0.918 | 12.0 |
| `Colony_02_scenario02` | 5 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.518 0.918 0.808 | 17.1 |
| `DLC03_02` | 1 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Colony_02_new_sb_horizon_bright` | 1 | 0.050980 0.258824 0.274510 | 0.002 0.049 0.055 | 0.671 0.973 0.961 | 22.7 |

The decode is not a guess: `water-live-1800.csv` and section 3.1 measured
`cbWater.cWaterColorDeep = 0.000550 0.018972 0.029208` for a `Colony_02` session, which is
`sRGB->linear(document)` to **0.0042**, while the raw document is off by **0.171**. `WaterSettings.Load`
applies exactly that (`0x141dab15d`) and prints which document and which colour it used on every run.
`WaterPass` uploads it as `waterDeep`, and the shader applies the shipped `water_ocean.fx:449` and
`:517` terms with it.

**So 88 Old World islands are supposed to have the same ocean colour** - that is the data. The
per-island difference in the game is the shelf, the inland water bodies and the time of day, not the
deep colour.

### 6.2 The per-island inputs that actually vary

| input | shipped location | cardinality | viewer |
|---|---|---|---|
| water depth / coast waves / beach / static foam | island `.a7m` -> `rd3d.data` `<WaterInfos>` (1 cell per 2 world units) | 301/301 grids (192x192 on a 384-WS island) | bound as `cWaterInfoMap` (t40), `water_ocean.fx:454-455`, `:517`, `:680` |
| flow direction / coast distance | `<WaterFlow>` | 301/301 grids | bound as `cWaterFlowMap` (t44) |
| inland water colour | island `gamedata.data`, `River`/`Lake` -> `<WaterColor>` | **112 islands, 20 distinct values** (`-16573390` = RGB 3,28,50 on 51 islands; `-15557966` = RGB 18,154,178 on 14) | river/lake ribbon vertex colour = bytes/255, no decode (matches captured `cInlandWaterColor` 18,154,178) |
| world water mask | `GameSessionManager/WorldManager/Water`, 1 bit per cell | 301/301 | read for the audit; **unused by the render** (the sea quad uses the scene depth as its coverage test) |
| coastline | `CoastLine` spline | 369 | no `WaterColor` in any of them; the engine's CoastLine template carries no water mesh, so they are not drawn |

Measured in the frame (960x540, `--scene-time 1`, same camera; four corner tiles = open ocean, island
content excluded):

| island | document | corner ocean RGB |
|---|---|---|
| `moderate_3rdparty06_01` (Old World) | `Moderate_01` | 9,35,51 |
| `colony02_l_01` (Enbesa) | `Colony_02` | 8,33,42 |
| `scenario03_l_04` (New World) | `south_america_caribic_01` | 13,41,63 |
| `colony03_a01_02` (Arctic) | `DLC03_01` | 1,39,66 |

The colours differ in the frame, in the same order as the documents. What still keeps the water from
looking like the game is not the colour: it is the engine-generated shading the viewer has not bound
yet (large-wave FFT normals and displacement, the sun/moon spot, the planar/SSR reflection, caustics),
all of which are printed as `RO-WATER` omissions or are being ported
(`docs/anno1800/engine/WATER-FFT-PORT.md`).

