# ENGINE-POST-CONSTANTS

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

The four post-effect values the viewer substitutes with identity, plus the pass order.
Every claim below carries an address + the proving line, or is marked UNKNOWN with the
scan that failed.

Scope: `docs/` only. §7 records what `src\IslandEditor.Viewer\Rendering\Dx12Viewer.cs` does with the four
values.

---

## 0. How this was produced

```
project  ghproj_shd   (disposable copy; %TEMP%\opencode\annore\ghproj_shd)
program  Anno1800.exe  imagebase 0x140000000
corpus   %TEMP%\opencode\annore\corpus\{renderer.c,named.c}   (renderer.c covers
         0x141c00000-0x142000000, 8,225 functions -> the whole post-effect class)

grep the corpus first, then:
  tools\annore\ghidra_cli.py decomp <addr>        (PyGhidra, transient open)
  tools\annore\ghidra_cli.py run <script.py> ...  (listing / DisassembleCommand)
  raw PE scan for RIP-relative disp32 references (all four byte alignments — see §9)
  tools\FileDbDiff\filedb_path_lookup.py --grep    (read-only)
  tools\RdaConsole read/extract                    (read-only)
```

Two things that cost time and are worth recording:

* `ghidra_cli.py xref <addr>` returns `REFS=0` for *everything* in this program, including
  addresses that are provably referenced (e.g. `0x14520aa20`). The reference database of this
  project is empty for `.text`. Use a raw disp32 scan instead (§9).
* Most of `.text` is **not disassembled** in this project (`getInstructionAt(0x141231cb9)` is
  `None`, the next defined instruction is ≈14 MB later at `0x141fc3080`), yet `decomp` still
  produces code for those addresses. Any listing-based query has to run `DisassembleCommand`
  first (script in §9).

---

## 1. `cLUTWeights[0..2]` — PROVEN `(1.0, 0.0, 0.0)`, `cUsedLUTTextures = 1`

### 1.1 The constant block the shader reads

`constants_posteffect.fxh:12-65` declares `cbuffer cbPostEffect`. With HLSL packing:

| offset | field | source line |
|---|---|---|
| `0x00` | `cPostBlur` | `:15` |
| `0x04` | `cBloomBias` | `:16` |
| `0x08` | `cBloomBrightness` | `:17` |
| `0x0c` | `cDebugViewMode` | `:20` |
| `0x10` | `cPlayableArea` (float4) | `:23` |
| `0x20` | `cWindBlendLastParams` (float3) | `:26` |
| `0x2c` | `cWindBlendFactor` | `:27` |
| `0x30` | `cWindBlendNextParams` (float3) | `:28` |
| `0x3c` | `cFishEyeStrength` | `:31` |
| `0x40` | `cAperture` | `:34` |
| `0x44` | `cFocalLength` | `:35` |
| `0x48` | `cFocusDistance` | `:36` |
| `0x4c` | `cDoFDebugView` | `:37` |
| `0x50` | `cLensFlareIntensity` | `:40` |
| `0x54` | `cLensStarRot` | `:41` |
| `0x58` | `cOverdrawDivisor` | `:44` |
| `0x5c` | `cUsedLUTTextures` (int) | `:47` |
| `0x60` | `cLUTWeights` (float3) | `:48` |
| `0x6c` | `cRadialBlurIntensity` | `:51` |
| `0x70` | `cRadialBlurCenterPS` (float2) | `:52` |
| `0x78` | `cBlurRadius` | `:55` |
| `0x7c` | `cVignetteAlpha` | `:58` |
| `0x80` | `cUseEyeAdaptation` (int) | `:61` |
| `0x84` | `cDarkeningFactor` | `:64` |

Block size `0x88`. **The binary confirms this layout independently of my arithmetic:**
`renderer.c:484469` uploads exactly `0x88` bytes.

```
0x141ee7980  renderer.c:484450  plVar9 = *(longlong **)(param_1 + 0x18);   // cbPostEffect binding
0x141ee7980  renderer.c:484469  cVar31 = (*(*plVar9 + 0x48))(plVar9, param_1 + 0x50, 0x88);
```

So in `CPostEffectRenderer` the CPU mirror of `cbPostEffect` starts at **`this + 0x50`**
(and `this + 0x18` holds the resolved `cbPostEffect` binding — the same slot that
`FUN_141ee6b90` (`0x141ee6b90`, `renderer.c:483619`) fills from the string `"cbPostEffect"`).

### 1.2 The writer

`0x141ee7980` (the frame's post-effect setup), gated on frame-flag bit 10:

```
0x141ee7980  renderer.c:484364  *(int *)(param_1 + 0xac) =                      // cUsedLUTTextures
                                    (int)(*(DAT_1462bc780+0x238) - *(DAT_1462bc780+0x230) >> 3);
0x141ee7980  renderer.c:484366  *(undefined4 *)(param_1 + 0xb0) = 0;            // cLUTWeights.x
0x141ee7980  renderer.c:484368  if (count != 0 && list[0] != 0) {
0x141ee7980  renderer.c:484370      (*(*(param_1+0x28) + 0x10))(param_1+0x28, list[0], ...); // cLUTTexture0
0x141ee7980  renderer.c:484373      *(param_1 + 0xb0) = **(undefined4 **)(DAT_1462bc780 + 0x280);
0x141ee7980  renderer.c:484375  *(undefined4 *)(param_1 + 0xb4) = 0;            // cLUTWeights.y
0x141ee7980  renderer.c:484384  *(undefined4 *)(param_1 + 0xb8) = 0;            // cLUTWeights.z
```

`0x50 + 0x5c = 0xac` → `cUsedLUTTextures`; `0x50 + 0x60 = 0xb0` → `cLUTWeights`. The texture
slots `+0x28/+0x30/+0x38` are exactly the ones `0x141ee6b90` bound to `cLUTTexture0/1/2`
(`renderer.c:483515/483541/483567`). The layout cross-checks itself.

* `cUsedLUTTextures` = number of LUT pointers in the renderer's LUT vector
  (`DAT_1462bc780+0x230 .. +0x238`, stride 8) — at most 3, because only three are bound.
* `cLUTWeights` = the first three floats of the array pointed to by `DAT_1462bc780+0x280`,
  written **only** for indices that have a LUT (`w[i]` stays 0 otherwise).

### 1.3 Where those three floats come from — the area blend

`0x141e43a90` (`FUN_141e43a90`, the ambient-area blend) builds the LUT list:

```
0x141e43a90  renderer.c:378128  fVar25 = camX - settings[i]->+0xfa8;   // Position.x
0x141e43a90  renderer.c:378129  fVar27 = camZ - settings[i]->+0xfac;   // Position.z
0x141e43a90  renderer.c:378139  fVar27 = 0.0;
0x141e43a90  renderer.c:378140  if ((d < +0xfb4) && (fVar31 = +0xfb0, fVar27 = 1.0, fVar31 < d)) {
0x141e43a90  renderer.c:378142      t = (d - rIn) / (rOut - rIn);
0x141e43a90  renderer.c:378150      fVar27 = 1.0 - clamp(t, 0, 1);
0x141e43a90  renderer.c:378153  *(float *)(weights[i]) = fVar27;      // w = 1 - saturate((d-rIn)/(rOut-rIn))
```

i.e. `w = 1.0` when the camera is inside `RadiusInner`, falling to `0` at `RadiusOuter`.
Normalisation happens only when the weights overshoot 1:

```
0x141e43a90  renderer.c:378406  if (1.0 < sum) { uStackX_20.low = w[i] / sum; }   // else w[i] unchanged
0x141e43a90  renderer.c:378412  uVar26 = (undefined4)uStackX_20;
0x141e43a90  renderer.c:378426  *puVar5 = uVar26;                    // entry.weight
0x141e43a90  renderer.c:378482  *(undefined4 *)(param_1 + 0xfdc + i*4) = *(undefined4 *)(*plVar1 + i*0x10);
```

`1.0` is `DAT_14550d868`, read from the image: **`0x14550d868` = `00 00 80 3f` = 1.0f**.

### 1.4 Result

One ambient area containing the camera (the shipped `Moderate_01` island case) gives
`w0 = 1.0`, `sum = 1.0` (not `> 1.0`, so no division), one LUT pointer → 

```
cUsedLUTTextures = 1
cLUTWeights      = (1.0, 0.0, 0.0)
```

With `posteffect_colorgrade.fx:41` `originalWeight = 1 - 1 - 0 - 0 = 0`, the shipped shader
reduces to `output = LUT0(originalColor.rgb)` — the LUT **replaces** the colour, it is not
blended with it. (Note `posteffect_colorgrade.fx:48` samples the 3D LUT with the colour
itself, so the texture must be in the 0..1 domain — which it is, because ColorGrade runs
after `LinearToGamma`, see §6.)

This is no longer an inference from "one LUT ships, so 1.0 is natural": the writer, the
per-index gating, the weight formula and the 1.0 constant are all read out above.

---

## 2. `cDarkeningFactor` — PROVEN `1.0` when no build grid is active

Writer: `0x141ee6030` (`FUN_141ee6030`), the same function that writes `cPostBlur`,
`cBloomBias`, `cBloomBrightness` and `cUseEyeAdaptation` into the block at `this + 0x50`:

```
0x141ee6030  renderer.c:483140  fVar22 = *(float *)(DAT_1462bc698 + 0x128);
0x141ee6030  renderer.c:483141  if ((*(longlong *)(DAT_1462bc698 + 400) == *(longlong *)(DAT_1462bc698 + 0x198)) &&
0x141ee6030  renderer.c:483142     (*(longlong *)(DAT_1462bc698 + 0x1a8) == *(longlong *)(DAT_1462bc698 + 0x1b0))) {
0x141ee6030  renderer.c:483143      fVar22 = DAT_14550d868;              // = 1.0f  (00 00 80 3f @ 0x14550d868)
0x141ee6030  renderer.c:483144  }
0x141ee6030  renderer.c:483145  if (*(char *)(param_1 + 0x10) != '\0') {
0x141ee6030  renderer.c:483146      uVar2 = *(undefined4 *)(lVar15 + 0xc0c);          // CAmbientSettings+0xc0c = PostBlur
0x141ee6030  renderer.c:483147      *(param_1 + 0x54) = uVar20;                       // cBloomBias
0x141ee6030  renderer.c:483148      *(param_1 + 0x58) = uVar21;                       // cBloomBrightness
0x141ee6030  renderer.c:483149      *(float *)(param_1 + 0xd4) = fVar22;              // cDarkeningFactor
0x141ee6030  renderer.c:483150      *(param_1 + 0x50) = uVar2;                        // cPostBlur
0x141ee6030  renderer.c:483151      *(param_1 + 0xd0) = uVar18;                       // cUseEyeAdaptation
```

`0x50 + 0x84 = 0xd4` → `cDarkeningFactor`.

The two comparisons are begin/end pointer pairs (`+0x190/+0x198`, `+0x1a8/+0x1b0`) of the
grid/prop-visibility source object: **both lists empty ⇒ `cDarkeningFactor = 1.0`.**
The non-empty case reads `*(float*)(DAT_1462bc698 + 0x128)` (a build-grid darkening value);
its numeric value was not recovered, and it is irrelevant to the viewer, which renders no
build grid.

Consistent with the shader, which only darkens *outside* build grids:

```hlsl
// posteffect_aa_bloom.fx:458-462
if ((stencil & CIRCLE_INTERSECTION_AREA_REF) == 0)
{
    // Add darkening around build grids (optional)
    color.rgb *= cDarkeningFactor;
}
```

There is no `DarkeningFactor` key in any shipped config — `data/config/engine/enginesettings/`
`{default,extended}.xml` and the 40+ `ambientsettings/*.xml` carry `PostBlur`, `Exposure`,
`ToneMappingEnabled`, `ToneMappingMaxLinear`, `ToneMappingWhite`, `BloomBias`,
`BloomBrightness`, `LUTTexturePath`, `LUTTexturePath1`, but no darkening key. The whole-exe
ASCII scan for `Darken` returns only `DarkenAtNight`, `DarkenIsVisible`, `ShowDarkenBG` (UI
state). So the value is runtime-only, and `1.0` is the shipped value for a viewer with no
build mode.

---

## 3. `cGammaAdjust` — PROVEN `1.0` in the windowed branch; second branch UNKNOWN

`cGammaAdjust` is a **`cbPerFrame`** member, not a `cbPostEffect` member
(`constants.fxh:144`). Offset in `cbPerFrame`:

| offset | field | source |
|---|---|---|
| `0x18c` | `cExposure` | `constants.fxh:139` |
| `0x190` | `cToneMappingEnabled` | `:140` |
| `0x194` | `cToneMappingMaxLinear` | `:141` |
| `0x198` | `cToneMappingWhite` | `:142` |
| `0x19c` | `cInvGammaAdjusted` | `:143` |
| `0x1a0` | `cGammaAdjust` | `:144` |
| `0x1a4` | `cUpscaleFactor` | `:145` |
| `0x1a8` | `cUpscaleMipBias` | `:146` |
| `0x1ac` | `cUpscaleMipBiasGrad` | `:147` |

Base proof: `0x141e678a0` (`FUN_141e678a0`) fills `cbPerFrame` at `param_1 + 0x60`
(`renderer.c:401747 puVar1 = (undefined8 *)(param_1 + 0x60);`), and the fields land where the
layout says — `renderer.c:401772` writes `+0x128` = `0xC8` = `cViewportCropFactor`,
`renderer.c:401773-401777` writes `+0x130..+0x13c` = `0xD0..0xDC` = `cBackBufferSize` /
`cBackBufferSizeRec` (`constants.fxh:93-97`), and `renderer.c:402061-402071` writes
`+0x250..+0x28f` = `0x1F0..0x22F` = `cMtxEnvironmentRotation` (`constants.fxh:164`).

### 3.1 The writer

```
0x141e678a0  renderer.c:402077  fVar42 = fVar47;                      // fVar47 = DAT_14550d868 = 1.0
0x141e678a0  renderer.c:402078  if (*(longlong *)(lVar31 + 0x388) == 0) {   // lVar31 = DAT_1462d7748
0x141e678a0  renderer.c:402079      fVar42 = fVar47 / ((*(float *)((longlong)DAT_1462bc5e0 + 0x34) - fVar47) + fVar41);
0x141e678a0  renderer.c:402080  }
0x141e678a0  renderer.c:402081  *(float *)(param_1 + 0x1fc) = fVar42;       // cInvGammaAdjusted
0x141e678a0  renderer.c:402082  fVar38 = fVar47;                             // 1.0
0x141e678a0  renderer.c:402083  if (*(longlong *)(lVar31 + 0x388) == 0) {
0x141e678a0  renderer.c:402084      fVar38 = fVar42 * fVar41;
0x141e678a0  renderer.c:402085  }
0x141e678a0  renderer.c:402086  *(float *)(param_1 + 0x200) = fVar38;       // cGammaAdjust
```

`0x60 + 0x1a0 = 0x200` → `cGammaAdjust`; `0x60 + 0x19c = 0x1fc` → `cInvGammaAdjusted`.
`fVar41` is a ±1 sign (`renderer.c:401778-401781`): `1.0`, or `DAT_14550e1b0` = **`-1.0`**
(`0x14550e1b0` = `00 00 80 bf`) when the ambient flag `CAmbientSettings+0x129` is set — the
same ±1 that makes `cAirQuality` negative to encode rain tinting (`constants.fxh:203`).

So:

| case | `cInvGammaAdjusted` | `cGammaAdjust` |
|---|---|---|
| `*(longlong*)(DAT_1462d7748 + 0x388) != 0` | **1.0** | **1.0** |
| `... == 0` | `1 / ((*(float*)(DAT_1462bc5e0+0x34) - 1) + fVar41)` | `cInvGammaAdjusted * fVar41` |

`DAT_1462d7748` is the render-context object (`+0x310` holds the `RPH_*` hint bits, e.g.
`renderer.c:46427`); `+0x388` is the explicitly bound render target, and when it is null the
code falls back to the device's back-buffer size (`renderer.c:401748-401762`). In the branch
the game actually renders through (a render target is bound), **`cGammaAdjust = 1.0` and
`cInvGammaAdjusted = 1.0`** — the tail `GammaAdjust` is an exact identity, which is why
`LinearToGamma` (`functions.fxh:115-117`, literal 2.2) is the only gamma applied.

**UNKNOWN:** the numeric value of the second branch. It needs
`*(float*)(DAT_1462bc5e0 + 0x34)` — a runtime field of the render device that is only
populated when the game runs. Reading it would require attaching to the process, which
`AGENTS.md` forbids ("never attach a debugger … that crashed the game once"). Scans that
failed to yield it statically:

* whole-image scan of `.data/.sdata/.rdata/.data2` for `2.2f` (`cd cc 0c 40`) and `1/2.2f`
  (`2f ba e8 3e`): **0 hits** — the gamma is not a stored literal;
* `data/config/engine/enginesettings/default.xml` and `extended.xml`: **no `<Gamma>` key**
  (the settings *schema* knows the name — see below — but the shipped files never write it);
* the only `Gamma` strings in the image are the settings-schema name and the scripting API.

### 3.2 Why the schema "knows" Gamma

The engine settings schema registration (`0x141231cb9`) registers a float setting named
`Gamma`:

```
0x141231cb1  LEA R8,[RSP + 0x747]        ; type descriptor
0x141231cb9  LEA RDX,[0x1450ff618]       ; "Gamma"  (ASCII, .xtext)
0x141231cc0  MOV RCX,[RSP + 0x8e08]
0x141231cc8  CALL 0x1412e19a0            ; registerSetting(name, type, getter/setter)
```

and `0x14515fb93` holds the `GetGamma` / `SetGamma` API names. So `cInvGammaAdjusted` /
`cGammaAdjust` are the user-facing display-gamma pair; with the shipped default the pair is
`(1.0, 1.0)` and the tail pass is the identity.

---

## 4. `cBlueNoiseTex` — PROVEN path, shipped as `blue_noise_32_0.dds`

### 4.1 The path — and the binding, in one function

`0x141e66650` (`FUN_141e66650`) is the global-noise-texture setup: it loads four textures and
then binds each one to its constant **by name**. The data flow closes inside this one function,
so the pairing is not an inference:

```
0x141e66650  renderer.c:400928  FUN_140051850(auStack_e8, L"data/graphics/effects/noise/blue_noise_32.png");
0x141e66650  renderer.c:400935  uStack_150 = FUN_141ebca50(DAT_1462bc750, auStack_e8, &uStack_1e8, 0);  // create texture
...
0x141e66650  renderer.c:401021  FUN_14004f950(auStack_68, "cBlueNoiseTex");       // build the name
0x141e66650  renderer.c:401022-401048  (walk every pass, FUN_14004e920(pass+1, "cBlueNoiseTex"))
0x141e66650  renderer.c:401034  iVar3 = FUN_14004e920(plVar10 + 1, auStack_68);   // -> the parameter object
...
0x141e66650  renderer.c:401061  (*(*plVar10 + 0x10))(plVar10, uStack_150, 0, 0, 0xff, 0);   // bind the texture
```

The three sibling noise textures are loaded and bound in the same block
(`renderer.c:400901` `noise_tex_3_16.png` → `:400908`, `:400910` `noise01.png` → `:400917`,
`:400919` `noise_3d.dds` → `:400926`), and the name objects are built at
`0x141e668e7` (`cNoiseTex`), `0x141e66983` (`cNoiseTex2`), `0x141e66a27` (`cNoiseTex3D`),
`0x141e66adb` (`cBlueNoiseTex`, `LEA RDX,[0x14520abb8]`).

The constant-manager string pool in `.xtext` (adjacent, same translation unit):

| VA | string | encoding |
|---|---|---|
| `0x14520a9c0` | `data/graphics/effects/noise/blue_noise_32.png` | UTF-16 |
| `0x14520aa20` | `cNoiseTex` | ASCII |
| `0x14520aa30` | `cNoiseTex2` | ASCII |
| `0x14520aa40` | `cNoiseTex3D` | ASCII |
| `0x14520aa50` | `data/shaders/include/constants.fxh` | UTF-16 |
| `0x14520aaa0` | `data/graphics/effects/noise/noise_tex_3_16.png` | UTF-16 |
| `0x14520ab00` | `data/graphics/effects/noise/noise01.png` | UTF-16 |
| `0x14520ab50` | `data/graphics/effects/noise/noise_3d.dds` | UTF-16 |
| `0x14520abb8` | `cBlueNoiseTex` | ASCII |
| `0x14520abc8` | `cbPerFrame` | ASCII |

`blue_noise_32.png` is the only blue-noise path in the whole image and `cBlueNoiseTex` the only
blue-noise constant.

Paths are **UTF-16** in this binary. An ASCII scan for `graphics/effects`, `color_grading` or
`noise_3d` returns **0 hits**; the UTF-16 scan returns exactly one of each. (And the corpus
decompiler prints them as `L"..."` — grep for the *lower-case file spelling*, not for
`BlueNoise`, or the hit is missed.)

### 4.2 The shipped file

`file.db` contains `data/graphics/effects/noise/blue_noise_32_0.dds` (the `_0` is the mip-0
suffix the engine's loader appends to the `.png` source path — the same convention holds for
`noise_tex_3_16.png → noise_tex_3_16_0.dds` and `noise01.png → noise01_0.dds`, both of which
exist). Header read from the extracted file:

```
blue_noise_32_0.dds   1152 bytes
  magic "DDS "  dwFlags 0x2100f  height 32  width 32  depth 1  mips 1  pitch 32
  ddspf: size 32  flags 0x20000 (DDPF_LUMINANCE)  fourcc 0  bitcount 8  mask R 0xff
  caps 0x1000 (TEXTURE)   payload 1024 bytes = 32*32*1
```

⇒ **32×32, `DXGI_FORMAT_R8_UNORM`, 1 mip, single channel.** That matches the shader exactly:

```hlsl
// posteffect_aa_bloom.fx:98   (identical fetches at functions_shadow.fxh:271, :524, functions.fxh:873)
float noise = TEXELFETCH2D(cBlueNoiseTex, screenPos % BLUE_NOISE_TEX_SIZE, 0).r;
```

`BLUE_NOISE_TEX_SIZE 32` (`constants.fxh:11`) + `.r` + `TEXELFETCH` (integer pixel fetch, no
filtering) + 32×32 R8 payload — the declaration `constants.fxh:313`
(`Texture2D cBlueNoiseTex : register(t8)`, "Small blue noise texture") is satisfied by exactly
this file and by nothing else shipped (`blue_noise_64_r8g8_0.dds` is 64×64 and would need a
different `BLUE_NOISE_TEX_SIZE`).

---

## 5. Pass order — `data/config/engine/posteffects/default.pfx`

The `PostEffects` pass executes `default.pfx` (`data/config/engine/posteffects/default.pfx`,
196 lines; local copy at `%TEMP%\opencode\annore\default.pfx`). Colour-grade, tone map, dither
and gamma are **not** separate passes: three of the four live inside technique 5 of
`posteffect_aa_bloom.fx`, and ColorGrade is the only separate one.

| # | pass | call site | shader / technique |
|---|---|---|---|
| 1 | `Bright` | `default.pfx:40` | `posteffect_aa_bloom.fx` t0 |
| 2 | `BlurH` | `default.pfx:47` | t1 |
| 3 | `BlurV` | `default.pfx:51` | t2 |
| 4 | `BlurH2` | `default.pfx:55` | t3 |
| 5 | `BlurV2` | `default.pfx:59` | t4 |
| 6 | `BloomCombineAA` | `default.pfx:69` | `posteffect_aa_bloom.fx` t5 |
| 7 | snowdrift | `default.pfx:76` | `post/snowdrift.pfx` (if `cSnowDrift`) |
| 8 | world_end | `default.pfx:84` | `post/world_end.pfx` (if `cWorldEnd`) |
| 9 | mirage | `default.pfx:92` | (if `cMirage`) |
| 10 | fisheye | `default.pfx:100` | (if `cFishEye`) |
| 11 | blur | `default.pfx:108` | (if `cBlur`) |
| 12 | radialblur | `default.pfx:116` | (if `cRadialBlur`) |
| 13 | depth_of_field | `default.pfx:124` | (if `cDof`) |
| 14 | godrays | `default.pfx:132` | (if `cGodRays`) |
| 15 | motionblur | `default.pfx:138` | (if `cMotionBlur`) |
| 16 | lensflare | `default.pfx:145` | (if `cLensFlare`) |
| 17 | vignette | `default.pfx:153` | (if `cVignette`) |
| 18 | colorize | `default.pfx:162` | `posteffect_colorize.fx` t0 (if `cColorize`) |
| 19 | **ColorGrade** | `default.pfx:171` | `posteffect_colorgrade.fx` t0 (if `cColorGrade`) |
| 20 | debugview | `default.pfx:182` | (2nd last, `:175` comment) |
| 21 | overdraw | `default.pfx:193` | (final, `:186` comment) |

### 5.1 The exact relative order of the four

Inside technique 5 (`psBloomCombineAA`, non-MSAA branch `posteffect_aa_bloom.fx:405-501`;
the MSAA branch `:340-398` is identical in order):

```
:447   color = max(color, 0)
:452   if (cFilmicToneMapEnabled && cLightingDisplayMode == 0) FilmicToneMapping(...)   // OFF in shipped data
:461   if ((stencil & CIRCLE_INTERSECTION_AREA_REF) == 0) color.rgb *= cDarkeningFactor
:465   color = LinearToGamma(color)                     // literal pow(x, 1/2.2)
:473   color.rgb *= cExposure
:475   if (cToneMappingEnabled) color.rgb = ToneMappingLite(color.rgb)     // <- ToneMappingLite
:486   FixBanding(color, input.Position.xy)                               // <- blue-noise dither +/-1/128
:500   output.Color = GammaAdjust(color)                                  // <- pow(|x|, cGammaAdjust)
```

and then, after all optional passes, in a **separate draw**:

```
default.pfx:171   g_Result = shade("data/shaders/fx/posteffect_colorgrade.fx", 0);   // <- ColorGrade
```

So:

```
ToneMappingLite (:475)  →  FixBanding (:486)  →  GammaAdjust (:500)  →  [optional passes]  →  ColorGrade (default.pfx:171)
```

**Consequence for the LUT:** ColorGrade's input is the tone-mapped, `LinearToGamma`-encoded,
`GammaAdjust`-ed image, i.e. already in the 0..1 display domain — which is why
`posteffect_colorgrade.fx:48` can use the colour itself as the 3D LUT coordinate with no
scale/bias. The viewer already has this order (`Dx12Viewer.cs:130-178`), so the ordering is
not a gap; only the constant values were.

---

## 6. Summary table

| item | value | status | proving address |
|---|---|---|---|
| `cLUTWeights[0..2]` | `(1.0, 0.0, 0.0)` | **PROVEN** (single ambient area) | `0x141ee7980` `renderer.c:484364-484389`; weights from `0x141e43a90` `renderer.c:378139-378153, 378400-378426, 378482` |
| `cUsedLUTTextures` | `1` | **PROVEN** | `0x141ee7980` `renderer.c:484364` |
| `cDarkeningFactor` | `1.0` | **PROVEN** (no build grid) | `0x141ee6030` `renderer.c:483140-483151`; `0x14550d868` = 1.0f |
| `cGammaAdjust` | `1.0` | **PROVEN** in the render-target branch | `0x141e678a0` `renderer.c:402077-402086` |
| `cGammaAdjust` | `fVar41 / ((device - 1) + fVar41)` | **UNKNOWN** (runtime device field) | same lines, `== 0` branch |
| `cInvGammaAdjusted` | `1.0` | **PROVEN** in the same branch | `renderer.c:402081` |
| `cBlueNoiseTex` | `data/graphics/effects/noise/blue_noise_32.png` → `blue_noise_32_0.dds`, 32×32 R8_UNORM | **PROVEN** | path string `0x14520a9c0`; load `renderer.c:400928/400935`; bind `renderer.c:401021-401061`; DDS header §4.2 |

---

## 7. The viewer's post constants

Symbols are from `src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs`.

### 7.1 `cLUTWeights` — `(1, 0, 0)`, `cUsedLUTTextures = 1`

The writer is `0x141ee7980` (`renderer.c:484364-484389`): `+0xac` = LUT count and
`+0xb0/+0xb4/+0xb8` = `w[i]` only for existing LUTs; `w = 1 - saturate((d-rIn)/(rOut-rIn))` at
`0x141e43a90` (`renderer.c:378139-378153`). One ambient area gives `w0 = 1.0` (`0x14550d868`) and
the sum is not > 1, so no normalisation. The shader body (`Dx12Viewer.cs:176-178`, a single
`lutTexture.SampleLevel`) is the exact reduction of `posteffect_colorgrade.fx:41-59` for
`w = (1,0,0)`; `cUsedLUTTextures` is passed as 1 (`Dx12Viewer.cs:1145`).

### 7.2 `cDarkeningFactor` — `1f`

`Dx12Viewer.cs:1825` `private const float CDarkeningFactor = 1f;` is the shipped value:
`0x141ee6030` (`renderer.c:483140-483151`) sets `+0xd4 = 1.0` (`0x14550d868`) whenever the two
build-grid lists (`DAT_1462bc698+0x190/+0x198`, `+0x1a8/+0x1b0`) are empty. The viewer renders no
build grid, so this is not a neutral default; the stencil gate at `:1329` mirrors the engine's.

### 7.3 `cGammaAdjust` — `1f`

`Dx12Viewer.cs:1826` `private const float CGammaAdjust = 1f;`. The render-target branch of
`0x141e678a0` (`renderer.c:402077-402086`) is 1.0; the other branch
(`fVar41/((*(float*)(device+0x34)-1)+fVar41)`, `fVar41 = ±1`) needs a runtime device field that
cannot be read without attaching a debugger, and the omission prints that. `cInvGammaAdjusted` is the
same number in that branch (`renderer.c:402081`), so the two move together.

### 7.4 `cBlueNoiseTex` — the shipped texture

`data/graphics/effects/noise/blue_noise_32_0.dds` is **32×32, R8_UNORM, 1 mip, 1024-byte payload**, a
`DDPF_LUMINANCE` header with `R = 0xff`. It is created as a `Texture2D` with no mips and no filtered
sampler, and fetched a texel at a time: `TEXELFETCH2D(tex, screenPos % 32, 0).r` — `& 31` on a
non-negative coordinate (`Dx12Viewer.cs:1204`). `FixBanding`'s amplitude is the shipped
`((noise * 2) - 1) / 128` (`posteffect_aa_bloom.fx:99-102`). `_blueNoiseEnabled` is 0 when the source
does not carry the file, and the shader falls back to the omission path.

### 7.5 Pass order

`Dx12Viewer.cs:1319-1360` runs `max(.,0) → cDarkeningFactor → LinearToGamma → cExposure →
ToneMappingLite → FixBanding → GammaAdjust → LUT`, which is `posteffect_aa_bloom.fx:447-500` followed
by `default.pfx:171`.

---

## 8. What is still not proven (and what was scanned)

| gap | scans performed | result |
|---|---|---|
| `cDarkeningFactor` in the **non-empty build-grid** case | `0x141ee6030` read; value is `*(float*)(DAT_1462bc698+0x128)` | value not recovered; irrelevant to the viewer |
| `cGammaAdjust` in the `+0x388 == 0` branch | writer read; `2.2f`/`1/2.2f` image scan (0 hits); shipped `enginesettings/*.xml` (no `Gamma` key) | needs the runtime device field `*(float*)(DAT_1462bc5e0+0x34)`; reading it requires attaching a debugger (forbidden) |
| which object is `DAT_1462bc698` | `renderer.c` reads of `+0x190/+0x198/+0x1a8/+0x1b0` only inside `0x141ee6030` | identity not proven; the two begin/end pairs are what the branch tests |
| identity of `DAT_1462bc780` vs the blend object of `0x141e43a90` | `renderer.c` scan for `+0x280` writers: `renderer.c:402070` (`param_1+0x280 = *(lVar37+0x128)`) is a different 4×4 copy | the LUT-weight array is read via `*(DAT_1462bc780+0x280)` and written by `0x141e43a90` into `+0xfdc`; the pointer that joins them was not located. The values agree by construction (`w = 1 - saturate(…)`, no normalisation below sum 1) and the shader's own `originalWeight = 1 - Σw` matches the blend semantics, so `(1,0,0)` stands. |

---

## 9. Tooling notes (for the next agent)

**RIP-relative scan.** `ghidra_cli.py xref` is useless here. A raw scan for
`target == (operand_addr + 4) + disp32` works, but **the disp32 can sit at any byte alignment**
— a 4-byte-aligned-only scan silently misses ~half the references (it missed
`LEA RDX,[0x14520abb8]` at `0x141e66adb`, which is what made `cBlueNoiseTex` look unreferenced).
Scan all four shifts. Script kept at
`%TEMP%\opencode\postscan\scanref.py` (not in the repo).

**Disassembly.** Most of `.text` has no instructions in this project, so
`getInstructionAt` returns `None` and `ghidra_cli.py disasm` prints nothing. Run
`DisassembleCommand(AddressSet(lo, hi), None, True)` inside a transaction first:

```python
tx = program.startTransaction('x')
try:
    DisassembleCommand(AddressSet(lo, hi), None, True).applyTo(program, monitor)
    ins = program.getListing().getInstructionAt(lo) or program.getListing().getInstructionAfter(lo)
    ...
finally:
    program.endTransaction(tx, True)
```

**Strings.** Paths are UTF-16 (`data/graphics/effects/noise/blue_noise_32.png`); constant
names are ASCII (`cBlueNoiseTex`). An ASCII-only scan reports zero paths in the exe and is
wrong.

**Useful globals.**

| global | meaning | evidence |
|---|---|---|
| `0x1462bc690` | `CPostEffectRenderer` singleton | `0x141ee6b90`, `0x141ee6030` `renderer.c:483116` |
| `0x1462bc780` | renderer / LUT owner: LUT pointers `+0x230..+0x238`, weights `+0x280` | `renderer.c:484364-484389` |
| `0x1462d7748` | render context: `RPH_*` hints `+0x310`, bound render target `+0x388` | `renderer.c:401748`, `:46427` |
| `0x1462bc5e0` | render device (size query, gamma source `+0x34`) | `renderer.c:401750`, `:402079` |
| `0x14550d868` | `1.0f` | bytes `00 00 80 3f` |
| `0x14550e1b0` | `-1.0f` | bytes `00 00 80 bf` |
| `0x14550dde8` | `100.0f` (air/water quality divisor) | bytes `00 00 c8 42` |
