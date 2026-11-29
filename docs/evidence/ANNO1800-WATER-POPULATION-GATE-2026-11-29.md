# Anno 1800 — all-island render gate with the shipped ocean surface (2026-11-29)

Game: **Anno 1800**. Build: `src/IslandEditor.Viewer/bin/Release/net10.0-windows` after the shipped
`WaterFFT_TriStrip`/`TriList` surface, the every-island `cSkyRenderTarget`, and the
`cWaterRippleBumpMap` volume. One headless frame per shipped island, 320×180, `--no-props`,
`--no-event-log`; the same command `tools/render-gate.ps1` uses.

## Result

```
301/301 islands: exit 0, dx12 true, PNG written (pngBytes > 0)
0 failed
```

Report: `%TEMP%\shipped-surface-render-gate-sky\final-report.csv` (301 rows, 301 distinct stems).
The 91 rows written by the sequential gate and the 210 written by the two split workers were merged;
`stems = 301` from `islands.txt`, including `benchmark_island`.

Per-log verification across the final report:

| check | count |
|---|---:|
| logs containing `shipped  ocean surface: N patch(es)` | 301/301 |
| logs containing `shipped  sky cube` | 301/301 |
| logs containing `cWaterRippleBumpMap` | 301/301 (bind line in the ripple build, omission line in the earlier sky build) |
| logs containing `d3d12:201/538/646/708` | **0** |

## Build boundary and one retry

The first 91 rows were rendered by the sky-cube build before the rain-ripple volume landed; the ripple
is sampled only when rain is on, and the dry frames are the same. Rows 92–301 were rendered by the
ripple build, whose logs contain `cWaterRippleBumpMap <- ...rainsplash2_bump.dds 256x256x16 BC3_UNorm`.

Two workers plus another session's gate exhausted memory once:
`scenario03_storyisland_05` returned exit 4 with `DX12 UNAVAILABLE  E_OUTOFMEMORY` at queue creation
and no PNG. Retried alone with the same build: **exit 0**, 103,084 B PNG, 336 patches,
`cWaterRippleBumpMap` bound. The worker row was replaced with that result; `final-report.csv` is the
301/301 table above.

## Other gates

- World-size renders 64/128/192/256/320/384/768: **7/7** exit 0 with the shipped surface.
- Tests: **720/720** passed after the ripple change.
- Build: 0 warnings / 0 errors.

These are smoke/render gates; the A/B frame comparison is in
`ANNO1800-WATER-SHIPPED-SURFACE-2026-11-29.md` (80.0 % of pixels differ from the port, max 239).
