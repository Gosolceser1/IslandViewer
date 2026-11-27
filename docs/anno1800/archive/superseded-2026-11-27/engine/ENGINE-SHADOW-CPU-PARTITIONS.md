# ENGINE-SHADOW-CPU-PARTITIONS — the default-path shadow partition builder, decoded

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-11 (mtime)
Supersedes: -        Superseded by: -

Status: **in progress**. Each statement gives the function and decompiled line, from Ghidra project
`ghproj_claude` (`ghidra.ps1 decomp --create`, 2026-11-07). The decompile dumps are in the session
scratchpad: `shadow_builders.c`, `shadow_helpers.c` and `shadow_frustum.c`.

## 0. Why this path

`engine.ini` `RenderEngine.<tier>.Shadow` = 4 (UltraHigh) is the configured count `+0x1ec = 4`.
`141e9e3a0` maps 4 to **2 or 3 active partitions** (`+0x204`, 3 when `141eaccd0` reports the sun
near-perpendicular to the view). The shader-side SDSM split (`shadow.fx` `csCalculateSplits`) only
runs when `+0x204 == 4` (ENGINE-SHADOWS.md §2.2). So the frame the user sees is built by
**`141ea1380`**, decoded below. The shader split formula does not apply at this setting.

## 1. `141ea1380` — driver

```
141eab130(this, corners[8], ray[2])         // §2: frustum corners -> light space
if (+0x204 == 1 || +0x204 == 2) 141ea5ce0(this, corners, ray, part0, part1)   // §4
else if (+0x204 == 3)           141ea82a0(this, corners, ray, part0)          // §5
for each active partition: 141ea9640(this, &out, partN)                       // §6: matrix
if (+0x204 == 3):  a[i] = 141eaaf20(part i), i = 0..3
                   a0 = a0 / (a2 + a0);  a1 = a1 / (a3 + a1)
                   clamp each to [0.25, 0.75] unless it is exactly 0 or 1
atlas rects (afStack_368):
   1 partition : {0, 1, 0, 1}  (full map)
   2 partitions: [0] = {0, .5, 0, 1}, [1] = {.5, 1, 0, 1}   (two halves)
   3 partitions: 4 rects built from the clamped a0/a1 and 0.5/1.0
```

## 2. `141eab130` — frustum corners in light space

1. `M = camera[+0x310 .. +0x34c]` (4x4, `:35-47`).
2. `141eabe80` fills 8 clip-space corners: x, y = ±1 and z ∈ {0, 1} (D3D clip cube). `ray = (0,0,0) -> (0,0,1)`.
3. Every point is mapped by `M` with the perspective divide (`:61-128`), giving world-space frustum
   corners and the view ray.
4. `141e9ed40(this, corners)` clamps the corners to world-height planes (§3).
5. `141eaa020(this, &M)` overwrites `M` with the **light view matrix**: a look-at from the origin
   along the light direction (`light + 0x10..+0x18`), up = (0, 1, 0), via `141fb18e0`. With no
   light it is the identity at `0x145e64e90`.
6. Every corner and the ray are mapped by the light view (`:131-198`). The outputs are in light space.
7. If `+0x20c` (set in §3): the ray is replaced by the midpoint of corners at `+0x3c` and `+0x54`,
   plus a unit perpendicular in light-space XY (`:199-228`).

## 3. `141e9ed40` — world-height clamp (only when `+0x1f0 == 1`)

For each of the 4 near→far frustum edges:

* Intersect with the plane **y = −3.0**. If the hit parameter t is in [0, 1], the far corner moves to
  the hit point. Hits are counted.
* `edgeDirY = normalize(far − near).y` for the first two edges.
* If **all 4 edges hit and both `edgeDirY < −0.18`** (the camera looks steeply down): `+0x20c = 1`,
  and if the configured count `+0x200` is 2 or 4, then **`+0x204 = 1`** (one partition).
  Otherwise `+0x20c = 0`.
* If `+0x204 == 3`, the unclamped corners are restored for the 3-partition builder.
* Else, if the camera height (`camera + 0x8..0x10`, y = `fStack_134`) is **> 128.0**, the edges are
  also clipped at the plane **y = 128.0** (t in [0, 1)). If exactly 2 edges hit, the remaining two
  corners are re-intersected with those edges.

Literals: `-3.0`, `-0.18`, `128.0`, inline in `141e9ed40`. Their addresses come from `verify`/`const`
(pending).

## 4. `141ea5ce0` — 1–2 partitions: a trapezoid around the light-space footprint

This is a trapezoidal shadow map (TSM-style) fit, **not** an orthographic depth cascade.

1. All 8 corners and the ray are flattened to light-space z = 0 (`:9-21`).
2. `d = normalize(ray1.xy - ray0.xy)`. The corners are rotated and translated into a 2D frame where
   the view ray starts at the origin along +X (`:22-118`; the inline matrix is `uStack_1b8..uStack_180`).
3. `minX`, `maxX` over the 8 corners (with ±1e32 seeds); `extent = maxX - minX` (`:119-186`).
4. `camF = normalize(camera + 0x30..0x38)` (camera forward) and `L = normalize(light + 0x10..0x18)`.
   `focusDir` = camera forward with its component along L removed, normalised (`:187-282`).
5. `t = pow(|dot(L, camF)|, 5.0)` (`FUN_1443fe4c0` = powf; `0x40a00000` = 5.0).
6. Factor `k`:
   * `+0x1f0 == 1` and `+0x20c` set: `k = clamp(0.75 / camera[+0x134] - 1, 0, 1) + 4`
   * `+0x1f0 == 1`, otherwise: `k = (1 - |dot(L, focusDir)|) + t + 1`
   * `+0x1f0 != 1`: `k = t * 4.5 + 1`
7. `f = (active == 1 ? 0.15 : 0.07) * extent * k`.
8. **Apex** (projection centre behind the near edge):
   `apex = minX - (f*extent - f*extent*0.6) / ((extent - 2f) + extent*0.6)`.
9. Side slopes: `s = y / (x - apex)` for each corner; `sMin`, `sMax`.
10. Quad (`param_4`, 4 × float3, z = 0): near edge at `x = maxX` (`apex + (maxX-apex)`) with
    `y = sMin*(maxX-apex)` and `sMax*(maxX-apex)`; far edge at `x = minX` likewise (`:340-366`).
11. **2 partitions** (`:366-520`):
    `Ln = (extent*0.1) / (1/sqrt(sMin²+1))` and `Lf = (extent*0.1) / (1/sqrt(sMax²+1))`.
    * near quad `param_5`: the near-edge corners, plus the near corners moved along each side edge
      by `0.95 * L`.
    * far quad `param_4`: the near corners advanced along each side by the full `L` (a 5% overlap
      with the near quad).
12. Both quads are mapped back to light space by the inverse of step 2 (`FUN_141fb2000`, a 4x4
    inverse, then a projective transform, `:521+`).

Literals in this function: 0.15, 0.07, 0.6, 0.1, 0.95, 4.5, 4, 0.75, 5.0. Their constant addresses
come from `verify` (pending).

## 5. `141ea82a0` — 3 partitions

(pending)

## 6. `141ea9640` / `141eaaf20` / `141eaa100` — per-partition matrix, area, texture bias

### 6.1 `141ea9640` — trapezoid → unit square (the TSM matrix)

Input: one quad `q[0..3]` (float3, light space, z = 0). The standard trapezoidal shadow map
construction (Martin & Tan, "Anti-aliasing and Continuity with Trapezoidal Shadow Maps"). Each
step is applied to the quad points by `FUN_141eac980`:

1. **T1** (`:289-332`): translate the centre of the near edge `(q0+q1)/2` to the origin and rotate
   so that edge lies on x (`rot = normalize(q1 - q0)` in XY).
2. **T2** (`:333-366`): translate the apex (the intersection of the side lines q0→q3 and q1→q2,
   via the 2D line intersection at `:333-345`) to the origin.
3. **T3**: shear `x += (-u/v) * y`, so the centre line `((q2-apex)+(q3-apex))/2` lies on the y axis.
4. **T4** (`:367-384`): scale `(1/q2.x, 1/q2.y)`.
5. **N_T** (`:385-404`): the projective trapezoid→square map, with
   `a = -((q0.y+1)/q0.y + (q2.y+1)/q2.y) * 0.5 + 1`, `b = 1 / ((a*q0.y + 1)/q0.y)`, rows
   `x' = -x`, `y' = a*b*y + b`, `z' = z`, `w' = y`.
6. The product of all steps is written to `param_2` (4x4, `:405-479`). x and y are **projective**
   (w = warped y). **z passes through** (light-space depth, column 2).

### 6.2 `141eaaf20` — trapezoid area

`area = ((|q1-q0| - |q2-q3|) * h * 0.5) + |q2-q3| * h`, where `h` is the distance from the far
edge to the near-edge line (`:507-554`). Used by `141ea1380` for the 3-partition atlas split.

### 6.3 `141eaa100` — texture-space bias with half-texel offset

If `+0x220` is null: identity. Otherwise `size = (*(+0x220)+0x48)+0x50 / +0x54` (the shadow map
width and height, `ShadowPass.MapSize`), and per row:
`u = 0.5*x + w*(0.5 + 0.5/width)`, `v = -0.5*y + w*(0.5 + 0.5/height)`, `z` and `w` unchanged
(`:600-653`).

## 7. Open

* What sets `+0x1f0`; the decode assumes it is 1 on the default path (pending).
* What the receiver uses as each partition's `SplitDistance` on this path (`ShadowInformation`, t1)
  (pending).

### 7.1 `SplitDistance`: what has been tried (2026-11-11), and what that rules out

The field's place in the struct is fixed from the shipped header, so the search is for a store, not
for a layout:

```
constants_shadow.fxh:45-52   struct ShadowInformation {
                               float4x4 ShadowMatrix;   // +0x00, 64 B
                               float4   DepthTransform; // +0x40
                               float2   DepthRange;     // +0x50
                               float    SplitDistance;  // +0x58, last field
                             };                          // stride 0x60
functions_shadow.fxh:32      StructuredBuffer<ShadowInformation> cShadowInformation : register(t1)
functions_shadow.fxh:12,23   MAX_SHADOW_DISTANCE_WS 500.0, SHADOW_CASCADE_OVERLAP_FACTOR 1.1
```

Decompiled and searched for `0x58`, `0x60`, `500`, `1.1`, `SplitDistance`:

| function | lines | hits |
|---|---:|---:|
| `141ea1380` (driver, §1) | 595 | 0 |
| `141eaa430` (callee) | 78 | 0 |
| `141eaa8b0` (callee) | 128 | 0 |
| `141f21090` (callee) | 164 | 0 |

**This rules out the partition builder as the writer.** The cascade split rule is therefore not
computed where the trapezoids are; it is filled into the `StructuredBuffer` by a separate uploader
that has not been located.

Next hops, in order of cost:

1. `fsearch` the aligned float constant `500.0` (and `454.545`, i.e. 500/1.1) and take `refs` on each
   hit — the writer must reference one of them if the last split is the max distance.
2. find the creation of a buffer of `4 * 0x60 = 384` bytes and walk back to its filler.
3. `dossier` the driver's caller (one level up) — the upload often happens right after the build.
