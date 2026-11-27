# Anno 1800 renderer - what the game actually uses

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Short answer: Anno 1800 does **not** ship a separate 3D viewer. When you play, the island is drawn by
the game's own render engine inside `Anno1800.exe`. Its internal names are visible in the binary and
the runtime log:

| layer | name | evidence |
|---|---|---|
| project / engine | **AnnoEngine** (engine project) + **Anno 7** (game project) | `D:\Projects\AnnoEngine\Source\...` (313 strings), `D:\Projects\Anno7\Source\...`, `Anno 7`, `Anno7.exe` |
| renderer | **rd3d** | `rd3d::CRenderEngine`, `rd3d::CDevice3D12`, `rd3d::CSessionTerrain`, `rd3d::CTerrainIsland` |
| base SDK | **rdsdk** | `rdsdk::CLogger`, `rdsdk::...` |
| UI | **rdui** | `rdui::C...SceneObject` |
| online services | **Storm** | `CStormManager is a facade to access all features Anno7 is using of Storm.` |

`Storm` is Ubisoft's online/backend SDK, **not** the renderer. The renderer is `rd3d`.

There are **0** occurrences of `Anvil` or `AnvilNext` in the binary and **313** of `AnnoEngine`.
The common “Anno uses Anvil” attribution is not supported by this executable; the engine project is
`AnnoEngine`, the game project is `Anno7`, and the renderer namespace is `rd3d`.

External corroboration: PCGamingWiki lists the engine as **RD3D**, developed by **Related Designs**,
used by Anno 1701, 1404, 2070 and 1800, with Direct3D 11/12 support:
<https://www.pcgamingwiki.com/wiki/Engine:RD3D> and
<https://www.pcgamingwiki.com/wiki/Anno_1800>. So `rd3d` = **RD3D**, the Related Designs engine;
`AnnoEngine` is the internal project path seen in the binary.

## Graphics API

This install runs **DirectX 12**:

```
%USERPROFILE%\OneDrive\Documents\Anno 1800\config\engine.ini
"RenderEngine": {
    "DeviceType": "DX12",
    "QualitySetting": "UltraHigh",
    ...
}
```

```
[19:17:53] rd3d::CDevice3D12::CreateDevice:
  Created DirectX12 device with feature level 12.0 for adapter 'NVIDIA GeForce RTX 4090'
```

The binary also contains a full DX11 backend (`rd3d::CDevice3D11`, `CByteAddressBuffer11`,
`CVertexBuffer11`, `CFrameBuffer11`), so the renderer is dual-backend and selects one from
`engine.ini`. The DX12 path uses `CCommandList12`, `CDescriptorHeap12`, `CFence12`,
`CShaderManager12`, `CEffectFilePass12`, `CFrameBuffer12`, and `root_descriptor12` shader bindings.

Runtime confirmation from a live session log
(`%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_*.log`, 2026-11-03):

```
rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0
                                 for adapter 'NVIDIA GeForce RTX 4090'
rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution
rd3d::COutputWindow::Create: Clamped resolution: 3840 x 2160
rd3d::CDevice3D::Reset: BackBuffer size 3840x2160
rd3d::CShaderManager::InitDirectories: Using precompiled shader path:
    'C:/Users/<user>/OneDrive/Documents/Anno 1800/shaders/'
rdgc::CGameClient::Run
```

So the DX12 backend is the one that actually executes on this install, at feature level 12.0 — the
"which engine vtable is DX12" question is settled in practice even though no static evidence
distinguishes the two vtables. The app-level entry point is `rdgc::CGameClient::Run`.

Shaders are resolved by a **hashed `.fxo` name** looked up first in the user's
`shaders/precompiled/` directory and then in the shipped `data/shaders/cache/` archive (56,832
`.fxo` in `data1.rda`); the engine falls back to the `.fx` source, which **is** shipped — 89 `.fx`
under `data/shaders/fx/` and 67 `.fxh` under `data/shaders/include/`, all in `data1.rda`. Only
individual variant files may be absent (e.g. `terrain_tundra.fx`). The viewer compiles those shipped
sources with DXC, which is why `docs/anno1800/engine/SHADER-SOURCE-MAP.md` cites them line by line. Details:
`docs\anno1800\reference\testings\RUNTIME-LOG.md`.

Supporting DLLs in `Bin\Win64`:

| DLL | role |
|---|---|
| `dxcompiler.dll`, `dxil.dll` | DX12 shader compilation (DXIL) |
| `d3dcompiler_47.dll` | legacy DXBC compilation |
| `GFSDK_Aftermath_Lib.x64.dll` | NVIDIA Aftermath GPU crash diagnostics |
| `amd_ags_x64.dll` | AMD GPU Services |
| `bink2w64.dll` | Bink video |
| `libcef.dll` | Chromium Embedded Framework for the UI |
| `python35.dll` | embedded Python gameplay/scripting |

## Renderer architecture

### Verified object model (2026-11-02, `ghproj`, 37,889,831 instructions)

| object | size | ctor | vtable | created by |
|---|---:|---|---|---|
| `rd3d::CEngineSettings` | 0x1b8 | `0x141c34cd0` | `0x1451f1968` | `0x141c3f810` |
| `rd3d::CRenderEngine` | 0x410 | `0x141c376e0` | `0x1451f5638` (device type 0) / `0x1451f3fb8` (device type 1) | `CRenderInterface::CreateEngine` `0x141c43a10` |

`0x1451f1968` was previously recorded as the `CRenderEngine` vtable; that was wrong. The
constructor at `0x141c34cd0` writes the literal `"CEngineSettings"` into a 0x1b8-byte object, and
`CreateEngine` allocates 0x410 bytes and overwrites the vptr with the engine vtable.

`CRenderEngine` layout: 40 manager slots at `+0xf0..+0x230`, 26 renderer slots at
`+0x230..+0x300`. `ExecutePassList` is vtable slot 2 (`0x141c42170`); `CreateRenderer(id)` is
slot 6 (`0x141c3e920`, 26 cases); `CreateManager(id)` is slot 7 (`0x141c3dd70`, 40 cases).

Authoritative slot tables: `docs\anno1800\reference\testings\RD3D-VTABLES.md` and `RD3D-RENDER-MAP.md`.

## Frame order (corrected)

`CRenderEngine::BeginFrame` does **not** execute passes. The pass graph runs from
`CRenderInterface::EndFrame`:

```
host tick 0x1400e8640
 → bind pass / command list, ApplyFrameParams 0x141c42600   (vsync, quality, dirty flags)
 → RenderPass → RenderSession → CRenderEngine::BeginFrame 0x141c40ce0
      TestDevice gate
      40 manager + 26 renderer EssentialsLoaded sweep
      frame counter, session upload, 6 contexts at +0x28
      managers +0x48, renderers +0x38
      aspect / render-scale
 → CRenderInterface::EndFrame 0x141c54c40
      → 0x141c56340   [label withdrawn: body is TRS→matrix math, no command list]
      → CRenderEngine::EndFrame 0x141c412f0
           manager/renderer EndFrame (+0x40/+0x48/+0x50/+0x58)
           per-pass Prepare (+0x18)
           reset pass RT lists 0x141c42b00 → ExecutePassList 0x141c42170
              bind pass (ctx +0x248), pass->Execute (+0x28)
              per-pass renderer callbacks (EssentialsLoaded + record callback)
           finalize (+0x60/+0x68/+0x70)
           present: CDevice3D12::Present 0x141d453d0 (device vtable 0x1451f3b70 slot 6) — see “Present and frame pacing”
           frame counter, timing, deferred session release
      → frame guard clear
```

So `ExecutePassList` (engine vtable slot 2) is reached from `EndFrame` via `0x141c41f80`, not from
`BeginFrame`.

## Swapchain

`DESC1` fields actually set by `CDevice3D12::SetupSwapChain` (`0x141d461d0`):

| field | value |
|---|---|
| Width / Height | `window+0x64` / `window+0x68` |
| Format | `formatTable[dev+0x10]` — table at `0x1451f5920` |
| Stereo | 0 |
| SampleDesc | `{1, 0}` |
| Usage | `0x20` (`RENDER_TARGET_OUTPUT`) |
| BufferCount | **2** |
| Scaling | 0 (`STRETCH`) |
| SwapEffect | **4** (`FLIP_DISCARD`) |
| AlphaMode | 3 (`IGNORE`) |
| Flags | **2** (`ALLOW_MODE_SWITCH`) |

The swapchain format is an **index into a 12-entry table** at `0x1451f5920`, not a constant:

```
[0] 0            [1] R16_FLOAT    [2] D24S8        [3] D32S8X24
[4] D32_FLOAT    [5] B8G8R8X8     [6] R8G8B8A8     [7] R8G8B8A8_SNORM
[8] R8G8B8A8_SRGB [9] B8G8R8A8    [10] A8          [11] R8
```

Our viewer uses `B8G8R8A8_UNorm`, which is entry `[9]`. Which index the game selects at runtime is
**not** recoverable statically — it depends on the device/config path.

`MakeWindowAssociation(hwnd, 7)` follows creation. `Present(settings+0x70, 0)` — the sync interval
is a **runtime setting**, not a constant, and it is not in the shipped
`data/config/engine/enginesettings/default.xml` (that file only carries `ViewDistance` /
`LODDistances` per quality level). Resize is `ResizeBuffers(2, …)` then recreate both
`CFrameBuffer12` objects.

Window styles: `0x00CF0000` resizable, `0x00CA0000` fixed, `0x0080080000` borderless popup.

### Present and frame pacing (2026-11-07)

`rd3d::CDevice3D12::Present` is `0x141d453d0`, device vtable `0x1451f3b70` slot 6:

```
141d453e6  MOV RCX,[RCX + 0x258]        ; swapchain stored at device+0x258
141d453fc  XOR R8D,R8D                  ; Flags = 0
141d4541e  MOV R9,[RAX + 0x40]          ; IDXGISwapChain::Present, slot 8
141d45429  MOV EDX,[RAX + 0x70]         ; RAX = [0x1462bc5e8] render settings; sync interval
141d4542c  CALL R9                      ; Present(interval, 0)
```

The sync interval is `*(u32*)(*(void**)0x1462bc5e8 + 0x70)` — the runtime VSync flag, not
`0x1462d7758+0x6c` (that is the window-mode bitfield). This is the **only** `Present` call in the
image (`Present1` is never reached).

**No frame-latency path exists.** The image contains no `IDXGISwapChain2`/`IDXGISwapChain3` GUID,
no `DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT`, and never calls
`SetMaximumFrameLatency`, `GetFrameLatencyWaitableObject`, `Present1`, `DXGI_PRESENT_DO_NOT_WAIT`,
or `Sleep` around the frame. Pacing is `Present(SyncInterval)` alone: interval 0 is uncapped,
interval 1 blocks in Present.

Frame loop: `CRenderInterface::PostBeginFrame 0x141c57c90` → `ExecuteBeginFrame 0x141c5c930` →
`CRenderEngine::BeginFrame 0x141c40ce0`; end: `ProcessEndFrame 0x141c54c40` →
`CRenderEngine::EndFrame 0x141c412f0` → `Present` at `0x141c41752`.

Window: `COutputWindow::Create 0x141d0d6b0` registers the class (`RegisterClassExW` `0x141d0dcb8`)
and creates the window (`CreateWindowExW` `0x141d0dbce`) with `WS_OVERLAPPEDWINDOW` `0xCF0000`
(resizable) or `0xCA0000` (fixed), `WS_POPUP` `0x80080000` for borderless; the class name is a
runtime `std::wstring` (no literal), and no DPI API is imported.

**Viewer parity:** `FrameCount = 2`, `FLIP_DISCARD`, `STRETCH`, `ALPHA_MODE_IGNORE`,
`ALLOW_MODE_SWITCH`, `MakeWindowAssociation(hwnd, 7)`, and `Present(vsync ? 1 : 0, None)` already
match. The only extras are `QueryInterface<IDXGISwapChain3>` and a per-buffer fence wait; the engine
has neither, but both are harmless. Do **not** add a frame-latency waitable, `DO_NOT_WAIT`, or a
sleep — the engine uses none of them. For uncapped behaviour the only change is `VSYNC = 0` in
engine.ini.

The class list in the executable shows a session-based, streaming renderer:

```
rd3d::CRenderEngine          top-level render engine
rd3d::CRenderInterface       session create / terrain create
rd3d::CSessionManager        sessions (Worldmap, Europe, ...)
rd3d::CSession               one loaded session
rd3d::CSessionTerrain        terrain for a session
rd3d::CTerrainIsland         one island terrain
rd3d::CStreamedTexture       texture streaming
rd3d::CShaderManager(12)     effect/shader manager
rd3d::CEffectFilePass12      one pass of an effect
rd3d::CPostSequenceCompiler  post-effect sequence compiler
rd3d::CPostSequenceLexer
rd3d::CPostSequenceParser
rd3d::CParticleRenderer
rd3d::CClothRenderer
rd3d::CMiscRenderer
rd3d::CPhoenixRenderer
rd3d::CUndiscoveredManager   fog-of-war / undiscovered state
rd3d::CGhostObject           ghost placement
```

The runtime log shows the same island path our tools read:

```
rd3d::CSession::LoadIsland: Starting island loading
  ('data/sessions/islands/pool/moderate/moderate_3rdparty02_01/
    moderate_3rdparty02_01.a7m|rd3d.data')
```

So the bundle member `rd3d.data` is the island document the renderer consumes, exactly as the
sequence core decodes it.

## Terrain pipeline (from the shipped shaders)

`data/shaders/include/terrain.fxh` declares these techniques:

| technique | what it does |
|---|---|
| `TerrainDefault` | main terrain pass, `NuggetsVertex` layout |
| `TerrainDefaultSimple` | cheap terrain variant |
| `TerrainDefaultDetailed` | tessellated terrain: `SetHullShader(hsTerrain)`, `SetDomainShader(dsTerrain)`, `Topology = Patch4` |
| `TerrainShadow` | shadow-map pass (`RTT_SHADOW`) |
| `TerrainShadowDetailed` | tessellated shadow pass |
| `TerrainNormalsDepth` | normals/depth prepass (`RTT_NORMALS`) |
| `TerrainNormalsDepthDetailed` | tessellated normals/depth prepass |
| `TerrainReflectionSimple` | reflection pass (`RTT_REFLECTION`) |
| `TerrainReflectionDetailed` | tessellated reflection pass |

The vertex layout is literally named `NuggetsVertex` - the same 16-byte nugget vertex our
`NuggetVertexCodec` decodes.

Terrain lighting is **PBR with clustered shading**:

- `#include "../include/functions_pbr.fxh"` and `functions_pbr_lighting.fxh`;
- `BRDF_FLAG_DISABLE_CLUSTERED_SHADING` in the simple path, so clustered shading is the default;
- `ENABLE_CLUSTERED_DECALS` for projected decals;
- `OrenNayarLighting()`, `PbrLighting()`, `ApplyPuddles()`;
- arctic subsurface scattering (`GetArcticTerrainSubSurfaceScattering`);
- tessellation (`hsTerrain`, `dsTerrain`, `Patch4`) and displacement mapping;
- parallax, grit/cliff maps, tint maps, detail normals, self-shadowing, AO and GI flags.

The terrain is page-streamed: `cNodeHeightMap`, `cNodeNormalMap`, tint maps, grit maps and
`cTerrainSubSurfaceTex` are sampled per page/node, and the shader has explicit LOD/page boundary
debug modes (`SHOW_NORMAL_PAGE_BOUNDARIES`, `SHOW_TINT_PAGE_BOUNDARIES`). That matches the
`_gamedata/<island>/normalmaps|meshes|tintmaps/<level>/<x>x<y>` layout we decode.

## Water pipeline

`data/shaders/fx/water_ocean.fx` is an **FFT ocean**, not a flat colour plane:

```
WaterFFT_TriStrip / WaterFFT_TriList      render the FFT surface
OceanGradients / OceanGradients2          compute shaders
OceanWaveHeightsDownsample / Blur_1 / _2  wave-height filtering
InitWaveHeightMap / UpdateWaveSpectrumCS  spectrum update
FftCS1 / FftCS2 / OceanFFTWrapUp          radix-008 FFT
```

`constants_water.fxh` declares `root_descriptor12` constant buffers, `cWaterColorDeep`,
`cWaterColorShallow`, `cWaterFlowMap`, `cUnderwaterHeightMap`, `cReflectionColorMap`,
`cReflectionDepthMap`, caustics, Perlin noise and FFT parameters. That is a full ocean/reflection
system; the viewer draws a flat shallow/deep-colour quad and prints the FFT cascade, the reflection
target and the sky-scattering cube as `RenderOmission` lines (`Water.cs:136-140`).

## Post-processing

`data/config/engine/posteffects/post/default.pfx` is a small DSL compiled by
`CPostSequenceCompiler` / `CPostSequenceLexer` / `CPostSequenceParser`. It declares render targets
and runs passes:

```
rendertarget bright0 = new(0.5, 0.5, RF_R11G11B10F);
...
bright0 = shade("data/shaders/fx/posteffect_aa_bloom.fx", 0);
...
g_Result = execute("data/config/engine/posteffects/post/snowdrift.pfx", g_Result);
...
```

The sequence is bloom (bright + 4 blurs + combine), SMAA (present but commented out), snow drift,
world-end, mirage, fisheye, blur, radial blur, depth of field, god rays, motion blur, lens flare,
vignette, colorize, colour grade, debug view, overdraw. `posteffect_cas.fx`, `posteffect_ssr.fx`,
`ambient_ssao.fx` and `shadow.fx` are separate effects, not part of this sequence: `ambient_ssao.fx`
is the compute SSAO chain that runs before lighting (`ENGINE-AA-SSAO-BLOOM.md` §2).

## What this means for our editor

Our `IslandEditor.Viewer` is **not** the game's renderer; it is a small DX12 reimplementation that
consumes the same data:

| game (`rd3d`) | our viewer |
|---|---|
| DX12 device, feature level 12.0 | DX12 device |
| `NuggetsVertex` 16-byte terrain vertex | `NuggetVertexCodec` |
| page-streamed terrain with 8-10 LOD levels | per-tile LOD fallback over the same pages |
| PBR + clustered shading + tessellation | per-pixel material arrays (`MaterialIDs2`/`MaterialAlphas2`) + tint + analytic GGX; no clustered lights, no tessellation |
| shadow, reflection, normals/depth prepass | one 2048² shadow partition (terrain + props); no reflection, no normals/depth prepass |
| FFT ocean, caustics, reflections | single flat water quad |
| post-effect sequence (bloom, SMAA, DOF, ...) | bloom chain (six draws) + tone map, dither, LUT; no AA, DOF or god rays |

The data path is faithful; the lighting/shading path is intentionally minimal. The game's renderer
is the reference for the next passes (shadow map, normals/depth prepass, PBR, clustered lights,
reflection, post FX).

## Reproduce

```powershell
# engine settings
Get-Content "$env:USERPROFILE\OneDrive\Documents\Anno 1800\config\engine.ini"

# renderer log (newest run)
Get-ChildItem "$env:USERPROFILE\OneDrive\Documents\Anno 1800\log\*.log" |
  Sort-Object LastWriteTime -Descending | Select-Object -First 1 |
  Select-String "rd3d::|CDevice3D12|LoadIsland"

# extract a shipped shader
SequenceCore --extract "<game>" data/shaders/include/terrain.fxh terrain.fxh
SequenceCore --extract "<game>" data/shaders/fx/water_ocean.fx water_ocean.fx
SequenceCore --extract "<game>" data/config/engine/posteffects/post/default.pfx default.pfx
```

The `--extract` mode reads through `file.db`, so it always gets the latest patched version.
