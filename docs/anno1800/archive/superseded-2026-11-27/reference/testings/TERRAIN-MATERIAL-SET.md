# Terrain material set (`terra_01.xml`) — the bake input table

Game: 1800        Topic: reference
Status: current
Last verified: 2026-11-06 (mtime)
Supersedes: -        Superseded by: -

Read from the shipped file:
`data/config/engine/material_sets/terra_01.xml` (11,606 B) in `<game>\maindata`. This is the
document the engine loads by default — the
fallback is hardcoded in `rd3d::CTerrainIsland::SerializeBinary` `0x141dd6890`:

```c
FUN_140051850(&uStack_d0, L"data/config/engine/material_sets/terra_01.xml");
FileDb_ReadStringField(param_2, "MaterialSetFileName", param_1 + 0x2b8);
```

so an island that omits `MaterialSetFileName` gets this file.

## MaterialSet header

```
ShaderType            0
GritDiffuseTexture    data\graphics\landscape\terrain\moderate\m_gras_02_diff.psd
GritTiling            4.0        GritAlphaSharpness 8.0    GritSlope 0.20
CliffDiffuseTexture   data\graphics\landscape\terrain\moderate\m_underwater_01_diff.psd
CliffNormalTexture    data\graphics\landscape\terrain\terra\t_mountain_01_norm.png
CliffTiling           4.0        CliffAlphaSharpness 5.0   CliffSlope 0.15
SlushDiffuseTexture   data\graphics\landscape\terrain\terra\t_stones_03_diff.png
SlushNormalTexture    data\graphics\landscape\terrain\terra\t_stones_03_norm.png
SlushHeightTexture    data\graphics\landscape\terrain\terra\t_stones_03_height.png
SlushTiling           8.0        SlushAlphaSharpness 5.0   SlushSlope 0.20
SubSurfaceTexture     (empty)    SubSurfaceTiling 16.0
SubSurfaceDistortion  1.0        SubSurfaceDepth 0.30
```

These map onto the bake node's known bindings (`CTerrainBakeNode::BindMaterial` `0x141de6020`):
`cGritBakedNormalTexture`, `cDiffuseTexture`/`cNormalTexture`/`cSpecTexture`,
`cMaterialIDTex`/`cMaterialAlphaTex`.

## The 37 materials

`Type 0` = a ground texture (a material XML with diffuse/normal/spec/height). `Type 1` = a
vegetation prop (a `.prp`).

| # | ID | Type | Repetition | GroundType | file |
|---:|---:|---:|---:|---|---|
| 0 | 1 | 0 | 4 | None | `moderate/m_beach_01.xml` |
| 1 | 20 | 0 | 8 | None | `terra/s_beach_02.xml` |
| 2 | 23 | 0 | 4 | None | `moderate/m_beach_02.xml` |
| 3 | 31 | 0 | 3 | None | `moderate/m_beach_03.xml` |
| 4 | 9 | 0 | 2 | None | `texture_pool/c_gravle_01.xml` |
| 5 | 30 | 0 | 6 | None | `moderate/m_mountain_01.xml` |
| 6 | 17 | 0 | 4 | None | `moderate/m_mountain_05.xml` |
| 7 | 26 | 0 | 4 | None | `texture_pool/a_hill_01.xml` |
| 8 | 2 | 0 | 4 | — | `moderate/m_mountain_03.xml` |
| 9 | 7 | 0 | 4 | None | `moderate/m_mud_01.xml` |
| 10 | 19 | 0 | 6 | None | `moderate/m_gras_05.xml` |
| 11 | 13 | 0 | 4 | — | `moderate/m_mud_01b.xml` |
| 12 | 25 | 0 | 4 | None | `texture_pool/b_mud_03.xml` |
| 13 | 10 | 0 | 4 | Bushes | `moderate/m_gras_02.xml` |
| 14 | 16 | 0 | 4 | Bigbushes | `texture_pool/d_grass_03.xml` |
| 15 | 11 | 0 | 4 | Grass | `texture_pool/d_grass_04.xml` |
| 16 | 8 | 0 | 3 | None | `texture_pool/s_beach_11.xml` |
| 17 | 18 | 0 | 2 | None | `texture_pool/c_gravle_01.xml` |
| 18 | 0 | 0 | 10 | None | `texture_pool/a_hill_12.xml` |
| 19 | 15 | 0 | 3 | None | `texture_pool/a_hill_08.xml` |
| 20 | 24 | 0 | 4 | None | `moderate/m_stone_03.xml` |
| 21 | 21 | 0 | 4 | None | `texture_pool/a_hill_02.xml` |
| 22 | 5 | 0 | 2 | None | `texture_pool/m_roots_01.xml` |
| 23 | 6 | 0 | 2 | None | `texture_pool/m_roots_02.xml` |
| 24 | 12 | 0 | 4 | None | `moderate/m_beach_01.xml` |
| 25 | 3 | 0 | 4 | None | `moderate/m_underwater_01.xml` |
| 26 | 4 | 0 | 4 | None | `texture_pool/e_coral_02.xml` |
| 27 | 14 | 0 | 4 | — | `moderate/m_mountain_03.xml` |
| 28 | 32 | 1 | 1 | — | `props/terrain_props/vegetation/grass/grass_moderate_02.prp` |
| 29 | 33 | 1 | 1 | — | `…/grass_moderate_01.prp` |
| 30 | 34 | 1 | 1 | — | `…/grass_moderate_04.prp` |
| 31 | 35 | 1 | 1 | — | `…/grass_reed_moderate_01.prp` |
| 32 | 36 | 1 | 1 | — | `…/flowers_moderate_01.prp` |
| 33 | 37 | 1 | 1 | — | `…/flowers_moderate_02.prp` |
| 34 | 38 | 1 | 1 | — | `…/flowers_moderate_03.prp` |
| 35 | 39 | 1 | 1 | — | `…/flowers_moderate_04.prp` |
| 36 | 41 | 1 | 1 | — | `…/flowers_moderate_05.prp` |

## The 5-bit split is not a coincidence

`MaterialIDs2` / `MaterialAlphas2` pack **5 bits per entry** (the editor's `MaterialBits = 5`,
cited from `functions_terrain_internal.fxh`). So the id range a ground material can use is
**0 … 31**, and every shipped `Type 0` material is inside it:

```
Type 0 ids: 0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,25,26,30,31
Type 1 ids: 32,33,34,35,36,37,38,39,41          <- outside 5 bits by construction
```

The nine `Type 1` entries are vegetation props, addressed through the vegetation mask and the
prop grid, not through `MaterialIDs2`. That is why the split lands exactly on 32.

Raster shapes, from the island's own `rd3d.data` (`MaterialIDBlockSize = 2`):

| raster | count | shape | contents |
|---|---:|---|---|
| `MaterialIDs2` | 16,384 | 128 × 128 | one 32-bit word per **2 × 2 block**, 6 ids × 5 bits (shifts 0/5/10/15/20/25) |
| `MaterialAlphas2` | 65,536 | 256 × 256 | one 32-bit word per **texel**, 6 alphas × 5 bits (same shifts, /31) |

Both `min`/`max` values in the corpus report are packed words, not ids - do not read them as ids.
The 6-field packing is the shipped `SampleMaterialIDs` / `SampleMaterialAlphas`
(`include/functions_terrain_internal.fxh:54-83`): `texelPos /= matIDBlockSize`, then
`matIDsPart1 = x,y,z` from bits 0/5/10 and `matIDsPart2` from bits 15/20/25. A 2x2 block therefore
exposes 6 candidate ids per texel and the shader taps 4 texels with bilerp weights
(`GetMaterialCoverageInfo`, same file), not 4 ids from one word.

## Not established here

- Which of the 28 ground materials a given `MaterialIDs2` entry refers to is the *id*, and the id
  → `Material` mapping is the table above. The per-material diffuse/normal/spec/height paths live
  in the referenced `m_*.xml` files, which have not been enumerated yet.
- `GroundType` strings (`None`, `Grass`, `Bushes`, `Bigbushes`) are read verbatim; their consumer
  is not yet located.
- `ShaderType 0` is recorded, not interpreted.
