# Data — the shipped water: regions, grids, assets, constants, the capture ranges, the delivery chain

Game: 1800        Topic: water/data
Status: current
Sources: exe, captures, shipped files
Last verified: 2026-11-14
Supersedes: `anno1800/engine/ANNO1800-WATER-CONSTANTS-TRACE.md`,
`anno1800/engine/WATER-COMPLETENESS.md`, `anno1800/engine/WATER-CROSS-REFERENCE.md`,
`anno1800/water/WATER-ASSETS-2026-11-11.md`, `audit/CAPTURE-WATER-EVIDENCE.md`,
`audit/DELIVERY-WATER-2026-11-10.md`, the profile/asset parts of
`anno1800/water/WATER-POPULATION-2026-11-11.md`, and `anno1800/water/ENGINE-WATER-MISSING-PRODUCERS.md`

Scope: what ships, how it is read, what the GPU actually receives, and where the viewer's chain stops.
The per-feature rendering maths is `OCEAN.md` / `INLAND.md` / `EFFECTS.md`; this document is the data
and evidence layer they cite.

---

## 0. Corrections this document carries

| # | corrected statement | winning evidence | label |
|---:|---|---|---|
| D1 | "WaterInfos is a 64×64 grid uploaded with `cWaterInfoCoord = 1/GridWorldX`" | the island grid is world/2 per cell; the GPU map is **session-wide at 2 m** and `cWaterInfoCoord = 1/session size` | CONFIRMED (capture 9/9 + exe) |
| D2 | "the int16 → 4-channel conversion is unknown" | a **byte reinterpretation**: b0 depth, b1 coast, b2 beach/cliff, b3 static foam; `-1 0` = `(255,255,0,0)`; 147,426/147,456 cells byte-identical | CONFIRMED |
| D3 | "`cWaterFoamMap` = `beach_foam_0.dds` / `foam_0.dds`" | `foam01_0.dds`, BC7 512², 10 mips (engine path `foam01.psd`) | CONFIRMED (capture + exe) |
| D4 | "the water colours are the raw XML triple" | the GPU gets `pow(x, 2.2)`; a raw upload is off by up to 0.171 | CONFIRMED (capture + instruction) |
| D5 | "`cOceanPatchLength = WaveSize`, `WindStrength → cWaveWindSpeed`" | `cOceanPatchLength = 4096` constant; `cWaveWindSpeed = WaveSize`; `WindStrength` → `cbPerFrame.cWindStrength`, unread by the water shaders | CONFIRMED (H0 fit) |
| D6 | "11 compute techniques, 0 run; 3 of 20 textures bound" | `water_ocean.fx` has **12** techniques, **7** compute; by 2026-11-13 the FFT maps, both shipped volumes, `WaterInfos`, the planar reflection and the surf maps are bound — §7 has the current per-row state | CONFIRMED (source + capture) |
| D7 | "`cbOceanFFT` is 0x48 bytes, `cbOceanFFTPerCall` 0x9c" | field bytes, not blocks: **80 B** and **160 B**; `cWaterInfoDebugMode` is at +68 and missing from `OceanFftConstants` | CONFIRMED (RDEF) |
| D8 | "`cScreenReflectResFactor 0.5` → half-res reflection map" | the planar map is full res; 0.5 sizes the SSR chain (1920×1080 targets 417-422) | CONFIRMED (15 captures) |
| D9 | "the wave clock carries a constant ≈2.3 s offset from `cTimer`" | the offset is 2.27…3.10 s over nine frames — two independent accumulators, not one scaled from the other | CONFIRMED (capture) |
| D10 | "`caustics.dds` / `perlin_noise.dds` are declared in `GameEngineTextureSet`" | it declares `foam01.psd`, `noise_tex_3_16.png`, `noise01.png`, `noise_3d.dds`, `underwater_heightmap_quarter_0.dds`; `caustics.dds` and `perlin_noise.dds` are named by no code (the exe loads both) | CONFIRMED (source) |
| D11 | "`cUnderwaterHeightMap` is read for props" | never loaded anywhere in `src/` (the profile declares the path) | CONFIRMED (grep) |

---

## 1. Per-region water: 9 regions, 8 documents, 5 profiles

The ocean's colour is **not** an island property. There is no per-island ocean colour anywhere in the
installation. The selection path is data only:

```
<bundle>|gamedata.data
  -> GameSessionManager/SessionSettings/GlobalAmbientName
  -> data/config/engine/ambientsettings/local/<name>.xml
  -> <Water><WaterColorDeep> / <WaterColorShallow> / <ViewDepth>
```

All **301/301** islands resolve a name, a path and a deep colour (0 missing). The 301 islands share
**8 documents**, which fall into **5 distinct water profiles**:

| document | islands | `WaterColorDeep` (sRGB, as shipped) | upload (`pow(x,2.2)`) | `WaterColorShallow` | `ViewDepth` |
|---|---:|---|---|---|---:|
| `Moderate_01` | 88 | 0.054902 0.160784 0.270588 | 0.002 0.018 0.056 | 0.000 0.770 0.820 | 12.0 |
| `south_america_caribic_01` | 123 | 0.078431 0.227451 0.396078 | 0.004 0.038 0.130 | 0.186 0.875 0.930 | 27.9 |
| `Colony_02` | 35 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.629 0.912 0.901 | 17.1 |
| `DLC03_01` | 32 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Moderate_01_warm` | 16 | 0.086965 0.246400 0.420329 | 0.005 0.046 0.149 | 0.000 0.871 0.918 | 12.0 |
| `Colony_02_scenario02` | 5 | 0.032988 0.164941 0.200678 | 0.001 0.019 0.029 | 0.518 0.918 0.808 | 17.1 |
| `DLC03_02` | 1 | 0.090196 0.156863 0.223529 | 0.005 0.017 0.037 | 0.580 0.980 1.000 | 6.2 |
| `Colony_02_new_sb_horizon_bright` | 1 | 0.050980 0.258824 0.274510 | 0.002 0.049 0.055 | 0.671 0.973 0.961 | 22.7 |

The **five profiles** are `Moderate_01`, `south_america_caribic_01`, `Colony_02`,
`DLC03_01`/`DLC03_02` (identical colours and depth), and `Moderate_01_warm`;
`Colony_02_scenario02` and `Colony_02_new_sb_horizon_bright` are variants of `Colony_02`
(same deep colour, different shallow/depth).

The decode is not a guess: `cbWater.cWaterColorDeep = 0.000550 0.018972 0.029208` in a `Colony_02`
session, which is `sRGB→linear(document)` to **0.0042**, while the raw document is off by **0.171**
(`WATER-POPULATION` §3.1). `WaterSettings.Load` applies exactly that (`0x141dab15d`) and prints which
document and which colour it used on every run. **So 88 Old World islands are supposed to have the same
ocean colour** — that is the data; the per-island difference in the game is the shelf, the inland water
bodies and the time of day, not the deep colour.

### 1.1 Per region, by document

| region | islands | ambient document(s) | deep colour | shallow colour | `ViewDepth` | wave size / amplitude / choppiness |
|---|---|---|---|---|---|---|
| `data` | 137 | `Moderate_01`, `south_america_caribic_01` | `0.0549 0.1608 0.2706` / `0.0784 0.2275 0.3961` | `0 0.77 0.82` / `0.186 0.8753 0.93` | 12 / 27.9 | 800 / 0.25 / 1.6 |
| `dlc01` | 18 | `Moderate_01`, `Moderate_01_warm` | `0.0549 0.1608 0.2706` / `0.0870 0.2464 0.4203` | `0 0.77 0.82` / `0 0.8706 0.9176` | 12 | 800 / 0.25 / 1.6 |
| `dlc03` | 33 | `DLC03_01`, `DLC03_02` | `0.0902 0.1569 0.2235` | `0.58 0.98 1` | **6.2** | **380 / 0.63 / 0.49** |
| `dlc06` | 27 | `Colony_02`, `Colony_02_new_sb_horizon_bright` | `0.0330 0.1649 0.2007` / `0.0510 0.2588 0.2745` | `0.6290 0.9123 0.9012` / `0.6706 0.9725 0.9608` | 17.1 / 22.7 | 850 / 0.5 / 1.4 |
| `dlc12` | 18 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | **27.9** | 850 / 0.5 / 1.4 |
| `eoy21` | 12 | `south_america_caribic_01` | same | same | 27.9 | same |
| `scenario02` | 14 | `Colony_02`, `Colony_02_scenario02` | `0.0330 0.1649 0.2007` | `0.5176 0.9176 0.8078` / `0.6290 0.9123 0.9012` | 17.1 | 850 / 0.5 / 1.4 |
| `scenario03` | 37 | `Moderate_01`, `south_america_caribic_01` | both above | both above | 12 / 27.9 | 800-850 / 0.25-0.5 |
| `scenario04` | 5 | `south_america_caribic_01` | `0.0784 0.2275 0.3961` | `0.186 0.8753 0.93` | 27.9 | 850 / 0.5 / 1.4 |

Region is the path segment before `sessions` — the same rule `IslandGeometryAudit` uses, so the two
audits agree on names. Colours here are printed to 4 decimals for width; the CSV keeps the document's
own text (e.g. `0 0.77 0.82`) and it is the CSV that is authoritative. Per-distinct-value detail is
`data\water-regions-1800.csv`; per-island values are `data\water-islands-1800.csv`.

### 1.2 The per-document value tables (audit tallies)

Deep colour → island count: `0.078431 0.227451 0.396078` 123; `0.054902 0.160784 0.270588` 88;
`0.032988 0.164941 0.200678` 40; `0.090196 0.156863 0.223529` 33; `0.086965 0.2464 0.420329` 16;
`0.05098 0.258824 0.27451` 1.
Shallow colour → island count: `0.186 0.875294 0.93` 123; `0 0.77 0.82` 88; `0.629012 0.912251
0.901215` 35; `0.58 0.98 1` 33; `0 0.870588 0.917647` 16; `0.517647 0.917647 0.807843` 5;
`0.670588 0.972549 0.960784` 1.
`ViewDepth` → island count: `27.9` 123; `12` 104; `17.1` 40; `6.2` 33; `22.7` 1.
`GlobalAmbientName`, the document, `WaterColorDeep`, `WaterColorShallow` and `ViewDepth` are present on
**301/301** islands; `WaterInfos`, `WaterFlow`, `WorldManager/Water` and `WorldManager/RiverGrid` on
**301/301**.

### 1.3 Which profile a capture belongs to — by colour, not by metadata

The runtime colour identifies the region with no session metadata:

| capture | `cbWater` deep / shallow | matches | residual |
|---|---|---|---|
| `anno1800_frame12456` | `0.000550 0.018972 0.029208` / `0.360620 0.817056 0.795468` | `Colony_02` (dlc06 / scenario02) | 0.0042 deep, 0.0072 shallow |
| `anno1800_frame100367`, `125265`, `136537`, `155420`, `day_frame14099` | `0.0036972 0.0384727 0.1303519` / `0.0247132 0.7459998 0.8524374` | `south_america_caribic_01` | 0.0038 deep, 0.0066 shallow (next candidate `Moderate_01_warm` is 4.5× further) |
| `m01_frame18345`, `21198`, `41884` | `0.0016869 0.0179364 0.056374` / `0.0 0.5731596 0.638779` | `Moderate_01` | consistent with the document |

`data\compare-water-captures.py` runs that comparison for any `<capture>.water.jsonl`. Five of the
eight shipped profiles are **not** observed in any capture: `DLC03_01`/`DLC03_02` (6.2),
`Moderate_01_warm`, `Colony_02_scenario02`, `Colony_02_new_sb_horizon_bright` (22.7) — uncaptured, not
nonexistent.

---

## 2. `WaterInfos` / `WaterFlow`: layout, conversion, and the session map

### 2.1 The island-side document

`rd3d.data` carries `WaterInfos/{width,height,map}` and `WaterFlow/{width,height,map}`, schema'd at
`src\IslandEditor.Formats\IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:76-81`. Each cell
is **4 bytes**; `width == height == terrainGrid / 2`, measured from the shipped data, i.e. **2 world
units per cell** at every world size. A payload of `-1 0` over open water is the document's own
representation (`APPDATA-FINDINGS.md:65,74-75`).

Population (2026-11-10 run, 301 islands, 0 failed): `WaterInfos` 4 B/cell on all 301, sizes
32/64/96/128/160/192/384 squared, 8,640,395 non-zero bytes; `WaterFlow` 4 B/cell on all 301, the same
square as `WaterInfos` on all 301, 12,450,749 non-zero bytes. So **nothing in the island-side chain is
missing data** — everything missing is delivery or consumption.

### 2.2 What the GPU gets — a byte reinterpretation, not a conversion

The 2026-11-14 capture re-measurement settled it: each cell's 4 bytes are **RGBA8, unchanged**.

| channel | meaning | example: `-1 0` over open sea |
|---|---|---|
| b0 (`r`) | depth (distance to the seabed) / wave-height (small-vs-large wave-set choice) | 255 |
| b1 (`g`) | coast waves | 255 |
| b2 (`b`) | beach vs cliffs | 0 |
| b3 (`a`) | static foam | 0 |

`WaterFlow`: **b0/b1 = flow direction biased by 127, b2 = `min(255, 6d²)`, b3 = 0**. Evidence: 100367
texture 178037 against `colony01_c_01`'s `WaterInfos` — the island block is byte-identical in the GPU
map on **147,426 of 147,456 cells** — plus a 300-island corpus decode. The old corpus scan found no
*builder* because there is none: the bytes are copied/placed as they are. "Water — the blocky patches"
in `SEQUENCE-FIRST.md` is this 2 m cell, not a bug.

### 2.3 The session map the shader samples

| fact | value | evidence |
|---|---|---|
| dims | `*(terrain+8)/2` × `*(terrain+0xc)/2` — 1184×1184 for a 2368 WS session | `0x141d18d70`, `MOV EAX,[RDX+8]`/`SAR EAX,1` at `0x141d18dab-0x141d18db1` |
| format | `R8G8B8A8_UNorm` (format id 6 → DXGI 28), single mip | `0x141d193b0`, `MOV dword [RSP+0x58],0x6` at `0x141d19444`, `MemcpyBytes` at `0x141d1956d` |
| fill, water infos | `0x0000ffff` = bytes `FF FF 00 00` = **(1,1,0,0)** | `MOV dword [RBP+0x30],0xffff` at `0x141d18dd4`; fill `CALL 0x141d7e7b0` at `0x141d18e2e` (`vector<uint32>::assign(n,value)`) |
| fill, flow | `0x00ff7f7f` = bytes `7F 7F FF 00` = **(127/255, 127/255, 1, 0)** | `MOV dword [RBP+0x30],0xff7f7f` at `0x141d18ed3`; call at `0x141d18f29` |
| island composite | per cell, `world = (i+0.5)·m00 + m01·(j+0.5) + t`, `cell = floor(world)/2`, gated by a 1-bit-per-cell layer mask | `0x141d19000`, `CVTTSS2SI` at `0x141d19171`, `SAR EAX,0x1` at `0x141d1917d`; gate `CALL 0x141dd9610`/`TEST AL,AL`/`JZ` at `0x141d19126-0x141d1912d` |
| the mask predicate | `+0x2a0` width, `+0x2a4` height, `+0x2a8` row stride in dwords, `+0x2b0` bits; `BT`/`SETC`; `1` when a dim is 0 | `0x141dd9610` |
| texture name | `SessionWater m_pWaterInfoTex` | string `0x1451f6610`, referenced at `0x141d19463` |
| creation path | grid created/filled with session water, before islands composite | `0x141dbe800` → `0x141d18d70` (`0x141dbe9db`); callers `0x141c63848`, `0x141c63e76`; composite `0x141dbe330` → `0x141d19000` (`0x141dbe4dc`), also `0x141c65aad` |
| the scale the shader gets | `cWaterInfoCoord = 1/session size` — `1/2048` or `1/2368`, **exactly `1/cbPerFrame.cTerrainSize.zw` in 9/9 frames** | `CAPTURE-WATER-EVIDENCE.md` §3.1 |

`cWaterInfoCoord` is computed in `0x141daaf70` (`141dab091/141dab0a1 DIVSS` = `1/(w,h)` of the grid
object, stored `141dab142 [RDI+0x88]`, `141dab14f [RDI+0x8c]`) — so it is the reciprocal of the grid's
dims, which the capture confirms are the session's. Consequence for a port: the correct per-cell rule is
"island data where the layer mask says so, `(1,1,0,0)` everywhere else"; a footprint rectangle is a
stand-in, and the missing operation on the sampler side is the bilinear filter (`OCEAN.md` §8.2).

### 2.4 The messages that write it

The render-message name table at `0x1451f0d10` (8-byte `char*`) indexes the same opcodes as the
dispatch table `0x141c53648`:

| opcode | name |
|---|---|
| `0x81` | `SESSION_CREATE_TERRAIN` |
| `0xa0` | `WATER_INFO_UPDATE` |
| `0xa1` | `WATER_CHUNKS_UPDATE` |
| `0xa2` | `WATER_SET_DESC_FFT` |
| `0xa3` | `WATER_SET_WATER_INFO_DEBUG_MODE` |
| `0xa4` | `INLANDWATER_CREATE` |
| `0xa5` | `INLANDWATER_UPDATE` |
| `0xa6` | `INLANDWATER_DELETE` |
| `0xa7` | `INLANDWATER_SET_HEIGHT_OFFSET` |

Three independent anchors agree (`0x81` = create-terrain, the contiguous `0xa0-0xa7` water block, and
the computed jump-table entry). `WATER_INFO_UPDATE` (`0x141c4d0bd` → `0x141c65a10` → `0x141d19000`)
copies each 4-byte cell unchanged (`141d191a3`/`141d191ae`) at `(x >> 1, z >> 1)` and `0x141d193b0`
creates one mip of format id 6 — which is exactly "there is no conversion". The FFT presets travel on
`WATER_SET_DESC_FFT` (162) → `OceanSim_SetDescFFT 0x141c65b50` inside
`RenderEntityExecuteCommand 0x141c46150`.

---

## 3. Every water asset in the install

A name sweep of the whole archive index for 13 water keywords (`water, ocean, wave, foam, shore,
waterfall, river, lake, splash, caustic, ripple, fft, reflection`) returns **44,392 distinct paths**.
Partitioned:

| group | files | bytes |
|---|---:|---:|
| water shaders | **13** (10 `.fx` + 3 `.fxh`) | 271,873 |
| water effect documents (`.cfg`/`.rdp`/`.bfg`/`.ifo`) | **184** | — |
| water textures (`.dds`) | **286** | 134,564,607 |
| water effect meshes (`.rdm`) | **22** | 41,740 |
| island data matched only because the island is named `…_river_01` | **41,276** (`.a7m`, `.ctt`, `rd3d.data`) | — |

The 13 shaders, with sizes: `data/shaders/fx/model_planet_water.fx` 25,716 ·
`model_water.fx` 27,826 · `underwater.fx` 8,408 · `underwater_builder.fx` 15,477 ·
`water_cluster_flow.fx` 10,439 · `water_effects.fx` 33,491 · `water_inland_water.fx` 55,548 ·
`water_ocean.fx` 57,960 · `water_physical_waves.fx` 13,423 · `water_reflection.fx` 3,609 ·
`functions_water.fxh` 16,693 · `constants_water.fxh` 2,775 · `constants_inland_water.fxh` 1,508.
Plus `sky.fx` and `particle.fx` (`0x1451eb420`, 9728×256 BC7 filmstrip chain), which the water consumes
without being water-named.

The 286 textures include `caustics`, `coast_waves`, `foam`, `foam01`, `foam_noise`, `foam_ramp`,
`noise`, `ripples`, `water_animated`, `water_plane_0{1,2}_norm`, `waves_001/002/003`,
`waves_small_xz`/`waves_small_y` (12.6 MB each), `algae`, `duckweed`, `beach_foam`,
`particles_foam`, `particles_spray`, `still_water_flowmap`, and the underwater heightmap/tint chain.
The 22 meshes are `fallin_water_plane`, `waterfall_01`, `waterfall_foam_01`, `prop_water_decal`,
`water_decal_01/02` and the like.

Those files are also **on disk**, extracted with `SequenceCore --extract`:
`anno-editor-trunk\work\water-assets\` — **505 files, 143,080,819 bytes, 0 failures**. The one-row-per-
file listing with sizes is `docs/anno1800/water/data/water-assets-1800.csv`, generated by
`data\manifest-water-assets.py`; the per-family tables are `WATER-ASSETS-2026-11-11.md`, which stays as
a listing file.

### 3.1 Loader status per shipped water input

Measured from the 128-byte DDS header + DX10 header:

| file | header | viewer can upload it? |
|---|---|---|
| `effects/water/foam01_0.dds` | 349,700 B · 512² · 10 mips · **DX10 BC7_UNORM** | **yes** |
| `effects/water/beach_foam_0.dds` | 1,398,276 B · 1024² · 11 mips · BC7_UNORM | yes (a different texture — not `cWaterFoamMap`) |
| `effects/underwater/underwater_heightmap_quarter_0.dds` | 349,700 B · 512² · 10 mips · BC7_UNORM | yes |
| `effects/noise/noise01_0.dds` | 16,532 B · 128² · 1 mip · BC7_UNORM | yes |
| `effects/noise/noise_tex_3_16_0.dds` | 404 B · 16² · 1 mip · BC7_UNORM | yes |
| `effects/water/caustics.dds` | 87,536 B · 256² · 9 mips · **DXT5 (BC3)** | yes — but **no live consumer** (`OCEAN.md` §0.1 C15) |
| `effects/noise/perlin_noise.dds` | 43,816 B · 64² · 7 mips · **fourCC 0x71 = A16B16G16R16F** | **no** at the time of that audit — `RawDds.cs:50-58` had no legacy-format case and `GpuTextureDecode.cs:109-111` demanded a DX10 header. Closed later in the same day's work: `RawDds` now carries `dwDepth` and the legacy formats, and `ReportWaterInputs` prints `cPerlinNoiseTex R16G16B16A16_Float 64x64 7 level(s) 43,816 B reader accepts` |
| `effects/noise/noise_3d.dds` | 299,721 B · **64³ volume** · 7 mips · uncompressed 8 bpp luminance | same: now `R8_UNorm 64x64x64 7 level(s) 299,721 B reader accepts` via `UploadRawDdsVolume` |
| `effects/water/waves_small_xz.dds`, `_y.dds` | 12,583,060 B each · **512×512×48 volume** · 1 mip · **DX10 BC6H_SF16** | same: `BC6H_Sf16 512x512x48 1 level(s) 12,583,060 B reader accepts`, structural check 512²/16·16·48 = 12,582,912 + 148 header. **UNVERIFIED (2026-11-14):** BC block formats are not a legal D3D texture format for a `Texture3D`; the format the device actually accepts must be confirmed with `--debug-device` (the layout check is header arithmetic, not a device creation) |

The structural check is the acceptance rule: for every level of every slice the implied byte count equals
the payload exactly (BC7 349,572; BC6H 12,582,912 + 148; R8 64³+32³+…+1³ = 299,593 + 128; perlin
8 B/texel over 7 levels = 43,688 + 128). The run prints `shipped inputs: 5/5 parse and match the layout
the header implies`. **A decode is finished only when the output is structurally validated** — a file
existing is not a decode.

---

## 4. Waterfall data inventory

| fact | count | how |
|---|---|---|
| `.cfg` files in the install | **7,927** | read every one for the token `waterfall` |
| `.cfg` whose **file name** carries `waterfall` | **6** | the effect objects themselves |
| `.cfg` that mention `waterfall` in their text | **78** | 6 named + 72 others |
| …of those, that name a waterfall **particle document** | **51** | 27 mention the word without playing one |
| `.rdp` files whose **name** carries `waterfall` | **20** | 2,909,114 B, 2,349 particles, 179,348 ticks |
| …named by at least one shipped `.cfg` | **14** | the audit's 182 emitter rows |
| …named by no `.cfg` | **6** | `waterfall_bottom_flow`, `waterfall_falling_white_middle`, `waterfall_falling_white_top`, `waterfall/hit_bottom`, `waterfall/hit_bottom_02`, `waterfall_middle_spray` |
| islands in the install | **301** | |
| islands that place a waterfall asset | **100** | `assets.xml` GUID → `.cfg`, then the island's `gamedata.data` |
| waterfall placements | **3,113** | (`WATER-AUDIT` counts 3,113 visual + 1,652 sound-only = 4,765 objects) |
| particle streams those placements play | **8,749** | placements × the emitters of the selected config |

The six effect configs, with their baked bounding box and emitter counts:

| config | bytes | Center | Extent | Radius | emitters | distinct `.rdp` |
|---|---:|---|---|---|---:|---:|
| `effects/water/waterfall_01.cfg` | 6,600 | 0.563978, 2.46506, −0.029898 | 1.562978, 6.028492, 1.693699 | 6.454009 | 5 | 3 |
| `effects/water/waterfall_01_bttm.cfg` | 3,883 | 1.652084, 2.380954, 0.031942 | 3.960287, 3.516716, 2.896043 | 6.036408 | 3 | 3 |
| `effects/water/waterfall_02_bttm.cfg` | 1,660 | same as `_01_bttm` | same as `_01_bttm` | 6.036408 | 1 | 1 |
| `effects/water/waterfall_03_bttm.cfg` | 2,809 | 0.120008, 0.089856, 0.008326 | 0.864153, 0.568848, 1.222642 | 1.601625 | 2 | 2 |
| `dlc06/graphics/effects/water/waterfall_01_darker.cfg` | 6,636 | same as `_01` | same as `_01` | 6.454009 | 5 | 3 |
| `effects/animated/waterfall_01.cfg` | 6,302 | −2.143782, 3.774853, −0.554913 | 3.788941, 4.449318, 2.30745 | 6.283059 | 3 | 3 |

`waterfall_01.cfg` and `_01_bttm`/`_02_bttm` carry the **same `Center`/`Extent`**, which is the sibling
`.ifo` `BoundingBox` (`waterfall_01.ifo`: position `0.5639783, 2.46506, −0.029898`, extents
`1.562978, 6.028492, 1.693699`). The `_03_bttm` box is ten times smaller and `_02_bttm` reuses
`_01_bttm`'s box — the bottom spray of the same fall. `effects/animated/waterfall_01.cfg` is **not
placed by any island**: it is the texture-sheet variant (`waterfall_01.rdm` + the three
`waterfall_foam*` documents).

Which config the placements use:

| placements | config |
|---|---|
| 1,308 | `effects/water/waterfall_03_bttm.cfg` |
| 831 | `effects/water/waterfall_01.cfg` |
| 527 | `effects/water/waterfall_02_bttm.cfg` |
| 392 | `effects/water/waterfall_01_bttm.cfg` |
| 55 | `dlc06/graphics/effects/water/waterfall_01_darker.cfg` |

`waterfall_03_bttm.cfg` is the most-placed one — a three-second bottom splash is what most islands
carry, and the full fall (`waterfall_01.cfg`, six emitter streams) is placed 831 times. Waterfalls are
**not** named by the island bundles: a scan of all 387 `.a7m` bundles (both members, UTF-16 and ASCII)
found **0** occurrences of `waterfall`; they are placed as asset GUIDs and the shipped `assets.xml`
resolves them (`VisualObject 'waterfall'`, `VisualSoundEmitter 'Waterfall_Sound'`, the
`AudioSpots 'Spot_Waterfall_*'` family). The per-island placement table is
`data\water-splines-1800.csv.waterfalls.csv`; the per-document derived table (frames, ms/frame,
particles, ticks, lifetime, mean accel y, max speed, spawn cloud) is in `WATERFALL-EFFECT-DATA` §7 and
is not folded in here.

The effect files that are **not** particle streams and have no pass: `animated/waterfall_01.cfg` +
`waterfall_01.rdm` (1,748 B), `waterfall_foam_01.rdm` (1,272 B), `fallin_water_plane.rdm` (1,039 B);
the texture ladder `waterfall_diff`, `waterfall_flowmap`, `waterfall_flowmap02`, `waterfall_foam`,
`waterfall_mask`, `waterplane_mask`, each a mip chain `_0.dds` 349,700 B down to `_4.dds` 1,540 B
(a flow map scrolled by time). See `EFFECTS.md` §12.

### 4.1 Water-generated documents

Four water-named documents ship (`Water`/`River`/`RiverGrid`-style `gamedata` blocks already counted
under `WATER-AUDIT`): the ambient settings family is `data/config/engine/ambientsettings/local/` (8
water documents used by islands, §1, plus the weather ambients `moderate_01_uncle_rain`,
`…_rain_heavy`, `…_jailer_fog`, `fpp_storm_test`).

---

## 5. Constants: XML → struct → GPU

### 5.1 The trace (2026-11-08, instruction-read, second method now supplied by the capture)

Project `ghproj_claude_set`; each row is an address plus the store that proves it. The read-level
statements below were single-method when written; the 2026-11-14 capture fit (§6) is the second method
for the values.

`water manager + 0x4680` (`DAT_1462bc748`), allocated `0x20220` bytes at `0x141ec261b`, constructed by
`FUN_141d157b0(obj, &a, &b, &c)`. The caller `FUN_141ec2550` (vtable slot `0x1452067e0`) passes
literals; the constructor stores the same values at `0x141d157f2..0x141d15868`, then copies its
arguments over them at `0x141d15981..0x141d159bc`.

| float index | byte offset | value | used as |
|---:|---:|---:|---|
| 0 | 0x00 | 4096 | patch scale; `cOceanPatchLength` |
| 1 | 0x04 | 0.00390625 | `cDisplacementScale` |
| 2 | 0x08 | 1.4 | `cChoppyScale` |
| 3 | 0x0c | 2.6 | `cPerlinSize` |
| 4 | 0x10 | 0.3 | perlin movement speed |
| 5..7 | 0x14 | 35, 39, 46 | `cPerlinAmplitude` |
| 8..10 | 0x20 | 2, 2.2, 2.6 | `cPerlinGradient` |
| 11..13 | 0x2c | 0.45, 0.23, 1.09 | `cPerlinOctave` |
| 14..18 | 0x38 | 0.33, 250, 1, 1000, 0 | first wave set (`&b`) |
| 19..23 | 0x4c | 0.35, 900, 0.3, 1000, 13 | second wave set (`&c`) |

**`cbOceanFFT`** — `FUN_141daaf70` (`0x48` field bytes from `renderer + 0xa0`; the block is 80 B):

| shader field (`constants_water.fxh:28-42`) | store | formula | value |
|---|---|---|---:|
| `cPerlinAmplitude` | `+0xa0` | `sim[5..7]` | 35, 39, 46 |
| `cTexelLengthX2` | `+0xac` | `sim[0]/512 + sim[0]/512` | 16 |
| `cPerlinOctave` | `+0xb0` | `sim[11..13]` | 0.45, 0.23, 1.09 |
| `cUVScale` | `+0xbc` | `1 / (sim[1] * sim[0])` | 0.0625 |
| `cPerlinGradient` | `+0xc0` | `sim[8..10]` | 2, 2.2, 2.6 |
| `cPerlinSize` | `+0xcc` | `sim[3]` | 2.6 |
| `cUVOffset` | `+0xd0` | literal `0x3a800000` | 0.0009765625 |
| `cWaveTime` | `+0xd4` | `renderer + 0x40` (clock) | run time |
| `cChoppyScale` | `+0xd8` | `sim[2]` | 1.4 |
| `cGridLen` | `+0xdc` | `512 / sim[0]` | 0.125 |
| `cDisplacementScale` | `+0xe0` | `sim[1]` | 0.00390625 |
| `cWaterInfoDebugMode` | `+0xe4` | `renderer + 0x44` | −1.0 measured |

**`cbHeightMapInit`** — `FUN_141d18260`, stores at `0x141d18343..0x141d18372`:
`cOceanPatchLength = sim[0]`, `cWaveAmplitude = sim[0x13] * (float 0x322bcc77)` (= 1e-8),
`cWaveWindSpeed = sim[0x14]`, `cWaveWindDamping = sim[0x15]`, `cWaveMinSize = sim[0x16]`,
`cWaveSeed = sim[0x17] * 10`.

**`cbOceanFFTPerCall`** — `FUN_141d1aa10` (0x9c field bytes from `this + 0x88`; the block is 160 B).
Per cascade entry `c` (stride 0x24; `c[0],c[1]` world xz, `c[2]` size, `c[3]` LOD level):
`s = c[2] / (settings(0x1462bc5e8)+0xfc >> c[3])`; `cMtxOceanLocal` (`+0x88`) = the identity at
`0x145e64e90` with x/z scaled by `s` and y zeroed; `cMtxOceanWorld` (`+0xc8`) = identity with
translation `(c[0], 0, c[1])`; `cUVBase` (`+0x108`) = `(c[0], c[1]) / (sim[1]*sim[0]) * sim[3]`;
`cPerlinMovement` (`+0x110`) = `clock * (-1, 0) * sim[4]`; `cLocalEye` (`+0x118`) = origin through the
inverse (`FUN_141fb2000`) of world × the matrix at `DAT_1462bc808 + 0x158`.

**Fields refreshed from the water manager every frame** — `FUN_141ec4e80` (vtable slot
`0x145206808`) compares and copies, setting the dirty flag `sim + 0x68`:

| water manager (`DAT_1462bc748`) | simulation | shader slot |
|---|---|---|
| `+0x140` | `+0x4c` (`sim[0x13]`) | `cWaveAmplitude` |
| `+0x144` | `+0x08` (`sim[2]`) | `cChoppyScale` |
| `+0x148` | `+0x50` (`sim[0x14]`) | `cWaveWindSpeed` |
| `+0x14c` | `+0x54` (`sim[0x15]`) | `cWaveWindDamping` |
| `+0x150` (int) | `+0x5c` (`sim[0x17]`) | `cWaveSeed` |
| `DAT_1462bc7c8 + 0x2c, +0x30` | `+0x60` | wind vector (use not read) |

So the constructor's wave values above are **defaults**; the live values come from the manager block,
which matches the ambient `<Water>` field for field (**INFERRED** at the time; **the capture fit of
§6 is the second method**): `+0x13c` WindStrength (`CAmbientSettings+0xb2c`), `+0x140` WaveAmplitude,
`+0x144` WaveChoppiness, `+0x148` WaveSize, `+0x14c` WindDamping, `+0x150` WaveSeed, `+0x154`
ViewDepth, `+0x158` LightDepth, `+0x15c` Absorption, `+0x160` CausticsIntensity, `+0x164..+0x16c`
deep colour, `+0x170..+0x178` shallow colour. Patch length (`sim[0]`) and `sim[0x16]` are not in this
copy. Evidence is the order and the defaults (900 next to the shipped `WaveSize` 800; 0.35 next to
0.25).

**`cbWater`** (`0x38` field bytes from `renderer + 0x58`, same function): `cWaterCausticsOffset` =
`fract(t*0.04), fract(0), fract(t*0.04+0.5), fract(0.4)` with `t = *(DAT_1462bc7d0+0x4d60+0x34)/1000`;
`cWaterColorDeep` = `pow(manager[0x164..0x16c], 2.2)`; `cWaterColorShallow` =
`pow(manager[0x170..0x178], 2.2)`; `cWaterInfoCoord` = `1/w, 1/h` of the grid texture. The `fract` form
is read as `x - floor(x)` assuming `0x144c0af48` is `floor` (not verified) — and the capture confirms
`w = 0.4` and `z = frac(x+0.5)` in 9/9 frames, which is that form.

Dead ends, so they are not repeated: `FUN_141de8100` writes the same offsets but its object is the
terrain bake pass (`RCX = RSI` in `TerrainBakePassExecute`, `0x141de7398`); `FUN_141e4ddd0` at
`0x141e4e8cc..` copies 4×4 matrices.

### 5.2 Constant-buffer layout, size and register per pass

Values are built by `Environment/OceanFftConstants.cs` and printed every run; what a dispatch must know
is the register and byte layout (RDEF is authoritative):

| pass | cbuffer | register | space | size | layout (RDEF offsets) |
|---|---|---|---|---:|---|
| `InitWaveHeightMap` | `cbHeightMapInit` | b0 | 0 | **32 B** | `cOceanPatchLength@0, cWaveAmplitude@4, cWaveWindSpeed@8, cWaveWindDamping@12, cWaveMinSize@16, cWaveSeed@20` |
| `InitWaveHeightMap` | `cbPerFrame` | b0 | **1** | 752 B | `cWindDirection@248` only |
| `UpdateWaveSpectrumCS` | `cbOceanFFT` | b0 | 0 | **80 B** | `cPerlinAmplitude@0, cTexelLengthX2@12, cPerlinOctave@16, cUVScale@28, cPerlinGradient@32, cPerlinSize@44, cUVOffset@48, cWaveTime@52, cChoppyScale@56, cGridLen@60, cDisplacementScale@64, cWaterInfoDebugMode@68` |
| `FftCS1`, `FftCS2` | `cbFFTPerCall` | b0 | 0 | **32 B** | `cThreadCount@0, cOStride@4, cIStride@8, cPStride@12, cPhaseBase@16` |
| `OceanFFTWrapUp`, `OceanGradients(2)` | `cbOceanFFT` | b0 | 0 | 80 B | as above |
| `WaterFFT_TriStrip/TriList` (pixel) | `cbOceanFFTPerCall` / `cbPerContext` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 / b3 | 0 | **160 / 32 / 80 / 64 B** | PerCall: `cMtxOceanLocal@0, cMtxOceanWorld@64, cUVBase@128, cPerlinMovement@136, cLocalEye@144`; PerContext: `cViewport@0, cRenderPassHints@16` |
| same (vertex) | `cbOceanFFTPerCall` / `cbOceanFFT` / `cbWater` | b0 / b1 / b2 | 0 | 160 / 80 / 64 B | same layouts; `cbWater` is declared but covered by no root range in the vertex stage |

The viewer's own block is `ConstantBytes = 256`, `ConstantFloats = 56` (D3D12 256-byte CBV alignment).
`cbWater` is 56 B of fields in a 64-byte block (`float4 cWaterCausticsOffset; float3
cWaterColorDeep; float cWaterPad0; float3 cWaterColorShallow; float cWaterPad1; float2
cWaterInfoCoord;`).

### 5.3 The constant values, as the GPU receives them

| shader constant | cbuffer | shipped value |
|---|---|---|
| `cWaterColorDeep` | `cbWater` | XML ^2.2: caribic (0.0784,0.2275,0.3961) → (0.003697,0.038473,0.130352); `Moderate_01` (0.054902,0.160784,0.270588) → (0.0016869,0.0179364,0.056374); `Colony_02` → (0.00055,0.0189724,0.0292078) |
| `cWaterColorShallow` | `cbWater` | XML ^2.2: caribic → (0.0247132,0.7459998,0.8524374); `Moderate_01` `(0,0.77,0.82)`; `Colony_02` → (0.3606198,0.8170555,0.7954677) |
| `cWaterInfoCoord` | `cbWater` | 1/2048 or 1/2368 = 1/session size |
| `cWaterCausticsOffset` | `cbWater` | x 0.1199188…0.9958344, y = 0 (9/9), z = frac(x+0.5) (9/9), w = 0.4 (9/9) |
| `cAbsorption` | `cbPerFrame` | 3.5 (`Moderate_01`) · 4.0 (caribic) · 6.5 (`Colony_02`) |
| `cCausticsIntensity` | `cbPerFrame` | 0.5 (`Colony_02`/caribic) · 1.0 (`Moderate_01`) |
| `cWaterViewDepth` | `cbPerFrame` | 12 (`Moderate_01`) · 17.1 (`Colony_02`) · 27.9 (caribic) — exactly the document value |
| `cWaterLightDepth` | `cbPerFrame` | 10 · 13.1 · 13.7 (the document's `<LightDepth>` is 10; the other two are measured) |
| `cWaterQuality` | `cbPerFrame` | **1.0 in 9/9** (and in all 15) — no producer; keep 1.0 + the omission |
| `cDayNight` | `cbPerFrame` `+0x30` (packer `0x141e67b25`) | time of day; derived from `[0x1462bc7d0+0x4d78]` at `0x141e67b1d` |
| `cWindDirection` / `cWindStrength` | `cbPerFrame` `+0xf8`/`+0x100` | live weather: 5 distinct directions in 9 frames, strength 0.929…1.284 (§8) |
| `cTimer.x` | `cbPerFrame` `+0x0` (packer `0x141e679a7`) | session render clock; measured 29.6929798…2162.638916 |
| `cOceanPatchLength` … `cWaveSeed` | `cbHeightMapInit` | 4096 · WaveAmplitude×1e-8 · WaveSize (850/800) · WindDamping · 1000 · WaveSeed×10 = 130 |
| `cUVScale` … `cWaveTime` | `cbOceanFFT` | 0.0625 · 1/1024 · WaveChoppiness (1.4/1.6) · 0.125 · 1/256 · frame clock · `cTexelLengthX2` 16 |
| `cPerlinAmplitude/Octave/Gradient/Size` | `cbOceanFFT` | (35,39,46) · (0.45,0.23,1.09) · (2.0,2.2,2.6) · 2.6 |
| `cParticleMapSettings` | water-effects cb (`0x14550f130`) | (96, 96, 9216, 0.0104167) |
| `cPhysicalWaves` | `cbPerFrame` | xy = surf origin, zw = 1/256, or `(0,0,+Inf,+Inf)` when no sim |

The **gamma** is the one value a viewer is most likely to get wrong: `0x141daaf70` stores
`cWaterColorDeep` as `pow(manager+0x164..+0x16c, 2.2)` (`141dab15d`, `141dab165`, `141dab16b`) and
`cWaterColorShallow` as `pow(+0x170,+0x178, 2.2)` (`141dab1b9`, `141dab1be`); the exponent is the literal
`2.2` at `0x14550da78`, and `functions.fxh:107` defines `GammaToLinear(x) = AbsPow(x, 2.2)`. The second
method is arithmetic: `colony01` deep `0.0549/0.1608/0.2706` → linear `0.00174/0.0183/0.0560`, and the
capture's `cbWater` matches to 0.0042. **INFERRED**: that `manager+0x164..+0x178` holds the XML triple
unchanged — its writer is still not found (§9). The *decode* itself is instruction-proven.

---

## 6. Capture evidence: the measured constant ranges

Nine RenderDoc captures, replay only (`tools/rdc/rd_water.py`, `rd_event.py`). **Eight** water constant
blocks appear in the shader reflection; six frames bind all eight, `m01_frame18345` binds seven (no
`cbInlandWater`), and `anno1800_frame12456` binds three (`W`, `F`, `E`) because it has **no
ocean-surface draw** — its three `cbWater`-binding draws are the terrain pass.

Stages per block, in the six full frames: `cbWater` VS+PS, `cbOceanFFT` CS+VS+PS, `cbOceanFFTPerCall`
VS+PS, `cbFFTPerCall` CS, `cbWaterPhysicalWaves` CS, `cbWaterReflection` PS, `cbWaterEffects` PS+VS,
`cbInlandWater` VS+PS.

### 6.1 `cbWater`

Three distinct deep/shallow pairs and only three; no component varies within a frame (all bindings in a
frame agree, 9/9), so the block is one value per frame.

| field | values | range |
|---|---|---|
| `cWaterColorDeep` | A `0.00055 0.0189724 0.0292078` (12456); C `0.0016869 0.0179364 0.056374` (18345, 21198, 41884); B `0.0036972 0.0384727 0.1303519` (100367, 125265, 136537, 155420, day14099) | R 0.00055…0.0036972 · G 0.0179364…0.0384727 · B 0.0292078…0.1303519 |
| `cWaterColorShallow` | A `0.3606198 0.8170555 0.7954677`; C `0.0 0.5731596 0.638779`; B `0.0247132 0.7459998 0.8524374` | R 0.0…0.3606198 · G 0.5731596…0.8170555 · B 0.638779…0.8524374 |
| `cWaterInfoCoord` | `0.0004883` (2048 frames: 12456, 18345, 21198, 41884) / `0.0004223` (2368 frames: 100367, 125265, 136537, 155420, day14099) | exactly `1/cbPerFrame.cTerrainSize.zw` in **9/9** |
| `cWaterCausticsOffset` | 9 x values (0.1199188 … 0.9958344) | y = 0, w = 0.4, z = frac(x+0.5) in 9/9 |
| `cWaterPad0`, `cWaterPad1` | `0` everywhere | constant |

### 6.2 `cbOceanFFT` — identical in 9/9 except the two bottom fields

`cPerlinAmplitude 35 39 46`; `cPerlinOctave 0.45 0.23 1.09`; `cPerlinGradient 2.0 2.2 2.5999999`;
`cPerlinSize 2.5999999`; `cUVScale 0.0625`; `cUVOffset 0.0009766`; `cTexelLengthX2 16`;
`cGridLen 0.125`; `cDisplacementScale 0.0039062`; `cWaterInfoDebugMode -1.0`;
`cChoppyScale` **1.4** in six frames (100367, 12456, 125265, 136537, 155420, day14099) / **1.6** in
three (18345, 21198, 41884);
`cWaveTime` 5.3198805 (12456), 8.4031916 (day14099), 13.3459997 (18345), 15.2719431 (21198),
32.4014549 (41884), 187.7574463 (125265), 198.9650421 (136537), 218.5971222 (155420),
159.0617981 (100367).

### 6.3 `cWaveTime` vs `cbPerFrame.cTimer.x`

`cWaveTime` is in the compute `cbOceanFFT` **and** the per-draw pixel/vertex copies — the same number in
all three stages within a frame (9/9).

| capture | `cWaveTime` | `cTimer.x` | `0.1 × cTimer.x` | difference |
|---|---:|---:|---:|---:|
| `anno1800_frame12456` | 5.3198805 | 29.6929798 | 2.9692980 | **2.3506** |
| `day_frame14099` | 8.4031916 | 52.9977417 | 5.2997742 | **3.1034** |
| `m01_frame18345` | 13.3459997 | 105.5989075 | 10.5598908 | **2.7861** |
| `m01_frame21198` | 15.2719431 | 124.8997726 | 12.4899773 | **2.7820** |
| `m01_frame41884` | 32.4014549 | 296.1835938 | 29.6183594 | **2.7831** |
| `anno1800_frame125265` | 187.7574463 | 1854.2331543 | 185.4233154 | **2.3341** |
| `anno1800_frame136537` | 198.9650421 | 1966.4007568 | 196.6400757 | **2.3250** |
| `anno1800_frame155420` | 218.5971222 | 2162.6389160 | 216.2638916 | **2.3332** |
| `anno1800_frame100367` | 159.0617981 | 1567.9459229 | 156.7945923 | **2.2672** |

`cWaveTime / cTimer.x` spans **0.1011 … 0.1792**, and the offset is 2.27-3.10 s: two independent
accumulators. The viewer's `cWaveTime = 0.1 × SceneSeconds` is therefore the engine's *rate*
(`0x141daa5b0`: `+= frameMs/1000 · 0.1`) with a different origin, and the difference cannot be cancelled
by one constant.

### 6.4 `cbPerFrame` water fields

| field | values | range |
|---|---|---|
| `cAbsorption` | 3.5 (18345, 21198, 41884) · 4.0 (100367, 125265, 136537, 155420, day14099) · 6.5 (12456) | 3.5 … 6.5 |
| `cCausticsIntensity` | 0.5 (six frames) · 1.0 (18345, 21198, 41884) | 0.5 … 1.0 |
| `cWaterViewDepth` | 12 · 17.1000004 · 27.8999996 | 12 … 27.9 |
| `cWaterLightDepth` | 10 · 13.1000004 · 13.6999998 | 10 … 13.7 |
| `cWaterQuality` | 1 in 9/9 | 1 |
| `cPhysicalWaves` | `cSettings0.xy` when the sim ran; `0, 0, +Inf, +Inf` in 12456 | see §6.5 |
| `cWindDirection` | `0.6367896 0.7710376` (12456); `0.2049771 0.9787668` (day14099); `0.5855566 0.8106315` (18345, 21198, 41884); `-0.9389989 0.3439203` (100367, 125265, 136537); `-0.3835107 -0.9235364` (155420) | unit-ish 2-vectors; **changes within a region** |
| `cWindStrength` | 0.9292827 … 1.2841766 | — |
| `cScreenReflectEnabled` / `…ResFactor` | 1 / 0.5 in 9/9 | constant |

Region names in the table are not in the capture — they come from the deep/shallow match in §1.3. The
capture supplies colour, `ViewDepth`, `Absorption`, `CausticsIntensity`; which document they belong to is
the inference. `100367`, `125265` and `136537` agree exactly on `cWindDirection` while `155420` — same
deep colour, same inland rectangles — differs, so wind is per-frame live weather, not a region constant.

### 6.5 `cbWaterPhysicalWaves` and the `csPhysicalWaves` dispatch

| capture | dispatch event | dimension | `cSettings0` | `cSettings1` |
|---|---|---:|---|---|
| `anno1800_frame12456` | — (no dispatch) | — | — | — |
| `day_frame14099` | 3384 | 256×256×1 | `1070.375 1091.875 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame18345` | 5024 | 256×256×1 | `1255.5 1171.25 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame21198` | 5087 | 256×256×1 | `1247.5 1116.625 256 256` | `0 0 0.0004883 0.0004883` |
| `m01_frame41884` | 5779 | 256×256×1 | `638.625 1427.5 256 256` | **`544 560 0.0004883 0.0004883`** |
| `anno1800_frame125265` | 9655 | 256×256×1 | `1803.875 2099.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame155420` | 6053 | 256×256×1 | `1696.5 1787.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame136537` | 8193 | 256×256×1 | `1785.375 1889.875 256 256` | `0 0 0.0004883 0.0004883` |
| `anno1800_frame100367` | 9801 | 256×256×1 | `1805.625 2073.75 256 256` | `0 0 0.0004883 0.0004883` |

Invariants (9/9 where the dispatch runs): the dispatch is always **256×256×1**, target
`R8G8B8A8_SRGB`; `cSettings0.zw` = `256 256`; `cSettings0.xy` = `cbPerFrame.cPhysicalWaves.xy`
**exactly**; `cSettings1.zw` = `1/2048`; `cbPerFrame.cPhysicalWaves.zw` = `1/256`; `cSettings1.xy` =
`(0,0)` in 7/8 runs and `(544, 560)` once (the per-step texel offset, non-zero only where the frame's
state map had moved). The frame without a dispatch carries `cPhysicalWaves = (0, 0, +Inf, +Inf)` —
`1/0`, "no state map"; the absence of the dispatch and that infinity are the same fact, observed twice
in one frame.

### 6.6 `cbWaterReflection` and `cbWaterEffects`

`cbWaterReflection` has **one** field, `cMipMapLevel`, bound **twice per frame, 12 events apart**,
values **0.0 and 1.0** — never 2.0 — each a 6-index full-screen draw into a full-resolution
`R16G16B16A16_FLOAT` target with no depth. All eight frames that run the pass.

`cbWaterEffects` is present in **9/9** frames with identical values: `cTexelSize 0 0 0 0`,
`cParticleMapSettings 96 96 9216 0.0104167`, `cDepthBufferSize 3840 2160`. Bound in the pixel stage on
the effect draws (and on the 4-vertex particle-simulation draw) and in the vertex stage on the three
effect draws. The 4-vertex draw writes **three 96×96 `R32G32B32A32_FLOAT`** targets, exactly
`cParticleMapSettings.xy/z`. `cTexelSize = 0` is recorded as seen: unexplained.

### 6.7 `cbInlandWater`

Every distinct set, and what it varies with: `INLAND.md` §3 (three colours, six rectangles, flags 0-3,
one non-zero height offset). Its measuring point here: the colour is the island document's
`<WaterColor>` carried unmodified (byte/255, no gamma), unlike `cbWater`'s ocean colours.

### 6.8 One ocean draw and one reflection event per capture

Three shader-id groups appear — `1976/1977` (100367, 125265, 136537, 155420), `2392/2393` (18345, 21198,
41884), `1972/1973` (day14099); `12456` has no ocean draw. Ocean surface draws: `DrawIndexedInstanced`,
8,190-33,024 indices, target `R16G16B16A16_FLOAT` 3840×2160, MSAA 2 except the three `m01` frames
(MSAA 1), depth `D32S8_TYPELESS`. Constant blocks on the surface draw (identical in 8/9): **VS**
`cbOceanFFTPerCall`, `cbCamera`, `cbPerFrame`, `cbScattering`, `cbOceanFFT`, `cbWater`; **PS** the same
plus `cbPerContext` and `cbShadow`. The ocean pass appears in **two shapes** per frame: the
vertex+pixel one above and a pixel-only one (43-249 draws per capture) that binds `cbOceanFFT`+`cbWater`
in the pixel stage only into the same target.

Reflection blur draws: `DrawInstanced`, 6 indices, VS binds **no** constant block, PS only
`cbWaterReflection`, target full-resolution `R16G16B16A16_FLOAT`, **no depth**. The shader identity is
inferred from the block set (one constant, `cMipMapLevel`) — the capture cannot name a shader.

---

## 7. The delivery chain — viewer vs engine

Eight classes of failure, per `AGENTS.md`: 1 reader never reads · 2 reads part · 3 decoder fails ·
4 references unresolved · 5 runtime objects not constructed · 6 GPU resources not created · 7 uploaded
not bound · 8 pass does not implement · 9 engine-generated · 10 not in the installation. A row is
"delivered" only when a pass binds it **and** a shipped shader line reads it.

**Snapshot at 2026-11-10 (with the 2026-11-13 corrections marked):**

| | engine expects | viewer delivered |
|---|---:|---:|
| textures sampled by `water_ocean.fx` | **20** | **3** (t40 WaterInfos, t7 depth, t8 reflection) — before 2026-11-12; the sea pass then added the two small-wave volumes, the gradient maps, the surf maps, the scene-colour copy |
| techniques in `water_ocean.fx` | **12** (7 compute) | **0** at that snapshot; the FFT chain + surface now run (`OCEAN.md` §6, `EFFECTS.md` §14) |
| compute techniques run per frame | 7 | 0 at that snapshot |
| shipped water textures the loader can upload | 10 | **6** at that snapshot (4 blocked by format); the three format gaps were closed in the same day's work (§3.1) |

Current per-resource state, one line each (the "last stage reached" is the point of the row):

```
WaterInfos       uploaded -> bound -> shader reads .r/.b (and .g/.a via foam/surf)   consumption gap: g,b,a partial
WaterFlow        read into WaterGrid -> printed -> nothing                          no upload (INLAND.md §8)
foam             uploaded -> bound -> but the SRV slot collided with the terrain bake  §7.1
caustics         file loaded by the engine -> no live shader read                   dead asset
perlin           legacy A16B16G16R16F -> closed by RawDds                           loadable now
noise2           BC7 2D, loadable -> never loaded                                   no loader call
noise3D          volume R8, loader refuses -> closed by UploadRawDdsVolume          loadable now
waves_small      BC6H volume, loader refuses -> closed, layout checked              format legality UNVERIFIED
underwater       BC7 2D, loadable -> never loaded                                   no loader call
reflection col   bound -> terrain only, 1 mip -> full res + 3 mips in the captures   content gap
reflection dep   created + written -> no SRV                                        no view
scene colour     exists as MSAA RT -> resolved only after the water                 ordering
splines          parsed -> ribbon mesh + flow map, drawn by the ocean pass          delivered for rivers/lakes
wave params      parsed -> printed -> cbHeightMapInit                               delivered (OCEAN.md §5.2)
FFT / physical   compute chains run; the displaced patch geometry does not           §7.2
sky cube         the viewer's sky pass is full-screen, not a 64² cube               not bound
```

### 7.1 The two slot defects (do not merge as-is)

* **`WaterPass.FoamSrvSlot = 31` collided with the terrain bake's level-0 SRV** and lost:
  `Dx12Viewer.cs:933 CreateAlbedoTexture` (foam to slot 31) → `:935 CreateBakePool` →
  `TerrainBakeTargets.WriteSrvs` overwrites slot 31 with a `Texture2DArray` level-0 view of the baked
  albedo. The water then sampled the terrain albedo as `cWaterFoamMap`, and no log line said so (the
  foam line printed is true at the moment it is written and false one call later). The mechanism is
  fine — a second range in the existing table costs zero root dwords — the fix is the slot: move
  `MaterialMapSlot 34 → 40`, put the six water textures at heap 34..39 in one range (foam 34, noise2 35,
  noise3D 36, perlin 37, underwater 38, spare 39), keep 31/32 as the bake views. Later writer's note:
  the collision was also described as `34 == MaterialMapSlot`; both descriptions name the same class of
  defect (a water texture written into a slot the map table also uses) and the fix is the same.
* **The foam path was a typed literal**, not the profile's value: `Dx12Viewer.Terrain.cs:578` hardcoded
  `"data/graphics/effects/water/foam01_0.dds"` while `GameEngineTextureSet.WaterFoam =
  "data/graphics/effects/water/foam01.psd"` and a `<stem>_0.dds` resolver already exists. As written, a
  mod that moves the texture gets `NF-WATER-FOAM` instead of a resolved path — a shipped value retyped.

### 7.2 The per-feature cross-reference (2026-11-11 snapshot, 62 rows)

Twelve MATCHES, fifteen DEVIATES, twenty-five NOT IMPLEMENTED, ten NOT IN DATA — groups A-K. This is the
audit as it was; the rows since implemented are recorded in `EFFECTS.md` §14 (surf, caustics,
refraction colour, waterfall particles), `INLAND.md` §6-§7 (rivers/lakes, flow map) and `OCEAN.md` §6
(FFT). It is kept because each row names the shipped line and the exact deviation.

**A. Surface colour.** A1 deep colour **DEVIATES** — no gamma decode (`Water.cs:68-78`); exe
`pow(x,2.2)` at `0x141dab15d/165/16b` with the exponent `0x14550da78`. A2 shallow colour **DEVIATES** —
same decode; its *use* (`max(0.01, 2−shallow·2)·absorption`) matches `:517` exactly. A3 `cWaterQuality`
**NOT IN DATA** — keep 1.0 + `RO-WATER-QUALITY`. A4 `nightFactor` **DEVIATES** — hardcoded 1 although
`cDayNight` is already uploaded in the same b0 block (`141e67b25`); `Water.cs:83`'s "no recovered
source" is stale for `cDayNight`. A5 shadow term **NOT IMPLEMENTED** — hardcoded 1 (`:437`, `:449`,
`:528`, `:671`). A6 polluted-water lerps **NOT IN DATA** (`cWaterQuality = 1` makes them identity, but
the constants must stay sourced from `:39-41` if quality lands). A7 green lift **MATCHES** (×1.0 at
roughness 1). A8 `cAbsorption` **MATCHES** (`141e684eb`).

**B. `cWaterInfoMap`.** B1 `.r` → depth ranges **MATCHES** (cell copied verbatim `141d191ae`). B2 the
5-tap ±25 average **NOT IMPLEMENTED** (one texel today). B3 `cUnderwaterHeightMap` correction **NOT
IMPLEMENTED**. B4 sampler **DEVIATES** — `Load` instead of `SampleLevel`; the sampler is declared and
unused (the blockiness, `OCEAN.md` §8.2). B5 uv scale **DEVIATES** — the viewer divided by the island
footprint; the engine divides by the grid texture dims (`141dab091/0a1`), which the capture proved are
the session's (§2.3).

**C. Wave normals.** C1 gradient taps **DEVIATES** — the viewer's targets were created single-mip, so
`Sample` has no minification filtering; the engine uses `UPSCALED` + auto-mip. C2 the small/large lerp
**DEVIATES** — the viewer lerped by optical `viewDepth` where the engine uses `WaterInfos.r`. C3
`grad *= 0.5+|r|^0.1·0.5` **MATCHES**. C4 `cTexelLengthX2` **MATCHES** (value right, typed twice). C5
`roughnessNoise` **NOT IMPLEMENTED** (needs flow + `cNoiseTex3D`). C6 perlin far-field blend **NOT
IMPLEMENTED** (texture never bound; `PATCH_BLEND_BEGIN/END` 35/320; horizon-only gain). C7 detail
normals **NOT IMPLEMENTED** (two `SampleGrad` taps; the largest near-field gain).

**D. Small waves.** D1 the two volumes **MATCHES** (bound, consumed by the chain's gradient passes —
the surface correctly does not tap them directly). D2 `cUVScale`/`cUVOffset` **MATCHES** — settled: not
per-patch (§`OCEAN.md` §0.1 C10). D3 per-patch `cUVBase`/`cPerlinMovement` **NOT IMPLEMENTED** (needed
only with C6). D4 `gradient.a` fold **NOT IMPLEMENTED** — and the viewer comment that claimed it was
applied was false.

**E. FFT and geometry.** E1 the dispatch chain **MATCHES** (11 dispatches at that snapshot; the capture
shows ~24 with the mip generators). E2 displaced surface **NOT IMPLEMENTED** (one quad). E3 patch
cascade **NOT IMPLEMENTED** (cascade source NOT FOUND; only its consumer is read). E4
`cPhysicalWavesMap0/1` **NOT IMPLEMENTED** (now delivered — `EFFECTS.md` §14.5). E5 coast/trapezoid
waves **NOT IN DATA** — the whole block is commented out in the ocean shader; the shore foam is the
particle system. E6 `cWaveHeightsFFT` downsample/blur **NOT IN DATA** — no shipped surface reads it
(`§8`).

**F. Foam.** F1 painted foam **DEVIATES** (no coarse sample, no `flowDir`/`flowIntensity`, no
`animNoise`/`animNoise2`, and the texture was not bound). F2 `animNoise` **NOT IMPLEMENTED**
(`cNoiseTex3D`). F3 the binding **NOT IMPLEMENTED** (commented out because of the slot collision, while
`ReportWaterInputs` still printed that it parses). F4 foam colour **DEVIATES** only through A4/I1
(the formula matches). F5 coast/beach foam particles **NOT IMPLEMENTED** (its own GPU pass). F6 the
foam gate `waterInfos.a` **MATCHES**.

**G. Caustics / wetness / AO.** G1 `CalculateWaterCausticIntensity` **NOT IMPLEMENTED** at the
snapshot (now ported, `EFFECTS.md` §13). G2 `<CausticsIntensity>` **DEVIATES** — not parsed at all
(`AmbientWater.cs` had no field; now uploaded). G3 `cWetness` **NOT IN DATA** for water (0 hits in every
water shader; belongs to props/terrain). G4 `cSOIntensity` **NOT IN DATA** (same scan).

**H. Reflection.** H1 planar target **DEVIATES** (1 mip, and the scale factor has no writer; now full
res + 3 mips). H2 the 10-tap filter **MATCHES** verbatim. H3 filter mip = `roughness` **DEVIATES**
(`Load` at mip 0). H4 reflection depth crop **NOT IMPLEMENTED** (the depth is created, no SRV).
H5 `planarReflection`/`reflectionMapAlpha` **DEVIATES** — `min(0.9, a)` only, so the water
over-reflects wherever the normal tilts. H6 `reflectionOffsetFactor` **NOT IMPLEMENTED**.
H7 sky cube **NOT IMPLEMENTED** (the horizon gain). H8 props/models in the reflection **NOT
IMPLEMENTED** — and the captures show the engine draws **terrain only** there too.

**I. Shadows and stencil.** I1 `psShadow2Obj(8,10,…)` **NOT IMPLEMENTED** (hardcoded 1; feeds A5, the
absorption path, F4 and the specular). I2 `cWaterShadow` **NOT IN DATA** — the identifier does not occur
in any water shader; do not add it. I3 the `WATER_STENCIL_REF` write **NOT IMPLEMENTED** (no stencil
plane exists; the water PSO has no depth-stencil state). I4 the decal stencil test **NOT IMPLEMENTED**
(and the frame code's comment claimed the gate existed).

**J. Refraction and blend.** J1 refraction at an offset UV **NOT IMPLEMENTED** (needs the colour copy;
now delivered). J2 the depth fallback **NOT IMPLEMENTED**. J3 absorption/caustics on the refraction
**DEVIATES** — the algebra is equivalent for the view-independent case but cannot carry caustics (now
delivered). J4 the final lerp / shore transparency **MATCHES** (the missing `step(1, bed.y)` only
matters above sea level). J5 `ApplyScattering` **NOT IMPLEMENTED** for water (the constants are the
blocker, `OCEAN.md` §4.8). J6 `ApplyUndiscovered` **NOT IN DATA** for the editor.

**K. Clocks.** K1 `cTimer.x` **DEVIATES** — wall time instead of render time; acceptable as a labelled
viewer rule, and it must be the *same* clock as the FFT chain. K2 `cWaveTime` **MATCHES** (rate 0.1).
K3 `cRealTimer` **NOT IN DATA** (no water effect reads it). K4 the 0.04 caustics phase **NOT IN DATA**
(the live path is analytic; the block is dead).

The three cheapest fidelity fixes that need no new resource: **gamma-decode the two colours**;
**`nightFactor` + `shadowFinal` from values the pass already has**; **the gradient lerp by
`WaterInfos.r` plus the `|N.y|` reflection factor**.

---

## 8. Missing producers — three inputs, traced

Written 2026-11-13 against `Anno1800.exe` sha256 `c323fd6b…50da1e7` (project `ghproj_water_misc`, 0
instructions — every function recovered with `DisassembleCommand` and decompiled; every constant read
back with `disasm`/`hex`).

| target | producer found? | creation site | format / size | class |
|---|---|---|---|---|
| `cPropBlurredVisibilityTex` | **yes** — `prop_visibility.fx` blur of four visibility grids, RTT index 20 | `FUN_141e93760`, caller `FUN_141dbe800` `0x141dbe9fa` | `R8G8B8A8_UNORM`, **island world size × world size** (one texel per terrain cell) | confirmed (shader + instructions + RTT table) |
| `cWaveHeightsFFT` | **yes** — `OceanWaveHeightsDownsample`→`Blur_1`→`Blur_2` into the pass graph's `waveHeights0/1`, read back through `waveHeightsStaging` | effect-internal; target named at `0x141c398e0` line 762 | `R16_FLOAT`; **size UNKNOWN** | chain confirmed; size UNKNOWN; "no shipped surface reads it" **confirmed** |
| `cWindDirection` / `cWindStrength` | **yes** — live weather state object | `FUN_141e73650` (ctor), `_DAT_1462bc7c8` | 2 + 1 floats; initial `(1,0)` / `0.0` | fill confirmed; object identity inferred; animation code UNKNOWN |
| `cWaterQuality` | **no producer recovered** | — | 0..1 scalar in `cbPerFrame` | UNKNOWN |

### 8.1 `cPropBlurredVisibilityTex` — class 9, not class 10

`constants.fxh:271-275` gives the four source grids **and** their meaning in the shipped comment:
`cPropVisibilityTexR` = hide grid, `G` = remove, `B` = delete, `A` = blocking; `cPropBlurredVisibilityTex`
is the blurred one. Three shipped consumers sample `.a` only: `water_ocean.fx:108-111`
(`texCoordsVis = float2(positionWS.x * cTerrainSize.z, 1.0 - positionWS.z * cTerrainSize.w)`, then
`wavesBlockedByBuildings = 1.0 - sample.a`), `water_physical_waves.fx:223`, `water_effects.fx:203`;
`functions_prop.fxh:193` samples it too. So the water reads the **blocking grid, blurred, in world-XZ →
[0,1] island space**.

Creation: `FUN_141e93760(this, param_2)` builds one RTT descriptor and registers it as **index 20** —
`MOV [RSP+0x70],EBX` (desc+0x20 = width), `MOV [RSP+0x74],EDI` (height), `MOV [RSP+0x80],0x1`,
`MOV [RSP+0x84],0x2` (kind 2 = plain 2D), `MOV [RSP+0x88],0x6` (colour EFormat 6), name
`"RT_PROP_VISIBILITY_MAP_BLURRED"` (`0x14520be48`), `CreatePredefined(..., 0x14)`. EBX/EDI come from
`param_2+8`/`param_2+0xc`; the only caller is `0x141dbe9fa` inside `FUN_141dbe800(island, WSx, WSy)`,
and that struct was just built from the island's world size (`*(float*)(island+0xd8) = (float)param_2`).
⇒ the blurred map is **WS × WS**, one texel per terrain cell, not screen-sized. Two sources agree with
the RTT table (`RD3D-RTT-DEFINITIONS.md:176,214`: index 20, colour `6 R8G8B8A8 → 28`, depth none,
kind 2). The identity "`cPropBlurredVisibilityTex` = RTT index 20" is **INFERRED** (the two names never
meet in one instruction): `prop_visibility.fx` is the only effect that writes that RTT, `FUN_141e8ee40`
owns both names in that order, and the blur's channel layout (four `.r` reads → one RGBA write) is
exactly the `.a` the water reads.

The pass: `technique PropVisibilityDefault` (compute, writes the four grids) and
`technique PropVisibilityBlur { RenderTarget = RTT_PROP_VISIBILITY_MAP_BLURRED; … }` (`prop_visibility.fx:163-183`).
The executor is the generic render graph (`CEffectFilePass12::SetupRenderTargetFormats` `0x141d4c010`
resolves the index against `m_predefined[index]` and fails the PSO if empty). **UNKNOWN:** the pass id /
renderer that schedules the two techniques each frame. The blur is **inside** `prop_visibility.fx`
(`psPropVisibilityBlur` `:121-149`, a 3×3 Gaussian, `NUM_SAMPLES 9`, weights `0.05/0.11/0.22`, offsets
±1 texel, `texelSize = cTerrainSize.zw`). `local_update_mask_blur.fx` is **refuted** as the blur (it is
the terrain-bake update-mask blur, no reference to `cPropVisibilityTex*`).

The grid producer: `csPropVisibilityUpdate` (`:30-54`) reads a structured buffer of
`struct PropVisibilityObject { uint2 Position; uint Action; }` (12 B) and writes `1.0`/`0.0` at
`(Position.x, cPropVisibilityTexHeight - Position.y - 1)` into the grid selected by `Action`
(`0/1` → R, `2/3` → G, `4/5` → B, `6/7` → A); `cbPropVisibility` carries only
`{uint cPropVisibilityTexHeight; uint cPropVisibilityObjectCount;}`. **No file supplies these maps** (a
scan of 110,261 raw strings finds 17 prop-visibility names, all exe-side; no `prop_visibility*.dds`
anywhere). **A faithful port needs:** a `WS × WS` RGBA8 target (WS from the island, never a constant),
per-frame `{uint2 Position; uint Action}` records from the props the viewer already places, classified
hide/remove/delete/**blocking** (only A may drive the water), the 3×3 Gaussian with texel `1/WS`, then a
bilinear clamp sample at `(x/WS, 1 − z/WS)`. Until the record source exists, keep the `NOT FOUND`
wording but **change the reason**: engine-generated target whose *input list* is gameplay state.

### 8.2 `cWaveHeightsFFT` — read only by its own chain and a CPU staging readback

Exhaustive scan of all 156 shipped effects (2,284,401 B): `constants_water.fxh:81` (declaration),
`water_ocean.fx:1019` (`psOceanWaveHeightsBlur` reading its own ping-pong), `:1026` (commented out). No
other shipped effect and no water surface shader reads it — the viewer's "no shipped surface reads it"
is **correct**. The chain (`:1319-1359`, techniques 4/5/6 in source order — inferred from source order,
not re-read from the `.fxo`): downsample reads `cFFTLargeWavesStaging` (`.y` height, displaced by
`.xz · cDisplacementScale · cUVScale`, `:966-971`); both blurs read `cWaveHeightsFFT` (`.x`) with a
35-tap Gaussian, `texelSize = 1/FFT_MAP_SIZE_DIV` (`:1007-1027`), `Blur_2` multiplying by 1.1; each
writes `R16_FLOAT`.

The engine instantiates it: `FUN_141d1bc80` walks the effect's binding tables and stores the resolved
`cWaveHeightsFFT` binding at `param_1+0x40` (`141d1c07e`), `cFFTLargeWavesStaging` at `+0x48`. The render
graph names the chain's targets at `FUN_141c398e0` lines 754/755/762 (`waveHeights0`, `waveHeights1`,
`waveHeightsStaging`) next to `"Water FFT simulation"`, `"Physical waves simulation"`, `"Ocean water
rendering"`. ⇒ `cWaveHeightsFFT` = the `waveHeights0/1` ping-pong, and its final reader is
`waveHeightsStaging`, a **CPU readback staging target** — so "no consumer" is right at the *surface*
level and wrong at the *engine* level.

The readback exists: `FUN_141d16800` creates a **ring of 5 staging textures**
`"OceanSimulator WaveHeightStagingTexture"` (`0x1451f6530`), at `oceanSim+0x1d0` with the count at
`+0x1d8` (loop to 5), after loading the two small-wave volumes. A GPU→CPU path whose only use is a
mapped read — heights reach **gameplay**, not the surface. **What reads them is UNKNOWN** (no
`GetWaterHeight`/`Buoyancy`/`WaterLevel` API strings; the gameplay functions are not log-named). **Size
UNKNOWN** — `FFT_MAP_SIZE`/`FFT_MAP_SIZE_DIV` are the only size inputs the shader has and no executable
store of a width/height for `waveHeights0/1` was decoded; **do not assume 512² or 128²**. A port may skip
the chain and must then print `RenderOmission  wave-height downsample/blur chain (consumer not recovered)`.

### 8.3 Wind — runtime state with data-driven rules, not a missing constant

`PackPerFrameConstants` (`0x141e678a0`) is called by `UpdateFrameConstants` (`0x141e670d0`) at
`0x141e67152`, and the wind block is three loads plus three stores:

```
141e67fe1  MOVSS XMM3,[RDX + 0x28]     ; wind strength
141e67fe6  MOVSS XMM6,[RDX + 0x2c]     ; direction x
141e67feb  MOVSS XMM7,[RDX + 0x30]     ; direction y
141e67ff3  MOVSS [RDI + 0xf8],XMM6     ; cbPerFrame + 0xf8  cWindDirection.x
141e67ffb  MOVSS [RDI + 0xfc],XMM7     ;             +0xfc  cWindDirection.y
141e68003  MOVSS [RDI + 0x100],XMM3    ;             +0x100 cWindStrength
```

`RDX` is `UpdateFrameConstants`' own second argument (a virtual method, vtable slot `0x1451f4948`), so
the call site supplying it was not resolved. `_DAT_1462bc7c8` is the weather-state singleton:
`FUN_141e73650` allocates it (only write site `0x141e7374f`) and initialises exactly the fields the
packer reads — `+0x28 = 0.0`, `+0x2c = 1.0`, `+0x30 = 0.0`, i.e. direction `(1,0)`, strength 0.
`BlendWeatherIntoAmbient` (`0x141e74050`) treats the same global as the weather contribution (reads
`+0xc`/`+8`, blends rain/wetness at `+0xb04/+0xb0c`).

Shipped data supplies the **rules, not the value**: `WeatherFeature` (GUID 140832) per preset —
`<Wind><ChangeInterval>900000</>`, `<ChangeIntervalRandomDeviation>300000</>`,
`<BlendInterval>120000</>`, `<MaxDirectionChange>90</>` (degrees); `RealWindFeature` (GUID 142552,
`RealWindBalancing`) — `RealWindEnabled 0`, `WindLow 0.5`, `WindLull 1`, `WindMax 1.2`,
`FalloffStart -0.1`, `RealWindRandBase 0.05`, `RealWindRandAdd 0.007`, plus the stream terms. So the
direction is a **random walk** (every 900 s ± 300 s pick a new heading within ±90°, blend over 120 s) and
the strength oscillates between the bounds — only when `RealWindEnabled`, which is **0** in the shipped
balance, so the game keeps the preset's constant strength and only rotates the direction. **No shipped
file holds a fixed wind vector**: `<WindDirection>` exists only in `WorldMapConfig\500475` and
`MinimapScene\500204`; the ambient settings have no wind direction at all.

**Do not confuse the two wind strengths:**

| constant | source | value | consumer |
|---|---|---|---|
| `cWindStrength` (cbPerFrame `+0x100`) | live weather state `+0x28` | animated, ctor 0.0 | prop/vegetation sway, `cAccumulatedWind` |
| `cWaveWindSpeed` (`cbHeightMapInit`) | ambient `<WindStrength>` `CAmbientSettings+0xb2c` | `1.111000` in `moderate_01.xml:74` | FFT spectrum init (`water_ocean.fx:1042`, `a = WaveAmplitude`, `v = cWaveWindSpeed`) |

Feeding `1.111` into `cbPerFrame.cWindStrength` is wrong even though the number is shipped. A faithful
port generates both from the shipped rules, starting from `(1,0)`/`0.0` as the ctor does, and labels
them **class 9**. **UNKNOWN:** the function that advances the direction each frame (a vtable method; no
byte-scan callers), and the identity `RDX` == `_DAT_1462bc7c8` (**INFERRED**: same field triple, same
initialisation, same module).

### 8.4 `cWaterQuality`

Shader semantics (shipped): a 0..1 split between polluted and clean water —
`baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep, cWaterQuality)`, same for shallow
and absorption, and `fresnelPower = lerp(50.0, 3.5, cWaterQuality)` (`water_ocean.fx:39-41`, `:346-347`).
It is in `cbPerFrame` (`constants.fxh:205`), **not** in `cbWater`, and it is **not** an ambient region
field (the `<Water>` → `CAmbientSettings` map has no quality slot). The capture reads 1.0 and labels it
`clean` — the identity of both lerps. **Which writer feeds it is UNKNOWN**; the two candidates remain
(a) a graphics-quality tier scalar, (b) a gameplay pollution state, and nothing found distinguishes
them. A port prints `NOT FOUND` and uses the shader's own identity (1.0 = clean).

---

## 9. Limits of this evidence, and the remaining unknowns

What the captures do **not** show (so none of it may be read as absence in the engine):

1. **No texture bindings at all.** `rd_event.py` reports `srvs=[]`, `uavs=[]` on the water events
   checked: for these DXIL shaders `GetShaderReflection().readOnlyResources` is empty, so SRV/UAV
   **names and registers cannot be read from the capture**. Only that a draw happened.
2. **No resource names.** Every `targets[].name` is `""` in all nine captures; formats, sizes, mips and
   MSAA are known, *which* RGBA16F a pass writes is not.
3. **No shader identity.** The stage/shader ids are capture-local; any "this is `water_ocean.fx`" is
   inferred from the block set.
4. **No proof that a bound value is a used value.** A constant in a block reached the stage; the shipped
   shader line is the other half.
5. **No per-frame animation rate.** `cWaterCausticsOffset` and `cWaveTime` have nine independent samples
   at unknown wall-clock times; only the per-frame relation in §6.3 is derivable.
6. **No clock origin.** The two clocks are independent accumulators, but the capture does not say where
   either starts, so it cannot say whether they drift apart over a long session.
7. **Five of the eight profiles unobserved** (§1.3) — uncaptured, not nonexistent.
8. **Only two session grid sizes** (2048, 2368); no captured frame has an island whose footprint differs
   from the session size, which is why the grid question had to be settled by the exe (§2.3).
9. **No night, dusk or weather `cbWater`.** Every capture is a day frame; nothing here says the blocks
   change with weather, only that they were not observed to.
10. **`cbInlandWater` absent ≠ no rivers** (two frames bind none).
11. **One sample of a non-zero `cSettings1.xy`** ((544, 560) once); the rule that produces it is not
    evidenced by one frame.
12. **`cTexelSize = 0`** in 9/9 frames is recorded, not explained.
13. **A compute stage on a draw event is not a dispatch.** `GetShaderReflection(Compute)` reflects the
    last-bound compute PSO, so a `cs` entry on a draw is tool state; do not read
    `cbWaterPhysicalWaves` off a draw event.
14. **No pixels.** No frame diff was taken for the capture document; everything is a binding, not a
    rendered result.
15. **"Per capture" is not "per session".** Identical `cbWater`, `cWaterInfoCoord` and both inland
    rectangles say 100367/125265/136537/155420 draw the same two river bodies; 18345/21198/41884 share
    one `cbWater` and one `cWindDirection`, i.e. one session's weather. Nine frames cover at most four
    sessions and three deep/shallow pairs.

Remaining data-side unknowns:

* **The writer of `water manager +0x164..+0x178`** (the colours) and `+0x24..+0x30` (absorption,
  caustics, light/view depth). The fill instructions are named (§5.1); the *source* is INFERRED to be
  the ambient `<Water>` block from field order and defaults. One live read of
  `*(0x1462bc748)+0x24..+0x30` and `+0x164..+0x178` against the XML settles both it and the gamma
  decode.
* **`cWaterQuality`'s writer** (§8.4).
* **`settings+0xf0`** (the reflection target scale, `141ec3ce5`) — read live as 1.0 at Water quality 2;
  its writer is unfound.
* **The cascade list `FUN_141ec76d0`** (patch xz/size/lod, stride 0x24) — only its consumer
  `0x141d1aa10` is read.
* **The per-patch factor `k`** in `cUVBase = patchXZ/(patchLen·dispScale)·[RDX+0xc]` and the
  `cPerlinMovement` multiplier `[RDX+0x10]` — `RDX`'s identity is not established.
* **`waves_small_xz_%02u.dds`** (`0x1451f65e0`) — the exe has a *per-slice* file name for the small-wave
  volume; whether that is a dev-time bake/cache writer or a runtime path is not established. It is the
  lead for regenerating the volume instead of decoding the DDS payload.
* **The `.rdp` files named by no `.cfg`** (§4) — shipped and decodable, not claimed unused.
* **`cPerlinNoiseTex`'s slot→bind edge** — path (`0x14520d6b0`), load (`0x141ec36ff`, manager `+0x98`)
  and name bind (`0x141d1bfbe`) are each confirmed; the store→load link between the manager slot and the
  bind is not traced. One live texture-name dump, or one `stores` pass over the pass setup, closes it.
* **The Spline→ribbon builder address** (`INLAND.md` §2).
* **The 117 counterpart** of `cUnderwaterHeightMap` is `cTerrainSDF`; which target/bake produces it is
  not traced. A 117 `GameProfile` does not exist yet, so for 117 every water resource is class A at the
  outermost stage — report 117 as unsupported, not as "missing water data".

---

### Further evidence (kept as files, not folded in)

* `docs/audit/CAPTURE-WATER-EVIDENCE.md` §0-§2 — the reproduction commands and the **one table per
  capture** (eight captures, ~140 lines). Its §3 merged ranges, §4-§6 set tables and §7-§9 answers are
  what §6 above uses.
* `docs/anno1800/water/WATER-ASSETS-2026-11-11.md` and
  `docs/anno1800/water/data/water-assets-1800.csv` — the 44,392-path listing (41,276 of them island
  data).
* `docs/anno1800/reference/testings/RD3D-SHADOW-WATER.md`, `RD3D-RTT-DEFINITIONS.md`,
  `RD3D-TARGETS.md` — the decompiled dumps this document cites by line.
* `docs/audit/CAPTURE-CROSSREF-1800.md` — exe ↔ capture ↔ data cross-reference; its §5 wave-clock claim
  is superseded by §6.3 here.
* The per-capture `<capture>.water.jsonl` files and `data\water-live-1800.csv` — measurements, not prose.
