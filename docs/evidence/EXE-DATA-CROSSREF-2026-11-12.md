# Exe ↔ game data cross-reference (water and graphics settings)

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Sources, in the order they are trusted: the shipped data (`maindata`: ambient
`<Water>` blocks, `rd3d.data` grids, object properties, `engine.ini`, `enginesettings/default.xml`),
the exe's decompiled producers (`ghidra.ps1`, address + instruction), the GPU captures
(`work/captures`, `cbWater`/`cbOceanFFT` values), and only then the viewer's code.

A value is **confirmed** only when the exe and the data agree. A value present in only one of them is
listed as an omission, never substituted.

## 1. Water: the ambient `<Water>` block

Every island resolves `gamedata.data` → `SessionSettings/GlobalAmbientName` →
`data/config/engine/ambientsettings/local/<name>.xml` (301/301 islands, 8 documents).

| value | data (field) | exe producer | viewer |
|---|---|---|---|
| deep / shallow colour | `<WaterColorDeep>` / `<WaterColorShallow>` (r,g,b in `<x><y><z>`) | `0x141daaf70` `141dab15d/141dab165/141dab16b` MOVSS `[RDI+0x68/6c/70]` = `pow(manager+0x164.., 2.2)`; `141dab1b9`/`141dab1be` for shallow | read, `pow(x,2.2)`, confirmed against capture (delta 0.0042) |
| ViewDepth | `<ViewDepth>` | `manager+0x154` (filled from the doc) | read → `waterParams.x`, `:454` |
| LightDepth | `<LightDepth>` | `manager+0x…` (doc field) | read → `waterMedia.z` |
| Absorption | `<Absorption>` | doc field | read → `waterMedia.y` |
| wave size | `<WaveSize>` | `cWaveWindSpeed` (sim `+0x50`) | read → wind speed (800/850 measured) |
| wave amplitude | `<WaveAmplitude>` | `cWaveAmplitude` = `× 1e-08` (`DAT_14550d410`, `0x14550d410` = `0x322bcc77`) | read → 2.5e-9 / 5e-9 (logs) |
| wind damping | `<WindDamping>` | `cWaveWindDamping` (sim `+0x54`) | read (0.3/0.5) |
| wave seed | `<WaveSeed>` | `cWaveSeed` = `× 10` (sim `+0x5c`, 13 → 130) | read → ×10 |
| choppiness | `<WaveChoppiness>` | `cChoppyScale` (sim preset) | read (1.4/1.6) |
| wind direction | **not in data** | `cbPerFrame+0xf8` from live weather `[+0x2c,+0x30]` | **omission** — labelled +x unit vector |
| water quality | **not in data** (gameplay pollution) | `cWaterQuality` (cbPerFrame) | fixed 1 (clean), printed |

All nine data-backed fields are read and the applied values match the exe producers. The two that are
not in any file are printed as omissions.

## 2. Water: the FFT constants

| constant | exe / capture | data | viewer value |
|---|---|---|---|
| `cOceanPatchLength` | literal `0x45800000` = 4096 | — | 4096 |
| `cWaveMinSize` | `0x447a0000` = 1000 | — | 1000 |
| `cUVScale` | capture 0.0625 | — | 0.0625 |
| `cUVOffset` | literal `0x3a800000` = 1/1024 at `0x141dab2f2` | — | 1/1024 |
| `cDisplacementScale` | capture 0.0039062 | — | 0.0039062 |
| `cTexelLengthX2` | `141dab2c1..` = 4096/256 = 16 | — | 16 |
| `cGridLen` | `512/patch` = 0.125 | — | 0.125 |
| `cChoppyScale` | capture 1.4 | `<WaveChoppiness>` | doc value |
| perlin amp/octave/gradient/size | `141dab340..141dab37b` = 35/39/46, 0.45/0.23/1.09, 2.0/2.2/2.6, 2.6 | — | same |
| `cWaveTime` | clock update at `0x141daa5da..0x141daa5ef`: `this+0x40 += dt/1000 × 0.1` (this address range is inside the code at `0x141daa5b0` = water-renderer vtable slot 9, which has **no `.pdata` record** — see `docs/audit/CORRECTIONS-2026-11-13.md` §4) | — | `SceneSeconds × 0.1` |
| radix table | `FUN_141d14ae0` `0x141d14c25..0x141d14cd5` | — | code table, identification UNKNOWN (printed) |

These are exe-only (engine literals or live state); no data field exists, which is why they are cited
to the instruction and printed with their evidence.

## 3. Water: the per-island grids and object properties

| value | data | exe | viewer |
|---|---|---|---|
| `WaterInfos` | `rd3d.data`, 1 cell / 2 WS, 4 B: r depth, g coast waves, b beach/cliff, a static foam (`functions_water.fxh:45-52`) | `0x141d19000` copies the 4 B cell for cell (`141d191ae MOV [RCX+RDX*4],EAX`) | read + bound as `cWaterInfoMap` (t40) |
| `WaterFlow` | same grid: .rg flow dir, .b coast distance | `functions_water.fxh:56-63` | read + bound (t44) |
| depth byte meaning | high = deep (301-island correlation, AUDIT-WATER-INFO) | `:454 viewDepthRange = ViewDepth·(1−0.85 r)` | used as shipped (no inversion) |
| river/lake colour | object `<WaterColor>` (515/521 rivers, 17 distinct) | `cInlandWaterColor` = bytes/255, no sRGB decode (capture `0.0706,0.6039,0.6980` = `0x12,0x9a,0xb2`) | read + used as linear |
| river turbidity | object `<Turbidity>` (**258/521**; 0.5 on 160) | `cInlandWaterTurbidity` (capture 0.5) | **now read** (`WaterSpline.Turbidity`); 263 rivers absent → null, printed |
| render flags / order | `<RenderFlags>` (306), `<RenderOrder>` (350) | `cInlandWaterFlags` (captured 0/1/3) | **now read** (`WaterSpline.RenderFlags/RenderOrder`); mapping to the flag values unproven |
| river ribbon | spline `p ± w/2·perp`, `y = p.y`, `u0` flow speed | captured vertex layout (<=0.39 mm) | implemented |
| cluster flow map | built from the strips | `water_cluster_flow.fx`; `MAX_RIVER_FLOW_SPEED = 8.0` (`0x145207e0c`) | **missing** |

## 4. Graphics settings: engine.ini ↔ exe ↔ viewer

`engine.ini` `UltraHigh`: `Water 2, Lighting 3, Shadow 4, Terrain 2, Texture 2, Anti-Aliasing 1,
SMAA 1, Shader 2, PostEffects 1, VSYNC 1, Object 4, ViewDistance 4, FSRUpscaling 0, Feedback 4`.

The exe's preset applier (`0x141c35770`/`0x141c358fb`, 13 slots `+0x4c..+0x7c`) reads and clamps each
row. The viewer applies six (ViewDistance, Texture, Terrain, AntiAliasing, Shader, VSync) and not the
other seven (Water, Lighting, Shadow, Object, PostEffects, FSR, Feedback). Per-row applier addresses
and proving instructions are in `docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md`.

Resolution: `CDevice3D12::Reset 0x141d44ef0` → `SetupSwapChain 0x141d461d0` re-creates size and frame
buffers; **no tier is re-read** (145 settings-singleton sites image-wide, none in the device module
except the `Present` sync interval). The engine's pixel cull uses a fixed `540.0` (`0x141c90fbe` /
`0x141d147d2` `MULSS`), i.e. it is resolution-independent; the viewer's `height/2` substitution is a
deviation and is printed.

## 5. What this cross-reference changes

- `Turbidity`, `RenderFlags`, `RenderOrder` are now read from the river object (data side) so the
  `psRiver` terms can use them; absent values stay `null` and are reported.
- No water value in the viewer is a typed-in number without either a data field or an instruction
  behind it; the two that are in neither (`cWindDirection`, `cWaterQuality`) are printed.
- The remaining real gaps are resources/effects, not constants: the FFT maps currently read zero,
  physical waves, the river flow map, planar reflection, caustics, fake clouds, waterfalls.
