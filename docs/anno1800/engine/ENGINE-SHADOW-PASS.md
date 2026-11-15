# ENGINE-SHADOW-PASS — implementation detail for a DX12 shadow pass

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (image base `0x140000000`). Ghidra project `ghproj_shadowwater`
(PyGhidra session + `ghidra.ps1 disasm` for the instruction-level proofs). Shipped shaders read
from `%TEMP%\opencode\shaders-src\data\shaders`.

**Read `docs/anno1800/engine/ENGINE-SHADOWS.md` first.** That document proves the *algorithm* (SDSM, the geometric
split, the off-centre ortho, the cube-root bias). This document only adds what that one does not
have: the **resource set and its descriptor**, the **partition-assignment mechanism** (the part
`ENGINE-SHADOWS.md` §10.3 left open), the **caster list**, the **exact sampler/kernel**, and a
**correction** to its light-view `up` rule. Where the two disagree, this one is newer and cites the
instruction.

Nothing below is inferred unless the row says so.

---

## 1. What is proven

| # | claim | proof |
|---|---|---|
| 1 | Exactly **one** shadow-map texture exists, `RT_SHADOW_DEPTH`. One creation site in the image. | `141ea05d0`; the only `FUN_14004f460(…,"RT_SHADOW_DEPTH",0xf)` is `renderer.c:439555` (corpus scan of `named.c` + `renderer.c` for `"RT_` gives `RT_SHADOW_DEPTH` once and `RT_SHADOW_DEBUG` once) |
| 2 | It is **2048×2048**, read from `shadowmgr+0x1e4/+0x1e8`. | `141ea0604: MOV EAX,[R14+0x1e4]` / `141ea060b: MOV [RBP-0x49],EAX`; `141ea060e/615` the same for `+0x1e8` → desc `+0x20/+0x24` |
| 3 | The partitions are an **atlas of that one map**, not separate maps. | `constants_shadow.fxh:27` (`cShadowPartitionDivision[4]`, "the partition's division of the shadow map") |
| 4 | The shadow map is **written depth-only**; the colour write is off. | `prop_terrain.fx:774-778` `renderstateblock sbPropShadow { ColorWriteEnable = 0x0; }`; `prop_terrain.fx:799-811` `technique PropShadow { RenderTarget = RTT_SHADOW; … }` |
| 5 | **Nothing filters the map on write.** The pixel shader only discards (alpha dither + partition clip); the filtering happens entirely on the read side. | `prop_terrain.fx:721-745` (`psPropShadow` = clip test + `DitheredClip`, no output colour), `functions_shadow.fxh:36-123` (all taps on read) |
| 6 | Sampling uses a **hardware comparison sampler, filter LINEAR, address CLAMP, compare LESS_EQUAL, slot s11**. | `constants.fxh:362` `DEFINESAMPLER(cLinearClampCmpSampler, LINEAR, CLAMP, LESS_EQUAL, s11);` |
| 7 | The default kernel is **6 taps, radius 1.5 texels** — *not* 16. | `defines.fxh:41-47` `BRDF_SHADOW_RADIUS 1.5`, `BRDF_SHADOW_SAMPLES 6`; `functions_shadow.fxh:53-80` (centre tap + `sampleCount-1` Poisson taps, `weight = 1.0/sampleCount`) |
| 8 | Each of the 4 partition passes draws **7 caster categories**: Terrain, CutOut, Cloth, Physics, Ghost, Model, Props. **Water and particles do not cast.** | `renderer.c:37064-37077` (loop over passes 4..7, seven `FUN_141c3d9f0` calls each) |
| 9 | The partition index is **assigned per object by a compute culler** and carried in the instance data, not derived in the vertex shader. | `prop_culler.fx:241-243` `constant3.x |= i`; `functions_prop.fxh:42` `uint partitionIdx = asuint(data3.x) & 0x3;` |
| 10 | A partition is **enforced by a clip-distance scissor**, and the projection is remapped into that partition's atlas rect. | `functions_prop.fxh:55-72` (see §3.2 verbatim) |
| 11 | The light view is built **from the origin along the light direction** — there is no light *position*. | `renderer.c:288908-288915`: eye = `(0,0,0)`, target = `(light+0x18, +0x1c, +0x20)` |
| 12 | The `up` vector is `(1,0,0)` when **`dir.x == 0 && dir.z == 0`**, else `(0,1,0)`. | `renderer.c:288898` `if (*(float*)(light+0x18) == 0.0 && *(float*)(light+0x20) == 0.0)`; identically `renderer.c:440959` and `renderer.c:442230` |
| 13 | **The shadow-map pixel format is not proven.** See §2.3 — both candidate readings are listed with their evidence. | — |
| 14 | The ambient document supplies **only the light direction**. There is no shadow distance / range / bias field in it. | tag list of `data/config/engine/ambientsettings/local/bob_sreenshots_front.xml:22-47`; the only shadow-adjacent tags are `SunAO`, `InvertCloudShadows`, `CloudShadowParams` |

---

## 2. The shadow render target

### 2.1 The descriptor, instruction by instruction

`141ea05d0` builds a texture descriptor on the stack (`FUN_141d06890` initialises it) with base
`RBP-0x69`, names it, and hands it to the device. The stores that matter:

```
141ea0604: MOV EAX,dword ptr [R14 + 0x1e4]     ; shadowmgr+0x1e4 = 0x800
141ea060b: MOV dword ptr [RBP + -0x49],EAX     ; desc+0x20 = width  = 2048
141ea060e: MOV EAX,dword ptr [R14 + 0x1e8]     ; shadowmgr+0x1e8 = 0x800
141ea0615: MOV dword ptr [RBP + -0x45],EAX     ; desc+0x24 = height = 2048
141ea0618: MOV dword ptr [RBP + -0x35],0x2     ; desc+0x34 = 2
141ea061f: MOV dword ptr [RBP + -0x29],0x1     ; desc+0x40 = 1
141ea0651: MOV dword ptr [RBP + -0x2d],0x3     ; desc+0x3c = 3
141ea064c: CALL 0x14004f460                    ; name = "RT_SHADOW_DEPTH" (0x14520c490), len 0xf
141ea0682: CALL qword ptr [RAX + 0xb0]         ; tm->vtable[22]()  -> device
141ea06a1: CALL R9                            ; device->vtable[0x18](desc, &out)
141ea0755: MOV qword ptr [R14 + 0x220],RDI     ; shadowmgr+0x220 = the texture
```

`desc+0x38` is **never written** by `141ea05d0`, so it keeps the initialiser's `0`
(`141d06890`: `MOV qword ptr [param_1+0x34],2` sets `+0x34 = 2` and `+0x38 = 0`).

The 2048 value itself comes from the constructor: `141e9da70` writes
`+0x1e4 = +0x1e8 = 0x800` (already proven in `ENGINE-SHADOWS.md` §1/§6.7).

### 2.2 The five named resources the shadow system binds

`141ea0120` resolves the shadow resources **by shader name** out of the pass-IO tables and stores
them on the manager:

| manager field | shader name | proof |
|---|---|---|
| `+0x20` | `cShadowMap` | `141ea0120`, `renderer.c:439352` `FUN_14004f950(v,"cShadowMap")` |
| `+0x28` | `cShadowDepthMap` | `renderer.c:439378` |
| `+0x30` | `cShadowStencil` | `renderer.c:439404` |
| `+0x38` | `cShadowInformation` | `renderer.c:439430` |
| `+0x18` | `cbShadow` | `renderer.c:439456` |

`+0x10` is set to `1` only when **all five** resolved (`renderer.c:439485-439493`), so the shadow
system silently disables itself if any name is missing.

`141ea0790` clears `cShadowDepthMap`, `cShadowStencil` and `cShadowInformation`
(`renderer.c:439614-439625`), then releases the texture at `+0x220`.

Consequences for a port:

* `cShadowMap` and `cShadowDepthMap` are **two different names for the same idea** and
  `ENGINE-SHADOWS.md` §10.6 could not decide which one the sampler sees. They are resolved
  independently, and `cShadowDepthMap` / `cShadowStencil` are **declared but never used in any
  shipped `.fx`** (`constants_shadow.fxh:60-61` are the only two hits across all `fx/` and
  `include/`). For a viewer: **one** texture, bound once as `cShadowMap`.
* `cShadowStencil` being a *separate* `Texture2D<uint>` (not a view of the depth map) is the only
  reason a stencil channel would be needed at all — and since nothing samples it, a viewer does not
  need a stencil plane.

### 2.3 The pixel format — both readings, neither proven

The engine has an `EFormat` enum with two parallel tables, both dumped:

* **name → id** — `renderer.c:486441-486616` (a `FUN_14004f950`/`FUN_141f09c00` registration block):
  `RF_D16 = 1`, **`RF_D24S8 = 2`**, `RF_D32FS8 = 3`, `RF_D32F = 4`, `RF_R8G8B8X8 = 5`,
  `RF_R8G8B8A8 = 6`, `RF_R8G8B8A8_SNORM = 7`, `RF_R8G8B8A8_SRGB = 8`, … `RF_R16 = 0x11`,
  `RF_R16F = 0x12`, … `RF_R16G16B16A16F = 0x1b`, `RF_R32G32B32A32F = 0x1d`, … `RF_BC7_SRGB = 0x2c`.
* **id → `DXGI_FORMAT`** — the dword table at `0x1451f5920`, dumped with `ghidra.ps1 hex`:
  `[0]=0, [1]=0x37(55), [2]=0x2d(45), [3]=0x14(20), [4]=0x28(40), [5]=0x58(88), [6]=0x1c(28),
  [7]=0x1f(31), [8]=0x1d(29), … [27]=0x0a(10), [29]=2, …` — i.e. `[2] = 45 =
  D24_UNORM_S8_UINT`, `[4] = 40 = D32_FLOAT`, `[27] = 10 = R16G16B16A16_FLOAT`. The two tables
  agree entry for entry, which validates both.

Two mutually exclusive readings of the descriptor, each self-consistent:

**Reading A — `+0x34` is the format.** Then `RT_SHADOW_DEPTH` = EFormat 2 = `RF_D24S8` =
`DXGI_FORMAT_D24_UNORM_S8_UINT`. Supports: `+0x38 = 0` would be an unused "HDR" slot, and a
D24S8 map explains why a `cShadowStencil` resource exists at all. Contradicts: `RT_DEFAULT` and
`RT_DEFAULT_DEPTH` **both** receive `+0x34 = 2 or 6` from the same device query
(`renderer.c:422470-422482`, `renderer.c:422518-422522`) — a colour target and a depth target
cannot share one format id.

**Reading B — `+0x38` is the format.** Then `RT_SHADOW_DEPTH` leaves it at `0` ("no override") and
the create path falls back to the device's depth format `device+0x14 = 3 = RF_D32FS8` =
`DXGI_FORMAT_D32_FLOAT_S8X24_UINT`. Supports: `RT_SKY_CUBEMAP` sets `+0x38 = 0x1b`
(`renderer.c:446210`, `uStack_d0 = 0x1b`) and that cube is independently documented as
`R16G16B16A16_FLOAT` (`docs/anno1800/engine/ENGINE-WATER.md` §3), so `+0x38` *is* read as a format somewhere.
Contradicts: `+0x38` is not `+0x34`, so this leaves `+0x34` unexplained.

`ENGINE-SHADOWS.md` §0 asserts "`D32`" without a proof line. **That assertion is not supported by
anything I could read.** Which of A/B holds requires the descriptor→`D3D12_RESOURCE_DESC`
conversion, and the create call is an indirect virtual
(`141ea06a1: CALL R9`, `R9 = [device_vtable+0x18]`) through a *derived* device class whose vtable
slot 3 is the pure-call thunk on the base (`0x1451ec688[3] = FUN_1443d7da0`), so the concrete
implementation was not located. **UNKNOWN.**

Practical rule for the viewer: use `D32_FLOAT`. The comparison is depth-only, the engine
renormalises the written depth over `DepthRange` (`functions_shadow.fxh:389-394`), and the viewer's
existing depth path is `D32_Float`. Print the format as a `RenderOmission` line because it is not
proven.

---

## 3. The partitions — what actually selects a region

`ENGINE-SHADOWS.md` §3 proves the *split rule* (geometric over visible view-space z) and §4.4 proves
the *rect → viewport* conversion. What it did not have is the **assignment mechanism**, which is the
part a port actually needs. It is three separate things, and only the third one is what the GPU
does at draw time.

### 3.1 Split — view-space depth, per pixel

`functions_shadow.fxh:237-254`: the receiver takes `positionVS = MUL(positionWS, cMtxView)` and
walks `j = 3..0`, picking the last `j` with `positionVS.z < cShadowInformation[j].SplitDistance`.
So a partition is **not** a screen tile — it is a **view-space z band**. The "screen-space" in the
engine's pass name refers to the *analysis* (which runs over the screen's depth buffer in 128×128
tiles, `ENGINE-SHADOWS.md` §3.1), not to how pixels are assigned.

### 3.2 Write — per-object partition list from a compute culler

`prop_culler.fx:161-257`, per object and per partition `i`:

```hlsl
float minZ_VS = centerVS.z - extentsVS.z - TOLERANCE;      // :154
float maxZ_VS = centerVS.z + extentsVS.z + TOLERANCE;      // :155
float maxSplitDistanceVS = cShadowInformation[i].SplitDistance;
if (i < cUsedShadowPartitions - 1) maxSplitDistanceVS *= SHADOW_CASCADE_OVERLAP_FACTOR;  // 1.1
bool culled1 = maxZ_VS < minSplitDistanceVS || minZ_VS > maxSplitDistanceVS;             // :178
// culled2: light-space bounding sphere outside (-1,1)x(-1,1)x(0,1)                     // :214-217
if (!culled1 && !culled2) { constant3.x |= i;  /* emit instance */ }                    // :228-252
minSplitDistanceVS = cShadowInformation[i].SplitDistance;                               // :256
```

with `TOLERANCE = heightWS * lerp(0.5, 1.5, 1 - abs(cCamDirection.y)) / cLgtDirectionInv.y`
(`prop_culler.fx:152`). An object that straddles a split is **emitted once per partition** it
overlaps — that is the whole point of the `|= i` bitfield.

### 3.3 Draw — the partition scissor and the atlas remap

`functions_prop.fxh:40-73`, verbatim:

```hlsl
uint partitionIdx = asuint(data3.x) & 0x3;      // csPropCull() injected the partition index
vsObj2ShadowNormalOffsetBiasEx(..., currentCascade);
float2 clipPos   = positionPS.xy / positionPS.w;
       clipPos.y = -clipPos.y;
       clipPos   = clipPos * 0.5 + 0.5;
clipDistance.x = clipPos.x;                     // < 0 => pixel rejected
clipDistance.y = clipPos.y;
clipDistance.z = 1.0 - clipPos.x;
clipDistance.w = 1.0 - clipPos.y;
float2 divisionOffset = cShadowPartitionDivision[partitionIdx].xy;
float2 divisionSize   = cShadowPartitionDivision[partitionIdx].zw;
clipPos = clipPos * divisionSize + divisionOffset;   // <- into the atlas rect
clipPos   = clipPos * 2 - 1;
clipPos.y = -clipPos.y;
positionPS.xy = clipPos * positionPS.w;
```

and the pixel shader enforces it (`prop_terrain.fx:723-731`):

```hlsl
if (input.ClipDistance.x <= 0.0 || input.ClipDistance.y <= 0.0 ||
    input.ClipDistance.z <= 0.0 || input.ClipDistance.w <= 0.0) discard;
```

So the map is written with **full [0,1] clip space per partition, remapped into the partition's
rect**, and the rect is protected by a clip-distance scissor. `141dad640`'s viewport switch
(`ENGINE-SHADOWS.md` §4.4, `FUN_141db3080(RT_SHADOW_DEPTH, partition == 0 ? 0 : 6)`) is the CPU-side
equivalent for the non-GPU-culled path; **both mechanisms produce the same image**, so a port needs
only one of them.

**For a viewer: implement `cUsedShadowPartitions = 1`.** With one partition the rect is
`{0,1,0,1}` (`0x14550f3d0`), `clipPos * 1 + 0` is the identity, and the scissor test is always
true. All of §3.2/§3.3 collapses away. That is not a deviation — it is the engine's own 1-partition
configuration.

### 3.4 A fixed split ladder does exist, in the 5-partition builder

`FUN_141ea2570` (corpus header `renderer.c:440674`, 11944 bytes) writes four (start, end) pairs
into `shadowmgr+0x4a8`, stride `0x28`, ending exactly at `+0x548` where the partition vector
begins:

```
440988: *(float *)(param_1 + 0x4a8) = camera[0x138];
440989: *(u32   *)(param_1 + 0x4ac) = 0x41800000;   // 16.0
440990: *(u32   *)(param_1 + 0x4d0) = 0x41800000;   // 16.0
440991: *(u32   *)(param_1 + 0x4d4) = 0x42200000;   // 40.0
440992: *(u32   *)(param_1 + 0x4f8) = 0x42200000;   // 40.0
440993: *(u32   *)(param_1 + 0x4fc) = 0x42c00000;   // 96.0
440994: *(u32   *)(param_1 + 0x520) = 0x42c00000;   // 96.0
440995: *(u32   *)(param_1 + 0x524) = 0x43440000;   // 196.0
```

i.e. the ladder **`<camera> → 16 → 40 → 96 → 196` metres**. Two caveats, both real:

* This is the **5-partition** builder. `+0x1fc = 4` caps the vector at 4, so `+0x204 == 5` is only
  reachable through the debug override `DAT_1462da268` (`ENGINE-SHADOWS.md` §2.1, §10.4).
* **No reader of `shadowmgr+0x4a8..+0x544` was found**: a scan of `named.c` and `renderer.c` for
  `+ 0x4a8)` / `+ 0x4d0)` / `+ 0x4f8)` / `+ 0x520)` returns only unrelated objects. The
  interpretation "these are the partition split distances" is therefore **inferred from the
  arithmetic** (4 × `0x28` = `0xa0`, `0x4a8 + 0xa0 = 0x548` = the partition vector's `begin`) and
  from the fact that the engine's *shipped* split rule would not need constants at all.

Do **not** build the viewer on this ladder. Use the 1-partition configuration.

---

## 4. The light matrix

### 4.1 Inputs

| input | source | proof |
|---|---|---|
| light direction | the light singleton at `DAT_1462bc798`, fields `+0x18/+0x1c/+0x20`; fed from the ambient document's `<LightDirection>` | `renderer.c:438279` `*(param_1+0x218) = DAT_1462bc798 + 8`; used as the view **target** at `renderer.c:288910-288912` |
| `<LightDirection>` shipped value | e.g. `(0.337518, -0.601815, -0.723809)` | `data/config/engine/ambientsettings/local/bob_sreenshots_front.xml:22-25` |
| shadow range | **not a shipped value.** `MAX_SHADOW_DISTANCE_WS = 500.0` and the `minZ` clamp `5.0` are shader literals | `functions_shadow.fxh:12`, `shadow.fx:219` |
| eye | **the origin** | `renderer.c:288908-288909` (`uStack_190 = uStack_188 = 0`) |

There is **no** light position and **no** shadow-distance field in the ambient document — a scan of
every tag in `bob_sreenshots_front.xml` finds `SunAO`, `InvertCloudShadows`, `CloudShadowParams` and
nothing else shadow-related. The shadow range is engine-side, not content.

### 4.2 The view matrix

`141fb18e0(out, eye, target, up, roll)` (decompiled, `renderer.c:619088`) computes
`fwd = normalize(target - eye)`, then an orthonormal basis, and writes a column-major 4×4 seeded
from the identity block at `0x145e64e90`. The three call sites agree on the arguments:

```c
// renderer.c:288897-288915  (the clearest one)
if (light[0x18] == 0.0f && light[0x20] == 0.0f) up = (1,0,0); else up = (0,1,0);
eye    = (0,0,0);
target = (light[0x18], light[0x1c], light[0x20]);
FUN_141fb18e0(&out, &eye, &target, &up, roll);
```

`renderer.c:442230-442242` is the same rule with `eye = light+4..+0xc` and
`target = eye + light[0x10..0x18]` (the light *object* base differs by 8 there).

> **Correction to `ENGINE-SHADOWS.md` §4.1.** It states the `up` test is
> `light.x == 0 && light.y == 0`. The instruction is
> `renderer.c:288898` / `440959` / `442230`: the test is on **`dir.x` and `dir.z`** (`+0x18` and
> `+0x20` of the light object), i.e. "the light points straight up or down", which is the only case
> where `(0,1,0)` is degenerate. `light.y == 0` would pick `(1,0,0)` for a horizontal sun and give a
> degenerate basis.

### 4.3 Projection and bias

Unchanged from `ENGINE-SHADOWS.md` §4.2/§5 and re-verified against the shipped source:

* **Orthographic, off-centre**, fitted to the light-space AABB of the visible pixels:
  `shadow.fx:433-450` — `zOffset = 10.0`, `shadowNearPlane = 1.0`, `shadowFarPlane = 800.0`,
  `2/width`, `2/height`, `1/(far-near)`, `near/(near-far)`, and
  `translationX/Y = -((max+min)/size)`.
* **Depth bias** — `functions_shadow.fxh:309-316`:
  `zBias = 0.0004 * AbsPow(avgLength, 1.0/3.0)` where
  `avgLength = ((MaxLS.x-MinLS.x) + (MaxLS.y-MinLS.y)) * 0.5`, subtracted **after** the
  `LinearStep(DepthRange.x, DepthRange.y, depthLS)` renormalisation.
* **Normal-offset bias** — `functions_shadow.fxh:450-462`
  (`pow(saturate(1 - dot(n, -cLgtDirection)), 3) * 7.5`), applied on the **writer** side in
  `vsObj2ShadowNormalOffsetBias*`, not on the read side. A viewer that skips it gets peter-panning,
  not acne — so it is safe to add second.

---

## 5. The sampling side — exact lines

`functions_shadow.fxh:36-123` `SampleShadowmap`:

```hlsl
53:  float weight = 1.0 / sampleCount;
56:  float4 hwTexCoord = float4(shadowTexCoord.x, shadowTexCoord.y, distanceToLight, 0.0);
58:  float shadow = SAMPLETEXTURE2D_CMP(cShadowMap, cLinearClampCmpSampler, hwTexCoord);
62:  for (uint i = 0; i < sampleCount - 1; i++) {
64:      float2 offset = cShadowSampleOffsets[i].xy * filterRadius;
79:      shadow += SAMPLETEXTURE2D_CMP(cShadowMap, cLinearClampCmpSampler, hwTexCoord);
82:  shadow *= weight;
```

* **Compare function**: `LESS_EQUAL`, **filter** `LINEAR`, **address** `CLAMP`
  (`constants.fxh:362`). Linear filtering + a comparison sampler means each tap is already a 2×2
  hardware PCF, so 6 taps = up to 24 depth comparisons.
* **Kernel**: `sampleCount = BRDF_SHADOW_SAMPLES = 6`, `filterRadius = BRDF_SHADOW_RADIUS = 1.5`
  (`defines.fxh:41-47`), passed straight through at `functions_lighting_base.fxh:986`
  `psShadow2Obj(BRDF_SHADOW_RADIUS, BRDF_SHADOW_SAMPLES, …)`. The 16-entry
  `cShadowSampleOffsets` array is a **maximum**, not the kernel: only `sampleCount-1 = 5` rows are
  ever read.
  Per-material overrides exist but are all ≤ 12: `particle.fx:905` (5,12), `water_*.fx`
  (8,10 / 3,5), `undiscovered.fx:129` (16,4). Props/terrain/models use the 6-tap default.
* **Offsets are pre-divided by 2048** on the CPU (`ENGINE-SHADOWS.md` §6.8), so `filterRadius` is in
  **texels of the full map** — 1.5 texels.
* **Rotated kernel**: `useSampleAngle` rotates each tap by `(rotCos, rotSin)`
  (`functions_shadow.fxh:71-75`), with the angle from `RandomFromPos(positionWS)`
  (`functions_lighting_base.fxh:963`). Note the shipped rotation is **not a rotation** — line 73
  writes `offset.x` and line 74 then reads the *already overwritten* `offset.x`, so the "rotation"
  is a shear. Do not copy it; a real 2×2 rotation is what the comment intends.
* **Cloud shadows** are `min`'d into the result, not added:
  `functions_shadow.fxh:219` `return min(shadow, cloudShadow);`.
* **Bug worth knowing**: the in-range test at `functions_shadow.fxh:297` is
  `x >= 0 || x <= 1 || y >= 0 || y <= 1` — always true, so the `else return 1.0` branch is dead and
  out-of-map samples are *not* rejected; the `CLAMP` address mode smears the border texel. A viewer
  should use a real `&&`/inside test.

---

## 6. Implementation checklist

Ordered so that each step is independently verifiable. Every step is the engine's own algorithm;
the deviations are listed in §7.

### 6.1 Target setup

1. One `D32_Float` texture, `2048 × 2048`, `1` mip, `1` array slice, no MSAA
   (size: `141ea0604/615`; format: §2.3 — `D32_FLOAT` is a *viewer choice*, print a
   `RenderOmission` for it).
2. `D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL`; DSV format `D32_Float`; SRV format `R32_Float`
   (the engine samples through a comparison sampler, which needs a depth-typed SRV — use
   `D3D12_SRV_DIMENSION_TEXTURE2D` with `D32_Float` on the SRV for the comparison path).
3. Clear depth to `1.0` once per frame.
4. One comparison sampler: `Filter = COMPARISON_MIN_MAG_MIP_LINEAR`, `AddressUVW = CLAMP`,
   `ComparisonFunc = LESS_EQUAL` (`constants.fxh:362`).
5. Do **not** create a stencil plane (§2.2: nothing samples `cShadowStencil`).

### 6.2 Matrix

6. `fwd = normalize(lightDirection)`; `right = normalize(cross(fwd, up))`;
   `up2 = normalize(cross(right, fwd))`; view = `[right, up2, fwd, -dot(eye, axis)]`.
   `eye = 0` (proven, §4.1). `up = (1,0,0)` iff `fwd.x == 0 && fwd.z == 0`, else `(0,1,0)`
   (proven, §4.2 — **not** `light.y`).
7. Sign test: the shipped `<LightDirection>` has `y < 0` (points down). The view must look **down**
   the light's travel direction. If the shadow map comes out empty or the shadows are inverted,
   negate the direction — this is the one sign convention I could not trace (§8).
8. Off-centre ortho exactly as `shadow.fx:433-450`: fit to the light-space AABB of the casters,
   `zOffset = 10`, `near = 1`, `far = 800`, `2/width`, `2/height`, `1/799`, `near/(near-far)`.
   For a first version take the AABB from the resident terrain chunk + prop bounds
   (`ENGINE-SHADOWS.md` §8.2 already declares this approximation).
9. Fold the `[0,1]` map from `[-1,1]` with the y flip and the half-texel snap
   (`141eaa100`, `ENGINE-SHADOWS.md` §4.3):
   `sx = 0.5/2048 + 0.5`, `sy = 0.5/2048 + 0.5`, `S = [[0.5,0,0,sx],[0,-0.5,0,sy],[0,0,1,0],[0,0,0,1]]`.

### 6.3 Pass order

10. Bind the DSV, no RTV (`sbPropShadow` = `ColorWriteEnable 0x0`, `prop_terrain.fx:774-778`),
    viewport = the whole 2048².
11. Draw the casters, in the engine's order (`renderer.c:37068-37074`): **Terrain, CutOut, Cloth,
    Physics, Ghost, Model, Props**. In a viewer, terrain + props is the complete set; **skip water
    and particles** — they are not in the list.
12. Reuse the main pass's vertex buffers and PSO layout; only the vertex shader changes (it emits
    the light-space position). Cull mode: the engine does not override it for `sbPropShadow`, so
    the default (back-face) applies — keep the viewer's existing rasterizer state.
13. Alpha: `psPropShadow` does not blend, it **discards** — `DitheredClip(pixelPos, alpha, true)`
    (`prop_terrain.fx:736-744`). For a first version, `clip(alpha - 0.5)` is a documented
    approximation; the engine's is a dither.
14. Clear depth **before** the casters, once, for the whole map.

### 6.4 Sampling

15. In `PSMain`/`PropPS`, after `N.L`:
    ```hlsl
    float4 posLS = mul(float4(worldPos, 1), cMtxShadowVP);
    float3 ndc   = posLS.xyz / posLS.w;
    float2 uv    = ndc.xy * float2(0.5, -0.5) + 0.5;
    if (any(uv < 0.0) || any(uv > 1.0)) shadow = 1.0;     // real test, unlike functions_shadow.fxh:297
    else {
        float d = ndc.z - zBias;
        shadow = 0.0;
        [unroll] for (int i = 0; i < 6; i++)              // 6 taps, defines.fxh:46
            shadow += cmp.SampleCmpLevelZero(s, uv + kPoisson[i] * 1.5 / 2048.0, d);
        shadow /= 6.0;                                     // weight = 1/sampleCount, :53
    }
    ```
    The five Poisson taps are rows 0..4 of the `ENGINE-SHADOWS.md` §6.8 table (already recovered
    from `0x14550e0f8..`), **not** a hand-picked disc.
16. `kPoisson` is a compile-time constant in the engine too (`141ea0830` fills it from `.rdata`), so
    do not put it in a cbuffer.
17. Multiply the **diffuse** term only: `shade = ambientShare + diffuseShare * ndl * shadow`.
18. `PropPS` needs a world position — `PropOutput` currently has none (`ENGINE-SHADOWS.md` §8.1
    item 5).

### 6.5 Bias

19. `zBias = 0.0004 * pow(avgLength, 1.0/3.0)` (`functions_shadow.fxh:312`), where `avgLength` is
    the mean light-space AABB side of the partition.
20. Because the viewer writes the ortho's raw `[0,1]` depth while the engine writes the
    `DepthRange`-renormalised depth, rescale:
    `zBias_viewer = zBias * (DepthRange.y - DepthRange.x) / 799.0`
    (`ENGINE-SHADOWS.md` §8.1 item 5 — the `799` is `far - near` from `shadow.fx:449-450`).
21. Do **not** re-tune it silently. A different value is a viewer constant and gets a
    `RenderOmission` line (AGENTS.md).

---

## 7. Deliberate deviations to print as `RenderOmission`

| deviation | why it is allowed |
|---|---|
| `cUsedShadowPartitions = 1`, division `{0,1,0,1}` | the engine's own 1-partition configuration; the split rule is invisible at N=1 |
| `D32_FLOAT` instead of the engine's (unproven) format | §2.3 |
| CPU AABB instead of the depth-buffer AABB | `ENGINE-SHADOWS.md` §8.2; identical when the camera sees only terrain |
| no `DepthRange` renormalisation | target is `D32_Float`; bias rescaled instead |
| no temporal blend, no dithered overlap, no cloud shadows, no SSAO | no history buffer; `cLastFrameBlend` is a real mechanism, not a fudge (`ENGINE-SHADOWS.md` §6.3) |
| `clip(alpha-0.5)` instead of `DitheredClip` | step 13 |
| no normal-offset bias in v1 | it prevents peter-panning, not acne (§4.3) |

---

## 8. UNKNOWN / not found

1. **The shadow map's pixel format.** §2.3. Both readings and both contradicting facts are given;
   the descriptor→`D3D12_RESOURCE_DESC` conversion was not located because the create goes through
   an indirect virtual on a derived device class (`141ea06a1: CALL R9`). Scans that failed: full
   `ghidra.ps1 xref 0x1451f5920` (46 call sites inspected, all `CheckFormatSupport`/view creation, none a
   desc consumer); `ghidra.ps1 decomp 141d4d2a0`, `141ebe620`, `141d06890`.
2. **The sign of the light direction** relative to the ambient `<LightDirection>`. The relation
   `target = eye + (light+0x18..+0x20)` is proven (`renderer.c:288910-288912`); the store that puts
   the XML value into `light+0x18` was not traced. Symptom if wrong: an empty or inverted map.
3. **Which builder runs for the shipped default.** `ENGINE-SHADOWS.md` §2.1-§2.2 says the default
   (4 configured) becomes 2 or 3 active and uses `141ea1380`. The corpus function headers put
   `141ea1380` at `renderer.c:440078` (4590 B) and `141ea2570` at `renderer.c:440674` (11944 B);
   the switch in `141ea0830` was not re-read this pass, so the dispatch table is taken from
   `ENGINE-SHADOWS.md` §1.
4. **What `shadowmgr+0x4a8..+0x544` is for.** §3.4. The 16/40/96/196 ladder is proven as *data*;
   the reader is not. Scan that failed: `named.c` + `renderer.c` for `+ 0x4a8)` / `+ 0x4d0)` /
   `+ 0x4f8)` / `+ 0x520)`.
5. **Descriptor fields `+0x28`, `+0x2c`, `+0x30`, `+0x3c`, `+0x40`.** For `RT_SHADOW_DEPTH` they are
   `1, 1, 1, 3, 1`. `+0x2c`/`+0x30` are array size / mip count for the sky cube (6 / 3,
   `renderer.c:446208-446209`), but for the shadow map they stay at 1. The bind-flag semantics of
   `+0x3c/+0x40` were not decoded (the earlier `RD3D-RTT-DEFINITIONS.md` §"NOT FOUND" flags the same
   ambiguity). A viewer needs none of them.
6. **Whether the SDSM analysis lags a frame.** Pass 0x0d "SDSM Screen-Space Analysis" is registered
   *after* the partition passes 4..7 (`renderer.c:37056` vs `37064-37077`), which would make the
   matrices one frame old — consistent with `cShadowInfoLastFrame` and `cLastFrameBlend`. **Inferred
   from registration order; execution order not verified.** Irrelevant at N=1.
7. **`RT_SHADOW_DEBUG`** (256×256, `renderer.c:438182`, gated on `shadowmgr+0x1e1`) exists as a debug
   target. Not part of the pass; a viewer should not create it.

---

## 9. Corrections to `ENGINE-SHADOWS.md`

| that document says | the binary / shipped source says |
|---|---|
| §4.1: `up = (1,0,0)` when `light.x == 0 && light.y == 0` | the test is on **`dir.x` and `dir.z`** (`+0x18`, `+0x20`): `renderer.c:288898`, `440959`, `442230` |
| §0/§1: the map is `D32` | **not proven**; the descriptor gives `+0x34 = 2` (EFormat 2 = `D24_UNORM_S8_UINT`) with `+0x38` unset, and `+0x38` is the field that is demonstrably a format elsewhere (§2.3) |
| §8.1 item 5: `1.0/16.0` per tap, 15 extra taps | **6 taps**, `weight = 1/6` (`defines.fxh:46`, `functions_shadow.fxh:53`) |
| §10.6: unclear whether `cShadowMap` or `RT_SHADOW_DEPTH` is sampled | `141ea0120` resolves `cShadowMap`, `cShadowDepthMap`, `cShadowStencil`, `cShadowInformation`, `cbShadow` **by name**; `cShadowDepthMap` and `cShadowStencil` are declared and **never used** in any shipped `.fx` (§2.2) |
| §10.3: "the min/max → offset/size conversion happens in whoever fills `cbShadow+0x130`, not located" | the **read** side is `functions_prop.fxh:63-66` and `functions_shadow.fxh:300-301`: `xy = offset`, `zw = size`, applied as `uv * zw + xy` — i.e. the shipped header's `(xMin, yMin, width, height)` is correct and the `.rdata` tables are min/max pairs |
| §1/§9: 7 partition sub-passes listed as "Terrain/CutOut/Cloth/Physics/Ghost/Model/Props" | confirmed with line numbers: `renderer.c:37064-37077` |
