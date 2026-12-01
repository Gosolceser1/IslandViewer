# ANNO 117 — sky and reflection generation (Anno117.exe + the 117 archive)

Game: **Anno 117 - Pax Romana**. Anno 117 only. Labels: **PROVEN** (shipped file or decoded
byte/string), **INFERRED**, **UNKNOWN** (with what was tried).

## 0. The answer to the job's question

**Anno 117 has no `RT_SKY_CUBEMAP` and no `RTT_SKY*` render-target string.** A full-file byte search
(ASCII and UTF-16LE) for `RT_SKY_CUBEMAP`, `RTT_SKY`, `skyCubeMap`, `SkyCubeMap`, `RT_SKY`,
`SKY_TARGET` returns nothing. Anno 1800's 64x64x6, 3-mip `RT_SKY_CUBEMAP` cube is therefore **not** a
117 fact, and the viewer's 1800 sky cube must not be presented as the 117 one.

What 117 ships instead is a **sky generation system** in `data/shaders/fx/sky.fx` (49,232 B): a 2D
rgba16f target filled per sky face by compute passes, plus atmospheric LUTs, SH irradiance and an HDR
reflection-map chain, with the sky *geometry* (moon, stars, northern lights) drawn into the deferred
G-buffer.

## 1. The sky target: a 2D `rgba16f` texture, per-face fields — PROVEN (shipped source)

```
RWTEX_FORMAT("rgba16f") RWTexture2D<float4> cSkyTarget;
TextureCube<float4>                        cSkyTexture;
Texture2D<float4>                          cHDREnvMap;
RWStructuredBuffer<LightData>              cLightDataUAV;
```

```
cbuffer cbSkyGen
{
    float3 cSkyFaceX;  uint cSkyFaceID;
    float3 cSkyFaceY;  float cSkyRoughness;
    float3 cSkyFaceDir; uint cSkyConvolveClearSky;
    float  cSkyStrength; uint cSkyNumBaseSamples; uint cSkyNumRoughBasedSamples; float cSkyMapRotationY;
    float3 cGroundColorAmbient; float cLightningBrightness; float cLightningTimeOfDay;
    float  cAuroraStrength; uint cNightSkyUseTexture; float cMinimumSkyLight;
};
```

So the generator writes **one 2D rgba16f target**; the face is selected by `cSkyFaceX`/`cSkyFaceY`/
`cSkyFaceDir` and `cSkyFaceID` rather than by a cube view. How the six faces are laid out in the 2D
target (an atlas, or one dispatch per face into a single-face target that is copied later) is
**UNKNOWN** — the shader alone does not say, and the creator was not found in the exe (§3).

## 2. The pass chain — PROVEN (technique list of `sky.fx`)

| technique | shader | role |
|---|---|---|
| `Moon` | vsMoon/psMoon | moon geometry into `RTT_DEFAULT_WITH_VELOCITY` |
| `CMoon` | vsCMoon | second moon pass, same target |
| `SkyBoxStars` | vsSkyBox/psSkyBox | stars into `RTT_DEFAULT_WITH_VELOCITY` |
| `NorthernLights` | psNorthernLights | aurora into `RTT_DEFAULT_WITH_VELOCITY` |
| `ComputeTransmittance` | `csComputeTransmittanceLUT` | atmosphere transmittance LUT |
| `ComputeMultiscat` | `csComputeMultiscatLUT` | multiple-scattering LUT (`ATMOSPHERE_MULTISCAT_SPHERE_SAMPLES` 64) |
| `ComputeAtmosphericLight` | `csComputeAtmosphericLight` | per-light atmosphere term |
| `ComputeSky` | `csComputeSky` | sky radiance into `cSkyTarget` (per face) |
| `ConvolveIrradianceSH` | `csConvolveSkyIrradianceSH` | SH irradiance (`CONVOLVE_SKY_IRRADIANCE_THREADGROUP_SIZE` 8) |
| `FilterReflection` | `csFilterReflection` | reflection-map filtering |
| `CreateReflectionMap` | `csCreateReflectionMapFromHDR` | reflection map from the HDR environment map |
| `AddReflectedClouds` | `csAddReflectedClouds` | reflected clouds |

The surface reflection for the sea in 117 therefore comes from this **HDR reflection-map chain**, not
from a small static sky cube. The exact target formats/sizes of the LUTs and the reflection map are set
by the exe's render-graph descriptors, which are **UNKNOWN** here (§4).

## 3. What Anno117.exe says — PROVEN strings, bind functions located

| name | VA | code reference |
|---|---|---|
| `cSkyTarget` (ASCII) | `0x14559be70` | insn `0x1425f04e3` in `sub_1425f0460` (`0x1425f0460..0x1425f051f`) |
| `cSkyTexture` (ASCII) | `0x14559be80` | insn `0x1425f0533` in `sub_1425f0520` (`0x1425f0520..0x1425f07b8`) |
| `sky.fx` path (UTF-16) | `0x14559c0e8` | none (reached through a table/indirection, same as the ocean effect paths) |
| `REFLECTION_MAP` fragments (ASCII) | `0x14559d0a3`, `0x14559d0bb` | none (data, not a code-referenced string) |

So the **sky pass binding functions are located**: `sub_1425f0460` binds `cSkyTarget`,
`sub_1425f0520` binds `cSkyTexture` (and is 0x298 bytes long — the sky pass's resource table). They are
the entry points for the next pass: their callers and the descriptors they write give the target format
and size.

## 4. UNKNOWN (tried)

- the sky target's width/height/mip count and whether the six faces are an atlas (no `RT_SKY`-style
  string exists, and the target creator was not located);
- the LUT and reflection-map formats/sizes (render-graph descriptors);
- `cbSkyGen` writer(s): which function fills the face vectors, `cSkyStrength`, the sample counts and the
  lightning/aurora fields;
- the `.fxo` variant defines of `sky.fx` (thread groups for `csComputeSky` and the convolve pass);
- the HDR environment map source (`cHDREnvMap`): which shipped/session asset it is.

## 5. Viewer status

- The viewer's `ShippedSkyCube` path is **Anno 1800 only** (`RT_SKY_CUBEMAP`, 64x64x6, 3 mips) and must
  not be applied to 117.
- 117 today renders through the 1800 sky/atmosphere path (the renderer prints
  `renderer: Anno 117 - Pax Romana declares Deferred117 … APPROXIMATE`). The 117 sky generation above is
  **MISSING**; the reflection-map chain has no viewer counterpart at all.
- The 117 `cSkyRenderTarget`-equivalent is this `cSkyTarget` 2D rgba16f texture — not a cube.

## 6. Next steps

1. Decompile `sub_1425f0460`/`sub_1425f0520` and their callers: the descriptor writes give the 2D sky
   target's size and mips (the `RWTEX_FORMAT` "rgba16f" is the format).
2. Find the `cbSkyGen` writer by scanning code refs to the `cSkyStrength`/`cSkyFaceX`-style strings (the
   same ASCII-name pattern the bind functions use).
3. Extract the 117 `sky.fx` `.fxo` variant for the compute thread-group defines.
4. Decode the reflection-map target (`CreateReflectionMap`) — that is what the 117 sea reflects.
