# Engine eye adaptation (auto-exposure) — rd3d

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Scope: how Anno 1800's renderer derives `cExposureBuffer[0]`, which `posteffect_aa_bloom.fx`
multiplies into the HDR frame before bloom and tone mapping, and how the viewer reproduces it behind
`--eye-adaptation` (§4.1).

Every claim below is either a shipped-shader `file:line` or an `exe 0x…` address plus the line that
proves it. Anything I could not prove is in the UNKNOWN list at the end — do not fill those in with
plausible numbers.

---

## 0. Verdict in one paragraph

The engine ships the whole algorithm as HLSL (`data/shaders/fx/eye_adaptation.fx`, extracted copy at
`%TEMP%\opencode\shaders-src\data\shaders\fx\eye_adaptation.fx`) and runs it as three compute passes
on a **64-bin log2-luminance histogram**: per-tile histogram → merge → calculate exposure. Exposure is
`clamp(0.18 / 2^avgLogLuminance, cMinExposure, cMaxExposure)`, then optionally blended toward the
previous frame with a time-based exponential. The result is written to `cExposureOut[0]`, which is the
same GPU buffer the post-effect chain binds as `cExposureBuffer`. **Nothing is data-driven by name in
the exe** — the twelve `cbHistogram` fields are copied from a runtime settings object at
`CRenderEngine+0x338…+0x358`, and the numeric values of the nine settings fields are now
**recovered**: `FUN_141e83f50`, the `CPostEffectManager` constructor, writes them as immediates into
the object it stores at `DAT_1462bc780` (`0x141e8417f–0x141e841cc`, §3.3) — min `−12.0`, max `4.0`
(range 16), filter `0.5`/`0.9`, exposure clamp `1.0`/`2.1`, `cProgressive` true, speeds `1.0`/`0.8`.
The runtime gate is treated as **OFF**: the only byte-wide store to the gate byte
`CRenderEngine+0x330` in the whole image is the constructor's `MOV byte [RDI+0x330],0` at
`0x141e8416e` (§2.6). The viewer implements the full compute chain and defaults
`cUseEyeAdaptation` to 0 to match (§4.1).

---

## 1. Where the code is

| what | address | proving line |
|---|---|---|
| `CPostEffectRenderer` singleton | `0x1462bc690` | `141ee8792: MOV RDX,qword ptr [0x1462bc690]` |
| render-engine settings object | `0x1462bc780` | `141ee879c: MOV RAX,qword ptr [0x1462bc780]` |
| live ambient/game state | `0x1462bc7d0` → `+0x4d60` | `141ee89cc: MOV RCX,qword ptr [RAX + 0x4d60]` |
| function that installs vtable `0x1451fc600` (and clears `DAT_1462bc690`) | `0x141d9e510` | xrefs `141d9e524`, `141d9e52b` → `0x1451fc600`; decompiled `*param_1 = &PTR_FUN_1451fc600` |
| renderer init (pfx chain + eye adaptation) | `0x141d9e580` | calls `0x141d9f4c0` then `0x141d9f240` (corpus `renderer.c:265387`, `:265435`) |
| **eye-adaptation resources created** | `0x141d9f240` | loads `L"data\shaders\fx\eye_adaptation.fx"` (corpus `renderer.c:265753`) |
| resize / tile-count update | `0x141d9f0b0` | corpus `renderer.c:265711-265722` |
| resource binding for the 3 passes | `0x141ee70c0` | resolves `cImageTex`, `cPerTileHistogramsOut/In`, `cMergedHistogramOut/In`, `cExposureOut`, `cbHistogram` (corpus `renderer.c:483664-483876`) |
| **the dispatch — writes `cbHistogram`, dispatches 3 techniques** | `0x141ee8780` | §3.3, §3.4 |
| caller of the dispatch (post-effect frame setup) | `0x141ee6030` | corpus `renderer.c:483128` `FUN_141ee8780(param_1)`; called via thunk `0x141c39880` |
| **`CPostEffectManager` constructor — writes the nine constants + gate byte** | `0x141e83f50` | self-names via `FUN_14004f460(puVar1,"CPostEffectManager",0x12)`; object stored into `DAT_1462bc780` at `0x141e84132`/`0x141e8421c`; immediates `0x141e8417f–0x141e841cc` (§3.3) |

`0x141ee8780` is the function the viewer's omission is about: it is the only writer of the
`cbHistogram` constant buffer (`0x40` bytes) and the only dispatcher of the three
`eye_adaptation.fx` techniques.

---

## 2. The algorithm (shipped HLSL — strongest evidence)

`data/shaders/fx/eye_adaptation.fx`

### 2.1 Luminance and binning — `:52-64`

```hlsl
float GetLuminance(float3 col) { return dot(col, LUMINANCE_CHANNEL_WEIGHTS); }   // :52-55
float logLuminance = log2(GetLuminance(col));                                   // :59
uint bin = uint(float(HISTOGRAM_NUM_BINS) * saturate((logLuminance - cHistogramMin) / cHistogramRange)); // :61
```
Weights, `data/shaders/include/constants_eye_adaptation.fxh:17`:
`LUMINANCE_CHANNEL_WEIGHTS float3(0.299, 0.587, 0.114)`.

Constants, `constants_eye_adaptation.fxh:10-15`:
`HISTOGRAM_NUM_BINS 64`, `HISTOGRAM_TILE_SIZE 32`, `NUM_TILES_PER_GROUP 1024`,
`HISTOGRAM_VIS_OFFSET 16`.

### 2.2 Pass 1 — per-tile histogram (`csPerTileHistogram`, `:68-123`)

`[numthreads(32,32,1)]`; one group per 32×32 screen tile; each thread `InterlockedAdd`s its pixel's
bin into a `groupshared uint histogram[64]` (`:48`, `:107`); thread 0 writes the 64 bins to
`cPerTileHistogramsOut[tileIndex*64 + i]` (`:113-122`). Source pixel is
`cImageOffset + dtID.xy` (`:88`) — i.e. the histogram covers the *cropped* image rect, not the whole
render target.

### 2.3 Pass 2 — merge (`csMergeHistograms`, `:127-149`)

`[numthreads(1024,1,1)]`; sums the per-tile bins into `cMergedHistogramOut[64]` (`:144-147`).

### 2.4 Pass 3 — exposure (`csCalculateExposure`, `:153-250`)

```hlsl
const uint numSamples = cImageSize.x * cImageSize.y;                       // :156
uint filterSamplesMin = uint(round(float(numSamples) * cHistogramFilterMin)); // :158
uint filterSamplesMax = uint(round(float(numSamples) * cHistogramFilterMax)); // :159
const float binDelta = cHistogramRange / float(HISTOGRAM_NUM_BINS);        // :165
// walk bins ascending, discard the darkest filterSamplesMin samples, keep at most
// filterSamplesMax of the rest, weight the bin centre:                          :173-212
float binAverage = cHistogramMin + (float(i) + 0.5) * binDelta;            // :204
avgLogLuminance += binAverage * float(binSamples);                         // :207
avgLogLuminance *= 1.0 / max(float(numUsedSamples), 1.0);                  // :215
const float targetLuminance = 0.18;                                        // :219
float exposure = targetLuminance / (exp2(avgLogLuminance));                // :221
exposure = clamp(exposure, cMinExposure, cMaxExposure);                    // :223
if (cProgressive) {                                                        // :226
    float lastExposure = cExposureOut[0];                                  // :229
    float adaptSpeed = (exposure > lastExposure) ? cAdaptationSpeedDown
                                                 : cAdaptationSpeedUp;     // :230
    exposure = lastExposure + (exposure - lastExposure)
             * (1.0 - exp(-cDeltaTime * adaptSpeed));                      // :233
}
cExposureOut[0] = exposure;                                                // :237
```

Two consequences worth stating explicitly, because they decide how much the viewer must implement:

1. **The blend has the target as its fixed point.** `:233` is `x ← last + (target-last)·k` with
   `k = 1-e^{-dt·speed} ∈ (0,1)`. After convergence `exposure == target`. So for a *static* screenshot
   the engine's steady-state value equals the single-frame evaluation of `:221-223` — `cDeltaTime`,
   `cAdaptationSpeedUp` and `cAdaptationSpeedDown` do **not** change a still image. They only matter
   for an animated viewer.
2. `cProgressive == 0` (`:226`) makes the engine write the instantaneous value, i.e. exactly `:221-223`.

The `VISUALIZE_HISTOGRAM` block (`:239-249`, enabled only by `#define VISUALIZE_HISTOGRAM` at
`constants_eye_adaptation.fxh:24`, which is commented out) additionally writes `[1]` filterMin,
`[2]` filterMax, `[3]` average, `[4]` current exposure and `[16+i]` the bars. In the shipped build the
only meaningful element is `[0]`.

### 2.5 How the value reaches the pixel — `data/shaders/fx/posteffect_aa_bloom.fx`

```
constants_posteffect.fxh:75   shared StructuredBuffer<float> cExposureBuffer;
constants_posteffect.fxh:61   int cUseEyeAdaptation;      // inside cbuffer cbPostEffect
posteffect_aa_bloom.fx:175-182  bright pass:  if (cUseEyeAdaptation) colorSample.rgb *= cExposureBuffer[0];
posteffect_aa_bloom.fx:339-345  (MSAA bright path, same multiply)
posteffect_aa_bloom.fx:407-414  final combine: color.rgb *= cExposureBuffer[0];
posteffect_aa_bloom.fx:489-493  histogram visualisation (compiled out in the shipped build)
```

Order inside the final combine pass: exposure multiply (`:412`) → bloom lerp (`:419-444`) →
`max(color,0)` (`:447`) → `cDarkeningFactor` (`:461`) → `LinearToGamma` (`:465`) →
`color.rgb *= cExposure` (`:473`, the *ambient* `<Exposure>` factor, a different uniform) →
`ToneMappingLite` (`:477`) → `FixBanding` (`:486`).

So the engine's pipeline is **exposure → bloom → tonemap**, and `cExposure` is a separate, later
factor: it is the ambient document's `<Exposure>` (`data/config/engine/ambientsettings/local/*.xml:86`,
values `0.45…0.93`; the reader stores it at ambient-settings `+0xb70`, corpus `renderer.c:64948`
`FUN_140090960(param_2,"Exposure",param_1 + 0xb70)`), declared at `constants.fxh:139` as
"A simple factor in (0, ...) range applied to the final color (before any kind of tone mapping)".
The viewer's post tail applies `cExposure` + `ToneMappingLite` (`Dx12Viewer.cs:1351-1354`), and
multiplies by `cExposureBuffer[0]` at `:1325` only when `--eye-adaptation` enables
`cUseEyeAdaptation`.

`DISABLE_EYE_ADAPTATION` is a compile-time define; with it present the shader removes the multiply
(`posteffect_aa_bloom.fx:175`, `:407`). The default define initializer and its limitation are
established in §2.6 below.

### 2.6 Define initialization and runtime gate — static evidence

The define initializer `FUN_141e98260` checks its supplied shader-define list for
`DISABLE_EYE_ADAPTATION`. The stack bytes it constructs spell that exact ASCII key, and the global
at `0x14520b8b0` contains `DISABLE_EYE_ADAPTATION\0` (read-only string bytes). It calls
`FUN_141db4800` to test for an existing key; when absent, it calls `FUN_141e997c0` with that key and
integer `1` (`0x141e98c63-0x141e98c70`). `FUN_141e997c0` formats the integer and inserts the key/value
through `FUN_141db46f0`. The initializer is called by `FUN_141d2da50` and `FUN_141d581e0` after their
`FX_VERSION` setup (`renderer.c:189103`, `218854`). This proves the default behavior of those
initializer paths, not the final define list used by the `posteffect_aa_bloom.fx` instance; that
effect-specific connection remains untraced.

The runtime `cUseEyeAdaptation` writer is `FUN_141ee6030` (called via thunk `0x141c39880`). At
`renderer.c:483123-483129` it dispatches the histogram chain `FUN_141ee8780` only when
`*(char*)(DAT_1462bc780 + 0x330) != 0` **AND**
`(*(byte*)(*(longlong*)(DAT_1462bc7d0 + 0x4d60) + 0x30) & 1)`; else `uVar18 = 0`
(`cUseEyeAdaptation` off). It writes the value to `cbPostEffect+0x80`
(`renderer.c:483145-483151`). Instruction checks:

```
0x141ee6092  CMP byte ptr [RAX + 0x330], R12B
0x141ee60a2  TEST byte ptr [RAX + 0x30], 0x1
0x141ee60ab  CALL 0x141ee8780
0x141ee6171  MOV dword ptr [RDI + 0xd0], R14D
```

Which value the gate byte `+0x330` actually holds — store scans over the whole image:

- **Byte-wide stores to `+0x330`: exactly ONE** — the constructor's `MOV byte [RDI+0x330],0` at
  `0x141e8416e` (a byte-pattern scan for `C6 87 30 03 00 00` → 1 hit).
- Dword stores exist: `0x141ee0a59` in `FUN_141ee09a0` writes `0x3f800000`; `0x141ee1133` in
  `FUN_141ee0ae0` writes `0x3f800000` or copies (`*(float*)(puVar38+1)` / `&DAT_0000000c`);
  `0x141c39ad5` in `FUN_141c398e0`. But the char gate reads the **low byte**, which is 0 for
  `1.0f`; the float-copy sources are unresolved (§6.2).

Conclusion: the shipped gate as char is 0 unless a float copy with a nonzero low byte occurs
(unresolved) → treat as **OFF**, with this scan as the stated basis.

The histogram constants themselves are recovered (§3.3). The viewer implements the full compute
chain, defaults `cUseEyeAdaptation` to 0 to match this gate, and seeds its exposure buffer with 1.0
by copy like `0x141d9f240` (§4.1).

---

## 3. The CPU side

### 3.1 Buffers, sizes and the initial value — `0x141d9f240`

| member | content | proving line (corpus `renderer.c`) |
|---|---|---|
| `+0x100` | `eye_adaptation.fx` effect object | `:265753-265756` `FUN_141e9b9b0(…, L"data\shaders\fx\eye_adaptation.fx", …)` |
| `+0x108` | per-tile histogram SB, `numTilesX*numTilesY*0x100` bytes | `:265762` `iStack_88 = numTilesX*numTilesY*0x100`; `:265766` name `"Posteffect per tile histograms buffer"` |
| `+0x110` | merged histogram SB, `4<<6 = 0x100` bytes = 64 bins | `:265772` `iStack_88 = iVar5 << 6` (iVar5 = 4); `:265775` name `"Posteffect merged histogram buffer"` |
| `+0x118` | exposure SB, **`0x140` bytes = 80 floats**, zero-filled, `[0] = 1.0f` | `:265781` `iStack_88 = 0x140`; `:265786` `FUN_1443d5968(0x140)`; `:265790` memset; `:265792` `*puStack_78 = 0x3f800000`; `:265795` name `"Posteffect exposure buffer"` |

`80 floats = 16 (VIS offset) + 64 (bins)` matches `HISTOGRAM_VIS_OFFSET 16` and
`HISTOGRAM_NUM_BINS 64` exactly — independent confirmation that `[0]` is the exposure and `[16..79]`
are the debug bars.

### 3.2 Tile grid and crop — `0x141d9f0b0`

```
:265711  iVar7 = (int)((float)width  * *(float *)(DAT_1462bc780 + 0x334));   // × resolution scale
:265712  iVar6 = (int)((float)height * *(float *)(DAT_1462bc780 + 0x334));
:265714  *(int *)(param_1 + 0x128) = iVar7;      // cImageSize.x
:265715  *(int *)(param_1 + 0x12c) = iVar6;      // cImageSize.y
:265716  *(int *)(param_1 + 0x120) = (width  - iVar7) / 2;  // cImageOffset.x
:265717  *(int *)(param_1 + 0x124) = (height - iVar6) / 2;  // cImageOffset.y
:265718  fVar8 = (float)FUN_14499c1dc((float)iVar7 * DAT_14550d504);  // ceil(w/32)
:265719  *(int *)(param_1 + 0x130) = (int)fVar8;  // cNumTiles.x
:265720  fVar9 = (float)FUN_14499c1dc((float)iVar6 * DAT_14550d504);  // ceil(h/32)
:265722  *(int *)(param_1 + 0x134) = (int)fVar9;  // cNumTiles.y
```

`DAT_14550d504 = 0x3d000000 = 0.03125 = 1/32` (read from the project) — the CPU side of
`HISTOGRAM_TILE_SIZE 32`. `FUN_14499c1dc` is `ceilf` (it is also used for the merge-group count at
`141ee8b39`, where ceiling is the only sensible rounding).

### 3.3 The `cbHistogram` write — `0x141ee8780`, instruction by instruction

The struct is built on the stack at `R13+0x138` (`141ee8901: LEA R15,[R13 + 0x138]`) and uploaded as
**64 bytes** (`141ee8a31: MOV R8D,0x40`, `141ee8a3d: CALL qword ptr [RAX + 0x48]`), which matches the
cbuffer declared at `eye_adaptation.fx:9-30` byte for byte.

| cbuffer field (`eye_adaptation.fx`) | source | proving instruction |
|---|---|---|
| `cImageOffset` (uint2) | `[singleton+0x120]` | `141ee890f-141ee8916` `MOV RAX,[RSI+0x120]; MOV [R15],RAX` |
| `cImageSize` (uint2) | `[singleton+0x128]` | `141ee8919-141ee8920` `MOV [R13+0x140],RAX` |
| `cNumTiles` (uint2) | `[singleton+0x130]` | `141ee8927-141ee892e` `MOV [R13+0x148],RAX` |
| `cHistogramMin` | `[engine+0x338]` | `141ee8935` `MOV EAX,[RCX+0x338]; MOV [R13+0x150],EAX` |
| `cHistogramRange` | `[engine+0x33c] − [engine+0x338]` | `141ee8942-141ee8952` `MOVSS XMM0,[RCX+0x33c]; SUBSS XMM0,[RCX+0x338]; MOVSS [R13+0x154],XMM0` |
| `cHistogramFilterMin` | `[engine+0x340]` | `141ee895b-141ee8961` |
| `cHistogramFilterMax` | `[engine+0x344]` | `141ee8968-141ee896e` |
| `cMinExposure` | `[engine+0x348]` | `141ee8975-141ee897b` |
| `cMaxExposure` | `[engine+0x34c]` | `141ee8982-141ee8988` |
| `cProgressive` | `[engine+0x350] != 0` | `141ee8991-141ee899a` `CMP byte ptr [RCX+0x350],AL; SETNZ AL; MOV [R13+0x168],EAX` |
| `cAdaptationSpeedUp` | `[engine+0x354]` | `141ee89a1-141ee89a7` |
| `cAdaptationSpeedDown` | `[engine+0x358]` | `141ee89ae-141ee89b4` |
| `cDeltaTime` | `(float)[ambient+0x3c] / 1000.0` | `141ee89cc` `MOV RCX,[RAX+0x4d60]`; `141ee89d3` `MOV EAX,[RCX+0x3c]`; `141ee89d6` `CVTSI2SS`; `141ee89db` `DIVSS XMM0,[0x14550df10]` (=`1000.0f`) |

Note the sign convention on the range: the engine stores **min and max** of the log-luminance range and
passes `max − min` as `cHistogramRange`. `cHistogramMin` is a log2 value (the shader does
`log2(luminance) - cHistogramMin`).

`RCX` at `141ee8935` is `[0x1462bc780]`, set at `141ee879c` and confirmed by the decompiler's
`*(float *)(DAT_1462bc780 + 0x338)` (corpus `renderer.c` in `FUN_141ee8780`).

#### 3.3.1 The values — constructor tail (recovered; Ghidra project `ghproj_anim`, disposable copy)

`FUN_141e83f50` is `CPostEffectManager`'s constructor: it self-names via
`FUN_14004f460(puVar1,"CPostEffectManager",0x12)`, and the object is stored into `DAT_1462bc780` —
the settings object this section reads — by the stores at `0x141e84132` / `0x141e8421c`. Its tail,
immediately before `ret`, writes the nine `cbHistogram` inputs as immediates:

| offset | address | instruction | value | cbuffer field |
|---|---|---|---|---|
| `+0x338` | `141e8417f` | `MOV dword [RDI+0x338],0xc1400000` | `−12.0` | `cHistogramMin` |
| `+0x33c` | `141e84189` | `MOV dword [RDI+0x33c],0x40800000` | `4.0` | `cHistogramMax` (range = max − min = 16) |
| `+0x340` | `141e84193` | `MOV dword [RDI+0x340],0x3f000000` | `0.5` | `cHistogramFilterMin` |
| `+0x344` | `141e8419d` | `MOV dword [RDI+0x344],0x3f666666` | `0.9` | `cHistogramFilterMax` |
| `+0x348` | `141e841a7` | `MOV dword [RDI+0x348],0x3f800000` | `1.0` | `cMinExposure` |
| `+0x34c` | `141e841b1` | `MOV dword [RDI+0x34c],0x40066666` | `2.1` | `cMaxExposure` |
| `+0x350` | `141e841bb` | `MOV byte  [RDI+0x350],0x1` | `true` | `cProgressive` |
| `+0x354` | `141e841c2` | `MOV dword [RDI+0x354],0x3f800000` | `1.0` | `cAdaptationSpeedUp` |
| `+0x358` | `141e841cc` | `MOV dword [RDI+0x358],0x3f4ccccd` | `0.8` | `cAdaptationSpeedDown` |

The gate byte is written by the same tail: `141e8416e MOV byte [RDI+0x330],0` (§2.6).

Corroboration: the three readers of these offsets — `0x141ee66a0`, `0x141ee68f0`, `0x141ee6af0` —
were decompiled and contain **zero stores** to them; a byte-pattern scan of the immediate pair over
403,488,768 bytes → **0 other hits**. The earlier failed scans (§6.1) missed the writer because the
stores are register-relative to the constructor's `this` (`RDI`), before the object is reachable
through the global.

### 3.4 The three dispatches — same function

```
141ee8aba  CALL 0x141cdd150 (R12, 0)              ; technique 0 = ComputePerTileHistograms
141ee8af7  MOV R8D,[RSI+0x134]                    ; numTilesY
141ee8b01  MOV EDX,[RSI+0x130]                    ; numTilesX
141ee8b07  CALL qword ptr [RAX+0xc8]              ; Dispatch(numTilesX, numTilesY, 1)

141ee8b1d  MOV EAX,[RSI+0x134] / IMUL EAX,[RSI+0x130]   ; numTiles
141ee8b31  MULSS XMM0,[0x14550d45c]               ; × 0.0009765625 = 1/1024
141ee8b39  CALL 0x14499c1dc                       ; ceil(...)
141ee8b8f  CALL qword ptr [RAX+0xc8]              ; Dispatch(ceil(numTiles/1024), 1, 1)

141ee8bc7  MOV EDX,0x2                            ; technique 2 = CalculateExposure
141ee8c44  CALL qword ptr [RAX+0x28]              ; begin pass on the exposure pass object
141ee8c4b  MOV EDX,0x1 / MOV R9D,EDX / MOV R8D,EDX
141ee8c63  CALL qword ptr [RAX+0xc8]              ; Dispatch(1, 1, 1) — numthreads(1,1,1)
```

`0x14550d45c = 0x3a800000 = 0.0009765625 = 1/1024` — the CPU side of
`NUM_TILES_PER_GROUP 1024`. The one-group-per-tile and one-thread-for-exposure geometry is exactly
what the HLSL `[numthreads(...)]` attributes at `:68`, `:127`, `:153` require.

The histogram source is the frame colour target: `141ee87b1: MOV RBP,[RAX+0x48]` (engine object +0x48),
`141ee8836: MOV RDX,[RBP+0x8]`, bound to slot 0 as `cImageTex` (`141ee8857: CALL [RAX+0x10]`).
*Inferred*: that target is the pre-post HDR colour buffer; the exact format/identity was not dumped.

---

## 4. The exposure the viewer computes

The viewer renders one still frame, so per §2.4 the temporal blend is a no-op at steady state. The
compute chain — **build the 64-bin histogram of the frame the viewer already has, and evaluate
`eye_adaptation.fx:158-223` with the recovered settings (§3.3)** — is implemented in
`src/IslandEditor.Viewer` (§4.1). The multiply belongs *before* bloom and before `cExposure`
(`posteffect_aa_bloom.fx:412` vs `:473`), so it is not folded into the tonemap step. The derivation
each part follows:

1. **Placement** — the exposure multiplies scene rgb in the combine pass, before `cExposure` and
   `ToneMappingLite` (`posteffect_aa_bloom.fx:412` → `:473` → `:477`).
2. **Gate** — the multiply is behind `cUseEyeAdaptation` (`posteffect_aa_bloom.fx:175-182`,
   `:407-414`), which the shipped constructor leaves 0 (§2.6); `--eye-adaptation` is what enables it.
3. **Luminance** — `dot(rgb, (0.299, 0.587, 0.114))` (`constants_eye_adaptation.fxh:17`), then
   `log2` (`eye_adaptation.fx:59`).
4. **Binning** — `bin = clamp(floor(64 * saturate((log2Lum - cHistogramMin) / cHistogramRange)), 0, 63)`
   (`:61`; the shader's `min(bin, 64)` at `:63` is an off-by-one guard, use 63).
5. **Filtering + average** — the shader's exact loop (`eye_adaptation.fx:173-215`), which is *not* a
   simple percentile clip; reproduce it literally:

   ```
   filterMin = round(numSamples * cHistogramFilterMin)     // :158
   filterMax = round(numSamples * cHistogramFilterMax)     // :159
   binDelta  = cHistogramRange / 64                        // :165
   kept = 0; sum = 0
   for i in 0..63:                                         // :173
       n = histogram[i]
       drop = min(n, filterMin); n -= drop
       filterMin -= drop; filterMax -= drop                // :187-188  both budgets shrink
       n = min(n, filterMax)                               // :190
       filterMax -= n                                      // :199
       kept += n
       sum  += (cHistogramMin + (i + 0.5) * binDelta) * n  // :204-207
   avg = sum / max(kept, 1)                                // :215
   ```

6. **Exposure** — `clamp(0.18 / exp2(avg), cMinExposure, cMaxExposure)` (`:219-223`).
7. **Do not** implement the temporal blend for stills; if the viewer ever animates, the exact update is
   `:229-233` with `cDeltaTime` in **seconds** (the engine divides the millisecond frame delta by
   `1000.0`, §3.3).
8. `cUseEyeAdaptation` is conditionally set by `FUN_141ee6030` (§2.6), and the shipped gate is
   treated as **OFF**: the only byte-wide store to `CRenderEngine+0x330` in the whole image is the
   constructor's `MOV byte [RDI+0x330],0` at `0x141e8416e` (a byte-pattern scan for `C6 87 30 03 00 00` → 1 hit),
   and the dword stores that also touch the offset write `1.0f` — whose low byte, the byte the char
   gate reads, is 0 — or unresolved float copies (§2.6, §6.2). The viewer defaults
   `cUseEyeAdaptation = 0` to match; `--eye-adaptation` sets 1 (§4.1).

How each input moves the number — all nine are now recovered constructor immediates (§3.3), so this
records which values matter, e.g. if a live process ever disagrees:

| input | effect on `cExposureBuffer[0]` |
|---|---|
| `cHistogramMin`, `cHistogramRange` | **large**: they set the binning window; a wrong window moves `avg` by whole stops |
| `cHistogramFilterMin`, `cHistogramFilterMax` | **small** on a normal island frame, **large** on frames with a big dark/bright area (sky, night) |
| `cMinExposure`, `cMaxExposure` | only when the clamp bites (very bright/dark frames) |
| `cProgressive`, speeds, `cDeltaTime` | **none** for a still frame (§2.4) |

The compute chain and the gate are implemented (§4.1). The constants are constructor immediates with
addresses (§3.3), not invented numbers; the shipped gate evaluates OFF (§2.6), so the post-effect
multiply stays disabled by default until `--eye-adaptation` is passed.

### 4.1 What the viewer implements (`src/IslandEditor.Viewer`)

- `EyeAdaptationSettings.cs` — carries the nine constants, each with its constructor address from
  §3.3 as provenance.
- `Dx12Viewer.cs` — builds the compute chain:
  - `EyePerTileShaderSource` / `EyeMergeShaderSource` / `EyeExposureShaderSource` compiled to
    **4 compute PSOs**.
  - Buffers: a `0x140`-byte default-heap exposure buffer seeded with `1.0` by copy like
    `0x141d9f240` (§3.1); per-tile histogram `ceil(w/32)·ceil(h/32)·64` uints; merged histogram
    64 uints, cleared by an extra dispatch; a 64-byte `cbHistogram` upload reproducing
    `0x141ee8780`'s `MOV R8D,0x40` field-for-field (§3.3), with `cDeltaTime = +inf` — the
    steady-state statement of step 7: the blend reaches the single-frame target in one step.
  - Dispatch order: `csClear` → `csPerTileHistogram(tilesX, tilesY)` →
    `csMergeHistograms(ceil(tiles/1024))` → `csCalculateExposure(1)` — the geometry of §3.4.
  - The chain is inserted between the water passes and the bloom chain;
    `posteffect_aa_bloom.fx:412` reads `cExposureBuffer[0]` (§2.5).
  - `cUseEyeAdaptation = 0` by default, matching the shipped gate (§2.6); `--eye-adaptation`
    sets 1.
  - The screenshot path copies `cExposureBuffer[0]` to a readback buffer and prints it.

---

## 5. Reading the real constants — primary source, and sanctioned live cross-check

The **primary source is static**: the constructor tail at `0x141e8417f–0x141e841cc` (§3.3). The nine
values are immediates in the exe; a live process is no longer **required**.

The live-read recipe below remains the sanctioned cross-check. The values live in the settings
object at `CRenderEngine` (global `0x1462bc780`, image base `0x140000000`, so **RVA `0x62bc780`**).
`ReadProcessMemory` is the method AGENTS.md allows; never attach a debugger inside the render loop.

```
base      = module base of Anno1800.exe            (image base 0x140000000)
engine    = *(uint64*)(base + 0x62bc780)           // DAT_1462bc780
cHistogramMin          = *(float*)(engine + 0x338)
cHistogramMax          = *(float*)(engine + 0x33c)   // range = max - min
cHistogramFilterMin    = *(float*)(engine + 0x340)
cHistogramFilterMax    = *(float*)(engine + 0x344)
cMinExposure           = *(float*)(engine + 0x348)
cMaxExposure           = *(float*)(engine + 0x34c)
cProgressive           = *(uint8*)(engine + 0x350)
cAdaptationSpeedUp     = *(float*)(engine + 0x354)
cAdaptationSpeedDown   = *(float*)(engine + 0x358)

ambient   = *(uint64*)(base + 0x62bc7d0)           // DAT_1462bc7d0
state     = *(uint64*)(ambient + 0x4d60)
frameMs   = *(uint32*)(state + 0x3c)               // cDeltaTime = frameMs / 1000.0
```

The engine also keeps a CPU shadow of the 64 exposure-buffer bytes: `0x141ee8780` copies them twice
(`141ee8a57-141ee8aa2`) — once into the mapped GPU pointer and once into the buffer object's own copy
(`puVar9 = *(undefined8 **)plVar8[lVar23 + 9]` in the decompiled body). I did **not** resolve the
offset of that slot inside the buffer object, so read the nine `cbHistogram` inputs above rather than
trying to peek at `cExposureBuffer[0]` directly.

---

## 6. RESOLVED and UNKNOWN — with the scans

### 6.1 RESOLVED — the nine `cbHistogram` constants (former UNKNOWN item 1)

The writer was found: `FUN_141e83f50`, `CPostEffectManager`'s constructor (Ghidra project
`ghproj_anim`, disposable copy). It self-names via `FUN_14004f460(puVar1,"CPostEffectManager",0x12)`;
the object is stored into `DAT_1462bc780` by the stores at `0x141e84132`/`0x141e8421c`; the tail,
immediately before `ret`, writes the nine inputs as immediates (`0x141e8417f–0x141e841cc`; address +
instruction per field in §3.3):

```
cHistogramMin        = −12.0     cHistogramMax        = 4.0   (range = max − min = 16)
cHistogramFilterMin  =   0.5     cHistogramFilterMax  = 0.9
cMinExposure         =   1.0     cMaxExposure         = 2.1
cProgressive         =  true     cAdaptationSpeedUp   = 1.0   cAdaptationSpeedDown = 0.8
```

Corroboration: the readers `0x141ee66a0` / `0x141ee68f0` / `0x141ee6af0` were decompiled and contain
zero stores to those offsets; a byte-pattern scan of the immediate pair over 403,488,768 bytes → 0 other
hits. The earlier failed scans (corpus grep for `DAT_1462bc780 + 0x3(38|3c|…|58)`; all 46
`xrefs_to 0x1462bc780` decompiled; instruction scan of `0x141c00000…0x141e00000`, 482,700
instructions) missed it because the stores are register-relative to the constructor's `this`
(`RDI`), before the object is reachable through the global. The by-name scans stay valid: the fields
are **not** parsed from any shipped XML (byte scan for `EyeAdaption`, `Histogram`, `MinExposure`,
`cUseEyeAdaptation`, … → 0 hits).

This also settles the former item 2, the `EyeAdaptionMaxExposure` lead:
`src/IslandEditor.Core/Games/EngineGlobals.cs:8,20` reads a field named
`EyeAdaptionMaxExposure`, but `cMaxExposure` is the constructor immediate `2.1` at `0x141e841b1`,
and that string exists neither in the exe (byte scan above) nor in any shipped XML checked
(`data/config/engine/**` in `file.db`). `EngineGlobals.EyeAdaptionMaxExposure` stays an unproven
lead and must not be wired into the renderer on the strength of its name.

### 6.2 UNKNOWN — not found, with the scan that failed

1. **The float-copy source feeding the dword at `CRenderEngine+0x330` in `FUN_141ee0ae0`** — and
   thus whether any session turns the char gate on. Scan: a byte-pattern scan for `C6 87 30 03 00 00` over the
   whole image → HITS=1, the constructor's zero-write at `0x141e8416e` only. Dword stores exist
   (`0x141ee0a59` in `FUN_141ee09a0` writes `0x3f800000`; `0x141ee1133` in `FUN_141ee0ae0` writes
   `0x3f800000` or copies from `*(float*)(puVar38+1)` / `&DAT_0000000c`; `0x141c39ad5` in
   `FUN_141c398e0`), but the gate reads the low byte, which is 0 for `1.0f`; the float-copy sources
   were not resolved. Treat the shipped gate as OFF (§2.6).
2. **The session-state bit writer at `ambientState+0x30`** — the second gate condition
   `(*(byte*)(*(longlong*)(DAT_1462bc7d0+0x4d60)+0x30) & 1)` (§2.6). The writer was not located in
   the code paths examined; the live process values were not observed.
3. **`FUN_141e98260`'s effect-specific define path** — the final define set for
   `posteffect_aa_bloom.fx`. The initializer adds `DISABLE_EYE_ADAPTATION=1` when the key is absent
   from its input define list (§2.6, `0x141e98c63-0x141e98c70`), but the effect-specific compile
   path and any pre-existing override have not been traced. If the define is present, the shader has
   no exposure multiply; do not assume that this initializer controls every effect.
4. **Identity/format of the histogram source target** (`CRenderEngine+0x48`, bound as `cImageTex`
   at `141ee8836-141ee8857`). That it is the pre-post HDR colour buffer is *inferred*, not dumped.
5. **MSAA define.** Whether the engine compiles `eye_adaptation.fx` with `MSAA_ENABLED`
   (`:32-36,90-103`) was not determined. For a 1-sample viewer it is irrelevant.

---

## 7. Re-verify

```powershell
# 1. the algorithm (shipped source, extracted from file.db / rda)
notepad $env:TEMP\opencode\shaders-src\data\shaders\fx\eye_adaptation.fx
notepad $env:TEMP\opencode\shaders-src\data\shaders\include\constants_eye_adaptation.fxh

# 2. the dispatch and the cbHistogram write (one PyGhidra session, disposable copy)
$env:ANNO_LOCK_WAIT = '180'
.\tools\annore\ghidra.ps1 decomp 141ee8780            # writes cbHistogram, dispatches 3 techniques
.\tools\annore\ghidra.ps1 disasm 141ee8900 141ee8b40  # the 12 field copies + 0x40 upload + dispatch
.\tools\annore\ghidra.ps1 decomp 141d9f240            # buffer creation (0x140-byte exposure buffer)
.\tools\annore\ghidra.ps1 decomp 141d9f0b0            # tile grid, crop, numTiles = ceil(size/32)

# 3. the constants and the gate byte — constructor tail, primary source (§3.3, ghproj_anim)
.\tools\annore\ghidra.ps1 decomp 141e83f50             # CPostEffectManager constructor
.\tools\annore\ghidra.ps1 disasm 141e8416e 141e841d0   # gate byte +0x330 + the nine immediates
# byte-wide stores to +0x330: a byte-pattern scan for C6 87 30 03 00 00 -> 1 hit
# (the retired AnnoTool had a findbytes command; ghidra.ps1 has no byte-search subcommand)

# 4. cross-check against a live process (§5) — no longer required for the constants
python tools\annore\live_read.py   # §5 address list
```
