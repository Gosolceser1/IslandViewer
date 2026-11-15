# rd3d renderer classes - Ghidra analysis

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-02 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-02
Binary: `C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\Anno1800.exe`
MD5: `0b7edc7a7b1e1ce32ead3745c2cac177`
Ghidra: 12.2, `x86:LE:64:default`, PE, image base `0x140000000`

## First: is the Ghidra setup correct?

Yes at the import level, no at the analysis level.

`ProgInfo.java` on the existing project reports the right executable, path, MD5, PE format,
language and image base. The memory blocks match the PE sections exactly (`.text` 82,608,128 B,
`.text1` 320,851,968 B, `.xtext` 16,302,080 B, ...).

But `Stats2.java` reports:

```
FUNCTIONS_TOTAL=213155
FUNCTIONS_WITH_BODY=213155
INSTRUCTIONS=258297
DEFINED_DATA=1660251
DEFINED_STRINGS=1158
```

258,297 instructions across 213,155 functions is about **1.2 instructions per function**. Most
"functions" are one-byte placeholders; Ghidra did not disassemble the bodies. `FuncStats.java` shows
207,715 of them in `.text` and 5,438 in `.text1`.

That is why `Decomp.java` returned an empty body for `FUN_141c40ce0` and why `FindStr2` reported
"no xref" for the renderer strings. The strings are in `.xtext` (non-executable data), and the
incomplete analysis never created the code references. The search was not wrong; the project was
incomplete.

### Repair workflow used

```
AsciiFind <text>        # ASCII substring + RIP-relative xref scan, no NUL requirement
Where <address>         # block / containing function / previous function
ForceFunc start end entry  # clear + linear disassemble + create function
Decomp entry            # decompile the repaired function
```

`AsciiFind` found the real code references:

| string | code ref |
|---|---|
| `rd3d::CRenderEngine::BeginFrame` | `0x141c40e15`, `0x141c4126b` |
| `rd3d::CRenderEngine::Create` | `0x141c3f902`, `0x141c3fafa`, `0x141c40041`, `0x141c401a8` |
| `rd3d::CRenderEngine::TestDevice` | `0x141c40a21` |
| `rd3d::CRenderEngine::DefineRenderPassIO` | `0x141c3dc3b` |
| `rd3d::CDevice3D12::Create` | `0x141d44877`, `0x141d44a1f`, `0x141d44b94` |
| `rd3d::CDevice3D12::Reset` | `0x141d44fc4`, `0x141d4513d`, `0x141d452bb` |
| `rd3d::CDevice3D12::CreateFrameBuffers` | `0x141d459cd` |
| `rd3d::CDevice3D12::CreateDevice` | `0x141d45fa8` |
| `rd3d::CDevice3D12::SetupSwapChain` | `0x141d46397` |
| `rd3d::CTerrainIsland::SerializeBinary` | `0x141dd791c` |
| `Loaded session terrain has no coarse height map` | `0x141dd7957` |
| `Failed creating vegetate mask` | `0x141dcd8e7` |
| `Base texture data size` | `0x141dd0ed2` |

After `ForceFunc` the functions have real bodies:

| function | body |
|---|---|
| `CRenderEngine::DefineRenderPassIO` | `0x141c3db80..0x141c3dcc5` |
| `CRenderEngine::Create` | `0x141c3f7b0..0x141c402db` |
| `CRenderEngine::TestDevice` | `0x141c40930..0x141c40b51` |
| `CRenderEngine::BeginFrame` | `0x141c40ce0..0x141c412b4` |
| `CDevice3D12::Create` | `0x141d44780..0x141d44d03` |
| `CDevice3D12::Reset` | `0x141d44ef0..0x141d453c2` |
| `CDevice3D12::CreateFrameBuffers` | `0x141d45900..0x141d45b06` |
| `CDevice3D12::CreateDevice` | `0x141d45e50..0x141d461c6` |
| `CDevice3D12::SetupSwapChain` | `0x141d461d0..0x141d46572` |
| `CTerrainIsland::SerializeBinary` | `0x141dd6890..0x141dd7c63` |

## `rd3d::CDevice3D12`

### CreateDevice - decompiled

`FUN_141d45e50` is `CDevice3D12::CreateDevice`. The decisive line:

```c
iVar4 = D3D12CreateDevice(plVar5, 0xc000, &UNK_1451f5840, &plStackX_8);
if (iVar4 != 0) { ... return 0; }
iVar4 = (**(code **)*plVar5)(plVar5, &UNK_1451f38a8, param_1 + 0xb8);
```

- `0xc000` is `D3D_FEATURE_LEVEL_12_0`.
- `plVar5` is the adapter selected by `FUN_141d07680(param_2)`.
- The created device is stored at `param_1 + 0x1f8`.
- The adapter/interface is stored at `param_1 + 0xb8`.
- It logs `rd3d::CDevice3D12::CreateDevice` and
  `Created DirectX12 device with feature level ... for adapter '...'`.
- It converts the adapter name to UTF-16 (`MultiByteToWideChar`-style call with code page `0xfde9`).

### Supporting classes

The binary contains the full DX12 resource layer:

```
CDevice3D12, CCommandAllocatorPool12, CCommandContext12, CCommandList12,
CCommandManager12, CCommandQueue12, CConstantBuffer12, CCPUDescriptorPool12,
CDescriptorHeap12, CDynamicResourcePool12, CEffectFilePass12, CFence12,
CFrameBuffer12, CPermanentGPUDescriptorPool12, CStaticResourcePool12,
CTexture12, CTransientGPUDescriptorPool12, CBreadcrumbBuffer12
```

Also:

```
CEffectFilePass12::CreateGraphicsPipelineStateObject
CEffectFilePass12::DebugCheckRenderTargetFormat
CShaderManager12::GetD3DRootSignature
CGPUInfo::DetermineFastestAdapter
CAftermath::CreateCrashReport
CAmdGpuServices::InitLibrary
```

String evidence:

```
The first display adapter must be the DirectX12 GPU.
CreateSwapChainForHwnd failed!
CreateSwapChain failed!
SetupSwapChain failed!
CreateFrameBuffers() failed!
Increase the size of the permanent GPU descriptor pool '{}'!
Increase the size of the CPU descriptor pool '{}'!
```

`CDevice3D12::Create` / `Reset` / `SetupSwapChain` / `CreateFrameBuffers` are separate functions;
`Reset` handles swap-chain resize, `SetupSwapChain` uses `CreateSwapChainForHwnd`, and
`CreateFrameBuffers` allocates the render-target views.

## `rd3d::CRenderEngine`

### BeginFrame - decompiled

`FUN_141c40ce0` is `CRenderEngine::BeginFrame`. It walks manager arrays at
`param_1 + 0x330..0x338`, checks `EssentialsLoaded`, sets the log fields:

```c
*(undefined **)(lVar21 + 0xa8) = &UNK_1451e48f0;  // RenderEngine.cpp
*(undefined4 *)(lVar21 + 0xb0) = 0x68b;           // line 1675
*(undefined **)(lVar21 + 0xa0) = &UNK_1451e4a40;  // rd3d::CRenderEngine::BeginFrame
*(undefined4 *)(lVar21 + 0x98) = 5;
```

and then iterates the render-pass/session data, calling virtual methods at offsets
`+0x20`, `+0x28`, `+0x38`, `+0x178`, `+0x180`, `+0x188`, `+0x210`, `+0x400`.
The presence of `+0x178/+0x180/+0x188` with a switch over pass kinds `0..4` is consistent with
the `CEffectFilePass12` dispatch.

### Render pass names (from the string table next to `DefineRenderPassIO`)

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
...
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

This is a forward renderer with a **Z pre-pass**, **SDSM shadow analysis**, **SSR**, **reflection**,
**water FFT**, **post effects**, and a separate **post-GUI** pass.

### Render targets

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
RTT_PHYSICAL_WAVES_COLOR_0/1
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

### Material types and vertex layouts

```
MT_MODEL, MT_PARTICLE, MT_CLOTH, MT_PROP, MT_DECAL, MT_COLLISION, MT_CONFIG,
MT_GHOST, MT_AMBIENT, MT_SHADOW, MT_PROBEGRID, MT_SSAO, MT_TERRAIN, MT_SPRITE,
MT_WATER, MT_STREET, MT_SKY, MT_INLANDWATER, MT_MISC, MT_BORDERLINE,
MT_UNDERWATER, MT_ENVIRONMENT, MT_DISTANCECLUSTER, MT_UNDISCOVERED,
MT_POSTEFFECT, MT_DEBUG, MT_HOUDINI, MT_GUI
```

```
NuggetsVertex, ModularBorderlineVertex, PostEffectVertex, OceanVertex, SkyVertex,
QuadVertex, StreetOverlayVertex, StreetVertex, UnderwaterVertex,
StreetTangentVertex, WaterParticleVertex, VolumeLineVtx, GISampleVertex,
WaterVertex, BuildGridVertex, RouteVertex, DClusterVertex, DecalOutlineVertex,
ArrowVtx, DebugVtx, BorderLineVtx, GhostConstructVtx, DecalVertex,
InlandWaterVertex, GUIxel
```

`NuggetsVertex` is the same 16-byte terrain vertex our `NuggetVertexCodec` decodes.

## `rd3d::CSessionTerrain`

Strings and decompilation show a session-level terrain object that owns the **global** terrain
textures, separate from the per-island pages:

```
SessionTerrain m_pHeightTexture
SessionTerrain m_pTintTexture
SessionTerrain m_pGritMapTexture
SessionTerrain m_pSlushMapTexture
cSessionTerrainHeightTex
CStreamedTexture::UpdateBaseTextureData
BaseTextureData
```

`CSessionTerrain::CreateVegetateMask` is a real function; the error string is
`Failed creating vegetate mask!`.

The coarse-height fallback is explicit:

```
Loaded session terrain has no coarse height map. Generating now by ray-casting (slow).
Consider re-saving the session in AnnoEditor.
```

This confirms:
- `CSessionTerrain` owns the session-wide height/tint/grit/slush maps.
- `CStreamedTexture` updates base texture data incrementally.
- If a session has no coarse height map, the engine ray-casts one and warns that the session should
  be re-saved in **AnnoEditor** (the internal editor).

## `rd3d::CTerrainIsland`

`CTerrainIsland::SerializeBinary` (`0x141dd6890..0x141dd7c63`) is the island terrain serializer /
deserializer. The decompiled body reads and writes FileDB tags and populates:

```
Meshes
CTerrainMeshClusterTree
IndexCount
HasMesh
HasMeshArray
LevelSizeX / LevelSizeZ
NodeSizeWS
MaxYArray / MinYArray
UsedMaterialBits
GroundObjects
VertexCount
MaterialIDs2
MaterialAlphas2
MaterialSetFileName
Tints
GritMap / GritMap2
SlushMap
CoarseHeightMap
TintMapLevels
AllNormalMapLevels
WaterFlow
WaterInfos
ActiveMap
GroundTextures
Heightmap
SplatHeightmaps
Coverages
RotationsY
PositionsXZ
Deltas
Downsampled
QuantBits
ScaleFactor
```

It also owns the runtime textures:

```
TerrainIsland MaterialIDTex
TerrainIsland MaterialAlphaTex
TerrainIsland TintTex
TerrainIsland GritTex
TerrainIsland SlushTex
```

The `Deltas`, `Downsampled`, `QuantBits`, `ScaleFactor` fields are the **height-page compression**
metadata we had listed as NOT FOUND. They are serialized by `CTerrainIsland` and consumed by the
terrain compressor/baker. This is the lead for the `.ctt` fine-quantisation formula.

The island serializer writes the terrain fields the viewer's island loader consumes
(`src\IslandEditor.Sequence\IslandSceneLoader.cs`): `MaterialIDs2` / `MaterialAlphas2` (5-bit
IDs/alphas), `Tints`, `GritMap`, `CoarseHeightMap`, `AllNormalMapLevels`. `SlushMap`, `WaterFlow`
and `WaterInfos` are serialized but have no reader under `src` yet.

## Shader evidence (shipped files)

`data/shaders/include/terrain.fxh`:

```
technique TerrainDefault          RenderTarget[0] = RTT_DEFAULT;  VertexLayout = NuggetsVertex;
technique TerrainDefaultSimple
technique TerrainDefaultDetailed  SetHullShader(hsTerrain); SetDomainShader(dsTerrain); Topology = Patch4;
technique TerrainShadow           RenderTarget[0] = RTT_SHADOW;
technique TerrainShadowDetailed
technique TerrainNormalsDepth     RenderTarget[0] = RTT_NORMALS;
technique TerrainNormalsDepthDetailed
technique TerrainReflectionSimple RenderTarget[0] = RTT_REFLECTION;
technique TerrainReflectionDetailed
```

`data/shaders/include/functions_lighting_base.fxh`:

```
Basis for lighting functions (using clustered shading)
NUM_LIGHT_CLUSTERS_X 32
NUM_LIGHT_CLUSTERS_Y 16
NUM_LIGHT_CLUSTERS_Z 16
ClusterLights GetClusterLights(float3 worldPos)
```

`data/shaders/include/constants_light.fxh`:

```
LIGHT_ARRAY_SIZE 4096
FLOAT4_PER_POINT_LIGHT 2
FLOAT4_PER_SPOT_LIGHT 3
FLOAT4_PER_DECAL 5
MAX_POINT_LIGHT_COUNT 2048
MAX_SPOT_LIGHT_COUNT 1365
MAX_DECAL_COUNT 819
```

`data/shaders/include/constants_shadow.fxh`:

```
cUsedShadowPartitions
cShadowMapSize
cShadowSampleOffsets[16]   // Poisson-disc
cShadowPartitionDivision[4]
cCloudShadows
```

`data/shaders/include/constants_terrain.fxh`:

```
cTrnRenderParams  // normal, parallax, self-shadow intensity/length
cTrnUnitScale
cTrnIslandMatrix0/1
cTrnIslandSize
cTrnHeightPageUVFactor / Offset
cTrnChunkOffsetFlip
cTrnNormalPageParams
cTrnChunkLevelParams  // bits 0..3 LOD, bit 4 old normal format
cTrnTintPageParams
cTrnFading
cTrnBakedTexArrayIndex
cNodeNormalMap / cNodeTintMap / cNodeHeightMap / cNodeGranularityMap
cBakedDiffTexArray / cBakedHeightTexArray / cBakedSpecTexArray / cBakedNormalTexArray
```

`data/shaders/include/functions_terrain_internal.fxh` confirms our decoder:

```
#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))
#define UNPACK_TEXCOORD_U(v) (float(v) / 65535.0)
#define UNPACK_TEXCOORD_V(lowByte, highByte) ((lowByte + highByte * 256.0) * 255.0 / 65535.0)
```

and the 5-bit material map:

```
matIDsPart1.x = (packedMatIDs) & 31;
matIDsPart1.y = (packedMatIDs >> 5) & 31;
...
alphasPart1.x = float((packedAlphas) & 31) / 31.0;
```

`data/shaders/fx/water_ocean.fx`:

```
WaterFFT_TriStrip / WaterFFT_TriList
OceanGradients / OceanGradients2          compute shaders
OceanWaveHeightsDownsample / Blur_1 / _2
InitWaveHeightMap / UpdateWaveSpectrumCS
FftCS1 / FftCS2 / OceanFFTWrapUp
```

## Python script layer

`data/script/system/__init__.py` imports `Anno6` classes:

```
Category, Severity, Cheat, RenderEnableFlagType, SessionCameraControl,
TextDisplayMode, LogLevel
```

`data/script/benchmark/benchmark.py` uses the renderer API:

```
render.benchmarkStarted()
render.benchmarkSequenceStarted(id)
render.benchmarkSequenceStopped(id)
render.benchmarkStopped()
session.startSequence(id)
game.setBenchTag(...)
game.fastQuit(2)
Anno6.GameEvents.onSessionLoad / onSessionEnter / onCameraSequenceEnd
```

`data/script/predefs/anno6.pypredef` exposes `Console`, `Game.activateCheat`,
`Cheat.NO_BUILDCOSTS`, `Session.load/save/createDebugWalker/setDebugPPHandle`, `UI.frame`.

So the scripting layer can drive benchmark camera sequences and renderer debug flags, but it does
not expose the `rd3d` internals.

## Bottom line

- The import is correct; the old project's **auto-analysis is incomplete** (1-byte placeholder
  functions), which is why the string search looked empty.
- Targeted `AsciiFind → Where → ForceFunc → Decomp` recovers real code.
- `CDevice3D12::CreateDevice` calls `D3D12CreateDevice(adapter, D3D_FEATURE_LEVEL_12_0, ...)` and
  logs the adapter; the DX12 resource layer is complete (command lists, descriptor heaps, fences,
  PSOs, root signatures).
- `CRenderEngine` is a forward renderer with a Z pre-pass, SDSM shadows, SSR, reflection, water FFT,
  terrain baking, and a post-effect chain.
- `CSessionTerrain` owns the session-wide height/tint/grit/slush maps and can ray-cast a missing
  coarse height map.
- `CTerrainIsland` owns the serialized island pages, mesh cluster tree, material IDs/alphas,
  tint/grit/slush maps, coarse height map, water grids, and the `Deltas/Downsampled/QuantBits/
  ScaleFactor` height-page compression metadata.
