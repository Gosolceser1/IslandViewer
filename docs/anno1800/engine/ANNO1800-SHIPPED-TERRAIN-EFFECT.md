# Anno 1800 — running the shipped terrain effects (terrain / terrain_arctic / terrain_africa)

Game: **Anno 1800** only. Date: 2026-11-09. Status: inventory done, pipelines proven, not yet drawn.

## Why

The viewer draws every island with its own `Shaders/Terrain.hlsl`, which follows `terrain.fx`
only. Arctic snow is wrong because `terrain_arctic.fx` (`#define ENABLE_ARCTIC_SHADING` +
`include/terrain.fxh`) gives the spec map's red/green channels a different meaning (ice/snow,
`terrain.fxh:1296-1301`), fixes the gloss (`GetArcticTerrainGloss`, `functions_terrain.fxh:671`: snow
0.75, ice 0.8), adds a parallax ice sub-surface (`:1304`) and sub-surface scattering (`:1565`), and
drops the wet shore look (`:1421`). The hand shader reads spec.r as gloss on every island.

## Which effect an island uses — CONFIRMED (two methods)

1. **Exe:** the terrain renderer builds three effects from the pointer table at `0x1451f56f0`
   (`FUN_141da4f80` → `FUN_141da5990(this, i)`, AGENT-MATSHADER.md). Bytes read 2026-11-09:
   `0x1451f56f0 → 0x1451f5d18 "data/shaders/fx/terrain.fx"`,
   `0x1451f56f8 → 0x1451f5d50 "data/shaders/fx/terrain_arctic.fx"`,
   `0x1451f5700 → 0x1451f5cc0 "data/shaders/fx/terrain_africa.fx"`.
   The draw picks `*(DAT_1462bc670 + 0x188 + 8 * *(int*)(island + 0x2f0))` in `FUN_141de4da0`,
   `island+0x2f0` = the material set's `ShaderType`.
2. **Data:** `data/dlc03/config/engine/material_sets/arctic_01.xml` has `ShaderType 1`;
   `data/config/engine/material_sets/colony02_01.xml` (Enbesa) has `ShaderType 2`; temperate sets 0.

So **Enbesa islands are also drawn with the wrong shader** (`terrain_africa.fx`, vegetation
texture `cTerrainVegetateDiffTex`).

## The Arctic data — CONFIRMED (shipped file)

`arctic_01.xml` header: `SubSurfaceTexture data\dlc03\graphics\landscape\terrain\arctic\p_refraction_01.psd`,
`SubSurfaceTiling 6`, `SubSurfaceDistortion 0.8`, `SubSurfaceDepth 0.2` → `cbTerrainRenderParams`
`cSubSurfaceTiling@20 / cSubSurfaceDistortion@24 / cSubSurfaceDepth@28`, texture → `cTerrainSubSurfaceTex`
(t8). The field names are the exe strings at `0x1451f61b8..0x1451f6238`, next to `MaterialSet`.

## Pipelines on a real device — CONFIRMED

`ISLAND_SHIPPED_PSO="terrain_arctic;TerrainDefault;0;C4u_C4c_C4c"` (vertex layout = the 16-byte nugget
vertex, `NuggetVertexCodec`, `terrain.fxh:482-487`): **144 of 144 DX12 variants create** a root
signature and PSO (288 files, the other 144 are not DX12).
`TerrainDefaultSimple`: **0 of 144** — debug layer `d3d12:690`: the pixel shader reads a CBV at
`b0 space0` (`cbPerContext`) that the .fxo technique's root parameters do not cover. OPEN.

Variant axes (27 match the live globals): local `{DIFFUSE TINT GRIT}` ⊂ `{+NORMAL CAVITY}` ⊂
`{+BUMP PARALLAX SELF_SHADOWING}` (the terrain quality option) × `AA_SAMPLES 2/4/8` ×
GI on / `DISABLE_GLOBAL_ILLUMINATION` / `+DISABLE_CLUSTERED_SHADING +DISABLE_LSAO_SAMPLING`.
The live game (AA 2, GI on, high terrain) = `…_1ab380a7c326740119d9ac349a6adaf1.fxo`.

## What the live variant reads (`ISLAND_SHIPPED_PSO_DUMP`, RDEF of vsTerrain/psTerrain)

The VS reads only constant buffers (`cbPerFrame`, `cbCamera`, `cbScattering`, `cbTerrainRenderParams`
b0/space3, `cbTerrainNode` b1/space3) — no textures.

| PS slot | resource | viewer today |
|---|---|---|
| t0 / t1 space0 | `cNodeNormalMap`, `cNodeTintMap` (per node page) | has island normal/tint, not per node |
| t2..t5 space0 | `cBakedDiff/Height/Normal/SpecTexArray` (TERRAIN_BAKED_TEX_SIZE 512) | own bake: world-space normal, no height array |
| t6 / t7 | `cCliffDiffuseTex`, `cCliffNormalTex` | loaded |
| t8 | `cTerrainSubSurfaceTex` | **missing** (path above) |
| space1 t0..t25, cbuffers b0..b5 | shared scene set (shadow, clusters, cubes, LSAO, probes) | bound by the shipped plant path |
| space3 t0 | `cLightClusterBuffer` | zero buffer (plant path) |
| b0 space0 | `cbPerContext` (cViewport, cRenderPassHints) | plant path |
| b0 / b1 space3 | `cbTerrainRenderParams` (80 B), `cbTerrainNode` (64 B) | **missing** |

## Step 1 result — the shipped bake runs (2026-11-09, diagnostic)

`ISLAND_SHIPPED_DIAG=bake` (`Rendering/Dx12Viewer.ShippedTerrainBake.cs`) bakes nodes with the shipped
`terrain_baking` `TerrainBakeSplat` (`vsBaking` + `psBakeSplat`, variant `…_f0721d3b72a7a15b039482d556f23f9f.fxo`,
`BAKE_HEIGHT_MAP BAKE_NORMAL_MAP`) into the four `RTT_TERRAIN_BAKE` targets and writes them as PNG to
`%TEMP%\IslandEditor\shipped-bake\`.

- Fixes on the way: `FxoEffect` read `0x8001` names up to a NUL, so an exactly-8-character name
  (`vsBaking`, `hsBaking`, `dsBaking`) was lost — the record is `{u32 length, 0x8001, text}` (369/369
  records in the bake effect); 0 → **144/144** `TerrainBakeSplat` pipelines create. `ShippedPipelines.Pipeline`
  ignored the block's `ColorWriteEnable` and blend ops; it now applies them to every target (the bake's
  `0x7`; the plant draw blocks set none, so plants are unaffected).
- Inputs: each node's shipped `.tmc` chunk bytes unchanged (`TerrainMesh.RawChunks`, new), one draw per
  material, `cbTerrainBaking` from the island (ID/Repetition/AlphaSharpness, grid size, unit scale,
  material-texel size, `cTrnMatIDBlockSize`), the island's R32_UINT material ID/alpha textures, each
  material's maps as their own Texture2D with the engine's 4 mips, and the engine default map
  (`PTR_DAT_145f04e58`) for a material without one.
- `colony03_3rdparty09_01` (arctic_01, 28 materials), 4 L2 nodes, 112 draws, D3D12 debug layer on: exit 0,
  no validation message. Every target 85–100 % written; alpha stays 0 (write mask 0x7); normal mean
  (0.49..0.50, 0.49..0.50, 0.98..1.0) = tangent space; **gloss R (ice) 0..0.18, G (snow) 0.80..0.86** — the
  Arctic channel meaning the hand shader misreads. Images show snow, rock and blue ice with the ice exactly
  where gloss R is set.
- Open, printed as `RenderOmission`: the engine format id → DXGI table (targets use R8G8B8A8/R8/R8G8/R8G8B8A8
  as the bake doc reads ids 6/0xb/0xc/6); grit splat, decals, mip pass and BC1/BC4 compression not run;
  material draw order (ascending ID) not traced; material mips are a box chain, not the `.dds` levels.

## Step 1b — the shipped bake as a live pass (2026-11-09)

`ISLAND_SHIPPED_TERRAIN=1` (`Rendering/Dx12Viewer.ShippedTerrainBakeLive.cs`): pass `terrain-bake-shipped` in the
frame setup set. Each frame the camera-selected nodes (`TerrainNodeSelection`, `CreateTerrainQuadNode` rule) that have
no slice get one from a `TerrainBakePool` and are baked by `TerrainBakeSplat` into four `Texture2DArray`s
(`cBakedDiff/Height/Spec/NormalTexArray` layout, one slice per node), under the engine's per-frame bake budget.
`ISLAND_SHIPPED_DIAG=livedump` writes the first baked slices as PNG at exit.

- Slice count = trunc(budget 209,715,200 B × tier factor 1.55) / 2,883,584 B (four uncompressed 512² targets) =
  **112** (the engine's 763 uses the compressed 425,984 B set) — printed as `RO-SHIPPED-BAKE-LIVE`.
- **Coarse levels ship.** The loader built only the finest level, so at first 0 of 36 selected nodes (all
  level 5) had a chunk. `TerrainBuilder.RecordCoarseRawChunks` now keeps the coarser levels' chunks for the
  per-node effects only (not drawn by the merged mesh): +542 (colony03_3rdparty09_01), +56 (moderate_d_01),
  +1,941 (colony01_l_01). A node at a level with no chunk is split down (`RO-SHIPPED-BAKE-COARSE`).
- Result, debug layer on, exit 0, no validation message on all three: 31 / 37 / 25 nodes baked in the first
  frame, pool 31 / 37 / 25 of 112; the 6 / 21 / 0 nodes without a chunk are open sea. Dumped L2–L6 slices
  are 78–100 % written with plausible channel means.
- Frame with the pass on vs off: **0 of 921,600 pixels differ** (colony03_3rdparty09_01, 1280×720) — the pass
  leaves no state behind; nothing samples the arrays yet.
- Known: 3 / 4 / 10 chunks per island collide on a node key and are skipped (printed).

## Steps 2–4 — the shipped terrain draws (2026-11-09)

`ISLAND_SHIPPED_TERRAIN=1` now replaces the viewer's terrain pass (`Rendering/Dx12Viewer.ShippedTerrainDraw.cs`):

- **Effect by ShaderType** (table `0x1451f56f0`): `terrain` (moderate_d_01), `terrain_arctic` (colony03_3rdparty09_01),
  `terrain_africa` (colony02_d_01) all draw, D3D12 debug layer clean (only the informational `d3d12:679`, the discarded
  pre-pass normal output).
- **Two passes as the engine**: `TerrainNormalsDepth` writes depth, `TerrainDefault` shades with depth EQUAL
  (`sbTerrain`, terrain.fxh:1984-1990); a diagnostic with LESS_EQUAL and no pre-pass gives the identical image.
- **Compression stage** (`Dx12Viewer.ShippedTerrainCompress.cs`): each 512² bake target goes through the shipped
  `TerrainCompressDiffuse/Height/Spec/Normal` kernel into an `RF_R16G16B16A16_UINT` block target and is copied into the
  node's BC1/BC4 slice. Required: `functions_terrain.fxh:8-9` defines `BAKE_YCC_COMPRESSED`/`BAKE_POW2`, so psTerrain
  decodes the baked albedo from YCC (terrain.fxh:1058-1075) — uncompressed RGB arrays rendered purple/green.
  Slices = trunc(budget × factor) / 524,288 B = **620** (all four 512², 1 level; the engine: 425,984 B with 256² height/spec
  and 3/2 levels → 763).
- **Reader fix**: two `csCompressBC1` blobs share a name; `FxoDocument` now exposes each shader's `SourceHash` and each
  pass stage's, and `FxoDocument.ByteCode(pass, stage)` resolves by hash.
- **Bugs found on the way**: `cbTerrainNode` was written through the plant layout (silently skipped) — nothing drew;
  `cSSAOOffset` was 0 with no SSAO texture, so every shipped effect (plants too) had full ambient occlusion — now 1, the
  engine's off switch (functions_lighting_base.fxh:834); `cProjDesc` was unset (vsTerrain far-clip fade).
- **Data**: `cTrnRenderParams` (20, 7, 3, 1.5) live measurement (profile, writer not recovered); sub-surface values and
  texture from the set; `VegetateDiffuseTexture` from the set for terrain_africa; node normal map = one island texture at
  page density from the shipped height pages (6144² for 192 WS); render-format ids confirmed (ANNO1800-RENDER-FORMAT-IDS.md).
- **Result**: moderate and Enbesa look like the game's terrain (rock, grass, sand; no colour shift). Arctic is still very
  bright — the viewer's own terrain is equally bright there, so the cause is the shared lighting input (the game uses
  ambient `dlc03_02`, the viewer `dlc03_01`), not the shader. One flat grey rectangle on the Arctic island is unexplained.
- **Still RenderOmission**: no stencil, global tint map instead of streamed tint pages (`cNodeTintMap` null), no LOD
  cross-fade, zero `cbOceanFFT`/`cbWater` and null wave/water-info/vegetate-mask maps, shadow and reflection passes still
  draw the viewer's terrain, no TerrainGenerateMip, grit splat and decal bake not run, `TerrainDefaultSimple` (distant
  chunks) not built (its PS reads `cbPerContext` outside the .fxo root tables).

## Mips and the engine's array layout (2026-11-09)

`TerrainGenerateMip` (psGenerateMip, point copy of level 0, terrain_baking.fx:677-692) now fills levels 1–2 of the four
bake targets, and every level an array uses is compressed with the shipped kernels: Diffuse/Normal BC1 512² ×3 levels,
Height BC4 / Spec BC1 256² ×2 levels (from target levels 1–2), as `CreateBakedTerrainTexArrays` lays them out. The slice
set is therefore the engine's **425,984 B** and the live pool the engine's **763** slices (trunc(209,715,200 × 1.55) /
425,984). Checked on moderate_d_01, colony03_3rdparty09_01, colony02_d_01: debug layer clean. Not traced: where the
engine keeps the generated levels before compression (`RO-SHIPPED-BAKE-MIPTARGET`).

Not done: `TerrainDefaultSimple` — besides its root-table gap, the rule that puts a node on the simple layer (layer 1
in the pass callback) is not traced, so using it would be a guess.

## Plan (smallest steps that each produce a check)

1. Bake the four `cBaked*TexArray` with the shipped `terrain_baking.fx` (the `ShippedBake` probe
   already loads it), one slice per ground material (`cTrnBakedTexArrayIndex = groundMaterial+0x2c`).
2. Upload the raw `.tmc` nugget vertices per chunk and fill `cbTerrainNode` per chunk.
3. Fill `cbTerrainRenderParams` — `cTrnUnitScale`, island matrix/size, sub-surface values from the set.
   `cTrnRenderParams` (normal / parallax / self-shadow intensity, self-shadow length) has **no traced
   source yet**: `FUN_141de4da0` writes `param_1+0x30`, its producer is open.
4. Draw `TerrainDefault` from the effect `table[ShaderType]`, reusing the plant path's shared bindings.
5. Render every Arctic and Enbesa island and the all-island gate; compare against the game.
