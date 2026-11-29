# Anno 1800 — cWaterRippleBumpMap bound from the shipped volume (2026-11-29)

Follow-up to the shipped ocean surface. `cWaterRippleBumpMap` is `Texture3D`, `register(t16)` in the
space-1 global table (`constants.fxh:323`). The engine opens
`data/graphics/effects/environment/rainsplash2_bump.dds` at `0x141ec377a`
(`EngineWaterTextures.RippleBump`, Java/UTF-16 string `0x14520d710`) and binds it by name; the viewer
listed it as unbound because the water had no 3D upload for it.

## What the file is

Extracted with `IslandViewer --dump`:

```
DDS 256x256x16, DXT5 (BC3), 1 mip, 1,048,704 B (128 B header + 16 x 256 x 256 x 1 B)
```

That is a 16-slice rain-splash bump volume, not a 2D texture. `Dx12Viewer.Water` now uploads it as a
single-mip `Texture3D` (`UploadWaveVolume` extended from BC6H-only to BC3 block rows) and
`WriteShippedGlobalTables` writes it at `Srv(16)` with a `Texture3D` SRV. `ApplyRainRipples`
(`functions_water.fxh:250-275`, `water_ocean.fx` `RAIN_RIPPLES_ENABLED`) samples it only when
`cRainDensity > 0`; the viewer has no rain state, so a dry frame reads no texel, but the binding is now
the engine's resource rather than a null view.

## Verification

| check | result |
|---|---|
| `moderate_dst_01`, 640×360, `--debug-device`, no inland | exit 0 |
| log | `cWaterRippleBumpMap <- ...rainsplash2_bump.dds 256x256x16 BC3_UNorm (global t16; rain only)` |
| D3D12 | 0 validation errors |
| build / tests | 0 warnings, 0 errors; 712/712 before this binding |

The remaining null inputs are unchanged and named: `cPropBlurredVisibilityTex` (no producer traced),
`cUnderwaterHeightMap` (`underwater_builder.fx` dispatch not traced), and the seam index packing.
