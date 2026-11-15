# Anno 1800: `.cfg` DECAL nodes (trace, 2026-11-08)

Game: **Anno 1800**. Sources: every shipped `.cfg` in `maindata`, shipped `decal_pbr.fx` and `decal_terrain.fx`,
and the exe. Population numbers come from a scan of all 7,927 shipped `.cfg`.

## Population (measured, all shipped `.cfg`)

7,927 `.cfg`; 2,570 contain `<Decals>`; 3,573 `DECAL` nodes.

| `<Type>` | nodes | `ShaderID` of its material | `OnStreets=1` |
|---|---:|---|---:|
| `Terrain` | 3,497 | 1 (all) | 2,387 |
| `Terrain-Baked` | 67 | 2 (all) | 22 |
| `Vehicle` | 7 | 1 | 7 |
| `Projected` | 2 | 1 | 2 |

So on `DECAL` nodes, `ShaderID 2` occurs exactly with `Terrain-Baked` (67/67). The viewer-side table mapping `2 → Glass`
(`HARDCODE-CORE.md:71`) is not a game fact for decals. Other config types were not counted.

## `Terrain` decals: `decal_pbr.fx`

- Vertex input (`:83-92`): position, normal, tangent, uv, age, UV coverage, aspect; matches the material's
  `P3f_N3f_G3f_T2f_T1f_T1f_T1f`.
- Instance data (`:131-144`): row 0 = colour, alpha, clamp flag, height-map fade; rows 1-3 = world matrix.
- Placement (`:150`, `:182`): **per vertex**, `positionWS.y = SampleTerrainHeightMap(positionWS)`.
- Frame (`:166-178`): normal from three height samples 0.5 apart; only the tangent frame is rotated by the matrix.
- Sampling (`:402`): `saturate(uv)` when the clamp flag is set.
- Shading (`:428`): the shared `psPbrDefault`.
- State (`:532-537`): `CullMode CCW`, depth test on, **no depth write**, `PREMULT_ALPHA_BLEND_STATES`.

## `Terrain-Baked`: drawn into the terrain bake, not as a surface

`TERRAIN-BAKE.md:37` lists `TerrainBakeDecal` (`vsBakeDecal`/`psBakeDecal`) in `RTT_TERRAIN_BAKE`. `cDiffuseOpacity` 0 with
a normal map (for example `ice_cracks_04.cfg`) is documented in `decal_terrain.fx:71` as baking only the normal into the terrain.
`decal_terrain.fx:181` states its own vertex shader is used only for visualization in the tool.

## Engine passes (`ENGINE-PASS-INVENTORY.md`)

`Decals (Z Pre-Pass)` `0x141c39340` → `0x141ccdf00`; `Decals before Streets` `0x141c39590` → `0x141ccdd80`; `Decals after Streets`
`0x141c395b0` → `0x141ccde40`. `0x141ccdf00` calls `FUN_141cf1f60(DAT_1462bc6e0, 8, flags, pass)` and, when bit 15 of
`*(DAT_1462d7748+0x310)` is clear, again with `0x10`. **Inferred:** those arguments select decal subsets.

## Decal mesh: `FUN_141e6a490` (`DecalMeshVB`, instruction-read)

Caller `FUN_141e6bd10` passes `[RDX]` and `[RDX+8]` as the X and Z size (`0x141e6c391..0x141e6c39d`). That a decal's
`Extents.x` / `Extents.z` is that vector is **inferred**: the reader `FUN_141c9f530` stores them at `+0xa0` / `+0xa8`, the same x/z spacing.

| step | rule | evidence |
|---|---|---|
| reject | size x or z <= 0 returns null | decompile |
| columns, rows | `ceil(size * 2.0 + size * 2.0)`, i.e. `ceil(4 * size)`; float at `0x14550da48` is 2.0 | `0x141e6a501..0x141e6a52d`, `const` |
| limit | either count > 255 returns null | `0x141e6a53b..0x141e6a54e` |
| cache | keyed `rows << 8 | columns` in the map at `this+0x180` | decompile |
| vertices | `(columns+1)*(rows+1)`, stride 0x38 | decompile |
| position | `(u - 0.5, 0, v - 0.5)`, `u = x/columns`, `v = y/rows` | stores at `lVar17` |
| uv | `(u, 1 - v)` | `+0x24`, `+0x28` |
| last two floats | `1 / (columns * rows * 4)`, `size.x / size.z` | `+0x30` |
| indices | 16-bit; 6 per cell for `TerrainDecal` (`iStack_a0 = cells*6`); the buffer also reserves 4 per cell (`cells*10`) | decompile |

`Extents` is a **half** size: the shipped config `Radius` equals `|Extent|`, and a decal mesh measured 3.576 across for an
`Extent` of 1.788 (inferred from shipped data, one measured mesh; no instruction yet shows the doubling). The world matrix therefore
scales the unit grid by `2 * Extents`, which is about 2 cells per world unit (0.5 world units per cell), and the shipped vertex shader then snaps each
vertex to the terrain. `Extents 8 x 8` gives a 32 x 32 grid over 16 x 16 world units.

`FUN_141cd7bd0` holds the string `(on-the-fly-generated decal mesh)`; `FUN_141cceaa0` creates a separate `DecalVB` with the same format.

## Not established

1. The exact winding of the 6 indices per cell, and what the extra 4 per cell are for.
2. The semantics of arguments `8` / `0x10` of `FUN_141cf1f60`.
3. How `Extents.y` is used, and the instance colour, fade and clamp producers.
4. How many placed objects draw decals on each island.
5. `Projected` and `Vehicle` handling beyond the shared shader.
