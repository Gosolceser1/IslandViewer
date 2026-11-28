# Terrain material sampling — `MaterialIDs2` / `MaterialAlphas2` → per-pixel colour

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Scope: how the opaque terrain turns the packed material map plus `terra_01.xml` into a colour.
Method: Ghidra (`ghproj_terrain`, read-only) for the CPU side; the shipped `.fxo` effects were
decoded with `tools\ShaderAudit` (FileDB → DXBC) and disassembled with the HLSL compiler's own
`fxc`, so the instruction streams below are compiler output, not decompiler output.

## 0. Result in one paragraph

The opaque terrain shader does **not** blend six packed slots in one pixel shader invocation. A
separate **per-material splat bake** (`psBakeSplat`, `terrain_baking.fx` technique 0/1) computes
coverage for one material ID at a time from the six packed 5-bit IDs/alphas, samples that material's
diffuse, computes `BlendSplat(diffuse.a, coverage, AlphaSharpness)`, and writes diffuse RGB plus the
result alpha. The pass blends these draws over one another in material-descriptor order using
source-alpha RGB blending. The opaque surface shader (`psTerrain`, `l_terrain.fx` techniques 0/1/2)
samples the resulting per-node baked texture array and then applies tint/grit/lighting. The bake input
is the material XML `<ID>`, not its list position; the surface array index is a separate concept.
**A viewer that wants per-pixel material colour must reproduce the bake step; `psTerrain` never sees
the ID maps.**

---

## 1. Pass callback → renderer → effect → technique

**Pass 2 "Terrain" callback `0x141c39550`** (`disasm`):

```
141c39556  MOV EDX,0x2
141c3955e  MOV R8D,EDX
141c39561  CALL 0x141de4c10          ; (renderer, 2, 2)
141c39566  XOR R8D,R8D
141c39569  XOR EDX,EDX
141c3956e  CALL 0x141de4c10          ; (renderer, 0, 0)
141c39573  MOV EDX,0x1
141c3957e  ...
141c39583  JMP  0x141de4c10          ; (renderer, 1, 1)
```

**`FUN_141de4c10(renderer, layer, technique)`** (`decomp`):

* gate `*(char*)(param_1+0x80)` (the node's `m_bTexturesValid`, set in `FUN_141de41e0`) and
  `*(DAT_1462bc670 + param_2*0x10 + 0x120)` (that layer's node list is non-empty);
* binds four texture slots `param_1+0x90/+0x98/+0xa0/+0xa8` from
  `*(DAT_1462bc758 + 0x50/+0x58/+0x60/+0x68)`;
* walks the `std::map` at `DAT_1462bc670 + param_2*0x10 + 0x118` and calls
  `FUN_141de4da0(param_1, key, &value, param_2, param_3)`.

**`FUN_141de4da0(renderer, island, nodeVector, layer, technique)`** (`decomp`) — the effect and the
technique are chosen here:

```c
lVar8 = *(longlong *)(DAT_1462bc670 + 0x188 + (longlong)*(int *)(param_2 + 0x2f0) * 8); // effect
...
uVar22 = FUN_141cdd150(lVar8, param_5);        // BeginTechnique(effect, technique)
```

* `DAT_1462bc670` = the terrain renderer singleton; `+0x188 + 8*i` is its effect array.
* `*(int*)(island+0x2f0)` = the material set's `ShaderType` (`terra_01.xml`: `ShaderType 0`), i.e.
  the effect variant is selected by the material set, not by the node.
* `param_5` = the technique index handed down by the pass callback.

**Effect array construction** — `FUN_141da4f80` (renderer `Init`, `decomp`):

```c
FUN_140051850(auStack_28, L"data/shaders/include/constants_terrain.fxh");
FUN_141e9b9b0(DAT_1462bc728, param_1+0x1a0, auStack_28, 0, &DAT_14504cb43, 0, param_1+0x20, 0);
do { FUN_141da5990(param_1, uVar2); uVar2 = uVar2 + 1; } while (uVar2 < 3);
```

`FUN_141da5990(this, i)` (`decomp`) builds variant `i`: it fills a define list from the renderer
flags `this+0x29…+0x34` (`DIFFUSE_ENABLED`, `BUMP_ENABLED`, `NORMAL_ENABLED`, `PARALLAX_ENABLED`,
`SELF_SHADOWING_ENABLED`, `TINT_MAP_ENABLED`, `GRIT_ENABLED`, `CAVITY_MAP_ENBLED`,
`DISABLE_CLUSTERED_SHADING`, `SHOW_WIREFRAME`, `SHOW_TERRAIN_SLOPES`, `SHOW_TERRAIN_ELEVATION`,
`USE_FACE_NORMALS`) plus `TERRAIN_BAKED_TEX_SIZE`, then:

```c
FUN_140051850(str, (&PTR_u_data_shaders_fx_terrain_fx_1451f56f0)[i]);
FUN_141e9b9b0(DAT_1462bc728, param_1 + (i + 0x31) * 8, str, &defines, ...);   // = this+0x188+8i
```

So `+0x188+8i` is the i-th `…/fx/terrain*.fx` path from the pointer table at `0x1451f56f0`
(three variants: the climate/shader-type variants `terrain.fx`, `terrain_arctic.fx`,
`terrain_africa.fx` — the three shipped sources are `data/shaders/fx/terrain*.fx`, see
`docs/anno1800/engine/ENGINE-TERRAIN-SURFACE.md` and `TERRAIN-DEFINES-RE.md`).
The linked effect name `L"l_terrain.fx"` at `0x145201b40` (RD3D-TERRAIN-BAKE §5) is the baked
counterpart of these sources.

**Technique index per pass** (indices from the callback above, names from §6):

| pass | callback | layer → technique |
|---|---|---|
| opaque `0x141c39550` | `(2,2) (0,0) (1,1)` | 2→**2**, 0→**0**, 1→**1** |
| z-prepass `0x141de4180` | `(2,6) (0,5) (1,5)` | 2→6, 0/1→5 |
| shadow `0x141c39400` | `(6,4) (5,3)` | 6→4, 5→3 |
| reflection `0x141c39500` | `(3,7) (4,8)` | 3→7, 4→8 |

⇒ **opaque terrain uses techniques 0, 1 and 2 = `TerrainDefault`, `TerrainDefaultSimple`,
`TerrainDefaultDetailed`** (layer 0 = default, layer 1 = simple, layer 2 = detailed/tessellated).
Layer 2 uses `Topology(6)` (Patch4 hull/domain) while 0/1 use `Topology(7)` (TriList) — see §6.

Per-node constant setup in the same function (`FUN_141de4da0`), two blocks:

* `param_1+0x30`, 0x50 bytes → `cbTerrainRenderParams` (bound at `+0x18`): light direction from
  `DAT_1462bc670+0x38/+0x3c/+0x40/+0x44`, view matrix `job+0xb0`, `job+0x44…0x58`, `job+0x468…0x470`,
  `job+0xa4/0xa8 × job+0xb0` at `+0x70/+0x74`, atlas split ratios `job+0x51c/0x528` at `+0x78/+0x7c`.
* `param_1+0xd0`, 0x3c bytes → `cbTerrainNode` (bound at `+0x88`): `+0xd0` = (chunkX, chunkY, ±1, ±1),
  `+0xe0..0xe8` normal-page params, `+0xec` chunk level, `+0xf0..0xfc` tint-page params,
  `+0x100/0x104` fading, **`+0x108` = `*(u32*)(groundMaterial+0x2c)` = `cTrnBakedTexArrayIndex`**
  (`lVar12 = *(longlong*)(job+0x20)`).

---

## 2. Where the material diffuse textures are bound

### 2.1 At bake time — four single 2D textures per material, not an array, not an atlas

`FUN_141de7470` (`BakeMaterialDiffuse`, `decomp`) binds, per material:

```c
auVar3._0_4_ = (float)*(uint *)(param_2 + 0x80);   // material id
auVar3._4_4_ = *(undefined4 *)(param_2 + 0xa8);    // Repetition
auVar3._8_4_ = *(undefined4 *)(param_2 + 0xac);    // AlphaSharpness
auVar3._12_4_ = 0;
*(undefined1 (*) [16])(param_1 + 0x98) = auVar3;   // cbTerrainBaking +0x00..+0x0F
(**(code**)(**(longlong**)(param_1+0x20)+0x10))(*(longlong**)(param_1+0x20), *(longlong*)(param_2+0x100), 0,0,0xff,0); // cDiffuseTexture
(**(code**)(**(longlong**)(param_1+0x30)+0x10))(*(longlong**)(param_1+0x30), *(longlong*)(param_2+0x110), 0,0,0xff,0); // cSpecTexture
if (BUMP||NORMAL||SELF_SHADOWING) ... param_1+0x28 ← param_2+0x108;   // cHeightTexture
if (NORMAL_ENABLED)               ... param_1+0x38 ← param_2+0x118;   // cNormalTexture
FUN_141e0f100(*(undefined8*)(param_1+0x18), param_1+0x10);            // upload cbTerrainBaking
```

Slot names are from `CTerrainBakeNode::BindMaterial` `0x141de6020` (RD3D-TERRAIN-BAKE §5.3, slot
map `+0x20 cDiffuseTexture / +0x28 cHeightTexture / +0x30 cSpecTexture / +0x38 cNormalTexture`).

### 2.2 At surface draw time — two `Texture2DArray` SRVs

`01_psTerrain.asm` (opaque PS) resource bindings:

```
cBakedDiffTexArray   texture float4 2darray  t14
cBakedSpecTexArray   texture float4 2darray  t15
cNodeNormalMap t0 · cNodeTintMap t1 · cGritDiffuseTex t2 · cNoiseTex2 t3 ·
cTerrainGritTex t9 · cTerrainHeightTex t10 · cTerrainTintTex t11 · cUndiscoveredMask t12
```

The array slice is **per draw**, not per pixel:

```
329:  utof   r5.z, cb1[3].z          ; cbTerrainNode+0x38 = cTrnBakedTexArrayIndex
331:  sample_b_indexable(texture2darray) r6.xyz, r5.xyzx, t14, s9, cb3[26].z
349:  sample_b_indexable(texture2darray) r3.z,   r5.xyzx, t15, s5, cb3[26].z
```

`r5.xy = v2.zw` (the array UVs). **Array size / slice count: UNKNOWN** (see §8) — the per-material
records `material+0x100..0x118` are created with `arraySize = 1` (desc `+0x10 = 0x0001_0001`,
RD3D-TERRAIN-BAKE §7.3), so the "array" the surface samples is not the per-material record.

---

## 3. `cMaterialIDTex` / `cMaterialAlphaTex` — format and dimensions

`01_psBakeSplat.asm` (bake PS, technique `TerrainBakeSplat`) bindings:

```
182:  dcl_resource_texture2d (uint,uint,uint,uint) t3    ; cMaterialAlphaTex
183:  dcl_resource_texture2d (uint,uint,uint,uint) t4    ; cMaterialIDTex
```

* Format: engine enum **`0x15`** (created in `CTerrainIsland::Init` `0x141dd5f60`,
  RD3D-TERRAIN-BAKE §7.4) → index 21 of the table at **`0x1451f5920`** = **`42` = `R32_UINT`**.
  Table dump (`hex 0x1451f5920 0x60`) gives entries 0…15 as
  `0,55,45,20,40,88,28,31,29,87,65,61,49,88,85,46`, identical to RD3D-DEVICE12 §3.7, and the
  shader's `uint` declaration is independent confirmation.
* Dimensions at bind time (`01_psBakeSplat.asm`):
  * position in material-map texels: `194: div r0.yz, v1.xxzx, cb1[2].wwww`
    (`cbTerrainBaking+0x2C` = `cTrnBakeMatTexelSizeWS`, world units per texel),
    clamped at `197: min r0.yz, r0.yzyy, r1.xxyx` to `islandSize-1`.
  * **ID texel** = `floor(pos / cTrnMatIDBlockSize)` — `204: udiv r3.xy, null, r2.xyxx, cb1[8].zzzz`
    (`cbTerrainBaking+0x88` = `cTrnMatIDBlockSize`, `dr3d.data` value 2).
  * **Alpha texel** = `floor(pos)` — `211: ld_indexable(...) r0.y, r2.xyzw, t3.yxzw`.
  ⇒ the ID map is `1/MaterialIDBlockSize` of the material map, the alpha map is full resolution.
  Sizes from `CTerrainIsland::Init`: ID = `(island+0xb4/island+0xbc) × (island+0xb8/island+0xbc)`,
  alpha = `island+0xb4 × island+0xb8` (cells). For a 256×256 material map and block size 2 that is
  128×128 words (IDs, 6 per word) and 256×256 words (alphas, 6 per word).

**Packing (proven, six 5-bit fields, LSB first)** — `01_psBakeSplat.asm`:

```
207:  and  r3.x, r0.y, l(31)                                   ; id0 = word & 31
208:  ubfe r4.xyzw, l(5,5,5,5), l(5,10,15,20), r0.yyyy         ; id1..id4
209:  ubfe r5.z, l(5), l(25), r0.y                             ; id5
212-219: same unpack for the alpha word, then × 0.032258 (1/31)
```

This corrects the "4 ids per word" wording in `TERRAIN-MATERIAL-SET.md`: it is **six** 5-bit ids
(30 of 32 bits used) per ID word, and six 5-bit alphas per alpha word.

---

## 4. Per-material UV transform and mip selection

`01_psBakeSplat.asm`:

```
376:  div r1.xyz, r1.yxzy, cb1[0].yyyy      ; uv = islandPosXZ / Repetition
379:  sample_b_indexable(texture2d) r3.xyzw, r1.zwzz, t1, s8, l(-0.500000)
380-387: two more taps at the other projections, same divisor, same -0.5 LOD bias
```

* `cb1[0].y` = `cbTerrainBaking+0x04` ← `mat+0xa8` (proven in §2.1).
* `mat+0xa8` is `terra_01.xml` `<Repetition>`: `FUN_141d0a770` parses the material entry and stores
  `"Repetition"` at `entry+0x28`, `"AlphaSharpness"` at `entry+0x2c` (`decomp`:
  `FUN_140090960(param_2,"Repetition",param_1+0x28); FUN_140090960(param_2,"AlphaSharpness",param_1+0x2c);`),
  and the entry is copied at `material+0x80` (RD3D-TERRAIN-BAKE §5.1) ⇒ `0x80+0x28 = 0xa8`,
  `0x80+0x2c = 0xac`.
* Three projections are sampled (triplanar): `A = (x/s, -h/s)`, `B = (x/s, -z/s)`, `C = (z/s, -h/s)`
  where `h` is the vertex height (or the page height when displacement is on).
* Mip level: hardware LOD with an explicit **bias of −0.5** on every material tap
  (`sample_b … l(-0.500000)`), wrap sampler `s8` (`cAnisoWrapSampler`).

The blend of the three projections is slope-driven (`01_psBakeSplat.asm`):

```
388:  mul r7.xyz, r7.xyzx, l(16.000000)      ; 16 * diffuse.a of each tap
389-392: log |n| * that, exp                 ; |n_k|^(16 * a_k)
394:  div r0.yzw, r0.yyzw, r1.wwww           ; normalise by the sum
395-397: r3 = Σ w_k * diffuse_k ,  o2 = Σ w_k * spec_k
```

---

## 5. The blend math (corrected from the earlier DX11-only reading)

Per bake draw = one ground material `m` with `materialID = round(cbTerrainBaking+0x00)`;
`FUN_141de7470` loads the descriptor's `<ID>` from `+0x80` (`0x141de751d MOV EAX,[RBP+0x80]`,
`0x141de7523 CVTSI2SS`, `0x141de7544 MOVUPS [RBX+0x98]`). `FUN_141de6d00` walks descriptors
in vector order (`0x141de6f43`..`0x141de6f89`) and selects the enabled bit using that same ID.

```
W = Σ over 4 bilinear taps Σ over k=0..5
         bilin(tap) * (id_k == materialID ? alpha_k/31 : 0)
```

* bilinear taps: `198: frc r1.xy` → `200: mul r0.w, r1.z, r1.w` = (1−fy)(1−fx); taps at
  `(x,y), (x+1,y), (x,y+1), (x+1,y+1)` (lines 220-270 load the ID and alpha word of each tap).
* id test: `276: ieq r3.xyz, r0.xxxx, r3.xyzx` (and 293, 311, 331) → 1.0/0.0, multiplied by the
  alpha of the *same* slot (`281: mul r3.xyz, r3.xyzx, r6.xyzx`) and by the tap weight.
* accumulation: `345: add r0.x, r0.x, r0.y` … ⇒ `r0.x = W`.
* **discard:** `346-348: add r0.y, r0.x, l(-0.020000); lt; discard_nz` ⇒ **a pixel where
  W < 0.02 receives nothing from this material.**
* **no normalisation**: the shader never divides by ΣW; the alphas are authored so the six weights
  sum to ≤ 1 (corpus example: `MaterialAlphas2 = 0x1F`, one slot at 31/31).
* coverage (`BlendSplat`):
  `cov = sat( AlphaSharpness·(sat(diffuse.a) − 1) + W·(AlphaSharpness + 1) )`,
  with `AlphaSharpness = cbTerrainBaking+0x08 = mat+0xac` (5.0 for `m_beach_01`).
  The shipped source says `BlendSplat(diff.a, coverage, alphaSharpness)` (`terrain_baking.fx:360-365`);
  the DX12 bytecode's channel swizzle restores sampled `R,G,B` to `o0.xyz` and uses sampled alpha in
  the coverage arithmetic (e.g. `03a73a...asm:449-454,487-496`). The former DX11-only reading of
  diffuse red as a mask and output `GBA` was incorrect.
* outputs: `o0.rgb = diffuse.rgb`, `o0.a = cov`; `o1` carries height, `o2` gloss/specular, and `o3`
  the optional normal (`terrain_baking.fx:363-367`).
* blend state is now resolved: `sbTerrainSplatBaking` enables blending, uses RGB factors
  `SRC_ALPHA / INV_SRC_ALPHA`, alpha factors `INV_DST_ALPHA / ONE`, and write mask `0x07` (RGB only).
  Ghidra state registration/dispatch: `FUN_141ce2c30` (`0x141ce32b1-0x141ce32d0`) registers the
  enable key; `FUN_141d4c330` routes it and the blend factors to render-target state
  (`0x141d4cb9e-0x141d4cc75`). The compiled effect's state block contains the corresponding keys
  and values. `BlendOp` defaults are not inferred.

Therefore the albedo RGB recurrence in the XZ approximation is
`dst = lerp(dst, diffuse.rgb, cov)` in descriptor/XML order, not a normalized weighted sum.
The render-target alpha channel is masked off; any alpha byte retained by the viewer is only its
own fallback marker, not the engine bake target's alpha.

Surface stage (`01_psTerrain.asm`, technique 0) then decodes the baked array sample into linear
colour and adds grit:

```
332-345: decode (luma/chroma, signed-square) of the t14 sample, then pow 2.2
351-352: grit mask  = sample_l(v2.xy * cb3[27].zw, t9 cTerrainGritTex)
…       : grit overlay blend + tint (t1 cNodeTintMap × t11 cTerrainTintTex), then PBR/lighting
```

---

## 6. `.fxo` technique and pass names

Decoded with `tools\ShaderAudit --file <fxo> --dump <dir>` (FileDB → DXBC) and `fxc`:

**`terrain_baking.fx`** — `data/shaders/cache/1322b0ad…_c157893f…_02e78b44….fxo`
(13 shaders: `vsBaking`, `psBakeSplat`, `hsBaking`, `dsBaking`, `psBakeGritSplat`, `vsBakeDecal`,
`psBakeDecal`, `vsGenerateMip`, `psGenerateMip`, `csCompressBC1` ×2, `csCompressBC4`).
10 techniques, in file order (name lengths from `effect.txt`):

| # | technique | name length |
|---:|---|---:|
| 0 | `TerrainBakeSplat` | 16 |
| 1 | `TerrainBakeSplatDetailed` | 24 |
| 2 | `TerrainBakeGritSplat` | 20 |
| 3 | `TerrainBakeGritSplatDetailed` | 28 |
| 4 | `TerrainBakeDecal` | 16 |
| 5 | `TerrainGenerateMip` | 18 |
| 6 | `TerrainCompressDiffuse` | 22 |
| 7 | `TerrainCompressNormal` | 21 |
| 8 | `TerrainCompressHeight` | 21 |
| 9 | `TerrainCompressSpec` | 19 |

**`l_terrain.fx`** (surface) — `data/shaders/cache/1322b0ad…_8bff39b8…_0094032c….fxo`
(16 shaders: `vsTerrain` ×2, `psTerrain` ×3 distinct blobs, `hsTerrain`, `dsTerrain`, `vsShadow` ×2,
`psShadow`, `hsShadow`, `dsShadow`, `psTerrainNormalsDepth`, `hsTerrainSimple`).
9 techniques, in file order:

| # | technique | name length | topology |
|---:|---|---:|---|
| 0 | `TerrainDefault` | 14 | TriList |
| 1 | `TerrainDefaultSimple` | 20 | TriList |
| 2 | `TerrainDefaultDetailed` | 22 | Patch4 (hs/ds) |
| 3 | `TerrainShadow` | 13 | TriList |
| 4 | `TerrainShadowDetailed` | 21 | Patch4 |
| 5 | `TerrainNormalsDepth` | 19 | TriList |
| 6 | `TerrainNormalsDepthDetailed` | 27 | Patch4 |
| 7 | `TerrainReflectionSimple` | 23 | TriList |
| 8 | `TerrainReflectionDetailed` | 25 | Patch4 |

State blocks in the same effect: `sbTerrain`, `sbTerrainCW`, `sbTerrainReflectionCCW`,
`sbTerrainReflectionCW`, `sbTerrainShadow`, `sbTerrainShadowCW`, `sbTerrainNormalsDepth`,
`sbTerrainNormalsDepthCW`, `sbTexDebug`. Both dumps are the `DIRECTX11` build
(`DX_VERSION=110`, `PS_VERSION=50`).

Technique → pixel-shader blob (inferred from node order and byte sizes): 0 → `psTerrain` 23,212 B
(`b5626bfb16d6957d`), 1 → `psTerrain` 17,104 B (`6b0f134de431be5c`), 2 → the same 23,212 B blob as 0
(identical `SourceHash`), 5 → `psTerrainNormalsDepth` 1,632 B, 6/7/8 → `psTerrain` 17,104 B.

---

## 7. Viewer recipe (what to implement, from the proven steps)

```
for each material m in the set (terra_01.xml, Type 0):
    id_m      = <ID>
    s_m       = <Repetition>
    sharp_m   = <AlphaSharpness>
    diff_m, spec_m = shipped <stem>_diff_0.dds / _spec (BC7)

per pixel p (island-local XZ, height h, normal n):
    for each material m:
        W = 0
        pos = p / MatTexelSizeWS                       # texel space
        for tap in {(0,0),(1,0),(0,1),(1,1)}:
            fx, fy  = frac(pos)
            bw      = bilinear weight of tap
            ids     = MaterialID [ floor(pos / MatIDBlockSize) + tap ]   # R32_UINT
            alphas  = MaterialAlphas[ floor(pos) + tap ]                 # R32_UINT
            for k in 0..5:
                if ((ids >> 5k) & 31) == id_m:
                    W += bw * ((alphas >> 5k) & 31) / 31
        if W < 0.02: continue
        diff = triplanar(diff_m, p / s_m, n, exponent = 16 * diff_m.a)
        spc  = triplanar(spec_m, p / s_m, n, exponent = 16 * spec_m.a)
        cov  = sat( sharp_m*(sat(diff.a) - 1) + W*(sharp_m + 1) )
        dst.rgb = lerp(dst.rgb, diff.rgb, cov)  # sbTerrainSplatBaking, descriptor order
        o1 = height; o2 = gloss/spec; o3 = optional normal
    # then the surface stage: decode baked colour, add grit (cTerrainGritTex), tint, PBR/lighting
```

---

## 8. UNKNOWN

1. **Array size / slice count of `cBakedDiffTexArray` / `cBakedSpecTexArray`.** The surface binds a
   `texture2darray` (proven) and indexes it with `cTrnBakedTexArrayIndex` (proven), but the
   descriptor that creates it was not located: the per-material records `material+0x100..0x118`
   use `arraySize = 1`, and the four slots bound in `FUN_141de4c10` come from
   `*(DAT_1462bc758+0x50…0x68)` whose writer was not traced.
2. **Runtime FXO/PSO variant selection and physical render-target attachments.** The installed cache
   contains many DX12 quality/AA/BAKE_* variants; without the running game's settings/PSO capture,
   static cache presence does not establish which variant is selected or how each symbolic target is
   attached for a particular device.
3. **Semantics of `*(u32*)(groundMaterial+0x2c)`** — the value that becomes
   `cTrnBakedTexArrayIndex` (a material index? a slice per LOD?). `FUN_141de4da0` copies it
   verbatim at `param_1+0x108`; its producer was not traced.
4. **RT identity** of `o0/o1/o2` in `psBakeSplat` (`RenderTargets0 [Type(11), Predefined(16)]`,
   `Predefined(21)` for the grit techniques). The predefined-id namespace was not resolved; the
   ids do not match the `RTT_*` numbering in `RD3D-RTT-DEFINITIONS.md`.
5. **Which `psTerrain` blob each technique binds** — technique names and indices are proven
   (effect.txt name lengths + callback indices); the pass→blob mapping in §6 is inferred from node
   order and matching byte sizes, not read from the pass table values.
6. **Exact decode matrix of the baked albedo** (`0.701 / 0.886 / 0.172 / 0.357` with signed-square
   of `2c−1`, then `pow 2.2`) — the instruction sequence is proven
   (`01_psTerrain.asm:332-345`), its source-space meaning (luma/chroma colour encoding) is inferred.
7. **Layer assignment rule** (which node goes to layer 0/1/2 ⇒ `TerrainDefault` / `…Simple` /
   `…Detailed`). The three-way split and its technique mapping are proven; the selection code
   (`FUN_141ddf4c0` / culling slot 9) was not decompiled here.
8. **Whether `MaterialIDs2` really is 128×128 words for the shipped islands** — the shader proves
   `ID texel = floor(pos / MaterialIDBlockSize)` (i.e. the 1/blockSize relationship), not the
   absolute dimensions; those come from `CTerrainIsland::Init` (`island+0xb4/0xb8/0xbc`).
