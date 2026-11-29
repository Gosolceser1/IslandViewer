# Anno 1800 — all-island render gate after the one-Map per-call upload (2026-11-29)

Build: `src/IslandEditor.Viewer/bin/Release/net10.0-windows` after
`ANNO1800-WATER-PER-CALL-UPLOAD-2026-11-29`: the shipped `WaterFFT_TriStrip`/`TriList` surface, every-island
`cSkyRenderTarget`, the shipped `cWaterRippleBumpMap` volume, and one `Map`/`Unmap` for all per-call blocks
instead of one per patch.

## Result

```
301/301 islands: exit 0, dx12 true, PNG written (pngBytes > 0)
0 failed
```

Report: `%TEMP%\shipped-surface-render-gate-opt\final-report.csv` (301 rows, 301 distinct stems).
Split into two 151/150 island workers, 320×180, `--no-props`, `--no-event-log`.

Per-log verification across the report:

| check | count |
|---|---:|
| `shipped  ocean surface: N patch(es)` | 301/301 |
| `shipped  sky cube` | 301/301 |
| `cWaterRippleBumpMap` | 301/301 |
| `d3d12:201/538/646/708` | **0** |

## Relationship to the previous gate

`ANNO1800-WATER-POPULATION-GATE-2026-11-29.md` is the same 301 islands on the pre-optimization build
(including one `E_OUTOFMEMORY` retry). This run is the post-optimization build; on
`campaign_moderate_pyrphorians01` the frame is byte-identical (SHA-256
`64AF1011165B21BC4C05CF5499534CC599A736E0CA6F44BE26D2C3937DD7813D`), so the gate outcome must match,
and does: **301/301, 0 failed**.

The optimized frame at 960×540 records 61.65 ms CPU/frame (16.4 fps) against 77.31 ms (13.0 fps)
before, with the same pixels. Details: `ANNO1800-WATER-PER-CALL-UPLOAD-2026-11-29.md`.
