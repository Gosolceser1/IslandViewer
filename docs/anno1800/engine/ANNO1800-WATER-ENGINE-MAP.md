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
| A2 | ambient `<WindDirection>` / `<WindStrength>` | ambient reader (7 of 116 docs carry WindDirection) | - | - | weather `+0x2C/+0x30` live wind | - | live wind simulation **UNKNOWN** (obfuscated) | cbPerFrame.cWindDirection, Phillips spectrum | APPROXIMATE: neutral (1,0) when absent |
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
| particles_spray2.psd | +0x1d8 | cDiffuseMap0 of psWaterEffectsRender | CLOSE: pairing INFERRED (9x2 frame layout) |

## B. Runtime producers (engine passes that make water inputs)

| producer | engine | output | viewer |
|---|---|---|---|
| Ocean FFT chain (H0, spectrum, radix FFT, wrap-up) | shipped water_ocean.fx CS, schedule `sub_141d14ae0` PROVEN | cLargeWaveDisplacementMap | EXACT chain; shared to every consumer since `d58208d` |
| OceanGradients / OceanGradients2 + generate_mips | shipped CS | cLarge/SmallWaveGradientMap (6 mips) | CLOSE: mip dispatch timing is the viewer's |
| Physical waves | `csPhysicalWaves`, window `sub_141ec5e50`, map N = Water option (`0x14f8dc270`) PROVEN | cPhysicalWavesMap0/1 | CLOSE: screen-centre ray = camera forward INFERRED; format 0x1b = RF_R16G16B16A16F PROVEN (sub_141eeb3a0) |
| Sky cube | `RT_SKY_CUBEMAP` 64x64x6 3 mips `sub_141eae440`, sky.fx SkyCubeMap PROVEN | cSkyRenderTarget | EXACT size/pass; drawn before water since `3761005`; also on river-less islands since `0124f9a` |
| Planar reflection | RT_REFLECTION_MAP_COLOR/DEPTH (`0x141ec3d44`), water_reflection.fx | cReflectionColorMap / DepthMap | CLOSE: blur viewport per mip INFERRED |
| Scene colour / depth copy | "Copy Default" | cColorBufferCopy / cDepthBufferCopy | EXACT |
| Cluster flow map | water_cluster_flow.fx (`FUN_141e41870`) | cInlandWaterClusterFlowTex | CLOSE: per-cluster maps as the engine (sub_141e41870 draws each cluster's type-1 rivers into its own target of size [tex+0xac] lo/hi 16 bits, origin cluster +0x30/+0x38, recip size +0xc8/+0xcc from sub_141e420b0), then one device call per cluster (vtable +0x150, (W,H), 1) = the viewer's single csDilateFlow; no csExpandFlow in the dumped map |
| Underwater builder | pass 33, gate `0x141da71d0`: session mask bit 13; only mask set is 0x10C1 PROVEN | cUnderwaterHeightMap | EXACT as far as traced: off in normal play (INFERRED: no other sender found) |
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
2. A2: live wind - decoded (section "Wind"): (cos, sin) of game-state angle +0xbc8; the angle's writer is NOT FOUND.
3. B: underwater object position generator (`underwater.fx`, class 9).
4. ~~B: `cShadowSampleOffsets` writer~~ done: `0x141ea0830` (commit 45bbbae).
5. ~~C: ocean cascade extent and dry-patch predicate~~ done: section "Ocean patch cascade".
6. ~~C: `cWaterQuality`, `cWaterCausticsOffset` writers~~ done: caustics (commit a3ea364); water quality = game state +0x4d2c / [0x14550dde8] (100) in `sub_141e678a0` - the percentage itself is pollution gameplay, NOT FOUND.
7. A12: waterfall/spray config fields and effect start time. Desync is `(ptr & 0xfff) % 37 / 37` of the effect's heap address (0x141cb48f0), so it cannot come from data; the viewer uses a labelled per-placement rule.
8. ~~B: cluster flow expand pass and per-cluster maps~~ done: per-cluster maps, one post call per cluster (row "Cluster flow map").

## Ocean patch cascade (Anno 1800, BN view_3)

| Item | Evidence | Status |
| --- | --- | --- |
| Root patch: minPatch = P[0]*P[1] = 4096 * 1/256 = 16 m (P = watermgr+0x4680, defaults sub_141d157b0 / .rdata 0x14550f780); size = nextPow2(trunc(far/16))*16; origin = eye.xz - fmod(eye.xz,16) - size/2; far = [0x1462bc808]+0x144 (copied to view+0x13C, view ctor 0x141c78f00 default 1000) | sub_141ec4e80 0x141ec4f58..0x141ec502a | PROVEN, viewer EXACT (Dx12Viewer.EngineOcean.cs) |
| Root level = table[log2 of clamp(nextPow2 size/2..,8,128)] - 3 | 0x141ec5047..0x141ec50cb | PROVEN, viewer MISSING |
| Quadtree: per patch, cull sub_141ec6e50 (9 points vs height grid); error = max over sample table 0x145206bcc of (size/128)^2*E[0x210]*E[0x224]/d^2 * screenW*screenH; split while error > [[0x1462bc5e8]+0x100] and size > minPatch; leaf level = steps of x4 until > threshold, clamped to watermgr+0x1fc - 2; leaf appended as a 36-byte record at +0x4658/+0x4660 | sub_141ec7a50, sub_141ec71b0 | PROVEN; threshold CEngineSettings+0x100 = 16.0 (ctor 0x141c34cd0 writes 32, Water applier 0x14f8dc270 overwrites 0xf13148ff^0xb0b148ff = 16 on every tier); E+0x210/+0x224 = projection m00/m11 (sub_141c79ff0 stores sub_141c6d430 at view+0x210); 16 Halton(2,3) samples .rdata 0x145206bc0..0x145206c40; levels = log2(cells) (0x141ec2c46..0x141ec2c60); viewer CLOSE (Dx12Viewer.EngineOceanPatches.cs; cull sub_141ec6e50 and seams NOT reproduced, screen W*H INFERRED = render target) |
| Patch cull sub_141ec6e50: world = [[0x1462bc740]+8] (null -> visible); 9 points of the patch tested against the session water-mask grid (+0x90, level table stride 0x30, mip = record[8]-1) and island lookup sub_141dccad0/sub_141dd9610; all 9 on land -> culled; else view-box test sub_141fb4b90 of [x-P[2], -1, z-P[2]]..[x+s-1+P[2], 1, z+s-1+P[2]] (P[2] = 1.4) | sub_141ec6e50 | PROVEN; viewer NOT reproduced (only drops hidden patches) |
| Records: 36 bytes {x, z, size, level, child[4] (-1 = culled), mip}; parents appended after children; draw walker sub_141d1aa10 draws records whose 4 children are all -1 | sub_141ec7a50 tail, sub_141d1aa10 | PROVEN, viewer EXACT (leaf = all children absent) |
| Seams sub_141ec76d0: neighbour = sub_141ec75e0 descent at minPatch/2 past each edge midpoint (L, R, -z, +z); code = neighbour cell / own cell > 3.999 -> 2, > 1.999 -> 1, when neighbour size > own*0.999; set = watermgr+0x200 + 24*((((level*3+L)*3+R)*3+B)*3+T) | sub_141ec76d0, sub_141ec75e0 | PROVEN, viewer EXACT |
| Index sets sub_141ec29b0: per level 0..levels-2 and edge divisors {cL, cL/2, cL/4}: entry {vcount, strip prims, strip start, vcount, list tris, list start}; inner strip sub_141ec6cb0 over [a?1:0, c?1:0]..[b?cL-1:cL, d?cL-1:cL]; stitched edge list sub_141ec6530 over [0,0]..[cL,cL]; one OceanIB | sub_141ec29b0, sub_141ec6cb0, sub_141ec6530 | PROVEN, viewer CLOSE (same triangles; strip expanded to list, one draw per leaf instead of strip+list) |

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
- NOT FOUND: the writer of game-state +0xbc8 / +0xbcc. A disp32 store scan found only stack locals and unrelated classes, so it is filled by a block copy or a parser. Shipped ambient documents carry only `<WindStrength>` (and 7 carry `<WindDirection>`).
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
- Session islands, `campaign_prologue_colony01`: 15 elements, 14 placed, the selected island at 680:504. Three files are placed twice (prologue_deco, colony01_m_06, colony01_s_02). Their terrain is not loaded, so their coast surf and shallow data show on empty sea.

## Surf (physical waves) simulation lifecycle (decoded 2026-12-01)

- `sub_141ec4e80` (per-frame ocean update) calls `sub_141ec5e50` every frame. That call computes the window, the previous origin and the cell shift, and uploads `cSettings0/1` (0x20 bytes). It also flips watermgr+0x1f8.
- `sub_141ec5410` is the step gate:
  - t = [[0x1462bc7d0]+0x4d60]+0x34 / [0x14550df10] (game ms → s).
  - It steps when `[[0x1462bc820]+0xb4] & 2` is set, or when t − [+0x18c] > [0x14550d508] (1/30) / N, with N = int [[0x1462bc5e0]+0x70]. The ZDX ctor `sub_141cd0d80` sets N = 1 (`MOV dword [rcx+0x70],1` at 0x141cd0df4), so the default is 30 steps per second of game time.
  - On a step: +0x190 = 1, +0x18c = t, and the packed slots at +0x194 rotate (read = previous write, write = the other).
- `sub_141ec5540` dispatches `csPhysicalWaves` only on step frames and only when not paused (+0x388) and enabled (settings +0xf5). It runs once per view in the view list (`sub_141cdd150`) with (N+7)/8 groups per axis, reading slot (+0x194 & 3) and writing slot ((+0x194 >> 2) & 3) of the two buffer pairs at watermgr +0xd0 / +0xd8.
- Surf map format: engine enum 0x1b = `RF_R16G16B16A16F` (name→enum map `sub_141eeb3a0`).
- Viewer before this fix: it stepped on **every rendered frame** (100–160 per second, 3–5× the engine rate). Now it steps by the decoded rule, reading the interval from the exe. INFERRED: which slot the surface binds between steps; the viewer keeps both slots on the newest state.
