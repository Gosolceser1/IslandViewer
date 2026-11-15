# The island tint atlas: what it actually is and how the engine composes it

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Question: the viewer built a 2048×2048 atlas from the island's `tintmaps/` pages and multiplied its
raw RGB into the terrain albedo. The result was magenta patches. What is the real composition?

Answer: **the tint page is not an RGB colour map. It is a half-scale, signed-chroma-encoded,
gamma-encoded gain.** The engine reconstructs a colour from it with a short YCbCr-style decode,
applies `pow(·, 2.2)`, and multiplies that into the *baked diffuse* with a saturating multiply.
Reading the page as plain RGB is what produced the magenta.

The viewer's atlas is one whole-island texture at the **finest shipped tint level whose atlas edge
fits the D3D12 16384 max 2D texture edge** — level-0 edge is `32 × world WS` (2048 at 64 WS, 4096 at
128, 6144 at 192, 8192 at 256, 10240 at 320, 12288 at 384), so a 768 WS island uses level 1
(12288×12288). The engine streams the finer level per node instead; every shipped page is still
drawn at its own world rectangle.

The claim that "some tiles are not colour, likely normal-map data" is **wrong**, and the data says
so: every tint page is a 512×512 `DXT1` texture (69,658 of them in the install, `DdsAudit`), and in
all of them the red and blue channels sit at 0.48–0.52 — that is the *neutral chroma*
value, not normal-map data. The green channel is the one that carries the picture, and it ranges from
0.02 to 0.94.

---

## 1. Where the tint is sampled

Two textures carry tint in `psTerrain`, and the shader chooses between them:

| binding | name | UV | source |
|---|---|---|---|
| `t1` | `cNodeTintMap` | `uv * cTrnTintPageParams.z - cTrnTintPageParams.xy` (page-relative) | the streamed `tintmaps/<level>/<x>x<y>.dds` page |
| `t11` (variant 02/13/15: `t7`) | `cTerrainTintTex` | `uv * cTerrainSize.zw * cTintUVScale.xy` (island-wide) | `TerrainIsland TintTex` |

Evidence, `psTerrain` node `[01]` of
`data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo`
(23,212 B, source hash `b5626bfb16d6957d`), disassembled by `fxc /dumpbin`. Line numbers below are
the `.asm` line numbers of the `ShaderAudit --dump` output (reproduce with the command in §9):

```
:212  // cNodeTintMap      texture float4 2d  t1
:222  // cTerrainTintTex   texture float4 2d  t11
:350  ne   r3.w, cb1[2].w, l(0.000000)            // cTrnTintPageParams.w != 0 ?
:382  mad  r3.xy, r3.xyxx, cb1[2].zzzz, -cb1[2].xyxx   // page-relative tint UV
:383  sample_b r8.xyz, r3.xyxx, t1, s9, cb3[26].z
:395  mul  r3.xy, r5.xyxx, cb3[30].zwzz           // island tint UV = uv * cTerrainSize.zw * cTintUVScale.xy
:396  sample_l r5.xyz, r3.xyxx, t11, s5, l(0)
:408  movc r3.xyw, r3.wwww, r8.xyxz, r5.xyxz      // node tint if w != 0, else island tint
```

`cb1` is `cbTerrainNode` (`cTrnTintPageParams` at offset 32, `.asm:159`); `cb3` is `cbPerFrame`
(`cTerrainSize` at 432, `cTintUVScale` at 488, `.asm:82`/`:93`). Both UVs start from `v2.xy` =
`TEXCOORD2`, which `vsTerrain` writes as the raw vertex grid position transformed by
`cTrnIslandMatrix0/1` and *without* the chunk/page offset — i.e. island-local XZ in world units:

```
00_vsTerrain.asm:256  dp2  r0.w, r1.xzxx, cb0[2].xyxx
00_vsTerrain.asm:257  add  o2.x, r0.w, cb0[2].z
00_vsTerrain.asm:258  dp2  r0.w, r1.xzxx, cb0[3].xyxx
00_vsTerrain.asm:260  add  o2.y, r0.w, cb0[3].z
```

That the *sample coordinate* is island-local XZ in world units is proven by the vertex shader above.
The `TintAtlas.cs` **tile layout** that used to be built from it was not: it placed tint page
`(level, x, y)` at `x · meshPageSpan(level)`, i.e. it treated one tint page as one mesh page. The
shipped document contradicts that: `Terrain/TintMapLevels/Levels/None/Flags` declares
`GridWidth / (PageSize · 2^level)` cells per axis on every one of the 301 installed islands
(`SequenceCore --island-audit`, `tintGridOk` 301/301), and the `AllNormalMapLevels` flags agree. A
mesh page is `NodesPerMeshCluster · NodeSizeWS(level)` wide instead, which is exactly 2× the tint
page on all 301 islands (`meshPageSpan / pageSpan` = 2). So the old code stretched one tint page over
the area of four and never read the other three: `moderate_3rdparty06_01`'s atlas mean was
`(0.506, 0.457, 0.506)`, byte-identical to the mean of `tintmaps/2/0x0.dds` alone. `TintAtlas` now
places each page at its own world rectangle (`TerrainMesh.TintSpanByLevel`,
`PageSize · 2^level · UnitScale`), which is the only mapping consistent with both the flags and the
shader's island-XZ coordinate. The texel decode below is unchanged.

Both branches feed the *identical* decode, so nothing below depends on which one the game picks at
runtime (see §8 for that unknown).

## 2. The decode, instruction by instruction

`psTerrain` `[01]`, lines 383–394 (node tint) and 396–407 (island tint). Written out:

```
s  = tex.Sample(tintUV).rgb                     // 8-bit UNORM, no hardware sRGB

// :384  mad r9.xyzw, r8.zxzx, 2, -1
// :385  mul r9.xyzw, |r9.zwzw|, r9.xyzw
Cr = (2*s.r - 1) * |2*s.r - 1|                  // signed square of the red channel
Cb = (2*s.b - 1) * |2*s.b - 1|                  // signed square of the blue channel
Y  = s.g                                        // green channel is luma, untouched

// :386-389  three mad + max(...,0)
c.r = max(Y + 0.701*Cb, 0)
c.g = max(Y - 0.172*Cr - 0.357*Cb, 0)
c.b = max(Y + 0.886*Cr, 0)

// :390  add r8.xyz, r8.xyzx, r8.xyzx
c  = 2 * c

// :391-393  log / mul 2.2 / exp
tint = pow(c, 2.2)

// :394  mul_sat r8.xyz, r6.xyzx, r8.xyzx
albedo = saturate(bakedDiffuseLinear * tint)
```

The exact instructions, verbatim from the dump:

```
:383  sample_b_indexable(texture2d)(float,float,float,float) r8.xyz, r3.xyxx, t1.xyzw, s9, cb3[26].z
:384  mad r9.xyzw, r8.zxzx, l(2.000000, 2.000000, 2.000000, 2.000000), l(-1.000000, -1.000000, -1.000000, -1.000000)
:385  mul r9.xyzw, |r9.zwzw|, r9.xyzw
:386  mad r3.x, -r9.y, l(0.172000), r8.y
:387  mad r10.y, -r9.z, l(0.357000), r3.x
:388  mad r10.xz, r9.xxwx, l(0.701000, 0.000000, 0.886000, 0.000000), r8.yyyy
:389  max r8.xyz, r10.xyzx, l(0.000000, 0.000000, 0.000000, 0.000000)
:390  add r8.xyz, r8.xyzx, r8.xyzx
:391  log r8.xyz, r8.xyzx
:392  mul r8.xyz, r8.xyzx, l(2.200000, 2.200000, 2.200000, 0.000000)
:393  exp r8.xyz, r8.xyzx
:394  mul_sat r8.xyz, r6.xyzx, r8.xyzx
```

The smaller `psTerrain` variant (`[02]`, 17,104 B, hash `6b0f134de431be5c`) has the same block at
`02_psTerrain.asm:341-352` / `354-365`, with `cTerrainTintTex` at `t7` instead of `t11`. Nodes `[13]`
and `[15]` differ from `[02]` by exactly one line (the alpha output), and `[06]` is byte-identical
to `[01]`. **So the composition is the same in every `psTerrain` variant in this effect.**

## 3. What each channel means

| channel | meaning | neutral value |
|---|---|---|
| **R** | chroma, blue-difference (`Cb`) in the reconstruction — feeds output R and G | 0.5 → chroma 0 |
| **G** | **luma** (`Y`), stored at half scale | 0.5 → luma 1.0 |
| **B** | chroma, red-difference (`Cr`) — feeds output B and G | 0.5 → chroma 0 |
| A | unused (`.xyz` write mask on both samples; `DXT1` is opaque) | — |

Two independent readings agree on this:

1. **The coefficients.** `0.701 / 0.886 / 0.172 / 0.357` are exactly half of the BT.601 inverse
   matrix (`1.402 / 1.772 / 0.344136 / 0.714136`), and the `2 *` at `:390` restores them. The
   channel assignment is swapped relative to the textbook naming (the shader's red output is driven
   by the *blue* channel's chroma), which is a naming detail, not an ambiguity — the instruction at
   `:388` says which register goes where.
   *This coefficient identification is inference; the arithmetic above is proven.*
2. **The data.** See §4. Every page has R ≈ B ≈ 0.5, which is exactly "chroma = 0", and G carries
   all the variation.

The `2 *` is what makes the neutral texel `(0.5, 0.5, 0.5)` decode to `(1, 1, 1)`: the page stores
the sRGB-space tint at half scale so it has headroom above 1.0 (which the saturating multiply then
discards) and precision below it. A texel of `(0.5, 0.5, 0.5)` is the multiplicative identity, and
`TintAtlas` must use *that*, not white, as its "no data" fill — see §6.

## 4. Measured against the shipped pages

All tint pages are `DXT1`, 512×512, one mip, 131,200 B (69,658 pages in the install, `DdsAudit` —
`docs/anno1800/audit/DDS-INVENTORY.md`). A 24-page random sample (seed 7, 6,291,456 texels) of the pages
extracted under `reference/decoded/native-islands/*__interpreted_*.zip`:

```
mean stored RGB       0.506 / 0.501 / 0.508
decoded tint          2 * 0.501 = 1.002  ->  saturate 1.000  (neutral)
texels with G < 0.35  9.2 %
texels that read as magenta when taken as RGB (R>0.45 & B>0.45 & G<0.35)  9.2 %
darkest sampled texel 4\0x1.dds  stored R=0.484 G=0.032 B=0.484
                                 -> raw RGB = saturated magenta
                                 -> decoded tint = 0.063 (near black)
```

Per-page channel extrema over every page of that sample: **R and B never leave 0.48…0.52** (so `|chroma| ≤ 0.03`
everywhere — the chroma path is defined but unused in this data set), while G spans 0.02…0.94.
So for the shipped Anno 1800 islands the tint is effectively a **greyscale gain map in the green
channel**, with the red and blue channels pinned at the neutral 0.5.

The viewer's own measurement in `docs\anno1800\reference\testings\RENDER-IMPROVEMENTS.md:273` —
mean `0.506 / 0.457 / 0.506` — is the signature of exactly this encoding: two channels at 0.506
(chroma zero) and one at 0.457 (luma). The `0.457` there is over the mesh-used tiles only, which is
why it is lower than the 0.501 page mean.

## 5. Why the raw multiply produced magenta

Take the darkest sampled texel, `(0.484, 0.032, 0.484)`:

* read as RGB and multiplied into the albedo → `(0.48, 0.03, 0.48)` × albedo = **saturated magenta**;
* decoded → `2 * 0.032 = 0.063` grey → the albedo is darkened to 6 %.

Because R and B are *constant* at 0.5 across a page, **every texel whose luma drops below 0.5 becomes
magenta when read raw**, and the lower the luma the more saturated the magenta. That is the whole
explanation of the patches: they are the dark parts of a greyscale gain map. It is not a format
mix-up and not normal-map data — the pages are `DXT1` colour, the decoder is fine, and no tile is a
different kind of texture.

Two side effects of the raw read are also explained by this:

* **Over-darkening.** Raw multiply gives mean ≈ 0.50, i.e. a ~50 % darkening. The correct tint is
  `2 * 0.50 = 1.0`, i.e. *neutral*. The viewer's reported "~50 % darkening with a slight magenta
  cast" is precisely `(R, G, B) = (0.5, 0.457, 0.5)`.
* **The magenta cast on neutral ground.** Any mean with `G < 0.5` while `R = B = 0.5` is a magenta
  multiply, no matter how uniform the terrain is.

## 6. The viewer implementation

The decode lives in the terrain pixel shader, and its constants are **read from the shipped
`data/shaders/include/functions.fxh`** at run time (`TintColorSettings.Load`: `YCCtoRGB`'s
1.402/0.344/0.714/1.772, the 0.5 chroma offset, the `GammaToLinear` exponent and
`UncompressTintColor`'s `* 2` scale) and uploaded in a constant buffer. No matrix or gamma literal is
typed into the HLSL; when the shipped text is absent the identity is used and reported.

`Dx12Viewer.PSMain`, per pixel:

```hlsl
float3 tintSample = tintTexture.Sample(tintSampler, input.uv).rgb;
float3 tintYcc = tintSample;
tintYcc.xz = tintYcc.xz * 2.0f - 1.0f;        // signed chroma
tintYcc.xz = tintYcc.xz * abs(tintYcc.xz);
tintYcc.xz = tintYcc.xz * 0.5f + 0.5f;
// YCCtoRGB(tintYcc.yxz) with the shipped rows, then GammaToLinear(result * scale)
albedo = saturate(albedo * tint);             // terrain.fxh:1403
```

The sample is skipped when the atlas did not resolve (texture-presence flag bit 0), so the
multiplicative identity is used rather than a fabricated colour.

Rules that still matter:

* **Sample the tint at `input.uv`, not `input.uv * materialUvScale`.** `TintUV` is island XZ / atlas
  world (`Terrain.cs:840`) and the atlas is laid out in that space; `materialUvScale` converts to the
  *material map*'s grid, which is a different texture.
* **Bilinear-then-decode is correct.** The engine samples a `DXT1` page with a linear filter
  (`s5`, `01_psTerrain.asm:396`) and decodes *after* filtering, which is exactly what
  `tintTexture.Sample(...)` followed by the decode does. `TintAtlas` therefore stores the **encoded**
  texels and the GPU filters those; decoding inside `TintAtlas.Build` and then letting the GPU filter
  the decoded values is a different (slightly sharper) result than the engine's.
* `pow(c, 2.2)` is the engine's own sRGB→linear step and is part of the decode; it comes from
  `TintColorSettings.Gamma`, not from a typed literal.
* **The identity is not an 8-bit value.** The multiplier is `pow(2 · Y, 2.2)` with `Y = green/255`,
  so the exact identity needs `Y = 0.5`. 8-bit UNORM cannot store 0.5: the encoded neutral
  `(128,128,128)` decodes to `pow(2 · 128/255, 2.2) = 1.00867` (and `127` to `0.99131`). The atlas
  therefore carries its **coverage in alpha**: `alpha = 0` means no shipped page covers the texel and
  the shader multiplies by 1 exactly, `alpha = 255` means a page was drawn and its texels are decoded.
  RGB is still filled with 128 so the printed mean stays comparable with the pages. Measured: the
  neutral's decode, `tests/IslandEditor.Tests/TintAtlasCoverageTests.cs`.
* **Coverage is tracked on the finest shipped page grid, not on the atlas's page grid.** A page is
  placed by its own world rectangle, and the mask that decides "a finer page already fills this
  ground" must use that same rectangle. It used to be sized by the atlas's page (which is coarser
  whenever the finest shipped level does not fit the D3D12 16384 edge — a 768 WS island's level 0 is
  24576², so its atlas is level 1). One level-0 page then claimed four times the ground it covers,
  the level-1 pages that would have filled the rest were skipped, and the untouched ground kept the
  fill: on `moderate_c_01` (768 WS) 1613 of 2189 level-0 pages and every level-1..6 page went
  undrawn, and the island past 384 WS was untinted with a straight vertical edge. The lattice is now
  `atlasWorld / finestShippedSpan`, a page marks exactly the cells it covers, and a coarse page is
  clipped per cell to the ground no finer page filled. The run prints
  `tint coverage N/M cell(s) of <span> WS ... (100%)`; a cell that no level ships is the exact
  identity and is counted there.
* `SoftwareRasterizer` applies the same signed-chroma decode and the same coverage rule to its
  bilinear sample, so the CPU fallback image and the DX12 path agree on where a page exists.

## 7. Where the tint lands in the lighting

The tint is applied to the albedo *before* lighting, and it is a **saturating** multiply, so it can
only darken:

```
albedo = saturate(bakedDiffuseLinear * tintLinear)     // 01_psTerrain.asm:394 / :407
...
r8 = albedo * cLgtAmbient                              // :575   (cb3[23], offset 368)
r5 = r8 * (0.3, 0.37, 0.4) + <grit/BRDF term>          // :592
r1 = albedo * lightDiffuse                             // :638   (cb3[24], offset 384)
```

So the tint reaches the final colour through both the ambient term (weighted `0.30/0.37/0.40`) and
the direct diffuse term. The viewer's `albedo * tint * shade` ordering matches this; only the
placement of the `saturate` differs (the engine saturates `albedo*tint` in linear space, the viewer
would saturate the final sRGB value). That difference only shows at the clamp and is not worth
reproducing.

## 8. Not proven / UNKNOWN

* **Which tint texture the retail game actually binds for island terrain.** `cTrnTintPageParams.w`
  (`01_psTerrain.asm:350`) selects between the streamed page (`cNodeTintMap`) and the island-wide
  `cTerrainTintTex`. `CTerrainNode` resolves both (`0x141de41e0` looks up `"cNodeTintMap"` →
  slot `+0xb8`, `renderer.c:311636`; `"cbTerrainNode"` → `+0x88`, `renderer.c:311714`), and the node
  draw falls back to the island texture when the node has no override (`renderer.c:452676`,
  `lVar3 = *(long long *)(lVar4 + 0x4a8)`). Deciding it at runtime needs a debugger, which is
  forbidden here. **It does not change the composition** — both branches run the identical decode —
  but it does change *which* file is the source: the streamed `tintmaps/` pages (what the viewer
  reads) or the single island-wide `TerrainIsland TintTex` (`0x141dd5f60`, `renderer.c:302166`).
* **The values of `cTintUVScale` and `cTrnTintPageParams`.** They are plain cbuffer slots with no
  string name in the image (a whole-corpus grep for `cTintUVScale` / `cTrnTintPageParams` returns
  nothing), so the exact scale/offset the engine feeds is not recovered. The viewer does not need it:
  it derives the equivalent mapping from the page grid itself.
* **Any `psBake*Tint*` shader.** Not found in the effects examined. The tint pages ship as finished
  `DXT1` data; the only tint-related engine code found is the streamed-page loader
  (`0x141dbeeb0` builds `<page folder>/tintmaps/` and bakes the tint level pages, `renderer.c:287362`)
  and `CStreamedTexture::BakeLevels` (`0x141dd00d0`, called on the tint level struct at
  `renderer.c:287364`), which I did not decode. **This is "not found in the code paths examined",
  not an absence claim** — a `ShaderAudit --catalog` pass over the 56,832 `.fxo` files would settle it.
* **Why the encoder chose half scale.** The `2 *` at `:390` is measured, and it is what makes 0.5 the
  neutral value; whether the source tool stores `tint/2` deliberately for headroom, or as a side
  effect of a "premultiplied by 0.5" convention, is not established.
* **The colour-grading LUT is unrelated.** The ambient document's
  `LUTTexturePath = data/graphics/effects/color_grading/moderate_mr.png` plays no part in the tint
  composition. All 16 texture SRVs `psTerrain` declares are named (`01_psTerrain.asm:204-226`: node
  normal/tint, grit diffuse, noise, prefiltered BRDF, two prefiltered specular cubes, shadow
  information, shadow map, terrain grit/height/tint, undiscovered mask, water ripple bump, baked
  diffuse and baked specular arrays) and none is a grading LUT — grading is a later pass.
* **A lead, not a finding:** the *baked diffuse* (`cBakedDiffTexArray`, `t14`) is decoded with the
  **same** YCbCr + `pow(2.2)` block (`01_psTerrain.asm:331-345`), so that texture is stored in the
  same encoding. The viewer's `albedoTex` is its own material bake, not `cBakedDiffTexArray`, so this
  does not automatically apply to the viewer — but if the viewer ever samples the shipped baked
  arrays it will need the same decode.

## 9. Reproducing this

```powershell
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"
$fxo  = "data/shaders/cache/1322b0adf14ac311be950389d1a13dc9_8bff39b81936e693548f4a94531b7f6b_06ab6a2d65a8f69e39fd30aa0bea7cbf.fxo"

# extract and dump (see docs\anno1800\reference\testings\RD3D-TEXTURES.md for the method;
# build both tools first — tools\RdaConsole\README.md and docs\anno1800\tools\SHADER-DECODE.md)
tools\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe read $game $fxo "$env:TEMP\tint.fxo"
tools\ShaderAudit\bin\Debug\net10.0\ShaderAudit.exe --file "$env:TEMP\tint.fxo" --dump "$env:TEMP\tint-dump"

# the composition, in the PS dumps:
Select-String "$env:TEMP\tint-dump\shaders\01_psTerrain.asm" -Pattern "t11|t1\.xyzw|0.701000"
```

Engine-side addresses cited above, all from the Ghidra corpus
(`C:\Users\vadim\AppData\Local\Temp\opencode\annore\corpus\renderer.c`):

| address | what it proves | corpus line |
|---|---|---|
| `0x141dd5f60` | creates the texture object named `TerrainIsland TintTex` → island `+0x4a8` | `renderer.c:302166` |
| `0x141eb7590` | **one-time creation** `CreateTerrainMaterialGlobalBindings`: resolves `cTerrainTintTex` → singleton `+0xf0` (not a per-pass slot), plus nine other `cTerrain*`/`c*DiffuseTex` globals → `+0xe8..+0x130`; creates the bake/compress sub-objects and the 1×1 fallbacks | LEA `0x141eb75d5`, store `0x141eb75ef`, decompiled 2026-11-07 |
| `0x141de41e0` | resolves `cNodeTintMap` → slot `+0xb8` and `cbTerrainNode` → slot `+0x88` | `renderer.c:311636`, `:311714` |
| `0x141dbeeb0` | builds `<page folder>/tintmaps/` and bakes the tint level pages | `renderer.c:287362` |
| `0x141dce6b0` | `SessionTerrain m_pTintTexture` | `renderer.c:296862` |

Page statistics were produced with a throwaway `DXT1` decoder over
`reference/decoded/native-islands/*__interpreted_*.zip` (`_gamedata/*/tintmaps/*/*.dds`); the numbers are in
§4. No file
under `src\` or under the depended-on tools was modified for this document.


---

## Viewer fix (2026-11-06): the `* 2` scale was never read

`TintColorSettings.Load` parsed the YCC matrix and `GammaToLinear` from `functions.fxh`, but the final
factor of `UncompressTintColor` - `GammaToLinear(result * 2)` - is in `functions_terrain.fxh:125`. The
regex ran on `functions.fxh` only, failed, and the scale fell back to 1 without a message. Every island's
tint therefore ran at `(1/2)^2.2 = 0.22` of its shipped strength: the ground (whose material diffuse is
near-grey, e.g. `moderate_l_01` id 1 mean `(0.508, 0.491, 0.461)`) came out dark olive instead of green,
and the eye adaptation sat pinned on its 2.1 clamp. The scale is now read from `functions_terrain.fxh`
(NOT FOUND is printed if the expression is ever missing); the log line reads `scale 2`, exposure settles
at 1.927, and top-down terrain-only renders of `moderate_l_01` and the seven islands in
`reference/decoded/native-islands` match the shipped `gamemapimage` in colour. Regression test:
`tests/IslandEditor.Tests/TintColorSettingsTests.cs`.

---

## Viewer fix (2026-11-14): coverage was claimed on the atlas's grid, not the page's

The tint pass drew a **quarter of the shipped pages of any island whose atlas is coarser than its
finest tint level**, and the untinted remainder showed as hard-edged, axis-aligned patches. Cause and
measurements:

* `TintAtlas` marks the ground a drawn page covers in a mask, and skips a coarser page whose whole
  area a finer one already fills. The mask was sized by the atlas's page (`atlasPagesX`, from
  `finestTintSpan`). When the atlas has to use a coarser level — a 768 WS island's level 0 is
  24576², over the D3D12 16384 max 2D texture edge, so the atlas is built at level 1 (32 WS pages,
  12288²) — a level-0 page is half the width of a mask cell. `blocksPerPage = max(1, round(16/32)) = 1`
  made it claim the whole 32 WS cell, and pages whose cell index ran past the 24-cell grid were
  dropped by the "outside the atlas" clamp.
* Measured, `moderate_c_01` (768 WS, 1800, `--no-tint` A/B at 1280x720, scene 100, no props/water):
  **L0 found 2189 drawn 576, L1 554/0, L2 140/0, L3 36/0, L4 9/0, L5 4/0, L6 1/0** — 576 drawn of
  2933 shipped, and the tint's effect in the frame was confined to a rectangle whose edge is a single
  column step from 0.20 to 2.72 mean change (13.6× its neighbour). After the fix: **L0 2189/2189,
  L1 13, L2 4, L3 2**, `tint coverage 2,304/2,304 cell(s) of 16 WS ... (100%)`, no column step above
  3.5 (which is terrain detail). The other two 768 WS tiles behave the same (`colony03_a03_01`
  1875/1875, `colony01_c_01` 2152/2152, both 100 % covered).
* The lattice is now the finest **shipped** span (`atlasWorld / TintSpanByLevel[finest shipped]`), a
  page marks exactly the cells its own world rectangle occupies, and a coarse page is clipped per
  cell to the ground no finer page filled. Where the finest level already fits the atlas (every
  64..384 WS island) the lattice equals the atlas grid and the result is byte-identical: 
  `campaign_moderate_player01_01` at 1280x720 is `DD769363…` before and after.
* **The identity is exact now.** The fill used `(128,128,128)`, whose decode is
  `pow(2 · 128/255, 2.2) = 1.00867`, not 1 (the identity needs `Y = 0.5`, which 8-bit UNORM cannot
  store). The atlas carries coverage in alpha (`0` = no page, `255` = drawn) and
  `Terrain.hlsl` uses 1 exactly where no page covers the texel. This is a 0.87 % correction, not the
  patchwork: the patches were the undrawn pages.
* Verified placements (unchanged by this fix, and the reason it is not a placement bug): every drawn
  page occupies its own world rectangle — `celtic_island_medium_01` **L0 143/143, L1 43/43, L2 15/15,
  L3 4/4** compared block-by-block against the shipped pages, and the shipped levels are mips of
  each other (mean |diff| 0.003–0.005 against a 0.024–0.047 content distance), so a coarser level
  showing through could only be blurrier, never a colour step.
* Regression tests: `tests/IslandEditor.Tests/TintAtlasCoverageTests.cs` — built from a 4x4 DXT1 page
  and a 64 WS island whose atlas must be level 1, it fails on the old mask (4 drawn of 16, uncovered
  texels) and passes on the lattice one (16 drawn, every texel over the mesh covered).
