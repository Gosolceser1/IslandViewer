# `rd3d::CRenderEngine` - complete dossier

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

> **CORRECTION (verified 2026-11-02, later pass).** This file was written from the incomplete
> `ghproj_isl` project and it misattributes the class at `0x141c34cd0`. That constructor writes the
> literal `"CEngineSettings"` and a 0x1b8-byte object, so **`0x1451f1968` is the
> `rd3d::CEngineSettings` vtable, not `CRenderEngine`.**
>
> The real engine is allocated in `CRenderInterface::CreateEngine` (`0x141c43a10`):
> `FUN_1443d5968(0x410)` → ctor `0x141c376e0` → vptr overwritten with `&PTR_FUN_1451f5638`
> (device type 0) or `&PTR_FUN_1451f3fb8` (device type 1).
>
> Authoritative replacement: `RD3D-VTABLES.md`, `RD3D-RENDER-MAP.md`. The method bodies below are
> still valid C, but the class they belong to is `CEngineSettings` unless stated otherwise.

Date: 2026-11-02
Binary: `Anno1800.exe` MD5 `0b7edc7a7b1e1ce32ead3745c2cac177`
Ghidra: 12.2, PE, `x86:LE:64`, image base `0x140000000`

## Ghidra state (important)

The import is correct. The existing project's **auto-analysis is incomplete**: 213,155
functions but only 258,297 instructions, most functions one byte. The renderer strings live in
`.xtext` (non-exec data) and have no direct xrefs until the bodies are disassembled.

The working method is:

```
ghidra.ps1 xref <text>      # which functions reference a defined string
ghidra.ps1 funcs <addr>     # containing / previous function, callers
ghidra.ps1 decomp <addr> --create   # define a missing function, then decompile it
```

Creating a function at each of the four `CRenderEngine` entries produced real bodies:

| method | entry | body |
|---|---|---|
| `CRenderEngine::DefineRenderPassIO` | `0x141c3db80` | `0x141c3db80..0x141c3dcc5` |
| `CRenderEngine::Create` | `0x141c3f7b0` | `0x141c3f7b0..0x141c402db` |
| `CRenderEngine::TestDevice` | `0x141c40930` | `0x141c40930..0x141c40b51` |
| `CRenderEngine::BeginFrame` | `0x141c40ce0` | `0x141c40ce0..0x141c412b4` |

The class constructor is `0x141c34cd0..0x141c35108`; it sets vtable `0x1451f1968` — which is
**`rd3d::CEngineSettings`**, not `CRenderEngine` (see the correction above).

## 1. Object layout and constructor

`FUN_141c34cd0` (constructor):

```c
*param_1 = &UNK_1452a4d98;        // base vtable
...
*param_1 = &UNK_1451f1968;        // CEngineSettings vtable (NOT CRenderEngine)
param_1[8] = 0;
*(undefined4 *)(param_1 + 9) = 0;
*(undefined4 *)((longlong)param_1 + 0x4c) = 0x7fffffff;
...
*(undefined4 *)(param_1 + 0x30) = 2;   // quality/default setting
*(undefined4 *)(param_1 + 0x36) = 0;
*(undefined1 *)((longlong)param_1 + 0x1b4) = 0;
```

It initializes the engine settings block (many `0x7fffffff` sentinels, floats, flags), creates
five sub-objects of stride `0x58`, and stores the singleton at `_DAT_1462bc5e8`.

The vtable is at **`0x1451f1968`** (`rd3d::CEngineSettings`). Its first slots are:

```
[0]  0x141c35110   destructor
[6]  0x141c35560   settings/XML loader
[11] 0x141c356d0   apply settings
[16] 0x141c36870   object destructor/cleanup
[17] 0x141c36c20   reset
[18] 0x141c36c70   release
[19] 0x141c36e00   append buffer
[20] 0x141c36eb0   append buffer (raw)
[21] 0x141c363d0   message-queue resize
[23] 0x141c36680   queue push
[24] 0x141c366e0   queue pop
[26] 0x141c367a0   queue find
[29] 0x141c36f70   small object destructor
```

Some of these slots are the embedded message queue; the renderer-facing methods are the
non-virtual `Create`, `TestDevice`, `BeginFrame`, `DefineRenderPassIO`.

## 2. `CRenderEngine::Create`

`FUN_141c3f7b0` (`0x141c3f7b0..0x141c402db`):

- calls `FUN_141c40500()` (reset/release of previous state);
- calls `FUN_141c402e0(param_1 + 1, param_2)` to copy the engine settings;
- allocates a `0x1b8`-byte object and calls `FUN_141c34cd0` (the constructor);
- calls `FUN_141c42600(param_1, param_4, 0)` and `FUN_141c42600(param_1, param_4, 2)`;
- loops `uVar6` from 0 to `0x28`, calling virtual slot `+0x38` for each manager;
- loops another `uVar6` from 0 to `0x1a`, calling virtual slot `+0x30`;
- calls `FUN_141c37c30` and `FUN_141c389b0` to create the renderers;
- calls `FUN_141c40500` again on failure paths (release);
- logs `rd3d::CRenderEngine::Create` and `D:\Projects\Anno7\Source\Components\RenderEngine\Common\RenderEngine.cpp`.

The two loops are the **manager table** (`0x28` = 40 entries) and the **renderer table**
(`0x1a` = 26 entries).

## 3. `CRenderEngine::TestDevice`

`FUN_141c40930` (`0x141c40930..0x141c40b51`):

```c
iVar6 = (**(code **)(*_DAT_1462bc5e0 + 0x18))(_DAT_1462bc5e0,param_2,param_3,param_4,0);
if (iVar6 == 2) {
  do {
    (*_DAT_144ec9460)(1000);          // Sleep(1000)
    FUN_141d0e0c0(_DAT_1462d7758);
    cVar4 = FUN_141c40b60(param_1);   // EssentialsLoaded check
  } while (cVar4 == '\0');
}
else if (iVar6 == 3) {
  cVar4 = FUN_141c40b60(param_1);
  ...
}
```

`FUN_141c40b60` walks three arrays:

```
param_1 + 0x230 .. 0x300   (manager objects)
param_1 + 0xf0  .. 0x230   (renderer objects)
param_1 + 0x330 .. 0x338   (session/render-pass objects)
```

and calls virtual `+0x28`, `+0x30`, `+0x18`, `+0x20`, `+0x38` on each, returning true only when
all `EssentialsLoaded` checks pass. `TestDevice` retries with a one-second sleep.

## 4. `CRenderEngine::BeginFrame`

`FUN_141c40ce0` (`0x141c40ce0..0x141c412b4`) is the frame driver. It:

- checks `param_2` and the `EssentialsLoaded` state;
- logs `rd3d::CRenderEngine::BeginFrame` (`RenderEngine.cpp` line `0x68b`);
- walks `param_1 + 0x330..0x338` (render-pass/session objects);
- dispatches virtual methods at `+0x20`, `+0x28`, `+0x38`, `+0x178`, `+0x180`, `+0x188`,
  `+0x210`, `+0x400`;
- has a switch over a pass kind (`0..4`) that maps pass IDs `4→6`, `9→0x12`, `8→0x13`,
  `0x15→0x14` in one branch, and calls the matching virtual;
- calls `FUN_141db83c0`/`FUN_141db8459`/`FUN_141db867c`/`FUN_141db877d` for the pass kinds.

The `+0x178/+0x180/+0x188` offsets are the effect-pass dispatch (`CEffectFilePass12`), and
`+0x210` is the end-of-pass flush.

## 5. `CRenderEngine::DefineRenderPassIO`

`FUN_141c3db80` (`0x141c3db80..0x141c3dcc5`) appends a `0x40`-byte record to the vector at
`param_1 + 0xd8`:

```c
*(undefined **)(rsp + 0x58) = &UNK_1451e3d70;   // "rd3d::CRenderEngine::DefineRenderPassIO"
*(undefined4 *)(rsp + 0x60) = ...;
*(undefined4 *)(rsp + 0x68) = 3;
*(undefined4 *)(rsp + 0x6c) = 3;
...
*(undefined8 *)(r9 + 0x20) = ...;
*(undefined8 *)(r9 + 0x28) = ...;
*(undefined8 *)(r9 + 0x30) = ...;
```

This is the **render-pass I/O registration**: pass id, input/output target indices, and the
debug name. The 0x40-byte record is the render-pass descriptor.

## 6. Renderer creation: pass ID → vtable

`FUN_141c37c30` creates renderer objects of size `0xf8` and maps pass IDs to vtables:

| pass id | vtable | ctor args | inferred renderer |
|---:|---|---|---|
| `0x0e` (14) | `0x1451fb6e0` | `0x0e,0x0e` | water |
| `0x0b` (11) | `0x1451fb730` | `0x0b,0x25` | SSAO |
| `0x0d` (13) | `0x1451fbd18` | `0x0d,0x14` | sprite / Phoenix |
| `9` | `0x1451fbaa8` | `9,0x1b` | shadow |
| `10` | `0x1451fbcc8` | `10,8` | probe grid |
| `0x12` (18) | `0x1451fb780` | `0x12,0x25` | misc |
| `8` | `0x1451fb690` | `8,0x1b` | ambient/scattering |
| `2` | `0x1451fb5f0` | `2,0x25` | cloth |
| — | `0x1451fbc28` | — | another renderer |

`FUN_141c389b0` calls `FUN_141c3d9f0(param_1, iVar3 + 1, 2, &UNK_141c395f0, &UNK_1451f18ac)`,
which adds a render pass with a callback/vtable.

The IDs line up with the `MT_*` material-type enum order (see below), so the mapping is
consistent with water=14, SSAO=11, sprite=13, shadow=9, probegrid=10, misc=18, ambient=8,
cloth=2. This is an inference from the enum order; the vtable/ctor evidence is direct.

## 7. Render pass graph

From the string table around `DefineRenderPassIO`, in registration order:

```
Terrain (Z Pre-Pass)
Dynamic vegetation generation
Decals (Z Pre-Pass)
Streets (Z Pre-Pass)
Model (Z Pre-Pass)
CutOut (Z Pre-Pass)
SDSM Screen-Space Analysis
Props (Z Pre-Pass)
Model SSR (Z Pre-Pass)
Wave Particles
Inland Water SSR
Model SSR
Transparent Light Volumes
Transparent Physics
Render Water Effects
Bind ReadOnly Depth
Particles After Transparent
Transparent Environment
Ghost Transparent
Unbind ReadOnly Depth
Transparent Debug
Misc (Arrows etc.)
Undiscovered
BorderLine
CloudLayer, Rain & Snow etc.
Light Lens-Flares
ImGui
Post Effects
Copy Depth After Transparent
Post-GUI Post Effects
Copy SSR Source Targets
Physical waves simulation
Water FFT simulation
Terrain Shadow
Cloth Shadow
CutOut Shadow
Ghost Shadows
Physics Shadow
Props Shadow
Model Shadow
Prop Reflection
Model Reflection
Cloth Reflection
Terrain Reflection
Decals before Streets
Particle Reflection
Models
Decals after Streets
Underwater
Distance Cluster
Opaque Ghost Effects
Physics
Transparent Models before Water
Sky (after opaque)
Opaque Arrows (e.g. under-water)
Early Particles
Ocean water rendering
Copy Default
Transparent Models
Render Inland Waters
Transparent Cloth
Transparent Props
```

## 8. Render targets

```
RTT_DEFAULT
RTT_BACKBUFFER
RTT_NORMALS
RTT_DEFAULT_WITHOUT_DEPTH
RTT_REFLECTION
RTT_SHADOW
RTT_OVERDRAW
RTT_SSR
RTT_POST_INTERMEDIATE
RTT_DEFAULT_DEPTH_COPY
RTT_SKY_CUBEMAP
RTT_SSR_BLUR
RTT_PHYSICAL_WAVES_COLOR_0
RTT_PHYSICAL_WAVES_COLOR_1
RTT_WATER_PARTICLES
RTT_WATER_REFLECTION
RTT_TERRAIN_BAKE
RTT_FOAM_PARTICLES
RTT_TERRAIN_BAKE_COMPRESS
RTT_TERRAIN_GRIT_BAKE
RTT_PROP_DENSITY_MAP
RTT_PROP_VISIBILITY_MAP_BLURRED
RTT_SCATTERING_VOLUMES
RTT_PROP_DENSITY_MAP_BLURRED
RTT_UNDERWATER_BUILDER
RTT_SCATTERING_VOLUMES_DEPTH
RTT_GI_SAMPLE
RTT_EQUIRECTANGULAR_COLOR
RTT_UNKNOWN
```

`RenderTargets0..7` and `RenderTargetContainer`/`RenderTargetManager`/`CRenderTargetBehaviour`
are the runtime target manager. The engine reports `Trying to access Global RenderTarget with
invalid index` and `RenderTarget must have at least one assignment value!`.

## 9. Managers

`MT_*` material types:

```
MT_MODEL, MT_PARTICLE, MT_CLOTH, MT_PROP, MT_DECAL, MT_COLLISION, MT_CONFIG,
MT_GHOST, MT_AMBIENT, MT_SHADOW, MT_PROBEGRID, MT_SSAO, MT_TERRAIN, MT_SPRITE,
MT_WATER, MT_STREET, MT_SKY, MT_INLANDWATER, MT_MISC, MT_BORDERLINE,
MT_UNDERWATER, MT_ENVIRONMENT, MT_DISTANCECLUSTER, MT_UNDISCOVERED,
MT_POSTEFFECT, MT_DEBUG, MT_HOUDINI, MT_GUI
```

Manager types:

```
MT_STATISTICS, MT_COMMAND, MT_TEXTURE, MT_BUFFER, MT_MATERIAL, MT_SHADER,
MT_SESSION, MT_CONSTANTS, MT_SCENE, MT_LIGHT, MT_PHYSICS, MT_CAMERA
```

## 10. Vertex layouts

```
NuggetsVertex, ModularBorderlineVertex, PostEffectVertex, OceanVertex, SkyVertex,
QuadVertex, StreetOverlayVertex, StreetVertex, UnderwaterVertex,
StreetTangentVertex, WaterParticleVertex, VolumeLineVtx, GISampleVertex,
WaterVertex, BuildGridVertex, RouteVertex, DClusterVertex, DecalOutlineVertex,
ArrowVtx, DebugVtx, BorderLineVtx, GhostConstructVtx, DecalVertex,
InlandWaterVertex, GUIxel
```

## 11. Related renderer classes (complete `rd3d` list)

```
BufferResource12, CAftermath, CAmdGpuServices, CBinkMovie, CBreadcrumbBuffer12,
CByteAddressBuffer11, CClothEdgeTessellator, CClothRenderer,
CCommandAllocatorPool12, CCommandContext12, CCommandList12, CCommandManager12,
CCommandQueue12, CConfigMaterialTransformData, CConstantBuffer12,
CCPUDescriptorPool12, CDescriptorHeap12, CDevice3D, CDevice3D11, CDevice3D12,
CDynamicResourcePool12, CEffectFilePass12, CFence12, CFrameBuffer11,
CFrameBuffer12, CGhostObject, CGPUInfo, CGUIFontWin, CIndexBuffer11,
CLowPolyData, CMessageQueue, CMiscRenderer, CommandQueueFenceHandle12,
COutputWindow, CParticleRenderer, CPermanentGPUDescriptorPool12,
CPhoenixRenderer, CPostSequenceCompiler, CPostSequenceLexer, CPostSequenceParser,
CRenderEngine, CRenderInterface, CSession, CSessionManager, CSessionTerrain,
CShaderManager, CShaderManager12, CStaticResourcePool12, CStatisticsManager,
CStreamedTexture, CStructuredBuffer11, CTerrainIsland, CTexture12,
CTransientGPUDescriptorPool12, CUndiscoveredManager, CVertexBuffer11
```

## 12. Full `rd3d` method/message map

| method / message | string | code refs |
|---|---|---|
| `rd3d::BufferResource12::Map` | `0x1451f8c80` | `0x141d63a75` |
| `rd3d::CAftermath::CreateCrashReport` | `0x1451e98b0` | `0x141c734d3` |
| `rd3d::CAmdGpuServices::InitLibrary` | `0x145202258` | `0x141df27c0`, `0x141df2939`, `0x141df2aa2` |
| `rd3d::CBinkMovie::Suspend` | `0x1451e9ce0` | `0x141c73fa7` |
| `rd3d::CBinkMovie::Wakeup` | `0x1451e9d00` | `0x141c74199` |
| `rd3d::CBreadcrumbBuffer12::Report` | `0x1451f7db0` | `0x141d38183` |
| `rd3d::CByteAddressBuffer11::Create` | `0x1451f75f8` | `0x141d30014`, `0x141d30191`, `0x141d30328`, `0x141d304b9` |
| `rd3d::CCPUDescriptorPool12::AllocateCPUDescriptor` | `0x1451f7278` | `0x141d6a8ed`, `0x141d6ab56`, `0x141d6adc6`, `0x141d6b0bf`, `0x141d6b3c9`, `0x141d6b639` |
| `rd3d::CCPUDescriptorPool12::Create` | `0x1451f8a10` | `0x141d5f77c` |
| `rd3d::CClothEdgeTessellator::TessellateEdges` | `0x1451e9e88` | `0x141c7c6c8` |
| `rd3d::CClothRenderer::ResizeClothSimVertexSB` | `0x1451fdcd0` | `0x141d87f10` |
| `rd3d::CClothRenderer::UpdateClothSimVertexSB` | `0x1451fdc78` | `0x141d8790d`, `0x141d87a90` |
| `rd3d::CCommandAllocatorPool12::GetNewCommandAllocator` | `0x1451f7ec0` | `0x141d386b2` |
| `rd3d::CCommandContext12::CreateBuffer` | `0x1451f7f88` | `0x141d3e818` |
| `rd3d::CCommandContext12::CreateTexture` | `0x1451f7fd8` | `0x141d3facd` |
| `rd3d::CCommandList12::Create` | `0x1451f8000` | `0x141d43a6e`, `0x141d43be2`, `0x141d43d51` |
| `rd3d::CCommandManager12::Create` | `0x1451f8ed0` | `0x141d55f50` |
| `rd3d::CCommandManager12::PreCreate` | `0x1451f8ea8` | `0x141d55cfa` |
| `rd3d::CCommandQueue12::Create` | `0x1451f8100` | `0x141d43f33`, `0x141d440e6` |
| `rd3d::CConfigMaterialTransformData::ValidateMaterialNames` | `0x1451ea2a0` | `0x141c9a2c7` |
| `rd3d::CConstantBuffer12::CreateStaticConstantBuffer` | `0x1451f9030` | `0x141d5ec40` |
| `rd3d::CDescriptorHeap12::Create` | `0x1451f8988` | `0x141d5fa72` |
| `rd3d::CDevice3D11::Create` | `0x1451f6a10` | `0x141d1ff95`, `0x141d20118`, `0x141d202a7`, `0x141d20432`, `0x141d20609`, `0x141d20753` |
| `rd3d::CDevice3D11::GetAdapter` | `0x1451f6fc8` | `0x141d224a3`, `0x141d22648` |
| `rd3d::CDevice3D11::Reset` | `0x1451f6a88` | `0x141d21308`, `0x141d2147e`, `0x141d21627`, `0x141d2177f` |
| `rd3d::CDevice3D11::SetupSwapChain` | `0x1451f6fa0` | `0x141d228fd` |
| `rd3d::CDevice3D12::Create` | `0x1451f7ad8` | `0x141d44877`, `0x141d44a1f`, `0x141d44b94` |
| `rd3d::CDevice3D12::CreateDevice` | `0x1451f7d78` | `0x141d45fa8` |
| `rd3d::CDevice3D12::CreateFrameBuffers` | `0x1451f7c70` | `0x141d459cd` |
| `rd3d::CDevice3D12::Reset` | `0x1451f7a88` | `0x141d44fc4`, `0x141d4513d`, `0x141d452bb` |
| `rd3d::CDevice3D12::SetupSwapChain` | `0x1451f7d08` | `0x141d46397` |
| `rd3d::CDevice3D::OnPresentFailed` | `0x1451ec0b0` | `0x141cd11a8` |
| `rd3d::CDevice3D::Reset` | `0x1451ec098` | `0x141cd0ff3` |
| `rd3d::CDynamicResourcePool12::Allocate` | `0x1451f8be8` | `0x141d60636` |
| `rd3d::CDynamicResourcePool12::Create` | `0x1451f8b60` | `0x141d60287`, `0x141d603f2` |
| `rd3d::CEffectFilePass12::CreateGraphicsPipelineStateObject` | `0x1451f82e0` | `0x141d4be4d` |
| `rd3d::CEffectFilePass12::DebugCheckRenderTargetFormat` | `0x1451f8508` | `0x141d4d4a0`, `0x141d4d6b6`, `0x141d4d8cf` |
| `rd3d::CFence12::Create` | `0x1451f7a18` | `0x141d4445e` |
| `rd3d::CFrameBuffer11::Create` | `0x1451f7728` | `0x141d30e56`, `0x141d30fed`, `0x141d311bb`, `0x141d31363`, `0x141d31504`, `0x141d316b2` |
| `rd3d::CFrameBuffer12::Create` | `0x1451f8c10` | `0x141d60cc8`, `0x141d60e65`, `0x141d610a3`, `0x141d61238`, `0x141d613da`, `0x141d61575` |
| `rd3d::CGPUInfo::DetermineFastestAdapter` | `0x1451f5ec8` | `0x141d085c5` |
| `rd3d::CGUIFontWin::Create` | `0x1451f9320` | `0x141d6b9ed` |
| `rd3d::CGUIFontWin::Release` | `0x1451f9378` | `0x141d6bd91` |
| `rd3d::CGhostObject::Init` | `0x145209bc0` | `0x141e38c3f` |
| `rd3d::CIndexBuffer11::Create` | `0x1451f7880` | `0x141d31a8b`, `0x141d31be4` |
| `rd3d::CLowPolyData::Add` | `0x1451ec240` | `0x141cd9b44` |
| `rd3d::CMessageQueue::Resize` | `0x1451e3a90` | `0x141c364a0` |
| `rd3d::CMiscRenderer::UpdateDecalOutlines` | `0x1451fe008` | `0x141d92cd5`, `0x141d92ecd` |
| `rd3d::COutputWindow::Create` | `0x1451f6380` | `0x141d0d789`, `0x141d0d941` |
| `rd3d::CParticleRenderer::FillParticleStructuredBuffers` | `0x1451ff040` | `0x141d98a71`, `0x141d9926f`, `0x141d99568` |
| `rd3d::CParticleRenderer::GetParticlePerConfigBuffer` | `0x1451fee60` | `0x141d98052` |
| `rd3d::CParticleRenderer::GetParticlePerConfigDataBuffer` | `0x1451fed68` | `0x141d97d12` |
| `rd3d::CParticleRenderer::GetParticlePerDrawCallBuffer` | `0x1451feda0` | `0x141d98392` |
| `rd3d::CPermanentGPUDescriptorPool12::AllocateGPUDescriptors` | `0x1451f7318` | `0x141d5bee4`, `0x141d5c703` |
| `rd3d::CPhoenixRenderer::BeginBackgroundBlur.` | `0x1451fea75` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginBlink.` | `0x1451ffe85` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginBlur.` | `0x1451ff295` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginColorization.` | `0x1451ffa05` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginDistanceField.` | `0x1451fe905` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginDropShadow.` | `0x1451ff385` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginGlow.` | `0x1451ff20d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginIslandShading.` | `0x1451ff6c5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginMatrixTransform.` | `0x1451ff5f5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginRendering.` | `0x1451fe62d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginTextureScroll.` | `0x1451ff4e5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::BeginWorldPositioning.` | `0x1451ff415` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndBackgroundBlur.` | `0x1451ff815` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndBlink.` | `0x1451ffe4d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndBlur.` | `0x1451ff245` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndColorization.` | `0x1451ff175` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndDistanceField.` | `0x1451fe9a5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndDropShadow.` | `0x1451ff45d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndGlow.` | `0x1451ff3c5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndIslandShading.` | `0x1451ff67d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndMatrixTransform.` | `0x1451ff715` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndRendering.` | `0x1451fe5ed` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndTextureScroll.` | `0x1451ff63d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::EndWorldPositioning.` | `0x1451ff535` | (no direct ref) |
| `rd3d::CPhoenixRenderer::RenderGeometry.` | `0x1451fe5ad` | (no direct ref) |
| `rd3d::CPhoenixRenderer::RenderSprites.` | `0x1451ff7cd` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetAlphaTest.` | `0x1451feaed` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetBlendMode.` | `0x1451fe6e5` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetPretransformedMatrix.` | `0x1451fe875` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetRenderMode.` | `0x1451fe73d` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetSoftMaskParams.` | `0x1451fe965` | (no direct ref) |
| `rd3d::CPhoenixRenderer::SetTexture.` | `0x1451fe7bd` | (no direct ref) |
| `rd3d::CPostSequenceCompiler::GetGlobalTexture` | `0x14520f568` | `0x141eeb09d`, `0x141eeb28c` |
| `rd3d::CPostSequenceCompiler::MarkError` | `0x14520f5c8` | `0x141eedfa9` |
| `rd3d::CPostSequenceCompiler::ParseDefinesString` | `0x14520f618` | `0x141eece33`, `0x141eed09a`, `0x141eed209`, `0x141eed37b`, `0x141eed4ed`, `0x141eed83e` |
| `rd3d::CPostSequenceLexer::MarkError` | `0x14520f970` | `0x141eef817` |
| `rd3d::CPostSequenceParser::MarkError` | `0x1452102f0` | `0x141ef2263`, `0x141ef25cc` |
| `rd3d::CRenderEngine::BeginFrame` | `0x1451e4a40` | `0x141c40e15`, `0x141c4126b` |
| `rd3d::CRenderEngine::Create` | `0x1451e48b0` | `0x141c3f902`, `0x141c3fafa`, `0x141c40041`, `0x141c401a8` |
| `rd3d::CRenderEngine::DefineRenderPassIO` | `0x1451e3d70` | `0x141c3dc3b` |
| `rd3d::CRenderEngine::TestDevice` | `0x1451e4940` | `0x141c40a21` |
| `rd3d::CRenderInterface::DumpUGLUTLeaks` | `0x1451e50a0` | `0x141c57509`, `0x141c579e0` |
| `rd3d::CRenderInterface::ProcessSessionCreate` | `0x1451e5160` | `0x141c6329a` |
| `rd3d::CRenderInterface::ProcessSessionCreateEmptyIsland` | `0x1451e52b0` | `0x141c63d1e` |
| `rd3d::CRenderInterface::ProcessSessionCreateTerrain` | `0x1451e51f0` | `0x141c6371d` |
| `rd3d::CRenderInterface::ProcessSessionDelete` | `0x1451e51a8` | `0x141c634ae` |
| `rd3d::CRenderInterface::ProcessSessionDeleteTerrain` | `0x1451e5250` | `0x141c6396f` |
| `rd3d::CSession::DoFinalizeLoading` | `0x145201048` | `0x141dbfa14`, `0x141dbff8e` |
| `rd3d::CSession::LoadIsland` | `0x1452010a8` | `0x141dbebd2` |
| `rd3d::CSession::ProcessResource` | `0x145200fc0` | `0x141dbdf4c`, `0x141dbe207` |
| `rd3d::CSessionManager::CreateSession` | `0x14520bd58` | `0x141e96e4c` |
| `rd3d::CSessionManager::ReleaseSession` | `0x14520beb8` | `0x141e97031`, `0x141e971c2` |
| `rd3d::CSessionTerrain::CreateVegetateMask` | `0x145201638` | `0x141dcd8bf` |
| `rd3d::CShaderManager12::GetD3DRootSignature` | `0x1451f8f48` | `0x141d5a34c`, `0x141d5a536` |
| `rd3d::CShaderManager::InitDirectories` | `0x14520b8c8` | `0x141e9a199`, `0x141e9a5c1`, `0x141e9aba5` |
| `rd3d::CStaticResourcePool12::Allocate` | `0x1451f9168` | `0x141d6700e`, `0x141d671cd` |
| `rd3d::CStaticResourcePool12::Create` | `0x1451f90d0` | `0x141d66b24`, `0x141d66c8e` |
| `rd3d::CStatisticsManager::BenchmarkStopped` | `0x14520c728` | `0x141eb16e2` |
| `rd3d::CStreamedTexture::UpdateBaseTextureData` | `0x145201878` | `0x141dd0eaa` |
| `rd3d::CStructuredBuffer11::Create` | `0x1451f77f0` | `0x141d342e3`, `0x141d34436`, `0x141d345bf`, `0x141d3474d` |
| `rd3d::CTerrainIsland::SerializeBinary` | `0x1452014f8` | `0x141dd791c` |
| `rd3d::CTexture12::CreateViews` | `0x1451f9258` | `0x141d69273` |
| `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptor` | `0x1451f7358` | `0x141d3afa6`, `0x141d3b31b` |
| `rd3d::CTransientGPUDescriptorPool12::AllocateGPUDescriptors` | `0x1451f74b0` | `0x141d39a30`, `0x141d39bac`, `0x141d3a585`, `0x141d3a764`, `0x141d5cef0` |
| `rd3d::CUndiscoveredManager::Create` | `0x14520d350` | `0x141ec2083` |
| `rd3d::CVertexBuffer11::Create` | `0x1451f78f8` | `0x141d36de3`, `0x141d36f34` |
| `rd3d::CommandQueueFenceHandle12::CommandQueueFenceHandle12` | `0x1451f81d0` | `0x141d6d719` |
| `rd3d::IntegrateOrientationTransformer` | `0x1452023c8` | `0x141df3c1a` |
| `rd3d::IsRedundantTransformer` | `0x145202310` | `0x141df3507` |
| `rd3d::OptimizeCfg` | `0x145202618` | `0x141df59e4`, `0x141df5d05`, `0x141df5e6e`, `0x141df6014` |
| `rd3d::OptimizeFileConfig` | `0x145202538` | `0x141df5253` |
| `rd3d::OptimizePropContainers` | `0x1452024b8` | `0x141df5499`, `0x141df57fa` |
| `rd3d::OptimizeProps` | `0x145202388` | `0x141df4793` |
| `rd3d::OptimizeTransformers` | `0x145202448` | `0x141df4ace`, `0x141df4d18` |

## 13. What this proves

- `CEngineSettings` is a real, single settings object with a 0x1b8-byte layout and a vtable at
  `0x1451f1968`. The render engine itself is 0x410 bytes with vtable `0x1451f5638` /
  `0x1451f3fb8`; it owns 40 manager slots (`+0xf0..+0x230`) and 26 renderer slots
  (`+0x230..+0x300`).
- It creates renderers by pass ID (water, SSAO, sprite/Phoenix, shadow, probe grid, misc,
  ambient, cloth, ...) and registers render-pass I/O records.
- `BeginFrame` walks the pass/session objects and dispatches effect passes.
- The renderer is a **forward renderer with Z pre-pass, SDSM shadows, SSR, reflection, water FFT,
  terrain baking, and a post-effect chain**.
- `CDevice3D12` is the DX12 backend; `CDevice3D11` is the DX11 backend.
- The Python layer exposes `render.benchmark*` and `SessionCameraControl`/`RenderEnableFlagType`
  but not the `rd3d` internals.

## 14. Remaining work

- Decompile the 40 manager slots and 26 renderer vtables to name every manager/renderer.
- Map pass IDs to the `MT_*` enum exactly (current mapping is inferred from enum order).
- Recover `CRenderEngine` field names from the constructor offsets (settings block).
- Decode `CEffectFilePass12` PSO/root-signature creation and render-target format checks.
- Use the same `xref → decomp` loop for `CSessionTerrain` and `CTerrainIsland`
  internals (`Deltas/Downsampled/QuantBits/ScaleFactor`).
