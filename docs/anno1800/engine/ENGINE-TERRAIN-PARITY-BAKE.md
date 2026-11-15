# Engine terrain parity — bake side

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-11 (mtime)
Supersedes: -        Superseded by: -

Status: **the per-pixel material path.** The code is in `src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs`
(`PSMain`) plus `TerrainMaterialColors.cs` for the decoded per-material surfaces and the CPU
vertex-colour fallback. The runtime-side parity (tangent-space normal, height bump) remains **recipes**
in `ENGINE-TERRAIN-PARITY-RUNTIME.md` R3–R4. Shipped sources are the 156 extracted `.fx`/`.fxh` files
(`%TEMP%\opencode\shaders-src\data\shaders\`, method in `SHADER-SOURCE-MAP.md` §0).

## 1. What the surface does, and the shipped rule it follows

| step | shipped citation | code |
|---|---|---|
| splat coverage: bilinear over the material block, `alpha/31` per slot (5-bit weights) | `terrain_baking.fx` splat loops; decompiled loop entry `0x141de6f50` (GritEnabled 0) / `0x141de70be` (GritEnabled 1) | `Dx12Viewer.PSMain` `GetCoverageFromInfo` |
| two sequential passes, GritEnabled 0 first, 1 second, plain "over" | same two addresses | the six material-map slots sorted by `materialParams.w` (`TerrainMaterialColors.SplatOrder`) |
| per-splat alpha = `BlendSplat(diffuse.a, w, c<Mat>AlphaSharpness)` | `functions_terrain.fxh` `BlendSplat` (cited at each call) | `Dx12Viewer` HLSL `BlendSplat` |
| grit slope mask on the second pass: `GetGritCoverage(N.y, GritDirection, GritSlopeThreshold)` | `functions_terrain_internal.fxh:183-190` | `Dx12Viewer.PSMain` grit block |
| grit/cliff coverage raster: `Terrain/GritMap2` from the island's `rd3d.data` (`grit .r` / `cliff .g`), 256×256 from 64×64 BC5 blocks | `rd3d.data` page `Terrain/GritMap2` (same reader path as `MaterialIDs2`) | `TerrainGritMap` |
| **cliff albedo: not composited.** `psTerrain` passes `sampleCliff = false`; the albedo lerp is commented out in the shipped source | `terrain.fxh:1264` (9 arguments), `functions_terrain.fxh:353-402` (dead block), `terrain.fxh:1161` (`//albedo.rgb = lerp(...)`) | none — the viewer does not composite it either |
| cliff normal: dual-planar YZ/XY projections, planar weights, `cliffNormal.z *= 0.5`, blend by the cliff alpha | `terrain.fxh:1098-1167`; `06_psTerrain.asm:511-561` | the cliff-normal block in `Dx12Viewer.PSMain` |
| material mean colour: **viewer fallback only**, every texel sampled, 2^16 sampler budget | engine samples, never averages: `terrain_baking.fx:317-320` | `TerrainMaterialColors.Average` |
| `TERRAIN_BAKED_TEX_SIZE` 512 | GlobalDefines of the compiled terrain effect (registered at `0x141e09d10`) | `GameEngineConstants.TerrainBakedTexSize` — **declared, not consumed**: the viewer bakes no whole-island texture, so no edge is derived from it |

## 2. Deviations the material path still carries (all printed at run time)

- **normal:** the material `NormalFileName` triplanar blend through the shipped
  `TransformTriPlanarNormalMapsToWS` (`terrain_baking.fx:104-136`,
  `functions_terrain.fxh:37-91`), with the cliff normal composited on top, produces a **world**-space
  normal. The engine stores `cBakedNormalTexArray` in tangent space and composes it through
  the mesh TBN plus a height bump at runtime (`terrain.fxh:1093-1228`), which the viewer does not yet
  do (runtime R3 A2). No baked height array either: the bump needs `NORMAL_MAP_INTENSITY`, which is
  not recovered.
- per-node sampling instead of the engine's per-node `Texture2DArray` slices
  (`constants_terrain.fxh:48,58-61`; `ENGINE-TERRAIN-SPLAT.md` §6): the viewer samples the shipped
  material arrays per pixel and never bakes a slice per node.
- the material diffuse mip chain is a 2×2 box average, while the shipped `psGenerateMip`
  point-samples LOD 0 (`terrain_baking.fx:679-684`).

These print as `RenderOmission` lines on every run: the height bump, the grit/cliff layer when its
coverage or the set's layers do not resolve, and the
`cliff normal` gating message. The gate is
`#if defined(GRIT_ENABLED) && defined(ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP)` (`terrain.fxh:1098`).
`ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` is not defined by `terrain.fx` itself, but `terrain.fx:49`
includes `../include/terrain.fxh`, which defines it **unconditionally** at `terrain.fxh:63`, so
every terrain permutation (`terrain`, `terrain_arctic`, `terrain_africa`) compiles the block. The
viewer ports it and says so. Nothing is silently approximated.

## 3. The cliff layer on terrain is normal-only

`psTerrain` calls `BlendTerrainGrit` with `sampleCliff = false` (`terrain.fxh:1264`, 9 arguments), so
the shipped cliff-albedo block (`functions_terrain.fxh:353-402`) is not compiled into the terrain
effect and the albedo lerp at `terrain.fxh:1161` is commented out in the shipped source. The viewer
follows that: `Dx12Viewer.PSMain` composites the material splat, then the grit albedo, and blends the
cliff **normal** on top — it never samples `CliffDiffuseTexture` into the albedo. The run prints
`cliff albedo not composited (psTerrain passes sampleCliff = false, terrain.fxh:1264 - the cliff layer
on terrain is normal-only)`.

`TerrainMaterialColors.Average` samples every texel of a diffuse (no alpha cut-out gate);
`MaxSamplesPerTexture` is labelled a viewer sampling budget, not an engine value.
