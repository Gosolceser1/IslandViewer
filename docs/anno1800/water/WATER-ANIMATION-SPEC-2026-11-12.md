# Water animation — what the engine animates, with what, and the port order

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Scope: the ocean surface, inland water (rivers/lakes/coastlines) and waterfalls.
This is a **port specification**: every term below names the shipped shader line that produces it and
the measured runtime value that drives it. Nothing here is invented, and nothing is implemented yet —
the state at the end of this session is in §0.

## 0. Measured starting state

| claim | evidence |
|---|---|
| the scene clock is single-source and 1× | `Dx12Viewer.cs:164` `Stopwatch _sceneClock`; `:171` `SceneSeconds => _frozenSceneSeconds ?? _sceneClock.Elapsed.TotalSeconds` — no multiplier, no second accumulator |
| a screenshot uses `--scene-time` **exactly** | `Dx12Viewer.Frame.cs:689` `FreezeSceneTime(ScreenshotSceneSeconds ?? 0.0)` |
| **water does not consume the clock at all** | frames at `--scene-time 0`, `1`, `2` on `moderate_l_01_river_01` (`--no-props`) are **byte-identical** (MD5 `C016BDD0E92707767202C9DE08E19A5F`) |
| something in the props path does consume it | same island with props: t=0 `6CFF1206…`, t=1 `1916271A…` — the frames differ |
| the water is one flat plane, no wave geometry | `Terrain.hlsl` `VSMain` transforms `input.position` unchanged; no water-specific VS |
| the island water grids never reach the GPU | `water    grids: WaterInfos 192x192 (4 B/cell), WaterFlow 192x192 (4 B/cell)` printed, then `RO-WATER water.grids` |

So "the water animates" was false at the start of the session. Since 2026-11-12 the sea surface pass\nexists and consumes the clock (§2.1): --scene-time 0 / 1 / 2 now produce three different frames,\nwhile two runs at the same scene time are byte-identical.

## 1. What the engine animates, and with which data

### 1.1 Small-wave displacement (the base ocean motion)

`reference/shaders/1800/data/shaders/fx/water_ocean.fx:870-877` — per vertex, four samples around the
position:

```hlsl
displaceLeft.xz  = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapXZ, cLinearWrapSampler, float3(coordsLeft,  cWaveTime), 0).xy;
displaceLeft.y   = SAMPLETEXTURE3D_LOD(cSmallWaveDisplacementMapY,  cLinearWrapSampler, float3(coordsLeft,  cWaveTime), 0).x;
```

The two volumes are shipped and measured:

| file | dimensions | format | bytes | meaning |
|---|---|---|---|---|
| `data/graphics/effects/water/waves_small_xz.dds` | **512 × 512 × 48**, 1 mip | **BC6H_SF16** (header `dxgiFormat` 96; 16 B per 4×4 block = 1 B/texel, which is why the byte count matches an 8-bit volume) | 12,583,060 | XZ displacement, one slice per frame |
| `data/graphics/effects/water/waves_small_y.dds` | **512 × 512 × 48**, 1 mip | **BC6H_SF16** | 12,583,060 | Y displacement |

**48 time slices**, selected by the Z coordinate — and the Z coordinate is `cWaveTime`, measured in
`cbOceanFFT` at **5.3198805** (`frame12456`) and **159.0617981** (`frame100367`). Those are seconds, so
the sampler's wrap plus whatever scale `coordsLeft` carries is what turns seconds into a slice.

### 1.2 Small-wave normal / detail (the sparkle)

`water_ocean.fx:248` samples `cSmallWaveGradientMap` at `input.TexCoord`; `:298` samples it again at
`detailTexCoords` with explicit derivatives (`UPSCALED_GRAD`). The 117 source shows the same block
scrolling the detail coordinates by a **3D noise volume** at `cTimer.x * 0.06` / `0.03`
(`water_ocean.fx:272` / `:650` in 1800 also scroll `cNoiseTex3D` by `cTimer.x`), so the normals are
time-dependent even where the heights come from the FFT.

### 1.3 Coast waves and beach waves (the shoreline pulse)

`water_ocean.fx:716-739`, all driven by `cTimer` and by **`waterInfos`** (the island's `WaterInfos`
grid — the one the viewer reads and never binds):

```hlsl
coastWaveNoise1 = … coastWaveNoiseCoords - (int(cTimer.x * 0.3) / 0.3) * 0.4 * cWindDirection …
coastWaveProgress1 = 1.0 - frac(cTimer.x * 0.07)     * 0.95;
beachWaveProgress1 =       frac(cTimer.x * 0.07)     * 0.81;
```

Three coast rings at 0.3 / 0.2 / 0.25 s steps and three beach waves offset by 0.0 / 0.3 / 0.6 in
phase — a fixed, shipped rhythm, not a tunable.

### 1.4 Flow (rivers)

`water_ocean.fx:606`:

```hlsl
flowIntensity = sin(cTimer.x * 0.5) * AbsPow(1.0 - saturate(flowData.b), 3) * (2.0 + waterInfos.b);
```

`flowData` is the island's `WaterFlow` grid; `waterInfos.b` is the beach-vs-cliff channel of
`WaterInfos` (`functions_water.fxh:45-63`). This is the river surface's own animation and it needs the
two grids bound.

### 1.5 Large waves (FFT)

`water_ocean.fx:1019` reads `cWaveHeightsFFT`; the chain that fills it is the ocean FFT
(`docs/anno1800/engine/WATER-FFT-RESOURCES.md`), driven by `cbOceanFFT` (measured: `cWaveTime`,
`cChoppyScale 1.4`, `cGridLen 0.125`, `cDisplacementScale 0.0039062`, `cUVScale 0.0625`,
`cPerlinAmplitude 35 39 46`, `cPerlinOctave 0.45 0.23 1.09`, `cPerlinGradient 2.0 2.2 2.6`).

### 1.6 Inland water (rivers/lakes) — geometry and colour

- The surface: the placed `BezierPath` splines (`River`/`Lake`/`CoastLine`), 536 / 6 / 369 across the
  population, with per-spline `WaterColor` (17 distinct ARGB values; **515 of 536** rivers carry one).
- The colour a shader sees: `cbInlandWater.cInlandWaterColor`, measured
  **`0.0705882 0.6039216 0.6980392`** — byte-identical to the palette entry **RGBA(18,154,178)** carried
  by 165 rivers. So the block's colour is the placed river's own `WaterColor`, unmodified (byte-valued),
  not a document constant.
- Also measured in the same block: turbidity `0.5`, height offset `0.0`, flags `0/1/3`, cluster-flow
  texture **251 × 477** at origin `1715 1865` (reciprocal sizes `1/251`, `1/477`).
- 21 rivers on 11 islands carry **no** `WaterColor`; the engine's fallback for them is not established.

### 1.7 Waterfalls

- **Placement**: 4,765 effect objects on 100 islands (`waterfall [VisualObject]` 3,093, plus
  `Spot_Waterfall_*` audio spots) — collected in `water-splines-1800.csv.waterfalls.csv`.
- **Effect documents**: `data/graphics/effects/water/waterfall_01.cfg` (+ `_01_bttm`, `_02_bttm`,
  `_03_bttm`), `animated/waterfall_01.cfg`, `animated/water_flow_plane.cfg`, and the `.rdp` streams
  under `effects/particles/water/waterfall/` (14 files: falling/middle/top/hit/stream variants).
- **Textures**: `waterfall_diff`, `waterfall_flowmap`, `waterfall_flowmap02`, `waterfall_foam`,
  `waterfall_mask`, `waterplane_mask` — each shipped as a mip chain 0..4 (`_0.dds` 349,700 B down to
  `_4.dds` 1,540 B), i.e. **a flow map scrolled by time**, exactly the shape 1.2 uses.
- **Mesh**: `effects/water/waterfall_01.rdm` (1,748 B), `waterfall_foam_01.rdm` (1,272 B),
  `fallin_water_plane.rdm` (1,039 B).
- **What the viewer does (corrected 2026-11-13): the particle side is implemented, the mesh side is not.**
  Per placement, `WaterfallScene.Load` resolves the GUID through every shipped `assets.xml` to a `.cfg`
  and every emitter to its `.rdp`, applying the placement's `Position`/`Direction`/`Scale` and the
  emitter's `Offset`/`Rotation`/`TransformScale`/`Colour`/`Alpha`/`TimeScale`
  (`Water/WaterfallScene.cs:63-195`). `WaterfallTextures.Build` bakes the engine's five textures per
  distinct `.rdp` (`Water/WaterfallTextures.cs:59-159`): column = frame, row = particle, the
  `(c − start) mod FrameCount` sample, colour and scale zeroed outside the life, and the position
  normalised as **`(world − Center) / Extent`** mapped to 0..1 (`:107-116`), which the vertex shader
  decodes back with `(sample*2 − 1) * Extent + Center` (`Shaders/Waterfall.hlsl:72`, the shipped rule at
  `reference/shaders/1800/data/shaders/include/functions_particle.fxh:601-608`). Rotation is the
  half-angle quaternion of `WaterfallTextures.DecodeRotation` (`:47-56`), stored `q*0.5+0.5` and decoded
  `sample*2 − 1` (`Waterfall.hlsl:74`), i.e. a **quaternion**, not Euler angles
  (`functions_particle.fxh:615-624` → `functions.fxh:298` `RotateWithQuaternion`).
  `Passes/WaterfallPass.cs` binds the five textures at t0..t4, the authored atlas at t5 and the
  per-material `cropUVWH` row at t6 (`:92-123`), and records **one `DrawInstanced(6, ParticleCount)` per
  emitter** with no vertex buffer, the quad built from `SV_VertexID` (`:166-173`,
  `Shaders/Waterfall.hlsl:59-127`). The draw runs in `Rendering/Dx12Viewer.Frame.cs:643-646`, after the
  ocean (`:611`), the river ribbons (`:625`) and the transparent props (`:641`) — the engine's "Particles
  After Transparent" (`docs/anno1800/water/ENGINE-WATERFALLS.md` §6.3). State: standard alpha blend,
  `CullNone`, depth test on, depth write off (`WaterfallPass.cs:64-72`) = `sbParticleAlpha`
  (`particle.fx:1126-1132`). Measured A/B with the diagnostic `ISLAND_NO_WATERFALLS=1`
  (`Dx12Viewer.Waterfalls.cs:28-32`): the pass changes **3,919 pixels** on `colony01_c_01`
  (`ENGINE-WATERFALLS.md:662-667`).
- **Still true gaps in the waterfall draw (2026-11-13), each printed or listed:** the age is
  `frac(SceneSeconds / loop)` with the desync a stable function of the placement, not the engine's spawn
  tick + pointer hash (`Program.Viewer.cs:397-398`, `RO-WATERFALL waterfall.clock`); no soft-particle
  depth fade although `SoftParticlesEnabled 1`, no shadow-map multiply (`ReceiveShadows 1`), no night
  darkening (`DarkenAtNight 1`), no `ColorBoost` and no scattering term (port plan items 13-14,
  `ENGINE-WATERFALLS.md:636-637`); the `Additive` flag is written to `slot[33]` and never read, and the
  PSO is one fixed alpha blend (`WaterfallPass.cs:66`, `Waterfall.hlsl:28`); the born table is uploaded
  and not sampled (`Waterfall.hlsl:35`, so `particle.fx`'s born stagger is replaced by the scene clock);
  an emitter whose `.rdp` path does not contain "waterfall" is skipped without a log line
  (`WaterfallScene.cs:140-143`); a stream whose atlas DDS does not resolve is reported `NF-WATERFALL` and
  not drawn (`Dx12Viewer.Waterfalls.cs:91-98`); `T_Occlusion` is unused (correctly — the engine has no
  consumer either, `ENGINE-WATERFALLS.md:638`); and the **mesh** waterfall (`waterfall_01.rdm`) is still
  drawn by no pass.
  <br>**Superseded text (2026-11-12), kept for the record:** "What the viewer does: nothing — no particle
  pass, no waterfall mesh; reported as `RO-WATER` per island (measured: 21 visual objects on
  `moderate_l_01_river_01`)."
- **Correction (2026-11-12)**: on `moderate_l_01_river_01` the placed waterfall assets resolve to
  `data/graphics/effects/water/waterfall_01.cfg` / `waterfall_01_bttm.cfg` / `waterfall_02_bttm.cfg`,
  and each of those is **particle-only** (`--dump-props`: "config declares no mesh … sections:
  Particles, Sequences"). The mesh waterfall (`animated/waterfall_01.cfg`, `cWaterFlowTex` +
  `cFlowSpeed 0.25` + `waterfall_01.rdm`) is a different asset family and is not what these
  placements use. So a mesh pass would not draw these islands' waterfalls; only a `.rdp` particle
  system would, and its semantics are not recovered.
  (**Corrected 2026-11-13:** the `.rdp` semantics *are* recovered — `docs/anno1800/water/ENGINE-WATERFALLS.md`
  §3-§6 from `FUN_141edac80`/`FUN_141edb0f0` and the shipped `particle.fx`/`functions_particle.fxh` — and
  the pass is implemented; see the two bullets above. The mesh conclusion stands.)

## 2. Port order (each step is separately verifiable)

| # | step | evidence it is right | acceptance |
|---|---|---|---|
| 1 | `cTimer` in the water constant block, fed by `SceneSeconds` at 1× | clock is single-source (§0) | a unit test asserting `SceneSeconds` advances by the wall delta; no frame change yet |
| 2 | upload the two 512×512×48 volumes and bind them | §1.1 formats | both textures bound and printed |
| 3 | water VS displacement per `water_ocean.fx:870-877` | §1.1 | frame at t=0 vs t=1 **differs**, and t=0 vs t=0 is identical |
| 4 | gradient/detail normals per `:248`, `:298` + noise scroll `:272`, `:650` | §1.2 | ditto, and the normal channel changes without height change |
| 5 | bind `WaterInfos`/`WaterFlow` and port coast/beach waves `:716-739` + flow `:606` | §1.3, §1.4 | shoreline band animates; river flow band animates |
| 6 | the ocean FFT chain | `WATER-FFT-RESOURCES.md` | `cWaveHeightsFFT` matches a reference capture's FFT target |
| 7 | river ribbons from the 536 splines (tessellated Bezier, per-spline `WaterColor`) | §1.6 | river visible on `moderate_l_01_river_01`, colour equals the spline palette entry |
| 8 | waterfall mesh + flow-map scroll | §1.7 | a fall draws on an island that places one |
| 9 | `.rdp` particle pass | §1.7 | spray/foam streams draw — **done 2026-11-13** (`Passes/WaterfallPass.cs`, `Shaders/Waterfall.hlsl`; A/B 3,919 px on `colony01_c_01`, `ENGINE-WATERFALLS.md:662-667`) |

Steps 1–3 are the first increment: they make the sea move, and they are the only ones that need no
new shader logic beyond the displacement sample.

## 2.1 Implemented 2026-11-12 (first increment)

`Shaders/Water.hlsl` + `Passes/WaterPass.cs` + `Rendering/Dx12Viewer.Water.cs` now draw a sea surface
for every island (`--no-water` removes it).

| term | shipped line | input | state |
|---|---|---|---|
| river ribbon geometry | engine mesh rule recovered from a GPU capture (24 rivers / 376 vertices, error ≤ 0.39 mm): two vertices per knot at `p ± (w/2)·perp`, `perp` = left-hand perpendicular of the normalised bisector of the unit XZ directions, `y = p.y` | `BezierCurve` knots `p` / `w`; per-object `WaterColor` (`0xAARRGGBB`) | **implemented** (`Water/RiverMesh.cs`), rivers only |
| river colour | `water_inland_water.fx:904` (`baseWaterColor = cInlandWaterColor`), `:907` (`* max(cDayNight.x, 0.025)`) | object `WaterColor` bytes / 255, no sRGB decode (matches the captured `cInlandWaterColor`) | **implemented** |
| river wave normal | `:659` `GetFFTWavesTexCoords(positionWS * 2)` → the same small-wave volume | shipped volume, `cWaveTime` | **implemented** with the footprint filter |
| river shore blend | ocean `:680` formula on the river's own surface height | scene depth, `WaterInfos` | **implemented** |
| river flow / foam / directional waves / slow water / refraction | `:606-720`, `:904-965` | `cInlandWaterClusterFlowTex`, `cWaterFlowMap`, `cColorBufferCopy` | **omitted**, printed (`RO-WATER water.river.flow` / `water.river.refraction`) |
| lakes / coastlines | the engine's lake rule is not recovered (no capture shows a lake) | `Lake`/`CoastLine` splines | **lakes implemented** as the knot polygon filled from its centroid (`water.lake.rule` marks it INFERRED); coastlines stay omitted (gameplay shoreline paths) |
| small-wave height and XZ displacement | `functions_water.fxh:85-102`, `water_ocean.fx:870-877` | `waves_small_xz/y.dds`, `cUVScale` 0.0625 / `cUVOffset` 0.0009766 / `cDisplacementScale` 0.0039062 (measured `cbOceanFFT`), `cWaveTime = 0.1 * SceneSeconds` (clock update at `0x141daa5da..0x141daa5ef`, in the code at `0x141daa5b0` — water-renderer vtable slot 9, no `.pdata` record) | **implemented** |
| wave normal | `water_ocean.fx:877-885` (`csOceanGradients`) evaluated per pixel | same volume, `cTexelLengthX2` 16 | **implemented**, with a footprint filter (see below) |
| base colour, night factor | `water_ocean.fx:245`, `:443`, `:449-450` | ambient `<WaterColorDeep>` `pow(x,2.2)` (`0x141dab15d`), `cDayNight.x` from b0 | **implemented** |
| shallow/deep depth ranges | `:454-455`, `:495-504`, `:517` | island `WaterInfos.r` (`cWaterInfoMap`, t40), `<ViewDepth>`, `<LightDepth>`, `<Absorption>` | **implemented** |
| shore transparency + blend to the scene | `:675-690`, `:689` | scene depth t7, dual-source blend | **implemented** |
| sky reflection | `:366-371`, `:528` | scattering registers (packed into b1), reflected view | **implemented** as the scattering function `sky.fx:46-55` along the reflected view, sun disc excluded (the engine's cube is sampled at LOD `roughness*4`) |
| sun spot | `:667-673` | — | **omitted**, printed: `pow(.,350)`/`pow(.,4000)` need the mip-filtered `cSmallWaveGradientMap`; against the raw volume they become single-pixel fireflies |
| large waves / FFT heights | `:1019`, `:963-1027` | engine-generated targets | **omitted** (class 9) |
| foam, coast/beach waves, flow | `:596-660`, `:711-747` | `cWaterFoamMap`, `cWaterFlowMap`, `WaterInfos.a` | **painted foam implemented** (fine sample, flow drift, `cNoiseTex3D` bubbles, `GetWaterFakeLightingColor`); the FFT/physical foam terms are 0 because those maps are engine-generated, and the particle beach foam is a separate pass |

**Lake surface and `WaterColor` (2026-11-12):** a lake knot carries no per-knot width, so the river
strip cannot build it; the surface is the closed knot polygon filled from its centroid, at the knots'
own `y` (INFERRED — no capture shows a lake, printed as `RO-WATER water.lake.rule`). This also exposed
a reader bug: `WaterColor` ships both as a decimal value (`-16573390`) and as **unprefixed hex**
(`321C03FF`); the decimal-only parser dropped the hex form, which is exactly the two
`scenario03_3rdparty04_01` / `colony01_3rdparty04_01` lakes. Both forms now parse
(`IslandWater.ParseWaterColor`), and those two islands draw their lake (4 rivers + 1 lake each).
The other four lake islands ship a lake with no `WaterColor`; the engine's fallback is still not
recovered, so they stay `NF-WATER-RIVER` rather than a guessed colour. Lake-island gate:
6/6 exit 0 (`%TEMP%\opencode\lake-gate\lake-gate.csv`).

**Correction to §1.1**: the two volumes are **BC6H_SF16**, not R8. The file is 12,583,060 B because
BC6H stores 16 B per 4×4 block = 1 B/texel, the same total as an 8-bit volume; DirectXTex reads them
as `512x512x48 BC6H_SF16 3D`, and the decoded slice ranges ±23 with a high-frequency pattern. The
pass uploads them as `BC6H_SF16` `Texture3D` and samples `float4`.

**Filtering the normal:** the engine reads `cSmallWaveGradientMap`, a mip-mapped 2D target, so its
normal is filtered to the pixel footprint. The volume ships one mip, so `WaveNormal` averages the
height over the footprint from `ddx/ddy` (3×3 box) before the central difference. This is a viewer
rule that changes resolution, not the wave content; without it every wave slope that catches the sun
is a single-pixel highlight.

**Foam and flow (2026-11-12):** cWaterFoamMap is data/graphics/effects/water/foam01_0.dds (BC7, 10 mips), cWaterFlowMap is the island's WaterFlow grid and cNoiseTex3D is data/graphics/effects/noise/noise_3d.dds (64^3 R8, level 0). The painted-foam term of water_ocean.fx:650-658 runs against them, gated by WaterInfos.a (3,123 of 36,864 cells on `moderate_l_01_river_01`). The visible white surf in the game is the water_effects.fx particle pass, which is not implemented.

**Detail fade:** the small-wave normal is faded to flat with distance using the shipped detailNormalFac = 1 - saturate(d / 96) (:286-291), because the engine's base normal comes from the large-wave gradient map (engine-generated) and the volume otherwise tiles every 16 world units.

**River mesh evidence:** the ribbon rule (`p ± (w/2)·perp`, `y = p.y`, colour = `WaterColor`/255) is
not inferred here — it is the rule recovered from a GPU capture of `colony01_c_01` (24 rivers, 376
vertices, position error ≤ 0.39 mm), recorded in `anno-editor-trunk/work/AUDIT-INLAND-WATER.md` §2.
`tests/IslandEditor.Tests/RiverMeshTests.cs` pins the arithmetic the viewer performs.

**Population gate (water pass, 2026-11-12):** all 301 islands rendered headless with the sea + river
passes and no props: **301/301 exit 0, 0 failed, 301 reported `water    pass:` (0 islands without
water)** — `docs/anno1800/water/data/gate-2026-11-12-water-301.txt`. A second full run is in progress
for the water-shadow change (`psShadow2Obj` now samples `RT_SHADOW_DEPTH`; the `d3d12:654` descriptor
copy was also fixed).

## 3. What must not happen

- **No invented wave formula.** If a term cannot be traced to a shipped shader line and a measured
  constant, it does not go in; the surface stays static and the omission is printed instead.
- **No "it looks like waves" acceptance.** The acceptance test is a frame diff between two scene
  times plus the bound-resource log, not a screenshot a human likes.
- **No silent substitution** of `waves_small_*` with a 2D approximation: the volumes are 48 slices,
  and using one slice would be a different animation.

## 4. The per-frame sea strobe: the constant-buffer slot was written at one stride and bound at another

Symptom (live window, 2026-11-12): the whole sea alternates between its normal blue and a pale/clear
surface; two captures seconds apart show the two states. Headless `--screenshot` runs never showed it,
because a screenshot renders one frame and therefore only ever uses frame slot 0.

Cause (measured): `WaterPass.WriteConstants` mapped and sliced the water constants with
`ConstantFloats = 120` floats per frame (bytes 0 / 480 / 960), while `Draw` bound the same buffer with
`FrameSlotBytes = 512` per frame (offsets 0 / 512 / 1024). With three frames in flight, frames 1 and 2
read a 32-byte-shifted `waterInvViewProj`, `waterDeep`, `waterParams`, ... and uninitialised bytes past
the written region, which changes the surface's colour/weights on those frames: a 2-of-3-frame strobe.

Fix: the write stride is now `FrameSlotBytes / sizeof(float)` (128 floats), the same slot the draw
binds; `ConstantFloats` (120) is only the used length inside the 512-byte slot.

Evidence after the fix (windowed, `--debug-device`, 36 s, ~1000 frames, `moderate_l_01` 960x540):
`d3d12` errors 2, both the pre-existing `NOT FOUND` lines (`flower_earth_diff.psd`, 12 Plant meshes
without a `.fxo`); the alignment flood below is 0.

## 5. The 21,370 root-CBV alignment errors (same run, separate defect)

`d3d12:710 SetGraphicsRootConstantBufferView: Pointer ... is incorrectly aligned` was logged 21,370
times in 40 s of live rendering (all pointers ≡ 80 mod 256; 256 bytes apart). The per-frame shipped
plant block `instances*64 + instances*256 + 32784` is bound as a root CBV per draw, and 32784 is not a
multiple of 256, so every frame > 0 was misaligned (a one-instance batch gives exactly 80). The frame
stride is now `AlignRootCbv(...)`, a multiple of 256. `_shippedFrameBytes` (3072) and the
`+2816` per-context block were already aligned.

This also matters for validation discipline: with the D3D12 debug layer on, these are hard ERRORs;
the API reads the descriptor with undefined results, which is a second source of per-frame
vegetation/water flicker.


## 6. The surf step (`csPhysicalWaves`), implemented 2026-11-12

`Shaders/PhysicalWaves.hlsl` + `Passes/PhysicalWavesPass.cs` run the shipped surf simulation once per
frame between the opaque depth pass and the ocean draws, and `Shaders/Water.hlsl` consumes its three
targets. It is a line-for-line port of `data/shaders/fx/water_physical_waves.fx`, not the shipped
bytecode, so every expression cites its shipped line.

| fact | value | source |
|---|---|---|
| targets | two 2048x2048 `R16G16B16A16_FLOAT` state maps (ping-pong) + one normals map | captures `anno1800_frame100367` / `frame125265` (RT 525/526/527) |
| dispatch | `Dispatch(256, 256, 1)`, `[numthreads(8,8,1)]` | capture event 9801 |
| `cSettings0` | origin + (256, 256) m; origin = eye + forward x 128 m snapped to 0.125 m | event 9801: (1805.625, 2073.75, 256, 256), 2.4 m from that rule |
| `cSettings1` | (texel offset u, v, 1/2048, 1/2048) | event 9801: (0, 0, 0.0004883, 0.0004883) |
| ocean read | `cPhysicalWaves` = (origin, 1/256); `uv = (worldXZ - origin) / 256` | `cbPerFrame` of event 18847 |
| state layout | .x height, .y previous height, .z FFT foam, .w physical foam | `water_physical_waves.fx:85-107` |
| normals layout | .xy Sobel slope, .zw choppy offset | `:112-120` |
| world scroll | `cSettings1.xy` is the per-step texel delta, read at `dtID + offset` | `:52` |
| inputs | `WaterInfos` t40, small-wave volumes t41/t42, flow t44, FFT displacement t48, gradient maps t49/t50, `noise01_0.dds` t52, coarse height t53, scene depth t7 | `:57-171`, `:225-243` |

Ocean-side terms now live in `Water.hlsl`: the physical height `|h|^0.8 x 0.35` and the choppy offset
displace the shaded point (`:167-180`, viewer rule: the quad is at y = 0), the surf height drives the
turbulence roughness (`:317-327`), the Sobel normal is combined as `normalize(normal * 2 + physical)`
(`:318-326`), the crest and physical foam join `isThereFoam` (`:589-593`, `:629-641`) and the
double-refracted crest glow is a port of `:534-578`.

**Verification.** `ISLAND_WATER_SURF_READBACK=1` copies both targets to one 64 MiB readback buffer and
prints, after the frame's fence, on `moderate_l_01` at `--scene-time 100 --warmup 60`:
state `.x` min -0.000001 max 1 (clamped) non-zero 534,882/4,194,304 (12.8 %), `.y` 12.6 %, `.z` max
15.02 16.5 %, `.w` max 1 7.9 %, normals -1.2285..1.2148 13.0 %. One step from rest gives `.x` 3.6 % and
zero normals (the Sobel reads the previous, still-zero map), which is the expected first-step
behaviour. `ISLAND_NO_WATER_SURF=1` is the A/B arm: at `--pitch 0.10 --distance 190 --warmup 60` the
two frames differ in 0.65 % of pixels (max channel delta 68), all in the water band
(`tools/rdc/png_diff.py`).

**What is still not modelled**, printed as `RO-WATER-SURF`:

- `cPropBlurredVisibilityTex` is NOT FOUND (no writer in any capture), so waves spawn under coastal
  buildings and props.
- `cSettings0`'s builder is not in the decompiled set; the 128 m placement is the measured fit.
- `cTerrainSize.zw` and `cWaterInfoCoord` are session-wide in the game (1/2368) and per-island in the
  viewer; the sampling rules are identical, the extents are not (`docs/audit/CAPTURE-CROSSREF-1800.md` §4).

**Magnitude against the capture.** The captured surf map in `frame100367` is almost flat
(|height| <= 3e-4) because that frame's 256 m window sat over open water; it bounds the calm case only.
The viewer's state saturates at the shipped clamp (+-1) where coast waves are injected, which is the
shipped behaviour (`:248`), not a divergence check: no captured frame shows the same coast, so the
visual amplitude is **not** compared against the game.

## 7. Next increment, with the inputs already measured

The captures give every constant the next three terms need (`docs/audit/CAPTURE-CROSSREF-1800.md`),
so each is a port rather than a guess.

1. **River flow field + `psRiver` terms** (`water_inland_water.fx:606-720`, `:904-965`).
   Measured: `cClusterFlowOriginWS` (1715, 1865), `cClusterFlowTextureSize` (251, 477) at
   **1 texel per world unit** (`recSize = 1/size`), `cInlandWaterTurbidity` 0.5,
   `cInlandWaterColor` `0x12,0x9A,0xB2`, `cInlandWaterFlags` 0.
   `MAX_RIVER_FLOW_SPEED` 8.0 (`0x145207e0c`). The build order is `vsClusterFlow` +
   `psClusterFlow` (one quad per river cluster, the union of the `w`-wide squares) then
   `csDilateFlow`; the trunk's measured match is 12,176/12,420 texels. The viewer already has the
   ribbons and the per-object `WaterColor`/`Turbidity`/`RenderFlags`, so this is a CPU flow-map build
   plus the shader terms.
2. ~~**Caustics**~~ — done in §8 together with the refraction colour and absorption it needs.
3. **Planar reflection** (`water_reflection.fx`). Measured: `cScreenReflectEnabled` 1,
   `cScreenReflectResFactor` 0.5, `cbWaterReflection` `cMipMapLevel` 0 (three mips, cropped to water).
   This is the largest remaining look change for a low camera; the plan is
   `docs/anno1800/water/WATER-REFLECTION-PLAN.md`.

## 9. The river flow field and `psRiver`, implemented 2026-11-12

| piece | shipped | viewer |
|---|---|---|
| cluster flow map | `water_cluster_flow.fx` (`vsClusterFlow` + `psClusterFlow`, then `csDilateFlow`) | `Water/RiverFlowMap.cs` builds it on the CPU: one RGBA8 texel per world unit, `xy = dir*0.5+0.5`, `z = h/8`, `w = speed/8`, `MAX_RIVER_FLOW_SPEED` 8.0 (`0x145207e0c`), cluster bounds = union of the w-wide squares; five texels of capture 100367's dump match **to the byte** |
| binding | `cInlandWaterClusterFlowTex` | t58, plus `cClusterFlowOriginWS` / `RecSizeWS` / `TextureSize` in the water block (floats 128..134) |
| flow sample | `:77-127` 2x2 texel fetch with bilinear weights | `RiverFlow` / `RiverFlowDirection`, ported |
| directional waves | `:132-207` `GetWaveTexCoord` + `GetDirectionalWaves` (rotate into the flow, scroll by speed, twist, slow-water) | ported; the river normal now scrolls along the current instead of being a static sheet |
| slow water | `:47-57` | `RiverSlowWaterFactor`, damps the normal and flattens the absorption darkening |
| foam | `:689-704`, `:855-880` (control-point foam gated by the painted mask, three channels, border boost) | ported, sampled through `GetDirectionalWaves` at 0.6 speed |
| turbidity | object `<Turbidity>` (`cInlandWaterTurbidity`) | per-vertex (`RiverVertex.Turbidity`); 263 shipped rivers lack it and the count is printed `NF-WATER-RIVER` |
| refraction/absorption | `:883-985` on `cColorBufferCopy`, then `lerp((refraction+caustics)*absorption, waterColor, saturate(pow(viewDepth,0.08)*turbidity))` | ported on the shared t57 copy; caustics stay 0 because the shipped river caustics are commented out (`[Frank] Disabled river caustics`) |
| start/end fade | `:630-638` `IWF_BLEND_AT_START/END` | per-vertex fade from the object's `<RenderFlags>` (absent = 3, the captured mapping) |
| opacity | `:1030-1036` `saturate((y - scene.y) * 8 * turbidity)` | ported, scaled by the fade |

**Measured on `colony01_c_01`** (the captured island): the map is **605x477 at origin (115, 265)** — the
origin and the 477 rows match the capture exactly; the width is larger because the viewer unions all
47 rivers into one map where the engine builds one map per connected cluster (INFERRED, printed).
Coverage 18,561 texels. **Limitation, printed:** only 215 of 816 ribbon vertices have the river above
the *coarse* ground (`water_cluster_flow.fx:150-153`), because the island's `CoarseHeightMap` is a 2 m
grid that does not resolve a narrow channel; the engine samples a session BC5 height texture. The other
vertices therefore store h <= 0 (no direction, no speed), which is the shipped rule for dry ground
inside a ribbon rather than a guess.

**Not verified:** a frame diff of the *animation* (a still cannot show scrolling flow), and the capture
comparison for the map's other 251x477 texels (the dump is not in this repository).

Not next (no evidence exists to port): waterfalls (`waterfall_*.cfg` / `.rdp` particle streams are not
in any capture and the trunk has only the sound spots), `water_effects.fx` splashes, `underwater.fx`,
and `cPropBlurredVisibilityTex` (`NOT FOUND`, no writer).

**Correction 2026-11-13:** the waterfall item in the sentence above is superseded for the **particle**
half — the `.rdp` replay was recovered from the exe and the shipped `particle.fx` (not from a capture),
and is implemented (§1.7, `ENGINE-WATERFALLS.md` §3-§6). The capture statement itself stands: no capture
in this repository shows a waterfall. `water_effects.fx` splashes, `underwater.fx` and
`cPropBlurredVisibilityTex` remain not next.

## 8. Refraction colour, absorption and caustics, implemented 2026-11-12

The surface used to omit the refracted scene entirely: it multiplied its own deep colour by
`refractionLerp` and left the seabed out, so shallow water read as one flat coloured sheet. The shipped
shader lerps *from the refracted colour* to the water colour (`water_ocean.fx:505-521`), and that needs
`cColorBufferCopy`.

| piece | shipped | viewer |
|---|---|---|
| `cColorBufferCopy` | a colour copy of the opaque scene before the water (its own "Copy Default" pass, `INVENTORY-1800` pass 43) | `_sceneColorCopy` (R16G16B16A16_FLOAT, client size), resolved from the MSAA target or copied from the scene target each frame in `Dx12Viewer.Water.cs CopySceneColourForWater`, bound at t57 |
| refraction offset | `:479-487`: `positionTS + normal.xz * reflectionOffsetFactor * 0.4 * saturate(water.y - scene.y)`, with a fallback when the shifted sample is in front of the water | ported; the fallback compares against this pixel's depth (the equivalent of the shipped `refractionDepth < PositionPS.z`) |
| absorption | `:517`: `pow(1 - lightDepth, max(0.01, 2 - shallow*2) * <Absorption>)` | ported (was computed but unused) |
| caustics | `:509-513` + `functions_water.fxh:104-167` | `Shaders/WaterCaustics.hlsl`, spliced into the water source at compile time (DXC gets one string, so `#include` cannot resolve); `AssemblyDiff`-identical to the shipped function (CAUSTICS-PORT.md) |
| strength | `cCausticsIntensity` = region `<CausticsIntensity>` | now read by `AmbientWater`/`WaterPlane` and uploaded as `waterPhysFlags.z`: 1.0 Moderate, 0.5 New World/Cape, 0.15 Arctic |
| composition | `waterColor = lerp(refractionColor*absorption + caustics, waterColor, refractionLerp)` then `lerp(·, reflection, fresnel*(0.6+0.4*shadow))` | same order; the shore blend's weight is now exactly `1 - transparency` because the bed is inside the water colour instead of being faked by an absorption term |

**Verification.** `WaterPS`, `WaterVS` and `RiverPS` compile with `dxc -WX`, both with and without the
MSAA substitutions. The frame at `--pitch 0.10 --distance 190` now shows the sandy seabed through
turquoise water with the sun's dapple on it, where the same frame before showed a flat blue sheet.

**Caustics magnitude, measured.** `ISLAND_WATER_CAUSTIC_VIEW=1` writes `CausticIntensity` as grey: on
that frame the water region reads mean 0.04 (linear) with peak 0.6 and p95 0.08 — sparse highlights,
not a network. `ISLAND_NO_WATER_CAUSTICS=1` (diagnostic) turns the term off; the A/B changes the water
region's mean by 0.02-0.06 of 255. The reason is in the shipped formula: its 3x3 taps are 0.25 m apart
(`k * m`), which is sub-pixel at 190 m, so the pow-600 lobes either all hit a pixel or none do. The
caustics are a near-field highlight; no viewer constant was changed to make them bigger. **Not
verified:** a close-in camera over the shelf against the game's own frame.
