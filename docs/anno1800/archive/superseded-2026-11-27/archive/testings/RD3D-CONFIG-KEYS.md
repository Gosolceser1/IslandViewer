# `engine.ini` → code: every render key, its reader and the field it fills

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (image base `0x140000000`, x86:LE:64), Ghidra 12.2, project
`ghproj_config/Anno1800`, read-only. All addresses below are virtual addresses.
Raw decompilations: `RD3D-CONFIG-KEYS-DECOMPILED.txt` (same directory).

Source config: `%USERPROFILE%\OneDrive\Documents\Anno 1800\config\engine.ini`
(JSON-shaped; read by the engine's generic document reader, not by a `.ini` parser).

---

## 0. The two objects involved (read this first)

There are **two different objects** and they are not connected in any code path that
was found. Keep them apart:

### 0.1 The `engine.ini` config object (what this document maps)

| item | value |
|---|---|
| constructor | `FUN_140a6d1a0` (writes the literal `"CEngineSettings"` into its own name field, sets vtable `0x1450fb458`) |
| vtable | `0x1450fb458` — 4 slots: `0x140a6d7f0`, `0x140a6e4d0`, `0x140a70930`, `0x140a6de00` |
| singleton | `DAT_1462bc270` (written at `0x140a6d1c5`) |
| size | ≥ `0x2e0` (`InitFileVersion` sits at `+0x2d8`) |
| loader (from a file) | `FUN_140a6de00` — reads the file, parses it (`FUN_1400c34f0`), then calls `FUN_140a6f7a0`; afterwards it checks `*(int*)(cfg+0x2d8) == 0x10` and calls the virtual `vtable[1]` (`0x140a6e4d0`) |
| loader (from a string) | `FUN_140a6e4d0` (vtable slot 1) — builds the document from a `std::string` path, then calls `FUN_140a6f7a0` |
| **key reader** | **`FUN_140a6f7a0(cfg, doc)`** — reads *all 8 sections and 40 non-tier keys* |
| `QualitySetting` reader | `FUN_140a70370` (called from `FUN_140a6f7a0` at `0x140a6f91e`) |
| tier reader | `FUN_140a70580` (called 6× from `FUN_140a6f7a0` at `0x140a6f939`, i = 0..5) |
| per-preset defaults | `FUN_140a6ee10(cfg, i)`, called 6× from the constructor |
| accessors | `FUN_1400c3940` (enter section), `FUN_1400c3ae0` (u32), `FUN_1400c3da0` (u32/hex), `FUN_1400c4110` (bool), `FUN_1400c3e50` (string), `FUN_1400c3fb0` (string) |

The reader is a straight-line function: 8 `if (FUN_1400c3940(doc,"<Section>"))` blocks,
each followed by one accessor call per key. `FUN_1400c3940` pushes the section onto a
path stack and returns 0 if the section is absent — so **an absent section leaves the
object's defaults untouched**, it is not an error.

### 0.2 `rd3d::CEngineSettings` (the renderer's own settings, *not* this object)

| item | value |
|---|---|
| constructor | `FUN_141c34cd0`, size `0x1b8`, writes the literal `"CEngineSettings"` |
| vtable | `0x1451f1968` |
| singleton | `DAT_1462bc5e8` (written at `0x141c34fa2`) |
| `+0x70` | present sync interval — `MOV EDX,[RAX+0x70]` at `0x141d45429`, then `CALL swapchain->Present` (`0x141d4542c`), flags `R8D = 0` |

**Negative result, and it is load-bearing.** Byte-scanning both code sections for
RIP-relative loads of the two singletons gives **157 load sites for
`DAT_1462bc270`** and **144 for `DAT_1462bc5e8`**, and the closest pair of sites
(belonging to the same function, if any) is **more than 6000 bytes apart — zero pairs
within 6000 bytes**. Ghidra's own reference lists agree: no function name appears in
both. No function in this binary touches both objects. Whatever carries the ini values
into the renderer therefore does so through an accessor/indirection that was not
located, and every "→ renderer field" claim in this file stops at the config object
unless explicitly marked otherwise.

---

## 1. Full key table

`reader` = the function that performs the lookup; `site` = the RIP-relative operand
inside it; `field` = byte offset in the `engine.ini` config object.

### 1.1 `FileSystem`

| key | string addr | reader @ site | field | what it does |
|---|---|---|---|---|
| `InitFileVersion` | `0x1450582c8` | `FUN_140a6f7a0` @ `0x140a6f7e2` | `+0x2d8` u32 | Written by the loader; `FUN_140a6de00` then tests `cfg+0x2d8 == 0x10` (16) and aborts the normal path if it does not match. Default in ctor = `0x10`. |
| `PreferLocalFiles` | `0x1450ff390` | `FUN_140a6f7a0` @ `0x140a6f7f5` | `+0x08` bool | VFS preference: loose files over RDA archives. Not a renderer key. |

### 1.2 `RenderEngine` (section string `0x1450fb430`)

| key | string addr | reader @ site | field | what it does |
|---|---|---|---|---|
| `Adapter` | `0x1450ff388` | `FUN_140a6f7a0` @ `0x140a6f84e` | `+0x0c` u32 | Adapter index handed to device creation. (The `"Adapter"` literals at `0x14509db29`, `0x14509db77`, `0x1450bfadf`, `0x1451399d7` are unrelated log/format strings.) |
| `DeviceType` | `0x1450ff378` | `FUN_140a6f7a0` @ `0x140a6f861` | `+0x10` `std::string` | `"DX12"` / `"DX11"` — selects `rd3d::CDevice3D12` vs `CDevice3D11`. Default `"DX12"` (`0x14509db68`, len 4). |
| `PreloadConfigs` | `0x1450ff368` | `FUN_140a6f7a0` @ `0x140a6f874` | `+0x30` bool | Default 1. |
| `EnableShaderCache` | `0x1450ff730` | `FUN_140a6f7a0` @ `0x140a6f887` | `+0x31` bool | Default 1. |
| `DisablePublicShaderCache` | `0x1450ff710` | `FUN_140a6f7a0` @ `0x140a6f89a` | `+0x32` bool | Default 1. |
| `EnablePropLoading` | `0x1450ff6f8` | `FUN_140a6f7a0` @ `0x140a6f8ad` | `+0x33` bool | Default 1. |
| `LoadRenderDocDLL` | `0x1450ff6e0` | `FUN_140a6f7a0` @ `0x140a6f8c0` | `+0x34` bool | Default 0. |
| `DisableTMMU` | `0x1450ff6d0` | `FUN_140a6f7a0` @ `0x140a6f8d3` | `+0x35` bool | Default 0. See §4.3. |
| `EnableAnimationPruning` | `0x1450ff6b8` | `FUN_140a6f7a0` @ `0x140a6f8e6` | `+0x36` bool | Default 0. |
| `EnableGeneratedConfigs` | `0x1450ff6a0` | `FUN_140a6f7a0` @ `0x140a6f8f9` | `+0x37` bool | Default 1. |
| `LightBoundToCamera` | `0x1450ff688` | `FUN_140a6f7a0` @ `0x140a6f90c` | `+0x38` bool | Default 1. See §4.2. |
| `QualitySetting` | `0x1450ffad0` | `FUN_140a70370` @ `0x140a703cc` | `+0x3c` u32, 0..5 | Preset selector. See §3. |

The section also triggers `FUN_140a70370` and then the 6× `FUN_140a70580` tier loop.

### 1.3 `Window` (section string `0x1450ff67c`)

| key | string addr | reader @ site | field | what it does |
|---|---|---|---|---|
| `ScreenXSize` | `0x1450ff670` | `FUN_140a6f7a0` @ `0x140a6f9af` | `+0xe8` u32 | Back-buffer width. Read at startup as a **16-bit** value (`*(undefined2*)(cfg+0xe8)` in `FUN_1400df8a0`) into the window descriptor. |
| `ScreenYSize` | `0x1450ff660` | `FUN_140a6f7a0` @ `0x140a6f9c5` | `+0xec` u32 | Height, same 16-bit read. |
| `RefreshRate` | `0x1450ff650` | `FUN_140a6f7a0` @ `0x140a6f9db` | `+0xf0` u32 | Display mode refresh. |
| `FullscreenType` | `0x1450ff640` | `FUN_140a6f7a0` @ `0x140a6f9f1` | `+0xf4` u32 | Default 1. |
| `NoWindowFrame` | `0x1450ff630` | `FUN_140a6f7a0` @ `0x140a6fa07` | `+0xf8` bool | Default 0. |
| `Resizeable` | `0x1450ff620` | `FUN_140a6f7a0` @ `0x140a6fa1d` | `+0xf9` bool | Default 1. |
| `Gamma` | `0x1450ff618` | `FUN_140a6f7a0` (inline, no accessor) | `+0xfc` **float** | The only key parsed by hand: a `std::string` → `double` conversion (`thunk_FUN_146858c50`) then `*(float*)(cfg+0xfc) = (float)d`. Default `1.0f` (`0x3f800000`). |

### 1.4 `Capture` (section string `0x1450ff778`)

| key | string addr | field | what it does |
|---|---|---|---|
| `Autostart` | `0x1450ff768` | `+0x181` bool | frame-capture recorder auto-start |
| `FixedFPS` | `0x1450ff758` | `+0x184` u32 | capture frame rate (default 30) |
| `Prefix` | `0x1450ff74c` | `+0x188` string | file prefix (default `L"Frame_"`) |
| `Format` | `0x1450ff744` | `+0x1a8` string | video container (default `"bmp"`) |
| `VideoCompression` | `0x1450ff9e0` | `+0x1c8` u32 | default 100 |
| `ScreenshotFormat` | `0x1450ff9c8` | `+0x1d0` string | default `"jpg"` |

All six are read by `FUN_140a6f7a0` (same `Capture` block, after the section test).

### 1.5 `Debugging` (section string `0x1450ff9b8`)

| key | string addr | field | what it does |
|---|---|---|---|
| `EnableFailureHighlighting` | `0x1450ff998` | `+0x1f0` bool | "failure" material highlight (see `data/graphics/effects/failure/`) |
| `FailureConfigFileName` | `0x1450ff980` | `+0x1f8` string | default `data/graphics/effects/failure/failure_config.cfg` |
| `FailureTextureFileName` | `0x1450ff968` | `+0x218` string | default `…/failure_texture.png` |
| `EnableTestDataHighlighting` | `0x1450ff948` | `+0x238` bool | test-data highlight |
| `TestDataTextureFileName` | `0x1450ff930` | `+0x240` string | default `…/test_data_texture.png` |
| `TestDataConfigFileName` | `0x1450ff918` | `+0x260` string | default `…/test_data_config.cfg` |
| `TestDataConfigColor` | `0x1450ff900` | `+0x280` u32 | default `0xff00ffff` |
| `EnableFindHardcodedStringMode` | `0x1450ff8e0` | `+0x284` bool | default 0 |
| `GetTextsFromToolOne` | `0x1450ff8c8` | `+0x285` bool | default 0 |
| `DebugInfoServerPort` | `0x1450ff8b0` | `+0x288` u32 | default `0x708` = 1800 |
| `DebugInfoServerName` | `0x1450ff898` | `+0x290` string | default `L"Anno 7"` |
| `PauseCallInThreadDuringLoading` | `0x1450ff878` | `+0x2b3` bool | default 1 |
| `DisableInputWhenClientIsNotFocused` | `0x1450ff850` | `+0x2b4` bool | default 0 |

### 1.6 Quality tiers (all read inside `FUN_140a70580`)

| key | string addr | field |
|---|---|---|
| `Water` | `0x1450763a8` | `preset[i]+0` |
| `Lighting` | `0x14515fb68` | `preset[i]+1` |
| `Shadow` | `0x14515feec` | `preset[i]+2` |
| `Terrain` | `0x145075338` | `preset[i]+3` |
| `Texture` | `0x14515fb18` | `preset[i]+4` |
| `Anti-Aliasing` | `0x1451e9100` | `preset[i]+5` |
| `SMAA` | `0x1451e90f8` | `preset[i]+6` |
| `Shader` | `0x14515fb3c` | `preset[i]+7` |
| `PostEffects` | `0x1451e9118` | `preset[i]+8` |
| `VSYNC` | `0x1451e9110` | `preset[i]+9` |
| `Object` | `0x1450ea090` | `preset[i]+10` |
| `ViewDistance` | `0x14515fe80` | `preset[i]+11` |
| `FSRUpscaling` | `0x1451e9138` | `preset[i]+12` (then remapped, §3.4) |
| `FeedbackQualityLevel` | `0x1450ffab8` | `cfg+0xd0+i*4` (u32, separate array) |

### 1.7 Sections that are read but are not render keys

`Gameplay - default values` (`0x1450ff830`), `Sound` (`0x1450ff7f8`),
`UI` (`0x145053030`). Same loader, same accessor pattern; listed only so the
reader's shape is complete.

---

## 2. Layout of the `engine.ini` config object

```
+0x000  vtable (0x1450fb458)
+0x008  PreferLocalFiles            bool
+0x00c  Adapter                     u32
+0x010  DeviceType                  std::string (0x20)
+0x030  PreloadConfigs              bool
+0x031  EnableShaderCache           bool
+0x032  DisablePublicShaderCache    bool
+0x033  EnablePropLoading           bool
+0x034  LoadRenderDocDLL            bool
+0x035  DisableTMMU                 bool
+0x036  EnableAnimationPruning      bool
+0x037  EnableGeneratedConfigs      bool
+0x038  LightBoundToCamera          bool
+0x03c  QualitySetting              u32   0..5
+0x040  presets[6]                  inline array, element size 0x18
         presets[i].values          u8*  -> 13-byte array (heap, FUN_140092240)
         presets[i]+0x08 .. +0x17   not read by the loader
+0x0d0  FeedbackQualityLevel[6]     u32 each  (+0xd0 .. +0xe8)
+0x0e8  ScreenXSize                 u32
+0x0ec  ScreenYSize                 u32
+0x0f0  RefreshRate                 u32
+0x0f4  FullscreenType              u32
+0x0f8  NoWindowFrame               bool
+0x0f9  Resizeable                  bool
+0x0fc  Gamma                       float
+0x100  TextLanguage                std::string
+0x120  AudioLanguage               std::string
+0x140  ExtendedCameraDistance      bool
+0x144  AutoSaveInterval            u32
+0x148  DefaultStampsWritten        bool
+0x14c  MasterVolume                u32   (0x150 Music, 0x154 UI, 0x158 Voice, 0x15c SFX)
+0x160  SoundAPI                    std::string
+0x180  UseHighResUITextures        bool
+0x181  Autostart                   bool
+0x184  FixedFPS                    u32
+0x188  Prefix                      std::string
+0x1a8  Format                      std::string
+0x1c8  VideoCompression            u32
+0x1d0  ScreenshotFormat            std::string
+0x1f0  EnableFailureHighlighting   bool
+0x1f8  FailureConfigFileName       std::string
+0x218  FailureTextureFileName      std::string
+0x238  EnableTestDataHighlighting  bool
+0x240  TestDataTextureFileName     std::string
+0x260  TestDataConfigFileName      std::string
+0x280  TestDataConfigColor         u32
+0x284  EnableFindHardcodedStringMode bool
+0x285  GetTextsFromToolOne         bool
+0x288  DebugInfoServerPort         u32
+0x290  DebugInfoServerName         std::string
+0x2b3  PauseCallInThreadDuringLoading bool
+0x2b4  DisableInputWhenClientIsNotFocused bool
+0x2d8  InitFileVersion             u32
```

Evidence for the array: the constructor calls
`FUN_1443d612c(cfg+0x40, 0x18, 6, …)` (6 elements of 0x18) and
`FUN_140a6ee10(cfg,i)` allocates a 13-byte block at `cfg+0x40+i*0x18`
(`FUN_140092240(slot,0xd)`), i.e. slots `0x40/0x58/0x70/0x88/0xa0/0xb8`.

> **Correction (PyGhidra struct pass).** Applying `CEngineSettings` at `DAT_1462bc5e8` found
> `0x141c427e8 MOVSD XMM0, qword ptr [RDX + 0x40]` (a **double**) and
> `0x141c427ed MOV EAX, dword ptr [RDX + 0x48]` (a **dword**) on the same object. That contradicts
> the pointer-array reading above, so the two claims are about different objects — most likely the
> `engine.ini` settings object versus `rd3d::CEngineSettings`. The applied struct therefore models
> `+0x40` as a double and `+0x48` as an int, and leaves `0x4C..0x5C` undefined. This table's
> `cfg+0x40+i*0x18` slots should be re-checked against whichever object `FUN_140a6ee10` actually
> writes before being relied on.

---

## 3. `QualitySetting` and the 14 tier keys

### 3.1 `QualitySetting` → preset index (`FUN_140a70370`)

```c
FUN_140057310(&s, (&PTR_DAT_145e64f08)[*(uint*)(cfg+0x3c)]);   /* current name */
FUN_1400c3fb0(doc, "QualitySetting", &s);                      /* read the string  */
if (*(char*)(doc+0x18) != 0) {                                 /* value was present */
  for (i = 0; i < 6; i++) {
    if (strcmp(s, (&PTR_DAT_145e64f08)[i]) == 0) { *(uint*)(cfg+0x3c) = i; break; }
  }
}
```

`PTR_DAT_145e64f08` (read from the file, 6 pointers):

| index | name | string addr |
|---:|---|---|
| 0 | `Low` | `0x145054de8` |
| 1 | `Medium` | `0x145054de0` |
| 2 | `High` | `0x145054dfc` |
| 3 | `VeryHigh` | `0x145054df0` |
| 4 | `UltraHigh` | `0x145054e10` |
| 5 | `Custom` | `0x145054e04` |

An unrecognised name leaves the previous value in place (default 2 = `High`, set by
the constructor at `0x140a6d1a0`).

The same 6 names are used a second time, for a different purpose, at startup:
`FUN_1400df8a0` does
`(&PTR_DAT_145054ba8)[*(uint*)(cfg+0x3c)]` (identical 6-name table) and stores the
selected **name string** in the window/app descriptor, together with
`ScreenXSize`/`ScreenYSize` read as 16-bit. So the preset name is also the
human-readable quality label the app is started with.

### 3.2 The preset array (`FUN_140a70580`, called with i = 0..5)

```c
if (!FUN_1400c3940(doc, (&PTR_DAT_145e64f08)[i])) return;   /* section Low..Custom */
u8 *v = *(u8**)(cfg + i*0x18 + 0x40);                       /* 13-byte values array   */
for (k = 0; k < 13; k++) {
    read_byte(doc, (&PTR_DAT_145f046a0)[k], &v[k]);         /* MOVZX from the doc      */
    v[k] = min(v[k], clamp[k]);                             /* MOVZX EDX, byte [0x1451e3780 + k*4] */
}
read_u32(doc, "FeedbackQualityLevel", &cfg[0xd0 + i*4]);     /* NOT clamped            */
```

Disassembly of the clamp (verbatim, `RD3D-CONFIG-KEYS-DECOMPILED.txt`):

```
140a706c1: MOVZX EDX, byte ptr [R13 + RSI*0x4 + 0x51e3780]
140a706cf: MOVZX EAX, byte ptr [RCX + RSI*0x1]
140a706d3: CMP AL,DL
140a706d5: CMOVNC EAX,EDX
140a706d8: MOV byte ptr [RCX + RSI*0x1],AL
```

The clamp table is a **dword-stride** array at `0x1451e3780` whose low byte is used:

| i | key | max |
|---:|---|---:|
| 0 | Water | 2 |
| 1 | Lighting | 3 |
| 2 | Shadow | 4 |
| 3 | Terrain | 2 |
| 4 | Texture | 2 |
| 5 | Anti-Aliasing | 3 |
| 6 | SMAA | 1 |
| 7 | Shader | 2 |
| 8 | PostEffects | 1 |
| 9 | VSYNC | 1 |
| 10 | Object | 4 |
| 11 | ViewDistance | 4 |
| 12 | FSRUpscaling | 5 |

### 3.3 The quality tier table

`preset[i]` = the byte array at `*(cfg + 0x40 + i*0x18)`; `i` = the `QualitySetting`
index. All 6 presets are parsed on every load, independently of which one is selected.

| tier key | runtime field (proven) | value range | renderer feature (evidence) |
|---|---|---|---|
| `Water` | `preset[i][0]`, `cfg+0x40+i*0x18` → `[+0]` | 0..2 | water renderer (`rd3d` pass 14 / `MT_WATER`); **no reader of byte 0 located** |
| `Lighting` | `preset[i][1]` | 0..3 | lighting/light-volume path; **no reader located** |
| `Shadow` | `preset[i][2]` | 0..4 | SDSM shadow renderer (pass 9 / `MT_SHADOW`, `RTT_SHADOW`); **no reader located** |
| `Terrain` | `preset[i][3]` | 0..2 | terrain renderer / terrain bake; **no reader located** |
| `Texture` | `preset[i][4]` | 0..2 | texture streaming (`CStreamedTexture`, `MT_TEXTURE`); **no reader located** |
| `Anti-Aliasing` | `preset[i][5]` | 0..3 | AA mode selector — see §4.7 |
| `SMAA` | `preset[i][6]` | 0..1 | SMAA post pass on/off — see §4.7 |
| `Shader` | `preset[i][7]` | 0..2 | shader quality / permutations (`CShaderManager`); **no reader located** |
| `PostEffects` | `preset[i][8]` | 0..1 | post-effect chain on/off; **no reader located** |
| `VSYNC` | `preset[i][9]` | 0..1 | present interval — see §4.6 |
| `Object` | `preset[i][10]` | 0..4 | object/prop LOD & density; **no reader located** |
| `ViewDistance` | `preset[i][11]` | 0..4 | view distance / LOD distances (`enginesettings/*.xml` `QualityLevel0..4`); **no reader located** |
| `FSRUpscaling` | `preset[i][12]`, remapped | 0/1/2/5 | upscaler selection — see §4.5 |
| `FeedbackQualityLevel` | `cfg+0xd0+i*4` (u32) | 0..4 | see §4.4 |

**Why "no reader located" is a real answer here, not laziness:** a reader of
`preset[i][k]` compiles to `mov rX,[rCfg + i*0x18 + 0x40]; movzx eY,byte[rX+k]`.
A byte-pattern scan for that shape over both `.text` and `.text1` returns only the
known writer (`FUN_1400e3970`, byte 9) plus noise whose offsets (+13,+14,+15) cannot
be inside a 13-byte array. A second scan for reads of `cfg+0x3c` finds the startup
label lookup and the CLI handler, but no consumer that also touches the preset
arrays. So the values are stored and clamped, and the consumer is reached through
something that does not reload `DAT_1462bc270` in the same function.

### 3.4 `FSRUpscaling` — the one key with a second lookup

After the 13-key loop, `FUN_140a70580` reads a **different** key, `"Upscaling"`
(9 chars, `0x1450ffaa8`), as a **u32**, and only if the tier byte is still 0:

```c
if ((char)doc->flags != 0 && doc->present) {
    if (read_u32(doc, "Upscaling", &mode) && mode != 0xff && v[0xc] == 0) {
        switch (mode) {
        default: v[0xc] = 0; break;
        case 1: case 2: v[0xc] = 1; break;
        case 3: case 4: v[0xc] = 2; break;
        case 5: v[0xc] = 5; break;
        }
    }
}
```

So there are two accepted spellings: `FSRUpscaling` (0..5, in the tier block) and the
legacy `Upscaling` (an enum remapped onto {0,1,2,5}). `engine.ini` only contains
`FSRUpscaling`, so the legacy path is dead in the default configuration.
`0xff` is the "unset" sentinel.

### 3.5 Defaults per preset (`FUN_140a6ee10`) — and they match the shipped file

| i | preset | Water..ViewDistance (12 bytes) | Feedback |
|---:|---|---|---:|
| 0 | Low | `0,0,0,0,0, 1,1, 0,0, 1, 0,0` | 0 |
| 1 | Medium | `1,1,1,1,1, 1,1, 1,1, 1, 1,1` | 1 |
| 2 | High | `2,2,2,2,2, 1,1, 2,1, 1, 2,2` | 2 |
| 3 | VeryHigh | `2,2,3,2,2, 1,1, 2,1, 1, 3,3` | 3 |
| 4 | UltraHigh | `2,3,4,2,2, 1,1, 2,1, 1, 4,4` | 4 |
| 5 | Custom | `2,2,2,2,2, 1,1, 2,1, 1, 2,2` | 2 |

The 13th byte (`FSRUpscaling`) is never written by `FUN_140a6ee10`; it keeps the
zero from `FUN_140092240(slot,0xd)`.

These defaults reproduce the per-preset blocks shipped in `engine.ini` byte for byte
(`UltraHigh.Shadow = 4`, `UltraHigh.Lighting = 3`, `Low.VSYNC = 1`, …). That is a
second, independent witness for the index→key order, since the order also comes from
`PTR_DAT_145f046a0` and the clamp table.

### 3.6 The renderer's own per-quality blocks (`rd3d::CEngineSettings`)

`FUN_141c34cd0` (the `CEngineSettings` constructor) initialises four **quality index**
fields to `0x7fffffff` ("unset"), then calls six helpers that each expand one index
into a concrete parameter block and set a dirty bit in `+0x1b0`:

| index field | expander | cases | writes | dirty bit |
|---|---|---|---|---|
| `+0x74` | `FUN_14f8da980` | 0,1,2,3,else (5) | `+0x80` u32, `+0x88` u32, `+0x8c` float (3.0/2.5/1.8/1.4/1.0) | `0x800` |
| `+0x50` | `FUN_14f8db900` | 0,1,2,else (4) | `+0xe8` u16 flags, `+0xea`, `+0x124`, `+0x154`=8/4, `+0x158`, `+0x15c`, `+0x160`, `+0x194` | `0x04`, `0x10` |
| `+0x4c` | `FUN_14f8dc270` | 0,1,else (3) | `+0xec` u16, `+0xf0` float, `+0xf4` u16, `+0xf8`=0/0x600/0x800, `+0xfc`=0x20/…, `+0x100` | `0x02` |
| `+0x58` | `FUN_14f8dd560` | 0,1,else (3) | `+0x164`, `+0x168`, `+0x16c`, `+0x170`=2/5, `+0x174`, `+0x178`, `+0x17c` | `0x20` |

**This is where the tier values must eventually land — but the assignment from an
`engine.ini` tier key to one of `+0x4c/+0x50/+0x58/+0x74` was not established.**
Evidence gathered and rejected: a scan for stores to `[reg+0x4c/0x50/0x58/0x74]`
within 320 bytes of a `DAT_1462bc270` load returns 0 hits; `CEngineSettings`'
`+0x1b0` dirty bits are the only coupling between the four expanders. The case counts
are suggestive (`+0x74` has 5 cases → a 0..4 key such as Shadow/Object/ViewDistance;
`+0x4c/+0x50/+0x58` have 3–4 cases → 0..2 keys) but that is an inference, not a
result, and is recorded as such in §5.

---

## 4. Per-key detail for the rendering-relevant keys

### 4.1 `QualitySetting` — where the value selects a preset

* Read by `FUN_140a70370` (called from `FUN_140a6f7a0` at `0x140a6f91e`).
* String compare against the 6-entry name table `PTR_DAT_145e64f08`; index stored at
  `cfg+0x3c`.
* Second use: `FUN_1400df8a0` indexes `PTR_DAT_145054ba8` (same names) with `cfg+0x3c`
  and puts the **name** into the startup descriptor together with the resolution.
* CLI override: `FUN_1400e3970` also sets `cfg+0x3c` from a name argument, using the
  same 6-name table (`do { if (strcmp(arg, *pp) == 0) { *(uint*)(cfg+0x3c) = i; return; } }`).

The preset is *selected* by index into `presets[]`; nothing in this object resolves
`UltraHigh.Shadow = 4` into a shadow implementation — see §3.6 for the renderer-side
blocks that do the resolving, and §5 for what remains open.

### 4.2 `LightBoundToCamera` — `cfg+0x38`, default 1

Read in three places, all of them the same flag:

| site | function | what happens |
|---|---|---|
| `0x140a6f90c` | `FUN_140a6f7a0` | load from ini into `cfg+0x38` |
| `0x1415f7e76` | `FUN_1415f7e60` | console command **`toggleLightBoundToCamera`**: `old = cfg->0x38; cfg->0x38 ^= 1; FUN_140427830(&old)` |
| `0x14f3ae80a` | `FUN_14f3ae800` | same toggle via a different dispatch; also calls `thunk_FUN_14f8e7db0()` / `thunk_FUN_14f8e8f60(DAT_1462d6d58, 5, -1)` and, when the message id is 5, copies `cfg+0x140` (`ExtendedCameraDistance`) into `*(*(DAT_1462d5c68+0x48)+0x49)` |

`FUN_140427830(oldValue)` is a message poster: it packages the previous value and
dispatches to `thunk_FUN_14f8e7db0()` (when the new value is 1) or
`thunk_FUN_14f8e8f60(DAT_1462d6d58, 2, -1)` (when it is 0). Those two live in the same
`0x14f8e…` module that owns the `CEngineSettings` per-quality expanders, i.e. the flag
is pushed into the render-settings layer rather than read from it.

What it changes in the light/camera path: **the flag is a mode bit on the renderer's
light setup — the sun/light direction is derived from the camera instead of from the
world/time-of-day transform.** The name, the default (1 = on), the fact that it is a
runtime toggle with a dedicated console command and a message notification, and the
absence of any other consumer are proven; the actual matrix code that consumes it was
not reached (it is behind `thunk_FUN_14f8e7db0` / `0x14f8e8f60`, in the `0x14f8e…`
module, which is where the `CEngineSettings` expanders also live).

### 4.3 `DisableTMMU` — `cfg+0x35`, default 0

* Only reader: `FUN_140a6f7a0` @ `0x140a6f8d3`.
* The string `TMMU` occurs **exactly twice** in the whole image: inside the key
  literal `"DisableTMMU"` (`0x1450ff6d7`) and in one unrelated byte run at
  `0x144f863a1`. There is no `TMMU` log line, no `TMMU` config section, no second
  literal.
* **The consumer was not located.** What can be said without guessing: the flag is
  named after the texture-memory-management unit (the engine's streaming/allocation
  layer — `MT_TEXTURE`, `CStreamedTexture`, `CDynamicResourcePool12`,
  `CStaticResourcePool12`, `CPermanentGPUDescriptorPool12` in `rd3d`), and it is a
  plain bool with default 0 (i.e. TMMU on by default) in the same block as
  `LoadRenderDocDLL` and `EnablePropLoading`, i.e. an engine-level, not a
  quality-level, switch. The claim "TMMU = texture memory management unit" is an
  expansion of the acronym only; no code was found that names it.

### 4.4 `FeedbackQualityLevel` — `cfg+0xd0+i*4`, default per preset 0..4

* Read by `FUN_140a70580` after the 13-byte loop, as a **u32**, **not clamped**, into
  `cfg+0xd0+i*4` (6 × 4 bytes, `0xd0..0xe8`).
* The name and the per-preset ladder (`Low 0, Medium 1, High 2, VeryHigh 3,
  UltraHigh 4, Custom 2`) are proven. **The consumer was not located**, and nothing in
  the binary connects it to variable-rate shading: there is no `VRS`, `ShadingRate`,
  `Reprojection` or `Feedback` literal anywhere except the key itself
  (`0x1450ffab8`). Note that Anno 1800 is a D3D12 title with a separate
  `FeedbackQualityLevel` *and* a `PostEffects`/`SMAA` pair, so "feedback" here is at
  least as likely to be the engine's own feedback/buffer quality ladder as it is
  hardware VRS. Recorded as unresolved in §5.

### 4.5 `FSRUpscaling` — `preset[i][12]`

* Read by `FUN_140a70580` (generic loop, clamped to 5) and re-read/remapped by the
  legacy `"Upscaling"` path (§3.4).
* **Where the upscaler is selected was not located.** The value is stored as a small
  enum in the preset block; `0` is the shipped value in every preset of the default
  `engine.ini`, so FSR is off in the reference configuration. No `FSR`,
  `FidelityFX`, `ffx` or `Upscal` literal other than the key exists in `.xtext`
  (`"Upscaling"` at `0x1450ffaa8` is the legacy key; `0x14515fe03/0x14515fe13` and
  `0x1451e913b` are suffixes of other literals). The upscaler implementation is
  therefore either behind a shader/effect name in data (`.fxo`) or in the
  `0x14f8e…`/`0x14f3…` modules, not reachable from the ini key by string.

### 4.6 `VSYNC` — `preset[i][9]`, and `Present(settings+0x70, 0)`

Two halves, both verified:

**(a) the key.** `VSYNC` is byte index 9 of every preset: clamp max 1, default 1 in
all six presets, and `FUN_1400e3970` (the command-line override handler) zeroes
**byte 9 of all six preset value arrays** when the "no vsync" switch is given:

```c
*(u8*)(*(long long*)(cfg + 0x40) + 9) = 0;
*(u8*)(*(long long*)(cfg + 0x58) + 9) = 0;
*(u8*)(*(long long*)(cfg + 0x70) + 9) = 0;
*(u8*)(*(long long*)(cfg + 0x88) + 9) = 0;
*(u8*)(*(long long*)(cfg + 0xa0) + 9) = 0;
*(u8*)(*(long long*)(cfg + 0xb8) + 9) = 0;
```

**(b) the sink.** `rd3d::CDevice3D12::Present` (`0x141d453d0`), verbatim:

```
141d4541b: MOV RAX,qword ptr [RCX]            ; swapchain vtable
141d4541e: MOV R9, qword ptr [RAX + 0x40]     ; slot 8 = IDXGISwapChain::Present
141d45422: MOV RAX,qword ptr [0x1462bc5e8]    ; rd3d::CEngineSettings*
141d45429: MOV EDX,dword ptr [RAX + 0x70]     ; syncInterval
141d4542c: CALL R9                            ; Present(syncInterval, 0)   [R8D=0]
```

`0x1462bc5e8` is the singleton written by the `CEngineSettings` constructor
(`0x141c34fa2`), and `+0x70` is also used as the modulus of the frame counter
(`MOV EAX,[RCX+0x74]; INC; DIV [RCX+0x70]; MOV [RCX+0x74],EDX` at `0x141d453d6`), i.e.
it is a present-interval divider.

**Not confirmed:** the copy from preset byte 9 to `CEngineSettings+0x70`. It is *not*
in any function that also references `DAT_1462bc270` (the intersection of the two
reference sets is empty, §0.2). The value and its sink are both proven; the edge
between them is not, and is listed in §5.

### 4.7 `Anti-Aliasing` vs `SMAA` — which one is MSAA

| | `Anti-Aliasing` | `SMAA` |
|---|---|---|
| index | 5 | 6 |
| clamp max | **3** | 1 |
| default (all 6 presets) | 1 | 1 |
| shipped `engine.ini` value | 1 in every preset | 1 in every preset |
| shape | a **mode** enum, 0..3 | a **bool** |

* `SMAA` is a boolean (max 1): it can only enable/disable the SMAA post pass. The
  renderer registers a `Post Effects` / `Post-GUI Post Effects` pass pair and owns
  `CPostSequenceCompiler`/`CPostSequenceLexer`/`CPostSequenceParser`, which is where a
  post-effect pass like SMAA is selected — but the byte itself has no located reader.
* `Anti-Aliasing` is a 3-valued enum (0..3), so it is the one that can carry
  "off / 2× / 4× / 8×"-style modes. In this build MSAA is **only a shader define**:
  the image contains the literal **`MSAA_ENABLED`** at `0x14520b8a0` (in the shader /
  post-sequence string block next to `CPostSequenceCompiler::ParseDefinesString`), and
  the `rd3d` docs in this directory record that no sample-count field exists on the
  device objects. So the consistent reading is: `Anti-Aliasing` = the AA *mode* that
  feeds the shader/defines layer (MSAA define, not a DXGI sample count), `SMAA` = the
  independent on/off for the SMAA post pass. The per-byte readers were not located;
  `MSAA_ENABLED` is the only AA-related switch literal in the image.

### 4.8 `EnableShaderCache` / `DisablePublicShaderCache` — the two cache paths

Both are plain bools at `cfg+0x31` and `cfg+0x32`, both default **1**, read only by
`FUN_140a6f7a0` (`0x140a6f887`, `0x140a6f89a`). The strings `"EnableShaderCache"` and
`"DisablePublicShaderCache"` are separate literals (`0x1450ff730`, `0x1450ff710`);
`"ShaderCache"` appears only as a substring of those two, so there is no third
`ShaderCache` key and no cache-path literal in `.xtext`.

Reading the pair: `EnableShaderCache` is the master switch (build/load a cache at
all); `DisablePublicShaderCache` is the "do not use the shared/public cache"
suppression — with the shipped values (`true`/`true`) the engine caches shaders
locally but not in the shared location. The functions that actually create the two
directories were not located; the `rd3d` shader manager (`CShaderManager::InitDirectories`,
`0x141e9a040`, and `CShaderManager12`) is the natural owner but does not reference
either key.

---

## 5. NOT FOUND / unresolved

| # | item | what was tried | verdict |
|---:|---|---|---|
| 1 | consumer of preset bytes 0..8, 10, 11 (`Water`, `Lighting`, `Shadow`, `Terrain`, `Texture`, `Shader`, `PostEffects`, `Object`, `ViewDistance`) | byte-pattern scan of `.text`+`.text1` for `mov rX,[rCfg+i*0x18+0x40]` followed by `movzx` from `[rX+k]`; scan for reads of `cfg+0x3c`; reference intersection with `DAT_1462bc5e8` | **NOT FOUND.** Only writer found is `FUN_1400e3970` (byte 9). |
| 2 | mapping `engine.ini` tier key → `CEngineSettings` quality index field `+0x4c/+0x50/+0x58/+0x74` | store scan within 320 bytes of every `DAT_1462bc270` load; byte-level proximity scan of the two singletons' load sites (157 vs 144, zero pairs within 6000 bytes) | **NOT FOUND.** The four expanders and their parameter blocks are mapped (§3.6); the assignment is not. |
| 3 | the code that copies `VSYNC` (preset byte 9) into `CEngineSettings+0x70` | same as #2 | **NOT FOUND** — but both endpoints are proven (§4.6). |
| 4 | `DisableTMMU` consumer, and what TMMU stands for in code | full-image scan for `TMMU` (2 hits: the key, one byte run); no log/format literal | **NOT FOUND.** |
| 5 | `FeedbackQualityLevel` consumer | full-image scan for `Feedback`, `VRS`, `ShadingRate` — no literal other than the key | **NOT FOUND.** |
| 6 | FSR upscaler selection site | scan for `FSR`, `FidelityFX`, `ffx`, `Upscal` — only the key and the legacy `Upscaling` key | **NOT FOUND.** |
| 7 | per-byte readers for `Anti-Aliasing` and `SMAA` | same scan as #1; `MSAA_ENABLED` located at `0x14520b8a0` but its xref was not chased | **NOT FOUND** (the define literal is the only AA switch evidence). |
| 8 | `EnableShaderCache` / `DisablePublicShaderCache` directory setup | string scan (no third `ShaderCache` literal); `CShaderManager::InitDirectories` (`0x141e9a040`) does not reference the keys | **NOT FOUND.** |
| 9 | the command-line token names behind `FUN_1400e3970` | the option names are global `std::string` objects at `0x1462bd4f0…0x1462bd6d0` (stride 0x20) initialised at runtime, in `.rdata` beyond the file's raw data — not readable statically | **NOT FOUND** (semantics of each branch are proven from the code; the literal option names are not). |

### Things that were ruled out (so they are not re-asked)

* There is **no** second, independent `ShaderCache` key, no `MSAA` key, no `VRS` key,
  no `Upscaling`-other-than-legacy key in the image.
* `UnitCountFactorByQualitySetting` (`0x1452d9d48`) is a **gameplay** string used by
  `FUN_142212420` / `FUN_142212c30`; it is not the render `QualitySetting`.
* `"Adapter"`, `"DeviceType"`, `"LightBoundToCamera"`, `"RenderEngine"` each exist as
  several *different* literals in the image (log messages, console command names,
  `rd3d` method-name strings). Only the literals in the `0x1450ff3xx–0x1450ffaxx`
  cluster are the ini keys; the others were checked and belong to other subsystems.
* `rd3d::CEngineSettings` (`0x1b8`, vtable `0x1451f1968`, singleton `DAT_1462bc5e8`) is
  **not** the object this document maps. It is the renderer's own copy.

---

## 6. Two auxiliary readers worth knowing

| function | what it is |
|---|---|
| `FUN_1400df8a0` | app/window bootstrap. Reads `cfg+0xe8`/`cfg+0xec` (resolution, as u16), `cfg+0x3c` (quality index → preset **name** via `PTR_DAT_145054ba8`), builds a `"Anno 1800"` path, creates a `0x318`-byte object (`FUN_141f632b0` / `FUN_141f636c0`). |
| `FUN_1400e3970` | command-line override handler, a long `else if` chain over global option-name strings. Branches proven from the code: `cfg+0x10` = DeviceType string; all six preset bytes 9 = 0 (vsync off); `cfg+0x3c` = quality index by name; `DAT_1462bc250+0x80` = 0; benchmark setup (`+0x8a`, `+0x8c = 0x2bf4e`, `+0x89`, loads `data/script/benchmark/benchmark.lua`); `+0xd8` string; net/desync trigger table. |
| `FUN_1415f7e60` | console command `toggleLightBoundToCamera` (registered by the command table in `FUN_14033cfa0`). |
| `FUN_14f3ae800` | the same flag set through the message-dispatch path; also propagates `ExtendedCameraDistance` (`cfg+0x140`). |
