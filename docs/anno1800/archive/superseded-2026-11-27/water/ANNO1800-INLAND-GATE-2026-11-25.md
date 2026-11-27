# Anno 1800 — inland water render gate, shipped river/lake pass as default (2026-11-25)

Game: 1800        Topic: water / gate

Written automatically when the gate finished, before the scheduled shutdown. Build:
`%TEMP%\claude\build-gate` (shipped inland pass on by default; `ISLAND_SHIPPED_INLAND=0` = old port).
Gate: `tools/render-gate.ps1`, 320x180, one frame per island; output `%TEMP%\claude\gates\render-inland`
(`report.csv`, one `.log` and `.png` per island). Frames written: 301.

Finished: 2026-11-25 02:03:05

```
islands in report: 301
exit codes: {'0': 301}
dx12: {'true': 301}
rows with exit != 0 or a firstFail line: 0
islands where the shipped inland pass built water: 115; river strips 530, lakes 6, flow clusters 205
islands that built water but logged no draw line: 0 []
null-bound inputs (islands): {'cCloudBoxDense': 115, 'cScreenReflectMap': 115, 'cScreenReflectNormalMap': 115, 'cInlandWaterClusterFlowTex': 2}
inland NOT FOUND lines: 2
  115x shipped inland: cInlandWaterHeightOffset = 0 (object +0x68; 0 in every captured inland draw, its runtime writer - the river-level animation - is NOT F
  6x shipped inland: every lake is drawn with technique LakeDefault; the engine's LakeType -> LakeDefault/SwampDefault mapping is NOT FOUND (both run vsLak
world size classes (islands, with inland water): {64: (28, 0), 128: (105, 5), 192: (41, 17), 256: (13, 5), 320: (82, 65), 384: (29, 21), 768: (3, 2)}

```

Not yet done: no session read this summary; check the failures listed above before calling the gate passed.

## Read by the session after the gate (2026-11-25)

- **Gate:** 301/301 islands exit 0 on DX12, and no island has a firstFail line. Every world-size class (64-768) was rendered. Islands with inland water exist in every class except 64.
- **Shipped inland pass:** 115 islands built water: 530 river strips, 6 lakes and 205 flow clusters. All 115 logged their draw line.
- **Open: `cInlandWaterClusterFlowTex` was bound null on 2 islands.** Find them by grepping the per-island logs for "cInlandWaterClusterFlowTex is bound as a null view". The likely cause is a pass whose cluster index has no flow texture (for example an island whose rivers all build no strip). This is not verified; it is the next task.
- **Expected null inputs:** `cScreenReflectMap` and `cScreenReflectNormalMap` were null on all 115 islands because the inland SSR is not built. `cCloudBoxDense` was null on all 115 because the presets name none.

## Follow-up: the two null flow maps (2026-11-25)

- **The two islands:** `moderate_s_05` and `moderate_s_11`, both lake-only (0 rivers, 1 lake, 0 flow clusters).
- **Cause:** the river technique and its tables were built even with no river, and those tables name `cInlandWaterClusterFlowTex`. The engine's flow pass draws rivers only (descriptor type 1, `FUN_141e41870`), and `psLake` reads no flow map. So nothing was ever missing; the report was false.
- **Fix:** `Dx12Viewer.ShippedInlandWater.cs` now creates the river technique, the flow raster and the dilate pass only when the island has rivers. A lake-only island draws its lake through `LakeDefault` alone.
- **Re-rendered under the debug layer:** both lake islands, plus `colony01_c_01` as a regression check (still 47 rivers and 4 flow maps). No validation message; the flow-map null line is gone.
- **Open, not verified: the `moderate_s_05` lake does not appear on screen.**
  - It is 13 points at y 0.86 around (81.3, 89.3), about 4 x 5 m.
  - It is built (13 vertices, 11 triangles) and drawn, yet a close-up (`--target 81.3,0.86,89.3 --distance 14 --pitch 50`) shows no lake pixel in either arm (0 px differ between the old port and the shipped pass), so this is not a regression.
  - The likely cause is terrain above the lake surface there, which would hide it in the game too. That has not been measured: the next step is the terrain height at those points.

## Measured from the island data: every lake and river against its own ground (2026-11-25)

The viewer now prints, for every island with a lake, one `water    lake surface (height pages)` line
(`RiverMesh.LakeSurfaceReport`, called from `Dx12Viewer.Water.cs` where the inland mesh is loaded, so lake-only
islands are covered). It compares the lake's stored surface y (the engine draws a lake at each path point's y,
`FUN_141e3f440`, height offset 0) with the island's own ground: its `.ctt` height pages, 32 texels/WS, sampled
inside the polygon on a 0.25 WS grid.

| island | lake centre, size | surface y | ground inside | samples with ground above the water |
|---|---|---|---|---|
| moderate_s_05 | (81.33, 89.34), 4.27 x 5.17 | 0.86 | 1.182..2.833 | **246/246 - wholly under ground** |
| moderate_s_11 | (75.14, 83.56), 4.93 x 5.47 | 0.384 | -0.452..2.074 | 137/279 |
| moderate_l_14 (+ river_01) | (116.16, 276.17), 16.77 x 16.09 | 15.445 | 14.062..20.422 | 2398/3158 |
| colony01_3rdparty04_01, scenario03_3rdparty04_01 | (125.33, 162.76), 6.86 x 5.41 | 5.298..5.302 | 3.349..12.347 | 222/384 |

**What this measures:** the `moderate_s_05` lake lies wholly under the island's ground, so the depth test hides it.
The engine draws it at the same height, so it is hidden in the game too. The open item above is closed by data:
it is not a viewer defect. The other lakes are partly clipped by their shores, because their polygons extend past
the basin.

**Rivers.** From the existing `RiverMesh.SurfaceReport` lines of last night's gate (113 islands that have rivers):
28,640 of 31,051 centre points (92.2 %) have the river above the ground, and 94.2 % are above the bed of their
own width. The islands with rivers mostly under ground are `campaign_moderate_pyrphorians01` (0/6 above, down to
-16.87), `colony03_3rdparty09_01` (0/3), `colony03_a01_04` (0/3), `colony03_a01_02` and `_mp` (23/72),
`benchmark_island` and `campaign_moderate_enemy01_01` (10/22), and `moderate_l_11` (4/7).

These centre points come from the viewer's flattened-spline river mesh, which includes every knot. The engine's
strip uses the knots only. Measuring the knot-only (engine) figure for those islands is open.

## Engine strip against the island's ground, every river island (2026-11-25)

`Dx12Viewer.ShippedInlandWater.ReportEngineStripAgainstGround` measures the strip the engine draws (`FUN_141e3fff0`:
the stored knots only, with no Bezier resampling). At each knot it compares the surface y with the island's
`.ctt` height pages, once at the knot and once at five points from the left to the right shore vertex (the bed
of its own width). It prints one summary line per island and one line per river with a knot below the ground.
It ran on all 113 river islands at 64x36 with `--no-props` (`%TEMP%\claude\strip-report`).

| mesh | points above the ground | above the bed of its own width |
|---|---|---|
| **engine strip (knots)** | **7,425 / 8,353 (88.9 %)**, 530 rivers | 7,573 / 8,353 (90.7 %) |
| old flattened-spline ribbon, same islands | 28,640 / 31,051 (92.2 %) | - |

The old ribbon's extra points between the knots sat higher than the knots on average, so it made rivers look less
buried than the strip the engine draws.

**11 rivers lie wholly under the ground.** Most are 2-3 knot rivers:
- `campaign_moderate_pyrphorians01` (down to -16.87);
- `colony01_m_07` and `colony01_m_07_river_01` (-3.11);
- `colony03_a01_04` (-2.05);
- `colony02_storyisland_01` (-2.03);
- `colony02_3rdparty10_01` (four rivers, -0.04 to -0.39);
- `colony03_3rdparty09_01` (-0.18);
- `colony01_c_01` (-0.012).

Islands with the lowest share of knots above the ground: `colony03_a01_02` (and `_mp`) 4/23, `colony01_m_07` 6/14,
`colony01_m_10` 5/11, `benchmark_island` and `campaign_moderate_enemy01_01` 4/7, and `moderate_l_12` 11/17 (one knot
at -17.88).

The engine draws these at the same y with the same depth test, so the hidden parts are hidden in the game too.
That is the shipped data, not a viewer defect.

**Fixed while measuring.** The shipped inland pass looked for its archive only through the props path, so with
`--no-props` it stood down without printing anything. It now uses the session's archive (`ShippedArchive`, set by
`ViewerSession`), and prints `NF-WATER-INLAND water.inland.source` if it can ever not be created.

## Gate 2: shipped inland pass + the engine's inland SSR chain (2026-11-26)

Build `%TEMP%\claude\build-gate2`, `tools/render-gate.ps1` at 320x180 with `--warmup 2`, so every island's SSR reads a
real previous frame. Output: `%TEMP%\claude\gates\render-ssr`.

- **Gate:** 301/301 islands exit 0 on DX12, 0 firstFail lines. Every world-size class (64-768) was rendered.
- **Inland water:** 115 islands built water: 530 river strips, 6 lakes and 205 flow clusters. All 115 logged their draw line.
- **SSR:** the chain (copy, trace, blur X, blur Y) ran on all 115 water islands and traced 536 inland meshes.
- **Null inputs:** only `cCloudBoxDense` (115; no preset names one). `cScreenReflectMap`/`NormalMap` are no longer
  null, and the lake-only flow-map false report is gone.
- **Expected printed gaps:** `cScreenReflectResFactor` (its settings source is NOT FOUND; 115 lines),
  `cInlandWaterHeightOffset` 0 (115), LakeType mapping (6).
