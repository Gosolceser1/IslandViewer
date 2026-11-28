# Anno 1800 — decode jobs for `.cfg` DECAL nodes (2026-11-27)

> **ACTIVE 2026-11-27 22:13 — start with DECAL-2** (approved below). Read
> `docs/anno1800/audit/AGENT-WORK-LEDGER-2026-11-27.md` first: **docs and decoding only** — no edits under `src/`,
> `tests/`, `tools/`, because the prop-shader port is editing those files right now. Decode results go in the
> catalogue; code is implemented by the lead. If a source file must be touched, claim it in the ledger first.

Game: **Anno 1800** (`Anno1800.exe`) only. Context: `docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md` §6 (DECAL population,
`decal_pbr.fx`, decal mesh `FUN_141e6a490`), render order `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` rows 4, 28-31, the
viewer pass `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedDecals.cs`. Each answer needs an address plus the
instruction that proves it, and a cross-check against shipped data. Until a job is answered the viewer keeps the coded
omission named under it; no value may be typed in.

## Census (`SequenceCore --decal-census`, all 7,927 shipped `.cfg`, 2026-11-27)

2,570 `.cfg` carry `DECAL` nodes (245 with no MODEL and no FileName), 3,573 nodes:

| `<Type>` | nodes | material `ShaderID` | effect | viewer |
|---|---:|---|---|---|
| `Terrain` | 3,497 | 1 (all) | `decal_pbr.fx` | **drawn**: compiled `decal_pbr` variant, technique `TerrainDecal`, `sbDecal` |
| `Terrain-Baked` | 67 | 2 (all) | `decal_terrain.fx` / `terrain_baking.fx` `TerrainBakeDecal` | not drawn, `PL-DECAL-BAKED` (DECAL-4) |
| `Vehicle` | 7 | 1 | `decal_pbr.fx` `VehicleTrack*` | not drawn (not read by `ObjectConfig`, DECAL-5) |
| `Projected` | 2 | 1 | not identified | not drawn (DECAL-5) |

DECAL fields: `Type`, `Name`, `Extents.x/y/z`, `TexCoords.x/y/z/w`, `OnStreets`, `FadeDuration` (3,573 each); `HasDetails`,
`DetailMeshEmpty`, `DetailColorKey`, `DetailColorTolerance`, `DetailAlphaRef`, `DetailDensity`, `DetailScaleRange`,
`DetailTemplateFileName` (3,533); `Transformer` (2,154). `Terrain` material slots: `cModelDiffTex`, `cModelNormalTex`,
`cModelMetallicTex` (3,497), `cHeightMap` (3,015), `cSeparateAOTex` (56), `cModelSpecOcclusionTex` (14). `Terrain-Baked`
material slots: `cModelDiffTex`, `cModelNormalTex`, `cHeightMap` (67) with `cDiffuseOpacity`, `cHeightFactor`, and 43 with the
`Arctic` block (`ARCTIC_SHADING_ENABLED`, `ICE_SNOW_ENABLED`, `cIcyness`, `cSnowness`).

Variant coverage measured on two islands: `campaign_colony01_prosperity_01` 20 of 27 Terrain DECAL parts found a shipped
variant (3 have `<VertexFormat> P3f_N3f_G3f_T2f_T1f`, 4 have a define set with no shipped variant);
`colony02_3rdparty10_01` 14 of 16 (2 with `cUseTerrainTinting` + `cUseLocalEnvironmentBox`, no shipped variant). Those keep the
generic prop decal path and print `NF-DECAL`.

## DECAL-1. Technique and subset selection in the decal renderer — blocks parallax and the pre-Z stencil mark

- `decal_pbr.fx` ships `TerrainDecal`, `TerrainDecalPreZ`, `TerrainDecalDepth`, `TerrainDecalDetailed` (psDecalParallax),
  `VehicleTrack`, `VehicleTrackDetailed`, `VehicleTrackDepth` (`--fxo-family`, 5,184 variants). Which technique index does the
  renderer select per decal, and from what (material `PARALLAX_MAPPING_ENABLED` / `HEIGHT_MAP_ENABLED`, a quality setting, the
  `HasDetails` field)?
- Leads: `Decals (Z Pre-Pass)` `0x141c39340` → `0x141ccdf00` calls `FUN_141cf1f60(DAT_1462bc6e0, 8, flags, pass)` and, when bit
  15 of `*(DAT_1462d7748+0x310)` is clear, again with `0x10`; `Decals before Streets` `0x141ccdd80` → `FUN_141cf1f60(m,1,...)`,
  `Decals after Streets` `0x141ccde40` → `(m,2,...)`. Decode `FUN_141cf1f60`: is argument 1/2 the `OnStreets` split, is 8/0x10
  the PreZ / Depth technique, and where is the technique name or index chosen?
- Cross-check: the split must partition the 3,497 Terrain nodes by `OnStreets` (2,387 with `OnStreets=1`).
- Viewer now: `RO-DECAL decal.technique`, `RO-DECAL decal.order` (TerrainDecal only, one pass after the terrain).

## DECAL-2. The per-decal instance row (`cbDecal.cDecalInstanceData`, 4 float4 per decal) — blocks colour/fade

- `decal_pbr.fx:131-144`: row 0 = `UnpackColor(r)*2` colour (`functions.fxh:184-196`, base 129, precision 128), `g` alpha,
  `b` ClampTexCoord, `a` HeightMapFade; rows 1-3 the world matrix columns. Find the CPU producer that writes this block (the
  `cbDecal` root CBV upload in the decal renderer, `Renderer<0x04>`), and report for each row-0 lane its source: a per-decal
  field (which `.cfg`/placement field), a constant (address of the literal), or a fade computed from `FadeDuration` / distance.
- Also: is the world matrix `S(2*Extents.x, ?, 2*Extents.z) * R * T` (the viewer uses that, `Extents` read as half size
  INFERRED from one mesh, `ANNO1800-03` §6.5), and what is the y scale?
- Viewer now: `RO-DECAL decal.instance` (neutral grey 0.5 → colour 1, alpha 1, clamp 0, fade 1).

## DECAL-3. The decal grid vertex float at `+0x2c` (`Age`, TEXCOORD1)

- `FUN_141e6a490` writes `+0x30 = 1/(columns*rows*4)` and `+0x34 = size.x/size.z`; the doc does not list the store to
  `+0x2c`. Read the store (instruction + value) and the normal/tangent stores (`+0x0c..+0x23`).
- Viewer now: `RO-DECAL decal.vertex` (Age 0 = no age fade, `decal_pbr.fx:268`).

## DECAL-4. `Terrain-Baked` decals in the terrain bake (`TerrainBakeDecal`) — blocks 67 configs

- `terrain_baking.fx` `vsBakeDecal`/`psBakeDecal` read `cTrnDecalWorldMtx`, `cTrnDecalNodePosIS`, `cTrnDecalNodeSizeIS`,
  `cTrnDecalDiffuseColor`, `cTrnDecalMaterialFlags` (`TDB_BAKE_NORMAL`, …) and `cDiffuseTexture`/`cNormalTexture`. Find the
  producer of these constants (lead: `CTerrainGroundMaterial::Bind` `0x141de8470`, INFERRED in
  `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`) and map each to its `.cfg` field (`cDiffuseColor.*`, `cDiffuseOpacity`,
  `cHeightFactor`, the `Arctic` block): which flag bits are set from which field, and how the decals of a node are listed
  (which decals overlap a node, in what order, before or after the material layers and the grit splat).
- Cross-check: `ice_cracks_04.cfg` (`cDiffuseOpacity 0` with a normal map, normal-only bake per `decal_terrain.fx:71`).
- Viewer now: `PL-DECAL-BAKED` per placement (e.g. `underwater_01.cfg` on `campaign_colony01_prosperity_01`, 4 there, 62 on
  `colony02_3rdparty10_01`), `RO-SHIPPED-BAKE-STAGES`.

## DECAL-5. `Vehicle` and `Projected` DECAL types

- Which renderer consumes `Type Vehicle` (`economy_carriage_02.cfg`) and `Type Projected` (`birdscat.cfg`)? `Projected` has
  no matching technique name in `decal_pbr.fx`; find the effect it binds. Low priority: 9 nodes, carried by vehicles and
  particles, not by island placements.
