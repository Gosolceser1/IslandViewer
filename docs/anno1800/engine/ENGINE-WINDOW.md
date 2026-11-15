# Anno 1800 — window / viewer subsystem

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Everything below was recovered from `Anno1800.exe` with Ghidra (project `ghproj_anim`, which carries the
5,121 log-string names; `ghproj_targets` used as a second opinion, and for the whole second pass in §19).
Each claim is an address plus the instruction or decompiled line that proves it. Where a fact could not be
established it is marked **UNKNOWN** and the search that was run is stated.

Nothing in `src\` was touched; this file is the only artefact.

§19 is the second pass: it closes the two former gaps (shipped DXGI format, caller of
`CDevice3D12::Reset`) and corrects three claims in §2/§6/§11 that the first pass got wrong (the vtable
base of `CDevice3D12` is `0x1451f3b70`, not `0x1451f3b68`, so `Reset` is slot 4 / offset `0x20`).

---

## 0. Short answer

The game owns exactly **two windows** and **no message-only window**:

| window | class | created by | purpose |
|---|---|---|---|
| **main window** | `L"Anno 1800"` (wide, `RegisterClassExW`) | `rd3d::COutputWindow::Create` @ `0x141d0d6b0` | the visible game window; the swapchain's `hWnd` |
| **hidden helper** | `"Invisible"` (ANSI, `RegisterClassExA`) | `rd3d::COutputWindow` ctor @ `0x141d0c540` | 128×128 invisible top-level window; used as the *size source* when the real window's client area collapses, and as the "no real window" sentinel |

* The singleton is `DAT_1462d7758` (`0x1462d7758`) — `141d0c5dc: MOV qword ptr [0x1462d7758],RDI`.
* The visible window handle is `*(HWND*)(singleton + 0x10)` — `141d0dbd4: MOV qword ptr [RBX + 0x10],RAX`
  (the `ShowWindow` sites in the named corpus all read `DAT_1462d7758 + 0x10`, e.g. `141d0e0c0`… see §7).
* Fullscreen is **borderless**, not exclusive — except for one specific maximized+borderless state that
  also calls `IDXGISwapChain::SetFullscreenState(TRUE)` (§11).
* The process is **DPI-unaware**: the embedded manifest has no `dpiAware`/`dpiAwareness` element and no
  `SetProcessDpiAwareness*` / `SetProcessDPIAware` is imported or resolved by name (§9).
* Keyboard is *not* handled by `WM_KEYDOWN` in the window procedure; keys are polled with
  `GetAsyncKeyState` and mapped through a 256-entry **virtual-key** table to 31 bindable key ids (§8, §19.5).
* The back buffer is **`DXGI_FORMAT_R8G8B8A8_UNORM`**, `FLIP_DISCARD`, 2 buffers, no MSAA and no sRGB —
  `device+0x10 = 6` is written once by the `CDevice3D` constructor (§11.1, §19.2).
* A resize is *not* driven by `WM_SIZE`: every frame `BeginFrame` asks the device
  `IsCurrent()` (vtable `0x18`) and calls `Reset()` (vtable `0x20`) when it answers 3 (§12, §19.1).

---

## 1. Where the code lives

| address | name (from log strings / corpus) | role |
|---|---|---|
| `0x141d0c540` | `rd3d::COutputWindow` ctor | registers `"Invisible"`, creates the hidden helper, snapshots desktop/monitor size |
| `0x141d0c820` | `rd3d::COutputWindow` dtor | `ClipCursor(0)`, clears icons, `DestroyWindow` ×2, clears the singleton |
| `0x141d0d6b0` | **`rd3d::COutputWindow::Create`** | registers `L"Anno 1800"`, creates + shows the main window |
| `0x141d0d630` | `SetOutputWindow(HWND)` | adopt an external HWND: install our WndProc via `SetWindowLongPtrA(GWLP_WNDPROC)` |
| `0x141d0ec70` | static class WndProc | forwards to `0x141d0e410` |
| `0x141d0e410` | **the real WndProc** | all message handling (§7) |
| `0x141d0e0c0` | **the message pump** | `PeekMessageA`/`TranslateMessage`/`DispatchMessageA` (§6) |
| `0x141d0e2b0` | `ApplyStyle()` | `SetWindowLongA(hwnd, GWL_STYLE, ComputeStyle())` |
| `0x141d0e2f0` → `0x14f931440` | `UpdateRenderSize()` | vtable slot 3; `GetClientRect` → `+0x64/+0x68` |
| `0x141d0dfe0` / `0x141d0e050` → `0x14f92f8c0` | save / restore `WINDOWPLACEMENT` | |
| `0x141d0df60` | leave maximized state | |
| `0x141d0d5a0` | `SetCursorForClient()` | `SetCursor` + `ShowCursor` policy (§10) |
| `0x140ad5e50` | `SetRawMouse(bool)` | `RegisterRawInputDevices` (§7.3) |
| `0x14f92e160` | **mode switch** (windowed/borderless/fullscreen) | `ShowWindow`+`SetWindowPos` (§11) |
| `0x14f930d60` | `ComputeStyle()` | the `WS_*` bit logic (§5) |
| `0x14f932200` | `UpdateClipCursor(bool)` | |
| `0x1400e2860` | window bootstrap | ctor + `Create` + `WM_SETICON` |
| `0x1400e2820` | per-frame pump | calls the message pump, sets the quit flag |
| `0x141d461d0` | `rd3d::CDevice3D12::SetupSwapChain` | (§12) |
| `0x141d44ef0` | `rd3d::CDevice3D12::Reset` | resize; vtable offset **0x20** (§12, §19.1) |
| `0x141cd0f40` | `rd3d::CDevice3D::Reset` | base: copies client size into the device; vtable offset **0x20** (§12, §19.1) |

Source paths embedded as log tags confirm the module names (`xref` on the string, addresses are of the
literals and of the `DATA` references that load them):

* `0x1451f62e0` = `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Utilities\Window\OutputWindow.cpp`,
  loaded at `141d0d76d` / `141d0d925` with line numbers `0x33e` / `0x346` and method
  `rd3d::COutputWindow::Create`.
* `0x1451f7a30` = `…\DirectX12\Device3D\Device3D12.cpp` (`141d44fa8` in `CDevice3D12::Reset`,
  `141d4637c` in `SetupSwapChain`, `141d459b2` in `CreateFrameBuffers`, `141d45f8d` in `CreateDevice`).
* `0x1451ec020` = `…\Common\Device3D\Device3D.cpp` (`141cd0fd7` in `CDevice3D::Reset`,
  `141cd11b0` in `OnPresentFailed`).

---

## 2. `COutputWindow` object layout

Allocated as `0x1a0` bytes and constructed in `0x1400e2860` (decompiled lines 23-24:
`FUN_1443d5968(0x1a0)` then `FUN_141d0c540(that)`). vtable = `0x1451f5690`
(`141d0c55e: LEA RAX,[0x1451f5690]` / `141d0c565: MOV qword ptr [RCX],RAX`).

| offset | type | meaning | proving instruction |
|---|---|---|---|
| `+0x00` | vptr | vtable `0x1451f5690`; slots `[0]`=`0x141d0c7e0`, `[1]`=`0x1400ea3b0` (get command queue), `[2]`=`0x141d0d630`, `[3]`=`0x141d0e2f0`, `[4]`=`0x14566c4f0` | `141d0c565` |
| `+0x08` | `HWND` | **current size / render window**: the main HWND when its client rect is valid, the helper `+0x18` when it is degenerate (§19.3) | `141d0dbfe: MOV qword ptr [RBX + 0x8],RAX` (Create); `14f931474: MOV qword ptr [RBX + 0x8],RCX` / `14f93148d: MOV qword ptr [RBX + 0x8],RAX` (UpdateRenderSize) |
| `+0x10` | `HWND` | **main HWND** — every Win32 call uses this | `141d0dbd4: MOV qword ptr [RBX + 0x10],RAX` |
| `+0x18` | `HWND` | **hidden "Invisible" helper HWND** | `141d0c7c2: MOV qword ptr [RDI + 0x18],RAX` |
| `+0x20` | `WNDPROC` | previous proc saved by `SetWindowLongPtrA` | `141d0d69b: CALL SetWindowLongPtrA(hwnd,-4,FUN_141d0ec70)` / `141d0d6a1: MOV [RBX+0x20],RAX` |
| `+0x28`..`+0x4c` | `WINDOWPLACEMENT` copy | `flags, showCmd, ptMin, ptMax, rcNormal` | `141d0dfe0`, `14f92f8c0` |
| `+0x50` | `u8` | `1` = use the built-in WndProc | `141d0c5f3: MOV word ptr [RDI + 0x50],0x101` |
| `+0x51` | `u8` | `1` = let `WM_ERASEBKGND` fall through | same instruction; cleared at `141cd0f74: MOV byte ptr [RDX + 0x51],0x0` (`CDevice3D::Reset`) |
| `+0x54`,`+0x58` | `int` | primary **monitor** width/height (`EnumDisplayMonitors`) | `141d0c722/725` |
| `+0x5c`,`+0x60` | `int` | **desktop client** width/height (`GetDesktopWindow`+`GetClientRect`) | `141d0c6e2/6eb` |
| `+0x64`,`+0x68` | `int` | **live client width/height** | `141d0dc2e/37`, refreshed by `14f9314df` + `14f9314ed` / `14f9314f8` |
| `+0x6c` | `u32` | **window-style flag word** (§5) | `141d0db38: MOV EAX,dword ptr [RBX + 0x6c]` |
| `+0x70` | `u32` | last `GWL_STYLE` written | `141d0dbe5: MOV dword ptr [RBX + 0x70],EAX` |
| `+0x78` | `HICON` | window icon from `data/graphics/ui/appicons/anno7.png` | `1400e2965: MOV qword ptr [RDI + 0x78],RAX` |
| `+0x80` | ptr | current cursor animation frame array | `FUN_140ad5c90`: `*(u64*)(DAT_1462d7758+0x80) = plVar4` |
| `+0x88`,`+0x8c` | `int` | window rect left/top | `141d0dc4b/54` |
| `+0x90`,`+0x94` | `int` | window width/height used by `SetWindowPos` | `14f92e34a/353` |
| `+0xa8` | `u8` | `1` = the HWND is an **adopted external window** (our WndProc chained over the host's). Written *only* by `SetOutputWindow`; the standalone game never sets it, so it stays `0` | `141d0d681: MOV byte ptr [RBX + 0xa8],0x1`; read at `141d0e0d0` (pump) and `141d0eca0` (WndProc) — see §19.7 |
| `+0xa9` | `u8` | suppress `SetFocus` in `WM_MOUSEMOVE` | `141d0e9ab: CMP byte ptr [RSI + 0xa9],0x0` |
| `+0xaa` | `u8` | `1` = focused | `141d0e5b2` / `141d0e5be` |
| `+0xab`/`+0xac` | `u8` | minimized / maximized | `141d0e645` / `141d0e637` (`MOV word ptr [RSI+0xab],…`) |
| `+0xad` | `u8` | close requested (`WM_CLOSE`) | `141d0e529: MOV byte ptr [RSI + 0xad],0x1` |
| `+0xe8` | listener | **message sink #1** — receives every message (§7.1) | `141d0e410` prologue |
| `+0x128` | listener | close sink (`WM_CLOSE`) | case `0x10` |
| `+0x168` | listener | per-frame sink, gets `(clientW, clientH)` | `141d0e0c0` |
| `+0x180` | `u32` | cursor animation start tick (`GetTickCount`) | `FUN_140ad5c90` (stores the `GetTickCount` result) |
| `+0x184` | `u32` | cursor animation index | `FUN_140ad5c90` (`*(u32*)(win+0x184) = 0`) |
| `+0x188` | `u8` | mouse-move seen since focus | `WM_MOUSEMOVE` / `WM_MOUSELEAVE` |
| `+0x189` | `u8` | **raw mouse enabled** | `140ad5e50`: `*(char*)(DAT_1462d7758+0x189) = param_2` |
| `+0x18c`,`+0x190` | `int` | accumulated raw-mouse x / y | `140ad5ea1` / `140ad5eae`, `141d0e775` / `141d0e781` |
| `+0x194` | `u32` | mouse **button mask** | `WM_LBUTTONDOWN`…`WM_XBUTTONUP` |
| `+0x198` | `u8` | `TrackMouseEvent` armed | `141d0dc63` / `141d0dc8a` |

---

## 3. The hidden helper window — class `"Invisible"` (ANSI)

`rd3d::COutputWindow` ctor, `0x141d0c540`:

```
141d0c728: MOV qword ptr [RBP + -0x29],0x50      ; cbSize = 0x50, style = 0
141d0c730: LEA RAX,[0x141d0ece0]                 ; lpfnWndProc = 0x141d0ece0
141d0c737: MOV qword ptr [RBP + -0x21],RAX
141d0c747: MOV ECX,0x4                           ; GetStockObject(BLACK_BRUSH = 4)
141d0c74c: CALL qword ptr [0x144ec90e0]
141d0c75a: LEA RBX,[0x145135ab0]                 ; "Invisible"
141d0c767: CALL qword ptr [0x144ec9660]          ; GetModuleHandleA(0)
141d0c779: CALL qword ptr [0x144ec9c78]          ; RegisterClassExA(&wcx)
141d0c797: MOV dword ptr [RSP + 0x38],0x80       ; nHeight = 128
141d0c79f: MOV dword ptr [RSP + 0x30],0x80       ; nWidth  = 128
141d0c7b1: XOR R9D,R9D                           ; dwStyle = 0
141d0c7b4: MOV R8,RBX                            ; lpWindowName = "Invisible"
141d0c7b7: MOV RDX,RBX                           ; lpClassName  = "Invisible"
141d0c7ba: XOR ECX,ECX                           ; dwExStyle = 0
141d0c7bc: CALL qword ptr [0x144ec9c80]          ; CreateWindowExA
141d0c7c2: MOV qword ptr [RDI + 0x18],RAX        ; -> +0x18
```

`WNDCLASSEX` as filled in (`0x145135ab0` = `"Invisible"`, verified by hexdump):

| field | value |
|---|---|
| `cbSize` | `0x50` |
| `style` | `0` |
| `lpfnWndProc` | `0x141d0ece0` |
| `cbClsExtra`, `cbWndExtra` | `0` |
| `hInstance` | `GetModuleHandleA(NULL)` |
| `hIcon`, `hIconSm` | `NULL` |
| `hCursor` | `NULL` |
| `hbrBackground` | `GetStockObject(4)` = `BLACK_BRUSH` |
| `lpszMenuName` | `NULL` |
| `lpszClassName` | `"Invisible"` |

`CreateWindowExA(0, "Invisible", "Invisible", 0, 0, 0, 128, 128, NULL, NULL, hInstance, NULL)` — style `0`
means a plain, never-shown top-level window. It is **not** a message-only window (`HWND_MESSAGE` is never
used anywhere in the binary).

Uses of `+0x18`:

* `rd3d::COutputWindow::UpdateRenderSize` (`0x14f931440`) picks the helper window as the size source when
  `GetClientRect(main)` comes back degenerate, and otherwise keeps the helper the same size as the main
  client area (full disassembly in §19.3):
  ```
  14f931452: CALL GetClientRect(main, &rc)
             if (rc.right-rc.left <= 0 || rc.bottom-rc.top <= 0)
  14f93148d:     MOV qword ptr [RBX + 0x8],<helper>    ; +0x8 = size source = helper
  14f931491:     CMP RAX,RCX / JNZ 0x14f9314d7         ;   (skip the SetWindowPos)
             else
  14f931474:     MOV qword ptr [RBX + 0x8],<main>      ; +0x8 = size source = main
  14f9314cd:     CALL SetWindowPos(helper, 0, 0,0, w, h, 0x14)  ; mirror the size into the helper
  14f9314df: CALL GetClientRect(win+0x8, &rc)
  14f9314ed: MOV dword ptr [RBX + 0x64],<rc width>
  14f9314f8: MOV dword ptr [RBX + 0x68],<rc height>
  ```
  The purpose is to keep the device away from a **0×0 back buffer** when the window is minimised.
* `141d461d0` (SetupSwapChain) compares `+0x08 != +0x18`, i.e. "is the size source the dummy?", to decide
  whether a *real* window exists before entering exclusive fullscreen:
  `141d46507: MOV RAX,qword ptr [RCX + 0x18]` / `141d4650b: CMP qword ptr [RCX + 0x8],RAX` /
  `141d4650f: JZ 0x141d46530` (§11.4, §19.3).

---

## 4. The main window — class `L"Anno 1800"` (wide)

`rd3d::COutputWindow::Create(longlong *this, std::string *name, uint styleFlags, int rendererMode, uint *requestedSize)`
— `0x141d0d6b0`. Caller: `1400e28d2: CALL 0x141d0d6b0` inside `0x1400e2860`.

### 4.1 Class registration

```
141d0dab8: CALL qword ptr [0x144ec9660]          ; GetModuleHandleA(NULL) -> R14
141d0daac: CALL 0x140057310                      ; narrow name -> wide string at [RBP-0x50]
141d0dac1: MOV dword ptr [RBP + 0x40],0x50       ; cbSize = 0x50
141d0dacc: MOV dword ptr [RBP + 0x44],0x8        ; style  = CS_DBLCLKS
141d0dad3: LEA RAX,[0x141d0ec70]                 ; lpfnWndProc
141d0dada: MOV qword ptr [RBP + 0x48],RAX
141d0dac8: MOV qword ptr [RBP + 0x58],RAX        ; hInstance = GetModuleHandleA(0)
141d0dae6: MOV EDX,0x7f00                        ; IDC_ARROW
141d0daed: CALL qword ptr [0x144ec9c48]          ; LoadCursorA(NULL, 0x7f00)
141d0daf7: MOV ECX,0x4
141d0dafc: CALL qword ptr [0x144ec90e0]          ; GetStockObject(BLACK_BRUSH)
141d0db26: LEA RCX,[RBP + 0x40]
141d0db2a: CALL qword ptr [0x144ec9c50]          ; RegisterClassExW(&wcx)
```

| `WNDCLASSEXW` field | value | evidence |
|---|---|---|
| `cbSize` | `0x50` | `141d0dac1` |
| `style` | `0x8` = **`CS_DBLCLKS`** | `141d0dacc` |
| `lpfnWndProc` | `0x141d0ec70` | `141d0dad3` / `141d0dada` |
| `cbClsExtra` / `cbWndExtra` | `0` | `141d0dade` / `141d0dae2` |
| `hInstance` | `GetModuleHandleA(NULL)` | `141d0dab8` / `141d0dac8` |
| `hIcon` | `NULL` (set later via `WM_SETICON`) | `141d0dade` / `141d0dae2` |
| `hCursor` | `LoadCursorA(NULL, 0x7F00)` = **`IDC_ARROW`** | `141d0dae6` / `141d0daed` |
| `hbrBackground` | `GetStockObject(4)` = **`BLACK_BRUSH`** | `141d0daf7` / `141d0dafc` |
| `lpszMenuName` | `NULL` | `141d0dae2` |
| `lpszClassName` | the wide form of `param_2` | `141d0daac` |
| `hIconSm` | `NULL` | `141d0dae2` |

**Class name = window title = `L"Anno 1800"`.** The narrow literal lives at `0x145054f78`
(hexdump: `41 6e 6e 6f 20 31 38 30 30 00` = `"Anno 1800"`) and is copied into a stack `std::string` in the
bootstrap:

```
1400e23dc: MOV qword ptr [RSP + 0x48],0x9          ; size = 9
1400e23e5: MOVSD XMM0,qword ptr [0x145054f78]      ; "Anno 180"
1400e23f3: MOVZX EAX,byte ptr [0x145054f80]        ; '0'
1400e23fe: MOV byte ptr [RSP + 0x41],0x0           ; NUL
1400e2467: CALL 0x1400e2860                        ; (app, &name, mode, &size)
```
`0x1400e2860` passes that same string as both `lpClassName` and `lpWindowName`
(`141d0db9d` / `141d0db93` both load the same buffer into `RDX` / `R8`).

### 4.2 Size clamping

```
141d0d6b0 lines 130-139: uVar = (this[0x5c] < requested[0x10]) ? this[0x5c] : requested[0x10]
                    *(uint*)(this+0x64) = min(desktopClientW, requestedW)
                    *(uint*)(this+0x68) = min(desktopClientH, requestedH)
```
and the two log lines are `"Display 0: {} x {} resolution\n"` (`0x1451f62a0`) and
`"Clamped resolution: {} x {}\n"` (`0x1451f6360`). Requested size comes from the settings object
`DAT_1462bc270` (`+0x74` and `+0xec`), passed in `requestedSize+0x10` / `+0x14` (`0x1400e2320` lines 50-53).

### 4.3 `CreateWindowExW` arguments

```
141d0db65: AND R9D,0x7f30ffff            ; mask of the existing style (0 when no HWND yet)
141d0db6c: TEST EAX,0x10008              ; flag word & (0x10000 | 0x8)
141d0db71: JNZ 0x141d0db87               ;   -> borderless
141d0db73: OR R9,0xcf0000                ;   WS_OVERLAPPEDWINDOW
141d0db7a: TEST AL,0x1                   ; flag word bit 0
141d0db7c: JNZ 0x141d0db8f
141d0db7e: AND R9,-0x50001               ;   clear WS_THICKFRAME|WS_MAXIMIZEBOX -> 0xCA0000
141d0db87: MOV EAX,0x80080000            ;   WS_POPUP|WS_SYSMENU
141d0dbce: CALL qword ptr [0x144ec9c58]  ; CreateWindowExW
```

| argument | value |
|---|---|
| `dwExStyle` | **`0`** (`141d0dbcc: XOR ECX,ECX`) — no `WS_EX_*` at all |
| `lpClassName` | `L"Anno 1800"` |
| `lpWindowName` | `L"Anno 1800"` |
| `dwStyle` | `0xCF0000` / `0xCA0000` / `0x80080000` (see above) |
| `X`, `Y` | `0x80000000` = **`CW_USEDEFAULT`**, or `0` when flag bit `0x10000` is set (`141d0db3b: BT EAX,0x10` / `141d0db44: CMOVC ESI,R13D`) |
| `nWidth`, `nHeight` | `+0x64`, `+0x68` (clamped client size, `141d0dbba/bbf`) |
| `hWndParent` | `NULL` |
| `hMenu` | `NULL` |
| `hInstance` | `GetModuleHandleA(NULL)` |
| `lpParam` | `NULL` |

### 4.4 Post-create sequence (all in `0x141d0d6b0`)

```
141d0dbd4  MOV [RBX+0x10],RAX              ; store HWND
141d0dbe0  CALL 0x141d0e250                ; = ComputeStyle() (thunk to 14f930d60)
141d0dbf4  CALL SetWindowLongA(hwnd,-16,style)   ; GWL_STYLE
141d0dbfe  MOV [RBX+0x8],RAX
141d0dc0a  CALL ShowWindow(hwnd,1)         ; SW_SHOWNORMAL
141d0dc14  CALL UpdateWindow(hwnd)
141d0dc22  CALL GetClientRect(hwnd,&rc)    ; -> +0x64,+0x68
141d0dc42  CALL GetWindowRect(hwnd,&rc)    ; -> +0x88,+0x8c (left,top)
141d0dc60  CALL [vtable+0x18]              ; slot 3 = 0x141d0e2f0 -> UpdateRenderSize
141d0dc8a  CALL TrackMouseEvent(&tme)      ; {cbSize=0x18, dwFlags=3, hwndTrack=hwnd}
```

`ShowWindow`'s `nCmdShow` is **`1` = `SW_SHOWNORMAL`**. There is **no `AdjustWindowRectEx`** anywhere in the
binary (it is not imported; the whole import table was enumerated, 804 entries). The engine therefore asks
for a *client* size and never corrects for the frame — the resulting window rect is whatever
`WS_OVERLAPPEDWINDOW` adds, and `+0x88/+0x8c` are read back afterwards with `GetWindowRect`.

The icon is installed by the bootstrap, not by `Create`:

```
1400e2931: CALL 0x141fa7710                       ; decode data/graphics/ui/appicons/anno7.png
1400e2960: CALL 0x141d0ca70                       ; -> HICON (CreateIconIndirect)
1400e2965: MOV qword ptr [RDI + 0x78],RAX         ; win+0x78 = icon
1400e296f: MOV EDX,0x80                           ; WM_SETICON
1400e2978: CALL SendMessageA(hwnd, WM_SETICON, ICON_SMALL=0, icon)
1400e298f: CALL SendMessageA(hwnd, WM_SETICON, ICON_BIG=1,   icon)
```

---

## 5. The style flag word at `+0x6C`

`ComputeStyle()` = `0x14f930d60` (also inlined into `Create` at `141d0db65`):

```
14f930d6b  uVar1 = GetWindowLongPtrA(hwnd, GWL_STYLE=-16)
14f930d73  uVar1 &= 0x7f30ffff
14f930d7a  if ((flags & 0x10008) == 0) {
14f930d81      if ((flags & 1) == 0) return uVar1 | 0xca0000;
14f930d8x      return uVar1 | 0xcf0000;
           } else return uVar1 | 0x80080000;
```

| bit | meaning | where read |
|---|---|---|
| `0x00001` | allow resize: `WS_OVERLAPPEDWINDOW` (`0xCF0000`) vs `0xCA0000` | `14f930d81` |
| `0x00002` | maximized (saved/restored around borderless) | `141d0da75`-`141d0da80` (`TEST CL,0x2` / `AND EAX,ECX`), `141d0d6b0` lines 193/277 |
| `0x00004` | alternate borderless state | `14f92e160` mode 1/2 |
| `0x00008` | **borderless** (`WS_POPUP|WS_SYSMENU`) | `14f930d7a` |
| `0x10000` | "covers the monitor exactly" — also forces `X=Y=0` | `141d0db3b`, `14f92e160` |
| `0x20000` | set unconditionally by `Create` | `0x141d0d6b0` line 70 (`param_3 | 0x20000`) |
| `0x80000` | "was maximized, restore on activate" | `141d0df60`, `WM_ACTIVATE` |
| `0x100000` | "maximized + borderless" test bit (`0x10002`) | `141d0e58e`, `141d0e238` |

The same word drives `SetThreadExecutionState` (§6) and `SetFullscreenState` (§12).

---

## 6. Message loop

`FUN_141d0e0c0` (`0x141d0e0c0`), called from `1400e282d: CALL 0x141d0e0c0` in `0x1400e2820` (the
per-frame app pump) and from `141c40982` (`rd3d::CRenderEngine::TestDevice`).

```
141d0e0c6: CMP byte ptr [RCX + 0xa8],0x0     ; adopted external window?
141d0e0d0: JNZ 0x141d0e246                   ;   -> XOR AL,AL / RET  (return 0 = quit)
141d0e0d6: CMP byte ptr [RCX + 0xad],0x0     ; close requested?
141d0e0dd: JNZ 0x141d0e246                   ;   -> return 0
141d0e0e3: MOV RCX,qword ptr [RCX + 0x168]   ; per-frame sink
141d0e0fd: MOV EAX,dword ptr [RBX + 0x68]    ;   arg = client height
141d0e10e: MOV EAX,dword ptr [RBX + 0x64]    ;   arg = client width
141d0e118: CALL qword ptr [RAX + 0x10]       ; sink->vtable[0x10](sink, &w, &h)
141d0e130: CALL qword ptr [0x144ec9af0]      ; PeekMessageA(&msg, 0, 0, 0, PM_REMOVE=1)
141d0e145: CALL qword ptr [0x144ec9ae8]      ; TranslateMessage(&msg)
141d0e150: CALL qword ptr [0x144ec9c40]      ; DispatchMessageA(&msg)
141d0e16b: CALL qword ptr [0x144ec9af0]      ; PeekMessageA again -> loop while non-zero
141d0e1ab: CALL qword ptr [0x144ec9418]      ; GetTickCount  (cursor animation)
141d0e20f: CALL 0x141d0d5a0                  ; SetCursorForClient(frame)
141d0e227: AND EAX,0x10002                   ; flags & (0x10000|0x2)
141d0e22c: CMP EAX,0x10002
141d0e233: MOV ECX,0x2                       ; ES_DISPLAY_REQUIRED
141d0e238: CALL qword ptr [0x144ec9308]      ; SetThreadExecutionState(2)
141d0e23e: MOV AL,0x1 / ADD RSP,0x60 / POP RBX / RET   ; return 1
```

* **`PeekMessageA`, never `GetMessageA/W`** — `GetMessage*` is not in the import table at all. The pump is
  non-blocking and is driven once per frame from the app loop.
* The pump returns **`1` = keep running, `0` = quit**, and there are exactly two ways to get `0`:
  `+0xa8 != 0` (an *adopted* external window — the host owns the message loop, see §19.7) and
  `+0xad != 0` (close requested). Both branch to the same `XOR AL,AL` epilogue at `141d0e246`.
* There is **no `WM_QUIT` check**: quit is the byte at `+0xad`, set by `WM_CLOSE` (`141d0e529`).
  The pump returning `0` makes `FUN_1400e2820` set the app's shutdown flag
  (`1400e284x`, decompiled: `if (pump(...) == 0) *(u8*)(DAT_1462bc250 + 0x340) = 1`). Neither
  `GetMessage*` nor `PostQuitMessage` exists in the import table (`w_imports.txt`: `PeekMessageA` and
  `SendMessageA` are the only message APIs imported).
* `SetThreadExecutionState(2)` is called while `(flags & 0x10002) == 0x10002` (maximized + borderless), i.e.
  the display is kept awake only in the fullscreen-ish state.
* Cursor animation runs every pump iteration: `this+0x80` is an array of 16-byte
  `{startTick, duration, HCURSOR}` entries, `this+0x184` the current index, `GetTickCount()` the clock
  (`141d0e17x…141d0e20f`).

---

## 7. The window procedure

### 7.1 Dispatch

`0x141d0ec70` is what `RegisterClassExW` installs:

```
141d0ec70: ...                                     ; if (*(u8*)(DAT_1462d7758+0x50) != 0)
141d0ec8f: CALL 0x141d0e410                        ; -> the real WndProc(hwnd,hwnd,msg,w,l)
141d0ec99: CMP byte ptr [RAX + 0xa8],0x0           ; else: no window?
141d0eca2: CMP qword ptr [RAX + 0x10],RCX          ;       hwnd != main hwnd?
141d0ecc2: CALL qword ptr [0x144ec9a68]            ; CallWindowProcA(prevProc, hwnd, msg, w, l)
141d0ecd1: JMP qword ptr [0x144ec9b48]             ; DefWindowProcW(hwnd, msg, w, l)
```

`+0x50` is initialised to `1` (`141d0c5f3`), so in the shipped game **every** message goes to the real
WndProc `0x141d0e410`. The chaining branch exists for the adopted-window path
(`SetOutputWindow`, `0x141d0d630`).

`0x141d0e410` first hands *every* message to the sink at `+0xe8`, then handles its own subset:

```
141d0e448: MOV RCX,qword ptr [RSI + 0xe8]          ; sink
141d0e454: CMP byte ptr [RSI + 0x189],0x0          ; raw mouse enabled?
141d0e45d: CMP R8D,0x200                           ; and msg == WM_MOUSEMOVE?
141d0e492: CALL qword ptr [RAX + 0x10]             ; sink->vtable[0x10](sink, &hwnd, &msg, &wParam, &lParam)
```
`WM_MOUSEMOVE` is withheld from the sink while raw mouse is enabled — the sink gets the *synthesised*
`WM_MOUSEMOVE` produced from raw deltas instead (§7.3).

### 7.2 Handled messages

The dispatch is two jump tables — `0x141d0e4be` (`msg-5`, 0..0xFA) and `0x141d0e8b2` (`msg-0x200`, 0..0xA3).

| msg | value | case body | behaviour |
|---|---|---|---|
| `WM_SIZE` | `5` | `141d0e61f` | `wParam==0` restored → `141d0e661: MOV word ptr [RSI+0xab],0x0`; `==1` minimized → `141d0e645: MOV word ptr [RSI+0xab],0x1` + `141d0e64e: CALL 0x141d0df60`; `==2` maximized → `141d0e637: MOV word ptr [RSI+0xab],0x100`; then if `(flags&0x80002)==0x80002`: `141d0e67b: BTR ECX,0x13` (clear `0x80000`), `141d0e67f: BTS ECX,0x10` (set `0x10000`), `141d0e6a6: CALL SetWindowLongA(hwnd,GWL_STYLE,style)`, `141d0e6b0: CALL SetFocus(hwnd)`, `141d0e6d4: CALL SetWindowPos(hwnd,0,0,0,0,0,0x67)`; then virtual `+0x18` (`141d0e6e0`) |
| `WM_ACTIVATE` | `6` | `141d0e54e` | `wParam&0xffff != 0` (WA_ACTIVE/WA_CLICKACTIVE) and `(flags&0x80002)==0x80002` → `141d0e57b: MOV EDX,0x9` / `141d0e580: CALL ShowWindow` = **`SW_RESTORE`**; `wParam&0xffff == 0` (WA_INACTIVE) and `(flags&0x10002)==0x10002` → `141d0e5a2: MOV EDX,0x6` / `141d0e5a7: CALL ShowWindow` = **`SW_MINIMIZE`** |
| `WM_SETFOCUS` | `7` | `141d0e5b2` | `MOV byte ptr [RSI+0xaa],0x1` |
| `WM_KILLFOCUS` | `8` | `141d0e5be` | `+0xaa = 0`, then `141d0e5c5: XOR EAX,EAX` / `141d0e5c7: MOV [RSI+0x194],EAX` (button mask cleared) |
| `WM_CLOSE` | `0x10` | `141d0e504` | sink at `+0x128`; `141d0e510: CMP R14,0x3e9757`; `141d0e529: MOV byte ptr [RSI+0xad],0x1` and `return 0`; otherwise `141d0e51c: CALL [sink+0x10]` and `return 1` |
| `WM_ERASEBKGND` | `0x14` | `141d0e5d2` | `CMP byte ptr [RSI+0x51],0` / `141d0e5dc: MOV EAX,1` — return `1` when `+0x51 == 0` |
| `WM_SHOWWINDOW` | `0x18` | `141d0e537` | non-zero `wParam` → `141d0e546: CALL [vtable+0x18]` |
| `WM_SETCURSOR` | `0x20` | `141d0e5e6` | `CMP R15W,0x1` (hit-test `HTCLIENT`); if the cursor array at `+0x80` is non-empty → `141d0e615: MOV EAX,1` |
| `WM_GETMINMAXINFO` | `0x24` | `141d0e6e8` | `MOV [R15+0x18],0x280` / `141d0e6f0: MOV [R15+0x1c],0x1e0` = **640 × 480** |
| `WM_NCCREATE` | `0x81` | `141d0e4d2` | `GetModuleHandleA("user32.dll")` (`0x1451f63a0`), `GetProcAddress(…, "SetThreadCursorCreationScaling")` (`0x1451f6340`) at `141d0e4e9`, then `141d0e4f8: MOV ECX,1` / `141d0e4fd: CALL RAX` |
| `WM_INPUT` | `0xFF` | `141d0e6fd` | raw mouse, §7.3 |
| `WM_SYSCOMMAND` | `0x112` | `141d0e876` | `141d0e876: CMP R14,0xf100` (`SC_KEYMENU`), `141d0e886: SHR RAX,0x10` / `141d0e88c: JG` — when the key in the high word of `lParam` is 0, `141d0e892: XOR EAX,EAX` returns `0` (Alt alone does not open the menu) |
| `WM_MOUSEMOVE` | `0x200` | `141d0e99b` | `141d0e9a2: MOV byte ptr [RSI+0x198],0`; first move → `141d0e9b2: MOV byte ptr [RSI+0x188],1`; unless `+0xa9` → `141d0e9bf: CALL SetFocus(hwnd)`; re-arm `TrackMouseEvent` (`141d0e9ed`, struct `{cbSize=0x18 @141d0e9df, dwFlags=3 @141d0e9e6, hwndTrack}`) and `141d0e9f7: MOV byte ptr [RSI+0x198],1` |
| `WM_LBUTTONDOWN` | `0x201` | `141d0e8d9` | `OR dword ptr [RSI+0x194],0x1`; `141d0e8e4: CALL SetCapture(hwnd)` |
| `WM_LBUTTONUP` | `0x202` | `141d0e8ef` | `AND dword ptr [RSI+0x194],0xfffffffe`; `JNZ` skips; `141d0e8fc: CALL ReleaseCapture()` |
| `WM_RBUTTONDOWN` | `0x204` | `141d0e907` | `OR … ,0x2`; `141d0e912: CALL SetCapture` |
| `WM_RBUTTONUP` | `0x205` | `141d0e91d` | `AND …,0xfffffffd`; `141d0e92a: CALL ReleaseCapture` |
| `WM_MBUTTONDOWN` | `0x207` | `141d0e935` | `OR …,0x10`; `141d0e940: CALL SetCapture` |
| `WM_MBUTTONUP` | `0x208` | `141d0e94b` | `AND …,0xffffffef`; `141d0e958: CALL ReleaseCapture` |
| `WM_XBUTTONDOWN` | `0x20B` | `141d0e963` | `141d0e96a: SHR RAX,0x10` → `OR [RSI+0x194], HIWORD(wParam)`; `141d0e977: CALL SetCapture` |
| `WM_XBUTTONUP` | `0x20C` | `141d0e97f` | `NOT ECX` → `AND [RSI+0x194]`; `141d0e993: CALL ReleaseCapture` |
| `WM_CAPTURECHANGED` | `0x215` | `141d0e5c5` | jumps into the `WM_KILLFOCUS` tail: `MOV [RSI+0x194],0` |
| `WM_MOUSELEAVE` | `0x2A3` | `141d0e8c6` | `MOV byte ptr [RSI+0x198],0` / `MOV byte ptr [RSI+0x188],0` |
| everything else | — | `141d0e9fe` | `if (+0xa8 && hwnd==+0x10 && +0x20) 141d0ea24: CALL CallWindowProcA(prevProc,…)` else `141d0ea38: CALL DefWindowProcW(hwnd,msg,w,l)` |

Note the mixed ANSI/Unicode usage: the class is registered with `RegisterClassExW` but the default proc is
`DefWindowProcW`, while the *hidden* class uses the `A` family throughout. `SetWindowTextA`,
`SetWindowLongPtrA`, `EnumChildWindows` and `PostThreadMessageA` are used by the CEF/UI layer
(`0x14404b650`), not by the window module.

### 7.3 Raw mouse input (`WM_INPUT`)

Registration — `SetRawMouse(bool)` at `0x140ad5e50`:

```
140ad5e6e: CMP byte ptr [RBX + 0x189],DL          ; already in that state?
140ad5e7b: MOV byte ptr [RBX + 0x189],DL          ; win+0x189 = enable
140ad5e81: CALL qword ptr [0x144ec9bb0]           ; GetCursorPos(&pt)
140ad5e90: CALL qword ptr [0x144ec9b28]           ; ScreenToClient(hwnd, &pt)
140ad5ea1: MOV dword ptr [RBX + 0x18c],EAX        ; accumulator x = pt.x
140ad5eae: MOV dword ptr [RBX + 0x190],EAX        ; accumulator y = pt.y
140ad5eb8: CMOVZ ECX,EDX                          ; dwFlags = enable ? 0 : RIDEV_REMOVE(1)
140ad5ec8: MOV dword ptr [RSP + 0x20],0x20001     ; usUsagePage=1, usUsage=2 (HID_USAGE_GENERIC_MOUSE)
140ad5ed0: MOV qword ptr [RSP + 0x28],RAX         ; hwndTarget = *(HWND*)(win+0x10)
140ad5ebf: LEA R8D,[RDX + 0xf]                    ; cbSize = 0x10
140ad5ed5: CALL qword ptr [0x144ec9bd0]           ; RegisterRawInputDevices(&rid, 1, 0x10)
```

`dwFlags = 0` (not `RIDEV_INPUTSINK`), so `WM_INPUT` only arrives while the window has focus — which is
exactly the extra condition the handler checks.

Handling — case `WM_INPUT` at `141d0e6fd`:

```
141d0e6fd: CMP byte ptr [RSI + 0x189],0x0      ; raw mouse enabled
141d0e70a: CMP byte ptr [RSI + 0xaa],0x0       ; window focused
141d0e717: CMP qword ptr [RSI + 0xe8],0x0      ; sink present
141d0e728: MOV dword ptr [RBP + 0x5f],0x30     ; pcbSize = 0x30 (sizeof RAWINPUT for a mouse)
141d0e733: MOV dword ptr [RSP + 0x20],0x18     ; cbSizeHeader = 0x18
141d0e73f: MOV EDX,0x10000003                  ; RID_INPUT
141d0e753: CALL qword ptr [0x144ec9a78]        ; GetRawInputData(lParam, RID_INPUT, &raw, &size, 0x18)
141d0e762: CMP dword ptr [RBP - 0x9],0x0       ; usType != RIM_TYPEMOUSE -> ignore
141d0e76c: MOVZX EAX,word ptr [RBP + 0xf]      ; usFlags
141d0e770: TEST AX,AX / JNZ 141d0e798          ; relative vs absolute
141d0e775: ADD dword ptr [RSI + 0x18c],EAX     ; += lLastX
141d0e781: ADD dword ptr [RSI + 0x190],EAX     ; += lLastY
141d0e798: AND AL,0x3 / CMP AL,0x3             ; MOUSE_MOVE_ABSOLUTE|MOUSE_VIRTUAL_DESKTOP
141d0e7a2: MOV ECX,0x4e                        ; SM_CXVIRTUALSCREEN = 78
141d0e7af: CALL qword ptr [0x144ec9a70]        ; GetSystemMetrics
141d0e7b5: MOV ECX,0x4f                        ; SM_CYVIRTUALSCREEN = 79
141d0e7bc: CALL qword ptr [0x144ec9a70]
141d0e7d0: DIVSS XMM0,dword ptr [0x14550dfd0]  ; / 65535.0
141d0e82d: MOV dword ptr [RBP - 0x21],0x200    ; synth.msg    = WM_MOUSEMOVE
141d0e834: MOV EAX,dword ptr [RSI + 0x194]     ; synth.wParam = button mask
141d0e820: ... MOVZX ECX,AX / SHL RCX,0x10 / OR RCX,RAX   ; lParam = MAKELPARAM(x,y)
141d0e86e: CALL qword ptr [RAX + 0x10]         ; sink->vtable[0x10](sink, &hwnd, &msg, &wParam, &lParam)
```

So the engine converts raw motion into an **absolute client position** and re-emits it
as a synthetic `WM_MOUSEMOVE` with the button mask as `wParam` — the UI layer never sees `WM_INPUT`.
Relative devices *accumulate*, absolute devices *overwrite* with a 65535-based rescale, and nothing is
clamped; the exact instruction sequence is in §19.4.

### 7.4 Cursor confinement

`0x14f932200` (`UpdateClipCursor(bool clip)`):

```
14f93220x: if (win[1] == win[2] && clip) {        ; main hwnd == visible hwnd
14f93221c:     GetClientRect(hwnd,&rc); ClientToScreen(hwnd,&rc.topLeft); ClientToScreen(hwnd,&rc.bottomRight);
14f932245:     ClipCursor(&rc);
           } else ClipCursor(0);
```
Called from `SetupSwapChain` (`141d4655e: CALL 0x141d0e3b0` thunk) with
`clip = ((flags & 0x10002) != 0x10002)`, and released unconditionally by the destructor
(`141d0c844: CALL qword ptr [0x144ec9b08]` with `0`).

### 7.5 Close / destroy

* `WM_CLOSE` → `+0xad = 1` (§7.2); pump returns `0`; app sets its own shutdown flag.
* Destructor `0x141d0c820`:
  ```
  141d0c834: ClipCursor(0)
  141d0c86a: SetWindowLongPtrA(hwnd, GWLP_WNDPROC=-4, …)   (only for adopted windows)
  141d0c889: SendMessageA(hwnd, WM_SETICON=0x80, 0, 0)
  141d0c89f: SendMessageA(hwnd, 0x80, 1)
  141d0c8a9: DestroyIcon(win+0xf)
  141d0c9a2: DestroyWindow(win+0x18)      ; helper window
  141d0c9b5: DestroyWindow(win+0x10)      ; main window
  141d0c9bf: MOV qword ptr [0x1462d7758],RBP   ; RBP = 0
  ```

---

## 8. Keyboard

The WndProc has **no `WM_KEYDOWN`/`WM_KEYUP`/`WM_CHAR` case** — those fall through to `DefWindowProcW`.
Keyboard arrives through the message sink at `+0xe8` and is handled by the input manager:

* `FUN_1423b7850` — `switch (msg) { 8 (WM_KILLFOCUS) → release all; 0x100/0x101/0x104/0x105
  (WM_KEYDOWN/UP, WM_SYSKEYDOWN/UP) → map and dispatch }`.
  ```
  1423b78xx: id = (&DAT_1452fb250)[wParam & 0xff];   ; 256-entry VK -> key-id table (dwords, -1 = unmapped)
  1423b78xx: if (id == -1 || (u8)id == 0) return;    ; only 31 keys are bindable (§19.5)
  1423b78f4: GetAsyncKeyState(VK_SHIFT=0x10)   -> 0x3     ; modifiers
  1423b7911: GetAsyncKeyState(VK_CONTROL=0x11) -> 0xC0
  1423b7931: GetAsyncKeyState(VK_MENU=0x12)    -> 0x300
  1423b7a62: CALL 0x1423b72c0(param_1, isUp, keyId, modifierBits)
  ```
  The index is the **virtual-key code**, not a scan code, and the table maps to an engine key id `1..31`
  (full table in §19.5).
* `GetAsyncKeyState` is used only there (`1423b78f4/911/931`); the other keyboard imports are
  `MapVirtualKeyW` (`1423b7cd0`), `GetKeyNameTextW` (`1423b7cf7`) and `GetKeyboardLayout` (`1423b7e54`),
  all in the same input-manager cluster. `XInputSetState` (`1423b7741`) handles gamepads.
* There is **no DirectInput** (`dinput8.dll` is not imported) and no `SetWindowsHookExA` call site.

---

## 9. DPI

* The embedded manifest (`0x19812369` in the file, resource `RT_MANIFEST`) contains only
  `requestedExecutionLevel level='asInvoker'` and the `Microsoft.Windows.Common-Controls` 6.0 dependency.
  **No `<application>` element, no `dpiAware` / `dpiAwareness` / `gdiScaling`.**
* `SetProcessDpiAwarenessContext`, `SetProcessDpiAwareness` and `SetProcessDPIAware` are **not imported**
  (the 804-entry import table was enumerated) and their names do not appear in the binary (full-file byte
  scan), so they are not resolved dynamically either.
* Consequence: the process runs **DPI-unaware** — Windows virtualises it at the system DPI.
* The only DPI-related work the engine does is for cursors:
  ```
  141d0e4e9: GetProcAddress(GetModuleHandleA("user32.dll"), "SetThreadCursorCreationScaling")
  141d0e50x: if (proc) proc(1);                     ; WM_NCCREATE
  ```
* `cef_enable_highdpi_support` is imported (`EXTERNAL:0x15e`) and is the only other DPI-related entry
  point; it belongs to the embedded Chromium, not to the renderer.

---

## 10. Cursor

`SetCursorForClient(HCURSOR)` — `0x141d0d5a0`:

```
141d0d5ax: if (cursor == 0) { ShowCursor(0); return; }              ; 141d0d600 CALL [0x144ec9c10] with 0
141d0d5ba: GetCursorPos(&pt)
141d0d5c9: ScreenToClient(hwnd,&pt)
141d0d5d8: GetClientRect(hwnd,&rc)
141d0d5e8: if (PtInRect(&rc, pt)) SetCursor(cursor)                 ; 141d0d5f5
141d0d613: ShowCursor(1)
```

So the engine manages the display counter itself: the OS cursor is visible exactly while the pointer is
inside the client rect, and `ShowCursor(0)` when there is no engine cursor at all.

Cursor assets are **data-driven**, not `LoadCursor` resources:

* `0x141d0ccf0` resolves a name to a cursor: it tries `VFS_Open` on `<name>.cur` / `<name>.ani`
  (`0x1451f62c0` = `L".cur"`, `0x1451f62d0` = `L".ani"`), and falls back to a PNG frame sequence
  `"%ls_%04d.png"` (`140052fe0` format) — i.e. animated cursors are built from PNGs.
* Each frame is turned into an `HICON` by `0x141d0ca70`: `CreateDIBSection` (`144ec9100`) →
  `CreateBitmap` mask (`144ec90e8`) → `CreateIconIndirect` (`144ec9ba0`).
* `0x140ad5c90` binds a named cursor to the window (`win+0x80` = frame array, `+0x180` = start tick,
  `+0x184` = index) and calls `SetCursorForClient` immediately; with no cursor it calls `ShowCursor(0)`.
* The message pump advances the animation each iteration (§6).

---

## 11. Swapchain

`rd3d::CDevice3D12::SetupSwapChain` — `0x141d461d0`. Factory object at `[device+0xb0]`; `hWnd` at
`[device+0x208]`; swapchain pointer stored at `[device+0x258]`.

### 11.1 `DXGI_SWAP_CHAIN_DESC1` (`device+0x210`)

```
141d4621f: MOV dword ptr [RBX + 0x210],EAX        ; Width  = device+0x18
141d46228: MOV dword ptr [RBX + 0x214],EAX        ; Height = device+0x1c
141d4622e: MOVSXD RAX,dword ptr [RBX + 0x10]      ; index = *(int*)(device+0x10)
141d46232: LEA RDX,[0x1451f5920]
141d46239: MOV EAX,dword ptr [RDX + RAX*0x4]      ; Format = table[index]
141d4623c: MOV dword ptr [RBX + 0x218],EAX
141d46242: MOV dword ptr [RBX + 0x21c],EDI        ; Stereo = 0
141d46248: MOV R14D,0x1
141d4624e: MOV qword ptr [RBX + 0x220],R14        ; SampleDesc = {1, 0}  -> MSAA off
141d46255: MOV dword ptr [RBX + 0x228],0x20       ; DXGI_USAGE_RENDER_TARGET_OUTPUT
141d4625f: MOV qword ptr [RBX + 0x22c],0x2        ; BufferCount = 2, Scaling = STRETCH (0)
141d4626a: MOV dword ptr [RBX + 0x234],0x4        ; DXGI_SWAP_EFFECT_FLIP_DISCARD
141d46274: MOV dword ptr [RBX + 0x238],0x3        ; DXGI_ALPHA_MODE_IGNORE
141d4627e: MOV dword ptr [RBX + 0x23c],0x2        ; DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH
```

Format table at `0x1451f5920` (dwords, hexdump `00 00 00 00 | 37 00 00 00 | 2d | 14 | 28 | 58 | 1c | 1f`):

| index | value | `DXGI_FORMAT` | | index | value | `DXGI_FORMAT` |
|---|---|---|---|---|---|---|
| 0 | 0 | `UNKNOWN` | | 4 | 40 | `D32_FLOAT` |
| 1 | 55 | `D16_UNORM` | | 5 | 88 | `B8G8R8X8_UNORM` |
| 2 | 45 | `D24_UNORM_S8_UINT` | | 6 | 28 | **`R8G8B8A8_UNORM`** |
| 3 | 20 | `D32_FLOAT_S8X24_UINT` | | 7 | 31 | `R8G8B8A8_SNORM` |

(The table is the engine's `EFormat` enum → `DXGI_FORMAT`, not a swapchain-only list: entries 1–4 are the
depth formats, 5–7 the colour formats. The earlier revision of this document decoded 55/45/20/88 wrongly;
the values above are the enumeration values from `dxgiformat.h`.)

**The index that ships is 6, i.e. `DXGI_FORMAT_R8G8B8A8_UNORM` (28)** — proven, not inferred:

```
141cd0daa: MOV dword ptr [RCX + 0x10],0x6      ; CDevice3D ctor: colour format index = 6
141cd0db1: MOV dword ptr [RCX + 0x14],0x3      ; CDevice3D ctor: depth  format index = 3 (D32_FLOAT_S8X24_UINT)
```

`0x141cd0d80` is the `rd3d::CDevice3D` base constructor (`141cd0d85: LEA RAX,[0x1451ec688]` /
`141cd0d8c: MOV qword ptr [RCX],RAX`, `141cd0e16: MOV qword ptr [0x1462bc5e0],RCX`). It is the **only**
writer of `device+0x10`/`device+0x14` in the image: the only other two `MOV dword ptr [RDX+0x10],EAX`
sites in the device range (`141d222b1`, `141d45d91`) copy adapter/desc fields into a *different* struct
(`[RDX+0x04..0x20]`, source `[RCX+0x23c..]` / `[RCX+0x1cc..]`), not into the device.

So the back buffer is **linear 8-bit RGBA, no sRGB view, no MSAA**: `SampleDesc = {1, 0}`
(`141d4624e`), `FLIP_DISCARD`, 2 buffers. A viewer that uses `B8G8R8A8_UNORM` or an `_SRGB` variant will
produce different pixel values for the same shader output.

### 11.2 `DXGI_SWAP_CHAIN_FULLSCREEN_DESC` (`device+0x240`)

```
141d4628f/92: MOV [RBX+0x240],EAX          ; RefreshRate.Numerator = device+0x20
141d46296: MOV qword ptr [RBX + 0x244],R14 ; RefreshRate.Denominator = 1, Scaling = 0
141d4629d: MOV dword ptr [RBX + 0x24c],EDI ; ScanlineOrdering = UNSPECIFIED
141d462a3: MOV dword ptr [RBX + 0x250],R14D; "Windowed" = 1  (overwritten at 141d46501)
```

### 11.3 Calls

```
141d462b3: CALL 0x141d0dfe0              ; GetWindowPlacement -> win+0x28.. (only if win+0xa8 == 0)
141d462c2: CALL qword ptr [RAX + 0x8]    ; win->vtable[1] = 0x1400ea3b0 -> ID3D12CommandQueue
141d462d7: RDX = [swapchain]; R10 = [RDX + 0x50]
141d462e3: CALL R10                      ; SetFullscreenState(FALSE, NULL)   (only if an old one exists)
141d462ec: CALL qword ptr [RDX + 0x10]   ; Release
141d4631c: CALL qword ptr [RAX + 0x78]   ; IDXGIFactory2::CreateSwapChainForHwnd(
                                         ;    pDevice = the command queue,
                                         ;    hWnd = [device+0x208], &desc1 = [device+0x210],
                                         ;    &fsdesc = [device+0x240], NULL, &swapchain = [device+0x258])
141d464c4: MOV dword ptr [RBX + 0x324],EDI   ; present index = 0
141d464dd: CALL qword ptr [RAX + 0x40]   ; IDXGIFactory::MakeWindowAssociation(hwnd, 7)
141d46501: MOV dword ptr [RBX + 0x250],EDI   ; "Windowed" = (flags & 0x10002) != 0x10002
141d46526: CALL qword ptr [RAX + 0x50]   ; SetFullscreenState(TRUE, NULL)  (see 11.4)
141d46539: CALL 0x141d0e050              ; SetWindowPlacement(restore) if win+0xa8 == 0
141d46548: MOV dword ptr [RBX + 0x260],EAX   ; device+0x260 = win+0x70 (last GWL_STYLE)
141d4655e: CALL 0x141d0e3b0              ; UpdateClipCursor (thunk 14f932200)
```

`MakeWindowAssociation(hwnd, 7)` = `DXGI_MWA_NO_WINDOW_CHANGES | DXGI_MWA_NO_ALT_ENTER |
DXGI_MWA_NO_PRINT_SCREEN` — DXGI must not touch the window, the engine does it itself.

### 11.4 Exclusive fullscreen — the one case

```
141d464e4: MOV RCX,qword ptr [0x1462d7758]
141d464eb: MOV R8D,dword ptr [RCX + 0x6c]
141d464ef: AND R8D,0x10002
141d464f6: CMP R8D,0x10002
141d464fd: SETNZ DIL
141d46501: MOV dword ptr [RBX + 0x250],EDI     ; device+0x250 = (flags & 0x10002) != 0x10002
141d46507: MOV RAX,qword ptr [RCX + 0x18]      ; helper HWND
141d4650b: CMP qword ptr [RCX + 0x8],RAX       ; main HWND != helper HWND ?
141d4650f: JZ 0x141d46530
141d46511: CMP R8D,0x10002
141d46518: JNZ 0x141d46530
141d46520: XOR R8D,R8D
141d46523: MOV EDX,R14D                        ; R14D = 1
141d46526: CALL qword ptr [RAX + 0x50]         ; IDXGISwapChain::SetFullscreenState(TRUE, NULL)
```

So: **exclusive fullscreen is entered only when the window flag word has both `0x10000` and `0x2` set**
(the "maximized + borderless" combination produced by `FUN_14f92e160` mode 1). Every other path is
borderless windowed. `SetFullscreenState(FALSE, NULL)` is always called before the swapchain is released.

### 11.5 `Present` — the call site, and the arguments it passes

The Present wrapper is **`FUN_141d453d0`**, vtable slot **6** (`+0x30`) of the `CDevice3D12` vtable
`0x1451f3b70`. It is the only code that calls the swapchain's `Present` slot, and the swapchain comes
from `device+0x258` (§11.3). (Enumeration: a byte scan of `.text` for `<REX.W> 8B/89/8D <mod=10,rm≠4> 58 02 00 00`
inside the device module `0x141cd0000–0x141d50000` finds 8 functions touching `+0x258` —
`141d37730`, `141d378e0`, `141d445f0`, `141d44d10`, `141d44e30`, `141d44ef0`, `141d453d0`, `141d461d0` —
and only `141d453d0` calls `[swapchain+0x40]`; the others are the two destructors, `Reset`, the
`GetHwnd`/size-change test and `SetupSwapChain`.)

```
141d453d6: MOV EAX,dword ptr [RCX + 0x74]      ; frame counter
141d453db: INC EAX
141d453e0: DIV dword ptr [RCX + 0x70]          ; / device+0x70 — back-buffer count (INFERRED: 2)
141d453e3: MOV dword ptr [RCX + 0x74],EDX      ;   counter = (counter+1) % 2
141d453e6: MOV RCX,qword ptr [RCX + 0x258]     ; swapchain
141d453ed: TEST RCX,RCX
141d453f0: JZ 0x141d4547a                      ;   no swapchain -> return
141d453fc: XOR R8D,R8D                         ; ** PresentFlags = 0 **
141d4541b: MOV RAX,qword ptr [RCX]             ; swapchain vtable
141d4541e: MOV R9,qword ptr [RAX + 0x40]       ; IDXGISwapChain::Present
141d45422: MOV RAX,qword ptr [0x1462bc5e8]     ; graphics-settings singleton
141d45429: MOV EDX,dword ptr [RAX + 0x70]      ; ** SyncInterval = settings+0x70 **
141d4542c: CALL R9                             ; Present(this, SyncInterval, 0)
141d4542f: TEST EAX,EAX
141d45431: JNS 0x141d4543c
141d45439: CALL qword ptr [RAX + 0x38]         ; device->vtable[0x38] on a failed present
```

* **`SyncInterval` (RDX) is read from `[0x1462bc5e8] + 0x70`**, i.e. field `+0x70` of the graphics
  settings object — **not** from the window. It is *not* `DAT_1462d7758 + 0x6c`; that dword is the window
  style flag word of §5, read only for fullscreen/resize decisions (`141d44e9a`, `141d464eb`).
* **`PresentFlags` (R8) is the constant `0`** (`141d453fc`), and nothing rewrites R8 before the call.
* The store that sets `+0x70` from the requested settings is in `FUN_141c35770`
  (`rd3d__CGraphicsSettings__ApplyAndClamp`), which clamps a 13-dword *requested* settings block against
  `UNK_1451e3780` and the adapter caps and then stores `settings+0x70 = min(request[6], 1)`
  (`if (*(int *)(param_2 + 6) < 2) iVar6 = *(int *)(param_2 + 6);` → `*(int *)(lVar3 + 0x70) = iVar6;`).
  So the live value is **0 or 1** — vsync off / on. The settings ctor `FUN_141c34cd0` leaves
  `+0x6c/+0x70/+0x74` at the `0x7fffffff` "unset" sentinel until that apply runs; a change of `+0x70`
  sets bit `0x400` in the change mask at `settings+0x1b0`.
* There is **no frame-latency waitable**: `DXGI_SWAP_CHAIN_DESC1.Flags` is created as `0x2`
  (`141d4627e`, the only store to `device+0x23c`), i.e. `DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH` only —
  **not** `DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT` (`0x4`). Consistently, no 16-byte IID for
  `IDXGISwapChain2`/`IDXGISwapChain3` exists anywhere in the image (raw scan of all 430,808,600 bytes:
  0 hits; positive controls `IDXGIFactory2`, `IDXGIAdapter1`, `ID3D12Device` each 1 hit), so nothing can
  `QueryInterface` for the interface that carries `SetMaximumFrameLatency` / `GetFrameLatencyWaitableObject`.
  Slot arithmetic for the record: on `IDXGISwapChain2` those are `+0xF8` and `+0x108`; `+0xC0`/`+0xD0`
  are `GetRestrictToOutput` / `GetBackgroundColor` of `IDXGISwapChain1`. The base layout is confirmed in
  the binary by `141d44e5f: CALL qword ptr [RAX + 0xa0]` = `IDXGISwapChain1::GetHwnd`.

---

## 12. Resize

Trigger: `rd3d::CDevice3D::Reset` (`0x141cd0f40`) is the base implementation and copies the window's
client size into the device:

```
141cd0f74: MOV byte ptr [RDX + 0x51],0x0         ; allow WM_ERASEBKGND
141cd0f78: MOV EAX,dword ptr [RDX + 0x64]         ; win+0x64 = client width
141cd0f7b: MOV dword ptr [RCX + 0x18],EAX         ; device Width  = that
141cd0f7e: MOV EAX,dword ptr [RDX + 0x68]         ; win+0x68 = client height
141cd0f81: MOV dword ptr [RCX + 0x1c],EAX         ; device Height = that
```
then logs `0x1451ebff8` = `"BackBuffer size {}x{}\n"`.

`rd3d::CDevice3D12::Reset` (`0x141d44ef0`) — **vtable offset `0x20`** (slot 4) of the CDevice3D12 vtable
`0x1451f3b70` (§19.1 corrects the base address used by earlier revisions):

```
141d44f1a: CALL 0x141cd0f40                       ; base Reset -> new W/H; AL = ok
141d44f1f: TEST AL,AL / JZ 0x141d450a4            ;   -> return 0
141d44f27: MOV RCX,qword ptr [RBX + 0x80]         ; device+0x80 (descriptor/allocator object)
141d44f36: CALL qword ptr [RAX + 0x30]            ;   ->vtable[0x30]  release it
141d44f3f: CALL qword ptr [RAX + 0x90]            ; device->vtable[0x90] = 0x141d45b10
                                                  ;   release the 2 frame buffers at device+0x2a8 (stride 0x38)
141d44f48: CALL 0x141d461d0                       ; SetupSwapChain  (full re-create)
141d44f4d: TEST AL,AL / JNZ 0x141d450c3           ;   on failure: log "SetupSwapChain() failed!\n"
           if (device+0x258 == 0)                 ;   log "m_pSwapChain is null!\n" and return 0
141d4521a:   MOVSXD RAX,dword ptr [RBX + 0x10]
141d4521e:   LEA RDX,[0x1451f5920]
141d45225:   MOV EDX,dword ptr [RDX + RAX*0x4]    ; NewFormat = table[device+0x10] = 28
141d4522b:   MOV dword ptr [RSP + 0x28],R15D      ; SwapChainFlags = 0
141d45230:   MOV dword ptr [RSP + 0x20],EDX      ; NewFormat
141d45234:   MOV R9D,dword ptr [RBX + 0x1c]      ; Height
141d45238:   MOV R8D,dword ptr [RBX + 0x18]      ; Width
141d4523c:   MOV EDX,0x2                        ; BufferCount
141d45241:   CALL qword ptr [RAX + 0x68]          ; IDXGISwapChain::ResizeBuffers(2,w,h,fmt,0)
141d45244:   TEST EAX,EAX / JZ 0x141d4538c        ;   on failure: log "ResizeBuffers() failed!\n"
141d45392:   CALL qword ptr [RAX + 0x88]          ; device->vtable[0x88] = 0x141d45900 CreateFrameBuffers
141d453a7:   CALL qword ptr [RAX + 0x28]          ; [device+0x80]->vtable[0x28]
                                                   ; return 1
```

The three failure strings are `0x1451f69d8` = `"SetupSwapChain() failed!\n"`, `0x1451f69f8` =
`"m_pSwapChain is null!\n"`, `0x1451f6ac0` = `"ResizeBuffers() failed!\n"` (read from the image, logged with
`Device3D12.cpp` line numbers `0x1bf` / `0x1c5` / `0x1cd`).

Reset **does not touch the format, the sample count or the buffer count**: it re-reads `device+0x10`
(constant 6, §11.1) and re-runs `SetupSwapChain`, which re-emits `SampleDesc{1,0}` and `BufferCount = 2`.

Because `SetupSwapChain` always releases and re-creates the swapchain, the `ResizeBuffers` call afterwards
re-sizes a swapchain that was just created with the same `w/h` — it is effectively redundant, but it is
what the shipped code does. **`AdjustWindowRectEx` is never called**, so the client size is authoritative
and the window frame is whatever Windows produced at creation.

Frame buffers: `rd3d::CDevice3D12::CreateFrameBuffers` (`0x141d45900`) loops `i = 0..1` and calls
`(**[device + 0x2a8 + i*0x38] + 8)(frameBuffer, i)` at `141d45945: CALL qword ptr [RAX + 0x8]` — i.e. two frame buffers at `device+0x2a8`, stride
`0x38`, matching `BufferCount = 2`.

Who calls `Reset` — **resolved** (§19.1). `0x141d44ef0` still has no direct call site (the only data
reference is its own vtable slot at `0x1451f3b90`), but the dispatch is:

```
rd3d::CRenderEngine::BeginFrame  0x141c40ce0
 141c40d17: CALL 0x141c40930                  ; rd3d::CRenderEngine::TestDevice
   TestDevice: iVar = DAT_1462bc5e0->vtable[0x18]()      ; 141c40952 -> the "is current?" predicate
               if (iVar == 2) { do { Sleep(1000); pump(); } while (!ResetDevice()); }
               if (iVar == 3) { ResetDevice(); }
   FUN_141c40b60 (ResetDevice):
     141c40c37: MOV RCX,qword ptr [0x1462bc5e0]           ; the CDevice3D* singleton
     141c40c41: CALL qword ptr [RAX + 0x20]               ; -> 0x141d44ef0  CDevice3D12::Reset
```

`DAT_1462bc5e0` is the device singleton, written by the base constructor (`141cd0e16`) and cleared by both
destructors (`141cd0e4e`, `141cd0eb7`). The predicate it dispatches at `0x18` is `0x141d44e30`
(§19.1), which returns **1 = current, 2 = no swapchain/window, 3 = stale**, so a resize is exactly
"predicate != 1 → Reset".

---

## 13. Mode switching (windowed ↔ borderless ↔ fullscreen)

`FUN_14f92e160(this, int *size)` where `size[0]=width`, `size[1]=height`, `size[2]=mode`.
Reached through `0x141d0dd30` (`thunk_FUN_14f92e160`) and two indirect jumps
(`14f82d710`, `158bc3fa5`).

| mode | actions |
|---|---|
| **0** — windowed | if minimized/maximized → `ShowWindow(hwnd, 9)` = `SW_RESTORE`; if `!(flags & 0x10000)` → `GetWindowRect` → `+0x88/+0x8c`; clear `0x10000`; `+0x90/+0x94` = requested w/h; `ApplyStyle()` (`14f92e359: CALL 0x141d0e2b0`); `SetWindowPos(hwnd, NULL, +0x88, +0x8c, +0x90, +0x94, 0x24)` (`14f92e38e`) |
| **1** — borderless | same restore; snapshot the window rect; set flags `&= ~4 | 0x10002`; `+0x64/+0x68` = requested w/h; `ApplyStyle`; `SetWindowPos(hwnd, NULL, 0, 0, +0x64, +0x68, 0x24)` |
| **2** — fullscreen-ish | `ShowWindow(hwnd, DAT_1526aa0b4 ^ 0xf594196)`; flags `&= ~2 | 0x10004`; `ApplyStyle`; `SetWindowPos(hwnd, NULL, 0, 0, w, h, 0x24)` |

`0x24` = `SWP_NOZORDER | SWP_FRAMECHANGED` — the classic "style changed, recompute the frame" pair. The
mode-1 `SetWindowPos` flag word is also obfuscated: `DAT_1526aa0b8 ^ 0x5b1a8`.

The obfuscated constants decode as follows (`hex` at the addresses):

| global | raw dword | xor | result |
|---|---|---|---|
| `0x1526aa0b4` | `0x0f59419f` | `0x0f594196` | **`9` = `SW_RESTORE`** |
| `0x1526aa0b8` | `0x0005b18c` | `0x0005b1a8` | **`0x24` = `SWP_NOZORDER|SWP_FRAMECHANGED`** |

Related helpers:

* `0x141d0df60` — leave the maximized state: `flags = flags & ~0x10000 | 0x80000`, `ApplyStyle`,
  `SetWindowPos(hwnd, 0, 0,0,0,0, 0x27)` (`0x27` = `NOSIZE|NOMOVE|NOZORDER|FRAMECHANGED`).
* `0x141d0dfe0` — `GetWindowPlacement(hwnd, &wp)` with `wp.length = 0x2c`, copy
  `flags/showCmd/ptMin/ptMax/rcNormal` to `win+0x28..+0x4c`. Called from `SetupSwapChain`
  (`141d462b3`) before creating the swapchain.
* `0x14f92f8c0` — the inverse: rebuild `WINDOWPLACEMENT` from `win+0x28..` and
  `SetWindowPlacement(hwnd, &wp)` (`14f92f922`). Called after the swapchain exists.

The renderer mode (`0/1/2`) that `COutputWindow::Create` validates is *not* the window mode — it is the
graphics backend, decoded in `0x1400e2b00`:

```
1400e2b4e: LEA R15,[0x145055380]   ; "DX12"  -> mode = 1 (length 4)
1400e2bc6: LEA RDI,[0x14504fec4]   ; "Fusion" -> mode = 2 (length 6)
           else -> mode = 0
           if (FUN_141d07980(settings.adapter) == 0) mode = 0;   ; adapter must be D3D12-capable
```
`FUN_141d07980` (`0x141d07980`) `LoadLibraryA("d3d12.dll")`, enumerates adapters, skips
`DXGI_ADAPTER_FLAG_SOFTWARE` (`141d07a2a` is the `LEA R8,[0x1451f5840]` / `141d07a31: MOV EDX,0xc000`
setup of the probe) and returns `1` only if `D3D12CreateDevice(adapter, 0xc000, IID_ID3D12Device)` succeeds.

---

## 14. Device / swapchain creation order

```
1400e2320  app init
  1400e23a1: CALL 0x1400dce70                       ; zero-init the renderer settings struct
  1400e23ae: CALL 0x1400e2b00                       ; fill it from DAT_1462bc270 (DX12/Fusion/…)
  1400e2467: FUN_1400e2860(app, "Anno 1800", settings.mode, &sizeStruct)
        (0x1400e2860 lines 23-24) FUN_1443d5968(0x1a0) + FUN_141d0c540   ; ctor / "Invisible" window
    (0x1400e2860) CALL [app->vtable+0x30]          ; style flag word
    1400e28d2: FUN_141d0d6b0                       ; COutputWindow::Create (main window)
    1400e2960/1400e2978/1400e298f: CreateIconIndirect + WM_SETICON   ; window icon
  1400e2518: CALL 0x141c43a10                       ; rd3d::CRenderEngine::Create
    141d44780: rd3d::CDevice3D12::Create
      141d44967: rd3d::CDevice3D12::CreateDevice
        141d45eab: CALL [adapter->vtable+0x50]        ; IDXGIAdapter1::GetDesc1(&device+0xc0)
        141d45ecf: CALL qword ptr [0x1462944d0]      ; D3D12CreateDevice(adapter, 0xc000, IID, &dev)
      141d45f0e: CALL qword ptr [R9]                    ; adapter->QueryInterface(IID @ 0x1451f38a8, device+0xb8)
      → rd3d::CDevice3D12::SetupSwapChain (0x141d461d0)
```

Failure of `FUN_141c43a10` prints one of a fixed table of messages and aborts the boot
(`0x1400e2320` lines 95-161: `"Failed to setup the swap chain."`, `"Failed to create the Direct3D device."`,
`"The first display adapter must be the DirectX12 GPU."`, …).

Present failure: `rd3d::CDevice3D__OnPresentFailed` (`0x141cd1130`) writes `"Present failed.\n"`, emits a
crash report / Aftermath dump, then shows a message box
`L"DirectX Error"` / `L"An unexpected DirectX error occurred."` (`141cd128d: CALL 0x1400d42e0` builds
the message box) and terminates (`0x141cd1130` lines 103-105: `FUN_1443d81d4(&0x2a, …)`).

---

## 15. Appendix — the engine's Win32 function-pointer table

The engine does not call the IAT directly for most APIs. A static initialiser in `.debug$P` copies every
IAT slot into an array at `0x144ec9000`:

```
159a3c2a7: MOV RAX,qword ptr [0x159a45570]     ; IAT slot of PeekMessageA
159a3c2ae: MOV qword ptr [0x144ec9af0],RAX     ; -> engine global
```

so `CALL qword ptr [0x144ec9af0]` is `PeekMessageA`. The subset relevant to this document (full map:
804 entries):

| global | API | global | API |
|---|---|---|---|
| `0x144ec9660` | `GetModuleHandleA` | `0x144ec9c50` | `RegisterClassExW` |
| `0x144ec9c78` | `RegisterClassExA` | `0x144ec9c58` | `CreateWindowExW` |
| `0x144ec9c80` | `CreateWindowExA` | `0x144ec9c60` | `ShowWindow` |
| `0x144ec9c68` | `UpdateWindow` | `0x144ec9b90` | `DestroyWindow` |
| `0x144ec9af0` | `PeekMessageA` | `0x144ec9ae8` | `TranslateMessage` |
| `0x144ec9c40` | `DispatchMessageA` | `0x144ec9b48` | `DefWindowProcW` |
| `0x144ec9a68` | `CallWindowProcA` | `0x144ec9a48` | `SetWindowLongA` |
| `0x144ec9c88` | `SetWindowLongPtrA` | `0x144ec9ab8` | `GetWindowLongPtrA` |
| `0x144ec9ae0` | `SetWindowPos` | `0x144ec9a50` | `GetClientRect` |
| `0x144ec9b10` | `GetWindowRect` | `0x144ec9b00` | `GetWindowPlacement` |
| `0x144ec9af8` | `SetWindowPlacement` | `0x144ec9a58` | `GetDesktopWindow` |
| `0x144ec9c70` | `EnumDisplayMonitors` | `0x144ec9a70` | `GetSystemMetrics` |
| `0x144ec9c48` | `LoadCursorA` | `0x144ec9bc0` | `SetCursor` |
| `0x144ec9c10` | `ShowCursor` | `0x144ec9b08` | `ClipCursor` |
| `0x144ec9bb0` | `GetCursorPos` | `0x144ec9b28` | `ScreenToClient` |
| `0x144ec9bb8` | `PtInRect` | `0x144ec9bd0` | `RegisterRawInputDevices` |
| `0x144ec9a78` | `GetRawInputData` | `0x144ec9a88` | `SetCapture` |
| `0x144ec9a80` | `ReleaseCapture` | `0x144ec9c30` | `TrackMouseEvent` |
| `0x144ec9ad0` | `GetAsyncKeyState` | `0x144ec9418` | `GetTickCount` |
| `0x144ec9308` | `SetThreadExecutionState` | `0x144ec90e0` | `GetStockObject` |
| `0x144ec9b80` | `SendMessageA` | `0x144ec9a60` | `SetWindowTextA` |
| `0x144ec9ac8` | `MessageBoxA` | `0x144ec9ac0` | `MessageBoxW` |
| `0x144ec9ba0` | `CreateIconIndirect` | `0x144ec9ba8` | `CreateIconFromResourceEx` |
| `0x144ec97a8` | `GetProcAddress` | `0x144ec93e8` | `LoadLibraryA` |

IAT base is `.impdata` at `0x159a44000` (`PeekMessageA` slot `0x159a45570`, `CreateWindowExW` slot
`0x159a45460`, `ShowWindow` slot `0x159a45638`, …).

---

## 16. What the viewer has to reproduce

1. **Two windows**, not one: a 128×128 hidden `"Invisible"` window (class style `0`, window style `0`,
   `BLACK_BRUSH` background, **no** class cursor and **no** class icon) and the visible `L"Anno 1800"` window.
2. Visible window: `CreateWindowExW(0, L"Anno 1800", L"Anno 1800", style, CW_USEDEFAULT or 0, …, w, h,
   NULL, NULL, hInstance, NULL)` with `CS_DBLCLKS`, `hbrBackground = BLACK_BRUSH`,
   `hCursor = IDC_ARROW`, `ShowWindow(SW_SHOWNORMAL)`, then `SetWindowLongA(GWL_STYLE, ComputeStyle())`.
3. Style: `WS_OVERLAPPEDWINDOW` (`0xCF0000`), minus `WS_THICKFRAME|WS_MAXIMIZEBOX` (`0xCA0000`) when
   resize is disabled, or `WS_POPUP|WS_SYSMENU` (`0x80080000`) for borderless. **No `WS_EX_*`.**
4. `WM_GETMINMAXINFO` → minimum `640×480`.
5. Non-blocking pump: `PeekMessageA(...,PM_REMOVE)` + `TranslateMessage` + `DispatchMessageA`; quit only
   via `WM_CLOSE` → a flag.
6. Swapchain: `FLIP_DISCARD`, `BufferCount=2`, `SCALING_STRETCH`, `ALPHA_MODE_IGNORE`,
   `ALLOW_MODE_SWITCH`, `SampleDesc{1,0}`, **`DXGI_FORMAT_R8G8B8A8_UNORM`** (index 6 of
   `0x1451f5920`; depth `D32_FLOAT_S8X24_UINT`), `MakeWindowAssociation(hwnd, 7)`.
   `Present(swapchain, SyncInterval = settings+0x70 ∈ {0,1}, Flags = 0)` and **no** frame-latency
   waitable — see §11.5.
7. Fullscreen = borderless `SetWindowPos(0,0,w,h, SWP_NOZORDER|SWP_FRAMECHANGED)`; exclusive
   `SetFullscreenState(TRUE)` only in the maximized+borderless state **and** only while the size source is
   not the hidden helper (`win+0x8 != win+0x18`).
8. Resize = re-create the swapchain and `ResizeBuffers(2,w,h,fmt,0)`; never `AdjustWindowRectEx`.
   It is driven per frame by `IsCurrent()` (vtable `0x18`) → `Reset` (vtable `0x20`), not by `WM_SIZE`.
9. DPI-unaware process; do not add a `dpiAware` manifest entry if you want pixel parity.
10. Mouse: register the mouse with `RegisterRawInputDevices` (`dwFlags=0`, target = the window); accumulate
    raw **relative** deltas into an absolute client position, **overwrite** it for absolute devices
    (`v/65535 * SM_C[XY]VIRTUALSCREEN`), never clamp, and synthesise `WM_MOUSEMOVE` with the button mask.
11. Cursor: engine-managed `ShowCursor` counter, `SetCursor` only inside the client rect,
    `ClipCursor` to the client rect when windowed, `ClipCursor(NULL)` otherwise.
12. Keyboard: the 31-key `VK → key id` table at `0x1452fb250` with modifier bits
    (`shift 0x3`, `ctrl 0xC0`, `alt 0x300`); there are no `A`–`Z` / `F1`–`F12` bindings.
13. `WM_ACTIVATE`: minimise the game itself on `WA_INACTIVE` while maximized+borderless, restore on
    activation in the `0x80002` state; `SetThreadExecutionState(2)` only in that state.
14. Quit is the `+0xad` byte set by `WM_CLOSE` (with `wParam == 0x3e9757` bypassing the close listener);
    the pump's return value is the contract, there is no `WM_QUIT`.

---

## 17. UNKNOWN / not established

| question | what was tried / status |
|---|---|
| ~~**Which DXGI format index ships**~~ | **RESOLVED** — `device+0x10 = 6` → `DXGI_FORMAT_R8G8B8A8_UNORM` (28). See §11.1 and §19.2. |
| ~~**Who calls `CDevice3D12::Reset`**~~ | **RESOLVED** — `BeginFrame` → `TestDevice` → `FUN_141c40b60` → `device->vtable[0x20]`. See §12 and §19.1. |
| **The `Present` call site** | **RESOLVED** — `FUN_141d453d0`, `CDevice3D12` vtable `0x1451f3b70` slot 6 (`+0x30`): `141d4541e: MOV R9,[RAX+0x40]` / `141d45429: MOV EDX,[[0x1462bc5e8]+0x70]` / `141d453fc: XOR R8D,R8D` / `141d4542c: CALL R9`. See §11.5. (The earlier "2,501 hits of `CALL [reg+0x40]`" was an unaligned byte scan: `Present` is loaded into R9 first, and `CALL [reg+0x40]` in this image is `IDXGIFactory::MakeWindowAssociation`.) Frame-latency waitable: **NOT FOUND** (§11.5). |
| **Whether `+0x51` is ever set back to 1** | The named corpus contains only the `= 0` write in `CDevice3D::Reset`; the setter, if any, is in an unnamed function. |
| **`DAT_1451f38a8` IID** | The `QueryInterface` in `CreateDevice` stores its result at `device+0xb8`; the GUID was not decoded. `SetupSwapChain` uses `device+0xb0` as the `IDXGIFactory2` (proven by slot `0x78` = `CreateSwapChainForHwnd`). |
| ~~**What `wParam == 0x3e9757` means**~~ | **RESOLVED** — it is the app's own *forced-close* `WM_CLOSE` wParam, sent by `game_init`: `1400df083: LEA EDX,[R9+0x10]` (= `WM_CLOSE`) / `1400df087: MOV R8D,0x3e9757` / `1400df091: CALL SendMessageA(hwnd, WM_CLOSE, 0x3e9757, 0)`. The WndProc (`141d0e510: CMP R14,0x3e9757`) then skips the close listener and sets `+0xad` directly. §19.6. |
| **What the object at `device+0x80` is** | Reset calls `[device+0x80]->vtable[0x30]` before and `->vtable[0x28]` after the swapchain rebuild (`141d44f36` / `141d453a7`); the class is not named in the corpus. |

---

## 18. Reproducing the analysis

```powershell
$env:ANNO_LOCK_WAIT='180'
# the window module
.\tools\annore\ghidra.ps1 --project ghproj_anim decomp 141d0c540 141d0d6b0 141d0e410 141d0e0c0 14f92e160
# the swapchain
.\tools\annore\ghidra.ps1 --project ghproj_anim decomp 141d461d0 141d44ef0 141cd0f40
# the import -> engine-table map
.\tools\annore\ghidra.ps1 --project ghproj_anim hex 159a3c2a7 32
# --- second pass (§19) ---
# the vtable base + Reset slot: the dtor's LEA proves the base
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d445f0 141d44620
# the caller chain: BeginFrame -> TestDevice -> ResetDevice -> [device+0x20]
.\tools\annore\ghidra.ps1 --project ghproj_targets decomp 141c40ce0 141c40930 141c40b60
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141c40c30 141c40c50
# the shipped format: the base ctor writes device+0x10 = 6
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141cd0d80 141cd0e30
.\tools\annore\ghidra.ps1 --project ghproj_targets hex 1451f5920 32
# the size source and the helper sentinel
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 14f931440 14f931510
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d464e0 141d46530
# raw input / keyboard / activate
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d0e760 141d0e880
.\tools\annore\ghidra.ps1 --project ghproj_targets hex 1452fb250 100
.\tools\annore\ghidra.ps1 --project ghproj_targets decomp 1423b7850
.\tools\annore\ghidra.ps1 --project ghproj_targets disasm 141d0e540 141d0e5b0
```

`ghidra.ps1 py-query` was used for the whole-program scans that the single-shot commands cannot express:
the `[reg+0x18]`/`[reg+0x20]` indirect-call census, the reference census on `DAT_1462bc5e0`, and the
`MOV byte ptr [reg+0xa8]` writer scan. Those scripts live in
`%TEMP%\opencode\annore\w2_*.py`.

`ghproj_anim` is a disposable copy and may be opened read-write; `ghproj` is authoritative and must not be
written.

---

## 19. Remaining unknowns resolved

Second pass: corpus grep first (`ghidra.ps1 grep`, ~0.25 s), then one PyGhidra session on `ghproj_targets`
for every remaining question. Everything below is an address plus the instruction that proves it; the two
former gaps (shipped DXGI format, caller of `Reset`) are closed, and three claims in earlier sections turned
out to be wrong and are corrected here.

### 19.1 The CDevice3D12 vtable base is `0x1451f3b70` — `Reset` is offset **0x20**, not 0x28

Earlier revisions walked backwards from the `Reset` function pointer until a non-code word and stopped at
`0x1451f3b68`. That word (`0x14566beb0`, the RTTI locator slot) is not part of the vtable. The vtable
pointer the class actually writes is `0x1451f3b70`:

```
141d44602: LEA RAX,[0x1451f3b70]        ; FUN_141d445f0 = CDevice3D12 destructor
141d44609: MOV qword ptr [RCX],RAX      ; this->vptr = 0x1451f3b70
141d44731: LEA RAX,[0x1451ec688]        ; then the base-class vtable for the base dtor
141d44738: MOV qword ptr [RBX],RAX
```

`0x141d37730` (the real constructor) does the same: `141d37767: MOV qword ptr [RCX],RAX` after
`LEA RAX,[0x1451f3b70]`. The base class `rd3d::CDevice3D` writes `0x1451ec688`
(`141cd0d85` / `141cd0d8c`).

Two independent call sites confirm the shifted numbering:

* `rd3d::CRenderEngine::TestDevice` calls `DAT_1462bc5e0->vtable[0x18]()` and branches on the result being
  **2** or **3** (`141c40930`), which only matches `0x141d44e30` — the "is the device still current?"
  predicate that returns `1`/`2`/`3`.
* `FUN_141c40b60` calls `DAT_1462bc5e0->vtable[0x20]()` (`141c40c41`) and tests the returned bool, which
  only matches `0x141d44ef0` (`Reset`).

| offset | CDevice3D12 (`0x1451f3b70`) | CDevice3D (`0x1451ec688`) |
|---|---|---|
| `0x00` | `0x141d445b0` scalar deleting dtor | `0x141cd0e30` |
| `0x08` | `0x141d44780` `Create` | `0x141cd0ef0` |
| `0x10` | `0x141d44d10` release device objects | `0x14004ee00` guard stub |
| `0x18` | `0x141d44e30` **`IsCurrent()` → 1/2/3** | `0x1443d7da0` stub |
| `0x20` | `0x141d44ef0` **`Reset()`** | `0x141cd0f40` **`Reset()`** |
| `0x28` | `0x14004ee00` guard stub | `0x1443d7da0` stub |
| `0x88` | `0x141d45900` `CreateFrameBuffers` | — |
| `0x90` | `0x141d45b10` release the 2 frame buffers | — |

**Viewer change:** any reimplementation that models the device as a class must dispatch `Reset` at `0x20`
and the size/staleness test at `0x18`. Code written against the old `0x28` numbering calls the CFG stub
`0x14004ee00` and does nothing.

### 19.2 The format that ships is `DXGI_FORMAT_R8G8B8A8_UNORM` (28)

```
141cd0daa: MOV dword ptr [RCX + 0x10],0x6     ; CDevice3D ctor: colour format index
141cd0db1: MOV dword ptr [RCX + 0x14],0x3     ; CDevice3D ctor: depth  format index
```

`0x141cd0d80` is the base constructor (`141cd0d85: LEA RAX,[0x1451ec688]`,
`141cd0e16: MOV qword ptr [0x1462bc5e0],RCX` — it also installs the device singleton). No other writer of
`device+0x10` was found: a scan for `MOV dword ptr [reg+0x10],` over `0x141d1f000–0x141d47000` (both device
classes plus the renderer create path) returns exactly two other sites, and both copy adapter/desc fields
into a *different* struct (`[RDX+0x04..0x20]`, source `[RCX+0x23c..]` / `[RCX+0x1cc..]`), not into the
device.

`(&DAT_1451f5920)[6] = 28` (hexdump of the table in §11.1), and `28 = DXGI_FORMAT_R8G8B8A8_UNORM`.
Consequences, all from the same desc:

* **linear, not `_SRGB`** — there is no `_SRGB` view of the back buffer anywhere;
* **`SampleDesc = {1, 0}`** (`141d4624e`) — the swapchain is never MSAA;
* **depth index 3 = `D32_FLOAT_S8X24_UINT`** (`device+0x14`, `141cd0db1`).

**Viewer change:** create the swapchain with `DXGI_FORMAT_R8G8B8A8_UNORM`, `FLIP_DISCARD`,
`BufferCount = 2`, `SampleDesc{1,0}`, `ALPHA_MODE_IGNORE`, `ALLOW_MODE_SWITCH`. Do **not** "fix" it to
`B8G8R8A8_UNORM` or to an `_SRGB` format: both change the value that reaches the scan-out for identical
shader output, and the depth-stencil default is `D32_FLOAT_S8X24_UINT`, not `D32_FLOAT`.

### 19.3 The `"Invisible"` helper: a 0×0 back buffer guard, and the `win+0x8 == win+0x18` sentinel

`rd3d::COutputWindow::UpdateRenderSize` (`0x14f931440`, vtable slot 3 of `0x1451f5690`):

```
14f93144e: MOV RCX,qword ptr [RCX + 0x10]      ; main HWND
14f931452: CALL GetClientRect                  ; rc
14f931458: MOV EAX,[RSP+0x48] / SUB EAX,[RSP+0x40]   ; w = right-left
14f931460: TEST EAX,EAX / JLE 0x14f931485      ; w <= 0  -> fallback
14f931464: ... h = bottom-top
14f93146e: JLE 0x14f931485                     ; h <= 0  -> fallback
14f931470: MOV RCX,qword ptr [RBX + 0x10]
14f931474: MOV qword ptr [RBX + 0x8],RCX       ; +0x8 = MAIN hwnd  (valid client rect)
14f931478: JMP 0x14f931496
14f931485: MOV RAX,qword ptr [RBX + 0x18]      ; helper HWND
14f931489: MOV RCX,qword ptr [RBX + 0x10]      ; main HWND
14f93148d: MOV qword ptr [RBX + 0x8],RAX       ; +0x8 = HELPER hwnd (degenerate client rect)
14f931491: CMP RAX,RCX / JNZ 0x14f9314d7       ; helper != main -> skip the SetWindowPos
14f931496: LEA RDX,[RSP+0x50] / CALL GetClientRect(main)   ; RCX still the main HWND
14f9314b9: MOV dword ptr [RSP + 0x30],0x14     ; SWP_NOZORDER|SWP_NOACTIVATE
14f9314c5: MOV RCX,qword ptr [RBX + 0x18]      ; helper
14f9314cd: CALL SetWindowPos(helper, 0, 0,0, w, h, 0x14)   ; keep the helper the same size
14f9314d3: MOV RAX,qword ptr [RBX + 0x8]
14f9314df: CALL GetClientRect(<+0x8>)          ; the chosen size source
14f9314ed: MOV dword ptr [RBX + 0x64],EAX      ; +0x64 = client width
14f9314f8: MOV dword ptr [RBX + 0x68],EAX      ; +0x68 = client height
```

So the helper exists for exactly one reason: **a minimized window has a 0×0 client rect**, and the device
must never be asked for a 0×0 back buffer. When the main client rect collapses, `+0x8` (the *size source*)
switches to the helper, which still reports the last good size because it is kept in sync with the main
window while the main window is valid (`14f9314cd`).

`+0x8` is therefore **not** "a copy of the main HWND" — it is "whichever window currently supplies the
client size". That is what makes the sentinel in `SetupSwapChain` meaningful:

```
141d46507: MOV RAX,qword ptr [RCX + 0x18]      ; helper HWND
141d4650b: CMP qword ptr [RCX + 0x8],RAX       ; size source == helper ?
141d4650f: JZ 0x141d46530                      ;   -> there is no real window: skip
141d46511: CMP R8D,0x10002                     ; flags & (0x10000|0x2) == both?
141d46518: JNZ 0x141d46530
141d46526: CALL qword ptr [RAX + 0x50]         ; SetFullscreenState(TRUE, NULL)
```

`+0x8 == +0x18` means "the size we are rendering at came from the dummy", i.e. the game is minimized or
windowless; entering exclusive fullscreen in that state is refused.

**Viewer change:** create the hidden `"Invisible"` window with the same 128×128 / `BLACK_BRUSH` /
style-0 parameters, mirror the main client size into it with
`SetWindowPos(helper, 0, 0,0, w, h, SWP_NOZORDER|SWP_NOACTIVATE)`, use it as the size source when the main
client rect is empty, and gate `SetFullscreenState(TRUE)` on "the size source is not the helper".

### 19.4 Raw input — accumulation vs. overwrite, and no clamping

Registration is §7.3 (`140ad5e50`, `RegisterRawInputDevices`, `dwFlags = 0`, target = `win+0x10`, and the
accumulator seeded from `GetCursorPos` + `ScreenToClient` — `140ad5e81` / `140ad5e90`, stored at
`140ad5ea1` / `140ad5eae`).

`WM_INPUT` (`141d0e6fd`), verified instruction by instruction:

```
141d0e6fd: CMP byte ptr [RSI + 0x189],0x0   ; raw mouse enabled
141d0e70a: CMP byte ptr [RSI + 0xaa],0x0    ; window focused
141d0e717: CMP qword ptr [RSI + 0xe8],0x0   ; sink present
141d0e762: CMP dword ptr [RBP - 0x9],0x0    ; raw.header.dwType != RIM_TYPEMOUSE -> drop
141d0e76c: MOVZX EAX,word ptr [RBP + 0xf]   ; raw.mouse.usFlags
141d0e770: TEST AX,AX / JNZ 0x141d0e798     ; relative vs absolute
141d0e775: MOV EAX,dword ptr [RBP + 0x1b]   ; lLastX
141d0e778: ADD dword ptr [RSI + 0x18c],EAX  ; x += lLastX        (accumulate)
141d0e77e: MOV EAX,dword ptr [RBP + 0x1f]   ; lLastY
141d0e781: ADD dword ptr [RSI + 0x190],EAX  ; y += lLastY
141d0e787: MOV EAX,dword ptr [RSI + 0x190]
141d0e78d: MOV EBX,dword ptr [RSI + 0x18c]
141d0e793: JMP 0x141d0e820
```

and for absolute devices (`usFlags & MOUSE_MOVE_ABSOLUTE|MOUSE_VIRTUAL_DESKTOP == 3`):

```
141d0e7a2: MOV ECX,0x4e / CALL GetSystemMetrics   ; SM_CXVIRTUALSCREEN
141d0e7b5: MOV ECX,0x4f / CALL GetSystemMetrics   ; SM_CYVIRTUALSCREEN
141d0e7d0: DIVSS XMM0,dword ptr [0x14550dfd0]     ; / 65535.0f  (0x477FFF00)
141d0e7db: MULSS XMM0,XMM1                        ; * virtual-screen width
141d0e7df: CALL 0x14499c6a4                       ; roundf
141d0e7f0: MOV dword ptr [RSI + 0x18c],EBX        ; x = scaled      (OVERWRITE)
141d0e81a: MOV dword ptr [RSI + 0x190],EAX        ; y = scaled
```

The synthetic message (the `0x141d0e820`-`0x141d0e86e` block named in the brief):

```
141d0e820: MOVZX ECX,AX / SHL RCX,0x10   ; HIWORD = y
141d0e827: MOVZX EAX,BX / OR RCX,RAX     ; LOWORD = x     -> lParam = MAKELPARAM(x,y)
141d0e82d: MOV dword ptr [RBP - 0x21],0x200        ; msg    = WM_MOUSEMOVE
141d0e834: MOV EAX,dword ptr [RSI + 0x194]         ; wParam = button mask
141d0e83a: MOV qword ptr [RBP - 0x11],RCX          ; lParam
141d0e845: MOV qword ptr [RBP - 0x19],RAX          ; wParam
141d0e849: MOV qword ptr [RBP + 0x27],R12          ; hwnd
141d0e86e: CALL qword ptr [RAX + 0x10]             ; sink->vtable[0x10](sink,&hwnd,&msg,&wParam,&lParam)
```

Two things a reimplementation gets wrong if it only reads "accumulate deltas":

1. **relative input accumulates, absolute input overwrites** (scaled from the 0..65535 desktop range to
   virtual-screen pixels, rounded);
2. **there is no clamping** — the accumulator at `+0x18c`/`+0x190` is written raw, so the synthesised
   position can leave the client rect (and go negative). The cursor-confinement code (§7.4) is what keeps
   the pointer inside, not this path.

**Viewer change:** keep one signed 32-bit x/y accumulator per window; `+= lLastX/lLastY` for relative
devices, `= round(v / 65535 * SM_CX|CYVIRTUALSCREEN)` for absolute ones; re-emit
`WM_MOUSEMOVE` with `wParam = +0x194` and `lParam = MAKELPARAM(x,y)` to the message sink; seed the
accumulator from `GetCursorPos`+`ScreenToClient` when raw input is enabled.

### 19.5 Keyboard: a 256-entry **VK → key-id** table (not scan codes), 31 bindable keys

`FUN_1423b7850` is the input manager's key handler — its address appears as a virtual method in the tables at
`0x1452fb1c0`, `0x145bade48`, `0x145bade70`, `0x145baddec` (`ghidra.ps1 xref 1423b7850`). It consumes exactly
`(msg, wParam)` (`param_3` / `param_4`) and has no `WM_KEY*` counterpart in the WndProc (§7.2).

```
1423b7858: switch (msg) { 8 -> vtable[0x28]  (release all)
                          0x51 -> vtable[0x48] + FUN_1423b7be0
                          0x100/0x101/0x104/0x105 -> continue; default -> return }
1423b78c3: state = (msg == 0x100 || msg == 0x104) ? 0 : 1     ; 0 for *KEYDOWN, 1 for *KEYUP
1423b78xx: uVar1 = (&DAT_1452fb250)[wParam & 0xff]     ; VK -> engine key id
1423b78xx: if (uVar1 == -1 || (u8)uVar1 == 0) return   ; unmapped key
1423b78f4: GetAsyncKeyState(0x10)  ; VK_SHIFT   -> bit pair 0x003
1423b7911: GetAsyncKeyState(0x11)  ; VK_CONTROL -> bit pair 0x0C0
1423b7931: GetAsyncKeyState(0x12)  ; VK_MENU    -> bit pair 0x300
1423b7a62: CALL 0x1423b72c0(param_1, state, keyId, modifierBits)
```

`0x1452fb250` is **256 dwords** (1 KB), `-1` = not bindable, values `1..31`. The index is the *virtual-key
code* (`wParam & 0xff`), not a scan code. Complete contents (hexdump `1452fb250`, 0x100 bytes shown =
first 64 dwords; the rest is all `-1`):

| id | VK | key | | id | VK | key |
|---|---|---|---|---|---|---|
| 1 | `0x08` | `VK_BACK` | | 17 | `0x27` | `VK_RIGHT` |
| 2 | `0x09` | `VK_TAB` | | 18 | `0x28` | `VK_DOWN` |
| 3 | `0x0D` | `VK_RETURN` | | 19 | `0x2C` | `VK_SNAPSHOT` |
| 4 | `0x10` | `VK_SHIFT` | | 20 | `0x2D` | `VK_INSERT` |
| 5 | `0x11` | `VK_CONTROL` | | 21 | `0x2E` | `VK_DELETE` |
| 6 | `0x12` | `VK_MENU` | | 22 | `0x30` | `'0'` |
| 7 | `0x13` | `VK_PAUSE` | | 23 | `0x31` | `'1'` |
| 8 | `0x14` | `VK_CAPITAL` | | 24 | `0x32` | `'2'` |
| 9 | `0x1B` | `VK_ESCAPE` | | 25 | `0x33` | `'3'` |
| 10 | `0x20` | `VK_SPACE` | | 26 | `0x34` | `'4'` |
| 11 | `0x21` | `VK_PRIOR` | | 27 | `0x35` | `'5'` |
| 12 | `0x22` | `VK_NEXT` | | 28 | `0x36` | `'6'` |
| 13 | `0x23` | `VK_END` | | 29 | `0x37` | `'7'` |
| 14 | `0x24` | `VK_HOME` | | 30 | `0x38` | `'8'` |
| 15 | `0x25` | `VK_LEFT` | | 31 | `0x39` | `'9'` |
| 16 | `0x26` | `VK_UP` | | — | everything else | `-1` |

Note what is **absent**: no `A`–`Z`, no `F1`–`F12`, no `VK_OEM_*`, no numpad. The engine's key *bindings*
therefore only ever see those 31 keys; letters reach the game as characters through the sink, not as
bindable actions. Two special cases in the same function:

* `VK_SNAPSHOT` (0x2C) **on key-up** is not dispatched as a normal key: a 0x20-byte event object
  (`vptr = 0x1451f56b8`, `+0x14 = keyId`, `+0x16 = modifierBits`) is built and pushed into the ring buffer
  at `param_1[0xb]` (mask `param_1[0xc]-1`, count `+0xe`), and a bit is set in a 64-bit pressed-set
  (`param_1[(id>>6)+1] |= 1 << (id & 0x3f)`);
* `VK_LWIN`/`VK_RWIN` (`0x5B`/`0x5C`) call `vtable[0x28]` = release-all before dispatching.

**Viewer change:** reproduce the same 31-key table and the same modifier bit encoding
(shift = `0x003`, ctrl = `0x0C0`, alt = `0x300`); do not invent `A`–`Z` bindings. Read the keys from the
message sink (`WM_KEYDOWN/UP`), never from `WM_CHAR`.

### 19.6 `WM_ACTIVATE` self-minimize, `SetThreadExecutionState`, and the quit flag

```
141d0e54e: MOVZX ECX,R14W                 ; wParam & 0xffff
141d0e552: TEST ECX,ECX / JZ 0x141d0e58b   ; WA_INACTIVE -> 0x141d0e58b
141d0e556: SUB ECX,0x1 / JZ 0x141d0e564    ; WA_ACTIVE
141d0e55b: CMP ECX,0x1 / JNZ 0x141d0e9fe   ; WA_CLICKACTIVE -> fall through
141d0e564: MOV EAX,dword ptr [RSI + 0x6c]
141d0e567: AND EAX,0x80002
141d0e56c: CMP EAX,0x80002                 ; "was maximized, restore on activate"
141d0e571: JNZ 0x141d0e9fe
141d0e57b: MOV EDX,0x9                     ; SW_RESTORE
141d0e580: CALL ShowWindow
141d0e58b: MOV EAX,dword ptr [RSI + 0x6c]
141d0e58e: AND EAX,0x10002
141d0e593: CMP EAX,0x10002                 ; maximized + borderless
141d0e598: JNZ 0x141d0e9fe
141d0e5a2: MOV EDX,0x6                     ; SW_MINIMIZE
141d0e5a7: CALL ShowWindow
```

So losing focus while the window is in the maximized+borderless state **minimizes the game itself**
(`SW_MINIMIZE`), and regaining focus in the `0x80002` state restores it (`SW_RESTORE`). This is the engine's
own "alt-tab out of fullscreen" behaviour, not something DXGI does — `MakeWindowAssociation(hwnd, 7)` (§11.3)
explicitly turns DXGI's own handling off.

Related, in the pump: `SetThreadExecutionState(2)` is called only while
`(flags & 0x10002) == 0x10002` (`141d0e227`-`141d0e238`), i.e. the display is kept awake only in the
maximized+borderless state.

Quit is one byte, `win+0xad`:

```
141d0e504: MOV RCX,qword ptr [RSI + 0x128]  ; close listener
141d0e50b: TEST RCX,RCX / JZ 0x141d0e529     ; no listener -> quit
141d0e510: CMP R14,0x3e9757                  ; forced-close wParam
141d0e517: JZ 0x141d0e529                    ;   -> quit anyway
141d0e51c: CALL qword ptr [RAX + 0x10]       ; listener handles it; return 1 (window survives)
141d0e529: MOV byte ptr [RSI + 0xad],0x1     ; quit
141d0e530: XOR EAX,EAX                       ; return 0
```

and the producer of `0x3e9757` is `game_init` itself, on the shutdown path:

```
1400df074: MOV RCX,qword ptr [0x1462d7758]   ; window singleton
1400df080: XOR R9D,R9D
1400df083: LEA EDX,[R9 + 0x10]               ; WM_CLOSE
1400df087: MOV R8D,0x3e9757                  ; wParam
1400df08d: MOV RCX,qword ptr [RCX + 0x10]    ; hwnd
1400df091: CALL qword ptr [0x144ec9b80]      ; SendMessageA(hwnd, WM_CLOSE, 0x3e9757, 0)
```

**Viewer change:** `WM_ACTIVATE` must minimise on `WA_INACTIVE` when maximized+borderless and restore on
activation in the `0x80002` state; `SetThreadExecutionState(ES_DISPLAY_REQUIRED)` only in the
maximized+borderless state; and quit must be a flag set by `WM_CLOSE`, with a magic wParam that bypasses the
close listener for the app's own shutdown.

### 19.7 `+0xa8` is "adopted external window", and the pump's first test is inverted from §6's old wording

```
141d0d679: MOV qword ptr [RBX + 0x8],RDI     ; SetOutputWindow(hwnd)
141d0d67d: MOV qword ptr [RBX + 0x10],RDI
141d0d681: MOV byte ptr [RBX + 0xa8],0x1
141d0d688: CALL qword ptr [RAX + 0x18]       ; vtable slot 3 -> UpdateRenderSize
141d0d68f: LEA R8,[0x141d0ec70]
141d0d69b: CALL SetWindowLongPtrA(hwnd, GWLP_WNDPROC=-4, 0x141d0ec70)
141d0d6a1: MOV qword ptr [RBX + 0x20],RAX    ; save the host's WndProc
```

`+0xa8` is written in exactly one place: a scan for `MOV byte ptr [reg+0xa8],imm` over
`0x1400d0000–0x140100000` and `0x141d00000–0x141d20000` returns two sites, `141d0d681` here and one
unrelated object at `1400fbaf9`. `SetOutputWindow` itself is only reachable through `COutputWindow` vtable
slot 2 (`0x1451f56a0`; `ghidra.ps1 xref 141d0d630` = 2 data references, 0 calls). In the standalone game the flag
stays `0`, so the pump's first branch never fires.

**Viewer change:** model `+0xa8` as "the HWND belongs to a host application, which owns the message loop"
and return `0` from the pump in that case, as the shipped code does. Do not treat it as "we have a window".

### 19.8 Still not established

Unchanged from §17: the `Present` call site, the `+0x51` setter, the `DAT_1451f38a8` IID, and the identity
of the object at `device+0x80`. Additionally, `FUN_1423b7850`'s `msg == 0x51` case (which calls
`vtable[0x48]` and `FUN_1423b7be0`) is not a documented `WM_*` message; its meaning was not established
beyond the call sequence.
