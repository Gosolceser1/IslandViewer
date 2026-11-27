# Shader source map — every viewer shader function ↔ the shipped HLSL

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **map only.** Every row below names a shipped `file:line` in the archive's own HLSL and the
exact expression at that line. Nothing here is inferred from bytecode or from "how a game would do
it". Where the shipped source does not settle something it says so.

`src\` is read-only for this task. The viewer's `Dx12Viewer.cs` is being rewritten by another
session concurrently: between the first and last pass of this map it gained `GammaToLinear`, a
per-channel tint decode and a `cToneMappingEnabled` gate, and every line number moved. The numbers
below are from the **21:08** revision; each row also quotes the viewer's expression so the reader can
match on the expression instead. Where a defect in this map has since been fixed in the viewer, the
row says so — the derivation stays, so it cannot be silently re-broken.

---

## 0. How the sources were obtained (reproducible)

```powershell
$sc   = "src\IslandEditor.Sequence\bin\x64\Release\net10.0\SequenceCore.exe"
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\shaders-src"

& $sc --find $game "data/shaders/fx/"        # 89 lines
& $sc --find $game "data/shaders/include/"   # 67 lines
# then one --extract per listed path, into $out
```

Verified result: **89 `.fx` + 67 `.fxh` = 156 files, 2,284,401 B**, all under
`%TEMP%\opencode\shaders-src\data\shaders\`. Nothing was written into the repo, and the 8.7 GB
`.fxo` cache under `data/shaders/cache/` was **not** touched.

**Correction to `docs/anno1800/engine/ENGINE-WATER.md` §0:** that section shows `--extract $game "data/shaders/fx"
<outdir>` as if it extracted a whole directory. In this build `--extract` reads
`args[2]` as **one exact path** and writes **one file** (`Program.cs:333-353`,
`extractIndex.TryFind(args[2], …)` → `File.WriteAllBytes(args[3], bytes)`). The directory form above
is therefore a loop over `--find`, not a single call. The file sizes it quotes are correct
(`water_ocean.fx` = 57,960 B, `functions_water.fxh` = 16,693 B, `constants_water.fxh` = 2,775 B).

### 0.1 Which shipped effect the engine actually binds

| viewer function | shipped entry point | file:line |
|---|---|---|
| `PSMain` (terrain) | `psTerrain` | `data/shaders/include/terrain.fxh:839` (effect `data/shaders/fx/terrain.fx`, which is a 51-line wrapper that only `#include`s it) |
| `PropPS` — `Type Plant` | `psPlant` | `data/shaders/fx/prop_plant.fx:547` |
| `PropPS` — `Type SimplePBR` | `psProp` → `psPbrDefault` → `psBaseDiffuse` | `prop_simple_pbr.fx:180` → `include/functions_pbr.fxh:144` → `include/model_common.fxh:316` |
| `PropPS` — `Type Terrain` | `psProp` | `data/shaders/fx/prop_terrain.fx:383` |
| `WaterPS` | `psWaterFFT` | `data/shaders/fx/water_ocean.fx:230` |
| tone-map block | `ToneMappingLite` | `data/shaders/fx/posteffect_aa_bloom.fx:41` (called at `:477`; non-MSAA body `psBloomCombineAA` starts `:298`, the live branch is `:405-501`) |
| colour grade (absent in viewer) | `psColorGrade` | `data/shaders/fx/posteffect_colorgrade.fx:38` |
| sky / atmosphere (absent in viewer) | `psSkyBox`, `psSkyCubeMap` | `data/shaders/fx/sky.fx:216`, `:97` |
| shadow sampling (absent in viewer) | `SampleShadowMap` → `psShadow2Obj` → `GetShadow` → `SampleCascadedShadowmap` → `SampleShadowmap` | `include/functions_lighting_base.fxh:974` → `include/functions_shadow.fxh:189` → `:196` → `:328` → `:36` |

The `Type` → effect mapping (9-entry table `0x1451fd340`) is already proven in
`docs/anno1800/engine/ENGINE-PROP-SHADING.md` §2 and is not re-derived here.

---

## 1. `PSMain` — the terrain surface

Shipped: `include/terrain.fxh:839-1732`. Effect-wide defines that shape it are in the include itself:
`BRDF_SHADOW` `:125`, `BRDF_AO` `:126`, `BRDF_FIX_NORMALMAP_LIGHT_LEAKS` `:131`,
`BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` `:134`, plus `SELF_SHADOWING_ENABLED → BRDF_SELF_SHADOW` `:121-123`.
`terrain.fx` adds nothing but `#include "../include/global.fxh"` and
`#include "../include/functions_shadow.fxh"` (`fx/terrain.fx:29-30`).

### 1.1 Row by row

| viewer | viewer expression | shipped file:line | shipped expression | difference | exact replacement |
|---|---|---|---|---|---|
| `:93` | `materialDiffuseTex.Sample(anisoWrapSampler, float3(texCoordZY, slice))` (per-pixel material path) | `include/terrain.fxh:1058-1079` | `SAMPLETEXTURE2D_ARRAY_UPSCALED(cBakedDiffTexArray, cAnisoMirrorSampler, texCoord, cTrnBakedTexArrayIndex)` | Both read a **texture array**: the engine reads the node's baked array at `cTrnBakedTexArrayIndex`, the viewer reads the shipped material array (`t16`) at the material id, with the same triplanar weights (`terrain_baking.fx:77-137`). No CPU whole-island composite. | — |
| `:94` | `albedoSrgb = baked.a > 0.5f ? baked.rgb : input.color` | — | no counterpart | **Invented.** `VSInputTerrain` (`terrain.fxh:482-487`) has only `COLOR(0..2)` carrying packed `PositionOS/Normal/Tangent/UV`; there is no vertex colour and no "no material resolved" case — `DIFFUSE_ENABLED` always samples (`:1056-1083`) and the `#else` branch is `GammaToLinear(float3(0.5))` (`:1082`). | delete the branch, or keep the fallback and print it as a viewer deviation |
| `:97` | `albedo = pow(max(albedoSrgb, 0), 2.2f)` | `include/functions.fxh:108` (`GammaToLinear`) | `AbsPow(x, ToFloat3(2.2))` | **matches** (added since the earlier draft of this map). One difference remains: the engine's baked array is YCC-compressed and is decoded *before* this pow (`terrain.fxh:1058-1075`); the viewer's material array is already RGB, so the decode is correctly absent. | — |
| `:100-115` | `tintYcc = sample; tintYcc.xz = ss(2*tintYcc.xz-1); tintYcc.xz = tintYcc.xz*0.5+0.5; ycc = tintYcc.yxz; r = y+1.402*cr; g = y-0.344*cb-0.714*cr; b = y+1.772*cb; tint = pow(max(tintRgb,0)*2, 2.2); albedo = max(albedo*tint, 0)` | `include/functions_terrain.fxh:95-126` (`UncompressTintColor`), `:102-106` (`TINT_POW2`), `:109`, `include/functions.fxh:900-913` | `ycc.xz = ss(2*sample.xz-1); ycc.xz = ycc.xz*0.5+0.5; ycc = ycc.yxz; rgb = max(YCCtoRGB(ycc),0); return GammaToLinear(rgb * 2)` | **matches line for line**, including the per-channel `float3` (an earlier draft collapsed it to one scalar — that is gone) and the `×2` *inside* the pow. Only deviation: the engine applies `saturate(albedo.rgb * tint.rgb)` (`terrain.fxh:1403`); the viewer applies `max(·, 0)`, so a tint that lifts albedo above 1 is not clamped. | `albedo = saturate(albedo * tint);` |
| `:117-119` | `EnvIrradiance(n) * albedo * cLgtAmbient` + `PI * albedo * cLgtDiffuse * max(N.L,0) * shadow` (per-pixel terrain) | ambient `include/functions_pbr_lighting.fxh:54`; sun `:328` with radiance from `include/functions_lighting_base.fxh:1005` | ambient `EnvIrradiance(MUL(N,cMtxEnvironmentRotation)) * diffuseColor * cLgtAmbient * aoFactor` (`:54`) `* GetSunCamAmbientFactor(V)` (`:58`); sun `PI * diffuseColor * radiance * nDotL * ambientOcclusion` (`:328`) with `radiance = shadow * cLgtDiffuse` (`:1005`) | Matches the ambient and sun terms, including the `PI` factor and the shadow radiance (`Dx12Viewer.cs:2830-2833`). The remaining omissions are GI, clustered point/spot and glow (§10). | — |
| `:118` | `dot(n, lightOrColor)` with `lightOrColor = normalize(terrain.LightDirection)` | `include/functions_lighting_base.fxh:1006` | `lightDirWS = -cLgtDirection.xyz` | Sign convention: the engine's `L` is **minus** `cLgtDirection`. The viewer feeds `+` the direction toward the light, which is the same vector only if `Terrain.LightDirection` is already `-cLgtDirection`. | `L = -cLgtDirection` |
| `:119` | `shade` multiplies the **whole** albedo | `include/terrain.fxh:1560` + `include/functions_lighting_base.fxh:226-283` | `litResult = ambient + GI + directional*invCloudShadowFac + point + spot + Glow` | The engine's `PbrLighting` also adds **GI**, **clustered point/spot lights** and **glow** (terrain sets `Glow = 0`, `terrain.fxh:1538`). All three are absent in the viewer. | add as `RenderOmission` rows (§10) |
| `:125` | `float cliffWeight = 0.0f;` | `include/terrain.fxh:1264` | `BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, parallaxOffset, 0.0, false, false/*true*/, invertCliff)` | Correctly disabled, and **for a better reason than the comment gives** — see §1.4: the shipped terrain call passes `sampleCliff = false`, so `psTerrain` never lerps cliff *albedo* in at all. The comment's "not decoded yet" is true but not the whole story. | keep `cliffWeight = 0`; fix the comment |
| `:126` | `cliffTex.Sample(tintSampler, input.world.xz * cliffTilingRec)` | `include/functions_terrain.fxh:333` | `texCoord = positionWS.xyz * cGritTilingRec; texCoord.xz += parallaxOffset` | The shipped cliff **albedo** is tiled with `cGritTilingRec`, not `cCliffTilingRec` (`:333` feeds `:359`) — and it is dead code (§1.4). Only the cliff *normal* uses `cCliffTilingRec` (`terrain.fxh:1104-1105`), gated on `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP` (`:1098`), which `terrain.fx` does not define. | dead slot; remove with `cliffWeight` |
| `:130` | `pow(max(albedo*shade, 0), 1/2.2)` | `include/functions.fxh:116` (`LinearToGamma`), reached from `fx/posteffect_aa_bloom.fx:465` | `AbsPow(x, 1.0/2.2)` | Matches (`AbsPow` = `pow(abs(x),e)`, `functions.fxh:29`). | — |
| `:131` | `gamma *= exposure` | `fx/posteffect_aa_bloom.fx:473` | `color.rgb *= cExposure` | Matches, **including the order** (after gamma, before the tone map). | — |
| `:132-140` | `if (toneMappingEnabled > 0.5f) { o = toneMapMaxLinear; w = toneMapWhite; p = -(w*(o-1)-o*o+o)/(w-1); above = p*(gamma-o)/((gamma-o)+p)+o; gamma = gamma > o ? above : gamma; }` | `fx/posteffect_aa_bloom.fx:41-89`, `:475-478` | `if (cToneMappingEnabled) color.rgb = ToneMappingLite(color.rgb);` with `p = -(w*(o-1.0)-(o*o)+o)/(w-1); newColor = color-o; newColor = p*newColor/(newColor+p); newColor += o; color.r = (color.r>o)?newColor.r:color.r;` (per channel, `TONE_MAPPING_LITE_PER_CHANNEL` at `:34`) | Matches exactly, including the `cToneMappingEnabled` gate and per-channel selection. | — |
| `:141` | `return float4(saturate(gamma), 1.0f)` | `fx/posteffect_aa_bloom.fx:486,500` | `FixBanding(color, pos)` then `output.Color = GammaAdjust(color)` | Two missing steps: the ±1/128 blue-noise **dither** (`:102`) and `pow(abs(x), cGammaAdjust)` (`functions.fxh:124`). `saturate` is a viewer addition (harmless on a UNORM target). | see §5 |

### 1.2 The tint decode — shipped form, and the state of the viewer

The viewer at `Dx12Viewer.cs:100-115` now implements this **verbatim**. Kept here as the record of
what the shipped line says, so a later "cleanup" does not undo it.

Shipped, in order (`include/functions_terrain.fxh:95-126` + `include/functions.fxh:900-913`):

```hlsl
// TINT_POW2 (:102-106) — re-bias the chroma to 0..1 around the pow2 curve
ycc.xz = ss(2.0 * sample.xz - 1.0);          // ss(v) = v*abs(v)
ycc.xz = ycc.xz * 0.5 + 0.5;
// luminance is in G, so .yxz hands YCCtoRGB (Y, then R, then B)
rgb = max(YCCtoRGB(ycc.yxz), 0.0);
return GammaToLinear(rgb * 2.0);             // = pow(abs(2*rgb), 2.2)
```

**Read `YCCtoRGB` by stored channel, not by its parameter names.** The function body
(`functions.fxh:900-913`) is `rgb.x = y + 1.402*cr; rgb.y = y - 0.344*cb - 0.714*cr;
rgb.z = y + 1.772*cb;` and it is fed `(G, R, B)`. So its `cb` is the **R** channel and its `cr` is
the **B** channel — the reverse of the JPEG names those identifiers normally carry. Written out by
stored channel, with `ch(x) = 0.5*ss(2x-1)`:

```
r = G + 1.402*ch(B)
g = G - 0.344*ch(R) - 0.714*ch(B)
b = G + 1.772*ch(R)
```

The channel order is `R = Cb, G = Y, B = Cr` in JPEG terms, confirmed by the packer:
`terrain_baking.fx:773-776` `ycc = RGBtoYCC(rgb); ycc = ycc.yxz;`.

Two things an earlier draft of this map got wrong, recorded so they are not "re-fixed":

* The viewer's old `0.701 / -0.172 / -0.357 / 0.886` constants were `1.402 / -0.344 / -0.714 /
  1.772` divided by 2 — arithmetically fine. What was *wrong* was collapsing the three channels
  through one `max()` into a scalar gain, which turned a colour tint into a brightness scale. The
  current code keeps the `float3`.
* The `×2` belongs **inside** the pow (`GammaToLinear(rgb * 2)`), which the current code does
  (`pow(tintRgb * 2.0f, 2.2f)`).

One residual deviation: the engine writes `saturate(albedo.rgb * tint.rgb)` (`terrain.fxh:1403`);
the viewer writes `max(albedo * tint, 0.0f)` (`:115`), so a tint above 1 is not clamped.

Replacement, keeping the viewer's documented sRGB end-to-end convention (`Dx12Viewer.cs:92-93`) —
i.e. dropping only the `pow(·,2.2)` and nothing else:

```hlsl
float3 stored = tintTexture.Sample(tintSampler, input.uv).rgb;
float  sR = 2.0f * stored.r - 1.0f;
float  sB = 2.0f * stored.b - 1.0f;
float  cb = 0.5f * (sR * abs(sR));           // from R
float  cr = 0.5f * (sB * abs(sB));           // from B
float  Y  = stored.g;
float3 tintRGB = max(float3(Y + 1.402f * cr,
                            Y - 0.344f * cb - 0.714f * cr,
                            Y + 1.772f * cb), 0.0f);
albedo = saturate(albedo * 2.0f * tintRGB);  // engine: saturate(albedo * pow(2*tintRGB, 2.2))
```

The `0.701 / -0.172 / -0.357 / 0.886` constants the viewer uses are `1.402 / -0.344 / -0.714 /
1.772` divided by 2 — legitimate, because the `×2` then has to be applied once, to all three
channels. Applying it to a `max()` of them is not.

### 1.3 The lighting — the exact replacement

Shipped (`include/functions_pbr_lighting.fxh:40-77`, `:292-333`; `include/functions_lighting_base.fxh:1003-1021`):

```
ambient = EnvIrradiance(MUL(N, cMtxEnvironmentRotation)) * albedo * cLgtAmbient * aoFactor
          * GetSunCamAmbientFactor(V)
sun     = PI * albedo * (shadow * cLgtDiffuse) * max(dot(N, -cLgtDirection), 0.0001) * sunAOFactor
          + specular(...)                        // (PI/4)*D*Vis*nDotL folded, :324
lit     = ambient + GI + sun*invCloudShadowFac + point + spot + Glow
```

`EnvIrradiance` is `float3(0.30, 0.37, 0.40)` when `USE_COMPLEX_LIGHTING` is **not** defined
(`functions_pbr_lighting.fxh:358-361`) and the prefiltered diffuse cube at mip 100 otherwise
(`:365-370`). `cSunAO` blends the AO into the sun term: `sunAOFactor = lerp(1.0, aoFactor, cSunAO)`
(`functions_lighting_base.fxh:217`).

Minimal honest viewer form (no cubemap, no shadow map, no light list):

```hlsl
// ambient: the shipped neutral shape when USE_COMPLEX_LIGHTING is off
float3 envIrr  = float3(0.30, 0.37, 0.40);        // functions_pbr_lighting.fxh:360
float3 ambient = envIrr * albedo * cLgtAmbient;   // :54, aoFactor = 1 when BRDF_AO is off
// sun: the PI and the shadow term are NOT optional
float3 L       = -cLgtDirection;                  // functions_lighting_base.fxh:1006
float  nDotL   = max(dot(N, L), 0.0001f);         // functions_pbr_lighting.fxh:299
float3 sun     = PI * albedo * (shadow * cLgtDiffuse) * nDotL;
float3 lit     = ambient + sun;
```

`lightScale` must go: it has no shipped counterpart, and it currently folds the missing `PI` and
`shadow` into one unlabelled knob.

### 1.4 The cliff/grit finding that corrects `ENGINE-TERRAIN-SURFACE.md` §3.9 and §10.1

`psTerrain` calls (`terrain.fxh:1264`):

```hlsl
BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS, parallaxOffset, 0.0, false, false/*true*/, invertCliff);
```

Signature without `TRI_PLANAR_TERRAIN_GRIT` (`functions_terrain.fxh:316-327`) is
`(albedo, gloss, positionWS, normalWS, parallaxOffset, skirtHeight, applyTintMap, sampleCliff, invertCliff)`
— 9 parameters, and the call passes 9 arguments. So for the terrain effect:

* `skirtHeight = 0.0`, `applyTintMap = false`, **`sampleCliff = false`**, `invertCliff` = the
  `ENABLE_TUNDRA_SHADING` flag (never defined — `terrain.fx` does not define it).
* Therefore the whole cliff-albedo block `functions_terrain.fxh:353-402` — including the
  `cCliffDiffuseTex` sample at `:359`, its `BlendSplat` at `:369` and the `albedo` lerp at `:399` —
  **does not execute in `psTerrain`.** Only the grit block (`:406-475`) runs.
* `TRI_PLANAR_TERRAIN_GRIT` **cannot** be defined for `terrain.fx`: with it the function takes 10
  parameters (`vertexNormalWS` is inserted at `:322`) and the 9-argument call would not compile.
  That is a compiler-level proof, not an inference.

**And the cliff-albedo block is dead in the whole shipped corpus.** `BlendTerrainGrit` has exactly
five call sites, and every one of them passes `sampleCliff = false`:

| call site | args | `sampleCliff` |
|---|---|---|
| `include/terrain.fxh:1264` | 9 | `false` |
| `fx/prop_terrain.fx:444` | 10 (`TRI_PLANAR`) | `false` |
| `fx/prop_decal.fx:278` | 9 | `false` |
| `include/functions_pbr.fxh:165` (`TERRAIN_GRIT_ENABLED`) | 9 | `false` |
| — no other occurrence in 89 `.fx` + 67 `.fxh` — | | |

So `sampleCliff` is a compile-time constant `false` everywhere it is used, and
`functions_terrain.fxh:353-402` is never compiled into any effect. `prop_plant.fx` does not call
`BlendTerrainGrit` at all.

A second, independent confirmation sits in the cliff-*normal* block: it does sample
`cCliffDiffuseTex` (`terrain.fxh:1120-1121`, for the per-axis blend weight only) and then the
albedo blend is **commented out in the shipped source**:

```hlsl
//terrain.fxh:1161
//albedo.rgb			= lerp(albedo.rgb, cliffAlbedo.rgb, cliffCoverage);
normalSampleTS.xyz	= lerp(normalSampleTS.xyz, cliffNormal.xyz, cliffCoverage);   // :1162
```

So on the terrain the cliff layer is a **normal-only** layer by explicit authorial choice. (That
block is additionally gated on `ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP`, `terrain.fxh:1098`, which
`terrain.fx` does not define — the engine's global define table decides it; not recovered here.)

So the correct terrain-layer model is:

```
grit  (flat layer)  = GammaToLinear(cGritDiffuseTex @ world.xz * cGritTilingRec)
                      BlendSplat(alpha, gritMap.r, cGritAlphaSharpness) * pow(sat(N.y + cGritSlope), 16)
                      → albedo lerp, gloss → 0
cliff (slope layer) = NORMAL ONLY (terrain.fxh:1098-1167). No albedo, no gloss, in any shipped effect.
```

`docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md` §3.9/§10.1 present `BlendTerrainGrit`'s cliff *albedo* path as live
terrain behaviour, and §10.1 tells the viewer to add a `lerp(albedo, cliffA.rgb, cliffW)` that the
engine does not perform. The shipped call sites win.

The viewer's `cliffWeight = 0.0` is therefore **more correct than the doc it cites**, and the
`cliffTex` / `cliffTilingRec` / `cliffSlope` / `cliffSharpness` constant slots are dead for the
terrain pass. Keep them only if grit is added alongside.

### 1.5 Terrain blocks the viewer has no code for at all

Each is a shipped block with a `file:line`; none can be drawn without an input the viewer does not
have, so each must print `RenderOmission` (§10). Exception: the baked normal and the dual-planar cliff
normal now have a **world-space** implementation (R3 A1) — the rows below mark what is still absent
(tangent space, the height bump, the baked height array).

| shipped block | file:line | needs |
|---|---|---|
| LOD cross-fade dither | `terrain.fxh:841-849` | `cTrnFading`, `SV_Position` |
| node normal page + backward-normal fix | `terrain.fxh:857-886` | `cNodeNormalMap`, `cTrnNormalPageParams` |
| tangent basis | `terrain.fxh:888-891` | `TangentWS`/`BitangentWS` |
| parallax, 3 steps | `terrain.fxh:920-936` | `cBakedHeightTexArray` |
| height-field self-shadow, 6 steps | `terrain.fxh:943-978` | `cBakedHeightTexArray`, `cTrnRenderParams.zw` |
| baked normal + bump from height | `terrain.fxh:1090-1187` | `cBakedNormalTexArray`, height array |
| cliff normal, dual-planar | `terrain.fxh:1098-1167` | `cCliffNormalTex`, `cCliffTilingRec` |
| gloss from `cBakedSpecTexArray` | `terrain.fxh:1245-1251` | baked spec array |
| detail texture (uses `cCliffDiffuseTex` as a **high-pass detail**, not as cliff albedo) | `terrain.fxh:1272-1294` | `cCliffDiffuseTex` |
| grit | `functions_terrain.fxh:406-475` | `cGritDiffuseTex`, GritMap2 |
| tint | `terrain.fxh:1393-1419` | done in the viewer |
| shoreline wetness | `terrain.fxh:1421-1460` | `cWaterInfoMap`, `cWaterFlowMap` |
| cavity | `terrain.fxh:1462-1491` | node normal page |
| `PbrLighting` | `terrain.fxh:1527-1560` | see §1.3 |
| `ApplyUndiscovered` | `terrain.fxh:1586` | `cUndiscoveredMask` |
| `ApplyScattering` | `terrain.fxh:1712` | `cbScattering` |
| `CompressLDR` | `terrain.fxh:1731` | identity iff `HDR_ENABLED` (`functions.fxh:85-91`) |

---

## 2. `PropPS` — the prop pixel shader

Shipped: three different entry points, one per `Prop/Type`. The viewer has one.

### 2.1 What the viewer does today

| viewer | expression | shipped counterpart | difference |
|---|---|---|---|
| `:207` | `diffuseTex.Sample(diffuseSampler, input.uv)` | `prop_plant.fx:563` / `model_common.fxh:325` / `prop_terrain.fx:387` — all `GammaToLinear(SAMPLETEXTURE2D_UPSCALED(…))` | matches, because `:217` applies `pow(max(texel.rgb,0), 2.2f)` |
| `:210` | `if (texel.a < diffuseColor.w) discard;` | Plant `prop_plant.fx:573` then `:639`; SimplePBR `model_common.fxh:374` with `ALPHA_REF`; Terrain **none** | one cutout for three families, and it is not the shipped pair of tests |
| `:214-216` | `n = normalize(input.normal); shade = (ambientShare.rgb + diffuseShare.rgb*ndl) * toneMap.w` | same `PbrLighting` stack as the terrain | same three missing factors as §1.3, plus the family-specific normal decode |
| `:217` | `albedo = pow(max(texel.rgb,0), 2.2f) * diffuseColor.rgb` | `model_common.fxh:385` `Albedo = Diffuse.rgb * cDiffuseColor` | matches for SimplePBR; Plant must additionally gate the tint on `foliageMask > 0` (`prop_plant.fx:578`) and Terrain must not apply `cDiffuseColor` at all |
| `:218-228` | gamma → exposure → gated `ToneMappingLite` | `posteffect_aa_bloom.fx:465-478` | matches; the enable flag is smuggled in `ambientShare.w` (`:220`) rather than a named field, and it runs per-object instead of per-frame (see §5.3) |

### 2.2 `Type Plant` — `prop_plant.fx:547-648`

| shipped | file:line | expression |
|---|---|---|
| diffuse | `:563` | `diffuseSample = GammaToLinear(SAMPLETEXTURE2D_UPSCALED(cPropDiffuseTex, cAnisoWrapSampler, uv))` |
| foliage mask | `:567` | `foliageMask = input.Attributes.x` (`COLOR0.x`, `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §3.2) |
| camera-angle alpha | `:325-339` | `faceNormal = normalize(cross(ddx(ws), ddy(ws))); fadeOutAlpha = abs(dot(faceNormal, normalize(camPos-ws))); return pow(fadeOutAlpha, 1.0*foliageMask)` (`edgeAlphaIntensity = 1.0` at `:334`) |
| early cutout | `:573` | `AlphaTest(diffuseSample.a * cameraAlpha, alphaRef * 0.25)` = `clip(a*camA - aRef*0.25)` (`functions.fxh:146-149`) |
| alpha ref | `:570` | `AirQualityAlphaRefModify(input.IsTree, foliageMask, cAlphaRef)` — identity at high air quality (`functions_environment.fxh:100-111`) |
| albedo | `:575-581` | `albedo = diffuse.rgb; albedo *= (foliageMask > 0.0) ? ObjectColor.rgb * cDiffuseColor : 1.0; albedo *= input.ColorBoost` |
| sun-lit spot | `:611` | `brdfInput.Albedo.rgb = saturate(albedo.rgb * (1 + input.SpotLighting))`, spot = `pow(dot(normalOS,lightOS),8.0)*0.4` (`:517-518`, `SUN_LIT_SPOT_INTENSITY 0.4` `:40`, `SUN_LIT_SPOT_SIZE 8.0` `:41`) |
| normal | `:584-595` | `n = sample; matWS = MatrixFromRowVectors(T,B,N); ts.xy = 2n.xy-1; ts.z = sqrt(1-sat(ts.xy·ts.xy)); normalWS = normalize(MUL(ts, matWS)); gloss = n.a` |
| gloss | `:576,595` | `0.0` unless `NORMAL_MAP_ENABLED`, then `normalSample.a` |
| lighting | `:622-626` | `pbrInput.Gloss = gloss; Metallic = 0; output.Color.rgb = PbrLighting(brdfInput, pbrInput)` |
| final cutout | `:639` | `AlphaTest(diffuseSample.a, alphaRef)` (non-MSAA path) |
| output alpha | `:627-629` | `Color.a = ObjectColor.a` then `AirQualityAlphaModify(...)` |
| premultiply | `:645` | `Color.rgb *= Color.a` |
| scattering | `:642` | `ApplyScattering(Color.rgb, Extinction, Inscattering, ws)` |
| compress | `:647` | `CompressLDR(Color)` |

### 2.3 `Type SimplePBR` — `prop_simple_pbr.fx:180-239` → `model_common.fxh:316-563`

| shipped | file:line | expression |
|---|---|---|
| cutout | `model_common.fxh:374` + `model_materials.fxh:39` | `AlphaTest(Diffuse.a, ALPHA_REF)` with `#define ALPHA_REF 0.3` — **hardcoded**; `cAlphaRef` is never read by this effect |
| albedo | `model_common.fxh:385,562` | `Albedo = Diffuse.rgb * cDiffuseColor * ObjectColor.rgb` |
| normal | `:394,435-460` | `mtxTangent = MatrixFromRowVectors(T, B, N)`; `ts.xy = 2n.xy-1; ts.z = sqrt(1-sat(·))`; `NormalWS = normalize(MUL(ts, mtxTangent))` |
| glow mask | `:428,472,516` | `glowFactor = mean(FixBC7GlowArtifacts(n.b)) * effectsEnabled`; `Glow.rgb = Diffuse.rgb` (`:466`) |
| glow colour | `:520,527` | `Glow.rgb *= cEmissiveColor.rgb`; `if (!GLOW_ENABLED) Glow = 0` |
| gloss | `:532,538` | `Gloss = saturate(Gloss * cGlossinessFactor)`, then `min(Gloss, GetMaxGeometryGloss(input.Normal))` (`functions.fxh:768-778`) |
| albedo reduced by glow | `functions_lighting_base.fxh:178` | `baseColor *= 1.0 - saturate(Glow.a)` (before the metallic split at `:180-182`) |
| glow added | `functions_lighting_base.fxh:283` | `litResult += Glow.rgb * Glow.a * cGlowBrightness` |
| alpha | `model_common.fxh:579` | `Alpha = cOpacity` (`USE_ALPHA_REF` path) |
| output | `:633-634,642-647` | `Color0.rgb = LitResult; Color0.a = Alpha*ObjectColor.a; ApplyScattering; rgb *= a; CompressLDR` |

The viewer's single `discard` at `diffuseColor.w` must therefore become `0.3` for this family, and
the `cAlphaRef` the viewer carries in `diffuseColor.w` is the wrong key (`docs/anno1800/engine/ENGINE-PROP-SHADING.md`
§4.1 already says so).

### 2.4 `Type Terrain` — `prop_terrain.fx:383-624`

| shipped | file:line | expression |
|---|---|---|
| diffuse | `:387` | `GammaToLinear(cPropDiffuseTex)` |
| normal | `:405-412` | `ns.xy = 2n.xy-1; ns.z = sqrt(1-sat(·)); tangentMtx = MatrixFromRowVectors(TangentWS, NormalWS, BitangentWS); normalWS = normalize(MUL(ns.rbg, tangentMtx))` — **row order `(T,N,B)` and `.rbg` swizzle** |
| terrain material replaces albedo+normal | `:416-436` | `texCoord = PositionWS / cTerrainTexRepetition; texCoord.y = -texCoord.y; SampleTerrainTextures(...)` |
| grit | `:438-451` | `BlendTerrainGrit(albedo, gloss, PositionWS, normalWS, float2(0,0), input.NormalWS, cNormalSkirtHeight, false, false, false)` |
| 8× high-pass re-injection | `:468-491` | `diffuseHighPass = (diffuse.g - GammaToLinear(texLod(...,7).g)) * 0.5 + 0.5; lerp(0.5, ·, 8.0); lerp(·, 0.5, terrainBlendFactor); albedo = saturate(albedo * diffuseHighPass * 2)` |
| terrain normal adaption | `:494-506` | `nDotL = abs(dot(input.NormalWS, cLgtDirectionInv.xyz)); shadowFix = saturate(lerp(0.2, nDotL, 4)); normalWS = normalize(lerp(normalWS, terrainNormalWS, terrainBlendFactor*shadowFix))` |
| tint | `:564-568` | `albedo.rgb *= SampleTintMap(input.PositionWS); saturate` |
| object colour | `:575` | `albedo *= input.ObjectColor.rgb` |
| lighting | `:584-600` | `pbr.Gloss = gloss; Metallic = 0; lit = PbrLighting(...)` |
| no cutout | — | `prop_terrain.fx` contains no `AlphaTest` at all |
| output | `:616-623` | `ApplyUndiscovered; ApplyScattering; rgb *= a; CompressLDR` |

---

## 3. `WaterPS`

Shipped: `water_ocean.fx:230-832` (`psWaterFFT`), 1,401 lines total in the file.

| viewer | expression | shipped file:line | shipped expression | difference |
|---|---|---|---|---|
| `:137-140` | `return float4(pow(saturate(lightOrColor), 1/2.2), 1)` | `water_ocean.fx:443,449-450` | `baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep, cWaterQuality); waterColor = baseWaterColorDeep * (0.5 + nightFactor*0.5) * (0.55 + shadowFinal*0.45); waterColor.g *= 1.25 - 0.25*roughness;` | three missing factors and a missing `cWaterQuality` blend. `nightFactor = clamp(cDayNight.x*cDayNight.x, 0.2, 1.0)` (`:245`); `POLLUTED_WATER_DEEP_COLOR = float3(0.14,0.117,0.0)` (`:40`), `POLLUTED_WATER_SHALLOW_COLOR = float3(0.466,0.62,0.278)` (`:39`), `POLLUTED_WATER_ABSORPTION = 10.0` (`:41`) |
| `:139` | gamma-encodes, then stops | `posteffect_aa_bloom.fx:465-478` | `LinearToGamma` **then** `*= cExposure` **then** `ToneMappingLite` | the water is the **only** surface that is gamma-encoded but neither exposure-scaled nor tone-mapped. Terrain and props both do it (§5.3) — so water and land are in different tone curves |

The exact replacement for the viewer's one-line water colour, keeping it a flat quad:

```hlsl
float nightFactor = clamp(cDayNight.x * cDayNight.x, 0.2f, 1.0f);        // :245
float3 deep = lerp(float3(0.14f, 0.117f, 0.0f), cWaterColorDeep, cWaterQuality);  // :443 / :40
float3 waterColor = deep * (0.5f + nightFactor * 0.5f) * (0.55f + shadowFinal * 0.45f);  // :449
waterColor.g *= 1.25f - 0.25f * roughness;                               // :450
waterColor = pow(abs(waterColor), 1.0f / 2.2f);                           // LinearToGamma, :465
waterColor *= cExposure;                                                  // :473
waterColor = ToneMappingLite(waterColor);                                 // :477
```

with `shadowFinal = 1` when there is no shadow map (it is `saturate(shadow * invCloudShadowFac)` at
`:437`, and the shipped water sets `cloudShadowNoise = 0` at `:433` — "Currently cloud-shadows are
disabled on water as requested by Seb").

The remaining water blocks, none of which the viewer has (each is a `RenderOmission` until its input
exists):

| block | file:line |
|---|---|
| wave displacement from the FFT maps | `:148-160`, `functions_water.fxh:67-82` |
| perlin blend beyond `PATCH_BLEND_END = 320` | `:135-143` |
| gradient → normal, detail normals | `:247-309` |
| fresnel (`fresnel0 = 0.2`, `fresnelPower = lerp(50, 3.5, cWaterQuality)`) | `:346-349`, `functions.fxh:283-294` |
| sky cube reflection (`SAMPLETEXTURECUBE_LOD(cSkyRenderTarget, …, roughness*4.0)`) | `:366` |
| fake clouds / cloud box | `:369-401` |
| planar reflection + `min(0.9, ·)` alpha cap | `:403-427` |
| refraction, depth, absorption, caustics | `:469-525` |
| double-refracted crest glow | `:532-582` |
| foam | `:586-661` |
| sun specular `^350` / `^4000` | `:665-673` |
| shoreline transparency `|viewDepth|^0.2` | `:504`, `:680-689` |
| `ApplyUndiscovered`, `ApplyScattering`, `CompressLDR` | `:695`, `:702`, `:831` |

Note `output.Color.a = 1` at `:692` — the water writes **opaque**; transparency is baked into the
colour by the `lerp` at `:689`. The viewer's `, 1.0f)` already matches that.

---

## 4. Sky / atmosphere — no viewer code exists

The viewer's only stand-in is the `ClearColor` constant (`Dx12Viewer.cs:239` at time of writing,
`new(140f/255f, 173f/255f, 209f/255f, 1f)`), already labelled a viewer constant in its own comment.
`SkyCube.Average` (`src\IslandEditor.Viewer\Passes\SkyCube.cs:27`) can reduce a shipped sky-cube DDS to one
colour, but there is no sky *shader* and no `ComputeSkyColor` in the viewer. The shipped path:

| shipped | file:line | expression |
|---|---|---|
| sky pixel shader | `fx/sky.fx:216-234` | `skyBoxColor = ComputeSkyBoxColor(PositionOS); atmosphereColor = ComputeSkyAndSunColor(ViewDirectionWS); alpha = 1 - AbsPow(1 - PositionOS.y, 64); Color.rgb = lerp(atmosphereColor, skyBoxColor.rgb*2.0, saturate(skyBoxColor.a*alpha)); Color = CompressLDR(Color)` |
| sky = scattering only, `depth = 1` | `fx/sky.fx:48-55` | `ComputeSkyColor(normalize(dir), float3(1,1,1), viewDotLight)` |
| horizon/zenith gradient | `include/functions_scattering.fxh:9-45` | see `docs/anno1800/engine/ENGINE-ATMOSPHERE.md` §2.1 — the expression is verbatim there and matches the source |
| aerial perspective | `include/functions_scattering.fxh:60-83` | `depth = saturate((dist - cScatteringStart) * cScatteringFactor); sky = ComputeSkyColor(dir, depth, ·); depth = saturate(depth*cScatteringIntensity); amount = AbsPow(depth, cScatteringDistanceFalloff); extinction = 1-amount; inscattering = amount*sky` |
| apply | `include/functions_scattering.fxh:99-128` | `color = color * extinction + inscattering * (sample + 0.5)` with `sample = 0.5` when `VOLUMETRIC_SCATTERING` is off (`:124`) → `color*extinction + inscattering` |
| cloud box | `include/functions_sky.fxh:34-63` | `ComputeCloudBoxColor` / `ComputeSkyBoxColor`; needs `cCloudBoxSparse`, `cCloudBoxDense`, `cSkyBoxNight`, `cMtxSkyRotDay/Night`, `cSkyCloudDensity` |
| camera-height hack | `include/constants_scattering.fxh:12-13` | `#define SKY_SCATTERING_OPTIMIZATION_FACTOR_FLOAT cCamPosition.y * 0.0008` |

The viewer's `PSMain` has **no** `Extinction`/`Inscattering` inputs at all — the whole
`ApplyScattering` step (`terrain.fxh:1712`) is missing, so distant terrain does not fade to the sky.
`docs/anno1800/engine/ENGINE-ATMOSPHERE.md` §5.2 already specifies the fix; nothing in this map contradicts it, and
the two shipped expressions it quotes (`functions_scattering.fxh:127`, `terrain.fxh:610`) are
confirmed at those lines.

---

## 5. The tone-map block (shared by `PSMain` and `PropPS`)

### 5.1 Step by step against `posteffect_aa_bloom.fx:405-501`

| # | shipped | file:line | viewer | verdict |
|---|---|---|---|---|
| 1 | `color = DecompressLDR(SAMPLETEXTURE2D(cTexture2, …))` | `:405` | — | identity when `HDR_ENABLED` (`functions.fxh:85-91`); skip is correct for an LDR target, but the viewer's targets are UNORM so `CompressLDR`/`DecompressLDR` are **×4 / ÷4** in the engine. Not a viewer bug — the viewer never compresses. |
| 2 | `if (cUseEyeAdaptation) color.rgb *= cExposureBuffer[0]` | `:409-413` | — | viewer prints a `RenderOmission` for this (`Terrain.cs:612`) — correct |
| 3 | bloom combine | `:419-444` | — | `BLOOM_ENABLED` only; absent is fine |
| 4 | `color = max(color, 0)` | `:447` | `max(albedo*shade, 0)` inside the `pow` | equivalent |
| 5 | `if (cFilmicToneMapEnabled && cLightingDisplayMode==0) FilmicToneMapping(...)` | `:452-455` | — | off in every shipped ambient file (`cFilmicToneMapEnabled == 0`); skip is correct |
| 6 | `color.rgb *= cDarkeningFactor` (gated by stencil) | `:458-462` | — | **missing**; `cDarkeningFactor` is `constants_posteffect.fxh:64` and its shipped value was not recovered |
| 7 | `color = LinearToGamma(color)` | `:465` → `functions.fxh:116` | `pow(·, 1/2.2)` | identical |
| 8 | `color.rgb *= cExposure` | `:473` | `gamma *= exposure` | identical, and in the same place (after gamma) |
| 9 | `if (cToneMappingEnabled) ToneMappingLite(color.rgb)` | `:475-478` → `:41-89` | `:132-140` / `:220-228`, gated on `toneMappingEnabled` / `ambientShare.w` | identical, per-channel |
| 10 | `FixBanding(color, input.Position.xy)` | `:486` → `:93-103` | — | **missing**: `color.rgb += ((noise*2 - 1)/128.0) * color.a` |
| 11 | `output.Color = GammaAdjust(color)` | `:500` → `functions.fxh:124` | — | **missing**: `pow(abs(x), cGammaAdjust)`; `cGammaAdjust` shipped value not recovered |

The two blocks in the viewer (`ShaderSource` `:130-141`, `PropShaderSource` `:218-229`) are
textually the same nine lines; both are correct for steps 4, 7, 8, 9.

### 5.2 The exact replacement for the shared tail

```hlsl
// 7 LinearToGamma
float3 c = pow(abs(albedo * shade), 1.0f / 2.2f);
// 8 exposure, gamma space
c *= cExposure;
// 9 ToneMappingLite, per channel
const float o = cToneMappingMaxLinear;
const float w = cToneMappingWhite;
const float p = -(w * (o - 1.0f) - o * o + o) / (w - 1.0f);
float3 t = p * (c - o) / ((c - o) + p) + o;
c = (c > o) ? t : c;
// 10 FixBanding  (posteffect_aa_bloom.fx:93-103)
c += ((blueNoise(px) * 2.0f - 1.0f) / 128.0f);
// 11 GammaAdjust (functions.fxh:124) — identity unless cGammaAdjust != 1
c = pow(abs(c), cGammaAdjust);
```

`FixBanding` needs a blue-noise texture (`cBlueNoiseTex`, `BLUE_NOISE_TEX_SIZE`,
`posteffect_aa_bloom.fx:98`). If the viewer does not bind one, print it as a `RenderOmission`
instead of substituting white noise — the shipped comment at `:97` says blue noise is what makes it
invisible.

### 5.3 One structural difference worth stating

The engine runs steps 1-11 **once per frame** on the composed HDR target
(`default.pfx`: `BloomCombineAA` is technique 5 of the post chain, then `ColorGrade` is technique 0
of `posteffect_colorgrade.fx`). The viewer runs steps 7-9 **inside every pixel shader**. That is
equivalent for terrain and props (each pixel is written once), but it is *not* equivalent for water,
which skips them (§3), and it will stop being equivalent the moment anything blends — two blended
surfaces tone-mapped separately are not the tone map of their blend.

---

## 6. Colour grade — no viewer code exists

| shipped | file:line | expression |
|---|---|---|
| `psColorGrade` | `fx/posteffect_colorgrade.fx:38-60` | `originalWeight = 1 - cLUTWeights[0] - cLUTWeights[1] - cLUTWeights[2]; Color.rgb = originalWeight*originalColor.rgb; if (cUsedLUTTextures>0) += SAMPLETEXTURE3D(cLUTTexture0, cLinearClampSampler, originalColor.rgb).rgb * cLUTWeights[0];` … up to 3 |
| declarations | `include/constants_posteffect.fxh:47-48`, `:71-73` | `int cUsedLUTTextures; float3 cLUTWeights;` / `shared Texture3D cLUTTexture0/1/2;` |

The viewer already prints the omission (`Terrain.cs:771`). `docs/anno1800/engine/ENGINE-ATMOSPHERE.md` §4.3-§4.5 and
§5.4 are consistent with the source as extracted; the LUT is a `Texture3D` addressed by the
**tone-mapped, gamma-space** RGB, blended against the ungraded image by up to three weights.

---

## 7. Shadow sampling — no viewer code exists

Chain, in call order:

| step | file:line | expression |
|---|---|---|
| entry from `PbrLighting` | `include/functions_lighting_base.fxh:218` | `float shadow = SampleShadowMap(baseInput, cloudShadowNoise);` |
| `SampleShadowMap` | `:974-998` | early-out on `BRDF_FLAG_DISABLE_SHADOW`; `shadow = psShadow2Obj(BRDF_SHADOW_RADIUS, BRDF_SHADOW_SAMPLES, PositionWS, cloudShadowNoise, PixelPos)`; `if BRDF_SELF_SHADOW shadow = min(shadow, SelfShadow)` |
| defaults | `include/defines.fxh:41-46` | `BRDF_SHADOW_RADIUS 1.5`, `BRDF_SHADOW_SAMPLES 6` |
| `psShadow2Obj` | `include/functions_shadow.fxh:189-192` | `GetShadow(r, n, pos, true, cloudNoise, false, 0.0, screenPos)` |
| `GetShadow` | `:196-220` | `cloudShadow = CalculateCloudShadow(cloudNoise, cInvertCloudShadows) + (1 - cInvertCloudShadows)`; `shadow = SampleCascadedShadowmap(float4(pos,1), …)`; `return min(shadow, cloudShadow)` |
| cascade pick | `:232-302` | `positionVS = MUL(positionWS, cMtxView)`; loop `j = 3..0`, `if (positionVS.z < cShadowInformation[j].SplitDistance) i = j`; `positionLS = MUL(positionWS, cShadowInformation[i].ShadowMatrix)`; `shadowTexCoord = positionLS.xy/positionLS.w; .y *= -1; *0.5 + 0.5;` then `*= cShadowPartitionDivision[i].zw; += .xy` |
| sampling | `:36-124` | `HARDWARESHADOW_ENABLED` + `SOFTSHADOWS_ENABLED`: 1 centre `SAMPLETEXTURE2D_CMP` + `sampleCount-1` Poisson taps from `cShadowSampleOffsets[i].xy * filterRadius`, averaged by `1/sampleCount` |
| constants | `include/constants_shadow.fxh:26,27,58`; `include/functions_shadow.fxh:32` | `float4 cShadowSampleOffsets[16]`; `float4 cShadowPartitionDivision[4]` (xy = offset, zw = size, all in 0..1); `Texture2D cShadowMap : register(t0)`; `StructuredBuffer<ShadowInformation> cShadowInformation : register(t1)` (`struct ShadowInformation` at `constants_shadow.fxh:45`). `SHADOW_MAP_CASCADE_COUNT 4` (`functions_shadow.fxh:9`), `MAX_SHADOW_DISTANCE_WS 500.0` (`:12`), `cInvertCloudShadows` (`constants_shadow.fxh:30`) |

`terrain.fxh:125` defines `BRDF_SHADOW`, so `psTerrain` always samples it; `SELF_SHADOWING_ENABLED`
adds the second `min()` through `BRDF_SELF_SHADOW` (`terrain.fxh:121-123`).

The viewer has no shadow map, so `shadow` must be `1.0` and the omission printed. What must **not**
happen is folding a fudge factor into `lightScale` (§1.3) — the shipped `shadow` multiplies the
sun's **radiance only** (`functions_lighting_base.fxh:1005`), never the ambient.

---

## 8. Invented viewer lines — consolidated

Every line below has no shipped counterpart. The right-hand column is what the shipped source says
instead.

| viewer | invented | shipped says |
|---|---|---|
| `ShaderSource:34` | `lightOrColor` dual-purpose ("terrain: direction toward the light; water: deep water colour") | two different things: terrain uses `-cLgtDirection` (`functions_lighting_base.fxh:1006`); water uses `cWaterColorDeep` (`water_ocean.fx:443`) **after** the `cWaterQuality` lerp with `POLLUTED_WATER_DEEP_COLOR` (`:40`) |
| `ShaderSource:46-48` | `cliffTilingRec`, `cliffSlope`, `cliffSharpness` as a terrain cliff *albedo* mask | `psTerrain` passes `sampleCliff = false` (`terrain.fxh:1264`) — there is no terrain cliff albedo, in any shipped effect. `cCliffSlope` is used only for the cliff *normal* slope factor (`terrain.fxh:1154`, `functions_terrain.fxh:387`); the **grit** tile is `cGritTilingRec` (`functions_terrain.fxh:333`) |
| `ShaderSource:53` | `lightScale` | no counterpart; the shipped diffuse carries `PI` (`functions_pbr_lighting.fxh:328`) and the sun carries `shadow` (`functions_lighting_base.fxh:1005`) |
| `ShaderSource:119` | `shade = (ambientShare + diffuseShare*ndl) * lightScale` | `ambient = EnvIrradiance(N)*albedo*cLgtAmbient*AO` (`:54`); `sun = PI*albedo*(shadow*cLgtDiffuse)*nDotL*AO` (`:328`) |
| `ShaderSource:94` | `baked.a > 0.5f ? baked.rgb : input.color` | `DIFFUSE_ENABLED` always samples; the `#else` is `GammaToLinear(float3(0.5))` (`terrain.fxh:1082`). `VSInputTerrain` has no colour channel (`terrain.fxh:482-487`) |
| `ShaderSource:115` | `albedo = max(albedo * tint, 0.0f)` | `albedo.rgb = saturate(albedo.rgb * tint.rgb)` (`terrain.fxh:1403`) — `saturate`, not `max(·,0)` |
| `ShaderSource:125` | `cliffWeight = 0.0f` with a "not decoded yet" comment | the layer is off **by construction** in every shipped effect (`sampleCliff = false`), not merely undecoded |
| `ShaderSource:141` / `:229` | `saturate(gamma)` before output | the engine does not saturate; it dithers (`:486`) and gamma-adjusts (`:500`). Harmless on a UNORM target, but it is not a shipped line |
| `ShaderSource:141` / `:229` | `float4(…, 1.0f)` alpha | terrain `output.Color.a = 1` (`terrain.fxh:1563`) ✓; **props** must be `ObjectColor.a` then `rgb *= a` (`prop_plant.fx:627-645`) |
| `PropShaderSource:171` | `diffuseColor` carries `cAlphaRef` in `.w` | Plant uses `cAlphaRef` (`prop_plant.fx:570`); **SimplePBR hardcodes `0.3`** (`model_materials.fxh:39`); **Terrain has no cutout at all** (`prop_terrain.fx`) |
| `PropShaderSource:200` | `normal = mul(input.normal, (float3x3)world)` | the shipped normal decode is per family and needs tangent+bitangent+`COLOR0` (§2.2-§2.4); a world-space 3×3 transform of a non-inverted normal is not it |
| `PropShaderSource:216` | `(ambientShare + diffuseShare*ndl) * toneMap.w` | same as the terrain row: no `PI`, no `shadow`, constant ambient |
| `PropShaderSource:220` | tone-map enable flag smuggled in `ambientShare.w` | the engine has a named `float cToneMappingEnabled` (`constants.fxh:140`); reusing a colour's `.w` is a viewer packing decision that will collide the moment `ambientShare` is used per-channel |
| `WaterPS:156` | `pow(saturate(deepColor), 1/2.2)` and nothing else | `water_ocean.fx:443-450` then `:465`, `:473`, `:477` (§3) |
| `ClearColor` (`Dx12Viewer.cs:239`) | `ClearColor = (140,173,209)` | `sky.fx:216-234` (`ComputeSkyBoxColor` + `ComputeSkyColor`); already labelled a viewer constant |
| `ShaderSource:42-45` | `cameraPosition`, `fogDensity`, `fogColor` | `cameraPosition` is needed (`cCamPosition`, `functions_scattering.fxh:63`); the two fog fields are dead — `PSMain` never reads them, and the engine has no fog colour/density model (`docs/anno1800/engine/ENGINE-ATMOSPHERE.md` §0.1). Remove rather than grow |

---

## 9. What the shipped source proves that the earlier docs got wrong

| claim | where | what the source says |
|---|---|---|
| "cliff albedo is lerped into the terrain with `cGritTilingRec`" | `docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md` §3.9, §10.1 | `terrain.fxh:1264` passes `sampleCliff = false`, and **all five** `BlendTerrainGrit` call sites do, so `functions_terrain.fxh:353-402` is dead code in the whole shipped corpus. The terrain has **no** cliff albedo. §1.4 above |
| "the cliff albedo block runs on `prop_terrain.fx` / `prop_plant.fx`" | implied by §3.9's "runtime, cliff" row | `prop_terrain.fx:444` passes `sampleCliff = false` too; `prop_plant.fx` never calls `BlendTerrainGrit` at all. §1.4 |
| "`TRI_PLANAR_TERRAIN_GRIT` is used for grit skirts on props" — true, but it must also be absent from the terrain | `functions_terrain.fxh:314` | provable from the call arity: `terrain.fxh:1264` passes 9 args, the `TRI_PLANAR` variant takes 10. Compiler-level proof, not an inference |
| the tint decode is a scalar gain | `Dx12Viewer.cs:100-115` (an earlier draft of the viewer) | `UncompressTintColor` returns a `float3` (`functions_terrain.fxh:95-126`). **Fixed in the viewer since**; the derivation stays in §1.2 so it is not re-collapsed |
| the tint decode applies `×2` outside the gamma | same | the shipped expression is `GammaToLinear(result * 2)` = `pow(2*rgb, 2.2)` — the `×2` is inside the pow. **Fixed in the viewer since** |
| `--extract` can take a directory | `docs/anno1800/engine/ENGINE-WATER.md` §0 | it takes one exact path (`Program.cs:333-353`) |

---

## 10. `RenderOmission` lines this map implies

Each row is a shipped term the viewer cannot evaluate from the bytes it currently has. Per
`AGENTS.md`, print the omission rather than inventing a value.

| omission | shipped source | why the viewer cannot do it |
|---|---|---|
| `node normal page` | `terrain.fxh:857-886`, `terrain_compress.fx:290-308` | needs `cNormalScale` over the `.ctt` height page (literal not recovered) |
| `baked normal array` | `terrain_baking.fx:366-368` | **world-space** only (material `NormalFileName` triplanar + cliff on top, R3 A1); the engine's TS array + mesh TBN + height bump are not implemented |
| `baked height array` | `terrain.fxh:920-978`, `:1172-1187` | the albedo splat bake exists; the height/spec RTT targets are not baked, which kills parallax, self-shadow and the bump normal |
| `grit / cliff / slush coverage` | `functions_terrain.fxh:174-202` | GritMap2 / SlushMap block encoding not decoded |
| `baked gloss / specular` | `terrain.fxh:1245-1251` | `cBakedSpecTexArray`; without it `BRDF_DISABLE_SPEC_ON_ZERO_GLOSS` makes the whole specular term 0 anyway |
| `cavity` | `terrain.fxh:1462-1491` | needs the node normal page |
| `shoreline wetness` | `terrain.fxh:1421-1460` | needs `cWaterInfoMap` + `cWaterFlowMap` |
| `slush` | `functions_terrain.fxh:488-539` | `BlendTerrainSlush` has no caller in any shipped source |
| `atmospheric scattering` | `functions_scattering.fxh:99-128`, `terrain.fxh:1712`, `water_ocean.fx:702` | no `cbScattering`; also no sky pass to give it a colour |
| `sky / atmosphere` | `sky.fx:216-234`, `functions_scattering.fxh:9-45` | needs the ambient graphs, the cloud box and the night cube |
| `colour-grading LUT` | `posteffect_colorgrade.fx:38-60` | 32³ `Texture3D` built from the graded PNG |
| `shadow map` | `functions_shadow.fxh:36-361` | 4 cascades, `cShadowInformation`, Poisson offsets |
| `clustered point/spot lights` | `functions_lighting_base.fxh:550-660` | `cLightClusterBuffer` + `cLightIndexTex` |
| `global illumination` | `functions_lighting_base.fxh:228-240` | probe GI; `DISABLE_GLOBAL_ILLUMINATION` for props |
| `environment cubemap` | `functions_pbr_lighting.fxh:54`, `:180-370` | `cPrefilteredDiffuseCube0/1`; the shipped fallback constant is `float3(0.30,0.37,0.40)` (`:360`) |
| `ambient occlusion / LSAO / SSAO` | `functions_lighting_base.fxh:811`, `:848` | probe textures |
| `undiscovered mask` | `functions_undiscovered.fxh:39-58` | `cUndiscoveredMask` |
| `eye adaptation` | `posteffect_aa_bloom.fx:409-413` | `cExposureBuffer` (`eye_adaptation.fx`) |
| `FixBanding blue-noise dither` | `posteffect_aa_bloom.fx:93-103` | `cBlueNoiseTex` |
| `GammaAdjust` | `functions.fxh:124` | `cGammaAdjust` shipped value not recovered |
| `cDarkeningFactor` | `posteffect_aa_bloom.fx:458-462` | `constants_posteffect.fxh:64`, value not recovered |
| `prop glow` | `model_common.fxh:465-528`, `functions_lighting_base.fxh:283` | `cEmissiveColor`, `cGlowBrightness` |
| `plant foliage mask` | `prop_plant.fx:567` (`COLOR0.x`) | the viewer's `RdmVertex` drops `COLOR0/COLOR1` and tangent/bitangent (`docs/anno1800/engine/ENGINE-PROP-SHADING.md` §13.1) |
| `isTree` | `functions_prop.fxh:114-117` (`packed & 0x40`) | per-prop engine flag |
| `LOD fade dither` | `terrain.fxh:841-849`, `prop_simple_pbr.fx:183` | the viewer draws no LODs; use `FadeState = 1` |
| `water: everything in §3 except the base colour` | `water_ocean.fx:230-832` | no FFT, no reflection target, no depth copy |

---

## 11. Not established here

### 11.0 Absence claims, with the scan stated

Per `AGENTS.md`, every "does not exist" below names the scan. All of them are over the **complete**
shipped shader-source corpus: `Select-String` over `data/shaders/fx/*.fx` (89) +
`data/shaders/include/*.fxh` (67) = 156 files, 2,284,401 B — the only two directories in the archive
containing `.fx`/`.fxh` (`docs/anno1800/engine/ENGINE-PROP-SHADING.md` §1, re-verified by the extract in §0).

| claim | hit count |
|---|---|
| `BlendTerrainSlush` has no caller | **1** hit, its own definition at `functions_terrain.fxh:488` |
| `ENABLE_TUNDRA_SHADING` is never defined | **1** hit, the `#ifdef` at `terrain.fxh:1259`; no `#define` anywhere |
| `BlendTerrainGrit` is never called with `sampleCliff = true` | **5** call sites, all `false` (§1.4) |
| `psTerrain` exists in exactly one include | **6** hits, all in `terrain.fxh`: `:839` (definition) and `:2120, :2157, :2184, :2300, :2327` (`SetPixelShader(psTerrain(...))` in the techniques) |
| `ToneMappingLite` is defined exactly once | **3** hits in `posteffect_aa_bloom.fx`: `:41` definition, `:392` and `:477` call sites |
| `TerrainYCCToRGB` has no caller | **1** hit, its own definition at `functions_terrain.fxh:543` — the terrain path uses `UncompressTintColor`/`YCCtoRGB` directly, so this variant is dead |

### 11.1 Open questions

* **`cDarkeningFactor` and `cGammaAdjust` shipped values.** Declared at
  `constants_posteffect.fxh:64` and `constants.fxh:144`; no producer was located in this pass, so
  the tone-map tail cannot be completed from the source alone.
* **`cWaterQuality`'s value** (`constants.fxh:205`). It scales the whole water palette between
  `POLLUTED_WATER_*` and the ambient `<Water>` colours (`water_ocean.fx:443-445`) and the fresnel
  exponent (`:347`). Without it the water colour has a two-parameter family, not a value.
* **Whether `Terrain.LightDirection` is `+cLgtDirection` or `−cLgtDirection`.** The shipped `L` is
  `-cLgtDirection.xyz` (`functions_lighting_base.fxh:1006`); the viewer's field name is ambiguous and
  the sign was not traced through `Terrain.cs`. Flagged in §1.1 rather than changed.
* **Which technique/state block the engine binds per prop** — unchanged from
  `docs/anno1800/engine/ENGINE-PROP-SHADING.md` §14 #1.
* **`BLUE_NOISE_TEX_SIZE`** value — declared in `posteffect_aa_bloom.fx`'s includes, not read here.

---

## 12. One-line summary per viewer function

```
PSMain   ≈ psTerrain (terrain.fxh:839)
           matches: GammaToLinear(:97), UncompressTintColor per-channel (:100-115),
                    LinearToGamma (:130), exposure after gamma (:131), gated ToneMappingLite (:132-140)
           missing: normal page, parallax, self-shadow, baked height/spec, TB-space normal + bump,
                    wetness, cavity, PbrLighting, scattering, undiscovered
           wrong:   PI-less sun + no shadow term + constant ambient, all hidden behind `lightScale`;
                    max(·,0) instead of saturate after the tint; a cliff layer the engine never draws
PropPS   ≈ psPlant / psBaseDiffuse / prop_terrain.psProp — one entry point for three effects;
           matches: GammaToLinear (:217), gamma→exposure→ToneMappingLite (:218-228)
           missing: per-family cutout, normal decode (needs tangent/bitangent/COLOR0), gloss, glow,
                    object-colour assembly, premultiplied alpha
WaterPS  ≈ water_ocean.fx:443-450 without the cWaterQuality lerp, the night factor and the shadow
           factor — and the only surface that skips exposure + ToneMappingLite
tonemap  = posteffect_aa_bloom.fx:465-478 exactly; missing :461 (darkening), :486 (dither),
           :500 (GammaAdjust), and the ColorGrade pass after it
```
