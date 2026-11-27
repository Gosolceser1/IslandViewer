# Water — what the engine uses, what we use, what is missing

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

Scope: Anno 1800 (`fx/water_ocean.fx`, 57 KB; `include/constants_water.fxh`; `include/functions_water.fxh`).
Anno 117 differs structurally (deferred, `ZEnable = TRUE`, `PatchInner`/`PatchBoundary`, separate
`ocean_simulation.fx`) and is out of scope here.

## 1. Every place our viewer touches water

| file | role |
|---|---|
| `src/IslandEditor.Viewer/Passes/WaterPass.cs` | the sea quad, the b1 constant block, the water root signature and PSO |
| `src/IslandEditor.Viewer/Shaders/Terrain.hlsl:1180-1380` | `WaterVS` / `WaterPS` / `PSReflect` / `WaterReflectionFilter` |
| `src/IslandEditor.Viewer/Passes/ReflectionPass.cs` | the planar reflection target (terrain only) |
| `src/IslandEditor.Viewer/Environment/Water.cs` | `<Water>` ambient values (colours, `ViewDepth`, `Absorption`, `LightDepth`) |
| `src/IslandEditor.Sequence/IslandWater.cs` | `WaterInfos`, `WaterFlow`, `Water`/`RiverGrid`, Bezier splines, waterfalls |
| `src/IslandEditor.Sequence/IslandWaterAudit.cs` | the population audit (`--water-audit`) |
| `src/IslandEditor.Viewer/App/Program.Viewer.cs:325-363` | the `water` log lines and the `RO-WATER` omissions |
| `src/IslandEditor.Viewer/Environment/AmbientSettings.cs` | wave parameters (`WaveSize/Amplitude/Choppiness/Seed`), read but unused |

Textures our water shader declares — **three**:

```
t40  waterInfoTex     WaterInfos   (depth / waves / beach / foam)
t7   waterDepthTex    scene depth  (seabed reconstruction)
t8   waterReflectTex  planar reflection (terrain only, 1 mip)
```

## 2. Every texture the engine's water samples — twenty

| # | engine input | what it carries | kind | we have? |
|---|---|---|---|---|
| 1 | `cWaterInfoMap` | depth / coast waves / beach-vs-cliff / static foam, per 2 world units | **island data** | **yes** (t40), but only `.r` and `.b` are read |
| 2 | `cUnderwaterHeightMap` | underwater terrain height (`:117`) | island data (CoarseHeightMap) | read for props, not bound to water |
| 3 | `cWaterFoamMap` | foam texture (`:617`) | **shipped** `effects/water/beach_foam_0.dds` | **no** |
| 4 | `cPerlinNoiseTex` | foam/wave noise (`:140`) | shipped noise | **no** |
| 5 | `cNoiseTex2`, 6 `cNoiseTex3D` | detail noise | shipped noise | **no** |
| 7 | `cColorBufferCopy` | scene colour behind the surface (refraction) | runtime copy | **no** (we blend instead) |
| 8 | `cDepthBufferCopy` | scene depth | runtime copy | **yes** (t7) |
| 9 | `cReflectionColorMap` | planar reflection (`:411`) | runtime target | **yes** (t8, terrain only) |
| 10 | `cReflectionDepthMap` | reflection depth for `WATER_COORDINATE_CROPPING` (`:407`) | runtime target | **no** |
| 11 | `cSkyRenderTarget` | sky-only render for reflection (`:365`) | runtime target | **no** (our sky pass exists but is not captured) |
| 12 | `cPropBlurredVisibilityTex` | props occluding the water (`:109`) | runtime target | **no** |
| 13 | `cSmallWaveGradientMap` | small-wave normal gradient (`:248`) | **FFT output** | **no** |
| 14 | `cLargeWaveGradientMap` | large-wave gradient (`:249`) | **FFT output** | **no** |
| 15 | `cSmallWaveDisplacementMapXZ` | small-wave displacement XZ | FFT output | **no** |
| 16 | `cSmallWaveDisplacementMapY` | small-wave displacement Y | FFT output | **no** |
| 17 | `cLargeWaveDisplacementMap` | large-wave displacement | FFT output | **no** |
| 18 | `cWaveHeightsFFT` | the raw FFT height field | FFT output | **no** |
| 19 | `cFFTLargeWavesStaging` | FFT staging buffer | FFT intermediate | **no** |
| 20 | `cPhysicalWavesMap0/1` | authored physical-wave maps (`:319`) | shipped data | **no** |

Ratio: **3 of 20 bound**, and of the 17 missing, **5 are shipped data we could bind today**
(foam, perlin, noise2, noise3d, physical waves map0/1, underwater height) and **12 are runtime
targets or FFT outputs we must generate**.

## 3. Missing passes, not just textures

`water_ocean.fx` runs a compute chain every frame before drawing the surface:

```
InitWaveHeightMap → UpdateWaveSpectrumCS → FftCS1 → FftCS2 → OceanFFTWrapUp
OceanGradients → OceanGradients2 → OceanWaveHeights → OceanWaveHeightsDownsample
OceanWaveHeightsBlur_1 → OceanWareHeightsBlur_2
```

and the surface itself is **geometry**, not a quad: `WaterFFT_TriStrip` / `WaterFFT_TriList` build a
displaced patch grid. We draw one camera-centred quad at `y = 0` and reconstruct everything per pixel.

## 4. What each missing feature looks like, and its source

| feature | engine source | our substitute today |
|---|---|---|
| wave shading (normals) | `cSmallWaveGradientMap`/`cLargeWaveGradientMap` `:248-255`, lerped by depth | flat normal `(0,1,0)` |
| wave displacement | FFT displacement maps + patch geometry | none, plane is flat |
| **foam** | `cWaterFoamMap` `:617-640`, gated by `waterInfos.a` + noise | **nothing** |
| **caustics** | `CalculateWaterCausticIntensity` `:509` + `caustics.dds` | **nothing** (printed as `RO-WATER`) |
| refraction | `cColorBufferCopy` + `:521` | colour/transparency lerp against the scene |
| reflection offset | `cReflectionDepthMap` + `:407-411` normal/depth offset | fixed 10-tap offsets, no crop |
| sky reflection | `cSkyRenderTarget` `:365-400` | none (deep colour stands in) |
| props in reflection | `cPropBlurredVisibilityTex` `:109`, prop/model/cloth/particle reflection passes | terrain only (`RO-PARTICLES`) |
| underwater depth | `cUnderwaterHeightMap` `:117-125` | depth-buffer reconstruction |
| algae / polluted water | `algae_*.dds`, `POLLUTED_WATER_*`, `cWaterQuality` | clean water only |
| rain ripples | `ApplyRainRipples` (`RAIN_RIPPLES_ENABLED`, quality > 1) | none |
| physical waves | `cPhysicalWavesMap0/1` `:319` | none |

## 5. Data we already have and never use

- `WaterInfos.g` (coast waves) and `.a` (static foam): sampled into `info`, never read.
- `WaterFlow` grid (flow dir X/Z, distance from coast): parsed, never uploaded.
- 3,125 river/lake/coastline splines with `p/i/o/w/d/u0`: parsed, never drawn.
- `beach_foam_0.dds`, `caustics.dds`, `algae_*`, `algae_norm_*`: shipped, never bound.
- `<Water>` wave parameters (`WaveSize/Amplitude/Choppiness/Seed/WindDamping/WindStrength`): parsed, never used.

## 6. Order of work, cheapest visible gain first

1. **Foam + caustics + wave normals from shipped textures and `WaterInfos`.** No new runtime targets,
   no simulation: bind 4 shipped textures, read `.g`/`.a`, derive the gradient from the noise maps.
   This is where the game's water reads as "wet" and ours reads as paint.
2. **`WaterFlow` + splines.** Rivers and lakes are 3,125 paths already parsed; the inland-water
   effect (`water_inland_water.fx`) is in the corpus.
3. **Reflection depth crop + sky target.** Makes the reflection stick to the surface instead of
   sliding, and gives the horizon a sky instead of a colour.
4. **Props into the reflection pass.** Removes the "reflection stops at the shoreline" tell.
5. **FFT simulation + displaced patch geometry.** The last and largest piece; it converts the surface
   from a shaded plane into actual waves.

Steps 1-2 need no compute pipeline, no new render targets, and use data already loaded. Step 5 is a
subsystem, and it is the only one that requires the engine's `OceanGradients`/`FftCS` chain to be
reproduced — 11 techniques, all present in the corpus.
