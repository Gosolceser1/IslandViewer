# Engine settings defaults: `engine.ini` keys → code defaults, and the shipped `enginesettings` XML

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Scope: `Anno1800.exe` from the installed game
(`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`,
image base `0x140000000`), and the shipped `data/config/engine/enginesettings/{default,extended}.xml`
from the same install's `maindata`. Every address, string and value below was read from those two
artifacts in this session; nothing is transcribed from an existing document. Where a previous
document says something different, the difference is called out in §7.

This file answers three questions and nothing else:

1. which `engine.ini` keys `FUN_140a6f7a0` reads, into which byte of the settings object, with which
   accessor, and with which default when the key is absent;
2. whether the shipped `enginesettings` XML carries any of those values (it carries none), and
   what the XML's own keys and reader are;
3. what the viewer has to print when the ini omits a key.

The mapping from the settings object to the renderer is **out of scope** and remains as
`docs/anno1800/archive/testings/RD3D-CONFIG-KEYS.md` §0.2 describes it (the two
`CEngineSettings` objects are not connected by any code path that has been located).

---

## 1. Method

```powershell
# disassembly and key-string resolution (no Ghidra, reads the installed exe)
python tools\annore\re\exe_bytes.py "<exe>" 0x140a6f7a0 --disasm 900
python tools\annore\re\exe_bytes.py "<exe>" <rip target> --ascii
# constructor defaults
python tools\annore\re\exe_bytes.py "<exe>" 0x140a6d1a0 --disasm 1900
# shipped XML from maindata
tools\RdaConsole\bin\Release\net10.0\RdaConsole.exe extract "<game>" \
    "data/config/engine/enginesettings/default.xml" <dir>
```

`FUN_140a6f7a0` is a straight-line function, `0x140a6f7a0`–`0x140a70566` (ends `ret` at
`0x140a70566`; `FUN_140a70580` starts at the next symbol). Its shape is:

```
call 0x1400c3940(doc, "SectionName")   ; enter section, returns 0 when absent
  lea r8, [rdi + OFF]                  ; rdi = this = CEngineSettings
  lea rdx, [rip + X]                   ; X -> the key string
  mov rcx, rbx                         ; rbx = the document
  call 0x1400c<...>                    ; the typed accessor
```

I enumerated every `lea r8,[rdi+OFF]` in the function and paired it with the next
`lea rdx,[rip+X]`, resolving `X` by reading the exe at `next_instruction + disp` and then as a
NUL-terminated ASCII string. The result is 44 pairs; a further 7 keys are hand-parsed in the same
function (no `lea r8`), for **51 keys** in 8 sections. The per-section strings are at
`0x1450ff3a8` `"FileSystem"`, `0x1450fb430` `"RenderEngine"`, `0x1450ff67c` `"Window"`,
`0x1450ff830` `"Gameplay - default values"`, `0x1450ff7f8` `"Sound"`, `0x145053030` `"UI"`,
`0x1450ff778` `"Capture"`, `0x1450ff9b8` `"Debugging"`.

The reader is called from the ini loader at `0x140a6e1a0` — vtable slot 3 of the object
(`vtable 0x1450fb458`: `0x140a6d7f0`, `0x140a6e4d0`, `0x140a70930`, `0x140a6de00`, read from the
exe) — immediately after the document is parsed (`0x140a6e181 call 0x1400c34f0`), and from the
from-string loader (slot 1, `0x140a6e4d0`) at `0x140a6e65b`. The `"engine.ini"` wide literal is
`0x145050450` (10 chars, used at `0x140a718e3`).

### 1.1 Why "absent" means "the constructor default runs"

All the accessors are direction-polymorphic: they test `doc+0x18`, which is the write/read flag.
In the read direction (`doc+0x18 != 0`) they call `0x1400ad8e0` ("key exists?") and jump to the
function epilogue when it returns 0, **without writing the output pointer**:

* bool `0x1400c4110`: `0x1400c414c je 0x1400c41f5` → `0x1400c41f5` is the epilogue.
* u32 `0x1400c3ae0`: `0x1400c3b1c je 0x1400c3b76` → `0x1400c3b76` is the epilogue (verified by
  disassembling `0x1400c3b71`: `call 0x1400c5ff0` … `ret`, and the `je` arm enters after the call).
* section `0x1400c3940`: `0x1400c3963 je 0x1400c39a0; xor al,al` → returns false and the whole key
  block is skipped (`0x140a6f7d4 test al,al; je ...`).

So the value that survives an absent key (or an absent section) is the one written by the
constructor `FUN_140a6d1a0` (`0x140a6d1a0`–`0x140a6d7d7`, `ret` at `0x140a6d7d7`), which is also the
object's initial state. §2 lists that store for every key.

Two type details that are *not* "absent" and must not be conflated with it:

* the bool reader checks the node's type tag against `0xa` and writes the comparison result —
  `0x1400c415d cmp word ptr [rax+0xe],0xa; sete al; mov byte ptr [rsi],al`. A key that is
  **present but not a bool** therefore stores `false`, it does not keep the default.
* the u32 reader takes the node's first dword without a visible type test
  (`0x1400c3b2e mov ecx,dword ptr [rax]`). A present non-numeric node is not rejected here.

---

## 2. The key table (51 keys read by `FUN_140a6f7a0`)

Legend — `reader`: `B` = `0x1400c4110` bool, `U` = `0x1400c3ae0` u32,
`H` = `0x1400c3da0` u32 (second variant, differs from `U` only in the save-path helper
`0x1400c6060` vs `0x1400c5ff0`), `S` = `0x1400c3e50` narrow string, `W` = `0x1400c3fb0` wide
string, `inline` = hand-parsed in `FUN_140a6f7a0`. "site" is the `lea r8` that supplies the
destination pointer; the key address is the resolved `lea rdx` target.

| key | +off | kind | reader | code default | default site (store in `0x140a6d1a0`) |
|---|---:|---|---|---|---|
| `FileSystem.InitFileVersion` | 0x2d8 | int | U | 16 (`0x10`) | `0x140a6d376 mov dword [rdi+0x2d8],0x10` |
| `FileSystem.PreferLocalFiles` | 0x08 | bool | B | false | `0x140a6d380 mov byte [rdi+8],cl` (ecx zeroed at `0x140a6d227`) |
| `RenderEngine.Adapter` | 0x0c | int | U | 0 | `0x140a6d383 mov dword [rdi+0xc],ecx` |
| `RenderEngine.DeviceType` | 0x10 | string | S | `"DX11"` (4 chars, `0x14509db68`) | `0x140a6d3a0 lea rdx` + `0x140a6d3aa call 0x14004f460` |
| `RenderEngine.PreloadConfigs` | 0x30 | bool | B | true | `0x140a6d3af mov word [rdi+0x30],0x101` (low byte) |
| `RenderEngine.EnableShaderCache` | 0x31 | bool | B | true | same word (high byte) |
| `RenderEngine.DisablePublicShaderCache` | 0x32 | bool | B | true | `0x140a6d3c2 mov byte [rdi+0x32],1` |
| `RenderEngine.EnablePropLoading` | 0x33 | bool | B | true | `0x140a6d3b5 mov dword [rdi+0x33],1` (byte 0) |
| `RenderEngine.LoadRenderDocDLL` | 0x34 | bool | B | false | same dword (byte 1) |
| `RenderEngine.DisableTMMU` | 0x35 | bool | B | false | same dword (byte 2) |
| `RenderEngine.EnableAnimationPruning` | 0x36 | bool | B | false | same dword (byte 3) |
| `RenderEngine.EnableGeneratedConfigs` | 0x37 | bool | B | true | `0x140a6d3bc mov word [rdi+0x37],0x101` (low byte) |
| `RenderEngine.LightBoundToCamera` | 0x38 | bool | B | true | same word (high byte) |
| `Window.ScreenXSize` | 0xe8 | int | U | **runtime value**: client-rect width | `0x140a6d3fb call GetDesktopWindow` → `0x140a6d409 call GetClientRect` → `0x140a6d417 mov [rdi+0xe8],eax` |
| `Window.ScreenYSize` | 0xec | int | U | **runtime value**: client-rect height | same, `0x140a6d425 mov [rdi+0xec],eax` |
| `Window.RefreshRate` | 0xf0 | int | U | 0 | `0x140a6d3eb mov dword [rdi+0xf0],ebx` |
| `Window.FullscreenType` | 0xf4 | int | U | 1 | `0x140a6d3f1 mov dword [rdi+0xf4],1` |
| `Window.NoWindowFrame` | 0xf8 | bool | B | false | `0x140a6d42b mov word [rdi+0xf8],0x100` (low byte) |
| `Window.Resizeable` | 0xf9 | bool | B | true | same word (high byte) |
| `Window.Gamma` | 0xfc | float | inline | 1.0f (`0x3f800000`) | `0x140a6d434 mov dword [rdi+0xfc],0x3f800000` |
| `Gameplay.TextLanguage` | 0x100 | string | W | `"English"` | `0x140a6d452 mov rdx,[0x1452d0f60]` (=`0x1450516b8` `"English"`) → `0x140a6d45c call 0x140057310` (UTF-8→UTF-16, CP 65001) |
| `Gameplay.AudioLanguage` | 0x120 | string | W | same as `TextLanguage` (`"English"`) | `0x140a6d461 cmp r14,rsi` then the wide copy at `0x140a6d46a`–`0x140a6d578` |
| `Gameplay.ExtendedCameraDistance` | 0x140 | bool | B | false | `0x140a6d58f mov byte [rdi+0x140],0` |
| `Gameplay.AutoSaveInterval` | 0x144 | int | inline | 0 | `0x140a6d596 mov dword [rdi+0x144],ebx` |
| `Gameplay.DefaultStampsWritten` | 0x148 | bool | B | false | `0x140a6d59c mov byte [rdi+0x148],0` |
| `Sound.MasterVolume` | 0x14c | int | inline | 100 | `0x140a6d5a3 mov dword [rdi+0x14c],0x64` |
| `Sound.MusicVolume` | 0x150 | int | inline | 100 | `0x140a6d5ad mov dword [rdi+0x150],0x64` |
| `Sound.UIVolume` | 0x154 | int | inline | 100 | `0x140a6d5b7 mov dword [rdi+0x154],0x64` |
| `Sound.VoiceVolume` | 0x158 | int | inline | 100 | `0x140a6d5c1 mov dword [rdi+0x158],0x64` |
| `Sound.SFXVolume` | 0x15c | int | inline | 100 | `0x140a6d5cb mov dword [rdi+0x15c],0x64` |
| `Sound.SoundAPI` | 0x160 | string | W | `"Default"` | `0x140a6d5f6 lea rdx` + `0x140a6d5fd call 0x14004e610` (r8d=7) |
| `UI.UseHighResUITextures` | 0x180 | bool | B | false | `0x140a6d602 mov word [rdi+0x180],0` (low byte) |
| `Capture.Autostart` | 0x181 | bool | B | false | same word (high byte) |
| `Capture.FixedFPS` | 0x184 | int | U | 30 (`0x1e`) | `0x140a6d60b mov dword [rdi+0x184],0x1e` |
| `Capture.Prefix` | 0x188 | string | W | `"Frame_"` | `0x140a6d636 lea rdx` + `0x140a6d63e call 0x14004e610` |
| `Capture.Format` | 0x1a8 | string | W | `"bmp"` | `0x140a6d663 lea rdx` + `0x140a6d66b call 0x14004e610` |
| `Capture.VideoCompression` | 0x1c8 | int | H | 100 | `0x140a6d66f mov dword [rdi+0x1c8],0x64` |
| `Capture.ScreenshotFormat` | 0x1d0 | string | W | `"jpg"` | `0x140a6d69a lea rdx` + `0x140a6d6a2 call 0x14004e610` |
| `Debugging.EnableFailureHighlighting` | 0x1f0 | bool | B | false | `0x140a6d6a6 mov byte [rdi+0x1f0],0` |
| `Debugging.FailureConfigFileName` | 0x1f8 | string | W | `data/graphics/effects/failure/failure_config.cfg` | `0x140a6d6ce lea rdx` (r8d=48) |
| `Debugging.FailureTextureFileName` | 0x218 | string | W | `data/graphics/effects/failure/failure_texture.png` | `0x140a6d6f5 lea rdx` (r8d=51) |
| `Debugging.EnableTestDataHighlighting` | 0x238 | bool | B | false | `0x140a6d704 mov byte [rdi+0x238],0` |
| `Debugging.TestDataTextureFileName` | 0x240 | string | W | `data/graphics/effects/failure/test_data_texture.png` | `0x140a6d728 lea rdx` (r8d=0x33) |
| `Debugging.TestDataConfigFileName` | 0x260 | string | W | `data/graphics/effects/failure/test_data_config.cfg` | `0x140a6d751 lea rdx` (r8d=0x32) |
| `Debugging.TestDataConfigColor` | 0x280 | int | H | `0xFF00FFFF` | `0x140a6d760 mov dword [rdi+0x280],0xff00ffff` |
| `Debugging.EnableFindHardcodedStringMode` | 0x284 | bool | B | false | `0x140a6d771 mov word [rdi+0x284],0` (low byte) |
| `Debugging.GetTextsFromToolOne` | 0x285 | bool | B | false | same word (high byte) |
| `Debugging.DebugInfoServerPort` | 0x288 | int | H | 1800 (`0x708`) | `0x140a6d77a mov dword [rdi+0x288],0x708` |
| `Debugging.DebugInfoServerName` | 0x290 | string | W | `"Anno 7"` | `0x140a6d79f lea rdx` (r8d=6) |
| `Debugging.PauseCallInThreadDuringLoading` | 0x2b3 | bool | B | false | `0x140a6d7ae mov dword [rdi+0x2b0],0x1000101` → byte at `+0x2b3` = 0 |
| `Debugging.DisableInputWhenClientIsNotFocused` | 0x2b4 | bool | B | false | `0x140a6d7b8 mov word [rdi+0x2b4],0` |

`InitFileVersion` has one behaviour no other key has: after the read, the loader compares it with
16 and takes an upgrade path when it differs —
`0x140a6e1a5 cmp dword ptr [rsi+0x2d8],0x10; je 0x140a6e2fb`, with the upgrade doing
`0x140a6e1c4 call 0x140a6f1c0` and then re-entering vtable slot 1 (`0x140a6e1d3 call qword [rax+8]`).

The `+0x2d8` value is written by the loader itself, not only by the ini; still, an ini that omits
the key leaves 16, which is the value the `je` expects.

---

## 3. The shipped `enginesettings` XML: what it holds, and what it does not

Population and provenance: `data/config/engine/enginesettings/default.xml` (3,863 B, SHA-256
`F20C7280…A9AE0C4`) and `extended.xml` (3,868 B, SHA-256 `B3591EF0…C580299F`), both extracted
read-only from the installed `<game>\maindata`. Each contains one `<ViewDistance>` block with
**five** `<QualityLevel0..4>` and **thirteen** leaf keys per level (8 scalars + `LOD0..LOD4`).
That is the whole document: 65 numbers.

The whole tag vocabulary of both files is `EngineSettings`, `ViewDistance`, `QualityLevel0`…`QualityLevel4`,
the eight field names listed below, and `LODDistances`/`LOD0`…`LOD4` — checked by extracting every
element name from both documents. **No `engine.ini` key appears in either file**: none of the 51 keys
of §2 (tag form `<Key>`), none of the tier keys of §4.2, not `QualitySetting`. The two XML files are
not a fallback for the ini; they are a different document read by a different function, and the only
name they share with the ini is `ViewDistance` (which is also a quality-tier key, §4.2, read by a
third function).

The XML's reader is `FUN_141c72190`. The only RIP-relative LEA reference to the `default.xml` path
(`0x1451e4ac0`, scanned in every executable section for the 14 LEA opcodes) is
`0x141c3f83f lea rdx,[rip+…]`; the `extended.xml` path is `0x1451e4a60`, referenced by
`0x141c3f838`. The reader reads, in order:

| XML key | destination | evidence |
|---|---|---|
| `ViewDistance` | `obj+0x00` float | `0x141c721b8 lea rdx→0x14515fe80`, `0x141c721c2 call 0x140090960`, `r8 = obj+0` |
| `ObjectViewDistance` | `obj+0x08` float | `0x141c721cb lea rdx→0x1451e9028`, `r8 = obj+8` (`0x141c721c7`) |
| `ClusterStartDistance` | `obj+0x10` float | `0x141c721de lea rdx→0x1451e9058`, `r8 = obj+0x10` |
| `ClusterViewDistance` | `obj+0x18` float | `0x141c721f4 lea rdx→0x1451e9040`, `r8 = rbx = obj+0x18` |
| `TerrainCacheSizeFactor` | `obj+0x20` float | `0x141c72207 lea rdx→0x1451e9088`, `r8 = obj+0x20` |
| `DClusterCacheSizeFactor` | `obj+0x24` float | `0x141c7221a lea rdx→0x1451e9070`, `r8 = obj+0x24` |
| `MinimumObjectSizeInPixels` | `obj+0x28` float | `0x141c7222d lea rdx→0x1451e90c0`, `r8 = obj+0x28` |
| `PropFadeDistanceMultiplier` | `obj+0x2c` float | `0x141c72240 lea rdx→0x1451e90a0`, `r8 = obj+0x2c` |
| `LODDistances/…` | `obj+0x30` array | `0x141c72252 lea rdx→0x1451e90e8` (enter), `0x141c7226b lea r14,[r15+0x30]`, `0x141c72283 lea rdx→0x1451e90dc` `"LOD%d"` |

The level section name is built **by the caller**, not by the reader: a loop at `0x141c3537a`
formats `"QualityLevel%d"` (`0x141c3539d lea rdx→0x1451e3a80`, formatter `0x1400514d0`, index in
`r8d`), enters that section and calls `0x141c72190` with the level's struct base
(`0x141c35390 mov r15,[r13+0x198]; add r15,r14` → `0x141c35416 call 0x141c72190`). Inside the
reader the per-LOD key is built the same way from `"LOD%d"` at `0x1451e90dc`
(`0x141c72283 lea rdx→0x1451e90dc`). The reader is the same direction-polymorphic function
AGENTS.md calls out for `+0x91` (`0x141c722a1 cmp byte ptr [rdi+0x91],0`).

`CRenderEngine::Create` (`0x141c3f7b0`) chooses the file:

```
141c3f81f  movzx ecx, byte ptr [rsi + 0xe5]
141c3f835  test cl, 2
141c3f838  lea rax, [rip + 0x35a5221]      ; -> 0x1451e4a60  extended.xml
141c3f83f  lea rdx, [rip + 0x35a527a]      ; -> 0x1451e4ac0  default.xml
141c3f846  cmovne rdx, rax                 ; bit 1 set -> extended, else default
```

So `default.xml` is the default document and `extended.xml` is used only when settings flag `+0xe5`
bit 1 is set. Both are shipped with the same shape and different values (extended reaches
ViewDistance 1250 at level 4 against 750).

### 3.1 The shipped values (all five levels, `default.xml`)

In the TSV these rows carry the `es.` prefix (`es.ViewDistance`, `es.LODDistances.LOD0`, …) so they
cannot be confused with the identically named `engine.ini` keys; `vds+0xNN` is the offset inside the
per-level view-distance struct, not inside `CEngineSettings`.

| key | L0 | L1 | L2 | L3 | L4 |
|---|---:|---:|---:|---:|---:|
| `ViewDistance` | 450 | 500 | 550 | 650 | 750 |
| `ObjectViewDistance` | 375 | 425 | 450 | 525 | 600 |
| `ClusterStartDistance` | 180 | 180 | 190 | 200 | 200 |
| `ClusterViewDistance` | 400 | 450 | 500 | 575 | 675 |
| `TerrainCacheSizeFactor` | 1.05 | 1.15 | 1.25 | 1.40 | 1.55 |
| `DClusterCacheSizeFactor` | 1.00 | 1.10 | 1.20 | 1.40 | 1.60 |
| `MinimumObjectSizeInPixels` | 12 | 12 | 10 | 8 | 6 |
| `PropFadeDistanceMultiplier` | 120 | 50 | 30 | 20 | 20 |
| `LODDistances/LOD0` | 0 | 0 | 20 | 20 | 30 |
| `LODDistances/LOD1` | 0 | 20 | 40 | 50 | 60 |
| `LODDistances/LOD2` | 40 | 40 | 70 | 90 | 100 |
| `LODDistances/LOD3` | 110 | 130 | 150 | 180 | 200 |
| `LODDistances/LOD4` | 375 | 425 | 450 | 525 | 600 |

These are shipped data, so for these keys the XML states the value and no code default is involved.
The XML does not state what the reader does when a `QualityLevelN` section is missing; the struct
fields would then keep whatever the caller initialised (open, §6).

---

## 4. What `FUN_140a6f7a0` does **not** read

The function reads the eight sections named in §1. Three groups of `engine.ini` keys live outside
it, and all three are under `RenderEngine`:

### 4.1 `RenderEngine.QualitySetting` — `FUN_140a70370`

Stored as an index at `+0x3c`, default **2** (`0x140a6d3c6 mov dword ptr [rdi+0x3c],2`). The ini
value is a **preset name**, not a number: the reader takes the current index, looks the name up in a
`char*` table at `0x145e64f08`, converts it to UTF-16 (`0x140a703b7 mov rdx,[rsi+rax*8]`,
`0x140a703bf call 0x140057310`) and looks that string up under the key `QualitySetting`
(`0x1450ffad0`, read with the wide-string accessor `0x1400c3fb0` at `0x140a703d3`). The table:

| index | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| name | `Low` | `Medium` | `High` | `VeryHigh` | `UltraHigh` | `Custom` |

### 4.2 The 13 tier keys and `FeedbackQualityLevel` — `FUN_140a70580`, called 6× from `FUN_140a6f7a0` (`0x140a6f939`)

Called with the preset index 0..5, the function uses the **preset name as the section name**
(`0x140a705b0 mov rdx,[rax + r13*8 + 0x5e64f08]` → the same table at `0x145e64f08`) and reads 13
byte-valued keys from a name table at `0x145f046a0`, into a 13-byte array whose pointer sits at
`cfg + 0x40 + i*0x18`, plus one u32 at `cfg + 0xd0 + i*4`:

| slot | key | key address |
|---:|---|---|
| 0 | `Water` | `0x1450763a8` |
| 1 | `Lighting` | `0x14515fb68` |
| 2 | `Shadow` | `0x14515feec` |
| 3 | `Terrain` | `0x145075338` |
| 4 | `Texture` | `0x14515fb18` |
| 5 | `Anti-Aliasing` | `0x1451e9100` |
| 6 | `SMAA` | `0x1451e90f8` |
| 7 | `Shader` | `0x14515fb3c` |
| 8 | `PostEffects` | `0x1451e9118` |
| 9 | `VSYNC` | `0x1451e9110` |
| 10 | `Object` | `0x1450ea090` |
| 11 | `ViewDistance` | `0x14515fe80` |
| 12 | `FSRUpscaling` | `0x1451e9138` |
| — | `FeedbackQualityLevel` (u32) | `0x1450ffab8` |

Each byte is clamped against `maxima[13]` at `0x1451e3780` =
`[2,3,4,2,2,3,1,2,1,1,4,4,5]` (`0x140a706c1 movzx edx, byte [r13+rsi*4+0x51e3780]`,
`0x140a706d8 mov byte ptr [rcx+rsi],al`). `FeedbackQualityLevel` is read at `0x140a707df`
(key `0x1450ffab8`); when its value is not `0xff` **and** the preset array's 13th byte (slot 12, the
`FSRUpscaling` slot) is still 0 (`0x140a7085f cmp byte ptr [rdi+0xc],0; jne`), 0..5 selects
1/2/5/0 through the jump table at `0x140a7086a`–`0x140a7088f` (`mov byte ptr [rdi+0xc],N`).

The per-preset **defaults** are allocated and filled by `FUN_140a6ee10` (called 6× from the
constructor at `0x140a6d3d6`). Preset 0 (Low) arm: slots 0..11 =
`0,0,0,0,0,1,1,0,0,1,0,0`, `FeedbackQualityLevel` (`+0xd0`) = 0; preset 1 (Medium) arm: slots 0..11
all `1`, `+0xd4` = 1. Neither arm writes slot 12; the remaining presets are an open item (§6).

### 4.3 What is left

Nothing else in `FUN_140a6f7a0`'s eight sections. Any other key the game writes into `engine.ini`
(if it exists) is not read by this function; the three groups above are the only ini readers found
for the renderer.

---

## 5. What the viewer must print when the ini omits a key

Rule, in one line: **never be silent, and never invent a value.** The engine's behaviour is
"default survives", so the viewer's behaviour is "use the same value, and say where it came from".

For each key in §2 that the viewer consumes, when the block or key is absent (or the file does not
exist):

```
NOT FOUND engine.ini RenderEngine.LightBoundToCamera -> code default true (ctor 0x140a6d3bc)
```

Requirements:

1. **the key path as the engine nests it** (`<Section>.<Key>`, e.g. `Debugging.TestDataConfigColor`);
2. **the code default from §2**, as the same type the engine uses (bool, int, float, or the exact
   string including its case — `"DX11"`, `"Anno 7"`, `"Frame_"`);
3. **the constructor store address**, so the line can be re-verified against this exe;
4. classification: `Log.NotFound("engine.ini.<Section>.<Key>", …)` when the value is informational
   (paths, capture names, debug-server settings) and `Log.Omission("engine.ini.<Section>.<Key>", …)`
   when the viewer substitutes it into a rendered result (Gamma, LightBoundToCamera, the window
   size, the quality tier). `engine.ini.*` codes must be registered so
   `tools/omission_baseline.py` sees them; an uncoded `NF-OTHER` fails the population gate.
5. For the shipped-XML side (§3): print the level actually used and the file it came from
   (`from enginesettings default.xml QualityLevel2`); if no level is selected, `NOT FOUND` — do not
   silently fall back to `default.xml` level 0.

The existing reader `src/IslandEditor.Core/Games/EngineIni.cs` already returns `null` for absent
keys and `Describe()` prints `ini <Block>.<Key> = NOT FOUND`; requirement 2–3 above is what it does
not yet carry. This document does not change that file (read-only task).

Two values cannot be printed as a fixed default because the engine does not have one:
`Window.ScreenXSize` / `Window.ScreenYSize` default to the desktop client rect measured at
construction (`GetDesktopWindow` + `GetClientRect`, §2). If the ini omits them the viewer must say
`NOT FOUND … (engine default = current client rect W×H, not a constant)` rather than choosing a
size.

---

## 6. Open items

1. **Per-preset tier defaults for presets 2..5.** `FUN_140a6ee10` has six arms that allocate a
   13-byte array each; only the Low and Medium arms were read at instruction level here. The
   remaining arms are in the same function and can be extracted the same way.
2. **`ClusterViewDistance` gap.** The XML reader passes `+0x18` and `+0x20` to the float accessor,
   leaving `+0x1c` unaccounted for, and the same for `+0x04` and `+0x0c`. The struct size is not
   established from the XML alone.
3. **XML absent-section behaviour.** `FUN_141c72190` is only called when the caller finds the level
   (`0x141c35409 cmp qword ptr [rbx+0x20],0; je 0x141c3541b`), and its LOD loop only runs when the
   document has a `LODDistances` node (`0x141c7225c call 0x14008c250; test al,al; je 0x141c723d3`).
   What the caller initialises the struct to is not traced.
4. **Present-but-wrong-type keys.** The bool reader writes `false` for a non-bool node
   (`0x1400c415d`), and the u32 reader takes `[node]` without a type test (`0x1400c3b2e`). The
   viewer currently treats a wrong-type JSON value as absent; that is a deliberate difference and
   should be stated wherever the values are consumed.
5. **Settings → renderer.** Untouched here: `RD3D-CONFIG-KEYS.md` §0.2 records that the ini object
   (`DAT_1462bc270`) and `rd3d::CEngineSettings` (`DAT_1462bc5e8`) have no common caller.
6. **Save direction.** The same accessors write the document when `doc+0x18 == 0`
   (e.g. `0x1400c3b5b`–`0x1400c3b71`). The ini is therefore also *written* through this code; which
   process calls it in write mode was not traced.

---

## 7. Corrections to earlier documents

* `ENGINE-SETTINGS.md`/`RD3D-CONFIG-KEYS.md` give `RenderEngine.DeviceType`'s code default as
  `"DX12"`. In this installed exe the constructor stores **`"DX11"`**: `0x140a6d39a mov r8d,4`,
  `0x140a6d3a0 lea rdx,[rip+0x46307c1]` → `0x14509db68`, whose bytes are `44 58 31 31 00` (`DX11`),
  and `0x140a6d3aa call 0x14004f460` copies 4 chars. The live ini's `"DX12"` is a user value, not
  the code default.
* `ENGINE-SETTINGS.md` summarises the file as "view distance and LOD only". The block actually
  carries **thirteen** leaf keys per level (eight scalars + `LOD0..4`) and `FUN_141c72190` fills all
  thirteen; the document's own table already lists the eight scalars, so only the summary line is
  loose.
* `RD3D-CONFIG-KEYS.md` §1.3 says `Gamma` is the only key parsed by hand. It is not: the five
  `Sound.*Volume` keys and `Gameplay.AutoSaveInterval` are hand-parsed in the same function
  (`0x140a6fcd7`, `0x140a6fd8b`, `0x140a6fe4b`, `0x140a6ff0b`, `0x140a6ffcb`, `0x140a6fbbe`).

---

## 8. Reproduction

```powershell
$exe = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe"
python tools\annore\re\exe_bytes.py $exe 0x140a6f7a0 --disasm 900      # 51 keys, 8 sections
python tools\annore\re\exe_bytes.py $exe 0x140a6d1a0 --disasm 1900     # constructor defaults
python tools\annore\re\exe_bytes.py $exe 0x1400c4110 --disasm 30       # bool accessor, absent path
python tools\annore\re\exe_bytes.py $exe 0x14509db68 --ascii           # "DX11"
python tools\annore\re\exe_bytes.py $exe 0x140a70370 --disasm 70       # QualitySetting / preset table
python tools\annore\re\exe_bytes.py $exe 0x140a70580 --disasm 260      # 13 tier keys + clamp
python tools\annore\re\exe_bytes.py $exe 0x141c72190 --disasm 220      # enginesettings XML reader
```

The machine-readable form of §2 and §3 is `engine-settings-defaults.tsv` next to this file.
