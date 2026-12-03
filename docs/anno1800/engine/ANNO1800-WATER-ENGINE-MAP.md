# Anno 1800 water: every file, reader, producer and input, by engine layer

Anno 1800 only (Anno1800.exe). Built 2026-11-30 by Claude from the game data and the exe, after
`SequenceCore --water-read` (all 301 islands, 116 ambient documents), the water-term scan of the exe
(`ext_refs.py --substring`, 25 water file paths), the water debugger (`--water-debug`) and today's decodes.

Labels: **PROVEN** (exe code / shipped file), **INFERRED** (reason given), **UNKNOWN**, **MISSING** (the engine has it,
the viewer does not). Viewer status: EXACT / CLOSE / APPROXIMATE / MISSING / UNKNOWN.
Layers: data -> reader -> caller -> resolver -> cache -> loader -> fallback -> consumer.

## A. Files and documents

| # | data | reader | caller | resolver | cache | loader | fallback | consumer | viewer |
|---|---|---|---|---|---|---|---|---|---|
| A1 | ambient `<Water>` (11 tags) in `data/config/engine/ambientsettings/**.xml` | `sub_141c70b20` PROVEN (state dwords 0x2cc..0x2d8) | ambient load: document enumeration **UNKNOWN** | none (document path) | CAmbientSettings state | FileDB/XML | missing tag keeps previous/default value PROVEN (16 docs miss one) | cbWater, cbOceanFFT, cbHeightMapInit | EXACT read; enumeration UNKNOWN |
| A2 | `WeatherFeature` GUID 140832, `WeatherPresets` → preset → `Wind`; ambient `<WindStrength>` | `sub_142129050` / `sub_14fcf4860`; ambient `sub_141c70b20` | - | - | weather `+0x2C/+0x30` live wind | - | scheduled, blended random angle offset added to the render-session base angle | cbPerFrame.cWindDirection, Phillips spectrum | APPROXIMATE: viewer uses authored `<WindDirection>` or initial `(1,0)` |
| A3 | `data/config/engine/underwater/underwater.xml` | `sub_141dedaa0` PROVEN | `0x145202648` literal | textures via `sub_141ebca50` mode 3 | texture manager | split `_N.dds` | resolver fallback `G+0x70` | underwater pass | read EXACT (7 objects, 4 heightmaps, 6 ground textures) |
| A4 | island WaterInfos grid (`rd3d.data`/`gamedata.data`) | island document reader | session load | - | session grid, pre-filled (1,1,0,0) `0x141d18d70` PROVEN | upload RGBA8 | session fill | `cWaterInfoMap` (ocean, inland, terrain, effects) | CLOSE: island block + one-texel fill ring (session grid built by the viewer) |
| A5 | island WaterFlow grid | same | same | - | session fill (127,127,255,0) `0x141d18ed3` PROVEN | upload RGBA8 | session fill | `cWaterFlowMap` | CLOSE (as A4) |
| A6 | River / Lake splines (`BezierCurve` p/i/o/w/u0) | island document | - | - | - | strip builder `FUN_141e3fff0`, tessellator `0x141fb71d0` PROVEN | spline < 2 width knots skipped, counted | inland passes `RiverDefault` / `LakeDefault` | CLOSE: leaf endpoints only (control points INFERRED) |
| A7 | Coastline splines | island document | - | - | - | gameplay shoreline, no water mesh PROVEN | - | gameplay | EXACT (not drawn, as in the engine) |
| A8 | 11 water textures (table below) | - | `sub_141ec3510` (water object +0x88..+0x1d8) PROVEN | `sub_141ebca50` PROVEN | texture manager `TM+0x48` | `%ls_%u.dds` `sub_141ec11f0`, slice `sub_141ec1750` | `G+0x70` (path UNKNOWN) | see table | EXACT resolver; per texture below |
| A9 | `waves_small_xz.dds`, `waves_small_y.dds` | - | `0x141d16933` / `0x141d169a0` PROVEN | `sub_141ebca50` | TM | as named | - | `cSmallWaveDisplacementMapXZ/Y` | EXACT (512x512x48 BC6H) |
| A10 | noise `noise_tex_3_16.png`, `noise01.png`, `noise_3d.dds` | - | `0x141e6672b` / `0x141e6679a` / `0x141e66807` PROVEN | `sub_141ebca50` | TM | split / as named | - | `cNoiseTex` (psRiver), `cNoiseTex2` (physical waves, prop wind), `cNoiseTex3D` | EXACT (cNoiseTex2 uploaded since `9ebb450`) |
| A11 | water shaders: water_ocean, water_inland_water, water_cluster_flow, water_effects, water_physical_waves, water_reflection, underwater, underwater_builder, model_water, model_planet_water (+ constants_water/_inland_water.fxh) | shader loader | literal paths / ShaderID PROVEN | - | shader cache (`.fxo` by MD5 family) | compiled `.fxo` | - | the passes in C | EXACT for drawn passes; model_planet_water not used on islands |
| A12 | waterfall / spray effect configs (`data/graphics/effects/water/waterfall_*.cfg`) | particle-stream config reader | placement | `.cfg` resolver `0x141e59210` | - | - | - | particle passes | APPROXIMATE: fields kept but not interpreted (RO-WATER), age desync (RO-WATERFALL) |

Water textures by literal path (`sub_141ec3510`), resolved 11/11:

| file | object slot | shader input | viewer |
|---|---|---|---|
| caustics.dds | +0x88 | none (cWaterCausticsMap commented out) | EXACT (not bound, as in the shaders) |
| foam01.psd | +0x90 | cWaterFoamMap | EXACT |
| perlin_noise.dds | +0x98 | cPerlinNoiseTex | EXACT |
| rainsplash2_bump.dds | +0xa0 | cWaterRippleBumpMap | EXACT (read only when cRainDensity > 0) |
| duckweed.psd / _norm | +0xa8 / +0xb0 | cWaterDuckweedMap / NormMap (psLake) | EXACT |
| algae.psd / _norm | +0xb8 / +0xc0 | none (ComputeAlgae commented out) | EXACT (not bound) |
| particles_spray2.psd | +0x1d8 | cDiffuseMap0 of psWaterEffectsRender | EXACT: PROVEN - loader stores +0x1d8 (0x141ec3af8), sub_141d1ba30 binds [[0x1462bc748]+0x1d8] to handle +0x1b8 = "cDiffuseMap0" (sub_141d1bc80) |

## B. Runtime producers (engine passes that make water inputs)

| producer | engine | output | viewer |
|---|---|---|---|
| Ocean FFT chain (H0, spectrum, radix FFT, wrap-up) | shipped water_ocean.fx CS, schedule `sub_141d14ae0` PROVEN | cLargeWaveDisplacementMap | EXACT chain; shared to every consumer since `d58208d` |
| OceanGradients / OceanGradients2 + generate_mips | shipped CS | cLarge/SmallWaveGradientMap (6 mips) | CLOSE: mip dispatch timing is the viewer's |
| Physical waves | `csPhysicalWaves`, window `sub_141ec5e50`, map N = Water option (`0x14f8dc270`) PROVEN | cPhysicalWavesMap0/1 | CLOSE: the -0.26 test ray is PROVEN as the engine's (inverse view-projection [0x1462bc808]+0x318 = camera +0x310 = `sub_141fb2000`(view+0x150 x proj+0x210), p0 = NDC (0,0,0), p1 = NDC (-1,1,1) - the top-left far corner, not the screen centre; viewer `OceanSurfTestRayY` since 2026-12-02); format 0x1b = RF_R16G16B16A16F PROVEN (sub_141eeb3a0) |
| Sky cube | `RT_SKY_CUBEMAP` 64x64x6 3 mips `sub_141eae440`, sky.fx SkyCubeMap drawn by `sub_141da2760` PROVEN (section Sky below) | cSkyRenderTarget | EXACT: size/faces/mips/format, SkyQuadVB and cMtxSkyCubeFace read from the exe; face 3 (-Y) drawn once with pass p1 psSkyCubeMapGrey, the other faces every frame with p0 |
| Planar reflection | RT_REFLECTION_MAP_COLOR/DEPTH (`0x141ec3d44`), water_reflection.fx | cReflectionColorMap / DepthMap | CLOSE: blur viewport per mip INFERRED |
| Scene colour / depth copy | "Copy Default" | cColorBufferCopy / cDepthBufferCopy | EXACT |
| Cluster flow map | water_cluster_flow.fx (`FUN_141e41870`) | cInlandWaterClusterFlowTex | CLOSE: per-cluster maps as the engine (sub_141e41870 draws each cluster's type-1 rivers into its own target of size [tex+0xac] lo/hi 16 bits, origin cluster +0x30/+0x38, recip size +0xc8/+0xcc from sub_141e420b0), then one device call per cluster (vtable +0x150, (W,H), 1) = the viewer's single csDilateFlow; no csExpandFlow in the dumped map |
| Underwater builder | pass 33, gate `0x141da71d0` (session mask bit 13, set in a game session by `sub_1408947c0`); in this exe the pass only loads `underwater.xml` (singleton `0x1462bc700` never read, run-time slots are stubs) | cUnderwaterHeightMap = active session `+0xc0` object `+8` (`sub_141d1a460`) | CLOSE: a null `+8` binds the engine's D3D12 null Texture2D view (PROVEN, `sub_141d42eb0` / `sub_141d54590`) and the viewer binds that view; `+8` staying null is INFERRED (no writer found) - `RO-OCEAN-UNDERWATER`, section E |
| Underwater objects | `underwater.fx` Underwater, positions generated at run time (class 9) | - | MISSING: generator not traced |
| Prop visibility (building damping) | gameplay PROPGRID_MODIFY (0x7b) | cPropBlurredVisibilityTex | APPROXIMATE: uploaded from the island's PropVisibilityGrid; gameplay writes not modelled |
| Undiscovered mask | gameplay discovery | cUndiscoveredMask | EXACT for a fully discovered map (null view -> coverage 0) |
| Shadow map + taps | shadow pass; `psShadow2Obj(8,10)` offsets `cShadowSampleOffsets` | cShadowMap | EXACT: 16 Poisson offsets / map size, writer `0x141ea0830` |

## C. Constants

| constant | source | viewer |
|---|---|---|
| cbOceanFFT, cbHeightMapInit | ambient <Water> (copied to watermgr+0x140, then P[2], P[0x13..0x15,0x17] by sub_141d17630) + exe: writer sub_141d18260 - amplitude x [0x14550d410]=1e-8, seed x 10 (LEA/ADD at 0x141d1836d), minSize P[0x16] = [0x14550f82c]=1000 (init block 0x14550f820 via sub_141ec2550, never overwritten) | EXACT |
| cbWater colours/depths | ambient A1 | EXACT |
| cbWaterPhysicalWaves | `sub_141ec5e50` | EXACT formula |
| cbOceanFFTPerCall (patch origin, cUVBase) | `0x141d1af35..` | CLOSE: root, quadtree, seams recovered (section below); per-patch cull not reproduced |
| cWaterQuality | gameplay pollution | APPROXIMATE: 1 (clean), writer NOT FOUND |
| cWaterCausticsOffset | cbWater writer sub_141daaf70 (block 0x38 B, +0x00): (frac(t/1000*0.04), 0, frac(t/1000*0.04+0.5), frac(0.4)), t = [[0x1462bc7d0]+0x4d60]+0x34 ms; constants [0x14550df10] [0x14550d520] [0x14550d700] [0x14550d694] | PROVEN; viewer EXACT, constants read from Anno1800.exe |
| cbWater rest | same writer: +0x10/+0x1c colours pow(ambient this+0x164..0x178, 2.2); +0x30/+0x34 cWaterInfoCoord = 1/[[0x1462bc740]+8]+0x80]+0x8 / +0xc | PROVEN |
| cWaterInfoDebugMode | cbOceanFFT +0x44 = [[0x1462bc658]+0x44]; only writer 0x141c4d494 in the debug command handler 0x141c46150 (int argument -> float) | PROVEN 0 in normal play; viewer EXACT |
| cbOceanFFT (all) | writer sub_141daaf70 (0x141dab2a0..): amplitude P[5..7], texelLengthX2 P[0]*[0x14550d46c]*2, octave P[11..13], uvScale 1/(P[0]P[1]), gradient P[8..10], size P[3], uvOffset imm32 @0x141dab2f8, waveTime this+0x40, choppy P[2], gridLen [0x14550ded0]/P[0], displacementScale P[1]; P from .rdata 0x14550f780/f7e0/f1f0/d610/d894 | PROVEN; viewer reads every constant from Anno1800.exe |
| cWindDirection | A2 | APPROXIMATE |

## D. Open items (work order)

1. A1: the ambient document enumeration (which document the engine picks per session/region).
2. A2: the live wind scheduler and render command are decoded (section "Wind"). The viewer does not run the scheduler; a later writer to the base angle at `+0xbc8` remains unverified.
3. B: underwater object position generator (`underwater.fx`, class 9) and the height-map build dispatch. The null binding is decoded; whether the session ever populates the texture still needs runtime evidence.
4. ~~B: `cShadowSampleOffsets` writer~~ done: `0x141ea0830` (commit 45bbbae).
5. C: ocean cascade extent and dry-patch predicate decoded and ported. Remaining parity checks: session-wide placement, terrain-height input, and which viewport is active when the ocean builder runs in scaled/cropped modes.
6. ~~C: `cWaterQuality`, `cWaterCausticsOffset` writers~~ done: caustics (commit a3ea364); water quality = game state +0x4d2c / [0x14550dde8] (100) in `sub_141e678a0` - the percentage itself is pollution gameplay, NOT FOUND.
7. A12: waterfall/spray config fields and effect start time. Desync is `(ptr & 0xfff) % 37 / 37` of the effect's heap address (0x141cb48f0), so it cannot come from data; the viewer uses a labelled per-placement rule.
8. ~~B: cluster flow expand pass and per-cluster maps~~ done: per-cluster maps, one post call per cluster (row "Cluster flow map").

## Ocean patch cascade (Anno 1800, BN view_3)

| Item | Evidence | Status |
| --- | --- | --- |
| Root patch: minPatch = P[0]*P[1] = 4096 * 1/256 = 16 m (P = watermgr+0x4680, defaults sub_141d157b0 / .rdata 0x14550f780); size = nextPow2(trunc(far/16))*16; origin = eye.xz - fmod(eye.xz,16) - size/2; far = [0x1462bc808]+0x144 (copied to view+0x13C, view ctor 0x141c78f00 default 1000) | sub_141ec4e80 0x141ec4f58..0x141ec502a | PROVEN, viewer EXACT (Dx12Viewer.EngineOcean.cs) |
| Root water-grid level at record `+0x20` = `log2(clamp(floorPow2(trunc(size)), 8, 128)) - 3`. The root inlines the same formula as the child constructor. This field is separate from draw LOD at `+0x0c`. | `0x141ec5047`–`0x141ec50cb`; `sub_141e42170` for children, e.g. call at `0x141ec7b52` | PROVEN; viewer calls `OceanNodeGridLevel.For` for root and children when land culling runs |
| Quadtree: per patch, cull sub_141ec6e50 (9 points vs height grid); error = max over sample table 0x145206bcc of (size/128)^2*E[0x210]*E[0x224]/d^2 * screenW*screenH; split while error > [[0x1462bc5e8]+0x100] and size > minPatch; leaf level = steps of x4 until > threshold, clamped to watermgr+0x1fc - 2; leaf appended as a 36-byte record at +0x4658/+0x4660 | sub_141ec7a50, sub_141ec71b0 | PROVEN; threshold CEngineSettings+0x100 = 16.0 (ctor 0x141c34cd0 writes 32, Water applier 0x14f8dc270 overwrites 0xf13148ff^0xb0b148ff = 16 on every tier); E+0x210/+0x224 = projection m00/m11 (sub_141c79ff0 stores sub_141c6d430 at view+0x210); 16 Halton(2,3) samples .rdata 0x145206bc0..0x145206c40; levels = log2(cells) (0x141ec2c46..0x141ec2c60); screen area reads integer W/H at `+0x118/+0x11c` of `*[TLS+0x1560]+0x28`'s pointee (`0x141ec7ac3`–`0x141ec7ae5`). Viewer uses output width × height; equality under a scaled or cropped target still needs verification. |
| Patch cull sub_141ec6e50: world = [[0x1462bc740]+8] (null -> visible); 9 points of the patch tested against the session water-mask grid (+0x90, level table stride 0x30, mip = max(0, record[8]-1)) and island lookup sub_141dccad0/sub_141dd9610; all 9 on land -> culled; else view-box test sub_141fb4b90 of [x-P[2], -1, z-P[2]]..[x+s-1+P[2], 1, z+s-1+P[2]] (P[2] = 1.4) | sub_141ec6e50 | PROVEN; viewer implements both tests, using a water grid built over the loaded terrain |
| Records: 36 bytes {x, z, size, level, child[4] (-1 = culled), mip}; parents appended after children; draw walker sub_141d1aa10 draws records whose 4 children are all -1 | sub_141ec7a50 tail, sub_141d1aa10 | PROVEN, viewer EXACT (leaf = all children absent) |
| Seams sub_141ec76d0: neighbour = sub_141ec75e0 descent at minPatch/2 past each edge midpoint (L, R, -z, +z); code = neighbour cell / own cell > 3.999 -> 2, > 1.999 -> 1, when neighbour size > own*0.999; set = watermgr+0x200 + 24*((((level*3+L)*3+R)*3+B)*3+T) | sub_141ec76d0, sub_141ec75e0 | PROVEN, viewer EXACT |
| Index sets sub_141ec29b0: per level 0..levels-2 and edge divisors {cL, cL/2, cL/4}: entry {vcount, strip prims, strip start, vcount, list tris, list start}; inner strip sub_141ec6cb0 over [a?1:0, c?1:0]..[b?cL-1:cL, d?cL-1:cL]; stitched edge list sub_141ec6530 over [0,0]..[cL,cL]; one OceanIB | sub_141ec29b0, sub_141ec6cb0, sub_141ec6530 | PROVEN, viewer EXACT (2026-12-01: strip kept as a strip and the edge list as a list) |
| Draw walks `sub_141d1a460` -> `sub_141d1aa10(records, effect, technique)` twice: technique 0 `WaterFFT_TriStrip` (sbWaterFFT: no CullMode = default back-face cull) draws every leaf's inner strip, then technique 1 `WaterFFT_TriList` (sbWaterFFTNoCull) every leaf's stitched edge list (calls at 0x141d1a9b8 / 0x141d1a9cb, r9b = 0 / 1). Seen from below only the edge lists draw; the terrain (terrain.fxh sbTerrain) is one-sided too, so an island has no underside in the game | sub_141d1a460, sub_141d1aa10 | PROVEN, viewer EXACT since 2026-12-01 (was: everything drawn with the list technique, CullMode NONE, so the sea's underside showed one flat colour) |

**Ocean split area — active viewport, PROVEN.** `sub_141ec7a50` multiplies the integer fields
`context+0x118/+0x11c` (`0x141ec7acb` and `0x141ec7ad6`) before calling `sub_141ec71b0`.
These fields are the width and height: the D3D12 context vtable at `0x1451f3d10` has
`sub_141d39600` in slot `+0x68` (`0x1451f3d78`). This calls `sub_141c899c0` at `0x141d39610`,
which copies the viewport's x/y/width/height into `context+0x110` at `0x141c899ce`. The D3D12
path reads input `+0x08/+0x0c` at `0x141d39664/0x141d39675`, converts both to floats and issues
`RSSetViewports` at `0x141d396a0` (`call qword [rax+0xa8]`). The scissor call independently
uses the same fields as the extents added to x/y (`0x141d396b5/0x141d396c5`). On target bind
`sub_141db3080` calls that context slot at `0x141db325b` with an explicit viewport when supplied,
else one based on the target dimensions (`0x141db31e2/0x141db3249`), with scaling on texture flag
`0x10` (`0x141db31e5` and `0x141db320d`–`0x141db3242`). This proves the split input can track
viewport changes. Which viewport is active at the ocean builder callback in each scaled/cropped
mode remains unverified. The viewer currently uses output area.

## Terrain material splat order (Anno 1800, BN view_3) - not water, recorded here with the terrain fix

| Step | Evidence | Status |
| --- | --- | --- |
| Material set parse: `<Material>` child nodes walked in document order (linked list), each parsed by 0x141d0a770 (Type, FileName, Repetition, AlphaSharpness, GroundType, ObjectFileName, GritEnabled, GritDirection, GritSlopeThreshold), push_back into a 0x80-byte descriptor vector | 0x141d0ae60 (called from 0x141d0b460 <- 0x141ddb400) | PROVEN |
| Terrain record vector: 0x141ddb400 walks that vector in order and push_backs a 0x120-byte record per material into [terrain+0x2d8 .. +0x2e0] (no sort) | 0x141ddb400 | PROVEN |
| Bake: records drawn GritEnabled == 0 first (0x141de6f50), GritEnabled == 1 second (0x141de70be); record skipped when +0x84 != 0; drawn only if the chunk mask has bit id (bt [mask+0x40]) | 0x141de6d00 | PROVEN; viewer EXACT since e6ac163 (was ascending ID) |
| The same vector feeds the prop generator's cMaterials (0x141e945b0, up to 32 ids) | 0x141e945b0 | PROVEN |

## cbHeightMapInit (decoded)

Writer `sub_141d18260`, runs when P+0x68 (dirty) is set:

| Field | Source | Proof |
|---|---|---|
| cOceanPatchLength | P[0] | `mov eax,[rsi]` 0x141d1833d |
| cWaveAmplitude | P[0x13] x [0x14550d410] (1e-8) | MULSS 0x141d1834b |
| cWaveWindSpeed | P[0x14] | 0x141d18364 |
| cWaveWindDamping | P[0x15] | 0x141d1835e |
| cWaveMinSize | P[0x16] | 0x141d18358 |
| cWaveSeed | P[0x17] x 10 | `lea ecx,[rax+rax*4]; add ecx,ecx` 0x141d1836d |

P+0x4c..+0x5c is first filled by `sub_141d157b0` from the 0x14-byte block that `sub_141ec2550` builds: MOVAPS [0x14550f820] = (0.35, 900, 0.3, 1000) plus imm 13 at 0x141ec2603. Each frame, `sub_141d17630` overwrites P[2] (+0x144 choppiness), P[0x13] (+0x140 WaveAmplitude), P[0x14] (+0x148 WaveSize), P[0x15] (+0x14c WindDamping) and P[0x17] (+0x150 WaveSeed) from the water manager's +0x140 struct. That struct has the same layout as CAmbientSettings+0xB30 `<Water>`: both are initialised by `sub_141c6ea30`, and the CAmbientSettings ctor is `sub_14f906fc0`. P[0x16] (min wave size) is never overwritten, so it stays at 1000.

## PATCH_BLEND and wave clock (decoded)

- PATCH_BLEND_BEGIN / END are compile defines set by the ocean shader loader `sub_141daa620`: MOVSS [0x14550dd64] = 35 at 0x141daa8e5 and [0x14550de88] = 320 at 0x141daa923. The shipped .fxo was compiled with them, and the viewer reads them from the exe for its cbuffer slot.
- Wave clock: `sub_141daa5b0` (ZOZ vtable slot at 0x1451fb848) does `[this+0x40] += clockMs(+0x3c) / [0x14550df10] (1000) * [0x14550d580] (0.1)`. It is skipped while `[[0x1462d7748]+0x388]` (pause) is set. The viewer reads both constants.

## Wind (weather object, decoded)

- Weather class ZJS, vtable 0x145208150, ctor `sub_141e73650`, global `0x1462bc7c8` (the only store is at 0x141e7374f).
- Initial wind: `MOV qword [rdi+0x2c], imm32 1.0` at 0x141e7376a, so +0x2c = 1, +0x30 = 0. The viewer reads this as its fallback when the ambient document has no `<WindDirection>`.
- Live update `sub_141e73f10` (vtable slot via j_ 0x141e73f00):
  - θ = `[[0x1462bc7d0]+0x4d60]+0xbc8` + this+0x24; +0x2c = cos θ (`sub_144999cf0`), +0x30 = sin θ (`sub_14499aa00`).
  - Strength +0x28 = clamp(`+0xbcc` + gust +0x1c + this+0x20, 0.1, 4.0).
  - The gust (+0x1c, `sub_141e73e00`) is a sin/cos product of game time / 50000.
  - Every 2000 ms (imm 0x7d0) the previous and next snapshots are rotated into +0x34/+0x40.
- The render-session constructor `sub_141dbaf40` embeds its first ambient record at `+0xa0`. Its constructor
  `sub_14f906fc0` writes angle `0` at `+0xb28` and strength `1.0` at `+0xb2c` (`0x14f90723e` / `0x14f907244`),
  which are session `+0xbc8/+0xbcc`. Both the default object installed by `sub_141e957a0` and the session objects built
  by `sub_141c5e270` use that constructor. `sub_141c70b20` parses ambient `<WindStrength>` into `+0xb2c`
  (`0x141c7137c`–`0x141c7138d`); it does not parse the `<WindDirection>` vector, even though seven extracted ambient
  documents carry one. The base angle's default is proven; another runtime writer to that slot has not been identified.
- The live direction offset is driven by **WeatherFeature, GUID 140832**. In `sub_1468c6cf0` the asset lookup at
  `0x1468c6d55` decodes this GUID (`[0x151f5e184] ^ 0x41d2ed48`). `sub_142129050` reads `WeatherPresets`,
  including `Default` and `Storm` (preset names at `0x145075148`); `sub_14fcf4860` reads its `Wind` fields.
  The fields map directly to reads in `sub_1468c6cf0`:
  - `ChangeInterval` and `ChangeIntervalRandomDeviation` (`preset+0x60/+0x68`) set the next game-clock deadline:
    `now + max(0, interval + randomInt(-deviation, deviation))`.
  - `BlendInterval` (`preset+0x70`) sets the end of the turn. `MaxDirectionChange` (`preset+0x78`) is converted from
    degrees to radians at `0x1468c6e81`/`0x1468c6e89`; a random delta between the negative and positive limits is added
    to the current angle and wrapped modulo 2π. The initialization branch instead draws an angle between 0 and 2π
    (`0x1468c6e27`, called with the initialization flag at `0x14028e639`).
  - `sub_14028c950` interpolates along the shortest arc and passes the old and new angle samples to `sub_14028f750`
    (`0x14028cc5f`–`0x14028cc66`). `sub_141c5b150` sends those samples and their times as render command `0x109`, or
    calls `sub_141c68670` locally. The command handler also calls `sub_141c68670` (`0x141c50350`). It interpolates the
    samples at render-session time and writes weather `+0x24` at `0x141c6875d`, before calling `sub_141e73f10`.
  - The prior asset extract for GUID 140832 records `900000`, `300000`, `120000` ms and `90` degrees, respectively.
    These settings specify the animation; the actual heading comes from the session's random state and clock.
- cWaterQuality: still 1 (clean). Its gameplay writer is not decoded.

## cInlandWaterHeightOffset (decoded chain)

- `sub_141e42910` copies river render object +0x68 to cbInlandWater +0x7c (`cInlandWaterHeightOffset`). The same function packs colour +0x14 (RGB / 255 into +0x68..+0x70), +0x18 and +0x1c.
- The level only changes through the synced command "MoveRiverLevel"(float level, uint ms). The sender is `sub_141b851c0`, whose string 0x1451d9f28 has one reference. Its only caller is the script binding `River.SetMoveRiverLevel` (registered at 0x1412416f2 → 0x141b851c0), and the exe uses it only in debug-menu strings (±4 / 0 over 30000 ms).
- Still scene: 0. That is the initial value, confirmed by all 96 inland draws of capture frame 100367. NOT FOUND: the river object ctor that sets the initial 0, and the command handler that interpolates the level.

## Ocean patch cull, land half (decoded)

- `sub_141ec6e50` samples 9 points per patch: centre (x+s/2, z+s/2), the corners (x | x+s-1, z | z+s-1) and the edge midpoints.
- A point keeps the patch (and the view-box test `sub_141fb4b90` decides) if any of these holds:
  - it is outside the world grid;
  - the world map byte is 0xFF (no island; built by `sub_141dcde40` at 8 m cells);
  - the island's bit is clear (`sub_141dd9610`: bitset terrain +0x2b0, dims +0x2a0/+0x2a4, word stride +0x2a8, cell = (local + 7·sign) >> 3).
- If all 9 points are blocked, the patch is dropped.
- Bitset fill: `sub_141dd5f60` resizes the YSZ at terrain +0x298 to (+0xa4·+0xb0 >> 3, +0xa8·+0xb0 >> 3) via `sub_141f7a980` and memsets it to 0xFFFFFFFF (0x141dd674c..0x141dd6776). It is the only `LEA rcx,[reg+0x298]` in terrain code, so every block inside the island footprint blocks the ocean.
- WRONG CONCLUSION, corrected 2026-11-30: the all-set fill is only the load-time state. The run on colony01_3rdparty04_01 culled the ocean over the whole footprint (straight water edges, pale gap), while the game shows water inside it. So bits are cleared later by a writer that the `LEA [reg+0x298]` scan does not reach (`sub_141ddba60` after the fill only loads textures). The viewer's `AllLand` is disabled until that writer is decoded.
- Re-read 2026-11-30 (corrects the bullets above). `r9 = [[0x1462bc740]+8]` (world terrain manager). For each sample point the cull first reads the byte grid `[r9+0x90]`, a vector of 0x30-byte level entries indexed by patch field arg2[8]-1 (entry: [0] width, [2] cell size, [3]/[4] dims, data +0x18). A **nonzero byte keeps the patch** (view-box test). Only a zero byte goes on to the island lookup `[r9+0x80]` (`sub_141dccad0`, the 8 m map of `sub_141dcde40`) and the island bit `sub_141dd9610`. So the all-set island bitset is not the water mask: the per-level grid at +0x90 is. Its builder is NOT FOUND yet (needs a Ghidra store scan). The viewer keeps the land test off until then.
- Water grid decoded 2026-11-30.
  - The world refresh `sub_141dbf970` rebuilds `[world+0x90]` with `sub_141d19b80(grid, islandMap)`.
  - Level k has cells of 8 << k. At level 0 a cell is 1 (water) if it reaches past the world, or if any sample (x0 + a, z0 + b), a, b = 0..cell, has height ≤ [0x14550d4f0] (0.1); a sample above that also tests (x + [0x14550d700], z + 0.5). Higher levels OR their children.
  - Height is `sub_141dccf90`: [0x14550e26c] (−12) where no island covers the point, else the island terrain height (`sub_141dd87c0`).
  - Cull level: node +0x20 = log2(c) − 3, where c = size floored to a power of two, clamped 8..128 (`sub_141e42170`, De Bruijn table 0x1451f5790); the cull uses entry max(0, +0x20 − 1).
  - Viewer: `OceanWaterGrid` in Dx12Viewer.EngineOceanPatches.cs (heights from HeightPages, else the coarse map).

## Session WaterInfos / WaterFlow composite (decoded 2026-12-01)

- `sub_141d18d70` sizes the session grids from the world extent: W = (x1 − x0) >> 1, H = (z1 − z0) >> 1, which is 2 WS per cell. Infos are filled with 0xffff, giving the (1,1,0,0) fill; flow is filled with 0xff7f7f, giving (127,127,255,0). `sub_141d193b0` uploads infos as "SessionWater m_pWaterInfoTex"; `sub_141d19620` does the same for flow.
- `sub_141d19000(grid, w, h, infos, wf, hf, flow, island, upload)` pastes one island. For each island cell (bx, bz):
  - p = (2·bx + 0.5, 2·bz + 0.5) in island-local WS.
  - Kept only if the island ocean-block bit is set (`sub_141dd9610`).
  - World X = a1·px + a2·pz + a3 and World Z = b0·px + b1·pz + b2, using the island's 2×3 matrix at island +0x44..+0x4c and +0x50..+0x58.
  - Session cell = (int)World >> 1. The write is skipped if it lands outside the grid.
- Rotation (`Element/Rotation90`) is therefore carried only by that matrix. For an unrotated placement the rule reduces to a 1:1 cell paste at CellX/2, which is what the viewer does. NOT FOUND: the setter that builds +0x44..+0x58 (and its inverse at +0x5c..+0x70) from Position + Rotation90. A disp8 store scan of 0x141dc0000..0x141df0000 hit only vertex-UV and bake-descriptor code. The viewer skips rotated placements and counts them.
- 2026-12-02 (verified in Binary Ninja): the inverse pair is read by `sub_141dccf90` (world height): local X = wx·[+0x5c] + wz·[+0x60] + [+0x64], local Z = wx·[+0x68] + wz·[+0x6c] + [+0x70], then `sub_141dd87c0(island, localX, localZ)` (heights at 0.5 WS: index = 2·local). `sub_141dd7c70` (called just before the paste from `sub_141dbe330`) only sets the normal/tint map paths; it does not write the matrices. FOUND 2026-12-02 (supersedes the NOT FOUND above): `WorldIslandMap_AddIsland` 0x14f9918a0 (called from `World_AddIslandInstance` 0x141dbe330 with the record's +0x14 packed int position and +0x1c rotation) calls `IslandTransform_Build` 0x141dea7c0(out, position, rotation, size), size = (ceil(island+0xa4 · +0xb0), ceil(+0xa8 · +0xb0)), and copies `out` to island +0x30..+0x9f with 16-byte stores (why the disp field scan missed it); island +0x94..+0xa0 = world box (position, position + size). Forward = R(angle)·(local − size/2) + position + size/2, inverse with −angle; angle = `g_QuarterTurnAngles` [0x1451fa370 + 4·rotation] = 0, π/2, π, 3π/2. `Element/Rotation90` is a 4-byte quarter-turn count at +0x38 of the template element (`TemplateElement_Serialize` 0x141177cb0, string xref). First coefficient = cos(angle); the sin sign follows D3D RotationY row-vector form (INFERRED, matters only for quarter turns 1 and 3). Viewer: `PasteSessionLayer` in Dx12Viewer.Water.cs pastes rotated layers by this rule (ocean-block bit not applied: no other-island bitset). Next leads: the other paste caller `sub_141c65a10` (0x141c65aad) and the island-placement code after `rdgs::CMapGenerator::AddIsland` (`sub_1411806f0`, rotation 0..3).
- Session islands, `campaign_prologue_colony01`: 15 elements, 14 placed, the selected island at 680:504. Three files are placed twice (prologue_deco, colony01_m_06, colony01_s_02). Their terrain is not loaded, so their coast surf and shallow data show on empty sea.

## Surf (physical waves) simulation lifecycle (decoded 2026-12-01)

- `sub_141ec4e80` (per-frame ocean update) calls `sub_141ec5e50` every frame. That call computes the window, the previous origin and the cell shift, and uploads `cSettings0/1` (0x20 bytes). It also flips watermgr+0x1f8.
- `sub_141ec5410` is the step gate:
  - t = [[0x1462bc7d0]+0x4d60]+0x34 / [0x14550df10] (game ms → s).
  - It steps when `[[0x1462bc820]+0xb4] & 2` is set, or when t − [+0x18c] > [0x14550d508] (1/30) / N, with N = int [[0x1462bc5e0]+0x70]. The ZDX ctor `sub_141cd0d80` sets N = 1 (`MOV dword [rcx+0x70],1` at 0x141cd0df4), so the default is 30 steps per second of game time.
  - On a step: +0x190 = 1, +0x18c = t, and the packed slots at +0x194 rotate (read = previous write, write = the other).
- `sub_141ec5540` dispatches `csPhysicalWaves` only on step frames and only when not paused (+0x388) and enabled (settings +0xf5). It runs once per view in the view list (`sub_141cdd150`) with (N+7)/8 groups per axis, reading slot (+0x194 & 3) and writing slot ((+0x194 >> 2) & 3) of the two buffer pairs at watermgr +0xd0 / +0xd8.
- Surf map format: engine enum 0x1b = `RF_R16G16B16A16F` (name→enum map `sub_141eeb3a0`).
- Viewer before this fix: it stepped on **every rendered frame** (100–160 per second, 3–5× the engine rate). Now it steps by the decoded rule, reading the interval from the exe. PROVEN 2026-12-02: the surface binder `sub_141ec7e00` binds the write slot `(+0x194 >> 2) & 3` (the newest state), and the slot word only rotates on a step; the viewer keeps both slots on the newest state, which matches (EXACT). `sub_141ec5350` (read slot) is the debug overlay.

## Engine code run from the exe: CEngineSettings, quality rows, ocean node level (2026-12-01)

The viewer no longer types the Water and Terrain quality rows. `ExeX64Runner` (src/IslandEditor.Viewer/Environment) interprets
a subset of x86-64 straight from Anno1800.exe over a memory image. An instruction outside the subset stops the run and is
reported NOT FOUND.

- **CEngineSettings** (`EngineSettingsImage`): runs the ctor `sub_141c34cd0`.
  - The ctor stores option slots `+0x4c..+0x80 = 0x7fffffff` ("not set") and every default, then calls the row
    appliers on `this`. The interpreter follows those calls, because each comes right after `mov rcx, rdi`.
  - A player tier (engine.ini preset or override) is written into the slot the applier itself reads: its first
    `mov edx,[reg+slot]`, which gives Water `+0x4c` and Terrain `+0x58`. That applier then runs again.
  - PROVEN by run: the Water applier `sub_14f8dc270` gives tiers 0/1/2 = `+0xec/+0xed/+0xf0` 0/0/0.5, 1/0/0.5, 1/1/1.0.
    At tier 2 it also gives `+0xf8` 2048 and `+0xfc` 128.
  - The Terrain applier `sub_14f8dd560` at tier 2 gives `+0x164` 209,715,200, `+0x16c` -0.3 and `+0x170` 5, the values
    read live in the game. The test EngineCodeRunTests / RenderQualityOptionsTests checks this.
- **Ocean node grid level** (`OceanNodeGridLevel`): runs `sub_141e42170` from 0x141e4219c, which is after its
  `cvttss2si`, with `r8` = the truncated size. The test checks it against floor-pow2 / clamp 8..128 / log2-3.
- **Ocean builder and cull values** (`OceanEngineValues`), read from the exe:

  | Value | Source |
  |---|---|
  | child size | `size x [0x14550d700]` (0.5) |
  | level loop | up to `levels + disp8(lea edx,[r8-1])` at 0x141ec7c95 |
  | error step per level | `x [0x14550dbec]` (4) |
  | level clamp | `levels + disp8(lea eax,[r8-2])` at 0x141ec7d44 |
  | cull box edge | `x + size - [0x14550d868]` |
  | cull box y range | `[0x14550e1b0]` .. imm32 of `mov [rsp+0x24]` at 0x141ec7134 |
  | grid entry | `dec ecx` at 0x141ec6faa |
  | sample points | `cmp esi, 9` at 0x141ec70bb |

- **Surf window** (`sub_141ec5e50`), read from the exe: metres per texel `[0x14550d5ac]`, plane / height threshold
  `[0x14550dc14]`, ray-Y limit `[0x14550e0e4]`, half `[0x14550d700]`, snap `[0x14550dc80]`, and the cSettings1.zw
  numerator `[0x14550d868]`.
- **Surf fixes:**
  - The window settings are written on step frames only. Writing them every frame dropped the moves between steps,
    so the foam followed the camera.
  - The surface's `cPhysicalWaves` uses the window the state was simulated in.
- **Early-call caching:**
  - `EngineConstant.Float`, `OceanEngineValues` and `EngineSettingsImage` no longer cache a failure from before the
    session opens the exe.
  - Before this fix, a load-time call disabled the surf simulation and the grid read for the whole run.
- **Placeholders:** the typed Terrain rows and grid 128 remain only as RO-PLACEHOLDER-BOUND when CEngineSettings cannot
  be run, i.e. Anno 117 sessions or a missing exe.

## Planar reflection (decoded 2026-12-01; details in work/water/fresh/ANNO1800-REFLECTION-DECODE.md)

- **Mirror plane:** (0, 1, 0, -0.02) from 0x14550f920 (MOVAPS at 0x141ec2448 in ctor `sub_141ec2320`). The viewer reads
  it at run time (`ReflectionCamera.ReadMirrorHeight`).
- **Mirrored camera:** `sub_141c79ff0`, reflection R = I - 2nn^T. The projection is the main camera's, unchanged.
  The water line is only the culling near plane (`sub_141c7b950`); no GPU clip plane exists.
- **Terrain in the reflection:**
  - The terrain uses the shipped `TerrainReflectionSimple`. State block 0 is `sbTerrainReflectionCW` (CullMode CW).
    Main terrain block 0 is `sbTerrain`, which has no CullMode, so the default CCW applies.
  - The viewer had drawn terrain CullNone. The mirrored camera then saw the terrain underside, which turned the sea
    brown over islands. FIXED.
  - The reflection technique's own recorded root lacks b0 (d3d12:690). It uses TerrainDefault's root, which is the
    same TerrainRootSignatureTemplate.
- **Node set:** main-view nodes whose box passes the mirrored frustum (`sub_141de21d0` bit 0x1000).
- **Blur** (`sub_141dac940`): draws into TEMP subresource 0 at (W>>mip, H>>mip) and copies that region into colour
  mip `mip`.
- **OPEN:**
  - Model, prop, cloth and particle reflection: `EnableReflection` + settings `+0xed`.
    - Shipped state blocks: `sbModelReflection` / `sbModelAlphaReflection`, `CullMode = MODEL_CULL_MODE_INV` (model_common.fxh:681/695).
    - cloth.fx has `technique Reflection` (RenderTarget RTT_REFLECTION, cloth.fx:1050).
    - Each prop/model technique must be drawn a second time through the mirrored camera block, with its reflection state block. Not done.
    - **Which props reflect (2026-12-01):**
      - `EnableReflection` is a `.prp` prop field (read by sub_141f05280 at 0x141f05545; 2,809 of 3,405 shipped `.prp` carry it).
      - In a random sample of 80: 66 are `0` and 11 are `1`, and every `1` is a quay-system piece (quays built during play).
      - Palms, rocks, shells, benches and tombstones are `0`. prop_plant ships no reflection technique at all; prop_simple_pbr and prop_terrain ship `PropReflection` (vsProp / psProp(true), sbPropReflection).
      - So on static island files prop reflection draws almost nothing; it matters only for player harbours.
  - The per-frame setter of `cReflectionColorMap` / `DepthMap` (INFERRED: frame-graph resource "waterReflect").
  - The selector for the CW/CCW state block slot.

## Rivers and lakes (Anno 1800, 2026-12-01; audit work/water/fresh/ANNO1800-INLAND-WATER-AUDIT.md)

**Applied:**
- **Draw order:** `sub_141e42910` keeps one list per type. Each list is sorted by RenderOrder (+0x20, `sub_141e771a0`), and
  the lists are drawn lakes, then rivers (technique table 0x145208c10). Within a list the technique's pass loop is outer
  (`sub_141cdd240` at 0x141e42ab9): all clear-depth draws come first, then all psRiver draws. Before this, the viewer drew
  clear+river per object, so a later river erased an earlier one's depth at junctions and falls. FIXED.
- **Flow clusters** (`sub_141e42f30`):
  - Every river AABB covers cells `(int)(min x [0x14550d5ac])` .. `(int)((max + [0x14550dc58]) x [0x14550d5ac])`, both
    ends inclusive, and a shared cell merges two clusters.
  - The cluster origin uses truncation (CVTTSS2SI at 0x141e41367).
  - This replaces the viewer's per-point-square overlap rule. FIXED.
- **Flow build** (`sub_141e41340`): csExpandFlow (technique 1, 0x141e4165e) writes cluster texture -> InlandWater_TempFlowTex,
  then csDilateFlow (technique 2, 0x141e416f6) writes TempFlowTex -> cluster texture. Covered texels keep the raw raster,
  and the rim is dilated from the expanded map. This is consistent with frame 100367's dump. FIXED; the earlier "no
  csExpandFlow" note was wrong.
- **Defaults read from the exe** (`InlandWaterDefaults`):

  | Default | Source |
  |---|---|
  | WaterColor | river imm32 0x140da60ba, lake 0x14105e02a |
  | RenderFlags | river `lea r9d,[r12+3]` 0x140da60d3 with `xor r12d,r12d` 0x140da60af; lake imm32 0x14105e043 |
  | RenderOrder | `xor r9d,r9d` 0x140da6620 |
  | Turbidity | [0x14550d868] |
  | Minimum points | river `cmp r8d,2` 0x141e4001f, lake `cmp r14d,3` 0x141e3f4ae |
  | Bounds half-width | [0x14550d700] |

**OPEN:**
- Lake turbidity: no serializer field and no decoded descriptor builder. It is a PLACEHOLDER: the river default,
  reported.
- SSR resolution factor: `[[[0x1462bc798]+0x70]+0xC]`. Its writer is NOT FOUND, so the chain stays off (reported).
- cWaterQuality 1: the game-state writer is NOT FOUND (reported).
- The session-space strip frame: INFERRED.

## Waterfalls (Anno 1800, 2026-12-01; audit work/water/fresh/ANNO1800-WATERFALL-AUDIT.md)

**Applied:**
- **Particle colour byte order:** `sub_141edc110` reads each tick as a little-endian ARGB uint32 (R = byte 2, B = byte 0).
  The viewer read R from byte 0, so red and blue were swapped on 7 of the 20 waterfall .rdp. FIXED in WaterfallEffect.cs.
- **cfg defaults** (`WaterfallEngineValues`, from the reset `sub_141cb5ed0`):
  - An absent DarkenAtNight is 1 (`mov word [rbx+0xd8],0x100` at 0x141cb5f82).
  - IsEmitterBound is 1, and the other flags are 0 (`mov qword [rbx+0xd0],0x01000000` at 0x141cb5f77).
  - Before this, absent DarkenAtNight meant false, so those falls drew up to 2.9x too bright at night. FIXED.
- **ColorBoost:** pow(byte x [0x14550dc58] / [0x14550dde8], [0x14550da78]) + [0x14550d868]. The exponent is 2.2, not
  2.1. FIXED.
- **sbParticleAlpha:** read from the shipped particle .fxo (ParticleDefault p0 slot 0): alpha InvDestAlpha/One. The typed
  One/InvSrcAlpha is now a reported placeholder used only when the .fxo is absent. FIXED.
- **WaveParticle materials:** technique mode 6 (PARTICLE_WAVE_PARTICLE) writes the physical-wave map, so these are no
  longer drawn as colour quads. INFERRED routing; the wave-map contribution is NOT built.

**OPEN:**
- DAYNIGHT_TRANSFORM TimeSlice: what it does is NOT FOUND (its code is in .text1). Both slices draw.
- The quad pass's own Waterfall.hlsl has no ApplyScattering (the shipped psParticle does). The real fix is to run the
  shipped particle .fxo for quads, as the volume-line path does.
- Atlas crop inset (+1/w, +1/h, -2/w, -2/h on the CPU, 0x141d988c3..0x141d98925) and cLinearClampSampler: the viewer clamps
  in its PS with a wrap sampler instead, a one-texel difference.
- Per-instance object colour (inst+0x80): NOT FOUND.
- Age clock: the spawn tick and the inst+0x4c caller are NOT FOUND.

## Sky (Anno 1800, decoded 2026-12-01, BN view of Anno1800.exe) - not only water, recorded here with the sky cube

Objects: the sky pass (vtable `0x145206d78`, singleton `[0x1462bc710]`, create slot 3 `sub_141eae440`, release slot 4
`sub_141eae730`) owns `+0x08 SkyVB`, `+0x10 SkyIB`, `+0x18 SkyQuadVB`, `+0x98` moon texture
(`data/graphics/effects/sky/moon.psd`), `+0xb0 RT_SKY_CUBEMAP`. The sky render class (vtable `0x1451fbe50`, instance
`[0x1462bc638]`) loads `data/shaders/fx/sky.fx` (+0x28) and `constants_scattering.fxh` (+0x30) in slot 2 `sub_141da2490`;
slot 1 `sub_141da2400` is the bit-9 render gate; slot 11 `sub_141da2760` draws the cube; slot 13 `sub_141da2e10` uploads
cbScattering (+0xc0); `sub_141da2ef0` fills cbScattering and binds the cloud/night/sky-cube/moon textures.

| step | engine | viewer |
|---|---|---|
| Cube target | `sub_141eae440` 0x141eae592..0x141eae5b5: type 5, width 0x40, height 0x40, faces 6, mips 3, engine format 0x1b -> DXGI 10 by the exe table `0x1451f5920`; flags 0x300 | EXACT, all read from the exe (`EngineSkyCube.ReadTarget`) |
| Face quad | `SkyQuadVB` P3f_T1f, rows `[0x14550e3e0] [0x14550e3d0] [0x14550e450] [0x14550e440]` = (-1,1) (1,1) (-1,-1) (1,-1) | EXACT, read from the exe |
| Face loop | `sub_141da2760`: faces 0..5 (`cmp ebx,6` 0x141da2d20), target face i (`sub_141db3080`), technique 0, pass = (face == 3) (`sete dl` 0x141da2c7e), `Draw(4,0)` | EXACT |
| Bottom face | face 3 drawn only while bit 0 of +0x13c is clear, then set (0x141da28a0..0x141da28b6); cleared only by the effect release `sub_141da2570`. So -Y = pass p1 `psSkyCubeMapGrey` (0.6 grey, sky.fx:105-108), once per effect load; this is the face the capture does not redraw | EXACT (was: all 6 faces with p0 every frame) |
| cMtxSkyCubeFace | built per face from jump table 0x141da2dec: faces 0/1/5 rotate about Y by `[0x14550e1e4]` -pi/2, `[0x14550d938]` pi/2, `[0x14550db50]` pi (rows (cos,0,sin,0), Y, (-sin,0,cos,0), W); faces 2/3 rotate about X by pi/2, -pi/2 (rows X, (0,cos,-sin,0), (0,sin,cos,0), W); face 4 = identity rows `0x145e64e90`; X/Y/W rows `0x14550e330/e3c0/f350`; stored transposed at +0x80 and copied to cbuffer +0x78 | EXACT, computed from the exe values; maps (x,y,1) to the D3D face directions (+X,-X,+Y,-Y,+Z,-Z) |
| Mips | post-face loop `0x141da2db2`: texture vtable `+0xa0` forwards to the active renderer's mip generator; see the native dispatch trace below | CLOSE: viewer uses the captured 12 array dispatches; the two executable generator variants select different handles, so the exact variant selection for the capture still needs reconciliation |
| Dome | `sub_141eaea60(latitude [0x14550d57c] pi/32, longitude [0x14550d5fc] pi/16)`: 0x21 rings x 0x21 columns, vertex (sin b sin a, cos a, cos b sin a, 0); 16-bit strip (k, k+0x21) for every ring but 0x20; 0x441 vertices, 0x840 indices (`SkyVB`/`SkyIB`) | EXACT geometry, read from the exe (`SkySphereMesh.Build`), drawn as a 16-bit TriStrip (was a 48x24 viewer sphere) |
| Sky box draw | `sub_141dc2670` (skipped when `sub_141d894b0([0x1462bc6e8]) == 4`): bind SkyVB/SkyIB, sky.fx technique 2 `SkyBoxAtmosphere` every pass, `DrawIndexed(IB bytes/stride, 0, VB bytes/stride, 0)` | Shipped technique and dome verified on `ggj_l_01` (build 9, run `e74e568d`: 2,112 strip indices); full sky parity still open |
| Sky constants | `cMtxSkyRotDay` / `cMtxSkyRotNight` / `cSkyCloudDensity` (cbPerFrame, constants.fxh:85-87) from the session clock writer `0x141e95bc0` (2pi `[0x14550dc44]`, 0.5 `[0x14550d700]`) and `<SkyCloudDensity>` (CAmbientSettings+0x3b0); read by ComputeSkyBoxColor in the sky box, the moon and every water reflection (water_ocean.fx:369, water_inland_water.fx:400/807) | FIXED 2026-12-01: the shipped frame block never wrote them, so every shipped water reflection sampled the cloud and night cubes along a zero direction with cloud density 0 |
| Moon | same function: bind SkyQuadVB; if byte `[[0x1462bc7d0]+0x4d60]+0x4cf9` != 0, technique 1 `Moon`, `Draw(4,0)` | Viewer: implemented 2026-12-01 (`Dx12Viewer.ShippedSkyCube.cs` `DrawShippedMoon`: Moon technique on SkyQuadVB, `Draw(4,0)`, cMoonMap = `moon_0.dds`, night gate with threshold 0.2). Run `2c42a017` (ggj_l_01, time of day 0.4375) built the pass and correctly skipped the draw by day. The drawn moon has not been checked on a night scene |

**Cloud textures — native path and fallback (PROVEN).** `sub_141c70b20` calls the Atmosphere reader
with `ambient+0x748` (`0x141c7133c`–`0x141c71346`). The reader `sub_141c6e030` writes
`SkyBoxPath`, `CloudBoxDensePath` and `SkyBoxPathNight` to Atmosphere `+0xb0/+0x1b0/+0x2b0`
(`0x141c6e244`, `0x141c6e298`, `0x141c6e2ec`). The blended session ambient lives at `session+0x1048`:
`sub_141e95bc0` passes `session+0x58` (`0x141e95bf4`), and `sub_141e43a90` addresses the ambient
at argument `+0xff0` (`0x141e43ab6`). Thus the three full path offsets are `session+0x1840/+0x1940/+0x1a40`.
`sub_141eae8d0` takes sparse/dense paths from `+0x1840/+0x1940` (`0x141eae942`, `0x141eae9cc`),
loads via `sub_141eaf070` → `sub_141ebca50`, and returns both textures. If dense has no texture,
`0x141eaea2d`–`0x141eaea35` returns the resolved sparse texture as dense. `sub_141da2ef0` sets
the results on sky object `+0x48` and `+0x50` (`0x141da2f53/0x141da2f74`), and loads night from
`session+0x1a40` for the handle at `+0x58` (`0x141da2fc0`–`0x141da303e`).
The handle names match `sub_141da35c0` on the sky object's `+0x20` subobject
(vtable `0x1451fbe30`, installed at `0x141c3eed3`), whose first stores are relative to that subobject.
The dome samples them through `ComputeSkyBoxColor` (`functions_sky.fxh:36–63`). Viewer: implemented
2026-12-01. `SkyPass.CloudBoxDenseTexture` returns the sparse cube when dense is absent, so the shipped sky,
ocean and inland binds all see the engine's fallback.

**Cubemap mip dispatch (PROVEN call chain; compiled pass identity open).** The sky target is created
through `sub_141ebe620` at `0x141eae624`. Its per-texture slot `+0xa0` reaches `sub_141d33590`
on vtable `0x1451f2310` (installed by `sub_141d62a90` at `0x141d62b2c`).
The method reads the active renderer from TLS (`0x141d335b9`–`0x141d335cb`), then calls the generator
at renderer `+0xf0`, method `+0x18`, with the texture and its width, height, slice and mip counts
(`0x141d335d7`–`0x141d335f3`). The two generator vtables `0x1451f25d0/0x1451f42e8` resolve this
to `sub_141d61fe0`/`sub_141d31fa0`. Both loop over destination mip and slice, bind the preceding mip
and the destination mip of the same slice, and dispatch rounded-up destination dimensions divided by
the group edge (`0x141d62240`–`0x141d622fa`; `0x141d321c9`–`0x141d322b8`). The generators do not
bind identical parameters: `sub_141d61fe0` starts technique 0 and selects handles `+0x20/+0x28`;
`sub_141d31fa0` chooses the array handles `+0x30/+0x38` when slice count exceeds one.
The archived sky capture records 12 `GenerateMipsTex2DArray` dispatches. Native selection of the
specific compiled pass in that capture still needs verification.

**Moon gate (PROVEN writer and consumer).** `sub_141c5e500` and `sub_141c5e580` update time at
`session+0x4cf0` and pass `session+0x4cf4` to `sub_14f9a79e0` via the thunk `0x141e4a0e0`
(`0x141c5e561`–`0x141c5e573`, `0x141c5e709`–`0x141c5e720`). The helper clamps the phase and
compares it with the inclusive interval from `[0x1462bc798]+0x164` to one minus that value
(`0x14f9a7a04`–`0x14f9a7a28`), storing the daytime flag at argument `+4`.
`0x14f9a7a34` inverts it and `0x14f9a7a37` writes argument `+5` (`session+0x4cf9`).
`sub_141dc2670` tests it at `0x141dc27ff` before selecting `Moon` technique 1.
The threshold's initializer is the store at `0x141e77d85`; later writers have not been verified.

**Moon inputs and draw (PROVEN bindings).** Sky initialization `sub_141eae440` builds `SkyQuadVB`
from the executable rows above and stores it at sky-resource `+0x18` (`0x141eae578`–`0x141eae57a`).
It passes `data/graphics/effects/sky/moon.psd` to the texture loader (`0x141eae630`,
`0x141eae68b`) and stores the result at resource `+0x98` (`0x141eae690`). The installed archive
inventory contains `data/graphics/effects/sky/moon_0.dds`; the exact PSD-to-DDS resolver branch
has not been reverified. `sub_141da35c0` resolves `cMoonMap` at `0x141da38fe` and stores its handle
at subobject `+0x48` (`0x141da39b0`); `sub_141da2ef0` sets the handle from resource `+0x98` at
`0x141da3094`–`0x141da30b9`. In `sub_141dc2670`, `0x141dc284b` calls context `+0x98` with four
vertices and first vertex zero. Shipped `sky.fx:134–180` builds the quad from the negative
uncapped light direction using `cMtxView`, `cMtxProj` and `cMtxViewInv`, then shades the texture
with horizon scattering and cloud alpha. It does not need a separate moon transform cbuffer.
`sub_141e678a0` copies the uncapped direction from the lighting object `+0xd4/+0xdc` to
`cbPerFrame+0x160/+0x168` (`0x141e68286`–`0x141e6829c`).

**Uncapped direction chain (PROVEN, producer → writer → renderer).** Let S = `[[0x1462bc7d0]+0x4d60]`
and G = `[0x1462bc798]`.
1. Producer: `sub_141c719f0` (sun path) writes ambient `+0x6ec..+0x6f4` from the day fraction
   (S`+0x4d00`, or S`+0x4cfc` when byte S`+0x4cf8` is set; `*1440`, rounded, `*pi/1440`) and the
   direction-derived azimuth/elevation (`0x141c71fa9`, `0x141c71fbf`). It is called by `sub_141e43a90` on
   `rcx = S+0x58` (`0x141e95bf4`, `0x141e95c25`). The ambient block at S`+0x58+0xff0` is copied
   (`0xfa8` bytes, `0x141e43b1e`–`0x141e43b2e`) to S`+0xa0`, so the result lands at S`+0x78c..+0x794`.
2. Rotation: when `[S+0x30] & 2` (LightBoundToCamera), `sub_141e43a90` rotates S`+0x77c` and
   S`+0x78c` (`rsi+0x71c/+0x734`) by the azimuth plus ambient `+0x750` (`0x141e4478f`–`0x141e448b6`).
   Otherwise they stay unrotated.
3. Writer: `sub_141e79570` (G per-frame update, reached through vtable `0x145207e18` slot → `0x141e78ed0`)
   copies S`+0x78c..+0x794` to G`+0xd4..+0xdc` (`0x141e79604`–`0x141e7961a`). S`+0x780..+0x788` goes to
   G`+0xc8` (Bound), and G`+0x18` goes to G`+0xb0` (frame direction).
4. Renderer: `sub_141e678a0` copies G`+0xd4` to `cbPerFrame+0x160` (`cLgtDirectionUncapped`), which
   `sky.fx` Moon and `ComputeSkyColorHelper` read.
The only direct stores at S`+0x77c..+0x790` (`0x141c4e0e9`–`0x141c4e223`, `sub_141c46150`) are a field
table, not live writers.

**Moon night threshold.** The G constructor `sub_141e77c20` memcpy's 7 floats into G`+0x158`
(`0.6, 0.4, 0.2, 0.2, 0.1, 0.3, 0.1`), so G`+0x164` = 0.2 by default. Moon draws when the clamped
phase is < 0.2 or > 0.8. Later writers: none found (INFERRED). A byte scan of every
`mov/movss/movsd/movups` store with disp `0x164` (G) or `0x15c` (G+8 base) found nothing inside the
G-referencing functions (21 RIP refs, `pe_xrefs.py --to 0x1462bc798`) or G's vtable methods. The only
hit in that range, `0x141e67db3`, stores to the cbPerFrame buffer. Bulk copies (memcpy/rep movs) into
G were not scanned. Treat 0.2 as constant until a live read shows otherwise.

## E. Underwater builder: when the engine runs it

_Merged from `docs/anno1800/engine/ANNO1800-UNDERWATER-BUILDER-GATE.md` on 2026-12-01; content unchanged except heading levels._

Anno 1800 only (Anno1800.exe, Binary Ninja view_3 + Ghidra `field-writers`), decoded 2026-11-30 by Claude.
Consumer: `vsWaterFFT` samples `cUnderwaterHeightMap` (water_ocean.fx:115-126), the builder's destination.

### Object (PROVEN)

- Manager factory `0x141d1d0b0` (ids 0..0x26) falls through to the pass factory `0x141c3dd70`; case 33 builds the
  underwater builder: vtable `0x145206678` at +0, vtable `0x1451fa278` at +8.
- `0x1451fa278` slot 1 = `0x141def130`: the effect-loaded callback (looks up `cUnderwaterTexDst`, `cUnderwaterTexSrc`,
  ... in `underwater_builder.fx`). Not a dispatch.
- `0x145206678`: `0x141ec1df0`, `0x141da71d0`, `0x141ec1e50`, `0x141ec1e70`, `0x141e9e380` (ready test: effect +0x151 and
  +0x18 set), `0x141ec1e80` (debug view: draws the target at (10,10) 384x384 when obj+0x1E0 bit 0 is set).

### Enable gate (PROVEN)

`0x141da71d0`: `((~G[+0x308]) >> 13) & (G[+0x304] >> 13) & 1` with `G = [0x1462d7748]`.
`G+0x304` is written only by `0x141e965f0` and `0x141e65f90` (field-writers scan, 3 stores), both copying
`session+0x3F88` when the active session `G+0x4D60` is switched. So the builder runs only when the active session's
render-feature mask has bit 13 set and `G+0x308` does not mask it.

### Mask source (PROVEN writers, INFERRED conclusion)

`tools/annore/ghidra_scripts/field_stores.py 3f88` (every store to `[reg + 0x3F88]` in the exe): 2 stores.

- `0x1400e4620` (startup): sends game command opcode `0xF` with payload `(0x10C1, -1)` through the command stream at
  `[..+0x70]` (`vfunc+0x30(0xF)`, `vfunc+0x38(4, &0x10C1)`, `vfunc+0x38(4, &-1)`, `vfunc+0x40(1)`); with no stream it
  writes `0x10C1` directly.
- `0x14f8f4e15` (obfuscated region, no .pdata): the command's handler - `session = index < 0 ? [0x1462bc7d0]+0x28 :
  list[index]` (entry type byte `& 0x1F == 8`), then `[session + 0x3F88] = mask`.

`0x10C1` = bits 0, 6, 7, 12; **bit 13 (0x2000) is not set**. No other constant mask was found. So in normal play the
underwater builder is disabled (INFERRED: another sender of opcode 0xF with bit 13, e.g. a debug or editor command, is
not ruled out), and `cUnderwaterHeightMap` is never built by the engine. The viewer's labelled neutral therefore
matches the game's input as far as traced; what an unbuilt engine target holds (cleared value) is NOT traced.

### Open

- Other senders of command opcode 0xF (renderer feature mask): not enumerated.
- `G+0x308` writers: none found via the global scan; run `field_stores.py 308` to check `this`-relative stores.

### Correction (2026-12-01, Binary Ninja view_1 = Anno 1800): the builder DOES run in normal play

There are three senders of the stream command opcode `0xF` (`mov edx,0xF` + `call [rax+0x30]`): `0x1400e4652`,
`0x141c62ca8` (a different stream at `+0x140` with an 8+4-byte payload, so a different command family) and
`0x14f8e07c4`.

`sub_14f8e07a0` is the generic sender `(mask, sessionIndex)` for the render-feature mask. It has two callers:

- **`sub_1408947c0`** sends the main session's mask (index -1), which is one of:
  - `0x1041` when `+0x240` or `+0x210` is absent;
  - otherwise `rax = rcx[1] ? -1 : -0x11`, then `mask = *rcx ? rax : rax & ~2`. That gives `0xFFFFFFFF`,
    `0xFFFFFFEF`, `0xFFFFFFFD` or `0xFFFFFFED`. **Bit 13 is set in every one of these.**
- **`sub_1442275e0`** sends `0x14c9` for `scene_rtt_` render-to-texture scenes (UI previews), without bit 13.

With a game session's settings present, the gate `0x141da71d0` is open unless `G+0x308` masks bit 13 (no writer
found). That admits pass 33; the gate alone does not establish a dispatch of `underwater_builder.fx` or a populated
`cUnderwaterHeightMap` (see the texture and dispatch trace below). The meanings of session render settings
`+0x240` / `+0x210` are still open.

### Where the ocean's cUnderwaterHeightMap comes from (2026-12-01, Binary Ninja view_1 = Anno1800.exe)

#### Source of the bound texture (PROVEN)

- Ocean effect-loaded callback `sub_141d1bc80` stores the `cUnderwaterHeightMap` handle at ocean object `+0x20`
  (string LEA `0x141d1bd7e`).
- Ocean draw setup `sub_141d1a460` (`0x141d1a601`..`0x141d1a616`): `r15 = [[[0x1462bc740]+8]+0xc0]+8` (0 when any link is
  null), then `handle(+0x20)->Set(r15)` (vtable `+0x10`).
- `0x1462bc740` is the singleton of pass 7 (factory `0x141c3dd70` case 7 at `0x141c3e7ff`, class BACP, vtable
  `0x145207358`); its `+8` is the active scene, a `CSession` (`sub_141e96c20` creates it, `sub_141dbd4b0` fills it).
- `sub_141dbd4b0` allocates the session's `+0xc0` object: `0xa0` bytes, `memset 0`, `+0 = session`. Nothing else is
  written at creation, so `+8` starts null.
- The same object feeds `underwater.fx` (`sub_141df0010`, handles from `sub_141def950`): `+8` cUnderwaterHeightTex,
  `+0x10` SandDiffuse, `+0x18` SandNormal, `+0x20` RockDiffuse, `+0x28` RockNormal, `+0x30` WeedDiffuse,
  `+0x38` WeedNormal (the same order as `underwater.xml` GroundTextures).
- The underwater builder's debug view (vtable `0x145206678` slot 8, `sub_141ec1e80`, drawn when builder `+0x1e0` bit 0 is
  set) shows `[[scene]+0xc0]+8`. So **the builder's output is the session underwater object's `+8`**, and the ocean
  reads exactly that texture.

#### What the builder does in this exe (PROVEN)

- Object: factory case 33 (`0x141c3e59f`): `0x1e8` bytes, BADL vtable `0x145206678` at `+0`, ZKF sub-object at `+8`
  (vtable `0x1451fa278`). Sub-object fields: `+8` effect, `+0x10` ready byte, `+0x18` cbUnderwaterBuilder,
  `+0x20` cUnderwaterTexDst, `+0x28` cUnderwaterTexSrc, `+0x30` cTerrainHeightTex, `+0x38` cChunkIndexMap,
  `+0x40` cExtractedObjects, `+0x48` cTerrainHeightTexDst (`sub_141def130`); `+0xd0` splat heightmap textures;
  `+0xe8` two object lists; `+0x118..+0x1d8` the six ground texture names.
- Vtable `0x145206678` (18 slots): dtor `0x141ec1df0`, gate `0x141da71d0`, create `0x141ec1e50` -> `sub_14f9b9890` ->
  `sub_141ded750`, release `0x141ec1e70` -> `sub_141ded930`, ready `0x141e9e380`, debug `0x141ec1e80`; **every other
  slot is a stub**: `0x14004ee00` (ret), `0x14006b010` (`mov al,1; ret`), `0x140068c00` (`xor eax,eax; ret`).
  Sub-object vtable `0x1451fa278`: effect-unloaded `0x141def0f0`, effect-loaded `0x141def130`, stub.
- Create `sub_141ded750`: defines (THREAD_GROUPS 16x16, MIN -8, MAX -1), loads `underwater_builder.fx`, then
  `sub_141dedaa0` parses `data/config/engine/underwater/underwater.xml` (Objects, SplatHeightmaps loaded with
  `sub_141ebca50` mode 3, GroundTextures kept as names). Its 91 callees are config, string and texture-load helpers;
  no device, technique (`sub_141cdd150` / `sub_141cdd240`) or dispatch call.
- The singleton `0x1462bc700` has exactly two references in the whole exe (scan of every ModRM `[rip+disp32]` form,
  including immediates after the displacement): the factory store `0x141c3e698` and the destructor clear
  `0x141ec1e10`. **Nothing reads it.**

#### Searched and not found

- No caller of `sub_141cdd150` / `sub_141cdd240` (91 / 88 call sites) binds the builder handles; no function sets all
  of the builder handle offsets (`tools/re-scan/hset.py`, sub-object and builder-relative offsets).
- No store to `+8` of an object loaded from `[reg+0xc0]` in the render code (load-then-store chain scan); no function
  both loads `+0xc0` and stores `+0x10..+0x38`; functions called with a `+0xc0` object in `rcx` are pool code only.

#### Status

- Build schedule of `cUnderwaterHeightMap`: **NOT FOUND** - the shipped exe has no reachable code that runs
  `underwater_builder.fx` or writes the session underwater object's `+8` as far as these scans reach (INFERRED:
  the run step is not in this build, and the ocean binds a null `+8`). Not proven: a writer that reaches the
  object through a path these scans do not cover (another register chain, the obfuscated `.text1` code).
- What a null `+8` binds: **PROVEN - the engine's D3D12 null Texture2D view** (traced 2026-12-02):
  - Texture variables are class ZGZ (vtable `0x1451f43b8`), created by the shared-variable manager `[0x1462bc7e0]`
    slot 19 (`sub_141d2d410`, call at `0x141ce03a7` in the reflection parser `sub_141cdee10`) and kept in the effect's
    `+0x138` list. Its `Set` (slot 2, `sub_141d30960`): a null resource stores 16 zero bytes in the binding record
    (`movups [rax], xmm0` at `0x141d309a5`).
  - D3D12 bind `sub_141d46d20` -> `sub_141d3ac80` -> `sub_141d42eb0`: when the variable or its record's resource is null,
    the descriptor is the effect manager's default for the binding's dimension, `[0x1462bc5f0]+0x120..+0x178` (SRV cases
    0..8; case 6 has none; UAV cases 0xb/0xc/0xe/0x10). Texture2D is case 3 -> `+0x148` (`0x141d4307a`).
  - `sub_141d54590` (effect manager ZGG vtable `0x1451f35e8` slot 18) fills them: `sub_141d6aa90(device, 0, desc, slot)`
    -> `ID3D12Device::CreateShaderResourceView(nullptr, desc, handle)` (`[[0x1462bc600]+0x1f8]` slot `0x90` at
    `0x141d6acc5`, `rdx` = the zero argument). desc: Format `0x1c` (imm at `0x141d54605`), Shader4ComponentMapping
    `0x1688` (`0x141d5460e`), ViewDimension 1..9 per slot; `+0x148` gets 4 = Texture2D (`0x141d54668`). UAV defaults
    the same way via `sub_141d6ad00` (`+0x128/+0x138/+0x150/+0x170`).
  - So with `+8` null the ocean samples a null view: every channel reads 0. The viewer now binds the same null view,
    its format/mapping/dimension read from those instructions (`EngineNullTexture2DView`, log `RO-OCEAN-UNDERWATER`).
- Remaining INFERRED: that `+8` stays null in a game session (static evidence only: no writer found).
- New scan tools: `tools/re-scan/fgroup32.py` (field-group stores with 32-bit displacements), `tools/re-scan/hset.py`
  (functions that set a group of effect handles).

## F. Planar water reflection pass decode

_Merged from `work/water/fresh/ANNO1800-REFLECTION-DECODE.md` on 2026-12-01; content unchanged except heading levels._

Read-only RE pass. Labels: PROVEN (read in code at the address) / INFERRED / NOT FOUND.
Code xrefs were found with a rel32 scan of `tools/Anno1800.exe` (.text/.text1) because the BN MCP
`bn_data_xrefs_to` returns no code refs for these strings.

### 0. Objects
- Water settings singleton: `[0x1462bc5e8]` (PROVEN, `0x141ec3b8d`). Fields used here:
  `+0xec`/`+0xed` (bytes) reflection enable (either creates the RTs, `0x141ec3ba6..0x141ec3bb8`),
  `+0xf0` (float) reflection resolution scale, `+0xf4/+0xf5` physical waves.
- Ocean owner (getters `sub_141c3c9e0` -> `+0xc8` = RT_REFLECTION_MAP_COLOR, registered as resource
  "waterReflect"; `sub_141c3c9f0` -> `+0xe0` = RT_REFLECTION_MAP_TEMP, "tmpWaterReflect") (PROVEN).
- Render view 8 = reflection view: resources "tmpWaterReflect"/"waterReflect" are declared on view 8
  in `sub_141c398e0` (lines `sub_141c3db80(arg1, 8, ..., "tmpWaterReflect", 0x2e0)` and `"waterReflect", 0x2e1`);
  the five "* Reflection" passes are registered on view 8 in `sub_141c389b0` (`lea edx,[rsi+8]`, rsi=0 after the shadow loop) (PROVEN).

### 1. Reflection camera / mirrored view / oblique clip / plane height — NOT FOUND
- No code building the mirrored view or oblique projection was located this session. Tried: strings
  (`mirror`, `clip`, `Reflection*`, `WaterReflection`), the ocean module 0x141ec0000-0x141ed0000
  (functions there are RT/effect setup, ocean mesh build `sub_141ec29b0`, phys-waves binding
  `sub_141ec58c0`, per-frame window `sub_141ec5e50` — none builds a camera), and the pass callbacks.
- The view-8 camera is set by whatever fills the per-view camera table (cbCamera binder lookup is
  `sub_141dac1e0`, stores at `+0x100/+0xf8`; its writer not traced).
- Mirror height: the engine value/source is still NOT FOUND. The viewer's 0.02 (ReflectionCamera.cs)
  stays a fitted value. Next lead: find the writer of the view-8 slot of the scene-view array
  (functions that reference `[0x1462bc5e8]` and test `+0xec/+0xed`: candidate refs
  `0x141c35180, 0x141c34fa5, 0x141c4266c, 0x141c42695, 0x141c427c9, 0x141c408f9, 0x141c41111, 0x141c41a09, 0x141c458f4`
  sit in the renderer/view-setup region 0x141c3xxxx-0x141c4xxxx and are the first to decompile).

### 2. Geometry, culling, resolution
- Passes on view 8 (PROVEN, `sub_141c389b0` @ `0x141c38cc9..`):
  | pass | draw category (r8b) | callback |
  |---|---|---|
  | Model Reflection | 0 | `j_sub_141ed5910` |
  | Prop Reflection | 2 | `j_sub_141f07c40` |
  | Terrain Reflection | 1 | `sub_141c39500` |
  | Cloth Reflection | 5 | `j_sub_141c82610` |
  | Particle Reflection | 0xa | `sub_141c39540` |
  So terrain, models, props, cloth and particles are all drawn into the reflection (PROVEN by registration;
  their per-view culling is the generic view-8 culling — INFERRED).
- Terrain: `sub_141c39500` calls `sub_141de4c10(ctx, 3, 7)` and `sub_141de4c10(ctx, 4, 8)` (PROVEN).
  `sub_141de4c10(ctx, bucket, technique)` walks the per-bucket chunk map at `(bucket<<4)+0x118` and draws
  each chunk list with technique index arg3 (`sub_141de4da0`). Buckets 3/4 with techniques 7/8 are the
  reflection buckets (shadow uses 5/3 and 6/4, `sub_141c39400`). Which LOD fills buckets 3/4 = NOT FOUND
  (the filler of the bucket maps is the terrain culling for view 8; not traced).
- Resolution (PROVEN, `0x141ec3ce5`/`0x141ec3d50`): COLOR and DEPTH descriptors take both size factors
  from `movss xmm0,[settings+0xf0]` (written to the descriptor's width and height scale), size mode 2
  (relative to back buffer — INFERRED from the descriptor layout), format id 0x1b (RGBA16F), COLOR mip count 3
  (`0x141ec3d44`), DEPTH `0x141ec3d73` writes 3 into the format slot. So reflection size = backbuffer × `settings+0xf0`,
  not necessarily 1.0. The writer/default of `+0xf0` = NOT FOUND (graphics-quality setting; read it at runtime).
- TEMP (`+0xe0`) is created by `sub_141ebe620(nullptr, &desc, 0, 0xe)` from the same COLOR descriptor (PROVEN `0x141ec3b70` decompile).

### 3. Blur (water_reflection.fx) — PROVEN, `sub_141dac940`
- Effect loaded in `sub_141ec4c30` into ocean owner `+0x80` (PROVEN). Parameter handles bound in
  `sub_141dac450`: `+0x4e8` = texture param (name "cTexture0", built inline as 0x6572757478655463+'0'),
  `+0x4e0` = "cbWaterReflection" (string ref `0x141dac68c`); `+0x4d8` = both found.
- Draw loop (`0x141dacabc..`):
  1. `cTexture0` = COLOR resource, set once before the loop (`0x141daca8a`, vtable+0x10, all mips).
  2. for `mip = 1 .. COLOR.mipCount-1` (`cmp r14d,[rax+0x30]` @ `0x141dacaec`; with 3 mips: mip 1, 2):
     - `cbWaterReflection.cMipMapLevel = float(mip-1)` (`lea ecx,[r14-1]; cvtsi2ss; movss [rdi+0x4f0]` @ `0x141dacafd..0x141dacb10`) → 0.0, 1.0. Float — matches the viewer.
     - render target = TEMP (`sub_141db3080(temp, 1, 0, &vp, 1, 0)`) with viewport/size
       `(COLOR.width >> mip, COLOR.height >> mip)` (`*(+0x50) >> mip`, `*(+0x24) >> mip`) — i.e. TEMP **mip 0**, top-left region of mip size.
     - per technique pass: `Draw(6, 0)` (vtable+0x98, fullscreen 2 triangles).
     - copy (vtable+0x140): dst = COLOR, dst subresource = `mip`, src = TEMP (`rcx[1]`), src subresource 0, box = (w>>mip, h>>mip).
  Correction for the viewer: the engine renders into TEMP mip 0 (region), not TEMP mip 1/2.
- Mip 0 itself is never blurred; sampling the source with cMipMapLevel = mip-1 reads the previous mip.

### 4. Ocean shader inputs
- `cReflectionColorMap` / `cReflectionDepthMap` handles are looked up on the ocean effect
  (`data_1462bc658+0x30`) in `sub_141d1bc80` (string refs `0x141d1be41` / `0x141d1bf01`) (PROVEN lookup).
  The per-frame setter was found in the follow-up below (§F.D).
- `cbWaterReflection` belongs to water_reflection.fx only (blur), single float cMipMapLevel (PROVEN size 4 at `0x141dacb51`). It is not an ocean cbuffer.

### Summary table
| question | status | evidence |
|---|---|---|
| mirror plane height / camera / oblique clip | plane, mirrored view, and GPU oblique projection PROVEN | §F.A, §G.6 |
| passes drawn | PROVEN | sub_141c389b0 0x141c38cc9.. |
| terrain buckets/techniques | PROVEN (3→7, 4→8) | sub_141c39500 |
| terrain LOD / culling | shared traversal and bucket filters PROVEN | §F.C and §G R4.3 |
| resolution | PROVEN backbuffer × [settings+0xf0] | 0x141ec3ce5 |
| blur steps | PROVEN | sub_141dac940 |
| ocean bindings | lookup and setter PROVEN | sub_141d1bc80, sub_141d1a460 |

### 2026-12-01 follow-up (Anno 1800, BN view_3 + byte scans of tools/Anno1800.exe)

#### A. Mirror camera / plane — PROVEN
- Reflection object = global `[0x1462bc748]` (class `BADM`/`ZJS`, ctor `sub_141ec2320`). Its vfunc +0x8 is the
  "reflection active" test used everywhere (`(*(*[0x1462bc748])+8)()`); its `+0xc8` = COLOR RT (bound in `sub_141dabfc0`).
- **Mirror plane** = `[0x1462bc748]+0x17c` (float4), written only in the ctor:
  `*(obj+0x17c) = [0x14550f920]` = **(0, 1, 0, -0.02)** (read from .xtext). So the mirror plane is y = **0.02**
  (PROVEN constant). No other store to `+0x17c` of this object found (byte scan of stores with disp 0x17c in
  0x141d00000-0x141f00000; the others hit unrelated structs/cbuffers) — runtime overwrite NOT FOUND.
- **Render-camera build** `sub_141dabfc0` (reflection render): binds COLOR RT (`sub_141db3080(rt,7,...)`), then
  `sub_141c78f00(&cam)` → `sub_141c79390(&cam, mainCamera)` (copy of the main camera: `[0x1462bc808]+8`) →
  `cam.flags(+0x6d8) |= 1|2|4`, `cam.plane(+0x6dc) = obj+0x17c` → `sub_141c79ff0` → `sub_141c7b950` →
  `sub_141e4ddd0(&cam, this+0xf8)` (per-view constants). Same sequence used for culling in `sub_141e96380`.
- **Mirrored view** (`sub_141c79ff0`, flag bit 1): normalise plane n (+0x6dc..+0x6e4), d (+0x6e8) scaled by 1/|n|;
  Householder reflection R = I − 2 n nᵀ, translation −2 d n (constants `2.0f`, `-2.0f` = 0xc0000000 in the body),
  multiplied into the view matrix (+0x150) → reflected view/viewproj (+0x290.., +0x2d0.., +0x310 inverse).
  `sub_141c6d430` builds the base projections; the mirror branch of `sub_141c79ff0` passes both through
  `sub_141fb0d50` before storing them at camera `+0x210/+0x390`. See §G.6 for the exact call sites.
- **Clip plane** (`sub_141c7b950`, flag bit 4 with bit 1): frustum planes (+0x678, 6×float4) extracted from
  reflected view×proj; then **plane[0] (near) := mirror plane (+0x6dc)** and all 6 planes negated (handedness flip).
  This is the CPU culling frustum. The GPU clips against the oblique projection described in §G.6.

#### B. Settings `[0x1462bc5e8]` (CEngineSettings) — PROVEN
- Ctor `sub_141c34cd0` (string "CEngineSettings", stores the global at `0x141c34fa2`): defaults
  `+0xec = 1, +0xed = 1` (word 0x101), `+0xf0 = 1.0f`.
- Quality writer `sub_14f8dc270` (called from the ctor; XOR-obfuscated constants decoded from the file):
  keyed by `settings+0x4c` (a quality-level int, name NOT FOUND):
  | +0x4c | +0xec (terrain refl) | +0xed (object refl) | +0xf0 (RT scale) |
  |---|---|---|---|
  | 0 | 0 | 0 | 0.5 |
  | 1 | 1 | 0 | 0.5 |
  | ≥2 | 1 | 1 | 1.0 |
  (also +0xf4/+0xf8/+0xfc set; change sets dirty bit 2 in +0x1b0). Constants come from the protected
  section `0x1526a9f3e..` (values valid if that section is not decrypted at run time — INFERRED).
- Meaning: `+0xec` gates the terrain reflection frustum test (`sub_141de21d0` @ `0x141de222c`);
  `+0xed` gates model/object reflection (`sub_141d12e10`, `sub_141d131e0`, `sub_141d82d40`, `sub_141c5f980`).

#### C. Reflection visibility / terrain buckets — PROVEN
- Cull context = `*([0x1462bc7d0]+8)`, filled each frame by `sub_141e96380`:
  `+0x00` main frustum (6 planes, mask `+0x1a0 = 0x3f`), `+0x60` reflection frustum (from the mirrored cam
  above, mask `+0x1a4 = 0x3f` only if reflection active, else 0), `+0xc0..` shadow planes (14, mask `+0x1a8`).
- View bits: 0x4000/0xc000 main, **0x1000 reflection**.
- Terrain (`sub_141de21d0`, quadtree): each node is AABB-tested against main, shadow (14 planes) and
  reflection frustum (6 planes, tested only if `settings+0xec` and reflection active) → node mask |= 0x1000.
  LOD/subdivision uses the main camera position/error metric (same node list for all views) — the reflection
  does not choose its own LOD (PROVEN: one traversal, one LOD decision; reflection only adds a bit).
  Buckets 3/4 drawn by `sub_141de4c10` are the `0x1000`-tagged chunks; the insert and split rule are in §G R4.3.
- Models (`sub_141d82d40`): bit 0x1000 kept only if the mesh cfg flag `EnableReflection` (+0x21 bit 0x10,
  parsed in `sub_141f05280`) AND `settings+0xed` AND reflection active AND type (+0x1c==4 or +0x18==6).
  Generic objects (`sub_141d12e10`/`sub_141d131e0`): `cull+0x1a4 && settings+0xed` → 0x1000, optionally
  frustum-tested against cull+0x60.

#### D. Ocean binding of cReflectionColorMap / DepthMap — PROVEN
- Handles stored by `sub_141d1bc80` into binder object: `+0x18` cWaterFlowMap, `+0x20` cUnderwaterHeightMap,
  `+0x28` cReflectionColorMap, `+0x30` cReflectionDepthMap (PROVEN). Binders are in a list at
  `(ocean owner)-0x18..-0x10`, iterated by `sub_141daad20`.
- The registered `Ocean water rendering` callback (`sub_141c389b0` at `0x141c38fa9`) is a thunk to `sub_141d1a460`.
  That function loads the same target wrapper as the reflection render and `waterReflect` getter:
  `target = [[0x1462bc748]+0xc8]` (`0x141d1a4a4`–`0x141d1a4c9`). It calls `Set` on binder `+0x28` with
  `target+0x08`'s texture (load `0x141d1a62b`, call `0x141d1a643`) and on binder `+0x30` with
  `target+0x48`'s depth texture (load `0x141d1a652`, call `0x141d1a66a`, `r8b=1` for the depth-view path).
  Both receive null when the wrapper is absent. `sub_141ec3b70` builds the wrapper with the paired
  `RT_REFLECTION_MAP_COLOR` and `RT_REFLECTION_MAP_DEPTH` descriptors (`0x141ec3df7`–`0x141ec3e0f`).
  The name `waterReflect` is a registration for the same wrapper; the ocean binds its textures directly.

#### Viewer impact
- Mirror height 0.02 in ReflectionCamera.cs is the engine constant (was "fitted").
- Engine reflects the full main camera (Householder), keeps the main projection, culls with near = mirror plane.
- RT scale depends on quality: 0.5 at levels 0/1, 1.0 at ≥2; level 1 has terrain reflection only (no objects).

## G. Planar reflection: the engine's rules by pipeline stage

_Merged from `work/engine/reflection-decode/REFLECTION-ENGINE-RULES.md` on 2026-12-01; content unchanged except heading levels._

Status per rule: **PROVEN** = decompiled/read at the address this session, **INFERRED** = the call
chain says so but the body was not read, **NOT FOUND** = the rule is still missing.
Addresses are image addresses (image base `0x140000000`). Decompiles are in this folder.

The four stages are the project's ladder (Reader → Resolver → Relocator → Loader), then the caller.
A rule is a rule only when it is named at the stage where the engine applies it.

### 0. The object graph the four stages fill

| object | address | fields used by the reflection | status |
|---|---|---|---|
| reflection object | `[0x1462bc748]` | `+0x17c` mirror plane, `+0xc8` combined target wrapper (COLOR at wrapper `+0x08`, DEPTH at `+0x48`), `+0xe0` TEMP RT, vfunc `+0x8` = active | PROVEN |
| camera source | `[0x1462bc808]+0x08` | camera copied before constructing the view-8 reflection | PROVEN |
| cull context | `*([0x1462bc7d0]+8)` | `+0x00` main frustum, `+0x60` reflection frustum, `+0xc0` shadow frustum | PROVEN |
| engine settings | `[0x1462bc5e8]` | `+0xec` terrain reflection, `+0xed` object reflection, `+0xf0` RT scale | PROVEN |
| terrain manager | `arg1` of the terrain passes | bucket records at `(bucket<<4)+0x118` (tree) and `+0x120` (size word) | PROVEN |
| ocean owner | getters `sub_141c3c9e0` / `sub_141c3c9f0` | `+0xc8` COLOR ("waterReflect"), `+0xe0` TEMP ("tmpWaterReflect") | PROVEN |

### 1. READER — the raw bytes the reflection consumes

**R1.1 The mirror plane is read as raw bytes from the image, not from game data.**
`sub_141ec2320` copies the float4 at `.xtext` constant `0x14550f920` into `[0x1462bc748]+0x17c`.
The bytes are `(0, 1, 0, -0.02)`: normal `(0,1,0)`, d = −0.02, i.e. the water line is **y = 0.02**.
It is a reader of image bytes only; there is no file field, no island value. **PROVEN**
(`sub_141ec2320`; the constant was read from the image in the previous session's decode).

**R1.2 The reflection's terrain inputs are the island's own node data, not a separate mesh.**
The box the culler tests is the quadtree node's: per-level node span, and the node's min/max height from
the island archive's per-level `MinYArray`/`MaxYArray` (rd3d). The terrain loader reads them with the
terrain pages; the reflection adds no reader of its own. **INFERRED** for the exact reader address
(NOT FOUND this session); the viewer's `TerrainLevel.MinY/MaxY` are those arrays.

**R1.3 The reflection's render targets are not read; they are derived at load.**
COLOR/DEPTH descriptors take **both** size factors from `settings+0xf0` (`0x141ec3ce5`/`0x141ec3d50`),
COLOR format id `0x1b` = `R16G16B16A16_FLOAT` and mip count **3** (`0x141ec3d44`). DEPTH leaves its mip count
at **1** (`0x141ec3cac`, descriptor `+0x30`); the `3` at `0x141ec3d73` is the format id at `+0x3c`.
TEMP is created from the COLOR descriptor with its own name (`sub_141ebe620(..., 0xe)` in `sub_141ec3b70`). **PROVEN**

**R1.4 The blur reads the compiled `tWaterReflection`.** Effect loaded from
`data/shaders/fx/water_reflection.fx`'s `.fxo` by `sub_141ec4c30` into ocean owner `+0x80`; parameter
handles `+0x4e8` (`cTexture0`) and `+0x4e0` (`cbWaterReflection`) bound in `sub_141dac450`. **PROVEN**

**R1.5 The enable flags and scale are settings bytes, not file fields.** `[0x1462bc5e8]+0xec/+0xed/+0xf0`
are written by the quality applier `0x14f8dc270`; constructor defaults `1/1/1.0` (`sub_141c34cd0`).
**PROVEN**

### 2. RESOLVER — references between the objects

**R2.1 The reflection builds its camera from a copy of the main camera.**
`sub_141dabfc0` calls `sub_141c79390(&cam, [0x1462bc808]+0x08)` (`0x141dac062`–`0x141dac072`).
The `8` in that argument is a byte offset; the reflected camera and render view 8 are set up separately. **PROVEN**

**R2.2 The cull context resolves three frusta and three masks.**
`*([0x1462bc7d0]+8)` holds `+0x00` main (6 planes, mask `+0x1a0 = 0x3f`), `+0x60` reflection (6 planes,
mask `+0x1a4 = 0x3f` only when the reflection is active, else 0), `+0xc0` shadow (14 planes, mask
`+0x1a8`). View bits: `0x4000/0xc000` main, **`0x1000` reflection**. **PROVEN**

**R2.3 The reflection pass and its resources are resolved by name on render view 8.**
`sub_141c398e0` declares `"tmpWaterReflect"` (id `0x2e0`) and `"waterReflect"` (id `0x2e1`) on view 8;
`sub_141c389b0` registers the five passes on view 8: Model Reflection `j_sub_141ed5910`, Prop Reflection
`j_sub_141f07c40`, Terrain Reflection `sub_141c39500`, Cloth Reflection `j_sub_141c82610`, Particle
Reflection `sub_141c39540`. **PROVEN**

**R2.4 The ocean binds both textures directly from the reflection target wrapper.**
`sub_141d1bc80` stores `cReflectionColorMap` at binder `+0x28` and `cReflectionDepthMap` at `+0x30`.
`sub_141d1a460` sets both from `[[0x1462bc748]+0xc8]` (see §F.D). A shipped DX12 `psWaterFFT` variant
reflects those resources at `t9` and `t10`, respectively (`work/water/fresh/ocean-fxo-bindings.txt:276–277`). **PROVEN**

**R2.5 The terrain draw resolves bucket → tree → node list.**
`sub_141de4c10(ctx, bucket, technique)` reads the tree at `(bucket<<4)+0x118` and tests its size word at
`+0x120`; the tree nodes carry a draw list at `+0x28` (`i[5] != i[6]`). Terrain Reflection calls
`sub_141de4c10(ctx, 3, 7)` and `(ctx, 4, 8)` (`sub_141c39500`). **PROVEN** (today's decompiles).

**R2.6 The technique table is resolved by material-set ShaderType** at `0x1451f56f0` → `terrain.fx` /
`terrain_arctic.fx` / `terrain_africa.fx`; the draw is `sub_141de4da0(terrain, node, bucket+0x28, bucket,
technique)`. **PROVEN**

### 3. RELOCATOR — addresses that must be rebased

**R3.1 The plane is relocated as a value, not as a pointer.** The ctor stores the four floats from
`0x14550f920`; nothing keeps the image pointer. A port must carry `(0,1,0,-0.02)` as the value.
**PROVEN**

**R3.2 The reflection camera is a stack-built object.** `sub_141c78f00(&cam)` constructs it,
`sub_141c79390` copies the main camera as in R2.1, the plane value goes to `cam+0x6dc`, the derived view
to `+0x150`, viewproj to `+0x290`, frustum to `+0x678`, the
per-view constants through the binding record at `arg1+0xf8` (`sub_141e4ddd0`). See §G.6 for the
record header, upload and field layout. **PROVEN**

**R3.3 The render-target handles are per-device relocations.** `sub_141dabfc0` binds the combined target at
reflection object `+0xc8` with `sub_141db3080(rt, 7, ...)`. The blur reads that wrapper and the TEMP wrapper
at `+0xe0`. The ocean sets its SRVs from the combined wrapper as in R2.4. **PROVEN**

### 4. LOADER — what is constructed, and with which rule

**R4.1 The loader builds the plane and the RTs; it does not build a reflection-specific mesh.**
Object ctor `sub_141ec2320`; RT creation `sub_141ec3b70`/`0x141ec3ce5`/`0x141ec3d50` (rule R1.3); blur
effect `sub_141ec4c30`. **PROVEN**

**R4.2 The loader's terrain rule: the reflection draws the *same* quadtree nodes as the main view.**
`sub_141de21d0` runs **one** traversal; the LOD decision is the main camera's (position, error metric);
the node is additionally box-tested against the reflection frustum `cull+0x60` when `settings+0xec` is
set and the reflection is active, and the passing node's mask gets bit `0x1000`. There is no second
traversal and no reflection-specific LOD. **PROVEN**

**R4.3 The reflection terrain buckets contain chunks tagged `0x1000`.**
`sub_141de21d0` stores its view mask at chunk `+0x0c`. The submit path `sub_141da57b0` →
`sub_141da6940` → `sub_141da6b00` tests that bit at `0x141da6c9d`. It extracts `meshLevel =
(node[+0x2c] >> 22) & 0xf`; eligibility for the detailed path is `meshLevel <= 4 && sub_141eb74d0()
&& island.UsingSplitImageHeightMaps`. Bucket **4** additionally requires `meshLevel < island.MinMeshLevel`;
the other reflection-tagged chunks enter bucket **3**. `sub_141e04be0` resolves the island's draw vector
inside `terrainScene+0x118+16*bucket` (`0x141da6ced`), and the code appends the chunk. The `.rd3d` reader
`sub_141c72510` receives `island+0xa4` at `0x141dd6f86` and reads `MinMeshLevel` at block `+0x34`
and `UsingSplitImageHeightMaps` at block `+0x40` (island `+0xd8/+0xe4`). **PROVEN**

**R4.4 Object reflection is loaded with its own flags.** A model gets bit `0x1000` only when the mesh
cfg's `EnableReflection` (`+0x21` bit `0x10`) and `settings+0xed` and the reflection is active and the
type is `+0x1c==4` or `+0x18==6` (`sub_141d82d40`); generic objects use `sub_141d12e10` /
`sub_141d131e0` with `cull+0x1a4 && settings+0xed`. **PROVEN**

### 5. CALLER — the pass the rules feed

**R5.1 Reflection render `sub_141dabfc0`:** gate `sub_141dacfc0` → bind COLOR RT
(`sub_141db3080(rt, 7, 0, nullptr, 1, nullptr)`) → build the camera (R4.2/R3.2) → per-view constants
(`sub_141e4ddd0`) → mark the view rendered (`sub_141c79250`). **PROVEN**

**R5.2 Mirrored view `sub_141c79ff0`:** normalise the plane normal (`+0x6dc..+0x6e4`), scale `d`
(`+0x6e8`) by `1/|n|`, Householder `R = I − 2nnᵀ`, translation `−2dn`, multiply it into the view at
`+0x150`; also produce viewproj `+0x290` and inverse `+0x310`. The mirror branch updates both projection
slots through the helper in §G.6. **PROVEN**

**R5.3 Cull frustum `sub_141c7b950`:** only with flag bit 4. Without mirror bit 1 it extracts the six
planes from `viewproj+0x2d0` straight into `+0x678`. With mirror bit 1 it computes four planes from the
mirrored view (`+0x150`) and viewproj (`+0x290`), normalises them into `+0x678` (`sub_141fb2650`), then
sets **plane[0] (`+0x678`) := the mirror plane (`+0x6dc`)**, and **negates planes 1..5** (every
component XOR `0x80000000`: `+0x688/+0x68c/+0x690/+0x694`, `+0x698..+0x6a4`, `+0x6a8..+0x6b4`,
`+0x6b8..+0x6c4`, `+0x6c8..+0x6d4`). Plane 0 keeps the stored orientation of `(0,1,0,-0.02)`; planes 1..5
end up in the same inside-positive convention as it. **PROVEN** (today's decompile).

**R5.4 Terrain node rule (caller side):** the node box is tested against main (6 planes), reflection
(6) and shadow (14) in `sub_141de21d0`; the reflection test is skipped unless `settings+0xec` and the
reflection active. The traversal metric is the main camera's. **PROVEN**

**R5.5 Blur `sub_141dac940`:** `cTexture0` = COLOR (all mips), then for mip 1..2: `cMipMapLevel =
mip−1`, draw 6 vertices into TEMP subresource 0 at `(W>>mip, H>>mip)`, copy that region into COLOR mip
`mip`; mip 0 is never blurred. **PROVEN**

### 6. Reflection rasterizer, camera upload and GPU clip

- **Cull translation: PROVEN.** In shipped terrain variant
  `1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_33cd28f14021df5dc4864eb1ac9efd7d.fxo`,
  `sbTerrainReflectionCW` carries `(Type 5, Value 30)`; `sbTerrainReflectionCCW` has no CullMode override.
  `sub_141d4c330` looks up state value 30 at `0x1451f39a0+30*4` and writes the result **2 (Front)** to the
  D3D12 PSO at `0x141d4cd01`. The PSO has `FrontCounterClockwise=0` (`0x141d4c3b8`); absent the override
  the engine default is **3 (Back)**. The viewer's `ShippedPipelines` already uses that remap. A different
  alpha coverage in the earlier Front/Back A/B does not establish a different enum translation.
- **GPU near plane: PROVEN, supersedes the earlier unchanged-projection claim.** In this Anno 1800 image
  (SHA-256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`), `sub_141c79ff0`
  tests mirror bit `1` at `0x141c7a1b3`. With the bit set, it calls `sub_141fb0d50` twice with
  the plane at camera `+0x6dc` and the mirrored view. The call at `0x141c7a81e` (`e8 2d 65 33 00`)
  adjusts the projection at camera `+0x210` (first store `0x141c7a834`, `0f 11 03`). The call at
  `0x141c7a84f` (`e8 fc 64 33 00`) adjusts the shader projection at `+0x390` (first store
  `0x141c7a85f`, `41 0f 11 07`). `sub_141e4ddd0` runs the same camera update for the camera it
  packs (`0x141e4e1ca`, `e8 21 be e2 ff`), then copies from that camera's `+0x390`
  (`0x141e4e7ae`, `f3 0f 10 bd 60 04 00 00`) to the start of `cMtxProj` at payload `+0xd0`
  (`0x141e4e7bc`, `f3 0f 11 bb e0 00 00 00`, destination includes the binding header).
  The shipped terrain vertex path produces `SV_Position` with `cMtxViewProj` (`terrain.fxh:580,774`).
- **Helper math, row-vector convention (`clip = position * V * P`).** `sub_141fb0d50` builds `V * P`
  and inverts it (`0x141fb1163`, `e8 98 0e 00 00`). It normalizes the world plane by its normal length
  and computes `q = inverse(V * P) * plane`, treating the plane as a column. It returns `P` for
  exact zero `q.w` (`0x141fb1399`, `44 0f 2e c7`, and the following copy through `0x141fb13c2`);
  it reverses the plane's sign for positive `q.w` (`0x141fb13cf`, `0f 86 f0 00 00 00`, skips the
  flip on the nonpositive branch). Otherwise the result is `P * I'`, where `I'` is identity with
  zero-based column 2 replaced by `q`. In exact arithmetic the new column 2 is the oriented
  `inverse(V) * plane`; the executable's multiplication and inversion order matters for float parity.
  Three archived reflection captures (100367, 125265, m01_18345; archived water notes §B5.3) have the
  changed third column and unchanged `clip.w`. Recomputing frame 100367 from the recorded view and the
  executable's plane gives `(0, −0.9780294, 0.2084669, −42.5819812)` versus captured
  `(0, −0.9783581, 0.2084579, −42.5861282)`: same clip rule, not a byte-exact replay.
- **Per-view camera binding and wire layout: PROVEN.** `sub_141dac1e0` stores the `"cbCamera"` handle
  at pass `+0x100` (`0x141dac3cb`) and its presence byte at `+0xf8` (`0x141dac425`). `sub_141e4ddd0`
  receives the address of that byte and calls `sub_141f1a2a0` with the handle. The uploader starts at
  record `+0x10` (`0x141f1a30e`, `48 8d 5e 10`), sending `0x3d0` bytes (`0x141f1a312`,
  `41 b8 d0 03 00 00`). Shipped DX12 reflection metadata for the shared `cbCamera` lists
  position/look-at/direction/projection description/FOV at payload `+0x00/+0x10/+0x20/+0x30/+0x40`
  and the 14 matrices at `+0x50` onward (see `docs/anno1800/readers/data/PRECOMPILED-CBUFFER-LAYOUT.tsv:8–26`).
  In the mirror branch the packer negates position Y and look-at Y and stores **the original eye Y**
  as direction Y (`0x141e4e266`, `0x141e4e26e`, `0x141e4e276`; `0x14550f8c0` is the sign mask).
  The archived camera values for frame 100367 (reflection event 16115, main 16710) corroborate these stores.
- **Viewer GPU clip: CLOSE.** `ReflectionCamera.TryObliqueProjection` applies the verified Anno 1800
  rule to the viewer's camera projection and the plane read from the installed executable. The
  shipped terrain pass uploads the resulting `cMtxProj` and `cMtxViewProj` through its reflected
  layout. Build 8, run `d73db874` (`ggj_l_01`, 3840×2400): the log recorded a nonzero oblique
  depth column and `TerrainReflectionSimple` drew 27 of 36 main-view nodes. The run produced a
  screenshot but failed the D3D12 validation gate (exit 4: 5 descriptor-copy errors `654` and
  132 inland-water descriptor-heap errors `708`). Build 9 fixed the two descriptor paths: terrain
  tint tables now copy from CPU-only staging and inland draws rebind their heap at draw entry.
  Run `e74e568d` on the same island, resolution and debug options exited 0 with zero D3D12 errors
  and the same 27 reflected nodes. No byte-for-byte capture parity is claimed.
  The bucket split in R4.3, the remaining camera packing rules, and producers for model, prop,
  cloth and particle reflections are still open.

## H. Water data trace (files, documents, GPU resources, per-call constants)

_Merged from `work/engine/wd-low.md` on 2026-12-01; content unchanged except heading levels._

Generated: 2026-11-30T20:16:34.5411353-06:00
Game: `Anno1800`

Status key: **FILE** = a shipped file read from the archive; **RUNTIME** = engine-generated
this frame; **NEUTRAL** = deliberately null/placeholder because the producer is not implemented;
**MISSING** = neither file nor producer. A neutral row is not a read failure.

### 1. Ambient document (the per-region rules)

- source: **data/config/engine/ambientsettings/local/Moderate_01.xml <Water><WaterColorDeep>**  (status **FILE**, path is the archive path)
- deep (linear): `(0.001687, 0.017936, 0.056374)`  shallow (linear): `(0, 0.562703, 0.646235)`
- ViewDepth `12`  LightDepth `10`  Absorption `3.5`  Caustics `1`
- cWaterInfoCoord: `(0.000521, 0.000521)` (1/session size from .a7tinfo MapTemplate/Size; session WaterInfos/Flow)

| ambient field | value |
|---|---|
| WindStrength | `1.111` |
| WaveAmplitude | `0.25` |
| WaveChoppiness | `1.6` |
| WaveSize | `800` |
| WindDamping | `0.5` |
| WaveSeed | `13` |
| WindDirection | `NOT FOUND` |
| CausticsIntensity | `1` |

### 2. Ocean FFT constant block (cbOceanFFT / cbHeightMapInit)

| constant | value |
|---|---|
| PatchLength | `4096` |
| WaveAmplitude | `2.5E-09` (ambient x 1e-8) |
| WindSpeed | `800` (ambient WaveSize) |
| WindDamping | `0.5` |
| Seed | `130` (ambient WaveSeed x 10) |
| ChoppyScale | `1.6` (ambient WaveChoppiness) |
| UVScale | `0.0625` |
| UVOffset | `0.000977` |
| DisplacementScale | `0.00390625` |
| PerlinSize | `2.6` |
| PerlinOctave | `(0.45, 0.23, 1.09)` |
| PerlinAmplitude | `(35, 39, 46)` |
| PerlinGradient | `(2, 2.2, 2.6)` |

### 3. Shipped ocean pass

- The sea is the engine ocean pass (shipped water_ocean.fx WaterFFT_TriList); its passes, inputs and constants are in section 9.

### 4. Engine water texture files (EngineWaterTextures)

| engine file | resolved archive path | reader/decoder | GPU resource | binding | status |
|---|---|---|---|---|---|
| `data/graphics/effects/water/waves_small_xz.dds` | `data/graphics/effects/water/waves_small_xz.dds` | 512x512x48 BC6H_Sf16 1 mip(s), 12,583,060 B, sha256 `A0671C629632E779…` | data/graphics/effects/water/waves_small_xz.dds | `cSmallWaveDisplacementMapXZ` | **FILE** bound by a viewer pass |
| `data/graphics/effects/water/waves_small_y.dds` | `data/graphics/effects/water/waves_small_y.dds` | 512x512x48 BC6H_Sf16 1 mip(s), 12,583,060 B, sha256 `19AA7A0C5320D0DB…` | data/graphics/effects/water/waves_small_y.dds | `cSmallWaveDisplacementMapY` | **FILE** bound by a viewer pass |
| `data/graphics/effects/water/caustics.dds` | `data/graphics/effects/water/caustics.dds` | 256x256x1 BC3_UNorm 9 mip(s), 87,536 B, sha256 `B2E18BCBCFADCE90…` | - | `-` | **FILE** not bound (shader does not sample it, or the pass does not draw) |
| `data/graphics/effects/water/foam01.psd` | `data/graphics/effects/water/foam01_0.dds` | 512x512x1 BC7_UNorm 10 mip(s), 349,700 B, sha256 `AF13173521BEFCEB…` | data/graphics/effects/water/foam01.psd | `cWaterFoamMap` | **FILE** bound by a viewer pass |
| `data/graphics/effects/noise/perlin_noise.dds` | `data/graphics/effects/noise/perlin_noise.dds` | 64x64x1 R16G16B16A16_Float 7 mip(s), 43,816 B, sha256 `D2E61E0899357AE3…` | data/graphics/effects/noise/perlin_noise.dds | `cPerlinNoiseTex` | **FILE** bound by a viewer pass |
| `data/graphics/effects/environment/rainsplash2_bump.dds` | `data/graphics/effects/environment/rainsplash2_bump.dds` | 256x256x16 BC3_UNorm 1 mip(s), 1,048,704 B, sha256 `97AA08817B473E22…` | data/graphics/effects/environment/rainsplash2_bump.dds | `cWaterRippleBumpMap` | **FILE** bound by a viewer pass |
| `data/graphics/effects/water/duckweed.psd` | `data/graphics/effects/water/duckweed_0.dds` | 1024x768x1 BC7_UNorm 10 mip(s), 1,048,756 B, sha256 `CD317BC79673ACA1…` | data/graphics/effects/water/duckweed.psd | `cWaterDuckweedMap` | **FILE** bound by a viewer pass |
| `data/graphics/effects/water/duckweed_norm.psd` | `data/graphics/effects/water/duckweed_norm_0.dds` | 1024x768x1 BC7_UNorm 10 mip(s), 1,048,756 B, sha256 `5CD616B1EBE2352E…` | data/graphics/effects/water/duckweed_norm.psd | `cWaterDuckweedNormMap` | **FILE** bound by a viewer pass |
| `data/graphics/effects/water/algae.psd` | `data/graphics/effects/water/algae_0.dds` | 512x512x1 BC7_UNorm 10 mip(s), 349,700 B, sha256 `6D3AEB3A623042EE…` | data/graphics/effects/water/algae.psd | `cWaterAlgaeMap` | **FILE** not bound (shader does not sample it, or the pass does not draw) |
| `data/graphics/effects/water/algae_norm.psd` | `data/graphics/effects/water/algae_norm_0.dds` | 512x512x1 BC7_UNorm 10 mip(s), 349,700 B, sha256 `E8140CE6C8D3897B…` | data/graphics/effects/water/algae_norm.psd | `cWaterAlgaeNormMap` | **FILE** not bound (shader does not sample it, or the pass does not draw) |
| `data/graphics/effects/water/particles_spray2.psd` | `data/graphics/effects/water/particles_spray2_0.dds` | 2304x512x1 BC7_UNorm 10 mip(s), 1,573,060 B, sha256 `F36F51A63022B6C6…` | - | `-` | **FILE** not bound (shader does not sample it, or the pass does not draw) |
| `data/graphics/effects/noise/noise01.png` | `data/graphics/effects/noise/noise01_0.dds` | 128x128x1 BC7_UNorm 1 mip(s), 16,532 B, sha256 `2541F80177235270…` | data/graphics/effects/noise/noise01.png | `cNoiseTex2` | **FILE** bound by a viewer pass |
| `data/graphics/effects/noise/noise_3d.dds` | `data/graphics/effects/noise/noise_3d.dds` | 64x64x64 R8_UNorm 7 mip(s), 299,721 B, sha256 `7F5116AFD0EB6AB5…` | data/graphics/effects/noise/noise_3d.dds | `cNoiseTex3D` | **FILE** bound by a viewer pass |
| `data/graphics/effects/noise/noise_tex_3_16.png` | `data/graphics/effects/noise/noise_tex_3_16_0.dds` | 16x16x1 BC7_UNorm 1 mip(s), 404 B, sha256 `1044D5CAB5A6ABC9…` | data/graphics/effects/noise/noise_tex_3_16.png | `cNoiseTex` | **FILE** not bound (shader does not sample it, or the pass does not draw) |

### 5. Gamedata water grids

#### WaterInfos

- source: island `rd3d.data`/`gamedata.data` grid `64x64`, 16,384 B, 1 chunk(s)
- meaning: r depth/wave-set, g coast waves, b beach-vs-cliff, a static foam
- GPU: `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D
- CPU samples (first/middle/last): (255, 255, 0, 0) | (0, 255, 0, 0) | (255, 255, 0, 0)

#### WaterFlow

- source: island `rd3d.data`/`gamedata.data` grid `64x64`, 16,384 B, 1 chunk(s)
- meaning: rg flow direction, b coast distance / open-sea gate, a unused
- GPU: `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D
- CPU samples (first/middle/last): (133, 133, 255, 0) | (127, 127, 0, 0) | (122, 122, 255, 0)


### 6. GPU resources and runtime producers

| resource | value |
|---|---|
| WaterInfos texture | `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D |
| WaterFlow texture | `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D |
| Perlin texture | **FILE** data/graphics/effects/noise/perlin_noise.dds (the ocean VS/PS sample it) |
| Small-wave volume XZ | `` 512x512x48 BC6H_Sf16 1 mip(s), Texture3D |
| Small-wave volume Y | `` 512x512x48 BC6H_Sf16 1 mip(s), Texture3D |
| Foam texture | `` 512x512x1 BC7_UNorm 10 mip(s), Texture2D |
| Noise volume | `` 64x64x64 R8_UNorm 1 mip(s), Texture3D |
| Ripple volume | `` 256x256x16 BC3_UNorm 1 mip(s), Texture3D |
| Scene colour copy | `` 1920x1200x1 R16G16B16A16_Float 1 mip(s), Texture2D |
| Depth copy | `` 1920x1200x1 R32G8X24_Typeless 1 mip(s), Texture2D |
| Ocean FFT chain | **RUNTIME** shipped InitWaveHeightMap/UpdateWaveSpectrumCS/FftCS1-2/OceanFFTWrapUp/OceanGradients2 (see section 9) |
| Physical waves pass | **RUNTIME** shipped csPhysicalWaves, 32x32 groups of 8x8 (see section 9) |
| Physical state map | **RUNTIME** csPhysicalWaves parity map (cPhysicalWavesMap0) |
| Physical normals map | **RUNTIME** csPhysicalWaves normal/choppy map (cPhysicalWavesMap1) |

### 7. Per-call constants for the current frame

- SceneSeconds `0`  cWaveTime `0`
- camera eye `(-10.51215, 36.38713, -140.7205)` target `(64, 5.769051, 64)` pitch `0.1396` distance `220`
- `cbOceanFFT.cPerlinAmplitude = 35, 39, 46`
- `cbOceanFFT.cTexelLengthX2 = 16`
- `cbOceanFFT.cPerlinOctave = 0.45, 0.23, 1.09`
- `cbOceanFFT.cUVScale = 0.0625`
- `cbOceanFFT.cPerlinGradient = 2, 2.2, 2.6`
- `cbOceanFFT.cPerlinSize = 2.6`
- `cbOceanFFT.cUVOffset = 0.000977`
- `cbOceanFFT.cWaveTime = 0`
- `cbOceanFFT.cChoppyScale = 1.6`
- `cbOceanFFT.cGridLen = 0.125`
- `cbOceanFFT.cDisplacementScale = 0.003906`
- `cbWater.cWaterColorDeep = 0.001687, 0.017936, 0.056374`
- `cbWater.cWaterColorShallow = 0, 0.562703, 0.646235`
- `cbWater.cWaterInfoCoord = 0.000521, 0.000521`

### 8. What this trace means

- A **FILE** row means the archive bytes were read and hashed; the GPU column shows the resource this frame used.
- A **RUNTIME** row is computed by the engine/viewer each frame, not stored in an archive: the FFT large-wave/gradient maps, scene colour/depth copies, reflection and physical-wave targets.
- A **NEUTRAL** row is a deliberate null/placeholder. Binding a different resource into it is a guess and is how the grey spray regression happened.
- The per-region values are in section 1; the same one `water_ocean.fx` consumes them. There is no global water cfg to find.
### 9. Engine ocean pass (the shipped water_ocean.fx chain)

The sea is the engine's own pass: the shipped `WaterFFT_TriList` technique over the
`(cells+1)^2` grid, with the FFT chain, the physical-wave simulation and the gradient mip
chain from the same archive. This section is the troubleshooting view of it.

#### 9.1 Passes

| pass | created | shipped file | technique |
|---|---|---|---|
| ocean surface | yes | `WaterFFT_TriList` | WaterFFT_TriList |
| FFT init/spectrum/radix/wrap-up | yes | `1322b0adf14ac311be950389d1a13dc9_4578c4338e4d8a81d2437cd62a159839_2e859331c1ea4b2c1fce1bdf4b95ee13.fxo` | 6 techniques |
| OceanGradients (small-wave normals) | yes | `1322b0adf14ac311be950389d1a13dc9_4578c4338e4d8a81d2437cd62a159839_2e859331c1ea4b2c1fce1bdf4b95ee13.fxo` | OceanGradients |
| csPhysicalWaves (surf) | yes | `1322b0adf14ac311be950389d1a13dc9_ff8667d554d9c5b6ee55bc93fb791c18_0e984165f141e2893870d25a598e65be.fxo` | tPhysicalWavesSimulation |
| generate_mips (gradient LOD chain) | yes | `1322b0adf14ac311be950389d1a13dc9_c3fe42e9fe94a7f48be68a110d63612d_b61dc3997615cdfc7ef72139786e37c3.fxo` | GenerateMipsTex2D |

Camera eye `(-10.51215, 36.38713, -140.7205)` target `(64, 5.769051, 64)`; surf window origin `(-94.75, -149.125)` (256 m); FFT dispatches so far `10`; surf dispatched `True`; mips dispatched `True`.

#### 9.2 Inputs, by the name the shader reflects

| input | what the viewer bound |
|---|---|
| `cLargeWaveDisplacementMap` | **BOUND** the FFT wrap-up output - `cLargeWaveDisplacementMap` 512x512x1 R16G16B16A16_Float 1 mip(s), Texture2D |
| `cLargeWaveGradientMap` | **BOUND** OceanGradients2 output - `cLargeWaveGradientMap` 512x512x1 R16G16B16A16_Float 6 mip(s), Texture2D |
| `cSmallWaveGradientMap` | **BOUND** OceanGradients output - `cSmallWaveGradientMap` 512x512x1 R16G16B16A16_Float 6 mip(s), Texture2D |
| `cSmallWaveDisplacementMapXZ` | **BOUND** water pass slot 163 - `` 512x512x48 BC6H_Sf16 1 mip(s), Texture3D |
| `cSmallWaveDisplacementMapY` | **BOUND** water pass slot 164 - `` 512x512x48 BC6H_Sf16 1 mip(s), Texture3D |
| `cWaterInfoMap` | **BOUND** water pass slot 162 - `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D |
| `cWaterFlowMap` | **BOUND** water pass slot 166 - `` 960x960x1 R8G8B8A8_UNorm 1 mip(s), Texture2D |
| `cWaterFoamMap` | **BOUND** water pass slot 165 - `` 512x512x1 BC7_UNorm 10 mip(s), Texture2D |
| `cNoiseTex3D` | **BOUND** water pass slot 167 - `` 64x64x64 R8_UNorm 1 mip(s), Texture3D |
| `cPerlinNoiseTex` | **BOUND** the shipped perlin_noise.dds - `` 64x64x1 R16G16B16A16_Float 7 mip(s), Texture2D |
| `cColorBufferCopy` | **BOUND** water pass slot 179 - `` 1920x1200x1 R16G16B16A16_Float 1 mip(s), Texture2D |
| `cDepthBufferCopy` | **BOUND** the single-sample copy of this frame's MSAA depth - `` 1920x1200x1 R32_Float 1 mip(s), Texture2D |
| `cReflectionColorMap` | **BOUND** water pass slot 185 - `` 1920x1200x1 R16G16B16A16_Float 3 mip(s), Texture2D |
| `cReflectionDepthMap` | **BOUND** water pass slot 186 - `` 1920x1200x1 R32_Typeless 1 mip(s), Texture2D |
| `cSkyRenderTarget` | **BOUND** the shipped sky cube - `` 64x64x6 R16G16B16A16_Float 3 mip(s), Texture2D |
| `cSkyBoxNight` | **BOUND** the night sky cube - `` 2048x2048x6 BC3_UNorm 12 mip(s), Texture2D |
| `cCloudBoxDense` | **NULL** the ambient preset's sky box did not resolve; a null cube view is bound |
| `cCloudBoxSparse` | **BOUND** the sparse cloud cube - `` 2048x2048x6 BC3_UNorm 12 mip(s), Texture2D |
| `cPropBlurredVisibilityTex` | **BOUND** the PropVisibilityGrid upload - `` 128x128x1 R8G8B8A8_UNorm 1 mip(s), Texture2D |
| `cPhysicalWavesMap0` | **RUNTIME** csPhysicalWaves state map, parity 0 (bound in the ocean table) |
| `cPhysicalWavesMap1` | **RUNTIME** csPhysicalWaves normal/choppy map, parity 0 (bound in the ocean table) |
| `cUnderwaterHeightMap` | **NEUTRAL** the underwater builder has no dispatch; a labelled 1x1 neutral is bound |
| `cUndiscoveredMask` | **MISSING** no producer in the archive (gameplay discovery state, not a shipped texture) |
| `cTerrainHeightTex` | **RUNTIME** the shared global table's terrain height texture |
| `cShadowMap` | **RUNTIME** the shadow pass' depth map (global table) |
| `cNoiseTex2` | **FILE** data/graphics/effects/noise/noise01 (global table) |

#### 9.3 Constants written this frame

| constant | value |
|---|---|
| `cbHeightMapInit` | patch 4096 amplitude 2.5E-09 wind 800 damping 0.5 minSize 1000 seed 130 |
| `cbOceanFFT.cChoppyScale` | 1.6 |
| `cbOceanFFT.cDisplacementScale` | 0.003906 |
| `cbOceanFFT.cGridLen` | 0.125 |
| `cbOceanFFT.cPerlinAmplitude` | 35, 39, 46 |
| `cbOceanFFT.cPerlinGradient` | 2, 2.2, 2.6 |
| `cbOceanFFT.cPerlinOctave` | 0.45, 0.23, 1.09 |
| `cbOceanFFT.cPerlinSize` | 2.6 |
| `cbOceanFFT.cTexelLengthX2` | 16 |
| `cbOceanFFT.cUVOffset` | 0.000977 |
| `cbOceanFFT.cUVScale` | 0.0625 |
| `cbOceanFFT.cWaveTime` | 0 |
| `cbOceanFFTPerCall.cLocalEye` | 771.0474, 36.38713, 773.103 |
| `cbOceanFFTPerCall.cMtxOceanLocal.scale` | 12.02399, 0, 12.02399 |
| `cbOceanFFTPerCall.cPerlinMovement` | -0, 0 |
| `cbOceanFFTPerCall.cUVBase` | -127.0034, -148.4963 |
| `cbOceanFFTPerCall.gridOrigin` | -781.5596, 0, -913.8235 |
| `cbWater.cWaterColorDeep` | 0.001687, 0.017936, 0.056374 |
| `cbWater.cWaterColorShallow` | 0, 0.562703, 0.646235 |
| `cbWater.cWaterInfoCoord` | 0.000521, 0.000521 |
| `cbWaterPhysicalWaves.cSettings0` | -94.75, -149.125, 256, 256 |
| `cbWaterPhysicalWaves.cSettings1` | 0, 0, 0.00048828, 0.00048828 |

#### 9.4 Creation notes

- OceanGradients variant ``1322b0adf14ac311be950389d1a13dc9_4578c4338e4d8a81d2437cd62a159839_2e859331c1ea4b2c1fce1bdf4b95ee13.fxo``: CS_BLOCK_SIZE_X=16 CS_BLOCK_SIZE_Y=16 COHERENCY_GRANULARITY=128 FFT_MAP_SIZE=512.000000 FFT_MAP_SIZE_DIV=256.000000 ACTUAL_DIM=512 IN_WIDTH=516 OUT_WIDTH=512 OUT_HEIGHT=512 ADDRESS_OFFSET_DX=262144 ADDRESS_OFFSET_DY=524288 PATCH_BLEND_BEGIN=35.000000 PATCH_BLEND_END=320.000000 FFT_WRAPUP_THREAD_GROUPS=32 FFT_GRADIENTS_THREAD_GROUPS=16 PHYSICAL_WAVES_ENABLED=
- FFT variant ``1322b0adf14ac311be950389d1a13dc9_4578c4338e4d8a81d2437cd62a159839_2e859331c1ea4b2c1fce1bdf4b95ee13.fxo``: CS_BLOCK_SIZE_X=16 CS_BLOCK_SIZE_Y=16 COHERENCY_GRANULARITY=128 FFT_MAP_SIZE=512.000000 FFT_MAP_SIZE_DIV=256.000000 ACTUAL_DIM=512 IN_WIDTH=516 OUT_WIDTH=512 OUT_HEIGHT=512 ADDRESS_OFFSET_DX=262144 ADDRESS_OFFSET_DY=524288 PATCH_BLEND_BEGIN=35.000000 PATCH_BLEND_END=320.000000 FFT_WRAPUP_THREAD_GROUPS=32 FFT_GRADIENTS_THREAD_GROUPS=16 PHYSICAL_WAVES_ENABLED=; 3 root table(s) on the wrap-up; cbFFTPerCall 6 block(s), thread count 98,304
- surf variant ``1322b0adf14ac311be950389d1a13dc9_ff8667d554d9c5b6ee55bc93fb791c18_0e984165f141e2893870d25a598e65be.fxo``: PHYSWAVES_THREAD_GROUPS_X=8 PHYSWAVES_THREAD_GROUPS_Y=8; 4 root table(s)
- generate_mips variant ``1322b0adf14ac311be950389d1a13dc9_c3fe42e9fe94a7f48be68a110d63612d_b61dc3997615cdfc7ef72139786e37c3.fxo``: 512..16, 6 level(s)

#### 9.5 If something is wrong, look here first

- A **MISSING** row in 9.2 with `no descriptor was written` means the pass that owns it is not created: check its row in 9.1 and the matching `-creation` note in 9.4 (the `NOT FOUND` code names the exact stage).
- A MISSING `cLargeWave*` row means the FFT chain did not build: the `NF-OCEAN-FFT` lines in the run log carry the failing technique or PSO and the reason.
- A MISSING `cPhysicalWaves*` row means the surf pass did not build: the `NF-OCEAN-SURF` lines name the variant, the root signature or the missing input.
- A MISSING `cSmallWaveGradientMap` row means the OceanGradients pass did not build, which needs the two 512x512x48 wave volumes (section 3 of this report).
- A neutral that should be real is a chain that ran but produced nothing: `ISLAND_SHIPPED_DIAG=oceanfft` reads the three 512x512 maps back and prints min/max/mean/non-zero/NaN per channel.
- A wrong image with every row present is a constant problem: 9.3 prints what the surface received this frame; compare `cbOceanFFT.cWaveTime`, `cUVBase`, `cPerlinMovement` and the surf window against this island's ambient document (section 1).

## I. Inland water (rivers, lakes) audit

_Merged from `work/water/fresh/ANNO1800-INLAND-WATER-AUDIT.md` on 2026-12-01; content unchanged except heading levels._

Anno 1800 only (Anno1800.exe, Binary Ninja view_3, byte scans of `tools/Anno1800.exe`). Read-only audit of
`Rendering/Dx12Viewer.ShippedInlandWater.cs`, `Dx12Viewer.ShippedInlandSsr.cs`, `Water/*.cs` (river/lake parts),
`Rendering/Dx12Viewer.Water*.cs`, `Passes/WaterPass.cs` (inland parts), `Environment/WaterPlane.cs`,
`Sequence/IslandWater.cs` and what they call. Shipped shader text was read from the game archive
(`data/shaders/fx/water_inland_water.fx`, `water_cluster_flow.fx`, extracted with `SequenceCore --archive-cat`).
Written 2026-12-01 by Claude.

Status: **PROVEN** = instruction or constant seen in the exe (or text seen in the shipped shader); **INFERRED** = reason
given; **NOT FOUND** = no source located. Instruction addresses are the first byte of the instruction; bytes follow.
`.xtext` constants are the 0x14550xxxx floats (that section holds them in this build, not `.rdata`).
"Read" column: `EC.Float(a)` = `EngineConstant.Float(a, name)`, `EC.Imm(a, form, n)` = `EngineConstant.Immediate(a, form, n, name)`,
`EC.Is(a, bytes)` = `EngineConstant.Is`.

Order: rows where the viewer differs from the engine come first, by how much of a river/lake image they change; then
values the viewer already matches but types by hand (same image today, still a hardcode), then diagnostics-only code.

| file:line | literal/rule | meaning | engine source (address or data path) | status | how to read it at run time |
|---|---|---|---|---|---|
| Rendering/Dx12Viewer.ShippedInlandSsr.cs:37 (+ :187-203, :296-299) | `ScreenReflectResFactor = 0f`; SSR chain off, `cScreenReflectMap`/normal cleared to 0 every frame | `cbPerFrame.cScreenReflectResFactor`; psRiver/psLake add the screen-space reflection by its alpha, so every river and lake loses its SSR reflection (frame 100367 binds 0.5) | `sub_141e678a0`: 0x141e680dd `48 8B 1D B4 46 45 04` RBX=[0x1462bc798]; 0x141e680e4 `48 8B 43 70` RAX=[RBX+0x70]; 0x141e680e8 `80 78 08 00` enabled byte +8; 0x141e6810c `8B 40 0C` + 0x141e6810f `89 87 08 01 00 00` factor = [[[0x1462bc798]+0x70]+0xC] -> cbPerFrame+0x108. The singleton ctor `sub_141e77c20` (global store 0x141e77e9c) leaves +0x70 = 0; the writer of +0x70 (a settings object) is NOT FOUND | path PROVEN; value NOT FOUND | Read [[[0x1462bc798]+0x70]+0xC] once the +0x70 writer is decoded; until then the 0 is a placeholder and must be registered (RO-PLACEHOLDER-BOUND) |
| Rendering/Dx12Viewer.ShippedInlandWater.cs:1239-1269 (inner `foreach pass` at :1262) | object-major draw: for each river, clear-depth pass then psRiver pass | river B's clear-depth (stencil EQUAL 4, ZFunc ALWAYS, ZWrite) resets depth where river A already wrote stencil 4, so B always overdraws A at junctions, waterfalls and overlaps | `sub_141e42910`: pass count `sub_141cdd150` (call 0x141e42a5a), each pass begun by `sub_141cdd240` (call 0x141e42ab9), and **inside** each pass every object of the type list is drawn (Draw +0x98 / DrawIndexed +0xa8). Pass-major: all clear-depths, then all rivers. State blocks: sbInlandWaterClearDepthOnOcean / sbInlandWater (ZWrite TRUE, stencil REPLACE 4), water_inland_water.fx | engine PROVEN; viewer rule differs | Structural (loop order); no constant |
| ShippedInlandWater.cs:419 + :1239-1271; ShippedInlandSsr.cs:248-270 | one list of rivers and lakes, sorted together by RenderOrder and drawn interleaved (also for the SSR pass) | which surface blends over which where a river meets a lake | `sub_141e771a0`: frustum test `sub_141fb4b90` (call 0x141e77273), visible objects appended to per-type lists ((type+2)*3), each list sorted by +0x20 (RenderOrder) with `sub_141f28cd0` (call 0x141e772e5). `sub_141e42270` draws type 0, 1, 2 in that order with technique = table .rdata 0x145208c10 = {0, 1, 2} (LEA RDI at 0x141e422d6, call 0x141e422fa): LakeDefault (all lakes), RiverDefault (all rivers), SwampDefault (all swamps); optional RiverFlowDebug (3). SSR: `sub_141e42360` same type loop, technique 4, or 5 for type 1 | PROVEN; viewer rule differs | Read the 3-dword table at 0x145208c10; draw per type in order 0, 1, 2, each sorted by RenderOrder |
| ShippedInlandWater.cs:571-625 (`SquaresOverlap`, union-find) | a cluster = rivers whose per-point w x w squares overlap | which rivers share one flow texture, its extent and origin; at junctions a river samples only its own cluster's texture | `sub_141e42f30`: for every type-1 object with a non-empty VB, cells x0=(int)(minX*0.125), z0=(int)(minZ*0.125), x1=(int)((maxX+7)*0.125), z1=(int)((maxZ+7)*0.125) over its AABB (+0x24/+0x2c/+0x30/+0x38); a cell already owned merges the clusters (8 m AABB-cell rule, not per-point squares). MOVSS [0x14550d5ac]=0.125 at 0x141e42fa1, [0x14550dc58]=7.0 at 0x141e42fa9; add + bounds union `sub_141e41770` (calls 0x141e432c3, 0x141e434e3); cluster sized by `sub_141e41340` (call 0x141e436dc) | PROVEN; viewer rule differs (the "captured 251x477" match is one island, not the rule) | EC.Float(0x14550d5ac), EC.Float(0x14550dc58); rule is code |
| Dx12Viewer.ShippedPlants.cs:849 | `cWaterQuality = 1f` | lerp(POLLUTED_WATER_COLOR (0.25, 0.188, 0), cInlandWaterColor, q) and absorption lerp(35, cAbsorption, q) in psRiver and psLake (water_inland_water.fx:25-26, 478-479, 904-905) | `sub_141e678a0`: game state [[0x1462bc7d0]+0x4d60]+0x4d2c / [0x14550dde8] (100) (lead from ANNO1800-WATER-ENGINE-MAP.md, not re-verified here); the gameplay writer of +0x4d2c is NOT FOUND | NOT FOUND (writer); 1 INFERRED (every capture binds 1) | Not readable offline (pollution state); keep labelled |
| ShippedInlandWater.cs:413 (lakes take the same `?? 1f`) | lake `cInlandWaterTurbidity = 1.0` | psLake: refraction lerp `saturate(pow(viewDepth,0.08)*turbidity)` and shore opacity `*8*turbidity` (fx:489, 583) | CPropertyLake serializer `sub_14105e000` has no Turbidity field: LakeType +0x14 (XOR R9D at 0x14105e01e), WaterColor +0x18, RenderFlags +0x1c only. The render object's +0x1c is copied from the gameplay descriptor (`sub_141e3e3e0` copies 32 bytes to +0x10..+0x2f), whose packer (caller of `sub_141c65c70` at 0x141c4d5c2 in `sub_141c46150`) is NOT FOUND. The ctor default 1.0 (`sub_141e77310`, 0x141e773e0 `48 C7 47 1C 00 00 80 3F`) is overwritten by that copy | NOT FOUND | Needs the descriptor packer; the capture m01_frame52352 (only psLake draw) would show the bound value |
| ShippedInlandWater.cs:32, :219, :350-363, :1049-1059, :1065-1113 | no csExpandFlow; raster copied into the flow map, then csDilateFlow reading the raw raster | the 1-texel rim around each river raster (psRiver 2x2 flow fetch at the banks: direction, speed, foam) | `sub_141e41340` after the raster pass `sub_141e41870` (whose device call vtable+0x150 at 0x141e41ded writes the cluster texture [cluster+0x28]; INFERRED: copy from the InlandWaterFlowMRT target) runs **two** compute passes via `sub_141e41e70`: technique 1 ExpandFlow (`45 8D 47 01` at 0x141e4165e, call 0x141e41665; functor vtable 0x145202fc8 `sub_141f31620` binds cExpandFlowSrc = cluster texture, cExpandFlowDst = "InlandWater_TempFlowTex") then technique 2 Dilate (`45 8D 47 02` at 0x141e416f6, call 0x141e416fa; functor 0x145203000 `sub_141f31590` binds Src = TempFlowTex, Dst = cluster texture). Names registered at 0x141e7787b / 0x141e77934 / 0x141e779f4. Technique index = .fx order (same rule proven for water_inland_water: table {0,1,2}, SSR 4/5). Result: covered texels keep the raster (Expand keeps alpha, Dilate returns on alpha > 0); the rim is dilated from the **expanded** map | PROVEN (both dispatches, bindings); +0x150 = copy INFERRED | Structural; the existing doc line "no csExpandFlow in the dumped map" is wrong for the rim |
| ShippedInlandWater.cs:437 (strip built from island-local knots) | river/lake vertices in island-local metres | every world-space-sampled input of psRiver/psLake (cNoiseTex, caustics, small waves, foam) gets a different phase than in the game | Engine strip is in session space; trunk WATER.md §2 gives x_s = (x - pos.x) + (pos.x + 1600) from vertex bytes, the code that does it is NOT FOUND | INFERRED (lead, bytes only) | Needs the session placement of the island (offset + 1600) |
| ShippedInlandWater.cs:413; RiverMesh.cs:131 | river `Turbidity ?? 1.0` | psRiver shore opacity `length * 6 * turbidity` (fx:1036) and refraction lerp (fx:980); 263 of 521 shipped rivers store none | CPropertyRiver `sub_140da6080`: +0x20 is written only when abs(t - 1.0) > 2 * 2^-23 * max(abs(t), 1): MOVSS [0x14550d868]=1.0 at 0x140da60f7, MULSS [0x14550d418]=2^-23 at 0x140da6151. So an absent field means 1.0 on the write side; the CPropertyRiver ctor (read side) is not traced | PROVEN (write-skip) / read default INFERRED | EC.Float(0x14550d868) |
| RiverMesh.cs:142 (used ShippedInlandWater.cs:387, WaterInspect.cs:462) | `DefaultWaterColorArgb = 0xFF0A5596` | cInlandWaterColor for objects with no `<WaterColor>` (4 of 6 shipped lakes) | `sub_140da6080`: 0x140da60ba `41 B9 96 55 0A FF` MOV R9D, field +0x18 "WaterColor"; `sub_14105e000`: 0x14105e02a `41 B9 96 55 0A FF`. (The render-object ctor default 0xFF031C32 at 0x141e773d2 `C7 47 14 32 1C 03 FF` is overwritten by the descriptor copy, so it is not the document default) | PROVEN | DONE 2026-12-02: `RiverMesh.DefaultWaterColorArgb(lake)` reads `InlandWaterDefaults` (0x140da60ba / 0x14105e02a) |
| WaterPlane.cs:46-48; ShippedInlandWater.cs:1300 | `cWaterInfoCoord = 1/SessionWidth` (.a7tinfo MapTemplate/Size), else `1/max(1, island span)` | cWaterInfoMap lookup in psRiver/psLake (r shrinks view depth by 0.8, b duckweed, a painted foam) | `sub_141daaf70`: 0x141dab070 `48 8B 48 08`, 0x141dab07f `48 8B 89 80 00 00 00`, 0x141dab08b `8B 41 08` -> CVTSI2SS, 1/x at 0x141dab0a1; same for +0xC: (1/[[[0x1462bc740]+8]+0x80]+8, 1/..+0xC). The same map's +8/+0xC sizes the session grid (`sub_141d18d70`, `8B 42 08` at 0x141d18dab, then `99 / 2B C2 / D1 F8` = signed /2) | engine PROVEN; .a7tinfo size = map +8 INFERRED; `max(1, ..)` fallback is a viewer rule | Keep the data path; drop or label the fallback |
| Rendering/Dx12Viewer.Water.cs:811-816 and :404-409 | session fills (255,255,0,0) and (127,127,255,0) typed | cWaterInfoMap / cWaterFlowMap background around and between islands | `sub_141d18d70`: 0x141d18dd4 `C7 45 30 FF FF 00 00`; 0x141d18ed3 `C7 45 30 7F 7F FF 00` | PROVEN (values equal) | EC.Imm(0x141d18dd4, "C74530", 4), EC.Imm(0x141d18ed3, "C74530", 4) |
| Dx12Viewer.Water.cs:428-433, 835-840; :435-436, 842-843; :461-478, 868-885 | rotated session placements not pasted; offset (CellX - SessionCellX) * 0.5; island-only fallback overwrites the island's own 1-texel border with the fill | infos/flow under neighbouring islands; island border texels when no MapTemplate/Size | `sub_141d19000` pastes per cell through the island 2x3 matrix at island +0x44..+0x58 (lead, ENGINE-MAP); the matrix setter is NOT FOUND | viewer rules (labelled); matrix NOT FOUND | Needs the matrix setter |
| ShippedInlandWater.cs:412 | `RenderFlags ?? 3` | cInlandWaterFlags: IWF_BLEND_AT_START (1) / END (2) fade the strip ends (fx:630-638) | `sub_140da6080`: 0x140da60d3 `45 8D 4C 24 03` LEA R9D,[R12+3] with R12D = 0, field +0x1c; lake `sub_14105e000`: 0x14105e043 `41 B9 03 00 00 00` | PROVEN | DONE 2026-12-02: shipped path and RiverMesh both read `InlandWaterDefaults.River/LakeRenderFlags` |
| ShippedInlandWater.cs:595-597 | origin = floor(min), size = ceil(max) - origin | cluster texture origin/size (cClusterFlowOriginWS / TextureSize) | `sub_141e41340`: 0x141e41367 `F3 0F 2C 39` CVTTSS2SI EDI,[RCX] and 0x141e4136e CVTTSS2SI R13D,[RCX+4] (truncation, not floor); ceilf at 0x141e4137d / 0x141e4138a then CVTTSS2SI 0x141e4138f / 0x141e41394; recSize 1/W, 1/H, or 1.0 when 0 (MOVSS [0x14550d868] at 0x141e414a1) | PROVEN; floor == trunc only for min >= 0 (engine is in session space, min > 0; viewer island-local can go below 0 at an island edge) | Use truncation |
| ShippedInlandWater.cs:697 | `cClusterFlowRecTerrainSize = 1/GridWorldX, 1/GridWorldZ` (0 when unknown) | terrain height under the flow raster (water_cluster_flow.fx:150) | `sub_141e420b0`: 1.0 / [[obj]+0x80]+8 and +0xC -> cbuffer +0xc8/+0xcc; binds that map's +0x80 as cFlowTerrainHeightTex | INFERRED: engine = session terrain size; viewer = its island-local height texture's size, consistent with the texture it binds; the 0 fallback is a viewer rule | From the bound height texture's world size |
| ShippedInlandWater.cs:390 | river knots kept only when `Width > 0` | knots without a width are dropped before the strip | Knot serializer `sub_141fb5480` writes "w" (+0x2c) only when non-zero (epsilon compare), so an absent w is 0.0; `sub_141e3fff0` takes every 0x1c-byte point (x,y,z,w,u0[3]) with no width test; the gameplay packer of those points is NOT FOUND | INFERRED viewer rule (no shipped river has an absent/zero width, trunk census) | DONE 2026-12-02: knots kept (absent width = 0) |
| RiverMesh.cs:689-797 (EarClip: zero-area 1e-6 :698, convex >= -1e-6 :746, inside-or-on-edge 1e-6 :773, MostConvex fallback :780, no vertex merge) | lake triangulation | lake triangles (same area for simple polygons; differs only for degenerate/self-intersecting rings) | `sub_141e3f440`: orientation from summed signed acos turning angles clamped to [-1, 1] ([0x14550e1b0] = -1 at 0x141e3f78e, [0x14550d868] = 1 at 0x141e3f62c); vertex merge 1e-6 ([0x14550d424] at 0x141e3fbe2, [0x14550e074] = -1e-6 at 0x141e3fbd9), reuse within 0.001 ([0x14550d460] at 0x141e3fbeb); ear test per trunk WATER.md §4 (not re-verified) | viewer epsilons/fallback NOT FOUND in the engine (viewer rule); engine constants PROVEN | EC.Float(0x14550d424 / 0x14550e074 / 0x14550d460) |
| ShippedInlandWater.cs:419 | `List.Sort` (unstable) by Order | order of equal RenderOrder | `sub_141f28cd0` is std::sort (introsort, also unstable), comparator `[a+0x20] < [b+0x20]` | INFERRED (tie order NOT FOUND for both) | none |
| InlandWaterVertex117.cs:73, :181-182 | `Unorm8 = (int)((v*0.5+0.5)*255+0.5)`; shores `p +/- B*(w*0.5)` | strip N/T/B bytes and shore positions | `sub_141e3fff0`: MOVSS [0x14550d700] = 0.5 at 0x141e40333 / 0x141e40809, [0x14550de68] = 255 at 0x141e4036d / 0x141e40380 / 0x141e40812 | PROVEN (values equal) | EC.Float(0x14550d700), EC.Float(0x14550de68) |
| InlandWaterVertex117.cs:64-70 (used :164, :171, :184) | flags RightShore 1, Start 2, End 4 | vertex Flags (start/end fade, flow IsStartEnd) | `sub_141e3fff0`: `C7 44 24 4C xx 00 00 00` at 0x141e404d4 (2), 0x141e40556 (3), 0x141e409af (4), 0x141e40a34 (5); interior 0/1 | PROVEN | EC.Imm(0x141e404d4, "C744244C", 4) etc. |
| ShippedInlandWater.cs:391 (InlandWaterVertex117.cs:133) | river < 2 points, lake < 3 points: no mesh | | river 0x141e4001f `41 83 F8 02` CMP R8D,2 / JB (`sub_141e3fff0`); lake 0x141e3f4ae `41 83 FE 03` CMP R14D,3 / JB (`sub_141e3f440`) | PROVEN | EC.Imm(0x141e4001f, "4183F8", 1), EC.Imm(0x141e3f4ae, "4183FE", 1) |
| ShippedInlandWater.cs:396-403 | bounds: river p +/- w*0.5 in x/z, lake the points | cluster AABB | `sub_141e3e3e0`: init 0x7f7fffff / 0xff7fffff; type 1 MOVSS [0x14550d700] = 0.5 at 0x141e3e4d0 on x, y and z; other types the points. Type 1 -> strip, types 0/2 -> `sub_141e3f440` | PROVEN (viewer omits y; unused by clusters) | EC.Float(0x14550d700) |
| ShippedInlandWater.cs:456 | lake vertex N = +Y, T = +X, B = -Z, uv/flow/flags 0 (typed vectors) | packs to 80 FF 80 00 / 80 80 FF 00 / 00 80 80 00 | `sub_141e3f440`: 0x141e3f560 `C7 45 84 80 FF 80 00`, 0x141e3f567 `C7 45 88 80 80 FF 00`, 0x141e3f56e `48 C7 45 8C 00 80 80 00` | PROVEN (bytes equal) | EC.Imm(0x141e3f560, "C74584", 4), (0x141e3f567, "C74588", 4), (0x141e3f56e, "48C7458C", 4); write the bytes, not vectors |
| ShippedInlandWater.cs:677 | `cInlandWaterHeightOffset = 0` | vertical offset of every river/lake | Render-object ctor `sub_141e77310` zero-fills +0x40..+0x6b: 0x141e7743a `44 89 7F 68` MOV [RDI+0x68], R15D (R15 = 0); packed by `sub_141e42910` 0x141e42be3 `8B 47 68` / 0x141e42be6 `89 46 7C`. Changes only via MoveRiverLevel (ENGINE-MAP lead) | PROVEN (corrects "ctor NOT FOUND" in ANNO1800-WATER-ENGINE-MAP.md) | EC.Is(0x141e7743a, "44897F68") |
| ShippedInlandWater.cs:389 | colour = ((c>>16)&255, (c>>8)&255, c&255) / 255f | cInlandWaterColor, no sRGB | `sub_141e42910`: MOVSS [0x14550de68] = 255 at 0x141e42a8c, per-channel divide; flags +0x18 -> +0x74, turbidity +0x1c -> +0x78 (0x141e42bdd `8B 47 1C` / 0x141e42be0 `89 46 78`) | PROVEN | EC.Float(0x14550de68) |
| ShippedInlandWater.cs:408 | `RenderOrder ?? 0` | draw / flow order | `sub_140da6080`: 0x140da661c `4D 8D 46 24` LEA R8,[R14+0x24], 0x140da6620 `45 33 C9` XOR R9D,R9D, "RenderOrder" 0x1451286e0 (LEA 0x140da6623) | PROVEN | EC.Is(0x140da6620, "4533C9") |
| ShippedInlandWater.cs:1112 | groups (W+15)/16, (H+15)/16 | csDilateFlow dispatch | `sub_141e41e70`: 0x141e41e8f `41 8D 41 0F`, 0x141e41e93 `C1 E8 04`; H 0x141e41ea1 `83 C0 0F`, 0x141e41ea4 `C1 E8 04`; dispatch CALL [RAX+0xC8] at 0x141e42004; numthreads(16,16,1) water_cluster_flow.fx:184, :290 | PROVEN | EC.Imm(0x141e41e8f, "418D41", 1), EC.Imm(0x141e41e93, "C1E8", 1) |
| ShippedInlandWater.cs:598-599, :1038 | flow raster R8G8B8A8_UNorm, cleared to 0 | | ClusterFlow `RenderTarget = R8G8B8A8` (water_cluster_flow.fx:345); "InlandWaterCluster_FlowTex" format code 6 at 0x141e413ed `C7 45 9F 06 00 00 00`; target begun by `sub_141db3080` (call 0x141e41939) with viewport (0,0,W,H,0,1); clear colour NOT FOUND | format PROVEN (shader); clear 0 INFERRED | Enum 6 through the name map `sub_141eeb3a0` |
| Water/EngineWaterTextures.cs:40-43 | cNoiseTex = noise_tex_3_16.png "INFERRED from load order" | psRiver cNoiseTex (t5) | `sub_141e66650`: the slot found by name "cNoiseTex" (0x14520aa20, LEA 0x141e668e7) is bound with the handle loaded from 0x14520aaa0 (LEA RDX at 0x141e6672b) | PROVEN (comment understates it) | Read the UTF-16 string at 0x14520aaa0 |
| Water/EngineWaterTextures.cs:27-43 | texture paths typed next to their string VAs | noise / duckweed / foam inputs of psRiver/psLake | strings verified: 0x14520aaa0, 0x14520ab00, 0x14520ab50, 0x14520d480, 0x14520d530 (LEA 0x141ec38bf), 0x14520d590 (LEA 0x141ec3936), 0x14520d6b0 | PROVEN | DONE: `Entry.Path` reads the UTF-16 literal at each VA (`EngineConstant.WideString`) |
| ShippedInlandWater.cs:662-668 | lakes get zeroed cluster fields | none (psLake reads no flow) | `sub_141e42910` keeps the previous object's cluster fields when an object has no cluster; texture size defaults to (1,1,1,1) [0x14550f640] at 0x141e42c39 | PROVEN; no visual | none |
| Water/RiverFlowMap.cs:52 (WaterInspect.cs:506) | `MaxWaterHeight = 8f` | flow .b scale (CPU map and inspector only) | `#define MAX_WATER_HEIGHT 8.0` water_cluster_flow.fx:10 (shipped shader, not the exe) | PROVEN (shader text) | Parse the define from the shipped .fx |
| Water/RiverFlowMap.cs:49 | `MaxRiverFlowSpeed = EC.Float(0x145207e0c)` | flow speed clamp/scale | [0x145207e0c] = 0x41000000 = 8.0; `sub_141e76f30` LEA R9 at 0x141e76f5d | PROVEN (address right) | already read |
| Water/RiverSpline.cs:46, :49, :56; RiverMesh.cs:315-423; WaterPass.cs:903-923 | ported ribbon: flattened Bezier (EC 0x14550d460 = 0.001, 0x14550d580 = 0.1, both verified), MaxDepth 24, 1e-8 / 1e-12 fallbacks, fade flags | no image: `WaterPass.RiverPipeline` is never assigned in src/, so `HasRivers` is false and `DrawRivers` draws nothing; the mesh feeds reports and the inspector only | engine draws stored knots only (`sub_141e3fff0`, no Bezier evaluation) | viewer rule, no visual | none |
| Water/RiverFlowMap.cs:199-212, :581, :641 | CPU flow map: one union map, 0.125 back-offset, 1/256 snap | uploaded to WaterPass t58, which no drawn pass reads; inspector only | 0.125 from water_cluster_flow.fx:150 (shader); 1/256 = D3D subpixel (device); union map = viewer rule (engine: per cluster) | INFERRED / viewer rule, no visual | none |
| Water/WaterStencil.cs:61-71 | Anno 1800 stencil WaterRef 4, cut-out 1, ocean ref 5 typed | decal gating; the shipped inland PSOs take the compiled state blocks | defines.fxh:71 WATER_CUTOUT_STENCIL_REF 0x01, :73 WATER_STENCIL_REF 0x04 (shipped shader) | PROVEN (shader text) | DONE 2026-12-02: `WaterStencil.LoadShipped` parses data/shaders/include/defines.fxh (ocean ref = cut-out \| water); NOT FOUND keeps the captured scheme |
| Water/WaterfallScene.cs:289; Rendering/Dx12Viewer.WaterfallVolumeLines.cs:494 | ColorBoost = pow(b*0.07, 2.1) + 1 | waterfall particle brightness | cited `FUN_141ede090`: no pdata function at 0x141ede090 in this exe, no RIP constant there, and 0.07 (0x3d8f5c29) is in neither .xtext nor .rdata | NOT FOUND (by this audit) | none until re-located |
| Water/WaterfallTextures.cs:56 | 2*pi/255 (then *0.5) | waterfall rotation decode | `sub_141edba50`: [0x14550dc44] = 2*pi at 0x141edbb06, [0x14550de68] = 255 at 0x141edbb0e, [0x14550d700] = 0.5 at 0x141edbb16 | PROVEN | EC.Float of the three |
| Rendering/Dx12Viewer.WaterfallVolumeLines.cs:660-661; Passes/WaterfallPass.cs:355-356 | age desync 0, loop guard 0.0001 | waterfall loop phase | engine (ptr & 0xfff) % 37 / 37 of the effect heap address (0x141cb48f0, ENGINE-MAP lead): not derivable from data | viewer rule (labelled) | none |
| Rendering/Dx12Viewer.ShippedModelWater.cs:598-606 | model water (canals, fountains, pools) instance word: colour nibbles *15, y = (y+4)*512, EffectsEnabled bit 16 = 1, atlas 0 | object water placement and effects flag | layout model_base.fxh:98-111, :179-213 (shipped shader); exe packer NOT FOUND; EffectsEnabled = 1 means "no sequence running" | layout PROVEN (shader); bit 16 INFERRED | none |
| Sequence/IslandWater.cs:234; :341-357 | knots of every `<Path>` concatenated; hex `WaterColor` read little-endian | spline input; 2 lake colours | data (island document, FileDB raw bytes); BezierPath serializer `sub_140d01120` per trunk (not re-verified) | INFERRED (data rules) | data |

### Corrections to existing notes found while auditing

- ANNO1800-WATER-ENGINE-MAP.md "Cluster flow map": "then one device call per cluster (vtable +0x150) = the viewer's single
  csDilateFlow; no csExpandFlow" is wrong. The +0x150 call (0x141e41ded) only writes the cluster texture; `sub_141e41340`
  then dispatches technique 1 (ExpandFlow) and technique 2 (Dilate) ping-ponging through "InlandWater_TempFlowTex".
- ANNO1800-WATER-ENGINE-MAP.md "cInlandWaterHeightOffset": the initial 0 is set by the render-object ctor `sub_141e77310`
  (0x141e7743a, zero fill of +0x40..+0x6b).
- EngineWaterTextures.cs: the cNoiseTex pairing is PROVEN by `sub_141e66650`, not only inferred from order.
- The viewer's cluster rule (per-point squares) is not the engine's; the engine groups rivers by 8 m cells of their AABBs.

## J. Waterfall audit

_Merged from `work/water/fresh/ANNO1800-WATERFALL-AUDIT.md` on 2026-12-01; content unchanged except heading levels._

Read-only audit, 2026-12-01. Scope: `src/IslandEditor.Viewer/Passes/WaterfallPass.cs`, `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Waterfalls.cs`, `src/IslandEditor.Sequence/WaterfallEffect.cs`, and what they call for waterfalls: `Water/WaterfallScene.cs`, `Water/WaterfallTextures.cs`, `Rendering/Dx12Viewer.WaterfallVolumeLines.cs`, `IslandEditor.Rendering/Shaders/Waterfall.hlsl`, `Sequence/PlacedParticleEffect.cs`, `Sequence/IslandPlacementAssets.cs` (placement transform), `App/Program.Viewer.cs` (load and log).

Evidence: Anno1800.exe in Binary Ninja (view_3) and the `tools/re-scan` byte scanners; shipped `data/shaders/fx/particle.fx` (extracted from the install with `SequenceCore --archive-cat`), `work/engine/fx/functions_particle.fxh`, `constants_particle.fxh`, `functions.fxh`, `defines.fxh`; the six shipped waterfall `.cfg` and all 20 waterfall `.rdp` documents, extracted from the install. Addresses are Anno1800.exe virtual addresses. A `[0x1455…]` value is a `.xtext` data constant. Rows are ordered by visual impact, highest first.

| file:line | literal/rule | meaning | engine source | status | how to read it at run time |
|---|---|---|---|---|---|
| WaterfallEffect.cs:576-580, WaterfallTextures.cs:147-151 (also drawn by Dx12Viewer.WaterfallVolumeLines.cs:151) | `T_Colors` bytes decoded as R=byte0, G=byte1, B=byte2, A=byte3 | per-tick particle RGBA | colour bake `sub_141edc110`: `mov edx,[r8+rcx*4]` 0x141edc238 (one LE uint32 per tick); A=`edx>>24` 0x141edc24f; R=`(edx>>16)&0xff` 0x141edc260 `c1e810`/0x141edc263 `0fb6c0`; G=`(edx>>8)&0xff` 0x141edc274; B=`dl` 0x141edc286; stored R,G,B,A at 0x141edc295..0x141edc2a7; /255 `[0x14550de68]` 0x141edc181. Data: 7 of 20 waterfall `.rdp` have byte0 != byte2 (`waterfall_foam` first tick `ea 69 0a`: engine RGB 0.04/0.41/0.92, viewer 0.92/0.41/0.04). `waterfall_foam`/`_foam_02` are placed by `animated/waterfall_01.cfg`. Every other particle stream this pass draws has the same swap | PROVEN; FIXED (WaterfallEffect.cs decodes LE ARGB) | decode each tick as LE uint32 ARGB: R=byte2, G=byte1, B=byte0, A=byte3 |
| WaterfallScene.cs:176-290 (entries drawn), :313-316 (omission) | `DAYNIGHT_TRANSFORM` is read but not applied, so every PARTICLE entry draws at all times | `waterfall_01.cfg` and dlc06 `waterfall_01_darker.cfg` ship `waterfall_falling_white_new.rdp` twice at the same ORIENTATION_TRANSFORM (0, 4.195239, 0): entry 0 is TimeSlice 4 with Color (3,3,3); entry 4 is TimeSlice 1 with Color (0.733,0.745,0.769); both have FadeTime 3. The viewer draws both, so the main curtain gets a 3x-colour copy over the 0.75 copy | reader `sub_14f91acf0`: Conditions +0x18, FadeTime +0x20 (ref 0x14f91ad26), ApplyRandomOffset +0x24, TimeSlice byte +0x25 (`sub_141c24310`, ref 0x14f91ad4f). The only pointers to the reader are vtable slots in the protected `.text1` (0x14d7ce954, 0x151603722); the code that consumes +0x25 was not reached | reader PROVEN; TimeSlice meaning and fade NOT FOUND | trace the DAYNIGHT transformer's update vfunc that reads +0x25. Until then, drawing both copies is a viewer rule; report it as a tracked placeholder |
| WaterfallScene.cs:284 (`emitter.DarkenAtNight ?? false`); feeds WaterfallPass.cs:387 and Dx12Viewer.WaterfallVolumeLines.cs:226 | DarkenAtNight defaults to false when the key is absent | night darkening `1 - cDayNight.y*0.65*DarkenAtNight` (particle.fx:890) | PARTICLE cfg reset `sub_141cb5ed0`: `66 c7 83 d8 00 00 00 00 01` at 0x141cb5f82 sets AlwaysVisible(+0xd8)=0 and DarkenAtNight(+0xd9)=1. Reader `sub_141cb6070` 0x141cb61ec reads `DarkenAtNight` into +0xd9 with `sub_140077d90`, which does not write the field when the key is absent. Data: `waterfall_02_bttm.cfg` (bottom_vapor) and `animated/waterfall_01.cfg` (3 entries) omit the key | PROVEN, MISMATCH (engine default 1) | absent DarkenAtNight = 1, read from the reset function (the same table as EngineConfigSchema.cs:74-75). Night brightness of those falls is otherwise up to 1/0.35 = 2.9x too high |
| Waterfall.hlsl:353-487 (no `ComputeScattering`/`ApplyScattering`), WaterfallPass.cs (no inscattering input) | quad-pass particles get no aerial extinction or inscattering | psParticle calls `ApplyScattering(output.Color.rgb, Extinction, Inscattering, PositionWS)` (particle.fx:949); the VS scales Inscattering by `ParticleInscatteringFactor` | per-draw-call buffer in `sub_141d985a0`: InscatteringFactor = draw-call byte5 bit0 (Additive) ? 0 : 1, at 0x141d9947f..0x141d99494 (`shr rax,0x28; test al,1`; xmm6=0 or xmm14=1.0), written to `[r15+rsi*8+8]` | PROVEN (engine); the viewer's omission is a viewer rule | run the shipped particle `.fxo` for the quad pass, as Dx12Viewer.WaterfallVolumeLines.cs already does for line streams; factor = Additive ? 0 : 1 |
| WaterfallScene.cs:260-290, WaterfallPass.cs:226-244 | a `WaveParticle 1` material is drawn as a visible colour quad | `waterfall_foam_wave.rdp` (WaveParticle 1, `animated/waterfall_01.cfg` entry 2) | material reader `sub_141edc370` stores WaveParticle at record +0x13 (`lea r8,[rbp+0x33]` 0x141edcb0d). `sub_141ede250` splits draw calls on +0x13 and keeps it as draw-call byte 0, and wave draws are excluded from the soft flag (0x141d994d0 `test r13b,r13b`). Technique builder `sub_141cb6f40` mode 6 pushes `PARTICLE_WAVE_PARTICLE`. particle.fx:228-235 (WAVE branch) writes PositionPS into `cParticlePhysicalWavesArea` space, which is the wave map, not the colour target | reader and define PROVEN; the routing of mode 6 out of the colour pass is INFERRED | WaterfallEffect.cs:786 already reads Material/WaveParticle. Route such streams to the physical-waves pass and do not draw them in the colour pass |
| WaterfallPass.cs:355-366, Dx12Viewer.WaterfallVolumeLines.cs:660-668, Waterfall.hlsl:141 | age = frac(sceneSeconds / loop); desync 0; per-instance multiplier 1; every stream wraps | particle age in [0,1) | `sub_141cb48f0`: age = elapsed / (FrameCount[rdp+4] * FrameTime[rdp+8] * TimeScale[cfg+0xcc] * inst[+0x4c]) (0x141cb4939..0x141cb4956; `f3410f5982cc000000` mulss [r10+0xcc]; `f30f59414c` mulss [rcx+0x4c]). If Looped: `+ ((ptr & 0xfff) % 37) * [0x14550d4f8]=1/37` (0x141cb495f `81e1ff0f0000`, 0x141cb497a `6bc025`, 0x141cb4986). Wraps only when Looped and age > `[0x14550d868]`=1.0 (0x141cb4997). Elapsed = gameTime[(*0x4d60)+0x34] - inst+0x48 (`sub_141cb49d0`); inst+0x4c is set to 1.0 at 0x141cb3aff `c7424c0000803f` and also written at 0x141cb48c0 | formula PROVEN; TimeScale multiplies the period: EXACT. Instance pointer, spawn tick and the caller that writes +0x4c: NOT FOUND | keep the 0 desync as a tracked placeholder (already logged). Do not wrap streams with Looped 0 |
| WaterfallPass.cs:87 | alpha pipeline blend typed as `BlendDescription(SourceAlpha, InverseSourceAlpha, One, InverseSourceAlpha)` | sbParticleAlpha | particle.fx:1126-1132 `sbParticleAlpha` = `STANDARD_ALPHA_BLEND_STATES` (defines.fxh:258-263: SrcBlend SRC_ALPHA, DstBlend INV_SRC_ALPHA, SrcBlendAlpha INV_DST_ALPHA, DstBlendAlpha ONE); ParticleDefault p0 slot 0 (particle.fx:1201) | PROVEN. Colour equation EXACT, alpha equation MISMATCH | read state block slot 0 from the particle `.fxo` with `ShippedPipelines.TargetBlend(document, pass, 0)`, as the additive pipeline already does for slot 2 (Dx12Viewer.WaterfallVolumeLines.cs:329) |
| WaterfallScene.cs:289, Dx12Viewer.WaterfallVolumeLines.cs:494 (comment WaterfallScene.cs:61) | ColorBoost factor `pow(byte * 0.07, 2.1) + 1`; the comment says "literal 0x400ccccd = 2.1" | material colour boost (ParticleMaterialParams.y) | `sub_14f9c75a0` (via `j_` 0x141ede090): exponent xmm1 = `[0x14550da78]` = 0x400ccccd = **2.2** (0x14f9c75b4 `f30f100dbc64b4f5`); byte * `[0x14550dc58]`=7.0 (0x14f9c75ea) / `[0x14550dde8]`=100.0 (0x14f9c75f2); powf `sub_1443fe4c0`; + `[0x14550d868]`=1.0 (0x14f9c75ff); stored to record+0x54. Data: only `waterfall_bottom_fog` ships ColorBoost 14 (1.9584 in the viewer, 1.9565 in the engine) | PROVEN, MISMATCH (exponent is 2.2) | `EngineConstant.Float(0x14550da78)`, `(0x14550dc58)`, `(0x14550dde8)` |
| Waterfall.hlsl:194/210 and WaterfallPass.cs:376 (the quad path ignores IsEmitterBound); Dx12Viewer.WaterfallVolumeLines.cs:222 (`IsEmitterBound == true`, so absent = unbound) | the emitter matrix is always the full placement quaternion; an absent flag counts as unbound | emitter-bound vs per-tick emitter history | reset 0x141cb5f77 `48 c7 83 d0 00 00 00 00 00 00 01` sets IsEmitterBound(+0xd3)=1 by default. Flag bit1 comes from `[rbx+0xd3]` at 0x141d9949b..0x141d994a7. The unbound path `sub_141cb52f0` writes per-tick (pos, yaw) with a yaw-only extraction (atan2, singularity thresholds ±0.449), which drops pitch and roll | PROVEN. All six waterfall cfgs ship IsEmitterBound 1, so waterfalls are EXACT. The rule is wrong for unbound streams the same pass draws | honour the flag in the quad path; an absent key means 1 |
| Waterfall.hlsl:381-387 (PS clamp one texel inside the cell), WaterfallPass.cs:472 (s0 linear-wrap for t5) | atlas cell inset done by clamping UVs, with a wrap sampler | crop inset and atlas addressing | `sub_141d985a0` crop loop: when MovieFPS == `[0x14550e1b0]`=-1, record+0x18 (mesh) is null and the texture exists, the crop is shrunk on the CPU: x += 1/w, y += 1/h, z += -2/w, w += -2/h (0x141d988c3..0x141d98925; -2.0 from `[0x14550e200]`; w/h = u16 at tex+0xac/+0xae). psParticle samples `cParticleMaterialTex` with `cLinearClampSampler` (particle.fx:844) | PROVEN. Viewer rule differs (clamp vs remap, wrap vs clamp); about 1 texel at cell edges | apply the inset in BuildCrops (Dx12Viewer.Waterfalls.cs:300), drop the PS clamp, bind a linear-clamp sampler for t5 |
| WaterfallTextures.cs:100-123 (outside the life: position = neutral centre 0.5, rotation = previous q, scale w = material) | texels outside a particle's life | track values sampled by linear filtering at birth and death, and by the marching volume line behind the head | position bake `sub_141edb4b0` writes no texel outside the life for non-line streams. When any material has LineType 1 (loop over record+0x58), it writes the nearer endpoint sample (start or last). Scale bake `sub_141edbe70` writes (0,0,0,0) including w (material 0). Rotation bake `sub_141edba50` writes only the life columns | PROVEN. Viewer rule; matters most for the LineType-1 streams sent to the volume line | for line streams copy the nearer endpoint sample; write w=0 outside the life |
| WaterfallScene.cs:218-233, 278-279, 289; WaterfallPass.cs:378-389 | stream ViewAligned, Additive and ColorBoost taken from the first particle's material; one blend per stream | per-material parameters | `sub_141d985a0`: ParticleMaterialParams[i].x = record+0x10 (ViewAligned) 0x141d989aa..0x141d989ba; .y = record+0x54 0x141d989c0. Draw calls split per material run on Additive/Refractive/Wave/LineType/textures (`sub_141ede250`) | PROVEN. No shipped waterfall stream mixes values, so EXACT for waterfalls | upload params per material into the t6 row (Dx12Viewer.WaterfallVolumeLines.cs:493-496 already does) |
| WaterfallPass.cs:368-373, Dx12Viewer.WaterfallVolumeLines.cs:651-654, Waterfall.hlsl:157 | ParticleColor = (cfg Color, cfg Alpha) | per-config colour | `sub_141d985a0` 0x141d990e3..0x141d9917b: ParticleColor = (inst+0x80 packed ARGB: R=byte2, G=byte1, B=byte0, A=byte3, each /255) * (Color.x[cfg+0xe0], .y[+0xe4], .z[+0xe8], Alpha[+0xec]). inst+0x80 is the render object's packed colour, whose alpha `sub_141cb49d0` fades with the 1200.0 and 1500.0 visibility timers | cfg part PROVEN EXACT; per-instance colour NOT FOUND (its source for static island objects) | find the object colour source; until then 0xFFFFFFFF as a tracked placeholder |
| WaterfallScene.cs:269-271; omission text :298 ("the engine's default is not recovered") | absent Color = (1,1,1), Alpha = 1, TimeScale = 1 | cfg defaults | reset `sub_141cb5ed0`: Color (1,1,1) 0x141cb5f2d..0x141cb5f56 (`[0x14550d868]` and imm 0x3f800000); TimeScale 0x141cb5f6d `c783cc0000000000803f`; Alpha 0x141cb5f91 `c783ec0000000000803f`; WindImpact 0 at 0x141cb5f8b | PROVEN EXACT; the log text is stale | cite the reset addresses instead of logging an omission |
| WaterfallScene.cs:282-283, 285-286 | absent UseDepthBias, UseVeryHighDepthBias, ReceiveShadows and SoftParticles default to false | cfg flag defaults | the same reset qword at 0x141cb5f77 leaves +0xd0..+0xd7 = 0 except +0xd3. Reader offsets (`sub_141cb6070`): ReceiveShadows +0xd0, SoftParticlesEnabled +0xd1, EarlyPass +0xd2, IsEmitterBound +0xd3, UseDepthBias +0xd4, UseVeryHighDepthBias +0xd5, AdaptTerrainHeight +0xd6, DelayFadeOut +0xd7 | PROVEN EXACT | as above |
| Waterfall.hlsl:458-481, WaterfallPass.cs:393-394 | soft fade gated by the cfg flag and by the depth copy being valid | ParticleFlags bit4 | 0x141d994ab..0x141d994fe: bit4 = SoftParticlesEnabled[+0xd1] && arg4 == 3 && no mesh && (vcall false or not WaveParticle). arg4 is the list index passed by `sub_141d96c80` (3 for the +0xf8 list). Other bits: bit1 IsEmitterBound, bit3 UseDepthBias [+0xd4], bit5 DarkenAtNight [+0xd9], bit6 UseVeryHighDepthBias [+0xd5], bit2 sorting (0x141d99500..0x141d99535) | bits PROVEN; the meaning of list 3 is INFERRED (the main list, not EarlyPass) | none for waterfalls (EarlyPass 0) |
| WaterfallEffect.cs:429, 432, 435, 438 (ANNO1800-HARDCODE-AUDIT.tsv:209-212) | PositionStride 6, RotationStride 3, ScaleStride 3, ColorStride 4 | bytes per tick of the T_ streams | `sub_141edb0f0`: T_Positions length == TotalTickCount*6 (0x141edb15d `438d0476` lea eax,[r14+r14*2]; 0x141edb161 `03c0` add eax,eax; compared at 0x141edb1b2 `394318`); T_Rotations == *3 (0x141edb1d0 `478d3c76`, cmp 0x141edb1ff `44397b18`); T_Scales == *3 (cmp 0x141edb23f `44397b18`); T_Colors == *4 (0x141edb25e `468d34b500000000`) | PROVEN EXACT | the strides are format facts; the checks mirror the exe |
| WaterfallEffect.cs:441 (ANNO1800-HARDCODE-AUDIT.tsv:213) | OcclusionStride 4 | T_Occlusion bytes per tick | the exe has no `T_Occlusion` string (`sref.py T_Occlusion` finds none). The stream is not baked by `sub_141edb0f0`. Only `waterfall_stream_top.rdp` ships it, and no waterfall cfg places that document | NOT FOUND (the engine never reads it) | data-measured only; keep it as an unread field |
| WaterfallEffect.cs:450, 559-570 (ANNO1800-HARDCODE-AUDIT.tsv:214) | PositionDivisor 32767 | int16 to box coordinate | `sub_141edb4b0`: `movss xmm10,[0x14550d434]` = 3.0518509e-05 = 1/32767 (0x141edb577 `f3440f1015b41e6303`), then *0.5+0.5 with `[0x14550d700]` (0x141edb580); world = raw*(1/32767)*Extents[rdp+0x20] + Center[rdp+0x14] | PROVEN EXACT | `EngineConstant.Float(0x14550d434)` |
| WaterfallEffect.cs:571-574, WaterfallTextures.cs:140-144 | scale byte/255; material stored in w as the raw byte | scale track | `sub_141edbe70`: /255 `[0x14550de68]` (0x141edbee0); w = material * `[0x14550d480]` = 1/256 (0x141edbee8) | PROVEN. A raw byte gives the same UNORM8 result for material < 128 | `EngineConstant.Float(0x14550de68)`, `(0x14550d480)` |
| WaterfallTextures.cs:56-62 (ANNO1800-HARDCODE-AUDIT.tsv:698) | `TwoPiOver255`, half angles, composition qY(-2h1)*qZ(-2h2)*qX(-2h0) | T_Rotations decode | `sub_141edba50`: 2pi `[0x14550dc44]` (0x141edbb06 `f30f100d36216303`), 255 `[0x14550de68]` (0x141edbb0e), 0.5 `[0x14550d700]` (0x141edbb16). Hemisphere flip with -1.0 `[0x14550e1b0]` (0x141edbb1f) when the xyz dot with the previous tick is < 0, skipped for the first tick | constants and flip PROVEN EXACT; axis order and signs INFERRED (the doc's exhaustive search; not re-derived from the sin/cos products here) | `EngineConstant.Float` for the three constants |
| WaterfallTextures.cs:43 (ANNO1800-HARDCODE-AUDIT.tsv:696) | PositionBytesPerTexel 8 (R16G16B16A16_FLOAT) | position texture format | `sub_141edb4b0` sets the texture desc format enum to 0x1f; the bake buffer is (w*h)<<2 bytes (`sub_141edb0f0`), so 4 bytes per texel | engine enum and 4 B PROVEN; enum 0x1f = R10G10B10A2 INFERRED (doc) | a viewer deviation (same decode, more precision); keep it tracked |
| WaterfallTextures.cs:46 (ANNO1800-HARDCODE-AUDIT.tsv:697) | ColourBytesPerTexel 4 | rotation, scale, colour and born texel size | format enum 6 set by `sub_141edba50`/`sub_141edbe70`/`sub_141edc110`/`sub_141ede840`; 4 bytes per texel | PROVEN (size); enum 6 = R8G8B8A8_UNORM INFERRED | - |
| WaterfallTextures.cs:160-167 | born row = (start/255, round(j/N*255)/255, min(lifetime,255)/255, 1) | cParticleBornTex | `sub_141ede840`: R = low byte of start (0x141edea84 `movzx r10d, byte`); G = **trunc**(min(j/N*255, 255)) (`cvttss2si` 0x141edeac8); B = lifetime with 256→255 (0x141edeae1 `cmp ecx,0x100`, cmove 0xff); A = 1.0 (0x141edeb37); /255 `[0x14550de68]` (0x141edea71) | PROVEN | DONE 2026-12-02: truncates like the exe |
| WaterfallEffect.cs:453 (TickSeconds = FrameTime/1000) | FrameTime is in milliseconds | tick length | `sub_141cb48f0` divides an integer elapsed (`cvtsi2ss` 0x141cb4934) taken from gameTime[(*0x4d60)+0x34] by FrameCount*FrameTime*...; `sub_141cb49d0` compares the same elapsed against 1200.0/1500.0 fade times | INFERRED (an ms integer clock) | - |
| WaterfallEffect.cs:631-632 | Lifetime = ((end - start + FC) % FC) + 1 | samples per particle | `sub_141edba50` (life = end-start, or FC-start+end; count = life+1); `sub_141ede840` 0x141edeacd..0x141edeadf | PROVEN EXACT | - |
| WaterfallEffect.cs:603, 606, 607 (`Looped`/`SelfOcclusion`/`Lighting ?? false`) | absent flag = false | rdp header defaults | `sub_141edac80` ANDs these readers' results into the document ok-flag (0x141edaf4b..0x141edaf84 `and byte [rbp+0x48],al`), so a missing key fails the load. DoSort (+0xd) and Invincible (+0xe) are optional and default to 0 (0x141edaede `mov word [r12+0xd],0`). Offsets: FrameCount +4, FrameTime +8, Looped +0xc, MaxScale +0x10, Center +0x14, Extents +0x20, Lighting +0x40, SelfOcclusion +0x41, MaxSH +0x44 | PROVEN. A viewer default for required keys is a viewer rule (all shipped docs carry them) | refuse the document like the exe |
| WaterfallEffect.cs:489, WaterfallTextures.cs:164 | no FrameCount upper bound; start frame clamped to 255 | frame limit | `sub_141edac80` rejects FrameCount > 256 (0x141edb004 `4181f800010000` cmp r8d,0x100; ja) | PROVEN; the viewer lacks the check | reject > 256 |
| WaterfallTextures.cs:178 (SafeExtent: abs(e) > 1e-6 ? abs(e) : 1) | degenerate extent guard | Extents | `sub_141edac80` clamps Extents to max(e, `[0x14550d424]`=1e-6) at 0x141edb00d..0x141edb02b | PROVEN; the viewer's fallback of 1 differs (degenerate input only) | `EngineConstant.Float(0x14550d424)` |
| Dx12Viewer.Waterfalls.cs:136, 296 (movie row = (MovieFPS/frames, frames, 0, 0)); comment :285-286 ("the exe's material table has no such key") | movie factors in ParticleMaterialCropsOrMovieSpeed | movie particle | `sub_141d985a0` 0x141d98937..0x141d98973: frames = u16 width / u16 height (`div`); x = MovieFPS/frames (0x141d98955); z = motion texture (+0x48) ? -1 : 0; w = -max(MovieMotionMultiplier[+0x34], 0). MovieMotionMultiplier exists (read at 0x141edcfbe) with default 1.0 (0x141edcfaa `c745540000803f`); MovieMotionPath is read at 0x141edd2be; MovieFPS defaults to -1 (0x141edceb1 `c74550000080bf`) | PROVEN. x, y, z EXACT; the viewer's w=0 against the engine's -1 has no visual effect (no motion texture ships). The code comment is wrong | read MovieMotionMultiplier and write -max(m,0) |
| Dx12Viewer.Waterfalls.cs:300, WaterfallEffect.cs:771-779 | crop row = (x, y, z, w) of `cropUVWH` | atlas cell (origin .rg, size .ba) | `sub_141cef030`/`sub_14008d760`: "w" (0x1450509fc) → +0xc, "x" (0x1450509b8) → +0, "y" (0x1450509bc) → +4, "z" (0x145050a00) → +8 | PROVEN EXACT | - |
| Dx12Viewer.Waterfalls.cs:308, 364-365 | a missing `cropUVWH` gives (0,0,1,1) and is logged as NOT FOUND | crop default | the material record is initialised from `[0x14550f5d0]` = (0, 0, 1, 1) | PROVEN EXACT | `EngineConstant` vector at 0x14550f5d0, then the inset row above |
| Dx12Viewer.WaterfallVolumeLines.cs:495 | stepsizeTS = LineLength / segments (the variant's `PARTICLE_LINE_SEGMENT_COUNT`) | VolumeLineStepsizeTS | `sub_14f9c75a0`: record+0x5c = LineType == 1 ? LineLength[+0xc8] * `[0x14550d54c]`=0.0625 : 0 (0x14f9c76ca..0x14f9c76e3; mulss at 0x14f9c76db). The shipped variants define PARTICLE_LINE_SEGMENT_COUNT=16 (viewer log) | PROVEN. Numerically EXACT (1/16), but taken from the define, not the exe constant | `EngineConstant.Float(0x14550d54c)` |
| Dx12Viewer.WaterfallVolumeLines.cs:478 | material cap 8 | PARTICLE_MAX_MATERIAL_COUNT | crop loop bound `cmp r9,0x340` (8 x 0x68-byte records) at 0x141d989ec | PROVEN EXACT | - |
| Dx12Viewer.WaterfallVolumeLines.cs:671-673 | ParticleNormalEnabled 0, InstanceIDOffset 0 and InscatteringFactor 1 typed | per-draw-call values | 0x141d99443..0x141d9945f: NormalEnabled = rdp+0x38 (NormalMapPath texture) != null; InstanceIDOffset = the draw call's first particle (0x141d99469..0x141d99478); Inscattering = Additive ? 0 : 1 (0x141d9947f..0x141d99494). No waterfall `.rdp` ships NormalMapPath | PROVEN. EXACT for the shipped waterfall streams but typed (an additive stream would need 0) | compute each from the rdp and material |
| WaterfallPass.cs:446-448 | depth LessEqual, write off | sbParticleAlpha depth | particle.fx:1126-1132: ZEnable TRUE, ZWriteEnable FALSE; ZFunc is not set (engine default) | write-off PROVEN EXACT; compare function NOT FOUND | read the state block from the `.fxo` |
| Waterfall.hlsl:96-103 (SOFT 0.2, NORMAL_CURVATURE 0.8, SELF_OCCL 1.0, SHADOWMAP 0.9, DIFFUSE 1.0, AMBIENT 0.7), :175 (0.02), :225 (8*o^2), :256 (18/1), :399/:410/:425 (0.65, 0.3), :422 (0.4), :442 (2.5), :332-333 (5, 12), :350 (2.2), :479 (5.0), :482 (0.002) | shader literals copied into a hand-written port | psParticle and vsParticle constants | shipped particle.fx:2, 5, 8, 11, 16, 17, 206, 194, 218, 890, 935, 881, 917, 905, 869 (GammaToLinear, functions.fxh:109), 875; functions_particle.fxh:691 | PROVEN (shipped source), but the quad pass runs a port, not the shipped `.fxo`. The port also omits wind (WindImpact is 0 in all 6 cfgs: no effect), ApplyScattering (row 4), ApplyUndiscoveredAlpha and CompressLDR (identity under HDR) | run the shipped particle `.fxo` variant through the FxoFamily loader the volume-line path uses |
| WaterfallPass.cs:34, 39-42 (ANNO1800-HARDCODE-AUDIT.tsv:401-405) | StreamSrvCount 7, CameraFloats 112, CameraSlotBytes 512, EmitterFloats 48, ConstantSlotBytes 256 | layout of the viewer's own Waterfall.hlsl | the engine binds StructuredBuffers cParticlePerConfigData (304 B), cParticlePerConfig (128 B) and cParticlePerDrawCall (16 B) plus the root constant cParticleOffsets (constants_particle.fxh:23-71). 256 is the D3D12 CBV alignment | NOT FOUND (no engine counterpart) | these go away when the shipped `.fxo` is run; otherwise derive them from `.fxo` reflection |
| WaterfallPass.cs:290, Waterfall.hlsl:135-137 | `DrawInstanced(6, ParticleCount)` from SV_VertexID; corners ±0.5 in XZ; uv = (0.5,0.5) + (x,-y) | quad geometry | particle.fx:714-718 (±0.5 corners), :758-760 (positionOffsetPreOS (x,0,y); `texCoords = mad(pos, (1,-1), 0.5)`) | corners and UV PROVEN; drawing without a vertex buffer is a viewer rule (the engine's quad vertex buffer generator is NOT FOUND) | - |
| Dx12Viewer.Waterfalls.cs:113, Dx12Viewer.WaterfallVolumeLines.cs:244 | texture candidates `<stem>_0.dds`, `<stem>.dds`, authored name | `.psd` path to shipped DDS | the engine loads TexturePath through `sub_141ebca50`/`sub_141ebc9f0` (TexturePath read at 0x141edc404); the `.psd`→`_0.dds` mapping was not traced | INFERRED (same rule as the props) | trace the path mapping in `sub_141ebc9f0` |
| WaterfallScene.cs:274 | TextureAtlas ?? TexturePath | which atlas the crop indexes | `sub_141d985a0` 0x141d987f2..0x141d9880a: texture = cfg[+0x110] (the TextureAtlas resource; string at +0xf0), else rdp[+0x30] (the TexturePath resource) | PROVEN EXACT | - |
| WaterfallScene.cs:171 | a non-uniform Mesh/Scale uses X | the particle emitter scale is one float | ParticleScale = inst+0x78 (per-config +0x70 at 0x141d99180), copied from the render object in `sub_141cb49d0`; which axis of a non-uniform scale feeds it is not known | NOT FOUND | - |
| WaterfallScene.cs:213-214, PlacedParticleEffect.cs:94-97 | composition: parent.Offset + parent.Rot*(child.Offset*parent.Scale); rotation parent*child; scales multiply; absent = identity | ORIENTATION_TRANSFORM chain | the ORIENTATION_TRANSFORM string (0x1451ea958) has no LEA reference in `.text` (the reader is in the protected region); the composition code was not located | INFERRED | - |
| IslandPlacementAssets.cs:255-276 | rotation = Mesh/Orientation, else yaw(-Direction) about +Y; scale defaults to 1 | placement transform (shared with props) | not traced in this audit; the code cites only viewer code (IslandGameObject.Read) | INFERRED (lead) | - |
| Program.Viewer.cs:537-538 | the log says copies are "desynced by a stable function of the placement" | waterfall clock omission text | WaterfallPass.cs:357-366 uses 0 (no placement hash) | stale text (no engine value) | fix the message |
| ParticleGate.cs:54 | placed object state (Conditions 0, CurrentSequence -1) | gate defaults | the code cites 0x141cca420/0x141c952b0; not re-verified in this audit | INFERRED (lead) | - |

## Wind source trace (Anno 1800, decoded 2026-12-02)

- cbPerFrame (`sub_141e678a0`, 0x141e67f91..): `+0xf8/+0xfc` cWindDirection = weather `[0x1462bc7c8]` +0x2c/+0x30,
  `+0x100` cWindStrength = weather +0x28.
- Weather update `sub_141e73f10`: angle = `[[0x1462bc7d0]+0x4d60]+0xbc8` + weather +0x24, (+0x2c, +0x30) = (cos, sin);
  +0x28 = clamp(session +0xbcc + weather +0x1c + weather +0x20, [0x14550d580] 0.1, [0x14550dbec] 4).
- Session +0xa0 is the blended ambient (`sub_141e43a90` -> `sub_141c704e0(this+0x48, ...)` at 0x141e44394, this =
  session+0x58), so session +0xbcc = ambient `WindStrength` (serializer `sub_141c70b20`: LEA r8,[rsi+0xb2c] at
  0x141c7137c) and session +0xbc8 = ambient +0xb28, a field the serializer never fills (it does not reference the
  "WindDirection" string; only UI/Globe code does) and no render code writes. The shipped ambient `<WindDirection>`
  (7 of 116 documents) is therefore NOT read by the engine.
- Weather object: ctor `sub_141e73650` sets +0x24 = 0, +0x1c = +0x20 = 0, +0x2c = 1, +0x30 = 0; +0x24 and +0x1c are
  written elsewhere only by the debug command handler `sub_141c46150`; +0x20 is the gameplay environment value
  WindStrengthDelta (`sub_1408d9720` type 6, command 0x108; source object `sub_1408d96b0`, 8 values matching assets.xml
  `EnvironmentEffectConfiguration`: types 2/7 -> session +0x4d1c/+0x4d20, 3/4/5 -> +0x4d28/+0x4d2c/+0x4d30 clamped
  0..100, 1 -> +0x4d18 clamped 0..1).
- Viewer (2026-12-02, `AmbientSettings.ResolveWind`, `OceanFftConstants`): direction = weather ctor initial (cos/sin of
  angle 0, read from 0x141e7376a); strength = clamp(ambient WindStrength + 0 + 0, limits read from the exe). Atoll:
  (1, 0), 1.111. INFERRED: ambient +0xb28 keeps a zero initial value; the gameplay WindStrengthDelta is 0 without a
  running game.

## cPerlinMovement time source (decoded 2026-12-02, BN)

- `[0x1462bc658]` is the ocean object: `0x141c3edcc` loads vtable `0x1451fb800` into it, `0x141c3ee2d` stores it in the
  global; the dtor `0x141daa200` (vtable slot 0) zeroes the global at `0x141daa22b`.
- Its `+0x40` is the wave clock: vtable slot `0x1451fb848` = `0x141daa5b0` adds `frameMs / [0x14550df10] x [0x14550d580]`
  (skipped while `[[0x1462d7748]+0x388]` pauses). That is the viewer's `WaveTimeScale`, so `cPerlinMovement.x` =
  cWaveTime x `[0x14550e1b0]` x P[+0x10] is PROVEN (was INFERRED). Viewer: EXACT.
- Ocean wave inputs left non-exact: cWindDirection angle (WeatherFeature 140832 draws it from the session random state; no
  file carries it — APPROXIMATE, initial weather (1,0)).
