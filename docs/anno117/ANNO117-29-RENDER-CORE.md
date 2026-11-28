# ENGINE-117-RENDER-CORE — the Anno 117 render frame, pass registry, culling, streaming and submission

Game: 117        Topic: engine
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -
**Date:** 2026-11-14. **Game:** Anno 117, `Bin\Win64\Anno117.exe` (396,163,064 B, image base
`0x140000000`, sha256 `7a95636a8c8818e3e9be25d08753cc84ce64221e862f8f54a26afc4013493e6f`).
**Project:** `ghproj_117` — `ghidra.ps1 --game 117 info` verdict `OK`, `functions 208384`,
`instructions 0` (no pre-analysis), `strings 1359` defined, so every decompile below was made
**on demand** and every function boundary was resolved through `.pdata`
(`python -I tools\annore\pe_unwind.py <exe> <rva>`) before it was called a function.

Nothing under `src\` was modified, and no file under `tools\annore\` was edited; the only writes were
this document and the two tables next to it:
[audit/pass-registry-117.csv](../evidence/117/pass-registry-117.csv) (the 162 registrations) and
[audit/pass-impl-117.csv](../evidence/117/pass-impl-117.csv) (the same rows joined to their thunk,
implementation target and variant, §1.2c). (The Ghidra install in
`tools\Ghidra_12.3-DEV_2026-11-24` — then `tools\ghidra_12.2_PUBLIC` — may have written its own
language cache/lock files, e.g. `x86-64.sla.lock`, as
it always does when a processor module is used.) No game was launched, no debugger attached, no
`ReadProcessMemory`. Scratch artefacts (decompiled bodies, disassemblies, the parsed registration
table, the decoded thunk list) are in `%TEMP%\re117\`.

This document is the 117 counterpart of
[ENGINE-PERFORMANCE-2026-11-13.md](../anno1800/ANNO1800-19-PERFORMANCE.md) (1800). It does **not**
re-derive anything about 1800; every 1800 address below is quoted from that document and marked
*ADOPTED*.

Confidence labels are those of [RULES.md](../RULES.md): **CONFIRMED** = the instruction (or the
shipped string/data) proves it and a second method agrees; **INFERRED** = read from proven
instructions but a branch, caller or consumer was not observed; **NOT FOUND** = searched, and the
search is listed in §8.

### Verification status of the claims in this document

RULES rule 1 requires an instruction, not pseudo-C. These claims were checked with
`ghidra.ps1 verify` / `disasm` and the instructions are quoted at each site:

| claim | verified by |
|---|---|
| pass dispatch = byte list at `engine+0x270` + `vtable+0x18` | `verify 0x1422b67b0` (`0x1422b694f…0x1422b6987`) |
| registration argument roles (pass id / MT slot) | `disasm 0x1422b2700 0x1422b27d0` |
| frame stage markers and their order | `hex 0x1455c79e0` + the six `LEA RDX,[…]` sites |
| `BeginFrame` MT-slot loops, `engine+0x240` loop | `verify 0x1422b6180` |
| "at most 3 mesh-cluster loads in flight" | `verify 0x1423e73b0` (`1423e73fc CMP dword ptr [RSI+0x2c],0x3`) |
| visibility-tree stride and visitor slots | `verify 0x14a813540` |
| LOD constants 2,304,000 / 1200 / 512 | `const 0x14638cf10 0x14638cde8 0x14638cd9c` |
| texture residency budget | `verify 0x1423fd460` (instruction list in §3.5) |
| geometry submit call | `verify 0x1424384a0` (`1424388ae CALL qword ptr [RAX + 0x58]`) |
| per-kind container scaling `(kind+0x46)*0x10` | `verify 0x142432860` (`142432891 LEA`, `142432895 SHL`) |
| `Terrain Shadow` gate | `disasm 0x1423ef9b0` (instruction list in §4.5) |

The following are **decompiled-body only** — the decompiler's reading of P-code — and are labelled
that way where they appear: the six rows of the tiled-resolve table (§1.5b), the cluster-tree record
stride and field offsets (§3.1), the 0x30-byte record's field order (§1.2), the resolve work-item model
(§1.5b), the five-slice loop and the meanings of the `0x198`/`0x1a8`/`0xe0`/`0xe8` slots, the
object-container node layout and the per-node emit of the shadow pass (§4.5), the `settings+0xe8` /
`settings+0x1dc` offsets in §2.4b, and the record walk
inside the emit (§4.4). The `Terrain Shadow` container
offset that was previously written as `+0x4b0` is **withdrawn** — the instructions do not contain it
(§4.5).

Function-entry claims follow RULES rule 2: every address called a function was resolved with
`pe_unwind.py` (`.pdata`) or is the target of a `CALL`/`JMP`. A random sample of 15 of the 94 thunk
targets gives **14 `.pdata` begins**; the fifteenth (`0x14230bd30`) has **no `RUNTIME_FUNCTION`**, i.e.
it is an entry reached by tail jump without unwind data, not a mid-function address on the evidence
available.

---

## 0. Short answer table

| question | answer | confidence |
|---|---|---|
| **frame structure** | `CRenderEngine::BeginFrame` walks a **49-entry `MT_*` slot array** at `engine+0x90`; the pass dispatch itself is in `CRenderEngine::ExecuteRenderPasses`, which **`CRenderInterface::EndFrame` calls** (`1422c928f`), walking a **byte array of pass indices** at `engine+0x270..+0x278` and calling `pass->vtable[0x18]`. The ordered stage markers inside it are `PRERENDER (Main)` → one `PRERENDER: <MT_…>` per slot → `EXECUTE_RENDER_PASSES` → `POST_RENDER` → `RESET` → `PRESENT`. 162 `(pass, MT)` bindings are registered once at `0x1422a9fa0` over **29 pass ids**, and each binding carries its own **variant thunk** into one of **94 implementations** (§1.2c). | **CONFIRMED** |
| **culling** | CPU: `rd3d::CVisibilityTree::ForAllObjects` (0x14a813540) walks 0x50-byte nodes and calls a visitor per object. GPU: `model_culler.fx` (`ModelGPUCull_*`, `MODEL_CULLER_THREAD_GROUPS_X`), a **terrain-shadow cull** result buffer + draw args, and grass indirect draw args. | CONFIRMED (existence and shape); **the per-node terrain predicate is NOT FOUND** |
| **LOD** | **117 has its own projected-size predicate, not 1800's — see §2.4c (correction, 2026-11-15).** `FUN_1423ed940` (the cluster-tree descent) accepts a cluster when `P <= 1.0` or `level == 0`, and adds an **expand arm at `P >= 2.0`**. `P = (error / (max(0.001, d) · 2tan(fov/2))) / K`, with `K = 2^bias · 512 / h`, `h` shrunk by `sqrt(factor·2,304,000 / area)` and floored at **1200** (`FUN_1423eeef0`, `FUN_1423ef0b0`, `FUN_1423ef120`; constants `2304000.0` `0x14638cf10`, `1200.0` `0x14638cde8`, `512.0` `0x14638cd9c`). Level ladder from `island+0xd0` (min) / `+0xd4` (max), resolution `baseRes << level`. | **CONFIRMED** (predicate) / **INFERRED** (the 0.5/0.125 output scale and the `[0x14735b590]+0x160` multiplier) |
| **streaming** | the terrain streaming unit is a **mesh cluster** (`CTerrainMeshClusterTree::LoadMeshCluster(uint,uint,uint,bool,bool)`), with **at most 3 loads in flight** (`0x1423e73fc CMP dword ptr [RSI+0x2c],0x3`); textures use `CStreamedTexture` / `StreamedPage`. The texture residency budget **does** exist but is per-tier and computed: `rd3d::CTextureStreaming::UpdateEngineSettings` (`FUN_1423fd460`) sets `{0x600,0x28a,500}[tier] × 1 MiB` = **1536 / 650 / 500 MiB** into `streaming+0x148` (plus a 250 MiB reduction mode and an above-8 GiB allowance); 1800's literal `0x5000000` compare shape is absent. | 3-in-flight CONFIRMED; **texture budget CONFIRMED**, mesh budget absent |
| **batching / submission** | instance buffers (`cModelInstanceDataBuffer`, `cInstanceDataBuffer`, `cModelGPUCulledInstanceData`) + GPU produce draw args (`cDrawArgs`, `ModelGPUCull_DrawArgs`) consumed by `ExecuteIndirect`; bindless material tables (`CreateBindlessMaterialTables`). The submit site is now known: **one indirect call `[ctx+0x58]` per instance record**, `ctx` = a thread-local render context (§4.4). The **CPU merge key was not found** — 117 has no `OptimizeProps` analogue by name; and the concrete D3D12 primitive behind `[ctx+0x58]` is UNKNOWN. | indirect path + submit site CONFIRMED; **merge key and primitive UNKNOWN** |
| **deferred terrain** | **there is no `psTerrainDeferred` in the 117 binary.** Terrain is one of several `MT_` types with three registered variants — `Terrain (G-Buffer)`, `Terrain (Forward PreZ)`, `Terrain (forward)` — plus `Terrain Depth (G-Buffer)`; the resolve is **tiled and clustered** deferred shading (`Prepare Tiled Deferred Shading` → `Deferred Shading` → `Bind aliased MRT after Deferred Shading`), with a **16×16 tile grid** (`(w+0xf)>>4`, `0x14264c09f`), a dispatch at `[ctx+0xe8]` in a 5-slice loop, and a **non-tiled fallback** (`FUN_1424fb720`) chosen by `[0x14735b640]+0xbf0 & 1` (§1.5b). | **CONFIRMED** |

The one-sentence version: **117 is not 1800 with a deferred terrain pass.** It is a 49-slot
"render type" machine with 29 pass implementations, three geometry paths (G-Buffer, Forward-PreZ,
forward), a tiled + clustered deferred resolve, GPU culling with indirect submission, hi-Z,
raytracing passes and bindless materials. §5 lists the contradictions item by item.

---

## 1. The frame structure

### 1.1 The singleton and the entry points

The render engine is one global object:

```
1422b67c9  MOV RDI,qword ptr [0x1474f54b8]      ; in CRenderEngine::ExecuteRenderPasses
1422b61a7  MOV RSI,qword ptr [0x1474f54b8]      ; in CRenderEngine::BeginFrame
```

`0x1474f54b8` is read at the top of `CRenderEngine::BeginFrame` (`1422b61a7`) and of
`CRenderEngine::ExecuteRenderPasses` (`1422b67c9`), and `CRenderInterface::BeginFrame` writes
through it (`lRam00000001474f54b8 + 0x218`, decompiled body). The device object it is paired with is
`[0x14735b558]` (`1422b61cf`, `1422b6373`). **CONFIRMED** (instruction + the same global in three
functions).

The 117 engine's own log names for this layer — every one is an ASCII string in `.tls$`, found with
`ghidra.ps1 --game 117 find rd3d` (176 matches) and cited here by address:

| address | string | role |
|---|---|---|
| `0x1455c7c68` | `rd3d::CRenderEngine::Create` | construction |
| `0x1455c7aa8` | `rd3d::CRenderEngine::BeginFrame` | per-frame begin |
| `0x1455c7b90` | `rd3d::CRenderEngine::PrepareNextFramePass` | frame/pass pacing gate |
| `0x1455c76c8` | `rd3d::CRenderEngine::DefineRenderPassIO` | per-pass resource IO declaration |
| `0x1455c78a0` | `rd3d::CRenderEngine::UpdateEngineSettings` | settings |
| `0x1455c8a98` | `rd3d::CRenderInterface::EndFrame` | interface end |
| `0x1455c8d40` | `rd3d::CRenderInterface::BeginFrame` | interface begin |

There is **no `ExecutePassList` string in 117** (`find ExecutePassList` → 0 hits over the inventory's
133,132 strings). The equivalent marker is `EXECUTE_RENDER_PASSES` (`0x1455c7a28`, UTF-16), see §1.3.

One more entry-point fact, because it is where the engine's settings come from: `FUN_1422b8360`
(called from `CRenderEngine::Create`) selects one of **two shipped engine-settings documents** by a
boolean — `data/base/config/engine/enginesettings/default.xml` (UTF-16 at `0x1455c7900`) when the
flag is 0, `…/enginesettings/extended.xml` (UTF-16 at `0x1455c7970`) otherwise — records the flag
into bit 2 of `engine+0x81` (`*(byte*)(param_4+0x81) = … & 0xfb | flag << 2`) and loads it with
`FUN_140395120(engine, 0, <path>, …, flag + 0x32)`. **CONFIRMED** for the two paths and the bit; the
`0x32 + flag` argument and whether both documents are actually present in `maindata` are **not**
established here.

The call chain, each arrow confirmed by a byte-scan caller (`ghidra.ps1 callers`):

```
CRenderInterface::BeginFrame  0x1422c8890
  -> CRenderEngine::PrepareNextFramePass 0x1422b5b50      (gate; 0 -> fastfail path)
  -> CRenderEngine::BeginFrame 0x1422b6180                (1422c898a <- 1422c8890)
CRenderInterface::EndFrame    0x1422c8c20
  -> CRenderEngine::ExecuteRenderPasses 0x1422b67b0        (1422c928f <- 1422c8c20)
```

**The passes are executed from `EndFrame`, not from `BeginFrame`.** `BeginFrame` sets up the per-MT
slots; the byte-list dispatch of §1.3 runs later, inside `EndFrame`
(`1422c928f <- 0x1422c8c20`, byte-scan caller), and the whole marker sequence of §1.4 — including
`PRESENT` — is inside `ExecuteRenderPasses`. That is why the first marker is `PRERENDER`: the engine
prepares and walks the pass list for the frame it is about to present while it holds the current
frame's state. **CONFIRMED** for the call edge; **INFERRED** for the "prepare-next / present-current"
reading of it (the double-buffered state itself was not mapped).

`CRenderInterface::BeginFrame` failure path (decompiled body): when `FUN_1422b5b50` returns 0 it
executes `uRam0000000000000000 = 0xc; func_0x000144f94854();` then `swi(3)` — a deliberate
`__fastfail(0xc)`-shaped abort, i.e. **the engine treats "no pass prepared" as fatal**. Marked
INFERRED for the exact intrinsic (`func_` = call through an unanalysed thunk).

### 1.2 The pass registry: 162 `(pass, MT)` bindings over 29 pass implementations

`0x1422a9fa0` (`.pdata begin=0x22a9fa0 end=0x22ab7de`) is one function consisting almost entirely of
**162 calls to `FUN_1422b2700`**. `ghidra.ps1 --game 117 callargs 0x1422a9fa0 0x1422b2700` prints
`162 call site(s)`. One caller: `0x1422b4311` inside `FUN_1422b38a0` (byte-scan caller) — i.e. it
runs once on the render-engine create path, not per frame.

Each call site loads five values. The instruction-level shape (read out of the disassembly of the
first four sites, `0x1422a9fbe..0x1422aa059`):

```
1422a9fbe  LEA RAX,[0x1455c6da8]          ; -> stack arg 5 : the pass's log name
1422a9fcd  LEA R9,[0x1422ab7e0]           ; -> arg 4      : a per-binding descriptor blob
1422a9fd4  MOV R8B,0xf                    ; -> arg 3      : MT slot  (see below)
1422a9fdc  MOV DL,0x10                    ; -> arg 2      : pass id
1422a9fd7  MOV qword ptr [RSP+0x20],RAX
1422a9fe1  CALL 0x1422b2700
```

and the callee's use of the two byte arguments, instruction by instruction
(`ghidra.ps1 --game 117 disasm 0x1422b2700 0x1422b27d0`):

```
1422b270d  MOV RAX,qword ptr [RCX + 0x260]        ; RCX = engine
1422b2717  SUB RAX,qword ptr [RCX + 0x258]
1422b2721  SAR RAX,0x3                            ; passCount = len(engine+0x258)
1422b2725  MOVZX ESI,DL                           ; ESI = arg2  (pass id)
1422b2728  MOVZX EDI,R8B                          ; EDI = arg3  (MT slot)
1422b272c  CMP RSI,RAX / JNC exit                 ; pass id bounds-checked against the vector
1422b273a  LEA RBX,[RCX + 0x228]                  ; a second vector, also indexed by the pass id
1422b2766  CMP qword ptr [RAX + RSI*0x8],0x0      ; lazily allocate {begin,end,cap} (0x18 B) per pass
1422b278b  MOV RAX,qword ptr [RBP + 0x258]
1422b2792  MOV R14,qword ptr [RAX + RSI*0x8]      ; R14 = the pass object for this id
1422b27a6  MOV RAX,qword ptr [RCX] / 1422b27ad CMP RAX,RDX   ; walk a 0x30-byte record list
1422b27b2  CMP byte ptr [RAX],DIL                 ; compare the record's BYTE 0 with the MT slot
1422b27b7  ADD RAX,0x30                           ; record stride 0x30
1422b27cd  MOV RCX,qword ptr [RBP + RDI*0x8 + 0x90]   ; the MT slot object
```

so: **arg2 = pass id into the pass-object vector at `engine+0x258`** (29 distinct values,
`0x01..0x1d`), **arg3 = the `MT_` slot index into `engine+0x90`** (27 distinct values used of 49),
**arg5 = the pass's logged name**, and each `(pass id, MT)` pair appends one **0x30-byte record**
into the per-pass list at `engine+0x228[passId]`; the record's **byte 0 is the MT slot** (that is
the field the lookup compares, `1422b27b2`), and the decompiled append writes `{MT byte, arg6,
created object, flag, name-arg, …}` into it — the field *order* beyond byte 0 is **INFERRED** from
the decompiled stores, only the stride (0x30) and byte 0 are instructions.
**CONFIRMED** for the argument roles (bounds check on one, unbounded array index on the other, and
the byte-compare on the record).

The 49-entry slot array at `engine+0x90` is identified by its label table
`0x1455cf9b0..0x1455cfb38` (49 × 8 B, `ghidra.ps1 --game 117 ptrstr 0x1455cf9b0 49`):

```
MT_COMMAND MT_STATISTICS MT_BUFFER MT_TEXTURE MT_SHADER MT_MATERIAL MT_CONSTANTS MT_RAYTRACE
MT_SESSION MT_LIGHT MT_CAMERA MT_SCENE MT_SHADOW MT_PHYSICS MT_PARTICLE MT_MODEL MT_PROP MT_CLOTH
MT_COLLISION MT_DECAL MT_GHOST MT_DEBUG MT_CONFIG MT_AMBIENT MT_SSAO MT_PROBEGRID MT_SPRITE
MT_TERRAIN MT_SPLINE MT_STREET MT_WATER MT_INLANDWATER MT_SKY MT_BORDERLINE MT_MISC MT_ENVIRONMENT
MT_UNDISCOVERED MT_DISTANCECLUSTER MT_POSTEFFECT MT_GUI MT_HOUDINI MT_SIMPLYGON MT_LOCALSHADOW
MT_PROTOTYPE MT_PHOENIX MT_PATHTRACE MT_ANIMATION MT_POLYGON MT_GRADIENT_CIRCLE
```

**The `MT_` slot → name mapping is the label table itself** (49 entries read as bytes). That the 27
slots actually *used* by the registry line up with the semantics their pass names claim is the
independent check — ~30 agreements: `Model Shadow`
→ `MT_MODEL`, `Cloth Reflection` → `MT_CLOTH`, `Terrain Reflection` → `MT_TERRAIN`, `Particle
Reflection` → `MT_PARTICLE`, `Physics Shadow` → `MT_PHYSICS`, `Ghost Shadows` → `MT_GHOST`,
`Decals before Streets` → `MT_DECAL`, `Distance Cluster` → `MT_DISTANCECLUSTER`, `Local lights
shadow` → `MT_LOCALSHADOW`, `Undiscovered` → `MT_UNDISCOVERED`, `BorderLine` → `MT_BORDERLINE`,
`Gradient Circles` → `MT_GRADIENT_CIRCLE`, `Ocean water rendering` → `MT_WATER`, `Render Inland
Waters` → `MT_INLANDWATER`, `Sky Moon and Stars` → `MT_SKY`, `Clear GUI MRT`/`ImGui` → `MT_GUI`,
`Phoenix` → `MT_PHOENIX`, `Path Tracing` → `MT_PATHTRACE`, `Build TLAS` → `MT_RAYTRACE`,
`Read back Texture Feedback` → `MT_TEXTURE`, `Compute Animations` → `MT_MODEL`. **CONFIRMED**
(two independent methods: the label table read as bytes, and the pass names against the slots).

The full 162-row table (registration address, pass id, MT id + name, logged name, flags) is
[audit/pass-registry-117.csv](../evidence/117/pass-registry-117.csv). Grouped by pass id, in registration
order (the groups are contiguous address ranges in `0x1422a9fe1..0x1422ab7ba`; `/` separates
registrations, `[…]` is the MT slot):

| pass id | registrations (as logged by the binary) |
|---:|---|
| `0x01` (12) | Clear GUI MRT [MT_GUI]; Debug Overlays [MT_POSTEFFECT]; Phoenix [MT_PHOENIX]; GUI [MT_GUI]; ImGui [MT_GUI]; Compositing and Color Space Conversion [MT_GUI]; Sets Render Targets for Frame Gen [MT_GUI]; Copy Depth After Transparent [MT_SHADOW]; Read back Texture Feedback [MT_TEXTURE]; Read back Raytrace Hit Feedback [MT_RAYTRACE]; Clear Last Orientation Indices [MT_MODEL]; Path Tracing Screenshot Accumulation [MT_PATHTRACE] |
| `0x02` (16) | Volumetric Shadow [MT_ENVIRONMENT]; Render Inland Waters (prevent ocean) [MT_INLANDWATER]; Ocean reflection mask [MT_WATER]; Raytrace Reflections [MT_LIGHT]; Deferred Shading [MT_POSTEFFECT]; Path Tracing [MT_PATHTRACE]; Copy Pathtrace depth [MT_POSTEFFECT]; Bind aliased MRT after Deferred Shading [MT_POSTEFFECT]; Bind aliased MRT [MT_POSTEFFECT]; Terrain (forward) [MT_TERRAIN]; Model Skin [MT_MODEL]; Model before decals (forward) [MT_MODEL]; Decals before Streets (forward) [MT_DECAL]; Model Streets (forward) [MT_MODEL]; Decals after Streets (forward) [MT_DECAL]; Grass (forward) [MT_ENVIRONMENT] |
| `0x03` (3) | Bind aliased MRT [MT_POSTEFFECT]; Model (forward) [MT_MODEL]; Unbind aliased MRT [MT_POSTEFFECT] |
| `0x04` (12) | Bind aliased MRT [MT_POSTEFFECT]; Model decals (forward) [MT_MODEL]; Cloth (forward) [MT_CLOTH]; Distance Cluster (forward) [MT_DISTANCECLUSTER]; Vehicle Track Decals [MT_DECAL]; Ghost Opaque [MT_GHOST]; Debug [MT_DEBUG]; Sky Moon and Stars (after opaque) [MT_SKY]; Transparent Models before Water [MT_MODEL]; Early Particles [MT_PARTICLE]; Opaque Arrows (e.g. under-water) [MT_MISC]; Unbind aliased MRT [MT_POSTEFFECT] |
| `0x05` (27) | Render Inland Waters [MT_INLANDWATER]; Refractive Particles [MT_PARTICLE]; Transparent Models [MT_MODEL]; Transparent Cloth [MT_CLOTH]; Transparent Physics [MT_PHYSICS]; Transparent Light Volumes [MT_LIGHT]; Update Water Effects [MT_WATER]; Copy Default Depth [MT_POSTEFFECT]; Render Water Effects [MT_WATER]; Ghost Transparent [MT_GHOST]; Downsample Depth Buffer [MT_ENVIRONMENT]; Particles Volume Blended [MT_PARTICLE]; Transparent Environment [MT_ENVIRONMENT]; Particles After Transparent [MT_PARTICLE]; GPU Particles [MT_PARTICLE]; Particles Composite [MT_PARTICLE]; Render Model Outline Mask [MT_MODEL]; Render Decal Outline Mask [MT_DECAL]; Compute Outlines [MT_POSTEFFECT]; Composite Outlines [MT_POSTEFFECT]; Gradient Circles [MT_GRADIENT_CIRCLE]; Misc (Arrows etc.) [MT_MISC]; Transparent Debug [MT_DEBUG]; BorderLine [MT_BORDERLINE]; Undiscovered [MT_UNDISCOVERED]; RenderDesaturationMask [MT_POSTEFFECT]; Desaturate [MT_POSTEFFECT] |
| `0x06` (1) | Terrain Shadow [MT_TERRAIN] |
| `0x07`, `0x08`, `0x09`, `0x0a` (5 each) | **four shadow cascades**, identical sets: CutOut Shadow [MT_MODEL]; Cloth Shadow [MT_CLOTH]; Distance Cluster Shadow [MT_DISTANCECLUSTER]; Physics Shadow [MT_PHYSICS]; Ghost Shadows [MT_GHOST] |
| `0x0b` (1) | Model Shadow [MT_MODEL] |
| `0x0c` (4) | Model Reflection [MT_MODEL]; Terrain Reflection [MT_TERRAIN]; Cloth Reflection [MT_CLOTH]; Particle Reflection [MT_PARTICLE] |
| `0x0d` (2) | Wave Particles [MT_PARTICLE]; Churn Particles [MT_PARTICLE] |
| `0x0e` (14) | Model (G-Buffer); Model Water Cutout (G-Buffer); Model decals (G-Buffer); Cloth (G-Buffer); Distance Cluster (G-Buffer); Model (Forward PreZ); Cloth (Forward PreZ); Distance Cluster (Forward PreZ); Bind RTT_NORMALS_WITHOUT_VELOCITY (Forward PreZ) [MT_POSTEFFECT]; Model decals (Forward PreZ); Unbind RTT_NORMALS_WITHOUT_VELOCITY (Forward PreZ) [MT_POSTEFFECT]; Render Inland Wetness Mask [MT_INLANDWATER]; Render Ocean Wetness Mask [MT_WATER]; Apply Wetness Deferred [MT_INLANDWATER] |
| `0x0f` (21) | Infinite Ground (G-Buffer) [MT_POSTEFFECT]; Terrain Depth (G-Buffer) [MT_TERRAIN]; CutOut (G-Buffer); Model Depth (G-Buffer); **Terrain (G-Buffer)** [MT_TERRAIN]; Model before decals (G-Buffer); Decals before Streets (G-Buffer); Model Streets (G-Buffer); Decals after Streets (G-Buffer); Grass (G-Buffer); Infinite Ground (Forward PreZ); **Terrain (Forward PreZ)** [MT_TERRAIN]; Model before decals (Forward PreZ); Bind RTT_NORMALS_WITHOUT_VELOCITY (Forward PreZ); Model decals before decals (Forward PreZ); Decals before Streets (Forward PreZ); Model Streets (Forward PreZ); Decals after Streets (Forward PreZ); Unbind RTT_NORMALS_WITHOUT_VELOCITY (Forward PreZ); CutOut (Forward PreZ); Grass (Forward PreZ) |
| `0x10` (1) | Compute Animations [MT_MODEL] |
| `0x11` (2) | Inland Water Reflection mask [MT_INLANDWATER]; Transparent object Reflection mask [MT_MODEL] |
| `0x12` (1) | SDSM Screen-Space Analysis [MT_SHADOW] |
| `0x13` (2) | Copy Default Color [MT_POSTEFFECT]; Copy Default Depth [MT_POSTEFFECT] |
| `0x14` (1) | Ocean water rendering [MT_WATER] |
| `0x15` (1) | Build TLAS [MT_RAYTRACE] |
| `0x16` (2) | **Hierarchical Z Generation** [MT_POSTEFFECT]; SSR computation [MT_LIGHT] |
| `0x17` (1) | SSAO [MT_SSAO] |
| `0x18` (1) | Screen Space Shadows [MT_SHADOW] |
| `0x19` (6) | Update GPU Particles; Water FFT simulation [MT_WATER]; Compute River Waves Gradient [MT_INLANDWATER]; Physical Waves Simulation [MT_WATER]; **Prepare Tiled Deferred Shading** [MT_POSTEFFECT]; Raytrace AO/GI [MT_LIGHT] |
| `0x1a` (2) | Antialiasing (Default); Antialiasing (Portrait) — both [MT_POSTEFFECT] |
| `0x1b` (1) | Local lights shadow [MT_LOCALSHADOW] |
| `0x1c` (2) | Pre Upscale; Upscale — both [MT_POSTEFFECT] |
| `0x1d` (6) | Post Upscale; Post Effects; Rain [MT_ENVIRONMENT]; Debris, Snow etc. [MT_ENVIRONMENT]; Compute Eye Adaptation; Bloom [MT_LIGHT] |

**INFERRED:** that a pass id is a *pass implementation* (one object shared by several `MT` types)
and that the 0x30-byte records are its per-MT instances. What is CONFIRMED is the shape: one object
per pass id at `engine+0x258`, a per-pass record list at `engine+0x228`, and a per-MT slot object at
`engine+0x90[MT]` whose vtable slot `+0xc0` creates the instance (`1422b27cd` then the `+0xc0` call
in the decompiled body).

**All 162 names are recovered.** Seven of them are not loaded with an adjacent
`LEA RAX,[string]` (they reach the stack argument through a callee-saved scratch register), so they
needed a second pass over the disassembly; each was then read out of memory directly:

| registration | pass / MT | name string | hex at that address |
|---|---|---|---|
| `0x1422aa6ab` | `0x17` / MT_SSAO | **`SSAO`** | `0x1455c6448`: `53 53 41 4f` |
| `0x1422aa84e` | `0x07` / MT_DISTANCECLUSTER | **`Distance Cluster Shadow`** | `0x1455c6348` |
| `0x1422aa8f5` | `0x08` / MT_DISTANCECLUSTER | **`Distance Cluster Shadow`** | same `0x1455c6348` |
| `0x1422aa98e` | `0x09` / MT_DISTANCECLUSTER | **`Distance Cluster Shadow`** | same |
| `0x1422aaa27` | `0x0a` / MT_DISTANCECLUSTER | **`Distance Cluster Shadow`** | same |
| `0x1422ab565` | `0x1d` / MT_ENVIRONMENT | **`Rain`** | `0x1455c7844` |
| `0x1422ab674` | `0x01` / MT_GUI | **`GUI`** | `0x1455c5c18` |

**CONFIRMED** (the four `hex` dumps of `0x1455c5c00..0x1455c6460` and `0x1455c7800..0x1455c7900`
show each literal at exactly the pointer the registration loads). The four `Distance Cluster Shadow`
rows are the same name registered against the same MT slot in the four shadow-cascade passes
`0x07..0x0a`, which is consistent with §1.2's cascade group (`CutOut Shadow` / `Cloth Shadow` /
… / `Physics Shadow` / `Ghost Shadows`).

### 1.2c What each registration carries: a code thunk with a variant parameter

The **4th** argument of every `FUN_1422b2700` call is a pointer into one contiguous code blob,
`0x1422ab7e0` … `0x1422ac3a0`. Dumping it shows it is **not data**: each entry is a 16–48-byte
function that sets one immediate and tail-jumps to a shared implementation, `0xCC`-padded:

```
1422ab850  ba 00 00 08 00     MOV EDX,0x80000       ; the variant parameter
1422ab855  e9 06 7d 37 00     JMP 0x142623560       ; -> the shared implementation
1422ab9a0  ba 00 01 00 00     MOV EDX,0x100
1422ab9a5  e9 …               JMP 0x142623560
```

Decoding the 129 thunks in the first `0x2c0` bytes of the blob (`hex 0x1422ab7e0 0xbc0`, then the
`MOV EDX,imm32` + `JMP rel32` pairs) gives **94 distinct implementation targets**. About twenty
registrations share one implementation, `FUN_142623560`, distinguished only by the immediate, and
those immediates are a **bitmask of geometry kinds**:

```
0x80000  0x40000  0x20000  0x10000  0x4000  0x2000  0x1000  0x800  0x400  0x200
0x100    0x80     0x40     0x20     0x10    0x8     0x4     0x2    0x1    0x200000
```

Not all are masks: the three grass variants use enum values `0x19` / `0x1b` / `0x1c`, and the
`Bind`/`Unbind RTT_NORMALS_WITHOUT_VELOCITY` thunks pass `EDX` `0x1`/`0x2`/`0x3` with `R8D = 1`
(`0x1422aba42`, `0x1422aba70`, `0x1422abc40`).

`FUN_142623560` (`funcs` → `CALLERS=0`: it is reachable only through these thunks) copies a state
record into the pass object. It writes the mask at `+0x124`, zeroes `+0x100/+0x108/+0x110`, and maps
the mask through a **u32 index table at `0x1455d3d40`**:

```c
uVar8 = spread(mask);                                  // mask | mask>>1 | >>2 | >>4 | >>8
idx   = *(uint *)(0x1455d3d40 + (((uVar8 >> 0x10 | uVar8) * 0x7c4acdd) >> 0x1b) * 4);
if (… && idx < 0x18) {                                 // 24 valid records
    lVar10 = idx * 0x48;                               // <-- RECORD STRIDE 0x48, in the settings block
    if ([0x1474f54b8] + 0x3bc == 2)
        u = *(uint *)(*(long *)([0x14735b648] + 0x1558) + 0x44 + lVar10);
    else
        u = *(uint *)(lVar10 + 0xe84 + [0x14735b648]);  // = 0xe40 + 0x44
    …
}
```

Two things this fixes, and both matter: **`0x1455d3d40` is not the record array.**
`hex 0x1455d3d40 0x120` shows 4-byte entries holding small indices
(`00 09 01 0a 0d 15 02 1d 0b 0e 10 12 16 19 03 1e 08 0c 14 1c 0f 11 18 07 13 1b 17 06 1a 05 04 1f`),
i.e. a **hash-to-index map**; and the **records are 0x48 bytes inside a settings block** — base
`[0x14735b648] + 0xe40`, or `[[0x14735b648]+0x1558]` when the mode byte is 2 — with the field the code
reads at **record+0x44**. **CONFIRMED** for the index table (structure and hex bytes), the `< 0x18`
bound, the 0x48 stride and the two bases; **INFERRED** for what the record contains (its fields were
not named) and for the two bases being two quality sets.

The consequence is structural: **a 117 pass binding is three things** — an `MT_` slot, a log name,
and a **variant thunk**. "The same pass" for terrain and for models is not the same code path, and a
renderer that reproduces only the names and the slots has reproduced the *schedule*, not the
*shading*.

Two sizes of thunk exist, and the difference matters:

- **119 of the 162** are pure selectors: `MOV EDX,<variant>` + `JMP <implementation>`. For those the
  binding is exactly *(implementation, variant)*.
- **43 of the 162** are **real functions with a frame** that bind state and then tail-jump or return.
  Example: `Terrain (G-Buffer)` → thunk `0x1422ab870` = `40 53 48 83 ec 20 ba 02 00 00 00 48 8b d9
  44 8b c2 e8 … e9 …` (prologue, `EDX = 2`, three `CALL rel32`, then `JMP rel32`). For those the
  **thunk address itself is the pass entry**, not a selector.

Both files are published:

| file | what it adds |
|---|---|
| [audit/pass-registry-117.csv](../evidence/117/pass-registry-117.csv) | the 162 registrations: address, pass id, `MT_` id + name, logged name, flag word |
| [audit/pass-impl-117.csv](../evidence/117/pass-impl-117.csv) | the same rows plus **`thunk`** (4th argument), **`implTarget`** (decoded jump target, 119 rows) and **`variantEdx`** |

Examples from the join: `Hierarchical Z Generation` → `0x142650890`, `Prepare Tiled Deferred Shading`
→ `0x14264b790`, `Deferred Shading` → `0x14264bcd0`, `Terrain Shadow` → `0x1423ef9b0` (inside the
cluster-tree module of §2.4b), `Compute Animations` → `0x142622ba0`, and the ~20 mask-driven
registrations → `0x142623560`.

**UNKNOWN** (§8): which field of the 0x30-byte record holds the thunk pointer. The executor of §1.3
calls `pass->vtable[0x18]` on the object at `engine+0x258`, and that object's `+9` byte is the MT id,
so the thunk is reached *through* the per-binding object rather than directly; the store that links
them was not identified.

### 1.3 How the pass list executes — a byte array of pass indices, `vtable+0x18`

`CRenderEngine::ExecuteRenderPasses` (`0x1422b67b0`, `.pdata 0x22b67b0..0x22b6ec2`) contains the
`EXECUTE_RENDER_PASSES` marker and the dispatch loop. The loop, verbatim
(`ghidra.ps1 --game 117 verify 0x1422b67b0`):

```
1422b694f  MOV RSI,qword ptr [RDI + 0x278]        ; RDI = engine;  end of a BYTE array
1422b6956  MOV RBX,qword ptr [RDI + 0x270]        ;                begin
1422b695d  CMP RBX,RSI / JZ done
1422b6962  MOVZX ECX,byte ptr [RBX]               ; <-- the pass id, one byte per entry
1422b6965  MOV RAX,qword ptr [RDI + 0x258]        ; the pass-object vector
1422b696c  MOV RCX,qword ptr [RAX + RCX*0x8]      ; the pass object
1422b6970  TEST RCX,RCX / JZ next
1422b6975  MOVZX EAX,byte ptr [RCX + 0x9]         ; the pass's own MT slot byte
1422b6979  CMP qword ptr [RDI + RAX*0x8 + 0x90],0x0   ; skip when that MT slot is not live
1422b6982  JZ next
1422b6984  MOV RAX,qword ptr [RCX]                ; pass vtable
1422b6987  CALL qword ptr [RAX + 0x18]            ; <-- EXECUTE
1422b698a  INC RBX / CMP RBX,RSI / JNZ 0x1422b6962
```

This is the 117 equivalent of 1800's `ExecutePassList 0x141c42170` (*ADOPTED*: "iterates
`ctx+0x10..+0x18` and calls `pass->vtable[0x28]`"). **Three differences, all instruction-level:**

1. the list is a **byte array** at `engine+0x270..+0x278`, not a pointer vector — one byte per
   entry, its length is runtime data, and each byte is an index into `engine+0x258`;
2. the execute slot is **`vtable+0x18`**, not `+0x28`;
3. every dispatch is **gated on the pass's MT slot** being live (`engine+0x90 + MT*8 != 0`).

**CONFIRMED** (the whole loop is read from the instructions, and the same `engine+0x258` /
`engine+0x90` pair is used by the registration function of §1.2).

The same function runs the per-MT phases around the dispatch. `0x1422b6821 MOV EBP,0x31` and
`0x1422b681a LEA RBX,[RDI+0x90]` give a **49-iteration** loop over the MT slots; the slot calls are:

| slot | address | meaning |
|---|---|---|
| `+0x70` | `1422b6833` `CALL qword ptr [RAX+0x70]` | per-MT begin |
| `+0x90` | `1422b6908` `CALL qword ptr [RAX+0x90]` | per-MT phase, with the MT label from table `0x1455cf9b0` (loop `1422b68c9..1422b691c`) |
| `+0x98` | `1422b6b1b` `CALL qword ptr [RAX+0x98]` | per-MT end |
| `+0xa0` | `1422b6b7d` `CALL qword ptr [RAX+0xa0]` | post-present per-MT hook |

**CONFIRMED** (each is the exact instruction that reaches the slot, inside a 49-iteration loop over
`engine+0x90`).

`CRenderEngine::BeginFrame` (`0x1422b6180`) runs its own MT-slot and sub-object loops:

```
1422b621b  CALL qword ptr [RAX + 0x30]      ; per-MT "does this slot want to run?" gate
1422b65d3  MOV RDI,qword ptr [RSI + 0x248]  ; a vector at engine+0x240 .. engine+0x248
1422b65da  MOV RBX,qword ptr [RSI + 0x240]
1422b65ec  CALL qword ptr [RAX + 0x28]      ; <-- the 1800-shaped vtable+0x28 dispatch
1422b65ff  MOV EDI,0x31                     ; 49
1422b6612  CALL qword ptr [RAX + 0x78]
1422b663b  CALL qword ptr [RAX + 0x80]
```

so **`engine+0x240..+0x248` is a second, independent pass-ish vector that *is* dispatched at
`vtable+0x28`** — but from `BeginFrame`, not from `ExecuteRenderPasses`. What those objects are is
**UNKNOWN** (§8); the 1800 slot number alone is not evidence, and this document does not treat it as
one.

### 1.4 The frame stage order

The stages are GPU-marker labels; the label pointer is the 2nd/3rd argument of
`FUN_1422a7e70`, which forwards to the device's marker slots
(`(**(code **)(*plRam000000014735b558 + 0x1b8))(...)`, decompiled body) — INFERRED as
Begin/End-marker, CONFIRMED as "the label the frame is annotated with". All six occur inside
`ExecuteRenderPasses` (`0x1422b67b0`), which `CRenderInterface::EndFrame` calls at `1422c928f`, in
this address order:

| order | marker string | address of string | loaded at |
|---:|---|---|---|
| 1 | `PRERENDER (Main)` (string begins `PRERENDER (M…`) | `0x1455c7a78` | `1422b68b4 LEA RDX,[0x1455c7a78]` |
| 2 | `PRERENDER: %hs` — one per MT slot, `%hs` = the `MT_*` name | `0x1455c7a58` | `1422b68e3 LEA RDX,[0x1455c7a58]` |
| 3 | **`EXECUTE_RENDER_PASSES`** | `0x1455c7a28` | `1422b6a9b LEA RDX,[0x1455c7a28]` |
| 4 | `POST_RENDER` | `0x1455c7a10` | `1422b6af0 LEA RDX,[0x1455c7a10]` |
| 5 | `RESET` | `0x1455c7a00` | `1422b6b56 LEA RDX,[0x1455c7a00]` |
| 6 | `PRESENT` | `0x1455c79f0` | `1422b6c88 LEA RDX,[0x1455c79f0]` |

Hex read of `0x1455c79e0..0x1455c7a90` confirms the UTF-16 literals (`P.R.E.S.E.N.T`, `R.E.S.E.T`,
`P.O.S.T._.R.E.N.D.E.R`, `E.X.E.C.U.T.E._.R.E.N.D.E.R._.P.A.S.S.E.S`, `P.R.E.R.E.N.D.E.R.:. .%.h.s`).
**CONFIRMED** (address + the `LEA` that loads it).

The present call itself is on a different object than the engine:

```
1422b6c16  CALL qword ptr [RAX + 0x108]     ; RAX = *[0x14735b620]  (the device/swap-chain object)
```

with `[0x14735b620]` loaded at `1422b6bfa`. The engine also stamps a **frame-stage counter**
`engine+0x358` with 2,3,4,5,6 as it advances (`1422b67ef`, `1422b67ff`, `1422b6890`, `1422b6a5e`,
`1422b6ae6`) — **CONFIRMED**.

### 1.5 The deferred passes, the G-buffer and the three geometry paths

This is where the "117 = 1800 + a deferred terrain pass" assumption fails hardest (see §5).

**G-buffer targets**, from the resource names in the binary (`find gbuffer` / `find GBuffer`):

| address | resource name |
|---|---|
| `0x1455ffe40` | `RT_GBUFFER_0_NORMALS` |
| `0x1455ffe58` | `RT_GBUFFER_1_ALBEDO` |
| `0x1455ffad0` | `RT_GBUFFER_2_GLOSS` |
| `0x1455ffae8` | `RT_GBUFFER_3_VELOCITY` |
| `0x1455eec70` / `0x1455eec60` / `0x1455eec50` | `cGBuffer0` / `cGBuffer1` / `cGBuffer2` |
| `0x145605160` | `cGBufferNormal` |
| `0x1455fd850` / `0x1455fd9a0` | `cGBufferAlbedoRW` / `cGBufferGlossRW` |
| `0x1455c75f0` / `0x1455c75e0` / `0x1455c75d0` / `0x1455c75c0` | `gbufferNormal` / `gbufferAlbedo` / `gbufferGloss` / `gbufferVelocity` |
| `0x1455caf10` / `0x1455caf00` | `GBufferModels` / `GBufferOther` |

**Deferred resolve — tiled *and* clustered**, not a single full-screen lighting pass:

| address | string | meaning |
|---|---|---|
| `0x145605ab0` (UTF-16) | `data/shaders/fx/deferred_shading.fx` | the resolve shader |
| `0x1456016b8` | `USING_DEFERRED_SHADING` | shader define |
| `0x145605bb0` / `0x145605bd0` | `DEFERRED_SHADING_TILE_SIZE_X` / `_Y` | tile size |
| `0x145605a88` | `Deferred_TileClassificationBuffer` | per-tile material classification |
| `0x145605b70` | `Deferred_TileIndexBuffer` | per-tile light index list |
| `0x145605b90` | `Deferred_DispatchArgsBuffer` | **indirect dispatch args for the resolve** |
| `0x1455ee358` | `rd3d::CClusteredShading::Create` | clustered light grid |
| `0x1455ee2b8` / `0x1455ee378` / `0x1455ee3a0` | `ClusteredShading m_pClusterBuffer` / `m_pPointLightsBuffer` / `m_pIndexTex` | its resources |
| `0x1455de620` | `RENDER_PASS_CANNOT_NEST_RENDER_PASSES` | passes may not nest |

The registered deferred chain is `Prepare Tiled Deferred Shading` (`0x1422aa78f`, pass `0x19`)
→ `Deferred Shading` (`0x1422aac06`, pass `0x02`) → `Bind aliased MRT after Deferred Shading`
(`0x1422aac87`, pass `0x02`). **CONFIRMED** (registration call + the logged names + the shipped
shader path).

**Three geometry paths exist, and terrain appears in all three** (from §1.2's table):

| path | terrain registration | other geometry registered with it |
|---|---|---|
| **G-Buffer (deferred)** | `Terrain (G-Buffer)` `0x1422aa0d5`, `Terrain Depth (G-Buffer)` `0x1422aa059` | `Infinite Ground (G-Buffer)`, `Model before decals`, `Model Streets`, `Decals …`, `Grass (G-Buffer)`, `CutOut (G-Buffer)`, `Model Depth (G-Buffer)` |
| **Forward PreZ** | `Terrain (Forward PreZ)` `0x1422aa1f1` | the same set, plus `Bind/Unbind RTT_NORMALS_WITHOUT_VELOCITY (Forward PreZ)` |
| **forward** | `Terrain (forward)` `0x1422aacd7` | `Model Skin`, `Model before decals (forward)`, `Decals … (forward)`, `Grass (forward)` |

So the choice between deferred and forward is **per-registration, made once on the create path**, not
a single engine-wide mode: all three are registered into the same table, and at frame time the byte
list at `engine+0x270` decides what actually runs. **CONFIRMED** for the registrations; **INFERRED**
for "the byte list selects between them" (the list itself was not dumped from a running process).

**`psTerrainDeferred` does not exist in 117.** Searches: `find psTerrain` (0 hits),
`find TerrainDeferred` (0), `find TerrainPass` (0), over the inventory's 133,132 raw-scanned
strings. `find deferred` returns 26 hits, and none of them is a `ps`-prefixed terrain pass name —
they are the tiled-deferred resources above plus unrelated UI/telemetry strings.

### 1.5b What the tiled-deferred pair actually does

Both implementations are reached through the registry's thunks, so each is a single function:
`Prepare Tiled Deferred Shading` → `0x14264b790` (thunk `0x1422abbb0`), `Deferred Shading` →
`0x14264bcd0` (thunk `0x1422abdb0`).

**Tier block selection (both functions, identical preamble).** The mode byte
`[0x1474f54b8]+0x3bc == 2` selects the resource-table base: `0x368` when it is 2, `0x2c0`
otherwise (`lVar8 = 0x368` / `0x2c0`, then `pcVar1 = (char *)(lVar8 + in_RCX)` where `in_RCX` is the
tier index passed in). So **there are per-tier resource blocks at two bases, and the function's own
argument is the tier** — which is how the thunk's immediate reaches the implementation.

**`Prepare Tiled Deferred Shading` (`0x14264b790`)**: ~15 early-out guards, then

```c
plVar2 = *(long **)(*(long *)([gs:0x58] + 0x180) + 0x10);   // the thread-local render context
(**(code **)(*plVar2 + 0x1a8))();  (…+0x1a8)();  (…+0x1a8)();  // three calls, same slot
```

and a 4-way quality tier from `[0x14735b640]+0x4e8` → `+0x78` / `+0x80` / `+0x88` / `+0x3f4`.
**CONFIRMED** for the guards, the three `+0x1a8` calls and the four-way selector.

**`Deferred Shading` (`0x14264bcd0`) — this is the one that proves the tiling:**

```c
… guards on [0x14735b640]+0xc00/+0xc08 (the tier resource), +0x598, +0x560 and the same three
  tile buffers +0xc10 / +0xc18 / +0xc20 …
(**(code **)(*plVar13 + 0x198))(…, 5, 0xffffffff);      // barrier-ish, slot 0x198, arg5 = 5
(**(code **)(*plVar13 + 0x198))();
(**(code **)(**(long **)(pcVar1 + 0x10) + 0x10))();     // six tier resources
… +0x18, +0x20, +0x30, +0x40, +0x48 …
if (([0x14735b640] + 0xbf0 & 2) != 0) (**(code **)(*plVar13 + 0x78))();
…
uVar14 = ((int)width  + 0xf) >> 4;                       // <-- 16-pixel TILES, ceil divide
*(u64 *)(pcVar1 + 0x88) = { (height + 0xf) >> 4, uVar14 };// the tile grid, stored per tier
*(u32 *)(pcVar1 + 0xa4) = ([0x1474f54b8] + 0x3c0 != 0);
FUN_14266c380();
if (([0x14735b640] + 0xbf0 & 1) == 0) {
    FUN_1424fb720();                                     // <-- FALLBACK resolve (non-tiled)
} else if ((buf+0xc10 != 0) && (buf+0xc20 != 0) && (buf+0xc18 != 0)) {
    (**(code **)(*plVar13 + 0x1a8))();                   // barrier
    (**(code **)(**(long **)(pcVar1 + 0x58) + 0x10))();  // two more tier resources
    (**(code **)(**(long **)(pcVar1 + 0x38) + 0x10))();
    for (uVar14 = 0; uVar14 < 0x3c; uVar14 += 0xc) {     // five 12-byte slices
        if (FUN_1424e6b70() == 1 && FUN_1424e6c50() != 0) {
            (**(code **)(*plVar13 + 0xe8))();            // <-- THE TILED DISPATCH
            FUN_1424e6d30();
            *(u64 *)(ctx + 0x1b0) = 0;
        }
    }
}
```

So, tied to addresses:

| fact | evidence |
|---|---|
| the resolve tile is **16×16**, grid `= ((w+0xf)>>4, (h+0xf)>>4)` | `0x14264c09f` region: `uVar14 = (int)uVar12 + 0xfU >> 4`, `in_stack_00000018 + 0xf >> 4`, stored to `pcVar1+0x88` |
| the tile grid and viewport are stored **per tier** at `tier+0x88` / `tier+0x80`, with two 64-bit values at `tier+0x70` / `tier+0x78` | the four stores after the divide |
| the tiled path needs **all three** tile buffers (`+0xc10`, `+0xc18`, `+0xc20`) | the `else if` guard |
| the tiled resolve is **conditional on `[0x14735b640]+0xbf0 & 1`**, with `FUN_1424fb720()` as the non-tiled fallback | the `if (… & 1) == 0` branch |
| the dispatch is `[ctx+0xe8]`, issued in a **5-slice loop** (`uVar14 = 0; < 0x3c; += 0xc`) | the loop and the call |
| the thread-local render context is the **same object** used for geometry submission (§4.4) | `plVar13 = *(long **)(*(long *)([gs:0x58] + 0x180) + 0x10)` in both |

**Evidence level: decompiled body only** — none of these six rows has been verified at instruction
level (RULES rule 1); they are the decompiler's reading of `FUN_14264bcd0`. **INFERRED**: that
`+0x198`/`+0x1a8` are barriers and `+0xe8` is the dispatch — the slot numbers are instructions, their
*meaning* is read from their position (before binds / inside the tile loop) and from the fact that no
raw D3D12 `Dispatch` slot appears in the function. Also **INFERRED**: that the five 12-byte slices are
quality/cascade slices rather than something else.

**The fallback has its own dispatch slot.** `FUN_1424fb720` (taken when `[0x14735b640]+0xbf0 & 1` is
clear) does:

```c
if ((param_5 * param_6 != 0) && ((n = FUN_1424e6b70(...)) != 0)) {
    ctx = *(long **)(*(long *)([gs:0x58] + 0x180) + 0x10);
    for (u = 0; u < n; u++)
        if (FUN_1424e6c50() != 0) {
            (**(code **)(*ctx + 0xe0))();       // <-- the NON-TILED resolve dispatch
            … clear ctx+0x1b8 / ctx+0x1e8 …
        }
    *(u64 *)(ctx + 0x1b0) = 0;
}
```

so **the tiled path dispatches through `[ctx+0xe8]` and the non-tiled path through `[ctx+0xe0]`** —
two different slots, one for each resolve. Both consume the item count from `FUN_1424e6b70` (the
tiled path iterates a fixed five entries, the fallback iterates `n`), and both clear the
`ctx+0x1b0` pending-item pointer afterwards. **CONFIRMED** for the two slots, the two loop shapes and
the `ctx+0x1b0` writes.

**What the resolve actually iterates (this corrects an earlier reading).** `ctx+0x1b0` is **not a
flag** — it is a **pointer to the pending work item**, and `ctx+0x1b8` is the current sub-item:

```c
long FUN_1424e6b70(index, list)            // "take a work item"
{
  if (index < (list+0x40 - list+0x38)/8                       // list is a pointer array at +0x38
   && (ctx = …[gs:0x58]+0x180→+0x10, *(long *)(ctx + 0x1b0) == 0)   // nothing pending
   && (item = list[index]) != 0
   && (n = (item+0x38 - item+0x30)/8) != 0)                   // item holds a sub-item array at +0x30
  { *(long *)(ctx + 0x1b0) = item;  return n; }               // <-- a POINTER is stored
  return 0;
}
undefined8 FUN_1424e6c50(i)                // "does sub-item i want to run?"
{
  item = *(long *)(ctx + 0x1b0);
  if (i < (item+0x38 - item+0x30)/8 && *(long *)(ctx + 0x1b8) == 0
   && (sub = item->sub[i]) != 0
   && (**(code **)(*sub + 0x28))() != 0)                      // <-- the sub-item's own predicate
  { *(long *)(ctx + 0x1b8) = sub;  return 1; }                // <-- a POINTER is stored
  return 0;
}
void FUN_1424e6d30(void)                   // "retire the sub-item"
{
  if (*(long *)(ctx + 0x1b8)) (**(code **)(**(long **)(ctx + 0x1b8) + 0x30))();
  *(u64 *)(ctx + 0x1b8) = 0;  *(u64 *)(ctx + 0x1e8) = 0;
}
```

So the deferred resolve walks **a list of work items, each holding a list of sub-items**, and per
accepted sub-item it dispatches and then retires it through the sub-item's **`vtable+0x30`**, with the
sub-item's **`vtable+0x28`** as the accept predicate. **CONFIRMED** for the pointer stores, the two
sub-item slots and the array bounds. **INFERRED**: that a "work item" is a light/probe group and a
"sub-item" one light or one view — the objects' own types were not resolved, and the two predicates
(`+0x28`, `+0x30`) are unnamed.

The consequence for the earlier text: `Deferred Shading` is **not** a single full-screen resolve — it
is a resolve over an item list, and only the *tiled* form has the fixed five-slice loop
(`uVar14 = 0; uVar14 < 0x3c; uVar14 += 0xc`).

**Why the two slots differ — a direct/indirect pairing (INFERRED).** The slot used for a compute
dispatch in this engine is `[ctx+0xe0]`: the non-tiled resolve uses it, and so does the **hi-Z level
loop** (§2.3, `FUN_142650890`, one dispatch per level). The tiled resolve alone uses `[ctx+0xe8]`, and
it is also the only one of the three that is guarded on a **draw-args buffer**
(`Deferred_DispatchArgsBuffer`, §1.5) and on all three tile buffers. The natural reading is
**`0xe0` = `Dispatch`, `0xe8` = `DispatchIndirect`** (the tile classification writes the group counts,
the indirect dispatch consumes them). That is **INFERRED**, not confirmed: no import or vtable was
resolved to the D3D12 entry points.

### 1.6 `DefineRenderPassIO` — passes declare their resources

`FUN_1422b2870` (`rd3d::CRenderEngine::DefineRenderPassIO`, log string `0x1455c76c8`) writes a
**0x40-byte IO record** into a per-pass vector at `pass+0x88..+0x90/+0x98`
(decompiled body: `if (plVar4 != *(long **)(lVar3 + 0x98)) { *plVar4 = …; plVar4[5] = (long)&UNK_1455c76c8; …; *(long *)(lVar3 + 0x90) += 0x40; }`).
The record's two leading ints are used by the lookup loop as (a) a value restricted to `0..3` and
(b) an exact-match key against the caller's second argument:
`iVar2 = (int)plVar6[-1]; if (((iVar2 == iStack_58) && (((iVar2 == 0 || (iVar2 == 1)) || (iVar2 == 2)) || (iVar2 == 3))) && (*plVar6 == lStack_40)) break;`
**CONFIRMED** for the record size, the vector offsets, the `0..3` domain and the exact-match field;
the *meaning* of the two ints (resource kind? read/write?) is **INFERRED** (they behave like a
bounded enum plus an id).

1800 has no equivalent: the 1800 pass list is flat and the pass binds its own state through
`vtable+0x248` (*ADOPTED*). 117's passes **declare** their IO up front and the engine refuses
nested passes (`RENDER_PASS_CANNOT_NEST_RENDER_PASSES`, `0x1455de620`).

---

## 2. Culling and LOD

### 2.1 The CPU visibility tree

117 replaces 1800's per-node chunk selection (*ADOPTED*: `SelectVisibleTerrainChunks 0x141da64b0`,
priority heap, per-frame chunk-cap `settings+0x170`) with a **generic visibility tree**:

| address | string |
|---|---|
| `0x1455d3eb8` | `rd3d::CVisibilityTree::~CVisibilityTree` |
| `0x1455d43d0` | `rd3d::CVisibilityTree::ForAllObjects` |

`ForAllObjects` is `0x14a813540` (`.pdata begin=0xa813540 end=0xa8137b0`), resolved from the string
xref `0x14a813612`. Its traversal, at instruction level (`verify 0x14a813540`):

```
14a813574  MOV R8,qword ptr [RCX + 0x28]      ; node array end
14a813578  SUB R8,qword ptr [RCX + 0x20]      ; - begin
14a8135be  MOV RDI,qword ptr [RCX + 0x20]
14a8135c5  MOV ESI,dword ptr [RDI + 0x48]     ; per-node object count
14a813735  CALL qword ptr [RAX + 0x10]        ; <-- the visitor, once per object
14a813741  ADD R13,0x50                       ; <-- node stride 0x50
14a813769  CALL qword ptr [RAX + 0x20]        ; visitor finish
```

So the culling framework is: a flat array of **0x50-byte nodes** (`+0x20..+0x28`), each carrying an
object count at `+0x48`, and a **visitor object** whose `vtable+0x10` decides per object and whose
`vtable+0x20` closes the pass. **CONFIRMED** (stride, count offset, and both visitor slots are
instructions). What the visitor *decides* (frustum? distance? hi-Z result?) is per-caller and was not
traced — **UNKNOWN** (§8).

There is **no `SelectVisibleTerrainChunks`, no `CQuadTree` and no `MeshLevel`-named selection
function** in the 117 string inventory (`find SelectVisible` 0 hits, `find CQuadTree` 0 hits).

### 2.2 GPU culling — yes, and it covers more than props

117 culls on the GPU and feeds indirect draws. The resources and shaders are named in the binary:

| address | string | what it implies |
|---|---|---|
| `0x1455fecd0` (UTF-16) | `data/shaders/fx/model_culler.fx` | the model/instance cull compute shader |
| `0x1455fe8d8` / `0x1455fe8f0` / `0x1455fe910` / `0x1455fe928` | `ModelGPUCull_Input` / `ModelGPUCull_InputDrawArgs` / `ModelGPUCull_Output` / `ModelGPUCull_DrawArgs` | its in/out and draw-args buffers |
| `0x1455fe968` | `cModelGPUCulledInstanceData` | the culled instance stream |
| `0x1455fee60` | `MODEL_CULLER_THREAD_GROUPS_X` | its thread-group define |
| `0x1455c6f38` | `terrainShadowCullDrawArgs` | **terrain shadow culling has its own draw args** |
| `0x1456024c8` | `Terrain_ShadowCull_DrawArgsBuffer` | |
| `0x1455e3d10` | `cTerrainShadowCullResultBuffer` | the culler's output |
| `0x145603400` | `cShadowCullDrawArgsBuffer` | |
| `0x1455c7020` / `0x1455fcdb0` | `grassIndirectDrawArgs` / `GrassIndirectDrawArgsBuffer` | grass is drawn indirectly |
| `0x1455d58a8` | `ExecuteIndirect` (`rd3d::CCommandContextFS`) | the submission call |
| `0x145605100` | `GpuParticleDrawArgs` | particles too |

**CONFIRMED** (existence + naming in the binary). The dispatch site was **not** decompiled, so
"which pass issues `ExecuteIndirect`" is **UNKNOWN** (§8).

**`prop_culler.fx` does not exist in 117**: `find prop_culler` → 0 hits, `find GPUCull` → only the
five `ModelGPUCull_*` strings, `find Culler` → `MODEL_CULLER_THREAD_GROUPS_X` and
`model_culler.fx` only. 1800 shipped *two* cullers (`prop_culler.fx` and `model_culler.fx`,
*ADOPTED*); 117 ships one. That is the second-strongest structural difference after the pass
registry (§5).

### 2.3 hi-Z exists in 117 and did not exist in 1800

`Hierarchical Z Generation` is a registered pass (`0x1422aa65b`, pass id `0x16`, slot
`MT_POSTEFFECT`), and the same pass id also carries `SSR computation` (`0x1422aa683`, `MT_LIGHT`).
In 1800, ENGINE-PERFORMANCE-2026-11-13 §5.3 records **no hi-Z / occlusion-cull pass found**
(*ADOPTED*). 117 also registers `Screen Space Shadows` (`0x1422aa6d3`, pass `0x18`) and
`SDSM Screen-Space Analysis` (`0x1422aa5ec`, pass `0x12`).

**CONFIRMED** for 117 (registration + name). Whether the generated hierarchy is *consumed* by the
visibility test of §2.1 was not traced (**UNKNOWN**, §8).

**The implementation, followed through its thunk** (`0x1422abb10` → `0x142650890`), shows it really is a
pyramid build:

```c
ctx = *(long **)(*(long *)([gs:0x58] + 0x180) + 0x10);          // the thread-local context
(**(code **)(**(long **)(param + 0x210) + 0x10))();             // three bindings
(**(code **)(**(long **)(param + 0x220) + 0x10))();             //   +0x210 / +0x218 / +0x220
(**(code **)(**(long **)(param + 0x218) + 0x10))();
(**(code **)(*ctx + 0xe0))();                                   // one dispatch
levels = *(int *)(ctx + 8) + 9;                                 // the level count, +9
… do { … (**(code **)(*ctx + 0xe0))(); … } while (… < levelCount);
*(u64 *)(ctx + 0x1b0) = …;                                      // store the pending work item (pointer)
```

so the pass **dispatches once per level of a hierarchy whose count is derived from `ctx+8` plus 9**, all
through the same `[ctx+0xe0]` slot the non-tiled deferred resolve uses, and it sets the same
`ctx+0x1b0` pending-item pointer. **CONFIRMED** for the per-level loop, the level-count expression and the
three bindings; **INFERRED** that the levels are the hi-Z mip chain (the name, the per-level
dispatch and the level-count shape agree, but no mip chain was traced).

### 2.4 LOD

117 reads the same two shipped fields as 1800, but through its own field table. `FUN_1422f5260`
(`.pdata 0x22f5260..0x22f5722`) is the `rd3d.data` header field reader; each field is one
`FUN_1403fcbb0(nameString, nameLen, const32, …)` call — the third constant is a per-field
32-bit value whose meaning (a field id? a hash?) was **not** established, so it is not called a hash
here:

```
# the header field table (FUN_1422f5260): one FUN_1403fcbb0(nameString, nameLen, const32, ...) per field
0x1455ca758 "MinMeshLevel"  len 0xc   (the MinMeshLevel registration, at 0x1422f5505)
0x1455ca748 "MaxMeshLevel"  len 0xc   (the MaxMeshLevel registration, at 0x1422f5546)
# neighbours in the same table, address / name / length argument:
0x1455ca368 PageSize 8        0x1455ca378 GritMapHeight 0xd   0x1455ca388 GritMapWidth 0xc
0x1455ca398 MaterialIDBlockSize 0x13   0x1455ca3b0 MaterialMapHeight 0x11
0x1455ca3c8 MaterialMapWidth 0x10      0x1455ca3e0 UnitScale 9
0x1455c9710 GridWidth 9       0x1455c9700 GridHeight 0xa
```

**CONFIRMED** (the reader's `LEA` of each name string, plus the length argument: `MinMeshLevel` →
`0xc`, `MaxMeshLevel` → `0xc`, `PageSize` → `8`, `UnitScale` → `9`, `GridWidth` → `9`,
`GridHeight` → `0xa`, `GritMapWidth` → `0xc`, `GritMapHeight` → `0xd`, `MaterialMapWidth` →
`0x10`, `MaterialMapHeight` → `0x11`, `MaterialIDBlockSize` → `0x13` — **11 of 11 equal
`strlen(name)`**). So a 117 island carries `MinMeshLevel` / `MaxMeshLevel`
exactly as a 1800 island does, and 117's own reader is at `0x1422f5260` — **not** 1800's
`0x141c72510` (*ADOPTED*), which is why a cross-game LOD rewrite must re-derive the consumer side.

Per-model LOD is a separate, named system in 117:
`rd3d::CModelManager::LoadModelObjectLOD` (`0x1455feb70`, with lambda `0x1455fec20`) and
`rd3d::CModelObject::InitLOD` (`0x145604758`). **CONFIRMED** (strings); their predicates were not
read (**UNKNOWN**).

#### 2.4b The terrain LOD selector — 117 keeps the 1800 predicate

**The projected-size predicate does exist in 117**, and it is 1800's, almost line for line. It is
reached from `LoadMeshCluster` (§3.1): `callers 0x1423e73b0` gives `FUN_1423ed940` (2 sites) and
`FUN_1423ef820` (4 sites). `FUN_1423ed940` is the **terrain mesh-cluster LOD descent** — it walks a
cluster tree, decides per cluster whether to accept it or to descend, and calls `LoadMeshCluster`.

The level ladder is four fields of the island object (all read in `FUN_1423ed940`, decompiled body;
the same fields 1800 keeps at `+0xac/+0xb0/+0xd8/+0xdc`, *ADOPTED* — **the 117 offsets are
different, do not carry them**):

| 117 offset | use in `FUN_1423ed940` | meaning |
|---|---|---|
| `island+0xa4` | `fVar11 = (float)*(uint *)(lVar42 + 0xa4) * *(float *)(lVar42 + 0xb0)` | base resolution, x |
| `island+0xa8` | `fVar53 = (float)*(uint *)(lVar42 + 0xa8) * *(float *)(lVar42 + 0xb0)` | base resolution, y |
| `island+0xb0` | the multiplier in both lines above | unit scale (float) |
| `island+0xd0` | `uStack_358 = *(uint *)(lVar42 + 0xd0)`; then `if (uStack_358 < ((uStack_380 >> 0x16) & 0xf))` descend | **MinMeshLevel** |
| `island+0xd4` | `uVar3 = *(uint *)(lVar42 + 0xd4)`; then `if ((uVar30 <= uVar3) && (plVar22 == 0)) goto …` | **MaxMeshLevel** |

and the per-level resolution is the 1800 expression, built by a shift:
`fVar45 = (float)(uint)((int)plVar34[1] << ((uVar28 >> 0x16) & 0xf))` — **`baseRes << level`**.
The cluster key is a packed 32-bit word: `(level & 0xf) << 0x16 | (x & 0x7ff) | (y & 0x7ff) << 0xb`
(the `CONCAT` in the decompiled body: `… << 0x16 | uVar30 & 0x7ff | (uStack_384 & 0x7ff) << 0xb`),
so **level = bits 22–25, x = bits 0–10, y = bits 11–21** — the same 11-bit cell fields 1800 uses
(`cell & 0x7ff`, `cell >> 0xb & 0x7ff`, *ADOPTED*), plus an explicit level field.

The accept/split test, verbatim from the decompiled body of `FUN_1423ed940`:

```c
uVar30 = (uVar28 >> 0x16) & 0xf;                 // this cluster's level
uVar21 = FUN_1423eeef0();                        // the projected-size metric P
fVar48 = (float)uVar21;
if ((fVar48 <= 1.0) || ((uVar28 >> 0x16 & 0xf) == 0))   // ACCEPT: P <= 1.0, or already at level 0
    bVar7 = true;
if (plVar22 == 0) {
    if (*plVar34 != 0) FUN_1423e73b0();                              // load this cluster
    if ((2.0 <= fVar48) && ((uStack_380 & 0x3c00000) != 0))           // EXPAND: P >= 2.0 and level != 0
        FUN_1423ef820();
}
```

So 117 has the same `P <= 1.0` accept and the same "level 0 always accepts" floor as 1800
(`0x141de2cb7`/`0x141de2cba`, *ADOPTED*), **plus a second threshold at `P >= 2.0`** that triggers an
expand/prefetch path (`FUN_1423ef820`) instead of only descending. That second threshold is new
relative to the 1800 document and is the only structural addition at the top of the predicate.

`FUN_1423eeef0` is the `P` function. Its body is 1800's chain with 117's own factor functions:

```c
res  = *(int *)(param_4 + 8) << level;                 // SHLX ECX,[RSI+8],EBP at 0x1423eefed / 0x1423ef00a
geom = (float)res;                                     // or  res + (a+0x10 - a+4) * 0.25   when bit 2 of the flags is set
f    = FUN_1423ef0b0();                                // 2 * tan(fov/2)
d    = max(0.001f, <depth-ish arg>);                   // 0x3a83126f in the decompiled body = 0.001
P    = geom / (d * f);
P    = P / FUN_1423ef120();                            // / K  (the pixel scale)
if (!(flags & 4)) P *= ((flags & 1) ? 0.5 : ((flags & 8) ? 0.5 : 0.125));
return P * *(float *)([0x14735b590] + 0x160);          // a global multiplier
```

The `max(0.001, d)` constant is `0x3a83126f` — **exactly the 1800 constant** (`141de2c80
MOVSS XMM1,[0x14550d460] ; 0.001` + `MAXSS`, *ADOPTED*). The final `0.5 / 0.125` output scale and
the `[0x14735b590]+0x160` multiplier have **no 1800 counterpart** in the adopted description —
INFERRED to be the LOD pixel-density tuning (the exact selection rule is inferred from the
`vblendvps` arms, not observed).

The two factor functions are also 1800's, with 117's own offsets:

| function | body | matches 1800 |
|---|---|---|
| `FUN_1423ef0b0` | `fVar2 = FUN_14523ab40(*(float *)(view + 0xac) * 0.5); return fVar2 + fVar2;` where `view = [0x14735b550]+0x40 + *(uint*)([0x14735b550]+0x20) * 0x13e0` | `2·tan(fov/2)` — 1800's `0x141eba1a3`/`0x141eba1c1` (*ADOPTED*); the fov lives in a **0x13e0-byte per-view record at `+0xac`**, indexed by the active-view index at `+0x20` |
| `FUN_1423ef120` | `budget = *(float*)(settings+0xe8) * 2304000.0`; `h = h * sqrt(budget / (w*h))` when `budget < w*h`; `h = min(h, 1200.0)`; `K = 512.0 / h`; bias `= *(float*)(settings+0x1dc)` with `+0.75` / `+1.5` arms selected by `*(byte*)([0x1474f54b8]+0x3bd)` | **the same three numbers as 1800**: budget factor × 2,304,000 (`0x14638cf10` = `2304000.0`), floor 1200 (`0x14638cde8` = `1200.0`), numerator 512 (`0x14638cd9c` = `512.0`); 1800 had the same three at `0x141de3b82`/`0x141de3bcc`/`0x141de3bf1` (*ADOPTED*) |

The viewport size comes from two `CALL qword ptr [RAX + 0xd0]` calls (`1423ef154`, `1423ef183`) on the
device object `[0x14735b558]` — **CONFIRMED** (the call sites and the resulting multiply
`1423ef1ad VMULSS XMM1,XMM7,XMM6`).

**Net conclusion for §2.4: the 117 terrain LOD predicate is the 1800 predicate.** What differs is
(a) the *offsets* (`+0xa4/+0xa8/+0xb0/+0xd0/+0xd4` in 117 vs `+0xac/+0xb0/+0xd8/+0xdc` in 1800),
(b) the explicit 4-bit level field in the cluster key, (c) the `P >= 2.0` expand arm, and (d) the
0.5/0.125 output scale with the `[0x14735b590]+0x160` multiplier. A 117 renderer can port the
predicate — it cannot port the addresses, and it must not drop the expand arm without checking what
it does.

#### 2.4c Correction (2026-11-15): the two predicates are **not** the same rule, and the viewer now
splits them

Re-read at instruction level (`verify 0x1423ed940`, `verify 0x1423eeef0`, `verify 0x1423ef120`;
decoded constants by `const`). Everything below is the instruction, not the decompiler's paraphrase.

| claim | instruction | label |
|---|---|---|
| 117 **accepts** at `P <= 1.0` (or at the floor level) | `1423ee4c0 VMOVSS XMM0,[0x14638c4c8]` (1.0f) / `1423ee4c8 VCOMISS XMM0,XMM6` / `1423ee4cc JNC 0x1423ee4d8` / `1423ee4d3 TEST R12D,R12D` (level) / `1423ee4d8 MOV byte [RSP+0x43],0x1` | CONFIRMED |
| 117 **splits** only at `P >= 2.0`, and only while `level != 0` | `1423ee4dd VCOMISS XMM6,[0x14638c830]` (2.0f) / `1423ee4e5 SETNC R14B` / `1423ee527 TEST R14B,R14B` / `1423ee531 TEST R14D,0x3c00000` (level) / `1423ee563 CALL 0x1423ef820` (children) | CONFIRMED |
| between 1.0 and 2.0 neither arm fires: the node keeps its current level | the accept flag stays 0 and no child is pushed; the load at `1423ee522` still happens for every visited node | CONFIRMED |
| 1800 splits as soon as `P > 1.0` (one threshold, no deadband) | `0x141de2cb7 COMISS XMM0,XMM6` / `0x141de2cba SETNC` | CONFIRMED |

So 117 is **not** 1800's rule with an extra arm: 1800 has a single threshold at 1.0 and 117 has a
hysteresis deadband `[1.0, 2.0)` in which the level does not change. A port of the 1800 form in a
117 session is the cross-game substitution `AGENTS.md` forbids, which is why the viewer now carries
both (`TerrainNodeSelection` for 1800, `TerrainNodeSelection117` for 117) behind
`RenderPathCapability.TerrainQuadTree1800` / `TerrainRefinement117` — each `Require`s its own
capability, so a wrong-game call throws instead of drawing.

The metric itself (**CONFIRMED**, `FUN_1423eeef0`):

```
geom = (int)[tree+8] << level                       1423eefed SHLX ECX,[RSI+8],EBP
       (+ (a[0x10]-a[0x4]) * 0.25 when flags&4 && no neighbour mesh; 1423eefe1-0x1423eefd1)
f    = 2*tan(fov/2)                                 1423ef019 CALL 0x1423ef0b0
d    = max(0.001f, distance-to-node-box)            1423ef01e/1423ef026 VMAXSS  [0x14638bfbc] = 0.001f
P    = geom / (d * f) / K                          1423ef02c VMULSS / 1423ef030 VDIVSS / 1423ef039 VDIVSS
K    = 2^bias * 512 / min(hEff, 1200)               1423ef1d8 VMINSS [0x14638cde8] = 1200.0f, 1423ef1e7 512.0f
P   *= 0.5 | 0.125 (only when flags&4 is clear)     1423ef03d JNZ skips it; [0x14638c308]=0.5, [0x14638c144]=0.125
P   *= CTerrainManager+0x160                        1423ef091 VMULSS
```

Two of those terms are not stated by the binary and are therefore **neutral in the viewer, printed as
`RenderOmission lod.refine.117`**: the neighbour-gap arm (needs the per-level `HasMesh` bitmask at
`tree+0x68`), and `CTerrainManager+0x160` (written from the live scene settings object at
`0x142563bc5` → `0x1425825a0` = `[[0x1474f5a08]+0x50]+0x18`, initialised to `1.0f` at
`0x1425f67a2`).

**Correction applied 2026-11-15** (was an open item, now closed): `0x1423ef1d8 VMINSS` *caps* the effective
height at 1200, and 1800's `GetTerrainLodPixelScale` caps identically by branch —
`141de3bcc MOVSS XMM0,[0x14550df24]` (1200.0) / `141de3bd4 COMISS XMM0,XMM6` (XMM6 = hEff) /
`141de3bd7 JA 0x141de3bdc` / `141de3bd9 MOVAPS XMM6,XMM0`. The jump is *away* from the move when
1200 > hEff, so the move runs when hEff >= 1200: `min(hEff, 1200)`, VERIFIED against the bytes, not
read from the decompiler.

The viewer's 1800 port had it as `MathF.Max(h, 1200f)`, a floor, so it evaluated a 720-px viewport as
1200 and refined ~1.67x more eagerly than the game (`P` is proportional to `hEff`). Fixed in
`TerrainNodeSelection.PixelScale`; both games now produce the same `K`, and the games differ only in
the predicate (1800 splits above 1.0; 117 has the 1.0/2.0 deadband).

Consequence for the references: 1800's identity frame changed and the old value is retired. It was
also **mislabelled in earlier notes as a 1280x720 frame** — `EEFA4EFE…` is 640x360 (proved by the IHDR
of every PNG that carried it). The current 1800 no-props reference set, `--scene-time 100 --warmup 1`:

| size | hash |
|---|---|
| 640x360 | `6AB7326AE571FC7B08E17F6B902EA6FA` |
| 1280x720 | `F28680C0D50311FE8D727F5A51418324` |

Floor-to-cap changes 17.26 % of the 640x360 frame (39,766 / 230,400 px, mean |dRGB| 10.22 over them,
max 209, bbox x106..503 y75..359 — island only, sky untouched), with the island fully tiled and no
holes.

---

## 3. Streaming and residency

### 3.1 The streaming unit is a mesh cluster, with 3 loads in flight

The 117 terrain streams **mesh clusters**, not pages. The class is
`rd3d::CTerrainMeshClusterTree`, its source path is leaked at `0x1455e3fb0`
(`D:\Projects\Anno8MS\Source\Components\RenderEngine\Common\Terrain\TerrainMeshClusterTree.cpp`),
and its loader signature is the string at `0x1455e3de0`:

```
void __cdecl rd3d::CTerrainMeshClusterTree::LoadMeshCluster(unsigned int,unsigned int,unsigned int,bool,bool)
```

The loader's body is `0x1423e73b0` (`.pdata begin=0x23e73b0 end=0x23e76cc`), reached from the string
xref `0x1423e754a`. Its throttle, at instruction level (`verify 0x1423e73b0`):

```
1423e73e6  MOV RSI,qword ptr [RAX + 0x168]        ; RAX = [0x14735b590]; RSI = the load manager
1423e73f6  CMP byte ptr [RSI + 0x20],0x0          ; "loading enabled"
1423e73fc  CMP dword ptr [RSI + 0x2c],0x3         ; <-- AT MOST 3 IN FLIGHT
1423e743d  INC dword ptr [RSI + 0x2c]             ;     count the new load
```

**CONFIRMED.** The number **3** is the same in-flight limit 1800 applies to `.tmc` page loads
(*ADOPTED*: `0x141dde030`, `if (… || *(int *)(lVar1 + 0x3088) < 3)`), but the **object being
throttled is a mesh cluster, not a page** — that is the difference that matters, because a cluster's
identity is `(level, x, y)` in a tree, not a page index in a cache.

How a cluster is addressed, from the two call sites in the LOD selector
(`callargs 0x1423ed940 0x1423e73b0`):

```
1423ee511  ADD RCX,0xe8        ; arg1 = the tree sub-object (this + 0xe8)
1423ee50c  SHRX EDX,ESI,EAX    ; arg2 = one coordinate, shifted by the level
1423ee507  SHRX R8D,EBX,EAX    ; arg3 = the other coordinate, shifted by the level
1423ee504  MOV R9D,R12D        ; arg4
```

so the two leading `unsigned int` arguments are **level-relative grid coordinates** derived from the
parent's by a shift, not global page indices. **CONFIRMED** (both call sites show the same pair).

Inside the tree the per-level data is a **0x80-byte record per level**: the selector computes
`lVar41 = (level) * 0x80` (decompiled body of `FUN_1423ed940`; the same `* 0x80` appears twice there
and once in `FUN_1423eeef0` as `(ulong)level * 0x80 + *(long *)(param_4 + 0x10)`), and indexes the
level record with fields at `+0x58`, `+0x5c` (a width and a height), `+0x60` (a row stride), `+0x68`
(a bitmask row base, tested with `>> (x & 0x1f) & 1`), `+0x70` and `+0x74` (two counts).
**Evidence level: decompiled body only** — the stride and the field offsets appear in the decompiled
bodies of
`FUN_1423ed940` / `FUN_1423eeef0`); their individual names are **UNKNOWN**.

The loader also passes a job to the engine's job system: it builds a job record and calls
`FUN_1424313e0` with `{0x10000001e5, &UNK_1455e3fb0, &UNK_1455e3de0}` (the two leaked strings above)
— i.e. **the load is asynchronous and named after its source file**. **CONFIRMED** (the literals are
the two string addresses).

### 3.2 Textures stream as `StreamedPage`

| address | string |
|---|---|
| `0x1455e3720` | `D:\Projects\Anno8MS\Source\Components\RenderEngine\Common\Terrain\StreamedTexture.cpp` |
| `0x1455e38a0` | `void __cdecl rd3d::CStreamedTexture::DoActualSplitImageDataLoading(struct rd3d::StreamedPage &)` |
| `0x1456034b8` (UTF-16) | `StreamedPage.pHeightTexture {}` |
| `0x145603500` (UTF-16) | `StreamedPage.pTexture (NormalMap) {}` |
| `0x1455e1540` | `…\RenderEngine\Fusion\Manager\TextureManagerFS.cpp` |

The streaming policy updater is `rd3d::CTextureStreaming::UpdateEngineSettings` (present in the
`rd3d::` string list of §7; its address was not recorded here, which is why it has no row above —
do not read the neighbouring rows as its address).

So a 117 terrain texture page is a `StreamedPage` with a **height texture** and a **normal-map
texture** target, filled by a **split-image load** (`DoActualSplitImageDataLoading`) that is handed
the page by reference. **CONFIRMED** for that structure (strings + the `StreamedPage &` parameter
form); how a page is subdivided between the two targets, and who issues the load, is **UNKNOWN**.

### 3.3 The 1800 residency budget shape is not present in 117

1800's budget is `14f993842 CMP dword ptr [RDI + 0x24],0x5000000` (80 MiB, *ADOPTED*). In 117:

- the three most likely encodings of that compare were searched byte-for-byte —
  `81 7F 24 00 00 00 05` (`cmp [rdi+0x24],0x5000000`), `81 7B 24 00 00 00 05` (`[rbx+0x24]`),
  `81 7E 24 00 00 00 05` (`[rsi+0x24]`) — **0 hits each** over the whole image;
- `B9 00 00 00 05` (`mov ecx,0x5000000`) has **4 hits, all in the data region `0x145exxxxx`**, none
  on an instruction boundary in a code block;
- the string inventory has **no engine symbol** for `Residency`, `Budget`, `Streaming` or
  `PageCache` (`find` on each: `Residency` → 2 D3D12 debug-layer enum names; `Budget` → 31 hits, all
  gameplay/trade/telemetry; `Streaming` → 0; `PageCache` → 0).

**NOT FOUND** for a *mesh* budget. The honest consequence: **do not carry the 1800 80 MiB constant into
a 117 renderer.** 117 also does not appear to need it in the same place, because the unit it streams (a
mesh cluster) is a different size class — and for *textures* 117 does have a budget, but a computed
per-tier one: **§3.5**.

### 3.4 Is a request issued from the visibility test?

In 1800 the page request sits **inside** the per-node visibility test (`ComputeTerrainNodeVisibility
AndTransform 0x141dcfe00` calls `FUN_141dcfb40`, *ADOPTED*). For 117 this was **not** established:
`LoadMeshCluster`'s callers were not enumerated beyond its own lambda, and no call site of
`0x1423e73b0` from a visibility visitor was observed. **UNKNOWN** (§8).

### 3.5 The residency budget **does** exist in 117 — per tier, computed, and not a literal

§3.3 records that 1800's `0x5000000` compare has no 117 counterpart. That is still true, but 117 has
a budget — it is simply **derived per texture-quality tier** instead of being compared against a
literal. `rd3d::CTextureStreaming::UpdateEngineSettings` is `FUN_1423fd460` (string `0x1455e4a08`,
its only xref `0x1423fd4d7`; `.pdata 0x23fd460..0x23fd70b`). Its body is:

```c
tier = *(uint *)([0x14735b4f0] + 0x1e8);            // texture-quality tier
… log "rd3d::CTextureStreaming::UpdateEngineSettings" with the tier …
plStack_68 = 0x600;  pplStack_60 = 0x28a;  uStack_58 = 500;      // three per-tier multipliers
t   = (tier > 2) ? 2 : tier;                                     // clamped at 2
m   = (&plStack_68)[t];
budget = (long)m * 0x100000;                        // <-- MULTIPLIER × 1 MiB
*(u64 *)(streaming + 0x148) = budget;               // the budget field
if (streaming + 0x16dc) {                            // "reduced budget" mode
    a = budget - 0xfa00000;                          //   budget − 250 MiB
    b = (m & 0xfffffffffff) << 0x13;                 //   m × 0.5 MiB
    *(u64 *)(streaming + 0x148) = (a < b) ? a : b;
}
if (streaming + 0x16db && !reduced && [0x1474f56c8]+0x161 == 0 && [0x1474f56c8]+0x128 > 0x200000000) {
    // allowance from memory above 8 GiB (0x200000000)
    *(u64 *)(streaming + 0x148) = ([0x1474f56c8]+0x128 - 0x200000000) / {0xa,0x14,0x28}[t] + budget;
}
*(u32 *)(streaming + 0x16c8) = {5,4,3}[t];
*(u32 *)(streaming + 0x16cc) = {2,3,4}[t];
*(u32 *)(streaming + 0x16d0) = {5,6,7}[t];
```

All three tables are **instruction-verified**, and so is the clamp value: the code does
`1423fd494 CMP ESI,R13D` / `1423fd5bd CMP ESI,0x2` / `1423fd5c0 CMOVA ESI,R13D`, i.e. `R13D = 2`, and
the three stores read `[RBP-0x29 + t*4]` / `[RBP-0x19 + t*4]` / `[RBP-0x9 + t*4]` into
`+0x16c8` / `+0x16cc` / `+0x16d0` (`1423fd6b8`–`1423fd6d0`), with the array cells set at
`1423fd68a` = 3 (`[RBP-0x21]`), `1423fd691` = `R13D` (`[RBP-0x19]`), `1423fd695` = 3, `1423fd69c` = 4,
`1423fd6a3` = 5, `1423fd6aa` = 6, `1423fd6b1` = 7.

So the 117 texture-residency budget is:

| quality tier | multiplier | budget |
|---:|---:|---:|
| 0 | `0x600` | **1536 MiB** |
| 1 | `0x28a` | **650 MiB** |
| 2 (also 3+) | `500` | **500 MiB** |

stored in the streaming object at **`+0x148`**, with a reduced mode (`+0x16dc`) that takes
`min(budget − 250 MiB, tier × 0.5 MiB)`, and an *additional* allowance when
`[0x1474f56c8]+0x128` (a memory figure) exceeds **8 GiB** (`0x200000000`), divided by
`{10, 20, 40}` per tier.

**CONFIRMED at instruction level** (`verify 0x1423fd460`): `1423fd488 MOV ESI,dword ptr [RAX + 0x1e8]`
(the tier), `1423fd5bd CMP ESI,0x2` + `1423fd5c0 CMOVA ESI,R13D` (the clamp),
`1423fd5a5 MOV qword ptr [RBP - 0x9],0x600` / `1423fd5ad … ,0x28a` / `1423fd5b5 … ,0x1f4`
(the three multipliers; `0x1f4` = 500), `1423fd5c9 SHL R8,0x14` (**× 0x100000**),
`1423fd5cd MOV qword ptr [RBX + 0x148],R8` (the budget store),
`1423fd5f1 LEA RAX,[R8 - 0xfa00000]` + `1423fd5fe CMOVC RCX,RAX` + `1423fd60b MOV [RBX + 0x148],RCX`
(the 250 MiB reduction mode), `1423fd637 MOV RAX,0x200000000` + `1423fd675 MOV [RBX + 0x148],RAX`
(the 8 GiB allowance) and `1423fd6bc MOV dword ptr [RBX + 0x16c8],EAX` (the first per-tier integer).
**INFERRED**: that `+0x148` is the texture-streaming byte
budget (the class name and the field's use are the evidence; no consumer of `+0x148` was decompiled),
and that the three per-tier integers are mip/LOD or resolution limits — their **values** are verified
as `{5,4,3}` / `{2,3,4}` / `{5,6,7}` by tier (the array cells at `1423fd68a/691/695/69c/6a3/6aa/6b1`
and the three reads at `1423fd6b8/6c2/6cc`), their **meaning** is not.

**This is the one place where the 1800 and 117 numbers must not be mixed up:** 1800 caps *mesh page
payload* at 80 MiB (`0x5000000`); 117 caps *textures* at 500–1536 MiB depending on the quality tier,
and its mesh streaming is throttled by a **count** (3 in flight, §3.1), not by a byte budget.

---

## 4. Draw submission

### 4.1 Instance buffers, GPU-produced draw args, `ExecuteIndirect`

117's submission is buffer-driven. Every buffer is named in the binary:

| address | string |
|---|---|
| `0x1455fea50` | `cInstanceDataBuffer` |
| `0x1455feca8` | `cModelInstanceDataBuffer` |
| `0x1456048b0` / `0x145604890` | `ModelInstanceDataBuffer` / `ModelInstanceDataUpdateBuffer` |
| `0x1455fe968` | `cModelGPUCulledInstanceData` |
| `0x145600a28` | `PropObjectStagingBuffer%u` |
| `0x1455fea40` / `0x1455fea20` | `cDrawArgs` / `cInputDrawArgs` |
| `0x1455fe928` | `ModelGPUCull_DrawArgs` |
| `0x1455ed500` | `cIndirectDrawArgs` |
| `0x1455e2fc8` / `0x1455fe9e8` | `SplineInstanceDataBuffer` / `cSplineCullInstanceDataBuffer` |
| `0x1455d58a8` | `ExecuteIndirect` |

The flow the names describe — instance data → GPU culler → draw args → `ExecuteIndirect` — is
**CONFIRMED** as the set of objects that exist and are bound by name; the *code* that issues the
`ExecuteIndirect` was not decompiled (**UNKNOWN** which pass, and whether any path still issues a
plain `DrawIndexedInstanced`).

**`PropObjectStagingBuffer%u`** is a *numbered* staging buffer — INFERRED: props are staged per
frame/slot into rotating buffers, consistent with `cModelGPUCulledInstanceData` carrying them as
"models".

### 4.2 Bindless material tables

`rd3d::CMaterialManagerFS::CreateBindlessMaterialTables` (`0x1455e1810`) with
`cBindlessTextures` (`0x1455d53d8`), `BindlessTables` (`0x1455e0dd0`),
`BindlessDescriptorTableTypes` (`0x1455e06b8`), `cCurrentBindlessTextureLODs` (`0x1455d4628`) and
`INVALID_BINDLESS_TEX_INDEX` (`0x145602fb8`). The effect-file grammar even has a `EF_BINDLESS` token
(`0x145615ea0`) and the engine rejects "arrays of resources" outside a bindless table
(`0x1455e0170`: *"We currently only support arrays of resources in bindless descriptor tables!"*).

**CONFIRMED.** Consequence: 117 material binding is **index-based into bindless tables**, so a
per-draw root-constant rewrite per material is not the 117 model.

### 4.3 The batching / merge key is not established

1800 merges prop instances by **(mesh, material id)** in `rd3d::OptimizeProps 0x141df4470`
(*ADOPTED*). 117 has **no `OptimizeProps` string** (`find OptimizeProps` → 0 hits); the only
`Optimize*` names in the `rd3d::` method sweep are `rd3d::OptimizeTransformers`
(`0x1455e5610`), `rd3d::OptimizeFileConfig` (`0x1455e5630`) and `rd3d::OptimizeCfg`
(`0x1455e5f58`) — all config/transform transformers, unrelated to draw merging. **NOT FOUND** — but
note that a name's absence is weak evidence (§8): the 1800 name came
from a symbol table, and 117's symbol table is not usable (RTTI obfuscated to four-letter codes,
[10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4).

What *is* established is the shape: a `cInstanceDataBuffer` per (whatever the group is) plus GPU
culling into `cDrawArgs` — i.e. **117 batches by instance buffer, not by per-instance draw calls**.

### 4.4 The emit path, followed from the thunk to the per-object submit

This is the furthest the chain could be followed this pass; it stops at an indirect call, and says so.

**Step 1 — the pass body.** The thunks for `CutOut (G-Buffer)`, `Model before decals (G-Buffer)`,
`Terrain (G-Buffer)` and the other shared registrations all jump to `FUN_142432860` (§1.2c). Its body
(decompiled) is:

```c
if ((*(char *)(pass + 0x80) != 0) &&
    ((kindTable = ((kind + 0x46) * 0x10 + [0x14735b590])), kindTable[1] != 0))
{
    (**(code **)(**(long **)(pass + 0x90) + 0x10))();     // five state/RT bindings
    (**(code **)(**(long **)(pass + 0x98) + 0x10))();
    (**(code **)(**(long **)(pass + 0xa0) + 0x10))();
    (**(code **)(**(long **)(pass + 0xa8) + 0x10))();
    (**(code **)(**(long **)(pass + 0xb0) + 0x10))();
    if ([0x14735b5a8]+0x20 != 0 && *([0x14735b5a8]+0x20) + 0x60 != 0)
        (**(code **)(**(long **)(pass + 0x38) + 0x10))(); // one conditional binding (shadow?)
    node = *(*(long **)kindTable);                        // an intrusive tree, 0x19 = the leaf/color byte
    while (!node->leaf) { … in-order walk …; if (node[5] != node[6]) FUN_1424384a0(); }
}
```

So **the per-geometry-kind container is at `[0x14735b590] + 0x460 + kind * 0x10`** (the `(kind + 0x46) *
0x10` expression), the walk is an intrusive tree, and one object is emitted per non-empty node.
**CONFIRMED** (the expression, the five `+0x90..+0xb0` bindings, the `+0x38` conditional, and the tree
walk with the `0x19` leaf byte are all in the decompiled body).

**Step 2 — the per-object emit.** `FUN_1424384a0(pass, ?, island, node, list, kind)`. It
(a) gates on eleven conditions — the `+0x390` bit 2 of the object, `+0x250`, `*(+0x21c)`, a table at
`[0x14735b590] + 0x520 + *(int*)(obj+0x1e8)*8`, `obj+0x155`, `pass+0x10`, `pass+0x80`;
(b) queries `FUN_1424e6b70(...)` for a count and iterates it;
(c) writes the object's constants into the pass block:

| pass field | value | source |
|---|---|---|
| `pass+0x40` (16 B) | `obj+0x44` packed with `obj+0x4c` | object origin |
| `pass+0x50` (16 B) | `obj+0x50` packed with `obj+0x58` | object extent |
| `pass+0x60`, `+0x64` | `(float)*(uint*)(obj+0xa4) * *(float*)(obj+0xb0)`, and `obj+0xa8` likewise | **the same island resolution/scale pair as the LOD** (§2.4b) |
| `pass+0x68` | `*(u32*)(obj+0xb0)` | the unit scale again |
| `pass+0x6c`, `+0x70` | `x/(2x+2y)` and `y/(2x+2y) + 0.5/(2x+2y)` from `obj+0x280` / `obj+0x288` | a 0..1 mapping of the object inside its page |
| `pass+0x74`, `+0x78` | `[0x14735b590]+0x370` / `+0x374` | a global pair |

(d) then walks the instance list `*list .. list[1]` and, per record, branches on bits **`>>0x1a & 1`**
and **`>>0x1b & 1`** of the record's first dword before calling
`(**(code **)(*ctx + 0x58))()` — where `ctx = *(long *)(*(long *)([gs:0x58] + 0x180) + 0x10)`, i.e. a
**per-thread render context**. The call itself is **instruction-verified**:
`1424388ae CALL qword ptr [RAX + 0x58]`, with `142438724 VMOVSS dword ptr [RDI + 0x60],XMM0` for the
constant write and `142438bd0 MOV RCX,qword ptr [RCX + 0x1b8]` tying the emit to the pending sub-item of
§1.5b. **decompiled-body only** for the record walk and the two branch bits; the branch targets
(`code_r0x00014243888e`, `code_r0x000142438c13`) were not decompiled.

**Where this stops.** The submit is an **indirect call, `[ctx+0x58]`**, on a thread-local object whose
vtable was not resolved. No raw D3D12 slot appears in the function at all — a targeted
`searchbytes` for `call [rax+0x68]` (D3D12 `DrawIndexedInstanced`, slot 13), `call [rax+0x1d8]`
(`ExecuteIndirect`, slot 59) and `call [rax+0x70]` (`Dispatch`) **inside `0x1424384a0..0x142439100`
returns 0 hits each**, which is consistent with the engine routing every submit through its own
wrapper. **So "117 issues instanced or per-instance draws" is still UNKNOWN**; what is now proven is
*where* the submit happens (`[ctx+0x58]` per instance record) and *what* state precedes it.

### 4.5 The object container, and the shadow variant of the same pass

Both `FUN_142432860` (geometry) and `FUN_1423ef9b0` (`Terrain Shadow`, thunk `0x1422abbd0`) walk the
**same container layout**, which pins the object tree down:

```
container node:  +0x00 / +0x08 / +0x10   tree links (left / right / parent)
                 +0x19                   leaf/colour byte (walk ends when != 0)
                 +0x20                   instance descriptor A (passed to the context)
                 +0x28                   tested non-null before the emit
                 +0x30 / +0x40           further descriptors, selected by the +0x54 flag
                 +0x54                   bit 0 selects descriptor +0x40 instead of +0x30
```

**Instruction-verified** in `FUN_1424384a0`: `142438894 CMP qword ptr [RSI + 0x28],0x0`,
`1424388a2 LEA R8,[RSI + 0x20]`, `1424388c4 LEA RDX,[RSI + 0x30]`,
`1424388d0 TEST byte ptr [RSI + 0x54],0x1`, `1424388d6 LEA RDX,[RSI + 0x40]`. The tree walk itself
(links at +0x00/+0x08/+0x10, the `0x19` leaf byte, `node[5] != node[6]` in the decompiled body) is
**decompiled-body only**; the offsets above are the ones the instructions touch.
**Correction (2026-11-15).** An earlier revision of this table put the instance vector at
`+0x28..+0x30`. That was the decompiler's `plVar5[5] != plVar5[6]`, which is relative to the
*container root*, not to the node. The instructions show the node's descriptors at **+0x20 / +0x28 /
+0x30 / +0x40** with the selector at **+0x54**, and that is what the table now says.

**The submit call, in full (instruction-verified).** The receiver really is the thread-local context,
and the chain is exactly four loads:

```
142438594  MOV RCX,qword ptr GS:[0x58]        ; the TLS pointer array
1424385b1  MOV RCX,qword ptr [RCX]            ; the engine TLS block
1424385ac  MOV EAX,0x180
1424385cb  MOV RCX,qword ptr [RAX + RCX*0x1]  ; block + 0x180   -> the per-thread object
1424385e1  MOV R14,qword ptr [RCX + 0x10]     ; R14 = ctx
…
142438894  CMP qword ptr [RSI + 0x28],0x0     ; node has an instance descriptor?
142438899  JZ  skip
14243889f  MOV RAX,qword ptr [R14]            ; ctx vtable
1424388a2  LEA R8,[RSI + 0x20]                ; arg3 = &node[+0x20]
1424388a6  XOR R9D,R9D                        ; arg4 = 0
1424388a9  XOR EDX,EDX                        ; arg2 = 0
1424388ab  MOV RCX,R14                        ; arg1 = ctx
1424388ae  CALL qword ptr [RAX + 0x58]        ; ctx->vtable[0x58](ctx, 0, &node+0x20, 0)
```

so the submit is **one call per node**, not per instance, and it is handed a *descriptor pointer*
(`node+0x20`). A second call at `1424388e6` (`MOV RAX,[R14]`, `XOR R8D,R8D`, `MOV RCX,R14`) passes
`node+0x30` or `node+0x40` (chosen by `[RSI+0x54] & 1`) — a second descriptor on the same context.
**CONFIRMED** for the chain, the argument setup and both call sites.

The two differ in exactly three places:

| | geometry pass `FUN_142432860` | `Terrain Shadow` `FUN_1423ef9b0` |
|---|---|---|
| container | per-kind table, **instruction-verified**: `142432891 LEA RBX,[RSI + 0x46]` + `142432895 SHL RBX,0x4` (i.e. `(kind + 0x46) * 0x10`, added to `[0x14735b590]`) | a **single fixed container** — the decompiled body renders it as `[0x14735b590] + 0x4b0`, but **`0x4b0` does not appear in the instructions** (`disasm 0x1423ef9d0..0x1423efa40` shows only the gate), so the offset is **UNVERIFIED** and must not be quoted |
| extra setup | — | `1423efa1f MOV RCX,[RCX + 0x120]` then `1423efa39 CALL qword ptr [RAX + 0x10]` with `R8B = 3`, `[RSP+0x20] = 0xff`, `[RSP+0x28] = 0`, `R9D = 0`; then `1423efa3c MOV EDX,0x6` before the setup call. **Instruction-verified.** |
| per-node emit | `FUN_1424384a0` (its `CALL qword ptr [RAX + 0x58]` at `1424388ae` is the submit) | `FUN_142438cc0` — **decompiled body only**, not instruction-verified |

`Terrain Shadow`'s gate is **instruction-verified** in full (`disasm 0x1423ef9b0`):
`1423ef9da MOV RAX,[0x14735b590]`, `1423ef9e1 MOV RDX,[RAX+0x540]` + `1423ef9ed CMP byte [RDX+0x155],0`,
`1423ef9f6 CMP byte [RAX+0x548],0`, `1423ef9ff CMP qword [RAX+0x578],0`,
`1423efa09 MOV RDX,[RAX+0x580]`, `1423efa15 CMP qword [RAX+0x588],0` — each followed by
`JZ 0x1423efa67` (the early-out). The three-buffer triple is the same shape as §1.5b's tile buffers
and the family §2.2 names (`terrainShadowCullDrawArgs`, `Terrain_ShadowCull_DrawArgsBuffer`,
`cTerrainShadowCullResultBuffer`). **CONFIRMED** for the gate; **not established** for the container
offset.

**And the shadow emit uses the same submit slot.** `FUN_142438cc0` (decompiled) ends in
`(**(code **)(*plVar5 + 0x58))()`, with `plVar5` taken from the same thread-local chain
(`**(long **)([gs:0x58]) → +0x180 → +0x10`), and writes the shadow-specific constants
`param_4+0xe0` / `param_4+0xe8` first. So **all opaque geometry — main pass and shadow casters —
is submitted through one entry, `[ctx+0x58]`**, and only the resolve/dispatch slots (`0xe0`, `0xe8`)
differ between paths. **CONFIRMED** (call site + the TLS chain).

---

## 5. What contradicts "117 is 1800 with a deferred terrain pass"

Each item below is a place where carrying 1800's forward path (or an "1800 + psTerrainDeferred"
model) into 117 would be wrong. Every one is tied to the finding above.

1. **There is no `psTerrainDeferred`.** §1.5. The terrain is `Terrain (G-Buffer)`,
   `Terrain (Forward PreZ)` and `Terrain (forward)` — three registered variants of one `MT_TERRAIN`
   slot. A 117 renderer must choose a *path*, not add a pass.
2. **The pass model is two-level, not a flat list.** §1.2–1.3: 29 pass implementations × 27 `MT_`
   slots = 162 bindings, dispatched by a **byte array** through **`vtable+0x18`**, gated on the MT
   slot being live. 1800's `ctx+0x10..+0x18` vector + `vtable+0x28` (*ADOPTED*) has no 117 analogue.
3. **There are 49 `MT_` render-type slots**, not 26 renderers + 40 managers (*ADOPTED* for 1800).
   §1.2. `MT_TERRAIN`, `MT_MODEL`, `MT_PROP`, `MT_CLOTH`, `MT_DECAL`, `MT_GHOST`, `MT_RAYTRACE`,
   `MT_POSTEFFECT`, `MT_GUI`, … — culling, sorting and markers are all keyed by this enum, so a
   renderer that does not reproduce it cannot reproduce the frame order.
4. **The deferred resolve is tiled *and* clustered**, with a compute tile-classification pass and an
   **indirect dispatch** (`Deferred_DispatchArgsBuffer`), plus `CClusteredShading`. §1.5.
5. **117 has hi-Z, SSR, screen-space shadows, raytracing and path tracing.** §2.3, §1.2
   (`Hierarchical Z Generation`, `SSR computation`, `Screen Space Shadows`, `Build TLAS`,
   `Raytrace AO/GI`, `Raytrace Reflections`, `Path Tracing`, `Path Tracing Screenshot
   Accumulation`). 1800's absence of hi-Z is *ADOPTED*; do not re-use that scan result for 117.
6. **117 has one GPU culler, not two.** §2.2: `model_culler.fx` exists, `prop_culler.fx` does not.
   Props are staged as models (`PropObjectStagingBuffer%u` → `cModelGPUCulledInstanceData`).
7. **Culling is a visitor tree, not a priority heap with a chunk cap.** §2.1: `CVisibilityTree::
   ForAllObjects`, 0x50-byte nodes, visitor slots `+0x10`/`+0x20`. 1800's
   `SelectVisibleTerrainChunks` + `settings+0x170` cap (*ADOPTED*) has no 117 counterpart found.
8. **Streaming is clustered, not paged, and there is no 80 MiB budget.** §3.1, §3.3. The only
   number that survived is the **3-in-flight** limit — and it now throttles mesh clusters.
9. **Materials are bindless.** §4.2. 1800's per-material binding model is not the 117 model.
10. **117 ships frame generation, upscaling and vendor SDKs in the render path**: `rd3d::CDLSS`
    (`EnableFrameGen`/`DisableFrameGen`/`RunUpscaling`), `CFSR`, `CXeSS`,
    `rd3d::CUpscaling::SelectUpscaler`, `rd3d::CStreamlineSDK`, plus the settings keys
    `FrameGeneration` (`0x1455ca430`), `AntiLag` (`0x1455ca440`), `Reflex` (`0x1455ca450`),
    `DLSSRayReconstruction` (`0x1455ca458`); as passes, `Sets Render Targets for Frame Gen`
    (pass `0x01`), `Pre Upscale`/`Upscale`/`Post Upscale` (passes `0x1c`/`0x1d`). A renderer that
    ignores them still renders, but not at the same resolution ladder.
11. **Provenance differs.** 117 leaks its own source tree: `D:\Projects\Anno8MS\Source\Components\
    RenderEngine\…` (9 `.cpp` paths, listed by the `find Anno8MS` command in §7) plus
    `E:\p4\anno8\Source\…` for the two grammars. The internal project
    is **`Anno8MS`**, and the `…FS` class suffix matches `Components\RenderEngine\Fusion\…` —
    INFERRED: `FS` = *Fusion* layer (the D3D12 abstraction: `CDevice3DFS`, `CCommandContextFS`,
    `CEffectFilePassFS`, `CPSOCreatorFS`). No 1800 equivalent of the `Fusion` split is claimed here.
12. **The deferred resolve has *two* paths and per-tier resource blocks.** §1.5b: the tiled resolve is
    taken only when `[0x14735b640]+0xbf0 & 1` is set and all three tile buffers (`+0xc10/+0xc18/+0xc20`)
    are non-null; otherwise `FUN_1424fb720()` runs. Both implementations pick their resource table by
    the mode byte `[0x1474f54b8]+0x3bc == 2` (base `0x368`) or not (base `0x2c0`) and are entered with
    the **tier index as their argument**, and the resolve itself is a **16×16** tile grid
    (`(w+0xf)>>4`). A renderer that implements "one deferred lighting pass" has implemented neither.
13. **The terrain LOD *math* survived; the *offsets* and *thresholds* did not.** §2.4b. 117 uses
    the same `max(0.001, d)`, the same `2·tan(fov/2)`, the same `K = 2^bias·512/h` with the same
    `2,304,000` budget and the same `1200` floor as 1800 — but `MinMeshLevel`/`MaxMeshLevel` are at
    `+0xd0`/`+0xd4` (1800: `+0xd8`/`+0xdc`), the resolution is at `+0xa4`/`+0xa8` (1800: `+0xac`),
    the pixel budget factor is `settings+0xe8` (1800: `+0xb0`) and the bias is `settings+0x1dc`
    (1800: `+0x16c`). And 117 adds a **`P >= 2.0` expand arm** plus a `0.5`/`0.125` output scale that
    1800's documented predicate does not have. So this is the one subsystem where "port the
    1800 rule" is right *in form* and wrong *in every constant's location*.

---

## 6. Viewer implications — what a 117 renderer must do differently

Each item names the finding it follows from. `src\` line numbers are read from the current tree
(2026-11-14); the engine side is §1–§4. Where the finding is UNKNOWN, the item says so instead of
inventing a rule.

1. **Do not model 117 as "1800 forward + a terrain deferred pass".** §1.5, §5.1. The minimum correct
   shape is: one geometry pass per `MT_` slot with a **path flag** (G-Buffer | Forward PreZ |
   forward), then a tiled+clustered deferred resolve. The viewer today has a fixed pass set
   (`src/IslandEditor.Viewer/Passes/`: `PropPass.cs`, `ShadowPass.cs`, `SkyPass.cs`, `WaterPass.cs`,
   `ReflectionPass.cs`, `PostChain.cs`, …) with no path flag.
2. **Reproduce the `MT_` enum before anything else.** §1.2. The 49 names are known
   (`0x1455cf9b0`), the 162 bindings are in [audit/pass-registry-117.csv](../evidence/117/pass-registry-117.csv).
   Without the enum, draw order, culling groups and markers cannot match; the viewer's per-feature
   `Pass` classes do not encode it.
3. **Dispatch through a pass-id byte list, not a hand-ordered `List<RenderPass>`.** §1.3:
   `engine+0x270..+0x278` is a byte array of pass ids, executed via `vtable+0x18`, gated on the MT
   slot. The viewer's `Passes/RenderPass.cs` is a base class with no id/MT and no byte-list
   scheduler.
4. **Port the LOD predicate, re-point its inputs.** §2.4b: `P = (error / (max(0.001, d) ·
   2tan(fov/2))) / K`, accept at `P <= 1.0` (or level 0), `K = 2^bias · 512/h` with
   `h = min(h·sqrt(factor·2,304,000 / area), 1200)`. 117 reads the ladder from `island+0xd0`
   (`MinMeshLevel`) / `+0xd4` (`MaxMeshLevel`) and the level resolution as `baseRes << level`; the
   class names are the shipped `rd3d.data` fields that 117's own reader table at `0x1422f5260`
   registers. The viewer already reads a terrain header, but the 117 constants
   (`MaterialMapWidth = GridWidth/4`, `MaxMeshLevel = 12`) differ from 1800
   ([16-PORT-ENGINE.md](ANNO117-16-PORT-ENGINE.md) §5.1, *ADOPTED* — measured there, not re-measured here),
   and the `P >= 2.0` expand arm has no viewer equivalent: the ladder must be re-derived, not copied.
5. **Add an indirect path for models, grass, particles and terrain shadows.** §2.2, §4.1. The
   viewer currently issues **one draw call per instance for props and terrain**: `0` occurrences of
   `ExecuteIndirect` in any `*.cs` under `src\`, and 16 `DrawIndexedInstanced` call sites, 14 of
   which pass a literal `1` for the instance count (`Dx12Viewer.Props.cs:1077,1239`,
   `Dx12Viewer.Terrain.cs:1377`, `Dx12Viewer.ShippedTerrainDraw.cs:468`,
   `Dx12Viewer.ShippedTerrainBake.cs:389`, `Dx12Viewer.Diagnostics.cs:277`,
   `Dx12Viewer.Frame.cs:38,50`, `Passes/ShadowPass.cs:258,333`, `Passes/SkyPass.cs:369`,
   `Passes/WaterPass.cs:735,740`, `Water/OceanPatchMesh.cs:308`). Only
   `Dx12Viewer.ShippedPlants.cs:924` and `PropGrassEffect.cs:618` are instanced (both pass a
   runtime `count`).
6. **Treat props as models for culling.** §2.2, §5.6. `Passes/PropCuller.cs` is a CPU culler; 117
   has no `prop_culler.fx` and stages props into the model instance stream. The GPU cull is
   `model_culler.fx` + `MODEL_CULLER_THREAD_GROUPS_X`.
7. **Do not port the 1800 residency budget — and do not replace it with 80 MiB.** §3.3/§3.5: the
   `0x5000000` compare shape is absent, and 117's actual budget is a **computed per-tier texture
   budget** (`{0x600,0x28a,500}[tier] × 1 MiB` into `+0x148`, with a 250 MiB reduction mode and an
   above-8 GiB allowance). A renderer that hard-codes either 80 MiB or 1536 MiB would be typing a
   number with no 117 source; the budget must be derived from the quality tier and the memory figure
   exactly as §3.5 shows, or printed as `RenderOmission`/`NOT FOUND`.
8. **Stream mesh clusters with the 3-in-flight throttle.** §3.1. The number is confirmed
   (`0x1423e73fc`), the unit is a cluster, and the load is a named async job; the viewer's current
   model builds the island up front (ENGINE-PERFORMANCE §8 W1, *ADOPTED* for 1800 — unchanged here
   because no 117 whole-island path was inspected).
9. **Expect hi-Z to change the culling result.** §2.3. 117 registers `Hierarchical Z Generation`
   and `SSR computation` on the same pass id; the viewer has no depth pyramid. Whether the culled
   set depends on it is **UNKNOWN** (§8) — this is a "must investigate before matching frames"
   item, not a rule to implement blind.
10. **Bind materials through bindless tables.** §4.2. `cBindlessTextures`,
    `CreateBindlessMaterialTables`, `EF_BINDLESS`. The viewer's per-draw constant write
    (`Dx12Viewer.Props.cs:1068` region as recorded in ENGINE-PERFORMANCE §W3, *ADOPTED*) is the
    1800-era cost model.
11. **Upscaling/frame-gen passes exist and are registered as passes `0x01`/`0x1c`/`0x1d`.** §5.10.
    A 117 renderer must at least know the resolution ladder; the exact behaviour is **UNKNOWN**.

---

## 7. Reproduce

All commands from the repository root; `ghidra.ps1` defaults to a single PyGhidra session.

```
# project facts (§0)
.\tools\annore\ghidra.ps1 --game 117 info

# 1. the pass registry (162 bindings) and its function boundaries
python -I tools\annore\pe_unwind.py "C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana\Bin\Win64\Anno117.exe" 22a9fa0
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1422a9fa0
.\tools\annore\ghidra.ps1 --game 117 callargs 0x1422a9fa0 0x1422b2700
.\tools\annore\ghidra.ps1 --game 117 disasm 0x1422a9fa0 0x1422ab7de
.\tools\annore\ghidra.ps1 --game 117 disasm 0x1422b2700 0x1422b27d0        # arg roles
.\tools\annore\ghidra.ps1 --game 117 ptrstr 0x1455cf9b0 49                  # the MT_ labels

# 2. the frame and its stage markers
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1422b6180 0x1422c8890 0x1422c8c20
.\tools\annore\ghidra.ps1 --game 117 verify 0x1422b67b0                     # byte list + vtable+0x18
.\tools\annore\ghidra.ps1 --game 117 verify 0x1422b6180                     # +0x240 loop, +0x78/+0x80
.\tools\annore\ghidra.ps1 --game 117 hex 0x1455c79e0 0xb0                   # PRESENT..EXECUTE_RENDER_PASSES
.\tools\annore\ghidra.ps1 --game 117 refs 0x1455c7a28 0x1455c7a58 0x1455c79f0
.\tools\annore\ghidra.ps1 --game 117 callers 0x1422b67b0 --depth 1      # EndFrame -> ExecuteRenderPasses

# 3. DefineRenderPassIO / deferred resources
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1422b2870
.\tools\annore\ghidra.ps1 --game 117 find deferred
.\tools\annore\ghidra.ps1 --game 117 find gbuffer
.\tools\annore\ghidra.ps1 --game 117 find psTerrain                # 0 hits

# 4. culling / streaming / submission vocabulary
.\tools\annore\ghidra.ps1 --game 117 find "rd3d::" --limit 250
.\tools\annore\ghidra.ps1 --game 117 find Anno8MS --limit 60       # the leaked source tree
.\tools\annore\ghidra.ps1 --game 117 find ExecuteIndirect
.\tools\annore\ghidra.ps1 --game 117 find DrawArgs
.\tools\annore\ghidra.ps1 --game 117 find GPUCull
.\tools\annore\ghidra.ps1 --game 117 find prop_culler               # 0 hits
.\tools\annore\ghidra.ps1 --game 117 find Bindless

# 5. visibility tree and mesh-cluster streaming
.\tools\annore\ghidra.ps1 --game 117 refs 0x1455d43d0
python -I tools\annore\pe_unwind.py "<117 exe>" a813540
.\tools\annore\ghidra.ps1 --game 117 verify 0x14a813540             # 0x50 stride, visitor slots
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1423e73b0
.\tools\annore\ghidra.ps1 --game 117 verify 0x1423e73b0             # CMP [RSI+0x2c],0x3

# 6. the 117 rd3d header field table (MinMeshLevel / MaxMeshLevel)
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1422f5260
.\tools\annore\ghidra.ps1 --game 117 refs 0x1455ca748 0x1455ca758

# 6b. the terrain LOD selector and its three functions
.\tools\annore\ghidra.ps1 --game 117 callers 0x1423e73b0 --depth 2      # -> FUN_1423ed940 / FUN_1423ef820
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1423ed940                # the descent + the 1.0 / 2.0 tests
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1423eeef0                # P
.\tools\annore\ghidra.ps1 --game 117 decomp 0x1423ef0b0 0x1423ef120    # 2tan(fov/2) and K
.\tools\annore\ghidra.ps1 --game 117 verify 0x1423ef120 | Select-String "0x14638"
.\tools\annore\ghidra.ps1 --game 117 const 0x14638cf10 0x14638cde8 0x14638cd9c 0x14638c5e4 0x14638c3d4 0x14638c830
.\tools\annore\ghidra.ps1 --game 117 callargs 0x1423ed940 0x1423e73b0 # cluster (x,y) shifted by the level

# 7. the recovered pass names (the seven that are not LEA'd next to their call)
.\tools\annore\ghidra.ps1 --game 117 hex 0x1455c5c00 0x860
.\tools\annore\ghidra.ps1 --game 117 hex 0x1455c7800 0x100

# 7. the searches that failed (absence claims, §8)
.\tools\annore\ghidra.ps1 --game 117 searchbytes "81 7F 24 00 00 00 05"
.\tools\annore\ghidra.ps1 --game 117 searchbytes "81 7B 24 00 00 00 05"
.\tools\annore\ghidra.ps1 --game 117 searchbytes "81 7E 24 00 00 00 05"
.\tools\annore\ghidra.ps1 --game 117 searchbytes "B9 00 00 00 05"
.\tools\annore\ghidra.ps1 --game 117 find Residency ; ... find Budget ; ... find Streaming ; ... find PageCache
```

The registration table in this document and in `audit/pass-registry-117.csv` was produced by
parsing the `disasm 0x1422a9fa0 0x1422ab7de` output with the string table
`%TEMP%\opencode\annore\inventory-117\strings.tsv`; the parser is a throwaway script in
`%TEMP%\re117\` (not added to `tools\`).

---

## 8. What could NOT be established, and what was tried

| item | status | what was tried |
|---|---|---|
| which pass issues `ExecuteIndirect`, and whether a plain `DrawIndexedInstanced` path survives | UNKNOWN | the chain is now followed to the submit (§4.4): thunk → `FUN_142432860` (per-kind container at `[0x14735b590]+0x460+kind*0x10`) → `FUN_1424384a0` (per-object constants) → `(**(code **)(*ctx + 0x58))()` per instance record, with `ctx = *(long*)(*(long*)([gs:0x58]+0x180)+0x10)`. The **vtable of that thread-local context was not resolved**, so the primitive is unknown. `searchbytes` for the raw D3D12 slots `+0x68` / `+0x1d8` / `+0x70` inside the emit function → 0 hits each. Earlier attempts: `find ExecuteIndirect` (1 hit, no xref), `find DrawArgs` (12), `find GPUCull` (5, all `ModelGPUCull_*`) |
| the **CPU merge/batch key** (1800: mesh + material id, `OptimizeProps 0x141df4470`) | NOT FOUND | `find OptimizeProps` → 0 hits; the `rd3d::` method sweep (176 matches) holds only `OptimizeTransformers` / `OptimizeFileConfig` / `OptimizeCfg`; no `Merge`/`Batch` engine symbol was located. 117's symbol table is unusable (RTTI obfuscated, [10-GHIDRA.md](ANNO117-10-GHIDRA.md) §4), so an unnamed equivalent cannot be excluded |
| ~~the **residency budget**~~ | **RESOLVED for textures** (§3.5) | found by following the one xref to `rd3d::CTextureStreaming::UpdateEngineSettings` (`0x1455e4a08` → `0x1423fd4d7` → `FUN_1423fd460`): budget = `{0x600,0x28a,500}[tier] × 1 MiB` at `+0x148`. A **mesh** byte budget is still not found: three `cmp dword [r+0x24],0x5000000` encodings (0 hits each), `mov ecx,0x5000000` (4 hits, all in data), `find Residency`/`Budget`/`Streaming`/`PageCache` (no engine symbol) |
| ~~the **terrain LOD predicate**~~ | **RESOLVED** (§2.4b) | found in `FUN_1423ed940` by following `callers 0x1423e73b0`; `P <= 1.0` accept + `P >= 2.0` expand, `max(0.001,d)`, `2tan(fov/2)`, `K = 512/h` with the 2,304,000 budget and the 1200 floor. The earlier scan for a *named* LOD function failed because there is none: the selector is an un-named member of the cluster-tree module (`…\Terrain\TerrainMeshClusterTree.cpp`, `0x1455e3fb0`) |
| the **per-frame chunk/object cap** (1800: `settings+0x170`) | NOT FOUND | no counterpart found in the `CVisibilityTree` traversal (`ForAllObjects` has no counter), and no `ChunkBudget`/`BakeLimit` symbol in the inventory |
| whether the hi-Z pyramid **feeds** the visibility test | UNKNOWN | `Hierarchical Z Generation` is a registered pass (`0x1422aa65b`); no consumer traced. `refs` on the pass name string gives only the registration site |
| what the `engine+0x240..+0x248` vector holds (dispatched at `vtable+0x28` in `BeginFrame`) | UNKNOWN | instruction-level loop found (`0x1422b65d3`/`0x1422b65ec`); the vector's writers were not located. **Do not read it as "the pass list"** — the pass list is `engine+0x270` |
| the meaning of the registered **flag** word (values 0,1,2,4,8,0x10,0x14,0x18,0x20,0x32,0x36,0x64,0x72,0x200) | UNKNOWN | it is the 6th argument and the decompiled body writes it into the 0x30-byte record (`FUN_1422b2700`); no consumer of that field was read |
| ~~the **7 unparsed pass names**~~ | **RESOLVED** (§1.2) | the seven names are loaded through callee-saved registers; a second pass over the same disassembly plus `hex` of `0x1455c5c00..0x1455c6460` and `0x1455c7800..0x1455c7900` recovered all of them: `SSAO`, `Distance Cluster Shadow` ×4, `Rain`, `GUI`. The CSV is updated — **162/162 names** |
| what the `P` output scale (0.5 vs 0.125) and the `[0x14735b590]+0x160` multiplier are for | INFERRED | read from `FUN_1423eeef0`'s `vblendvps` arms and its final `MULSS`; no 1800 counterpart exists in the adopted description, and no consumer of the scaled value other than the `1.0`/`2.0` compares in `FUN_1423ed940` was found |
| the meaning of `island+0xa4` / `+0xa8` (two resolutions) beyond their use | INFERRED | the *uses* are proven in `FUN_1423ed940` (§2.4b); that they are a width/height pair is an inference from the two symmetrical expressions (`*(uint*)(lVar42+0xa4)*scale` and `*(uint*)(lVar42+0xa8)*scale`) |
| whether `island+0xd0` / `+0xd4` are the *shipped* `MinMeshLevel` / `MaxMeshLevel` (the names come from field use, not from a traced store) | INFERRED | `uStack_358 = *(uint*)(lVar42+0xd0)` gates descent and `uVar3 = *(uint*)(lVar42+0xd4)` gates the ceiling — consistent with min/max level; the store from the `0x1422f5260` reader into these offsets was **not** traced |
| whether the 162-byte list at `engine+0x270` is static per session or rebuilt per frame | UNKNOWN | the executor only reads it (`0x1422b694f`/`0x1422b6956`); its writer was not found |
| `CTerrainMeshClusterTree`'s cluster geometry (how a cluster maps to `.tmc` pages) | UNKNOWN | `LoadMeshCluster(uint,uint,uint,bool,bool)` is known by signature only; the tree's `Load` path is a job, and the job body was not decompiled |
| which field of the 0x30-byte registration record holds the variant thunk | UNKNOWN | the thunk is the 4th argument (`R9`) and the 129 thunks decode to 94 targets (§1.2c), but the store from that argument into the record/object was not located; the executor calls `pass->vtable[0x18]`, not a thunk |
| the meaning of the context slots `+0x58` / `+0x78` / `+0xe0` / `+0xe8` / `+0x198` / `+0x1a8` | INFERRED (positional) | the slots are instructions (§1.5b, §4.4); that `+0x198`/`+0x1a8` are barriers, `+0xe8`/`+0xe0` are the tiled/non-tiled dispatch and `+0x58` is the geometry submit is read from their position, not from a resolved vtable |
| the fields of the 0x48-byte state record | UNKNOWN | the stride (0x48), the two bases (`[0x14735b648]+0xe40` and `[[0x14735b648]+0x1558]`) and the field read at `record+0x44` are read out of `FUN_142623560`; the index map at `0x1455d3d40` was corrected from "record array" to "u32 index map" by `hex 0x1455d3d40 0x120` (§1.2c). No other field of the record was named |
| the present `SyncInterval` | UNKNOWN | the present is `CALL [RAX+0x108]` on `[0x14735b620]` (`0x1422b6c16`); the swap-chain creation site was not decompiled. 1800's equivalent is also UNKNOWN (*ADOPTED*) |

---

## 9. Evidence index (one line per finding)

| finding | evidence |
|---|---|
| engine singleton | `0x1422b67c9 MOV RDI,[0x1474f54b8]` (ExecuteRenderPasses), `0x1422b61a7 MOV RSI,[0x1474f54b8]` (BeginFrame) |
| 117 engine log names | strings `0x1455c7c68` `0x1455c7aa8` `0x1455c7b90` `0x1455c76c8` `0x1455c7c18` `0x1455c8a98` `0x1455c8d40` |
| no `ExecutePassList` in 117 | `find ExecutePassList` → 0 hits (133,132 strings) |
| 162 pass registrations | `callargs 0x1422a9fa0 0x1422b2700` → "162 call site(s)" |
| registration arg roles | `0x1422b2725 MOVZX ESI,DL` / `0x1422b2728 MOVZX EDI,R8B` / `0x1422b272c CMP RSI,RAX` / `0x1422b2792 MOV R14,[RAX+RSI*8]` / `0x1422b27cd MOV RCX,[RBP+RDI*8+0x90]` |
| 29 pass ids, 27 MT slots | derived from the 162 rows (CSV), `0x1422b2721 SAR RAX,0x3` bound |
| the 49 `MT_` labels | `ptrstr 0x1455cf9b0 49`; `0x1422b6821 MOV EBP,0x31`, `0x1422b681a LEA RBX,[RDI+0x90]` |
| pass execute = `vtable+0x18`, byte list at `+0x270` | `0x1422b694f`/`0x1422b6956`/`0x1422b6962`/`0x1422b696c`/`0x1422b6975`/`0x1422b6987` |
| frame stage order | `0x1422b68b4` (PRERENDER (Main)) → `0x1422b68e3` (PRERENDER: %hs) → `0x1422b6a9b` (EXECUTE_RENDER_PASSES) → `0x1422b6af0` (POST_RENDER) → `0x1422b6b56` (RESET) → `0x1422b6c88` (PRESENT) |
| passes execute in `EndFrame` | `callers 0x1422b67b0` → `0x1422c928f <- FUN_1422c8c20`; `callers 0x1422c8c20` → `0x1422be337`, `0x1422cc903`, `0x142425f08` |
| present | `0x1422b6c16 CALL [RAX+0x108]`, `RAX = *[0x14735b620]` |
| per-MT slot calls | `+0x70` `0x1422b6833`, `+0x90` `0x1422b6908`, `+0x98` `0x1422b6b1b`, `+0xa0` `0x1422b6b7d` |
| `engine+0x240` loop at `vtable+0x28` | `0x1422b65d3`/`0x1422b65da`/`0x1422b65ec` |
| `DefineRenderPassIO` writes 0x40 B records | decompiled `FUN_1422b2870`; string `0x1455c76c8` |
| G-buffer targets | `RT_GBUFFER_0_NORMALS` `0x1455ffe40` … `RT_GBUFFER_3_VELOCITY` `0x1455ffae8`; `cGBuffer*` `0x1455eec50..70` |
| tiled deferred | `data/shaders/fx/deferred_shading.fx` `0x145605ab0`; `DEFERRED_SHADING_TILE_SIZE_X` `0x145605bb0`; `Deferred_TileClassificationBuffer` `0x145605a88`; `Deferred_DispatchArgsBuffer` `0x145605b90` |
| clustered shading | `rd3d::CClusteredShading::Create` `0x1455ee358`; resources `0x1455ee2b8..0x1455ee3a0` |
| no `psTerrainDeferred` | `find psTerrain` / `find TerrainDeferred` / `find TerrainPass` → 0 hits |
| three terrain paths | registrations `0x1422aa0d5`, `0x1422aa1f1`, `0x1422aacd7` |
| visibility tree | `rd3d::CVisibilityTree::ForAllObjects` `0x1455d43d0` → `0x14a813540`; `0x14a813578`, `0x14a8135c5`, `0x14a813735`, `0x14a813741`, `0x14a813769` |
| model GPU culler + no prop culler | `model_culler.fx` `0x1455fecd0`; `ModelGPUCull_*` `0x1455fe8d8..928`; `find prop_culler` 0 hits |
| terrain shadow culling | `terrainShadowCullDrawArgs` `0x1455c6f38`; `cTerrainShadowCullResultBuffer` `0x1455e3d10` |
| hi-Z pass | registration `0x1422aa65b` ("Hierarchical Z Generation") |
| LOD fields read by 117 | `MinMeshLevel` `0x1455ca758` used at `0x1422f5505`; `MaxMeshLevel` `0x1455ca748` at `0x1422f5546` |
| mesh-cluster streaming, 3 in flight | `0x1423e73e6`, `0x1423e73fc CMP [RSI+0x2c],0x3`, `0x1423e743d INC`; signature string `0x1455e3de0` |
| texture streamed pages | `StreamedPage` `0x1455e38a0`, `0x1456034b8`, `0x145603500` |
| no 80 MiB residency compare | three `searchbytes` patterns (0 hits), `B9 00 00 00 05` (4 data hits), four `find`s (no engine symbol) |
| instance buffers / indirect | `cInstanceDataBuffer` `0x1455fea50`; `cDrawArgs` `0x1455fea40`; `cIndirectDrawArgs` `0x1455ed500`; `ExecuteIndirect` `0x1455d58a8` |
| bindless materials | `CreateBindlessMaterialTables` `0x1455e1810`; `cBindlessTextures` `0x1455d53d8`; `EF_BINDLESS` `0x145615ea0` |
| leaked 117 source tree | `find Anno8MS` → 326 hits; 9 `RenderEngine` paths, e.g. `0x1455e3fb0` (`TerrainMeshClusterTree.cpp`), `0x1455e3720` (`StreamedTexture.cpp`), `0x1455e1540` (`Fusion\Manager\TextureManagerFS.cpp`) |
| terrain LOD selector | `FUN_1423ed940`; accept `if ((fVar48 <= 1.0) \|\| (level == 0))`, expand `if ((2.0 <= fVar48) && ((key & 0x3c00000) != 0)) FUN_1423ef820()`; reached from `callers 0x1423e73b0` |
| LOD level ladder (117 offsets) | `uStack_358 = *(uint *)(lVar42 + 0xd0)` (min), `uVar3 = *(uint *)(lVar42 + 0xd4)` (max), `fVar11 = (float)*(uint *)(lVar42 + 0xa4) * *(float *)(lVar42 + 0xb0)`, `fVar45 = (float)(uint)((int)plVar34[1] << level)` |
| LOD P function | `FUN_1423eeef0`: `max(0.001, d)` (`0x3a83126f`), `/ (d * FUN_1423ef0b0())`, `/ FUN_1423ef120()`, `* 0.5 or 0.125`, `* [0x14735b590]+0x160` |
| `2 tan(fov/2)` | `FUN_1423ef0b0`: `fVar2 = FUN_14523ab40(*(float *)(view + 0xac) * 0.5); return fVar2 + fVar2;`, `view = [0x14735b550]+0x40 + *(uint*)([0x14735b550]+0x20) * 0x13e0` |
| pixel scale K | `FUN_1423ef120`: `1423ef1a5 VMULSS XMM2,XMM0,[0x14638cf10]` (2304000.0), `1423ef1d8 VMINSS XMM1,XMM7,[0x14638cde8]` (1200.0), `1423ef1e7` [0x14638cd9c] (512.0), `1423ef19d MOVSS [RBX+0xe8]`, `1423ef1f3 MOVSS [RBX+0x1dc]`, area via `1423ef154`/`1423ef183 CALL [RAX+0xd0]` |
| cluster key layout | `(level & 0xf) << 0x16 \| (x & 0x7ff) \| (y & 0x7ff) << 0xb` (decompiled body of `FUN_1423ed940`) |
| cluster addressing | `callargs 0x1423ed940 0x1423e73b0`: `1423ee511 ADD RCX,0xe8`, `1423ee50c SHRX EDX,ESI,EAX`, `1423ee507 SHRX R8D,EBX,EAX` |
| the seven recovered pass names | `hex 0x1455c5c00 0x860` → `SSAO` @`0x1455c6448`, `Distance Cluster Shadow` @`0x1455c6348`, `Rain` @`0x1455c7844`, `GUI` @`0x1455c5c18` |
| variant thunks per registration | `hex 0x1422ab7e0 0xbc0` → 16-48 B thunks (`1422ab850 ba 00 00 08 00` + `e9 06 7d 37 00`), 129 thunks / **94 distinct targets** (decoded in `%TEMP%\re117\thunks.csv`) |
| the shared mask implementation | `FUN_142623560` (`funcs` → `CALLERS=0`): mask at `+0x124`, `idx = *(uint*)(0x1455d3d40 + ((s*0x7c4acdd)>>0x1b)*4)`, accepted if `< 0x18`, record at `idx*0x48` inside `[0x14735b648]+0xe40` (or `[[0x14735b648]+0x1558]` when `[0x1474f54b8]+0x3bc == 2`), field read at `record+0x44` |
| the geometry pass body | `FUN_142432860`: five bindings at `pass+0x90/0x98/0xa0/0xa8/0xb0` (each `CALL [reg+0x10]`), conditional `pass+0x38`, per-kind container `((kind+0x46)*0x10 + [0x14735b590])`, intrusive-tree walk with the `0x19` leaf byte, `FUN_1424384a0` per non-empty node |
| the per-object emit | `FUN_1424384a0`: `pass+0x40/+0x50` from `obj+0x44/0x4c/0x50/0x58`, `pass+0x60/+0x64` from `obj+0xa4/+0xa8 × obj+0xb0`, `pass+0x6c`/`+0x70` from `obj+0x280/+0x288`, `pass+0x74/+0x78` from `[0x14735b590]+0x370/+0x374`, then `(**(code **)(*ctx + 0x58))()` per instance record with `ctx = *(long*)(*(long*)([gs:0x58]+0x180)+0x10)` |
| no raw D3D12 draw slot in the emit | `searchbytes "FF 90 68 00 00 00"` / `"FF 90 D8 01 00 00"` / `"FF 90 70 00 00 00"` over `0x1424384a0..0x142439100` → 0 hits each |
| the deferred tile size | `FUN_14264bcd0` (`0x14264c09f` region): `uVar14 = (int)width + 0xf >> 4`, `height + 0xf >> 4`, stored as a pair at `tier+0x88` — **16×16 tiles** |
| the tiled dispatch and its gate | `FUN_14264bcd0`: `if (([0x14735b640]+0xbf0 & 1) == 0) FUN_1424fb720(); else if (+0xc10 && +0xc20 && +0xc18) { … for (u=0; u<0x3c; u+=0xc) { if (FUN_1424e6b70()==1 && FUN_1424e6c50()) (**(code **)(*ctx+0xe8))(); } }` |
| the per-tier resource bases | `FUN_14264b790` / `FUN_14264bcd0`: `if ([0x1474f54b8]+0x3bc == 2) {base = 0x368; res = +0xc08} else {base = 0x2c0; res = +0xc00}`; entries `base+0x10/0x18/0x20/0x30/0x38/0x40/0x48/0x58/0x70/0x78/0x80/0x88/0xa4` |
| the shared thread-local context | `*(long **)(*(long *)([gs:0x58] + 0x180) + 0x10)` — used for geometry submit `[+0x58]` (§4.4) and for the deferred barriers/dispatch `[+0x198]`/`[+0x1a8]`/`[+0xe8]` (§1.5b) |
| the two resolve dispatch slots | tiled: `FUN_14264bcd0` `(**(code **)(*ctx+0xe8))()` inside `for (u=0; u<0x3c; u+=0xc)`; non-tiled: `FUN_1424fb720` `(**(code **)(*ctx+0xe0))()` inside `for (u=0; u<n; u++)` |
| the pending work item | `ctx+0x1b0` holds a **pointer** to the item being resolved (`FUN_1424e6b70`: `*(long *)(ctx + 0x1b0) = item`), `ctx+0x1b8` the current sub-item (`FUN_1424e6c50`), retired by `FUN_1424e6d30` via the sub-item `vtable+0x30`; both cleared by the resolve paths |
| hi-Z is a per-level pyramid build | `FUN_142650890` (thunk `0x1422abb10`): three bindings at `param+0x210/0x218/0x220`, `levels = *(int *)(ctx + 8) + 9`, `do { … (**(code **)(*ctx + 0xe0))(); … } while (… < levelCount)`, then `*(u64 *)(ctx + 0x1b0) = …` |
| the `0xe0` vs `0xe8` dispatch pairing (INFERRED) | `0xe0` used by `FUN_1424fb720` (non-tiled resolve) and `FUN_142650890` (hi-Z, per level); `0xe8` used only by the tiled resolve `FUN_14264bcd0`, which is also the only path gated on the draw-args buffer (`Deferred_DispatchArgsBuffer`) and the three tile buffers |
| the object container layout | both `FUN_142432860` and `FUN_1423ef9b0` walk nodes with tree links `+0x00/+0x08/+0x10`, leaf byte `+0x19`, instance vector `+0x28..+0x30`, emitting iff `node[5] != node[6]` |
| the shadow variant of the pass | `FUN_1423ef9b0` (`Terrain Shadow`, thunk `0x1422abbd0`): gate instruction-verified (`1423ef9e1 MOV RDX,[RAX+0x540]`, `1423ef9f6 CMP byte [RAX+0x548],0`, `1423ef9ff`/`1423efa09`/`1423efa15` for `+0x578/+0x580/+0x588`); setup binding `1423efa1f MOV RCX,[RCX+0x120]` + `1423efa39 CALL [RAX+0x10]` (R8B=3, [RSP+0x20]=0xff), then `1423efa3c MOV EDX,0x6`. Its container offset is **not** instruction-verified (§4.5) and the `+0x4b0` reading is withdrawn |
| the resolve work-item model | `FUN_1424e6b70` stores a **pointer** at `ctx+0x1b0` and returns the sub-item count; `FUN_1424e6c50` stores the accepted sub-item at `ctx+0x1b8` after its `vtable+0x28` returns non-zero; `FUN_1424e6d30` retires it via `vtable+0x30` and clears `ctx+0x1b8`/`ctx+0x1e8` |
| one submit slot for all opaque geometry | `FUN_142438cc0` (shadow emit) ends in `(**(code **)(*plVar5 + 0x58))()` with the same `[gs:0x58] → +0x180 → +0x10` context as `FUN_1424384a0` (main emit, §4.4); shadow constants go to `param_4+0xe0`/`+0xe8` first |
| the texture residency budget | `FUN_1423fd460` (`rd3d::CTextureStreaming::UpdateEngineSettings`, string `0x1455e4a08`, xref `0x1423fd4d7`): tier `[0x14735b4f0]+0x1e8` clamped at 2, multipliers `0x600`/`0x28a`/`500`, `× 0x100000`, stored at `+0x148`; reduced mode `+0x16dc` = `min(budget-0xfa00000, m<<0x13)`; above-8 GiB allowance from `[0x1474f56c8]+0x128` divided by `{0xa,0x14,0x28}` |
| the terrain-shadow cull gate | `FUN_1423ef9b0` requires `[0x14735b590]+0x540` (with `+0x155` set), `+0x548`, and `+0x578`/`+0x580`/`+0x588`, then binds `param+0x120` and calls `FUN_142432ac0()` |
| the shadow emit submits through the same slot | `FUN_142438cc0`: `(**(code **)(*plVar5 + 0x58))()` with `plVar5` from `[gs:0x58] → +0x180 → +0x10`, after writing `param_4+0xe0`/`+0xe8` |
| the submit call arguments (verified) | `14243889f MOV RAX,[R14]`, `1424388a2 LEA R8,[RSI+0x20]`, `1424388a6 XOR R9D,R9D`, `1424388a9 XOR EDX,EDX`, `1424388ab MOV RCX,R14`, `1424388ae CALL qword ptr [RAX+0x58]` — `ctx->vtable[0x58](ctx, 0, &node+0x20, 0)` |
| the thread-local context chain (verified) | `142438594 MOV RCX,GS:[0x58]`, `1424385b1 MOV RCX,[RCX]`, `1424385ac MOV EAX,0x180`, `1424385cb MOV RCX,[RAX+RCX]`, `1424385e1 MOV R14,[RCX+0x10]` |
| node descriptor offsets (verified) | `142438894 CMP qword [RSI+0x28],0`, `1424388a2 LEA R8,[RSI+0x20]`, `1424388c4 LEA RDX,[RSI+0x30]`, `1424388d0 TEST byte [RSI+0x54],1`, `1424388d6 LEA RDX,[RSI+0x40]` |
| viewer has no indirect path | `ExecuteIndirect` 0 hits over every `*.cs` under `src\`; 16 `DrawIndexedInstanced` call sites, 14 with instance count `1` |
