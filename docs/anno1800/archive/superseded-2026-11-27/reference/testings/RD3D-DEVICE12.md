# rd3d device layer — Direct3D 12 / Direct3D 11 / DXGI

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-02 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (Anno 1800, engine `RD3D` / `AnnoEngine`, game project `Anno7`).
Tooling: Ghidra 12.2, project `ghproj_dev12`, program `Anno1800.exe`, image base `0x140000000`,
opened with `-noanalysis -readOnly`. All addresses below are Ghidra virtual addresses.
Raw bodies: `RD3D-DEVICE-DECOMPILED.txt` (97 function blocks + disassembly evidence).

Method: the binary has no usable MSVC RTTI, so every `rd3d::Class::Method` name below is the
string literal that the function itself writes into the engine's log object
(`*(char**)(log+0xa0) = "rd3d::…"`, with the source path at `log+0xa8` and line number at
`log+0xb0`). Functions without such a literal are identified by the vtable slot they occupy
and by their behaviour, and are marked **(no literal)**.

Source paths recovered from those log records:

| source file | classes |
|---|---|
| `…\RenderEngine\DirectX12\Device3D\Device3D12.cpp` | `CDevice3D12` |
| `…\RenderEngine\DirectX11\Device3D\Device3D11.cpp` | `CDevice3D11` |
| `…\RenderEngine\Common\Device3D\Device3D.cpp` | `CDevice3D` |
| `…\RenderEngine\Common\Utilities\Window\OutputWindow.cpp` | `COutputWindow` |
| `…\RenderEngine\DirectX12\Command\CommandTypes12.cpp` | `CommandQueueFenceHandle12` |
| `…\RenderEngine\DirectX12\Command\CommandQueue12.cpp` | `CCommandQueue12` |
| `…\RenderEngine\DirectX12\Command\CommandList12.cpp` | `CCommandList12` |
| `…\RenderEngine\DirectX12\Command\CommandAllocatorPool12.cpp` | `CCommandAllocatorPool12` |
| `…\RenderEngine\DirectX12\Command\Fence12.cpp` | `CFence12` |
| `…\RenderEngine\DirectX12\Command\BreadcrumbBuffer12.cpp` | `CBreadcrumbBuffer12` |
| `…\RenderEngine\DirectX12\Command\CommandContext12.cpp` | `CCommandContext12` |
| `…\RenderEngine\DirectX12\Manager\CommandManager12.cpp` | `CCommandManager12` |
| `…\RenderEngine\DirectX12\Resources\DescriptorHeap12.cpp` | `CDescriptorHeap12` |
| `…\RenderEngine\DirectX12\Resources\CPUDescriptorPool12.inl` | `CCPUDescriptorPool12` |
| `…\RenderEngine\DirectX12\Resources\TransientGPUDescriptorPool12.inl` | `CTransientGPUDescriptorPool12` |
| `…\RenderEngine\DirectX12\Resources\FrameBuffer12.cpp` | `CFrameBuffer12` |
| `…\RenderEngine\DirectX12\Resources\Texture12.cpp` | `CTexture12` |
| `…\RenderEngine\DirectX12\Resources\ResourceTypes12.cpp` | `BufferResource12` |
| `…\RenderEngine\DirectX12\Resources\DynamicResourcePool12.cpp` | `CDynamicResourcePool12` |
| `…\RenderEngine\DirectX12\Resources\StaticResourcePool12.cpp` | `CStaticResourcePool12` |

The device object of the active API is a singleton pointed to by `DAT_1462bc600`
(used as `DAT_1462bc600 + 0x1f8` = `ID3D12Device*`, `+0x208` = main queue, `+0x258` = swapchain).
Settings live in `DAT_1462d7758` (a `CConfig`-like object: `vtable[1]()` returns the HWND,
`+0x64` = width, `+0x68` = height, `+0x6c` = flags, `+0x70` = present sync interval,
`+0x4c + 4*i` = 13 int settings). `DAT_1462bc5e8` / `DAT_1462bc5f0` / `DAT_1462bc608` are
other engine singletons (frame/statistics/command manager).

---

## 1. Function table

### 1.1 `CDevice3D12` — vftable `0x1451f3b70`, object size `0x330`

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d445b0` | `CDevice3D12` deleting dtor thunk **(no literal)** | vftable `0x1451f3b70[0]` | calls `FUN_141d445f0` (dtor body `0x141d44d10`), then `operator delete(this, 0x330)` |
| `0x141d44780` | `rd3d::CDevice3D12::Create` | class-descriptor vftable slot 1 (via engine class registry); no direct `CALL` xref | copies config, enumerates display modes, `CreateDXGIFactory1`, `CreateDevice`, `CreateCommandQueue(DIRECT)`, MSAA enumeration, `SetupSwapChain`, video-memory query, `CheckFeatureSupport(ARCHITECTURE)` |
| `0x141d44d10` | `CDevice3D12` destructor body **(no literal)** | `0x141d445b0`, vftable slot 2 | releases `+0x78`, swapchain `+0x258`, queue `+0x208`, `ID3D12DebugDevice1::ReportLiveDeviceObjects(7)`, device `+0x1f8`, `IDXGIAdapter3` `+0xb8`, factory `+0xb0`, `agsDeInitialize()` |
| `0x141d44e30` | `CDevice3D12` "present settings changed" **(no literal)** | vftable slot 3 | `swapchain->GetDesc1` and compares width/height/windowed/frame-latency with settings; returns 1 = unchanged, 3 = changed, 2 = no swapchain |
| `0x141d44ef0` | `rd3d::CDevice3D12::Reset` | vftable slot 4; `CDevice3D::Reset` path | release framebuffers, `SetupSwapChain`, `ResizeBuffers(2, w, h, fmt, 0)`, `CreateFrameBuffers` |
| `0x141d453d0` | `CDevice3D12` Present **(no literal)** | vftable slot 6 | `IDXGISwapChain::Present(syncInterval, 0)`; on failure slot 7 |
| `0x141d45480` | `CDevice3D12` on-present-failed **(no literal)** | vftable slot 7 | calls `rd3d::CDevice3D::OnPresentFailed`, sets bit0 of `+0xa8` |
| `0x141d454a0` | `CDevice3D12` memory-info dump **(no literal)** | vftable slot 8 | formats local/non-local `DXGI_QUERY_VIDEO_MEMORY_INFO` from `+0x268..+0x2a0` |
| `0x141d45790` | `CDevice3D12` get back-buffer size **(no literal)** | vftable slot 11 | returns `+0x210`, `+0x214` |
| `0x141d457b0` | `CDevice3D12` capture-tool id **(no literal)** | vftable slot 13 | `LoadLibrary` probes: `WinPixCaptureExperiment.dll`→1, `renderdoc.dll`→2, `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`→4, `shimd3d12_64.dll`→5, AGS `RadeonDeveloperPanel.exe`→3, else `-1` |
| `0x141d458d0` | `CDevice3D12` feature check **(no literal)** | vftable slot 16 | `0xa0ff < featureLevel(+0x200)`; bit0 of `+0x320` |
| `0x141d45900` | `rd3d::CDevice3D12::CreateFrameBuffers` | vftable slot 17; `Create`/`Reset` | 2 × `CFrameBuffer12::Create(fb, i)` at `+0x2a8` and `+0x2e0` |
| `0x141d45b10` | `CDevice3D12` release framebuffers **(no literal)** | vftable slot 18 | 2 × `vtable[4]` on the embedded framebuffers |
| `0x141d45b60` | `CDevice3D12` msaa/depth active **(no literal)** | vftable slot 25 | `+0x318 >= 2 || +0x31c != 0` |
| `0x141d45b80` | `CDevice3D12` enumerate MSAA modes **(no literal)** | vftable slot 26; called by `Create` | `ID3D12Device::CheckFeatureSupport(4 = MULTISAMPLE_QUALITY_LEVELS, …)` for sample counts 0..0x20, for the colour and the depth format, inserts the surviving counts into the vector at `+0x40` |
| `0x141d45d10` | `CDevice3D12` select msaa mode **(no literal)** | vftable slot 27 | picks entry `i` from `+0x40`, writes `+0x318` (count) / `+0x31c` (quality) |
| `0x141d45d70` | `CDevice3D12` fill adapter/device info **(no literal)** | vftable slot 29 | copies `+0x1c0..+0x1d8`, name string from `+0xc0` |
| `0x141d45e00` | `CDevice3D12` set debug name **(no literal)** | vftable slot 30 | `SetPrivateData(WKPDID_D3DDebugObjectName, 0x104, name)` |
| `0x141d45e50` | `rd3d::CDevice3D12::CreateDevice` | `0x141d44780` | `D3D12CreateDevice(adapter, 0xc000, IID_ID3D12Device)` + `QueryInterface(IID_IDXGIAdapter3)` |
| `0x141d461d0` | `rd3d::CDevice3D12::SetupSwapChain` | `0x141d44780`, `0x141d44ef0` | `CreateSwapChainForHwnd` with `DXGI_SWAP_CHAIN_DESC1` + `DXGI_SWAP_CHAIN_FULLSCREEN_DESC`, `MakeWindowAssociation(hwnd, 7)` |
| `0x141d46580` | `CDevice3D12` video-memory query **(no literal)** | `0x141d44780` | 2 × `IDXGIAdapter3::QueryVideoMemoryInfo(0, 0/1, &…)` into `+0x268` / `+0x288` |

### 1.2 `CDevice3D11` — vftable `0x1451f5210`, object size `0x300`

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d1fcd0` | `CDevice3D11` deleting dtor thunk **(no literal)** | vftable `0x1451f5210[0]` | sets vtables `0x1451f5210`→`0x1451ec688`, frees 0x300 |
| `0x141d1fea0` | `rd3d::CDevice3D11::Create` | class-descriptor vftable slot 1 | `CreateDXGIFactory`, `GetAdapter`, `GetDesc`, `D3D11CreateDevice(…, 0xb000, …)`, MSAA enumeration, `ID3DUserDefinedAnnotation`, `SetupSwapChain`, `CheckFeatureSupport` |
| `0x141d20f40` | `CDevice3D11` destructor body **(no literal)** | `0x141d1fcd0` | releases annotation `+0x2e8`, device `+0xb0`, adapter `+0x128`, factory `+0xa8`, swapchain `+0x2a8`, `ID3D11Debug::ReportLiveDeviceObjects`-style call, `agsDeInitialize()` |
| `0x141d211b0` | `CDevice3D11` "present settings changed" **(no literal)** | vftable slot 3 | compares `+0x260..+0x298` with settings; 1/2/3 |
| `0x141d21240` | `rd3d::CDevice3D11::Reset` | vftable slot 4 | `SetupSwapChain`, `ResizeBuffers(2, w, h, fmt, 0)`, `ClearState` |
| `0x141d21890` | `CDevice3D11` fence wait + deferred release **(no literal)** | vftable slot 5 | `WaitForSingleObject(event, 0)` until `WAIT_TIMEOUT`, then `context->vtable[0x1d0](obj, 1)` per queued object |
| `0x141d21980` | `CDevice3D11` Present **(no literal)** | vftable slot 6 | `IDXGISwapChain::Present(syncInterval, 0)`; on failure slot 7 |
| `0x141d21a10` | `CDevice3D11` on-present-failed thunk | vftable slot 7 | `thunk_FUN_141cd1130` |
| `0x141d21a20` | `CDevice3D11` info dump **(no literal)** | vftable slot 8 | writes `L"DirectX11\n"` then `CDevice3D::` settings dump |
| `0x141d21a60` | `CDevice3D11` get back-buffer size **(no literal)** | vftable slot 11 | `+0x260`, `+0x264` |
| `0x141d21a80` | `CDevice3D11` capture-tool id **(no literal)** | vftable slot 13 | annotation `vtable[6]` check, then `renderdoc.dll`→2, `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`→4, `shimd3d64.dll`→5, else `-1` |
| `0x141d21b10` | `CDevice3D11` feature check **(no literal)** | vftable slot 16 | `0xa0ff < featureLevel(+0x120)` |
| `0x141d21b40` | `CDevice3D11` clear/begin **(no literal)** | vftable slot 17 | `((obj*)(this+0x2b0))->vtable[1](obj, 0)` |
| `0x141d21b50` | `CDevice3D11` end **(no literal)** | vftable slot 18 | `((obj*)(this+0x2b0))->vtable[2]()` |
| `0x141d22040` | `CDevice3D11` msaa/depth active **(no literal)** | vftable slot 25 | `+0x2f0 >= 2 || +0x2f4 != 0` |
| `0x141d22060` | `CDevice3D11` enumerate MSAA modes **(no literal)** | vftable slot 26; called by `Create` | `ID3D11Device` `vtable+0xf0` `(format, sampleCount, &levels)` for counts 0..0x20, colour + depth format |
| `0x141d22230` | `CDevice3D11` select msaa mode | vtable slot 27 | as D3D12 variant |
| `0x141d22290` | `CDevice3D11` fill adapter/device info | vtable slot 29 | copies `+0x230..+0x250`, name from `+0x130` |
| `0x141d22320` | `CDevice3D11` get debug name | vtable slot 30 | `GetPrivateData(WKPDID_D3DDebugObjectName, 0x104, buf)` |
| `0x141d22370` | `rd3d::CDevice3D11::GetAdapter` | `0x141d1fea0` | `IDXGIFactory::EnumAdapters` by index, or enumerate and match the `DXGI_ADAPTER_DESC` description |
| `0x141d22760` | `rd3d::CDevice3D11::SetupSwapChain` | `0x141d1fea0`, `0x141d21240` | `IDXGIFactory::CreateSwapChain` with `DXGI_SWAP_CHAIN_DESC`, `MakeWindowAssociation(hwnd, 7)`, optional `SetFullscreenState` |

### 1.3 Shared base `CDevice3D` — vftable `0x1451ec6a0`

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141cce880` | `CDevice3D` constructor body **(no literal)** | — | initialises the base fields (`+0x1c = 0x7f7fffff`, `+0x20 = 0xff01`, `+0x28 = 0x4000`, flags `+0x6c`) |
| `0x141cd0f40` | `rd3d::CDevice3D::Reset` | `0x141d21240`, `0x141d44ef0` | copies width/height from settings (`+0x64`,`+0x68`) into `this+0x18`/`+0x1c`, logs |
| `0x141cd1120` | `CDevice3D` dtor thunk | vftable slot 3 | — |
| `0x141cd1130` | `rd3d::CDevice3D::OnPresentFailed` | vftable slot 4; `0x141d45480`; thunk `0x141d21a10` | builds "Present failed." message, dumps render-engine state, shows `L"DirectX Error"` / `L"An unexpected DirectX error occurred."`, then aborts |
| `0x141cd13c0` | `CDevice3D` settings dump **(no literal)** | `0x141d454a0`, `0x141d21a20` | `"\nResolution: %dx%d\n"`, `"\nSettings:"`, 13 × `" %hs: %d"` |
| `0x141cd1540` | `CDevice3D` begin event **(no literal)** | vtable slot 16 (base), 19 (derived) | obtains the annotation object from `DAT_1462bc750->vtable[0xb0]`, `vtable[5](obj)` |
| `0x141cd1590` | `CDevice3D` set marker **(no literal)** | vtable slot 17/20 | `annotation->vtable[9](obj, 0, 0, 1)` |
| `0x141cd15b0` | `CDevice3D` end event **(no literal)** | vtable slot 18/21 | `annotation->vtable[6]()`, release |
| `0x141cd1600` | `CDevice3D` mip dimension helper **(no literal)** | slot 9 in the base vtable, slot 12 in both derived vtables | `switch(formatEnum)` → `size`, `size>>1`, `size-1`, `size/3`, `size/5`, `size/6`, `size/7`, `size>>3`, `size/9`, `size/10` |
| `0x141cd1730` | `CDevice3D` clear mode list | vtable slot 22 | frees the 0x30-byte entries at `+0x40` |
| `0x141cd17b0` | `CDevice3D` mode count | vtable slot 23 | `(end-begin)/0x30` |
| `0x141cd17e0` | `CDevice3D` insert mode (sorted by `+0x28`) | `0x141d45b80`, `0x141d22060` | — |
| `0x141d21ee0` | pack RGBA float→`0xAARRGGBB` **(no literal)** | vtable slot 22 of both derived vtables | helper |
| `0x141d21f60` | unpack `0xAARRGGBB`→RGBA float | vtable slot 23 | helper |
| `0x141d21fd0` | pack RGBA float→`R10G10B10A2` | vtable slot 24 | helper |

### 1.4 DXGI / adapter / window

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d07680` | adapter by index **(no literal)** | `0x141d08aa0`, `0x141d07980`, `0x141d45e50` | indexes the adapter vector built by `0x141d08d20`, `AddRef`s it |
| `0x141d07980` | "is D3D12 usable on adapter N" **(no literal)** | `CRenderEngine` device selection | `LoadLibraryA("d3d12.dll")`, `GetDesc1`, reject software adapter (`Flags & 2`), `D3D12CreateDevice(adapter, 0xc000, IID_ID3D12Device)` |
| `0x141d07b10` | `rd3d::CGPUInfo::DetermineFastestAdapter` | engine start-up | enumerates adapters, `GetDesc1`, `D3D11CreateDevice(adapter, …)` + 4-pass GPU benchmark, picks the fastest |
| `0x141d08aa0` | enumerate display modes **(no literal)** | `0x141d44780`, `0x141d1fea0` | `EnumOutputs(0)`, `GetDisplayModeList(format, 1, …)`, keeps unique `(width,height)` pairs |
| `0x141d0d6b0` | `rd3d::COutputWindow::Create` | engine start-up | `RegisterClassExW` + `CreateWindowExW` (`WS_OVERLAPPEDWINDOW` `0xcf0000`, or `0xca0000`, or `WS_POPUP|WS_VISIBLE` `0x80080000`), `ShowWindow`, `GetClientRect`, `AdjustWindowRect`, `SetWindowPos` |

### 1.5 D3D12 command objects

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d44390` | `rd3d::CFence12::Create` | `0x141d43e70`, `0x141d55e00` | `ID3D12Device::CreateFence(initial, 0, IID_ID3D12Fence, …)` |
| `0x141d43e70` | `rd3d::CCommandQueue12::Create` | `0x141d55a80` | type 0 = existing main queue (`device+0x208`); else `CreateCommandQueue(&{Type, 0, 0, 1}, IID_ID3D12CommandQueue, …)`; then `CFence12::Create` |
| `0x141d43980` | `rd3d::CCommandList12::Create` | `0x141d38e70` | `CreateCommandList(1, Type, allocator, 0, IID_ID3D12GraphicsCommandList, …)`, then `QI(ID3D12GraphicsCommandList2)`, then `QI(ID3D12CommandAllocator)` |
| `0x141d38570` | `rd3d::CCommandAllocatorPool12::GetNewCommandAllocator` | `0x141d56a60` and others | reuses (calls `Reset()`) or `CreateCommandAllocator(type, IID_ID3D12CommandAllocator, …)` |
| `0x141d55a80` | `rd3d::CCommandManager12::PreCreate` | `0x141d55e00` | 3 × `CCommandQueue12::Create` (types 0,1,2), 4 × 20 `CCommandAllocatorPool12`, residency manager |
| `0x141d55e00` | `rd3d::CCommandManager12::Create` | engine | 2 × `CFence12::Create(+0x558, 2)`, `(+0x590, 0)`; `CreateCommandSignature(&{ByteStride=0x14, 1 arg, DRAW, NodeMask=1}, 0, IID_ID3D12CommandSignature, +0x5d8)` |
| `0x141d56a60` | `CCommandManager12` execute **(no literal)** | frame submit | per list: `ID3D12GraphicsCommandList::Close()` (`+0x48`); then `ID3D12CommandQueue::ExecuteCommandLists(count, lists)` (`+0x50`); then `Signal(fence, value)` (`+0x70`); resets lists with `Reset(allocator, 0)` (`+0x50`) |

### 1.6 D3D12 descriptors / resources

| address | class::method | called from | notes |
|---|---|---|---|
| `0x141d5f960` | `rd3d::CDescriptorHeap12::Create` | `0x141d543d0` | `CreateDescriptorHeap` (`device+0x70`), `GetDescriptorHandleIncrementSize` (`+0x78`), `GetCPU/GPUDescriptorHandleForHeapStart` (`heap+0x48`/`+0x50`) |
| `0x141d6a830` | `rd3d::CCPUDescriptorPool12::AllocateCPUDescriptor` | many | CPU handle = `base + (index % count) * increment`; `ID3D12Device::CreateConstantBufferView(desc, handle)` (`+0x88`) |
| `0x141d5bbb0` / `0x141d5c270` | `rd3d::CPermanentGPUDescriptorPool12::AllocateGPUDescriptors` | — | GPU handle allocation + `CopyDescriptorsSimple` (`device+0xc0`) |
| `0x141d3aea0` / `0x141d3b220` | `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptor` | — | same, single descriptor |
| `0x141d397e0` / `0x141d39fb0` | `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptors` | — | batch form |
| `0x141d60be0` | `rd3d::CFrameBuffer12::Create` | `CFrameBuffer12` vtable slot 1, from `CreateFrameBuffers` | `swapchain->GetBuffer(i, IID_ID3D12Resource, …)`, RTV, and (if depth format ≠ 0) depth resource + DSV + 2 SRVs |
| `0x141d3e6e0` | `rd3d::CCommandContext12::CreateBuffer` | context vtable | `CreateCommittedResource(DEFAULT, BUFFER, COMMON)` |
| `0x141d3f8c0` | `rd3d::CCommandContext12::CreateTexture` | context vtable | `CreateCommittedResource(DEFAULT, TEXTURE2D, …)` with optional clear value |
| `0x141d5eb00` | `rd3d::CConstantBuffer12::CreateStaticConstantBuffer` | — | `CreateCommittedResource(DEFAULT, BUFFER, size rounded to 0x100)`, `GetGPUVirtualAddress` (`+0x58`), CBV |
| `0x141d69150` | `rd3d::CTexture12::CreateViews` | — | per-mip/per-slice SRV/UAV/RTV/DSV creation via `0x141d423b0` / `0x141d42600` |
| `0x141d639a0` | `rd3d::BufferResource12::Map` | — | if usage == 2 (dynamic): `ID3D12Resource::Map(0, NULL, &range)` (`+0x40`), advances the write pointer |
| `0x141d60150` / `0x141d60500` | `rd3d::CDynamicResourcePool12::Create` / `::Allocate` | — | `CreateCommittedResource(heap type from pool desc)`, `Map` for the dynamic ring |
| `0x141d669f0` / `0x141d66ee0` | `rd3d::CStaticResourcePool12::Create` / `::Allocate` | — | same shape, static pool |
| `0x141d38060` | `rd3d::CBreadcrumbBuffer12::Report` | crash handling | formats `"[%s, %s] '%s'\n"` / `"[%s, %s] Last started event: '%s'\n"` from the 0x1fd-entry ring |
| `0x141d6d640` | `rd3d::CommandQueueFenceHandle12::CommandQueueFenceHandle12` | — | TLS slot per queue, `CreateEventExW`, `TlsSetValue` |

---

## 2. Per-method detail (calls, constants, fields)

### 2.1 `rd3d::CDevice3D12::Create` — `0x141d44780`

```
undefined8 FUN_141d44780(longlong *this, longlong *cfg, ...)
  copy cfg[0..6] -> this+0x08 .. this+0x38        (config: format @+0x10, depth fmt @+0x14,
                                                   width @+0x18, height @+0x1c, hz @+0x20,
                                                   adapter index @+0x38)
  this+0x58 = this+0x58 (empty vector)            (display-mode list)
  FUN_141d08aa0(this+0x38 /*adapter idx*/, this+0x10 /*fmt*/, &this+0x58)
  if (*(char*)(this+0x3d)) FUN_141df2720()        (agsInitialize)
  CreateDXGIFactory1(IID_IDXGIFactory2, &this+0xb0)      [DAT_144ec9ff8, 2 args]
      fail -> return 0x4b1 (1201), log "CreateDXGIFactory failed!"
  if (!CreateDevice(this, (int)this[7])) return 0x4b5
  /* main DIRECT queue */
  D3D12_COMMAND_QUEUE_DESC d = { Type=0 (DIRECT), Priority=0, Flags=0, NodeMask=1 };
  device->CreateCommandQueue(&d, IID_ID3D12CommandQueue, &this+0x208)   [device vtable +0x40]
      fail -> return 0x4bb
  this->vtable[26](this)                          (enumerate MSAA modes)
  if (!SetupSwapChain(this)) return 0x4b7
  QueryVideoMemoryInfo(this)                      (0x141d46580)
  *(byte*)(this+0x320) &= ~1
  D3D12_FEATURE_DATA_ARCHITECTURE a;              /* size 0x3c */
  device->CheckFeatureSupport(0 /*ARCHITECTURE*/, &a, 0x3c)              [device +0x68]
  *(byte*)(this+0x320) = (*(byte*)(this+0x320) & ~1) | ((a.word @+0x8 >> 1) & 1)
  return 0
```

Return codes are the engine's own HRESULT-like ids: `0x4b1`, `0x4b5`, `0x4b7`, `0x4bb`.

### 2.2 `rd3d::CDevice3D12::CreateDevice` — `0x141d45e50`

```
if (this+0xb8 != 0 || this+0x1f8 != 0) return 0;
adapter = GetAdapterByIndex((int)this[7]);           /* 0x141d07680 */
if (!adapter) return 0;
adapter->GetDesc1((DXGI_ADAPTER_DESC1*)(this+0xc0)); /* vtable +0x50, 0x130 bytes */
*(uint*)(this+0x200) = 0xC000;                       /* D3D_FEATURE_LEVEL_12_0 */
hr = D3D12CreateDevice(adapter, 0xC000, &IID_ID3D12Device /*0x1451f5840*/, &device);
if (hr != 0) { adapter->Release(); return 0; }
hr = adapter->QueryInterface(&IID_IDXGIAdapter3 /*0x1451f38a8*/, &this+0xb8);
if (hr != 0) { adapter->Release(); device->Release(); return 0; }
adapter->Release();
*(ID3D12Device**)(this+0x1f8) = device;
/* log: WideCharToMultiByte(CP_UTF8, 0, desc, -1, NULL, 0, NULL, NULL) then the real call */
```

* `IID_ID3D12Device` = `189819f1-1db6-4b57-be54-1821339b85f7` (bytes at `0x1451f5840`).
* `IID_IDXGIAdapter3` = `645967a4-1392-4310-a798-8053ce3e93fd` (bytes at `0x1451f38a8`).
* No feature-level fallback: `0xC000` is the only level tried anywhere in the binary
  (`D3D12CreateDevice` has exactly two call sites: `0x141d45ecf` and `0x141d07a39`, both `0xc000`).

### 2.3 `rd3d::CDevice3D12::SetupSwapChain` — `0x141d461d0`

Fills a `DXGI_SWAP_CHAIN_DESC1` in place at `this+0x210` (the object is zeroed, so unwritten
fields stay 0) and a `DXGI_SWAP_CHAIN_FULLSCREEN_DESC` at `this+0x240`, then calls
`IDXGIFactory2::CreateSwapChainForHwnd` (factory vtable `+0x78`).

| offset | field | value |
|---|---|---|
| `+0x210` | `Width` | `this+0x18` |
| `+0x214` | `Height` | `this+0x1c` |
| `+0x218` | `Format` | `(&DAT_1451f5920)[*(int*)(this+0x10)]` |
| `+0x21c` | `Stereo` | `0` |
| `+0x220` | `SampleDesc.Count` | `1` |
| `+0x224` | `SampleDesc.Quality` | `0` |
| `+0x228` | `BufferUsage` | `0x20` = `DXGI_USAGE_RENDER_TARGET_OUTPUT` |
| `+0x22c` | `BufferCount` | `2` |
| `+0x230` | `Scaling` | `0` = `DXGI_SCALING_STRETCH` |
| `+0x234` | `SwapEffect` | `4` = `DXGI_SWAP_EFFECT_FLIP_DISCARD` |
| `+0x238` | `AlphaMode` | `3` = `DXGI_ALPHA_MODE_IGNORE` |
| `+0x23c` | `Flags` | `2` = `DXGI_SWAP_CHAIN_FLAG_ALLOW_MODE_SWITCH` |
| `+0x240` | `Fullscreen.RefreshRate.Numerator` | `this+0x20` |
| `+0x244` | `Fullscreen.RefreshRate.Denominator` | `1` |
| `+0x248` | `Fullscreen.ScanlineOrdering` | `0` = `UNSPECIFIED` |
| `+0x24c` | `Fullscreen.Scaling` | `0` = `UNSPECIFIED` |
| `+0x250` | `Fullscreen.Windowed` | `1`, later overwritten with `!(settingsFlags & 0x10002) == 0x10002` |

Call: `factory->CreateSwapChainForHwnd(pDevice = *(this+0x208), hWnd = settings->vtable[1](),
&desc1 = this+0x210, &fullscreen = this+0x240, pRestrictToOutput = NULL,
ppSwapChain = this+0x258)`.
Then `factory->MakeWindowAssociation(hWnd, 7)` (vtable `+0x40`; 7 =
`DXGI_MWA_NO_WINDOW_CHANGES|DXGI_MWA_NO_ALT_ENTER|DXGI_MWA_NO_PRINT_SCREEN`).
Then `*(uint*)(this+0x250) = (settingsFlags & 0x10002) != 0x10002` (windowed flag),
`*(int*)(this+0x260) = settings[0xe]` (frame latency), `*(uint*)(this+0x324) = 0`.

### 2.4 `rd3d::CDevice3D12::Reset` — `0x141d44ef0`

```
CDevice3D::Reset(this)                     /* 0x141cd0f40, copies width/height from settings */
if (*(this+0x80)) ((obj*)*(this+0x80))->vtable[0x30]();   /* stop the annotation object */
this->vtable[18](this)                     /* release the 2 framebuffers (0x141d45b10) */
if (!SetupSwapChain(this)) -> log, return 0
if (!*(this+0x258)) -> log, return 0
swapchain->ResizeBuffers(2, this+0x18 /*w*/, this+0x1c /*h*/,
                         (&DAT_1451f5920)[*(int*)(this+0x10)], 0)     /* vtable +0x68 */
this->vtable[17](this)                     /* CreateFrameBuffers (0x141d45900) */
if (*(this+0x80)) ((obj*)*(this+0x80))->vtable[0x28]();
return 1;
```

### 2.5 `rd3d::CDevice3D12::CreateFrameBuffers` — `0x141d45900`

```
for (i = 0; i < 2; i++)
    fb = (CFrameBuffer12*)(this + 0x2a8 + i*0x38);
    if (!fb->vtable[1](fb, i)) { log; return 0; }
return 1;
```

`CFrameBuffer12` is a 0x38-byte object embedded twice in the device.

### 2.6 `rd3d::CDevice3D12` Present — `0x141d453d0` **(no literal)**

```
frame      = (*(uint*)(this+0x74) + 1) % *(uint*)(this+0x70);
*(uint*)(this+0x74) = frame;
if (!*(this+0x258)) return;
*(uint*)(this+0x328) = (*(uint*)(this+0x328) - 1) & 1;
*(uint*)(this+0x324) = (*(uint*)(this+0x324) - 1) & 1;
hr = swapchain->Present(*(uint*)(DAT_1462bc5e8+0x70), 0);        /* vtable +0x40 */
if (hr < 0) this->vtable[7](this);
adapter3 = *(void**)(this+0xb8);                  /* IDXGIAdapter3 */
adapter3->QueryVideoMemoryInfo(0, 0, this+0x268); /* vtable +0x70, LOCAL */
adapter3->QueryVideoMemoryInfo(0, 1, this+0x288); /* vtable +0x70, NON_LOCAL */
```

`this+0x70` = number of back buffers (2), `this+0x74` = rotating frame index,
`this+0x324` = present index used by `Reset`/`SetupSwapChain`.

### 2.7 `rd3d::CFence12::Create` — `0x141d44390`

```
*(uint*)fence = type;
hr = device->CreateFence(*(uint*)(fence+4) /*InitialValue*/, 0 /*Flags*/,
                         &IID_ID3D12Fence /*0x1451f3c68*/, fence+2);   /* device +0x120 */
if (hr) log, return 0;
*(uint64*)(fence+6) = *(uint64*)(fence+4);      /* last signalled value */
*(uint64*)(fence+8) = *(uint64*)(fence+6) + 1;  /* next value */
```

### 2.8 `rd3d::CCommandQueue12::Create` — `0x141d43e70`

```
*(int*)q = type;
if (type == 0) {                       /* reuse the device's main queue */
    q->queue = *(void**)(device + 0x208);
    q->queue->AddRef();
} else {
    D3D12_COMMAND_QUEUE_DESC d;
    d.Type     = (&DAT_1451f3c88)[type];   /* 0 -> DIRECT(0), 1 -> COMPUTE(2), 2 -> COPY(3) */
    d.Priority = 0;
    d.Flags    = 0;
    d.NodeMask = 1;
    device->CreateCommandQueue(&d, &IID_ID3D12CommandQueue /*0x1451f3c78*/, &q->queue);  /* +0x40 */
}
CFence12::Create(&q->fence, type);
```

### 2.9 `rd3d::CCommandList12::Create` — `0x141d43980`

```
*(int*)list = type;
hr = device->CreateCommandList(1 /*NodeMask*/, (&DAT_1451f3fa0)[type] /*Type*/,
                               allocator, NULL /*pInitialState*/,
                               &IID_ID3D12GraphicsCommandList /*0x1451f3b18*/,
                               &list->cmdList);                       /* device +0x60 */
list->cmdList->QueryInterface(&IID_ID3D12GraphicsCommandList2 /*0x1451f3b28*/, &list+4);
list->cmdList->QueryInterface(&IID_ID3D12CommandAllocator  /*0x1451f3b38*/, &list+6);
```

Type table `0x1451f3fa0` = `{0, 1, 2, 3}` (DIRECT, BUNDLE, COMPUTE, COPY) — engine index 0..2 is
used by the callers (DIRECT/COMPUTE/COPY).

### 2.10 `rd3d::CCommandManager12::Create` — `0x141d55e00`

```
if (!FUN_141e53060()) return 0;
CFence12::Create(this+0x558, 2);      /* frame fence */
CFence12::Create(this+0x590, 0);      /* submit fence */
D3D12_INDIRECT_ARGUMENT_DESC arg = { Type = 1 /*DRAW*/ };
D3D12_COMMAND_SIGNATURE_DESC sig = { ByteStride = 0x14, NumArgumentDescs = 1,
                                     pArgumentDescs = &arg, NodeMask = 1 };
device->CreateCommandSignature(&sig, NULL, &IID_ID3D12CommandSignature /*0x1451f3488*/,
                               &this+0x5d8);                           /* device +0x148 */
```

### 2.11 `CCommandManager12` execute — `0x141d56a60` **(no literal)**

```
for each cmdList in the batch:
    cmdList->vtable[0x210](cmdList);                     /* engine bookkeeping */
    if (cmdList->breadcrumb)   FUN_141d382d0(...);
    if (cmdList->pendingFence) FUN_141d824d0();
    if (cmdList->cmdList)      cmdList->cmdList->Close();          /* ID3D12GraphicsCommandList +0x48 */
    if (cmdList->submitCount)  push (queue, fence) onto the submit vectors;
queue->ExecuteCommandLists(n, ppCommandLists);                      /* +0x50 */
queue->Signal(fence, value);                                        /* +0x70 */
for each cmdList: cmdList->cmdList->Reset(newAllocator, NULL);      /* +0x50 */
```

A second variant in the same function (the per-list path that also binds descriptor heaps)
calls `SetDescriptorHeaps(2, …)` at `+0xe0` and `Reset(allocator, NULL)` at `+0x50`.

`ID3D12CommandQueue::ExecuteCommandLists` is at vtable `+0x50` and
`ID3D12CommandQueue::Signal` at `+0x70` (both confirmed by the two call sites in this function).

### 2.12 `rd3d::CDescriptorHeap12::Create` — `0x141d5f960`

```
D3D12_DESCRIPTOR_HEAP_DESC d;
d.Type           = engDesc[1];
d.NumDescriptors = engDesc[3];
d.Flags          = engDesc[2];
d.NodeMask       = 1;
device->CreateDescriptorHeap(&d, &IID_ID3D12DescriptorHeap /*0x1451f2788*/, heap+2); /* +0x70 */
*(uint*)(heap+3) = device->GetDescriptorHandleIncrementSize(d.Type);                 /* +0x78 */
heap->cpuHandle = heap->vtable[0x48](heap);   /* GetCPUDescriptorHandleForHeapStart */
heap->gpuHandle = heap->vtable[0x50](heap);   /* GetGPUDescriptorHandleForHeapStart */
```

The engine's own descriptor struct (copied to `heap+0..0xc`) is `{?, Type, Flags, NumDescriptors}`.

### 2.13 `rd3d::CFrameBuffer12::Create` — `0x141d60be0`

```
hr = swapchain->GetBuffer(bufferIndex, &IID_ID3D12Resource /*0x1451f4160*/, &fb->tex);  /* +0x48 */
if (hr) log, return 0;

/* render-target view */
D3D12_RENDER_TARGET_VIEW_DESC rtv = { Format = (&DAT_1451f5920)[fmt],
                                      ViewDimension = 4 /*TEXTURE2D*/, {MipSlice=0,PlaneSlice=0} };
FUN_141d6b300(ctx, fb->tex, &rtv, &fb->rtv);          /* device->CreateRenderTargetView */

if (*(int*)(device+0x14) == 0) return 1;              /* no depth format configured */

/* depth resource */
D3D12_RESOURCE_DESC d;
d.Dimension          = 3;    /* TEXTURE2D */
d.Alignment          = 0;
d.Width              = device+0x18;
d.Height             = device+0x1c;
d.DepthOrArraySize   = 1; d.MipLevels = 1; d.Format = 0;   /* written as one qword 0x10001 */
d.Format             = (&DAT_1451f5860)[depthFmt];         /* typeless variant */
d.SampleDesc.Count   = 1; d.SampleDesc.Quality = 0;
d.Layout             = 0;    /* D3D12_TEXTURE_LAYOUT_UNKNOWN */
d.Flags              = 2;    /* D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL */
D3D12_HEAP_PROPERTIES hp = { Type=1 /*DEFAULT*/, CPUPageProperty=0, MemoryPoolPreference=0,
                             CreationNodeMask=1, VisibleNodeMask=1 };
D3D12_CLEAR_VALUE cv = { Format = (&DAT_1451f5920)[depthFmt],
                         DepthStencil = { Depth = 1.0f, Stencil = 0 } };
device->CreateCommittedResource(&hp, 0, &d, 0x10 /*DEPTH_WRITE*/, &cv,
                                &IID_ID3D12Resource, &fb->depthTex);        /* +0xd8 */

/* depth-stencil view */
D3D12_DEPTH_STENCIL_VIEW_DESC dsv = { Format = (&DAT_1451f5920)[depthFmt],
                                      ViewDimension = 3 /*TEXTURE2D*/, … };
FUN_141d6b570(ctx, fb->depthTex, &dsv, &fb->dsv);

/* shader-resource views (depth as texture, and a second format) */
D3D12_SHADER_RESOURCE_VIEW_DESC srv = { Format = (&DAT_1451f5a38)[depthFmt],
                                        ViewDimension = 4 /*TEXTURE2D*/,
                                        Shader4ComponentMapping = 0x1688,
                                        Texture2D = { MostDetailedMip=0, MipLevels=1, … } };
FUN_141d6aa90(ctx, fb->depthTex, &srv, &fb->srv0);
alt = (&DAT_1451f59d8)[depthFmt];
if (alt != 0) FUN_141d6aa90(ctx, fb->depthTex, &srv(alt), &fb->srv1);
```

`fb->tex` at `+0x8`, `rtv` at `+0x10`, `depthTex` at `+0x18`, `dsv` at `+0x20`,
`srv0` at `+0x28`, `srv1` at `+0x30` — the 0x38-byte object matches the stride used by
`CreateFrameBuffers`.

### 2.14 `rd3d::CCommandContext12::CreateBuffer` — `0x141d3e6e0`

```
D3D12_HEAP_PROPERTIES hp = { Type=1 /*DEFAULT*/, 0, 0, 1, 1 };
D3D12_RESOURCE_DESC d;
d.Dimension = 1 /*BUFFER*/; d.Alignment = 0; d.Width = size; d.Height = 1;
d.DepthOrArraySize = 1; d.MipLevels = 1; d.Format = 0 /*UNKNOWN*/;
d.SampleDesc = {1,0}; d.Layout = 1 /*ROW_MAJOR*/;
d.Flags = (flags & 0x200) ? 4 /*ALLOW_UNORDERED_ACCESS*/ : 0;
device->CreateCommittedResource(&hp, 0, &d, 0 /*COMMON*/, NULL,
                                &IID_ID3D12Resource, &res);            /* +0xd8 */
wrapper->vtable[0x50](wrapper, res, 0, flags | 4, 0);
```

### 2.15 `rd3d::CCommandContext12::CreateTexture` — `0x141d3f8c0`

`CreateCommittedResource(DEFAULT heap, D3D12_RESOURCE_DESC{TEXTURE2D, w, h, depth/array,
mips, format, sample}, InitialState, optional pOptimizedClearValue, IID_ID3D12Resource)`.
Engine flags in `param_9`: bit `0x8` → clear colour supplied (or engine default
`DAT_1462bc5e0+0x24..0x30`), bit `0x10` → clear value from `param_13`/`param_14`,
bit `0x40` → `NodeMask = *(uint*)(device+0x318)`, bit `0x200` → `Flags |= 4` (UAV).

### 2.16 `rd3d::CConstantBuffer12::CreateStaticConstantBuffer` — `0x141d5eb00`

```
if (*out != 0 || *out2 != 0) return 0;
D3D12_RESOURCE_DESC d = BUFFER, Width = (size + 0xff) & ~0xff, Height=1,
                        DepthOrArraySize=1, MipLevels=1, Format=0,
                        SampleDesc={1,0}, Layout=ROW_MAJOR, Flags=0;
CreateCommittedResource(DEFAULT, 0, &d, 0 /*COMMON*/, NULL, IID_ID3D12Resource, &res);
va = res->GetGPUVirtualAddress();                 /* ID3D12Resource +0x58 */
FUN_141d6a830(threadCtx, &va, &out2);             /* CBV into the CPU descriptor pool */
```

### 2.17 `rd3d::CTexture12::CreateViews` — `0x141d69150`

Uses `this+0xbc` bit `0x8` (SRV set) and bit `0x4` (UAV set), plus `this+0x188`
("force all views"): for each mip (`this+0xb8 & 0x3ff`) and each array slice
(`this+0xb0` for TEXTURE1D/2D, `this+0xb2` for 3D/cube) it calls `FUN_141d423b0`
(SRV/UAV) or `FUN_141d42600` (RTV/DSV), storing handles in the vectors at `this+0x148`
(SRV/UAV) and `this+0x160` (RTV/DSV).

### 2.18 `rd3d::BufferResource12::Map` — `0x141d639a0`

```
if (*(int*)(res+4) != 2) return;                  /* only dynamic (usage 2) buffers */
if (!res->resource) return;
D3D12_RANGE r = { Begin = *(uint*)(res+0x10),
                  End   = *(uint*)(res+0x10) + *(uint*)(res+0x14) };
hr = res->resource->Map(0, &r, &res->ptr);        /* ID3D12Resource +0x40 */
if (hr == 0) res->ptr += r.Begin;
```

---

## 3. D3D12 / DXGI state actually used

### 3.1 Device

| item | value | evidence |
|---|---|---|
| feature level requested | `D3D_FEATURE_LEVEL_12_0` = `0xC000` (only level ever tried) | `0x141d45ecf`, `0x141d07a39` |
| device IID | `IID_ID3D12Device` `189819f1-1db6-4b57-be54-1821339b85f7` | `0x1451f5840` |
| adapter interface kept | `IID_IDXGIAdapter3` `645967a4-1392-4310-a798-8053ce3e93fd` | `0x1451f38a8` |
| debug interface | `IID_ID3D12DebugDevice1` `a9b71770-d099-4a65-a698-3dee10020f88`, `ReportLiveDeviceObjects(7)` in the destructor | `0x1451f3b48`, `0x141d44d10` |
| feature query at init | `CheckFeatureSupport(0 = ARCHITECTURE, …, 0x3c)` | `0x141d44780` |
| feature query for MSAA | `CheckFeatureSupport(4 = MULTISAMPLE_QUALITY_LEVELS, …)` | `0x141d45b80` |
| D3D11 feature level | `D3D_FEATURE_LEVEL_11_0` = `0xB000` requested, `>= 0xB000` enforced | `0x141d20581`, `0x141d1fea0` |

### 3.2 DXGI factory / adapter / output

| item | value |
|---|---|
| factory creation (D3D12) | `CreateDXGIFactory1(IID_IDXGIFactory2, &factory)` — 2 arguments, IID `50c83a1c-e072-4c48-87b0-3630fa36a6d0` |
| factory creation (D3D11) | `CreateDXGIFactory(IID_IDXGIFactory, &factory)` — IID `7b7166ec-21c7-44ae-b21a-e2f1d1e4ae72` |
| adapter enumeration | `IDXGIFactory::EnumAdapters(index, &adapter)` (`factory+0x38`) in `CDevice3D11::GetAdapter`; the D3D12 paths use the shared adapter-list builder `0x141d08d20` (referenced, not decompiled) |
| adapter description | `IDXGIAdapter::GetDesc` (`+0x40`, `DXGI_ADAPTER_DESC`) in D3D11 and in `0x141d07980`; `IDXGIAdapter1::GetDesc1` (`+0x50`, `DXGI_ADAPTER_DESC1`) in `CDevice3D12::CreateDevice` and in `DetermineFastestAdapter` |
| software-adapter rejection | `DXGI_ADAPTER_DESC1.Flags & 2` (`DXGI_ADAPTER_FLAG_SOFTWARE`) → skip |
| output | `IDXGIAdapter::EnumOutputs(0, &output)` then `IDXGIOutput::GetDisplayModeList(format, 1 /*INTERLACED*/, &n, NULL/ptr)` |
| window association | `IDXGIFactory::MakeWindowAssociation(hwnd, 7)` (both APIs) |
| fullscreen toggle (D3D11) | `IDXGISwapChain::SetFullscreenState(TRUE, NULL)` (`+0x50`) when settings say fullscreen and the mode differs |
| video memory | `IDXGIAdapter3::QueryVideoMemoryInfo(0, 0 /*LOCAL*/, &this+0x268)` and `(0, 1 /*NON_LOCAL*/, &this+0x288)` |

### 3.3 Swap chain

| field | D3D12 (`DXGI_SWAP_CHAIN_DESC1`) | D3D11 (`DXGI_SWAP_CHAIN_DESC`) |
|---|---|---|
| Width / Height | settings (`this+0x18`/`+0x1c`) | same |
| Format | `formatTable[settingsFormatIndex]` | same |
| RefreshRate | `{settingsHz, 1}` (fullscreen desc only) | `{settingsHz, 1}` |
| ScanlineOrdering | `UNSPECIFIED (0)` | `UNSPECIFIED (0)` |
| Scaling | `STRETCH (0)` | `UNSPECIFIED (0)` |
| SampleDesc | `{1, 0}` | **not written** (see §5) |
| BufferUsage | `0x20 RENDER_TARGET_OUTPUT` | `0x20` |
| BufferCount | `2` | `2` |
| OutputWindow | — | `settings->vtable[1]()` (HWND) |
| Windowed | `!(flags & 0x10002)` | `1` (then possibly fullscreen via `SetFullscreenState`) |
| SwapEffect | `4 FLIP_DISCARD` | `0 DISCARD` |
| AlphaMode | `3 IGNORE` | — |
| Flags | `2 ALLOW_MODE_SWITCH` | `2 ALLOW_MODE_SWITCH` |
| creation call | `IDXGIFactory2::CreateSwapChainForHwnd(pDevice=command queue, hWnd, …)` | `IDXGIFactory::CreateSwapChain(pDevice, &desc, &swapchain)` |
| resize | `ResizeBuffers(2, w, h, fmt, 0)` | `ResizeBuffers(2, w, h, fmt, 0)` |
| present | `Present(settings+0x70, 0)` | `Present(settings+0x70, 0)` |

### 3.4 Command objects

| item | value |
|---|---|
| main queue | `D3D12_COMMAND_QUEUE_DESC{ Type = DIRECT(0), Priority = 0, Flags = 0, NodeMask = 1 }` created in `Create`, stored at `device+0x208` |
| queue types | engine index 0/1/2 → `DIRECT(0)` / `COMPUTE(2)` / `COPY(3)` (table `0x1451f3c88`) |
| command lists | `CreateCommandList(NodeMask=1, Type, allocator, pInitialState=NULL, IID_ID3D12GraphicsCommandList)`; type table `0x1451f3fa0 = {0,1,2,3}` |
| command list QI | `ID3D12GraphicsCommandList2` `38c3e585-ff17-412c-9150-4fc6f9d72a28`, and `ID3D12CommandAllocator` `102ca951-311b-4b01-b11f-ecb83e061b37` |
| allocators | `CreateCommandAllocator(Type, IID_ID3D12CommandAllocator)`; recycled with `ID3D12CommandAllocator::Reset()` (`+0x40`) |
| submit | `ID3D12GraphicsCommandList::Close()` (`+0x48`) → `ID3D12CommandQueue::ExecuteCommandLists(n, lists)` (`+0x50`) → `ID3D12CommandQueue::Signal(fence, value)` (`+0x70`) → `Reset(allocator, NULL)` (`+0x50`) |
| fences | `CreateFence(initialValue, 0 /*NONE*/, IID_ID3D12Fence)`; `ID3D12Fence` = `0a753dcf-c4d8-4b91-adf6-be5a60d95a76` |
| command signature | `ByteStride = 0x14`, 1 argument, `D3D12_INDIRECT_ARGUMENT_TYPE_DRAW = 1`, `NodeMask = 1` |

### 3.5 Descriptors

| item | value |
|---|---|
| heap creation | `CreateDescriptorHeap(&{Type=eng[1], NumDescriptors=eng[3], Flags=eng[2], NodeMask=1}, IID_ID3D12DescriptorHeap)` |
| heap increment | `GetDescriptorHandleIncrementSize(Type)` |
| handle starts | `GetCPUDescriptorHandleForHeapStart` (`+0x48`), `GetGPUDescriptorHandleForHeapStart` (`+0x50`) |
| copy | `ID3D12Device::CopyDescriptorsSimple(n, dst, src, type)` (`device+0xc0`) |
| views written by the CPU pool | `CreateConstantBufferView` (`device+0x88`) |
| descriptor heap **types** actually used | NOT FOUND — the type comes from the engine descriptor (`engDesc[1]`), no constant in the device layer |

### 3.6 Resources

| item | value |
|---|---|
| allocation API | `ID3D12Device::CreateCommittedResource` (`device+0xd8`) — **only** committed resources; no `CreateHeap`/`CreatePlacedResource`/`CreateReservedResource` call in any device-layer function |
| heap properties | always `Type = D3D12_HEAP_TYPE_DEFAULT (1)`, `CPUPageProperty = 0`, `MemoryPoolPreference = 0`, `CreationNodeMask = 1`, `VisibleNodeMask = 1` (pools pass the heap type/initial state through from their descriptor) |
| buffer desc | `Dimension=BUFFER(1)`, `Width=size` (constant buffers rounded up to `0x100`), `Height=1`, `DepthOrArraySize=1`, `MipLevels=1`, `Format=UNKNOWN(0)`, `SampleDesc={1,0}`, `Layout=ROW_MAJOR(1)` |
| buffer flags | `0`, or `ALLOW_UNORDERED_ACCESS(4)` when the engine flag bit `0x200` is set |
| buffer initial state | `COMMON(0)` |
| texture desc | `Dimension=TEXTURE2D(3)`, `Alignment=0`, `Width/Height` from the device, `DepthOrArraySize=1`, `MipLevels=1`, `Format` from the format table, `SampleDesc={1,0}`, `Layout=UNKNOWN(0)` |
| depth resource | typeless format from table `0x1451f5860` (`R16_TYPELESS`, `R24G8_TYPELESS`, `R32G8X24_TYPELESS`, `R32_TYPELESS`), `Flags = ALLOW_DEPTH_STENCIL(2)`, initial state `DEPTH_WRITE(0x10)` |
| depth clear | `D3D12_CLEAR_VALUE{ Format = typed depth format, Depth = 1.0f, Stencil = 0 }` |
| views | `RTV_DIMENSION_TEXTURE2D = 4`, `DSV_DIMENSION_TEXTURE2D = 3`, `SRV_DIMENSION_TEXTURE2D = 4`, SRV `Shader4ComponentMapping = 0x1688` (default) |
| mapping | `ID3D12Resource::Map(0, &range, &ptr)` only for `usage == 2` (dynamic) buffers; `GetGPUVirtualAddress` (`+0x58`) for static constant buffers |
| barriers | NOT FOUND in the device layer (no `ResourceBarrier` call in any of the 97 functions) |

### 3.7 Engine format enum → `DXGI_FORMAT` (table at `0x1451f5920`, 45 entries)

| idx | DXGI_FORMAT | idx | DXGI_FORMAT | idx | DXGI_FORMAT |
|---|---|---|---|---|---|
| 0 | `UNKNOWN` (0) | 15 | `R24_UNORM_X8_TYPELESS` (46) | 30 | `R32G32B32A32_UINT` (3) |
| 1 | `D16_UNORM` (55) | 16 | `R8_UINT` (62) | 31 | `R10G10B10A2_UNORM` (24) |
| 2 | `D24_UNORM_S8_UINT` (45) | 17 | `R16_UNORM` (56) | 32 | `R11G11B10_FLOAT` (26) |
| 3 | `D32_FLOAT_S8X24_UINT` (20) | 18 | `R16_FLOAT` (54) | 33 | `BC1_UNORM` (71) |
| 4 | `D32_FLOAT` (40) | 19 | `R16_UINT` (57) | 34 | `BC1_UNORM_SRGB` (72) |
| 5 | `B8G8R8X8_UNORM` (88) | 20 | `R32_FLOAT` (41) | 35 | `BC2_UNORM` (74) |
| 6 | `R8G8B8A8_UNORM` (28) | 21 | `R32_UINT` (42) | 36 | `BC2_UNORM_SRGB` (75) |
| 7 | `R8G8B8A8_SNORM` (31) | 22 | `R16G16_FLOAT` (34) | 37 | `BC3_UNORM` (77) |
| 8 | `R8G8B8A8_UNORM_SRGB` (29) | 23 | `R32G32_FLOAT` (16) | 38 | `BC3_UNORM_SRGB` (78) |
| 9 | `B8G8R8A8_UNORM` (87) | 24 | `R32G32_UINT` (17) | 39 | `BC4_UNORM` (80) |
| 10 | `A8_UNORM` (65) | 25 | `R32G32B32_FLOAT` (6) | 40 | `BC5_UNORM` (83) |
| 11 | `R8_UNORM` (61) | 26 | `R32G32B32_UINT` (7) | 41 | `BC6H_UF16` (95) |
| 12 | `R8G8_UNORM` (49) | 27 | `R16G16B16A16_FLOAT` (10) | 42 | `BC6H_SF16` (96) |
| 13 | `B8G8R8X8_UNORM` (88) | 28 | `R16G16B16A16_UINT` (12) | 43 | `BC7_UNORM` (98) |
| 14 | `B5G6R5_UNORM` (85) | 29 | `R32G32B32A32_FLOAT` (2) | 44 | `BC7_UNORM_SRGB` (99) |

Typeless table at `0x1451f5860` (used for depth resources):
`{UNKNOWN, R16_TYPELESS(53), R24G8_TYPELESS(44), R32G8X24_TYPELESS(19), R32_TYPELESS(39),
R8G8B8A8_TYPELESS(27), R8G8B8A8_TYPELESS(27), R8G8B8A8_TYPELESS(27)}`.
The DSV table `0x1451f59d8` and SRV table `0x1451f5a38`/`0x1451f5a20` are indexed the same way.

### 3.8 Object layouts (verified offsets)

`CDevice3D12` (0x330 bytes):

```
+0x00 vftable (0x1451f3b70)
+0x08..0x38 config copy        +0x10 format idx, +0x14 depth fmt idx,
                               +0x18 width, +0x1c height, +0x20 refresh Hz,
                               +0x38 adapter index, +0x3d AGS flag
+0x40..0x50 vector<mode 0x30>  (supported MSAA modes)
+0x58..0x68 vector<mode>       (display modes)
+0x78     engine object (released through vtable[0])
+0x88..0xa0 std::wstring        (device/adapter description used in crash text)
+0xb0     IDXGIFactory2*
+0xb8     IDXGIAdapter3*
+0xc0     DXGI_ADAPTER_DESC1 (0x130)
+0x1f8    ID3D12Device*
+0x200    D3D_FEATURE_LEVEL (0xC000)
+0x208    ID3D12CommandQueue*  (main DIRECT queue)
+0x210..0x23f DXGI_SWAP_CHAIN_DESC1
+0x240..0x253 DXGI_SWAP_CHAIN_FULLSCREEN_DESC (0x250 = Windowed)
+0x258    IDXGISwapChain*
+0x260    frame-latency setting
+0x268    DXGI_QUERY_VIDEO_MEMORY_INFO local     (0x20)
+0x288    DXGI_QUERY_VIDEO_MEMORY_INFO non-local (0x20)
+0x2a8    CFrameBuffer12[0] (0x38)
+0x2e0    CFrameBuffer12[1] (0x38)
+0x318    selected sample count      +0x31c selected quality
+0x320    capability bits           +0x324 present index
+0x328    frame parity
```

`CDevice3D11` (0x300 bytes):

```
+0x00 vftable (0x1451f5210)
+0x08..0x38 config copy (same layout as D3D12)
+0x40..0x50 vector<mode 0x30>   (supported MSAA modes)
+0x70     back-buffer count (1)
+0x78     engine object
+0x80     annotation/debug object (vtable +0x28/+0x30/+0x48)
+0xa8     IDXGIFactory*
+0xb0     ID3D11Device*
+0xb8     ID3D11DeviceContext*
+0x120    D3D_FEATURE_LEVEL
+0x128    IDXGIAdapter*
+0x130    DXGI_ADAPTER_DESC (0x130)
+0x260..0x2a3 DXGI_SWAP_CHAIN_DESC
+0x2a8    IDXGISwapChain*
+0x2b0    embedded context/annotation object
+0x2e8    ID3DUserDefinedAnnotation*
+0x2f0    selected sample count      +0x2f4 selected quality
+0x2f8    capability bits
```

---

## 4. GUIDs / IIDs actually referenced by the device layer

| address | GUID | identity |
|---|---|---|
| `0x1451f5840` | `189819f1-1db6-4b57-be54-1821339b85f7` | `IID_ID3D12Device` |
| `0x1451f38a8` | `645967a4-1392-4310-a798-8053ce3e93fd` | `IID_IDXGIAdapter3` |
| `0x1451f3b48` | `a9b71770-d099-4a65-a698-3dee10020f88` | `IID_ID3D12DebugDevice1` |
| `0x1451f3b58` | `50c83a1c-e072-4c48-87b0-3630fa36a6d0` | `IID_IDXGIFactory2` (also the CDevice3D12 class descriptor head) |
| `0x1451f3b18` | `5b160d0f-ac1b-4185-8ba8-b3ae42a5a455` | `IID_ID3D12GraphicsCommandList` |
| `0x1451f3b28` | `38c3e585-ff17-412c-9150-4fc6f9d72a28` | `IID_ID3D12GraphicsCommandList2` |
| `0x1451f3b38` | `102ca951-311b-4b01-b11f-ecb83e061b37` | `IID_ID3D12CommandAllocator` |
| `0x1451f3c68` | `0a753dcf-c4d8-4b91-adf6-be5a60d95a76` | `IID_ID3D12Fence` |
| `0x1451f3c78` | `0ec870a6-5d7e-4c22-8cfc-5baae07616ed` | `IID_ID3D12CommandQueue` |
| `0x1451f3cf8` | `6102dee4-af59-4b09-b999-b44d73f09b24` | `IID_ID3D12CommandAllocator` |
| `0x1451f4160` | `696442be-a72e-4059-bc79-5b5c98040fad` | `IID_ID3D12Resource` |
| `0x1451f2788` | `8efb471d-616c-4f49-90f7-127bb763fa51` | `IID_ID3D12DescriptorHeap` |
| `0x1451f3488` | `c36a797c-ec80-4f0a-8985-a7b2475082d1` | `IID_ID3D12CommandSignature` |
| `0x1451f5340` | `b2daad8b-03d4-4dbf-95eb-32ab4b63d0ab` | `IID_ID3DUserDefinedAnnotation` |
| `0x1451f5350` | `7b7166ec-21c7-44ae-b21a-e2f1d1e4ae72` | `IID_IDXGIFactory` |
| `0x145043880` | `429b8c22-9188-4b0c-8742-acb0bf85c200` | `WKPDID_D3DDebugObjectName` |
| `0x145043890` | `79cf2233-7536-4948-9d36-1e4692dc5760` | `IID_IDXGIDebug1` (QI is attempted on the D3D11 device and is expected to fail) |

`CreateDXGIFactory1` and `CreateDXGIFactory` are not imported by name at the call site: the
calls go through `DAT_144ec9ff8` / `DAT_144ec9ff0`, which hold **RVAs** (`0x05e5280c`,
`0x05e527f6`) into the `.xtext` block; the import binding is done by the engine's own loader.
The identification above is by call signature (2 arguments, `REFIID` + `void**`) plus the IID
that is passed, not by the import name.

---

## 5. NOT FOUND (with the evidence that ruled each item out)

1. **`rd3d::CDevice3D12::Present` / `CDevice3D11::Present` as literals.**
   The full `rd3d::*` literal scan (128 entries, `rd3d_strings.txt`) contains no `Present`
   entry for either device. The present functions (`0x141d453d0`, `0x141d21980`) are identified
   only by vtable slot 6 and by the `IDXGISwapChain::Present` call they make.

2. **Root-signature creation.**
   No `D3D12SerializeRootSignature` / `D3D12CreateRootSignatureDeserializer` /
   `ID3D12Device::CreateRootSignature` (`device+0x80`) call exists in any of the 97 decompiled
   device-layer functions. `CShaderManager12::GetD3DRootSignature` exists
   (literal at `0x1451f8f48`, refs `0x141d5a34c`, `0x141d5a536`) but `CShaderManager12` is
   owned by another agent and was not decompiled here.

3. **Pipeline state objects.**
   No `D3D12_GRAPHICS_PIPELINE_STATE_DESC` or `D3D12_PIPELINE_STATE_STREAM_DESC` fill exists in
   the device layer. The only PSO code is
   `rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject` (literal `0x1451f82e0`,
   ref `0x141d4be4d`) which is out of scope by assignment and was not decompiled.

4. **Resource barriers.**
   No `ID3D12GraphicsCommandList::ResourceBarrier` call (vtable `+0xd0`) appears in any
   decompiled function; barriers are issued by the renderers/effect passes, not by the device
   layer.

5. **Descriptor heap types actually used at runtime.**
   `CDescriptorHeap12::Create` copies the type from the engine descriptor (`engDesc[1]`) into
   `D3D12_DESCRIPTOR_HEAP_DESC.Type`; the only constants in the device layer are
   `NodeMask = 1` and `Flags = engDesc[2]`. No hard-coded `D3D12_DESCRIPTOR_HEAP_TYPE`.

6. **Concrete sample count / quality used at runtime.**
   The MSAA enumerators (`0x141d45b80`, `0x141d22060`) probe sample counts `0..0x20` and store
   the survivors; the *selected* value is read from settings and written to `+0x318`/`+0x31c`
   (D3D12) or `+0x2f0`/`+0x2f4` (D3D11) by a separate settings path that is not part of the
   device layer.

7. **Concrete swap-chain format index.**
   The format is always `formatTable[*(int*)(device+0x10)]`; `device+0x10` is copied from the
   engine configuration at start-up. The complete table is recovered (§3.7), the runtime index
   is not statically determined.

8. **`CDevice3D` base `Present`.**
   The base vtable `0x1451ec6a0` has no present slot; `Present` is per-API (slot 6 in both
   derived vtables). There is no shared present implementation.

9. **D3D11 swap-chain `SampleDesc`.**
   `CDevice3D11::SetupSwapChain` (`0x141d22760`) writes `DXGI_SWAP_CHAIN_DESC` fields at
   `+0x260..+0x2a0` but never writes `SampleDesc.Count` (`+0x27c`) or
   `SampleDesc.Quality` (`+0x280`); the object is zero-initialised, so both would be 0.
   No other write to `+0x27c`/`+0x280` was found in the function (verified instruction by
   instruction). This is reported as observed, not explained.

10. **`CreateDXGIFactory` vs `CreateDXGIFactory1` by import name.**
    Both call sites go through engine-resolved RVA slots (`DAT_144ec9ff0` = `0x05e5280c`,
    `DAT_144ec9ff8` = `0x05e527f6`, inside the non-executable `.xtext` block); the values are
    patched at load time, so the import name cannot be read statically. Identification is by
    signature + IID only.

11. **`IDXGIAdapter` enumeration helper `0x141d08d20`.**
    Referenced by `0x141d07680`, `0x141d07980`, `0x141d07b10` and `0x141d08aa0` as the adapter
    list builder, but it was not decompiled (only referenced). Its exact `EnumAdapters1` loop
    was therefore not recorded here.

12. **`CDevice3D12`/`CDevice3D11` constructor.**
    No constructor function with a `rd3d::CDevice3D12::CDevice3D12` literal exists; the objects
    are built through the engine class registry and the `Create` entry points, which do not set
    the vftable themselves (the vftable is installed by the registry/allocator before `Create`).
