# Engine architecture — symbol tree and render loop

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

All names below are **real symbols** scanned out of `Anno1800.exe` (`rd\w+::C…`), not invented.
Counts are occurrence counts of the literal in the binary.

## Namespaces

| namespace | refs | classes | role |
|---|---:|---:|---|
| `rdui` | 6,063 | 1,135 | UI / HUD / menus |
| `rdgs` | 1,589 | 294 | game session, gameplay, AI, economy |
| `rdsdk` | 139 | — | base SDK: logging (`CLogger`), IO (`CInOut`) |
| **`rd3d`** | **128** | **55** | **the renderer** |
| `rdse` | 18 | 1 | sound engine (`CSoundEngine`) |
| `rdnet` | 15 | — | networking (`CConnectionTo`) |
| `rdps` | 12 | 6 | platform services (Ubisoft: rewards, news, connections) |
| `rdgc` | 5 | 3 | game client: `CGameClient`, `CAreaGameJob`, `CSessionGameJob` |
| `rdlf` | 2 | 2 | localisation feedback |
| `rdbb` | 1 | 1 | `CBloombergInterface` |
| `rdto` | 1 | 1 | `CToolOneDataLoader` |
| `rdtxt` | 1 | — | text |

Total distinct class symbols: **1,526**.

> Correction to an earlier note: `rdgs::CGameManager` **does exist** (29 occurrences). The earlier
> "`CGameManager` not found" came from the incomplete `anno1800_strings.txt` dump — the same trap as
> the config keys. It is a gameplay manager in `rdgs`, not a Unity-style app singleton.

## `rd3d` — the renderer (55 named classes)

```
rd3d
├─ top level
│  ├─ CRenderInterface      CreateEngine, session create/terrain create, EndFrame, FlushCommandLists
│  ├─ CRenderEngine         the engine object (0x410 B); BeginFrame/EndFrame, 40 managers, 26 renderers
│  └─ CSessionManager       CreateSession / ReleaseSession
│     └─ CSession           Init, LoadIsland, DoFinalizeLoading, ProcessResource
│
├─ device
│  ├─ CDevice3D             base: Reset, BeginEvent/SetMarker/EndEvent, mip helper
│  ├─ CDevice3D12           DX12 backend (0x330 B)  ── used on this install
│  │  ├─ CCommandQueue12        CCommandList12        CCommandAllocatorPool12
│  │  ├─ CCommandManager12      CCommandContext12     CommandQueueFenceHandle12
│  │  ├─ CDescriptorHeap12      CFrameBuffer12        CFence12
│  │  ├─ CConstantBuffer12      CTexture12            CBreadcrumbBuffer12
│  │  ├─ CCPUDescriptorPool12 / CPermanentGPUDescriptorPool12 /
│  │  │  CTransientGPUDescriptorPool12 / CDynamicResourcePool12 / CStaticResourcePool12
│  │  └─ CGPUInfo
│  └─ CDevice3D11           DX11 backend (0x300 B)  ── compiled in, not executed here
│     └─ CFrameBuffer11, CVertexBuffer11, CIndexBuffer11, CByteAddressBuffer11,
│        CStructuredBuffer11
│
├─ shaders / effects
│  ├─ CShaderManager        InitDirectories
│  ├─ CShaderManager12      id 4, 0x260 B, root-sig cache, PSO cache, effect map
│  ├─ CEffectFilePass12     one pass: PSO creation, RT formats, render state, input layout
│  ├─ CPostSequenceCompiler / CPostSequenceLexer / CPostSequenceParser
│  └─ CConfigMaterialTransformData
│
├─ terrain
│  ├─ CSessionTerrain       CreateVegetateMask, GetHeight, BuildHeightTexture, GetTintTexture
│  └─ CTerrainIsland        0x6b8 B: height pages, material set, baked textures, GetHeight
│
├─ textures
│  ├─ CStreamedTexture      0xe0 B: page streaming, mip chain, upload
│  └─ CTexture12            Create, CreateResource, CreateViews, Lock/Unlock, DDS loader
│
├─ renderers (26, created by CRenderEngine::CreateRenderer id 0..0x19)
│  ├─ CMiscRenderer         models / cutout / decals / SSR, GPU model culler
│  ├─ CParticleRenderer     wave / early / late particles, particle reflection
│  ├─ CClothRenderer        id 0x05 — cloth sim + 4 draw modes
│  ├─ CPhoenixRenderer      id 0x11 — Phoenix sprites/UI
│  └─ 22 further Renderer<id> classes with no logged name
│
├─ scene objects
│  ├─ CGhostObject          ghost/blueprint placement
│  ├─ CLowPolyData          low-poly proxy
│  ├─ CClothEdgeTessellator
│  └─ CUndiscoveredManager  fog of war
│
├─ presentation / misc
│  ├─ COutputWindow         window + display mode, clamped resolution
│  ├─ CBinkMovie            Bink video playback
│  ├─ CStatisticsManager
│  ├─ CGUIFontWin
│  ├─ CMessageQueue
│  ├─ CAftermath            NVIDIA Aftermath crash diagnostics
│  └─ CAmdGpuServices       AMD GPU Services
│
└─ (game-side render helpers)
   └─ rdgs::CDebugRenderManager
```

## The render loop

Recovered order (`RD3D-SESSION.md`), with the addresses that were decompiled:

```
host tick                                      0x1400e8640
  │
  ├─ rdgc::CGameClient::Run                    (runtime log)
  │
  ├─ CRenderInterface::ApplyFrameParams        0x141c42600   vsync / quality / dirty flags
  │
  ├─ CRenderInterface::RenderPass → RenderSession
  │     │
  │     ├─ CRenderEngine::BeginFrame           0x141c40ce0
  │     │    ├─ TestDevice gate               0x141c40930
  │     │    ├─ 40 managers  EssentialsLoaded sweep   (+0xf0..+0x230)
  │     │    ├─ 26 renderers EssentialsLoaded sweep   (+0x230..+0x300)
  │     │    ├─ frame counter, session upload
  │     │    ├─ 6 contexts at +0x28
  │     │    ├─ managers BeginFrame  (+0x48)
  │     │    ├─ renderers BeginFrame (+0x38)
  │     │    └─ aspect / render-scale
  │     │    (NO pass execution here)
  │     │
  │     └─ CRenderInterface::EndFrame         0x141c54c40
  │          ├─ 0x141c56340   [label withdrawn — body is TRS→matrix math, not a flush]
  │          └─ CRenderEngine::EndFrame       0x141c412f0
  │               ├─ manager/renderer EndFrame  (+0x40/+0x48/+0x50/+0x58)
  │               ├─ per-pass Prepare           (+0x18)
  │               ├─ reset pass RT lists        0x141c42b00
  │               ├─ graph entry                0x141c41f80
  │               │    └─ ExecutePassList       0x141c42170   (engine vtable slot 2)
  │               │         ├─ bind pass (ctx +0x248)
  │               │         ├─ pass->Execute     (+0x28)
  │               │         └─ per-pass renderer callbacks
  │               │              (EssentialsLoaded + record callback, run on a
  │               │               per-pass CHILD object from AddChild 0x141da1a60)
  │               ├─ finalize                    (+0x60/+0x68/+0x70)
  │               ├─ present  (*DAT_1462bc820 + 0xb0)(0, 0, !loading)
  │               ├─ frame counter, timing
  │               └─ deferred session release
  │
  └─ frame guard clear
```

The pass graph inside `ExecutePassList` has 16 live phases and 91 registered sub-passes
(`RD3D-RENDER-MAP.md` §8, `RD3D-SHADERS.md` §3):

```
0x0b Z pre-pass ─ 6
0x0d SDSM screen-space analysis ─ 1
4-7  shadow cascades ─ 7 each (28)
8    reflections ─ 5
9    wave particles ─ 1
0x0a SSR ─ 3
2    opaque ─ 17
0x10 ocean ─ 1
3    transparent ─ 18
0x12 compute (FFT / physical waves / SSAO) ─ 3
0x0e vegetation generation ─ 1 (no-op callback)
1    post + post-GUI ─ 7
```

## Where each layer gets its data

```
file.db ─┬─ engine.ini        RenderEngine settings (DX12, UltraHigh, VSYNC)
         ├─ enginesettings/   ViewDistance + LODDistances per quality tier
         ├─ ambientsettings/  LightDirection, Water colors, ViewDepth, Absorption
         ├─ material_sets/    terra_01.xml → 37 materials (28 ground + 9 vegetation)
         └─ .a7m island ─┬─ rd3d.data      Terrain header, CoarseHeightMap, rasters
                         ├─ gamedata.data  GlobalAmbientName, session settings
                         ├─ normalmaps/*.ctt   height pages (GPU mip chain)
                         └─ meshes/*.tmc       16-byte vertices + indices
```

## Confidence

| claim | evidence |
|---|---|
| namespace/class inventory | direct byte scan of the EXE |
| render loop order | decompiled `BeginFrame`/`EndFrame`/`ExecutePassList` + runtime log |
| pass graph | decompiled `RegisterPasses` |
| per-layer data paths | decompiled loaders + shipped documents |
| which backend runs | runtime log (`CDevice3D12::CreateDevice`) |

Not covered: `.text1` — 320 MB of code at 10.2 % analysis (see `archive/testings/TEXT1-COVERAGE.md`). Anything whose
only implementation lives there is still unmapped.
