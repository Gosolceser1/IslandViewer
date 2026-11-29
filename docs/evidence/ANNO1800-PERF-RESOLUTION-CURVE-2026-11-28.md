# Anno 1800 — the viewer's resolution curve at `UltraHigh` (2026-11-28)

Game: **Anno 1800** only. Viewer: `src/IslandEditor.Viewer` Release build, island
`colony03_a01_01` (320×320 WS; 2,007 props), `--quality UltraHigh`, MSAA 2x (the preset's own
`Anti-Aliasing` row 1).

**Why this file exists.** The first file of the day (`ANNO1800-PERF-4K-ULTRA-2026-11-28.md`) reported
1280×720 and 1920×1080 from a `--warmup` window — the first 120 recorded frames after load — beside the
4K number from the live-clock benchmark. Those are two different measurements: the warm-up window carries
the start-up stalls (max interval 271.7 ms) and the two numbers are not comparable (720p read slower than
4K). The three rows below are all the same measurement, `ISLAND_FRAME_BENCH=300` after 120 warm-up frames,
so the curve is like-for-like. This file supersedes those two rows; the 4K row is unchanged within run
noise (140.8 → 138.8 fps on re-run).

## Command

```
IslandViewer --game 1800 colony03_a01_01 --screenshot out.png --size <W>x<H> --warmup 120 --quality UltraHigh
             (ISLAND_FRAME_BENCH=300)
# or: pwsh tools/annore/re/perf-run.ps1 -Island colony03_a01_01 -Size <W>x<H> -Warmup 120 -Bench 300 -Extra "--quality UltraHigh"
```

## Result — one live-clock benchmark at each size

| size | mean fps | interval mean | GPU timeline | water-ocean | water-spectrum | opaque-terrain | record CPU |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1280×720 | 289.9 | 3.4 ms | 2.55 ms | 1.66 ms | 0.22 ms | 0.30 ms | 0.60 ms |
| 1920×1080 | 230.2 | 4.3 ms | 3.35 ms | 2.20 ms | 0.28 ms | 0.39 ms | 0.66 ms |
| 3840×2160 | 140.8 | 7.1 ms | 6.18 ms | 3.86 ms | 0.44 ms | 0.58 ms | 0.81 ms |

The frame is GPU-bound at every size and the bound widens with resolution: at 720p GPU 2.55 vs CPU 0.60
(4×), at 4K 6.18 vs 0.81 (7.6×). The water surface is 65 % / 66 % / 62 % of the GPU timeline at the three
sizes, i.e. it is the limiting pass at all of them, not a 4K-only artefact.

## What the curve says about where to hunt

- **Pixel cost, not geometry or submission.** Between 1080p and 4K the pixel count rises 4× and the GPU
  timeline 1.84× (3.35 → 6.18 ms); the water pass 1.75× (2.20 → 3.86). The fixed part (~1.5 ms: spectrum,
  reflection, water-prepare, bloom, resolve) dominates below 1080p.
- **A resolution-only fix would be visible in this table.** Halving the water surface's render size would
  cut ~1.9 ms at 4K, but the engine renders it at the back-buffer size (the Water tier's `+0xf0` scales the
  *reflection* targets only; `ANNO1800-17-GRAPHICS-SETTINGS.md` §3.3). No such scale is implemented, and
  none may be invented without a shipped or exe value.
- **The next measurement to take is inside the pass**, not around it: a RenderDoc capture of
  `psWaterFFT` at 4K Ultra (one replay, `%TEMP%\gpu-replay.lock`) to see which branches the engine's
  compiled variant takes and whether the viewer's variant differs.
