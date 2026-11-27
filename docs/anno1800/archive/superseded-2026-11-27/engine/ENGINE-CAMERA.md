# The engine camera: handedness, projection, up axis

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Question this note answers: **which handedness, projection and camera numbers the engine uses, and
what the viewer does with them.**

## Verdict

The engine's camera is **left-handed end to end**, and the viewer's is now the same left-handed pair
(§7). At the same eye, target and up vector the two agree, so the horizontal mirror the earlier
version of this note diagnosed is gone. That experiment — switching the viewer to left-handed — *did*
produce the mirror, which was the expected result and not a refutation of the hypothesis.

The reason the experiment "did not reproduce the game's layout" is separate and additive: the viewer
also used to invent the camera numbers the game ships (elevation, vertical FOV) or keeps as runtime
state (azimuth). The elevation and FOV now come from `camera.xml`; the azimuth is still not shipped
(§7.3).

| | engine | viewer (`Camera.cs`) |
|---|---|---|
| view basis | LH: `z = normalize(target−eye)`, `x = normalize(cross(up,z))`, `y = cross(z,x)` | LH port in `Camera.cs` |
| projection | LH, `w' = +z_view`, depth `[0,1]` | LH port in `Camera.cs` |
| up | world Y | world Y (already correct) |
| world-axis flip in the vertex path | none | none (already correct) |
| vertical FOV | 0.55 rad at the default preset | loaded from the shipped default preset |
| pitch field | 0.875 rad at the default preset; mapping to eye elevation is inferred | loaded from the shipped default preset; sign is logged as an omission |
| eye-focus distance | 60 world units (`Height`, default preset 9) | loaded as the orbit radius (`Height / cos(Pitch)`) |
| azimuth | **not shipped** — runtime camera state | neutral viewer yaw 0; logged as a `RenderOmission` |

---

## 1. The view matrix is left-handed

**Builder: `0x141fb18e0`** (`FUN_141fb18e0`, body `141fb18e0..141fb1ff8`). Decompiled:

```
fVar21 = target.x - eye.x;  fVar25 = target.y - eye.y;  fVar28 = target.z - eye.z;
fVar10 = 1/sqrt(fVar21²+fVar25²+fVar28²);            // normalise  -> zaxis = target - eye
fVar21*=fVar10; fVar25*=fVar10; fVar10*=fVar28;

fVar29 = up.y*dirZ - up.z*dirY;                      // = cross(up, zaxis).x
fVar22 = up.z*dirX - up.x*dirZ;                      // = cross(up, zaxis).y
fVar26 = up.x*dirY - up.y*dirX;                      // = cross(up, zaxis).z   -> xaxis
   ... normalise ...

fVar23 = rightZ*dirY - rightY*dirZ;                  // = cross(zaxis, xaxis).x
fVar27 = rightX*dirZ - rightZ*dirX;                  // = cross(zaxis, xaxis).y
fVar30 = rightY*dirX - rightX*dirY;                  // = cross(zaxis, xaxis).z  -> yaxis
   ... normalise ...

param_1[0]=right.x  param_1[1]=up2.x  param_1[2]=dir.x  param_1[3]=0
param_1[4]=right.y  param_1[5]=up2.y  param_1[6]=dir.y  param_1[7]=0
param_1[8]=right.z  param_1[9]=up2.z  param_1[10]=dir.z param_1[11]=0
param_1[0xc]=-dot(eye,right)  param_1[0xd]=-dot(eye,up2)  param_1[0xe]=-dot(eye,dir)  param_1[0xf]=1
```

That is the textbook `D3DXMatrixLookAtLH`: `zaxis = normalize(target−eye)`,
`xaxis = normalize(cross(up, zaxis))`, `yaxis = cross(zaxis, xaxis)`, translation in the **last
row** (indices 12..14) — the row-vector layout that matches `mul(float4(pos,1), M)`.

The handedness of a look-at is decided by the `zaxis` subtraction alone: both conventions use
`xaxis = cross(up, zaxis)`, `yaxis = cross(zaxis, xaxis)`, and differ only in whether view-space
`+Z` points away from the eye (`target−eye`, LH) or back at it (`eye−target`, RH). Here it is
`param_3 − param_2` = `target − eye` (`fVar21 = *param_3 − fVar5` with `fVar5 = *param_2`), so
view-space `+Z` points into the screen — left-handed. §2 confirms it from the other side: the
projection's `M34 = +1` requires a positive `z` in front of the camera.

**The main camera calls it.** `0x141c79ff0` is the camera's matrix update; the call site is
`0x141c7a14e`:

```
141c7a132: MOVSS XMM0,dword ptr [RSI + 0x2c]      ; roll
141c7a137: LEA RDX,[RSI + 0x8]                    ; arg2 = eye    (camera+0x08)
141c7a145: LEA R8,[RDX + 0xc]                     ; arg3 = target (camera+0x14)
141c7a13b: LEA R9,[RDX + 0x18]                    ; arg4 = up     (camera+0x20)
141c7a149: LEA RCX,[RSP + 0x54]                   ; arg1 = out
141c7a14e: CALL 0x141fb18e0
141c7a16b: MOVUPS xmmword ptr [RDI],XMM0          ; RDI = RSI+0x150 -> camera view matrix
```

So the camera object holds `eye @ +0x08`, `target @ +0x14`, `up @ +0x20`, `roll @ +0x2c`,
`view @ +0x150`. The same function writes `proj @ +0x210`, the previous view at `+0x1d0`, and the
row-vector product `view × proj` at `+0x2d0` (`fStack_164 = *pfVar3*view[0][0] + ... +
view[0][3]*proj[3][0]` = `(V·P)[0][0]`).

---

## 2. The projection is perspective, left-handed, depth `[0,1]`

**Builder: `0x141c6d430`** (`FUN_141c6d430`), called from `0x141c7a1ae` with
`RDX = camera+0x130` (the projection parameter block); the result is copied to `camera+0x210`
(`141c7a1ba LEA RBX,[RSI+0x210]`, then four `MOVUPS`).

Parameter block, from the camera constructor `0x141c78f00`:

| camera offset | param index | value written by the ctor | meaning |
|---:|---:|---|---|
| `+0x130` | `[0]` | `0` | flags: bit0 = aspect from the viewport, bit1 = far from the quality tier, bit2 = orthographic |
| `+0x134` | `[1]` | `0x3f490fdb` = 0.7853982 | vertical FOV (π/4 by default) |
| `+0x138` | `[2]` | `0x3f000000` = 0.5 | near |
| `+0x13c` | `[3]` | `0x447a0000` = 1000.0 | far (overwritten per quality tier: `141c7a126 MOV ECX,[RAX+0x90]; 141c7a12c MOV [RSI+0x13c],ECX`) |
| `+0x140` | `[4]` | `0x3faaaaab` = 1.3333 | aspect |
| `+0x144` | `[5]` | `0x42c80000` = 100.0 | width (ortho only) |
| `+0x148` | `[6]` | `0.0` | **depth range min** |
| `+0x14c` | `[7]` | `0x3f800000` = 1.0 | **depth range max** |

Perspective branch (`flags & 4 == 0`, taken when `141c6d4d8 TEST CL,0x4; JZ 0x141c6d5ba` jumps):

```
141c6d5ba: MOVSS XMM6,dword ptr [RDX + 0x4]     ; fov
141c6d5bf: MULSS XMM6,dword ptr [0x14550d700]   ; * 0.5   (0x14550d700 = 0x3f000000)
141c6d5d0: CALL 0x144999cf0                     ; cos(fov/2)
141c6d5dc: CALL 0x14499aa00                     ; sin(fov/2)
141c6d628: DIVSS XMM9,XMM0                      ; cos/sin = cot(fov/2)
141c6d67f: MOV dword ptr [RBP + -0x4d],0x3f800000   ; matrix element 11 (M34) = +1.0
```

with the matrix assembled on the stack at base `RBP-0x79` (`[RBP-0x4d]` = base+0x2c = index 11),
the `-near·far/(far−near)` term produced through the sign mask at `0x14550f8c0` = `0x80000000`
(`141c6d647..141c6d654`), and the element-15 slot taken from the zeroed globals at
`0x1462da274..0x1462da2ac` (hexdumped: all `00`, so `M44 = 0`).

The stored matrix, row-major, is therefore

```
[ cot(f/2)/aspect   0           0                                 0 ]
[ 0                 cot(f/2)    0                                 0 ]
[ 0                 0           (dmax-dmin)·far/(far-near) + dmin  1 ]
[ 0                 0           -(far/(far-near))·near·(dmax-dmin) 0 ]
```

`M34 = +1` means `w' = +z_view`: the depth denominator is positive **in front** of the camera, which
is only true for a left-handed view. A right-handed projection has `M34 = −1` — that is exactly
what `Matrix4x4.CreatePerspectiveFieldOfView` returns.

Depth range `[0,1]`, proven by `dmin = 0.0` (`+0x148`) and `dmax = 1.0` (`+0x14c`) in the ctor, and
by the `dmin`/`dmax` terms in the two elements above. Not `[-1,1]`.

Orthographic branch (`flags & 4 != 0`, at `0x141c6d4e1`): `141c6d528 MOV dword ptr [RBP + -0x3d],
0x3f800000` — element **15** = 1.0 and element 11 = 0, i.e. `w' = 1`. The island camera does not take
this branch: the ctor leaves `+0x130` at 0 and the camera update `0x141c79ff0` only ever tests bit0
(viewport aspect) and bit1 (tier far distance). A writer of bit2 elsewhere was not searched for.

The far plane is finite (`far/(far−near)` with `far` from the parameter block, default 1000 and
overwritten by the quality tier's `ViewDistance`). The comment in `terrain.fxh:574-576` about an
"infinite z-plane" is a leftover: the code is the finite formula, and with `far → ∞` it degenerates
to the infinite-far form, so either way `M34 = +1`.

---

## 3. Up is Y

Three independent confirmations, none of them an assumption:

1. **Camera up vector is `(0,1,0)`.** Ctor `0x141c78f00`:
   `param_1[4] = (ulonglong)DAT_14550d868 << 0x20;` writes 8 bytes at `camera+0x20` with the low
   dword `0` and the high dword `DAT_14550d868`, and `0x14550d868` is `0x3f800000` = 1.0f
   (hexdumped; the same constant is the length normaliser in `0x141c79520`). The next store,
   `*(undefined4 *)(param_1 + 5) = 0`, clears `camera+0x28`. So `up = (0, 1, 0)` — the vector
   `0x141fb18e0` receives as `arg4` (`141c7a13b LEA R9,[RDX+0x18]`).
2. **The world is Y-up in the vertex path.** `IslandPositionToWS` (`functions_terrain.fxh:605-614`)
   rotates only `p.xz` through the island matrix and passes `p.y` through unchanged
   (`result.y = p.y;`), so Y is the height axis and XZ is the ground plane.
3. **The light view uses Y as up.** `ENGINE-SHADOWS.md` §4.1 records the caller passing
   `up = (0,1,0)` whenever the light is not axis-aligned; a Z-up engine could not do that.

The default camera state also agrees: `eye = (100, 100, 0)`, `target = (0, 0, 0)` (`0x141c78f00`
writes `+0x08 = 100.0`, `+0x0c = 100.0`, `+0x10 = 0.0`, `+0x14..+0x1c = 0`), i.e. the eye stands
100 units along **Y** above the look-at point.

---

## 4. The shaders do not flip or swap any world axis

Read from the extracted shipped sources, `%TEMP%\opencode\shaders-src\data\shaders`:

* `fx\terrain.fx:49` includes `include\terrain.fxh`; the terrain VS is `vsTerrain`
  (`include\terrain.fxh:538`).
* Vertex decode, `include\functions_terrain_internal.fxh:8`:
  `#define UNPACK_POSITION(v) (v * float3(cTrnUnitScale, 1.0/256.0, cTrnUnitScale) + float3(0.0, -128.0, 0.0))`
  — a scale and a Y bias, no axis swap, no negation.
* Island-local → world, `include\functions_terrain.fxh:605-614` (quoted above): rotation of `xz`
  plus translation, `y` untouched.
* World → clip, `include\terrain.fxh:580`:
  `output.PositionPS = MUL(float4(positionWS, 1.0), cMtxViewProj);`
  with `MUL(a,b) = mul(a,b)` (`include\defines.fxh:321`). Row vector on the left, matrix on the
  right — the same convention the viewer already uses (`Dx12Viewer.cs:41` `row_major float4x4
  viewProjection`, `:95` `mul(float4(input.position,1.0f), viewProjection)`).
* The chunk-mirroring step `ApplyIslandMirroring` (`include\terrain.fxh:158-180`) is a **per-patch**
  `posOS.x = realIslandSize.x - posOS.x` driven by `cTrnChunkOffsetFlip.zw`, applied *before*
  `IslandPositionToWS`. It mirrors individual terrain patches, not the island, and it is not a
  world-axis flip.
* The DXBC confirms the same assembly at instruction level: `00_vsTerrain.asm:256-260`
  `dp2 r0.w, r1.xzxx, cb0[2].xyxx` / `add o2.x, r0.w, cb0[2].z` (quoted in `TINT-COMPOSITION.md` §1).

So there is nothing between the vertex attribute and `cMtxViewProj` that could mirror the image. The
mirror can only come from `cMtxViewProj` — i.e. from the view/projection convention.

---

## 5. The shipped camera config: pitch, height, FOV — and no azimuth

`data\config\game\camera.xml` (3,062 B, shipped) is the island camera's preset table:

```
line 15-30  <Preset ID="-1..14" Height="10..135" Pitch="0.875" MinPitch="-0.375" MaxPitch="1.40" Fov="0.675..0.50" />
line 33-45  <Settings MinZoomPreset="-1" MaxZoomPreset="14" DefaultPreset="9" ZoomDuration="400"
                     ZoomSensivity="1" MouseRotSpeed="0.1" MinFromHeight="5.0" MinTerrainDistance="2.0" ... />
```

Default preset **9** (`camera.xml:36`), which is `Height="60" Pitch="0.875" MinPitch="-0.375"
MaxPitch="1.40" Fov="0.55"` (`camera.xml:25`).

The reader is `0x140b502e0`; it is the function that references the strings `"Presets"`,
`"Height"`, `"Pitch"`, `"MaxPitch"`, `"MinPitch"`, `"Fov"`, `"DefaultPreset"`. It writes the preset
record as:

```
+0x1c = ID            (int, the tree key)
+0x20 = Height        ("Height")
+0x24 = -Pitch        ("Pitch")     <- negated
+0x28 = -MaxPitch     ("MaxPitch")  <- negated
+0x2c = -MinPitch     ("MinPitch")  <- negated
+0x30 = Fov           ("Fov", string at 0x145108568, hexdumped "Fov\0")
```

`0x1413e57d0` turns a preset into a camera state and offsets the eye by `focus − dir_xz·Height`
(`fStack_190 = fStack_184 - fVar24*fVar26`, `fVar26 = preset+0x20`). **The offset direction is
horizontal**: the code squares only `x` and `z` (`0x1413e5a79 MULSS XMM1,XMM8` on the shuffled z
lane, `0x1413e5a81 MULSS XMM0,XMM6` on x), sums them with a zeroed term (`0x1413e5a85 ADDSS XMM1,XMM7`,
`XMM7 = 0` set at `0x1413e5a46 XORPS XMM7,XMM7`), normalizes, and multiplies the `y` lane by that zero
(`0x1413e5abc MULSS XMM10,XMM7`). So `Height` is a **ground-plane** distance and the eye keeps the
reference point's `y`; how the pitch then raises the eye (and which state field holds the focus) was
not recovered. The viewer therefore uses `Height` as its orbit distance and prints that mapping as a
`RenderOmission` on every run instead of claiming it.

The negation of `Pitch` is what makes the stored elevation point *down*.

**There is no azimuth in the file and none in the preset record.** `camera.xml` has no yaw/azimuth
key at all, and `0x140b502e0` writes no such field. The azimuth lives only in the runtime camera
state's `dir` vector, i.e. it is whatever the player has. Consequence: *there is no shipped default
azimuth to open on.* Any viewer yaw is a choice, and must be compared against the game screenshot
rather than derived from data.

The elevation, by contrast, is shipped: `Pitch = 0.875` rad, stored as `−0.875`, i.e. the look
direction is `0.875` rad below the horizon and the eye therefore stands **0.875 rad = 50.1°** above
the look-at point (the alternative reading, pitch measured from the vertical, gives 39.9°; both are
far above the viewer's 0.45 rad = 25.8°, and the exact one of the two is not proven here — see §9).
`MinPitch/MaxPitch = −0.375 / 1.40` only make sense as an elevation range around the horizon
(21° up … 80° down), which supports the first reading.

---

## 6. Why that produces a mirror in the viewer

Take one eye, one target, one up — say `eye = (0,0,−10)`, `target = (0,0,0)`, `up = (0,1,0)` — and
apply the two conventions.

Engine (`0x141fb18e0`, LH):
```
z = normalize(target − eye) = (0,0,1)
x = normalize(cross(up, z)) = cross((0,1,0),(0,0,1)) = (1,0,0)
y = cross(z, x) = (0,1,0)
```
Viewer (`Matrix4x4.CreateLookAt`, RH — `zaxis = normalize(eye − target)`, then the same cross
order):
```
z = (0,0,−1)
x = normalize(cross(up, z)) = cross((0,1,0),(0,0,−1)) = (−1,0,0)
y = cross(z, x) = (0,1,0)
```

The two bases differ in exactly one sign, on X. A world point to the engine's right lands on the
viewer's left. Both projections have a positive `M11`, so the sign survives into clip space: the
image is mirrored horizontally, the vertical axis and the depth axis are not swapped. The viewer's
`M34 = −1` versus the engine's `M34 = +1` is the same handedness fact stated on the projection side.

Nothing else in the pipeline can do it: the vertex path is axis-preserving (§4), the up axis already
matches (§3), and a yaw difference rotates the image instead of mirroring it.

---

## 7. What the viewer does now

Both matrices are ported from the engine (`src\IslandEditor.Viewer\Window\Camera.cs:216-239`). The matrix
layout is row-vector with the translation in the fourth row, which is what `mul(float4(pos,1), M)`
in the shader expects.

### 7.1 View — `D3DXMatrixLookAtLH` (`Camera.cs:225-232`)

```csharp
// 0x141fb18e0 — D3DXMatrixLookAtLH, translation in the fourth row.
Vector3 zaxis = Vector3.Normalize(Target - Position);
Vector3 xaxis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, zaxis));
Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
Matrix4x4 view = new(
    xaxis.X, yaxis.X, zaxis.X, 0f,
    xaxis.Y, yaxis.Y, zaxis.Y, 0f,
    xaxis.Z, yaxis.Z, zaxis.Z, 0f,
    -Vector3.Dot(Position, xaxis), -Vector3.Dot(Position, yaxis), -Vector3.Dot(Position, zaxis), 1f);
```

### 7.2 Projection — `0x141c6d430` (`Camera.cs:233-238`)

`dmin = 0`, `dmax = 1`, so the depth-range terms vanish; `M34 = +1` (`0x141c6d67f`), `M44 = 0`.

```csharp
float h = 1f / MathF.Tan(FieldOfView * 0.5f);      // 141c6d628: cos/sin
Matrix4x4 projection = new(
    h / aspect, 0f, 0f, 0f,
    0f, h, 0f, 0f,
    0f, 0f, far / (far - near), 1f,
    0f, 0f, -near * far / (far - near), 0f);
```

`near`/`far` are viewer-derived depth-precision rules (`Camera.cs:201,210`), not shipped values: the
engine's ctor defaults are `near = 0.5`, `far = 1000.0`, and `far` is replaced at runtime by the
quality tier's `ViewDistance`.

### 7.3 The camera numbers — all from `camera.xml`

`EngineCameraPreset.Load` reads the shipped `data/config/game/camera.xml` `<Normal><Settings>` and
its `<Presets>` table. `ViewerApp.Run` applies, verbatim (`ViewerApp.cs:19-46`):

* the default preset's `Height`, `Pitch`, `Fov` (preset 9: `Height=60`, `Pitch=0.875`, `Fov=0.55`);
* that preset's `MinPitch`/`MaxPitch` as the orbit elevation limits (`-0.375 .. 1.40`);
* the shipped zoom range `MinZoomPreset..MaxZoomPreset` (`-1..20` → `Height 10..275`), and the wheel
  steps between those presets, each step carrying its own `Fov` (`0.675 .. 0.46`).

No viewer-tuned start distance, pitch limit or zoom limit remains.

* `Height` is a **ground-plane** distance in `0x1413e57d0` (the offset direction's `y` lane is
  multiplied by a zeroed register at `0x1413e5abc`). The viewer converts it to the orbit radius with
  the shipped `Pitch` (`Height / cos(Pitch)`) and prints the `camera height` and `RenderOmission
  camera pitch sign` lines on every run.
* `Yaw` remains **not shipped** (§5); the viewer uses neutral yaw 0 and prints a `RenderOmission`.
  A runtime/session camera state is required to reproduce the reference's exact azimuth.
* `MinFromHeight` (5.0) and `MinTerrainDistance` (2.0) are shipped settings whose consuming code was
  not located; the viewer does not clamp the eye against the terrain and says so.

### 7.4 Orbit basis

`OrbitCamera.Right` (`Camera.cs:182-189`) is `Vector3.Cross(UnitY, Forward)` and `Up`
(`Camera.cs:192`) is `cross(Right, Forward)` — the left-handed pair that matches the view matrix.
The frustum planes (`Dx12Viewer.cs:4877` `ExtractFrustum`) are convention-agnostic.

---

## 8. Why the earlier left-handed test "did not reproduce the layout"

Because it changed only the one thing that *does* have to change. With `eye`/`target`/`up` fixed,
switching RH → LH negates screen X — that is the mirror, and seeing the image mirror is the
confirmation, not a counter-example. But the *layout* (which side the mountain mass sits on, how much
of the harbour is in frame) is set by azimuth, elevation and FOV. The viewer now opens at the shipped
default preset — `Height=60`, `Pitch=0.875`, `Fov=0.55` from `camera.xml` — with the neutral yaw 0
(the azimuth is not shipped). Handedness alone
therefore replaced a mirrored, wrongly-framed view with an unmirrored, still wrongly-framed one; the
shipped preset now supplies the elevation, FOV and distance, so only the unshipped azimuth is left.

---

## 9. Not settled — and what would settle it

1. **Yaw sign convention of the engine's orbit camera (UNKNOWN).** Which way positive yaw turns is
   set by the mouse-rotate handler, which reads `MouseRotSpeed` through a struct pointer
   (`0x140b502e0` only *loads* the value into settings `+0x24`), so no string xref reaches it. The
   `camera.rotateLeft()` / `camera.rotateRight()` console commands (`0x14030cf20`) register a shared
   handler and do not expose the math. **What would settle it:** decompile the `CCameraControlFree`
   update that advances `state+0x30..0x38` (the look direction) from mouse deltas — the class has no
   log string (`strings` scan: 0 `rd3d::` camera classes; `funcs --regex Camera` returns only 13
   `rdgs`/`rdui` sequence classes), so it has to be reached from the camera state's consumers
   (`0x1413e4fd0` → `0x1413e57d0` is the preset path, already read).
2. **Whether `Pitch` is measured from the horizon or from the vertical.** §5 gives 50.1° vs 39.9°.
   **What would settle it:** the same `CCameraControlFree` update, or the clamp code that enforces
   `MinPitch`/`MaxPitch` (`preset+0x2c` / `+0x28`).
3. **The island transform.** `IslandPositionToWS` (`functions_terrain.fxh:605-614`) maps island-local
   XZ into world XZ through `cTrnIslandMatrix0/1` (`(rotA,rotB,transX)` / `(rotC,rotD,transZ)`,
   `constants_terrain.fxh:34-35`). The viewer never applies it (`Terrain.cs:831` uses
   `nugget.Position` as the world position), so a session island that is *placed* with a rotation
   would be rotated in the viewer relative to the game. That is a rotation, not a mirror — a 2×2
   rotation has determinant +1 — but the CPU-side builder was **not located** in this pass, so the
   determinant is *inferred*, not proven. **What would settle it:** find the writer of the two
   float4s at cbTerrainRenderParams `+32`/`+48` and read whether the matrix is built from a single
   angle (determinant +1) and where that angle comes from (session placement vs island file).
4. **The last hop into `cbCamera`.** `camera+0x2d0` (= `view × proj`, `0x141c79ff0`) is bound as a
   matrix slot by `0x141d327f0` (`*(longlong *)(lVar14 + 0x2d0)` copied into a bind record). The
   exact `cbCamera` member (`cMtxViewProj`, `constants.fxh:226`) is assigned by elimination from the
   layout at `constants.fxh:212-236`, not by reading the assignment. It does not affect the verdict —
   the builder and the shader are both proven — but it is the one unread link in the chain.

---

## 10. Scans run

* Corpus grep first: `corpus\named.c`, `corpus\renderer.c`, `*.index.tsv`, `cache\strings.ghproj_renderers.tsv`
  (67,506 defined strings) for `Camera|Projection|View|LookAt|Pitch|Fov|Matrix`, and `rd3d_strings.txt`.
* Shipped shader sources read in full for the vertex path: `fx\terrain.fx`, `include\terrain.fxh`
  (VS at 538, structs at 482-518, mirroring at 158-180), `include\functions_terrain.fxh` (605-628),
  `include\functions_terrain_internal.fxh` (8-10), `include\constants.fxh` (212-236),
  `include\constants_terrain.fxh`, `include\defines.fxh` (321).
* Shipped config read: `data\config\game\camera.xml` (all 71 lines).
* Decompiled (via `ghidra.ps1 decomp`, or read out of the `corpus\renderer.c` dump): `0x141fb18e0`
  (view), `0x141c6d430` (projection), `0x141c79ff0` (camera update), `0x141c78f00` (camera ctor),
  `0x141c79520` (set view), `0x140b502e0` (camera.xml reader), `0x1413e4fd0` / `0x1413e57d0`
  (preset → camera state), `0x141603880` / `0x141603960` (`cameraFOV`), `0x1402ad140`,
  `0x1415d8680`, `0x1415d8920`, `0x140361240`, `0x141c612b0`.
* Disassembled: `141c7a110-141c7a210` (view + projection call sites, view store), `141c6d430-141c6d680`
  (both projection branches, the `M34`/`M44` stores).
* Hexdumped: `0x1462da270` (zero globals = the unused matrix elements), `0x14550d6f8` (`0.5f`),
  `0x14550d860` (`1.0f`), `0x14550f8c0` (`0x80000000`), `0x14550d678` (`0.375f`), `0x145108560`
  (`"Presets\0Fov"`), `0x1452b5380` (camera config key names), `0x1454d19c0` (input action names).
* Failed to find: a function name or log string for the renderer camera class (`funcs --regex
  Camera` = 13 hits, all `rdgs`/`rdui` sequence code); the writer of `cTrnIslandMatrix0/1`; the
  mouse-rotate/yaw update (§9.1).

Project used: `ghproj_renderers` (disposable). The authoritative `ghproj` was not written to.
