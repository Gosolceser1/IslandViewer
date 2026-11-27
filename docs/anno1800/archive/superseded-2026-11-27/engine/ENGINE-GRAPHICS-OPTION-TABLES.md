# Graphics option tables in `Anno1800.exe`

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Static, read-only analysis of `Anno1800.exe` (411 MB, image base `0x140000000`, 18 sections,
279,568 `.pdata` RUNTIME_FUNCTIONs) with Capstone 5.0.7 and the inventory at
`%TEMP%\opencode\annore\inventory`. No Ghidra session was opened; every claim below is an address
plus the instruction that proves it, or a byte dump.

**Short answer.** The executable contains two real tables for the graphics rows:

1. a six-entry **GraphicsQuality preset enum** (`Low … Custom`) at **`0x145e64f08`** — names only;
2. a thirteen-entry **option list with one maximum tier per option** at **`0x145f046a0`** (names) /
   **`0x1451e3780`** (maxima), index-aligned with the thirteen slots
   `CEngineSettings + 0x4c + 4*i`.

The **per-preset values are not in the executable**. They are read from the client config document
(`engine.ini`, section `[RenderEngine]`, one element per preset, one child element per option) by
`0x140a70580`, clamped on load with the same maximum table. The **default** state of every slot in
the engine settings object is the sentinel `0x7fffffff`, written by the constructor `0x141c34cd0`;
the applier `0x141c35770` clamps that sentinel down to the option's maximum, so *unset = highest
tier*. The `ViewDistance` family is different again: its nine floats come from
`<EngineSettings><ViewDistance><QualityLevelN>` XML, not from the executable
(`0x141c352e0` → `0x141c72190`).

---

## 1. What was searched, and how much

### 1.1 Symbol inventory (`%TEMP%\opencode\annore\inventory\strings.tsv`, 110,261 rows)

| query | rows |
|---|---|
| `Quality` | 111 |
| `AntiAlias` | 6 |
| `Feedback` | 342 |
| `Quality\|AntiAlias\|Feedback` (union) | **458** |
| exact token `WaterQuality` | 2 (ASCII `0x1450e0610`, UTF-16 `0x14513c430`) |
| exact token `GraphicsQuality` | 2 (`0x14515fc68`, `0x145197068`) |
| exact token `AntiAlias` | 2 (`0x14515fbd8`, `0x145197040`) |
| exact token `FeedbackQualityLevel` | 1 (`0x1450ffab8`) |
| exact token `VSync` | 3 (`0x14515fbac`, `0x1451e9110` "VSYNC", `0x145197030`) |
| exact token `ViewDistance` | 2 (`0x14515fe80`, `0x145197480`) |
| exact tokens `TextureQuality`, `ShaderQuality`, `ShadowQuality`, `ObjectQuality`, `TerrainQuality`, `PostProcessing`, `LightingQuality`, `EffectQuality`, `Anisotrop*`, `ResolutionScale`, `DetailLevel` | **0 each** |

Consequence: the menu rows are `Texture`, `Shader`, `Shadow`, `Object`, `Terrain`, `Water`,
`Lighting`, `Posteffects`, `AntiAlias`, `Feedback`, `Upscaling`, `GraphicsQuality` — **not**
`TextureQuality` etc. The `*Quality` spellings that do exist are either gameplay properties
(`WaterQuality`/`AirQuality`/`SoilQuality` = ecosystem, `rdgs::CAreaEcoSystemManager`) or the
`FeedbackQualityLevel` config key.

### 1.2 Code references (RIP-relative)

Scan: every byte offset of `.text` (`0x04EC8000` = 82,608,128 bytes) and `.text1`
(`0x131FC600` = 320,849,408 bytes), 4 phase classes, `target = next_instruction + disp32`, then
**each hit re-decoded with Capstone from its true instruction start** (a hit counts only if a real
instruction ends exactly on the disp32 and its RIP operand resolves to the string).
403,457,536 bytes scanned, four passes each. 30 graphics strings → **66 confirmed references**,
listed in §2.

### 1.3 Data references (8-byte pointers)

Scan: every 8-byte aligned qword of every section except `.reloc`, compared against the target VAs
(numpy `searchsorted`).

* 8 target strings → **2 hits**: `0x1450e9888 -> 0x1450e0610` (gameplay `WaterQuality`, inside a
  gameplay property-descriptor list) and `0x145f046f8 -> 0x14515fe80` (row 11 of the thirteen-name
  table at `0x145f046a0`, see §4.2; that table sits in `.rdata` immediately after a frozen-Python
  blob, which is why the neighbourhood looks unrelated).
* 13-target sweep of the UTF-16 key pool `0x145196000…0x145198000` → **0 hits**; the four keys
  outside that pool (`Water` `0x14517e4f8`, `Object` `0x14513eff0`, `Terrain` `0x145169a58`,
  `Feedback` `0x145169af8`) plus `Gamma`/`Upscaling` → **0 descriptor hits** (only three generic
  `Feedback` pointers in gameplay/asset data). The keys are only ever built inline (`lea` + explicit
  length), never stored as pointers.
* `0x145f046a0`, `0x1451e3780`, `0x145e64f08`, `0x141c35770`, `0x141c352e0` as pointers → **0 hits**
  (they are reached with `lea`/`mov` off the image base, or are code).

### 1.4 Structure scan for a static preset table

Scanned every 8-byte-aligned offset of 27,287,552 bytes: every section except `.text`, `.text1`,
`.reloc`, `.idata`, `.edata` and `.rsrc` (`.xtext` 16,299,008; `.data` 3,355,136; `.link`
2,904,064; `.rdata` 4,453,888; the rest small), for a `0x40`-byte row = `{double, int, 13 ints}`
whose thirteen ints all fall inside the proven maxima `[2,3,4,2,2,3,1,2,1,1,4,4,5]`. **No row
survived that also appeared in a run of ≥2 at stride 0x40 with a plausible double.** The only
6-row and 5-row groups found are the *name* arrays of §4.1, not values. See §6 for the exact
wording of the absence claim.

---

## 2. Every code reference to a graphics option string

Owning function and size are the `.pdata` RUNTIME_FUNCTION covering the reference. `0x1417dc170`
(18,585 B) is the script-property registration for `COptionsManagerTextSource` (it names the class at
`0x1417dc1e6`); `0x14120dfb0` (273,925 B) is a second registration pass over the same property set.
Both are *code*, not data tables.

Inside `0x1417dc170` the pattern is `lea <reg>,[rip+func]` … `lea r8,[rip+name]` … `call 0x14408af60`
(register). The table below is the exact `lea r8` site and the property name it registers; the third
column is the implementation the *same* row registers (blank for a bare property name, which has no
implementation of its own). Every `Get*`/`Set*` row below is also present in `0x14120dfb0` with the
same function pointer (`0x141231c43 lea rax,[0x1417f1790]` for `GetGraphicsQuality` …
`0x1412323cd` for `SetTerrain`), so the mapping is double-sourced.

| name | name VA | `lea r8` | owning function | implementation registered on the same row |
|---|---|---|---|---|
| `GraphicsQuality` | `0x14515fc68` | `0x1417dccf0` | `0x1417dc170`+0xb80 (18585) | — |
| `SetGraphicsQuality` | `0x14515fb78` | `0x1417dcc59` | `0x1417dc170`+0xae9 | `0x1417e28e0` |
| `GetGraphicsQuality` | `0x14515fc78` | `0x1417dcc8a` | `0x1417dc170`+0xb1a | `0x1417e2950` |
| `Gamma` | `0x1450ff618` | `0x1417dcda5` | `0x1417dc170`+0xc35 | — |
| `SetGamma` | `0x14515fba0` | `0x1417dcd0a` | `0x1417dc170`+0xb9a | `0x1417e29b0` |
| `GetGamma` | `0x14515fb90` | `0x1417dcd3b` | `0x1417dc170`+0xbcb | `0x1417e2a30` |
| `VSync` | `0x14515fbac` | `0x1417dce5d` | `0x1417dc170`+0xced | — |
| `SetVSync` | `0x14515fbc8` | `0x1417dcdbf` | `0x1417dc170`+0xc4f | `0x1417e2a90` |
| `GetVSync` | `0x14515fbb8` | `0x1417dcdf0` | `0x1417dc170`+0xc80 | `0x1417e2b20` |
| `AntiAlias` | `0x14515fbd8` | `0x1417dcf0e` | `0x1417dc170`+0xd9e | — |
| `SetAntiAlias` | `0x14515fb08` | `0x1417dce77` | `0x1417dc170`+0xd07 | `0x1417e2b80` |
| `GetAntiAlias` | `0x14515fbe8` | `0x1417dcea8` | `0x1417dc170`+0xd38 | `0x1417e2bf0` |
| `Texture` | `0x14515fb18` | `0x1417dcfbf` | `0x1417dc170`+0xe4f | — |
| `SetTexture` | `0x14515fb30` | `0x1417dcf28` | `0x1417dc170`+0xdb8 | `0x1417e2c50` |
| `GetTexture` | `0x14515fb20` | `0x1417dcf59` | `0x1417dc170`+0xde9 | `0x1417e2cc0` |
| `Shader` | `0x14515fb3c` | `0x1417dd068` | `0x1417dc170`+0xef8 | — |
| `SetShader` | `0x14515fb58` | `0x1417dcfd9` | `0x1417dc170`+0xe69 | `0x1417e2d20` |
| `GetShader` | `0x14515fb48` | `0x1417dd015` | `0x1417dc170`+0xea5 | `0x1417e2d90` |
| `Lighting` | `0x14515fb68` | `0x1417dd109` | `0x1417dc170`+0xf99 | — |
| `SetLighting` | `0x14515fee0` | `0x1417dd08d` | `0x1417dc170`+0xf1d | `0x1417e2df0` |
| `GetLighting` | `0x14515fed0` | `0x1417dd0b6` | `0x1417dc170`+0xf46 | `0x1417e2e60` |
| `Shadow` | `0x14515feec` | `0x1417dd1aa` | `0x1417dc170`+0x103a | — |
| `SetShadow` | `0x14515ff08` | `0x1417dd12e` | `0x1417dc170`+0xfbe | `0x1417e2ec0` |
| `GetShadow` | `0x14515fef8` | `0x1417dd157` | `0x1417dc170`+0xfe7 | `0x1417e2f30` |
| `Water` | `0x1450763a8` | `0x1417dd24b` | `0x1417dc170`+0x10db | — |
| `SetWater` | `0x14515ff28` | `0x1417dd1cf` | `0x1417dc170`+0x105f | `0x1417e2f90` |
| `GetWater` | `0x14515ff18` | `0x1417dd1f8` | `0x1417dc170`+0x1088 | `0x1417e3000` |
| `Posteffects` | `0x14515ff38` | `0x1417dd2ec` | `0x1417dc170`+0x117c | — |
| `SetPosteffects` | `0x14515fe60` | `0x1417dd270` | `0x1417dc170`+0x1100 | `0x1417e3060` |
| `GetPosteffects` | `0x14515fe50` | `0x1417dd299` | `0x1417dc170`+0x1129 | `0x1417e30d0` |
| `Object` | `0x1450ea090` | `0x1417dd38d` | `0x1417dc170`+0x121d | — |
| `SetObject` | `0x14515fe70` | `0x1417dd311` | `0x1417dc170`+0x11a1 | `0x1417e3130` |
| `GetObject` | `0x14513ec30` | `0x1417dd33a` | `0x1417dc170`+0x11ca | `0x141750400` (from `0x14120dfb0`) |
| `ViewDistance` | `0x14515fe80` | `0x1417dd42e` | `0x1417dc170`+0x12be | — |
| `SetViewDistance` | `0x14515fea0` | `0x1417dd3b2` | `0x1417dc170`+0x1242 | `0x1417e31a0` |
| `GetViewDistance` | `0x14515fe90` | `0x1417dd3db` | `0x1417dc170`+0x126b | `0x1417e3210` |
| `Terrain` | `0x145075338` | `0x1417dd4cf` | `0x1417dc170`+0x135f | — |
| `SetTerrain` | `0x14515feb0` | `0x1417dd453` | `0x1417dc170`+0x12e3 | `0x1417e3270` |
| `GetTerrain` | `0x1451582d8` | `0x1417dd47c` | `0x1417dc170`+0x130c | `0x1417e32e0` |
| `Feedback` | `0x1450b8bf8` | `0x1417dd611` | `0x1417dc170`+0x14a1 | — |
| `SetFeedback` | `0x14515fdf0` | `0x1417dd595` | `0x1417dc170`+0x1425 | `0x1417e3430` |
| `GetFeedback` | `0x145158430` | `0x1417dd5be` | `0x1417dc170`+0x144e | `0x1417e34a0` |
| `Upscaling` | `0x1450ffaa8` | `0x1417dd6b2` | `0x1417dc170`+0x1542 | — |
| `SetUpscaling` | `0x14515fe10` | `0x1417dd636` | `0x1417dc170`+0x14c6 | `0x1417e3500` |
| `GetUpscaling` | `0x14515fe00` | `0x1417dd65f` | `0x1417dc170`+0x14ef | `0x1417e3570` |

(Bare property names are stored in `.xtext` at the address in the `lea r8` column. Not all of them
are in the `0x14515f…` pool: `Water`/`Object`/`Terrain` reuse the same literals as the thirteen-name
table of §4.2, while `GetObject`/`GetTerrain`/`GetFeedback` are at `0x14513ec30`, `0x1451582d8`,
`0x145158430`.)

Other code references found by the same scan, outside the registry:

| string | VA | xref | owning function |
|---|---|---|---|
| `ViewDistance` | `0x14515fe80` | `0x141c721b9` `lea edx,[rip+0x34edcc1]` | `0x141c72190`+0x29 (768) — XML tier reader |
| `FeedbackQualityLevel` | `0x1450ffab8` | `0x140a7070e` `lea rdi,[rip+0x468f3a4]` | `0x140a70580`+0x18e (884) — ini preset reader |
| `Texture` | `0x14515fb18` | `0x1420e5cf5`, `0x14fd08f1f`, `0x14fd08f4f`, `0x14fcb1b7c`, `0x14fcb1bac`, `0x141231e88` | `0x1420e5cb0`+0x45 (476), `0x14fd08eb0`+0x6f/0x9f (181), `0x14fcb1b20`+0x5c/0x8c (162), `0x14120dfb0`+0x23ed8 |
| `WaterQuality` | `0x1450e0610` | `0x140fb460f`, `0x141213b77` | `0x140fb4230`+0x3df (2989), `0x14120dfb0`+0x5bc7 — **gameplay**, not graphics |
| `GraphicQuality` | `0x1451399b0` | `0x140f5eebc` `lea esi,…` | `0x140f5e990`+0x52c (1564) — savegame/profile document |

`0x1417dc170` contains **364** `lea r8,[rip+…]` string references in total (all settings rows, not
only graphics). `0x140a70580` is the only reader of `FeedbackQualityLevel` in the image.

---

## 3. The three layers (what actually maps to what)

```
menu row            config-store key         engine.ini preset child        CEngineSettings slot
[Options AntiAlias]  L"AntiAlias"  ─────┐
                                          ├─ "Anti-Aliasing"  ─────────────►  +0x60  (index 5)
                     (no registry key) ───┘   "SMAA"          ─────────────►  +0x64  (index 6)
[Options Texture]    L"Texture"                          "Texture"    ────►  +0x5c  (index 4)
…                                                                             +0x4c + 4*i
[Options GraphicsQuality] L"GraphicsQuality" ───► [RenderEngine] QualitySetting = Low…Custom
```

1. **Menu → config store.** `Set<Name>` / `Get<Name>` (registered by `0x1417dc170`) build the
   UTF-16 key inline and read/write a string-keyed configuration document reached through the
   pointer at `0x1462bc4e8`.
2. **Config store → engine settings.** The `[RenderEngine]` block of the client config document
   carries one element per preset (`Low`, `Medium`, …), each with one child element per option
   (`Water`, `Lighting`, …), read by `0x140a6f7a0` → `0x140a70580`. (That the registry store at
   `0x1462bc4e8` and this stream are the same document is not established here; both are the client
   configuration API.)
3. **Engine settings.** `CEngineSettings` keeps thirteen tier indices as dwords at
   `+0x4c + 4*i`, plus a second, unrelated `ViewDistance`-family record at `+0x90` (eight scalar
   floats + a ten-float LOD distance array).

### 3.1 `CEngineSettings` slots and defaults

Constructor `0x141c34cd0` (`CEngineSettings`, `.pdata` 1081 B; stores the singleton at
`0x141c34fa2`, `mov [rip+0x468763f],rdi` → `0x1462bc5e8`) writes:

```
0x141c34d71  mov dword ptr [rdi+0x4c], 0x7fffffff
0x141c34d78  mov dword ptr [rdi+0x50], 0x7fffffff
…            (0x54,0x58,0x5c,0x60,0x64,0x68,0x6c,0x70,0x74,0x78 until:)
0x141c34dc5  mov qword ptr [rdi+0x7c], 0x7fffffff
```

`0x7fffffff` is the "not set" sentinel (it is also the NaN bit pattern, which is why the same
constant is used for the float slots at `+0x48…+0x8c`). The twelve dword stores plus the qword at
`+0x7c` (encoding `48 C7 47 7C FF FF FF 7F`, which writes `0x7fffffff` at `+0x7c` and `0` at
`+0x80`) give exactly the thirteen option slots of §4.2. `0x141c34deb` then calls `0x141c720f0` with
`rdi+0x90`, which writes the `ViewDistance`-family record:

```
0x141c720f0  +0x00 0x44480000 800.0f      +0x04 0x491c4000 640000.0f
0x141c720f9  +0x08 0x44480000 800.0f      +0x0c 0x491c4000 640000.0f
0x141c72100  +0x10 0x43480000 200.0f      +0x14 0x471c4000 40000.0f
0x141c72107  +0x18 0x44480000 800.0f      +0x1c 0x491c4000 640000.0f
0x141c7210e  +0x20 0x3fb33333 1.4f        +0x24 0x3f800000 1.0f
0x141c7211c  +0x28 0x41800000 16.0f       +0x2c 0x3c23d70a 0.01f
0x141c7212a  +0x30 20.0f  +0x34 60.0f  +0x38 140.0f  +0x3c 200.0f  +0x40 400.0f
0x141c72146  +0x44 400.0f +0x48 3600.0f +0x4c 19600.0f +0x50 40000.0f +0x54 160000.0f
```

(`+0x30…+0x57` = the `LODDistances` array: ten floats in the constructor, last one starting at
`+0x54`; the reader fills `LOD%d` at `0x141c72283`.)

Everything else in the constructor is unrelated (file system, text, audio rows); the thirteen option
slots are the thirteen `0x7fffffff` dwords.

### 3.2 The applier, and the "unset = maximum" rule

`0x141c35770` (90 B) `+ 0x141c358fb` (378 B) is
`ApplyQualityBlock(renderDevice*, const int block[16])`; it always writes the global
`CEngineSettings` at `0x1462bc5e8` (`0x141c3577f mov rbx,[rip+0x4686e62]`). `block` is 0x40 bytes:
`{double @+0x00, int @+0x08, thirteen ints @+0x0c…+0x3c}`.

```
0x141c35793  mov dword ptr [rbx+0x1b0], 0                ; clear the change flags
0x141c3579d  call 0x1443d8d00                            ; memcmp(settings+0x40, block, 0x40)
0x141c357a4  jne 0x141c357b2                             ; differs -> apply
0x141c357e5  mov r9d, dword ptr [rdi + r8*4 + 0xc]       ; value
0x141c357f0  mov edx, dword ptr [rsi + r8*4]             ; rsi = 0x1451e3780 (max table)
0x141c3581b  cmp edx, r9d
0x141c3581e  cmovge edx, r9d                             ; edx = min(max, value)
0x141c35822  mov dword ptr [rdi + r8*4 + 0xc], edx
0x141c35827  inc r8 / cmp r8,0xd / jl 0x141c357e5        ; thirteen iterations
```

then the same thirteen limits are re-applied as immediates (an independent second encoding of the
same table):

```
0x141c35850  [rdi+0x0c] ≤ 2   (Water)       0x141c35875  [rdi+0x18] ≤ 2   (Terrain)
0x141c3585a  [rdi+0x10] ≤ 3   (Lighting)    0x141c35884  [rdi+0x1c] ≤ 2   (Texture)
0x141c35866  [rdi+0x14] ≤ 4   (Shadow)      0x141c35893  [rdi+0x20] ≤ 3   (Anti-Aliasing)
0x141c358a0  [rdi+0x24] ≤ 1   (SMAA)        0x141c358af  [rdi+0x28] ≤ 2   (Shader)
0x141c358bc  [rdi+0x2c] ≤ 1   (PostEffects) 0x141c358c6  [rdi+0x30] ≤ 1   (VSYNC)
0x141c358d0  [rdi+0x34] ≤ 4   (Object)      0x141c358dc  [rdi+0x38] ≤ 4   (ViewDistance)
0x141c358e6  [rdi+0x3c] ≤ 5   (FSRUpscaling)
```

and finally copies the block into the live object, in the same index order:

```
0x141c35950  [rbx+0x4c] = [rdi+0x0c]     0x141c35962  [rbx+0x58] = [rdi+0x18]
0x141c35956  [rbx+0x50] = [rdi+0x10]     0x141c35968  [rbx+0x5c] = [rdi+0x1c]
0x141c3595c  [rbx+0x54] = [rdi+0x14]     …             [rbx+0x7c] = edx
```

`cmovge edx, r9d` with `r9d = 0x7fffffff` leaves `edx = max`, so an unset slot becomes the
**highest** tier. (Same for the immediate block: `2 >= 0x7fffffff` is false, so `eax` stays 2.)

### 3.3 The x86 detail that identifies the block layout

`0x141c42600` copies the source block from `[rdx]`, `[rdx+0x10]`, `[rdx+0x20]`, `[rdx+0x30]` with
four `movups` (`0x141c4260a…0x141c4263b`) and calls `0x141c35770`. So the block is exactly 0x40 bytes:
`{double at +0x00, int at +0x08, 13 ints at +0x0c…+0x3c}`. `0x140a70580`'s per-preset array is a
13-**byte** array (`mov byte ptr [r14+rsi]`), so the byte→dword widening happens between the ini
reader and this block; that widening function is not in the paths examined (§7, target 4).

---

## 4. The tables

### 4.1 GraphicsQuality preset enum — **FOUND**

`0x145e64f08`, six 8-byte little-endian pointers, in this order (bytes shown):

```
0x145e64f08  e8 4d 05 45 01 00 00 00   -> 0x145054de8  L"Low"
0x145e64f10  e0 4d 05 45 01 00 00 00   -> 0x145054de0  L"Medium"
0x145e64f18  fc 4d 05 45 01 00 00 00   -> 0x145054dfc  L"High"
0x145e64f20  f0 4d 05 45 01 00 00 00   -> 0x145054df0  L"VeryHigh"
0x145e64f28  10 4e 05 45 01 00 00 00   -> 0x145054e10  L"UltraHigh"
0x145e64f30  04 4e 05 45 01 00 00 00   -> 0x145054e04  L"Custom"
```

The targets are not in address order (they are laid out by string length), so the order above is an
explicit enum order, not an accident of layout. Two consumers:

* `0x140a70370` (515 B) resolves the config value `QualitySetting` to an index:
  `0x140a703b7 mov rdx,[rsi+rax*8]` with `rsi = 0x145e64f08`, then a wide-string compare against the
  file value; the match index is stored `0x140a704fc mov [r14+0x3c],edi`, loop bounded at
  `0x140a704f2 cmp edi,6`.
* `0x140a70580` selects the preset element:
  `0x140a705b0 mov rdx,[rax+r13*8+0x5e64f08]` (`rax` = image base), then
  `0x140a705bb call 0x1400c3940` (enter that element).

Two further name arrays exist for UI/enum-to-text use, not for values: `0x145054ba8` (six entries,
Low…Custom) and `0x1450ec5c8` (five entries, Low…UltraHigh, no Custom). Neither is followed by
per-option numbers.

### 4.2 The thirteen-option list, with maximum tier — **FOUND**

Names at `0x145f046a0` (13 qwords), maxima at `0x1451e3780` (13 dwords, then a 0 terminator):

| i | name pointer | string (ASCII) | max | menu row | menu choices |
|---:|---|---|---:|---|---:|
| 0 | `0x1450763a8` | `Water` | 2 | Water | 3 |
| 1 | `0x14515fb68` | `Lighting` | 3 | Lighting | 4 |
| 2 | `0x14515feec` | `Shadow` | 4 | Shadow | 5 |
| 3 | `0x145075338` | `Terrain` | 2 | Terrain | 3 |
| 4 | `0x14515fb18` | `Texture` | 2 | Texture | 3 |
| 5 | `0x1451e9100` | `Anti-Aliasing` | 3 | AntiAlias | 4 |
| 6 | `0x1451e90f8` | `SMAA` | 1 | — (no row) | — |
| 7 | `0x14515fb3c` | `Shader` | 2 | Shader | 3 |
| 8 | `0x1451e9118` | `PostEffects` | 1 | Posteffects | 2 |
| 9 | `0x1451e9110` | `VSYNC` | 1 | VSync | toggle |
| 10 | `0x1450ea090` | `Object` | 4 | Object | 5 |
| 11 | `0x14515fe80` | `ViewDistance` | 4 | View Distance | 5 |
| 12 | `0x1451e9138` | `FSRUpscaling` | 5 | Upscaling | 5 |

Raw maxima at `0x1451e3780`:
`02 00 00 00  03 00 00 00  04 00 00 00  02 00 00 00  02 00 00 00  03 00 00 00  01 00 00 00
 02 00 00 00  01 00 00 00  01 00 00 00  04 00 00 00  04 00 00 00  05 00 00 00  00 00 00 00`.

Both arrays are bracket-terminated, which fixes their extent structurally: `0x145f04698` and
`0x145f04708` are zero qwords (so the name array is exactly 13 entries), and the maxima array ends
with the zero dword at `0x1451e37b4`, after the thirteenth value.

Index alignment is proven twice, independently:

* **reader** `0x140a70580`: for `i` in 0..12 it reads element `name[i]`
  (`0x140a70605 mov rdi,[r13+rsi*8+0x5f046a0]`), stores it into the record's byte `i`
  (`0x140a70647 mov [r14+rsi],cl`) and clamps it with `max[i]`
  (`0x140a706c1 movzx edx, byte ptr [r13+rsi*4+0x51e3780]` /
  `0x140a706d5 cmovae eax, edx`).
* **text dump** `0x141cd13c0` (382 B): for `i` in 0..12 it prints `name[i]` and
  `*(int*)(settings + 4*i + 0x4c)` — `0x141cd147c mov r9d,[r14+rax*4+0x4c]`,
  `0x141cd1481 mov r8,[rsi]`, format `0x1451ec210` = `L" %hs: %d"`, separator
  `0x1450c5df4` = `L","`.

So slot `i` of the engine settings object *is* option `name[i]`, and `max[i]` is its highest legal
index. The applier's hardcoded clamp block (§3.2) reproduces the same thirteen numbers in the same
order, which is a third, independent encoding.

`FSRUpscaling` is the one row where `max` (5) does not equal `menu choices − 1` (4). The value is
also remapped when the settings document is loaded: `0x140a70865` switches on 0..5 through the
jump table at `0x140a708dc` to a stored byte 0/1/1/2/2/5 (`0x140a7087d`, `…883`, `…889`,
`…88f`, table `8f 08 a7 00 | 7d 08 a7 00 | 7d 08 a7 00 | 83 08 a7 00 | 83 08 a7 00 | 89 08 a7 00`).
The extra state is real; whether the menu ever offers it is not decidable from the exe.

### 4.3 The config-store keys (menu name → key string)

Each `Set*`/`Get*` implementation builds `std::wstring(key, length)` inline. Most keys sit in the
packed pool `0x145196fd0…0x1451974c0`; `Water`, `Object`, `Terrain` and `Feedback` are separate
literals elsewhere in `.xtext`. Getter/setter addresses are from the registration (§2) and are
cross-confirmed by the generated pass `0x14120dfb0`, which stores the same function pointers.

| menu row | key VA | len | Get | Set | value type |
|---|---|---:|---|---|---|
| GraphicsQuality | `0x145197068` | 15 | `0x1417f1790` | `0x1417f1c40` | int |
| Gamma | `0x145197058` | 5 | `0x1417f2030` | `0x1417f2510` | float |
| VSync | `0x145197030` | 5 | `0x1417f2900` | `0x1417f2d90` | bool |
| AntiAlias | `0x145197040` | 9 | `0x1417f31b0` | `0x1417f3660` | int |
| Texture | `0x145197008` | 7 | `0x1417f3a50` | `0x1417f3f00` | int |
| Shader | `0x145196ff8` | 6 | `0x1417f42f0` | `0x1417f47a0` | int |
| Lighting | `0x145197018` | 8 | `0x1417f4b90` | `0x1417f5040` | int |
| Shadow | `0x145196fd0` | 6 | `0x1417f5430` | `0x1417f58e0` | int |
| Water | `0x14517e4f8` | 5 | `0x1417f5cd0` | `0x1417f6180` | int |
| Posteffects | `0x145196fe0` | 11 | `0x1417f6570` | `0x1417f6a20` | int |
| Object | `0x14513eff0` | 6 | `0x141750400` | `0x1417f6e10` | int |
| ViewDistance | `0x145197480` | 12 | `0x1417f7200` | `0x1417f76b0` | int |
| Terrain | `0x145169a58` | 7 | `0x1417f7aa0` | `0x1417f7f50` | int |
| FixSunPosition | `0x1451974a0` | 14 | `0x1417f8340` | `0x1417f87d0` | bool |
| Feedback | `0x145169af8` | 8 | `0x1417f8bf0` | `0x1417f90a0` | int |
| Upscaling | `0x145197430` | 8 | `0x1417f9490` | `0x1417f9940` | int |

Evidence for one row, in full (`GetAntiAlias` `0x1417f31b0`, 1187 B):

```
0x1417f320a  lea r8d, [r12 + 9]                       ; length 9
0x1417f320f  lea rdx, [rip + 0x39a3e2a]               ; 0x145197040  L"AntiAlias"
0x1417f321b  call 0x14004e610                         ; wstring(key, 9)
0x1417f32fe  mov rcx, [rip + 0x4ac91e3]               ; 0x1462bc4e8, the config document
0x1417f3305  call 0x140737270                         ; get document/find
0x1417f33c6  mov r14d, r12d                           ; r12 == 0  -> default result 0
0x1417f33f2  mov r8d, 0xa                             ; radix 10
0x1417f33ff  call 0x1443e9640                         ; parse the value text
0x1417f3411  cmp dword ptr [rax], r14d                ; errno == 0 ?
0x1417f3414  cmove r14d, esi                          ; accept parsed value
0x1417f362c  mov eax, r14d
```

The same `mov r14d,r12d` / `cmove r14d,esi` pair appears in `GetTexture` (`0x1417f3c66`,
`0x1417f3cb4`) and `GetWater` (`0x1417f5ee6`, `0x1417f5f34`): **absent key → 0**, not a shipped
default. The config value is a *string*; the getters parse it as a base-10 integer.

### 4.4 Engine settings document (`engine.ini`) reader — **FOUND, values not in the exe**

`0x140a6f7a0` (3009 B) is the `[RenderEngine]` reader. It enters the section
(`0x140a6f830 lea rdx,"RenderEngine"`), reads the scalar rows (`Adapter` → `+0xc`, `DeviceType`
→ `+0x10`, `PreloadConfigs` → `+0x30`, …), then:

```
0x140a6f91e  call 0x140a70370                      ; QualitySetting string -> index
0x140a6f930  mov r8d, esi                          ; i = 0..5
0x140a6f939  call 0x140a70580                      ; enter preset name[i], read 13 options
0x140a6f940  cmp esi, 6 / jb 0x140a6f930
```

`0x140a70580` (884 B), inside preset element `i`:

```
0x140a70600  mov r14, [r12+0x40]                   ; 13-byte value array of preset i
0x140a70605  mov rdi, [r13+rsi*8+0x5f046a0]        ; name[i]
0x140a7063f  call 0x1400adb00                      ; read child element
0x140a70647  mov byte ptr [r14+rsi], cl            ; store value i
0x140a706c1  movzx edx, byte ptr [r13+rsi*4+0x51e3780]   ; max[i]
0x140a706d5  cmovae eax, edx                       ; clamp on load
0x140a7070d  lea rdi, "FeedbackQualityLevel"       ; separate row, not in the 13
0x140a7077b  mov [rax+r13*4+0xd0], ecx             ; stored as a dword, unclamped
0x140a707df  lea r14, "Upscaling"                  ; separate row
0x140a70865  cmp ecx,5 / ja default                ; 0..5 -> byte 0/1/1/2/2/5
```

So each of the six presets carries thirteen byte values plus `FeedbackQualityLevel` (dword) and
`Upscaling` (dword). The exe **clamps** them but does not contain them.

### 4.5 `ViewDistance` family (`QualityLevelN`) — values in XML, not in the exe

`0x141c352e0` (630 B):

```
0x141c35308  lea rdx, "EngineSettings" / call 0x14008c250        ; enter <EngineSettings>
0x141c35322  mov rdx, [0x145f046f8]                              ; L"ViewDistance" (row 11 ptr)
0x141c3532c  call 0x14008c250                                    ; enter <ViewDistance>
0x141c35339  mov r12d, 5                                         ; at most five tiers
0x141c3533f  … (0x141c35361: count = (end-begin)/0x58)
0x141c3539d  lea rdx, "QualityLevel%d"                           ; element name
0x141c35416  call 0x141c72190                                    ; read the nine floats + LODs
```

`0x141c72190` (768 B) writes eight scalar floats at `+0x00, +0x08, +0x10, +0x18, +0x20, +0x24,
+0x28, +0x2c` and the `LODDistances` array at `+0x30…+0x54` of a `0x58`-byte record
(`0x141c354b8 add r14,0x58`). Element names: `ViewDistance` (`0x141c721b8`), `ObjectViewDistance` (`0x141c721cb`),
`ClusterStartDistance` (`0x141c721de`), `ClusterViewDistance` (`0x141c721f4`),
`TerrainCacheSizeFactor` (`0x141c72207`), `DClusterCacheSizeFactor` (`0x141c7221a`),
`MinimumObjectSizeInPixels` (`0x141c7222d`), `PropFadeDistanceMultiplier` (`0x141c72240`),
`LODDistances`/`LOD%d` (`0x141c72252`, `0x141c72283`).

This is the only graphics row family whose *per-tier numbers* exist in shipped data (see
`ENGINE-GRAPHICS-SETTINGS.md` §7); the exe supplies only the constructor defaults of §3.1.
`ENGINE-GRAPHICS-SETTINGS.md` calls these "the nine fields" — eight scalars plus the LOD array.

---

## 5. Verdict per requested option

| requested name | verdict | evidence |
|---|---|---|
| `WaterQuality` | **NOT a graphics option.** The graphics row is `Water` (slot 0, max 2). `WaterQuality` is the ecosystem property (`0x1450e0610`, gameplay descriptor at `0x1450e9888`, reader `0x140fb4230`). | §1.1, §2 |
| `AntiAlias` | **FOUND** — slot 5, engine name `Anti-Aliasing`, max 3 (Off/2x/4x/8x = 0..3), plus `SMAA` slot 6 max 1 | §4.2 |
| `FeedbackQualityLevel` | **FOUND as a config key, range NOT FOUND** — `lea` at `0x140a7070d`, read at `0x140a70770`, written at `0x140a707b4`, stored at `record + index*4 + 0xd0` (`0x140a7077b`), no clamp anywhere in the exe | §4.4 |
| `TextureQuality` | **FOUND** — menu `Texture` → slot 4, max 2 (Low/Medium/High = 0..2) | §4.2 |
| `ShaderQuality` | **FOUND** — slot 7, max 2 | §4.2 |
| `ShadowQuality` | **FOUND** — slot 2, max 4 | §4.2 |
| `ObjectQuality` | **FOUND** — slot 10, max 4 | §4.2 |
| `TerrainQuality` | **FOUND** — slot 3, max 2 | §4.2 |
| `PostProcessing` | **FOUND** — menu `Posteffects` → slot 8, max 1 (Low/High) | §4.2 |
| `LightingQuality` | **FOUND** — slot 1, max 3 | §4.2 |
| `GraphicsQuality` (preset) | **FOUND** — six ordered names `Low, Medium, High, VeryHigh, UltraHigh, Custom` at `0x145e64f08` | §4.1 |
| `ViewDistance` | **FOUND (tier index)** — slot 11, max 4; the nine floats are XML, not binary | §4.2, §4.5 |
| `Upscaling` | **FOUND** — slot 12, max 5, plus the 0/1/1/2/2/5 remap | §4.2 |
| `Gamma` | **PARTIAL** — key `Gamma` (`0x145197058`, len 5), float, getter `0x1417f2030`, setter `0x1417f2510`; the getter zeroes its result (`0x1417f207e xorps xmm0,xmm0`) so the absent-key default is 0.0; **slider range NOT FOUND** | §4.3 |
| default tier per preset | **NOT FOUND IN THE BINARY** — the values are read from `engine.ini`; the engine object's own default is the `0x7fffffff` sentinel, which clamps to the maximum tier | §3.1, §3.2 |

---

## 6. Absence claims — exact scans

* **No data table of option name → values.** Every 8-byte-aligned qword of `.text`
  (82,608,128 B), `.xtext` (16,299,008 B), `.rdata` (4,453,888 B), `.sdata`, `.data`, `.data2`,
  `.sxdata` was compared against the thirteen name VAs of §4.2, the seventeen key VAs of §4.3, and
  the six preset names of §4.1: **zero** descriptor hits. The only hits at all are the two name
  arrays of §4.1, the thirteen-name table of §4.2 itself, and three generic `Feedback` pointers in
  gameplay data. A descriptor table of the usual `{name*, …}` form would have produced one hit per
  row.
* **No inline copy of an option name.** The option tokens occur at most four times each in
  `strings.tsv` (`Object` 4, `Water` 3, `Posteffects` 3, `VSync` 3, `Shadow` 2, `Texture` 2,
  `Shader` 2, `Lighting` 2, `Terrain` 2, `AntiAlias` 2, `ViewDistance` 2, `Upscaling` 2, `Gamma` 2),
  and every occurrence is accounted for: the registry pool, the thirteen-name table, the UTF-16 key
  pool, or a gameplay/path string. A fixed-stride descriptor with an inline name array would need
  one occurrence per row and would show up as a run of same-shaped blocks; there is none.
* **No static 6×13 preset table.** 0x40-byte rows `{double, int, 13 ints}` with all thirteen ints
  inside `[2,3,4,2,2,3,1,2,1,1,4,4,5]` were searched at every 8-byte offset of 27,287,552 bytes of
  section data (all sections except `.text`, `.text1`, `.reloc`, `.idata`, `.edata`, `.rsrc`); no run
  of ≥2 rows with a plausible `double` field exists. The six- and five-entry groups that do exist
  are the name arrays of §4.1.
* **The maximum table has three encodings, all agreeing.** `0x1451e3780` is loaded directly once
  (`0x141c357b7 lea rsi,…`), indexed as `[imagebase + i*4 + 0x51e3780]` at `0x140a706c1` in the ini
  reader (the image base is materialised at `0x140a705ef lea r13,[rip-0xa705f6]`), and re-written as
  thirteen immediates at `0x141c3583a…0x141c358f2`. There is no fourth copy.

Wording: these are **"not found in the paths examined"**, not "does not exist". The unexamined
paths are §7.

---

## 7. Corrections to earlier documents (evidence-based)

* `ENGINE-GRAPHICS-SETTINGS.md` §2 says `FUN_1417e3270` is "the thin shim for `ViewDistance`'s
  getter and forwards to `FUN_1417f7f50`; the setter side forwards to `FUN_1417f6e10`".
  Instruction evidence: `0x1417e3270` is registered as **`SetTerrain`** (`0x1417dd453 lea r8,
  "SetTerrain"`), `0x1417f7f50` is `SetTerrain`'s body (`0x1412323cd`), and `0x1417f6e10` is
  **`SetObject`** (`0x141232299`). `SetViewDistance` is `0x1417e31a0` → `0x1417f76b0`.
* `ENGINE-SETTINGS-MENU-DATA.md` §1 says "the per-option quality tables … are compiled into the
  executable". That is true for the per-option **maximum** (§4.2) and the **preset names** (§4.1),
  and false for the **per-preset values**, which are read from `engine.ini` (§4.4).

---

## 8. Exact follow-up decompile targets

1. **`0x140a6de00`** (1733 B) and **`0x140a6e4d0`** (2355 B) — the two entry points that call
   `0x140a6f7a0`. Question: is `0x140a70580` also called with a *write* stream to create a default
   `engine.ini` on first run, and where do the six preset elements come from then? (The function is
   direction-polymorphic: `0x140a70624 cmp byte ptr [rbx+0x18],0` selects read vs write.)
2. **What initialises `[settingsObject+0x3c]`** (the active preset index) and whether the object is
   constructed with `Custom`. Read `0x140a70391 mov eax,[rcx+0x3c]` and its constructor.
3. **The widening 13-byte → 13-dword conversion** between `0x140a70580`'s record (`byte [r14+rsi]`)
   and the 0x40-byte block that `0x141c42600`/`0x141c35770` consume. Locate the caller of
   `0x141c42600` at `0x141c3574a` (inside `0x141c356d0`) and the virtual `[rdi]+0x30` it invokes.
4. **`0x141c3f7b0`** (2860 B, the settings-manager constructor; calls `0x141c34cd0`… and
   `0x141c42600` at `0x141c3f9f8`/`0x141c3fa0c`). Question: are the six preset rows seeded with
   defaults there?
5. **`0x141c46522`** (inside the 55,876-byte render-side function `0x141c46150`): the third caller of
   `0x141c42600`. This is the per-frame/on-change apply path; decode what triggers it.
6. **`0x140a70370`'s string compare** (`0x140a70436…0x140a70497`) — confirm the `QualitySetting`
   value is a *name* (not an index) and what happens on an unknown value.
7. **`FeedbackQualityLevel` range** — no clamp in `0x140a70580`; find every consumer of
   `record+index*4+0xd0` to bound it (start from the object built by `0x140a6f7a0`).
8. **`0x141c352e0` counters** — the five-tier cap `0x141c35339 mov r12d,5` is a hard limit; check
   whether a sixth `QualityLevel5` in XML is ignored (it is, by `cmovle r12d,edx`).
9. **Gamma range** — `0x1417f2030` (getter) / `0x1417f2510` (setter) forward into `0x1417f2030`'s
   parser; the slider bounds are not in the registry and were not found in the paths examined.

---

## 9. Reproduction

Tools used (all in `%TEMP%\opencode\optscan\`, read-only against the image):

| script | purpose |
|---|---|
| `opt_pe.py` | PE sections, `.pdata` lookup, VA↔file mapping |
| `opt_hex.py` | hex + ASCII dump of a VA range |
| `opt_dis.py` / `opt_win.py` | Capstone disassembly, rip-target annotated, function-bounded |
| `opt_ripscan.py` | 4-phase RIP-relative scan + Capstone confirmation |
| `opt_refs.py` / `opt_qrange.py` | 8-byte pointer scans (exact VAs / ranges) |
| `opt_rangescan.py` | references into a whole string pool |
| `opt_callers.py` | direct `call`/`jmp rel32` callers |
| `opt_preset_scan.py` | 0x40-byte preset-row structure scan |

Key addresses, one line each:

```
CEngineSettings singleton        0x1462bc5e8   (stored by 0x141c34fa2)
CEngineSettings ctor             0x141c34cd0   defaults 0x7fffffff at +0x4c..+0x80
ViewDistance record ctor         0x141c720f0   9 floats + 10 LODs
ViewDistance tier reader         0x141c72190   <QualityLevelN>
ViewDistance tier loop           0x141c352e0   min(5, count), stride 0x58
quality block applier            0x141c35770 + 0x141c358fb
quality block applier caller     0x141c42600   copies 0x40-byte block
preset apply helper              0x141c356d0
preset name table                0x145e64f08   6 x wchar_t*
option name table                0x145f046a0   13 x char*
option max table                 0x1451e3780   13 x dword
option text dump                 0x141cd13c0   " %hs: %d" over +0x4c+4*i
engine.ini reader                0x140a6f7a0   [RenderEngine]
per-preset reader                0x140a70580   read+write, clamps on read
```

## 10. Cross-check with the shipped menu (game installed, 2026-11-08)

`SequenceCore --dump-settings "<game>"` reads the shipped `assets.xml` `SettingsMenu`
`GraphicSettings`: **19 controls**. Twelve of the thirteen exe options map to a control, and for
every one of those twelve the exe maximum is exactly `shipped choices - 1`:

| shipped control | choices | exe option | exe max | max = choices-1 |
|---|---:|---|---:|---|
| Graphics Quality | 6 | preset enum (Low..Custom) | 5 | yes |
| Enable V-Sync | 2 | VSYNC | 1 | yes |
| Anti-Aliasing | 4 | Anti-Aliasing | 3 | yes |
| Texture Quality | 3 | Texture | 2 | yes |
| Shader Quality | 3 | Shader | 2 | yes |
| Lighting Quality | 4 | Lighting | 3 | yes |
| Shadow Quality | 5 | Shadow | 4 | yes |
| Water Quality | 3 | Water | 2 | yes |
| Post-Processing | 2 | PostEffects | 1 | yes |
| Object Quality | 5 | Object | 4 | yes |
| View Distance | 5 | ViewDistance | 4 | yes |
| Terrain Quality | 3 | Terrain | 2 | yes |
| FidelityFX Super Resolution | 5 | FSRUpscaling | **5** | **no (off by one)** |
| Crowds | 5 | *(not in the 13)* | - | n/a |
| *(not a control)* | - | SMAA | 1 | n/a |

Gamma, Window Mode, Fix Sun Position, No Italics and Only Use Sans-Serif Fonts are shipped
controls but are not in the 13-entry option table.

This is the game data confirming the exe's option list and its maximum semantics. The one
mismatch, FSRUpscaling, is recorded as an open question rather than rounded away.

## 11. The applier's clamps (`CGraphicsSettings_ApplyAndClamp`, `0x141c35770`)

Decompiled 2026-11-08. The applier takes a block of **13 ints at `+0xc … +0x3c`** and:

1. clamps each one to the max table `0x1451e3780`;
2. **special-cases index 5 (Anti-Aliasing)**: its maximum is
   `min(3, ViewDistanceTierCount - 1)`, where the tier count is
   `(settings+0x48 - settings+0x40) / 0x30`; so AA's max is **not** the table's constant `3` when
   fewer than four ViewDistance tiers are configured;
3. repeats the same maxima in a second explicit clamp sequence (`2,3,4,2,2,3,1,2,1,1,4,4,5`);
4. copies the 13 results into `CEngineSettings+0x4c … +0x7c` in index order
   (Water, Lighting, Shadow, Terrain, Texture, Anti-Aliasing, SMAA, Shader, PostEffects, VSYNC,
   Object, ViewDistance, FSR);
5. sets change bits at `+0x1b0` (`0x80`, `0x100`, `0x400`, `0x800`, `0x8000`) for the families whose
   value changed;
6. calls the six subsystem helpers `0x141c35a80`, `0x141c35b60`, `0x141c35c60`, `0x141c35dc0`,
   `0x141c35eb0`, `0x141c35ff0` to apply them;
7. **inverts Texture** (`+0x5c`): 0 -> `+0x180 = 2`, 1 -> 1, 2 -> 0;
8. derives six booleans at `+0x184 … +0x189` from index 8 (`+0x6c`).

The dynamic AA cap is the one place the menu cross-check (`max = choices-1`) is not the whole
story: with four ViewDistance tiers it is 3, with fewer it is lower.

The per-option renderer fields are decoded in `ENGINE-SETTINGS-APPLY.md`. Two corrections to the
helper guesses above: `0x14f8dcd00` reads `+0x54` = **Shadow** (slot 2), not Lighting (Lighting is
`+0x50`, slot 1), and the helpers run in the order **Object, ViewDistance, Lighting, Water, Shadow,
Terrain**. The Lighting change-flag mask is `0x4000`, not `0x40`.
