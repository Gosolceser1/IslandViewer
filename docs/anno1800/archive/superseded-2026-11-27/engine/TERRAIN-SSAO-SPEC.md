# Terrain ambient occlusion: what the engine ships, and how to add it to the viewer

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-11 (doc)
Supersedes: -        Superseded by: -

**Date:** 2026-11-11. **Game:** Anno 1800 (`Anno1800.exe`, image base `0x140000000`).
**Scope:** read-only investigation. This document is the only artefact: no `src/`, `tools/` or shader
file was modified. Every claim carries a `file:line` or an exe address plus the instruction; anything
not established is in section 6, and P-code-derived statements are marked INFERRED.

**Premise (given, verified on the way):** the viewer's own terrain surface,
`src/IslandEditor.Viewer/Shaders/Terrain.hlsl:1119-1121`, has no occlusion term:

```hlsl
float3 shade = EnvIrradiance(n) * ambientShare
    + PI * radiance * nDotL * selfShadow
    + specular;
```

Sources read: `reference/shaders/1800/data/shaders/{include,fx}` (retail `.fx`/`.fxh`, 89 `.fx` +
67 `.fxh`), `docs/anno1800/engine/ENGINE-AA-SSAO-BLOOM.md`,
`docs/anno1800/engine/DECODE-CBPERFRAME-POST.md`, `docs/anno1800/engine/ANNO1800-RENDER-FORMAT-IDS.md`,
`docs/anno1800/engine/ENGINE-PASS-INVENTORY.md`, `docs/audit/{DELIVERY-LIGHTING,RENDER-GAPS}-2026-11-10.md`,
and the viewer sources named below.

---

## 0. Verdict in one table

| question | answer |
|---|---|
| Is retail terrain AO screen-space or probe-based? | **Both.** `SampleAmbientOcclusion` combines three inputs: the per-pixel AO (material/self AO), the **SSAO** screen-space texture, and the **LSAO** probe volume. `functions_lighting_base.fxh:811-844`. |
| Which does `terrain.fxh` multiply into ambient/diffuse? | The **combined** factor `aoFactor`, into both the IBL ambient and the sun term (see §1.2). On a shipped terrain variant the per-pixel input is 1, so `aoFactor` reduces to `CombineOcclusionFactors(ssao, lsao)` then `lerp(1, ., cAOIntensity)` (§1.3). |
| Which one is missing in the viewer today? | **Both, in the viewer's own terrain PS.** The probe volume already exists and is built, uploaded and bound for the *shipped* effect path only (§4.3). |
| Cheapest path to a visible, correct AO | **LSAO from the existing probe volume** — no new pass, no depth/normal G-buffer, no barrier (§5, rank 1). |
| What SSAO would additionally need | A depth+**normal** pre-pass in front of the opaque draw, six compute dispatches, 4 transient targets (§3, §4.2). The viewer has *no* normal G-buffer today. |

---

## 1. Which AO the engine applies, and where the shader applies it

### 1.1 The call chain (shipped source)

```
terrain.fxh:126                 #define BRDF_AO
terrain.fxh:1541-1543           #ifdef BRDF_AO
                                  brdfInput.AmbientOcclusion = 1.0 - selfAO;
terrain.fxh:1560                float3 litResult = PbrLighting(brdfInput, pbrInput);
functions_pbr_lighting.fxh:15   #define BRDF_NAME ComputePbrBRDF -> renamed PbrLighting
functions_pbr_lighting.fxh:17   #include "../include/functions_lighting_base.fxh"
functions_lighting_base.fxh:156 float3 BRDF_NAME(in BRDFBaseInput baseInput, in BRDF_INPUT brdfInput)
functions_lighting_base.fxh:202-207   inputAO = baseInput.AmbientOcclusion (under BRDF_AO)
functions_lighting_base.fxh:216       aoFactor = SampleAmbientOcclusion(baseInput, probeCoords, probeFactor, inputAO, lsao)
functions_lighting_base.fxh:217       sunAOFactor = lerp(1.0, aoFactor, cSunAO)
functions_lighting_base.fxh:219       specOcclusion = SampleSpecularOcclusion(..., aoFactor)
functions_lighting_base.fxh:226       litResult += GetAmbientLighting(..., aoFactor, ...)
functions_lighting_base.fxh:257       directionalResult = ComputeDirectionalLighting(..., sunAOFactor, ...)
```

### 1.2 Where the factor is multiplied (the only two places)

```hlsl
// functions_pbr_lighting.fxh:52-54  (IBL ambient / irradiance)
float3 N_rotated = MUL(N, envRotation);
float3 diffuse = EnvIrradiance(N_rotated) * diffuseColor * cLgtAmbient * ambientOcclusion;

// functions_pbr_lighting.fxh:328    (analytical / sun diffuse, reached via
//                                    functions_lighting_base.fxh:1005-1020)
float3 diffuse = PI * diffuseColor * radiance * nDotL * ambientOcclusion;
```

So AO multiplies **both** the ambient (IBL) and the sun's diffuse lobe, but with **two different
strengths**: the sun lobe uses `sunAOFactor = lerp(1, aoFactor, cSunAO)`
(`functions_lighting_base.fxh:217`), the ambient lobe uses `aoFactor` directly. Specular is occluded by
a *separate* path (`SampleSpecularOcclusion`, `:219`, `:848-878`) that mixes LSAO-sh and
`0.5 + 0.5*ao` (`:870`) and is scaled by `cSOIntensity` (`:875`).

The viewer's `Terrain.hlsl:1119-1121` maps 1:1 onto these two lines, so the port is a factor inserted
in two places, not a rewrite.

### 1.3 The reduction that makes the port exact

`SampleAmbientOcclusion` (`functions_lighting_base.fxh:811-844`) in full:

```hlsl
float ssao = saturate(TEXELFETCH2D(cSSAOTex, baseInput.PixelPos.xy, 0) + cSSAOOffset);   // :834
float aoFactor = CombineOcclusionFactors(inputAO, ssao);                                  // :839
      aoFactor = CombineOcclusionFactors(aoFactor, lsao);                                 // :840
      aoFactor = lerp(1.0, aoFactor, cAOIntensity);                                       // :841
```

with `CombineOcclusionFactors(a,b) = lerp(min(a,b), a*b, 0.5)` (`:705-714`).

`inputAO = 1 - selfAO` and `selfAO` is written **only** inside
`#ifdef HI_QUALITY_SELF_AO_ENABLED` (`terrain.fxh:980-1028`) and
`#ifdef LOW_QUALITY_SELF_AO_ENABLED` (`:1030-1054`), both commented out at `terrain.fxh:46-47`; a grep
over all 89 `.fx` and 67 `.fxh` finds no other definition of either macro (4 hits, all inside
`terrain.fxh`). `selfAO` is initialised to `0.0` at `terrain.fxh:941`. Therefore `inputAO = 1`, and
because `min(1,x) = x` for `x` in `[0,1]`, `CombineOcclusionFactors(1, ssao) = ssao` exactly
(derived, not a measurement: both `min(1,ssao)` and `1*ssao` are `ssao`, so their `lerp` is `ssao`).

**Exact terrain AO on a shipped variant:**

```
aoFactor = lerp(1, lerp(min(ssao, lsao), ssao * lsao, 0.5), cAOIntensity)
```

Two honest caveats: (a) the FXO variant define set was not dumped, so a variant *could* define
`LOW_QUALITY_SELF_AO_ENABLED` and change `inputAO`; (b) `cAOIntensity` is game data
(`<AOIntensity>`), so it is not folded to 1.

### 1.4 `cSSAOOffset` — the engine's own off switch

`constants.fxh:89-90`:

```hlsl
float cSSAOOffset;   // SSAO enabled (offset = 0) or disabled (offset = 1)
```

Writer: `cbPerFrame+0xC4`, store `141e67df6 MOVSS dword ptr [RDI + 0xc4],XMM0`
(`docs/anno1800/engine/DECODE-CBPERFRAME-POST.md:232`, `:320`) — 0 when the pass runs, 1 when it does
not. With no `cSSAOTex` bound the fetch reads 0, so `saturate(0 + 1) = 1` and SSAO is neutral. The
viewer already sets `cSSAOOffset = 1` for the shipped effects
(`src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedPlants.cs:532-534`). **Any port must keep this
switch**, because it is how the engine disables SSAO without recompiling.

### 1.5 exe addresses (Anno 1800)

| what | address | evidence |
|---|---|---|
| the SSAO pass record | `0x141c393f0` → `0x141dc28d0` (1805 B), renderer index **7**, record 3 of compute pass `0x12` | `docs/anno1800/engine/ENGINE-PASS-INVENTORY.md:199`, `:330`, `:458-460` |
| `cbSSAOGlobal` writer (uploads `0x58` B) | `0x141dc4120` | `ENGINE-AA-SSAO-BLOOM.md:513-519` (`renderer.c:290434`, `:290552`) |
| SSAO define injector (threads 16x16, `NUM_DIRECTIONS`/`NUM_STEPS`/`KERNEL_RADIUS` from `CEngineSettings+0x154/+0x158/+0x15c`) | `0x141da3ee0` | `ENGINE-AA-SSAO-BLOOM.md:450-467` |
| quality preset that fills those three (+`USE_ADAPTIVE_SAMPLING`) | `0x14f8db933` .. `0x14f8dba15` | `ENGINE-AA-SSAO-BLOOM.md:470-509` |
| LSAO probe-volume placement rule | `0x141ef6ae0` | `src/IslandEditor.Viewer/Passes/OcclusionProbeVolume.cs:66` |
| LSAO volume layer count 7 | `cmp r12d,7` at `0x141ef7471`, literal 7 at `0x141efb03a` | `OcclusionProbeVolume.cs:71-72` |
| `cLSAOFactor = 1`, `cLSAOMaximum = 0.75` (grid-object ctor) | `+0x134` at `0x141e87492`, `+0x138` at `0x141e8749c` | `src/IslandEditor.Viewer/Rendering/Dx12Viewer.OcclusionVolume.cs:18-19` |
| `cProbeFading = (60, 8)` | literals at `0x141e67e8d`, `0x141e67e97` | `Dx12Viewer.OcclusionVolume.cs:21-22` |

**Does retail run SSAO?** Yes whenever `Lighting` (engine-settings slot 1) is >= 1, at
8 directions x 4 steps, KERNEL_RADIUS 4 on the top two levels (`ENGINE-AA-SSAO-BLOOM.md:505-509`,
`:920-925`). A viewer implements the Ultra set, which is the only fully specified one.

---

## 2. The exact math to port

### 2.1 SSAO — `data/shaders/fx/ambient_ssao.fx`, six compute techniques (`:408-454`)

Constants block `cbSSAOGlobal` = 18 floats / `0x58` B (`constants_ssao.fxh:10-30`); per-draw block
`cbSSAOPerDraw` = `float4 cJitter; float2 cOffset; float cSliceIndex;` (`constants_ssao.fxh:34-39`).

**Pass 1 `csLinearizeDepth` (`:12-22`)**

```hlsl
[numthreads(SSAO_THREAD_GROUPS_X, SSAO_THREAD_GROUPS_Y, 1)]   // 16x16, 0x141da3ee0
float depth = LOADDEPTH(cDepthBuffer, dtID.xy);               // :18
cOutViewDepthTex[dtID.xy] = 1.0 / (depth * cLinearizeDepth0 + cLinearizeDepth1);   // :21
```

`cLinearizeDepth0 = 1/far - 1/near`, `cLinearizeDepth1 = 1/near`
(`ENGINE-AA-SSAO-BLOOM.md:531-532`, `renderer.c:290399-290400`). **Derived check** against the
viewer's own projection (`src/IslandEditor.Viewer/Window/Camera.cs:259-263`: M34 = far/(far-near),
M44 = 0, so `w = z_view`): `depth = far/(f-n) - n*f/((f-n) z)`, hence
`1/(depth*(1/f-1/n) + 1/n) = z_view` exactly. The formula ports unchanged; only `near`/`far` come from
`Camera.NearPlane`/`FarPlane` (`Camera.cs:226`, `:235`), which are viewer rules.

**Pass 2 `csDeInterleaveDepth` (`:26-68`)** — 8 slices per dispatch, two dispatches:

```hlsl
float2 texCoords = dtID.xy * 4.0 + (cOffset + 0.5);   // :52  cOffset = (0.5,0.5) then (0.5,2.5)
texCoords *= cInvFullRes;
float4 Z0 = GATHERTEXTURE2D_R(cLinearDepthTex, cPointClampSampler, texCoords);            // :56
float4 Z1 = GATHERTEXTURE2D_R_OFFSET(cLinearDepthTex, cPointClampSampler, texCoords, int2(2,0)); // :57
// :60-67  slice 0..7 of this dispatch = Z0.w, Z0.z, Z1.w, Z1.z, Z0.x, Z0.y, Z1.x, Z1.y
```

The gather order is MSDN's `(-,+),(+,+),(+,-),(-,-)` (`:55`); the slice index is added by the caller
(`cSliceIndex` = 0 then 8, `:59`).

**Pass 3 `csAOCompute` (`:129-233`)** — the kernel, quarter resolution:

```hlsl
float2 fullResPixelCoords = dtID.xy * 4.0 + cOffset;                    // :133
float2 texCoords = ((dtID.xy * 4.0) + 0.5) * cInvFullRes;               // :137 (the 0.5 matters, :135-136)
float3 posVS = SampleQuarterResPosVS(texCoords);                        // :141
// normals: TEXELFETCH2D(cSceneNormalsBuffer, fullResPixelCoords, 0).xyz   :160
normalsWS = normalsWS * 2.0 - 1.0;                                      // :164  world-space, encoded *0.5+0.5
float3 normalsVS = normalize(MUL(float4(normalsWS, 0), cMtxView).xyz);  // :167
AORadiusDesc radiusDesc = GetAORadiusDesc(posVS.z);                     // :172
if (radiusDesc.RadiusPixels < 1.0 || posVS.z >= cProjDesc.y - 3) { out = 1.0; return; }  // :176-180
float stepSizePixels = (radiusDesc.RadiusPixels / 4.0) / (NUM_STEPS + 1);               // :187
float4 rand = cJitter;                                                  // :190
const float alpha = 2.0 * PI / NUM_DIRECTIONS;                          // :192
for (dirIndex = 0; dirIndex < NUM_DIRECTIONS; ++dirIndex) {              // :198
    float2 direction = RotateVec2D(float2(cos(alpha*dirIndex), sin(alpha*dirIndex)), rand.xy);  // :203
    float rayPixels = (rand.z * stepSizePixels + 1.0);                  // :206
    // first step -> smallScaleAO  (:208-214)
    float2 snappedUV = round(rayPixels * direction) * cInvQuarterRes + texCoords;            // :209
    smallScaleAO += ComputeAO(posVS, normalsVS, SampleQuarterResPosVS(snappedUV), radiusDesc);
    rayPixels += stepSizePixels;
    // steps 1..NUM_STEPS-1 -> largeScaleAO  (:216-224), same two lines
}
ao = smallScaleAO * cSmallScaleAOFac + largeScaleAO * cLargeScaleAOFac;  // :227
ao /= (NUM_DIRECTIONS * NUM_STEPS);                                     // :229
cOutQuarterSizeAOTex[uint3(dtID.xy,0)] = saturate(1.0 - ao * 2.0);      // :232
```

```hlsl
// :105-111
float3 SampleQuarterResPosVS(float2 uv) {
    float depthVS = SAMPLETEXTURE2DARRAY_LOD(cDeInterleavedDepthTex, cPointClampSampler, uv, cSliceIndex, 0);
    return float3((cUVToView0 * uv + cUVToView1) * depthVS, depthVS);
}

// :118-125
float ComputeAO(float3 posVS, float3 normalsVS, float3 sampleVS, AORadiusDesc radiusDesc) {
    float3 v = sampleVS - posVS;
    float VdotV = dot(v, v);
    float NdotV = dot(normalsVS, v) * rsqrt(VdotV);
    return saturate(NdotV - cNDotVBias) * saturate(VdotV * radiusDesc.NegInvRadius2 + 1.0);
}

// :80-101
void ScaleAORadius(inout AORadiusDesc d, float s) { d.RadiusPixels *= s; d.NegInvRadius2 *= 1.0/(s*s); }
AORadiusDesc GetAORadiusDesc(float depthVS) {
    AORadiusDesc d; d.RadiusPixels = cRadiusToScreen / depthVS; d.NegInvRadius2 = cNegInvRadius2;
    ScaleAORadius(d, max(1.0, cBackgroundRadiusPixels / d.RadiusPixels));   // :95
    ScaleAORadius(d, min(1.0, cForegroundRadiusPixels / d.RadiusPixels));   // :98
    return d;
}
```

`cUVToView0 = (2/abs(m11), -2/abs(m22))`, `cUVToView1 = (-1/abs(m11), 1/abs(m22))`
(`renderer.c:290442-290446`). **Derived check** against `Camera.cs:259-263` (m11 = h/aspect,
m22 = h): `xVS = (2u-1)/m11 * z` and `yVS = (1-2v)/m22 * z`, i.e. exactly
`(cUVToView0*uv + cUVToView1)*z` with those two pairs. Port unchanged.

**Pass 4 `csAOReInterleave` (`:237-249`)**

```hlsl
uint2 offset = fullResPixelPos & 3;
uint arraySlice = offset.x + offset.y * 4;                    // :242
float ao = TEXELFETCH2DARRAY(cDeInterleavedAOTex, fullResPixelPos >> 2, arraySlice, 0);   // :245
cOutAOZTex[dtID.xy] = float2(ao, TEXELFETCH2D(cLinearDepthTex, fullResPixelPos, 0));      // :248
```

**Passes 5/6 `csAOBlurX`/`csAOBlurY` (`:381-403`)** — cross-bilateral, `USE_DEPTH_SLOPE 1` (`:253`):

```hlsl
// :266-276
float CrossBilateralWeight(float r, float sampleDepth, float depthSlope, BlurCenterData c) {
    const float blurSigma = ((float)KERNEL_RADIUS + 1.0) * 0.5;
    const float blurFalloff = 1.0 / (2.0 * blurSigma * blurSigma);
    sampleDepth -= depthSlope * r;
    float deltaZ = (sampleDepth - c.Depth) * c.Sharpness;
    return exp2(-(r*r*blurFalloff) - (deltaZ*deltaZ));
}
// :293-338  ProcessRadius + ProcessRadius2: centre tap r=0, then +deltaUV and -deltaUV,
//           the 1-tap slope probe, then r=2..KERNEL_RADIUS. Adaptive path (:295-314) samples
//           r <= KERNEL_RADIUS/2 with the point sampler and the rest at (r+0.5) with the linear one.
// :342-347
float GetSharpness(float depthVS) {
    float lerpFac = (depthVS - cBlurSharpnessNearDepth) / (cBlurSharpnessFarDepth - cBlurSharpnessNearDepth);
    return lerp(cBlurSharpnessNear, cBlurSharpnessFar, pow(saturate(lerpFac), 0.5));
}
// :394-403  csAOBlurY, the only nonlinear step of the whole chain:
cOutAOZTex[dtID.xy] = float2(pow(saturate(ao), cPowerExponent), depth);
```

**Constant values (all from the exe, none chosen):**

| field | value | evidence |
|---|---|---|
| `cNDotVBias` | **0.2** | `ENGINE-AA-SSAO-BLOOM.md:535` (`renderer.c:290497`), literal `0x14550d604` |
| `cPowerExponent` | **2.0** (clamped <= 6) | `:536` (`renderer.c:290487`) |
| `cBlurSharpnessFar` | **12.0** (3*4) | `:537` (`renderer.c:290502`) |
| `cBlurSharpnessNear` | **120.0** (10*3*4) | `:538` (`renderer.c:290507`) |
| `cBlurSharpnessNearDepth` | `(far-near)*0.05 + near` | `:539` |
| `cBlurSharpnessFarDepth` | `(far-near)*0.2 + near + 1e-6` | `:540` |
| `cSmallScaleAOFac` | **2.5** | `:541` (`renderer.c:290526`) |
| `cLargeScaleAOFac` | **1.25** | `:542` (`renderer.c:290538`) |
| `cForegroundRadiusPixels` | `cRadiusToScreen / max(1e-6, near, 0.05*far*0.2)` | `:543` |
| `cBackgroundRadiusPixels` | `cRadiusToScreen / max(1e-6, 2*near, 0.35*far*0.4)` | `:544` |
| world radius | **0.5** = `CEngineSettings+0x128`(2.0, `renderer.c:34435`) * 0.25 (`0x14550d614`), halved when `USE_ADAPTIVE_SAMPLING` is off | `:549-562` |
| `cNegInvRadius2` | `-1/radius^2` (= -4.0 at radius 0.5) | `:533` (`renderer.c:290456`) |
| `cRadiusToScreen` | `radius * 0.5 * abs(m22) * H` | `:534` (`renderer.c:290458`) |
| `NUM_DIRECTIONS`, `NUM_STEPS`, `KERNEL_RADIUS`, `USE_ADAPTIVE_SAMPLING` | 8, 4, 4, 1 (Lighting level 2/3); medium = 6, 2, 2, 0 | `:505-509` |
| `cOffset` | `(0.5, 0.5)` then `(0.5, 2.5)` | `ambient_ssao.fx:52` |
| `cSliceIndex` | 0 then 8 | `ambient_ssao.fx:59` |
| `cJitter` | **NOT FOUND** as a producer; the shipped file carries its own deterministic fallback, `float4 rand = float4(1,0,1,1);`, commented out at `ambient_ssao.fx:189` | §6 |

### 2.2 LSAO — `functions_lighting_base.fxh:718-782`

```hlsl
// :718-732
float3 GetProbeSampleCoords(float3 positionWS, float3 normalWS) {
    float3 samplePosWS = (positionWS + normalWS * PROBE_SAMPLE_OFFSET);      // :721  offset = 1.0 (:8 of functions_probe.fxh)
    float  terrainHeight = SampleTerrainHeightMap(samplePosWS) - 0.5;        // :724
    float3 samplePosGS = float3(samplePosWS.x, samplePosWS.z, samplePosWS.y - terrainHeight);  // :725
    float3 texCoords = (samplePosGS - cProbeTexOriginGS) * cProbeTexSizeRec; // :727
    texCoords.z = max(texCoords.z, 0.0);                                     // :729
    return texCoords;
}

// :737-782
float SampleLSAO(float3 positionWS, float3 normalWS, float3 probeCoords, float probeFactor) {
    float4 shOcclusion = SAMPLETEXTURE3D_LOD(cOcclusionProbeTex, cLSAOSampler, probeCoords, 0);  // :743
    shOcclusion = shOcclusion * OCCLUSION_SH_RANGE;                    // :745  float4(3.0,1.6,1.6,1.6)
    const float directionDamping = 1.0 / sqrt(3.0);                    // :760
    shOcclusion.yzw *= directionDamping;                               // :762
    float4 shBasis = float4(1 / sqrt(3.0), normalWS.x, normalWS.y, normalWS.z);   // :765
    float occlusionAmount = dot(shBasis, shOcclusion);                 // :769
    occlusionAmount *= (1.0 / shBasis.x) * cLSAOFactor;                // :776
    occlusionAmount = min(occlusionAmount, cLSAOMaximum);              // :777
    return saturate(1.0 - (occlusionAmount * probeFactor));            // :779
}
```

`probeFactor = saturate((cProbeFading.x - distance(positionWS.xz, cCamLookAt.xz)) / cProbeFading.y)`
(`functions_lighting_base.fxh:210-213`) — the LSAO fades out with camera distance; `cProbeFading =
(60, 8)` for this engine (`Dx12Viewer.OcclusionVolume.cs:22`).

`cLSAOSampler` (`constants.fxh:364-373`): LINEAR, `AddressU/V = WRAP`, `AddressW = BORDER`,
`BorderColor = TRANSPARENT_BLACK` — the volume's x/z wrap and the height axis borders to "no
occlusion". The coordinate layout (`:725`, `:727`) is `(worldX, worldZ, heightAboveTerrain)`, which is
why the wrap/border split is on U/V/W in that order.

Container format used by the viewer today: `R8G8B8A8_SNorm`, 7 layers, one texel per world unit,
values stored as `value / (3, 1.6, 1.6, 1.6) * 127` (`Dx12Viewer.OcclusionVolume.cs:103-104`,
`OcclusionProbeVolume.cs:74-76`, `:89-102`). That divisor is the engine's own: `0x14550f720` /
`0x14550f7f0` (cited at `OcclusionProbeVolume.cs:74`), the same `OCCLUSION_SH_RANGE` the shader
multiplies back at `functions_probe.fxh:11` / `functions_lighting_base.fxh:745`.

### 2.3 Specular occlusion (optional, same pass, same texture)

`SampleSpecularOcclusion` (`functions_lighting_base.fxh:848-878`) uses the LSAO volume again in the
reflection direction (`SampleLargeScaleSpecOcclusion`, `:786-806`, `dirBoost = 2.0` at `:793`),
combines `so = CombineOcclusionFactors(inputSO, lsso)` then `CombineOcclusionFactors(so, 0.5+0.5*ao)`,
and scales by `cSOIntensity` (`:875`). The viewer's `envSpecular`
(`Terrain.hlsl:1141`) is where it would multiply. **Not part of step 1**: `cSOIntensity` is
overridden to 0 by the engine when `[0x1462bc6e8]+0x140 != 0` (`DECODE-CBPERFRAME-POST.md:231`) and
its shipped value in the other branch is UNKNOWN (§6).

---

## 3. Resources the viewer must create

### 3.1 SSAO (only if rank 2 is taken)

Sizes and formats are the engine's descriptors, `0x141eb0410` in
`ENGINE-AA-SSAO-BLOOM.md:639-656`; format ids decoded in `ANNO1800-RENDER-FORMAT-IDS.md:31`, `:35`,
`:24`, `:73`.

| RT name | dims | format id → DXGI | engine flags |
|---|---|---|---|
| `SSAO_VIEW_DEPTH` (`0x14520c620`) | 2D, full res `W x H` | `0x12` → **R16_FLOAT** | `0x10001` |
| `SSAO_QUARTERSIZE_VIEW_DEPTH_ARRAY` (`0x14520c640`) | 2D array, `ceil(W/4) x ceil(H/4)`, **16 slices** | `0x12` → **R16_FLOAT** | `0x100001` |
| `SSAO_QUARTERSIZE_AO_TEX_ARRAY` (`0x14520c548`) | 2D array, `ceil(W/4) x ceil(H/4)`, **16 slices** | `0x0b` → **R8_UNORM** | `0x100001` |
| `SSAO_Z_TEX_0` (`0x14520c588`) | 2D, full res | `0x16` → **R16G16_FLOAT** | `0x10001` |
| `SSAO_Z_TEX_1` (`0x14520c5a8`) | 2D, full res (blur ping-pong) | `0x16` → **R16G16_FLOAT** | `0x10001` |

`RWTexture2DArray` UAVs are bound one slice at a time in the shipped code — the eight separate
`cOutQuarterSizeViewDepthTex0..7` UAVs (`constants_ssao.fxh:62-69`) are the engine's abstraction
limitation, exactly as the comment says; a viewer binds the whole array. `R8_UNORM` as a UAV requires
typed load/store support (D3D12 tier 1+); if that is a problem, say so and report the deviation — do
not silently switch to R16F, because the AO quantisation is part of the engine's look.

Memory at 1920x1080: full-res R16F x3 = 12.44 MB (4.15 MB each); quarter res (480x270) R16F x16 =
3.96 MB and R8 x16 = 1.98 MB; total about 18.4 MB. Arithmetic from the descriptors above.

### 3.2 LSAO (rank 1 — nothing to create)

Everything exists already, built by `OcclusionProbeVolume.Sum/Encode` and uploaded by
`Dx12Viewer.UploadOcclusionVolume` (`Dx12Viewer.OcclusionVolume.cs:101-137`), with its SRV writer at
`:139-148`. What is missing is only: (a) an SRV **in the viewer's terrain heap**, (b) a sampler,
(c) ten constant dwords, (d) the shader block.

### 3.3 Which existing viewer resources can feed AO

| need | resource that exists | state | feeds |
|---|---|---|---|
| view depth | `_depth`, `R32_Typeless` + `D32_Float` DSV (`Dx12Viewer.cs:1166-1180`), already SRV'd as `R32_Float` at heap slot 7 for the water (`WaterPass.cs:16-17`) | exists | **SSAO only** |
| world normals | **none.** The viewer renders single-pass forward into the MSAA colour + depth; there is no normal target and no z-pre-pass (`Dx12Viewer.Frame.cs:486-495` binds one RTV and one DSV) | **missing** | **SSAO only** |
| shadow depth | `RT_SHADOW_DEPTH` at t6 (`Terrain.hlsl:118`, written by `Passes/ShadowPass.cs` + `ShadowPass.Gpu.cs`) | exists | **not usable**: it is light-space depth, not view depth |
| probe volume | `_occlusionVolume` 3D, 7 layers, `R8G8B8A8_SNorm` (`Dx12Viewer.OcclusionVolume.cs:104`) | exists; SRV'd only into the *shipped* heap at `Srv(22)` (`Dx12Viewer.ShippedPlants.cs:417-418`) | **LSAO** |
| terrain height for `GetProbeSampleCoords` | `_propHeightTexture`, `R32_Float`, world heights, with `_heightRecX/_heightRecZ` (`Dx12Viewer.Props.cs:1207-1238`; the UV rule is the shipped `functions_terrain.fxh:218-221`, comment at `:1230-1231`) | exists | **LSAO** |
| AO / sun-AO / spec-AO strengths | `_terrain.SunAO / AOIntensity / SOIntensity` already parsed and uploaded to the shipped block (`Dx12Viewer.ShippedPlants.cs:542-545`) | exists | both |

Note for SSAO: `ChooseMsaaSamples` defaults to **1** (`Dx12Viewer.cs:198-223`), so the depth SRV is a
plain 2D texture. With `--msaa 4/8` the depth resource is multisampled and **cannot** be read by the
compute chain; the pass must then be reported as unavailable, not silently skipped.

---

## 4. Where it runs in the frame, and how it reaches the terrain PS

### 4.1 LSAO: no pass, no barrier

LSAO is a texture the terrain pixel shader reads. The volume is static per island (rebuilt only when
the prop set changes) and already ends its upload in `PIXEL_SHADER_RESOURCE`
(`Dx12Viewer.OcclusionVolume.cs:126`). So the whole change is inside the terrain pass:

* shader: sample `cOcclusionProbeTex` + the two AO terms in `Terrain.hlsl` (§2.2);
* binding: one new descriptor range;
* constants: ten dwords in the existing `cbScattering` CBV (51 and 55..63).

### 4.2 SSAO: a pre-pass, then compute, then the same draw reads the result

The engine's order is `pass 0x12 record 3` — compute, **before** lighting, writing `cSSAOTex` (`t10`)
which every lit shader samples (`ENGINE-AA-SSAO-BLOOM.md:940`). Its input is the z/normal pre-pass:
`terrain.fxh:2238-2258` technique `TerrainNormalsDepth`, writing `RTT_NORMALS`, whose PS is
`psTerrainNormalsDepth` (`terrain.fxh:1736-1766`):

```hlsl
// terrain.fxh:1760-1764
float3 faceNormal = normalize(cross(ddx(input.PositionWS), ddy(input.PositionWS)));
output.Normal.rgb = saturate(faceNormal * 0.5 + 0.5);   // world space, *0.5+0.5
output.Normal.a   = 1;
// state block: terrain.fxh:2072-2082, ZEnable/ZWriteEnable TRUE, ColorWriteEnable = 0x7 (RGB only)
```

That is important and cheap: the SSAO normal input is the **geometric face normal from screen-space
derivatives**, not the material normal, so no extra vertex attribute or normal-map plumbing is needed.

Required viewer order (all inside `RecordFrame`):

```
1. clear scene colour + depth (Dx12Viewer.Frame.cs:486-491)
2. NEW   depth+normal pre-pass: terrain (and props) into an RTT_NORMALS-equivalent
         target (world normal*0.5+0.5; its DXGI format is UNKNOWN, see §6) + the SAME depth target
3. barrier: _depth  DepthWrite -> NonPixelShaderResource   (compute never reads a bound DSV)
4. six compute dispatches (ambient_ssao.fx techniques) -> SSAO_Z_TEX_1
5. barrier: SSAO_Z_TEX_1  UnorderedAccess -> PixelShaderResource ; _depth back to DepthWrite
6. existing opaque phase (terrain + props) reads the AO at its new slot
7. existing water transition (Dx12Viewer.Frame.cs:590-595) is unchanged
```

Barriers 3 and 5 are the only state changes; the existing water path already proves the pattern
(`Transition(_depth, ref _depthState, ResourceStates.PixelShaderResource)` at
`Dx12Viewer.Frame.cs:590`, back to `DepthWrite` at `:594`).

The pre-pass makes the draw order mandatory: the opaque phase's own depth writes become redundant
(`DEPTH_EQUAL`-style test), which is a second behavioural change to review. **This is why rank 2 is
not the first step.**

### 4.3 How it reaches the terrain PS — the root-signature budget, exactly

`Dx12Viewer.Pipelines.cs:29-75`:

```
param 0  RootConstants(0, 0, 60)                       root cost 60   (b0, 60 dwords)
param 1  one table, ranges:
           t0..t22   SRV x23  heap 0..22
           t23..t24  SRV x2   heap 24..25
           t26..t28  SRV x3   heap 27..29
           space1 t0..t127    heap MaterialMapSlot(34)..+127
                                                       root cost 1    (tables cost 1, ranges are free)
param 2  root CBV b2 (cbScattering)                    root cost 2
param 3  CBV table b3 (tint)                           root cost 1
                                                       -----------
                                                       64 / 64        (comment at Pipelines.cs:73)
```

Consequences, each with its evidence:

1. **A new range inside param 1 costs nothing.** Free descriptor: **heap slot 26** — the gap left
   because `t25` "is not declared" (`Pipelines.cs:59`), and the heap is
   `MaterialMapSlot + MaterialMapSlots + 2` entries (`Dx12Viewer.cs:926`) so the slot exists. So
   declare the AO texture in the viewer's `Terrain.hlsl` at **`register(t25)`** (the engine's `t10`
   is taken by `irradiance1` here, `Terrain.hlsl:123`) and add
   `new DescriptorRange1(ShaderResourceView, 1, 25, 0, 26, DescriptorsVolatile | DataVolatile)` to the
   existing table. **Zero root words.**
2. **Do not add a seventh root parameter / second table.** `WaterPass.cs:77-81` records that growing
   the terrain signature to a seventh SRV table made the terrain PSO fail with `E_INVALIDARG`; the
   water got its own signature instead.
3. **A new constant must go into `b2`, not `b0`.** `b0` has 60 of 64 dwords and all 60 are written
   (`Dx12Viewer.Frame.cs:542`, `BuildConstants`). `b2` is a **root CBV of 256 bytes = 64 dwords**
   (`Dx12Viewer.cs:36` `ScatteringSlotBytes = 256`; `_scattering = new float[64]`, `Dx12Viewer.cs:239`)
   while the shader declares up to dword 54 (`Terrain.hlsl:52-97`, last field
   `cTerrainSelfShadowLength`). **Dwords 55..63 are free, zero-initialised and written every frame**,
   and **dword 51 is an explicit pad already declared in the shader** (`float cBumpPad;`,
   `Terrain.hlsl:90`, written as 0 at `Dx12Viewer.PostEffects.cs:157`) — so there are **ten** free
   dwords. Ten fields:

   | dword | viewer field | shipped source |
   |---|---|---|
   | 51 | `cSunAO` (replaces the pad `cBumpPad`) | `constants.fxh:100`, from `<SunAO>` |
   | 55 | `cLSAOFactor` | `constants.fxh:191`, value 1 (`0x141e87492`) |
   | 56 | `cLSAOMaximum` | `constants.fxh:189`, 0.75 (`0x141e8749c`) |
   | 57 | `cAOIntensity` | `constants.fxh:101`, from `<AOIntensity>` |
   | 58 | `cSSAOOffset` | `constants.fxh:90`, 1 when no SSAO pass |
   | 59, 60 | `cProbeFading` (fade distance, falloff) | `constants.fxh:192`, (60, 8) |
   | 61..63 | `cProbeTexSizeRec` (1/sizeX, 1/sizeZ, 1/layers) | `constants.fxh:190` |

   `cProbeTexOriginGS` (`constants.fxh:188`) does **not** fit and is not needed: the volume is built
   from the world origin, which is already the viewer's documented rule
   (`Dx12Viewer.OcclusionVolume.cs:159-160`). Keep that comment and the omission line when porting.
4. **The sampler is free.** Static samplers cost no root words; `s0..s5` are in use
   (`Pipelines.cs:77-175`, six `StaticSamplerDescription` at registers 0..5; `Terrain.hlsl:106-212`),
   so `cLSAOSampler` goes to **`s6`** with `AddressW = Border`,
   `BorderColor = TransparentBlack` (`constants.fxh:364-373`). For SSAO's point/linear pair use
   `s6`/`s7` the same way.

---

## 5. Ranked first steps, and how to prove each one

Deterministic frame (the flags the project uses for a still):

```powershell
dotnet build
$v = "src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll"
dotnet $v "<game>" moderate_l_01 --screenshot before.png --size 1280x720 --scene-time 1000 --no-props
```

`--scene-time` is **seconds** of scene time (`src/IslandEditor.Viewer/App/Options.cs:177-180`) and it
freezes the clock (`Dx12Viewer.cs:169-174`); `--no-props` removes the prop fade (`Dx12Viewer.Props.cs:626-629`
records that `--no-props renders identical`).

### Rank 0 (no code, do this first): does the shipped path already show LSAO?

The shipped terrain effect path (`ISLAND_SHIPPED_TERRAIN=1` → `DrawShippedTerrain`,
`Dx12Viewer.Frame.cs:534-537`) runs the game's own compiled terrain shader, binds the probe volume at
`Srv(22)` (`Dx12Viewer.ShippedPlants.cs:417-418`), sets `cLSAOFactor = 1` and
`cProbeFading = (60, 8)` (`Dx12Viewer.OcclusionVolume.cs:150-161`), and keeps `LSAO` enabled in the
global define set (`Dx12Viewer.ShippedPlants.cs:114-117`). If that frame is darker in the creases
than the viewer's own terrain frame, the volume and its constants are already correct and rank 1 is a
pure shader/binding port. If it is not, the bug is in the volume, and porting it would only spread it.
Compare with `tools\measure-luma.ps1` (mean luma) and a per-pixel diff, see below. **This is a
measurement, not a conclusion: it has not been run here.**

### Rank 1 (recommended first implementation): LSAO into `Terrain.hlsl`

Smallest change that produces a visible, explainable difference:

1. `Terrain.hlsl`: `Texture3D<float4> cOcclusionProbeTex : register(t25);`
   `SamplerState lsaoSampler : register(s6);` and ten floats at dwords 51 and
   55..63 of `cbuffer Scattering`.
2. Port `GetProbeSampleCoords` + `SampleLSAO` verbatim (§2.2), with `SampleTerrainHeightMap`
   replaced by a sample of the existing `R32_Float` height texture at
   `(worldXZ + 0.5*texelWS) * recTerrainSize` (`functions_terrain.fxh:218-221`, viewer equivalent
   `Dx12Viewer.Props.cs:1230-1236`). **No `UnpackTerrainHeightSample`**: the viewer's texture stores
   world heights, the engine's stores a packed 16-bit encoding. That difference must be stated in the
   comment.
3. `aoFactor = lerp(1.0, lsao, cAOIntensity)` (with `ssao = 1` this is the exact reduction of §1.3),
   then
   `shade = EnvIrradiance(n) * ambientShare * aoFactor + PI * radiance * nDotL * selfShadow *
   lerp(1.0, aoFactor, cSunAO) + specular;`
   — the two placements of §1.2, nothing else. `cSunAO` is already parsed
   (`Dx12Viewer.ShippedPlants.cs:543`) and takes dword 51, the existing pad (§4.3 point 3), so the
   engine's two different strengths stay two different strengths
   (`functions_lighting_base.fxh:217`).
4. `Dx12Viewer.Pipelines.cs`: the one extra `DescriptorRange1` (§4.3 point 1).
5. `Dx12Viewer.Frame.cs` / `UploadScattering`: write the ten dwords; write the SRV with
   `WriteOcclusionSrv` (`Dx12Viewer.OcclusionVolume.cs:139-148`) into heap slot 26 once per island,
   exactly as the shipped heap does at `Srv(22)`.
6. Diagnostics: one `Log.Omission("RO-LSAO-TERRAIN", ...)` when the volume is null or
   `cLSAOFactor` stays 0, and keep the existing `RO-LSAO-VOLUME` line (`Dx12Viewer.OcclusionVolume.cs:98`).

Expected visual result: darkening in terrain creases, tree bases and under cliffs, **only where
`probeFactor > 0`**, i.e. within 60 world units of the look-at point (`cProbeFading.x`); beyond that
the frame must be pixel-identical.

### Rank 2: SSAO (the term the viewer is missing most of the time)

Adds the depth+normal pre-pass (§4.2), the six compute techniques (§2.1) and four targets (§3.1).
Do it only after rank 1 is accepted, because both must be combined by
`CombineOcclusionFactors` (§1.3) and adding them separately double-counts.

### Frame-diff recipe (both ranks)

```powershell
# 1. baseline, before the change (same command, same island, frozen clock)
dotnet $v "<game>" moderate_l_01 --screenshot before.png --size 1280x720 --scene-time 1000 --no-props

# 2. after the change
dotnet $v "<game>" moderate_l_01 --screenshot after.png  --size 1280x720 --scene-time 1000 --no-props

# 3. scalar check (existing tool)
powershell -File tools\measure-luma.ps1 before.png,after.png

# 4. per-pixel diff: fraction changed, and the sign of every change
powershell -NoProfile -Command @'
Add-Type -AssemblyName System.Drawing
$a=[System.Drawing.Bitmap]::FromFile((Resolve-Path before.png)); $b=[System.Drawing.Bitmap]::FromFile((Resolve-Path after.png))
$n=0;$ch=0;$darker=0;$brighter=0;$sum=0.0
for($y=0;$y -lt $a.Height;$y++){for($x=0;$x -lt $a.Width;$x++){
  $p=$a.GetPixel($x,$y);$q=$b.GetPixel($x,$y)
  $n++; $d=(($q.R+$q.G+$q.B)-($p.R+$p.G+$p.B))/3.0; if([math]::Abs($d) -gt 1.0){$ch++; if($d -lt 0){$darker++}else{$brighter++}}; $sum+=$d }}
"{0}: {1:P2} changed, {2:P2} darker, {3:P2} brighter, mean delta {4:0.00}" -f "after-vs-before",($ch/$n),($darker/$n),($brighter/$n),($sum/$n)
'@
```

Acceptance for rank 1, stated so it cannot be "looks right":

* the diff is **localised** (creases/cliff feet), not a global darkening — a global shift means the
  `probeFactor` or `cAOIntensity` is wrong, or the volume's range is applied twice;
* **every** changed pixel is darker (`brighter` must be 0); the cavity-AO port was accepted on the
  same criterion (`docs/audit/RENDER-GAPS-2026-11-10.md:33`, `:127`);
* the far field (beyond `cProbeFading.x = 60` from the look-at) is bit-identical;
* `events.jsonl` gains only the new omission **code** and no uncoded `RO-OTHER`, checked with
  `python -I tools/omission_baseline.py compare --since <run start> --baseline docs/audit/OMISSION-BASELINE-<date>.json`;
* then the population gates of `AGENTS.md` (reader audit, `--dump-props`, one frame per island, one
  render per world size) — one island is a smoke check, not acceptance;
* `--debug-device` on the affected workflow: zero ERROR/CORRUPTION, or the run states the layer could
  not start and the gate is **not** reported as passed.

---

## 6. What is unknown

| gap | what was tried / where the state stands |
|---|---|
| **`cJitter` producer** | `cbSSAOPerDraw` has the field (`constants_ssao.fxh:36`) and `ambient_ssao.fx:190` reads it, but `ENGINE-AA-SSAO-BLOOM.md:546-547` lists only `cOffset`/`cSliceIndex` values. The engine likely writes it next to `cOffset` inside the 6-technique sequence; the writer was not traced. **Do not invent it**: if rank 2 is implemented, use the shipped file's own fallback `float4 rand = float4(1,0,1,1)` (`ambient_ssao.fx:189`) and print a `RenderOmission` naming that line. |
| **`cSSAOOffset` / `cAOIntensity` numeric values in a running frame** | both are `cbPerFrame` members whose names are not strings; `DECODE-CBPERFRAME-POST.md:320` proves the `+0xC4` store but not the two flag tests immediately before it (that document records them as "when both flag tests pass", without their addresses). `cAOIntensity` comes from `<AOIntensity>` (`ShippedPlants.cs:544`) — using the ambient document is the only non-invented source. |
| **`cSOIntensity` shipped value** | `+0xE8` is forced to 0 when `[0x1462bc6e8]+0x140 != 0` (`DECODE-CBPERFRAME-POST.md:231`); the other branch's value is not recovered. So specular occlusion stays at its `<SpecOcclusionIntensity>` value and its correctness is unproven. |
| **`cProbeTexOriginGS`** | not recovered as a value; the viewer substitutes world origin and prints it (`Dx12Viewer.OcclusionVolume.cs:159`). Fits in no free dword either (§4.3 point 3). |
| **Whether a shipped FXO terrain variant defines `LOW_QUALITY_SELF_AO_ENABLED`** | no `.fx`/`.fxh` defines it (4 grep hits, all in `terrain.fxh`), but the FXO variant define sets were not dumped. If one does, `inputAO != 1` and the reduction of §1.3 changes for that variant only. |
| **`RenderFormat` id → DXGI for `0x0b` as a UAV** | `ANNO1800-RENDER-FORMAT-IDS.md:73-75` maps `0x0b` = `RF_R8`; the engine's own RF→DXGI switch was not read, so `R8_UNORM` (typed UAV) is the name-based inference, not a proven DXGI flag. |
| **`cSampleCount` of the depth the SSAO reads with MSAA on** | `ambient_ssao.fx:15-19` has an `MSAA_ENABLED` branch (`LOADDEPTHMS`), but the viewer's default is 1 sample (`Dx12Viewer.cs:198-223`), so the MSAA path is untested here. |
| **the DXGI format of `RTT_NORMALS`** (the SSAO normal input) | the shader declares `Texture2D<float3> cSceneNormalsBuffer` (`constants_ssao.fxh:50`); the render-target table in `ENGINE-AA-SSAO-BLOOM.md:321` holds names, not formats, and the RT-descriptor walk for `RTT_NORMALS` was not done. Any 16-bit/8-bit 3-channel UNORM works for the *encoding* (`*0.5+0.5`), but the format must be chosen explicitly and printed, not assumed. |
| **Which object `0x1462bc798` is** (the LSAO/AO source object) | unresolved in `DECODE-CBPERFRAME-POST.md:302-305`; it does not block either port, because every value used here has a writer address. |
| **the ambient `<SSAOStrength>/<SSAORadius>/<SSAOBlurRadius>/<SSAOFadeout>` tags (7 documents)** | class A in `docs/audit/DELIVERY-LIGHTING-2026-11-10.md:102` (unread, consumer not traced). The SSAO constants above come from the **exe**, not these tags. Do not wire them in without the consumer: they may be dead like the `SCAO*` tags (`ENGINE-AA-SSAO-BLOOM.md:622-637`). |

---

## 7. One-paragraph summary for the implementer

Retail terrain AO is a product of the screen-space SSAO chain (`ambient_ssao.fx`, pass `0x12`
record 3, `0x141c393f0 → 0x141dc28d0`, 8x4 taps, radius 0.5, bias 0.2, `saturate(1-2*ao)` then
`pow(ao, 2)`) and the LSAO probe volume (SH4 in `cOcclusionProbeTex`, `OCCLUSION_SH_RANGE` 3/1.6,
`cLSAOFactor` 1, `cLSAOMaximum` 0.75), merged by
`CombineOcclusionFactors = lerp(min, mul, 0.5)` and applied to both the IBL ambient
(`functions_pbr_lighting.fxh:54`) and the sun diffuse (`:328`, scaled by `cSunAO`). The viewer already
has the volume, its constants, the terrain height map and the depth buffer; what it lacks is a
depth+normal pre-pass for SSAO and any AO term at all in its own terrain shader. Start with LSAO,
which needs one descriptor range (heap slot 26, `t25`, zero root cost), one border sampler (`s6`),
ten dwords in `cbScattering` (51 and 55..63), and two lines in `Terrain.hlsl:1119-1121`.
