# Engine terrain parity — runtime-side patch recipes

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **R1 and R2 applied (2026-11-04); R3 is a recipe.** R1 = the dead cliff-albedo lerp and the
cliff-diffuse composite removed (bake side: `TerrainMaterialColors`; runtime side: `PSMain`), documented
in `docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md`. R2 = `cAnisoMirrorSampler` + `SampleBias(cUpscaleMipBias)` +
a baked-albedo mip chain, applied in `Dx12Viewer.cs` (evidence in the R2 section). R3 needs per-vertex
`TangentWS`/`BitangentWS` that `RdmVertex` does not decode yet, so it stays a recipe — an exact
old → new patch with the shipped citation that drives it.

Line numbers are from the revision read on 2026-11-04 (`Dx12Viewer.cs` was being edited concurrently by
another session; match on the **expressions**, not the numbers — same convention as
`docs/anno1800/engine/SHADER-SOURCE-MAP.md` §0). Shipped sources are the 156 extracted `.fx`/`.fxh` files
(`%TEMP%\opencode\shaders-src\data\shaders\`, method in `docs/anno1800/engine/SHADER-SOURCE-MAP.md` §0).

---

## R1 — delete the dead cliff-albedo slot

**Citation.** `psTerrain` calls `BlendTerrainGrit(albedo.rgb, gloss, nonMirroredPosWS, normalWS,
parallaxOffset, 0.0, false, false/*true*/, invertCliff)` (`include/terrain.fxh:1264`) — the 8th
argument is `sampleCliff` (`include/functions_terrain.fxh:316-327`), so the whole cliff-albedo block
(`functions_terrain.fxh:353-402`, incl. the `cCliffDiffuseTex` sample at `:359` and the albedo lerp at
`:399`) is not compiled into the terrain effect. Independently, the cliff-*normal* block's albedo lerp
is commented out in the shipped source (`terrain.fxh:1161`
`//albedo.rgb = lerp(albedo.rgb, cliffAlbedo.rgb, cliffCoverage);`). All five `BlendTerrainGrit` call
sites in the 156-file corpus pass `sampleCliff = false` (scan stated in `docs/anno1800/engine/SHADER-SOURCE-MAP.md`
§1.4/§11.0). The cliff layer on terrain is **normal-only**.

**Old** (`Dx12Viewer.cs`, `PSMain`, ~:245-254 — the comment block above it already states the finding):

```hlsl
			float cliffWeight = 0.0f;
			float4 cliffA = cliffTex.Sample(tintSampler, input.world.xz * cliffTilingRec);
			albedo = lerp(albedo, cliffA.rgb, cliffWeight);
```

**New:** delete those three lines, and with them:

* `Texture2D cliffTex : register(t2);` (~:106) — shrink the SRV descriptor range at ~:1549 from 6 to 5
  entries only if the register layout is renumbered; leaving the dead register bound is also acceptable.
* the `cliffTilingRec` / `cliffSlope` / `cliffSharpness` constant slots and their CPU uploads
  (`docs/anno1800/engine/SHADER-SOURCE-MAP.md` §8: dead for the terrain pass; `cGritTilingRec` is the grit tile,
  `cCliffTilingRec` belongs to the cliff *normal*, `terrain.fxh:1104-1105`).
* `Terrain.cs:712` `mesh.Cliff = materials?.Cliff;` becomes dead once nothing consumes `TerrainMesh.Cliff`
  (verify with a repo-wide grep first — `TerrainMaterialColors.Cliff` itself stays: the **bake** still
  reads `CliffDiffuseTexture.a` for the dual-planar normal weights, `terrain.fxh:1120-1131,1149`, and
  `CliffAlphaSharpness`/`CliffSlope` for the normal coverage, `terrain.fxh:1149,1154-1158`).

**The cliff diffuse is not composited into the terrain albedo.** `psTerrain` calls
`BlendTerrainGrit` with `sampleCliff = false` (`terrain.fxh:1264`, 9 arguments), so the shipped
cliff-albedo block (`functions_terrain.fxh:353-402`) is not compiled into the terrain effect and the
albedo lerp at `terrain.fxh:1161` is commented out in the shipped source. The viewer matches that: the
cliff layer on terrain is **normal-only**, and the run prints
`cliff albedo not composited (psTerrain passes sampleCliff = false, terrain.fxh:1264 - the cliff layer
on terrain is normal-only)`.

---

## R2 — baked-albedo sampler parity (mips + anisotropic mirror)

**Citation.** The surface samples the baked albedo with
`SAMPLETEXTURE2DARRAY_UPSCALED(cBakedDiffTexArray, cAnisoMirrorSampler, texCoord, cTrnBakedTexArrayIndex)`
(`terrain.fxh:1060`), which expands to `SampleBias(cAnisoMirrorSampler, float3(uv, slice), cUpscaleMipBias)`
(`defines.fxh:215`), and `cAnisoMirrorSampler` is `Filter=ANISOTROPIC, Address=MIRROR,
MaxAnisotropy=MAX_ANISOTROPY` (`constants.fxh:359` + `defines.fxh:236-243`) with `MAX_ANISOTROPY 8`
(`defines.fxh:38`). `cUpscaleMipBias` (`constants.fxh:146`) is an engine constant whose shipped value
was **not recovered** → neutral 0 (no bias) and a `RenderOmission`.

**Viewer.** There is no whole-island baked albedo texture any more. `Dx12Viewer.CreateAlbedoTexture`
builds the **material texture arrays** (diffuse/normal/spec) and `PSMain` samples them with
`anisoWrapSampler` (s4, `cAnisoWrapSampler`) — the sampler the shipped *bake* reads the material
textures with — while `anisoMirrorSampler` (s2, `cAnisoMirrorSampler`) is what the shipped surface
reads `cBakedDiffTexArray` with (`terrain.fxh:1060`) and is used here only for the `GritMap2`
coverage raster. Each material slice is uploaded with a full mip chain (`UploadRgbaArray` →
`BuildAlbedoMipChain` / `BuildNormalMipChain`, `ilog2(edge)+1` levels), because the shipped
`psGenerateMip` point-samples LOD 0 (`terrain_baking.fx:679-684`) and a point copy aliases at
minification; the box filter is a printed deviation, not engine behaviour.


The `coverageAlpha > 0.0f ? materialAlbedo : input.color` fallback is a **viewer** marker: the engine
never writes or reads a coverage alpha in the baked target (`ColorWriteEnable = 0x7`,
`terrain_baking.fx:1073`; `docs/anno1800/engine/ENGINE-TERRAIN-SPLAT.md` §1), so where no material id reaches its
0.02 clip the surface keeps the vertex colour the material map produced.

---

## R3 — the shipped normal order: baked TS normal → cliff blend → height bump → mesh TBN

**Status: A1 applied, A2 open.**

A1 (the material normal) is implemented on the per-pixel path:

| what | where |
|---|---|
| per-material `NormalFileName` resolution (same `<stem>_0.dds` rule as the diffuse, D3D12 fallback for BC7) | `TerrainMaterialColors.Load` (`NormalSlot`, `DecodedNormals`) |
| shipped triplanar normal transform — ZY/XZ/XY sampling, `xzy*2-1` decode, geometry-normal-only frames, `GetTriPlanarWeights` on the diffuse alphas of the same projections | `Dx12Viewer.PSMain` (`TransformTriPlanarNormalMapsToWS`) = `terrain_baking.fx:104-136` + `functions_terrain.fxh:37-91` |
| per-material alpha-over into the normal with the same `BlendSplat` weight as the albedo | `Dx12Viewer.PSMain`, `terrain_baking.fx:329-368` |
| cliff normal blended **on top of** the material normal | `Dx12Viewer.PSMain` cliff block, `terrain.fxh:1162` |
| the surface consumes the resulting world normal directly | `Dx12Viewer.PSMain` |

The run prints how many material `NormalFileName` maps decoded against how many materials carry bake
parameters (`normal  n/m material NormalFileName map(s) decoded and sampled per pixel`), and the cliff
block only runs when the cliff diffuse, its normal and the `GritMap2` coverage all resolved.

**A2 (still open, and its blocker is not code):** the shipped bake target is *tangent* space and the
surface composes it through the mesh TBN (`terrain.fxh:888-891,1228`) plus the screen-derivative
height bump (`:1172-1187`). The viewer bakes world space, has no per-vertex TBN (the `.tmc` tangent
is decoded and dropped at `Terrain.cs:523-528`) and applies no bump. The bump's only missing input is
`NORMAL_MAP_INTENSITY` — see the bounded negative below; it needs a frame capture, not more static
analysis. Both deviations print as `RenderOmission` on every run.

**Prerequisite before any tangent work — OPEN, unproven:** the packed `COLOR` channel order may be
reversed in `NuggetVertexCodec.Unpack` (`:99-106` returns `(byte0, byte1, byte2)`), because the shipped
shader reads those words through `GetColor` = `color.bgra` for DX10+ (`functions.fxh:153-160`), which
`terrain.fxh:549-550` then applies before `*2-1`. **This cannot be decided from the shader alone:** with
an `R8G8B8A8_UNORM` element `.bgra` yields `(b2,b1,b0)`, but with `B8G8R8A8_UNORM` it yields `(b0,b1,b2)`
— the answer is the vertex *declaration format*, which is not in the 156-file shader corpus and was not
recovered. The in-repo port `TerrainVertexAttributeCodec.cs:63-64,99-102` is **not** corroboration: it
splits the normal across two words (`Z`→word4.low, `Y`→word4.high, `X`→word5.low) for the 32-byte
`MeshVertex`, not the 16-byte `.tmc` nugget. Impact if it is wrong: masked today, because `Terrain.cs:1071-1074`
replaces the normal with the height-field gradient wherever the field has a sample, and a swap preserves
unit length (so no existing validation can catch it).

*Decisive test (not yet run):* for a sample of chunk triangles, compare the decoded vertex normal with
the geometric normal `cross(p1-p0, p2-p0)`; the correct decode maximises the mean dot (≈1), the swapped
one degrades it. A tangent must not be consumed before this is settled — a reflected tangent yields a
plausible-looking but wrong TBN.


**Citation (the shipped order, in order).**

| step | file:line | expression |
|---|---|---|
| mesh TBN | `terrain.fxh:888-891` | `tangentMtx[0..2] = normalize(TangentWS), normalize(BitangentWS), normalize(NormalWS)` |
| baked normal | `terrain.fxh:1093` | `normalSampleTS.xyz = SAMPLETEXTURE2DARRAY_UPSCALED(cBakedNormalTexArray, cAnisoMirrorSampler, texCoord, slice).rgb * 2 - 1` |
| cliff normal, **in tangent space** | `terrain.fxh:1098-1167` | dual-planar YZ/XY sample `:1104-1123`, planar weights `:1125-1136`, `cliffNormal.z *= 0.5` `:1144`, `normalSampleTS = lerp(normalSampleTS, cliffNormal, cliffCoverage)` `:1162` |
| height bump | `terrain.fxh:1172-1187` | 4× `cBakedHeightTexArray` taps `:1180-1183` (cLinearMirrorSampler), `bumpSampleTS = normalize(float3(hu1-hu0, hv1-hv0, 1/normalIntensity))` `:1185` |
| combine | `terrain.fxh:1201` | `normalTS = normalize(float3(bumpSampleTS.xy + normalSampleTS.xy, normalSampleTS.z * bumpSampleTS.z))` |
| to world | `terrain.fxh:1228` | `normalWS = normalize(MUL(normalTS, tangentMtx))` |

The baked normal array's content is `psBakeSplat`'s `BAKE_NORMAL_MAP` output
(`terrain_baking.fx:366-368` `output.Color3 = float4(norm, finalAlpha)`), where `norm` is the triplanar
blend of the material **NormalFileName** maps sampled with `SAMPLETEXTURE2D_BIAS(cNormalTexture,
cAnisoWrapSampler, …, -0.5)` and rotated by `TransformTriPlanarNormalMapsToWS`
(`terrain_baking.fx:104-108,130-136`).

### The normal supply chain (recovered — this section replaces the old "missing tangent" premise)

**The tangent is shipped data, not a missing input.** `VSInputTerrain` (`terrain.fxh:482-487`) carries
`TangentWS` packed in `COLOR(2)`; the bitangent is derived, never stored (`terrain.fxh:563`
`cross(tangentWS, normalWS)`, shortened at `:568-572`). `NuggetVertexCodec` already decodes it
(`NuggetVertex.Tangent`, `:47-49,83,92`) and `Terrain.cs:523-528` drops it. So R3's prerequisite is one
extra field on `TerrainVertex`, not new game data.

**There is no shipped tangent-space terrain normal page — it does not exist in the data.** Scan: all
68 `.ctt` files under
`…/_gamedata/moderate_3rdparty06_01/normalmaps/{0,1,2,3}/`, of which 63 are decoded, have document root
`HeightMap` (63/63) and contain **zero** occurrences of the token `NormalMap`. The directory name is
`normalmaps` but the payload is heights (`normalmaps/0/0x3.ctt` → `Downsampled 66x66` + 3 delta levels).

**The engine generates it on the GPU, from the height page.** `terrain_compress.fx:290-308`
`csComputeNormalMap` is the producer:

```hlsl
float h0 = TEXELFETCH2D(cSrc1, coord,           0).r;
float hx = TEXELFETCH2D(cSrc2, coord + int2(1,0), 0).r;
float hz = TEXELFETCH2D(cSrc3, coord + int2(0,1), 0).r;
float3 dx = float3(1, (hx - h0) * cNormalScale, 0);
float3 dz = float3(0, (hz - h0) * cNormalScale, 1);
float3 n  = normalize(cross(dz, dx));
cDstNormal[dtID.xy] = float4(n.xzy * 0.5 + 0.5, 1.0);   // RG→BC5; Y is reconstructed
```

`n.xzy * 0.5 + 0.5` is exactly the inverse of the runtime unpack
`normalize(sample.xzy * 2 - 1)` (`functions_terrain.fxh:589-592`), which closes the loop: the value
`terrain.fxh:860` feeds into `input.NormalWS` is produced by this shader from the same height page.

`cNormalScale` is `256.0f / ((float)(1 << pageTexelsLog2) * cPageSizeIS)`:
`FUN_141dd4610` writes it at `300968-300972` (`fVar11 = DAT_14550de70 / ((float)(1 << …) * param_4)` →
`in_RCX+0x100`), the constant buffer is embedded at `in_RCX+0x60`, so `+0x100` is `cbTerrainCompress`
offset `0xa0` = `cNormalScale` (`terrain_compress.fx:26`); `DAT_14550de70` reads `0x43800000` = **256.0**
from the binary; `param_4 = driver[+0x58]`, which `FUN_141dd3e00 @300699` stores into `in_RCX+0x118` =
`cPageSizeIS`. The pass then block-compresses into `TerrainCompress.NormalTexBC5`
(`FUN_141dd4610 @300949`, `terrain_compress.fx:47,306`).

**Consequence for the viewer:** the shipped formula is *unit-free* — with heights and texel spacing in
world units, `cNormalScale` cancels and the kernel is the plain height gradient. That is why
`Terrain.cs:1014`'s current normal already cites `terrain_compress.fx:297-304` and is structurally
right; its deviation is the *resolution* of the source (rd3d `Terrain/CoarseHeightMap`, 1 texel per
world unit) versus the engine's per-node `.ctt` page at page resolution.

**What the viewer still skips** (`Dx12Viewer.PSMain`): the normal is produced per pixel but in
**world** space — the material `NormalFileName` triplanar blend with the cliff layer composited on top
— so the surface applies it directly instead of through the mesh TBN. Still missing: the
**tangent-space** array (the engine stores Color3 in TS, `terrain_baking.fx:349-357,366-368`),
the mesh TBN composition (`terrain.fxh:888-891,1228`), the height-bump term (`:1172-1187`, whose
`NORMAL_MAP_INTENSITY` is unrecovered), the baked height array, and `FIX_BACKWARD_NORMALS`
(`terrain.fxh:867-880`, the `-dot(globalNormalWS, toCamWS) + 0.2` lerp toward the vertex normal,
which needs the *mesh* normal kept separate from the height-field normal — the loader overwrites it).

**Patch (three files, in dependency order):**

1. **`TerrainMaterialColors.cs` (bake — follow-up, in-ownership):** bake two more targets beside the
   albedo: a tangent-space normal RGBA8 (material `NormalFileName` maps through the same coverage /
   `MaterialUv` / aniso(-0.5) sampling as the diffuse, cliff blend per `:1162` **in tangent space**,
   stored 0..1 encoded like `terrain_baking.fx:367`) and a height R8 (`HeightFileName`,
   `terrain_baking.fx:364`). Extend `TerrainAlbedoBake` with the two arrays. Do **not** fold the bump
   into the bake: the engine evaluates it per pixel at runtime (`terrain.fxh:1178` `normOffset =
   texCoordDXY` is screen-derivative-driven).
2. **`Terrain.cs` / `TerrainVertex`:** keep the per-vertex tangent from the `.tmc` nugget vertex — it is
   already decoded (`NuggetVertex.Tangent`) and dropped at `Terrain.cs:523-528`, so this is one field
   plus the `TANGENT` input element. The bitangent is *derived*, not a vertex attribute
   (`terrain.fxh:563`), and shortened by `*= 1 - |B.y|²` then `*= |N.y|` (`:568-572`); the PS TBN order
   is `[0]=Tangent, [1]=Bitangent, [2]=Normal` (`:888-891`). This is the prerequisite for step 1's TS
   output and for step 3, and it is cheap — but it is **dead data until step 1 lands**, so both land
   together. (Props' `RdmMesh.cs` is a different path and is not involved.)
3. **`Dx12Viewer.cs`:** add the two interpolators to `VSOutput`, bind the baked normal (t6) and height
   (t7) textures, and replace the current block

   ```hlsl
			float normalLength = length(input.normal);
			float3 n = normalLength > 1e-6f ? input.normal / normalLength : float3(0.0f, 1.0f, 0.0f);
			float4 cliffNormalSample = cliffNormalTex.Sample(tintSampler, input.uv * materialUvScale);
			if (cliffNormalSample.a > 0.0f)
			{
				float3 cliffNormalWS = cliffNormalSample.rgb * 2.0f - 1.0f;
				n = normalize(lerp(n, normalize(cliffNormalWS), cliffNormalSample.a));
			}
   ```

   with the shipped order:

   ```hlsl
			// terrain.fxh:888-891 — mesh TBN
			float3x3 tangentMtx;
			tangentMtx[0] = normalize(input.tangent);
			tangentMtx[1] = normalize(input.bitangent);
			tangentMtx[2] = normalize(input.normal);
			// terrain.fxh:1093 — baked tangent-space normal (cliff already blended at bake time, :1162)
			float3 normalSampleTS = bakedNormalTex.Sample(anisoMirrorSampler, input.uv * materialUvScale).rgb * 2.0f - 1.0f;
			// terrain.fxh:1178-1185 — bump from the baked height array (cLinearMirrorSampler, :1180-1183)
			float2 dx = ddx(input.uv * materialUvScale);
			float2 dy = ddy(input.uv * materialUvScale);
			float texCoordDXY = max(min(min(dx.x, dx.y), min(dy.x, dy.y)), 1.0f / bakedSize); // :905-912
			float normalIntensity = 0.5f * cNormalMapIntensity * (bakedSize / 256.0f);          // :1175, :916
			float hu0 = bakedHeightTex.Sample(linearMirrorSampler, tc - float2(1, 0) * texCoordDXY).r;
			float hu1 = bakedHeightTex.Sample(linearMirrorSampler, tc + float2(1, 0) * texCoordDXY).r;
			float hv0 = bakedHeightTex.Sample(linearMirrorSampler, tc - float2(0, 1) * texCoordDXY).r;
			float hv1 = bakedHeightTex.Sample(linearMirrorSampler, tc + float2(0, 1) * texCoordDXY).r;
			float3 bumpSampleTS = normalize(float3(hu1 - hu0, hv1 - hv0, 1.0f / normalIntensity)); // :1185
			// terrain.fxh:1201 — combine, then :1228 — to world through the mesh TBN
			float3 normalTS = normalize(float3(bumpSampleTS.xy + normalSampleTS.xy, normalSampleTS.z * bumpSampleTS.z));
			float3 n = normalize(mul(normalTS, tangentMtx));   // MUL(v,M) = row-vector * row-major
   ```

   Unrecovered constants this recipe needs (print each as `RenderOmission` until found — do not
   substitute a plausible number):
   * `NORMAL_MAP_INTENSITY = cTrnRenderParams.x` (`terrain.fxh:894`) — **resolved statically.**
     `DrawTerrainNode` (`0x141de4da0`) fills the whole 0x50-byte `cbTerrainRenderParams` at
     `pass+0x30..0x7f` and uploads it through `pass+0x18`:
     `0x141de50bd MOV R8D,0x50`; `0x141de50c6 CALL [RAX+0x48]`; `0x141de50d0 MOV EDX,0x50`;
     `0x141de50d8 CALL [RAX+0x38]`.
     The values are engine defaults created by `CreateTerrainSettings` (`0x141da4cb0`, global
     `0x1462bc670`): `0x141da4d04 [RCX+0x38]=0x41a00000` (20.0), `0x141da4d0b +0x3c=0x40600000`
     (3.5), `0x141da4d12 +0x40=0x40400000` (3.0), `0x141da4d19 +0x44=0x3fc00000` (1.5).
     The fill writes `cTrnRenderParams = (global+0x38, 2*global+0x3c, global+0x40, global+0x44)`
     = **(20.0, 7.0, 3.0, 1.5)** — normal intensity, parallax intensity, self-shadow intensity,
     self-shadow length. The CB is **0x50 bytes / 20 floats**, not four floats; the earlier
     four-store scans could not match because the fill is one struct of 14 field stores.
     The binder slot is `pass+0x18` (`BindTerrainPassResources`, `0x141de41e0`); `pass+0x28` is
     `cTerrainVegetateDiffTex`, not this CB. `RebindTerrainPasses` is `0x141da6450`.
     (`.pdata` at `0x159b3b178` is a `RUNTIME_FUNCTION` triple, **not** a vtable — do not dump it.)

   `cbTerrainNode` (b1, space3) is filled in the same function at `pass+0xd0..0x10b`
   (`RBP = pass+0xd0`, `0x141de5374`; upload source `RDX = RBP`, `0x141de55f5`; SetData/Map 0x3c):
   * `+0x00..0x0c` = `(float)(int8)chunk+0x08`, `(float)(int8)chunk+0x09`, flipX
     (`chunk+0x0a & 1 ? -1 : +1`), flipZ (`chunk+0x0a & 2 ? -1 : +1`) — **not** `+0x5c/+0x64`.
   * `+0x10..0x18` = normal-page offX/offY/size from `chunk+0x60/+0x64/+0x5c`
     (`0x141de5531/5536/553b`).
   * `+0x1c` = `((chunkData+0x2c >> 22) & 0xf) | (island+0xe4 ? 0x10 : 0)` (`0x141de5339..5355`).
   * `+0x20..0x2c` = tint-page offX/offY/size/enabled from `chunk+0x8c/+0x90/+0x88` and the
     `chunk+0xa0` texture's `vtable[0x10]()` (`0x141de540e..5467`); all zero when `island+0xd4 < 2`
     (`0x141de53f2..5479`).
   * `+0x30/+0x34` = fading alpha/type from `ctx+0x80+(3*cellX+cellY)*4` and
     `ctx+0x98+(3*cellX+cellY)` (`0x141de5305..5336`).
   * `+0x38` = `cTrnBakedTexArrayIndex` = `ctx+0x2c` (`0x141de53c4..53c7`).
   * `TERRAIN_BAKED_TEX_SIZE` (`terrain.fxh:910,916`) — compile-time define injected by the engine,
     not in any shipped `.fxh` (`docs/anno1800/engine/ENGINE-TERRAIN-SPLAT.md` U3); for the viewer's own 1024² bake the
     honest value is 1024 **labelled as the viewer's density, not the engine's 512** (§2.1 of that doc).
   * `chunkSizeFactor = 1 / GetChunkLevelSizeFactor()` (`terrain.fxh:907,1175`) — per-node chunk level;
     the viewer has one island-wide bake, so the factor is 1 **by construction of the deviation**, and
     that must be stated, not hidden.
   * `cUpscaleMipBias` for the `SAMPLETEXTURE2DARRAY_UPSCALED` reads (`constants.fxh:146`) — see R2.

   Step 1 is **done for world space** (see the status table above): the material normals bake and the
   cliff layer composes on top. What remains is to make the target tangent-space and to add the height
   array. Under that change t5 is **re-pointed** at the TS array, not removed — it carries the whole
   baked normal now, so removing it would delete the material normals too.

---

## Not a recipe — already settled on the material path

| item | verdict | citation |
|---|---|---|
| material sampling rule | implemented in `Dx12Viewer.PSMain` (`anisoWrapSampler`, mip λ with bias −0.5) | `terrain_baking.fx:300,85-87,397` + `constants.fxh:358` + `defines.fxh:38,151,236-243` |
| cliff albedo in the composite | not composited | `terrain.fxh:1264,1161`; `functions_terrain.fxh:353-402` dead at all 5 call sites |
| grit split (RTT_TERRAIN_GRIT_BAKE) | single composite kept — the grit RTT feeds the same per-node compress chain and the same resident arrays | `FUN_141de6d00 @141de7037/141de705c/141de70be/141de70ee`, `FUN_141de76a0 @141de7795/141de779d/141de781d`, `FUN_141de7e60 @141de7eed/141de7ef3`, `FUN_141de8100 @141de739b`, `terrain_baking.fx:1111-1139,1169-1205`; full chain in `docs/anno1800/engine/ENGINE-TERRAIN-PARITY-BAKE.md` §4 |
| normals | implemented per pixel (this file's R3 is what a tangent-space port would take) | `terrain.fxh:1093,1162,1201,1228,888-891` |


---

## Viewer height source (2026-11-06)

The near grid and the surface normals now come from the island's `Terrain/CoarseHeightMap`
(`CTerrainIsland::GetHeight` `0x141dd8730`, 2 texels per world unit), not from the `.ctt` page sum.

* **Why.** `HeightPageTerrain.Reconstruct` adds the `Deltas` bands to the `Downsampled` grid. Its own
  documentation says it is not engine behaviour and "not a height source for rendering": the bands
  are a mip chain the engine uploads and decodes on the GPU (`CHeightPage::UploadPages` `0x141dd41c0`,
  `CompressPages` `0x141dd3ae0`; the decode was not recovered). The sum's finest step is
  `ScaleFactor / 2^QuantBits` = 0.125 WS on a 0.03125 WS texel, a staircase whose faces turned every
  slope that faces away from the sun into dark blotches.
* **Evidence.** On `moderate_l_01` (mountain at 115,20,300): the blotches stayed with tint, props,
  shadows, material normals and the cliff normal each disabled, vanished with lighting disabled
  (unlit albedo is clean), and vanished when the page field was disabled.
* **Consequences.** Terrain and props now sample the same height (props already used the coarse map,
  so the up-to-4.7 WS page-vs-coarse disagreement at cliff edges is gone). The pages are still loaded
  for the agreement report, and they remain the source only for an island that ships no
  `CoarseHeightMap`. Sub-0.5 WS page detail is not drawn; the run prints it as
  `RenderOmission  terrain height pages`.
* **Grid edge.** `BuildNearGrid` steps `span / cells` per axis, so the first and last rows lie on the
  island edges (a fixed step over `Ceiling` cells overshot by one row and column, 1,545 vertices outside
  the height field).
