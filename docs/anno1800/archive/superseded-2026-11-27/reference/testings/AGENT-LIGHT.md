# Anno 1800 — terrain lighting, recovered from the binary and the shipped shader

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Project: `ghproj_shadermgr` (`Anno1800.exe`), read-only. Shader evidence: the shipped
`.fxo` `data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo`
(case 4 of `AUDIT-SHADERS.md`), shaders `00_vsTerrain`, `01_psTerrain`, `02_psTerrain`
(disassembly: `%TEMP%\shader-audit\dump\case4\shaders\*.asm`).

Every claim below is either an instruction address in `Anno1800.exe` or a line of the
`fxc` disassembly of the shipped bytecode. Where only the constant-buffer *inputs* are
visible and the arithmetic lives in the `.fxo`, that is stated.

---

## 0. Answer in one line

The viewer's invented `0.70 + 0.30*|dot(normal, light)|` is not the engine term. Terrain is
lit by **plain clamped N·L** (`max(dot(N,S), 1e-4)`, no half-Lambert, no `|…|`, no wrap on
the diffuse), times `π` and a `0.25` output scale, plus a **flat ambient colour**
`cLgtAmbient * albedo * (0.30, 0.37, 0.40)` and a grazing-angle specular-cube term.
Net diffuse coefficient = `π/4 ≈ 0.785`.

---

## 1. `<LightDirection>` → constant buffer (task 1)

### 1.1 XML → `CAmbientSettings`

* `FUN_141c70b20` is the ambient-document reader. It reads the vector with
  `FUN_141c240f0(param_2,"LightDirection",param_1+0x6f8)` and then **replicates the same
  12 bytes into three slots**: `+0x6d4`, `+0x6e0`, `+0x6ec`
  (stores at decompiled lines 5150/5153/5155 of `RD3D-SHADOW-WATER-DECOMPILED.txt`; the
  RIP-relative displacements were located in the function at `0x141c7128b` (0x6d4),
  `0x141c712ad` (0x6ec) and `0x141c712b3` (0x6f4) by byte scan).
  → `CAmbientSettings+0x6f8` = authored light direction, `+0x6d4/+0x6e0/+0x6ec` = three
  time-of-day copies (three `DiffuseCubePath0/1/2` moods in the same document).

### 1.2 per-frame recompute — `FUN_141c719f0(CAmbientSettings*, float time)`

* `0x141c719f0` reads `+0x6f8 / +0x6fc / +0x700` (decompiled lines 94–99), converts to
  elevation/azimuth (`FUN_14499a1f0`, `FUN_14499a608`, `FUN_144999cf0`, `FUN_14499aa00`),
  applies the day-cycle angle read from the ambient manager
  `*(*(DAT_1462bc7d0+0x4d60)+0x4d00)` / `+0x4cfc`, and writes the two animated copies:
  `*(u64*)(param_1+0x6d4) = …` (line 145), `*(u64*)(param_1+0x6ec) = …` (line 153).
* temporal damping: `FUN_141e74050(astronomy, CAmbientSettings*)` writes the sun vector into
  `ambient+0x6d4/+0x6dc` from `lVar3+0x1a4/+0x1ac` (decompiled lines 144–145).

So `+0x6d4` is the **live sun vector in the ambient struct**; `+0x6f8` is the authored one.

### 1.3 ambient → the per-frame constant buffer

The ambient graph is evaluated per frame and pushed into a rendering singleton:

* `0x141e448ee` `MOVSD XMM0,[RSI+0x71c]` → `0x141e448f6` `MOVSD [RBX+0x10],XMM0`
  and `0x141e448fb`/`0x141e44901` `[RBX+0x18] ← [RSI+0x724]`
  — the normalised sun vector (`RSI` = ambient manager, `RBX` = `[0x1462bc798]`).
  `RSI+0x71c` is `CAmbientSettings+0x6d4` because the settings live at `RSI+0x48`
  (`0x141c704e0(param_1+0x48,…)` in `FUN_141e43a90`, decompiled line 464).
* `0x141e448e3` `MOVUPS [RBX+0x20] ← [RSI+0xf8]` (= settings `+0xb0`, second colour)
  and `0x141e448d8/0x141e448df` `MOVUPS [RBX+0x30] ← [RSI+0xd8]` (= settings `+0x90`,
  first colour).

`RBX = [0x1462bc798]` is a singleton (`0x141e680dd` `MOV RBX,[0x1462bc798]`), constructed by
`FUN_141e77c20` (sets the vtable `0x145207e18`, size `0x2f0` per its destructor
`FUN_141e77f40`, and `memset(obj+0xb0, 0, 0xa8)` — `MOV R8D,0xa8` at `0x141e77d5c`,
decompiled as `FUN_1443d8b60(param_1+0x16,0,0xa8)` in qword units = byte offset 0xb0).

### 1.4 the CB itself — `FUN_141e678a0`

* `0x141e68674` `MOV R8D,0x2ec` / `0x141e6867a` `MOV RDX,RDI` / `0x141e68680`
  `CALL qword ptr [RAX+0x48]` — a virtual "write" of **748 bytes** into the constant
  buffer object, source `RDI = param_1+0x60` (`puVar1 = param_1+0x60`, decompiled line 61).
  748 = the exact reflected size of `cbPerFrame` (last member ends at 748).
* `0x141e68218` `MOVSD XMM0,[RBX+0xb0]` → `0x141e68220` `MOVSD [RDI+0x130],XMM0`
  and `0x141e68228`/`0x141e6822e` `[RDI+0x138] ← [RBX+0xb8]`
  — **`cbPerFrame.cLgtDirection` (offset 0x130) = singleton+0xb0.**
* `0x141e68234`/`0x141e6823c` `[RDI+0x140] ← [RBX+0xbc]` → `cLgtDirectionInv` (0x140).

### 1.5 `cbPerFrame` layout (from the `.fxo` reflection, `01_psTerrain.asm` lines 32–128)

| offset | field | offset | field |
|---:|---|---:|---|
| 0 | `cTimer` | 304 (0x130) | **`cLgtDirection`** float3 |
| 32 | `cTimeOfDay` | 316 | `cNightGlowBrightness` |
| 48 | `cDayNight` | 320 (0x140) | `cLgtDirectionInv` |
| 64 | `cMtxSkyRotDay` | 332 | `cLgtCamBoundActive` |
| 128 | `cMtxSkyRotNight` | 336 | `cLgtDirectionBound` |
| 224/228/232 | `cSunAO`/`cAOIntensity`/`cSOIntensity` | 348 | `cPrefilteredCubeMapLerpFac` |
| 272/276 | `cWetness`/`cRainDensity` | 352 | `cLgtDirectionUncapped` |
| 284/288 | `cUndiscoveredMaxHeight`/`Color` | 368 (0x170) | **`cLgtAmbient`** float3 |
| 384 (0x180) | **`cLgtDiffuse`** float3 | 396 (0x18c) | `cExposure` |
| 400/404/408 | `cToneMapping*` | 412/416 | `cInvGammaAdjusted`/`cGammaAdjust` |
| 432 (0x1b0) | `cTerrainSize` | 452/456/460 | `cGritTilingRec/AlphaSharpness/Slope` |
| 488 | `cTintUVScale` | 496 (0x1f0) | `cMtxEnvironmentRotation` 4×4 |
| 704/720/736 | `cLeafTint`/`cTrunkTint`/`cGrassTint` | | |

Buffer binding (same file, lines 227–232): `cb0=cbTerrainRenderParams`, `cb1=cbTerrainNode`,
`cb2=cbCamera`, **`cb3=cbPerFrame`**, `cb4=cbShadow`, `cb5=cbPerContext`.

Terrain draw path: `0x141c39550` → `FUN_141de4c10(this,2,2)`, `(this,0,0)`, `(this,1,1)`
(decompiled: three chunk draws, techniques 2/0/1).

---

## 2. The ambient / sky term (task 2)

There is **no hemisphere term, no ambient gradient, no half-Lambert and no wrap** in the
terrain pixel shader. (The complete `psTerrain` body was read — 658 asm lines / 359
instruction slots; `cLgtAmbient` occurs only at asm lines 575–576 and `cLgtDiffuse` only at
593/624, and no sky/hemisphere function is called.) The ambient contribution is a **flat
colour** plus a **grazing-angle specular-cube** term. `01_psTerrain.asm` (identical code in
`02_psTerrain.asm`):

```
572  dp3  r5.x, r2.xyzx, r7.xyzx          ; NdotV  (r7 = final normal, r2 = view dir)
574  mad  r6.xyz, r7.xyzx, -r4.wwww, r2.xyzx   ; R = reflect(V,N)
575  mul  r8.xyz, r3.xywx, cb3[23].xyzx   ; albedo * cLgtAmbient
576  mul  r9.xyz, cb3[23].xyzx, 0.04      ; cLgtAmbient * 0.04
579-581 dp3 r10.x/y/z, -r6, cb3[31..33]   ; -R rotated by cMtxEnvironmentRotation
582-585 lerp(cPrefilteredSpecularCube0, Cube1, cb3[21].w)
587  sample t4 (cPrefilteredBRDF) at (saturate(NdotV), 1-NdotV)
588  r5.xzw = r9*r5.x + r5.z               ; cLgtAmbient*0.04*BRDF.x + BRDF.y
589  r5.xzw *= r6                          ; * specular cube
590-591 * saturate((1-NdotV)*4)
592  mad r5.xyz, r8.xyzx, (0.300000,0.370000,0.400000), r5.xyzx
```

→ **ambient = albedo · cLgtAmbient · (0.30, 0.37, 0.40)
  + saturate((1−N·V)·4) · SpecCube(−R·Renv) · (cLgtAmbient·0.04·BRDF.x + BRDF.y)**

Texture names are from the resource-binding table of the same file (lines 204–226):
`t0 cNodeNormalMap`, `t1 cNodeTintMap`, `t2 cGritDiffuseTex`, `t3 cNoiseTex2`,
`t4 cPrefilteredBRDF`, `t5/t6 cPrefilteredSpecularCube0/1`, `t7 cShadowInformation`,
`t8 cShadowMap`, `t9 cTerrainGritTex`, `t10 cTerrainHeightTex`, `t11 cTerrainTintTex`,
`t12 cUndiscoveredMask`, `t13 cWaterRippleBumpMap`, `t14 cBakedDiffTexArray`,
`t15 cBakedSpecTexArray`.

Direct light (same file):

```
593  mul  r6.xyz, r4.zzzz, cb3[24].xyzx   ; shadowTerm * cLgtDiffuse
594  dp3  r0.y, -cb3[19].xyzx, r0.yzwy    ; dot(-cLgtDirection, vertexNormal)
595-597 r0.y = 0.7 * (1 - that)^2
598-602 N' = normalize(lerp(N_detail, N_vertex, r0.y))
610-611 NdotL = max(dot(N', -cLgtDirection), 0.0001)
638-640 diffuse = albedo * shadow * cLgtDiffuse * NdotL * 3.141593
644  color = (diffuse + spec) * (1 + shadowFilter*gloss*(cCloudShadows.w+2)) + ambient
```

The only "wrapping" in the shader is `wrap(x) = x*(1-k) + k`, `k = (2-gloss)²/8`, used as a
**denominator** for specular energy normalisation (lines 620–627), never as the diffuse term.

---

## 3. Vertex normal or normal map? (task 3) — **both**

* **Vertex normal.** `00_vsTerrain.asm` 263–273: `mad r1.xyz, v1.zyxz, 2, -1` (v1 = the
  vertex attribute `COLOR1`, swizzled `.zyx`, decoded from [0,1]), then
  `dp2 … cb0[2].xy` / `dp2 … cb0[3].xy` (`cTrnIslandMatrix0/1`) and normalise → `o4`.
  `psTerrain` input signature register 4 = `TEXCOORD5`; `v4` is used as the geometric normal.
* **Normal map.** `01_psTerrain.asm` 315–317 samples `t0 = cNodeNormalMap` with the
  *normal-page* UV built from `cb1[1] = cTrnNormalPageParams`, decodes `*2-1` and rotates it
  by `cTrnIslandMatrix0/1` (322–324), then blends it toward the vertex normal with
  `saturate(0.2 - dot(n,V))` (326–328).
* `cNoiseTex2` (`t3`) supplies a 3-tap perturbation (411–417) and `cTerrainHeightTex` (`t10`)
  a slope term (419–441) — detail only.
* The material's `NormalFileName` slot is **not** what psTerrain samples: it is bound by
  `CTerrainGroundMaterial::Bind` (`0x141de8470`, slot `cModelNormalTex`) for the **bake**
  node. The terrain shading normal comes from `cNodeNormalMap` (bound by
  `CTerrainNode::BindMaterial` `0x141de41e0`) + the vertex normal.

---

## 4. Exposure / gamma on terrain colour (task 4) — **none in the terrain pass**

* In both `psTerrain` variants `cExposure` (396), `cToneMappingEnabled/MaxLinear/White`
  (400/404/408), `cInvGammaAdjusted` (412) and `cGammaAdjust` (416) are marked `[unused]`
  by the compiler (`01_psTerrain.asm` lines 73–79, `02_psTerrain.asm` header) and are never
  read in the body. Exposure/tonemap/gamma therefore happen in a later pass, not here.
* The `log … 2.2 … exp` sequences in the body (343–345, 391–393, 404–406, 363–365) are
  **sRGB→linear decodes of the baked albedo/height textures**, not a gamma step on the
  result.
* The last instruction is a plain scale — `01_psTerrain.asm` line 655
  `mul o0.xyz, r0.xyzx, l(0.250000,0.250000,0.250000,0.000000)` — **×0.25** on the final
  colour, after the fog blend `mad r0.xyz, r0.xyzx, v7.xyzx, v8.xyzx` (line 654).
  (`02_psTerrain.asm` ends with the same two instructions.)

---

## 5. The formula (task 5)

```
S  = -cLgtDirection                                  // sun vector, points toward the sun
Ng = normalize(v4.xyz)                               // world vertex normal (COLOR1*2-1 -> island matrix)
Nd = decode(t0 = cNodeNormalMap) * island matrix     // world-space detail normal
w  = 0.7 * (1 - dot(S, Ng))^2
N  = normalize(mix(Nd, Ng, w))
V  = normalize(camPos - worldPos);   H = normalize(V + S)

NdotL = max(dot(N,S), 1e-4);  NdotV = max(dot(N,V), 1e-4)
shadow = cShadowMap 6-tap * cascade test * cloud shadow   // 0..1
albedo = linear(t14 cBakedDiffTexArray) tinted by cNodeTintMap / cTerrainTintTex

ambient = albedo * cLgtAmbient * vec3(0.30,0.37,0.40)
        + saturate((1-NdotV)*4) * SpecCube(lerp(Cube0,Cube1,cPrefilteredCubeMapLerpFac), -R*Renv)
          * (cLgtAmbient*0.04*BRDF.x + BRDF.y)

diffuse = albedo * shadow * cLgtDiffuse * NdotL * PI
spec    = (D^2 / (wrap(NdotL)*wrap(NdotV))) * NdotL * 0.25      // D = rough²/(1+NdotH²(rough⁴-1)),
          * (0.04 + 0.96*exp(-5.55473*VdotH - 6.98316))          //     squared by asm line 629
          * shadow * cLgtDiffuse
          * saturate((1-NdotV)*4)

color = ambient + (diffuse + spec) * (1 + shadowFilter*gloss*(cCloudShadows.w+2))
color = lerp(color, cUndiscoveredColor * saturate(cDayNight.x+0.1), wetness*heightFade)
color = color * v7 + v8                 // distance fade + per-vertex scattering
out   = color * 0.25
```

Net direct-light coefficient: `PI * 0.25 = 0.7854`.

### What the viewer should use instead of `0.70 + 0.30*|dot(n, light)|`

```
S    = normalize(-cLgtDirection)                     // Moderate_01: (0.3284, 0.6293, -0.7043)
N    = normalize(vertexNormal)                       // + normal map blended as in §5 if available
lit  = albedo * cLgtDiffuse * max(dot(N,S), 0.0) * 0.7854
amb  = albedo * cLgtAmbient * vec3(0.30, 0.37, 0.40)
```

Two things follow from the binary and are worth printing as `RenderOmission` until they are
resolved: `cLgtAmbient` and `cLgtDiffuse` (see UNKNOWN #2), and the shadow term.

---

## 6. UNKNOWN

1. **The writer of the derived lighting block `singleton+0xb0…+0x157`.**
   Proven: `cbPerFrame.cLgtDirection/…Inv/…Bound/…Uncapped/cLgtAmbient/cLgtDiffuse/cMtxEnvironmentRotation/cExposure`
   are copied verbatim from `[0x1462bc798]+0xb0/0xbc/0xc8/0xd4/0xe0/0xec/0xf8/0x140`
   (`cLgtDirection` at `0x141e68218`–`0x141e6822e`, `cLgtDirectionInv` at `0x141e68234`/`0x141e6823c`;
   the remaining fields are the `param_1+0x1b0/0x1c0/0x1d0/0x1e0/0x1f0/0x1ec` stores of
   `FUN_141e678a0`, decompiled lines 366–395), and that block is `memset` to 0 by the
   constructor (`0x141e77d5c`, 0xa8 bytes at +0xb0). The function that fills it was not
   found. Tried: a byte-pattern scan for every store encoding of `[reg+0xb0]`
   (`f30f118?b0…`, `f20f118?b0…`, `0f118?b0…`, `f34?0f118?b0…`, `4?0f298?b0…`,
   `c5f?118?b0…`, `c4c1?118?b0…`) over `.text` from `0x141c00000` (82,608,128 bytes scanned,
   SIB-relative forms not matched) — zero hits; `lea reg,[reg+0xb0]` hits inspected
   (e.g. `FUN_141e705c0` = `DistanceCluster_AtlasUpload_*`, not lighting);
   `xref 0x1462bc798` (23 refs: 1 constructor write, 2 writers of the pointer, rest reads).
   **Consequence:** which ambient field becomes `cLgtAmbient` vs `cLgtDiffuse` is not proven
   from the CPU side; only the shader semantics (§2) are.
2. **`cLgtAmbient` / `cLgtDiffuse` values for Moderate_01.** They are graph-curve evaluations,
   not XML constants: `FUN_141c719f0` evaluates the graph object at `ambient+0x80` into
   `ambient+0x90..0x9c` and a second graph at `ambient+0x80+0x1e4` into `ambient+0xb0..0xbc`,
   each multiplied by the variance factors at `+0xa0..0xac` / `+0xc0..0xcc`. The curve→field
   mapping (which is `AmbientGraph`, which is `SunColorGraph` — both strings exist at
   `0x1451e8888` and `0x1451e8450`) was not proven.
3. **Technique → psTerrain variant.** `0x141c39550` draws techniques 2/0/1; the effect holds
   two `psTerrain` bytecodes (23,212 B and 17,104 B). The lighting block is line-for-line
   identical in both (`01` vs `02`), so the formula is unaffected by which is used.
4. **Post-pass exposure/tonemap/gamma.** Proven unused *in* `psTerrain`; the pass that applies
   them was not examined, so the final screen-space mapping of the ×0.25 colour is unknown.
5. **Class name of the singleton at `0x1462bc798`** (vtable `0x145207e18`, `0x2f0` bytes,
   constructor `0x141e77c20`). No RTTI name in the binary.
