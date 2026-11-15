# The inland-water cluster flow map (Anno 1800), built on the CPU

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-12 (doc)
Supersedes: -        Superseded by: -

Date: 2026-11-12. Scope: `cInlandWaterClusterFlowTex`, the map `psRiver` reads for a river's flow
direction, its height over the ground and its flow speed. The builder is
`src/IslandEditor.Viewer/Water/RiverFlowMap.cs`; the tests are
`tests/IslandEditor.Tests/RiverFlowMapTests.cs`. Wiring it into the water pass is a separate change
(`Shaders/Water.hlsl`, `Passes/WaterPass.cs`), so nothing here describes a shader edit.

Sources, in the order they were used:

1. `reference/shaders/1800/data/shaders/fx/water_cluster_flow.fx` — the builder, shipped. Every rule
   below has its line.
2. `reference/shaders/1800/data/shaders/include/defines.fxh` — the blend states the effect names.
3. `reference/shaders/1800/data/shaders/fx/water_inland_water.fx` — the consumer (`psRiver`).
4. `docs/audit/CAPTURE-CROSSREF-1800.md` §3 — the values frame 100367 bound (event 9547).
5. `work/AUDIT-INLAND-WATER.md` §3–§4 (`anno-editor-trunk`) — the measurements: the recovered tangent
   rule, the cluster rule, `MAX_RIVER_FLOW_SPEED` from the exe, and the dumped map.
6. `src/island/river_flow.rs` in `anno-editor-trunk` — an independent port of the same shader whose
   five pinned texels this repo now reproduces to the byte (§8).

## 1. What the texture is

| fact | value | source |
|---|---|---|
| size on colony01_c_01, frame 100367 | **251 × 477** texels | capture §3 (`cClusterFlowTextureSize`) |
| world rectangle | anchored at **(1715, 1865)** session = (115, 265) island | capture §3 (`cClusterFlowOriginWS`) |
| texels per world unit | **1** (`cClusterFlowRecSizeWS` = 1/251, 1/477) | capture §3 |
| format | `R8G8B8A8` | `water_cluster_flow.fx:345` |
| cleared to | 0 | `technique ClusterFlow` has no read of the previous content |
| read by | `psRiver` only | `GetFlowDirections` has one call site, `water_inland_water.fx:663` |

## 2. The layout the consumer assumes

`psRiver` computes `uv = (positionWS.xz - cClusterFlowOriginWS) * cClusterFlowRecSizeWS - halfTexel`
and then fetches the 2×2 texels at `floor(uv * textureSize)` with `frac` weights
(`water_inland_water.fx:77-111`). That is exactly:

- texel `(x, z)` covers `[origin + (x, z), origin + (x + 1, z + 1))` in world units,
- its centre is `origin + (x + 0.5, z + 0.5)`,
- row `z` of the texture is world Z increasing (`vsClusterFlow` flips Y at `:136`, so world Z maps to
  the row index without a further flip).

Channels (`water_cluster_flow.fx:45-61`, `:176`): `R,G = flowDir * 0.5 + 0.5`,
`B = LinearStep(0, MAX_WATER_HEIGHT, h)`, `A = flowSpeed / MAX_RIVER_FLOW_SPEED` (`:174`). `psRiver`
reads `.xy` as the direction and `.a` as the speed (`:663-697`); no code path in
`water_inland_water.fx` reads `.b` (scan: `flowSample.[zw]`, `.Sample00.z`, `GetFlowDirection(`, and
the only `GetFlowDirections` call).

## 3. The pipeline, as implemented

Per **vertex** (`vsClusterFlow`, `:127-144`) — the map walks the same strips `RiverMesh.Build` draws:
two vertices per knot at `p ± (w/2)·perp`, `y = p.y`, `perp` the left-hand perpendicular of the
normalised bisector of the unit XZ directions, one segment at the ends, no mitre (inland-water audit
§2, 376 captured vertices, ≤ 0.39 mm). On top of that:

| shader line | rule |
|---|---|
| `:140` | `FlowDir = Tangent.xz` — the tangent is the normalised bisector of the unit **3D** segment directions, stored round-to-nearest in 8 bits (audit §4: 376 of 376 exact with rounding, 46 with truncation) |
| `:141` | `FlowSpeed = min(point.u0, MAX_RIVER_FLOW_SPEED)` (componentwise) |
| `:142` | `ShoreIndex = (Flags & IVF_IS_RIGHT_SHORE) ? 1 : 0` |
| `:143` | `IsStartEnd = (Flags & (IVF_IS_START | IVF_IS_END)) ? 1 : 0` |
| `:131-136` | position → texel space; `Origin = floor(min)` so the offset is exact |

Per **texel** (`psClusterFlow`, `:148-180`), at pixel centres `(x + 0.5, z + 0.5)`:

| shader line | rule |
|---|---|
| `:150-153` | `h = PositionWS.y - terrainHeight(PositionWS - (0.125, 0, 0.125))` |
| `:84-93`, `:161` | `speed = dot(u0, shoreMask)` with `mask.x = saturate(2s-1)`, `mask.y = 1-2|s-0.5|`, `mask.z = saturate(1-2s)` |
| `:163-171` | `h <= 0`: direction and speed become 0; else `normalize(FlowDir.xz)` |
| `:174`, `:56-60`, `:176` | `speed /= 8`, direction packed `*0.5+0.5`, height packed `saturate(h/8)` |
| `:179` | the second target carries `1 - IsStartEnd` |

Blend (`STANDARD_SEPARATE_ALPHA_BLEND_STATES`, `defines.fxh:299-304`): colour is
`src·f + dst·(1-f)` with `f = SRC1_ALPHA = 1 - IsStartEnd`; the alpha channel keeps its own pair,
`SrcBlendAlpha = INV_DST_ALPHA`, `DstBlendAlpha = ONE`, i.e. `a = srcA + dstA·(1 - srcA)`.
The target is UNORM8, so the result rounds to nearest.

Then **one** `csDilateFlow` (`:290-327`): a texel whose alpha is 0 takes the unweighted mean of the
3×3 neighbours whose alpha is not 0, and stays 0 if none is; a texel with alpha > 0 is untouched. An
out-of-range neighbour reads 0 (`TEXELFETCH2D` is `Texture.Load`, `defines.fxh:160`).

## 4. Constants and where each comes from

| constant | value | source |
|---|---|---|
| `MAX_RIVER_FLOW_SPEED` | 8.0 | exe: `FUN_141e76f30` passes the float at **`0x145207e0c`** when it compiles this effect (audit §4); used at `:141`, `:174` |
| `MAX_WATER_HEIGHT` | 8.0 | `water_cluster_flow.fx:10` |
| terrain sample offset | (0.125, 0, 0.125) | `:150` |
| texels per world unit | 1 | capture §3 |
| clear value | 0 | `technique ClusterFlow` (`:343-356`) |
| dilate kernel | 3×3, one pass | `:290-327` |

Nothing else in the builder is a typed-in number: the widths, flow triples, render order, knot
positions and terrain heights all come from the shipped island data and its `CoarseHeightMap`.

## 5. The cluster bounds rule

Rivers whose squares of side `w` around each path point overlap belong to one cluster, and the cluster
spans `floor(min) .. ceil(max)` over its members (audit §4: on `colony01_c_01` the 41 touching rivers
give exactly the captured 251 × 477 at (115, 265) island / (1715, 1865) session). The square is
axis-aligned around the point and not the ribbon's perpendicular extent, which is why the captured
bounds are 3–8 m wider than the vertex extent.

This repo builds **one** map over the union of every river's bounds, because the viewer draws one
island and the consumer only needs `uv = (worldXZ - origin) / size`. On `colony01_c_01` that union is
605 × 477 at (115, 265): the height and the origin are the captured ones, the width is wider because
the island has rivers outside the captured cluster. Drawing order is `RenderOrder` ascending, ties by
spline index; a river with no `RenderOrder` draws first and is reported as `NOT FOUND`.

## 6. Measured, INFERRED, unproven

**Measured.** The layout and the 1-texel-per-unit scale (capture §3). The origin and height of
`colony01_c_01`'s cluster (same). The tangent rule and its 8-bit round-to-nearest store (audit §4, 376
of 376). The cluster bounds rule (same, 251 × 477 exact). `MAX_RIVER_FLOW_SPEED` = 8.0 (exe). No
`csExpandFlow` in the shipped map (the direction channels match the raw raster on 73 % of water texels
and the expanded one on 7 %, audit §4). And, in this repo, the whole build: **the five texels of
`colony01_c_01`'s dumped map that the trunk port pinned all match to the byte**, including
`(219, 264)`, which two rivers overlap — see §8.

**Read from the shipped code, not cross-checked byte for byte.**

- The 1/256 subpixel snap before coverage. It is D3D's fixed-point rasteriser precision (8 fractional
  bits), not a shipped file value; it is a device rule, and the capture match in §8 is consistent with
  it but does not isolate it.
- The fill rule: a pixel centre exactly on a triangle edge is drawn by both triangles. No pixel centre
  of any triangle in the synthetic tests or on `colony01_c_01` hits a shared edge, so this is untested
  rather than wrong.
- The map's membership: rivers with their own `WaterColor` and at least two knots with a width — i.e.
  exactly the strips `RiverMesh.Build` draws. The exe's own cluster membership (which does not depend
  on colour) is not captured, so this alignment is INFERRED; it is printed.
- `h`'s terrain source: the island's `Terrain/CoarseHeightMap`, the viewer's standing substitution for
  the session height texture (capture §4). `colony01_c_01`'s `B` matches the dump exactly on all five
  pinned texels, which is better than the trunk's ±4 on 77 % — one island, so it is not a general claim.

**Unproven.**

- The per-cluster split: `CInlandWaterCluster` is not in the decompiled set, so how many textures the
  game allocates per island, and where one cluster ends, is not established. A union map is the same
  1 m raster with empty margin; only memory differs.
- River points with no `u0` (flow speed): their three speeds are 0, and the count is reported as
  `NOT FOUND`. The engine's value is not recovered. (17 of 8,219 shipped river points according to the
  trunk's reader; none on `colony01_c_01`.)
- A river with no `RenderOrder` draws first here; the engine's default is not recovered.
- Lakes: no capture in this install shows one, and only `psRiver` reads this map, so a lake
  contributes no flow texels and the omission is printed.

## 7. Two findings that changed the code

**The shore index is the captured buffer's, and it is not the one the shader comment names.**
`vsClusterFlow:142` puts `ShoreIndex = 1` on the vertex flagged `IVF_IS_RIGHT_SHORE`. In the captured
buffer that is the vertex at `p + perp·w/2` (frame 100367's vertex 1 carries the flag), and `:88-90`'s
mask is then 1 in **x** at shore index 1 — so `flowSpeeds.x`, which the shader comment calls "speed at
left shore" (`:105`), is what the *flagged* side uses. The shipped comment and the shipped code
disagree; the code and the capture agree, so the builder follows them. Building the pair the other way
round leaves the direction and height bytes identical (they are constant across a straight ribbon) and
moves every speed byte: on `colony01_c_01` texels `(88, 90)` and `(219, 264)` read 75 and 210 where the
dump has 88 and 159. That is the measurement which fixed the orientation.

**The alpha channel does not carry the dual-source factor.** `:179`'s `1 - IsStartEnd` is only the
colour blend factor (`SRC1_ALPHA`); the alpha channel uses `INV_DST_ALPHA`/`ONE`
(`defines.fxh:303-304`) and therefore accumulates `a = src + dst(1 - src)`. This reproduces the dump at
`(219, 264)`, a texel two rivers overlap, where a factor-weighted alpha would have to be smaller than
either single river's. A ribbon's first and last rows still store their full flow speed; only their
direction and height fade to the previously written value, which is 0.

## 8. The build against frame 100367

`colony01_c_01` (640 × 480 island, placed at (1600, 1600) in the session), built with the island's own
`CoarseHeightMap` as the ground:

| | captured | this build |
|---|---|---|
| origin | (115, 265) island | **(115, 265)** |
| height | 477 | **477** |
| width | 251 (the cluster) | 605 (the island's union) |
| texel (44, 72) | `1, 111, 0, 76` | `1, 111, 0, 76` |
| texel (88, 90) | `0, 123, 26, 88` | `0, 123, 26, 88` |
| texel (229, 230) | `38, 37, 20, 94` | `38, 37, 20, 94` |
| texel (219, 264) | `10, 176, 16, 159` | `10, 176, 16, 159` |
| texel (175, 334) | `127, 0, 37, 123` | `127, 0, 37, 123` |
| texels without a proven ground height | — | 0 |

The right column is `Colony01C01FlowMapMatchesTheCapturedTexels`. The captured values are the ones the
trunk's port measured from the dump (its `river_flow::tests::colony01_c_01_flow_matches_the_games_map`),
which is an independent implementation, so the agreement is not this code checking itself.

Whole population, same rule: `EveryShippedIslandsRiversFitInsideTheirFlowMapBounds` reads all 301
shipped `.a7m` bundles — **111 have river strips**, 16,276 ribbon vertices, 2,060,735 texels allocated —
and every one of those vertices lies inside the bounds its own map is allocated for. The other 190
islands carry no `River` spline (they are the ocean/session-only and lake-less variants).

## 9. The API

```csharp
// ground: the island's terrain height at a world XZ; false when it is not proven (the texel then stays 0
// and is counted). In the viewer this is PropTerrainHeightField.TrySample.
RiverFlowMap map = RiverFlowMap.Build(islandWater.Splines, ground);
map.Origin;        // Vector2, world XZ of texel (0,0)'s corner  -> cClusterFlowOriginWS
map.Width;         // texels                                -> cClusterFlowTextureSize.xy
map.Height;
map.Texels;        // RGBA8, ((z * Width + x) * 4); row 0 = world Z = Origin.Y
map.Uv(x, z);      // (worldXZ - origin) / size, as psRiver computes it
map.TryTexel(...); // the texel holding a world XZ
```

`Build` prints one `water    river flow map: …` line, and reports via `RO-WATER` / `NF-WATER-RIVER`:
no expand pass, the union-instead-of-cluster choice, no whole-map dump comparison, texels without a
proven ground height, river points without `u0`, rivers without `RenderOrder`, colourless rivers, and
lakes/coastlines.

## 10. What is left

1. A whole-map comparison against the dumped 251 × 477 texture (13k texels) rather than the five pinned
   ones. It needs the dump, which is not in this repo.
2. The per-cluster split, if the renderer ever needs the game's own texture count.
3. `EncodeHeightTexBlock`: the game samples a BC5 session height texture, this repo samples the island
   `CoarseHeightMap`. The five pinned texels agree, but channel B is the term most likely to differ
   elsewhere.
4. The engine's default for a river point without `u0`, and for a river without `RenderOrder`.
5. The lake rule, which needs a capture that shows a lake.
