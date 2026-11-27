# Engine terrain splat bake — `psBakeSplat`, the 4-target bake, and what the surface shader really reads

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Answer to: *"the engine bakes one splat per material into a texture array with triplanar sampling and
per-pixel coverage, and the surface shader samples that array; this viewer samples the material
diffuse per vertex."*

Half of that sentence is right, and the half that is wrong changes what has to be built.

| # | Claim in the omission text | Verdict | Evidence |
|---|---|---|---|
| 1 | one bake **per material** | **right** | `terrain_baking.fx:285-298` — one material id per draw, `clip(coverage - 0.02)` |
| 2 | into **a texture array** | **wrong as stated** — the per-material bake writes a **4-target MRT set** (`RTT_TERRAIN_BAKE`, 512×512); the array dimension is *not* per material | `terrain_baking.fx:182-191` (`SV_Target(0..3)`), `FUN_141de8af0 @141de8af0` (512×512, 4 named targets), `constants_terrain.fxh:48` (`cTrnBakedTexArrayIndex` is per **node**) |
| 3 | **triplanar** sampling | **right, but at bake time only** | `terrain_baking.fx:77-137` (`SampleTextures`), `functions_terrain.fxh:37-51`; the surface shader samples one 2D UV, `terrain.fxh:1060` |
| 4 | **per-pixel coverage** | **right, but at bake time only** | `psBakeSplat` runs per pixel of the bake target (`:285-369`); the surface shader never decodes ids — `GetMaterialCoverage` appears in `terrain_baking.fx:293,390` and `prop_generate.fx:403` only |
| 5 | the surface shader samples **that array** | **right** | `terrain.fxh:1060`, `:1093`, `:1246`, `constants_terrain.fxh:58-61` |

So the gap is **not** "sample an array instead of a per-vertex colour". It is: *four channels*
(albedo / height / gloss / normal) instead of one, *triplanar material projection* instead of one XZ
projection, *sequential alpha-blended over-compositing* instead of a normalised weighted sum, and
*BC1-YCC* storage. The array is a per-node lookup and buys nothing on its own.

Everything below is quoted from shipped source or from a decompiled line with its address. Where a
step was not located it says **UNKNOWN** instead of a number.

---

## 0. Method

* Shader source: `data/shaders/fx/terrain_baking.fx` (42,828 B, archive 1, offset 9,203,522,875,
  sha256 `732fb197e8c2ec31` — same file `docs/anno1800/engine/TERRAIN-BAKE.md` identified) plus
  `data/shaders/include/{functions_terrain,functions_terrain_internal,constants_terrain,defines,functions}.fxh`,
  extracted to `%TEMP%\opencode\shaders-src\data\shaders\`.
* Binary: PyGhidra on `Anno1800.exe`, imagebase `0x140000000`. `ghproj_terrain` was held by another
  process for the whole session (`LockException` after `ANNO_LOCK_WAIT=180`), so the work ran on a
  private copy `ghproj_splat` made from `ghproj_anim` (same 272,536 functions, symbol-annotated).
  The authoritative `ghproj` was not opened.
* Not used: a debugger. No live values, no breakpoints — AGENTS.md forbids it and it crashed the
  game once.

---

## 1. The bake pass — techniques 0 and 1

`terrain_baking.fx:1081-1109`:

```hlsl
1081: technique TerrainBakeSplat
1082: {
1083: 	RenderTarget = RTT_TERRAIN_BAKE;
1084: 	Topology     = TriList;
1085: 	VertexLayout = NuggetsVertex;
1086:
1087: 	pass p0
1088: 	{
1089: 		SetStateBlock(sbTerrainSplatBaking);
1090: 		SetVertexShader(vsBaking());
1091: 		SetPixelShader(psBakeSplat());
1092: 	}
1093: }
1094:
1095: technique TerrainBakeSplatDetailed
1096: {
1097: 	RenderTarget = RTT_TERRAIN_BAKE;
1098: 	Topology     = Patch4;
1099: 	VertexLayout = NuggetsVertex;
1100:
1101: 	pass p0
1102: 	{
1103: 		SetStateBlock(sbTerrainSplatBaking);
1104: 		SetVertexShader(vsBaking());
1105: 		SetHullShader(hsBaking);
1106: 		SetDomainShader(dsBaking);
1107: 		SetPixelShader(psBakeSplat());
1108: 	}
1109: }
```

Technique 0 and technique 1 are the **same pixel shader**; they differ only in whether the terrain
patch is tessellated (`Patch4` + `hsBaking`/`dsBaking`, which pass through at
`terrain_baking.fx:228-270` with all edge factors 1). Both draw the **terrain vertex buffer**
(`VertexLayout = NuggetsVertex`), not a full-screen quad.

The state block (`terrain_baking.fx:1068-1076`):

```hlsl
1068: renderstateblock sbTerrainSplatBaking
1069: {
1070: 	CullMode		 = NONE;
1071: 	ZEnable			 = FALSE;
1072: 	ZWriteEnable	 = FALSE;
1073: 	ColorWriteEnable = 0x7;				// (RGB only, without alpha)
1074:
1075: 	STANDARD_ALPHA_BLEND_STATES;
1076: }
```

with (`defines.fxh:258-263`):

```hlsl
258: #define STANDARD_ALPHA_BLEND_STATES				\
259: 	AlphaBlendEnable		 = TRUE;			\
260: 	SrcBlend				 = SRC_ALPHA;		\
261: 	DstBlend				 = INV_SRC_ALPHA;	\
262: 	SrcBlendAlpha			 = INV_DST_ALPHA;	\
263: 	DstBlendAlpha			 = ONE;
```

**`ColorWriteEnable = 0x7` is a hard fact the viewer must copy:** the shader returns
`float4(diff.rgb, finalAlpha)` to all four targets (`:363-368`) but the alpha channel is masked out,
so the coverage survives only as the *alpha weight of the RGB blend*, not as a stored alpha. Any
"read `cBakedDiffTexArray.a` as coverage" path is inventing data — including the viewer's current
`baked.a > 0.5f` test (`Dx12Viewer.cs:242`).

### `psBakeSplat` in full (`terrain_baking.fx:285-369`)

```hlsl
285: void psBakeSplat(in VSOutBaking input, out PSOutBaking output)
286: {
287: 	uint   materialID  = uint(round(cTrnBakeSplatData.x));
288: 	float2 matTexCoord = input.PositionWS.xz / cTrnBakeMatTexelSizeWS;
289:
290: 	// Fix: Repeat material map's last row/column (material map's size is 2^n, but should actually be 2^n+1)
291: 	matTexCoord = min(matTexCoord, (cTrnIslandSize / cTrnBakeMatTexelSizeWS) - float2(1, 1));
292:
293: 	float coverage = GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize);
294:
295: // 	// Boost coverage a bit: This reduces the base-color-looking-through problem
296: // 	coverage = AbsPow(coverage, 0.8);
297:
298: 	clip(coverage - 0.02);
299:
300: 	const float bias = -0.5;
301:
302: 	float repetition	 = cTrnBakeSplatData.y;
303: 	float alphaSharpness = cTrnBakeSplatData.z;
304:
305: 	float3 normalWS = normalize(input.NormalWS.xyz);
306:
307: 	DYNAMIC_BRANCH_HINT
308: 	if (cTrnBakeDisplacementEnabled)
309: 	{
310: 		// If displacement mapping with tessellation is active: Must respect all the small
311: 		// height/normal differences, otherwise the baked texture appear stretched at displacement borders.
312: 		GetHiResPositionNormal(input.PositionWS, normalWS);
313: 	}
314:
315: 	float3 texCoord = input.PositionWS / repetition;
316:
317: 	// Flip V coordinate
318: 	texCoord.y = -texCoord.y;
319:
320: 	// Sample material textures (diffuse, height)
321: 	float4 diff;
322: 	float  height;
323: 	float3 gloss;
324: 	float3 norm;
325: 	SampleTextures(diff, height, gloss, norm, texCoord, normalWS, bias, normalize(input.NormalWS));
...
361: 	float finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness);
362:
363: 	output.Color0 = float4(diff.rgb,   finalAlpha);
364: 	output.Color1 = float4(height.rrr, finalAlpha);
365: 	output.Color2 = float4(gloss.rgb,  finalAlpha);
366: #ifdef BAKE_NORMAL_MAP
367: 	output.Color3 = float4(norm,	   finalAlpha);
368: #endif
369: }
```

Read it as a per-pixel operation on the bake target:

1. `materialID` comes from a **constant** (`cTrnBakeSplatData.x`) — one draw per material.
2. The material map is looked up by **world position**, not by the target's UV:
   `matTexCoord = PositionWS.xz / cTrnBakeMatTexelSizeWS` (`:288`), clamped to the last row/column
   because the map is 2^n but should be 2^n+1 (`:290-291`).
3. `coverage` is the interpolated coverage of that one material at that texel.
4. `clip(coverage - 0.02)` discards the texel entirely below 2 % — no write, no blend, so the
   previous material's colour survives. This is what makes the bake a **per-pixel coverage test**.
5. The material's own textures are sampled at `PositionWS / repetition` (`:315`) — the material's
   tiling is in **world units**, `repetition` being `cTrnBakeSplatData.y`.
6. `finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness)` — the material texture's own alpha
   modulates the coverage (`functions_terrain.fxh:25-32`):

```hlsl
25: float BlendSplat(float diffuseAlpha, float coverage, float sharpness)
26: {
27: 	// Lerp between (sh*a - sh) and (sh*a + 1)
28: 	// Return sharpness * diffuseAlpha + lerp(-sharpness, 1, coverage);
29:
30: 	// Is the same as:
31: 	return saturate(sharpness * (saturate(diffuseAlpha) - 1) + (sharpness + 1) * coverage);
32: }
```

7. That alpha drives a `SRC_ALPHA / INV_SRC_ALPHA` blend into all four targets.

**Consequence the viewer does not reproduce:** the composite is a *sequential "over"* in draw order.
The viewer instead sums `w·colour` and divides by `Σw` (`TerrainMaterialColors.cs:349` and `:313`),
i.e. a normalised weighted average. Where coverages sum to ≈1 the two agree; where they overlap they
do not, and the engine's result depends on the material draw order.

---

## 2. The render targets — size, count, format

`RTT_TERRAIN_BAKE` is defined by `FUN_141de8af0 @141de8af0` (body `141de8af0..141de9a4f`), which
builds one descriptor per target and hands the name list to `FUN_141ebe620` with an RTT index.

### 2.1 Size: 512 × 512

```
141de8bd8   MOV dword ptr [RSP + 0x40],0x200      ; descriptor +0x00 = width  = 512
141de8be0   MOV dword ptr [RSP + 0x44],0x200      ; descriptor +0x04 = height = 512
```

The same two values are copied into every per-target descriptor copy (the decompiled
`uStack_138/uStack_134 = (uint)uStack_2f8 / uStack_2f8._4_4_` pairs, `FUN_141de8af0`), so all targets
are 512×512. The shader agrees: `terrain.fxh:916` normalises effects to a 256² reference with
`float texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256.0;` — `TERRAIN_BAKED_TEX_SIZE` is a compile-time
define injected by the engine (it is **not** in any shipped `.fxh`), and 512 makes `texSizeFactor = 2`.

### 2.2 Slice count inside one RTT: 4 (MRT), not per material

`terrain_baking.fx:182-191`:

```hlsl
182: struct PSOutBaking
183: {
184: 	float4 Color0 : SV_Target(0);	///< Albedo
185: 	float4 Color1 : SV_Target(1);	///< Height
186: 	float4 Color2 : SV_Target(2);	///< Gloss
187:
188: #ifdef BAKE_NORMAL_MAP
189: 	float4 Color3 : SV_Target(3);	///< Normal
190: #endif
191: };
```

and the creation site — four names, one RTT index `0x11`:

```
141de902b   CALL 0x141ebe620          ; R9D = 0x11 = RTT_TERRAIN_BAKE, 4 names:
                                     ;   "TerrainBakingDiff0"   (145201f28)
                                     ;   "TerrainBakingHeight0" (145201f10)
                                     ;   "TerrainBakingGloss0"  (145201fe0)
                                     ;   "TerrainBakingNormal0" (145201fc8)
141de936b   CALL 0x141ebe620          ; R9D = 0x12 = RTT_TERRAIN_GRIT_BAKE, 3 names
                                     ;   Diff0 / Height0 / Gloss0   (no normal — psBakeGritSplat has 3 outputs)
141de99ad   MOV  R9D,0x13             ; 0x13 = RTT_TERRAIN_BAKE_COMPRESS, 1 name "TerrainBakingCompress" (145202000)
```

RTT index → name is `docs/anno1800/engine/TERRAIN-BAKE.md:16` / the engine's own string table
(`RTT_TERRAIN_BAKE` = slot 17, `RTT_TERRAIN_GRIT_BAKE` = 18, `RTT_TERRAIN_BAKE_COMPRESS` = 19, from
the 29-entry table at `0x145f04be0`). `FUN_141ebe620` stores the created object into that table:
`param_1[(longlong)param_4 + 0x54]` for `param_4 < 0x1c` (`FUN_141ebe620`), and `FUN_141ebe730`
clears `param_1 + 0x2a0 + i*8` for `i < 0x1d` — 29 RTT slots, 0x2a0 = 0x54*8.

### 2.3 The second name set (`…1`)

After the `0x12` call the same function builds `TerrainBakingDiff1 / Height1 / Gloss1 / Normal1`
(all four exist: `145201fb0`, `145201f98`, `145202030`, `145202018`) and creates a 4-target group
through the generic factory instead of `FUN_141ebe620`:

```
141de93bf   MOV qword ptr [RBP + 0x200],RAX       ; the 4-name array is assembled
             ...  (**(code **)(*DAT_1462bc750 + 0xb0))(...)      ; factory
             ...  (*(code *)(*obj)[3])(obj, &names, 0)           ; init
141de9...   MOV [param_1 + 0x1a8], obj
```

That object is **not** registered in the 29-entry RTT table, i.e. it is a private target group of the
terrain bake owner, not an `RTT_*`. `docs/anno1800/engine/TERRAIN-BAKE.md:25` reads `0/1` as a **double buffer**;
that is consistent with the two groups (one addressable as `RTT_TERRAIN_BAKE`, one private), but the
code that flips between them was **not located** → the double-buffer reading stays *inferred*.

### 2.4 Formats — engine ids at descriptor `+0x18`

Each descriptor copy overrides one dword at `+0x18`:

| Target | Instruction | Value | Engine format id → DXGI |
|---|---|---|---|
| `TerrainBakingDiff0` | base descriptor (`uStack_2e4 = 0x600000002` in `FUN_141de8af0`) | `0x06` | 6 → 28 `R8G8B8A8_UNORM` |
| `TerrainBakingHeight0` | `141de8e02  MOV dword ptr [RBP+0xa8],0xb` | `0x0b` | 11 → 61 `R8_UNORM` |
| `TerrainBakingGloss0` | `141de8ee6  MOV dword ptr [RBP+0x38],0xc` | `0x0c` | 12 → 49 `R8G8_UNORM` |
| `TerrainBakingNormal0` | `141de8fae  MOV dword ptr [RBP-0x38],0x6` | `0x06` | 6 → 28 `R8G8B8A8_UNORM` |
| `TerrainBakingCompress` | `141de996f  MOV dword ptr [RBP-0x38],0x1c` | `0x1c` | 28 → 12 `R16G16B16A16_UINT` |

The engine-id → DXGI table is `0x1451f5920`, verified in `docs/anno1800/readers/READER-DDS.md` §3.4 (closure check:
`28→0x06→28`, `12→0x1c→12`, …). The RTT path converts through it, e.g.
`rd3d::CFrameBuffer12::Create @141d60be0` reads `(&DAT_1451f5920)[*(int *)(lVar3 + 0x14)]` at
`141d60dc9`, `141d60fd0`, `141d6119e`.

Four independent checks that `+0x18` is a **blendable LDR format id** and not a DXGI enum:

1. `STANDARD_ALPHA_BLEND_STATES` requires blendable targets. Read as DXGI, `0x0c` = 12 =
   `R16G16B16A16_UINT`, which D3D12 **cannot** blend — impossible.
2. Read as engine ids, the set is `RGBA8 / R8 / RG8 / RGBA8` — exactly the channels the shader
   writes: albedo `.rgb`, height `.rrr` (`:364`), gloss `.rgb` where the arctic path only uses
   `.rg` (`terrain.fxh:1296-1302`).
3. The engine's own shader comment calls the baked target LDR: *"the baked material tinting is
   implicitly saturated, too (because the baked texture format is LDR, not HDR)"*
   (`functions_terrain.fxh:365-366`).
4. The compress staging target must accept `uint4` writes (`terrain_baking.fx:953`
   `cCompressDstTex[dtID.xy] = uint4(maxInt, minInt, indices[0], indices[1]);`) = 16 B/texel =
   `R16G16B16A16_UINT` = engine `0x1c`, and its size is `>>2` (below).

**Status: high-confidence inference.** The instruction that reads `+0x18` inside the RTT-descriptor
consumer was not located (see UNKNOWN U2); the four checks above are what replaces it.

`TerrainBakingCompress` is the BC-block staging target — 128×128:

```
141de9967   SHR dword ptr [RBP + -0x50],0x2      ; width  512 >> 2 = 128
141de996b   SHR dword ptr [RBP + -0x4c],0x2      ; height 512 >> 2 = 128
141de9976   OR  dword ptr [RBP + -0x30],0x200     ; flags |= 0x200  (UAV-write capable — inferred)
```

128×128 × 16 B = 262,144 B. `csCompressBC1` writes one `uint4` per 4×4 block (`terrain_baking.fx:953`),
so a 512² target is 128×128 blocks × 16 B = 262,144 B of staging for a BC1 payload of
128×128 × 8 B = 131,072 B. The staging surface is sized for exactly one 512² BC target — which is
why it is created once and reused by all four compress passes.

---

## 3. Per-pixel coverage from `MaterialIDs2` / `MaterialAlphas2`

The 6 × 5-bit unpack, `functions_terrain_internal.fxh:54-69`:

```hlsl
54: void SampleMaterialIDs(uint2 texelPos, out uint3 matIDsPart1, out uint3 matIDsPart2, uint matIDBlockSize)
55: {
56: 	texelPos /= matIDBlockSize;
57:
58: 	// Sample texel
59: 	uint packedMatIDs = TEXELFETCH2D(cMaterialIDTex, texelPos, 0).r; // Texture format is RF_R32_UINT
60:
61: 	// Unpack (5 bit per material ID)
62: 	matIDsPart1.x = (packedMatIDs      ) & uint(31);
63: 	matIDsPart1.y = (packedMatIDs >>  5) & uint(31);
64: 	matIDsPart1.z = (packedMatIDs >> 10) & uint(31);
65:
66: 	matIDsPart2.x = (packedMatIDs >> 15) & uint(31);
67: 	matIDsPart2.y = (packedMatIDs >> 20) & uint(31);
68: 	matIDsPart2.z = (packedMatIDs >> 25) & uint(31);
69: }
```

```hlsl
74: void SampleMaterialAlphas(uint2 texelPos, out float3 alphasPart1, out float3 alphasPart2)
75: {
76: 	// Sample
77: 	uint packedAlphas = TEXELFETCH2D(cMaterialAlphaTex, texelPos, 0).r; // Texture format is RF_R32_UINT
78:
79: 	// Unpack (5 bit per material ID)
80: 	alphasPart1.x = float((packedAlphas      ) & uint(31)) / 31.0;
81: 	alphasPart1.y = float((packedAlphas >>  5) & uint(31)) / 31.0;
82: 	alphasPart1.z = float((packedAlphas >> 10) & uint(31)) / 31.0;
83:
84: 	alphasPart2.x = float((packedAlphas >> 15) & uint(31)) / 31.0;
85: 	alphasPart2.y = float((packedAlphas >> 20) & uint(31)) / 31.0;
86: 	alphasPart2.z = float((packedAlphas >> 25) & uint(31)) / 31.0;
87: }
```

Note the asymmetry (already documented in `docs/anno1800/island/MATERIAL-ID-SPACE.md` §1): the **ids** are fetched at
`texelPos / matIDBlockSize` (`:56`), the **alphas** at the undivided texel (`:77`). Two rasters, two
resolutions.

The per-pixel 2×2 fetch, `functions_terrain_internal.fxh:107-141`:

```hlsl
107: MatCoverageInfo GetMaterialCoverageInfo(float2 texCoord, uint matIDBlockSize)
108: {
109: 	MatCoverageInfo result;
110:
111: 	uint2 texelOffsets[4];
112: 	texelOffsets[0] = uint2(0, 0);
113: 	texelOffsets[1] = uint2(1, 0);
114: 	texelOffsets[2] = uint2(0, 1);
115: 	texelOffsets[3] = uint2(1, 1);
116:
117: 	float2 fuv = frac(texCoord); // Fractional UV part
118:
119: 	// Build bi-linear lerp factors
120: 	result.BilerpFactors[0] = (1 - fuv.x) * (1 - fuv.y);
121: 	result.BilerpFactors[1] = (    fuv.x) * (1 - fuv.y);
122: 	result.BilerpFactors[2] = (1 - fuv.x) * (    fuv.y);
123: 	result.BilerpFactors[3] = (    fuv.x) * (    fuv.y);
...
136: 		SampleMaterialIDs(   uint2(texCoord) + texelOffsets[i], result.MatIDs1[i], result.MatIDs2[i], matIDBlockSize);
137: 		SampleMaterialAlphas(uint2(texCoord) + texelOffsets[i], result.Alphas1[i], result.Alphas2[i]);
```

and the weight combination, `:147-168`:

```hlsl
147: float GetCoverageFromInfo(uint materialID, MatCoverageInfo matCovInfo)
148: {
149: 	float coverage = 0.0;
150:
151: 	STATIC_LOOP_HINT
152: 	for (int i = 0; i < 4; ++i)
153: 	{
154: 		// Create a mask: For every one of the 3 materials on this texel: Is it the material ID we are looking for or not?
155: 		bool3 isMatIDMask1 = equal(matCovInfo.MatIDs1[i], ToUInt3(materialID));
156: 		bool3 isMatIDMask2 = equal(matCovInfo.MatIDs2[i], ToUInt3(materialID));
157:
158: 		// Modulate with the material's alpha
159: 		float3 alphaMask1 = float3(isMatIDMask1) * matCovInfo.Alphas1[i] * matCovInfo.BilerpFactors[i];
160: 		float3 alphaMask2 = float3(isMatIDMask2) * matCovInfo.Alphas2[i] * matCovInfo.BilerpFactors[i];
161:
162: 		// Extract the non-null slot's alpha
163: 		coverage += alphaMask1.x + alphaMask1.y + alphaMask1.z;
164: 		coverage += alphaMask2.x + alphaMask2.y + alphaMask2.z;
165: 	}
166:
167: 	return coverage;
168: }
```

`GetMaterialCoverage` (`:173-178`) is just those two calls. So the whole per-pixel coverage is:
**6 slots × 4 neighbours, each slot contributing `alpha/31 × bilerp` when its 5-bit id equals the
drawn material id; sum.** No normalisation — the sum can exceed 1 if the same id appears in two slots
of one texel.

---

## 4. Triplanar — the weights and the scale

`SampleTextures`, `terrain_baking.fx:77-137` (abridged to the mapping and the blend):

```hlsl
77: void SampleTextures(out float4 diff, out float height, out float3 gloss, out float3 norm, float3 texCoord, float3 normalWS, float bias, float3 vertexNormalWS)
78: {
79: 	// Tri-planar texture mapping
80: 	// (map from x/y/z and blend based on vertex normal and coverage map)
81: 	float2 texCoordZY = texCoord.zy;
82: 	float2 texCoordXZ = texCoord.xz * float2(1, -1);
83: 	float2 texCoordXY = texCoord.xy;
84:
85: 	float4 diffX	= SAMPLETEXTURE2D_BIAS(cDiffuseTexture, cAnisoWrapSampler, texCoordZY, bias);
86: 	float4 diffY	= SAMPLETEXTURE2D_BIAS(cDiffuseTexture, cAnisoWrapSampler, texCoordXZ, bias);
87: 	float4 diffZ	= SAMPLETEXTURE2D_BIAS(cDiffuseTexture, cAnisoWrapSampler, texCoordXY, bias);
...
130: 	// Weight every texture
131: 	float3 w = GetTriPlanarWeights(normalWS.xyz, diffX.a, diffY.a, diffZ.a);
132:
133: 	diff   = (w.x *   diffX) + (w.y *   diffY) + (w.z *   diffZ);
134: 	height = (w.x * heightX) + (w.y * heightY) + (w.z * heightZ);
135: 	gloss  = (w.x *  glossX) + (w.y *  glossY) + (w.z *  glossZ);
136: 	norm   = (w.x *   normX) + (w.y *   normY) + (w.z *   normZ);
137: }
```

The weights, `functions_terrain.fxh:37-51`:

```hlsl
37: float3 GetTriPlanarWeights(float3 vertexNormalWS, float diffAlphaX, float diffAlphaY, float diffAlphaZ)
38: {
39: 	// Weight every texture
40: 	float3 w = abs(vertexNormalWS.xyz);
41:
42: 	// Improve blending on 45° borders: use coverage map (stored in diffuse alpha)
43: 	w = AbsPow(w, 16 * float3(diffAlphaX, diffAlphaY, diffAlphaZ));
44:
45: 	// Ensure that all weights sum up to 1.0
46: 	float weightSum = w.x + w.y + w.z;
47:
48: 	w /= weightSum;
49:
50: 	return w;
51: }
```

`AbsPow(f, e) = pow(abs(f), e)` (`functions.fxh:27-30`), so the exponent is `16 × the material
texture's own alpha` per axis: an opaque material (α = 1) gets exponent 16 and therefore a hard
axis choice; a cut-out material (α = 0) degenerates to exponent 0, i.e. all three planes weighted
equally. That is the "45° border fix".

**The scale** is `repetition`, `terrain_baking.fx:315-318`:

```hlsl
315: 	float3 texCoord = input.PositionWS / repetition;
316:
317: 	// Flip V coordinate
318: 	texCoord.y = -texCoord.y;
```

`repetition = cTrnBakeSplatData.y` (`:302`) — per material, in world units, i.e. one texture repeat
per `repetition` WS. The viewer already parses exactly this value out of the material set
(`<Repetition>`, `TerrainMaterialColors.cs:645`) and uses it at `:340`/`:472`.

Triplanar needs a **normal**, and at bake time that normal is either the interpolated vertex normal
(`:305`) or, with displacement on, the page normal (`:307-313` → `GetHiResPositionNormal`, `:142-160`).

---

## 5. The bake dispatch — draw, not compute

| Question | Answer | Evidence |
|---|---|---|
| compute or draw? | **draw** — geometry, one pass per material | `terrain_baking.fx:1081-1109` (`VertexLayout = NuggetsVertex`, `TriList`/`Patch4`, `vsBaking`/`psBakeSplat`). The only compute shaders in the file are the BC compressors: `[numthreads(16,16,1)]` at `:723-724` and `:958-959` |
| what geometry? | the terrain nugget vertex buffer, re-projected into texture space | `vsBaking`, `:196-216`: `output.PositionPS = float4(texCoord * 2.0 - 1.0, 0.5, 1.0)` (`:206`), with `texCoord` from the packed vertex (`:203-204`, `UNPACK_TEXCOORD_U/V` = `functions_terrain_internal.fxh:9-10`) |
| how many draws? | one per **material present**, per bake, into the same target | `materialID = cTrnBakeSplatData.x` (`:287`) is a constant; `clip(coverage - 0.02)` (`:298`) makes absent materials free |
| how many **slices** for a 37-material set? | **not 37.** The material count does not enter the slice index at all | the only per-slice selector is `cTrnBakedTexArrayIndex` (`constants_terrain.fxh:48`), written per **terrain node**, and it indexes the four arrays (`:58-61`) |
| where does the slice count come from? | **UNKNOWN** — the allocation site was not located (U1) | two target name sets (`…0`, `…1`) are created (`§2.3`); nothing in `FUN_141de8af0` declares an array size |

So for `terra_01.xml` (37 materials, 28 with a terrain `FileName` — `docs/anno1800/engine/TERRAIN-BAKE.md:268`), a
full bake is **≤ 28 geometry draws per slice** (one per terrain material that covers anything), each
one an alpha-blended "over" into the same 512×512×4 set. The 5-bit id space caps the number of
distinct painted ids at 31 anyway.

Whether the 512² target covers the **whole island** or **one node** is the one dispatch detail that
matters for quality and that the shader alone does not settle. Three shader facts point at *per node*:

* `terrain.fxh:910-916` derives both `texelSize = 1 / TERRAIN_BAKED_TEX_SIZE` and
  `texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256`, then multiplies parallax and self-shadow distances
  by `chunkSizeFactor = 1 / GetChunkLevelSizeFactor()` (`:907`) — a chunk-relative factor only makes
  sense if the baked texel size is chunk-relative;
* the bake's own UV comes from the vertex (`terrain_baking.fx:203`), i.e. whatever UV space the
  terrain vertex buffer carries;
* `cTrnBakedTexArrayIndex` lives in `cbTerrainNode` (`constants_terrain.fxh:41-49`), the per-node
  constant buffer.

**Status: inferred, not proven.** The decisive test is a data test, not a decompile: dump one
terrain node's `Texcoord-u/v` range from `meshes/*.tmc` and see whether it spans 0..1 per node or
0..1 across the island. The viewer already decodes those vertices
(`src/IslandEditor.Core/Data/TerrainVertexAttributeCodec.cs`), so this is a one-hour check — put it
in the UNKNOWN list until it is run.

---

## 6. What the surface shader does with the array

`constants_terrain.fxh:48` and `:58-61`:

```hlsl
48: 	uint   cTrnBakedTexArrayIndex;		///< Index into the baked texture arrays (cBakedDiffTexArray etc.) to use for this node
...
58: 	shared Texture2DArray cBakedDiffTexArray;	///< Baked diffuse texture array
59: 	shared Texture2DArray cBakedHeightTexArray;	///< Baked height texture array
60: 	shared Texture2DArray cBakedSpecTexArray;	///< Baked glossiness texture array
61: 	shared Texture2DArray cBakedNormalTexArray;	///< Baked normal texture array
```

The albedo fetch, `terrain.fxh:1056-1079`:

```hlsl
1056: #ifdef DIFFUSE_ENABLED
1057:
1058: 	#ifdef BAKE_YCC_COMPRESSED
1059: 	{
1060: 		float3 ycc = SAMPLETEXTURE2DARRAY_UPSCALED(cBakedDiffTexArray, cAnisoMirrorSampler, texCoord, cTrnBakedTexArrayIndex).rgb;
1061:
1062: 		#ifdef BAKE_POW2
1063: 			ycc.xz = ycc.xz * 2 - 1;
1064: 			ycc.xz = Pow2(ycc.xz) * sign(ycc.xz);
1065: 			ycc.xz = ycc.xz * 0.5 + 0.5;
1066: 		#endif
1067:
1068: 		ycc = ycc.yxz;
1069: 		float3 rgb = YCCtoRGB(ycc);
1070:
1071: 		// Clamp at 0.0
1072: 		rgb = max(rgb, float3(0, 0, 0));
1073:
1074: 		albedo = GammaToLinear(rgb);
1075: 	}
```

Three things to notice:

1. **One 2D UV, one sample.** `texCoord` is `input.TexCoord.xy` (`:899-900`), produced by the vertex
   shader from the packed nugget UV (`:582-583`). **No triplanar here** — `TRI_PLANAR_MAPPING_IN_FRAME_SHADER`
   exists only as a commented-out block (`:1191-1195`).
2. **The baked albedo is BC1-YCC.** The surface decodes chroma from a signed pow2 curve with the
   luminance in **green** (`ycc.yxz`, `:1068`) — the same trick `csCompressBC1` writes
   (`terrain_baking.fx:765-789`: `RGBtoYCC`, `ycc.yxz`, `sqrt(abs(x))*sign(x)`).
3. The other three arrays are read the same way: height `:1180-1183` (bump) and `:767` (DS
   displacement), normal `:1093`, spec `:1246` (`float gloss = specSample.r;`).

`cBakedDiffTexArray.a` is **never read** in the surface path. The coverage that the bake computed was
consumed by the blend equation, not stored.

---

## 7. Memory

Bytes per texel from §2.4 (albedo RGBA8 = 4, height R8 = 1, gloss RG8 = 2, normal RGBA8 = 4):

| | 512² (engine) | 1024² | 2048² ("4K-ish") |
|---|---:|---:|---:|
| albedo RGBA8 | 1.00 MiB | 4.00 MiB | 16.00 MiB |
| height R8 | 0.25 MiB | 1.00 MiB | 4.00 MiB |
| gloss RG8 | 0.50 MiB | 2.00 MiB | 8.00 MiB |
| normal RGBA8 | 1.00 MiB | 4.00 MiB | 16.00 MiB |
| **bake set (transient)** | **2.75 MiB** | 11.0 MiB | 44.0 MiB |
| BC1 + BC4 + BC1 + BC1 (**resident**) | **0.50 MiB** | 2.0 MiB | 8.0 MiB |

Per **slice**. Multiply by the slice count, which is the UNKNOWN (U1). For orientation:

| slices | bake set | resident |
|---:|---:|---:|
| 2 (the two name sets) | 5.5 MiB | 1.0 MiB |
| 8 | 22 MiB | 4.0 MiB |
| 32 | 88 MiB | 16 MiB |
| 64 | 176 MiB | 32 MiB |
| 128 | 352 MiB | 64 MiB |

The compress staging target is `512²/16 × 16 B = 0.25 MiB` per target — negligible, and it is reused
for all four BC passes (one `TerrainBakingCompress` object, §2.2).

**Conclusion for 4K:** a 2048² per-node bake set is 44 MiB transient / 8 MiB resident per slice. Even
at 64 slices that is 2.75 GiB transient / 512 MiB resident — the transient set is the problem, not
the resident array, so the bake must be **streamed** (bake slice → mip → compress → free) rather than
allocated for the whole island at once. The engine's own `TerrainGenerateMip` + compress chain
(`terrain_baking.fx:1155-1205`) is exactly that shape.

---

## 8. What the viewer already has (reuse, do not re-derive)

| Engine step | Viewer equivalent | File:line |
|---|---|---|
| 6 × 5-bit id unpack, block-divided fetch | `TerrainMaterialMap` / `TerrainMaterialCell.MaterialIds` | `src/IslandEditor.Core/Data/TerrainMaterialMap.cs`, `TerrainMaterialCell.cs`; documented in `docs/anno1800/island/MATERIAL-ID-SPACE.md` §1 |
| 6 × 5-bit alpha unpack, undivided fetch | `TerrainMaterialCell.AlphaWeights` | same; `MATERIAL-ID-SPACE.md` §1 |
| 2×2 bilinear coverage, `alpha/31 × bilerp`, summed | `Dx12Viewer.PSMain` `GetCoverageFromInfo` (the shipped function); the CPU vertex-colour fallback is `TerrainMaterialColors.Sample` | `Dx12Viewer.cs`; `TerrainMaterialColors.cs:435` |
| `clip(coverage − 0.02)` | per material id in `PSMain` | `Dx12Viewer.cs` |
| `BlendSplat` | `Dx12Viewer` HLSL; the CPU fallback uses `TerrainGroundBlend.BlendSplat` | `src/IslandEditor.Core/Data/TerrainGroundBlend.cs` |
| per-material `Repetition` / `AlphaSharpness` from the set XML | `ParseMaterialParameters` | `TerrainMaterialColors.cs:210` |
| material diffuse → albedo at `positionWS / Repetition` with the V flip | `materialDiffuseTex.Sample(anisoWrapSampler, …)` per pixel (`terrain_baking.fx:82,317-320`); the CPU fallback is `SampleImage(surface.Image, MaterialUv(worldXZ, surface.Repetition))` | `Dx12Viewer.cs`; `TerrainMaterialColors.cs:514`, `:585`, `:601` |
| grit / cliff layer (`BlendTerrainGrit`) | `PSMain` grit block and cliff-normal block | `Dx12Viewer.cs` |
| surface albedo | the per-pixel composite, `saturate(albedo * tint)` | `Dx12Viewer.PSMain` |
| tint decode (`UncompressTintColor`) | `PSMain` with the constants from `TintColorSettings` | `Dx12Viewer.cs`, `TintColorSettings.cs` |

So the viewer samples the material set **per pixel** with the shipped splat order, the shipped
`BlendSplat` and the shipped coverage decode. What it does not do is the engine's **per-node
`Texture2DArray` slice** (the engine bakes into `RTT_TERRAIN_BAKE` per node and samples slice
`cTrnBakedTexArrayIndex`), the **baked height array**, and the **BC1-YCC / BC4 storage** — the viewer
samples the source material textures directly instead.

Two deviations still printed:

* the surface falls back to the vertex colour when no material id reaches its `0.02` clip; the engine's
  target keeps whatever the clear value is, and the engine never writes a coverage alpha (§1).
* the material diffuse mip chain is a 2×2 box, while the shipped `psGenerateMip` point-samples LOD 0.

---

## 9. DX12 checklist

Ordered so each step is testable on its own. Sizes/format from §2; nothing here is a guess except
where marked.

### Step 1 — resources

1. Create **4** render targets 512×512 (or 1024/2048 for the viewer's own density):
   `R8G8B8A8_UNORM` (albedo), `R8_UNORM` (height), `R8G8_UNORM` (gloss), `R8G8B8A8_UNORM` (normal),
   all with `ALLOW_RENDER_TARGET`, no MSAA, 1 mip at bake time.
2. Slice count: **decide it, do not copy it** — U1 is unresolved. Start with 1 (no array at all) and
   add the array only when the viewer needs double buffering; the engine's array index is per node
   and does not encode materials.
3. Create `128×128 R16G16B16A16_UINT` as the BC staging target (`ALLOW_UNORDERED_ACCESS`), reused by
   all four compress passes.
4. Create the four destination arrays as BC1/BC4/BC1/BC1 with a full mip chain (512 → 1).

### Step 2 — per-slice, per-material bake

5. Clear the four targets to 0, alpha included (the blend masks alpha writes; see step 7).
6. For each terrain material id present in the map (`0..31`), issue **one** draw of the terrain
   geometry with `materialID` in the constant buffer:
   * VS: `PositionPS = float4(uv * 2 − 1, 0.5, 1)`, pass `PositionWS`, `NormalWS`
     (`terrain_baking.fx:196-216`);
   * PS: reuse the existing coverage code for `coverage`, then `clip(coverage − 0.02)`, sample the
     material's diffuse/height/spec/normal triplanar at `PositionWS / Repetition`
     (`§4`), `finalAlpha = BlendSplat(diff.a, coverage, AlphaSharpness)`, write
     `(albedo.rgb, a)`, `(height.rrr, a)`, `(gloss.rgb, a)`, `(normal, a)`.
7. Blend state **exactly**: `SrcBlend = SRC_ALPHA`, `DstBlend = INV_SRC_ALPHA`,
   `SrcBlendAlpha = INV_DST_ALPHA`, `DstBlendAlpha = ONE`, `RenderTargetWriteMask = RGB` on all four
   targets, `CullMode = NONE`, depth off (`terrain_baking.fx:1068-1076`, `defines.fxh:258-263`).
8. Draw order = material order; the result is order-dependent by construction (§1). Record the order
   used in the run report.

### Step 3 — mips, then compress

9. Generate mips with the engine's own (broken) filter — `psGenerateMip` point-samples LOD 0
   (`terrain_baking.fx:677-691`, with the shipped `// TODO: Fetch 4 pixels and average them`). A
   correct box filter is an *improvement*, so it must be reported as a deviation, not silently done.
10. BC1 for albedo **with YCC** (`RGBtoYCC`, luminance into green, signed-pow2 chroma,
    `terrain_baking.fx:765-789`), BC1 high-quality for normal and spec, BC4 on `.r` for height
    (`:1179-1205`). Dispatch `[numthreads(16,16,1)]` over the 128×128 block grid.

### Step 4 — surface

11. Bind the four arrays; sample albedo with the **YCC decode** (`terrain.fxh:1058-1076`), not
    `pow(x, 2.2)` on raw bytes.
12. Do **not** add triplanar to the surface shader — the engine does not have it there (§6). If the
    viewer keeps a triplanar path for slopes, it is a deviation.
13. Keep the tint multiply after the albedo (`terrain.fxh:1403`, already in `Dx12Viewer.cs:265`).

### Step 5 — gates

14. Run the whole-population gates (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`): `SequenceCore --island-audit
    "<game>" <csv>`, `IslandViewer --dump-props` over the full island list, one headless frame per
    island, and one render per world size.
15. Print the `RenderOmission` lines for whatever is still missing: the slice count if U1 is not
    resolved, the triplanar normal source when no page normal is available, and the mip filter.

---

## 10. UNKNOWN list

| # | What | Why it is not answered | How to settle it |
|---|---|---|---|
| **U1** | **slice count of the baked arrays**, and whether a slice is per node, per page or per bake generation | the `Texture2DArray` allocation is not in `FUN_141de8af0` (which only creates the 512² target groups) and was not located elsewhere; `cTrnBakedTexArrayIndex` is a plain uint in `cbTerrainNode` with no bound check in the shader | **Resolved static part:** `DrawTerrainNode` (`0x141de4da0`) builds `cbTerrainNode` at `pass+0xd0..0x10b` (`RBP = pass+0xd0` at `0x141de5374`; `RDX = RBP` at `0x141de55f5`) and uploads 0x3c bytes through `pass+0x88` (`0x141de55ef MOV R8D,0x3c`; `0x141de55fb CALL [RAX+0x48]`; `0x141de5609 MOV EDX,0x3c`; `0x141de5611 CALL [RAX+0x38]`); `cTrnBakedTexArrayIndex` is `*(node_context+0x2c)` stored at `pass+0x108`. The texture-array object bound at `pass+0x90` still needs a live `D3D12_RESOURCE_DESC` read for `DepthOrArraySize` |
| **U2** | the instruction that reads RTT-descriptor `+0x18` and converts it through `0x1451f5920` | the descriptor consumer is the object from `(**(code**)(*DAT_1462bc750 + 0xb0))()` → `vtable[0x18]`; `DAT_1462bc750` is zero in the file image (assigned at runtime), so the class could not be resolved statically | find the writer of `DAT_1462bc750` (its xrefs list has 20+ readers, `rd3d__CRenderEngine__BeginFrame @141c40ce0` among them) and walk its ctor to the vtable |
| **U3** | `TERRAIN_BAKED_TEX_SIZE` — the compile-time define the surface shader uses | injected by the shader compiler from the engine, not present in any shipped `.fxh` | read it from the compiled `.fxo` (`%TEMP%\opencode\annore\terrain.fxo` exists from earlier work) or from the permutation table passed to the effect compiler |
| **U4** | the material draw **order** the engine uses | the driver that calls `TerrainBakeSplat` per material is engine-side and was not located; technique names are not strings in the exe (`"TerrainBakeSplat"`: 0 byte hits in `Anno1800.exe`), so the pass is selected from the compiled `.fxo` | find the code that writes `cTrnBakeSplatData` (bound by `FUN_141de6020 @141de6020`; the CPU-side struct pointer is stored at `param_1+0x18`) |
| **U5** | whether the 512² target covers the whole island or one node (§5) | the bake UV comes from the vertex buffer, and no vertex dump was made | dump one `.tmc` node's `Texcoord-u/v` range with the viewer's own decoder |
| **U6** | the meaning of descriptor `+0x14` (= 2 for every bake target) and `+0x1c`/`+0x20` (0, and `0x200` for the compress target) | not read by anything located; `+0x20 |= 0x200` is *inferred* to be a UAV flag from the shader's `RWTexture2D` write | U2 |
| **U7** | the grit/decal passes' own resolution and slice behaviour | `RTT_TERRAIN_GRIT_BAKE` is created with the same 512² descriptor and the same three names (§2.2), but the grit driver is not located | out of scope here — see `docs/anno1800/engine/TERRAIN-BAKE.md` §"Passes" |

---

## 11. One-paragraph summary for the omission text

Replace

> the engine bakes one splat per material (`psBakeSplat`, `terrain_baking.fx` technique 0/1) into a
> texture array with triplanar sampling and per-pixel coverage, and the surface shader samples that
> array; this viewer samples the material diffuse per vertex.

with

> the engine bakes **one geometry pass per material** (`psBakeSplat`, `terrain_baking.fx:1081-1109`,
> technique 0 = `TriList`, technique 1 = tessellated `Patch4`) into a **512×512 four-target MRT set**
> (`RTT_TERRAIN_BAKE`: albedo RGBA8 / height R8 / gloss RG8 / normal RGBA8, `FUN_141de8af0`), with
> **per-pixel coverage** from `MaterialIDs2`/`MaterialAlphas2` (6 × 5-bit, 2×2 bilinear,
> `clip(coverage − 0.02)`) and **triplanar** material sampling (`w = pow(|n|, 16·α) / Σ`,
> `uv = WS / Repetition`), accumulated with `SRC_ALPHA/INV_SRC_ALPHA` in material order, mip-chained
> and BC1-YCC / BC4 compressed into the arrays `cBakedDiff/Height/Spec/NormalTexArray` that the
> surface shader samples **per pixel through one XZ UV at slice `cTrnBakedTexArrayIndex`**; the
> viewer instead samples the shipped material diffuse/normal/spec arrays per pixel with the same
> coverage decode, `BlendSplat(diffuse.a, coverage, AlphaSharpness)` and the descriptor-order
> source-alpha RGB over-composite. It still omits the other three bake targets, the per-node
> `Texture2DArray` slice, BC1-YCC/BC4 storage and the baked height array.
