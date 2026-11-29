# Anno 1800 — the 4K Ultra gate on the build with animation enabled (2026-11-28)

Game: **Anno 1800** only. Command, unchanged from the gate's definition:

```
pwsh tools/annore/re/perf-gate.ps1 -Tag <tag>
# runs IslandViewer colony03_a01_01 at 3840x2160 --quality UltraHigh, warmup, 300 live-clock frames
# PASS when the mean is >= 100 fps
```

This records the gate on the **final build of the animation work** (skeletal playback enabled,
`ISLAND_MODEL_ANIM` default on), which the earlier `ANNO1800-PERF-4K-ULTRA-2026-11-28.md` (140.8–141.9,
pre-animation) does not.

## Runs

| tag | frames | mean | GPU | result |
|---|---:|---:|---:|---|
| `gate4k-round4b` | 421 | 136.4 | 6.14 ms | PASS |
| `gate4k-round6` | 421 | 135.4 | 6.15 ms | PASS |
| `gate-final-round8` | 421 | 141.3 | 6.03 ms | PASS |
| `gate-round10` | — | 150.5 | — | PASS |
| `gate-round12` | 421 | 151.9 | 5.58 ms | PASS |
| `gate-final-r20` | — | **148.6** | — | **PASS** |

Every run: 221–226 draw calls, 391k–394k triangles, GPU-bound (`record CPU 0.9–1.6 ms` against
`GPU 5.6–6.6 ms`); the water-ocean pass is the largest per-pass span. The machine is shared, so the spread
(two GPU viewers allowed concurrently) is expected; the floor across the session is **135.4 fps**, well
above the 100 fps target.

## Animation at the same settings (not the gate command, same device state)

| scene | resolution/preset | frames | mean |
|---|---|---:|---:|
| `moderate_3rdparty06_01`, animation on (412 draws) | 3840x2160 UltraHigh | 120 | **121.4** |
| `moderate_3rdparty06_01`, animation on | 1280x720 | 120 | 121.4 (GPU-bound, same) |

So enabling skeletal playback does not put the 4K Ultra frame rate at risk: the heavier island measures
121.4 fps with the palette upload active.

## Invalid run, kept for honesty

`gate4k-round4` read **81.2 fps** while two other agent viewers held GPU slots — GPU 10.18 ms against 6.0 for
the same scene and draw count. It was discarded, not reported as a regression, and the re-run after the GPU
freed gave 136.4 fps. The gate is only meaningful with the GPU contention rule obeyed.
