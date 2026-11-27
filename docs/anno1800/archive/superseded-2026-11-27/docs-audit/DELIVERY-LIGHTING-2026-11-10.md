# Runtime delivery chain — lighting, shadows, reflections, post-processing

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-10 (doc)
Supersedes: -        Superseded by: -

**Date:** 2026-11-10. **Scope:** trace every resource of the lighting/shadow/reflection/post
subsystem from **game data or config → reader → decoded value → GPU resource → binding → pass**,
and classify where the chain stops.

**Games/artefacts used:** Anno 1800 retail install (`<steam>\Anno 1800\maindata`), shipped shader
sources at `reference/shaders/1800/data/shaders/`, extracted data in `%TEMP%\opencode\amb-census`
(89 ambient documents, extracted this session with `RdaConsole extract`).

**Population, not a sample.** The ambient census is **all 89** documents under
`data/config/engine/ambientsettings/local/` (89 files, 256,501 B). The `.cfg` light census is the
whole `READER-PRP-2026-11-10-census.tsv` population (3,405 `.prp` + 7,927 `.cfg`). No island was
picked as "representative". Where an older document says "82 shipped ambient documents", that is the
**subset that carries the cube/atmosphere fields**: 82 of 89 documents have
`DiffuseCubePath0..2`, `SpecularCubePath0..2`, `EnvironmentRotation`, `SkyCloudDensity`; the other 7
are variant/test documents without them. 89 is the file count.

**Rules applied.** No value is invented. A config field whose *producer* is unrecovered stays
UNKNOWN and is labelled as such. A target the engine renders every frame is **D**, not "missing
data".

---

## 0. Class legend

| class | meaning | test it fails |
|---|---|---|
| **A** | data exists, **not read** — the field/file is shipped and the viewer never parses or opens it | the reader has no call site |
| **B** | read, **not fully decoded** — parsed and uploaded, but a producer, a clamp, a selector or a gate is unrecovered, so the value is INFERRED or neutral | the value carries a `RenderOmission`/`INFERRED` note or a neutral stand-in |
| **C** | decoded, **not uploaded or not bound** — the value/resource exists in the viewer and never reaches a shader, or reaches one pass and not another | a missing `SetGraphicsRoot…`, a missing SRV, or an unused field |
| **D** | **not in files** — generated at runtime by the engine each frame, or genuinely absent from the archives | the engine produces it in a pass; the archives hold no file |
| **✓** | delivered end to end, verified at the shipped shader line | — |

A row can be honest about a benign gap; "A but benign" is still recorded, with the reason.

---

## 1. The chain in one picture

```
island bundle ─ gamedata.data ─> GlobalAmbientName ─> ambientsettings/local/<area>.xml  (89 docs, 125 tags)
                                                    └─> ambientsettings/global/<global>.xml  (7 keyframe graphs)
   ambient    ─> AmbientSettings.cs:110-204 ─> TerrainMesh fields ─> BuildConstants (Frame.cs:149-245)
              ─> cbScattering dwords 0..59 / cbPerFrame (shipped path, ShippedPlants.cs:480-561)
   .cfg LIGHT ─> NOT READ (1,917 blocks / 726 files) ─> (engine: cluster buffer, 32×16×16 cells)
   world      ─> ShadowPass (1 partition, 2048²) ─> SRV t6 terrain / t4 props ─> ShadowFactor()
   water      ─> ReflectionPass (terrain only, 1 mip) ─> SRV slot 30 ─> t8 ─> WaterReflectionFilter()
   sky        ─> SkyPass (sky.fx port, 3 cube maps) ─> writes the same scene colour target
   post       ─> PostChain (bright→4 blurs→combine) ─> LUT t3, blue noise t4, exposure t5 ─> back buffer
   eye adapt  ─> EyeAdaptationPass (3 dispatches) ─> exposure buffer t5 of every post window
```

---

## 2. Ambient documents — light, atmosphere, water, weather

Source: `data/config/engine/ambientsettings/local/<area>.xml` (89 docs, **125 distinct tags**,
51 read by the viewer, 62 unread — measured by parsing every document and testing each tag against
the viewer's string literals).

### 2.1 Delivered end to end (✓)

| # | item | source field | reader | last stage | engine evidence | class |
|---|---|---|---|---|---|---|
| d1 | sun direction | `<LightDirection>` | `AmbientSettings.cs:139` (`SunDirections`), `:302` (`Vector`) | `Dx12Viewer.Frame.cs:542` → `BuildConstants[16..18]` → `Terrain.hlsl:1076`, `Prop.hlsl:471` | `functions_lighting_base.fxh:1006` `lightDirWS = -cLgtDirection` | ✓ (with d2) |
| d2 | sun colour | `<AmbientVariance>`, `<DiffuseVariance>` × `AmbientGraph`/`DiffuseGraph` | `AmbientSettings.cs:74-94,140-141,157-158` | `Frame.cs:186-193` → `constants[24..26]`, `[28..30]` | `functions_pbr_lighting.fxh:54`, `:74`; `cbPerFrame+0x170/+0x180` = `0x141e682aa/0x141e682c6` | ✓ |
| d3 | exposure | `<Exposure>` 0.45–0.93 (69/89 docs) | `AmbientSettings.cs:171` → `TerrainBuilder.Ambient.cs:73` | `PostChain.cs:402` → `post1.x` → `Post.hlsl:211` | `posteffect_aa_bloom.fx:473` `color.rgb *= cExposure` | ✓ |
| d4 | tone map | `<ToneMappingMaxLinear>`, `<ToneMappingWhite>`, `<ToneMappingEnabled>` (=1 in all 69 docs that carry it) | `AmbientSettings.cs:180-183` → `TerrainBuilder.Ambient.cs:74-76` | `PostChain.cs:403-405` → `post1.y/.z/.w` → `Post.hlsl:212-215` | `posteffect_aa_bloom.fx:41-89`, `:475-478` | ✓ |
| d5 | colour-grading LUT | `<LUTTexturePath>` — `.png` in 28 docs, `.psd` in 20, empty in 40, absent in 1 | `AmbientSettings.cs:182` → `ShippedPost.cs:118-142` → `ColorGradingLut.cs:26-74` (32³) | `Dx12Viewer.PostEffects.cs:194-299` → Texture3D → `PostChain.cs:327` (t3) → `Post.hlsl:225-228` | `posteffect_colorgrade.fx:38-60`; rect `(0,0)-(1024,32)` proven by pixel test (`ENGINE-ATMOSPHERE.md` §4.4); converter `0x141c89cd0` | ✓ (28/89); **D** for the 20 `.psd` (see #30) |
| d6 | blue noise | `data/graphics/effects/noise/blue_noise_32_0.dds` (32², R8) | `ShippedPost.cs:155-181` | `Dx12Viewer.PostEffects.cs:319-380` → `PostChain.cs:333` (t4) → `Post.hlsl:64` | path literal `0x14520a9c0`, load `0x141e66650` | ✓ |
| d7 | water block | `<Water><WaterColorDeep/Shallow>`, `<ViewDepth>`, `<Absorption>`, `<LightDepth>` | `AmbientWater.cs:63-77` | `WaterPass.cs:101-105`, `:169-178` → `Terrain.hlsl:1307-1344` | `water_ocean.fx:443`, `:454-455` | ✓ |
| d8 | sun/shadow AO | `<SunAO>`, `<AOIntensity>`, `<SpecOcclusionIntensity>` (82/71/71 docs) | `AmbientSettings.cs:199-201` → `TerrainBuilder.Ambient.cs:108-110` | prop path `Dx12Viewer.Props.cs:903-905` → `Prop.hlsl:51,483-485`; shipped path `ShippedPlants.cs:520-522` | `cbPerFrame+0xE0/+0xE4/+0xE8` = `141e67dc8…` | ✓ |
| d9 | environment rotation | `<EnvironmentRotation>` 0–0.88 rad (82 docs) | `AmbientSettings.cs:190` → `TerrainBuilder.Ambient.cs:105` | terrain: `PostEffects.cs:150` (`_scattering[25]`) → `Terrain.hlsl:245-255`; shipped: `ShippedPlants.cs:526` | `functions_pbr_lighting.fxh:48-54` (`MUL(N, envRotation)`), `:186` | ✓ terrain + shipped path; **C** props (#20) |
| d10 | sky atmosphere | 7 graphs of the global doc × 6 variances | `SkyAtmosphere.Loading.cs:68-139` | `SkyAtmosphere.cs:86-116` → `_scattering[0..23]` → `Terrain.hlsl`/`SkyShader.cs` | `constants_scattering.fxh:18-33`; reader `0x141c6e030` | ✓ |
| d11 | cloud box (sparse/day) | `<SkyBoxPath>` (89/89) | `SkyPass.cs:219-249` | DXT5 cube, 6 faces, mips verbatim → `SkyPass.cs:597` | `fx/sky.fx:230`, `functions_sky.fxh:36-38` | ✓ |
| d12 | night sky box | `<SkyBoxPathNight>` (89/89) | `SkyPass.cs:285-309` | cube → slot 2 | `functions_sky.fxh:57-62` | ✓ bound; inert because `cDayNight.y = 0` (#14) |
| d13 | sky cloud density | `<SkyCloudDensity>` (82 docs, 0.0–1.0) | `SkyPass.cs:202-216` | `SkyFrameConstants.cs:38` → `cSkyCloudDensity` | `functions_sky.fxh:41/55` | ✓ |
| d14 | sun disc / scattering terms | `<SunEnabled>` (1 in 88/89) | `SkyAtmosphere.Loading.cs:100,161` | `_scattering[19]` (SunFactor) | `FUN_141da2ef0` per `SkyAtmosphere.Loading.cs:156-160` | ✓ |

### 2.2 Gaps

`A` = field shipped and never read. Counts are documents out of 89.

| # | item | source | reader | last stage | engine evidence | class | concrete change |
|---|---|---|---|---|---|---|---|
| 14 | **day/night decomposition** (`cDayNight`) | none — derived | `SkyAtmosphere.Loading.cs:173-174` uploads the **neutral identity** `(0,0,1,0)` | `Frame.cs:236-239`, `SkyPass.Draw` `:578`, `ShippedPlants.cs:498` | `14xx`: `cbPerFrame+0x30` = `[base+0x4d78]`, `0x141e67b25`; consumer `functions_pbr_lighting.fxh:21-36`, `functions_sky.fxh:60-62`, `functions_shadow.fxh:205` | **B** | recover the writer of `[base+0x4d78]`; until then `cDayNight.y = 0` kills the night sky box, night glow and the engine's cube-selection factor, and `cDayNight.z=1` is a guessed identity |
| 15 | **prefiltered-cube selector** | `functions_pbr_lighting.fxh:21-36` formula | `AmbientSettings.cs:381-417` `PrefilteredCubeSelection` (1/13 half-width, from `<Time>`) | `TerrainBuilder.Ambient.cs:93-102` → `_irradianceLerp` → `Frame.cs:243` | **proven** producer `0x141e67d70..0x141e67db3` (`ANNO1800-CBPERFRAME-FILL.md` §2) | **B** | replace the `<Time>`/1-13 rule with the proven `1 - (saturate((cDayNight.y-0.25)*4) + saturate((cDayNight.z-0.5)*2))`; the constants `0.25/0.5/4/2` are in the code, `1/13` is not in any cited shader line |
| 16 | **binormal/clamped light direction** | `<LightDirection>` | `AmbientSettings.cs:104` negation; `Frame.cs:171` | `Terrain.hlsl:1076`, `Prop.hlsl:471` | `constants.fxh:128` `cLgtDirection` (what the lighting reads) vs `:134` `cLgtDirectionUncapped`; producer `141e68220…141e6829c` | **B** | the viewer uploads the **uncapped** vector into `cLgtDirection` (`ShippedPlants.cs:499-500` writes the same value into both) — recover the clamp at `141e68262..141e6829c`; until then two distinct registers are one value |
| 17 | **`GetSunCamAmbientFactor`** | `cbPerFrame` `cSunCamAmbientFactor`, `cSunCamAngleSharpness` (`constants.fxh:183-184`) | not written by any fill | absent from `Terrain.hlsl`/`Prop.hlsl` | `functions_pbr_lighting.fxh:58`, `:96`, `:465-474` — ambient diffuse is multiplied by `lerp(1, factor, pow(saturate(-V·L), 2^sharpness))` | **B** | producer not recovered (`ANNO1800-CBPERFRAME-FILL.md` §1 has no row for it) → UNKNOWN; implement the term once the two values are read, and report it until then |
| 18 | **scattering `RelativeCameraHeight` / `CameraHeightFactor`** | `cbScattering+0x0c/+0x1c` | `SkyAtmosphere.Loading.cs:150-152` sets 0 / 1, then `PostEffects.cs:145-147` recomputes `camY/far` and `1/(x+1)` every frame | `_scattering[3]`, `_scattering[7]` | `FUN_141da2ef0 +0xdc/+0xec` (`PostEffects.cs:142-147`) | **B** | `camera[+0x14]` read as "eye height" is INFERRED from a live 0.1 reading; confirm the field, or the horizon line is right only at one camera height |
| 19 | **`cScatteringFactor`** | `cbScattering+0x60` | `PostEffects.cs:138-141` writes `1/farPlane` from the **viewer's** projection | `_scattering[24]` | `functions_scattering.fxh:91-92` divides by `cProjDesc.y`; the engine's per-frame producer was **not** recovered | **B** | the shader-implied factor is defensible, but it is not a game value; it is reported as a `RenderOmission` per run and must stay so |
| 20 | **prop IBL rotation** | `<EnvironmentRotation>` | read and applied in `Terrain.hlsl:245-255` | **not** in `Prop.hlsl` (no `cEnvironmentRotation`, no free dword in `PropConstantLayout.cs:10-28`, 56/56 used) | `functions_pbr_lighting.fxh:48-54`, `:66`, `:186` — the engine rotates N and L for **every** PBR family | **C** | the `Prop.hlsl` path — every non-`Plant` prop — samples the irradiance/specular cubes unrotated while terrain rotates them (`Plant` models use the shipped `prop_plant` effect, which does get `cMtxEnvironmentRotation` from `ShippedPlants.cs:526`); the prop root block has no free dword (root signature at 64/64) — free one (the height table is `ShaderVisibility.All` and can move) or carry the angle in `propCamPosition.w`, which today holds a `GlowBrightness` copy |
| 21 | **night glow (`cNightGlowMap`)** | per-material night-glow texture + mesh `input.NightGlow` channel + `<NightGlowBrightness>` (38 docs) | nothing: the RDM reader exposes no night-glow attribute (`grep NightGlow src\IslandEditor.Viewer\Assets\*.cs` = 0) and `Prop.hlsl` has only the scattering use of `propDayNight` (`:77-80`) | `PropModels.cs:819` prints `RO-PLACEMENT` and stops | `model_common.fxh:470-512` (`NIGHT_GLOW_ENABLED`, `nightGlow = saturate((sample - pow(cDayNight.x,2))*4)`, `glowFactor += nightGlow * cNightGlowBrightness`) | **A** (attribute + texture) / **C** (shader path) | a whole material feature (`NIGHT_GLOW_ENABLED`, 2 hard-coded glow colours electrified/non-electrified) is absent; blocked on `cDayNight` (#14) as well as the attribute |
| 22 | **fog colour / density** | `<WeatherFogColor>` (36 docs), `<WeatherFogDensity>` (36 docs, 0–1) | `AmbientSettings.cs:172-173` → `TerrainBuilder.Ambient.cs:77-78`, declared to `RenderProvenance` at `:139-156` | **nothing uploads it** — no shader declares a fog constant | `environment.fx:55` `cFogColor`, `:1008` `output.Color = float4(cFogColor,1)` (fog-bank pass); weather cells `cWeatherVisibilities`, `cCloudParameters` | **C** | a value is decoded and then dropped: either run the fog-bank / scattering-volume passes of `environment.fx` or delete the field from the record. Silent storage is the defect |
| 23 | **weather state** | `<Rain>` 88, `<RainGust>` 88, `<Snow>` 38, `<Debris>` 88, `<Wetness>` 88, `<InvertCloudShadows>` 88 | none | — | `environment.fx:20-49` (`cWeatherVisibilities`, `cSnowTimer`, `cRainGustIntensity`, `cSplashTex`, `cDebrisTex`); `cbPerFrame+0x110/+0x114` `cWetness`/`cRainDensity` (`0x141e68045/91`) | **A** | 6 fields, 88/89 documents; read them, then the wetness/rain/cloud layers of `environment.fx` (`functions_wetness.fxh`, `prop_terrain.fx` wetness) have their inputs |
| 24 | **cloud banks** | `<CloudParams>` 89 (x 3.2, y 8, z 48, w 0.7), `<CloudShadowParams>` 89 (x 2, y 1, z 1.025, w 0.2), `<SkyCloudDensity>` ✓ | none | — | `environment.fx:24-27` `cCloudTexCoord0..2`, `cCloudParameters`; `cCloudShadows` = `cbShadow+0x170` (`constants_shadow.fxh`), filled by `141e9e3a0` from `dbg+0x878..0x884` | **A** | 2 blocks × 4 floats in **all 89** docs, 0 read. **CORRECTED 2026-11-12**: those three fields were never written by `ShippedPlants.cs`, which is not "off by construction": `CalculateCloudShadow` returns 1 and `CalculateInverseCloudShadowFac` then returns `1 + 1·(1−0)·(2+0) = 3` (`functions_shadow.fxh:184`), so the sun on every shipped-effect prop was **tripled**. Fixed in `Dx12Viewer.ShippedPlants.cs` (both values are read from the ambient document) — `DELIVERY-VEGETATION-2026-11-12.md` §2 |
| 25 | **cloud texture `cCloudTex`** | shipped: `effects/clouds/weather_0.dds` + `weather1..4_0.dds` (4,194,452 B each), `effects/environment/cloud_layer_0..4.dds` (5 mips, 87,556→516 B) | none | — | `constants.fxh:314` `Texture2D cCloudTex : register(t9)`; `functions_shadow.fxh:164-165` | **A** | 10 shipped cloud textures, 0 opened; the bind site for t9 is not documented → **producer UNKNOWN**, do not guess which file |
| 26 | **the night-glow brightness constant** | `<NightGlowBrightness>` 38 docs | none | — | `cbPerFrame+0x13c` ← `0x1462bc798+0x154` (`0x141e68212`); shader `cNightGlowBrightness` | **A** | needs `cDayNight` (#14) first; without it a night island has no lit windows |
| 27 | **glow brightness** | `<GlowBrightness>` **89/89**, 0.0–3.5 | read from the engine *profile* instead: `TerrainBuilder.HeightSources.cs:123` (`profile.Engine.GlowBrightness ?? 0f`) | `Dx12Viewer.Props.cs:899` → `data[79]` → `Prop.hlsl:48` (`propCamPosition.w`), applied at `Prop.hlsl:539-540` | `cbPerFrame+0x12c` ← `0x1462bc798+0x150` (`0x141e68206`) | **A** | the prop path *does* apply a glow value, but from a different producer than the document; `0x1462bc798+0x150` is not identified, so which of the two the engine uses is **UNKNOWN** — and the document field is shipped in every ambient file |
| 28 | **water optical extras** | `<CausticsIntensity>` 73, `<CausticColor>` 1, `<ViewDepthExponent>` 1, `<WaterColor>` 1, `<WaveFrequencies/Amplitudes/Velocities/Choppiness0..2>` (1 doc), `<FoamCreationThreshold/Strength>`, `<FoamStreaking>`, `<RainTintEnabled>` | `AmbientWater.cs:63-77` reads only 9 of them | `WaterPass.cs:101-105` | `cbPerFrame+0x24..0x30` = `cAbsorption`/`cCausticsIntensity`/`cWaterLightDepth`/`cWaterViewDepth` (`0x141e684d1…`); `water_ocean.fx:513` caustics; `constants_water.fxh:37,40` wave terms | **A** | caustics is the one that shows: 73/89 documents carry an intensity; the FFT wave blocks (`<WaveFrequencies0..2>`, `<WaveAmplitudes0..2>`, `<WaveVelocities0..2>`, `<WaveChoppiness0..2>`) exist in exactly **1** document, so 88 of 89 islands have no wave spectrum to read |
| 29 | **SSAO parameters** | `<SSAOStrength>` 7, `<SSAORadius>` 7, `<SSAOFadeout>` 7, `<SSAOBlurRadius>` 7, `<SCAOMinAmbient>`/`<SCAOFadeStart>`/`<SCAOFadeEnd>` 24 | none | — | `ambient_ssao.fx`, `constants_ssao.fxh`; SSAO is compute-pass record 3 of pass `0x12` (`0x141dc28d0`, renderer 7, `ENGINE-PASS-INVENTORY.md` §2.6) | **A** | 5 fields in 7 docs + 3 in 24 docs; read them when the AO pass exists (its off switch `cSSAOOffset = 1` is already written, `ShippedPlants.cs:511`) |
| 30 | **second/third LUT** | `<LUTTexturePath1>` **2 docs**, `LUTTexturePath2` 0 | `ColorGradingLut` loads exactly one | `PostChain.cs:325-332` | `posteffect_colorgrade.fx:41-49` (`cUsedLUTTextures` 1..3, `cLUTWeights`); writer `0x141ee7980` | **A** | the engine blends up to three LUTs by ambient-area weight; 2 of 89 documents name a second. Correct today for a single-area camera (`w=(1,0,0)` proven) — record it, do not implement blind |
| 31 | **ambient-area blend radii** | `<RadiusInner>` 82, `<RadiusOuter>` 82, `<Position>` 89 | none | `ColorGradingLut`+`LUTTexturePath` assumed single-area | `0x141e43a90` `renderer.c:378139-378153` (`w = 1 - saturate((d-rIn)/(rOut-rIn))`) | **A** | benign for one island on screen; required for a multi-area/multi-LUT composite |
| 32 | **camera yaw offsets** | `<CamYRotOffset>` 89, `<CamYRotOffset2>` 77 | none | — | no consumer found in `docs/anno1800/engine/ENGINE-CAMERA.md` (which states there is **no** azimuth in `camera.xml`) | **A** | 2 shipped fields per document, consumer **NOT FOUND**; the island's default view is a shipped intent the viewer ignores. Do not plug it into yaw without the consumer |
| 33 | **image grade terms** | `<ImageBrightnessVariance>`, `<ImageContrastVariance>`, `<ColorBalanceShadowsVariance>`, `<…Midtones…>`, `<…Highlights…>` (7 docs each) | none | — | no shader line recovered (`posteffect_colorize.fx`/`colorgrade` guesses only) | **A** | 5 fields × 7 docs, consumer **NOT FOUND**; report, do not apply |
| 34 | **second/third sun support lights** | `<SecondLightColorVariance>`, `<SecondLightOffset>`, `<ThirdLightColorVariance>`, `<ThirdLightOffset>`, `<SunSupportLightColor>`, `<SunSupportLightDirection>` (7 docs each) | none | — | no consumer recovered | **A** | 6 fields × 7 docs; the engine has multi-sun support lights, the viewer one sun. Producer UNKNOWN |
| 35 | **vegetation tints** | `<LeafTint>`, `<TrunkTint>`, `<GrassTint>` (3 docs) | none | — | `cbPerFrame` `cLeafTint`/`cTrunkTint`/`cGrassTint` (`ENGINE-SHADER-FAMILIES.md:216`) | **A** | 3 fields, 3 documents; needed for `cLeafTint` in the plant effect |
| 36 | **vignette override** | `<TempVignetteMode>` 88, `<TempVignettePath>` 88 | none | — | `posteffect_vignette.fx` (`default.pfx:153`, gated on `cVignette`) | **A** | 2 fields in 88/89 documents and the vignette pass is unimplemented; the gate value is user state → D for the pass |
| 37 | **other unread ambient scalars** | `<TimeEnabled>` 89 (=0 in all), `<SkyBoxMode>` 7, `<SkyBoxVisibility>` 6, `<WindDirection>` 7, `<Version>` 1 | none | — | — | **A** | `TimeEnabled = 0` in **all 89** documents is the one that matters: it says the document's `<Time>` is not the driver — consistent with the session clock (`AmbientSettings.cs:230-244`) |

---

## 3. Image-based lighting: irradiance, specular, BRDF

| # | item | source | reader | last stage | engine evidence | class | change |
|---|---|---|---|---|---|---|---|
| 38 | irradiance cubes | `<DiffuseCubePath0/1>` (82 docs) | `AmbientSettings.cs:184-185` → `TerrainBuilder.Ambient.cs:93-99` | `Dx12Viewer.Textures.cs:28-55`, `:85-117` → SRV 9/10 | `functions_pbr_lighting.fxh:356-371` (mip 100) | **B** | only 2 of the 3 shipped cubes are ever bound, selected by #15's unproven rule; a missing cube is a 1×1 zero face (reported) |
| 39 | specular cubes | `<SpecularCubePath0/1>` (82 docs) | `Textures.cs:62-83` → SRV 11/12 | prop `t13/t14` (`Dx12Viewer.Props.cs:1038`), terrain `t11/t12` | `functions_pbr_lighting.fxh:180-193` | ✓ | — |
| 40 | BRDF LUT | `data/graphics/effects/brdf/prefiltered_environment_brdf.dds` | `Textures.cs:123-144` | SRV 13 / prop `t15` | `functions_pbr_lighting.fxh:204`; loader `0x141e78050` | ✓ | — |
| 41 | `cPrefilteredSpecCubeSizeLog2` | log2 of the loaded edge | `Textures.cs:66-75` | `Frame.cs:200` `constants[35]` | `constants.fxh:135`; `cbPerFrame+0x16c` ← `+0x13c` | ✓ | value derived from the file, which is the honest source |

---

## 4. Shadows

Engine: `CShadowManager` ctor `0x141e9da70` (size 0x800² at `141e9dbc6`, count 4 at `0x141e9dbd8`),
active 1–4, one 2048² map as a 2×2 atlas, five compute passes per frame, up to 16 Poisson taps.

| # | item | source | reader | last stage | engine evidence | class | change |
|---|---|---|---|---|---|---|---|
| 42 | **cascade partitions** | `CShadowManager+0x1ec`/`+0x204` | `ShadowPass.cs:45` `MapSize = 2048`; the class doc `ShadowPass.cs:22-24` fixes the division to `{0, 1, 0, 1}` and `ShippedPlants.cs:559` uploads it | one full-map viewport, `ShadowPass.cs:233-234` | ctor writes 4; `0x141e9e3a0` → 3 or 3/2 by sun angle (`0x141eaccd0`); per-partition viewport `0x141dad640` | **B** | 1 of 1–4 partitions; split rule fully recovered (`shadow.fx:219-231`, geometric over the **visible** z range 5 m→500 m) and unused; no 2×2 atlas, no dithered overlap (`SHADOW_CASCADE_OVERLAP_FACTOR 1.1`) |
| 43 | **shadow map format** | `RT_SHADOW_DEPTH` descriptor at `0x141ea05d0` | `ShadowPass.cs:55` `D32_Float` over an `R32_Typeless` resource | `ShadowPass.Gpu.cs:68-78` | both `RF_D24S8` and `RF_D32FS8` remain self-consistent (`ENGINE-SHADOW-PASS.md` §2.3) | **B** | unproven by construction (indirect virtual create); reported. Not a data gap |
| 44 | **`csReduceLightBounds` / the 5 compute passes** | `shadow.fx` technique `CalculateShadowMatrices` | **not run** — the projection is fitted to the drawn geometry AABB (`Dx12Viewer.Frame.cs:307-348`) | `ShadowProjection.cs:150-162` | `shadow.fx:488-516` (p0..p4), dispatches from `0x141dc1350`; `csReduceZ` [16,16,1], `csReduceLightBounds` [16,16,1], `csCalculateSplits`/`csCalculateShadowMatrices` [SHADOW_MAP_CASCADE_COUNT,1,1] | **D** (targets generated each frame) | 0 of 5 dispatches. Consequence: the map covers what is drawn, not what is **visible**, so texel density is spent on off-screen geometry; `RenderOmission` already says so |
| 45 | **SDSM screen-space analysis** | pass `0xd` record 8 | not run | — | `0x141dc1350`, `shadow.fx:117-208`; `cLastFrameBlend` = `a*b*0.9` at `141dc1350` | **D** | 0 of 1; temporal stabilisation of the splits |
| 46 | **PCF / Poisson taps** | `cShadowSampleOffsets[16]` `cbShadow+0x030` | `Terrain.hlsl:217-226`, `Prop.hlsl:299-307`: **one** `SampleCmpLevelZero` | — | `functions_shadow.fxh:36-123` (1 + up to 15 taps), offsets filled at `141ea0830`; `ShippedPlants.cs:552-558` writes them but the shipped plant effect's `psShadow2Obj` call site decides the count | **C** | 1 tap of 1+15; the 16 offsets **are** already uploaded for the shipped path — the terrain/prop shaders just do not loop over them |
| 47 | **normal-offset bias** | `vsObj2ShadowNormalOffsetBias*` | not implemented | `ShadowProjection.cs:135-141` (depth bias only) | `functions_shadow.fxh:450-462` (`slopeScale = pow(saturate(1 - dot(N,-L)),3)*7.5`) | **C** | the 7.5 literal and the formula are shipped; needs the vertex normal in the shadow VS (present) |
| 48 | **cloud shadows** | `<CloudShadowParams>` 89, `<InvertCloudShadows>` 88 | none | `ShippedPlants.cs:551-560` leaves `cCloudShadows`/`cCloudShadowsDeltas`/`cInvertCloudShadows` zero | `functions_shadow.fxh:157-176`, `:196-220` (`min(shadow, cloudShadow)`); filler `141e9e3a0` from `dbg+0x874..0x884` | **A** + **C** | data + constant block both missing (**FIXED 2026-11-12**: both are read from the ambient document now). With density 0 the *inverse* factor is `1 + 1·(1−0)·(2+0) = 3`, i.e. the sun was **tripled**, not neutral — `DELIVERY-VEGETATION-2026-11-12.md` §2 |
| 49 | **cascade casters** | — | terrain + props (`Dx12Viewer.Frame.cs:350-410`) | — | pass 4–7 records: Terrain, CutOut, Cloth, Physics, Ghost, Model, Props = 7 per cascade, 28 runtime | **D** (missing renderers) | 2 of 7 caster records (terrain, props); the missing ones are model/cloth/physics/ghost — all `D` (their renderers are not implemented) |
| 50 | **reflection of the shadow into water** | — | `Terrain.hlsl:1305-1306` hard-codes water shadow = 1 | — | `water_ocean.fx` `psShadow2Obj` on the water surface | **C** | reported as `RenderOmission`; requires the water patch normals (also missing) |

---

## 5. Reflections

| # | item | source | reader | last stage | engine evidence | class | change |
|---|---|---|---|---|---|---|---|
| 51 | **planar reflection colour** | runtime target | `ReflectionPass.cs:91-105` — R16G16B16A16F, `settings+0xf0` scale measured 1.0 | `ReflectionPass.cs:107-118` SRV 30 → `WaterPass.cs:145` (t8) → `Terrain.hlsl:1327` | `RT_REFLECTION_MAP_COLOR` created by `FUN_141ec3b70` (`0x141ec3d33`), **3 mips**, `0x1b` = RGBA16F | **B** | 1 mip of 3 — the water's `roughness` LOD sample is clamped to mip 0; `MeasuredScale` is one live reading, other tiers NOT established |
| 52 | **reflection contents** | — | `Dx12Viewer.Frame.cs:29-38` draws **terrain only** | — | pass 8 has 5 records: Model `0x141ed5910`, Prop `0x141f07c40`, Terrain, Cloth `0x141c82610`, Particle `0x141edfa10` | **D** (per-pass) / **C** | 1 of 5 passes; buildings and ships never appear in the water |
| 53 | **reflection depth map** | runtime | `ReflectionPass.cs:100-102` creates `_depth` (D32_Float) | **no SRV is ever created for it** (`WriteSrv` `:107-118` writes the colour only) | `constants_water.fxh:77` `cReflectionDepthMap`; `water_ocean.fx:407-408` offsets the reflection UV by `saturate(dot(camDir.xz, normal.xz))*0.5*depth` | **C** | a depth target is written and thrown away; binding it would let the reflection parallax-shift. Cheapest real win in this section |
| 54 | **sky render target (cube)** | runtime | not produced | `Terrain.hlsl:1321-1323` substitutes the water colour | `RTT_SKY_CUBEMAP` **64²×6×3**, `R16G16B16A16F`, from `sky.fx` tech 0 (`ENGINE-WATER.md` §2.4); sampled at `water_ocean.fx:366` with LOD `roughness*4` | **D** | open ocean is most of a coastal frame and today it has no sky in it. One 64² cube pass + one `SAMPLETEXTURECUBE_LOD` |
| 55 | **SSR** | `posteffect_ssr.fx`, `functions_ssr.fxh`, `amd_ffx_*` includes | not run | — | pass `0xa` records 10–12 (`Model SSR`, `Model SSR Z-Pre`, `Inland Water SSR` `0x141e42360`); `ENABLE_SCREEN_SPACE_REFLECTIONS` is defined only in `model_water.fx:16` and `water_inland_water.fx:21` | **D** | only inland/river water and model-water use it; for an island view this is far below #54 |
| 56 | **specular env on props** | `<SpecularCubePath0/1>` | bound (`Props.cs:1038`) | `Prop.hlsl` — non-`Plant` props only; see #20 | `functions_pbr_lighting.fxh:180-210` | **C** | see #20 |

---

## 6. Post-processing

| # | item | source | reader | last stage | engine evidence | class | change |
|---|---|---|---|---|---|---|---|
| 57 | **bloom bias / brightness / post-blur** | `<BloomBias>` 89, `<BloomBrightness>` 89, `<PostBlur>` 89 | `BloomSettings.cs` → `PostChain.cs:176-221` | `post0.x/.y/.z` → `Post.hlsl:123-124`, `:197-199` | `cbPostEffect+0x00/0x04/0x08` ← `CAmbientSettings+0xc0c/0xc20/0xc24`, writer `0x141ee6030` | ✓ | Moderate_01 ships bias 1.8 / brightness 0.65 / blur 0.0 |
| 58 | **bloom chain shape** | `default.pfx:1-41` | `PostChain.cs:244-253` (3 × half-res R11G11B10F) | `PostChain.cs:446-455` (bright + 4 blurs) | `posteffect_aa_bloom.fx:137-278` | ✓ | — |
| 59 | **eye adaptation buffers** | ctor immediates `0x141e8417f..0x141e841cc` | `EyeAdaptationPass.cs:20` (0x140 B), `:284-315`, `EyeAdaptationSettings.cs:34-68` | `PostEffects.cs:493-537`; exposure SRV `t5` of every window (`PostChain.cs:337-346`) | `eye_adaptation.fx:127-149`, `:153-250`, `:237`; dispatcher `0x141ee8780` | ✓ | 9 shipped constants, histogram chain, temporal blend all ported (`EyeAdaptationPass.cs:242-248`) |
| 60 | **the eye-adaptation gate** | byte `[CPostEffectManager+0x330]` → `cUseEyeAdaptation` | `PostChain.cs:410` | `Post.hlsl:117-120`, `:183-186` | one byte-wide store in 403,488,768 B: the ctor's `MOV byte [RDI+0x330],0` at `0x141e8416e` | **B** | the chain runs but its result is multiplied by 0 unless `--eye-adaptation`; the single store is strong evidence the gate ships **off**, but a dword writer could still set the low byte. Re-verify with a live read before flipping the default |
| 61 | **filmic tone map gate** | byte `[0x1462bc6e8+0x141]` → `cFilmicToneMapEnabled` | not read; `Post.hlsl:207-215` instead applies the **`== 0` branch unconditionally** | `Post.hlsl:211-215` | `0x141e685a7..0x141e685b4` (`cmp byte [rcx+0x141],0`); shader `posteffect_aa_bloom.fx:452-455` **and** `:470-479` | **B** | the viewer's tail is only correct if that byte is 0 — which is what the docs assert, without a value. Implement both arms and read the byte; until then the omission line overstates (it says "not applied" while the code applies the other arm) |
| 62 | **surface format feeding the post chain** | `g_ColorInput` | `PostEffects.cs:442` `R16G16B16A16_FLOAT` | `PostChain.cs:300` | `default.pfx:7` binds it **by name**; the DXGI format is UNKNOWN (`ENGINE-AA-SSAO-BLOOM.md` §1.5) | **B** | neutral HDR container; the alpha channel is load-bearing (`posteffect_aa_bloom.fx:438-440`) and R11G11B10F could not carry it |
| 63 | **SSAO** | 8 ambient fields (§2 #29) | not run | `ShippedPlants.cs:511` sets `cSSAOOffset = 1` (the engine's own off switch) | compute pass `0x12` record 3, `0x141dc28d0`, renderer 7; `ambient_ssao.fx`, `constants_ssao.fxh` | **D** | the largest missing AO term; input is the depth buffer the viewer already has |
| 64 | **SMAA** | `data/graphics/effects/smaa/areas.dds` 8,340 B, `areas2x.dds` 16,532 B | none | — | no SMAA shader in the shipped source corpus (0 hits for `smaa`/`areas2x` across all 226 `.fx`/`.fxh`); gate `settings+0x64` has **no reader** (`Win32Window.Menus.cs:54`) | **A** (textures) / **D** (pass) | two area LUTs ship and nothing reads them; the shader source is not in the archive, so the pass is `D` until a `.fxb` or an engine module is found |
| 65 | **CAS / FSR upscale** | `data/shaders/binaries/{fsr,rcas}_dx12_{fp16,fp32}.fxb` (12 files, 2,628–10,748 B) + `amd_ffx_cas.fxh`/`amd_ffx_fsr1.fxh` | none | `Win32Window.Menus.cs:60` reports it unimplemented | enum `0..5` at `0x141ee3207`, factors `0x141ee3222..46`, CAS gate `0x141e84a13` (`CPostCAS_ResultTex`), `cUpscaleFactor` at `cbPerFrame+0x1a4` | **A** + **D** | 12 precompiled DX12 binaries and two headers ship; the pass does not exist. Gate is user state, so this is an option, not a fidelity bug |
| 66 | **the other 15 `default.pfx` records** | `default.pfx:76-193` | none | — | `ENGINE-POST-CONSTANTS.md` §5 lists them: snowdrift, world_end, mirage, fisheye, blur, radialblur, dof, godrays, motionblur, lensflare, vignette, colorize, ColorGrade, debugview, overdraw | **D** | 6 core records implemented (Bright, 4 blurs, BloomCombineAA — ColorGrade folded into the combine), **15 of 21 not**; 13 of those 15 are `if`-gated on a user/runtime flag whose value is not in shipped data, so the honest statement is "not implemented, gate unknown", not "missing content" |
| 67 | **post-GUI chain** | pass 1 record 5 | not run | — | `0x141ee66a0` "Post-GUI Post Effects" | **D** | 2 of 2 post chains, 1 implemented |
| 68 | **`cbPerFrame` coverage** | 91 declared fields (`constants.fxh:78-207`) | `ShippedPlants.cs:480-561` writes **30** | shipped effects read 0 for the other 61 | fill `0x141e678a0` (0x2ec B) | **C/B** | the load-bearing omissions: `cWetness`, `cRainDensity`, `cWindDirection`, `cWindStrength`, `cAccumulatedWind` (0 → no sway/wet), `cGlowBrightness`/`cNightGlowBrightness` (0 → no emissive), `cCausticsIntensity`, `cWaterQuality`, `cFilmicToneMapEnabled` |
| 69 | **`cViewportCropFactor` / `cBackBufferSize` / `cBackBufferSizeRec`** | `cbPerFrame+0xc8/+0xd0/+0xd8` | never written (`0` in the block) | — | `defines.fxh:193` `RENDERTARGETCOORDS2D = texCoords * cViewportCropFactor`; `constants.fxh:93-97` | **C** | 0 means a pass using `RENDERTARGETCOORDS2D` samples one texel. No effect the viewer currently draws uses it (only `environment.fx:1558`, `light.fx:94/218`) — so this is a **latent** break that must be fixed before the fog/light passes run. The crop factor is 1 without portrait cropping (`Post.hlsl:85`) |
| 70 | **`cInvGammaAdjusted`** | `cbPerFrame+0x19c` | `ShippedPlants.cs:525` sets `GammaAdjust/2.2` | — | `0x141e678a0` `renderer.c:402081`: `cInvGammaAdjusted = cGammaAdjust = 1` in the render-target branch | **B** | the viewer divides by 2.2 where the engine's two values are equal (both 1.0); `functions.fxh:119-121` would apply `pow(x, 1/2.2)` twice |

### 6.1 Clustered / point / spot lights

| # | item | source | reader | last stage | engine evidence | class | change |
|---|---|---|---|---|---|---|---|
| 71 | **point/spot light data** | `.cfg` `LIGHT` blocks: `<Diffuse.r/g/b/a>`, `<Range>`, `<Falloff>`, `<Theta>`, `<Phi>`, `<CastShadows>`, `<ClusteredShading>`, `<LightTexture>`, `<LensFlare>`, `<Volume>`, `<TextureVolume>`, `<ColorGraph>`, `<DAYNIGHT_TRANSFORM><FadeTime/TimeSlice/ApplyRandomOffset>` | **none** — `ObjectConfig.cs:71` and `PlacementGraphic.cs:171` only classify the config as "not drawable" | `PropModels.cs:825` reports them as `RO-NONDRAWABLE` | `functions_light.fxh:39-73` (`PointLight` = position/range/color/falloff; `SpotLight` = + phi/delta/direction), `constants_light.fxh:24-45` | **A** | **1,917 blocks in 726 `.cfg` files, 11 fields each, `ClusteredShading = 1` in every one, 0 read.** This is the single largest complete dataset the viewer ignores |
| 72 | **the cluster volume** | runtime | *empty buffer*: `Dx12Viewer.ShippedPlants.cs:456-461`, 32×16×16 cells × 8 B = **65,536 B of zeros**, bound at `ShippedTerrainDraw.cs:434-436` and `ShippedPlants.cs:691` | — | `functions_light.fxh:13-24` (32/16/16, 512×128 index texture, near slice 20 m), `:78-95` (cell = indexStart plus three packed counts), clamp `0x141c53648`-family and the compute builder | **D** | the buffer is a runtime product; the bind site, the cell decode and the SRV root parameter **already exist**. Building it is a compute pass over #71, not a signature change |
| 73 | **light index texture** | runtime | none | — | `LIGHT_INDEX_TEX_SIZE` 512×128, `cLightIndexTex` `t2` | **D** | part of #72 |
| 74 | **clustered decals** | `.cfg` `DECAL` | not read | — | `functions_light.fxh:64-73`, `cDecals` b6, `ENABLE_CLUSTERED_DECALS` | **A**/D | secondary to #71 |

---

## 7. Counts (the quantified summary)

| measure | value |
|---|---|
| ambient documents shipped | **89** (`data/config/engine/ambientsettings/local/`) |
| distinct tags in those documents | **125**; **51** read by the viewer, **62** unread |
| ambient fields present in *all* 89 that are unread | `TimeEnabled`, `GlowBrightness`, `CloudShadowParams`, `CloudParams`, `CamYRotOffset` |
| documents without a usable LUT (empty/absent path) | **41/89** |
| LUT paths naming an unshipped `.psd` | **20** documents (0 `.psd` entries exist in `color_grading/`) |
| shipped cloud textures never opened | **10** files (5 × 4.19 MB `weather*`, 5 mips `cloud_layer*`) |
| `LIGHT` blocks / `.cfg` files, none read | **1,917 / 726**, all `ClusteredShading = 1` |
| cluster volume bound | 65,536 B, all zero |
| shadow partitions | **1** (engine 1–4; ctor configures 4) |
| shadow compute dispatches run | **0 of 5** (+0 of 1 SDSM) |
| shadow PCF taps | **1** (engine 1 + up to 15) |
| shadow caster records | **2 of 7** per cascade |
| planar reflection passes | **1 of 5**; mips **1 of 3**; reflection depth SRV **0 of 1** |
| sky cube for reflections | **0 of 1** (64²×6×3) |
| `cbPerFrame` fields written | **30 of 91** |
| post records implemented | **6 core draws** (Bright + 4 blurs + BloomCombineAA, which also carries the tone map, dither, gamma and the LUT) of the **21** `default.pfx` records; SSAO 0/1, SMAA 0/1, FSR/CAS 0/1 |
| eye-adaptation | chain **4/4 dispatches**, applied **0** unless `--eye-adaptation` |

---

## 8. Ranked fix list

Ordered by visible change per unit of work. Each item states its blocker so a later reader does not
re-derive it.

1. **Clustered point/spot lights** (§6.1 #71–#73). Complete data (1,917 blocks, 11 fields, all
   clustered), complete shader support (`functions_light.fxh`), the buffer and its root parameter
   already bound. Work: parse `LIGHT`, build the 32×16×16 cells + index list, upload
   `cLightClusterBuffer`/`cPointLights`/`cSpotLights`. Effect: night and harbour scenes are lit for
   the first time; nothing today emits a single photon from a lamp.
2. **Cascaded shadows with the engine's own split and filtering** (#42, #44, #46). The split rule,
   the AABB reduction, the 16 Poisson offsets (already uploaded), the normal-offset bias and the
   overlap constant are all recovered; only one partition and one tap are used. Effect: contact
   shadows at every distance and stable edges instead of one 2048² box fitted to drawn geometry.
3. **Sky cube for water reflection** (#54). 64²×6×3 pass + one `SAMPLETEXTURECUBE_LOD`. Effect:
   the ocean reflects the sky instead of standing in its own deep colour — most of a coastal frame.
4. **Bind the reflection depth map** (#53). One SRV, one sample, `water_ocean.fx:407-408` already
   written out. Cheapest item in this document.
5. **The two gate bytes** (#60, #61). One `ReadProcessMemory` session answers both: `+0x330`
   (eye adaptation) and `0x1462bc6e8+0x141` (filmic). Until then the whole contrast tail of every
   frame runs in a branch that is only *assumed* correct.
6. **Prefiltered-cube selector** (#15) and **capped light direction** (#16). Both are single
   formulas with a proven address, both are currently INFERRED approximations, both change shading
   on every lit pixel.
7. **Prop IBL rotation + `GetSunCamAmbientFactor`** (#20, #17). Two shipped terms missing from the
   prop/terrain shaders; one needs a free dword (root signature at 64/64), the other needs a
   producer.
8. **Fog and weather** (#22, #23, #24, #48, #25). 8 unread blocks with 88–89/89 coverage, and the
   fog value is decoded then discarded. Needs `environment.fx` (fog banks, rain/snow, weathered
   cells) plus cloud shadows in `cbShadow`.
9. **SSAO** (#63). 8 ambient fields present in 7 and 24 documents; the depth input exists; the
   engine's off switch is already modelled.
10. **Post-tail breadth** (#64–#67): SMAA (two area LUTs ship and nothing reads them), CAS/FSR
    (12 precompiled DX12 binaries), the 13 gated optional passes, the post-GUI chain. All `D`: they
    need a pass, not data — and their gates are user settings, so they change no fidelity of the
    default frame.
11. **`cbPerFrame` hygiene** (#68–#70): write `cViewportCropFactor = 1`, `cBackBufferSize`, and stop
    deriving `cInvGammaAdjusted = GammaAdjust/2.2`. Zero visual change today; it is the precondition
    for items 8 and 9.

---

## 9. What is *not* a gap (do not "fix")

| item | why |
|---|---|
| 41 of 89 documents have no LUT | the engine binds `cUsedLUTTextures = 0` and `posteffect_colorgrade.fx:41` passes the colour through; the viewer does the same and prints one omission |
| 20 `.psd` LUT paths | the authoring sources are not in the archives (0 `.psd` entries in `color_grading/`); the viewer reports `NOT FOUND` instead of substituting |
| `<CloudBoxDensePath>` empty | empty in 81 of 89, absent in 7, one value names `test_data/.../burning_sky.psd` which is not in retail; the weight `saturate((cSkyCloudDensity-0.5)*2)` is exactly 0 for every climate at or below 0.5 (Moderate_01 = 0.44) |
| `<SlopeScatteringFactor>` unread | its consumer (`CAmbientSettings+0x750`) is not located; uploading 1.0 into `cbScattering+0x60` would fog every pixel inside one world unit (`SkyAtmosphere.cs:52-59`) |
| shadow map format `D32_Float` | the shipped format is genuinely unprovable from the descriptor (indirect virtual create); the viewer prints it |
| SSAO off in the shipped effects | `cSSAOOffset = 1` is the engine's own disable (`functions_lighting_base.fxh:834`) and the viewer runs no SSAO pass |
| 61 zeroed `cbPerFrame` fields | most are `cDbg*`, `cOverride*`, `cUpscale*`, `cBuffer*` — dead for a viewer with no debug view, no overrides and no FSR |
| no duplicate `ToneMappingLite` | the LUT runs inside the combine instead of a separate `ColorGrade` draw (`default.pfx:171`); with no optional pass in between the two orders are identical |

---

## 10. Reproduce

```
# ambient population (89 documents)
RdaConsole find      "<game>" *ambientsettings/local/*
RdaConsole extract   "<game>" data/config/engine/ambientsettings/local %TEMP%\opencode\amb-census

# tag census: 125 tags, 51 read / 62 unread, against the viewer's string literals
python -I %TEMP%\opencode\amb_fields.py

# per-field values (exposure range, LUT extension split, cloud-box emptiness)
python -I %TEMP%\opencode\amb_stats.py

# cbPerFrame coverage: 30 of 91 written by Dx12Viewer.ShippedPlants.WriteShippedFrame
python -I %TEMP%\opencode\cbperframe_diff.py

# light population
Select-String docs\audit\READER-PRP-2026-11-10-census.tsv -Pattern "^(ClusteredShading|Range|Falloff|Theta)\t"
```

**Files read for this audit (viewer):** `Environment/{AmbientSettings,SkyAtmosphere*,BloomSettings,
ColorGradingLut,EyeAdaptationSettings,ShippedPost}.cs`, `Passes/{ShadowPass,ShadowPass.Gpu,
ShadowProjection,ShadowShader,ReflectionPass,SkyPass,SkyFrameConstants,PostChain,
EyeAdaptationPass,WaterPass,OcclusionProbeVolume,PropConstantLayout}.cs`,
`Rendering/{Dx12Viewer.Frame,Dx12Viewer.PostEffects,Dx12Viewer.Textures,Dx12Viewer.Props,
Dx12Viewer.ShippedPlants,Dx12Viewer.OcclusionVolume,Dx12Viewer}.cs`,
`Terrain/{TerrainBuilder.Ambient,TerrainMesh}.cs`, `Shaders/{Post,Terrain,Prop}.hlsl`,
`IslandEditor.Sequence/AmbientWater.cs`.

**Engine documents relied on (unchanged):** `ENGINE-SHADOWS.md` §2–§6, `ENGINE-SHADOW-PASS.md` §2.3,
`ENGINE-ATMOSPHERE.md` §3.1/§4.4, `ENGINE-POST-CONSTANTS.md` §1–§5, `ENGINE-EYE-ADAPTATION.md`,
`ANNO1800-CBPERFRAME-FILL.md` §0–§4, `ENGINE-PASS-INVENTORY.md` §2.5–§2.12, `ENGINE-WATER.md` §2.4,
`ENGINE-AA-SSAO-BLOOM.md` §1.5, `ENGINE-SETTINGS-RE-RESULTS.md` §2–§4.

**Not established by this audit (stated, not guessed):** which object `0x1462bc798` is (glow /
exposure / tone-map state); the clamp that turns `cLgtDirectionUncapped` into `cLgtDirection`; the
producer of `cSunCamAmbientFactor` / `cSunCamAngleSharpness`; the bind site of `cCloudTex` (t9); the
value of the two gate bytes; the SMAA shader source (absent from the extracted corpus).
