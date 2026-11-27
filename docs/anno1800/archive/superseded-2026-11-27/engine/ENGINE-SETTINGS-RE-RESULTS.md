# Graphics-settings RE results (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Answers to the work order in [ENGINE-SETTINGS-GAPS-RE.md](ENGINE-SETTINGS-GAPS-RE.md). Instruction-level
from a read-only disassembly of `Anno1800.exe` (image base `0x140000000`); Ghidra was not used (the
calibration held the machine). Registry addresses are the corrected ones — the first table in the work
order was `0x384` too high.

## 1. Gamma — one float, applied as the final post-pass exponent

| claim | address | proving line |
|---|---|---|
| `Gamma` is a `property<float>` in the script registry; accessor thunks | `0x1417dc170` | `0x1417dcd0a LEA rdx,[0x14515fba0]` (SetGamma); `0x1417dcd3b LEA rdx,[0x14515fb90]` (GetGamma); `0x1417dcd61 LEA rdx,[0x14513c590]` (property<float>) |
| Config schema: name `Gamma`, type tag 3, getter `0x1417f2030`, setter `0x1417f2510` | `0x141231cb9` | `LEA rdx,[0x1450ff618]`; `mov byte [rsp+0x748],3`; `LEA rax,[0x1417f2030]` / `[0x1417f2510]` |
| `SetGamma` stores the value as **text** under `"Gamma"` in the engine settings document `0x1462bc4e8` | `0x1417f2510` | `0x1417f256f LEA rdx,[0x145197058]`; `0x1417f25a8 CALL 0x140053190` (float→text); `0x1417f25c4 mov rdi,[0x1462bc4e8]`; `0x1417f260c CALL 0x140fec6c0` |
| `GetGamma` looks the key up and parses with `strtod` | `0x1417f2030` | `0x1417f209c LEA rdx,[0x145197058]`; `0x1417f22a3 CALL 0x1443f4e84` |
| Applying it posts queue opcode **`0x12`** with a 4-byte float; fallback writes the device field directly | `0x1400e87dd`–`0x1400e8811` | `mov edx,0x12`; `mov edx,4` + `call [rax+0x38]`; `call [rax+0x40]`; `mov rax,[0x1462bc5e0]` / `movss [rax+0x34],xmm0` |
| Render-thread handler writes the same field | `0x141c46880` | `jump table 0x141c53648[0x12]`; `mov rax,[0x1462bc5e0]`; `mov dword [rax+0x34],ecx` |
| `cGammaAdjust` / `cInvGammaAdjusted` = `1/g` at `cbPerFrame+0x19c`/`+0x1a0` | `0x141e6835c`–`0x141e68395` | `movss xmm0,[rax+0x34]`; `subss/addss/divss`; `movss [rdi+0x19c],xmm1`; `movss [rdi+0x1a0],xmm1` |
| It is **not** a swapchain/`SetGammaRamp` call | — | no DXGI import in either path; `constants.fxh:144`; `functions.fxh:123` `GammaAdjust(x)=AbsPow(x,cGammaAdjust)`; `posteffect_aa_bloom.fx:500` |
| Clamp range | — | **NOT FOUND**: no `minss`/`maxss`/`comiss` in `SetGamma` or the apply block; the only bound is `g ≠ 0` |

**Rule:** one float, applied as `pow(|x|, 1/g)` at the end of `psBloomCombineAA`, after tone map and dither.

## 2. Upscaling / FSR 1.0

| claim | address | proving line |
|---|---|---|
| enum `0..5`; `>5` falls through to off | `0x141ee3207` | `mov ecx,[rax+0x7c]`; `cmp ecx,5`; `ja 0x141ee3246`; jump table `0x141ee3250` |
| enum → factor: `1.0, 1.3, 1.5, 1.7, 2.0, 1.0` | `0x141ee3222`–`0x141ee3246` | `movss` from `0x14550d8c8` (1.3), `0x14550d908` (1.5), `0x14550d970` (1.7), `0x14550da48` (2.0), `0x14550d868` (1.0) |
| render scale = `ceil(backbuffer / factor)` | `0x141c41115` / `0x141c41176` | jump tables `0x141c412b8`/`0x141c412d0`; `cvtsi2ss`/`divss`/`call 0x14499c1dc` (ceilf)/`cvttss2si` |
| `cUpscaleFactor` at `cbPerFrame+0x1a4` | `0x141e683a9` | `call 0x141ee3200`; `movss [rdi+0x1a4],xmm0` |
| `cUpscaleMipBias = (1 − 2^(factor−1)) · renderer[0x328]` at `+0x1a8` | `0x141e683b4`–`0x141e683dd` | `movss xmm6,[0x14550da48]`; `call 0x141ee3200`; `subss`; `call 0x1443fe4c0` (powf); `movaps`/`subss`; `mulss xmm1,[rbx+0x328]`; `movss [rdi+0x1a8],xmm1` |
| the multiplier at `renderer+0x328` | — | **NOT FOUND** (no writer located) |
| upscale pass is a **CAS** pass creating `CPostCAS_ResultTex`, gated on FSR > 0 | `0x141e84a13` | `mov edi,[rax+0x7c]`; `test edi,edi`; `jle 0x141e84a2f`; `lea r8,[0x14520e878]` (UTF-16 `CPostCAS_ResultTex`); `call 0x141ee3c60` |
| six read sites | `0x141c41115`, `0x141e84a13`, `0x141ee3207`, `0x141ee62eb`, `0x141ee63f9` | as above |
| sharpness constant | — | **NOT FOUND** (no `cUpscaleSharpness`/`cCASSharpness` string, no scalar store beside the CAS call) |

## 3. Posteffects

| claim | address | proving line |
|---|---|---|
| filmic branch predicate | `posteffect_aa_bloom.fx:452` (MSAA `:367`) | `if (cFilmicToneMapEnabled != 0.0 && cLightingDisplayMode == 0) FilmicToneMapping(...)` |
| `cFilmicToneMapEnabled` from a byte at `0x1462bc6e8+0x141`, written to `cbPerFrame+0x270` | `0x141e685a7`–`0x141e685b4` | `mov rcx,[0x1462bc6e8]`; `cmp byte [rcx+0x141],0`; `movss [rdi+0x270],xmm8` |
| non-filmic branch: `cExposure` × then `ToneMappingLite` | `posteffect_aa_bloom.fx:470`–`:477` | shipped source |
| stencil-gated darkening | `posteffect_aa_bloom.fx:458` (MSAA `:374`) | `if ((stencil & CIRCLE_INTERSECTION_AREA_REF) == 0) color.rgb *= cDarkeningFactor;` |
| the stencil bit is `0x20`, written only by build-grid geometry | `defines.fxh:77`; `misc.fx:1145-1147`; `borderline.fx:564-566` | `#define CIRCLE_INTERSECTION_AREA_REF 0x20`; `StencilRef = …` |
| `cDarkeningFactor = 1.0` when no build grid | `0x141ee6030` | `fVar22 = DAT_14550d868 (1.0)`; `mov [param_1+0xd4],fVar22` |
| the Posteffects **tier** `+0x6c` selecting the filmic branch | — | **NOT FOUND**: all 145 `[0x1462bc5e8]` loads scanned with a 72-byte window; no `[reg+0x6c]` read. The switch is the separate byte above |

## 4. Shadow — the tier changes neither partition count nor map size

| claim | address | proving line |
|---|---|---|
| one 2048² map; size written **only** by the ctor | `0x141e9dbc6` / `0x141e9dbd0` | `mov dword [rbx+0x1e4],0x800` / `[rbx+0x1e8],0x800`; image-wide pattern scan: exactly 2 hits, both in the ctor |
| partition count `+0x1ec` written only by the ctor (6 then 4) | `0x141e9dad5`, `0x141e9dbd8` | `mov dword [rbx+0x1ec],6` / `,4`; store-pattern scan: 2 ctor hits + 2 unrelated classes |
| active count 1–4 (ctor 4 + sun-angle test) | `0x141e9e3a0` | `case 4: +0x204 = FUN_141eaccd0(this) ? 3 : 2` (pre-existing) |
| `settings+0x54` has **no direct reader** | — | 145 settings loads scanned; the only `+0x54` hit (`0x141ee6317`) is a false positive (base reloaded to `[rcx+0x48]`) |
| it travels in the bulk messages carrying `settings+0x40…+0x7f` | `0x141c458eb`, `0x141c45994` | `mov dword [rax],8` / size `0x44` + 4× `movups`; and type `0xa`, size `0x40` |
| the consumer on the render thread | — | **NOT FOUND** |

**Answer:** the Shadow row cannot be a partition-count or map-size selector; both are `CShadowManager`
constants. Whatever it does is downstream of the message copy.

## 5. Feedback

| claim | address | proving line |
|---|---|---|
| `FeedbackQualityLevel` is read from the settings document, not `CEngineSettings` | `0x140a7070d` | `lea rdi,[0x1450ffab8]`; `call 0x1400aec00` (find); `call 0x1400adb00` (get int) |
| stored at `record + 0xd0 + adapterIndex*4` | `0x140a7077b` | `mov ecx,[rax]`; `mov rax,[rbp+0x40]`; `mov dword [rax+r13*4+0xd0],ecx` |
| the same function clamps the 13 tier slots to maxima from table `0x1451e3780` | `0x140a706c1`–`0x140a706d8` | `movzx edx,byte [r13+rsi*4+0x51e3780]`; `cmovae eax,edx`; loop `rsi<0xd` |
| what consumes `+0xd0` | — | **NOT FOUND** |

## 6. GraphicAdapter

Registration and a `GraphicAdapterChangedEvent` exist (`0x1417dcc3f`, strings `0x1450bfad8`,
`0x14509db70`). Whether `SetGraphicAdapter` recreates the D3D12 device is **UNKNOWN** (no device-create
call tied to it in the paths examined).

## 7. Remaining tier rows

| row | evidence | status |
|---|---|---|
| Terrain `+0x58` | direct readers `0x141d13488`, `0x141e78f42`, `0x141e790f6`, `0x141e792aa`, `0x141e889d2`, `0x141e88b86`, `0x141eb00a2`, `0x141eb0256` | readers PROVEN, effect **NOT DECODED** |
| Lighting `+0x50` | `0x141d8e8c7`, `0x141da64ea`, `0x141ebc2ed` (+ SSAO preset `0x14f8db933`) | readers PROVEN, not decoded |
| Texture `+0x5c` | no `[reg+0x5c]` read within 72 bytes of any settings load | **NOT FOUND** |
| Object `+0x74` / ViewDistance `+0x78` | `0x141c9dc5e` / `0x141da0fe5` | settled (consumers not decoded) |
| Shader `+0x68` | `0x141e98726` → `SHADER_QUALITY` | settled |
| Posteffects `+0x6c`, SMAA `+0x64` | no direct reader | **NOT FOUND** |

## Consequence for the viewer (Claude's side)

- **Gamma**: read the float and apply `pow(|x|, 1/g)` at the end of the post tail; no clamp exists in
  the engine, so do not invent one — clamp only to avoid `g = 0`.
- **FSR**: enum/factors/render scale/mip-bias formula are exact; the CAS sharpness and the
  `renderer+0x328` multiplier are NOT FOUND, so they must be reported as omissions if used.
- **Posteffects**: the filmic switch is a separate byte, not the tier; the stencil darkening needs
  stencil bit `0x20` from build-grid geometry.
- **Shadow**: the tier does not change the map; do not implement a per-tier partition count.
