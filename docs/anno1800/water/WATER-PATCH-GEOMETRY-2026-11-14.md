# Ocean wave geometry — vsWaterFFT ported into the patch vertex stage

Game: 1800 · Topic: water · Status: current
Last verified: 2026-11-14 (rendered, frame-diffed)
Supersedes: the `RenderOmission RO-WATER-PATCH water.patch.displacement` note in
`docs/anno1800/water/OCEAN.md` §5.5.4 · Superseded by: —

## 1. The defect this closes

The sea was a **flat mesh shaded as if it had waves**. `Water.hlsl`'s `WaterPS` reconstructed the
shaded point per pixel from the scene depth and the eye ray and added the FFT displacement to that
point (`Water.hlsl:526-543`, old line numbers), because the patch cascade that `Passes/WaterPass.cs`
draws had no displacement in its vertex stage (`Shaders/WaterPatch.hlsl` was `posLocal * M * VP`
only). Consequence, measured by the agent that built the cascade: patch mesh vs single quad changed
**1 pixel of 921,600**; the horizon band 0 pixels. Tessellation cannot change shading that is done
per pixel, and a crest that exists only in the shading has no silhouette.

## 2. What the shipped vertex stage does (all lines: `data/shaders/fx/water_ocean.fx`)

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

`GetFFTWaveDisplacement` is `include/functions_water.fxh:67-83`: the two shipped small-wave volumes
(`cSmallWaveDisplacementMapXZ` / `_Y`, i.e. `waves_small_xz.dds` / `waves_small_y.dds`, 512x512x48
BC6H_SF16, `GBuffers t41/t42`) and the FFT chain's `cLargeWaveDisplacementMap` (t48), blended by the
wave-depth channel and scaled by `cDisplacementScale` (0.00390625). The small-wave pair is therefore
ported too — it is the `wavesSmall` term of the same function, at the same `cWaveTime` slice.

## 3. The port

* `Shaders/WaterPatch.hlsl` is now `vsWaterFFT`. It is **not** a second copy of the constant blocks:
  `WaterPass.Compile` splices it into `Water.hlsl` at `// @@WATER_PATCH_VS@@`, so the vertex stage and
  `WaterPS` compile as one translation unit and share b0/b1, t40..t56 and every helper. Only b2 (the
  per-patch `cMtxOceanLocal * cMtxOceanWorld`) is declared there.
* `WaterPS` takes a `WaterSurface` input (`SV_Position`, `posWS` displaced, `posWS2` undisplaced) and
  reads them as `psWaterFFT` reads `input.PositionPS` / `input.PosWS` / `input.PosWS2`
  (`water_ocean.fx:88, :190-191`).
* **Removed:** the per-pixel displacement (`GetFFTWaveDisplacement` + the perlin lerp + the surf
  height/choppiness offset) from `WaterPS`. Nothing is displaced twice. The wave **normal** stays in
  the pixel stage (`psWaterFFT:248-308`) exactly as shipped — the vertex stage computes no normal.
* **Wave coordinate:** world `xz` at `cUVBase = 0`, as before. The engine uses patch-local `:129` and
  carries the origin only into the perlin sample; at `cUVBase = 0` the two are the same world-anchored
  field (`water.perlin.base`), and world anchoring is what makes two patches sharing an edge displace
  that edge identically. `cLocalEye` is not needed: the patch transform is scale + translation, so
  the eye distance is the same world distance.
* **Depth test:** the pass has no depth attachment (the scene depth is sampled at t7), so `WaterPS`
  runs the test itself. With a displaced surface the flat form `bed.y >= sea level` would hide a crest
  rising in front of a low shoreline, so the test is now
  `length(bed - eye) < length(surfaceWS - eye)` (the opaque surface on the same ray is nearer). The
  1 mm term is a viewer epsilon for the depth reconstruct's quantisation.
* **Reflection / scene depth:** the planar lookup already mirrors the *displaced* point
  (`surfaceWS.x, -max(0, surfaceWS.y), surfaceWS.z`, `:202/:404`), which is the shipped expression, so
  it needed no change — a crest now samples its own reflected point. The scene-depth reads (t7), the
  refraction shift, the dual-source blend and the scattering are unchanged.
* Root signature: the t40..t58 table and the static samplers s0/s1/s4 are `ShaderVisibility.All`
  (the vertex stage samples them). b1 gained `waterTerrain` (dwords 144..147: `cTerrainSize.zw` and
  the t53 bound flag), `ConstantFloats` 144 → 148.

## 4. RenderOmissions (printed by `WaterPass.ReportPatchOmissions`)

| code | what cannot be reproduced |
|---|---|
| `water.patch.visibilityblock` | `cPropBlurredVisibilityTex` (the blurred prop-visibility map, `:107-113`): the viewer has none, so `wavesBlockedByBuildings = 1` — buildings do not damp the waves. |
| `water.patch.underwater` | `cUnderwaterHeightMap` (`:115-126`): no producer in the data the viewer reads, so `WaterInfos.r` is the shipped grid's own value. |

`water.patch.displacement` is **removed**: it is no longer true.

## 5. Measurements (1280x720, `--scene-time 1000`, warm frames, `campaign_moderate_player01_01`)

Binary before = the pre-change build, verified byte-identical to the archived `work/gate-full` build
(`41DE62934A70`). Frames in `work/wave-geo/`.

### Near field — `--target 170,0,380 --distance 28 --pitch 5 --yaw 25`

| pair | changed | mean \|ΔRGB\| (sum of 3 channels) |
|---|---|---|
| patch displacement vs flat quad, same binary (`new-near-quad` → `new-near-1`) | **404,394 / 921,600 (43.88 %)** | **17.30** |
| before → after (`base-near-a1` → `new-near-1`) | 471,009 / 921,600 (51.11 %) | 18.91 |

Rows 0..249 (sky and everything above the sea): **0 px** in both pairs. The geometry arm changes
67.22 % of the water band (rows 250..719) — the crests are visible geometry, not shading.

### Silhouette against the sky — `--target 170,0,300 --distance 60 --pitch 0.3 --yaw 25` (eye ≈ 0.3 m)

| band | changed | mean \|ΔRGB\| |
|---|---|---|
| rows 0..340 (above the waterline) | **0 px** | 0 |
| rows 341..360 (the waterline / crest band) | **8,797 / 25,600 (34.36 %)** | **239.69** |
| rows 341..719 (whole sea) | 431,660 / 485,120 (88.98 %) | 75.92 |

The pixels at the water's upper edge flip between sky and water: a crest now occludes the sky, which
is the silhouette the flat sea could not have.

### Far field — `--target 170,0,380 --distance 420 --pitch 2 --yaw 25`

| band | changed | mean \|ΔRGB\| |
|---|---|---|
| rows 0..320 (sky, and the waterline itself) | **0 px** | 0 |
| rows 321..345 (water within ~25 rows of the horizon) | 1,739 / 32,000 (5.43 %) | 8.48 |
| rows 346..719 | 250,948 / 478,720 (52.42 %) | 9.40 |

The horizon is untouched; the water immediately below it moves by under 3 levels per channel on 5 %
of its pixels (the perlin fade at 420 m is ~0.18 m ≈ 0.1 px). The far water's own shading moves more
because the shaded point is now the mesh's instead of an eye-ray reconstruction — the old code moved
it along the ray with the full per-pixel field.

### Crack at the patch joins

Default view, pixel **(175,572)**: before `(134,147,151)` — a sky-coloured pixel inside the water; after
`(15,41,56)`, matching its neighbours `(176,572)=(16,42,58)` and `(174,572)=(17,43,58)`, which are
**unchanged**, as are `(175,571)` and `(175,573)`. The sub-pixel sky crack is **closed** (the vertices
there are displaced, so the sliver is covered). Nothing around it moved.

### Nothing else moves

`--no-water` renders of the before and after binaries are **byte-identical**
(`E061A6BACAB7` both): terrain, props, vegetation, sky, post and overlay are untouched by this change.
Sky rows in the near, silhouette and far pairs: 0 px (above).

### Determinism (warm pairs, first run after build discarded)

`522F1C84E222` near ×2 · `B8798F99AD90` far ×2 · `9E59E6D1E161` low-angle ×2 ·
`36FD80387034` low-angle flat quad ×2.

## 6. Build

`dotnet build src/IslandEditor.Viewer/IslandEditor.Viewer.csproj -c Debug -o work/wave-geo` —
**0 warnings, 0 errors** (MSB3026 avoided by building to a private output directory; no viewer was
killed).

## 7. What the sea still cannot do

* The wave normal is still a per-pixel gradient of `cSmallWaveGradientMap`/`cLargeWaveGradientMap`,
  not a geometric normal — which is what the shipped pixel stage does, so a crest's *slope* is the
  map's, not the triangle's. Under MSAA and at patch joins the shading normal is therefore smoother
  (or sharper) than the displaced triangle.
* `cPropBlurredVisibilityTex` is missing: waves are not damped under coastal buildings.
* `cUnderwaterHeightMap` is missing: underwater hills do not thin the water.
* The dry-patch cull and the separate no-cull seam technique are still not reproduced (unchanged,
  `water.patch.drycull`, `water.patch.seams`), and the cascade's extent is still the camera far plane
  (`water.patch.extent`).
* The 8 m .. 128 m patch ladder resolves the FFT field to ~6 cm at the eye and ~1 m at 128 m, so wave
  detail shorter than a patch's vertex spacing is still only in the shading, never in the silhouette.
* The omission baseline (`docs/audit/OMISSION-BASELINE-*.json`) needs a rebuild on the next accepted
  all-island run: one code was removed and two added.

## 8. Follow-up defect: rock painted water-coloured (the river pass's depth test)

Reproduced on `colony01_l_06_river_01` at `--target 170,0,380 --distance 28 --pitch 5 --yaw 25`
(1280x720, `--scene-time 100`, `--no-props`): pale cyan angular sheets on the cliff, x 0..260,
y 55..250, plus a band along the shore at y≈230. It predates the displacement work (identical on the
pre-change build) and only the water pass can cause it: `--no-water` removes it and the rock renders
clean.

**Which pass.** With `ISLAND_WATER_SURF_VIEW=1` and `ISLAND_WATER_CAUSTIC_VIEW=1` the ocean pixel
stage replaces its colour with a debug value (the sea turns black/grey) but the sheets stay
**byte-identical** — `(120,80)=(99,126,135)` and `(30,200)=(133,166,184)` in both. They are therefore
`RiverPS`, not `WaterPS`. The island's ribbon bounds (printed by `WaterPass.LoadRivers`) are
`y -0.32..20.08` at 140..270 m from the camera, i.e. rows ≈55..250 on screen: exactly where the
sheets are.

**Cause.** The river PSO has no depth attachment (the scene depth is sampled at t7) and its only
visibility test was a HEIGHT comparison:

```hlsl
if (depth < 1.0f && bed.y > input.world.y) discard;   // rejected a ceiling, not a slope
```

`bed` is the opaque surface reconstructed from the scene depth at that pixel. On a slope, the rock a
fragment is *behind* can be LOWER than the ribbon; the test then keeps the fragment and the ribbon
chord paints the rock. `Water/RiverMesh.cs` draws straight chords between the shipped knots (no
Bezier subdivision), so a river dropping down a mountain is a near-horizontal sheet cutting through
the rock — the pale, sky-reflecting sheets in the frame.

**Fix.** The shipped `water_inland_water.fx` draws the ribbon in the transparent pass with the depth
buffer bound, so its rejection is the hardware depth test. This pass samples the depth instead, so
the same test runs in the shader — the fragment is hidden when the opaque surface on its ray is
nearer:

```hlsl
if (depth < 1.0f && length(bed.xyz - cameraPosition) < length(input.world - cameraPosition) - 1e-3f) discard;
```

**Measurements (repro frame).** The patch region x 0..260, y 55..250: **4,759 px changed,
mean |ΔRGB| 271.98** (summed channels) — pale cyan → rock/vegetation, e.g.
`(120,80) 99,126,135 → 44,58,38`, `(30,200) 133,166,184 → 101,84,68`. The shore band x 0..400,
y 220..245: **1,962 px, mean 265.49**. Rows 0..54 (the ridge): **0 px**. Whole frame:
7,576 px (0.822 %), bbox y 65..593. Warm frames identical (`430FBF4CC092` ×2).

**Not over-fixed.** An overhead view of the river (`--target 140,6,200 --distance 120 --pitch 55`)
differs by **3 px of 921,600** before/after: the river in its channel is still drawn, only the
fragments that were behind rock are gone.

**Displacement re-confirmed after this fix** (same camera, `campaign_moderate_player01_01`):
near field quad-vs-patch **404,394 px (43.880 %), mean 17.30, rows 250..719, 0 px above 250** — the
same numbers as before the fix; far field quad-vs-patch **0 px above row 320**, changes start at row
326 (27.788 %, mean 9.54). `--no-water` before/after remains **byte-identical** (`E061A6BACAB7`).

**Still wrong at the shoreline.** The ribbon is a flat chord between knots (`RiverMesh.cs`, not owned
here): where a river drops steeply the chord still cuts the rock and is *genuinely in front* of it, so
a depth test cannot remove it — a view looking up at such a chord can still show a straight sliver of
river water in the air. Subdividing the shipped Bezier knots is the remaining work for that, and it
belongs to `Water/RiverMesh.cs`.

