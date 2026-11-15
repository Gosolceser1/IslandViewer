# Current terrain material ID evidence

Game: 1800        Topic: archive
Status: historical
Last verified: 2026-11-04 (doc)
Supersedes: -        Superseded by: docs/anno1800/island/MATERIAL-ID-SPACE.md

> **Superseded by [MATERIAL-ID-SPACE.md](../island/MATERIAL-ID-SPACE.md) (2026-11-07).** This is the 2026-11-04 snapshot; the current finding is in the linked document.

Date: 2026-11-04.

## Finding

`Terrain/MaterialIDs2` stores 5-bit material **IDs**, compared directly with each ground material's
XML `<ID>`. It does not store material-set array positions. The six-slot unpacking and the
`MaterialAlphas2` per-texel join remain correct; only the earlier interpretation of those 5-bit values
as list indexes was wrong.

## Binary evidence

- `FUN_141d0a770` reads the material XML key at `0x14506f2d8` (`"ID"`) into the first dword of a
  parsed material record. `FUN_141ddb400` copies that record into each 0x120-byte material descriptor
  beginning at `descriptor+0x80` (`renderer.c` corpus lines 305451-305496; Ghidra decompile).
- `FUN_141de7470` sends `descriptor+0x80` to `cTrnBakeSplatData.x`:

  ```
  0x141de751d  MOV EAX,dword ptr [RBP + 0x80]
  0x141de7523  CVTSI2SS XMM3,RAX
  0x141de7544  MOVUPS xmmword ptr [RBX + 0x98],XMM3
  ```

- `FUN_141de6d00` iterates the descriptor vector by its 0x120-byte stride and selects the enabled
  bit using that same descriptor ID:

  ```
  0x141de6f50  CMP dword ptr [RBX + 0x84],R12D   ; Type == 0
  0x141de6f69  MOV EDX,dword ptr [RBX + 0x80]    ; XML <ID>
  0x141de6f73  MOV EAX,dword ptr [RCX + 0x40]    ; enabled-ID mask
  0x141de6f76  BT EAX,EDX
  0x141de6f89  CALL 0x141de7470
  0x141de6f8e  ADD RBX,0x120
  ```

- The shipped `terrain_baking.fx` uses `materialID = uint(round(cTrnBakeSplatData.x))` at `:287`,
  then `GetMaterialCoverage(materialID, ...)` at `:293`. The helper unpacks six 5-bit values and
  compares them directly with `materialID` (`functions_terrain_internal.fxh:54-68,147-168`).

The commented `cMaterialSetParams[matRefIndex].w` helper is a distinct ref-index-to-ID mapping for
other paths; it does not change the bake's direct ID comparison.

## Consequences for audits and viewer

- The join must map IDs to material records by `<ID>`, not `materials[id]`. It reports
  alpha-positive IDs that are absent from the set as undeclared IDs; it must not silently map them to
  a different record by list position. The alpha raster is full-resolution: for each ID block
  `(bx,by)`, read alpha texels at `(bx*blockSize+dx, by*blockSize+dy)`. Pairing `block*4 + sub`
  linearly with the alpha array is wrong because the four texels of each 2×2 ID block are not
  contiguous in the full-width alpha raster.
- `TerrainMaterialColors` keys diffuse surfaces by `IslandMaterial.Id`, and emits
  `RenderOmission` for alpha-positive IDs that do not resolve to a decoded diffuse with bake
  parameters. It does not substitute another material's color.
- The previous alpha join was not spatial; it paired each ID block with four sequential alpha words.
  Its 27/28/29 (`moderate`) and 17/18/30/31 (`arctic`) unresolved-ID conclusions are invalid. With the
  spatial join, all painted IDs resolve: **23 of 23** on `moderate_3rdparty06_01` (`terra_01.xml`)
  and **28 of 28** on `colony03_a01_01` (`arctic_01.xml`). The three extra IDs 27/28/29 in the old
  moderate report are not alpha-positive at their actual spatial coordinates.
- All five islands measured with the spatial join resolve every alpha-positive ID: `colony01_d_06`
  (11 active IDs), `colony01_m_06` (28), `colony03_a01_01` (28), `colony03_d_02` (1), and
  `moderate_3rdparty06_01` (23). All alpha-positive IDs in those islands resolve by XML ID
  to a terrain material.

## Material color bake semantics corroborated from shipped FXO

The DX12 `psBakeSplat` path uses diffuse **alpha** in `BlendSplat`, outputs original diffuse RGB to
target 0, and outputs the computed coverage in target-0 alpha (`terrain_baking.fx:360-367`). The
compiled effect's `sbTerrainSplatBaking` uses source-alpha / inverse-source-alpha RGB blending and a
RGB-only write mask; `FUN_141de6d00` establishes descriptor order. `Dx12Viewer.PSMain` follows those
verified ID, coverage, diffuse-alpha, draw-order and RGB-over rules per pixel. It still omits the
engine's other bake targets (height/spec/normal arrays) and the FXO anisotropic sampler/LOD behaviour,
and its "no material" fallback is the vertex colour, not the engine render-target clear value.

