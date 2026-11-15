# Planar water reflection — the exact math and state to port

Game: **Anno 1800** (`Anno1800.exe`, image base `0x140000000`, sha256 `c323fd6b…da1e7`).
Date: 2026-11-13. Scope: **one document, no `src/` change, no build, no gate**.
Companion to `WATER-REFLECTION-PLAN.md` (what to build) and `ENGINE-REFLECTION.md` (what the
targets/passes/taps are). This file supplies the **numbers, the code and the state** that the port
was still guessing at.

Projects used: `ghproj_anim` for the first pass and `ghproj_water_refl` (private, symbol-annotated)
for the disassembly; both are 1-byte-stub projects, so every code statement below is either an
instruction read by `disasm`/`verify` or a `decompile` quote, and every call edge is a PE byte scan
or a `.pdata` boundary. `info` was run first (`functions 213160`, `symbols 214522`, image base
`0x140000000`).

Evidence tags, as `AGENTS.md` requires:

| tag | meaning |
|---|---|
| **CONFIRMED-2** | two independent methods agree (exe instructions **and** capture numbers, or exe **and** shipped shader) |
| **CONFIRMED** | one method, instruction-level (address + the instruction) or data-level (file:line) |
| **INFERRED** | reasoning from confirmed facts, not contradicted, no second method yet |
| **UNKNOWN** | not established; the scan that was tried is listed in §7 |

Capture facts are read from `C:\Users\vadim\Desktop\anno-editor-trunk\work\captures\`:
`anno1800_frame100367` (events 16115 reflection / 16710 main), `anno1800_frame125265` (17161/24225),
`m01_frame18345` (8986/12794). All matrices below are the **flat 16 floats as the extractor prints
them**, which is the layout the engine multiplies with (row-vector, `clip = p · M`, translation in
row 3) — verified numerically, §1.3.

---

## 0. Answers in one table

| question | answer |
|---|---|
| **Who builds the reflection camera?** | The engine's camera object (`vtable 0x1451f1958`) has a **mirror flag** (`+0x6d8` bit 0) and a **mirror plane** (`+0x6dc` = `nx,ny,nz,d`). `FUN_141c79ff0` (= its `Update`) builds the view at `+0x150` and, when the flag is set, rewrites it as a **Householder reflection about that plane** (`0x141c7a1b3` `TEST [RSI+0x6d8],0x1` → `0x141c7a33a` `MULSS XMM0,[0x14550da48]` with `2.0`). The constants packer `FUN_141e4ddd0` then mirrors `cCamPosition`/`cCamLookAt` component-wise. |
| **Which fields are negated?** | **Every row of the view whose plane component is non-zero** — for a plane `y = h` only **row 1** is negated (and row 3 gains `2h·row1`). The eye and look-at are negated per component. **The up vector is *not* kept `(0,1,0)`**: the plane normal is the camera-space up axis, so the mirrored camera's up is `(up.x, −up.y, up.z)` (det = **−1**). The projection is *not* negated; its **z column is replaced** (§2). |
| The mirror plane | **`y = 0.02`**, not `y = 0`. Fitted 3/3 frames: `h = 0.02000119 / 0.01999980 / 0.01999471` (float32 noise). `cCamPosition.y` is the *exact* negation (`−42.6019974`), the view's eye is the reflection about `0.02` (`cMtxViewInv[3].y = −42.5619812`, i.e. `+0.04`) — the engine contradicts itself by `2h`. |
| The oblique projection | the camera-space water plane becomes the projection's **z column** (`M[2],M[6],M[10],M[14]`), scale 1, depth bias 1 → `ndc.z = (n·p_cam)/z_cam`; 0 exactly at `y = 0.02`, `+0.2085` at infinity, `< 0` below the plane (so the near plane *is* the clip). |
| Culling / winding | the shipped terrain reflection techniques set **both** `sbTerrainReflectionCW` (slot 0) and `sbTerrainReflectionCCW` (slot 1) — and **swapped** relative to every other terrain technique (`sbTerrain` slot 0 / `sbTerrainCW` slot 1 at `:2116-2117`). A port must swap its cull side for the reflection run (or draw double-sided). |
| What the run draws, and order | 5 stage callbacks registered for **pass 8** in address order: **model → prop → terrain → cloth → particle** (`0x141c38cc9…0x141c38d69`). Terrain = scene groups 3 then 4 with techniques **7 then 8** (`0x141c39506/0x141c3950e/0x141c39512`, `0x141c39517/0x141c3951f/0x141c39528`). On the captured frame only terrain draws (all other stages were empty). |
| Water side | `water_ocean.fx:202` writes `.xyw` (so `PositionReflectTS.z` **is** `clip.w`), `:404` divides by it, `:406-411` offsets and samples colour at LOD `roughness`, `:414-427` builds the alpha and lerps over `reflectionSky`. Formula in §5. |

---

## 1. The mirrored camera construction

### 1.1 The camera object

`FUN_141c78f00` is the constructor (it writes a vtable and defaults):

```
0x141c78f21  LEA RAX,[0x1451f1958]               ; the camera class vtable
0x141c78f28  MOV qword ptr [RCX],RAX             ; *this = vtable
```
(and the decompiled form `*param_1 = &UNK_1451f1958;`). It sets, among others, `+0x134 = 0x3f490fdb`
(0.7853981 = π/4, fov), `+0x138 = 0x3f000000` (0.5, near), `+0x13c = 0x447a0000` (1000.0, far),
`+0x140 = 0x3faaaaab` (1.3333334, aspect), and — the two fields that matter here:

```
+0x6d8  byte  flags          ctored as  & 0xf8        (bit0 = mirror, bit1 = needs-update, bit2 = …)
+0x6dc  vec4  mirror plane   (0, 1, 0, 0)             (= world +Y plane at height 0 by default)
```
(decompiled `0x141c78f00`: `*(undefined4 *)(param_1+0x6dc) = 0; *(param_1+0xdc)=0x3f800000;`
`*(param_1+0x6e4)=0; *(param_1+0xdd)=0;` — i.e. `+0x6dc..+0x6e8 = (0, 1.0, 0, 0)`.)

`FUN_141c79520` is the position/look-at setter: it copies three `vec3`s into `+0x08 / +0x14 / +0x20`,
normalises the `vec3` at `+0x30`, then `*(byte *)(param_1 + 0x6d8) |= 6` (decompile line 174).

### 1.2 `Update` (`FUN_141c79ff0`) — the mirror itself

```
0x141c7a003  TEST byte ptr [RCX + 0x6d8],0x2       ; "dirty" → do the work
0x141c7a132  MOVSS XMM0,[RSI + 0x2c]               ; the 4th camera-space component
0x141c7a137  LEA RDX,[RSI + 0x8]                   ; position
0x141c7a13b  LEA R9,[RDX + 0x18]                   ; ... third vec3 (up/orientation)
0x141c7a145  LEA R8,[RDX + 0xc]                    ; ... second vec3 (look-at)
0x141c7a14e  CALL 0x141fb18e0                      ; build VIEW  -> [RSP+0x54]
0x141c7a16b  MOVUPS [RDI],XMM0                     ; RDI = RSI+0x150  → camera's view matrix
0x141c7a173  LEA R15,[RSI + 0x390]                 ; 2nd projection output
0x141c7a186  MOV [RSP+0x20],R15                    ; = param_5 of the projection builder
0x141c7a1ae  CALL 0x141c6d430                      ; build PROJECTION (§2)
0x141c7a1b3  TEST byte ptr [RSI + 0x6d8],0x1       ; <-- MIRRORED?
0x141c7a1ba  LEA RBX,[RSI + 0x210]                 ; destination = the camera's projection slot
0x141c7a1c5  MOVUPS [RBX],XMM0 (×4, 0x40 bytes)     ; RBX ← the finite-far projection (return of the call)
0x141c7a20e  JZ  0x141c7a87e                       ; not mirrored → done
0x141c7a21f  LEA R14,[RSI + 0x6dc]                 ; <-- the mirror plane vec4
0x141c7a24e..0x141c7a2a5  nx²+ny²+nz² → sqrt → 1/len  (normalise)
0x141c7a2b6  MULSS XMM5,dword ptr [R14 + 0xc]       ; × plane.d  (the plane's 4th component)
0x141c7a33a  MULSS XMM0,dword ptr [0x14550da48]     ; × 2.0f   (const 0x14550da48 = 0x40000000)
0x141c7a33b..                                         1 − 2·n·nᵀ terms, applied to the view rows
```
and the decompiled form of the same block (`FUN_141c79ff0`):

```c
if ((*(byte *)(param_1 + 0x6d8) & 1) != 0) {          /* mirrored */
    pfVar4 = (float *)(param_1 + 0x6dc);              /* the plane */
    <copy projection 0x210 -> 0x290>                  /* what ViewProj is built from */
    len = sqrt(nx*nx + ny*ny + nz*nz);  k = 1/len;    /* +0x6e8 scale folded in */
    m00 = 1 - 2*nx*nx;  m01 = -2*nx*ny; ...           /* Householder  M = I - 2·n·nᵀ */
    <view at 0x150 := view · M>                       /* + plane.d in the last row */
}
```
So the reflection is **`view ← view · M` with `M = I − 2 n nᵀ` about the camera-space plane
`n·p = d`**, i.e. it is a *matrix product*, and it is applied to the **view only** — the geometry,
the world matrices and `cbTerrainRenderParams` are untouched (which is exactly what the capture
showed and what `ENGINE-REFLECTION.md` §1.3 called "mirror camera").

### 1.3 What that evaluates to, in captured numbers — **CONFIRMED-2**

For the plane `y = h` in world space, in the engine's row-vector layout, the product is

```
R(h) = [ 1  0  0  0 ]
       [ 0 -1  0  0 ]
       [ 0  0  1  0 ]
       [ 0 2h  0  1 ]            V_reflection = R(h) · V_main
```

Measured (frame 100367, main = event 16710, reflection = event 16115):

```
V_main  row1 = ( 0,  0.9780294, -0.2084669, 0)     row3 = (-1709.434082, -511.5641479, -2195.6611328, 1)
V_refl  row1 = ( 0, -0.9780294,  0.2084669, 0)     row3 = (-1709.434082, -511.5250244, -2195.6694336, 1)
R(0.02)·V_main vs V_refl :   max |diff| = 3.8e-05     (= float32 print noise on row 3; rows 0-2 exact)
```
and the height fits independently on two more frames:

| frame | `Δ row3.y` | `h = Δ/(2·V[1][1])` |
|---|---|---|
| 100367 | +0.0391235 | **0.02000119** |
| 125265 | +0.0399017 | **0.01999980** |
| m01_18345 | +0.0386963 | **0.01999471** |

**`h = 0.02f`.** (The 3rd component of `Δ row3` also matches `2h·V[1][2]` to one float32 ulp, so the
whole row-3 change is `2h·row1`, not a separate eye edit.)

**The up vector is mirrored, not kept `(0,1,0)` — and this is measurable.** A look-at recomputed
from the mirrored eye/look-at with `up = (0,1,0)` gives `row1 = (-0.0203, +0.9780, -0.2075)` and
`det = +1`; the capture has `row1 = (0, -0.9780294, +0.2084669)`, `det = -1`. Numerically:

```
look-at(mirror(eye), mirror(lookAt), up=+Y)  vs captured V_refl :  max|diff| = 1.0e3 (row 3), 1.96 (row 1)
look-at(mirror(eye), mirror(lookAt), up=-Y)  vs captured V_refl :  max|diff| = 3.4e3
R(0.02)·V_main                               vs captured V_refl :  max|diff| = 3.8e-5
```
(the `up = -1` variant is *close* — because flipping the plane's normal is the same as flipping the
eye — but its translation and the `x` column do not match; the product is the only exact form).

Sanity check on the engine's own layout, so the port multiplies in the same order:
`V_main · P_main` reproduces the captured `cMtxViewProj` exactly (`max diff 4e-7`) with `P_main` as
captured, and `V_refl · P_oblique` reproduces the reflection's `cMtxViewProj` (`max diff 7.3e-05`).

### 1.4 The per-component part, and two engine bugs

`FUN_141e4ddd0` is the `cbCamera` packer (`dst = param_2`, `camera = param_1`). It builds the three
`vec4`s `(xyz, 1)` for position / look-at / direction and then:

```c
/* FUN_141e4ddd0, decompiled, the only two sign flips in the whole function */
if ((*(byte *)(param_1 + 0x6d8) & 1) != 0) {
    uStack_884 = (uint)uStack_918._4_4_ ^ 0x80000000;   /* cCamPosition.y := -eye.y   */
    uStack_874 = (uint)fStack_908      ^ 0x80000000;    /* cCamLookAt.y   := -lookAt.y */
    uStack_864 = (uint)uStack_918._4_4_;                /* cCamDirection.y := eye.y   <-- */
}
```
where `uStack_918 = *(param_1+8)` (position x,y), `uStack_910 = *(param_1+0x10)` (z,w),
`fStack_908 = *(param_1+0x18)` (look-at y).

Two consequences, both visible in the capture:

1. **`cCamDirection.y` is garbage in the reflection pass**: it is set to `+eye.y`, and the capture
   reads `cCamDirection = (0.095324, 42.6019974, 0.9733729, 1)` against the main pass's
   `(0.095324, -0.2084669, 0.9733729, 1)`. `42.6019974 = |cCamPosition.y|`. **A port must not use
   `cCamDirection` inside the reflection run.** (Water is not drawn there, so the engine never
   notices.)
2. **`cCamPosition` and the view disagree by `2h`.** `cCamPosition.y = −42.6019974` is the *exact*
   negation, while `cMtxViewInv`'s translation is `−42.5619812 = −42.6019974 + 0.04`. Same for the
   look-at. So the engine's `cCamPosition` is not on the mirrored camera it renders with. Anything
   that computes a view vector from `cCamPosition` in the reflection pass is wrong by `0.04`
   (harmless only because water/particles are not in the map).

### 1.5 Port recipe for step 1 (no guessing)

```csharp
// main camera, engine layout (row-vector, clip = p·V; verified against event 16710)
V = new float4x4(
    right.x, up.x, fwd.x, 0,
    right.y, up.y, fwd.y, 0,
    right.z, up.z, fwd.z, 0,
    -dot(right, eye), -dot(up, eye), -dot(fwd, eye), 1);
//   right = normalize(cross((0,1,0), fwd)); up = cross(fwd, right); fwd = normalize(lookAt - eye)

const float MirrorHeight = 0.02f;                 // engine constant, see §7; print it
V_mirror = V * M_mirror;                          // M_mirror below, NOT a re-built look-at
// M_mirror = { 1,0,0,0,  0,-1,0,0,  0,0,1,0,  0,2*MirrorHeight,0,1 }
```
`cMtxViewUnmirrored` = `V`, `cMtxViewProjUnmirrored` = `V · P_oblique` (measured: `max diff 0.2`
against `V_main · P_oblique`, i.e. the same product with the eye's `+0.04`), `cMtxViewProjTex` for the
water side is the **main** camera's (the water draws use the main `cbCamera`), so nothing extra is
needed there.

---

## 2. The oblique near plane at the water plane

### 2.1 The base projection builder — `FUN_141c6d430` — **CONFIRMED**

Signature: `FUN_141c6d430(out, projParams, width, height, outSecond, outAspect)`; called from
`Update` at `0x141c7a1ae` with `out = [RSP+0x54]`, `projParams = camera+0x130`, `width/height = the
viewport ints`, `outSecond = camera+0x390` (`0x141c7a173 LEA R15,[RSI+0x390]`,
`0x141c7a186 MOV [RSP+0x20],R15`), `outAspect = camera+0x140`.

The **non-orthographic** path (`param_2[0] & 4 == 0`) writes a zero template and then:

```
fVar14 = cos(fov*0.5) / sin(fov*0.5)              ; = cot(fov/2)          (0x141c6d430 decomp l.53-68)
out[0]  = fVar14 / aspect                          ; 3.6132631/1.7777778 = 2.0324605
out[5]  = fVar14                                   ; 3.6132631
out[10] = (b - a)*far/(far-near) + a               ; a = param_2[6] = 0, b = param_2[7] = 1.0
out[11] = 1.0
out[14] = -(far/(far-near))*near*(b-a)
outSecond[10] = (b - a) + a                        ; = 1.0     <-- what the cbuffer gets
outSecond[14] = -near*(b-a)                        ; = -0.5
outSecond[11] = 1.0 ; outSecond[15] = 0
```
Everything else comes from the static zero block `0x1462da274…0x1462da2ac` (`0.0` × 15, `1.0` at
`0x1462da2ac`), i.e. `out[1..4] = out[6..9] = out[12..13] = out[15] = 0`.

The captured `cMtxProj` of the main pass is exactly `outSecond` — `(2.0324605, 0,0,0, 0, 3.6132631,
0,0, 0,0, **1, 1**, 0,0, **-0.5**, 0)` — so the **infinite-far** variant is the one that reaches the
cbuffer, and `ndc.z = 1 − near/z`. (This is why `cProjDesc.y = 750` never shows up in depth.)

### 2.2 What the reflection projection additionally does — the four entries

Captured `cMtxProj` for the reflection (all three frames), read as the eight row vectors
(`clip = p · P`, so **column 2 is the `clip.z` coefficient vector**):

| frame | `P[0][2]` | `P[1][2]` | `P[2][2]` | `P[3][2]` | `P[2][3]` | `P[3][3]` |
|---|---|---|---|---|---|---|
| 100367 | 0 | **−0.9783581** | **+0.2084579** | **−42.5861282** | 1.0 | 0 |
| 125265 | 0 | **−0.9973203** | **−0.0699005** | **−28.3389359** | 1.0 | 0 |
| m01_18345 | 0 | **−0.9676709** | **+0.2522469** | **−30.252346** | 1.0 | 0 |

`P[0][0]`, `P[1][1]` are unchanged (`2.0324605`, `3.6132631`), and `P[2][3] = 1`, `P[3][3] = 0` are
unchanged — i.e. **`clip.w` is still `z_cam`** and the depth row `clip.z` was *replaced*. The four
changed entries are exactly the four Lengyel "third column" slots — in flat index terms
**`{2, 6, 10, 14}`** — which is the signature of the oblique-frustum trick.

**The replacement is the camera-space water plane, scale 1, depth bias 1:**

```
P[2] = 0 ; P[6] = n_cam.y ; P[10] = n_cam.z + 1 - 1 ; P[14] = d_cam
      with   n_cam·p_cam = d_cam   ≡   y_world = 0.02
```
Verification (frame 100367): transform `y_world = 0.02` through the *mirrored* view
(`V_refl⁻¹`, whose row 1 is `(0, −0.9780294, 0.2084669, −42.5619812)`) and scale by 1:

```
exact plane (scale 1)   : (0, -0.9780294, +0.2084669, -42.5819812)
captured P column       : (0, -0.9783581, +0.2084579, -42.5861282)
relative deviation      : 3.4e-4 (y), 9.1e-6 (z), 9.7e-5 (w)      <-- one component is 3e-4 off
```
So the *form* is confirmed (a plane replaces the depth row, bias = 1 so that the near plane lands on
it) and the plane *is* `y = 0.02`, but the engine's plane vector carries a `3.4e-4` error on one
component — it is computed by a second, independent path, not copied from the view row (a copy would
agree to float32). **The port should compute the plane exactly from `(0,1,0,0.02)` and its own view;
that reproduces the engine to ~3e-4 in `clip.z`, which is far below one 16-bit depth step.**

**Semantics, measured** (`clip.z` evaluated at world points through `V_refl`, then `ndc.z = cz/z_cam`):

| point | `ndc.z` |
|---|---|
| `y = 0.02` (any x/z) | `+0.001` / `−0.0001` → **0** |
| `y = 0.50` (on the camera axis) | `+0.0045` |
| `y = 1.00` | `+0.109` |
| `z_cam = 5000` | `+0.200` (asymptote = `P[2][2] = 0.2085`) |
| below the plane (`y = 0`) | **negative** → clipped by the near-plane test |

So the reflection depth buffer is compressed into `ndc.z ∈ [0, 0.21]`, it is **not interchangeable**
with the main depth buffer, and **the oblique projection is the reflection clip** — there is no
separate clip-plane/clip-distance state to port. (The packer *does* also hand the plane to the
cbuffer under its own presence bit — `FUN_141e4ddd0`, decompiled: `puVar32 = param_1+0x6dc; if
((camera+0x6d8 & 1) == 0) puVar32 = NULL; if (puVar32) { copy 4 floats; mask |= 7 } else mask |= 6`
— but no pass in the captured frame needs it. Do not rely on it.)

### 2.3 Port recipe for step 2

```csharp
// P = the camera's infinite-far projection exactly as FUN_141c6d430 builds it (§2.1)
// n_cam,d_cam = world plane (0,1,0,-0.02) in camera space of the MIRRORED view:
//   n_cam = (0,1,0) · V_mirror.rot ;  d_cam = 0.02 - dot(n_cam, eye_mirror)   -- or reuse the row:
//   n_cam = V_mirror.row1.xyz ; d_cam = -(dot(n_cam, eye_mirror) - 0.02)
P_oblique = P;
P_oblique.M02 = 0f;            // n_cam.x        (=0 for a y-plane; keep the general slot)
P_oblique.M12 = n_cam.y;
P_oblique.M22 = n_cam.z;       // + 1 - bias, bias = 1  ->  the raw z, as measured
P_oblique.M32 = d_cam;
// M23 (clip.w coefficient) and M33 stay (1, 0)  -- the measured P[2][3]=1, P[3][3]=0
```
Assert on the port's own capture-equivalent: `ndc.z(y_world = 0.02) ≈ 0` and
`max|P_oblique − captured| < 1e-3` for frame 100367.

---

## 3. Culling and winding — what the rasteriser state must be

### 3.1 The shipped state blocks (`reference\shaders\1800\data\shaders\include\terrain.fxh`)

```
:2026  renderstateblock sbTerrainReflectionCCW { CullMode = CCW; ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
:2034  renderstateblock sbTerrainReflectionCW  { CullMode = CW;  ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE; }
:2296      SetStateBlock(sbTerrainReflectionCW,  0);
:2297      SetStateBlock(sbTerrainReflectionCCW, 1);
                                        (identical pair at :2321-2322 in TerrainReflectionDetailed)
```
`CullMode` is a real keyword of the engine's `.fxo` state-block language: the parser
`FUN_141ce2c30` inserts it into its keyword map (`0x141ce3187  LEA` of the string
`0x1451ecf38 "CullMode"`, alongside `ZEnable`/`ZFunc`/… which it numbers 1, 2, …).

### 3.2 Reading: `cull none` is *not* what happens, but both sides are drawn

Every terrain technique sets **two** state-block slots, and the slot index is per-nugget (the
`Terrain` techniques all do it: `:2116-2117`, `:2153-2154`, `:2178-2179`, `:2206-2207`,
`:2228-2229`, `:2252-2253`, `:2274-2275`, `:2296-2297`, `:2321-2322`). The default block
`sbTerrain` (`:1984`) has **no `CullMode` at all**, the companion `sbTerrainCW` (`:2004`) adds
`CullMode = CW`; so the pair is "authored winding" vs "the other winding", and parts of the terrain
mesh are drawn with each.

What is special in the **reflection** pair is the *order*:

```
main / shadow / normals depth :  slot 0 = <Block>,      slot 1 = <Block>CW        (:2116-2117, :2206-2207, :2252-2253)
reflection                   :  slot 0 = <Block>CW,     slot 1 = <Block>CCW       (:2296-2297, :2321-2322)
```
The reflection techniques are the **only** ones that give slot 0 an explicit `CW` and slot 1 an
explicit `CCW` — the two cull sides are **swapped** with respect to every other terrain pass.

That is exactly what a determinant `−1` view needs: the mirrored view flips the screen-space winding
of every triangle, so a pass that drew face `F` with cull `C` must now draw it with cull `¬C`
(or with the same cull and the opposite `FrontCounterClockwise`).

### 3.3 What the port must do

* Keep the terrain geometry, the index buffers and `cbTerrainRenderParams` **unchanged** (§1.3).
* In the reflection run, **flip the cull side**: with a D3D12 rasteriser state, toggle
  `D3D12_RASTERIZER_DESC.FrontCounterClockwise` (or swap `D3D12_CULL_MODE_BACK` ↔
  `D3D12_CULL_MODE_FRONT`). Do **not** disable culling to "make it look right" — that changes what
  is hidden by cliffs and would show through-holes the engine does not have.
* If the viewer models the nugget state-block index, mirror the engine's swap (slot 0 ↔ slot 1).
* The depth state is the same as the main pass but with `LESS_EQUAL` and writes on (the shipped
  `sbTerrainReflection*` blocks say `ZEnable = TRUE; ZFunc = LESS_EQUAL; ZWriteEnable = TRUE`), and
  the depth range is the oblique one (§2.2).

*Not measured*: the concrete `D3D12_CULL_MODE` values in the captured command list — `draws.jsonl`
does not record the rasteriser state and getting it needs a RenderDoc **replay** of the 2.4 GB
capture (`tools\rdc\rd_dump_draw.py`, replay-only; not run here). The shipped-file evidence above is
enough to state the rule, and the rule is what the port needs.

---

## 4. What the reflection run draws, and in what order

### 4.1 Registration (`rd3d::CRenderEngine::DefineRenderPassIO`, `FUN_141c389b0`) — **CONFIRMED**

`RSI = 0` at `0x141c38cc9` (the shadow loop ends at `0x141c38cc0 SUB ESI,0x1` / `JNZ`), so every
`LEA EDX,[RSI+0x8]` below is **pass index 8**:

```
0x141c38cc9  LEA RAX,[0x1451e3f60]  "Model Reflection"
0x141c38cd0  XOR R8D,R8D                  ; stage 0
0x141c38cd3  LEA R9,[0x141c394e0]         ; callback
0x141c38ce5  CALL 0x141c3d9f0             ; -> registered 1st

0x141c38cea  LEA RAX,[0x1451e3f50]  "Prop Reflection"
0x141c38cf1  MOV R8B,0x2                  ; stage 2
0x141c38cf4  LEA R9,[0x141c394f0]
0x141c38d06  CALL 0x141c3d9f0             ; -> 2nd

0x141c38d0b  LEA RAX,[0x1451e3f90]  "Terrain Reflection"
0x141c38d12  MOV R8B,0x1                  ; stage 1
0x141c38d15  LEA R9,[0x141c39500]         ; = TerrainReflectionPassCallback
0x141c38d27  CALL 0x141c3d9f0             ; -> 3rd

0x141c38d2c  LEA RAX,[0x1451e3f78]  "Cloth Reflection"
0x141c38d33  MOV R8B,0x5                  ; stage 5
0x141c38d36  LEA R9,[0x141c39530]
0x141c38d48  CALL 0x141c3d9f0             ; -> 4th

0x141c38d4d  LEA RAX,[0x1451e3fc0]  "Particle Reflection"
0x141c38d54  MOV R8B,0xa                  ; stage 10
0x141c38d57  LEA R9,[0x141c39540]
0x141c38d69  CALL 0x141c3d9f0             ; -> 5th
```
The per-pass entry vector is filled in registration order, and `ExecutePassList` (`0x141c42170`)
walks it in order — decompiled:

```c
plVar3 = (longlong *)plVar2[3];                       /* the view */
(**(code **)(*plVar3 + 0x248))(plVar3, (int)plVar2[1]);   /* <-- per-pass camera install, passIndex */
cVar9 = (**(code **)(*plVar2 + 0x28))(plVar2);            /* needed? */
... plVar5 = *(param_1 + 0x230 + stage*8); if (stage->IsNeeded()) callback(ctx);
```
So the run order is the registration order: **model → prop → terrain → cloth → particle**, and the
camera switch for pass 8 is the view's vtable slot `+0x248` (the object that owns the camera at
§1.1; the exact function behind that slot is not resolved — §7).

### 4.2 Terrain's two submissions — **CONFIRMED** (disassembly of `0x141c39500`)

```
141c39500  PUSH RBX                      [TerrainReflectionPassCallback]
141c39506  MOV EDX,0x3                   ; scene group 3
141c3950e  LEA R8D,[RDX+0x4]             ; -> technique 7
141c39512  CALL 0x141de4c10              ; SubmitTerrainSceneGroup(ctx, 3, 7)
141c39517  MOV EDX,0x4                   ; scene group 4
141c3951f  LEA R8D,[RDX+0x4]             ; -> technique 8
141c39528  JMP  0x141de4c10              ; SubmitTerrainSceneGroup(ctx, 4, 8)
```
Technique 7/8 = `TerrainReflectionSimple` / `TerrainReflectionDetailed` (`terrain.fxh:2284`,
`:2308`; declaration order in the file: 0 `TerrainDefault`, 1 `…Simple`, 2 `…Detailed`, 3
`TerrainShadow`, 4 `…ShadowDetailed`, 5 `TerrainNormalsDepth`, 6 `…Detailed`, 7
`…ReflectionSimple`, 8 `…ReflectionDetailed` — INFERRED, corroborated by the capture showing only
the *Simple* variant on that frame).

### 4.3 Capture agreement

```
109 draws, events 16115…16656, colour target 774 (R16G16B16A16_FLOAT 3840×2160, 3 mips) + depth 775
every draw: Vertex ResourceId::1677, Pixel ResourceId::1734, no Hull/Domain
main pass at 16710: Vertex 1677, Hull 1703, Domain 1704, Pixel 1705   (i.e. the tessellated variant)
```
So the captured frame is **terrain only**, from the *Simple* technique — model/cloth/particle had
nothing to draw and the prop stage's objects were likewise empty. The plan's "model → prop → terrain
→ cloth → particle, terrain techniques 7/8" is **correct as the engine's order and content list**;
"the capture shows terrain only" is a property of *that frame*, not of the pass.

---

## 5. The water-side sampling formula, line by line

Inputs (all named exactly as the shipped source names them):

| input | source |
|---|---|
| `cMtxViewProjTex` | `constants.fxh:232  float4x4 cMtxViewProjTex;` — the **main** camera's world→`[0,1]²` texture projection (y flipped) |
| `cCamPosition` | main camera eye |
| `cCamDirection` | main camera direction (the mirror bug of §1.4 never reaches water) |
| `cReflectionColorMap` | `RT_REFLECTION_MAP_COLOR` (raw map, `R16G16B16A16_FLOAT`, 3 mips) — `constants_water.fxh:76` |
| `cReflectionDepthMap` | `RT_REFLECTION_MAP_DEPTH` (`D32S8_TYPELESS`, read as float) — `constants_water.fxh:77` |
| `cViewportCropFactor` | `constants.fxh:93 float2 cViewportCropFactor;` — the engine's water-target crop; **1,1 in the viewer, and the port must print that it skips the crop** |

Helper expansions, so the port does not have to re-derive them:

```
SAMPLETEXTURE2D_LOD   (defines.fxh:150)  = Tex.SampleLevel(Sampler, coords, mip)
SAMPLEDEPTH           (defines.fxh:167)  = Tex.SampleLevel(Sampler, coords, 0)
RENDERTARGETCOORDS2D  (defines.fxh:193)  = crop ? coords * cViewportCropFactor : coords
WATER_COORDINATE_CROPPING (water_ocean.fx:31) = true      → the crop multiply is ACTIVE in the engine
AbsPow(f,e)           (functions.fxh:27) = pow(abs(f), e)
DecompressLDR         (functions.fxh:90-100) = identity if HDR_ENABLED, else rgb * 4.0
```

### 5.1 Vertex (`water_ocean.fx:190-202`)

```
PosWS            = (posLocal * cMtxOceanWorld).xyz                      :190
PositionReflectTS = ( float4(PosWS.x, -max(0, PosWS.y), PosWS.z, 1)     :202
                     * cMtxViewProjTex ).xyw
```
`PositionReflectTS` is declared `float3 PositionReflectTS : TEXCOORD(7)` (`:65`), so `.xyw` stores
**(clip.x, clip.y, clip.w)** — this is why the pixel shader divides by `.z` and gets the perspective
divide (§5.2 first line). The `-max(0, y)` mirrors the surface point about **`y = 0`**; note the
engine's actual mirror plane is `y = 0.02` (§1.3), a 0.02 discrepancy the shader bakes in and which
the port should reproduce rather than "fix".

### 5.2 Pixel, in order (`water_ocean.fx:355-427`)

```
; inputs already computed above this block
pixelToCamWS     = normalize(cCamPosition.xyz - PosWS.xyz)                       :339
reflectedViewWS  = reflect(-pixelToCamWS, normal)                                 :340
roughness        = 1.0 + roughnessNoise * 1.25                                    :352   (1.0 .. 2.25)
reflectionOffsetFactor  = (1.0 - saturate(distToPixelWS / 256.0)) * 0.2           :355-356
reflectionOffsetFactor += pow(saturate(-dot(reflectedViewWS, pixelToCamWS)), 8) * 0.5   :360

; ---- the reflection map
PositionReflectTS.xy /= PositionReflectTS.z     ;  == / clip.w,  giving [0,1] texture space  :404
reflectionCoord       = PositionReflectTS.xy + normal.xz * reflectionOffsetFactor           :406
reflectionDepth       = cReflectionDepthMap.SampleLevel(cPointClamp, CROP(reflectionCoord), 0)   :407
reflectionCoordOffset = float2(0, saturate(dot(cCamDirection.xz, normal.xz)) * 0.5 * reflectionDepth)  :408
reflectionCoord       = CROP(reflectionCoord - reflectionCoordOffset)                       :409
reflectionMap         = DecompressLDR(cReflectionColorMap.SampleLevel(cLinearClamp, reflectionCoord, roughness))  :411
planarReflection      = pow(abs(normal.y), 1.0 + roughness * 32.0)                          :414
reflectionMapAlpha    = min(0.9, reflectionMap.a * planarReflection)                        :415
reflectHorizonFactor  = 1.0 - pow(1.0 - abs(pixelToCamWS.y), 4)                             :423
reflectionMapAlpha   *= reflectHorizonFactor * 0.4 + 0.6                                    :425
reflectionColor       = lerp(reflectionSky, reflectionMap, reflectionMapAlpha)              :427
```
Notes that matter for the port:

* `CROP(x) = x * cViewportCropFactor` (`WATER_COORDINATE_CROPPING = true`, `:31`); with the viewer's
  `(1,1)` it is a no-op — **print it as a skipped engine step**, do not silently drop it.
* `reflectionCoordOffset` is **not** a normal-space offset: it is a *vertical screen-space* shift of
  `saturate(dot(cCamDirection.xz, n.xz)) · 0.5 · reflectionDepth` — it makes the map slide down where
  the wave tilts away from the view, using the reflection *depth* the run must produce. This is why
  `RT_REFLECTION_MAP_DEPTH` is not optional.
* **`min(0.9, …)` is the engine's clamp** (`:415`, with the comment naming the reason). Keep it; do
  not turn it into a viewer parameter.
* `roughness ∈ [1.0, 2.25]` is the LOD. With **3 mips** (0..2) that is inside the target's range but
  the engine also uses `roughness * maxMipMapLevels` (4.0, "5 mip levels", `:353`) for the **sky**
  cubemap — different resource, do not mix them.
* `DecompressLDR` multiplies by `4.0` only when `HDR_ENABLED` is **not** defined. The reflection
  target is `R16G16B16A16_FLOAT` and the terrain reflection technique writes it with the same
  `psTerrain` as the main pass, so the port must use the **same** compile flag for the terrain PS
  compress step and for this decompress step, and print which it chose. (Identity is the expected
  pair for a float target; INFERRED from the format, not from the `.fxo` compile flags.)
* `reflectionSky` (`:366-401`) is the existing sky-cubemap + fake-cloud approximation; the port keeps
  it and only replaces the `lerp` source — i.e. today's `reflectionColour = reflectionSky` becomes
  the `lerp` above.

---

## 6. Where this corrects `WATER-REFLECTION-PLAN.md`

1. **"the mirror plane is exactly `y = 0`"** → measured `y = 0.02` (`h` fitted 3/3 frames, §1.3).
   `cCamPosition` is the *exact* negation, which is what made `0` look right; the view is the
   reflection about `0.02`. Port `0.02`, print it, and note the engine's own `0.04` inconsistency
   between `cCamPosition` and its view.
2. **"the up vector is mirrored or kept `(0,1,0)`"** → neither a look-at nor `(0,1,0)`: the view is
   `R(h)·V_main` (det `−1`), so the camera's up axis is `up.y`-flipped. A re-built look-at gives a
   `det = +1` view and **does not** reproduce the capture (§1.3).
3. **"the projection is oblique (INFERRED)"** → confirmed in form and in numbers: the camera-space
   plane replaces `M[2],M[6],M[10],M[14]`, scale 1, bias 1, `clip.w = z_cam` unchanged (§2.2). The
   depth buffer is compressed to `[0, 0.21]` and the near plane *is* the reflection clip.
4. **`cbTerrainRenderParams` unchanged / mirror camera** — unchanged, reconfirmed.
5. **new**: the engine's reflection camera writes a **wrong `cCamDirection`** (`y = eye.y`, §1.4) —
   never read `cCamDirection` in the reflection run.
6. **new**: the reflection techniques **swap the two terrain state-block slots** (`:2296-2297` vs
   `:2116-2117`, §3.2) — this is the shipped form of "culling follows the sign flip".

---

## 7. UNKNOWNs, and exactly what was scanned

1. **The instruction that replaces the projection's `{2,6,10,14}` with the plane.**
   Established: the values, the form and the plane (§2.2), and that they are *not* produced by the
   base builder `FUN_141c6d430` (which writes all 16 slots from the zero template `0x1462da274`,
   including `M[6]=0`, `M[10]=1`, `M[14]=−near`). Candidate sites examined and excluded:
   `FUN_141c7b950` (its mirrored branch builds ViewProj from the view and the camera's `+0x290`
   projection and rewrites a 24-float block at `+0x678` = plane + 5 negated rows, `0x141c7b2650`),
   `FUN_141c704e0` (camera add), `FUN_141c6feb0` (camera scale), `FUN_141c70b20` (camera *file*
   reader — it parses strings into `+0x2d0` and writes the plane at `+0x6dc`). The remaining lead is
   the packer `FUN_141e4ddd0`, whose 16 projection floats come from a stack block at
   `[RSP+0x430..0x478]` filled by a call the decompiler inlined away. **The port does not need it**:
   §2.3 reproduces the captured matrix to `3e-4` from the plane alone.
2. **The instruction that sets the mirror plane to `(0,1,0,0.02)` and `+0x6d8 |= 1` for pass 8.**
   `0.02f` does **not** exist as a readable constant in the image: a raw byte scan for `0A D7 A3 3C`
   gives exactly 5 hits — `0x140c3e5a4/0x140c3e5ab/0x140c3e5b2` (three `MOV dword ptr [RBP+0x5x],
   0x3CA3D70A` storing a `(0.02,0.02,0.02)` triple inside an unrelated function) and
   `0x14550d4e8` (sorted float pool, **0 references**). So the plane height is computed or read at
   run time, not typed into the renderer. Scanned: all implicit float uses (`fsearch 0.02`,
   `fsearch 0.04` → 2 / 3 aligned sites), the disp32 scan below, and the camera cluster
   `0x141c6feb0…0x141c7c000`.
3. **`view->vtable[0x248]`** (`0x141c42170`, the per-pass camera install) — the vtable is not
   identified: `0x1451f18d0` is the *engine* vtable (slot 0 = `ExecutePassList`), and the view object
   is `passEntry[3]`. Not resolved.
4. **The rasteriser `CULL_MODE` actually bound in the reflection draws** — needs a RenderDoc replay
   (`rd_dump_draw.py`), not run. The shipped state blocks give the rule (§3).
5. **Which writer sets the water-crop factor** — out of scope here; the port prints that it does not
   crop.

Scans performed (so they are not repeated blindly):

* **displacement scan** over every executable section for `MOVUPS/MOVAPS/MOVSS` stores at the cbCamera
  member offsets (`0x50 cMtxView`, `0xd0 cMtxProj`, `0x150 cMtxViewProj`, `0x2d0 cMtxViewProjTex`,
  `0x350 cMtxViewUnmirrored`, `0x390 cMtxViewProjUnmirrored`), grouped by `.pdata` function and
  scored by how many members it touches → the packer `0x141e4ddd0` (12 sites, all five) came out on
  top; `0x141bf9980`, `0x142519dd0`, `0x141e60ef0` were the runners-up and are camera *copiers*
  (`MemcpyBytes` of the camera object).
* **offset scan** for every instruction whose disp32 is `0x6d8/0x6dc/0x6e0/0x6e4/0x6e8`, grouped by
  `.pdata` function → the camera cluster (`0x141c78f00` ctor, `0x141c79ff0` update, `0x141c7b950`
  view-proj, `0x141c70b20` file reader, `0x141c704e0`/`0x141c6feb0` arithmetic) plus a water-renderer
  function `0x141ec4e80` that builds a *shadow-like* camera from a copy of the camera (it offsets the
  look-at by `0.9` and scales the fov by `1.5` — **not** the planar reflection; do not mistake it for
  one).
* **float scans** `0.02`, `0.04`, `2.0` (for the Lengyel `q` and the plane height) as in §7.2.
* **numeric reconstruction** of the captured matrices (`numpy`): `V·P` lifting, `R(h)·V` fitting,
  the up-vector test, the plane transform/`ndc.z` test — all values quoted above come from that
  script, not from the eye.

---

## 8. Port checklist (each line verifiable on its own)

| # | item | assert |
|---|---|---|
| 1 | mirrored view | `V_mirror = R(0.02)·V_main`; `V_mirror.row1 == -V_main.row1`; `det = -1`; `V_mirror.row3 == V_main.row3 + 0.04·V_main.row1` |
| 2 | eye fields | `cbCamera.cCamPosition.y == -eye.y` exactly; `cCamLookAt.y == -lookAt.y`; **`cCamDirection` is not used** |
| 3 | `Unmirrored` | `cMtxViewUnmirrored = V_main`; `cMtxViewProjUnmirrored = V_main · P_oblique` |
| 4 | oblique projection | `P[2]=0, P[6]=n_cam.y, P[10]=n_cam.z, P[14]=d_cam`, `P[7]=0, P[11]=1, P[15]=0`; `ndc.z(y=0.02)=0`, `ndc.z(∞)=0.2085` |
| 5 | clip | there is **no** separate clip plane; `ndc.z < 0` below `y = 0.02` does the clipping |
| 6 | cull | cull side swapped for the reflection run (§3.3), depth `LESS_EQUAL` + write |
| 7 | content / order | model → prop → terrain(3/7, then 4/8) → cloth → particle, all into the reflection targets |
| 8 | water | §5.2 verbatim, `DecompressLDR` matched to the terrain PS's compress flag, crop factor printed |
| 9 | print | mirror height `0.02` (engine value), that it is an *engine constant* not data, the `cCamDirection` bug, the `0.04` inconsistency, and `RenderOmission` for anything missing |

**A run that reproduces the mesh but not these nine assertions is not a port of this feature** — in
particular items 1, 2 and 4 are the three that a "mirror the geometry" or "keep `(0,1,0)`" reading
gets wrong, and each of them is falsified by a measured number above.
