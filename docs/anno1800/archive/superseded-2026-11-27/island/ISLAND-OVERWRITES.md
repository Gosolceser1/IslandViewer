# Files that overwrite island values

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Investigation only. Every site below takes a value that came from the island's own documents and
replaces it with something else. Each entry says what is replaced, what replaces it, where that comes
from, and whether the engine does the same thing.

## 1. Terrain vertices

| # | site | overwritten | replaced by | source of the replacement | engine counterpart | verdict |
|---|---|---|---|---|---|---|
| 1 | `Viewer/Terrain.cs:840` | the packed `TintUV` decoded from the `.tmc` vertex (`UNPACK_TEXCOORD_V`) | `(x, z) / atlasWorld` — the world position divided by the tint atlas span | the vertex's own XZ | `terrain.fxh` samples the tint with the packed UV **plus the node offset**; the viewer's atlas is world-linear, so the same coordinate is obtained from the world position | **equivalent** — the engine's node offset + node-local UV and the viewer's world-normalised UV resolve to the same point; the viewer's is computed from the exact position instead of the quantised 16-bit UV |
| 2 | `Viewer/Terrain.cs:844` | nothing (adds a flag) | `skirts[i] = duplicate XZ with a lower Y` | viewer heuristic | the engine marks runtime skirt vertices by negating `normal.Y`; no shipped vertex carries that sign | **viewer-only**; needed because the marker is absent from the shipped data |
| 3 | `Viewer/Terrain.cs:1627` | the `.tmc` vertex normal | the normal from the `.ctt` page field (`csComputeNormalMap`) | the island's height pages | the engine does **not** rewrite the vertex; it samples a BC5 node normal page in the pixel shader | **stage only** — same source (the height pages), applied per vertex instead of per pixel. The per-vertex application at page resolution (32 texel/WS) against a 128 texel/WS bake is what produces the block pattern on cliffs |
| 4 | `Viewer/Terrain.cs:1632` | same | the normal from `Terrain/CoarseHeightMap` where no page covers the point | the island's coarse height field | engine falls back the same way | faithful, coarser |
| 5 | `Viewer/Terrain.cs:1637` | same | the `.tmc` normal, where neither height source has a sample | the island's own mesh | — | faithful |
| 6 | `Core/Data/NuggetVertexCodec.cs:89` | the sign of the decoded normal's Y | `abs(y)` | viewer | the engine keeps the sign to mark skirts | **deviation**; no shipped vertex has a negative Y, so it changes nothing on shipped data |

## 2. Prop placement

| # | site | overwritten | replaced by | source | engine counterpart | verdict |
|---|---|---|---|---|---|---|
| 7 | `Viewer/PropModels.cs:643` (`AdaptInstancesToTerrainHeight`) | `instance.Position.Y` | the terrain height sampled at the instance origin, minus the mesh's lowest local vertex | the island's coarse height field (bilinear) | `AdjustToTerrainHeight` (`functions_terrain.fxh:295-303`) snaps **per vertex**, not per instance | **deviation**, reported as `RenderOmission` |
| 8 | `Viewer/PropModels.cs` (`PropScene.Load`, placement walk) | — | placement position = container `<Position>` + part local position | the `.cfg` / `.prp` transforms | same composition | faithful |

## 3. Terrain surface (computed, not read)

These do not overwrite a document value — the engine has no shipped texture for them either — but they
are the viewer's own reproduction of a GPU stage, so they are listed for completeness.

| # | site | what is produced | engine counterpart | status |
|---|---|---|---|---|
| 9 | `Viewer/Dx12Viewer.cs` (`PSMain`, the per-pixel material path) | the terrain albedo: `MaterialIDs2`/`MaterialAlphas2` coverage per material id, the shipped material diffuse array sampled triplanar at each material's `Repetition`, `BlendSplat` alpha, the set's two splat loops (GritEnabled 0 then 1), then the grit layer | `psBakeSplat` (`terrain_baking.fx`) rendering `RTT_TERRAIN_BAKE` per node | shader port of the shipped splat order; **no CPU whole-island albedo atlas** |
| 10 | `Viewer/Terrain.cs:1627` + `Viewer/Dx12Viewer.cs` (`SampleMaterialTextures`) | the shading normal: per-vertex gradient of the `.ctt` height pages (`csComputeNormalMap`) in the vertex colour, then the material `NormalFileName` triplanar normals and the set's cliff normal sampled per pixel | `csComputeNormalMap` into a BC5 **node** page, sampled in the pixel shader and composed through the mesh TBN | **stage split**: the height-derived normal is per vertex, the material/cliff normals are per pixel; there is no BC5 node page and no height bump — both are printed as `RenderOmission` |
| 11 | `Viewer/TintAtlas.cs` | one whole-island tint atlas at the finest shipped level whose edge fits the D3D12 16384 max 2D texture edge (level-0 edge `32 × world WS`: 2048 at 64 WS … 12288 at 384 WS; a 768 WS island uses level 1, 12288×12288), every page drawn at its own world rectangle | the engine streams the tint pages per node and binds the node's page (`cbTerrainNode.TintPage`) | resampled to one texture; the level is chosen only to fit the device limit and the choice is printed |
| 12 | `Viewer/Water.cs` | the sea-level quad and its extent | the engine's ocean is unbounded | viewer geometry; colours and `ViewDepth` are the document's |

## 4. Values that are *not* overwritten

The island's grid, node size, page size, cluster size, unit scale, min mesh level, tint page size,
height border, LOD table, material map, material set, prop grid, placements, water colours, camera
and quality settings are read and used as-is. `Program.CrossCheckReader` prints every run that the
engine-side reader and the terrain builder agree on all eight `rd3d` header values.

## 5. The one place a *file* is chosen rather than read

`Sequence/IslandCatalog.cs` derives the container path as the sibling `.a7m` of each `.a7minfo`
(`MapSource/SourceMap` names the `.a7me`, which is not the container). That is a naming rule, not a
value: the chosen path is then verified to exist in the index, and a missing sibling is counted and
reported.
