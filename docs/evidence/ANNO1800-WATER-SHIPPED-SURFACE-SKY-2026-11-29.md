# Anno 1800 — cSkyRenderTarget on every island (shipped ocean surface follow-up)

Game: **Anno 1800**, after `ANNO1800-WATER-SHIPPED-SURFACE-2026-11-29`. The ocean surface now runs the
shipped `WaterFFT_TriStrip`/`WaterFFT_TriList`; this run fixes the reflected sky it samples.

## What was wrong

`psWaterFFT` reads `cSkyRenderTarget`, the engine's 64×64 `R16G16B16A16_Float` cube built by `sky.fx`
and `generate_mips.fx`. The viewer built that cube only inside `CreateShippedInlandWater`, which returns
**before** the cube when the island has no River/Lake spline. On those islands the ocean's pixel table
bound a null view (`shipped inland: cSkyRenderTarget is bound as a null view`) and the water lost its sky
reflection. It is the majority of the population.

## Fix

- `CreateShippedOceanSurface` calls `CreateShippedSkyCube` with the session archive after it creates the
  ocean heap; `CreateShippedSkyCube` guards on `_skyCube != null`, so the later inland setup reuses the
  cube instead of building a second one.
- The ocean heap owns the sky pass's descriptor/mip tables when the ocean created the cube
  (`AllocateOceanTables(_skyCubePass)` + `AllocateSkyMipTables` with the ocean heap/cursor).
  `AllocateAllInlandTables` skips `_skyCubePass` and does not clear `_skyMipTables` when `_oceanHeap`
  exists; on Anno 117, where there is no ocean heap, the old inland ownership is unchanged.
- `RenderShippedSkyCube(ID3D12DescriptorHeap? heap)` sets the descriptor heap it binds, uses
  `_skyMipHeap` for the compute tables, and is rendered once per frame (`_skyCubeRenderedFrame`) in
  `PrepareShippedOceanTables` **before** the surface tables are written, so `psWaterFFT` samples this
  frame's cube. The surface restores the scene RTV/DSV after the cube pass's own RTVs.
- The `cCloudBoxSparse`/`Dense`/night textures the sky pass reads are the existing sky-pass resources
  (on this ambient `cCloudBoxDense` is still null; reported).

## Verification

| check | result |
|---|---|
| no-river island `moderate_dst_01`, 640×360, `ISLAND_SHIPPED_INLAND=0`, `--debug-device` | **exit 0**, `shipped sky cube: cSkyRenderTarget 64x64 ...`, 326 patches, **0** D3D12 errors |
| same island before the fix | `cSkyRenderTarget is bound as a null view` |
| river island `campaign_moderate_pyrphorians01`, 960×540, inland on, `--debug-device` | **exit 0**, sky cube built once, ocean heap + inland heap coexist, 331 patches, **0** D3D12 errors |
| full test suite after the change | **712/712** passed |
| build | 0 warnings / 0 errors |

The first sky attempt exited 4 with `d3d12:708` (descriptor table from the ocean heap while another heap
was bound); `RenderShippedSkyCube` now calls `SetDescriptorHeaps(useHeap)` before the face and mip
passes. That is the only change between the failing and passing runs.

The population render gate is running on a fresh output directory with this build; it is resumable at
`%TEMP%\shipped-surface-render-gate-sky\report.csv`. Rows are not called passed here.
