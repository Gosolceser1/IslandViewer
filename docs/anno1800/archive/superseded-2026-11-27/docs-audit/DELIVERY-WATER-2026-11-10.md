# Water — the runtime delivery chain, 2026-11-10

Game: both        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

**Scope.** Anno 1800 (forward, `fx/water_ocean.fx`) with an Anno 117 section (§6). Every row is one
resource traced through

```
archive path / rd3d block -> reader -> decoded -> GPU upload -> descriptor -> shader read
```

and the row records **the last stage that actually happens**. A row is only "delivered" when a pass
binds it *and* a shipped shader line reads it. `SequenceCore --extract` writing a file, or a DDS
decoding to a `DdsImage`, is **not** delivery.

**Classes** (from `docs/audit/RUNTIME-DELIVERY.md` §intro):
**A** data exists in the shipped files and is not read · **B** read but not fully decoded/consumed ·
**C** decoded but not uploaded/bound · **D** not in any file (generated per frame, or genuinely absent).

**Snapshot (important).** `src/` was being edited while this audit ran: `WaterPass.cs` 20:32:41
(11,590 B), `Dx12Viewer.Frame.cs` 20:33:12 (30,955 B), `Terrain.hlsl` 20:34:55 (73,007 B),
`Dx12Viewer.Terrain.cs` 20:36:48 (64,601 B — the foam uploader landed two minutes after the first
pass). All line numbers below are **that** snapshot, and row 3 is recorded as it stands at it: the foam
chain is now complete in code but reads the wrong descriptor (§4.1), so it is not delivered.

**No frame diff was taken for this document.** The three "bound" rows are read from source, not from
a capture. Per the master index, a frame diff is still required before calling any row delivered.

---

## 1. Headline, measured

| | 1800 engine expects | viewer delivers | evidence |
|---|---:|---:|---|
| textures sampled by `water_ocean.fx` | **20** | **3** | 18 `SAMPLETEXTURE*` names in the file + `cWaterInfoMap` (`functions_water.fxh:51`) + `cDepthBufferCopy` (`:469,478,485`) |
| techniques in `water_ocean.fx` | **12** | **0** | 7 compute + 3 wave-height VS/PS + 2 surface (technique list at `:1275-1397`) |
| compute techniques run per frame | 7 | 0 | no compute pipeline exists in the viewer |
| shipped water textures the loader can upload *today* | 10 shipped | **6** (4 blocked by format) | §5 (loader blockers) |

Population facts for the island-side inputs (re-measured from
`%TEMP%\opencode\water-audit-1800.csv`, 301 islands, run 2026-11-10 00:19):

```
WaterInfos  301/301 islands, 4 B/cell on all 301, sizes 32,64,96,128,160,192,384 squared, 8,640,395 non-zero bytes
WaterFlow   301/301 islands, 4 B/cell on all 301, same square as WaterInfos on all 301, 12,450,749 non-zero bytes
splines     536 river + 6 lake + 369 coastline paths, 29,150 knots, 0 malformed, on 301 islands
<Water>     WaveSize/WaveAmplitude/WaveChoppiness/WindDamping/WindStrength/WaveSeed 301/301;
            ViewDepth/Absorption 301/301
```

So nothing in the island-side chain is missing data. Everything missing is *delivery* or *consumption*.

---

## 2. The chain, one row per resource

Shipped-shader evidence is the extracted copy under `reference/shaders/1800/` (1800) and
`reference/shaders/117/` (117); `water_ocean.fx` line numbers are 1800.

| # | resource (engine name) | class | archive path / block | reader (viewer) | last stage reached | engine evidence | change to deliver |
|---:|---|---|---|---|---|---|---|
| 1 | `cWaterInfoMap` — depth / coast waves / beach-vs-cliff / static foam | **B** | island `rd3d.data` `WaterInfos/{width,height,map}` | `IslandWater.cs:45,58-74`; header `TerrainHeader.cs:151` → `TerrainBuilder.BuildState.cs:99` | uploaded + bound: `Dx12Viewer.Terrain.cs:513-565`, SRV at `WaterPass.cs:20` (slot 33) → t40; sampled `Terrain.hlsl:1307` | `functions_water.fxh:45-52` (channels); `.r` `water_ocean.fx:103,269,454`; `.g` `:728,783`; `.b` `:157,606,680`; `.a` `:586,654`; 5-tap vertex average `:98-105`; underwater correction `:122-125` | **.g (coast waves) and .a (static foam) are never read**; no 5-tap depth average, no `underwaterHeight` correction. Add both terms from the shipped lines |
| 2 | `cWaterFlowMap` — flow dir X/Z, distance from coast, unused | **C** | island `rd3d.data` `WaterFlow/{width,height,map}` | `IslandWater.cs:51,58-74` | parsed into `WaterGrid`, printed at `Program.Viewer.cs:341`; **no upload, no descriptor, no slot** | `functions_water.fxh:56-63`; used `water_ocean.fx:92` (VS), `:606` (flowIntensity), `:728-730,:783` (coast waves) | upload like WaterInfos (`R8G8B8A8`, 4 B/cell) and bind; `.b` gates coast waves and foam, `.xy` is the foam flow direction |
| 3 | `cWaterFoamMap` — 4 foam patterns, one per channel | **C** — chain complete, **reads the wrong SRV** | `data/graphics/effects/water/foam01_0.dds` (349,700 B, 512², 10 mips, BC7_UNORM) — engine path `foam01.psd` at `0x14520d480`, loaded `0x141ec35b9`; in `FUN_141ec3510` that slot is then bound by name `cWaterFoamMap` (`0x14520d698`) through the parameter lookup at `0x141ec36c7` | `Dx12Viewer.Terrain.cs:572-598` (`UploadWaterFoam`, raw BC7 blocks via `RawDds`), called at `:609` | uploaded + `SetFoamBound(true)` at `:595-596`; sampled `Terrain.hlsl:1351-1366` — but the SRV is written to **heap slot 31 (`WaterPass.cs:27`), which `TerrainBakeTargets.cs:23,281` overwrites later in the same load** (`Dx12Viewer.cs:933` then `:935`). The water therefore reads the terrain's baked-albedo level-0 array view as foam, silently. The path at `:578` is also a hand-typed literal, not `EngineTextures.WaterFoam` + `_0.dds` | `constants.fxh:299`; sampled `water_ocean.fx:617-618`, gated by `waterInfos.a` `:586,654` | move it off slot 31 (§4.1) and derive the path from the profile; then the branch is genuinely live |
| 4 | `cWaterCausticsMap` / `caustics.dds` | **A — dead asset** | `data/graphics/effects/water/caustics.dds` (87,536 B, 256², 9 mips, DXT5); engine path `0x14520d420`, loaded `0x141ec353e` | none | not declared anywhere in `src/` (`GameEngineTextureSet` does **not** name it) | the only shader reads are **commented out** (`functions_water.fxh:184-185`); the live caustic path is `CalculateWaterCausticIntensity` (`:104-167`, called `water_ocean.fx:509`) and it reads `cSmallWaveGradientMap`, not this file | **do not bind it.** Record it as loaded-never-sampled; the caustics come from row 17 |
| 5 | `cPerlinNoiseTex` — .w height, .xy gradient | **A** | `data/graphics/effects/noise/perlin_noise.dds` (43,816 B, 64², 7 mips, legacy fourCC `0x71` = D3DFORMAT 113 `A16B16G16R16F`); path `0x14520d6b0`, loaded `0x141ec36ff` into water-manager `+0x98`; name bound `0x141d1bfbe` (`FUN_141d1bc80`) | none | not loaded | `constants_water.fxh:79`; `water_ocean.fx:140-143` (heights), `:261-264` (gradients) | add `A16B16G16R16F` to the raw upload path (`RawDds.cs:35-58` has no legacy-format case) then load+bind. **Link file→constant is INFERRED** (unique path string + same setup function; the slot→bind edge was not traced) |
| 6 | `cNoiseTex2` — different noise per channel | **A** | `data/graphics/effects/noise/noise01_0.dds` (16,532 B, 128², 1 mip, BC7_UNORM); engine `noise01.png` → `_0.dds` (`0x14520ab00`) | none | not loaded | `constants.fxh:312` (`register(t7)`, global); `water_ocean.fx:382` (fake clouds), `:716-722` (coast-wave noise `.g`) | loadable today (BC7 2D); bind at a **free** register (t7 is our scene depth) and use `.g` for the coast-wave noise |
| 7 | `cNoiseTex3D` — 3D noise, `.r` | **A** | `data/graphics/effects/noise/noise_3d.dds` (299,721 B, 64³, 7 mips, uncompressed 8 bpp `DDPF_LUMINANCE`) | none | not loaded | `constants.fxh:272`; `water_ocean.fx:272` (animNoise), `:650` (animNoise2) | needs an **R8 volume** upload path: the CPU chain refuses it (`GpuTextureDecode.cs:109-111` "no DX10 header") and `RawDds` is 2D-only |
| 8 | `cPhysicalWavesMap0/1` | **D** | — no file: `RTT_PHYSICAL_WAVES_0/1` (`0x14520df18`, `0x14520de60`) | — | — | `constants.fxh:292-293`; sampled `water_ocean.fx:177,318-319`; produced by `water_physical_waves.fx` (3 compute techniques) | run `tPhysicalWavesSimulation` + `CompressWaterInfo2xBC5`/`BC1`; nothing to read from disk |
| 9 | `cUnderwaterHeightMap` — r height, g chunk mask, b blurred border | **A** | `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` (349,700 B, 512², 10 mips, BC7_UNORM) — declared at `GameProfiles.cs:22` | none (grep: the only `UnderwaterHeightMap` references are the profile and `GameEngineTextureSet`) | **never loaded** — it is not "read for props" either | `constants_water.fxh:75`; `water_ocean.fx:117-125` (`.r` depth correction, `.b` border mask) | loadable today (BC7 2D); its `.b` also replaces the viewer's ad-hoc border test, and `.r` is the shipped depth correction for row 1 |
| 10 | `cReflectionColorMap` | **B** | runtime `RT_REFLECTION_MAP_COLOR` | `ReflectionPass.cs` (target 97-99, SRV 107-118) → heap 30 → t8 (`Terrain.hlsl:1229`) | **bound and sampled** (`WaterReflectionFilter` `Terrain.hlsl:1235-1256`), but: terrain only, 1 mip, no depth crop, no props/sky | `constants_water.fxh:76`; sample `water_ocean.fx:411`; 10-tap filter ported from `water_reflection.fx` (`:24-33`); engine target is ×`settings+0xf0`, 3 mips (`FUN_141ec3b70`) | draw props/models into the reflection (`Dx12Viewer.Props.cs` path), 3 mips, and the crop of row 11 |
| 11 | `cReflectionDepthMap` | **C** | runtime `RT_REFLECTION_MAP_DEPTH` | `ReflectionPass.cs:100-104` creates a `D32_Float` depth and clears it; `WriteSrv` (`:107-118`) exposes **colour only** | created + written by the mirrored terrain, **no SRV, no register, never sampled** | `constants_water.fxh:77`; `water_ocean.fx:407` (`SAMPLEDEPTH(cReflectionDepthMap,…)` for `WATER_COORDINATE_CROPPING`) | add a depth SRV slot and port `:403-425` (crop + planar-vs-wave agreement test) |
| 12 | `cSkyRenderTarget` — 64²×6×3 cube | **D** | — runtime `RTT_SKY_CUBEMAP` | `SkyPass` renders to the scene target (`Dx12Viewer.Frame.cs:570-583`); no cube capture | sky drawn, **never captured or bound** | `constants_scattering.fxh:35`; `water_ocean.fx:366-400` (`reflectionSky`, roughness → mip) | render the sky into a small cube (or reuse the existing sky pass with 6 views) and bind; that is the horizon reflection |
| 13 | `cPropBlurredVisibilityTex` | **D** | — runtime prop-grid blur | none | — | `constants.fxh:278`; `water_ocean.fx:109-111` (`.a` visibility, kills water behind props) | build from the prop grid the viewer already has (`Dx12Viewer.Props.cs`), one blurred `.a` target |
| 14 | `cColorBufferCopy` — scene colour behind the surface | **C** | runtime copy `defaultColorCopy` | the scene colour exists as the MSAA target `_msaaColor`, resolved into `_sceneColor` **after** the water (`Dx12Viewer.Frame.cs:609-610`) | **no copy, no SRV, not bound**; the pass blends with dual-source instead (`WaterPass.cs:90`) | `constants.fxh:301`; `water_ocean.fx:488` (refraction colour), `:686`; caustics luminance `:513` | resolve `_msaaColor` into a copy target before the water draw and bind it — refraction *and* caustics both need it |
| 15 | `cDepthBufferCopy` (control row, **delivered**) | — | runtime `defaultDepthCopy` | `CreateDepthSrv` (`Dx12Viewer.cs:1093-1130`, `R32_Typeless`, MSAA-aware) | bound at `WaterPass.cs:17` (slot 7) → t7 (`Terrain.hlsl:1219`), sampled `:1302`; MSAA declared as `Texture2DMS` at `Dx12Viewer.Pipelines.cs:269-273` | `constants.fxh:302`; `water_ocean.fx:469,478,485` | keep. Reads the live depth target, not a copy: the water draw must not bind a DSV (it does not) |
| 16 | `cWaveHeightsFFT`, `cFFTLargeWavesStaging` | **D** | — FFT intermediates | none | — | `constants_water.fxh:81-82`; `water_ocean.fx:966,971,1019,1033` | last: reproduce `InitWaveHeightMap → UpdateWaveSpectrum → FftCS1/2 → OceanFFTWrapUp` (7 compute techniques) |
| 17 | `cSmallWaveGradientMap`, `cLargeWaveGradientMap`, `cLargeWaveDisplacementMap` | **D** | — FFT outputs (`FFT_GradientsTex0/1`, `FFT_LargeWaveDisplacement%d`; format id `0x1b` = RGBA16F, size `0x200` = 512) | none | — | `constants.fxh:296-298`; gradients `water_ocean.fx:248-249,298-299`; caustics `functions_water.fxh:145`; large displacement `:914-917` | comes with row 16; the **caustics and the wave normals are both gated on these two gradient maps** |
| 18 | `cSmallWaveDisplacementMapXZ` / `_Y` | **A** | `data/graphics/effects/water/waves_small_xz.dds`, `waves_small_y.dds` (12,583,060 B each, **512×512×48 volume**, 1 mip, **BC6H_SF16**); loaded `0x141d169a0`, level suffix `waves_small_xz_%02u.dds` (`0x1451f65e0`) | none | not loaded | `constants.fxh:294-295`; `water_ocean.fx:73-74,870-877` (`float3(uv, cWaveTime)` — a 3D lookup) | needs a **BC6H volume** path with a real depth (`RawDds.TryParse` ignores `dwDepth` and would upload slice 0 as a 2D texture, `RawDds.cs:23-31`), plus `cWaveTime`/`cUVScale` (§4.3) |
| 19 | `<Water>` wave parameters (WaveSize, WaveAmplitude, WaveChoppiness, WindDamping, WindStrength, WaveSeed) | **C** | ambient XML `<Water>` (301/301 islands carry all six) | `AmbientWater.cs:61-77` → `AmbientSettings.cs:57-62,191-196` | parsed, declared to provenance (`TerrainBuilder.Ambient.cs:157-169`) and printed (`Water.cs:86`); **no arithmetic consumes them** | `cbHeightMapInit` `constants_water.fxh:62-70`; the manager→`cbHeightMapInit` copy is traced at `ANNO1800-WATER-CONSTANTS-TRACE.md` §3 (single-method, **INFERRED**) | use them as `cbHeightMapInit`/`cChoppyScale` inputs once §4.3 is confirmed; until then keep them declared, not used |
| 20 | river / lake / coastline Bezier splines | **C for coastlines only** — **superseded 2026-11-13: rivers and lakes are drawn (this row)** | `gamedata.data` placements `BezierPath/Path/BezierCurve` (`p/i/o/w`) + `River`/`Lake`/`CoastLine` child + `WaterColor` | `IslandWater.cs:90-127` (536 river + 6 lake + 369 coastline, 29,150 knots, 0 malformed) | read and counted (`Program.Viewer.cs:342-352`); ~~**no tessellation, no mesh, no pass**~~ — `Water/RiverMesh.cs:36-166` builds the ribbon (two vertices per knot at `p ± (w/2)·perp`), `Dx12Viewer.Frame.cs:625` records `_water.DrawRivers`, and `Water/RiverFlowMap.cs:144-226` builds `cInlandWaterClusterFlowTex` on the CPU; coastlines stay undrawn | `functions_water.fxh:24-33` (`IVF_IS_RIGHT_SHORE/_START/_END`, `IWF_BLEND_AT_*`) prove the engine builds ribbon geometry from knots; the builder's address is not traced (UNKNOWN) | coastlines only: no capture shows one and the lake rule is INFERRED (`WATER-ANIMATION-SPEC` §2.1, printed `water.lake.rule`) |
| 21 | waterfall particle streams (`.rdp`) — **added 2026-11-13** | **delivered on the islands measured** (this audit had no row for them) | `assets.xml` GUID → `effects/water/waterfall_0*.cfg` → the `.rdp` under `effects/particles/water/waterfall/` (20 shipped, 14 named by a `.cfg`) | `Water/WaterfallScene.cs:63-195` (GUID → `.cfg` → `.rdp`), `Water/WaterfallTextures.cs:59-159` (the engine's five baked textures), `Passes/WaterfallPass.cs:92-173`, `Shaders/Waterfall.hlsl:59-147` | uploaded (t0..t4 baked, t5 atlas, t6 per-material `cropUVWH`), bound and **drawn**: one `DrawInstanced(6, ParticleCount)` per emitter (`WaterfallPass.cs:172`) after the water and the transparent props (`Dx12Viewer.Frame.cs:643-646`) | `functions_particle.fxh:594-651` (`FetchPositionData` / `FetchRotationData` / `FetchScaleDataAndMaterialID`), `functions.fxh:298`, `particle.fx:737-784` (the quad), `:842` (crop), `:1126-1132` (`sbParticleAlpha`) | not gated over the population yet: one A/B (3,919 px on `colony01_c_01`, `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):662-667`); soft-particle fade, shadow multiply, night darkening, `ColorBoost` and scattering are omitted (`docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):636-637`) |

**Mapping and tally.** The task's 17 items are rows 1-14 and 16-18, 20 (row 17 covers gradient +
large-wave displacement, row 18 the small-wave volumes). Rows 15 (scene depth) and 19 (wave params) are
controls: one is the only water texture chain that is complete end to end, the other is the "parsed but
unused" case.

- **B (2):** WaterInfos, reflection colour.
- **C (5):** WaterFlow, foam (bound but reading the wrong SRV), reflection depth, scene colour, splines.
- **A (6):** caustics (dead asset), perlin, noise2, noise3D, underwater heightmap, waves_small_xz/_y.
- **D (5):** physical waves 0/1, sky target, prop blurred visibility, FFT wave heights, FFT
  gradients + large-wave displacement.
- **Delivered (1):** scene depth (`cDepthBufferCopy`).

**Tally correction 2026-11-13:** rows 20 and 21 postdate this tally. Rivers/lakes are no longer
"class C — no pass" (row 20 now records the ribbon mesh + flow map, drawn), and the waterfall particle
streams (row 21) are drawn. The C count above is therefore historical; only coastlines remain without a
pass.

---

## 3. Where each one actually disappears

A one-line "last stage" per row, because "not rendered" hides three different failures:

```
WaterInfos       uploaded -> bound -> shader reads .r/.b only              (consumption gap)
WaterFlow        read into WaterGrid -> printed -> nothing                 (no upload)
foam             path declared -> loaded -> uploaded -> bound -> samples the wrong SRV (slot 31 collision)
caustics         file loaded by the engine -> no live shader read          (dead asset)
perlin           loader cannot read D3DFORMAT 113                          (format gap)
noise2           BC7 2D, loadable -> never loaded                          (no loader)
noise3D          volume R8, loader refuses                                 (format gap)
waves_small      BC6H volume, loader refuses and would mis-slice           (format gap)
underwater       BC7 2D, loadable -> never loaded                          (no loader)
reflection col   bound -> terrain only, 1 mip, no crop                     (content gap)
reflection dep   created + written -> no SRV                               (no view)
scene colour     exists as MSAA RT -> resolved only after the water        (ordering)
splines          parsed -> ribbon mesh + flow map, drawn by the ocean pass  (was "no pass", 2026-11-13)
wave params      parsed -> printed -> no consumer                          (no consumer)
FFT / physical   nothing exists until a compute chain runs                 (no simulation)
```

---

## 4. Defects found in the current water chain (do not merge as-is)

### 4.1 `WaterPass.FoamSrvSlot = 31` collides with the terrain bake's level-0 SRV — and loses

```
WaterPass.cs:27            public const int FoamSrvSlot = 31;          // written Dx12Viewer.Terrain.cs:592-595
TerrainBakeTargets.cs:23   public const int AlbedoLevel0SrvSlot = 31; // written TerrainBakeTargets.cs:281
TerrainBakeTargets.cs:24   public const int NormalLevel0SrvSlot = 32;
```

The load order is fixed and unguarded: `Dx12Viewer.cs:933 CreateAlbedoTexture` (uploads foam to slot
31) → `Dx12Viewer.cs:935 CreateBakePool` → `TerrainBakeTargets` ctor → `WriteSrvs` writes a
`Texture2DArray` level-0 view of the baked albedo over the **same** slot. So:

- the water samples the terrain albedo array as `cWaterFoamMap` (an SRV whose dimension does not match
  the `Texture2D<float4>` declaration — with `--debug-device` this should be reported by the debug
  layer; nothing prints today), and
- no log line says so: the only foam line printed is `water cWaterFoamMap <- … 512x512 BC7_UNorm`
  (`Dx12Viewer.Terrain.cs:597`), which is true at the moment it is written and false one call later.

The mechanism is good — a second range in the existing table costs **zero** root dwords
(`WaterPass.cs:216-222`, signature already at `60+1+2+1 = 64`). Fix the slot, not the mechanism:

```
Dx12Viewer.cs:373-375   MaterialMapSlot 34 -> 40        (heap size grows by 6)
water textures at heap 34..39  -> one range, base t41, count 6, table offset 4
                        foam 34, noise2 35, noise3D 36, perlin 37, underwater 38, spare 39
slots 31/32 stay the bake level-0 views
```

The table base is `ReflectionPass.SrvSlot = 30`, so offsets are unsigned and **cannot reach slots
below 30** — that is why the material base has to move rather than reusing 23-26.

### 4.2 The foam path is a typed literal, not the profile's value

`Dx12Viewer.Terrain.cs:578` hardcodes `"data/graphics/effects/water/foam01_0.dds"`. The profile states
the engine's name (`GameEngineTextureSet.WaterFoam = "data/graphics/effects/water/foam01.psd"`,
`GameProfiles.cs:20`) and the viewer already has the `<stem>_0.dds` resolver the other shipped
`.psd`/`.png` slots use (`PropModels.cs:157-166`, `IslandSceneLoader.cs:209`). As written, a mod that
moves the water texture, or a 117 profile, silently gets `NF-WATER-FOAM` instead of a resolved path.
Same class of defect as the `16384`/`Math.Min(512, …)` caps AGENTS.md forbids: a shipped value retyped.

### 4.3 The FFT constants are single-method, and the viewer's omission text is out of date

`Water.cs:91` says `cUVScale`/`cUVOffset`/`cDisplacementScale` "have no recovered store". They do:
`ANNO1800-WATER-CONSTANTS-TRACE.md` §2 recovers them as formulas from `0x141daaf70`
(`cUVScale = 1/(sim[1]·sim[0])` = 0.0625, `cUVOffset` = the literal `0x3a800000` = 0.0009765625,
`cDisplacementScale` = `sim[1]` = 0.00390625, `cWaveTime` = `renderer+0x40`, the frame clock). That
trace is **one method** (decompiled stores, field names matched by position) and says so. Do not upload
them until a live read of `*(0x1462bc748)+0x13c..+0x178` confirms; after confirmation the omission text
must be rewritten, not kept.

### 4.4 Stale comments introduced with the foam edit

`WaterPass.cs:65-70` still describes the signature as "one SRV table at t8 (the reflection)";
`:20-27` now adds `t41` on a slot that is not free. Both need correcting with the change.

---

## 5. Loader gaps that block delivery (fix these before any shader work)

Measured headers (extracted with `RdaConsole read`, parsed from the 128-byte DDS header + DX10
header — `%TEMP%\opencode\watertex\hdrs.py`):

| file | header | viewer can upload today? |
|---|---|---|
| `effects/water/foam01_0.dds` | 349,700 B · 512² · 10 mips · **DX10 BC7_UNORM** | **yes** (`RawDds.cs:47` BC7 → raw blocks, 2D) |
| `effects/water/beach_foam_0.dds` | 1,398,276 B · 1024² · 11 mips · BC7_UNORM | yes |
| `effects/underwater/underwater_heightmap_quarter_0.dds` | 349,700 B · 512² · 10 mips · BC7_UNORM | yes |
| `effects/noise/noise01_0.dds` | 16,532 B · 128² · 1 mip · BC7_UNORM | yes |
| `effects/noise/noise_tex_3_16_0.dds` | 404 B · 16² · 1 mip · BC7_UNORM | yes |
| `effects/water/caustics.dds` | 87,536 B · 256² · 9 mips · **DXT5 (BC3)** | yes (BC3, but no live consumer — row 4) |
| `effects/noise/perlin_noise.dds` | 43,816 B · 64² · 7 mips · **fourCC 0x71 = A16B16G16R16F** | **no** — `RawDds.cs:50-58` has no legacy-format case; `GpuTextureDecode.cs:109-111` demands a DX10 header |
| `effects/noise/noise_3d.dds` | 299,721 B · **64³ volume** · 7 mips · uncompressed 8 bpp luminance | **no** — 2D-only paths; `RawDds` would upload slice 0 |
| `effects/water/waves_small_xz.dds`, `_y.dds` | 12,583,060 B each · **512×512×48 volume** · 1 mip · **DX10 BC6H_SF16** | **no** — BC6H is absent from the decode switch and `RawDds` ignores `dwDepth` |

Nine files listed (ten textures — `waves_small` is two). **Three of them — `perlin_noise.dds`,
`noise_3d.dds`, `waves_small_xz/_y` — need new code in the loader** before any binding can be honest;
the rest upload today with the existing raw-block path. That is the first fix, not the shader.

---

## 6. Anno 117 — differences that change the answer

**Stage-zero blocker: the viewer cannot open an Anno 117 install at all.**
`GameProfiles.All` is `new ReadOnlySingleElementList<GameProfile>(Anno1800)` (`GameProfiles.cs:41`),
`GameId` declares only `Anno1800` (`GameId.cs`), and `GameInstallLocator` is documented and coded as
"Finds the Anno 1800 install". `GameRendererKind.Deferred117` exists (`GameRendererKind.cs:6`) and is
never referenced. So for 117 every water resource is **class A at the outermost stage** — the archives
are never opened. Paths are verified to exist (below) but nothing downstream can run.

| 117 fact (verified) | 1800 counterpart | consequence |
|---|---|---|
| 117 water_ocean.fx samples **12** named textures: `cLocalWaterColorTex`, `cNoiseTex3D`, `cOceanFoamMap`, `cPhysicalWavesMap0/1`, `cPrefilteredSpecularCube`, `cPropBlurredVisibilityTex`, `cReflectionColorMap`, `cTerrainSDF`, `cWaterFoamMap`, `cWaveDy`, `cWaveGradients` | 20 | the deferred scene colour replaces `cColorBufferCopy`; `cTerrainSDF` replaces `cUnderwaterHeightMap` (no `underwater_heightmap*` file exists in the 117 archives — scan by name) |
| `water_ocean.fx` declares **9** techniques, all VS/PS (`PatchInner :1178`, `PatchBoundary :1192`, 4 wireframe, 2 mask, `OceanWetnessMask :1292`) | 12 techniques, 7 compute | 117's ocean surface has no inline FFT chain |
| `PatchInner`/`PatchBoundary` use `sbWaterFFT` (`:1035`) / `sbWaterFFTNoCull` (`:1060`) which **never assign `ZEnable`** → D3D default TRUE | `sbOceanNeutral` sets `ZEnable = FALSE` (`water_ocean.fx:1269`) | our water pass has **no DSV at all** (`WaterPass.cs:95`): a 117 port must keep a depth target bound and write it (plus the stencil cut-out `OCEAN_CUTOUT_STENCIL_REF`) |
| `ocean_simulation.fx`: **8** compute techniques (`InitWaveSpectrum`, `UpdateWaveSpectrumCS`, `OceanWaveGradients`, `OceanWaveHeightsWriteReadback`, `OceanWaveIFFTVertical/Horizontal`, `OceanIDFTRadix2Vertical/Horizontal`) | FFT chain inside `water_ocean.fx` | the simulation moved to its own file; `cWaveDy`/`cWaveGradients` are its outputs |
| `water_reflection.fx`: **1** technique, `tWaterReflection`, `SetComputeShader` (`:70-76`), half-res `srcID = 2*dtID` (`:16`) | pixel pass into `RT_REFLECTION_MAP_TEMP` | the viewer's inline 10-tap filter (`Terrain.hlsl:1235-1256`) has the right arithmetic on the wrong grid (full-res, per water pixel) |
| `water_physical_waves.fx`: 3 compute techniques; `water_inland_water.fx`: 14 techniques (2 compute) | 1800 has the same two files | 117 total water compute techniques = **14** (8+1+3+2) |
| `model_water.fx` (117) is a **deferred model material**: `Deferred`/`Forward` techniques are empty (`:817-825`), the live ones are `Transparent`/`Reflection`/`ScreenSpaceReflect`; reflection comes from `SampleReflectionMap` under `ENABLE_SSR` **or** `ENABLE_RAYTRACED_REFLECTIONS` (`:380-398`) | planar `RT_REFLECTION_MAP_COLOR` + `_DEPTH` | 117 water on models does not read `cReflectionColorMap` at all — binding it would be the wrong mechanism |
| 117 asset root is `data/base/graphics/engine/...`: `water/foam01_0.dds` (5,592,580 B — larger than 1800's 349,700 B), `water/caustics.dds` (87,536 B), `water/waves_small_y.dds` (12,583,060 B), `noise/noise01_0.dds`, `noise/noise_3d.dds`, `noise/perlin_noise_and_gradients.dds` (43,816 B — renamed from 1800's `perlin_noise.dds`) | `data/graphics/effects/...` | a 117 profile needs its own `GamePathTable`, not the 1800 one renamed |

---

## 7. Ranked fix list — delivery before appearance

Rule: never improve a shader whose input never arrives; never bind a texture no shipped line reads.

1. **Loader formats (§5).** `A16B16G16R16F` legacy raw upload; uncompressed 8-bpp volume (R8, 64³,
   mips); BC6H **volume** with a real `dwDepth` check in `RawDds.TryParse`. Without these, 3 of the 8
   shipped water textures cannot be bound at all, and `waves_small_*` would be silently mis-sliced.
   *Proof:* an upload log line per file with format/size/mips/depth, then a frame with the texture
   bound and a `Texture2D`/`Texture3D` fetch that changes pixel values.
2. **WaterInfos `.g` and `.a`** (row 1) + the vertex-side 5-tap depth average (`water_ocean.fx:98-105`)
   and `underwaterHeight` correction (`:117-125`). No new file, no new texture, no new register.
3. **`WaterFlow`** (row 2) — same upload shape as WaterInfos, already read on 301/301 islands. Gates
   coast waves (`.b`), foam direction (`.xy`) and transparency.
4. **Fix the foam binding** (row 3): move it off heap slot 31 (§4.1) and derive the path from
   `EngineTextures.WaterFoam` (§4.2). The chain is otherwise complete — this is the one row where a
   one-line-slot fix turns a silently wrong texture into a correct one, so it goes before any new
   binding.
5. **`cUnderwaterHeightMap` + `cNoiseTex2`** (rows 9, 6) — both BC7 2D, both loadable today, one line
   each in the descriptor table.
6. **`cNoiseTex3D` + `cPerlinNoiseTex`** (rows 7, 5) — after fix 1; they only animate existing terms.
7. **Reflection completion** (rows 10, 11, 12, 13): depth SRV + `WATER_COORDINATE_CROPPING`
   (`:403-425`), props into the reflection pass, 3 mips, sky cube capture. This is where the water
   stops looking like a coloured plane at grazing angles.
8. **Scene-colour copy** (row 14) — resolve `_msaaColor` before the water draw; refraction (`:488`) and
   caustics luminance (`:513`) both require it, so it unblocks row 17's caustics too.
9. **Spline ribbons** (row 20) — 911 paths / 29,150 knots already parsed and validated (0 malformed);
   the largest single piece of shipped water data that produces no pixels.
10. **Physical waves + FFT** (rows 8, 16, 17, 18) — needs a compute pipeline, `cbOceanFFT` constants
    confirmed by live read (§4.3), and displaced patch geometry. Last, and the only part that needs
    new simulation rather than new plumbing.
11. **Caustics** (row 4) — do not bind `caustics.dds`; wait for row 17's gradient maps, then port
    `CalculateWaterCausticIntensity` (`functions_water.fxh:104-167`).
12. **Anno 117** — no row can move until a 117 `GameProfile` exists (path table, FileDB schema,
    archive set, `GameRendererKind.Deferred117`); until then report 117 as unsupported rather than
    "missing water data".

---

## 8. Corrections to the starting claims and to earlier documents

| claim | verdict |
|---|---|
| "the viewer binds 3 of the 20 water textures (t40, t7, t8)" | **confirmed** |
| "`foam01_0.dds`, `caustics.dds`, `perlin_noise.dds`, `noise_3d.dds` are declared in `GameEngineTextureSet`" | **wrong**: it declares `foam01.psd`, `noise_tex_3_16.png`, `noise01.png`, `noise_3d.dds`, `underwater_heightmap_quarter_0.dds` (`GameEngineTextureSet.cs:5-29`, `GameProfiles.cs:20-22`). `caustics.dds` and `perlin_noise.dds` are named by no code at all |
| "`WaterFlow` is parsed but never uploaded" | **confirmed** |
| "`<Water>` wave params are parsed and unused" | **confirmed** (declared to provenance + printed only) |
| "zero of its 11 compute techniques run" | **imprecise**: `water_ocean.fx` has **12** techniques, of which **7** are compute. 0 run. The "11" is the pre-surface *chain* in `WATER-COMPLETENESS.md` §3, which mixes 7 compute and 3 VS/PS passes |
| `WATER-COMPLETENESS.md` §2 row 2: "`cUnderwaterHeightMap` … read for props" | **wrong**: never loaded anywhere in `src/` |
| `WATER-COMPLETENESS.md` §2 row 3: foam = `beach_foam_0.dds` | **wrong**: foam = `foam01.psd`/`foam01_0.dds` (`0x14520d480` → `cWaterFoamMap`); `beach_foam_0.dds` is a different texture |
| `WATER-COMPLETENESS.md` §4: caustics = `caustics.dds` | **wrong for the live path**: the ocean's caustics read `cSmallWaveGradientMap` (`functions_water.fxh:145`); the `cWaterCausticsMap` reads are commented out (`:184-185`) |
| `Water.cs:91` "`cUVScale`/`cUVOffset`/`cDisplacementScale` have no recovered store" | **out of date**: formulas recovered in `ANNO1800-WATER-CONSTANTS-TRACE.md` §2, single-method (§4.2) |
| master index "11 compute techniques / 0 run" | same correction as above |

---

## 9. Unknowns (do not fill these with plausible numbers)

1. **`cPerlinNoiseTex` slot→bind edge.** Path (`0x14520d6b0`) and load (`0x141ec36ff`, manager `+0x98`)
   and the name bind (`0x141d1bfbe`) are each confirmed; the store→load link between the manager slot
   and the bind is **not** traced. One live texture-name dump, or one `stores` pass over the pass setup,
   would close it.
2. **117 equivalent of `cUnderwaterHeightMap`.** `cTerrainSDF` is the deferred replacement; which
   target/bake produces it is not traced here.
3. **`cWaterQuality`** (`constants.fxh:205`) and `cDayNight` producers: still unrecovered (see
   `GameWaterFieldNames.cs:1-27`); the viewer uses the neutral 1 and prints it.
4. **Spline→ribbon builder address.** The vertex flags are proven (`functions_water.fxh:24-33`); the
   engine function that turns `p/i/o/w` into a ribbon was not traced in this audit.
5. **`settings+0xfc` and the LOD clamp** used by the per-patch constants (`ANNO1800-WATER-CONSTANTS-TRACE.md`
   §5 item 3) — needed only for step 10.

---

## 10. How to re-verify (commands actually run)

```powershell
$rda  = "tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
$g18  = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$g117 = "C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana"
& $rda list $g18 "effects/water" --all            # shipped water textures + sizes
& $rda find $g18 "*underwater*"                   # heightmap ladder (quarter/0..4)
& $rda read $g18 "data/graphics/effects/water/foam01_0.dds" out.dds   # then hdrs.py
& $rda list $g117 "engine/water/" --all           # 117 paths under data/base/graphics/engine
python hdrs.py                                    # DDS header dump (format/mips/depth)
tools\annore\ghidra.ps1 refs 0x14520d420 0x14520d480 0x14520d6b0 0x1451f64d0 0x1451f6c80
tools\annore\ghidra.ps1 decomp 0x141ec3510        # water texture setup: path -> slot -> name
tools\annore\ghidra.ps1 disasm 0x141d1bf90 0x141d1c010   # cPerlinNoiseTex name build/bind
```

Population numbers come from `%TEMP%\opencode\water-audit-1800.csv` (301 islands, 2026-11-10 00:19);
they were re-aggregated here, not re-collected. Re-run with
`SequenceCore --water-audit "<game>" <csv>` before quoting them again.

---

## 11. Corrections, 2026-11-13 — the waterfall/particle side is no longer absent

This audit had no row for the waterfall particle streams, and row 20 recorded the splines as reaching no
pass. Both are now wrong, and the correction is dated rather than silent (per `AGENTS.md` §"Decompiling
rules" rule 10, an earlier document is a lead and a superseded claim is kept).

| claim in this document | current truth | evidence | label |
|---|---|---|---|
| row 20: "no tessellation, no mesh, no pass" | rivers and lakes **are** tessellated and drawn; coastlines are not | `Water/RiverMesh.cs:36-166` (ribbon: two vertices per knot at `p ± (w/2)·perp`), `Rendering/Dx12Viewer.Frame.cs:625` (`_water.DrawRivers`), `Water/RiverFlowMap.cs:144-226` (the flow map) | CONFIRMED |
| §3 line `splines … (no pass)` | same as above; the line is corrected in place | as above | CONFIRMED |
| no row for waterfall particles (implicit "absent") | `.rdp` waterfall streams are read, uploaded and drawn: one `DrawInstanced(6, ParticleCount)` per emitter, after the water and the transparent props | `Water/WaterfallScene.cs:63-195`, `Water/WaterfallTextures.cs:59-159`, `Passes/WaterfallPass.cs:92-173`, `Shaders/Waterfall.hlsl:59-147`, `Rendering/Dx12Viewer.Frame.cs:643-646`; frame A/B 3,919 px with `ISLAND_NO_WATERFALLS=1` (`docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):662-667`) | CONFIRMED |
| — (new) still absent in the waterfall draw | soft-particle depth fade, shadow-map multiply, night darkening, `ColorBoost`, scattering; the `waterfall_01.rdm` **mesh** has no pass | `docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS):636-637` (port-plan items 13-14 both `O`); `Shaders/Waterfall.hlsl` samples t0-t6 but not t4 and reads none of those terms | CONFIRMED |

The particle draw does **not** change any row of §2: the water surface's own inputs are untouched. What it
changes is the paragraph in `docs/anno1800/rendering/RENDERING-DELIVERY-STATUS-2026-11-12.md` that read the
831 particle paths as having "no consumer at all" — true for the non-waterfall families, false for the
waterfall ones. Cross-reference: `docs/audit/DOC-CORRECTIONS-2026-11-13B.md`.
