# The 18 bytecode-less `.fxo` families — classified against the shipped shader sources

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **18 of 18 families classified, all `confirmed`; 0 candidate, 0 unknown.** Every one of the
1,728 containers is a constant-layout description whose constant buffers, member names, member order
and resources match **exactly one** shipped constant header under `data/shaders/include/`. The 18
families are precisely the 18 constant headers that declare at least one `cbuffer`.

Nothing in this document is a rendering claim and nothing here changes the viewer. It is a data
reading of `data/shaders/cache/*.fxo` plus a text comparison against the shipped sources.

Companion documents (not modified): `ENGINE-SHADER-CACHE-KEY.md` (the 1,728 containers and why their
`hash2` has no source), `SHADER-SOURCE-MAP.md` (the `.fx` → `.fxh` graph).

## 1. The answer

`docs/anno1800/engine/engine-shader-families.tsv` holds the same rows as this table plus the full
`shared_names` column.

| hash2 | cont. | size (B) | subsystem | layout header | .fx users | top .fx |
|---|---:|---|---|---|---:|---|
| `0149259f6ac9ea4e31a6d42d97e98883` | 96 | 4,416–4,632 | **shadow** — shadow maps: cascades, partition division, cloud shadows | `constants_shadow.fxh` | 1 | `shadow.fx` |
| `0b02804d8ff5a3587223cc8af65a9f98` | 96 | 5,752–6,016 | **particle** — GPU particles: offsets, sorting indices, emitter bounds, wave areas | `constants_particle.fxh` | 1 | `particle.fx` |
| `0c774f30275e9a7df57d46b56d89a156` | 96 | 3,488–3,776 | **model (prop draw)** — model draw path: batch offsets, voxel damage, GPU culling | `constants_model.fxh` | 21 | `model_volume_cutout.fx` +20 |
| `1c9d4ff2d8e2fc92aea26735664b7223` | 96 | 1,976–2,216 | **decal** — decal instance data | `constants_decal.fxh` | 2 | `decal_terrain.fx` +1 |
| `2ab11ba8ef82f74e96763b02301633bc` | 96 | 5,368–5,608 | **post** — post-processing: bloom, LUT colour grade, DoF, vignette, lens flare, radial blur, overdraw | `constants_posteffect.fxh` | 17 | `posteffect_colorgrade.fx` +16 |
| `2bcb25e7cf302d1bc9f82ccd74610aab` | 96 | 2,512–2,752 | **ghost** — building placement ghost parameters | `constants_ghost.fxh` | 1 | `ghost.fx` |
| `2c951660a506c8a65f6d5dc328d3d8a9` | 96 | 2,616–2,864 | **prop** — props: instance data, fade, GPU-culled instance offset | `constants_prop.fxh` | 9 | `prop_generate.fx` +8 |
| `3b7d205ae3c56f94664d6b8da18cfd19` | 96 | 3,720–3,952 | **light** — clustered lighting: point/spot light tables, light index texture, decal light textures | `constants_light.fxh` | 34 | `distance_cluster.fx` +33 |
| `6b6e2ec50d1f57f4b50c09ffd6631cca` | 96 | 30,176–30,408 | **global** — per-frame / per-camera / per-context shared tables (time, weather, lighting globals, camera matrices) | `constants.fxh` | 88 | `misc_cubic2equi.fx` +87 |
| `8515bfe8bc84343657702701cab0814b` | 96 | 3,856–4,096 | **water (inland)** — inland water: cluster flow, colour, turbidity, algae/duckweed maps | `constants_inland_water.fxh` | 1 | `water_inland_water.fx` |
| `9e86a9e7611483cbfc109a8c382418f7` | 96 | 2,312–2,568 | **cloth** — cloth simulation vertices and world matrix | `constants_cloth.fxh` | 1 | `cloth.fx` |
| `b74effe9bddd94e48327bd6a805b14a2` | 96 | 2,496–2,736 | **ui** — GUI sprites: texture, mask, highlight colour, texture size | `constants_gui.fxh` | 2 | `gui_icon.fx` +1 |
| `c2403afd0ebc3aed91bfb5da6906f4e1` | 96 | 5,864–6,112 | **terrain** — terrain: node pages, baked texture arrays, sub-surface (arctic) parameters | `constants_terrain.fxh` | 3 | `terrain.fx` +2 |
| `cb890964bd91c7904da6656fb0836fd3` | 96 | 3,664–3,880 | **sky** — atmosphere scattering baked into cSkyRenderTarget | `constants_scattering.fxh` | 19 | `sky.fx` +18 |
| `d98fbb93a51dad2a0c588027856498f3` | 96 | 7,552–7,792 | **post (SSAO)** — SSAO: quarter-res depth/AO de-interleave, blur sharpness, per-draw jitter/slice | `constants_ssao.fxh` | 1 | `ambient_ssao.fx` |
| `e4031696d6b499716631c5a02d274f38` | 96 | 2,840–3,080 | **debug** — debug draw: lines, instances, depth bias, cap style | `constants_debug.fxh` | 1 | `debug.fx` |
| `e8d0c6899a25bc989228de39bd8037b3` | 96 | 8,184–8,472 | **water (ocean)** — ocean: FFT wave synthesis, height-map init, reflection maps, caustics | `constants_water.fxh` | 14 | `water_ocean.fx` +13 |
| `ece7a6c54f0d57003567bbeb77550950` | 96 | 8,248–8,480 | **ui** — Phoenix GUI: sprites, soft masks, distance fields, drop shadow/glow, colourisation | `constants_phoenix_gui.fxh` | 1 | `phoenix_gui.fx` |

"`+N`" in the last column means N further `.fx` include the same layout header; the named file is
then *a representative user*, not a unique owner (see §5).

Totals over the 18 families, dominant shape per family: **1,728 containers**, 1,976–30,408 B,
**37 constant buffers**, **306 named members**, **94 resource constants**, **4 samplers** (all in the
`global` family), 0 techniques, 0 shaders.

## 2. What one container is

Every one of the 1,728 containers decodes as a FileDB v3 document whose root is `EffectFile` and
whose children are only:

```
EffectFile
├── GlobalDefines/None            { Name, Value }      <- the compile-time define set
├── LocalDefines/None             { Name, Value }      <- per-effect defines, incl. array extents
├── Shaders                                            <- empty in all 1,728
├── RenderStateBlocks                                  <- empty
├── SamplerStateBlocks                                  <- 4 samplers in the `global` family, empty elsewhere
├── LocalResourceConstants                             <- empty
├── GlobalResourceConstants/None/Desc { Name, Type, Count, Dimension, ResourceBindFlag }
├── GlobalConstantBuffers/None { Name, Size, Shared, Qualifier } / Constants/None/Desc { Name, ... }
├── LocalConstantBuffers                              <- empty in all 1,728
├── TemplateConstantBuffers/None { ... }              <- only `cbPerContext`
└── Techniques                                        <- empty
```

No `Techniques`, no `Shaders`, no `DXBC`. The only thing left that can name an effect is the
**constant vocabulary**, which is what engine reflection records and which is exactly what the
shipped sources declare. That is why the classification below rests on names rather than on any
attempt to reconstruct bytecode.

## 3. Method

1. **Container read.** New tool `tools/annore/shipped/FxoDoc` (added for this pass; nothing existing
   was edited). It opens `<game>\maindata` once through `GameFileDatabase` → `RdaFileSystem` →
   `ArchiveGameDataSource`, calls `FileDbDocument.Read`, and writes one TSV row per *node attribute*
   (`path, bytes, node, node_path, attribute, text`) with text limited to printable ASCII.
   `text` comes from the `Name` attribute of each node; a binary payload reports an empty `text`.
2. **Header recovery.** The 89 `.fx` name 52 distinct `#include "../include/*.fxh"` paths; following
   those transitively reaches 59 shipped `.fxh`, of which 21 match `constants*.fxh`. All 59 were
   extracted with the same tool's `--extract` mode (2 of the referenced headers, `ffx_a.h` /
   `ffx_cas.h`, are the AMD FidelityFX helpers and are **NOT FOUND** at that path — they declare no
   Anno constant).
3. **Header parse.** For each header: comments stripped, every `cbuffer NAME [: register(...)] { ... }`
   block brace-matched, members read in declaration order (arrays keep the base name).
4. **Match.** A family matches a header when, for every constant buffer the container declares, the
   header declares a buffer of the same name **with the identical member list in the identical
   order**; buffer order in the container must also equal the order in the header. Nothing was
   allowed to be unordered or "roughly equal".
5. **`.fx` scoring.** Every `.fx` was include-resolved (comments stripped, `#include` followed
   recursively), tokenised, and scored against the container's vocabulary with an
   inverse-document-frequency weight, so a name shared by 88 sources counts far less than a name
   unique to one. `top_source` is the highest scoring `.fx` among the header's users; ties broken by
   the fewest foreign buffers declared.
6. **Variants.** The 96 `GlobalDefines` sets of every family were compared.

Reproduce (game installed, from the repository root):

```
dotnet build tools\annore\shipped\FxoDoc -c Release -o %TEMP%\opencode\build-fxodoc
%TEMP%\opencode\build-fxodoc\FxoDoc.exe "<game>" <hash2> fam\<hash2>.tsv
%TEMP%\opencode\build-fxodoc\FxoDoc.exe "<game>" --extract inc-list.txt include\
```

## 4. The rule that decided it: 21 constant headers, 18 with a `cbuffer`, 18 families

| constants header | cbuffers declared | family |
|---|---:|---|
| `constants.fxh` | 3 (`cbPerFrame`, `cbCamera`, `cbPerContext`) | `6b6e2ec5…` |
| `constants_cloth.fxh` | 1 (`cbCloth`) | `9e86a9e7…` |
| `constants_debug.fxh` | 1 (`cbDebug`) | `e4031696…` |
| `constants_decal.fxh` | 1 (`cbDecal`) | `1c9d4ff2…` |
| `constants_ghost.fxh` | 1 (`cbGhost`) | `2bcb25e7…` |
| `constants_gui.fxh` | 1 (`cbGUI`) | `b74effe9…` |
| `constants_inland_water.fxh` | 1 (`cbInlandWater`) | `8515bfe8…` |
| `constants_light.fxh` | 3 (`cbPointLights`, `cbSpotLights`, `cbDecals`) | `3b7d205a…` |
| `constants_model.fxh` | 3 (`cbModelFast`, `cbModel`, `cbModelConfigData`) | `0c774f30…` |
| `constants_particle.fxh` | 4 (`cbParticleOffsets`, `cbParticleNonEmitterBound`, `cbParticleSortingIndices`, `cbParticleWaveConstants`) | `0b02804d…` |
| `constants_phoenix_gui.fxh` | 4 (`cbPhoenixGUI`, `cbPhoenixSoftMask`, `cbPhoenixEffects`, `cbPhoenixSprites`) | `ece7a6c5…` |
| `constants_posteffect.fxh` | 1 (`cbPostEffect`) | `2ab11ba8…` |
| `constants_prop.fxh` | 2 (`cbProp`, `cbPropCulledRender`) | `2c951660…` |
| `constants_scattering.fxh` | 1 (`cbScattering`) | `cb890964…` |
| `constants_shadow.fxh` | 2 (`cbShadow`, `cbShadowPartition`) | `0149259f…` |
| `constants_ssao.fxh` | 2 (`cbSSAOGlobal`, `cbSSAOPerDraw`) | `d98fbb93…` |
| `constants_terrain.fxh` | 2 (`cbTerrainRenderParams`, `cbTerrainNode`) | `c2403afd…` |
| `constants_water.fxh` | 5 (`cbWater`, `cbOceanFFT`, `cbOceanFFTPerCall`, `cbFFTPerCall`, `cbHeightMapInit`) | `e8d0c689…` |
| `constants_eye_adaptation.fxh` | **0** — only *reads* `cExposureBuffer`, which `constants_posteffect.fxh:75` declares | — |
| `constants_impostor.fxh` | **0** — its only buffer, `cbImpostor`, sits inside a `/* … */` comment (lines 11–17) | — |
| `constants_probe.fxh` | **0** — one `#define GI_CONVOLVE_GROUP_SIZE 16`, nothing else | — |

The three headers that declare no buffer are exactly the three with no family. That is a
count-level coincidence check on 21 items, not a proof of the mechanism, but it agrees with the
per-family evidence and is reported as corroboration, not as the reason for any label.

A second corroboration: `constants_phoenix_gui.fxh` owns a family, yet `phoenix_gui.fx` itself has
**no compiled container at all** — `ENGINE-SHADER-CACHE-KEY.md` lists it among the 9 sources with no
`.fxo`. The 96 `ece7a6c5…` containers therefore cannot be define permutations of that effect; they
are the layout of the header it includes.

## 5. Per-family evidence

One block per family: the first container as shipped, the buffers with every member in document
order, and the resources / local defines. Anything not listed was not in the container.

### `0149259f6ac9ea4e31a6d42d97e98883` — shadow

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0149259f6ac9ea4e31a6d42d97e98883_015af8df2b6b6d823c3f762cd93a96c4.fxo` — 4,472 B, first of 96; range 4,416–4,632 B.

- `cbShadow` (10) — `cUsedShadowPartitions`, `cPadding__`, `cShadowMapSize`, `cVecShadowVPDP`, `cVecShadowVPDN`, `cShadowSampleOffsets`, `cShadowPartitionDivision`, `cCloudShadows`, `cCloudShadowsDeltas`, `cInvertCloudShadows`
- `cbShadowPartition` (3) — `cMtxShadowVP`, `cShadowPartitionRecSize`, `cCurrentCascade`
- resources — `cShadowMap`, `cShadowDepthMap`, `cShadowStencil`, `cShadowInformation`
- local defines — `DECLARE_SHARED_TEXTURES`

### `0b02804d8ff5a3587223cc8af65a9f98` — particle

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0b02804d8ff5a3587223cc8af65a9f98_02b60e101068ec581f245ebb332af44d.fxo` — 5,880 B, first of 96; range 5,752–6,016 B.

- `cbParticleOffsets` (1) — `cParticleOffsets`
- `cbParticleNonEmitterBound` (1) — `cParticleEmitterPosWSRotY`
- `cbParticleSortingIndices` (1) — `cSortedParticleIndices`
- `cbParticleWaveConstants` (1) — `cParticlePhysicalWavesArea`
- resources — `cParticlePerConfigData`, `cParticlePerDrawCall`, `cParticlePerConfig`, `cParticleNormalTex`, `cParticleMeshTex`, `cParticleMaterialTex`, `cParticleMovieTex`, `cParticleMovieMotionTex`, `cParticlePositionTex`, `cParticleColorTex`, `cParticleRotationTex`, `cParticleScaleTex`, `cParticleBornTex`
- local defines — `PARTICLE_MAX_MATERIAL_COUNT`, `PARTICLE_MAX_FRAME_COUNT`, `PARTICLE_MAX_FRAME_COUNT_BY_128`, `PARTICLE_MAX_SORTED_PARTICLE_COUNT_BY_4`, `PARTICLE_LINE_SEGMENT_COUNT`

### `0c774f30275e9a7df57d46b56d89a156` — model (prop draw)

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_0c774f30275e9a7df57d46b56d89a156_022d2cd58acf17db2c95eee11d802b6e.fxo` — 3,616 B, first of 96; range 3,488–3,776 B.

- `cbModelFast` (1) — `cModelBatchDataOffset`
- `cbModelConfigData` (4) — `cModelDamageImpacts`, `cModelVoxelStartOS`, `cModelVoxelSizeOS`, `cModelVoxelDim`
- (the other 48 containers of this family also declare `cbModel`, in header order — see the note at the end of this section)
- resources — `cModelMatrixBuffer`, `cVoxelTex`, `cModelGPUCulledInstanceData`, `cModelInstanceDataBuffer`
- local defines — `FAST_DX12_MODEL_RENDER_PATH`

### `1c9d4ff2d8e2fc92aea26735664b7223` — decal

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_1c9d4ff2d8e2fc92aea26735664b7223_035dafbe944a152f8d1f87854517ea0f.fxo` — 2,032 B, first of 96; range 1,976–2,216 B.

- `cbDecal` (1) — `cDecalInstanceData`

### `2ab11ba8ef82f74e96763b02301633bc` — post

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_2ab11ba8ef82f74e96763b02301633bc_01ec95018e0fdacc526aaf65966f5542.fxo` — 5,440 B, first of 96; range 5,368–5,608 B.

- `cbPostEffect` (24) — `cPostBlur`, `cBloomBias`, `cBloomBrightness`, `cDebugViewMode`, `cPlayableArea`, `cWindBlendLastParams`, `cWindBlendFactor`, `cWindBlendNextParams`, `cFishEyeStrength`, `cAperture`, `cFocalLength`, `cFocusDistance`, `cDoFDebugView`, `cLensFlareIntensity`, `cLensStarRot`, `cOverdrawDivisor`, `cUsedLUTTextures`, `cLUTWeights`, `cRadialBlurIntensity`, `cRadialBlurCenterPS`, `cBlurRadius`, `cVignetteAlpha`, `cUseEyeAdaptation`, `cDarkeningFactor`
- resources — `cVignetteTexture`, `cLUTTexture0`, `cLUTTexture1`, `cLUTTexture2`, `cExposureBuffer`

### `2bcb25e7cf302d1bc9f82ccd74610aab` — ghost

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_2bcb25e7cf302d1bc9f82ccd74610aab_026423af4af7936c93cf98e866a0fe51.fxo` — 2,648 B, first of 96; range 2,512–2,752 B.

- `cbGhost` (4) — `cGhostParam0`, `cGhostParam1`, `cGhostParam2`, `cGhostParam3`
- resources — `cGhostDiffuseTex`

### `2c951660a506c8a65f6d5dc328d3d8a9` — prop

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_2c951660a506c8a65f6d5dc328d3d8a9_07a38b78d9fd0f76f23c2e84e98a7566.fxo` — 2,832 B, first of 96; range 2,616–2,864 B.

- `cbProp` (2) — `cPropInstanceData`, `cPropFadeType`
- `cbPropCulledRender` (1) — `cPropCulledInstanceOffset`
- resources — `cPropGPUCulledInstanceData`

### `3b7d205ae3c56f94664d6b8da18cfd19` — light

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_3b7d205ae3c56f94664d6b8da18cfd19_009f53ebe64a74412c56bd7bb6bd59b3.fxo` — 3,880 B, first of 96; range 3,720–3,952 B.

- `cbPointLights` (1) — `cPointLights`
- `cbSpotLights` (1) — `cSpotLights`
- `cbDecals` (1) — `cDecals`
- resources — `cLightClusterBuffer`, `cLightIndexTex`, `cDecalDiffuseTex`, `cDecalNormalTex`, `cDecalMetallicTex`

### `6b6e2ec50d1f57f4b50c09ffd6631cca` — global

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_6b6e2ec50d1f57f4b50c09ffd6631cca_00d1cee1f234335e2f00e6b5e4ec2770.fxo` — 30,248 B, first of 96; range 30,176–30,408 B.

- `cbPerFrame` (91) — `cTimer`, `cRealTimer`, `cTimeOfDay`, `cDayNight`, `cMtxSkyRotDay`, `cMtxSkyRotNight`, `cSkyCloudDensity`, `cSSAOOffset`, `cViewportCropFactor`, `cBackBufferSize`, `cBackBufferSizeRec`, `cSunAO`, `cAOIntensity`, `cSOIntensity`, `cDepthBiasFactor`, `cAccumulatedWind`, `cWindDirection`, `cWindStrength`, `cScreenReflectEnabled`, `cScreenReflectResFactor`, `cScreenReflectFrameCounter`, `cWetness`, `cRainDensity`, `cWeatherPadding__`, `cUndiscoveredMaxHeight`, `cUndiscoveredColor`, `cGlowBrightness`, `cLgtDirection`, `cNightGlowBrightness`, `cLgtDirectionInv`, `cLgtCamBoundActive`, `cLgtDirectionBound`, `cPrefilteredCubeMapLerpFac`, `cLgtDirectionUncapped`, `cPrefilteredSpecCubeSizeLog2`, `cLgtAmbient`, `cLightingDisplayMode`, `cLgtDiffuse`, `cExposure`, `cToneMappingEnabled`, `cToneMappingMaxLinear`, `cToneMappingWhite`, `cInvGammaAdjusted`, `cGammaAdjust`, `cUpscaleFactor`, `cUpscaleMipBias`, `cUpscaleMipBiasGrad`, `cTerrainSize`, `cGrassViewDistance`, `cGritTilingRec`, `cGritAlphaSharpness`, `cGritSlope`, `cCliffTilingRec`, `cCliffAlphaSharpness`, `cCliffSlope`, `cSlushTilingRec`, `cSlushAlphaSharpness`, `cSlushSlope`, `cTintUVScale`, `cMtxEnvironmentRotation`, `cPhysicalWaves`, `cAbsorption`, `cCausticsIntensity`, `cWaterLightDepth`, `cWaterViewDepth`, `cOverrideDiffuseColor`, `cOverrideDiffuseEnabled`, `cOverrideGlossinessEnabled`, `cOverrideMetallicEnabled`, `cOverrideMetallicValue`, `cOverrideGlossinessValue`, `cFilmicToneMapEnabled`, `cSunCamAmbientFactor`, `cSunCamAngleSharpness`, `cPaddingOverride__`, `cProbeTexOriginGS`, `cLSAOMaximum`, `cProbeTexSizeRec`, `cLSAOFactor`, `cProbeFading`, `cGIFactor`, `cDbgCursorPos`, `cDbgCursorPosClicked`, `cDbgCursorPosShiftClicked`, `cDbgCursorPosCtrlClicked`, `cDbgCursorPosAltClicked`, `cLeafTint`, `cAirQuality`, `cTrunkTint`, `cWaterQuality`, `cGrassTint`
- `cbCamera` (19) — `cCamPosition`, `cCamLookAt`, `cCamDirection`, `cProjDesc`, `cFOV`, `cMtxView`, `cMtxViewInv`, `cMtxProj`, `cMtxProjInv`, `cMtxViewProj`, `cMtxViewPrev`, `cMtxProjPrev`, `cMtxViewProjPrev`, `cMtxViewProjPrevMotionBlur`, `cMtxViewProjInv`, `cMtxViewProjTex`, `cMtxViewProjInvOrigin`, `cMtxViewUnmirrored`, `cMtxViewProjUnmirrored`
- `cbPerContext` (2) — `cViewport`, `cRenderPassHints`
- samplers (4) — `cAnisoBorderSampler`, `cAnisoWrapSampler`, `cPointClampSampler`, `cPointMirrorSampler`
- resources — `cShaderDebugPrintBuffer`
- local defines — `DECLARE_SHARED_TEXTURES`

### `8515bfe8bc84343657702701cab0814b` — water (inland)

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8515bfe8bc84343657702701cab0814b_008780a4bbd439cb81cbd599e9b7e002.fxo` — 3,912 B, first of 96; range 3,856–4,096 B.

- `cbInlandWater` (7) — `cClusterFlowOriginWS`, `cClusterFlowRecSizeWS`, `cClusterFlowTextureSize`, `cInlandWaterColor`, `cInlandWaterFlags`, `cInlandWaterTurbidity`, `cInlandWaterHeightOffset`
- resources — `cInlandWaterClusterFlowTex`, `cSmallWaveGradientMap`, `cWaterDuckweedMap`, `cWaterDuckweedNormMap`, `cWaterAlgaeMap`, `cWaterAlgaeNormMap`

### `9e86a9e7611483cbfc109a8c382418f7` — cloth

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_9e86a9e7611483cbfc109a8c382418f7_0005ff9145a075ac0fdaf4adc4ac3f72.fxo` — 2,408 B, first of 96; range 2,312–2,568 B.

- `cbCloth` (2) — `cClothWorldMtx`, `cClothConstant`
- resources — `cClothSimVertices`

### `b74effe9bddd94e48327bd6a805b14a2` — ui

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_b74effe9bddd94e48327bd6a805b14a2_0373103294bcc465ac232474d59b9128.fxo` — 2,648 B, first of 96; range 2,496–2,736 B.

- `cbGUI` (2) — `cGUIHighlightColor`, `cGUITextureSize`
- resources — `cGUITexture`, `cGUIMaskTexture`

### `c2403afd0ebc3aed91bfb5da6906f4e1` — terrain

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_c2403afd0ebc3aed91bfb5da6906f4e1_00828688fa97bfcc7c54cf09679fded5.fxo` — 5,896 B, first of 96; range 5,864–6,112 B.

- `cbTerrainRenderParams` (10) — `cTrnRenderParams`, `cTrnUnitScale`, `cSubSurfaceTiling`, `cSubSurfaceDistortion`, `cSubSurfaceDepth`, `cTrnIslandMatrix0`, `cTrnIslandMatrix1`, `cTrnIslandSize`, `cTrnHeightPageUVFactor`, `cTrnHeightPageUVOffset`
- `cbTerrainNode` (6) — `cTrnChunkOffsetFlip`, `cTrnNormalPageParams`, `cTrnChunkLevelParams`, `cTrnTintPageParams`, `cTrnFading`, `cTrnBakedTexArrayIndex`
- resources — `cNodeNormalMap`, `cNodeTintMap`, `cNodeHeightMap`, `cNodeGranularityMap`, `cBakedDiffTexArray`, `cBakedHeightTexArray`, `cBakedSpecTexArray`, `cBakedNormalTexArray`, `cTerrainSubSurfaceTex`, `cTerrainVegetateDiffTex`

### `cb890964bd91c7904da6656fb0836fd3` — sky

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_cb890964bd91c7904da6656fb0836fd3_05f56079b8fda5f4a536b067e3e0fbe4.fxo` — 3,664 B, first of 96; range 3,664–3,880 B.

- `cbScattering` (13) — `cScatteringZenithColor`, `cScatteringRelativeCameraHeight`, `cScatteringHorizonColor`, `cScatteringCameraHeightFactor`, `cScatteringHorizonFalloff`, `cScatteringIntensity`, `cScatteringSunColor`, `cScatteringSunCosOuterAngle`, `cScatteringSunFalloff`, `cScatteringSunFactor`, `cScatteringDistanceFalloff`, `cScatteringStart`, `cScatteringFactor`
- resources — `cSkyRenderTarget`

### `d98fbb93a51dad2a0c588027856498f3` — post (SSAO)

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_d98fbb93a51dad2a0c588027856498f3_00a321cb13f0bf9a06d10fe0817d1b80.fxo` — 7,632 B, first of 96; range 7,552–7,792 B.

- `cbSSAOGlobal` (18) — `cInvQuarterRes`, `cInvFullRes`, `cUVToView0`, `cUVToView1`, `cLinearizeDepth0`, `cLinearizeDepth1`, `cNegInvRadius2`, `cRadiusToScreen`, `cNDotVBias`, `cPowerExponent`, `cBlurSharpnessFar`, `cBlurSharpnessNear`, `cBlurSharpnessNearDepth`, `cBlurSharpnessFarDepth`, `cSmallScaleAOFac`, `cLargeScaleAOFac`, `cForegroundRadiusPixels`, `cBackgroundRadiusPixels`
- `cbSSAOPerDraw` (3) — `cJitter`, `cOffset`, `cSliceIndex`
- resources — `cDepthBuffer`, `cSceneNormalsBuffer`, `cLinearDepthTex`, `cAOZTex`, `cDeInterleavedDepthTex`, `cDeInterleavedAOTex`, `cOutViewDepthTex`, `cOutQuarterSizeViewDepthTex0`, `cOutQuarterSizeViewDepthTex1`, `cOutQuarterSizeViewDepthTex2`, `cOutQuarterSizeViewDepthTex3`, `cOutQuarterSizeViewDepthTex4`, `cOutQuarterSizeViewDepthTex5`, `cOutQuarterSizeViewDepthTex6`, `cOutQuarterSizeViewDepthTex7`, `cOutQuarterSizeAOTex`, `cOutAOZTex`

### `e4031696d6b499716631c5a02d274f38` — debug

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_e4031696d6b499716631c5a02d274f38_02884b3657a6f3afa0aaef62661499f0.fxo` — 3,056 B, first of 96; range 2,840–3,080 B.

- `cbDebug` (7) — `cDebugInstanceData`, `cDebugColor`, `cDebugMtxWorld`, `cDebugDepthBias`, `cDebugFlags`, `cDebugLineCapStyle`, `cDebugLineWidth`
- resources — `cDebugTex`

### `e8d0c6899a25bc989228de39bd8037b3` — water (ocean)

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_e8d0c6899a25bc989228de39bd8037b3_00135831c35acf55112812113f82f3f3.fxo` — 8,312 B, first of 96; range 8,184–8,472 B.

- `cbWater` (6) — `cWaterCausticsOffset`, `cWaterColorDeep`, `cWaterPad0`, `cWaterColorShallow`, `cWaterPad1`, `cWaterInfoCoord`
- `cbOceanFFT` (12) — `cPerlinAmplitude`, `cTexelLengthX2`, `cPerlinOctave`, `cUVScale`, `cPerlinGradient`, `cPerlinSize`, `cUVOffset`, `cWaveTime`, `cChoppyScale`, `cGridLen`, `cDisplacementScale`, `cWaterInfoDebugMode`
- `cbOceanFFTPerCall` (5) — `cMtxOceanLocal`, `cMtxOceanWorld`, `cUVBase`, `cPerlinMovement`, `cLocalEye`
- `cbFFTPerCall` (5) — `cThreadCount`, `cOStride`, `cIStride`, `cPStride`, `cPhaseBase`
- `cbHeightMapInit` (6) — `cOceanPatchLength`, `cWaveAmplitude`, `cWaveWindSpeed`, `cWaveWindDamping`, `cWaveMinSize`, `cWaveSeed`
- resources — `cWaterFlowMap`, `cUnderwaterHeightMap`, `cReflectionColorMap`, `cReflectionDepthMap`, `cPerlinNoiseTex`, `cWaveHeightsFFT`, `cFFTLargeWavesStaging`, `cSrcOmega`, `cDstOmega`, `cSrcData`, `cDstData`, `cDstDataTex`

### `ece7a6c54f0d57003567bbeb77550950` — ui

`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_ece7a6c54f0d57003567bbeb77550950_0000dfdb31a7f5c6430a6d988c24f884.fxo` — 8,360 B, first of 96; range 8,248–8,480 B.

- `cbPhoenixGUI` (6) — `cPhoenixCombinedMtx`, `cPhoenixFlags`, `cSoftMaskCount`, `cPackedAddressModes`, `cAlphaTestEnabled`, `cAlphaTestThreshold`
- `cbPhoenixSoftMask` (4) — `cSoftMaskParams0`, `cSoftMaskParams1`, `cSoftMaskParams2`, `cSoftMaskParams3`
- `cbPhoenixEffects` (23) — `cPhoenixDistField0`, `cPhoenixDistField1`, `cPhoenixDistField2`, `cPhoenixDistField3`, `cColorizationGrayScale`, `cColorizationContrast`, `cColorizationBrightness`, `cColorizationAlphaGamma`, `cColorizationColor1`, `cColorizationMixFactor`, `cColorizationColor2`, `cColorizationOpacity`, `cDropShadowSampleOffset`, `cDropShadowStrength`, `cOuterGlowStrength`, `cOuterGlowColor`, `cInnerGlowStrength`, `cInnerGlowColor`, `cGlowBlendMode`, `cScreenOffset`, `cBlurStrength`, `cTextureScrollSpeed`, `cBlinkIntensity`
- `cbPhoenixSprites` (2) — `cPhoenixSpriteInstanceData`, `cPhoenixSpriteTargetSize`
- resources — `cPhoenixGUITex`, `cSceneColorTex`, `cPhoenixSoftMaskTex0`, `cPhoenixSoftMaskTex1`, `cPhoenixSoftMaskTex2`, `cPhoenixSoftMaskTex3`, `cPhoenixSoftMaskTex4`, `cPhoenixSoftMaskTex5`, `cPhoenixSoftMaskTex6`, `cPhoenixSoftMaskTex7`
- local defines — `MAX_NUM_PHOENIX_SPRITE_CONSTANTS`, `MAX_SIMULTANEOUS_PHOENIX_SOFTMASKS`

Notes on the shapes, so neither is read as a clean rule:

- `0c774f30…` splits 48/48. The 48 containers that carry `FAST_DX12_MODEL_RENDER_PATH` declare
  `cbModelFast` + `cbModelConfigData` only; the other 48 declare `cbModel` as well. Both are subsets
  of `constants_model.fxh` in header order. That the define *causes* the buffer to disappear is
  **INFERRED** from a perfect 48/48 correlation — the compiler branch was not read.
- `2ab11ba8…` is the opposite case: all 17 post-effect sources that use `cbPostEffect` declare the
  whole 24-member buffer, none uses a subset, so this family cannot be split into per-`.fx` groups
  even in principle.

## 6. Which variants the 96 rows cover

All 18 families carry the **same** 96-row variant grid. The varying value defines are:

| define | values across the 96 |
|---|---|
| `DX_VERSION` (with `DIRECTX11` / `DIRECTX12` as flags) | 110, 120 |
| `SHADER_QUALITY` | 0, 1, 2 |
| `AA_SAMPLES` | 1, 2, 4, 8 |
| `SHADER_AA_SAMPLES` | 1, 2, 4 — set by `SHADER_QUALITY` (0/1/2), independent of `AA_SAMPLES` |
| `MSAA_ENABLED` | present when `AA_SAMPLES > 1` |
| `DS_VERSION` / `FX_VERSION` / `GS_VERSION` / `HS_VERSION` / `PS_VERSION` / `VS_VERSION` and their `*_max` | 50/`*_5_0` on DX11, 51/`*_5_1` on DX12 |
| `RD_FX_VERSION` | `0_131` |
| `SHADER_LEAN` | 1 |

24 distinct value combinations, each appearing 4 times with 4 different flag sets; the flag sets are 8
distinct
(`DISABLE_GLOBAL_ILLUMINATION`, `DISABLE_CLUSTERED_SHADING`, `DISABLE_LSAO_SAMPLING`,
`DISABLE_SSAO_SAMPLING`, `HDR_ENABLED`, `PREZ_NORMAL_RT_ENABLED`, `USE_COMPLEX_LIGHTING`,
`DISABLE_EYE_ADAPTATION`), and every family carries the identical distribution. No family is
DX11-only or quality-limited, and no family's layout changes with the variant — the constant-buffer
set is constant across all 96 rows (verified: one shape per family, 96/96, except the model split
above which follows a define).

## 7. What the containers are — INFERRED

The observations are measured; the sentence that explains them is not.

Measured: 18 families, one per constant header that declares a `cbuffer`; no entry points, no DXBC;
every constant buffer, member and member order of the header and nothing else (94/94 resource names
in the 18 families are also declared in the matched header, and the four sampler names of the
`global` family are the `DEFINESAMPLER` calls at `constants.fxh:350-360`); recorded in the shader
cache with the same `hash1` as every other container and a `hash2` that is no shipped `.fx`'s MD5.

Inferred: the engine compiles each shared constant header on its own — a "layout-only" effect whose
product is the reflection table (binding slots, sizes, shared-table membership), not code — and caches
it under the same key scheme. This is consistent with the headers marking their tables `shared
global_table` / `root_descriptor12` / `root_constant12`, i.e. tables whose layout must exist before
any shader that binds them.

What would prove it (not done here — this task was scoped to the data): the engine-side code path
that writes a container with zero shaders. That is a Ghidra question for
`data/shaders/cache` writes, and it was deliberately not opened in this pass.

## 8. Limits and `NOT FOUND`

- **Scope.** Only the 18 hash2 families with zero DXBC were classified. The 80 families with DXBC
  were not touched.
- **Attribution level.** The classification identifies the *declaring header* in every case. It
  identifies a unique `.fx` only for the 8 families whose header is included by exactly one source
  (`shadow`, `particle`, `ghost`, `inland_water`, `cloth`, `ssao`, `debug`, `phoenix_gui`). For the
  other 10 the header is a shared layout and the `.fx` column names a representative (2–88 users).
- **Names only.** Members were compared by name and order. `Type`, `Count` and `Size` are stored
  binary in the container and were **not** decoded, so a type/size mismatch would not be caught by
  this pass. (The `Name` attributes matched 100% of every header's members in 96/96 containers of
  all 18 families, so no member is silently dropped.)
- **Header set.** The 59 `.fxh` were found by following `#include` from the 89 shipped `.fx`. An
  include reachable only from an unshipped source would be missing. `ffx_a.h` and `ffx_cas.h` were
  referenced and **NOT FOUND** at `data/shaders/include/`.
- **`hash2` of the families.** Not recovered. `ENGINE-SHADER-CACHE-KEY.md` records the same result
  over six normalisations of the 89 sources; this pass adds nothing to it and does not re-open it.
- **`hash3`.** The per-row key that turns 24 value combinations into 96 rows is not decoded here.
- **Why the layout rows are 96 and not 24.** The 96 rows are the same 24 value combinations each
  appearing 4 times with different flag sets; which flag set pairs with which row is recorded per
  family in `%TEMP%\opencode\fxodoc\<hash2>.tsv` but is not explained.
- **Subsystem words.** Each label in §1 is the header's own subject plus the vocabulary printed in
  §5 (`cbShadow`/`cShadowMap*` → shadow, `cbOceanFFT`/`cWaveHeightsFFT` → ocean, …). No label is
  taken from a filename alone.
