# Render feature inventory — Anno 1800 (`rd3d`)

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Every row cites where it came from. Anything inferred rather than recovered is marked
**[inferred]**. Counts are from the decompiled functions, not from string guessing.

## Counts

| item | count | evidence |
|---|---:|---|
| render engine objects | 1 (`CRenderEngine`, 0x410 B) | ctor `0x141c376e0`, vtables `0x1451f5638`/`0x1451f3fb8` |
| settings objects | 1 (`CEngineSettings`, 0x1b8 B) | ctor `0x141c34cd0`, vtable `0x1451f1968` |
| managers | **40** | `CreateManager` `0x141c3dd70` |
| renderers | **26** | `CreateRenderer` `0x141c3e920` |
| `AddRenderPass` calls | **70** | `RegisterPasses` `0x141c389b0` |
| registered sub-passes | **91** | 70 calls; the 7 shadow calls run once per cascade (×4) |
| pass phases | **16** live ids | 12 phases + 4 shadow cascades |
| global render targets | **75** distinct resource names | `DefineRenderPassIO` `+0x20` → FNV-1a map |
| `RTT_*` predefined targets | **29** (indices 0..28) | `char*[29]` at `0x145f04be0` |
| `DefineRenderPassIO` records | **149** | `0x141c398e0` |
| `IORecord` size | 0x40 B | `RD3D-TARGETS.md` §2 |
| device backends | 2 (D3D12 0x330 B / D3D11 0x300 B) | `0x141d37730` / `0x141d1fa40` |
| `EFormat` → `DXGI_FORMAT` | **46** | table `0x145f04a70` |

Correction: an earlier count of "72 sub-passes", "29 targets" and "48 formats" was wrong. 70
registration calls expand to 91 registrations (the shadow block loops over 4 cascades); there are 29
predefined `RTT_*` indices but **75** distinct resource names in the IO records; and the format enum
has **46** entries — the "48" came from mis-reading the adjacent RTT table.

## Pass phases and their sub-passes

| id | phase | count |
|---:|---|---:|
| 0x0b | Z pre-pass | 6 |
| 0x0d | SDSM screen-space analysis | 1 |
| 4–7 | shadow cascades ×4 | 7 each = 28 |
| 8 | reflections | 5 |
| 9 | wave particles | 1 |
| 0x0a | SSR | 3 |
| 2 | opaque | 21 |
| 0x10 | ocean | 1 |
| 3 | transparent | 19 |
| 0x12 | compute (FFT / physical waves / SSAO) | 3 |
| 0x0e | vegetation generation | 1 |
| 1 | post + post-GUI | 7 |

### Z pre-pass (0x0b)
`Terrain (Z Pre-Pass)`, `Streets (Z Pre-Pass)`, `Decals (Z Pre-Pass)`, `CutOut (Z Pre-Pass)`,
`Model (Z Pre-Pass)`, `Props (Z Pre-Pass)`

### Shadows (4–7, identical set per cascade)
`Terrain Shadow`, `CutOut Shadow`, `Cloth Shadow`, `Physics Shadow`, `Ghost Shadows`,
`Model Shadow`, `Props Shadow`

### Reflections (8)
`Model Reflection`, `Prop Reflection`, `Terrain Reflection`, `Cloth Reflection`,
`Particle Reflection`

### SSR (0x0a)
`Model SSR (Z Pre-Pass)`, `Model SSR`, `Inland Water SSR`

### Opaque (2)
`Terrain`, `Decals before Streets`, `Streets`, `Decals after Streets`, `Debug`, `Models`,
`Props`, `Cloth`, `Distance Cluster`, `Underwater`, `Physics`, `Opaque Ghost Effects`,
`Sky (after opaque)`, `Transparent Models before Water`, `Early Particles`,
`Opaque Arrows (e.g. under-water)`, `Copy Default` + 4 more registered in the same block

### Ocean (0x10)
`Ocean water rendering`

### Transparent (3)
`Render Inland Waters`, `Transparent Models`, `Transparent Props`, `Transparent Cloth`,
`Transparent Physics`, `Transparent Light Volumes`, `Bind ReadOnly Depth`,
`Render Water Effects`, `Transparent Environment`, `Particles After Transparent`,
`Unbind ReadOnly Depth`, `Ghost Transparent`, `Misc (Arrows etc.)`, `Transparent Debug`,
`BorderLine`, `Undiscovered`, `Light Lens-Flares`, `CloudLayer, Rain & Snow etc.`

### Compute (0x12)
`Water FFT simulation`, `Physical waves simulation`, `SSAO`

### Vegetation (0x0e)
`Dynamic vegetation generation`

### Post (1)
`Post Effects`, `Phoenix`, `ImGui`, `Post-GUI Post Effects`, `Copy Depth After Transparent`,
`Copy SSR Source Targets`, `SDSM Screen-Space Analysis` (phase 0x0d)

## The 26 renderers (`+0x230`)

Recovered in full by `RD3D-RENDERERS.md`: 26/26 renderers, **546 vtable slots**, 217 unique slot
targets, all 70 pass callbacks resolved. Renderers are **containers**: `RegisterPass` stores
`renderer->vtable[0x80]()` (which is `AddChild`, `0x141da1a60`) as the pass target, so a pass
callback runs on a freshly created **child** object, not on the renderer.

Each renderer also has an enable bit in `CRenderEngine+0x304` (bit `n`), disabled by bit `n+8`
in `+0x308`.

| id | class | vtable | what it does |
|---:|---|---|---|
| 0x00 | **CMiscRenderer** (proven) | `1451fcbe0` | models/cutout/decals/SSR + GPU model culler (`model_culler.fx`) |
| 0x01 | `Renderer<0x01>` terrain | `1451fc358` | terrain quadtree/LOD, 7 layers, `constants_terrain.fxh` |
| 0x02 | `Renderer<0x02>` props | `1451fc0f0` | props + GPU prop culler (`prop_culler.fx`) |
| 0x03 | `Renderer<0x03>` streets | `1451fc400` | 6 street material buckets, `street.fx` |
| 0x04 | `Renderer<0x04>` decals | `1451fcc90` | decal batches before/after streets |
| 0x05 | **CClothRenderer** (proven) | `1451fd108` | cloth sim + 4 draw modes |
| 0x06 | `Renderer<0x06>` | `1451fd2a0` | empty sentinel, no passes |
| 0x07 | `Renderer<0x07>` SSAO | `1451fbd88` | 6-group compute SSAO, 16 slices |
| 0x08 | `Renderer<0x08>` water | `1451fb800` | FFT waves, physical waves, ocean surface, water effects |
| 0x09 | `Renderer<0x09>` inland water | `1451fc978` | 3 chunks, SSR + opaque |
| 0x0a | **CParticleRenderer** (proven) | `1451fcae8` | 4 particle phases |
| 0x0b | `Renderer<0x0b>` sky | `1451fbe50` | sky dome + scattering |
| 0x0c | `Renderer<0x0c>` copy/post | `1451fc600` | copy, RO-depth bind/unbind, post effects |
| 0x0d | `Renderer<0x0d>` ImGui | `1451fca20` | ImGui draw |
| 0x0e | `Renderer<0x0e>` light | `1451fc890` | light volumes, lens flares, SSR source copy |
| 0x0f | `Renderer<0x0f>` debug | `1451fcd60` | debug lines/overlays (`constants_debug.fxh`) |
| 0x10 | `Renderer<0x10>` ghost | `1451fce28` | ghost shadow/opaque/transparent |
| 0x11 | **CPhoenixRenderer** (proven) | `1451fc4f0` | Phoenix sprites/UI, `constants_phoenix_gui.fxh`, `PHOENIXDUMP` |
| 0x12 | `Renderer<0x12>` physics | `1451fc6d8` | physics debug geometry, 3 modes |
| 0x13 | `Renderer<0x13>` borderline | `1451fd1d8` | border lines / intersecting circles |
| 0x14 | `Renderer<0x14>` arrows/misc | `1451fc7c8` | arrows, build grid, terrain lines |
| 0x15 | `Renderer<0x15>` environment | `1451fd010` | fog/scattering, snow, rain, debris, cloud |
| 0x16 | `Renderer<0x16>` underwater | `1451fc290` | underwater volume |
| 0x17 | `Renderer<0x17>` undiscovered | `1451fc1a0` | undiscovered map + blur |
| 0x18 | `Renderer<0x18>` SDSM | `1451fbf50` | 5 compute dispatches + copy depth |
| 0x19 | `Renderer<0x19>` distance cluster | `1451fcef0` | distance-cluster atlas |

**4 of 26** class names are now proven by content: `CMiscRenderer`, `CClothRenderer`,
`CParticleRenderer`, `CPhoenixRenderer`. The other 22 remain `Renderer<id>` — no logged literal
exists and RTTI is unusable, so they stay unnamed rather than guessed.

### Correction: cloth is 0x05, not 0x0f

An earlier note (and `RD3D-RENDER-MAP.md` §9) put `CClothRenderer` at 0x0f. That is wrong. The
`UpdateClothSimVertexSB` literal is referenced from `0x141d87840`, reached only from vtable
`1451fd108` slot 9 — renderer **0x05**. Renderer 0x0f loads `constants_debug.fxh` and handles only
the Debug passes, so it is the debug renderer.

### Correction: `Dynamic vegetation generation` is a no-op

The pass callback is `0x14004ee00`, a 3-byte `ret`. Vegetation is produced by the props
renderer's GPU culler, not by that pass.

## Render targets (29 predefined + 75 resource names)

`RTT_*` → index is a plain `char*[29]` at **`0x145f04be0`**, with **zero RIP-relative code refs** —
reachable only through that pointer table (readers: the technique parser, the `RenderTargetsN`
serialiser, the debug overlay). The order is **not** string order.

| idx | name | idx | name |
|---:|---|---:|---|
| 0 | `RTT_BACKBUFFER` | 15 | `RTT_WATER_PARTICLES` |
| 1 | `RTT_DEFAULT` | 16 | `RTT_FOAM_PARTICLES` |
| 2 | `RTT_DEFAULT_WITHOUT_DEPTH` | 17 | `RTT_TERRAIN_BAKE` |
| 3 | `RTT_NORMALS` | 18 | `RTT_TERRAIN_GRIT_BAKE` |
| 4 | `RTT_SHADOW` | 19 | `RTT_TERRAIN_BAKE_COMPRESS` |
| 5 | `RTT_REFLECTION` | 20 | `RTT_PROP_VISIBILITY_MAP_BLURRED` |
| 6 | `RTT_SSR` | 21 | `RTT_PROP_DENSITY_MAP` |
| 7 | `RTT_OVERDRAW` | 22 | `RTT_PROP_DENSITY_MAP_BLURRED` |
| 8 | `RTT_DEFAULT_DEPTH_COPY` | 23 | `RTT_SCATTERING_VOLUMES` |
| 9 | `RTT_POST_INTERMEDIATE` | 24 | `RTT_SCATTERING_VOLUMES_DEPTH` |
| 10 | `RTT_SSR_BLUR` | 25 | `RTT_UNDERWATER_BUILDER` |
| 11 | `RTT_SKY_CUBEMAP` | 26 | `RTT_EQUIRECTANGULAR_COLOR` |
| 12 | `RTT_PHYSICAL_WAVES_COLOR_0` | 27 | `RTT_GI_SAMPLE` |
| 13 | `RTT_PHYSICAL_WAVES_COLOR_1` | 28 | `RTT_UNKNOWN` |
| 14 | `RTT_WATER_REFLECTION` | | |

The **75** in the IO records are a different set: `DefineRenderPassIO` carries a resource **name**
at record `+0x20`, resolved to a runtime id through an FNV-1a `name → u32` map. 149 records give 75
distinct names. At bind time the engine patches `+0x10` with the resolved **texture pointer**, which
is why that field looked like an index and wasn't.

Manager: ctor `0x1442200f0`, size `0x128`, vtable `0x1454ca290`, singleton `DAT_1462daf30`, getter
`0x14253ade0`. It is a **process global**, not one of `CRenderEngine`'s 40 manager slots.

Per-target format / size / mips / samples are **not in the EXE** — there is no descriptor table.
Formats come from the effect-file data (RDA) keyed by the same 0..28 index; a dedicated agent is
resolving the exact document path (`RD3D-FXO-SCHEMA.md`).

MSAA: no sample-count field exists in any target structure. It is a **shader define**
(`MSAA_ENABLED`, `SHADER_AA_SAMPLES`, built by `0x141e98260`); no reachable `ResolveSubresource`.

## Device / resource layer

- flip-model swapchain: `FLIP_DISCARD`, 2 buffers, `ALLOW_MODE_SWITCH`, `SCALING_STRETCH`,
  `ALPHA_MODE_IGNORE`, `SampleDesc {1,0}`, `MakeWindowAssociation(hwnd, 7)`, `Present(sync, 0)`
- feature level **12_0 only** (`0xC000`), no fallback
- committed resources, `DEFAULT` heap, `COMMON` state for buffers, `DEPTH_WRITE` for depth
- descriptor heaps + `CopyDescriptorsSimple`; CPU/GPU handles
- command queues / lists / allocator pools; submit = `Close` → `ExecuteCommandLists` → `Signal`
- 45 engine-format → `DXGI_FORMAT` mappings (BC1–BC7 included)
- `ResourceBarrier` is **never called in the device layer** — if barriers exist they are elsewhere

## Binding model (important correction)

There is **no static `b0..bN` / `t/s/u` map in the binary**. Root signatures are built per effect
from the `.fxo` declarations (`0x141d63cc0`), FNV-1a-32 hashed, cached at `+0x238`, and created with
`D3D12SerializeRootSignature(v1)`. Constant buffers are resolved **by name**
(`cbPerFrame`, `cbCamera`, `cbPerContext`, `cbMaterial*`, `cbTerrainRenderParams`, `cbTerrainNode`).
The effect-file language tokens live at `0x145210570`.

Consequence: register numbers are data, not code. They can only be recovered from the shipped
`.fxo` files, not from `Anno1800.exe`.

## Texture streaming (recovered budgets)

`CStreamedTexture` is fully recovered (`RD3D-TEXTURES.md`): vtable `0x1451fa388`, size `0xe0`,
ctor `0x141dcecf0`, plus `SelectLevel`, `RequestPage`, `OnPageReady`, `UploadMipLevels`,
`BuildMipChain`, `ParseStream`, `LoadFromFileDB`.

Per-quality-tier staging budgets (`0x141d69df0`):

| tier | budget |
|---:|---:|
| 0 | 400 MiB (`0x19000000`) |
| 1 | 300 MiB (`0x12c00000`) |
| 2 | 160 MiB (`0x0a000000`) |
| 3 | 40 MiB (`0x02800000`) |
| default | 100 MiB (`0x06400000`) |

Upload admission (`0x141d5b340`): `used + size <= budget - 0x1400000` — a **20 MiB reserve**.
Eviction is reference/page driven; **no size-based LRU exists**, and there is **no 8 MiB cap** in the
engine. (The 8 MiB figure in `docs/anno1800/island/STREAMING.md` is explicitly our editor budget, not game data —
that note is correct.)

There is **no CPU-side BC decode**: compressed blocks go straight to the GPU.

## Format table (cross-verified three ways)

`0x1451f5920` (enum → DXGI), `0x1451ebe70` (enum → bytes/texel) and the DDS-loader switch
`0x141db9090` agree on **45** entries. Terrain-relevant rows:

| enum | DXGI | name | B/texel | used by |
|---:|---:|---|---:|---|
| `0x11` | 56 | `R16_UNORM` | 2.0 | `m_pHeightTexture` |
| `0x21` | 71 | `BC1_UNORM_SRGB` | 0.5 | `IslandBaseTexture`, `m_pTintTexture` |
| `0x27` | 80 | `BC4_SNORM` | 0.5 | `m_pSlushMapTexture` |
| `0x28` | 83 | `BC5_SNORM` | 1.0 | `m_pGritMapTexture` |

## Conflict resolved: two different format enums

**`IslandBaseTexture` format.** `RD3D-TERRAIN.md` §5.7 said "format `0x21`, two 32-bit channels"
(8 B/texel). `RD3D-TEXTURES.md` said `0x21` = `BC1_UNORM_SRGB` (0.5 B/texel), cross-verified three
ways. Both were measuring **different enums**.

Decompiling `CStreamedTexture::UpdateBaseTextureData` (`0x141dd0dc0`) settles the data side:

```c
// destination buffer at this+0xa0, stride 8 bytes per texel
*(u64 *)(*(this+0xa0) + (y * this[0x90] + x) * 8) = *(u64 *)(src + row * 8);

// texture creation
uStack_130._0_4_ = 0x21;                                  // descriptor format field
uStack_130._4_4_ = this[0x90] * 4 & 0xffff | this[0x94] << 0x12;
FUN_140051850(&uStack_c8, L"IslandBaseTexture");          // UTF-16 debug name
FUN_141ebdc40(DAT_1462bc750, &uStack_f8, &uStack_c8, 0);  // CTextureManager::CreateTexture

// upload: one memcpy per row, width*8 bytes
FUN_1443d82b0(dst + pitch * y, src + y * width * 8, width << 3);
```

So in the **`CreateTexture` descriptor enum**, `0x21` means **8 bytes per texel**. In the **DXGI
enum** at `0x1451f5920`, `0x21` means `BC1_UNORM_SRGB` (0.5 B/texel). They are not the same
namespace, and reading one as the other is exactly how the contradiction arose.

`CTextureManager::CreateTexture` (`0x141ebdc40`) only forwards the descriptor to the texture
object's vtable `+0x78`; `CTexture12::Create` (`0x141db9d60`) forwards again through `+0x80`/`+0x88`.
The descriptor-enum → DXGI mapping therefore lives in `CreateResource` `0x141d67d10`, which has not
been traced to the table yet — **NOT FOUND**, and not guessed.

Practical consequence for us: the material-ID/alpha data can be read from the CPU buffer as
**8 bytes per texel** (two 32-bit channels). It must not be decoded as BC1.

Also note: `L"IslandBaseTexture"` is UTF-16, which is why `AsciiFind "IslandBaseTexture"` reports
`(no hits)` — an ASCII scan cannot see it.

## Terrain baking (recovered)

`RD3D-TERRAIN-BAKE.md` + `RD3D-TERRAIN-BAKE-DECOMPILED.txt`.

**Correction:** `FUN_141e0f100` is **not** a dispatch. It is
`CTerrainBakeNode::UploadConstants` — it copies exactly **0xFC (252) bytes** from `node+0x98` into
the per-frame-in-flight slot of `cbTerrainBaking` (`vtbl+0x48` Map/Write, fallback `vtbl+0x38`
shadow + `memcpy`). No technique id, no targets, no thread groups.

The actual GPU work per node is a **4-vertex draw** (`device->vtbl[0x98](device, 4)`) inside
technique **4**, opened by `BakeMaterials` via `BeginTechnique(effect, 4)` → `0x141cdd150`.
Fullscreen passes use the same slot with 6 vertices; compute (`vtbl[0xc8]`) is used only by the mip
kernels and by `CTerrainCompressNode`.

### `cbTerrainBaking` (0xFC bytes, base `node+0x98`)

| offset | contents |
|---:|---|
| `+0x00` | material id (f32) |
| `+0x04/+0x08` | `mat+0xa8` / `mat+0xac` |
| `+0x10/+0x14` | `mat+0xf4` / `mat+0xf8` (arctic) |
| `+0x18/+0x1c` | island size X / Z |
| `+0x20/+0x24` | 1/width, 1/height (mip) |
| `+0x28` | `unitScale` |
| `+0x2c` | `(sizeX · unitScale) / nodeSize` |
| `+0x30/+0x40/+0x50/+0x60` | four float4 matrix rows from `island+0x44…0x70` |
| `+0x70/+0x74/+0x78/+0x7c` | page width / height / scale / valid |
| `+0x80/+0x84` | atlas split ratios |
| `+0x88` | `island+0xbc` |
| `+0x8c` | node texel size (world units) |
| `+0x90` | node 4×4 matrix |
| `+0xd0` | material index |
| `+0xd4` | `desc->qword[7]` |
| `+0xdc` | `desc->dword[8]` |
| `+0xe0` | world origin |
| `+0xe8..+0xf8` | `desc+0x44..0x54` |

`cbTerrainCompress` is **0xBC bytes based at `node+0x60`**, so the earlier node-offset figures
(`ScaleFactor` `+0x80/0x90/0xa0`, `QuantBits` `+0xb0/0xc0/0xd0`) are the same fields expressed as
cb offsets `+0x20/+0x30/+0x40` and `+0x50/+0x60/+0x70`. No arithmetic on them happens in the
binary — the packing is shader-side.

### Baked outputs

7 arrays at `island+0x680…0x6B0`, named from `island+0x2F8/0x368/0x388/0x3D8/0x3F8/0x448/0x478`
(runtime, from `terra_01.xml`). The creation descriptor is a degenerate fallback
(`{2,2,fmt=0,w/h=0,0x00010000,|=0xFFFF00,mips=0,flags&=0xF0}`), so size/format/mips come from the
named streamed resource, not the descriptor.

Plus 4 per-material arrays at `mat+0x100…0x118`, **4 mips** each, with shipped defaults:

```
default_diffuse.png        @ 0x1451f5b20
default_normal.png         @ 0x1451f5ba0
default_height.png         @ 0x1451f5c00
default_terrain_spec.png   @ 0x1451f5c60
```

### Bake order

```
RunPending 0x141da5590
 → BakeAll 0x141de5840        gates: job flags, IsReady, device idle,
                                    CheckMaterialsLoaded, texel size <= 64
 → transform into cb
 → BakeMaterials 0x141de6d00
      wait fence 7
      bind cMaterialIDTex = island+0x498, cMaterialAlphaTex = island+0x4a0
      FindPageTexture(island+0x4c0) -> cNormalPageTex / cHeightPageTex, cb +0x70..+0x7c
      material pass A tech 0/1, pass B tech 2/3, ground materials
      wait fence 0
      BeginTechnique(4) per pass -> per node Bake -> Draw(4)
 → BakeMipLevels(level 0)
 → for k = 1,2: bind cMipGen*, upload cb, wait fence 7,
                 RunTechniqueFullscreen(tech 5, Draw 6),
                 BakeMipLevels(level k)  (compute techs {6,8,9,7}, 16x16 groups + slice copy)
```

**There is no per-frame node budget** (the whole vector is iterated) and **no bake render-pass id**
— baking is job-queue driven, not part of the pass graph.

### Interesting negative

The table at `0x1451fa200` is **not** an MSVC vtable: slots 1–6 and 18 hold material name strings
(`"SandDiffuse"`, `"SandNormal"`, `"RockDiffuse"`, `"RockNormal"`, `"WeedDiffuse"`, `"WeedNormal"`,
`"Diffuse"`) and slots 26–27 hold ints. `CTerrainBakeNode::Bake` has no pointer anywhere, so it is
not virtual; the node is the singleton `*(DAT_1462bc758+0xc8)`.

## Shader manager (recovered)

`CShaderManager` is **manager id 4**, created by `CRenderEngine12::CreateManager` `0x141d378e0`
case 4: `new(0x260)` → ctor `0x141e97670` → singleton `DAT_1462d7880`.

| item | value |
|---|---|
| size | `0x260` (base 0x000–0x1ff, derived 0x200–0x25f) |
| primary vtable | `0x1451f2fa0` (28 slots) |
| secondary vtable | `0x1451f3088` (15 slots) |
| effect map | `+0x228` `wstring → CEffectFile*` |
| root-sig cache | `+0x238` `FNV1a32 → {valid, ID3D12RootSignature*}` |
| static samplers | `+0x248`, stride `0x34` |
| PSO creator | `+0x200` |

Key methods: `Create` slot 3 (`141d57a40`), `Release` slot 4 (`141d57c60`), `Update` slot 12
(`141d57d80`, flushes `pso_cache.xml`), `SetShaderModelDefines` slot 15 (`141d581e0`),
`CollectStaticSamplers` slot 26 (`141d5a6b0`), `UnloadEffect` slot 27 (`141d5a820`).

**No `ID3D12Device::CreateVertexShader` / `CreatePixelShader` exists.** DXBC blobs go straight into
the PSO descriptor; only device `vtbl+0x80` and `vtbl+0x58` are used. `D3DCompile` / `D3DCreateBlob`
are imported but their thunks have no `E8/E9` caller — **dead imports, no runtime HLSL compilation**.

Input-layout semantics are a static `.rdata` table at `0x1451fd4a0` (8 names:
`SV_POSITION, NORMAL, TANGENT, BINORMAL, TEXCOORD, …, BLENDWEIGHT, BLENDINDICES`), formats at
`0x1451f4f30`, slot class at `0x1451f4038`; element stride `0x20`.

Disk cache: **`pso_cache.xml`** in the `+0xe0` directory (`<root>data/shaders/`), written only when
the PSO cache is idle and ≥10,000 frames since the last write.

Root-sig cache has **no cap, no LRU, no invalidation** — destroyed only by `Release`. Hot reload
exists (`141e98090`, invalidator slot 25) and excludes names containing `L"gui"`.

## Animation / skinning / cloth (recovered)

| item | value |
|---|---|
| skin matrix | **0x30 B = 12 floats**, 3 × `float4` row-major, translation in column 3 (row-vector convention) |
| evaluation | CPU per frame (`FUN_142399ea0`), appended into `CMiscRenderer+0xc0` |
| bone count | `*(int*)(mesh + 0xc8 + lod*0xa0)` |
| GPU buffer | **`ModelMatrixBuffer`**, stride `0x30`, capacity `(bones+0xfff)&~0xfff` (multiple of 4096), Map→memcpy→Unmap each frame (`141d944d0`), bound as SRV slot 3 |
| per-instance base index | bits 0..19 of `instance+0x50`; LOD in bits 20..31 |
| influences per vertex | up to **16** (`NUM_BONES_PER_VERTEX`), semantics `BLENDWEIGHT`(6)/`BLENDINDICES`(7) |
| skeleton link | 0x58 B (position, quaternion, parent at `+0x3c`); pose values 0x1c B |

Cloth simulation is **CPU, not compute** — `FUN_141c850e0(cloth, dt)`: LOD pin propagation → bind
rest pose → zero forces → distance constraints → pin relaxation → gravity/wind →
`(pow(k,lod)*k2-k3)-2` iterations of solve+Verlet → pin-to-bind lerp → external force providers →
5 final constraint passes. Buffers: pin 4 B, prev/pos/force 12 B per vertex;
`m_pClothSimVertexSB` stride **0x18**, minimum 4096, uploaded per frame at `obj+0xd4 * 0x18`.
There is **no cloth compute shader** — only `cloth.fx` + `constants_cloth.fxh`. The sole compute
effect in the model path is `model_culler.fx`.

## Effect-file (`.fxo`) schema (recovered)

`RD3D-FXO-SCHEMA.md` + `RD3D-FXO-SCHEMA-DECOMPILED.txt`.

```
EffectFile                                  0x1451eacf8  (FUN_141cdd660)
├ GlobalDefines/*      0x1451ec398  {Name, Value}
├ LocalDefines/*       0x1451ec388  {Name, Value}
├ Shaders/*            0x1451ec3c0  {Name, Values, Type, NextType, SourceHash,
│                                     ByteCodeSize, ByteCode}
├ RenderStateBlocks/*  0x1451ec3a8  {Name, States/* {Type, Value}}   FUN_141f31db0
├ SamplerStateBlocks/* 0x1451ec3d8  same shape
├ LocalResourceConstants/*   0x1451ec2b8  {Name, Format, Type, Index}  FUN_141e31310
├ GlobalResourceConstants/*  0x1451ec340  same
├ LocalConstantBuffers/*     0x1451ec328
├ GlobalConstantBuffers/*    0x1451ec370
├ TemplateConstantBuffers/*  0x1451ec358  {Name, Elements, …}
└ Techniques/*         0x1451ec3c8  (FUN_141d4f340 → FUN_141e30890)
     Name, VertexLayout 0x1451ed5c8, Topology 0x1451ed540
       (18-entry enum @0x145f04710, default "PointList"),
     RenderTargets0..7  (stride 0x28),
     Passes/*, RootSignatureName 0x1451f8570,
     RootSignature/* 0x1451ed580 {TemplateName, RootFlags, Parameters/*,
                                  ContainsGlobalDescTable}
       Pass (FUN_141e2b030): Name, then VertexShader/HullShader/DomainShader/
         GeometryShader/PixelShader/ComputeShader, each
         {Name, PrecompiledShaderFileName, NextType, UniformParameterValues, SourceHash},
         then StateBlocks{StateBlockName0..7}
```

### Render-target slot (40 bytes, `FUN_141f31e80`)

```
+0x00  Type            serialised through the RTT table (Type=1 -> "RTT_DEFAULT")
+0x04  Predefined      OR  DynamicColor0..7 (+0x04..+0x20) + DynamicDepth (+0x24)
```

Values are **names**, not numbers. `Predefined` holds an `RTT_*` name; the dynamic branch holds
`EFormat` names from the 46-entry table at `0x145f04a70` (e.g. 1=`D16`, 2=`D24S8`, 3=`D32FS8`,
4=`D32F`, 29=`R32G32B32A32F`, 45=`NULL`).

`RTT_*` name → index is `FUN_141c43310` (generic enum attribute), reached from `FUN_141f31e80`.

### Correction: `FUN_141e30890` is not a format source

The render-target agent concluded "formats come from the effect-file data keyed by the same 0..28
index (`FUN_141e30890` → `FUN_14009c2d0`)". That is wrong. `FUN_141e30890` is the **technique**
serialiser (Name / VertexLayout / Topology / RenderTargets0-7 / Passes), and its `FUN_14009c2d0` call
is just the `Name` string read — `FUN_14009c2d0` is a plain `u16` → string table getter.

### Definitive negative: predefined targets have no format in the schema

For a **predefined** target the slot is a closed 40-byte record with **no** format, size, mip,
sample or clear field — 11 attribute writers total, all accounted for. A pixel format appears **only**
in the dynamic branch (`DynamicColor0..7`, `DynamicDepth`).

So the concrete formats for `RTT_*` indices cannot come from the `.fxo`. The remaining source is the
**PSO cache**, whose `D3D12_GRAPHICS_PIPELINE_STATE_DESC` carries `RTVFormats[8]` and `DSVFormat`
(see the pass-state-binder section). That is what `RD3D-PSO-CACHE.md` is resolving.

## Pass state binder (recovered) — corrects the barrier assumption

`RD3D-PASSBIND.md` + `RD3D-PASSBIND-DECOMPILED.txt`.

**Correction:** the four `0x141cdd*` functions are **not** a barrier/state translator. They contain
**zero D3D12 calls** — only TLS-context field writes (`ctx+0x128/+0x130/+0x168`) and three virtual
dispatches. The earlier claim that "the actual `ResourceBarrier` call is inside `0x141cdd…`" is
refuted.

**There is no explicit barrier and no implicit `OMSetRenderTargets` transition.** The binder
delegates to `resource->vtable[0x50]`. `pass+0x30d8/+0x30e0/+0x30e4` is a **single-entry
redundant-bind cache** `(texture, state, subresource)` initialised to `(0,-1,-1)` — not a barrier
tracker.

### `IORecord` `a` / `b` / `c` — resolved

| `a` | meaning |
|---:|---|
| 0 | buffer / raw typed-buffer view |
| 2 | texture read-write (UAV) |
| 3 | texture write target |
| 4 | texture write target (alt slot) |

`a == 1` never occurs. Hard invariant across all 149 records: **`a == 0` ⟹ `b == 0x15`**.

| `b` | `EFormat` | DXGI |
|---:|---|---:|
| 4 | `D32F` | 40 |
| 5 | `R8G8B8X8` | 88 |
| 8 | `R8G8B8A8_SRGB` | 29 |
| 0x15 | `R32_UINT` | 42 |
| 0x16 | `R16G16F` | 34 |

| `c` | meaning |
|---:|---|
| 0 | per-pass transient (`defaultDepth`, `ssrMain`, `ssao*`) |
| 1 | per-draw / per-object (`modelMatrices`, `clothSimVertexSB`) |
| 2 | previous-frame / history read (`depthAfterTransparent`, `ssrBlurLastFrame`) |
| 4 | next-frame / ping-pong write (`physWavesNext`) |
| 6 | scratch / temporary (`fftH0`, `fftOmega`, `fftHt`, `fftDxyz`) |

### Render-state enums — fully resolved

Built by `0x141ce2c30` as `name → index` maps into `DAT_1451f39a0` (47 entries). Keys are
D3D9-style: `ZEnable`=1, `ZFunc`=2, `ZWriteEnable`=3, `FillMode`=4, `CullMode`=5,
`AlphaBlendEnable`=6, `IndependentBlendEnable`=7, `AlphaToCoverageEnable`=8, `SrcBlend`=9 …
`ColorWriteEnable`=0x21, sampler state 0x22–0x2c.

| enum | values |
|---|---|
| Bool | `FALSE`=0 `TRUE`=1 |
| Comparison | `NEVER`=2 `LESS`=3 `EQUAL`=4 `LESS_EQUAL`=5 `GREATER`=6 `NOT_EQUAL`=7 `GREATER_EQUAL`=8 `ALWAYS`=9 |
| BlendOp | `ADD`=10 `SUBTRACT`=11 `REV_SUBTRACT`=12 `MIN`=13 `MAX`=14 |
| Blend | `ZERO`=15 `ONE`=16 `SRC_COLOR`=17 `INV_SRC_COLOR`=18 `SRC_ALPHA`=19 `INV_SRC_ALPHA`=20 `DST_ALPHA`=21 `INV_DST_ALPHA`=22 `DST_COLOR`=23 `INV_DST_COLOR`=24 `SRC_ALPHA_SATURATE`=25 `SRC1_COLOR`=26 `INV_SRC1_COLOR`=27 `SRC1_ALPHA`=28 `INV_SRC1_ALPHA`=29 |
| Cull | `CW`=30→FRONT `CCW`=31→BACK `NONE`=32 |
| StencilOp | `KEEP`=33 `REPLACE`=34 `INCR`=35 `DECR`=36 `INVERT`=37 |
| Fill | `SOLID`=38 `WIREFRAME`=39 |
| Address | `WRAP`=40 `CLAMP`=41 `MIRROR`=42 `BORDER`=43 |
| Filter | `POINT`=44 `LINEAR`=45 `ANISOTROPIC`=46 |

### The PSO state struct is a literal `D3D12_GRAPHICS_PIPELINE_STATE_DESC`

**0x290 bytes**, verified field-by-field:

| offset | field |
|---:|---|
| `+0x78` | `BlendState` |
| `+0x1c0` | `SampleMask` |
| `+0x1c4` | `RasterizerState` |
| `+0x1f0` | `DepthStencilState` |
| `+0x240` | `NumRenderTargets` |
| `+0x244` | `RTVFormats[8]` |
| `+0x264` | `DSVFormat` |
| `+0x268` | `SampleDesc` (`Count` `+0x268`, `Quality` `+0x26c`) |

This is what makes the 69 MB `pso_cache.xml` parseable: the per-target formats and the MSAA sample
count are at known offsets inside the cached blob.

`SampleDesc` is `{1,0}` **unless** a sub-target reports `+0x34 == 6`, in which case the global MSAA
pair at `DAT_1462bc600+0x318` (count) / `+0x31c` (quality) is used. So MSAA *is* configurable, but
gated on that sub-target flag — not on a shader define alone.

## Shadows and water (recovered)

`RD3D-SHADOW-WATER.md` + `RD3D-SHADOW-WATER-DECOMPILED.txt` (58 functions).

### SDSM (renderer `0x18`, `DAT_1462bc668`, vtable `0x1451fbf50`)

`Init 141da1ba0` loads `data/shaders/fx/shadow.fx` with these `.rdata` defines:

```
Z_REDUCTION_THREADGROUP_DIM  = 16      Z_REDUCTION_THREADGROUP_SIZE = 256
Z_REDUCTION_TILE_SIZE        = 128     SDSM_LIGHTSPACE_ARRAY_SIZE   = 1024
SHADOW_MAP_CASCADE_COUNT     = 4       NUM_GRID_HIGHLIGHT_CONSTANTS = 5
```

Three targets: `ShadowSDSMTempBuffer(SB)` (`0x70`×`0x70`), `ShadowInfo0(SB)`, `ShadowInfo1(SB)`
(`0x200`×`0x80`); slot 13 (`141da2280`) **swaps `+0x38`↔`+0x40` every frame**.

Pass `0x0d` gates on `shadowmgr->IsEnabled()`, `shadowmgr+0x204 == 4`, effect `+0x151` and
`DAT_1462d7748+0x388 == 0`; clears 5 UAVs, binds 5 SRVs
(`shadowInfoTemp`, `shadowInfo`, `shadowInfoLastFrame`, `shadowMapDepth`, `depthAfterTransparent`),
uploads **cbShadowSDSM (0x54 B)**, then technique 0 = 5 passes:

| pass | dispatch |
|---|---|
| 0 | 1×1×1 |
| 1 | `(w>>7)+1, (h>>7)+1, 1` |
| 2 | 1×1×1 |
| 3 | `(w>>7)+1, (h>>7)+1, 1` |
| 4 | 1×1×1 |

Pass `0x01` = `Copy Depth After Transparent`: clears `shadowMapDepth` and `depthAfterTransparent`,
technique 1, one 16×16-group dispatch over the viewport.

### Cascade scheme

`CShadowManager` (`DAT_1462bc718`, vtable `0x145207138`, ctor `141e9da70`). `Update 141e9e3a0`
maps the configured count `+0x1ec` (default **4**) to the active count `+0x204`:

```
4 → (141eaccd0 ? 3 : 2)      3 → 3      2 → 2      5 → 5      6 → 4      0 → 0
```

`141eaccd0` = `clamp(1 − cam+0x134·0.45, 0,1) < |dot(lightDir, camForward)|` — a sun near
perpendicular drops 4 → 3 cascades. Cascade vector at `+0x548`, **stride 0x30**; mask `+0x208`
(`1/2/4/0x10/8`); per-object masks `{0x10,0x20,0x40,0x2000}`, and with 4 active cascades
`141e9ea20` returns `0x2070` unconditionally. Light-space origin is snapped by texel
(`0.005/0.015/0.018`, `floorf`). **cbShadow = 0x194 B**.

Shadow volume: near plane + frustum side planes vs light dir + a light plane at
`−(min dot) − 192.0f` + 3 camera planes.

**Depth bias** = `clamp((dist−1.96)·−0.5) · clamp((dot−0.8)/0.2) · 0.9` (cbShadowSDSM+0x50),
plus the −192 plane extension and `+0x1f8 = 0.2`.

### Water (renderer `0x08`, `DAT_1462bc658`)

`water_ocean.fx` defines: `FFT_MAP_SIZE 512`, `FFT_MAP_SIZE_DIV 256`, `ACTUAL_DIM 512`,
`IN_WIDTH 516`, `OUT 512×512`, `ADDRESS_OFFSET_DX 262144`, `DY 524288`, `PATCH_BLEND 35/320`,
`CS_BLOCK 16×16`, `COHERENCY 128`. `water_effects.fx`: `PARTICLE_MAP_SIZE 96`, reciprocal 1/96.

Pipeline:

1. **FFT simulation** `141d1a1b0` → `141d18260` + technique `0x0b` (`16×16×1`); two propagation
   steps `141d185b0(sim,1/0)` = techniques 2/3 (`32×32×1` = 512²), ping-pong
   `sim+0x1a0 ↔ +0x1a8`; then techniques 7/8 (`32×32`) with a 0x18-B cb and an indirect draw
   `141d14860`.
2. **Ocean surface** `141d1a460`: 5 SRVs, then `141d1aa10(…,0)` and `(…,1)` = two layers over the
   cascade vector at `+0x4658` (**stride 0x24**).
3. **Water effects** `141d1ba30` + `141d1b850` + `141d70fd0` (0x28-B cb) + `141d1cbe0`
   (technique 7 of `water_effects.fx` ×3, 4 vertices), constants `{96, 96, 2304, 1/96}`.
4. **Physical waves** `141ec5540`: 4-way ping-pong at `+0x194`, SRV `shadowMapDepth` slot 1,
   dispatch `((settings+0xf8 + 7)>>3)²` groups.
5. **Inland water** (`0x09`): 3 chunk lists at `DAT_1462bc7b0+0x30/0x48/0x60`; `141e42270` uses
   techniques **`{0,1,2}`** — this **corrects** the earlier `{1,2,3}` — plus `(chunk 1, tech 3)` for
   the `+0xe0` shoreline; `141e42360` = SSR with technique 4 (chunk 1 → 5); `141e42910` binds
   `watermgr+0xa8/0xb0/0xb8/0xc0` and a 0x38-B per-node block.

### Ambient XML → GPU

`141c70b20` is the deserialiser. `<Water>` → `CAmbientSettings`:

```
+0xb2c WindStrength      +0xb30 WaveAmplitude   +0xb34 WaveChoppiness
+0xb38 WaveSize          +0xb3c WindDamping     +0xb40 WaveSeed (int)
+0xb44 ViewDepth         +0xb48 LightDepth      +0xb4c Absorption
+0xb50 CausticsIntensity +0xb54 WaterColorDeep  +0xb60 WaterColorShallow
```

GPU-side consumers: `cbOceanFFT` (0x18 B), `cbWater` via `watermgr+0x4670`,
`cbWaterReflection` via `watermgr+0x4678`, `cbParticleWaveConstants` = `{96,96,2304,1/96}`.

## Render-target formats — the mechanism is now known

Three routes were exhausted before the mechanism was found:

| route | verdict |
|---|---|
| descriptor table in the EXE | none exists (`RD3D-TARGETS.md`) |
| `.fxo` document | predefined targets store only an `RTT_*` **name** (`RD3D-FXO-SCHEMA.md`) |
| `pso_cache.xml` | payload is `ID3D12PipelineState::GetCachedBlob()` — **the desc is never stored**; a scan of every 4-byte offset in all 1,588 payloads found 0 `RTVFormats`/`DSVFormat`/`SampleDesc` signatures (`RD3D-PSO-CACHE.md`) |

The answer is in `CEffectFilePass12::SetupRenderTargetFormats` (`0x141d4c010`), which has two
branches on the slot `Type`:

**Type == 2 (dynamic)** — formats come straight from the effect document:

```c
desc->DSVFormat       = table[ param_3[9] ];
desc->NumRenderTargets = 0;
if (param_3[1]) { desc->RTVFormats[0] = table[param_3[1]]; NumRT = 1; }
… param_3[2..8] …
```

**Type == 1 (predefined)** — the format comes from a render-target **object**:

```c
plVar4 = *(longlong **)(DAT_1462bc750 + 0x2a0 + index * 8);   // target object by RTT index
lVar7  = (*plVar4->vtbl[1])(plVar4);                          // descriptor
iVar2  = *(int *)(lVar7 + 0x3c);                              // depth format index
bVar5  = (*(int *)(lVar7 + 0x34) == 6);                       // MSAA flag
for (i = 0; i < 8; i++) {
    lVar7 = (*plVar4->vtbl[0])(plVar4, i);                    // MRT slot i
    if (lVar7 == 0) break;
    if (*(int *)(lVar7 + 0x38) != 0) stack[n++] = *(int *)(lVar7 + 0x38);   // colour format
    if (i == 0 && *(int *)(lVar7 + 0x34) == 6) bVar5 = true;
}
desc->DSVFormat        = table[iVar2];
desc->NumRenderTargets = n;
… table[stack[k]] -> RTVFormats[k] …
if (bVar5) { SampleDesc.Count   = *(uint *)(DAT_1462bc600 + 0x318);
             SampleDesc.Quality = *(uint *)(DAT_1462bc600 + 0x31c); }
```

`table` is the format table at **`0x1451f5920`**. So a predefined target carries:

* colour format at **`+0x38`**
* depth format at **`+0x3c`**
* MSAA flag at **`+0x34`** (value 6 ⇒ multisampled)

The remaining step is where those objects are created and what formats they are given — a dedicated
agent is on it (`RD3D-RTT-DEFINITIONS.md`).

## `.text1` — 320 MB of code, 10 % analyzed

The largest open item is not a renderer question. See `TEXT1-COVERAGE.md`:

| block | size | functions | body bytes | coverage |
|---|---:|---:|---:|---:|
| `.text` | 82,608,128 | 217,630 | 77,152,536 | **93.4 %** |
| **`.text1`** | **320,851,968** | **54,705** | **32,796,683** | **10.2 %** |

`.text1` is RWX, entropy ≈ 6.7, decompiles to sane C, and its functions are spread uniformly
across all 320 MB. Ghidra simply did not analyze ~288 MB of it. Every thunk we marked
"not decompiled" (`0x14f9b28a0`, `0x14f97a4b0`, `0x14f931440`) lands there.

## Render-target formats — resolved

`RD3D-RTT-DEFINITIONS.md` + `RD3D-RTT-DEFINITIONS-DECOMPILED.txt`.

The formats are **code immediates**, not a data table. Chain:

* `DAT_1462bc750` is an **8-byte global pointer**, `0` in the file, set at runtime by the
  `CTextureManager` base ctor `FUN_141ebaf30` (`DAT_1462bc750 = param_1`).
* The object is `CTextureManager` (base `ITextureManager`), created by `FUN_141d378e0`/`0x141d1d0b0`
  `case 3` (`new` 0x540 / 0x4d0 → vtable `0x1451f3300` D3D11 / `0x1451f4ca8` D3D12). Its ctor ends
  with `memset(this+0x2a0, 0, 29*8)` — the predefined-target array.
* The writer is **`ITextureManager::CreatePredefined` `0x141ebe620`** (virtual slot `0xb8`):

```c
if (rttIndex < 0x1c && tex) { lock(m_pPredefinedCS);
    this[0x54 + rttIndex] = tex;      // == 0x2a0 + rttIndex*8
    notify(...); unlock(); }
```

Because it is tiny it is **inlined** at 5 more sites, which is why a plain xref search only finds 17
of the 22 registrations.

### Target descriptor (stack-built, per slice)

| offset | meaning |
|---:|---|
| `+0x20/+0x24` | width / height |
| `+0x28/+0x2c/+0x30` | `1/1/1` — `1/6/3` for the sky cubemap |
| `+0x34` | kind: **2** plain, **5** cube, **6** MSAA (computed from the backbuffer MSAA query) |
| `+0x38` | colour `EFormat` |
| `+0x3c` | depth `EFormat` |
| `+0x40` | flags |
| `+0x44/+0x48` | `1.0f` |
| `+0x4c..+0x5c`, `+0x60` | not decoded |

### Verified rows

| idx | name | colour | depth | size |
|---:|---|---|---|---|
| 1 | `RTT_DEFAULT` → `RT_DEFAULT_DEPTH` | 8→29 (HDR 27→10) | 3→20 | backbuffer |
| 2 | `RT_DEFAULT` | same | none | backbuffer |
| 3 | `RTT_NORMALS` | 32 `R11G11B10F`→26 | — | — |
| 6 | `RTT_SSR` | `SSR_MainColor/Gloss/Depth` (3 MRT) | 3 | — |
| 8 | depth-only copy | — | 3 | — |
| 9 | `RT_INTERMEDIATE_0` | 6→28 | — | + MSAA |
| 10 | `SSR_Blur0` | 8→29 | — | — |
| 11 | `RTT_SKY_CUBEMAP` | 27→10 | 3 | 64×64, kind 5 |
| 17/18 | terrain bake / grit bake | 6/11/12 (+6) | — | 512² |
| 19 | bake compress | 28 `R16G16B16A16_UINT` | — | 128² |
| 20 | prop visibility | 6→28 | — | caller |
| 23 | scattering volumes | 27→10 | — | — |
| 24 | scattering depth | — | 3 | — |

### Five targets are never registered

`RTT_OVERDRAW` (7), `RTT_FOAM_PARTICLES` (16), `RTT_UNDERWATER_BUILDER` (25),
`RTT_EQUIRECTANGULAR_COLOR` (26), `RTT_GI_SAMPLE` (27) have **no registration at all** — no direct
call site, no inlined `mgr[0x54+i]` store, and `"RT_OVERDRAW"`, `"RT_FOAM"`,
`"RT_EQUIRECTANGULAR"`, `"RT_GI_SAMPLE"` do not exist as strings anywhere in the image.
(`"RT_UNDERWATER"` exists but has no reference.) A pass declaring one of them fails
`SetupRenderTargetFormats` and returns 0.

Slot 28 `RTT_UNKNOWN` is rejected outright by the `index < 0x1c` bound.

### Correction: the format table is 46 entries

`0x1451f5920` is `u32[46]` (indices 0..45, `[45] = 0`). The "48" in `RD3D-SHADERS.md` §7 is wrong —
its rows 46/47 are the first two `RTT_*` name pointers, i.e. the adjacent table.

No mip field exists in the descriptor at all, so **per-target mip counts are genuinely absent**.

## Post-processing

There are **no named bloom/tonemap/SMAA/DOF/motion-blur functions**. The chain is compiled from a
DSL (`CPostSequenceCompiler`/`Lexer`/`Parser`) and driven by `CEngineSettings` XML keys
(`Exposure` 0.63, `ToneMappingEnabled` 1, `ToneMappingMaxLinear` 0.8, `ToneMappingWhite` 1.3,
`BloomBias` 1.8, `BloomBrightness` 0.65, `GlowBrightness` 2.8 in `Moderate_01.xml`).
