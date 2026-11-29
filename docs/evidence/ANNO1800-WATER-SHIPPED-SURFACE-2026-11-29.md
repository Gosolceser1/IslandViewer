# Anno 1800 — the shipped ocean surface pass is now the default (2026-11-29)

Game: **Anno 1800**. Change: `src/IslandEditor.Viewer/Rendering/Dx12Viewer.ShippedOceanSurface.cs`
(+ `Water/OceanPatchMesh.cs`, `Passes/WaterPass.cs`, `Rendering/Dx12Viewer.Frame.cs`,
`Rendering/Dx12Viewer.OceanFft.cs`, `Rendering/Dx12Viewer.ShippedInlandWater.cs`,
`Rendering/ShippedPipelines.cs` unchanged root builder). The `Water.hlsl`/`WaterPatch.hlsl` port is now
`ISLAND_SHIPPED_OCEAN_SURFACE=0` only.

## What runs now

The selected `water_ocean` variant's `WaterFFT_TriStrip` and `WaterFFT_TriList` (`vsWaterFFT`/`psWaterFFT`)
on the viewer's patch cascade, with the effect's own RDEF root signature:

| p | kind | ranges |
|---:|---|---|
| 0 | table | CBV b0×8 s1, SRV t0×28 s1, UAV u0×1 s1 (engine global table) |
| 1 | root CBV | `cbOceanFFTPerCall` (160 B, per patch) |
| 2 | root CBV | `cbPerContext` (32 B) |
| 3 | table, pixel | CBV b2×2 s0 (`cbOceanFFT`/`cbWater`) |
| 4 | table, pixel | SRV t0×13 s0 |
| 5 | table, vertex | CBV b1×2 s0 |
| 6 | table, vertex | SRV t0×8 s0 |

The 34 SRVs include `cSkyRenderTarget`, `cCloudBoxSparse`/`Dense`, `cSkyBoxNight`,
`cUnderwaterHeightMap`, `cPropBlurredVisibilityTex`, `cWaterRippleBumpMap`, `cShadowInformation`,
`cBlueNoiseTex` and `cUndiscoveredMask`. The first three of those have no viewer resource and stay null
views, reported by the existing `WriteInlandDescriptor` path; the shader reads the same neutral values the
port used.

## Four deviations that had to be fixed

1. **Per-call block**: 160 B, `cMtxOceanLocal@0`, `cMtxOceanWorld@64`, `cUVBase@128`,
   `cPerlinMovement@136`, `cLocalEye@144`. The HLSL declares plain `float4x4` (column-major), so the
   row-major `Matrix4x4` is transposed on write; `cLocalEye` is `float3` (x, 0, z, pad).
2. **Vertex input**: the shipped VS reads `float2 PositionOS` (the grid's x, z). A second
   `R32G32_Float` 129×129 buffer (`OceanPatchMesh._shippedVertices`, stride 8) is bound. Feeding the
   port's `P3f` stream made the shader read (x, 0) and collapsed every patch to z = 0 — the first test
   frame had no sea at all.
3. **Blend**: `sbWaterFFT` leaves `AlphaBlendEnable` unset. The PSO uses the engine's water blend
   (`One`, `Source1Color`, `One`, `Zero`, `water_ocean.fx:689`), the same pair the port's
   `PipelineDescription` uses. Without it the sea is opaque.
4. **Tables**: a dedicated 1024-slot heap; the space-1 global table is written every frame with
   `WriteShippedGlobalTables`, the local p3..p6 tables every frame from the water pass's current
   views. The ocean `OMSetStencilRef` uses `WaterStencil.OceanRef` (5), the engine's per-draw reference.

## Verification

| check | result |
|---|---|
| PSO creation, `WaterFFT_TriStrip` with `P2f` | **96/96** DX12 variants, 0 failed |
| PSO creation, `WaterFFT_TriList` | **96/96** DX12 variants, 0 failed |
| 960×540 frame, `campaign_moderate_pyrphorians01`, `--debug-device` | 331 patches, **0** D3D12 validation errors, exit 0 |
| A/B against `ISLAND_SHIPPED_OCEAN_SURFACE=0` (same frame) | **80.0 %** of pixels differ by >8/255, max 239 |
| one frame per world size 64/128/192/256/320/384/768 | **7/7** exit 0, each reports `shipped ocean surface: N patch(es)` |
| full test suite | **712/712** passed |
| build | 0 warnings / 0 errors |

The full 301-island render gate (`tools\render-gate.ps1`, 320×180, `--no-props`) is running and
resumable at `%TEMP%\shipped-surface-render-gate\report.csv`; the rows written before the stencil-ref
rebuild all exit 0 with `dx12=true`. The 7-island size gate and the A/B frame above are the
implementation gate; the population gate is the remaining evidence.

## Remaining gaps (unchanged, named)

- `cPropBlurredVisibilityTex` — no producer found; null view (wavesBlockedByBuildings = 1).
- `cUnderwaterHeightMap` — builder dispatch NOT FOUND; null view (water depth stays the shipped
  WaterInfos.r channel).
- `cWaterRippleBumpMap` — rain only; no rain state.
- The seam index packing (288/570-index 2:1 stitch) is not established; the viewer's seam lists draw
  through the shipped `WaterFFT_TriList` state but with its own index set (`RO-OTHER`).
- `cCloudBoxDense` on this island's ambient resolves null (the sky pass did not find the preset's cloud
  box); the shader reads no cloud term. The shipped `cSkyRenderTarget` cube is bound.
