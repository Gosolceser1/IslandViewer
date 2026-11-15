# Terrain bake port — design (2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **design only, not implemented.** The array gate (§5), the slice footprint (§8) and the
terrain-level rule (§9) are resolved; stage 1 is unblocked. §4 is the original sketch; where it
differs from §5/§6/§8/§9, those win.

## 1. Why

GPU timestamps on `benchmark_island` (Release, RTX 4090, `gputime` log line):

| span | ms/frame |
|---|---|
| terrain draws (current per-pixel material path) | **66–69** |
| same draws, pixel shader replaced by a constant | **0.43** |
| shadow | 23 |
| props | 9 |
| everything else | < 0.5 |

The cost does not change between 320x180 and 1920x1080, and it is the terrain pixel shader: it
re-runs the material splat (`SampleTextures` / `GetTriPlanarWeights`, nested 6×6×5 loops over the
material-map slots) and four more full splat evaluations for the height bump (`CompositeHeightAt`),
on every pixel, every frame.

The engine does that work **once**, in `terrain_baking.fx`, into four texture arrays, and the
surface only samples them (§3). That is the port.

## 2. What the engine bakes (shipped source, quoted in `docs/anno1800/engine/TERRAIN-BAKE.md`)

- `TerrainBakeSplat` (`vsBaking` → `psBakeSplat`), drawn **once per material** with
  `cTrnBakeSplatData = (ID, Repetition, AlphaSharpness, 0)` and `STANDARD_ALPHA_BLEND_STATES`,
  `ColorWriteEnable 0x7`, no depth (`sbTerrainSplatBaking`).
- MRT: `SV_Target0` albedo, `1` height, `2` gloss/spec, `3` normal (`BAKE_NORMAL_MAP`).
- `TerrainBakeGritSplat` (`psBakeGritSplat`) for the grit-enabled materials, reading the
  already-baked normal (`cGritBakedNormalTexture`).
- `TerrainBakeDecal`, `TerrainGenerateMip` (a point-sampled **copy**, the source's own TODO), then
  BC1 (diffuse YCC, normal, spec) and BC4 (height) compression into `RTT_TERRAIN_BAKE_COMPRESS`.
- Output: `TerrainBakingDiff/Height/Normal/Gloss0/1` = `cBakedDiffTexArray`,
  `cBakedHeightTexArray`, `cBakedSpecTexArray`, `cBakedNormalTexArray` (`constants_terrain.fxh:58-61`).

## 3. How the surface reads them (`include/terrain.fxh`)

- Slice: `cTrnBakedTexArrayIndex`, a **per-node** constant in `cbTerrainNode` (b1, space3,
  `constants_terrain.fxh:48`), uploaded per chunk draw by `DrawTerrainNode` `0x141de4da0`.
- UV: the mesh vertex texcoord, `UNPACK_TEXCOORD_U(PositionOS.w)` / `UNPACK_TEXCOORD_V(...)`
  (`terrain.fxh:582-583`, `functions_terrain_internal.fxh:9-10`), i.e. a 0..1 UV across the node
  the slice was baked for.
- Albedo `terrain.fxh:1060/1078`, normal `:1093`, spec `:1246`: one `SampleBias` each
  (`SAMPLETEXTURE2DARRAY_UPSCALED`, `defines.fxh:215`).
- Height bump `:1172-1187`: **four** baked-height samples at ±`texCoordDXY`, then
  `normalize(float3(hu1-hu0, hv1-hv0, 1/normalIntensity))` with
  `normalIntensity = 0.5 * NORMAL_MAP_INTENSITY * texSizeFactor * chunkSizeFactor`,
  `texSizeFactor = TERRAIN_BAKED_TEX_SIZE / 256` (`:916`).

So per pixel the engine does about 7 array samples where the viewer does the whole splat five times.

## 4. Viewer design

1. **Bake pass** (new pipeline, MRT ×4, no depth, alpha blend as `sbTerrainSplatBaking`): for each
   bake slice, draw the slice's terrain area as an orthographic quad into the four array slices.
   The pixel shader is the viewer's **existing** per-pixel splat moved out of `PSMain`
   (it is already the shipped `SampleTextures` / `GetMaterialCoverage` / `BlendSplat` port), so no
   new material maths is written. Writes albedo, height, gloss, normal.
2. **When:** once per slice when its **node** is selected and has no slice yet (§8: one slice per
   chunk node at its LOD level, popped from the pool, returned on eviction), not per frame.
3. **Surface:** `PSMain` samples the four arrays with the chunk's slice index and chunk-local UV, and
   the bump uses the four baked-height samples of `terrain.fxh:1180-1185` in place of
   `CompositeHeightAt` ×4. This also closes the logged `RenderOmission` "no baked height array".
4. **Formats:** superseded by §6 — uncompressed at N = 1068 is ≈ 5 GiB, so the arrays use the
   engine's BC1 / BC4 (`csCompressBC1` / `csCompressBC4`, shipped). An uncompressed first stage must
   use a smaller N and print it as a `RenderOmission`. The mip chain is the shipped point copy
   (`psGenerateMip`), not a filtered downsample.
5. **Sizes:** edge = `TERRAIN_BAKED_TEX_SIZE` (512, already read). Slice span and array depth come
   from §5 — nothing typed.

## 5. Resolved: the arrays are a runtime-sized slice cache

`cBakedDiffTexArray` etc. are **Texture2DArray**, created by `CreateBakedTerrainTexArrays`
(`0x141eba720`), not by the RTT groups. Layout:

| array | edge | format | mips |
|---|---|---|---|
| Diffuse | 512² | 0x21 | 3 |
| Height | 256² | 0x27 | 2 |
| Spec | 256² | 0x21 | 2 |
| Normal | 512² | 0x21 | 3 |

(Format branch: `0x141eba807 JZ` → `0x141eba84f MOV [RSP+0x38],0x21` for i = 0 and 3;
`0x141eba82c MOV [RSP+0x38],0x27` for i = 1; `0x141eba822 MOV [RSP+0x38],0x21` for i = 2. Both
format ids index the same 0.5 B/texel ratio, so the slice total is unaffected.)

The slice count is a runtime memory-budget quotient:

```
N = (u32)( (float)settings[+0x164] * settings[+0xb0] ) / Σ_i cost_i
    cost_i = FUN_141ebc8b0(desc_i)
```

With the shipped constructor defaults (`CEngineSettingsCtor 0x141c34cd0`: `settings+0x164 =
0x13600000` = 325,058,560; `settings+0xb0 = 1.4f`) and the four per-slice costs (Diffuse 172,032 B,
Height 40,960, Spec 40,960, Normal 172,032; Σ = **425,984 B**):

```
trunc(325,058,560 * 1.4) = 455,081,984
455,081,984 / 425,984    = 1068 slices
```

So the shipped default is **N = 1068** per array, shared by all four, for a compressed footprint of
**≈ 434 MiB** (Diffuse 175.2, Height 41.7, Spec 41.7, Normal 175.2). The arrays are created once per
renderer and recreated on device/quality change; the pool is filled `0 … N-1` at creation
(`0x141eba9a0 … 0x141eba9cf`).
`TerrainBakeNodeChunk` (`0x141de5840`, `0x141de5c47 MOV [R14+0x2c],ECX`) pops a slice. The index is
returned by the page destructor `FUN_141ddfdd0` (`0x141ddfdd0`: `iVar2 = page+0x2c`; if
`0 <= iVar2 < *(u16*)(scene+0x50 + 0xb2)` it is pushed back into `scene+0x70..+0x78`, then
`page+0x2c = -1`); `EvictTerrainBakeNode` (`0x141eb9dc0`) is what drives that destructor when the pool
is empty. This is a **global streamed cache**, shared across islands; the 775/2637/2933 page counts
bound the working set, not N.

The five bake targets remain single-slice 512² Texture2D (formats 6/0xb/0xc/6; Compress 128² fmt
0x1c, flag 0x200), so the engine renders a slice then copies/compresses it into the array
(`CopyTerrainBakeSliceIntoArray 0x141de7b60` validates `slice < *(u16*)(array+0xb2)` and uses
`mips*slice+mip`). The viewer should do the same and size N from its own texture budget.

Residual gaps: the name-keyed link `cBakedDiffTexArray` ↔ `singleton+0x50` still needs one live
pointer comparison (debug name `L"BakedTerrainTexArray"` + `Diffuse/Height/Spec/Normal`); the D3D12
`RESOURCE_DESC` field offset is INFERRED; `.text1` was not scanned for budget writers.

## 6. Memory (viewer)

At the shipped N = 1068 with the engine's compressed formats the four arrays are ≈ **434 MiB**. A
viewer that keeps RGBA8/R16 uncompressed needs ≈ 4.7 MiB per slice-set × 1068 ≈ **5.0 GiB**, which is
not viable. It must either use the engine's BC1/BC4 formats or derive a smaller N from its own budget;
in both cases the cache is streamed and evicted, not per island. The 144/775 page counts bound the
working set only.

## 7. Acceptance

- `gputime` terrain draws on `benchmark_island` well under the current 66 ms, measured, not assumed.
- Frame-compare against the current per-pixel path on the size-class islands (64…768 WS), since the
  bake must reproduce the same splat.
- All-island render gate (AGENTS.md) before anything is called fixed.

## 8. Measured: one baked slice = one mesh chunk node (2026-11-07, `--probe` uvspan)

The surface samples the arrays at the `.tmc` vertex UV (`terrain.fxh:582-583`). Decoding that UV per
chunk (`Probe.cs`, `uvspan` lines) gives U and V each spanning exactly 0..1 over **one chunk node**,
at every level:

| level | WS per UV (benchmark_island) | baked density (512² diffuse) |
|---|---|---|
| L0 | 1 | 512 texel/WS |
| L1 | 2 | 256 |
| L2 | 4 | 128 (moderate_s_01's finest shipped level) |
| L3 | 8 | 64 |
| L4 | 16 | 32 |
| L5 … L7 | 32 … 128 (edge chunks are clipped, so one axis can be shorter) | 16 … 4 |

So the bake is a **quadtree texture cache**: each drawn node, at whatever LOD level the camera
selected, owns one 512²/256² slice from the N = 1068 pool (§1.3 of `ENGINE-TERRAIN-BAKE-ARRAYS.md`),
recycled when the node is evicted. Near the camera that is 512 texel/WS; the pool size bounds how many
nodes are baked at once.

Consequence for the viewer: the port needs per-node LOD selection (the shipped `LODDistances` the
viewer already reads), drawing the `.tmc` chunk of the selected level with its UV, and a bake-on-demand
pool. A single fixed slice size per 32 WS tile would be 16 texel/WS everywhere — a visible loss near
the camera, so it is not an acceptable shortcut.

Fixed on the way: `NuggetVertexCodec` decoded V as 0..255 — `UNPACK_TEXCOORD_V` takes
`GetColor(..).a`, i.e. bytes already divided by 255. Nothing consumed V before this probe.

Array sizes: `ENGINE-TERRAIN-BAKE-ARRAYS.md` §1.3, §1.4 and §5 here agree on Diffuse/Normal 512²,
Height/Spec 256²; only its §1.2 descriptor row (line 62) says Diffuse/Spec 512², Height/Normal 256²
and is treated as stale. The size branch per array is not cited at instruction level (the format
branch is), so the sizes are consistent statements, not one proving instruction.

## 9. Resolved: terrain node level selection

The chunk's mesh level 0..9 is chosen by the quadtree builder, **not** the 5-entry ladder. Full
instruction-level proof is in `ENGINE-TERRAIN-SCENE-GRAPH.md` §2.1; the operative parts:

`CreateTerrainQuadNode 0x141de21d0` (from `RefreshTerrainQuadTree 0x141de1e90`, which
`RebuildTerrainMeshes` runs before `SelectVisibleTerrainChunks`) computes

```
P = (geometric error / (2 tan(fov/2) d)) / K         0x141de2c80..0x141de2cab
K = pow(2, settings+0x16c) * (512 / effectiveHeight)  GetTerrainLodPixelScale 0x141de3b60
R15B = (P <= 1.0)                                     0x141de2cb7 COMISS 1.0,P / 0x141de2cba SETNC
```

and applies these gates in order (`node+0x2c>>22 & 0xf` is the level):

```
0x141de2fdd  accept  ; bake-eligible and own mesh ready
0x141de2fef  accept  ; level == floor (island+0xd8)
0x141de2ff4  accept  ; P <= 1.0
0x141de2ff9  split   ; all four child meshes ready
0x141de3001  split   ; not bake-eligible
0x141de3009  cull    ; not main-camera visible
```

- `level(child) = level(parent) − 1` (set in the child lookup at `0x141de2e9f DEC R8D`);
- floor `island+0xd8` (`0x141de224d` → `0x141de226a MOV [RBP-0x78],ECX`), ceiling `island+0xdc`,
  forced floor 0 when `RENDERENGINE_FORCE_LOD_THIS_FRAME` and `island+0xe4 != 0`;
- the traversal is **iterative** (LIFO stack at `tree+0x30`, popped at `0x141de25c0`), so there is no
  recursive call to reproduce — a work stack of chunk records is enough.

The 5-entry ladder (`SelectTerrainLodByDistance 0x141e50380`) is the **per-cell instance** level
0..4 (5 = cull), clamped to the levels that exist in the group; `GetTerrainLodRadius 0x141eba140` is
the fade/cull radius. Neither selects the chunk mesh level.

Consequence for the port: stage 1 is unblocked. The viewer needs a camera, FOV, near, viewport w/h,
`settings+0xb0`/`+0x16c` and the island's `MinMeshLevel`/`MaxMeshLevel`; it bakes the chunk at the
split level, not a table lookup. The 512 is the engine literal `0x14550ded0` (f32 `512.0`).



## 10. Live correction (2026-11-07, `tools/annore/live_state.py`, `docs/anno1800/audit/LIVE-READ-2026-11-07.md`)

N = 1068 is only the value for the **constructor defaults**. A running game (RTX 4090, 3840x2160,
UltraHigh-equivalent Custom preset) holds **N = 763** in all four arrays:

- `settings+0x164` = 209,715,200 (200 MiB) live, not the 310 MiB constructor store. No literal
  `0x0C800000` store exists in the image (`searchbytes` over the whole image: 0 hits), it is in neither
  `enginesettings/default.xml` nor `extended.xml`, and the `.text` sweep found no other writer, so it
  is computed at run time (writer NOT FOUND; `.text1` unscanned).
- `settings+0xb0` = 1.55 live = the tier's shipped `TerrainCacheSizeFactor`
  (`enginesettings/default.xml`: 1.05 / 1.15 / 1.25 / 1.40 / 1.55 Low..UltraHigh; the constructor's
  1.4 is the VeryHigh value).
- trunc(209,715,200 x 1.55) / 425,984 = 763.08 -> **763**, matching the live array depth: the formula
  is confirmed, its inputs are run-time values.

For the viewer: take the factor from the quality tier it runs (already read) and the budget from the
live measurement (200 MiB, cited as measured), printed as a RenderOmission until its writer is found.

## 11. The full P formula (2026-11-07, `CreateTerrainQuadNode` from the terrain corpus dump)

Decompiled lines (terrain_block.c, function 0x141de21d0) 270-292 and 542-560:

```
S      = tree[1] << level                                   ; node edge, line 270
box    = [x-1, x+S+1] x [hMin-1, hMax+1] x [z-1, z+S+1]      ; x,z from chunk index & 0x7ff / >>11,
                                                            ; island-mirrored; hMin/hMax = (short)
                                                            ; chunk+0x28 / +0x2a, lines 271-292
d      = |camera(island space) - box|, 0 inside             ; lines 522-556, floored at 0.001
w      = 0.5 + 0.5 * (1 - (1 - |cam+0x3c|)^4)               ; lines 542-543
P      = ((1 - w) * (hMax - hMin + 2) + w * S) / (d * 2 tan(fov/2)) / K     ; line 558
K      = 2^settings+0x16c * 512 / hEff                     ; GetTerrainLodPixelScale 0x141de3b60
```

`cam+0x3c` was documented as the near plane; live it read -0.707, -0.144, -0.085 as the view
changed, so it is the view pitch term (INFERRED from the live values: looking straight down,
|cam+0x3c| -> 1, w -> 1 and the numerator is the node edge S; looking level, w -> 0.5 and the
height range enters).

Viewer inputs: S = the level's NodeSizeWS (rd3d Terrain/Levels); hMin/hMax per node from the
island's shipped heights (the engine's chunk shorts are not read yet - RenderOmission); camera
position, FOV, view direction; K from the tier's LOD bias and the viewport height.
