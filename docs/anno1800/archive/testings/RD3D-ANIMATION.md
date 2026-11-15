# RD3D-ANIMATION — animation / skinning / cloth simulation in `Anno1800.exe`

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-03 (mtime)
Supersedes: -        Superseded by: -

> **CORRECTION (verified by dumping both vtables).** This file labels the class at vtable
> `0x1451fcd60` as `CClothRenderer` with id `0x0f`. That is wrong.
>
> | vtable | slot 2 | slot 8 | slot 9 | identity |
> |---|---|---|---|---|
> | `0x1451fd108` | `141d860b0` → `constants_cloth.fxh` | `141d863b0` (`UpdateLOD`) | `141d866a0` (sim thunk → `0x14f97a4b0`) | **cloth renderer, id 0x05** |
> | `0x1451fcd60` | `141d88a70` → `constants_debug.fxh` | — | — | **debug renderer, id 0x0f** |
>
> The cloth bodies recovered below (`InitEffect 141d860b0`, `UpdateLOD 141d863b0`,
> `UpdateClothSimVertexSB 141d87840`, `BindClothResources 141d872a0`, `ResizeClothSimVertexSB
> 141d87cc0`, `UpdateWind 141d86930`) all belong to renderer **0x05**. The body of this file is
> still correct; only the renderer id/name is wrong.

Binary: `Anno1800.exe` (Anno 1800), renderer namespace `rd3d`, engine project `AnnoEngine`,
game project `Anno7` (`D:\Projects\Anno7\Source\Components\RenderEngine\...`).
Ghidra project: `...\annore\ghproj_anim` (program `Anno1800`, read-only, `-noanalysis`).
No usable MSVC RTTI: every name below is either a **logged literal** found with `AsciiFind`/`StrCtx`
or a **vtable/ctor** fact. Everything else is marked *inferred*.

Verbatim decompilations for every function in this document: `RD3D-ANIMATION-DECOMPILED.txt`
(one `===== FUNCTION AT <addr> =====` block each, 55 blocks).

---

## 0. How the pieces connect

```
CRenderEngine renderer factory  FUN_141c3e920  (switch on renderer id)
   case 0x00 -> FUN_141d93480  CMiscRenderer  (vtable 0x1451fcbe0, object 0x8e8)   <-- models + bone palette + instancing
   case 0x02 -> vtable 0x1451fc0f0 (props renderer, object 0xe8)                    <-- props
   case 0x0f -> FUN_141d887f0  CClothRenderer (vtable 0x1451fcd60, object 0x150)    <-- cloth
   case 0x10 -> FUN_141d8bdc0  ghost pass class (vtable 0x1451fce28, object 0x1c0)  <-- placement preview

CRDMeshManager   ctor FUN_142397940  (vtable 0x1452fa0b0)  -> .rdm meshes, animation instances, skeleton links
CClothManager    ctor FUN_141e504a0  (vtable 0x145208b38, global DAT_1462bc7f0)    -> CPU cloth solver
CMiscRenderer    global DAT_1462bc6b0 ; CClothRenderer global DAT_1462bc6e8
device           DAT_1462bc810 ; effect/technique manager DAT_1462bc728 ; render graph DAT_1462bc210
frame/time state DAT_1462bc7d0 + 0x4d60   (+0x34 = frame index, +0x3c = time)
```

---

## 1. `CClothRenderer`

* primary vtable **`0x1451fcd60`**, secondary vtable **`0x1451fcd40`** (embedded sub-object at `+0x20`, 4 slots)
* ctor **`0x141d887f0`**, dtor **`0x141d889d0`** (`operator delete(., 0x150)`) → object size **0x150**
* global instance `DAT_1462bc6e8`, renderer id **0x0f**, created at `0x141c3f1c5` inside `FUN_141c3e920`
* source file literal: `D:\Projects\Anno7\Source\Components\RenderEngine\Common\Renderer\ClothRenderer.cpp`
* passes (from the render-graph registration, pass id 7 twice): `Cloth Shadow`, `Cloth Reflection`, `Cloth`,
  `Transparent Cloth`

### 1.1 vtable dump (`0x1451fcd60`, 25 slots — the dump runs into the *next* class at `0x1451fce28`)

| slot | target | what it is |
|---|---|---|
| 0 | `0x141d889d0` | dtor; frees 0x150, clears `DAT_1462bc6e8` |
| 1 | `0x14006b010` | shared stub `return 1` |
| 2 | `0x141d88a70` | **Init**: loads `data/shaders/include/constants_debug.fxh` into effect slot `+0x28` |
| 3 | `0x141d88ae0` | **Release**: drops refs `+0x28`, `+0x30`, `+0xe0`; `FUN_141c431f0(+0x110)` |
| 4 | `0x14006b010` | shared stub `return 1` |
| 5–10 | `0x14004ee00` | CFG guard stubs (`_guard_check_icall`) |
| 11 | `0x141da1a20` | for each element of `[+8,+0x10)` call `vtbl+0x18` (release) |
| 12 | `0x141d89c30` | for each element of `[+8,+0x10)` call `vtbl+0x20` (release) |
| 13 | `0x141d88c00` | **Flush/DestroyResources**: releases `[+8,+0x10)`, drains deferred-delete lists `[+0x58,+0x60)` (allocator `+0x38`) and `[+0x90,+0x98)` (allocator `+0x70`), clears `+0xa8/+0xb0` and `+0xc0/+0xc8` |
| 14,15 | `0x140068c00` | shared stub `return 0` |
| 16 | `0x141da1a60` | create object via `vtbl+0x90`, push to vector |
| 17 | `0x141da1ac0` | erase from vector + `vtbl+0x98` |
| 18 | `0x141d89530` | **factory**: `new(0x1a08)`, vtable `0x1451ec580`, then `vtbl+8` (creates the cloth-sim object) |
| 19 | `0x141d84760` | generic "release COM object": `vtbl+0x10`, then `vtbl+0` |
| 20 | `0x145670d50` | **not code** (data read as code — decompiler `halt_baddata`) |
| 21 | `0x141d8c330` | 5-byte thunk → `0x14f97a4b0` (other module) |
| 22 | `0x141d8c390` | binds `cGhostDiffuseTex` + `cbGhost`; body uses `this-0x18`/`this+0x198` → it is a method of an **embedded pass sub-object**, not of the 0x150-byte renderer |
| 23 | `0x140068c00` | shared stub `return 0` |
| 24 | `0x145670c60` | **not code** (data read as code) |

The 6-entry runs of `_guard_check_icall` are not real methods; they are CFG placeholders that occur in
this engine's renderer interface layout (the same pattern repeats in the ghost class vtable at
`0x1451fce28` and in `CMiscRenderer` at `0x1451fcbe0`).

### 1.2 function table

| address | class::method | called-from | notes |
|---|---|---|---|
| `0x141d887f0` | `CClothRenderer::CClothRenderer` | `0x141c3f1c5` in `FUN_141c3e920` (factory case 0x0f) | builds `+0x28/+0x30` ref holders, 0x20-byte objects at `+0x38`/`+0x70`, vector `+0xa8` (elem 0x18 ×2), block `+0xb0..+0x148`; defaults `+0x124 = +0x128 = +0x12c = 0.5f` (`DAT_14550d700`), `+0x144 = +0x148 = 1.0f` |
| `0x141d889d0` | `~CClothRenderer` | vtable[0] | |
| `0x141d88a70` | `CClothRenderer::Init` | vtable[2] | `constants_debug.fxh` → effect `+0x28` |
| `0x141d88ae0` | `CClothRenderer::Release` | vtable[3] | |
| `0x141d88c00` | `CClothRenderer::DestroyResources` | vtable[13] | |
| `0x141d89530` | `CClothRenderer::CreateSimObject` | vtable[18] | `new(0x1a08)` |
| `0x141d860b0` | `CClothRenderer::InitEffect` | not resolved (indirect) | creates render-graph pass id 7 twice (`+0x60`, `+0xc4`), sets effect config `{4,1,8,4,0x100,8,0x10,2}`, compiles `data/shaders/include/constants_cloth.fxh` into `+0x70` |
| `0x141d863b0` | `CClothRenderer::UpdateLOD` | not resolved (indirect) | clamps frame stat `+0x3c` to **0x42** → `this+0xc0`; calls `0x141d88020`, `0x141d88420`; per-object triangle budget **320000** → decrement object LOD `+0xc8`; then submits passes with mask `0x70000000000000` |
| `0x141d86930` | `CClothRenderer::UpdateWind` | not resolved (indirect) | per-object wind; see §5.3 |
| `0x141d87060` | pass-range executor | not resolved | decodes `param_2` as `{count:16, start:16, pass:>>52}`; for cloth calls `FUN_141c850e0(obj, *(uint*)(pass+0xa0)*DAT_14550d460)` = **sim step with dt** |
| `0x141d872a0` | `CClothRenderer::BindClothResources` | **no direct caller** (only reachable via function pointer) | binds `cClothSimVertices` (17-char literal at `0x1451e9ee0`) and `cbCloth` (7-char at `0x1451e9ed8`) into a material; stores SRV at `+0x20`, CB at `+0x18`, sets ready-byte `+0x10` |
| `0x141d87840` | `CClothRenderer::UpdateClothSimVertexSB` | jump thunk `0x141d866a0` (`JMP 0x141d87840`); no E8 callers | see §5.2 |
| `0x141d87cc0` | `CClothRenderer::ResizeClothSimVertexSB` | from `0x141d87840` (args dropped by decompiler) | see §5.2 |
| `0x141d88020` | post-LOD update pass A | from `0x141d863b0` | 1012 B, body not analysed |
| `0x141d88420` | post-LOD update pass B | from `0x141d863b0` | 789 B, body not analysed |
| `0x141d896f0` | pass binder | not resolved | `cbOverdraw`, `psOverdraw` |
| `0x141d89c70` | pass binder | not resolved | |
| `0x141d8bdc0` | ghost class ctor | factory case 0x10 | vtable `0x1451fce28`, object 0x1c0, `constants_ghost.fxh` |
| `0x141d8c390` | ghost bind | vtable[22] (of cloth dump region) | `cGhostDiffuseTex`, `cbGhost` |

`CClothRenderer` has **no** compute effect, no dispatch, and no `.fx` of its own beyond
`data\shaders\fx\cloth.fx` (literal at `0x1451e37e0`, referenced from `0x141c37150`).

---

## 2. Skeletal animation

### 2.1 `.rdm` animation descriptor — 0x28 bytes (`FUN_141dbd170`)

Reader uses the engine's name-keyed XML/binary reader (`FUN_1400903e0` = value by name,
`FUN_140077d90` = bool by name). Fields:

| offset | name literal | type |
|---|---|---|
| `+0x08` | `StartTime` (`DAT_1450df3b0`) | float |
| `+0x0c` | `EndTime` (`DAT_14510ba68`) | float |
| `+0x10` | `GUID` (`DAT_1450580ec`) | id |
| `+0x14` | `Looped` | bool |
| `+0x18` | `ModelID` | id |
| `+0x1c` | `SkeletonID` | id |
| `+0x20` | `BoneID` | id |

`CRDMeshManager` (ctor `0x142397940`, vtable `0x1452fa0b0`) owns the animation instances:
creates the critical section literal `CRDMeshManager::m_AnimationInstanceCriticalSection`
(`0x1452fa030`) and stores the name `SkeletonLinks` (`0x1452fa068`) at `+0xc8`.

### 2.2 Animation instance / tracks

Per-instance object (also the object at renderer-instance `+0x60`), updated per frame by
`FUN_141cab980` and `FUN_142399c10`:

| offset | meaning | evidence |
|---|---|---|
| `+0x18 / +0x20` | vector of **0x20-byte pose accumulators**, one per sub-object | `FUN_142399c10`, `FUN_142399ea0` |
| `+0x30` | `std::map` of animation tracks (RB-tree) | `FUN_142399c10`, `FUN_142399ab0` |
| `+0x10` | model/mesh; `+0x10->+0x90` = array of per-sub-object bone-link arrays | `FUN_142399ea0` |
| `+0x60` | animation container used by the model instance | `FUN_141cab980` |

Pose accumulator (0x20 B): `+0x00` pointer to `count × 0x1c` per-bone values, `+0x08` end,
`+0x18` accumulated weight. **Per-bone pose value = 0x1c bytes = `float3 translation; float4 quaternion;`**
(the loop advances `pfVar9 += 7` floats; translation read at `pfVar9[-5..-3]`, quaternion at `pfVar9[-2..+1]`).

Track (RB node payload, read in `FUN_141cab980` / `FUN_142399c10`):

| offset | meaning |
|---|---|
| `+0x10` | clip pointer (0x28-byte descriptor from §2.1) |
| `+0x18` | start frame (uint) |
| `+0x1c` | end frame (uint) — expired when `< current frame` |
| `+0x24` | speed (time units per frame) |
| `+0x28` | weight scale |
| `+0x30` | current animation time (float) |
| `+0x34` | last frame index (uint) |
| `+0x38` | blend start frame, `+0x3c` blend length |
| `+0x40` | blend-from weight, `+0x44` blend-to weight, `+0x48` resulting weight |

Time advance (identical in both functions):
`t += (frame - lastFrame) * speed;  f = clamp((frame - blendStart)/blendLen, 0,1);
weight = ((1-f)*w0 + f*w1) * weightScale;` then the weight is accumulated into the
sub-object accumulator (`acc+0x18 += weight`) and the channel is sampled by `FUN_142398f80`.

### 2.3 Skeleton links — 0x58 bytes

Pool proof: `FUN_1423aab60` allocates blocks of `0x800 × 0x58` bytes (`0x2c008`).
Field use (`FUN_142399ea0`, `FUN_14239c340`, `FUN_142399c10`):

| offset | meaning |
|---|---|
| `+0x00` | `float3` local translation (scaled by `1/weight` before use) |
| `+0x0c` | `float4` local rotation quaternion (normalized, re-normalized in place) |
| `+0x3c` | `int32` parent joint index, **-1 = root** (root is concatenated with the object matrix) |
| `+0x40` | `float3` link/bounds centre |
| `+0x4c` | `float3` link/bounds extent |
| `+0x1c..+0x3c` | NOT RESOLVED |

The `.rdm` side of the same data is read by `FUN_141c15fc0` / `FUN_141c272f0` / `FUN_141c2d860`:
`ParentJointOffset`, `ChildJointOffsetOS`, `Stiffness` (float at `+0x00`, two vec3s at `+0x04`, `+0x0c`).
That is the authored joint/cloth-constraint block (Anno's "stiffness" joints).

### 2.4 Bone matrix evaluation (`FUN_142399ea0`)

```
in: param_1 = animation instance, param_2 = out matrix array,
    param_3 = sub-object index, param_4 = object-to-world matrix (float4x4)
acc  = *(param_1+0x18) + param_3*0x20            // pose accumulator
bones= *(*(param_1+0x10)+0x90) + param_3*8       // array of 0x58-byte links
if (acc->weight == 0)  fill all matrices with param_4 (copy 0x30 B each)
else for each bone b:
    normalize quat;  t /= acc->weight;
    M3 = quat -> 3x3 ;  parent = b->parent
    if (parent == -1)  M = M3 * param_4        // root: object matrix
    else               M = M3 * out[parent]    // 3x4 concat
    out[b] = M                                  // 12 floats at out + b*0x30
```

Output stride **0x30 bytes = 12 floats**, written at `out + boneIndex*0xc` floats. This is the exact
layout of the GPU palette (below).

### 2.5 GPU palette — `cModelMatrixBuffer`

Producer/uploader: `CMiscRenderer` (renderer id 0, vtable `0x1451fcbe0`, ctor `0x141d93480`, object 0x8e8).

* The renderer keeps a **CPU vector of 0x30-byte matrices** at `+0xc0 .. +0xc8` (begin/end).
  `FUN_141cab980` grows it with `FUN_141ced200(+0xc0, count)` where
  `count = *(int*)(model + 0xc8 + lod*0xa0) + currentCount` — i.e. **bones-per-LOD from the mesh**
  (`model = instance+0xb0 ?: instance+0x10->+0xd0`; LOD stride **0xa0**, bone count at **+0xc8**).
* `FUN_141d94110` (slot 8, per-frame update) creates/caches the GPU buffer:
  * `count = (*(+0xc8) - *(+0xc0)) / 0x30`
  * capacity `= (count + 0xfff) & 0xfffff000` (**multiple of 4096 matrices**)
  * `device->CreateBuffer({size = cap*0x30, stride = 0x30, 1})`, name **`ModelMatrixBuffer`**
    (literal `0x1451fe1b8`, 17 chars), cached in a map keyed by capacity at `+0xd8`,
    buffer object stored at `+0xe8`.
* `FUN_141d944d0` (slot 11) uploads it:
  ```
  if (+0xe8 && !+0xf0) { +0xf0 = 1;
      state-transition(+0xe8, 0xc);            // COPY_DEST
      p = Map(+0xe8, 0,0,0,0);
      memcpy(p, +0xc0, ((+0xc8 - +0xc0)/0x30)*0x30);
      Unmap(+0xe8, 0);
      BindSRV(+0xb0, +0xe8, slot=3, 0, 0xff, 0); }
  ```
  → **the whole palette is re-uploaded every frame through a mapped buffer (no UAV, no compute skinning).**

### 2.6 Palette layout (verified)

| property | value |
|---|---|
| element size | **0x30 bytes = 12 floats** |
| element = | 3 rows × `float4`, row-major (`float3x4`), translation in column 3 (`+0x0c,+0x1c,+0x2c`) |
| capacity | `(bones + 4095) & ~4095` matrices, min 1 page; buffer `ModelMatrixBuffer` |
| indexing | global palette; each instance stores its **base matrix index in bits 0..19 of `instance+0x50`**, LOD in bits 20..31 |
| bone count | per mesh **per LOD**: `*(int*)(mesh + 0xc8 + lod*0xa0)` |
| consumer | bound as SRV named `cModelMatrixBuffer` (`CMiscRenderer+0x48`), i.e. shader reads `palette[base + BoneID]` |
| per-vertex influences | `NumBonesPerVertex` from the `.rdm` mesh, clamped to **16**, injected as shader define `NUM_BONES_PER_VERTEX` (`FUN_141ca86b0`) |
| convention | row-vector (`mul(float4(pos,1), M)`); `FUN_14239c340` transposes the 3x4 into a 4x4 with translation in the last row for CPU bounds maths |

### 2.7 Skinned-mesh bounds (`FUN_14239c340`)

Evaluates the skeleton at frames `0, 100, 200, ...` up to the clip's max bone extent, converts each
0x30-byte bone matrix to a 4x4 and transforms each sub-object's bounding centre
(`link+0x40`) to get an animated AABB. Confirms the matrix semantics used in §2.5/2.6.

### 2.8 Vertex skinning data in the shipped mesh

`FUN_141ca8e70` (mesh/sub-mesh descriptor):

| offset | name literal |
|---|---|
| `+0x20` | `Name` (`DAT_145050348`) |
| `+0x40` | `ShaderID` / `ShaderIndex` |
| `+0x48` | `VertexFormat` |
| `+0x68` | `NumBonesPerVertex` |
| `+0x70` | material/technique (`FUN_141ec99b0`) |

`FUN_141ce2090` is the input-layout generator: it maps the **compiled shader's** semantics to
DXGI formats. Semantic table in `.xtext` at `0x1451ec520..0x1451ec668`:
`SV_POSITION`, `NORMAL`, `TANGENT`, `BINORMAL`, `TEXCOORD`, `COLOR`, **`BLENDWEIGHT`**, **`BLENDINDICES`**,
plus the type literals `float` (`0x14509637c`), `sint` (`0x1451ea76c`), `uint` (`0x1451ec64c`).
Semantic → index: position 0, normal 1, tangent 2, binormal 3, texcoord 4, color 5,
**blendweight 6, blendindices 7**. Format comes from the shader declaration:
`float` → FLOAT variants `(n-1)`, `sint` → `+10`, `uint` → `+14` (UINT).

Consequence: the bone index/weight element **format is not hard-coded in the binary** — it is taken from
the shader variant that the mesh's `VertexFormat` + `NUM_BONES_PER_VERTEX` selects. The binary proves the
*semantics*, the *order* and the *influence count limit (≤16)*, not the byte offsets in the vertex stream.

---

## 3. Prop / model instancing

`CMiscRenderer` = renderer id **0** (`FUN_141d93480`, vtable **`0x1451fcbe0`**, object **0x8e8**,
global `DAT_1462bc6b0`). It renders the skinned model instances and owns the palette.

Per-instance object (array `renderer+0x70 .. +0x78`):

| offset | meaning |
|---|---|
| `+0x10` | mesh/model pointer |
| `+0x48` | material vtable (used for sub-mesh masks) |
| `+0x50` | **bits 0..19 = palette base matrix index, bits 20..31 = LOD** |
| `+0x5c` | flags; bits 1..3 = LOD group (`(b>>1)&7`, stride 0xa0) |
| `+0x60` | animation instance (§2.2) |
| `+0xb0` | mesh override, else `+0x10->+0xd0` |

Buffers:

| name literal | where | layout |
|---|---|---|
| `cModelMatrixBuffer` (`0x1451fe138`) | SRV `CMiscRenderer+0x48` | 0x30-byte matrices, §2.6 |
| `cModelInstanceDataBuffer` (`0x1451fe1f0`) | SRV `+0x50`, **only when `FAST_DX12_MODEL_RENDER_PATH`** | NOT RESOLVED (stride not found) |
| `cModelGPUCulledInstanceData` (`0x1451fe1d0`) | `+0x878` | NOT RESOLVED |
| `ModelBatchDataBuffer\|%u` (`0x1451fe1a0`) | `+0x210`, mapped ptr `+0x218`, SRV `+0xb8` | **16-byte records**, capacity `next_pow2(total)`, min **0x800**; created with `CreateBuffer({size=cap*0x10, stride=0x10,1})`, transitioned to state `(0,1)` = UAV |
| `cPropGPUCulledInstanceData` (`0x1451ffb50`) | `FUN_141da1800` (prop renderer) | NOT RESOLVED |

Batching (`FUN_141d95d60` → `FUN_141d959f0`): instances are histogrammed into **11 groups × 19 buckets**
at `renderer+0x220` (0x344 bytes, cleared every frame), each cell accumulating **triangle count**
(`(indexCount/4)*2`), then prefix-summed into the 16-byte batch records.
`FUN_141d94110` issues the draws in at most **12 chunks** of about `count/50` instances each.

GPU culling: `FUN_141d93740` compiles compute effect **`data/shaders/fx/model_culler.fx`**
with define **`MODEL_CULLER_THREAD_GROUPS_X` (default 0x200)**, stored at `+0x8b8`.
So model culling is a GPU compute pass; **skinning is not** — the palette is CPU-evaluated and uploaded.

Prop renderer (id **2**, vtable `0x1451fc0f0`, object `0xe8`, global `DAT_1462bc688`) binds
`cPropGPUCulledInstanceData` in `FUN_141da1800`. Its per-pass slots live at `0x141da04c0..0x141da9d00`.
Props are instanced the same way (instance data + GPU cull); whether props are *also* skinned is
NOT FOUND (no palette writer was found in the prop renderer).

---

## 4. Cloth simulation — CPU, not GPU

### 4.1 `CClothManager`

* ctor **`0x141e504a0`**, vtable **`0x145208b38`**, global **`DAT_1462bc7f0`**, name literal `CClothManager`.
* wind zones: `+0x130` array of **0x14-byte** records `{ float3 position; float radius; float strength; }`
  (read in `FUN_141d86930`).
* global wind: `DAT_1462bc7c8 + 0x28/+0x2c/+0x30`.
* `FUN_141e50a00` (**Update/Flush**): for every registered cloth, if its sim `+0xa0` is ready
  (`*(+0xa0) != 0 && *(+0xa0+8) != 0`) run the sim entry, then drop it; then process a
  rebuild list `+0x118..+0x120` (`flag & 1`, `flag & 2`, step index `+0x38`, callback `FUN_141c7f4f0`).

### 4.2 Cloth object (0x150-ish, sim state)

| offset | meaning |
|---|---|
| `+0x40 .. +0x78` | 4x4 object/bind matrix (m00..m33) used to skin the rest cloth onto the animated model |
| `+0xa0` | sim data: `+0x38` LOD count, `+0x40` array of LOD pointers |
| `+0xa8` | flags (bit 0x80000 used by `FUN_141c84b10`) |
| `+0xaa` | flags: `0x10` = still settling, `0x18/0x20/0x40/0x80` = dirty/upload bits |
| `+0xab` | pin-strength threshold |
| `+0xc0` | LOD cap from the frame stat (clamped to 66) |
| `+0xc4` | current LOD, `+0xc8` target LOD |
| `+0xcc` | "needs re-bind" test value |
| `+0xd4` | **base vertex index inside `m_pClothSimVertexSB`** |
| `+0xd8..+0xe0` | array of external force providers (vtable: `+8` = enabled, `+0x20` = apply) |
| `+0xf0` / `+0xfc` | two `float3` wind results (see 4.4) |
| `+0x108` | pin weights, 4 B / vertex |
| `+0x110` | previous positions, 12 B / vertex |
| `+0x118` | current positions, 12 B / vertex |
| `+0x120` | accumulated force, 12 B / vertex |
| `+0x138` | **render/sim vertex array, 24 B / vertex** (source of the GPU upload) |
| `+0x150` | constraint block (`count = (end-begin)>>5`, 0x20-byte entries) |

Per-LOD record (`puVar3`, from `sim+0x40 + lod*8`):

| offset | meaning |
|---|---|
| `+0x00` | vertex count |
| `+0x18` (`[6]`) | `->+0x10` = rest positions, 12 B / vertex |
| `+0x38` (`[0xe]`) | `->+0x10` = per-vertex flags (4 B; bit 0 = pinned) |
| `+0x58` (`[0x16]`) | `->+0x10` = per-vertex constraint partner index (4 B) |
| `+0x78` (`[0x1e]`) | `->+0x10` = per-vertex rest length (4 B) |
| `+0x80..+0x88` | array of pinned vertex indices (4 B each) |
| `+0x180` | per-LOD cost/count multiplier used by the triangle-budget test |
| `+0x1e0` / `+0x1e8` | LOD-refinement constraint count / triples `(i,j,k)` of vertex indices |
| `+0x218` (`[0x86]`) | force/wind scale (float) |

### 4.3 Simulation step — `FUN_141c850e0(cloth, dt)`

1. **LOD propagation**: for LODs above the current one, for each triple `(i,j,k)`:
   `pin[k] = (pin[i]+pin[j])*0.5`, `prev[k] = (prev[i]+prev[j])*0.5`, `pos[k] = prev[k]`
   (`DAT_14550d700` = 0.5f).
2. **Bind to animation**: transform the rest positions of the current LOD by the object matrix
   `+0x40..+0x78` into `prev`, copy into `pos` (skinning the cloth to the animated attachment).
3. Zero forces (`+0x120`, `count*12`), run constraint passes `FUN_141c83640`, `FUN_141c83830`.
4. **Pin relaxation**: for pinned vertices, if the per-vertex strength byte `< +0xab` → pin = 0,
   else `pin = min(1, pin*k + k2)` and keep flag `0x10` while `pin < 1`.
5. `FUN_141c830a0` applies gravity + the two `float3` wind vectors (`+0xf0`, `+0xfc`).
6. **Distance constraint pass**: for each vertex `i` with partner `j`, `d = prev[j]-prev[i]`,
   `len = |d|`, `corr = len - restLen[i]*k`; if `corr > 0` move `i` along `d` by `corr`.
7. **Iteration count is LOD-driven**:
   `n = (int)(pow(DAT_14550da28, lodIndex) * DAT_14550da60 - DAT_14550d9f8)`;
   loop `(n-2)` times: `FUN_141cf07f0` (solve) + `FUN_141c83590` (Verlet integrate),
   then one `FUN_141cf0d80` + `FUN_141c83590`.
   → LOD 0 gets the most iterations, higher LODs fewer (exponential falloff).
8. **Pin to bind pose**: `pos = lerp(pos, M*restPos, pinWeight)` for pinned vertices.
9. **External forces**: for each provider in `+0xd8..+0xe0`, if `vtbl+8()` != 0 call
   `vtbl+0x20(+0x80, prevPos, 12, pos, 12, vertexCount, dt * strength)` — the wind/attachment interface.
10. Final constraint passes `FUN_141c83640`, `FUN_141c83830`, `FUN_141c83ac0`, `FUN_141c83f50`,
    `FUN_141c848a0` (normals), clear flag `0x40`, `+0xc4 = +0xc8`.
11. `FUN_141c84da0` (called when the cloth is dirty) resets everything from the LOD's rest data:
    `pin[i] = (flags[i]&1) ? 1 : 0`, `prev = rest`, `pos = rest`, zero forces, set flags `0x18`,
    `FUN_141c84b10`, `FUN_141c850e0(cloth, 0)`.

`FUN_141c84b10` recomputes the cloth AABB (`+0xac..+0xc4`, gated by flag `0x80000`); `FUN_141c7f4f0` is the
rebuild kick that pushes the `+0x60/+0x68/+0x70` buffers into a renderer-visible range (`FUN_140929de0`).
`rd3d::CClothEdgeTessellator::TessellateEdges` (`0x141c7c330`,
`Common\Cloth\ClothEdgeTessellator.cpp`) is the CPU edge-tessellation used to build cloth geometry.

### 4.4 Wind (`FUN_141d86930`)

For each cloth object: if inside a wind zone (distance < `radius * k`), accumulate
`dir * (1 - d/(radius*k)) * strength` clamped by the global wind strength; otherwise use the global
wind vector `DAT_1462bc7c8+0x28..+0x30` modulated by two time-based sin/cos terms
(`FUN_14499aa00`/`FUN_1443fe4c0`, time = `frameTime * const`).
Result is written as two `float3` at `obj+0xf0` (x,y) and `obj+0xfc` (z + second vector), scaled by
`0.0..1.0` from `(frameTime - k) / k2` and by `*(float*)(obj+0xc0)`.

### 4.5 GPU buffers of the cloth renderer

| object | creation | layout |
|---|---|---|
| `m_pClothSimVertexSB` (`0x1451fdd00`) | `ResizeClothSimVertexSB` `0x141d87cc0` | **structured buffer, stride 0x18 (24 B)**, capacity `next_pow2(needed)` with **minimum 0x1000 elements**, `CreateBuffer({size=cap*0x18, stride=0x18,1})`; old buffer released through `device->vtbl+0xf8` |
| `cClothSimVertices` (`0x1451e9ee0`) | bound in `BindClothResources` `0x141d872a0` | SRV of the above (`+0x20` of the binding record) |
| `cbCloth` (`0x1451e9ed8`) | same | constant buffer (`+0x18`) |
| effect | `InitEffect` `0x141d860b0` | `data/shaders/include/constants_cloth.fxh`, passes `data\shaders\fx\cloth.fx` |
| overdraw pass | `0x141d896f0` | `cbOverdraw`, `psOverdraw` |

`UpdateClothSimVertexSB` (`0x141d87840`), per frame, when `[+0xa8,+0xb0)` (cloth list) is non-empty and
`+0xd8` (sim vertex capacity) != 0:

```
ResizeClothSimVertexSB(this, needed)                 // grows the SB (pow2, min 0x1000)
p = Map(+0xd0, 0,0,0,1);  if (!p) log("pMapped\n") and bail
for each cloth obj in [+0xa8,+0xb0):
    obj->flags(+0xaa) &= 0x7f                        // clear "needs upload"
    lod   = min(obj->lod(+0xc4), 10, sim->lodCount)
    count = *(uint*)*(sim->lodTable + lod*8)         // vertex count for that LOD
    if (count + obj->base(+0xd4) <= this->+0xd8)     // fits the SB
        memcpy(p + obj->base(+0xd4)*0x18, obj->+0x138, count*0x18)
Unmap(+0xd0, 1);
if (list not empty) list.end = list.begin             // consumed
```

So: **24 bytes per simulated cloth vertex**, uploaded CPU→GPU with `Map/memcpy/Unmap` at
`base*0x18`, `base` = `obj+0xd4`, count = the object's current-LOD vertex count.
The 24-byte record is the per-vertex position/normal pair (12 B positions live at `+0x118`,
12 B normals are produced by `FUN_141c848a0`); the exact field split is *inferred*, the 0x18 stride
is verified by the allocation, the memcpy and the `*0x18` addressing.

### 4.6 Dispatch

**There is no compute dispatch for cloth.** Evidence:
* the only shader assets for cloth are `data\shaders\fx\cloth.fx` and `constants_cloth.fxh`;
  searching the whole image for UTF-16 `cloth` yields exactly those two, and ASCII `CCloth`
  yields only the renderer, the tessellator and the manager;
* the only compute effect in the model/cloth area is `data/shaders/fx/model_culler.fx`
  (`FUN_141d93740`) and it belongs to `CMiscRenderer`, not to cloth;
* the cloth vertex buffer is written by the CPU every frame through `Map` (§4.5);
* the solver itself (`FUN_141c850e0`, `FUN_141cf07f0`, `FUN_141c83590`, `FUN_141c83640`,
  `FUN_141c83830`, `FUN_141c83ac0`, `FUN_141c83f50`, `FUN_141c848a0`) is plain scalar CPU code
  over `+0x108/+0x110/+0x118/+0x120` arrays.

Cloth LOD: `UpdateLOD` clamps the frame stat to 66 and enforces a **320000 triangle** budget by
decrementing each object's target LOD (`+0xc8`).

---

## 5. Animation time source

* Global frame/time state: `*(longlong*)(DAT_1462bc7d0 + 0x4d60)`:
  * `+0x34` = **frame index** (uint, monotonically increasing),
  * `+0x3c` = **time** (uint/float, multiplied by `DAT_14550d460` to get seconds in the wind code),
  * `+0x30` = also read as a time value in `FUN_141d86930`.
* Animation tracks advance by *frame deltas* (`FUN_141cab980`, `FUN_142399c10`):
  `t += (frame - lastFrame) * speed`, i.e. animation time is driven by the render frame counter, not
  by a per-instance clock. Expiry uses the clip `EndTime` (`track+0x1c`) against the same frame index.
* Authored per-object animation parameters are read by `FUN_141ccb370`
  (`Conditions` `+0x18`, `AnimationTime` `+0x20`, `AnimationMode` `+0x24`).
* Upload: no dedicated time constant buffer was found. Time reaches the GPU only indirectly
  (wind forces → `cbCloth`, animated transforms → `ModelMatrixBuffer`, matrices already time-evaluated).
  The cloth path also uses the pass object's `*(uint*)(pass+0xa0) * DAT_14550d460` as the sim `dt`.

---

## NOT FOUND

| item | evidence that ruled it out |
|---|---|
| Owner class / name of the frame-time singleton at `DAT_1462bc7d0+0x4d60` | no literal, no ctor reference found; only field reads at `+0x30/+0x34/+0x3c`. Would need the writer of `+0x3c`, not located within this scope. |
| Exact `.rdm` vertex byte layout (stride and offsets of `BLENDINDICES`/`BLENDWEIGHT`) | the binary derives the element format from **shader reflection** (`FUN_141ce2090`), not from a mesh-side table. Only the semantics, semantic order (6/7) and the ≤16 influence limit are provable. The `VertexFormat` value at mesh `+0x48` is an opaque id whose decoder was not found. |
| `cModelInstanceDataBuffer` stride/layout | only bound (`FUN_141d956d0`, `+0x50`) under `FAST_DX12_MODEL_RENDER_PATH`; the creation site uses no `InstanceData` name literal and was not located. |
| `cModelGPUCulledInstanceData` / `cPropGPUCulledInstanceData` layouts | only bound (`+0x878`, `FUN_141da1800`); no creation site with a discoverable stride. |
| `ModelBatchDataBuffer` 16-byte record fields | the record is produced/consumed by `model_culler.fx` (GPU) and the indirect draw; the CPU only sizes it. No CPU writer found. |
| Whether props are skinned as well as instanced | prop renderer (`0x1451fc0f0`, object 0xe8) binds `cPropGPUCulledInstanceData` but no palette upload; `cModelMatrixBuffer` is only used by `CMiscRenderer`. Not proven either way. |
| Shader register/slot of `cModelMatrixBuffer` | binding is `BindSRV(buffer, slot=3, 0, 0xff)` inside `FUN_141d944d0`; the *descriptor-table index* depends on the effect layout in `constants_model.fxh`, which is not in the binary. |
| Skeleton-link fields `+0x1c..+0x3c` | only `+0x00`(pos), `+0x0c`(quat), `+0x3c`(parent), `+0x40`, `+0x4c` are read by the decompiled evaluators. |
| `CClothRenderer` slots 20 and 24 | both point into data (`0x145670d50`, `0x145670c60`) and decompile to `halt_baddata`; they are not code. |
| Direct caller of `UpdateClothSimVertexSB` / `BindClothResources` | `CallScan` over the whole image finds only the 5-byte `JMP` thunk at `0x141d866a0`; the real call is through a function-pointer table (no `RefTo` either). |
