# Engine atmosphere / scattering and colour grading (LUT)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: recovered from the **shipped shader sources** (`data/shaders/**` in `data1.rda`), the
**shipped ambient XML**, and the **binary** (`Anno1800.exe`, addresses below). Everything marked
PROVEN has a file:line or an address + the instruction/decompiled line that proves it. Everything
else is marked INFERRED or UNKNOWN.

This document is the contract for the atmosphere the viewer applies: scattering, tone map and
colour grading.

---

## 0. TL;DR — the five things that were wrong

1. The engine has **no fog colour/density model**. The atmospheric effect is per-vertex
   `extinction` + `inscattering`, driven by a horizon/zenith gradient
   (`ComputeScattering`, `functions_scattering.fxh:60`). `WeatherFogColor`/`WeatherFogDensity`
   are a *separate*, much smaller effect (weather fog banks) and are the wrong knob.
2. The horizon/zenith gradient is **two colour graphs** evaluated at the time of day and scaled by
   the local `<HorizonColorVariance>` / `<ZenithColorVariance>` **colour** multipliers.
3. Tone mapping is **"Tone Mapping Lite"**, applied **after** the linear→gamma conversion
   (`posteffect_aa_bloom.fx:41-89`, called at `:473-478`). It is not a filmic curve and it is not
   applied in linear space.
4. `Exposure` is also applied **after** gamma, immediately before the tone map.
5. The LUT is a **32³ 3-D texture** (`Texture3D`), sampled with the *tone-mapped, gamma-space*
   RGB as the coordinate, and blended with the ungraded image by up to three weights.

---

## 1. The scattering constant block (`cbScattering`)

PROVEN — shipped HLSL, `data/shaders/include/constants_scattering.fxh:18-33`:

```hlsl
shared global_table cbuffer cbScattering : register(b2)
{
    float3  cScatteringZenithColor;         // +0x00
    float   cScatteringRelativeCameraHeight;// +0x0c
    float3  cScatteringHorizonColor;        // +0x10
    float   cScatteringCameraHeightFactor;  // +0x1c
    float3  cScatteringHorizonFalloff;      // +0x20
    float   cScatteringIntensity;           // +0x2c
    float3  cScatteringSunColor;            // +0x30
    float   cScatteringSunCosOuterAngle;    // +0x3c
    float3  cScatteringSunFalloff;          // +0x40
    float   cScatteringSunFactor;           // +0x4c
    float3  cScatteringDistanceFalloff;     // +0x50
    float   cScatteringStart;               // +0x5c
    float   cScatteringFactor;              // +0x60
}
```

Offsets are the D3D constant-buffer packing of that declaration: each `float3` + the following
`float` shares one 16-byte register, so the block is exactly 7 registers = `0x70` bytes
(`cScatteringFactor` is the last dword of register 6). The engine creates
this exact buffer by name: `0x141da35c0` binds the resource **`"cbScattering"`** for the sky
renderer (`renderer.c` corpus line 268174, `FUN_14004f950(auStack_48,"cbScattering")`).

Also PROVEN, same file `:12-13` — a camera-height hack that moves the whole gradient down as the
camera rises (it is applied to the *view direction*, not to the colours):

```hlsl
#define SKY_SCATTERING_OPTIMIZATION_FACTOR_FLOAT cCamPosition.y * 0.0008
#define SKY_SCATTERING_OPTIMIZATION_FACTOR       float3(0, SKY_SCATTERING_OPTIMIZATION_FACTOR_FLOAT, 0)
```

---

## 2. The exact scattering formula

PROVEN — `data/shaders/include/functions_scattering.fxh`.

### 2.1 Sky colour (the horizon/zenith blend) — `:9-45`

```hlsl
float3 ComputeSkyColorHelper(float3 normViewDirection, float3 scatteringDepth,
                             out float viewDotLight,
                             float3 scatteringZenithColor, float3 scatteringHorizonColor,
                             float fallOffFac)
{
    normViewDirection = normalize(normViewDirection + SKY_SCATTERING_OPTIMIZATION_FACTOR);   // :11

    // cos of the angle to the zenith, biased by the camera height
    float horizonColorAmount = 1.0 - saturate(
        (normViewDirection.y + cScatteringRelativeCameraHeight) * cScatteringCameraHeightFactor); // :16

    viewDotLight = dot(normViewDirection, -cLgtDirectionUncapped);                            // :19
    float viewDotLightSat = saturate(viewDotLight);

    // 0.5 = ambient floor; the cubic lobe is the sun/moon halo
    float illumination = 0.5 + viewDotLightSat * viewDotLightSat * viewDotLightSat
                             * (cDayNight.z + cDayNight.w * 1.2);                             // :24

    float3 horizonLerpFactors  = AbsPow(ToFloat3(horizonColorAmount), cScatteringHorizonFalloff); // :27
           horizonLerpFactors *= scatteringDepth;                                                 // :28

    float3 outColor = lerp(scatteringZenithColor, scatteringHorizonColor, horizonLerpFactors);    // :31
           outColor *= illumination;                                                             // :32

    float sunColorAmount = saturate(viewDotLightSat - cScatteringSunCosOuterAngle)
                         * cScatteringSunFactor
                         * AbsPow(saturate(cTimeOfDay.y + cDayNight.w), 0.2);                     // :37

    float3 sunAmount = AbsPow(scatteringDepth, 30);                                               // :40

    outColor += cScatteringSunColor
              * AbsPow(ToFloat3(sunColorAmount), cScatteringSunFalloff * fallOffFac)              // :42
              * sunAmount;

    return outColor;
}
```

Notes that matter for a re-implementation:

* `AbsPow(x, y) = pow(abs(x), y)` (the engine never relies on the sign of the base).
* `scatteringDepth` is a **float3** here: the whole gradient is per-channel because
  `cScatteringHorizonFalloff` and `cScatteringDistanceFalloff` are `float3`s.
* `horizonColorAmount == 0` → pure zenith, `== 1` → pure horizon. The exponent
  `cScatteringHorizonFalloff` (≈ 9–13 in shipped data, see §5.3) makes the horizon colour a
  *narrow band* around y = 0; `scatteringDepth` then fades the band out with distance.
* `cScatteringSunCosOuterAngle` is a **cosine**, and `cScatteringSunFalloff` an exponent vector:
  together they draw the sun disc + halo.

### 2.2 Aerial perspective — `:60-83`

```hlsl
void ComputeScattering(in float3 positionWS, out float3 extinction, out float3 inscattering)
{
    float3 viewDirWS = positionWS - cCamPosition.xyz;
    float  viewDist  = length(viewDirWS);
           viewDirWS = viewDirWS / viewDist;

    float3 distanceWS = ToFloat3(viewDist);

    float3 scatteringDepth = saturate((distanceWS - cScatteringStart) * cScatteringFactor); // :70

    float viewDotLight;
    float3 scatteredColor = ComputeSkyColor(viewDirWS, scatteringDepth, viewDotLight);      // :73

    // "pull" the scattering towards the camera; the colour range up to the far plane is kept
    scatteringDepth = saturate(scatteringDepth * cScatteringIntensity);                     // :77

    float3 scatterAmount = AbsPow(scatteringDepth, cScatteringDistanceFalloff);              // :79

    extinction   = 1.0 - scatterAmount;                                                     // :81
    inscattering = scatterAmount * scatteredColor;                                          // :82
}
```

`cScatteringStart` is a **distance in world units**, `cScatteringFactor` the reciprocal scale that
turns (distance − start) into 0…1 — i.e. `cScatteringFactor ≈ 1 / (farPlane − start)`. Both are
per-frame values; the XML only supplies the start (`ScatteringStartVariance`, see §3.1) and
`SlopeScatteringFactor`.

A second overload (`:88-93`) computes extinction only (for additive-blended objects):

```hlsl
extinction = ToFloat3(1.0 - AbsPow(saturate(length(positionWS - cCamPosition.xyz) / cProjDesc.y), 1.0));
```

### 2.3 Applying it — `:99-128`

```hlsl
void ApplyScattering(inout float3 color, float3 extinction, float3 inscattering, float3 positionWS)
{
#ifdef VOLUMETRIC_SCATTERING
    ... 10-tap 3-D noise march (cNoiseTex3D), averaged, lerped to 0.5 at the far plane ...
#else
    float sample = 0.5;
#endif
    color = color * extinction + inscattering * (sample + 0.5);   // :127
}
```

With `VOLUMETRIC_SCATTERING` off — no shipped `.fx` variant inspected defines it, and it is absent
from the decoded define tables (`docs/anno1800/tools/SHADER-DECODE.md:72-77`) — this is simply

```
color = color * extinction + inscattering
```

which is the standard `lerp(color, skyColor, scatterAmount)`.

### 2.4 Where it is used

* Terrain: `terrain.fxh:610` computes `Extinction`/`Inscattering` **per vertex** (in the
  vertex/tessellation stage) and `terrain.fxh:1712` applies them in the pixel shader. This is the
  effect the viewer applies in place of a fog term.
* Water: `water_ocean.fx:8`, `:69-70` (centroid-interpolated `Extinction`/`Inscattering`).
* Sky: `sky.fx:48-55` (`ComputeSkyAndSunColor` = `ComputeSkyColor(dir, float3(1,1,1), …)`, i.e.
  **`scatteringDepth = 1`** for the sky, so the gradient is at full strength and the sun term is
  at full strength).

### 2.5 The sky draw — `sky.fx`

```
psSkyBox (:216-234)
    skyBoxColor     = ComputeSkyBoxColor(PositionOS)        // cloud box + night cube map
    atmosphereColor = ComputeSkyAndSunColor(ViewDirectionWS)
    alpha = AbsPow(1 - PositionOS.y, 64)          // 1 - AbsPow(...) then 1 - alpha
    Color.rgb = lerp(atmosphereColor, skyBoxColor * 2.0,
                     saturate(skyBoxColor.a * alpha))
    Color = CompressLDR(Color)

technique SkyBoxAtmosphere (:312)  RenderTarget = RTT_DEFAULT
technique SkyCubeMap      (:275)  RenderTarget = RTT_SKY_CUBEMAP   (pass p1 = grey 0.6)
technique Moon            (:298)
```

`CompressLDR` is the identity when `HDR_ENABLED` is defined (`functions.fxh:85-91`); otherwise it
divides by `MAIN_MRT_COMPRESS_FACTOR = 4.0` (`functions.fxh:94-100`). `HDR_ENABLED` is in the
decoded define table of the effects we dumped (`docs/anno1800/tools/SHADER-DECODE.md:72-77`), so it is the
identity.

---

## 3. Where the numbers come from

### 3.1 XML → `CAmbientSettings`

PROVEN by disassembly. The reader is `0x141c70b20` (`CAmbientSettings::Read`); the `<Atmosphere>`
child is parsed by `0x141c6e030`, called with `LEA RCX,[RSI+0x748]` / `CALL 0x141c6e030`
(`0x141c7133c`, `0x141c71346`). Inside `0x141c6e030` each field is
`LEA R8,[R14+off]` + `CALL FUN_140090960` (float), `FUN_141ceeed0` (float4) or `FUN_140077d90` (bool).

| XML element | `CAmbientSettings` | inside `<Atmosphere>` | proving instruction |
|---|---:|---:|---|
| `SlopeScatteringFactor` | `+0x750` | `+0x08` | `0x141c6e055  LEA R8,[RCX+0x8]` |
| `ScatteringStartVariance` | `+0x758` | `+0x10` | `0x141c6e068  LEA R8,[R14+0x10]` |
| `ScatteringIntensityVariance` | `+0x760` | `+0x18` | `0x141c6e07b  LEA R8,[R14+0x18]` |
| `ScatteringFallOffVariance` | `+0x768` | `+0x20` | `0x141c6e08e  LEA R8,[R14+0x20]` |
| `HorizonColorVariance` (rgba) | `+0x77c` | `+0x34` | `0x141c6e0a1  LEA R8,[R14+0x34]` |
| `ZenithColorVariance` (rgba) | `+0x79c` | `+0x54` | `0x141c6e0b4  LEA R8,[R14+0x54]` |
| `HorizonFallOffVariance` | `+0x7b0` | `+0x68` | `0x141c6e0c7  LEA R8,[R14+0x68]` |
| `SunEnabled` | `+0x7b4` | `+0x6c` | `renderer.c` 62766 |
| `InvertCloudShadows` | `+0x7d4` | `+0x8c` | 62767 |
| `CloudShadowParams` (xyzw) | `+0x7d8` | `+0x90` | 62768 |
| `CloudParams` (xyzw) | `+0x7e8` | `+0xa0` | 62769 |
| `SkyCloudDensity` | `+0xaf8` | `+0x3b0` | 62770 |
| `Wetness` / `Rain` / `RainGust` | `+0xb00` / `+0xb04` / `+0xb08` | `+0x3b8`/`+0x3bc`/`+0x3c0` | 62772-62774 |
| `WeatherFogDensity` / `WeatherFogColor` | `+0xb10` / `+0xb14` | `+0x3c8` / `+0x3cc` | 62776-62777 |
| `SkyBoxPath` / `CloudBoxDensePath` / `SkyBoxPathNight` | `+0x7f8` / `+0x8f8` / `+0x9f8` | `+0xb0`/`+0x1b0`/`+0x2b0` | 62790-62812 |

`AmbientVariance` (`+0xa0`) and `DiffuseVariance` (`+0xc0`) are siblings of `<Atmosphere>`, not
members of it.

`Moderate_01.xml:31-57` ships:
`SlopeScatteringFactor 1.0`, `ScatteringStartVariance 0.23`, `ScatteringIntensityVariance 0.6`,
`ScatteringFallOffVariance 2.2`, `HorizonColorVariance (1.32,1.32,1.32,1)`,
`ZenithColorVariance (0.584314,0.584314,0.584314,1)`, `HorizonFallOffVariance 1.4`,
`SkyCloudDensity 0.44`, `WeatherFogColor (0.75,0.75,0.77)`, `WeatherFogDensity 1.0`,
`Time 0.447917`, `Exposure 0.63`, `ToneMappingEnabled 1`, `ToneMappingMaxLinear 0.8`,
`ToneMappingWhite 1.3`.

**The `…Variance` fields are multipliers, not colours/densities.** `HorizonColorVariance` and
`ZenithColorVariance` are written as grey `float4` with `a = 1.0` in every shipped file, and
`neutral_local.xml` sets all seven to `1.0` — the neutral value. `uncle_fire_*.xml` set
`ZenithColorVariance = 0` (black sky) with `HorizonFallOffVariance = 0`. 51 local files were
checked; the two colour variances are always grey triples, the three scattering ones always
scalars.

### 3.2 The global ambient graphs

The local file names its parent: `Moderate_01.xml:2` `<GlobalName>Moderate_Global_03</>`, which is
`data/config/engine/ambientsettings/global/moderate_global_03.xml`.

PROVEN — the graph reader is `0x141c6f9d0` (`CGlobalAmbientInfo::Read`):

```
AmbientGraph            +0x000     "AmbientGraph"
DiffuseGraph            +0x1e4     "DiffuseGraph"
ScatteringStartGraph    +0x3c8     "ScatteringStartGraph"
ScatteringIntensityGraph+0x5ac     "ScatteringIntensityGraph"
ScatteringFallOffGraph  +0x790     "ScatteringFallOffGraph"
HorizonColorGraph       +0x974     "HorizonColorGraph"
ZenithColorGraph        +0xb58     "ZenithColorGraph"
HorizonFallOffGraph     +0xd3c     "HorizonFallOffGraph"
SunColorGraph           +0xf20     "SunColorGraph"
```

Each graph is `0x1e4` bytes = `uint8 count` + up to 24 keys of `0x14` bytes
`{float t; float r; float g; float b; float a}` (`0x141fc95f0` indexes with stride `0x14`).

**Evaluation** — PROVEN, `0x141fc95f0` (float4) and `0x141fc97e0` (scalar):

```
EvalFloat4(g, t):  find i with t_i <= t <= t_{i+1}, f = (t-t_i)/(t_{i+1}-t_i)
                   rgb = lerp(rgb_i * a_i, rgb_{i+1} * a_{i+1}, f)     // alpha PRE-multiplied
                   a   = 1.0
EvalScalar(g, t):  lerp(a_i, a_{i+1}, f)                              // the alpha channel
clamped to the first/last key outside the range.
```

The alpha channel of a key is therefore a **brightness multiplier on that key's colour**, and for
the scalar graphs (`ScatteringStart/Intensity/FallOff`, `HorizonFallOff`) the alpha *is* the value
(their rgb is a constant grey `0.627451`).

### 3.3 Graph → atmosphere: the evaluator

PROVEN — `0x141c6e610`, called from `0x141c719f0` as `FUN_141c6e610(param_1 + 0x748, time, blend, prevTime)`
(`renderer.c` 65269). With `P = CAmbientSettings + 0x748`:

```c
v  = EvalScalar(gInfo + 0x000, t);  P[0x0c] = v;                 // AmbientGraph
v  = EvalScalar(gInfo + 0x1e4, t);  P[0x14] = v;                 // DiffuseGraph
v  = EvalScalar(gInfo + 0x3c8, t);  P[0x1c] = v;                 // ScatteringStartGraph
f4 = EvalFloat4(gInfo + 0x5ac, t);  P[0x24..0x30] = f4;          // ScatteringIntensityGraph
f4 = EvalFloat4(gInfo + 0x790, t);  P[0x44..0x50] = f4;          // ScatteringFallOffGraph
v  = EvalScalar(gInfo + 0x974, t);  P[0x64] = v;                 // HorizonColorGraph
f4 = EvalFloat4(gInfo + 0xb58, t);  P[0x70..0x7c] = f4;          // ZenithColorGraph
```

then the **variance multiply**, immediately after (same function, both branches):

```c
P[0x0c] *= P[0x10];                  // AmbientGraph            × field@0x10
P[0x14] *= P[0x18];                  // DiffuseGraph            × field@0x18
P[0x1c] *= P[0x20];                  // ScatteringStartGraph    × field@0x20
P[0x24..0x30] *= P[0x34..0x40];      // ScatteringIntensityGraph× field@0x34..0x40
P[0x44..0x50] *= P[0x54..0x60];      // ScatteringFallOffGraph  × field@0x54..0x60
P[0x64] *= P[0x68];                  // HorizonColorGraph       × field@0x68
```

and when the time of day moved less than 1/12 s since the last evaluation (`0x141c6e610`,
`0.083333336` literal) the new value is **lerped** with the previous one instead of being replaced:

```
P = old*(1-w) + new*w,   w = saturate(1 - |t_prev - t| / 0.083333336)
```

so the sky cannot pop when the clock is scrubbed.

`HorizonFallOffGraph` (+0xd3c) and `SunColorGraph` (+0xf20) are **not** evaluated here — the sun
colour is consumed by the light system.

**Known discrepancy, flagged honestly.** The offsets in the multiply above are the XML fields
`ScatteringStartVariance`, `ScatteringIntensityVariance`, `ScatteringFallOffVariance`,
`HorizonColorVariance`, `ZenithColorVariance`, `HorizonFallOffVariance` — i.e. the binary pairs
*graph[i] × variance[i]* while the names pair `graph(Start) × StartVariance`. The struct is laid
out as interleaved `{evaluated value, its multiplier}` pairs, so the two readings differ by one
slot for the three scalar pairs and by two for the colour pairs:

| pair | binary pairs graph with | by-name pairing |
|---|---|---|
| `P[0x0c]` Ambient | `ScatteringStartVariance` | `AmbientVariance` (`CAmbientSettings+0xa0`) |
| `P[0x14]` Diffuse | `ScatteringIntensityVariance` | `DiffuseVariance` (`CAmbientSettings+0xc0`) |
| `P[0x1c]` ScatteringStart | `ScatteringFallOffVariance` | `ScatteringStartVariance` |
| `P[0x24]` ScatteringIntensity | `HorizonColorVariance` | `ScatteringIntensityVariance` |
| `P[0x44]` ScatteringFallOff | `ZenithColorVariance` | `ScatteringFallOffVariance` |
| `P[0x64]` HorizonColor | `HorizonFallOffVariance` | `HorizonColorVariance` |

UNKNOWN: which reading the GPU actually sees. The function that copies these fields into
`cbScattering` was **not located** (searched: every read of `CAmbientSettings+0x758/0x760/0x768/0x77c/0x79c`
in the 45 MB corpus — only the area-blend scaler `0x141c6feb0` touches them). The **by-name**
column is what the shipped data supports (grey `float4` colour multipliers with neutral 1.0,
`neutral_local` all-ones, `uncle_fire` zenith 0 → black sky) and is what the viewer
implements; the binary column is what the evaluator literally does. Do not "fix" one to match the
other without a screenshot A/B.

A second, independent hint that the fill pairs by name: `P[0x70..0x7c]` — the zenith colour — is
the **only** evaluated colour that `0x141c6e610` does *not* multiply by anything, even though
`ZenithColorVariance` exists in every local XML. Its multiplier must be applied later, i.e. in the
same place that would apply `HorizonColorVariance` to the horizon colour.

### 3.4 The other `cbScattering` members

| member | source | status |
|---|---|---|
| `cScatteringZenithColor` | `ZenithColorGraph(t)` (pre-multiplied rgb) × `ZenithColorVariance` | graph PROVEN; **no** variance multiply in `0x141c6e610`, so the multiply must be in the fill (INFERRED) |
| `cScatteringHorizonColor` | `HorizonColorGraph(t)` × `HorizonColorVariance` | same |
| `cScatteringHorizonFalloff` | `HorizonFallOffGraph(t).a` × `HorizonFallOffVariance` | graph PROVEN, assignment INFERRED |
| `cScatteringStart` | `ScatteringStartGraph(t).a` × `ScatteringStartVariance` | graph PROVEN, assignment INFERRED |
| `cScatteringIntensity` | `ScatteringIntensityGraph(t).a` × `ScatteringIntensityVariance` | graph PROVEN, assignment INFERRED |
| `cScatteringDistanceFalloff` | `ScatteringFallOffGraph(t).a` × `ScatteringFallOffVariance` | graph PROVEN, assignment INFERRED |
| `cScatteringFactor` | not `<SlopeScatteringFactor>` (that 1.0 fogs the island inside one world unit, §3.4); the viewer uses `1 / projection far plane` | **UNKNOWN** producer |
| `cScatteringSunColor` | `SunColorGraph(t)` rgb × a | INFERRED (the graph exists and is not used by the evaluator; the shader does `normalize(cScatteringSunColor)*10` for cloud illumination, `functions_sky.fxh:18`) |
| `cScatteringSunCosOuterAngle`, `cScatteringSunFalloff`, `cScatteringSunFactor` | sun disc geometry | **UNKNOWN** |
| `cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor` | camera height vs. sea level | **UNKNOWN** (per-frame; only their meaning is proven, §2.1 `:16`) |

### 3.5 Ambient-area blending (why the LUT has three weights)

PROVEN — `0x141e43a90`. Each ambient area is weighted by the camera's distance to its
`Position` (`+0xfa8`/`+0xfac`) between `RadiusInner` (`+0xfb0`) and `RadiusOuter` (`+0xfb4`)
(`renderer.c` 378173-378199: `w = 1 - saturate((d - rIn)/(rOut - rIn))`), the settings are scaled
by `w` with `0x141c6feb0` (`CAmbientSettings::Scale`), summed with `0x141c704e0` (add) and finally
normalised. The sorted `{weight, CAmbientSettings*}` list is then used to pick **up to three**
colour-grading LUTs (`renderer.c` 378451-378482):

```
for i in 0..min(3, n)-1:
    LUTPath[i]  = entry[i]->CAmbientSettings.LUTTexturePath(i)   // +0xc94 + i*0x100
    LUTWeight[i]= entry[i].weight
```

`LUTTexturePath`, `LUTTexturePath1`, `LUTTexturePath2` are three consecutive `0x100`-byte strings
at `CAmbientSettings+0xc94/+0xd94/+0xe94`; the local XML only writes the first two
(`renderer.c` 65032-65066). So with one active area (the normal case) there is exactly one LUT
with weight 1.

---

## 4. The post chain, the tone map and the LUT

### 4.1 Chain order

PROVEN — the shipped post-effect script `data/config/engine/posteffects/default.pfx` (executed as
`PostEffects` pass; `default.pfx:12-196`):

```
1  Bright              posteffect_aa_bloom.fx, technique 0
2  BlurHorizontal/Vertical/Wide ×4                (1..4)
3  BloomCombineAA      posteffect_aa_bloom.fx, technique 5   ← TONE MAP + dither
4  snowdrift → world_end → mirage → fisheye → blur → radialblur → dof
   → godrays → motionblur → lensflare → vignette      (each optional)
5  colorize            (optional)
6  ColorGrade          posteffect_colorgrade.fx, technique 0  ← THE LUT
7  debugview, then overdraw (last)
```

`BloomCombineAA` writes `RTT_POST_INTERMEDIATE`; `ColorGrade` also writes `RTT_POST_INTERMEDIATE`
(`posteffect_colorgrade.fx:78`).

### 4.2 `psBloomCombineAA` — the missing tone map

PROVEN — `posteffect_aa_bloom.fx:405-501` (non-MSAA branch; the MSAA branch at `:340-398` is
identical in order):

```hlsl
color = DecompressLDR(SAMPLETEXTURE2D(cTexture2, cLinearClampSampler, uv));   // :405  (identity under HDR_ENABLED)
if (cUseEyeAdaptation) color.rgb *= cExposureBuffer[0];                        // :409-413
color.rgb = factors.x*color.rgb + bloomAddition*color.a;                       // :440  bloom combine
color = max(color, 0);                                                        // :447
if (cFilmicToneMapEnabled) color.rgb = FilmicToneMapping(color.rgb, tmLinearWhite);  // :452-455
color.rgb *= cDarkeningFactor;                                                // :461
color = LinearToGamma(color);                                                 // :465  ← pow(x, 1/2.2)
if (!cFilmicToneMapEnabled && cLightingDisplayMode == 0) {
    color.rgb *= cExposure;                                                   // :473
    if (cToneMappingEnabled) color.rgb = ToneMappingLite(color.rgb);           // :475-478
}
FixBanding(color, input.Position.xy);                                         // :486  blue-noise dither ±1/128
output.Color = GammaAdjust(color);                                            // :500  pow(x, cGammaAdjust)
```

`LinearToGamma(x) = pow(|x|, 1/2.2)` — the exponent is a **literal 2.2**, not a constant
(`functions.fxh:115-117`). `GammaAdjust(x) = pow(|x|, cGammaAdjust)` (`:123-125`) and
`LinearToGammaAdjust(x) = pow(|x|, cInvGammaAdjusted)` (`:119-121`) use engine constants whose
shipped values were **not** recovered (they are not in `enginesettings/default.xml`), so treat the
final `GammaAdjust` as `pow(x, cGammaAdjust)` with `cGammaAdjust = 1.0` unless it is found —
UNKNOWN, §6.4. `FilmicToneMapping` (Uncharted-2 curve, `functions.fxh:417-435`) is **off** in
the shipped ambient settings (`cFilmicToneMapEnabled == 0`); `ToneMappingLite` is the live path.

`ToneMappingLite` — PROVEN, `posteffect_aa_bloom.fx:41-89`:

```hlsl
const float o = cToneMappingMaxLinear;   // 0.8 in Moderate_01
const float w = cToneMappingWhite;       // 1.3 in Moderate_01
const float p = -(w*(o-1.0) - o*o + o) / (w - 1.0);

// per channel (TONE_MAPPING_LITE_PER_CHANNEL is defined at :34)
float3 newColor = color - o;
newColor = p * newColor / (newColor + p);
newColor += o;
color = (color > o) ? newColor : color;    // per component
```

For `Moderate_01` (`o = 0.8`, `w = 1.3`) this collapses to the closed form

```
p = 1/3
tm(x) = x                                    for x <= 0.8
tm(x) = 0.8 + (x - 0.8) / (3*(x - 0.8) + 1)  for x >  0.8      // tm(0.8)=0.8, tm(1.3)=1.0
```

`ToneMappingWhite` is exactly the input that maps to 1.0, which is what makes the white point
parameter meaningful.

### 4.3 `psColorGrade` — the LUT

PROVEN — `posteffect_colorgrade.fx:38-60`:

```hlsl
float4 originalColor = SAMPLETEXTURE2D(cTexture0, cLinearClampSampler, input.TexCoord.xy);
float  originalWeight = 1.0 - cLUTWeights[0] - cLUTWeights[1] - cLUTWeights[2];

output.Color.rgb = originalWeight * originalColor.rgb;
output.Color.a   = originalColor.a;

if (cUsedLUTTextures > 0) output.Color.rgb += SAMPLETEXTURE3D(cLUTTexture0, cLinearClampSampler, originalColor.rgb).rgb * cLUTWeights[0];
if (cUsedLUTTextures > 1) output.Color.rgb += SAMPLETEXTURE3D(cLUTTexture1, cLinearClampSampler, originalColor.rgb).rgb * cLUTWeights[1];
if (cUsedLUTTextures > 2) output.Color.rgb += SAMPLETEXTURE3D(cLUTTexture2, cLinearClampSampler, originalColor.rgb).rgb * cLUTWeights[2];
```

Declarations: `constants_posteffect.fxh:46-48` (`int cUsedLUTTextures; float3 cLUTWeights;`) and
`:71-73` (`shared Texture3D cLUTTexture0/1/2;`). **It is a 3-D LUT, not a 2-D strip**, addressed by
the RGB value itself, with `cLinearClampSampler` — so it clamps at 1.0 (everything brighter than
white reads the LUT's white corner) and interpolates trilinearly.

Because `ColorGrade` runs *after* `BloomCombineAA`, its input is the **tone-mapped, gamma-encoded**
image, and its output stays in gamma space. The LUT is therefore a gamma-space → gamma-space map.

### 4.4 The LUT image format — 32×32×32 in the top-left of the PNG

PROVEN by pixel comparison against the shipped data. `data/graphics/effects/color_grading/` holds
twelve PNGs; only two are strips, the rest are graded screenshots:

| file | size |
|---|---|
| `color_reference.png` | 1024 × 32 |
| `lut_sample.png` | 1024 × 32 |
| `moderate_mr.png` | 1479 × 815 |
| `moderate_tw.png` | 1479 × 815 |
| `colony03_lut_02.png` | 1908 × 1065 |
| `fpp_moderate_01.png`, `fpp_moderate_01_old.png` | 1550 × 935 |
| `fpp_south_america_01.png` | 1373 × 935 |
| `ggj_south_america_caribic_01/02.png` | 1617 × 799 |
| `scenario02_lut_rainseason.png`, `_b` | 1763 × 815 |

`color_reference.png` is the identity 32³ lattice, laid out as **32 slices left-to-right, 32 rows
top-to-bottom, 32 red steps inside a slice**:

```
redIndex   = x % 32          greenIndex = y          blueIndex = x / 32
channel(i) = round(i * 255 / 31)   ->  0,8,16,25,33,41,49,58,66,74,82,90,99,107,115,123,
                                       132,140,148,156,164,173,181,189,197,206,214,222,230,239,247,255
```

Verified on `color_reference.png`: `(0,0)=(0,0,0)`, `(31,0)=(255,0,0)`, `(32,0)=(0,0,8)`,
`(63,31)=(255,255,8)`, `(1023,31)=(255,255,255)`.

Each graded LUT PNG contains the **same chart, graded**, pasted at the **top-left**; the engine
reads exactly the rectangle `(0,0)`–`(1024,32)` and uploads it as the 3-D texture. Verified on
`moderate_mr.png`:

```
x=0   y=0  -> (0,0,0)        ref (0,0,0)
x=1   y=0  -> (7,0,0)        ref (8,0,0)
x=7   y=0  -> (55,3,3)       ref (58,0,0)
x=1000 y=0 -> (71,12,241)    ref (66,0,255)
x=0   y=31 -> (12,242,12)    ref (0,255,0)
x=1023 y=0 -> (242,12,240)   ref (255,0,255)
x=1024 y=0 -> (50,54,35)     ← screenshot content, chart ends at x=1024
x=1000 y=31-> (75,245,246)   chart
x=1000 y=32-> (131,121,105)  ← screenshot content, chart ends at y=32
```

Sampling the 32³ lattice on 256 probes gives a mean |Δ| of 17 (moderate), 36 (colony03), 42 (fpp)
and 52 (scenario02) out of 765 — i.e. every shipped file carries the chart, graded.

The conversion itself is `0x141c89cd0` (6159 bytes). It loads
`L"data/graphics/effects/color_grading/color_reference.png"` (`renderer.c` 81015) and rewrites the
image into the volume-texture staging layout, in 32×32 tiles (`renderer.c` 81030-81107:
`param_9 += 0x20`, `uStack_298 += 0x80`, loop until `0x1002`). The 32-slice/32-row blocking matches
the 1024×32 strip, which is the independent confirmation that the LUT is **32³**. The source rect
is fixed at `(0,0)-(1024,32)` — no search, no resample (proven by the pixel test above).
UNKNOWN: why the reference image is loaded as well; the observed contract is the fixed rect copy.
Do not guess; treat the rect as the contract.

### 4.5 LUT → GPU plumbing

PROVEN: the post-effect renderer binds `cLUTTexture0/1/2` by name
(`renderer.c` 483515, 483541, 483567) and `cbPostEffect` at `483619`. The weights come from the
ambient-area blend (§3.5), which computes `min(3, n)` entries; the shader's
`if (cUsedLUTTextures > 0/1/2)` gates make `cUsedLUTTextures` that count (assignment INFERRED from
the shader's use, the count itself is PROVEN).

---

## 5. What the viewer implements

The scattering and the post tail are in `src\IslandEditor.Viewer`; the shipped shader citations below
are the source they were ported from.

### 5.1 No fog term

The viewer has no fog constants: `PSMain` applies the shipped `ComputeScattering` /
`ApplyScattering` pair (`Dx12Viewer.cs:895-926`) and the cbuffer carries `cbScattering` only.

### 5.2 The scattering, in the vertex shader

`cbScattering` as §1. Per vertex, matching `terrain.fxh:610` (`Dx12Viewer.cs:897-920`):

```hlsl
float3 ComputeScattering(float3 positionWS, out float3 extinction, out float3 inscattering)
{
    float3 dir  = positionWS - cCamPosition.xyz;
    float  dist = length(dir);
    dir /= dist;

    float3 depth = saturate((dist - cScatteringStart) * cScatteringFactor);
    float3 sky   = ComputeSkyColorHelper(dir, depth, viewDotLight,
                                         cScatteringZenithColor, cScatteringHorizonColor, 1.0);
    depth = saturate(depth * cScatteringIntensity);
    float3 amount = pow(abs(depth), cScatteringDistanceFalloff);
    extinction   = 1.0 - amount;
    inscattering = amount * sky;
}
```

and in the pixel shader (`Dx12Viewer.cs:926`, `terrain.fxh:1712`):

```hlsl
color = color * input.Extinction + input.Inscattering;    // functions_scattering.fxh:127
```

The scattering colours are uploaded **linear** (graph × variance) and the same post tail that
gamma-encodes the terrain gamma-encodes them (`SkyAtmosphere.cs:290` prints this; the engine does the
same in `BloomCombineAA`). No gamma-at-upload approximation is used.

### 5.3 Evaluate the graphs on the CPU

1. Parse `data/config/engine/ambientsettings/local/<area>.xml` for `GlobalName`, `Time`, and the
   seven `<Atmosphere>` variances.
2. Parse `data/config/engine/ambientsettings/global/<GlobalName>.xml` for the nine graphs.
3. Evaluate each graph at `Time` with §3.2 (alpha pre-multiplied, linear in `t`, clamped).
4. Multiply by the same-named variance (§3.3, by-name column), with the `float4` variances applied
   per channel.
5. Upload as `cbScattering`.

Worked example, `Moderate_01` + `Moderate_Global_03`, `t = 0.447917` (all values computed from the
shipped XML with the §3.2 rules):

| quantity | graph value | × variance | result |
|---|---|---|---|
| `ScatteringStartGraph.a` | 0.301062 | 0.23 | `cScatteringStart` 0.0692 |
| `ScatteringIntensityGraph.a` | 2.023100 | 0.60 | `cScatteringIntensity` 1.2139 |
| `ScatteringFallOffGraph.a` | 1.540759 | 2.20 | `cScatteringDistanceFalloff` 3.3897 |
| `HorizonColorGraph` (premult rgb) | (1.124, 1.203, 1.218) | (1.32,1.32,1.32) | `cScatteringHorizonColor` (1.484, 1.588, 1.608) |
| `ZenithColorGraph` (premult rgb) | (0.19982, 0.68846, 0.98678) | (0.584,0.584,0.584) | `cScatteringZenithColor` (0.1167, 0.4022, 0.5766) |
| `HorizonFallOffGraph.a` | 9.2913 | 1.40 | `cScatteringHorizonFalloff` 13.008 |
| `AmbientGraph.a` | 2.245734 | — | ambient intensity (not scattering) |
| `DiffuseGraph.a` | 2.334548 | — | diffuse intensity (not scattering) |
| `SunColorGraph` (premult rgb) | (2.16471, 2.06118, 1.60000) | — | `cScatteringSunColor` (INFERRED) |

`tools\annore\atmosphere_eval.py <global.xml> <local.xml>` reproduces the table from the shipped
files; it implements §3.2 verbatim. The `AmbientGraph`/`DiffuseGraph` rows are the *light* colours
(same `CAmbientSettings` object, different fields) and belong to `docs/anno1800/engine/ENGINE-LIGHTING.md`; this
document covers only the scattering half.

Sanity: a deep-blue zenith (0.12, 0.40, 0.58), a bright, slightly blue-white horizon
(1.48, 1.59, 1.61) and a warm sun (2.16, 2.06, 1.60) is exactly what the reference screenshots
show, and `HorizonFalloff ≈ 13` makes the horizon band a few degrees wide. Those are the numbers to
A/B against a screenshot. Note that `EvalFloat4` returns *colour × intensity* (`rgb*a`), so every
colour that comes out of a graph already carries its brightness — that is why the shader can use
`normalize(cScatteringSunColor) * 10.0` for cloud illumination and get a warm tint.

Still needed per frame and **not recovered** (report as `RenderOmission` until they are):
`cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor`, `cScatteringSunCosOuterAngle`,
`cScatteringSunFalloff`, `cScatteringSunFactor`, and the mapping of `cScatteringSunColor`.
The local ambient's `<Atmosphere><SlopeScatteringFactor>` is present and the binary parser reads it
into `CAmbientSettings+0x750` (`0x141c70b20` → `0x141c6e030`, with the `+8` destination proved at
`0x141c6e055`). The name-match reading — upload that shipped value to `cbScattering+0x60` — is
**ruled out by the rendered result**: `Moderate_01.xml` ships `1.0`, so
`saturate((viewDist − cScatteringStart) * 1.0)` with the shipped `cScatteringStart = 0.069` reaches
1 one world unit from the camera, `cScatteringDistanceFalloff = 3.39` keeps `scatterAmount = 1`,
`extinction = 1 − 1 = 0`, and `ApplyScattering` (`functions_scattering.fxh:127`) then outputs
`inscattering` alone — the whole island becomes `cScatteringHorizonColor`, measured as one colour
(`140,143,140`) within ±2/255 on 68.7 % of the terrain pixels, with no material detail at all (run
log "scattering <SlopeScatteringFactor> 1 …"). So `SlopeScatteringFactor` is a shipped value whose
consumer is **not** `cbScattering+0x60`; the register stays **UNKNOWN**.

`cScatteringFactor` is written per frame as `1 / farPlane`, the scale implied by the same file's
extinction-only overload, which divides the view distance by `cProjDesc.y` (the projection far plane,
`constants.fxh:218`): `functions_scattering.fxh:91-92`
`1.0 - AbsPow(saturate(length(positionWS - cCamPosition.xyz) / cProjDesc.y), …)`. With the viewer's
far plane 610.637 (camera distance 60 + 6 × radius 91.773) the factor is `1.6376e-3`; at the far side
of the island (≈150 world units) that is 1.7 % haze instead of 100 %. This is a viewer-side
reconstruction of an unrecovered per-frame value and is reported as a `RenderOmission` every run —
it is not a game value.

`cScatteringRelativeCameraHeight = camPos.y * k` remains an unimplemented inference; do not fit `k`
without binary or shipped-data evidence.

Caution on `cScatteringStart`: the by-name product for `Moderate_01` is `0.069` world units, i.e.
scattering starts essentially at the camera. That is what the XML says (`0.23`) times the graph
(`0.301`), and it is harmless — `saturate((dist - 0.07) * Factor)` is indistinguishable from
`saturate(dist * Factor)` at any real view distance — but it means `ScatteringStartVariance` is not
a useful art control in this climate and should not be tuned as if it were metres.

### 5.4 The tone map + LUT

`PSMain` ends with the shipped tail in `BloomCombineAA` + `ColorGrade` order
(`Dx12Viewer.cs:1319-1360`): eye-adaptation multiply, LinearToGamma, `cExposure`, ToneMappingLite,
FixBanding, the colour-grading LUT, GammaAdjust. Step 1 is a no-op for the viewer because it is
already in gamma space at that point.

```hlsl
// 1. gamma encode (only if the pipeline is still linear; the viewer is already sRGB)
color = pow(abs(color), 1.0/2.2);

// 2. exposure, in gamma space
color *= cExposure;                                    // Moderate_01: 0.63

// 3. Tone Mapping Lite, per channel, gamma space
if (cToneMappingEnabled) {                              // 1
    const float o = cToneMappingMaxLinear;              // 0.8
    const float w = cToneMappingWhite;                  // 1.3
    const float p = -(w*(o-1.0) - o*o + o)/(w - 1.0);   // 1/3
    float3 t = color - o;
    t = p * t / (t + p) + o;
    color = (color > o) ? t : color;                    // per component
}

// 4. dither (optional, matches FixBanding)
color += ((blueNoise(px) * 2 - 1) / 128.0);

// 5. colour grading
float wsum = cLUTWeights.x + cLUTWeights.y + cLUTWeights.z;
color = (1.0 - wsum) * color
      + cLUTWeights.x * LUT0.SampleLevel(sLinearClamp, color, 0).rgb
      + cLUTWeights.y * LUT1.SampleLevel(sLinearClamp, color, 0).rgb
      + cLUTWeights.z * LUT2.SampleLevel(sLinearClamp, color, 0).rgb;

// 6. GammaAdjust (identity unless cGammaAdjust differs from 1; its shipped value is UNKNOWN)
color = pow(abs(color), cGammaAdjust);
```

The LUT texture is built on the CPU from the PNG (§4.4): `D3D12_RESOURCE_DIMENSION_TEXTURE3D`,
`32×32×32`, `R8G8B8A8_UNORM` (linear, **not** `_SRGB`), one mip, clamp sampler, and

```
for b in 0..31: for g in 0..31: for r in 0..31:
    texel[r,g,b] = png.GetPixel(b*32 + r, g)
```

The viewer must not pre-multiply, gamma-decode or resize the chart — the engine copies the rect
verbatim.

---

## 6. What is still UNKNOWN (do not invent)

1. **The `cbScattering` fill function.** No code path writing those seven `float4`s was found. The
   graph→variance pairing in §3.3 is therefore reported as the binary does it, with the by-name
   reading recommended and both tables given.
2. `cScatteringRelativeCameraHeight`, `cScatteringCameraHeightFactor`, `cScatteringSunCosOuterAngle`,
   `cScatteringSunFalloff`, `cScatteringSunFactor`, `cScatteringSunColor`, `cScatteringFactor` —
   only their *use* is proven (§2.1).
3. Why `0x141c89cd0` loads `color_reference.png` when the chart is read from a fixed rect.
4. `cGammaAdjust`'s non-default source (an engine-settings gamma slider was not located).
5. `VOLUMETRIC_SCATTERING` was not found in any shipped `.fx` variant or decoded define table; if a
   scenario enables it, `ApplyScattering` adds a 10-tap noise march
   (`functions_scattering.fxh:101-125`) that the viewer would have to reproduce.
6. `FilmicToneMapping` (`functions.fxh:417`) is present but disabled by `cFilmicToneMapEnabled == 0`
   in every ambient file inspected; it is not the live path.

---

## 7. Evidence index

Shipped shader sources (all present byte-identical in `data1.rda`, verified with
`RdaConsole list <game> "data/shaders/"`):

| file | lines used |
|---|---|
| `data/shaders/include/constants_scattering.fxh` | 12-13, 18-33 |
| `data/shaders/include/functions_scattering.fxh` | 9-45, 60-83, 88-93, 99-128 |
| `data/shaders/include/functions_sky.fxh` | 5-21, 34-63 |
| `data/shaders/include/constants_posteffect.fxh` | 46-48, 71-73 |
| `data/shaders/include/functions.fxh` | 85-101, 105-133, 417-435 |
| `data/shaders/include/terrain.fxh` | 610, 1712 |
| `data/shaders/fx/sky.fx` | 15-19, 48-55, 97-101, 162-183, 216-234, 275-325 |
| `data/shaders/fx/posteffect_aa_bloom.fx` | 34, 41-89, 405-501 |
| `data/shaders/fx/posteffect_colorgrade.fx` | 38-60, 65-88 |
| `data/config/engine/posteffects/default.pfx` | 12-196 |

Binary (image base `0x140000000`, project `ghproj_fxo`):

| address | what |
|---|---|
| `0x141c70b20` | `CAmbientSettings::Read`; `0x141c7133c` `LEA RCX,[RSI+0x748]` |
| `0x141c6e030` | `<Atmosphere>` reader; field offsets in §3.1 |
| `0x141c6f9d0` | `CGlobalAmbientInfo::Read`; the nine graph offsets |
| `0x141fc95f0` | graph `EvalFloat4` (stride `0x14`, alpha pre-multiplied) |
| `0x141fc97e0` | graph `EvalScalar` |
| `0x141c6e610` | atmosphere graph evaluator + variance multiply + 1/12 s blend |
| `0x141c6feb0` / `0x141c704e0` / `0x141c6dc20` | `CAmbientSettings` scale / add / interpolate |
| `0x141e43a90` | ambient-area blend, LUT path+weight selection (`renderer.c` 378451-378482) |
| `0x141c89cd0` | LUT image → volume texture converter (`renderer.c` 81015-81107) |
| `0x141da35c0` | sky renderer binding `cCloudBoxSparse/Dense`, `cSkyBoxNight`, `cSkyRenderTarget`, `cMoonMap`, `cbSkyCube`, `cbScattering` |
| `0x141dc2670` | pass `"Sky (after opaque)"` (`0x141c39680` → `JMP 0x141dc2670`) |
| `0x141c389b0` | pass table registration (`renderer.c` 37049-37127) |
| `0x141ee6b90` | post-effect binding of `cLUTTexture0/1/2`, `cbPostEffect` |

Data files: `data/config/engine/ambientsettings/local/Moderate_01.xml:31-95`,
`data/config/engine/ambientsettings/global/moderate_global_03.xml:152-559`,
`data/graphics/effects/color_grading/*.png`.

Reproduce the worked example (§5.3):

```powershell
python tools\annore\atmosphere_eval.py `
  data\config\engine\ambientsettings\global\moderate_global_03.xml `
  data\config\engine\ambientsettings\local\Moderate_01.xml
```
