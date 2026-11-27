# ENGINE-SHADOWS — the SDSM shadow implementation

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Target: `Anno1800.exe` (image base `0x140000000`), Ghidra 12.2, project `ghproj_shadowwater`.
Shipped shader sources read out of the retail archive with `RdaConsole read`
(`data/shaders/fx/shadow.fx`, `data/shaders/include/constants_shadow.fxh`,
`functions_shadow.fxh`, `constants.fxh`, `constants_light.fxh`, `global.fxh`, `defines.fxh`).

This document is the reference the viewer's shadow term has to be built from. Every claim carries
an address or a shipped-file line. Anything I could not prove is in §10 and is not used below.

**Read this first if you read `RD3D-SHADOW-WATER.md` §2:** that pass got several `cbShadow`
offsets wrong because the field names were not available then. §6.1 below is the corrected layout,
taken from the shipped `constants_shadow.fxh` and cross-checked against the store instructions;
§7 lists every correction.

---

## 0. The one-paragraph version

Anno 1800 does **not** use a classic distance-cascaded shadow map. It renders **one**
2048×2048 `D32` shadow map (`RT_SHADOW_DEPTH`) and divides that single texture into 1–4
**screen-space partitions** (a 2×2 quadrant atlas). The split distances are **not** fixed
fractions of the camera far plane: a compute pass reads the depth buffer, takes the *visible*
view-space z range, and splits it **geometrically** (log distribution) between `min(z, ≥5 m)` and
`min(maxZ, 500 m)`. Each partition then gets its own **off-centre orthographic** projection fitted
to the light-space AABB of the pixels that fall into it. That is Sample Distribution Shadow Maps
(SDSM): the shadow resolution follows what is on screen, not a fixed 4-way cascade ladder.
Filtering is a hardware comparison sampler plus a **16-tap Poisson disc** with a cube-root area
bias, and partitions overlap by 10 % with blue-noise-dithered blending.

---

## 1. Object map and the functions that matter

| address | role | proof |
|---|---|---|
| `141e9da70` | `CShadowManager` ctor | `DAT_1462bc718 = param_1`; writes `+0x1e4/+0x1e8 = 0x800`, `+0x1ec = 4`, `+0x1f8 = 0x3e4ccccd`, `+0x1fc = 4` |
| `141e9df20` | `Init` — loads `constants_shadow.fxh` with `DECLARE_SHARED_TEXTURES`, creates `RT_DEPTH_AFTER_TRANSPARENT` | `FUN_141cf18f0(&v,0,"DECLARE_SHARED_TEXTURES")` |
| `141e9e3a0` | `Update` — partition-count state machine, uploads `cbShadow` (0x194 B) | see §2 |
| `141ea0830` | fills `cbShadow` (§6.1) from `+0x78` on: partition count switch + `cShadowSampleOffsets[16]` | `MULSS XMM0,dword ptr [0x14550e170]` / `MOVSS [RBX+0x128],XMM0` |
| `141ea5510` | partition builder for 4 configured partitions (picks 1–4 tiles from camera pitch) | §2.3 |
| `141ea1380` | partition builder for 1–3 partitions (`ComputeSampleDistributedMatrices`, named by `shadow.fx:226`) | §2.4 |
| `141ea2570` / `141ea0cd0` | builder for 5 / 0 partitions | switch in `141ea0830` |
| `141eaa100` | builds a partition's `ShadowMatrix` = light view × off-centre ortho, with half-texel offset | §4.3 |
| `141eaaf20` | light-space area metric used for the 3-partition tweak | §2.4 |
| `141e9f5f0` | cascade cull planes (`+0x660`, mask `+0x740`) | `RD3D-SHADOW-WATER.md` §2.4.4 |
| `141eaccd0` | sun-angle test: 4 configured → 3 or 2 partitions | §2.2 |
| `141e9ea20` / `141d12e10` | per-object partition mask / caster culling | `RD3D-SHADOW-WATER.md` §2.4.5 |
| `141dc1350` | pass `0x0d` `SDSM Screen-Space Analysis` — dispatches `shadow.fx` technique `CalculateShadowMatrices` | §3 |
| `141dc1d30` | pass `0x01` `Copy Depth After Transparent` | technique `CopyDepthAfterTransparent` |
| `141dad640` | shadow partition pass body (passes 4–7): UV rect → **viewport** on the shared map, uploads `cMtxShadowVP` | §4.4 |
| `141dad3f0` | enables the partition scopes for the partitions the vector actually contains | §2.5 |
| `141ea05d0` | creates `RT_SHADOW_DEPTH` at `+0x1e4 × +0x1e8` and stores it at `+0x220` | `FUN_14004f460(v,"RT_SHADOW_DEPTH",0xf)` |
| `141fb18e0` | light-space view matrix builder (eye/target/up + optional roll) | `RD3D-SHADOW-WATER.md` §2.5 |

`RT_SHADOW_DEPTH` is **one** texture: `141ea05d0` reads `+0x1e4/+0x1e8` (2048×2048) as its width
and height. It is the only shadow-map target creation I read in the shadow path; the
`cShadowPartitionDivision[4]` rects (shipped header, §7) are the divisions *of that one map*, and
the partition pass turns its rect into a viewport on it (§4.4).

---

## 2. Partition count — what decides it

### 2.1 Configured count (`+0x1ec`) → active count (`+0x204`)

`141e9e3a0` (`Update`), verbatim order:

```c
+0x210 = camera + 8;  +0x218 = light + 8;
if (!light || !+0x1e0 || !+0x18) return;              // shadows off
if (!DAT_1462d7748+0x388) +0x570 = (+0x550 - +0x548) / 0x5c;   // count cached from the vector
cfg = +0x1ec;  +0x550 = +0x548;                       // clear the vector
+0x200 = cfg;   +0x204 = 1;
if (DAT_1462da26d == 0) {
    switch (cfg) {
      case 0: +0x204 = 0; break;
      case 4: +0x204 = FUN_141eaccd0(this) ? 3 : 2; break;   // <-- default path
      case 3: +0x204 = 3; break;
      case 2: +0x204 = 2; break;
      case 5: +0x204 = 5; break;
      case 6: +0x204 = 4; break;
    }
} else { +0x200 = 0; +0x204 = 0; }
FUN_141ea0830(this);                                  // build the partitions + cbShadow
+0x208 = mask: 0|1→1, 2→2, 3→4, 4→0x10, 5→8
FUN_141e9f5f0(this, camera + 8);                      // cull planes
```

* ctor default `+0x1ec = 4` (`141e9da70`: `*(u32*)(p+0x1ec) = 6` then `= 4`), `+0x1fc = 4` (hard
  cap on partitions pushed into the vector).
* `SHADOW_MAP_CASCADE_COUNT` is the *shader* bound and is fixed at **4**
  (`functions_shadow.fxh:9`), independent of the runtime count.
* The sun test `141eaccd0` returns
  `clamp(1 - camera->+0x134 * 0.45f, 0, 1) < |dot(lightDir, cameraForward)|`
  (`DAT_14550d6c8 = 0.45f`), i.e. the default 4 configured partitions become **3** when the sun is
  near-perpendicular to the view axis and **2** otherwise.

### 2.2 `+0x204` is what the GPU sees

`141dc1350` (pass `0x0d`) gates on it literally:

```c
if (shadowmgr->vtbl[1]() && *(int*)((char*)DAT_1462bc718 + 0x204) == 4 && effect->+0x151 && ...)
```

So the SDSM analysis technique only runs when the active count is **4** — and the only configured
value that maps to 4 is `+0x1ec == 6` (or the debug override `DAT_1462da268`). With the shipped
default (4 configured → 2 or 3 active) the per-partition matrices and split distances come from the
CPU builders `141ea1380`, not from the compute pass. Both paths write the same structures
(`+0x238` matrices, `cShadowPartitionDivision`, `ShadowInformation`).

### 2.3 The 4-partition builder picks its own tile count (`141ea5510`)

Before pushing partitions it computes a count from how far the camera looks down:

```c
far-centroid direction d = normalize(avg(camera far corners 1..3) - camera pos)
t   = max(cameraForward.z, d.z)                       // camera+0x34 = forward.z
t   = clamp((t + 1.0f) / 1.3f, 0.0f, 1.0f)            // 0x14550d8c8 = 1.3
t   = powf(t, 2.0f)                                   // 0x14550da48 = 2.0
n   = (int)ceilf(t / 0.2f)                            // +0x1f8 = 0.2
n   = clamp(n, 1, +0x1fc /*4*/)
if (DAT_1462da268)          n = DAT_1462da268;        // debug override
if (renderer18->+0xb8)      n = +0x1fc;               // force the configured count
```

`FUN_14499c1dc` is `ceilf` (verified: `abs<1 → 1`, else truncate + 1) and `FUN_1443fe4c0` is
`powf`. So: looking down → 4 tiles, horizontal → 3, looking up → 1–2.

### 2.4 The 1–3 partition builder (`141ea1380`)

`FUN_141eab130` (frustum/light bounds) → `FUN_141ea5ce0` (1–2 partitions) or `FUN_141ea82a0`
(3 partitions) → `FUN_141ea9640` per partition → `FUN_141eaa100` writes the matrix at
`+0x238 + i*0x40` → `FUN_141ea5470` pushes the vector entry.

For 3 partitions it also computes a light-space area ratio and clamps it:

```c
a[i] = FUN_141eaaf20(partition i)          // (maxSide - minSide) * dot(...) * 0.5 + minSide*dot
a[0] /= (a[2] + a[0]);  a[1] /= (a[3] + a[1]);
clamp each to [DAT_14550d614, DAT_14550d7ac] = [0.25f, 0.75f]
```

This is the "hand-tweaking" the shader comment describes (`shadow.fx:224-231`): partition 0 gets
half the map, so partition 1 is shortened (`splitDistanceVS *= 0.6667`) to give it back some
world-space resolution.

### 2.5 How many partitions the frame actually uses

`+0x204` is the *requested* count; the vector is the *actual* one. `141dad3f0` walks the vector
and enables the matching pass scopes:

```c
n = (+0x550 - +0x548) / 0x5c;
for (i = 0; i < n; i++) {
    mask = *(int*)(+0x560 + i*4);            // 0x10, 0x20, 0x40 or 0x2000
    idx  = {0x10:4, 0x20:5, 0x40:6, 0x2000:7}[mask];
    cascadeCtx = *(DAT_1462d7748 + 0x348) + idx*8;
    ...  // enable that scope
}
+0x160 = 0;
```

So the mask value *is* the pass index: partition 0 → pass 4, 1 → 5, 2 → 6, 3 → 7.
`cUsedShadowPartitions` (the shader's count) is the vector length, capped at
`SHADOW_MAP_CASCADE_COUNT = 4`.

---

## 3. The split rule (this is the part that matters)

From the shipped `shadow.fx`, technique `CalculateShadowMatrices` — five compute passes, which is
exactly the five dispatches in `141dc1350` (`RD3D-SHADOW-WATER.md` §2.2):

| pass | shader | dispatch (from `141dc1350`) |
|---|---|---|
| p0 | `csClearZReduction` `[1,1,1]` | `1,1,1` |
| p1 | `csReduceZ` `[16,16,1]` | `(w>>7)+1, (h>>7)+1, 1` (128 px tiles) |
| p2 | `csCalculateSplits` `[SHADOW_MAP_CASCADE_COUNT,1,1]` | `1,1,1` |
| p3 | `csReduceLightBounds` `[16,16,1]` | `(w>>7)+1, (h>>7)+1, 1` |
| p4 | `csCalculateShadowMatrices` `[SHADOW_MAP_CASCADE_COUNT,1,1]` | `1,1,1` |

### 3.1 View-space z range from the depth buffer (`csReduceZ`)

```hlsl
minZ = cProjDesc.y; maxZ = cProjDesc.x;                  // far, near
for each 128×128 tile, every pixel:
    depthPS = SampleDepth(pixel)                          // 3 of 4 pixels from this frame's depth,
                                                          // the 4th from last frame's depth-after-transparent
    if (depthPS == 0 || depthPS >= 0.9999999) continue;    // sky / nothing
    posVS   = MUL(float4(screenCoords, depthPS, 1), cMtxProjInv);
    depthVS = posVS.z / posVS.w;
    minZ = min(minZ, depthVS);  maxZ = max(maxZ, depthVS);
InterlockedMin(cZBoundsOut[0].MinZVS, ...); InterlockedMax(...MaxZVS, ...);
```

`SampleDepth` (`shadow.fx:67-84`) fetches the **half-res** `cDepthTexAfterTransparent` when
`(x&1) && (y&1)` — every 4th pixel — so rivers/ghosts/transparencies participate in the analysis.

### 3.2 The split (`csCalculateSplits`)

```hlsl
minZ = asfloat(cZBoundsOut[0].MinZVS);
maxZ = asfloat(cZBoundsOut[0].MaxZVS);
minZ = max(minZ, 5.0);                    // shadow.fx:219  (literal)
maxZ = min(maxZ, MAX_SHADOW_DISTANCE_WS); // = 500.0 (functions_shadow.fxh:12)

ratio = maxZ / minZ;
power = (partition + 1) / (float)cUsedShadowPartitions;
splitDistanceVS = minZ * pow(ratio, power);          // geometric / logarithmic

if (cUsedShadowPartitions == 3 && partition == 1) splitDistanceVS *= 0.6667;   // shadow.fx:230
if (partition + 1 < cUsedShadowPartitions)
    splitDistanceVS = lerp(splitDistanceVS, cShadowInfoLastFrame[partition].SplitDistance,
                           cLastFrameBlend);         // temporal stabilisation
cShadowInformationUAV[partition].SplitDistance = splitDistanceVS;
```

So for N partitions the splits are `minZ * (maxZ/minZ)^((i+1)/N)`, `i = 0..N-1` — a pure
geometric series over the **visible** depth range. The last partition's split is the whole
range (it is not blended, `shadow.fx:235-236`).

### 3.3 Per-pixel partition choice and the overlap

`functions_shadow.fxh:232-324` (`GetCascadedShadowTexCoord`):

```hlsl
positionVS = MUL(positionWS, cMtxView);
i = SHADOW_MAP_CASCADE_COUNT;
for (j = N-1; j >= 0; --j) if (positionVS.z < cShadowInformation[j].SplitDistance) i = j;
// soft blending (SHADER_QUALITY >= 1):
if (i > 0) {
    splitStartVS = cShadowInformation[i-1].SplitDistance;
    splitEndVS   = splitStartVS * SHADOW_CASCADE_OVERLAP_FACTOR;   // 1.1
    if (positionVS.z < splitEndVS) {
        d = LinearStep(splitStartVS, splitEndVS, positionVS.z);
        if (d < blueNoise(screenPos % BLUE_NOISE_TEX_SIZE)) --i;   // dithered pick
    }
}
if (i >= cUsedShadowPartitions || (cRenderPassHints & RPH_DISABLE_SHADOW_SAMPLING)) return 1.0;
```

`SHADOW_CASCADE_OVERLAP_FACTOR = 1.1` and `MAX_SHADOW_DISTANCE_WS = 500.0`
(`functions_shadow.fxh:23,12`). The overlap is why the analysis inserts a pixel into *two*
partitions near a boundary (`InsertPositionToAnalysis`, `shadow.fx:289-299`), and why the GPU
cullers must respect it too (comment at `functions_shadow.fxh:21`).

**Beyond the last split there are no shadows at all** (`return 1.0`).

---

## 4. Projection

### 4.1 Light view matrix

`141fb18e0(out, eye, target, up, roll)`: `fwd = normalize(target-eye)`,
`right = normalize(cross(fwd, up))`, `up2 = normalize(cross(right, fwd))`,
`out = [right, up2, fwd, -dot(eye, axis)]` column-major, with an optional roll rotation about
`fwd`. The caller in `141ea5510` passes `eye = light+4`, `target = eye + light+0x10..0x18`, and
`up = (1,0,0)` when `light.x == 0 && light.y == 0`, else `(0,1,0)`.

### 4.2 Off-centre orthographic projection (`csCalculateShadowMatrices`)

```hlsl
zOffset = 10.0;                                            // shadow.fx:433
minX..maxY = cZBoundsOut[0].Min{X,Y}/Max{X,Y}[groupIndex]; // light-space AABB of the partition's pixels
minZ = MinZ[groupIndex] - zOffset;
maxZ = MaxZ[groupIndex] + zOffset;
width = maxX - minX;  height = maxY - minY;
translationX = -((maxX + minX) / width);
translationY = -((maxY + minY) / height);
const float shadowNearPlane = 1.0;
const float shadowFarPlane  = 800.0;
shadowProjMatrix[0] = float4(2.0 / width, 0.0, 0.0, 0.0);
shadowProjMatrix[1] = float4(0.0, 2.0 / height, 0.0, 0.0);
shadowProjMatrix[2] = float4(0.0, 0.0, 1.0 / (shadowFarPlane - shadowNearPlane), 0.0);
shadowProjMatrix[3] = float4(translationX, translationY,
                             shadowNearPlane / (shadowNearPlane - shadowFarPlane), 1.0);
cShadowInformationUAV[groupIndex].ShadowMatrix = MUL(cMtxLightView, shadowProjMatrix);
cShadowInformationUAV[groupIndex].DepthRange     = float2(minZ, maxZ);
cShadowInformationUAV[groupIndex].DepthTransform = float4(cMtxLightView[0].z, cMtxLightView[1].z,
                                                          cMtxLightView[2].z, cMtxLightView[3].z);
cShadowInformationUAV[groupIndex].MinLS = float3(minX, minY, minZ);
cShadowInformationUAV[groupIndex].MaxLS = float3(maxX, maxY, maxZ);
```

Notes that matter:

* The AABB is the **light-space AABB of the visible pixels** in that partition (`csReduceLightBounds`
  transforms each pixel to world → light space; for sky pixels it intersects the camera ray with
  the **ground plane** `y = 0` and analyses the water-level point instead, `shadow.fx:246-390`).
  The z bounds are floored/ceiled to integers before the ±10 padding.
* The ortho's z mapping is **fixed** (`1/799`, i.e. light-space z ∈ [1,800] → [0,1]). The
  *comparison* value, however, is renormalised over the partition's own `DepthRange`
  (`LinearStep(depthRange.x, depthRange.y, depthLS)`, `functions_shadow.fxh:315`), and the
  partition pass writes exactly that value (`vsObj2Shadow`, `functions_shadow.fxh:389-394`), so
  writer and receiver agree and the depth resolution follows the visible range.
* `DepthTransform` is the light-view matrix's z row: `dot(DepthTransform, positionWS)` is the
  light-space z, cheaper than a full matrix multiply.

### 4.3 Half-texel snap and atlas division on the CPU path (`141eaa100`)

The CPU builder produces the same matrix with a half-texel offset:

```c
w = target->+0x50, h = target->+0x54;                 // 2048 × 2048 (the whole map)
sx = 0.5f / (float)w + 0.5f;  sy = 0.5f / (float)h + 0.5f;   // or 0.5f when there is no target
M2 = S * M1,  S = [[0.5,0,0,sx],[0,-0.5,0,sy],[0,0,1,0],[0,0,0,1]]
```

i.e. light view → [-1,1] → [0,1] with the y flip and a half-texel offset, which is what stops the
shadow edges from crawling when the camera moves. The matrix is stored at `+0x238 + i*0x40`
(9 slots, all seeded with the identity at `0x145e64e90`, verified 4×4 identity) and copied into the
vector entry by `141ea5510` / `141ea5470`.

### 4.4 Rect → viewport (`141dad640`)

The partition pass converts its vector entry's UV rect to a **texel viewport** of the shared map:

```c
entry  = vector + (+0x160 /*partition index*/) * 0x5c;
x0     = (int)(mapWidth  * entry[0]);
y0     = (int)(mapHeight * entry[1]);
x1     = (int)(mapWidth  * entry[2]);
y1     = (int)(mapHeight * entry[3]);
box    = {x0, y0, x1, y1, 0.0f, 1.0f};    // min/max box + depth range; see §10.3
FUN_141db3080(RT_SHADOW_DEPTH, partition == 0 ? 0 : 6);   // select that viewport
cMtxShadowVP = entry[7..0x16];                            // the 4×4 at +0x1c of the entry
```

### 4.5 The division tables

Fixed `[0,1]²` rectangles, in `.rdata` for 1 and 2 partitions and computed for 3 and 4:

| partitions | rects | source |
|---:|---|---|
| 1 | `{0,1, 0,1}` | `0x14550f3d0` = `{0.0, 1.0, 0.0, 1.0}` |
| 2 | `{0,0.5, 0,1}`, `{0.5,1, 0,1}` | `0x14550f390`, `0x14550f3e0` |
| 3 | `{0,0.5, 0,1}`, `{0.5,1, 0,0.5}`, `{0.5,1, 0.5,1}` | computed in `141ea5510`, `uVar9==3` |
| 4 | the four quadrants of `[0,1]²` | computed in `141ea5510`, else-branch (`fVar10 = 0.5`, `0x14550d700`) |

Areas: 1 → 1.0, 2 → 0.5 each, 3 → 0.5 / 0.25 / 0.25, 4 → 0.25 each. Partition 0 always takes half
the map in the 3-partition case, which is the "extra wide shadow map region" of `shadow.fx:225`.

---

## 5. Filtering

`SampleShadowmap` (`functions_shadow.fxh:36-123`), `HARDWARESHADOW_ENABLED` and
`SOFTSHADOWS_ENABLED` are both defined at the top of the file (lines 5-6):

```hlsl
weight = 1.0 / sampleCount;
shadow  = SAMPLETEXTURE2D_CMP(cShadowMap, cLinearClampCmpSampler, float4(uv, distanceToLight, 0));
for (i = 0; i < sampleCount - 1; i++) {
    float2 offset = cShadowSampleOffsets[i].xy * filterRadius;
    if (useSampleAngle) { rotate offset by (rotCos, rotSin); }
    shadow += SAMPLETEXTURE2D_CMP(cShadowMap, cLinearClampCmpSampler, float4(uv + offset, d, 0));
}
shadow *= weight;
```

* **Hardware comparison sampler with linear filtering** — a 2×2 PCF per tap, plus up to 15
  additional Poisson taps. The offsets are pre-divided by the map resolution on the CPU (§6), so
  `filterRadius` is expressed in texels of the full 2048² map.
* **Depth bias** (`GetCascadedShadowTexCoord`, `functions_shadow.fxh:303-316`):
  ```hlsl
  depthLS   = dot(DepthTransform, positionWS);
  avgLength = (MaxLS.x - MinLS.x + MaxLS.y - MinLS.y) * 0.5;
  zBias     = 0.0004 * pow(avgLength, 1.0/3.0);          // cube root: texel area → bias
  distanceToLight = LinearStep(DepthRange.x, DepthRange.y, depthLS) - zBias;
  ```
* **Normal-offset bias** (`vsObj2ShadowNormalOffsetBias*`, `functions_shadow.fxh:450-462`):
  ```hlsl
  slopeScale = pow(saturate(1 - dot(normalWS, -cLgtDirection.xyz)), 3) * 7.5;
  positionWS.xyz += cLgtDirection.xyz * slopeScale * normalOffsetScale;
  ```
  (GDC 2011 normal-offset shadows; `maxScaling = 7.5` is a literal.)
* **Soft partition blending** is dithered, not blended: `SHADOW_CASCADE_OVERLAP_FACTOR = 1.1` and a
  blue-noise threshold (§3.3).
* **Cloud shadows** are multiplied into the result: `min(shadow, cloudShadow)`
  (`GetShadow`, `functions_shadow.fxh:196-220`), with `cCloudShadows = (scale, speed, density,
  intensity)` and `cCloudShadowsDeltas` animated on the CPU (§6.3).
* `SF_VARIANCE` switches the depth target to a 2-moment VSM (`psObj2Shadow`,
  `functions_shadow.fxh:475-490`); the shipped `shadow.fx` does not define it.

---

## 6. Constant meanings

### 6.1 `cbShadow` — `register(b3)`, **0x194 bytes** (shipped `constants_shadow.fxh:16-31`)

| cb off | type | name | meaning |
|---:|---|---|---|
| `0x000` | `uint` | `cUsedShadowPartitions` | partitions actually used this frame |
| `0x004` | `float` | `cPadding__` | — |
| `0x008` | `float2` | `cShadowMapSize` | width/height of the shadow map (all partitions), 2048×2048 |
| `0x010` | `float4` | `cVecShadowVPDP` | light-space depth plane, positive depth ∈ [0,1] |
| `0x020` | `float4` | `cVecShadowVPDN` | same plane, OpenGL-style negative depth |
| `0x030` | `float4[16]` | `cShadowSampleOffsets` | Poisson-disc offsets in (-1,1) |
| `0x130` | `float4[4]` | `cShadowPartitionDivision` | per partition `(xMin, yMin, width, height)` of the map division, in (0,1) |
| `0x170` | `float4` | `cCloudShadows` | `x=scale, y=speed, z=density, w=intensity` |
| `0x180` | `float4` | `cCloudShadowsDeltas` | `xy=delta1, zw=delta2` |
| `0x190` | `float` | `cInvertCloudShadows` | 1.0 normal, 0.0 inverted |

Total `0x194` = the `Map(cb, +0x48, 0x194)` upload in `141e9e3a0`. `dot(cVecShadowVPDN, positionWS)`
is the raw distance to light before the `DepthRange` renormalisation
(`functions_shadow.fxh:382,402,422`).

`141ea0830` fills `0x030..0x130` (the 16 Poisson rows, each `{x/2048, y/2048, 0, 0}`) and zeroes
`0x130..0x170`; `141e9e3a0` fills `0x170..0x190` (cloud scale/speed/density/intensity from
`dbg+0x878..0x884`, the two scroll deltas, and `cInvertCloudShadows` = 1.0 or 0.0 from
`dbg+0x874`). The writers of `0x000..0x030` were not located (§10.1).

### 6.2 `cbShadowPartition` — `register(b7)` (shipped `constants_shadow.fxh:36-41`)

| off | type | name | meaning |
|---:|---|---|---|
| `0x00` | `float4x4` | `cMtxShadowVP` | the partition's view-projection; written from the vector entry in `141dad640` |
| `0x40` | `float2` | `cShadowPartitionRecSize` | reciprocal partition width/height (shadow-map rendering only) |
| `0x48` | `uint` | `cCurrentCascade` | the partition being rendered |

### 6.3 `cbShadowSDSM` — 0x54 bytes, `141dc1350` uploads it from `this+0x58`

| off | type | name | meaning |
|---:|---|---|---|
| `0x00` | `float4` | `cDepthViewport` | `xy` unused, `z/w` = depth-buffer width/height after render scale |
| `0x10` | `float4x4` | `cMtxLightView` | light view matrix from `141fb18e0` |
| `0x50` | `float` | `cLastFrameBlend` | temporal blend weight; **0 disables** blending |

`cLastFrameBlend` is the value `RD3D-SHADOW-WATER.md` §2.6 called "SDSM bias". `141dc1350`
computes it as (`param_1+0xa8`, immediately before the 0x54-byte upload):

```c
dist = |cameraPos - viewEntry[0..2]|;                    // viewEntry = pfVar23, 13 floats per view
a    = clamp((dist - 2.0f) * -0.5f, 0.0f, 1.0f);         // 2.0f is the literal (0x14550da48)
b    = clamp((clamp(dot(viewEntry[10..12], cameraForward), 0, 1) - 0.8f) / 0.2f, 0.0f, 1.0f);
cLastFrameBlend = a * b * 0.9f;                          // 0.9f = 0x14550d7fc
```

i.e. it fades the temporal blend out when the camera jumps or turns sharply — matching the shader
comment "blending is disabled when sudden camera changes occur" (`shadow.fx:234`). The constants
are `2.0f`, `0.8f`, `0.2f`, `0.9f`; `RD3D-SHADOW-WATER.md` printed `1.96f` for the first of them,
which is wrong (the address it cited, `0x14550da48`, holds `0x40000000` = 2.0).

### 6.4 `ShadowInformation` — `StructuredBuffer` `t1` (`constants_shadow.fxh:45-54`)

| field | type | meaning |
|---|---|---|
| `ShadowMatrix` | `float4x4` | world → this partition's projection space |
| `DepthTransform` | `float4` | world → light-space z (`cMtxLightView`'s 3rd column) |
| `MinLS` | `float3` | partition AABB in light space, from the depth buffer |
| `MaxLS` | `float3` | ditto |
| `DepthRange` | `float2` | partition min/max z in light space |
| `SplitDistance` | `float` | **view-space z where this partition ends** |
| `Padding` | `float3` | — |

Byte offsets inside the struct are not given: the field *order* is the shipped declaration, but
whether the two `float3`s pack to 12 bytes (structured-buffer rules) or 16 (constant-buffer rules)
was not verified, and nothing in this document depends on it.

### 6.5 `ShadowZBounds` — `RWStructuredBuffer` `cZBoundsOut`

```hlsl
struct ShadowZBounds {           // shadow.fx:22-35
    uint MinZVS, MaxZVS;         // visible view-space z range
    uint2 Padding;
    int MinX[4], MaxX[4], MinY[4], MaxY[4], MinZ[4], MaxZ[4];   // per partition, light space
};
```

### 6.6 `cbPerFrame` — `register(b0)`, the AO/occlusion fields

The brief's `cSunAO`/`cAOIntensity`/`cSOIntensity`/`cDepthBiasFactor` are **not** shadow-map
constants; they are the screen-space occlusion controls in `constants.fxh:99-105`:

| name | shipped comment |
|---|---|
| `cSunAO` | "Determines how much ambient occlusion should be applied to sun lighting" |
| `cAOIntensity` | "Ambient occlusion intensity" |
| `cSOIntensity` | "Specular/reflection occlusion intensity" |
| `cDepthBiasFactor` | (no comment; sits under "First Person Mode Tweaks") |

They scale the SSAO term applied to sun lighting — i.e. they are applied *after* the shadow term,
and a viewer without SSAO must not invent values for them.

### 6.7 Defines and literals

| name | value | source |
|---|---:|---|
| `SHADOW_MAP_CASCADE_COUNT` | 4 | `functions_shadow.fxh:9` (must match `ShadowTypes.h`); the `shadow.fx` define of the same name is registered with default 4 in `141da1ba0` |
| `MAX_SHADOW_DISTANCE_WS` | 500.0 | `functions_shadow.fxh:12` |
| `SHADOW_CASCADE_OVERLAP_FACTOR` | 1.1 | `functions_shadow.fxh:23` (`SHADER_QUALITY >= 1`) |
| `Z_REDUCTION_THREADGROUP_DIM` | 16 | `0x1451fd490` (verified) |
| `Z_REDUCTION_THREADGROUP_SIZE` | 256 | `0x1451fd488` |
| `Z_REDUCTION_TILE_SIZE` | 128 | `0x1451fd48c` |
| `SDSM_LIGHTSPACE_ARRAY_SIZE` | 1024 | `0x1451fd484` |
| `NUM_GRID_HIGHLIGHT_CONSTANTS` | 5 | literal in `141da1ba0` |
| min view-space z clamp | 5.0 | `shadow.fx:219` |
| 3-partition split tweak | 0.6667 | `shadow.fx:230` |
| AABB z padding | 10.0 | `shadow.fx:433` |
| shadow near / far | 1.0 / 800.0 | `shadow.fx:449-450` |
| depth bias | `0.0004 * cbrt(avgLength)` | `functions_shadow.fxh:312` |
| normal-offset max scale | 7.5 | `functions_shadow.fxh:452` |
| shadow map size | 2048 × 2048 | `141e9da70`: `+0x1e4/+0x1e8 = 0x800` (first 0x600) |
| partition cap | 4 | `141e9da70`: `+0x1fc = 4` |
| pitch → count divisor | 1.3 | `0x14550d8c8` (verified) |
| pitch → count exponent | 2.0 | `0x14550da48` (verified) |
| count quantiser | 0.2 | `141e9da70`: `+0x1f8 = 0x3e4ccccd` |
| sun test factor | 0.45 | `0x14550d6c8` |
| rect clamp (3-partition) | 0.25 / 0.75 | `0x14550d614`, `0x14550d7ac` (verified) |
| cloud scroll rates | 0.02 / 0.015 / 0.005 / 0.02 | `141e9e3a0` (see below) |
| identity matrix seed | 4×4 identity | `0x145e64e90` (dumped) |

Cloud-shadow animation (`141e9e3a0`), per frame:

```c
s  = (dt_ms / 1000.0) * dbg[0x87c] * DAT_1462bc7c8[0x28];
sx = s * DAT_1462bc7c8[0x30];   sy = s * DAT_1462bc7c8[0x2c];
+0x650 += sx*0.02;  +0x654 += sy*0.015;  +0x658 += sx*0.005;  +0x65c += sy*0.02;
each = frac(each);  +0x1c8..+0x1d4 = same;      // → cbShadow 0x180 cCloudShadowsDeltas
```

(`RD3D-SHADOW-WATER.md` §2.4.2 called these "texel snap scales" — they are the cloud-shadow scroll
rates; the half-texel snap is the CPU matrix offset in §4.3.)

### 6.8 The 16 Poisson offsets (`cShadowSampleOffsets`), exact values

Read out of `0x14550e0f8..0x14550e190` via the stores in `141ea0830` (object `+0x78 + i*0x10`,
i.e. `cbShadow + 0x30 + i*0x10`). Each row is `{(x/2048), (y/2048), 0, 0}`; the table below is the
undivided `(x, y)`, all inside the unit disc (max radius 0.9919), as the header claims.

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

Row/constant provenance (x-constant, y-constant): `(e0f8,e118) (e17c,e0a0) (e158,d6d4)
(e0d0,d758) (d830,e0c8) (d6ec,e130) (d71c,d7b0) (d5f4,e188) (d714,d550) (d7f8,d69c) (e0f4,e190)
(e170,e14c) (e148,e110) (e164,d748) (d5d0,d628) (d840,e0e8)`, all `0x14550xxxx`. Two of these were
confirmed instruction-by-instruction (`MULSS XMM0,[0x14550e170]` → `MOVSS [RBX+0x128],XMM0`;
`MULSS XMM1,[0x14550e14c]` → `MOVSS [RBX+0x12c],XMM1`), which fixes row 11 at `+0x128/+0x12c`.

The header calls them "Poisson-disc distributed". Measured on the recovered values: all radii ≤
0.9919 (unit disc ✓) but the minimum pairwise distance is **0.112** (rows 0 and 15, which are nearly
adjacent), against ≈0.27 for 16 uniform-random points and more for a real disc distribution. So
they are *not* a textbook Poisson set — copy the numbers, not the name.

---

## 7. Corrections to `RD3D-SHADOW-WATER.md`

| what that pass said | what the binary and the shipped headers say |
|---|---|
| `cbShadow+0x170` = 4 shadow-quality floats, defaults `{0,0,1e-4,0}` | `0x170` = `cCloudShadows` `(scale, speed, density, intensity)`; the `{0,0,1e-4,0}` default from `0x14550e590` means cloud shadows off |
| `cbShadow+0x180` = light-space texel-snap offset | `0x180` = `cCloudShadowsDeltas` (the animated cloud scroll) |
| `cbShadow+0x190` = shadow enable (1.0/0.0) | `0x190` = `cInvertCloudShadows` |
| per-cascade rows at `cbShadow+0x78 + i*0x10` | the rows are `cShadowSampleOffsets` at `cbShadow+0x30 + i*0x10` (object `+0x78`) |
| cascade vector stride `0x30` | stride **`0x5c`** (23 floats: rect 4 + extents 2 + pad 1 + matrix 16) |
| `shadowmgr+0x220` = "current cascade object" | `+0x220` = the single `RT_SHADOW_DEPTH` target (2048²), created by `141ea05d0` |
| `141dc1350` `cbShadowSDSM+0x50` = `sdsmBias` | `cLastFrameBlend` (temporal blend weight) |
| `141ea0830` "purpose not characterised" | it is the partition builder: count switch + the 16 Poisson rows + zeroing `cShadowPartitionDivision` |
| split scheme "only known through cbShadow" | the split rule is in the shipped `shadow.fx` (§3.2) |

The 9 identity matrices at `+0x238` are *not* assumed identity any more: the seed block
`0x145e64e90` was dumped and is a 4×4 identity, and `141ea5510`/`141ea1380` overwrite the first N
with real matrices via `141eaa100`.

---

## 8. The viewer change — single partition first

`src/IslandEditor.Viewer/Rendering/Dx12Viewer.cs` today: one forward pass, 44 root constants at `b0`
(`Camera`), one SRV table (`t0..t2`), one static sampler, a `D32_Float` depth buffer, and
`shade = ambientShare + diffuseShare * max(N.L, 0)` (`PSMain`, line 98-101; `PropPS`, line 183-185).
There is no shadow term anywhere — that is the gap this section closes.

### 8.1 What to add (minimum that is still the engine's algorithm)

1. **Shadow map resource.** One `D32_Float` texture, **2048×2048**
   (`141e9da70`: `+0x1e4/+0x1e8 = 0x800`), plus a DSV. With one partition the division rect is
   `{0,1,0,1}` (`0x14550f3d0`), so the viewport is the whole map — no atlas logic needed yet.
2. **Light-space view matrix.** Port `141fb18e0`: `fwd = normalize(target-eye)` with
   `eye = light position`, `target = eye + lightDirection`; `right = normalize(cross(fwd, up))`,
   `up2 = normalize(cross(right, fwd))`, translation `-dot(eye, axis)`. Up selection:
   `(1,0,0)` if `lightDir.x == 0 && lightDir.y == 0`, else `(0,1,0)`. `lightDirection` already
   exists (`_lightDirection`, negated `<LightDirection>` from the ambient document).
3. **Off-centre ortho** exactly as §4.2: fit to the light-space AABB of the visible scene, `zOffset
   = 10.0`, `near = 1.0`, `far = 800.0`, `2/width`, `2/height`, `1/799`, `near/(near-far)`.
   For the first version the AABB can come from the terrain chunk bounds already resident in
   `_resident` (and the prop instances) transformed into light space — the engine's AABB is the
   *visible-pixel* AABB, which needs the depth buffer; using the drawn-geometry bounds is a
   documented approximation (§8.2).
4. **Depth-only shadow pass** before the main pass: same vertex buffers, a new PSO with
   `RenderTargetFormats = []`, `DepthStencilFormat = D32_Float`, `DepthStencilState` writing depth,
   and the viewer's existing rasterizer state (back-face culling) to start with — the engine's
   per-partition rasterizer state was not read. Terrain and props both cast; water does not (the
   engine's 7 partition sub-passes are Terrain/CutOut/Cloth/Physics/Ghost/Model/Props).
5. **Receiver term.** In `PSMain`/`PropPS`, after the existing `N.L`:
   ```hlsl
   float4 posLS = mul(float4(worldPos, 1), cMtxShadowVP);
   float3 ndc   = posLS.xyz / posLS.w;
   float2 uv    = ndc.xy * float2(0.5, -0.5) + 0.5;      // y flip, [-1,1] → [0,1]
   if (any(uv < 0) || any(uv > 1)) shadow = 1;           // outside the map → lit
   else {
       float d = ndc.z - zBias;                          // D32: the ortho's own [0,1] depth
       shadow  = 1.0 / 16.0 * cmp(cShadowMap, uv, d);
       for (i = 0; i < 15; i++)
           shadow += 1.0 / 16.0 * cmp(cShadowMap, uv + kPoisson[i] / 2048.0, d);
   }
   ```
   `zBias` needs converting, because the engine's bias is expressed in *renormalised* depth units
   (§4.2, §5) while the viewer compares against the ortho's raw `[0,1]` depth (scale `1/799`):
   ```hlsl
   float zBias = 0.0004 * pow(avgLength, 1.0/3.0) * (cDepthRange.y - cDepthRange.x) / 799.0;
   ```
   Multiply the **diffuse** term only:
   `shade = ambientShare + diffuseShare * ndl * shadow;` — that is where the engine applies it
   (`cSunAO` is the separate SSAO-on-sun factor, §6.6, and is *not* the shadow term).
   `PSMain` already has a world position (`input.world`, line 65/75); `PropPS` does **not** — its
   `PropOutput` carries only `SV_Position`, normal and uv, so it needs a `world` field added
   (the `world` matrix is already a constant, line 139).
6. **Constants.** The root signature already uses 44 dwords at `b0`; add a second root parameter
   (`RootConstants(0, 0, 28)`, `b1`) with
   `cMtxShadowVP[16] | cShadowMapSize[2] | cDepthRange[2] | MinLS.xy[2] | MaxLS.xy[2] |
   cShadowPartitionDivision[4]` = 28 dwords. The 16 Poisson taps are compile-time constants in the
   engine too, so put them in HLSL as a `static const float2 kPoisson[15]` and keep the §6.8 table
   as their provenance.
7. **Sampler.** A comparison sampler (`ComparisonFunc.LessEqual`, `Filter.ComparisonMinMagMipLinear`,
   `TextureAddressMode.Clamp`) — the engine uses `cLinearClampCmpSampler`
   (`functions_shadow.fxh:58`).

### 8.2 Deliberate deviations for the first version (must be printed as `RenderOmission`)

* **One partition, no split.** `cUsedShadowPartitions = 1`, `SplitDistance = +inf` (or 500 m, which
  is `MAX_SHADOW_DISTANCE_WS`), division `{0,1,0,1}`. The engine's split rule (§3.2) only becomes
  visible once there are ≥2 partitions.
* **CPU AABB instead of the depth-buffer AABB.** The engine fits the ortho to what is *visible*
  (`csReduceLightBounds`), including the ground-plane intersection for sky pixels. Using the drawn
  geometry bounds gives the same projection when the camera sees only terrain, and a slightly
  larger (softer) map when it sees a lot of sky.
* **No `DepthRange` renormalisation.** The engine stores `LinearStep(minZ, maxZ, lightZ)` in the
  map so a 16-bit-ish target keeps precision; the viewer's target is `D32_Float`, so the ortho's
  own `[0,1]` depth is used for both writing and comparison — and the bias has to be rescaled by
  `(maxZ - minZ) / 799` (see §8.1 item 5). `DepthRange` stays in the constant block so the port
  does not have to change again when the renormalisation is added.
* **No temporal blend, no dithered partition overlap, no cloud shadows, no SSAO.**
  `cLastFrameBlend` is a real engine mechanism (§6.3); the viewer has no history buffer, so it is 0.
* **Bias values are the engine's** (`0.0004 * cbrt(avgLength)`, normal-offset `7.5` slope scale) and
  must not be re-tuned silently: if a different value is used, it is a viewer constant and gets a
  `RenderOmission` line like every other visual constant (AGENTS.md).

### 8.3 Verification

The whole-population gates (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`) run after the change: the all-island
reader audit, `--dump-props` over the full island list, one headless frame per island, one render per
world size. A shadow-on/off screenshot pair on
`colony03_a01_01` is the check that the projection and the bias are sane: hard acne means the
bias or the `zOffset` is wrong, peter-panning means the normal-offset term is too large.

---

## 9. Pipeline order (as the renderer drives it)

```
CShadowManager::Update            141e9e3a0   count (+0x204), partition vector, cbShadow 0x194 B
  ├─ 141eaccd0  sun test           4 → 3 or 2
  ├─ 141ea0830  builder dispatch   → 141ea0cd0 / 141ea1380 / 141ea5510 / 141ea2570
  │                                → 16 Poisson rows + zeroed cShadowPartitionDivision
  ├─ 141e9f5f0  cull planes        +0x660, mask +0x740
  └─ cloud-delta animation         → cbShadow 0x180
Renderer<0x18>::Reset             141da2280   swaps ShadowInfo0 / ShadowInfo1
pass 0x0d  SDSM analysis          141dc1350   5 dispatches, only when +0x204 == 4
pass 0x01  Copy Depth             141dc1d30   16×16 groups, half-res copy
passes 4..7  partitions           141dad640   rect → viewport, cMtxShadowVP, 7 sub-passes each
```

---

## 10. NOT FOUND / limits of this pass

1. **Writers of `cbShadow+0x000..0x030`** (`cUsedShadowPartitions`, `cShadowMapSize`,
   `cVecShadowVPDP`, `cVecShadowVPDN`). Not in `141e9da70` (which zeroes `+0x18..+0x1e0`), not in
   `141e9e3a0`, not in `141ea0830`, not in `141ea05d0`. Their *meaning* is certain (shipped header);
   the store sites are not.
2. **`SplitDistance` for the 2- and 3-partition CPU path.** `csCalculateSplits` runs only when
   `+0x204 == 4`. The CPU builders write the vector entry (rect + matrix) but the entry is exactly
   23 floats and has no `SplitDistance` field, so the 2/3-partition path fills the
   `ShadowInformation` buffer somewhere that was not located. Consequence for the viewer: none —
   one partition needs no split.
3. **Exact member order of the viewport struct in `141dad640`.** The decompiler scales entry `[0]`
   and `[2]` by the map *width* and `[1]`/`[3]` by the *height*, and packs the six floats
   `{0, 4, 8, 12, 16, 20}` with the last two being `0.0f` and `1.0f` (the depth range). The shipped
   tables (`0x14550f390` = `{0, 0.5, 0, 1}`) are only self-consistent as **min/max pairs**
   `(xMin, xMax, yMin, yMax)`, while the shipped cbuffer field is documented as
   `(xMin, yMin, width, height)` — so the min/max → offset/size conversion happens in whoever fills
   `cbShadow+0x130`, which was not located. Irrelevant for one partition (the rect is `{0,1,0,1}`
   either way); resolve it before >1 partition.
4. **`141ea2570` (5-partition builder) and `141ea0cd0` (0-partition)** were not read line by line.
   `+0x1fc = 4` caps the vector at 4, so the 5-partition path can only be reached through the debug
   override `DAT_1462da268`.
5. **`ShadowInfo0/1` and `ShadowSDSMTempBuffer` formats** — still unresolved
   (`RD3D-SHADOW-WATER.md` §2.7). Not needed: they carry the SDSM analysis result between passes,
   not the depth comparison.
6. **`RTT_SHADOW` vs `RT_SHADOW_DEPTH`.** The pass-IO table (`RD3D-SHADERS.md` §3.4) binds
   `shadowMapDepth` from `DAT_1462bc780+0x48`, while `141ea05d0` creates `RT_SHADOW_DEPTH` at
   `shadowmgr+0x220`. Both are bound in different passes; which one the *sampling* shaders see as
   `cShadowMap` was not traced. The rect → viewport code (§4.4) operates on `+0x220`, so `+0x220`
   is the map that is *written*.
