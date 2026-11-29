# Anno 1800 — the Water row now selects the ocean grid (2026-11-29)

The engine's Water graphics row is `settings+0x4c` (0/1/2). The applier `0x14f8dc270` writes
`settings+0xfc` = **32 / 64 / 128 cells per side** for those tiers (the XOR-obfuscated literals at
`0x14f8dc2e6`/`0x14f8dc311`/`0x14f8dc25d`; tier 2 is the literal `0x80` at `0x14f8dc267`). The mesh
builder `FUN_141ec29b0` reads that field as `uVar8` and sizes its whole index table from it.

The viewer had the preset row parsed (`GameQualityPreset.Water`, `RenderQualityOptions.cs`) but used
only its reflection scale (`settings+0xf0`; 0.5/0.5/1.0). `OceanPatchMesh` was hardcoded to 128 cells.

## Change

- `WaterQuality.GridCells(int? tier)` maps 0/1/2 to 32/64/128 (no preset keeps the captured 128).
- `WaterQuality.Tier` is `ViewerSwitches.WaterTier ?? GameQualityPreset.Current?.Water`;
  `ISLAND_WATER_TIER=0|1|2` is a diagnostic override.
- `OceanPatchMesh(device, gridCells)` is now instance-sized: `_cells`, `_gridVertices`, `_vertexCount`,
  `_fullIndexCount`, `_stripIndexCount`, `_cellEpsilon`; `BuildStrip`/`BuildIndices`/`Vertex` use the
  instance grid. `WaterPass.Load` constructs it with `WaterQuality.GridCells(WaterQuality.Tier)` and
  logs the tier, cells and grid.
- No shader, constant, state, draw-order or seam-pattern change.

## Verification

| run | `settings+0xfc` | grid | patches | exit / D3D12 |
|---|---:|---:|---:|---|
| default preset (`Water` 2) | 128 | 129×129 | 331 | 0 / **0 errors** |
| `ISLAND_WATER_TIER=1` | 64 | 65×65 | 331 | 0 / **0 errors** |
| `ISLAND_WATER_TIER=0` | 32 | 33×33 | 326 | 0 / **0 errors** |

The tier-1 frame is visually the same sea with a coarser vertex spacing; the tier-0 frame is the same
island at 640×360. The capture's 8,320/8,190 index counts are `n=64`, i.e. **tier 1**, not the tier-2
33,024 the viewer previously always used.

Tests: **734/734** after the change. Build: 0 warnings / 0 errors.
The all-island gate is being re-run on this build at the default preset.
