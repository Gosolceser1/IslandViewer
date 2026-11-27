# Water rendering — cross-reference: viewer vs shipped Anno 1800 shaders/data vs `Anno1800.exe`

Game: **Anno 1800** (`Anno1800.exe`, image base `0x140000000`). Scope: the ocean surface pass only
(`water_ocean.fx`; `water_inland_water.fx`, the FFT *simulation* shaders and the atmosphere are cited
only where the surface consumes their output). Anno 117 is structurally different (deferred,
`ZEnable = TRUE`, separate `ocean_simulation.fx`) and is out of scope.

Date: 2026-11-11. Task: documentation only — no source changed, nothing built, no viewer run. Every
claim below is one of `file:line` in an extracted shipped file, or `0xADDRESS` plus the instruction
that proves it, or is explicitly marked **INFERRED** / **NOT FOUND**.

Sources used

* shipped shaders: `reference/shaders/1800/data/shaders/{fx,include}/…` (extracted from `maindata`);
* shipped data: the ambient document's `<Water>` block, as named by the exe's own field table
  (see §4.1), and the island's `WaterInfos`/`WaterFlow` grids;
* the exe: Ghidra project `ghproj_anim`, via `tools\annore\ghidra.ps1` (`info`, `disasm`, `py-query`,
  `const`, `find`). `ghproj_anim` holds 213,160 function symbols and **no instructions**, so every
  function below was disassembled on demand (`DisassembleCommand` over the entry range, or the
  enclosing body for a mid-function address); the address on every row is the instruction, not the
  function entry;
* the earlier audits this document corrects or extends: `ENGINE-WATER-IMPL.md`, `ENGINE-WATER.md`,
  `WATER-FFT-PORT.md`, `WATER-FFT-RESOURCES.md`, `WATER-COMPLETENESS.md`,
  `ANNO1800-WATER-CONSTANTS-TRACE.md`, `ANNO1800-CBPERFRAME-FILL.md`.

Legend for the **layer** column (AGENTS.md "engine code vs game data"):

| layer | meaning |
|---|---|
| `data` | read from the shipped document/grid at run time — correct layer |
| `shader-lit` | a literal transcribed from a shipped shader line — acceptable only with the `file:line` cited |
| `derived` | computed from a shipped value, with the exe formula cited |
| `viewer` | a viewer rule (frame/camera derived), labelled as such — acceptable |
| `VIEWER-CONST` | **a number standing in for a game value** — a defect |
| `class 9` | engine-generated, not stored in any file (must not be read from disk) |

---

## 0. Answer in one page

* **62 rows** below: **12 MATCHES**, **15 DEVIATES**, **25 NOT IMPLEMENTED**, **10 NOT IN DATA**
  (groups A-K: 8+5+7+4+6+6+4+8+4+6+4 rows).
* The surface pass is no longer "paint": the FFT gradient maps, the shipped small-wave volumes,
  `WaterInfos` and the planar reflection are all bound and consumed. What is missing is everything
  that needs a *second* input the pass never binds — the wave *geometry*, the perlin blend, the detail
  normals, the sky cube, the refraction copy, the water shadow — plus painted foam, which is written
  but deliberately not bound (§4.4).
* Three defects do not need any new resource and are pure fidelity:
  1. the water colours are **not gamma-decoded** (engine `pow(x, 2.2)`); the viewer feeds the XML
     floats straight into a linear pipeline (§4.2);
  2. `nightFactor` is hardcoded to 1 although the viewer already uploads `cDayNight` in the very
     block the water reads (§4.3);
  3. the gradient lerp uses optical `viewDepth` where the engine uses the `WaterInfos.r` wave-depth,
     and `planarReflection = abs(N.y)^(1+32·roughness)` is missing, so the reflection does not fade on
     tilted wave normals (§2 group C/H).
* Two open questions from the earlier docs are **settled here**: `cUVScale`/`cUVOffset` are *not*
  per-patch (§4.5), and `cWaterShadow` does not exist in Anno 1800's water shaders (§4.6).

---

## 1. The pass, engine vs viewer

Engine (`water_ocean.fx` technique set, machine-read in `WATER-FFT-PORT.md` §1), per frame:

```
Ocean_UpdateConstantBuffers 0x141daaf70   -> cbWater + cbOceanFFT (once per frame, NOT per patch)
pass 0x12  FFT simulation   0x141d1a1b0   -> InitWaveHeightMap, UpdateWaveSpectrumCS, FftCS1/2 x6,
                                             OceanFFTWrapUp, OceanGradients, OceanGradients2
pass 8     reflection       (FUN_141ec3b70 makes RT_REFLECTION_MAP_COLOR/_DEPTH, 3 mips)
           water_reflection.fx 10-tap    -> RT_REFLECTION_MAP_TEMP
renderer 0x0b slot 11       FUN_141da2760 -> RTT_SKY_CUBEMAP 64^2 x6 x3 mips
pass 0x10  ocean surface    0x141d1a460 -> 0x141d1aa10, once per cascade patch, technique 0 then 1
pass       water effects    0x141d1ba30   -> water_effects.fx (foam particles)
```

Viewer (`Dx12Viewer.Frame.cs:592-608`), per frame:

```
ocean-fft       ShippedOceanFftChain.Frame  (11 dispatches)          <- matches the engine's chain
sky-pass        SkyPass (full-screen sky, NOT a 64^3 cube)
reflection      DrawReflectionPass -> terrain only, 1 mip
water           WaterPass.Draw -> one camera-centred quad at y = 0 (WaterVS / WaterPS)
decal           DrawProps(decalPass: true)   (no stencil bit exists to test)
```

The consequence is stated on every run (`WaterPass.cs:133`): the surface is a **hand port** of
`water_ocean.fx`, not the shipped `psWaterFFT`/`vsWaterFFT` bytecode, and the shipped surface
techniques are never bound.

---

## 2. The cross-reference

Column meanings: **shipped shader** = the line that defines the element; **shipped data field** = the
document+element (or grid channel) that carries it; **exe producer** = the instruction that computes
or copies it; **viewer today** = `file:line` that implements it; **layer** = §legend; **verdict**;
**fix** = the smallest change that makes it match.

### A. Surface colour

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| A1 deep colour `cWaterColorDeep` | `water_ocean.fx:443`, `:449` (`baseWaterColorDeep * (0.5+nightFactor*0.5) * (0.55+shadowFinal*0.45)`) | ambient `<Water><WaterColorDeep>` (exe name string `0x1451e8ce8`) | `0x141daaf70`: `141dab15d MOVSS [RDI+0x68],XMM0`, `141dab165 [RDI+0x6c]`, `141dab16b [RDI+0x70]` = `pow(manager+0x164..0x16c, 2.2)` (exponent loaded `141dab0ba MOVSS XMM9,[0x14550da78]`, applied by `CALL 0x1443fe4c0` at `141dab0d8`…`141dab158`) | `Environment/Water.cs:68-78` → `WaterPass.cs:207-209` → `Terrain.hlsl:1369` | data, **but not decoded** | **DEVIATES** — the engine gamma-decodes with `pow(x,2.2)` (`functions.fxh:107 GammaToLinear` = same exponent); the viewer uploads the raw XML triple as linear | `Water.cs`: `Vector3 deep = AbsPow(xml, 2.2)` with the exe line cited; print the decode once |
| A2 shallow colour `cWaterColorShallow` | `water_ocean.fx:444`, used at `:517` only (absorption exponent) | ambient `<Water><WaterColorShallow>` (`0x1451e8cd0`) | `141dab1b9 MOVSD [RDI+0x78],XMM0` (`pow(+0x170,+0x174)`), `141dab1be MOV [RDI+0x80],EAX` (`pow(+0x178)`) | `Water.cs:58` → `Terrain.hlsl:1368` | data, not decoded | **DEVIATES** — same missing gamma decode; the *use* (exponent `max(0.01, 2-shallow*2)*absorption`) matches `:517` exactly | same decode as A1 |
| A3 `cWaterQuality` | `constants.fxh:205`; lerps at `water_ocean.fx:443-445`; `fresnelPower = lerp(50,3.5,cWaterQuality)` `:347` | none — a gameplay (pollution) scalar | **NOT FOUND** (see §7.1) | `Terrain.hlsl:1343-1344` comment + neutral 1 | VIEWER-CONST (documented) | **NOT IN DATA** | keep the neutral, keep the `RenderOmission`; move the text to `Log.Omission("RO-WATER-QUALITY", …)` |
| A4 `nightFactor` | `water_ocean.fx:245` `clamp(cDayNight.x*cDayNight.x, 0.2, 1.0)`, used `:449` and in the foam colour `:621` | `cDayNight` = `[0x1462bc7d0+0x4d78]` | `0x141e678a0`: `141e67b1d MOVUPS XMM0,[R8+0x4d78]`, `141e67b25 MOVUPS [RDI+0x30],XMM0` | hardcoded 1, `Water.cs:83` claims "no recovered source" | VIEWER-CONST (and the claim is stale) | **DEVIATES** | read `dayNight.x` from the b0 block `Terrain.hlsl:34` (already uploaded, `Dx12Viewer.Frame.cs:236-239`); compute `clamp(x*x,0.2,1)` at `Terrain.hlsl:1369` |
| A5 shadow term `(0.55 + shadowFinal*0.45)` | `water_ocean.fx:437`, `:449`, `:528`, `:671` | — (shadow map) | see I1 | hardcoded shadow = 1 | VIEWER-CONST | **NOT IMPLEMENTED** (see I1) | — |
| A6 polluted-water lerps `POLLUTED_WATER_*` | `water_ocean.fx:39-41`, `:443-445` | none | — | absent | class 9/`NOT IN DATA` | **NOT IN DATA** | nothing to do at `cWaterQuality = 1`; the constant must stay sourced from `:39-41` if quality ever lands |
| A7 green lift `waterColor.g *= 1.25-0.25*roughness` | `water_ocean.fx:450` | — | — | absent (`roughness = 1` → ×1.0) | — | **MATCHES** (identically, because roughness is 1) | keep the comment that says why |
| A8 `cAbsorption` | `water_ocean.fx:445`, `:517`; `constants.fxh:170` | ambient `<Water><Absorption>` (`0x1451e8cc0`) | `0x141e678a0`: `141e684eb MOV EAX,[RCX+0x24]`, `141e684ee MOV [RDI+0x240],EAX` | `Water.cs:77-78` → `WaterPass.cs:211` → `Terrain.hlsl:1368` | data | **MATCHES** | — |

### B. `cWaterInfoMap` (per-cell depth) and its scaling of view/light depth

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| B1 `.r` = depth → `viewDepthRange`/`lightDepthRange` | `functions_water.fxh:45-52`; `water_ocean.fx:454-455` (`*(1-0.85*r)`, `*(1-0.55*r)`) | island `rd3d.data` `WaterInfos` cell (`TerrainHeader.cs:88` → `IslandWater.ReadInfos`), 4 raw bytes/cell | `0x141d19000` (grid → texture): `141d191ae MOV [RCX+RDX*4],EAX` (cell copied verbatim), `141d191b3 ADD EDI,0x2` + `141d1917d SAR EAX,0x1` (one texel per two source cells) | `Dx12Viewer.Terrain.cs:513-565` uploads R8G8B8A8 at `t40`; `Terrain.hlsl:1334-1345` | data | **MATCHES** | — |
| B2 the 5-tap depth average, ±25 world units | `water_ocean.fx:96-105` (`avgDist = 25`, `*0.2`) | same grid | — | one texel | — | **NOT IMPLEMENTED** | sample 5 taps of `info` around `surface.xz` when the bank is not `openOcean`; the ±25 offset is a shipped literal (`:96`) |
| B3 `cUnderwaterHeightMap` depth correction | `water_ocean.fx:117-125` (`newWaterDepth = r*abs(1-underwaterHeight)^4`, lerped by the blurred island mask) | island CoarseHeightMap (`cUnderwaterHeightMap`, exe name `0x1451f6c40`) | underwater builder pass (not traced here) | not bound | — | **NOT IMPLEMENTED** | bind the island height page as `t46`, apply `:122-125` to `info.r` before the gradient lerp |
| B4 sampler | `cLinearClampSampler`, `LOD 0` (`functions_water.fxh:51`) | — | — | `Terrain.hlsl:1340` uses `Load` (point sample); `waterInfoSampler : register(s1)` is declared and never used | — | **DEVIATES** — nearest instead of bilinear: the 2-world-unit cells stair-step | `waterInfoTex.SampleLevel(waterInfoSampler, uv, 0)` |
| B5 uv scale `cWaterInfoCoord` | `positionWS.xz * cWaterInfoCoord` (`functions_water.fxh:51`) | — | `0x141daaf70`: `141dab091/141dab0a1 DIVSS XMM13/XMM12` = `1/(w,h)` of the grid object, stored `141dab142 [RDI+0x88]`, `141dab14f [RDI+0x8c]` | `Terrain.hlsl:1336-1340` derives uv from `waterFootprint` (0,0,GridWorldX,GridWorldZ) | — | **DEVIATES** — different divisor (texture dimension vs island world extent). Which is right is **NOT ESTABLISHED** (see §7.2): a 64-cell grid with `1/64` puts the island edge at uv 2.0 | add a printed `Log.Check` comparing `1/gridDim` with `1/GridWorld`; keep the footprint form only if it is the one that maps 0..1 over `WaterInfos` |

### C. Wave normals (gradient maps, perlin blend, detail normals)

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| C1 `cSmallWaveGradientMap` / `cLargeWaveGradientMap` taps | `water_ocean.fx:248-249` (`SAMPLETEXTURE2D_UPSCALED`, auto-mip) | FFT output (`FFT_GradientsTex0/1`) | `0x141d1a1b0` dispatches `OceanGradients`/`OceanGradients2` (32×32 groups) | `Terrain.hlsl:1354-1358`, bound at `t44/t45` by `Dx12Viewer.ShippedOceanFft.cs:186-198` | class 9 (generated) | **DEVIATES** — the targets are created single-mip (`ShippedOceanFftChain.cs:430`, `MipLevels = 1`), so `Sample` has no minification filtering that `UPSCALED` + auto-mip gives | create the two targets with a full mip chain and generate mips after the gradient dispatch |
| C2 `lerp(gradientSmall, gradientLarge, waterDepth)` | `water_ocean.fx:251` (`waterDepth` = `MixedData.z` = `WaterInfos.r`) | `WaterInfos.r` | — | `Terrain.hlsl:1359` lerps by `saturate(viewDepth)` (optical depth) | — | **DEVIATES** — wrong quantity; the small/large blend must follow the wave-depth channel, not the water's optical depth | pass `info.r` (after B3) into the lerp |
| C3 `grad *= 0.5 + abs(waterInfos.r)^0.1 * 0.5` | `water_ocean.fx:269` | `WaterInfos.r` | — | `Terrain.hlsl:1362` | data | **MATCHES** | — |
| C4 `cTexelLengthX2` as the normal's up component | `water_ocean.fx:282`; `constants_water.fxh:31` | — (built-in) | `0x141daaf70`: `141dab2c1 MOVSS XMM0,[RDX]` (patch length 4096) `141dab2c5 MULSS [0x14550d46c]` (`=0.001953125`), `141dab2cd ADDSS XMM0,XMM0`, `141dab2d1 MOVSS [RDI+0xac],XMM0` → 4096/256 = **16** | `WaterPass.cs:240` (`data[53] = 16f`), used `Terrain.hlsl:1364` | shader-lit (value correct, typed twice) | **MATCHES** | derive from `OceanFftConstants.TexelLengthX2` instead of the literal |
| C5 `roughnessNoise` in the up component | `water_ocean.fx:272-282` (`animNoise`, `physTurbulence`, `flowData.b²`) | `WaterFlow.b` + `cNoiseTex3D` | — | absent | — | **NOT IMPLEMENTED** | after C6/B3: bind `cWaterFlowMap` (`t47`) and `cNoiseTex3D`, compute `:272-282` verbatim |
| C6 perlin blend for the far field | `water_ocean.fx:139-143` (vertex, `.w` height) and `:260-268` (pixel, `.xy` gradient), `PATCH_BLEND_BEGIN/END = 35/320` (`:80-81`, `:135`) | `cPerlinNoiseTex` = `data/graphics/effects/noise/perlin_noise.dds` (exe name `0x14520d6b0`) | per-frame constants in `0x141daaf70`: `141dab340..141dab37b` (`cPerlinAmplitude`, `cPerlinOctave`, `cPerlinGradient`, `cPerlinSize` = 2.6); per-patch `cUVBase` `141d1af47`/`141d1af4f`, `cPerlinMovement` `141d1af7e` (`clock × (-1,0) × 0.3`, `-1.0` = `0x14550e1b0`) | absent (texture never bound; no `cUVBase`) | — | **NOT IMPLEMENTED** | bind `perlin_noise.dds` at `t48`, add `cUVBase`/`cPerlinMovement` to b1, port `:260-268`. Below ~200 world units `blendFactor` is 0, so this is a horizon-only fix |
| C7 detail normals | `water_ocean.fx:286-309` (`detailNormalFac = 1-saturate(d/96)`, `LinearStep(0.1,1,f^2.5)`, `TexCoord*6`, explicit `ddx/ddy`) | — | — | absent | — | **NOT IMPLEMENTED** | two extra `SampleGrad` taps on `t44/t45` at `uv*6`; the near-field gain is the largest of any row here |

### D. Small waves (the two shipped BC6H volumes, `csOceanGradients`)

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| D1 `cSmallWaveDisplacementMapXZ` / `_Y` | `water_ocean.fx:870-877`, `functions_water.fxh:67-82` | `data/graphics/effects/water/waves_small_xz.dds`, `waves_small_y.dds` (exe names `0x1451f6580`, `0x1451f64d0`) — 512×512×48 | `FUN_141d16800` loads them (per `ENGINE-WATER-IMPL.md` §6.2) | bound `t42/t43` (`Dx12Viewer.Terrain.cs:644-674`), consumed by the chain's `OceanGradients`/`OceanGradients2` pass | data | **MATCHES** | — (surface no longer taps them directly, which is correct: the engine only reads them inside `csOceanGradients`) |
| D2 `cUVScale` / `cUVOffset` semantics | `water_ocean.fx:129`; `constants_water.fxh:33,36` | — (built-in) | `0x141daaf70` **once per frame**: `141dab2e0 MOVSS XMM0,[RAX+4]`, `141dab2e5 MULSS XMM0,[RAX]`, `141dab2fc DIVSS XMM14,XMM0`, `141dab309 MOVSS [RDI+0xbc],XMM14` (=`1/(patchLen·displacementScale)` = 1/16); `141dab2f2 MOV dword [RDI+0xd0],0x3a800000` (= 1/1024) | `WaterPass.cs:234-236` (`1/16`, `1/1024`) | shader-lit (values correct, typed) | **MATCHES** — settled, see §4.5: neither is per-patch | take both from `OceanFftConstants.UVScale/UVOffset` |
| D3 per-patch `cUVBase` / `cPerlinMovement` | `water_ocean.fx:139` (`perlinCoords*cPerlinSize + cUVBase`), `:140` (`+cPerlinMovement`) | — | `0x141d1aa10`: `141d1af35 DIVSS XMM2,XMM0` + `141d1af3d MULSS XMM2,[RDX+0xc]` → `141d1af47 MOVSS [RDI+0x10c],XMM2` and `141d1af4f MOVSS [RDI+0x108],XMM1` (`cUVBase = patchXZ/(patchLen·dispScale)·k`); `141d1af5f MULSS XMM2,[0x14550e1b0]`/`141d1af7e MOVSS [RDI+0x110],XMM2` (`cPerlinMovement`) | absent | — | **NOT IMPLEMENTED** | needed only together with C6; pass `patchXZ/(4096·1/256)` as `cUVBase` |
| D4 `gradient.a` (Jacobian fold, `max(1-J,0)²`) | `water_ocean.fx:883-891`, consumed only at `:561` (sub-surface scatter) | — | `0x141d1a1b0` (`OceanGradients`) | absent — but `Terrain.hlsl:1370-1371` **claims** a fold term that is not in the code | — | **NOT IMPLEMENTED** (and the comment is false) | delete the stale comment, or implement it with the scatter term (J5) |

### E. FFT chain and displaced geometry

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| E1 the 11 dispatches (`InitWaveHeightMap` … `OceanGradients2`) | `water_ocean.fx:1032-1078`, `:1084-1125`, `:1129-1192`, `:1196-1212`, `:852-932` | — | `0x141d1a1b0` (32×32 / 16×16 groups; radix `FUN_141d14860`) | `ShippedOceanFftChain.cs` via `Dx12Viewer.ShippedOceanFft.cs:32-33`, 11 dispatches, printed checksum | class 9 | **MATCHES** | — |
| E2 displaced surface (`vsWaterFFT`/`psWaterFFT`, `WaterFFT_TriStrip`) | `water_ocean.fx:83-226`, technique `:1275-1287` | — | `0x141d1aa10` tail: `141d1b6e3 MOV EDX,[RSI+4]` + `141d1b6e9 ADD EDX,0x2` (tri-strip: verts+2), `141d1b6f0 CALL qword ptr [R10+0xa8]` (draw) | `WaterPass.cs:141-149` one camera-centred quad, `WaterVS` `Terrain.hlsl:1251-1255` | viewer | **NOT IMPLEMENTED** — the surface is not displaced; displacement exists only in the maps | build the patch grid: xz vertices, `cMtxOceanLocal/World`, sample `cLargeWaveDisplacementMap` in the VS (E4 first) |
| E3 patch cascade + per-patch matrices | `:85-86`, `:190`; `constants_water.fxh:44-51` | — | `0x141d1aa10`: `141d1ad32 MOVUPS [RDI+0x88],XMM0` (`cMtxOceanLocal`, scale `size/2^lod`), `141d1ae38..141d1ae82` (`cMtxOceanWorld`, translation = patch xz); cascade list `FUN_141ec76d0` (stride 0x24, `141d1b6fe` = /36) | absent | — | **NOT IMPLEMENTED** | same as E2; the cascade source is **NOT FOUND** (only its consumer is read) |
| E4 `cPhysicalWaves` + `cPhysicalWavesMap0/1` | `water_ocean.fx:166-188`, `:315-331`, `:588-590`; `functions_water.fxh:211-218` | authored/computed maps `RT_PHYSICAL_WAVES_0/1` (`water_physical_waves.fx:11-15`, technique `:279`) | `0x141e678a0`: `141e684e0 MOVUPS XMM0,[RCX+0x14]`, `141e684e4 MOVUPS [RDI+0x230],XMM0` | absent | — | **NOT IMPLEMENTED** | needs a new 2D sim pass; list as a subsystem, do not fake the maps |
| E5 coast / trapezoid waves | `water_ocean.fx:711-747` — the whole coast-wave block is **inside `/* … */`** | — | — | absent | class 9 (`NOT IN DATA`) | **NOT IN DATA** — 1800 ships no coast-wave term in the ocean shader (the shore foam is the particle system, F5) | do not implement; if a coastline term is wanted it must be authored, and then printed as an invention |
| E6 `cWaveHeightsFFT` downsample/blur chain | `water_ocean.fx:963-1027`, `:1319-1359` | — | drawn by `FUN_141d1cbe0` (per `ENGINE-WATER-IMPL.md` §11.9) | absent | class 9 (consumer not recovered) | **NOT IN DATA** — `water_ocean.fx` never samples its own output | print one `Log.Omission("RO-WATER-WAVEHEIGHTS", …)` so the skip is visible |

### F. Foam

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| F1 painted foam (the four patterns) | `water_ocean.fx:596-600`, `:616-618`, `:653-660` | `cWaterFoamMap` = `data/graphics/effects/water/foam01.psd` (exe name `0x14520d480`; the DDS is `foam01_0.dds`) | bound by `FUN_141ec3510` per `ENGINE-WATER-IMPL.md` §2.1 | formula at `Terrain.hlsl:1404-1418`: `fine.b`/`fine.g` only | — | **DEVIATES** — no coarse sample (`:618`), no `flowDir`/`flowIntensity` (`:606-614`), no `animNoise` inside the lerp, no `animNoise2` multiplier (`:650-654`), and the texture is **not bound at all** (§4.4) | restore the binding first (F3), then add `animNoise2` (one 3D tap) |
| F2 `animNoise` (air bubbles under foam) | `water_ocean.fx:272-273` (`cNoiseTex3D` at `PosWS2*0.2`, `cTimer.x*0.06`, `pow(x,3)*3`) and `:650` (`*0.1`, `*0.03`) | `cNoiseTex3D` (`data/graphics/effects/noise/…`, R8 volume 64³) | `cTimer` → see K1 | absent | — | **NOT IMPLEMENTED** | bind the 64³ volume at `t49`; the same tap drives C5 and `:639` bubbles |
| F3 `cWaterFoamMap` binding | `:617-618` | as F1 | as F1 | `UploadWaterFoam()` is **commented out** (`Dx12Viewer.Terrain.cs:726-730`); `WaterPass.FoamSrvSlot = 34` collides with `MaterialMapSlot = 34` (`Dx12Viewer.cs:391`) | — | **NOT IMPLEMENTED** — and `ReportWaterInputs` still prints that the foam parses, which reads as "in use" | move foam to a free slot (`166`+ by growing the heap by one), uncomment, and print `RenderOmission` while it stays off |
| F4 foam colour `GetWaterFakeLightingColor` | `functions_water.fxh:199-207`, called `:621` | — | — | `Terrain.hlsl:1414-1417` with `shadow = 1`, `nightFactor = 1` | shader-lit | **DEVIATES** only through the two neutrals (A4, I1); the formula matches | feed `nightFactor` (A4) and `shadowFinal` (I1) |
| F5 coast / beach foam (particles) | `water_effects.fx:503-589` (`psFoamUpdate`), `:752` (`psFoamRender`), technique `:949 BeachFoamRender`; stencil test `:550` | spawns from `cWaterInfoMap` depth + `cWaterFlowMap` | pass `0x141d1ba30` (per `ENGINE-WATER-IMPL.md` §5) | absent | — | **NOT IMPLEMENTED** | a GPU particle pass of its own; keep it out of the surface shader |
| F6 foam gate `waterInfos.a` | `water_ocean.fx:586`, `:603` | `WaterInfos.a` | — | `Terrain.hlsl:1404` (`waterMedia.w > 0.5 && info.a > 0.01`) | data | **MATCHES** | — |

### G. Caustics, wetness, specular occlusion

`cUnderwaterHeightMap` (the other half of the caustics/absorption path, `water_ocean.fx:117-125`) is
row **B3**; the caustics term itself only needs the gradient maps, a seabed position and
`cCausticsIntensity`.

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| G1 caustics `CalculateWaterCausticIntensity` | `functions_water.fxh:104-167`; added at `water_ocean.fx:509-513` (`* cCausticsIntensity`, `(0.3+0.7*shadowFinal)`) | gradient maps (C1) | — | absent; `Water.cs:84` prints the omission (stale: the maps *are* bound now) | — | **NOT IMPLEMENTED** | port `:104-167` — 9 taps on `cSmallWaveGradientMap` at mip 1; needs `cCausticsIntensity` (G2) |
| G2 `<Water><CausticsIntensity>` | `constants.fxh:171` | ambient `<Water><CausticsIntensity>` (exe name `0x1451e8ca8`) | `141e684f4 MOV EAX,[RCX+0x28]`, `141e684f7 MOV [RDI+0x244],EAX` | **not parsed** (`AmbientWater.cs:22-35` has no field) | — | **DEVIATES** — the shipped field exists and is ignored | add `float? CausticsIntensity` to `AmbientWater` and pass it to b1 |
| G3 `cWetness` | `constants.fxh:118`, `functions_wetness.fxh` | ambient state `[+0xba0]` | `141e68045 MOVSS [RDI+0x110],XMM1` | absent | class 9 / not a surface input | **NOT IN DATA** — no water effect samples `cWetness` (scan: `water_ocean.fx`, `water_effects.fx`, `water_inland_water.fx`, `water_physical_waves.fx`, `water_cluster_flow.fx`, `water_reflection.fx`, `functions_water.fxh`, `constants_water.fxh`) | nothing for the ocean; it belongs to props/terrain |
| G4 `cSOIntensity` | `constants.fxh:102` | ambient AO block | `141e67e0a MOV EAX,[RCX+0x7b4]`, `141e67e17 MOV [RDI+0xe8],EAX` | absent | as G3 | **NOT IN DATA** — same scan, no water shader reads it | nothing |

### H. Reflection

`cScreenReflectEnabled` / `cScreenReflectResFactor` / `cScreenReflectMap` (`constants.fxh:113-115`,
`:304`) are **not** read by `water_ocean.fx`: the ocean reflects the planar map plus the sky cube.
SSR is a feature of the *inland* water (`water_inland_water.fx`, and the "Inland Water SSR" pass name
at `0x1451e3a20`), which the viewer does not draw. So no row here is about SSR.

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| H1 planar target | `water_ocean.fx:411` (`cReflectionColorMap`) | RTT 5 `RT_REFLECTION_MAP_COLOR`/`_DEPTH` | `FUN_141ec3b70`: `141ec3ce5 MOVSS XMM0,[R12+0xf0]` (scale), `141ec3d0b MOV qword [RSP+0x58],0x1b` (RGBA16F), `141ec3d44 MOV dword [RSP+0x50],0x3` (**3 mips**) | `ReflectionPass.cs:25` (`MeasuredScale = 1.0`, live-measured), `:98` **1 mip** | viewer | **DEVIATES** — 1 mip instead of 3, and the scale factor is a measured constant with no writer | create 3 mips + generate them; keep the omission for `settings+0xf0` |
| H2 the 10-tap filter with the +2-texel shift | `water_reflection.fx:54-92` (offsets `:60-69`, alpha gate `:80`, `:91-92`) | — | — | `Terrain.hlsl:1275-1295` verbatim (same offsets, `+int2(0,2)`, `step(0.001,a)`, `/(n+1e-4)`, `/10`) | shader-lit | **MATCHES** | — |
| H3 filter mip = `roughness` | `water_ocean.fx:411` (`LOD roughness`, `roughness ∈ [1,2.25]`) | — | — | `Load(int3(p,0))` at mip 0 | — | **DEVIATES** — no roughness blur of the reflection | `SampleLevel(…, roughness)` once H1 has mips |
| H4 reflection depth crop | `water_ocean.fx:407-409` (`cReflectionDepthMap`, `reflectionCoordOffset = saturate(dot(cCamDirection.xz,N.xz))·0.5·reflectionDepth`) | `RT_REFLECTION_MAP_DEPTH` | same `FUN_141ec3b70` (second target) | absent | — | **NOT IMPLEMENTED** | bind the reflection depth (the viewer already creates it, `ReflectionPass.cs:100-104`) and apply `:407-409` |
| H5 `planarReflection` / `reflectionMapAlpha` | `water_ocean.fx:414-415` (`abs(N.y)^(1+roughness·32)`, `min(0.9, a·planar)`) | — | — | `Terrain.hlsl:1387` = `min(0.9, a)` only | — | **DEVIATES** — the comment at `:1378` claims the term is 1; it is ~0 as soon as the normal tilts, so today's water over-reflects wherever C1/C3 give it a slope | add `pow(saturate(abs(waveNormal.y)), 1+32*roughness)` |
| H6 `reflectionOffsetFactor` | `water_ocean.fx:355-360` (`(1-saturate(d/256))·0.2 + pow(saturate(-dot(reflV,viewV)),8)·0.5`), applied `:406` and `:477` | — | — | absent | — | **NOT IMPLEMENTED** | one line each in the reflection and refraction UVs |
| H7 sky reflection + fake clouds | `water_ocean.fx:363-401` (`cSkyRenderTarget` cube LOD `roughness·4`, `cNoiseTex2` clouds, `DarkenCloudsAtNight`, `ApplyCloudIllumination`) | `RTT_SKY_CUBEMAP` 64²×6×3 | `FUN_141da2760` (renderer `0x0b` slot 11, per `ENGINE-WATER-IMPL.md` §8) | absent; `ReflectionPass.cs:129` prints it | class 9 | **NOT IMPLEMENTED** | build the 64² cube from the existing sky scattering and bind it; this is what fills the horizon where the planar map is empty |
| H8 props/models in the reflection | `water_ocean.fx:403-427` (whole scene mirrored) | — | pass 8 | terrain only (`Dx12Viewer.Frame.cs:29-38`), stated at `ReflectionPass.cs:128` | — | **NOT IMPLEMENTED** | add `DrawProps(…, mirrored)` to `DrawReflectionPass` |

### I. Water shadows and the water stencil

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| I1 `shadowFinal = psShadow2Obj(8,10,PosWS,0,screenPos)` | `water_ocean.fx:432-437`; `functions_shadow.fxh` `psShadow2Obj` | shadow map (`RT_SHADOW_DEPTH`) | shadow pass (the viewer has one, `ShadowPass`) | hardcoded `shadow = 1` | VIEWER-CONST | **NOT IMPLEMENTED** | sample the existing shadow map with `filterRadius 8`, `sampleCount 10`; it feeds A5, A8-through-`:517`, F4 and the specular `:671` |
| I2 `cWaterShadow` | — | — | — | — | — | **NOT IN DATA** — the identifier does not occur in any water shader (scan as G3) | nothing |
| I3 `WATER_STENCIL_REF` write | `water_ocean.fx:1237-1239` (`StencilFunc NOT_EQUAL`, `StencilRef = CUTOUT\|WATER`, `StencilMask`/`WriteMask`), constant `0x04` at `defines.fxh:73` | — | PSO state from the shipped `.fxo` | none: the water PSO has `DepthStencilState = None` (`WaterPass.cs:117`) and the depth target is `D32_Float` with no stencil plane | — | **NOT IMPLEMENTED** | change the depth format to `D32_Float_S8X8_UInt` and give the water PSO the shipped stencil state |
| I4 decal stencil test | `prop_decal.fx:317-334` (`StencilFunc EQUAL`, `Ref`, `Mask = WATER_STENCIL_REF`) | — | — | decals are drawn after the water with no stencil state (`Dx12Viewer.Frame.cs:603-607` claims otherwise) | — | **NOT IMPLEMENTED** | follows I3; until then fix the comment so the code does not claim a gate it does not have |

### J. Refraction and the final blend

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| J1 refraction = scene colour at an offset UV | `water_ocean.fx:476-489` (`normal.xz * reflectionOffsetFactor * 0.4 * saturate(waterY - sceneY)`) | `cColorBufferCopy` (opaque colour) | — | absent: the blend reads the target through dual-source, so no offset is possible | — | **NOT IMPLEMENTED** | needs a colour copy (one `CopyResource` after the opaque pass) |
| J2 refraction-depth fallback | `water_ocean.fx:482-486` (if the refracted depth is in front of the water, resample the unshifted coord) | `cDepthBufferCopy` | — | has `t7` (depth) but no second tap | — | **NOT IMPLEMENTED** | follows J1 |
| J3 absorption / caustics applied to the refraction | `water_ocean.fx:517-521` (`refractionColor = (refractionColor+caustics)*absorption; waterColor = lerp(refractionColor, waterColor, refractionLerpFac)`) | — | — | `Terrain.hlsl:1423` puts `absorption*(1-refractionLerp)*t` into the **scene weight** | — | **DEVIATES** — algebraically equivalent for the *view-independent* case, but it cannot carry caustics (a colour added to the refracted light) | implement J1 and move the absorption to the refracted colour |
| J4 final lerp to the scene (shore transparency) | `water_ocean.fx:675-690` (`transparency = saturate((PosWS.y - sceneY)·(2+min(30, r²·20+(1-b)·20)))`, `+ step(1,sceneY)`) | `WaterInfos.r`, `.b` | — | `Terrain.hlsl:1420-1423` (same formula on `sea - bed.y`; the `step(1,sceneY)` term is missing); dual-source `colour + scene·weight` (`WaterPass.cs:112`) | data | **MATCHES** (the missing `step` only matters for a seabed above sea level) | add the `step(1, bed.y)` term |
| J5 `ApplyScattering` / extinction | `water_ocean.fx:702`; `ComputeScattering` in the VS `:212`; `constants_scattering.fxh` | ambient `<Atmosphere>` | — | absent for water (terrain/sky have it) | — | **NOT IMPLEMENTED** | the water reaches the same combine pass as land; add the same `ApplyScattering` call the terrain uses |
| J6 `ApplyUndiscovered` tint | `water_ocean.fx:695` | session state | — | absent | class 9 | **NOT IN DATA** for the editor (no fog-of-war) | print an omission if the island ever carries the state |

### K. Clocks

| element | shipped shader | shipped data field | exe producer | viewer today | layer | verdict | fix |
|---|---|---|---|---|---|---|---|
| K1 `cTimer.x` (foam/bubble phase) | `constants.fxh:81`; used `water_ocean.fx:272` (`*0.06`), `:604` (`sin(t*0.5)`), `:650` (`*0.03`) | session render clock | `0x141e678a0`: `141e679a7 MOVUPS XMM0,[RAX+0x48]`, `141e679ad MOVUPS [RDI],XMM0` | `WaterPass.cs:226` `data[40] = waterTime` = `Stopwatch` seconds (`Dx12Viewer.cs:174`), frozen by `--scene-time` | viewer | **DEVIATES** — wall time instead of render time (which the engine scales with game speed); labelled in `WaterPass.cs:225` | acceptable as a viewer rule; make it the *same* clock as the FFT chain (it already is) |
| K2 `cWaveTime` | `constants_water.fxh:37`; `water_ocean.fx:129`, `:870-877`, `:1095` | — | `0x141daa5b0`: `141daa5d2 MOV EAX,[RDX+0x3c]` (ms) `141daa5da DIVSS [0x14550df10]` (1000) `141daa5e2 MULSS [0x14550d580]` (**0.1**) `141daa5ea ADDSS XMM0,[RCX+0x40]` `141daa5ef MOVSS [RCX+0x40],XMM0` | `WaterPass.cs:236` `waterTime*0.1`; `OceanFftConstants.WaveTimeAfter` | derived | **MATCHES** | use `OceanFftConstants.WaveTimeAfter` in `WaterPass` so the two cannot drift |
| K3 `cRealTimer` | `constants.fxh:82` | wall clock `[+0x3d8]` | `141e679b0 MOVUPS XMM0,[RSI+0x3d8]`, `141e679b7 MOVUPS [RDI+0x10]` | absent | — | **NOT IN DATA** — no water effect reads `cRealTimer` | nothing |
| K4 the 0.04 phase clock (`cbWater.cWaterCausticsOffset`) | `constants_water.fxh:18`; used only by the commented-out map caustics (`functions_water.fxh:181`) | — | `0x141daaf70`: `141daaff8 MULSS XMM9,[0x14550d520]` (**0.04**) then `fract()` per component (`CALL 0x144c0af48`), stored `141dab14b MOVUPS [RDI+0x58],XMM2` | absent | — | **NOT IN DATA** — the live shader computes caustics analytically (G1), so this block is dead | nothing |

---

## 3. Every hardcoded water number in the three files

The rule (AGENTS.md): a game value must be read from the data; a shipped-shader literal must cite
`file:line`; a viewer rule must be derived from the frame and labelled. Audited files:
`Passes/WaterPass.cs`, `Environment/Water.cs`, the water section of `Shaders/Terrain.hlsl`
(lines 1202-1425).

### 3.1 `Passes/WaterPass.cs`

| line | literal | what it is | should come from | verdict |
|---|---|---|---|---|
| 45 | `VertexStride = 12` | `float3` quad vertex | layout | fine |
| 50-53 | `ConstantBytes = 256`, `ConstantFloats = 56` | b1 block size | layout (D3D12 256-byte CBV alignment) | fine |
| 112 | `Blend.One, Source1Color` | dual-source `colour + scene·weight` | an implementation choice that reproduces `water_ocean.fx:689`; the engine instead lerps against `cColorBufferCopy` | acceptable substitute, must stay labelled |
| 141-149 | quad corners `±1` | unit quad scaled to the far plane | viewer rule (`WaterVS`), documented at `:139-140` | fine |
| 214 | `data[25] = 0f` sea level | the ocean plane is y = 0 (`water_ocean.fx:157`, `:550`, `:680`) | engine origin | fine, cite the shader lines |
| 234 | `1f/16f` cUVScale | `1/(patchLen × displacementScale)` = `1/(4096 × 1/256)` | `0x141dab309` (inst) / `OceanFftConstants.UVScale` | **defect: typed a second time** |
| 235 | `1f/1024f` cUVOffset | engine literal `0x3a800000` | `0x141dab2f2` / `OceanFftConstants.UVOffset` | **defect: typed a second time** |
| 236 | `0.125f` cGridLen | `512/patchLen` | `0x141dab31b` / `OceanFftConstants.GridLength` | **defect: typed a second time** |
| 236 | `0.1f` wave-clock rate | `DAT_14550d580` | `0x141daa5e2` / `OceanFftConstants.WaveTimeAfter` | **defect: typed a second time** |
| 240 | `16f` cTexelLengthX2 | `patchLen/256` | `0x141dab2d1` / `OceanFftConstants.TexelLengthX2` | **defect: typed a second time** |
| 27 | `FoamSrvSlot = 34` | descriptor slot | must not equal `MaterialMapSlot = 34` (`Dx12Viewer.cs:391`) | **defect: collision, foam therefore unbound** |

### 3.2 `Environment/Water.cs`

| line | value | what it is | should come from | verdict |
|---|---|---|---|---|
| 58 | `shallow = ambient.Shallow ?? color` | neutral identity when the document has no shallow colour | `Log.NotFound` already covers the deep colour; the shallow fallback is silent | **defect: silent fallback** (print it) |
| 59, 77, 78 | `?? 0f` for ViewDepth / LightDepth / Absorption | neutral 0 | allowed as "neutral identity", and `:79-82` prints — but `viewDepth = 0` *disables the whole depth blend* (`:100-103` says so) | borderline: `LightDepth/Absorption = 0` makes `absorption = pow(1-l, 0) = 1`, i.e. no absorption, only the omission line marks it |
| 83 | `1` for `cWaterQuality` and `nightFactor` | two different stand-ins in one line | quality: genuinely NOT FOUND; **nightFactor: available** (A4) | **defect for nightFactor** |
| 98-99 | omission text | claims `cUVScale`/`cUVOffset` per-patch formula unrecovered and the FFT cascade unbound | both are now known/bound (§4.5) | **defect: stale text** |
| 68-78 | plane extent from the mesh | viewer rule | labelled at `:65-67` | fine |

### 3.3 `Shaders/Terrain.hlsl` water section

Every non-obvious literal below is a *transcribed shipped-shader constant*, which is allowed **only**
because the comment cites the line; none of them is a game value chosen by the viewer:

| line | literal | shipped source |
|---|---|---|
| 1279-1280 | the 10 filter offsets, `int2(0,2)` shift | `water_reflection.fx:54`, `:60-69` |
| 1287, 1290, 1292-1293 | `0.001`, `/10`, `+0.0001` | `water_reflection.fx:80`, `:91-92` |
| 1334-1341 | `1e-3` footprint guard | viewer guard |
| 1345-1346 | `0.85`, `0.55` | `water_ocean.fx:454-455` |
| 1347-1349 | `saturate`, `1e-4` | `water_ocean.fx:501-502` |
| 1362 | `0.5`, exponent `0.1` | `water_ocean.fx:269` |
| 1367 | exponent `0.2` | `water_ocean.fx:504` |
| 1368 | `max(0.01, 2.0 - shallow*2.0)` | `water_ocean.fx:517` |
| 1376-1384 | `0.2` fresnel0, exponent `3.5` | `water_ocean.fx:346-349` (`lerp(50,3.5,cWaterQuality)`) + `functions.fxh:283` |
| 1386 | `LDR_COMPRESS_FACTOR` (=1.0, `:300`) | `functions.fxh:85-101` — correct, the target is RGBA16F |
| 1387-1389 | `0.9`, `4.0`, `0.4`, `0.6` | `water_ocean.fx:415`, `:423`, `:425` |
| 1406-1411 | `0.18`, `0.6`, `a*a`, `2.5`, exponent 2 | `water_ocean.fx:596`, `:599`, `:654` |
| 1414-1417 | `0.2`, `0.33`, `0.8` | `functions_water.fxh:201-206` |
| 1420 | `2`, `30`, `20` | `water_ocean.fx:680` |
| 1311-1419 | `1e-6`, `0.5`, `1.0` pixel/NDC constants | viewer arithmetic |

**The one viewer value in this shader that stands in for a game value is the flat normal at
`1353`** (`float3(0,1,0)` when the gradient maps are absent) and the `shadow = 1` / `nightFactor = 1`
pairs at `1412-1414` — each is printed on the CPU side, so each is a *reported* neutral, not a silent
default. They are still open items (A4, I1).

---

## 4. The specific questions, answered

### 4.1 The `<Water>` field names are the exe's own table

Contiguous ASCII names in `.xtext` — `0x1451e8c28 WaveAmplitude`, `…c48 WaveSize`, `…c58
WaveChoppiness`, `…c68 WaveSeed`, `…c78 WindDamping`, `…c88 LightDepth`, `…c98 ViewDepth`,
`…ca8 CausticsIntensity`, `…cc0 Absorption`, `…cd0 WaterColorShallow`, `…ce8 WaterColorDeep`.
So `<CausticsIntensity>` is a real shipped field the viewer does not read (G2), and every other name
`AmbientWater.cs` parses is the engine's.

### 4.2 The water colours are gamma-encoded in the document

`0x141daaf70` stores `cWaterColorDeep` as `pow(manager+0x164..0x16c, 2.2)`
(`141dab15d`, `141dab165`, `141dab16b`) and `cWaterColorShallow` as
`pow(manager+0x170..0x178, 2.2)` (`141dab1b9`, `141dab1be`); the exponent is the literal `2.2` at
`0x14550da78`, and `functions.fxh:107` defines `GammaToLinear(x) = AbsPow(x, 2.2)`. The second
method is the arithmetic: for `colony01`, `<WaterColorDeep>` `0.0549/0.1608/0.2706` → linear
`0.00174/0.0183/0.0560`. The viewer uploads the gamma triple as if it were linear
(`Water.cs:68-78` → `WaterPass.cs:207-209`). **INFERRED**: that `manager+0x164..0x178` holds the XML
triple unchanged — its writer is not found (`ANNO1800-WATER-CONSTANTS-TRACE.md` §5.1). The *decode*
itself is instruction-proven.

### 4.3 `nightFactor` is available today

`cDayNight` is written into `cbPerFrame+0x30` at `141e67b25`; the viewer already uploads the same four
floats as `dayNight` (`Terrain.hlsl:34`, filled at `Dx12Viewer.Frame.cs:236-239`) and the water draw
binds that same b0 block (`WaterPass.cs:181`). `Water.cs:83`'s claim that it "has no recovered
source" is stale for `cDayNight` (it stays true for `cWaterQuality`).

### 4.4 Painted foam is written but not bound

`Dx12Viewer.Terrain.cs:726-730` states that `UploadWaterFoam()` is commented out because
`FoamSrvSlot = 34` collides with the per-material map table (`MaterialMapSlot = 34`,
`Dx12Viewer.cs:391`, used as `MaterialMapSlot + map*32 + id` at `:949`). The heap is
`34 + 128 + 4 = 166` descriptors, so slots `162..165` are the wave volumes and the two gradient maps
and **no slot is free**. Meanwhile `ReportWaterInputs` (`:573-637`) still prints `cWaterFoamMap … 
reader accepts`, which reads as "in use". `waterMedia.w` is therefore always 0 and
`Terrain.hlsl:1404-1419` never runs.

### 4.5 `cUVScale` / `cUVOffset` are NOT per-patch — question closed

`WATER-FFT-PORT.md` §5 item 1 and `ENGINE-WATER-IMPL.md` §3.2/§11.4 both left this open. The stores
are in `0x141daaf70`, which is the **once-per-frame** constant update, not the per-patch draw
(`0x141d1aa10`):

```
141dab2e0  MOVSS XMM0,[RAX+4]        ; sim[1] = 0.00390625  (cDisplacementScale)
141dab2e5  MULSS XMM0,[RAX]          ;        x sim[0] = 4096 (cOceanPatchLength)
141dab2fc  DIVSS XMM14,XMM0          ; 1.0 / (4096 * 1/256)
141dab309  MOVSS [RDI+0xbc],XMM14    ; cUVScale = 0.0625
141dab2f2  MOV dword [RDI+0xd0],0x3a800000   ; cUVOffset = 0.0009765625 (1/1024, literal)
141dab31b  DIVSS XMM0,[RDX]          ; 512 / 4096
141dab31f  MOVSS [RDI+0xdc],XMM0     ; cGridLen = 0.125
```

The per-patch pair is a **different** pair of fields, in `0x141d1aa10`:
`141d1af47 MOVSS [RDI+0x10c],XMM2` / `141d1af4f MOVSS [RDI+0x108],XMM1` (`cUVBase =
patchXZ/(patchLen·dispScale)·k`) and `141d1af5f MULSS XMM2,[0x14550e1b0]` + `141d1af7e MOVSS
[RDI+0x110],XMM2` (`cPerlinMovement = clock·(-1,0)·0.3`). The fill site is `ocean+0xa0` for a 0x48-byte
block (`141dab3bf MOV R8D,0x48`, `141dab3cb CALL [RAX+0x48]`), which is exactly `cbOceanFFT`'s
13 members plus the debug field. Two independent methods agree (these instructions; and
`ANNO1800-WATER-CONSTANTS-TRACE.md` §2, which reached the same formulas from a different project and
whose arithmetic closes on 1/16 and 1/1024). **Consequence for the viewer:** its `1/16` and `1/1024`
are the right values for the right fields. What it lacks is `cUVBase`/`cPerlinMovement`, and those
matter only once the perlin blend (C6) exists.

### 4.6 `cWaterShadow` does not exist in Anno 1800's water shaders

Scan: the identifiers `cWaterShadow`, `cWetness`, `cSOIntensity` over
`fx/water_ocean.fx`, `fx/water_effects.fx`, `fx/water_inland_water.fx`, `fx/water_physical_waves.fx`,
`fx/water_cluster_flow.fx`, `fx/water_reflection.fx`, `include/functions_water.fxh`,
`include/constants_water.fxh` → **0 hits** (the only related hit is `cUnderwaterHeightMap`). The water
shadow term is the shadow-map lookup `psShadow2Obj(8,10,…)` at `water_ocean.fx:434` (I1). Do not add a
`cWaterShadow` constant.

### 4.7 What the FFT is still not wired to

Running (`ShippedOceanFftChain`, 11 dispatches): spectrum → radix → wrap-up → both gradient passes.
Written and left in SRV state: `cLargeWaveDisplacement` (§5 of `WATER-FFT-PORT.md`) — **nothing reads
it** in the viewer. Not present at all: the displaced patch geometry (E2/E3), the physical-wave sim
(E4), the wave-height blur chain (E6), and the per-surface consumption of
`cSmallWaveDisplacementMap*` in the *vertex* stage (only the compute gradients use them). The exe shows
the surface is a patch draw of `vsWaterFFT` (`141d1b6f0` with `EDX = verts+2` for the strip technique),
so until E2 exists the large-wave displacement map has no consumer by design.

### 4.8 Stale claims this document corrects

| location | claim | correction |
|---|---|---|
| `Water.cs:83` | `cDayNight` "has no recovered source" | producer found: `141e67b25`; and the viewer already has the value in b0 |
| `Water.cs:84` | caustics "need the wave gradient maps, which are not bound" | they are bound (`t44/t45`, `Dx12Viewer.ShippedOceanFft.cs:186-198`) |
| `Water.cs:98` | `cUVScale`/`cUVOffset` per-patch formula not recovered | §4.5: not per-patch, formulas recovered |
| `Water.cs:99` | "the FFT cascade … not bound" | the chain runs 11 dispatches per frame |
| `Terrain.hlsl:1370-1371` | "csOceanGradients' fold term … makes the shipped sea read" | no fold term is used in the port; the engine uses `gradient.a` only at `:561` |
| `Terrain.hlsl:1376-1378` | "planarReflection = N.y^(..) = 1" | only true for a flat normal; see H5 |
| `Terrain.hlsl:1343-1344` | "cWaterQuality = 1 … reduce :449-450 to the deep colour" | true for A5/A6/A7; it does **not** license skipping the gamma decode (A1) |
| `Dx12Viewer.Frame.cs:603` | "The Decal effect tests the stencil bit water sets" | no stencil plane exists; the water sets no bit (I3/I4) |
| `WaterPass.cs:23-27` | "Slot 31 sits between the reflection (30) and WaterInfos (33)" | `FoamSrvSlot = 34`, which is `MaterialMapSlot` |
| `Dx12Viewer.Terrain.cs:708` | `// (kept)` | residue of the withdrawn foam binding |
| `ENGINE-WATER-IMPL.md` §3.2 | `cTexelLengthX2`/`cGridLen`/`cUVScale`/`cChoppyScale`/`cDisplacementScale` "NOT FOUND" | all five are stored in `0x141daaf70` (§4.5, `141dab2d1`/`141dab31f`/`141dab309`/`141dab315`/`141dab33a`) |
| `ENGINE-WATER-IMPL.md` §6.2 | the small-wave volume payload "1 B/texel does not match … decode **UNKNOWN**" | superseded by `WATER-FFT-PORT.md` §3 (BC6H_Sf16 512×512×48, reader accepts, layout checked) |
| `ENGINE-WATER-IMPL.md` §7 | `settings+0xf0` value NOT FOUND | still true; the viewer measured 1.0 live (`ReflectionPass.cs:21-25`) |

---

## 5. Reproduction

```powershell
# the per-frame water constant fill (cbWater + cbOceanFFT)
tools\annore\ghidra.ps1 disasm 141daaf70 141dab470
# the wave clock
tools\annore\ghidra.ps1 disasm 141daa5b0 141daa610
# the surface draw: per-patch cUVBase/cPerlinMovement and the two technique draws
tools\annore\ghidra.ps1 disasm 141d1aa10 141d1b6f7
# WaterInfos -> texture
tools\annore\ghidra.ps1 disasm 141d19000 141d191e7
# cbPerFrame water/day-night/AO/weather stores
tools\annore\ghidra.ps1 disasm 141e684d0 141e68520
tools\annore\ghidra.ps1 disasm 141e679a0 141e67b30
# the reflection targets
tools\annore\ghidra.ps1 disasm 141ec3ce0 141ec3d60
# literals
tools\annore\ghidra.ps1 const 0x14550d46c 0x14550d580 0x14550da78 0x14550ded0 0x14550df10 0x14550e1b0
# shipped file names and <Water> field names
tools\annore\ghidra.ps1 find waves_small ; find foam01 ; find perlin_noise ; find ViewDepth
```

`ghproj_anim` has no instructions, so every `disasm` above decodes on demand; addresses are
instruction addresses. `py-query` scripts used for the batched dumps live under
`C:\Users\vadim\AppData\Local\Temp\opencode\water_probe*.py` (throwaway).
## 6. Ranked fix list (visual gain per unit of work)

1. **Gamma-decode the two water colours** (A1, A2). Two `MathF.Pow(…, 2.2f)` calls plus a log line;
   changes the whole sea colour. Nothing else on this list is this cheap.
2. **`nightFactor` + `shadowFinal` from values the pass already has** (A4, I1). `dayNight.x` is in b0;
   the shadow map exists. Turns the water from "always noon, always lit" into a lit surface, and
   enables A5 (`:449`) and F4.
3. **Detail normals** (C7). Two `SampleGrad` taps on maps already bound; ends the smooth-plastic look
   within 96 world units.
4. **Gradient lerp by `WaterInfos.r`, not `viewDepth`; `planarReflection` |N.y| factor** (C2, H5).
   Two expressions; stops the reflection from being a mirror on a wave slope.
5. **Restore the foam binding and move it off slot 34** (F3), then add `animNoise2` (F2) and the
   coarse sample (F1). Visible shoreline character, and removes a misleading log line.
6. **Mip chain on the two gradient targets + `SampleLevel(roughness)` on the reflection** (C1, H3).
   Kills the distance shimmer; needs one mip-generation pass the bake path already has.
7. **Reflection depth crop + offset factor** (H4, H6). The reflection starts sticking to the surface
   instead of sliding.
8. **Gamma + `cCausticsIntensity` + caustics term** (G1, G2). Nine gradient taps + one field parse.
9. **Perlin far-field blend** (C6, D3). One shipped texture, four constants, horizon-only gain.
10. **Sky cube reflection** (H7). Largest single *scene* gain (the horizon stops being flat colour) but
    needs the cube pass.
11. **`ApplyScattering` on water** (J5). Cheap once the constants are shared, and it is what makes the
    horizon water meet the sky.
12. **Displaced patch geometry + `cPhysicalWaves`** (E2-E4). A subsystem; do it last, and only with the
    displaced VS, because it makes every other wave term correct by construction.
13. **Water stencil + decal gate** (I3, I4) and the false comment. No visible gain today; do it with
    whatever next needs the stencil (`NO_POST_COLORIZATION`, `APPLY_SSAO` are also unimplemented).
14. **Stale log/doc text** (§4.8). Zero pixel gain, but each line is an evidence claim that is wrong.

---

## 7. What is unknown

1. **`cWaterQuality`** — no producer. Tried: the identifier as a string (0 hits); the
   `AMBIENT_SET_WATER_QUALITY` command name (`0x1451e7c78`) has no code xref findable with
   `string_xrefs` (which returned 0 hits even for strings that certainly exist, so that API is not
   usable in this project); the docs' earlier scans (`ENGINE-WATER-IMPL.md` §11.6,
   `ANNO1800-WATER-CONSTANTS-TRACE.md` §5.2) reached NOT FOUND independently. The bit field of
   `cbPerFrame` at `constants.fxh:205` was not isolated, so its store offset is not named. **Do not
   read it from any file**; keep 1 + the omission.
2. **The writer of `water manager +0x164..+0x178` (the colours) and `+0x24..+0x30` (absorption,
   caustics, light/view depth).** The fill instructions are named (A1, A8, G2), the *source* is
   **INFERRED** to be the ambient `<Water>` block from field order and defaults
   (`ANNO1800-WATER-CONSTANTS-TRACE.md` §4b). A live read of `*(0x1462bc748)+0x24..0x30` and
   `+0x164..0x178` against the XML would settle both it and the gamma decode (A1). Not done here
   (method 10 requires a running game; this task is documentation only).
3. **`cWaterInfoCoord`'s unit.** `1/(w,h)` of a grid object (`141dab142`); whether `w` is world units
   or cells is not established, and the two readings differ by the cell size (B5).
4. **`settings+0xf0`** (the reflection target scale, `141ec3ce5`) — read live as 1.0 at Water quality 2
   (`ReflectionPass.cs:21-25`); its writer is still unfound.
5. **The cascade list `FUN_141ec76d0`** (patch xz/size/lod, stride 0x24) — only its consumer
   `0x141d1aa10` is read. Needed for E2/E3.
6. **The per-patch factor `k` in `cUVBase = patchXZ/(patchLen·dispScale)·[RDX+0xc]`** and
   `[RDX+0x10]` (the `cPerlinMovement` multiplier): `RDX` is an object whose identity I did not
   establish.
7. **`OceanWaveHeightsDownsample`/`Blur_1`/`Blur_2`'s consumer** — still unknown
   (`ENGINE-WATER-IMPL.md` §11.9); the surface shader does not read the result.
8. **`waves_small_xz_%02u.dds`** (`0x1451f65e0`) — the exe has a *per-slice file name* for the
   small-wave volume. Whether that is a dev-time bake/cache writer or a runtime path is not
   established; it is a lead for regenerating the volume rather than reading the DDS payload.
9. **The physical-wave maps' producer** (`water_physical_waves.fx:279 tPhysicalWavesSimulation`,
   `cPhysWavesRT0/1`) and `cPhysicalWaves` (manager `+0x14`): values and pass wiring not traced.
10. **`WaterFlow`** (`.b` distance-to-coast, `.rg` direction) — parsed by the island reader, never
    uploaded; it gates C5, F1 and F5.

**Not verified in this task:** nothing was built, no frame was rendered, and no all-island gate was
run (this is a documentation-only change, so the AGENTS.md population gates do not apply to it, but
neither does this document constitute a rendering acceptance).
