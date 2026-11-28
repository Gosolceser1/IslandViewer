# `rd3d` — sessions, window, present, frame graph

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `Anno1800.exe` (Anno 1800, engine project `Anno7`), image base `0x140000000`
Ghidra: 12.2, PE, `x86:LE:64`, project `ghproj_session/Anno1800`, program `Anno1800.exe`
(272,473 functions / 37.9M instructions — full auto-analysis, no RTTI).

Scope of this file: `rd3d::COutputWindow`, `rd3d::CSessionManager` / `rd3d::CSession`,
`rd3d::CRenderInterface`, `CRenderEngine::ExecutePassList` / `BeginFrame` / `EndFrame`,
render-target allocation + resize, present pacing.

Raw decompilation for every function listed here: `RD3D-SESSION-DECOMPILED.txt`.

All addresses are file/image virtual addresses (no ASLR). `DAT_xxx` are the engine's own
globals; field offsets are **byte offsets** unless written `param_1[i]` (then `i*8`).
Everything below is read from the shipped binary; nothing is from the SDK or guessed.

---

## 1. Objects, sizes, vtables, singletons

| object | size | vtable | ctor / factory | singleton |
|---|---:|---|---|---|
| `rd3d::COutputWindow` | `0x1a0` | `0x1451f5690` | `0x141d0c540` | `DAT_1462d7758` |
| `rd3d::CRenderInterface` | `>= 0x1d4` | `0x1451f1868` | `0x141c434e0` | `DAT_1462d7730`, alias `DAT_1462d6d58` |
| `rd3d::CRenderEngine` (type 0) | `0x410` | `0x1451f5638` | `0x141c376e0` | `DAT_1462d7748` |
| `rd3d::CRenderEngine` (type 1) | `0x410` | `0x1451f3fb8` | `0x141c376e0` | `DAT_1462d7748` |
| `rd3d::CEngineSettings` | `0x1b8` | `0x1451f1968` | `0x141c34cd0` | `DAT_1462bc5e8` |
| `rd3d::CDevice3D` (base) | `>= 0x2e8` | `0x1451ec688` | `0x141cd0d80` | `DAT_1462bc5e0` |
| `rd3d::CDevice3D12` | `0x330` | `0x1451f3b70` (31 slots) | `0x141d44780` (`Create`) | `DAT_1462bc600` |
| `rd3d::CSessionManager` | `0x30` | `0x145207358` | `0x141c3dd70` case 7 | `DAT_1462bc740` |
| `rd3d::CSession` | `0x118` | `0x1451fa4e0` | inlined in `0x141e96c20` | owned by manager vector |
| `rd3d::CFrameBuffer12` | `0x38` × 2 | — | `0x141d60be0` | `device+0x2a8`, `device+0x2e0` |
| present/device aggregator | `0xb8` | *not resolved* | *not resolved* | `DAT_1462bc820` |

Engine layout (proved by `0x141c3f7b0` and `0x141c40ce0`):

```
CRenderEngine
 +0x008  engine type / settings copy start (int)
 +0x0e4  flags (bit 6 tested in EndFrame / 0x141c41f80)
 +0x0e5  flags (bit 1 = "extended.xml")
 +0x0f0  manager[0]  .. +0x22f  manager[39]      (40 × 8, stride 8)
 +0x230  renderer[0] .. +0x2ff  renderer[25]     (26 × 8, stride 8)
 +0x300  qword frame flags (bit0 = "essentials loaded + logged")
 +0x310  qword pipeline flags (0x20000 = released, 0x20040000 = impostor bake)
 +0x318  vector< vector< RenderRecord > >   per-pass renderer callbacks
 +0x330  vector<SessionRenderContext*>      (6 entries created by vtable +0x40)
 +0x348  vector<PassObject*>                (0xf8 each, created by 0x141c41ad0)
 +0x360  vector<int>                        active pass ids
 +0x378  int[4]                             GPU pass handles
 +0x388  current session (CSession*)
 +0x390..0x3bc  screenshot path (wstring) + w/h
 +0x3c0  movie/bink object (MFShutdown)
 +0x3c8  aspect x, +0x3cc aspect y
 +0x3d0..0x3e4  frame-time accumulators
 +0x3e8  frame counter
 +0x3ec  "BeginFrame" counter
 +0x3f0  last frame time (ticks)
 +0x3f8  requested quality level (int, -1 = none)
 +0x408  byte "loading frame"
```

`RenderRecord` (0x20 bytes, produced by `0x141c3d9f0`):

```
+0x00  u8   renderer id (index into CRenderEngine+0x230)
+0x08  fn   callback(arg)
+0x10  arg  opaque argument (pass/render-target object)
+0x18  str  debug name
```

### 1.1 Master function table

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d0c540` | `COutputWindow::COutputWindow` | `0x1400e2860` | alloc `0x1a0`, vtable `0x1451f5690`, hidden `"Invisible"` window |
| `0x141d0c7e0` | `COutputWindow::~COutputWindow` | vtable `+0x00` | frees `0x1a0` |
| `0x1400ea3b0` | `COutputWindow::GetHwnd` | vtable `+0x08`, `0x141d461d0` | `return *(void**)(this+8)` |
| `0x141d0d630` | `COutputWindow::AttachToExistingWindow` | vtable `+0x10` | subclasses the HWND |
| `0x141d0e2f0` | `COutputWindow::OnCreated` (thunk) | vtable `+0x18` | body at `0x14f931440`, re-reads client rect |
| `0x141d0d6b0` | **`COutputWindow::Create`** | `0x1400e2860` | clamp + `CreateWindowExW` |
| `0x141d0e410` | `COutputWindow::WndProc` | `0x141d0ec70` | full message switch |
| `0x141d0ec70` | static WndProc | `SetWindowLongPtr` | forward / `CallWindowProcW` |
| `0x141d0dfe0` | `COutputWindow::StoreWindowPlacement` | `0x141d461d0` | `GetWindowPlacement` → `+0x28..0x4c` |
| `0x141d0c390` | clear/blit helper | `0x141c412f0` | runs only when a movie target exists and no session |
| `0x141d461d0` | **`CDevice3D12::SetupSwapChain`** | `0x141d44ef0` | fills `DESC1` + fullscreen desc |
| `0x141d44ef0` | **`CDevice3D12::Reset`** | device vtable `+0x20` | `ResizeBuffers` + recreate frame buffers |
| `0x141d453d0` | **`CDevice3D12::Present`** | device vtable `+0x30` | `swapchain->Present(settings+0x70, 0)` |
| `0x141cd1120` | `CDevice3D::Present` (base) | base vtable `+0x30` | frame-index modulo |
| `0x141cd1130` | `CDevice3D::OnPresentFailed` | vtable `+0x38`, `0x141d45480` | logs, then aborts |
| `0x141cd0f40` | `CDevice3D::Reset` | vtable `+0x20` | window size → `dev+0x18/+0x1c` |
| `0x141d45900` | `CDevice3D12::CreateFrameBuffers` | device vtable `+0x88` | 2 × `CFrameBuffer12::Create` |
| `0x141d60be0` | `CFrameBuffer12::Create` | `0x141d45900` | RTV/DSV/SRV from swapchain buffer |
| `0x141c434e0` | `CRenderInterface::CRenderInterface` | host boot | vtable `0x1451f1868`, 4-slot device array |
| `0x141c43a10` | **`CRenderInterface::CreateEngine`** | `0x1400e2320` | selects engine vtable 0/1 |
| `0x141c43ef0` | `CRenderInterface::CreateDevice(type)` | `0x1400e1800` | types 1..6 |
| `0x141c44be0` | `CRenderInterface::Tick` | `0x1400e1970` | frame-time averages |
| `0x141c44880` | `CRenderInterface::SetDevice` | `0x1400e1970` | |
| `0x141c54c40` | **`CRenderInterface::EndFrame`** | `0x1400e8640` | flush + engine EndFrame |
| `0x141c56340` | **label withdrawn** — body is TRS→matrix math, no command list | `0x141c54c40` | *not* a submission point; see `docs/anno1800/engine/ENGINE-PRIORITY.md` §0 |
| `0x141c57bc0` | `CRenderInterface::BindPass` | `0x1400e8640` | command-list/pass switch |
| `0x141c57c90` | `CRenderInterface::RenderPass` | `0x1400e8640` | → `0x141c5c930` |
| `0x141c5c930` | `CRenderInterface::RenderSession` | `0x141c57c90` | → `CRenderEngine::BeginFrame` |
| `0x141c63200` | `CRenderInterface::ProcessSessionCreate` | game/engine | → `CSessionManager::CreateSession` |
| `0x141c63400` | `CRenderInterface::ProcessSessionDelete` | game/engine | → `ReleaseSession` |
| `0x141c63620` | `CRenderInterface::ProcessSessionCreateTerrain` | game/engine | creates `CSessionTerrain` |
| `0x141c63880` | `CRenderInterface::ProcessSessionDeleteTerrain` | game/engine | destroys it |
| `0x141c63c20` | `CRenderInterface::ProcessSessionCreateEmptyIsland` | game/engine | island into `CSession+0xa0` |
| `0x141c57270` | `CRenderInterface::DumpUGLUTLeaks` | `0x141c57509` | resource-type enum dump |
| `0x141e96c20` | **`CSessionManager::CreateSession`** | `0x141c63200` | alloc `0x118`, type at `+0x40` |
| `0x141e96f80` | **`CSessionManager::ReleaseSession`** | `0x141e96c20`, `0x141c40500` | unlink + `CSession` dtor |
| `0x141dbd4b0` | `CSession::Init` | `0x141e96c20` | allocates 12 subsystems |
| `0x141dbd990` | `~CSession` | `0x141e96f80` | reverse release |
| `0x141dbf970` | `CSession::DoFinalizeLoading` | load path | binds terrain, resets render lists |
| `0x141dbeb20` | `CSession::LoadIsland` | load path | alloc `0x118` island object |
| `0x141dbdec0` | `CSession::ProcessResource` | streaming | |
| `0x141c40ce0` | **`CRenderEngine::BeginFrame`** | `0x141c5c930`, `0x141c612b0` | per-frame reset + broadcast |
| `0x141c412f0` | **`CRenderEngine::EndFrame`** | `0x141c54c40` | executes graph, presents, timing |
| `0x141c42170` | **`CRenderEngine::ExecutePassList`** | engine vtable `+0x10`, `0x141c41f80` | pass → Execute → renderer callbacks |
| `0x141c41f80` | graph entry | `0x141c412f0` | `ExecutePassList` + extra passes |
| `0x141c423d0` | execute one pass | `0x141c41f80` | same body as `ExecutePassList` |
| `0x141c42b00` | reset pass RT lists | `0x141c412f0` | before execution |
| `0x141c41ad0` | create pass object | `0x141c37c30` (×2) | 0xf8-byte objects by pass id |
| `0x141c389b0` | **`CRenderEngine::RegisterPasses`** | `0x141c3f7b0` | builds the frame graph |
| `0x141c3d9f0` | append `RenderRecord` | `0x141c389b0` | `engine+0x318[passId]` |
| `0x141c3f7b0` | **`CRenderEngine::Create`** | `0x141c43a10` | managers/renderers/sessions |
| `0x141c40500` | `CRenderEngine::Release` | `0x141c3f7b0`, `0x141c44f20` | teardown |
| `0x141c40930` | `CRenderEngine::TestDevice` | `0x141c40ce0` | retry with `Sleep(1000)` |
| `0x141c40b60` | `CRenderEngine::EssentialsLoaded` | `0x141c40930` | manager/renderer sweep |
| `0x141c42600` | `CRenderEngine::ApplyFrameParams` | `0x1400e8640`, `0x141c3f7b0` | vsync/quality/dirty flags |
| `0x141c37c30` | renderer table setup | `0x141c3f7b0` | |
| `0x141e53000` | aggregator dtor body | `0x141e52fc0` | clears `DAT_1462bc820` |

---

## 2. `rd3d::COutputWindow`

`DAT_1462d7758` is the window singleton; it is allocated by the host object at boot
(`0x1400e2860`: `FUN_1443d5968(0x1a0)` → `0x141d0c540`) and stored into the host at `+0x48`.

### 2.1 Methods

| address | method | called from | notes |
|---|---|---|---|
| `0x141d0c540` | `COutputWindow::COutputWindow` | `0x1400e2860` | registers class `"Invisible"`, creates a hidden 128×128 window, reads desktop size, sets `DAT_1462d7758` |
| `0x141d0c7e0` | `~COutputWindow` (vtable `+0x00`) | — | calls `0x141d0c820`, frees `0x1a0` |
| `0x1400ea3b0` | `GetHwnd` (vtable `+0x08`) | `0x141d461d0` | `return *(void**)(this+8)` |
| `0x141d0d630` | `AttachToExistingWindow(HWND)` (vtable `+0x10`) | — | sets `+0x08/+0x10 = hwnd`, subclasses (`SetWindowLongPtr(hwnd, GWL_WNDPROC, 0x141d0ec70)`), calls vtable `+0x18` |
| `0x141d0e2f0` | `OnCreated` thunk (vtable `+0x18`) → `0x14f931440` | `0x141d0d6b0`, `0x141d0d630`, wndproc | re-reads the client rect; if empty falls back to the helper window, syncs the helper window size with `SetWindowPos`, then stores `+0x64/+0x68` |
| `0x141d0d6b0` | **`COutputWindow::Create`** | `0x1400e2860` | window class + style + client-size clamp |
| `0x141d0e410` | `COutputWindow::WndProc` | `0x141d0ec70` | full message switch (see 2.4) |
| `0x141d0ec70` | static WndProc | `SetWindowLongPtr` in ctor / `0x141d0d630` | forwards to `0x141d0e410` or `CallWindowProc` |
| `0x141d0dfe0` | `StoreWindowPlacement` | `0x141d461d0` | `GetWindowPlacement(hwnd,&wp)` (cbSize `0x2c`), copies `rcNormalPosition` to `+0x28..+0x4c` |

### 2.2 `Create` — verbatim body (log noise trimmed)

`0x141d0d6b0(this, const wchar_t* name, uint flags, int mode, const RECT* desired)`

```c
  *(uint *)((longlong)this + 0x6c) = flags;
  if (((mode != 0) && (mode != 1)) && (mode != 2)) return 0;   /* only 3 modes accepted */
  *(uint *)((longlong)this + 0x6c) = flags | 0x20000;
  *(u64 *)((longlong)this + 0x80) = 0;
  ... log: OutputWindow.cpp:0x33e  "rd3d::COutputWindow::Create" (level 5) ...
  ... log: "Display 0: {} x {} resolution", this+0x5c, this+0x60 ...
  /* clamp requested client size (requested w/h live at desired+0x10 / desired+0x14) */
  puVar10 = (uint *)((longlong)this + 0x5c);
  if (*(uint *)((longlong)this + 0x5c) < *(uint *)(desired + 0x10)) puVar10 = (uint *)(desired + 0x10);
  *(uint *)((longlong)this + 0x64) = *puVar10;            /* width  */
  puVar10 = (uint *)(this + 0xc);
  if (*(uint *)(this + 0xc) < *(uint *)(desired + 0x14)) puVar10 = (uint *)(desired + 0x14);
  *(uint *)(this + 0xd) = *puVar10;                       /* height (this+0x68) */
  ... log: "Clamped resolution: {} x {}", this+0x64, this+0x68 ...
  *(uint *)(this + 0x12) = *(uint *)((longlong)this + 0x64);  /* this+0x90 = w */
  *(int  *)((longlong)this + 0x94) = (int)this[0xd];          /* this+0x94 = h */

  /* fullscreen handling around window creation */
  uVar2 = *(uint *)((longlong)this + 0x6c);
  if ((uVar2 & 2) != 0)  *(uint *)((longlong)this + 0x6c) = ~(uVar2 & 1) & uVar2;  /* clear WS_VISIBLE-ish */

  /* class/title come from the caller's wide string (converted at 0x140057310) */
  uVar12 = 0x80000000;                       /* CW_USEDEFAULT */
  if ((flags >> 0x10 & 1) != 0) uVar12 = 0;  /* flag 0x10000 -> explicit 0,0 */
  uVar4 = 0;
  if (this[2] != 0) uVar4 = GetWindowLongPtrW(this[2], -16);   /* GWL_EXSTYLE of the helper window */
  uVar4 &= 0x7f30ffff;
  if ((flags & 0x10008) == 0) {
      uVar15 = uVar4 | 0xcf0000;                 /* WS_OVERLAPPEDWINDOW            */
      if ((flags & 1) == 0) uVar15 = uVar4 | 0xca0000;  /* same, without WS_THICKFRAME */
  } else {
      uVar15 = uVar4 | 0x80080000;               /* WS_POPUP | WS_VISIBLE (borderless) */
  }
  lVar8 = CreateWindowExW(0, className, windowName, uVar15, uVar12, uVar12,
                          width, height, 0, 0, hInstance, 0);
  this[2] = lVar8;                               /* +0x10 = hwnd */
  if (lVar8 != 0) {
      style = thunk_FUN_14f930d60(this);          /* windowed style bits */
      this[0xe] = style;                          /* +0x70 */
      SetWindowLongPtrW(this[2], -16 /*GWL_STYLE*/, style);
  }
  this[1] = hwnd;                                /* +0x08 */
  ShowWindow(hwnd, 1 /*SW_SHOWNORMAL*/);
  UpdateWindow(hwnd);
  GetClientRect(hwnd, &rc);                      /* DAT_144ec9a50 */
  *(int *)((longlong)this + 0x64) = rc.right - rc.left;
  *(int *)(this + 0xd)         = rc.bottom - rc.top;
  GetWindowRect(hwnd, &wr);                      /* DAT_144ec9b10 */
  *(uint *)(this + 0x11) = wr.left;              /* +0x88 */
  *(uint *)((longlong)this + 0x8c) = wr.top;     /* +0x8c */
  (**(code **)(*this + 0x18))(this);             /* OnCreated */
  if (*(char *)(this + 0x33) == '\0') {          /* +0x198: DPI/window-mode applied? */
      struct { DWORD a = 0x18, b = 3; HWND hwnd; } s = { 0x18, 3, this[2] };
      if (DAT_144ec9c30(&s) != 0) *(char *)(this + 0x33) = 1;   /* see NOT FOUND */
  }
  if ((*(uint *)((longlong)this + 0x6c) & 2) != 0)
      *(uint *)((longlong)this + 0x6c) |= uVar2 & 1;            /* restore */
  return 1;
```

Facts, not guesses:

* The class name **and** the window title are the same caller-supplied wide string
  (`0x140057310` copies `param_2` into the local `std::wstring`). There is no hard-coded
  product title in this function.
* `CreateWindowExW` is called with `dwExStyle = 0`; the style word is computed from the
  flags as above.
* Requested size is clamped with `min(display, requested)`; the clamp is logged as
  `"Clamped resolution: {} x {}"` (literal at `0x1451f6360`).
* Display size is logged first as `"Display 0: {} x {} resolution"` (`0x1451f62a0`).
* `mode` is only validated (`0/1/2`), not stored by this function.
* After creation the client rect is read back and becomes the authoritative size
  (`+0x64/+0x68`), which the device later consumes.

`OnCreated` (`0x14f931440`, reached through the vtable `+0x18` thunk `0x141d0e2f0`) re-reads
`GetClientRect(this+0x10)`; if the client area is empty it falls back to the helper window
(`this+0x08 = this+0x18`), calls `SetWindowPos(helper, 0, 0, 0, w, h, 0x14
= SWP_NOZORDER|SWP_NOACTIVATE)`, then stores the final client size into `+0x64/+0x68`.

### 2.3 Constructor (`0x141d0c540`)

```c
  *this = &PTR_FUN_1451f5690;                     /* vtable 0x1451f5690 */
  this[1..9] = 0;  this[0x1d] = 0; this[0x25] = 0; this[0x2d] = 0;
  /* three embedded std::list sentinels at +0xb0, +0xf0, +0x130 */
  DAT_1462d7758 = this;
  *(u16 *)(this + 10) = 0x101;
  ... zero +0x54, +0x5c, +0x64, +0x6c, +0x78..+0xa8, +0x18c, +0x194, +0x198 ...
  hdesk = GetDesktopWindow();
  GetClientRect(hdesk, &rc);
  this->+0x5c = rc.right - rc.left;               /* screen width  */
  this->+0x60 = rc.bottom - rc.top;               /* screen height */
  if (EnumDisplayMonitors(0, 0, &LAB_141d0ecf0, &mon) != 0) { w = mon.right-mon.left; h = mon.bottom-mon.top; }
  this->+0x54 = w;  this->+0x58 = h;              /* monitor size */
  /* register class "Invisible" */
  WNDCLASSEX wc = { .cbSize=0x50, .lpfnWndProc=&DAT_141d0ece0, .hInstance=GetModuleHandle(0),
                    .hIcon=LoadIconW(0, IDI_APPLICATION /*0x7f00*/),
                    .hCursor=LoadCursorW(0, MAKEINTRESOURCE(4)),
                    .lpszClassName=L"Invisible" };
  RegisterClassExW(&wc);
  this[3] = CreateWindowExW(0, L"Invisible", L"Invisible", 0, 0,0, 0x80,0x80, 0,0, hInst, 0);
```

The hidden `"Invisible"` window at `+0x18` is the device-less window the engine can use before
the real output window exists. `Create` makes the real window from the caller's class name.

### 2.4 Window procedure (`0x141d0e410`) — resize and mode handling

`WndProc(hwnd, msg, wParam, lParam)`; if `this+0xe8` (an event sink) is non-null every message is
first forwarded to `sink->vtable[+0x10](sink, hwnd, msg, wParam, lParam)`.

| msg | value | action |
|---|---:|---|
| `WM_SIZE` | `0x0005` | stores `SIZE_*` in `+0xab`; if `flags & 0x80002 == 0x80002` and wParam is `SIZE_RESTORED`/`SIZE_MAXIMIZED`, switches to windowed: `flags = flags & ~0x80000 \| 0x10000`, re-applies style `+0x70`, `SetWindowPos(hwnd,0,0,0,0,0, SWP_NOSIZE\|SWP_NOMOVE\|SWP_NOZORDER\|SWP_FRAMECHANGED\|SWP_NOACTIVATE)` (`0x67`), then `OnCreated` |
| `WM_ACTIVATE` | `0x0006` | fullscreen minimise/restore handling (`ShowWindow(hwnd,6)` / `ShowWindow(hwnd,9)`) |
| `WM_SETFOCUS` / `WM_KILLFOCUS` | `0x0007` / `0x0008` | `+0xaa` flag |
| `WM_CLOSE` | `0x0010` | close/quit hook at `+0x128` |
| `WM_ERASEBKGND` | `0x0014` | swallowed when `+0x51` set |
| `WM_SHOWWINDOW` | `0x0018` | `OnCreated` |
| `WM_SETCURSOR` | `0x0020` | returns 1 while cursor list non-empty |
| `WM_GETMINMAXINFO` | `0x0024` | **minimum track size 640×480** (`0x280`,`0x1e0`) |
| `WM_MOUSEMOVE` | `0x0200` | first-move init: flag `+0x188`, `ClipCursor`-class call (`DAT_144ec9c90`) and the `{0x18,3,hwnd}` call |
| custom | `0x00ff` | accumulates window/monitor coordinates into `+0x18c/+0x194` and forwards them to the event sink |
| mouse msgs | `0x201/0x202/0x204/0x205/0x207/0x208/0x20b/0x20c` | cursor-visibility reference count at `+0x194` (`ShowCursor`) |
| `WM_CAPTURECHANGED` / `WM_MOUSELEAVE` | `0x0215` / `0x02a3` | resets the cursor-visibility counter / mouse-leave flag |
| default | — | `DefWindowProcW` (no window yet) or `CallWindowProcW(this[4], ...)` |

**There is no `WM_SIZE` → device-reset path.** Resize is *polled*: every frame
`CDevice3D::Reset` (`0x141cd0f40`) copies `window+0x64` / `window+0x68` into
`device+0x18` / `device+0x1c`, and `CDevice3D12::Reset` (`0x141d44ef0`) calls
`ResizeBuffers` with those values (see §8).

### 2.5 Fields proved by use

| offset | type | meaning |
|---:|---|---|
| `+0x00` | vptr | `0x1451f5690` |
| `+0x08` | `HWND` | current window (`this[1]`) |
| `+0x10` | `HWND` | window used for subclassing / `GWL_EXSTYLE` source (`this[2]`) |
| `+0x18` | `HWND` | hidden `"Invisible"` helper window |
| `+0x20` | `WNDPROC` | previous proc for `CallWindowProcW` |
| `+0x28..+0x4c` | `WINDOWPLACEMENT.rcNormalPosition` | restore rect (`0x141d0dfe0`) |
| `+0x50` | `u8` | custom-proc installed (wndproc switch) |
| `+0x51` | `u8` | swallow `WM_ERASEBKGND` |
| `+0x54/+0x58` | `int` | monitor width/height |
| `+0x5c/+0x60` | `int` | display (desktop) width/height |
| `+0x64/+0x68` | `int` | client width/height (authoritative, read by device) |
| `+0x6c` | `u32` | window flags (see below) |
| `+0x70` | `u32` | windowed style (`GWL_STYLE`) |
| `+0x78` | `HICON` | icon sent with `WM_SETICON` |
| `+0x88/+0x8c` | `int` | window rect left/top |
| `+0x90/+0x94` | `int` | width/height copy |
| `+0x150/+0x158` | ptr | two `0xb0`-byte objects (`0x141c367e0`) |
| `+0x18c/+0x194` | `u32` | mouse/window coordinate accumulators + cursor-visibility flags |
| `+0x198` | `u8` | `{0x18,3,hwnd}` applied |

Flag bits proved by the code: `0x1` resizable frame, `0x2` fullscreen-ish,
`0x10000` explicit position, `0x10008` borderless/popup, `0x20000` set by `Create` itself,
`0x80002` "exclusive fullscreen" test, `0x10002` "exclusive fullscreen" test in the device.

---

## 3. Swapchain — every field the engine sets

`rd3d::CDevice3D12::SetupSwapChain` = `0x141d461d0` — a helper, not a vtable slot; it is
called from `CDevice3D12::Reset` (`0x141d44ef0`, device vtable slot 4) and from the engine's
device-create path.

```c
  /* DXGI_SWAP_CHAIN_DESC1 at device+0x210, DXGI_SWAP_CHAIN_FULLSCREEN_DESC at device+0x240 */
  *(u32 *)(dev + 0x210) = *(u32 *)(dev + 0x18);        /* Width  <- window+0x64 */
  *(u32 *)(dev + 0x214) = *(u32 *)(dev + 0x1c);        /* Height <- window+0x68 */
  *(u32 *)(dev + 0x218) = (&DAT_1451f5920)[*(int *)(dev + 0x10)];  /* Format table */
  *(u32 *)(dev + 0x21c) = 0;                           /* Stereo = FALSE */
  *(u64 *)(dev + 0x220) = 1;                           /* SampleDesc = {1,0} */
  *(u32 *)(dev + 0x228) = 0x20;                        /* BufferUsage = RENDER_TARGET_OUTPUT */
  *(u64 *)(dev + 0x22c) = 2;                           /* BufferCount = 2, Scaling = 0 (STRETCH) */
  *(u32 *)(dev + 0x234) = 4;                           /* SwapEffect = FLIP_DISCARD */
  *(u32 *)(dev + 0x238) = 3;                           /* AlphaMode  = IGNORE */
  *(u32 *)(dev + 0x23c) = 2;                           /* Flags      = ALLOW_MODE_SWITCH */
  *(u32 *)(dev + 0x240) = *(u32 *)(dev + 0x20);        /* RefreshRate.Numerator */
  *(u64 *)(dev + 0x244) = 1;                           /* Denominator = 1, Scaling = 0 */
  *(u32 *)(dev + 0x24c) = 0;                           /* ScanlineOrdering = UNSPECIFIED */
  *(u32 *)(dev + 0x250) = 1;                           /* (device field) windowed = true */

  if (window not created) COutputWindow::StoreWindowPlacement();   /* 0x141d0dfe0 */
  HWND hwnd = COutputWindow::GetHwnd();                            /* vtable +0x08 */
  release old swapchain (device+0x258): vtable +0x50, +0x10, store 0
  hr = factory->CreateSwapChainForHwnd(dev+0x208 /*D3D12 device*/, hwnd,
                                       &desc1 /*+0x210*/, &fullscreen /*+0x240*/,
                                       0, &swapchain /*+0x258*/);
  if (FAILED) log "rd3d::CDevice3D12::SetupSwapChain" (Device3D12.cpp:0x3ad), return 0;
  *(u32 *)(dev + 0x324) = 0;
  factory->MakeWindowAssociation(hwnd, 7 /* NO_WINDOW_CHANGES|NO_ALT_ENTER|NO_PRINT_SCREEN */);
  exclusive = ((window->flags & 0x10002) == 0x10002);
  *(u32 *)(dev + 0x250) = !exclusive;                  /* windowed flag */
  if (window->hwnd != window->helper && exclusive)
      swapchain->SetFullscreenState(TRUE, 0);          /* vtable +0x50 */
  COutputWindow::SetFullscreen(exclusive);             /* 0x14f932200 */
```

Exact descriptor values:

| `DXGI_SWAP_CHAIN_DESC1` field | offset | value | meaning |
|---|---:|---:|---|
| `Width` | `+0x00` | `window+0x64` | client width |
| `Height` | `+0x04` | `window+0x68` | client height |
| `Format` | `+0x08` | `formatTable[dev+0x10]` | see table below |
| `Stereo` | `+0x0c` | `0` | false |
| `SampleDesc.Count` | `+0x10` | `1` | no MSAA on the back buffer |
| `SampleDesc.Quality` | `+0x14` | `0` | |
| `BufferUsage` | `+0x18` | `0x20` | `DXGI_USAGE_RENDER_TARGET_OUTPUT` |
| `BufferCount` | `+0x1c` | `2` | double buffered |
| `Scaling` | `+0x20` | `0` | `DXGI_SCALING_STRETCH` |
| `SwapEffect` | `+0x24` | `4` | `DXGI_SWAP_EFFECT_FLIP_DISCARD` |
| `AlphaMode` | `+0x28` | `3` | `DXGI_ALPHA_MODE_IGNORE` |
| `Flags` | `+0x2c` | `2` | `DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH` |

| `DXGI_SWAP_CHAIN_FULLSCREEN_DESC` | offset | value |
|---|---:|---|
| `RefreshRate.Numerator` | `+0x00` | `device+0x20` (from engine settings) |
| `RefreshRate.Denominator` | `+0x04` | `1` |
| `Scaling` | `+0x08` | `0` (`UNSPECIFIED`) |
| `ScanlineOrdering` | `+0x0c` | `0` (`UNSPECIFIED`) |

Format table `0x1451f5920` (12 entries, indexed by `device+0x10` / `device+0x14`):

```
[0] 0  = DXGI_FORMAT_UNKNOWN
[1] 55 = R16_FLOAT
[2] 45 = D24_UNORM_S8_UINT
[3] 20 = D32_FLOAT_S8X24_UINT
[4] 40 = D32_FLOAT
[5] 88 = B8G8R8X8_UNORM
[6] 28 = R8G8B8A8_UNORM
[7] 31 = R8G8B8A8_SNORM
[8] 29 = R8G8B8A8_UNORM_SRGB
[9] 87 = B8G8R8A8_UNORM
[10] 65 = A8_UNORM
[11] 61 = R8_UNORM
```

Swapchain-related device fields:

| offset | meaning |
|---:|---|
| `+0x10` | back-buffer format index (into `0x1451f5920`) |
| `+0x14` | depth format index (0 = no depth buffer) |
| `+0x18` | width (copied from `window+0x64` by `CDevice3D::Reset`) |
| `+0x1c` | height (copied from `window+0x68`) |
| `+0x20` | refresh-rate numerator |
| `+0x208` | `ID3D12Device*` |
| `+0x210` | `DXGI_SWAP_CHAIN_DESC1` |
| `+0x240` | `DXGI_SWAP_CHAIN_FULLSCREEN_DESC` |
| `+0x250` | windowed flag |
| `+0x258` | `IDXGISwapChain1*` |
| `+0x260` | windowed style copy |
| `+0x2a8` | `CFrameBuffer12[0]` (0x38) |
| `+0x2e0` | `CFrameBuffer12[1]` (0x38) |
| `+0x324` | present flag toggled every present |
| `+0x328` | present flag toggled every present |

---

## 4. `rd3d::CRenderInterface`

### 4.1 Object and vtable

Ctor `0x141c434e0`: `*this = &PTR_FUN_1451f1868`, sets `DAT_1462d7730 = this`, allocates the
4-entry device array at `+0x08` (stride `0x18`, ctor `0x140082590`), the vector at `+0x68`, the
two 0x2000-byte arrays at `+0x178`/`+0x198`, and a `CRenderInterface` note lock.

The vtable at `0x1451f1868` has only 4 code slots; everything else the interface exposes is a
**non-virtual** method called directly:

```
[0] 0x00 -> 0x141c438a0   scalar deleting destructor
[1] 0x08 -> 0x1400783c0   (AK stub)
[2] 0x10 -> 0x140078520   (AK stub)
[3] 0x18 -> 0x141c44f20   shutdown/release
```

### 4.2 Methods found

| address | method | evidence |
|---|---|---|
| `0x141c434e0` | `CRenderInterface::CRenderInterface` | writes `"CRenderInterface"` (`0x1451e5438`) |
| `0x141c43a10` | **`CreateEngine`** | `0x1400e2320` call |
| `0x141c43ba0` | `Reset/PreCreate` (called first by `CreateEngine`) | 0x141c43a10 |
| `0x141c43ef0` | `CreateDevice(type, flags, out)` — types 1..6 | `0x1400e1800` |
| `0x141c44be0` | `Tick` — frame-time / rolling-average update (`+0x1d3 = 1`) | `0x1400e1970` |
| `0x141c44880` | `SetDevice(type)` | `0x1400e1970` |
| `0x141c44f20` | `Shutdown` | vtable `+0x18` |
| `0x141c54a60` | `RegisterSession(type, session, 0xc, 0)` | `0x141c63200` |
| `0x141c54b30` | `GetSessionResource(idx, kind, ...)` | `0x141c57270`, `0x141c612b0` |
| `0x141c54c40` | **`EndFrame`** | `0x1400e8640`, `0x141c612b0` |
| `0x141c56340` | (unidentified; **not** `FlushCommandLists`) | `0x141c54c40` |
| `0x141c57270` | `DumpUGLUTLeaks(filter)` | `0x141c57509` |
| `0x141c57bc0` | `SetPassProfile(id)` | `0x1400e8640` |
| `0x141c57c90` | `RenderPass(id, a, b)` | `0x1400e8640` |
| `0x141c5c930` | `RenderSession(pass, id)` → `BeginFrame` | `0x141c57c90` |
| `0x141c63200` | `ProcessSessionCreate(type, name)` | `0x141c6329a` |
| `0x141c63400` | `ProcessSessionDelete(session)` | `0x141c634ae` |
| `0x141c63620` | `ProcessSessionCreateTerrain(...)` | `0x141c6371d` |
| `0x141c63880` | `ProcessSessionDeleteTerrain(...)` | `0x141c6396f` |
| `0x141c63c20` | `ProcessSessionCreateEmptyIsland(...)` | `0x141c63d1e` |

`CreateEngine` verbatim:

```c
undefined8 FUN_141c43a10(longlong iface, undefined1 *deviceType, int *type, u64 a4, u64 a5)
{
  FUN_141c43ba0();                       /* pre-create */
  *(u8 *)(iface + 0x28) = *deviceType;
  if (*type == 0) {
      p = alloc(0x410); FUN_141c376e0(p); *p = &PTR_FUN_1451f5638;   /* engine vtable 0 */
  } else if (*type == 1) {
      p = alloc(0x410); FUN_141c376e0(p); *p = &PTR_FUN_1451f3fb8;   /* engine vtable 1 */
      DAT_1462d7888 = p;
  } else return 0x44d;                   /* "Invalid device type specified." */
  if (!p) return 0x44d;
  e = FUN_141c3f7b0(p, type, a4, a5);    /* CRenderEngine::Create */
  if (e == 0) {
      FUN_141c43ef0(iface, 0, *(u8*)(iface+0x28) & 1, &tmp);
      *(u64*)(iface+0x150) = FUN_141c367e0(alloc(0xb0));
      *(u64*)(iface+0x158) = FUN_141c367e0(alloc(0xb0));
      *(u64*)(iface+0x50)  = FUN_1400960e0(alloc(0xa8), 1);
      q = alloc(0x18); FUN_141fa5380(q); *q = &PTR_FUN_1451f1a48;
      *(u64**)(iface+0x60) = q;
  }
  return e;
}
```

Error codes returned by the interface and printed by the host (`0x1400e2320`):
`0x44d` invalid device type, `0x44e` pre-create manager, `0x44f` create manager,
`0x450` create renderer, `0x451` create session, `0x4b1..0x4bd` DXGI/D3D failures.

### 4.3 Boot order (proved)

```
0x1400e2320  host boot
  ├─ 0x1400dce70  settings block (0x50 bytes) from DAT_1462bc270
  ├─ 0x1400e2b00  host pre-init
  ├─ 0x1400e2860  create COutputWindow (0x1a0) + Create(name, flags=vtable[+0x30], mode, rect)
  │     └─ 0x141d0d6b0  COutputWindow::Create
  └─ 0x141c43a10  CRenderInterface::CreateEngine(iface, deviceType, type, &settings, &rect)
        └─ 0x141c3f7b0  CRenderEngine::Create
              ├─ 0x141c40500              release previous
              ├─ 0x141c402e0              copy settings
              ├─ alloc 0x1b8 + 0x141c34cd0 CEngineSettings
              ├─ 0x141c35170              load data/config/engine/enginesettings/{default|extended}.xml
              ├─ engine->vtable[+0x28]     CreateDevice
              ├─ device->vtable[+0x08]     device Create(type)
              ├─ 0x141c42600 x2            apply frame params (0 and 2)
              ├─ engine->vtable[+0x38] x40 CreateManager(id)
              ├─ engine->vtable[+0x40] x6  CreateSession()
              ├─ 0x141c37c30               renderer table setup
              ├─ 0x141c389b0               RegisterPasses (frame graph)
              ├─ managers  vtable[+0x78]   PreCreate
              ├─ managers  vtable[+0x18]   Create
              ├─ engine->vtable[+0x30] x26 CreateRenderer(id)
              └─ renderers vtable[+0x10]   Create
```

`0x1400e1800` then creates device variants 1..6 through `0x141c43ef0(iface, n, 0, out)`.

Shutdown is `0x1400e1970`: `FUN_141c44be0` twice, `FUN_141c44880(iface,0)`, then
`(**(code**)*DAT_1462d6d58)(iface,1)` (deleting dtor).

---

## 5. Sessions

### 5.1 `rd3d::CSessionManager`

`CreateManager` case 7 (`0x141c3dd70`): `alloc(0x30)`, vtable `0x145207358`, `DAT_1462bc740 = p`.

`CSessionManager` layout:

```
+0x00  vptr 0x145207358
+0x08  CSession* current
+0x10  CSession* (previous / pending release)
+0x18  vector<CSession*> begin
+0x20  vector<CSession*> end
+0x28  vector<CSession*> cap
```

`CreateSession(type, name)` = `0x141e96c20`:

```c
  s = alloc(0x118);
  s->vptr = &PTR_FUN_1451fa4e0;         /* CSession */
  ... std::string "CSession" at +0x08 ...
  *(u32*)(s + 0x40) = type;             /* session type */
  ... zero +0x48 .. +0x110 ...
  if (!FUN_141dbd4b0(s, name)) { ReleaseSession(manager, s); return 0; }  /* init fails */
  manager->sessions.push_back(s);
  log "rd3d::CSessionManager::CreateSession" (SessionManager.cpp:0xa9) with type
  return s;
```

`ReleaseSession` = `0x141e96f80`:

```c
  if (!s) return;
  if (manager->current == s) {
      log "rd3d::CSessionManager::ReleaseSession" (0xa9 / 0xba)
      manager->current = (s == manager->previous) ? 0 : manager->previous;
      FUN_141e97340(manager, newCurrent);
  }
  log (0xbf)
  FUN_141dbd990(s);                     /* CSession dtor */
  erase s from manager->sessions
  (*s->vptr)(s, 1);                     /* delete */
```

### 5.2 What a `CSession` owns

`CSession` init `0x141dbd4b0` allocates, in order:

| field | size | created by | role |
|---:|---:|---|---|
| `+0x48` | `std::wstring` | `0x14004f950` | session name/path |
| `+0x68` | `0x188` | `0x141d10490` | session terrain layer A (height) |
| `+0x70` | `0x188` | `0x141d10490` | session terrain layer B (tint/grit/slush) |
| `+0x78` | `0x78` | inline | water/flow data |
| `+0x80` | — | outside `0x141dbd4b0` | **`CSessionTerrain`** (created by `ProcessSessionCreateTerrain` / `LoadIsland`; `*this = session`) |
| `+0x88` | `0x2d8` | `0x141efcba0` | scene/graph |
| `+0x90` | `0x68` | inline | cluster/streaming |
| `+0x98` | `0x138` | `0x141dc49e0` | terrain pages (`*this = session`) |
| `+0xa0` | `0x40` | inline | island list (`*this = session`) |
| `+0xa8` | `0xc8` | inline | visibility / culling |
| `+0xb0` | `0x50` | inline | probe grid (`"CSessionProbeGrid"` lock) |
| `+0xb8` | `0x78` | inline | lights/decals |
| `+0xc0` | `0xa0` | inline | props/objects |
| `+0xc8` | `8` | inline | back-pointer only |

Destroy order is the exact reverse in `0x141dbd990`, ending with `CSessionTerrain` and the two
`0x188` terrain objects. The `0x141e82730(..., session)` calls at the top remove the session from
three global manager lists (`DAT_1462bc770` + `0x30/+0x40/+0x50`).

### 5.3 Interface → session handoff

```
CRenderInterface::ProcessSessionCreate(type, name)      0x141c63200
   log "rd3d::CRenderInterface::ProcessSessionCreate" (RenderInterface.cpp:0x4905)
   s = CSessionManager::CreateSession(DAT_1462bc740, type, name)
   if (s) FUN_141c54a60(iface, type, s, 0xc, 0)          /* register session resource */

ProcessSessionDelete(session)      0x141c63400  → ReleaseSession + unregister
ProcessSessionCreateTerrain(...)   0x141c63620  → create/attach CSessionTerrain
ProcessSessionDeleteTerrain(...)   0x141c63880  → detach/destroy
ProcessSessionCreateEmptyIsland(...) 0x141c63c20 → island object into CSession+0xa0 list
```

`CSession::LoadIsland` (`0x141dbeb20`) allocates `0x118`, `memset 0`, vtable
`&PTR_FUN_1451fa770`, then adds it to the island vector; the terrain textures are created on
`CSession+0x80` and consumed by the engine in `CRenderEngine::BeginFrame` via
`FUN_141db3080(session, 0)` (per-frame session upload).

Session type is a plain `int` at `CSession+0x40`; `CreateSession` logs it. The enum itself is
**not present as strings** in the binary (see NOT FOUND).

---

## 6. `rd3d::CRenderEngine` — frame graph

### 6.1 `ExecutePassList` (`0x141c42170`) — verbatim

```c
void FUN_141c42170(longlong engine, longlong passList)
{
  if (TLS[0x14] == 0) FUN_1443d62dc();          /* TLS init */
  TLS[0x1560] = passList;                       /* "current pass list" */
  for (rec = passList->begin /*+0x10*/; rec != passList->end /*+0x18*/; ++rec) {
    p = *rec;
    if (!p || !p->active /*+0xd*/) continue;

    /* bind the pass object into the render context */
    ctx = TLS[0x1560];
    ctx->[0x28] = p->[3];                       /* command context  */
    ctx->[0x30] = p;
    ctx->[0x38] = 0;
    (*(p->[3]->vptr + 0x248))(p->[3], (int)p->[1]);   /* BindPass(passIndex) */

    if (!(*(p->vptr + 0x28))(p)) continue;      /* p->Execute() -> false = skip */

    /* run every renderer callback registered for this pass id */
    idx = (uint)p->[1];
    if (idx < (engine->+0x320 - engine->+0x318) >> 3) {
      vec = engine->+0x318[idx];
      if (vec) for (i = 0; i < (vec->end - vec->begin) >> 5; ++i) {
        e = vec->begin + i*0x20;
        r = engine->renderers[ e->rendererId /*+0x00*/ ];       /* +0x230 + id*8 */
        if (r && (*(r->vptr + 8))(r)) {                          /* EssentialsLoaded */
          TLS[0x38] = e->arg;                                    /* +0x10 */
          TLS[0x40] = e->name;                                   /* +0x18 */
          (*(e->callback /*+0x08*/))(e->arg);
          TLS[0x38] = 0;
          TLS[0x40] = "";
        }
      }
    }
    if ((int)p->[1] == 1) {                      /* UI/post pass: flush UI lists */
      FUN_141db83c0(*(DAT_1462bc820 + 0xa8));
      FUN_141db83c0(*(DAT_1462bc820 + 0xa0));
    }
    if (ctx->[0x30]) (*(ctx->[0x30]->vptr + 0x30))();   /* pass->End() */
    ctx->[0x28] = ctx->[0x30] = ctx->[0x38] = 0;
  }
}
```

So: **passes are objects; the engine walks the pass object's own list, binds each pass with
`device/context vtable +0x248`, calls `pass->Execute()` (`+0x28`), then invokes the per-pass
renderer callbacks registered by `RegisterPasses`.** There is no barrier/fence inside this
function — barriers are the renderers' business (`CEffectFilePass12`). The submission point is
**not** `0x141c56340`: that function's body is pure TRS→matrix math with no calls (see
`docs/anno1800/engine/ENGINE-PRIORITY.md` §0). The real flush/submit address is still being traced.

### 6.2 `RegisterPasses` (`0x141c389b0`) — the frame graph, in order

`0x141c3d9f0(engine, passId, rendererId, callback, name)` appends a `RenderRecord` to
`engine->+0x318[passId]`. Registration order (this **is** the graph order inside each pass):

| pass | renderer | name |
|---:|---:|---|
| `0x0e` | 2 | Dynamic vegetation generation |
| `0x0b` | 1 | Terrain (Z Pre-Pass) |
| `0x0b` | 3 | Streets (Z Pre-Pass) |
| `0x0b` | 4 | Decals (Z Pre-Pass) |
| `0x0b` | 0 | CutOut (Z Pre-Pass) |
| `0x0b` | 0 | Model (Z Pre-Pass) |
| `0x0b` | 2 | Props (Z Pre-Pass) |
| `0x0d` | 0x18 | SDSM Screen-Space Analysis |
| `0x09` | 10 | Wave Particles |
| `0x0a` | 0 | Model SSR (Z Pre-Pass) |
| `0x0a` | 0 | Model SSR |
| `0x0a` | 9 | Inland Water SSR |
| `0x12` | 8 | Water FFT simulation |
| `0x12` | 8 | Physical waves simulation |
| `0x12` | 7 | *(no name string)* |
| `4..7` | 1 | Terrain Shadow |
| `4..7` | 0 | CutOut Shadow |
| `4..7` | 5 | Cloth Shadow |
| `4..7` | 0x12 | Physics Shadow |
| `4..7` | 0x10 | Ghost Shadows |
| `4..7` | 0 | Model Shadow |
| `4..7` | 2 | Props Shadow |
| `0x08` | 0 | Model Reflection |
| `0x08` | 2 | Prop Reflection |
| `0x08` | 1 | Terrain Reflection |
| `0x08` | 5 | Cloth Reflection |
| `0x08` | 10 | Particle Reflection |
| `0x02` | 1 | *(unnamed)* |
| `0x02` | 4 | Decals before Streets |
| `0x02` | 3 | Streets |
| `0x02` | 4 | Decals after Streets |
| `0x02` | 0x0f | *(unnamed)* |
| `0x02` | 0 | Models |
| `0x02` | 2 | Props |
| `0x02` | 5 | Cloth |
| `0x02` | 0x19 | Distance Cluster |
| `0x02` | 0x16 | *(unnamed)* |
| `0x02` | 0x12 | Physics |
| `0x02` | 0x10 | Opaque Ghost Effects |
| `0x02` | 0x0b | Sky (after opaque) |
| `0x02` | 0 | Transparent Models before Water |
| `0x02` | 10 | Early Particles |
| `0x02` | 0x14 | Opaque Arrows (e.g. under-water) |
| `0x02` | 0x0c | Copy Default |
| `0x10` | 8 | Ocean water rendering |
| `0x03` | 9 | Render Inland Waters |
| `0x03` | 0 | Transparent Models |
| `0x03` | 2 | Transparent Props |
| `0x03` | 5 | Transparent Cloth |
| `0x03` | 0x12 | Transparent Physics |
| `0x03` | 0x0e | Transparent Light Volumes |
| `0x03` | 0x0c | Bind ReadOnly Depth |
| `0x03` | 8 | Render Water Effects |
| `0x03` | 0x15 | Transparent Environment |
| `0x03` | 10 | Particles After Transparent |
| `0x03` | 0x0c | Unbind ReadOnly Depth |
| `0x03` | 0x10 | Ghost Transparent |
| `0x03` | 0x14 | Misc (Arrows etc.) |
| `0x03` | 0x0f | Transparent Debug |
| `0x03` | 0x13 | BorderLine |
| `0x03` | 0x17 | Undiscovered |
| `0x03` | 0x0e | Light Lens-Flares |
| `0x03` | 0x15 | CloudLayer, Rain & Snow etc. |
| `0x01` | 0x0c | Post Effects |
| `0x01` | 0x11 | Phoenix |
| `0x01` | 0x0d | *(unnamed)* |
| `0x01` | 0x0d | ImGui |
| `0x01` | 0x0c | Post-GUI Post Effects |
| `0x01` | 0x18 | Copy Depth After Transparent |
| `0x01` | 0x0e | Copy SSR Source Targets |

Pass ids therefore: 1 post/UI, 2 opaque, 3 transparent, 4-7 shadow cascades, 8 reflection,
9 wave particles, 0xa SSR, 0xb Z pre-pass, 0xd SDSM, 0xe vegetation, 0x10 ocean, 0x12 compute.

`RegisterPasses` also proves the pass ids used by `FUN_141c41ad0` (per-pass object creation):

| id | object | vtable |
|---:|---|---|
| 0 | 0xf8 | `0x1451fb550` |
| 1 | 0xf8 | `0x1451fb640` |
| 2 | 0xf8 | `0x1451fb5f0` |
| 3 | 0xf8 | `0x1451fb5a0` |
| 4-7 | 0x168 | `0x141dad220` |
| 8 | 0x4f8 | `0x1451fb690` |
| 9 | 0xf8 | `0x1451fbaa8` |
| 0xa | 0xf8 | `0x1451fbcc8` |
| 0xb | 0xf8 | `0x1451fb730` |
| 0xc | 0xf8 | `0x1451fbb88` |
| 0xd | 0xf8 | `0x1451fbd18` |
| 0xe | 0xf8 | `0x1451fb6e0` |
| 0xf | 0xf8 | `0x1451fbc78` |
| 0x10 | 0xf8 | `0x1451fbc28` |
| 0x11 | 0xf8 | `0x1451fbaf8` |
| 0x12 | 0xf8 | `0x1451fb780` |
| 0x13-0x19 | — | not created by `0x141c41ad0` (switch ends at 0x12) |

(`FUN_141c41ad0` also appends the id to `engine->+0x360`, the active-pass list.)

### 6.3 `BeginFrame` (`0x141c40ce0`)

```c
void CRenderEngine::BeginFrame(engine, CSession* session)
{
  if (!TestDevice(engine)) { log "rd3d::CRenderEngine::BeginFrame" RenderEngine.cpp:0x682; abort(); }

  if (!(engine->+0x300 & 1)) {                        /* first frame only */
      for (m = engine+0xf0; m != engine+0x230; ++m)    /* 40 managers */
          if (!*m || !(*(*m)->vptr[0x28])()) goto loaded;
      for (r = engine+0x230; r != engine+0x300; ++r)   /* 26 renderers */
          if (!*r || !(*(*r)->vptr[0x20])()) goto loaded;
      log "All managers and renderers finished loading their most essential resources "
          "(all EssentialsLoaded() calls succeeded)"  /* 0x1451e4990 */
      engine->+0x300 |= 1;
  }
loaded:
  if (*(int*)(engine+0x3f8) >= 0) settings->+0x84 = engine->+0x3f8;  /* quality override */
  engine->+0x3ec += 1;                                 /* frame index */
  engine->+0x388 = session;

  if (!session) {
      (*(*(u64**)DAT_1462bc5e0 + 0x28))();                 /* flush/clear device state */
      engine->+0x408 = 1;
      for (v in DAT_1462bc750[0x3c0..0x3c8]) if (*v) (*(*v)->vptr + 0x90)();
      for (v in DAT_1462bc820[1..2]) if (*v) FUN_141c8b680();
  } else {
      for (v in DAT_1462bc820[1..2]) if (*v) FUN_141db3080(session, 0);
  }

  for (ctx in engine+0x330 .. engine+0x338) (*(*ctx)->vptr + 0x28)();   /* 6 contexts */

  for (m = engine+0xf0; m != engine+0x230; ++m)        /* 40 managers */
      if (*m && (*(*m)->vptr + 8)()) (*(*m)->vptr + 0x48)();
  for (r = engine+0x230; r != engine+0x300; ++r)       /* 26 renderers */
      if (*r && (*(*r)->vptr + 8)()) (*(*r)->vptr + 0x38)();

  /* aspect ratio: window/session size divided by the quality factor at settings+0x7c */
  w = ...; h = ...;
  switch (settings->+0x7c) { case 1: f=1.0; case 2: f=...; case 3: ...; case 4: ...; }
  engine->+0x3c8 = (float)round(w / f) / (float)fullW;
  engine->+0x3cc = (float)round(h / f) / (float)fullH;
  FUN_141db83c0(...);
}
```

`BeginFrame` is a **per-frame reset / broadcast**, not the pass executor. It:
1. gates on `TestDevice`,
2. one-time `EssentialsLoaded` sweep over 40 managers + 26 renderers,
3. sets quality override, increments the frame counter, stores the session,
4. uploads session data (`FUN_141db3080`) or flushes UI,
5. calls `+0x28` on the 6 session render contexts,
6. calls manager `+0x48` and renderer `+0x38` ("BeginFrame"),
7. computes the render-scale/aspect at `+0x3c8/+0x3cc`.

### 6.4 `EndFrame` (`0x141c412f0`) — verbatim structure

```c
void CRenderEngine::EndFrame(engine)
{
  if (!engine->+0x388 /*no session*/)
      for (m in 40 managers) if (*m) (*(*m)->vptr + 0x50)();

  for (m in 40) if (*m && EssentialsLoaded()) (*(*m)->vptr + 0x40)();   /* EndFrame */
  for (r in 26) if (*r && EssentialsLoaded()) (*(*r)->vptr + 0x40)();
  for (r in 26) if (*r && EssentialsLoaded()) (*(*r)->vptr + 0x48)();
  for (r in 26) if (*r && EssentialsLoaded()) (*(*r)->vptr + 0x50)();

  (*(*(u64**)DAT_1462bc5e0 + 0x48))();

  if (engine->+0x3c0 && !engine->+0x388) FUN_141d0c390();   /* clear/blit the movie target */

  for (m in 40) if (*m && EssentialsLoaded()) (*(*m)->vptr + 0x60)();
  for (r in 26) if (*r && EssentialsLoaded()) (*(*r)->vptr + 0x58)();

  for (id in engine->+0x360) {                         /* active pass ids */
      p = engine->+0x348[id];
      m = engine->+0xf0[p->+0x0c];
      if (p && m && EssentialsLoaded()) (*(p->vptr + 0x18))(p);   /* pass->Prepare */
  }

  if (!(engine->+0x300 & 1)) {
      (*(*(TLS+0x1560)+0x30)->vptr + 0x38)();          /* flush UI command list */
  } else {
      FUN_141c42b00(engine);                           /* reset per-pass RT lists */
      FUN_141db83c0(...); FUN_141db83c0(...);
      FUN_141c41f80(engine);                           /* *** EXECUTE THE FRAME GRAPH *** */
  }

  for (m in 40) if (*m && EssentialsLoaded()) (*(*m)->vptr + 0x68)();
  for (r in 26) if (*r && EssentialsLoaded()) (*(*r)->vptr + 0x60)();

  for (ctx in engine+0x330..0x338) (*(*ctx)->vptr + 0x30)();

  for (r in 26) (*(*r)->vptr + 0x68)();
  for (m in 40) (*(*m)->vptr + 0x70)();

  /* ---- PRESENT ---- */
  (*(*DAT_1462bc820 + 0xb0))(DAT_1462bc820, 0, 0, engine->+0x388 == 0);

  /* optional screenshot / benchmark frame capture */
  if (engine->+0x390 && !engine->+0x388) { ... readback and save ... }

  if (engine->+0x3c0 && !engine->+0x388 && !FUN_141d0bf80())
      FUN_141c42960(engine);                           /* movie shutdown */

  (*(*(u64**)DAT_1462bc5e0 + 0x50))();

  if (!engine->+0x388) {
      engine->+0x3e8 += 1;                             /* presented frame count */
      engine->+0x408 = 0;
      (*(*(u64**)DAT_1462bc5e0 + 0x30))();
      /* timing: GetTickCount64 or QueryPerformanceCounter */
      ...
      if (engine->+0x3f0) {
          dt = now - engine->+0x3f0;
          stats[0x36510] = dt;
          stats[0x6e208] += dt / 1000000;              /* ms accumulator */
          stats[0x6e20c] += 1;
          ...
      }
      engine->+0x3f0 = now;
  }

  /* release deferred session objects */
  ...
  if (engine->+0x388) { ... release per-session deferred lists ...; engine->+0x388 = 0; }
  if (*(int*)(engine+0x3f8) >= 0) { engine->+0x3f8 = -1; settings->+0x84 = -1; }
  /* free the per-frame log/queue object DAT_1462d7738 */
}
```

### 6.5 `FUN_141c41f80` — the graph entry

```c
void FUN_141c41f80(engine)
{
  (*(*(TLS+0x1560)+0x30)->vptr + 0x38)();              /* command-list Begin */
  if (engine->+0x378[0] != -1 && !(engine->+0xe4 & 0x40)) {
      for (i = 0; i < 4; ++i) FUN_1400ca070(DAT_1462bc210, engine->+0x378[i], engine, 0, 0);
      (*(*engine->vptr + 0x10))(engine, *(u64*)engine->+0x330);   /* ExecutePassList(pass0) */
      for (i = 0; i < 4; ++i) FUN_1400c9fe0(DAT_1462bc210, engine->+0x378[i]);
  }
  for (id in engine->+0x360) {
      p = engine->+0x348[id];
      if (p && p->+0x08 && (*(p->vptr + 0x38))(p) && p->active)
          FUN_141c423d0(engine, p);                    /* execute this pass object */
  }
  /* bind pass 0 and call pass0->Execute() once more for the "default" list */
  ctx = TLS[0x1560]; p0 = engine->+0x348[0];
  ctx->[0x28] = p0->[3]; ctx->[0x30] = p0; ctx->[0x38] = 0;
  (*(p0->[3]->vptr + 0x248))(p0->[3], (int)p0->[1]);
  (*(p0->vptr + 0x28))(p0);
}
```

`FUN_141c423d0` is the same body as `ExecutePassList` for a single pass object.

### 6.6 Engine lifecycle helpers

| function | role |
|---|---|
| `0x141c40500` | `Release`: calls present slot `(1,1)`, releases pass-handle GPU objects, pass objects, 26 renderers (vtable `+0x18`, then delete), 40 managers (`+0x20`, delete), session contexts, `CDevice3D` + `CEngineSettings` |
| `0x141c40930` | `TestDevice`: calls device `Create/Reset`; if result 2 loops `Sleep(1000)` + `0x141d0e0c0` + `0x141c40b60` until essentials load; if 3 does the same once |
| `0x141c40b60` | `EssentialsLoaded` sweep (also calls present slot `(1,1)`) |
| `0x141c42600` | `ApplyFrameParams(0x40-byte record, flags)`: applies settings to device (`+0xd8` vsync count, `+0xe0` vsync bool), collects dirty flags from managers/renderers (`+0x78/+0x80/+0x70/+0x88`), triggers a device reset (`0x14f92e160`) when `flags & 2` |
| `0x141c42b00` | reset per-pass render-target lists before execution |
| `0x141c41ad0` | create pass object by id (table in §6.2) |

---

## 7. A frame, exactly

Host render tick `0x1400e8640` (called from `0x1400e1970`'s loop and by the game loop):

1. `FUN_141c57bc0(iface, session, 3)` and `FUN_141c57bc0(iface, 0)` — bind pass / command
   list for profile 3 then 0 (`0x141c45f30`).
2. Build the 0x40-byte frame-parameter record from `session+0x3c` + the scene block;
   `FUN_141c42600(engine, &record, 0xffffffff)` → settings/vsync/dirty flags.
3. `FUN_141c5ace0(iface, 0, &camera0, &camera1, ...)` — per-view camera/constant upload
   (name inferred from argument shape).
4. `FUN_141c57c90(iface, 0, 0xffffffff, sessionId)` → `FUN_141c5c930` →
   **`CRenderEngine::BeginFrame(engine, passObject)`** (`0x141c40ce0`).
5. `FUN_141c57bc0` × several — switch pass profiles for the sub-views (UI, etc.).
6. `FUN_141c54c40(iface)` = **`CRenderInterface::EndFrame`**:
   a. release deferred resources, submit command lists,
   b. `FUN_141c56340(iface)` — TRS→matrix update (NOT a GPU flush; label withdrawn),
   c. **`CRenderEngine::EndFrame`** (`0x141c412f0`):
      - manager/renderer EndFrame broadcasts (`+0x40/+0x48/+0x50/+0x58/+0x60`),
      - per-pass `Prepare` (`+0x18`) for every active pass id,
      - `FUN_141c42b00` (reset pass RT lists) then `FUN_141c41f80` →
        **`ExecutePassList`** (`0x141c42170`) + one `FUN_141c423d0` per extra pass,
      - manager/renderer finalize (`+0x68/+0x60/+0x68/+0x70`),
      - **present**: `(*(*DAT_1462bc820 + 0xb0))(DAT_1462bc820, 0, 0, !session)`,
      - frame counter `+0x3e8`, timing/statistics, deferred session release,
   d. `iface+0x1d0 = 0` (frame guard clear).

Device-level present, reached from the aggregator: `CDevice3D12::Present` (`0x141d453d0`) →
`swapchain->Present(settings+0x70, 0)`.

So the order is:

```
host tick
  -> BeginFrame (reset + BeginFrame broadcast + aspect)
  -> EndFrame
       -> EndFrame broadcast
       -> per-pass Prepare
       -> ExecutePassList   (bind pass, pass->Execute, renderer callbacks)
       -> finalize broadcast
       -> present
       -> timing / stats / deferred free
```

There is **no** separate "EndFrame" string in the binary; the function is identified by its
position in `CRenderInterface::EndFrame` and by its content.

---

## 8. Render targets and resize

### 8.1 Back buffers — `CFrameBuffer12::Create` (`0x141d60be0`)

Two objects at `device+0x2a8` and `device+0x2e0` (0x38 each). For each index `i`:

```c
  swapchain->GetBuffer(i, IID_ID3D12Resource /*&DAT_1451f4160*/, &fb->+0x08);
  /* RTV */
  desc = { Format = formatTable[dev+0x10], Dimension = 4 /*TEXTURE2D*/, ... };
  FUN_141d6b300(devCtx, fb->+0x08, &desc, &fb->+0x10);
  if (dev->+0x14 != 0) {                                  /* depth format configured */
      D3D12_RESOURCE_DESC d = { Dimension=3, Width=dev+0x18, Height=dev+0x1c,
                                Format=formatTable[dev+0x14], MipLevels=1,
                                SampleDesc={1,0}, Layout=0, Flags=2 /*ALLOW_DEPTH_STENCIL*/ };
      ClearValue cv = { Format = formatTable[dev+0x14], {1.0f,0,0,0} };
      dev->CreateCommittedResource(..., &d, ..., &cv, IID_ID3D12Resource, &fb->+0x18);
      /* DSV */
      FUN_141d6b570(devCtx, fb->+0x18, &{format,3,0}, &fb->+0x20);
  }
  /* SRV for the depth copy */
  FUN_141d6aa90(devCtx, fb->+0x18, &{formatTable[dev+0x14],4,0x1688,0,1,0}, &fb->+0x28);
```

`CFrameBuffer12` layout: `+0x00` vptr, `+0x08` back-buffer `ID3D12Resource`,
`+0x10` RTV descriptor, `+0x18` depth resource, `+0x20` DSV descriptor,
`+0x28` depth SRV descriptor.

`CreateFrameBuffers` (`0x141d45900`) simply calls `fb[i]->Create(swapchain, i)` for `i = 0,1`
and logs `"rd3d::CDevice3D12::CreateFrameBuffers"` (Device3D12.cpp:0x296) on failure.

All other render targets (`RTT_DEFAULT`, `RTT_NORMALS`, `RTT_SHADOW`, `RTT_SSR`, …) are created
by the renderers / `CFrameBuffer12` users, not by this layer — see `RD3D-DEVICE12.md` and
`RD3D-RENDERERS.md`.

### 8.2 Resize — `CDevice3D12::Reset` (`0x141d44ef0`)

```c
if (!CDevice3D::Reset(this)) return 0;      /* 0x141cd0f40: dev+0x18/0x1c <- window+0x64/0x68 */
if (this->+0x10) this->+0x10->vtable[+0x30]();      /* release framebuffer container */
(*(*this + 0x90))(this);                            /* release views */
if (!SetupSwapChain(this)) { log "rd3d::CDevice3D12::Reset" 0x1bf; return 0; }
if (!this->+0x258) { log 0x1c5; return 0; }
hr = swapchain->ResizeBuffers(2, this->+0x18 /*w*/, this->+0x1c /*h*/,
                              formatTable[this->+0x10], 0);
if (hr == 0) {
    (*(*this + 0x88))(this);                        /* CreateFrameBuffers */
    if (this->+0x10) this->+0x10->vtable[+0x28]();
    return 1;
}
log "rd3d::CDevice3D12::Reset" 0x1cd; return 0;
```

Resize is therefore **polled per frame** from `COutputWindow+0x64/+0x68`; there is no
`WM_SIZE` handler that triggers it. `Reset` is vtable slot 4 (`+0x20`) of the device and is
invoked by the engine's device path, not by `EndFrame`.

---

## 9. Frame timing and present pacing

`CDevice3D12::Present` (`0x141d453d0`, device vtable slot 6 / `+0x30`):

```c
ulonglong CDevice3D12::Present(CDevice3D12 *this)
{
  u32 next = *(u32*)(this + 0x74) + 1;                 /* frame index */
  u64 wrapped = next / *(u32*)(this + 0x70);           /* buffer count field (2) */
  *(u32*)(this + 0x74) = next % *(u32*)(this + 0x70);

  if (this->+0x258 /*swapchain*/) {
      *(u32*)(this + 0x328) = (*(u32*)(this + 0x328) - 1) & 1;
      *(u32*)(this + 0x324) = (*(u32*)(this + 0x324) - 1) & 1;
      hr = swapchain->Present(*(u32*)(DAT_1462bc5e8 + 0x70), 0);
      if (hr < 0) wrapped = (*(*this + 0x38))(this);   /* OnPresentFailed (fatal) */
      if (this->+0xb8) {
          (*(*this->+0xb8 + 0x70))(this->+0xb8, 0, 0, this + 0x268);
          (*(*this->+0xb8 + 0x70))(this->+0xb8, 0, 1, this + 0x288);
      }
  }
  return wrapped;
}
```

* **Sync interval = `CEngineSettings+0x70`** (0 = off, 1..4 = vsync). Present **flags = 0**
  (no `ALLOW_TEARING`, no `DO_NOT_FLIP`).
* Two per-present toggles at `+0x324`/`+0x328` are the flip/back-buffer pair.
* On `hr < 0` the device calls its `+0x38` slot = `CDevice3D::OnPresentFailed`
  (`0x141cd1130`), which logs `"Present failed."` (Device3D.cpp:0x66), dumps the DirectX error,
  then deliberately crashes (`FUN_1443d81d4(0x2a)`).
* After Present, two virtual calls on the object at `device+0xb8` with `(0,0,&+0x268)` and
  `(0,1,&+0x288)` — post-present fence/queue bookkeeping (exact interface NOT FOUND).
* Vsync is also pushed to the device from `CRenderEngine::ApplyFrameParams`:
  `(*(*DAT_1462bc5e0 + 0xe0))(DAT_1462bc5e0, settings+0x70 != 0)` when settings flag `0x400`
  is set, and `(*(*DAT_1462bc5e0 + 0xd8))(DAT_1462bc5e0, settings+0x60)` when `0x80` is set.

Timing (`CRenderEngine::EndFrame`, after present):

```
now = (timer->+0x08 == 0) ? GetTickCount64()*1000 : QueryPerformanceCounter()-based
if (engine->+0x3f0 != 0) {
    dt = now - engine->+0x3f0;
    stats[0x36510] = dt;
    stats[0x6e208] += dt / 1000000;      /* milliseconds, integer divide by 1e6 */
    stats[0x6e20c] += 1;                 /* frame count */
    ring buffer of 100 samples at stats[0x6e210]
    if (stats[0x6e2d0]) push {dt, ...}
}
engine->+0x3f0 = now;
```

`CRenderInterface::Tick` (`0x141c44be0`) maintains a separate rolling frame-time block at
`DAT_1462bc7d0+0x34..0x54` (current, delta, total, seconds) and the engine block at
`engine+0x3d0..0x3e4`, wrapping at `DAT_14550df60` seconds.

There is **no explicit frame limiter and no query heap in this layer**; pacing is vsync
(`settings+0x70`) + the swapchain's 2 buffers. `TestDevice` retries a failed device with
`Sleep(1000)` (`0x141c40930`).

---

## 10. NOT FOUND

| # | item | evidence that rules it out / why |
|---|---|---|
| 1 | `COutputWindow::Present` | `COutputWindow` has no present method; its primary vtable (`0x1451f5690`) has only 4 slots (dtor, GetHwnd, Attach, OnCreated) — the later entries belong to secondary base-class vtables (COL pointers interleaved). Present is device-side. |
| 2 | Class name of the `0xb8`-byte present aggregator `DAT_1462bc820` | No `.?AV` RTTI. Its dtor body `0x141e53000` writes no class-name literal. It holds 4 × `0x18` device entries at `+0x08` (built by `FUN_1443d619c(...,0x18,4,...)`) and is the only object whose `+0xb0` slot is called at frame end. |
| 3 | Concrete implementation of slot `+0xb0` (frame present entry) | The object is created indirectly; no WRITE xref to `DAT_1462bc820` exists in the program (only the clear at `0x141e53017`), so its vtable cannot be resolved statically. Call sites: `0x141c4194b` (`EndFrame`, args `0,0,!loading`), `0x141c40b8f` and `0x141c40519` (args `1,1`). |
| 4 | Session-type enum (`Worldmap`, `Europe`, …) | No such strings in the binary; the type is a plain `int` at `CSession+0x40`, logged numerically by `0x141e96c20`. |
| 5 | `COutputWindow` vtable slots 4/6 | The dump yields `.rdata` pointers `0x14566c4f0` / `0x14566c608` (MSVC secondary-vtable COL area), not code. |
| 6 | The `{0x18, 3, hwnd}` API called at the end of `Create` (`DAT_144ec9c30`) | Imported via a global function pointer; no symbol. Behaviour (returns non-zero once) matches `SetWindowDisplayAffinity`/DWM attribute, but the pointer is not named. |
| 7 | The two post-Present calls on `device+0xb8` (`vtable +0x70`) | Interface not named; arguments are `(0,0,&dev+0x268)` and `(0,1,&dev+0x288)`. Same offsets are also used as a `DXGI_QUERY_VIDEO_MEMORY_INFO` block in `CDevice3D12::GetInfo` (`0x141d454a0`), so the two uses could not be reconciled statically. |
| 8 | Query heap / occlusion query objects in this layer | `BeginFrame`/`EndFrame`/`ExecutePassList` create none; no `CreateQueryHeap` call site in these functions. |
| 9 | `CSessionManager` vtable slots 3 and 8 | Targets `0x141e96940` / `0x141e96be0` are not functions in the program (`?`), no body recovered. |
| 10 | Where `DAT_1462bc820` is assigned | `RefTo` reports a single WRITE (`0x141e53017`, which clears it). Assignment must happen through a computed store with no recorded reference. |
| 11 | `CSessionTerrain` internals | Owned by the terrain agent (`RD3D-TERRAIN.md`); only the handoff (`CSession+0x80`, `FUN_141db3080`) is covered here. |

---

## 11. Evidence index

| fact | address |
|---|---|
| window singleton | `DAT_1462d7758` (set in `0x141d0c540`) |
| window create | `0x141d0d6b0` (log `OutputWindow.cpp:0x33e/0x346`) |
| window proc | `0x141d0e410`, trampoline `0x141d0ec70` |
| swapchain desc | `0x141d461d0` (log `Device3D12.cpp:0x3ad`) |
| swapchain format table | `0x1451f5920` (12 dwords) |
| device reset/resize | `0x141d44ef0` (log `Device3D12.cpp:0x1bf/0x1c5/0x1cd`) |
| base device reset | `0x141cd0f40` (log `Device3D.cpp:0x4e`) |
| present | `0x141d453d0` |
| present failure | `0x141cd1130` (log `Device3D.cpp:0x66`) |
| frame buffers | `0x141d45900` (log `Device3D12.cpp:0x296`), `0x141d60be0` (log `FrameBuffer12.cpp:0x3f/0x6c/0x7e/0x91`) |
| interface ctor | `0x141c434e0` (literal `"CRenderInterface"` @ `0x1451e5438`) |
| engine create | `0x141c43a10` → `0x141c3f7b0` (log `RenderEngine.cpp:0x4c0/0x4d9/0x525/0x54d`) |
| engine begin frame | `0x141c40ce0` (log `RenderEngine.cpp:0x682/0x68b`) |
| engine end frame | `0x141c412f0` |
| execute pass list | `0x141c42170` (engine vtable slot 2) |
| graph entry | `0x141c41f80`, `0x141c423d0` |
| pass registration | `0x141c389b0`, record append `0x141c3d9f0` |
| pass object creation | `0x141c41ad0` |
| session manager | `0x141e96c20` / `0x141e96f80` (log `SessionManager.cpp:0xa9/0xba/0xbf`) |
| session | `0x141dbd4b0` (init), `0x141dbd990` (dtor), `0x141dbf970` (finalize), `0x141dbeb20` (load island), `0x141dbdec0` (resource) |
| interface session calls | `0x141c63200`, `0x141c63400`, `0x141c63620`, `0x141c63880`, `0x141c63c20` |
