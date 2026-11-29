# Anno 1800 — the 4K / UltraHigh frame budget of `IslandViewer` (2026-11-28)

Game: **Anno 1800** only. Viewer: `src/IslandEditor.Viewer` Release build. Reference for "good": the
game itself on this machine reports **160 fps at 3840×2160 with the `UltraHigh` preset** for the same
island (user measurement, 2026-11-28). The gate adopted from it is **mean ≥ 100 fps**.

Island: `colony03_a01_01` (320×320 WS, the island §13.4 of `ANNO1800-19-PERFORMANCE.md` uses, 2,007
props). Camera: the viewer's own framing of the island (no `--pitch/--distance/--target` override).

## Commands

```
# one live-clock benchmark after the screenshot: 300 frames on the real scene clock, no present, no file written
IslandViewer --game 1800 colony03_a01_01 --screenshot out.png --size 3840x2160 --warmup 120 --quality UltraHigh
             (ISLAND_FRAME_BENCH=300)

# the same through the wrapper that holds a gpu-viewer-slot lock and prints the two measured lines
pwsh tools/annore/re/perf-run.ps1 -Island colony03_a01_01 -Size 3840x2160 -Warmup 120 -Bench 300 -Extra "--quality UltraHigh"

# the gate (exit 1 under -MinFps)
pwsh tools/annore/re/perf-gate.ps1
```

`FrameStats` (Rendering/FrameStats.cs) prints the interval/fps, the per-stage CPU record time and the
geometry counts; `GpuTimers` prints the per-pass GPU timeline from timestamp queries. Both were
already in the build; nothing was added to measure.

## Results

| run | size | preset | MSAA | mean fps | interval (mean/min/max) | GPU | water-ocean | record CPU |
|---|---|---|---:|---:|---|---:|---:|---:|
| default size | 1280×720 | engine.ini active preset | 2x | 114.3 | 8.7 / 3.5 / 271.7 ms | 3.57 ms | 2.18 ms | 4.99 ms |
| full HD | 1920×1080 | engine.ini active preset | 2x | 112.6 | 8.9 / 4.3 / 52.5 ms | 3.77 ms | 2.42 ms | 2.75 ms |
| 4K, the gate | 3840×2160 | UltraHigh | 2x (Anti-Aliasing index 1) | **140.8** | 7.1 / 6.8 / 7.5 ms | 6.15 ms | 3.84 ms | 0.81 ms |
| 4K, gate re-run | 3840×2160 | UltraHigh | 2x | **141.9** | 7.0 / 6.6 / 7.9 ms | 5.72 ms | 3.84 ms | 1.25 ms |
| 4K, A/B no MSAA | 3840×2160 | UltraHigh | Off | **166.8** | 6.0 / 5.4 / 7.2 ms | 5.05 ms | 3.05 ms | 0.81 ms |
| 4K, A/B diagnostic dry cull | 3840×2160 | UltraHigh | 2x | 138.6–146.5 | 7.2 / 6.4 / 8.0 ms | 5.45–5.89 ms | 3.25 ms | 1.22 ms |

The 4K Ultra GPU timeline (one 120-frame window, milliseconds per frame):

```
water-ocean 3.84 + opaque-terrain 0.58 + water-spectrum 0.44 + reflection-terrain 0.33 + water-prepare 0.32
+ opaque-props 0.18 + post-bloom-combine 0.14 + msaa-resolve 0.10 + eye-adaptation 0.09 + reflection-blur 0.05
+ sky 0.04 + scene-setup-clear 0.02 + decals 0.02 + the rest 0.00 = 6.15 ms over 21 marks
```

Geometry: **221 draws/frame** (69 instanced), 4,006 instances, 392,054 triangles at 4K (194 / 3,637 /
383,161 at 720p). The record CPU half of the marked region is 0.78–1.27 ms, so the frame is GPU-bound
by 5–7×.

MSAA 2x costs **1.1 ms** at 4K (GPU 6.15 → 5.05, water-ocean 3.84 → 3.05). The `UltraHigh` preset's
own `Anti-Aliasing` row is 1 (2x), and the same preset also carries `SMAA 1`, which this build does not
implement (`GameQualityPreset.Unapplied` prints it). The 166.8 fps without MSAA is the viewer's
parity-with-the-game number.

`ISLAND_WATER_DRYCULL=1` (the diagnostic arm that re-enables the gameplay `WorldManager/Water` mask
test) removes 0.59 ms of water GPU (3.84 → 3.25) but adds ~0.4 ms of CPU per frame and cuts wet patches
over shallow sea — the over-cull `ANNO1800-13-WATER.md` §A13.3 already records for that mask. Net rate
is flat, so it is not a win as it stands.

## Where the 4K frame goes, and what is not measured

- `water-ocean` (`WaterPass.Draw`, the shipped `psWaterFFT` / `vsWaterFFT` surface) is **62 %** of the
  4K frame. Nothing else exceeds 10 %.
- The engine's draw-count advantage is already closed: 221 viewer draws/frame against the engine's
  2,269–3,186 across *all* its passes (§3.7). The remaining difference is per-pixel work inside one
  pass, not submission.
- **Not measured:** the interactive window path (swap-chain `Present` every frame and the WPF overlay);
  every number above is the offscreen live-clock benchmark, which the viewer documents as its frame
  cost (`Dx12Viewer.RunFrameBenchmark`). The window's own present/overlay cost is additive and unmeasured.
- **Not measured:** other islands. Only `colony03_a01_01` was run; the all-island gate has not been
  run at 4K.
- **Not measured:** a GPU capture of the viewer's water pass against the game's. That comparison is
  what would attribute the remaining ~1.6 ms (the gap to the game's 160 fps) to a specific shader
  branch, and it needs one RenderDoc replay under `%TEMP%\gpu-replay.lock`.
