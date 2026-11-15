# Planar water reflection — what `Anno1800.exe` actually does

Game: **Anno 1800** (`Anno1800.exe`, image base `0x140000000`, sha256 `c323fd6b…da1e7`).
Date: 2026-11-13. Status: analysis only — nothing in `src\IslandEditor.Viewer\**` was touched, no
gate was run.

Project used: `tools\annore\ghidra.ps1 --project ghproj_water_refl` (private clone, 0 instructions
analysed: every function is a 1-byte stub, so *all* call edges below come from PE byte scans or from
`.pdata` boundaries, and every code quote was produced by `decompile`/`disasm` on demand).

Cross-referenced against:
`C:\Users\vadim\Desktop\anno-editor-trunk\work\INVENTORY-1800.md` (pass list),
`work\captures\anno1800_frame100367.rdc.{draws,blocks,resources}.jsonl`,
`reference\shaders\1800\data\shaders\**` (shipped `.fx`/`.fxh` source).

Evidence classes used below, exactly as `AGENTS.md` requires:

| tag | meaning |
|---|---|
| **CONFIRMED-2** | two independent methods agree (e.g. exe instructions **and** capture values, or exe **and** shipped shader) |
| **CONFIRMED** | one method, instruction-level (address + the instruction) or data-level (file + line) |
| **INFERRED** | reasoning from confirmed facts, not yet contradicted; no second method yet |
| **UNKNOWN** | not established; the scan that was tried is listed in §6 |

---

## 0. Answers in one table

| question | answer | class |
|---|---|---|
| mirror camera or mirrored geometry? | **Mirror camera.** The eye/lookAt are negated in Y (plane = world `y=0`) and the view matrix's Y row is negated; the terrain world matrices are **identical** to the main pass. | **CONFIRMED-2** (capture constants + shipped shader/`cMtxViewProjUnmirrored`), no contradicting evidence |
| what starts the run | Pass **8** of the pass list, five stage callbacks (stage 0/1/2/5/10 = model/terrain/prop/cloth/particle), each of which renders with a technique whose `RenderTarget = RTT_REFLECTION`. The terrain stage submits scene groups 3 and 4 with terrain techniques 7 and 8. | **CONFIRMED** (exe registration + capture) |
| reflection targets | `RT_REFLECTION_MAP_COLOR` `R16G16B16A16_FLOAT`, 3 mips, **full** back-buffer size; `RT_REFLECTION_MAP_DEPTH` `D32S8_TYPELESS`, 1 mip; `RT_REFLECTION_MAP_TEMP` same as colour, 3 mips. | **CONFIRMED-2** (capture resource table + exe creation function) |
| `cScreenReflectResFactor` 0.5 | **not** the planar map. It belongs to the screen-space (SSR) chain: those targets are 1920×1080 against a 3840×2160 back buffer. | **CONFIRMED** (capture sizes) + **CONFIRMED** (exe writes the field at `0x141e6810f`) |
| blur (`psWaterReflection`) | 2 full-screen draws of **6 vertices** into `RT_REFLECTION_MAP_TEMP`, `ZEnable=FALSE`, one `cMipMapLevel` per draw (0 measured), input `cTexture0` = the raw colour map. | **CONFIRMED** (capture + shipped shader) |
| what the water samples | `cReflectionColorMap` = the **raw** map (`RT_REFLECTION_MAP_COLOR`), `cReflectionDepthMap` = the raw depth, LOD = `roughness` ∈ [1.0, 2.25]. | **CONFIRMED** (capture binds + shader) |
| 10 taps / `alpha >= 0.001` | shader-side only, `water_reflection.fx:56-92`; no engine-side threshold in the functions examined. | **CONFIRMED** for the shader; **CONFIRMED (scan)** for "no engine constant nearby", §3 |

---

## 1. The reflection render run

### 1.1 Where the pass sits in the frame

`rd3d::CRenderEngine::DefineRenderPassIO` is the registrar. One function builds the whole pass table:

```
FUN_141c389b0 → FUN_141c3d9f0(engine, passIndex, stage, callback, name)
```

`FUN_141c3d9f0` stores `{stage, callback, name}` into a per-pass vector. The relevant instructions
are `0x141c3daf4  MOV RCX,qword ptr [RDI + R15*8 + 0x230]` (the stage object for `param_3`),
`0x141c3daff  CALL qword ptr [RAX + 0x80]` (get that stage's entry vector) and
`0x141c3db0a  MOV qword ptr [RAX + 0x8],RBX` (push).

The five reflection registrations, read as instructions (`0x141c38cc9…0x141c38d69`). At that point
`RSI = 0` (the shadow-cascade loop before it ends with `0x141c38cbf SUB RSI,0x1` / `JNZ`), so
`LEA EDX,[RSI+0x8]` gives **pass index 8** for all five:

| stage (`R8B`) | name (`RDX` string) | callback (`R9`) | instruction |
|---|---|---|---|
| 0 (`XOR R8D,R8D` @ `0x141c38cd0`) | `Model Reflection` `0x1451e3f60` | `0x141c394e0` | `0x141c38ce5 CALL 0x141c3d9f0` |
| 2 (`MOV R8B,0x2` @ `0x141c38cf1`) | `Prop Reflection` `0x1451e3f50` | `0x141c394f0` (thunk → `0x141f07c40`) | `0x141c38d06 CALL` |
| 1 (`MOV R8B,0x1` @ `0x141c38d12`) | `Terrain Reflection` `0x1451e3f90` | `0x141c39500` = `TerrainReflectionPassCallback` | `0x141c38d27 CALL` |
| 5 (`MOV R8B,0x5` @ `0x141c38d33`) | `Cloth Reflection` `0x1451e3f78` | `0x141c39530` | `0x141c38d48 CALL` |
| 10 (`MOV R8B,0xa` @ `0x141c38d54`) | `Particle Reflection` `0x1451e3fc0` | `0x141c39540` (`XOR EDX,EDX` / `JMP 0x141edfa10`) | `0x141c38d69 CALL` |

`stage` is the *content selector*, not the order: the same numbers appear on the shadow passes
(`Terrain Shadow` stage 1, `Props Shadow` stage 2, `Cloth Shadow` stage 5, `Particle` stage 10, …),
so 0=model, 1=terrain, 2=prop, 4=decal, 5=cloth, 10=particle, 0x10=ghost, 0x12=physics.

Pass execution (`0x141c42170`, `ExecutePassList`) walks `frame+0x10…+0x18`; per pass it calls
`view->vtable[0x248](view, passIndex)`, then `pass->vtable[0x28]()`, then every registered callback
whose stage object reports "needed":

```
0x141c422bb  MOV RCX,qword ptr [R8 + RAX*8 + 0x230]   ; stage object for this entry
0x141c422cb  CALL qword ptr [RAX + 0x8]              ; stage->IsNeeded()
0x141c422ce  TEST AL,AL
```

> **Correction recorded, so it is not repeated.** `0x141c394d0` is the function that pushes render
> state, sets the viewport from the target's `+0x50/+0x54` size, draws props and pops state — it
> reads like the prop reflection, and was first taken as such here. The registration table falsifies
> it: `0x141c394d0` is registered with stage 2 and the name `0x1451e3f30` = **Props Shadow**. Prop
> *Reflection* is `0x141c394f0` (thunk → `0x141f07c40`), see the table above.

### 1.2 What starts the run

There is **no separate "begin reflection" call that sets the target**. The target is chosen by the
*technique*: every effect that draws into the reflection declares it in the shipped data —

```
terrain.fxh:2284  technique TerrainReflectionSimple   { RenderTarget[0] = RTT_REFLECTION; RenderTarget[1] = RTT_REFLECTION; … }
terrain.fxh:2308  technique TerrainReflectionDetailed { RenderTarget[0] = RTT_REFLECTION; … }
model_pbr.fx:243-244, model_lowpoly.fx:230-231, model_vertex_anim.fx:663-664, model_water.fx:800-801,
cloth.fx:1052, particle.fx:1184-1186/1223-1225  …  RenderTarget = RTT_REFLECTION
```

`RTT_REFLECTION` is a *name* in the engine's texture-group enum: the pointer table at `0x145f04b80`
has `[17] → 0x1451e4d48 "RTT_REFLECTION"`, `[26] → 0x1451e4e28 "RTT_WATER_REFLECTION"`
(`ptrstr 0x145f04b80 24`).

The terrain stage is the only one that draws on the captured frame, and it is the first thing that
touches the target:

```
TerrainReflectionPassCallback (0x141c39500):
  0x141c39506  MOV EDX,0x3      ; scene group 3
  0x141c3950e  LEA R8D,[RDX+0x4] ; -> 7  (technique index 7)
  0x141c39512  CALL 0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 3, 7)
  0x141c39517  MOV EDX,0x4      ; scene group 4
  0x141c3951f  LEA R8D,[RDX+0x4] ; -> 8  (technique index 8)
  0x141c39528  JMP  0x141de4c10  ; SubmitTerrainSceneGroup(ctx, 4, 8)
```

`SubmitTerrainSceneGroup` (`0x141de4c10`) binds the four terrain constant blocks from
`[0x1462bc758]+0x50/+0x58/+0x60/+0x68` and then walks the node tree, calling
`DrawTerrainNode` (`0x141de4d2b  CALL 0x141de4da0`) for every node whose group is non-empty.

Technique indices 7/8 = `TerrainReflectionSimple` / `TerrainReflectionDetailed` **INFERRED** from
the declaration order in `terrain.fxh` (0 `TerrainDefault`, 1 `…Simple`, 2 `…Detailed`, 3
`TerrainShadow`, 4 `…ShadowDetailed`, 5 `TerrainNormalsDepth`, 6 `…Detailed`, 7
`TerrainReflectionSimple`, 8 `TerrainReflectionDetailed`). The capture corroborates: the reflection
draws use one shader pair with **no hull/domain stage**, i.e. only the *Simple* (untessellated)
variant produced draws on that frame.

**Capture, frame 100367** (CONFIRMED, `draws.jsonl`):

```
109 draws, events 16115 … 16656, targets ['2D Render Target 774'] + depth '2D Depth Target 775'
every one: Vertex ResourceId::1677, Pixel ResourceId::1734   (no Hull/Domain)
compare main pass 16710:  Vertex 1677, Hull 1703, Domain 1704, Pixel 1705
```

So the reflection run is *the same terrain geometry, one technique lower in the ladder, into a
different target set* — not a second scene graph.

### 1.3 Mirror camera vs mirrored geometry — **mirror camera**

The water shader's lookup (`water_ocean.fx:202`)

```
output.PositionReflectTS = MUL(float4(output.PosWS.x, -max(0, output.PosWS.y), output.PosWS.z, 1.0), cMtxViewProjTex).xyw;
```

is mathematically *identical* for the two candidate implementations, because
`(x,-y,z)·VP ≡ (x,y,z)·(M·VP)` for `M = diag(1,-1,1,1)`. The shader therefore cannot decide it —
the capture does.

#### Evidence A — the constants themselves (CONFIRMED, capture)

Same draw shader pair, reflection draw `event 16115` vs main draw `event 16710`
(`blocks.jsonl`, block `cbCamera`):

| field | reflection | main |
|---|---|---|
| `cCamPosition` | `(1920.9884, **-42.6019974**, 2076.7231, 1)` | `(1920.9884, +42.6019974, 2076.7231, 1)` |
| `cCamLookAt` | `(1928.1377, **-26.9669857**, 2149.7261, 1)` | `(1928.1377, +26.9669857, 2149.7261, 1)` |
| `cMtxView` row 1 | `(0, **-0.9780294**, **+0.2084669**, 0)` | `(0, +0.9780294, -0.2084669, 0)` |
| `cMtxViewProj` row 1 | `(0, **-3.5338776**, **+1.0003196**, +0.2084669)` | `(0, +3.5338776, -0.2084669, -0.2084669)` |
| `cMtxProj` | `(2.0324605,0,0,0, 0,3.6132631,**-0.9783581**,0, 0,0,**0.2084579**,1, 0,0,**-42.5861282**,0)` | `(2.0324605,0,0,0, 0,3.6132631,0,0, 0,0,1,1, 0,0,-0.5,0)` |

and, decisively, the *per-object* block is byte-identical:

| block | reflection vs main |
|---|---|
| `cbTerrainRenderParams` (all 11 members incl. `cTrnIslandMatrix0/1`, `cTrnRenderParams`) | **identical** (`cTrnIslandMatrix0` is the island→world matrix) |

The eye is negated **exactly** (`42.6019974 → -42.6019974`), so the mirror plane is `y = 0` — the
engine's sea level — and it is a constant of the renderer, not a value read from the island.

#### Evidence B — the shader knows it is mirrored (CONFIRMED, shipped data)

`cbCamera` carries **`cMtxViewUnmirrored` and `cMtxViewProjUnmirrored`**
(`constants.fxh`, listed in `docs/anno1800/engine/ENGINE-SHADER-FAMILIES.md:217`). A field whose
only purpose is "the same matrix, un-mirrored" exists because the *camera* is what gets mirrored.
Measured: in the reflection draw `cMtxViewProjUnmirrored` row 1 is `(0, +3.5338776, -1.0000669,
-0.2084669)` — the same camera with the Y row un-negated.

#### Evidence C — what is *not* there (CONFIRMED negative)

* No `-1` on Y in any per-object matrix: `cbTerrainRenderParams` identical (Evidence A), and the
  capture's prop/model blocks would show it too (this frame has none into the map).
* No mirror matrix literal in the exe: the exact byte patterns for `diag(1,-1,1,1)` row-major
  (64 B) and `diag(1,-1,1)` (48 B) occur **0 times** in the whole 430 MB image; the float run
  `(1, 0, -1, 0)` occurs twice (`0x14550dbc8`, `0x14550dc10`) and both are inside the *sorted float
  constant pool* (neighbours `3.838867, 3.861816, 3.923141 …`), i.e. coincidences, not a matrix.
  So the mirror is **computed**, not a constant.

#### Evidence D — the winding flip is handled in the shipped shader (CONFIRMED, data)

```
terrain.fxh:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; … }
terrain.fxh:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  … }
terrain.fxh:2296-2297   SetStateBlock(sbTerrainReflectionCW, 0);
                        SetStateBlock(sbTerrainReflectionCCW, 1);
```

A determinant-`-1` view (or a negative-scale world) flips screen-space winding, so the engine draws
the map **twice, once per cull side**. This is consistent with a mirrored camera and is why 109
draws cover relatively little geometry. (It is equally consistent with mirrored geometry, hence
*D* is support, not proof.)

**Verdict:** mirror camera, plane `y = 0`, no geometry mirroring.

#### The projection is clipped at the water plane (INFERRED, exact-math but not located in code)

`cMtxProj` for the reflection draw is not `P·M` or `M·P`; it has a Y-dependent Z row. In row-vector
form (`clip = p·M`), the third column becomes `(0, -0.9783581, 0.2084579, -42.5861282)` where the
main pass has `(0, 0, 1, -0.5)`, i.e.

```
ndc.z = ( -0.9783581·y + 0.2084579·z - 42.5861282 ) / z          (main: 1 - 0.5/z)
```

The `y` term means the near plane is a *plane*, not a constant `z`: it is the oblique near-plane
clip at the mirror plane, the standard "don't draw what is below the water" trick. **INFERRED** —
the numbers fit, the code that builds it was not located (§6).

Consequences worth keeping: the reflection pass has its own near/far behaviour (depth is
compressed into roughly `ndc.z ∈ [0, 0.21]`), so the reflection depth buffer is **not**
interchangeable with the main one, and `cProjDesc` (near 0.5 / far 750 / fov 0.54 / aspect 1.7778)
is unchanged for the mirrored camera (`cProjDesc` and `cFOV` identical in both draws).

### 1.4 `cScreenReflectEnabled` / `cScreenReflectResFactor` — the exe consumer

Both are written into `cbPerFrame` by `PackPerFrameConstants` (`0x141e680dd…0x141e6811b`):

```
0x141e680dd  MOV RBX,qword ptr [0x1462bc798]     ; settings singleton
0x141e680e4  MOV RAX,qword ptr [RBX + 0x70]      ; screen-reflect settings object
0x141e680e8  CMP byte ptr [RAX + 0x8],0x0        ; enabled flag
0x141e680ee  MOVAPS XMM0,XMM15                   ; (1.0f) when set
0x141e680f4  XORPS XMM0,XMM0                     ; else 0.0f
0x141e68100  MOVSS dword ptr [RDI + 0x104],XMM0  ; cbPerFrame.cScreenReflectEnabled
0x141e6810c  MOV EAX,dword ptr [RAX + 0xc]       ; resource factor
0x141e6810f  MOV dword ptr [RDI + 0x108],EAX     ; cbPerFrame.cScreenReflectResFactor
0x141e68115  MOV EAX,dword ptr [RSI + 0x3e8]     ; frame counter
0x141e6811b  MOV dword ptr [RDI + 0x10c],EAX     ; cbPerFrame.cScreenReflectFrameCounter
```

So the *only* exe consumer of the factor that is proven is the constant-buffer field (the shaders
read it). **It does not size the planar reflection map.** Measured (capture):

| target | size | = back buffer × |
|---|---|---|
| `616` / `617` (main colour + depth, run 8) | 3840×2160 | 1.0 |
| `2D Render Target 774` (`RT_REFLECTION_MAP_COLOR`) | 3840×2160 | **1.0** |
| `2D Depth Target 775` | 3840×2160 | 1.0 |
| `2D Render Target 776` (`RT_REFLECTION_MAP_TEMP`) | 3840×2160 | 1.0 |
| `417–422` (`cScreenReflectMap` 421, `…NormalMap` 418, post chain) | 1920×1080 | **0.5** |

So the *scene* (opaque pass and its planar reflection) is full 4K on this frame; only the screen-space
/ post chain halves.

`cbPerFrame.cBackBufferSize = (3840, 2160)`, `cScreenReflectEnabled = 1.0`,
`cScreenReflectResFactor = 0.5`, `cScreenReflectFrameCounter = 100367` (frame 100367's own block
dump, event 7704).

Which code multiplies the factor into the SSR target sizes is **UNKNOWN** (§6); what is certain is
that the planar map is not scaled by it.

### 1.5 The targets are created by the water renderer

`FUN_141ec2550` is the water renderer's init/resize, and it creates the reflection targets itself
(called from `0x141ec258e`; the resize path is the other caller, `0x141ec5521` calls the same
function):

```
FUN_141ec2550:
  FUN_141ec29b0(this)           ; ?
  FUN_141ec3510(this)           ; ?
  FUN_141ec3b70(this)           ; <- creates RT_REFLECTION_MAP_COLOR / _DEPTH / _TEMP
  FUN_141ec4c30(this)           ; <- loads water_physical_waves.fx (+0x78) and water_reflection.fx (+0x80)
```

`FUN_141ec3b70` (CONFIRMED, instructions):

```
0x141ec3cfb  MOV dword ptr [RSP+0x54],0x2        ; descriptor field
0x141ec3d03  MOV dword ptr [RSP+0x60],0x8        ; descriptor field
0x141ec3d0b  MOV qword ptr [RSP+0x58],0x1b       ; 27
0x141ec3ce5  MOVSS XMM0,dword ptr [R12+0xf0]     ; R12 = [0x1462bc5e8], size source
0x141ec3cef  MOVSS dword ptr [RSP+0x64],XMM0     ; size slot A
0x141ec3cf5  MOVSS dword ptr [RSP+0x68],XMM0     ; size slot B
0x141ec3d33  LEA RDX,[0x14520de18]  'RT_REFLECTION_MAP_COLOR'   (name, len 0x17)
0x141ec3d44  MOV dword ptr [RSP+0x50],0x3        ; mip count = 3
0x141ec3d50  MOVSS XMM0,dword ptr [R12+0xf0]
0x141ec3d5a  MOVSS dword ptr [RBP-0x2c],XMM0     ; depth size slot A
0x141ec3d5f  MOVSS dword ptr [RBP-0x28],XMM0     ; depth size slot B
0x141ec3d73  MOV dword ptr [RBP-0x34],0x3        ; mip count = 3
0x141ec3d95  LEA RDX,[0x14520de30]  'RT_REFLECTION_MAP_DEPTH'
0x141ec3ef6  LEA RDX,[0x14520de48]  'RT_REFLECTION_MAP_TEMP'
```

`mip count = 3` is confirmed twice: by `0x141ec3d44`/`0x141ec3d73` and by the capture
(774 and 776 both `mips: 3`). The **format enum values** (`8`, `0x1b`, `2`) are written but their
enum meaning is not decoded — the DXGI formats below come from the capture, and are the ones to
port. Also note `RT_WATER_PARTICLES_MAP_*` is created by the same function for a different feature
(water spray), not for the reflection.

---

## 2. Water-side sampling

### 2.1 Register resolution (exe)

`FUN_141d1bc80` resolves shader-resource handles per technique-set. For the *main* view
(`param_2 == [0x1462bc658+0x30]`) and only when `[param_2+0x150]` is set (the set compiled), it
fills the water pass's handle table:

| handle slot | name string | store |
|---|---|---|
| `this+0x18` | `cWaterFlowMap` `0x1451f6c30` | `0x141d1bd70` |
| `this+0x20` | `cUnderwaterHeightMap` `0x1451f6c40` | `0x141d1be30` |
| `this+0x28` | **`cReflectionColorMap` `0x1451f6c00`** (`LEA` at `0x141d1be3e`) | `0x141d1bef0` |
| `this+0x30` | **`cReflectionDepthMap` `0x1451f6c18`** (`LEA` at `0x141d1befe`) | `0x141d1bfb0` |
| `this+0x38` | `cPerlinNoiseTex` `0x1451f6c80` | … |
| `this+0x40` | `cWaveHeightsFFT` `0x1451f6c90` | … |
| `this+0x48` | `cFFTLargeWavesStaging` `0x1451f6c58` | … |

The ocean pixel/vertex pass (`0x141c396f0` is a thunk: `JMP 0x141d1a460`) then binds them, and the
values come from the reflection target group the water renderer created at **`[waterRenderer+0xc8]`**:

```
0x141d1a4d7  MOV RBP,qword ptr [R8 + 0xc8]        ; R8 = [0x1462bc748] (render globals) → reflection group
0x141d1a61f  MOV RCX,qword ptr [RBX + 0x28]       ; handle = cReflectionColorMap
0x141d1a62b  MOV RDX,qword ptr [RBP + 0x8]        ; group member 0 = colour texture
0x141d1a63b  XOR R8D,R8D                          ; descriptor slot 0
0x141d1a643  CALL qword ptr [RAX + 0x10]          ; bind
0x141d1a646  MOV RCX,qword ptr [RBX + 0x30]       ; handle = cReflectionDepthMap
0x141d1a652  MOV RDX,qword ptr [RBP + 0x48]       ; group member 1 = depth texture
0x141d1a662  MOV R8B,0x1                          ; descriptor slot 1
0x141d1a66a  CALL qword ptr [RAX + 0x10]          ; bind
             (then 0x141d1a66d → +0x18 cWaterFlowMap, 0x141d1a68a → +0x20 cUnderwaterHeightMap,
              0x141d1a6a7 → +0x38 cPerlinNoiseTex)
```

`+0xc8` is exactly the offset where `FUN_141ec3b70` stored the pair object
(`*(longlong**)(param_1+0xc8) = texture` in the decompile of `0x141ec3b70`), so **the same object
that owns the reflection map is the one the water samples** — exe-side confirmation of the name→
resource mapping that the capture shows as 774/775.

The pass then records the surface itself through `0x141d1aa10` (the ocean water draw, 23 KB, which
builds the per-draw `cbWater` values), twice — once per water state:

```
tail of 0x141d1a460 (decompiled):
   FUN_141d1aa10(param_1, plVar1, lVar5, 0);
   FUN_141d1aa10(param_1, plVar1, lVar5, 1);
```

which is why 161 draws of `water_ocean.fx` come out of one pass.

The shipped declarations agree (`constants_water.fxh:76-77`):

```
shared Texture2D        cReflectionColorMap;   // Reflection color buffer
shared Texture2D<float> cReflectionDepthMap;   // Reflection depth buffer
```

i.e. colour is a 4-channel RGBA texture and depth is read as a single float channel `SAMPLEDEPTH`.

### 2.2 Formats and sizes (capture, CONFIRMED)

| SRV name | texture | format | size | mips | view |
|---|---|---|---|---|---|
| `cReflectionColorMap` | `ResourceId::774` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | 2D SRV (view format not reported by the extractor — §6) |
| `cReflectionDepthMap` | `ResourceId::775` | `D32S8_TYPELESS` (read as `Texture2D<float>`, i.e. a `D32_FLOAT` view) | 3840×2160 | 1 | 2D depth SRV (view format UNKNOWN) |
| `cTexture0` (blur input) | `ResourceId::774` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | — |
| blur output | `ResourceId::776` | `R16G16B16A16_FLOAT` | 3840×2160 | 3 | RTV, no depth |

161 water draws (events 18847–19169) bind 774 + 775 and render into `616`/`617` (main colour +
depth). All 161 bind **774**; none binds 776.

### 2.3 Where `cMipMapLevel` comes from

`water_reflection.fx:9-12` declares it as a **root constant**, not a descriptor:

```
root_constant12 cbuffer cbWaterReflection
{
    float cMipMapLevel;
}
```

That is why the string `cbWaterReflection` (`0x145200bb0`) has **zero** references in the exe: the
engine never looks it up by name, it writes root 32-bit constant **slot 12** as one float. The
capture confirms a dedicated buffer rather than a ring slice: `cbWaterReflection` =
`ResourceId::1551`, offset **0** in both blur draws (compare `cbPerFrame` at offset `219283456`
inside a ~209 MB ring buffer).

Measured: `cMipMapLevel = 0.0` on the first blur draw in every capture that has the pass
(`100367` ev 16669, `125265` ev 17395, `m01_frame18345` ev 9453). The *second* draw reuses the same
buffer+offset, and the extractor dumps each block once, so its value is not recoverable from
`blocks.jsonl`; `WATER-REFLECTION-PLAN.md` records 1 for it. The loop bound (`0..2` vs `0..1`) is
**UNKNOWN** (§6) — this frame issues **two** draws for a 3-mip target.

---

## 3. `water_reflection.fx` itself

Shipped file: `reference\shaders\1800\data\shaders\fx\water_reflection.fx` (CONFIRMED, data).
Loaded by the exe at `0x141ec4d9e  LEA RDX,[0x14520dfc0]` (UTF-16 `data\shaders\fx\water_reflection.fx`)
into the technique set at `waterRenderer+0x80` (`FindTechniqueSetByName`, `0x141ec4c30`).

### 3.1 The technique (dispatch)

```
water_reflection.fx:98-118
renderstateblock sbWaterReflection { ZEnable = FALSE; }
technique tWaterReflection
{
    RenderTarget = RTT_WATER_REFLECTION;      // = RT_REFLECTION_MAP_TEMP, 776
    Topology     = TriList;
    VertexLayout = PostEffectVertex;
    pass p0 { SetStateBlock(sbWaterReflection); SetVertexShader(vsWaterReflection()); SetPixelShader(psWaterReflection()); }
}
water_reflection.fx:36-40   vsWaterReflection: output.Position = float4(input.Position, 1.0)  // full-screen, no transform
```

Dispatch, measured: `DrawInstanced`, **6 indices**, 1 instance, no depth, target `776`,
VS `ResourceId::1552` / PS `ResourceId::1553`, two draws (16669, 16681) — i.e. a full-screen
triangle-list quad (6 vertices, `PostEffectVertex`), twice, once per mip level.

**The dispatch site in the exe is UNKNOWN** (§6). The water-renderer cluster around it was
decompiled and is *not* it: `0x141d1b850` / `0x141d1ba30` / `0x141d1ce40` are the **water-effects
(`water_effects.fx`) pass** — they bind the *second* handle set that `0x141d1bc80` resolves for the
same object (`cParticlesMap0/1/2` `0x1451f6cf0/…d48/…d58`, `cStencilBuffer` `…d28`,
`cDepthBuffer` `…d38`, `cDepthBufferCopy` `…d78`, `cDiffuseMap0` `…d90`, `cbWaterEffects` `…d68`),
are gated by the water-particle flag `[0x1462bc5e8+0xf4]` (`0x141d1ba30`), set
`96/96/9216/0.0104167` (= 1/96) at `this+0x1d0…0x1dc`, and draw techniques 1,2,3 of the water-effects
technique set (`0x141d1ce40` → `BeginTerrainTechnique([0x1462bc658]+0x38, 1|2|3)`). That matches
INVENTORY pass 52 (`water_effects.fx`, `RT534–536`), not the reflection blur.

### 3.2 The 10 taps (verbatim, `water_reflection.fx:50-69`)

```
texelSize  = 1/texSize
texCoords  = input.TexCoord + float2(0, texelSize.y * 2.0)      // global +2 texel upward shift
offsets[0] = ( 1,  0)·texel      offsets[5] = (0,  -4)·texel
offsets[1] = ( 0,  1)·texel      offsets[6] = (0,  -7)·texel
offsets[2] = ( 1,  1)·texel      offsets[7] = (0, -10)·texel
offsets[3] = ( 0, -1)·texel      offsets[8] = ( 3,  0)·texel
offsets[4] = ( 0, -2)·texel      offsets[9] = (-3,  0)·texel
```

Sampling is `SAMPLETEXTURE2D_LOD(cTexture0, cPointClampSampler, RENDERTARGETCOORDS2D(texCoords +
offsets[i], false), cMipMapLevel)` — **point** clamp, LOD = `cMipMapLevel`, coordinate crop off.

### 3.3 The alpha rule (`water_reflection.fx:71-92`)

```
output.Color = 0;
colorSampleCount = 0;
for i in 0..9:
    s = sample at tap i
    useSample = step(0.001, s.a)          // 1.0 when alpha >= 0.001
    output.Color.rgb += s.rgb * useSample
    colorSampleCount += useSample
    output.Color.a   += s.a               // alpha accumulates over ALL taps
output.Color.rgb /= (colorSampleCount + 0.0001)
output.Color.a   /= 10.0
```

So: **RGB = mean of the taps whose alpha is ≥ 0.001** (empty taps excluded from the divisor),
**A = plain mean over all 10**. The comment at `:79` states the intent ("only use sample colors
where alpha channel is present").

**No hidden constant.** Checked in the exe:

* `0.001f` occurs 8 times as a float (`0x141fb5ba0`, `0x144eeb5d0`, `0x144f14260/64/68/6c`,
  `0x14550d460`, `0x145e5d350`).
* A scan of every RIP-relative float-load encoding (`F3 0F 10`, `F2 0F 10`, `0F 28`, `66 0F 6F`,
  `C5 FA 10`, `C5 F8 28` with `mod=00 rm=101`) over all executable sections resolves readers for
  only one of them, `0x14550d460`, at **42 sites** — none of them inside the reflection/water
  functions examined (`0x141d1a460`, `0x141d1a1b0`, `0x141d1aa10`, `0x141d1b850`, `0x141ec3b70`,
  `0x141ec4c30`, `0x141c39500`, `0x141de4c10`).
* `water_reflection.fx` uses no other constant buffer than `cbWaterReflection` (one float).

The `0.001`, the 10 taps, the 2-texel shift, the `+0.0001` epsilon and the `/10` are therefore
shader-side only, and must be ported verbatim from the file, not re-derived.

---

## 4. Cross-reference: exe ↔ data ↔ capture

| fact | exe | shipped data | capture | agree? |
|---|---|---|---|---|
| planar map is a separate scene run | pass 8, 5 stages (`0x141c38cc9…`) | `RenderTarget = RTT_REFLECTION` in 8 effects | 109 draws, 16115–16656 | **yes** |
| run order | terrain stage first (stage 1 → callbacks) | — | 16115 = first draw, terrain | yes |
| mirror camera | not located (§6) | `cMtxViewProjUnmirrored`, `water_ocean.fx:202` | eye/lookAt Y negated, `cbTerrainRenderParams` identical | **yes** |
| clip at water plane | not located | — | `cMtxProj` has a Y term; differs from main | consistent, code UNKNOWN |
| colour target | `RT_REFLECTION_MAP_COLOR` `0x14520de18` | `RTT_REFLECTION` | 774 = `R16G16B16A16_FLOAT` 3840×2160, 3 mips | **yes** |
| mip count 3 | `0x141ec3d44 MOV [RSP+0x50],3`, `0x141ec3d73` | — | `mips: 3` on 774 and 776 | **yes** |
| depth target | `RT_REFLECTION_MAP_DEPTH` | — | 775 = `D32S8_TYPELESS` 3840×2160 | yes |
| blur output | `RT_REFLECTION_MAP_TEMP` `0x14520de48` | `RTT_WATER_REFLECTION` | 776, same format/size/mips | **yes** |
| blur input | group member 0 (`[+0xc8]+8`) | `Texture2D cTexture0` | `cTexture0` = 774 | **yes** |
| water samples colour | `[+0xc8]+8` → slot 0 of `cReflectionColorMap` | `constants_water.fxh:76` | 161 draws bind 774 | **yes** |
| water samples depth | `[+0xc8]+0x48` → slot 1 | `constants_water.fxh:77` | binds 775 | **yes** |
| `cScreenReflectEnabled` | `0x141e68100` (`[0x1462bc798]+0x70]+0x8`) | — | 1.0 | yes |
| `cScreenReflectResFactor` | `0x141e6810f` (`…+0xc`) | — | 0.5, but **planar map is 1.0×** | yes (and it re-scopes the field) |
| `cMipMapLevel` | root constant 12, one float | `water_reflection.fx:9-12` | 0.0 on the first of 2 draws | consistent |

### Where this disagrees with the existing plan (`docs/anno1800/water/WATER-REFLECTION-PLAN.md`)

1. **"`cScreenReflectResFactor` 0.5 → half-resolution reflection map"** (plan §1 table). Wrong for
   the planar map: 774/776 are 3840×2160 = the full back buffer; the 0.5-sized targets are the SSR
   chain (418/419/421 = 1920×1080). The plan's §2 step 1 still says "R16G16B16A16_FLOAT at
   `0.5 x` the client size" — that would halve the reflection detail for no reason.
2. **"run 7 is the soften pass … the water samples the softened map"** — the water samples
   **774**, the *raw* map. The blur writes **776** and no draw in this frame samples 776. Whether
   a copy `776 → 774` (or a target swap) happens between event 16681 and 18847 is not visible in
   the extracted draw list (copies are not draws) — **UNKNOWN**, and it matters, because
   `water_ocean.fx:411` samples at LOD `roughness ∈ [1.0, 2.25]`, which needs valid mip 1 and 2.
3. **"two draws … `cMipMapLevel` 0 and 1"** — only the `0` is in the extracted block dump; the
   second draw's value needs a per-event read.
4. Plan §2 step 2 ("draw the opaque content with world Y negated and the culling state flipped") —
   **falsified**: the geometry is not mirrored. Port the *camera* mirror instead, plus the oblique
   near plane, and keep the CW/CCW double-sided state blocks.

---

## 5. How to port it

Order matters: each step is separately checkable, and steps 1–2 are the ones the current viewer
gets wrong.

**1. Targets** (sizes from `cbPerFrame.cBackBufferSize`, *not* from `cScreenReflectResFactor`):

| target | format | size | mips | use |
|---|---|---|---|---|
| reflection colour | `R16G16B16A16_FLOAT` | back buffer | 3 | raw scene, mip 0 written by the run |
| reflection depth | `D32_FLOAT` (engine: `D32S8_TYPELESS`) | back buffer | 1 | read as `Texture2D<float>` |
| reflection temp | `R16G16B16A16_FLOAT` | back buffer | 3 | blur output, mip per draw |

**2. Mirror camera** (this is the whole trick):

```
eye    = main.eye;    eye.y    = -eye.y          // plane y = 0, exact negation
lookAt = main.lookAt; lookAt.y = -lookAt.y
up     = (0, -1, 0)                              // reproduces the captured basis and the row-1 negation
view   = LookAt(eye, lookAt, up)                 // recomputed, not copied-and-negated
proj   = main.proj with the near plane = the world plane y = 0 (oblique/near-plane clip)
cbCamera = { view, proj, viewProj = view*proj, viewProjTex, cMtxViewProjUnmirrored = main }
```

Draw the *main* per-object matrices (no `-1` scale anywhere). Use the CW/CCW double-sided pair
(`terrain.fxh:2296-2297`) so back-facing geometry is present in the map.

**3. Pass order.** The per-pass entry vector is filled in *registration* order, so the run order is
the order `0x141c38cc9…0x141c38d69` registers them — model, prop, terrain, cloth, particle:

```
model (stage 0) → prop (stage 2) → terrain (stage 1) → cloth (stage 5) → particle (stage 10)
```

(`AGENTS.md` / the capture inventory lists the same sequence. The *numbers* are content selectors,
not sort keys — the shadow passes use the same numbers.)

Terrain alone covers the captured frame: two submissions, scene groups 3 and 4, techniques
`TerrainReflectionSimple` then `TerrainReflectionDetailed`, both `RenderTarget[0..1] = RTT_REFLECTION`.

**4. Soften** (`psWaterReflection` verbatim → one full-screen 6-vertex draw per mip):

```
input  : reflection colour (raw)
output : reflection temp, one RTV per mip
state  : ZEnable = FALSE, point clamp, no depth
const  : root 32-bit constant slot 12 = float(mip)
ps     : the 10 taps of §3.2 and the alpha rule of §3.3, unchanged
```

**5. Water surface** (bind the two maps, then use the shipped maths):

```
sample colour : LOD = roughness = 1.0 + roughnessNoise*1.25          (water_ocean.fx:352,411)
sample depth  : SAMPLEDEPTH at (reflectionCoord - offset)            (water_ocean.fx:407-409)
lookup        : positionReflectTS = (x, -max(0,y), z) · MtxViewProjTex, then .xy / .z   (:202, :404)
blend         : reflectionMapAlpha = min(0.9, a·|n.y|^(1+roughness·32)) · (reflectHorizonFactor·0.4+0.6)
                reflectionColor    = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)   (:415-427)
```

**6. Print** (as `RenderOmission`/`Log.Info`, never as a silent default): the target size and its
source (`cBackBufferSize`), the mip count, the per-draw `cMipMapLevel`, and the mirror-plane height
(`0`, engine constant — not data).

**Do not**: substitute SSR/cubemap; mirror the geometry; size the map by
`cScreenReflectResFactor`; sample the raw map where the engine samples a blurred one without
saying so.

---

## 6. UNKNOWNs, and what was scanned

1. **The exe code that builds the mirrored camera / oblique projection.**
   Scanned: `strings` for `*Reflect*` class/method names (only the 5 pass names + shader-resource
   names); byte search for `diag(1,-1,1,1)` and `diag(1,-1,1)` (0 hits) and for `(1,0,-1,0)` (2
   pool hits); `.pdata`-mapped refs to `0x1462bc718` (59 sites, owners listed — none is a camera
   setup) and to `0x1462d7748` (277 sites, the render-engine global); `BindFrameConstantBuffers`
   `0x141e68960` (resolves handles only), `BindCameraConstantBuffer` `0x141dac1e0` (handle lookup
   only — it compares an inline 8-byte literal `cbCamera` built on the stack); `ExecutePassList`
   `0x141c42170` (no direct callers: it is reached through a vtable slot at `0x1451f18d0`,
   `0x1451f3fc8`, `0x1451f5648`); `CRenderEngine::BeginFrame` (`0x141c40ce0`, 16 KB of vtable
   dispatches). The camera *state* used for the frame constants is
   `[[0x1462d7748]+0x348]+0x40`, read in `BindFrameConstantBuffers` (`0x141e68960`, the
   `BindCameraConstantBuffer(lVar4, …)` call at `0x141e68b9d`); that pointer is the next thing to
   trace.
2. **Where the `0..2` mip loop for the blur lives**, and the second draw's `cMipMapLevel`. The
   executor of the `waterRenderer+0x80` technique set was not found: `0x141d1a170`, `0x141d1a1b0`
   (compute, technique 11 of the main view), `0x141d1aa10` (the ocean water draw),
   `0x141d1b850`/`0x141d1ba30`/`0x141d1ce40` (water effects, §3.1), `0x141d1cbe0`, `0x141d1cff0`
   were each decompiled and none reads `+0x80`.
3. **SRV *view* formats/mip counts** for `cReflectionColorMap`/`cReflectionDepthMap`. The extractor
   records the *resource* (`resources.json`), not the descriptor view; `rd_dump_draw.py`
   (`RD_EVENT=18847`) would give it and needs a RenderDoc replay of the 2.4 GB capture.
4. **Whether `776 → 774` is copied** (or the targets swapped) between event 16681 and 18847.
   `draws.jsonl` has no copies; an action-list scan (`CopyResource`/`CopyTextureRegion`) is needed.
5. **Which code multiplies `cScreenReflectResFactor` into the SSR target sizes.** The factor's
   read site in `PackPerFrameConstants` is proven; the SSR creation path
   (`SSR_MainColor` … names referenced from `0x141e4b9e0`, which ends in
   `RegisterTextureGroup(…, 0, 10)` per the decompile) was decompiled but its descriptor field
   semantics (`[+0x178]`/`[+0x194]`/`[+0x198]`, literal `1.0` for the 0.5-sized target) did not
   decode.
6. **The descriptor format enums** `8`, `0x1b`, `2` in `FUN_141ec3b70`. The DXGI formats in §2.2
   are measured, not derived from those numbers.

Not UNKNOWN, but worth repeating: this project copy has **no analysis** (0 instructions), so every
caller/callee above comes from a PE byte scan or a `.pdata` lookup. `role` was not used as evidence
anywhere in this document.
