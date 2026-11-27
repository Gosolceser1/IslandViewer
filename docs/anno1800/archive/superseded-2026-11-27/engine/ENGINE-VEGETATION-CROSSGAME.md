# Vegetation — Anno 1800 vs Anno 117, compared from both games' own shaders

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-10 (doc)
Supersedes: -        Superseded by: -

Evidence date 2026-11-10. Both games ship their HLSL, so this comparison is between **shipped
engine sources**, not between interpretations. No value below is inferred from a screenshot.

## 0. Where the sources came from (reproducible)

```
SequenceCore --find   "<game>" "data/shaders/fx/"        # 1180: 89 .fx      117: 119 .fx
SequenceCore --find   "<game>" "data/shaders/include/"   # 1180: 67 .fxh     117: 154 .fxh
SequenceCore --extract "<game>" <one exact path> <out>   # one file per call
```

Extracted for this comparison, into `%TEMP%\opencode\shaders117\`:

| Anno 117 file | bytes |
|---|---|
| `fx/model_plant.fx` | 2,411 |
| `fx/model_tree.fx` | 2,325 |
| `fx/model_tree_experimental.fx` | 2,621 |
| `fx/model_grass.fx` | 2,246 |
| `include/functions_vegetation.fxh` | 3,712 |
| `include/functions_wind.fxh` | 16,819 |
| `include/model_base.fxh` | 27,589 |
| `include/model_common.fxh` | 53,820 |
| `include/functions_model.fxh` | 16,076 |
| `include/functions_pbr_lighting.fxh` | 18,460 |
| `include/functions_lighting_base.fxh` | 60,865 |
| `include/functions_probe.fxh` | 894 |
| `include/constants_probe.fxh` | 403 |

The Anno 1800 side is `data/shaders/fx/prop_plant.fx` (929 lines) plus `functions.fxh` (wind),
`functions_lighting_base.fxh`, `functions_probe.fxh`, `constants.fxh`.

## 1. The family mapping — the two games do not share a shader

| | Anno 1800 | Anno 117 |
|---|---|---|
| plant entry point | `psPlant` — `prop_plant.fx:547` (takes `SV_IsFrontFace` under `DOUBLE_SIDED`) | `model_plant.fx` → `model_pbr.fxh`; the vegetation helpers live in `functions_vegetation.fxh` |
| tree | same `psPlant` with `IsTree` | separate effect `model_tree.fx` |
| grass | `prop_grass.fx` → `prop_terrain_object.fxh` | `model_grass.fx` |
| shared includes | `model_common.fxh` (props), `functions_pbr.fxh` | `model_base.fxh` + `model_common.fxh` + `model_pbr.fxh` |

So a 1800 finding is not a 117 finding, and the reverse. Each must be read in its own game.

## 2. Feature matrix

| term | Anno 1800 | Anno 117 | note |
|---|---|---|---|
| wind deflection | `TRUNK 0.25` / `LEAF 0.06` (`prop_plant.fx:37-38`) | **same values** (`model_plant.fx:33-34`) | unchanged between games |
| wind call | `ComputeWind(...)` in the VS (`:464-467`) | `ENABLE_WIND_MOVEMENT` (`model_base.fxh:173,251`) | 117 gated by a define |
| sun-lit spot | VS, object space, `pow(saturate(dot(N_OS, L_OS)), 8) * 0.4` (`:516-528`), applied `:611` | PS, world space, `saturate(-dot(N_WS, cLgtDirection))^8 * 1.0` (`functions_vegetation.fxh:53-64`), applied `model_common.fxh:713-722`, gated by `MATERIAL_CONSTANT(ModelCommon, cSunLitSpot)` | **different space, different intensity, gated vs unconditional** |
| leaf thinning | **multiplier** `pow(\|N·V\|, leafMask)` (`:325-339`), used as `AlphaTest(a * cameraAlpha, ref*0.25)` (`:569-573`) | **subtrahend** `LinearStep(0.30, 0.10, \|N·V\|) * leafMask` (`functions_vegetation.fxh:28-50`), subtracted from the sampled alpha before `AlphaTest(smoothstep(0,0.9,a), ref)` (`model_common.fxh:576-597`) | 117's own comment: *"A subtrahend works better than a multiplier here, as it thins out more and more parts of the texture."* |
| alpha dithering | — | `ENABLE_USE_ALPHA_DITHERING` → `DitheredClip(Position.xy, Color.a, true)` (`model_common.fxh:592-595`) | new in 117 |
| alpha-to-coverage | `SoftwareAlphaToCoverage` under MSAA (`:630-636`) | plant: `ALPHA_TO_COVERAGE_ENABLED`; **tree: deliberately disabled** — `//#define ALPHA_TO_COVERAGE_ENABLED // #MSAA: had to disable A2C because of nasty flickering problems in forests` (`model_tree.fx:39-41`) | corroborates that A2C on foliage is fragile |
| terrain tinting | `cUseTerrainTinting` + `cBoostTerrainTinting` define (`:210,218`), boost `lerp(0.5,tint,4)*0.7` clamped 0..2 (`:478-484`), blended `lerp(1,tint,intensity)` (`:486`) | `ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS` in the MaterialRef, texture `cTerrainTintTex` (`constants.fxh:414`); the blend code is not in `model_common.fxh` | 117 lists the parameters; the consumer was not located in the extracted set |
| prop tint (separate map) | `PROP_TINT_ENABLED` → `lerp(1, tint, cPropTintIntensity)` (`:494-506`) | `ApplyPropTint` (`functions_vegetation.fxh:5-24`) | same formula both games |
| wetness | — | `WETNESS_ALBEDO_FACTOR cWetnessBaseColorDarkeningGrassPlant/Tree`, `DISABLE_WETNESS_GLOSS` (`model_plant.fx:36-38`, `model_tree.fx`) | new in 117 |
| sheen | — | `ENABLE_SHEEN_MATERIAL_PARAMETERS` in both MaterialRefs | new in 117 |
| wildfire | — | `ENABLE_WILDFIRE_EFFECT`, alpha only for `MODEL_TREE_SHADER` (`model_common.fxh:597+`) | new in 117 |
| river plants | — | `ENABLE_RIVER_PLANT`, `ComputeRiverMovement` with two positions (motion vectors) (`functions_vegetation.fxh:68-83`, `model_common.fxh:261-262`) | new in 117 |
| SSAO on foliage | `DISABLE_SSAO_SAMPLING` (`:24`) | `DISABLE_SSAO_SAMPLING` (`model_plant.fx:17`) | identical, deliberate |
| env-map reflection | `BRDF_DISABLE_ENVMAP_REFLECTION` (`:21`) | same (`model_plant.fx:12`) | identical |
| spec on zero gloss | `BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` (`:22`) | same (`model_plant.fx:13`) | identical |
| per-vertex lighting | `BRDF_ENABLE_PER_VERTEX_LIGHTING` (`:28`), consumed `:613-618` | `DISABLE_GLOBAL_ILLUMINATION_PROBES` instead; LSAO still in `functions_lighting_base.fxh` | 117 moved to probe volumes |
| LSAO probe | `SampleLSAO` (`functions_lighting_base.fxh:735-770`), `OCCLUSION_SH_RANGE (3,1.6,1.6,1.6)` and `PROBE_SAMPLE_OFFSET 1.0` (`functions_probe.fxh:8,11`) | same functions present in `functions_lighting_base.fxh` (60,865 B) | |
| double-sided normal flip | `isFrontFace` received (`:549`), **never used in the body** | no flip either | do not "add" one |

## ред.3. The two divergences that matter

### 3.1 Foliage thinning changed meaning between games

Anno 1800 multiplies the sampled alpha:

```hlsl
// prop_plant.fx:325-339
fadeOutAlpha = abs(dot(faceNormal, camToVertex));
fadeOutAlpha = pow(fadeOutAlpha, edgeAlphaIntensity * foliageMask);
// prop_plant.fx:573
AlphaTest(diffuseSample.a * cameraAlpha, alphaRef * 0.25);
```

Anno 117 subtracts:

```hlsl
// functions_vegetation.fxh:28-50
const float vanishStartAngle = 0.30;
const float vanishEndAngle   = 0.10;
float ndotv   = abs(dot(faceNormal, camToVertex));
float fadeOut = LinearStep(vanishStartAngle, vanishEndAngle, ndotv);
fadeOut *= leafMask;
return fadeOut;                     // a SUBTRAHEND, not a multiplier
```

A viewer that implements one and claims the other is wrong for the game it renders. The 1800 viewer
must keep the multiplier; the 117 rule is a separate implementation.

### 3.2 The sun-lit spot is not the same term

| | 1800 | 117 |
|---|---|---|
| space | object (`originalNormalOS`, `lightDirOS`) | world (`N_WS`, `cLgtDirection`) |
| sign | `dot(N, L)` | `-dot(N, cLgtDirection)` |
| exponent | 8.0 | 8.0 |
| intensity | 0.4 | 1.0 |
| gating | none — always applied | `MATERIAL_CONSTANT(ModelCommon, cSunLitSpot)` |
| use | `albedo * (1 + spot)` | `albedo * (1 + spot)` |

Same intent, four differences. Copying 117's numbers into the 1800 path would be an invention.

## 4. What the binary had to say

Both games ship the material *parameter declarations* as shader source (`define cBoostTerrainTinting
{ type = bool, default = true }`, `prop_plant.fx:218-224`), so the flag's type and default are engine
data, not a guess. Searching the Anno 1800 image for the literal names produced **0 hits** for both
`Boost Terrain Tinting` and `cBoostTerrainTinting` (ASCII, `searchbytes`), i.e. the parameter name is
not carried as a string in the executable — it is bound through the material document, and the
shader-side `define` supplies the default. No producer function exists to decompile for this flag.

Still binary-side, not shader-side:

* the per-frame wind phase that `ComputeWind` consumes (`cWindDirection`/`cWindStrength` are at
  `constants.fxh:109-110`; the phase writer is not in the shader).

### 4.1 The LSAO "column height" is resolved and needs no decompile

`Dx12Viewer.OcclusionVolume.cs` prints that the column height source of `[r15+0x28]` is NOT FOUND
and stands in the CoarseHeightMap. The **shader-side** lookup does not depend on that field:

```
functions_lighting_base.fxh:720-731  GetProbeSampleCoords
  samplePosWS   = positionWS + normalWS * PROBE_SAMPLE_OFFSET        (functions_probe.fxh:8 = 1.0)
  terrainHeight = SampleTerrainHeightMap(samplePosWS) - 0.5
  samplePosGS   = float3(samplePosWS.x, samplePosWS.z, samplePosWS.y - terrainHeight)
  texCoords     = (samplePosGS - cProbeTexOriginGS) * cProbeTexSizeRec ; z clamped at 0
functions_terrain.fxh:229-236  SampleTerrainHeightMap
  texCoord = (positionWS.xz + 0.5 / COARSE_HEIGHT_MAP_RESOLUTION) * cTerrainSize.zw
  h        = SAMPLETEXTURE2D_LOD(cTerrainHeightTex, cLinearClampSampler, texCoord, 0).r
  return     UnpackTerrainHeightSample(h) = h * 256 - 128            (:206-211)
```

`cTerrainHeightTex` is `register(t11)`, declared *"Terrain height (2 texels per world unit)"*
(`constants.fxh:318`). The viewer already holds exactly that field: `_propHeightTexture` is the
`CoarseHeightMap` in **world units** at `CoarseHeightSampler.TexelsPerWorldUnit = 2f` with
`WorldUnitsPerRawStep = 1/256` (`Rendering/Dx12Viewer.Props.cs:1156-1186`), bound as
`terrainHeightTex : register(t5)` and sampled with `(worldXZ + 0.25) * rec`.

So the transliteration is `worldHeight - 0.5` followed by the probe coordinate transform — the
`* 256 - 128` unpack is already applied on upload. No new texture, no new constant, and the
`[r15+0x28]` field affects only how the volume was **baked** on the CPU, not the lookup.

## 5. Consequences for the 1800 viewer

Missing in `Shaders/Prop.hlsl` (0 hits each), in order of visual impact:

1. `cBoostTerrainTinting` — the 4× contrast filter that makes a forest follow the ground tint.
2. sampling of `cOcclusionProbeTex` — the volume is already built and uploaded by
   `Rendering/Dx12Viewer.OcclusionVolume.cs` and never read.
3. `sunLitSpot` (`pow(N·L, 8) * 0.4`, object space).
4. `ComputeWind` (leaf `0.06`, trunk `0.25` of the instance's Y scale).
5. A2C instead of a hard `clip()` when MSAA is on — but note 117 disabled A2C for **trees**
   because of flicker, so this needs its own measurement, not an assumption.

Each is a transliteration of a shipped line; none requires a new constant.

## 6. Not established

* 117's terrain-tint consumer: `ENABLE_TERRAIN_TINTING_MATERIAL_PARAMETERS` is listed and
  `cTerrainTintTex` is declared, but the blend code is not in `model_common.fxh` or
  `model_base.fxh`. It is in an include not extracted here — not "absent".
* Whether 117's `model_tree_experimental.fx` is used by any shipped material.
* The per-frame wind phase writer, in both games.
