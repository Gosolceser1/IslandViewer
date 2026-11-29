# Anno 1800 — Renderer core (rd3d engine, device, frame, passes, targets)

Game: 1800        Topic: renderer
Status: current
Last verified: 2026-11-14 (newest source: `engine/ENGINE-RENDER-CONTRACT.md`)
Supersedes: anno1800/archive/testings/AGENT-ENDFRAME.md, anno1800/archive/testings/AGENT-JOB.md, anno1800/archive/testings/AGENT-PASS0.md,        Superseded by: -
anno1800/archive/testings/AGENT-SUBMIT.md, anno1800/archive/testings/CRENDERENGINE.md, anno1800/archive/testings/RD3D-CLASSES.md,
anno1800/archive/testings/RD3D-CONFIG-KEYS.md, anno1800/archive/testings/RENDER-FEATURE-INVENTORY.md, anno1800/engine/ANNO1800-RENDER-FORMAT-IDS.md,
anno1800/engine/ENGINE-ARCHITECTURE.md, anno1800/engine/ENGINE-PASS-INVENTORY.md, anno1800/engine/ENGINE-PIPELINE-INVENTORY.md,
anno1800/engine/ENGINE-RENDER-CONTRACT.md, anno1800/engine/ENGINE-RENDERER.md, anno1800/engine/ENGINE-WPF-D3DIMAGE.md, anno1800/process/D3D12-RULES.md,
anno1800/reference/testings/RD3D-DEVICE12.md, anno1800/reference/testings/RD3D-PASSBIND.md, anno1800/reference/testings/RD3D-RENDER-MAP.md,
anno1800/reference/testings/RD3D-RENDERERS.md, anno1800/reference/testings/RD3D-RTT-DEFINITIONS.md, anno1800/reference/testings/RD3D-SESSION.md,
anno1800/reference/testings/RD3D-TARGETS.md, anno1800/reference/testings/RD3D-VTABLES.md, anno1800/reference/testings/RENDER-IMPROVEMENTS.md,
anno1800/rendering/RENDERING-ASSETS-2026-11-12.md
Primary elsewhere: `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` (C1/C5 queue), `ANNO1800-09-TERRAIN-PAGES-MESH.md` (C3 LOD), `ANNO1800-06-SHADERS-FXO.md`,
`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`, `ANNO1800-15-SHADOWS.md`, `ANNO1800-17-GRAPHICS-SETTINGS.md` (engine.ini keys),
`ANNO1800-18-CAMERA-WINDOW-INPUT.md` (window, WPF host), `ANNO1800-20-EXE-MAP-TOOLING.md` (`engine/engine-vtables.tsv`), `water/ANNO1800-WATER.md`
Ledger rows: none yet — proposed rows in §Z

Sources dated before 2026-11-08 under `archive/testings/` and `reference/testings/` are agent dossiers whose README says they are
uncited: their claims are **INFERRED** unless the line quotes an instruction. Where the 2026-11-14 contract (§9) contradicts them, §C records it.

## 0. Section map

| new § | content | from (source § → here) |
|---|---|---|
| 1 | identity, namespaces, 55 `rd3d` classes, engine/settings objects | ENGINE-RENDERER intro/Graphics API/Renderer architecture; ENGINE-ARCHITECTURE all; CRENDERENGINE §1, §11; RD3D-CLASSES first sections |
| 2 | engine object layout, Create/TestDevice/EssentialsLoaded/BeginFrame | RD3D-RENDER-MAP §1-§6; CRENDERENGINE §2-§4; RD3D-SESSION §4, §6.3 → digest + §2.E2/§2.E1/§3.E2 |
| 3 | device D3D12/D3D11/DXGI, swapchain, present, window, sessions, D3D12 rules | RD3D-DEVICE12; RD3D-SESSION §2-§3, §5, §8-§9; ENGINE-RENDERER Swapchain/Present; RENDER-IMPROVEMENTS §1-§3; D3D12-RULES → digest + §3.E1/§3.E2/§11.E3/§3.E3 |
| 4 | EndFrame, GPU submit, job worker threads | AGENT-ENDFRAME, AGENT-SUBMIT, AGENT-JOB; RD3D-SESSION §6.4-§7; RD3D-RENDER-MAP §7 → digest + §4.E1-§4.E3 |
| 5 | passes: executor, registration, 70/91 inventory, pass objects 0/16 | ENGINE-PASS-INVENTORY all (§5.3); contract §4.1-§4.2 (§5.2); AGENT-PASS0; RD3D-RENDER-MAP §8, §10; RD3D-SESSION §6.1-§6.2; CRENDERENGINE §5-§7 |
| 6 | pass state binder, IORecord, render states, PSO, barriers | RD3D-PASSBIND; FEATURE-INVENTORY binder/binding model → digest + §6.E1 |
| 7 | render targets: RTT_*, manager, RF_* ids, RF→DXGI | contract §4.3 (§7.1); RD3D-TARGETS, RD3D-RTT-DEFINITIONS, ANNO1800-RENDER-FORMAT-IDS; FEATURE-INVENTORY format sections; CRENDERENGINE §8 |
| 8 | 26 renderers, 40 managers, vtables | RD3D-RENDERERS; RD3D-VTABLES; RD3D-RENDER-MAP §9-§11, §14, Appendix A; FEATURE-INVENTORY renderers; CRENDERENGINE §6, §9, §12 |
| 9 | render contract C1-C5 | ENGINE-RENDER-CONTRACT §0-§7 |
| 10 | engine.ini render keys | RD3D-CONFIG-KEYS → digest + §10.E1 |
| 11 | pipeline/feature inventories, viewer rounds, WPF host, rendering assets | ENGINE-PIPELINE-INVENTORY, FEATURE-INVENTORY rest, RENDER-IMPROVEMENTS, ENGINE-WPF-D3DIMAGE, RENDERING-ASSETS, RD3D-CLASSES shader/Python |
| C | corrections | contract §8; ENDFRAME §6; PASS0 §6; PASSBIND §0; RENDER-MAP §0; VTABLES CRITICAL CORRECTION; FEATURE-INVENTORY corrections; PASS-INVENTORY §6 |
| O | open | contract §9; inventory §8; every source's UNKNOWN / NOT FOUND section (rows labelled OPEN in the §x.E tables) |
| x.E | evidence tables per subsystem, at the end of §2-§11: one row per fact not stated in the digest, de-duplicated across all 26 sources (topic = source heading) | former §R.1-§R.26: R.5/R.19→§2.E1-E2; R.17/R.22/R.16→§3.E1-E3; R.1/R.2/R.4→§4.E1-E3; R.3/R.11→§5.E1-E2; R.18→§6.E1; R.21/R.23/R.9→§7.E1-E3; R.20/R.24/R.6/R.10/R.14→§8.E1-E5; R.13→§9.E1; R.7→§10.E1; R.8/R.12/R.25/R.15/R.26→§11.E1-E5 |

Every source heading not named above appears in the *topic* column of its §x.E table. Labels in those tables: rows from `archive/testings/*` and `reference/testings/*` dossiers are INFERRED; rows naming UNKNOWN / NOT FOUND / OPEN are OPEN; `tooling` = a project/tool path, kept only for its tokens; a line repeated across sources was kept once (first occurrence). The §R evidence register was removed on 2026-11-27 after its content was placed in these tables.
## 1. Identity, namespaces and the `rd3d` object model

### 1.1 What renders the island (source: `engine/ENGINE-RENDERER.md`, 2026-11-07)

Anno 1800 ships no separate viewer; the island is drawn by the render engine inside `Anno1800.exe`.

| layer | name | evidence |
|---|---|---|
| project / engine | **AnnoEngine** + game project **Anno 7** | `D:\Projects\AnnoEngine\Source\...` (313 strings), `D:\Projects\Anno7\Source\...`, `Anno 7`, `Anno7.exe` |
| renderer | **rd3d** | `rd3d::CRenderEngine`, `rd3d::CDevice3D12`, `rd3d::CSessionTerrain`, `rd3d::CTerrainIsland` |
| base SDK | rdsdk | `rdsdk::CLogger` |
| UI | rdui | `rdui::C...SceneObject` |
| online | Storm (Ubisoft backend, not the renderer) | `CStormManager is a facade to access all features Anno7 is using of Storm.` |

0 occurrences of `Anvil`/`AnvilNext`, 313 of `AnnoEngine` (**CONFIRMED**, byte scan). PCGamingWiki
(`https://www.pcgamingwiki.com/wiki/Engine:RD3D`, `https://www.pcgamingwiki.com/wiki/Anno_1800`) names the engine RD3D
(Related Designs; 1701, 1404, 2070, 1800; D3D11/12) — external lead only.

API on this install: **DirectX 12** (`engine.ini` `"RenderEngine": {"DeviceType": "DX12", "QualitySetting": "UltraHigh"}`),
runtime log `rd3d::CDevice3D12::CreateDevice: Created DirectX12 device with feature level 12.0 for adapter 'NVIDIA GeForce RTX 4090'`,
`rd3d::COutputWindow::Create: Display 0: 3840 x 2160 resolution` / `Clamped resolution: 3840 x 2160`,
`rd3d::CDevice3D::Reset: BackBuffer size 3840x2160`, `rd3d::CShaderManager::InitDirectories: Using precompiled shader path`,
`rdgc::CGameClient::Run` (`%USERPROFILE%\OneDrive\Documents\Anno 1800\log\Anno1800_LOGFILE_*.log`, 2026-11-03). The DX11
backend (`rd3d::CDevice3D11`, `CByteAddressBuffer11`, `CVertexBuffer11`, `CFrameBuffer11`) is compiled in and not executed
here; no static evidence distinguishes the two engine vtables, the log settles it in practice. DX12 path classes:
`CCommandList12`, `CDescriptorHeap12`, `CFence12`, `CShaderManager12`, `CEffectFilePass12`, `CFrameBuffer12`,
`root_descriptor12` bindings. App entry `rdgc::CGameClient::Run`.

Shaders: hashed `.fxo` looked up in the user's `shaders/precompiled/`, then shipped `data/shaders/cache/` (56,832 `.fxo` in
`data1.rda`), fallback to shipped source (89 `.fx` under `data/shaders/fx/`, 67 `.fxh` under `data/shaders/include/`; single
variants such as `terrain_tundra.fx` may be absent) → `ANNO1800-06-SHADERS-FXO.md` (`SHADER-SOURCE-MAP.md`,
`docs\anno1800\reference\testings\RUNTIME-LOG.md`).

`Bin\Win64` DLLs: `dxcompiler.dll`, `dxil.dll` (DXIL), `d3dcompiler_47.dll` (DXBC), `GFSDK_Aftermath_Lib.x64.dll`,
`amd_ags_x64.dll`, `bink2w64.dll`, `libcef.dll`, `python35.dll`.

### 1.2 Namespaces (source: `engine/ENGINE-ARCHITECTURE.md`, 2026-11-07; byte scan of `rd\w+::C…`)

| namespace | refs | classes | role |
|---|---:|---:|---|
| `rdui` | 6,063 | 1,135 | UI / HUD |
| `rdgs` | 1,589 | 294 | game session, gameplay, AI, economy |
| `rdsdk` | 139 | — | `CLogger`, `CInOut` |
| **`rd3d`** | **128** | **55** | renderer |
| `rdse` | 18 | 1 | `CSoundEngine` |
| `rdnet` | 15 | — | `CConnectionTo` |
| `rdps` | 12 | 6 | Ubisoft platform services |
| `rdgc` | 5 | 3 | `CGameClient`, `CAreaGameJob`, `CSessionGameJob` |
| `rdlf` | 2 | 2 | localisation feedback |
| `rdbb` | 1 | 1 | `CBloombergInterface` |
| `rdto` | 1 | 1 | `CToolOneDataLoader` |
| `rdtxt` | 1 | — | text |

1,526 distinct class symbols. `rdgs::CGameManager` exists (29 occurrences; the earlier "not found" came from the
incomplete `anno1800_strings.txt` dump). Full generated class tree: `ANNO1800-20-EXE-MAP-TOOLING.md` (`ENGINE-TREE`).

### 1.3 The 55 `rd3d` classes (CONFIRMED as names; roles INFERRED from methods)

- top level: `CRenderInterface` (CreateEngine, session/terrain create, EndFrame, FlushCommandLists), `CRenderEngine`
  (0x410 B; BeginFrame/EndFrame, 40 managers, 26 renderers), `CSessionManager` (Create/ReleaseSession) → `CSession`
  (Init, LoadIsland, DoFinalizeLoading, ProcessResource);
- device: `CDevice3D` (base: Reset, BeginEvent/SetMarker/EndEvent, mip helper), `CDevice3D12` (0x330 B, used here) with
  `CCommandQueue12`, `CCommandList12`, `CCommandAllocatorPool12`, `CCommandManager12`, `CCommandContext12`,
  `CommandQueueFenceHandle12`, `CDescriptorHeap12`, `CFrameBuffer12`, `CFence12`, `CConstantBuffer12`, `CTexture12`,
  `CBreadcrumbBuffer12`, `CCPUDescriptorPool12`, `CPermanentGPUDescriptorPool12`, `CTransientGPUDescriptorPool12`,
  `CDynamicResourcePool12`, `CStaticResourcePool12`, `CGPUInfo`; `CDevice3D11` (0x300 B) with `CFrameBuffer11`,
  `CVertexBuffer11`, `CIndexBuffer11`, `CByteAddressBuffer11`, `CStructuredBuffer11`;
- shaders: `CShaderManager` (InitDirectories), `CShaderManager12` (id 4, 0x260 B, root-sig/PSO cache, effect map),
  `CEffectFilePass12` (PSO, RT formats, render state, input layout), `CPostSequenceCompiler`/`Lexer`/`Parser`,
  `CConfigMaterialTransformData`;
- terrain: `CSessionTerrain` (CreateVegetateMask, GetHeight, BuildHeightTexture, GetTintTexture), `CTerrainIsland` (0x6b8 B);
- textures: `CStreamedTexture` (0xe0 B), `CTexture12` (Create, CreateResource, CreateViews, Lock/Unlock, DDS loader);
- renderers (26, `CreateRenderer` id 0..0x19): `CMiscRenderer`, `CParticleRenderer`, `CClothRenderer` (0x05),
  `CPhoenixRenderer` (0x11), 22 unnamed `Renderer<id>` (§8);
- scene objects: `CGhostObject`, `CLowPolyData`, `CClothEdgeTessellator`, `CUndiscoveredManager`;
- presentation/misc: `COutputWindow`, `CBinkMovie`, `CStatisticsManager`, `CGUIFontWin`, `CMessageQueue`, `CAftermath`,
  `CAmdGpuServices`; game side `rdgs::CDebugRenderManager`.

Data layers (ARCHITECTURE): `file.db` → `engine.ini` (DX12, UltraHigh, VSYNC), `enginesettings/` (ViewDistance +
LODDistances), `ambientsettings/`, `material_sets/` (`terra_01.xml` → 37 materials, 28 ground + 9 vegetation), island
`.a7m` → `rd3d.data`, `gamedata.data`, `normalmaps/*.ctt`, `meshes/*.tmc` (16-byte vertices) → `ANNO1800-07-ISLAND-DOCUMENTS.md`.
Runtime log: `rd3d::CSession::LoadIsland: Starting island loading ('data/sessions/islands/pool/moderate/moderate_3rdparty02_01/moderate_3rdparty02_01.a7m|rd3d.data')`.

Not covered: `.text1` — 320 MB of code at 10.2 % analysis (`archive/testings/TEXT1-COVERAGE.md`).

### 1.4 Engine object, settings object and the correction of `0x1451f1968`

| object | size | ctor | vtable | created by |
|---|---:|---|---|---|
| `rd3d::CEngineSettings` | 0x1b8 | `0x141c34cd0` (writes `"CEngineSettings"`) | `0x1451f1968` (15 slots) | `0x141c3f810` |
| `rd3d::CRenderEngine` | 0x410 | `0x141c376e0` | `0x1451f5638` (device type 0) / `0x1451f3fb8` (device type 1) | `CRenderInterface::CreateEngine` `0x141c43a10` |

**CONFIRMED** (`ghproj`, 37,889,831 instructions, 2026-11-02): `0x1451f1968` is `CEngineSettings`, not `CRenderEngine`
(§C). Layout: 40 manager slots `+0xf0..+0x230`, 26 renderer slots `+0x230..+0x300`; engine vtable slot 2 =
`ExecutePassList 0x141c42170`, slot 6 = `CreateRenderer 0x141c3e920` (26 cases), slot 7 = `CreateManager 0x141c3dd70`
(40 cases). Slot tables: §8.3 and `RD3D-VTABLES.md`; full layout: §2.

## 2. Engine object and the frame entry (digest; detail lines in §2.E2, §2.E1, §3.E2)

- `CRenderEngine` 0x410 bytes: 40 managers at `+0xf0`, 26 renderers at `+0x230`, pass objects id-indexed at `+0x348..+0x350`,
  callback-record vectors at `+0x318..+0x320`, enable bits `+0x300`/`+0x304`/`+0x308`, singleton `DAT_1462d7748` (written by ctor
  `0x141c376e0`). **CONFIRMED** for `+0x230`, `+0x318`, `+0x348` (`RegisterPass 0x141c3d9f0`, `ExecutePassList 0x141c42170`); rest INFERRED.
- `Create 0x141c3f7b0`, `TestDevice 0x141c40930`, `EssentialsLoaded 0x141c40b60`, `BeginFrame 0x141c40ce0` (no pass execution:
  sweeps, frame counter, 6 contexts at `+0x28`), `EndFrame 0x141c412f0` (graph entry `0x141c41f80` → `ExecutePassList`).
- Engine vtable identity is disputed: `0x1451f5638`/`0x1451f3fb8` (RENDERER/VTABLES, via `CreateEngine 0x141c43a10`) vs `0x1451f18c0`
  (AGENT-JOB, set at `0x141c376e0`) — §C-14, O-15.


### 2.E1 Evidence — CRenderEngine (source `anno1800/archive/testings/CRENDERENGINE.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | > `FUN_1443d5968(0x410)` → ctor `0x141c376e0` → vptr overwritten with `&PTR_FUN_1451f5638` | INFERRED |
|  | > (device type 0) or `&PTR_FUN_1451f3fb8` (device type 1). | INFERRED |
| Ghidra state (important) | `CRenderEngine::DefineRenderPassIO` · `0x141c3db80` · `0x141c3db80..0x141c3dcc5` | INFERRED |
|  | `CRenderEngine::Create` · `0x141c3f7b0` · `0x141c3f7b0..0x141c402db` | INFERRED |
|  | `CRenderEngine::TestDevice` · `0x141c40930` · `0x141c40930..0x141c40b51` | INFERRED |
|  | `CRenderEngine::BeginFrame` · `0x141c40ce0` · `0x141c40ce0..0x141c412b4` | INFERRED |
|  | The class constructor is `0x141c34cd0..0x141c35108`; it sets vtable `0x1451f1968` — which is | INFERRED |
| 1. Object layout and constructor | five sub-objects of stride `0x58`, and stores the singleton at `_DAT_1462bc5e8`. | INFERRED |
| 2. `CRenderEngine::Create` | calls `FUN_141c40500()` (reset/release of previous state); | INFERRED |
|  | logs `rd3d::CRenderEngine::Create` and `D:\Projects\Anno7\Source\Components\RenderEngine\Common\RenderEngine.cpp`. | INFERRED |
| 3. `CRenderEngine::TestDevice` | `FUN_141c40930` (`0x141c40930..0x141c40b51`): | INFERRED |
|  | `FUN_141d0e0c0(_DAT_1462d7758);` | INFERRED |
| 4. `CRenderEngine::BeginFrame` | logs `rd3d::CRenderEngine::BeginFrame` (`RenderEngine.cpp` line `0x68b`); | INFERRED |
|  | has a switch over a pass kind (`0..4`) that maps pass IDs `4→6`, `9→0x12`, `8→0x13`, | INFERRED |
|  | `0x15→0x14` in one branch, and calls the matching virtual; | INFERRED |
|  | calls `FUN_141db83c0`/`FUN_141db8459`/`FUN_141db867c`/`FUN_141db877d` for the pass kinds. | INFERRED |
| 6. Renderer creation: pass ID → vtable | `0x0e` (14) · `0x1451fb6e0` · `0x0e,0x0e` · water | INFERRED |
|  | `0x0b` (11) · `0x1451fb730` · `0x0b,0x25` · SSAO | INFERRED |
|  | `0x0d` (13) · `0x1451fbd18` · `0x0d,0x14` · sprite / Phoenix | INFERRED |
|  | `9` · `0x1451fbaa8` · `9,0x1b` · shadow | INFERRED |
|  | `0x12` (18) · `0x1451fb780` · `0x12,0x25` · misc | INFERRED |
|  | `8` · `0x1451fb690` · `8,0x1b` · ambient/scattering | INFERRED |
|  | `2` · `0x1451fb5f0` · `2,0x25` · cloth | INFERRED |
|  | The IDs line up with the `MT_*` material-type enum order (see below), so the mapping is | INFERRED |
| 8. Render targets | `RenderTargets0..7` and `RenderTargetContainer`/`RenderTargetManager`/`CRenderTargetBehaviour` | INFERRED |
| 12. Full `rd3d` method/message map | `rd3d::BufferResource12::Map` · `0x1451f8c80` · `0x141d63a75` | INFERRED |
|  | `rd3d::CAftermath::CreateCrashReport` · `0x1451e98b0` · `0x141c734d3` | INFERRED |
|  | `rd3d::CAmdGpuServices::InitLibrary` · `0x145202258` · `0x141df27c0`, `0x141df2939`, `0x141df2aa2` | INFERRED |
|  | `rd3d::CBinkMovie::Suspend` · `0x1451e9ce0` · `0x141c73fa7` | INFERRED |
|  | `rd3d::CBinkMovie::Wakeup` · `0x1451e9d00` · `0x141c74199` | INFERRED |
|  | `rd3d::CBreadcrumbBuffer12::Report` · `0x1451f7db0` · `0x141d38183` | INFERRED |
|  | `rd3d::CByteAddressBuffer11::Create` · `0x1451f75f8` · `0x141d30014`, `0x141d30191`, `0x141d30328`, `0x141d304b9` | INFERRED |
|  | `rd3d::CCPUDescriptorPool12::AllocateCPUDescriptor` · `0x1451f7278` · `0x141d6a8ed`, `0x141d6ab56`, `0x141d6adc6`, `0x141d6b0bf`, `0x141d6b3c9`, `0x141d6b639` | INFERRED |
|  | `rd3d::CCPUDescriptorPool12::Create` · `0x1451f8a10` · `0x141d5f77c` | INFERRED |
|  | `rd3d::CClothEdgeTessellator::TessellateEdges` · `0x1451e9e88` · `0x141c7c6c8` | INFERRED |
|  | `rd3d::CClothRenderer::ResizeClothSimVertexSB` · `0x1451fdcd0` · `0x141d87f10` | INFERRED |
|  | `rd3d::CClothRenderer::UpdateClothSimVertexSB` · `0x1451fdc78` · `0x141d8790d`, `0x141d87a90` | INFERRED |
|  | `rd3d::CCommandAllocatorPool12::GetNewCommandAllocator` · `0x1451f7ec0` · `0x141d386b2` | INFERRED |
|  | `rd3d::CCommandContext12::CreateBuffer` · `0x1451f7f88` · `0x141d3e818` | INFERRED |
|  | `rd3d::CCommandContext12::CreateTexture` · `0x1451f7fd8` · `0x141d3facd` | INFERRED |
|  | `rd3d::CCommandList12::Create` · `0x1451f8000` · `0x141d43a6e`, `0x141d43be2`, `0x141d43d51` | INFERRED |
|  | `rd3d::CCommandManager12::Create` · `0x1451f8ed0` · `0x141d55f50` | INFERRED |
|  | `rd3d::CCommandManager12::PreCreate` · `0x1451f8ea8` · `0x141d55cfa` | INFERRED |
|  | `rd3d::CCommandQueue12::Create` · `0x1451f8100` · `0x141d43f33`, `0x141d440e6` | INFERRED |
|  | `rd3d::CConfigMaterialTransformData::ValidateMaterialNames` · `0x1451ea2a0` · `0x141c9a2c7` | INFERRED |
|  | `rd3d::CConstantBuffer12::CreateStaticConstantBuffer` · `0x1451f9030` · `0x141d5ec40` | INFERRED |
|  | `rd3d::CDescriptorHeap12::Create` · `0x1451f8988` · `0x141d5fa72` | INFERRED |
|  | `rd3d::CDevice3D11::Create` · `0x1451f6a10` · `0x141d1ff95`, `0x141d20118`, `0x141d202a7`, `0x141d20432`, `0x141d20609`, `0x141d20753` | INFERRED |
|  | `rd3d::CDevice3D11::GetAdapter` · `0x1451f6fc8` · `0x141d224a3`, `0x141d22648` | INFERRED |
|  | `rd3d::CDevice3D11::Reset` · `0x1451f6a88` · `0x141d21308`, `0x141d2147e`, `0x141d21627`, `0x141d2177f` | INFERRED |
|  | `rd3d::CDevice3D11::SetupSwapChain` · `0x1451f6fa0` · `0x141d228fd` | INFERRED |
|  | `rd3d::CDevice3D12::Create` · `0x1451f7ad8` · `0x141d44877`, `0x141d44a1f`, `0x141d44b94` | INFERRED |
|  | `rd3d::CDevice3D12::CreateDevice` · `0x1451f7d78` · `0x141d45fa8` | INFERRED |
|  | `rd3d::CDevice3D12::CreateFrameBuffers` · `0x1451f7c70` · `0x141d459cd` | INFERRED |
|  | `rd3d::CDevice3D12::Reset` · `0x1451f7a88` · `0x141d44fc4`, `0x141d4513d`, `0x141d452bb` | INFERRED |
|  | `rd3d::CDevice3D12::SetupSwapChain` · `0x1451f7d08` · `0x141d46397` | INFERRED |
|  | `rd3d::CDevice3D::OnPresentFailed` · `0x1451ec0b0` · `0x141cd11a8` | INFERRED |
|  | `rd3d::CDevice3D::Reset` · `0x1451ec098` · `0x141cd0ff3` | INFERRED |
|  | `rd3d::CDynamicResourcePool12::Allocate` · `0x1451f8be8` · `0x141d60636` | INFERRED |
|  | `rd3d::CDynamicResourcePool12::Create` · `0x1451f8b60` · `0x141d60287`, `0x141d603f2` | INFERRED |
|  | `rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject` · `0x1451f82e0` · `0x141d4be4d` | INFERRED |
|  | `rd3d::CEffectFilePass12::DebugCheckRenderTargetFormat` · `0x1451f8508` · `0x141d4d4a0`, `0x141d4d6b6`, `0x141d4d8cf` | INFERRED |
|  | `rd3d::CFence12::Create` · `0x1451f7a18` · `0x141d4445e` | INFERRED |
|  | `rd3d::CFrameBuffer11::Create` · `0x1451f7728` · `0x141d30e56`, `0x141d30fed`, `0x141d311bb`, `0x141d31363`, `0x141d31504`, `0x141d316b2` | INFERRED |
|  | `rd3d::CFrameBuffer12::Create` · `0x1451f8c10` · `0x141d60cc8`, `0x141d60e65`, `0x141d610a3`, `0x141d61238`, `0x141d613da`, `0x141d61575` | INFERRED |
|  | `rd3d::CGPUInfo::DetermineFastestAdapter` · `0x1451f5ec8` · `0x141d085c5` | INFERRED |
|  | `rd3d::CGUIFontWin::Create` · `0x1451f9320` · `0x141d6b9ed` | INFERRED |
|  | `rd3d::CGUIFontWin::Release` · `0x1451f9378` · `0x141d6bd91` | INFERRED |
|  | `rd3d::CGhostObject::Init` · `0x145209bc0` · `0x141e38c3f` | INFERRED |
|  | `rd3d::CIndexBuffer11::Create` · `0x1451f7880` · `0x141d31a8b`, `0x141d31be4` | INFERRED |
|  | `rd3d::CLowPolyData::Add` · `0x1451ec240` · `0x141cd9b44` | INFERRED |
|  | `rd3d::CMessageQueue::Resize` · `0x1451e3a90` · `0x141c364a0` | INFERRED |
|  | `rd3d::CMiscRenderer::UpdateDecalOutlines` · `0x1451fe008` · `0x141d92cd5`, `0x141d92ecd` | INFERRED |
|  | `rd3d::COutputWindow::Create` · `0x1451f6380` · `0x141d0d789`, `0x141d0d941` | INFERRED |
|  | `rd3d::CParticleRenderer::FillParticleStructuredBuffers` · `0x1451ff040` · `0x141d98a71`, `0x141d9926f`, `0x141d99568` | INFERRED |
|  | `rd3d::CParticleRenderer::GetParticlePerConfigBuffer` · `0x1451fee60` · `0x141d98052` | INFERRED |
|  | `rd3d::CParticleRenderer::GetParticlePerConfigDataBuffer` · `0x1451fed68` · `0x141d97d12` | INFERRED |
|  | `rd3d::CParticleRenderer::GetParticlePerDrawCallBuffer` · `0x1451feda0` · `0x141d98392` | INFERRED |
|  | `rd3d::CPermanentGPUDescriptorPool12::AllocateGPUDescriptors` · `0x1451f7318` · `0x141d5bee4`, `0x141d5c703` | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginBackgroundBlur.` · `0x1451fea75` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginBlink.` · `0x1451ffe85` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginBlur.` · `0x1451ff295` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginColorization.` · `0x1451ffa05` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginDistanceField.` · `0x1451fe905` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginDropShadow.` · `0x1451ff385` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginGlow.` · `0x1451ff20d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginIslandShading.` · `0x1451ff6c5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginMatrixTransform.` · `0x1451ff5f5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginRendering.` · `0x1451fe62d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginTextureScroll.` · `0x1451ff4e5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::BeginWorldPositioning.` · `0x1451ff415` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndBackgroundBlur.` · `0x1451ff815` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndBlink.` · `0x1451ffe4d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndBlur.` · `0x1451ff245` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndColorization.` · `0x1451ff175` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndDistanceField.` · `0x1451fe9a5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndDropShadow.` · `0x1451ff45d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndGlow.` · `0x1451ff3c5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndIslandShading.` · `0x1451ff67d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndMatrixTransform.` · `0x1451ff715` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndRendering.` · `0x1451fe5ed` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndTextureScroll.` · `0x1451ff63d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::EndWorldPositioning.` · `0x1451ff535` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::RenderGeometry.` · `0x1451fe5ad` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::RenderSprites.` · `0x1451ff7cd` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetAlphaTest.` · `0x1451feaed` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetBlendMode.` · `0x1451fe6e5` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetPretransformedMatrix.` · `0x1451fe875` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetRenderMode.` · `0x1451fe73d` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetSoftMaskParams.` · `0x1451fe965` · (no direct ref) | INFERRED |
|  | `rd3d::CPhoenixRenderer::SetTexture.` · `0x1451fe7bd` · (no direct ref) | INFERRED |
|  | `rd3d::CPostSequenceCompiler::GetGlobalTexture` · `0x14520f568` · `0x141eeb09d`, `0x141eeb28c` | INFERRED |
|  | `rd3d::CPostSequenceCompiler::MarkError` · `0x14520f5c8` · `0x141eedfa9` | INFERRED |
|  | `rd3d::CPostSequenceCompiler::ParseDefinesString` · `0x14520f618` · `0x141eece33`, `0x141eed09a`, `0x141eed209`, `0x141eed37b`, `0x141eed4ed`, `0x141eed83e` | INFERRED |
|  | `rd3d::CPostSequenceLexer::MarkError` · `0x14520f970` · `0x141eef817` | INFERRED |
|  | `rd3d::CPostSequenceParser::MarkError` · `0x1452102f0` · `0x141ef2263`, `0x141ef25cc` | INFERRED |
|  | `rd3d::CRenderEngine::BeginFrame` · `0x1451e4a40` · `0x141c40e15`, `0x141c4126b` | INFERRED |
|  | `rd3d::CRenderEngine::Create` · `0x1451e48b0` · `0x141c3f902`, `0x141c3fafa`, `0x141c40041`, `0x141c401a8` | INFERRED |
|  | `rd3d::CRenderEngine::DefineRenderPassIO` · `0x1451e3d70` · `0x141c3dc3b` | INFERRED |
|  | `rd3d::CRenderEngine::TestDevice` · `0x1451e4940` · `0x141c40a21` | INFERRED |
|  | `rd3d::CRenderInterface::DumpUGLUTLeaks` · `0x1451e50a0` · `0x141c57509`, `0x141c579e0` | INFERRED |
|  | `rd3d::CRenderInterface::ProcessSessionCreate` · `0x1451e5160` · `0x141c6329a` | INFERRED |
|  | `rd3d::CRenderInterface::ProcessSessionCreateEmptyIsland` · `0x1451e52b0` · `0x141c63d1e` | INFERRED |
|  | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` · `0x1451e51f0` · `0x141c6371d` | INFERRED |
|  | `rd3d::CRenderInterface::ProcessSessionDelete` · `0x1451e51a8` · `0x141c634ae` | INFERRED |
|  | `rd3d::CRenderInterface::ProcessSessionDeleteTerrain` · `0x1451e5250` · `0x141c6396f` | INFERRED |
|  | `rd3d::CSession::DoFinalizeLoading` · `0x145201048` · `0x141dbfa14`, `0x141dbff8e` | INFERRED |
|  | `rd3d::CSession::LoadIsland` · `0x1452010a8` · `0x141dbebd2` | INFERRED |
|  | `rd3d::CSession::ProcessResource` · `0x145200fc0` · `0x141dbdf4c`, `0x141dbe207` | INFERRED |
|  | `rd3d::CSessionManager::CreateSession` · `0x14520bd58` · `0x141e96e4c` | INFERRED |
|  | `rd3d::CSessionManager::ReleaseSession` · `0x14520beb8` · `0x141e97031`, `0x141e971c2` | INFERRED |
|  | `rd3d::CSessionTerrain::CreateVegetateMask` · `0x145201638` · `0x141dcd8bf` | INFERRED |
|  | `rd3d::CShaderManager12::GetD3DRootSignature` · `0x1451f8f48` · `0x141d5a34c`, `0x141d5a536` | INFERRED |
|  | `rd3d::CShaderManager::InitDirectories` · `0x14520b8c8` · `0x141e9a199`, `0x141e9a5c1`, `0x141e9aba5` | INFERRED |
|  | `rd3d::CStaticResourcePool12::Allocate` · `0x1451f9168` · `0x141d6700e`, `0x141d671cd` | INFERRED |
|  | `rd3d::CStaticResourcePool12::Create` · `0x1451f90d0` · `0x141d66b24`, `0x141d66c8e` | INFERRED |
|  | `rd3d::CStatisticsManager::BenchmarkStopped` · `0x14520c728` · `0x141eb16e2` | INFERRED |
|  | `rd3d::CStreamedTexture::UpdateBaseTextureData` · `0x145201878` · `0x141dd0eaa` | INFERRED |
|  | `rd3d::CStructuredBuffer11::Create` · `0x1451f77f0` · `0x141d342e3`, `0x141d34436`, `0x141d345bf`, `0x141d3474d` | INFERRED |
|  | `rd3d::CTerrainIsland::SerializeBinary` · `0x1452014f8` · `0x141dd791c` | INFERRED |
|  | `rd3d::CTexture12::CreateViews` · `0x1451f9258` · `0x141d69273` | INFERRED |
|  | `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptor` · `0x1451f7358` · `0x141d3afa6`, `0x141d3b31b` | INFERRED |
|  | `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptors` · `0x1451f74b0` · `0x141d39a30`, `0x141d39bac`, `0x141d3a585`, `0x141d3a764`, `0x141d5cef0` | INFERRED |
|  | `rd3d::CUndiscoveredManager::Create` · `0x14520d350` · `0x141ec2083` | INFERRED |
|  | `rd3d::CVertexBuffer11::Create` · `0x1451f78f8` · `0x141d36de3`, `0x141d36f34` | INFERRED |
|  | `rd3d::CommandQueueFenceHandle12::CommandQueueFenceHandle12` · `0x1451f81d0` · `0x141d6d719` | INFERRED |
|  | `rd3d::IntegrateOrientationTransformer` · `0x1452023c8` · `0x141df3c1a` | INFERRED |
|  | `rd3d::IsRedundantTransformer` · `0x145202310` · `0x141df3507` | INFERRED |
|  | `rd3d::OptimizeCfg` · `0x145202618` · `0x141df59e4`, `0x141df5d05`, `0x141df5e6e`, `0x141df6014` | INFERRED |
|  | `rd3d::OptimizeFileConfig` · `0x145202538` · `0x141df5253` | INFERRED |
|  | `rd3d::OptimizePropContainers` · `0x1452024b8` · `0x141df5499`, `0x141df57fa` | INFERRED |
|  | `rd3d::OptimizeProps` · `0x145202388` · `0x141df4793` | INFERRED |
|  | `rd3d::OptimizeTransformers` · `0x145202448` · `0x141df4ace`, `0x141df4d18` | INFERRED |
| 13. What this proves | The Python layer exposes `render.benchmark*` and `SessionCameraControl`/`RenderEnableFlagType` | INFERRED |

### 2.E2 Evidence — engine render map (create / begin / end frame, slots) (source `anno1800/reference/testings/RD3D-RENDER-MAP.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Ghidra 12.2, project `ghproj/Anno1800` (272,473 functions), all work done with `-readOnly`. | tooling |
|  | Raw verbatim decompilations for every function below: `RD3D-DECOMPILED.txt`. | INFERRED |
|  | top of the function, e.g. `"rd3d::CRenderEngine::Create"` / | INFERRED |
|  | `"D:\Projects\Anno7\Source\Components\RenderEngine\Common\RenderEngine.cpp"`). | INFERRED |
|  | Everything else is labelled `FUN_xxxxxxxx` plus a role inferred from the code, and the | INFERRED |
| 0. Corrections to the earlier notes (evidence-backed) | `BeginFrame` is the only frame driver · `BeginFrame` `0x141c40ce0` **and** `EndFrame` `0x141c412f0` · `EndFrame` walks the same tables and is called from `0x141c54de8` (`FUN_141c54c40`) | INFERRED |
| 1. Method inventory | `0x141c34cd0` · `CEngineSettings::CEngineSettings` · — · `0x141c3f810` (`Create`) · 0x1b8 bytes; writes `"CEngineSettings"`; vptr `0x1451f1968`; quality defaults | INFERRED |
|  | `0x141c35110` · `CEngineSettings::~CEngineSettings` · 0 · — · clears `DAT_1462bc5e8`, frees 0x1b8 | INFERRED |
|  | `0x141c35170` · `CEngineSettings::LoadDefaultXml` · — · `0x141c3f86x` (`Create`) · loads `data/config/engine/enginesettings/default.xml`, or `extended.xml` when `*(this+0xe5) & 2` | INFERRED |
|  | `0x141c352e0` · `CEngineSettings::ReadXml` · — · `0x141c356d0`→`0x141c35560` · parses `EngineSettings`/`ViewDistance`/`QualityLevel%d`; writes `+0x4c..+0x7c` | INFERRED |
|  | `0x141c35560` · `CEngineSettings::LoadFromXmlDocument` · 6 · (virtual) · validates the XML doc, opens `EngineSettings`, calls `ReadXml` | INFERRED |
|  | `0x141c356d0` · `CEngineSettings::Apply` · 11 · (virtual) · calls own vtable `+0x30`, then `FUN_141c42600(engine, this+8, -3)` | INFERRED |
|  | `0x141c35770` · `CEngineSettings::SetQualityBlock` · — · `0x141c42600` · clamps 13 quality ints, sets dirty bits in `+0x1b0` | INFERRED |
|  | `0x141c376e0` · `CRenderEngine::CRenderEngine` · — · `0x141c43a56`, `0x141c43a87` · 0x410 bytes, vptr `0x1451f18c0`, zeroes all 40+26 slots, creates `CTempAllocatorInternal` | INFERRED |
|  | `0x141c37ab0` · `CRenderEngine::~CRenderEngine` (body) · — · `0x141c37a7f`, `0x141d1d047`, `0x141d37707` · frees vectors at `+0x318`, `+0x330`, `+0x348`, `+0x360` | INFERRED |
|  | `0x141c43a10` · `CRenderInterface::CreateEngine` · — · `0x1400e2518` (`FUN_1400e2320`) · allocates 0x410, chooses backend vtable from `*param_3`, calls `Create`; then builds render-target containers | INFERRED |
|  | `0x141c43ba0` · `CRenderInterface::ReleaseEngine` · — · `0x141c43a10` · releases the interface's 8 vectors + engine | INFERRED |
|  | `0x141c402e0` · `CRenderEngine::CopySettings` · — · `Create` · copies the 0x58-byte settings block from `param_2` | INFERRED |
|  | `0x141c40500` · `CRenderEngine::ReleaseAll` · — · `Create`, dtor · releases managers/renderers/sessions | INFERRED |
|  | `0x141c40930` · `CRenderEngine::TestDevice` · — · `0x141c40d17` (`BeginFrame`) · device test, retry loop with `Sleep(1000)` | INFERRED |
|  | `0x141c40b60` · `CRenderEngine::EssentialsLoaded` · — · `TestDevice` · polls 26 renderers `+0x28`, 40 managers `+0x30`, sessions `+0x18`/`+0x20` | INFERRED |
|  | `0x141c40ce0` · `CRenderEngine::BeginFrame` · — · `0x141c5c9e3` (`FUN_141c5c930`), `0x141c618de` (`FUN_141c612b0`) · frame start | INFERRED |
|  | `0x141c3dcd0` · `CRenderEngine::ApplyRenderScale` · — · `FUN_141c398e0` · scales two ints by the dynamic-resolution factor | INFERRED |
|  | `0x141c3dd70` · `CRenderEngine::CreateManager` (generic) · — · `0x141d1d416`, `0x141d37db7` · 40-case switch | INFERRED |
|  | `0x141c37c30` · `CRenderEngine::CreatePassRenderers` · — · `0x141c3fe71` (`Create`) · pass id → pass-renderer object | INFERRED |
|  | `0x141c389b0` · `CRenderEngine::RegisterPasses` · — · `0x141c3fe79` (`Create`) · the whole pass graph, 70 registrations | INFERRED |
|  | `0x141c398e0` · `CRenderEngine::DefineAllRenderPassIO` · — · `0x141c3fed7` (`Create`) · ~150 `DefineRenderPassIO` calls | INFERRED |
|  | `0x141c41ad0` · `CRenderEngine::CreatePassRendererEx` · — · `0x141c37c30` · creates pass renderers 1 and 3 | INFERRED |
|  | `0x141c38930` · `CRenderEngine::BindRenderTargets` · — · `0x141c37c30` · links pass renderer `+0x18[i]` to another pass renderer's `+0x18[j]`, appends to `+0x188` | INFERRED |
|  | `0x141c42170` · `CRenderEngine::ExecutePassList` · 2 · (virtual) · iterates a pass object's 0x20-byte records | INFERRED |
|  | `0x141c423d0` · `CRenderEngine::ExecutePass` · — · `0x141c420e3` · same for one pass | INFERRED |
|  | `0x141c42600` · `CRenderEngine::ApplySettings` · — · `0x141c3f9f7`, `0x141c3fa0b`, `0x141c35749`, `0x1400e87ae` · settings → device + manager notification | INFERRED |
|  | `0x141c42b00` · `CRenderEngine::ResetPassTargets` (decompiled: clears `pass+0x90=pass+0x88`, `pass+0xc8=pass+0xc0`, then builds resource-dependency descriptors for the ids in `+0x360`) · — · `0x141c412f0` · **not** a "pass-less path" | INFERRED |
|  | `0x141c42960` · `CRenderEngine::EndFrameGpuMarkers` · — · `0x141c412f0` · Aftermath/GPU marker flush | INFERRED |
| 2. `CRenderEngine` object layout (0x410 bytes) | `+0x008` · `std::string` · engine/allocator name (ctor `FUN_1400dce70`) | INFERRED |
|  | `+0x0f0 .. +0x22f` · `void*[40]` · **managers**, index = manager id 0..0x27 (`CreateManager`) | INFERRED |
|  | `+0x230 .. +0x2ff` · `void*[26]` · **renderers**, index = renderer id 0..0x19 (`CreateRenderer`) | INFERRED |
|  | `+0x318/0x320/0x328` · `std::vector<void*>` · per-pass record lists, index = pass id (each entry → `std::vector<PassRecord>`, stride 0x20) | INFERRED |
|  | `+0x330/0x338/0x340` · `std::vector<void*>` · 6 **sessions** (`Create` slot `+0x40` called 6 times) | INFERRED |
|  | `+0x348/0x350/0x358` · `std::vector<void*>` · **pass renderers**, index = pass id 0..0x12 | INFERRED |
|  | `+0x360/0x368/0x370` · `std::vector<int>` · ids of pass renderers that were created | INFERRED |
|  | `+0x390` · `bool` · deferred GPU marker pending | INFERRED |
|  | `+0x3b0/0x3b8/0x3bc` ·  · marker name size / x / y | INFERRED |
|  | `+0x3ec` · `int` · frame counter | INFERRED |
| 3. `CRenderEngine::Create` — `0x141c3f7b0` | `FUN_14004ee50(&uStack_48);` | INFERRED |
|  | Error codes returned: `0x44e` manager-not-ready (line 0x4d9), `0x44f` manager-not-ready | INFERRED |
|  | (line 0x525), `0x450` renderer-not-ready (line 0x54d), `0x451` session init failed. | INFERRED |
| 4. `CRenderEngine::TestDevice` — `0x141c40930` | Log tag: `"rd3d::CRenderEngine::TestDevice"` (`RenderEngine.cpp`). | INFERRED |
| 7. `CRenderEngine::EndFrame` — `0x141c412f0` | 5. If `+0x3c0` (Aftermath) and no explicit pass → `FUN_141d0c390()`. | INFERRED |
|  | 7. For each created pass id in `+0x360`: `passRenderer->vtable+0x18(passRenderer)` when its | INFERRED |
|  | 8. If `(+0x300 & 1) == 0` → `(**…(TLS+0x1560)+0x30)+0x38)()` (UI/Phoenix flush), else | INFERRED |
|  | 13. If Aftermath and `FUN_141d0bf80()` → `FUN_141c42960`. | INFERRED |
|  | frame-time bookkeeping (`+0x3f0`, statistics at `DAT_1462bc818 + 0x36510/0x6e208`). | INFERRED |
|  | 16. Reset every pass renderer's `+0xd` flag and its `+0x18..0x38` sub-objects' bit0. | INFERRED |
| `CRenderEngine::RegisterPasses` — `0x141c389b0` (the pass graph) | 0x0b · Z pre-pass (`Terrain/Streets/Decals/CutOut/Model/Props`) · 6 | INFERRED |
| 9. Renderer table — the 26 renderers at `+0x230` | > * **`CPhoenixRenderer` is renderer 0x11 with vtable `0x1451fc4f0`**, proven by content: slot 2 | INFERRED |
|  | >   `./Logs/PhoenixRendererDumps/PHOENIXDUMP`, and its dtor is `operator delete(this, 0x440)`, | INFERRED |
|  | 0x01 · 0x1e0 · `0x1451fc358` · `0x141da4cb0` · terrain renderer · `Terrain (Z Pre-Pass)`, `Terrain Shadow`, `Terrain Reflection`, `Terrain` | INFERRED |
|  | 0x03 · 0x68 · `0x1451fc400` · inline · street renderer · `Streets (Z Pre-Pass)`, `Streets` | INFERRED |
|  | 0x04 · 0xa8 · `0x1451fcc90` · inline · decal renderer · `Decals (Z Pre-Pass)` | INFERRED |
|  | 0x07 · 0x38 · `0x1451fbd88` · inline · SSAO · `SSAO` | INFERRED |
|  | 0x0a · 0x1a88 · `0x1451fcae8` · `0x141d95f80` · **CParticleRenderer** · `Wave Particles`, `Early Particles`, `Particles After Transparent`, `Particle Reflection` | INFERRED |
|  | 0x0b · 0x140 · `0x1451fbe50` · inline · sky · `Sky (after opaque)` | INFERRED |
|  | 0x0d · 0x30 · `0x1451fca20` · inline · ImGui · `ImGui` | INFERRED |
|  | 0x0e · 0x178 · `0x1451fc890` · inline · light volumes / lens flare · `Transparent Light Volumes`, `Light Lens-Flares`, `Copy SSR Source Targets` | INFERRED |
|  | 0x11 · 0x440 · `0x1451fc4f0` · `0x141d99810` · Phoenix / UI · `Phoenix` | INFERRED |
|  | 0x12 · 0x80 · `0x1451fc6d8` · inline · physics · `Physics Shadow`, `Physics`, `Transparent Physics` | INFERRED |
|  | 0x13 · 0xf8 · `0x1451fd1d8` · inline · borderline · `BorderLine` | INFERRED |
|  | 0x14 · 0x200 · `0x1451fc7c8` · `0x141d90530` · arrows / misc · `Opaque Arrows (e.g. under-water)`, `Misc (Arrows etc.)` | INFERRED |
|  | 0x15 · 0xa0 · `0x1451fd010` · inline · environment / cloud · `Transparent Environment`, `CloudLayer, Rain & Snow etc.` | INFERRED |
|  | 0x16 · 0xe8 · `0x1451fc290` · inline · underwater · `Underwater` | INFERRED |
|  | 0x17 · 0x40b0 · `0x1451fc1a0` · inline · undiscovered · `Undiscovered` | INFERRED |
|  | reference (`0x141d92cd5`) lies inside `FUN_141d92a40`, which belongs to the class whose ctor is | INFERRED |
|  | refs `0x141d8790d`/`0x141d87a90` lie in `FUN_141d87840`, class ctor `0x141d887f0` (renderer 0x0f). | INFERRED |
| 10. Pass-renderer table — the objects at `+0x348` (indexed by pass id) | `0x141c38930(engine, passA, idxA, _, idxB)` links `passRenderer[passA]->+0x18[idxA]` to | INFERRED |
|  | `passRenderer[0x12]->+0x18[idxB]` by pushing the pointer into `passRenderer[passA]->+0x188` | INFERRED |
| 11. Manager table — the 40 managers at `+0xf0` | 0x00 · 0xb8 · `0x141e52e50`, vtable `0x1451f4990` · variant-0/1 override | INFERRED |
|  | 0x01 · 0x6e2d8 · `0x141eb06c0` · largest manager | INFERRED |
|  | 0x02 · 0xf8 · `0x141d2c000` · override | INFERRED |
|  | 0x04 · 0x290 · `0x141e97670`, vtable `0x1451f4648` · override | INFERRED |
|  | 0x05 · 0xc0 · `0x141e7a360`, vtable `0x1451f4730` · override | INFERRED |
|  | 0x06 · 0x360 · `0x141e663e0`, vtable `0x1451f48e8` · override | INFERRED |
|  | 0x09 · 0x4e38 · `0x141e957a0` ·  | INFERRED |
|  | 0x0a · 0xae0 · vtable `0x145208698` ·  | INFERRED |
|  | 0x0b · 0x60 · vtable `0x1452076a0` ·  | INFERRED |
|  | 0x0c · 0x118 · `0x141e7f150` ·  | INFERRED |
|  | 0x0d · 0x120 · `0x141e7d1f0` ·  | INFERRED |
|  | 0x10 · 0x1e8 · `0x141e52010` ·  | INFERRED |
|  | 0x11 · 0x210 · `0x141e69390` ·  | INFERRED |
|  | 0x12 · 0x78 · vtable `0x1452080b8` ·  | INFERRED |
|  | 0x13 · 0x4600 · `0x141e53930` ·  | INFERRED |
|  | 0x15 · 0x80 · vtable `0x145208750` ·  | INFERRED |
|  | 0x16 · 0x38 · vtable `0x145206ea8` ·  | INFERRED |
|  | 0x17 · 0x400 · `0x141e873e0` ·  | INFERRED |
|  | 0x18 · 0x68 · vtable `0x145206f40` ·  | INFERRED |
|  | 0x1a · 0x10 · vtable `0x145206c48` ·  | INFERRED |
|  | 0x1b · 0x4688 · `0x141ec2320` ·  | INFERRED |
|  | 0x1e · 0xd0 · `0x141e4cef0` ·  | INFERRED |
|  | 0x1f · 0x48 · vtable `0x145207738` ·  | INFERRED |
|  | 0x22 · 0x48 · vtable `0x145206730` ·  | INFERRED |
|  | 0x23 · 0x228 · `0x141e70160` ·  | INFERRED |
|  | 0x24 · 0x88 · vtable `0x1452081e8` ·  | INFERRED |
|  | 0x26 · 0x188 · `0x141e75b40`, vtable `0x1451f4830` · override | INFERRED |
|  | 0x27 · 0x228 · `0x141e76ab0` ·  | INFERRED |
|  | `+0x08` · `IsReady()` (BeginFrame/EndFrame gate) | INFERRED |
|  | `+0x10` · `EssentialsLoaded()` (Create check) | INFERRED |
|  | `+0x18` · `PostInitReady()` (Create check #2) | INFERRED |
|  | `+0x38` · `Init()` (called once after creation) | INFERRED |
| 13. NOT FOUND | `rd3d::CPhoenixRenderer` code · All 33 `rd3d::CPhoenixRenderer::*` strings at `0x1451fe5ad..0x1451ffe85` have **no RIP-relative reference** in executable memory (`AsciiFind` reports `(no direct ref)`); the class is therefore either dead-stripped or reached only through a vtable built from data. Renderer 0x11 is the best candidate (`Phoenix` pass binds renderer 0x11) but the vtable `0x1451fc4f0` cannot be tied to the name. | INFERRED |
|  | `+0x300..+0x318` gap · The ctor only zeroes `+0x304` and `+0x310` there; no code reads `+0x308`/`+0x30c` in the recovered functions. | INFERRED |
|  | `CRenderEngine` vtable slot 3 and 4 semantics · Slot 3 is a CFG placeholder, slot 4 is a shared trivial stub (`AK::WriteBytesCount::Bytes`); no caller was found for either. | INFERRED |
| ```141c34cd0``` | `FUN_14004f460(puVar1,"CEngineSettings",0xf);` | INFERRED |
|  | `*(undefined4 *)((longlong)param_1 + 0x14c) = 0x3d4ccccd;` | INFERRED |
|  | `if (4 < uVar5) goto LAB_141c35024;` | INFERRED |
|  | `FUN_141cfd7d0(plVar8,5);` | INFERRED |
|  | `lVar6 = thunk_FUN_14f92d040(uVar5,param_1[0x34],5 - uVar5);` | INFERRED |
|  | `thunk_FUN_14f8db090();` | INFERRED |
|  | `thunk_FUN_14f8dcd00();` | INFERRED |
| ```141c352e0``` | `FUN_14008b120(param_2,puVar5);` | INFERRED |
|  | `FUN_141c72190(lVar11,param_2);` | INFERRED |
|  | `FUN_14008b280(param_2,puVar5);` | INFERRED |
|  | `FUN_141cf6a00(param_2,0,lVar11);` | INFERRED |
|  | `FUN_14004f180(auStack_80);` | INFERRED |
| ```141c35560``` | `FUN_140074790(&ppuStack_1e8);` | INFERRED |
|  | `FUN_14008a4e0(auStack_148);` | INFERRED |
|  | `FUN_14008f460(auStack_70,&ppuStack_1e8);` | INFERRED |
|  | `FUN_14008a6d0(auStack_148);` | INFERRED |
|  | `FUN_14007f3e0();` | INFERRED |
| ```141c37c30``` | `if (*piVar4 == 0xe) goto LAB_141c37ced;` | INFERRED |
|  | `if (*piVar4 == 0xb) goto LAB_141c37d98;` | INFERRED |
|  | `if (*piVar4 == 0xd) goto LAB_141c37e45;` | INFERRED |
|  | `if (*piVar4 == 9) goto LAB_141c37ef5;` | INFERRED |
|  | `if (*piVar4 == 10) goto LAB_141c37fa5;` | INFERRED |
|  | `if (*piVar4 == 0x12) goto LAB_141c38058;` | INFERRED |
|  | `if (*piVar4 == 4) goto LAB_141c380ff;` | INFERRED |
|  | `if (*piVar4 == 5) goto LAB_141c381a4;` | INFERRED |
|  | `if (*piVar4 == 6) goto LAB_141c3824f;` | INFERRED |
|  | `if (*piVar4 == 7) goto LAB_141c382f4;` | INFERRED |
|  | `if (*piVar4 == 8) goto LAB_141c383e7;` | INFERRED |
|  | `if (*piVar4 == 0x10) goto LAB_141c38542;` | INFERRED |
| ```141c3dd70``` | `DAT_1462bc770 = puVar6;` | INFERRED |
|  | `DAT_1462bc7b8 = puVar6;` | INFERRED |
|  | `DAT_1462bc730 = puVar6;` | INFERRED |
|  | `DAT_1462bc720 = puVar6;` | INFERRED |
|  | `DAT_1462bc760 = puVar6;` | INFERRED |
|  | `DAT_1462bc7a0 = puVar6;` | INFERRED |
|  | `DAT_1462bc6f8 = puVar6;` | INFERRED |
|  | `DAT_1462bc7d8 = puVar6;` | INFERRED |
| ```141c3d9f0``` | `if (uVar7 < (ulonglong)(lVar2 - lVar3 >> 3)) goto LAB_141c3dab7;` | INFERRED |
|  | `FUN_140f1e8c0(plVar1,uVar6);` | INFERRED |
|  | `FUN_141cf4d80(lVar3,puVar4,&bStack_38);` | INFERRED |
| ```141c3e920``` | `DAT_1462bc660 = puVar3;` | INFERRED |
|  | `DAT_1462bc6c8 = puVar3;` | INFERRED |
|  | `DAT_1462bc630 = puVar3;` | INFERRED |
|  | `DAT_1462bc6a0 = puVar3;` | INFERRED |
|  | `DAT_1462bc678 = puVar3;` | INFERRED |
|  | `DAT_1462bc6b8 = puVar3;` | INFERRED |
|  | `DAT_1462bc648 = puVar3;` | INFERRED |
|  | `DAT_1462bc640 = puVar3;` | INFERRED |
|  | `DAT_1462bc6d8 = puVar3;` | INFERRED |
| ```141c412f0``` | `FUN_1443d62dc();` | INFERRED |
|  | `iVar14 = (*DAT_144ec9420)(&lStackX_10);` | INFERRED |
|  | `uVar20 = (ulonglong)(lVar21 * 1000000) / *(ulonglong *)(lVar25 + 0x10);` | INFERRED |
|  | `lVar21 = SUB168(ZEXT816(0x624dd2f1a9fbe77) * auVar10,8);` | INFERRED |
|  | `*(int *)(lVar25 + 0x6e20c) = *(int *)(lVar25 + 0x6e20c) + 1;` | INFERRED |
|  | `FUN_140708a70(lVar25 + 0x6e210);` | INFERRED |
|  | `if (100 < *(ulonglong *)(lVar25 + 0x6e230)) {` | INFERRED |
|  | `*(undefined8 *)(lVar25 + 0x6e228) = 0;` | INFERRED |
|  | `lVar21 = *(longlong *)(lVar25 + 0x6e2d0);` | INFERRED |
|  | `FUN_141f1d580(lVar21,puVar7,&uStackX_18,puVar2,(ulonglong *)(lVar25 + 0x36508));` | INFERRED |
|  | `plVar16 = DAT_1462d7738;` | INFERRED |
|  | `if (((*DAT_1462d7738 == 0) \|\| (iVar14 = (*DAT_144ec95d8)(), iVar14 == 0)) && (*plVar16 != 0)) {` | INFERRED |
|  | `FUN_1443e9800(*puVar23);` | INFERRED |
| ```141c42170``` | `FUN_140138760();` | INFERRED |
| ```141c43a10``` | `FUN_141fa5380(puVar1);` | INFERRED |
| ```141c42600``` | `thunk_FUN_14f92e160(iVar9,&lStack_78);` | INFERRED |
| ```141d1d0b0``` | `DAT_1462bc610 = puVar4;` | INFERRED |
|  | `DAT_1462bc628 = puVar4;` | INFERRED |
|  | `DAT_1462bc620 = puVar4;` | INFERRED |
| ```141c376e0``` | `(*DAT_144ec95c0)(lVar2);` | INFERRED |
| ```141c37ab0``` | `(*DAT_144ec95c8)();` | INFERRED |

## 3. Device layer, swapchain, present (digest; detail §3.E1 DEVICE12, §3.E2 SESSION, §11.E3, §3.E3)

- `CDevice3D12` vtable `0x1451f3b70` (0x330 B), `CDevice3D11` `0x1451f5210` (0x300 B), base `CDevice3D` `0x1451ec6a0`. Feature level 12_0 (log).
  Device singleton `[0x1462bc820]`. `Present 0x141d453d0` (slot 6): swapchain `[device+0x258]`, `IDXGISwapChain::Present` slot 8, interval
  `[[0x1462bc5e8]+0x70]`, flags 0 — the only Present in the image; **no frame-latency path** (no `IDXGISwapChain2/3` GUID, no waitable,
  no `Present1`, no sleep). **CONFIRMED** (`141d453e6..141d4542c`).
- Swapchain `SetupSwapChain 0x141d461d0`: size `window+0x64/+0x68`, format `formatTable[dev+0x10]` (`0x1451f5920`), SampleDesc {1,0}, Usage
  `0x20`, BufferCount 2, Scaling 0, SwapEffect 4 `FLIP_DISCARD`, AlphaMode 3, Flags 2 `ALLOW_MODE_SWITCH`; `MakeWindowAssociation(hwnd, 7)`;
  resize `ResizeBuffers(2, …)` + both `CFrameBuffer12`. Window styles `0x00CF0000` / `0x00CA0000` / `0x80080000`; `COutputWindow::Create
  0x141d0d6b0` (`RegisterClassExW 0x141d0dcb8`, `CreateWindowExW 0x141d0dbce`), no DPI API.
- Frame loop: `PostBeginFrame 0x141c57c90` → `ExecuteBeginFrame 0x141c5c930` → `BeginFrame`; `ProcessEndFrame 0x141c54c40` → `EndFrame` →
  Present at `0x141c41752`.
- Viewer parity (2026-11-07) already matches buffers/effect/scaling/alpha/flags/association/`Present(vsync?1:0)`; do not add a latency
  waitable, `DO_NOT_WAIT` or sleep. Viewer rounds 1-9: §11.E3. D3D12 rules digest: §3.E3.


### 3.E1 Evidence — CDevice3D12 / DXGI device (source `anno1800/reference/testings/RD3D-DEVICE12.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Raw bodies: `RD3D-DEVICE-DECOMPILED.txt` (97 function blocks + disassembly evidence). | INFERRED |
|  | (`*(char**)(log+0xa0) = "rd3d::…"`, with the source path at `log+0xa8` and line number at | INFERRED |
|  | `log+0xb0`). Functions without such a literal are identified by the vtable slot they occupy | INFERRED |
|  | `…\RenderEngine\DirectX12\Device3D\Device3D12.cpp` · `CDevice3D12` | INFERRED |
|  | `…\RenderEngine\DirectX11\Device3D\Device3D11.cpp` · `CDevice3D11` | INFERRED |
|  | `…\RenderEngine\Common\Device3D\Device3D.cpp` · `CDevice3D` | INFERRED |
|  | `…\RenderEngine\Common\Utilities\Window\OutputWindow.cpp` · `COutputWindow` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\CommandTypes12.cpp` · `CommandQueueFenceHandle12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\CommandQueue12.cpp` · `CCommandQueue12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\CommandAllocatorPool12.cpp` · `CCommandAllocatorPool12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\Fence12.cpp` · `CFence12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\BreadcrumbBuffer12.cpp` · `CBreadcrumbBuffer12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Command\CommandContext12.cpp` · `CCommandContext12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Manager\CommandManager12.cpp` · `CCommandManager12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\DescriptorHeap12.cpp` · `CDescriptorHeap12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\CPUDescriptorPool12.inl` · `CCPUDescriptorPool12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\TransientGPUDescriptorPool12.inl` · `CTransientGPUDescriptorPool12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\FrameBuffer12.cpp` · `CFrameBuffer12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\Texture12.cpp` · `CTexture12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\ResourceTypes12.cpp` · `BufferResource12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\DynamicResourcePool12.cpp` · `CDynamicResourcePool12` | INFERRED |
|  | `…\RenderEngine\DirectX12\Resources\StaticResourcePool12.cpp` · `CStaticResourcePool12` | INFERRED |
|  | Settings live in `DAT_1462d7758` (a `CConfig`-like object: `vtable[1]()` returns the HWND, | INFERRED |
|  | `+0x4c + 4*i` = 13 int settings). `DAT_1462bc5e8` / `DAT_1462bc5f0` / `DAT_1462bc608` are | INFERRED |
| 1.1 `CDevice3D12` — vftable `0x1451f3b70`, object size `0x330` | `0x141d445b0` · `CDevice3D12` deleting dtor thunk **(no literal)** · vftable `0x1451f3b70[0]` · calls `FUN_141d445f0` (dtor body `0x141d44d10`), then `operator delete(this, 0x330)` | INFERRED |
|  | `0x141d44780` · `rd3d::CDevice3D12::Create` · class-descriptor vftable slot 1 (via engine class registry); no direct `CALL` xref · copies config, enumerates display modes, `CreateDXGIFactory1`, `CreateDevice`, `CreateCommandQueue(DIRECT)`, MSAA enumeration, `SetupSwapChain`, video-memory query, `CheckFeatureSupport(ARCHITECTURE)` | INFERRED |
|  | `0x141d44d10` · `CDevice3D12` destructor body **(no literal)** · `0x141d445b0`, vftable slot 2 · releases `+0x78`, swapchain `+0x258`, queue `+0x208`, `ID3D12DebugDevice1::ReportLiveDeviceObjects(7)`, device `+0x1f8`, `IDXGIAdapter3` `+0xb8`, factory `+0xb0`, `agsDeInitialize()` | INFERRED |
|  | `0x141d44e30` · `CDevice3D12` "present settings changed" **(no literal)** · vftable slot 3 · `swapchain->GetDesc1` and compares width/height/windowed/frame-latency with settings; returns 1 = unchanged, 3 = changed, 2 = no swapchain | INFERRED |
|  | `0x141d45480` · `CDevice3D12` on-present-failed **(no literal)** · vftable slot 7 · calls `rd3d::CDevice3D::OnPresentFailed`, sets bit0 of `+0xa8` | INFERRED |
|  | `0x141d454a0` · `CDevice3D12` memory-info dump **(no literal)** · vftable slot 8 · formats local/non-local `DXGI_QUERY_VIDEO_MEMORY_INFO` from `+0x268..+0x2a0` | INFERRED |
|  | `0x141d45790` · `CDevice3D12` get back-buffer size **(no literal)** · vftable slot 11 · returns `+0x210`, `+0x214` | INFERRED |
|  | `0x141d457b0` · `CDevice3D12` capture-tool id **(no literal)** · vftable slot 13 · `LoadLibrary` probes: `WinPixCaptureExperiment.dll`→1, `renderdoc.dll`→2, `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`→4, `shimd3d12_64.dll`→5, AGS `RadeonDeveloperPanel.exe`→3, else `-1` | INFERRED |
|  | `0x141d458d0` · `CDevice3D12` feature check **(no literal)** · vftable slot 16 · `0xa0ff < featureLevel(+0x200)`; bit0 of `+0x320` | INFERRED |
|  | `0x141d45b10` · `CDevice3D12` release framebuffers **(no literal)** · vftable slot 18 · 2 × `vtable[4]` on the embedded framebuffers | INFERRED |
|  | `0x141d45b60` · `CDevice3D12` msaa/depth active **(no literal)** · vftable slot 25 · `+0x318 >= 2 ·  · +0x31c != 0` | INFERRED |
|  | `0x141d45b80` · `CDevice3D12` enumerate MSAA modes **(no literal)** · vftable slot 26; called by `Create` · `ID3D12Device::CheckFeatureSupport(4 = MULTISAMPLE_QUALITY_LEVELS, …)` for sample counts 0..0x20, for the colour and the depth format, inserts the surviving counts into the vector at `+0x40` | INFERRED |
|  | `0x141d45d10` · `CDevice3D12` select msaa mode **(no literal)** · vftable slot 27 · picks entry `i` from `+0x40`, writes `+0x318` (count) / `+0x31c` (quality) | INFERRED |
|  | `0x141d45d70` · `CDevice3D12` fill adapter/device info **(no literal)** · vftable slot 29 · copies `+0x1c0..+0x1d8`, name string from `+0xc0` | INFERRED |
|  | `0x141d45e00` · `CDevice3D12` set debug name **(no literal)** · vftable slot 30 · `SetPrivateData(WKPDID_D3DDebugObjectName, 0x104, name)` | INFERRED |
|  | `0x141d45e50` · `rd3d::CDevice3D12::CreateDevice` · `0x141d44780` · `D3D12CreateDevice(adapter, 0xc000, IID_ID3D12Device)` + `QueryInterface(IID_IDXGIAdapter3)` | INFERRED |
|  | `0x141d46580` · `CDevice3D12` video-memory query **(no literal)** · `0x141d44780` · 2 × `IDXGIAdapter3::QueryVideoMemoryInfo(0, 0/1, &…)` into `+0x268` / `+0x288` | INFERRED |
| 1.2 `CDevice3D11` — vftable `0x1451f5210`, object size `0x300` | `0x141d1fcd0` · `CDevice3D11` deleting dtor thunk **(no literal)** · vftable `0x1451f5210[0]` · sets vtables `0x1451f5210`→`0x1451ec688`, frees 0x300 | INFERRED |
|  | `0x141d1fea0` · `rd3d::CDevice3D11::Create` · class-descriptor vftable slot 1 · `CreateDXGIFactory`, `GetAdapter`, `GetDesc`, `D3D11CreateDevice(…, 0xb000, …)`, MSAA enumeration, `ID3DUserDefinedAnnotation`, `SetupSwapChain`, `CheckFeatureSupport` | INFERRED |
|  | `0x141d20f40` · `CDevice3D11` destructor body **(no literal)** · `0x141d1fcd0` · releases annotation `+0x2e8`, device `+0xb0`, adapter `+0x128`, factory `+0xa8`, swapchain `+0x2a8`, `ID3D11Debug::ReportLiveDeviceObjects`-style call, `agsDeInitialize()` | INFERRED |
|  | `0x141d211b0` · `CDevice3D11` "present settings changed" **(no literal)** · vftable slot 3 · compares `+0x260..+0x298` with settings; 1/2/3 | INFERRED |
|  | `0x141d21240` · `rd3d::CDevice3D11::Reset` · vftable slot 4 · `SetupSwapChain`, `ResizeBuffers(2, w, h, fmt, 0)`, `ClearState` | INFERRED |
|  | `0x141d21890` · `CDevice3D11` fence wait + deferred release **(no literal)** · vftable slot 5 · `WaitForSingleObject(event, 0)` until `WAIT_TIMEOUT`, then `context->vtable[0x1d0](obj, 1)` per queued object | INFERRED |
|  | `0x141d21980` · `CDevice3D11` Present **(no literal)** · vftable slot 6 · `IDXGISwapChain::Present(syncInterval, 0)`; on failure slot 7 | INFERRED |
|  | `0x141d21a10` · `CDevice3D11` on-present-failed thunk · vftable slot 7 · `thunk_FUN_141cd1130` | INFERRED |
|  | `0x141d21a20` · `CDevice3D11` info dump **(no literal)** · vftable slot 8 · writes `L"DirectX11\n"` then `CDevice3D::` settings dump | INFERRED |
|  | `0x141d21a60` · `CDevice3D11` get back-buffer size **(no literal)** · vftable slot 11 · `+0x260`, `+0x264` | INFERRED |
|  | `0x141d21a80` · `CDevice3D11` capture-tool id **(no literal)** · vftable slot 13 · annotation `vtable[6]` check, then `renderdoc.dll`→2, `Nvda.Graphics.Interception.dll`/`nvperfapi64.dll`→4, `shimd3d64.dll`→5, else `-1` | INFERRED |
|  | `0x141d21b10` · `CDevice3D11` feature check **(no literal)** · vftable slot 16 · `0xa0ff < featureLevel(+0x120)` | INFERRED |
|  | `0x141d21b40` · `CDevice3D11` clear/begin **(no literal)** · vftable slot 17 · `((obj*)(this+0x2b0))->vtable[1](obj, 0)` | INFERRED |
|  | `0x141d21b50` · `CDevice3D11` end **(no literal)** · vftable slot 18 · `((obj*)(this+0x2b0))->vtable[2]()` | INFERRED |
|  | `0x141d22040` · `CDevice3D11` msaa/depth active **(no literal)** · vftable slot 25 · `+0x2f0 >= 2 ·  · +0x2f4 != 0` | INFERRED |
|  | `0x141d22060` · `CDevice3D11` enumerate MSAA modes **(no literal)** · vftable slot 26; called by `Create` · `ID3D11Device` `vtable+0xf0` `(format, sampleCount, &levels)` for counts 0..0x20, colour + depth format | INFERRED |
|  | `0x141d22230` · `CDevice3D11` select msaa mode · vtable slot 27 · as D3D12 variant | INFERRED |
|  | `0x141d22290` · `CDevice3D11` fill adapter/device info · vtable slot 29 · copies `+0x230..+0x250`, name from `+0x130` | INFERRED |
|  | `0x141d22320` · `CDevice3D11` get debug name · vtable slot 30 · `GetPrivateData(WKPDID_D3DDebugObjectName, 0x104, buf)` | INFERRED |
|  | `0x141d22370` · `rd3d::CDevice3D11::GetAdapter` · `0x141d1fea0` · `IDXGIFactory::EnumAdapters` by index, or enumerate and match the `DXGI_ADAPTER_DESC` description | INFERRED |
|  | `0x141d22760` · `rd3d::CDevice3D11::SetupSwapChain` · `0x141d1fea0`, `0x141d21240` · `IDXGIFactory::CreateSwapChain` with `DXGI_SWAP_CHAIN_DESC`, `MakeWindowAssociation(hwnd, 7)`, optional `SetFullscreenState` | INFERRED |
| 1.3 Shared base `CDevice3D` — vftable `0x1451ec6a0` | `0x141cce880` · `CDevice3D` constructor body **(no literal)** · — · initialises the base fields (`+0x1c = 0x7f7fffff`, `+0x20 = 0xff01`, `+0x28 = 0x4000`, flags `+0x6c`) | INFERRED |
|  | `0x141cd1120` · `CDevice3D` dtor thunk · vftable slot 3 · — | INFERRED |
|  | `0x141cd13c0` · `CDevice3D` settings dump **(no literal)** · `0x141d454a0`, `0x141d21a20` · `"\nResolution: %dx%d\n"`, `"\nSettings:"`, 13 × `" %hs: %d"` | INFERRED |
|  | `0x141cd1540` · `CDevice3D` begin event **(no literal)** · vtable slot 16 (base), 19 (derived) · obtains the annotation object from `DAT_1462bc750->vtable[0xb0]`, `vtable[5](obj)` | INFERRED |
|  | `0x141cd1590` · `CDevice3D` set marker **(no literal)** · vtable slot 17/20 · `annotation->vtable[9](obj, 0, 0, 1)` | INFERRED |
|  | `0x141cd15b0` · `CDevice3D` end event **(no literal)** · vtable slot 18/21 · `annotation->vtable[6]()`, release | INFERRED |
|  | `0x141cd1600` · `CDevice3D` mip dimension helper **(no literal)** · slot 9 in the base vtable, slot 12 in both derived vtables · `switch(formatEnum)` → `size`, `size>>1`, `size-1`, `size/3`, `size/5`, `size/6`, `size/7`, `size>>3`, `size/9`, `size/10` | INFERRED |
|  | `0x141cd1730` · `CDevice3D` clear mode list · vtable slot 22 · frees the 0x30-byte entries at `+0x40` | INFERRED |
|  | `0x141cd17b0` · `CDevice3D` mode count · vtable slot 23 · `(end-begin)/0x30` | INFERRED |
|  | `0x141cd17e0` · `CDevice3D` insert mode (sorted by `+0x28`) · `0x141d45b80`, `0x141d22060` · — | INFERRED |
|  | `0x141d21ee0` · pack RGBA float→`0xAARRGGBB` **(no literal)** · vtable slot 22 of both derived vtables · helper | INFERRED |
|  | `0x141d21f60` · unpack `0xAARRGGBB`→RGBA float · vtable slot 23 · helper | INFERRED |
|  | `0x141d21fd0` · pack RGBA float→`R10G10B10A2` · vtable slot 24 · helper | INFERRED |
| 1.4 DXGI / adapter / window | `0x141d07680` · adapter by index **(no literal)** · `0x141d08aa0`, `0x141d07980`, `0x141d45e50` · indexes the adapter vector built by `0x141d08d20`, `AddRef`s it | INFERRED |
|  | `0x141d07980` · "is D3D12 usable on adapter N" **(no literal)** · `CRenderEngine` device selection · `LoadLibraryA("d3d12.dll")`, `GetDesc1`, reject software adapter (`Flags & 2`), `D3D12CreateDevice(adapter, 0xc000, IID_ID3D12Device)` | INFERRED |
|  | `0x141d07b10` · `rd3d::CGPUInfo::DetermineFastestAdapter` · engine start-up · enumerates adapters, `GetDesc1`, `D3D11CreateDevice(adapter, …)` + 4-pass GPU benchmark, picks the fastest | INFERRED |
|  | `0x141d08aa0` · enumerate display modes **(no literal)** · `0x141d44780`, `0x141d1fea0` · `EnumOutputs(0)`, `GetDisplayModeList(format, 1, …)`, keeps unique `(width,height)` pairs | INFERRED |
|  | `0x141d0d6b0` · `rd3d::COutputWindow::Create` · engine start-up · `RegisterClassExW` + `CreateWindowExW` (`WS_OVERLAPPEDWINDOW` `0xcf0000`, or `0xca0000`, or `WS_POPUP · WS_VISIBLE` `0x80080000`), `ShowWindow`, `GetClientRect`, `AdjustWindowRect`, `SetWindowPos` | INFERRED |
| 1.5 D3D12 command objects | `0x141d44390` · `rd3d::CFence12::Create` · `0x141d43e70`, `0x141d55e00` · `ID3D12Device::CreateFence(initial, 0, IID_ID3D12Fence, …)` | INFERRED |
|  | `0x141d43e70` · `rd3d::CCommandQueue12::Create` · `0x141d55a80` · type 0 = existing main queue (`device+0x208`); else `CreateCommandQueue(&{Type, 0, 0, 1}, IID_ID3D12CommandQueue, …)`; then `CFence12::Create` | INFERRED |
|  | `0x141d43980` · `rd3d::CCommandList12::Create` · `0x141d38e70` · `CreateCommandList(1, Type, allocator, 0, IID_ID3D12GraphicsCommandList, …)`, then `QI(ID3D12GraphicsCommandList2)`, then `QI(ID3D12CommandAllocator)` | INFERRED |
|  | `0x141d38570` · `rd3d::CCommandAllocatorPool12::GetNewCommandAllocator` · `0x141d56a60` and others · reuses (calls `Reset()`) or `CreateCommandAllocator(type, IID_ID3D12CommandAllocator, …)` | INFERRED |
|  | `0x141d56a60` · `CCommandManager12` execute **(no literal)** · frame submit · per list: `ID3D12GraphicsCommandList::Close()` (`+0x48`); then `ID3D12CommandQueue::ExecuteCommandLists(count, lists)` (`+0x50`); then `Signal(fence, value)` (`+0x70`); resets lists with `Reset(allocator, 0)` (`+0x50`) | INFERRED |
| 1.6 D3D12 descriptors / resources | `0x141d5f960` · `rd3d::CDescriptorHeap12::Create` · `0x141d543d0` · `CreateDescriptorHeap` (`device+0x70`), `GetDescriptorHandleIncrementSize` (`+0x78`), `GetCPU/GPUDescriptorHandleForHeapStart` (`heap+0x48`/`+0x50`) | INFERRED |
|  | `0x141d6a830` · `rd3d::CCPUDescriptorPool12::AllocateCPUDescriptor` · many · CPU handle = `base + (index % count) * increment`; `ID3D12Device::CreateConstantBufferView(desc, handle)` (`+0x88`) | INFERRED |
|  | `0x141d5bbb0` / `0x141d5c270` · `rd3d::CPermanentGPUDescriptorPool12::AllocateGPUDescriptors` · — · GPU handle allocation + `CopyDescriptorsSimple` (`device+0xc0`) | INFERRED |
|  | `0x141d3aea0` / `0x141d3b220` · `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptor` · — · same, single descriptor | INFERRED |
|  | `0x141d397e0` / `0x141d39fb0` · `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptors` · — · batch form | INFERRED |
|  | `0x141d3e6e0` · `rd3d::CCommandContext12::CreateBuffer` · context vtable · `CreateCommittedResource(DEFAULT, BUFFER, COMMON)` | INFERRED |
|  | `0x141d5eb00` · `rd3d::CConstantBuffer12::CreateStaticConstantBuffer` · — · `CreateCommittedResource(DEFAULT, BUFFER, size rounded to 0x100)`, `GetGPUVirtualAddress` (`+0x58`), CBV | INFERRED |
|  | `0x141d69150` · `rd3d::CTexture12::CreateViews` · — · per-mip/per-slice SRV/UAV/RTV/DSV creation via `0x141d423b0` / `0x141d42600` | INFERRED |
|  | `0x141d60150` / `0x141d60500` · `rd3d::CDynamicResourcePool12::Create` / `::Allocate` · — · `CreateCommittedResource(heap type from pool desc)`, `Map` for the dynamic ring | INFERRED |
|  | `0x141d669f0` / `0x141d66ee0` · `rd3d::CStaticResourcePool12::Create` / `::Allocate` · — · same shape, static pool | INFERRED |
|  | `0x141d38060` · `rd3d::CBreadcrumbBuffer12::Report` · crash handling · formats `"[%s, %s] '%s'\n"` / `"[%s, %s] Last started event: '%s'\n"` from the 0x1fd-entry ring | INFERRED |
|  | `0x141d6d640` · `rd3d::CommandQueueFenceHandle12::CommandQueueFenceHandle12` · — · TLS slot per queue, `CreateEventExW`, `TlsSetValue` | INFERRED |
| 2.1 `rd3d::CDevice3D12::Create` — `0x141d44780` | `CreateDXGIFactory1(IID_IDXGIFactory2, &this+0xb0)      [DAT_144ec9ff8, 2 args]` | INFERRED |
|  | Return codes are the engine's own HRESULT-like ids: `0x4b1`, `0x4b5`, `0x4b7`, `0x4bb`. | INFERRED |
| 2.2 `rd3d::CDevice3D12::CreateDevice` — `0x141d45e50` | `IID_ID3D12Device` = `189819f1-1db6-4b57-be54-1821339b85f7` (bytes at `0x1451f5840`). | INFERRED |
|  | `IID_IDXGIAdapter3` = `645967a4-1392-4310-a798-8053ce3e93fd` (bytes at `0x1451f38a8`). | INFERRED |
|  | (`D3D12CreateDevice` has exactly two call sites: `0x141d45ecf` and `0x141d07a39`, both `0xc000`). | INFERRED |
| 2.3 `rd3d::CDevice3D12::SetupSwapChain` — `0x141d461d0` | Fills a `DXGI_SWAP_CHAIN_DESC1` in place at `this+0x210` (the object is zeroed, so unwritten | INFERRED |
|  | fields stay 0) and a `DXGI_SWAP_CHAIN_FULLSCREEN_DESC` at `this+0x240`, then calls | INFERRED |
|  | `IDXGIFactory2::CreateSwapChainForHwnd` (factory vtable `+0x78`). | INFERRED |
|  | `+0x214` · `Height` · `this+0x1c` | INFERRED |
|  | `+0x218` · `Format` · `(&DAT_1451f5920)[*(int*)(this+0x10)]` | INFERRED |
|  | `+0x21c` · `Stereo` · `0` | INFERRED |
|  | `+0x220` · `SampleDesc.Count` · `1` | INFERRED |
|  | `+0x224` · `SampleDesc.Quality` · `0` | INFERRED |
|  | `+0x228` · `BufferUsage` · `0x20` = `DXGI_USAGE_RENDER_TARGET_OUTPUT` | INFERRED |
|  | `+0x230` · `Scaling` · `0` = `DXGI_SCALING_STRETCH` | INFERRED |
|  | `+0x234` · `SwapEffect` · `4` = `DXGI_SWAP_EFFECT_FLIP_DISCARD` | INFERRED |
|  | `+0x238` · `AlphaMode` · `3` = `DXGI_ALPHA_MODE_IGNORE` | INFERRED |
|  | `+0x240` · `Fullscreen.RefreshRate.Numerator` · `this+0x20` | INFERRED |
|  | `+0x244` · `Fullscreen.RefreshRate.Denominator` · `1` | INFERRED |
|  | `+0x248` · `Fullscreen.ScanlineOrdering` · `0` = `UNSPECIFIED` | INFERRED |
|  | `+0x24c` · `Fullscreen.Scaling` · `0` = `UNSPECIFIED` | INFERRED |
|  | `+0x250` · `Fullscreen.Windowed` · `1`, later overwritten with `!(settingsFlags & 0x10002) == 0x10002` | INFERRED |
|  | `DXGI_MWA_NO_WINDOW_CHANGES\|DXGI_MWA_NO_ALT_ENTER\|DXGI_MWA_NO_PRINT_SCREEN`). | INFERRED |
| 2.6 `rd3d::CDevice3D12` Present — `0x141d453d0` **(no literal)** | `this+0x70` = number of back buffers (2), `this+0x74` = rotating frame index, | INFERRED |
|  | `this+0x324` = present index used by `Reset`/`SetupSwapChain`. | INFERRED |
| 2.7 `rd3d::CFence12::Create` — `0x141d44390` | `&IID_ID3D12Fence /*0x1451f3c68*/, fence+2);   /* device +0x120 */` | INFERRED |
| 2.8 `rd3d::CCommandQueue12::Create` — `0x141d43e70` | `d.Type     = (&DAT_1451f3c88)[type];   /* 0 -> DIRECT(0), 1 -> COMPUTE(2), 2 -> COPY(3) */` | INFERRED |
| 2.9 `rd3d::CCommandList12::Create` — `0x141d43980` | `hr = device->CreateCommandList(1 /*NodeMask*/, (&DAT_1451f3fa0)[type] /*Type*/,` | INFERRED |
|  | `&IID_ID3D12GraphicsCommandList /*0x1451f3b18*/,` | INFERRED |
|  | `list->cmdList->QueryInterface(&IID_ID3D12GraphicsCommandList2 /*0x1451f3b28*/, &list+4);` | INFERRED |
|  | `list->cmdList->QueryInterface(&IID_ID3D12CommandAllocator  /*0x1451f3b38*/, &list+6);` | INFERRED |
|  | Type table `0x1451f3fa0` = `{0, 1, 2, 3}` (DIRECT, BUNDLE, COMPUTE, COPY) — engine index 0..2 is | INFERRED |
| 2.10 `rd3d::CCommandManager12::Create` — `0x141d55e00` | `device->CreateCommandSignature(&sig, NULL, &IID_ID3D12CommandSignature /*0x1451f3488*/,` | INFERRED |
| 2.12 `rd3d::CDescriptorHeap12::Create` — `0x141d5f960` | `device->CreateDescriptorHeap(&d, &IID_ID3D12DescriptorHeap /*0x1451f2788*/, heap+2); /* +0x70 */` | INFERRED |
|  | The engine's own descriptor struct (copied to `heap+0..0xc`) is `{?, Type, Flags, NumDescriptors}`. | INFERRED |
| 2.13 `rd3d::CFrameBuffer12::Create` — `0x141d60be0` | `d.Format             = (&DAT_1451f5860)[depthFmt];         /* typeless variant */` | INFERRED |
|  | `D3D12_SHADER_RESOURCE_VIEW_DESC srv = { Format = (&DAT_1451f5a38)[depthFmt],` | INFERRED |
|  | `alt = (&DAT_1451f59d8)[depthFmt];` | INFERRED |
|  | `srv0` at `+0x28`, `srv1` at `+0x30` — the 0x38-byte object matches the stride used by | INFERRED |
| 2.15 `rd3d::CCommandContext12::CreateTexture` — `0x141d3f8c0` | `DAT_1462bc5e0+0x24..0x30`), bit `0x10` → clear value from `param_13`/`param_14`, | INFERRED |
| 2.17 `rd3d::CTexture12::CreateViews` — `0x141d69150` | Uses `this+0xbc` bit `0x8` (SRV set) and bit `0x4` (UAV set), plus `this+0x188` | INFERRED |
|  | (`this+0xb0` for TEXTURE1D/2D, `this+0xb2` for 3D/cube) it calls `FUN_141d423b0` | INFERRED |
|  | (SRV/UAV) or `FUN_141d42600` (RTV/DSV), storing handles in the vectors at `this+0x148` | INFERRED |
|  | (SRV/UAV) and `this+0x160` (RTV/DSV). | INFERRED |
| 3.1 Device | debug interface · `IID_ID3D12DebugDevice1` `a9b71770-d099-4a65-a698-3dee10020f88`, `ReportLiveDeviceObjects(7)` in the destructor · `0x1451f3b48`, `0x141d44d10` | INFERRED |
|  | D3D11 feature level · `D3D_FEATURE_LEVEL_11_0` = `0xB000` requested, `>= 0xB000` enforced · `0x141d20581`, `0x141d1fea0` | INFERRED |
| 3.2 DXGI factory / adapter / output | factory creation (D3D12) · `CreateDXGIFactory1(IID_IDXGIFactory2, &factory)` — 2 arguments, IID `50c83a1c-e072-4c48-87b0-3630fa36a6d0` | INFERRED |
|  | factory creation (D3D11) · `CreateDXGIFactory(IID_IDXGIFactory, &factory)` — IID `7b7166ec-21c7-44ae-b21a-e2f1d1e4ae72` | INFERRED |
|  | adapter enumeration · `IDXGIFactory::EnumAdapters(index, &adapter)` (`factory+0x38`) in `CDevice3D11::GetAdapter`; the D3D12 paths use the shared adapter-list builder `0x141d08d20` (referenced, not decompiled) | INFERRED |
|  | adapter description · `IDXGIAdapter::GetDesc` (`+0x40`, `DXGI_ADAPTER_DESC`) in D3D11 and in `0x141d07980`; `IDXGIAdapter1::GetDesc1` (`+0x50`, `DXGI_ADAPTER_DESC1`) in `CDevice3D12::CreateDevice` and in `DetermineFastestAdapter` | INFERRED |
| 3.3 Swap chain | Format · `formatTable[settingsFormatIndex]` · same | INFERRED |
|  | OutputWindow · — · `settings->vtable[1]()` (HWND) | INFERRED |
| 3.4 Command objects | queue types · engine index 0/1/2 → `DIRECT(0)` / `COMPUTE(2)` / `COPY(3)` (table `0x1451f3c88`) | INFERRED |
|  | command list QI · `ID3D12GraphicsCommandList2` `38c3e585-ff17-412c-9150-4fc6f9d72a28`, and `ID3D12CommandAllocator` `102ca951-311b-4b01-b11f-ecb83e061b37` | INFERRED |
|  | allocators · `CreateCommandAllocator(Type, IID_ID3D12CommandAllocator)`; recycled with `ID3D12CommandAllocator::Reset()` (`+0x40`) | INFERRED |
|  | fences · `CreateFence(initialValue, 0 /*NONE*/, IID_ID3D12Fence)`; `ID3D12Fence` = `0a753dcf-c4d8-4b91-adf6-be5a60d95a76` | INFERRED |
| 3.5 Descriptors | heap increment · `GetDescriptorHandleIncrementSize(Type)` | INFERRED |
|  | handle starts · `GetCPUDescriptorHandleForHeapStart` (`+0x48`), `GetGPUDescriptorHandleForHeapStart` (`+0x50`) | INFERRED |
|  | views written by the CPU pool · `CreateConstantBufferView` (`device+0x88`) | INFERRED |
|  | descriptor heap **types** actually used · NOT FOUND — the type comes from the engine descriptor (`engDesc[1]`), no constant in the device layer | OPEN |
| 3.6 Resources | allocation API · `ID3D12Device::CreateCommittedResource` (`device+0xd8`) — **only** committed resources; no `CreateHeap`/`CreatePlacedResource`/`CreateReservedResource` call in any device-layer function | INFERRED |
|  | buffer desc · `Dimension=BUFFER(1)`, `Width=size` (constant buffers rounded up to `0x100`), `Height=1`, `DepthOrArraySize=1`, `MipLevels=1`, `Format=UNKNOWN(0)`, `SampleDesc={1,0}`, `Layout=ROW_MAJOR(1)` | OPEN |
|  | buffer flags · `0`, or `ALLOW_UNORDERED_ACCESS(4)` when the engine flag bit `0x200` is set | INFERRED |
|  | buffer initial state · `COMMON(0)` | INFERRED |
|  | texture desc · `Dimension=TEXTURE2D(3)`, `Alignment=0`, `Width/Height` from the device, `DepthOrArraySize=1`, `MipLevels=1`, `Format` from the format table, `SampleDesc={1,0}`, `Layout=UNKNOWN(0)` | OPEN |
|  | depth resource · typeless format from table `0x1451f5860` (`R16_TYPELESS`, `R24G8_TYPELESS`, `R32G8X24_TYPELESS`, `R32_TYPELESS`), `Flags = ALLOW_DEPTH_STENCIL(2)`, initial state `DEPTH_WRITE(0x10)` | INFERRED |
| 3.7 Engine format enum → `DXGI_FORMAT` (table at `0x1451f5920`, 45 entries) | The DSV table `0x1451f59d8` and SRV table `0x1451f5a38`/`0x1451f5a20` are indexed the same way. | INFERRED |
| 4. GUIDs / IIDs actually referenced by the device layer | `0x1451f3b58` · `50c83a1c-e072-4c48-87b0-3630fa36a6d0` · `IID_IDXGIFactory2` (also the CDevice3D12 class descriptor head) | INFERRED |
|  | `0x1451f3b18` · `5b160d0f-ac1b-4185-8ba8-b3ae42a5a455` · `IID_ID3D12GraphicsCommandList` | INFERRED |
|  | `0x1451f3cf8` · `6102dee4-af59-4b09-b999-b44d73f09b24` · `IID_ID3D12CommandAllocator` | INFERRED |
|  | `0x1451f4160` · `696442be-a72e-4059-bc79-5b5c98040fad` · `IID_ID3D12Resource` | INFERRED |
|  | `0x1451f2788` · `8efb471d-616c-4f49-90f7-127bb763fa51` · `IID_ID3D12DescriptorHeap` | INFERRED |
|  | `0x1451f3488` · `c36a797c-ec80-4f0a-8985-a7b2475082d1` · `IID_ID3D12CommandSignature` | INFERRED |
|  | `0x1451f5340` · `b2daad8b-03d4-4dbf-95eb-32ab4b63d0ab` · `IID_ID3DUserDefinedAnnotation` | INFERRED |
|  | `0x1451f5350` · `7b7166ec-21c7-44ae-b21a-e2f1d1e4ae72` · `IID_IDXGIFactory` | INFERRED |
|  | `0x145043880` · `429b8c22-9188-4b0c-8742-acb0bf85c200` · `WKPDID_D3DDebugObjectName` | INFERRED |
|  | `0x145043890` · `79cf2233-7536-4948-9d36-1e4692dc5760` · `IID_IDXGIDebug1` (QI is attempted on the D3D11 device and is expected to fail) | INFERRED |
|  | calls go through `DAT_144ec9ff8` / `DAT_144ec9ff0`, which hold **RVAs** (`0x05e5280c`, | INFERRED |
|  | `0x05e527f6`) into the `.xtext` block; the import binding is done by the engine's own loader. | INFERRED |
|  | The identification above is by call signature (2 arguments, `REFIID` + `void**`) plus the IID | INFERRED |
| 5. NOT FOUND (with the evidence that ruled each item out) | 1. **`rd3d::CDevice3D12::Present` / `CDevice3D11::Present` as literals.** | INFERRED |
|  | The full `rd3d::*` literal scan (128 entries, `rd3d_strings.txt`) contains no `Present` | INFERRED |
|  | No `D3D12SerializeRootSignature` / `D3D12CreateRootSignatureDeserializer` / | INFERRED |
|  | No `D3D12_GRAPHICS_PIPELINE_STATE_DESC` or `D3D12_PIPELINE_STATE_STREAM_DESC` fill exists in | INFERRED |
|  | No `ID3D12GraphicsCommandList::ResourceBarrier` call (vtable `+0xd0`) appears in any | INFERRED |
|  | `D3D12_DESCRIPTOR_HEAP_DESC.Type`; the only constants in the device layer are | INFERRED |
|  | `NodeMask = 1` and `Flags = engDesc[2]`. No hard-coded `D3D12_DESCRIPTOR_HEAP_TYPE`. | INFERRED |
|  | The format is always `formatTable[*(int*)(device+0x10)]`; `device+0x10` is copied from the | INFERRED |
|  | `+0x260..+0x2a0` but never writes `SampleDesc.Count` (`+0x27c`) or | INFERRED |
|  | list builder, but it was not decompiled (only referenced). Its exact `EnumAdapters1` loop | INFERRED |
|  | No constructor function with a `rd3d::CDevice3D12::CDevice3D12` literal exists; the objects | INFERRED |

### 3.E2 Evidence — sessions, frame loop, window (source `anno1800/reference/testings/RD3D-SESSION.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Ghidra: 12.2, PE, `x86:LE:64`, project `ghproj_session/Anno1800`, program `Anno1800.exe` | tooling |
|  | Raw decompilation for every function listed here: `RD3D-SESSION-DECOMPILED.txt`. | INFERRED |
|  | All addresses are file/image virtual addresses (no ASLR). `DAT_xxx` are the engine's own | INFERRED |
|  | globals; field offsets are **byte offsets** unless written `param_1[i]` (then `i*8`). | INFERRED |
| 1. Objects, sizes, vtables, singletons | `rd3d::CRenderInterface` · `>= 0x1d4` · `0x1451f1868` · `0x141c434e0` · `DAT_1462d7730`, alias `DAT_1462d6d58` | INFERRED |
|  | `rd3d::CSession` · `0x118` · `0x1451fa4e0` · inlined in `0x141e96c20` · owned by manager vector | INFERRED |
|  | `rd3d::CFrameBuffer12` · `0x38` × 2 · — · `0x141d60be0` · `device+0x2a8`, `device+0x2e0` | INFERRED |
|  | `+0x310  qword pipeline flags (0x20000 = released, 0x20040000 = impostor bake)` | INFERRED |
|  | `RenderRecord` (0x20 bytes, produced by `0x141c3d9f0`): | INFERRED |
| 1.1 Master function table | `0x141d0c540` · `COutputWindow::COutputWindow` · `0x1400e2860` · alloc `0x1a0`, vtable `0x1451f5690`, hidden `"Invisible"` window | INFERRED |
|  | `0x141d0c7e0` · `COutputWindow::~COutputWindow` · vtable `+0x00` · frees `0x1a0` | INFERRED |
|  | `0x1400ea3b0` · `COutputWindow::GetHwnd` · vtable `+0x08`, `0x141d461d0` · `return *(void**)(this+8)` | INFERRED |
|  | `0x141d0d630` · `COutputWindow::AttachToExistingWindow` · vtable `+0x10` · subclasses the HWND | INFERRED |
|  | `0x141d0e2f0` · `COutputWindow::OnCreated` (thunk) · vtable `+0x18` · body at `0x14f931440`, re-reads client rect | INFERRED |
|  | `0x141d0e410` · `COutputWindow::WndProc` · `0x141d0ec70` · full message switch | INFERRED |
|  | `0x141d0ec70` · static WndProc · `SetWindowLongPtr` · forward / `CallWindowProcW` | INFERRED |
|  | `0x141d0dfe0` · `COutputWindow::StoreWindowPlacement` · `0x141d461d0` · `GetWindowPlacement` → `+0x28..0x4c` | INFERRED |
|  | `0x141d0c390` · clear/blit helper · `0x141c412f0` · runs only when a movie target exists and no session | INFERRED |
|  | `0x141cd1120` · `CDevice3D::Present` (base) · base vtable `+0x30` · frame-index modulo | INFERRED |
|  | `0x141cd0f40` · `CDevice3D::Reset` · vtable `+0x20` · window size → `dev+0x18/+0x1c` | INFERRED |
|  | `0x141c434e0` · `CRenderInterface::CRenderInterface` · host boot · vtable `0x1451f1868`, 4-slot device array | INFERRED |
|  | `0x141c43ef0` · `CRenderInterface::CreateDevice(type)` · `0x1400e1800` · types 1..6 | INFERRED |
|  | `0x141c44be0` · `CRenderInterface::Tick` · `0x1400e1970` · frame-time averages | INFERRED |
|  | `0x141c44880` · `CRenderInterface::SetDevice` · `0x1400e1970` ·  | INFERRED |
|  | `0x141c56340` · **label withdrawn** — body is TRS→matrix math, no command list · `0x141c54c40` · *not* a submission point; see `docs/anno1800/engine/ENGINE-PRIORITY.md` §0 | INFERRED |
|  | `0x141c57bc0` · `CRenderInterface::BindPass` · `0x1400e8640` · command-list/pass switch | INFERRED |
|  | `0x141c57c90` · `CRenderInterface::RenderPass` · `0x1400e8640` · → `0x141c5c930` | INFERRED |
|  | `0x141c5c930` · `CRenderInterface::RenderSession` · `0x141c57c90` · → `CRenderEngine::BeginFrame` | INFERRED |
|  | `0x141c63400` · `CRenderInterface::ProcessSessionDelete` · game/engine · → `ReleaseSession` | INFERRED |
|  | `0x141c63880` · `CRenderInterface::ProcessSessionDeleteTerrain` · game/engine · destroys it | INFERRED |
|  | `0x141c63c20` · `CRenderInterface::ProcessSessionCreateEmptyIsland` · game/engine · island into `CSession+0xa0` | INFERRED |
|  | `0x141c57270` · `CRenderInterface::DumpUGLUTLeaks` · `0x141c57509` · resource-type enum dump | INFERRED |
|  | `0x141e96f80` · **`CSessionManager::ReleaseSession`** · `0x141e96c20`, `0x141c40500` · unlink + `CSession` dtor | INFERRED |
|  | `0x141dbd4b0` · `CSession::Init` · `0x141e96c20` · allocates 12 subsystems | INFERRED |
|  | `0x141dbd990` · `~CSession` · `0x141e96f80` · reverse release | INFERRED |
|  | `0x141dbf970` · `CSession::DoFinalizeLoading` · load path · binds terrain, resets render lists | INFERRED |
|  | `0x141dbdec0` · `CSession::ProcessResource` · streaming ·  | INFERRED |
|  | `0x141c3d9f0` · append `RenderRecord` · `0x141c389b0` · `engine+0x318[passId]` | INFERRED |
|  | `0x141c40500` · `CRenderEngine::Release` · `0x141c3f7b0`, `0x141c44f20` · teardown | INFERRED |
|  | `0x141c42600` · `CRenderEngine::ApplyFrameParams` · `0x1400e8640`, `0x141c3f7b0` · vsync/quality/dirty flags | INFERRED |
|  | `0x141e53000` · aggregator dtor body · `0x141e52fc0` · clears `DAT_1462bc820` | INFERRED |
| 2.1 Methods | `0x141d0c7e0` · `~COutputWindow` (vtable `+0x00`) · — · calls `0x141d0c820`, frees `0x1a0` | INFERRED |
|  | `0x141d0d630` · `AttachToExistingWindow(HWND)` (vtable `+0x10`) · — · sets `+0x08/+0x10 = hwnd`, subclasses (`SetWindowLongPtr(hwnd, GWL_WNDPROC, 0x141d0ec70)`), calls vtable `+0x18` | INFERRED |
|  | `0x141d0dfe0` · `StoreWindowPlacement` · `0x141d461d0` · `GetWindowPlacement(hwnd,&wp)` (cbSize `0x2c`), copies `rcNormalPosition` to `+0x28..+0x4c` | INFERRED |
| 2.2 `Create` — verbatim body (log noise trimmed) | `... log: OutputWindow.cpp:0x33e  "rd3d::COutputWindow::Create" (level 5) ...` | INFERRED |
|  | (`0x140057310` copies `param_2` into the local `std::wstring`). There is no hard-coded | INFERRED |
|  | `GetClientRect(this+0x10)`; if the client area is empty it falls back to the helper window | INFERRED |
| 2.3 Constructor (`0x141d0c540`) | `if (EnumDisplayMonitors(0, 0, &LAB_141d0ecf0, &mon) != 0) { w = mon.right-mon.left; h = mon.bottom-mon.top; }` | INFERRED |
| 2.4 Window procedure (`0x141d0e410`) — resize and mode handling | `WM_SIZE` · `0x0005` · stores `SIZE_*` in `+0xab`; if `flags & 0x80002 == 0x80002` and wParam is `SIZE_RESTORED`/`SIZE_MAXIMIZED`, switches to windowed: `flags = flags & ~0x80000 \| 0x10000`, re-applies style `+0x70`, `SetWindowPos(hwnd,0,0,0,0,0, SWP_NOSIZE\|SWP_NOMOVE\|SWP_NOZORDER\|SWP_FRAMECHANGED\|SWP_NOACTIVATE)` (`0x67`), then `OnCreated` | INFERRED |
|  | `WM_ACTIVATE` · `0x0006` · fullscreen minimise/restore handling (`ShowWindow(hwnd,6)` / `ShowWindow(hwnd,9)`) | INFERRED |
|  | `WM_ERASEBKGND` · `0x0014` · swallowed when `+0x51` set | INFERRED |
|  | `WM_SHOWWINDOW` · `0x0018` · `OnCreated` | INFERRED |
|  | `WM_GETMINMAXINFO` · `0x0024` · **minimum track size 640×480** (`0x280`,`0x1e0`) | INFERRED |
|  | `WM_MOUSEMOVE` · `0x0200` · first-move init: flag `+0x188`, `ClipCursor`-class call (`DAT_144ec9c90`) and the `{0x18,3,hwnd}` call | INFERRED |
|  | custom · `0x00ff` · accumulates window/monitor coordinates into `+0x18c/+0x194` and forwards them to the event sink | INFERRED |
|  | mouse msgs · `0x201/0x202/0x204/0x205/0x207/0x208/0x20b/0x20c` · cursor-visibility reference count at `+0x194` (`ShowCursor`) | INFERRED |
|  | `WM_CAPTURECHANGED` / `WM_MOUSELEAVE` · `0x0215` / `0x02a3` · resets the cursor-visibility counter / mouse-leave flag | INFERRED |
|  | `device+0x18` / `device+0x1c`, and `CDevice3D12::Reset` (`0x141d44ef0`) calls | INFERRED |
| 2.5 Fields proved by use | `+0x08` · `HWND` · current window (`this[1]`) | INFERRED |
|  | `+0x10` · `HWND` · window used for subclassing / `GWL_EXSTYLE` source (`this[2]`) | INFERRED |
|  | `+0x28..+0x4c` · `WINDOWPLACEMENT.rcNormalPosition` · restore rect (`0x141d0dfe0`) | INFERRED |
|  | `+0x54/+0x58` · `int` · monitor width/height | INFERRED |
|  | `+0x5c/+0x60` · `int` · display (desktop) width/height | INFERRED |
|  | `+0x150/+0x158` · ptr · two `0xb0`-byte objects (`0x141c367e0`) | INFERRED |
| 3. Swapchain — every field the engine sets | `if (FAILED) log "rd3d::CDevice3D12::SetupSwapChain" (Device3D12.cpp:0x3ad), return 0;` | INFERRED |
|  | `+0x258` · `IDXGISwapChain1*` | INFERRED |
|  | `+0x2a8` · `CFrameBuffer12[0]` (0x38) | INFERRED |
|  | `+0x2e0` · `CFrameBuffer12[1]` (0x38) | INFERRED |
| 4.1 Object and vtable | 4-entry device array at `+0x08` (stride `0x18`, ctor `0x140082590`), the vector at `+0x68`, the | INFERRED |
| 4.2 Methods found | `0x141c434e0` · `CRenderInterface::CRenderInterface` · writes `"CRenderInterface"` (`0x1451e5438`) | INFERRED |
|  | `0x141c43ba0` · `Reset/PreCreate` (called first by `CreateEngine`) · 0x141c43a10 | INFERRED |
|  | `0x141c44880` · `SetDevice(type)` · `0x1400e1970` | INFERRED |
|  | `0x141c54b30` · `GetSessionResource(idx, kind, ...)` · `0x141c57270`, `0x141c612b0` | INFERRED |
|  | `0x141c57270` · `DumpUGLUTLeaks(filter)` · `0x141c57509` | INFERRED |
|  | `0x141c57bc0` · `SetPassProfile(id)` · `0x1400e8640` | INFERRED |
|  | `0x141c63400` · `ProcessSessionDelete(session)` · `0x141c634ae` | INFERRED |
|  | `0x141c63620` · `ProcessSessionCreateTerrain(...)` · `0x141c6371d` | INFERRED |
|  | `0x141c63880` · `ProcessSessionDeleteTerrain(...)` · `0x141c6396f` | INFERRED |
|  | `0x141c63c20` · `ProcessSessionCreateEmptyIsland(...)` · `0x141c63d1e` | INFERRED |
|  | `0x44d` invalid device type, `0x44e` pre-create manager, `0x44f` create manager, | INFERRED |
|  | `0x450` create renderer, `0x451` create session, `0x4b1..0x4bd` DXGI/D3D failures. | INFERRED |
| 4.3 Boot order (proved) | Shutdown is `0x1400e1970`: `FUN_141c44be0` twice, `FUN_141c44880(iface,0)`, then | INFERRED |
|  | `(**(code**)*DAT_1462d6d58)(iface,1)` (deleting dtor). | INFERRED |
| 5.1 `rd3d::CSessionManager` | `CreateManager` case 7 (`0x141c3dd70`): `alloc(0x30)`, vtable `0x145207358`, `DAT_1462bc740 = p`. | INFERRED |
|  | `log "rd3d::CSessionManager::CreateSession" (SessionManager.cpp:0xa9) with type` | INFERRED |
| 5.2 What a `CSession` owns | `+0x68` · `0x188` · `0x141d10490` · session terrain layer A (height) | INFERRED |
|  | `+0x88` · `0x2d8` · `0x141efcba0` · scene/graph | INFERRED |
|  | `+0x98` · `0x138` · `0x141dc49e0` · terrain pages (`*this = session`) | INFERRED |
|  | `+0xb0` · `0x50` · inline · probe grid (`"CSessionProbeGrid"` lock) | INFERRED |
| 5.3 Interface → session handoff | `log "rd3d::CRenderInterface::ProcessSessionCreate" (RenderInterface.cpp:0x4905)` | INFERRED |
|  | `&PTR_FUN_1451fa770`, then adds it to the island vector; the terrain textures are created on | INFERRED |
|  | `CSession+0x80` and consumed by the engine in `CRenderEngine::BeginFrame` via | INFERRED |
|  | Session type is a plain `int` at `CSession+0x40`; `CreateSession` logs it. The enum itself is | INFERRED |
| 6.2 `RegisterPasses` (`0x141c389b0`) — the frame graph, in order | `engine->+0x318[passId]`. Registration order (this **is** the graph order inside each pass): | INFERRED |
|  | (`FUN_141c41ad0` also appends the id to `engine->+0x360`, the active-pass list.) | INFERRED |
| 6.3 `BeginFrame` (`0x141c40ce0`) | `"(all EssentialsLoaded() calls succeeded)"  /* 0x1451e4990 */` | INFERRED |
|  | 7. computes the render-scale/aspect at `+0x3c8/+0x3cc`. | INFERRED |
| 6.6 Engine lifecycle helpers | `0x141c40930` · `TestDevice`: calls device `Create/Reset`; if result 2 loops `Sleep(1000)` + `0x141d0e0c0` + `0x141c40b60` until essentials load; if 3 does the same once | INFERRED |
|  | `0x141c42600` · `ApplyFrameParams(0x40-byte record, flags)`: applies settings to device (`+0xd8` vsync count, `+0xe0` vsync bool), collects dirty flags from managers/renderers (`+0x78/+0x80/+0x70/+0x88`), triggers a device reset (`0x14f92e160`) when `flags & 2` | INFERRED |
| 7. A frame, exactly | 2. Build the 0x40-byte frame-parameter record from `session+0x3c` + the scene block; | INFERRED |
|  | 6. `FUN_141c54c40(iface)` = **`CRenderInterface::EndFrame`**: | INFERRED |
|  | b. `FUN_141c56340(iface)` — TRS→matrix update (NOT a GPU flush; label withdrawn), | INFERRED |
|  | manager/renderer EndFrame broadcasts (`+0x40/+0x48/+0x50/+0x58/+0x60`), | INFERRED |
|  | manager/renderer finalize (`+0x68/+0x60/+0x68/+0x70`), | INFERRED |
| 8.1 Back buffers — `CFrameBuffer12::Create` (`0x141d60be0`) | and logs `"rd3d::CDevice3D12::CreateFrameBuffers"` (Device3D12.cpp:0x296) on failure. | INFERRED |
| 8.2 Resize — `CDevice3D12::Reset` (`0x141d44ef0`) | Resize is therefore **polled per frame** from `COutputWindow+0x64/+0x68`; there is no | INFERRED |
| 9. Frame timing and present pacing | (no `ALLOW_TEARING`, no `DO_NOT_FLIP`). | INFERRED |
|  | (`0x141cd1130`), which logs `"Present failed."` (Device3D.cpp:0x66), dumps the DirectX error, | INFERRED |
|  | then deliberately crashes (`FUN_1443d81d4(0x2a)`). | INFERRED |
|  | After Present, two virtual calls on the object at `device+0xb8` with `(0,0,&+0x268)` and | INFERRED |
|  | `(0,1,&+0x288)` — post-present fence/queue bookkeeping (exact interface NOT FOUND). | OPEN |
|  | `DAT_1462bc7d0+0x34..0x54` (current, delta, total, seconds) and the engine block at | INFERRED |
|  | `engine+0x3d0..0x3e4`, wrapping at `DAT_14550df60` seconds. | INFERRED |
| 10. NOT FOUND | 1 · `COutputWindow::Present` · `COutputWindow` has no present method; its primary vtable (`0x1451f5690`) has only 4 slots (dtor, GetHwnd, Attach, OnCreated) — the later entries belong to secondary base-class vtables (COL pointers interleaved). Present is device-side. | INFERRED |
|  | 2 · Class name of the `0xb8`-byte present aggregator `DAT_1462bc820` · No `.?AV` RTTI. Its dtor body `0x141e53000` writes no class-name literal. It holds 4 × `0x18` device entries at `+0x08` (built by `FUN_1443d619c(...,0x18,4,...)`) and is the only object whose `+0xb0` slot is called at frame end. | INFERRED |
|  | 3 · Concrete implementation of slot `+0xb0` (frame present entry) · The object is created indirectly; no WRITE xref to `DAT_1462bc820` exists in the program (only the clear at `0x141e53017`), so its vtable cannot be resolved statically. Call sites: `0x141c4194b` (`EndFrame`, args `0,0,!loading`), `0x141c40b8f` and `0x141c40519` (args `1,1`). | INFERRED |
|  | 4 · Session-type enum (`Worldmap`, `Europe`, …) · No such strings in the binary; the type is a plain `int` at `CSession+0x40`, logged numerically by `0x141e96c20`. | INFERRED |
|  | 5 · `COutputWindow` vtable slots 4/6 · The dump yields `.rdata` pointers `0x14566c4f0` / `0x14566c608` (MSVC secondary-vtable COL area), not code. | INFERRED |
|  | 6 · The `{0x18, 3, hwnd}` API called at the end of `Create` (`DAT_144ec9c30`) · Imported via a global function pointer; no symbol. Behaviour (returns non-zero once) matches `SetWindowDisplayAffinity`/DWM attribute, but the pointer is not named. | INFERRED |
|  | 7 · The two post-Present calls on `device+0xb8` (`vtable +0x70`) · Interface not named; arguments are `(0,0,&dev+0x268)` and `(0,1,&dev+0x288)`. Same offsets are also used as a `DXGI_QUERY_VIDEO_MEMORY_INFO` block in `CDevice3D12::GetInfo` (`0x141d454a0`), so the two uses could not be reconciled statically. | INFERRED |
|  | 8 · Query heap / occlusion query objects in this layer · `BeginFrame`/`EndFrame`/`ExecutePassList` create none; no `CreateQueryHeap` call site in these functions. | INFERRED |
|  | 9 · `CSessionManager` vtable slots 3 and 8 · Targets `0x141e96940` / `0x141e96be0` are not functions in the program (`?`), no body recovered. | INFERRED |
| 11. Evidence index | window create · `0x141d0d6b0` (log `OutputWindow.cpp:0x33e/0x346`) | INFERRED |
|  | device reset/resize · `0x141d44ef0` (log `Device3D12.cpp:0x1bf/0x1c5/0x1cd`) | INFERRED |
|  | base device reset · `0x141cd0f40` (log `Device3D.cpp:0x4e`) | INFERRED |
|  | frame buffers · `0x141d45900` (log `Device3D12.cpp:0x296`), `0x141d60be0` (log `FrameBuffer12.cpp:0x3f/0x6c/0x7e/0x91`) | INFERRED |
|  | engine create · `0x141c43a10` → `0x141c3f7b0` (log `RenderEngine.cpp:0x4c0/0x4d9/0x525/0x54d`) | INFERRED |
|  | engine begin frame · `0x141c40ce0` (log `RenderEngine.cpp:0x682/0x68b`) | INFERRED |
|  | session manager · `0x141e96c20` / `0x141e96f80` (log `SessionManager.cpp:0xa9/0xba/0xbf`) | INFERRED |

### 3.E3 Evidence — D3D12 viewer rules (source `anno1800/process/D3D12-RULES.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | `https://learn.microsoft.com/en-us/windows/win32/direct3d12/direct3d-12-graphics` | INFERRED |
| Work submission | `recording-command-lists-and-bundles`: allocator type must match command-list type; one allocator | INFERRED |
|  | `executing-and-synchronizing-command-lists`: DIRECT accepts everything; COMPUTE/COPY a subset. | INFERRED |
|  | `using-resource-barriers-to-synchronize-resource-states-in-direct3d-12`: UAV barrier = all prior | INFERRED |
|  | `user-mode-heap-synchronization` (multi-engine): queues of different engines run concurrently with | INFERRED |
|  | `porting-from-direct3d-11-to-direct3d-12`: the app manages CPU and GPU timelines explicitly; the | INFERRED |
| Resource binding | `descriptors-overview`: descriptors must stay valid until every command list referencing them has | INFERRED |
|  | `creating-descriptors`: structured buffer views (non-zero `StructureByteStride`) must set | INFERRED |
|  | `descriptor-heaps-overview`: descriptors may not be edited while a submitted command list might | INFERRED |
|  | `ne-d3d12-d3d12_descriptor_heap_flags` (reference): heaps bound via `SetDescriptorHeaps` must | INFERRED |
|  | carry `D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE`, else debug-layer error. | INFERRED |
|  | `hardware-support`: on Tier1 (all heaps) / Tier2 (CBV+UAV heaps) every descriptor covered by a root | INFERRED |
|  | `using-descriptor-tables`: SRV/UAV/CBV may share one table+heap; samplers and RTV/DSV may not. | INFERRED |
|  | `advanced-use-of-descriptor-tables`: unreferenced descriptors inside a table region may be edited; | INFERRED |
|  | `root-signatures-overview` / `using-a-root-signature`: every shader in a PSO must be compatible | INFERRED |
|  | `creating-a-root-signature`: descriptor ranges must not overlap in the same space+register class; | INFERRED |
|  | `root-signature-limits`: 64 DWORDs total; tables cost 1 DWORD; root constants 1 per 32-bit value; | INFERRED |
|  | `using-descriptors-directly-in-the-root-signature`: root UAVs cannot carry counters; typed buffers | INFERRED |
|  | (`Buffer<uint>`) cannot be root descriptors. | INFERRED |
|  | `default-texture-mapping` (UMA): **CBV addresses and sizes must be 256-byte aligned** | INFERRED |
|  | (`D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT`); texture copies: row pitch 256, placement 512. | INFERRED |
|  | `indirect-drawing` (reference, ExecuteIndirect validation): CBV address multiple of 256; raw | INFERRED |
|  | `resource-binding-in-hlsl`: register spaces t/s/u/b; SM5.1 dynamic indexing bounds rules. | INFERRED |
| Memory | `important-changes-from-directx-11-to-directx-12` / `binding-model`: no implicit Map-DISCARD; | INFERRED |
|  | `uploading-resources`: upload resources are for CPU-write-once / GPU-read-once data; reusing | INFERRED |
|  | `upload-and-readback-of-texture-data`: uploads go through `CopyTextureRegion`/`CopyBufferRegion`; | INFERRED |
|  | `readback-data-using-heaps`: readback resources must be buffers. | INFERRED |
|  | `fence-based-resource-management`: ring-buffered uploads must be sized for the worst case and | INFERRED |
|  | `memory-aliasing-and-data-inheritance`: aliasing barrier mandatory between uses of shared memory. | INFERRED |
| Pipeline / raster / misc | `managing-graphics-pipeline-state-in-direct3d-12`, `pipelines-and-shaders-with-directx-12`: PSO is | INFERRED |
|  | `direct3d-12-render-passes`: no nesting, no straddling command lists; certain barriers on the | INFERRED |
|  | `rasterizer-order-views`: ROVs order overlapping PS UAV accesses; PS-only. | INFERRED |
|  | `uav-counters`: structured UAV with counter — stride > 0, format UNKNOWN, no RAW flag, counter | OPEN |
|  | `queries` / `timing` / `predication`: timestamp is End-only; begin-twice illegal; predication | INFERRED |
|  | `swap-chains`: flip-model effects only, buffer count > 1; cap CPU frames in flight with a | INFERRED |
|  | `subresources`: RTVs cover one mip slice; CPU `WriteToSubresource` on textures needs COMMON state | INFERRED |
|  | `understanding-the-d3d12-debug-layer`, `using-d3d12-debug-layer-gpu-based-validation`, `use-dred`: | INFERRED |
| 2. Audit of the eye-adaptation compute chain (this change) | CBV 256-byte alignment · default-texture-mapping · **was violated** (64-byte CBV) -> fixed: 256-byte upload buffer, CBV SizeInBytes 256 (`CreateEyeAdaptationResources`) | INFERRED |
|  | shader-visible heap for `SetDescriptorHeaps` · ne-d3d12-d3d12_descriptor_heap_flags · **was violated** (`DescriptorHeapFlags.None`) -> fixed: `ShaderVisible` on `_eyeHeap` | INFERRED |
|  | UAV barrier between dispatches on same UAV · using-resource-barriers · **was violated** (clear/merge on merged histogram, per-tile write->read, merge write->exposure read) -> fixed: `UavBarrier` helper (`ID3D12GraphicsCommandList.ResourceBarrierUnorderedAccessView`, Vortice 3.8.3's `D3D12_RESOURCE_UAV_BARRIER` wrapper) called three times between the four dispatches | INFERRED |
|  | barrier before/after state agreement · using-resource-barriers · compliant: every buffer state lives in a tracked `_…State` field through `Transition` | INFERRED |
|  | structured view format UNKNOWN + stride · creating-descriptors · compliant: `StructuredView`/`StructuredUav` use `Format.Unknown`, stride 4 | OPEN |
|  | UAV buffers need AllowUnorderedAccess · creating-descriptors (UAV creation) · **was violated** (`ResourceFlags.None`) -> fixed on exposure/per-tile/merged buffers | INFERRED |
|  | root signature matches PSO at dispatch · using-a-root-signature · compliant: `_eyeRootSignature` set before each of the four dispatches, all PSOs built from it | INFERRED |
|  | single-queue ordering, fence before CPU read · user-mode-heap-synchronization · compliant: all dispatches in the frame's one DIRECT-queue command list; `ReadEyeExposureOnce` fences after the copy and waits before `Map`; documented in `RunEyeAdaptation` doc comment | INFERRED |
|  | readback buffer + Map/Unmap · readback-data-using-heaps / upload-and-readback · compliant: `_exposureReadback` is a readback buffer, mapped only after the fence | INFERRED |
|  | allocator reset after GPU completion · recording-command-lists · compliant: readback list resets `_allocators[0]` after `WaitForFenceValue` of the submitted frame | INFERRED |
| 3. Pre-existing viewer behaviour (spot-checked against §1) | (`_frameFenceValues`) — matches swap-chains guidance. | INFERRED |
|  | Upload buffers (`CreateUploadBuffer`) are write-once per content (constants rebuilt per frame are | INFERRED |
|  | `_readback` (screenshot) is a readback buffer mapped after the frame fence. | INFERRED |
|  | Resource lifetimes: dispose happens after the final fence wait in `Dispose`. | INFERRED |
| 4. Shader literals handed to DXC must be ASCII (observed 2026-11-04) | `CompileShader` passes the C# raw string straight to `DxcCompiler.Compile`. A **non-ASCII character | INFERRED |
|  | 4 (two em dashes, two ellipses, in new comments) · `Terrain.hlsl:385:21: error: use of undeclared identifier 'atmosphereC'` — the source line is `return SceneColour(atmosphereColor);`, so the identifier was cut mid-token | INFERRED |

## 4. EndFrame, GPU submit, job threads (digest; detail §4.E1-§4.E3)

- `CRenderInterface::EndFrame 0x141c54c40` is the per-frame order. `0x141c56340` is **not** a flush/submit (no calls; CPU TRS math) — §C-12.
- Submit: `CCommandManager12` batch `FUN_141d56a60` (`0x141d56cc1 CALL [RAX+0x50]` = ExecuteCommandLists, `0x141d56ce7` Signal), single
  `FUN_141d56350`, flush-all `FUN_141d56480` (only vtable data refs `0x1451f3590`, `0x159b35b20`). D3D12 interface calls sit **+8 bytes** above
  public `d3d12.h` for all 8 methods examined (cause UNKNOWN, O-16). One command list per context.
- Jobs: `DAT_1462bc210` → worker pop loop → engine; `FUN_1400ca250` `vtable+0x20` is a queue-class predicate (render engine slot `0x1451f18e0`
  → `0x140068c00` returns 0) → render jobs go to `jobObj+0x28` (§C-13). Contexts per pass: §5.3.


### 4.E1 Evidence — EndFrame and `0x141c56340` (source `anno1800/archive/testings/AGENT-ENDFRAME.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Project: `C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_session` / `Anno1800.exe` | tooling |
| 1. What 0x141c56340 actually is | (`FUN_141c56340(param_1);` immediately before `FUN_141c412f0();`). | INFERRED |
|  | `obj = *DAT_1462bc698` and the container is a `std::vector<void*>` at `obj+0xb8 .. obj+0xc0`. | INFERRED |
|  | **The owner object (`*DAT_1462bc698`)** — 0x200 bytes, vtable `0x1451fc7c8`: | INFERRED |
|  | constructor · `FUN_141d90530` (body 141d90530..141d90710); writes `DAT_1462bc698` at `0x141d906c0` | INFERRED |
|  | destructor · `FUN_141d90720` — clears `DAT_1462bc698 = 0` (`0x141d90749`), destroys the vector at `+0xb8` via `FUN_140082590(param_1 + 0x17)` | INFERRED |
|  | created by · factory `FUN_141c3e920`, `case 0x14`: `FUN_1443d5968(0x200)` then `FUN_141d90530(...)` | INFERRED |
|  | class name · UNKNOWN (no assert/type strings; only `PTR_FUN_1451fc7c8` / `PTR_FUN_1451fbff8`) | OPEN |
|  | **The record written (`piVar3`), 0x40 bytes — reconstructed from the field accesses:** | INFERRED |
|  | `+0x00` · int · type tag; the body is processed **only if `*node == 0`** (`0x141c5636x`, `if ((piVar3 != 0) && (*piVar3 == 0))`) | INFERRED |
|  | `+0x20` · int · index of transform object **A** (`piVar3[8]`) | INFERRED |
|  | `+0x24` · int · index of transform object **B** (`piVar3[9]`) | INFERRED |
|  | `+0x28 +0x2c +0x30` · float3 · local offset for A (`piVar3[10..0xc]`) | INFERRED |
|  | `+0x34 +0x38 +0x3c` · float3 · local offset for B (`piVar3[0xd..0xf]`) | INFERRED |
|  | **So elements `+0x2..+0x7` are NOT a 4x3 matrix.** A 4x3 matrix is 12 floats; exactly **6 floats | INFERRED |
|  | (2 × float3)** are written, and `+0x28..+0x3c` are *read* as inputs, so they cannot be part of the | INFERRED |
|  | (`*(ulonglong*)(piVar3+2)`, `piVar3[4]`, `*(ulonglong*)(piVar3+5)`, `piVar3[7]`). | INFERRED |
|  | **Source transform layout of each object in the `param_1+0x178` array** (read by the function): | INFERRED |
|  | 1. `n = x²+y²+z²+w²` (`fVar13`), `q' = (w, -x, -y, -z) / n` — the stored quaternion's x,y,z are | INFERRED |
|  | sign-flipped (`XOR` with `DAT_14550f8c0`, the sign bit constant, at `0x141c56373`) and the whole | INFERRED |
|  | thing divided by the *squared* norm, i.e. `conjugate(q)/\|q\|²`. | INFERRED |
|  | 3. `out = position + rotate_by(q', v)` (the products `fVar25/fVar18/fVar17/fVar28` are the | INFERRED |
|  | `q'⊗v⊗q` sandwich). | INFERRED |
|  | **Consumer of `+0x08..+0x1c`: UNKNOWN.** See the UNKNOWN list; no xref evidence was found. | OPEN |
|  | **Other entry points:** besides the direct call from EndFrame (`0x141c54de3`), the function is also | INFERRED |
|  | referenced from raw data slots `0x145b01a98`, `0x145b01aa8` and `0x159b2be48`, i.e. it is *also* | INFERRED |
| 2. CRenderInterface::EndFrame `0x141c54c40` — authoritative per-frame order | Body `141c54c40..141c54e0a`. `lVar1 = *(DAT_1462bc740 + 8)`; `param_1` = CRenderInterface. | INFERRED |
|  | 1 · `lVar1 != 0 && *(lVar1+0x98) != 0` · `FUN_141dca050` · early per-frame hook on the "render context" object (`DAT_1462bc740+8`) | INFERRED |
|  | 2 · `*(DAT_1462bc7d0+0x4d60) == DAT_1462bc7d0+0x28 && *(lVar1+0x78) != 0` · `FUN_141d0f0f0` · secondary frame hook, only when the job/queue list is in its "empty" state | INFERRED |
|  | 4 · `lVar1!=0 && *(DAT_1462bc7d0+0x4d60)==DAT_1462bc7d0+0x28 && (*(param_1+0x1cc) & 1)` · `FUN_141c55b80` · flag-gated (bit 0) side pass | INFERRED |
|  | 8 · `slot = *(uint*)(DAT_1462bc7d0+0x4e30)`, ring `*(DAT_1462bc7d0+0x4e28)`, stride 0x40; if `slot->vec[1..2]` non-empty · `(**(code**)(*plVar4 + 0x10))(plVar4, 0)` · **virtual slot +0x10** on the current frame-slot object; then `+0x4e30++` (ring advance) | INFERRED |
|  | 10 · per frame slot, per element of `slot+0x20..+0x28` · `(*(code*)**(undefined8**)*puVar6)()` · **virtual slot +0x0** on every queued object — drains the deferred-task lists | INFERRED |
| 3.1 The function | then, for every command list wrapper `plVar2` in the passed vector: | INFERRED |
|  | `CCommandQueue12*` comes from `*(manager + 0xb8 + index*8)`. | INFERRED |
|  | 9 · `+0x48` · `ID3D12GraphicsCommandList::Close` · `0x141d56bf6` | INFERRED |
|  | 14 · `+0x70` · `ID3D12CommandQueue::Signal` (2 args, fence+value) · `0x141d56ce7` | INFERRED |
|  | 15 · `+0x78` · `ID3D12CommandQueue::Wait` (2 args) · `0x141d5688x` in `FUN_141d56480` | INFERRED |
| 3.2 What array is submitted | A **thread-local `std::vector<ID3D12GraphicsCommandList*>`** guarded by `DAT_146421ad0` | INFERRED |
|  | (thread-local-init guard) with `begin/end = DAT_146421ad8 / DAT_146421ae0`; its capacity end is | INFERRED |
|  | `DAT_146421ae8`. It is filled in the loop at `0x141d56c00..0x141d56c69` from **`plVar2[0x35]` | INFERRED |
|  | `DAT_146421af8 / DAT_146421b00 / DAT_146421b08` collects `plVar2[0x54]` (= `+0x2a0`), the command | INFERRED |
|  | allocators. The submit only happens if the two vectors have **equal length** (`0x141d56cb6 CMP R9,RAX`), | INFERRED |
|  | and `R8` at the call still holds `DAT_146421ad8` (it was only used in `SUB R9,R8` at `0x141d56c9c`), | INFERRED |
| 3.3 Who drives it | **`FUN_141d56480`** — the command manager's per-frame executor (`param_1[0x17]` = `+0xb8` queue | INFERRED |
|  | array, `param_1[0x1d..0x1e]` = `+0xe8..+0xf0` list wrappers): | INFERRED |
|  | cross-queue dependency submission: `FUN_141d56a60(...)` at `0x141d56679` and `0x141d566b6` | INFERRED |
|  | (then `queue->Wait(fence,value)` at `+0x78` to sync the two queues); | INFERRED |
|  | main loop, 4 iterations over the queue-type table `&DAT_1451f4150`, `FUN_141d56a60(param_1, type, vec)` | INFERRED |
|  | at `0x141d567a8` for every non-empty per-type vector. | INFERRED |
| 4. Is `0x141c56340` on the GPU submission path? — **No (refuted)** | 4. Its only side effect is writing `node+0x08..+0x1c` (two float3 per node) in a singleton object | INFERRED |
| 6. Corrections to prior labels | `0x141c56340` = **NOT** `CRenderInterface::FlushCommandLists`. The binary contains **no** string | INFERRED |
|  | `FlushCommandLists`, `SubmitCommandLists`, `CommandManager12` returned only | INFERRED |
|  | `rd3d::CCommandQueue12::Create`, `rd3d::CCommandManager12::PreCreate`, | INFERRED |
|  | `rd3d::CCommandManager12::Create` and the two `.cpp` paths). The label was a guess. | INFERRED |
|  | The earlier "writes a 4x3 matrix to `piVar3[2..7]`" is **wrong**: 6 floats are written | INFERRED |
|  | (two float3 world points), and `piVar3[0xa..0xf]` are inputs. | INFERRED |

### 4.E2 Evidence — job worker threads (source `anno1800/archive/testings/AGENT-JOB.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | All addresses are image-virtual addresses in `Anno1800.exe` (Ghidra project `ghproj_dev12`). | tooling |
| 0. Correction to the inherited notes (important) | `FUN_1400ca250` @ `0x1400ca250`, body `0x1400ca250..0x1400ca3f9` | INFERRED |
|  | `0x1400ca286  MOV RCX,[R14+0x10]` (R14 = descriptor, so `RCX = descriptor->arg1`) | INFERRED |
|  | `0x1400ca28a  MOV RAX,[RCX]` (vtable) | INFERRED |
|  | `0x1400ca290  TEST RAX,RAX` / `0x1400ca293 JNZ 0x1400ca2a5` | INFERRED |
|  | `0x1400ca29e  CALL 0x1400cb2b0` = push descriptor into the container at `jobObj+0x28` | INFERRED |
|  | `0x1400ca2af/0x1400ca2c2` = push descriptor into the `std::vector<desc*>` at `jobObj+0x50` | INFERRED |
|  | `CRenderEngine` vtable = `0x1451f18c0` (set at `0x141c376e0`, `0x141c376e0..0x141c37a67`, which also stores `DAT_1462d7748 = param_1`) | INFERRED |
|  | `0x140068c00: XOR EAX,EAX` / `0x140068c02: RET` (2 instructions, 3 bytes) — **always returns 0** | INFERRED |
| 1. Worker thread procedure (the pop loop) | Chain, all inside the job-manager module (`0x1400c....`): | INFERRED |
|  | `FUN_1400ca400  (per pool-entry: start one OS thread)     0x1400ca400..0x1400ca5ee` | INFERRED |
|  | `-> thread body  FUN_1400caca0                         0x1400caca0..0x1400cad09` | INFERRED |
|  | `-> work loop FUN_1400cbca0                       0x1400cbca0..0x1400cc0fb` | INFERRED |
|  | `-> execute  FUN_1400ca810                   0x1400ca810..0x1400ca9f7` | INFERRED |
|  | `0x1400ca482  pcStack_a0 = FUN_1400caca0` (thread entry point stored into the std::thread wrapper allocated at `0x1400ca47x`, size 0x80) | INFERRED |
|  | `0x1400ca4xx` stores `poolEntry+0x18 = wrapper` | INFERRED |
|  | `SetThreadPriority` via `DAT_144ec9468(thread, DAT_14504d2b0[pool+0x10])` | INFERRED |
|  | `SetThreadAffinityMask` via `DAT_144ec9478(thread, pool+0x8 << entryIndex)` (with `pool+0x8 == -1` short-circuit to `-1`) | INFERRED |
|  | while (*(char*)(jobMgr + 0x1374) == '\0')          // 0x1400caca0..0x1400cacb0 | INFERRED |
|  | `jobMgr+0x1374` is the "shut down" byte set by `FUN_1400c93b0` (`0x1400c93b0..0x1400c95d7`, `LOCK; param_1[0x1374]=1`). | INFERRED |
|  | `poolEntry+0x00` = priority (rejected if `> 7`, `0x1400cbcb2`), `poolEntry+0x08` = this worker's logical mask bit | INFERRED |
|  | `lVar10 = *(jobMgr + 0x20 + id*8)` = job object; skip unless `(job->mask(+0x8) & ownBit) != 0` (`0x1400cbcbf`) | INFERRED |
|  | lock `job+0x20`, then either pop the `job+0x50` vector (`FUN_1400cb160`) or take the next element of the ring at `job+0x28` (`job+0x30` table, `job+0x38` mask, `job+0x40` cursor, `job+0x48` count) | INFERRED |
|  | `0x1400cc0af  CALL 0x1400ca810` (RCX=jobMgr, RDX=descriptor, R8=job) — **this is the execution** | INFERRED |
|  | `0x1400cc0b4  MOV RDX,[R13+0x40]` then `0x1400cc0c9  CALL 0x1400d2090` (signal global barrier) | INFERRED |
|  | idle path: `0x1400cc08c  CALL 0x1400d2100(poolEvent = pool+0x1d8, ownBit \| 1<<62)` and `0x1400cc098 CALL 0x1400d2100(jobMgr+0x10, ownBit \| 1<<62)` — see §3. | INFERRED |
|  | `FUN_1400d2100(event, mask)` `0x1400d2100..0x1400d217b` = **wait**: loop `while ((event->bits(+0x40) & mask) == 0) cv_wait(event+0x30, event+0x8, 10ms);` then clear the waited bits if `event+0x38 == 0`. | INFERRED |
|  | `FUN_1400d2090(event, mask)` `0x1400d2090..0x1400d20f9` = **signal**: `event->bits \|= mask; cv_notify_all(event+0x30)`. | INFERRED |
|  | `DAT_144ec9650` = condition-variable notify (referenced from `0x1400ca39c`, `0x1400cc0xx`, `0x1400c905c`, ...); `DAT_144ec95d0/0x144ec95e0` = lock/unlock; `DAT_144ec9648` = cv wait with timeout. | INFERRED |
| 2. What the worker calls with (arg1, arg2) — proof | `arg1` is the object submitted by `FUN_1400ca070` (`0x1400ca070..0x1400ca1bb`): | INFERRED |
|  | `0x1400ca167  lVar5 = FUN_1400cc820(jobMgr+0x1310)` (descriptor allocator) | INFERRED |
|  | `0x1400ca184  FUN_1400ca250(jobMgr, jobObj, descriptor)` | INFERRED |
|  | `arg1` for the render jobs is `DAT_1462d7748` (see `0x141c42017  MOV R8,RBX` with RBX = engine, and `0x141c4202c  CALL 0x1400ca070`). | INFERRED |
|  | string evidence: `rd3d::CRenderEngine::Create` @ `0x1451e48b0`, `rd3d::CRenderEngine::BeginFrame` @ `0x1451e4a40`, `rd3d::CRenderEngine::DefineRenderPassIO` @ `0x1451e3d70` | INFERRED |
|  | +0x00 · `0x141c37a70` · deleting dtor (pairs with `FUN_141c37ab0`) | INFERRED |
|  | Cross-check: `ExecutePassList` is never called directly anywhere — `xref 141c42170` returns only data references (`0x1451f18d0` = this vtable slot, plus `0x1451f3fc8`, `0x1451f5648`, `0x145b00e1c/2c/48`). So the only ways it can run are via `vtable+0x10`. | INFERRED |
|  | The same slot is also invoked by the **main thread**, directly, at `0x141c4204f` (`CALL [RAX+0x10]`, `RAX = *(RBX)` = engine vtable, `RDX = *(*[RBX+0x330])` = pass context 0) inside `FUN_141c41f80` (see §4). | INFERRED |
|  | What `ExecutePassList` does (`FUN_141c42170`, `0x141c42170..0x141c423ce`): | INFERRED |
|  | `0x141c42170+` `lVar11 = TLS; *(TLS+0x1560) = param_2` (current pass context per thread) | INFERRED |
|  | iterate `[ctx+0x10, ctx+0x18)` = `std::vector<pass*>` | INFERRED |
|  | if true: walk the engine's per-pass batch vector `(*(engine+0x318))[p->[0x08]]` of 0x20-byte items; per item: `obj = *(engine + 0x230 + item[0]*8)`; if `obj && obj->vtable[8]() != 0` then `(*(item+8))(*(item+0x10))` — i.e. replay the recorded draw call | INFERRED |
|  | `FUN_141c423d0` (`0x141c423d0..0x141c425f1`) is the identical single-pass body, used for the main-thread-only passes (see §4). | INFERRED |
| 3. Why `vtable+0x20` is called, and where the real wake-up is | The same predicate is consulted by the worker when both containers are non-empty: `0x1400cbe..` calls `(**(code**)(**(longlong**)(**(longlong**)(job+0x50) + 0x10) + 0x20))()` and prefers the vector when the result is `> 0`. With the constant 0 stub, the vector path is dead for render jobs. | INFERRED |
|  | `0x1400ca2f5..`: if `vector.size + *(job+0x48) != 1` -> return (someone already signalled) | INFERRED |
|  | lock `pool+0x1e0` (the pool mutex; `jobMgr + prio*0x1f0 + 0x520`) | INFERRED |
|  | `lVar5 = *(jobMgr + prio*0x1f0 + 0x518)` = `pool+0x1d8` = the per-pool **"Process Event"** created in `FUN_1400c8aa0` (`0x1400c8aa0..0x1400c8b2a`, `FUN_1443f16a0(name,"Process Event")`) | INFERRED |
|  | `event->bits(+0x40) \|= job->mask(+0x8)`; then `DAT_144ec9650(event+0x30)` (cv notify) unless `event+0x38 != 0` | INFERRED |
|  | unlock; then, if `job+0x18` (the job's completion event) has `+0x38 != 0`, clear its bit 0 (`& ~1`) so the waiter will block again for the next batch | INFERRED |
|  | A worker sleeping in `FUN_1400d2100(pool+0x1d8, ownBit\|1<<62)` wakes **only** if its own logical bit was OR-ed in, i.e. only the worker whose bit matches `job->mask` wakes. `1<<62` is the shutdown/wake-all bit (`FUN_1400c93b0` ORs `0x4000000000000000` into all pool events and the global barrier, `0x1400c9419`, `0x1400c9460`). | INFERRED |
|  | The main thread's completion wait is a different event: `FUN_1400c9fe0(jobMgr, id)` (`0x1400c9fe0..0x1400ca061`) spins on `job->[0x18]` bit 0 with 10 ms cv waits, then clears bit 0. Bit 0 is set by `FUN_1400ca810` at `0x1400ca957..` when `job+0x14 == 0 && job+0x48 == 0 && job+0x50 == job+0x58` (nothing in flight, nothing queued). | INFERRED |
|  | One caveat path: `FUN_1400ca810` can forward a descriptor instead of running it, if `DAT_1462bc230 != 0 && *DAT_1462bc230 == 0` and the descriptor's owning thread id (from `FUN_1400d2c10`) differs from `GetCurrentThreadId()` — then `FUN_1400cc100(jobMgr, descriptor)` is called (`0x1400ca8xx`). This "run on owner thread" feature is only active when that global is configured; the renderer never sets it. | INFERRED |
| Pool layout | `FUN_1400c8fb0` (`0x1400c8fb0..0x1400c93a5`, job-manager init) builds 8 pools of `0x1f0` bytes at `jobMgr+0x340+i*0x1f0` (array destructor at `0x1400c8f2a` proves stride 0x1f0, count 8). | INFERRED |
|  | `+0x00` configured worker count, `+0x08` affinity mask (init `-1`), `+0x10` thread-priority class index, `+0x18` OR of all worker bits, `+0x20` index of the pool's first worker (shift), `+0x28/+0x30` `std::vector<poolEntry>` of 0x20-byte entries, `+0x40` array of 100 job ids (init to 100 = invalid, `FUN_1400cad60`), `+0x1d0` id count, `+0x1d8` "Process Event", `+0x1e0` mutex, `+0x1e8` counter, `+0x1f0`... (next pool) | INFERRED |
|  | entry: `+0x00` priority, `+0x08` logical mask bit `1<<globalWorkerIndex`, `+0x10` thread id, `+0x18` thread wrapper | INFERRED |
|  | 0 · +0x340 · `min(3, hw)` · 3 · `0x1400c90dc..0x1400c90eb` | INFERRED |
|  | 1 · +0x530 · 4 · 2 · `0x1400c90f0..0x1400c9100` | INFERRED |
|  | 2 · +0x720 · 1 · 4 · `0x1400c9105..0x1400c9115` | INFERRED |
|  | 3 · +0x910 · 1 · 3 · `0x1400c911a..0x1400c912a` | INFERRED |
|  | 4 · +0xb00 · 1 · 3 · `0x1400c912f..0x1400c913f` | INFERRED |
|  | 5 · +0xcf0 · `max(3, hw-4)` · 3 · `0x1400c9144..0x1400c9153` | INFERRED |
|  | 6 · +0xee0 · 1 · 6 · `0x1400c9158..0x1400c9168` | INFERRED |
|  | **7** · **+0x10d0** · **4** · **5** · **`0x1400c916d..0x1400c917d`** | INFERRED |
|  | (`hw` = logical processors, from the SYSTEM_INFO at `0x1400c908a`/`0x1400c90bb`, field `+0x20`.) | INFERRED |
|  | `FUN_1400ca5f0` (`0x1400ca5f0..0x1400ca80c`) only *raises* a pool whose configured count is <1 to `hw` and then trims the largest pool until the total is <= 62 — pool 7 is never touched because it is configured to 4. | INFERRED |
|  | => **priority 7 has exactly 4 OS worker threads** (spawned by `FUN_1400ca400` from `FUN_1400c8fb0`'s per-entry loop at `0x1400c91a5..`, the "adopt current thread" branch is taken only for priority 6, entry 0). | INFERRED |
| Job -> worker binding | Job object (`0x70` bytes, `FUN_1400c9920` `0x1400c9920..0x1400c9b34`): `+0x00` id, `+0x04` priority, `+0x08` mask, `+0x10` owner thread id (prio 6 only), `+0x18` completion event, `+0x20` mutex, `+0x28` ring, `+0x50` vector. | INFERRED |
|  | `pool+0x18` is the OR of all `1<<globalIndex` bits and `pool+0x20` is the pool's first global index (`0x1400c8fb0`, `plVar9[-3] \|= 1<<uVar15`, `plVar9[-2] = uVar15`). | INFERRED |
|  | => the four jobs created with masks 1/2/4/8 land on bits `shift+0..shift+3`, i.e. **job i is bound to worker i of pool 7** — 4 distinct threads, running 4 pass contexts simultaneously. | INFERRED |
| Main thread | `FUN_141c41f80` (`0x141c41f80..0x141c42162`) is the parallel frame path, called from `FUN_141c412f0` at `0x141c41520` (only when `*(engine+0x300) & 1 != 0`, else the frame is not rendered / passes go through the per-pass path). | INFERRED |
|  | `0x141c41fdb  CMP dword [RBX+0x378],-1` / `0x141c41fe8  TEST byte [RBX+0xe4],0x40` — bail out of the parallel path if no job ids or if the "no MT rendering" flag is set. | INFERRED |
|  | `0x141c42010..0x141c4202c`: 4x `FUN_1400ca070(jobMgr, id[i], engine, ctx[i+2], 0)`; `R14` starts at `0x10` and `R9 = *(RBX+0x330)` (ctx vector data), so arg2 = **ctx[2], ctx[3], ctx[4], ctx[5]**. | INFERRED |
|  | `0x141c4203f..0x141c4204f`: the **main thread executes ctx[0] itself** via `CALL [RAX+0x10]` = `ExecutePassList(engine, ctx[0])`. | INFERRED |
|  | `0x141c42060..0x141c42069`: 4x `FUN_1400c9fe0(jobMgr, id[i])` — the main thread blocks until each job's completion event fires. | INFERRED |
|  | Afterwards (`0x141c42078..`): passes listed in `engine+0x360/+0x368` (`vector<int>`) are run **sequentially on the main thread** by `FUN_141c423d0` (`0x141c423d0`) when the parallel path was skipped. | INFERRED |
|  | => the main thread is **not** a pool-7 worker. It participates as a worker only for priority 6 (entry 0), and only when the `jobMgr+0` config byte is non-zero (`FUN_1400c8fb0`, the `(iVar5 != 6) \|\| (uVar10 != 0)` branch at `0x1400c919x`). | INFERRED |
|  | Job-id creation (given, re-confirmed): `0x141c3f7b0`, loop calling `FUN_1400c9920(DAT_1462bc210, 7, uVar12)` with `uVar12` shifted left each iteration from 1 (=> 1,2,4,8), storing 4 ints at `engine+0x378`; guarded by `(engine+0x8) in {1,2}` and `(engine+0xe4 & 0x40) == 0`. | INFERRED |
| UNKNOWN (not provable from what I examined) | 1. **Pass context index 1** — never dispatched (`0x141c42010` starts at ctx[2]) and never executed inline (`0x141c4204f` uses ctx[0]). `FUN_141c412f0` (`0x141c412f0..0x141c41ac5`) only calls `vtable+0x30` on every element of the ctx vector near the end of its body. Nothing I found executes ctx[1]. UNKNOWN who does. | OPEN |
|  | 2. **`descriptor+0x40`** read at `0x1400cc0b4` (`MOV RDX,[R13+0x40]`) and used as the mask for signalling the global barrier `jobMgr+0x10`. The descriptor pool `FUN_1400cc820` (`0x1400cc820..0x1400cc8e3`) allocates **0x28-byte** nodes (stride 5 qwords: `puVar4 + 5`), and `FUN_1400ca070` only initialises `+0x00/+0x08/+0x10/+0x18/+0x20`. So `+0x40` lies outside the descriptor layout — its origin/meaning is UNKNOWN (possibly a benign over-read of the next node's `arg2`). | OPEN |
|  | 3. **Purpose of the global barrier** `jobMgr+0x10` ("Scheduler Job Queues Barrier Event", created `0x1400c8fb0`, bits pre-set to `0x3fffffffffffffff` at `0x1400c9045`). Workers wait on it (`0x1400cc098`) and signal it after each job (`0x1400cc0c9`). The rendezvous semantics beyond "wait for bit set" are UNKNOWN. | OPEN |
|  | 4. **Meaning of `jobMgr+0x0` / `jobMgr+0x1`** config bytes (`*(undefined2*)DAT_1462bc210 = *param_2` at `0x1400c8fb0` start): `+0` gates "main thread becomes priority-6 worker 0", `+1` selects the pool-size formula. Exact source of the config UNKNOWN. | OPEN |

### 4.E3 Evidence — GPU submit (CCommandManager12) (source `anno1800/archive/testings/AGENT-SUBMIT.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | All addresses are image-base-relative VA in `Anno1800.exe` (Ghidra project `ghproj_passbind`). | tooling |
| 0. Correction to the task premise (important) | `ID3D12CommandQueue::ExecuteCommandLists` is **not** at `[queue+0x48]` in this binary. Every D3D12 | INFERRED |
|  | `ID3D12Device::CreateCommandQueue` (0x38) · **0x40** · `FUN_141d43e70` (CCommandQueue12::Create) calls `[device+0x1f8]->vtbl[0x40]` with `{Type,Priority,Flags,NodeMask}` desc + `IID_ID3D12CommandQueue` (GUID at `0x1451f3c78` = `0ec870a6-5d7e-4c22-8cfc-5baae07616ed`) | INFERRED |
|  | `ID3D12Device::CreateCommandList` (0x58) · **0x60** · `FUN_141d43980` (CCommandList12::Create) calls `[device+0x1f8]->vtbl[0x60]` with `(1, listType, pAllocator, NULL, riid, ppList)` | INFERRED |
|  | `ID3D12GraphicsCommandList::Close` (0x40) · **0x48** · `0x141d56bf6`, `0x141d563bf` | INFERRED |
|  | `ID3D12GraphicsCommandList::Reset` (0x48) · **0x50** · `0x141d56dce` | INFERRED |
|  | `ID3D12Fence::SetEventOnCompletion` (0x40) · **0x48** · `0x141d5645a` | INFERRED |
|  | `ID3D12Fence::GetCompletedValue` (0x38) · **0x40** · `FUN_141d56480` (`[queue+0x18]->vtbl[0x40]` result stored to `queue+0x20`) | INFERRED |
| 1a. Batch path — `FUN_141d56a60` (0x141d56a60..0x141d56f8a) | `0x141d56c7b`). Its elements are the **raw `ID3D12GraphicsCommandList*`** taken from each | INFERRED |
|  | context's `ctx+0x1a8` (pushed at `FUN_141d56a60`, decomp: `lStackX_8 = plVar2[0x35]`, i.e. | INFERRED |
|  | `*(ctx+0x1a8)`; `ctx+0x1a8` is the list pointer written by `CCommandList12::Create` — see §2). | INFERRED |
|  | **Count:** number of *dirty* contexts of one queue type, i.e. `(DAT_146421ae0-DAT_146421ad8)/8` | INFERRED |
|  | (`0x141d56c99`). A context is dirty when `*(int*)(ctx+0x1c0) != 0` (counter bumped by every | INFERRED |
|  | state-setting context method, e.g. `FUN_141d39400`, `FUN_141d394b0`, `FUN_141d395a0`, | INFERRED |
|  | `FUN_141d39600` all do `*(int*)(param_1+0x1c0) += 1`). | INFERRED |
| 1b. Single path — `FUN_141d56350` (0x141d56350..0x141d5647f) | `(**(*plVar3 + 0x50))(plVar3, 1, &lStackX_10)` — call site hit at **0x141d563f1** (`ff 50 50`), | INFERRED |
|  | So: `ExecuteCommandLists(1, &list)` for exactly one context, then `Signal` (`[queue+0x70]`, | INFERRED |
|  | `0x141d56450` area) and, when the caller's flag is set, `SetEventOnCompletion(fence,value,handle)` | INFERRED |
|  | at **0x141d5645a** followed by `WaitForSingleObject(handle, INFINITE)` (`(*DAT_144ec9448)(lVar2,0xffffffff)`). | INFERRED |
| 1c. Who drives it — `FUN_141d56480` (0x141d56480..0x141d56a53) = "flush all queues" | table at `0x1451f3590` (entry `+0x20` of the table at `0x1451f3570`, whose `+0x08` entry is the | INFERRED |
|  | context factory `FUN_141d56230` and whose `+0x18` entry is `FUN_141d56350`) — i.e. it is reached | INFERRED |
| 2. One command list per context, not a global pool | `CCommandList12` is an **inline sub-object of the command context**, at `ctx+0x1a0`: | INFERRED |
|  | `this[+0x10]`/`this[+0x18]` (`ctx+0x1b0`/`ctx+0x1b8`). | INFERRED |
|  | The context's init (`FUN_141d38e70`, body 0x141d38e70..0x141d38fa8, vtable slot `+0x08` of the | INFERRED |
|  | It also stores the allocator at `ctx+0x1c8` and the queue by type from `device+0xb8`. | INFERRED |
|  | `0x141d388d0`: `*param_1 = &PTR_FUN_1451f3d10`); object size is `0x9508` | INFERRED |
|  | (`FUN_141d56230` = `FUN_1443d5968(0x9508)` + `FUN_141d388d0`). | INFERRED |
|  | context's `+0x08` vtable slot. The 6 objects at `DAT_1462d7748+0x330` are iterated as a separate | INFERRED |
|  | RenderEngine.cpp:0x682): `for (puVar10 = *(lVar7+0x330); puVar10 != *(lVar7+0x338); ++puVar10) | INFERRED |
|  | **Reset and reused** (`0x141d56dce`, `0x141d56dd1`). | INFERRED |
| 3. Where lists are Closed and Reset (reuse) | (`0x141d56d5c`–`0x141d56d6b`) and from the two allocator pools `device+0x558` (type 2/compute) | INFERRED |
|  | and `device+0x590` (other) at `0x141d56d34`–`0x141d56d4d` — matching the established | INFERRED |
|  | Context-state reset for a new recording: `FUN_141d392c0` (context vtable `+0x38`) clears the | INFERRED |
| 4. Submission order | 1. Iterate the device's context vector in **vector order**: `0x141d565ea MOV R14,[RDI+0xe8]` | INFERRED |
|  | (begin) / `0x141d565db MOV R8,[RDI+0xf0]` (end), loop head `0x141d56610 MOV RBP,[R14]`. | INFERRED |
|  | 2. For each context, append it to the batch of its queue type: `DAT_146421a70 + type*0x18` | INFERRED |
|  | (4 vectors of 0x18 bytes; constructed at `0x141d565af`–`0x141d565c5`, | INFERRED |
|  | `FUN_1443d612c(&DAT_146421a70,0x18,4,...)`, `MOV EBP,0x4`). | INFERRED |
|  | (`0x141d56626`/`0x141d56650`/`0x141d56654 CMP R12D,ECX`), flush the dependency type's batch | INFERRED |
|  | `0x141d566da MOV RCX,[RDI+0xb8]` (queue array), `0x141d566f5 MOV RDX,[RDX+0x18]` (dependency | INFERRED |
|  | fence), then `(**(code **)(*plVar5 + 0x78))(plVar5,lVar8,uVar6)` (decomp) = `Wait(fence,value)`. | INFERRED |
| 5. Does CCommandQueue12 have a Submit/Execute method? | `*(int*)this = type` (+0x0), the `ID3D12CommandQueue*` at +0x8, and initializes the fence | INFERRED |
|  | sub-object at +0x10 via `FUN_141d44390(this+0x10, type)`; the `ID3D12Fence*` lives at | INFERRED |
|  | `queue+0x18`, the signal counter at `queue+0x28`/`queue+0x30`, the event pool at `queue+0x38` | INFERRED |
|  | (all read at `0x141d56ce3`, `0x141d56cd4`, `0x141d566f5`, `0x141d5645a`). | INFERRED |
|  | `FUN_141d56350` — submit one context (Close + `ExecuteCommandLists(1,&l)` + Signal [+ optional | INFERRED |
|  | `ctx+0x1a8`; then `ExecuteCommandLists(count, vector.data())` on `queue[N].+0x8`, `Signal` the fence, | INFERRED |
| UNKNOWN (and what evidence is missing) | xrefs** (`xref 141d56230` → only the data entry `0x1451f3578`), and `0x141d56230` is the | INFERRED |
|  | only allocator of the `0x9508` context object (a byte scan for `08950000` → 6 hits, only | INFERRED |
|  | `mov rax,[rax]; call [rax+0x20]` (`488b00ff5020`) found only 5 hits, none in the rd3d range. | INFERRED |
|  | point at `0x141d392a0`/`0x141d392b0`, which Ghidra does not model as functions — possibly | INFERRED |

## 5. Passes

### 5.1 Pass objects, pass 0 and pass 16 (digest; detail §5.E1 AGENT-PASS0)

Pass class: 9 virtual slots + COL; `+0x08` pass id, `+0x0c` manager index (contract: sub id), `+0x0d` active, `+0x18` command list (§9.2).
Pass 0 vtable `0x1451fb550`, execute `vtable+0x28 = 0x141dab7f0`; `0x14004ee00` empty stub; `DAT_1462d7748+0x300` bit 0 and the `+0x360`
id vector gate passes; ids 0xc/0xf/0x11 dead; pass 16 execute `0x141dabae0`, activate `0x141dae2b0`. INFERRED unless quoted in §5.E1.
### 5.2 The pass executor `ExecutePassList 0x141c42170` (contract C4, CONFIRMED)

```
141c421b0  MOV RDI,[RBX+0x10]        ; pass list begin
141c421b4  MOV RSI,[RBX+0x18]        ; end
141c421e0  MOV R12,[RDI]             ; pass
141c421ec  CMP byte [R12+0xd],0      ; enabled
141c42203  MOV RCX,[R12+0x18]        ; pass command list (§9.2)
141c4221f  MOV EDX,[R12+0x8]         ; pass kind id
141c42224  CALL [RAX+0x248]          ; cmdlist->bind(kind)
141c4222a / 141c42231 CALL [RAX+0x28]; pass->execute() -> bool
141c42234  TEST AL,AL / JZ next
141c42247  MOV R8,[RSP+0x60]         ; engine
141c4224c  MOV ECX,[R12+0x8]
141c42251  MOV RDX,[R8+0x318]        ; vector<recordVector*> indexed by pass kind
141c42258  MOV RAX,[R8+0x320] ; 141c4225f SAR 3 ; 141c42266 CMP / JNC
141c4226e  MOV R14,[RDX+RCX*8]
141c4227b / 141c42281  (end-begin)>>5   ; 0x20-byte records
141c422b7  MOVZX EAX,[RSI+RDI]       ; record+0 renderer index
141c422bb  MOV RCX,[R8+RAX*8+0x230]  ; renderer object
141c422cb  CALL [RAX+0x8]            ; renderer gate
141c422e1  MOV RAX,[RSI+RDI+0x10]    ; record+0x10 per-renderer data
141c422f8  CALL [RSI+RDI+0x8]        ; record+0x08 callback
```

A pass is a **bind + state transition**; the draws are the 0x20-byte callback records registered by
`RegisterPass 0x141c3d9f0` (`{u8 rendererIdx +0x00, fn +0x08, this +0x10, name +0x18}`, appended to `[[engine+0x348]…]`).
One pass id can own many callbacks.

Registration is append-only (70 `CALL 0x141c3d9f0` sites, one in a 4-iteration loop = 91 records, 15 pass ids
`1,2,3,4,5,6,7,8,9,0xa,0xb,0xd,0xe,0x10,0x12`; **ADOPTED** from the inventory, spot-verified):
`141c389cc LEA RAX,[0x1451e3940] "Dynamic vegetation generation"`, `141c389d6 LEA R9,[0x14004ee00]` (stub callback),
`141c389e2 MOV EDX,0xe`, `141c389ea CALL 0x141c3d9f0`; `141c389ef [0x1451e3928] "Terrain (Z Pre-Pass)"`, `141c389f9 LEA R9,[0x141c39320]`,
`141c38a05 MOV EDX,0xb`, `141c38a0d`; `141c38a12 [0x1451e3978] "Streets (Z Pre-Pass)"`, `141c38a1c LEA R9,[0x141c39330]`,
`141c38a28`, `141c38a2d`, `141c38a30`.

Pass objects live in an **id-indexed array at `engine+0x348`**: builder `FUN_141c37c30` (805 instructions) allocates
`0xf8` bytes per pass, `*pass = &UNK_1451fb6e0`, `pass->vtable[8](pass,id,subId)`, and writes `[engine+0x348]+8·id`
(`+0x70` id 0x0e sub 0x0e; `+0x58` id 0x0b sub 0x25; `+0x68` id 0x0d sub 0x14 with `+0x48/+0x50` aliased; `+0x90` id 0x12
sub 0x25; `+0x10..+0x40`, `+0x80` ids 2..8, 0x10). Creation order (14, 11, 13, 18, …) ≠ frame order; ascending-id frame
order is **INFERRED** (no comparator). Registration ordinals that matter: 2-7 Z pre-pass, 8 SDSM analysis, 16-22 shadow
casters, 23-27 reflection, 28 main group (15 sub-steps), then SSAO, particles, water, post. Within one pass id,
registration order = draw order.
### 5.3 `RegisterPasses 0x141c389b0` — the 70 registrations (source: `engine/ENGINE-PASS-INVENTORY.md`, 2026-11-08)

Produced in `ghproj_renderers` (read-only) with corpus `renderer.c:37049-37127` (decompiled body of `0x141c389b0`),
`rg "FUN_141c3d9f0\("` → 71 hits (1 definition + 70 calls), scripts `passinv.py`..`passinv4.py`, evidence files
`passinv.dis` (516 instructions), `passinv.out`, `passinv2.out`, `passinv3.out`, `passinv_callbacks.json`,
`passinv_targets.json` (59 callback functions created in memory only; `FUN_141de4c10` and `FUN_141e3b250` are the two
scene-walk helpers).

**PROVEN:** `xrefs_to(0x141c3d9f0) = 73` = 70 CALLs `0x141c389ea .. 0x141c392f4` (all inside `0x141c389b0`) + 3 DATA from
`0x145b002bc`, `0x145b002f8`, `0x159b2b8b4` (unwind records — by address only, O-12). Loop:
`0x141c38bd5 MOV EDI,4`, `0x141c38be1 MOV ESI,EDI`, `0x141c38c00 LEA R9,[0x141c39400]`, `0x141c38c0f MOV EDX,EDI`
(passId 4..7), `0x141c38cbd INC EDI`, `0x141c38cbf SUB RSI,1`, `0x141c38cc3 JNZ 0x141c38c00` → 70 − 7 + 28 = 91 records.

`RegisterPass(engine, int passId, byte rendererIdx, void* callback, char* name)` `0x141c3d9f0` (**PROVEN**): returns if
`(engine+0x350 − engine+0x348)>>3 <= passId`; gets per-renderer pass data from `[engine+0x230+idx*8]->vtable[0x80]()`
(returns if null); stores `[data+8] = [engine+0x348]+passId*8`; record `{+0x00 u8 rendererIdx, +0x08 callback, +0x10 data,
+0x18 name}`, appended `+= 0x20`. Consequences: `rendererIdx` indexes the 26 renderer slots `engine+0x230..+0x300`;
registration order = within-pass order (no sort); a registration is silently dropped if `passId >= passCount` or the
renderer's `vtable+0x80` returns null.

Name strings are single-byte ASCII (ASCII scan finds all 70, UTF-16 none): e.g. `1451e3940 'Dynamic vegetation generation'`,
`1451e3ee8 'SSAO'`, `145075338 'Terrain'`, `1451e3ff8 'Underwater'`, `145059280 'Debug'`, `14507b7ac 'GUI'`,
`1451e4060 'Sky (after opaque)'`; the five shown as `&DAT_…` were just undefined strings (`ENGINE-ATMOSPHERE-IMPL.md` §4
had them as unnamed `LAB_…`/`DAT_…`).

15 pass ids are used: `1,2,3,4,5,6,7,8,9,0xa,0xb,0xd,0xe,0x10,0x12`; none uses `0`, `0xc`, `0xf`, `0x11`, `0x13`+.
`FUN_141c37c30` creates pass objects for `0..0xb,0xd,0xe,0x10,0x12` (`ENGINE-PRIORITY.md` §3/§4); line 14 `= 0xe`,
line 129 `= 0x12` (compute/SSAO), line 295 `CONCAT44(..,0x10)` (ocean). No record is orphaned.

Legend: ours = viewer status (`MISSING`/`PARTIAL`). # = continuous index 1..70 in render order. Callback `a → b` = thunk → body.

| # | pass | name | r | callback | name str | what it does | ours |
|---:|---|---|---:|---|---|---|---|
| 1 | 0xe veg | Dynamic vegetation generation | 2 | `0x14004ee00` (`RET 0x0`, `_guard_check_icall`; `disasm 14004ee00 14004ee20`) | `0x1451e3940` | submits nothing | MISSING |
| 2 | 0xb Z | Terrain (Z Pre-Pass) | 1 | `0x141c39320` → `0x141de4180` | `0x1451e3928` | if engine `+0x310` bit 15 clear: `FUN_141de4c10(p,2,6)`, `(p,0,5)`, `(p,1,5)`; group→renderer (0 models,1 terrain,2 props) INFERRED | MISSING |
| 3 | 0xb | Streets (Z Pre-Pass) | 3 | `0x141c39330` → `0x141dcb800(p,1)` | `0x1451e3978` | streets mode 1, 1592-byte body | MISSING |
| 4 | 0xb | Decals (Z Pre-Pass) | 4 | `0x141c39340` → `0x141ccdf00` | `0x1451e3960` | reads per-view flags `DAT_145202bb0[index]` | MISSING |
| 5 | 0xb | CutOut (Z Pre-Pass) | 0 | `0x141c39350` → `0x141ed5410` | `0x1451e39a8` | model mode `(flags>>1)&1` (alpha test) | MISSING |
| 6 | 0xb | Model (Z Pre-Pass) | 0 | `0x141c39360` → `0x141ed5e10` | `0x1451e3990` | model mode 5, gated `flags & 0x8000 == 0` | MISSING |
| 7 | 0xb | Props (Z Pre-Pass) | 2 | `0x141c39370` → `0x141f07ce0` | `0x1451e39e0` | props mode 2, then `FUN_141f08710` | MISSING |
| 8 | 0xd | SDSM Screen-Space Analysis | 24 | `0x141c39380` → `0x141dc1350` | `0x1451e39c0` | 2518 bytes; cascade analysis from depth | MISSING |
| 9 | 9 | Wave Particles | 10 | `0x141c39390` → `0x141edfa10(p,1)` | `0x1451e3a10` | particle layer 1 (layers 0..3) | MISSING |
| 10 | 0xa SSR | Model SSR (Z Pre-Pass) | 0 | `0x141c393a0` → `0x141ed6170` | `0x1451e39f8` | model mode 3 | MISSING |
| 11 | 0xa | Model SSR | 0 | `0x141c393b0` → `0x141ed5fd0` | `0x1451e3a38` | model mode 2 | MISSING |
| 12 | 0xa | Inland Water SSR | 9 | `0x141c393c0` → `0x141e42360` | `0x1451e3a20` | 3 inland sets, `FUN_141e42910(p,set,4)` | MISSING |
| 13 | 0x12 compute | Water FFT simulation | 8 | `0x141c393d0` → `0x141d1a1b0` | `0x1451e3ec0` | gated on `DAT_1462bc748+0x4658/+0x4660` | MISSING |
| 14 | 0x12 | Physical waves simulation | 8 | `0x141c393e0` → `0x141ec5540(DAT_1462bc748)` | `0x1451e3ea0` | needs buffers `+0xd0/+0xd8` | MISSING |
| 15 | 0x12 | **SSAO** | 7 | `0x141c393f0` → `0x141dc28d0` | `0x1451e3ee8` | 1805 bytes, compute; gated `PTR_1462bc5e8->unknown_0E8[0x3c]` | MISSING |
| 16 | 4..7 shadow | Terrain Shadow | 1 | `0x141c39400` | `0x1451e3ed8` | gated `DAT_1462bc5e8+0x119`; `FUN_141de4c10(p,6,4)`, `(p,5,3)` | PARTIAL |
| 17 | 4..7 | CutOut Shadow | 0 | `0x141c39450` → `0x141ed55c0` | `0x1451e3f00` | model mode 2 | MISSING |
| 18 | 4..7 | Cloth Shadow | 5 | `0x141c39460` → `0x141c826d0` | `0x1451e3ef0` | | MISSING |
| 19 | 4..7 | Physics Shadow | 18 | `0x141c39470` → `0x141ee2ea0` | `0x1451e3f20` | | MISSING |
| 20 | 4..7 | Ghost Shadows | 16 | `0x141c39480` | `0x1451e3f10` | gated `p+0x10`; `FUN_141e3b250(p,0xe)`, `(p,0x13)` from ghost table `DAT_1462bc6c0` | MISSING |
| 21 | 4..7 | Model Shadow | 0 | `0x141c394c0` → `0x141ed5290` | `0x1451e3f40` | §9.2 | MISSING |
| 22 | 4..7 | Props Shadow | 2 | `0x141c394d0` → `0x141f07920` | `0x1451e3f30` | §9.2 | PARTIAL |
| 23 | 8 refl | Model Reflection | 0 | `0x141c394e0` → `0x141ed5910` | `0x1451e3f60` | | MISSING |
| 24 | 8 | Prop Reflection | 2 | `0x141c394f0` → `0x141f07c40` | `0x1451e3f50` | | MISSING |
| 25 | 8 | Terrain Reflection | 1 | `0x141c39500` | `0x1451e3f90` | `FUN_141de4c10(p,3,7)`, `(p,4,8)` | MISSING |
| 26 | 8 | Cloth Reflection | 5 | `0x141c39530` → `0x141c82610` | `0x1451e3f78` | | MISSING |
| 27 | 8 | Particle Reflection | 10 | `0x141c39540` → `0x141edfa10(p,0)` | `0x1451e3fc0` | layer 0 | MISSING |
| 28 | 2 opaque/1 | **Terrain** | 1 | `0x141c39550` | `0x145075338` | `FUN_141de4c10(p,2,2)`, `(p,0,0)`, `(p,1,1)`; group identity INFERRED | PARTIAL |
| 29 | 2/2 | Decals before Streets | 4 | `0x141c39590` → `0x141ccdd80` | `0x1451e3fa8` | | MISSING |
| 30 | 2/3 | Streets | 3 | `0x141c395a0` → `0x141dcb800(p,2)` | `0x145102b40` | mode 2 | MISSING |
| 31 | 2/4 | Decals after Streets | 4 | `0x141c395b0` → `0x141ccde40` | `0x1451e3fe0` | | MISSING |
| 32 | 2/5 | **Debug** | 15 | `0x141c395c0` | `0x145059280` | `FUN_141ccc3e0(p,0)`, `FUN_141ccc760(p,0)` | MISSING |
| 33 | 2/6 | Models | 0 | `0x141c395e0` → `0x141ed5760` | `0x1451e3fd4` | | MISSING |
| 34 | 2/7 | Props | 2 | `0x141c395f0` → `0x141f07a90` | `0x1451f18ac` | | PARTIAL |
| 35 | 2/8 | Cloth | 5 | `0x141c39600` → `0x141c82490` | `0x1451e3814` | | MISSING |
| 36 | 2/9 | Distance Cluster | 25 | `0x141c39610` → `0x141cd48a0` | `0x1451e4008` | nearest to an LOD pass | MISSING |
| 37 | 2/10 | **Underwater** | 22 | `0x141c39620` → `0x141def770` | `0x1451e3ff8` | before sky and water | MISSING |
| 38 | 2/11 | Physics | 18 | `0x141c39630` → `0x141ee2f10` | `0x1451e4038` | | MISSING |
| 39 | 2/12 | Opaque Ghost Effects | 16 | `0x141c39640` | `0x1451e4020` | `FUN_141e3b250(p,0xd)`, `(p,2)` | MISSING |
| 40 | 2/13 | **Sky (after opaque)** | 11 | `0x141c39680` → `0x141dc2670` | `0x1451e4060` | bails if `FUN_141d894b0(DAT_1462bc6e8) == 4`; binds `DAT_1462bc710+8/+0x10` via `vtable+0x50` | PARTIAL |
| 41 | 2/14 | Transparent Models before Water | 0 | `0x141c39690` → `0x141ed5ab0` | `0x1451e4040` | mode 6 if `flags & 0x20` else 0 | MISSING |
| 42 | 2/15 | Early Particles | 10 | `0x141c396a0` → `0x141edfa10(p,2)` | `0x1451e40a0` | layer 2 | MISSING |
| 43 | 2/16 | Opaque Arrows (e.g. under-water) | 20 | `0x141c396b0` | `0x1451e4078` | `FUN_141ed1380`, `FUN_141ed0cd0(p)`, `FUN_141ed1000(p)` | MISSING |
| 44 | 2/17 | **Copy Default** | 12 | `0x141c396e0` → `0x141ee68f0` | `0x1451e40c8` | colour+depth copy read by water | MISSING |
| 45 | 0x10 ocean | Ocean water rendering | 8 | `0x141c396f0` → `0x141d1a460` | `0x1451e40b0` | 1449 bytes; bails on `== 4`; walks `DAT_1462bc748+0x4658`, `DAT_1462bc740+8`, `DAT_1462bc658+0x28` | PARTIAL |
| 46 | 3 transp/1 | Render Inland Waters | 9 | `0x141c39700` → `0x141e42270` | `0x1451e40f0` | | MISSING |
| 47 | 3/2 | Transparent Models | 0 | `0x141c39710` → `0x141ed5c60` | `0x1451e40d8` | | MISSING |
| 48 | 3/3 | Transparent Props | 2 | `0x141c39720` → `0x141f07b30` | `0x1451e4120` | | MISSING |
| 49 | 3/4 | Transparent Cloth | 5 | `0x141c39730` → `0x141c82550` | `0x1451e4108` | | MISSING |
| 50 | 3/5 | Transparent Physics | 18 | `0x141c39740` → `0x141ee2f80` | `0x1451e3be8` | | MISSING |
| 51 | 3/6 | Transparent Light Volumes | 14 | `0x141c39750` → `0x141e49170` | `0x1451e3bc8` | | MISSING |
| 52 | 3/7 | Bind ReadOnly Depth | 12 | `0x141c39760` → `0x141ee6af0` | `0x1451e3c18` | read-only DSV | MISSING |
| 53 | 3/8 | Render Water Effects | 8 | `0x141c39770` → `0x141d1ba30` | `0x1451e3c00` | at `DAT_1462bc5e0+0x70 == 1` | MISSING |
| 54 | 3/9 | Transparent Environment | 21 | `0x141c39780` → `0x141e32790` | `0x1451e3c50` | | MISSING |
| 55 | 3/10 | Particles After Transparent | 10 | `0x141c39790` → `0x141edfa10(p,3)` | `0x1451e3c30` | layer 3 | MISSING |
| 56 | 3/11 | Unbind ReadOnly Depth | 12 | `0x141c397a0` → `0x141d9ee30` | `0x1451e3c80` | | MISSING |
| 57 | 3/12 | Ghost Transparent | 16 | `0x141c397b0` → `0x141e3b140` | `0x1451e3c68` | | MISSING |
| 58 | 3/13 | Misc (Arrows etc.) | 20 | `0x141c397c0` → `0x141ecf6c0` | `0x1451e3cb0` | | MISSING |
| 59 | 3/14 | Transparent Debug | 15 | `0x141c397d0` | `0x1451e3c98` | group 1 + `FUN_141ccd200(p)` | MISSING |
| 60 | 3/15 | BorderLine | 19 | `0x141c39800` → `0x141c74a10` | `0x1451e3cd8` | lists `DAT_1462bc6d0+0x98..+0xa8`, `+0xb0..+0xb8` | MISSING |
| 61 | 3/16 | Undiscovered | 23 | `0x141c39810` → `0x141df23b0` | `0x1451e3cc8` | `CUndiscoveredManager` | MISSING |
| 62 | 3/17 | Light Lens-Flares | 14 | `0x141c39820` → `0x141e496a0` | `0x1451e3d08` | | MISSING |
| 63 | 3/18 | CloudLayer, Rain & Snow etc. | 21 | `0x141c39830` | `0x1451e3ce8` | gated `p+0x10`, `DAT_1462d7748+0x360`; `FUN_141e33860`, `FUN_141e33e60`, `FUN_141e34290`, `FUN_141e34820` | MISSING |
| 64 | 1 post/1 | Post Effects | 12 | `0x141c39880` → `0x141ee6030` | `0x1451e3d28` | 1634 bytes, `default.pfx` sequence | PARTIAL |
| 65 | 1/2 | Phoenix | 17 | `0x141c39890` → `0x141ee0ae0` | `0x14504e730` | `CPhoenixRenderer`, 2809 bytes | MISSING |
| 66 | 1/3 | **GUI** | 13 | `0x141c398a0` → `0x141e3d590` | `0x14507b7ac` | | MISSING |
| 67 | 1/4 | ImGui | 13 | `0x14004ee00` (`RET 0x0`) | `0x1451e3d1c` | nothing | MISSING |
| 68 | 1/5 | Post-GUI Post Effects | 12 | `0x141c398b0` → `0x141ee66a0` | `0x1451e3d58` | | MISSING |
| 69 | 1/6 | Copy Depth After Transparent | 24 | `0x141c398c0` → `0x141dc1d30` | `0x1451e3d38` | `shadow.fx:CopyDepthAfterTransparent`; gated `DAT_1462bc718+0x204 == 4` | MISSING |
| 70 | 1/7 | Copy SSR Source Targets | 14 | `0x141c398d0` → `0x141e4aa90(*(DAT_1462bc798+0x70))` | `0x1451e3d98` | `posteffect_ssr.fx` | MISSING |

Totals: 0xe 1/1, 0xb 6/6, 0xd 1/1, 9 1/1, 0xa 3/3, 0x12 3/3, 4..7 7/28, 8 5/5, 2 17/17 (sky = 13), 0x10 1/1, 3 18/18,
1 7/7 → **70 sites / 91 records**. `ENGINE-ARCHITECTURE.md`'s "opaque ─ 21 / transparent ─ 19" is wrong (17/18), §C.

Renderer index map (INFERRED from names; 6 corroborated by engine class names; slot 6 unused): 0 Models, 1 Terrain,
2 Props, 3 Streets, 4 Decals, 5 Cloth (`rd3d::CClothRenderer`), 6 —, 7 SSAO, 8 Water/Ocean (`water_ocean.fx`), 9 Inland
water, 10 Particles (`rd3d::CParticleRenderer`), 11 Sky (`sky.fx`), 12 Framebuffer copy/post, 13 GUI, 14 Light
volumes/flares, 15 Debug, 16 Ghost (`rd3d::CGhostObject`), 17 Phoenix (`rd3d::CPhoenixRenderer`), 18 Physics,
19 Border lines, 20 Misc (`rd3d::CMiscRenderer`), 21 Environment/weather, 22 Underwater, 23 Undiscovered
(`rd3d::CUndiscoveredManager`), 24 SDSM/depth copy, 25 Distance cluster. Method-body detail per renderer: §8.

Execution order: `0xe → 0xb → 0xd → 9 → 0xa → 0x12 → 4,5,6,7 → 8 → 2 → 0x10 → 3 → 1`; `FUN_141c37c30` builds the
serial id vector `0, 14, 11, 13, 9, 10, 18, 4, 5, 6, 7, 8, 2, 16, 3, 1` (`ENGINE-PRIORITY.md` §4) → registration order ==
render order. Parallel mode (`ENGINE-PRIORITY.md` §3): `ctx[0]` main 10, 8, 9, 1; `ctx[2]` 2; `ctx[3]` 14, 18, 16, 3;
`ctx[4]` 13, 11; `ctx[5]` 4..7. Cross-context GPU ordering **UNKNOWN** (O-10); see also §4.4 (job threads).

Viewer state 2026-11-08 (`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs`, one command list, 2048² shadow map, no
prepass): `DrawShadowPass` `6573` ↔ #16/#22 PARTIAL; terrain `6748-6756` ↔ #28; `DrawProps` `6768` ↔ #34;
`DrawFailureMarkers` `6774` viewer-only; `DrawSky` `6780` ↔ #40 (`sky.fx` port with `cbScattering`, sparse cloud + night
sky boxes; dense cloud box has no shipped texture); water quad `6795-6820` ↔ #45; `DrawPostEffects` `6828` ↔ #64 (six-draw
bloom + tone map, dither, gamma, LUT); `DrawTextOverlay` `6833` viewer-only. **0/70 full, 7 partial (#16, #22, #28, #34,
#40, #45, #64), 63 missing.** (Line numbers are of that date and have moved.)

Corrections made by the inventory: `ENGINE-PRIORITY.md:99` record layout confirmed (`arg` = renderer `vtable+0x80` pass
object); `ENGINE-PRIORITY.md:93` pass-list count — record vectors at `+0x318`, pass-object vector bounding `passId` at
`+0x348..+0x350`.

Roadmap (inventory §7, as of 2026-11-08): (1) Z pre-pass #2-#7 first — callbacks above, modes 6/5/5 vs opaque 2/0/1,
shader side `terrain.fxh` `TerrainNormalsDepth`/`TerrainNormalsDepthDetailed` (`RTT_NORMALS`, `ENGINE-RENDERER.md:215`);
(2) shadow #16-#22 (`ENGINE-SHADOWS.md`, `ENGINE-SHADOW-PASS.md`, `cLastFrameBlend`; viewer `Dx12Viewer.cs:6573`) →
`ANNO1800-15-SHADOWS.md`; (3) reflections #23-#27 (renderers 0,2,1,5,10; feeds `cReflectionColorMap`/`cReflectionDepthMap`
in `constants_water.fxh`); (4) SSAO #15 (`DISABLE_SSAO_SAMPLING`, `cSunAO`, `ENGINE-PROP-SHADING.md:836`,
`ENGINE-SHADOWS.md:485`, `data/shaders/fx/ambient_ssao.fx`, `FORMAT-INVENTORY.md:46`; needs a compute queue); (5) water
#13/#14/#45/#46/#53 → `water/ANNO1800-WATER.md`; (6) copies #44/#69; (7) transparent #46-#63 with the #52/#56 read-only depth
bracket; (8) post #64/#68 (`Dx12Viewer.cs:1124-1133` six draws; missing AA, DOF, god rays, motion blur, vignette, colorize,
CAS, SSR) → `ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`; (9) SDSM #8. **Not passes:** LOD/culling (inside the scene walk
`FUN_141de4c10` over `DAT_1462bc670 + group*0x10`, `FUN_141de4da0` per node; none of the 70 names contains LOD/cull);
terrain bake/splat (`ENGINE-TERRAIN-SURFACE.md`, `TERRAIN-BAKE.md` → `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`).


### 5.E1 Evidence — pass objects, pass 0 / 16 (source `anno1800/archive/testings/AGENT-PASS0.md`)

| topic | fact / evidence | label |
|---|---|---|
| 0.1 The pass-object class layout (9 virtual slots + COL) | A pass object is `malloc(0xf8)` (`FUN_1443d5968(0xf8)`), base ctor `FUN_141dace10` | INFERRED |
|  | (0x141dace10, installs vtable `0x1451fb4d8`), then the derived vtable is written over it. | INFERRED |
|  | +0x00 · 0x141dabbd0 · deleting dtor (`free(this,0xf8)` if flag&1) · body 0x141dabbd0..0x141dabc31 | INFERRED |
|  | +0x08 · 0x141dab710 · `Init(id, managerIndex)` · 0x141c3fdb8 (`Init(0,0)`), 0x141c41bXX in factory | INFERRED |
|  | +0x10 · 0x141dab5a0 · Release (`+0x60` object) · body 0x141dab5a0..0x141dab5c9 | INFERRED |
|  | +0x18 · 0x141dabc40 · Activate (`+0xd = 1`, ctx `+0x18 \|= 1`) · EndFrame 0x141c412f0 calls `[pass+0x18]` | INFERRED |
|  | +0x28 · 0x141dab7f0 · **Execute**, returns bool · 0x141c423d0 (`[*pass+0x28]`), 0x141c3fe26, 0x141c42159 | INFERRED |
|  | +0x30 · 0x141dab810 · EndPass (flush `+0xa0` list, `+0x10 = 0`) · 0x141c423d0 (`[*pass+0x30]`) | INFERRED |
|  | +0x38 · 0x141dad040 · Prepare (bind 4 contexts) · 0x141c420c2 (`[RDI+0x38]`) | INFERRED |
|  | The 8-byte word at `vtable+0x48` is not a slot: it is the RTTI complete-object-locator of the | INFERRED |
|  | *next* vtable (`0x1451fb598 -> 0x145670030` for the pass-0 vtable, whose next vtable starts at | INFERRED |
|  | `0x1451fb5a0` = pass id 3). So each of these 0xf8-byte pass classes owns exactly 0x50 bytes of | INFERRED |
|  | (`?Bytes@WriteBytesCount@AK@@…`, `?Detach@…`, `?GetTimeStamp@Monitor@AK@@…`, …) and the body is | INFERRED |
| 0.2 `+0x08` = pass id, `+0x0c` = **manager index**, `+0x0d` = active flag | (0x141c3f7b0) later assigns the shader `data/shaders/fx/generate_mips.fx` into `+0xf0+8` for every | INFERRED |
| 1.2 Construction | (0x141c3fd5x..0x141c3fd83). | INFERRED |
| 1.3 Execute = vtable+0x28 = 0x141dab7f0 | `141dab7f0:  return FUN_141dacfc0(this) != 0;      (body 0x141dab7f0..0x141dab802)` | INFERRED |
|  | `FUN_141dacfc0` (0x141dacfc0..0x141dad030) — the base-class ExecuteCommon, and for pass 0 the whole | INFERRED |
|  | 1. `*(u64*)(this+0x10) = (*DAT_144ec9458)()`  — an indirect call through a global function pointer | INFERRED |
|  | 2. `FUN_141db83c0(this+0x68)` — **submits the pass's own command list** at `+0x68`. | INFERRED |
|  | obtained in Init from `DAT_1462d7748->vtable[+0x48]`. | INFERRED |
| 1.4 When it runs | Once at creation, immediately after Init: `141c3fe02..141c3fe26` sets | INFERRED |
|  | (0x141c3fe1a) and then `CALL [pass0+0x28]` (0x141c3fe26). | INFERRED |
|  | after all other passes, `141c4211b` binds `TLS+0x1560 = engine+0x330[0]` (ctx0), `141c42137..3f` | INFERRED |
|  | binds the pass-0 context, `141c4214d` calls `[ctx+0x248](ctx, 0)`, `141c42159` calls | INFERRED |
| 1.5 What it does **not** do | Its Activate (+0x18, 0x141dabc40) does not iterate anything: it reads `DAT_1462d7748+0x348/+0x350`, | INFERRED |
|  | takes **element 0 only**, bails if `id == 0x13`, sets `pass0->+0xd = 1` (0x141dabc6e) and sets | INFERRED |
|  | bit 0 of `+0x18` on each of the pass's 4 context pointers `+0x18..+0x30` (0x141dabc88). | INFERRED |
|  | (`vtable[+0x40]` = 0x140068c00 = `return 0`), owning the fallback command list at `+0x68`, and it | INFERRED |
| 2.1 The only write | found exactly **one** hit: 0x141c40efb. Nothing clears it in the scanned encodings. | INFERRED |
| 2.2 What must happen before it is set | all 40 managers at `engine+0xf0` (`engine+0xf0 .. engine+0x230`): `(*(*mgr + 0x28))()` | INFERRED |
| 2.3 What it enables | `CRenderEngine::EndFrame` (0x141c412f0): | INFERRED |
| 3. Full membership of `vector<int>` at `+0x360` | `+0x360/+0x368/+0x370` = begin/end/capacity of a `vector<int>` of **pass ids that have a pass object**. | INFERRED |
|  | 1 · 0 · 0x1451fb550 · 0 · 0x141c3fdcd/0x141c3fdcf · `Create` 0x141c3f7b0 (inline) | INFERRED |
|  | 2 · 14 (0xe) · 0x1451fb6e0 · 0xe (14) · 0x141c37c65 (vtable LEA 0x141c37ca0) · `FUN_141c37c30` | INFERRED |
|  | 3 · 11 (0xb) · 0x1451fb730 · 0x25 (37) · 0x141c37d10 (LEA 0x141c37d4b) · `FUN_141c37c30` | INFERRED |
|  | 4 · 13 (0xd) · 0x1451fbd18 · 0x14 (20) · 0x141c37dbb (LEA 0x141c37df8) · `FUN_141c37c30` | INFERRED |
|  | 5 · 9 · 0x1451fbaa8 · 0x1b (27) · 0x141c37e68 (LEA 0x141c37ea8) · `FUN_141c37c30` | INFERRED |
|  | 6 · 10 · 0x1451fbcc8 · 8 · 0x141c37f18 (LEA 0x141c37f58) · `FUN_141c37c30` | INFERRED |
|  | 7 · 18 (0x12) · 0x1451fb780 · 0x25 (37) · 0x141c37fc8 (LEA 0x141c38008) · `FUN_141c37c30` | INFERRED |
|  | 8 · 4 · 0x141dad220-ctor (0x168) · 0x14 (20) · 0x141c3807b · `FUN_141c37c30` | INFERRED |
|  | 9 · 5 · 0x141dad220-ctor (0x168) · 0x14 (20) · 0x141c38122 · `FUN_141c37c30` | INFERRED |
|  | 10 · 6 · 0x141dad220-ctor (0x168) · 0x14 (20) · 0x141c381c7 · `FUN_141c37c30` | INFERRED |
|  | 11 · 7 · 0x141dad220-ctor (0x168) · 0x14 (20) · 0x141c38272 · `FUN_141c37c30` | INFERRED |
|  | 12 · 8 · 0x1451fb690 (0x4f8) · 0x1b (27) · 0x141c38317 (LEA 0x141c3835c) · `FUN_141c37c30` | INFERRED |
|  | 13 · 2 · 0x1451fb5f0 · 0x25 (37) · 0x141c3840a (LEA 0x141c38448) · `FUN_141c37c30` | INFERRED |
|  | 14 · 16 (0x10) · 0x1451fbc28 · 0x1b (27) · 0x141c384b8 (LEA 0x141c384f8) · `FUN_141c37c30` | INFERRED |
|  | 15 · 3 · 0x1451fb5a0 · 0x25 (37) · 0x141c3854d · `FUN_141c41ad0(engine,3,0x25)` | INFERRED |
|  | 16 · 1 · 0x1451fb640 · 0x25 (37) · 0x141c3855d · `FUN_141c41ad0(engine,1,0x25)` | INFERRED |
|  | (0x141c41b4f), `Init(id, mgrIdx)`, `+0x348[id] = obj`, push id. Its switch contains **all** ids | INFERRED |
| 4. Passes 12 (0xc), 15 (0xf), 17 (0x11) | → `+0x348[12]`, `+0x348[15]`, `+0x348[17]` stay NULL, and they never enter `+0x360`. | INFERRED |
| 5. Pass 16 (0x10) | Created at 0x141c384f8 (vtable LEA 0x141c384f8 / block starting 0x141c38495), `Init(0x10, 0x1b)` — | INFERRED |
|  | `+0x08 0x1451fbc30 -> 141dab710   Init` | INFERRED |
|  | `+0x10 0x1451fbc38 -> 141dab5a0   Release` | INFERRED |
|  | `+0x18 0x1451fbc40 -> 141dae2b0   Activate` | INFERRED |
|  | `+0x20 0x1451fbc48 -> 14004ee00   empty stub` | INFERRED |
|  | `+0x28 0x1451fbc50 -> 141dabae0   Execute` | INFERRED |
|  | `+0x30 0x1451fbc58 -> 141dab980   EndPass` | INFERRED |
|  | `+0x38 0x1451fbc60 -> 141dad040   Prepare (shared)` | INFERRED |
|  | `+0x40 0x1451fbc68 -> 1407d3700   context index = 0x11 (17)` | INFERRED |
|  | `+0x48 0x1451fbc70 -> 145670558   (COL, not a slot)` | INFERRED |
| 5.1 Execute 0x141dabae0 | state) and then a **submit/bind of the display render target** `*(DAT_1462bc780+0x48)` with flags 0. | INFERRED |
|  | run the `[ctx+0x78]` per-layer loop (flags&1) and `[ctx+0x80]` (flags&6). It returns 1 on success, | INFERRED |
| 5.2 Activate 0x141dae2b0 | `141dae2cc: JMP 0x141c41f20                     // "ActivatePass(engine, id)" helper` | INFERRED |
| 5.3 Records — the premise in the task is wrong | `vector<vector<record>> +0x318` to `passId+1` entries, gets | INFERRED |
|  | `record != 0`, appends `{u8 rendererIndex, callback, record, name}` (stride 0x20) to `+0x318[passId]`. | INFERRED |
|  | `FUN_141c423d0` later iterates exactly that layout (0x141c423d0: `+0x230[record->byte0]`, | INFERRED |
|  | `(*(record+8))(record+0x10)`). | INFERRED |
| 6. Corrections to earlier anchors | (0x141c38f9f..0x141c38fbb). | INFERRED |
| 7. UNKNOWN | `vtable[+0xa0](ctx)` per context in Prepare, and `vtable[+0xb0](…, toBackbuffer)` at the end of | INFERRED |
|  | **Semantics of the device vtable calls** used by `FUN_141db83c0` (`+0x178/+0x180/+0x188/+0x190/+0x210`) | INFERRED |

### 5.E2 Evidence — pass inventory (70 / 91) (source `anno1800/engine/ENGINE-PASS-INVENTORY.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | The engine's complete render-pass registration **function** `CRenderEngine::RegisterPasses` at | INFERRED |
| 1. What `0x141c389b0` actually is | So "70 entries" = **70 registration sites**. One of them sits in a `do/while` loop that runs **4 | INFERRED |
| 1.2 The name strings are single-byte ASCII, not UTF-16 — PROVEN | An ASCII scan of `.rdata` finds all 70; a UTF-16 scan finds none. `passinv3.py` read all 70 pointers | tooling |
| 2.6 Pass `0x12` (18) — Compute — 3 records | **New:** entry 15 is the string `"SSAO"` — the pass had been listed as "unnamed" in | INFERRED |
| 2.11 Pass `3` — Transparent — 18 records | 63 · 18 · CloudLayer, Rain & Snow etc. · 21 · `0x141c39830` · `0x1451e3ce8` · Gated on `p+0x10` and `DAT_1462d7748+0x360`; `FUN_141e33860`, `FUN_141e33e60(p)`, `FUN_141e34290(p)`, `FUN_141e34820(p)` = cloud layer, rain, snow. · MISSING | INFERRED |
| 5. What our viewer implements today | terrain draw (chunked, frustum-culled) · `6748-6756` · pass 2 #1 `"Terrain"` · PARTIAL — terrain only; the engine's record also issues the props and models scene-group draws | INFERRED |
|  | `DrawFailureMarkers` · `6774` · pass 2 #5 `"Debug"` / #16 `"Opaque Arrows"` · viewer-only diagnostic, not an engine pass | INFERRED |
| 6. Corrections this inventory makes to existing docs | `ENGINE-PRIORITY.md:93` · pass-list count from `engine+0x318..+0x320` · the *record* vectors are at `+0x318`; the *pass object* vector that bounds `passId` is at `+0x348..+0x350` (`0x141c3d9f0`) | INFERRED |

## 6. Pass state binder, IORecord, render states, PSO (digest; detail §6.E1 PASSBIND)

`IORecord` = 0x40 bytes: `a` binding kind ∈ {0,2,3,4}, `b` EFormat view index ∈ {4,5,8,0x15,0x16}, `c` lifetime/role ∈ {0,1,2,4,6}. Binder
family `0x141cdd150` open / `0x141cdd200` close / `0x141cdd240` bind element / `0x141cdd310` unbind; rebind cache `pass+0x30d8/+0x30e0/+0x30e4`;
render-state enums `DAT_1451f39a0`, defaults `0x145f248a0..0x145f24924`; PSO desc is a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC`
(`CreateGraphicsPipelineStateObject 0x141d4ba70`, PSO cache `0x141d51900`, `SetupRenderTargetFormats 0x141d4c010`, `BuildInputLayout
0x141d4d050`); IO bind loop `0x141edfa10`, one record `0x141ee0090`. The binder issues no barriers (§C-20). INFERRED (dossier 2026-11-03).


### 6.E1 Evidence — pass state binder, IORecord, PSO (source `anno1800/reference/testings/RD3D-PASSBIND.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Scope: the **pass state binder** family (`0x141cdd150/200/240/310`), the pass state-tracking fields | INFERRED |
| 0. Executive summary — three corrections to earlier dossiers | `IORecord` `+0x10/+0x14/+0x18` = `a`/`b`/`c` · **CORRECT** · `DefineRenderPassIO` writes `param_4/5/6` to `+0x10/+0x14/+0x18`; call sites pass `a,b,c` as args 4,5,6. §5 | INFERRED |
| 1. Function table | `0x141d4d050` · `BuildInputLayout` · `D3D12_INPUT_ELEMENT_DESC[]` | INFERRED |
|  | `0x141d51900` · PSO **cache** `GetOrCreate` · hashes the desc, `std::map` lookup, creates on miss | INFERRED |
| 2. `IORecord` — exact layout (0x40 bytes) | `+0x00` · `int` · `spec[0]` — target/usage spec word 0 | INFERRED |
|  | `+0x04` · `int` · `spec[1]` | INFERRED |
|  | `+0x08` · `int` · `spec[2]` | INFERRED |
|  | `+0x0c` · `int` · `spec[3]` | INFERRED |
|  | `+0x30` · `u32` · `__LINE__` | INFERRED |
|  | Records live in a `std::vector<IORecord>` at `passObject+0xd8 … +0xe0` (`+0xe8` = capacity). | INFERRED |
|  | **`+0x10` is overwritten at bind time.** `0x141ee0090` reads `*(u64*)(record+0x10)` and treats it as a | INFERRED |
|  | resolved resource object (`if (*(char*)(res+0x19) == 0) return;` then `res+8` / `res+0x10`). So `a` is a | INFERRED |
| 3.1 `a` — binding kind, `a ∈ {0, 2, 3, 4}` | `(2,4,2)`, `(0,0x15,2)` and `(0,0x15,0)`. So `a` is a *per-declaration* binding mode, not a property of | INFERRED |
| `0x141cdd150` — open the IO set for `(resource, state)` | `res+0x58/+0x60` is an array of **IO-set objects indexed by `state`** — i.e. one descriptor set per | INFERRED |
| What this family is *not* | three virtual dispatches (`set+0x18`, `elem+0x28`, `elem+0x30`), | INFERRED |
|  | writes to `ctx+0x128`, `ctx+0x130`, `ctx+0x168`. | INFERRED |
| 5. State-tracking fields `pass+0x30d8 / +0x30e0 / +0x30e4` | `pass+0x30e0` · `int` · current **abstract state** selector (`0…3`) · `-1` | INFERRED |
|  | `pass+0x30e4` · `u32` · current **subresource** selector (`0…3`) · `-1` | INFERRED |
| The rebind cache | `*(u64*)(pass + 0x30e0) = 0xffffffffffffffff;          // both +0x30e0 and +0x30e4 = -1` | INFERRED |
| Where `state` and `sub` come from | `state` (`iVar12`) is computed from `IORecord` `spec` bits: | INFERRED |
|  | `sub` (`uVar18`) is a 2-bit selector combining the IO-list index (`param_2`, 0…3) with `spec[3]` bits 8 | INFERRED |
| 6.1 State keys (1 … 0x21 are consumed by `SetupRenderState`) | `0x01` · `ZEnable` · `DepthStencilState.DepthEnable` · `+0x1f0` | INFERRED |
|  | `0x02` · `ZFunc` · `DepthStencilState.DepthFunc` · `+0x1f8` | INFERRED |
|  | `0x03` · `ZWriteEnable` · `DepthStencilState.DepthWriteMask` (`==1` → `ALL`) · `+0x1f4` | INFERRED |
|  | `0x04` · `FillMode` · `RasterizerState.FillMode` · `+0x1c4` | INFERRED |
|  | `0x05` · `CullMode` · `RasterizerState.CullMode` · `+0x1c8` | INFERRED |
|  | `0x06` · `AlphaBlendEnable` · `BlendState.RenderTarget[i].BlendEnable` · `+0x80+i*0x28` | INFERRED |
|  | `0x07` · `IndependentBlendEnable` · `BlendState.IndependentBlendEnable` · `+0x7c` | INFERRED |
|  | `0x08` · `AlphaToCoverageEnable` · `BlendState.AlphaToCoverageEnable` · `+0x78` | INFERRED |
|  | `0x09` · `SrcBlend` · `RenderTarget[i].SrcBlend` · `+0x88+i*0x28` | INFERRED |
|  | `0x0a` · `DstBlend` · `RenderTarget[i].DestBlend` · `+0x8c+i*0x28` | INFERRED |
|  | `0x0b` · `BlendOp` · `RenderTarget[i].BlendOp` · `+0x90+i*0x28` | INFERRED |
|  | `0x0c` · `SrcBlendAlpha` · `RenderTarget[i].SrcBlendAlpha` · `+0x94+i*0x28` | INFERRED |
|  | `0x0d` · `DstBlendAlpha` · `RenderTarget[i].DestBlendAlpha` · `+0x98+i*0x28` | INFERRED |
|  | `0x0e` · `BlendOpAlpha` · `RenderTarget[i].BlendOpAlpha` · `+0x9c+i*0x28` | INFERRED |
|  | `0x0f` · `StencilEnable` · `DepthStencilState.StencilEnable` · `+0x1fc` | INFERRED |
|  | `0x10` · `TwoSidedStencilMode` · **not consumed** (both faces always written) · — | INFERRED |
|  | `0x11` · `StencilFail` · `FrontFace.StencilFailOp` · `+0x204` | INFERRED |
|  | `0x12` · `StencilZFail` · `FrontFace.StencilDepthFailOp` · `+0x208` | INFERRED |
|  | `0x13` · `StencilPass` · `FrontFace.StencilPassOp` · `+0x20c` | INFERRED |
|  | `0x14` · `StencilFunc` · `FrontFace.StencilFunc` · `+0x210` | INFERRED |
|  | `0x15` · `StencilRef` · **not consumed** (not PSO state) · — | INFERRED |
|  | `0x16` · `StencilMask` · `DepthStencilState.StencilReadMask` (byte, raw) · `+0x200` | INFERRED |
|  | `0x17` · `StencilWriteMask` · `DepthStencilState.StencilWriteMask` (byte, raw) · `+0x201` | INFERRED |
|  | `0x18` · `CCWStencilFail` · `BackFace.StencilFailOp` · `+0x214` | INFERRED |
|  | `0x19` · `CCWStencilZFail` · `BackFace.StencilDepthFailOp` · `+0x218` | INFERRED |
|  | `0x1a` · `CCWStencilPass` · `BackFace.StencilPassOp` · `+0x21c` | INFERRED |
|  | `0x1b` · `CCWStencilFunc` · `BackFace.StencilFunc` · `+0x220` | INFERRED |
|  | `0x1c` · `MultiSampleAntiAlias` · `RasterizerState.MultisampleEnable` · `+0x1e0` | INFERRED |
|  | `0x1d` · `MultiSampleMask` · **not consumed** (`SampleMask` stays `0xffffffff`) · — | INFERRED |
|  | `0x1e` · `ScissorTestEnable` · **not consumed** (scissor is not PSO state) · — | INFERRED |
|  | `0x1f` · `SlopeScaledDepthBias` · `RasterizerState.SlopeScaledDepthBias` (float, raw) · `+0x1d8` | INFERRED |
|  | `0x20` · `DepthBias` · `RasterizerState.DepthBias` (int, raw) · `+0x1d0` | INFERRED |
|  | `0x21` · `ColorWriteEnable` · `RenderTarget[i].RenderTargetWriteMask` (byte, raw) · `+0xa4+i*0x28` | INFERRED |
|  | `0x24` `0x25` `0x26` · `AddressU` `AddressV` `AddressW` · sampler state · — | INFERRED |
|  | `0x27` · `MaxAnisotropy` · sampler state · — | INFERRED |
|  | `0x28` · `ComparisonFunc` · sampler state · — | INFERRED |
|  | `0x29` · `MipLODBias` · sampler state · — | INFERRED |
|  | `0x2a` `0x2b` · `MinLOD` `MaxLOD` · sampler state · — | INFERRED |
|  | `0x2c` · `BorderColor` · sampler state · — | INFERRED |
| 6.2 Value enums (index → name → D3D12 value) | idx · name · D3D12 · `D3D12_COMPARISON_FUNC` | INFERRED |
|  | idx · name · D3D12 · `D3D12_BLEND_OP` | INFERRED |
|  | 21 · `DST_ALPHA` · 7 · `DEST_ALPHA` | INFERRED |
|  | 22 · `INV_DST_ALPHA` · 8 · `INV_DEST_ALPHA` | INFERRED |
|  | 23 · `DST_COLOR` · 9 · `DEST_COLOR` | INFERRED |
|  | 24 · `INV_DST_COLOR` · 10 · `INV_DEST_COLOR` | INFERRED |
|  | (`BLEND_FACTOR` / `INV_BLEND_FACTOR` are **absent** from the engine enum.) | INFERRED |
|  | **Stencil op** (`StencilFail/ZFail/Pass`, `CCWStencilFail/ZFail/Pass`) | INFERRED |
|  | idx · name · D3D12 · `D3D12_STENCIL_OP` | INFERRED |
|  | (`INCR_SAT` / `DECR_SAT` are **absent**.) | INFERRED |
|  | idx · name · D3D12 · `D3D12_FILL_MODE` | INFERRED |
|  | **Texture address** (`Address`, `AddressU/V/W`) | INFERRED |
|  | idx · name · D3D12 · `D3D12_TEXTURE_ADDRESS_MODE` | INFERRED |
|  | idx · name · D3D12 · `D3D12_FILTER` | INFERRED |
|  | 44 · `POINT` · 0 · `MIN_MAG_MIP_POINT` | INFERRED |
|  | 45 · `LINEAR` · 21 (`0x15`) · `MIN_MAG_MIP_LINEAR` | INFERRED |
|  | 0 · `TRANSPARENT_BLACK` | INFERRED |
|  | 1 · `OPAQUE_BLACK` | INFERRED |
|  | 2 · `OPAQUE_WHITE` | INFERRED |
| 6.3 Engine defaults (`DAT_145f248a0 … 0x145f24924`) | `StencilFail/ZFail/Pass`, `CCW*` · `KEEP` · `KEEP` | INFERRED |
| 7. The PSO descriptor is a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC` | copies **0x290 bytes** of it into a local `auStack_2b8[82]` (82 × 8 = 0x290). Every field offset matches | INFERRED |
|  | `+0x000` · `ID3D12RootSignature* pRootSignature` · caller (`lVar7+0x50`) | INFERRED |
|  | `+0x008` · `D3D12_SHADER_BYTECODE VS` · caller (`pass+0x2f8`) | INFERRED |
|  | `+0x018` · `D3D12_SHADER_BYTECODE PS` · caller (`pass+0x300`) | INFERRED |
|  | `+0x028` · `D3D12_SHADER_BYTECODE DS` · caller (`pass+0x308`) | INFERRED |
|  | `+0x038` · `D3D12_SHADER_BYTECODE HS` · caller (`pass+0x310`) | INFERRED |
|  | `+0x048` · `D3D12_SHADER_BYTECODE GS` · caller (`pass+0x318`) | INFERRED |
|  | `+0x058` · `D3D12_STREAM_OUTPUT_DESC` · zeroed | INFERRED |
|  | `+0x078` · `D3D12_BLEND_DESC` (0x148 bytes) · `SetupRenderState` keys `0x06…0x0e`, `0x21` | INFERRED |
|  | `+0x1c4` · `D3D12_RASTERIZER_DESC` (0x2c bytes) · `SetupRenderState` keys `0x04 0x05 0x1c 0x1f 0x20` | INFERRED |
|  | `+0x1f0` · `D3D12_DEPTH_STENCIL_DESC` (0x34 bytes) · `SetupRenderState` keys `0x01 0x02 0x03 0x0f 0x11…0x1b` | INFERRED |
|  | `+0x228` · `D3D12_INPUT_LAYOUT_DESC` · `BuildInputLayout` `0x141d4d050` | INFERRED |
|  | `+0x268` · `D3D12_SAMPLE_DESC` (`Count`, `Quality`) · `SetupRenderTargetFormats` | INFERRED |
|  | `+0x288` · `D3D12_PIPELINE_STATE_FLAGS` · zeroed | INFERRED |
|  | `RenderTarget[8]` at `+8` with stride **0x28** — and `0x78 + 0x148 = 0x1c0`, exactly where the code | INFERRED |
|  | `FillMode`(0) `CullMode`(4) `FrontCounterClockwise`(8) `DepthBias`(0xc) `DepthBiasClamp`(0x10) | INFERRED |
|  | `SlopeScaledDepthBias`(0x14) `DepthClipEnable`(0x18) `MultisampleEnable`(0x1c) | INFERRED |
|  | `AntialiasedLineEnable`(0x20) — the code writes `0` to `+0x1cc` (FrontCCW), `1` to `+0x1dc` | INFERRED |
|  | `FrontFace`/`BackFace` `D3D12_DEPTH_STENCILOP_DESC` pairs at `+0x14` and `+0x24`. | INFERRED |
| `CreateGraphicsPipelineStateObject` `0x141d4ba70` | `"rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject"`, line `0x180`. | INFERRED |
| PSO cache `0x141d51900` | 3. `std::map` (red-black tree, colour byte at node `+0x19`) lookup at `manager+0x18`, | INFERRED |
|  | 4. on hit: `node[10]++` (refcount) and return, | INFERRED |
|  | 5. on miss: `new(0x58)` node, store key, copy the root-signature/name strings, and either | INFERRED |
|  | `manager+0x28` list. | INFERRED |
| `SetupRenderTargetFormats` `0x141d4c010` — RT and depth format selection | `targetSpec[0]` selects the mode: | INFERRED |
|  | `2` · **explicit list** · `targetSpec[1…8]` are `EFormat` indices (0 = unused), packed left · `targetSpec[9]` | INFERRED |
|  | `1` · **named render-target object** · `targetSpec[1]` indexes `DAT_1462bc750 + 0x2a0`; each sub-target's `+0x38` format is collected (up to 8) · object's `+0x3c` | INFERRED |
|  | Every `EFormat` index is translated through `(&DAT_1451f5920)[idx]` (`EFormat → DXGI_FORMAT`). | INFERRED |
|  | compares each `RTVFormats[i]`/`DSVFormat` against the formats actually bound on the command list, | INFERRED |
| `BuildInputLayout` `0x141d4d050` | Builds a `std::vector<D3D12_INPUT_ELEMENT_DESC>` (0x20 bytes per element) from | INFERRED |
|  | `SemanticName` · `(&PTR_s_SV_POSITION_1451fd4a0)[attr[-2]]` — semantic-name string table (`"SV_POSITION"`, …) | INFERRED |
|  | `SemanticIndex` · `attr[4]` | INFERRED |
|  | `Format` · `(&DAT_1451f4f30)[attr[-1]]` — `EFormat → DXGI_FORMAT` (19 entries) | INFERRED |
|  | `InputSlot` · `attr[5]` | INFERRED |
|  | `AlignedByteOffset` · `attr[1]` | INFERRED |
|  | `InputSlotClass` · `(&DAT_1451f4038)[attr[-3]]` — per-instance flag source | INFERRED |
|  | `InstanceDataStepRate` · `(attr[-3] != 0)` | INFERRED |
| 8. Barrier discipline — the answer | effect is `elem->vtable[0x28](…)`. This directly refutes the earlier claim that | INFERRED |
|  | `resource->vtable[0x50]` on the source and destination resources, then `device->vtable[0xb0]`. | INFERRED |
|  | `(texture, state, subresource)`. It is not a barrier tracker and carries no `D3D12_RESOURCE_STATES`. | INFERRED |
| `0x141c389b0` — `RegisterPasses` | e.g. `"Terrain (Z Pre-Pass)"` (`0xb,1`), `"SDSM Screen-Space Analysis"` (`0xd,0x18`), | INFERRED |
|  | `"Water FFT simulation"` (`0x12,8`), `"Model SSR"` (`0xa,0`), `"Copy Default"`, `"Bind ReadOnly Depth"`, | INFERRED |
|  | `"Unbind ReadOnly Depth"`, `"Copy Depth After Transparent"`, `"Copy SSR Source Targets"`, `"ImGui"`, | INFERRED |
| `0x141ce2c30` — state/sampler name table builder | Registers 44 state-key names into `this+0xa0` (`"ZEnable"` = 1 … `"BorderColor"` = 0x2c) and 47 | INFERRED |
|  | value names into `this+0xb0` (`"FALSE"` = 0 … `"ANISOTROPIC"` = 0x2e), plus 3 border-colour names into | INFERRED |
| `0x141ee0090` — bind one `IORecord` | slots `DAT_1462bc6a8 + {0x38/0x40}` or `{0x48/0x50}` selected by `record+0x0e`. Reads width/height as | INFERRED |
|  | `size / stride` from each resource (`+4` / `+0xc`). Calls `FUN_141ee03d0` (descriptor write), then | INFERRED |
|  | `resource->vtable[0x40]/[0x48]/[0x50]`, then `device->vtable[0xb0]` with the dimensions, the record's | INFERRED |
| 11. NOT FOUND | **Meaning of `IORecord spec[0..3]` (`+0x00…+0x0c`)** · PARTIAL · `spec[0]` low byte is a boolean gate; `spec[3]` carries bits 8, 10, 11 used for `state`/`sub`; `spec[2]` is forwarded to `device->vtable[0xb0]`. The individual field names are not recoverable from these functions. | INFERRED |
|  | **What `0x141cdd150`'s `set->vtable[0x18]` and the element's `+0x28`/`+0x30` actually do** · NOT FOUND (out of scope) · Dynamic dispatch on objects whose class is not identified here. | OPEN |

## 7. Render targets and formats
### 7.1 The `RTT_*` enum — name table `char*[29]` at `0x145f04be0` (CONFIRMED, bytes; contract §4.3 = RTT-DEFINITIONS §3-§4)

Techniques name targets symbolically (`prop_simple_pbr.fx:447-459` `technique PropShadow { RenderTarget = RTT_SHADOW; }`,
`:461-467` `PropDefault { RenderTarget[0..2] = RTT_DEFAULT }`, `:479-491` `RTT_NORMALS`, `:514-526` `RTT_REFLECTION`). The
`RTT_*` literals have **no code references**; the engine indexes the table numerically.

| idx | name | string | idx | name | string |
|---:|---|---|---:|---|---|
| 0 | `RTT_BACKBUFFER` | `0x1451e4828` | 15 | `RTT_WATER_PARTICLES` | `0x1451e4e10` |
| 1 | `RTT_DEFAULT` | `0x1451e4818` | 16 | `RTT_FOAM_PARTICLES` | `0x1451e4e58` |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | `0x1451e4848` | 17 | `RTT_TERRAIN_BAKE` | `0x1451e4e40` |
| 3 | `RTT_NORMALS` | `0x1451e4838` | 18 | `RTT_TERRAIN_GRIT_BAKE` | `0x1451e4e90` |
| 4 | `RTT_SHADOW` | `0x1451e4d58` | 19 | `RTT_TERRAIN_BAKE_COMPRESS` | `0x1451e4e70` |
| 5 | `RTT_REFLECTION` | `0x1451e4d48` | 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` | `0x1451e4ec0` |
| 6 | `RTT_SSR` | `0x1451e4d78` | 21 | `RTT_PROP_DENSITY_MAP` | `0x1451e4ea8` |
| 7 | `RTT_OVERDRAW` | `0x1451e4d68` | 22 | `RTT_PROP_DENSITY_MAP_BLURRED` | `0x1451e4ef8` |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | `0x1451e4d98` | 23 | `RTT_SCATTERING_VOLUMES` | `0x1451e4ee0` |
| 9 | `RTT_POST_INTERMEDIATE` | `0x1451e4d80` | 24 | `RTT_SCATTERING_VOLUMES_DEPTH` | `0x1451e4f30` |
| 10 | `RTT_SSR_BLUR` | `0x1451e4dc0` | 25 | `RTT_UNDERWATER_BUILDER` | `0x1451e4f18` |
| 11 | `RTT_SKY_CUBEMAP` | `0x1451e4db0` | 26 | `RTT_EQUIRECTANGULAR_COLOR` | `0x1451e4f60` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | `0x1451e4df0` | 27 | `RTT_GI_SAMPLE` | `0x1451e4f50` |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | `0x1451e4dd0` | 28 | `RTT_UNKNOWN` | `0x1451e4f90` |
| 14 | `RTT_WATER_REFLECTION` | `0x1451e4e28` | | terminator 0 | `0x145f04cc8` |

Formats a 1800 forward renderer needs (RF ids §7.4; RF→DXGI §7.5):

| target | colour | depth | evidence |
|---|---|---|---|
| `RTT_DEFAULT` (1) | `RF_R8G8B8A8_SRGB` (8) → DXGI 29; HDR `RF_R16G16B16A16F` (27) → 10 | `RF_D32FS8` (3) → 20 | §7.5 row 1, CONFIRMED |
| `RTT_DEFAULT_WITHOUT_DEPTH` (2) | as 1 | none | CONFIRMED |
| `RTT_NORMALS` (3) | `RF_R11G11B10F` (32) → 26 | none | CONFIRMED; created by `FUN_141e86360` |
| `RTT_SHADOW` (4) | none (slot unwritten → 0) | **`RF_D32FS8` (3)** | `FUN_141ea05d0`: `0x141ea0604 MOV EAX,[R14+0x1e4]` / `0x141ea060b` (size from the shadow object), `0x141ea060e/0x141ea0615` (`+0x1e8`), `0x141ea0618 MOV [RBP-0x49]…,0x2`, `0x141ea061f …,0x1`, `0x141ea0651 MOV [RBP-0x2d],0x3`. CONFIRMED values, INFERRED field mapping (depth-only per `prop_terrain.fx:774-778`) |
| `RTT_REFLECTION` (5) | `RF_R16G16B16A16F` (27) → DXGI 10, 3 mips, flags 8 (`uStack_1d0 = 0x1b`); low-quality pair `RF_R8G8B8A8_SRGB` (8) → 29 | `RF_D32FS8` (3) → 20 | `ANNO1800-13` A6.1 (`0x141ec3d33`, events 16102-16656); pair from the archived RTT table |
| `RTT_WATER_REFLECTION` (14) | `RF_R16G16B16A16F` (27) → DXGI 10 — `RT_REFLECTION_MAP_TEMP` uses the same descriptor as the colour slice, name replaced | `RF_D32FS8` (3) → 20 | `ANNO1800-13` A6.1 (`...:4535-4546`); archived RTT table §5 row 14 |
| `RTT_OVERDRAW` (7), `RTT_FOAM_PARTICLES` (16), `RTT_UNDERWATER_BUILDER` (25), `RTT_EQUIRECTANGULAR_COLOR` (26), `RTT_GI_SAMPLE` (27) | never registered (`SetupRenderTargetFormats → 0`) | — | |
| `RTT_DEFAULT_DEPTH_COPY` (8) | none | `RF_D32FS8` (3) → 20 | archived RTT table §5 |
| `RTT_POST_INTERMEDIATE` (9) | `RF_R8G8B8A8_UNORM` (6) → 28 | none | archived RTT table §5; MSAA kind 6 |
| `RTT_SSR_BLUR` (10) | `RF_R8G8B8A8_SRGB` (8) → 29 | none | archived RTT table §5 |
| `RTT_SCATTERING_VOLUMES` (23) | `RF_R16G16B16A16F` (27) → 10 | none | archived RTT table §5; size from the depth source |
| `RTT_SCATTERING_VOLUMES_DEPTH` (24) | none | `RF_D32FS8` (3) → 20 | archived RTT table §5 |
| `RTT_PHYSICAL_WAVES_COLOR_0/1` (12/13) | `RF_R16G16B16A16F` (27) → DXGI 10, kind 2, flags `0x200` | none | `FUN_141ec4440` template `uStack_210 = 0x1b`; registers RTT `0xc/0xd`; `RT_PHYSICAL_WAVES_NORMAL` same colour format |
| `RTT_PROP_DENSITY_MAP` (21) / `_BLURRED` (22) | `RF_R8G8_UNORM` (12) → DXGI 49, 128×128, two RG targets | none | `0x141e8f9df` format word `0xc`, `R9D 0x15/0x16`; `ANNO1800-11` §4.4 |
| `RTT_WATER_PARTICLES` (15) | `RF_R32G32B32A32F` (29) → DXGI 2, **96×96**, three slices, kind 2 | none | `FUN_141ec3b70` `uStack_1d0 = 0x1d`, `uStack_1e8 = 0x6000000060`; registered at RTT `0xf`; matches the capture's three R32G32B32A32F targets |

**Table re-read 2026-11-28** (`0x1451f5920` dwords): `[3] = 0x14` (`D32FS8`), `[6] = 0x1c`
(`R8G8B8A8_UNORM`), `[8] = 0x1d` (`R8G8B8A8_SRGB`), `[12] = 0x31` (`R8G8_UNORM`), `[27] = 0x0a`
(`R16G16B16A16F`), `[29] = 0x02` (`R32G32B32A32F`), `[32] = 0x1a` (`R11G11B10F`). These are the exact
entries the rows above cite.

**1800 is forward-shaded**: no G-buffer; nearest is `RTT_NORMALS` (depth+normal prepass by `TerrainNormalsDepth` /
`PropNormalsDepth`, consumed by SSAO). `RTT_SHADOW` is a single depth-only target —
`prop_terrain.fx:774-778 renderstateblock sbPropShadow { ColorWriteEnable = 0x0; }`. Multi-target passes declare
`RenderTarget[0..2]` (`prop_simple_pbr.fx:463-465`); techniques declare `Topology = TriList`, a `renderstateblock`, a VS/PS
pair, no viewport. Anno 117 is deferred (`psTerrainDeferred`) — see `docs/anno117/`.

### 7.2 Manager, descriptors, registration (digest; detail §7.E1 RTT-DEFINITIONS, §7.E2 TARGETS)

`DAT_1462bc750` is a pointer to the target manager; `ITextureManager::CreatePredefined 0x141ebe620` writes per-slice descriptors; 75 named
global targets come from `DefineRenderPassIO 0x141c3db80` / `DefineAllRenderPassIO 0x141c398e0`; predefined `RTT_*` formats are set in
code per creating function, not in the `.fxo` schema (schema RT slot = 40 bytes, `FUN_141f31e80`).

### 7.3 `RF_*` ids (source `engine/ANNO1800-RENDER-FORMAT-IDS.md`, 2026-11-09, **CONFIRMED**)

`0x141eeb3a0..0x141eebc10` builds `std::map<string,id>`: 44 pairs, ids 1..0x2c contiguous (`rf_table.py`, capstone). Full list §7.E3.

### 7.4 RF id → DXGI, table `0x1451f5920`

`u32[46]` (0..45, `[45] = 0`; FEATURE-INVENTORY). DEVICE12 lists 45 entries; ENGINE-RENDERER's 12-entry listing with `[1] R16_FLOAT` is wrong
(`[1]` = `D16_UNORM` (55)) — §C-15. Rows: §3.E1.


### 7.E1 Evidence — RTT_* definitions (source `anno1800/reference/testings/RD3D-RTT-DEFINITIONS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Project: `ghproj_rttdefs` / `Anno1800.exe` (read-only). All addresses are image-base-relative | tooling |
| 1. The container: `DAT_1462bc750` is a pointer, not a struct | instruction at `0x141d4c174` is: | INFERRED |
|  | (`0x145e55000..0x1464d3fff`, `R=1 W=1 X=0`) and is **0 in the file** — the whole | INFERRED |
|  | `0x1462bc000..0x1462bcfff` window is zero on disk. It is assigned at runtime. | INFERRED |
|  | `DAT_1462bc750` · `ITextureManager*` — the single live texture/render-target manager · `0x141ebb482` (`FUN_141ebaf30` ctor tail: `DAT_1462bc750 = param_1`) | INFERRED |
|  | `DAT_1462bc5e0` · backbuffer description object (colour EFormat `+0x10`, depth EFormat `+0x14`, sizes at `+0x24/+0x2c`) · ctor of `FUN_141d1fcd0` family; cleared in `FUN_141d1fcd0` | INFERRED |
|  | `DAT_1462bc600` · 0x330-byte device/swapchain config (`SampleDesc` at `+0x318/+0x31c`) · `FUN_141d37730` (`DAT_1462bc600 = puVar3`) | INFERRED |
| The class | `+0x388` = `ITextureManager::m_pPredefinedCS`, the critical section that guards the array. | INFERRED |
|  | Base destructor: `FUN_141ebb4f0` (`0x141ebb4f0`) — sets `DAT_1462bc750 = 0`; it does **not** free | INFERRED |
|  | `m_predefined` (the entries are owned by the manager's texture list at `+0x230/+0x238`). | INFERRED |
| 2. The writer: `ITextureManager::CreatePredefined` @ `0x141ebe620` | (`0x1451f4ca8+0xb8 = 0x1451f4d60`, `0x1451f3300+0xb8 = 0x1451f33b8`). | INFERRED |
|  | The counterpart remover is `FUN_141ebe730` (`ITextureManager::RemovePredefined`): it scans | INFERRED |
|  | (`0x141d4c174..0x141d4c205`). If the slot is 0 the setup **fails** (`return 0`), i.e. a pass that | INFERRED |
| 3. The per-slice descriptor layout | `+0x00` · `std::string` (0x20) · debug name, e.g. `"RT_DEFAULT"` · `FUN_14004f460(&slice, "RT_DEFAULT", 10)` | INFERRED |
|  | `+0x20` · `u32` · width (0 = take from backbuffer) · `uStack_2f8 = 0x20000000200` → 512×512 | INFERRED |
|  | `+0x40` · `u32` · flags (`0x50`, `0x51`, `0xd1`, `0x300`, `8`, …) · — | INFERRED |
|  | `+0x4c`..`+0x5c` · 4 × `u32` · defaults from `.rdata 0x14550f350`; for the backbuffer-sized targets overwritten from `DAT_1462bc5e0+0x24/+0x2c` · — | INFERRED |
|  | `kind = 2; if (msaaEnabled) kind = 6;` where `msaaEnabled` is | INFERRED |
| Format tables (length settled) | [44]=0x63(BC7_SRGB), [45]=0` and `0x1451f59d8..0x1451f59df` is zero padding. | INFERRED |
|  | `0x145f04a70` — EFormat → name, `char*[46]` (`0x145f04a70 + 46*8 = 0x145f04be0`). | INFERRED |
|  | are **not** the `RTT_*` strings — they are the resource names (`RT_DEFAULT`, `RT_NORMALS`, | INFERRED |
| 4. Registration sites (index ← creating function ← resource name) | 1 · `RTT_DEFAULT` · `0x141e86360` · I (`plVar13[0x55]`) · `RT_DEFAULT_DEPTH` | INFERRED |
|  | 3 · `RTT_NORMALS` · `0x141e86360` · I (`plVar13[0x57]`) · `RT_NORMALS` | INFERRED |
|  | 4 · `RTT_SHADOW` · `0x141ea05d0` · I (`plVar2[0x58]`) · `RT_SHADOW_DEPTH` | INFERRED |
|  | 6 · `RTT_SSR` · `0x141e4b9e0` · I (`plVar8[0x5a]`) · `SSR_MainColor` + `SSR_MainGloss` + `SSR_MainDepth` (3 MRT slices) | INFERRED |
|  | 8 · `RTT_DEFAULT_DEPTH_COPY` · `0x141e86360` · I (`plVar13[0x5c]`) · `RT_DEFAULT_DEPTH_COPY` | INFERRED |
|  | 9 · `RTT_POST_INTERMEDIATE` · `0x141e86360` · P (`uVar10=9`) · `RT_INTERMEDIATE_0` | INFERRED |
|  | 11 · `RTT_SKY_CUBEMAP` · `0x141eae440` · P · `RT_SKY_CUBEMAP` | INFERRED |
|  | 12 · `RTT_PHYSICAL_WAVES_COLOR_0` · `0x141ec4440` · P · `RT_PHYSICAL_WAVES_0` | INFERRED |
|  | 15 · `RTT_WATER_PARTICLES` · `0x141ec3b70` · P · `RT_WATER_PARTICLES_MAP_0_*` / `_1_*` (6 slices) | INFERRED |
|  | 18 · `RTT_TERRAIN_GRIT_BAKE` · `0x141de8af0` · P · `TerrainBakingDiff1` + `TerrainBakingHeight1` + `TerrainBakingGloss1` | INFERRED |
| 5. The table (formats actually set in code) | 11 · `RTT_SKY_CUBEMAP` · `27 R16G16B16A16F → 10` · `3 D32FS8 → 20` · 64 × 64 · 5 (cube), `+0x2c=6` | INFERRED |
| 6. NOT FOUND | a static 29-entry descriptor/format table · `PtrTo` on the `RTT_*` string addresses finds **exactly one** pointer each, the `char*[29]` at `0x145f04be0`; no parallel record table exists. The only tables in the area are the two EFormat tables (46 entries) and the RTT name table (29 entries). | INFERRED |
|  | formats for `RTT_SHADOW` (4) · `RT_SHADOW_DEPTH` is registered at `0x141ea05d0` (`plVar2[0x58]`), but the descriptor stores in that function are **copied in from `DAT_1462bc5e0`** (backbuffer state) and the decompiler's stack-slot coalescing makes the `+0x38/+0x3c` values ambiguous. Not asserted. | INFERRED |
|  | formats for `RTT_REFLECTION` (5) / `RTT_WATER_REFLECTION` (14) / `RTT_WATER_PARTICLES` (15) · `FUN_141ec3b70` builds 9 slices (`RT_REFLECTION_MAP_COLOR/DEPTH/TEMP`, `RT_WATER_PARTICLES_MAP_{0,1}_{0,1,2}`) whose format dwords are assembled through `CONCAT44` of values loaded from other stack structs; only the depth slice's `3` (`D32FS8`) is unambiguous. | INFERRED |
|  | formats for `RTT_PHYSICAL_WAVES_COLOR_0/1` (12/13) · `FUN_141ec4440` copies a template struct (`FUN_14004ecc0(&slice, &uStack_248)`) and only overrides the name; the format dwords live in the template, which is built before the visible window. | INFERRED |
|  | `RTT_OVERDRAW` (7), `RTT_FOAM_PARTICLES` (16), `RTT_UNDERWATER_BUILDER` (25), `RTT_EQUIRECTANGULAR_COLOR` (26), `RTT_GI_SAMPLE` (27) · **never registered.** Exhaustive check: (a) `RefTo 0x141ebe620` lists all 17 direct call sites — none uses these indices; (b) all functions that reference `DAT_1462bc750` were decompiled and grepped for every inlined `mgr[0x54+i]` store (`0x2a8 … 0x2e0`) — none writes slots 7/16/25/26/27; (c) `AsciiFind "RT_OVERDRAW" "RT_FOAM" "RT_EQUIRECTANGULAR" "RT_GI_SAMPLE"` finds **no such string anywhere in the image**, and `"RT_UNDERWATER"` exists (`0x1451e9998`) but has no RIP-relative reference. A pass declaring one of these as `Predefined` gets `SetupRenderTargetFormats` → `return 0`. | INFERRED |
| 7. Reproduction | `0x1462bc750` · `ITextureManager*` global pointer (0 in file) | INFERRED |
|  | `0x141ebe730` · `ITextureManager::RemovePredefined` | INFERRED |

**Superseded (2026-11-28):** the `RTT_SHADOW` "NOT FOUND" row above is answered by C-10/C-18 — the
descriptor's depth EFormat is `3` = `RF_D32FS8`, colour unwritten (`0`); the archived doc's `+0x38/+0x3c`
ambiguity was the decompiler's stack-slot coalescing, cleared by `0x141ea0604..0x141ea0651`.

**Superseded (2026-11-28) — `RTT_REFLECTION`:** colour `RT_REFLECTION_MAP_COLOR` is R16G16B16A16F
(`0x1b` = 27 → DXGI 10), 3 mips, flags 8; depth `3` = D32FS8 (DXGI 20); `RT_REFLECTION_MAP_TEMP` (14)
uses the same descriptor. The row above claiming only the depth slice is unambiguous is superseded by
`ANNO1800-13` A6.1 (`uStack_1d0 = 0x1b`, `uStack_1d8 = 3`, events 16102-16656).

### 7.E2 Evidence — render-target manager and descriptors (source `anno1800/reference/testings/RD3D-TARGETS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | Companion file: `RD3D-TARGETS-DECOMPILED.txt` (verbatim decompilations) | INFERRED |
| 0. The answer in one paragraph | runtime target id through the manager's **FNV-1a `unordered_map`** (`name → u32 id`). 149 records | INFERRED |
|  | The manager is `rd3d::CRenderTargetManager`, **0x128 bytes**, vtable **`0x1454ca290`** (one virtual | INFERRED |
|  | subsystem init (`FUN_144233a90`), not by the engine object. | INFERRED |
| 1.1 Identity | class · `rd3d::CRenderTargetManager` (name from the ImGui window title literal `"RenderTargetManager"` @ `0x1454c5328`, used by its debug dump `0x144220320`) | INFERRED |
|  | ctor · `0x1442200f0` (`FUN_1442200f0`) | INFERRED |
|  | size · **`0x128`** (`operator new(0x128)` in `FUN_14253ade0`) | INFERRED |
|  | getter · **`0x14253ade0`** (`FUN_14253ade0`) — lazy create; also `DAT_1462daf38` = "already constructed" flag, `DAT_1462daf28` = thread-safe-init token | INFERRED |
|  | created by · `FUN_144233a90` @ `0x144233f88`–`0x144233f9a` (render subsystem global init, called once at engine start) | INFERRED |
|  | `0x14253ae03`, `0x14253ae2f` (in the getter itself), `0x144233f91` (init), `0x14426789d`. | INFERRED |
| 1.2 Layout (proved by the ctor and by every user function) | `+0x008` · `u32` · `0x100` — size-bucket count (target sizes are bucketed by `size % 0x100`) · ctor; `FUN_144221a60` divides/mods by it | INFERRED |
|  | `+0x010` · map · **resize cache**: key = frame-in-flight index, node `{+0x10 id, +0x14 realW, +0x18 realH, +0x1c logicalW, +0x20 logicalH, +0x24 bucket}` · `FUN_144221a60` writes it, `FUN_14422e910` inserts | INFERRED |
|  | `+0x050` · map · **texture descriptor map** keyed by `u32 id`; node `{+0x10 id, +0x14 w, +0x18 h, +0x1c logicalW, +0x20 logicalH, +0x24 flags}`; node stride `0x38` · `FUN_144221e50` (`FUN_14422e910(+0x50,…)`), `FUN_1442227b0` (reads `+0x1c`/`+0x20`) | INFERRED |
|  | `+0x068` · `void*` · bucket array of the `+0x50` map · `FUN_1442227b0` | INFERRED |
|  | `+0x090` · map `0x40` · **`name → u32 id`**; node `{string key @ +0x10, u32 id @ +0x30}`, node size `0x38`. Map header: `+0x00` load factor `1.0f`, `+0x08` list head, `+0x18` bucket vector, `+0x30` mask `7`, `+0x38` max index `8` · ctor asm `0x144220124`–`0x14422017b`; `FUN_144221850`, `FUN_144227b60`, `FUN_144221e50` (`FUN_14422e600(+0x90,…)`) | INFERRED |
|  | `+0x0D0` · map `0x40` · **in-use / enabled flags**; same map header shape, node size `0x30`, node `+0x18` = bool · `FUN_144222c50` (`FUN_14422e330(+0xd0,…)`), ctor asm `0x144220181`–`0x1442201db` | INFERRED |
|  | `+0x0D8` · list · intrusive list of **target behaviours** (head sentinel, `0x30`-byte nodes) · ctor, `FUN_144234330` iterates it | INFERRED |
|  | `+0x120` · `u32` · **frames in flight** (copied from `FUN_142754b00()+0x64`, which init sets to `4`) · ctor; used as the frame index in create/resize | INFERRED |
| 1.3 Manager API (all non-virtual, manager is arg 1) | `0x144221850` · `u32 FindIdByName(mgr, std::string* name)` · **name → target id**, `0xffffffff` if absent. FNV-1a hash of the string, lookup in the `+0x90` map, returns node`+0x30`. If the name starts with `"tex_"` (`0x1454c4f64`) it parses the decimal suffix and validates the id in the `+0x50` map instead. | INFERRED |
|  | `0x144221e50` · `u32 CreateDynamic(mgr, int w, int h, u32 format, int overrideW, int overrideH)` · creates a target with **explicit `EFormat` index**, auto-names it `"tex_%d"`, inserts `name→id`, calls the device create `thunk_FUN_14f8e34c0(device, frame, id, w, h, format)` | INFERRED |
|  | `0x1442227b0` · `bool GetLogicalSize(mgr, u32 id, u32* w, u32* h)` · reads node `+0x1c` / `+0x20` | INFERRED |
|  | `0x144222c50` · `void SetInUse(mgr, u32 id, bool on)` · writes node`+0x18` in the `+0xd0` map (the `In Use` column of the debug dump) | INFERRED |
|  | `0x144220320` · `void DebugWindow(mgr, ImGuiCtx*)` · the `"RenderTargetManager"` ImGui window: `Render ID / Name / In Use / Real Size / Logical Size`, `rtt_%d`, `tex_%d`, `Textures of size: {} x {}`, `Memory in use: {:.2f} MB` | INFERRED |
|  | `0x144234330` · `void TickBehaviours(mgr, ...)` · per-frame: iterates the `+0xd8` behaviour list, accumulates `dt` into node`+0x28` | INFERRED |
|  | `0x14422f850` · `void SortAndReport(...)` · helper for the debug dump | INFERRED |
|  | `0x14422d7f0` · `void*` · insert helper for the `+0x110` list | INFERRED |
|  | `0x14422e910` / `0x14422e600` / `0x14422e330` · `void*` · `unordered_map::try_emplace`-style inserters for `+0x50` / `+0x90` / `+0xd0` | INFERRED |
| 2.1 Who reads it (complete xref set) | `0x141ce8a10` · `0x141ce8b6b` · **technique attribute parser** (below) | INFERRED |
|  | `0x141f31e80` · `0x141f31e9b`, `0x141f31ec4` · `RenderTargetsN` FileDB read/write | INFERRED |
|  | `0x141eb39b0` · `0x141eb3ba6` · `"RENDERER INFOS"` debug overlay: prints `"%hs: %d"` per RTT for all 26 renderers | INFERRED |
|  | (table end `0x145f04cc8` read at `0x141eb3a67`) ·  · loop bound | INFERRED |
| 3. How a name becomes an id (the lookup mechanism) | Not a switch, not a hash table baked into `.rdata` — a **runtime `std::unordered_map<std::string,u32>` | INFERRED |
|  | `FUN_144221850` — `FindIdByName`: `FUN_1400b2ac0(mgr+0x90, &name, h)`; hit → `*(u32*)(node+0x30)`. | INFERRED |
|  | `FUN_144227b60` — a target *behaviour* ctor: if the requested name starts with `"rtt_"` it parses | INFERRED |
|  | `FUN_14421f370` + `FUN_141c58040`. | INFERRED |
| 4.1 The `RenderTargets0..7` slot — 0x28 bytes, per technique | for each of the eight attributes `"RenderTargets0"`…`"RenderTargets7"` (slots at | INFERRED |
| 4.2 Where the actual `ID3D12Resource` is created | `9 = B8G8R8A8`, `FUN_144206470`), while for a *predefined* target it is not passed at all. | INFERRED |
| 4.3 Why the 29 `RTT_*` formats are not in the EXE | (`0x141ce8a10`, `0x141f31e80`, `0x141eb39b0`, plus `0x141eb23b0` for the 26-entry `RT_*` renderer | INFERRED |
|  | array adjacent to the name table — `0x145f04cc8` onward is another `char*[]` name pool (vertex | INFERRED |
|  | layouts / `MT_*` / renderer names) and a small unrelated `{6,6,0,6,0x00100006,1}` constant block at | INFERRED |
|  | `0x145f048d0`. | INFERRED |
| 4.4 The 75 named global targets (the `DefineRenderPassIO` set) | `(w, h, sizeClass)` from a name→descriptor registry (`DAT_1462d8218`, 0x80-byte object, created | INFERRED |
|  | lazily; lookup `FUN_141fcdc60`), unpacking `w = v>>4 & 0x3fff`, `h = v>>0x12`, `class = byte[8]`, | INFERRED |
| 5.1 Layout (proved at the call site by disassembly) | `0x141c3a244` / `0x141c3a290`: | INFERRED |
|  | `+0x00` · 4 · `io[0]` · caller · dedup key part 1. Values seen: `0,1,2,3,4`. Dedup only fires when this is in `0..4` **and** `+0x08` matches. | INFERRED |
|  | `+0x04` · 4 · `io[1]` · caller · dedup key part 2 (copied, not compared) | INFERRED |
|  | `+0x08` · 8 · `io[2..3]` · caller · dedup key part 3 — compared as one `u64`. Non-zero in every record inspected. | INFERRED |
|  | `+0x20` · 8 · **`const char* name`** · arg 7 · **the resource name** — `"defaultDepth"`, `"ssrMain"`, `"modelMatrices"`, … This is the field that identifies the target. | INFERRED |
|  | The record vector lives at `passRenderer->+0xd8` (begin) / `+0xe0` (end) / `+0xe8` (cap) and is | INFERRED |
| 5.2 Which field indexes the target table — the answer | (`FUN_141edfa10`, `CEffectFilePass12` range) walks the array in 0x40 steps | INFERRED |
|  | reads `(char)record[0]` as a validity/enable flag, | INFERRED |
|  | reads `qword@+0x10` as a **resolved texture pointer** — i.e. the engine **patches `+0x10`** after | INFERRED |
|  | the record is created (this is why `+0x10` holds `a\|b` at creation and a pointer at bind time), | INFERRED |
|  | tests bit `0x40000000000` of `qword@+0x08` (= byte `+0x0d`, bit 2), | INFERRED |
| 5.3 What `a`, `b`, `c` are — evidence and what remains open | `a=0` **always** pairs with `b=0x15` (21) — a correlation that rules out "`b` is a per-resource | INFERRED |
|  | `a=0` records are the "producer/declaration" of a global target, `a=2` a read, `a=3` a | INFERRED |
|  | read-write/render-target use, `a=4` a UAV use — consistent with the four bind categories in the | INFERRED |
| 6. Resize behaviour | 2. **Behaviour-driven update — `0x1442014f0`** (`CRenderTargetBehaviour::Update`) | INFERRED |
|  | 3. **Frame tick — `0x144234330`**: iterates `mgr->0xd8` (behaviour list) and accumulates the frame | INFERRED |
|  | `FUN_1423c7920()+0x14` and multiplies the logical size by it before the bucketed resize. | INFERRED |
| 7. MSAA | colour + depth format, results into `device+0x40`) — see `RD3D-DEVICE12.md`. | INFERRED |
| 9. Pass → target wiring (what this unlocks) | `1` post) owns a 0x40-byte-record vector at `passRenderer+0xd8`; | INFERRED |
| 10. NOT FOUND | clear values · No clear-value constant, colour, or `ClearRenderTargetView`/`ClearDepthStencilView` call is reachable from the target manager, the RTT table, or the IORecord builder. | INFERRED |
|  | `rd3d` symbol for the manager class · Only the ImGui title `"RenderTargetManager"` and the unrelated script-registry strings `"RenderTargetContainer"` / `"CRenderTargetBehaviour"` exist. The C++ class name is not logged, so `CRenderTargetManager` is a *descriptive* name. | INFERRED |

### 7.E3 Evidence — RF_* format ids (source `anno1800/engine/ANNO1800-RENDER-FORMAT-IDS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | `0x1` · 1 · `RF_D16` · `0x141eeb3ef` / `0x141eeb409` | INFERRED |
|  | `0x2` · 2 · `RF_D24S8` · `0x141eeb418` / `0x141eeb432` | INFERRED |
|  | `0x3` · 3 · `RF_D32FS8` · `0x141eeb441` / `0x141eeb45b` | INFERRED |
|  | `0x4` · 4 · `RF_D32F` · `0x141eeb46a` / `0x141eeb484` | INFERRED |
|  | `0x5` · 5 · `RF_R8G8B8X8` · `0x141eeb493` / `0x141eeb4ad` | INFERRED |
|  | `0x6` · 6 · `RF_R8G8B8A8` · `0x141eeb4bc` / `0x141eeb4d6` | INFERRED |
|  | `0x7` · 7 · `RF_R8G8B8A8_SNORM` · `0x141eeb4e5` / `0x141eeb4ff` | INFERRED |
|  | `0x8` · 8 · `RF_R8G8B8A8_SRGB` · `0x141eeb50e` / `0x141eeb528` | INFERRED |
|  | `0x9` · 9 · `RF_B8G8R8A8` · `0x141eeb537` / `0x141eeb551` | INFERRED |
|  | `0xa` · 10 · `RF_A8` · `0x141eeb560` / `0x141eeb57a` | INFERRED |
|  | `0xb` · 11 · `RF_R8` · `0x141eeb589` / `0x141eeb5a3` | INFERRED |
|  | `0xc` · 12 · `RF_R8G8` · `0x141eeb5b2` / `0x141eeb5cc` | INFERRED |
|  | `0xd` · 13 · `RF_R8G8B8` · `0x141eeb5db` / `0x141eeb5f5` | INFERRED |
|  | `0xe` · 14 · `RF_R5G6B5` · `0x141eeb604` / `0x141eeb61e` | INFERRED |
|  | `0xf` · 15 · `RF_R24X8` · `0x141eeb62d` / `0x141eeb647` | INFERRED |
|  | `0x10` · 16 · `RF_R8_UINT` · `0x141eeb656` / `0x141eeb670` | INFERRED |
|  | `0x11` · 17 · `RF_R16` · `0x141eeb67f` / `0x141eeb699` | INFERRED |
|  | `0x12` · 18 · `RF_R16F` · `0x141eeb6a8` / `0x141eeb6c2` | INFERRED |
|  | `0x13` · 19 · `RF_R16_UINT` · `0x141eeb6d1` / `0x141eeb6eb` | INFERRED |
|  | `0x14` · 20 · `RF_R32F` · `0x141eeb6fa` / `0x141eeb714` | INFERRED |
|  | `0x15` · 21 · `RF_R32_UINT` · `0x141eeb723` / `0x141eeb73d` | INFERRED |
|  | `0x16` · 22 · `RF_R16G16F` · `0x141eeb74c` / `0x141eeb766` | INFERRED |
|  | `0x17` · 23 · `RF_R32G32F` · `0x141eeb775` / `0x141eeb78f` | INFERRED |
|  | `0x18` · 24 · `RF_R32G32_UINT` · `0x141eeb79e` / `0x141eeb7b8` | INFERRED |
|  | `0x19` · 25 · `RF_R32G32B32F` · `0x141eeb7c7` / `0x141eeb7e1` | INFERRED |
|  | `0x1a` · 26 · `RF_R32G32B32_UINT` · `0x141eeb7f0` / `0x141eeb80a` | INFERRED |
|  | `0x1b` · 27 · `RF_R16G16B16A16F` · `0x141eeb819` / `0x141eeb833` | INFERRED |
|  | `0x1c` · 28 · `RF_R16G16B16A16_UINT` · `0x141eeb842` / `0x141eeb85c` | INFERRED |
|  | `0x1d` · 29 · `RF_R32G32B32A32F` · `0x141eeb86b` / `0x141eeb885` | INFERRED |
|  | `0x1e` · 30 · `RF_R32G32B32A32_UINT` · `0x141eeb894` / `0x141eeb8ae` | INFERRED |
|  | `0x1f` · 31 · `RF_R10G10B10A2` · `0x141eeb8bd` / `0x141eeb8d7` | INFERRED |
|  | `0x20` · 32 · `RF_R11G11B10F` · `0x141eeb8e6` / `0x141eeb900` | INFERRED |
|  | `0x21` · 33 · `RF_BC1` · `0x141eeb90f` / `0x141eeb929` | INFERRED |
|  | `0x22` · 34 · `RF_BC1_SRGB` · `0x141eeb938` / `0x141eeb952` | INFERRED |
|  | `0x23` · 35 · `RF_BC2` · `0x141eeb961` / `0x141eeb97b` | INFERRED |
|  | `0x24` · 36 · `RF_BC2_SRGB` · `0x141eeb98a` / `0x141eeb9a4` | INFERRED |
|  | `0x25` · 37 · `RF_BC3` · `0x141eeb9b3` / `0x141eeb9cd` | INFERRED |
|  | `0x26` · 38 · `RF_BC3_SRGB` · `0x141eeb9dc` / `0x141eeb9f6` | INFERRED |
|  | `0x27` · 39 · `RF_BC4` · `0x141eeba05` / `0x141eeba1f` | INFERRED |
|  | `0x28` · 40 · `RF_BC5` · `0x141eeba2e` / `0x141eeba48` | INFERRED |
|  | `0x29` · 41 · `RF_BC6H_UNSIGNED` · `0x141eeba57` / `0x141eeba71` | INFERRED |
|  | `0x2a` · 42 · `RF_BC6H_SIGNED` · `0x141eeba80` / `0x141eeba9a` | INFERRED |
|  | `0x2b` · 43 · `RF_BC7` · `0x141eebaa9` / `0x141eebac3` | INFERRED |
|  | `0x2c` · 44 · `RF_BC7_SRGB` · `0x141eebad2` / `0x141eebaec` | INFERRED |
| Consequences | Height0 = 0xb `RF_R8`, Gloss0 = 0xc `RF_R8G8` — the viewer's `ShippedBakeFormats` (UNORM: the _SRGB/_SNORM/_UINT | INFERRED |
|  | The name → DXGI step (e.g. `RF_R8` → `DXGI_FORMAT_R8_UNORM`) is the name itself; the engine's own | INFERRED |

## 8. Renderers, managers, vtables (digest; detail §8.E1 RENDERERS, §8.E2 VTABLES, §2.E2 RENDER-MAP)

26 renderers at `engine+0x230` (base `rd3d::CRendererBase 0x1451fbff8`, secondary `0x1451fd280`), vtables `0x1451fcbe0` (0x00
CMiscRenderer) … `0x1451fcef0` (0x19); 40 managers (base `rd3d::CManagerBase 0x145207908`). Generated slot tables: source listing and
`engine/engine-vtables.tsv` (→ `ANNO1800-20-EXE-MAP-TOOLING.md`); every address kept in §8.E2. Cloth = renderer 0x05 (§C-16).

### 8.E1 Evidence — the 26 renderers and 40 managers (source `anno1800/reference/testings/RD3D-RENDERERS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | scripts · `Decomp.java`, `Vtables.java`, `Disasm.java` | INFERRED |
|  | raw output · `RD3D-RENDERERS-DECOMPILED.txt` (one `===== FUNCTION AT <addr> =====` block per function) | INFERRED |
| 0. Method and coverage | Only one address in the whole set had no function: `0x1451fd4e0`, which is the RTTI COL of | INFERRED |
| 1.1 Renderer base layout | `0x141da1ac0` · erase `param_2` from `this+8..+0x10`, then `this->vtable[0x98](this, param_2)` · **RemoveChild** | INFERRED |
|  | `0x141da1a20` · for each child: `child->vtable[0x18](child)` · child stage A | INFERRED |
|  | `0x141d89c30` · for each child: `child->vtable[0x20](child)` · child stage B | INFERRED |
|  | `0x141d8cea0` · for each child: `child->vtable[0x28](child)` · child stage C | INFERRED |
|  | registered pass. The value stored in `PassRecord.target` is therefore *not* the renderer but a | INFERRED |
|  | `this`. This is why the model pass callbacks write at `this+0x1278..0x12a0` while | INFERRED |
|  | `CMiscRenderer` itself is only `0x8e8` bytes: the child is `0x1338` bytes. | INFERRED |
| 1.2 Vtable slot semantics | 0 · `0x00` · **deleting destructor** `~Class()` · writes derived vptr, then base vptr `0x1451fbff8`, calls base dtor, `operator delete(this, size)` if flag bit 0 | INFERRED |
|  | 2 · `0x10` · **`Init()` / load resources** · loads `data/shaders/...`, creates constant buffers, returns 1 | INFERRED |
|  | 3 · `0x18` · **`Shutdown()`** · releases the objects created by slot 2, then calls slot 13 | INFERRED |
|  | 5,6,7 · `0x28..0x38` · empty virtuals · all point at `0x14004ee00`, a 3-byte `ret` (ICF-folded with `_guard_check_icall`) | INFERRED |
|  | 20 · `0xa0` · getter: `return this+0x68` or `this+0x78` · `0x140a512e0` / `0x14020bc40` | INFERRED |
| 1.3 Per-renderer enable bit (`engine+0x304` / `engine+0x308`) | 0x00 · CMiscRenderer · `141d8bda0` · 7 | INFERRED |
|  | 0x01 · Renderer<0x01> terrain · `141da4c90` · 1 | INFERRED |
|  | 0x02 · Renderer<0x02> props · `141d82980` · 0x0c | INFERRED |
|  | 0x03 · Renderer<0x03> streets · `141da4230` · 2 | INFERRED |
|  | 0x04 · Renderer<0x04> decals · `141d89970` · 3 | INFERRED |
|  | 0x05 · **CClothRenderer** · `141d86000` · 8 | INFERRED |
|  | 0x0a · **CParticleRenderer** · `141d95f60` · 6 | INFERRED |
|  | 0x0b · Renderer<0x0b> sky · `141da2400` · 9 | INFERRED |
|  | 0x0d · Renderer<0x0d> ImGui · `141d0b8f0` · 0 | INFERRED |
|  | 0x12 · Renderer<0x12> physics · `141d9e250` · 0x0b | INFERRED |
|  | 0x16 · Renderer<0x16> underwater · `141da71d0` · 0x0d | INFERRED |
|  | 0x17 · Renderer<0x17> undiscovered · `141da8a00` · 0x0e | INFERRED |
|  | 0x19 · Renderer<0x19> distance cluster · `141d8a050` · 0x11 | INFERRED |
|  | Bits 0xa, 0xf, 0x10 and 0x12+ are not used by any renderer. Bit 0x0f of `engine+0x310` | INFERRED |
| 1.4 Master table | 0x00 · **CMiscRenderer** · `0x1451fcbe0` · `0x141d93480` · 0x8e8 · 0x1338 / `0x145206438` · models, cutout, decals, SSR, GPU model culling (`model_culler.fx`) | INFERRED |
|  | 0x02 · `Renderer<0x02>` props · `0x1451fc0f0` · inline · 0xe8 · 0x80f8 / `0x145205638` · props draw + GPU prop culling (`prop_culler.fx`), source of dynamic vegetation | INFERRED |
|  | 0x03 · `Renderer<0x03>` streets · `0x1451fc400` · inline · 0x68 · ? / `0x1451fa428` · street segments in 6 material buckets | INFERRED |
|  | 0x04 · `Renderer<0x04>` decals · `0x1451fcc90` · inline · 0xa8 · 0x4040 / `0x1451ec960` · decal batches, before/after streets | INFERRED |
|  | 0x05 · **CClothRenderer** · `0x1451fd108` · inline · 0xe0 · 0x538 / `0x1451f08b0` · cloth sim (`UpdateClothSimVertexSB`) + 4 draw modes | INFERRED |
|  | 0x06 · `Renderer<0x06>` · `0x1451fd2a0` · inline · 0x20 · 0x10 / `0x1451f09e8` · empty sentinel, no passes | INFERRED |
|  | 0x07 · `Renderer<0x07>` SSAO · `0x1451fbd88` · inline · 0x38 · 0x3e8 / `0x1451fa700` · 6-dispatch compute SSAO | INFERRED |
|  | 0x0a · **CParticleRenderer** · `0x1451fcae8` · `0x141d95f80` · 0x1a88 · 0x3100 / `0x145206640` · 4 particle phases (reflection/wave/early/after-transparent) | INFERRED |
|  | 0x0b · `Renderer<0x0b>` sky · `0x1451fbe50` · inline · 0x140 · 0x10 / `0x1451fa738` · sky dome + atmospheric scattering | INFERRED |
|  | 0x0c · `Renderer<0x0c>` copy/post · `0x1451fc600` · inline · 0x138 · 0x198 / `0x145206370` · copy, read-only depth bind/unbind, post effects | INFERRED |
|  | 0x0d · `Renderer<0x0d>` ImGui · `0x1451fca20` · inline · 0x30 · ? / `0x145208e00` · ImGui draw | INFERRED |
|  | 0x0e · `Renderer<0x0e>` light · `0x1451fc890` · inline · 0x178 · 0x1268 / `0x145208c28` · point/spot/quad/projector light volumes, lens flares, SSR source copy | INFERRED |
|  | 0x10 · `Renderer<0x10>` ghost · `0x1451fce28` · inline · 0x1c0 · 0x128 / `0x145208cd8` · ghost/hologram shadows, opaque, transparent | INFERRED |
|  | 0x11 · **CPhoenixRenderer** · `0x1451fc4f0` · `0x141d99810` · 0x440 · 0xc00 / `0x145206608` · Phoenix sprite/UI renderer + `PHOENIXDUMP` | INFERRED |
|  | 0x12 · `Renderer<0x12>` physics · `0x1451fc6d8` · inline · 0x80 · ? / `0x145206338` · physics debug geometry (3 modes) | INFERRED |
|  | 0x13 · `Renderer<0x13>` borderline · `0x1451fd1d8` · inline · 0xf8 · 0x350 / `0x1451f0980` · border lines / intersecting circles | INFERRED |
|  | 0x14 · `Renderer<0x14>` arrows/misc · `0x1451fc7c8` · `0x141d90530` · 0x200 · 0x1d38 / `0x145206ab0` · arrows, build grid, terrain lines, misc | INFERRED |
|  | 0x15 · `Renderer<0x15>` environment · `0x1451fd010` · inline · 0xa0 · 0x61b8 / `0x145209230` · fog/scattering volumes, snow, rain, debris, cloud layer | INFERRED |
|  | 0x17 · `Renderer<0x17>` undiscovered · `0x1451fc1a0` · inline · 0x40b0 · 0x2040 / `0x1451fa1d8` · undiscovered-map + blur | INFERRED |
|  | 0x19 · `Renderer<0x19>` distance cluster · `0x1451fcef0` · inline · 0x50 · ? / `0x1451ebfb0` · distance-cluster atlas | INFERRED |
|  | `?` = the factory calls `FUN_1443d5968()` with no immediate visible in the decompilation, so the | INFERRED |
| 2. GPU command vocabulary used by the renderers | `ctx->vtable[0xa8]` · `(count, start, baseVertex, x)` · `141dcbe40`: `(6*n, 6*first, ibSize/stride, 0)` | INFERRED |
|  | `ctx->vtable[0xb0]` · `(count, 0, start, base, instances, 0)` · `141ccc3e0`, `141df23b0` | INFERRED |
|  | `ctx->vtable[0x98]` · `(count, start)` · `141ccc760`, `141ed1380` | INFERRED |
|  | `ctx->vtable[0xa0]` · `(count, start, base, ...)` · `141e496a0` | INFERRED |
|  | `ctx->vtable[0xc8]` (200) · `(groupsX, groupsY, groupsZ)` — compute dispatch · `141dc4680`: `((w+15)>>4, (h+15)>>4, 1)` | INFERRED |
|  | `ctx->vtable[0x140]` (320) · `(dst, src, 0, ...)` — resource copy · `141ee68f0`, `141ee6030` | INFERRED |
|  | `ctx->vtable[0x148]` · `(dst, ..., src, ...)` — sub-region copy · `141ee6030` | INFERRED |
|  | `ctx->vtable[0x150]` · `(..., 1)` — indirect/instanced execute · `141d1a460`, `141ee6030` | INFERRED |
|  | `ctx->vtable[0x178]` · `(view, slot, 0xffffffff, value)` — UAV clear · `141dc1350`, `141dc28d0`, `141e4aa90` | INFERRED |
|  | `ctx->vtable[0x190]` (400) · `(resource, slot, 0xffffffff)` — UAV/SRV set · `141d944d0`, `141dc1350` | INFERRED |
|  | constant block `+0x48/+0x38/+0x40/+0x50` · `(data,size)` then `commit` · `141de4da0`, `141dcbe40` | INFERRED |
|  | `FUN_141cdd150(scene, pass)` / `FUN_141cdd240(...)` / `FUN_141cdd310()` / `FUN_141cdd200()` are | INFERRED |
| 3. Pass graph — all 70 registrations | block `0x141c39320..0x141c398d0`; a thunk either jumps straight to a renderer method or sets up | INFERRED |
|  | 0x0b · Terrain (Z Pre-Pass) · 0x01 · `141c39320` · `141de4180` → `141de4c10(t,2,6)(t,0,5)(t,1,5)` | INFERRED |
|  | 0x0b · CutOut (Z Pre-Pass) · 0x00 · `141c39350` · `141ed5410` (mode `(e+0x310>>1)&1`, mask `0x40`) | INFERRED |
|  | 0x0a · Inland Water SSR · 0x09 · `141c393c0` · `141e42360` → `141e42910(t,i,4)` for 3 chunks | INFERRED |
|  | 4–7 · Terrain Shadow · 0x01 · `141c39400` · `141de4c10(t,6,4)(t,5,3)` if `t+0x10 != 0` | INFERRED |
|  | 4–7 · Cloth Shadow · 0x05 · `141c39460` · `141c826d0` → `141cefe50(ctx,2,0x10,t)` | INFERRED |
|  | 4–7 · Physics Shadow · 0x12 · `141c39470` · `141ee2ea0` → `141ee2ff0(t,2)` | INFERRED |
|  | 4–7 · Ghost Shadows · 0x10 · `141c39480` · `141e3b250(t,0xe)(t,3)(t,0x13)` | INFERRED |
|  | 0x08 · Terrain Reflection · 0x01 · `141c39500` · `141de4c10(t,3,7)(t,4,8)` | INFERRED |
|  | 0x08 · Cloth Reflection · 0x05 · `141c39530` · `141c82610` → `141cefe50(ctx,8,...)` | INFERRED |
|  | 0x02 · Terrain · 0x01 · `141c39550` · `141de4c10(t,2,2)(t,0,0)(t,1,1)` | INFERRED |
|  | 0x02 · Decals before Streets · 0x04 · `141c39590` · `141ccdd80` → `141cf1f60(m,1,...)` | INFERRED |
|  | 0x02 · Decals after Streets · 0x04 · `141c395b0` · `141ccde40` → `141cf1f60(m,2,...)` | INFERRED |
|  | 0x02 · Cloth · 0x05 · `141c39600` · `141c82490` → `141cefe50(ctx,1,...)` | INFERRED |
|  | 0x02 · Physics · 0x12 · `141c39630` · `141ee2f10` → `141ee2ff0(t,1)` | INFERRED |
|  | 0x02 · Opaque Ghost Effects · 0x10 · `141c39640` · `141e3b250(t,0xd)(t,2)` | INFERRED |
|  | 0x03 · Render Inland Waters · 0x09 · `141c39700` · `141e42270` → `141e42910(t,i,{1,2,3})` | INFERRED |
|  | 0x03 · Transparent Cloth · 0x05 · `141c39730` · `141c82550` → `141cefe50(ctx,4,...)` | INFERRED |
|  | 0x03 · Transparent Physics · 0x12 · `141c39740` · `141ee2f80` → `141ee2ff0(t,8)` | INFERRED |
| 0x00 — CMiscRenderer (vtable `0x1451fcbe0`, ctor `0x141d93480`, 0x8e8 bytes) | Name proven by the allocation tag `"rd3d::CMiscRenderer::UpdateDecalOutlines"` in | INFERRED |
|  | `FUN_141d92a40` (body `0x141d92a40..0x141d9347d`, immediately before the ctor `0x141d93480`); | INFERRED |
|  | 0 · `141d93670` · deleting dtor (releases the base sub-objects, `operator delete(this,0x8e8)`) | INFERRED |
|  | 2 · `141d93740` · `Init` (see below) | INFERRED |
|  | 3 · `141d93c90` · `Shutdown`: frees the 7-target group, walks the maps at `+0xd8`/`+0x200`, releases GPU buffers `+0x8c0..+0x8d8`, calls slot 13 | INFERRED |
|  | 4 · `141d93f50` · ready gate: `this+0xa8` and `this+0x8b8` non-null with `+0x151` set and `this+0x8e0 != 0` | INFERRED |
|  | 8 · `141d94110` · per-frame instance/LOD upload for the GPU culler | INFERRED |
|  | 10 · `141d94490` · trivial | INFERRED |
|  | 12 · `141d946b0` · trivial | INFERRED |
|  | 13 · `141d93f90` · per-frame reset: clears every child's `+0x40` vector, `+0x70`/`+0x88` lists, `+0xc0` state, zeroes `+0x210..+0x8a8` | INFERRED |
|  | 18 · `141d947b0` · allocates **0x1338** bytes, child vtable `0x145206438` (a ModelRenderContext) | INFERRED |
|  | 20 · `141d948f0` · getter | INFERRED |
|  | `(this+0x38 - this+0x30)/0x14` items, builds a GPU buffer of `(this+0x98-this+0x90)/0x30` | INFERRED |
|  | records via `ctx->vtable[0xa8]`, caches it in `this+0x1b` (map) and stores the handle at | INFERRED |
|  | `this+0x1d`. `slot 11` (`141d944d0`) then binds the damage texture to target 0 and, when the | INFERRED |
|  | `this+0x1280` = transparent stage, `this+0x1290/+0x1298/+0x12a0` = per-view constant block): | INFERRED |
|  | CutOut (Z Pre-Pass) · `141ed5410` · mode `(engine+0x310>>1)&1`, `FUN_141f1dff0(ctx, 0x40, viewMask, this, &LAB_141ed6ba0)` | INFERRED |
|  | Model Shadow · `141ed5290` · computes cascade `i = (DAT_1462bc718+0x550 - +0x548)/0x30 - 1`; only if the TLS view's cascade id `== i+4`; sets mode 4 and calls `FUN_141f1e400(this, entry[0], entry[1], entry+2)` for each 0x48-byte entry of `this+0x1320` | INFERRED |
|  | `scene->+0x30..+0x38` (per-view list), matches `entry->+4 & categoryMask` and | INFERRED |
|  | `entry->+8 == view`, then for every node in `scene->+0x48` map calls | INFERRED |
| 0x01 — `Renderer<0x01>` terrain (vtable `0x1451fc358`, ctor `0x141da4cb0`, 0x1e0 bytes) | 0 · `141da4e50` · deleting dtor (releases 8 sub-objects) | INFERRED |
|  | 2 · `141da4f80` · `Init` (see below) | INFERRED |
|  | 3 · `141da5010` · `Shutdown`: unregisters `+0x1a0/+0x188/+0x190/+0x198` from their managers, then slot 13 | INFERRED |
|  | 13 · `141da5210` · per-frame reset + priority-queue rebuild | INFERRED |
|  | 15 · `141da5770` · reload: if `DAT_1462bc5e8+0x1b0 & 0x20`, re-run `141da5990(this,i)` for i=0..2 | INFERRED |
|  | 18 · `141da6340` · allocates a terrain node (vtable `0x1451fa2e8`), zeroes its 0x21-qword state and calls its `vtable[1]` | INFERRED |
|  | 20 · `0x145670210` · RTTI COL (not code) | INFERRED |
|  | `FUN_141dcd350()` (frustum test); then walks `this+0xb8..+0xc0` (visible terrain nodes) and calls | INFERRED |
|  | `FUN_141ddf4c0` per node, then `this+0xd0..+0xd8` and for each node | INFERRED |
|  | `this+0x100` nodes, empties `+0xe8/+0xf0`, then for each of 7 map entries at `this+0x118` | INFERRED |
|  | `this+0x98` using comparator `*(this+0xb0)`; resets `+0x1ac..+0x1d8`. | INFERRED |
|  | targets from `DAT_1462bc758+0x50/0x58/0x60/0x68` to `this+0x90/+0x98/+0xa0/+0xa8`, then walks | INFERRED |
|  | (light direction `DAT_1462bc670+0x38`, view matrix `node+0xb0`, terrain scale `node+0xa4/0xa8`, | INFERRED |
|  | splat weights `node+0x51c/0x528`, `DAT_14550d700`), then per patch: binds | INFERRED |
|  | `this+0xb0/+0xc0/+0xc8` (albedo/normal/height or similar) and `this+0x20/+0x28`, writes a | INFERRED |
|  | 0x3c-byte per-patch block at `this+0xd0/+0xe0..+0x108` (layer index, blend weights, UV scale | INFERRED |
|  | `node+0x80+((char)node[1]*3 + node[9])*4`, `node+0x98+...`), and issues | INFERRED |
| 0x02 — `Renderer<0x02>` props (vtable `0x1451fc0f0`, ctor inline, 0xe8 bytes) | 0 · `141da04c0` · deleting dtor | INFERRED |
|  | 2 · `141da0540` · `Init`: `data/shaders/include/constants_prop.fxh` + `data/shaders/fx/prop_culler.fx`, define `PROP_CULLER_THREAD_GROUPS_X` | INFERRED |
|  | 3 · `141da0750` · `Shutdown` | INFERRED |
|  | 4 · `141da08d0` · ready gate (`+0x70`, `+0xb8`, `+0xe0`) | INFERRED |
|  | 8 · `141da0910` · instance upload: `FUN_1400ca070` ×2 + `FUN_141cecd10` | INFERRED |
|  | 10 · `141da0ad0` · binds `this+0xd0` into target `this+0xe0` slot 3 | INFERRED |
|  | 11 · `141e083f0` · sets `this+0x64 = 1` and calls `FUN_1400c9fe0(manager, this+0x60)` | INFERRED |
|  | 13 · `141da0b10` · reset + `FUN_141e065a0` | INFERRED |
|  | 15 · `141da0c80` · reload (`FUN_141da0f10`) | INFERRED |
|  | 18 · `141da0cb0` · allocates **0x80f8** bytes, child vtable `0x145205638` | INFERRED |
|  | `this+0x8090 != 0`, `FUN_141f087a0(this)`, `iVar5 == cascade+4`, then calls | INFERRED |
|  | `this+0x80e0`. | INFERRED |
|  | `*(scene+0x28) & viewMask`, scans the 0x14-stride table at `scene+0x30..+0x38` for | INFERRED |
| 0x03 — `Renderer<0x03>` streets (vtable `0x1451fc400`, ctor inline, 0x68 bytes) | 0 · `141da4350` · deleting dtor | INFERRED |
|  | 2 · `141da43d0` · `Init`: loads `data/shaders/fx/street.fx` into `this+0x28`, owner tag `this+0x20` | INFERRED |
|  | 3 · `141da4440` · `Shutdown`: calls slot 13 and unregisters `this+0x28` | INFERRED |
|  | 12 · `141da44c0` · street visibility/LOD update: per node computes `fade = (limit - node+0x54)/node+0x58` for material modes 2/3/5 into `node+0x60`, then submits via `FUN_141dc5040(this, this+0x48, count, ...)` | INFERRED |
|  | 13 · `141da49a0` · reset | INFERRED |
|  | 18 · `141da49f0` · allocates a child with vtable `0x1451fa428` | INFERRED |
|  | 20 · `0x14566f6f8` · RTTI COL | INFERRED |
|  | `141dcb800` collects street segments into **6 buckets** at `this+0x48/+0x60/+0x78/+0x90/+0xa8/+0xc0` | INFERRED |
|  | (keyed by material class `node+0x50`, cutout bits, and LOD), then calls | INFERRED |
|  | selects the pipeline variant by bucket (`switch(param_3)`: 0/1/3 bind `node+0x78`, 4 binds | INFERRED |
|  | `node+0x80`, 5 binds `node+0x90`, 6 binds `node+0x78` then sets `param_3 = node[0x5c]+6`); | INFERRED |
|  | writes per-batch constants at `this+0x20..+0x40` (texture index, UV scale, fade); | INFERRED |
|  | for bucket 3 computes LOD fade `clamp((DAT_14550dd90 - dist)/DAT_14550dce0, 0, 1)` and | INFERRED |
|  | `clamp((DAT_14550dde8 - dist)/DAT_14550dd78, 0, 1)`; | INFERRED |
|  | per segment: binds `node+0x70` (and `node+0x88`), uploads a 0x24/0x40-byte constant block via | INFERRED |
| 0x04 — `Renderer<0x04>` decals (vtable `0x1451fcc90`, ctor inline, 0xa8 bytes) | 0 · `141d89990` · deleting dtor | INFERRED |
|  | 2 · `141d89a10` · `Init`: `data/shaders/include/constants_decal.fxh` | INFERRED |
|  | 3 · `141d89ad0` · `Shutdown` | INFERRED |
|  | 8 · `141d89b60` · `FUN_1400ca070` instance upload | INFERRED |
|  | 13 · `141d89c70` · reset (`FUN_1400c9fe0` + clear lists) | INFERRED |
|  | 18 · `141d89dc0` · allocates **0x4040** bytes, child vtable `0x1451ec960` | INFERRED |
|  | per-decal `cbDecal` row: `FUN_141cd0a70` writes 4×float4 (colour/alpha/clamp/height-fade + matrix rows); call sites `0x141cce5ea` (instanced) and `0x141cce2d5` (single); full lane decode in [`ANNO1800-03-CFG-OBJECT-CONFIG.md`](ANNO1800-03-CFG-OBJECT-CONFIG.md) §6.6 | CONFIRMED |
| 0x05 — **CClothRenderer** (vtable `0x1451fd108`, ctor inline, 0xe0 bytes) | **Correction to the inventory**: the `"rd3d::CClothRenderer::UpdateClothSimVertexSB"` literal | INFERRED |
|  | (`141d866a0` = `thunk_FUN_141d87840`). Renderer 0x0f never calls it. Renderer 0x05 is therefore | INFERRED |
|  | 0 · `141d86020` · deleting dtor | INFERRED |
|  | 3 · `141d861b0` · `Shutdown` | INFERRED |
|  | 8 · `141d863b0` · cloth simulation step: `FUN_141c91530`, `FUN_141d88020`, `FUN_141d88420`, `FUN_141e51d70`, `FUN_1443fce20` | INFERRED |
|  | 10 · `141d866b0` → `141d86740` · second sim stage | INFERRED |
|  | 13 · `141d86290` · reset | INFERRED |
|  | 18 · `141d866c0` · allocates **0x538** bytes, child vtable `0x1451f08b0` | INFERRED |
| 0x06 — `Renderer<0x06>` (vtable `0x1451fd2a0`, ctor inline, 0x20 bytes) | 0 · `141d846a0` · deleting dtor | INFERRED |
|  | 3 · `141d84700` · calls slot 13 and returns | INFERRED |
|  | 18 · `141d84710` · allocates **0x10** bytes, child vtable `0x1451f09e8` | INFERRED |
| 0x07 — `Renderer<0x07>` SSAO (vtable `0x1451fbd88`, ctor inline, 0x38 bytes) | 0 · `141da3c00` · deleting dtor | INFERRED |
|  | 2 · `141da3c70` · `Init`: `data/shaders/include/constants_ssao.fxh` | INFERRED |
|  | 3 · `141da3cf0` · `Shutdown` | INFERRED |
|  | 4 · `141da3dc0` · ready gate (`+0x28`, `+0x30`) | INFERRED |
|  | 15 · `141da3df0` · reload: `FUN_141da3ee0` + `FUN_141dc3db0` | INFERRED |
|  | 18 · `141da3e50` · allocates **0x3e8** bytes, child vtable `0x1451fa700` | INFERRED |
| 0x08 — `Renderer<0x08>` water (vtable `0x1451fb800`, ctor inline, 0xe8 bytes) | 9 · `141daa5b0` · advances the simulation clock: `this+0x40 += (deviceRefresh/DAT_14550df10)*DAT_14550d580` when no explicit pass. **No `.pdata` record** (leaf; slots 3, 4 and 9 all sit in the gap `0x1daa44a..0x1daa600`) — extent from flow, not from `.pdata`; see `docs/audit/CORRECTIONS-2026-11-13.md` §4 | INFERRED |
|  | **Water FFT simulation** `141d1a1b0` — requires `this+0x10/+0x128/+0x150`, the water manager | INFERRED |
|  | `DAT_1462bc658+0x28` and `DAT_1462bc748+0x90`. If the cascade list `+0x4658..+0x4660` is | INFERRED |
|  | non-empty it calls `FUN_141d18260(...)`, then binds `this+0x70` (wave-particle map) and | INFERRED |
|  | `ctx->vtable[0xc8](ctx, 0x10, 0x10, 1)`. Finally `FUN_141d185b0(water,1,...)` and | INFERRED |
|  | `FUN_141d185b0(water,0,...)` (the two propagation/assemble steps). | INFERRED |
|  | `DAT_1462bc5e8+0xf5` set, `this+0x190` set and the two buffers `this+0xd0/this+0xd8` | INFERRED |
|  | valid. Binds `this+0xf8/+0x100/+0x108/+0x110/+0x118` from the ping-pong pair selected by | INFERRED |
|  | `(this+0x194>>2)&3`, then `ctx->vtable[0xc8](ctx, 16, 16, 1)` per batch. | INFERRED |
| 0x09 — `Renderer<0x09>` inland water (vtable `0x1451fc978`, ctor inline, 0x38 bytes) | 15 · `141d8cee0` · reload (`FUN_141d8d020`) | INFERRED |
|  | `(this,1,3)` for the extra shoreline chunk when `DAT_1462bc7b0+0xe0` is set. | INFERRED |
|  | `141e42910` binds `DAT_1462bc748+0xa8/0xb0/0xb8/0xc0` to `this+0x28/+0x30/+0x38/+0x40`, then | INFERRED |
| 0x0a — **CParticleRenderer** (vtable `0x1451fcae8`, ctor `0x141d95f80`, 0x1a88 bytes) | 0 · `141d96380` · deleting dtor | INFERRED |
|  | 2 · `141d964a0` · `Init`: `data/shaders/include/constants_particle.fxh` + `FUN_141d96fd0`/`FUN_141d973f0` | INFERRED |
|  | 3 · `141d96620` · `Shutdown` | INFERRED |
|  | 8 · `141d96720` · particle simulation: `FUN_141d996f0` ×4, `FUN_141d97be0`, `FUN_141d97f20`, `FUN_141d98260` | INFERRED |
|  | 11 · `141d969c0` · `FUN_1400c9fe0` on the particle manager | INFERRED |
|  | 13 · `141d96b00` · reset | INFERRED |
|  | 18 · `141d96b80` · allocates **0x3100** bytes, child vtable `0x145206640` | INFERRED |
|  | 20 · `0x145670be8` · RTTI COL | INFERRED |
|  | `(texture, layer, sortKey)` at `this+0x30d8/+0x30e0/+0x30e4` and only rebinds when it changes. | INFERRED |
| 0x0b — `Renderer<0x0b>` sky (vtable `0x1451fbe50`, ctor inline, 0x140 bytes) | 0 · `141da2420` · deleting dtor | INFERRED |
|  | 2 · `141da2490` · `Init`: `data/shaders/include/constants_scattering.fxh` + `data/shaders/fx/sky.fx` | INFERRED |
|  | 3 · `141da2570` · `Shutdown` | INFERRED |
|  | 4 · `141da2640` · ready gate | INFERRED |
|  | 6 · `141da2680` · clears bit 0 of `this+0x13c` | INFERRED |
|  | 9 · `141da2690` · `FUN_1443fe4c0` | INFERRED |
|  | 11 · `141da2760` · **sky draw**: binds `this+0x28`, sets `this+0x13c · = 2`, `FUN_141cdd150(scene,0)` / `FUN_141db3080`, builds `this+0x78/+0x80` constants and draws | INFERRED |
|  | 13 · `141da2e10` · `FUN_141e0d200` | INFERRED |
|  | 18 · `141da2ea0` · allocates **0x10** bytes, child vtable `0x1451fa738` | INFERRED |
|  | `DAT_1462bc638+0x28`. It binds `this+0x18`/`this+0x20`, then per batch | INFERRED |
|  | `DAT_1462bc7d0+0x4d60+0x4cf9` is set it repeats with `ctx->vtable[0x98](ctx, 4)` (wireframe/ | INFERRED |
| 0x0c — `Renderer<0x0c>` copy/post (vtable `0x1451fc600`, ctor inline, 0x138 bytes) | 0 · `141d9e510` · deleting dtor | INFERRED |
|  | 2 · `141d9e580` · `Init`: `data/shaders/include/constants_posteffect.fxh` + `data/shaders/fx/copy.fx`; vertex format `P3f_T2f`, `PostEffectQuadVB` | INFERRED |
|  | 3 · `141d9eaf0` · `Shutdown` | INFERRED |
|  | 4 · `141d9ecd0` · ready gate (`+0x28`, `+0x30`) | INFERRED |
|  | 7 · `141d9ecf0` · trivial | INFERRED |
|  | 15 · `141d9edb0` · builds the post-effect enable mask at `this+0xf8` from `DAT_1462bc5e8+0x184..0x189` (bits 2,4,8,0x20,0x4000) | INFERRED |
|  | 18 · `141d9fdb0` · allocates **0x198** bytes, child vtable `0x145206370` | INFERRED |
|  | copies the resolved target; otherwise binds `this+0xf0` and calls | INFERRED |
|  | `FUN_141ee53d0(...)`; if quality > 0 it also runs the upscale path with | INFERRED |
|  | **Post-GUI Post Effects** `141ee66a0` — same chain with `FUN_141ee5680` and | INFERRED |
| 0x0d — `Renderer<0x0d>` ImGui (vtable `0x1451fca20`, ctor inline, 0x30 bytes) | 0 · `141d8c830` · deleting dtor | INFERRED |
|  | 2 · `141d8c890` · `Init`: `data/shaders/include/constants_gui.fxh` | INFERRED |
|  | 3 · `141d8a2a0` · `Shutdown` | INFERRED |
|  | 18 · `141d8c900` · child with vtable `0x145208e00` | INFERRED |
|  | `FUN_141c8b740(ctx)` / `FUN_141c8b7f0(ctx)`, calls `ctx->vtable[0x68](ctx, &param)` to fetch the | INFERRED |
|  | current ImGui draw data and `FUN_141e3d650(this)` to emit it. The second `ImGui` registration | INFERRED |
| 0x0e — `Renderer<0x0e>` light volumes / lens flare (vtable `0x1451fc890`, ctor inline, 0x178 bytes) | 0 · `141d8d090` · deleting dtor | INFERRED |
|  | 2 · `141d8d180` · `Init`: `data\shaders\fx\light.fx` + `data/graphics/effects/lens/lensflare.psd`; defines `NUM_LIGHT_CONSTANTS`, `CONSTANTS_PER_POINT_LIGHT`, `CONSTANTS_PER_POINT_LIGHT_LENSFLARE`, `CONSTANTS_PER_SPOT_LIGHT`, `CONSTANTS_PER_QUAD_LIGHT`, `CONSTANTS_PER_PROJECTOR_LIGHT` | INFERRED |
|  | 3 · `141d8d4a0` · `Shutdown` | INFERRED |
|  | 7 · `141d8d690` · resolution/scale for light volumes: `this+0x168 = (renderScale/…) * 2*width` using `FUN_141ee3200`, `FUN_144b9b450` | INFERRED |
|  | 9 · `141d8d7c0` · `FUN_141e45020` | INFERRED |
|  | 13 · `141d8d7f0` · `FUN_141ced200` ×5 + `FUN_140f03d80` ×2 (releases the 5 light-type buffers) | INFERRED |
|  | 18 · `141d8ef50` · allocates **0x1268** bytes, child vtable `0x145208c28` | INFERRED |
|  | and `DAT_1462bc6a0+0x28` non-null: for the 0x30-stride light array it calls | INFERRED |
|  | **Light Lens-Flares** `141e496a0` — skipped when `engine+0x310 & 0x20000020`; binds | INFERRED |
|  | `DAT_1462bc6a0+0x170` to `this+0x20`, builds a `3*count` vertex buffer, and draws the flare | INFERRED |
|  | quads with `ctx->vtable[0x98](ctx,count,0)` and `ctx->vtable[0xa0](ctx,4,0,count,...)`. | INFERRED |
|  | `(depth, 8, -1, 0)`, `ctx->vtable[0x210](ctx)`, then binds `this+0x78/+0x80/+0x88/+0x90/+0x98` | INFERRED |
| 0x0f — `Renderer<0x0f>` debug (vtable `0x1451fcd60`, ctor `0x141d887f0`, 0x150 bytes) | 0 · `141d889d0` · deleting dtor | INFERRED |
|  | 3 · `141d88ae0` · `Shutdown` (`FUN_141c431f0`) | INFERRED |
|  | 8 · `141d88c00` · `FUN_1400831e0` ×2 | INFERRED |
|  | 18 · `141d89530` · allocates **0x1a08** bytes, child vtable `0x1451ec580` | INFERRED |
|  | Passes: Debug = `141ccc3e0(this,0)` + `141ccc760(this,0)`; Transparent Debug = | INFERRED |
|  | `141ccc3e0(this,1)` + `141ccc760(this,1)` + `141ccd200`. | INFERRED |
|  | `this+0x1980 = (node[1]>>9)&1`, uploads a constant block via `FUN_141cf1e70(this+0x18,this+0x10)` | INFERRED |
|  | `this+0x1928..0x1984` and calls `ctx->vtable[0x98](ctx, count, 0)` or | INFERRED |
| 0x10 — `Renderer<0x10>` ghost (vtable `0x1451fce28`, ctor inline, 0x1c0 bytes) | 0 · `141d8bdc0` · deleting dtor | INFERRED |
|  | 2 · `141d8be80` · `Init`: `data/shaders/include/constants_ghost.fxh` | INFERRED |
|  | 3 · `141d8bef0` · `Shutdown` | INFERRED |
|  | 13 · `141d8bf60` · `FUN_141e112e0` | INFERRED |
|  | 18 · `141d8c2d0` · allocates **0x128** bytes, child vtable `0x145208cd8` | INFERRED |
|  | Ghost Shadows = `141e3b250(this,0xe)(this,3)(this,0x13)`, Opaque Ghost = | INFERRED |
|  | `141e3b250(this,0xd)(this,2)`, Ghost Transparent = `141e3b140`, which calls | INFERRED |
|  | `141e3b250(this,id)` for the 19 category ids | INFERRED |
|  | `{0xf,6,0,1,7,5,8,9,10,0xc,0xb,0x10,0x11,0x12,0x14,0x16,0x15,0x17,0x18}`. | INFERRED |
|  | calls `FUN_141f13300(&key,...)` and then `FUN_141e3b350(this, node, key, scene, category)`, | INFERRED |
| 0x11 — **CPhoenixRenderer** (vtable `0x1451fc4f0`, ctor `0x141d99810`, 0x440 bytes) | `./Logs/PhoenixRendererDumps/<PHOENIXDUMP>`, and its deleting destructor | INFERRED |
|  | (`141d99bd0`) calls `operator delete(this, 0x440)` — the size recorded for renderer 0x11. | INFERRED |
|  | 2 · `141d99f50` · `Init`: phoenix GUI constant buffer (see above) | INFERRED |
|  | 3 · `141d9a0c0` · `Shutdown`: releases the CB, clears the node list, `FUN_1402c05c0(this+0x30)` | INFERRED |
|  | 13 · `141d9a150` · flush/dump | INFERRED |
|  | 18 · `141d9cc80` · allocates **0xc00** bytes, child vtable `0x145206608` | INFERRED |
|  | `slot 13` (`141d9a150`) drains the command list at `this+0xc8..+0xd0`; command ids 2/3/4/5/6/7/9/0xb/0xd/0xf/0x11/0x13/0x15/0x17/0x19 each append a typed node to one of 15 vectors at | INFERRED |
|  | then resets the matrix constants and, if `this+0x430`, writes a `PHOENIXDUMP` file | INFERRED |
|  | case 2 draws a sprite batch (`ctx->vtable[0x98]` / `[0xa8]` after `FUN_141ee2640` + | INFERRED |
|  | `FUN_141ee2750`), case 3 uploads four vertex arrays, case 4 binds | INFERRED |
| 0x12 — `Renderer<0x12>` physics (vtable `0x1451fc6d8`, ctor inline, 0x80 bytes) | 0 · `141d9e270` · deleting dtor | INFERRED |
|  | 2 · `141d9e2e0` · `thunk_FUN_14f97fa80` — **unresolved** (jump into `0x14f9xxxxx`) | OPEN |
|  | 3 · `141d9e350` · `Shutdown` (`FUN_1400c9b40`) | INFERRED |
|  | 13 · `141d9e390` · `FUN_1400c9fe0` | INFERRED |
|  | 18 · `141d9e4b0` · child vtable `0x145206338` | INFERRED |
|  | Physics Shadow = `141ee2ea0` → `141ee2ff0(this,2)`, Physics = `141ee2f10` → `(this,1)`, | INFERRED |
|  | Transparent Physics = `141ee2f80` → `(this,8)`. `141ee2ff0` sets | INFERRED |
|  | `this+0x18 = FUN_141d95570(mode) - 1`, matches the same `(entry+4 & viewMask) && entry+8 == mode` | INFERRED |
| 0x13 — `Renderer<0x13>` borderline (vtable `0x1451fd1d8`, ctor inline, 0xf8 bytes) | 0 · `141d84790` · deleting dtor | INFERRED |
|  | 2 · `141d84940` · `Init`: `data/shaders/fx/borderline.fx` + `MAX_INTERSECTING_CIRCLES`, `NUM_INTERSECTION_AREA_CONSTANTS`, `CONSTANTS_PER_INTERSECTION_AREA` | INFERRED |
|  | 3 · `141d84b10` · `Shutdown` | INFERRED |
|  | 8 · `141d84db0` · reset: clears `this+0xe4`, `FUN_141d858c0`, `FUN_141d85a90` | INFERRED |
|  | 9 · `141d84de0` · builds the border geometry (`FUN_141d828e0`, `FUN_141e06630`, `FUN_141e68d40`) | INFERRED |
|  | 11 · `141d850b0` · `FUN_1400c9fe0`, `FUN_141c76120`, `FUN_141d85c60` | INFERRED |
|  | 13 · `141d84bc0` · `FUN_141c758b0` | INFERRED |
|  | 18 · `141d85580` · allocates **0x350** bytes, child vtable `0x1451f0980` | INFERRED |
| 0x14 — `Renderer<0x14>` arrows / misc (vtable `0x1451fc7c8`, ctor `0x141d90530`, 0x200 bytes) | 2 · `141d90840` · `Init`: `data/shaders/fx/misc_arrow.fx` + `data/shaders/fx/misc.fx`; `PointArrowIB`, `TerrainLineVB`, `TerrainLineIB`, `BuildGridVB`, `BuildGridStagingTex`; `NUM_GRID_HIGHLIGHT_CONSTANTS`, `NUM_WIRELINE_VERTEX_CONSTANTS`, `CONSTANTS_PER_BUILD_GRID`, `MAX_BUILD_GRID_CONSTANTS`, `CONSTANTS_PER_BUILD_GRID_STYLE`, `NUM_BUILD_GRID_STYLE_CONSTANTS`, `TERRAIN_LINE_SUBDIVISION_LENGTH` | INFERRED |
|  | 3 · `141d91b60` · `Shutdown` (`FUN_141c431f0`) | INFERRED |
|  | 9 · `141d91cd0` · `FUN_141d925b0(this)` then `FUN_141d92a40(this)` (= `CMiscRenderer::UpdateDecalOutlines` — shared decal-outline update) | INFERRED |
|  | 13 · `141d91e70` · reset | INFERRED |
|  | 18 · `141d921f0` · allocates **0x1d38** bytes, child vtable `0x145206ab0` | INFERRED |
|  | `141ed1380` walks the arrow list at `DAT_1462bc698+0xd0`, writes a 0x1000-byte constant block | INFERRED |
|  | `141ed0cd0` binds `this+0x88`, uploads grid constants and issues | INFERRED |
|  | **Misc (Arrows etc.)** = `141ecf6c0`: per batch `ctx->vtable[0x98](ctx,count)` then | INFERRED |
|  | `FUN_141ed19d0`, `FUN_141ed29d0`, `FUN_141ed02f0`, `FUN_141ed1680` (the four misc overlay | INFERRED |
| 0x15 — `Renderer<0x15>` environment / cloud (vtable `0x1451fd010`, ctor inline, 0xa0 bytes) | 0 · `141d8a450` · deleting dtor | INFERRED |
|  | 2 · `141d8a4d0` · `Init`: `data/shaders/fx/environment.fx`; `SNOW_CELL_SIZE/EXTENDS`, `RAIN_CELL_SIZE/EXTENDS`, `DEBRIS_CELL_SIZE/EXTENDS`, `NUM_FOG_CONSTANTS`, `NUM_SCATTERING_VOLUME_CONSTANTS`, `CONSTANTS_PER_FOG_INSTANCE`, `CONSTANTS_PER_SCATTERING_VOLUME`, `POLLUTION_MAP_RESOLUTION`, `DOWNSAMPLE_FACTOR`, `RT_DOWNSAMPLED_NORMALS`, `RT_DOWNSAMPLED_DEPTH`, `RT_SCATTERING_VOLUME`; shared scattering-volume VB/IB | INFERRED |
|  | 3 · `141d8b9a0` · `Shutdown` (`FUN_141e0a0f0`) | INFERRED |
|  | 9 · `141d8ba60` · `FUN_144c0af48` | INFERRED |
|  | 12 · `141d8bb90` · flips parity `this+0x58 = (this+0x58 - 1) & 1` (double-buffered volume) | INFERRED |
|  | 13 · `141d8bbb0` · children stage C, then reset `+0x80/+0x98` | INFERRED |
|  | 18 · `141d8bc10` · allocates **0x61b8** bytes, child vtable `0x145209230` | INFERRED |
|  | **Transparent Environment** `141e32790` — binds `this+0x58/+0x60` and the downsampled | INFERRED |
|  | normals/depth `+0x70/+0x78/+0x80`, marker `FUN_141d9ef70(...,6)`, `FUN_141e35010(this)`, | INFERRED |
|  | `141e33860` (scattering volume: 4×4×4 ray-march loop, `ctx->vtable[0x98](ctx,1000,0)`), | INFERRED |
|  | `141e33e60` (cloud/rain layer: `ctx->vtable[0x98](ctx,4)` and `(ctx,48000,0)`), | INFERRED |
|  | `141e34290` (debris: `ctx->vtable[0x98](ctx,0x40)`), | INFERRED |
| 0x16 — `Renderer<0x16>` underwater (vtable `0x1451fc290`, ctor inline, 0xe8 bytes) | 0 · `141da71f0` · deleting dtor | INFERRED |
|  | 2 · `141da7280` · `Init`: `data/shaders/fx/underwater.fx` + `NUM_UNDERWATER_NODE_CONSTANTS`, `UNDERWATER_CHUNK_SIZE`, `UNDERWATER_MIN_HEIGHT`, `UNDERWATER_MAX_HEIGHT` | INFERRED |
|  | 3 · `141da74a0` · `Shutdown` (`FUN_141e0d6e0`, `FUN_141e0d740`) | INFERRED |
|  | 9 · `141da7530` · `FUN_141ded070` | INFERRED |
|  | 13 · `141da7670` · reset | INFERRED |
|  | 18 · `141da7750` · allocates **0x2068** bytes, child vtable `0x1451fa240` | INFERRED |
|  | `141def770` (Underwater): for each of the two view lists (`this+0x88` and `scene+0xb8`) it binds | INFERRED |
| 0x17 — `Renderer<0x17>` undiscovered (vtable `0x1451fc1a0`, ctor inline, 0x40b0 bytes) | 0 · `141da8a20` · deleting dtor | INFERRED |
|  | 2 · `141da8aa0` · `Init`: `data/shaders/fx/undiscovered.fx` + `data/shaders/fx/undiscovered_blur.fx`; `NUM_UNDISCOVERED_NODE_CONSTANTS`, `NUM_UNDISCOVERED_BLUR_CHUNK_CONSTANTS`, `UNDISCOVERED_CHUNK_SIZE` | INFERRED |
|  | 3 · `141da93a0` · `Shutdown` | INFERRED |
|  | 4 · `141da94b0` · ready gate (`+0x30`, `+0x38`) | INFERRED |
|  | 9 · `141da94d0` · `FUN_141df0e80`, `FUN_141df1f30`, `FUN_141e14a80`, `FUN_144c0b370` ×8 | INFERRED |
|  | 13 · `141da9930` · reset | INFERRED |
|  | 18 · `141da9d00` · allocates **0x2040** bytes, child vtable `0x1451fa1d8` | INFERRED |
|  | `DAT_1462bc640+0x4058..+0x4060`. Per 16-byte entry it builds a 0x2020-byte constant block | INFERRED |
| 0x18 — `Renderer<0x18>` SDSM (vtable `0x1451fbf50`, ctor inline, 0xc0 bytes) | `DAT_1462bc718->vtable[1]()` true, `shadow+0x204 == 4` (4 cascades), a live view and | INFERRED |
|  | The cascade constant block includes the light-space matrix `FUN_141fb18e0(...)` and a | INFERRED |
|  | depth-bias term computed from the cascade's near/far and `DAT_14550e138`, `DAT_14550d7c8`, | INFERRED |
|  | `DAT_14550d600`, `DAT_14550d7fc`. | INFERRED |
|  | `141dc1d30` (Copy Depth After Transparent): clears `cascadeDepth` slot 0x13 and `sceneDepth` | INFERRED |
| 0x19 — `Renderer<0x19>` distance cluster (vtable `0x1451fcef0`, ctor inline, 0x50 bytes) | 0 · `141d8a070` · deleting dtor | INFERRED |
|  | 2 · `141d8a0f0` · `Init`: `data/shaders/fx/distance_cluster.fx` + `DCLUSTER_ATLAS_WIDTH`, `DCLUSTER_ATLAS_HEIGHT`, `DCLUSTER_ATLAS_PARTITION_SIZE` | INFERRED |
|  | 13 · `141d8a310` · reset | INFERRED |
|  | 18 · `141d8a350` · child with vtable `0x1451ebfb0` | INFERRED |
|  | `141cd48a0` (Distance Cluster): requires a live scene at `DAT_1462bc6d8+0x30`. It binds | INFERRED |
|  | `DAT_1462bc788+0x170/+0x90/+0x98` to `this+0x20/+0x28/+0x30`, then per batch binds | INFERRED |
|  | `node+0x38`/`node+0x40`, writes a 0x50-byte constant block at `this+0x38..+0x48` and issues | INFERRED |
| 5. Cross-cutting findings | `rd3d::<Class>::<Method>` string, so no further method names can be recovered this way. | INFERRED |
|  | drawFn)` (models) and `FUN_141f1ffb0(...)` (props) both match | INFERRED |
|  | walk the map bucket at `scene+0x48`. The `categoryMask` constants in section 4 are the only | INFERRED |
| 6. NOT FOUND | The draw-list entry type consumed by `FUN_141dc4680` · it calls `entry->vtable[0x28](entry,0xff,1,0,0)` and then dispatches; the entry class is outside the renderer vtables | INFERRED |
| 7. Reproduction | Log lines are prefixed `... Decomp.java> ` on the first line of each `println`; strip the | INFERRED |
| BSim similarity pass | Can BSim name any of the 22 unnamed renderers from the 4 named ones? · **No.** No unknown renderer is a duplicate or second instance of `CMiscRenderer` / `CClothRenderer` / `CParticleRenderer` / `CPhoenixRenderer`. The strongest anchor pair is 0x04↔0x05 at 0.970 / 0.950 on two slots — and the decompiler shows it is the same algorithm over *different struct offsets*, i.e. two different classes. | INFERRED |
|  | Can BSim name them from the 5,592 log-string-named functions elsewhere in the binary? · **No.** Best score from any renderer/pass method to any named function outside these 39 classes is **0.577**; **zero** matches ≥ 0.70. | INFERRED |
| B.1 Route taken, and what it cost | Ghidra 12.2 ships `BSimH2FileDBConnectionManager` + `h2-2.2.220.jar`, and the `bsim` tool / the | INFERRED |
|  | shipped `AddProgramToH2BSimDatabaseScript` use exactly that path; I drove the same API from | INFERRED |
|  | PyGhidra (`CreateDatabase` → `GenSignatures.scanFunctions` → `InsertRequest` → `QueryNearest`). | INFERRED |
|  | database · `%TEMP%\opencode\annore\bsim\anno_corpus2.mv.db` (6.8 MB) | tooling |
|  | template · `medium_64`, `trackcallgraph = true` | INFERRED |
|  | corpus contents · 5,592 functions named from the engine's own log strings (`namescan`) + 255 functions reachable from the 39 vtables + 917 depth-1 callers/callees of those | INFERRED |
|  | query · `QueryNearest`, `max=600`, `thresh=0.45`, `signifthresh=0.0`, **0.3 s**; 252 bases returned matches, 229 of them above BSim's own self-significance floor of 15 | INFERRED |
|  | **Why not the whole binary.** A calibration run (`bsim_timing.py`, first 400 functions with bodies) | tooling |
|  | bodies (`stats_final.log`), so a full-binary ingest is **≈ 12.6 h** at the observed rate. That was | INFERRED |
|  | 2. value — that corpus is 98 % `FUN_…`, so a match to "some unnamed function at `0x141da1234`" | INFERRED |
|  | **70 vtable slots had no `Function`** (e.g. `0x141d8bda0` = renderer 0x00 slot 1, `0x141dabc40` = | INFERRED |
|  | pass 0 slot 3, `0x141dad210` = pass 4..7 slot 8). `GenSignatures` silently skips those, which would | INFERRED |
|  | have left a third of the slots unanalysed. I created them with `CreateFunctionCmd` in | INFERRED |
| B.2 What the slots are — required to read any score | 0 · scalar-deleting destructor · `0x141d99bd0` (0x11), `0x141dabbd0` (pass 0) — installs the vtable in the dtor | INFERRED |
|  | 1 · small engine-facing initialiser; every copy starts `MOV RCX,[0x1462d7748]` (the engine singleton) · `0x141d8bda0` (0x00 and 0x10 share it), `0x141da4c90` (0x01), `0x141d9e250` (0x12) | INFERRED |
|  | 2 · per-renderer, 142–360 B · `0x141da4f80` (0x01), `0x141d99f50` (0x11) | INFERRED |
|  | 3 · per-renderer · `0x141da5010` (0x01) | INFERRED |
|  | 4 · `MOV AL,1; RET` at `0x14006b010` in **17 of 26** (an `IsEnabled` that defaults to true); 9 other renderers have their own body, e.g. `0x141da08d0` (0x02) · bytes at each address | INFERRED |
|  | 11 · `0x141da1a20` in **17 of 26**; `0x141e083f0` (`CMP byte [RCX+0x64],0`) in 0x02/0x04/0x05/0x12; 5 other bodies · bytes at both addresses | INFERRED |
|  | 13 · **execute the pass list**: iterates `this+0x8..+0x10` and calls `pass->vtable[0x28]` · `0x141d89c70` (0x04), `0x141d86290` (0x05) — see §B.4 | INFERRED |
|  | 14,15 · `XOR EAX,EAX; RET` at `0x140068c00` · again a wrong symbol: `?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ` is a 3-byte `xor eax,eax; ret` | INFERRED |
|  | 18 · child-object factory: `alloc(n)`, install child vtable, call `child->vtable[1]()` · `0x141d84710` (0x06), `0x141da2ea0` (0x0b) | INFERRED |
|  | 20 · present in only **5** of the 26 vtables; `LEA RAX,[RCX+0x68]` (`0x140a512e0`, 0x12), `LEA RAX,[RCX+0x70]` (`0x141d948f0`, 0x00), `0x14020bc40` (0x02/0x04/0x05) · bytes at each address | INFERRED |
|  | 8 · **`GetPassId()`** — a 6–7 byte constant getter, or a field read for the multi-instance class (§B.5) | INFERRED |
| B.3 Cross-class matches, strongest real scores | 0x00 · **CMiscRenderer** · s13 → 0x04 s13, **0.958**; s18 → 0x0a s18, **0.931** | INFERRED |
|  | 0x01 ·  · s18 → 0x09 s18, **0.915**; s3 → 0x0f s3, 0.862 | INFERRED |
|  | 0x02 ·  · s3 → 0x17 s3, 0.880; s18 → 0x07 s18, 0.853; s13 → 0x05 s13, 0.825 | INFERRED |
|  | 0x03 ·  · s2 → 0x0f s2, **1.000**; s18 → 0x0d s18, 0.930; s13 → 0x15 s13, 0.927 | INFERRED |
|  | 0x04 ·  · s13 → 0x05 s13, **0.970**; s18 → 0x05 s18, **0.950**; s3 → 0x09 s3, 0.818 | INFERRED |
|  | 0x05 · **CClothRenderer** · s13 → 0x12 s13, **1.000**; s18 → 0x04 s18, **0.950**; s3 → 0x0a s3, 0.731 | INFERRED |
|  | 0x06 ·  · s18 → 0x0b s18, **1.000**; s13 → 0x03 s13, 0.908 | INFERRED |
|  | 0x07 ·  · s13 → 0x03 s13, 0.908; s18 → 0x04 s18, 0.898; s3 → 0x08 s3, 0.881 | INFERRED |
|  | 0x08 ·  · s13 → 0x03 s13, 0.908; s3 → 0x0f s3, 0.901; s18 → 0x02 s18, 0.802 | INFERRED |
|  | 0x09 ·  · s18 → 0x19 s18, **0.973**; s13 → 0x03 s13, 0.908; s3 → 0x16 s3, 0.848 | INFERRED |
|  | 0x0b ·  · s18 → 0x06 s18, **1.000**; s3 → 0x07 s3, 0.865; s2 → 0x09 s2, 0.752 | INFERRED |
|  | 0x0c ·  · s13 → 0x03 s13, 0.908; s18 → 0x0a s18, 0.804; s3 → 0x02 s3, 0.759 | INFERRED |
|  | 0x0e ·  · s18 → 0x10 s18, **1.000**; s2 → 0x16 s2, 0.727 | INFERRED |
|  | 0x10 ·  · s2 → 0x0f s2, **1.000**; s18 → 0x0e s18, **1.000**; s3 → 0x16 s3, 0.814 | INFERRED |
|  | 0x11 · **CPhoenixRenderer** · s3 → 0x09 s3, 0.775; s18 → 0x0a s18, 0.761; s2 → 0x13 s2, 0.733 | INFERRED |
|  | 0x12 ·  · s13 → 0x05 s13, **1.000**; s18 → 0x19 s18, 0.724 | INFERRED |
|  | 0x13 ·  · s18 → 0x10 s18, 0.826; s2 → 0x11 s2, 0.733; s3 → 0x05 s3, 0.720 | INFERRED |
|  | 0x14 ·  · s18 → 0x00 s18, 0.812; s3 → 0x02 s3, 0.748 | INFERRED |
|  | 0x15 ·  · s13 → 0x03 s13, 0.927; s3 → 0x18 s3, 0.859; s18 → 0x0a s18, 0.797 | INFERRED |
|  | 0x18 ·  · s18 → 0x10 s18, **1.000**; s3 → 0x15 s3, 0.859; s13 → 0x03 s13, 0.749 | INFERRED |
|  | 0x19 ·  · s3 → 0x10 s3, **1.000**; s18 → 0x09 s18, **0.973**; s2 → 0x16 s2, 0.676 | INFERRED |
|  | 0 · — (below 0.50) · — (0.453) | INFERRED |
|  | 3 · **1.000 → pass 11 s5** · 0.815 → pass 2 s6 | INFERRED |
|  | **4..7** · **— (no match at all)** · **0.842 → pass 2 s6** | INFERRED |
|  | 8 · — · 0.782 → pass 2 s6 | INFERRED |
|  | 9 · 0.714 → pass 3 s5 · 0.863 → pass 2 s6 | INFERRED |
|  | 10 · — (0.491) · 0.640 → pass 11 s6 | INFERRED |
|  | 13 · 0.623 → pass 18 s5 · — (0.453) | INFERRED |
| B.4 Can an unknown renderer be identified from the 4 named ones? No. | CMiscRenderer (0x00, `0x1451fcbe0`) · 0x04 s13 0.958 · 0x0a s18 0.931 · 0x12 s13 0.928 · 0x05 s13 0.928 · 0x02 s18 0.846 · 0x14 s18 0.812 | INFERRED |
|  | CClothRenderer (0x05, `0x1451fd108`) · 0x12 s13 **1.000** · 0x04 s13 **0.970** + s18 **0.950** · 0x00 s13 0.928 · 0x0e/0x10/0x16/0x17/0x18 s18 0.869 · 0x02 s13 0.825 | INFERRED |
|  | per-node list cleared · `node+0x30 .. node+0x38` (`plVar4[6]/[7]`) · `node+0x38 .. node+0x40` (`plVar4[7]/[8]`) | INFERRED |
|  | trailing vectors cleared · `this+0x78..+0x80` **and** `this+0x90..+0x98` · `this+0x78..+0x80` only | INFERRED |
| B.5 Passes 4..7 — confirmed: one class, four instances | BSim alone could only say "these four share vtable `0x1451fbbd8`, and their methods are one code set | INFERRED |
|  | `0x141dad22f  LEA RAX,[0x1451fbbd8]  MOV [RCX],RAX   in FUN_141dad220  (constructor)` | INFERRED |
|  | `0x141dad2a4  LEA RAX,[0x1451fbbd8]  MOV [RCX],RAX   in FUN_141dad290  (destructor)` | INFERRED |
|  | `FUN_141dad300` (vtable slot 1 of the 4..7 class) is called by the factory with the pass index: | INFERRED |
|  | In-memory BSim over all 16 pass classes puts 12 and 17 at 0.05–0.32 similarity to everything else — | INFERRED |
| B.6 "Elsewhere in the binary" — negative result | `0x141d9e4b0` (0x12 slot 18) · `0x141fdcd70 antlr3CommonTokenStreamSourceNew` · 0.577 | INFERRED |
|  | `0x141dab5a0` (pass base slot 2) · `0x14403d000 Reporter__RegisterCrashHandler__…` · 0.542 | INFERRED |
|  | `0x141da0ad0` (0x02 slot 10) · `0x14403d000 Reporter__RegisterCrashHandler__…` · 0.540 | INFERRED |
|  | `0x141d94490` (0x00 slot 10) · `0x14403d000 Reporter__RegisterCrashHandler__…` · 0.540 | INFERRED |
|  | `0x141d8a350`, `0x141d8cf00`, `0x141da49f0`, `0x141da6340`, `0x141d8c900` · `0x141fdcd70 antlr3CommonTokenStreamSourceNew` · 0.508–0.528 | INFERRED |
|  | (`antlr3…`, `Reporter__RegisterCrashHandler`, `__crt_strtox…`) attached to engine code — the same | INFERRED |
| B.8 Reproduction | Scripts and raw outputs live in `%TEMP%\opencode\annore`: `bsim_final.log`, `bsim_matrix4.log`, | tooling |
|  | `bsim_tables.md`, `bsim_passmem.log`, `bsim_matches2.json`, `bsim_build2.log`. | INFERRED |

### 8.E2 Evidence — vtables (source `anno1800/reference/testings/RD3D-VTABLES.md`)

| topic | fact / evidence | label |
|---|---|---|
| How these tables were produced | memory block is flagged `DATA/COL` and ends the table: MSVC x64 emits the RTTI | INFERRED |
| CRITICAL CORRECTION: `0x1451f1968` is **not** `CRenderEngine` | object, and the last field it touches is `+0x1b4`, exactly inside a 0x1b8 allocation. | INFERRED |
|  | 3. `FUN_141c352e0` (vtable slot 6) parses `"EngineSettings"`, `"ViewDistance"` and | INFERRED |
|  | 4. The real engine object is **0x410 bytes** and is built by `FUN_141c376e0` | INFERRED |
|  | stored to `0x1462bc600`). The shipped `engine.ini` says `"DeviceType": "DX12"` and the | INFERRED |
| CRenderEngine slot semantics | implementations differ (variant 0 implementations live at `0x141d1d0xx`, variant 1 at | INFERRED |
|  | `0x141d37xxx`). | INFERRED |
|  | 0 · 0x00 · scalar deleting destructor · `FUN_141d1d020` sets `*this = 0x1451f5638`, calls `FUN_141c40500` (release) + `FUN_141c37ab0` (dtor body), frees 0x410 | INFERRED |
|  | 2 · 0x10 · `ExecutePassList(passObject)` · `FUN_141c42170` walks the pass's 0x20-byte render records and invokes each callback | INFERRED |
|  | 5 · 0x28 · `CreateDevice()` / device init · `CRenderEngine::Create` calls it right after the settings load; `0x141d1d070` allocates 0x300 and ctor `0x141d1fa40` | INFERRED |
|  | 8 · 0x40 · `CreateSession()` · `0x141d1d480` allocates 0x48, vtable `0x1451f40b0` | INFERRED |
|  | 9 · 0x48 · `CreateAuxObject()` · `0x141d1d4d0` allocates 8 bytes, vtable `0x1451f4c50` | INFERRED |
| CEngineSettings slot semantics (`0x1451f1968`, 15 slots) | 6 · 0x30 · `0x141c35560` · `LoadFromXML(document)` → parses `<EngineSettings>` via `0x141c352e0` · reads `param_2+0x38/0x41` (XML doc), calls `FUN_141c352e0` | INFERRED |
|  | 11 · 0x58 · `0x141c356d0` · `Apply(device)` — applies settings to the device, calls `0x141c42600` · calls vtable+0x30 then `FUN_141c42600(DAT_1462d7748, this+8, -3)` | INFERRED |
|  | 12,14 · 0x60,0x70 · `AK::WriteBytesCount::Reserve` · trivial stubs · — | INFERRED |
| 0x1451fbff8 - rd3d::CRendererBase (primary base vtable of all 26 renderers) | 3 · 0x18 · 0x141d84700 · ? | INFERRED |
| 0x1451fcbe0 - renderer[0x00] - CMiscRenderer | 4 · 0x20 · 0x141d93f50 · ? | INFERRED |
| 0x1451fc0f0 - renderer[0x02] - model renderer | 1 · 0x8 · 0x141d82980 · ? | INFERRED |
| 0x1451fc400 - renderer[0x03] - street renderer | 1 · 0x8 · 0x141da4230 · ? | INFERRED |
| 0x1451fcc90 - renderer[0x04] - decal renderer | 1 · 0x8 · 0x141d89970 · ? | INFERRED |
| 0x1451fd108 - renderer[0x05] - cloth-shadow/reflection renderer | 1 · 0x8 · 0x141d86000 · ? | INFERRED |
|  | 10 · 0x50 · 0x141d866b0 · ? | INFERRED |
| 0x1451fbd88 - renderer[0x07] - SSAO renderer | 3 · 0x18 · 0x141da3cf0 · ? | INFERRED |
|  | 4 · 0x20 · 0x141da3dc0 · ? | INFERRED |
| 0x1451fb800 - renderer[0x08] - water FFT / physical waves compute renderer | 1 · 0x8 · 0x141daa1e0 · ? | INFERRED |
|  | 3 · 0x18 · 0x141daa450 · ? | INFERRED |
|  | 4 · 0x20 · 0x141daa570 · ? | INFERRED |
| 0x1451fc978 - renderer[0x09] - inland-water SSR renderer | 1 · 0x8 · 0x141d8cd10 · ? | INFERRED |
|  | 3 · 0x18 · 0x141d8ce30 · ? | INFERRED |
| 0x1451fcae8 - renderer[0x0a] - CParticleRenderer | 1 · 0x8 · 0x141d95f60 · ? | INFERRED |
| 0x1451fbe50 - renderer[0x0b] | 1 · 0x8 · 0x141da2400 · ? | INFERRED |
|  | 3 · 0x18 · 0x141da2570 · ? | INFERRED |
|  | 4 · 0x20 · 0x141da2640 · ? | INFERRED |
|  | 6 · 0x30 · 0x141da2680 · ? | INFERRED |
| 0x1451fc600 - renderer[0x0c] | 4 · 0x20 · 0x141d9ecd0 · ? | INFERRED |
| 0x1451fca20 - renderer[0x0d] | 1 · 0x8 · 0x141d0b8f0 · ? | INFERRED |
|  | 3 · 0x18 · 0x141d8a2a0 · ? | INFERRED |
| 0x1451fc890 - renderer[0x0e] | 9 · 0x48 · 0x141d8d7c0 · ? | INFERRED |
| 0x1451fce28 - renderer[0x10] - ghost renderer | 3 · 0x18 · 0x141d8bef0 · ? | INFERRED |
| 0x1451fc4f0 - renderer[0x11] | 3 · 0x18 · 0x141d9a0c0 · ? | INFERRED |
| 0x1451fc6d8 - renderer[0x12] - physics renderer | 2 · 0x10 · 0x141d9e2e0 · ? | INFERRED |
| 0x1451fd010 - renderer[0x15] | 4 · 0x20 · 0x141d8ba40 · ? | INFERRED |
|  | 12 · 0x60 · 0x141d8bb90 · ? | INFERRED |
| 0x1451fc290 - renderer[0x16] | 1 · 0x8 · 0x141da71d0 · ? | INFERRED |
| 0x1451fc1a0 - renderer[0x17] | 1 · 0x8 · 0x141da8a00 · ? | INFERRED |
|  | 4 · 0x20 · 0x141da94b0 · ? | INFERRED |
| 0x1451fcef0 - renderer[0x19] | 1 · 0x8 · 0x141d8a050 · ? | INFERRED |
|  | 13 · 0x68 · 0x141d8a310 · ? | INFERRED |
| 0x1451f4990 - manager[0x00] | 3 · 0x18 · 0x141d2d140 · ? | INFERRED |
|  | 4 · 0x20 · 0x141d2d160 · ? | INFERRED |
|  | 6 · 0x30 · 0x141d2d170 · ? | INFERRED |
|  | 7 · 0x38 · 0x141d2d180 · ? | INFERRED |
|  | 9 · 0x48 · 0x141d2d190 · ? | INFERRED |
|  | 12 · 0x60 · 0x141d2d1a0 · ? | INFERRED |
|  | 13 · 0x68 · 0x141d2d1b0 · ? | INFERRED |
|  | 18 · 0x90 · 0x141d2d1c0 · ? | INFERRED |
|  | 22 · 0xb0 · 0x141d2d380 · ? | INFERRED |
|  | 25 · 0xc8 · 0x141d2d390 · ? | INFERRED |
| 0x1451f4ca8 - manager[0x03] | 2 · 0x10 · 0x141d2ef70 · ? | INFERRED |
|  | 3 · 0x18 · 0x141d2ef90 · ? | INFERRED |
|  | 7 · 0x38 · 0x141ebbce0 · ? | INFERRED |
|  | 14 · 0x70 · 0x141ebc2a0 · ? | INFERRED |
|  | 19 · 0x98 · 0x141d2f200 · ? | INFERRED |
|  | 25 · 0xc8 · 0x141d2faf0 · ? | INFERRED |
| 0x1451f4648 - manager[0x04] | 3 · 0x18 · 0x141d2d9e0 · ? | INFERRED |
| 0x1451f4730 - manager[0x05] | 23 · 0xb8 · 0x141d2d760 · ? | INFERRED |
| 0x1451f48e8 - manager[0x06] | 5 · 0x28 · 0x141e67030 · ? | INFERRED |
| 0x145208698 - manager[0x0a] | 12 · 0x60 · 0x141e4ddc0 · ? | INFERRED |
| 0x1452080b8 - manager[0x12] | 3 · 0x18 · 0x141e753a0 · ? | INFERRED |
|  | 8 · 0x40 · 0x141e75410 · ? | INFERRED |
| 0x145206ea8 - manager[0x16] | 5 · 0x28 · 0x141eafe10 · ? | INFERRED |
| 0x145206f40 - manager[0x18] | 8 · 0x40 · 0x141eafb80 · ? | INFERRED |
| 0x145207eb0 - manager[0x1c] | 5 · 0x28 · 0x141e77170 · ? | INFERRED |
| 0x145206678 - manager[0x21] | 5 · 0x28 · 0x141e9e380 · ? | INFERRED |
| 0x1451f4830 - manager[0x26] | 12 · 0x60 · 0x141e760c0 · ? | INFERRED |
|  | 14 · 0x70 · 0x141e76860 · ? | INFERRED |
|  | 18 · 0x90 · 0x141d2d630 · ? | INFERRED |
|  | 19 · 0x98 · 0x141d2d640 · ? | INFERRED |

### 8.E3 Evidence — rd3d classes, shaders, Python (source `anno1800/archive/testings/RD3D-CLASSES.md`)

| topic | fact / evidence | label |
|---|---|---|
| First: is the Ghidra setup correct? | `ProgInfo.java` on the existing project reports the right executable, path, MD5, PE format, | INFERRED |
|  | But `Stats2.java` reports: | INFERRED |
|  | `DEFINED_DATA=1660251` | INFERRED |
|  | `DEFINED_STRINGS=1158` | INFERRED |
|  | "functions" are one-byte placeholders; Ghidra did not disassemble the bodies. `FuncStats.java` shows | INFERRED |
|  | That is why `Decomp.java` returned an empty body for `FUN_141c40ce0` and why `FindStr2` reported | INFERRED |
| Repair workflow used | `Loaded session terrain has no coarse height map` · `0x141dd7957` | INFERRED |
|  | `Failed creating vegetate mask` · `0x141dcd8e7` | INFERRED |
|  | `Base texture data size` · `0x141dd0ed2` | INFERRED |
|  | After `ForceFunc` the functions have real bodies: | INFERRED |
|  | `CDevice3D12::Create` · `0x141d44780..0x141d44d03` | INFERRED |
|  | `CDevice3D12::Reset` · `0x141d44ef0..0x141d453c2` | INFERRED |
|  | `CDevice3D12::CreateFrameBuffers` · `0x141d45900..0x141d45b06` | INFERRED |
|  | `CDevice3D12::CreateDevice` · `0x141d45e50..0x141d461c6` | INFERRED |
|  | `CDevice3D12::SetupSwapChain` · `0x141d461d0..0x141d46572` | INFERRED |
|  | `CTerrainIsland::SerializeBinary` · `0x141dd6890..0x141dd7c63` | INFERRED |
| CreateDevice - decompiled | `FUN_141d45e50` is `CDevice3D12::CreateDevice`. The decisive line: | INFERRED |
|  | `0xc000` is `D3D_FEATURE_LEVEL_12_0`. | INFERRED |
|  | `plVar5` is the adapter selected by `FUN_141d07680(param_2)`. | INFERRED |
|  | It converts the adapter name to UTF-16 (`MultiByteToWideChar`-style call with code page `0xfde9`). | INFERRED |
| Shader evidence (shipped files) | `data/shaders/include/terrain.fxh`: | INFERRED |
|  | `data/shaders/include/functions_lighting_base.fxh`: | INFERRED |
|  | `data/shaders/include/constants_light.fxh`: | INFERRED |
|  | `data/shaders/include/constants_terrain.fxh`: | INFERRED |
| Python script layer | `data/script/system/__init__.py` imports `Anno6` classes: | tooling |
|  | `data/script/benchmark/benchmark.py` uses the renderer API: | tooling |
|  | `data/script/predefs/anno6.pypredef` exposes `Console`, `Game.activateCheat`, | INFERRED |
|  | `Cheat.NO_BUILDCOSTS`, `Session.load/save/createDebugWalker/setDebugPPHandle`, `UI.frame`. | INFERRED |

### 8.E4 Evidence — namespaces (source `anno1800/engine/ENGINE-ARCHITECTURE.md`)

Every fact of this source is stated above (no row left after de-duplication).


### 8.E5 Evidence — renderer identity (source `anno1800/engine/ENGINE-RENDERER.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | base SDK · **rdsdk** · `rdsdk::CLogger`, `rdsdk::...` | INFERRED |
| Verified object model (2026-11-02, `ghproj`, 37,889,831 instructions) | `+0x230..+0x300`. `ExecutePassList` is vtable slot 2 (`0x141c42170`); `CreateRenderer(id)` is | INFERRED |
|  | slot 6 (`0x141c3e920`, 26 cases); `CreateManager(id)` is slot 7 (`0x141c3dd70`, 40 cases). | INFERRED |
|  | Authoritative slot tables: `docs\anno1800\reference\testings\RD3D-VTABLES.md` and `RD3D-RENDER-MAP.md`. | INFERRED |
| Swapchain | `DESC1` fields actually set by `CDevice3D12::SetupSwapChain` (`0x141d461d0`): | INFERRED |
|  | Width / Height · `window+0x64` / `window+0x68` | INFERRED |
|  | Usage · `0x20` (`RENDER_TARGET_OUTPUT`) | INFERRED |
|  | Window styles: `0x00CF0000` resizable, `0x00CA0000` fixed, `0x0080080000` borderless popup. | INFERRED |
| Present and frame pacing (2026-11-07) | `0x1462d7758+0x6c` (that is the window-mode bitfield). This is the **only** `Present` call in the | INFERRED |
|  | `SetMaximumFrameLatency`, `GetFrameLatencyWaitableObject`, `Present1`, `DXGI_PRESENT_DO_NOT_WAIT`, | INFERRED |
|  | or `Sleep` around the frame. Pacing is `Present(SyncInterval)` alone: interval 0 is uncapped, | INFERRED |
|  | (resizable) or `0xCA0000` (fixed), `WS_POPUP` `0x80080000` for borderless; the class name is a | INFERRED |
|  | match. The only extras are `QueryInterface<IDXGISwapChain3>` and a per-buffer fence wait; the engine | INFERRED |
| Terrain pipeline (from the shipped shaders) | `TerrainDefaultDetailed` · tessellated terrain: `SetHullShader(hsTerrain)`, `SetDomainShader(dsTerrain)`, `Topology = Patch4` | INFERRED |
|  | `BRDF_FLAG_DISABLE_CLUSTERED_SHADING` in the simple path, so clustered shading is the default; | INFERRED |
|  | `OrenNayarLighting()`, `PbrLighting()`, `ApplyPuddles()`; | INFERRED |
|  | debug modes (`SHOW_NORMAL_PAGE_BOUNDARIES`, `SHOW_TINT_PAGE_BOUNDARIES`). That matches the | INFERRED |
|  | `_gamedata/<island>/normalmaps\|meshes\|tintmaps/<level>/<x>x<y>` layout we decode. | INFERRED |
| Water pipeline | target and the sky-scattering cube as `RenderOmission` lines (`Water.cs:136-140`). | INFERRED |
| Post-processing | vignette, colorize, colour grade, debug view, overdraw. `posteffect_cas.fx`, `posteffect_ssr.fx`, | INFERRED |

## 9. The render contract C1–C5 (source: `engine/ENGINE-RENDER-CONTRACT.md`, 2026-11-14 — leads this document)

Binary `Anno1800.exe`, image base `0x140000000`, sha256 `c323fd6b…50da1e7`, project `ghproj_anim`
(`info` verdict `OK`, every function recovered on demand via `recover`/`decomp --create`). It is the
implementation contract for `docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` §3-§6; corrections to that audit
are in §C (rows C-1..C-11). Labels per `docs/RULES.md` rule 7.

| # | contract | fixes in the viewer | confidence | first address |
|---|---|---|---|---|
| C1 | Residency: packed page bytes, 80 MiB signed budget, LOD-aware eviction from the LRU tail | W2 | **CONFIRMED** (layout, budget, compare, eviction, byte-sum); `node+0x8` byte write **UNKNOWN** | `0x14f993842` |
| C2 | Indirect submission: 20-byte `DRAWINDEXED` record, 16-byte input args, per-frame buffers, 512-thread groups, **shadow** cullers, draw past a two-hop virtual dispatch | W3 | layout **CONFIRMED** (shipped shaders), `Dispatch` **CONFIRMED**, `ExecuteIndirect` **NOT FOUND** (bounded to `[pass+0x18]+0x1a8` → `vtable+0x70`) | `0x141f093b3`, `0x141f079d4` |
| C3 | LOD inputs `P = (N/(2·tan·d))/K ≤ 1`, `K = 2^bias·512/hEff`, `hEff = min(h,1200)`, `Min/MaxMeshLevel`, per-frame chunk cap | W4 | **CONFIRMED** (all four inputs); numerator meaning **UNKNOWN** | `0x141de2c96`, `0x141de3b60`, `0x141de224d`, `0x141da64d5` |
| C4 | Pass order + targets: `passList+0x10..+0x18`, `pass+0x8` kind, `pass+0xD` enabled, `cmdlist->vtable[0x248]` bind, `pass->vtable[0x28]` execute, callback records at `engine+0x318` | W1/W5 | executor **CONFIRMED**; order **ADOPTED**; `RTT_SHADOW` format now found | `0x141c421b0` |
| C5 | Message queue: header `opcode \| len<<9 \| flag<<62`, `u32 len`+payload, non-destructive drain, 0..0x152 jump table | W5 | **CONFIRMED** | `0x141c36620`, `0x141c366e0`, `0x141c36720`, `0x141c4616f` |

Reading order for a renderer: C1 → C3, then C4, then C2, then C5. C1/C3 detail is primary in
`ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` / `ANNO1800-09-TERRAIN-PAGES-MESH.md`; it is kept here because the
contract is a single document and its evidence lines must survive the merge.

### 9.1 C1 — residency (CONFIRMED unless marked)

Cache = `[[0x1462bc758] + 0xc0]` (`14f9937f6 MOV RAX,[0x1462bc758]`, `14f9937fd MOV RDI,[RAX+0xc0]`).
`0x1462bc758` has 40+ RIP refs between `0x141c4c…` and `0x141de…`; class name UNKNOWN. The LOD path reads
the same cache (`0x141de21fc MOV RAX,[0x1462bc758]` / `0x141de2210 MOV RAX,[RAX+0xc0]` in
`CreateTerrainQuadNode`), so C1 and C3 are one subsystem.

| cache off | type | meaning | evidence |
|---|---|---|---|
| `+0x20` | u8 | accounting/throttle enable | `0x14f993838 CMP byte [RDI+0x20],0`; `0x141dde077 CMP byte [RBX+0x20],0` / `0x141dde07b JZ` |
| `+0x24` | i32 | resident packed bytes (signed) | `0x14f993842 CMP dword [RDI+0x24],0x5000000`; `0x14f993926` / `0x14f99392d JG` |
| `+0x28` | list | LRU sentinel (head MRU, tail LRU) | `0x14f993872 LEA RSI,[RDI+0x28]` |
| `+0x38` | node* | free-list head | `0x141ddc38c` / `0x141ddc393` |
| `+0x48` | node* | upper slab bound (≥ → `HeapFree`) | `0x141ddc386 CMP RDX,[RDI+0x48]` / `0x141ddc38a JNC 0x141ddc39d` |
| `+0x60` | node* | lower slab bound | `0x141ddc380` / `0x141ddc384 JC 0x141ddc39d` |
| `+0x68` | i64 | live node count | `0x141ddc40d INC`, `0x141ddc4f8 DEC` |
| `+0x3088` | i32 | page jobs in flight (0..3) | `0x14f993804 DEC`; `0x141dde0c4 INC`; `0x141dde07d CMP …,0x3` / `0x141dde084 JGE` |

LRU node `{next +0x0, prev +0x8, page +0x10}` (`0x14f9938a0 MOV R8,[R8+0x8]`, `0x14f9938a7 MOV RBX,[R8+0x10]`);
`FUN_141ddc310` inserts at the head (MRU). Page record: `+0x00` mesh* (`0x14f9938ab`), `+0x14` LOD level
(`0x14f9938ae`), `+0x20` chunk count (`0x141ddc1af`), `+0x28` chunk array stride `0x60` (`0x141ddc1f0`/`0x141ddc1f4`),
`+0x40` resident flag (`0x14f993813`; set 1 by `0x141ddc310`, 0 by `0x141ddc430`), `+0x58` LRU node (`0x14f99381f`).
**UNKNOWN:** `0x14f99382f MOV byte ptr [RDX+0x8],0x0` writes one byte where `FUN_141ddc310` keeps `prev`.
Mesh: `+0x40` island* (`0x14f9938d0`), `+0x48/+0x50` level records stride `0x28` (`0x14f9938b2`/`0x14f9938b6`);
island `+0xac` **cell size** (`0x14f9938da`), `+0xb0` **unit scale** (`0x14f9938e8`); names **HAVE**
(2026-11-28 reconciliation with `ANNO1800-09` §11.3 and `ANNO1800-10`); producer **HAVE**
(`CTerrainIsland::Init 0x141dd5f60` copies descriptor qwords at `0x141dd5f8d`/`0x141dd5f98`).

Level count: `14f993859 MOV RBP,[0x1526aa0d8]` (8 code bytes `48 8b 05 06 51 73 02 48`, a thunk) XOR
`14f993860 MOV R8,0x2e6415376063ed2f` / `14f99386a XOR` → `0x6666666666666667`, the signed ÷40 magic
(`14f9938ba IMUL RCX`, `14f9938bd SAR RDX,0x4`, sign fix `0x14f9938c1..0x14f9938c8`). Same magic loaded literally at
`0x141ddcd93 MOV R13,0x6666666666666667` / `0x141ddcda0 IMUL` / `0x141ddcda3 SAR`; record stride 40 from
`0x141ddce2c LEA RBP,[RAX+RAX*4]`, `0x141ddce33 CMP [RSI+RBP*8+4],R12D`. So
`levelCount = (end − begin)/0x28`, `levelRecord = {u32 pagesX +0, u32 pagesY +4, …}`.

Budget `0x5000000` = 83,886,080 B = 80 MiB, compared signed against `cache+0x24` (`14f993849 JLE return`).
Decrement of `+0x24` in `FUN_141ddc430` (sum of 5 slots); of `+0x3088` unconditionally at the top of the completion
callback. Increment of `+0x24` in `FUN_141ddc310`; of `+0x3088` at `0x141dde0c4` when a job launches.

Byte unit (`FUN_141ddc1a0(page,&out[8])`): `141ddc1f7..141ddc202` `u16` index count ×2; `141ddc209..141ddc215`
vertex bytes `AND -0x10`; `141ddc21f..141ddc238` records × `0x70` (magic `0x4924924924924925`); live records
`141ddc243`/`141ddc247`/`141ddc264 ADD R11,0x70`; per record `0x141ddc260..0x141ddc293` adds
`([rec+0x38]−[rec+0x28])>>3·8`, `[rec+0x50]−[rec+0x40]`, `[rec+0x68]−[rec+0x58]`; chunk stride `0x141ddc2a1 ADD RSI,0x60`,
loop `0x141ddc2a5 CMP EBX,[RBP+0x20]`. `FUN_141ddc310` sums slots `[0]+[8]+[0x10]+[0x18]+[0x30]` (last two 0).
The counter is **packed CPU buffers, not compressed data**; page cost = `2·indexCount + 16·vertexCount + 0x70·recordCount`.

Eviction (page-job completion `0x14f9937f0`; callers by byte scan `FUN_141ddc8f0` at `0x141ddca80`, `FUN_141dd5d20`
at `0x141dd5d3c`): `14f993833 CALL 0x141ddc310` (touch), budget test, then from sentinel
`14f993890 MOV R9,[RSI]` walk `prev`; `14f9938cb CMP R11D,EDX` / `14f9938ce JNC 0x14f993910` (level ≥ count → evict);
`14f9938e1 SHL EAX,CL` / `14f9938e3 CVTSI2SS` / `×[+0xb0]` / `14f9938f1 ADDSS XMM6` (0.5 at `[0x14550d700]`) /
`14f9938f5 CVTTSS2SI` / `14f9938fa CMP EAX,0x80` / `14f9938ff JNC 0x14f993909` (≥128 px → keep);
`14f993901 LEA EAX,[RDX-1]` / `14f993904` / `14f993907 JNZ 0x14f993910` (not last level → evict); `14f993909`
next node; `14f993910`/`14f993916 CALL 0x141ddc430` (unlink, bytes −=), `14f993921 CALL 0x141dde190` (release),
`14f993926`/`14f99392d JG 0x14f993890` restart. Rule:

```
on_page_job_complete(cache, page):
    cache.inflight -= 1
    if not page or not page.resident or not page.node: return
    touch_mru(cache, page)
    while cache.enabled and cache.bytes > 0x5000000:
        for node from LRU tail to head:
            L = page.level; n = levelCount
            if L >= n: evict
            px = trunc((float)(baseRes << L) * scale + 0.5)
            if px >= 128: keep (continue)
            if L != n-1: evict
        else break
```

Pick order = first LOD-unnecessary entry from the LRU tail, not plain LRU. Eviction runs only on job completion.

### 9.2 C2 — indirect submission / shadow GPU cull

Argument record from `reference/shaders/1800/data/shaders/fx/prop_culler.fx:87-96` (identical `model_culler.fx:76-85`):
stride 20 = D3D12 `DRAWINDEXED` 5×u32 `{IndexCount, InstanceCount(0, incremented), IndexOffset, VertexOffset,
InstanceOffset(0)}`, one per batch (`DrawArgsIdx`); instance count via `InterlockedAdd(obj.DrawArgsIdx*20+4,1,…)`
(`prop_culler.fx:238-239`, `model_culler.fx:237-241`). **CONFIRMED.**

| buffer | element | stride | evidence |
|---|---|---|---|
| `cInputDrawArgs` (t1, space3) | `{IndexCount, IndexOffset, VertexOffset, Padding}` | 16 B | `prop_culler.fx:40-49` |
| `cDrawArgs` (`RWByteAddressBuffer`) | 5×u32 | 20 B | `prop_culler.fx:53-62, 87-96` |
| `cOutputObjects` prop | `ProGPUCulledInstData` 4×float4 | 64 B | `prop_culler.fx:67-75` |
| `cOutputObjects` model | `uint4` | 16 B | `model_culler.fx:64` |
| `cInputObjects` prop | `PropCullObject` | not stated | `prop_culler.fx:24-34` |
| `cInputObjects` model | `ModelCullObject` | not stated | `model_culler.fx:25-32` |

One object can be emitted up to 4 times (once per shadow partition, `prop_culler.fx:30-31, 161-257`). Tests: AABB
vs partition split planes and light-space clip volume (`prop_culler.fx:161-217`); **no camera-frustum test**. Partition
index injected (`prop_culler.fx:241-243` `data3.x |= i`; `model_culler.fx:229-230` `params.x |= i << 30`), consumer
clips (`prop_simple_pbr.fx:251-253, 298-323`). Define: `functions_prop.fxh:7 #define ENABLE_PROP_SHADOW_GPU_CULLING`,
`0x1452104d8 "ENABLE_PROP_SHADOW_GPU_CULLING"`, `0x1451eb688 "ENABLE_MODEL_SHADOW_GPU_CULLING"`.

Per-frame buffers, one loop in `0x141c398e0` (`EDI=4`): `141c3b019 LEA [0x1451e4588] "modelGpuCullInputDrawArgs[i]"`,
`141c3b00f [0x1451e45a8] "modelGpuCullInput[i]"`, `141c3b0b8 [0x1451e45d8] "modelGpuCullOutput[i]"`,
`141c3b0fb [0x1451e45c0] "modelGpuCullDrawArgs[i]"`, `141c3b14d [0x1451e45f0] "propGpuCullInputDrawArgs[i]"`,
`141c3b143 [0x1451e4610] "propGpuCullInput[i]"`, `141c3b1e8 [0x1451e4640] "propGpuCullOutput[i]"`,
`141c3b22b [0x1451e4628] "propGpuCullDrawArgs[i]"`. Live pointers from `[0x1462bc688]`: `141f0889d`, `141f088a4 +0xb8`,
`141f088b4 CMP [RCX+0x151],0` (cull available), `141f088c1 CMP [RBX+0x8058],0` (five names resolved), `141f088ce +0xc0`
cInputObjects, `141f088d5 +0xc8` cInputDrawArgs, `141f088dc +0xd0` cDrawArgs, `141f088e3 +0xd8` cOutputObjects.
Names resolved by `FUN_141f07fc0` (prop) / `FUN_141ed6720` (model): `0x14520e2a0 "cInputObjects"`, `0x14520e2b0
"cInputDrawArgs"`, `0x14520e2c0 "cOutputObjects"`, `0x14520e330 "cDrawArgs"`, `0x145210518 "cbPropCull"` /
`0x14520e340 "cbModelCull"` → `[this+0x8060..+0x8080]`, flag `[this+0x8058]` (`0x141f083d0..0x141f0840d`).
`cbPropCull` = 8 bytes `{u32 cPropCullNumObjects, u32 cPropCullingEnabled}` (`prop_culler.fx:16-20`; stores
`0x141f08b14`, `0x141f08b1d MOV [RBX+0x808c],ECX` from `[0x1462bc688]+0xa8`), root constants at
`0x141f08b7f CALL [RAX+0x48]` with `R8D=8`.

`Dispatch` (`FUN_141f09300(ctx,unused,count)`): `141f09363 MOV RAX,GS:[0x58]`, `141f0936c ADD EBX,0x1ff`,
`141f09384 SHR EBX,9`, `141f09381`, `141f09397`/`141f093a3`/`141f093a6`, `141f093a8 MOV RAX,[R14+RDI]` (R14 = 0x1560),
`141f093ac MOV RCX,[RAX+0x28]`, `141f093b0`, `141f093b3 CALL [RAX+0xc8]` = Dispatch(groups,1,1). 512 = `0x200`:
`0x141da0638 MOV [RBP+0x6f],0x200` → `0x141da0643 LEA R8,[0x1451ffa70] "PROP_CULLER_THREAD_GROUPS_X"` →
`0x141da0652 CALL 0x141e08cc0`; model `0x141d93b4b` with `0x1451fe090 "MODEL_CULLER_THREAD_GROUPS_X"`. **CONFIRMED.**
Two prop dispatches per frame: `141f08bca` (R15 = `([this+0x80d0]−[this+0x80c8])>>4`, `0x141f08957`/`0x141f0895e`/`0x141f08968`)
and `141f08bd4` (EBP = object count from `[this+0x80b0..+0x80b8]`, `0x141f08946..0x141f0897a`). That these are
`csPropCullInit` / `csPropCull` is **INFERRED**. Binds: `0x141f08c10 CALL [RAX+0x1c0]` (cDrawArgs, `R9D=0x15`),
`0x141f08c3c CALL [RAX+0x1b8]` (cOutputObjects, `R9D=0xb`).

Draw path — `Props Shadow` callback (registration 22, `0x141f07920`): `141f07938 MOV RAX,[0x1462bc718]` (shadow manager),
`141f0794c MOV EBP,0x14` (TLS offset), `141f07951`/`0x141f07958` `[+0x550]−[+0x548]`, `141f0795f MOV RAX,-0x4de9bd37a6f4de9b`
/ `0x141f07969 IMUL` / SAR 6 (÷0x58), `141f07989`/`0x141f0798d CMOVLE`, `141f079b9`/`141f079bc`/`0x141f079be` (pass =
cascade+4), `141f079c4 CMP [RDI+0x8090],0` / `141f079cb JZ 0x141f07a69` (not ready → no draws), `141f079d4 CALL 0x141f087a0`
(cull + Dispatch), `141f079d9`, `141f079f3`/`0x141f079ff..a03` `[+0x220]→[+0x48]`, `141f07a07 MOV RBP,[RAX+0x28]`,
`141f07a0e CALL 0x141c8b740`, `141f07a13`/`141f07a1a` dwords `+0x54`/`+0x50`, `141f07a1d CALL 0x141c8b860`,
`141f07a40..0x141f07a5f` per 0x58-byte record at `[RDI+0x80e0..+0x80e8]`, `141f07a53 CALL 0x141f20550`,
`141f07a64 CALL 0x141c8b7f0`, `141f07a6c CALL 0x141f08710` (flush). **No CPU fallback** — `FUN_141f08710` only clears
`[this+0x8040]`, `[this+0x804c]`, `[cmdlist+0x128]`. The batch loop is a **constant write**, not a draw:
`cmdlist->vtable[0x68]` = `0x141c899c0` (vtable `0x1451f0590`, RTTI `.?AVZDW`) stores `[p+0x110/+0x118/+0x120]`, four floats at
`[p+0x150..0x15c]`, then 0x14 bytes through `[p+0x148]` (`vtable[0x48]`→`[0x38]`→`[0x40]`→`[0x50]`) =
`cbPropFast.cPropBatchDataOffset` / `cbModelFast.cModelBatchDataOffset` (`prop_culler.fx:94-95`, `model_culler.fx:83-84`).
Model caster `FUN_141ed5290` (`Model Shadow`, registration 21): `MOVABS` `0x141ed52c8`, `IMUL` `0x141ed52d2`, test
`0x141ed5322/0x141ed5325`, ready byte `0x141ed532d CMP [RDI+0x11a0],0`, `CALL 0x141ed6e90`, recorder `0x141ed537b` /
`0x141ed538a`, `0x141ed538f MOV [RDI+0x1278],4` (4 shadow partitions), `0x141ed5399 MOV [RDI+0x1280],0`, records at
`[RDI+0x1320..+0x1328]` calling `0x141f1e400` (twin of `0x141f20550`).

Dispatch chain (two virtual hops). Pass init `FUN_141dab710` (vtable `0x1451fb6e0` slot 1, via `pass->vtable[8](pass,id,sub)`):
`141dab716 MOV [RCX+8],EDX` (id), `141dab71c MOV [RCX+0xc],R8B` (sub), `141dab748`/`141dab74d`, `141dab74f MOV RAX,[0x1462bc820]`
(device; `+0xb0` is Present, `0x141c41622`), `141dab75b`, `141dab75e`, `141dab761 MOV RBX,[RCX+0x90]`, `141dab76b CALL [RAX+0x40]`
(class id), `141dab775`, `141dab77a CALL RBX` (CreateCommandList(classId,0)), `141dab781 MOV [RDI+0x18],RAX`. The
command-list class is **`rd3d::CCommandList12`** (`0x1451f8000 "rd3d::CCommandList12::Create"`, source
`…\RenderEngine\DirectX12\Command\CommandList12.cpp` at `0x1451f8020`). `[TLS+0x1560]` = pass-list container
(`0x141c421ac`); `container+0x28` written by `ExecutePassList` (`0x141c4220c MOV [RBX+0x28],RCX`). Base vtable
`0x1451f0590` (`.?AVZDW`, 82 slots), derived `0x1451f3d10` (`.?AVZFN`), `0x1451f53a0` (`.?AVZJI`); base `+0xc8`/`+0xd0`
= forwarder `0x141c89b40` (slots `0x1451f0658`, `0x1451f0660`, `0x1451f3de0`, `0x1451f5470`). Derived `+0xc8` =
`0x141d3b7d0`: `141d3b7e4`, `141d3b7f2 CALL [RAX+0x288]` (= `0x141d42e80`), `141d3b7f8 MOV RCX,[RBX+0x1a8]`,
`141d3b802 INC [RBX+0x1c0]`, `141d3b80d`, `141d3b824 JMP [RAX+0x70]`.

| item | evidence |
|---|---|
| base vtable `0x1451f0590` | ctor `FUN_141c89420` (`0x141c8942f LEA`), inits `+0x110/+0x118/+0x120`, sentinels `+0xc0`/`+0xe8`, `dword +0xb0 = 0x12`, `qword +0xb8 = -1` |
| derived `0x1451f3d10` | ctor `FUN_141d388d0` (`0x141d388dd CALL 0x141c89420`, `0x141d388e3 LEA`), `+0x1a0 = 4`, `+0x1a8 = 0`, `+0x1c0 = 0`, 16 × `0x4b8` sub-states |
| `+0x288` hook | `hex 0x1451f3f98` → `0x141d42e80`; walks 16 sub-states (`+0x4d68`, `+0x5220`, `+0x56d8`, …), ORs bit 1 |
| bind `+0x248` | `0x1451f3f58 → _guard_check_icall` (pure here) |

`[state+0x1a8]` class **UNKNOWN**. Store-form scan `48/49/4C/4D 89 ?? A8 01 00 00` hits `0x141c43693`, `0x141c45635`,
`0x141d162c8`, `0x141d2d2cd`, `0x141d388fa` (zero-init in `FUN_141d388d0`), `0x141d4fbd2`, `0x141d8ab52`, `0x141e8eb9c`,
`0x141e97881`, `0x141ec23c5`; `FUN_141c434e0` (contains `0x141c43693`) shows no such store. Load pattern
`"48 8B 81 A8 01 00 00"` → 14 hits in other classes (e.g. `FUN_141d4ef90`, `0x141d4efd0 HeapAllocate(0xa0)`, `0x141d4f010
FUN_141d63bc0`). Next method: live read of `[[[TLS+0x1560]]+0x28]+0x1a8` or a RenderDoc capture matched against
`engine-vtables.tsv`.

`ExecuteIndirect` call site — **NOT FOUND**. Scans: `find ExecuteIndirect|indirect|DrawArgs|CommandSignature|ArgumentType`
(110,261 raw strings); refs to the 10 cull-buffer names (prop `0x1451ffaf8 PropGPUCull_Input`, `0x1451ffb70 PropGPUCull_DrawArgs`,
`0x1451ffb88 PropGPUCull_Output`, `0x1451ffba0 PropGPUCull_InputDrawArgs`, `0x1451ffb50 cPropGPUCulledInstanceData`; model
`0x1451fe0c8`, `0x1451fe150`, `0x1451fe168`, `0x1451fe180`, `0x1451fe1d0`) — eight have zero refs outside `.pdata`, the two
`c…GPUCulledInstanceData` are referenced once (`0x141da182e`, `0x141d958b1`); context-field byte patterns (`+0x8058` → `0x141f088c1`;
`+0x8090` → `0x141f079c4` read, `0x141f07f9c` write; `+0x8078` → `0x141f08222`, `0x141f083f3`, `0x141f08ac7`); `CALL [reg+0x1c0/0x1b8]`;
signature literal `"14 00 00 00 01 00 00 00"` → `0x144fbd538`, `0x144fbd5c8` (hashed data), `0x1454e4d44` (id table); `IMUL r,0x14`
→ 4 hits (prop one `0x141f071b1` inside `FUN_141f07120`). The cull lives in `CPropRenderContext.cpp` (`0x145210480`);
the args buffer is consumed as instance data by `prop_simple_pbr.fx:263-271`, `model_footer.fxh:55-58`.

### 9.3 C3 — LOD predicate inputs (primary in `ANNO1800-09-TERRAIN-PAGES-MESH.md`)

`CreateTerrainQuadNode 0x141de21d0`: `141de2c04 MOVSS XMM0,[RBX+0x13c]` (FOV), `141de2c0c` ×0.5, `141de2c18 CALL 0x144b9b450`
(tanf), `141de2c25`, `141de2c80 MOVSS XMM1,[0x14550d460]` (0.001), `141de2c88`, `141de2c8d MAXSS`, `141de2c91`, `141de2c96 DIVSS`,
`141de2ca0 CALL 0x141de3b60` (K), `141de2cab DIVSS`, `141de2caf [0x14550d868]` (1.0), `141de2cb7 COMISS`, `141de2cba SETNC R15B`.
`P = (N/(max(0.001,d)·2·tan(fov/2)))/K`, accept `P ≤ 1.0` (`0x3f800000`). Numerator blend: `141de2bdc MOVSS [RBX+0x3c]`,
`141de2be1 ANDPS` (fabs), `141de2be4 [0x14550dbec]` (4.0), `141de2be5`, `141de2bf3 CALL 0x1443fe4c0` (powf), `141de2c00`
/ `0x141de2c10` / `0x141de2c14`, `141de2c1d`, `141de2c2e`, `141de2c37`, `141de2c3b`, `141de2c46`, `141de2c56`:
`w = 0.5 + 0.5·powf(X − |view+0x3c|, 4.0)`, `N = lerp(N_prev, X, w)`; `X = [RBP-0x8]`'s writer is outside
`0x141de21d0..0x141de2260` → name **UNKNOWN**. Gates: `141de2f3a`, `141de2f3d JNZ 0x141de2fa4`, `141de2f3f`, `141de2f41`,
`141de2f43`, `141de2f46`, `141de2f48`, `141de2f4c`, `141de2f51 MOV ECX,[R11+0xe0]` (page-grid divisor), `141de2f71 DIV`;
unpacking `0x141de2f68 AND 0x7ff`, `0x141de2f75`, `0x141de2f7f AND 0xf`. (Audit cited `0x141de2fed..0x141de3007`; this
recovery has `0x141de2f3a..0x141de2f4f`, same behaviour.)

`GetTerrainLodPixelScale 0x141de3b60`: `141de3b66 [0x1462bc5e0]` view (w `+0x18`, h `+0x1c`), `141de3b70 [0x1462bc5e8]` settings,
`141de3b7f`, `141de3b82 [RBX+0xb0]` TerrainCacheSizeFactor, `141de3b8a ×[0x14550e010]` (2304000.0), `141de3b97`, `141de3ba2`,
`141de3ba6`, `141de3ba9 JBE 0x141de3bcc`, `141de3bab DIVSS/SQRTSS`, `141de3bcc [0x14550df24]` (1200.0), `141de3bd4`, `141de3bd7`,
`141de3bd9` (h = 1200 — a **ceiling**), `141de3bdc [RBX+0x16c]` LOD bias, `141de3be4 [0x14550da48]` (2.0), `141de3bec CALL powf`,
`141de3bf1 [0x14550ded0]` (512.0), `141de3bf9`, `141de3c02`. `K = 2^bias·512/min(h,1200)`. Constants by `const`:
`0x14550e010 = 2304000.0`, `0x14550df24 = 1200.0`, `0x14550ded0 = 512.0`, `0x14550da48 = 2.0`, `0x14550d700 = 0.5`,
`0x14550d460 = 0.001`, `0x14550d868 = 1.0`. **CONFIRMED.**

Min/MaxMeshLevel: `141de2206 MOV RBX,[RCX]` (owner = `[node+0]`), `141de2240 CMP [RBX+0xe4],0`, `141de2247`, `141de2249`,
`141de224d MOV ECX,[RBX+0xd8]` (floor), `141de2253 MOV EAX,[RBX+0xdc]` (ceiling), `141de2260`; same object's FOV `+0x13c`
(cross-check `0x141eba193` with `RAX = [0x1462bc808]` in `GetTerrainLodRadius`). Reader `CTerrainIsland_ReadRd3dHeader 0x141c72510`
loads `0x1451e9a98 "MinMeshLevel"` / `0x1451e9ac8 "MaxMeshLevel"` at `0x141c72b5d` / `0x141c72b76`. Whether `[node+0]` is island,
session or a per-view cache: not established. Viewer: `src/IslandEditor.Viewer/Terrain/TerrainNodeSelection.cs` `HeightBounds`.
Page requests: `0x141ddce33` (skip `pagesY == 0`), `0x141ddce3a` (pagesX), `0x141ddce60 CALL 0x141dde030` with 5th arg 1
(`0x141ddce50`) which bypasses the 3-in-flight throttle (`0x141dde06d CMP [RSP+0xd0],0` / `0x141dde075 JNZ` over `0x141dde07d`).

Per-frame chunk cap `SelectVisibleTerrainChunks 0x141da64b0`: `141da64c4`, `141da64ce CMP [RCX+0x1d8],0`, `141da64d5 MOV EDX,[RAX+0x170]`,
`141da64db MOV EAX,0x270f` (9999), `141da64e0 CMOVNZ`, `141da64e3 MOV [RCX+0x1a8],EDX`, `141da6795`, `141da679c CMP [R13+0x1ac],EAX`,
`141da67a3 JNC 0x141da690d`, `141da67df INC [R13+0x1ac]`. Cap = `settings+0x170` (accept count), escape `scene+0x1d8` → 9999. **CONFIRMED.**

### 9.4 C4 — pass executor, order and targets: see §5.2 and §7.3 (merged there).

### 9.5 C5 — the per-thread message queue (primary in `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`)

Queue = `[[0x1462d6d58]+0x70] + threadSlot*8`, `rd3d::CMessageQueue`, `0x88` bytes, vtable `0x1451f1a60` (12 slots dumped).
Slots (offsets, not opcodes): `+0x30` begin(opcode) `0x141c36620`; `+0x38` append(size,data) `0x141c36680`; `+0x40`
submit(flag) `0x141c366e0`. begin: reserve via `vtable+0x28`, `[q+0x24] = [q+0x20]`, header = opcode, `write += 8`,
`count += 1` (`[q+0x08]`). submit: `hdr |= 0x4000000000000000` if flag; `hdr |= (write−start) << 9`. append: `u32 size` then
bytes. Record = `u64 header = opcode(0..8) | totalBytes(9..61, includes header) | flag(62) | claimed(63)` + `{u32 n; byte[n]}…`.
Reader `0x141c36720` next(): opcode `hdr & 0x1ff`, deliver if bit 63 clear; bit 62 → set bit 63 and deliver; else skip by
`hdr >> 9`. **CONFIRMED.** Drain `DrainRenderMessageQueue 0x141c45f30(manager,queue,slot,last)`: saves `+0xa0/+0xa8/+0x140`,
resets read offset, snapshots and **restores** `count` (non-destructive), calls `ProcessRenderMessage 0x141c46150` per
message via slot `+0x48`; if queue is the manager's `+0x158` object it iterates `FUN_141c36aa0` with `FUN_141e965f0`
between messages; `if (last) [[manager+0xb0]+slot*4] += 1`. Switch: `141c4616f CMP EDX,0x152`, `141c46175 JA 0x141c53638`,
`141c4617d`, `141c46184 MOV EDX,[RCX+RAX*4+0x1c53648]`, `141c4618b`, `141c4618e JMP RDX` → table `0x141c53648`, 0x153 RVAs.
Handlers `rd3d::CRenderInterface::Process*` (`READER-COMMAND-STREAM.md` §5-§7): `0x81` session-create-terrain (3×u32),
`0x83` session-load-island, `0x76` cut-tree.

### 9.6 Implementation checklist (contract §6)

1. C1 — replace `TerrainHeightPages.Cache.cs:10 SynthesizedCacheLimit => int.MaxValue` with the engine byte budget; keep
   `int.MaxValue` only behind `--no-evict` with a `RenderOmission`.
2. C1 — implement `on_page_complete` as §9.1 using the island's own `+0xac`/`+0xb0`.
3. C1 — real 3-in-flight counter, explicit-request bypass (`141dde06d`).
4. C1 — `Dx12Viewer.cs:46 EngineResidencyBudget` / `Dx12Viewer.Terrain.cs:58`: stop dividing 80 MiB by a 512² RGBA8 page.
5. C3 — feed `TerrainNodeSelection.Select` from `MinYArray`/`MaxYArray` instead of `BuildBounds(terrain)`.
6. C3 — `TerrainNodeSelection.PixelScale` (`:110`): `hEff = min(h,1200)`, log `0x141de3b60`.
7. C3 — Min/MaxMeshLevel from `.rd3d` (`+0xd8/+0xdc`), honour `+0xe4`.
8. C3 — chunk cap `settings+0x170`, escape `scene+0x1d8` → 9999.
9. C4 — model the frame as pass list + callback records (`Dx12Viewer.Frame.cs` is the callback list equivalent); log pass ids.
10. C4 — `RTT_SHADOW` depth-only `RF_D32FS8` → `DXGI_FORMAT_D32_FLOAT_S8X24_UINT` (20), size `[this+0x1e4]×[this+0x1e8]`, 1 mip.
11. C2 — instance props/plants by `(mesh, material id)` (`Dx12Viewer.Props.cs:1270`; `Dx12Viewer.ShippedPlants.cs:924` is the
    only instanced path) — ~2× not 10×.
12. C2 — GPU culling copies the *shadow* contract.
13. C2 — args buffer `batchCount*20`, input-args `batchCount*16`, root constants 8 bytes.
14. C5 — header/append/non-destructive drain; reuse `0x141c53648`'s range.

Reproduce (contract §7) — commands kept verbatim in the source; key ranges: `disasm 0x14f9937f0 0x14f993956`,
`0x141ddcd00 0x141ddcec6`, `hex 0x1526aa0d8`, `0x141dde030 0x141dde0d0`, `0x141f08880 0x141f08c6b`, `0x141f07920 0x141f07a89`,
`verify 141c8b860`, `vtable 0x1451f0590 84`, `decomp 0x141c899c0 --create`, `0x141d3b7d0`, `0x141f09300 0x141f09400`,
`0x141da0540 0x141da074e`, `0x141c3b000 0x141c3b270`, `0x141de2bf0 0x141de2cd0`, `0x141de3b60 0x141de3c10`,
`0x141de2240 0x141de2268`, `0x141da64c0 0x141da64f0`, `0x141da6780 0x141da67e8`, `0x141c42170 0x141c42320`,
`0x141c389c0 0x141c38a30`, `hex 0x145f04be0 0x100`, `0x141ea05d0 0x141ea0688`, `0x141c46150 0x141c461c0`; vtable filter
`engine-vtables.tsv` `first_slot -match '^0x141[cdef]'` and `slots -ge 74`.

Scope note: the link between one island document record (opcode `0x83`) and one cull batch is not established.
Open items of the contract are in §O (O-1..O-9).


### 9.E1 Evidence — render-contract residue (source `anno1800/engine/ENGINE-RENDER-CONTRACT.md`)

| topic | fact / evidence | label |
|---|---|---|
| 1.1 The cache object | in `FUN_141ddc310` links a recycled node in front of `[[cache+0x28]]` (i.e. at the head = MRU). | INFERRED |
| 1.2 The page record, and the mesh object it points at | The mesh object (`page+0x00`): | INFERRED |
| 1.3 The level count is `(end − begin) / 40`, decoded from an obfuscated magic | (`0x141ddce2c LEA RBP,[RAX+RAX*0x4]` = `5·level`, `0x141ddce33 CMP dword ptr [RSI+RBP*0x8+0x4],R12D` | INFERRED |
| 1.4 What `0x5000000` is compared against — and the two counters that move | (`FUN_141ddc430`: `[param_1+0x24] −= (sum of 5 slots)`), and `cache+0x3088` (in-flight jobs) | INFERRED |
| 2.3 The `Dispatch` — found | counts and the `(n+511)>>9` group arithmetic are **CONFIRMED**. That the first is | CONFIRMED |
| 2.4 The draw path: recorded per batch — and where `ExecuteIndirect` must be | `141f07a07  MOV RBP,[RAX+0x28]                      ; the command list (same as 0x141f093ac)` | INFERRED |
|  | (`0x141f079cb JZ 0x141f07a69` → `FUN_141f08710` only clears `[this+0x8040]`, `[this+0x804c]` and | INFERRED |
|  | **The batch loop sets per-batch constants; it does not draw.** `0x141c8b740/860/7f0` are | INFERRED |
|  | record into the state (`[p+0x110]=rec[0..1]`, `[p+0x118]=rec[2..3]`, `[p+0x120]=rec[4]`), converts | INFERRED |
|  | buffer object at `[p+0x148]` (`vtable[0x48](…,0x14)` → `vtable[0x38](…,0x14)` → `vtable[0x40]` → | INFERRED |
|  | (`0x141ed5322/0x141ed5325`), a "cull ready" byte at `[this+0x11a0]` instead of props' `+0x8090` | INFERRED |
|  | `[[0x1462bc718]+0x220]+0x48+0x50/+0x54`. One generic record type serves both casters, once per | INFERRED |
|  | virtual on an engine object, not `[COM+disp]`**, and the class of that member is the one link still | INFERRED |
| 2.5 The dispatch chain — two virtual hops, and where it dead-ends | `ExecutePassList` from `pass->+0x18` (`0x141c4220c MOV qword ptr [RBX+0x28],RCX`), i.e. the object | INFERRED |
|  | So the real `Dispatch` is `member->vtable[0x70]` where `member = [state+0x1a8]`; the draw family is | INFERRED |
| 2.6 The `ExecuteIndirect` call site — NOT FOUND | `0x1451fe180`, `0x1451fe1d0`). The **eight** `*GPUCull_*` names have **zero** references outside | INFERRED |
|  | 4. `CALL qword ptr [reg+0x1c0]` / `[+0x1b8]` byte scans: the only hits inside the prop cull path are | INFERRED |
|  | data, `0x1454e4d44` is a `{char[4],u32,u32,u32}` id table); `IMUL r,0x14` → 4 hits, all | INFERRED |
| 3.1 The quadtree predicate (`CreateTerrainQuadNode 0x141de21d0`) | writer is outside the windows traced: `0x141de21d0..0x141de2260` writes only `[RBP-0x4]`). The | INFERRED |
| 3.2 `K = 2^bias · 512 / hEff` (`GetTerrainLodPixelScale 0x141de3b60`) | `0x14550d868 = 1.0`. **CONFIRMED.** `hEff = min(h, 1200)` — the clamp at `0x141de3bd4/0x141de3bd9` | CONFIRMED |
| 3.3 `MinMeshLevel` / `MaxMeshLevel` — shipped `.rd3d` fields reached through the node's owner | **CONFIRMED** as offsets `+0x13c`/`+0xd8`/`+0xdc`/`+0xe4` on `[node+0x00]`, with a `+0xe4` "use shipped | CONFIRMED |
|  | The level records `{pagesX, pagesY}` at `mesh+0x48/+0x50` are what the page requests iterate: | INFERRED |
| 3.4 The per-frame chunk cap (`SelectVisibleTerrainChunks 0x141da64b0`) | **CONFIRMED**: cap = `settings+0x170`, per-frame accepted counter = `scene+0x1ac`, per-frame cap copy | CONFIRMED |
|  | = `scene+0x1a8`, and the escape hatch is the `scene+0x1d8` byte (→ 9999). The cap is an *accept count*, | INFERRED |
| 3.5 Inputs, summarised | `d` · distance to the quad, floored at `0.001` · computed (`0x141de2c80/0x141de2c8d`) · **CONFIRMED** | CONFIRMED |
|  | `tan(fov/2)` · camera FOV `view+0x13c`, `×0.5`, `tanf` · camera state · **CONFIRMED** | CONFIRMED |
| 4.3 Render targets: the `RTT_*` enum and the formats that are proven | `prop_simple_pbr.fx:479-491`, `terrain.fxh` techniques per | INFERRED |
| 5.3 The reader unpacks the same word | `*(u64*)(queue->buf + messageStart) = hdr \| 0x8000000000000000;` | INFERRED |
| 5.4 Drain → handler dispatch | through `FUN_141c36aa0` with `FUN_141e965f0` between messages instead of `queue->vtable[0x48]`; the | INFERRED |
|  | **CONFIRMED**: the opcode table is `0x141c53648`, **0x153 entries**, opcodes `0x00..0x152`, each a | CONFIRMED |
| 6. Implementation checklist | 7. **C3** — Keep `MinMeshLevel`/`MaxMeshLevel` sourced from the `.rd3d` header (`island+0xd8/+0xdc`) | INFERRED |
|  | `batchCount * 16`, and keep the `cXXXCullNumObjects` / `cXXXCullingEnabled` pair as the only | INFERRED |
| 8. Corrections to `ENGINE-PERFORMANCE-2026-11-13.md` | 6 · the `Dispatch` **and** `ExecuteIndirect` pair was not decompiled; "capture proves they run, not where they are issued" (§9) · **`Dispatch` found and its receiver identified**: `0x141f093b3 CALL qword ptr [RAX+0xc8]` on the **per-pass command list** (`pass+0x18 = device->vtable[0x90](id,0)`, `0x141dab74f..781`), groups `(count+0x1ff)>>9`, 512 from `PROP_CULLER_THREAD_GROUPS_X`; that class's `+0xc8` tail-jumps to `[cmdlist+0x1a8]->vtable[0x70]` (`0x141d3b7d0`). The batch record `{0,a,b,q}` is a **per-batch constant write**, not a draw (§2.4). **`ExecuteIndirect` itself still NOT FOUND**, with five scans (§2.6) and bounded to that two-hop chain. · §2.3, §2.4, §2.5, §2.6 | OPEN |
|  | 7 · `Dx12Viewer.Props.cs:1230` is the per-instance draw · line has moved: `src/IslandEditor.Viewer/Rendering/Dx12Viewer.Props.cs:1270` (`DrawIndexedInstanced(indexCount, 1, 0, 0, 0)`); the only instanced path is `Dx12Viewer.ShippedPlants.cs:924`. `ShadowPass.cs:258/333` are the other single-instance draws. · grep over `src/IslandEditor.Viewer` (§6 item 11) | INFERRED |
| 9. What is not established, and what was searched | the `ExecuteIndirect` call site (and the per-pass argument buffer it is given) · **NOT FOUND, bounded to a two-hop virtual chain on the per-pass command list**: `pass+0x18` = `device->vtable[0x90](classId,0)` (`0x141dab74f..0x141dab781`); that object's `+0xc8` (`0x141d3b7d0`) tail-jumps to `[cmdlist+0x1a8]->vtable[0x70]`. The class of `[cmdlist+0x1a8]`, and hence that slot's code, is the only missing link · `find` over `strings,named,imports,functions,sections` for `ExecuteIndirect`, `indirect`, `DrawArgs`, `CommandSignature`, `ArgumentType`, `Cull`; `refs` on all 10 cull-buffer strings (only `cPropGPUCulledInstanceData` @`0x141da182e` and `cModelGPUCulledInstanceData` @`0x141d958b1` have refs); byte scans `80 ?? 58/78/90 80 00 00`; `CALL [reg+0x1b8/0x1c0/0x1c8/0x1d0]` scans; command-signature literal `14 00 00 00 01 00 00 00` (3 hits, none a desc); `IMUL r,0x14` (4 hits, mid-instruction); forwarder thunks `48 8B 41 ?? 48 8B 00 FF A0` / `48 8B 49 ?? 48 8B 09 FF A1` (0 hits); 82-slot vtable filter (3 with 82 slots → the `0x1451f0590` family); `refs 0x141c89b40` (4 slots); `searchbytes "48 8B 81 A8 01 00 00"` (14 hits, different classes) | OPEN |
|  | cache fields `+0x38/+0x48/+0x60/+0x68` · **CONFIRMED** · instruction-verified in this revision (`verify 141ddc310`, `disasm 0x141ddc430`) — see §1.1 | CONFIRMED |
|  | the producer of the LOD numerator (`N`) · **UNKNOWN (semantics) / CONFIRMED (arithmetic)** · traced `0x141de2bdc..0x141de2c56`; `X = [RBP-0x8]` is a stack local whose writer is outside the traced window, `N_prev` is the recursion's own `[RSP+0x30]`; no shipped field is involved | OPEN |
|  | `view+0x3c` (the float the numerator's weight depends on) · **UNKNOWN name** · read at `0x141de2bdc MOVSS XMM0,dword ptr [RBX + 0x3c]` with `RBX` = the same object whose `+0x13c` is the FOV (`0x141de2c04`) | OPEN |
|  | the DXGI format of `RTT_SHADOW` · **RESOLVED** (was NOT FOUND): depth format `3 = RF_D32FS8`, colour slot unwritten, size `[shadow+0x1e4]×[shadow+0x1e8]`, 1 mip · `0x141ea05d0` at instruction level; field mapping INFERRED (§4.3) | OPEN |
|  | what the `{0,dword,dword,qword}` record at `cmdlist->vtable[0x68]` is · **RESOLVED**: not a draw — it is the **per-batch constant write** (`0x141c899c0`: store to `state+0x110/+0x118/+0x120`, 4 floats at `+0x150`, then 0x14 bytes through `[state+0x148]->vtable[0x38/0x40/0x48/0x50]`), i.e. `cbXxxFast.cXxxBatchDataOffset` · `0x141c899c0` (§2.4) | INFERRED |
|  | which of the two prop dispatches is `PropCullInit` vs `PropCull` · **INFERRED** · counts are confirmed (16-byte records → batches; object count) and the shaders' `SV_DispatchThreadID` usage matches; no instruction names the technique | CONFIRMED |

## 10. `engine.ini` render keys (digest; primary `ANNO1800-17-GRAPHICS-SETTINGS.md`; detail §10.E1)

The `engine.ini` config object is not `rd3d::CEngineSettings`. Tiers in `FUN_140a70580` (presets 0..5), `QualitySetting` → preset
`FUN_140a70370`, defaults `FUN_140a6ee10` match the shipped file; `VSYNC` → `Present(settings+0x70, 0)`; `LightBoundToCamera` `cfg+0x38`;
`DisableTMMU` `cfg+0x35`. INFERRED (dossier 2026-11-03).


### 10.E1 Evidence — engine.ini render keys (source `anno1800/archive/testings/RD3D-CONFIG-KEYS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | `ghproj_config/Anno1800`, read-only. All addresses below are virtual addresses. | tooling |
|  | Raw decompilations: `RD3D-CONFIG-KEYS-DECOMPILED.txt` (same directory). | INFERRED |
| 0.1 The `engine.ini` config object (what this document maps) | constructor · `FUN_140a6d1a0` (writes the literal `"CEngineSettings"` into its own name field, sets vtable `0x1450fb458`) | INFERRED |
|  | singleton · `DAT_1462bc270` (written at `0x140a6d1c5`) | INFERRED |
|  | size · ≥ `0x2e0` (`InitFileVersion` sits at `+0x2d8`) | INFERRED |
|  | loader (from a file) · `FUN_140a6de00` — reads the file, parses it (`FUN_1400c34f0`), then calls `FUN_140a6f7a0`; afterwards it checks `*(int*)(cfg+0x2d8) == 0x10` and calls the virtual `vtable[1]` (`0x140a6e4d0`) | INFERRED |
|  | loader (from a string) · `FUN_140a6e4d0` (vtable slot 1) — builds the document from a `std::string` path, then calls `FUN_140a6f7a0` | INFERRED |
|  | `QualitySetting` reader · `FUN_140a70370` (called from `FUN_140a6f7a0` at `0x140a6f91e`) | INFERRED |
|  | accessors · `FUN_1400c3940` (enter section), `FUN_1400c3ae0` (u32), `FUN_1400c3da0` (u32/hex), `FUN_1400c4110` (bool), `FUN_1400c3e50` (string), `FUN_1400c3fb0` (string) | INFERRED |
| 0.2 `rd3d::CEngineSettings` (the renderer's own settings, *not* this object) | `+0x70` · present sync interval — `MOV EDX,[RAX+0x70]` at `0x141d45429`, then `CALL swapchain->Present` (`0x141d4542c`), flags `R8D = 0` | INFERRED |
|  | (belonging to the same function, if any) is **more than 6000 bytes apart — zero pairs | INFERRED |
| 1.1 `FileSystem` | `InitFileVersion` · `0x1450582c8` · `FUN_140a6f7a0` @ `0x140a6f7e2` · `+0x2d8` u32 · Written by the loader; `FUN_140a6de00` then tests `cfg+0x2d8 == 0x10` (16) and aborts the normal path if it does not match. Default in ctor = `0x10`. | INFERRED |
|  | `PreferLocalFiles` · `0x1450ff390` · `FUN_140a6f7a0` @ `0x140a6f7f5` · `+0x08` bool · VFS preference: loose files over RDA archives. Not a renderer key. | INFERRED |
| 1.2 `RenderEngine` (section string `0x1450fb430`) | `Adapter` · `0x1450ff388` · `FUN_140a6f7a0` @ `0x140a6f84e` · `+0x0c` u32 · Adapter index handed to device creation. (The `"Adapter"` literals at `0x14509db29`, `0x14509db77`, `0x1450bfadf`, `0x1451399d7` are unrelated log/format strings.) | INFERRED |
|  | `DeviceType` · `0x1450ff378` · `FUN_140a6f7a0` @ `0x140a6f861` · `+0x10` `std::string` · `"DX12"` / `"DX11"` — selects `rd3d::CDevice3D12` vs `CDevice3D11`. Default `"DX12"` (`0x14509db68`, len 4). | INFERRED |
|  | `PreloadConfigs` · `0x1450ff368` · `FUN_140a6f7a0` @ `0x140a6f874` · `+0x30` bool · Default 1. | INFERRED |
|  | `EnableShaderCache` · `0x1450ff730` · `FUN_140a6f7a0` @ `0x140a6f887` · `+0x31` bool · Default 1. | INFERRED |
|  | `DisablePublicShaderCache` · `0x1450ff710` · `FUN_140a6f7a0` @ `0x140a6f89a` · `+0x32` bool · Default 1. | INFERRED |
|  | `EnablePropLoading` · `0x1450ff6f8` · `FUN_140a6f7a0` @ `0x140a6f8ad` · `+0x33` bool · Default 1. | INFERRED |
|  | `LoadRenderDocDLL` · `0x1450ff6e0` · `FUN_140a6f7a0` @ `0x140a6f8c0` · `+0x34` bool · Default 0. | INFERRED |
|  | `DisableTMMU` · `0x1450ff6d0` · `FUN_140a6f7a0` @ `0x140a6f8d3` · `+0x35` bool · Default 0. See §4.3. | INFERRED |
|  | `EnableAnimationPruning` · `0x1450ff6b8` · `FUN_140a6f7a0` @ `0x140a6f8e6` · `+0x36` bool · Default 0. | INFERRED |
|  | `EnableGeneratedConfigs` · `0x1450ff6a0` · `FUN_140a6f7a0` @ `0x140a6f8f9` · `+0x37` bool · Default 1. | INFERRED |
|  | `QualitySetting` · `0x1450ffad0` · `FUN_140a70370` @ `0x140a703cc` · `+0x3c` u32, 0..5 · Preset selector. See §3. | INFERRED |
| 1.3 `Window` (section string `0x1450ff67c`) | `ScreenXSize` · `0x1450ff670` · `FUN_140a6f7a0` @ `0x140a6f9af` · `+0xe8` u32 · Back-buffer width. Read at startup as a **16-bit** value (`*(undefined2*)(cfg+0xe8)` in `FUN_1400df8a0`) into the window descriptor. | INFERRED |
|  | `ScreenYSize` · `0x1450ff660` · `FUN_140a6f7a0` @ `0x140a6f9c5` · `+0xec` u32 · Height, same 16-bit read. | INFERRED |
|  | `RefreshRate` · `0x1450ff650` · `FUN_140a6f7a0` @ `0x140a6f9db` · `+0xf0` u32 · Display mode refresh. | INFERRED |
|  | `FullscreenType` · `0x1450ff640` · `FUN_140a6f7a0` @ `0x140a6f9f1` · `+0xf4` u32 · Default 1. | INFERRED |
|  | `NoWindowFrame` · `0x1450ff630` · `FUN_140a6f7a0` @ `0x140a6fa07` · `+0xf8` bool · Default 0. | INFERRED |
|  | `Resizeable` · `0x1450ff620` · `FUN_140a6f7a0` @ `0x140a6fa1d` · `+0xf9` bool · Default 1. | INFERRED |
|  | `Gamma` · `0x1450ff618` · `FUN_140a6f7a0` (inline, no accessor) · `+0xfc` **float** · The only key parsed by hand: a `std::string` → `double` conversion (`thunk_FUN_146858c50`) then `*(float*)(cfg+0xfc) = (float)d`. Default `1.0f` (`0x3f800000`). | INFERRED |
| 1.4 `Capture` (section string `0x1450ff778`) | `Autostart` · `0x1450ff768` · `+0x181` bool · frame-capture recorder auto-start | INFERRED |
|  | `FixedFPS` · `0x1450ff758` · `+0x184` u32 · capture frame rate (default 30) | INFERRED |
|  | `Prefix` · `0x1450ff74c` · `+0x188` string · file prefix (default `L"Frame_"`) | INFERRED |
|  | `Format` · `0x1450ff744` · `+0x1a8` string · video container (default `"bmp"`) | INFERRED |
|  | `VideoCompression` · `0x1450ff9e0` · `+0x1c8` u32 · default 100 | INFERRED |
|  | `ScreenshotFormat` · `0x1450ff9c8` · `+0x1d0` string · default `"jpg"` | INFERRED |
| 1.5 `Debugging` (section string `0x1450ff9b8`) | `EnableFailureHighlighting` · `0x1450ff998` · `+0x1f0` bool · "failure" material highlight (see `data/graphics/effects/failure/`) | INFERRED |
|  | `FailureConfigFileName` · `0x1450ff980` · `+0x1f8` string · default `data/graphics/effects/failure/failure_config.cfg` | INFERRED |
|  | `FailureTextureFileName` · `0x1450ff968` · `+0x218` string · default `…/failure_texture.png` | INFERRED |
|  | `EnableTestDataHighlighting` · `0x1450ff948` · `+0x238` bool · test-data highlight | INFERRED |
|  | `TestDataTextureFileName` · `0x1450ff930` · `+0x240` string · default `…/test_data_texture.png` | INFERRED |
|  | `TestDataConfigFileName` · `0x1450ff918` · `+0x260` string · default `…/test_data_config.cfg` | INFERRED |
|  | `TestDataConfigColor` · `0x1450ff900` · `+0x280` u32 · default `0xff00ffff` | INFERRED |
|  | `EnableFindHardcodedStringMode` · `0x1450ff8e0` · `+0x284` bool · default 0 | INFERRED |
|  | `GetTextsFromToolOne` · `0x1450ff8c8` · `+0x285` bool · default 0 | INFERRED |
|  | `DebugInfoServerPort` · `0x1450ff8b0` · `+0x288` u32 · default `0x708` = 1800 | INFERRED |
|  | `DebugInfoServerName` · `0x1450ff898` · `+0x290` string · default `L"Anno 7"` | INFERRED |
|  | `PauseCallInThreadDuringLoading` · `0x1450ff878` · `+0x2b3` bool · default 1 | INFERRED |
|  | `DisableInputWhenClientIsNotFocused` · `0x1450ff850` · `+0x2b4` bool · default 0 | INFERRED |
| 1.6 Quality tiers (all read inside `FUN_140a70580`) | `Water` · `0x1450763a8` · `preset[i]+0` | INFERRED |
|  | `Lighting` · `0x14515fb68` · `preset[i]+1` | INFERRED |
|  | `Shadow` · `0x14515feec` · `preset[i]+2` | INFERRED |
|  | `Terrain` · `0x145075338` · `preset[i]+3` | INFERRED |
|  | `Texture` · `0x14515fb18` · `preset[i]+4` | INFERRED |
|  | `Anti-Aliasing` · `0x1451e9100` · `preset[i]+5` | INFERRED |
|  | `SMAA` · `0x1451e90f8` · `preset[i]+6` | INFERRED |
|  | `Shader` · `0x14515fb3c` · `preset[i]+7` | INFERRED |
|  | `PostEffects` · `0x1451e9118` · `preset[i]+8` | INFERRED |
|  | `VSYNC` · `0x1451e9110` · `preset[i]+9` | INFERRED |
|  | `Object` · `0x1450ea090` · `preset[i]+10` | INFERRED |
|  | `ViewDistance` · `0x14515fe80` · `preset[i]+11` | INFERRED |
|  | `FSRUpscaling` · `0x1451e9138` · `preset[i]+12` (then remapped, §3.4) | INFERRED |
|  | `FeedbackQualityLevel` · `0x1450ffab8` · `cfg+0xd0+i*4` (u32, separate array) | INFERRED |
| 2. Layout of the `engine.ini` config object | `FUN_140a6ee10(cfg,i)` allocates a 13-byte block at `cfg+0x40+i*0x18` | INFERRED |
|  | (`FUN_140092240(slot,0xd)`), i.e. slots `0x40/0x58/0x70/0x88/0xa0/0xb8`. | INFERRED |
|  | > `0x141c427ed MOV EAX, dword ptr [RDX + 0x48]` (a **dword**) on the same object. That contradicts | INFERRED |
|  | > `+0x40` as a double and `+0x48` as an int, and leaves `0x4C..0x5C` undefined. This table's | INFERRED |
| 3.1 `QualitySetting` → preset index (`FUN_140a70370`) | 0 · `Low` · `0x145054de8` | INFERRED |
|  | 2 · `High` · `0x145054dfc` | INFERRED |
|  | 3 · `VeryHigh` · `0x145054df0` | INFERRED |
|  | 4 · `UltraHigh` · `0x145054e10` | INFERRED |
|  | 5 · `Custom` · `0x145054e04` | INFERRED |
|  | `(&PTR_DAT_145054ba8)[*(uint*)(cfg+0x3c)]` (identical 6-name table) and stores the | INFERRED |
| 3.3 The quality tier table | `Water` · `preset[i][0]`, `cfg+0x40+i*0x18` → `[+0]` · 0..2 · water renderer (`rd3d` pass 14 / `MT_WATER`); **no reader of byte 0 located** | INFERRED |
|  | `Lighting` · `preset[i][1]` · 0..3 · lighting/light-volume path; **no reader located** | INFERRED |
|  | `Shadow` · `preset[i][2]` · 0..4 · SDSM shadow renderer (pass 9 / `MT_SHADOW`, `RTT_SHADOW`); **no reader located** | INFERRED |
|  | `Terrain` · `preset[i][3]` · 0..2 · terrain renderer / terrain bake; **no reader located** | INFERRED |
|  | `Texture` · `preset[i][4]` · 0..2 · texture streaming (`CStreamedTexture`, `MT_TEXTURE`); **no reader located** | INFERRED |
|  | `Anti-Aliasing` · `preset[i][5]` · 0..3 · AA mode selector — see §4.7 | INFERRED |
|  | `SMAA` · `preset[i][6]` · 0..1 · SMAA post pass on/off — see §4.7 | INFERRED |
|  | `Shader` · `preset[i][7]` · 0..2 · shader quality / permutations (`CShaderManager`); **no reader located** | INFERRED |
|  | `PostEffects` · `preset[i][8]` · 0..1 · post-effect chain on/off; **no reader located** | INFERRED |
|  | `VSYNC` · `preset[i][9]` · 0..1 · present interval — see §4.6 | INFERRED |
|  | `Object` · `preset[i][10]` · 0..4 · object/prop LOD & density; **no reader located** | INFERRED |
|  | `ViewDistance` · `preset[i][11]` · 0..4 · view distance / LOD distances (`enginesettings/*.xml` `QualityLevel0..4`); **no reader located** | INFERRED |
|  | `FSRUpscaling` · `preset[i][12]`, remapped · 0/1/2/5 · upscaler selection — see §4.5 | INFERRED |
|  | `preset[i][k]` compiles to `mov rX,[rCfg + i*0x18 + 0x40]; movzx eY,byte[rX+k]`. | INFERRED |
|  | known writer (`FUN_1400e3970`, byte 9) plus noise whose offsets (+13,+14,+15) cannot | INFERRED |
| 3.4 `FSRUpscaling` — the one key with a second lookup | After the 13-key loop, `FUN_140a70580` reads a **different** key, `"Upscaling"` | INFERRED |
| 3.5 Defaults per preset (`FUN_140a6ee10`) — and they match the shipped file | `PTR_DAT_145f046a0` and the clamp table. | INFERRED |
| 3.6 The renderer's own per-quality blocks (`rd3d::CEngineSettings`) | `+0x74` · `FUN_14f8da980` · 0,1,2,3,else (5) · `+0x80` u32, `+0x88` u32, `+0x8c` float (3.0/2.5/1.8/1.4/1.0) · `0x800` | INFERRED |
|  | `+0x4c` · `FUN_14f8dc270` · 0,1,else (3) · `+0xec` u16, `+0xf0` float, `+0xf4` u16, `+0xf8`=0/0x600/0x800, `+0xfc`=0x20/…, `+0x100` · `0x02` | INFERRED |
|  | `+0x58` · `FUN_14f8dd560` · 0,1,else (3) · `+0x164`, `+0x168`, `+0x16c`, `+0x170`=2/5, `+0x174`, `+0x178`, `+0x17c` · `0x20` | INFERRED |
|  | `engine.ini` tier key to one of `+0x4c/+0x50/+0x58/+0x74` was not established.** | INFERRED |
|  | Evidence gathered and rejected: a scan for stores to `[reg+0x4c/0x50/0x58/0x74]` | INFERRED |
| 4.1 `QualitySetting` — where the value selects a preset | The preset is *selected* by index into `presets[]`; nothing in this object resolves | INFERRED |
| 4.2 `LightBoundToCamera` — `cfg+0x38`, default 1 | `0x1415f7e76` · `FUN_1415f7e60` · console command **`toggleLightBoundToCamera`**: `old = cfg->0x38; cfg->0x38 ^= 1; FUN_140427830(&old)` | INFERRED |
|  | `0x14f3ae80a` · `FUN_14f3ae800` · same toggle via a different dispatch; also calls `thunk_FUN_14f8e7db0()` / `thunk_FUN_14f8e8f60(DAT_1462d6d58, 5, -1)` and, when the message id is 5, copies `cfg+0x140` (`ExtendedCameraDistance`) into `*(*(DAT_1462d5c68+0x48)+0x49)` | INFERRED |
|  | `FUN_140427830(oldValue)` is a message poster: it packages the previous value and | INFERRED |
|  | `0x14f8e…` module that owns the `CEngineSettings` per-quality expanders, i.e. the flag | INFERRED |
|  | not reached (it is behind `thunk_FUN_14f8e7db0` / `0x14f8e8f60`, in the `0x14f8e…` | INFERRED |
| 4.3 `DisableTMMU` — `cfg+0x35`, default 0 | literal `"DisableTMMU"` (`0x1450ff6d7`) and in one unrelated byte run at | INFERRED |
|  | `0x144f863a1`. There is no `TMMU` log line, no `TMMU` config section, no second | INFERRED |
| 4.4 `FeedbackQualityLevel` — `cfg+0xd0+i*4`, default per preset 0..4 | `cfg+0xd0+i*4` (6 × 4 bytes, `0xd0..0xe8`). | INFERRED |
|  | the binary connects it to variable-rate shading: there is no `VRS`, `ShadingRate`, | INFERRED |
|  | `Reprojection` or `Feedback` literal anywhere except the key itself | INFERRED |
| 4.5 `FSRUpscaling` — `preset[i][12]` | `FidelityFX`, `ffx` or `Upscal` literal other than the key exists in `.xtext` | INFERRED |
|  | (`"Upscaling"` at `0x1450ffaa8` is the legacy key; `0x14515fe03/0x14515fe13` and | INFERRED |
|  | `0x1451e913b` are suffixes of other literals). The upscaler implementation is | INFERRED |
|  | `0x14f8e…`/`0x14f3…` modules, not reachable from the ini key by string. | INFERRED |
| 4.6 `VSYNC` — `preset[i][9]`, and `Present(settings+0x70, 0)` | **(b) the sink.** `rd3d::CDevice3D12::Present` (`0x141d453d0`), verbatim: | INFERRED |
|  | (`MOV EAX,[RCX+0x74]; INC; DIV [RCX+0x70]; MOV [RCX+0x74],EDX` at `0x141d453d6`), i.e. | INFERRED |
|  | **Not confirmed:** the copy from preset byte 9 to `CEngineSettings+0x70`. It is *not* | INFERRED |
| 4.8 `EnableShaderCache` / `DisablePublicShaderCache` — the two cache paths | Both are plain bools at `cfg+0x31` and `cfg+0x32`, both default **1**, read only by | INFERRED |
|  | `FUN_140a6f7a0` (`0x140a6f887`, `0x140a6f89a`). The strings `"EnableShaderCache"` and | INFERRED |
|  | `"DisablePublicShaderCache"` are separate literals (`0x1450ff730`, `0x1450ff710`); | INFERRED |
|  | `"ShaderCache"` appears only as a substring of those two, so there is no third | INFERRED |
| 5. NOT FOUND / unresolved | 9 · the command-line token names behind `FUN_1400e3970` · the option names are global `std::string` objects at `0x1462bd4f0…0x1462bd6d0` (stride 0x20) initialised at runtime, in `.rdata` beyond the file's raw data — not readable statically · **NOT FOUND** (semantics of each branch are proven from the code; the literal option names are not). | OPEN |
| Things that were ruled out (so they are not re-asked) | `UnitCountFactorByQualitySetting` (`0x1452d9d48`) is a **gameplay** string used by | INFERRED |
|  | `FUN_142212420` / `FUN_142212c30`; it is not the render `QualitySetting`. | INFERRED |
|  | `rd3d` method-name strings). Only the literals in the `0x1450ff3xx–0x1450ffaxx` | INFERRED |
| 6. Two auxiliary readers worth knowing | `FUN_1400df8a0` · app/window bootstrap. Reads `cfg+0xe8`/`cfg+0xec` (resolution, as u16), `cfg+0x3c` (quality index → preset **name** via `PTR_DAT_145054ba8`), builds a `"Anno 1800"` path, creates a `0x318`-byte object (`FUN_141f632b0` / `FUN_141f636c0`). | INFERRED |
|  | `FUN_1400e3970` · command-line override handler, a long `else if` chain over global option-name strings. Branches proven from the code: `cfg+0x10` = DeviceType string; all six preset bytes 9 = 0 (vsync off); `cfg+0x3c` = quality index by name; `DAT_1462bc250+0x80` = 0; benchmark setup (`+0x8a`, `+0x8c = 0x2bf4e`, `+0x89`, loads `data/script/benchmark/benchmark.lua`); `+0xd8` string; net/desync trigger table. | INFERRED |
|  | `FUN_1415f7e60` · console command `toggleLightBoundToCamera` (registered by the command table in `FUN_14033cfa0`). | INFERRED |

## 11. Inventories, viewer rounds, WPF host, assets (detail §11.E1, §11.E2, §11.E4, §11.E3, §11.E5, §8.E3)

- Pipeline inventory (2026-11-07): 26 engine render-target stages, 363 techniques; water reflection the one system absent; running the
  compiled shaders was tested (its §7.2 corrects §7.1).
- WPF `D3DImage` hosting: §11.E4 (primary `ANNO1800-18-CAMERA-WINDOW-INPUT.md`).
- Rendering assets outside water (ambient 7, decals 7, lighting 7, particles 3, post 25, shadow 3, sky 2, vegetation 4): §11.E5.


### 11.E1 Evidence — render feature inventory (source `anno1800/archive/testings/RENDER-FEATURE-INVENTORY.md`)

| topic | fact / evidence | label |
|---|---|---|
| Counts | `AddRenderPass` calls · **70** · `RegisterPasses` `0x141c389b0` | INFERRED |
|  | device backends · 2 (D3D12 0x330 B / D3D11 0x300 B) · `0x141d37730` / `0x141d1fa40` | INFERRED |
| The 26 renderers (`+0x230`) | `renderer->vtable[0x80]()` (which is `AddChild`, `0x141da1a60`) as the pass target, so a pass | INFERRED |
|  | Each renderer also has an enable bit in `CRenderEngine+0x304` (bit `n`), disabled by bit `n+8` | INFERRED |
|  | 0x01 · `Renderer<0x01>` terrain · `1451fc358` · terrain quadtree/LOD, 7 layers, `constants_terrain.fxh` | INFERRED |
|  | 0x02 · `Renderer<0x02>` props · `1451fc0f0` · props + GPU prop culler (`prop_culler.fx`) | INFERRED |
|  | 0x03 · `Renderer<0x03>` streets · `1451fc400` · 6 street material buckets, `street.fx` | INFERRED |
|  | 0x04 · `Renderer<0x04>` decals · `1451fcc90` · decal batches before/after streets | INFERRED |
|  | 0x05 · **CClothRenderer** (proven) · `1451fd108` · cloth sim + 4 draw modes | INFERRED |
|  | 0x06 · `Renderer<0x06>` · `1451fd2a0` · empty sentinel, no passes | INFERRED |
|  | 0x07 · `Renderer<0x07>` SSAO · `1451fbd88` · 6-group compute SSAO, 16 slices | INFERRED |
|  | 0x08 · `Renderer<0x08>` water · `1451fb800` · FFT waves, physical waves, ocean surface, water effects | INFERRED |
|  | 0x09 · `Renderer<0x09>` inland water · `1451fc978` · 3 chunks, SSR + opaque | INFERRED |
|  | 0x0a · **CParticleRenderer** (proven) · `1451fcae8` · 4 particle phases | INFERRED |
|  | 0x0b · `Renderer<0x0b>` sky · `1451fbe50` · sky dome + scattering | INFERRED |
|  | 0x0c · `Renderer<0x0c>` copy/post · `1451fc600` · copy, RO-depth bind/unbind, post effects | INFERRED |
|  | 0x0d · `Renderer<0x0d>` ImGui · `1451fca20` · ImGui draw | INFERRED |
|  | 0x0e · `Renderer<0x0e>` light · `1451fc890` · light volumes, lens flares, SSR source copy | INFERRED |
|  | 0x0f · `Renderer<0x0f>` debug · `1451fcd60` · debug lines/overlays (`constants_debug.fxh`) | INFERRED |
|  | 0x10 · `Renderer<0x10>` ghost · `1451fce28` · ghost shadow/opaque/transparent | INFERRED |
|  | 0x11 · **CPhoenixRenderer** (proven) · `1451fc4f0` · Phoenix sprites/UI, `constants_phoenix_gui.fxh`, `PHOENIXDUMP` | INFERRED |
|  | 0x12 · `Renderer<0x12>` physics · `1451fc6d8` · physics debug geometry, 3 modes | INFERRED |
|  | 0x13 · `Renderer<0x13>` borderline · `1451fd1d8` · border lines / intersecting circles | INFERRED |
|  | 0x14 · `Renderer<0x14>` arrows/misc · `1451fc7c8` · arrows, build grid, terrain lines | INFERRED |
|  | 0x15 · `Renderer<0x15>` environment · `1451fd010` · fog/scattering, snow, rain, debris, cloud | INFERRED |
|  | 0x16 · `Renderer<0x16>` underwater · `1451fc290` · underwater volume | INFERRED |
|  | 0x17 · `Renderer<0x17>` undiscovered · `1451fc1a0` · undiscovered map + blur | INFERRED |
|  | 0x18 · `Renderer<0x18>` SDSM · `1451fbf50` · 5 compute dispatches + copy depth | INFERRED |
|  | 0x19 · `Renderer<0x19>` distance cluster · `1451fcef0` · distance-cluster atlas | INFERRED |
| Render targets (29 predefined + 75 resource names) | Manager: ctor `0x1442200f0`, size `0x128`, vtable `0x1454ca290`, singleton `DAT_1462daf30`, getter | INFERRED |
|  | `0x14253ade0`. It is a **process global**, not one of `CRenderEngine`'s 40 manager slots. | INFERRED |
|  | resolving the exact document path (`RD3D-FXO-SCHEMA.md`). | INFERRED |
| Device / resource layer | committed resources, `DEFAULT` heap, `COMMON` state for buffers, `DEPTH_WRITE` for depth | INFERRED |
|  | descriptor heaps + `CopyDescriptorsSimple`; CPU/GPU handles | INFERRED |
|  | `ResourceBarrier` is **never called in the device layer** — if barriers exist they are elsewhere | INFERRED |
| Binding model (important correction) | There is **no static `b0..bN` / `t/s/u` map in the binary**. Root signatures are built per effect | INFERRED |
|  | `D3D12SerializeRootSignature(v1)`. Constant buffers are resolved **by name** | INFERRED |
| Texture streaming (recovered budgets) | ctor `0x141dcecf0`, plus `SelectLevel`, `RequestPage`, `OnPageReady`, `UploadMipLevels`, | INFERRED |
|  | `BuildMipChain`, `ParseStream`, `LoadFromFileDB`. | INFERRED |
|  | 2 · 160 MiB (`0x0a000000`) | INFERRED |
|  | 3 · 40 MiB (`0x02800000`) | INFERRED |
|  | default · 100 MiB (`0x06400000`) | INFERRED |
| Terrain baking (recovered) | `RD3D-TERRAIN-BAKE.md` + `RD3D-TERRAIN-BAKE-DECOMPILED.txt`. | INFERRED |
|  | the per-frame-in-flight slot of `cbTerrainBaking` (`vtbl+0x48` Map/Write, fallback `vtbl+0x38` | INFERRED |
|  | Fullscreen passes use the same slot with 6 vertices; compute (`vtbl[0xc8]`) is used only by the mip | INFERRED |
| `cbTerrainBaking` (0xFC bytes, base `node+0x98`) | `+0x04/+0x08` · `mat+0xa8` / `mat+0xac` | INFERRED |
|  | `+0x10/+0x14` · `mat+0xf4` / `mat+0xf8` (arctic) | INFERRED |
|  | `+0x30/+0x40/+0x50/+0x60` · four float4 matrix rows from `island+0x44…0x70` | INFERRED |
|  | `+0x70/+0x74/+0x78/+0x7c` · page width / height / scale / valid | INFERRED |
|  | `+0x80/+0x84` · atlas split ratios | INFERRED |
|  | `+0xe8..+0xf8` · `desc+0x44..0x54` | INFERRED |
| Baked outputs | 7 arrays at `island+0x680…0x6B0`, named from `island+0x2F8/0x368/0x388/0x3D8/0x3F8/0x448/0x478` | INFERRED |
|  | (`{2,2,fmt=0,w/h=0,0x00010000,\|=0xFFFF00,mips=0,flags&=0xF0}`), so size/format/mips come from the | INFERRED |
|  | Plus 4 per-material arrays at `mat+0x100…0x118`, **4 mips** each, with shipped defaults: | INFERRED |
| Interesting negative | `"Diffuse"`) and slots 26–27 hold ints. `CTerrainBakeNode::Bake` has no pointer anywhere, so it is | INFERRED |
| Shader manager (recovered) | `CShaderManager` is **manager id 4**, created by `CRenderEngine12::CreateManager` `0x141d378e0` | INFERRED |
|  | Key methods: `Create` slot 3 (`141d57a40`), `Release` slot 4 (`141d57c60`), `Update` slot 12 | INFERRED |
|  | (`141d57d80`, flushes `pso_cache.xml`), `SetShaderModelDefines` slot 15 (`141d581e0`), | INFERRED |
|  | `CollectStaticSamplers` slot 26 (`141d5a6b0`), `UnloadEffect` slot 27 (`141d5a820`). | INFERRED |
|  | are imported but their thunks have no `E8/E9` caller — **dead imports, no runtime HLSL compilation**. | INFERRED |
|  | Disk cache: **`pso_cache.xml`** in the `+0xe0` directory (`<root>data/shaders/`), written only when | INFERRED |
|  | exists (`141e98090`, invalidator slot 25) and excludes names containing `L"gui"`. | INFERRED |
| Animation / skinning / cloth (recovered) | evaluation · CPU per frame (`FUN_142399ea0`), appended into `CMiscRenderer+0xc0` | INFERRED |
|  | GPU buffer · **`ModelMatrixBuffer`**, stride `0x30`, capacity `(bones+0xfff)&~0xfff` (multiple of 4096), Map→memcpy→Unmap each frame (`141d944d0`), bound as SRV slot 3 | INFERRED |
|  | `(pow(k,lod)*k2-k3)-2` iterations of solve+Verlet → pin-to-bind lerp → external force providers → | INFERRED |
| Pass state binder (recovered) — corrects the barrier assumption | `RD3D-PASSBIND.md` + `RD3D-PASSBIND-DECOMPILED.txt`. | INFERRED |
|  | **Correction:** the four `0x141cdd*` functions are **not** a barrier/state translator. They contain | INFERRED |
|  | **zero D3D12 calls** — only TLS-context field writes (`ctx+0x128/+0x130/+0x168`) and three virtual | INFERRED |
|  | dispatches. The earlier claim that "the actual `ResourceBarrier` call is inside `0x141cdd…`" is | INFERRED |
|  | **There is no explicit barrier and no implicit `OMSetRenderTargets` transition.** The binder | INFERRED |
|  | delegates to `resource->vtable[0x50]`. `pass+0x30d8/+0x30e0/+0x30e4` is a **single-entry | INFERRED |
| Render-state enums — fully resolved | Built by `0x141ce2c30` as `name → index` maps into `DAT_1451f39a0` (47 entries). Keys are | INFERRED |
|  | D3D9-style: `ZEnable`=1, `ZFunc`=2, `ZWriteEnable`=3, `FillMode`=4, `CullMode`=5, | INFERRED |
|  | `AlphaBlendEnable`=6, `IndependentBlendEnable`=7, `AlphaToCoverageEnable`=8, `SrcBlend`=9 … | INFERRED |
|  | Comparison · `NEVER`=2 `LESS`=3 `EQUAL`=4 `LESS_EQUAL`=5 `GREATER`=6 `NOT_EQUAL`=7 `GREATER_EQUAL`=8 `ALWAYS`=9 | INFERRED |
|  | BlendOp · `ADD`=10 `SUBTRACT`=11 `REV_SUBTRACT`=12 `MIN`=13 `MAX`=14 | INFERRED |
|  | Blend · `ZERO`=15 `ONE`=16 `SRC_COLOR`=17 `INV_SRC_COLOR`=18 `SRC_ALPHA`=19 `INV_SRC_ALPHA`=20 `DST_ALPHA`=21 `INV_DST_ALPHA`=22 `DST_COLOR`=23 `INV_DST_COLOR`=24 `SRC_ALPHA_SATURATE`=25 `SRC1_COLOR`=26 `INV_SRC1_COLOR`=27 `SRC1_ALPHA`=28 `INV_SRC1_ALPHA`=29 | INFERRED |
|  | Fill · `SOLID`=38 `WIREFRAME`=39 | INFERRED |
|  | Address · `WRAP`=40 `CLAMP`=41 `MIRROR`=42 `BORDER`=43 | INFERRED |
|  | Filter · `POINT`=44 `LINEAR`=45 `ANISOTROPIC`=46 | INFERRED |
| The PSO state struct is a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC` | `+0x78` · `BlendState` | INFERRED |
|  | pair at `DAT_1462bc600+0x318` (count) / `+0x31c` (quality) is used. So MSAA *is* configurable, but | INFERRED |
| SDSM (renderer `0x18`, `DAT_1462bc668`, vtable `0x1451fbf50`) | Pass `0x0d` gates on `shadowmgr->IsEnabled()`, `shadowmgr+0x204 == 4`, effect `+0x151` and | INFERRED |
| Cascade scheme | (`1/2/4/0x10/8`); per-object masks `{0x10,0x20,0x40,0x2000}`, and with 4 active cascades | INFERRED |
| Water (renderer `0x08`, `DAT_1462bc658`) | steps `141d185b0(sim,1/0)` = techniques 2/3 (`32×32×1` = 512²), ping-pong | INFERRED |
|  | `141d14860`. | INFERRED |
|  | 2. **Ocean surface** `141d1a460`: 5 SRVs, then `141d1aa10(…,0)` and `(…,1)` = two layers over the | INFERRED |
|  | 5. **Inland water** (`0x09`): 3 chunk lists at `DAT_1462bc7b0+0x30/0x48/0x60`; `141e42270` uses | INFERRED |
|  | `watermgr+0xa8/0xb0/0xb8/0xc0` and a 0x38-B per-node block. | INFERRED |
| Ambient XML → GPU | `cbWaterReflection` via `watermgr+0x4678`, `cbParticleWaveConstants` = `{96,96,2304,1/96}`. | INFERRED |
| Render-target formats — the mechanism is now known | `pso_cache.xml` · payload is `ID3D12PipelineState::GetCachedBlob()` — **the desc is never stored**; a scan of every 4-byte offset in all 1,588 payloads found 0 `RTVFormats`/`DSVFormat`/`SampleDesc` signatures (`RD3D-PSO-CACHE.md`) | INFERRED |
| `.text1` — 320 MB of code, 10 % analyzed | `.text` · 82,608,128 · 217,630 · 77,152,536 · **93.4 %** | INFERRED |
|  | **`.text1`** · **320,851,968** · **54,705** · **32,796,683** · **10.2 %** | INFERRED |
| Render-target formats — resolved | `RD3D-RTT-DEFINITIONS.md` + `RD3D-RTT-DEFINITIONS-DECOMPILED.txt`. | INFERRED |
|  | `CTextureManager` base ctor `FUN_141ebaf30` (`DAT_1462bc750 = param_1`). | INFERRED |
|  | `case 3` (`new` 0x540 / 0x4d0 → vtable `0x1451f3300` D3D11 / `0x1451f4ca8` D3D12). Its ctor ends | INFERRED |
| Target descriptor (stack-built, per slice) | `+0x44/+0x48` · `1.0f` | INFERRED |
| Verified rows | 6 · `RTT_SSR` · `SSR_MainColor/Gloss/Depth` (3 MRT) · 3 · — | INFERRED |
|  | 9 · `RT_INTERMEDIATE_0` · 6→28 · — · + MSAA | INFERRED |
|  | 10 · `SSR_Blur0` · 8→29 · — · — | INFERRED |
| Five targets are never registered | call site, no inlined `mgr[0x54+i]` store, and `"RT_OVERDRAW"`, `"RT_FOAM"`, | INFERRED |
|  | `"RT_EQUIRECTANGULAR"`, `"RT_GI_SAMPLE"` do not exist as strings anywhere in the image. | INFERRED |
|  | (`"RT_UNDERWATER"` exists but has no reference.) A pass declaring one of them fails | INFERRED |

### 11.E2 Evidence — pipeline inventory (source `anno1800/engine/ENGINE-PIPELINE-INVENTORY.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | the decompiled reference renderer: `C:\Users\vadim\Desktop\IslandEditor-Decompiled\IslandEditor.Render` | INFERRED |
| 1. The two codebases are different applications | our project (`IslandEditor-Old`) · the decompiled export | INFERRED |
|  | `Core`, `Formats`, `Dds`, `Sequence`, **`Viewer`** · **`App`**, `Core`, `Editing`, `Formats`, **`Pipeline`**, **`Render`**, `Scene` | INFERRED |
|  | `App.cs:136` constructs `new GameRenderer(quality)` — the WPF editor is driven by `IslandEditor.Render`. | INFERRED |
| 2. Engine render-target stages (26) and coverage | `RTT_DEFAULT_DEPTH_COPY` · **n/a** · **n/a** · DX11 workaround: `copy.fx:117-129` `DepthCopy`. DX12 reads depth as SRV directly — `GameFrameTargets.cs:188` `Depth -> DepthRead \| PixelShaderResource`. Porting it would be redundant. | INFERRED |
|  | `RTT_DEFAULT_WITHOUT_DEPTH` · **n/a** · **n/a** · only `light.fx:1229-1241` `SunLensFlare`; a depth-write flag, not a pipeline stage | INFERRED |
|  | `RTT_SKY_CUBEMAP` · yes · **no** · `GameSceneResources.EnsureNamedCubemapExtracted` | INFERRED |
| 4. What the decompiled renderer implements that our viewer does not | cascaded shadow maps — `Dx12CascadedShadowMap.cs`, `Dx12RenderContext.cs:32-104` | INFERRED |
|  | (`ShadowCascades.MaxCascades`, cited to `functions_shadow.fxh:9`); the viewer has one partition, | INFERRED |
|  | ocean with `<ViewDepth>/<LightDepth>/<Absorption>` — `WaterPass.cs:393,483,1231-1234`; the viewer | INFERRED |
|  | FFT waves — `Render.Shaders.Compute.WaterFFT.hlsl` (19 KB); | INFERRED |
|  | depth-as-SRV for refraction/soft effects — `GameFrameTargets.cs:188-195`. | INFERRED |
| 5. Conclusion and economic path | a week. The cheap path is to treat `IslandEditor.Render` + `IslandEditor.App` as the editor and retire | INFERRED |
|  | Merging `Render/Pipeline/Scene/Editing` into `IslandEditor-Old` is **not** free, and now it is measured: | INFERRED |
|  | those 640 files import **44** distinct `IslandEditor.*` namespaces; our tree declares **18**, so **32 are | INFERRED |
|  | absent** — including `IslandEditor.Core.Projects`, `IslandEditor.Core.Rendering.Game`, | INFERRED |
|  | `IslandEditor.Formats.Discovery/Graphics/Readers/Writers` and | INFERRED |
|  | `IslandEditor.Games.Anno1800.Rendering`. Our `Core`/`Formats` are an older, reduced generation, so the | INFERRED |
| 6. Water reflection — the one system genuinely absent, and how the engine does it | The decompiled renderer states this gap itself: `WaterPass.cs:1209` | INFERRED |
|  | `IslandEditor.Render\Render.Shaders.Game.Water.hlsl`: | INFERRED |
|  | used in `PSOcean` at `:925`, with `ApplyCloudIllumination` `:936-937` and Fresnel `:918-919`, i.e. | INFERRED |
|  | the whole `water_ocean.fx:338-401` block; | INFERRED |
|  | **refraction** is implemented (`:957`, `SamplePhysicalRefraction` `:613-616`); | INFERRED |
|  | (`water_ocean.fx:403-412`): the planar reflection map sampled through `PositionReflectTS` with a | INFERRED |
|  | **screen-space reflection** in the shader, from the buffers this pass already binds (`cColorBufferCopy` `t1 space3`, `cDepthBufferCopy` `t2 space3`, `ScreenToWorld` `:395`, `cMtxViewProj`) · ~40 lines of HLSL, no new pass · visual verification with a loaded island | INFERRED |
|  | `WaterPass.cs:1209` already declares this gap as `NotPortedYet`, so the renderer agrees with the engine | INFERRED |
| 7.2 Correction (measured): the §7.1 hypothesis was wrong, and the define table is recoverable | Also from that report: ESM_EXPONENT and cExponentialShadowMap exist nowhere (not in 430 MB of exe, not in 98 sampled .fxo) and are used only at environment.fx:1337-1338 - that code path is never compiled by the engine and must be excluded, not valued. | INFERRED |

### 11.E3 Evidence — viewer improvement rounds (source `anno1800/reference/testings/RENDER-IMPROVEMENTS.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | `moderate_3rdparty06_01` from `<game>\maindata` (800×600 screenshot, `shot-after-dx12-state.png`). | INFERRED |
| 3. `MakeWindowAssociation(hwnd, 7)` | `7` is `DXGI_MWA_VALID` (`NO_WINDOW_CHANGES \| NO_ALT_ENTER \| NO_PRINT_SCREEN`). | INFERRED |
|  | The first attempt used `IgnoreAll` (=1) with a comment claiming it was 7. Reading the enum out of | INFERRED |
|  | `Vortice.DXGI.dll` caught it; the code now uses `WindowAssociationFlags.Valid`. | INFERRED |
| Verified output | `terrain  4 page(s), 864 chunk(s), 35,461 vertices, 57,452 triangles` | INFERRED |
|  | `bounds   min (0, -10.563, 0)  max (128, 19.785, 128)` | INFERRED |
|  | `DX12     800x600  non-background 136,721/480,000 (28.5 %)  13 ms` | INFERRED |
| Underwater colour ramp now uses the ambient document | invented desaturated blue-green. Screenshot `shot-water-ramp.png`, 77,883 B vs 73,785 B before — | INFERRED |
| Round 2 — real terrain albedo from the material map | 1. reads the material map and the material set through `IslandSceneLoader.LoadTerrainMaterials` | INFERRED |
| Coarse-LOD overdraw — fixed | Runtime on `moderate_3rdparty06_01`: **57,452 → 37,399 triangles** (the 20k drop is double-drawn | INFERRED |
| The dark slabs — resolved (they were never skirts) | `--no-water` (new flag): slabs vanish, non-background `134,551 → 104,315`. | INFERRED |
|  | The skirt explanation recorded earlier was wrong twice: `..\..\archive\testings\AGENT-SKIRT.md` proves there is **no skirt | INFERRED |
| Round 3 — the material blend is a bake, not a surface shader | (`*(int*)(island+0x2f0)`; `terra_01.xml` has `ShaderType 0`). | INFERRED |
| Round 4 — the bake is implemented, and sampled per pixel | Bake (`TerrainMaterialColors.BakeAlbedo`, 512×512 RGBA8), per texel: | INFERRED |
|  | (`materialUvScale`, two extra root constants — 24 dwords now). | INFERRED |
|  | `pow(1/2.2)` on top, which washed the terrain out. The terrain PS now outputs the sRGB value | INFERRED |
| Round 5 — the lighting term is not a wrap term | `<LightDirection>` is read by `FUN_141c70b20` into `CAmbientSettings+0x6f8` and replicated to three | INFERRED |
|  | `FUN_141e678a0` builds `cbPerFrame` (748 bytes at `struct+0x60`) and uploads it at `0x141e68674` | INFERRED |
|  | `cExposure`, `cToneMapping*`, `cGammaAdjust`, `cInvGammaAdjusted` are all `[unused]` in both | INFERRED |
| Round 9 — shading moved to the pixel shader | Root constants grew 24 → 32 dwords to carry `ambientShare` and `diffuseShare`. | INFERRED |
|  | `ambient  (0.4507, 0.5382, 0.6812)   = (1.8029, 2.1529, 2.7247) x 0.25` | INFERRED |
|  | `diffuse  (0.8158, 0.6757, 0.4697)   = (3.2632, 2.7027, 1.8790) x 0.25` | INFERRED |
|  | `WeatherFogColor` (0.750, 0.750, 0.770) and `WeatherFogDensity` (1.0) are real; the 140/360 world-unit | INFERRED |
| Round 8 — live validation of the pass map and the tier vector | **Pass array** — `*(0x1462d7748)+0x348`, 19 slots, and every vtable matches the map recovered | INFERRED |
|  | predicted from the factory switch. `hasWork` was set on passes 1, 5, 8, 13, 14 and 16 in that frame. | INFERRED |
|  | **Tier vector** — `CEngineSettings+0x198`, 5 elements: | INFERRED |
|  | `vector[4]` is the copy, and the selector reads it. | INFERRED |
| Round 7 — the bake had silently disabled terrain shading | real bug: since the bake landed, the pixel shader used `baked.rgb` whenever `baked.a > 0.5`, so the | INFERRED |
|  | Vertex stride 32 → 44, and **`IASetVertexBuffers` had its own hard-coded 32** — missing that | INFERRED |
|  | `ambient (0.395, 0.515, 0.736)` and `diffuse (0.605, 0.485, 0.264)`, so the sky fill dominates blue | INFERRED |
|  | Verified on the install (`non-background 345,967`), screenshot `shot-shaded-bake.png`. | INFERRED |
| Round 6 — live memory, and what it settled | `Debugger-agent-dbgeng` path (installed: `ghidradbg 12.2` + `ghidratrace`; `dbgeng.dll` is present in | INFERRED |
|  | `System32`, so x64dbg is not required). | INFERRED |
|  | `DiffuseCubePathN` sky panoramas. The colours are derived by sampling the sky cube, which is why no | INFERRED |
|  | `CB3[24]` is the register multiplied by `N·L` and `0.25` (lines 1021-1048), while `CB3[23]` scales | INFERRED |

### 11.E4 Evidence — WPF D3DImage host (source `anno1800/engine/ENGINE-WPF-D3DIMAGE.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | `D3DImage` accepts **only** an `IDirect3DSurface9`. A D3D12 renderer therefore cannot hand it a | INFERRED |
|  | `Rendering/D3DImagePresenter.cs` and hosts it in `Window/WpfViewerHost.cs`. | INFERRED |
| Rules the implementation follows | `B8G8R8A8_UNorm` on DXGI, `A8R8G8B8` on D3D9 · a format mismatch makes WPF convert the surface on the CPU · `D3DImagePresenter.Create` | INFERRED |
|  | `SetBackBuffer` once · calling it per frame rebuilds WPF's composition wrapper · `Present` (`_backBufferSet`) | INFERRED |
|  | two shared slots, ping-pong · the renderer fills one while the bridge copies the other · `Slots = 2`, `Shared12(slot)` | INFERRED |
|  | present one frame behind · the fence for frame N-1 has had a whole frame to complete, so the copy rarely waits · `Dx12Viewer.RunWpf` | INFERRED |
|  | `Dispatcher.BeginInvoke`, not `Invoke` · the render thread must never block on the UI thread · `Present` | INFERRED |
|  | `Lock` → `AddDirtyRect` → `Unlock` · the critical section stays on the UI thread and is three calls · `Present` | INFERRED |
|  | `DeviceContext.Flush()` before the message · WPF must not compose a surface whose copy is still queued · `Present` | INFERRED |
|  | fixed render size, `BitmapScalingMode.Linear` · resizing the back buffer per window pixel recreates GPU resources · `WpfViewerHost.Run` | INFERRED |
|  | pacing on `CompositionTarget.Rendering` · do not queue frames the compositor discards · `RunWpf(framePacing)` | INFERRED |
| Measured | single shared texture, `Dispatcher.Invoke`, wait on the just-submitted fence · 320 | INFERRED |
| Limits that remain | The `--wpf` path is additive: `--screenshot`, `--stream-shots` and `ISLAND_ORBIT_CAPTURE` still | INFERRED |

### 11.E5 Evidence — rendering assets (source `anno1800/rendering/RENDERING-ASSETS-2026-11-12.md`)

| topic | fact / evidence | label |
|---|---|---|
| — | **17076 distinct paths.** | INFERRED |
|  | vegetation · 9028 · 1,350,243,332 | INFERRED |
|  | decals · 5995 · 1,011,408,069 | INFERRED |
|  | sky · 751 · 432,271,971 | INFERRED |
|  | particles · 831 · 319,744,996 | INFERRED |
|  | lighting · 1606 · 291,538,460 | INFERRED |
|  | post · 766 · 140,528,102 | INFERRED |
|  | fog · 91 · 8,602,731 | INFERRED |
|  | shadow · 267 · 5,004,651 | INFERRED |
|  | ambient · 218 · 711,526 | INFERRED |
| ambient (7) | `data/shaders/fx/probe_gi.fx` (6,416 B) | INFERRED |
|  | `data/shaders/include/functions_scattering.fxh` (6,087 B) | INFERRED |
|  | `data/shaders/include/functions_ambient_occlusion.fxh` (1,024 B) | INFERRED |
|  | `data/shaders/include/functions_probe.fxh` (894 B) | INFERRED |
|  | `data/shaders/include/constants_probe.fxh` (403 B) | INFERRED |
| decals (7) | `data/shaders/fx/decal_pbr.fx` (22,705 B) | INFERRED |
|  | `data/shaders/fx/decal_terrain.fx` (8,679 B) | INFERRED |
|  | `data/shaders/fx/decal_generate_detail.fx` (4,014 B) | INFERRED |
|  | `data/shaders/fx/model_decal.fx` (3,659 B) | INFERRED |
| lighting (7) | `data/shaders/fx/light.fx` (44,201 B) | INFERRED |
|  | `data/shaders/include/functions_pbr_lighting.fxh` (16,410 B) | INFERRED |
|  | `data/shaders/include/functions_light.fxh` (8,477 B) | INFERRED |
|  | `data/shaders/include/functions_oren_nayar_lighting.fxh` (4,020 B) | INFERRED |
|  | `data/shaders/include/functions_tree_lighting.fxh` (2,987 B) | INFERRED |
| particles (3) | `data/shaders/include/functions_particle.fxh` (32,442 B) | INFERRED |
| post (25) | `data/shaders/fx/posteffect_aa_bloom.fx` (18,304 B) | INFERRED |
|  | `data/shaders/fx/posteffect_lensflare.fx` (15,255 B) | INFERRED |
|  | `data/shaders/fx/posteffect_vignette.fx` (15,003 B) | INFERRED |
|  | `data/shaders/fx/posteffect_ssr.fx` (11,409 B) | INFERRED |
|  | `data/shaders/fx/posteffect_snowdrift.fx` (9,624 B) | INFERRED |
|  | `data/shaders/fx/posteffect_depth_of_field.fx` (9,235 B) | INFERRED |
|  | `data/shaders/fx/posteffect_mirage.fx` (7,992 B) | INFERRED |
|  | `data/shaders/fx/posteffect_worldend.fx` (7,374 B) | INFERRED |
|  | `data/shaders/fx/posteffect_godrays.fx` (7,189 B) | INFERRED |
|  | `data/shaders/fx/debug_post.fx` (6,576 B) | INFERRED |
|  | `data/shaders/fx/model_impostor.fx` (6,172 B) | INFERRED |
|  | `data/shaders/fx/posteffect_cas.fx` (6,010 B) | INFERRED |
|  | `data/shaders/fx/posteffect_blur.fx` (5,838 B) | INFERRED |
|  | `data/shaders/fx/posteffect_motionblur.fx` (5,695 B) | INFERRED |
|  | `data/shaders/fx/posteffect_fisheye.fx` (4,224 B) | INFERRED |
|  | `data/shaders/include/posteffect_dof_blur.fxh` (3,689 B) | INFERRED |
|  | `data/shaders/fx/posteffect_radialblur.fx` (3,681 B) | INFERRED |
|  | `data/shaders/fx/posteffect_debugview.fx` (3,589 B) | INFERRED |
|  | `data/shaders/fx/posteffect_overdraw.fx` (3,013 B) | INFERRED |
|  | `data/shaders/fx/posteffect_colorgrade.fx` (2,443 B) | INFERRED |
|  | `data/shaders/fx/posteffect_colorize.fx` (2,107 B) | INFERRED |
|  | `data/shaders/include/constants_impostor.fxh` (665 B) | INFERRED |
|  | `data/shaders/include/functions_impostor.fxh` (262 B) | INFERRED |
| shadow (3) | `data/shaders/include/functions_shadow.fxh` (21,530 B) | INFERRED |
| sky (2) | `data/shaders/include/functions_sky.fxh` (4,237 B) | INFERRED |
| Full inventory | `data/rendering-assets-1800.csv` — one row per path: `path, bytes, family, subsystems, keywords`. | INFERRED |

## C. Corrections
### C.1 Contract corrections to `ENGINE-PERFORMANCE-2026-11-13.md` (contract §8, 2026-11-14)

| # | older claim (audit 2026-11-13) | newer claim (contract 2026-11-14) | evidence |
|---:|---|---|---|
| C-1 | `0x5000000` budget over "compressed mesh payload" | packed (u16 idx, 16-B vertices, `0x70` records, at capacity), no deflate/BC | `0x141ddc1f7..0x141ddc238`, `0x141ddc260..0x141ddc284` |
| C-2 | level count `uVar7` INFERRED, "obfuscated multiply in `.text1`" | CONFIRMED: `0x1526aa0d8` XOR `0x2e6415376063ed2f` = ÷40 magic; same magic literal at `0x141ddcd93` | §9.1 |
| C-3 | "walks the LRU list from the tail" | CONFIRMED + direction: touch inserts at head, scan steps `prev` from tail | `0x14f993872/0x14f9938a0`, `FUN_141ddc310` |
| C-4 | `hEff` "floored at 1200" | capped: `hEff = min(h,1200)`, `K ≥ 2^bias·512/1200` | `0x141de3bcc..0x141de3bd9` |
| C-5 | `prop_culler.fx`/`model_culler.fx` = frame GPU instance culling | shadow-partition cullers (split plane + light clip, ≤4 per object, no camera test) | `prop_culler.fx:161-257`, `model_culler.fx:159-249`, `functions_prop.fxh:7`, `0x1452104d8`, `0x1451eb688` |
| C-6 | `Dispatch`/`ExecuteIndirect` not decompiled | `Dispatch` found (`0x141f093b3`, per-pass `CCommandList12`, `(n+0x1ff)>>9`); `+0xc8` tail-jumps `[cmdlist+0x1a8]->vtable[0x70]` (`0x141d3b7d0`); batch record is a constant write; `ExecuteIndirect` still NOT FOUND | §9.2 |
| C-7 | `Dx12Viewer.Props.cs:1230` per-instance draw | moved to `Dx12Viewer.Props.cs:1270`; `ShadowPass.cs:258/333` also single-instance | grep `src/IslandEditor.Viewer` |
| C-8 | residency unit "buys many more pages than 80 MiB RGBA" | exact: `2·idx + 16·vtx + 0x70·rec` | as C-1 |
| C-9 | P numerator called "`error`" | blended scalar `lerp(N_prev,X,w)`; drop the name | `0x141de2bdc..0x141de2c56` |
| C-10 | `RTT_SHADOW` format NOT FOUND (`RD3D-RTT-DEFINITIONS.md` §6) | found: `FUN_141ea05d0`, size `[+0x1e4]×[+0x1e8]`, kind 2, mips 1, depth `3 = RF_D32FS8`, colour unwritten | `0x141ea0604..0x141ea0651` |
| C-11 | pass list = append-only vector in id order (`ENGINE-PASS-INVENTORY.md` §1.1) | pass objects in an **id-indexed array at `engine+0x348`**, created out of order (14, 11, 13, 18, …) | `0x141c37c30` |

### C.2 Corrections between the merged sources

| # | older claim | newer / better claim | evidence | dates |
|---|---|---|---|---|
| C-12 | `0x141c56340` = flush / submit-path step | CPU TRS math, no calls, not on submit | AGENT-ENDFRAME §4 (`141c56340..141c56953`) | 11-02 → 11-06 |
| C-13 | `FUN_1400ca250` `vtable+0x20` = notify stub | queue-class predicate; render engine returns 0 (`0x140068c00`) | `0x1400ca28d`, `0x1451f18e0` | → 11-06 |
| C-14 | engine vtable `0x1451f1968` (CRENDERENGINE, RD3D-CLASSES) | `0x1451f1968` = `CEngineSettings`; engine `0x1451f5638`/`0x1451f3fb8`; AGENT-JOB says `0x1451f18c0` — unresolved | ctor `0x141c34cd0` literal; O-15 | 11-02 → 11-06 |
| C-15 | format table 12 entries, `[1] R16_FLOAT` (ENGINE-RENDERER); "48" (RD3D-SHADERS §7); 45 (DEVICE12) | `u32[46]`, `[45]=0`, `[1] = D16_UNORM` | FEATURE-INVENTORY correction | 11-02 → 11-07 |
| C-16 | cloth renderer 0x0f (VTABLES) | 0x05 | FEATURE-INVENTORY; RENDERERS 0x05 | 11-02 → 11-13 |
| C-17 | opaque 21 / transparent 19 (ARCHITECTURE) | 17 / 18 | §5.3 | 11-07 → 11-08 |
| C-18 | `RTT_SHADOW` format NOT FOUND (RTT-DEFINITIONS §6) | `RF_D32FS8` (= C-10) | §7.1 | 11-03 → 11-14 |
| C-19 | ExecuteCommandLists at `[queue+0x48]` | `+0x50` (uniform +8 shift) | `0x141d56cc1` | → 11-06 |
| C-20 | pass binder issues barriers | it does not (PASSBIND §8) | §6.E1 | 11-03 |

Further per-source correction sections (ENDFRAME §6, PASS0 §6, PASSBIND §0, RENDER-MAP §0, VTABLES CRITICAL CORRECTION) are kept verbatim
in the §x.E tables under their topic.

## O. Open
### O.1 From the render contract (§9 of the source)

| # | item | status | what was tried |
|---|---|---|---|
| O-1 | `ExecuteIndirect` call site + its args buffer | **NOT FOUND**, bounded to `pass+0x18` (`0x141dab74f..0x141dab781`) → `+0xc8` `0x141d3b7d0` → `[cmdlist+0x1a8]->vtable[0x70]` | string `find`s; refs on 10 cull names (only `0x141da182e`, `0x141d958b1`); byte scans `80 ?? 58/78/90 80 00 00`; `CALL [reg+0x1b8/0x1c0/0x1c8/0x1d0]`; signature literal (3 hits); `IMUL r,0x14` (4); forwarder thunks `48 8B 41 ?? 48 8B 00 FF A0` / `48 8B 49 ?? 48 8B 09 FF A1` (0); 82-slot filter (3 → `0x1451f0590` family); `refs 0x141c89b40` (4); `"48 8B 81 A8 01 00 00"` (14) |
| O-2 | class of `[cmdlist+0x1a8]` | **UNKNOWN**; concrete command-list class has no RTTI record: of 113 RTTI vtables with non-stub `+0x248`, none is in `0x141b00000..0x14230000` (filter `slots>=74`) | `refs` on both vtables (own ctors only); `refs 0x141c899c0`, `refs 0x141d3b7d0` (only `0x1451f3dd8`); vtable immediates (0 — RIP-relative only). Next: live read / RenderDoc |
| O-3 | `searchbytes --start/--end` | **tooling DEFECT** — `"4C 89 ?? A8 01 00 00" --start 0x141b00000 --end 0x14230000 --limit 30` → 0 hits while unranged finds `0x141d388fa`; list starts at `0x1402aa772`. Re-run unranged and filter by hand | reproduced twice |
| O-4 | byte store `0x14f99382f` on LRU node `+0x8` | **UNKNOWN** | only site |
| O-5 | pass-list container ordering | **INFERRED** (index order of `engine+0x348`); materialising loop not located | `0x141c37c30` |
| O-6 | LOD numerator `X` producer | **UNKNOWN** semantics | `0x141de2bdc..0x141de2c56` |
| O-7 | `view+0x3c` name | **UNKNOWN** | `0x141de2bdc` |
| O-8 | `submit(flag=1)` second meaning | **INFERRED** none | reader bit-62 arm only |
| O-9 | which prop dispatch is `PropCullInit` vs `PropCull` | **INFERRED** | counts confirmed |

### O.2 Pass inventory (ENGINE-PASS-INVENTORY §8)

| # | item | status | tried / next |
|---|---|---|---|
| O-10 | cross-context GPU ordering in the parallel path (`ctx[2]` opaque vs `ctx[4]` Z pre-pass) | **UNKNOWN** | not investigated; see §4.4 for the fence picture |
| O-11 | draw-mode integer → effect technique (`FUN_141de4c10(p,group,mode)` → `FUN_141de4da0`; opaque 2/0/1, Z 6/5/5/1, terrain shadow 4/3; 2 means different things per renderer) | **UNKNOWN** | next: the renderer's `vtable+0x80` pass object |
| O-12 | the 3 DATA refs to `RegisterPass` (`0x145b002bc`, `0x145b002f8`, `0x159b2b8b4`) are only unwind records | **INFERRED** (by address) | not decompiled |
| O-13 | renderer slot 6 — created at all? | **OPEN** (RD3D-RENDERERS: a 0x20-byte stub renderer `0x1451fd2a0`, §8) | — |
| O-14 | per-pass render-target attachment lists | **OPEN** for most passes; see §6 (IORecords) and §7 | — |

### O.3 Other open items

| # | item | status |
|---|---|---|
| O-15 | which vtable is `CRenderEngine` (`0x1451f5638`/`0x1451f3fb8` vs `0x1451f18c0`) | OPEN — read the vptr writes in `0x141c376e0` and `CreateEngine 0x141c43a10` |
| O-16 | why D3D12 vtable calls are shifted +8 | UNKNOWN |
| O-17 | every source's own UNKNOWN / NOT FOUND section | kept as rows in the §x.E tables (topics "UNKNOWN", "NOT FOUND", "Open", "Still unresolved") |

## N. Not carried

Section labels of RD3D-DEVICE12 not carried as numbers: 2.14, 2.16, 2.18 (heading numbers; their content is in §3.E1). Gate result: every other evidence token of the 26 sources is present. Dropped on purpose (no tokens lost): verbatim decompiler text of
RD3D-RENDER-MAP Appendix A beyond the lines that carry addresses/constants (those lines are in §2.E2); code-fence formatting; repro
command prose whose tool paths (`ghproj_*` copies, `passinv*.py`) no longer exist — their addresses are kept.

Tokens whose spelling changed in the evidence tables (fact kept, text differs): a `|` inside a backtick span is written `\|` in a table
cell, so these source spans are carried in escaped form — `conjugate(q)/|q|²` (§4.E1), `PTR_DAT_145e64f08` (§10.E1, same address as
`0x145e64f08`), `{2,2,fmt=0,w/h=0,0x00010000,|=0xffff00,mips=0,flags&=0xf0}` (§11.E1), `_gamedata/<island>/normalmaps|meshes|tintmaps/<level>/<x>x<y>`
(§8.E5), `DXGI_MWA_NO_WINDOW_CHANGES|DXGI_MWA_NO_ALT_ENTER|DXGI_MWA_NO_PRINT_SCREEN` (= `MakeWindowAssociation(hwnd, 7)`, §3),
`WS_POPUP|WS_VISIBLE` (§3.E1), `a|b` (§7.E2). Framebuffer creation (RD3D-DEVICE12, INFERRED): `swapchain->GetBuffer(i, IID_ID3D12Resource
0x1451f4160, &fb->tex)` with `fb->tex` at `+0x48`, then `FUN_141d6b300(ctx, fb->tex, &rtv, &fb->rtv)` = CreateRenderTargetView.

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| `ExecuteIndirect` call site for shadow-cull args | missing (NOT FOUND) | §9.2, O-1 | DS |
| `RTT_SHADOW` depth-only `RF_D32FS8` in viewer | **HAVE** (2026-11-28) — `ShadowPass.MapFormat = D32_Float_S8X24_UInt`, the typeless parent for the DSV/SRV pair | §7.1, C-10 | VW |
| terrain residency 80 MiB packed budget + LOD-aware eviction | have in exe, viewer missing | §9.1 | VW |
| Z pre-pass / SSAO passes | missing in viewer; the **reflection pass exists** (`Passes/ReflectionPass.cs`, GPU marks `reflection-terrain` / `reflection-blur`) and is not part of this row any more (2026-11-29) | §5.3 | VW |
| `CRenderEngine` vtable identity | open | O-15 | DS |
