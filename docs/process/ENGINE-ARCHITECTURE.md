# Engine architecture: performance work for both games

Game: both        Topic: engine:
Status: current
Last verified: 2026-11-28 (§6-§9 measured; §1-§4 measured 2026-11-14)
Supersedes: -        Superseded by: -
This document is the plan for turning the viewer from "draws everything" into an engine
that holds a stable frame at island scale. It starts from measurements, not from a rewrite
wish, and every item names the shipped or decompiled evidence it rests on.

Read §6 before adding any feature: every new system (sequences, particles, sound, lights, cloth) must keep
the viewer at game speed (~160 fps at 4K UltraHigh on this machine) and lands with a before/after row in §8.
What the **engine** does for performance is knowledge in `docs/anno1800/ANNO1800-19-PERFORMANCE.md`; this
document never repeats an engine finding, it points to it.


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

## 6. Rules for every new feature (2026-11-28)

1. **Measure before and after.** Every feature lands with the per-stage CPU table and per-pass GPU table
   (§7) on a heavy island (`colony01_c_01`) before and after, several runs, min and median (the machine is
   shared and noisy). No "it feels fast".
2. **Do the engine's work at the engine's frequency.** Per frame only what the engine does per frame;
   per load, per state change or per edit everything else. Static props never move: their world matrices
   and cull spheres are built once (`Dx12Viewer.Props.cs` `PropWorld` / `PropCullSphere`).
3. **Reject before you work.** Cull (frustum, distance, LOD, off-screen groups) before any per-object
   animation, particle, sequence or sound work. The engine's own ladders and view distances decide, read
   from data (`ANNO1800-19` §6).
4. **Keep lists per kind.** Never walk all instances to find a few (the decal pass walked 162,186
   instances for a handful of decals; now `ShippedDecalIndices`).
5. **Never read mapped upload memory.** No `|=`, `+=` or reads on a mapped upload/readback pointer
   inside per-item code. Build in normal memory, copy once. (Waterfall volume lines: 2.94 → 0.10 ms.)
6. **No GPU waits in the frame loop.** No fence wait per item, no descriptor-table rewrite per frame.
   Write descriptor tables once and rewrite only when the resource behind them changes (2 ms saved;
   the same mistake caused the flat river). Transient uploads use a ring, like the engine's
   `CDynamicResourcePool12` (`ANNO1800-19` §16.7).
7. **Follow the game's quality gates.** Implement the engine's tier switches (ocean grid 32/64/128,
   reflection off at Water 0, SSR only at Water 2, LOD floor per Object tier) instead of always running the
   most expensive path (`ANNO1800-17` §3).
8. **Few, big GPU submissions.** Instance by (mesh, material); one draw per object is a defect.
9. **Thread only what profiles as heavy.** Measure, then cache, then parallelise. Parallel draw-list
   recording was measured as useless at 299 draws per frame; the CPU cost was the per-object loop.
10. **Diagnostics are off by default.** `--debug-device` costs ~30 ms per frame; never measure fps with
    it on. Every diagnostic is opt-in and labelled (`AGENTS.md` → "Logging and diagnostics").
11. **Compare like with like.** Compare against the game in the interactive window, frame cap off
    (default, the engine has no limiter), V-Sync as in `engine.ini`. `ISLAND_FRAME_BENCH` waits on the
    fence every frame and never presents: it measures CPU + GPU back to back, not presented fps.

## 7. How to measure

- **CPU stages:** every frame stage is timed with `FrameStats.Stage("name")`
  (`src/IslandEditor.Rendering/FrameStats.cs`); nested stages report only their own time and the
  untimed remainder is printed as `other` (0.01 ms on 2026-11-28). A new feature adds its own stage.
- **GPU passes:** `src/IslandEditor.Rendering/GpuTimers.cs`, per pass.
- **Benchmark:** `ISLAND_FRAME_BENCH=300`, headless, 3840x2400, no `--debug-device`, run through
  `python -I tools\run_limited.py`, holding a GPU viewer slot lock (`AGENTS.md`). Read only your own run's
  log (match the session id).
- **Load time:** the run's `report.md` §2 "Load timeline" under
  `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`; stages use `Log.Time("stage")`.
- **Profiling inside a stage:** `dotnet-trace` over the benchmark frames; cumulative section timers
  measured against a run without them.
- **Proof that a speed change did not change the picture:** byte-identical screenshot (`cmp`) against
  the baseline.

## 8. Measured cost map (2026-11-28, `colony01_c_01`, 3840x2400, UltraHigh)

| area | before | after | change | where |
|---|---:|---:|---|---|
| props per-instance loop (CPU) | 10.43 ms median | 7.92 ms | cached world matrices + cull spheres | `Dx12Viewer.Props.cs` |
| waterfall volume lines (CPU) | 2.94 ms | 0.10 ms | no reads of mapped upload memory | `Dx12Viewer` waterfall volume lines |
| decal walk (CPU) | 1.18 ms | 0.03 ms | cached decal index list | `ShippedDecalIndices` |
| descriptor rewrites (CPU) | 6.2 ms | 4.4 ms | fixed table sets, no per-frame rewrite | inland/water-effects tables |
| `--debug-device` | +~30 ms | — | validation runs only | §6 rule 10 |
| ocean (GPU) | 5.5 ms | open | biggest GPU pass; compute-queue use by the engine still to capture | `ANNO1800-19` §16, capture pending |
| opaque terrain / terrain reflection (GPU) | 2.7 / 2.1 ms | open | | |

Interactive window after these: 132 fps on a waterfall view of `campaign_colony01_prologue`, 51–83 fps on
`colony02_3rdparty10_01` (both UltraHigh, user-reported title bar).

## 9. Open performance work (pick from the top)

1. Props loop, remaining 5–8 ms: mesh array at load instead of a per-frame dictionary lookup; spatial
   groups of static instances rejected before per-instance tests.
2. Load time (~38 s on `colony02_3rdparty10_01`, single thread): profile and parallelise independent
   stages; engine loads through its job pool (`ANNO1800-19` §2).
3. Ocean GPU cost: capture whether the engine runs the ocean FFT / GPU prop cull on its compute queue
   (`ANNO1800-19` §16; the engine creates DIRECT+COMPUTE+COPY queues and routes COMPUTE lists to queue 1).
4. GPU prop culler (`PropGPUCull_Input`, `prop_culler.fx`) instead of the CPU cull.
5. Each new system (sequences, particles, sound, lights, cloth) gets its own `FrameStats` stage and a
   before/after row in §8 when it lands.
