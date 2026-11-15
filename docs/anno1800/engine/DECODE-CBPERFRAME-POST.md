# Anno 1800 — decoding the post-effect tail of `cbPerFrame` (`0x141e678a0`)

Game: Anno 1800 (`Anno1800.exe`, sha256 `c323fd6b…da1e7`, image base `0x140000000`).
Date: 2026-11-11. Method: instructions only (`disasm` / `verify` / `stores` / `refs` /
`searchbytes` / `const` / `decomp`), plus the shipped `cbuffer` declarations as the independent
second source. Every row below is marked **PROVEN** (an address plus the instruction that proves it)
or **INFERRED** (with the reason).

**This document corrects three rows of `ANNO1800-CBPERFRAME-FILL.md` and one premise of the
task.** They are listed in §6.

---

## 0. Where the block is, and how big it is

| fact | instruction |
|---|---|
| function `PackPerFrameConstants` starts at `0x141e678a0` | `141e678a0 MOV RAX,RSP` |
| the constant block is `arg1+0x60` and its base lives in **RDI** | `141e678d4 LEA RDI,[RCX + 0x60]` (RCX = arg1) |
| the function does nothing unless `arg1+0x50 != 0` | `141e678b4 CMP byte ptr [RCX + 0x50],0x0` / `141e678bb JZ 0x141e688c9` |
| the upload is gated on bit 0 of `[arg1+0x58]+0xe9` | `141e68617 MOV RBX,qword ptr [R15 + 0x58]` / `141e68624 TEST byte ptr [RBX + 0xe9],0x1` / `141e6862b JZ 0x141e688b1` |
| size **0x2ec** is passed to the constant-buffer `Map`/`Begin` | `141e68674 MOV R8D,0x2ec` / `141e6867a MOV RDX,RDI` / `141e6867d MOV RCX,RBX` / `141e68680 CALL qword ptr [RAX + 0x48]` |
| the same size is passed to the pointer getter | `141e6868e MOV EDX,0x2ec` / `141e68696 CALL qword ptr [RAX + 0x38]` |
| the copy is 5 × 0x80 + 0x6c = **0x2ec** | `141e686a5 MOV R9D,0x5` … `141e6885d SUB R9,0x1` / `141e68861 JNZ 0x141e68810`, tail `141e68894 MOV RAX,[RDI + 0x60]` … `141e6889f MOV [RDX + 0x68],EAX` |
| unmap / submit | `141e688a5 CALL qword ptr [RAX + 0x40]` / `141e688ae CALL qword ptr [RAX + 0x50]` |

**PROVEN.** Independent corroboration: the shipped `cbPerFrame` in
`reference/shaders/1800/data/shaders/include/constants.fxh:78-207` sums to exactly `0x2EC` bytes,
and every store offset below lands on a declared field boundary. Two independent sources agree.

### 0a. The two source objects

| global | loaded at | what it is |
|---|---|---|
| `0x1462bc798` (RBX) | `141e680dd MOV RBX,qword ptr [0x1462bc798]` | light + post state singleton. Constructor `0x141e77c20` publishes it at `141e77e9c MOV qword ptr [0x1462bc798],RDI`; primary vtable `0x145207e18`. |
| `0x1462bc6e8` (RCX) | `141e68509 MOV RCX,qword ptr [0x1462bc6e8]` | object constructed by `0x141d887f0`; primary vtable `0x1451fcd60`, whose named slots are `PrepareTerrainObjects` (`0x141da1a20`), `ReleaseTerrainObjects` (`0x141d89c30`), `AddTerrainObject` (`0x141da1a60`), `RemoveTerrainObject` (`0x141da1ac0`), `DeleteTerrainObject` (`0x141d84760`). **A terrain-scene object, not a "debug override" object.** |
| `0x1462d7748` (RSI) | `141e678c9 MOV RSI,qword ptr [0x1462d7748]` | frame state (`+0x388` render-target override, `+0x310` flag word) |
| `0x1462bc5e0` | `141e6835c MOV RAX,qword ptr [0x1462bc5e0]` | device; `+0x34` is the gamma setting used for `cGammaAdjust` |

RBX is not reloaded between `141e680dd` and `141e683a0` (where it becomes `[0x1462bc780]`), so
**every** store in §1/§2 with a source of `[RBX+…]` reads `0x1462bc798`. **PROVEN.**

---

## 1. The post-effect tail: block offset → engine constant → source → store

Block base = `arg1+0x60` (RDI). "source" is the field of the object named in §0a.

| block offset | engine constant (`constants.fxh`) | source object + offset | store address | status |
|---|---|---|---|---|
| `+0x0E8` | `cSOIntensity` | **literal 0**, overrides the `[ambient+0x7b4]` store when `[0x1462bc6e8]+0x140 != 0` | `141e685db CMP byte ptr [RCX + 0x140],0x0` / `141e685e2 JZ 0x141e685ee` / `141e685e4 MOV dword ptr [RDI + 0xe8],0x0` | PROVEN |
| `+0x12C` | `cGlowBrightness` | `[0x1462bc798]+0x150` | `141e681e7 MOV EAX,[RBX+0x150]` / `141e68206 MOV [RDI+0x12c],EAX` | PROVEN |
| `+0x13C` | `cNightGlowBrightness` | `[0x1462bc798]+0x154` | `141e6820c MOV EAX,[RBX+0x154]` / `141e68212 MOV [RDI+0x13c],EAX` | PROVEN |
| `+0x170`..`+0x178` | `cLgtAmbient` (float3) | `[0x1462bc798]+0xe0` (8 B) and `+0xe8` (4 B) | `141e682a2 MOVSD XMM0,[RBX+0xe0]` / `141e682aa MOVSD [RDI+0x170],XMM0`; `141e682b2 MOV EAX,[RBX+0xe8]` / `141e682b8 MOV [RDI+0x178],EAX` | PROVEN |
| `+0x17C` | `cLightingDisplayMode` (uint) | `[0x1462bc6e8]+0x11c` | `141e68598 MOV EAX,[RCX+0x11c]` / `141e6859e MOV [RDI+0x17c],EAX` | PROVEN |
| `+0x180`..`+0x188` | `cLgtDiffuse` (float3) | `[0x1462bc798]+0xec` (8 B) and `+0xf4` (4 B) | `141e682be MOVSD XMM0,[RBX+0xec]` / `141e682c6 MOVSD [RDI+0x180],XMM0`; `141e682ce MOV EAX,[RBX+0xf4]` / `141e682d4 MOV [RDI+0x188],EAX` | PROVEN |
| `+0x18C` | **`cExposure`** | `[0x1462bc798]+0x140` | `141e68322 MOV EAX,[RBX+0x140]` / `141e68328 MOV [RDI+0x18c],EAX` | PROVEN |
| `+0x190` | **`cToneMappingEnabled`** | `[0x1462bc798]+0x144` | `141e6832e MOV EAX,[RBX+0x144]` / `141e68334 MOV [RDI+0x190],EAX` | PROVEN |
| `+0x194` | **`cToneMappingMaxLinear`** | `[0x1462bc798]+0x148` | `141e6833a MOV EAX,[RBX+0x148]` / `141e68340 MOV [RDI+0x194],EAX` | PROVEN |
| `+0x198` | **`cToneMappingWhite`** | `[0x1462bc798]+0x14c` | `141e68346 MOV EAX,[RBX+0x14c]` / `141e6834c MOV [RDI+0x198],EAX` | PROVEN |
| `+0x19C` | `cInvGammaAdjusted` | computed, see §2 | `141e68376 MOVSS [RDI+0x19c],XMM1` | PROVEN |
| `+0x1A0` | `cGammaAdjust` | computed, see §2 | `141e68393 MOVSS [RDI+0x1a0],XMM1` | PROVEN |
| `+0x270` | **`cFilmicToneMapEnabled`** | `[0x1462bc6e8]+0x141` ? `1.0` : `0.0` | `141e685a4 CMP byte ptr [RCX+0x141],0x0` / `141e685ab JZ 0x141e685b1` / `141e685ad MOVAPS XMM8,XMM15` / `141e685b1 MOVSS [RDI+0x270],XMM8` | PROVEN |

**`cDarkeningFactor` is not in this block and not in this cbuffer.** It is declared in
`cbPostEffect`: `reference/shaders/1800/data/shaders/include/constants_posteffect.fxh:12`
(`shared root_descriptor12 cbuffer cbPostEffect`) and `:64` (`float cDarkeningFactor;`), and used at
`fx/posteffect_aa_bloom.fx:377` and `:461` (`sample.rgb *= cDarkeningFactor`). It is **not written by
`0x141e678a0`**. Searching `cbPerFrame` for it is a dead end. **PROVEN.**

### 1a. Correction to the doc's row `+0x18c…+0x198`

`ANNO1800-CBPERFRAME-FILL.md:69` lists these four as
`cExposure, cToneMappingEnabled, MaxLinear, White` — that is **correct**, and the source object and
offsets (`0x1462bc798`, `+0x140…+0x14c`) claimed in the task are **confirmed, not corrected**.
The doc's `§0` table row for `0x1462bc798` is right on this point.

The doc is wrong on two other rows, see §6.

---

## 2. Is anything scaled, clamped or gamma'd before the store?

**Exposure and the tone-map triple: no.** Each is a single 32-bit load and a single 32-bit store.
No `MULSS`/`DIVSS`/`MINSS`/`MAXSS` between `141e68322` and `141e6834c`. **PROVEN.**

**The gamma pair: yes — a subtract, an add, a divide and a multiply.**

```
141e6831e  MOVAPS XMM1,XMM15        ; XMM1 = 1.0
141e68352  CMP qword ptr [RSI + 0x388],0x0
141e6835a  JNZ 0x141e68376           ; render-target override set -> keep 1.0
141e6835c  MOV RAX,qword ptr [0x1462bc5e0]
141e68363  MOVSS XMM0,dword ptr [RAX + 0x34]      ; g = device gamma
141e68368  SUBSS XMM0,XMM15          ; g - 1.0
141e6836d  ADDSS XMM0,XMM9           ; g - 1.0 + 2.2
141e68372  DIVSS XMM1,XMM0           ; inv = 1.0 / (g - 1.0 + 2.2)
141e68376  MOVSS dword ptr [RDI + 0x19c],XMM1     ; cInvGammaAdjusted
141e6837e  CMP qword ptr [RSI + 0x388],0x0
141e68386  JNZ 0x141e6838f
141e68388  MULSS XMM1,XMM9           ; inv * 2.2
141e6838d  JMP 0x141e68393
141e6838f  MOVAPS XMM1,XMM15         ; override -> 1.0
141e68393  MOVSS dword ptr [RDI + 0x1a0],XMM1     ; cGammaAdjust
```

Constants, decoded from the image (PROVEN):

| address | value | loaded at |
|---|---|---|
| `0x14550d868` | `1.0f` (`0x3f800000`) | `141e67997 MOVSS XMM15,dword ptr [0x14550d868]` |
| `0x14550da78` | `2.2f` (`0x400ccccd`) | `141e680f7 MOVSS XMM9,dword ptr [0x14550da78]` (restored at `141e68422`) |
| `0x14550d604` | `0.2f` (`0x3e4ccccd`) | `141e68605 MOVSS XMM15,dword ptr [0x14550d604]` |

So at `g = 1.0` (the value the live read recorded) `inv = 1/3.2` and
`cGammaAdjust = 1/3.2 * 2.2 = 0.6875`… **no** — at `g = 1.0` the divisor is
`1 - 1 + 2.2 = 2.2`, so `inv = 0.4545` and `cGammaAdjust = 1.0`. The pair is identity only at
`g = 1.0`; every other `g` moves the exponent. **PROVEN** (arithmetic from the four instructions).

**The filmic flag: a select, not arithmetic.** `XMM8` holds `0.0f` on the fall-through path — its
last write before the select is `141e67cec XORPS XMM8,XMM8` — and `1.0f` (`XMM15`) on the taken
path (`141e685ad`). No clamp, no scale. **PROVEN.**

**Ambient/diffuse: no arithmetic.** See §3.

---

## 3. `cLgtAmbient` (+0x170) and `cLgtDiffuse` (+0x180)

| engine constant | block | source | instructions |
|---|---|---|---|
| `cLgtAmbient` (float3) | `+0x170..+0x178` | `[0x1462bc798]+0xe0` / `+0xe4` / `+0xe8` | `141e682a2 MOVSD XMM0,qword ptr [RBX + 0xe0]` → `141e682aa MOVSD qword ptr [RDI + 0x170],XMM0`; `141e682b2 MOV EAX,dword ptr [RBX + 0xe8]` → `141e682b8 MOV dword ptr [RDI + 0x178],EAX` |
| `cLgtDiffuse` (float3) | `+0x180..+0x188` | `[0x1462bc798]+0xec` / `+0xf0` / `+0xf4` | `141e682be MOVSD XMM0,qword ptr [RBX + 0xec]` → `141e682c6 MOVSD qword ptr [RDI + 0x180],XMM0`; `141e682ce MOV EAX,dword ptr [RBX + 0xf4]` → `141e682d4 MOV dword ptr [RDI + 0x188],EAX` |

The doc's store addresses `0x141e682aa` and `0x141e682c6` are **confirmed**.
**Nothing is applied between source and store** — the values are moved bit-for-bit (`MOVSD`/`MOV`
only; no `MULSS`, `DIVSS`, `MINSS`, `MAXSS`, `SQRTSS`, `RCPSS` in either pair). **PROVEN.**

Note the field widths: `cLgtAmbient` is a `float3`, so it ends at `+0x17B`, and the next field
`+0x17C` is `cLightingDisplayMode` — which is exactly where `[0x1462bc6e8]+0x11c` is stored
(`141e6859e`). This is a second, independent confirmation of the layout.

---

## 4. The filmic flag byte: `[0x1462bc6e8]+0x141`

### 4a. What the read does

`141e685a4 CMP byte ptr [RCX + 0x141],0x0` → `141e685ab JZ` → `141e685ad MOVAPS XMM8,XMM15`
(1.0f) → `141e685b1 MOVSS dword ptr [RDI + 0x270],XMM8`. **PROVEN.**

Effect in the shipped shader (`fx/posteffect_aa_bloom.fx:367-394`, same block at `:452-478`):

```
if (cFilmicToneMapEnabled != 0.0 && cLightingDisplayMode == 0)
        color.rgb = FilmicToneMapping(color.rgb, tmLinearWhite);
...
if (cFilmicToneMapEnabled == 0.0 && cLightingDisplayMode == 0) {
        color.rgb *= cExposure;
        if (cToneMappingEnabled) color.rgb = ToneMappingLite(color.rgb);
}
```

So the flag does not *add* brightness — it **swaps the whole exposure path**: `1` replaces
`× cExposure` + `ToneMappingLite` with `FilmicToneMapping`. A viewer that sets it to 1 while also
applying `cExposure` would double-apply the tone curve. **PROVEN** (shader lines).

### 4b. Who writes the byte

**The constructor writes 0.** `0x141d887f0` is the constructor of the object at `[0x1462bc6e8]`
(it publishes the pointer itself at `141d8897d`):

```
141d88809  XOR ESI,ESI                              ; RSI = 0
141d88962  MOV word ptr [RDI + 0x140],SI            ; writes +0x140 AND +0x141 = 0 in one 16-bit store
141d88969  MOV dword ptr [RDI + 0x144],0x3f800000   ; cSunCamAmbientFactor  = 1.0
141d88973  MOV dword ptr [RDI + 0x148],0x3f800000   ; cSunCamAngleSharpness = 1.0
141d8897d  MOV qword ptr [0x1462bc6e8],RDI          ; pointer published only AFTER the zero write
```

**PROVEN.** Note the width: the zeroing is a **word** store, so a byte-pattern search for a
`+0x141` write will not find it — it must be searched as `+0x140`.

**No referrer of the global writes `+0x141`.** All 56 code references to `0x1462bc6e8`
(`refs 0x1462bc6e8`, 56 outside `.pdata`) live in 48 distinct functions; each was decompiled and
each was flow-disassembled. The only function that touches `+0x141` at all is
`PackPerFrameConstants` itself, and it only reads it (`141e685a4`). **PROVEN** for those 48
functions.

**The image-wide scan for a `+0x141` byte store.** `MOV byte ptr [reg+disp32], imm8` (`C6 /0`,
`41 C6`-style) and `MOV byte ptr [reg+disp32], r8` (`88 /r`) were scanned over `.text`
(`0x140001000..0x144ec8fff`) and `.text1` (`0x14682d000..0x159a29fff`) — the only two executable
sections; `.xtext` is **not** executable and every hit there is data. The genuine instructions are:

| instruction | what it is | same object? |
|---|---|---|
| `0x14020b0c4 MOV byte ptr [R13 + 0x141],0x1` | `FUN_14020ac10(this)`, `R13 = RCX = this` (`14020ac29 MOV R13,RCX`), on the exit path after `14020bc CALL 0x14020a8c0` and just before the epilogue (`14020b0cc ADD RSP,0xa8`) | **not established** |
| `0x1403ee812 MOV byte ptr [RSI + 0x141],DIL` | `FUN_1403ee740`, `RSI = RCX = param_1` (`1403ee757 MOV RSI,RCX`), `DIL = DL` (a `bool` argument), then `1403ee820 CALL 0x1403db7b0` | **not established** |
| `0x14148d155 MOV byte ptr [R15 + 0x141],AL` | `FUN_14148ced0`: byte-by-byte struct copy from `[R12+0x138…0x142]` to `[R15+0x138…0x142]` (also `+0x140`, `+0x13c` as dword) — an assignment operator / copy ctor, so it can only propagate an existing value | copy only |
| `0x14246a7ea MOV byte ptr [RAX + 0x141],DIL` | `FUN_14246a7a0`; `XOR EDI,EDI` at `14246a7c4`, `RAX = [[0x1462d5b98]-8 + 0x100]` — writes **0**, a different object graph | no |
| `0x14452d907 MOV byte ptr [RCX + 0x141],AL` | `FUN_14452cde0`: byte-by-byte struct copy `[RDX+0x13b…]` → `[RCX+0x13b…]` | copy only |
| `0x1418ca8e3 MOV byte ptr [RBP + 0x141],AL` | `FUN_1418ca3b0`, `RBP` = a **stack frame** (`[RBP+0x120]`, `[RBP+0x142]`) | no |
| `0x140ca75e6`, `0x140ca775b MOV byte ptr [RBP + 0x141],0x1` | `FUN_140ca74f0`, `RBP = RSP-0x1f0` (`140ca7500 LEA RBP,[RSP - 0x1f0]`) — a **stack-local** struct that happens to share the `+0x130/+0x138/+0x141/+0x15c` layout. Not the global's object. | no |

### 4c. Verdict

* **Default, i.e. every shipped frame: `cFilmicToneMapEnabled = 0`.** The byte is zeroed by the
  constructor's 16-bit store and nothing that reaches the global writes it. **PROVEN.**
* **A code path that sets it to 1 exists** — `0x14020b0c4` (`MOV byte ptr [R13+0x141],0x1`) and
  `0x1403ee812` (writes a `bool` parameter). **PROVEN** that they exist; **NOT PROVEN** that either
  can receive the object held at `[0x1462bc6e8]`. `FUN_14020ac10` is not in the object's vtable
  `0x1451fcd60`, and it has 18 byte-level call sites (`refs 0x14020ac10`, 3 of them `jmp rel32`,
  which is destructor/thunk shape), so it reads as a teardown path rather than a per-frame producer.
  **INFERRED**: these are debug/teardown writes, not the shipped path.
* **What was not tried:** a register-flow proof that `R13` in `FUN_14020ac10` can never be the
  global's object. That needs the caller set of `FUN_14020ac10` resolved through the indirect
  callers, which this project (no listing analysis) cannot do with `callers`.

**Practical consequence for the viewer:** hardcoding `cFilmicToneMapEnabled = 0` matches the engine's
shipped state. Do not set it to 1 — that silently drops `× cExposure` and `ToneMappingLite`
(`posteffect_aa_bloom.fx:385-394`).

---

## 5. Everything else this function writes that can brighten a frame

Ordered by how much it can move a frame. All addresses are in `0x141e678a0`; all are PROVEN.

| block | engine constant | value written | store |
|---|---|---|---|
| `+0x0E8` | `cSOIntensity` | **0** when `[0x1462bc6e8]+0x140 != 0` (kills specular/reflection occlusion → **brighter**) | `141e685e4 MOV dword ptr [RDI + 0xe8],0x0` |
| `+0x0C4` | `cSSAOOffset` | `0.0` when both flag tests pass, else `1.0` — `0` means SSAO **on**, `1` means **off** (→ brighter) | `141e67df6 MOVSS dword ptr [RDI + 0xc4],XMM0` (see `constants.fxh:90`) |
| `+0x110` | `cWetness` | `clamp([ambient+0xba0] + [weather+0x14], 0, 1)` — wetness darkens; a wrong value brightens | `141e68022 ADDSS XMM0,[RDX+0x14]` / `141e6802c MAXSS XMM1,XMM0` / `141e68038 MINSS XMM1,XMM15` / `141e68045 MOVSS [RDI+0x110],XMM1` |
| `+0x114` | `cRainDensity` | `clamp([ambient+0xba4] + [weather+0xc], 0, 1)` | `141e68070 ADDPS XMM0,[RDX+0xc]` / `141e68078 MAXSS XMM1,XMM0` / `141e6808c MINSS XMM1,XMM15` / `141e68091 MOVSS [RDI+0x114],XMM1` |
| `+0x15C` | `cPrefilteredCubeMapLerpFac` | `1 − (saturate(y) + saturate(z))` from `cDayNight` — blends the ambient cubemap in/out | `141e67db3` (`MINSS` at `141e67d9d`/`141e67da2`) |
| `+0x12C` | `cGlowBrightness` | `[0x1462bc798]+0x150` — bloom intensity | `141e68206` |
| `+0x13C` | `cNightGlowBrightness` | `[0x1462bc798]+0x154` | `141e68212` |
| `+0x170` | `cLgtAmbient` | `[0x1462bc798]+0xe0…+0xe8` — the ambient term | `141e682aa`, `141e682b8` |
| `+0x180` | `cLgtDiffuse` | `[0x1462bc798]+0xec…+0xf4` — the diffuse term | `141e682c6`, `141e682d4` |
| `+0x18C` | `cExposure` | `[0x1462bc798]+0x140` — **multiplied into the final colour** | `141e68328` |
| `+0x194`,`+0x198` | `cToneMappingMaxLinear`, `cToneMappingWhite` | `[0x1462bc798]+0x148`, `+0x14c` | `141e68340`, `141e6834c` |
| `+0x19C`,`+0x1A0` | `cInvGammaAdjusted`, `cGammaAdjust` | see §2 — **the frame's final gamma exponent** | `141e68376`, `141e68393` |
| `+0x270` | `cFilmicToneMapEnabled` | see §4 | `141e685b1` |
| `+0x274`,`+0x278` | `cSunCamAmbientFactor`, `cSunCamAngleSharpness` | `[0x1462bc6e8]+0x144`, `+0x148`; both **1.0** from the constructor (`141d88969`, `141d88973`) — sun-ambient multipliers | `141e685c9`, `141e685d5` |
| `+0x14C` | `cLgtCamBoundActive` | byte `[0x1462bc798]+0x138` as 0/1 — switches `cLgtDirection` to the camera-bound direction | `141e68262` |
| `+0x250`,`+0x258`,`+0x25C` | `cOverrideDiffuseColor`, `cOverrideDiffuseEnabled` | `[0x1462bc6e8]+0x124` (8 B), `+0x12c`, byte `+0x120` | `141e6856c`, `141e6857a`, `141e68528` |
| `+0x260`,`+0x264`,`+0x268`,`+0x26C` | `cOverrideGlossinessEnabled`, `cOverrideMetallicEnabled`, `cOverrideMetallicValue`, `cOverrideGlossinessValue` | bytes `[0x1462bc6e8]+0x138`, `+0x130`; dwords `+0x134`, `+0x13c` | `141e68542`, `141e6855c`, `141e68592`, `141e68586` |
| `+0x0EC` | `cDepthBiasFactor` | `1.0`, or `0.2` (`0x14550d604`) when bit 33 of `[0x1462d7748]+0x310` is set | `141e685fc SHR RCX,0x21` / `141e68600 TEST CL,0x1` / `141e68605 MOVSS XMM15,[0x14550d604]` / `141e6860e MOVSS [RDI+0xec],XMM15` |
| `+0x104`,`+0x108`,`+0x10C` | `cScreenReflectEnabled`, `cScreenReflectResFactor`, `cScreenReflectFrameCounter` | `0`/`1` select, `[0x1462bc798+0x70]+0xc`, `[0x1462d7748]+0x3e8` | `141e68100`, `141e6810f`, `141e6811b` |
| `+0x1A4`..`+0x1AC` | `cUpscaleFactor`, `cUpscaleMipBias`, `cUpscaleMipBiasGrad` | FSR mip bias; `2.0` = `0x14550da48` at `141e683b4`. Not a brightness term. | `141e683a7`, `141e683dc`, `141e6843b` |

**There is no global multiplier, no global `saturate`, and no light-intensity scale anywhere in this
function.** The only arithmetic applied to a light/post value is the gamma pair in §2. Every other
light value is copied bit-for-bit. **PROVEN** (the whole function was disassembled and every store
enumerated with `stores 0x141e678a0`: 243 stores).

### 5a. The one thing that matters most for a brightness bug

`cExposure` (`+0x18C`) is **multiplied into the final colour**
(`fx/posteffect_aa_bloom.fx:388` and `:473`: `sample.rgb *= cExposure`), and the object it comes
from is **zeroed at construction**:

```
141e77d53  LEA RCX,[RDI + 0xb0]
141e77d5a  XOR EDX,EDX
141e77d5c  MOV R8D,0xa8
141e77d62  CALL 0x1443d8b60          ; = MemsetBytes  (decomp 0x1443d8b60 -> name=MemsetBytes)
```

That memset covers `[0x1462bc798]+0xb0 … +0x157`, i.e. `cExposure`, `cToneMappingEnabled`,
`cToneMappingMaxLinear`, `cToneMappingWhite`, `cGlowBrightness`, `cNightGlowBrightness`,
`cLgtAmbient` and `cLgtDiffuse` **all start at 0.0**. **PROVEN.**

**A producer must exist, and it was not found.** What was tried:

* all 22 code references to `0x1462bc798` (`refs 0x1462bc798`), i.e. 16 distinct functions, each
  decompiled and each run through `stores`. Only `UpdateAtmospherePerFrame` (`0x141e43a90`) writes
  into this object, and only `+0x18/+0x20/+0x28/+0x30/+0x38/+0x40` (`0x141e448df…0x141e44901`) —
  light direction and colours, not the post block.
* `UpdateFrameConstants` (`0x141e670d0`) does write a `+0x138…+0x174` block, but `stores` shows the
  base is `[0x1462bc758]` (the terrain scene: `cTerrainSize`, `cTintUVScale`, grass/grit/cliff/slush),
  **not** `0x1462bc798`. A decompiler reading of `lVar1 + 0x140` there is a trap: `lVar1` is the
  terrain scene.
* a raw scan of `.text` + `.text1` for `MOVSS`/`MOVSD`/`MOV` stores with disp32 in
  `{0x140, 0x144, 0x148, 0x14c}`: 1224 / 75 / 1036 / 72 hits in `.text` alone. Not correlated to
  this object; no conclusion.

**Status: NOT FOUND**, and it is the highest-value open item for the brightness bug. Until the
producer is found, any viewer value for `cExposure` is a guess, and the shipped-constructor value is
`0.0` (which renders black, not the game). The next step is to resolve the vtable `0x145207e18`
of the `0x1462bc798` object and read the slot that writes `+0x140`.

---

## 6. Corrections to `ANNO1800-CBPERFRAME-FILL.md`

1. **`§0`, row `0x1462bc6e8`: "debug overrides" is wrong.** The object's primary vtable is
   `0x1451fcd60` and its named slots are terrain-object management
   (`PrepareTerrainObjects` `0x141da1a20`, `AddTerrainObject` `0x141da1a60`,
   `RemoveTerrainObject` `0x141da1ac0`, `DeleteTerrainObject` `0x141d84760`), and its constructor
   `0x141d887f0` publishes the global at `141d8897d`. It is a terrain-scene/island object. The
   `+0x11c…+0x148` fields are that object's debug/render-override members, not a standalone settings
   singleton. (PROVEN for the vtable slots and the constructor; INFERRED for the class name.)
2. **`§1`, row `+0x14c cLgtCamBoundActive` reads `[+0x138]`** — correct, but the source object is
   `0x1462bc798`, not `0x1462bc6e8`; `141e68250 CMP byte ptr [RBX + 0x138],0x0` with RBX =
   `[0x1462bc798]`. The doc's `§0` row for `0x1462bc6e8` also lists `+0x138`, which belongs to a
   *different* object (`+0x138` there is `cOverrideGlossinessEnabled`, stored at `141e68542`).
3. **`§1`, row `+0x18c…+0x198`** — confirmed correct (see §1a), but the doc omits the
   `+0x0E8 cSOIntensity` override at `141e685e4` and the `cSunCamAmbientFactor` /
   `cSunCamAngleSharpness` pair at `+0x274/+0x278`, both of which are post-effect-adjacent.
4. **The task's premise that `cDarkeningFactor` lives in `cbPerFrame` is wrong.** It is in
   `cbPostEffect` (`constants_posteffect.fxh:12,64`) and is not written by `0x141e678a0`. See §1.

---

## 7. Summary table (the deliverable)

| block offset | engine constant | source object + offset | store address | PROVEN/INFERRED |
|---|---|---|---|---|
| `+0x0C4` | `cSSAOOffset` | 0 or 1 from two flag tests | `141e67df6` | PROVEN |
| `+0x0E8` | `cSOIntensity` | literal 0 if `[0x1462bc6e8]+0x140 != 0` | `141e685e4` | PROVEN |
| `+0x0EC` | `cDepthBiasFactor` | 1.0 / 0.2 (`0x14550d604`) | `141e6860e` | PROVEN |
| `+0x110` | `cWetness` | `clamp([ambient+0xba0] + [weather+0x14], 0, 1)` | `141e68045` | PROVEN |
| `+0x114` | `cRainDensity` | `clamp([ambient+0xba4] + [weather+0xc], 0, 1)` | `141e68091` | PROVEN |
| `+0x12C` | `cGlowBrightness` | `0x1462bc798`+0x150 | `141e68206` | PROVEN |
| `+0x13C` | `cNightGlowBrightness` | `0x1462bc798`+0x154 | `141e68212` | PROVEN |
| `+0x14C` | `cLgtCamBoundActive` | byte `0x1462bc798`+0x138 as 0/1 | `141e68262` | PROVEN |
| `+0x15C` | `cPrefilteredCubeMapLerpFac` | `1 − (saturate(4·(y−0.25)) + saturate(2·(z−0.5)))` | `141e67db3` | PROVEN |
| `+0x170` | `cLgtAmbient` (float3) | `0x1462bc798`+0xe0, +0xe8 | `141e682aa`, `141e682b8` | PROVEN |
| `+0x17C` | `cLightingDisplayMode` | `0x1462bc6e8`+0x11c | `141e6859e` | PROVEN |
| `+0x180` | `cLgtDiffuse` (float3) | `0x1462bc798`+0xec, +0xf4 | `141e682c6`, `141e682d4` | PROVEN |
| `+0x18C` | `cExposure` | `0x1462bc798`+0x140 | `141e68328` | PROVEN |
| `+0x190` | `cToneMappingEnabled` | `0x1462bc798`+0x144 | `141e68334` | PROVEN |
| `+0x194` | `cToneMappingMaxLinear` | `0x1462bc798`+0x148 | `141e68340` | PROVEN |
| `+0x198` | `cToneMappingWhite` | `0x1462bc798`+0x14c | `141e6834c` | PROVEN |
| `+0x19C` | `cInvGammaAdjusted` | `1/([0x1462bc5e0]+0x34 − 1 + 2.2)`, or 1 | `141e68376` | PROVEN |
| `+0x1A0` | `cGammaAdjust` | `cInvGammaAdjusted × 2.2`, or 1 | `141e68393` | PROVEN |
| `+0x250` | `cOverrideDiffuseColor` xy | `0x1462bc6e8`+0x124 | `141e6856c` | PROVEN |
| `+0x258` | `cOverrideDiffuseColor` z | `0x1462bc6e8`+0x12c | `141e6857a` | PROVEN |
| `+0x25C` | `cOverrideDiffuseEnabled` | byte `0x1462bc6e8`+0x120 | `141e68528` | PROVEN |
| `+0x260` | `cOverrideGlossinessEnabled` | byte `0x1462bc6e8`+0x138 | `141e68542` | PROVEN |
| `+0x264` | `cOverrideMetallicEnabled` | byte `0x1462bc6e8`+0x130 | `141e6855c` | PROVEN |
| `+0x268` | `cOverrideMetallicValue` | `0x1462bc6e8`+0x134 | `141e68592` | PROVEN |
| `+0x26C` | `cOverrideGlossinessValue` | `0x1462bc6e8`+0x13c | `141e68586` | PROVEN |
| `+0x270` | `cFilmicToneMapEnabled` | byte `0x1462bc6e8`+0x141 → 0.0/1.0 | `141e685b1` | PROVEN |
| `+0x274` | `cSunCamAmbientFactor` | `0x1462bc6e8`+0x144 (ctor: 1.0) | `141e685c9` | PROVEN |
| `+0x278` | `cSunCamAngleSharpness` | `0x1462bc6e8`+0x148 (ctor: 1.0) | `141e685d5` | PROVEN |
| — | `cDarkeningFactor` | **not in `cbPerFrame`** — `cbPostEffect` (`constants_posteffect.fxh:64`) | — | PROVEN (absent) |
