# The terrain surface shader — per-pixel formula, layers, triplanar, normals

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **recovered from the shipped shader sources and confirmed against the compiled bytecode.**
Every formula below has a `file:line` from a shipped file, or an `asm:line` from the compiler's own
disassembly of the shipped `.fxo`. Where a value could not be recovered it says so and names what is
missing.

Supersedes one earlier claim: `psTerrain` does **not** end in a global `×0.25`. The `0.25` is the
sun's *specular* normalisation constant (`(PI/4)·INVPI`, folded by the compiler) and multiplies the
specular term only; the sun's diffuse term is `PI·albedo·radiance·max(N·L,ε)·AO`. Proof in §9.3.

---

## 0. Evidence base

| what | where |
|---|---|
| compiled terrain effect (16 shaders, 247,312 B bytecode) | `%TEMP%\opencode\annore\terrain.fxo` → `terrain_dump\effect.txt` |
| its disassembly (fxc output, not a guess) | `terrain_dump\shaders\06_psTerrain.asm` (41,184 B bytecode, the full permutation), `01_psTerrain.asm` (byte-identical), `02/13/15_psTerrain.asm` (19,324 B, the lean permutation), `12_psTerrainNormalsDepth.asm` |
| compiled baking effect (13 shaders) | `baking_dump\effect.txt`, `baking_dump\shaders\01_psBakeSplat.asm`, `05_psBakeGritSplat.asm` |
| **shipped HLSL sources** | `%TEMP%\opencode\anno-shaders\data\shaders\…` — `fx\terrain.fx`, `fx\terrain_baking.fx`, `fx\terrain_compress.fx`, `include\terrain.fxh`, `include\functions_terrain.fxh`, `include\functions_terrain_internal.fxh`, `include\constants_terrain.fxh`, `include\functions_pbr_lighting.fxh`, `include\functions_lighting_base.fxh`, `include\functions_scattering.fxh` |
| the material set | `data/config/engine/material_sets/terra_01.xml` (copy: `%TEMP%\opencode\annore\terra_01.xml`) |
| engine code (addresses) | `%TEMP%\opencode\annore\corpus\named.c`, `renderer.c` |

The `.fxo` and the `.fx` agree line for line; where they do not, the disagreement is called out.

Two permutations matter:

| shader | bytecode | what it is |
|---|---:|---|
| `[01]` / `[06] psTerrain` | 41,184 B | full: baked diffuse **+ height + normal** arrays, parallax, self-shadow, cliff, grit, tint, cavity |
| `[02]` / `[13]` / `[15] psTerrain` | 19,324 B | lean: baked diffuse **+ gloss only** (no height array, no normal array), grit only, no cliff, no parallax |

The lean variant's resource list has `cBakedDiffTexArray`/`cBakedSpecTexArray` but no
`cBakedHeightTexArray`/`cBakedNormalTexArray` and no `cCliffDiffuseTex`
(`02_psTerrain.asm`, `// cBaked…` block). Effect defines for the full build:
`DIFFUSE_ENABLED BUMP_ENABLED NORMAL_ENABLED PARALLAX_ENABLED SELF_SHADOWING_ENABLED
TINT_MAP_ENABLED GRIT_ENABLED CAVITY_MAP_ENBLED` (`terrain_dump\effect.txt`, `## defines`).

---

## 1. The two halves of the surface

```
terrain_baking.fx  (offline, per island node, into a 512² texture array per material layer)
   psBakeSplat   → baked diffuse / height / gloss / normal, each with the per-pixel coverage in .a
   psBakeGritSplat → the grit layers, additionally masked by the slope test
        ↓  (BlockCompress / mips / array upload)
terrain.fxh psTerrain  (runtime, per pixel)
   baked arrays  +  the node's shipped maps (normal page, tint, grit/cliff coverage, slush coverage)
   +  the material set's Grit / Cliff / Slush textures (tiled in world space)
```

`TERRAIN_BAKED_TEX_SIZE = 512` (`effect.txt`, `## defines`), and the shader normalises effects to a
256² reference: `texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256.0` (`terrain.fxh:916`).

---

## 2. Inputs

### 2.1 Vertex outputs consumed by the pixel shader

`terrain.fxh:489-518` (struct) and `terrain.fxh:538-623` (producer). Register numbers are the
`dcl_input_ps` registers in `06_psTerrain.asm:382-393`; note that `NonMirroredPosWS` and `TexCoord`
share register 2 (`v2.xy` / `v2.zw`) — reading that pair backwards silently swaps world space for
texture space.

| reg | field | content |
|---|---|---|
| `v1.xyz` | `PositionWS` | world position (mirrored patches already applied) |
| `v2.xy` | `NonMirroredPosWS` | world XZ *as if the patch were not mirrored* — the space of every world-spanning map |
| `v2.zw` | `TexCoord` | UV into the baked texture arrays |
| `v3.xz` | `PositionOS` | island-local position (page UVs) |
| `v4.xyz` | `NormalWS.xyz` | world normal (the *vertex* normal; overwritten by the normal page in the PS) |
| `v5.xyz` | `TangentWS` | world tangent, shortened on cliffs (`terrain.fxh:568-572`) |
| `v6.xyz` | `BitangentWS` | `cross(tangentWS, normalWS)` (`terrain.fxh:563`) |
| `v7.xyz` | `Extinction` | atmospheric extinction |
| `v8.xyz` | `Inscattering` | atmospheric in-scattering |
| `v9.xz` | `VtxToCamTS` | view vector in *their* tangent basis `(T,N,B)` (`terrain.fxh:589-595`) |
| `v10.xyz` | `VtxToLgtTS` | sun direction in the same basis (`terrain.fxh:599`) |

### 2.2 Constant buffers

`constants_terrain.fxh:22-49`, offsets cross-checked against the DXBC comment block
(`06_psTerrain.asm:12-40`).

`cbTerrainRenderParams` (`b0, space3`, asm `CB8`):

| offset | field | meaning (shipped comment) |
|---:|---|---|
| 0 | `cTrnRenderParams` | x = normal intensity, y = parallax intensity, z = self-shadow intensity, w = self-shadow length |
| 16 | `cTrnUnitScale` | nugget → world scale |
| 32/48 | `cTrnIslandMatrix0/1` | island rotation+translation, rows `(rotA,rotB,transX)` / `(rotC,rotD,transZ)` |
| 64 | `cTrnIslandSize` | island size in world units |
| 72/76 | `cTrnHeightPageUVFactor/Offset` | border correction for the height page |

`cbTerrainNode` (`b1, space3`, asm `CB9`):

| offset | field |
|---:|---|
| 0 | `cTrnChunkOffsetFlip` (xy = patch offset, zw = ±1 flip) |
| 16 | `cTrnNormalPageParams` (x,y = page offset, z = page size factor) |
| 28 | `cTrnChunkLevelParams` (bits 0-3 = LOD level) |
| 32 | `cTrnTintPageParams` (x,y,z as above, w = enabled) |
| 48 | `cTrnFading` (x = alpha, y = fade type) |
| 56 | `cTrnBakedTexArrayIndex` |

`cbPerFrame` fields used by the surface (`06_psTerrain.asm:118-129`): `cTerrainSize` @432 (`xy`
size, `zw` **reciprocal** size — `functions_terrain.fxh:147`), `cGritTilingRec` @452,
`cGritAlphaSharpness` @456, `cGritSlope` @460, `cCliffTilingRec` @464, `cCliffAlphaSharpness` @468,
`cCliffSlope` @472, `cSlushTilingRec` @476, `cSlushAlphaSharpness` @480, `cSlushSlope` @484,
`cTintUVScale` @488.

`…TilingRec` is the **reciprocal** of the material set's `…Tiling`: the shader multiplies world
position by it (`functions_terrain.fxh:333`, `:497`) and the name plus `GritTiling 4.0` →
`uv = world/4` is the only reading consistent with a 4-unit texture repeat.

### 2.3 Textures

`06_psTerrain.asm:263-290` (full permutation):

| reg | name | role in the surface |
|---|---|---|
| `t0` | `cNodeNormalMap` | the node's normal page (see §8) |
| `t1` | `cNodeTintMap` | streamed hi-res tint page |
| `t2` | `cBakedDiffTexArray` | baked albedo, `.a` = coverage |
| `t3` | `cBakedHeightTexArray` | baked height, `.a` = coverage |
| `t4` | `cBakedNormalTexArray` | baked tangent-space normal |
| `t5` | `cBakedSpecTexArray` | baked gloss (`.r`) |
| `t6` | `cCliffDiffuseTex` | cliff albedo + alpha |
| `t7` | `cCliffNormalTex` | cliff normal |
| `t12,t13` (space1) | `cTerrainTintTex`, `cTerrainGritTex` | low-res tint; **grit = `.r`, cliff = `.g`** |
| `t14` (space1) | `cGritDiffuseTex` | grit albedo + alpha |
| `t18` (space1) | `cTerrainHeightTex` | the session coarse height map (wetness masks) |
| `t15` (space1) | `cUndiscoveredMask` | fog-of-war |
| `t11,t16,t17,t22` (space1) | shadow, clouds, SSAO, occlusion probe | lighting only |

`cTerrainSlushTex` and `cSlushDiffuseTex` are **not** in this permutation — see §7.

---

## 3. The per-pixel formula, in execution order

`psTerrain`, `terrain.fxh:839-1732`. The `asm` numbers are `06_psTerrain.asm`.

### 3.1 LOD cross-fade (screen-space dither)

`terrain.fxh:841-849` → `asm:396-404`.

```
frac(v0.x*0.4 - v0.y*0.9)  compared against cTrnFading.x, select by sign(cTrnFading.y)
→ discard if the comparison lands on the wrong side
```
`v0.xy` is `SV_Position`, so this is a screen-space dither, not a world pattern.

### 3.2 The node normal page

`terrain.fxh:857-886` → `asm:412-425`.

```
pageUV = (PositionOS.xz / cTrnIslandSize.xy) * cTrnNormalPageParams.z - cTrnNormalPageParams.xy
n      = UnpackTerrainNodeNormalMap(sample(cNodeNormalMap, anisoMirror, pageUV))
n.xz  *= cTrnChunkOffsetFlip.zw                    // mirror flip
nWS    = IslandDirectionToWS(n)                    // rotate into world space
t      = saturate(0.2 - dot(nWS, V))               // V = normalize(camPos - PositionWS)
nWS    = lerp(nWS, vertexNormalWS, t)              // FIX_BACKWARD_NORMALS
input.NormalWS.xyz = nWS                           // the vertex normal is replaced
```

`UnpackTerrainNodeNormalMap(s) = normalize(s.xzy*2 - 1)` (`functions_terrain.fxh:589-592`) — note the
`xzy` swizzle, i.e. the stored channels are (X, Z, Y).

### 3.3 Tangent basis

`terrain.fxh:888-891` → `asm:432-434`:

```
T = normalize(TangentWS); B = normalize(BitangentWS); N = normalize(NormalWS)
normalWS = T*n.x + B*n.y + N*n.z        (row-vector MUL, asm:584-589)
```

### 3.4 Parallax occlusion (3 fixed steps)

`terrain.fxh:918-936` → `asm:452-464`.

```
intensity = cTrnRenderParams.y * (1/512) * (1/2^chunkLevel)
offset = 0
for i in 0..2:
    h      = bakedHeight(texCoord + offset)          // t3, layer = cTrnBakedTexArrayIndex
    offset += (2h - 1) * VtxToCamTS.xz * intensity
texCoord += offset
```

`texCoordDXY = max(min(ddx.x,ddx.y,ddy.x,ddy.y), 1/512)` (`terrain.fxh:902-912`) is the
screen-space texel footprint reused by the bump and self-shadow code.

### 3.5 Height-field self-shadowing (6 fixed steps)

`terrain.fxh:943-978` → `asm:471-490`.

```
h0      = bakedHeight(texCoord)
ray     = float3(texCoord.x, h0*0.5 + 0.05, texCoord.y)
length  = cTrnRenderParams.w * texSizeFactor * (1/2^level)
size    = 1;  occ = 0
for i in 0..5:
    c     = ray + VtxToLgtTS * texCoordDXY * length * (size + 1)
    h     = bakedHeight(c.xz)
    occ   = max(occ, h*0.5 - c.y)        // only where the field is above the ray
    size *= 1.5
selfShadow = 1 - saturate(occ * cTrnRenderParams.z)
```

### 3.6 Albedo

`terrain.fxh:1056-1083` → `asm:491-505`. The baked diffuse is YCC-compressed
(`BAKE_YCC_COMPRESSED`/`BAKE_POW2`, `functions_terrain.fxh:8-9`):

```
ycc = sample(t2, texCoord, layer)
ycc.xz = ss(2*ycc.xz - 1)          // ss(v) = v*|v|
ycc = ycc.yxz                      // luminance is stored in G (BC1 precision)
rgb = YCCtoRGB(ycc)
albedo = max(rgb,0)^2.2            // GammaToLinear == AbsPow(x,2.2), functions.fxh:107
```

`asm:491-505` is exactly this: `r9 = ss(2*sample.zxzx-1)`, `r12 = max(r8.y + 0.701*sx, r8.y - 0.172*sr
- 0.357*sb, r8.y + 0.886*sr, 0)` then `pow(·,2.2)`.

### 3.7 Baked normal, and the bump normal derived from the baked height

`terrain.fxh:1090-1187` → `asm:506-507` (normal), `:562-583` (bump).

```
n_baked = sample(t4).rgb*2 - 1                                  // tangent space
hu0,hu1,hv0,hv1 = bakedHeight(texCoord ± (1,0)/(0,1) * texCoordDXY)
n_bump  = normalize( (hu1-hu0, hv1-hv0, 1/normalIntensity) )
normalIntensity = 0.5 * cTrnRenderParams.x * texSizeFactor * (1/2^level)
n_ts = normalize( (n_bump.xy + n_baked.xy, n_baked.z * n_bump.z) )
```

The asm at `:573-583` shows the algebra: `d = (h(u+)-h(u-), h(v+)-h(v-), 1/normalIntensity)`, then
`n = normalize(n_baked.xy + d.xy, n_baked.z * d.z)`.

### 3.8 Cliff normal, dual-planar

`terrain.fxh:1098-1167` → `asm:511-561`. Runs **before** the TBN, and only touches the normal
(the albedo lerp at `terrain.fxh:1161` is commented out).

```
cliffCoverage = gritMap(nonMirroredPosWS).g                    // asm:509-511
uvX = (-PositionWS.y, PositionWS.z) * cCliffTilingRec
uvZ = ( PositionWS.x, PositionWS.y) * cCliffTilingRec
cliffAX = sample(t6, uvX)              // t6 = cCliffDiffuseTex, .a only
cliffAZ = sample(t6, uvZ)
cliffNX = sample(t7, uvX) * 2 - 1      // t7 = cCliffNormalTex
cliffNZ = sample(t7, uvZ) * 2 - 1
c  = |Nz| / sqrt(Nx² + Nz²)            // |normalize(vertexNormalWS.xz).y|
l  = saturate(4c - 1.5)                // source: saturate(lerp(0.5, c, 4)), asm:525-529
w  = normalize( AbsPow(float2(1-l, l), 16 * float2(cliffAX.a, cliffAZ.a)) )   // asm:531-537
cliffN = normalize(w.x*cliffNX + w.y*cliffNZ)                  // asm:538-542
cliffN.z *= 0.5; cliffN = normalize(cliffN)                    // asm:543-546
cliffCoverage = BlendSplat(cliffAX.a * w.x + cliffAZ.a * w.y, cliffCoverage, cCliffAlphaSharpness)   // asm:546-549
slopeFactor   = 1 - pow(saturate(N.y + cCliffSlope), 16)       // asm:550-555
cliffCoverage *= slopeFactor
n_baked = normalize(lerp(n_baked, cliffN, cliffCoverage))      // asm:556-560
```

Two vertical projections (YZ and XY) with a weight driven by the *vertex* normal's XZ direction. This
is the only place the cliff uses `cCliffTilingRec`.

### 3.9 Grit and Cliff albedo — `BlendTerrainGrit`

`terrain.fxh:1264` → `functions_terrain.fxh:316-479` → `asm:591-619`.

```
gritCoverage = gritMap(nonMirroredPosWS).rg      // r = grit, g = cliff
texCoord     = nonMirroredPosWS.xyz * cGritTilingRec ;  texCoord.xz += parallaxOffset
if (gritCoverage.x == 0 && gritCoverage.y == 0) → nothing

// --- cliff (slope layer) ---
if (gritCoverage.y != 0):
    cliffAlbedo = GammaToLinear(sample(cCliffDiffuseTex, texCoord.xz))   // *XZ projection*
    gritCoverage.y = BlendSplat(cliffAlbedo.a, gritCoverage.y, cCliffAlphaSharpness)
    slopeFactor    = 1 - pow(saturate(N.y + cCliffSlope), 16)
    gritCoverage.y *= slopeFactor
    albedo = lerp(albedo, cliffAlbedo.rgb, gritCoverage.y)
    gloss  = lerp(gloss,  0.0,            gritCoverage.y)

// --- grit (flat layer) ---
if (gritCoverage.x != 0):
    gritAlbedo = GammaToLinear(sample(cGritDiffuseTex, texCoord.xz))
    gritCoverage.x = BlendSplat(gritAlbedo.a, gritCoverage.x, cGritAlphaSharpness)
    slopeFactor    = pow(saturate(N.y + cGritSlope), 16)                 // NOT inverted
    gritCoverage.x *= slopeFactor
    albedo = lerp(albedo, gritAlbedo.rgb, gritCoverage.x)
    gloss  = lerp(gloss,  0.0,            gritCoverage.x)
```

`asm:546-549` is the cliff `BlendSplat` (`sat(s*(a-1) + m*(s+1))`) and `:550-555` its slope factor;
`asm:607-609` and `:610` are the grit pair.

Consequences that are easy to get wrong:

* **Cliff albedo is projected on XZ and tiled with `cGritTilingRec`**, not `cCliffTilingRec`
  (`functions_terrain.fxh:333` feeds `:359`). Only the cliff *normal* uses `cCliffTilingRec`
  (§3.8). In `terra_01.xml` both tilings are 4.0, so the two agree numerically here.
* **Grit is the "flat" layer** (`pow(…,16)` of the up-facing term: 1.0 on flat ground, →0 as
  `N.y` falls below `1 - GritSlope`) and **cliff is the "slope" layer** (`1 - pow(…,16)`: 0 on flat
  ground, →1 below `1 - CliffSlope`). The names read backwards against intuition, and
  `terrain.fxh:1260-1262` confirms the convention (`ENABLE_TUNDRA_SHADING` flips cliff to behave
  like grit).
* The exponent is a hard-coded **16** in both cases (`functions_terrain.fxh:387`, `:467`);
  `GritSlope`/`CliffSlope` only move the threshold to `N.y = 1 - slope`.
* `BlendSplat` is the *only* place the material's own alpha enters, and the coverage map is the
  only place the shipped per-pixel mask enters.

### 3.10 Slush

`functions_terrain.fxh:488-539`. **This function has no caller in any shipped shader source**
(`BlendTerrainSlush` appears exactly once, at its own definition) — see §7.

```
slushCoverage = slushMap(nonMirroredPosWS).r * slushIntensity
texCoord = nonMirroredPosWS.xz * cSlushTilingRec + parallaxOffset     // XZ only, no triplanar
slushAlbedo = GammaToLinear(sample(cSlushDiffuseTex, texCoord))
slushCoverage = BlendSplat(slushAlbedo.a, slushCoverage, cSlushAlphaSharpness)
// slope factor: commented out — "Slush texture currently doesn't need to be slope-dependent"
albedo = lerp(albedo, slushAlbedo.rgb, slushCoverage)
gloss  = lerp(gloss,  0.4,            slushCoverage)
```

### 3.11 Tint (two mutually exclusive paths)

`terrain.fxh:1393-1419` → `asm:591-592`, `:620-646`.

```
if (cTrnTintPageParams.w != 0):        // streamed hi-res page
    tint = UncompressTintColor(sample(t1, pageUV))      // ss(2x-1) on R/B, Y in G
else:                                  // old low-res session map
    tint = UncompressTintColor(sample(t12, nonMirroredPosWS.xz * cTerrainSize.zw * cTintUVScale))
albedo = saturate(albedo * tint)
```

### 3.12 Wetness / shoreline

`terrain.fxh:1421-1460` → `asm:647-686`. Two masks from `waterInfos` and the world height:
`albedo = lerp(albedo, albedo*0.35, coastMask1)`, `gloss = lerp(gloss, 0.65, coastMask2)`, with
`coastMask1 = maskLow1*maskHigh1*beachWaveFac` (`terrain.fxh:1441-1450`).

### 3.13 Cavity

`terrain.fxh:1462-1491` → `asm:687-703`. A 4-tap emboss of the **node normal page**:

```
cavity = sat(4*(nX1.x - nX0.x) + 1) * sat(4*(nZ1.z - nZ0.z) + 1)
albedo *= lerp(1, cavity, 0.35)
```

### 3.14 Lighting, undiscovered, scattering

`terrain.fxh:1527-1562`, `:1586`, `:1712`, `:1731`.

```
brdfInput.Albedo = albedo ; Gloss = gloss ; Metallic = 0 ; AO = 1 - selfAO ; SelfShadow = selfShadow
lit = PbrLighting(brdfInput, pbrInput)
Color = ApplyUndiscovered(lit, PositionWS)
Color = Color * Extinction + Inscattering            // ApplyScattering, sample=0.5
Color = CompressLDR(Color)
```

`ApplyScattering` with `VOLUMETRIC_SCATTERING` off is `color*extinction + inscattering*1.0`
(`functions_scattering.fxh:124-127`), which is why `asm:1208` is a single `mad`.

---

## 4. The triplanar rule

`functions_terrain.fxh:37-51`:

```
GetTriPlanarWeights(N, aX, aY, aZ):
    w = AbsPow(|N.xyz|, 16 * float3(aX, aY, aZ))     // a* = the diffuse texture's alpha
    return w / (w.x + w.y + w.z)
```

Used by the **bake**, `terrain_baking.fx:77-137` (`SampleTextures`):

```
texCoord = PositionWS / repetition ; texCoord.y = -texCoord.y
X projection: texCoord.zy
Y projection: texCoord.xz * (1, -1)
Z projection: texCoord.xy
diffX/Y/Z, heightX/Y/Z, glossX/Y/Z, normX/Y/Z  = one sample per projection
TransformTriPlanarNormalMapsToWS(normX, normY, normZ, vertexNormalWS)     // functions_terrain.fxh:56-91
w = GetTriPlanarWeights(normalWS, diffX.a, diffY.a, diffZ.a)
diff = w.x*diffX + w.y*diffY + w.z*diffZ          (same for height, gloss, normal)
```

`asm` proof in the bake: `01_psBakeSplat.asm:388-394` computes `16*(aX,aY,aZ)`, `:389` takes
`log|N|`, `:391-394` normalises → `w_i ∝ |N_i|^(16·a_i)`. Three samples of the *same* texture at
three projections is the whole trick: the material's alpha channel is the per-axis blend sharpness.

Where triplanar is **not** used:

| layer | projection | source |
|---|---|---|
| baked material (diffuse/height/gloss/normal) | triplanar, at bake time | `terrain_baking.fx:77-137` |
| cliff normal (runtime) | dual-planar YZ + XY | `terrain.fxh:1104-1139` |
| cliff albedo (runtime) | XZ only | `functions_terrain.fxh:359` |
| grit albedo (runtime) | XZ only | `functions_terrain.fxh:438` |
| slush albedo (runtime) | XZ only | `functions_terrain.fxh:497` |
| grit skirt on props | triplanar (`TRI_PLANAR_TERRAIN_GRIT`) | `functions_terrain.fxh:410-436` |

`TRI_PLANAR_TERRAIN_GRIT` is documented as "Used for grit skirts on props"
(`functions_terrain.fxh:314`) and is not defined by `terrain.fx`; the terrain's own grit is planar.

---

## 5. Per-pixel coverage

### 5.1 The 5-bit material maps

`functions_terrain_internal.fxh:54-87`:

```
matID  = TEXELFETCH(cMaterialIDTex,    texelPos / cTrnMatIDBlockSize).r    // R32_UINT
alpha  = TEXELFETCH(cMaterialAlphaTex, texelPos).r                          // R32_UINT
id[k]    = (word >> (5k))    & 31        k = 0..5      (two words → 6 slots)
alpha[k] = ((word >> (5k)) & 31) / 31.0  k = 0..5
```

`asm:206-220` of `01_psBakeSplat.asm` is that unpack (`and 31`, `ubfe 5,5/10/15/20`, `*0.032258` =
1/31). `MaterialBits = 5` is why a ground material id must be < 32
(`docs/anno1800/island/MATERIAL-ID-SPACE.md` §1).

### 5.2 Bilinear coverage

`functions_terrain_internal.fxh:107-168`:

```
fuv = frac(texCoord)
w   = ((1-fx)(1-fy), fx(1-fy), (1-fx)fy, fx·fy)      // 4 neighbour texels
coverage(id) = Σ_over_4_texels Σ_over_6_slots  w[i] · [id_slot == id] · alpha_slot
```

The bake then clips: `clip(coverage - 0.02)` (`terrain_baking.fx:298`, asm
`01_psBakeSplat.asm:346-348`), i.e. a material covers a texel only above 2 % and the splat pass
writes nothing below it.

### 5.3 `BlendSplat` — the coverage sharpening

`functions_terrain.fxh:25-32`:

```
BlendSplat(a, coverage, sharpness) = saturate( sharpness*(saturate(a) - 1) + (sharpness+1)*coverage )
```

Read it as: `coverage` says "this layer exists here"; `a` is the layer texture's own alpha; the
result is 1 wherever `coverage == 1`, and 0 wherever `coverage == 0` and `a < 1`. `sharpness`
steepens the transition. The same function is applied three times with three different `coverage`
inputs:

| use | coverage input | sharpness | where |
|---|---|---|---|
| bake, per material | bilinear 5-bit coverage | `AlphaSharpness` of the material | `terrain_baking.fx:361` |
| bake, grit layers | `BlendSplat(...) * GetGritCoverage(normal)` | material's | `terrain_baking.fx:455` |
| runtime, cliff | `gritMap().g` | `cCliffAlphaSharpness` (5.0) | `functions_terrain.fxh:369` |
| runtime, grit | `gritMap().r` | `cGritAlphaSharpness` (8.0) | `functions_terrain.fxh:450` |
| runtime, slush | `slushMap().r` | `cSlushAlphaSharpness` (5.0) | `functions_terrain.fxh:524` |

The bake's grit mask is a **different formula** from the runtime's, and it is per material:

```
GetGritCoverage(N, gritDirection, slopeThreshold)            // functions_terrain_internal.fxh:183-190
    a = 1 - saturate(abs(gritDirection - N.y))
    return pow(saturate(a + slopeThreshold), 16)
```

driven by each material entry's `GritEnabled` / `GritDirection` / `GritSlopeThreshold`
(`terra_01.xml`, e.g. `GritEnabled 0, GritDirection 1.0, GritSlopeThreshold 0.2` for material 1).
The runtime mask (§3.9) is `pow(saturate(N.y + GritSlope), 16)` from the *set* header. Do not
substitute one for the other.

### 5.4 Where the coverage maps come from

`SampleGritMap` / `SampleSlushMap` / `SampleVegetateMask` (`functions_terrain.fxh:174-202`) all read
`nonMirroredPosWS.xz * cTerrainSize.zw` with `cLinearMirrorSampler`. The textures are built from
island data, not baked at runtime:

* `named.c:317611` `FileDb_WriteTag(param_2,"GritMap2")` → `FUN_141e27820(param_1 + 0x220, …)`
* `named.c:317625` `thunk_FUN_14f9a0f50(param_2,"SlushMap", param_1 + 0x248)`
* the session turns them into textures named `SessionTerrain m_pGritMapTexture` /
  `m_pSlushMapTexture` (`renderer.c:296910`, `renderer.c:296951`)
* the terrain node binds them as `cTerrainGritTex` / `cTerrainSlushTex` (`renderer.c:451760`,
  `renderer.c:451764`)

Shipped raster shape on `moderate_3rdparty06_01` (`reference/decoded/…/bundle/rd3d.xml`, `GritMap2` /
`SlushMap` elements):

| raster | blocks | bytes/block | bytes | texels | shader channel |
|---|---:|---:|---:|---|---|
| `GritMap2` | 64 × 64 | 16 (BC5: two BC4 blocks) | 65,536 | 256 × 256 (4 × 4 per block) | `.r` grit, `.g` cliff |
| `SlushMap` | 64 × 64 | 8 | 32,768 | 256 × 256 | `.r` |

`GameProfiles.cs` declares the same block word counts (`Rd3dBlockMapFormat("GritMap2", 8)`,
`("SlushMap", 4)` — 8 and 4 `int16` words per block). The `GritMap2` decoder is established: 16 bytes
per block for 4 × 4 texels and two 8-bit channels is **BC5_UNORM** (red in the first 8 bytes, green in
the second), the island declares `Terrain/GritMapWidth/Height` = 256 against a 64 × 64 block grid, and
`TerrainGritMap` decodes the payload through the repository's existing BC4/BC5 decoder. Decoded that
way the mask is coherent (grit covers the land body, cliff sits on the ridge and shelf lines); no
other 16-byte split produces that. The shader samples it mirror-addressed at
`worldXZ / islandSize` (`functions_terrain.fxh:176-179`), which `TerrainGritMap.Sample` reproduces.
The `SlushMap` raster is declared but `BlendTerrainSlush` has no caller (§7), so it is not drawn.

---

## 6. Layer weights for `terra_01.xml`, evaluated

`terra_01.xml` header: `GritTiling 4 / GritAlphaSharpness 8 / GritSlope 0.20`,
`CliffTiling 4 / CliffAlphaSharpness 5 / CliffSlope 0.15`,
`SlushTiling 8 / SlushAlphaSharpness 5 / SlushSlope 0.20`.

```
tilingRec        = 1/4 = 0.25   (grit and cliff albedo),  1/4 = 0.25 (cliff normal),  1/8 = 0.125 (slush)
grit   weight    = BlendSplat(gritA.a,  gritCoverage.r, 8) * sat(N.y + 0.20)^16
cliff  weight    = BlendSplat(cliffA.a, gritCoverage.g, 5) * (1 - sat(N.y + 0.15)^16)
slush  weight    = BlendSplat(slushA.a, slushCoverage.r, 5)
```

Slope factors, evaluated (`sat(N.y+slope)^16`; the cliff column is one minus that):

| N.y | slope | `sat(N.y+0.20)^16` → **grit** | `1 - sat(N.y+0.15)^16` → **cliff** |
|---:|---:|---:|---:|
| 1.00 | 0.00 | 1.000 | 0.000 |
| 0.90 | 0.48 | 1.000 | 0.000 |
| 0.85 | 0.62 | 1.000 | 0.000 |
| 0.80 | 0.75 | 1.000 | 0.560 |
| 0.70 | 1.02 | 0.185 | 0.926 |
| 0.60 | 1.33 | 0.028 | 0.990 |
| 0.50 | 1.73 | 0.003 | 0.999 |
| 0.00 | ∞ | ≈0 | 1.000 |

The two thresholds sit at `N.y = 1 - slope`: **0.80 for grit, 0.85 for cliff**, with a 16th-power
transition. So grit is at full strength on everything flatter than ~37° and cliff takes over below
~32°, and in the 0.80–0.85 band both are non-zero — where they overlap, grit is applied *last*
(`functions_terrain.fxh:353` cliff, then `:406` grit) and therefore wins. Both layers are
additionally gated by their coverage map, so on a given island only the painted areas show either.

---

## 7. Slush: declared, bound, and not compiled into this build

`SlushDiffuseTexture`, `SlushNormalTexture`, `SlushHeightTexture`, `SlushTiling 8`,
`SlushAlphaSharpness 5`, `SlushSlope 0.20` are in the material set; the C++ parses them
(`renderer.c:165770-165775`) and the terrain node resolves `cSlushDiffuseTex` / `cSlushNormalTex`
(`renderer.c:451784-451790`).

But:

* **`BlendTerrainSlush` has no caller at all.** The identifier occurs exactly once in the shipped
  sources — at its own definition, `functions_terrain.fxh:488`. There is no tundra terrain effect
  either (`data/shaders/fx/` has `terrain.fx`, `terrain_africa.fx`, `terrain_arctic.fx`), so
  `ENABLE_TUNDRA_SHADING` — the only other use of that name, `terrain.fxh:1259` — is never defined.
* The shipped `terrain.fxo` contains no `SLUSH_ENABLED` string and no `cTerrainSlushTex` binding,
  and `cSlushTilingRec` / `cSlushAlphaSharpness` / `cSlushSlope` are marked `[unused]` in
  `06_psTerrain.asm:126-128`.

**Conclusion:** the slush *formula* is fully recovered (§3.10) and its inputs exist, but the shipped
terrain permutation in hand does not execute it. A viewer that draws slush is drawing a shipped
feature of a sibling permutation, not of the build whose bytecode we hold. `cSlushNormalTex` and
`cSlushHeightTexture` have **no** consumer anywhere in the recovered shaders — slush is albedo +
alpha only.

---

## 8. How normals are produced from the `.ctt` pages

### 8.1 There is no `psBakeNormal`

The baking effect has 13 shaders and 10 techniques
(`baking_dump\effect.txt`, `terrain_baking.fx:1081-1199`):

```
TerrainBakeSplat / TerrainBakeSplatDetailed        psBakeSplat
TerrainBakeGritSplat / TerrainBakeGritSplatDetailed psBakeGritSplat
TerrainBakeDecal                                    psBakeDecal
TerrainGenerateMip                                  psGenerateMip
TerrainCompressDiffuse / …Normal / …Height / …Spec  csCompressBC1 / csCompressBC4
```

No `psBakeNormal` exists. The bake's normal output is a **fourth render target of `psBakeSplat`**,
present only when `BAKE_NORMAL_MAP` is defined (`terrain_baking.fx:182-191`, `:366-368`):

```
Color0 = float4(diff.rgb, finalAlpha)
Color1 = float4(height.rrr, finalAlpha)
Color2 = float4(gloss.rgb, finalAlpha)
Color3 = float4(norm, finalAlpha)        // #ifdef BAKE_NORMAL_MAP
```

`psBakeGritSplat` reads that already-baked normal back (`cGritBakedNormalTexture`,
`terrain_baking.fx:435`) so that the grit pass sees the splats underneath it.

The permutation we dumped had **three** outputs (`01_psBakeSplat.asm:188-190`, `dcl_output o0..o2`;
`mad o2.xyz` is the gloss at `:401`), i.e. `BAKE_NORMAL_MAP` was off there. That is why
`cBakedNormalTexArray` exists in the full `psTerrain` but no normal pass appears in this bake build.

### 8.2 The node normal page *is* computed from the `.ctt` height page — on the GPU, by a compute shader

`pages/normalmaps/<level>/<x>x<y>.ctt` is a `HeightMap` FileDB document (Downsampled + three
`Deltas` mip levels, `ScaleFactor` 2048/1024/512, `QuantBits`), decoded by
`CHeightPage::DeserializeCTT 0x141dd11e0` and uploaded as a 16-bit texture mip chain
(`docs/anno1800/island/HEIGHT-PAGE.md` §"Height pages"). The `AllNormalMapLevels` rd3d block names those pages
(`IslandSceneLoader` reads `Terrain/AllNormalMapLevels/Levels/None/Flags`; the same bitmap is
re-derived for every island by `SequenceCore --island-audit`, `IslandGeometryAudit`).

The normal map is then derived on the GPU — `terrain_compress.fx:290-308`, technique
`ComputeNormalMap` (`terrain_compress.fx:734-740`):

```hlsl
float h0 = TEXELFETCH2D(cSrc1, coord,             0).r;
float hx = TEXELFETCH2D(cSrc2, coord + int2(1,0), 0).r;
float hz = TEXELFETCH2D(cSrc3, coord + int2(0,1), 0).r;
float3 dx = float3(1, (hx - h0) * cNormalScale, 0);
float3 dz = float3(0, (hz - h0) * cNormalScale, 1);
float3 n  = normalize(cross(dz, dx));
cDstNormal[dtID.xy] = float4(n.xzy * 0.5 + 0.5, 1.0);   // BC5: X and Z stored, Y reconstructed
```

which is the exact inverse of the runtime unpack
`normalize(sample.xzy*2 - 1)` (`functions_terrain.fxh:589-592`). The compressed page is
`BlockCompressNormalMap` (`terrain_compress.fx:758`).

So the chain is: `.ctt` height mip chain → `Synthesize` → `ComputeNormalMap` (central difference in
texel space) → BC5 → `cNodeNormalMap` → `UnpackTerrainNodeNormalMap`.

`cNormalScale` is `cbTerrainCompress +0xA0` (`terrain_compress.fx:14-31`). **Its literal is now
recovered** (it was reported as not recovered in an earlier pass): the engine computes
`256.0f / ((float)(1 << mip) * UnitScale)` —

- `256.0f` is `DAT_14550de70` (`0x43800000`), loaded at `0x141dd4867 MOVSS XMM0,[0x14550de70]`
- the shift is `0x141dd4727/29 MOV EAX,1 / SHL EAX,CL`
- `UnitScale` arrives from `island+0xb0` (`0x141dda52b MOVSS XMM3,[R14+0xb0]`)
- divided at `0x141dd487a DIVSS`, stored at `0x141dd488e MOVSS [RSI+0x100]`

At mip 0 with `PageSize 512` over 16 world units that is `256 / 0.03125 = 8192`, which is
arithmetically the `256 · texelsPerWorldUnit` the geometric derivation predicted — but the engine's
source is `UnitScale`, not a page constant. See `docs/anno1800/readers/READER-CTTPAGE.md` and
`docs/anno1800/engine/ENGINE-TERRAIN-PARITY-RUNTIME.md` §"normal supply chain".

### 8.3 Other normal sources in the recovered code

| normal | formula | source |
|---|---|---|
| from the session height map (props/decals) | `normalize(cross((0,hz-h,0.25),(0.25,hx-h,0)))`, 0.25 world-unit offset | `functions_terrain.fxh:240-249` |
| depth-prepass normal RT | **face normal** from screen-space derivatives, *not* the height field | `terrain.fxh:1760-1763` |
| per-vertex normal | decoded from the mesh, `y` sign carries the skirt flag | `terrain.fxh:549-565` |
| baked material normal | triplanar blend of the material's normal map, `BAKE_NORMAL_MAP` | `terrain_baking.fx:103-108`, `:329-357` |

`psTerrainNormalsDepth` writing a *face* normal (`terrain.fxh:1760`) means the pre-Z normal buffer is
a cheap geometry normal and must not be used as the shading normal.

---

## 9. Lighting, precisely

### 9.1 Ambient

`GetAmbientLighting` (`functions_pbr_lighting.fxh:40-77`):

```
ambientDiffuse = EnvIrradiance(rot(N)) * albedo * cLgtAmbient * AO
ambientSpec    = GetSpecularEnvironmentRadiance(...) * LinearStep(0, 0.25, 1-roughness)
```

`EnvIrradiance` with `USE_COMPLEX_LIGHTING` samples the prefiltered diffuse cube at mip 100
(`functions_pbr_lighting.fxh:356-375`), and the terrain effect defines `USE_COMPLEX_LIGHTING`
(`effect.txt`, `## defines`).

### 9.2 Sun

`ComputeDirectionalLighting` (`functions_lighting_base.fxh:1003-1021`):

```
radiance = shadow * cLgtDiffuse
L        = -cLgtDirection
N        = normalize(lerp(N, VertexNormalWS, pow(1 - dot(L,VertexNormalWS), 2) * 0.7))   // BRDF_FIX_NORMALMAP_LIGHT_LEAKS
lit      = GetAnalyticalLighting(N, V, L, radiance, albedo, spec, AO, roughness, 0)
```

`asm:1005-1010` is the light-leak lerp (`dp3 -cLgtDirection·N; 1-x; x²; ×0.7`), `asm:1004` is
`radiance = shadow * cLgtDiffuse`.

### 9.3 The `0.25` — correction of the earlier claim

`GetAnalyticalLighting` (`functions_pbr_lighting.fxh:292-333`):

```
D        = D_GGX(nDotH, roughness)          // includes INVPI, functions_pbr_lighting.fxh:413
specular = F * radiance * ((PI/4.0) * D * Vis * nDotL) * zeroGlossFactor     // :324
diffuse  = PI * albedo * radiance * nDotL * AO                              // :328
```

`(PI/4)·INVPI = 0.25`, so the compiler folds the specular bracket to `0.25 · D' · Vis · nDotL`:

* `06_psTerrain.asm:1047` `mul r0.x, r0.x, l(0.250000)` — inside the **specular** path, whose
  result reaches `o0` through `asm:1048` and `asm:1053`.
* `06_psTerrain.asm:1050-1053` — the diffuse path: `×PI`, `×albedo`, `×nDotL`, `×AO`.

There is no `×0.25` applied to the final colour. The diffuse term is `PI·albedo·radiance·N·L·AO`;
what an earlier note recorded as "a final ×0.25" is the specular normalisation.

### 9.4 Clustered point/spot lights

`asm:1128-1197` (two loops over `cLightClusterBuffer` → `cbPointLights` / `cbSpotLights`), same
`GetAnalyticalLighting` shape, with `cLightIndexTex` for the tile.

---

## 10. What the viewer does

`Dx12Viewer.PSMain` implements the per-pixel path from the shipped functions:

* coverage: `GetMaterialCoverageInfo` / `GetCoverageFromInfo`
  (`functions_terrain_internal.fxh:54-87,107-141,147-170`), with `clip(coverage − 0.02)` per
  **material id** (`terrain_baking.fx:298`);
* `BlendSplat(diffuse.a, coverage, AlphaSharpness)` (`functions_terrain.fxh:25-32`);
* the set's two splat loops, `GritEnabled = 0` then `1` (`0x141de6f50` / `0x141de70be`);
* triplanar material sampling, `w = pow(|n|, 16·α) / Σ`, `uv = WS / Repetition` with the V flip
  (`terrain_baking.fx:77-137,317-320`);
* the grit albedo over the composite (`functions_terrain.fxh:406-475`), gated by the `GritMap2.r`
  coverage raster (`TerrainGritMap`, BC5) and `pow(saturate(n.y + cGritSlope), 16)`;
* the cliff layer **normal only** — `psTerrain` passes `sampleCliff = false` (`terrain.fxh:1264`), so
  the shipped cliff-albedo block (`functions_terrain.fxh:353-402`) is not compiled into the terrain
  effect and the viewer does not composite it either;
* tint last: `saturate(albedo * tint)` (`terrain.fxh:1403`).

Order matters: cliff before grit (`functions_terrain.fxh:353` then `:406`), both before the tint
(`terrain.fxh:1264` then `:1393`).

### 10.1 What is still missing (printed as `RenderOmission`)

| missing input | why | engine source |
|---|---|---|
| baked **height** array | the viewer bakes no height target; parallax, self-shadow and the bump normal all depend on it | `terrain.fxh:920-978`, `:1172-1187` |
| baked **normal** array | the viewer's normal is per pixel but in **world** space (material `NormalFileName` triplanar + cliff on top); the engine's tangent-space array, mesh TBN and height bump are not implemented | `terrain_baking.fx:366-368` |
| **self-shadow**, **parallax**, **cavity** | depend on the above | `terrain.fxh:943-978`, `:920-936`, `:1462-1491` |
| **slush** | `BlendTerrainSlush` has no caller in any shipped source (§7) | `functions_terrain.fxh:488` |
| node **normal page** | the viewer derives the normal from the `.ctt` height gradient per vertex; there is no BC5 node page, so the engine's page-resolution detail is absent | `terrain_compress.fx:290-308` |

The grit/cliff **coverage** raster is decoded (`TerrainGritMap` reads `Terrain/GritMap2`, BC5, grit
`.r` / cliff `.g`), so the layers are drawn from the island's own paint rather than from a slope guess.

### 10.2 Colour space

The engine multiplies the layer albedo in **linear** space: `GammaToLinear(...) = pow(x,2.2)`
(`functions.fxh:107`, `terrain.fxh:1141`, `functions_terrain.fxh:359/438/514`), then blends, then
tints, then lights. The viewer works in sRGB end-to-end and documents that choice for the tint
(`Dx12Viewer.cs`). Keeping the same convention means sampling the layer DDS as-is and
blending in sRGB — consistent, but it will not match the game exactly. The run report says so rather
than silently converting one layer.

---

## 11. Not established here

* **`cNormalScale` literal** (`terrain_compress.fx:26`): **RESOLVED since this document was written.**
  It is `256.0f / ((1 << mip) * UnitScale)` — `256.0f` at `DAT_14550de70`, `UnitScale` from
  `island+0xb0` (`0x141dd4867`, `0x141dd4727/29`, `0x141dda52b`, `0x141dd487a`, `0x141dd488e`).
  See §8.2 and `docs/anno1800/readers/READER-CTTPAGE.md`.
* **GritMap2 / SlushMap block encoding**: resolved for `GritMap2` — BC5_UNORM, 16 bytes per 4 × 4
  texel block, 256 × 256 texels from a 64 × 64 block grid (§5.4). `SlushMap` is 8 bytes per block but
  `BlendTerrainSlush` has no caller (§7), so its channel layout is not exercised.
* **`cTerrainSize` actual values** for a given island: read from the node's constant buffer at
  runtime, not from a document. `IslandSize.xy` is the island's world size (`terrain.fxh:160`
  `realIslandSize = cTrnIslandSize.xy - UnitScale`), which the viewer already derives from
  `GridWidth * UnitScale`.
* **`CompressLDR`** (`terrain.fxh:1731`): the final output encoding. It is not visible in
  `06_psTerrain.asm` beyond `mov o0.w, 1`, so it compiled to a no-op in this permutation; the
  formula for the non-identity case was not read.
* **`psBakeSplat` with `BAKE_NORMAL_MAP`** — that permutation is not among the dumped shaders; the
  four-output form is quoted from the shipped source only.

---

## 12. One-line summary

```
psTerrain = PbrLighting(
    albedo  = bakedDiffuse(YCC→linear) * tint
              ← lerp'd with cliff (slope layer: BlendSplat(alpha, gritMap.g, 5) · (1-sat(N.y+0.15)^16))
              ← lerp'd with grit  (flat  layer: BlendSplat(alpha, gritMap.r, 8) ·    sat(N.y+0.20)^16)
              ← lerp'd with slush (BlendSplat(alpha, slushMap.r, 5), no slope term — not in this build)
              ← shoreline wetness, cavity,
    gloss   = bakedSpec.r, driven to 0 by grit/cliff, to 0.4 by slush, to 0.65 by the shoreline,
    normal  = TBN( normalize(bakedNormal.xy + heightGradient, bakedNormal.z · d.z) ),
              with the cliff's dual-planar normal lerped in on slopes,
    N       = normal page from the .ctt height page (csComputeNormalMap), backward-fixed to the vertex normal,
    AO      = 1, SelfShadow = 1 - saturate(heightFieldOcclusion · cTrnRenderParams.z) )
  → ×Extinction + Inscattering
```
