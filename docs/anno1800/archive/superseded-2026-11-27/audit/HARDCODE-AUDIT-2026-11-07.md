# Hardcoded / predefined values — audit and fixes, 2026-11-07

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Method: `tools/HardcodeAudit` over every `*.cs` under `src/` (758 sites: P0 38, P1 218, P2 427,
P3 75; full list regenerated with `dotnet run --project tools/HardcodeAudit -c Release -- src <out.md>`),
then each candidate that can **substitute or clamp a value** checked against the shipped files, the
executable or the running game. Documentation was treated as a lead only (evidence rule, user
2026-11-07): every verdict below names the file, address or live read that decided it.

## Fixed

| site | was | evidence | change |
|---|---|---|---|
| `PlacementGraphic.Walk` `visited` | one set for the whole placement: a PROP/FILE whose file a sibling already used was **skipped** | shipped `data/graphics/buildings/special/harbor_01/harbor_01.cfg` has two `PROP` nodes for `barrel_pile_01.prp`, at (-1.102739, 0, -1.208055) and (0.829293, 0, -1.307575); the old code drew one | chain-scoped cycle set (add before the recursion, remove after); a true cycle is reported in the missing list. benchmark_island: **1,165** dropped sibling PROPs; draw instances 20,624 -> 31,395, moderate_l_01 904 -> 1,408, colony01_l_01 751 -> 1,241; 0 cycles on all three |
| `PlacementGraphic.MaxPropDepth = 4` | fixed nesting depth copied from the reference preview (`desktopmodels.py MAX_DEPTH=4`) | not game data; no earlier all-island log contains the truncation message | removed; the walk is bounded by the cycle check |
| bake pool `_bakeSlices <= 2048` | silent `NOT FOUND` with a misleading message | D3D12 `Texture2DArray` limit (`D3D12_REQ_TEXTURE2D_ARRAY_AXIS_DIMENSION` = 2048) | named `D3D12MaxArraySlices`; exceeding it prints a `RenderOmission` and the pool is not created (never truncated) |
| `Dx12Viewer` node selection / bake: `TerrainCacheFactor(tier) ?? 1f` | silent neutral factor | the factor is the tier's shipped `TerrainCacheSizeFactor` (`enginesettings/default.xml` 1.05/1.15/1.25/1.40/1.55), read live at `settings+0xb0` = 1.55 | `TerrainCacheFactorOrReport`: neutral 1 only with a printed `NOT FOUND` |
| bake budget | 1068 slices in the docs (constructor defaults) | live `settings+0x164` = 209,715,200, `+0xb0` = 1.55, arrays hold 763 (`LIVE-READ-2026-11-07.md`); `0x141eba893`/`0x141eba8a1` load both from settings | N computed from the tier factor and the measured budget, printed; docs corrected |

## Verified legitimate (no change)

| value | site | evidence |
|---|---|---|
| shadow map 2048 | `ShadowPass.MapSize` | ctor `141e9da70` writes `0x800` to `+0x1e4/+0x1e8`, `141ea0604` copies them into the one `RT_SHADOW_DEPTH` descriptor. **Live confirmation pending** (the shadow manager pointer is not decoded; constructor values were shown today to be overwritable at run time) |
| 16384 | `Program.cs:208` `D3D12MaxTextureEdge` | D3D12 2D texture edge; `TintAtlas` only rejects a shipped tint level whose whole-island atlas exceeds it and prints the level it uses; page size, spans and levels come from the island's rd3d header and tint index |
| 0..65535, 0..255, 0..31 clamps | `TerrainHeightEncoding`, `TerrainVertexAttributeCodec`, `TerrainMaterialPackEncoding`, `TerrainGroundBlendRules:164` | encoding ranges of uint16 heights, UNORM8, 5-bit material ids (`functions_terrain_internal.fxh:62-68`) |
| ambient `?? 1f / ?? 0f` | `Terrain.cs:1139-1172` | each missing field is named in a `NOT FOUND` line (`missingAmbient`, `<Time>`, AO); the substitutes are neutral identities. `Time ?? 0.5` is a labelled viewer rule |
| 512 / 1200 / 2,304,000 | `TerrainNodeSelection.PixelScale` | `.rdata` floats `0x14550ded0` / `0x14550df24` / `0x14550e010`, decoded with `const` |
| `MeasuredLodBias = -0.3`, `MeasuredBakesPerFrame = 5`, `MeasuredBakeBudget` | `Dx12Viewer` | live reads of `settings+0x16c` / `+0x170` / `+0x164`; writers not located, printed as measured |
| exit codes, thread-pool sizes, divide-by-zero guards | Sequence tools, `TerrainMemoryMonitor`, various | application behaviour, not game data |

## Not established (open)

| value | site | status |
|---|---|---|
| `ShadowAlphaRef ?? 0.3f` (Plant), `0.3f` (SimplePBR) | `Dx12Viewer.cs:4328` | 0.3 is `#define ALPHA_REF 0.3` in `include/model_materials.fxh:39`, the **model** effect; that the Plant/SimplePBR prop effects use the same default is not shown — UNVERIFIED |
| `/ 32.0` (three times) | `ActiveMapGridMaskCodec.ApplyWorldBounds:466-469` | a bare 32 next to the file's own `RootUnitsPerCell = 8`; its source is not cited — UNVERIFIED, needs the active-map reader in the exe |
| writer of the 200 MiB bake budget | `settings+0x164` | not in `.text` (no literal store, no other writer), not in either `enginesettings` document; `.text1` unscanned |
| the remaining P1/P2 sites | full list in the regenerated audit | substituting kinds were triaged above; the 427 P2 sites are already cited and were not re-verified one by one |

## Verification

- Build: `IslandEditor.Viewer` Release, 0 warnings, 0 errors (built to a separate folder while the
  all-island gate ran on the previous binary).
- Placement fix: shipped `harbor_01.cfg` bytes (above); `--dump-props` on benchmark_island,
  moderate_l_01, colony01_l_01 before/after (above); the new log line `placement repeated sibling
  PROPs` reports the count and one shipped example per run.
- **Not yet run with these fixes:** the all-island gate. The gate in progress
  (`%TEMP%\opencode\gate-2026-11-07-bake\`) tests the bake build without them; a second full run
  is required before the placement change counts as accepted.
