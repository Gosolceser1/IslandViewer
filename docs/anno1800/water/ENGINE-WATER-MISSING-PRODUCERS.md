# ENGINE-WATER-MISSING-PRODUCERS

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Written 2026-11-13. Three water inputs the viewer reports as `NOT FOUND` / unbuilt, traced to their
producer in `Anno1800.exe` and cross-checked against the shipped data. Analysis only — no viewer
change is proposed here beyond "what a faithful port needs".

* Binary: `Anno1800.exe` sha256 `c323fd6be31bef2cfd30a80cc6585818ba01e99799dc48e47862ab5a150da1e7`
  (project copy `ghproj_water_misc`, image base `0x140000000`).
* The project copy has **no analysis** (0 instructions, all functions 1-byte stubs). Every function
  below was recovered with `DisassembleCommand` over the `.pdata`/next-entry extent and then
  decompiled; every quoted constant is read back with `disasm`/`hex`. Scripts:
  `work\water-misc\dc.py`, `work\water-misc\win.py`.
* Evidence classes used: **confirmed** = two independent methods agree (instructions *and* shipped
  data, or two disjoint code paths); **inferred** = one method, reasoning stated; **UNKNOWN** = not
  found, with the scan stated.

## 0. Summary

| target | producer found? | creation site | format / size | evidence class |
|---|---|---|---|---|
| `cPropBlurredVisibilityTex` | **yes** — `prop_visibility.fx` blur of four visibility grids, RTT index 20 | `FUN_141e93760` `0x141e93760`, caller `FUN_141dbe800` `0x141dbe9fa` | `R8G8B8A8_UNORM`, **island world size × world size** (one texel per terrain cell) | confirmed (shader + exe instructions + RTT table doc) |
| `cWaveHeightsFFT` | **yes** — `OceanWaveHeightsDownsample`→`Blur_1`→`Blur_2` into pass-graph `waveHeights0/1`, read back through `waveHeightsStaging` | effect-internal; target named in the pass graph at `0x141c398e0` line 762 | `R16_FLOAT` (`.fx` `RenderTarget = R16F`); **size UNKNOWN** | chain: confirmed; size: UNKNOWN; consumer: **"no shipped surface reads it" is confirmed** |
| `cWindDirection` / `cWindStrength` | **yes** — live weather state object, filled from data-driven wind rules | `FUN_141e73650` `0x141e73650` (ctor), `_DAT_1462bc7c8` | 2 floats + 1 float; initial `(1,0)` / `0.0` | fill: confirmed; object identity: inferred; animation code: UNKNOWN |
| `cWaterQuality` (bonus) | **no producer recovered** | — | 0..1 scalar in `cbPerFrame` | UNKNOWN (bounded work, see §4) |

---

## 1. `cPropBlurredVisibilityTex`

### 1.1 What the shipped shaders do with it (data)

`constants.fxh:271-275` gives the four source grids **and** their meaning, in the shipped comment:

```
shared Texture2D cPropVisibilityTexR;   ///< Contains the hide grid
shared Texture2D cPropVisibilityTexG;   ///< Contains the remove grid
shared Texture2D cPropVisibilityTexB;   ///< Contains the delete grid
shared Texture2D cPropVisibilityTexA;   ///< Contains the blocking grid
shared Texture2D cPropBlurredVisibilityTex;
```

Three shipped consumers sample `.a` only:

| file:line | code |
|---|---|
| `water_ocean.fx:108-111` | `texCoordsVis = float2(positionWS.x * cTerrainSize.z, 1.0 - positionWS.z * cTerrainSize.w);` then `visibilitySample = SAMPLETEXTURE2D_LOD(cPropBlurredVisibilityTex, cLinearClampSampler, texCoordsVis, 0).a;` `wavesBlockedByBuildings = 1.0 - visibilitySample` |
| `water_physical_waves.fx:223` | same expression, `texCoordsVis` as above |
| `water_effects.fx:203` | same expression |

`functions_prop.fxh:193` samples it too (prop shader, LOD 0).

So the water side reads the **blocking grid, blurred, in world-XZ → [0,1] island space**.

### 1.2 (a) Creation — `0x141e93760`

`FUN_141e93760(this, param_2)` builds one RTT descriptor and registers it as **index 20**:

```
141e937bd  MOV dword ptr [RSP+0x70],EBX          ; desc+0x20 = width
141e937c1  MOV dword ptr [RSP+0x74],EDI          ; desc+0x24 = height
141e937c5  MOV dword ptr [RSP+0x80],0x1          ; desc+0x30 = 1
141e937d0  MOV dword ptr [RSP+0x84],0x2          ; desc+0x34 = kind 2 (plain 2D)
141e937db  MOV dword ptr [RSP+0x90],EBP          ; desc+0x40 = flags (0)
141e937e2  MOV dword ptr [RSP+0x88],0x6          ; desc+0x38 = colour EFormat 6
141e9380c  LEA RDX,[0x14520be48]                 ; "RT_PROP_VISIBILITY_MAP_BLURRED"
141e9385c  LEA DX,[RSP+0xc0] ...  CALL 0x141ebe620 ; CreatePredefined(..., 0x14)  = index 20
```

EBX/EDI come from `param_2+8` / `param_2+0xc` (decompile: `uVar9 = *(u32*)(param_2+8);
uVar2 = *(u32*)(param_2+0xc)`, stored to desc+0x20/+0x24). Cross-reference: the RTT table in
`docs/anno1800/reference/testings/RD3D-RTT-DEFINITIONS.md:176,214` lists index 20 as
`RTT_PROP_VISIBILITY_MAP_BLURRED` → resource `RT_PROP_VISIBILITY_MAP_BLURRED`, colour
`6 R8G8B8A8 → 28` (DXGI), depth none, kind 2. **Two sources agree.**

**Size.** The only caller is `FUN_141dbe9fa`, inside `FUN_141dbe800(island, param_2, param_3)`:

```
141dbe9fa  CALL 0x141e93760   ; this = _DAT_1462bc738 (texture manager), param_2 = *(island+0x80)
```
and that struct was just built from the island's world size:

```
/* FUN_141dbe800 */  HeapAllocate(0xb0); *plVar3 = island; *(u32*)(plVar3+8) = param_2; *(u32*)(plVar3+0xc) = param_3;
                     *(longlong**)(island+0x80) = plVar3;
                     *(float*)(island+0xd8) = (float)param_2;  *(float*)(island+0xdc) = (float)param_3;
                     ...
                     CALL 0x141e93760(_DAT_1462bc738, *(island+0x80));
```
plus an 8-cell prop-grid descriptor `{param_2>>3, param_3>>3, cell = 8}` passed to `FUN_141d0ed00`.
`param_2`/`param_3` are the island **WorldSize in cells** (they must satisfy `(x|y)&7 == 0`).
⇒ the blurred map is **WS × WS**, one texel per terrain cell, not screen-sized. This matches the
shader's own texel size (`prop_visibility.fx:123`: `texelSize = float2(1,1) * cTerrainSize.zw`) and
the water sampling (`positionWS.x * cTerrainSize.z`).

**Name binding.** `cPropBlurredVisibilityTex` is resolved once, in `FUN_141e8ee40`
(`141e8f73d  LEA <"cPropBlurredVisibilityTex">` `0x14520b4d0`, then `FindShaderResourceByName`
`0x141e676e0`) and stored at `this+0x1f0`. The same function:

* builds the technique set for `data\shaders\fx\prop_visibility.fx`
  (`141e8ee97 LEA <0x14520b3b0>`, `FindTechniqueSetByName` `0x141e9b9b0`), with the compute define
  `PROP_VISIBILITY_THREAD_GROUPS_X` read through `FUN_141e08cc0`;
* creates `PropVisibilityObjectBuffer` (`this+0x1b0`, name `0x14520b3f8`),
  `PropVisibilityQuadVB` (`this+0x1b8`, `0x14520b320`),
  `PropVisibilityQuadCoordsVB` (`this+0x1c0`, `0x14520b338`) with vertex layout `"P3f_C1f"`
  (`0x1451e9efc`) — the same layout the .fx declares at `:175` (`P3f_C1f,T2f`);
* resolves `cPropVisibilityTexR/G/B/A` (`0x14520b358/370/4a0/4b8`) into `this+0x1d0/+0x1d8/+0x1e0/+0x1e8`;
* loads `data/config/engine/prop_sets/prop_sets.xml` (`0x141e8f99x`, `0x14520b4f0`) and the
  `prop_generate.fx` technique set (`this+0x208`).

`FUN_141e90610` is the relink half: when the `prop_visibility.fx` effect is (re)loaded it re-resolves
`cRWPropVisibilityTexR/G/B/A` (`0x14520bbc8/bbe0/bcd8/bcf0` → `this+0x170/178/180/188`),
`cPropVisibilityObjects` (`0x14520bd08` → `this+0x190`) and `cbPropVisibility` (`0x14520bd20` →
`this+0x168`), and sets the enable byte `this+0x160 = 0` if any of the five is missing. That is the
"feature off" switch a faithful port must reproduce (print, don't guess).

The identity **`cPropBlurredVisibilityTex` = RTT index 20** is *inferred*, not proven: the two names
never meet in one instruction. The argument is that (i) `prop_visibility.fx` is the only effect that
writes `RTT_PROP_VISIBILITY_MAP_BLURRED`, (ii) `FUN_141e8ee40` is the module that owns both the four
source grids and this name, in that order, (iii) the blur's channel layout (four `.r` reads → one
RGBA write) is exactly the `.a` the water reads.

### 1.3 (b) The pass that renders it

From the shipped effect — `prop_visibility.fx:163-183`:

```
technique PropVisibilityDefault            // compute, writes the four grids
  pass p0 { SetComputeShader(csPropVisibilityUpdate()); }

technique PropVisibilityBlur               // 2D pass, writes the blurred map
  RenderTarget = RTT_PROP_VISIBILITY_MAP_BLURRED;
  Topology     = TriList;
  VertexLayout = P3f_C1f,T2f;
  pass p0 { SetStateBlock(sbPropVisibilityBlur); SetVertexShader(vsPropVisibilityBlur()); SetPixelShader(psPropVisibilityBlur()); }
```

The executor is the generic render-graph machinery, not a bespoke call: `CEffectFilePass12::SetupRenderTargetFormats`
(`0x141d4c010`, documented in `RD3D-RTT-DEFINITIONS.md` §2/§7) resolves the `RenderTarget = RTT_*`
index against `m_predefined[index]` (`0x2a0 + index*8`, written by `ITextureManager::CreatePredefined`
`0x141ebe620`) and fails the PSO build if the slot is empty — which is why `0x141e93760` must have run
first. The pass-graph registrations live in `FUN_141c398e0` (`DefineRenderPassIO` wrapper
`0x141c3db80`); that function's own name strings are hard-coded to
`"rd3d::CRenderEngine::DefineRenderPassIO"` (`0x1451e3d70`), and the pass nodes next to the prop
targets are `"Props Shadow"` (`0x1451e3f30`), `"Prop Reflection"` (`0x1451e3f50`) and
`"Transparent Props"` (`0x1451e4120`).

**UNKNOWN:** the pass id / renderer that schedules `PropVisibilityDefault` and `PropVisibilityBlur`
each frame. `DefineRenderPassIO` stores numeric indices, the pass names are not per-pass, and the
module's render method is a virtual member of the large class whose vtable contains
`FUN_141e8ee40` (slot at `0x145206ff0`; 76+ slots). See §1.9 for the scan.

### 1.4 (c) What it is blurred with — **not** `local_update_mask_blur.fx`

The blur is **inside `prop_visibility.fx`**: `psPropVisibilityBlur` (`:121-149`) is a 3×3 Gaussian,
`NUM_SAMPLES 9`, weights `0.05 / 0.11 / 0.22` (`:93-95`, the 49-tap matrix at `:86-92` is commented
out), offsets ±1 texel (`:106-108`), normalised by `w`, with `texelSize = cTerrainSize.zw` (`:123`).

`local_update_mask_blur.fx` is **refuted** as the blur: it is the terrain-bake update-mask blur
(`data/shaders/fx/local_update_mask_blur.fx`, utf16 name at `0x1452008a0`; used from the bake path —
`docs/anno1800/reference/testings/RD3D-TERRAIN-BAKE-DECOMPILED.txt:4110`). It has no reference to
`cPropVisibilityTex*`, and `prop_visibility.fx` does not include it.

### 1.5 (d) Format, size, channel meaning

| property | value | evidence |
|---|---|---|
| format | `DXGI_FORMAT_R8G8B8A8_UNORM` (EFormat `6` → DXGI `28`) | `141e937e2` store `6` at desc+0x38 + `RD3D-RTT-DEFINITIONS.md:214` |
| kind | plain 2D (`2`), no depth (`0`), no cube | `141e937d0` + desc default from `FUN_141d06890` |
| size | island WorldSize × WorldSize (cells) | `FUN_141dbe800(island, WSx, WSy)` → `0x141e93760` |
| mips | not set by the descriptor (no mip field) | `RD3D-RTT-DEFINITIONS.md` §5 note |
| channels | `R` = hide grid, `G` = remove grid, `B` = delete grid, `A` = blocking grid | `constants.fxh:271-275` |
| water reads | `.a` (blocking) bilinear clamp, LOD 0 | `water_ocean.fx:109-111`, `water_physical_waves.fx:223`, `water_effects.fx:203` |

**Grid producer (the thing that fills it).** `csPropVisibilityUpdate` (`prop_visibility.fx:30-54`)
reads a structured buffer of

```
struct PropVisibilityObject { uint2 Position; uint Action; };   // 12 bytes
```

and for each record writes `1.0` or `0.0` at `(Position.x, cPropVisibilityTexHeight - Position.y - 1)`
into the grid selected by `Action`: `0/1` = set/clear **R**, `2/3` = **G**, `4/5` = **B**, `6/7` = **A**.
`cbPropVisibility` carries only `{uint cPropVisibilityTexHeight; uint cPropVisibilityObjectCount;}`
(`:8-12`). So the four source grids are per-frame, action-list driven, and flipped in Y — which is why
the water's `texCoordsVis` uses `1.0 - z * cTerrainSize.w`.

**Where the actions come from** (gameplay): the prop-grid command family `PROPGRID_MODIFY`,
`PROPGRID_ASSIGN_PROPSET`, `PROPGRID_CHUNK_REMAINING_CAPACITY`, `PROPGRID_GET_PROP_AT`
(`0x1451e5de0…0x1451e5e58`) and the prop-grid class string `PropGrid` (`0x145210010`) mark the
gameplay side that owns the grids. The exact function that appends records to `cPropVisibilityObjects`
is **UNKNOWN** (see §1.9).

### 1.6 Is any of this in the installation?

**No file supplies these maps.** They are class-9 (engine-generated) render targets:

* the four grids are computed from per-frame object records by `csPropVisibilityUpdate`;
* the blurred map is the 3×3 blur of those grids into RTT index 20, created in code (`0x141e93760`);
* scan: `inventory\strings.tsv` (110,261 raw-scanned strings) contains 17 prop-visibility names, all
  of them exe-side resource/shader/buffer names — no `.dds`/`.ctt`/`prop_visibility*` file name;
  `reference\shaders\1800` (156 files, 2,284,401 bytes) declares only the five `shared Texture2D`
  names above. There is no `prop_visibility*.dds` anywhere in the shipped asset lists.

### 1.7 A faithful port needs

1. A `WS × WS` **`R8G8B8A8_UNORM`** target (+ optionally four `R8_UNORM` grids), `WS` from the island's
   own world size — never a constant, never the back-buffer size.
2. Per-frame object records: `{uint2 Position; uint Action}` 12 B, position in cell coordinates, Y
   flipped by `height - 1 - y` at write time. Records come from the props the viewer already places
   (`Dx12Viewer.Props.cs`), classified hide/remove/delete/**blocking** — the four channels are *not*
   interchangeable; only **A** may drive the water.
3. The 3×3 Gaussian (`0.05/0.11/0.22/…`, normalised) with texel = `1/WS`, then bilinear clamp sample
   at `(x/WS, 1 - z/WS)` in the water shader.
4. Until the record source exists, keep the `NOT FOUND` wording but **change the reason**: the map is
   not missing from the installation, it is an engine-generated target whose *input list* is gameplay
   state (class 9, not class 10).

### 1.8 UNKNOWN (with scan)

| item | scan performed |
|---|---|
| pass id / frame scheduler of the two techniques | `refs` on the vtable slot `0x145206ff0` (0 refs outside `.pdata`), on `0x1451f4948`, on the name strings (single refs each); class vtable dumped (76+ slots, no name strings); `DefineRenderPassIO` stores numeric indices only |
| function that appends `PropVisibilityObject` records | no `PVA_*` strings exist; `cPropVisibilityObjects` has one reference (`0x141e9065d`, the relink); `PropVisibilityObjectBuffer` one reference (creation). A pointer-based writer would not match a string search — **not an absence claim** |
| mip count of index 20 | no mip field is written at `0x141e93760`; the descriptor default comes from `FUN_141d06890` |

---

## 2. `cWaveHeightsFFT`

### 2.1 "No consumer in the shipped surface" — **confirmed**

Exhaustive scan of all shipped effects: 156 files (`.fx` + `.fxh`), 2,284,401 bytes under
`reference\shaders\1800`. Occurrences of `cWaveHeightsFFT`:

| site | role |
|---|---|
| `constants_water.fxh:81` | `shared Texture2D cWaveHeightsFFT;` (declaration) |
| `water_ocean.fx:1019` | `psOceanWaveHeightsBlur` reads it — **the chain reading its own ping-pong** |
| `water_ocean.fx:1026` | commented out |

No other shipped effect, and no water surface shader, reads it. `water_ocean.fx` never samples its own
`OceanWaveHeightsBlur_2` output. So the viewer's statement "no shipped surface reads it" is **correct**
and can stay — the value of this section is *what does* consume it.

### 2.2 The chain, from the shipped effect

`water_ocean.fx:1319-1359`, techniques 4/5/6 of that effect (source order — the `.fxo` technique order
was not re-read here, so treat the numbers as *inferred from the source order*: `WaterFFT_TriStrip`=0,
`WaterFFT_TriList`=1, `OceanGradients`=2, `OceanGradients2`=3, **`OceanWaveHeightsDownsample`=4,
`OceanWaveHeightsBlur_1`=5, `OceanWaveHeightsBlur_2`=6**, `InitWaveHeightMap`=7, `UpdateWaveSpectrumCS`=8,
`FftCS1`=9, `FftCS2`=10, `OceanFFTWrapUp`=11):

```
technique OceanWaveHeightsDownsample { RenderTarget = R16F; Topology = TriList; VertexLayout = PostEffectVertex; ... }
technique OceanWaveHeightsBlur_1     { RenderTarget = R16F; ... psOceanWaveHeightsBlur(float2(1,0), 1.0); }
technique OceanWaveHeightsBlur_2     { RenderTarget = R16F; ... psOceanWaveHeightsBlur(float2(0,1), 1.1); }
```

* downsample reads `cFFTLargeWavesStaging` (the FFT wrap-up output, `.y` height, displaced by
  `.xz * cDisplacementScale * cUVScale`) — `:966-971`;
* both blur passes read `cWaveHeightsFFT` (`.x`) with a 35-tap Gaussian, `texelSize = 1/FFT_MAP_SIZE_DIV`
  (`:1007-1027`); `Blur_2` multiplies by `1.1`;
* each writes an `R16_FLOAT` target.

### 2.3 The engine instantiates it, and the pass graph names the outputs

`FUN_141d1bc80` (the water-FFT module's relink, 3,922 B) walks the effect's binding tables
(`param_2+0x108…+0x110`, `+0x138…+0x140`) and stores each resolved binding into the module object:

```
141d1c07e  LEA <0x1451f6c90 "cWaveHeightsFFT">      ; cWaveHeightsFFT
141d1c130: *(longlong *)(param_1 + 0x40) = <binding>          ; the chain's SRV slot
(same pattern for cFFTLargeWavesStaging 0x1451f6c58 -> +0x48, fftHt/fftDxyz/fftGradients0/1, cSrcOmega ...)
```

So the engine *does* hold a binding for it — the effect is compiled and its SRVs are bound.

The render-graph side names the chain's targets. `FUN_141c398e0` (the 12,129-byte
`DefineRenderPassIO` table) registers, through `0x141c3db80`:

```
762 |  FUN_141c3db80(param_1,0x10,&uStack_6e8,3,0x16,0,&UNK_1451e41b8)   ; "waveHeightsStaging"
754 |  FUN_141c3db80(param_1,0x10,auStack_488,4,4,0,&UNK_1451e4198)      ; "waveHeights0"
755 |  FUN_141c3db80(param_1,0x10,&uStack_628,4,4,0,&UNK_1451e4188)      ; "waveHeights1"
```

with the neighbouring pass nodes `"Water FFT simulation"` (`0x1451e3ec0`), `"Physical waves simulation"`
(`0x1451e3ea0`), `"Ocean water rendering"` (`0x1451e40b0`) and the sibling resources `prevSpray`
(`0x1451e41b0`), `physWavesCur/Next` (`0x1451e3e78/0x1451e44f8`). The names live in the same string
cluster as `fftOmega/fftH0/fftTemp/fftHt/fftDxyz/fftGradients0/1`, i.e. the water-FFT module's own
resource namespace.

⇒ `cWaveHeightsFFT` = the `waveHeights0/1` ping-pong pair, and its final reader is
**`waveHeightsStaging`** — a CPU readback staging target. This **refutes** "no consumer" at the engine
level: the consumer is a readback, not a surface.

The readback exists concretely: `FUN_141d16800` creates a **ring of 5 staging textures** named
`"OceanSimulator WaveHeightStagingTexture"` (`utf16 0x1451f6530`, referenced at `0x141d16895`) via
`CreateTextureFromResourceDesc(_DAT_1462bc750, &desc, &name, 0)`, after loading the two small-wave
volumes `data/graphics/effects/water/waves_small_xz.dds` (`0x1451f6580` → `+0x170`) and
`waves_small_y.dds` (`0x1451f64d0` → `+0x178`). The ring lives at `oceanSim+0x1d0` with the count at
`+0x1d8` (the loop runs until the count reaches 5).

### 2.4 Format and size

* **Format: `R16_FLOAT`** — the technique's `RenderTarget = R16F` (`:1321/1335/1349`) is the only
  format statement anywhere for these targets; the shader reads `.x` only and writes a scalar.
* **Size: UNKNOWN.** `FFT_MAP_SIZE`/`FFT_MAP_SIZE_DIV` are the only size inputs the shader has
  (`:1009`, `texelSize = 1.0 / FFT_MAP_SIZE_DIV`), and "Downsample" implies a smaller map than the
  512² FFT, but no executable store of a width/height for `waveHeights0/1` was decoded: the pass-graph
  registration (`0x141c3db80` at line 754/755) carries a resource spec whose fields were not decoded,
  and the targets are not created by any RTT index (the `RTT_*` table has no wave-heights entry).
  **Do not assume 512² or 128²**; a port must either recover the spec or print the size as unknown.

### 2.5 Gameplay: camera height / buoyancy

* The staging ring (`FUN_141d16800`) is a GPU→CPU path — a staging texture whose only use is a mapped
  read. It is created by the **ocean simulator** object, the same object that owns the small-wave
  volumes, so heights reach gameplay code, not the surface.
* What reads the mapped heights: **UNKNOWN**. The binary has no `GetWaterHeight`/`Buoyancy`/`WaterLevel`
  API strings (scan of the string inventory for `aterHeight|WaterLevel|Buoyanc` returns only
  `cUnderwaterHeightMap`, `cUnderwaterHeightTex`, `WaterLevelColorConfig`, `WaterLevelColor`), and the
  gameplay query functions are not log-named, so no symbol identifies them.

### 2.6 A faithful port needs

1. Keep the *surface* honest: `water_ocean.fx` never reads `cWaveHeightsFFT`, so **not binding it to the
   water pass is correct** — the current omission text should say "no shipped surface reads it"
   (verified) rather than "engine-generated target", or say both.
2. If the FFT chain is run at all, run it into an `R16_FLOAT` ping-pong and treat the output as a
   **readback-only** product; the viewer has no gameplay to consume it, so it can stay unbuilt — but
   the reason must be "no consumer in this program", not "not in the installation".
3. The 35-tap Gaussian weights and `scaleCorrection` are shipped (`:985-1005`, `:1343/1357`) — if a
   future feature (e.g. a debug height probe) needs it, use them verbatim.

### 2.7 UNKNOWN (with scan)

| item | scan performed |
|---|---|
| target size of `waveHeights0/1` | pass-graph spec at `0x141c3bxxx` not decoded field by field; no `RTT_*` index; no width/height immediate found in `FUN_141d1bc80`, `FUN_141d1a460`, `FUN_141d1cbe0` (1,449 B and neighbours decompiled, filtered for the chain fields) |
| who maps the 5 staging textures | `refs` on `0x1451f6530` (1 site: creation); no name for a readback/`Map` function; not an absence claim |
| gameplay reader of the heights | no API strings; gameplay functions unnamed |

---

## 3. `cWindDirection` / `cWindStrength` into `cbPerFrame`

### 3.1 The fill (confirmed at instruction level)

`PackPerFrameConstants` (`0x141e678a0`, a namescan symbol) is called by `UpdateFrameConstants`
(`0x141e670d0`) at `0x141e67152`, and the wind block is three loads plus three stores:

```
141e67fe1  MOVSS XMM3,dword ptr [RDX + 0x28]     ; wind strength
141e67fe6  MOVSS XMM6,dword ptr [RDX + 0x2c]     ; direction x
141e67feb  MOVSS XMM7,dword ptr [RDX + 0x30]     ; direction y
141e67ff3  MOVSS dword ptr [RDI + 0xf8],XMM6     ; cbPerFrame + 0xf8  cWindDirection.x
141e67ffb  MOVSS dword ptr [RDI + 0xfc],XMM7     ; cbPerFrame + 0xfc  cWindDirection.y
141e68003  MOVSS dword ptr [RDI + 0x100],XMM3    ; cbPerFrame + 0x100 cWindStrength
```

`RDX` is `UpdateFrameConstants`' own second argument, passed through unchanged; the function is a
virtual method (vtable slot `0x1451f4948`) with no byte-scan callers, so the *call site* that supplies
`RDX` was not resolved.

### 3.2 The live-weather object and its defaults

`_DAT_1462bc7c8` is the weather-state singleton: `FUN_141e73650` allocates it and assigns
`_DAT_1462bc7c8 = param_1` (only write site, `0x141e7374f` — the sole `MOV [rip+…],reg` among 41
references), then initialises exactly the fields the packer reads:

```
/* FUN_141e73650 */  *(u64 *)(param_1 + 0x24) = 0;              ; +0x28 = 0.0  wind strength
                     *(u64 *)(param_1 + 0x2c) = 0x3f800000;     ; +0x2c = 1.0, +0x30 = 0.0  direction (1,0)
```

`BlendWeatherIntoAmbient` (`0x141e74050`, namescan symbol) treats the same global as the weather
contribution: it reads `*(float*)(_DAT_1462bc7c8 + 0xc)` and `+8` (`:27`, `:32`) and blends them into
the ambient render state (`param_2`, rain/wetness at `+0xb04/+0xb0c`), then calls `FUN_141e74d10`
with the accumulated intensity.

⇒ The object is **live runtime state**, not a settings record. Its constructor value is a labelled
unit vector `(1,0)` with strength 0 — exactly what the viewer currently writes, but the viewer's value
is a *stand-in* and the engine's `(1,0)/0` is only the first frame.

### 3.3 What shipped data can supply (the rules, not the value)

**`WeatherFeature` (GUID 140832)** — `reference\AnnoAssets\Anno1800\output_xml_anno1800\WeatherFeature\140832 - [ WeatherFeature ].xml`,
per preset:

```xml
<Wind>
  <ChangeInterval>900000</ChangeInterval>                      <!-- ms -->
  <ChangeIntervalRandomDeviation>300000</ChangeIntervalRandomDeviation>
  <BlendInterval>120000</BlendInterval>
  <MaxDirectionChange>90</MaxDirectionChange>                  <!-- degrees -->
</Wind>
```

**`RealWindFeature` (GUID 142552, `RealWindBalancing`)** — `...\RealWindFeature\142552 - [ RealWindBalancing ].xml`:

```xml
<RealWindEnabled>0</RealWindEnabled>   <WindLow>0.5</WindLow>   <WindLull>1</WindLull>   <WindMax>1.2</WindMax>
<FalloffStart>-0.1</FalloffStart>      <RealWindRandBase>0.05</RealWindRandBase>
<RealWindRandAdd>0.007</RealWindRandAdd>
<RealWindStreamRelation>0.25</RealWindStreamRelation>  <RealWindStreamWidth>0.7</RealWindStreamWidth>
<RealWindStreamStrength>0.95</RealWindStreamStrength>
```

So the direction is a **random walk**: every 900 s ± 300 s pick a new heading within
`±MaxDirectionChange` (90°) and blend over `BlendInterval` (120 s); the strength oscillates between
`WindLow`/`WindLull`/`WindMax` with the random base/add terms (all of that only when
`RealWindEnabled`, which is **0** in the shipped balance — so the shipped game keeps the preset's
constant strength and only rotates the direction).

**No shipped file holds a fixed wind vector.** `<WindDirection>` exists only in
`WorldMapConfig\500475` (`45`, a sailing-map heading) and `MinimapScene\500204`; the ambient settings
have no wind direction at all (grep over `reference\AnnoAssets` for `<WindDirection>` /
`<WindStrength>`: 4 hits, none in `ambientsettings`).

### 3.4 Do not confuse the two wind strengths

| constant | source | value | consumer |
|---|---|---|---|
| `cWindStrength` (cbPerFrame `+0x100`) | live weather state `+0x28` | animated, ctor 0.0 | prop/vegetation sway, `cAccumulatedWind` |
| `cWaveWindSpeed` (cbHeightMapInit) | ambient `<WindStrength>` `CAmbientSettings+0xb2c` | `1.111000` in `moderate_01.xml:74` | FFT spectrum init (`water_ocean.fx:1042`, `a=WaveAmplitude`, `v=cWaveWindSpeed`) |

The two are different scalars from different producers. A port that feeds `1.111` into
`cbPerFrame.cWindStrength` is wrong even though the number is shipped.

### 3.5 A faithful port needs

1. Keep the value generated, and say so: `cWindDirection`/`cWindStrength` are **class 9** (engine
   runtime state). A file-derived substitute is a defect.
2. To be faithful, generate them with the shipped rules: strength from
   `<RealWindFeature>` bounds (`WindLow/Lull/Max` + `RealWindRandBase/Add`), direction from
   `<WeatherFeature><Wind>` (`ChangeInterval ± Deviation`, `BlendInterval`, `MaxDirectionChange`),
   starting from `(1,0)` / `0.0` as the ctor does. All four numbers are data, not viewer constants.
3. Cross-check the two lanes the viewer already has: the ambient `<WindStrength>` must feed the FFT
   init only.

### 3.6 UNKNOWN (with scan)

| item | scan performed |
|---|---|
| the function that advances the direction/strength each frame | the weather class's update is a vtable method; `UpdateFrameConstants` callers = 0 by byte scan (virtual); `funcs` for `Wind` returns only `*Window*` matches; `funcs Weather` returns only `BlendWeatherIntoAmbient`. Not an absence claim: a method reached through the class vtable would not be a named string |
| identity `RDX` (packer) == `_DAT_1462bc7c8` | inferred: same field triple, same initialisation, same module; the call site of `UpdateFrameConstants` is unresolved |

---

## 4. `cWaterQuality` (bounded — time-limited)

* **Shader semantics (shipped, confirmed):** it is a 0..1 split between polluted and clean water:
  `baseWaterColorDeep = lerp(POLLUTED_WATER_DEEP_COLOR, cWaterColorDeep, cWaterQuality)`,
  same for shallow and absorption, and `fresnelPower = lerp(50.0, 3.5, cWaterQuality)`
  (`ENGINE-WATER.md:281,327-329`; `constants_water.fxh`/`water_ocean.fx:39-41,346-347`).
* **It is in `cbPerFrame`** (`constants.fxh:205`, field list in `ENGINE-SHADER-FAMILIES.md:216`), i.e.
  it is *not* part of the `cbWater` block that the ambient `<Water>` record fills.
* **It is not an ambient region field.** The ambient `<Water>` → `CAmbientSettings` map is
  `+0xb2c WindStrength, +0xb30 WaveAmplitude, +0xb34 WaveChoppiness, +0xb38 WaveSize,
  +0xb3c WindDamping, +0xb40 WaveSeed, +0xb44 ViewDepth, +0xb48 LightDepth, +0xb4c Absorption,
  +0xb50 CausticsIntensity, +0xb54 WaterColorDeep, +0xb60 WaterColorShallow`
  (`RENDER-FEATURE-INVENTORY.md:640-644`) — there is no water-quality slot, so it is **not** the
  `<CausticsIntensity>`-style region lane.
* The capture reads `1.0`, and `CAPTURE-CROSSREF-1800.md:79` itself labels that value `clean` — the
  "clean" end of the lerp and the identity for the fresnel blend.
* **Which writer feeds it: UNKNOWN.** Prior work already lists it as unresolved
  (`ANNO1800-WATER-CONSTANTS-TRACE.md` §5.2) and this session adds no producer. The two candidates
  remain (a) a graphics-quality tier scalar, (b) a gameplay pollution state; nothing found
  distinguishes them.
* A port must print `NOT FOUND` for it and use the shader's own identity (1.0 = clean), as
  `INVENTED-AUDIT.md:335` already requires.

---

## 5. Cross-cutting corrections for the viewer

1. **`cPropBlurredVisibilityTex` is not "NOT FOUND because no writer exists".** It has a writer, a
   format, a size and a documented meaning; what is missing in the viewer is the *input list*
   (`PropVisibilityObject` records), which is gameplay state. Reclassify as class 9 + a reimplementation
   task, and print the size rule (`WS` from the island, not the back-buffer).
2. **`cWaveHeightsFFT`'s "no consumer" is correct but incomplete.** It is read by the blur chain and by
   a CPU staging readback (`waveHeightsStaging`, 5-texture ring), never by a shipped surface. Its size
   remains UNKNOWN and must not be assumed.
3. **Wind is runtime state with data-driven rules**, not a missing constant. Feeding a labelled unit
   vector is defensible today only because the engine's own first frame is `(1,0)`; the honest fix is
   to generate it from `<WeatherFeature><Wind>` + `<RealWindFeature>` and label it class 9.
4. The two wind strengths (`cWindStrength` vs `cWaveWindSpeed`) must not be merged.
