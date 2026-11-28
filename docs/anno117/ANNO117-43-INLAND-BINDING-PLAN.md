# Anno 117 inland water — shipped-DXBC binding plan

Game: 117        Topic: inland
Status: active
Status note: **plan + data layers done, GPU binding not started.** Everything below cites the shipped
Last verified: 2026-11-16 (mtime)
Supersedes: -        Superseded by: -
data or the captured frame; the two `INFERRED` rows are marked and are the only open interpretation
in the register mapping.

The four data layers are built and tested:

| layer | file | pinned by |
|---|---|---|
| 48-byte vertex record + builder | `src/IslandEditor.Viewer/Water/InlandWaterVertex117.cs` | `InlandWaterVertex117Tests` |
| `cbInlandWater` block (0xA0) | `src/IslandEditor.Viewer/Water/InlandWaterConstants117.cs` | `InlandWaterConstants117Tests` |
| register tables (PSV0) | `src/IslandEditor.Formats/Effects/DxilShader.cs` | `DxilShaderTests` |
| input signature (ISG1) | same | `DxilShaderTests` |

## 1. The target-format constraint (the largest structural change)

The shipped 117 inland pipeline renders into the engine frame's `MT_INLANDWATER` targets, and the PSO
formats are fixed by the shaders:

| pass (frame 12088 event) | render targets |
|---|---|
| inland surface + cutout (17487–17597) | **2003 `R11G11B10_FLOAT`** + **2004 `R8_UNORM`** |
| reflection mask (11658–11697) | 1992 `R16G16B16A16_FLOAT` + 1658 `R16G16_FLOAT` |
| wetness mask (11555–11595) | 1986 `R8_UNORM` |

Source: `CAPTURE-12088-WATER-PASSES-2026-11-15.md` §4 (rows 58–76).

The viewer's water pass renders into one `R16G16B16A16_FLOAT` target (`WaterPass.cs:972`). A shipped
PSO cannot be created against a different target format, so the binding needs the shipped target chain
created (2003/2004 + the frame depth used by capture resource 1662), the inland draws into it, and a
composite of that pair into the viewer's scene colour. That composite is currently engine-side and is
**not yet recovered** — it is the same class-8 gap as the pass itself.

## 2. Root signature (from the PSV0 tables, round 22)

| param | type | registers | contents |
|---|---|---|---|
| 0 | root CBV | `b0 space1` | `cbInlandWater` (0xA0 block, round 21). The shipped include declares it `shared root_descriptor cbuffer cbInlandWater` (`constants_inland_water.fxh:11`), which is why it is a root descriptor and at `space1` |
| 1 | descriptor table, CBV | `b1..b2 space1` | `cbInlandWaterGlobal` and `cbWater` (both declared `shared cbuffer` in `constants_inland_water.fxh:42` and `constants_water.fxh`). **INFERRED**: the space-1 register set is exact, the name-to-register order inside the space is not in the DXIL container |
| 2 | descriptor table, CBV | `b0..b2 space0` | the engine globals (camera / per-frame / scattering). **INFERRED** by elimination: the effect's own includes declare only the three CBs assigned to space 1, and the viewer's water path already supplies these three per frame |
| 3 | descriptor table, SRV | `t0..t60 space0` | 13 typed SRVs (t6, t7, t14, t17, t21, t22, t23, t30, t31, t37, t39, t41, t42) + 3 structured (t58, t59, t60) |
| 4 | descriptor table, SRV | `t0..t11 space1` | 9 typed SRVs (t3..t11) |
| 5 | descriptor table, Sampler | `s0..s11 space0` | 7 samplers (s0, s3, s4, s5, s6, s8, s11) |

`psRiverDepthOnly` and `psInlandWaterClearDepth` declare **no** resources: their PSOs need only the
depth/stencil state and the same input layout.

`vsRiver`/`vsLake` each declare two resources: the `b0 space1` CBV and one `SRVStructured` at
`t59 space0` (a global structured buffer shared by the engine's vertex stages).

Note on the source: the cbuffers' *bodies* are shipped (`constants_inland_water.fxh`), but the
engine's binding model (which cbuffer lands in which space/register) is only visible through PSV0 —
the shipped shaders carry no `register(...)` annotations. The `space 0`/`space 1` split with
3+3 CBVs is the direct PSV0 evidence; which space-1 name is b0/b1/b2 is inferred.

## 3. PSOs

| pass | VS | PS | topology | targets | depth / stencil |
|---|---|---|---|---|---|
| river surface | `vsRiver` | `psRiver` | triangle **strip** | 2003 + 2004 | reverse-Z `GREATER`, no depth write; stencil `NOT_EQUAL` ref 10 mask 2, pass `REPLACE` (write mask 8) |
| lake surface | `vsLake` | `psLake` | triangle **list** | 2003 + 2004 | same |
| depth-only (rivers) | `vsRiver` | `psRiverDepthOnly` | strip | none | `GREATER`, write, stencil off |
| cutout | `vsInlandWaterClearDepth` | `psInlandWaterClearDepth` | strip | none | `ALWAYS` + write; stencil `EQUAL` ref 8 mask 8, keep |

Input layout: the 7 declarations of round 23 (`SV_Position` `R32G32B32_FLOAT` @0, three
`R8G8B8A8_UNORM` @12/16/20, `R32G32_FLOAT` @24, `R32G32B32_FLOAT` @32, `R32_UINT` @44, stride 48).

### Captured PSO state (replay of frame 12088, 2026-11-16)

Extracted with `tools/rdc/rd_pipeline.py` (`RD_CAPTURE=ingame_all_waters_a_frame12088.rdc
RD_EVENTS=11555,11658,17487,17539,17568,17585`); the dumps are `pipeline_<event>.json` under
`%TEMP%\opencode\water117\pipeline12088`. Enum names are RenderDoc's normalized enums
(`replay_enums.h`: CullMode 2 = Back, CompareFunction 4 = Greater, 7 = NotEqual,
StencilOperation 2 = Replace, BlendMultiplier 6 = SrcAlpha, 7 = InvSrcAlpha, 9 = InvDstAlpha,
5 = InvDstCol; BlendOperation 4 = Max).

All six passes share: `FillMode Solid`, **`CullMode Back`**, **`FrontCounterClockwise false`**,
`DepthClip true`, depth bias 0, sample count 1, `DepthBounds` off.

| event / pass | targets | depth | blend RT0 | stencil |
|---|---|---|---|---|
| 17487 cutout | 2003 `R11G11B10_FLOAT`, 2004 `R8_UNORM` | write, **Always** | off, write mask 0 | ref 8, cmp mask 8, write mask 255, **Equal**, all ops Keep |
| 17539 lake surface | same | write, Greater | **SrcAlpha / InvSrcAlpha / Add**, alpha **InvDstAlpha / One / Add**, mask 0xf; RT1: InvDstCol/One, mask 0 (not written); independent blend | ref 10, cmp mask 2, write mask 8, **NotEqual**, Keep/Keep/**Replace** |
| 17568 river surface | same | **no write**, Greater | same as 17539 | same as 17539 |
| 17585 river depth-only | same (no colour write) | write, Greater | off, masks 0 | off |
| 11555 wetness mask | 1986 `R8_UNORM` | none | **One / One / Max**, mask 0xf | off |
| 11658 reflection mask | 1992 `R16G16B16A16_FLOAT`, 1658 `R16G16_FLOAT` | write, Greater | off, RT0 mask 0xf / RT1 mask 0 (not written) | off |

So the surface blend is the shipped standard alpha blend: RGB `SrcAlpha·src + (1−SrcAlpha)·dst`,
alpha `(1−DstAlpha)·srcA + dstA` (the macro's exact factors are now measured, not guessed), and the
rasterizer culls back faces with clockwise front faces — the vertex winding of the 48-byte strip
therefore matters for the first time in this binding.

## 4. Resources to bind

| register | shipped name | viewer source | status |
|---|---|---|---|
| `space1 b0` | `cbInlandWater` | `InlandWaterConstants117` | built |
| SRV | `cInlandWaterClusterFlowTex` | `RiverFlowMap` (RGBA8, CS-rasterised + `csDilateFlow`) | built (CPU map); needs an upload path |
| SRV | `cWavesElevation` | the 117 ocean FFT targets | the viewer runs its own chain; the shipped 117 chain is 8 × 256² with the `cBand0..3PatchDims` cascade (item 4b) — the SRV cannot be exact until that lands |
| SRV | `cRiverGradientsRO` | `csComputeRiverGradients` (event 12394) | **class 8**: the compute pass is not implemented; the PS reads a texture that has no producer here |
| SRV | `cDepthBuffer` | the depth copy the viewer makes for its water pass | check the SRV exists in the pass (the viewer has the copy for the ocean) |
| SRV | `cWaterDuckweedMap`/`NormMap`, `cWaterAlgaeMap`/`NormMap` | shipped textures | reader/extraction status not audited for these four |
| SRV | `cInlandWaterClusterFlowTex`, `cWaterFoamMap`, `cChurnNoise`, `cOceanFoamMap` | viewer surfaces | per-name mapping not extracted (the PSV0 registers are exact, the names are not) |

The name-to-register mapping *inside* the SRV tables is not available from the DXIL container (no
`RDAT` chunk in the shipped blobs). It has to be established by binding a known set and reading the
frame, or by disassembling the DXIL metadata of one shader.

## 5. Pass order in the capture (frame 12088)

`Render Inland Wetness Mask` (11555) → `Apply Wetness Deferred` (11630) → `Inland Water Reflection
mask` (11658) → … → `Compute River Waves Gradient` (12394) → ocean (17230) → **inland cutout (17487)
→ lake/river surfaces (17539–17597)** → transparents.

The viewer's current inland path draws its own 32-byte mesh with ported shaders after the ocean. The
binding plan keeps that until the shipped PSOs produce a frame, then replaces it.

## 6. Next actions, in order

1. Read the surface blend state from a replay (or the trunk's capture data) — it is the only missing
   PSO field.
2. Create the 2003/2004 targets + depth in the viewer's water pass and a placeholder composite into
   the scene colour (the composite itself is class 8 and reports an omission until recovered).
3. Create the root signature of §2 and the four PSOs of §3 with the input layout of §2.
4. Upload the 48-byte strips (`InlandWaterStrip117`) and draw the rivers; bind the CBV from round 21.
5. Bind the SRVs that exist (`cInlandWaterClusterFlowTex`, the depth copy, the shipped maps); the
   `cRiverGradientsRO` SRV stays a named `RenderOmission` until `csComputeRiverGradients` is
   implemented.
6. Frame diff against the current 480×270 river frame; the rivers must appear at the same places with
   the shipped shading.

## 7. Update 2026-11-16: the shipped source resolves most of §3 and the missing producer

`data/shaders/fx/water_inland_water.fx` ships the full effect source, including the state blocks and
the river-gradient compute stage. What it settles:

### State blocks (fx:1912-1957)

`sbInlandWater` (fx:1912) and `sbInlandWaterNoDepth` (fx:1935) — the two surface states:

- **`CullMode = CCW`**, `ZEnable = TRUE`; `ZWriteEnable = TRUE` for `sbInlandWater` (lakes) and
  `FALSE` for `sbInlandWaterNoDepth` (rivers, the captured "GREATER, no write").
- `RTT_DEFAULT_STANDARD_ALPHA_BLEND_STATES` — the macro is **not defined in any shipped `.fx`/`.fxh`**
  (it is engine-side), so the blend factors are still the one field to read from a replay. The 1800
  inland pass uses the same macro name, so the 1800 capture's blend for that macro is the best
  available cross-game evidence, not a 117 confirmation.
- Stencil: `NOT_EQUAL`, ref `INLAND_WATER_CUTOUT_STENCIL_REF | WATER_STENCIL_REF`, mask
  `INLAND_WATER_CUTOUT_STENCIL_REF`, write mask `WATER_STENCIL_REF`; fail/zfail KEEP, pass REPLACE.
  `defines.fxh:85,87` gives the two bits: **cut-out `0x02`, water `0x08`** — exactly the captured
  ref 10 / mask 2 / write mask 8, so the captured state and the source agree.
- **MRT**: `ColorWriteEnable[0] = 0xf`, `ColorWriteEnable[1] = 0x0` — the surface pass writes RT0
  (2003 `R11G11B10_FLOAT`) and **not** RT1 (2004 `R8_UNORM`: only the wetness mask writes it).

The capture's depth function is `GREATER` (reverse Z) where the source block leaves it default, so the
captured PSO is the authority for the comparison function; everything else matches.

### `csComputeRiverGradients` (fx:1885-1907) — the missing producer of `cRiverGradientsRO`

The shipped compute stage is fully readable and small:

```
[numthreads(8, 8, 1)]
csComputeRiverGradients(uint3 dtID):
  cRiverTime = frac(0.05 * cTimer.x)
  texDims     = GetTextureSize(cWavesElevation)
  uv±1 texel around dtID.xy
  displacement = SAMPLETEXTURE3D_LOD(cWavesElevation, cLinearWrapSampler, float3(uv, cRiverTime), 0)
  dx = -(right - left) / 8 ; dy = -(back - front) / 8     // "divisor arbitrary and tuned"
  cRiverGradientsRW[dtID.xy] = float2(dx, dy)
```

- output: `RWTEX_FORMAT("rg16f") RWTexture2D<float2> cRiverGradientsRW`
  (`constants_inland_water.fxh:101`) — **RG16F**, one texel per elevation texel.
- input: `cWavesElevation` is a **`Texture3D<float>`** (`constants_inland_water.fxh:95`), sampled at
  `z = frac(0.05 * cTimer.x)`. This is a new structure fact for item 4b: the 117 FFT elevation is a
  **time-sliced 3D texture** (xy = map, z = the wave state within a 0.05 Hz cycle), not a chain of
  2D targets; the shipped ocean/inland shaders sample it at a time in the loop.
- dispatch: `ceil(elevation.xy / 8)` groups (8x8 threads).

So the missing SRV can be produced by a 20-line compute port once `cWavesElevation` (item 4b) exists;
the format is RG16F, not a guess.

## 8. Update 2026-11-16 (2): the vertex stage's global inputs are a structured camera buffer, not a cbuffer

Reading the shipped `water_inland_water.fx` + `constants.fxh` settles what `vsRiver` needs. It reads
exactly three things:

- `cbInlandWater` (`b0 space1`, root descriptor) — already built (round 21);
- `cCameraBuffer[CAMERA_JITTERED].MtxView` and `.MtxProj` (fx:443-444);
- `cIWFlags` / `cIWHeightOffset` from that same block.

`cCameraBuffer` is **not a constant buffer**: `constants.fxh:327` declares
`shared global_table StructuredBuffer<CameraData> cCameraBuffer : register(SB_SRV_REG4);` — the
`SRVStructured` at `space0 t59` that PSV0 reports for vsRiver (round 22). `CameraData`
(`constants.fxh:19-41`) is 848 bytes:

| offset | field | size |
|---|---|---:|
| 0x000 | `CamPosition` | 16 |
| 0x010 | `CamLookAt` | 16 |
| 0x020 | `CamDirection` | 16 |
| 0x030 | `ProjDesc` (near, far, FOV, aspect) | 16 |
| 0x040 | `FOV` (fov, 1/fov, tan(fov/2), FOVDistanceScale) | 16 |
| 0x050 | `MtxView` | 64 |
| 0x090 | `MtxProj` | 64 |
| 0x0d0 | `MtxProjInv` | 64 |
| 0x110 | `MtxViewPrev` | 64 |
| 0x150 | `MtxProjPrev` | 64 |
| 0x190 | `MtxViewProjPrevMotionBlur` | 64 |
| 0x1d0 | `MtxViewProjTex` | 64 |
| 0x210 | `MtxViewUnmirrored` | 64 |
| 0x250 | `MtxViewProjUnmirrored` | 64 |
| 0x290 | `MtxDepthProjection` | 64 |
| 0x2d0 | `MtxJitterInv` | 64 |
| 0x310 | `MtxJitterInvPrev` | 64 (total **848**) |

So the binding needs a structured SRV (stride 848) with the camera array at `t59 space0`; only
`MtxView`, `MtxProj` (and the position fields for the pixel stage) are read by the river passes.

The **index values** of `CAMERA_MAIN` / `CAMERA_REFLECTION` / `CAMERA_JITTERED` are compile-time
defines handed to the effect compiler by the engine; the shipped text only tests them
(`constants.fxh:325`) and uses the names. They are **NOT FOUND** from the shipped files and must be
read from a capture (the bound SRV's buffer contents at event 17568 reveal the array order) — a
replay of the already-dumped event with `rd_event.py` is the next check.

The other `space0` CBVs (`cbPerFrame : register(CB_REG0)` at `constants.fxh:61` and its siblings) are
the engine's per-frame blocks, bound in the global table; the viewer will bind placeholders for a
first-light draw and the real blocks only where the river pixel stage needs them.

## 9. Update 2026-11-16 (3): the 117 engine is reversed-Z, so the captured GREATER depth tests are LESS in this viewer

The trunk's `docs/anno117/ENGINE.md:591` (confirmed from the captured `cCameraBuffer`, 3 entries ×
848 B, event 17539, resource 983) states the 117 projection: **reversed-Z, infinite far,
`depth = near / z_view`**; matrices are stored row after row with the translation in each row's 4th
float and `clip = M · v` on column vectors; `ProjDesc` = (near 0.5, far 8000, fov_y 0.7 rad, aspect
16/9). The same section resolves the camera-array indices: entry 0 = main, entry 1 = reflection
(mirrored at y = 0), entry 2 = the main camera with TAA jitter → **`CAMERA_JITTERED` = 2** (the
`CAMERA_*` values were "NOT FOUND" in §8).

This viewer's frame depth is **standard-Z** (cleared to 1.0; the 1800 water path has always used
`LESS`). So the captured 117 `ZFunc GREATER` states must be translated: in this frame the equivalent
test is **`LESS`**. Until 2026-11-16 the viewer used the captured `GREATER` for the 117 ocean, which
inverted the test — the sea drew *over* the island (tinting the whole terrain) and never covered the
water, so the 117 frames showed land floating in sky. `WaterStencil.Anno117` now uses
`OceanDepthFunc = Less` / `SurfaceDepthFunc = Less` with the translation documented; stencil bits stay
117 (8/1/2, refs 9/10). Frames: 117 `545D2EF1…` after the fix (was `B0C6603A…`); 1800 byte-identical
`8A808DCE…`.

The same translation applies to the shipped-PSO states of §3: `DepthFunc GREATER` in the captured
tables is `LESS` in this viewer's frame. The stencil values are unaffected.
