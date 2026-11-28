# Visual test - island viewer

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-04 (doc)
Supersedes: -        Superseded by: -

- date: 2026-11-04 22:52:39 UTC
- game: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`
- viewer: `C:\Users\vadim\Desktop\IslandEditor-Old\src\IslandEditor.Viewer\bin\x64\Debug\net10.0\IslandViewer.exe`
- renderer: DX12
- size: 1280x720
- result: OUTPUT ONLY (UNVERIFIED)

The PNG is written by the viewer's own `PngWriter` and the `non-clear/non-background` column is the
viewer's own measurement of the pixels it read back — this harness does not decode the image.
It is a measurement, not a pass criterion: `clear/background` there means the renderer's clear
colour, so a wrong clear colour would report almost everything as non-background.

Output checks: viewer exit 0, a non-empty PNG, and the requested size. These do not verify
visual correctness. Only with `-Reference` and a byte-identical SHA-256 does a render
receive `PASS (REFERENCE MATCH)`; without a reference the result is UNVERIFIED.

Island fixture: the default `-Islands` list is a test fixture (three regions), not game
data. An island this install does not ship is reported SKIPPED.

Each island is loaded from `maindata\file.db`. Its `rd3d.data` gives the terrain grid,
the LOD page spans and the `HasMeshArray` bits. The terrain uses the finest populated
level as the node grid and fills a node from a coarser level where the finer levels left
it empty, so the page-shaped holes are covered instead of showing the stair-step boundary.
The tint atlas is composited from `tintmaps/<level>/<x>x<y>.dds` (DDS BC1/BC3/BC4/BC5)
and multiplied into the albedo; a missing page stays white and is reported. The base
albedo is a generic height ramp because the baked diffuse pages are not shipped, so the
visible hue comes from the shipped tint page, not from an island-specific literal. The
sea-level quad takes its colour from the island's ambient document
(`<Water><WaterColorDeep>`), never from a literal. The shader is compiled at run time
with DXC; the fallback rasterizer uses the same mesh, tint, water and camera.

| island | PNG | bytes | non-clear/non-background (viewer's own metric) | size | renderer | reference | result |
|---|---|---:|---:|:---:|---|---|---|
| moderate_3rdparty06_01 | `../../../AppData/Local/Temp/opencode/IslandEditorRenderFix/camera-config-visual/moderate_3rdparty06_01.png` | 1,120,050 | 921,591/921,600 (100.0 %) | ok | DX12 | — | RENDERED (UNVERIFIED) |
| colony01_m_06 | `../../../AppData/Local/Temp/opencode/IslandEditorRenderFix/camera-config-visual/colony01_m_06.png` | 2,316,988 | 921,600/921,600 (100.0 %) | ok | DX12 | — | RENDERED (UNVERIFIED) |
| colony03_a01_01 | `../../../AppData/Local/Temp/opencode/IslandEditorRenderFix/camera-config-visual/colony03_a01_01.png` | 999,349 | 921,600/921,600 (100.0 %) | ok | DX12 | — | RENDERED (UNVERIFIED) |

## RenderOmission

- `RenderOmission: no reference image` — no image criterion was applied. The picture was
  not compared to anything; only the exit code, the file and the reported size were checked.
- `RenderOmission: colour correctness` — nothing here says the colours are right. The
  viewer prints its own clear-colour/atmosphere/water omissions at run time; they are
  reproduced under `## Viewer output` below.

## Viewer output

### moderate_3rdparty06_01

```
island   moderate_3rdparty06_01  26 mesh page(s)  63 height page(s)
quality  preset UltraHigh  from engine.ini RenderEngine.QualitySetting
terrain  grid 4096x4096  node 32  page 512  cluster 32  unit 0.03125  levels 8  minMeshLevel 2  tintPage 512
quality  Low       view 450  LOD 0/0/40/110/375
quality  Medium    view 500  LOD 0/20/40/130/425
quality  High      view 550  LOD 20/40/70/150/450
quality  VeryHigh  view 650  LOD 20/50/90/180/525
quality  UltraHigh view 750  LOD 30/60/100/200/600
quality  tier UltraHigh -> finest reachable LOD = 0, MinMeshLevel heuristic = 2
lod      start level 2 (from the finest page level 2; engine LOD 0 has no mesh pages)
lod      finest level 2  grid 32x32  node 4 WS  page span 128 WS  node tiles 32x32  page tiles 1x1  atlas world 128x128
placement  4/4 page(s) start inside their (x,y) band  ->  vertex x/z are island-grid coordinates, no page offset added
lod coverage bounds  1024 node tile(s): 852 touched by level 2 chunk bounds, 172 by coarser chunk bounds (3 page(s)), 0 with no selected chunk bounds
lod levels emitted 4: 2, 4, 5, 6  (skirt triangles are only dropped when this is a single level)
light    (0.3284, 0.6293, -0.7043)  from data/config/engine/ambientsettings/local/Moderate_01.xml <LightDirection> (negated: shipped vector points along travel)
material map  256x256  block 2  ids 16384/16384  alphas 65536/65536  grid 4096x4096  unit 0.0313
material map  non-zero id blocks 16384/16384  non-zero alpha texels 65536/65536
material set  data/config/engine/material_sets/terra_01.xml  37 material(s)  (profile default)
Cliff  layer data/graphics/landscape/terrain/moderate/m_underwater_01_diff_0.dds  256x256  tiling 4  sharpness 5  slope 0.15
Cliff  layer mean (0.485, 0.399, 0.184)  alpha mean 0.285
Grit   layer data/graphics/landscape/terrain/moderate/m_gras_02_diff_0.dds  256x256  tiling 4  sharpness 8  slope 0.2
Grit   layer mean (0.242, 0.274, 0.125)  alpha mean 0.325
coverage grit/cliff 256x256 from 64x64 BC5 block(s) in data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data  grit 24.3 % of texel(s) non-zero  cliff 12.7 %  uv = worldXZ / (128, 128) mirror-sampled
albedo   28 texture(s) decoded by D3D12 (the engine's own block decoder)
material set  28 terrain layer(s); 9 object entr(y/ies) in the same set are not terrain and were skipped
light    ambient (1.531, 1.841, 2.392)  diffuse (3.193, 2.599, 1.756)  from Moderate_Global_03 at t=0.447917 (pow(graph*variance,2.2))
normals  height field 257x257 from data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data  2 texel(s) per world unit (0.5 WS per texel)  kernel = csComputeNormalMap forward difference (terrain_compress.fx:297-304)
albedo   baked 1024x1024 material composite (per-material coverage/alpha-over; XZ projection; engine triplanar omitted)
albedo   grit/cliff layer applied: cliff 13,169/1,048,576 texel(s) (mean weight 0.0058, max 1, mean N.y 0.544)  grit 120,143/1,048,576 texel(s) (mean weight 0.071, max 1, mean N.y 0.815)
tint     per-channel YCC decode applied (UncompressTintColor, functions_terrain.fxh:95-126); (128,128,128) is neutral
albedo   28/28 material diffuse(s) decoded; 28 have Repetition/AlphaSharpness and are keyed by shipped <ID> for the CPU XZ bake
RenderOmission  terrain albedo detail: CPU bake follows shipped coverage, diffuse-alpha BlendSplat, and descriptor-order source-alpha RGB blending, but uses XZ instead of slope-driven triplanar and mip-0 manual bilinear sampling instead of the FXO anisotropic sampler with -0.5 LOD bias; runtime FXO variant/target-page behavior is not verified (terrain_baking.fx:285-303,317-363; defines.fxh:257-263)
RenderOmission  terrain normals: computed from rd3d Terrain/CoarseHeightMap (2 texel(s) per world unit) with the shipped csComputeNormalMap kernel (terrain_compress.fx:297-304); the engine instead samples a BC5 node normal page derived from the .ctt height at page resolution, so this normal is smoother than the engine's
RenderOmission  shadows: the engine's single 2048^2 RT_SHADOW_DEPTH with screen-space partitions is not implemented (docs/anno1800/ANNO1800-15-SHADOWS.md)
RenderOmission  vegetation fade: PropFadeDistanceMultiplier / ObjectViewDistance fade (docs/anno1800/ANNO1800-11-VEGETATION.md) is not applied; all instances draw
water    shallow (0, 0.77, 0.82)  deep (0.055, 0.161, 0.271)  ViewDepth 12  from data/config/engine/ambientsettings/local/Moderate_01.xml
RenderOmission  water: the engine's FFT waves, reflection/refraction and 64^2 sky scattering cube (docs/anno1800/water/ANNO1800-WATER.md) are not implemented; the water is a flat deep-colour quad
normals  35461/35461 vertex/vertices from the height-field gradient, 0 outside the field (kept the .tmc vertex normal)
albedo   12570/35461 vertex/vertices from the material map, 22891 underwater (water ramp), 0 magenta sentinel (zero weight 0, no decoded colour 0)
framing  center (64, 4.611, 64)  radius 91.773  from 35,461 built vertex/vertices (whole island, not the resident set)
framing  shipped island footprint (0, 0) .. (128, 128)  built geometry covers it
stream   1 spatial chunk(s) over 1x1 tiles of 128 WS (finest page span), 1,928,844 B total, 48,361 triangle(s)
stream   working set 1,928,844 B; engine residency budget 80 MiB (0x14f9937f0)
terrain  4 page(s), 864 chunk(s), 35,461 vertices, 48,361 triangles
bounds   min (0, -10.563, 0)  max (128, 19.785, 128)
tint     atlas 512x512  1 page(s)  1 tile(s) filled  0 tile(s) missing  encoded mean (0.506, 0.457, 0.506)  (128 = neutral)
water    deep (0.055, 0.161, 0.271)  from data/config/engine/ambientsettings/local/Moderate_01.xml <Water><WaterColorDeep>  plane -128..256 x -128..256  (viewer margin: one grid width; the engine ocean is unbounded)
RenderOmission  prop cutout: cAlphaRef is a shipped .prp field with no engine reader found (full-image scan of Anno1800.exe, ASCII + UTF-16LE, 0 hits); threshold used as authored
RenderOmission  prop normals: the packed decode 2*b/255-1 is inferred from the shipped normals (mean dot(vertexN, faceN) 0.876, vs 0.639 for 2*b/127-1); no address and no shipped prop vertex shader was found, so the divisor 255 is UNKNOWN
RenderOmission  prop glow: GLOW_ENABLED is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
RenderOmission  prop emissive: cEmissiveColor is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
props    PropGrid 99 prop file(s), 99 descriptor(s), 99 .rdm mesh(es), 1,848 instance(s)
props    93,426 unique vertices / 88,873 triangles; instance-weighted 1,495,130 vertices / 1,169,108 triangles
props    diffuse 99 resolved, 0 missing (psd -> <stem>_0.dds)
props    material index: 0 prop(s) bound a non-zero mesh-instance material, 0 out of range
RenderOmission  object placement: this viewer draws the island rd3d.data PropGrid only; session GameObjectManager/ObjectGroups placements and cfg/ifo/bfg building-model loading are not implemented (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md; docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md)
RenderOmission  prop shading: .prp normal maps, glow, the Plant foliage mask (COLOR0) and terrain integration are not applied (docs/anno1800/ANNO1800-12-PROPS-RENDER.md)
props    terrain height 257x257 from Terrain/CoarseHeightMap in data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m|rd3d.data; 2 texel(s) per world unit, 0.00390625 world unit(s) per raw step, world extent 128 x 128
props    AdaptTerrainHeight 268 instance(s): 268 moved so the lowest vertex sits at the sampled height (instance delta -4.589 .. 9.114; 188 already within 0.25), 0 left at their stored Y (no sample at the origin), 0 left as-is (no decoded vertices or a non-finite transform)
props    AdaptTerrainHeight base: the mesh's lowest local vertex is placed at the sampled height, computed from the vertices (-2.703 .. 0 local Y; the .rdm header BoundsMin.Y agrees to 0) through the instance's own scale and rotation
RenderOmission  prop terrain height: 268 of 268 AdaptTerrainHeight instance(s) snapped per INSTANCE — the whole instance is translated once so the mesh's LOWEST local vertex (through its scale and rotation) sits at the height sampled at the instance origin (Terrain/CoarseHeightMap, bilinear per cLinearClampSampler in data/shaders/include/functions_terrain.fxh:216-224) — where the engine snaps per VERTEX, each vertex taking the height at its own XZ (AdjustToTerrainHeight, functions_terrain.fxh:295-303), so the whole base stays flat at the origin's height instead of following the slope
RenderOmission  prop terrain height: the engine's per-instance object-space pivot offset positionY_OS (prop_simple_pbr.fx:142) is not available to the viewer and is taken as 0, so an instance authored above the sampled height — a prop stacked on another prop — is pulled down onto the terrain surface instead of keeping its authored offset
camera   default preset 9  eye-focus distance 60, pitch 0.875 rad, vertical FOV 0.55 rad  from data/config/game/camera.xml
RenderOmission  camera pitch sign: the binary camera-config reader stores -Pitch; using XML Pitch as positive viewer eye elevation is inferred (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md §5)
RenderOmission  camera azimuth: camera.xml has no yaw and the running game's camera state is unavailable; viewer starts at the neutral yaw (0)
framing  camera distance 60 (terrain sphere-fit 337.963) for 1280x720 at 0.55 rad vertical FOV; prop bounds not included
shade    terrain and props: ambient and sun from the engine's own include/functions_pbr_lighting.fxh - :74 GetAmbientLighting (EnvIrradiance * albedo * cLgtAmbient * ao) and :336 GetAnalyticalLighting (PI * albedo * cLgtDiffuse * max(0.0001, N.L) * ao), with lightDirWS = -cLgtDirection (functions_lighting_base.fxh:1006) and radiance = shadow * cLgtDiffuse (:1005, shadow = 1 because the shadow map is not implemented)
RenderOmission  shade: EnvIrradiance (functions_pbr_lighting.fxh:352-359) takes the engine's non-complex branch, float3(0.30, 0.37, 0.40), because the two prefiltered diffuse cubemaps (cPrefilteredDiffuseCube0/1) are not loaded
RenderOmission  shade: no specular term - GetAnalyticalLighting's D_GGX/Vis_Schlick/Fresnel_Schlick_Spherical (:322-330) needs the terrain gloss/roughness and the specular environment cube, neither of which the viewer has
post     cDarkeningFactor = 1.0  verified at 0x141ee6030 (renderer.c:483140-483151, no build grid)
RenderOmission  post gamma: cGammaAdjust (constants.fxh:144, cbPerFrame+0x1a0) is 1.0 in the render-target branch (0x141e678a0, renderer.c:402077-402086); the other branch (fVar41/((*(float*)(device+0x34)-1)+fVar41), fVar41 = +/-1) needs a runtime device field that cannot be read without attaching a debugger, so the identity is used
post     bloom: 3 x half-res R11G11B10F bright targets, Bright -> BlurH -> BlurV -> BlurHWide -> BlurVWide -> BloomCombineAA (default.pfx:12-41, posteffect_aa_bloom.fx:517-601); no mip chain
RenderOmission  bloom: viewer keeps cUseEyeAdaptation=0 and the neutral exposure 1.0; FUN_141e98260 adds DISABLE_EYE_ADAPTATION=1 when absent, but its effect-specific define path is unresolved; cbHistogram settings at CRenderEngine+0x338..+0x358 remain unknown (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6)
RenderOmission  bloom: g_ColorInput's DXGI format is UNKNOWN (default.pfx:7 binds it by name; docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 1.5), so the scene colour target is R16G16B16A16_FLOAT - the neutral HDR container the combine needs for the scene-alpha bloom mask (posteffect_aa_bloom.fx:438-440)
RenderOmission  bloom: the combine's cFilmicToneMapEnabled branch (posteffect_aa_bloom.fx:452-455, FilmicToneMapping) has no recovered producer, so it is not applied; only cExposure + ToneMappingLite run (:473-478)
RenderOmission  bloom: the combine reads no stencil (the viewer has no stencil buffer), so the shipped `(stencil & CIRCLE_INTERSECTION_AREA_REF) == 0` gate at :458 is always true and cDarkeningFactor is applied to every pixel
props    99 GPU mesh(es), 40/40 diffuse texture(s), 93,426 vertices
lut      32^3 R8G8B8A8_UNORM  from data\graphics\effects\color_grading\moderate_mr.png <LUTTexturePath>  chart (0,0)-(1024,32) copied verbatim; sampled at the end of the post tail (t3 terrain/water, t1 props)
lut      cLUTWeights = (1.0, 0.0, 0.0)  cUsedLUTTextures = 1  from the ambient-area blend (0x141ee7980 renderer.c:484364-484389; 0x141e43a90 renderer.c:378139-378153)  ->  originalWeight 0, the LUT replaces the colour
noise    32x32 R8_UNORM  from data/graphics/effects/noise/blue_noise_32_0.dds  cBlueNoiseTex (posteffect_aa_bloom.fx:98 TEXELFETCH .r, & 31)
bloom    cBloomBias 1.8  cBloomBrightness 0.65  cPostBlur 0  from data/config/engine/ambientsettings/local/Moderate_01.xml
sky      data/config/engine/ambientsettings/global/Moderate_Global_03.xml at t = 0.447917 (local <Time>)
sky      cScatteringZenithColor  (0.1167, 0.4023, 0.5766)  HorizonColor (1.484, 1.588, 1.6076)  HorizonFalloff 13.0078
sky      scattering colours are uploaded linear (graph x variance) and gamma-encoded by the same PostEffect tail as terrain and water (posteffect_aa_bloom.fx:465 LinearToGamma), which is what the engine's post pass does; the gamma-at-upload variant of docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2.3 does not apply to this shader
scattering cScatteringFactor 1  from data/config/engine/ambientsettings/local/Moderate_01.xml <Atmosphere><SlopeScatteringFactor> (read into CAmbientSettings+0x750 by 0x141c6e030)
RenderOmission  atmosphere: mapping CAmbientSettings+0x750 to cbScattering+0x60 is INFERRED from the matching SlopeScatteringFactor/cScatteringFactor names; the consumer copy was not located
RenderOmission  atmosphere: cLgtDirection (the clamped light direction, cbPerFrame+0x130) has no recovered clamp; cLgtDirectionUncapped is used for both the sun term and the scattering, which is what the scattering shader does (functions_scattering.fxh:19)
RenderOmission  atmosphere: props draw no aerial perspective - the prop root signature carries no cbScattering and the prop pixel shader runs only the lighting half; the terrain path applies functions_scattering.fxh:99-128 in full
RenderOmission  atmosphere: cScatteringRelativeCameraHeight / cScatteringCameraHeightFactor not found (0 / 1)
RenderOmission  atmosphere: cScatteringSunCosOuterAngle / SunFalloff / SunFactor not found (sun disc omitted, SunFactor = 0)
RenderOmission  atmosphere: cDayNight / cTimeOfDay - the producer is the session clock, which the viewer does not model; <Time> goes into cTimeOfDay.x and the neutral day identity (IsDay 1, day value 1, night value 0) is uploaded
RenderOmission  sky cloud box - cCloudBoxSparse/Dense + cSkyBoxNight not implemented, so psSkyBox's lerp toward skyBoxColor (sky.fx:225) collapses to the atmosphere colour
RenderOmission  clear colour - engine value not found (the sky pass covers every pixel: sky.fx:198-212 projects w = z_view and z = w - 0.0001, sbSky is ZFunc LESS / ZWrite FALSE at sky.fx:247-254, and the depth clear is 1.0 at 0x141d60fda); cleared to 0,0,0,1
sky      1225 vertex / 2304 triangle unit sphere, drawn as directions (sky.fx:198-212)
RenderOmission  sky sphere tessellation - the engine's sphere generator was not recovered; a 48x24 UV sphere is drawn (the direction is normalised per vertex and per pixel, so only the interpolation changes)
stream   camera-driven residency: 1/1 chunk(s), 1,928,844/83,886,080 B, peak 1,928,844 B, 0 eviction(s)
DX12  1280x720  non-clear 921,591/921,600 (100.0 %)  67 ms
screenshot  C:\Users\vadim\AppData\Local\Temp\opencode\IslandEditorRenderFix\camera-config-visual\moderate_3rdparty06_01.png  1,120,050 B
```

### colony01_m_06

```
island   colony01_m_06  144 mesh page(s)  273 height page(s)
quality  preset UltraHigh  from engine.ini RenderEngine.QualitySetting
terrain  grid 10240x10240  node 32  page 512  cluster 32  unit 0.03125  levels 10  minMeshLevel 2  tintPage 512
quality  Low       view 450  LOD 0/0/40/110/375
quality  Medium    view 500  LOD 0/20/40/130/425
quality  High      view 550  LOD 20/40/70/150/450
quality  VeryHigh  view 650  LOD 20/50/90/180/525
quality  UltraHigh view 750  LOD 30/60/100/200/600
quality  tier UltraHigh -> finest reachable LOD = 0, MinMeshLevel heuristic = 2
lod      start level 2 (from the finest page level 2; engine LOD 0 has no mesh pages)
lod      finest level 2  grid 80x80  node 4 WS  page span 128 WS  node tiles 80x80  page tiles 3x3  atlas world 384x384
placement  13/13 page(s) start inside their (x,y) band  ->  vertex x/z are island-grid coordinates, no page offset added
lod coverage bounds  6400 node tile(s): 4252 touched by level 2 chunk bounds, 232 by coarser chunk bounds (4 page(s)), 1916 with no selected chunk bounds
RenderOmission  terrain coverage: 1916 node tile(s) have no selected mesh-chunk bounds; the page data does not establish whether these are intended water/shoreline or missing ground, and no terrain is synthesized
lod levels emitted 5: 2, 4, 5, 6, 7  (skirt triangles are only dropped when this is a single level)
light    (0.4822, 0.7314, -0.4822)  from data/config/engine/ambientsettings/local/south_america_caribic_01.xml <LightDirection> (negated: shipped vector points along travel)
material map  640x640  block 2  ids 102400/102400  alphas 409600/409600  grid 10240x10240  unit 0.0313
material map  non-zero id blocks 102400/102400  non-zero alpha texels 409600/409600
material set  data/config/engine/material_sets/south_america_01.xml  37 material(s)  (rd3d Terrain/MaterialSetFileName)
Cliff  layer data/graphics/landscape/terrain/terra/t_mountain_01_diff_0.dds  256x256  tiling 4  sharpness 5  slope 0.2
Cliff  layer mean (0.316, 0.375, 0.407)  alpha mean 0.22
Grit   layer data/graphics/landscape/terrain/texture_pool/d_grass_07_diff_0.dds  256x256  tiling 8  sharpness 10  slope 0.1
Grit   layer mean (0.182, 0.237, 0.101)  alpha mean 0.414
coverage grit/cliff 640x640 from 160x160 BC5 block(s) in data/sessions/islands/pool/colony01/colony01_m_06/colony01_m_06.a7m|rd3d.data  grit 9.5 % of texel(s) non-zero  cliff 5.4 %  uv = worldXZ / (320, 320) mirror-sampled
albedo   29 texture(s) decoded by D3D12 (the engine's own block decoder)
material set  29 terrain layer(s); 8 object entr(y/ies) in the same set are not terrain and were skipped
light    ambient (1.531, 1.841, 2.392)  diffuse (3.085, 2.087, 1.104)  from south_america_caribic at t=0.447917 (pow(graph*variance,2.2))
normals  height field 641x641 from data/sessions/islands/pool/colony01/colony01_m_06/colony01_m_06.a7m|rd3d.data  2 texel(s) per world unit (0.5 WS per texel)  kernel = csComputeNormalMap forward difference (terrain_compress.fx:297-304)
albedo   baked 1024x1024 material composite (per-material coverage/alpha-over; XZ projection; engine triplanar omitted)
albedo   grit/cliff layer applied: cliff 0/1,048,576 texel(s) (mean weight 0, max 0, mean N.y 0)  grit 64,709/1,048,576 texel(s) (mean weight 0.0297, max 1, mean N.y 0.806)
tint     per-channel YCC decode applied (UncompressTintColor, functions_terrain.fxh:95-126); (128,128,128) is neutral
albedo   29/29 material diffuse(s) decoded; 29 have Repetition/AlphaSharpness and are keyed by shipped <ID> for the CPU XZ bake
RenderOmission  terrain albedo detail: CPU bake follows shipped coverage, diffuse-alpha BlendSplat, and descriptor-order source-alpha RGB blending, but uses XZ instead of slope-driven triplanar and mip-0 manual bilinear sampling instead of the FXO anisotropic sampler with -0.5 LOD bias; runtime FXO variant/target-page behavior is not verified (terrain_baking.fx:285-303,317-363; defines.fxh:257-263)
RenderOmission  terrain normals: computed from rd3d Terrain/CoarseHeightMap (2 texel(s) per world unit) with the shipped csComputeNormalMap kernel (terrain_compress.fx:297-304); the engine instead samples a BC5 node normal page derived from the .ctt height at page resolution, so this normal is smoother than the engine's
RenderOmission  shadows: the engine's single 2048^2 RT_SHADOW_DEPTH with screen-space partitions is not implemented (docs/anno1800/ANNO1800-15-SHADOWS.md)
RenderOmission  vegetation fade: PropFadeDistanceMultiplier / ObjectViewDistance fade (docs/anno1800/ANNO1800-11-VEGETATION.md) is not applied; all instances draw
water    shallow (0.186, 0.875, 0.93)  deep (0.078, 0.227, 0.396)  ViewDepth 27.9  from data/config/engine/ambientsettings/local/south_america_caribic_01.xml
RenderOmission  water: the engine's FFT waves, reflection/refraction and 64^2 sky scattering cube (docs/anno1800/water/ANNO1800-WATER.md) are not implemented; the water is a flat deep-colour quad
normals  155343/155343 vertex/vertices from the height-field gradient, 0 outside the field (kept the .tmc vertex normal)
albedo   75762/155343 vertex/vertices from the material map, 79581 underwater (water ramp), 0 magenta sentinel (zero weight 0, no decoded colour 0)
framing  center (160, 4.197, 160)  radius 193.111  from 155,343 built vertex/vertices (whole island, not the resident set)
framing  shipped island footprint (0, 0) .. (320, 320)  built geometry covers only part of it (the framing follows the built geometry)
stream   9 spatial chunk(s) over 3x3 tiles of 128 WS (finest page span), 9,583,600 B total, 238,913 triangle(s)
stream   working set 9,583,600 B; engine residency budget 80 MiB (0x14f9937f0)
terrain  13 page(s), 4266 chunk(s), 155,343 vertices, 238,913 triangles
bounds   min (24, -13.121, 24)  max (296, 21.516, 296)
tint     atlas 1536x1536  9 page(s)  9 tile(s) filled  0 tile(s) missing  encoded mean (0.507, 0.497, 0.507)  (128 = neutral)
water    deep (0.078, 0.227, 0.396)  from data/config/engine/ambientsettings/local/south_america_caribic_01.xml <Water><WaterColorDeep>  plane -320..640 x -320..640  (viewer margin: one grid width; the engine ocean is unbounded)
RenderOmission  prop glow: GLOW_ENABLED is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
RenderOmission  prop emissive: cEmissiveColor is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
RenderOmission  prop normals: the packed decode 2*b/255-1 is inferred from the shipped normals (mean dot(vertexN, faceN) 0.876, vs 0.639 for 2*b/127-1); no address and no shipped prop vertex shader was found, so the divisor 255 is UNKNOWN
RenderOmission  prop cutout: cAlphaRef is a shipped .prp field with no engine reader found (full-image scan of Anno1800.exe, ASCII + UTF-16LE, 0 hits); threshold used as authored
props    PropGrid 87 prop file(s), 84 descriptor(s), 84 .rdm mesh(es), 17,767 instance(s)
props    90,329 unique vertices / 77,212 triangles; instance-weighted 13,044,552 vertices / 9,722,336 triangles
props    diffuse 84 resolved, 0 missing (psd -> <stem>_0.dds)
props    material index: 0 prop(s) bound a non-zero mesh-instance material, 0 out of range
RenderOmission  object placement: this viewer draws the island rd3d.data PropGrid only; session GameObjectManager/ObjectGroups placements and cfg/ifo/bfg building-model loading are not implemented (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md; docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md)
RenderOmission  prop shading: .prp normal maps, glow, the Plant foliage mask (COLOR0) and terrain integration are not applied (docs/anno1800/ANNO1800-12-PROPS-RENDER.md)
props    terrain height 641x641 from Terrain/CoarseHeightMap in data/sessions/islands/pool/colony01/colony01_m_06/colony01_m_06.a7m|rd3d.data; 2 texel(s) per world unit, 0.00390625 world unit(s) per raw step, world extent 320 x 320
props    AdaptTerrainHeight 3500 instance(s): 3500 moved so the lowest vertex sits at the sampled height (instance delta -0.794 .. 8.8; 1969 already within 0.25), 0 left at their stored Y (no sample at the origin), 0 left as-is (no decoded vertices or a non-finite transform)
props    AdaptTerrainHeight base: the mesh's lowest local vertex is placed at the sampled height, computed from the vertices (-1.885 .. 0.008 local Y; the .rdm header BoundsMin.Y agrees to 0) through the instance's own scale and rotation
RenderOmission  prop terrain height: 3500 of 3500 AdaptTerrainHeight instance(s) snapped per INSTANCE — the whole instance is translated once so the mesh's LOWEST local vertex (through its scale and rotation) sits at the height sampled at the instance origin (Terrain/CoarseHeightMap, bilinear per cLinearClampSampler in data/shaders/include/functions_terrain.fxh:216-224) — where the engine snaps per VERTEX, each vertex taking the height at its own XZ (AdjustToTerrainHeight, functions_terrain.fxh:295-303), so the whole base stays flat at the origin's height instead of following the slope
RenderOmission  prop terrain height: the engine's per-instance object-space pivot offset positionY_OS (prop_simple_pbr.fx:142) is not available to the viewer and is taken as 0, so an instance authored above the sampled height — a prop stacked on another prop — is pulled down onto the terrain surface instead of keeping its authored offset
NOT FOUND  props: 3 unresolved
           data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
           data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_02.prp: descriptor NOT FOUND
           data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp: descriptor NOT FOUND
camera   default preset 9  eye-focus distance 60, pitch 0.875 rad, vertical FOV 0.55 rad  from data/config/game/camera.xml
RenderOmission  camera pitch sign: the binary camera-config reader stores -Pitch; using XML Pitch as positive viewer eye elevation is inferred (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md §5)
RenderOmission  camera azimuth: camera.xml has no yaw and the running game's camera state is unavailable; viewer starts at the neutral yaw (0)
framing  camera distance 60 (terrain sphere-fit 711.152) for 1280x720 at 0.55 rad vertical FOV; prop bounds not included
shade    terrain and props: ambient and sun from the engine's own include/functions_pbr_lighting.fxh - :74 GetAmbientLighting (EnvIrradiance * albedo * cLgtAmbient * ao) and :336 GetAnalyticalLighting (PI * albedo * cLgtDiffuse * max(0.0001, N.L) * ao), with lightDirWS = -cLgtDirection (functions_lighting_base.fxh:1006) and radiance = shadow * cLgtDiffuse (:1005, shadow = 1 because the shadow map is not implemented)
RenderOmission  shade: EnvIrradiance (functions_pbr_lighting.fxh:352-359) takes the engine's non-complex branch, float3(0.30, 0.37, 0.40), because the two prefiltered diffuse cubemaps (cPrefilteredDiffuseCube0/1) are not loaded
RenderOmission  shade: no specular term - GetAnalyticalLighting's D_GGX/Vis_Schlick/Fresnel_Schlick_Spherical (:322-330) needs the terrain gloss/roughness and the specular environment cube, neither of which the viewer has
post     cDarkeningFactor = 1.0  verified at 0x141ee6030 (renderer.c:483140-483151, no build grid)
RenderOmission  post gamma: cGammaAdjust (constants.fxh:144, cbPerFrame+0x1a0) is 1.0 in the render-target branch (0x141e678a0, renderer.c:402077-402086); the other branch (fVar41/((*(float*)(device+0x34)-1)+fVar41), fVar41 = +/-1) needs a runtime device field that cannot be read without attaching a debugger, so the identity is used
post     bloom: 3 x half-res R11G11B10F bright targets, Bright -> BlurH -> BlurV -> BlurHWide -> BlurVWide -> BloomCombineAA (default.pfx:12-41, posteffect_aa_bloom.fx:517-601); no mip chain
RenderOmission  bloom: viewer keeps cUseEyeAdaptation=0 and the neutral exposure 1.0; FUN_141e98260 adds DISABLE_EYE_ADAPTATION=1 when absent, but its effect-specific define path is unresolved; cbHistogram settings at CRenderEngine+0x338..+0x358 remain unknown (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6)
RenderOmission  bloom: g_ColorInput's DXGI format is UNKNOWN (default.pfx:7 binds it by name; docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 1.5), so the scene colour target is R16G16B16A16_FLOAT - the neutral HDR container the combine needs for the scene-alpha bloom mask (posteffect_aa_bloom.fx:438-440)
RenderOmission  bloom: the combine's cFilmicToneMapEnabled branch (posteffect_aa_bloom.fx:452-455, FilmicToneMapping) has no recovered producer, so it is not applied; only cExposure + ToneMappingLite run (:473-478)
RenderOmission  bloom: the combine reads no stencil (the viewer has no stencil buffer), so the shipped `(stencil & CIRCLE_INTERSECTION_AREA_REF) == 0` gate at :458 is always true and cDarkeningFactor is applied to every pixel
props    84 GPU mesh(es), 29/29 diffuse texture(s), 90,329 vertices
RenderOmission  colour grading: the shipped 32^3 LUT (posteffect_colorgrade.fx:38-60, run after BloomCombineAA at default.pfx:171) did not resolve (no LUT path), so it is NOT sampled and the tone-mapped image is passed through ungraded
noise    32x32 R8_UNORM  from data/graphics/effects/noise/blue_noise_32_0.dds  cBlueNoiseTex (posteffect_aa_bloom.fx:98 TEXELFETCH .r, & 31)
bloom    cBloomBias 1.8  cBloomBrightness 0.2  cPostBlur 0  from data/config/engine/ambientsettings/local/south_america_caribic_01.xml
failure  data/graphics/effects/failure/failure_config.cfg
failure  mesh data/graphics/effects/failure/failure_mesh.rdm  24 vertices / 12 triangles  format P4h_N4b_G4b_B4b_T2h
failure  texture data/graphics/effects/failure/failure_texture_0.dds  256x256  BC7_UNorm
failure  center (0, 0.75, 0)  extent (0.75, 0.75, 0.75)  radius 1.299038
failure  cDiffuseColor (1, 1, 1)  cAlphaRef 0.5  ShaderID 8
failure  .rdm bounds center (0, 0.75, 0)  half extent (0.75, 0.75, 0.75)
failure  20 instance(s) at assets the prop loader reports missing; F4 or --failure-markers draws the marker (off by default)
failure  marker at (229.699, -1.95, 165.986)  scale (0.335, 0.335, 0.335)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
failure  marker at (230.105, -1.95, 165.821)  scale (0.295, 0.295, 0.295)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp: descriptor NOT FOUND
failure  marker at (229.684, -1.95, 166.265)  scale (0.272, 0.272, 0.272)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
failure  marker at (231.54, -1.95, 167.827)  scale (0.313, 0.313, 0.313)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
failure  marker at (230.807, -1.95, 167.762)  scale (0.31, 0.31, 0.31)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
failure  marker at (230.694, -1.95, 166.408)  scale (0.326, 0.326, 0.326)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp: descriptor NOT FOUND
failure  marker at (230.111, -1.95, 167.123)  scale (0.256, 0.256, 0.256)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_01.prp: descriptor NOT FOUND
failure  marker at (227.94, -1.95, 166.304)  scale (0.315, 0.315, 0.315)  data/graphics/props/terrain_props/rocks/rocks_coast/rock_coast_03.prp: descriptor NOT FOUND
sky      data/config/engine/ambientsettings/global/south_america_caribic.xml at t = 0.447917 (local <Time>)
sky      cScatteringZenithColor  (0.1141, 0.4061, 0.5546)  HorizonColor (1.0309, 1.3306, 1.5008)  HorizonFalloff 8.7288
sky      scattering colours are uploaded linear (graph x variance) and gamma-encoded by the same PostEffect tail as terrain and water (posteffect_aa_bloom.fx:465 LinearToGamma), which is what the engine's post pass does; the gamma-at-upload variant of docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2.3 does not apply to this shader
scattering cScatteringFactor 1  from data/config/engine/ambientsettings/local/south_america_caribic_01.xml <Atmosphere><SlopeScatteringFactor> (read into CAmbientSettings+0x750 by 0x141c6e030)
RenderOmission  atmosphere: mapping CAmbientSettings+0x750 to cbScattering+0x60 is INFERRED from the matching SlopeScatteringFactor/cScatteringFactor names; the consumer copy was not located
RenderOmission  atmosphere: cLgtDirection (the clamped light direction, cbPerFrame+0x130) has no recovered clamp; cLgtDirectionUncapped is used for both the sun term and the scattering, which is what the scattering shader does (functions_scattering.fxh:19)
RenderOmission  atmosphere: props draw no aerial perspective - the prop root signature carries no cbScattering and the prop pixel shader runs only the lighting half; the terrain path applies functions_scattering.fxh:99-128 in full
RenderOmission  atmosphere: cScatteringRelativeCameraHeight / cScatteringCameraHeightFactor not found (0 / 1)
RenderOmission  atmosphere: cScatteringSunCosOuterAngle / SunFalloff / SunFactor not found (sun disc omitted, SunFactor = 0)
RenderOmission  atmosphere: cDayNight / cTimeOfDay - the producer is the session clock, which the viewer does not model; <Time> goes into cTimeOfDay.x and the neutral day identity (IsDay 1, day value 1, night value 0) is uploaded
RenderOmission  sky cloud box - cCloudBoxSparse/Dense + cSkyBoxNight not implemented, so psSkyBox's lerp toward skyBoxColor (sky.fx:225) collapses to the atmosphere colour
RenderOmission  clear colour - engine value not found (the sky pass covers every pixel: sky.fx:198-212 projects w = z_view and z = w - 0.0001, sbSky is ZFunc LESS / ZWrite FALSE at sky.fx:247-254, and the depth clear is 1.0 at 0x141d60fda); cleared to 0,0,0,1
sky      1225 vertex / 2304 triangle unit sphere, drawn as directions (sky.fx:198-212)
RenderOmission  sky sphere tessellation - the engine's sphere generator was not recovered; a 48x24 UV sphere is drawn (the direction is normalised per vertex and per pixel, so only the interpolation changes)
stream   camera-driven residency: 9/9 chunk(s), 9,583,600/83,886,080 B, peak 9,583,600 B, 0 eviction(s)
DX12  1280x720  non-clear 921,600/921,600 (100.0 %)  154 ms
screenshot  C:\Users\vadim\AppData\Local\Temp\opencode\IslandEditorRenderFix\camera-config-visual\colony01_m_06.png  2,316,988 B
```

### colony03_a01_01

```
island   colony03_a01_01  144 mesh page(s)  232 height page(s)
quality  preset UltraHigh  from engine.ini RenderEngine.QualitySetting
terrain  grid 10240x10240  node 32  page 512  cluster 32  unit 0.03125  levels 10  minMeshLevel 2  tintPage 512
quality  Low       view 450  LOD 0/0/40/110/375
quality  Medium    view 500  LOD 0/20/40/130/425
quality  High      view 550  LOD 20/40/70/150/450
quality  VeryHigh  view 650  LOD 20/50/90/180/525
quality  UltraHigh view 750  LOD 30/60/100/200/600
quality  tier UltraHigh -> finest reachable LOD = 0, MinMeshLevel heuristic = 2
lod      start level 2 (from the finest page level 2; engine LOD 0 has no mesh pages)
lod      finest level 2  grid 80x80  node 4 WS  page span 128 WS  node tiles 80x80  page tiles 3x3  atlas world 384x384
placement  11/11 page(s) start inside their (x,y) band  ->  vertex x/z are island-grid coordinates, no page offset added
lod coverage bounds  6400 node tile(s): 1988 touched by level 2 chunk bounds, 408 by coarser chunk bounds (5 page(s)), 4004 with no selected chunk bounds
RenderOmission  terrain coverage: 4004 node tile(s) have no selected mesh-chunk bounds; the page data does not establish whether these are intended water/shoreline or missing ground, and no terrain is synthesized
lod levels emitted 6: 2, 4, 5, 6, 7, 8  (skirt triangles are only dropped when this is a single level)
light    (0.0271, 0.6293, 0.7767)  from data/config/engine/ambientsettings/local/DLC03_01.xml <LightDirection> (negated: shipped vector points along travel)
material map  640x640  block 2  ids 102400/102400  alphas 409600/409600  grid 10240x10240  unit 0.0313
material map  non-zero id blocks 102400/102400  non-zero alpha texels 409600/409600
material set  data/dlc03/config/engine/material_sets/arctic_01.xml  29 material(s)  (rd3d Terrain/MaterialSetFileName)
Cliff  layer data/dlc03/graphics/landscape/terrain/arctic/p_mountain_01_diff_0.dds  256x256  tiling 4  sharpness 5  slope 0.2
Cliff  layer mean (0.242, 0.256, 0.251)  alpha mean 0.201
Grit   layer data/dlc03/graphics/landscape/terrain/arctic/p_grit_01_diff_0.dds  256x256  tiling 4  sharpness 5  slope 0.2
Grit   layer mean (0.876, 0.887, 0.897)  alpha mean 0.41
coverage grit/cliff 640x640 from 160x160 BC5 block(s) in data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m|rd3d.data  grit 24.0 % of texel(s) non-zero  cliff 11.0 %  uv = worldXZ / (320, 320) mirror-sampled
albedo   28 texture(s) decoded by D3D12 (the engine's own block decoder)
material set  28 terrain layer(s); 1 object entr(y/ies) in the same set are not terrain and were skipped
light    ambient (1.131, 2.119, 3.015)  diffuse (2.074, 1.946, 1.787)  from DLC03_Global_01 at t=0.447917 (pow(graph*variance,2.2))
normals  height field 641x641 from data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m|rd3d.data  2 texel(s) per world unit (0.5 WS per texel)  kernel = csComputeNormalMap forward difference (terrain_compress.fx:297-304)
albedo   baked 1024x1024 material composite (per-material coverage/alpha-over; XZ projection; engine triplanar omitted)
albedo   grit/cliff layer applied: cliff 4/1,048,576 texel(s) (mean weight 0, max 0.404, mean N.y 0.71)  grit 138,438/1,048,576 texel(s) (mean weight 0.0839, max 1, mean N.y 0.83)
tint     per-channel YCC decode applied (UncompressTintColor, functions_terrain.fxh:95-126); (128,128,128) is neutral
albedo   28/28 material diffuse(s) decoded; 28 have Repetition/AlphaSharpness and are keyed by shipped <ID> for the CPU XZ bake
RenderOmission  terrain albedo detail: CPU bake follows shipped coverage, diffuse-alpha BlendSplat, and descriptor-order source-alpha RGB blending, but uses XZ instead of slope-driven triplanar and mip-0 manual bilinear sampling instead of the FXO anisotropic sampler with -0.5 LOD bias; runtime FXO variant/target-page behavior is not verified (terrain_baking.fx:285-303,317-363; defines.fxh:257-263)
RenderOmission  terrain normals: computed from rd3d Terrain/CoarseHeightMap (2 texel(s) per world unit) with the shipped csComputeNormalMap kernel (terrain_compress.fx:297-304); the engine instead samples a BC5 node normal page derived from the .ctt height at page resolution, so this normal is smoother than the engine's
RenderOmission  shadows: the engine's single 2048^2 RT_SHADOW_DEPTH with screen-space partitions is not implemented (docs/anno1800/ANNO1800-15-SHADOWS.md)
RenderOmission  vegetation fade: PropFadeDistanceMultiplier / ObjectViewDistance fade (docs/anno1800/ANNO1800-11-VEGETATION.md) is not applied; all instances draw
water    shallow (0.58, 0.98, 1)  deep (0.09, 0.157, 0.224)  ViewDepth 6.2  from data/config/engine/ambientsettings/local/DLC03_01.xml
RenderOmission  water: the engine's FFT waves, reflection/refraction and 64^2 sky scattering cube (docs/anno1800/water/ANNO1800-WATER.md) are not implemented; the water is a flat deep-colour quad
normals  87746/87746 vertex/vertices from the height-field gradient, 0 outside the field (kept the .tmc vertex normal)
albedo   43900/87746 vertex/vertices from the material map, 43846 underwater (water ramp), 0 magenta sentinel (zero weight 0, no decoded colour 0)
framing  center (148, 7.637, 172)  radius 143.77  from 87,746 built vertex/vertices (whole island, not the resident set)
framing  shipped island footprint (0, 0) .. (320, 320)  built geometry covers only part of it (the framing follows the built geometry)
stream   6 spatial chunk(s) over 3x3 tiles of 128 WS (finest page span), 4,841,344 B total, 121,255 triangle(s)
stream   working set 4,841,344 B; engine residency budget 80 MiB (0x14f9937f0)
terrain  11 page(s), 2011 chunk(s), 87,746 vertices, 121,255 triangles
bounds   min (48, -18.242, 72)  max (248, 33.516, 272)
NOT FOUND  tint data/dlc03/sessions/islands/pool/colony03_a01_01/_gamedata/colony03_a01_01/tintmaps/2/0x0.dds
NOT FOUND  tint data/dlc03/sessions/islands/pool/colony03_a01_01/_gamedata/colony03_a01_01/tintmaps/2/1x0.dds
tint     atlas 1536x1536  4 page(s)  4 tile(s) filled  2 tile(s) missing  encoded mean (0.501, 0.509, 0.514)  (128 = neutral)
water    deep (0.09, 0.157, 0.224)  from data/config/engine/ambientsettings/local/DLC03_01.xml <Water><WaterColorDeep>  plane -320..640 x -320..640  (viewer margin: one grid width; the engine ocean is unbounded)
RenderOmission  prop cutout: cAlphaRef is a shipped .prp field with no engine reader found (full-image scan of Anno1800.exe, ASCII + UTF-16LE, 0 hits); threshold used as authored
RenderOmission  prop normals: the packed decode 2*b/255-1 is inferred from the shipped normals (mean dot(vertexN, faceN) 0.876, vs 0.639 for 2*b/127-1); no address and no shipped prop vertex shader was found, so the divisor 255 is UNKNOWN
RenderOmission  prop glow: GLOW_ENABLED is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
RenderOmission  prop emissive: cEmissiveColor is a shipped .prp field with no engine reader found (full-image scan, 0 hits); parsed but no pass consumes it
props    PropGrid 42 prop file(s), 42 descriptor(s), 42 .rdm mesh(es), 1,975 instance(s)
props    66,448 unique vertices / 68,772 triangles; instance-weighted 1,299,807 vertices / 992,461 triangles
props    diffuse 42 resolved, 0 missing (psd -> <stem>_0.dds)
props    material index: 0 prop(s) bound a non-zero mesh-instance material, 0 out of range
RenderOmission  object placement: this viewer draws the island rd3d.data PropGrid only; session GameObjectManager/ObjectGroups placements and cfg/ifo/bfg building-model loading are not implemented (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md; docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md)
RenderOmission  prop shading: .prp normal maps, glow, the Plant foliage mask (COLOR0) and terrain integration are not applied (docs/anno1800/ANNO1800-12-PROPS-RENDER.md)
props    terrain height 641x641 from Terrain/CoarseHeightMap in data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m|rd3d.data; 2 texel(s) per world unit, 0.00390625 world unit(s) per raw step, world extent 320 x 320
props    AdaptTerrainHeight 12 instance(s): 12 moved so the lowest vertex sits at the sampled height (instance delta 0.008 .. 3.548; 7 already within 0.25), 0 left at their stored Y (no sample at the origin), 0 left as-is (no decoded vertices or a non-finite transform)
props    AdaptTerrainHeight base: the mesh's lowest local vertex is placed at the sampled height, computed from the vertices (-1.255 .. 0 local Y; the .rdm header BoundsMin.Y agrees to 0) through the instance's own scale and rotation
RenderOmission  prop terrain height: 12 of 12 AdaptTerrainHeight instance(s) snapped per INSTANCE — the whole instance is translated once so the mesh's LOWEST local vertex (through its scale and rotation) sits at the height sampled at the instance origin (Terrain/CoarseHeightMap, bilinear per cLinearClampSampler in data/shaders/include/functions_terrain.fxh:216-224) — where the engine snaps per VERTEX, each vertex taking the height at its own XZ (AdjustToTerrainHeight, functions_terrain.fxh:295-303), so the whole base stays flat at the origin's height instead of following the slope
RenderOmission  prop terrain height: the engine's per-instance object-space pivot offset positionY_OS (prop_simple_pbr.fx:142) is not available to the viewer and is taken as 0, so an instance authored above the sampled height — a prop stacked on another prop — is pulled down onto the terrain surface instead of keeping its authored offset
camera   default preset 9  eye-focus distance 60, pitch 0.875 rad, vertical FOV 0.55 rad  from data/config/game/camera.xml
RenderOmission  camera pitch sign: the binary camera-config reader stores -Pitch; using XML Pitch as positive viewer eye elevation is inferred (docs/anno1800/ANNO1800-18-CAMERA-WINDOW-INPUT.md §5)
RenderOmission  camera azimuth: camera.xml has no yaw and the running game's camera state is unavailable; viewer starts at the neutral yaw (0)
framing  camera distance 60 (terrain sphere-fit 529.447) for 1280x720 at 0.55 rad vertical FOV; prop bounds not included
shade    terrain and props: ambient and sun from the engine's own include/functions_pbr_lighting.fxh - :74 GetAmbientLighting (EnvIrradiance * albedo * cLgtAmbient * ao) and :336 GetAnalyticalLighting (PI * albedo * cLgtDiffuse * max(0.0001, N.L) * ao), with lightDirWS = -cLgtDirection (functions_lighting_base.fxh:1006) and radiance = shadow * cLgtDiffuse (:1005, shadow = 1 because the shadow map is not implemented)
RenderOmission  shade: EnvIrradiance (functions_pbr_lighting.fxh:352-359) takes the engine's non-complex branch, float3(0.30, 0.37, 0.40), because the two prefiltered diffuse cubemaps (cPrefilteredDiffuseCube0/1) are not loaded
RenderOmission  shade: no specular term - GetAnalyticalLighting's D_GGX/Vis_Schlick/Fresnel_Schlick_Spherical (:322-330) needs the terrain gloss/roughness and the specular environment cube, neither of which the viewer has
post     cDarkeningFactor = 1.0  verified at 0x141ee6030 (renderer.c:483140-483151, no build grid)
RenderOmission  post gamma: cGammaAdjust (constants.fxh:144, cbPerFrame+0x1a0) is 1.0 in the render-target branch (0x141e678a0, renderer.c:402077-402086); the other branch (fVar41/((*(float*)(device+0x34)-1)+fVar41), fVar41 = +/-1) needs a runtime device field that cannot be read without attaching a debugger, so the identity is used
post     bloom: 3 x half-res R11G11B10F bright targets, Bright -> BlurH -> BlurV -> BlurHWide -> BlurVWide -> BloomCombineAA (default.pfx:12-41, posteffect_aa_bloom.fx:517-601); no mip chain
RenderOmission  bloom: viewer keeps cUseEyeAdaptation=0 and the neutral exposure 1.0; FUN_141e98260 adds DISABLE_EYE_ADAPTATION=1 when absent, but its effect-specific define path is unresolved; cbHistogram settings at CRenderEngine+0x338..+0x358 remain unknown (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §6)
RenderOmission  bloom: g_ColorInput's DXGI format is UNKNOWN (default.pfx:7 binds it by name; docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 1.5), so the scene colour target is R16G16B16A16_FLOAT - the neutral HDR container the combine needs for the scene-alpha bloom mask (posteffect_aa_bloom.fx:438-440)
RenderOmission  bloom: the combine's cFilmicToneMapEnabled branch (posteffect_aa_bloom.fx:452-455, FilmicToneMapping) has no recovered producer, so it is not applied; only cExposure + ToneMappingLite run (:473-478)
RenderOmission  bloom: the combine reads no stencil (the viewer has no stencil buffer), so the shipped `(stencil & CIRCLE_INTERSECTION_AREA_REF) == 0` gate at :458 is always true and cDarkeningFactor is applied to every pixel
props    42 GPU mesh(es), 21/21 diffuse texture(s), 66,448 vertices
lut      32^3 R8G8B8A8_UNORM  from data\graphics\effects\color_grading\colony03_lut_02.png <LUTTexturePath>  chart (0,0)-(1024,32) copied verbatim; sampled at the end of the post tail (t3 terrain/water, t1 props)
lut      cLUTWeights = (1.0, 0.0, 0.0)  cUsedLUTTextures = 1  from the ambient-area blend (0x141ee7980 renderer.c:484364-484389; 0x141e43a90 renderer.c:378139-378153)  ->  originalWeight 0, the LUT replaces the colour
noise    32x32 R8_UNORM  from data/graphics/effects/noise/blue_noise_32_0.dds  cBlueNoiseTex (posteffect_aa_bloom.fx:98 TEXELFETCH .r, & 31)
bloom    cBloomBias 1.8  cBloomBrightness 0.65  cPostBlur 0  from data/config/engine/ambientsettings/local/DLC03_01.xml
sky      data/config/engine/ambientsettings/global/DLC03_Global_01.xml at t = 0.447917 (local <Time>)
sky      cScatteringZenithColor  (0.2644, 0.6165, 0.827)  HorizonColor (1.7546, 1.8, 1.7872)  HorizonFalloff 4.1038
sky      scattering colours are uploaded linear (graph x variance) and gamma-encoded by the same PostEffect tail as terrain and water (posteffect_aa_bloom.fx:465 LinearToGamma), which is what the engine's post pass does; the gamma-at-upload variant of docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2.3 does not apply to this shader
scattering cScatteringFactor 1  from data/config/engine/ambientsettings/local/DLC03_01.xml <Atmosphere><SlopeScatteringFactor> (read into CAmbientSettings+0x750 by 0x141c6e030)
RenderOmission  atmosphere: mapping CAmbientSettings+0x750 to cbScattering+0x60 is INFERRED from the matching SlopeScatteringFactor/cScatteringFactor names; the consumer copy was not located
RenderOmission  atmosphere: cLgtDirection (the clamped light direction, cbPerFrame+0x130) has no recovered clamp; cLgtDirectionUncapped is used for both the sun term and the scattering, which is what the scattering shader does (functions_scattering.fxh:19)
RenderOmission  atmosphere: props draw no aerial perspective - the prop root signature carries no cbScattering and the prop pixel shader runs only the lighting half; the terrain path applies functions_scattering.fxh:99-128 in full
RenderOmission  atmosphere: cScatteringRelativeCameraHeight / cScatteringCameraHeightFactor not found (0 / 1)
RenderOmission  atmosphere: cScatteringSunCosOuterAngle / SunFalloff / SunFactor not found (sun disc omitted, SunFactor = 0)
RenderOmission  atmosphere: cDayNight / cTimeOfDay - the producer is the session clock, which the viewer does not model; <Time> goes into cTimeOfDay.x and the neutral day identity (IsDay 1, day value 1, night value 0) is uploaded
RenderOmission  sky cloud box - cCloudBoxSparse/Dense + cSkyBoxNight not implemented, so psSkyBox's lerp toward skyBoxColor (sky.fx:225) collapses to the atmosphere colour
RenderOmission  clear colour - engine value not found (the sky pass covers every pixel: sky.fx:198-212 projects w = z_view and z = w - 0.0001, sbSky is ZFunc LESS / ZWrite FALSE at sky.fx:247-254, and the depth clear is 1.0 at 0x141d60fda); cleared to 0,0,0,1
sky      1225 vertex / 2304 triangle unit sphere, drawn as directions (sky.fx:198-212)
RenderOmission  sky sphere tessellation - the engine's sphere generator was not recovered; a 48x24 UV sphere is drawn (the direction is normalised per vertex and per pixel, so only the interpolation changes)
stream   camera-driven residency: 6/6 chunk(s), 4,841,344/83,886,080 B, peak 4,841,344 B, 0 eviction(s)
DX12  1280x720  non-clear 921,600/921,600 (100.0 %)  77 ms
screenshot  C:\Users\vadim\AppData\Local\Temp\opencode\IslandEditorRenderFix\camera-config-visual\colony03_a01_01.png  999,349 B
```

