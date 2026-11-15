# Island bake — the real pass sequence

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Short version: **the bake code is not in `data\script`, `data\config` or `data\infotips`.** It is
`data/shaders/fx/terrain_baking.fx` (42,828 B, archive 1, offset 9,203,522,875, sha256
`732fb197e8c2ec31`), read from `<game>\maindata` through the archive index. The repository holds no
extracted `data` tree (`workspace\` contains only `diagnostics`), so every quote below is from that
archived file.

Everything below is quoted from that file and from `include/constants_terrain.fxh` /
`include/functions_terrain_internal.fxh`. No inference about what a pass "probably" does.

## Render targets (engine strings)

The exe names three targets next to each other:

```
RTT_TERRAIN_BAKE   RTT_TERRAIN_BAKE_COMPRESS   RTT_TERRAIN_GRIT_BAKE
```

and the baked texture arrays:

```
TerrainBakingDiff0/1   TerrainBakingHeight0/1   TerrainBakingNormal0/1   TerrainBakingGloss0/1
```

`0/1` is the double buffer. The node selects its slice with `cTrnBakedTexArrayIndex`
(`constants_terrain.fxh`).

## Passes, in file order

| # | Technique | Render target | Topology | Vertex layout | Shaders |
|---:|---|---|---|---|---|
| 1 | `TerrainBakeSplat` | `RTT_TERRAIN_BAKE` | TriList | `NuggetsVertex` | `vsBaking` → `psBakeSplat` |
| 2 | `TerrainBakeSplatDetailed` | `RTT_TERRAIN_BAKE` | Patch4 | `NuggetsVertex` | `vsBaking` → `hsBaking` → `dsBaking` → `psBakeSplat` |
| 3 | `TerrainBakeGritSplat` | `RTT_TERRAIN_GRIT_BAKE` | TriList | `NuggetsVertex` | `vsBaking` → `psBakeGritSplat` |
| 4 | `TerrainBakeGritSplatDetailed` | `RTT_TERRAIN_GRIT_BAKE` | Patch4 | `NuggetsVertex` | `vsBaking` → `hsBaking` → `dsBaking` → `psBakeGritSplat` |
| 5 | `TerrainBakeDecal` | `RTT_TERRAIN_BAKE` | TriStrip | none (no VB) | `vsBakeDecal` → `psBakeDecal` |
| 6 | `TerrainGenerateMip` | `RTT_TERRAIN_BAKE` | TriList | `PostEffectVertex` | `vsGenerateMip` → `psGenerateMip` |
| 7 | `TerrainCompressDiffuse` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=false, convertToYCCpow2=true)` |
| 8 | `TerrainCompressNormal` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=true, convertToYCCpow2=false)` |
| 9 | `TerrainCompressHeight` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC4(float3(1,0,0))` (R only) |
| 10 | `TerrainCompressSpec` | `RTT_TERRAIN_BAKE_COMPRESS` | — | — | CS `csCompressBC1(I, highQuality=true, convertToYCCpow2=false)` |

Dependency chain (fixed by the targets, not by the listing order):

```
splat(s) + grit + decal  ──►  RTT_TERRAIN_BAKE  ──►  mip chain  ──►  BC1/BC4  ──►  RTT_TERRAIN_BAKE_COMPRESS
```

The per-material loop that calls `TerrainBakeSplat` once per material is engine-side; the shader
only bakes one splat per draw (`cTrnBakeSplatData.x` = material id).

## Bake state block

```hlsl
renderstateblock sbTerrainSplatBaking
{
    CullMode         = NONE;
    ZEnable          = FALSE;
    ZWriteEnable     = FALSE;
    ColorWriteEnable = 0x7;          // RGB only, alpha is written by the shader into each target
    STANDARD_ALPHA_BLEND_STATES;
}
```

`sbTerrainBaking` (mip and compress passes) is `CullMode = NONE; ZEnable = FALSE;` only.

## What each pass writes

`psBakeSplat` / `psBakeDecal` return:

| Target | Contents |
|---|---|
| `SV_Target(0)` | albedo RGB + coverage alpha |
| `SV_Target(1)` | material height (r) + alpha |
| `SV_Target(2)` | gloss/spec RGB + alpha |
| `SV_Target(3)` | normal (only when `BAKE_NORMAL_MAP` is defined) |

`psBakeGritSplat` writes only targets 0–2 (no normal).

`psGenerateMip` point-samples LOD 0 of `cMipGenDiffuseTexture`, `cMipGenHeightTexture`,
`cMipGenGlossTexture`, `cMipGenNormalTexture` into the same four targets. The file itself marks the
missing filter:

```hlsl
// TODO: Fetch 4 pixels and average them, weighted by diff alpha
```

So mip generation is a copy today, not a filtered downsample — a fact the editor must reproduce,
not "improve".

## The coverage math (this is the core of the bake)

Material map layout: each texel carries **three material IDs in two blocks** (`MatIDs1`, `MatIDs2`)
and their alphas. `cTrnMatIDBlockSize` is the ID block size (2×2 or 4×4 alpha texels per ID block).

`GetMaterialCoverage(materialID, texCoord, matIDBlockSize)`:

1. fetch the 2×2 neighbour texels around `texCoord`;
2. for each, compare each of the 6 ID slots against `materialID`;
3. multiply the matching slot's alpha by the bilinear factor of that texel;
4. sum.

Then in `psBakeSplat`:

```hlsl
float coverage = GetMaterialCoverage(materialID, matTexCoord, cTrnMatIDBlockSize);
clip(coverage - 0.02);
...
float finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness);
```

with

```hlsl
float BlendSplat(float diffuseAlpha, float coverage, float sharpness)
{
    return saturate(sharpness * (saturate(diffuseAlpha) - 1) + (sharpness + 1) * coverage);
}
```

Grit is a second coverage on top of the material:

```hlsl
float GetGritCoverage(float3 normalWS, float gritDirection, float slopeThreshold)
{
    float a = 1.0 - saturate(abs(gritDirection - normalWS.y));
    a = pow(saturate(a + slopeThreshold), 16);
    return a;
}
...
float finalAlpha = BlendSplat(diff.a, coverage, alphaSharpness) * gritAlpha;
```

## Texture sampling (tri-planar)

`SampleTextures` samples diffuse, spec, height and normal three times each (ZY, XZ, XY), weights
them with

```hlsl
float3 w = abs(vertexNormalWS.xyz);
w = AbsPow(w, 16 * float3(diffAlphaX, diffAlphaY, diffAlphaZ));   // 45° border fix
w /= (w.x + w.y + w.z);
```

and blends. With `cTrnBakeDisplacementEnabled`, `GetHiResPositionNormal` replaces the interpolated
normal with the page data:

```hlsl
float lo = SampleTerrainHeightMap(positionWS);                    // cTerrainHeightTex
float hi = UnpackTerrainNodeHeightMap(cHeightPageTex);            // page height
float h  = lo + hi;
normalWS = UnpackTerrainNodeNormalMap(cNormalPageTex);            // page normal
```

`UnpackTerrainNodeHeightMap` maps 0..1 to `±TERRAIN_COMPACTED_HEIGHT_MAP_RANGE`; the node page
UV is `GetNodePageTexCoord(positionOS, cTrnGritNormalParams.xy, cTrnGritNormalParams.z)` adjusted by
`cTrnHeightPageUVFactor` / `cTrnHeightPageUVOffset`.

## `cbTerrainBaking` — the exact inputs

| Field | Meaning (from the source comment) |
|---|---|
| `cTrnBakeSplatData` | x = material ID, y = texture repetition, z = alpha sharpness |
| `cTrnBakeGritData` | x = grit direction, y = grit slope threshold |
| `cTrnIslandSize` | island width/length in WS |
| `cTrnCompressTexelSize` | 1/width, 1/height of the baked texture |
| `cTrnUnitScale` | size of one nugget (1 NWS) in WS |
| `cTrnBakeMatTexelSizeWS` | size of one material-map texel in WS |
| `cTrnIslandMatrix0/1` | island transform (rotA, rotB, transX) / (rotC, rotD, transZ) |
| `cTrnIslandMatrixInv0/1` | inverse transform |
| `cTrnGritNormalParams` | normal page: offset X, offset Y, size |
| `cTrnBakeDisplacementEnabled` | tessellation displacement on/off |
| `cTrnHeightPageUVFactor`, `cTrnHeightPageUVOffset` | page height UV correction |
| `cTrnMatIDBlockSize` | ID block size (2×2 or 4×4) |
| `cTrnDecal*` | decal node size, world matrix, material flags, colour, opacity, gloss, height, icyness, snowness |

The decal flags match `TerrainDecalBakeFlags` in `TerrainTypes.h`:
`TDB_BAKE_NORMAL 0x1`, `TDB_BAKE_HEIGHT 0x2`, `TDB_BAKE_ICE_SNOW 0x4`, `TDB_ARCTIC_SHADING_ENABLED 0x8`.

## Compression

`csCompressBC1` is `[numthreads(16,16,1)]`, reads a 4×4 block with `TEXELFETCH2D_OFFSET`, computes
per-component min/max, optionally refines with least-squares, optionally converts to YCC with the
luminance in green, and writes `uint4(maxInt, minInt, indices0, indices1)`.
`csCompressBC4` does the same for one channel (`dot(channelMask, sample)`), writing
`uint4(minInt<<8|maxInt, i0, i1|i2, i3)`.

Diffuse is YCC (`convertToYCCpow2=true`), normal and spec are high-quality BC1, height is BC4.

## What the final bake is

The bake has **two outputs, and only one of them is a file**.

### 1. Runtime (GPU) — the actual baked terrain

Four texture arrays, one slice per terrain node (`cTrnBakedTexArrayIndex`), double-buffered as
`TerrainBakingDiff0/1`, `TerrainBakingHeight0/1`, `TerrainBakingNormal0/1`,
`TerrainBakingGloss0/1`:

```
RTT_TERRAIN_BAKE (RGBA16F-ish, 4 targets)
  → TerrainGenerateMip
  → TerrainCompressDiffuse / Normal / Spec (BC1) + Height (BC4)
  → RTT_TERRAIN_BAKE_COMPRESS
  → cBakedDiffTexArray / cBakedHeightTexArray / cBakedSpecTexArray / cBakedNormalTexArray
```

These arrays are **not shipped**. They are rebuilt every session from the recipe below.

### 2. On disk — the recipe, per island

`data/…/<island>/_gamedata/<island>/` (measured on `moderate_3rdparty06_01`):

| Path | Files | What it is |
|---|---:|---|
| `normalmaps/<level>/<x>x<y>.ctt` | 63 | height pages (`_CTT` + size + zlib + FileDB) |
| `meshes/<level>/<x>x<y>.tmc` | 26 | chunk meshes (FileDB) |
| `tintmaps/<level>/<x>x<y>.dds` | 80 | tint map pages |
| `mapimage.{png,dds×3}` | 4 | overview image + mip chain |
| `activemapimage.{png,dds×3}` | 4 | active-area image + mips |
| `gamemapimage.{png,dds×3}` | 4 | game-map image + mips |
| `<island>.a7m\|rd3d.data` | 1 | grid, material map (IDs + alphas), tint page params |
| `<island>.a7m\|gamedata.data` | 1 | simulation state |

No baked diffuse / normal / gloss page ships anywhere in that folder. The 89 `.dds` are 80 tint
pages plus 9 map-image mips.

### The recipe chain, end to end

```
data/config/engine/material_sets/terra_01.xml
  <Material><ID>1</><FileName>…/moderate/m_beach_01.xml</>
    <DiffuseFileName>…/m_beach_01_diff.psd</>
    <HeightFileName>…/m_beach_01_height.psd</>
    <SpecFileName>…/m_default_spec.psd</>
    <NormalFileName>…/m_beach_01_norm.psd</>
rd3d.data  MaterialIDs2 + MaterialAlphas2 + MaterialIDBlockSize   → coverage
tintmaps/*.dds                                                   → tint, applied at draw
normalmaps/*.ctt                                                 → page height/normal
meshes/*.tmc                                                     → the terrain surface
                 ↓  TerrainBakeSplat (per material) + GritSplat + Decal
                 ↓  TerrainGenerateMip
                 ↓  BC1 / BC4
        cBakedDiff/Height/Spec/NormalTexArray
```

At draw time the tint is applied on top of the baked albedo
(`albedo.rgb = saturate(albedo.rgb * tint.rgb)`), so the tint page is the last colour stage, not
part of the bake.

### What `CTerrainIsland::SerializeBinary` writes

The 210× `CSession::ProcessResource: Serializing island file...` lines in the game log are
`rd3d::CTerrainIsland::SerializeBinary` (`TerrainIsland.cpp`). That serialises the island's binary
state during load — it is not the texture bake and it does not write to the read-only archives.
The texture arrays stay in VRAM.

## Chain measurements (no hardcoded content)

Every link below was read from `moderate_3rdparty06_01`'s own documents; the numbers are what those
documents carry, not viewer defaults. The acceptance gates for a change to this chain are the
all-island ones (`docs/anno1800/audit/ALL-ISLAND-TESTS.md`): `SequenceCore --island-audit "<game>" <csv>`,
`IslandViewer --dump-props` over the full island list, one headless frame per island, and one render
per world size.

| Link | What the shipped documents resolve to |
|---|---|
| B1 rd3d terrain header | grid 4096², material 256² block 2, tint 512², page 512, node 32, cluster 32, unit 0.03125 |
| B2 island ambient | `Moderate_01` → `config/engine/ambientsettings/local/Moderate_01.xml` |
| B3 material set | `terra_01.xml` → `config/engine/material_sets/terra_01.xml` (**profile value**) |
| B4 material set lists resolvable materials | 37 materials (terrain `FileName` + vegetation `ObjectFileName`) |
| B5 material textures resolve | 112 slots, each resolving to its `<stem>_0.dds` of the `_0/_1/_2` split-mip ladder, 0 missing |
| B6 material map ids resolve in the set | the alpha-positive ids all resolve by XML `<ID>` to a declared material. The earlier `27, 28, 29 not declared` finding came from a non-spatial alpha join and is withdrawn (`docs/anno1800/archive/MATERIAL-ID-SPACE-CURRENT.md`) |
| B7 height pages match rd3d flags | 63 declared, 63 present |
| B8 tint pages match rd3d flags | 80 declared, 80 present |
| B9 mesh pages match HasMeshArray | 26 declared, 26 present |
| B10 tint page size matches rd3d | dds 512×512 |
| B11 prop files and instances resolve | 99 prop files, 1,848 instances, 0 missing |

The page sets are **derived**, not assumed:

- `Terrain/AllNormalMapLevels/Levels/None/Flags/map` is one byte per page, `width`/`height` give the
  page grid; set bits = 44+14+4+1 = **63** = the `.ctt` files.
- `Terrain/TintMapLevels/Levels/None/Flags/map` = 59+16+4+1 = **80** = the tint `.dds` files.
- `Terrain/Levels/None/HasMeshArray/bits` is one bit per node (LSB-first, row-major); grouping nodes
  by `NodesPerMeshCluster` gives 16+4+1+1+1+1+1+1 = **26** = the `.tmc` files.
- `Terrain/MaterialIDs2` is 16,384 u32 blocks, six 5-bit ids each; `MaterialAlphas2` is one u32 per
  texel with the same 6×5-bit packing (`functions_terrain_internal.fxh`).

So every page the bake consumes is reachable from `rd3d.data` alone and matches the index exactly.
The one link this island does not carry itself is the material-set choice: its `rd3d` has no
`Terrain/MaterialSetFileName`, so the profile default (`terra_01.xml`) is used and the run prints it
as `PROFILE default (no shipped document names it)`. An island whose document does name a set
(`IslandSceneLoader.ReadMaterialSet` reads `Terrain/MaterialSetFileName` first) uses that one.

## What is not in the shipped text

The bake *driver* — how many splats, in which order, which node/page is bound, and how the result is
written back to the island file — is engine-side:

- `rd3d::CTerrainIsland::SerializeBinary` (`TerrainIsland.cpp`) — the "Serializing island file..."
  the game log prints 210× per session;
- `rd3d::CSessionTerrain::CreateVegetateMask` (`SessionTerrain.cpp`) — the vegetation mask;
- `rd3d::CRenderInterface::ProcessSessionCreateTerrain` / `ProcessSessionCreateEmptyIsland`.

Those three are the next Ghidra targets if the editor has to reproduce the driver, not just the
passes. Everything the passes consume is in `cbTerrainBaking`, and that is fully listed above.
