# Anno 1800 viewer — GPU mip generation for the terrain material arrays (design, 2026-11-07)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Viewer speed work only; no game value changes. Today `UploadRgbaArray`
(`src/IslandEditor.Viewer/Rendering/Dx12Viewer.Terrain.cs`) builds every mip on the CPU
(`BuildAlbedoMipChain` / `BuildNormalMipChain`, `:494-593`) and uploads all levels.

## Measured cost (Release, `colony01_l_04_river_01`, run summary stages)

| array | CPU mips | CPU writes into upload | GPU copy |
|---|---:|---:|---:|
| normal (descriptor 17) | 382 ms | 442 ms | 202 ms |
| height (26) | 150 ms | 219 ms | 96 ms |
| spec (18) | 34 ms | 38 ms | 44 ms |
| diffuse (16) | 4 ms | 3 ms | 2 ms |

Mips are ~1/3 of the bytes, so uploading only mip 0 also cuts the "writes" column by ~25 %.

## Arithmetic and what the GPU can reproduce exactly

- **Albedo path** (diffuse, spec, height): per channel `(Σ of 4 bytes + 2) / 4`, integer. A compute
  shader reading and writing **`R8G8B8A8_UINT` views** of an `R8G8B8A8_TYPELESS` array (the shaders keep
  their `R8G8B8A8_UNORM` SRV) does the same integer sum and division: **bit-exact by construction**.
- **Normal path**: decode `b/255·2−1`, sum 4, `Vector3.Normalize` (fallback `UnitY` below 1e-12),
  `EncodeUnit`, alpha `(Σ/4 + 0.5)` clamped. GPU `sqrt`/division rounding is not guaranteed to match .NET's,
  so a GPU version can differ by **1 LSB** on some texels. Not bit-exact.

## Plan

1. **Phase 1 (bit-exact):** GPU mips for the albedo path only (diffuse, spec, height). Upload mip 0, then
   one compute dispatch per level `L → L+1` over all slices (8×8 threads, `Texture2DArray<uint4>` SRV of
   level L, `RWTexture2DArray<uint4>` UAV of level L+1, UAV barrier between levels). Resource:
   `R8G8B8A8_TYPELESS` with `ALLOW_UNORDERED_ACCESS`. Acceptance: GPU levels **byte-identical** to the CPU
   chain on every slice of 4 islands (read back and compare), then pixel-identical frames, then the
   300-island gate. Expected saving ~0.4 s on this island.
2. **Phase 2 (normals), user decision:** either keep normals on the CPU (exact, ~0.8 s stays), or move them
   to the GPU (another ~0.8 s saved) and accept up to 1 LSB per channel on some normal texels — measured
   and reported (count of differing texels, max difference, pixel diff of frames), never claimed identical.
3. The CPU chains stay in the code as the reference for the byte comparison test.

## Rules

- The mip rule itself (2×2 box) is the existing viewer rule documented in the code (the shipped
  `psGenerateMip` point-samples, `terrain_baking.fx:679-684`; the editor's `PSBakeMip` box-filters). Moving
  it to the GPU does not change it.
- Shared slices (ids without a shipped map point at another slice's texels) are still built once.
