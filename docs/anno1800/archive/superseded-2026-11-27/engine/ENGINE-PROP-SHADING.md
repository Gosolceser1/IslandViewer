# Engine prop shading — the exact pixel-shader formulas and the viewer change

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: the three prop families a shipped island actually uses — `Plant`, `SimplePBR`, `Terrain` —
plus `Grass`/`Pebble` for completeness. Everything below is read out of **the engine's own shipped
HLSL**, not reconstructed from bytecode. Where a value is a viewer decision rather than an engine
fact it is labelled `RenderOmission` / *inferred*.

---

## 0. Result in one paragraph

The archive ships the **shader source**, not just the compiled `.fxo`: 89 `data/shaders/fx/*.fx`
and 67 `data/shaders/include/*.fxh`. The prop effects are `prop_simple_pbr.fx`, `prop_plant.fx`,
`prop_grass.fx`, `prop_pebble.fx`, `prop_decal.fx`, `prop_terrain.fx`, `prop_decal_detail.fx`,
`prop_impostor.fx`, and the engine picks one **by `Prop/Type`** through a 9-entry pointer table at
`0x1451fd340`. Two findings drive the viewer's prop model: the
`.prp` keys that reach a shader are a *much smaller set* than `docs/anno1800/island/PROP-MODELS.md` §3.2 lists (half
of the "Plant-only" group is dead — the shader hardcodes those values), and prop shading is **not**
`ambient + N·L`: it is the same `PbrLighting` stack the terrain and models use, with `Gloss`,
`Metallic`, `Glow` and per-family albedo assembly in front of it. The two unknown `C4b` channels are
now identified: `COLOR0` = a per-vertex **foliage mask** (grayscale, `.x` is the only channel read),
`COLOR1` = a light probe the shipped shader declares and **never reads**.

---

## 1. Where the source is and how to reproduce

```
RdaConsole find  "<game>" "data/shaders/*" --all     # 89 .fx + 67 .fxh + 12 .fxb + 56,832 .fxo
RdaConsole extract "<game>" "data/shaders/fx"      <out>
RdaConsole extract "<game>" "data/shaders/include" <out>
```

`data/shaders/fx` and `data/shaders/include` are the **only** two directories in the whole archive
containing `.fx` / `.fxh` (checked with a global `find "*.fx"` / `"*.fxh"` — every hit is under those
two prefixes). So any "the shader does not read key X" claim below is exhaustive over the shipped
shader source.

The compiled side is still useful for render-state and define-set confirmation:
`tools\ShaderAudit "<game>" --dump "data/shaders/cache/<hash>.fxo" <dir>` → `effect.txt`
(`GlobalDefines`/`LocalDefines`/`Techniques`) + `fxc` `.asm`.

All file:line references below are paths inside the archive; the same text is at
`%TEMP%\opencode\propre-src\data\shaders\...` after the extract above.

---

## 2. Which effect draws which prop — proven

`FUN_141f06ef0` @ `0x141f06ef0` (corpus `renderer.c:503892`) creates one runtime material object
per `Materials/Material` entry and selects the effect with

```c
// renderer.c:503940-503943
FUN_140051850(auStack_58,
              (&PTR_u_data_shaders_fx_prop_simple_pbr__1451fd340)[*(int *)(param_1 + 0x18)]);
FUN_141e7ba20();                       // compile/load the effect variant
```

* `param_1 + 0x18` is the `Prop/Type` enum (same field `docs/anno1800/island/PROP-MODELS.md` §3.3 documents).
* `0x1451fd340` is a 9-entry `char*` table (`ptrstr 0x1451fd340 9`).
* `0x1451f17f0` is the matching 9-entry type-**name** table (`ptrstr 0x1451f17f0 9`).

| Type idx | `Prop/Type` name | effect source |
|---:|---|---|
| 0 | `SimplePBR` | `data/shaders/fx/prop_simple_pbr.fx` |
| 1 | `Plant` | `data/shaders/fx/prop_plant.fx` |
| 2 | `Grass` | `data/shaders/fx/prop_grass.fx` |
| 3 | `Pebble` | `data/shaders/fx/prop_pebble.fx` |
| 4 | `Arctic` | `data/shaders/fx/prop_simple_pbr.fx` |
| 5 | `Decal` | `data/shaders/fx/prop_decal.fx` |
| 6 | `Terrain` | `data/shaders/fx/prop_terrain.fx` |
| 7 | `Decal Detail` | `data/shaders/fx/prop_decal_detail.fx` |
| 8 | `Impostor` | `data/shaders/fx/prop_impostor.fx` |

`prop_culler.fx` is a **compute** shader (GPU instance culling) and contributes no shading.

---

## 3. The vertex contract

### 3.1 What each family's VS declares

| family | VS input struct | fields |
|---|---|---|
| Plant | `VSInputPlant` — `prop_plant.fx:344-353` | `PositionOS:SV_Position`, `NormalOS:NORMAL(0)`, `TangentOS:TANGENT(0)`, `BitangentOS:BINORMAL(0)`, `TexCoord:TEXCOORD(0)`, **`Attributes:COLOR(0)`**, **`LightProbe:COLOR(1)`** |
| SimplePBR | `VSInputProp` — `prop_simple_pbr.fx:67-74` | Position, Normal, Tangent, Bitangent, TexCoord — **no COLOR** |
| Terrain | `VSInputProp` — `prop_terrain.fx:241-248` | identical to SimplePBR |
| Grass/Pebble | `VSInputGrass` — `prop_terrain_object.fxh:238-245` | identical to SimplePBR |

### 3.2 The two `C4b` channels — SOLVED

Decoded from the `.rdm` descriptor block (`docs/anno1800/island/PROP-MODELS.md` §4.4) of every 32-byte plant mesh in
`packages\`:

```
bush_jungle_high_01_lod0.rdm  1350 verts, stride 32
  (0, 6, 0, 4)  sem 0 P  f16x4   offset  0
  (1, 5, 6, 1)  sem 1 N  u32x1   offset  8
  (2, 5, 6, 1)  sem 2 G  u32x1   offset 12
  (3, 5, 6, 1)  sem 3 B  u32x1   offset 16
  (4, 6, 0, 2)  sem 4 T  f16x2   offset 20
  (5, 5, 2, 1)  sem 5 C  u32x1   offset 24     <- COLOR(0)
  (5, 5, 6, 1)  sem 5 C  u32x1   offset 28     <- COLOR(1)
```

Both channels carry **semantic 5** (`C`); they are `COLOR0` and `COLOR1` in declaration order, which
is exactly how D3D matches a semantic name+index. `interpretation` 2 vs 6 does **not** change the
shader-side decode: the only `*2-1` un-bias in the plant VS is applied to Normal/Tangent/Bitangent
(`prop_plant.fx:418-420`); `Attributes` and `LightProbe` are consumed raw.

Histograms over the whole mesh — computed on the two plant meshes decoded vertex-by-vertex
(`bush_jungle_high_01_lod0.rdm`: `COLOR0` is constant `(255,255,255,0)` on all 1350 vertices, i.e.
100 % foliage; `jungle_tree_medium_01_lod0.rdm`: the split below). Every one of the 91
seven-descriptor `.rdm` files in `packages\` has the identical descriptor list; the other 96 have
five descriptors and no `C4b` channel at all (census of all 187 extracted meshes: 91 × 7, 96 × 5):

| channel | channel statistics | meaning |
|---|---|---|
| `C4b` interp=2 → `COLOR0` | `r == g == b`, `a == 0`; distinct values 22; `frac(0)=0.095`, `frac(255)=0.604` | **per-vertex foliage mask.** `1.0` on leaves, `0.0` on the trunk, fractional at the trunk→leaf transition. `prop_plant.fx:422` `float foliageMask = input.Attributes.x;` — `.y/.z/.w` are never read. |
| `C4b` interp=6 → `COLOR1` | 30/71/70/81 distinct values per channel, smooth mid-range | **light probe.** Declared at `prop_plant.fx:352` and referenced only in a **commented-out** line (`prop_plant.fx:471`). The helper that would consume it, `ComputeAmbientOcclusion` (`prop_plant.fx:262`), has no call site. **Dead data in the shipped shader.** |

Confirmation that only plant-family meshes carry them: all 124 `Plant` and all 25 `Grass` `.prp` files
are `P4h_N4b_G4b_B4b_T2h_C4b_C4b` (154 of the 262 local `.prp` files carry the 32-byte format in
total); all 76 `Terrain` files are `P4h_N4b_G4b_B4b_T2h`; 5 of the 37 `SimplePBR` files use the
32-byte format — and `prop_simple_pbr.fx` has no COLOR input, so those two channels are simply
unused for them.

**Scope of every count in this section:** they are over the 262-descriptor reference-preview
extraction (a `packages\` folder that is not in this repository) — 7.7 % of the 3,405 `.prp` the
shipped archives hold (`docs/anno1800/audit/ISLAND-FILES-2026-11-07.csv`) — so the 124/25/76/37 split
describes that sample, not the shipped population.

### 3.3 Packed vector decode

`N4b`/`G4b`/`B4b` → `2.0 * byte / 255.0 - 1.0`, fourth byte padding — matches
`docs/anno1800/island/PROP-MODELS.md` §4.4 and the shader's `* 2.0 - 1.0`.

### 3.4 The per-instance colour

All four prop families read the instance colour from the packed prop constant `data3.x` through
`UnpackPropColor` (`include/functions_prop.fxh:101-110`):

```hlsl
r = ((packed >> 16) & 0xff) / 127.5;    // note: 127.5, i.e. RGB is authored in 0..2
g = ((packed >>  8) & 0xff) / 127.5;
b = ((packed >>  0) & 0xff) / 127.5;
a = ((packed >> 24) & 0xff) / 255.0;
return GammaToLinear(color);            // pow(rgb, 2.2)
```

So `ObjectColor` is **linear** and can exceed 1.0. The island document stores the same colour as
`PropGrid/Instances/None/Color` = four floats (`docs/anno1800/island/PROP-MODELS.md` §7), all `1 1 1 1` in the
example island; that the packer is the exact inverse (`round(r*127.5)`, `round(a*255)`) is *inferred*
from the unpack above, not read from the packer.

Two more packed-bit helpers live next to it: `UnpackAdaptTerrainHeight` (`& 0x01`),
`UnpackTestPropVisibility` (`& 0x08`, inverted), `UnpackUseAlphaDithering` (`& 0x20`),
`UnpackIsTree` (`& 0x40`) — `include/functions_prop.fxh:77-117`. `data3.y` is `positionY_OS` and
`data3.z` is `shadowFadeState` (`prop_plant.fx:407,743`).

---

## 4. Cross-cutting rules

### 4.1 Alpha cutout

`AlphaTest(a, r)` is literally `clip(a - r)` — `include/functions.fxh:146-149`.

| family | cutout |
|---|---|
| Plant | `alphaRef = AirQualityAlphaRefModify(isTree, foliageMask, cAlphaRef)`; early out `AlphaTest(a * cameraAlpha, alphaRef * 0.25)` (`prop_plant.fx:573`); final `AlphaTest(a, alphaRef)` when `MSAA_ENABLED` is **not** defined, otherwise software A2C on `saturate(lerp(alphaRef, a, 2))` (`prop_plant.fx:631-640`) |
| SimplePBR | `AlphaTest(Diffuse.a, ALPHA_REF)` with `#define ALPHA_REF 0.3` — **hardcoded** (`include/model_materials.fxh:39`, used at `include/model_common.fxh:373-375`) |
| Terrain | none — `prop_terrain.fx` never alpha-tests |
| Grass | `AlphaTest(a, min(cAlphaRef * NO_AA_ALPHA_REF_MULTIPLIER, 0.9))`, `NO_AA_ALPHA_REF_MULTIPLIER = 18.0` (`include/prop_terrain_object.fxh:37,420`) |

`cameraAlpha` is the per-pixel foliage thinning term (`prop_plant.fx:325-339`):

```
faceNormal   = normalize(cross(ddx(positionWS), ddy(positionWS)))
camToVertex  = normalize(cCamPosition - positionWS)
fadeOutAlpha = abs(dot(faceNormal, camToVertex))            // 1 facing, 0 edge-on
cameraAlpha  = pow(fadeOutAlpha, 1.0 * foliageMask)          // exponent = edgeAlphaIntensity * mask
```

with `edgeAlphaIntensity` a **local constant `1.0`** (`prop_plant.fx:334`) — not the `.prp` key
`cEdgeAlphaIntensity`, which no shipped shader contains (§12).

`AirQualityAlphaRefModify` (`include/functions_environment.fxh:100-111`) returns
`lerp(1.1, alphaRef, smoothstep(0.1,0.15,|cAirQuality|))` for `isTree && foliageMask > 0.1`, i.e. at
high air quality it is the plain `cAlphaRef`. `isTree` is `PRPF_...0x40` of the packed prop constant
(`include/functions_prop.fxh:114-117`), an engine-side per-prop flag — the viewer has no equivalent
and must report it.

> **Important consequence for the viewer:** `Type SimplePBR` props ignore `cAlphaRef`. 24 of the
> 37 local SimplePBR props carry `cAlphaRef` (13 of them `0.5`, ten `0.3`, one `0.03`; counted over
> the 262-descriptor reference-preview sample, 7.7 % of the 3,405 shipped `.prp`, not the shipped
> population); the shipped effect cuts at `0.3` regardless. A viewer that honours `cAlphaRef` for
> SimplePBR will *not* match the game.
> Proven by grep: `cAlphaRef` occurs in `cloth.fx`, `decal_generate_detail.fx`, `model_frame_cycle.fx`,
> `prop_terrain_object.fxh`, `prop_decal_detail.fx`, `prop_plant.fx` — **not** in
> `prop_simple_pbr.fx`, `model_common.fxh` or `model_materials.fxh`.

### 4.2 Double-sided

`DOUBLE_SIDED` is a **compile-time define** (declared in a `material { define DOUBLE_SIDED }` block),
so the engine ships a separate effect variant for each value.

| family | declares `DOUBLE_SIDED`? | effect |
|---|---|---|
| Plant | yes — `prop_plant.fx:115-121` | `CullMode = NONE` in `sbPlant`, `sbPlantWithoutZPrePass`, `sbPlantAlpha`, `sbPlantShadow`, `sbPlantNormalsDepth` (`prop_plant.fx:1050-1098`) |
| Grass/Pebble | yes — `include/prop_terrain_object.fxh:81-87` | same pattern (`…:401,782,861,873,884,895,910`) |
| SimplePBR | **no** | always the engine default cull |
| Terrain | **no** | always the engine default cull |

**No back-face normal flip.** `psPlant` takes `in bool isFrontFace : SV_IsFrontFace` when
`DOUBLE_SIDED` is defined (`prop_plant.fx:548-550`) but **never reads it**; `input.NormalWS` is only
`normalize`d (`prop_plant.fx:558`). A back-facing leaf is therefore lit with the front normal — that
is the engine's behaviour, and it is why the legacy `.prp` key `cFlipBackfaceNormal` exists but no
shipped shader reads it (§12).

Engine default cull: `CullMode = CCW` → `D3D12_CULL_MODE_BACK` with `FrontCounterClockwise = 0`
(`docs/anno1800/reference/testings/RD3D-PASSBIND.md` §6.2/§6.3, defaults table at `DAT_145f248a0`;
`RD3D-PSO-CACHE.md` §"`+0x1cc` `.FrontCounterClockwise` (0)"). `sbPropReflection { CullMode = CW; }`
(`prop_simple_pbr.fx:439-442`) is the mirrored-view counterpart of that default.

### 4.3 Glow / emissive

Only `SimplePBR` has glow. `prop_plant.fx` and `prop_terrain.fx` set `brdfInput.Glow = float4(0,0,0,0)`
(`prop_plant.fx:607`, `prop_terrain.fx:592`), and neither effect's `material` block declares
`GLOW_ENABLED`.

For `SimplePBR` (`include/model_common.fxh:424-528`):

```
glowMask   = FixBC7GlowArtifacts(normalTex.Sample(...).b)     // B channel of the NORMAL map
Glow.rgb   = diffuseSample.rgb * cEmissiveColor.rgb
Glow.a     = glowMask * effectsEnabled                        // effectsEnabled = input.TexCoord.z
if (!GLOW_ENABLED) Glow = 0
```

then in `PbrLighting` (`include/functions_lighting_base.fxh:178,283`):

```
baseColor  *= 1.0 - saturate(Glow.a)                          // albedo is reduced first
litResult  += Glow.rgb * Glow.a * cGlowBrightness             // then emissive is added
```

`FixBC7GlowArtifacts` (`include/functions.fxh:613-626`) softens the low end so BC7 block noise does
not glow:

```
threshold = 0.35;  if (glow < threshold) glow = pow(glow/threshold, 2) * threshold;
```

So the naive `emissive = cEmissiveColor` is **wrong on two counts**: the emissive is multiplied by
the diffuse albedo *and* by the normal map's blue channel, and it *replaces* part of the lit colour
(`baseColor *= 1-Glow.a`) rather than adding on top of full lighting.

### 4.4 Normal-map decode

Three different conventions ship, one per family — do not unify them.

**Plant** (`prop_plant.fx:583-595`) — `NORMAL_MAP_ENABLED`, blue **ignored**:

```hlsl
float4 n = cPropNormalTex.Sample(s, uv);            // RG = normal XY, A = gloss, B unused
matWS   = MatrixFromRowVectors(TangentWS, BitangentWS, NormalWS);   // rows = T, B, N
normalTS.xy = 2.0 * n.xy - 1.0;
normalTS.z  = sqrt(1.0 - saturate(dot(normalTS.xy, normalTS.xy)));
normalWS    = normalize(MUL(normalTS, matWS));      // = ts.x*T + ts.y*B + ts.z*N
gloss       = n.a;
```

Tangents are **not** negated (`prop_plant.fx:453-454`).
(`MUL(a,b) = mul(a,b)`, `include/defines.fxh:321`; `MatrixFromRowVectors` sets `m[i] = row i`,
`include/intrinsics_dx.fxh:69-78`, so `mul(v, m)` = Σ vᵢ·rowᵢ.)

**SimplePBR** (`include/model_common.fxh:392-460`) — `NORMAL_ENABLED`, blue is **glow**, A is gloss,
and the map is sampled `SHADER_AA_SAMPLES` times with a Toksvig-style gloss clamp:

```hlsl
mtxTangent = MatrixFromRowVectors(input.Tangent, input.BiTangent, input.Normal);
glowSample = FixBC7GlowArtifacts(n.b);
normalTS.xy = 2.0*n.xy - 1.0;  normalTS.z = sqrt(1 - saturate(dot(xy,xy)));
Gloss      += n.a;   Glow.a = mean(glowSample);
Gloss       = min(Gloss, GetMaxGeometryGloss(input.Normal));   // curvature clamp
normalWS    = normalize(MUL(normalTS, mtxTangent));
```

The VS negates tangent and bitangent here (`prop_simple_pbr.fx:165-166`:
`-input.Tangent.xyz`, `-input.Bitangent.xyz`) — the opposite of the plant VS.

**Terrain** (`prop_terrain.fx:388,405-414`) — always on, no define, **swizzled**, and the matrix row
order is different again:

```hlsl
normalSample = cPropNormalTex.Sample(s, uv);            // xy = normal, z unused, a unused
normalSample.xy = normalSample.xy * 2.0 - 1.0;
normalSample.z  = sqrt(1.0 - saturate(dot(normalSample.xy, normalSample.xy)));
tangentMtx      = MatrixFromRowVectors(TangentWS, NormalWS, BitangentWS);  // T, N, B !
normalWS        = normalize(MUL(normalSample.rbg, tangentMtx));            // swizzle .rbg !
```

Tangents **are** negated here (`prop_terrain.fx:372-373`). This `.rbg` swizzle with the
`(T, N, B)` row order is *not* equivalent to the plant form; reproduce it verbatim or terrain props
will shade with a rotated tangent frame.

When `ENABLE_TERRAIN_MATERIAL` is on, the terrain normal map then **replaces** the prop normal:
`SampleTerrainTextures` tri-planar-blends `cPropTerrainNormalTex` and
`TransformTriPlanarNormalMapsToWS` rotates the three taps into world space
(`include/functions_terrain.fxh:56-91`, used at `prop_terrain.fx:296-331`).

### 4.5 Gloss, metallic, AO

| family | gloss | metallic | AO |
|---|---|---|---|
| Plant | `0.0` unless `NORMAL_MAP_ENABLED`, then `normal.a`; `DISABLE_PLANT_GLOSSINESS` → `BRDF_DISABLE_SPEC_LIGHTING` + `BRDF_ENABLE_PER_VERTEX_LIGHTING` (`prop_plant.fx:26-29`); `BRDF_DISABLE_METALLIC`, `BRDF_DISABLE_ENVMAP_REFLECTION`, `DISABLE_SSAO_SAMPLING` are unconditional (`prop_plant.fx:20-24`) | forced 0 | disabled |
| SimplePBR | `normal.a` — `DISABLE_GLOSS_FACTOR` is defined by both model effects (`prop_simple_pbr.fx:23`, `model_pbr.fx:8`), so `model_common.fxh:530-533` is compiled out and `cGlossinessFactor` is dead; then `min(.., GetMaxGeometryGloss(N))`; ×0.6 in the reflection pass | `cModelMetallicTex.r` | `cModelMetallicTex.a` |
| Terrain | `0.0` (or `GetArcticTerrainGloss` under `ENABLE_ARCTIC_SHADING`) | forced 0 | default |

`DISABLE_PLANT_GLOSSINESS` is `1` on 51 of the 124 local `Plant` props — counted over the
262-descriptor reference-preview sample, 7.7 % of the 3,405 shipped `.prp`, not the shipped
population — so this is a *common* case, not an edge case.

### 4.6 Colour space and output compression

* Textures are sRGB → linear with `pow(x, 2.2)` (`GammaToLinear`, `include/functions.fxh:107-109`).
* `CompressLDR` divides RGB by 4 **only when `HDR_ENABLED` is not defined**
  (`include/functions.fxh:85-101`). `HDR_ENABLED` is not `#define`d anywhere in the shipped source —
  it comes from the engine's global define table, and one decoded effect's table carries it
  (`docs/anno1800/tools/SHADER-DECODE.md` §"Proven output"). If it is present the call is a no-op. **Not verified
  per prop effect** (the prop `.fxo` variants were not decoded here) — treat "CompressLDR is a
  no-op" as *inferred*.
* Every family **pre-multiplies alpha** before output: `Color.rgb *= Color.a`
  (`prop_plant.fx:645`, `include/model_common.fxh:645`, `prop_terrain.fx:621`,
  `include/prop_terrain_object.fxh:499`). With `PREMULT_ALPHA_BLEND_STATES`
  (`SrcBlend = ONE, DstBlend = INV_SRC_ALPHA`, `include/defines.fxh:266-271`) this is correct
  premultiplied alpha.

---

## 5. `Plant` — `prop_plant.fx` → `psPlant` (`prop_plant.fx:547-648`)

Effect-wide defines that shape the result (`prop_plant.fx:17-29`):
`DISABLE_GLOBAL_ILLUMINATION`, `BRDF_DISABLE_METALLIC`, `BRDF_DISABLE_ENVMAP_REFLECTION`,
`BRDF_DISABLE_SPEC_ON_ZERO_GLOSS`, `BRDF_SHADOW`, `DISABLE_SSAO_SAMPLING`.

```
// ---------- pixel ----------
N          = normalize(NormalWS)                                  :558
diffuse    = DIFFUSE_ENABLED ? GammaToLinear(tex(cPropDiffuseTex, uv)) : (0.3,0.3,0.3,1)   :560-564
foliageMask= Attributes.x                                         :567
cameraAlpha= pow(|dot(normalize(cross(ddx(ws),ddy(ws))), normalize(camPos-ws))|, 1.0*foliageMask)  :569,325-339
alphaRef   = AirQualityAlphaRefModify(isTree, foliageMask, cAlphaRef)                              :570

clip(diffuse.a * cameraAlpha - alphaRef * 0.25)                   :573   // early out

albedo     = diffuse.rgb                                          :575
albedo    *= (foliageMask > 0.0) ? ObjectColor.rgb * cDiffuseColor : 1.0   :578
albedo    *= ColorBoost                                           :581   // farm-field wind only

// normal + gloss  (§4.4 Plant)
gloss      = NORMAL_MAP_ENABLED ? normalTex.a : 0.0                :576,595

// sun-lit spot, added to albedo so it is modulated by the light
sunLitSpot = saturate(dot(originalNormalOS, lightDirOS))^8.0 * 0.4  :512-519, 40-41
albedo     = saturate(albedo * (1 + sunLitSpot))                    :611

brdf.Albedo = AirQualityAlbedoModify(isTree, foliageMask, albedo)   :606
brdf.Glow   = 0                                                     :607
pbr.Gloss   = gloss ;  pbr.Metallic = 0                             :623-624
lit         = PbrLighting(brdf, pbr)                                :626

Color.a = ObjectColor.a                                             :627
Color.a = AirQualityAlphaModify(isTree, foliageMask, Color.a)       :629
// non-MSAA path:
clip(diffuse.a - alphaRef)                                          :639
ApplyScattering(Color.rgb, Extinction, Inscattering, ws)            :642
Color.rgb *= Color.a                                                :645
Color      = CompressLDR(Color)                                     :647
```

Notes that matter for a viewer:

* The albedo tint `ObjectColor.rgb * cDiffuseColor` is applied **only where `foliageMask > 0`**
  (`:578`). The trunk is untinted — that is deliberate and visible on every tinted tree.
* `Color.a` comes from the **instance** colour alpha, not the texture; after alpha test it is
  effectively 1, so plants are **alpha-tested opaque**, not alpha-blended, on the normal path.
* `cShadowAlphaRef` (`prop_plant.fx:134,861`) is only used by `psPlantShadow`, i.e. it never affects
  the colour pass.
* `isTree` gates three things (`AirQualityAlphaRefModify`, `AirQualityAlbedoModify`,
  `AirQualityAlphaModify`). At high air quality (`|cAirQuality| ≥ 0.15`) all three are identities.

`psPlantNormalsDepth` (`prop_plant.fx:975-1022`) must keep the same silhouette; note it applies
`AirQualityAlphaModify` to the value it alpha-tests (`:997`), which `psPlant` does **not** — a shipped
inconsistency, flagged in the file's own comment.

---

## 6. `SimplePBR` — `prop_simple_pbr.fx` → `psProp` → `psPbrDefault`

`psProp` (`prop_simple_pbr.fx:180-239`) only re-packs the VS output and calls
`psPbrDefault(modelInput, pbrInterface, output, simpleShader)` (`include/functions_pbr.fxh:144-237`),
which runs `psBaseDiffuse` (`include/model_common.fxh:316-563`). Effect-wide defines
(`prop_simple_pbr.fx:1-30`): `ENABLE_SHADER_AA`, `USE_ALPHA_REF` unless `FORCE_ALPHA_BLEND`,
`BRDF_AO`, `BRDF_SHADOW`, `ENABLE_MODEL_WIND_RIPPLES`, `DISABLE_TERRAIN_ADAPTION`,
`DISABLE_SSAO_SAMPLING`, `DISABLE_SEPARATE_AO_TEXTURE`, `DISABLE_GLOSS_FACTOR`,
`DISABLE_MODEL_OPACITY`, `DISABLE_TEXTURE_SCROLL_SPEED`, `DISABLE_DYE_MASK`,
`DISABLE_LOCAL_ENVIRONMENT_BBOX`, `DISABLE_NIGHT_GLOW`.

```
// ---------- pixel ----------
DitheredClip(pixel.xy, FadeState, cPropFadeType > 0)                        :183

Diffuse  = DIFFUSE_ENABLED ? GammaToLinear(tex(cModelDiffTex, uv)) : (0.5,0.5,0.5,1)   :325,361
clip(Diffuse.a - ALPHA_REF)                    // ALPHA_REF = 0.3           :374
Albedo   = Diffuse.rgb * cDiffuseColor                                      :385

// normal / glow / gloss  (§4.4 SimplePBR, §4.3)
Glow.rgb = Diffuse.rgb
Glow.a   = mean(FixBC7GlowArtifacts(normalTex.b)) * effectsEnabled
Glow.rgb *= cEmissiveColor.rgb
if (!GLOW_ENABLED) Glow = 0
Gloss    = saturate(mean(normalTex.a) * cGlossinessFactor)                  :532
// :530-533 is inside #ifndef DISABLE_GLOSS_FACTOR; both model effects define it
// (prop_simple_pbr.fx:23, model_pbr.fx:8), so the shipped gloss is mean(normalTex.a).
Gloss    = min(Gloss, GetMaxGeometryGloss(vertexNormal))                    :538
Albedo  *= ObjectColor.rgb                                                  :562

InitPbr(uv, uv2, ddx, ddy, metallic, aoFactor)                              :186
   metallic = METALLIC_TEX_ENABLED ? cModelMetallicTex.r : 0
   aoFactor = METALLIC_TEX_ENABLED ? cModelMetallicTex.a : 1

pbr.Gloss = Gloss ; pbr.Metallic = metallic ; brdf.AmbientOcclusion = aoFactor
lit = PbrLighting(brdf, pbr)                                                :221

Color0.rgb = lit
Color0.a   = cOpacity * ObjectColor.a        // USE_ALPHA_REF path           :633-638
ApplyScattering(...) ; Color0.rgb *= Color0.a ; Color0 = CompressLDR(...)   :642-647
```

Under `FORCE_ALPHA_BLEND` the alpha path changes (`include/model_common.fxh:571-581,636-638`):

```
Alpha = cOpacity * Diffuse.a * ObjectColor.a     // alpha-tested path is skipped
```

and the technique becomes `PropForceAlpha` (`prop_simple_pbr.fx:493-512`): pass 0 writes depth only
with `clip(alpha - 0.95)` (`psPropDepth`, `:347-352`), pass 1 is `STANDARD_ALPHA_BLEND_STATES`.

---

## 7. `Terrain` — `prop_terrain.fx` → `psProp` (`prop_terrain.fx:383-624`)

Effect-wide defines (`prop_terrain.fx:9-24`): `TRI_PLANAR_TERRAIN_GRIT`, `DISABLE_GLOBAL_ILLUMINATION`,
`BRDF_DISABLE_SPEC_ON_ZERO_GLOSS`, `BRDF_SHADOW`, `WATER_EXCLUDE_PBR`.

```
// ---------- pixel ----------
N          = normalize(NormalWS)                                             :385
diffuse    = GammaToLinear(tex(cPropDiffuseTex, uv))                          :387
nrm        = tex(cPropNormalTex, uv)                                          :388
albedo     = diffuse.rgb ; gloss = 0.0                                        :400-402
normalWS   = <§4.4 Terrain decode>                                            :405-414

#ifdef ENABLE_TERRAIN_MATERIAL                                                 :416-436
    texCoord = PositionWS / cTerrainTexRepetition ; texCoord.y = -texCoord.y
    samples  = SampleTerrainTextures(texCoord, normalWS, input.NormalWS)       // 3x tri-planar
    albedo   = samples.Diffuse.rgb                                             // REPLACES prop albedo
    normalWS = samples.Normal.rgb                                              // REPLACES prop normal
#endif

#ifdef cUseTerrainGrit                                                         :438-451
    gritCoverage = BlendTerrainGrit(albedo.rgb, gloss, PositionWS, normalWS,
                                    float2(0,0), input.NormalWS, cNormalSkirtHeight,
                                    false /*tint later*/, false, false)
#endif

#ifdef cAdaptToTerrainNormal                                                    :457-466
    SampleTerrainHeightNormal(h, nTerrain, PositionWS)
    d = LinearStep(h + cNormalSkirtHeight, h, PositionWS.y)
    terrainBlendFactor = pow(d, 4)
#endif

#ifdef ENABLE_TERRAIN_MATERIAL                                                 :468-491
    // high-pass the prop's own diffuse and multiply it back onto the terrain albedo
    diffuseLOD     = GammaToLinear(texLod(cPropDiffuseTex, uv, 7).g)
    diffuseHighPass= (diffuse.g - diffuseLOD) * 0.5 + 0.5
    diffuseHighPass= lerp(0.5, diffuseHighPass, 8.0)          // contrast
    diffuseHighPass= lerp(diffuseHighPass, 0.5, terrainBlendFactor)
    albedo         = saturate(albedo * diffuseHighPass * 2)
#endif

#ifdef cAdaptToTerrainNormal                                                    :494-506
    if (cNormalSkirtHeight != 0)
        nDotL = abs(dot(input.NormalWS, cLgtDirectionInv.xyz))
        shadowFix = saturate(lerp(0.2, nDotL, 4))
        normalWS  = normalize(lerp(normalWS, terrainNormalWS, terrainBlendFactor * shadowFix))
#endif

#ifdef USE_TERRAIN_TINT                                                         :564-568
    albedo = saturate(albedo * SampleTintMap(PositionWS))
#endif
DitheredClip(pixel.xy, FadeState, cPropFadeType > 0)                           :572
albedo *= ObjectColor.rgb                                                      :575

pbr.Gloss = gloss ; pbr.Metallic = 0                                           :584-585
brdf.Flags = BRDF_FLAG_DISABLE_UNDISCOVERED
lit = PbrLighting(brdf, pbr)                                                   :600
Color.rgb = ApplyUndiscovered(lit, PositionWS)                                 :616
ApplyScattering(...) ; Color.rgb *= Color.a ; CompressLDR(...)                 :618-623
```

`SampleTintMap` / `BlendTerrainGrit` / `SampleTerrainNormal` / `AdjustToTerrainHeight` are the same
functions the terrain surface shader uses, already documented in
`docs/anno1800/island/TINT-COMPOSITION.md` and `docs/anno1800/reference/testings/AGENT-MATSHADER.md`. Terrain props are therefore
**terrain-integrated by construction**: all 76 local terrain props enable `cUseTerrainGrit` and
`ENABLE_TERRAIN_MATERIAL`, and 50 of the 76 set a non-zero `cNormalSkirtHeight`. Those 76 are the
262-descriptor reference-preview sample (7.7 % of the 3,405 shipped `.prp`), not the shipped
population.

**Two key-name traps in this effect:**

* The tint switch here is `USE_TERRAIN_TINT` (`prop_terrain.fx:67-73`, default `true`), **not**
  `cUseTerrainTinting`. A Terrain `.prp` writes `cUseTerrainTinting` (47 of 76 local files set it to
  `1`, 29 to `0`) and that key is dead for Terrain props — the shader never looks at it. The real key
  appears in only 7 of the 76 local files (`pebbles_ice_01..04`, `rock_ice_17/19/20`). Both counts
  are over the 262-descriptor reference-preview sample (7.7 % of the 3,405 shipped `.prp`), not the
  shipped population.
* `cMixTerrainTexWithDiffuse` and `cDiffuseTerrainMixContrast` are dead too; the shipped effect
  hardcodes the mix as the 8×-contrast high-pass above (`prop_terrain.fx:477-489`). The authored
  `cDiffuseTerrainMixContrast` in the shipped data is `8.000000`, i.e. identical to the hardcoded
  constant, so the dead key is harmless *for these assets* — but it is not honoured, so a prop
  authored with a different contrast would be shaded wrong.

---

## 8. `Grass` / `Pebble` — `prop_grass.fx` / `prop_pebble.fx` → `include/prop_terrain_object.fxh`

Neither occurs in the example island. Both go through `psGrass`
(`include/prop_terrain_object.fxh:400-502`):

```
diffuse = GammaToLinear(tex(cPropDiffuseTex, uv))
clip(diffuse.a - min(cAlphaRef * 18.0, 0.9))                  // no-MSAA path   :420
albedo  = AirQualityAlbedoModify(diffuse.rgb) * ObjectColor.rgb * ColorBoost    :423-426
gloss   = 0 (grass) | cGlossiness (pebble)                                      :466-471
lit     = PbrLighting(...) ; Color.rgb *= Color.a ; CompressLDR                 :473-501
```

`prop_grass.fx` defines `DISABLE_GRASS_NORMAL_MAPPING`, `BRDF_DISABLE_SPEC_LIGHTING`,
`ENABLE_PROP_WIND_MOVEMENT`, `ENABLE_PROP_Y_SCALING`, `ENABLE_PROP_VISIBILITY_TEST`,
`ENABLE_USE_ALPHA_DITHERING`. Grass casts no shadow (comment at `prop_grass.fx:11-14`).

---

## 9. Wind

Two mutually exclusive paths, both in the **vertex** shader.

### 9.1 Trunk/leaf wind (default) — `include/functions.fxh:728-762`

```hlsl
// vsPlant: prop_plant.fx:464-467
leafDeflection  = 0.06 * plantScale.y * foliageMask        // LEAF_WIND_DEFLECTION  (prop_plant.fx:38)
trunkDeflection = 0.25 * plantScale.y                      // TRUNK_WIND_DEFLECTION (prop_plant.fx:37)
ComputeWind(positionWS, input.PositionOS, plantPosition, normalWS,
            leafDeflection, trunkDeflection);
```

```hlsl
intensity = pow(saturate(positionOS.y / 3.5), 1.5)
rand      = Rand(centerWS.x, centerWS.z) * centerWS.x * centerWS.z
randomDeflection   = frac(rand) - 0.5
localWindDirection = normalize(cWindDirection + randomDeflection)
windStrength       = cWindStrength + pow(saturate(sin(t*0.4 - x*windDir.x*0.01 - z*windDir.y*0.01)),1.5) * 4.0

// leaf jitter along the vertex normal
pos += normal * (leafDeflection * sin(t*10 + rand + (x+y+z)*10) * windStrength * 0.01)

// trunk swing + lean
swingingFac = localWindDirection * (trunkDeflection * sin(t + rand*0.1) * intensity * max(0.5,windStrength) * 0.15)
leaningFac  = localWindDirection * (trunkDeflection * intensity * windStrength * 0.15)
pos.xz += swingingFac + leaningFac
pos.y  -= length(swingingFac + leaningFac) * 0.15
```

`Rand(a,b) = frac(sin(dot((a,b),(12.9898,78.233))) * 43758.5453)` (`include/functions.fxh:720-723`).
`cWindDirection`, `cWindStrength`, `cTimer` are per-frame constants (`include/constants.fxh:81,109-110`).

### 9.2 Farm-field wind — `include/functions_prop.fxh:230-301`

`FARM_FIELD_WIND` (4 of the 124 local `Plant` props — the 262-descriptor reference-preview sample,
7.7 % of the 3,405 shipped `.prp`, not the shipped population — and every farm field) replaces 9.1
with a gust-line model: a noise-distorted travelling line plus a weak constant sway, and it also
returns a `colorBoost` that multiplies the albedo (`prop_plant.fx:581`):

```hlsl
heightIntensity = pow(saturate(positionOS.y/3.5), 1.5)
lineOffset      = tex(cNoiseTex2, positionWS.xz*0.01).a*2 - 1
noiseSample     = tex(cNoiseTex2, float2(cTimer.x*0.1,0)).ga * 0.5 + 1
lineVariation   = 7*noiseSample.y ; speed = 4 ; size = 10*noiseSample.x
lineSpawnTime   = 16 ; strength = 5
curValue = fmod(abs(x*windDir.x + z*windDir.y + lineOffset*lineVariation - speed*cTimer.x), lineSpawnTime)
... two smoothstep bounce envelopes ...
displacement += heightIntensity * cWindDirection * sin(cTimer.x*7) * cWindStrength * 0.15   // weak constant
displacement *= saturate(max(scaleY, 0.01))
positionWS.xz += displacement
positionWS.y  -= length(displacement) * 0.15
colorBoost     = 1.0 + length(displacement) * cWindColorBoost
```

`cWindColorBoost` is a real `.prp` key (`prop_plant.fx:153-161`, default `3.0`) and reaches the
shader only on this path.

The `.prp` keys `cTrunkWindDeflection` / `cLeafWindDeflection` are **not read** — the shader uses the
compile-time constants `0.25` / `0.06` (§12).

---

## 10. Terrain integration (summary of the switches)

| `.prp` key | family | effect |
|---|---|---|
| `cUseTerrainTinting` | **Plant only** | multiplies albedo by `SampleTintMap(PositionWS)`; Plant additionally applies the `cBoostTerrainTinting` contrast curve `lerp(0.5, tint, 4) * 0.7` clamped to `[0,2]` and `cTerrainTintIntensity` (`prop_plant.fx:473-490`). `SimplePBR` never reads it — `functions_pbr.fxh:24` guards the declaration with `TERRAIN_TINTING_ENABLED`, which `prop_simple_pbr.fx` does not define. `Terrain` uses `USE_TERRAIN_TINT` instead (§7) |
| `cUseTerrainGrit` + `cNormalSkirtHeight` | Terrain (and via `TERRAIN_GRIT_ENABLED`, not set for SimplePBR) | `BlendTerrainGrit` tri-planar grit overlay, slope `pow(saturate(normalY + cGritSlope), 16)`, skirt `normalY = lerp(normalY, 1, pow(1 - saturate((y-h)/skirtHeight), 3))` (`include/functions_terrain.fxh:316-479`) |
| `ENABLE_TERRAIN_MATERIAL` + `cPropTerrainDiffuseTex` / `cPropTerrainNormalTex` / `cTerrainTexRepetition` | Terrain | tri-planar terrain material **replaces** the prop albedo and normal, then the prop's own diffuse is re-injected as an 8×-contrast high-pass (§7) |
| `cAdaptToTerrainNormal` | Terrain | blends the normal to the terrain normal by `pow(d,4)` inside the skirt |
| `cAlignToTerrainNormal` | Plant, Terrain, Grass | vertex-space: `AdaptPropToTerrainHeight` offsets along the terrain normal instead of straight up (`include/functions_prop.fxh:121-157`) |
| `PROP_TINT_ENABLED` + `cPropTintTex` / `cPropTintTiling` / `cPropTintIntensity` | Plant | world-XZ projected tint map multiplied into `plantColor.rgb` (`prop_plant.fx:492-505`) |
| `AdaptTerrainHeight` (per instance) | all | `positionWS = AdaptPropToTerrainHeight(...)`, `AdjustToTerrainHeight` = `y += terrainHeight(x,z) - objectPosY` (`include/functions_terrain.fxh:295-303`) |

`cMixTerrainTexWithDiffuse` and `cDiffuseTerrainMixContrast` are **not** read: the shipped effect
hardcodes the mix as the high-pass with `contrast = 8.0` (`prop_terrain.fx:477-489`).

---

## 11. Render states and techniques

| effect | technique | pass | state block | relevant contents |
|---|---|---|---|---|
| `prop_plant.fx` | `PlantDefault` (`:1120`) | 0 | `sbPlant` (`:1027`) | `ZFunc = EQUAL`, `ZWrite = FALSE` (+ `CullMode = NONE` if `DOUBLE_SIDED`) |
| | | 1 | `sbPlantWithoutZPrePass` (`:1057`) | defaults |
| | | 2 | `sbPlantAlpha` (`:1068`) | `PREMULT_ALPHA_BLEND_STATES` |
| | `PlantShadow` (`:1106`), `PlantNormalsDepth` (`:1150`) | | | colour write off / RGB only |
| `prop_simple_pbr.fx` | `PropDefault` (`:461`) | 0/1/2 | `sbProp` / `sbPropEqual` / `sbPropAlpha` (`:384-407`) | `LESS_EQUAL` / `EQUAL` / `LESS_EQUAL`+premult |
| | `PropForceAlpha` (`:493`) | 0/1 | `sbPropDepth` / `sbPropForceAlpha` | depth-only `clip(a-0.95)`, then standard blend |
| | `PropReflection` (`:514`) | 0 | `sbPropReflection` (`:439`) | `CullMode = CW` |
| `prop_terrain.fx` | `PropDefault` (`:813`) | 0/1/2 | `sbProp` (`:750`) `ZFunc = EQUAL` | |
| | `PropForceAlpha` (`:845`) | — | **empty technique** | |
| | `PropReflection` (`:849`) | 0 | `sbPropReflection` (`:791`) | `CullMode = CW` |

The engine's Z-pre-pass fills depth first (`Props (Z Pre-Pass)`, `RD3D-SHADERS.md:248`), which is why
the colour pass tests `EQUAL`. A single-pass viewer must use `LESS_EQUAL` + depth write instead —
that is a viewer decision, not an engine constant, and should be stated as such in the report.

---

## 12. `.prp` keys that **no shipped shader reads** (absence claim)

Scan: `Select-String` over all **89 `.fx` + 67 `.fxh`** (case-insensitive, `\b<key>\b`), i.e. the
complete shipped shader-source corpus (§1). Zero hits:

`cTranslucency`, `cBackFaceTranslucency`, `cFlipBackfaceNormal`, `cNormalEqualize`,
`cEdgeAlphaIntensity`, `DISABLE_ALPHA_TO_COVERAGE`, `cTrunkWindDeflection`, `cLeafWindDeflection`,
`cSunLitSpot`, `cSunReflectSpot`, `cShadowNoise`, `ENABLE_SHADOW_NOISE`, `cShadowNoiseNear`,
`cShadowNoiseSize`, `cShadowDensity`, `cGritEffect`, `cGritEffectSlopeThreshold`, `cInvertGritEffect`,
`cMixTerrainTexWithDiffuse`, `cDiffuseTerrainMixContrast`, `cModelSpecOcclusionTex`,
`SPEC_OCCLUSION_TEX_ENABLED`, `SPEC_OCCLUSION_USE_2ND_UV`, `cModelShadowBias`,
`EXCLUDE_FROM_SSR_ENABLED`, `LATE_PRE_DEPTH`, `LINEAR_SHADOW_INTERPOLATION_ENABLED`.

Replaced by compile-time constants in the effect:

| dead `.prp` key | shipped constant | where |
|---|---|---|
| `cTrunkWindDeflection` | `TRUNK_WIND_DEFLECTION 0.25` | `prop_plant.fx:37` |
| `cLeafWindDeflection` | `LEAF_WIND_DEFLECTION 0.06` | `prop_plant.fx:38` |
| `cSunLitSpot` | `SUN_LIT_SPOT_INTENSITY 0.4` | `prop_plant.fx:40` |
| `cSunLitSpotSize` | `SUN_LIT_SPOT_SIZE 8.0` | `prop_plant.fx:41` |
| `cEdgeAlphaIntensity` | local `const float edgeAlphaIntensity = 1.0` | `prop_plant.fx:334` |
| `cGritSkirtHeight` | merged into `cNormalSkirtHeight` | `prop_terrain.fx:100` (comment) |
| `cDiffuseTerrainMixContrast` | `const float contrast = 8.0` | `prop_terrain.fx:480` |

Also dead, but per-family rather than globally: `cUseTerrainTinting` for `SimplePBR`
(`TERRAIN_TINTING_ENABLED` not defined, `functions_pbr.fxh:24`) and for `Terrain`
(the effect reads `USE_TERRAIN_TINT` instead, §7); `cUseTerrainGrit` for `SimplePBR`
(`TERRAIN_GRIT_ENABLED` not defined, `functions_pbr.fxh:34`).

**How a key reaches the shader (inferred).** Each prop effect declares the keys it consumes in a
`material { … }` block, e.g. `prop_plant.fx:52-236`, each with `type = bool` / `float` / `color`,
a `default`, and — for textures — a `define = …` link. The engine loads the variant through
`FUN_141e9b9b0(path, &defines, …)` (`renderer.c:503940`), so a `bool` key whose `.prp` value is true
becomes a `#define NAME`, a false one emits nothing, and an absent one falls back to the declared
`default`. That model is consistent with every case inspected (`DOUBLE_SIDED` default false,
`USE_TERRAIN_TINT` default true, `GLOW_ENABLED` default true, `DISABLE_PLANT_GLOSSINESS` default
false) but the define-list construction was **not** traced — see UNKNOWN #2. It matters for exactly
one shipped case: `rock_ice_17/19/20` author `USE_TERRAIN_TINT 0`, and whether that suppresses the
`#define` decides whether those three props are tinted.

Consequences for the viewer: do **not** implement translucency, back-face translucency, back-face
normal flipping, normal equalisation, edge-alpha intensity, sun-reflect spots, shadow-noise, or the
grit-effect slope controls. Implementing them would *add* shading the game does not have.
`cTranslucency`/`cBackFaceTranslucency` in particular have no consumer anywhere in the source —
`BRDF_TRANSLUCENCY` (which would make `PbrLighting` do `nDotL = lerp(nDotL, 1, translucency)`,
`include/functions_pbr_lighting.fxh:302-303`) is **never defined** by any prop effect.

Keys that *are* live and reach a shader:

`DIFFUSE_ENABLED`, `cModelDiffTex`, `cPropDiffuseTex`, `NORMAL_ENABLED`, `NORMAL_MAP_ENABLED`,
`cModelNormalTex`, `cPropNormalTex`, `cModelMetallicTex`, `METALLIC_TEX_ENABLED`, `cDiffuseColor.*`,
`cAlphaRef`, `cShadowAlphaRef`, `cGlossinessFactor`, `cOpacity`, `DOUBLE_SIDED`, `GLOW_ENABLED`,
`cEmissiveColor.*`, `FORCE_ALPHA_BLEND`, `cUseTerrainTinting`, `cBoostTerrainTinting`,
`cTerrainTintIntensity`, `USE_TERRAIN_TINT`, `cUseTerrainGrit`, `cNormalSkirtHeight`,
`cAdaptToTerrainNormal`,
`cAlignToTerrainNormal`, `ENABLE_TERRAIN_MATERIAL`, `cPropTerrainDiffuseTex`,
`cPropTerrainNormalTex`, `cTerrainTexRepetition`, `PROP_TINT_ENABLED`, `cPropTintTex`,
`cPropTintTiling`, `cPropTintIntensity`, `FARM_FIELD_WIND`, `cWindColorBoost`,
`DISABLE_PLANT_GLOSSINESS`, `FADE_OUT_SHADOW`.

`FADE_OUT_SHADOW` is `1` on **0** of the 124 local `Plant` props (the 262-descriptor reference-preview
sample, 7.7 % of the 3,405 shipped `.prp`, not the shipped population), so it is a live-but-unused
switch.
`BRDF_TRANSLUCENCY` — the only thing that would make `PbrLighting` do
`nDotL = lerp(nDotL, 1, translucency)` — is present only as a commented-out
`//#define BRDF_TRANSLUCENCY` (`include/functions_lighting_base.fxh:67`) and is therefore never
defined by any effect.

---

## 13. The viewer change

This section records what the viewer implements and what it still owes. Prefer the symbol names
(`PropShaderSource`, `_propPipeline`, `PropMaterial`, `RdmVertex`) over line numbers.

### 13.1 Data the viewer keeps

`src\IslandEditor.Viewer\Assets\RdmMesh.cs:105` keeps the position, normal, uv and the tangent/bitangent
pair the normal map needs:

```csharp
public readonly record struct RdmVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector3 Tangent, Vector3 Bitangent, Vector4 Color0 = default, bool HasColor0 = false);
```

`COLOR0` is kept as a single float — the plant foliage mask, §3.2 — and uploaded as `R32_Float`;
only `COLOR1` (the unused light probe) is dropped.

`PropMaterial` (`src\IslandEditor.Viewer\PropDescriptor.cs`) parses
`DiffusePath, NormalPath, MetallicPath, DiffuseColor, AlphaRef, DoubleSided, Glow, Emissive`; the live
keys of §12 (`Opacity`, `GlossinessFactor`, `ForceAlphaBlend`, `UseTerrainTint`, `BoostTerrainTint`,
`TerrainTintIntensity`, `PropTint*`, `UseTerrainGrit`, `NormalSkirtHeight`, `EnableTerrainMaterial`,
`TerrainTexRepetition`, `PropTerrainDiffuse/Normal`, `FarmFieldWind`, `WindColorBoost`,
`DisablePlantGlossiness`, `AlignToTerrainNormal`) are consumed except `Opacity`, `ForceAlphaBlend`,
`PropTint*`, `FarmFieldWind`/`WindColorBoost` and `DisablePlantGlossiness`; `GlossinessFactor` is not
parsed from a `.prp` (the model effects compile it out, §4.5).

`PropScene.Load` resolves the diffuse, the Terrain/Plant `cPropNormalTex`, the model
`cModelNormalTex` (`NORMAL_ENABLED=1`) and `cModelMetallicTex` (`METALLIC_TEX_ENABLED=1`), each by the
same `<stem>_0.dds` rule, and counts resolved / NOT FOUND / no-key per family.

### 13.2 Replacement prop pixel shader

Three entry points, selected by `PropModel.Type` (the `.prp` `Type` string; the effect choice is the
table in §2). Constant block must carry the material values; the two `C4b` channels and the
tangent/bitangent go in the vertex layout (32 B → 60 B).

```
PropInput: POSITION(f32x3) NORMAL(f32x3) TEXCOORD0(f32x2)
           TANGENT(f32x3) BINORMAL(f32x3) COLOR0(R32_Float)                // 60 B
```

**Plant** (exact, from §5):

```hlsl
float4 diff = GammaToLinear(diffuseTex.Sample(aniso, uv));
float  mask = input.color0.x;                                   // foliage mask
float3 camToV = normalize(camPos - ws);
float3 faceN  = normalize(cross(ddx(ws), ddy(ws)));
float  camA   = pow(abs(dot(faceN, camToV)), 1.0 * mask);
float  aRef   = cAlphaRef;                    // AirQualityAlphaRefModify is identity at high air quality
clip(diff.a * camA - aRef * 0.25);
float3 albedo = diff.rgb;
albedo *= (mask > 0.0) ? instanceColor.rgb * cDiffuseColor : 1.0;
float3 N = normalWS;
float  gloss = 0.0;
if (normalMapEnabled) {
    float4 n = normalTex.Sample(aniso, uv);
    float3x3 m = float3x3(T, B, N);                              // rows T, B, N
    float3 ts; ts.xy = 2*n.xy - 1; ts.z = sqrt(1 - saturate(dot(ts.xy, ts.xy)));
    N = normalize(mul(ts, m));  gloss = n.a;
}
clip(diff.a - aRef);
float3 lit = Lighting(albedo, N, gloss, 0.0, float3(0,0,0), aoDisabled: true);
out.rgb = lit * instanceColor.a;  out.a = instanceColor.a;
```

**SimplePBR** (exact, from §6): the glow triple is the part most easily got wrong —

```hlsl
float4 diff = GammaToLinear(diffuseTex.Sample(aniso, uv));
clip(diff.a - 0.3);                                              // ALPHA_REF, not cAlphaRef
float3 albedo = diff.rgb * cDiffuseColor * instanceColor.rgb;
float4 n = normalTex.Sample(aniso, uv);
float3 ts; ts.xy = 2*n.xy - 1; ts.z = sqrt(1 - saturate(dot(ts.xy, ts.xy)));
float3 N = normalize(mul(ts, float3x3(T, B, N)));
float  gloss = saturate(n.a * cGlossinessFactor);
// ^ inside #ifndef DISABLE_GLOSS_FACTOR, which prop_simple_pbr.fx:23 defines: shipped gloss = n.a
float  glowA = FixBC7GlowArtifacts(n.b) * (glowEnabled ? 1 : 0);
float3 glow  = glowEnabled ? diff.rgb * cEmissiveColor : 0;
albedo *= 1.0 - saturate(glowA);
float3 lit = Lighting(albedo, N, gloss, metallicTex.r, glow, ao: metallicTex.a);
out.rgb = (lit + glow * glowA * cGlowBrightness) * alpha;  out.a = alpha;
```

**Terrain** (exact, from §7): the tri-planar terrain material replace + 8×-contrast high-pass
re-injection + grit skirt + `SampleTintMap`. All of the helper functions are already implemented for
the terrain surface pass in `src\IslandEditor.Viewer\Terrain\Terrain.cs` /
`TerrainMaterialColors.cs` / `TintAtlas.cs` and should be **shared**, not re-derived.

### 13.3 Pipeline states

Today both prop PSOs are **identical**: `_propPipeline` is built with
`RasterizerState = RasterizerDescription.CullNone` (`Dx12Viewer.cs:2597`) and
`_propPipelineTwoSided` copies the same description and sets `CullNone` again (`:2598-2599`), so
`mesh.DoubleSided` currently changes nothing, and `DoubleSided` props get the same no-cull raster
state as everything else. `BlendState = BlendDescription.Opaque`,
`DepthStencilState = DepthStencilDescription.Default` (`:599-601`). Needed:

| PSO | cull | blend | depth |
|---|---|---|---|
| prop opaque | `Back` (front = CW, matching `FrontCounterClockwise = false`) | none | `LessEqual`, write on |
| prop opaque double-sided | `None` | none | `LessEqual`, write on |
| prop alpha (Plant `sbPlantAlpha`, SimplePBR `PropForceAlpha`) | as above | `ONE / INV_SRC_ALPHA` premultiplied | `LessEqual`, write **off** |

The engine itself tests `EQUAL` because it runs a Z pre-pass (`§11`). Using `LessEqual` is a viewer
deviation and must be reported.

### 13.4 `RenderOmission` list the viewer must keep printing

These are engine terms the viewer cannot reproduce from the shipped bytes alone; each is a real
visual difference, so each must print once per run (per `AGENTS.md`):

* `clustered lighting` — `GetPointLighting`/`GetSpotLighting` read a cluster texture
  (`include/functions_lighting_base.fxh:264-275`); the viewer has no light list.
* `shadow map` — `SampleShadowMap` / `psShadow2Obj` (`include/functions_shadow.fxh:189-205`).
* `ambient occlusion / LSAO / SSAO` — `SampleAmbientOcclusion`, and `DISABLE_SSAO_SAMPLING` for plants.
* `global illumination` — `DISABLE_GLOBAL_ILLUMINATION` is defined for Plant and Terrain props.
* `environment cubemap` — `EnvIrradiance`, `GetSpecularEnvironmentRadiance`
  (`include/functions_pbr_lighting.fxh:40-77`). `BRDF_DISABLE_ENVMAP_REFLECTION` for plants.
* `atmospheric scattering` — `ApplyScattering` (`prop_plant.fx:642`, `prop_terrain.fx:618`).
* `undiscovered mask` — `ApplyUndiscovered` (`prop_terrain.fx:616`).
* `air quality` — `|cAirQuality|` from the graphics settings; assume high quality (identities).
* `prop visibility map` — `TestPropVisibility` / `SamplePropVisibilityMap`
  (`include/functions_prop.fxh:162-209`); needs the prop grid's visibility textures.
* `LOD fade dithering` — `DitheredClip(pixelPos, FadeState, cPropFadeType > 0)`; the viewer draws no
  LODs, so `FadeState = 1`.
* `MSAA alpha-to-coverage` — `SoftwareAlphaToCoverage`; only relevant with MSAA.
* `prop colour palette` — `Colors/Count` per prop; no instance field selects an entry
  (`docs/anno1800/island/PROP-MODELS.md` §9 #6).
* `isTree` — `PRPF_...0x40` per-prop flag; gates the three `AirQuality*` functions.
* `water interaction` — commented out in both effects (`prop_simple_pbr.fx:185-211`,
  `prop_terrain.fx:508-534`).

### 13.5 Verification after the change

Per `AGENTS.md` "Test the whole population, never one island", the gates are:

* `SequenceCore --island-audit "<game>" <csv>` with no island filter — every `.a7minfo` read;
* `IslandViewer --dump-props` over the full island list — `0 unresolved reference(s)`, or a
  `RenderOmission` classified as a dev/test placeholder, CLOTH, DECAL, LIGHT or runtime marker;
* one headless frame per island (`IslandViewer --game "<game>" --island <stem> --screenshot
  <path.png> --size WxH`) and at least one render per world size (64/128/192/256/384/768 WS).

Reports and the gate table: `docs/anno1800/audit/ALL-ISLAND-TESTS.md`. Two targeted prop checks
that exercise every rule at once:

* `bush_jungle_02_medium` (`packages\colony01_m_06\...\bushes\bush_jungle_02_medium.prp`):
  `Type Plant`, `NORMAL_MAP_ENABLED 1`, `DOUBLE_SIDED 1`, `cAlphaRef 0.588`,
  `cUseTerrainTinting 1`, 32-byte mesh. It must show leaf cards that thin out at grazing angles
  (§4.1), no culling (§4.2), a tinted canopy over an untinted trunk (§5, `prop_plant.fx:578`), and a
  gloss response from `normalTex.a` (§4.5).
* any `Type SimplePBR` prop with `GLOW_ENABLED 1` and `cAlphaRef 0.5` — e.g.
  `packages\moderate_3rdparty06_01\...\fences\chain_fence_02.prp`: the cutout must come from the
  hardcoded `0.3`, **not** `0.5` (§4.1), and the emissive must be
  `diffuse.rgb * cEmissiveColor * normalTex.b` with the albedo reduced by `1 - Glow.a` (§4.3).

---

## 14. UNKNOWN

| # | question | what was tried |
|---|---|---|
| 1 | Which **technique** (and which of the 3 state-block slots) the engine binds per prop, i.e. when it chooses `sbPlantAlpha` vs `sbPlant`, and `PropForceAlpha` vs `PropDefault` | the effect side is fully known (§11); the choosing code is in the prop draw path (`FUN_141f07a90` / `FUN_141f08440`, `RD3D-RENDERERS.md` §"0x02 props") and was **not** decompiled here. The `.prp` `FORCE_ALPHA_BLEND` key implies `PropForceAlpha`, and `CPropObject::m_ForceZPrePass` is named in the `sbPropEqual` comment, but neither mapping is proven |
| 2 | Whether the material key/value map is passed to the effect loader as a whole (so a dead key becomes a harmless unused `#define`) or filtered against the `material` block first | `FUN_141e9b9b0(path, &defines, …)` is called at `renderer.c:503940` but the `defines` list construction was not traced. §12 is therefore a claim about the **shader source**, which is what decides the output either way |
| 3 | Exact meaning of `.rdm` `interpretation` 2 vs 6 on a `C4b` channel | both are 4×8 UNORM in the shader and neither is un-biased (§3.2); the distinction is an exporter hint, not a decode difference. Why the exporter writes 2 for the mask and 6 for the probe is not established |
| 4 | `isTree` (`PRPF_...0x40`) and `AdaptTerrainHeight` (`PRPF_...0x01`) are packed into the per-instance constant `data2.w`/`data3.x` — where the engine sets them from the `.prp` | `UnpackIsTree` / `UnpackAdaptTerrainHeight` are proven (`include/functions_prop.fxh:77-117`); the producer of the packed word was not traced |
| 5 | `effectsEnabled` (`input.TexCoord.z`) — a per-instance "sequence disables effects" flag that scales the glow mask | set by `EffectsEnabled(modelConstant)` in `include/model_common.fxh:174` for models; the prop equivalent (`psProp` passes `1`) means props always have effects enabled — *inferred*, not proven |
| 6 | The exact `cGlowBrightness` value | a `cbPerFrame` field (`include/constants.fxh:127`); its writer is in the per-frame constant upload and was not traced. The viewer applies no glow, so no number is needed until that pass exists |
| 7 | `GetMaxGeometryGloss` uses `ddx/ddy` of the **vertex** normal (`include/model_common.fxh:536`), so the SimplePBR gloss clamp is resolution-dependent | reproduced verbatim in §6; the intent (a screen-space roughness floor) is clear but not documented by the engine |
| 8 | Whether `prop_terrain.fx`'s `PropForceAlpha` empty technique (`:845-847`) is a shipped no-op or an artefact | the technique exists with no passes; `ENABLE_ARCTIC_SHADING`-only effects aside, nothing in the source explains it |

---

## 15. Evidence index

| claim | evidence |
|---|---|
| shader **sources** ship in the archive | 89 `data/shaders/fx/*.fx` + 67 `data/shaders/include/*.fxh`; global `find "*.fx"`/`"*.fxh"` returns nothing outside those two prefixes |
| `Prop/Type` → effect path | `FUN_141f06ef0` @ `0x141f06ef0`, corpus `renderer.c:503892`; the table lookup is `renderer.c:503940-503943`; `ptrstr 0x1451fd340 9` and `ptrstr 0x1451f17f0 9` |
| `C4b` interp 2 = `COLOR0` = foliage mask | `.rdm` descriptor list (`sem 5` twice, offsets 24/28) + `prop_plant.fx:351-352,422,567,578`; per-vertex histogram over `jungle_tree_medium_01_lod0.rdm` / `bush_jungle_high_01_lod0.rdm` |
| `C4b` interp 6 = `COLOR1` = unused light probe | `prop_plant.fx:352`, only other reference is the comment at `:471`; `ComputeAmbientOcclusion` (`:262`) has no call site |
| plant alpha rule | `prop_plant.fx:325-339,569-573,631-640`; `AlphaTest` = `clip(a-r)` at `include/functions.fxh:146-149` |
| SimplePBR alpha rule | `include/model_materials.fxh:39` `#define ALPHA_REF 0.3`; `include/model_common.fxh:373-375` |
| `cAlphaRef` unused by SimplePBR | grep over all 156 source files: absent from `prop_simple_pbr.fx`, `model_common.fxh`, `model_materials.fxh` |
| double-sided = cull only, no normal flip | `prop_plant.fx:115-121,548-550,558,1050-1098`; `isFrontFace` never read |
| engine default cull | `docs/anno1800/reference/testings/RD3D-PASSBIND.md` §6.2 (`CCW`→`D3D12_CULL_MODE_BACK`) and §6.3 (defaults at `DAT_145f248a0`); `RD3D-PSO-CACHE.md` `+0x1cc FrontCounterClockwise (0)` |
| glow formula | `include/model_common.fxh:424-528`; `include/functions_lighting_base.fxh:178,283`; `include/functions.fxh:613-626` |
| normal-map decode, 3 variants | `prop_plant.fx:583-595`; `include/model_common.fxh:392-460`; `prop_terrain.fx:388,405-414`; `include/intrinsics_dx.fxh:69-78`; `include/defines.fxh:321` |
| wind formulas | `include/functions.fxh:728-762` + `prop_plant.fx:37-38,464-467`; `include/functions_prop.fxh:230-301` |
| terrain integration | `prop_terrain.fx:416-506,564-568`; `include/functions_terrain.fxh:37-91,145-154,240-303,316-479` |
| dead `.prp` keys | case-insensitive `\bkey\b` scan over all 89 `.fx` + 67 `.fxh` → 0 hits (§12) |
| `BRDF_TRANSLUCENCY` never defined | only occurrence of a definition is the commented `//#define` at `include/functions_lighting_base.fxh:67`; all uses are `#ifdef` |
| local `.prp` tallies (124 Plant / 25 Grass / 37 SimplePBR / 76 Terrain) | own scan of the 262 `.prp` files under `packages\` — the 262-descriptor reference-preview extraction, 7.7 % of the 3,405 shipped `.prp` (`docs/anno1800/audit/ISLAND-FILES-2026-11-07.csv`), so these tallies describe that sample, not the shipped population |
| techniques and state blocks | `prop_plant.fx:1027-1162`; `prop_simple_pbr.fx:384-526`; `prop_terrain.fx:750-861` |
| current viewer gap | `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs` `PropShaderSource` (prop shader) and `_propPipeline` / `_propPipelineTwoSided` `:2597-2599` (both `CullNone`); `src\IslandEditor.Viewer\Assets\RdmMesh.cs:105` (vertex carries tangent/bitangent and `COLOR0`; only `COLOR1` is dropped); `src\IslandEditor.Viewer\PropModels.cs` (diffuse, Terrain/Plant normal, model normal and metallic are resolved) |

---

## 16. Reproduce

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$out  = "$env:TEMP\opencode\propre-src"

# 1. the shader source (89 .fx + 67 .fxh) — do NOT extract data/shaders/cache (9 GB of .fxo)
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/fx"      $out
.\tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe extract $game "data/shaders/include" $out

# 2. the Prop/Type -> effect table
$env:ANNO_LOCK_WAIT = "180"
.\tools\annore\ghidra.ps1 --project ghproj_renderers ptrstr 1451fd340 9   # effect paths
.\tools\annore\ghidra.ps1 --project ghproj_renderers ptrstr 1451f17f0 9   # type names

# 3. the effect-selection call site (corpus line 503941)
Select-String -Path "$env:TEMP\opencode\annore\corpus\renderer.c" -Pattern "prop_simple_pbr__1451fd340"

# 4. one compiled variant, for render states + the define table
.\tools\ShaderAudit\bin\Debug\net10.0\ShaderAudit.exe $game --dump "data/shaders/cache/<hash>.fxo" "$env:TEMP\propeffect"

# 5. the .rdm vertex descriptor list of a plant mesh (the two C4b channels)
#    format: root@0x10 -> meta@root+4 ; meta+0x04 = formatIdentifiers, meta+0x0C = vertex buffer
```

The `.rdm` walk used for §3.2 is 20 lines of Python: read `u32(0x10)` → root, `u32(root+4)` → meta,
`u32(meta+4)` → formatIdentifiers block (header at `off-8`: count, stride), then each record's `+0`
is a container offset whose own `off-8` header gives the descriptor count/stride; each descriptor is
`u32 semantic, u32 storage, u32 interpretation, u32 componentCount`.



---

## Viewer status (2026-11-06): Terrain-family tint

`PropPS` applies `USE_TERRAIN_TINT` (`prop_terrain.fx:564-568`) to props whose `.prp` `<Type>` is
`Terrain` (table index 6, `PTR_DAT_1451f17f0`), unless a material authors `USE_TERRAIN_TINT 0`. The tint
atlas is bound at `t8` (prop root table 7, after the height map and the two irradiance cubes) and decoded
with the same `UncompressTintColor` constants as the terrain surface (uploaded in the prop `b1` block,
dwords 20-39).

`ENABLE_TERRAIN_MATERIAL` (`:416-491`) is ported: a Terrain prop whose material enables it and whose
`cPropTerrainDiffuseTex` / `cPropTerrainNormalTex` resolve to `<stem>_0.dds` samples them tri-planar at
`PositionWS / cTerrainTexRepetition` (the effect's declared default 4.0 when absent, reported), replaces
albedo and normal, and keeps the 8x high-pass of its own diffuse green channel against LOD 7, faded
by `pow(LinearStep(h + cNormalSkirtHeight, h, y), 4)` when `cAdaptToTerrainNormal` is set. Binding: root
table 1 is a per-mesh run `[t0 diffuse, t9 terrain diffuse, t10 terrain normal]`; `toneMap.z` carries the
repetition (0 = off) and `ambientShare.w` the skirt height. Prop textures now upload with a 2x2-box mip
chain (square power-of-two only) so the LOD 7 sample exists; the shipped DDS mips are not used.

Applied: the grit overlay (`cUseTerrainGrit`, `:438-451`) and the terrain-normal blend
(`cAdaptToTerrainNormal`, `:493-506`); the grit map uses a wrap sampler instead of
`cLinearMirrorSampler`, which is printed as the remaining deviation.

Props now also run the shipped aerial perspective (`prop_simple_pbr.fx:175` ComputeScattering,
`model_common.fxh:642` / `prop_terrain.fx:618` ApplyScattering): the prop `b1` block (512 B) carries a
per-frame copy of `cbScattering` (dwords 48-75) plus `cCamPosition`, `cDayNight`, `cTimeOfDay` (76-87).
It is evaluated per pixel; the shipped vertex shader evaluates it per vertex.

### 4.5a METALLIC_TEX_ENABLED, from bytecode (2026-11-07)

No shipped `.fx`/`.fxh` source contains this branch: `model_common.fxh:618` sets `Metallic = 0`.
The compiled variant does have it. The variant used is
`cache/1322b0ad…_0c20b164…_018b50ca2b739bc4a48267fe41bb70f6.fxo` (defines `METALLIC_TEX_ENABLED
DIFFUSE_ENABLED NORMAL_ENABLED GLOW_ENABLED`), dumped with `tools\ShaderAudit --file … --dump`, in
`03_psProp.asm`:

| line | instruction | meaning |
|---|---|---|
| 361 | `sample_d r0.zw, v2.xy, T7.yzxw` | `cModelMetallicTex`: r0.z = **R (metallic)**, r0.w = **A (AO)** |
| 362-366 | `r2 = albedo * (1 - min(glow,1)) * (1 - metallic)` | diffuse colour |
| 367-368 | `r4 = lerp(0.04, albedo*(1-glow), metallic)` | specular F0 |
| 374-379 | min/mad/0.5 pairs | identity on [0,1] (a clamp of ao > 1) |
| 380-382 | `aoAmbient = 1 + cAOIntensity*(ao-1)`, `sunAO = 1 + cSunAO*cAOIntensity*(ao-1)` | CB2[0][14].y / .x |
| 486-491 | `SO = 1 + cSOIntensity*((aoAmbient*0.5+0.5)-1)` | CB2[0][14].z |
| 495-498 | ambient diffuse * aoAmbient; env specular F0 * cLgtAmbient * SO | |
| 542-545 | sun diffuse * sunAO * PI | sun specular is not occluded |

In this variant, `cOverrideMetallicEnabled` / `cOverrideMetallicValue` are compiled as `[unused]`.
The viewer ports the table above, gated per draw on a bound `cModelMetallicTex`.
