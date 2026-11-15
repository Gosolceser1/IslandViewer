# Ocean FFT — what its output is, where the world scale is applied, and why our far field has no slope

Game: **Anno 1800** (`Anno1800.exe`, image base `0x140000000`). Scope: the ocean FFT
(`csInitWaveHeightMap` → `csUpdateWaveSpectrum` → six radix stages → `csOceanFFTWrapUp` →
`csOceanGradients(2)`) and the two places the surface consumes it (`vsWaterFFT`/`psWaterFFT`).
Anno 117 is out of scope (deferred, different pass).

Date: 2026-11-13. Documentation only: no source changed, nothing built. Every claim below is
`0xADDR` + the instruction, `file:line` in an extracted shipped file, or a measurement whose
command is in §7; anything else is marked **INFERRED** / **UNKNOWN**.

Method: `tools\annore\ghidra.ps1 --project ghproj_fft` (a private clone of the symbol-annotated
`ghproj_anim`, made because the shared project was locked). `const` for literals, `verify` for
instructions, `decomp` for the call shape, `fsearch` for aligned constants. The project has no
analysed listing (`info`: *analysis none*), so `refs` is **unusable in this project** — it returned
`0 reference(s)` for `0x14550d46c` and `0x14550ded0`, both of which are demonstrably read by
instructions (`0x141dab2c5`, `0x141dab301`). No absence claim below rests on `refs`.

---

## 0. Answer in one page

1. **`1e-8` is a spectrum-amplitude scale, applied exactly once, on the CPU**, to the document's
   `<WaveAmplitude>`: `0x141d1834b MULSS XMM0, dword ptr [0x14550d410]` → `0x141d18353 MOVSS [RBX+0x14]`
   = `cbHeightMapInit.cWaveAmplitude`. It is neither a height scale nor applied twice: every multiply
   in the five shipped compute functions is accounted for (§1.3), and the only other scale in the
   chain is `cChoppyScale` on the `.xz` lanes.
2. **5e-9 is correct.** With `a = 5e-9` the shipped spectrum produces a height field of
   **±150 FFT units** (rms ≈ 40) and a gradient map of **±18 (rms ≈ 2.5)**. Both numbers are
   measured twice, independently: the shipped bytecode running in our own port (§3.2) and a
   numeric reproduction of the shipped formulas (§3.3). They agree within the expected spread.
3. **One texel of `cOceanGradients*` holds the 2-texel central difference of the height field, in
   FFT units** — not a normal, not a unit slope, and **not multiplied by `cDisplacementScale`**
   (`water_ocean.fx:880`, `:920`). `psWaterFFT` divides it by `cTexelLengthX2` (`:282`), which is
   *exactly the same 2 texels expressed in FFT units* (`= 2·patch/512 = 16`, `0x141dab2c1`–`0x141dab2d1`).
   The normal is therefore **scale-free and dimensionally closed**; no factor is missing at `:282`.
4. **The world-unit scale is applied in one place only — the displacement path**: `cDisplacementScale`
   (= desc `+0x4`, `0x141dab33a`) in `functions_water.fxh:81`, `:99`, `water_ocean.fx:145`, `:967`,
   and the vertex displacement `:160`. The gradient/normal path never sees it. Measured consequence:
   the geometry moves ±0.6 unit while the shading normal carries the full 9° slope — the sea is
   *deliberately* almost flat geometrically and detailed in shading.
5. **Inside 320 world units the slope must come from the gradient maps; beyond it the FFT contributes
   exactly zero, by design.** `blendFactor = AbsPow(saturate((320 − dist2D)/285), 4)` (`:135-136`) and
   `grad = lerp(perlin, grad, blendFactor)` (`:268`): at 320 units the FFT term is multiplied by 0.
   What is left at distance is the **perlin gradient** (`:260-268`, shipped texture statistics in
   §3.4: 3.2° rms slope), and nearer than that the *mip-filtered* gradient map.
6. **Our measured state: the FFT works near and dies at the horizon.** A/B frame diff with
   `ISLAND_NO_WATER_FFT=1` (§3.5): near water changes by up to **116/255** on 18.8 % of pixels;
   the water band at the top of the same frame changes by **max 1/255**. So the port is not missing
   an amplitude factor — the far field gets no slope because (a) `:268` hands over to perlin at
   320 units, and (b) the mip-selected sample of a zero-mean gradient field is 0.
7. **The one shipped-state difference we can act on** is the sampler: the engine reads the
   *large-wave* gradient with `cAnisoWrapSampler` (`:249`, `DEFINESAMPLER(…ANISOTROPIC…, s8)`
   `constants.fxh:358`, `MaxAnisotropy = MAX_ANISOTROPY = 8` `defines.fxh:241`, `:38`), and we read it
   with our isotropic `waterWrap` (`MaxAnisotropy = 1`, `WaterPass.cs:549`). At a grazing view the
   isotropic LOD follows the view axis and destroys the across-view detail, which is exactly the
   large-wavelength slope. §5 gives the two-line change. **It will not restore a slope at 1 km** —
   nothing can, the shipped shader has none there (item 5) — the horizon needs the reflection / sky
   path (`WATER-CROSS-REFERENCE.md` H7), which is where the engine's far water gets its structure.

---

## 1. The spectrum: what the FFT computes and every constant that feeds it

### 1.1 Declaration and fill site

`shared cbuffer cbHeightMapInit` — `constants_water.fxh:62-70`:
`cOceanPatchLength, cWaveAmplitude, cWaveWindSpeed, cWaveWindDamping, cWaveMinSize, uint cWaveSeed`.

Filled by `FUN_141d18260` into a 0x18-byte block (`param_5+0x10..+0x24`):

```
141d1833f  LEA R15,[RBX + 0x10]                 ; cbHeightMapInit base = block + 0x10
141d18343  MOV [R15],EAX                        ; +0x00 cOceanPatchLength
141d18346  MOVSS XMM0, dword ptr [RSI + 0x4c]  ; <WaveAmplitude> preset (OceanSim +0x4c)
141d1834b  MULSS XMM0, dword ptr [0x14550d410] ; x 1e-8      <- THE ONE SPECTRUM SCALE
141d18353  MOVSS dword ptr [RBX + 0x14], XMM0  ; +0x04 cWaveAmplitude
141d18358  MOV EAX,[RSI + 0x58] / 141d1835b MOV [RBX+0x20],EAX   ; +0x10 cWaveMinSize
141d1835e  MOV EAX,[RSI + 0x54] / 141d18361 MOV [RBX+0x1c],EAX   ; +0x0c cWaveWindDamping
141d18364  MOV EAX,[RSI + 0x50] / 141d18367 MOV [RBX+0x18],EAX   ; +0x08 cWaveWindSpeed
141d1836a  MOV EAX,[RSI + 0x5c]                                  ; +0x14 cWaveSeed
141d1836d  LEA ECX,[RAX + RAX*0x4] / 141d18370 ADD ECX,ECX       ;   x10
141d18372  MOV dword ptr [RBX + 0x24],ECX
```

`0x14550d410` decodes to `9.99999993922529e-09` (`const`). It sits inside a pool of unrelated tiny
constants — `0x14550d40c = 1e-12`, `0x14550d410 = 1e-8`, `0x14550d414 = 1e-7`,
`0x14550d418 = 2^-23`, `0x14550d41c = 5e-7`, `0x14550d420 = 2^-20` — so the *address* proves nothing
by itself; `0x141d1834b` is the evidence. (`ENGINE-WATER-IMPL.md` §3.3 reached the same instruction;
this document re-read it, because that doc's §12.3 also notes the presets themselves are code
literals handed in by `FUN_141ec2550`, with the document values arriving through the
`WATER_SET_DESC_FFT` message → `OceanSim_SetDescFFT 0x141c65b50`.)

### 1.2 The Phillips spectrum as shipped (`functions_water.fxh:330-350`, `water_ocean.fx:1032-1078`)

| term | shipped line | value / form |
|---|---|---|
| amplitude `a` | `:340` | `cWaveAmplitude` = `<WaveAmplitude> × 1e-8` (0.5 → **5e-9**) |
| gravity | `constants_water.fxh:11` | `GRAV_ACCEL 981.0` — the comment says **cm/s²** |
| wind speed `v` | `:340` | `cWaveWindSpeed` = `<WaveSize>` = **850** (code default 900) |
| `l = v²/g` | `:333` | 736.5 (in the length unit of `1/K`) |
| `w = l/minWaveSize` | `:336` | `736.5/1000 = 0.7365` |
| directional damping | `:344` | `cWaveWindDamping` = **0.3**, applied when `K·W < 0` |
| wave vector | `:1050-1051` | `K = (i − 256)·2π/4096`, i ∈ [0,512) → \|K\| ≤ 0.3927, **512² modes** |
| `φ = sqrt(Phillips)` | `:1053` | `phil = sqrt(phillips)` |
| gaussian | `functions_water.fxh:307-326` | TEA hash (`functions.fxh:645`), `% cWaveSeed`, seed **130** |
| `H(0)` | `:1058-1059` | `phil · Gauss(...) · HALF_SQRT_2` (0.7071068) |
| dispersion | `:1077` | `ω = sqrt(GRAV · \|K\|)` |
| time | `:1095` | `sincos(ω · cWaveTime / **0.13**)` |
| `H(t)` | `:1098-1099` | `h0(k)e^{iωt} + h0(−k)e^{−iωt}` |
| `Dx, Dy` | `:1116-1117` | `(ht.y·kx, −ht.x·kx)` and `(ht.y·ky, −ht.x·ky)` with `k` normalised |
| wrap-up | `:1206-1211` | `dx = Dx.x·sign·cChoppyScale`, `dy = Ht.x·sign`, `dz = Dy.x·sign·cChoppyScale`, `w = 1` |

This is the classic Tessendorf/NVIDIA `CSFFT512x512` formulation with a JONSWAP-free Phillips
spectrum. **There is no JONSWAP term anywhere in the water shaders** (scan: `grep -i jonswap`
over `fx/water_ocean.fx`, `fx/water_physical_waves.fx`, `fx/water_inland_water.fx`,
`include/functions_water.fxh`, `include/constants_water.fxh` → 0 hits); the two shaping factors are
the `K·W` squared directional term and the `exp(−K²w²)` short-wave damping.

### 1.3 `1e-8` is applied once — the scale audit of the chain

Every multiplication in the five compute functions, and what it is:

| line | expression | is it a scale? |
|---|---|---|
| `:1050-1051` | `K = (i − dim/2)·(2π/patch)` | geometry of the spectrum |
| `:1058-1059` | `phil · Gauss · HALF_SQRT_2` | `HALF_SQRT_2` normalises the two real gaussians; not a height scale |
| `:1077` | `GRAV · \|K\|` | dispersion |
| `:1095` | `ω·t/0.13` | phase clock |
| `:1114-1117` | `kx·rsqr_k` etc. | unit-vector normalisation |
| `:1206-1208` | `· sign · cChoppyScale` | horizontal only (`.xz`); `dy` is *not* scaled |
| `csOceanGradients(2)` `:880-891`, `:920-931` | `* cGridLen * 0.45` on `Dx/Dy` only | Jacobian fold metric; **not** on `gradient` |

So: **one spectrum scale (`1e-8`), one horizontal choppiness scale (`cChoppyScale`), one artist fold
constant (`0.45`) — nothing else.** The inverse transform itself is unnormalised: none of
`csRadix008A_1`, `csRadix008A_2`, `csOceanFFTWrapUp` divides by N (§3 verifies the resulting
magnitude in both directions, which is what makes this a measurement rather than a reading).

---

## 2. What each map holds, and where the world-unit scale is applied

### 2.1 `cLargeWaveDisplacementMap` (`csOceanFFTWrapUp`, `:1196-1212`)

`float4(dx, dy, dz, 1)` = (choppy x, **height**, choppy z) — all three in the **same FFT unit as
`cWaveAmplitude`**. The checkerboard `sign_correction` is the FFT's `cos(π(m1+m2))` phase, not a
sign convention to be "fixed".

### 2.2 `cSmallWaveGradientMap` / `cLargeWaveGradientMap` (`csOceanGradients`, `:852-932`)

```hlsl
// water_ocean.fx:879-880 (comment is the engine's own)
// Do not store the actual normal value. Using gradient instead, which preserves two differential values
float2 gradient = {-(displaceRight.y - displaceLeft.y), -(displaceFront.y - displaceBack.y)};
cDstDataTex[dtID.xy] = float4(gradient, 0, fold * fold);
```

One texel = the **central difference of the height channel over two texels, in FFT units**. Not a
normal, not a slope, no `cDisplacementScale`, no division by the sample distance. `.a` = `max(1−J,0)²`
(Jacobian fold; the only consumer is the sub-surface scatter at `:561` and the foam crests in
`water_physical_waves.fx:155-156`).

### 2.3 The consumer (`psWaterFFT`, `:248-282`)

```hlsl
248 float4 gradientSmall = SAMPLETEXTURE2D_UPSCALED(cSmallWaveGradientMap, cLinearWrapSampler, input.TexCoord.xy);
249 float4 gradientLarge = SAMPLETEXTURE2D_UPSCALED(cLargeWaveGradientMap, cAnisoWrapSampler,  input.TexCoord.xy);
251 float4 gradient = lerp(gradientSmall, gradientLarge, waterDepth);
268 grad = lerp(perlin, grad, blendFactor);
269 grad *= (0.5 + AbsPow(waterInfos.r, 0.1) * 0.5);
282 float3 normal = normalize(float3(grad.x, cTexelLengthX2 * (1.0 + roughnessNoise), grad.y));
```

MATCHES in `Shaders/Water.hlsl:231-247`, `:440`. (`SAMPLETEXTURE2D_UPSCALED` = `SampleBias(…, cUpscaleMipBias)`,
`defines.fxh:208`; `cUpscaleMipBias` is 0 for the main scene, so `Sample` is the same operation.)

### 2.4 The unit identity that closes the normal (the answer to "is a factor missing?")

`cTexelLengthX2` is computed at `0x141dab2c1..0x141dab2d1`:

```
141dab2c1  MOVSS XMM0, [RDX]              ; desc+0x00 = cOceanPatchLength (4096)
141dab2c5  MULSS XMM0, [0x14550d46c]      ; x 0.001953125 = 1/512  (FFT_MAP_SIZE is 512)
141dab2cd  ADDSS XMM0, XMM0               ; x 2  -> two texels
141dab2d1  MOVSS [RDI+0xac], XMM0         ; -> 16
```

and the gradient is the difference between the texels at `±1 texel` (`:860-863`). So numerator and
denominator are **the same quantity in the same unit** — a 2-texel height difference over a 2-texel
distance. `normal` is a unit normal by construction, independent of `cDisplacementScale`, of the
metre question, and of the amplitude; only the *ratio* Δh/Δx matters, and both come out of the same
map. **Nothing belongs between `grad` and `cTexelLengthX2`.**

### 2.5 Where the world scale *is* applied

| site | expression | effect |
|---|---|---|
| `functions_water.fxh:81` | `return displacement * cDisplacementScale;` | `GetFFTWaveDisplacement` |
| `functions_water.fxh:99` | `return displacement * cDisplacementScale;` | `GetFFTWaveHeight` |
| `water_ocean.fx:145` | `perlin *= cDisplacementScale * wavesBlockedByBuildings;` | far-field height |
| `water_ocean.fx:160` | `posLocal.xyz += displacement.xyz * shallowFac * shallowFac;` | the vertex move |
| `water_ocean.fx:967` | `displacement *= cDisplacementScale * cUVScale;` | FFT unit → **uv** for the height blur |
| `water_ocean.fx:129` | `uvCoords = posLocal.xz * cUVScale + cUVOffset;` | world → map uv |

`cDisplacementScale` is not a literal in the fill function: it is copied from the ocean descriptor
(`0x141dab33a MOV dword ptr [RDI+0xe0],ECX`, `ECX = [desc+0x4]`) and `cUVScale` is derived from it
(`0x141dab2e0`/`0x141dab2e5`/`0x141dab2fc` → `1/(patch · dispScale)`, stored `0x141dab309`).
**Consequence:** the geometry is displaced by `h/256` while the shading normal uses `h` against a
2-texel baseline in the same FFT unit. The sea's *shape* is ~flat by design; its *look* is the
gradient. That is the whole point of the two different denominators, and it is why a viewer that has
the gradient maps but no displacement can still look exactly like the game.

---

## 3. Measurements

### 3.1 The literals (`const`, all first-hand)

| address | value | used at |
|---|---|---|
| `0x14550d410` | `9.99999993922529e-09` | `0x141d1834b` (amplitude ×1e-8) |
| `0x14550d46c` | `0.001953125` = 1/512 | `0x141dab2c5` (texel length) |
| `0x14550ded0` | `512.0` | `0x141dab301` (`cGridLen = 512/patch`) |
| `0x14550d868` | `1.0` | `0x141daaf95` (the 1 in `1/(patch·dispScale)`) |
| `0x14550d520` | `0.04` | `0x141daaff8` (caustics offset clock) |
| `0x14550da78` | `2.2` | `0x141dab0ba` (`pow(colour, 2.2)`) |

### 3.2 The shipped bytecode running in our own port (`ISLAND_WATER_FFT_READBACK=1`)

Command in §7. The chain is the game's own fxo (`…4a957e53….fxo`, 8 compute pipelines), so these are
the engine's numbers, not a transcription:

```
readback final 3-plane scratch H(t)   min -157.75  max 157.125        (post-FFT height, 512^2)
readback cLargeWaveDisplacementMap    min (-165.875,-157.75,-66.06,1) max (144,140.25,74.69,1)
readback cLargeWaveGradientMap  L0    min (-15.03,-11.31,0,0)         max (17.91,9.81,0,1.584)
readback cSmallWaveGradientMap  L0    min (-15.45,-10.29,0,0)         max (16.05,12.27,0,1.485)
```

### 3.3 An independent reproduction of the shipped formulas

`%TEMP%\opencode\fft_scale.py` (numpy; `csInitWaveHeightMap` + `csUpdateWaveSpectrum` + an
unnormalised 2-D inverse DFT + `csOceanGradients2`'s central difference + `:282`):

| amp | wind | t | rms h | max\|h\| | mean\|grad\| | p99\|grad\| | tilt std | tilt p99 |
|---|---|---|---|---|---|---|---|---|
| 5e-9 | 850 | 0 | 39.2 | 116.6 | 2.23 | 7.10 | 5.34° | 23.9° |
| 5e-9 | 850 | 10 | 42.5 | 129.6 | 2.43 | 6.91 | 4.93° | 23.4° |
| 5e-9 | 850 | 37.5 | 40.9 | 103.4 | 2.51 | 6.39 | 4.71° | 21.8° |
| 3.5e-9 | 850 | 0 | 32.8 | 97.5 | 1.86 | 5.94 | 4.53° | 20.4° |

(The `3.5e-9` rows are the exe's *code default* `<WaveAmplitude> 0.35`, i.e. what the engine would use
with no document; they are 0.7× the document value, as expected for a linear-in-`a` spectrum.)

Reproduction vs readback: max|h| 103–130 vs 157, mean|grad| 2.2–2.5 vs L0 extremes ±18 (a max, not a
mean). Same order, two independent paths → **the FFT output magnitude is established, and it is
plenty.**

### 3.4 The shipped far-field texture (`data/graphics/effects/noise/perlin_noise.dds`)

Extracted with `RdaConsole read`; measured with `%TEMP%\opencode\perlin_stat.py` (D3DFMT 113 =
A16B16G16R16F, 64×64, mip 0):

```
.R  rms 0.15875   .G rms 0.15749   .B 0   .A (height) rms 0.38692
|.xy| of one texel : rms 0.2236  p99 0.4649  max 0.6216
three octaves x cPerlinGradient (2.0,2.2,2.6) -> |grad| ~ 0.88 -> atan(0.88/16) = 3.16 deg
```

So the shipped **far-field** slope (`:268` output) is ≈ 3.2° rms against the FFT's ≈ 8.9°
(`atan(2.5/16)`): the horizon is meant to be about 3× smoother than the near field, not flat.

### 3.5 Is the FFT actually in the frame? A/B, `ISLAND_NO_WATER_FFT=1`, same camera and scene time

| frame | sea diff |
|---|---|
| `--pitch 14 --distance 70` (near) | max **116/255**, mean 1.89, 18.8 % of pixels > 2/255 |
| same frame, water band at the top (y 60..120) | max **1/255**, mean 0.008 |
| `--pitch 4 --distance 700` (far) | max 19/255, mean 0.60, 6.9 % of sea pixels > 1/255 |

The chain is not inert and the amplitude is not 300× too small: near the camera the FFT changes the
image by up to 45 %. **At the horizon it changes nothing measurable** — which is the reported symptom,
and §4 explains why it is not an amplitude bug.

---

## 4. Which surface terms use the FFT, and what survives 300+ world units

| term | shipped line | FFT input | at 300+ units |
|---|---|---|---|
| vertex displacement | `:148`, `:151`, `:160` | `cLargeWaveDisplacementMap` + the two small volumes, `× cDisplacementScale` | **lerped to the perlin height** (`:151`, `blendFactor^4`); the FFT term is 0 at 320 |
| wave height fed to terrain sampling | `:154` | same map (`.y`) | same |
| **shading normal** | `:248-251`, `:282` | both gradient maps, auto-mip | **replaced by the perlin gradient** (`:268`); 0 at 320 |
| detail normal | `:298-308` | both gradient maps at `uv*6`, explicit `ddx/ddy` | already 0 beyond 96 units (`:286-287`) |
| foam / crests | `:561` (`gradient.a`), `water_physical_waves.fx:155-156` | Jacobian fold `.a`, **fixed mip 1** | survives: `.a` is sampled at a pinned LOD, not auto-mip |
| caustics | `functions_water.fxh:145` | small gradient map, **fixed mip 1** | survives as a *seabed* term (fades with depth/distance) |
| perlin far field | `:139-143`, `:260-268` | *not* the FFT | this is what carries the slope from 320 units outward |

Two mechanisms reduce the FFT's slope with distance, and they compound:

1. **The designed hand-over** (`:135-136`, `:268`): `blendFactor` is `saturate((320 − dist)/285)^4`,
   so at 200 units it is already `(0.42)^4 = 0.031`, at 320 exactly 0. This is not a bug and it is not
   amplitude-related: **above 320 units the shipped shader gives the FFT no influence on the normal
   whatsoever.**
2. **Mip collapse**: the gradient map is a zero-mean field (measured L0 ±15, mean ≈ 0), so every mip
   level halves its rms towards 0. Auto-mip on a grazing horizon view reaches the top level, where the
   sample *is* the mean. `:247`'s own comment — *"use auto-mip level, this increases performance and
   also prevents aliasing of distant waves"* — is the engine accepting exactly this.

What the engine does about (2) is the sampler: the *large-wave* map, the one that dominates the open
sea (`waterDepth = 1` → `lerp` picks `gradientLarge` at `:251`), is read with the **anisotropic**
sampler (`:249`). Anisotropic filtering keeps the across-view detail while filtering along the view
axis — i.e. it keeps the wave *crests* (which run across the view) and drops only the redundant
along-view samples. That is the difference our port has, and it is §5.

---

## 5. `Shaders/Water.hlsl` vs the shipped shader

### 5.1 The normal path — side by side (identical except one token)

| shipped | ours |
|---|---|
| `:248 SAMPLETEXTURE2D_UPSCALED(cSmallWaveGradientMap, cLinearWrapSampler, input.TexCoord.xy)` | `Water.hlsl:231 smallWaveGradient.Sample(waterWrap, uvCoords)` |
| `:249 SAMPLETEXTURE2D_UPSCALED(cLargeWaveGradientMap, **cAnisoWrapSampler**,  input.TexCoord.xy)` | `Water.hlsl:232 largeWaveGradient.Sample(**waterWrap**, uvCoords)` |
| `:251 lerp(gradientSmall, gradientLarge, waterDepth)` | `:233 lerp(gradientSmall, gradientLarge, waterDepth)` |
| `:267-268 grad = lerp(perlin, grad, blendFactor)` | `:234-246` (same, guarded by the perlin-bound flag) |
| `:269 grad *= 0.5 + AbsPow(waterInfos.r,0.1)*0.5` | `:247` (same) |
| `:282 normalize(float3(grad.x, cTexelLengthX2*(1+roughnessNoise), grad.y))` | `:440` (same, `waterWave2.x` = `OceanFftConstants.TexelLengthX2`) |
| `:298-299 …_UPSCALED_GRAD(cSmallWaveGradientMap, cLinearWrapSampler, …)` / `(cLargeWaveGradientMap, cAnisoWrapSampler, …)` | `:452-453` both `waterWrap` |
| `:129 uvCoords = posLocal.xz * cUVScale + cUVOffset` | `:199-202 WaveCoords(surface.xz)` = `world * 1/16 + 1/1024` |
| `:81` / `functions_water.fxh:76` `cLargeWaveDisplacementMap … cLinearWrapSampler, LOD 0` | `:213` `largeWaveDisplacement.SampleLevel(waterWrap, uv, 0)` — **already correct** |

`WaterPass.cs:549` declares `s0` as `Filter.MinMagMipLinear … anisotropy 1`; there is **no
anisotropic sampler in the water root signature at all** (only s0, s1, s3, s4), so the port cannot
express `:249` today.

### 5.2 The change

**(a)** `src/IslandEditor.Viewer/Passes/WaterPass.cs`, after line 556, add the shipped sampler
(`constants.fxh:358` with `defines.fxh:241`, `MaxAnisotropy = MAX_ANISOTROPY = 8`, `defines.fxh:38`):

```csharp
// s5: cAnisoWrapSampler (constants.fxh:358 ANISOTROPIC/WRAP, MaxAnisotropy = MAX_ANISOTROPY
// = 8, defines.fxh:38/:241). The engine reads cLargeWaveGradientMap with it (water_ocean.fx:249);
// without it the LOD of a grazing view follows the view axis and the wave crests vanish.
new StaticSamplerDescription(5, Filter.Anisotropic, TextureAddressMode.Wrap, TextureAddressMode.Wrap,
    TextureAddressMode.Wrap, 0f, 8, ComparisonFunction.None, StaticBorderColor.OpaqueBlack, 0f,
    float.MaxValue, ShaderVisibility.Pixel, 0),
```

**(b)** `src/IslandEditor.Viewer/Shaders/Water.hlsl`, after line 145, declare it:

```hlsl
SamplerState waterAniso : register(s5);  // cAnisoWrapSampler (constants.fxh:358)
```

**(c)** `src/IslandEditor.Viewer/Shaders/Water.hlsl:232` — before:

```hlsl
	float4 gradientLarge = largeWaveGradient.Sample(waterWrap, uvCoords);   // :249
```

after:

```hlsl
	float4 gradientLarge = largeWaveGradient.Sample(waterAniso, uvCoords);  // :249 cAnisoWrapSampler
```

**(d)** the same substitution at `:453` (`largeWaveGradient.SampleGrad(waterAniso, …)`, shipped
`:299`).

That is the whole change: one static sampler, one declaration, two sample calls. Nothing else in the
normal path deviates, so nothing else needs to move for the *shipped* behaviour. Expect the gain in the
35–320 unit band; beyond 320 the answer is the perlin (`:268`, already ported) and the reflection/sky
path (`WATER-CROSS-REFERENCE.md` H7, not implemented) — **not** a factor on the FFT.

### 5.3 Two deviations I found but did **not** turn into a "fix"

* `Water.hlsl:199-202` uses **world** XZ for the wave uv; the engine's `posLocal` is patch-local and
  scaled by `cMtxOceanLocal` (the recorded capture note reads scale 0.5, i.e. `uv = (world −
  patchOrigin)/32` — from the log's `RO-WATER-FFT` text, not re-derived here). That is a factor 2 on the
  wave *frequency* and therefore one mip level, not a slope factor. It is a separate item (it also
  moves `cPerlinMovement`'s phase), and it is printed today as `RO-WATER-FFT water.fft.cUVBase`.
* `ShippedOceanFftChain.cs:60 GradientMipLevels = 10` is a **viewer choice** ("512 → 1"), not a shipped
  number: the shipped comment at `:247` proves only that the engine samples with auto-mip, not how many
  levels the target has, and the RT creation was not recovered (§6). Since a 10-level chain lets the
  sampler reach the 1×1 mean, it maximises mechanism (2) above. Do not change it on this evidence —
  but do not cite it as a shipped value either.

---

## 6. What remains UNKNOWN, and what was tried

1. **The absolute length unit of the FFT.** `GRAV_ACCEL = 981` is commented `cm/s²` and
   `cWaveWindSpeed = 850` is a plausible 8.5 m/s wind, which would make the 4096-unit patch 40.96 m.
   The alternative reading is "1 FFT unit = 1/256 world unit, patch = 16 world units". Both close
   *exactly* on the same relations (`cUVScale = 1/(patch·dispScale) = 1/16`,
   `cTexelLengthX2 = 2·patch/512 = 16`), so no shipped number distinguishes them. Nothing in this
   document depends on the choice: the normal is scale-free (§2.4) and every displacement site converts
   through `cDisplacementScale`. **Tried:** `const`/`fsearch` on 4096, 1/256, 1/512, 981, 850; the
   descriptor literals in `FUN_141d157b0`'s block; the live capture in `WATER-CROSS-REFERENCE.md` §4.5
   (`cMtxOceanLocal` scale 0.5). A live read of `*(0x1462bc748)+0x4680` (method 10) would settle it and
   was not done — no game running.
2. **The mip count of the engine's two gradient targets.** Not recovered: I did not disassemble the
   render-target creation inside the FFT pass (`0x141d1a1b0`, named in `WATER-CROSS-REFERENCE.md` §1),
   and the shipped shader only proves that the engine samples those maps with auto-mip (`:247`), not
   how many levels they have. Consequence: our `GradientMipLevels = 10` is unverified either way (§5.3).
3. **`cOceanPatchLength`'s producer.** `0x141dab2c1` reads it from the ocean descriptor at `+0x00`;
   the descriptor is filled by `FUN_141c65b50` (decompiled here: it copies 12 floats from its caller's
   struct) and, per `ENGINE-WATER-IMPL.md` §3.3 (not re-read in this session), by a literal block in
   `FUN_141d157b0` (`0x45800000` = 4096). Which one wins at run time is not established; the viewer's
   logged 4096 comes from the earlier live capture.
4. **Why the engine's horizon ocean reads as water at all.** Not answerable from the surface shader:
   at 320+ units its FFT terms are exactly 0 and its perlin term is a fixed 3.2° slope. The remaining
   structure has to come from the sky cube, the planar reflection and the scattering (H1–H7 in
   `WATER-CROSS-REFERENCE.md`), none of which this pass has. Recording it as UNKNOWN rather than
   attributing it to the FFT.
5. **A `refs`-based absence claim is impossible in this project** (see the header). Any future
   "constant X is unused" must be made by disassembling the candidate function, as `0x141d1834b` was.

---

## 7. Reproduction

```powershell
$g = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$gh = "tools\annore\ghidra.ps1"; $p = "--project ghproj_fft"   # clone ghproj_anim ghproj_fft first

# the one spectrum scale
powershell -File $gh $p verify 0x141d18260          # 141d1834b MULSS XMM0,[0x14550d410]
powershell -File $gh $p const 0x14550d410 0x14550d46c 0x14550ded0 0x14550d868
# cbOceanFFT / cbHeightMapInit fill (texel length, uv scale, grid length, displacement scale)
powershell -File $gh $p verify 0x141daaf70
powershell -File $gh $p decomp 0x141c65b50 --create  # OceanSim_SetDescFFT

# the shipped bytecode's own numbers, from our port
$env:ISLAND_WATER_FFT_READBACK="1"
dotnet src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll $g scenario02_s_01 `
    --size 160x90 --no-event-log --screenshot $env:TEMP\fft-probe.png
#   (grep the output for "fft readback cLargeWaveGradientMap L0")

# the A/B that shows where the FFT stops mattering
$env:ISLAND_NO_WATER_FFT="1"; dotnet … --pitch 14 --distance 70 --yaw 40 --scene-time 12 --screenshot $env:TEMP\ocean-near-nofft.png
$env:ISLAND_NO_WATER_FFT="";  dotnet … --pitch 14 --distance 70 --yaw 40 --scene-time 12 --screenshot $env:TEMP\ocean-near.png
python %TEMP%\opencode\fft_ab.py          # per-band max/mean difference

# the spectrum arithmetic and the perlin texture statistics
python %TEMP%\opencode\fft_scale.py
tools\RdaConsole\bin\Debug\net10.0\RdaConsole.exe read $g "data/graphics/effects/noise/perlin_noise.dds" $env:TEMP\perlin_noise.dds
python %TEMP%\opencode\perlin_stat.py
```

Shipped files cited: `reference/shaders/1800/data/shaders/fx/water_ocean.fx`,
`…/include/{functions_water,constants_water,defines,constants,functions}.fxh`,
`…/fx/water_physical_waves.fx`.
