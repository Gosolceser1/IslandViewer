# Engine architecture: performance work for both games

Game: 1800 + 117 (kept separate)   Topic: engine: architecture and performance
Status: current   Last verified: 2026-11-14 (measured this session)

This document is the plan for turning the viewer from "draws everything" into an engine
that holds a stable frame at island scale. It starts from measurements, not from a rewrite
wish, and every item names the shipped or decompiled evidence it rests on.

## 1. Measured baseline (this session, 3816x2000, props on, `ISLAND_FRAME_BENCH=120`)

| case | fps | interval | record CPU | where the time goes |
|---|---:|---:|---:|---|
| 1800 `campaign_moderate_player01_01`, default fit | 65.2 | 15.3 ms | 6.53 ms | props 5.84 |
| 1800 same, `--distance 234` (the user's camera) | **90.5** | **11.0 ms** | **4.86 ms** | props 4.37 |
| 117 `celtic_island_medium_01` | **24.4** | **40.9 ms** | **30.35 ms** | spectrum 26.5 |

Conclusion: **1800 is not the problem**; it has ~6 ms of GPU work and 5 ms of CPU encode at
4K. **117 is CPU-bound on its ocean spectrum** (93 % of the CPU frame before the first
optimisation, 87 % after). Any architecture work that does not address that first is
misplaced.

## 2. Separation rule (binding)

Two engine implementations, one shared substrate.

- **Shared only where the shipped data proves it is the same**: RDA container, FileDB reader,
  `.rd3d`/`.ctm`/`.ctt`/`.dds` formats, the DX12 device/RHI, the archive-backed data source,
  the camera math, the window/input layer.
- **Per game, chosen once per session by `Rendering/RenderPath.cs`**: sky model, haze, water
  reflected sky, ocean spectrum, shipped-effect prop paths, and now shadow mode, cluster
  system and LOD policy.
- A per-game branch must be **impossible** to run in the other game: `RenderPath.Require`
  throws on a mismatch, and the session prints one banner naming the path and every
  subsystem it turned on or off.
- No 1800 value, offset or technique is carried into 117 without 117's own bytes confirming
  it, and vice versa.

## 3. Bottlenecks, ranked by measured impact

| # | item | evidence | measured/expected effect |
|---|---|---|---|
| 1 | **117 ocean spectrum on the CPU** | `frame.stats`: ifft 14.28 + upload 5.91 + gradient 3.29 + Ht 3.02 = 26.5 of 30.35 ms | the whole 117 gap; GPU port in progress, equality-gated against the CPU field |
| 2 | **GPU pass timings** | `frame.gpu` (docs/process/GPU-PASS-TIMINGS.md): 20 spans from 21 timestamp marks, resolved per frame slot; the GPU sum plus the CPU record time equals the interval | landed; the tables rank the water first on both games and show 117 is CPU-bound |
| 3 | **Distance clusters absent** | our own log: `_fusedprop` cluster meshes not built; engine pipeline recovered (octree 16 m, `FUN_141d11110`, decision `FUN_141d136d0`, ≤20 builds/walk, `DClusterCacheSizeFactor × 50 MiB` FIFO, 8-byte vertices, 64x64 atlas tiles, 12-byte material elements cap `0x4000`) | 1800 headroom: fewer draws for the 19k-prop islands; not needed for today's 90 fps but required at 4K with the whole island and for larger worlds |
| 4 | **Shadow mode is 1 partition, engine ships 4** | engine: settings+0x110=6 → manager+0x1ec, SDSM 3-cascade chain, split `n·(f/n)^((i+1)/N)`, overlap 1.1, `cLastFrameBlend` 0.9·sat(…) | quality first (cascade acne/range), and it costs GPU time, so it follows 1-3 |
| 5 | **Terrain levels hard-switch** | engine `cTrnFading` rule (`FUN_141da6940`, 300-frame fade) | LOD pops when zooming; props already fade (`PropFadeState`) |
| 6 | **Per-object cull formula to verify** | engine `D=(1+0.1·h/65535)·d²−|ext|²`, cull `D>OV²`, fade `0.8·OV²..OV²`, min-size `540·size/(√D·tan 0.375)` vs `MinimumObjectSizeInPixels` (6 at Q4) | our `PropCuller` has the inputs but the log printed minpx 18 against a tier table of 6 — a mismatch to resolve |

## 4. Workstreams and gates

1. **GPU timestamps per pass** — **done**: `frame.gpu` prints 20 spans per window and at exit,
   `ISLAND_GPU_TIMERS=0` disables it, pixels are unchanged. Tables and method:
   `docs/process/GPU-PASS-TIMINGS.md`.
2. **117 spectrum on the GPU** — equality against the CPU field, then fps.
3. **1800 distance clusters** — per-band draw-call measurement, identical pixels inside
   `ClusterStartDistance`, changed band reported.
4. **Shadow mode 4** — after 1-3, gated on the engine's split formula and a frame-time budget.
5. **Terrain `cTrnFading`** — needs the shader's read of `cTrnFading` traced first (NOT FOUND
   in the current notes).
6. **Cull formula audit** — resolve the min-size mismatch with the engine's formula.

## 5. Rules for this work

- Measure before and after, on the same camera and size, with `ISLAND_FRAME_BENCH`.
- A change that cannot show its effect in the numbers or the pixels is not landed.
- No arbitrary caps, no "fast enough" quality drops, no hidden LOD bias.
- Anything the source analysis has not recovered is printed as `RenderOmission`, not filled.
- The population gates stay: 301 islands (1800) and 145 (117) must still load and render.
