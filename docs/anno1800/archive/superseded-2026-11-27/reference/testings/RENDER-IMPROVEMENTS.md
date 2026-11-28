# Renderer improvements from the binary (round 1)

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Each change below is driven by a recovered address, not by taste. All were built and tested on
`moderate_3rdparty06_01` from `<game>\maindata` (800×600 screenshot, `shot-after-dx12-state.png`).

## 1. Feature level 12_0 (was 11_0)

Evidence: `CDevice3D12::CreateDevice` at `0x141d45e50` calls
`D3D12CreateDevice(adapter, 0xC000, ...)` — `0xC000` is `D3D_FEATURE_LEVEL_12_0`, and the game has
**no fallback**.

```csharp
_device = D3D12CreateDevice<ID3D12Device>(adapter, FeatureLevel.Level_12_0);
```

Result: device creation succeeds on this install, render unchanged.

## 2. Swapchain flags `ALLOW_MODE_SWITCH`

Evidence: `CDevice3D12::SetupSwapChain` at `0x141d461d0` sets
`FLIP_DISCARD`, 2 buffers, `RENDER_TARGET_OUTPUT`, `SCALING_STRETCH`, `ALPHA_MODE_IGNORE`,
`ALLOW_MODE_SWITCH`, `SampleDesc {1,0}`, then `CreateSwapChainForHwnd(queue, hwnd, …)`.

```csharp
SwapChainFlags.AllowModeSwitch   // was SwapChainFlags.None
```

## 3. `MakeWindowAssociation(hwnd, 7)`

Evidence: the same function calls `MakeWindowAssociation(hwnd, 7)` after creating the swapchain.
`7` is `DXGI_MWA_VALID` (`NO_WINDOW_CHANGES | NO_ALT_ENTER | NO_PRINT_SCREEN`).

**This one nearly went in wrong.** Vortice names the flags differently from the DXGI constants:

```
None = 0
IgnoreAll = 1        <-- NOT 7
IgnoreAltEnter = 2
IgnorePrintScreen = 4
Valid = 7            <-- the value the game passes
```

The first attempt used `IgnoreAll` (=1) with a comment claiming it was 7. Reading the enum out of
`Vortice.DXGI.dll` caught it; the code now uses `WindowAssociationFlags.Valid`.

## Verified output

```
terrain  4 page(s), 864 chunk(s), 35,461 vertices, 57,452 triangles
bounds   min (0, -10.563, 0)  max (128, 19.785, 128)
water    deep (0.055, 0.161, 0.271)  from data/config/engine/ambientsettings/local/Moderate_01.xml
DX12     800x600  non-background 136,721/480,000 (28.5 %)  13 ms
```

Identical pixel coverage (136,721) before and after the device-state changes, so the swapchain and
feature-level edits changed state only, not the image.

## Open: stacked LOD shells are still visible

`shot-after-dx12-state.png` shows two darker terrain slabs below and beyond the water plane.
The LOD fill reports `1024 node tile(s): 852 from level 2, 172 from coarser levels (3 page(s)),
0 empty`, so the coarse pages are legitimate fallback — but they are drawn in full rather than
clipped to the tiles they own, which is what produces the shells.

This is the next renderer fix: clip a coarse chunk to the tiles that actually selected it, or skip
a coarse level entirely where a finer level already covers the tile.

Not fixed yet, and not claimed fixed.

## Still unresolved from the binary

- `CDevice3D12` root-signature creation: device `+0x80` is never called; `CShaderManager12` owns it
  (shader agent's scope).
- PSO descriptions: `CEffectFilePass12` owns them.
- `ResourceBarrier` is never called in the device layer.
- Concrete descriptor-heap types and MSAA count are engine-driven, not constants.
- Concrete swapchain format index is not a constant; `B8G8R8A8_UNorm` remains our choice.

---

# Round 2 — replacing invented constants with shipped data

## Underwater colour ramp now uses the ambient document

Before: the underwater base colour was two hardcoded literals and a hardcoded depth span:

```csharp
float depth = Math.Clamp((seaLevel - y) / 20f, 0f, 1f);
color = Vector3.Lerp(new Vector3(0.16f, 0.36f, 0.42f), new Vector3(0.05f, 0.15f, 0.28f), depth);
```

After: the shipped `<Water>` block. Field offsets recovered in `CAmbientSettings`
(`RD3D-SHADOW-WATER.md`): `+0xb44 ViewDepth`, `+0xb54 WaterColorDeep`, `+0xb60 WaterColorShallow`.

```csharp
float depth = Math.Clamp((seaLevel - y) / viewDepth, 0f, 1f);
color = Vector3.Lerp(shallow, deep, depth);
```

Runtime confirmation on `moderate_3rdparty06_01`:

```
water    shallow (0, 0.77, 0.82)  deep (0.055, 0.161, 0.271)  ViewDepth 12
         from data/config/engine/ambientsettings/local/Moderate_01.xml
```

If any of the three fields is missing the ramp is **omitted** (flat grey) and reported, rather than
falling back to a literal.

Visual effect: the shoreline now shows the shipped shallow teal blending to deep, instead of the
invented desaturated blue-green. Screenshot `shot-water-ramp.png`, 77,883 B vs 73,785 B before —
more colour variation, same 28.5 % non-background coverage.

## Light direction (round 1, still current)

`<LightDirection>` from the same document, negated because the shipped vector points along light
travel. Runtime: `light (0.3284, 0.6293, -0.7043)`.

## What is still invented, and labelled as such

```
RenderOmission  terrain shade: 0.70 + 0.30*|dot(normal, light)| (no decompiled formula recovered)
RenderOmission  terrain albedo detail: each material is one average colour (the engine samples its diffuse texture per pixel with per-material UVs)
```

Both are printed on every run so they can never be mistaken for engine behaviour.

## Round 2 — real terrain albedo from the material map

Evidence chain:

* `rd3d.data` carries `Terrain/MaterialIDs2` (one u32 per id block: six 5-bit ids) and
  `Terrain/MaterialAlphas2` (one u32 per texel: six 5-bit weights), plus `MaterialMapWidth/Height`,
  `MaterialIDBlockSize`, `GridWidth/Height` and `UnitScale`.
* `Terrain/MaterialSetFileName` resolves the material set; each material names a `DiffuseFileName`
  `.psd` and the shipped texture is `<stem>_0.dds`.
* Those textures are **BC7 (DXGI 98) at every mip**, and the engine never decodes them on the CPU:
  `0x141db9090` maps DXGI 98 to enum `0x2b`, inside the block range `0x21..0x2c` tested by
  `ValidateDesc` `0x141db9af0`, and `CreateResource` `0x141d67d10` writes `(&DAT_1451f5920)[format]`
  into the `D3D12_RESOURCE_DESC`. D3D12 decodes them.

So the viewer now:

1. reads the material map and the material set through `IslandSceneLoader.LoadTerrainMaterials`
   (same readers as the full scene, so the values cannot diverge);
2. decodes each diffuse `_0.dds` with `GpuTextureDecode` — upload the blocks, draw a fullscreen
   triangle that samples the surface into a 64×64 target, read it back. `CopyTextureRegion` cannot
   decompress BC7 (it returns `E_INVALIDARG`), which is why a sample pass is required;
3. blends the six per-texel weights per vertex, mapping world XZ to the material map with
   `world / (grid * unitScale) * mapSize`, and samples the map **bilinearly** across the four
   neighbouring texels — the engine binds the map as a texture, so nearest-texel sampling would show
   0.5-world-unit blocks.

Runtime on `moderate_3rdparty06_01`:

```
material map  256x256  block 2  ids 16384/16384  alphas 65536/65536  grid 4096x4096  unit 0.0313
material set  data/config/engine/material_sets/terra_01.xml  37 material(s)
albedo  28 texture(s) decoded by D3D12 (the engine's own block decoder)
albedo  28/37 material(s) coloured from their shipped diffuse average
albedo  12570/35461 vertices from the material map, 22891 underwater (water ramp), 0 height-ramp fallback
```

The nine materials with no `DiffuseFileName` (ids 32–39, 41) are object-only materials and cannot
appear in a 5-bit terrain id, so they are not misses.

## Coarse-LOD overdraw — fixed

A coarse chunk is emitted to fill tiles the finer levels left empty, but the build previously added
the **whole** chunk. Coarse chunks that overlapped already-covered ground were therefore drawn on
top of it. The build now keeps only triangles whose centroid lands in a tile that is still empty at
that point, which is exactly the chunk's reason to exist.

Runtime on `moderate_3rdparty06_01`: **57,452 → 37,399 triangles** (the 20k drop is double-drawn
coarse geometry), same 4 pages / 864 chunks / 35,461 vertices.

## The dark slabs — resolved (they were never skirts)

The two dark slabs under the water plane were **the terrain's stepped submerged edge showing around a
water quad that stopped exactly at the terrain bounds**. The engine's ocean is unbounded, so nothing
in the engine corresponds to that edge.

Proven by removing the variable, not by reasoning:

- `--no-water` (new flag): slabs vanish, non-background `134,551 → 104,315`.
- Extending the water quad one grid width on each side (`-128..256`): slabs vanish, water reaches the
  viewport edge, non-background `345,967`.

The skirt explanation recorded earlier was wrong twice: `..\..\archive\testings\AGENT-SKIRT.md` proves there is **no skirt
flag in the shipped vertices** (0 of 67,833 have a negative normal Y), and the shipped open-boundary
skirts are all below sea level. Skirt detection in the viewer was still corrected — it now marks a
vertex as a skirt when a duplicate exists at the same X/Z with a lower height, which is what the
data actually encodes.

## Round 3 — the material blend is a bake, not a surface shader

This corrects the assumption behind the viewer's per-vertex blend: the opaque surface shader never
sees `MaterialIDs2` / `MaterialAlphas2`.

Evidence:

- Opaque terrain callback `0x141c39550` calls `FUN_141de4c10(renderer, layer, technique)` three
  times: `(2,2) (0,0) (1,1)`. `FUN_141de4da0` turns those into `BeginTechnique(effect, technique)`
  at `FUN_141cdd150`, with the effect chosen by the material set's `ShaderType`
  (`*(int*)(island+0x2f0)`; `terra_01.xml` has `ShaderType 0`).
- Techniques 0/1/2 of `l_terrain.fx` are `TerrainDefault` / `TerrainDefaultSimple` /
  `TerrainDefaultDetailed`. The surface PS binds `cBakedDiffTexArray` (t14) and
  `cBakedSpecTexArray` (t15) as `texture2darray` and indexes them with `cTrnBakedTexArrayIndex`
  (cbTerrainNode `+0x38`) — **per draw, not per pixel**.
- The ID/alpha maps are consumed by a different shader: `psBakeSplat` in `terrain_baking.fx`
  (technique 0 `TerrainBakeSplat`, 1 `TerrainBakeSplatDetailed`), which binds them as `R32_UINT`
  (`dcl_resource_texture2d (uint,uint,uint,uint)`, engine enum `0x15`).

Bake math, from the compiled PS:

```
W = sum over 4 bilinear taps, sum over k = 0..5
        bilinear_weight * (id_k == material ? alpha_k / 31 : 0)
if (W < 0.02) discard
uv  = islandPosXZ / Repetition            (three projections, triplanar)
w_k = |n_k|^(16 * diffuse.a)              (normalised)
col = sum w_k * diffuse_k ,  spec = sum w_k * spec_k
cov = sat(AlphaSharpness*(sat(col.r)-1) + W*(AlphaSharpness+1))
o0  = (col.g, col.b, col.a, cov)          (red is consumed as the mask)
```

- No normalisation by `sum W`; the alphas are authored so the six weights sum to <= 1.
- ID texel = `floor(pos / MaterialIDBlockSize)`, alpha texel = `floor(pos)`.
- Packing is six 5-bit fields, LSB first: `word & 31`, then `ubfe 5,5,5,5` at 5/10/15/20, then
  `ubfe 5` at 25.

Consequence: per-vertex averaging approximates the **bake output**, not the surface shader, and the
runtime message now says exactly that. A faithful implementation bakes one splat per material into a
texture and samples that texture — a bake job, not a shading tweak. Full detail:
`AGENT-MATSHADER.md`.

## Round 4 — the bake is implemented, and sampled per pixel

The viewer now performs the splat bake on the CPU and the surface shader samples the result, which
is the engine's own split (bake → baked array → per-draw index).

Bake (`TerrainMaterialColors.BakeAlbedo`, 512×512 RGBA8), per texel:

```
for each of 4 bilinear taps over the material map:
    W[id] += bilinear * alpha_k/31        (six 5-bit slots per word)
if sum(W) < 0.02: alpha = 0, no material
colour = sum(W[id] * diffuse_id(islandXZ / Repetition_id))
alpha  = 255 where a material exists
```

- `<Repetition>` and `<AlphaSharpness>` are read per material out of `terra_01.xml`; `Repetition`
  is the UV divisor the shader uses (`uv = islandPosXZ / Repetition`).
- The diffuse is sampled bilinearly with wrap from the D3D12-decoded 256×256 surface.
- Only the XZ projection is used. The engine's triplanar projection and per-pixel coverage need
  per-texel normals and are printed as a `RenderOmission`.

Rendering:

- The bake is uploaded as `t1`; the terrain PS samples it at `tintUV * (atlasWorld / gridWorld)`
  (`materialUvScale`, two extra root constants — 24 dwords now).
- Alpha 0 falls back to the vertex colour, so the underwater ramp still shows where no material
  exists.
- **Double gamma removed.** The diffuse bytes are already sRGB; the shader was applying
  `pow(1/2.2)` on top, which washed the terrain out. The terrain PS now outputs the sRGB value
  directly. (Water keeps its encode; its colour comes from linear document values.)

New omission, measured rather than guessed: the shipped tint atlas is multiplied into the albedo,
and its mean is `0.506/0.457/0.506` — a ~50 % darkening with a slight magenta cast. The engine's
tint composition is not recovered, so it is labelled.

## Round 5 — the lighting term is not a wrap term



The invented `0.70 + 0.30*|dot(normal, light)|` was wrong in form, not just in magnitude.

Proven:

- `<LightDirection>` is read by `FUN_141c70b20` into `CAmbientSettings+0x6f8` and replicated to three
  time-of-day slots `+0x6d4/+0x6e0/+0x6ec`; `FUN_141c719f0` recomputes two of them per frame from
  elevation/azimuth, `FUN_141e74050` damps them.
- `FUN_141e678a0` builds `cbPerFrame` (748 bytes at `struct+0x60`) and uploads it at `0x141e68674`
  (`MOV R8D,0x2ec`). `cLgtDirection` is at **+0x130**, `cLgtDirectionInv` at +0x140.
- Diffuse = `albedo · shadow · cLgtDiffuse · max(N·S, 0) · π`, then the final `×0.25` — so the
  diffuse factor is `π·0.25 = 0.785`.
- Ambient = `albedo · cLgtAmbient · (0.30, 0.37, 0.40)` plus a grazing-angle prefiltered-specular
  cube term with a `cPrefilteredBRDF` LUT.
- No hemisphere, no half-Lambert, no wrap on diffuse; the only "wrap" is a specular energy divisor.
- Normals: the world vertex normal (`COLOR1`, `*2−1`, rotated by `cTrnIslandMatrix0/1`) blended
  toward the normal map by `0.7·(1−N·S)²`.
- `cExposure`, `cToneMapping*`, `cGammaAdjust`, `cInvGammaAdjusted` are all `[unused]` in both
  `psTerrain` variants. The `2.2` sequences are texture sRGB decodes; the last instruction is a
  plain `×0.25`.

Applied: the viewer now uses `ambient + diffuse·max(N·L, 0)` instead of an absolute dot, so
back-facing terrain is no longer lit. The magnitudes remain a placeholder (0.70/0.30) because the
ambient/diffuse colours are ambient-graph curve evaluations that are not recovered; that is stated
in the `RenderOmission`, together with the missing shadow term. Full detail: `AGENT-LIGHT.md`.




## Round 9 — shading moved to the pixel shader

The vertex now carries its **world normal** instead of a precomputed shade factor (same 44-byte
stride, `Shade` replaced by `Normal` at offset 32). The pixel shader does:

```
n     = normalize(input.normal)
ndl   = saturate(dot(n, lightOrColor))          // light direction from the ambient document
shade = ambientShare + diffuseShare * ndl       // per-channel, live-measured split
color = saturate(albedo * shade * tint)
```

- `lightOrColor` carries the terrain light direction for the terrain draw and the deep water colour
  for the water draw — the field was already there, just unused by terrain.
- Root constants grew 24 → 32 dwords to carry `ambientShare` and `diffuseShare`.
- When no ambient document resolves, the viewer passes `ambientShare = 1`, `diffuseShare = 0`, so
  "no light" means unlit-but-visible rather than black.

This is also the prerequisite for normal mapping: the shader now has a per-pixel normal to perturb,
and the engine's blend toward the normal map (`0.7·(1−N·S)²`, `AGENT-LIGHT.md` lines 1005-1010) can
be added without another layout change.

The split was then changed from a normalised one to the engine's actual HDR values scaled by the
`×0.25` that `psTerrain` applies at line 1047:

```
ambient  (0.4507, 0.5382, 0.6812)   = (1.8029, 2.1529, 2.7247) x 0.25
diffuse  (0.8158, 0.6757, 0.4697)   = (3.2632, 2.7027, 1.8790) x 0.25
```

At `N·L = 1` these sum slightly above 1 and the swapchain clamps — which is what the engine does,
since `psTerrain` has no tone-mapping stage.

**Atmospheric haze** is now wired from the ambient document's `<Atmosphere>` block:
`WeatherFogColor` (0.750, 0.750, 0.770) and `WeatherFogDensity` (1.0) are real; the 140/360 world-unit
distances are a **viewer choice** because the engine's scattering distances
(`ScatteringStartVariance` / `ScatteringFallOffVariance`) were not recovered into a distance formula.
First attempt at 60/200 washed the whole island out — proof that the distances matter more than the
colour.





## Round 8 — live validation of the pass map and the tier vector



Read from the running process (PID 27868) via `ReadProcessMemory`, no attach.

**Pass array** — `*(0x1462d7748)+0x348`, 19 slots, and every vtable matches the map recovered
statically:

```
[ 0] id= 0  vtable 0x1451fb550     [10] id=10  vtable 0x1451fbcc8
[ 1] id= 1  vtable 0x1451fb640     [11] id=11  vtable 0x1451fb730
[ 2] id= 2  vtable 0x1451fb5f0     [12] null
[ 3] id= 3  vtable 0x1451fb5a0     [13] id=13  vtable 0x1451fbd18
[ 4] id= 4  vtable 0x1451fbbd8     [14] id=14  vtable 0x1451fb6e0
[ 5] id= 5  vtable 0x1451fbbd8     [15] null
[ 6] id= 6  vtable 0x1451fbbd8     [16] id=16  vtable 0x1451fbc28
[ 7] id= 7  vtable 0x1451fbbd8     [17] null
[ 8] id= 8  vtable 0x1451fb690     [18] id=18  vtable 0x1451fb780
[ 9] id= 9  vtable 0x1451fbaa8
```

Every address equals the documented vtable for that pass id, and **12 / 15 / 17 are null**, exactly as
predicted from the factory switch. `hasWork` was set on passes 1, 5, 8, 13, 14 and 16 in that frame.

**Tier vector** — `CEngineSettings+0x198`, 5 elements:

```
tier 0  view 450  LOD0  0  LOD4 375     Low
tier 1  view 500  LOD0  0  LOD4 425     Medium
tier 2  view 550  LOD0 20  LOD4 450     High
tier 3  view 650  LOD0 20  LOD4 525     VeryHigh
tier 4  view 750  LOD0 30  LOD4 600     UltraHigh
```

These are the document's values verbatim, and tier 4 is byte-for-byte what the embedded tier at
`+0x90` holds. So the open question — "does the XML vector ever reach the selector?" — is closed:
`vector[4]` is the copy, and the selector reads it.

## Round 7 — the bake had silently disabled terrain shading



Changing the shading formula produced a **byte-identical screenshot** (same SHA-256), which exposed a
real bug: since the bake landed, the pixel shader used `baked.rgb` whenever `baked.a > 0.5`, so the
vertex colour — and therefore all shading — was ignored on every material-covered pixel. The terrain
was flat-lit.

Fix:

- `TerrainVertex` gained a `Shade` field (COLOR1); `Colorize` now writes albedo into `Color` and the
  ambient+diffuse factor into `Shade` instead of pre-multiplying.
- The PS does `albedo * input.shade * tint`, so shading applies to the baked albedo.
- Vertex stride 32 → 44, and **`IASetVertexBuffers` had its own hard-coded 32** — missing that
  produced a frame of giant neon triangles. Both now use 44.
- The split itself is now per-channel, normalised from the live-measured colours:
  `ambient (0.395, 0.515, 0.736)` and `diffuse (0.605, 0.485, 0.264)`, so the sky fill dominates blue
  and the sun dominates red.

Verified on the install (`non-background 345,967`), screenshot `shot-shaded-bake.png`.

## Round 6 — live memory, and what it settled



Ran the game (PID 30468) and read the process directly. Ghidra's live-memory debugger is the
`Debugger-agent-dbgeng` path (installed: `ghidradbg 12.2` + `ghidratrace`; `dbgeng.dll` is present in
`System32`, so x64dbg is not required).

**LOD selection — resolved.** `DAT_1462bc5e8` → settings object; the embedded tier at `+0x90` held

```
LOD0..4 = 30 / 60 / 100 / 200 / 600   (squares 900 / 3600 / 10000 / 40000 / 360000)
viewDistance 750   objViewDistance 600
```

which is exactly `UltraHigh` from `enginesettings/default.xml`, **not** the compiled defaults
`20/60/140/200/400`. So the XML table does reach the selector, and the viewer's level-0 choice is
confirmed against the running game rather than only against the formula.

**`CAmbientSettings` located and validated.** Scanning for the light vector found four 12-byte slots
at `+0x6d4/+0x6e0/+0x6ec/+0x6f8`, all `(-0.328436, -0.629321, 0.704333)`. Taking `+0x6d4` as the
base anchor gives an object whose known offsets all match:

```
+0xb30 WaveAmplitude      = 0.25
+0xb44 ViewDepth          = 12
+0xb54 WaterColorDeep     = (0.054902, 0.160784, 0.270588)
+0xb60 WaterColorShallow  = (0, 0.776471, 0.815686)
```

That is the first end-to-end confirmation that our recovered `CAmbientSettings` field map is right.

**Why the lighting colours are not in the document.** `Moderate_01.xml` contains no ambient or
diffuse colour at all — only `AmbientVariance`, `DiffuseVariance`, `SunAO` and three
`DiffuseCubePathN` sky panoramas. The colours are derived by sampling the sky cube, which is why no
constant exists to find statically.

**The colours were then read live and confirmed against the shader.** `cbPerFrame` (748 bytes) holds:

```
+0x130  cLgtDirection  (CB3[19]) = ( 0.1927, -0.6118,  0.7672)   time-of-day adjusted
+0x140  cLgtDirectionInv         = (-0.1927,  0.6118, -0.7672)
+0x170  cLgtAmbient    (CB3[23]) = ( 2.4519,  2.7706,  2.9152)   sky, blue-dominant
+0x180  cLgtDiffuse    (CB3[24]) = ( 3.7558,  2.6097,  1.0455)   sun, warm
```

The ambient/diffuse assignment is not inferred from colour temperature: in `01_psTerrain.asm`,
`CB3[24]` is the register multiplied by `N·L` and `0.25` (lines 1021-1048), while `CB3[23]` scales
the prefiltered reflection cube (lines 977-986). Both are HDR, so they are the reference target for
the lighting term rather than values a viewer can use raw without tone mapping.

Reading them required attaching a debugger, which **crashed the game once** — the automated reader
(`tools\annore\live_read.py`) now uses `ReadProcessMemory` only, with no attach.

