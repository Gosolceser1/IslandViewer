# RD3D renderers — concrete method bodies (Anno 1800)

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Decompilation of the **26 concrete renderers** created by
`CRenderEngine::CreateRenderer` (`0x141c3e920`) in `Anno1800.exe`.

| item | value |
|---|---|
| program | `Anno1800.exe` (Anno 1800, project `Anno7`, engine `AnnoEngine`, renderer `rd3d`) |
| Ghidra | 12.2 PUBLIC, project `ghproj_renderers`, `-noanalysis -readOnly` |
| scripts | `Decomp.java`, `Vtables.java`, `Disasm.java` |
| functions decompiled | **291** (every vtable slot target of all 26 vtables, all 70 pass callbacks, constructors/destructors, and 28 pass-implementation helpers) |
| raw output | `RD3D-RENDERERS-DECOMPILED.txt` (one `===== FUNCTION AT <addr> =====` block per function) |

Everything below is read out of those bodies. Class names are **proven** only where a logged
literal or a constructor/vtable chain proves them; all others are written `Renderer<id>`.
No name is inferred from the pass it happens to be bound to.

---

## 0. Method and coverage

1. `Vtables.java` was run once over the 26 renderer vtables from the inventory. Each has
   **21 slots** (0..20); slot 21 is the MSVC Complete Object Locator (non-executable) and was
   excluded. Every executable slot target was collected: 217 unique addresses after removing
   the two ICF-folded stubs (`0x14004ee00`, `0x140068c00`).
2. `Disasm.java 141c39300 141c39900` disassembled the pass-callback thunk block that
   `RegisterPasses` (`0x141c389b0`) installs. This gives the exact **pass → callback →
   renderer method** edge for all 70 registrations (section 4).
3. `Decomp.java` was then run in 17 batches of 16 addresses over the union of (vtable slot
   targets ∪ pass callbacks), plus 4 follow-up batches for constructors and the
   draw/dispatch leaves.
4. Each method was classified from its body: render-target binds, constant-buffer uploads,
   scene-node iteration, and the terminal device call.

Only one address in the whole set had no function: `0x1451fd4e0`, which is the RTTI COL of
vtable `0x1451fd2a0` (renderer `0x06`), not code.

---

## 1. Recovered object model

### 1.1 Renderer base layout

All 26 renderers derive from the base vtable `0x1451fbff8` (`rd3d::CRendererBase`), which each
constructor overwrites with the derived vtable. The base part used by every renderer is:

| offset | type | meaning |
|---:|---|---|
| `+0x00` | vptr | derived vtable |
| `+0x08` | `void**` | **child vector begin** (per-pass render contexts) |
| `+0x10` | `void**` | child vector end |
| `+0x18` | `void**` | child vector capacity |
| `+0x20` | — | resource-owner sub-object (`+0x20` is passed as the allocator/owner tag) |

`CRendererBase` methods that every renderer inherits:

| addr | body | meaning |
|---|---|---|
| `0x141da1a60` | `v = this->vtable[0x90](); if(!v) return 0; push_back(this+8, v); return v;` | **AddChild**: calls the per-class child factory and registers the result |
| `0x141da1ac0` | erase `param_2` from `this+8..+0x10`, then `this->vtable[0x98](this, param_2)` | **RemoveChild** |
| `0x141da1a20` | for each child: `child->vtable[0x18](child)` | child stage A |
| `0x141d89c30` | for each child: `child->vtable[0x20](child)` | child stage B |
| `0x141d8cea0` | for each child: `child->vtable[0x28](child)` | child stage C |
| `0x141d84760` | `child->vtable[0x10](child); child->vtable[0](child, 1);` | **DeleteChild** |

This is the single most important structural result: **a renderer is a container of child
render contexts**, and `RegisterPass` calls `renderer->vtable[0x80]()` (= `AddChild`) once per
registered pass. The value stored in `PassRecord.target` is therefore *not* the renderer but a
freshly created per-pass child object, and every pass callback receives that child as its
`this`. This is why the model pass callbacks write at `this+0x1278..0x12a0` while
`CMiscRenderer` itself is only `0x8e8` bytes: the child is `0x1338` bytes.

### 1.2 Vtable slot semantics

Derived from the base implementations, the constructors/destructors and the engine call sites
(`CRenderEngine::BeginFrame`/`EndFrame`/`RegisterPass`, see `RD3D-RENDER-MAP.md` §6–§8):

| slot | byte | role | evidence |
|---:|---:|---|---|
| 0 | `0x00` | **deleting destructor** `~Class()` | writes derived vptr, then base vptr `0x1451fbff8`, calls base dtor, `operator delete(this, size)` if flag bit 0 |
| 1 | `0x08` | **`IsEnabled()`** | `(engine->+0x304 >> n) & ~(engine->+0x308 >> n) & 1` — per-renderer enable bit (table 1.3) |
| 2 | `0x10` | **`Init()` / load resources** | loads `data/shaders/...`, creates constant buffers, returns 1 |
| 3 | `0x18` | **`Shutdown()`** | releases the objects created by slot 2, then calls slot 13 |
| 4 | `0x20` | "essential resources loaded" gate | `0x14006b010` = `return 1` for most; custom for a few |
| 5,6,7 | `0x28..0x38` | empty virtuals | all point at `0x14004ee00`, a 3-byte `ret` (ICF-folded with `_guard_check_icall`) |
| 8 | `0x40` | EndFrame stage 1 | called on every renderer by `CRenderEngine::EndFrame` |
| 9 | `0x48` | EndFrame stage 2 | ditto |
| 10 | `0x50` | EndFrame stage 3 | ditto |
| 11 | `0x58` | EndFrame stage 4 | base = child stage A (`141da1a20`) |
| 12 | `0x60` | EndFrame stage 5 | base = child stage B (`141d89c30`) |
| 13 | `0x68` | EndFrame stage 6 / per-frame reset | ditto |
| 14 | `0x70` | `return 0` | `0x140068c00` for all 26 |
| 15 | `0x78` | reload / re-init | custom where a renderer has reloadable resources |
| 16 | `0x80` | **AddChild** (pass target factory) | `141da1a60` in all 26 vtables; called by `RegisterPass` |
| 17 | `0x88` | **RemoveChild** | `141da1ac0` |
| 18 | `0x90` | **CreateChild** (per-class factory) | allocates the child object and returns it |
| 19 | `0x98` | **DeleteChild** | `141d84760` |
| 20 | `0xa0` | getter: `return this+0x68` or `this+0x78` | `0x140a512e0` / `0x14020bc40` |

`BeginFrame` also calls renderer slot 7 (`+0x38`) when slot 1 is true — for all 26 renderers
that slot is the empty stub, so renderers do no BeginFrame work.

### 1.3 Per-renderer enable bit (`engine+0x304` / `engine+0x308`)

Slot 1 is a 10-instruction function that returns one bit of the engine's renderer mask. The
bit index is **different for every renderer**, and the same bit `n+8` in `+0x308` disables it:

| id | class | slot 1 | enable bit `n` |
|---:|---|---|---:|
| 0x00 | CMiscRenderer | `141d8bda0` | 7 |
| 0x01 | Renderer<0x01> terrain | `141da4c90` | 1 |
| 0x02 | Renderer<0x02> props | `141d82980` | 0x0c |
| 0x03 | Renderer<0x03> streets | `141da4230` | 2 |
| 0x04 | Renderer<0x04> decals | `141d89970` | 3 |
| 0x05 | **CClothRenderer** | `141d86000` | 8 |
| 0x06 | Renderer<0x06> (empty) | `14006b010` | always 1 |
| 0x07 | Renderer<0x07> SSAO | `14006b010` | always 1 |
| 0x08 | Renderer<0x08> water | `141daa1e0` | 4 |
| 0x09 | Renderer<0x09> inland water | `141d8cd10` | 5 |
| 0x0a | **CParticleRenderer** | `141d95f60` | 6 |
| 0x0b | Renderer<0x0b> sky | `141da2400` | 9 |
| 0x0c | Renderer<0x0c> copy/post | `14006b010` | always 1 |
| 0x0d | Renderer<0x0d> ImGui | `141d0b8f0` | 0 |
| 0x0e | Renderer<0x0e> light | `14006b010` | always 1 |
| 0x0f | Renderer<0x0f> debug | `14006b010` | always 1 |
| 0x10 | Renderer<0x10> ghost | `141d8bda0` | 7 (same gate as misc) |
| 0x11 | **CPhoenixRenderer** | `141d0b8f0` | 0 |
| 0x12 | Renderer<0x12> physics | `141d9e250` | 0x0b |
| 0x13 | Renderer<0x13> borderline | `14006b010` | always 1 |
| 0x14 | Renderer<0x14> arrows/misc | `14006b010` | always 1 |
| 0x15 | Renderer<0x15> environment | `14006b010` | always 1 |
| 0x16 | Renderer<0x16> underwater | `141da71d0` | 0x0d |
| 0x17 | Renderer<0x17> undiscovered | `141da8a00` | 0x0e |
| 0x18 | Renderer<0x18> SDSM | `14006b010` | always 1 |
| 0x19 | Renderer<0x19> distance cluster | `141d8a050` | 0x11 |

Bits 0xa, 0xf, 0x10 and 0x12+ are not used by any renderer. Bit 0x0f of `engine+0x310`
(not `+0x304`) is a global "shadow/reflection sub-pass" gate that several pass callbacks test
before doing work.

### 1.4 Master table

`size` is the renderer allocation; `child` is the per-pass child object allocated by slot 18
(`alloc` / child vtable). "passes" lists the `RegisterPasses` names bound to that renderer.

| id | class | vtable | ctor | size | child alloc / vtable | what it does |
|---:|---|---|---|---:|---|---|
| 0x00 | **CMiscRenderer** | `0x1451fcbe0` | `0x141d93480` | 0x8e8 | 0x1338 / `0x145206438` | models, cutout, decals, SSR, GPU model culling (`model_culler.fx`) |
| 0x01 | `Renderer<0x01>` terrain | `0x1451fc358` | `0x141da4cb0` | 0x1e0 | ? / `0x1451fa2e8` | terrain quadtree/LOD draw, 7 terrain layers |
| 0x02 | `Renderer<0x02>` props | `0x1451fc0f0` | inline | 0xe8 | 0x80f8 / `0x145205638` | props draw + GPU prop culling (`prop_culler.fx`), source of dynamic vegetation |
| 0x03 | `Renderer<0x03>` streets | `0x1451fc400` | inline | 0x68 | ? / `0x1451fa428` | street segments in 6 material buckets |
| 0x04 | `Renderer<0x04>` decals | `0x1451fcc90` | inline | 0xa8 | 0x4040 / `0x1451ec960` | decal batches, before/after streets |
| 0x05 | **CClothRenderer** | `0x1451fd108` | inline | 0xe0 | 0x538 / `0x1451f08b0` | cloth sim (`UpdateClothSimVertexSB`) + 4 draw modes |
| 0x06 | `Renderer<0x06>` | `0x1451fd2a0` | inline | 0x20 | 0x10 / `0x1451f09e8` | empty sentinel, no passes |
| 0x07 | `Renderer<0x07>` SSAO | `0x1451fbd88` | inline | 0x38 | 0x3e8 / `0x1451fa700` | 6-dispatch compute SSAO |
| 0x08 | `Renderer<0x08>` water | `0x1451fb800` | inline | 0xe8 | 0x1f0 / `0x1451f5368` | FFT wave sim, physical waves, ocean surface, water effects |
| 0x09 | `Renderer<0x09>` inland water | `0x1451fc978` | inline | 0x38 | ? / `0x145208be0` | 3 inland-water chunks, SSR + opaque |
| 0x0a | **CParticleRenderer** | `0x1451fcae8` | `0x141d95f80` | 0x1a88 | 0x3100 / `0x145206640` | 4 particle phases (reflection/wave/early/after-transparent) |
| 0x0b | `Renderer<0x0b>` sky | `0x1451fbe50` | inline | 0x140 | 0x10 / `0x1451fa738` | sky dome + atmospheric scattering |
| 0x0c | `Renderer<0x0c>` copy/post | `0x1451fc600` | inline | 0x138 | 0x198 / `0x145206370` | copy, read-only depth bind/unbind, post effects |
| 0x0d | `Renderer<0x0d>` ImGui | `0x1451fca20` | inline | 0x30 | ? / `0x145208e00` | ImGui draw |
| 0x0e | `Renderer<0x0e>` light | `0x1451fc890` | inline | 0x178 | 0x1268 / `0x145208c28` | point/spot/quad/projector light volumes, lens flares, SSR source copy |
| 0x0f | `Renderer<0x0f>` debug | `0x1451fcd60` | `0x141d887f0` | 0x150 | 0x1a08 / `0x1451ec580` | debug lines/overlays (constants_debug) |
| 0x10 | `Renderer<0x10>` ghost | `0x1451fce28` | inline | 0x1c0 | 0x128 / `0x145208cd8` | ghost/hologram shadows, opaque, transparent |
| 0x11 | **CPhoenixRenderer** | `0x1451fc4f0` | `0x141d99810` | 0x440 | 0xc00 / `0x145206608` | Phoenix sprite/UI renderer + `PHOENIXDUMP` |
| 0x12 | `Renderer<0x12>` physics | `0x1451fc6d8` | inline | 0x80 | ? / `0x145206338` | physics debug geometry (3 modes) |
| 0x13 | `Renderer<0x13>` borderline | `0x1451fd1d8` | inline | 0xf8 | 0x350 / `0x1451f0980` | border lines / intersecting circles |
| 0x14 | `Renderer<0x14>` arrows/misc | `0x1451fc7c8` | `0x141d90530` | 0x200 | 0x1d38 / `0x145206ab0` | arrows, build grid, terrain lines, misc |
| 0x15 | `Renderer<0x15>` environment | `0x1451fd010` | inline | 0xa0 | 0x61b8 / `0x145209230` | fog/scattering volumes, snow, rain, debris, cloud layer |
| 0x16 | `Renderer<0x16>` underwater | `0x1451fc290` | inline | 0xe8 | 0x2068 / `0x1451fa240` | underwater volume |
| 0x17 | `Renderer<0x17>` undiscovered | `0x1451fc1a0` | inline | 0x40b0 | 0x2040 / `0x1451fa1d8` | undiscovered-map + blur |
| 0x18 | `Renderer<0x18>` SDSM | `0x1451fbf50` | inline | 0xc0 | 0xb0 / `0x1451fa6c8` | shadow-map screen-space analysis (5 compute dispatches), copy depth |
| 0x19 | `Renderer<0x19>` distance cluster | `0x1451fcef0` | inline | 0x50 | ? / `0x1451ebfb0` | distance-cluster atlas |

`?` = the factory calls `FUN_1443d5968()` with no immediate visible in the decompilation, so the
allocation size could not be read (see NOT FOUND).

---

## 2. GPU command vocabulary used by the renderers

The renderers never touch D3D directly; they go through a context object obtained as
`ctx = *(*(TLS + 0x1560) + 0x28)`. The same offsets appear in every renderer, so they can be
named from the argument shapes:

| call | shape observed | example |
|---|---|---|
| `ctx->vtable[0xa8]` | `(count, start, baseVertex, x)` | `141dcbe40`: `(6*n, 6*first, ibSize/stride, 0)` |
| `ctx->vtable[0xb0]` | `(count, 0, start, base, instances, 0)` | `141ccc3e0`, `141df23b0` |
| `ctx->vtable[0x98]` | `(count, start)` | `141ccc760`, `141ed1380` |
| `ctx->vtable[0xa0]` | `(count, start, base, ...)` | `141e496a0` |
| `ctx->vtable[0xc8]` (200) | `(groupsX, groupsY, groupsZ)` — compute dispatch | `141dc4680`: `((w+15)>>4, (h+15)>>4, 1)` |
| `ctx->vtable[0x140]` (320) | `(dst, src, 0, ...)` — resource copy | `141ee68f0`, `141ee6030` |
| `ctx->vtable[0x148]` | `(dst, ..., src, ...)` — sub-region copy | `141ee6030` |
| `ctx->vtable[0x150]` | `(..., 1)` — indirect/instanced execute | `141d1a460`, `141ee6030` |
| `ctx->vtable[0x178]` | `(view, slot, 0xffffffff, value)` — UAV clear | `141dc1350`, `141dc28d0`, `141e4aa90` |
| `ctx->vtable[0x190]` (400) | `(resource, slot, 0xffffffff)` — UAV/SRV set | `141d944d0`, `141dc1350` |
| target object `->vtable[0x10]` | `(texture, slot, mip, 0xff, flags)` — bind SRV/RTV | everywhere |
| target object `->vtable[0x50]` | `(slot)` — set render target | `141dcbe40` |
| target object `->vtable[0x98]` | `(count, start)` — draw from a bound geometry object | `141ccc760` |
| constant block `+0x48/+0x38/+0x40/+0x50` | `(data,size)` then `commit` | `141de4da0`, `141dcbe40` |

`FUN_141cdd150(scene, pass)` / `FUN_141cdd240(...)` / `FUN_141cdd310()` / `FUN_141cdd200()` are
the per-pass draw-list cursor: `cdd150` returns the number of batches, `cdd240` selects the next
one, `cdd310` closes it, `cdd200` ends the list. Almost every draw loop is
`n = cdd150(...); for(i=0;i<n;i++){ if(cdd240(...)) { ...; ctx->draw(...); cdd310(); } } cdd200();`.

---

## 3. Pass graph — all 70 registrations

`RegisterPasses` (`0x141c389b0`) calls `CRenderEngine::RegisterPass`
(`0x141c3d9f0(engine, passId, rendererId, callback, name)`). The callbacks live in the thunk
block `0x141c39320..0x141c398d0`; a thunk either jumps straight to a renderer method or sets up
1–3 arguments and tail-jumps. The table below is the complete graph, read from the disassembly
of that block (not from the names, which are only labels).

| pass | name | rnd | callback | target method / effect |
|---:|---|---:|---|---|
| 0x0e | Dynamic vegetation generation | 0x02 | `0x14004ee00` | **empty stub — no work** (vegetation is produced by the prop culler) |
| 0x0b | Terrain (Z Pre-Pass) | 0x01 | `141c39320` | `141de4180` → `141de4c10(t,2,6)(t,0,5)(t,1,5)` |
| 0x0b | Streets (Z Pre-Pass) | 0x03 | `141c39330` | `141dcb800(t, 1)` |
| 0x0b | Decals (Z Pre-Pass) | 0x04 | `141c39340` | `141ccdf00` |
| 0x0b | CutOut (Z Pre-Pass) | 0x00 | `141c39350` | `141ed5410` (mode `(e+0x310>>1)&1`, mask `0x40`) |
| 0x0b | Model (Z Pre-Pass) | 0x00 | `141c39360` | `141ed5e10` (mode 5, mask `0x100`) |
| 0x0b | Props (Z Pre-Pass) | 0x02 | `141c39370` | `141f07ce0` (mask 8) |
| 0x0d | SDSM Screen-Space Analysis | 0x18 | `141c39380` | `141dc1350` (5 dispatches) |
| 0x09 | Wave Particles | 0x0a | `141c39390` | `141edfa10(t, 1)` |
| 0x0a | Model SSR (Z Pre-Pass) | 0x00 | `141c393a0` | `141ed6170` (mode 3, mask `0x400`) |
| 0x0a | Model SSR | 0x00 | `141c393b0` | `141ed5fd0` (mode 2, mask `0x200`) |
| 0x0a | Inland Water SSR | 0x09 | `141c393c0` | `141e42360` → `141e42910(t,i,4)` for 3 chunks |
| 0x12 | Water FFT simulation | 0x08 | `141c393d0` | `141d1a1b0` (3 cascades × dispatch 16×16×1) |
| 0x12 | Physical waves simulation | 0x08 | `141c393e0` | `141ec5540` (dispatch 16×16×1) |
| 0x12 | SSAO | 0x07 | `141c393f0` | `141dc28d0` (6 dispatch groups) |
| 4–7 | Terrain Shadow | 0x01 | `141c39400` | `141de4c10(t,6,4)(t,5,3)` if `t+0x10 != 0` |
| 4–7 | CutOut Shadow | 0x00 | `141c39450` | `141ed55c0` (mode 2, mask `0x80`) |
| 4–7 | Cloth Shadow | 0x05 | `141c39460` | `141c826d0` → `141cefe50(ctx,2,0x10,t)` |
| 4–7 | Physics Shadow | 0x12 | `141c39470` | `141ee2ea0` → `141ee2ff0(t,2)` |
| 4–7 | Ghost Shadows | 0x10 | `141c39480` | `141e3b250(t,0xe)(t,3)(t,0x13)` |
| 4–7 | Model Shadow | 0x00 | `141c394c0` | `141ed5290` (cascade-indexed, mode 4) |
| 4–7 | Props Shadow | 0x02 | `141c394d0` | `141f07920` (mask 0x20/0x80) |
| 0x08 | Model Reflection | 0x00 | `141c394e0` | `141ed5910` (mode 1, mask `0x10`) |
| 0x08 | Prop Reflection | 0x02 | `141c394f0` | `141f07c40` (mask `0x20`) |
| 0x08 | Terrain Reflection | 0x01 | `141c39500` | `141de4c10(t,3,7)(t,4,8)` |
| 0x08 | Cloth Reflection | 0x05 | `141c39530` | `141c82610` → `141cefe50(ctx,8,...)` |
| 0x08 | Particle Reflection | 0x0a | `141c39540` | `141edfa10(t, 0)` |
| 0x02 | Terrain | 0x01 | `141c39550` | `141de4c10(t,2,2)(t,0,0)(t,1,1)` |
| 0x02 | Decals before Streets | 0x04 | `141c39590` | `141ccdd80` → `141cf1f60(m,1,...)` |
| 0x02 | Streets | 0x03 | `141c395a0` | `141dcb800(t, 2)` |
| 0x02 | Decals after Streets | 0x04 | `141c395b0` | `141ccde40` → `141cf1f60(m,2,...)` |
| 0x02 | Debug | 0x0f | `141c395c0` | `141ccc3e0(t,0); 141ccc760(t,0)` |
| 0x02 | Models | 0x00 | `141c395e0` | `141ed5760` (mode 0/6, mask 1) |
| 0x02 | Props | 0x02 | `141c395f0` | `141f07a90` (mask 2) |
| 0x02 | Cloth | 0x05 | `141c39600` | `141c82490` → `141cefe50(ctx,1,...)` |
| 0x02 | Distance Cluster | 0x19 | `141c39610` | `141cd48a0` |
| 0x02 | Underwater | 0x16 | `141c39620` | `141def770` |
| 0x02 | Physics | 0x12 | `141c39630` | `141ee2f10` → `141ee2ff0(t,1)` |
| 0x02 | Opaque Ghost Effects | 0x10 | `141c39640` | `141e3b250(t,0xd)(t,2)` |
| 0x02 | Sky (after opaque) | 0x0b | `141c39680` | `141dc2670` |
| 0x02 | Transparent Models before Water | 0x00 | `141c39690` | `141ed5ab0` (+0x1280=1, mask 4) |
| 0x02 | Early Particles | 0x0a | `141c396a0` | `141edfa10(t, 2)` |
| 0x02 | Opaque Arrows | 0x14 | `141c396b0` | `141ed1380; 141ed0cd0; 141ed1000` |
| 0x02 | Copy Default | 0x0c | `141c396e0` | `141ee68f0` |
| 0x10 | Ocean water rendering | 0x08 | `141c396f0` | `141d1a460` |
| 0x03 | Render Inland Waters | 0x09 | `141c39700` | `141e42270` → `141e42910(t,i,{1,2,3})` |
| 0x03 | Transparent Models | 0x00 | `141c39710` | `141ed5c60` (+0x1280=1, mask 8) |
| 0x03 | Transparent Props | 0x02 | `141c39720` | `141f07b30` (mask 4 then 0x10) |
| 0x03 | Transparent Cloth | 0x05 | `141c39730` | `141c82550` → `141cefe50(ctx,4,...)` |
| 0x03 | Transparent Physics | 0x12 | `141c39740` | `141ee2f80` → `141ee2ff0(t,8)` |
| 0x03 | Transparent Light Volumes | 0x0e | `141c39750` | `141e49170` |
| 0x03 | Bind ReadOnly Depth | 0x0c | `141c39760` | `141ee6af0` |
| 0x03 | Render Water Effects | 0x08 | `141c39770` | `141d1ba30` |
| 0x03 | Transparent Environment | 0x15 | `141c39780` | `141e32790` |
| 0x03 | Particles After Transparent | 0x0a | `141c39790` | `141edfa10(t, 3)` |
| 0x03 | Unbind ReadOnly Depth | 0x0c | `141c397a0` | `141d9ee30` |
| 0x03 | Ghost Transparent | 0x10 | `141c397b0` | `141e3b140` → `141e3b250` × 18 categories |
| 0x03 | Misc (Arrows etc.) | 0x14 | `141c397c0` | `141ecf6c0` |
| 0x03 | Transparent Debug | 0x0f | `141c397d0` | `141ccc3e0(t,1); 141ccc760(t,1); 141ccd200` |
| 0x03 | BorderLine | 0x13 | `141c39800` | `141c74a10` |
| 0x03 | Undiscovered | 0x17 | `141c39810` | `141df23b0` |
| 0x03 | Light Lens-Flares | 0x0e | `141c39820` | `141e496a0` |
| 0x03 | CloudLayer, Rain & Snow etc. | 0x15 | `141c39830` | `141e33860; 141e33e60; 141e34290; 141e34820` |
| 0x01 | Post Effects | 0x0c | `141c39880` | `141ee6030` |
| 0x01 | Phoenix | 0x11 | `141c39890` | `141ee0ae0` |
| 0x01 | ImGui | 0x0d | `141c398a0` | `141e3d590` |
| 0x01 | ImGui | 0x0d | `0x14004ee00` | empty stub |
| 0x01 | Post-GUI Post Effects | 0x0c | `141c398b0` | `141ee66a0` |
| 0x01 | Copy Depth After Transparent | 0x18 | `141c398c0` | `141dc1d30` (1 dispatch) |
| 0x01 | Copy SSR Source Targets | 0x0e | `141c398d0` | `141e4aa90` |

---

## 4. Per-renderer method bodies

Each section lists the renderer's slots and then the pass callbacks with their exact calls,
constants and render targets. Full C for every address is in
`RD3D-RENDERERS-DECOMPILED.txt`.

### 0x00 — CMiscRenderer (vtable `0x1451fcbe0`, ctor `0x141d93480`, 0x8e8 bytes)

Name proven by the allocation tag `"rd3d::CMiscRenderer::UpdateDecalOutlines"` in
`FUN_141d92a40` (body `0x141d92a40..0x141d9347d`, immediately before the ctor `0x141d93480`);
the ctor writes `0x1451fcbe0`. This is the model/decal/SSR workhorse.

| slot | addr | body |
|---:|---|---|
| 0 | `141d93670` | deleting dtor (releases the base sub-objects, `operator delete(this,0x8e8)`) |
| 1 | `141d8bda0` | `IsEnabled` = bit 7 of `engine+0x304` and not bit 15 of `+0x308` |
| 2 | `141d93740` | `Init` (see below) |
| 3 | `141d93c90` | `Shutdown`: frees the 7-target group, walks the maps at `+0xd8`/`+0x200`, releases GPU buffers `+0x8c0..+0x8d8`, calls slot 13 |
| 4 | `141d93f50` | ready gate: `this+0xa8` and `this+0x8b8` non-null with `+0x151` set and `this+0x8e0 != 0` |
| 8 | `141d94110` | per-frame instance/LOD upload for the GPU culler |
| 9 | `0x14004ee00` | empty |
| 10 | `141d94490` | trivial |
| 11 | `141d944d0` | binds the damage texture (`this+0xe8`) and updates the culler's instance buffer |
| 12 | `141d946b0` | trivial |
| 13 | `141d93f90` | per-frame reset: clears every child's `+0x40` vector, `+0x70`/`+0x88` lists, `+0xc0` state, zeroes `+0x210..+0x8a8` |
| 15 | `0x140068c00` | `return 0` |
| 18 | `141d947b0` | allocates **0x1338** bytes, child vtable `0x145206438` (a ModelRenderContext) |
| 20 | `141d948f0` | getter |

**Init (`141d93740`)**

```c
uVar4 = FUN_1400c9920(DAT_1462bc210, 7, 0xffffffff);   // allocate a 7-target group
*(undefined4 *)(this + 0x60) = uVar4;
auStack_b8[0..0x11] = {4,5,8,8,0x800,0x140,0x100,0x10,0x400,0x600,0x10,0x82,
                       0x20,0x80,0x40,0x80,0x80,0x80};   // target-format/size table
FUN_141e0a460(this, auStack_b8);                       // build target descriptors
... builds 0xb vectors at this+0x100 ...
FUN_141d94b90(this, this + 0xa8);
FUN_140051850(path, L"data/graphics/effects/damage/damage_interior_diff.psd");
tex = FUN_141ebca50(DAT_1462bc750, path, &desc, 0);     // damage overlay texture
this->vtable[0x10]... bind tex to target 0
FUN_141e08cc0(&defs, 0, "MODEL_CULLER_THREAD_GROUPS_X", &0x200);
FUN_140051850(path, L"data/shaders/fx/model_culler.fx");
FUN_141e9b9b0(DAT_1462bc728, this + 0x8b8, path, &defs, ..., this + 0x68, 0);  // compute PSO
FUN_141d94d10(this, 0);
return 1;
```

So CMiscRenderer owns a **GPU model-culling compute pipeline** (`model_culler.fx`,
`MODEL_CULLER_THREAD_GROUPS_X = 0x200`), a damage-overlay texture, and a 7-slot render-target
group. `slot 8` (`141d94110`) feeds it: it uploads instance ranges with
`FUN_1400ca070(DAT_1462bc210, group, this+0x20, (count<<32)|first, 0)` in chunks of
`(this+0x38 - this+0x30)/0x14` items, builds a GPU buffer of `(this+0x98-this+0x90)/0x30`
records via `ctx->vtable[0xa8]`, caches it in `this+0x1b` (map) and stores the handle at
`this+0x1d`. `slot 11` (`141d944d0`) then binds the damage texture to target 0 and, when the
device is variant 1/2 and engine flag `+0xe4 & 0x40` is clear, calls `FUN_141d959f0` (culler
dispatch).

**Pass callbacks** (all operate on the 0x1338-byte child; `this+0x1278` = draw mode,
`this+0x1280` = transparent stage, `this+0x1290/+0x1298/+0x12a0` = per-view constant block):

| pass | addr | mode / mask and exact call |
|---|---|---|
| CutOut (Z Pre-Pass) | `141ed5410` | mode `(engine+0x310>>1)&1`, `FUN_141f1dff0(ctx, 0x40, viewMask, this, &LAB_141ed6ba0)` |
| Model (Z Pre-Pass) | `141ed5e10` | mode 5, mask `0x100` |
| CutOut Shadow | `141ed55c0` | mode 2, mask `0x80` |
| Model Shadow | `141ed5290` | computes cascade `i = (DAT_1462bc718+0x550 - +0x548)/0x30 - 1`; only if the TLS view's cascade id `== i+4`; sets mode 4 and calls `FUN_141f1e400(this, entry[0], entry[1], entry+2)` for each 0x48-byte entry of `this+0x1320` |
| Model Reflection | `141ed5910` | mode 1, mask `0x10` |
| Model SSR (Z Pre-Pass) | `141ed6170` | mode 3, mask `0x400` |
| Model SSR | `141ed5fd0` | mode 2, mask `0x200` |
| Models | `141ed5760` | mode `(engine+0x310>>5)&1 ? 6 : 0`, mask 1 |
| Transparent Models before Water | `141ed5ab0` | same mode, `this+0x1280 = 1`, mask 4 |
| Transparent Models | `141ed5c60` | same mode, `this+0x1280 = 1`, mask 8 |

Verbatim shape of the common prologue (from `141ed5e10`):

```c
if ((*(ulonglong *)(DAT_1462d7748 + 0x310) >> 0xf & 1) != 0) return;   // global sub-pass gate
*(undefined4 *)(this + 0x1280) = 0;
*(undefined4 *)(this + 0x1278) = 5;                                    // mode
cVar3 = (*(int *)(engine + 8) - 1U < 2) && ((*(byte *)(engine + 0xe4) & 0x40) == 0);
*(char *)(this + 0x1288) = cVar3;                                      // "split-screen" flag
... pick constant-buffer slice DAT_1462bc6b0 + 0x564 + viewIndex*4 ...
FUN_141f1dff0(DAT_1462bc6b0, 0x100, viewMask, this, &LAB_141ed6ba0);   // category mask 0x100
FUN_141d95500(this + 0x1270);                                          // release the bound targets
```

`FUN_141f1dff0(scene, categoryMask, viewMask, child, drawFn)` is the model dispatcher: it walks
`scene->+0x30..+0x38` (per-view list), matches `entry->+4 & categoryMask` and
`entry->+8 == view`, then for every node in `scene->+0x48` map calls
`drawFn(child, node+8, node+4, view)` (`LAB_141ed6ba0` is that draw function).

### 0x01 — `Renderer<0x01>` terrain (vtable `0x1451fc358`, ctor `0x141da4cb0`, 0x1e0 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da4e50` | deleting dtor (releases 8 sub-objects) |
| 1 | `141da4c90` | `IsEnabled` = bit 1 |
| 2 | `141da4f80` | `Init` (see below) |
| 3 | `141da5010` | `Shutdown`: unregisters `+0x1a0/+0x188/+0x190/+0x198` from their managers, then slot 13 |
| 4 | `0x14006b010` | ready |
| 9 | `141da5590` | visibility/culling update |
| 11 | `141da1a20` | children stage A |
| 12 | `141d89c30` | children stage B |
| 13 | `141da5210` | per-frame reset + priority-queue rebuild |
| 15 | `141da5770` | reload: if `DAT_1462bc5e8+0x1b0 & 0x20`, re-run `141da5990(this,i)` for i=0..2 |
| 18 | `141da6340` | allocates a terrain node (vtable `0x1451fa2e8`), zeroes its 0x21-qword state and calls its `vtable[1]` |
| 20 | `0x145670210` | RTTI COL (not code) |

**Init (`141da4f80`)**

```c
FUN_140051850(path, L"data/shaders/include/constants_terrain.fxh");
FUN_141e9b9b0(DAT_1462bc728, this + 0x1a0, path, 0, &DAT_14504cb43, 0, this + 0x20, 0);
for (i = 0; i < 3; i++) FUN_141da5990(this, i);     // 3 terrain material/shader variants
return 1;
```

`141da5990` is the terrain material builder; its literals are the terrain feature switches:
`TERRAIN_BAKED_TEX_SIZE`, `DIFFUSE_ENABLED`, `BUMP_ENABLED`, `NORMAL_ENABLED`,
`PARALLAX_ENABLED`, `SELF_SHADOWING_ENABLED`, `TINT_MAP_ENABLED`, `GRIT_ENABLED`,
`CAVITY_MAP_ENBLED`, `DISABLE_CLUSTERED_SHADING`, `SHOW_WIREFRAME`, `SHOW_TERRAIN_SLOPES`,
`SHOW_TERRAIN_ELEVATION`, `USE_FACE_NORMALS`.

**`slot 9` `141da5590` — culling**: requires `DAT_1462bc740+8` (view) with `+0x80` and
`FUN_141dcd350()` (frustum test); then walks `this+0xb8..+0xc0` (visible terrain nodes) and calls
`FUN_141ddf4c0` per node, then `this+0xd0..+0xd8` and for each node
`FUN_141de5840(view, node, 0x1bfffff < (node->+0x2c & 0x3c00000))` and
`FUN_141dcfe00(node->ctx+0x4c0, &out, node, &a, &b, 0)`, setting/clearing bit `0x20000000` in
`node+0x2c` from the result. This is a screen-space-error / LOD selection pass.

**`slot 13` `141da5210`**: clears each child's `+0x40` list, clears bit `0x10000000` on
`this+0x100` nodes, empties `+0xe8/+0xf0`, then for each of 7 map entries at `this+0x118`
clears the `+0x28` list and finally re-inserts the surviving nodes into the priority queue at
`this+0x98` using comparator `*(this+0xb0)`; resets `+0x1ac..+0x1d8`.

**Pass callbacks** — terrain draws in *layers*: `FUN_141de4c10(this, layer, pass)` binds four
targets from `DAT_1462bc758+0x50/0x58/0x60/0x68` to `this+0x90/+0x98/+0xa0/+0xa8`, then walks
the `std::map` at `DAT_1462bc670 + layer*0x10 + 0x118` and calls
`FUN_141de4da0(this, node, node+5, layer, pass)` for every non-empty node.

| pass | addr | exact layers/passes |
|---|---|---|
| Terrain (Z Pre-Pass) | `141de4180` | if `engine+0x310` bit 15 clear: `(2,6) (0,5) (1,5)` |
| Terrain Shadow | `141c39400` | if `this+0x10 != 0`: `(6,4) (5,3)` |
| Terrain Reflection | `141c39500` | `(3,7) (4,8)` |
| Terrain | `141c39550` | `(2,2) (0,0) (1,1)` |

`FUN_141de4da0` is the per-node draw. It uploads a 0x50-byte block at `this+0x30`
(light direction `DAT_1462bc670+0x38`, view matrix `node+0xb0`, terrain scale `node+0xa4/0xa8`,
splat weights `node+0x51c/0x528`, `DAT_14550d700`), then per patch: binds
`this+0xb0/+0xc0/+0xc8` (albedo/normal/height or similar) and `this+0x20/+0x28`, writes a
0x3c-byte per-patch block at `this+0xd0/+0xe0..+0x108` (layer index, blend weights, UV scale
`node+0x80+((char)node[1]*3 + node[9])*4`, `node+0x98+...`), and issues
`ctx->vtable[0xa8](ctx, ibCount, 0, baseVertex, 0)` per index batch.

### 0x02 — `Renderer<0x02>` props (vtable `0x1451fc0f0`, ctor inline, 0xe8 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da04c0` | deleting dtor |
| 1 | `141d82980` | `IsEnabled` = bit 0x0c |
| 2 | `141da0540` | `Init`: `data/shaders/include/constants_prop.fxh` + `data/shaders/fx/prop_culler.fx`, define `PROP_CULLER_THREAD_GROUPS_X` |
| 3 | `141da0750` | `Shutdown` |
| 4 | `141da08d0` | ready gate (`+0x70`, `+0xb8`, `+0xe0`) |
| 8 | `141da0910` | instance upload: `FUN_1400ca070` ×2 + `FUN_141cecd10` |
| 10 | `141da0ad0` | binds `this+0xd0` into target `this+0xe0` slot 3 |
| 11 | `141e083f0` | sets `this+0x64 = 1` and calls `FUN_1400c9fe0(manager, this+0x60)` |
| 12 | `141d89c30` | children stage B |
| 13 | `141da0b10` | reset + `FUN_141e065a0` |
| 15 | `141da0c80` | reload (`FUN_141da0f10`) |
| 18 | `141da0cb0` | allocates **0x80f8** bytes, child vtable `0x145205638` |
| 20 | `14020bc40` | `return this+0x78` |

Pass callbacks go through `FUN_141f1ffb0(ctx, categoryMask, viewMask, child, FUN_141f08440)`:
Props Z = `141f07ce0` (mask 8), Prop Reflection = `141f07c40` (mask `0x20`), Props =
`141f07a90` (mask 2), Transparent Props = `141f07b30` (mask 4 then `0x10`). Prop Shadow
(`141f07920`) is cascade-indexed exactly like Model Shadow: it checks
`this+0x8090 != 0`, `FUN_141f087a0(this)`, `iVar5 == cascade+4`, then calls
`FUN_141f20550(this, entry[0], entry[1], view, entry+2)` for each 0xb-qword entry of
`this+0x80e0`.

`FUN_141f1ffb0` is the prop counterpart of the model dispatcher: it matches
`*(scene+0x28) & viewMask`, scans the 0x14-stride table at `scene+0x30..+0x38` for
`(entry+4 & viewMask) && entry+8 == view`, then walks the map bucket and calls the draw
function for each node with a non-empty list at `+0x30..+0x38`.

**Vegetation**: the `Dynamic vegetation generation` pass is registered with the empty stub
`0x14004ee00`, so the pass itself does nothing. Vegetation is produced by this renderer's GPU
prop culler (`prop_culler.fx`) from the prop instance stream.

### 0x03 — `Renderer<0x03>` streets (vtable `0x1451fc400`, ctor inline, 0x68 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da4350` | deleting dtor |
| 1 | `141da4230` | `IsEnabled` = bit 2 |
| 2 | `141da43d0` | `Init`: loads `data/shaders/fx/street.fx` into `this+0x28`, owner tag `this+0x20` |
| 3 | `141da4440` | `Shutdown`: calls slot 13 and unregisters `this+0x28` |
| 4 | `0x14006b010` | ready |
| 12 | `141da44c0` | street visibility/LOD update: per node computes `fade = (limit - node+0x54)/node+0x58` for material modes 2/3/5 into `node+0x60`, then submits via `FUN_141dc5040(this, this+0x48, count, ...)` |
| 13 | `141da49a0` | reset |
| 18 | `141da49f0` | allocates a child with vtable `0x1451fa428` |
| 20 | `0x14566f6f8` | RTTI COL |

Both passes call the same method with a mode: Streets Z = `141dcb800(this, 1)`, Streets =
`141dcb800(this, 2)`.

`141dcb800` collects street segments into **6 buckets** at `this+0x48/+0x60/+0x78/+0x90/+0xa8/+0xc0`
(keyed by material class `node+0x50`, cutout bits, and LOD), then calls
`FUN_141dcbe40(this, mode, bucketId, list, node)` for each non-empty bucket
(ids 0,1,3,4,6,5).

`141dcbe40` is the street submit:
- selects the pipeline variant by bucket (`switch(param_3)`: 0/1/3 bind `node+0x78`, 4 binds
  `node+0x80`, 5 binds `node+0x90`, 6 binds `node+0x78` then sets `param_3 = node[0x5c]+6`);
- writes per-batch constants at `this+0x20..+0x40` (texture index, UV scale, fade);
- for bucket 3 computes LOD fade `clamp((DAT_14550dd90 - dist)/DAT_14550dce0, 0, 1)` and
  `clamp((DAT_14550dde8 - dist)/DAT_14550dd78, 0, 1)`;
- per segment: binds `node+0x70` (and `node+0x88`), uploads a 0x24/0x40-byte constant block via
  `+0x48/+0x38/+0x40/+0x50`, then
  `ctx->vtable[0xa8](ctx, 6*countA, 6*countB, ibSize/ibStride, 0)`.

### 0x04 — `Renderer<0x04>` decals (vtable `0x1451fcc90`, ctor inline, 0xa8 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d89990` | deleting dtor |
| 1 | `141d89970` | `IsEnabled` = bit 3 |
| 2 | `141d89a10` | `Init`: `data/shaders/include/constants_decal.fxh` |
| 3 | `141d89ad0` | `Shutdown` |
| 8 | `141d89b60` | `FUN_1400ca070` instance upload |
| 13 | `141d89c70` | reset (`FUN_1400c9fe0` + clear lists) |
| 18 | `141d89dc0` | allocates **0x4040** bytes, child vtable `0x1451ec960` |
| 20 | `14020bc40` | `return this+0x78` |

Passes: Decals Z = `141ccdf00`, Decals before Streets = `141ccdd80`,
Decals after Streets = `141ccde40`. All three call
`FUN_141cf1f60(manager, slot, viewMask, this)` with slot 8 (Z), 1 (before), 2 (after); the Z
variant also issues slot `0x10` when `engine+0x310` bit 15 is clear.

### 0x05 — **CClothRenderer** (vtable `0x1451fd108`, ctor inline, 0xe0 bytes)

**Correction to the inventory**: the `"rd3d::CClothRenderer::UpdateClothSimVertexSB"` literal
lives in `FUN_141d87840`, and the only vtable edge into it is renderer **0x05** slot 9
(`141d866a0` = `thunk_FUN_141d87840`). Renderer 0x0f never calls it. Renderer 0x05 is therefore
CClothRenderer, not 0x0f (see section 6).

| slot | addr | body |
|---:|---|---|
| 0 | `141d86020` | deleting dtor |
| 1 | `141d86000` | `IsEnabled` = bit 8 |
| 2 | `141d860b0` | `Init`: `data/shaders/include/constants_cloth.fxh` |
| 3 | `141d861b0` | `Shutdown` |
| 8 | `141d863b0` | cloth simulation step: `FUN_141c91530`, `FUN_141d88020`, `FUN_141d88420`, `FUN_141e51d70`, `FUN_1443fce20` |
| 9 | `141d866a0` → `141d87840` | `CClothRenderer::UpdateClothSimVertexSB` (writes sim vertices to a structured buffer) |
| 10 | `141d866b0` → `141d86740` | second sim stage |
| 13 | `141d86290` | reset |
| 18 | `141d866c0` | allocates **0x538** bytes, child vtable `0x1451f08b0` |
| 20 | `14020bc40` | `return this+0x78` |

Passes all go through `FUN_141cefe50(ctx, mode, extra, child)`:
Cloth Shadow `141c826d0` → `(2, 0x10)`; Cloth Reflection `141c82610` → `(8, ...)`;
Cloth `141c82490` → `(1, ...)`; Transparent Cloth `141c82550` → `(4, ...)`.

### 0x06 — `Renderer<0x06>` (vtable `0x1451fd2a0`, ctor inline, 0x20 bytes)

Empty sentinel: no passes are registered against id 6.

| slot | addr | body |
|---:|---|---|
| 0 | `141d846a0` | deleting dtor |
| 1,2,4 | `0x14006b010` | `return 1` |
| 3 | `141d84700` | calls slot 13 and returns |
| 11/12/13 | `141da1a20` / `141d89c30` / `141d8cea0` | base child stages |
| 18 | `141d84710` | allocates **0x10** bytes, child vtable `0x1451f09e8` |
| 19 | `141d84760` | DeleteChild |

### 0x07 — `Renderer<0x07>` SSAO (vtable `0x1451fbd88`, ctor inline, 0x38 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da3c00` | deleting dtor |
| 1 | `0x14006b010` | `return 1` (the SSAO pass tests its own bit, see below) |
| 2 | `141da3c70` | `Init`: `data/shaders/include/constants_ssao.fxh` |
| 3 | `141da3cf0` | `Shutdown` |
| 4 | `141da3dc0` | ready gate (`+0x28`, `+0x30`) |
| 11/12/13 | `141da1a20` / `141d89c30` / `141d8cea0` | base child stages |
| 15 | `141da3df0` | reload: `FUN_141da3ee0` + `FUN_141dc3db0` |
| 18 | `141da3e50` | allocates **0x3e8** bytes, child vtable `0x1451fa700` |

`141dc28d0` (pass 0x12 "SSAO") is a 6-group compute chain:

```c
if (*(char *)(DAT_1462bc5e8 + 0x124) == '\0') return;               // SSAO enabled
if ((~(engine->+0x308 >> 0x10) & engine->+0x306 & 1) == 0) return;  // per-view bit
if (!scene || !this->+0x10 || !this->+0xf8) return;
if (!this+0x20..0x40 || !this+0x48..0x98) return;
// 5 UAV/SRV clears
ctx->vtable[0x180](ctx, this+0x20..0x40, 5, -1, 0);
FUN_141dc4120(this);                                                 // rebuild constants
bind this+0x48 (depth), this+0x20 (slot 1)
FUN_141dc4680(this, scene, 0, w, h);                                 // group 0: downsample depth
bind this+0x28 (depth), then 8 RTVs this+0x50..0x88 (slices -2..+5)
FUN_141dc4680(this, scene, 1, w+3>>2, h);                            // group 1
... groups 2 (16 slices of this+0x90), 3, 4, 5 ...
```

`FUN_141dc4680(scene, mode, w, h)` walks the pass draw list (`FUN_141cdd150` /
`FUN_141cdd240`), and for each item calls
`ctx->vtable[0xc8](ctx, (w+15)>>4, (h+15)>>4, 1)` — i.e. a 16×16-threadgroup compute dispatch.
So SSAO = 6 dispatch groups over 16 depth slices plus a final blur/combine.

### 0x08 — `Renderer<0x08>` water (vtable `0x1451fb800`, ctor inline, 0xe8 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141daa200` | deleting dtor |
| 1 | `141daa1e0` | `IsEnabled` = bit 4 |
| 2 | `141daa270` | `Init`: `data/shaders/include/constants_water.fxh`, `data/shaders/fx/water_effects.fx`, defines `PARTICLE_MAP_SIZE`, `RECIPROCAL_PARTICLE_MAP_SIZE` |
| 3 | `141daa450` | `Shutdown` |
| 4 | `141daa570` | ready gate (`+0x28`, `+0x30`, `+0x48`, `+0x90`) |
| 9 | `141daa5b0` | advances the simulation clock: `this+0x40 += (deviceRefresh/DAT_14550df10)*DAT_14550d580` when no explicit pass. **No `.pdata` record** (leaf; slots 3, 4 and 9 all sit in the gap `0x1daa44a..0x1daa600`) — extent from flow, not from `.pdata`; see `docs/audit/CORRECTIONS-2026-11-13.md` §4 |
| 15 | `141daa600` | reload (`FUN_141daa620`) |
| 18 | `141daab60` | allocates **0x1f0** bytes, child vtable `0x1451f5368` |

Four passes:

* **Water FFT simulation** `141d1a1b0` — requires `this+0x10/+0x128/+0x150`, the water manager
  `DAT_1462bc658+0x28` and `DAT_1462bc748+0x90`. If the cascade list `+0x4658..+0x4660` is
  non-empty it calls `FUN_141d18260(...)`, then binds `this+0x70` (wave-particle map) and
  `this+0x60`, and for each of `FUN_141cdd150(scene, 0xb)` batches issues
  `ctx->vtable[0xc8](ctx, 0x10, 0x10, 1)`. Finally `FUN_141d185b0(water,1,...)` and
  `FUN_141d185b0(water,0,...)` (the two propagation/assemble steps).
* **Physical waves simulation** `141ec5540` — only when no explicit pass, view index 0,
  `DAT_1462bc5e8+0xf5` set, `this+0x190` set and the two buffers `this+0xd0/this+0xd8`
  valid. Binds `this+0xf8/+0x100/+0x108/+0x110/+0x118` from the ping-pong pair selected by
  `(this+0x194>>2)&3`, then `ctx->vtable[0xc8](ctx, 16, 16, 1)` per batch.
* **Ocean water rendering** `141d1a460` — the surface pass. Binds `this+0x18/+0x20/+0x28/+0x30/+0x38`
  (and `+0x40/+0x48` for the optional underwater/refraction branch), emits GPU markers via
  `FUN_141d9ef70(manager, scene, 4/5/6)`, issues an indirect/instanced execute
  `ctx->vtable[0x150](ctx, buf, 0, 0, &off, vb, 0, 0, &count, 0, 1)`, then
  `FUN_141d1aa10(this, cascadeList, scene, 0)` and `(...,1)` (two water layers).
* **Render Water Effects** `141d1ba30` — requires `DAT_1462bc5e8+0xf4` and device `+0x70 == 1`.
  Binds `this+0x18`, `this+0x1a8`, `this+0x1b0`, `this+0x188`, `this+0x190`, `this+0x198`,
  `this+0x1b8` and calls `FUN_141d1ce40(scene, 3)`.

### 0x09 — `Renderer<0x09>` inland water (vtable `0x1451fc978`, ctor inline, 0x38 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8cd30` | deleting dtor |
| 1 | `141d8cd10` | `IsEnabled` = bit 5 |
| 2 | `141d8cda0` | `Init`: `data/shaders/include/constants_inland_water.fxh` |
| 3 | `141d8ce30` | `Shutdown` |
| 13 | `141d8cea0` | children stage C |
| 15 | `141d8cee0` | reload (`FUN_141d8d020`) |
| 18 | `141d8cf00` | child with vtable `0x145208be0` |

`141e42360` (Inland Water SSR) and `141e42270` (Render Inland Waters) both loop over the three
chunk lists at `DAT_1462bc7b0 + 0x30/0x48/0x60` and call
`FUN_141e42910(this, chunkIndex, mode)` with mode 4 (SSR) or `{1,2,3}` (opaque), plus
`(this,1,3)` for the extra shoreline chunk when `DAT_1462bc7b0+0xe0` is set.
`141e42910` binds `DAT_1462bc748+0xa8/0xb0/0xb8/0xc0` to `this+0x28/+0x30/+0x38/+0x40`, then
draws each chunk's two vertex streams (`node+0x58`, `node+0x60`) with
`ctx->vtable[0xa8]`.

### 0x0a — **CParticleRenderer** (vtable `0x1451fcae8`, ctor `0x141d95f80`, 0x1a88 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d96380` | deleting dtor |
| 1 | `141d95f60` | `IsEnabled` = bit 6 |
| 2 | `141d964a0` | `Init`: `data/shaders/include/constants_particle.fxh` + `FUN_141d96fd0`/`FUN_141d973f0` |
| 3 | `141d96620` | `Shutdown` |
| 8 | `141d96720` | particle simulation: `FUN_141d996f0` ×4, `FUN_141d97be0`, `FUN_141d97f20`, `FUN_141d98260` |
| 11 | `141d969c0` | `FUN_1400c9fe0` on the particle manager |
| 13 | `141d96b00` | reset |
| 18 | `141d96b80` | allocates **0x3100** bytes, child vtable `0x145206640` |
| 20 | `0x145670be8` | RTTI COL |

All four particle passes are one method, `141edfa10(this, phase)`, with
`phase 0 = Particle Reflection, 1 = Wave Particles, 2 = Early Particles,
3 = Particles After Transparent`. It selects a different draw list from
`DAT_1462bc6a8 + 0x90/0xc0/0xf0/0x120`, requires five "phase enabled" bytes
(`this+0x10, +0x30, +0x98, +0x10a8, +0x30b8`), and for phase 3 binds
`this+0x90` (the water/refraction target). Each particle batch is emitted with
`FUN_141ee0090(this, ...)`; the loop keeps a 1-entry cache of the last bound
`(texture, layer, sortKey)` at `this+0x30d8/+0x30e0/+0x30e4` and only rebinds when it changes.

### 0x0b — `Renderer<0x0b>` sky (vtable `0x1451fbe50`, ctor inline, 0x140 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da2420` | deleting dtor |
| 1 | `141da2400` | `IsEnabled` = bit 9 |
| 2 | `141da2490` | `Init`: `data/shaders/include/constants_scattering.fxh` + `data/shaders/fx/sky.fx` |
| 3 | `141da2570` | `Shutdown` |
| 4 | `141da2640` | ready gate |
| 6 | `141da2680` | clears bit 0 of `this+0x13c` |
| 9 | `141da2690` | `FUN_1443fe4c0` |
| 11 | `141da2760` | **sky draw**: binds `this+0x28`, sets `this+0x13c |= 2`, `FUN_141cdd150(scene,0)` / `FUN_141db3080`, builds `this+0x78/+0x80` constants and draws |
| 13 | `141da2e10` | `FUN_141e0d200` |
| 18 | `141da2ea0` | allocates **0x10** bytes, child vtable `0x1451fa738` |

`141dc2670` (Sky after opaque) requires `FUN_141d894b0(DAT_1462bc638) != 4` and the sky scene
`DAT_1462bc638+0x28`. It binds `this+0x18`/`this+0x20`, then per batch
`ctx->vtable[0xa8](ctx, count, 0, start, 0, 0)`; if the quality flag
`DAT_1462bc7d0+0x4d60+0x4cf9` is set it repeats with `ctx->vtable[0x98](ctx, 4)` (wireframe/
debug sky).

### 0x0c — `Renderer<0x0c>` copy/post (vtable `0x1451fc600`, ctor inline, 0x138 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d9e510` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d9e580` | `Init`: `data/shaders/include/constants_posteffect.fxh` + `data/shaders/fx/copy.fx`; vertex format `P3f_T2f`, `PostEffectQuadVB` |
| 3 | `141d9eaf0` | `Shutdown` |
| 4 | `141d9ecd0` | ready gate (`+0x28`, `+0x30`) |
| 7 | `141d9ecf0` | trivial |
| 13 | `141d8cea0` | children stage C |
| 15 | `141d9edb0` | builds the post-effect enable mask at `this+0xf8` from `DAT_1462bc5e8+0x184..0x189` (bits 2,4,8,0x20,0x4000) |
| 18 | `141d9fdb0` | allocates **0x198** bytes, child vtable `0x145206370` |

Passes:

* **Copy Default** `141ee68f0` — if `DAT_1462bc780+0x48` is null, `ctx->vtable[0x140](ctx, src, 0, ..., 1)`
  copies the resolved target; otherwise binds `this+0xf0` and calls
  `FUN_141d9ef70(manager, scene, 0)` as a marker.
* **Bind ReadOnly Depth** `141ee6af0` / **Unbind** `141d9ee30` — `FUN_141db3080(target, 0)`.
* **Post Effects** `141ee6030` — resolves the HDR target, binds
  `ctx->vtable[0x178](ctx, hdr, 9, -1, 0)`, calls `FUN_141ee7980(this, 1)`, then
  `FUN_141ee53d0(...)`; if quality > 0 it also runs the upscale path with
  `ctx->vtable[0x148]` and `ctx->vtable[0x140]`.
* **Post-GUI Post Effects** `141ee66a0` — same chain with `FUN_141ee5680` and
  `FUN_141ee7980(this, DAT_1462bc7d0+0x4d60+0x4688)`.

### 0x0d — `Renderer<0x0d>` ImGui (vtable `0x1451fca20`, ctor inline, 0x30 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8c830` | deleting dtor |
| 1 | `141d0b8f0` | `IsEnabled` = bit 0 |
| 2 | `141d8c890` | `Init`: `data/shaders/include/constants_gui.fxh` |
| 3 | `141d8a2a0` | `Shutdown` |
| 13 | `141d8cea0` | children stage C |
| 18 | `141d8c900` | child with vtable `0x145208e00` |

`141e3d590` (ImGui): if `this+0x10`, it opens the UI command list with
`FUN_141c8b740(ctx)` / `FUN_141c8b7f0(ctx)`, calls `ctx->vtable[0x68](ctx, &param)` to fetch the
current ImGui draw data and `FUN_141e3d650(this)` to emit it. The second `ImGui` registration
uses the empty stub.

### 0x0e — `Renderer<0x0e>` light volumes / lens flare (vtable `0x1451fc890`, ctor inline, 0x178 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8d090` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d8d180` | `Init`: `data\shaders\fx\light.fx` + `data/graphics/effects/lens/lensflare.psd`; defines `NUM_LIGHT_CONSTANTS`, `CONSTANTS_PER_POINT_LIGHT`, `CONSTANTS_PER_POINT_LIGHT_LENSFLARE`, `CONSTANTS_PER_SPOT_LIGHT`, `CONSTANTS_PER_QUAD_LIGHT`, `CONSTANTS_PER_PROJECTOR_LIGHT` |
| 3 | `141d8d4a0` | `Shutdown` |
| 7 | `141d8d690` | resolution/scale for light volumes: `this+0x168 = (renderScale/…) * 2*width` using `FUN_141ee3200`, `FUN_144b9b450` |
| 9 | `141d8d7c0` | `FUN_141e45020` |
| 13 | `141d8d7f0` | `FUN_141ced200` ×5 + `FUN_140f03d80` ×2 (releases the 5 light-type buffers) |
| 18 | `141d8ef50` | allocates **0x1268** bytes, child vtable `0x145208c28` |

* **Transparent Light Volumes** `141e49170` — if `engine+0x310` bit 5 is clear, `this+0x10` set
  and `DAT_1462bc6a0+0x28` non-null: for the 0x30-stride light array it calls
  `FUN_141e49bc0(this, kind, sub, index)` with `kind 3` (point), `0` (spot), `1` (quad),
  `2` (projector), capped at `0x55` lights; then the lens-flare list at `+0x110` with
  `kind 2, sub 3`.
* **Light Lens-Flares** `141e496a0` — skipped when `engine+0x310 & 0x20000020`; binds
  `DAT_1462bc6a0+0x170` to `this+0x20`, builds a `3*count` vertex buffer, and draws the flare
  quads with `ctx->vtable[0x98](ctx,count,0)` and `ctx->vtable[0xa0](ctx,4,0,count,...)`.
* **Copy SSR Source Targets** `141e4aa90` — `ctx->vtable[0x178](ctx, color, 8, -1, 0)` and
  `(depth, 8, -1, 0)`, `ctx->vtable[0x210](ctx)`, then binds `this+0x78/+0x80/+0x88/+0x90/+0x98`
  and dispatches `(w+15)>>4, (h+15)>>4, 1`.

### 0x0f — `Renderer<0x0f>` debug (vtable `0x1451fcd60`, ctor `0x141d887f0`, 0x150 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d889d0` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d88a70` | `Init`: `data/shaders/include/constants_debug.fxh` |
| 3 | `141d88ae0` | `Shutdown` (`FUN_141c431f0`) |
| 8 | `141d88c00` | `FUN_1400831e0` ×2 |
| 13 | `141d88c00` | same |
| 18 | `141d89530` | allocates **0x1a08** bytes, child vtable `0x1451ec580` |

Passes: Debug = `141ccc3e0(this,0)` + `141ccc760(this,0)`; Transparent Debug =
`141ccc3e0(this,1)` + `141ccc760(this,1)` + `141ccd200`.

`141ccc3e0` walks the debug-primitive list, writes flags `this+0x197c = node[1] & 0x1ff` and
`this+0x1980 = (node[1]>>9)&1`, uploads a constant block via `FUN_141cf1e70(this+0x18,this+0x10)`
and issues `ctx->vtable[0xb0](ctx, count, 0, start, base, instances, 0)`.
`141ccc760` is the line/box path: it builds a 0x50-byte transform block at
`this+0x1928..0x1984` and calls `ctx->vtable[0x98](ctx, count, 0)` or
`ctx->vtable[0xa8](ctx, indexCount, 0, baseVertex, 0)`.

### 0x10 — `Renderer<0x10>` ghost (vtable `0x1451fce28`, ctor inline, 0x1c0 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8bdc0` | deleting dtor |
| 1 | `141d8bda0` | `IsEnabled` = bit 7 (same gate as CMiscRenderer) |
| 2 | `141d8be80` | `Init`: `data/shaders/include/constants_ghost.fxh` |
| 3 | `141d8bef0` | `Shutdown` |
| 13 | `141d8bf60` | `FUN_141e112e0` |
| 18 | `141d8c2d0` | allocates **0x128** bytes, child vtable `0x145208cd8` |

Ghost Shadows = `141e3b250(this,0xe)(this,3)(this,0x13)`, Opaque Ghost =
`141e3b250(this,0xd)(this,2)`, Ghost Transparent = `141e3b140`, which calls
`141e3b250(this,id)` for the 19 category ids
`{0xf,6,0,1,7,5,8,9,10,0xc,0xb,0x10,0x11,0x12,0x14,0x16,0x15,0x17,0x18}`.
`141e3b250` walks a `std::map` rooted at `+0x30`; for every node with a live scene pointer it
calls `FUN_141f13300(&key,...)` and then `FUN_141e3b350(this, node, key, scene, category)`,
which emits the per-category draw batches.

### 0x11 — **CPhoenixRenderer** (vtable `0x1451fc4f0`, ctor `0x141d99810`, 0x440 bytes)

The inventory listed this vtable as unproven because the 33 `rd3d::CPhoenixRenderer::*` strings
have no RIP-relative xref. **The vtable is now identified by content**: its slot 2 loads
`constants_phoenix_gui.fxh` with `MAX_NUM_PHOENIX_SPRITE_CONSTANTS = 0x80` and
`MAX_SIMULTANEOUS_PHOENIX_SOFTMASKS = 8`, its slot 13 writes
`./Logs/PhoenixRendererDumps/<PHOENIXDUMP>`, and its deleting destructor
(`141d99bd0`) calls `operator delete(this, 0x440)` — the size recorded for renderer 0x11.
The ctor `0x141d99810` writes `0x1451fc4f0`.

| slot | addr | body |
|---:|---|---|
| 0 | `141d99bd0` | deleting dtor, `operator delete(this,0x440)` |
| 1 | `141d0b8f0` | `IsEnabled` = bit 0 |
| 2 | `141d99f50` | `Init`: phoenix GUI constant buffer (see above) |
| 3 | `141d9a0c0` | `Shutdown`: releases the CB, clears the node list, `FUN_1402c05c0(this+0x30)` |
| 13 | `141d9a150` | flush/dump |
| 18 | `141d9cc80` | allocates **0xc00** bytes, child vtable `0x145206608` |

The ctor also installs 15 secondary vtables at `param_1[0x1d + 7*k]`
(`0x1451f9760, 0x1451f97b8, 0x1451f9970, 0x1451f99c8, 0x1451f98c0, 0x1451f9918,
0x1451f9ad0, 0x1451f9b28, 0x1451f9a20, 0x1451f9a78, 0x1451f9ef0, 0x1451f9f48,
0x1451f9e40, 0x1451f9e98, 0x1451fa050`), i.e. the Phoenix renderer is a
multiple-inheritance object with 15 interface sub-tables.

`slot 13` (`141d9a150`) drains the command list at `this+0xc8..+0xd0`; command ids 2/3/4/5/6/7/9/0xb/0xd/0xf/0x11/0x13/0x15/0x17/0x19 each append a typed node to one of 15 vectors at
`this+0x108/0x140/0x178/0x1b0/0x1e8/0x220/0x290/0x2c8/0x300/0x338/0x370/0x3a8/0x3e0/0x418`,
then resets the matrix constants and, if `this+0x430`, writes a `PHOENIXDUMP` file
(`FUN_1400797b0(path, L"./Logs/PhoenixRendererDumps", L"PHOENIXDUMP", ..., 1)`).

`141ee0ae0` (Phoenix pass) is a large switch over the node command ids 0..0x19:
case 2 draws a sprite batch (`ctx->vtable[0x98]` / `[0xa8]` after `FUN_141ee2640` +
`FUN_141ee2750`), case 3 uploads four vertex arrays, case 4 binds
`this+0x98 + (id-1)*8` as a texture and patches the blend bits at `this+0x78`, cases 5/6/7/9/0xb/0xd/0xf/0x11/0x13/0x15/0x17/0x18 set individual shader constants, and case 0x19 calls
`FUN_141ee2260(this, node+2)`.

### 0x12 — `Renderer<0x12>` physics (vtable `0x1451fc6d8`, ctor inline, 0x80 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d9e270` | deleting dtor |
| 1 | `141d9e250` | `IsEnabled` = bit 0x0b |
| 2 | `141d9e2e0` | `thunk_FUN_14f97fa80` — **unresolved** (jump into `0x14f9xxxxx`) |
| 3 | `141d9e350` | `Shutdown` (`FUN_1400c9b40`) |
| 8 | `141d89b60` | instance upload |
| 13 | `141d9e390` | `FUN_1400c9fe0` |
| 18 | `141d9e4b0` | child vtable `0x145206338` |
| 20 | `140a512e0` | `return this+0x68` |

Physics Shadow = `141ee2ea0` → `141ee2ff0(this,2)`, Physics = `141ee2f10` → `(this,1)`,
Transparent Physics = `141ee2f80` → `(this,8)`. `141ee2ff0` sets
`this+0x18 = FUN_141d95570(mode) - 1`, matches the same `(entry+4 & viewMask) && entry+8 == mode`
table as the model dispatcher, and calls `FUN_141ee3140(this, node+8, node+4, mode)` per node.

### 0x13 — `Renderer<0x13>` borderline (vtable `0x1451fd1d8`, ctor inline, 0xf8 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d84790` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d84940` | `Init`: `data/shaders/fx/borderline.fx` + `MAX_INTERSECTING_CIRCLES`, `NUM_INTERSECTION_AREA_CONSTANTS`, `CONSTANTS_PER_INTERSECTION_AREA` |
| 3 | `141d84b10` | `Shutdown` |
| 4 | `0x14006b010` | `return 1` |
| 8 | `141d84db0` | reset: clears `this+0xe4`, `FUN_141d858c0`, `FUN_141d85a90` |
| 9 | `141d84de0` | builds the border geometry (`FUN_141d828e0`, `FUN_141e06630`, `FUN_141e68d40`) |
| 11 | `141d850b0` | `FUN_1400c9fe0`, `FUN_141c76120`, `FUN_141d85c60` |
| 13 | `141d84bc0` | `FUN_141c758b0` |
| 18 | `141d85580` | allocates **0x350** bytes, child vtable `0x1451f0980` |

`141c74a10` (BorderLine): skipped when an explicit pass is active. It calls
`FUN_141c74c80(this, scene)`, then for each border segment
`FUN_141c754e0(this, scene, vb, count, lVar3+8, ...)`, and finally `FUN_141c75270(this, scene)`.

### 0x14 — `Renderer<0x14>` arrows / misc (vtable `0x1451fc7c8`, ctor `0x141d90530`, 0x200 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d90720` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d90840` | `Init`: `data/shaders/fx/misc_arrow.fx` + `data/shaders/fx/misc.fx`; `PointArrowIB`, `TerrainLineVB`, `TerrainLineIB`, `BuildGridVB`, `BuildGridStagingTex`; `NUM_GRID_HIGHLIGHT_CONSTANTS`, `NUM_WIRELINE_VERTEX_CONSTANTS`, `CONSTANTS_PER_BUILD_GRID`, `MAX_BUILD_GRID_CONSTANTS`, `CONSTANTS_PER_BUILD_GRID_STYLE`, `NUM_BUILD_GRID_STYLE_CONSTANTS`, `TERRAIN_LINE_SUBDIVISION_LENGTH` |
| 3 | `141d91b60` | `Shutdown` (`FUN_141c431f0`) |
| 9 | `141d91cd0` | `FUN_141d925b0(this)` then `FUN_141d92a40(this)` (= `CMiscRenderer::UpdateDecalOutlines` — shared decal-outline update) |
| 13 | `141d91e70` | reset |
| 18 | `141d921f0` | allocates **0x1d38** bytes, child vtable `0x145206ab0` |

* **Opaque Arrows** = `141ed1380` + `141ed0cd0` + `141ed1000`.
  `141ed1380` walks the arrow list at `DAT_1462bc698+0xd0`, writes a 0x1000-byte constant block
  per arrow and draws with `ctx->vtable[0x98](ctx,count,0)`.
  `141ed0cd0` binds `this+0x88`, uploads grid constants and issues
  `ctx->vtable[0xa8](ctx, 0xc0, 0, 0x31, ...)` (the build grid).
  `141ed1000` draws the wireline/terrain-line lists (5 sub-lists, 0x50-byte block,
  `ctx->vtable[0x98]`).
* **Misc (Arrows etc.)** = `141ecf6c0`: per batch `ctx->vtable[0x98](ctx,count)` then
  `FUN_141ed19d0`, `FUN_141ed29d0`, `FUN_141ed02f0`, `FUN_141ed1680` (the four misc overlay
  kinds).

### 0x15 — `Renderer<0x15>` environment / cloud (vtable `0x1451fd010`, ctor inline, 0xa0 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8a450` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141d8a4d0` | `Init`: `data/shaders/fx/environment.fx`; `SNOW_CELL_SIZE/EXTENDS`, `RAIN_CELL_SIZE/EXTENDS`, `DEBRIS_CELL_SIZE/EXTENDS`, `NUM_FOG_CONSTANTS`, `NUM_SCATTERING_VOLUME_CONSTANTS`, `CONSTANTS_PER_FOG_INSTANCE`, `CONSTANTS_PER_SCATTERING_VOLUME`, `POLLUTION_MAP_RESOLUTION`, `DOWNSAMPLE_FACTOR`, `RT_DOWNSAMPLED_NORMALS`, `RT_DOWNSAMPLED_DEPTH`, `RT_SCATTERING_VOLUME`; shared scattering-volume VB/IB |
| 3 | `141d8b9a0` | `Shutdown` (`FUN_141e0a0f0`) |
| 4 | `141d8ba40` | ready gate (`+0x28`) |
| 9 | `141d8ba60` | `FUN_144c0af48` |
| 12 | `141d8bb90` | flips parity `this+0x58 = (this+0x58 - 1) & 1` (double-buffered volume) |
| 13 | `141d8bbb0` | children stage C, then reset `+0x80/+0x98` |
| 18 | `141d8bc10` | allocates **0x61b8** bytes, child vtable `0x145209230` |

* **Transparent Environment** `141e32790` — binds `this+0x58/+0x60` and the downsampled
  normals/depth `+0x70/+0x78/+0x80`, marker `FUN_141d9ef70(...,6)`, `FUN_141e35010(this)`,
  then marker 9 for the second stage.
* **CloudLayer, Rain & Snow** = the 4-call thunk `141c39830`:
  `141e33860` (scattering volume: 4×4×4 ray-march loop, `ctx->vtable[0x98](ctx,1000,0)`),
  `141e33e60` (cloud/rain layer: `ctx->vtable[0x98](ctx,4)` and `(ctx,48000,0)`),
  `141e34290` (debris: `ctx->vtable[0x98](ctx,0x40)`),
  `141e34820` (volumetric fog: `ctx->vtable[0x98](ctx,4)`).

### 0x16 — `Renderer<0x16>` underwater (vtable `0x1451fc290`, ctor inline, 0xe8 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da71f0` | deleting dtor |
| 1 | `141da71d0` | `IsEnabled` = bit 0x0d |
| 2 | `141da7280` | `Init`: `data/shaders/fx/underwater.fx` + `NUM_UNDERWATER_NODE_CONSTANTS`, `UNDERWATER_CHUNK_SIZE`, `UNDERWATER_MIN_HEIGHT`, `UNDERWATER_MAX_HEIGHT` |
| 3 | `141da74a0` | `Shutdown` (`FUN_141e0d6e0`, `FUN_141e0d740`) |
| 9 | `141da7530` | `FUN_141ded070` |
| 13 | `141da7670` | reset |
| 18 | `141da7750` | allocates **0x2068** bytes, child vtable `0x1451fa240` |

`141def770` (Underwater): for each of the two view lists (`this+0x88` and `scene+0xb8`) it binds
four targets (`this+0x18/+0x20/+0x28/+0x30`, ping-ponged by `+0x38/+0x40`) and calls
`FUN_141df0010(this, list, view, flag)`.

### 0x17 — `Renderer<0x17>` undiscovered (vtable `0x1451fc1a0`, ctor inline, 0x40b0 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da8a20` | deleting dtor |
| 1 | `141da8a00` | `IsEnabled` = bit 0x0e |
| 2 | `141da8aa0` | `Init`: `data/shaders/fx/undiscovered.fx` + `data/shaders/fx/undiscovered_blur.fx`; `NUM_UNDISCOVERED_NODE_CONSTANTS`, `NUM_UNDISCOVERED_BLUR_CHUNK_CONSTANTS`, `UNDISCOVERED_CHUNK_SIZE` |
| 3 | `141da93a0` | `Shutdown` |
| 4 | `141da94b0` | ready gate (`+0x30`, `+0x38`) |
| 9 | `141da94d0` | `FUN_141df0e80`, `FUN_141df1f30`, `FUN_141e14a80`, `FUN_144c0b370` ×8 |
| 13 | `141da9930` | reset |
| 18 | `141da9d00` | allocates **0x2040** bytes, child vtable `0x1451fa1d8` |

`141df23b0` (Undiscovered): requires `this+0x10` and a non-empty list at
`DAT_1462bc640+0x4058..+0x4060`. Per 16-byte entry it builds a 0x2020-byte constant block
(`entry+0x20`, `0x42000000` flags) and, once per 0x200 entries, flushes it with
`ctx->vtable[0xb0](ctx, count, 0, start, base, 0x200, 0)`.

### 0x18 — `Renderer<0x18>` SDSM (vtable `0x1451fbf50`, ctor inline, 0xc0 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141da1b30` | deleting dtor |
| 1 | `0x14006b010` | `return 1` |
| 2 | `141da1ba0` | `Init`: `data/shaders/fx/shadow.fx` + `NUM_GRID_HIGHLIGHT_CONSTANTS`, `Z_REDUCTION_THREADGROUP_DIM`, `Z_REDUCTION_THREADGROUP_SIZE`, `Z_REDUCTION_TILE_SIZE`, `SHADOW_MAP_CASCADE_COUNT`, `SDSM_LIGHTSPACE_ARRAY_SIZE` |
| 3 | `141da2200` | `Shutdown` |
| 4 | `141d8ba40` | ready gate (`+0x28`) |
| 13 | `141da2280` | reset |
| 18 | `141da22f0` | allocates **0xb0** bytes, child vtable `0x1451fa6c8` |

`141dc1350` (SDSM Screen-Space Analysis) requires the shadow manager
`DAT_1462bc718->vtable[1]()` true, `shadow+0x204 == 4` (4 cascades), a live view and
`this+0x10`:

```c
// 5 clears / resource binds
ctx->vtable[0x178](ctx, cascadeA, 5, -1, 0);      // clear UAV
ctx->vtable[0x178](ctx, cascadeB, 5, -1, 0);
ctx->vtable[0x178](ctx, cascadeC, 0x15, -1, 0);
ctx->vtable[0x178](ctx, lightspaceA, 0x14, -1, 0);
ctx->vtable[0x178](ctx, lightspaceB, 0x15, -1, 0);
// 5 render-target binds: this+0x20..0x40 (slots 3,3,3,1,0)
// cascade matrix / depth-linearisation constants -> this+0x58..0xa8
n = FUN_141cdd150(view, 0);
for (i = 0; i < n; i++) {
  if (!FUN_141cdd240(...)) continue;
  if (i == 0 || i == 2 || i == 4) ctx->vtable[0xc8](ctx, 1, 1, 1);          // full-screen reduction
  else                            ctx->vtable[0xc8](ctx, (w+127)>>7, (h+127)>>7, 1);
  FUN_141cdd310();
}
FUN_141cdd200();
```

The cascade constant block includes the light-space matrix `FUN_141fb18e0(...)` and a
depth-bias term computed from the cascade's near/far and `DAT_14550e138`, `DAT_14550d7c8`,
`DAT_14550d600`, `DAT_14550d7fc`.

`141dc1d30` (Copy Depth After Transparent): clears `cascadeDepth` slot 0x13 and `sceneDepth`
slot 0x15, binds `this+0x48`/`this+0x50`, and dispatches
`ctx->vtable[0xc8](ctx, (w+15)>>4, (h+15)>>4, 1)` once.

### 0x19 — `Renderer<0x19>` distance cluster (vtable `0x1451fcef0`, ctor inline, 0x50 bytes)

| slot | addr | body |
|---:|---|---|
| 0 | `141d8a070` | deleting dtor |
| 1 | `141d8a050` | `IsEnabled` = bit 0x11 |
| 2 | `141d8a0f0` | `Init`: `data/shaders/fx/distance_cluster.fx` + `DCLUSTER_ATLAS_WIDTH`, `DCLUSTER_ATLAS_HEIGHT`, `DCLUSTER_ATLAS_PARTITION_SIZE` |
| 3 | `141d8a2a0` | `Shutdown` |
| 13 | `141d8a310` | reset |
| 18 | `141d8a350` | child with vtable `0x1451ebfb0` |

`141cd48a0` (Distance Cluster): requires a live scene at `DAT_1462bc6d8+0x30`. It binds
`DAT_1462bc788+0x170/+0x90/+0x98` to `this+0x20/+0x28/+0x30`, then per batch binds
`node+0x38`/`node+0x40`, writes a 0x50-byte constant block at `this+0x38..+0x48` and issues
`ctx->vtable[0xa8](ctx, count, 0, start, 0)`.

---

## 5. Cross-cutting findings

1. **Renderers are containers, passes own children.** `RegisterPass` stores
   `renderer->vtable[0x80]()` (= `AddChild`) in the `PassRecord.target`, so every pass callback
   runs on a freshly allocated per-pass child object. The child's class is chosen by the
   renderer's `vtable[0x90]` factory. This is why e.g. `CMiscRenderer` is 0x8e8 bytes while its
   model pass callbacks address `this+0x1278`.
2. **Every renderer has a distinct enable bit** in `CRenderEngine+0x304` (table 1.3), with the
   matching disable bit at `n+8` in `+0x308`. `+0x310` bit 15 is a global
   shadow/reflection-subpass gate that most passes test first.
3. **GPU-driven culling is in the renderers, not the passes.** `CMiscRenderer` creates
   `model_culler.fx` (`MODEL_CULLER_THREAD_GROUPS_X = 0x200`) and `Renderer<0x02>` creates
   `prop_culler.fx`. `slot 8` of both uploads the instance stream to a GPU buffer for the
   culler. The `Dynamic vegetation generation` pass is a **no-op stub**
   (`0x14004ee00`), so the vegetation instance stream is produced by the prop culler.
4. **`CClothRenderer` is renderer 0x05, not 0x0f.** The literal
   `"rd3d::CClothRenderer::UpdateClothSimVertexSB"` is in `FUN_141d87840`, reached only from
   vtable `0x1451fd108` slot 9 (`141d866a0` thunk). Renderer 0x0f (vtable `0x1451fcd60`,
   ctor `0x141d887f0`) loads `constants_debug.fxh`, handles only `Debug`/`Transparent Debug`,
   and never calls the cloth sim, so it is the **debug renderer** (unnamed).
5. **`CPhoenixRenderer`'s vtable is `0x1451fc4f0`.** Proven by content (phoenix constant
   buffer, `PHOENIXDUMP` dump path) and by the destructor's `operator delete(this,0x440)`
   matching renderer 0x11's recorded size. The 33 `rd3d::CPhoenixRenderer::*` strings still have
   no xref; they remain unreachable for name mapping.
6. **Only three class-name literals exist in the whole renderer code**, and all three are
   allocation tags, not log messages: `rd3d::CMiscRenderer::UpdateDecalOutlines`
   (`141d92a40`), `rd3d::CClothRenderer::UpdateClothSimVertexSB` (`141d87840`), and the
   particle/`CParticleRenderer` tags found by the inventory. No renderer method contains a
   `rd3d::<Class>::<Method>` string, so no further method names can be recovered this way.
7. **The model dispatcher is shared.** `FUN_141f1dff0(scene, categoryMask, viewMask, child,
   drawFn)` (models) and `FUN_141f1ffb0(...)` (props) both match
   `(entry+4 & categoryMask) && entry+8 == view` in the 0x14-stride table at `scene+0x30`, then
   walk the map bucket at `scene+0x48`. The `categoryMask` constants in section 4 are the only
   way to tell the model passes apart.

---

## 6. NOT FOUND

| item | why |
|---|---|
| Child allocation size for renderers `0x01, 0x03, 0x09, 0x0d, 0x12, 0x19` | their factory calls `FUN_1443d5968()` with the size materialised in a register that the decompiler did not resolve to an immediate; the child vtable is known (`0x1451fa2e8`, `0x1451fa428`, `0x145208be0`, `0x145208e00`, `0x145206338`, `0x1451ebfb0`) but not the size |
| What `Renderer<0x12>` (physics) loads in `Init` | slot 2 is `thunk_FUN_14f97fa80`, a jump into `0x14f9xxxxx` outside the renderer code region; not decompiled |
| C++ names for renderers `0x01–0x04, 0x06–0x10, 0x12–0x19` | no logged literal and no usable RTTI in any of their methods; they are reported as `Renderer<id>` with the pass/shader evidence that identifies their role |
| The 33 `rd3d::CPhoenixRenderer::*` method names | confirmed again: no RIP-relative reference anywhere in executable memory. The class is identified by vtable + phoenix literals, but the individual names cannot be mapped to slots |
| D3D12 API names behind context offsets `0xa8, 0xb0, 0x98, 0xa0, 0xc8, 0x140, 0x148, 0x150, 0x178, 0x190, 0x210` | the device/context vtable is owned by `RD3D-DEVICE12.md`; this report records the offsets and argument shapes only, and does not assert API names |
| The draw-list entry type consumed by `FUN_141dc4680` | it calls `entry->vtable[0x28](entry,0xff,1,0,0)` and then dispatches; the entry class is outside the renderer vtables |
| `0x1451fd4e0` | RTTI Complete Object Locator of vtable `0x1451fd2a0`, not code (the only `NO FUNCTION` in the batch) |
| Which renderer owns `141d92a40` (`CMiscRenderer::UpdateDecalOutlines`) | the literal is there, but the function is reached from **renderer 0x14** slot 9, not from renderer 0's own slots; it is a shared decal-outline update. Recorded as an observed cross-call, not resolved further |

---

## 7. Reproduction

```powershell
cd "C:\Users\vadim\Desktop\IslandEditor-Old"
$headless="tools\ghidra_12.2_PUBLIC\support\analyzeHeadless.bat"
$scripts="C:\Users\vadim\AppData\Local\Temp\opencode\annore\scripts"
$proj="C:\Users\vadim\AppData\Local\Temp\opencode\annore\ghproj_renderers"

# vtables (one run, all 26)
& $headless $proj Anno1800 -process "Anno1800.exe" -noanalysis -readOnly `
  -scriptPath $scripts -postScript Vtables.java `
  1451fcbe0 1451fc358 1451fc0f0 1451fc400 1451fcc90 1451fd108 1451fd2a0 1451fbd88 `
  1451fb800 1451fc978 1451fcae8 1451fbe50 1451fc600 1451fca20 1451fc890 1451fcd60 `
  1451fce28 1451fc4f0 1451fc6d8 1451fd1d8 1451fc7c8 1451fd010 1451fc290 1451fc1a0 `
  1451fbf50 1451fcef0 -log renderers.log

# pass-callback thunk block
& $headless $proj Anno1800 -process "Anno1800.exe" -noanalysis -readOnly `
  -scriptPath $scripts -postScript Disasm.java 141c39300 141c39900 -log renderers.log

# method bodies, 16 addresses per run
& $headless $proj Anno1800 -process "Anno1800.exe" -noanalysis -readOnly `
  -scriptPath $scripts -postScript Decomp.java <addr>... -log dlogNN.log
```

Log lines are prefixed `... Decomp.java> ` on the first line of each `println`; strip the
prefix (`^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d INFO  \(GhidraScript\) Decomp\.java> ?`) and the ANSI
escapes, then split on `^===== FUNCTION AT` to recover the blocks in
`RD3D-RENDERERS-DECOMPILED.txt`.



---

## BSim similarity pass

Ghidra BSim clustering over the 26 renderer vtables (`0x1451fcbe0` … `0x1451fcef0`) and the 13
distinct pass-object vtables (the 19 pass-array slots hold 16 objects in 13 classes, because 4..7
share one vtable), run on 2026-11-03 against `ghproj_anim`. Everything below is either a BSim score that was actually
produced, or an address plus the instruction that proves it.

**Bottom line**

| question | answer |
|---|---|
| Can BSim name any of the 22 unnamed renderers from the 4 named ones? | **No.** No unknown renderer is a duplicate or second instance of `CMiscRenderer` / `CClothRenderer` / `CParticleRenderer` / `CPhoenixRenderer`. The strongest anchor pair is 0x04↔0x05 at 0.970 / 0.950 on two slots — and the decompiler shows it is the same algorithm over *different struct offsets*, i.e. two different classes. |
| Can BSim name them from the 5,592 log-string-named functions elsewhere in the binary? | **No.** Best score from any renderer/pass method to any named function outside these 39 classes is **0.577**; **zero** matches ≥ 0.70. |
| Are passes 4..7 the same class instantiated four times? | **Confirmed.** One vtable, one constructor, one `Init` that writes a per-instance id and a cascade index. Static proof in §B.5; BSim corroborates. |
| Which slots actually discriminate? | 2, 3, 13, 18 for renderers; 5, 6 for passes. Everything else is base-class code shared by address (§B.2). |

### B.1 Route taken, and what it cost

I built a **real Ghidra H2 file-based BSim database** — no PostgreSQL server, no external service.
Ghidra 12.2 ships `BSimH2FileDBConnectionManager` + `h2-2.2.220.jar`, and the `bsim` tool / the
shipped `AddProgramToH2BSimDatabaseScript` use exactly that path; I drove the same API from
PyGhidra (`CreateDatabase` → `GenSignatures.scanFunctions` → `InsertRequest` → `QueryNearest`).

| item | value |
|---|---|
| database | `%TEMP%\opencode\annore\bsim\anno_corpus2.mv.db` (6.8 MB) |
| template | `medium_64`, `trackcallgraph = true` |
| corpus | **6,701** functions → **19,268** signature records |
| corpus contents | 5,592 functions named from the engine's own log strings (`namescan`) + 255 functions reachable from the 39 vtables + 917 depth-1 callers/callees of those |
| ingest cost | 1,118.5 s (167 ms per corpus function, call-graph expansion included) |
| query set | all 255 vtable-slot functions → 430 signature records, 14.2 s |
| query | `QueryNearest`, `max=600`, `thresh=0.45`, `signifthresh=0.0`, **0.3 s**; 252 bases returned matches, 229 of them above BSim's own self-significance floor of 15 |

**Why not the whole binary.** A calibration run (`bsim_timing.py`, first 400 functions with bodies)
produced 436 signatures in 17.1 s = **39.2 ms/function**. The project has 272,338 functions with
bodies (`stats_final.log`), so a full-binary ingest is **≈ 12.6 h** at the observed rate. That was
rejected deliberately, not because BSim failed:

1. cost — 12.6 h of decompilation for one clustering question;
2. value — that corpus is 98 % `FUN_…`, so a match to "some unnamed function at `0x141da1234`"
   carries no naming information. The only corpus that can *name* a class is the 5,592-name set,
   and that is fully ingested.

So every "no match" below means **no match inside the 6,701-function corpus**, stated explicitly in
§B.7 rather than presented as an absence from the binary.

**Two preparatory steps that changed the result**

- **70 vtable slots had no `Function`** (e.g. `0x141d8bda0` = renderer 0x00 slot 1, `0x141dabc40` =
  pass 0 slot 3, `0x141dad210` = pass 4..7 slot 8). `GenSignatures` silently skips those, which would
  have left a third of the slots unanalysed. I created them with `CreateFunctionCmd` in
  `ghproj_anim` (the writable disposable copy) and saved. **`ghproj_anim` now contains 70 extra
  `FUN_` functions that were not there before.** `ghproj` was not touched.
- After that, all 255 slot addresses of the 39 classes resolve to functions (previously 192).

### B.2 What the slots are — required to read any score

Scores are meaningless without this, because most of a renderer vtable is base-class code shared by
*address* across the whole family. Measured from the vtables and the function bodies:

| slot | content | evidence |
|---:|---|---|
| 0 | scalar-deleting destructor | `0x141d99bd0` (0x11), `0x141dabbd0` (pass 0) — installs the vtable in the dtor |
| 1 | small engine-facing initialiser; every copy starts `MOV RCX,[0x1462d7748]` (the engine singleton) | `0x141d8bda0` (0x00 and 0x10 share it), `0x141da4c90` (0x01), `0x141d9e250` (0x12) |
| 2 | per-renderer, 142–360 B | `0x141da4f80` (0x01), `0x141d99f50` (0x11) |
| 3 | per-renderer | `0x141da5010` (0x01) |
| 4 | `MOV AL,1; RET` at `0x14006b010` in **17 of 26** (an `IsEnabled` that defaults to true); 9 other renderers have their own body, e.g. `0x141da08d0` (0x02) | bytes at each address |
| 5–10 | `RET 0` at `0x14004ee00` unless overridden | **not `_guard_check_icall`** — the body is `C3 C2 00 00`, a 3-byte `ret 0`; the symbol is wrong |
| 11 | `0x141da1a20` in **17 of 26**; `0x141e083f0` (`CMP byte [RCX+0x64],0`) in 0x02/0x04/0x05/0x12; 5 other bodies | bytes at both addresses |
| 12,16,17,19 | base-class methods, one address reused by 17–22 vtables | `0x141d89c30`, `0x141da1a60`, `0x141da1ac0`, `0x141d84760` |
| 13 | **execute the pass list**: iterates `this+0x8..+0x10` and calls `pass->vtable[0x28]` | `0x141d89c70` (0x04), `0x141d86290` (0x05) — see §B.4 |
| 14,15 | `XOR EAX,EAX; RET` at `0x140068c00` | again a wrong symbol: `?Bytes@WriteBytesCount@AK@@UEBAPEAEXZ` is a 3-byte `xor eax,eax; ret` |
| 18 | child-object factory: `alloc(n)`, install child vtable, call `child->vtable[1]()` | `0x141d84710` (0x06), `0x141da2ea0` (0x0b) |
| 20 | present in only **5** of the 26 vtables; `LEA RAX,[RCX+0x68]` (`0x140a512e0`, 0x12), `LEA RAX,[RCX+0x70]` (`0x141d948f0`, 0x00), `0x14020bc40` (0x02/0x04/0x05) | bytes at each address |

For the **pass** classes (9 slots, 0..8):

| slot | content |
|---:|---|
| 0 | destructor |
| 1 | **`Init(passIndex, flag)`** — proven: the factory calls `(**(code**)(*obj+8))(obj, passIndex, flag)` immediately after construction (§B.5) |
| 2 | `0x141dab5a0`, identical address in all 13/16 classes — base class |
| 3 | 86-byte `MOV RAX,[0x1462d7748]` boilerplate, byte-identical copies at 7 different addresses |
| 4 | `RET 0` (`0x14004ee00`) |
| 5,6 | per-class |
| 7 | `0x141dad040`, identical address in all 13/16 classes — base class |
| 8 | **`GetPassId()`** — a 6–7 byte constant getter, or a field read for the multi-instance class (§B.5) |

Because slots 5–10 and 14/15 are `ret 0` / `xor eax,eax`, and slot 8 is a 6-byte constant, those are
excluded from every matrix below: they match across all classes trivially and would drown the signal.
Same for slots 11/12/16/17/19 (renderers) and 2/7 (passes), which are literally the same address in
13–22 vtables.

### B.3 Cross-class matches, strongest real scores

Renderer "own methods" = slots 2, 3, 13, 18 (the per-class code). Only targets that belong to
exactly one of the 39 classes are reported, so a shared base-class function cannot inflate a row.

| id | class | strongest cross-class matches (slot → target slot, similarity) |
|---|---|---|
| 0x00 | **CMiscRenderer** | s13 → 0x04 s13, **0.958**; s18 → 0x0a s18, **0.931** |
| 0x01 | | s18 → 0x09 s18, **0.915**; s3 → 0x0f s3, 0.862 |
| 0x02 | | s3 → 0x17 s3, 0.880; s18 → 0x07 s18, 0.853; s13 → 0x05 s13, 0.825 |
| 0x03 | | s2 → 0x0f s2, **1.000**; s18 → 0x0d s18, 0.930; s13 → 0x15 s13, 0.927 |
| 0x04 | | s13 → 0x05 s13, **0.970**; s18 → 0x05 s18, **0.950**; s3 → 0x09 s3, 0.818 |
| 0x05 | **CClothRenderer** | s13 → 0x12 s13, **1.000**; s18 → 0x04 s18, **0.950**; s3 → 0x0a s3, 0.731 |
| 0x06 | | s18 → 0x0b s18, **1.000**; s13 → 0x03 s13, 0.908 |
| 0x07 | | s13 → 0x03 s13, 0.908; s18 → 0x04 s18, 0.898; s3 → 0x08 s3, 0.881 |
| 0x08 | | s13 → 0x03 s13, 0.908; s3 → 0x0f s3, 0.901; s18 → 0x02 s18, 0.802 |
| 0x09 | | s18 → 0x19 s18, **0.973**; s13 → 0x03 s13, 0.908; s3 → 0x16 s3, 0.848 |
| 0x0a | **CParticleRenderer** | s18 → 0x00 s18, **0.931**; s13 → 0x03 s13, 0.926; s3 → 0x05 s3, 0.731 |
| 0x0b | | s18 → 0x06 s18, **1.000**; s3 → 0x07 s3, 0.865; s2 → 0x09 s2, 0.752 |
| 0x0c | | s13 → 0x03 s13, 0.908; s18 → 0x0a s18, 0.804; s3 → 0x02 s3, 0.759 |
| 0x0d | | s3 → 0x10 s3, **1.000**; s2 → 0x0f s2, **1.000**; s18 → 0x03 s18, 0.930 |
| 0x0e | | s18 → 0x10 s18, **1.000**; s2 → 0x16 s2, 0.727 |
| 0x0f | | s2 → 0x10 s2, **1.000**; s3 → 0x08 s3, 0.901; s18 → 0x07 s18, 0.855 |
| 0x10 | | s2 → 0x0f s2, **1.000**; s18 → 0x0e s18, **1.000**; s3 → 0x16 s3, 0.814 |
| 0x11 | **CPhoenixRenderer** | s3 → 0x09 s3, 0.775; s18 → 0x0a s18, 0.761; s2 → 0x13 s2, 0.733 |
| 0x12 | | s13 → 0x05 s13, **1.000**; s18 → 0x19 s18, 0.724 |
| 0x13 | | s18 → 0x10 s18, 0.826; s2 → 0x11 s2, 0.733; s3 → 0x05 s3, 0.720 |
| 0x14 | | s18 → 0x00 s18, 0.812; s3 → 0x02 s3, 0.748 |
| 0x15 | | s13 → 0x03 s13, 0.927; s3 → 0x18 s3, 0.859; s18 → 0x0a s18, 0.797 |
| 0x16 | | s18 → 0x10 s18, **1.000**; s3 → 0x09 s3, 0.848; s2 → 0x0e s2, 0.727 |
| 0x17 | | s18 → 0x10 s18, **1.000**; s13 → 0x03 s13, 0.881; s3 → 0x02 s3, 0.880 |
| 0x18 | | s18 → 0x10 s18, **1.000**; s3 → 0x15 s3, 0.859; s13 → 0x03 s13, 0.749 |
| 0x19 | | s3 → 0x10 s3, **1.000**; s18 → 0x09 s18, **0.973**; s2 → 0x16 s2, 0.676 |

Pass classes — only slots 5 and 6 carry per-class code (slot 3 is duplicated boilerplate, slot 1 is
`Init` and identical in 11 of 13):

| id | slot 5 best external match | slot 6 best external match |
|---|---|---|
| 0 | — (below 0.50) | — (0.453) |
| 1 | — | — (0.453) |
| 2 | — | 0.871 → pass 11 s6 |
| 3 | **1.000 → pass 11 s5** | 0.815 → pass 2 s6 |
| **4..7** | **— (no match at all)** | **0.842 → pass 2 s6** |
| 8 | — | 0.782 → pass 2 s6 |
| 9 | 0.714 → pass 3 s5 | 0.863 → pass 2 s6 |
| 10 | — (0.491) | 0.640 → pass 11 s6 |
| 11 | **1.000 → pass 3 s5** | 0.871 → pass 2 s6 |
| 13 | 0.623 → pass 18 s5 | — (0.453) |
| 14 | — | — (0.453) |
| 16 | **1.000 → pass 11 s5** | 0.871 → pass 11 s6 |
| 18 | 0.623 → pass 13 s5 | — (0.453) |
| 12, 15, 17 (never instantiated) | in-memory BSim: **0.05–0.50** to every instantiated class | same |

So no pass class is a sibling of another; the only 1.000s are a three-way shared slot-5 body
(passes 3, 11, 16) at three different addresses.

### B.4 Can an unknown renderer be identified from the 4 named ones? No.

For each anchor, every unknown renderer that reaches ≥ 0.80 on a discriminating slot *and* whose
match is a per-class function (base-class hits removed):

| anchor | candidates ≥ 0.80 |
|---|---|
| CMiscRenderer (0x00, `0x1451fcbe0`) | 0x04 s13 0.958 · 0x0a s18 0.931 · 0x12 s13 0.928 · 0x05 s13 0.928 · 0x02 s18 0.846 · 0x14 s18 0.812 |
| CClothRenderer (0x05, `0x1451fd108`) | 0x12 s13 **1.000** · 0x04 s13 **0.970** + s18 **0.950** · 0x00 s13 0.928 · 0x0e/0x10/0x16/0x17/0x18 s18 0.869 · 0x02 s13 0.825 |
| CParticleRenderer (0x0a, `0x1451fcae8`) | 0x00 s18 0.931 · 0x03 s13 0.926 · 0x02 s18 0.815 · 0x0c s18 0.804 |
| CPhoenixRenderer (0x11, `0x1451fc4f0`) | nothing ≥ 0.80 at all; best is 0x09 s3 0.775 |

**No unknown renderer matches an anchor on two or more independent per-class slots at ≥ 0.90.** The
only pair that gets close is 0x04 (decals) ↔ 0x05 (CClothRenderer), 0.970 on slot 13 and 0.950 on
slot 18 — and that pair is *refuted* by disassembly.

`0x141d89c70` (0x04 slot 13) and `0x141d86290` (0x05 slot 13) are the same routine —
`if (this+0x64 == 0) { this+0x64 = 1; FUN_1400c9fe0(DAT_1462bc210, *(u32*)(this+0x60)); }`, then
"for each pass in `this+0x8..+0x10` call `pass->vtable[0x28]`", then clear the batch lists — but the
two copies walk **different struct layouts**:

| | 0x04 (`0x141d89c70`) | 0x05 (`0x141d86290`) |
|---|---|---|
| per-node list cleared | `node+0x30 .. node+0x38` (`plVar4[6]/[7]`) | `node+0x38 .. node+0x40` (`plVar4[7]/[8]`) |
| trailing vectors cleared | `this+0x78..+0x80` **and** `this+0x90..+0x98` | `this+0x78..+0x80` only |

Different field offsets and a different number of members ⇒ two distinct types with a shared method
template, not one class. That is the correct reading of a 0.97 score, and it is why BSim alone cannot
name these classes.

**Why 1.000 must not be read as "identical".** 0x06 slot 18 (`0x141d84710`) and 0x0b slot 18
(`0x141da2ea0`) score 1.000 and are byte-identical *except for one constant*:

```c
plVar1 = FUN_1443d5968(0x10);
*plVar1 = &PTR_FUN_1451fbef8;          /* same base vtable in both */
plVar1[1] = 0;
*plVar1 = &PTR_FUN_1451f09e8;          /* 0x06: 0x1451f09e8   |   0x0b: 0x1451fa738 */
(**(code **)(*plVar1 + 8))(plVar1);
```

BSim normalises constants out, so 1.000 means "same template", not "same class". Every 1.000 in
§B.3 was read against this rule; none of them is a class identity.

### B.5 Passes 4..7 — confirmed: one class, four instances

BSim alone could only say "these four share vtable `0x1451fbbd8`, and their methods are one code set
that no other pass class exceeds 0.84 (single method) / 0.75 (median) against". The static proof is
complete:

**1. The pass factory switches on the pass index and reuses one constructor for 4..7.**
`FUN_141c41ad0(engine, passIndex, flag)` at `0x141c41ad0`:

```c
case 0:  plVar3 = FUN_1443d5968(0xf8);  ... *plVar4 = &PTR_FUN_1451fb550;  break;
case 1:  plVar3 = FUN_1443d5968(0xf8);  ... *plVar4 = &PTR_FUN_1451fb640;  break;
case 2:  plVar3 = FUN_1443d5968(0xf8);  ... *plVar4 = &PTR_FUN_1451fb5f0;  break;
case 3:  plVar3 = FUN_1443d5968(0xf8);  ... *plVar4 = &PTR_FUN_1451fb5a0;  break;
case 4:
case 5:
case 6:
case 7:  uVar2  = FUN_1443d5968(0x168);
         plVar3 = FUN_141dad220(uVar2);            /* ONE ctor for all four */
         break;
case 8:  plVar3 = FUN_1443d5968(0x4f8); ... *plVar4 = &PTR_FUN_1451fb690;  break;
...
if (plVar3 != 0) (**(code **)(*plVar3 + 8))(plVar3, param_2, param_3);   /* vtable[1] = Init */
*(longlong **)(*(longlong *)(param_1 + 0x348) + param_2 * 8) = plVar3;   /* store in the array */
```

Every other index installs its own vtable constant; 4, 5, 6 and 7 fall through to the same 0x168-byte
allocation and the same constructor `0x141dad220`. It is the only index range that shares a ctor.

**2. Exactly one constructor and one destructor install that vtable.** A scan of every reference to
`0x1451fbbd8` in the whole program returns two sites and nothing else:

```
0x141dad22f  LEA RAX,[0x1451fbbd8]  MOV [RCX],RAX   in FUN_141dad220  (constructor)
0x141dad2a4  LEA RAX,[0x1451fbbd8]  MOV [RCX],RAX   in FUN_141dad290  (destructor)
```

**3. The constructor writes only a default; `Init` writes the per-instance id and the cascade index.**
`FUN_141dad300` (vtable slot 1 of the 4..7 class) is called by the factory with the pass index:

```c
*(u32 *)(param_1 + 1) = param_2;                       /* this+0x08 = pass index */
*(u8  *)((longlong)param_1 + 0xc) = param_3;
iVar1 = (int)param_1[1];
if (iVar1 == 4) { *(u32 *)(param_1 + 0x1f) = 5; *(u32 *)(param_1 + 0x2c) = 0; }
else if (iVar1 == 5) { *(u32 *)(param_1 + 0x1f) = 6; *(u32 *)(param_1 + 0x2c) = 1; }
else if (iVar1 == 6) { *(u32 *)(param_1 + 0x1f) = 7; *(u32 *)(param_1 + 0x2c) = 2; }
else if (iVar1 == 7) { *(u32 *)(param_1 + 0x1f) = 8; *(u32 *)(param_1 + 0x2c) = 3; }
```

`param_1` is `longlong *`, so `param_1 + 0x1f` is **byte 0xf8** and `param_1 + 0x2c` is **byte
0x160**. Each instance therefore gets `id = passIndex + 1` at `+0xf8` and `cascade = 0..3` at `+0x160`.

**4. Slot 8 of that class reads exactly that field.**
`0x141dad210` = `8B 81 F8 00 00 00 C3` = `MOV EAX,dword ptr [RCX+0xf8]; RET`.

**5. Every singleton class instead bakes its id in as an immediate**, which is only possible because
one class serves one id:

| pass index | vtable | slot-8 body | returns |
|---:|---|---|---:|
| 0 | `0x1451fb550` | `33 C0 C3` (`xor eax,eax; ret`) | 0 |
| 1 | `0x1451fb640` | `B8 02 00 00 00 C3` | 2 |
| 2 | `0x1451fb5f0` | `B8 03 00 00 00 C3` | 3 |
| 3 | `0x1451fb5a0` | `B8 04 00 00 00 C3` | 4 |
| **4,5,6,7** | **`0x1451fbbd8`** | **`8B 81 F8 00 00 00 C3`** | **[this+0xf8] → 5,6,7,8** |
| 8 | `0x1451fb690` | `B8 09 00 00 00 C3` | 9 |
| 9 | `0x1451fbaa8` | `B8 0A 00 00 00 C3` | 10 |
| 10 | `0x1451fbcc8` | `B8 0B 00 00 00 C3` | 11 |
| 11 | `0x1451fb730` | `B8 0C 00 00 00 C3` | 12 |
| 12 | `0x1451fbb88` | `B8 0D 00 00 00 C3` | 13 |
| 13 | `0x1451fbd18` | `B8 0E 00 00 00 C3` | 14 |
| 14 | `0x1451fb6e0` | `B8 0F 00 00 00 C3` | 15 |
| 15 | `0x1451fbc78` | `B8 10 00 00 00 C3` | 16 |
| 16 | `0x1451fbc28` | `B8 11 00 00 00 C3` | 17 |
| 17 | `0x1451fbaf8` | `B8 12 00 00 00 C3` | 18 |
| 18 | `0x1451fb780` | `B8 13 00 00 00 C3` | 19 |

The getter returns `arrayIndex + 1` for indices 1..18 (0 for index 0), and the four cascades return
5, 6, 7, 8 from `Init` — the same rule, computed per instance because the class is reused.

**Verdict: passes 4..7 are one class instantiated four times, distinguished by an id at `+0xf8` and a
cascade index 0..3 at `+0x160`. They are not four classes, and no other pass class is a sibling of
them.**

**Correction to the vtable list in §1.4 and in the task brief.** The factory has cases for 12, 15 and
17 as well, so those classes exist in the binary; "never created (verified live)" is a *runtime*
property, not a missing class:

| pass index | vtable | state |
|---:|---|---|
| 12 | `0x1451fbb88` | class exists (`case 0xc`), never instantiated |
| 15 | `0x1451fbc78` | class exists (`case 0xf`), never instantiated |
| 17 | `0x1451fbaf8` | class exists (`case 0x11`), never instantiated |

In-memory BSim over all 16 pass classes puts 12 and 17 at 0.05–0.32 similarity to everything else —
unrelated code, not duplicates of an instantiated pass.

### B.6 "Elsewhere in the binary" — negative result

Querying all 255 vtable functions against the 5,592-name corpus (229 bases above the
self-significance floor) gives **10** matches to a named function outside the 39 classes, and the
best is 0.577:

| base | target | similarity |
|---|---|---|
| `0x141d9e4b0` (0x12 slot 18) | `0x141fdcd70 antlr3CommonTokenStreamSourceNew` | 0.577 |
| `0x141dab5a0` (pass base slot 2) | `0x14403d000 Reporter__RegisterCrashHandler__…` | 0.542 |
| `0x141da0ad0` (0x02 slot 10) | `0x14403d000 Reporter__RegisterCrashHandler__…` | 0.540 |
| `0x141d94490` (0x00 slot 10) | `0x14403d000 Reporter__RegisterCrashHandler__…` | 0.540 |
| `0x141d8a350`, `0x141d8cf00`, `0x141da49f0`, `0x141da6340`, `0x141d8c900` | `0x141fdcd70 antlr3CommonTokenStreamSourceNew` | 0.508–0.528 |

Zero matches ≥ 0.70. The only targets that appear at all are Ghidra library-identification artefacts
(`antlr3…`, `Reporter__RegisterCrashHandler`, `__crt_strtox…`) attached to engine code — the same
class of wrong symbol the rules already warn about (`?Bytes@WriteBytesCount@AK@@` on a 3-byte `ret`).
**There is no naming evidence for any renderer or pass class anywhere in the 5,592-name corpus**,
which is the expected outcome: those classes were named only because they log, and the ones that do
not log have no named sibling.

### B.7 Limits of these numbers

- **Coverage.** The corpus is 6,701 of 272,338 functions (2.5 %). "No match" means "no match inside
  the ingested corpus", never "does not exist in the binary".
- **Similarity ≠ identity.** LSH features normalise constants away. Two functions that differ only
  by a vtable constant or a field offset score 0.95–1.00 (§B.4). Every score above ~0.9 was therefore
  confirmed by reading the decompilation before being reported as a relationship.
- **Base-class dilution.** Slots 11/12/16/17/19 (renderers) and 2/7 (passes) are the *same address*
  in 13–22 vtables; they were excluded from the matrices, otherwise every class looks 1.00-similar to
  every other. Slot 8 getters (6-byte constants) were excluded for the same reason.
- **Significance floor.** 23 of 252 queried bases fell below BSim's self-significance of 15 (they are
  `ret` / `xor eax,eax` stubs); their match lists are meaningless and were not used.
- **Project state.** `ghproj_anim` now has 70 additional `FUN_` functions created for this pass
  (§B.1). No function was renamed and no comment or data type was changed.
- No debugger was attached; no live memory was read for this pass.

### B.8 Reproduction

```powershell
cd C:\Users\vadim\AppData\Local\Temp\opencode\annore

# 1. vtable slot lists (26 renderers + 16 pass classes)          -> bsim_vtables.json
python bsim_vt_dump.py

# 2. create the 70 slot functions that had no Function, save ghproj_anim
python bsim_mkfuncs2.py

# 3. build the H2 BSim database (no PostgreSQL needed)            -> bsim\anno_corpus2.mv.db
python bsim_build2.py          # 6,701 functions -> 19,268 records, 18.6 min

# 4. QueryNearest over all 255 slot functions                     -> bsim_matches2.json
python bsim_query2.py          # 430 query records, 0.3 s query

# 5. tables / matrices
python bsim_final.py           # per-slot cross-class matches
python bsim_matrix4.py         # 26x26 and 13x13 median matrices
python bsim_tables.py          # the markdown tables above
python bsim_passmem.py         # in-memory VectorCompare over all 16 pass classes

# 6. evidence
python bsim_refs.py 1451fbbd8  # one ctor + one dtor install the cascade vtable
python bsim_passid.py          # raw bytes of every pass slot-8 getter
& C:\Users\vadim\Desktop\IslandEditor-Old\tools\annore\ghidra.ps1 decomp 141c41ad0 141dad220 141dad300 141d89c70 141d86290
```

Scripts and raw outputs live in `%TEMP%\opencode\annore`: `bsim_final.log`, `bsim_matrix4.log`,
`bsim_tables.md`, `bsim_passmem.log`, `bsim_matches2.json`, `bsim_build2.log`.
