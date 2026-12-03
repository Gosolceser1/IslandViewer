# Anno 1800 ocean water: exe address index

Where to find every part of the ocean in `Anno1800.exe` (image base `0x140000000`; Binary Ninja shows `0x140001000+off`
after the rebase display change - same addresses). Status words: PROVEN = read in the exe; EXACT = the viewer reads it
from the exe at run time. Full evidence and history: `ANNO1800-WATER-ENGINE-MAP.md` (same folder).

## 1. Effect files (UTF-16 path strings in .rdata)

| Address | Effect | Used for |
|---|---|---|
| `0x145200b38` | `data/shaders/fx/water_ocean.fx` | ocean surface (WaterFFT_TriStrip / WaterFFT_TriList), FFT compute chain, OceanGradients |
| `0x14520df70` | `data\shaders\fx\physical_waves.fx` | surf simulation `csPhysicalWaves` |
| `0x145200900` | `data/shaders/fx/generate_mips.fx` | gradient-map mip chain |
| `0x14520dfc0` | `water_reflection.fx` | planar reflection blur |
| `0x1452004d0` | `water_effects.fx` | "Render Water Effects" pass |
| `0x14520abf0` | `water_cluster_flow.fx` | river flow maps (not ocean, shares the water blocks) |
| `0x1451fd990` | `water_inland_water.fx` | rivers/lakes |
| `0x1451eae48` | `model_water.fx` | object water (ShaderID 7) |

## 2. Render pass table (`sub_141c389b0`)

| Pass name | Phase | Renderer id |
|---|---|---|
| "Water FFT simulation" | 0x12 (compute) | 8 |
| "Physical waves simulation" | 0x12 | 8 |
| "Ocean water rendering" | 0x10 (ocean) | 8 |
| "Render Inland Waters" | 3 (transparent) | 9 |
| "Render Water Effects" | 3 | 8 |
| "Underwater" | 2 (opaque) | 0x16 |
| "Copy Default" (scene colour/depth copy the ocean refracts) | 2 | 0xc |

AddRenderPass = `sub_141c3d9f0(ctx, phase, renderer, name)`.

## 3. Water manager, objects and globals

| Address | What |
|---|---|
| `[0x1462bc740]+8` | world terrain/water manager (`+0x90` water-mask grid levels, `+0xc0` underwater object) |
| watermgr `+0x4680` | ocean parameter block P[] (defaults `sub_141d157b0`, .rdata `0x14550f780` / `0x14550f7e0`, init block `0x14550f820` via `sub_141ec2550`) |
| watermgr `+0x140` | copy of the ambient `<Water>` block |
| watermgr `+0x1f8` / `+0x1fc` | surf parity / max level |
| watermgr `+0x200` | patch index sets, `24 * ((((level*3+L)*3+R)*3+B)*3+T)` |
| watermgr `+0xd0` / `+0xd8` | surf state buffer pairs |
| `[0x1462bc5e8]` | CEngineSettings (`+0x100` ocean split threshold, `+0xf5` surf enabled, `+0x119` shadows) |
| `[0x1462bc808]` | camera (`+0x144` far plane, `+0x318` inverse view-projection) |
| `[0x1462bc7d0]+0x4d60` | game state (`+0x34` game clock ms, `+0xbc8` wind base angle, `+0xbcc` wind strength) |
| `[0x1462bc7c8]` | weather object (wind `+0x24` angle offset, `+0x28` strength, `+0x2c/+0x30` direction) |
| `[0x1462bc5f0]+0x120..0x178` | engine null texture views (binder case `0x141d4307a`, created by `sub_141d54590`) |

## 4. Functions

| Function | Does |
|---|---|
| `sub_141ec4e80` | per-frame ocean update: root patch (size, origin, far), calls the cascade and the surf window |
| `sub_141ec7a50` | patch quadtree build (viewport width/height `context+0x118/+0x11c`) |
| `sub_141ec71b0` | split error over sample table `0x145206bcc` |
| `sub_141ec6e50` | patch cull: 9 points vs water-mask grid + island bitset, then view box `sub_141fb4b90` |
| `sub_141e42170` | node water-grid level `log2(clamp(pow2, 8, 128)) - 3` (De Bruijn table `0x1451f5790`) |
| `sub_141ec76d0` / `sub_141ec75e0` | patch seams / neighbour descent (tolerances `[0x14550d84c]` 0.999, `[0x14550da44]` 1.999, `[0x14550dbe8]` 3.999) |
| `sub_141ec29b0`, `sub_141ec6cb0`, `sub_141ec6530` | OceanIB index sets: inner strip, stitched edge list |
| `sub_141d1a460` -> `sub_141d1aa10` | ocean draw: technique 0 WaterFFT_TriStrip, then 1 WaterFFT_TriList (calls `0x141d1a9b8` / `0x141d1a9cb`) |
| `sub_141d14ae0` | FFT dispatch schedule (records at `0x141d14c25 + 0x1f*k`) |
| `sub_141d1a1b0` -> `sub_141d185b0` | gradient maps each frame (0x20 x 0x20 groups) + mips (`or eax,6` at `0x141d1623a`) |
| `sub_141d17630`, `sub_141d18260` | cbHeightMapInit from the ambient block (amplitude x `[0x14550d410]`, seed x 10 at `0x141d1836d`, minSize `[0x14550f82c]`) |
| `sub_141daaf70` (`0x141dab2a0..`) | cbOceanFFT + cbWater writer (caustics, colours pow 2.2, cWaterInfoCoord, uvOffset imm32 `0x141dab2f8`) |
| `sub_141daa620` | ocean shader loader: PATCH_BLEND_BEGIN `[0x14550dd64]` (35) at `0x141daa8e5`, END `[0x14550de88]` (320) at `0x141daa923` |
| `sub_141daa5b0` | wave clock `+0x40 += ms / [0x14550df10] * [0x14550d580]` (skipped while `[[0x1462d7748]+0x388]` paused) |
| `sub_141ec5e50` | surf window + cbWaterPhysicalWaves (`cSettings0/1`), every frame |
| `sub_141ec5410` | surf step gate (`[0x14550d508]` 1/30 s / N, N = `[[0x1462bc5e0]+0x70]`, set 1 at `0x141cd0df4`) |
| `sub_141ec5540` | `csPhysicalWaves` dispatch on step frames, (N+7)/8 groups |
| `sub_141d19b80`, `sub_141dbf970` | water-mask grid build / world refresh (threshold `[0x14550d4f0]` 0.1, half step `[0x14550d700]`, no-island height `[0x14550e26c]` -12) |
| `sub_141d18d70`, `sub_141d19000`, `sub_141d193b0` | session WaterInfos / WaterFlow grids: size, per-island paste, upload |
| `sub_141e73650`, `sub_141e73f10` | weather ctor / live wind (clamp `[0x14550d580]` 0.1 .. `[0x14550dbec]` 4.0) |
| `sub_141c68670`, `sub_1468c6cf0` | wind direction interpolation (render command 0x109) / WeatherFeature GUID 140832 |
| `sub_141ea0830` | shadow sample offsets the ocean reads (`cShadowSampleOffsets`) |
| `sub_141c7b950`, `sub_141fb0d50` (+ instruction `0x141ec2448`) | reflection: mirror camera/near plane, oblique projection (camera flag `+0x6d8` bit 0, plane `+0x6dc`), mirror-plane store |
| `sub_141dac940` | reflection blur (water_reflection.fx) |
| `sub_141da71d0`, `sub_1408947c0` | underwater pass 33 gate (session mask bit 13) |
| `sub_141d54590`, `sub_141d42eb0` | null texture views / ZGZ texture binder |

## 5. Constants the viewer reads live (EngineConstant)

| Address | Name |
|---|---|
| `[0x145e64ec4]` | ocean world translation Y |
| `[0x14550d4f0]`, `[0x14550d700]`, `[0x14550e26c]` | water grid threshold, half step, no-island height |
| `[0x14550d84c]`, `[0x14550da44]`, `[0x14550dbe8]` | seam tolerances |
| `[0x14550d508]` | surf step seconds (1/30) |
| `[0x14550d5ac]`, `[0x14550dc14]`, `[0x14550dc80]`, `[0x14550e0e4]`, `[0x14550d868]` | surf metres/texel, plane height, snap scale, ray Y limit, numerator |
| `[0x14550d580]`, `[0x14550df10]` | wave time rate (0.1), ms per second (1000) |
| `[0x14550d580]`, `[0x14550dbec]` | wind strength min / max |
| `0x141d1623a` | gradient mip levels (imm8) |
| `0x141d54605`, `0x141d5460e`, `0x141d54668`, `0x141d54661` | null view format, mapping, dimension, slot |

## 6. Shader constant blocks (by name in the shipped bytecode)

`cbOceanFFT`, `cbOceanFFTPerCall` (per patch: origin, cUVBase), `cbHeightMapInit`, `cbWater`, `cbWaterPhysicalWaves`,
`cbPerFrame` (+0xf8/+0xfc wind dir, +0x100 strength), `cbCamera`, `cbScattering`, `cbShadow`, `cbPerContext`.
Textures: cLargeWaveDisplacementMap, cLarge/SmallWaveGradientMap, cPhysicalWavesMap0/1, cReflectionColorMap/DepthMap,
cColorBufferCopy, cDepthBufferCopy, cShadowMap, cSkyRenderTarget, cUnderwaterHeightMap, cUndiscoveredMask,
cPropBlurredVisibilityTex, cBlueNoiseTex, cNoiseTex2/3D, cPerlinNoiseTex, cCloudBoxDense/Sparse.

## 7. Open (not in the exe yet)

- Ambient document choice per session/region; cWaterQuality writer (pollution); underwater object generator;
  island placement matrix setter (`+0x44..+0x58`); which viewport is active when the ocean builder runs in scaled modes.
