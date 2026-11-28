# RD3D shadow (SDSM) + water renderers — `Anno1800.exe`

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (image base `0x140000000`), Ghidra 12.2, `-readOnly -noanalysis`,
project `ghproj_shadowwater`. Raw bodies: **`RD3D-SHADOW-WATER-DECOMPILED.txt`** (58 blocks).

Scope: renderer `0x18` (SDSM), the 4 shadow partitions (passes 4–7), renderer `0x08` (water),
renderer `0x09` (inland water), and the ambient-water → GPU path. `CRenderEngine` slot dispatch,
`CDevice3D12` core, terrain, textures and the pass-state binder were only read at call sites.

Names: no usable MSVC RTTI. Every name below is either (a) a logged literal, (b) a vtable slot
proven by content, or (c) an explicit `inferred` label. Anything unproven is in §7 NOT FOUND.

---

## 0. Object map (globals resolved in this pass)

| global | object | proof |
|---|---|---|
| `DAT_1462bc668` | **renderer `0x18` SDSM instance** (0xc0 B, vtable `0x1451fbf50`) | written by `CRenderEngine::CreateRenderer` case 0x18 (`RD3D-RENDER-MAP` §9); `+0x30/+0x38/+0x40` are the 3 textures created by its `Init`; dtor `141da1b30` clears it |
| `DAT_1462bc718` | **`CShadowManager`** (vtable `0x145207138`, ctor `141e9da70`) | `DAT_1462bc718 = param_1` in `141e9da70`; vtable[1] = `14006b010` (`return 1`) = the `IsEnabled()` used by every shadow path |
| `DAT_1462bc658` | **renderer `0x08` water instance** (0xe8 B, vtable `0x1451fb800`) | factory case 0x08 sets `+0x40 = 5.0f`, `+0x44 = -1.0f`; slot 9 advances `+0x40` |
| `DAT_1462bc748` | **water manager** (vtable `0x1452067c8`, ctor `141ec2320`, ≥0x4680 B) | `DAT_1462bc748 = param_1` in `141ec2320`; holds the FFT object `+0x4680`, cascade vector `+0x4658`, ping-pong index `+0x194` |
| `DAT_1462bc7b0` | inland-water manager (3 chunk vectors at `+0x30/+0x48/+0x60`, `+0xe0` extra-chunk flag) | read in `141e42270` / `141e42360` / `141e42910` |
| `DAT_1462bc650` | object whose `+0x30` is the inland-water scene | `141e42910`, `141e42270` |
| `DAT_1462bc780` | scene/render-target broker: `+0x48`→`+0x48` = **shadowMapDepth**, `+0x60`→`+0x48` = depth copy | `141dc1d30`, `141d1b850`, `141ec5540` |
| `DAT_1462bc798` | sun/light object (`+0x18..+0x20` = direction, `+0x08` = transform) | `141dc1350`, `141e9e3a0` |
| `DAT_1462bc808` | camera (`+0x10..0x18` pos, `+0x30..0x38` forward, `+0x310..0x348` frustum corners, `+0x678/+0x688/+0x698` clip planes) | `141e9f5f0`, `141dc1350` |
| `DAT_1462bc5e8` | engine render settings (`+0xf4` water effects, `+0xf5` physical waves, `+0xf8` phys-wave grid, `+0xed` contact shadows) | gates in every water pass |
| `DAT_1462bc7d0` | render-settings object (0x4e38 B, ctor `141e957a0`); `+0x4d60` = debug-view object (`+0x3c` view mode, `+0x774..0x884` shadow quality) | `141e9e3a0`, `141daa5b0` |

---

## 1. Function table

### 1.1 Renderer `0x18` — SDSM (vtable `0x1451fbf50`, 20 slots, object `DAT_1462bc668`, 0xc0 B)

| address | class::method | role |
|---|---|---|
| `141da1b30` | `Renderer<0x18>::~Renderer` | deleting dtor (`operator delete(this, 0xc0)`), clears `DAT_1462bc668` |
| `14006b010` | `Renderer<0x18>::IsEnabled` | `return 1` — always enabled |
| `141da1ba0` | `Renderer<0x18>::Init` | loads `data/shaders/fx/shadow.fx` with 6 defines; creates `ShadowSDSMTempBuffer(SB)`, `ShadowInfo0(SB)`, `ShadowInfo1(SB)` |
| `141da2200` | `Renderer<0x18>::Shutdown` | releases `+0x30/+0x38/+0x40` through `device->vtbl[0xf8]` |
| `141d8ba40` | `Renderer<0x18>::IsReady` | `effect(+0x28) != 0 && effect->+0x151 != 0` |
| `141da2280` | `Renderer<0x18>::Reset` | calls child `vtbl[0x28]`, then **swaps `+0x38`/`+0x40`** (ShadowInfo0 ↔ ShadowInfo1) |
| `141da22f0` | `Renderer<0x18>::CreateChild` | allocates **0xb0** B, vtable `0x1451fa6c8` |
| `141dc1310` | pass-renderer child dtor | `operator delete(this, 0xb0)` |
| `141da1a60` / `141da1ac0` / `141d84760` | shared slots 16/17/19 | child add / child remove / delete-through-vtable |
| `141dc1350` | **`SDSM Screen-Space Analysis`** (pass `0x0d`) | the 5-dispatch chain (§2.2) |
| `141dc1d30` | **`Copy Depth After Transparent`** (pass `0x01`) | 1 dispatch, 16×16 groups (§2.3) |
| `141fb18e0` | light-space view-matrix builder | orthonormal basis + optional roll (§2.5) |

### 1.2 `CShadowManager` (`DAT_1462bc718`, vtable `0x145207138`, 18 slots)

| address | slot | role |
|---|---|---|
| `141e9da70` | ctor | initialises cascade vector `+0x548`, planes `+0x660`, 9 matrices `+0x238`, config defaults |
| `141e9df20` | 3 | `Init`: `constants_shadow.fxh` (defines `DECLARE_SHARED_TEXTURES`), creates `RT_DEPTH_AFTER_TRANSPARENT` → `+0x228`, `RT_SHADOW_DEBUG` (256×256) → `+0x230` |
| `141e9e340` | 4 | `Shutdown` (`FUN_141ea0790` + release `+0x228`) |
| `141e9e3a0` | 9 | **`Update`**: cascade-count state machine, cascade vector rebuild, texel snap, uploads **cbShadow (0x194 B)** |
| `141e9e900` | 12 | binds the shadow-caster inputs (`ShadowInfo`, per-cascade depth) |
| `141e9e9c0` | 15 | thunk (`thunk_FUN_14f9b28a0`) |
| `141e9e9f0` | 17 | trivial accessor |
| `141e9f5f0` | — | **builds the cascade cull planes** into `+0x660`, mask `+0x740` |
| `141eaccd0` | — | sun-angle test that decides 4 → 3 cascades |
| `141ea0830` | — | pre-mask pass of `Update` (not fully characterised) |
| `141e9ea20` | — | per-object **cascade mask** (`0x10/0x20/0x40/0x2000`) |
| `141d12e10` | — | **culls shadow casters** into the per-cascade lists |
| `141d82d40` | — | per-node cascade/LOD/fade selection (uses `+0x208` mask) |

### 1.3 Renderer `0x08` — water (vtable `0x1451fb800`, 20 slots, `DAT_1462bc658`, 0xe8 B)

| address | slot | role |
|---|---|---|
| `141daa200` | 0 | deleting dtor (`operator delete(this, 0xe8)`) |
| `141daa1e0` | 1 | `IsEnabled` = renderer-enable **bit 4** |
| `141daa270` | 2 | `Init`: `constants_water.fxh` → `+0x30`; `water_effects.fx` → `+0x38` with `PARTICLE_MAP_SIZE`/`RECIPROCAL_PARTICLE_MAP_SIZE` |
| `141daa450` | 3 | `Shutdown` (unregisters `+0x28/+0x30/+0x38` from their owners) |
| `141daa570` | 4 | `IsReady` (`+0x28`, `+0x30`, `+0x48`, `+0x90`) |
| `141daa5b0` | 9 | **clock**: `+0x40 += (dt_ms/1000) * 0.1` |
| `141daa600` | 15 | reload → `141daa620` |
| `141daab60` | 18 | `CreateChild`: **0x1f0** B, vtable `0x1451f5368` |
| `141daa620` | — | loads `data/shaders/fx/water_ocean.fx` → `+0x28` with the 15 FFT defines (§3.1) |
| `141d1a1b0` | pass `0x12` | **Water FFT simulation** |
| `141d18260` | — | ocean-FFT constant upload + techniques 7/8 (32×32) + indirect draw |
| `141d185b0` | — | FFT **propagation**, 2 steps (techniques 2 and 3) |
| `141d1a460` | pass `0x10` | **Ocean water rendering** |
| `141d1b850` | — | water-effects SRV + constant setup |
| `141d1ba30` | pass `0x03` | **Render Water Effects** |
| `141d1cbe0` | — | water-effects sub-pass, technique 7 ×3 |
| `141d70fd0` | — | uploads a 0x28-byte constant block |
| `141d1aa10` | — | ocean surface draw, per cascade, 2 layers |
| `141ec5540` | pass `0x12` | **Physical waves simulation** |

### 1.4 Renderer `0x09` — inland water (vtable `0x1451fc978`, 20 slots, 0x38 B)

| address | slot | role |
|---|---|---|
| `141d8cd30` | 0 | deleting dtor (`operator delete(this, 0x38)`) |
| `141d8cd10` | 1 | `IsEnabled` = renderer-enable **bit 5** |
| `141d8cda0` | 2 | `Init`: `data/shaders/include/constants_inland_water.fxh` → `+0x28`; `141d8d020` → `+0x30` |
| `141d8ce30` | 3 | `Shutdown` |
| `141d8cea0` | 13 | children stage C |
| `141d8cee0` | 15 | reload |
| `141d8cf00` | 18 | `CreateChild`, vtable `0x145208be0` |
| `141e42230` | — | child dtor |
| `141e42360` | pass `0x0a` | **Inland Water SSR** — 3 chunks, technique 4 |
| `141e42270` | pass `0x03` | **Render Inland Waters** — 3 chunks, techniques `{0,1,2}` + shoreline `(1,3)` |
| `141e42910` | — | one chunk draw (`this, chunkIndex, technique`) |

### 1.5 Ambient settings

| address | role |
|---|---|
| `141c72030` | ambient `<Info>` block reader (calls `141c70b20`, then `Position` `+0xfa8`, `RadiusInner` `+0xfb0`, `RadiusOuter` `+0xfb4`) |
| `141c70b20` | **the whole ambient-settings field mapping**, including the `<Water>` block `+0xb2c..+0xb6c` (§4.1) |

---

# 2. Shadow

## 2.1 Renderer `0x18` object layout (0xc0 B)

| off | type | meaning |
|---:|---|---|
| `+0x00` | `vtable*` | `0x1451fbf50` |
| `+0x08..0x18` | `void*` | base renderer state |
| `+0x20` | `void*` | render scene passed to effect creation |
| `+0x28` | `CEffectFile*` | **`data/shaders/fx/shadow.fx`** (the `+0x151` "has techniques" byte lives here) |
| `+0x30` | `CTexture*` | `ShadowSDSMTempBuffer(SB)` |
| `+0x38` | `CTexture*` | `ShadowInfo0(SB)` — current frame's SDSM output |
| `+0x40` | `CTexture*` | `ShadowInfo1(SB)` — previous frame (`cShadowInfoLastFrame`) |
| `+0xb8` | `byte` | scratch flag (ctor `puVar3+0x17`) |

`Init` (`141da1ba0`) also allocates the shadow.fx constant set (`FUN_141e9b9b0(DAT_1462bc728, this+0x28, …)`).

## 2.2 `SDSM Screen-Space Analysis` — pass `0x0d`, `141dc1350`

### Gates (verbatim order)

```c
shadowmgr->vtbl[1]()                      // CShadowManager::IsEnabled == 1
shadowmgr->+0x204 == 4                    // ACTIVE cascade count must be exactly 4
effect = renderer->+0x28; effect->+0x151  // shadow.fx has techniques
scene/override: DAT_1462d7748+0x388 == 0  // not a thumbnail/override render
```

### Resource setup (all 5 are cleared as UAV then bound as SRV)

| # | resource | clear (`ctx->vtbl[0x178](res, fmt, -1, 0)`) | SRV slot (`ctx->vtbl[0x10](res, slot, 0, 0xff)`) | name (from the pass-IO table) |
|---:|---|---:|---:|---|
| 1 | `renderer->+0x30` | `5` | 3 | `shadowInfoTemp` |
| 2 | `renderer->+0x38` | `5` | 3 | `shadowInfo` (this frame) |
| 3 | `renderer->+0x40` | `0x15` | 3 | `shadowInfoLastFrame` |
| 4 | `*(*(DAT_1462bc780+0x48)+0x48)` | `0x14` | 1 | `shadowMapDepth` (`RTT_SHADOW`) |
| 5 | `*(shadowmgr+0x228)+8` | `0x15` | 0 | `depthAfterTransparent` (`RT_DEPTH_AFTER_TRANSPARENT`) |

Names come from `DefineRenderPassIO` (`RD3D-SHADERS.md` §3.4): pass `0x0d` owns
`defaultDepth(a4=0)`, `depthAfterTransparent(a6=2)`, `shadowInfoLastFrame(a6=2)`,
`shadowInfoTemp(a4=4)`, `shadowInfo(a4=3)`.

### Constant buffer (`cbShadowSDSM`, 0x54 bytes at `this+0x58`)

```c
struct {                 // 0x54 bytes, uploaded with Map(0x54)
  u32   pad0;            // +0x00  (this+0x58)  = 0
  u32   pad1;            // +0x04  (this+0x5c)  = 0
  float renderWidth;     // +0x08  (this+0x60)  = (float)width_after_scale
  float renderHeight;    // +0x0c  (this+0x64)  = (float)height_after_scale
  float lightSpace[16];  // +0x10  (this+0x68..0xa4) 4x4 column-major, from FUN_141fb18e0
  float sdsmBias;        // +0x50  (this+0xa8)
};
```

* `width/height` = viewport from `DAT_1462bc5e0->vtbl[0x58]`, divided by `FUN_141ee3200()`
  (render-scale). Integerised with `(int)`.
* `lightSpace` = `FUN_141fb18e0(&out, &lightDir(+0x18..0x20), &up(1,0,0)|(0,1,0), roll)`.
  The `up` selection: `if (light.x == 0 && light.y == 0) up = (1,0,0) else up = (0,1,0)`.
* `sdsmBias` (§2.6) is computed from the camera-to-cascade distance.

Upload: `cb->vtbl[0x48](cb, this+0x58, 0x54)` → `vtbl[0x38](cb, 0x54)` → memcpy →
`vtbl[0x40]` (unmap) → `vtbl[0x50]` (bind). Guarded by `*(cb+0xe9) & 1`.

### The 5 dispatches

`n = CEffectFile::BeginTechnique(effect, 0)` — technique **0** of `shadow.fx` has **5 passes**.
The loop is `for (i = 0; i < n; i++)`, and the group count depends on `i`:

| pass `i` | dispatch `ctx->vtbl[0xc8](x, y, z)` | derived group count |
|---:|---|---|
| 0 | `1, 1, 1` | one group |
| 1 | `(w>>7)+1, (h>>7)+1, 1` | 128×128 screen tiles (`Z_REDUCTION_TILE_SIZE = 128`) |
| 2 | `1, 1, 1` | one group |
| 3 | `(w>>7)+1, (h>>7)+1, 1` | 128×128 screen tiles |
| 4 | `1, 1, 1` | one group |

(`w`, `h` = the same scaled width/height; the code is `((int)(((int)h >> 31 & 0x7fU) + h) >> 7) + 1`.)

So the chain is *two tiled reduction passes interleaved with three single-group passes*:
pass 1/3 walk the depth buffer in 128×128 tiles, pass 0/2/4 reduce the tile results and
finalise. **Inferred** (shader bodies are effect data, not in the EXE): 0 = reset the
light-space bounds array, 1 = per-tile min/max depth in light space, 2 = global reduce,
3 = per-tile binning into the 1024-entry light-space array, 4 = emit the 4 cascade bounds.
The resource names support this: `cZBoundsOut`, `cShadowInformationUAV`,
`cShadowInfoLastFrame`, `SDSM_LIGHTSPACE_ARRAY_SIZE = 1024`.

Each pass is `CEffectFile::BeginPass` → dispatch → `FUN_141cdd310()` (EndPass); the technique is
closed with `FUN_141cdd200()` (EndTechnique). `FUN_141cdd240` is what binds each pass' own
UAVs, so per-pass UAV slots are **not** visible in code (see §7).

## 2.3 `Copy Depth After Transparent` — pass `0x01`, `141dc1d30`

```c
gates: DAT_1462d7748+0x388 == 0, shadowmgr->IsEnabled(), shadowmgr->+0x204 == 4,
       scene->+0x151, this->+0x10
shadowMapDepth = *(*(DAT_1462bc780+0x48)+0x48);
depthAfterTransparent = *(shadowmgr+0x228)+8;
ClearUAV(shadowMapDepth,        0x13, -1, 0);
ClearUAV(depthAfterTransparent, 0x15, -1, 0);
SetSRV(this+0x48, shadowMapDepth,         slot 1);
SetSRV(this+0x50, depthAfterTransparent,  slot 0);
if (CEffectFile::BeginTechnique(scene, 1) == 1)          // technique 1, 1 pass
    if (BeginPass(...))
        Dispatch( (ctx->+0x118 + 0xf) >> 4, (ctx->+0x11c + 0xf) >> 4, 1 );   // 16x16 groups
// then unbind: ctx->+0x130->vtbl[6](), ctx->+0x130 = 0, ctx->+0x168 = 0, EndTechnique()
```

So: a full-screen 16×16-group compute copy of the resolved scene depth into `shadowMapDepth`.

## 2.4 `CShadowManager` — layout, `Update`, cascade scheme

### 2.4.1 Field map (proven writes in `141e9da70` / `141e9e3a0` / `141e9df20`)

| off | type | meaning |
|---:|---|---|
| `+0x08` | `void*` | scene used by effect creation |
| `+0x10` | `CEffectFile*` | `constants_shadow.fxh` |
| `+0x18` | `byte` | shadows enabled (gate in `Update`) |
| `+0x20` | cb wrapper | **cbShadow** (Map/Unmap/bind) |
| `+0x28..0x40` | 3 × SRV wrappers | used by slot 12 |
| `+0x48` | `float[0x194/4]` | **cbShadow** staging block (uploaded verbatim) |
| `+0x1d8` | `float` | shadow enable (1.0 / 0.0) |
| `+0x1b8..0x1c4` | `float4` | shadow quality params (from `dbg+0x878..0x884`) |
| `+0x1c8..0x1d4` | `float4` | light-space **texel snap offset** |
| `+0x1e0` | `byte` | shadows active |
| `+0x1e1` | `byte` | create `RT_SHADOW_DEBUG` |
| `+0x1e4`,`+0x1e8` | `u32` | 0x800 / 0x800 (ctor; first 0x600/0x600) |
| `+0x1ec` | `u32` | **configured cascade count** (default **4**; ctor first writes 6) |
| `+0x1f0` | `u32` | 1 |
| `+0x1f4`,`+0x1f5` | `byte` | 1, 1 |
| `+0x1f8` | `float` | **0.2f** (`0x3e4ccccd`) |
| `+0x1fc` | `u32` | 4 |
| `+0x200` | `u32` | configured count used this frame |
| `+0x204` | `u32` | **ACTIVE cascade count** (0,1,2,3,4,5) |
| `+0x208` | `u32` | cascade bitmask (see below) |
| `+0x20c` | `byte` | 0 |
| `+0x210` | `void*` | `camera + 8` |
| `+0x218` | `void*` | `light + 8` |
| `+0x220` | `void*` | current cascade object (`+0x48` = its depth target) |
| `+0x228` | `CTarget*` | `RT_DEPTH_AFTER_TRANSPARENT` |
| `+0x230` | `CTarget*` | `RT_SHADOW_DEBUG` (256×256) |
| `+0x238 + i*0x40` | `float4x4 ×9` | cascade/light matrices, initialised from the 64-byte constant at `0x145e64e90` (i = 0…8, ends `+0x478`) |
| `+0x4c0 + i*0x28` | `float4 + …` | per-cascade **selection plane** (10 floats stride; `d` at `+0x4c8`) |
| `+0x548` / `+0x550` / `+0x558` | `std::vector` | **cascade array**, **stride 0x30**, count also cached at `+0x570` |
| `+0x578` | `void*` | near/far plane result of `141dc0120` |
| `+0x608` / `+0x610` | `float3[]` | frustum-corner working array (stride 0xc) |
| `+0x620` / `+0x628` | `u32[2][]` | corner index pairs used to build side planes |
| `+0x650..0x65c` | `float4` | accumulated texel-snap offset |
| `+0x660 + i*0x10` | `float4 ×N` | **cascade cull planes**, bit `i` in `+0x740` |
| `+0x740` | `u32` | active-plane mask |

### 2.4.2 `Update` (`141e9e3a0`) — cascade-count state machine

```c
+0x210 = camera + 8;  +0x218 = light + 8;
if (!light || !+0x1e0 || !+0x18) return;
+0x570 = (+0x550 - +0x548) / 0x30;          // cascade count from the vector
cfg = +0x1ec;                                // configured count
+0x550 = +0x548;                             // clear the cascade vector
+0x200 = cfg; +0x204 = 1;
if (DAT_1462da26d == 0) {                    // "shadows enabled" global
    switch (cfg) {
      case 0: +0x204 = 0; break;
      case 4: +0x204 = FUN_141eaccd0(this) ? 3 : 2; break;   // sun-angle reduction
      case 3: +0x204 = 3; break;
      case 2: +0x204 = 2; break;
      case 5: +0x204 = 5; break;
      case 6: +0x204 = 4; break;
    }
} else { +0x200 = 0; +0x204 = 0; }
FUN_141ea0830(this);
+0x208 = mask: 0|1→1, 2→2, 3→4, 4→0x10, 5→8
FUN_141e9f5f0(this, camera + 8);             // build the cascade cull planes
/* texel snapping of the light-space origin */
step  = (float)(dbg+0x3c) / 1000.0f;         // dt in seconds
scale = step * dbg->+0x87c * DAT_1462bc7c8->+0x28;
o.x  += scale * DAT_14550d4e8 * dbg->+0x28   // 0.018
o.y  += scale * DAT_14550d4c4 * dbg->+0x2c   // 0.015
o.z  += scale * DAT_14550d494 * dbg->+0x2c   // 0.005
o.w  += scale * DAT_14550d4e8 * dbg->+0x30   // 0.018
o     = o - floor(o);                        // FUN_144c0af48 = floorf
+0x650..0x65c = o;  +0x1c8..0x1d4 = o;       // -> cbShadow+0x180
/* upload cbShadow */
cb = +0x20;  if (cb->+0xe9 & 1) {
    Map(cb, this+0x48, 0x194);
    memcpy(*(cb->+0x38 result), this+0x48, 0x194);
    Unmap(); Bind();
}
```

`FUN_141eaccd0` (the 4→3 decision) normalises `light+0x10..0x18` and `camera+0x30..0x38` and
returns

```c
clamp(1.0f - camera->+0x134 * 0.45f, 0, 1) < |dot(lightDir, cameraForward)|
```

(`DAT_14550d6c8 = 0.45f`) — i.e. **when the sun is close to perpendicular to the view axis the
manager drops from 4 to 3 cascades** (and to 2 otherwise).

### 2.4.3 `cbShadow` layout (0x194 B at `+0x48`, uploaded by `Update`)

| cb off | source | content |
|---:|---|---|
| `0x000..0x077` | `+0x48..+0x0BF` | opaque (filled outside `Update`) |
| `0x078 + i*0x10` | `+0x0C0 + i*0x10` | per-cascade 16-byte rows written by `141ea0830` (`{scaleX, scaleY, 0, …}` = `1.0f/(float)count(+0x1e4/+0x1e8)` × the constants `0x14550e0f8`, `0x14550e118`, `0x14550e17c`, `0x14550e190`; rows observed at `+0x78, +0x88, … +0x138`) |
| `0x170..0x17C` | `+0x1B8..0x1C4` | 4 floats — shadow quality params (`dbg+0x878..0x884`, defaults `0,0,1e-4,0` from `0x14550e590`) |
| `0x180..0x18C` | `+0x1C8..0x1D4` | light-space texel-snap offset |
| `0x190` | `+0x1D8` | shadow enable (1.0 / 0.0) |

`Update` copies the whole block verbatim (3 × 16 qwords + 2 qwords + 1 dword = 0x194 bytes), so
`+0x48` is a plain staging struct. The per-cascade scale/bias rows are produced by
`FUN_141ea0830`; the world→light matrices themselves are not built in `Update` (the only matrix
constructor in the shadow path is `141fb18e0`, called by the SDSM pass).
Names in the binary for this block: `cbShadow`, `RT_SHADOW_DEPTH`, `cShadowMap`,
`cShadowDepthMap`, `cShadowStencil`, `cShadowInformation`.

### 2.4.4 Cascade cull planes (`141e9f5f0`)

```
p[0] = near plane of the camera frustum (FUN_141dc0120 over 4 transformed corners)
for each edge (i,j) of the corner-pair table (+0x620..0x628):
      n = normalize(cross(corner[i]-corner[j], lightDir))
      if all other corners are in front  -> emit n
      if all other corners are behind    -> emit -n
p[k] = (lightDir, -(min over 5 corners of dot(lightDir, corner)) - 192.0f)
if dot(camera->+0x678 plane, lightDir) < 0 -> emit camera plane 0x678
if dot(camera->+0x688 plane, lightDir) < 0 -> emit camera plane 0x688
if dot(camera->+0x698 plane, lightDir) < 0 -> emit camera plane 0x698
```

Planes land at `shadowmgr + 0x660 + i*16`, active bits in `+0x740`.
`DAT_14550de38 = 192.0f` is the far extension of the shadow volume.

### 2.4.5 Per-object cascade selection (`141e9ea20`)

`GetCascadeMask(worldPos, radius)` returns a bitmask of `{0x10, 0x20, 0x40, 0x2000}`:

| active count | behaviour |
|---:|---|
| 0, 1 | `0x10` (cascade 0 only) |
| 2 | tests the plane at `+0x498..0x4a4`; `0x10` / `0x20` |
| 3 | tests 4 planes `+0x438..+0x474`; bits `0x10/0x20/0x40/0x2000` |
| 4 | **`0x2070`** — always all four cascades |
| 5 | distance gate `dist - radius < +0x524`, then 4 planes at `+0x4c0 + i*0x28` |

`141d12e10` then walks the caster lists and, for `+0x204 == 5`, uses this per-object mask;
for any other count it uses the object's own flags (only splitting when more than one cascade
bit is set). `141d82d40` uses `+0x208` to pick the per-node cascade and applies the fade
(`DAT_14550df00 = 800.0f` max shadow distance, `DAT_14550de54 = 240.0f` for `mesh+0x18 == 7`).

### 2.4.6 Per-frame handoff

```
CShadowManager::Update           (141e9e3a0)  cascade count, cbShadow, planes
  └─ Renderer<0x18>::Reset       (141da2280)  swap ShadowInfo0 <-> ShadowInfo1
pass 0x0d  SDSM analysis         (141dc1350)  reads shadowMapDepth + depthAfterTransparent
                                             writes ShadowInfo0/1 + shadowInfoTemp
passes 4..7 shadow partitions    slot 12 (141e9e900) binds ShadowInfo into each caster pass
pass 0x01  Copy Depth            (141dc1d30)  scene depth -> shadowMapDepth
```

`141e9e900` binds `renderer->+0x38` (= current ShadowInfo) to SRV slot 3 of `+0x40`, and
`*(cascadeObj+0x48)` to slots 1/1/2 of `+0x28/+0x30/+0x38`.

## 2.5 Light-space matrix builder — `141fb18e0`

```c
out = identity;
fwd  = normalize(target - eye);
right= normalize(cross(fwd, up));
up2  = normalize(cross(right, fwd));
out = [ right, up2, fwd, -dot(eye, axis) ]   // column-major, translation negated by XOR 0x80000000
if (roll != 0) {                              // param_5, radians, supplied by the caller
    c = cos(roll); s = sin(roll);
    rotate the right/up2 basis pair about fwd;
}
```

This is the only matrix constructor in the shadow path; the SDSM pass calls it with
`light = DAT_1462bc798+0x18..0x20` and the roll angle from its 5th (stack) argument.

## 2.6 Depth bias

Three independent terms:

1. **SDSM bias** (`141dc1350`, `this+0xa8` = `cbShadowSDSM+0x50`):

```c
if (shadowmgr->+0x570 == (0x550-0x548)/0x30) {          // cascade count consistent
    view   = *(uint*)(DAT_1462bc5e0 + 0x74);
    entry  = camera->+0x48 + view * 13;                  // 13 floats per view
    dist   = |camera->+0x10..0x18 - entry[0..2]|;
    a      = clamp((dist - 1.96f) * -0.5f, 0, 1);        // DAT_14550da48, DAT_14550e138
    b      = clamp((dot(entry[10..12], camera->+0x38..0x40) - 0.8f) / 0.2f, 0, 1);
    bias   = a * b * 0.9f;                               // DAT_14550d7fc
} else bias = 0;
```

2. **Shadow-volume far extension**: `-192.0f` on the light-direction plane (§2.4.4).
3. **`+0x1f8 = 0.2f`** and the 4 quality floats in `cbShadow+0x170` (defaults `0, 0, 1e-4, 0`).

## 2.7 Shadow-map formats — NOT FOUND (evidence)

* `shadowMapDepth` is the **`RTT_SHADOW` predefined target (index 4, name table `0x1451e4d58`)**
  and reaches the passes through `DAT_1462bc780+0x48` → `+0x48`.
* Its `DefineRenderPassIO` descriptor is `a5 = 4` for passes 5/6/7 and `a5 = 0x15` for pass 4;
  `a5` is a resource-class enum, **not** a format (`RD3D-SHADERS.md` §3.4).
* `RD3D-TARGETS.md` §4.3 established by exhaustive scan that the 29 `RTT_*` formats are supplied
  by effect-file data, not by the EXE: only 4 functions reference the RTT table and only 4 the
  format table, and none of them pairs a target with a format.
* What *is* in the EXE: the SDSM side targets are created by `Init` with format words `0/0xf`
  (`ShadowSDSMTempBuffer`) and `_DAT_14550e550 = {0,0}` (`ShadowInfo0/1`), and
  `RT_DEPTH_AFTER_TRANSPARENT` is created with descriptor word `0x11`; `RT_SHADOW_DEBUG` with `6`.

## 2.8 The 4 shadow partitions (passes 4–7)

* Registration (verified in `RD3D-RENDER-MAP` §8, re-read here): for `i = 4..7`,
  `Terrain/CutOut/Cloth/Physics/Ghost/Model/Props Shadow` — 7 sub-passes each, 28 registrations.
* `CRenderEngine::BeginShadowFrame` (`141c41f80`) opens the 4 cascade scopes: it pushes 4 GPU
  timing indices, then for each of the 4 cascade contexts (`engine+0x330 + i*8`, 0x168 bytes,
  ctor `0x141dad220`) calls `engine->vtbl[0x10](ctx, cascade[i])` and executes that cascade's
  ready passes (`141c423d0`). The cascade objects are the pass-renderers with vtables
  `(4+i, 0x14)`.
* Cascade selection per object is §2.4.5; the per-cascade caster lists are built by `141d12e10`.
* Per-cascade depth target: `shadowmgr+0x220` → `+0x48`, bound at SRV slots 1/1/2 by `141e9e900`.
* `Model Shadow` (`141ed5290`) recomputes the cascade index from the vector length
  (`(0x550-0x548)/0x30 - 1`) and only draws when the TLS view's cascade id equals `i+4`
  (documented in `RD3D-RENDERERS.md`; unchanged).
* Depth bias for the partitions: `cbShadow` (§2.4.3) + the `cbShadowPartition` block
  (`BLUR_RADIUS`, `CHUNK_SIZE`, `LOCAL_UPDATE_MASK_NUM_CHUNK_CONSTANTS` are its defines).

---

# 3. Water

## 3.1 Renderer `0x08` layout (0xe8 B) and shader defines

The pass callbacks receive the **0x1f0-byte pass-renderer child** (vtable `0x1451f5368`,
`141daab60`), not the renderer. Both are needed to read the code:

**Renderer `0x08` (`DAT_1462bc658`, 0xe8 B)**

| off | meaning |
|---:|---|
| `+0x00` | vtable `0x1451fb800` |
| `+0x20` | render scene passed to effect creation |
| `+0x28` | **`data/shaders/fx/water_ocean.fx`** (created by `141daa620`) |
| `+0x30` | `data/shaders/include/constants_water.fxh` |
| `+0x38` | **`data/shaders/fx/water_effects.fx`** |
| `+0x40` | simulation clock (float, ctor 5.0f; `+0x40 += dt_s * 0.1`) |
| `+0x44` | -1.0f (ctor) |
| `+0x48` | effects-ready flag (read by the ocean pass) |
| `+0x90` | ocean-ready flag (read by `IsReady` and the ocean pass) |

**Pass-renderer child (0x1f0 B, vtable `0x1451f5368`)**

| off | meaning |
|---:|---|
| `+0x10` | stage-A flag (FFT / ocean gate) |
| `+0x18..0x58` | SRV wrapper slots 0/1 (ocean inputs, depth, wave maps) |
| `+0x60` | SRV wrapper — FFT spectrum buffer (`sim+0x20218`) |
| `+0x70` | SRV wrapper — per-cascade displacement target |
| `+0x78` | effect file used by the physical-wave pass (`+0x151` checked) |
| `+0x128`, `+0x150` | FFT stage flags |
| `+0x178` | particle-wave constant block base (`+0x1c0` = data) |
| `+0x180` | cb wrapper for `cbParticleWaveConstants` |
| `+0x188..0x1b8` | effects SRV wrappers |
| `+0x1d0..0x1dc` | 4 floats = `{96.0, 96.0, 2304.0, 1/96}` (`0x14550f130`) |
| `+0x1e0/+0x1e4` | width/height of the depth source (floats) |
| `+0x1e8` | bit 0 = "debug draw done" |

The FFT/draw-args buffer `+0x1f0` belongs to the **FFT sim object** (`watermgr+0x4680`), which is
also where `+0x180` (per-cascade targets), `+0x19c` (current cascade), `+0x1a0/+0x1a8`
(ping-pong), `+0x1b0/+0x1b8` (draw sources), `+0x20218` (spectrum) and
`+0x8080/+0x8082/+0x8084/+0x8086` (wave maps) live.

`water_ocean.fx` defines (`141daa620`), exact values from the binary:

| define | value | source |
|---|---|---|
| `CS_BLOCK_SIZE_X` | **16** | literal |
| `CS_BLOCK_SIZE_Y` | **16** | literal |
| `COHERENCY_GRANULARITY` | **128** | literal |
| `FFT_MAP_SIZE` | **512.0** | `DAT_14550ded0` |
| `FFT_MAP_SIZE_DIV` | **256.0** | `DAT_14550de70` |
| `ACTUAL_DIM` | **512** | `DAT_1451fc260` |
| `IN_WIDTH` | **516** | `DAT_1451fb7d4` |
| `OUT_WIDTH` | **512** | `DAT_1451fb7d0` |
| `OUT_HEIGHT` | **512** | `DAT_1451fb7cc` |
| `ADDRESS_OFFSET_DX` | **262144** (512·512) | `DAT_1451fb7c8` |
| `ADDRESS_OFFSET_DY` | **524288** | `DAT_1451fb8a0` |
| `PATCH_BLEND_BEGIN` | **35.0** | `DAT_14550dd64` |
| `PATCH_BLEND_END` | **320.0** | `DAT_14550de88` |
| `FFT_WRAPUP_THREAD_GROUPS` | **32** | literal |
| `FFT_GRADIENTS_THREAD_GROUPS` | **16** | literal |
| `PHYSICAL_WAVES_ENABLED` | on/off | emitted only if `DAT_1462bc5e8+0xf5` |

`water_effects.fx` defines (`141daa270`): `PARTICLE_MAP_SIZE = 96.0` (`DAT_14550dde0`),
`RECIPROCAL_PARTICLE_MAP_SIZE = 1/96` (`DAT_14550d4c0`).

**The FFT map is therefore 512×512** and the propagation dispatches (`0x20,0x20,1` = 32×32
groups of 16×16 threads) cover exactly 512×512.

## 3.2 Water FFT simulation — pass `0x12`, `141d1a1b0`

```c
gates: this->+0x10, this->+0x128, this->+0x150,
       DAT_1462bc740+8 && (*(DAT_1462bc740+8)+0x90),        // weather/wind manager
       waterfx = renderer->+0x28 (water_ocean.fx) with +0x151,
       renderer->+0x90
sim = *(watermgr + 0x4680);                                  // CWaterFFT object
if (watermgr+0x4658 != watermgr+0x4660)                      // cascade vector non-empty
    FUN_141d18260(sim, waterfx, &this+0x10, &this+0x128, &this+0x150);
if (waterfx->+0x151 && this->+0x10) {
    n = BeginTechnique(waterfx, 0xb);                        // technique 0x0b
    SetSRV(this+0x70, *(sim + 0x180 + sim[0x19c]*8), 0, 0, 0xff);   // per-cascade target
    SetSRV(this+0x60, *(sim + 0x20218), 3, 0, 0xff);
    for each of n passes: if (BeginPass) Dispatch(16, 16, 1); EndPass;
    device->+0x128 = 0;                                      // unbind
    sim->vtbl[0xc0](bound texture);                          // UAV barrier
}
FUN_141d185b0(sim, 1, waterfx, &this+0x10);                  // propagation step A
FUN_141d185b0(sim, 0, waterfx, &this+0x10);                  // propagation step B
```

Technique `0x0b` with `16×16×1` groups = the **spectrum / initial-wave generation** stage
(16 groups = 256 threads; the define `FFT_GRADIENTS_THREAD_GROUPS = 16` matches).

`sim` (the FFT object) fields used here: `+0x180` = array of per-cascade displacement targets
(indexed by `+0x19c`), `+0x19c` = current cascade, `+0x20218` = the FFT height/spectrum buffer,
`+0x1a0`/`+0x1a8` = the two ping-pong UAV targets, `+0x8080/+0x8082/+0x8084/+0x8086` = the four
wave maps, `+0x1a` = "ocean layers need refresh", `+0x1e8` bit 0 = debug draw latch.

### 3.2.1 FFT propagation — `141d185b0(sim, side, effect, flag)`

```c
technique = (side ^ 1) + 2;                       // side 1 -> technique 2, side 0 -> technique 3
target    = (side == 0) ? sim->+0x1a8 : sim->+0x1a0;   // ping-pong
ClearUAV(target, 5, -1, 0);
SetSRV(flag+0x60, target, 0, 0, 0xff);
for each pass: Dispatch(32, 32, 1); EndPass;       // 512x512
device->+0x128 = 0;
target->vtbl[0xc0]();                              // UAV barrier
```

So the two FFT butterflies (horizontal then vertical) are techniques 2 and 3 of `water_ocean.fx`,
ping-ponging `sim+0x1a0` ↔ `sim+0x1a8`.

### 3.2.2 Ocean-FFT constants + the two ocean layers — `141d18260`

```c
if (sim->+0x1a) {                                  // "layers dirty"
    SetSRV(flags+0x48, *(sim+0x8082), 3, 0, 0xff);
    SetSRV(flags+0x58, *(sim+0x8080), 3, 0, 0xff);
    cb (0x18 bytes at flags+0x10):
        +0x00 = sim[0x00]
        +0x04 = (float)sim[0x13] * 1.0e-8f          // DAT_14550d410
        +0x08 = sim[0x14]
        +0x0c = sim[0x15]
        +0x10 = sim[0x16]
        +0x14 = sim[0x17] * 10
    n = BeginTechnique(effect, 7);  for each pass: Dispatch(32,32,1);   // 512x512
    sim->+0x1a = 0;
}
SetSRV(flags+0x40, *(sim+0x8082), 3); SetSRV(flags+0x50, *(sim+0x8080), 3);
SetSRV(flags+0x58, *(sim+0x8084), 3);
n = BeginTechnique(effect, 8);  for each pass: Dispatch(32,32,1);
FUN_141d14860(sim+0x34, device, effect, flags, *(sim+0x8084), *(sim+0x8086));  // indirect draw
```

Techniques 7 and 8 are the two **ocean surface layers** (32×32 groups each, i.e. 512×512
compute), then `FUN_141d14860` issues the actual surface draw from a GPU-written draw-args
buffer.

## 3.3 Ocean water rendering — pass `0x10`, `141d1a460`

```c
gates: FUN_141d894b0(DAT_1462bc6e8) != 4            // not the thumbnail/screenshot mode
       weather = *(DAT_1462bc740+8); weather->+0x90
       (watermgr+0x4660 - watermgr+0x4658) / 0x24 != 0     // cascade vector, stride 0x24
       waterfx = renderer->+0x28 valid, watermgr+0x4670, watermgr+0x4678, watermgr+0x98
       this->+0x78, this->+0x10, weather->+0x60, renderer->+0x48, renderer->+0x90
SRVs:
  this+0x28 <- *(watermgr+0xc8 + 0x08)   slot 0
  this+0x30 <- *(watermgr+0xc8 + 0x48)   slot 1
  this+0x18 <- *(weather+0x90 + 0x60)    slot 0
  this+0x20 <- *(weather+0xc0 + 0x08)    slot 0
  this+0x38 <- watermgr+0x98             slot 0
if (dbg->+0x3c != 0 || (this->+0x1e8 & 1)) {                 // debug/wireframe ocean
    this+0x48 <- *(sim + 0x180 + sim[0x19c]*8)   slot 0     // FFT displacement, current cascade
    GPU markers 4, 5, 6 via FUN_141d9ef70(DAT_1462bc690, waterfx, n)
    this+0x40 <- *(watermgr+0xc8+8)  slot 0 ;  this+0x40 <- *(c+8)  slot 0
    ctx->vtbl[0x150](ctx, argsBuf, 0, 0, &off, vb, 0, 0, &count, 0, 1);   // indirect, instanced
    this->+0x1e8 &= ~1;
}
FUN_141c8b680(device);                       // flush
(*(watermgr+0x4678))->vtbl[0x50](obj, 0);    // bind cb
(*(watermgr+0x4670))->vtbl[0x50]();          // bind cb
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 0);   // layer 0
FUN_141d1aa10(this, &watermgr+0x4658, waterfx, 1);   // layer 1
```

`141d1aa10(this, cascadeVector, effect, layer)` walks the cascade vector (stride 0x24) and for
each entry that is still uninitialised (`+0x10 == -1`, `[5..7] == -NaN`) calls
`FUN_141ec76d0(watermgr, entry)` to compute it, writes the per-cascade constants
(`this+0x98`, `this+0xa8`, `this+0xb0`), builds a 4×4 by `FUN_141fb2000`, and draws with
`ctx->vtbl[0xa8](ctx, count, …)`.

## 3.4 Render Water Effects — pass `0x03`, `141d1ba30`

```c
gates: DAT_1462bc5e8+0xf4 != 0, device->+0x70 == 1, this->+0x10
SetSRV(this+0x18, *(weather+0x90)+0x60, 0);        // wind/weather volume
FUN_141d1b850(this);                               // SRVs + 0x28-byte cb (below)
if (watermgr+0x1e0 && renderer->+0x38 && this->+0x178 && renderer->+0x38->+0x151
    && shadowMapDepth && frameTarget)
{
    (*(watermgr+0x1e0))->vtbl[0x50](cb, 0);
    SetSRV(this+0x1a8, shadowMapDepth,        slot 1);
    SetSRV(this+0x1b0, depthCopy,             slot 1);
    SetSRV(this+0x188, frameTarget+0x08,      slot 0);
    SetSRV(this+0x190, frameTarget+0x10,      slot 0);
    SetSRV(this+0x198, frameTarget+0x18,      slot 0);
    SetSRV(this+0x1b8, watermgr+0x1d8,        slot 0);
    this+0x1d0..0x1dc = {96.0, 96.0, 2304.0, 1/96};   // 0x14550f130
    cb = FUN_141d70fd0(this+0x180, this+0x178);       // upload 0x28 B from this+0x1c0
    FUN_141d1ce40(cb, 1); FUN_141d1ce40(cb, 2); FUN_141d1ce40(cb, 3);
}
```

`141d1b850` additionally binds `shadowMapDepth` to slots **2 and 1** of `this+0x1a0`/`this+0x1a8`,
the depth copy to `this+0x1b0`, the two ping-pong wave targets (`watermgr+0x1e8` indexed by
`watermgr+0x1f8`, and the other one) to `this+0x188/+0x190/+0x198`, and writes
`this+0x1e0/+0x1e4 = (float)width, (float)height` from the depth source.

`141d1cbe0(obj, target)` is the per-layer emitter: technique **7** of `water_effects.fx`, one
`ctx->vtbl[0x98](ctx, 4)` (render-target slot select) per batch, then unbind.

## 3.5 Physical waves simulation — pass `0x12`, `141ec5540`

```c
gates: DAT_1462d7748+0x388 == 0, view index 0, DAT_1462bc5e8+0xf5 != 0,
       this->+0x190, this->+0xd0 && this->+0xd8 (both with +0x08 and +0x10),
       this->+0x78 (scene, +0x151), this->+0xe8
SetSRV(this+0x108, pingpong[ (this+0x194 >> 2) & 3 ] + 0x08, 0);   // cur
SetSRV(this+0x110, pingpong[ (this+0x194 >> 2) & 3 ] + 0x10, 0);   // cur (norm)
SetSRV(this+0xf8,  pingpong[  this+0x194        & 3 ] + 0x08, 0);   // next
SetSRV(this+0x118, shadowMapDepth,                            1);
SetSRV(this+0x100, *(weather+0x90) + 0x60,                    0);
g = (DAT_1462bc5e8+0xf8 + 7) >> 3;                                 // grid/8
for each pass of technique 0: Dispatch(g, g, 1);
```

So the physical-wave grid is `DAT_1462bc5e8+0xf8` cells with 8×8 thread groups, and it reads the
shadow map at SRV slot 1 (waves are shadowed). The 4-way ping-pong index lives in
`this+0x194` (`&3` for the current map, `>>2 & 3` for the "next" map).

## 3.6 Inland water — renderer `0x09`

* `Init` loads `constants_inland_water.fxh` → `+0x28`, then `141d8d020(this)` → `+0x30`.
* Three chunk lists live at `DAT_1462bc7b0 + 0x30/+0x48/+0x60`; `+0xe0` enables an extra
  shoreline chunk.
* `Render Inland Waters` (`141e42270`) iterates chunk `0,1,2` with technique **`{0,1,2}`**
  (`DAT_145208c10 = {0,1,2}`), then, if `+0xe0`, calls `FUN_141e42910(this, 1, 3)`.
  *(Correction to `RD3D-RENDERERS.md`, which said `{1,2,3}`.)*
* `Inland Water SSR` (`141e42360`) iterates the same 3 lists with technique **4**; the draw
  helper maps `(technique 4, chunk 1)` to **5** — i.e. the second chunk has a separate SSR
  shader.
* `141e42910(this, chunk, technique)`:

```c
scene = *(DAT_1462bc650 + 0x30);                        // inland scene
SetSRV(this+0x28, *(watermgr+0xa8), 0);                 // SSR source
SetSRV(this+0x30, *(watermgr+0xb0), 0);
SetSRV(this+0x38, *(watermgr+0xb8), 0);
SetSRV(this+0x40, *(watermgr+0xc0), 0);                 // SSR target / reflection
tech = (technique == 4 && chunk == 1) ? 5 : technique;
for each pass of BeginTechnique(scene, tech):
  for each node of chunkList[chunk]:                    // = DAT_1462bc7b0 + (chunk+2)*0x18
     per-node constants at this+0x48..0x7c (0x38 B):
        +0x48/+0x4c = mesh+0x30 / mesh+0x34 (int -> float)
        +0x50       = mesh+0x38
        +0x58..0x64 = width, height, 1/width, 1/height  (from mesh+0xac lo/hi 16 bits)
        +0x68..0x70 = node+0x14 RGB / 255.0             (DAT_14550de68 = 255.0f)
        +0x74       = node+0x18
        +0x78       = node+0x1c
        +0x7c       = node+0x68
     bind this+0x20 <- *(node+0x08)+0x28 ; Map/Unmap 0x38 ; draw node+0x58 and node+0x60
```

**Differences from the ocean path**

| | ocean (`0x08`) | inland (`0x09`) |
|---|---|---|
| simulation | 512×512 FFT + physical waves, 4 techniques | none |
| surface | compute-generated displacement + indirect instanced draw (`vtbl[0x150]`) | per-chunk vertex buffers, indexed draw (`vtbl[0xa8]`) |
| SSR | reads `ssrMain` | *is* the SSR producer (`Inland Water SSR`, technique 4/5) |
| inputs | wave maps, weather volume, shadow map | 4 SRR/reflection textures at `watermgr+0xa8..0xc0` |
| constants | `cbWater`/`cbOceanFFT` | 0x38-byte per-node block |

## 3.7 Water targets (names from `DefineAllRenderPassIO` + the string tables)

`fftH0`, `fftOmega`, `fftHt`, `fftTemp`, `fftDxyz`, `fftLargeWaveDisplCompute`,
`fftLargeWaveDisplRead`, `fftGradients0`, `fftGradients1`, `physWavesCur`, `physWavesNext`,
`physWavesNorm`, `waveHeights0/1/Staging`, `waterReflect`, `tmpWaterReflect`, `skyCubeMap`,
`ssrMain`, `ssrBlur0`, `ssrCopy`, `ssrBlurLastFrame`, `ssrBlurCurFrame`, `defaultColorCopy`,
`defaultDepthCopy`, `particlePerConfig*`, `prevSpray`, `curSpray`.

Buffers: `cbWater`, `cbOceanFFT`, `cbWaterReflection`, `cbCamera`, `cbParticleWaveConstants`,
`cOceanFFTSrc`, `cWaveHeightsFFT`, `cFFTLargeWavesStaging`, `cPhysicalWavesMap0/1`,
`cPhysWavesRT0/1`, `cSmallWaveDisplacementMapXZ/Y`, `cLargeWaveDisplacementMap`,
`cSmallWaveGradientMap`, `cLargeWaveGradientMap`.

---

# 4. Ambient water settings → GPU

## 4.1 XML → `CAmbientSettings` (complete mapping, `141c70b20`)

`data/config/engine/ambientsettings/local/<name>.xml`. The reader is a name→offset deserialiser;
`FUN_14008c250(doc, name, 0)` opens a child element, `FUN_140090960` reads a float,
`FUN_1400903e0` an int, `FUN_141c240f0` a float3.

| XML element | struct offset | type |
|---|---|---:|
| `GlobalName` | `+0x000` | UTF-16 string |
| `TimeEnabled` | `+0x088` | bool |
| `RainTintEnabled` | `+0x089` | bool |
| `AmbientVariance` | `+0x0a0` | float3 |
| `DiffuseVariance` | `+0x0c0` | float3 |
| `DiffuseCubePath0/1/2` | `+0x0d0 / +0x1d0 / +0x2d0` | path |
| `SpecularCubePath0/1/2` | `+0x3d0 / +0x4d0 / +0x5d0` | path |
| `EnvironmentRotation` | `+0x6d0` | float |
| `LightDirection` | `+0x6f8` | float3 (copied to `+0x6d4`, `+0x6e0`, `+0x6ec`) |
| `CamYRotOffset` / `CamYRotOffset2` | `+0x704` / `+0x708` | float |
| `SunAO` / `AOIntensity` / `SpecOcclusionIntensity` | `+0x70c` / `+0x710` / `+0x714` | float |
| `LeafTint` / `TrunkTint` / `GrassTint` | `+0x718` / `+0x728` / `+0x738` | float3 |
| `Atmosphere` | `+0x748` | sub-object |
| **`WindStrength`** | **`+0xb2c`** | float |
| **`WaveAmplitude`** | **`+0xb30`** | float |
| **`WaveChoppiness`** | **`+0xb34`** | float |
| **`WaveSize`** | **`+0xb38`** | float |
| **`WindDamping`** | **`+0xb3c`** | float |
| **`WaveSeed`** | **`+0xb40`** | int |
| **`ViewDepth`** | **`+0xb44`** | float |
| **`LightDepth`** | **`+0xb48`** | float |
| **`Absorption`** | **`+0xb4c`** | float |
| **`CausticsIntensity`** | **`+0xb50`** | float |
| **`WaterColorDeep`** | **`+0xb54`** | float3 |
| **`WaterColorShallow`** | **`+0xb60`** | float3 |
| `PostBlur` / `Exposure` | `+0xb6c` / `+0xb70` | float |
| `ToneMappingEnabled` | `+0xb74` | bool |
| `ToneMappingMaxLinear` / `ToneMappingWhite` | `+0xb78` / `+0xb7c` | float |
| `BloomBias` / `BloomBrightness` | `+0xb80` / `+0xb84` | float |
| `GlowBrightness` / `NightGlowBrightness` | `+0xb88` / `+0xb8c` | float |
| `TempVignettePath` / `TempVignetteMode` | `+0xb90` / `+0xc90` | path / int |
| `LUTTexturePath` / `LUTTexturePath1` | `+0xc94` / `+0xd94` | path |
| `Position` / `RadiusInner` / `RadiusOuter` | `+0xfa8` / `+0xfb0` / `+0xfb4` | float3 / float / float |

The `<Water>` block is read as one unit under `FUN_14008c250(doc, "Water", 0)`, so all twelve
fields above are siblings inside `<Water>`.

Shipped values (`moderate_01_*.xml`, per the brief): `WaveAmplitude 0.25`,
`WaveChoppiness 1.6`, `WaveSize 800`, `WindDamping 0.5`, `WaveSeed 13`, `ViewDepth 12`,
`LightDepth 10`, `Absorption 3.5`, `CausticsIntensity 1.0`,
`WaterColorDeep (0.054902, 0.160784, 0.270588)`, `WaterColorShallow (0.0, 0.77, 0.82)`.

## 4.2 Struct → constant buffer

The consumer is the water manager's per-frame simulation update, which fills the FFT object
(`watermgr+0x4680`) and the `cbWater`/`cbOceanFFT` blocks. What is **proven** about the GPU side:

* `cbOceanFFT` fields read straight out of the FFT object in `141d18260`: `sim[0x00]`,
  `sim[0x13]` (scaled by `1.0e-8`), `sim[0x14..0x17]` (the last ×10) — 0x18 bytes, uploaded at
  `this+0x10` of the flags struct, i.e. a `cbOceanFFT` sub-block.
* `cbWater` is bound by `(*(watermgr+0x4670))->vtbl[0x50]()` in the ocean pass; `cbWaterReflection`
  by `(*(watermgr+0x4678))->vtbl[0x50](obj, 0)`.
* `cbParticleWaveConstants` is the 0x28-byte block at `renderer+0x1c0`, uploaded by
  `141d70fd0`, and carries `{96.0, 96.0, 2304.0, 1/96}` plus the depth source width/height.

The exact statement `WaveAmplitude → cbWater.<field>` is **not recovered** (§7): the function
that copies `CAmbientSettings+0xb2c..0xb6c` into those blocks was not located.

---

# 5. Constants recovered (exact values)

| address | value | used for |
|---|---|---|
| `0x1451fd490` | `0x10` = 16 | `Z_REDUCTION_THREADGROUP_DIM` |
| `0x1451fd488` | `0x100` = 256 | `Z_REDUCTION_THREADGROUP_SIZE` |
| `0x1451fd48c` | `0x80` = 128 | `Z_REDUCTION_TILE_SIZE` |
| `0x1451fd484` | `0x400` = 1024 | `SDSM_LIGHTSPACE_ARRAY_SIZE` |
| `0x14550d600` | 0.2f | SDSM bias divisor |
| `0x14550d7c8` | 0.8f | SDSM bias threshold |
| `0x14550d7fc` | 0.9f | SDSM bias scale |
| `0x14550d868` | 1.0f | clamp max |
| `0x14550da48` | 1.96f | SDSM bias distance offset |
| `0x14550e138` | -0.5f | SDSM bias slope |
| `0x14550de38` | 192.0f | shadow-volume far extension |
| `0x14550e03c` | 9.223e18f | "max float" seed for the plane min |
| `0x14550e07c` | -1.0e-4f | plane-side epsilon |
| `0x14550d448` | 6.1e-5f | plane-side epsilon |
| `0x14550d6c8` | 0.45f | sun-angle cascade reduction |
| `0x14550df00` | 800.0f | max shadow distance (fade) |
| `0x14550de54` | 240.0f | fade scale for mesh class 7 |
| `0x14550d74c` | 0.6f | fade divisor |
| `0x14550d494/0x14550d4c4/0x14550d4e8` | 0.005 / 0.015 / 0.018 | texel-snap scales |
| `0x14550d580` | 0.1f | water clock scale |
| `0x14550df10` | 1000.0f | ms → s |
| `0x14550d410` | 1.0e-8f | ocean-FFT constant scale |
| `0x14550ded0` | 512.0f | `FFT_MAP_SIZE` |
| `0x14550de70` | 256.0f | `FFT_MAP_SIZE_DIV` |
| `0x14550dd64` | 35.0f | `PATCH_BLEND_BEGIN` |
| `0x14550de88` | 320.0f | `PATCH_BLEND_END` |
| `0x14550dde0` | 96.0f | `PARTICLE_MAP_SIZE` |
| `0x14550d4c0` | 1/96 | `RECIPROCAL_PARTICLE_MAP_SIZE` |
| `0x14550f130` | `{96, 96, 2304, 1/96}` | water-effects cb |
| `0x14550f790` | `{0, 1, 0, 3}` | cascade-plane test vector |
| `0x14550e590` | `{0, 0, 1e-4, 0}` | default shadow quality params |
| `0x1451fb7c8/cc/d0/d4` | 262144 / 512 / 512 / 516 | FFT address offsets / dims |
| `0x1451fb8a0` | 524288 | `ADDRESS_OFFSET_DY` |
| `0x1451fc260` | 512 | `ACTUAL_DIM` |
| `0x145208c10` | `{0, 1, 2}` | inland chunk techniques |

---

# 6. Pipeline order (as the renderer drives it)

```
BeginShadowFrame (141c41f80)  -> 4 cascade scopes (engine+0x330)
CShadowManager::Update (141e9e3a0)
   |- 141eaccd0 sun test -> cascade count 2/3/4/5
   |- 141ea0830 -> 141e9f5f0 cascade cull planes (+0x660, mask +0x740)
   |- cbShadow (0x194 B) upload
pass 0x0d  SDSM analysis (141dc1350): 5 dispatches
   pass0 1x1x1 | pass1 128-tile | pass2 1x1x1 | pass3 128-tile | pass4 1x1x1
passes 4..7  x7 sub-passes each (Terrain/CutOut/Cloth/Physics/Ghost/Model/Props)
pass 0x01  Copy Depth After Transparent (141dc1d30): 16x16 groups
...
pass 0x12  Water FFT simulation (141d1a1b0)  + Physical waves (141ec5540)
pass 0x10  Ocean water rendering (141d1a460)
pass 0x03  Render Inland Waters (141e42270) / Render Water Effects (141d1ba30)
```

---

# 7. NOT FOUND

1. **`shadowMapDepth` / `RT_SHADOW` DXGI format** — RTT formats come from effect-file data, not
   the EXE (exhaustive check in `RD3D-TARGETS.md` §4.3: only 4 functions reference the RTT table
   and only 4 the format table, never together). The SDSM-side formats are only visible as the
   descriptor words `0/0xf`, `{0,0}` and `0x11`, `6` — their `EFormat` index → DXGI mapping is
   not established here.
2. **Per-pass UAV slot bindings of the 5 SDSM dispatches** — `CEffectFile::BeginPass`
   (`141cdd240`) applies the effect's own UAV table; only the 5 clears
   (`5, 5, 0x15, 0x14, 0x15`) and the 5 SRV slots (`3, 3, 3, 1, 0`) are in code.
3. **The semantics of each of the 5 SDSM passes** — shader bodies live in the effect data.
   The dispatch geometry, defines (`Z_REDUCTION_*`, `SDSM_LIGHTSPACE_ARRAY_SIZE`) and resource
   names (`cZBoundsOut`, `cShadowInformationUAV`) only support the §2.2 inference.
4. **Water FFT cascade count / per-cascade sizes** — the cascade vector is at
   `watermgr+0x4658`, stride **0x24**, and `sim+0x180` holds one target per cascade indexed by
   `sim+0x19c`; the function that populates them (`141ec76d0` computes one entry lazily) was not
   decompiled, so the number of cascades and their resolutions are unresolved. The FFT *map* is
   512×512 (`FFT_MAP_SIZE = 512.0`).
5. **`CAmbientSettings+0xb2c..+0xb6c` → `cbWater`/`cbOceanFFT` field mapping** — the XML→struct
   half is complete (§4.1); the per-frame copy into the constant buffers is in the water
   manager's simulation update, which was not located (the manager ctor is `141ec2320`, the
   FFT object is `watermgr+0x4680`, but no update entry point was identified).
6. **Texture-descriptor field order** for `device->vtbl[0xa8]` (which of `0x70/0x70` and
   `0x200/0x80` is width vs height vs mips). Literals are exact; the mapping is not.
7. **`ShadowInfo0/1` and `ShadowSDSMTempBuffer` formats** — the descriptors carry
   `0x0/0xf` and `_DAT_14550e550 = {0,0}` (`0x14550e550`); no `EFormat` index is derivable.
8. **The 9 matrices at `shadowmgr+0x238`** are initialised from the 64-byte constant block at
   `0x145e64e90` (assumed identity, **not** dumped/verified). The split scheme is therefore only
   known through `cbShadow` (6 matrices) and the cascade count state machine.
9. **`141ea0830`** (called by `Update` before the mask is built) — body recovered, purpose not
   characterised.
10. **`FUN_141e9e9c0`** is a 5-byte thunk (`thunk_FUN_14f9b28a0`); the real body is in
    `.text1` (`0x14f9b28a0`) and was not decompiled.
