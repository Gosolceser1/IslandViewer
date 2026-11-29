# Anno 1800 — shadows (SDSM manager, partitions, shadow pass, sampling)

Game: 1800        Topic: engine
Status: current
Sources: `ghproj_shadowwater` (Ghidra 12.2,
Last verified: 2026-11-11 (newest source, `ENGINE-SHADOW-CPU-PARTITIONS.md`)
Supersedes: `anno1800/engine/ENGINE-SHADOWS.md`, `anno1800/engine/ENGINE-SHADOW-PASS.md`,        Superseded by: -
`anno1800/engine/ENGINE-SHADOW-CPU-PARTITIONS.md`, `anno1800/reference/testings/RD3D-SHADOW-WATER.md` (shadow half;
its water half is summarised in §W and owned by `water/ANNO1800-WATER.md`)
Primary elsewhere: [`water/ANNO1800-WATER.md`](ANNO1800-13-WATER.md) (renderer `0x08` ocean, `0x09` inland water,
FFT, ambient `<Water>` block); [`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`](ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md)
(`cSunAO`/`cAOIntensity`, SSAO, `cLgtDirection`); [`ANNO1800-16-RENDERER-CORE.md`](ANNO1800-16-RENDERER-CORE.md)
(pass registration, render targets, `EFormat`)
Ledger rows: none yet — proposed rows in §Z

Target: `Anno1800.exe`, image base `0x140000000`. Projects used by the sources: `ghproj_shadowwater` (Ghidra 12.2,
`-readOnly -noanalysis`; raw bodies `RD3D-SHADOW-WATER-DECOMPILED.txt`, 58 blocks), `ghproj_claude`
(`ghidra.ps1 decomp --create`, 2026-11-07; scratch dumps `shadow_builders.c`, `shadow_helpers.c`, `shadow_frustum.c`).
Shipped shaders read with `RdaConsole read` / from `%TEMP%\opencode\shaders-src\data\shaders`:
`data/shaders/fx/shadow.fx`, `include/constants_shadow.fxh`, `functions_shadow.fxh`, `functions_prop.fxh`,
`prop_culler.fx`, `prop_terrain.fx`, `constants.fxh`, `constants_light.fxh`, `defines.fxh`, `global.fxh`,
`functions_lighting_base.fxh`. Corpus line numbers (`renderer.c:NNN`, `named.c`) refer to the generated corpus.
Names: no usable RTTI; every name is a logged literal, a vtable slot proven by content, or labelled inferred.

## 0. Section map

| old doc § | new § |
|---|---|
| ENGINE-SHADOWS §0 one-paragraph version | §1 |
| ENGINE-SHADOWS §1 object map | §2 |
| ENGINE-SHADOWS §2.1–2.5 partition count | §3 |
| ENGINE-SHADOWS §3 split rule (shader SDSM) | §5 |
| ENGINE-SHADOWS §4.1 light view | §6.1 (corrected, §C) |
| ENGINE-SHADOWS §4.2–4.5 projection, half-texel, rect → viewport, division tables | §6.2–§6.5 |
| ENGINE-SHADOWS §5 filtering | §8 |
| ENGINE-SHADOWS §6.1–6.8 constants, defines, Poisson table | §9 |
| ENGINE-SHADOWS §7 corrections to RD3D | §C |
| ENGINE-SHADOWS §8 viewer change | §10 |
| ENGINE-SHADOWS §9 pipeline order | §11 |
| ENGINE-SHADOWS §10 NOT FOUND | §O |
| ENGINE-SHADOW-PASS §1 proven table | spread: §2, §7, §8, §6.1 |
| ENGINE-SHADOW-PASS §2.1–2.3 target descriptor, five named resources, format | §7.1–§7.3 |
| ENGINE-SHADOW-PASS §3.1–3.4 partition assignment, fixed ladder | §7.4–§7.6, §3.6 |
| ENGINE-SHADOW-PASS §4 light matrix | §6.1 |
| ENGINE-SHADOW-PASS §5 sampling exact lines | §8 |
| ENGINE-SHADOW-PASS §6 checklist, §7 deviations | §10 |
| ENGINE-SHADOW-PASS §8 UNKNOWN | §O |
| ENGINE-SHADOW-PASS §9 corrections | §C |
| ENGINE-SHADOW-CPU-PARTITIONS §0–§6 | §4 (default-path CPU builder) |
| ENGINE-SHADOW-CPU-PARTITIONS §7, §7.1 | §O |
| RD3D-SHADOW-WATER §0 object map | §2 (shadow rows), §W (water rows) |
| RD3D-SHADOW-WATER §1.1–1.2 renderer `0x18`, `CShadowManager` tables | §2 |
| RD3D-SHADOW-WATER §1.3–1.5 water/inland/ambient tables | §W |
| RD3D-SHADOW-WATER §2.1 renderer `0x18` layout | §2.2 |
| RD3D-SHADOW-WATER §2.2 SDSM pass `0x0d` | §5.1 |
| RD3D-SHADOW-WATER §2.3 Copy Depth `0x01` | §5.6 |
| RD3D-SHADOW-WATER §2.4.1–2.4.6 manager layout, `Update`, cbShadow, cull planes, per-object mask, handoff | §2.3, §3.1, §9.1, §3.7, §3.8, §11 |
| RD3D-SHADOW-WATER §2.5 matrix builder | §6.1 |
| RD3D-SHADOW-WATER §2.6 depth bias | §9.3 (`cLastFrameBlend`), §3.7 |
| RD3D-SHADOW-WATER §2.7 formats | §7.3 |
| RD3D-SHADOW-WATER §2.8 the 4 partitions | §7.4 |
| RD3D-SHADOW-WATER §3, §4 water, ambient → GPU | §W |
| RD3D-SHADOW-WATER §5 constants | §9.7 (shadow), §W (water) |
| RD3D-SHADOW-WATER §6 pipeline order | §11 |
| RD3D-SHADOW-WATER §7 NOT FOUND | §O (shadow), §W (water) |

## 1. Summary

**CONFIRMED** (shipped `shadow.fx` + `141ea05d0`): Anno 1800 does **not** use a classic distance-cascaded set of maps.
It renders **one** 2048×2048 depth map `RT_SHADOW_DEPTH` and divides it into 1–4 partitions (a 2×2 quadrant atlas).
Two builders fill the partitions:

- **GPU SDSM** (`shadow.fx` technique `CalculateShadowMatrices`): a compute pass reads the depth buffer, takes the
  *visible* view-space z range and splits it **geometrically** between `max(minZ, 5 m)` and `min(maxZ, 500 m)`;
  each partition gets an **off-centre orthographic** projection fitted to the light-space AABB of its pixels. Runs
  **only when the active count `+0x204 == 4`**, i.e. configured count 6 (§3.2).
- **CPU builder** `141ea1380` — the **shipped default path** (configured 4 → 2 or 3 active): a **trapezoidal shadow
  map** (TSM, Martin & Tan) fit of the light-space frustum footprint (§4). The "off-centre ortho" description does
  not apply at this setting (§C row 14).

Filtering is a hardware comparison sampler (`LINEAR`, `CLAMP`, `LESS_EQUAL`) plus a Poisson kernel — **6 taps,
radius 1.5 texels** by default (§8), a cube-root area depth bias, a normal-offset bias on the writer, and a
10 % partition overlap resolved by a blue-noise dither.

## 2. Objects and functions

### 2.1 Globals

| global | object | proof |
|---|---|---|
| `DAT_1462bc668` | **renderer `0x18` SDSM instance** (0xc0 B, vtable `0x1451fbf50`, 20 slots) | written by `CRenderEngine::CreateRenderer` case 0x18 (`RD3D-RENDER-MAP` §9); `+0x30/+0x38/+0x40` = the 3 textures created by its `Init`; dtor `141da1b30` clears it |
| `DAT_1462bc718` | **`CShadowManager`** (vtable `0x145207138`, 18 slots, ctor `141e9da70`) | `DAT_1462bc718 = param_1` in `141e9da70`; vtable[1] = `14006b010` (`return 1`) = the `IsEnabled()` used by every shadow path |
| `DAT_1462bc780` | scene/render-target broker: `+0x48`→`+0x48` = **shadowMapDepth** (`RTT_SHADOW`), `+0x60`→`+0x48` = depth copy | `141dc1d30`, `141d1b850`, `141ec5540` |
| `DAT_1462bc798` | sun/light object (`+0x18..+0x20` = direction, `+0x08` = transform) | `141dc1350`, `141e9e3a0`; `renderer.c:438279` `*(param_1+0x218) = DAT_1462bc798 + 8` |
| `DAT_1462bc808` | camera (`+0x10..0x18` pos, `+0x30..0x38` forward, `+0x310..0x348` frustum corners, `+0x678/+0x688/+0x698` clip planes) | `141e9f5f0`, `141dc1350` |
| `DAT_1462bc5e8` | engine render settings (`+0xf4` water effects, `+0xf5` physical waves, `+0xf8` phys-wave grid, `+0xed` contact shadows) | gates in every water pass |
| `DAT_1462bc7d0` | render-settings object (0x4e38 B, ctor `141e957a0`); `+0x4d60` = debug-view object (`+0x3c` view mode, `+0x774..0x884` shadow/cloud params) | `141e9e3a0`, `141daa5b0` |
| `DAT_1462da26d` | "shadows disabled" global: non-zero forces `+0x200 = +0x204 = 0` | `141e9e3a0` |
| `DAT_1462da268` | debug partition-count override | `141ea5510`, `141dc1350` |

### 2.2 Renderer `0x18` — SDSM (object 0xc0 B)

| address | class::method | role |
|---|---|---|
| `141da1b30` | `Renderer<0x18>::~Renderer` | deleting dtor (`operator delete(this, 0xc0)`), clears `DAT_1462bc668` |
| `14006b010` | `IsEnabled` | `return 1` |
| `141da1ba0` | `Init` | loads `data/shaders/fx/shadow.fx` with 6 defines (registers `SHADOW_MAP_CASCADE_COUNT` default 4, `NUM_GRID_HIGHLIGHT_CONSTANTS` 5); creates `ShadowSDSMTempBuffer(SB)`, `ShadowInfo0(SB)`, `ShadowInfo1(SB)`; allocates the constant set `FUN_141e9b9b0(DAT_1462bc728, this+0x28, …)` |
| `141da2200` | `Shutdown` | releases `+0x30/+0x38/+0x40` through `device->vtbl[0xf8]` |
| `141d8ba40` | `IsReady` | `effect(+0x28) != 0 && effect->+0x151 != 0` |
| `141da2280` | `Reset` | calls child `vtbl[0x28]`, then **swaps `+0x38`/`+0x40`** (ShadowInfo0 ↔ ShadowInfo1) |
| `141da22f0` | `CreateChild` | allocates **0xb0** B, vtable `0x1451fa6c8`; child dtor `141dc1310` |
| `141da1a60` / `141da1ac0` / `141d84760` | shared slots 16/17/19 | child add / remove / delete-through-vtable |
| `141dc1350` | pass `0x0d` **`SDSM Screen-Space Analysis`** | 5 dispatches (§5.1) |
| `141dc1d30` | pass `0x01` **`Copy Depth After Transparent`** | technique `CopyDepthAfterTransparent` (§5.6) |

Object layout: `+0x00` vtable · `+0x08..0x18` base state · `+0x20` render scene · `+0x28` `CEffectFile*` `shadow.fx`
(`+0x151` = has techniques) · `+0x30` `ShadowSDSMTempBuffer` · `+0x38` `ShadowInfo0` (this frame) · `+0x40`
`ShadowInfo1` (= `cShadowInfoLastFrame`) · `+0xb8` scratch flag (ctor `puVar3+0x17`).

### 2.3 `CShadowManager` — functions and fields

| address | slot | role |
|---|---|---|
| `141e9da70` | ctor | `+0x1e4/+0x1e8 = 0x800` (first 0x600), `+0x1ec = 4` (first 6), `+0x1f8 = 0x3e4ccccd` (0.2), `+0x1fc = 4`; zeroes `+0x18..+0x1e0`; seeds vector `+0x548`, planes `+0x660`, 9 matrices `+0x238` |
| `141e9df20` | 3 `Init` | `FUN_141cf18f0(&v,0,"DECLARE_SHARED_TEXTURES")` + `constants_shadow.fxh`; creates `RT_DEPTH_AFTER_TRANSPARENT` → `+0x228`, `RT_SHADOW_DEBUG` (256×256, `renderer.c:438182`, gated on `+0x1e1`) → `+0x230` |
| `141e9e340` | 4 `Shutdown` | `FUN_141ea0790` + release `+0x228` |
| `141e9e3a0` | 9 `Update` | count state machine (§3.1), builder dispatch, cloud deltas, uploads `cbShadow` (0x194 B) |
| `141e9e900` | 12 | binds `renderer->+0x38` (current ShadowInfo) to SRV slot 3 of `+0x40`, `*(cascadeObj+0x48)` to slots 1/1/2 of `+0x28/+0x30/+0x38` |
| `141e9e9c0` | 15 | 5-byte thunk `thunk_FUN_14f9b28a0` (body in `.text1` `0x14f9b28a0`, not decompiled) |
| `141e9e9f0` | 17 | trivial accessor |
| `141ea0120` | — | resolves the five named shadow resources (§7.2) |
| `141ea05d0` | — | creates `RT_SHADOW_DEPTH` → `+0x220` (§7.1) |
| `141ea0790` | — | clears `cShadowDepthMap`, `cShadowStencil`, `cShadowInformation` (`renderer.c:439614-439625`), releases `+0x220` |
| `141ea0830` | — | builder dispatch: count switch → `141ea0cd0` (0) / `141ea1380` (1–3) / `141ea5510` (4) / `141ea2570` (5); fills the 16 Poisson rows; zeroes `cShadowPartitionDivision` |
| `141e9f5f0` | — | cascade cull planes into `+0x660`, mask `+0x740` (§3.7) |
| `141eaccd0` | — | sun-angle test, configured 4 → 3 or 2 (§3.1) |
| `141e9ea20` | — | per-object partition mask (§3.8) |
| `141d12e10` | — | culls casters into per-partition lists |
| `141d82d40` | — | per-node partition/LOD/fade selection via `+0x208` |
| `141dad3f0` | — | enables pass scopes for the partitions in the vector (§3.5) |
| `141dad640` | — | partition pass body (passes 4–7): rect → viewport, `cMtxShadowVP` (§6.4) |
| `141fb18e0` | — | light-space view-matrix builder (§6.1), `renderer.c:619088` |

| off | type | meaning |
|---:|---|---|
| `+0x08` | `void*` | scene used by effect creation |
| `+0x10` | `CEffectFile*` / flag | `constants_shadow.fxh`; set to `1` only when all five named resources resolve (`renderer.c:439485-439493`) |
| `+0x18` | cb wrapper / byte | `cbShadow` (`renderer.c:439456`); also the "shadows enabled" gate in `Update` |
| `+0x20` | | `cShadowMap` (`renderer.c:439352`) — RD3D read it as the cbShadow wrapper (§C) |
| `+0x28` / `+0x30` / `+0x38` | | `cShadowDepthMap` / `cShadowStencil` / `cShadowInformation` (`renderer.c:439378/439404/439430`) |
| `+0x48` | `float[0x194/4]` | `cbShadow` staging block, uploaded verbatim |
| `+0x1b8..0x1c4` | `float4` | `cCloudShadows` source (`dbg+0x878..0x884`) |
| `+0x1c8..0x1d4` | `float4` | `cCloudShadowsDeltas` |
| `+0x1d8` | `float` | `cInvertCloudShadows` (from `dbg+0x874`) |
| `+0x1e0` | byte | shadows active |
| `+0x1e1` | byte | create `RT_SHADOW_DEBUG` |
| `+0x1e4`,`+0x1e8` | u32 | 0x800 / 0x800 map size |
| `+0x1ec` | u32 | **configured** partition count (default 4) |
| `+0x1f0` | u32 | 1 (selects the world-height clamp and the `k` factor in §4; writer not traced) |
| `+0x1f4`,`+0x1f5` | byte | 1, 1 |
| `+0x1f8` | float | 0.2 count quantiser |
| `+0x1fc` | u32 | 4 = cap on partitions pushed into the vector |
| `+0x200` | u32 | configured count used this frame |
| `+0x204` | u32 | **active** count (0–5) |
| `+0x208` | u32 | mask: `0|1→1, 2→2, 3→4, 4→0x10, 5→8` |
| `+0x20c` | byte | "steep-down" flag from `141e9ed40` (§4.3) |
| `+0x210` / `+0x218` | ptr | `camera + 8` / `light + 8` |
| `+0x220` | `CTexture*` | the single `RT_SHADOW_DEPTH` (`+0x48`→`+0x50/+0x54` = width/height) |
| `+0x228` | `CTarget*` | `RT_DEPTH_AFTER_TRANSPARENT` |
| `+0x230` | `CTarget*` | `RT_SHADOW_DEBUG` |
| `+0x238 + i*0x40` | `float4x4 ×9` | partition matrices, seeded from identity `0x145e64e90` (ends `+0x478`) |
| `+0x438..+0x474`, `+0x498..0x4a4` | planes | per-object mask planes for 3 / 2 active |
| `+0x4a8 + i*0x28` | float pairs | 5-partition fixed ladder (§3.6); `+0x4c0 + i*0x28` selection planes (`d` at `+0x4c8`), `+0x524` distance gate |
| `+0x548` / `+0x550` / `+0x558` | `std::vector` | partition entries, stride **`0x5c`**; count cached at `+0x570` |
| `+0x560 + i*4` | int | pass mask per entry (`0x10/0x20/0x40/0x2000`) |
| `+0x578` | ptr | near/far plane result of `141dc0120` |
| `+0x608` / `+0x610` | `float3[]` | frustum-corner working array (stride 0xc) |
| `+0x620` / `+0x628` | `u32[2][]` | corner index pairs for side planes |
| `+0x650..0x65c` | float4 | accumulated cloud scroll |
| `+0x660 + i*0x10` | float4 ×N | cull planes, bit `i` in `+0x740` |

## 3. Partition count

### 3.1 Configured (`+0x1ec`) → active (`+0x204`) — `141e9e3a0`, CONFIRMED (decompile)

```c
+0x210 = camera + 8;  +0x218 = light + 8;
if (!light || !+0x1e0 || !+0x18) return;                       // shadows off
if (!DAT_1462d7748+0x388) +0x570 = (+0x550 - +0x548) / 0x5c;   // count cached from the vector
cfg = +0x1ec;  +0x550 = +0x548;                                // clear the vector
+0x200 = cfg;  +0x204 = 1;
if (DAT_1462da26d == 0) switch (cfg) {
    case 0: +0x204 = 0; break;
    case 4: +0x204 = FUN_141eaccd0(this) ? 3 : 2; break;        // default
    case 3: +0x204 = 3; break;   case 2: +0x204 = 2; break;
    case 5: +0x204 = 5; break;   case 6: +0x204 = 4; break;
} else { +0x200 = 0; +0x204 = 0; }
FUN_141ea0830(this);  +0x208 = mask;  FUN_141e9f5f0(this, camera + 8);
```

`engine.ini` `RenderEngine.<tier>.Shadow = 4` (UltraHigh) is `+0x1ec = 4` (source: CPU-PARTITIONS §0; the
settings path is in [`ANNO1800-17-GRAPHICS-SETTINGS.md`](ANNO1800-17-GRAPHICS-SETTINGS.md)).
`141eaccd0` returns `clamp(1 - camera->+0x134 * 0.45f, 0, 1) < |dot(lightDir, cameraForward)|`
(`DAT_14550d6c8 = 0.45f`; normalises `light+0x10..0x18` and `camera+0x30..0x38`): the sun near-perpendicular to the
view axis → **3**, otherwise **2**. `SHADOW_MAP_CASCADE_COUNT = 4` is the shader bound (`functions_shadow.fxh:9`,
must match `ShadowTypes.h`), independent of the runtime count.

### 3.2 `+0x204 == 4` gates the GPU path — CONFIRMED

`141dc1350`: `if (shadowmgr->vtbl[1]() && *(int*)((char*)DAT_1462bc718 + 0x204) == 4 && effect->+0x151 && ...)`. Only
`+0x1ec == 6` (or `DAT_1462da268`) maps to 4. With the shipped default the matrices come from `141ea1380` (§4).
Both paths write `+0x238` matrices, `cShadowPartitionDivision`, `ShadowInformation`.

### 3.3 The 4-partition builder picks its own tile count (`141ea5510`) — CONFIRMED

```c
d = normalize(avg(camera far corners 1..3) - camera pos)
t = max(cameraForward.z /*camera+0x34*/, d.z)
t = clamp((t + 1.0f) / 1.3f, 0, 1)      // 0x14550d8c8 = 1.3 (verified)
t = powf(t, 2.0f)                       // 0x14550da48 = 2.0 (verified)
n = (int)ceilf(t / 0.2f)                // +0x1f8
n = clamp(n, 1, +0x1fc /*4*/);  if (DAT_1462da268) n = DAT_1462da268;  if (renderer18->+0xb8) n = +0x1fc;
```

`FUN_14499c1dc` = `ceilf` (verified: `abs<1 → 1`, else truncate + 1), `FUN_1443fe4c0` = `powf`. Looking down → 4,
horizontal → 3, up → 1–2. Light view here: `eye = light+4`, `target = eye + light+0x10..0x18`.

### 3.4 3-partition area ratio (`141ea1380`) — CONFIRMED

`a[i] = FUN_141eaaf20(partition i)` (trapezoid area, §4.6); `a0 /= (a2 + a0)`, `a1 /= (a3 + a1)`; each clamped to
`[DAT_14550d614, DAT_14550d7ac] = [0.25f, 0.75f]` (verified) unless exactly 0 or 1. This is the shader comment's
"hand-tweaking" (`shadow.fx:224-231`): partition 0 gets half the map ("extra wide shadow map region",
`shadow.fx:225`), so partition 1 is shortened (`splitDistanceVS *= 0.6667`, `shadow.fx:230`).

### 3.5 Partitions used this frame (`141dad3f0`) — CONFIRMED

```c
n = (+0x550 - +0x548) / 0x5c;
for (i = 0; i < n; i++) { mask = *(int*)(+0x560 + i*4);
    idx = {0x10:4, 0x20:5, 0x40:6, 0x2000:7}[mask];  cascadeCtx = *(DAT_1462d7748 + 0x348) + idx*8; enable; }
+0x160 = 0;
```

The mask value is the pass index (partition 0 → pass 4 … 3 → 7). `cUsedShadowPartitions` = vector length, capped at 4.

### 3.6 Fixed ladder in the 5-partition builder (`141ea2570`) — data CONFIRMED, meaning INFERRED

`FUN_141ea2570` (corpus `renderer.c:440674`, 11944 bytes) writes `renderer.c:440988-440995`:
`+0x4a8 = camera[0x138]`, `+0x4ac = +0x4d0 = 0x41800000` (16.0), `+0x4d4 = +0x4f8 = 0x42200000` (40.0),
`+0x4fc = +0x520 = 0x42c00000` (96.0), `+0x524 = 0x43440000` (196.0): **camera → 16 → 40 → 96 → 196 m**, stride
`0x28`, ending at `+0x548` (4 × `0x28` = `0xa0`). Reachable only through `DAT_1462da268` (cap `+0x1fc = 4`). No
reader of `+0x4a8..+0x544` found (scan of `named.c` + `renderer.c` for `+ 0x4a8)` / `+ 0x4d0)` / `+ 0x4f8)` /
`+ 0x520)`). Do not build the viewer on it.

**Reader byte scan 2026-11-28.** `searchbytes` over the whole image for `F3 0F 10 ?? A8 04 00 00`
(`MOVSS xmm,[reg+0x4a8]`) and `0F 28 ?? A8 04 00 00` (`MOVAPS xmm,[reg+0x4a8]`): **0 hits each**. The fixed
ladder is write-only in the shipped code, or read through a different base/offset. The writer is
`141ea2570` (this section); the reader stays **NOT FOUND**, and the 3-partition builder (`141ea82a0`,
§4.1a) does not use this ladder at all.

**Feature conclusion (2026-11-28).** The fixed ladder is **write-only/dead**. The live split source is the
**shader formula** `shadow.fx:225-230`: `splitDistanceVS = minZ * pow(maxZ/minZ, (partition+1) /
cUsedShadowPartitions)`, with the `0.6667` correction for partition 1 when `cUsedShadowPartitions == 3`,
then `lerp(..., cShadowInfoLastFrame[partition].SplitDistance, cLastFrameBlend)`. It is built by the
3-partition builder `141ea82a0`, not by reading `+0x4a8`. The viewer only sets `cUsedShadowPartitions` to
`1`/`0` (`Dx12Viewer.ShippedPlants.cs:954`) and does not implement the formula, so the split feature is
decoded on the engine side and **viewer delivery is OPEN**. Do not build on the 16/40/96/196 ladder.

### 3.7 Cull planes (`141e9f5f0`) — CONFIRMED (decompile)

```
p[0] = camera near plane (FUN_141dc0120 over 4 transformed corners)
for each edge (i,j) of the corner-pair table (+0x620..0x628): n = normalize(cross(corner[i]-corner[j], lightDir));
      emit n if all other corners are in front, -n if all behind
p[k] = (lightDir, -(min over 5 corners of dot(lightDir, corner)) - 192.0f)      // DAT_14550de38
emit camera plane 0x678 / 0x688 / 0x698 if dot(plane, lightDir) < 0
```

Epsilons: `0x14550e03c` 9.223e18 ("max float" seed), `0x14550e07c` −1.0e-4, `0x14550d448` 6.1e-5; test vector
`0x14550f790` = `{0, 1, 0, 3}`.

### 3.8 Per-object partition mask (`141e9ea20`) — CONFIRMED (decompile)

| active | mask |
|---:|---|
| 0, 1 | `0x10` |
| 2 | plane `+0x498..0x4a4` → `0x10` / `0x20` |
| 3 | 4 planes `+0x438..+0x474` → `0x10/0x20/0x40/0x2000` |
| 4 | **`0x2070`** — always all four |
| 5 | `dist - radius < +0x524`, then 4 planes at `+0x4c0 + i*0x28` |

`141d12e10` uses this mask only for `+0x204 == 5`, otherwise the object's own flags. `141d82d40` applies the fade:
`DAT_14550df00 = 800.0f` max shadow distance, `DAT_14550de54 = 240.0f` for `mesh+0x18 == 7`, `0x14550d74c` 0.6 divisor.
`Model Shadow` (`141ed5290`) recomputes the index from the vector length and draws only when the TLS view's id
equals `i+4` (`RD3D-RENDERERS.md`; it divides by the stride, quoted as `0x30` there — see §C).

## 4. The default path — CPU partition builder `141ea1380` (CONFIRMED decompile, constant addresses pending)

### 4.1 Driver

```
141eab130(this, corners[8], ray[2])                         // §4.2
if (+0x204 == 1 || 2) 141ea5ce0(this, corners, ray, part0, part1)   // §4.4
else if (+0x204 == 3) 141ea82a0(this, corners, ray, part0)          // OPEN, not decoded
for each partition: 141ea9640(this, &out, partN)               // §4.5
if (+0x204 == 3) area ratio (§3.4)
atlas rects (afStack_368): 1 → {0,1,0,1}; 2 → {0,.5,0,1}, {.5,1,0,1}; 3 → 4 rects from clamped a0/a1 and 0.5/1.0
then FUN_141eaa100 writes +0x238 + i*0x40, FUN_141ea5470 pushes the vector entry
```

Corpus: `141ea1380` at `renderer.c:440078` (4590 B). Other callees: `141eaa430` (78 lines), `141eaa8b0` (128),
`141f21090` (164). An older chain (`FUN_141eab130` → `FUN_141ea5ce0`/`FUN_141ea82a0` → `FUN_141ea9640` →
`FUN_141eaa100` → `FUN_141ea5470`) is the same.

### 4.1a `141ea82a0` — the `+0x204 == 3` branch (structure CONFIRMED, formula OPEN)

The function takes `(this, corners[8], ray, out)`: `param_2` is the eight light-space frustum corners (0x18
floats: A=`0..2`, B=`3..5`, C=`6..8`, D=`9..0xb`, E=`0xc..0xe`, F=`0xf..0x11`, G=`0x12..0x14`,
H=`0x15..0x17`), `param_3` the ray (2 qwords), `param_4` the output (four 0x30-byte transforms at
`+0x00/+0x30/+0x60/+0x90`).

- Side sign: `fVar17 = (dot(*(this+0x218)+0x10, *(this+0x210)+0x30) >= 0) ? 1.0 : -1.0` (first block).
- Four projective transforms, each from four of the eight corners, through
  `FUN_141ea7570(this, points4, 4, ray, out+off)`:
  | call | corners | output |
  |---|---|---|
  | `0x141ea854e` | C, D, G, H | `param_4 + 0x00` |
  | `0x141ea876b` | A, B, C, D | `param_4 + 0x30` |
  | `0x141ea8985` | E, F, A, B | `param_4 + 0x60` |
  | `0x141ea8bb0` | E, F, G, H | `param_4 + 0x90` |
- `FUN_141ea7570` normalises the four points into a projective frame, writes a six-float transform into
  `param_5` (`param_5[0..5]`), and derives a depth range from the light-space z (`0.1`/`0.6` constants).
- A degenerate quad (the cross-product test before each call) zeroes that output's 0x30 bytes.
- After the four calls, `0x141ea8bff CALL 0x141eabe80` runs (the eight-corner producer §4.2 is the same
  helper), then the function reads `*(this+0x210)+0x318..0x34c` (camera matrix) for a final projection.

The four outputs are **four partition records**, not four corner transforms of one partition: the caller
`141ea1380` has four contiguous 0x30-byte stack records `auStack_208`, `auStack_1d8`, `auStack_1a8`,
`auStack_178` (0x30 apart) and passes `auStack_208` as `part0`; `FUN_141ea82a0` writes exactly those four
addresses. The caller then:
- always converts `auStack_208` (`FUN_141ea9640`, partition 0);
- for count 2/3 converts `auStack_1d8` (partition 1);
- for count 3 converts `auStack_1a8` (partition 2);
- the fourth record (`auStack_178`) is not rendered for count 3; it supplies `a3` in the §3.4 area ratio
  (`a0 /= a2+a0`, `a1 /= a3+a1`), which is why the builder computes it.
So the three rendered partitions are P0=(C,D,G,H), P1=(A,B,C,D), P2=(E,F,A,B); P3=(E,F,G,H) is the
area-ratio spare.

**OPEN:** the split-distance formula (how the eight corners are derived); the `141eabe80` call's role.
The row in §O 3 is now "four partition records decoded, split formula open".

### 4.2 `141eab130` — frustum corners in light space

1. `M = camera[+0x310 .. +0x34c]` (4×4, `:35-47`). 2. `141eabe80` fills 8 clip-space corners (x, y = ±1, z ∈ {0, 1});
`ray = (0,0,0) → (0,0,1)`. 3. Each is mapped by `M` with the divide (`:61-128`). 4. `141e9ed40` clamps (§4.3).
5. `141eaa020(this, &M)` overwrites `M` with the light view: look-at from the origin along `light + 0x10..+0x18`,
`up = (0,1,0)`, via `141fb18e0`; no light → identity `0x145e64e90`. 6. Corners and ray are mapped by the light view
(`:131-198`). 7. If `+0x20c`: ray = midpoint of corners at `+0x3c` and `+0x54` plus a unit perpendicular in
light-space XY (`:199-228`).

### 4.3 `141e9ed40` — world-height clamp (only when `+0x1f0 == 1`)

Per near→far edge: intersect with **y = −3.0**; t ∈ [0,1] moves the far corner. `edgeDirY = normalize(far − near).y`
for the first two edges. All 4 hit and both `edgeDirY < −0.18` (steep down): `+0x20c = 1`, and if `+0x200` is 2 or 4,
**`+0x204 = 1`**. Otherwise `+0x20c = 0`. If `+0x204 == 3` the unclamped corners are restored. Else if camera
height (`camera + 0x8..0x10`, `fStack_134`) **> 128.0**, edges are clipped at **y = 128.0** (t ∈ [0,1)); with exactly
2 hits the other two corners are re-intersected. Literals −3.0, −0.18, 128.0 inline; addresses pending (`verify`/`const`).

### 4.4 `141ea5ce0` — 1–2 partitions, trapezoid around the light-space footprint

1. Flatten corners + ray to light z = 0 (`:9-21`). 2. `d = normalize(ray1.xy - ray0.xy)`; rotate/translate so the
ray starts at the origin along +X (`:22-118`, inline matrix `uStack_1b8..uStack_180`). 3. `minX`, `maxX` (±1e32 seeds),
`extent = maxX - minX` (`:119-186`). 4. `camF = normalize(camera + 0x30..0x38)`, `L = normalize(light + 0x10..0x18)`,
`focusDir` = camF minus its L component (`:187-282`). 5. `t = pow(|dot(L, camF)|, 5.0)` (`FUN_1443fe4c0`,
`0x40a00000` = 5.0). 6. `k`: `+0x1f0 == 1` and `+0x20c` → `clamp(0.75 / camera[+0x134] - 1, 0, 1) + 4`;
`+0x1f0 == 1` otherwise → `(1 - |dot(L, focusDir)|) + t + 1`; `+0x1f0 != 1` → `t * 4.5 + 1`.
7. `f = (active == 1 ? 0.15 : 0.07) * extent * k`. 8. Apex `= minX - (f*extent - f*extent*0.6) / ((extent - 2f) + extent*0.6)`.
9. `s = y / (x - apex)` per corner → `sMin`, `sMax`. 10. Quad (`param_4`, 4 × float3, z = 0): near edge at `x = maxX`,
`y = sMin*(maxX-apex)`, `sMax*(maxX-apex)`; far edge at `minX` likewise (`:340-366`). 11. Two partitions
(`:366-520`): `Ln = (extent*0.1) / (1/sqrt(sMin²+1))`, `Lf = (extent*0.1) / (1/sqrt(sMax²+1))`; near quad `param_5`
= near corners plus those moved `0.95 * L` along each side; far quad `param_4` = near corners advanced the full `L`
(5 % overlap). 12. Back to light space by the inverse of step 2 (`FUN_141fb2000`, 4×4 inverse, `:521+`).
Literals 0.15, 0.07, 0.6, 0.1, 0.95, 4.5, 4, 0.75, 5.0 — addresses pending.

### 4.5 `141ea9640` — trapezoid → unit square (TSM matrix)

Applied per step by `FUN_141eac980`: **T1** (`:289-332`) translate the near-edge centre `(q0+q1)/2` to the origin,
rotate the edge onto x (`rot = normalize(q1 - q0)`); **T2** (`:333-366`) translate the apex (side-line intersection,
`:333-345`) to the origin; **T3** shear `x += (-u/v) * y`; **T4** (`:367-384`) scale `(1/q2.x, 1/q2.y)`; **N_T**
(`:385-404`) `a = -((q0.y+1)/q0.y + (q2.y+1)/q2.y) * 0.5 + 1`, `b = 1 / ((a*q0.y + 1)/q0.y)`, rows `x' = -x`,
`y' = a*b*y + b`, `z' = z`, `w' = y`. Product written to `param_2` (`:405-479`): x, y **projective**, z passes through.

### 4.6 `141eaaf20` — trapezoid area; `141eaa100` — texture-space bias

`area = ((|q1-q0| - |q2-q3|) * h * 0.5) + |q2-q3| * h`, `h` = distance far edge → near-edge line (`:507-554`).
`141eaa100`: `+0x220` null → identity (`0.5f`); else `w,h = (*(+0x220)+0x48)+0x50 / +0x54` (2048 × 2048,
`ShadowPass.MapSize` in the viewer), per row `u = 0.5*x + w*(0.5 + 0.5/width)`, `v = -0.5*y + w*(0.5 + 0.5/height)`
(`:600-653`), i.e. `M2 = S * M1`, `S = [[0.5,0,0,sx],[0,-0.5,0,sy],[0,0,1,0],[0,0,0,1]]`, `sx = 0.5f/w + 0.5f`: the
[-1,1] → [0,1] fold with y flip and half-texel offset that stops edge crawl. Matrices stored at `+0x238 + i*0x40`
(9 slots, seeded from `0x145e64e90`, dumped: 4×4 identity).

## 5. GPU SDSM path (`+0x204 == 4` only)

### 5.1 Pass `0x0d` `141dc1350` — gates, resources, dispatches (CONFIRMED)

Gates: `shadowmgr->vtbl[1]()`, `+0x204 == 4`, `effect->+0x151`, `DAT_1462d7748+0x388 == 0` (not a thumbnail/override).
All five resources are cleared as UAV (`ctx->vtbl[0x178](res, fmt, -1, 0)`) then bound as SRV (`ctx->vtbl[0x10](res, slot, 0, 0xff)`):

| # | resource | clear | SRV slot | pass-IO name |
|---:|---|---:|---:|---|
| 1 | `renderer->+0x30` | 5 | 3 | `shadowInfoTemp` |
| 2 | `renderer->+0x38` | 5 | 3 | `shadowInfo` |
| 3 | `renderer->+0x40` | `0x15` | 3 | `shadowInfoLastFrame` |
| 4 | `*(*(DAT_1462bc780+0x48)+0x48)` | `0x14` | 1 | `shadowMapDepth` (`RTT_SHADOW`) |
| 5 | `*(shadowmgr+0x228)+8` | `0x15` | 0 | `depthAfterTransparent` |

Pass `0x0d` owns `defaultDepth(a4=0)`, `depthAfterTransparent(a6=2)`, `shadowInfoLastFrame(a6=2)`,
`shadowInfoTemp(a4=4)`, `shadowInfo(a4=3)` (`DefineRenderPassIO`, `RD3D-SHADERS.md` §3.4). Upload of `cbShadowSDSM`
(§9.3): `cb->vtbl[0x48](cb, this+0x58, 0x54)` → `vtbl[0x38](cb, 0x54)` → memcpy → `vtbl[0x40]` → `vtbl[0x50]`, guarded
by `*(cb+0xe9) & 1`. `n = CEffectFile::BeginTechnique(effect, 0)` = 5 passes; each `BeginPass` → dispatch
`ctx->vtbl[0xc8]` → `FUN_141cdd310()` (EndPass); `FUN_141cdd200()` EndTechnique; `FUN_141cdd240` binds each pass'
own UAVs (slots not visible in code). Width/height = viewport from `DAT_1462bc5e0->vtbl[0x58]` ÷ `FUN_141ee3200()`
(render scale), `(int)`; tile count `((int)(((int)h >> 31 & 0x7fU) + h) >> 7) + 1`.

| pass | shader (`shadow.fx`) | dispatch |
|---|---|---|
| p0 | `csClearZReduction` `[1,1,1]` | `1,1,1` |
| p1 | `csReduceZ` `[16,16,1]` | `(w>>7)+1, (h>>7)+1, 1` (128 px tiles) |
| p2 | `csCalculateSplits` `[SHADOW_MAP_CASCADE_COUNT,1,1]` | `1,1,1` |
| p3 | `csReduceLightBounds` `[16,16,1]` | `(w>>7)+1, (h>>7)+1, 1` |
| p4 | `csCalculateShadowMatrices` `[SHADOW_MAP_CASCADE_COUNT,1,1]` | `1,1,1` |

### 5.2 `csReduceZ` — visible view-space z (shipped `shadow.fx`)

```hlsl
minZ = cProjDesc.y; maxZ = cProjDesc.x;               // far, near
per 128×128 tile pixel: depthPS = SampleDepth(pixel);
    if (depthPS == 0 || depthPS >= 0.9999999) continue;
    posVS = MUL(float4(screenCoords, depthPS, 1), cMtxProjInv); depthVS = posVS.z / posVS.w;
InterlockedMin(cZBoundsOut[0].MinZVS, ...); InterlockedMax(...MaxZVS, ...);
```

`SampleDepth` (`shadow.fx:67-84`) reads the **half-res** `cDepthTexAfterTransparent` when `(x&1) && (y&1)` (every
4th pixel), so rivers/ghosts/transparencies participate.

### 5.3 `csCalculateSplits`

```hlsl
minZ = max(asfloat(MinZVS), 5.0);                     // shadow.fx:219
maxZ = min(asfloat(MaxZVS), MAX_SHADOW_DISTANCE_WS);  // 500.0, functions_shadow.fxh:12
splitDistanceVS = minZ * pow(maxZ / minZ, (partition + 1) / (float)cUsedShadowPartitions);
if (cUsedShadowPartitions == 3 && partition == 1) splitDistanceVS *= 0.6667;      // shadow.fx:230
if (partition + 1 < cUsedShadowPartitions)
    splitDistanceVS = lerp(splitDistanceVS, cShadowInfoLastFrame[partition].SplitDistance, cLastFrameBlend);
cShadowInformationUAV[partition].SplitDistance = splitDistanceVS;
```

Last split = whole range, not blended (`shadow.fx:235-236`); blending disabled on camera jumps (`shadow.fx:234`).

### 5.4 `csCalculateShadowMatrices` — off-centre ortho (`shadow.fx:433-450`)

```hlsl
zOffset = 10.0;  minZ = MinZ[g] - zOffset;  maxZ = MaxZ[g] + zOffset;
width = maxX - minX; height = maxY - minY;
translationX = -((maxX + minX) / width); translationY = -((maxY + minY) / height);
shadowNearPlane = 1.0; shadowFarPlane = 800.0;
P[0] = (2/width,0,0,0); P[1] = (0,2/height,0,0); P[2] = (0,0,1/(far-near),0);
P[3] = (translationX, translationY, near/(near-far), 1);
ShadowMatrix = MUL(cMtxLightView, P); DepthRange = (minZ, maxZ);
DepthTransform = (cMtxLightView[0].z, [1].z, [2].z, [3].z); MinLS = (minX,minY,minZ); MaxLS = (maxX,maxY,maxZ);
```

AABB = light-space AABB of the visible pixels (`csReduceLightBounds`; sky pixels intersect the camera ray with the
ground plane `y = 0`, `shadow.fx:246-390`); z bounds floored/ceiled before ±10. Ortho z is fixed (`1/799`); the
comparison value is renormalised `LinearStep(DepthRange.x, DepthRange.y, depthLS)` (`functions_shadow.fxh:315`) and the
writer stores the same (`vsObj2Shadow`, `functions_shadow.fxh:389-394`). `dot(DepthTransform, positionWS)` = light z.
Overlap: a pixel near a boundary is inserted in two partitions (`InsertPositionToAnalysis`, `shadow.fx:289-299`).

### 5.5 Receiver partition choice (`GetCascadedShadowTexCoord`, `functions_shadow.fxh:232-324`)

```hlsl
positionVS = MUL(positionWS, cMtxView); i = SHADOW_MAP_CASCADE_COUNT;
for (j = N-1; j >= 0; --j) if (positionVS.z < cShadowInformation[j].SplitDistance) i = j;
if (i > 0) { start = SplitDistance[i-1]; end = start * SHADOW_CASCADE_OVERLAP_FACTOR;   // 1.1
    if (positionVS.z < end && LinearStep(start, end, z) < blueNoise(screenPos % BLUE_NOISE_TEX_SIZE)) --i; }
if (i >= cUsedShadowPartitions || (cRenderPassHints & RPH_DISABLE_SHADOW_SAMPLING)) return 1.0;
```

A partition is a **view-space z band**, not a screen tile (`functions_shadow.fxh:237-254`). Beyond the last split:
no shadow. Constants `functions_shadow.fxh:12,23`; cullers must respect the overlap (`:21`).

### 5.6 Pass `0x01` `141dc1d30` — Copy Depth After Transparent

Gates `DAT_1462d7748+0x388 == 0`, `IsEnabled`, `+0x204 == 4`, `scene->+0x151`, `this->+0x10`.
`ClearUAV(shadowMapDepth, 0x13, -1, 0)`, `ClearUAV(depthAfterTransparent, 0x15, -1, 0)`; SRV `this+0x48` ←
shadowMapDepth slot 1, `this+0x50` ← depthAfterTransparent slot 0; technique 1 (1 pass):
`Dispatch((ctx->+0x118 + 0xf) >> 4, (ctx->+0x11c + 0xf) >> 4, 1)`; unbind `ctx->+0x130->vtbl[6]()`, `+0x130 = 0`,
`+0x168 = 0`. A 16×16-group compute copy of scene depth.

## 6. Projection, light view, atlas

### 6.1 Light view `141fb18e0(out, eye, target, up, roll)` — CONFIRMED

`fwd = normalize(target-eye)`, `right = normalize(cross(fwd, up))`, `up2 = normalize(cross(right, fwd))`,
`out = [right, up2, fwd, -dot(eye, axis)]` column-major (translation negated by XOR `0x80000000`), seeded from
`0x145e64e90`; optional roll (`param_5`, radians) rotates right/up2 about fwd. Call sites
(`renderer.c:288897-288915`, the clearest): `if (light[0x18] == 0 && light[0x20] == 0) up = (1,0,0) else (0,1,0)`;
`eye = (0,0,0)` (`uStack_190 = uStack_188 = 0`); `target = (light+0x18, +0x1c, +0x20)`. Same rule at
`renderer.c:440959` and `renderer.c:442230-442242` (there `eye = light+4..+0xc`, `target = eye + light[0x10..0x18]`,
object base differs by 8). **The `up` test is on `dir.x` and `dir.z`** (§C row 8). The ambient document supplies
only `<LightDirection>` (e.g. `(0.337518, -0.601815, -0.723809)`,
`data/config/engine/ambientsettings/local/bob_sreenshots_front.xml:22-25`); its tags (`:22-47`) have no shadow
distance/range/bias — only `SunAO`, `InvertCloudShadows`, `CloudShadowParams`. Shadow range is engine-side
(`MAX_SHADOW_DISTANCE_WS`, the 5.0 clamp).

### 6.2 Projection on each path

GPU path: off-centre ortho §5.4. CPU default path: TSM projective matrix §4.5 × texture bias §4.6.

### 6.3 Division tables — CONFIRMED (`.rdata` dump) / computed

| partitions | rects (min/max pairs) | source |
|---:|---|---|
| 1 | `{0,1, 0,1}` | `0x14550f3d0` = `{0.0, 1.0, 0.0, 1.0}` |
| 2 | `{0,0.5, 0,1}`, `{0.5,1, 0,1}` | `0x14550f390`, `0x14550f3e0` |
| 3 | `{0,0.5, 0,1}`, `{0.5,1, 0,0.5}`, `{0.5,1, 0.5,1}` | computed in `141ea5510` `uVar9==3` (and from a0/a1 in `141ea1380`) |
| 4 | four quadrants | `141ea5510` else-branch (`fVar10 = 0.5`, `0x14550d700`) |

Areas 1.0 / 0.5 each / 0.5·0.25·0.25 / 0.25 each. The read side treats `cShadowPartitionDivision` as `xy = offset`,
`zw = size` (`functions_prop.fxh:63-66`, `functions_shadow.fxh:300-301`, `uv * zw + xy`), so the shipped header's
`(xMin, yMin, width, height)` is correct and the `.rdata` tables are min/max pairs; the converter is the (unlocated)
writer of `cbShadow+0x130`.

### 6.4 Rect → viewport (`141dad640`)

```c
entry = vector + (+0x160) * 0x5c;
x0 = (int)(mapWidth * entry[0]); y0 = (int)(mapHeight * entry[1]); x1 = (int)(mapWidth * entry[2]); y1 = (int)(mapHeight * entry[3]);
box = {x0, y0, x1, y1, 0.0f, 1.0f};           // packed {0,4,8,12,16,20}
FUN_141db3080(RT_SHADOW_DEPTH, partition == 0 ? 0 : 6);
cMtxShadowVP = entry[7..0x16];                // the 4×4 at +0x1c of the entry
```

Entry = 23 floats: rect 4 + extents 2 + pad 1 + matrix 16.

## 7. The shadow render target and the caster pass

### 7.1 `RT_SHADOW_DEPTH` descriptor (`141ea05d0`) — CONFIRMED (instructions)

One creation site: the only `FUN_14004f460(…,"RT_SHADOW_DEPTH",0xf)` is `renderer.c:439555` (corpus scan for `"RT_`:
`RT_SHADOW_DEPTH` once, `RT_SHADOW_DEBUG` once).

```
141ea0604: MOV EAX,[R14+0x1e4]        141ea060b: MOV [RBP-0x49],EAX   ; desc+0x20 width  = 2048
141ea060e: MOV EAX,[R14+0x1e8]        141ea0615: MOV [RBP-0x45],EAX   ; desc+0x24 height = 2048
141ea0618: MOV [RBP-0x35],0x2  ; desc+0x34 = 2      141ea061f: MOV [RBP-0x29],0x1 ; desc+0x40 = 1
141ea0651: MOV [RBP-0x2d],0x3  ; desc+0x3c = 3      141ea064c: CALL 0x14004f460  ; "RT_SHADOW_DEPTH" (0x14520c490)
141ea0682: CALL [RAX+0xb0]     ; tm->vtable[22]     141ea06a1: CALL R9           ; device->vtable[0x18](desc,&out)
141ea0755: MOV [R14+0x220],RDI ; shadowmgr+0x220 = the texture
```

`desc+0x38` is never written (initialiser `141d06890`: `MOV qword ptr [param_1+0x34],2` → `+0x34 = 2`, `+0x38 = 0`).
`+0x28, +0x2c, +0x30, +0x3c, +0x40` = `1, 1, 1, 3, 1` (for the sky cube `+0x2c/+0x30` = 6 / 3, `renderer.c:446208-446209`).

### 7.2 Five named resources (`141ea0120`) — CONFIRMED

`cShadowMap` → `+0x20`, `cShadowDepthMap` → `+0x28`, `cShadowStencil` → `+0x30`, `cShadowInformation` → `+0x38`,
`cbShadow` → `+0x18` (`FUN_14004f950(v,"cShadowMap")` …). `+0x10 = 1` only if all five resolve, else the shadow system
silently disables itself. `cShadowDepthMap` / `cShadowStencil` are declared but never used in any shipped `.fx`
(`constants_shadow.fxh:60-61` are the only hits across `fx/` and `include/`): one texture, bound as `cShadowMap`; no
stencil plane needed.

### 7.3 Pixel format — CONFIRMED `D32_FLOAT_S8X24_UINT` (`RF_D32FS8`)

`EFormat` name → id (`renderer.c:486441-486616`): `RF_D16 = 1`, `RF_D24S8 = 2`, `RF_D32FS8 = 3`, `RF_D32F = 4`,
`RF_R8G8B8X8 = 5`, `RF_R8G8B8A8 = 6`, `RF_R8G8B8A8_SNORM = 7`, `RF_R8G8B8A8_SRGB = 8`, … `RF_R16 = 0x11`,
`RF_R16F = 0x12`, … `RF_R16G16B16A16F = 0x1b`, `RF_R32G32B32A32F = 0x1d`, … `RF_BC7_SRGB = 0x2c`.
id → `DXGI_FORMAT` dword table `0x1451f5920`: `[1]=0x37(55), [2]=0x2d(45), [3]=0x14(20), [4]=0x28(40), [5]=0x58(88),
[6]=0x1c(28), [7]=0x1f(31), [8]=0x1d(29), … [27]=0x0a(10), [29]=2`; the two tables agree entry for entry.

- **CONFIRMED 2026-11-28 — depth format is `D32_FLOAT_S8X24_UINT` (`RF_D32FS8`, EFormat 3).** The
  `RT_SHADOW_DEPTH` descriptor is the **per-slice RTT descriptor** in `RD3D-RTT-DEFINITIONS.md` §3:
  `+0x34` = **kind** (`2` = plain 2D, `5` = cube, `6` = MSAA), `+0x38` = **colour EFormat** (`0` = none),
  `+0x3c` = **depth EFormat** (`3` = D32FS8), `+0x40` = flags. `0x141d4c010` reads `desc+0x3c` as the depth
  EFormat (`iVar2 = *(int*)(desc+0x3c)`), and `0x1451f5920[3] = 0x14` (`D32_FLOAT_S8X24_UINT`). Therefore
  Reading A (`+0x34` = D24S8) is **wrong** — `+0x34` is the 2D kind; Reading B's conclusion (D32FS8) is
  right, but the field is `+0x3c`, not `+0x38`.
- The ordinary `CTexture12::CreateResource` path still uses `desc+0x14` (`0x141d67d10`), so the two
  descriptors are different; the **format** is resolved even though the slot-3 conversion is not needed
  to name it. **Viewer delivery 2026-11-29:** the shadow map is now the exact `D32_FLOAT_S8X24_UINT`, created typeless as `R32G8X24_TYPELESS` with the depth SRV at `R32_FLOAT_X8X24_TYPELESS`; the stencil plane carries the shipped `CutOutShadow` mark/clear. A `R32_FLOAT` view of that resource is illegal and removes the device (`d3d12:28`) - the frame depth has the same rule (`AerialPerspectivePass.cs`). Evidence: `docs/evidence/ANNO1800-CUTOUT-SHADOW-2026-11-29.md`.

**Call-chain refinement 2026-11-28.** `0x141ea0658 MOV RSI,[0x1462bc750]` is the texture manager;
`0x141ea0682 CALL [RAX+0xb0]` (`tm->vtable[22]`) returns a texture object; `0x141ea068f MOV RCX,[RAX]`,
`0x141ea0692 MOV R9,[RCX+0x18]`, then `0x141ea06a1 CALL R9` with `RDX = &desc` (`RBP+7`) and
`R8 = &out`. The RT descriptor is therefore consumed by the **texture object's vtable slot 3**, not by the
device. The slot-3 entries of the known texture vtables (`0x1451f2028` → `0x141dba730`, `0x1451f3300` →
`0x141d5a960`) are refcount/init methods and do not read `+0x34/+0x38/+0x3c`; the render-target texture
class vtable itself is still not identified. That is the remaining lead for the format.

The conversion is an indirect virtual on a derived device class (`141ea06a1: CALL R9`; base vtable slot 3 is the
pure-call thunk `0x1451ec688[3] = FUN_1443d7da0`). Also from RD3D: `shadowMapDepth` is the `RTT_SHADOW` predefined
target (index 4, name table `0x1451e4d58`); its `DefineRenderPassIO` `a5 = 4` for passes 5/6/7 and `0x15` for pass 4
is a resource-class enum, not a format; `RD3D-TARGETS.md` §4.3: 29 `RTT_*` formats come from effect data (4 functions
reference the RTT table, 4 the format table, never together). The `0x1451e4d58` "name table" is an **inline
NUL-padded char array**, not a `char*` table: `RTT_SHADOW` at `0x1451e4d58`, `RTT_OVERDRAW` at `+0x10`,
`RTT_SSR` at `+0x18`, `RTT_POST_INTERMEDIATE` at `+0x20`, `RTT_DEFAULT_DEPTH_COPY` at `+0x40`. SDSM side targets: `ShadowSDSMTempBuffer` format words
`0/0xf`, `ShadowInfo0/1` `_DAT_14550e550 = {0,0}` (`0x14550e550`), `RT_DEPTH_AFTER_TRANSPARENT` `0x11`,
`RT_SHADOW_DEBUG` `6`. Viewer: `D32_FLOAT_S8X24_UINT` (stencil plane, 2026-11-29).

### 7.4 Caster passes 4–7 — CONFIRMED

Each of the 4 partition passes draws 7 categories **Terrain, CutOut, Cloth, Physics, Ghost, Model, Props**
(`renderer.c:37064-37077`, seven `FUN_141c3d9f0` calls each; 28 registrations, `RD3D-RENDER-MAP` §8). **Water and
particles do not cast.** `CRenderEngine::BeginShadowFrame` `141c41f80` pushes 4 GPU timing indices, then for each
cascade context (`engine+0x330 + i*8`, 0x168 B, ctor `0x141dad220`) calls `engine->vtbl[0x10](ctx, cascade[i])` and
runs its ready passes (`141c423d0`); the contexts are pass-renderers with vtables `(4+i, 0x14)`.
Write state: `prop_terrain.fx:774-778` `renderstateblock sbPropShadow { ColorWriteEnable = 0x0; }`,
`prop_terrain.fx:799-811` `technique PropShadow { RenderTarget = RTT_SHADOW; … }`; cull mode not overridden.
`psPropShadow` (`prop_terrain.fx:721-745`) only discards: clip test (`:723-731`) + `DitheredClip(pixelPos, alpha, true)`
(`:736-744`); no filtering on write. `cbShadowPartition` defines: `BLUR_RADIUS`, `CHUNK_SIZE`,
`LOCAL_UPDATE_MASK_NUM_CHUNK_CONSTANTS`.

### 7.5 Write-side partition assignment (GPU culler) — CONFIRMED (shipped source)

`prop_culler.fx:161-257` per object and partition `i`: `minZ_VS = centerVS.z - extentsVS.z - TOLERANCE` (`:154`),
`maxZ_VS = … + TOLERANCE` (`:155`); `maxSplit = SplitDistance[i]`, × 1.1 if `i < cUsedShadowPartitions - 1`;
`culled1 = maxZ_VS < minSplit || minZ_VS > maxSplit` (`:178`); `culled2` = light-space bounding sphere outside
(-1,1)×(-1,1)×(0,1) (`:214-217`); emit with `constant3.x |= i` (`:228-252`, `:241-243`); `minSplit = SplitDistance[i]`
(`:256`). `TOLERANCE = heightWS * lerp(0.5, 1.5, 1 - abs(cCamDirection.y)) / cLgtDirectionInv.y` (`:152`). An object
straddling a split is emitted once per partition.

### 7.6 Draw-side scissor and atlas remap (`functions_prop.fxh:40-73`)

`uint partitionIdx = asuint(data3.x) & 0x3;` (`:42`) → `vsObj2ShadowNormalOffsetBiasEx(..., currentCascade)`;
clip pos → `[0,1]` (y flipped) → `clipDistance = (x, y, 1-x, 1-y)` (`:55-72`) → `clipPos * divisionSize + divisionOffset`
→ back to clip space. Pixel shader discards on any `ClipDistance <= 0` (`prop_terrain.fx:723-731`). `141dad640`'s
viewport switch is the CPU equivalent; both produce the same image. At one partition all of this is the identity.

## 8. Sampling (`SampleShadowmap`, `functions_shadow.fxh:36-123`) — CONFIRMED (shipped source)

`HARDWARESHADOW_ENABLED`, `SOFTSHADOWS_ENABLED` defined at lines 5-6.

```hlsl
53: float weight = 1.0 / sampleCount;
56: float4 hwTexCoord = float4(shadowTexCoord.x, shadowTexCoord.y, distanceToLight, 0.0);
58: float shadow = SAMPLETEXTURE2D_CMP(cShadowMap, cLinearClampCmpSampler, hwTexCoord);
62: for (uint i = 0; i < sampleCount - 1; i++) {
64:     float2 offset = cShadowSampleOffsets[i].xy * filterRadius;
79:     shadow += SAMPLETEXTURE2D_CMP(...); }
82: shadow *= weight;
```

- Sampler `constants.fxh:362` `DEFINESAMPLER(cLinearClampCmpSampler, LINEAR, CLAMP, LESS_EQUAL, s11);` — each tap is
  a 2×2 hardware PCF (6 taps = up to 24 comparisons).
- Kernel `BRDF_SHADOW_SAMPLES 6`, `BRDF_SHADOW_RADIUS 1.5` (`defines.fxh:41-47`), passed at
  `functions_lighting_base.fxh:986` `psShadow2Obj(BRDF_SHADOW_RADIUS, BRDF_SHADOW_SAMPLES, …)`. The 16-row array is a
  maximum; 5 rows read. Overrides ≤ 12: `particle.fx:905` (5,12), `water_*.fx` (8,10 / 3,5), `undiscovered.fx:129`
  (16,4). Offsets are pre-divided by 2048 (§9.6), so the radius is 1.5 texels of the full map.
- `useSampleAngle` (`functions_shadow.fxh:71-75`), angle from `RandomFromPos(positionWS)`
  (`functions_lighting_base.fxh:963`): line 73 writes `offset.x`, line 74 reads the overwritten value → a **shear**,
  not a rotation (shipped bug).
- Depth bias (`functions_shadow.fxh:303-316`): `depthLS = dot(DepthTransform, positionWS)`;
  `avgLength = (MaxLS.x - MinLS.x + MaxLS.y - MinLS.y) * 0.5`; `zBias = 0.0004 * AbsPow(avgLength, 1.0/3.0)` (`:312`);
  `distanceToLight = LinearStep(DepthRange.x, DepthRange.y, depthLS) - zBias`.
- Normal-offset bias, **writer side** (`vsObj2ShadowNormalOffsetBias*`, `functions_shadow.fxh:450-462`):
  `slopeScale = pow(saturate(1 - dot(normalWS, -cLgtDirection.xyz)), 3) * 7.5` (`:452`, GDC 2011);
  `positionWS.xyz += cLgtDirection.xyz * slopeScale * normalOffsetScale`.
- Cloud shadows: `return min(shadow, cloudShadow);` (`GetShadow`, `functions_shadow.fxh:196-220`, `:219`).
- `dot(cVecShadowVPDN, positionWS)` = raw distance to light (`functions_shadow.fxh:382,402,422`).
- `SF_VARIANCE` → 2-moment VSM (`psObj2Shadow`, `functions_shadow.fxh:475-490`); `shadow.fx` does not define it.
- **Shipped bug**: in-range test `functions_shadow.fxh:297` is `x >= 0 || x <= 1 || y >= 0 || y <= 1` (always true);
  out-of-map samples are not rejected and `CLAMP` smears the border texel.

## 9. Constants

### 9.1 `cbShadow` — `register(b3)`, 0x194 B (`constants_shadow.fxh:16-31`) — CONFIRMED (header + stores)

| off | type | name | meaning / writer |
|---:|---|---|---|
| `0x000` | uint | `cUsedShadowPartitions` | writer not located |
| `0x004` | float | `cPadding__` | — |
| `0x008` | float2 | `cShadowMapSize` | 2048×2048; writer not located |
| `0x010` | float4 | `cVecShadowVPDP` | light depth plane, positive [0,1]; writer not located |
| `0x020` | float4 | `cVecShadowVPDN` | same, OpenGL-style; writer not located |
| `0x030` | float4[16] | `cShadowSampleOffsets` | `141ea0830`, object `+0x78 + i*0x10`, `{x/2048, y/2048, 0, 0}` |
| `0x130` | float4[4] | `cShadowPartitionDivision` | `(xMin, yMin, width, height)`; zeroed by `141ea0830` |
| `0x170` | float4 | `cCloudShadows` | `(scale, speed, density, intensity)` from `dbg+0x878..0x884`; default `{0,0,1e-4,0}` (`0x14550e590`) = off |
| `0x180` | float4 | `cCloudShadowsDeltas` | `xy=delta1, zw=delta2`, animated (§9.5) |
| `0x190` | float | `cInvertCloudShadows` | 1.0 / 0.0 from `dbg+0x874` |

`Update` uploads: `cb = +0x20; if (cb->+0xe9 & 1) { Map(cb, this+0x48, 0x194); memcpy(*(cb->+0x38 result), this+0x48, 0x194); Unmap(); Bind(); }`
(3 × 16 qwords + 2 qwords + 1 dword). Store evidence for row 11: `MULSS XMM0,dword ptr [0x14550e170]` →
`MOVSS [RBX+0x128],XMM0`; `MULSS XMM1,[0x14550e14c]` → `MOVSS [RBX+0x12c],XMM1`.

### 9.2 `cbShadowPartition` — `register(b7)` (`constants_shadow.fxh:36-41`)

`0x00` `float4x4 cMtxShadowVP` (from the vector entry, `141dad640`) · `0x40` `float2 cShadowPartitionRecSize` ·
`0x48` `uint cCurrentCascade`.

### 9.3 `cbShadowSDSM` — 0x54 B at `this+0x58` (`141dc1350`)

`0x00` `float4 cDepthViewport` (`xy` = 0, `z/w` = depth width/height after render scale) · `0x10` `float4x4
cMtxLightView` (`141fb18e0`) · `0x50` `float cLastFrameBlend` (`this+0xa8`; 0 disables):

```c
if (shadowmgr->+0x570 == vector count) {
    entry = camera->+0x48 + *(uint*)(DAT_1462bc5e0 + 0x74) * 13;            // 13 floats per view (pfVar23)
    dist = |cameraPos - entry[0..2]|;
    a = clamp((dist - 2.0f) * -0.5f, 0, 1);          // 2.0 = 0x14550da48 (0x40000000), -0.5 = 0x14550e138
    b = clamp((clamp(dot(entry[10..12], cameraForward), 0, 1) - 0.8f) / 0.2f, 0, 1);   // 0x14550d7c8, 0x14550d600
    cLastFrameBlend = a * b * 0.9f;                  // 0x14550d7fc;  clamp max 1.0 = 0x14550d868
} else 0;
```

Fades the temporal blend out on camera jumps/turns (`shadow.fx:234`).

### 9.4 `ShadowInformation` (`StructuredBuffer` `t1`, `functions_shadow.fxh:32`) and `ShadowZBounds`

Field order (`constants_shadow.fxh:45-54`): `ShadowMatrix` float4x4 · `DepthTransform` float4 (light-view z row) ·
`MinLS` float3 · `MaxLS` float3 · `DepthRange` float2 · `SplitDistance` float (view-space z where the partition ends) ·
`Padding` float3. Byte offsets: OPEN (§C row 15).
`struct ShadowZBounds { uint MinZVS, MaxZVS; uint2 Padding; int MinX[4], MaxX[4], MinY[4], MaxY[4], MinZ[4], MaxZ[4]; }`
(`shadow.fx:22-35`, `RWStructuredBuffer cZBoundsOut`).

### 9.5 Cloud-shadow animation (`141e9e3a0`)

```c
s = (dt_ms / 1000.0) * dbg[0x87c] * DAT_1462bc7c8[0x28];          // 1000.0 = 0x14550df10
+0x650 += …*0.018|0.02;  +0x654 += …*0.015;  +0x658 += …*0.005;  +0x65c += …*0.018|0.02;   // see §C row 13
each = frac(each) (FUN_144c0af48 = floorf, o - floor(o));  +0x1c8..+0x1d4 = same  → cbShadow 0x180
```

Scale constants `0x14550d4e8` / `0x14550d4c4` / `0x14550d494` (0.018 / 0.015 / 0.005 in RD3D).

### 9.6 Poisson offsets (`0x14550e0f8..0x14550e190`, via `141ea0830`) — CONFIRMED (two rows by instruction)

| i | x | y | | i | x | y |
|---:|---:|---:|---|---:|---:|---:|
| 0 | -0.326212 | -0.405810 | | 8 | 0.507431 | 0.064425 |
| 1 | -0.840144 | -0.073580 | | 9 | 0.896420 | 0.412458 |
| 2 | -0.695914 | 0.457137 | | 10 | -0.321940 | -0.932615 |
| 3 | -0.203345 | 0.620716 | | 11 | -0.791559 | -0.597710 |
| 4 | 0.962340 | -0.194983 | | 12 | -0.591559 | -0.397710 |
| 5 | 0.473434 | -0.480026 | | 13 | -0.753430 | 0.597710 |
| 6 | 0.519456 | 0.767022 | | 14 | 0.151559 | 0.297710 |
| 7 | 0.185461 | -0.893124 | | 15 | -0.297710 | -0.297710 |

Provenance (x, y), all `0x14550xxxx`: `(e0f8,e118) (e17c,e0a0) (e158,d6d4) (e0d0,d758) (d830,e0c8) (d6ec,e130)
(d71c,d7b0) (d5f4,e188) (d714,d550) (d7f8,d69c) (e0f4,e190) (e170,e14c) (e148,e110) (e164,d748) (d5d0,d628) (d840,e0e8)`.
Max radius 0.9919; min pairwise distance **0.112** (rows 0 and 15) against ≈0.27 for 16 uniform points: not a textbook
Poisson set. Default kernel uses rows 0..4.

### 9.7 Defines and literals

| name | value | source |
|---|---:|---|
| `SHADOW_MAP_CASCADE_COUNT` | 4 | `functions_shadow.fxh:9`; `shadow.fx` define default 4 in `141da1ba0` |
| `MAX_SHADOW_DISTANCE_WS` | 500.0 | `functions_shadow.fxh:12` |
| `SHADOW_CASCADE_OVERLAP_FACTOR` | 1.1 | `functions_shadow.fxh:23` (`SHADER_QUALITY >= 1`) |
| `Z_REDUCTION_THREADGROUP_DIM` / `_SIZE` / `Z_REDUCTION_TILE_SIZE` | 16 / 256 / 128 | `0x1451fd490` (`0x10`, verified) / `0x1451fd488` (`0x100`) / `0x1451fd48c` (`0x80`) |
| `SDSM_LIGHTSPACE_ARRAY_SIZE` | 1024 | `0x1451fd484` (`0x400`) |
| `NUM_GRID_HIGHLIGHT_CONSTANTS` | 5 | literal in `141da1ba0` |
| min view z / 3-split tweak / AABB z pad | 5.0 / 0.6667 / 10.0 | `shadow.fx:219` / `:230` / `:433` |
| shadow near / far | 1.0 / 800.0 | `shadow.fx:449-450` |
| depth bias / normal-offset max | `0.0004 * cbrt(avgLength)` / 7.5 | `functions_shadow.fxh:312` / `:452` |
| map size / partition cap / count quantiser | 2048² / 4 / 0.2 | `141e9da70` |
| pitch divisor / exponent | 1.3 / 2.0 | `0x14550d8c8` / `0x14550da48` |
| sun test | 0.45 | `0x14550d6c8` |
| 3-partition clamp | 0.25 / 0.75 | `0x14550d614` / `0x14550d7ac` |
| shadow-volume far extension | 192.0 | `0x14550de38` |
| identity seed | 4×4 | `0x145e64e90` (dumped) |

### 9.8 AO fields are not shadow constants

`cSunAO`, `cAOIntensity`, `cSOIntensity`, `cDepthBiasFactor` (`constants.fxh:99-105`, the last under "First Person
Mode Tweaks") are the SSAO controls applied after the shadow term → [`ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md`](ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md).
A viewer without SSAO must not invent values for them.

## 10. Viewer port (plan, 2026-11-07 — state of `Dx12Viewer.cs` at that date)

`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs` then: one forward pass, 44 root constants at `b0` (`Camera`), one SRV
table `t0..t2`, one static sampler, `D32_Float` depth, `shade = ambientShare + diffuseShare * max(N.L, 0)` (`PSMain`
line 98-101, `PropPS` 183-185), no shadow term. The current viewer state is tracked in the gap ledger (§Z).

1. **Target**: one `D32_Float` 2048×2048, 1 mip, 1 slice, no MSAA, `D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL`, DSV
   `D32_Float`, SRV `D3D12_SRV_DIMENSION_TEXTURE2D` (`R32_Float` view); clear to 1.0 once per frame before casters;
   no stencil plane. Format printed as `RenderOmission` (§7.3).
2. **Sampler**: `COMPARISON_MIN_MAG_MIP_LINEAR`, `CLAMP`, `LESS_EQUAL` (`ComparisonFunc.LessEqual`,
   `Filter.ComparisonMinMagMipLinear`, `TextureAddressMode.Clamp`).
3. **Light view** §6.1 with `eye = 0`, `up = (1,0,0)` iff `fwd.x == 0 && fwd.z == 0`; `_lightDirection` = negated
   `<LightDirection>`. Sign vs the XML is OPEN: empty or inverted map → negate.
4. **Projection**: off-centre ortho §5.4 fitted to resident terrain chunk (`_resident`) + prop bounds in light space;
   fold with §4.6 `S`.
5. **Caster pass**: DSV only (`RenderTargetFormats = []`, `DepthStencilFormat = D32_Float`), viewport 2048², terrain +
   props (no water/particles), existing rasterizer state, `clip(alpha - 0.5)` instead of `DitheredClip`.
6. **Receiver**: `posLS = mul(float4(worldPos,1), cMtxShadowVP)`, `uv = ndc.xy * float2(0.5,-0.5) + 0.5`, real inside
   test, 6 taps `uv + kPoisson[i] * 1.5 / 2048.0`, `/6`; multiply the **diffuse** term only
   (`shade = ambientShare + diffuseShare * ndl * shadow`). `PSMain` has `input.world` (line 65/75); `PropPS`'s
   `PropOutput` needs a `world` field (matrix constant at line 139).
7. **Constants**: second root parameter `RootConstants(0, 0, 28)` at `b1`:
   `cMtxShadowVP[16] | cShadowMapSize[2] | cDepthRange[2] | MinLS.xy[2] | MaxLS.xy[2] | cShadowPartitionDivision[4]`;
   `kPoisson` as `static const` (the engine fills it from `.rdata` too).
8. **Bias**: `zBias_viewer = 0.0004 * pow(avgLength, 1.0/3.0) * (DepthRange.y - DepthRange.x) / 799.0` (viewer writes
   raw ortho depth). Not re-tuned; a different value is a viewer constant with a `RenderOmission`.

Deliberate deviations (each a `RenderOmission`): `cUsedShadowPartitions = 1`, division `{0,1,0,1}`, `SplitDistance`
= +inf or 500 (the engine's own 1-partition configuration); `D32_FLOAT`; CPU AABB instead of depth-buffer AABB
(identical for terrain-only views, softer with sky); no `DepthRange` renormalisation; no temporal blend, dithered
overlap, cloud shadows or SSAO; `clip(alpha-0.5)`; no normal-offset bias in v1 (it prevents peter-panning, not acne).
Check: whole-population gates (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`) plus a shadow on/off pair on
`colony03_a01_01` (acne → bias/`zOffset`, peter-panning → normal offset too large).

## 11. Pipeline order

```
BeginShadowFrame                  141c41f80   4 cascade scopes (engine+0x330)
CShadowManager::Update            141e9e3a0   count (+0x204), vector, cbShadow 0x194 B
  ├─ 141eaccd0  sun test           4 → 3 or 2
  ├─ 141ea0830  builder dispatch   → 141ea0cd0 / 141ea1380 / 141ea5510 / 141ea2570, Poisson rows, zeroed divisions
  ├─ 141e9f5f0  cull planes        +0x660, mask +0x740
  └─ cloud deltas                  → cbShadow 0x180
Renderer<0x18>::Reset             141da2280   swap ShadowInfo0 / ShadowInfo1
pass 0x0d  SDSM analysis          141dc1350   5 dispatches, only when +0x204 == 4
passes 4..7  partitions           141dad640   rect → viewport, cMtxShadowVP, 7 sub-passes; slot 12 141e9e900 binds ShadowInfo
pass 0x01  Copy Depth             141dc1d30   16×16 groups
```

Registration order: pass `0x0d` is registered after passes 4..7 (`renderer.c:37056` vs `37064-37077`) — the matrices
may be one frame old, consistent with `cShadowInfoLastFrame` (INFERRED; execution order not verified).

## W. Water half of `RD3D-SHADOW-WATER.md` (brief; primary: [`water/ANNO1800-WATER.md`](ANNO1800-13-WATER.md))

Carried here only so the source can retire; facts are CONFIRMED (decompile, `ghproj_shadowwater`) unless marked.

- **Globals**: `DAT_1462bc658` renderer `0x08` water (0xe8 B, vtable `0x1451fb800`; factory `+0x40 = 5.0f`, `+0x44 = -1.0f`);
  `DAT_1462bc748` water manager (vtable `0x1452067c8`, ctor `141ec2320`, ≥0x4680 B; FFT object `+0x4680`, cascade
  vector `+0x4658` stride `0x24`, ping-pong `+0x194`); `DAT_1462bc7b0` inland-water manager (chunk vectors
  `+0x30/+0x48/+0x60`, `+0xe0` extra shoreline chunk); `DAT_1462bc650` (`+0x30` = inland scene); weather `DAT_1462bc740`.
- **Renderer `0x08`**: `141daa200` dtor, `141daa1e0` IsEnabled = bit 4, `141daa270` Init (`constants_water.fxh` → `+0x30`,
  `water_effects.fx` → `+0x38`, `PARTICLE_MAP_SIZE = 96.0` `DAT_14550dde0`, `RECIPROCAL_PARTICLE_MAP_SIZE` `DAT_14550d4c0`),
  `141daa450` Shutdown, `141daa570` IsReady (`+0x28,+0x30,+0x48,+0x90`), `141daa5b0` clock `+0x40 += (dt_ms/1000) * 0.1`
  (`0x14550d580`), `141daa600` → `141daa620` loads `water_ocean.fx` → `+0x28`, `141daab60` CreateChild 0x1f0 B vtable
  `0x1451f5368`. Child: `+0x10` stage A, `+0x60` spectrum SRV (`sim+0x20218`), `+0x70` per-cascade target, `+0x78`
  phys-wave effect, `+0x128/+0x150` FFT flags, `+0x178/+0x180` `cbParticleWaveConstants` (`+0x1c0` data),
  `+0x188..0x1b8` effects SRVs, `+0x1d0..0x1dc` = `{96.0, 96.0, 2304.0, 1/96}` (`0x14550f130`), `+0x1e0/+0x1e4` depth
  size, `+0x1e8` debug latch.
- **`water_ocean.fx` defines** (`141daa620`): `CS_BLOCK_SIZE_X/Y` 16, `COHERENCY_GRANULARITY` 128, `FFT_MAP_SIZE` 512.0
  (`DAT_14550ded0`), `FFT_MAP_SIZE_DIV` 256.0 (`DAT_14550de70`), `ACTUAL_DIM` 512 (`DAT_1451fc260`), `IN_WIDTH` 516
  (`DAT_1451fb7d4`), `OUT_WIDTH`/`OUT_HEIGHT` 512 (`DAT_1451fb7d0`/`DAT_1451fb7cc`), `ADDRESS_OFFSET_DX` 262144
  (`DAT_1451fb7c8`), `ADDRESS_OFFSET_DY` 524288 (`DAT_1451fb8a0`), `PATCH_BLEND_BEGIN` 35.0 (`DAT_14550dd64`),
  `PATCH_BLEND_END` 320.0 (`DAT_14550de88`), `FFT_WRAPUP_THREAD_GROUPS` 32, `FFT_GRADIENTS_THREAD_GROUPS` 16,
  `PHYSICAL_WAVES_ENABLED` iff `DAT_1462bc5e8+0xf5`. FFT map 512×512.
- **Passes**: `141d1a1b0` pass `0x12` Water FFT simulation (technique `0x0b`, `Dispatch(16,16,1)`, then
  `141d185b0(sim,1)` / `(sim,0)` = techniques 2/3 butterflies ping-ponging `sim+0x1a0` ↔ `sim+0x1a8`, `Dispatch(32,32,1)`);
  `141d18260` ocean-FFT cb (0x18 B: `sim[0x00]`, `sim[0x13]*1.0e-8f` `DAT_14550d410`, `sim[0x14..0x16]`, `sim[0x17]*10`),
  techniques 7/8 (32×32), indirect draw `FUN_141d14860` from wave maps `+0x8080/+0x8082/+0x8084/+0x8086`;
  `141d1a460` pass `0x10` Ocean rendering (gate `FUN_141d894b0(DAT_1462bc6e8) != 4`; `141d1aa10` per cascade, 2 layers,
  `FUN_141ec76d0` lazily computes entries, `FUN_141fb2000` 4×4, draw `ctx->vtbl[0xa8]`; debug ocean via
  `ctx->vtbl[0x150]` indirect instanced, GPU markers `FUN_141d9ef70(DAT_1462bc690, …)`, flush `FUN_141c8b680`);
  `141d1ba30` pass `0x03` Render Water Effects (gate `DAT_1462bc5e8+0xf4`; `141d1b850` binds `shadowMapDepth` to slots
  2/1, depth copy, ping-pong `watermgr+0x1e8`/`+0x1f8`; `141d70fd0` uploads 0x28 B; `141d1ce40(cb,1..3)`; `141d1cbe0`
  technique 7 ×3, `ctx->vtbl[0x98](ctx, 4)`); `141ec5540` pass `0x12` Physical waves (grid `DAT_1462bc5e8+0xf8`,
  `Dispatch((g+7)>>3, …)`, reads `shadowMapDepth` at SRV slot 1 — waves are shadowed; ping-pong `this+0x194`).
- **Renderer `0x09` inland** (vtable `0x1451fc978`, 0x38 B): `141d8cd30` dtor, `141d8cd10` IsEnabled = bit 5,
  `141d8cda0` Init (`constants_inland_water.fxh` → `+0x28`, `141d8d020` → `+0x30`), `141d8ce30`, `141d8cea0` (stage C),
  `141d8cee0`, `141d8cf00` CreateChild vtable `0x145208be0`, `141e42230` child dtor; `141e42270` pass `0x03` Render Inland
  Waters (chunks 0,1,2 with techniques `{0,1,2}` = `DAT_145208c10` / `0x145208c10`, then `FUN_141e42910(this, 1, 3)` if
  `+0xe0`; corrects `RD3D-RENDERERS.md` `{1,2,3}`); `141e42360` pass `0x0a` Inland Water SSR (technique 4; chunk 1 → 5);
  `141e42910(this, chunk, technique)` binds `watermgr+0xa8/+0xb0/+0xb8/+0xc0`, per-node 0x38-B constants
  `this+0x48..0x7c` (mesh `+0x30/+0x34/+0x38`, size from `mesh+0xac`, `node+0x14` RGB / 255.0 `DAT_14550de68`,
  `node+0x18/+0x1c/+0x68`), draws `node+0x58`, `node+0x60`.
- **Targets/buffers** (`DefineAllRenderPassIO`): `fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz`,
  `fftLargeWaveDisplCompute`, `fftLargeWaveDisplRead`, `fftGradients0/1`, `physWavesCur/Next/Norm`,
  `waveHeights0/1/Staging`, `waterReflect`, `tmpWaterReflect`, `skyCubeMap`, `ssrMain`, `ssrBlur0`, `ssrCopy`,
  `ssrBlurLastFrame`, `ssrBlurCurFrame`, `defaultColorCopy`, `defaultDepthCopy`, `particlePerConfig*`, `prevSpray`,
  `curSpray`; `cbWater`, `cbOceanFFT`, `cbWaterReflection`, `cbCamera`, `cbParticleWaveConstants`, `cOceanFFTSrc`,
  `cWaveHeightsFFT`, `cFFTLargeWavesStaging`, `cPhysicalWavesMap0/1`, `cPhysWavesRT0/1`, `cSmallWaveDisplacementMapXZ/Y`,
  `cLargeWaveDisplacementMap`, `cSmallWaveGradientMap`, `cLargeWaveGradientMap`.
- **Ambient → struct** `141c70b20` (reader `141c72030` for `<Info>`: `Position` `+0xfa8`, `RadiusInner` `+0xfb0`,
  `RadiusOuter` `+0xfb4`; `FUN_14008c250(doc, name, 0)` child, `FUN_140090960` float, `FUN_1400903e0` int,
  `FUN_141c240f0` float3): `GlobalName` `+0x000`, `TimeEnabled` `+0x088`, `RainTintEnabled` `+0x089`,
  `AmbientVariance` `+0x0a0`, `DiffuseVariance` `+0x0c0`, `DiffuseCubePath0/1/2` `+0x0d0/+0x1d0/+0x2d0`,
  `SpecularCubePath0/1/2` `+0x3d0/+0x4d0/+0x5d0`, `EnvironmentRotation` `+0x6d0`, `LightDirection` `+0x6f8` (copied to
  `+0x6d4`, `+0x6e0`, `+0x6ec`), `CamYRotOffset`/`CamYRotOffset2` `+0x704/+0x708`, `SunAO`/`AOIntensity`/
  `SpecOcclusionIntensity` `+0x70c/+0x710/+0x714`, `LeafTint`/`TrunkTint`/`GrassTint` `+0x718/+0x728/+0x738`,
  `Atmosphere` `+0x748`, `<Water>`: `WindStrength` `+0xb2c`, `WaveAmplitude` `+0xb30`, `WaveChoppiness` `+0xb34`,
  `WaveSize` `+0xb38`, `WindDamping` `+0xb3c`, `WaveSeed` `+0xb40` (int), `ViewDepth` `+0xb44`, `LightDepth` `+0xb48`,
  `Absorption` `+0xb4c`, `CausticsIntensity` `+0xb50`, `WaterColorDeep` `+0xb54`, `WaterColorShallow` `+0xb60`;
  `PostBlur`/`Exposure` `+0xb6c/+0xb70`, `ToneMappingEnabled` `+0xb74`, `ToneMappingMaxLinear`/`ToneMappingWhite`
  `+0xb78/+0xb7c`, `BloomBias`/`BloomBrightness` `+0xb80/+0xb84`, `GlowBrightness`/`NightGlowBrightness` `+0xb88/+0xb8c`,
  `TempVignettePath`/`TempVignetteMode` `+0xb90/+0xc90`, `LUTTexturePath`/`LUTTexturePath1` `+0xc94/+0xd94`.
  Shipped values quoted "per the brief" for `moderate_01_*.xml` (`WaveAmplitude 0.25`, `WaveChoppiness 1.6`, `WaveSize 800`,
  `WindDamping 0.5`, `WaveSeed 13`, `ViewDepth 12`, `LightDepth 10`, `Absorption 3.5`, `CausticsIntensity 1.0`,
  `WaterColorDeep (0.054902, 0.160784, 0.270588)`, `WaterColorShallow (0.0, 0.77, 0.82)`) are **unverified** here —
  read the file; the water doc is primary.
- **Water NOT FOUND (at 2026-11-03)**: FFT cascade count/sizes (`141ec76d0` not decompiled); the copy
  `CAmbientSettings+0xb2c..+0xb6c` → `cbWater`/`cbOceanFFT`; texture-descriptor order for `device->vtbl[0xa8]`
  (`0x70/0x70`, `0x200/0x80`). Current state: water doc.

## C. Corrections

| # | older claim | newer claim | evidence that decided | dates |
|---:|---|---|---|---|
| 1 | `cbShadow+0x170` = 4 shadow-quality floats `{0,0,1e-4,0}` | `cCloudShadows`; that default = cloud shadows off | shipped `constants_shadow.fxh:16-31` + stores | 11-03 → 11-07 |
| 2 | `cbShadow+0x180` = light-space texel-snap offset; scales "texel-snap" | `cCloudShadowsDeltas`, cloud scroll rates; the half-texel snap is §4.6 | shipped header | 11-03 → 11-07 |
| 3 | `cbShadow+0x190` / `+0x1d8` = shadow enable | `cInvertCloudShadows` | shipped header | 11-03 → 11-07 |
| 4 | per-cascade rows at `cbShadow+0x78 + i*0x10`, `0x000..0x077` opaque | rows are `cShadowSampleOffsets` at cb `+0x30` (object `+0x78`) | header + `MOVSS [RBX+0x128]` | 11-03 → 11-07 |
| 5 | vector stride `0x30` (`+0x570 = …/0x30`, Model Shadow `/0x30`) | stride **`0x5c`** (23 floats) | `141dad3f0`, `141dad640` | 11-03 → 11-07 |
| 6 | `+0x220` = current cascade object, per-cascade depth targets | the single `RT_SHADOW_DEPTH` | `141ea05d0` `141ea0755: MOV [R14+0x220],RDI` | 11-03 → 11-07 |
| 7 | `cbShadowSDSM+0x50` = `sdsmBias`, distance offset **1.96f** | `cLastFrameBlend`; offset **2.0f** | `0x14550da48` holds `0x40000000` | 11-03 → 11-07 |
| 8 | `up = (1,0,0)` when `light.x == 0 && light.y == 0` (RD3D §2.2, ENGINE-SHADOWS §4.1); CPU-PARTITIONS §4.2 "up = (0,1,0)" | test is on **`dir.x` and `dir.z`** (`+0x18`, `+0x20`) | `renderer.c:288898`, `440959`, `442230` | 11-03/11-07 → 11-07 |
| 9 | map is `D32` (ENGINE-SHADOWS §0/§1) | **`D32_FLOAT_S8X24_UINT` (`RF_D32FS8`)**; depth EFormat at `+0x3c = 3` (§7.3) | `0x141d4c010` reads `desc+0x3c`; `0x1451f5920[3] = 0x14` | 11-07 → 11-28 |
| 10 | 16 taps, `1/16` each (ENGINE-SHADOWS §0, §8.1) | **6 taps**, radius 1.5, `weight = 1/6` | `defines.fxh:41-47`, `functions_shadow.fxh:53` | 11-07 |
| 11 | unclear whether `cShadowMap` or `RT_SHADOW_DEPTH` is sampled; `shadowmgr+0x20` = cbShadow wrapper | five names resolved by `141ea0120`; `cShadowDepthMap`/`cShadowStencil` unused | `renderer.c:439352-439456`, `constants_shadow.fxh:60-61` | 11-07 |
| 12 | min/max → offset/size conversion not located | read side uses `xy = offset`, `zw = size`; header correct, `.rdata` tables are min/max | `functions_prop.fxh:63-66`, `functions_shadow.fxh:300-301` | 11-07 |
| 13 | cloud scale constants 0.018 / 0.015 / 0.005 / 0.018 on `dbg+0x28/+0x2c/+0x2c/+0x30` (RD3D, addresses `0x14550d4e8/d4c4/d494`) | 0.02 / 0.015 / 0.005 / 0.02 on `DAT_1462bc7c8[0x30]/[0x2c]` (ENGINE-SHADOWS, no address) | **undecided** — the newer doc gives no constant address; read `0x14550d4e8` with `const` | 11-03 / 11-07 |
| 14 | default path builds an off-centre ortho with half-texel offset (ENGINE-SHADOWS §2.4, §4.3) | default path `141ea1380` → `141ea5ce0` builds a **trapezoidal** (TSM) projective matrix `141ea9640`; `141eaa100` is only the texture bias | CPU-PARTITIONS decompile lines | 11-07 → 11-11 |
| 15 | `ShadowInformation` = Matrix, DepthTransform, MinLS, MaxLS, DepthRange, SplitDistance, Padding (`constants_shadow.fxh:45-54`, offsets unknown) | 4 fields, `SplitDistance` at `+0x58`, stride `0x60` (`constants_shadow.fxh:45-52`) | **undecided** — the shader reads `MinLS`/`MaxLS` (`functions_shadow.fxh:311`), so the 4-field quote is likely abridged; re-read the shipped header | 11-07 / 11-11 |
| 16 | `141ea0830` "pre-mask pass, purpose not characterised" | builder dispatch + Poisson rows + zeroed divisions | decompile | 11-03 → 11-07 |
| 17 | split scheme only known through cbShadow | split rule is in shipped `shadow.fx` (§5.3) | shipped source | 11-03 → 11-07 |
| 18 | 9 matrices at `+0x238` assumed identity, not dumped | `0x145e64e90` dumped = 4×4 identity | dump | 11-03 → 11-07 |
| 19 | §2.2 RD3D: SDSM passes inferred (0 reset, 1 per-tile light depth, 2 reduce, 3 binning, 4 emit) | the shipped shader names p0–p4 (`csClearZReduction` … `csCalculateShadowMatrices`) | `shadow.fx` | 11-03 → 11-07 |
| 20 | only the 4→3/2 sun test reduces the count | `141e9ed40` can also force `+0x204 = 1` when the camera looks steeply down | CPU-PARTITIONS §3 | 11-11 |
| 21 | Copy Depth runs after SDSM (§11 order) | pass `0x0d` is registered after 4..7 | `renderer.c:37056` — registration, not execution | 11-07 |

## O. Open

1. **Writers of `cbShadow+0x000..0x030`** — not in `141e9da70`, `141e9e3a0`, `141ea0830`, `141ea05d0`.
2. **`SplitDistance` on the 2/3-partition CPU path** — **resolved 2026-11-28**: the 16/40/96/196 ladder is write-only
   (writer `141ea2570`; no reader), and the live split is the shipped shader formula `shadow.fx:225-230`
   (`minZ * pow(maxZ/minZ, (partition+1)/cUsedShadowPartitions)`, `0.6667` for partition 1 at 3, then
   last-frame lerp). No `ShadowInformation.SplitDistance` CPU writer was found; the shader writes
   `cShadowInformationUAV[].SplitDistance`.
3. **`141ea82a0`** (3-partition branch) — four partition records decoded (§4.1a: eight corners, P0–P3,
   the fourth feeds the §3.4 area ratio); the split formula is resolved in `shadow.fx:225-230`.
   `141ea2570` (5) is the dead fixed ladder; `141ea0cd0` (0) not read line by line.
4. **What sets `+0x1f0`** (assumed 1 on the default path).
5. **Constant addresses** for §4.3/§4.4 literals (`verify`/`const`).
6. **Pixel format** of `RT_SHADOW_DEPTH` — **resolved 2026-11-28**: `D32_FLOAT_S8X24_UINT` (`RF_D32FS8`,
   depth EFormat `+0x3c = 3`, `0x1451f5920[3] = 0x14`). The viewer's `D32_FLOAT` is a printed omission, not an
   unknown engine format.
7. **Light-direction sign** vs `<LightDirection>`: `target = eye + (light+0x18..+0x20)` proven
   (`renderer.c:288910-288912`). 2026-11-28: `<LightDirection>` → ambient `+0x6f8` → `+0x6d4` with **no
   negation** (`0x141c71280 MOVSD`); the ambient update normalizes `+0x71c` and copies it to light `+0x18`
   with **no negation** (`0x141e43a90`). The `+0x6d4 → +0x71c` link is INFERRED; the sign is the same as the
   XML, and `+0xbc` is the XOR-negated inverse.
8. **Reader of `+0x4a8..+0x544`** (§3.6).
9. **SDSM lag** (§11), **`ShadowInfo0/1` / `ShadowSDSMTempBuffer` formats**, **per-pass UAV slots** of the 5 dispatches
   (only clears `5, 5, 0x15, 0x14, 0x15` and SRV slots `3, 3, 3, 1, 0` are in code).
10. **`RTT_SHADOW` (`DAT_1462bc780+0x48`) vs `RT_SHADOW_DEPTH` (`+0x220`)** — which one the receivers bind as
    `cShadowMap`; `+0x220` is the one written.
11. **`ShadowInformation` byte layout** and the cloud scale constants (§C rows 13, 15).

## N. Not carried

| token(s) | reason |
|---|---|
| `RD3D-SHADOW-WATER-DECOMPILED.txt` raw blocks | tooling output, linked by name in the header |
| scratch dumps `shadow_builders.c`, `shadow_helpers.c`, `shadow_frustum.c` | session scratchpad, no longer exists |

## Z. Proposed ledger rows

| item | state | evidence | owner |
|---|---|---|---|
| shadow map exists in the viewer (1 partition, 2048², comparison sampler, 6 taps) | check viewer | plan §10 | VW |
| default-path TSM builder `141ea1380` ported (2–3 partitions) | missing | §4 | VW |
| `141ea82a0` 3-partition builder decoded | **HAVE** (records §4.1a; split formula in `shadow.fx:225-230`) | §O 3 | DS |
| `SplitDistance` writer on the CPU path | **DEAD** (16/40/96/196 ladder); live formula `shadow.fx:225-230` **HAVE** | §O 2 | DS |
| `RT_SHADOW_DEPTH` pixel format | **HAVE** — `D32_FLOAT_S8X24_UINT` (`RF_D32FS8`, `+0x3c = 3`) | §7.3 | DS |
| cloud shadows (`cCloudShadows`, deltas, invert) from the ambient document | missing | §9.1, §9.5 | VW |
| light-direction sign | missing | §O 7 | DS |

## N2. Secondary cites (source line numbers, field spellings and sub-offsets already stated in prose above; kept so the sources can retire)

| source | cites |
|---|---|
| `ENGINE-SHADOW-CPU-PARTITIONS.md` | `-0.18` · `((q2-apex)+(q3-apex))/2` · `q[0..3]` |
| `ENGINE-SHADOW-PASS.md` | `0x141f09c00` · `bob_sreenshots_front.xml:22-47` · `constants_shadow.fxh:27` · `defines.fxh:46` · `functions_prop.fxh:42` · `functions_prop.fxh:55-72` · `functions_shadow.fxh:219` · `functions_shadow.fxh:309-316` · `functions_shadow.fxh:53-80` · `prop_culler.fx:152` · `prop_culler.fx:241-243` · `prop_terrain.fx:736-744` · `renderer.c:288908-288909` · `renderer.c:288908-288915` · `renderer.c:37068-37074` · `renderer.c:439404` · `renderer.c:439430` · `288908` · `288909` · `37068` · `37074` · `440989` · `440990` · `440991` · `440992` · `440993` · `440994` · `+0x18/+0x1c/+0x20` · `+0x20/+0x24` · `141ea0604/615` · `141ea060e/615` · `d3d12_resource_desc` · `data/config/engine/ambientsettings/local/bob_sreenshots_front.xml:22-47` · `docs/anno1800/engine/engine-shadows.md` · `dxgi_format_d24_unorm_s8_uint` · `dxgi_format_d32_float_s8x24_uint` · `fun_141f09c00` · `rbp-0x69` · `samplecount-1` · `shadowmgr+0x1e1` · `shadowmgr+0x1e4/+0x1e8` · `shadowmgr+0x4a8` · `shadowmgr+0x4a8..+0x544` · `texture2d<uint>` |
| `ENGINE-SHADOWS.md` | `functions_shadow.fxh:21` · `functions_shadow.fxh:452` · `functions_shadow.fxh:58` · `shadow.fx:226` · `+0x128/+0x12c` · `0x030..0x130` · `0x130..0x170` · `0x170..0x190` · `computesampledistributedmatrices` · `cshadowsampleoffsets[16]` · `data/shaders/include/constants_shadow.fxh` · `depthstencilstate` · `fun_14004f460(v,"rt_shadow_depth",0xf)` · `functions_shadow.fxh:23,12` · `param_1+0xa8` · `register(b0)` · `z_reduction_threadgroup_size` |
| `RD3D-SHADOW-WATER.md` | `0x141d70fd0` · `0x141e9e9c0` · `0x14550e118` · `0x14550e17c` · `(*(watermgr+0x4670))->vtbl[0x50]()` · `+0x18..0x58` · `+0x19c` · `+0x1a0/+0x1a8` · `+0x1b0/+0x1b8` · `+0x28..0x40` · `+0x48..+0x0bf` · `-192.0f` · `0,0,1e-4,0` · `0x0/0xf` · `0x1451fb7c8/cc/d0/d4` · `0x1451fb8a0` · `0x1451fc260` · `0x14550d494/0x14550d4c4/0x14550d4e8` · `0x14550d4c0` · `0x14550dd64` · `0x14550de54` · `0x14550de70` · `0x14550de88` · `0x14550df00` · `0x170..0x17c` · `0x180..0x18c` · `0x20,0x20,1` · `1.0f/(float)count(+0x1e4/+0x1e8)` · `141d8d020(this)` · `cambientsettings+0xb2c..0xb6c` · `cdevice3d12` · `ceffectfile::beginpass` · `cs_block_size_y` · `fftgradients1` · `fun_141e9e9c0` · `renderer+0x1c0` · `renderer<0x18>::createchild` · `renderer<0x18>::init` · `renderer<0x18>::isenabled` · `renderer<0x18>::isready` · `renderer<0x18>::shutdown` · `shadowmgr+0x238` · `sim+0x180` · `sim+0x19c` · `sim[0x14..0x17]` · `this+0x188/+0x190/+0x198` · `this+0x1a0` · `this+0x1a8` · `this+0x98` · `this+0xb0` · `vtable*` · `watermgr+0x1f8` · `watermgr+0xa8..0xc0` · `z_reduction_*` · `z_reduction_threadgroup_size` |
