# Performance baseline — Anno 1800 and Anno 117 viewers, 2026-11-14

Game: 1800 / 117        Topic: audit
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -

First measurement of the **per-frame** cost of the viewer for both games, taken before changing the
architecture. Everything below was produced by the viewer itself (no debugger, no capture replay):
`ISLAND_FRAME_BENCH=200`, `--screenshot`, `--size 1280x720`, Release build, on

```
Anno 1800              C:\Program Files (x86)\Steam\steamapps\common\Anno 1800   (moderate_l_01, 384 WS)
Anno 117 - Pax Romana  C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana   (celtic_island_large_01)
```

`FrameStats` (`src/IslandEditor.Viewer/Rendering/FrameStats.cs`) reports the interval between frames
and the CPU time of the frame's named stages; the run summary reports the load stages; `memory` lines
report private / managed / working set. The engine side of the comparison is
`docs/anno1800/engine/PERFORMANCE.md` (Anno 1800, verified against `Anno1800.exe`).

---

## 0. Short answer

| game | interval | record CPU | dominant CPU cost | where it goes |
|---|---:|---:|---|---|
| Anno 1800 | **13.4 ms** (74.4 fps) | 7.34 ms (55 %) | **6.19 ms props** (84 % of CPU) | one `DrawIndexedInstanced(…, 1, …)` per prop instance + per-instance root constants |
| Anno 117 | **24.0 ms** (41.7 fps) | 15.11 ms (63 %) | **12.54 ms ocean** (83 % of CPU) | the **CPU** 117 ocean chain: `ifft 5.23 + upload 4.16 + gradient 2.01 + Ht 1.14` |

So the two games are slow for **two different reasons**, and neither is "the GPU cannot draw it":
1800 is CPU-bound on draw submission, 117 is CPU-bound on a water simulation that the engine runs on
the GPU. That is exactly why the two renderers must be separate.

Load time and memory (both games, same runs):

| game | wall | largest load stages | memory at `init.tint` |
|---|---:|---|---|
| Anno 1800 | ~24 s (`moderate_l_01`) / 62 s on the largest island (`colony01_c_01`, ENGINE-PERFORMANCE §0) | `load.terrain` 6.3 s, `terrain.ambient` 2.3 s, `tint.total` 1.8 s, `load.archives` 2.8 s | 8.3–13.3 GiB working set (ENGINE-PERFORMANCE §0) |
| Anno 117 | **33.2 s** | `load.terrain` 8.9 s, `init.tint` 4.2 s, `init.props` 4.0 s, `init.propgeometry` 3.5 s, `load.tint` 3.4 s, `load.scene` 2.8 s, `terrain.meshpages` 2.3 s, `terrain.materials` 2.2 s, `load.archives` 2.1 s | private **7.5 GiB**, managed heap 3.8 GiB, working set 3.3 GiB |

---

## 1. Anno 1800 — the frame is dominated by prop submission

`moderate_l_01` (384×384 WS), 200 benchmark frames, 1280×720:

```
200 benchmark frame(s): 201 frame(s) at 74.4 fps (interval 13.4 ms mean, 10.6 min, 21.1 max);
record CPU 7.34 ms/frame (55 % of the interval) =
  pass.opaque.props 6.19 + pass.setup.terrain-bake 0.08 + pass.post.bloom-combine 0.03
  + pass.setup.shadow 0.01 + pass.opaque.terrain 0.01 + … + other 1.02
```

`pass.opaque.props` is 84 % of the CPU time and 46 % of the whole frame interval. The cause is
structural, not tuning: `Dx12Viewer.Props.cs:1230` issues `DrawIndexedInstanced(indexCount, 1, 0, 0, 0)`
**once per instance** and writes the instance's constants with `SetGraphicsRoot32BitConstants` at
`:1068` before each draw. The engine merges instances by **(mesh, material id)**
(`rd3d::OptimizeProps 0x141df4470`, ENGINE-PERFORMANCE §6.1) and submits the dense groups through
`ExecuteIndirect` from a GPU culler (146–190 indirect calls carrying 35,141–84,378 instances,
§6.3). The honest ceiling for pure instancing is ~2× draw count (the engine itself still issues
2,033–2,448 single-instance draws), but it removes the **per-instance CPU constant write**, which is
what the 6.19 ms actually is.

Acceptance for the fix: same island, same camera, frame **bit-identical**; `pass.opaque.props`
below 1.5 ms/frame; the per-frame draw count printed and compared before/after.

## 2. Anno 117 — the frame is dominated by the CPU ocean chain

`celtic_island_large_01`, 200 benchmark frames, 1280×720:

```
200 benchmark frame(s): 201 frame(s) at 41.7 fps (interval 24.0 ms mean, 19.3 min, 105.4 max);
record CPU 15.11 ms/frame (63 % of the interval) =
  ocean117.ifft 5.23 + ocean117.upload 4.16 + ocean117.gradient 2.01 + pass.opaque.props 1.22
  + ocean117.Ht 1.14 + … + other 1.24
```

The four `ocean117.*` stages are **12.54 ms of CPU per frame** (83 % of the CPU time, 52 % of the
interval) doing work the engine does on the GPU: its ocean is a compute FFT chain
(`ocean_simulation.fx`, `WATER-FFT-PORT.md`). `ocean117.upload` alone is 4.16 ms — that is the CPU
copying a freshly simulated field to the GPU every frame.

The 117 prop pass is small here (1.22 ms) because the island places far fewer props than
`moderate_l_01`; the water cost is unconditional and is the first thing to move.

Acceptance for the fix: the spectrum/ifft runs as compute dispatches on the GPU, the per-frame upload
disappears (one-time resource creation), `ocean117.*` CPU stages below 0.5 ms/frame, the water surface
compared pixel-wise against the current CPU result at a fixed `--scene-time` (must match within the
floating-point tolerance the shipped shader implies, and the tolerance printed).

Resolved 2026-11-14: `docs/audit/OCEAN117-GPU-2026-11-14.md` — the four `ocean117.*` CPU stages
(20.32 ms/frame in that run pair) become one `ocean117.gpu` recording stage at 0.03 ms/frame with
0.84 ms of GPU work; the CPU→GPU upload is gone; the water surface differs at 1 of 921,600 pixels
above sum |dRGB| 3 (max 5) at `--scene-time 12.5`, and the maps agree to one half ULP. Both arms were
measured in one binary with `ISLAND_OCEAN117_CPU=1` selecting the CPU transcription.

## 3. Load and memory — the same structural cause in both games

The viewer builds the **whole island** on the CPU before the first frame
(`Terrain.Build()` → all mesh pages, all height pages, all vertex colours) and keeps every
intermediate. The engine never does this: it streams pages, keeps them **compressed** (80 MiB budget
over compressed payload, `0x14f993842`), and synthesises normals on the GPU
(ENGINE-PERFORMANCE §0, §3, §4).

Measured 117 load stages that have no engine equivalent (33.2 s wall):

```
load.terrain 8875 ms · init.tint 4192 ms · init.props 3986 ms · init.propgeometry 3547 ms
load.tint 3373 ms · load.scene 2815 ms · terrain.meshpages 2280 ms · terrain.materials 2217 ms
load.archives 2099 ms · tint.decode+draw 1649 ms · terrain.heightsources 1619 ms · load.props 1614 ms
```

`init.*` is the device/pipeline upload side; `init.tint` (4.2 s) and `load.tint` (3.4 s) are the
**12288² RGBA8 whole-island tint atlas** (576 MiB CPU + 576 MiB GPU) that the engine replaces with the
shipped page set (`TERRAIN-BAKE`/`TintMapLevels`, 149 MB of BC1 on the sample island). The 2,804 MiB
of float height fields (`SynthesizeAll`) and the 1.67 M-vertex whole-island colouring are the 1800
counterparts (§0 of the engine doc).

Order of work (unchanged from ENGINE-PERFORMANCE §11, now with 117 measured too):

1. **117 ocean on the GPU** — biggest single frame-time win, self-contained (one subsystem).
2. **1800 prop batching by (mesh, material)** — biggest single 1800 frame-time win, self-contained.
3. **Per-page terrain build + streamed residency** (both games) — the load time and the 7–13 GiB.
4. **Tint as streamed pages** (both games) — 4–8 s of load and 1.1 GiB.
5. **GPU timing (timestamp queries) + per-frame draw counters** — so every later step is measured,
   and a regression cannot hide (the engine measures frame/wait-for-GPU/CPU time, §7).

## 4. What is not measured yet (and is the next instrumentation)

| item | why it is missing | next step |
|---|---|---|
| **GPU time per frame** | the viewer has no timestamp query pair; only the CPU side and the fence waits are visible | add two D3D12 timestamp queries per frame (start/end), read one frame late, print `frame <i>: CPU x ms, GPU y ms, wait z ms` — the engine's three rows (§7.1) |
| per-frame **draw count / instances / triangles** | nothing counts them; the code has ≥ 30 draw sites | one `FrameStats.Draws(...)` at each site, printed with the frame line |
| 117 **pass structure** | 117 is drawn with 1800's forward path today, so "117 frame time" is not yet a 117 renderer property | `docs/anno117/ENGINE-117-RENDER-CORE.md` (Ghidra, in progress) |
| 1800 **indirect layout** | needed to copy the engine's cull/submit path | `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` (Ghidra, in progress) |

## 5. Reproduce

```
# Anno 1800
IslandViewer --game 1800 moderate_l_01 --screenshot %TEMP%\b1800.png --size 1280x720
  with ISLAND_FRAME_BENCH=200

# Anno 117
IslandViewer --game 117 celtic_island_large_01 --screenshot %TEMP%\b117.png --size 1280x720
  with ISLAND_FRAME_BENCH=200

# the frame line is in %LOCALAPPDATA%\IslandEditor\log\IslandViewer_*.log, key "frame.stats"
```

---

## 6. Update 2026-11-14 23:25 — both measured hot spots have landed

Two changes have since been measured on the real tree; the numbers above are the *before* state.

| change | evidence |
|---|---|
| **117 ocean on the GPU** (14 compute dispatches, `Shaders/Ocean117.hlsl`) | `ocean117.*` CPU 15.12 → **0.03 ms**; frame 22.0 → **8.7 ms (115 fps)** at 1280×720; water identical (0 px above Σ\|ΔRGB\| 3, max 2). Details: `docs/audit/OCEAN117-GPU-2026-11-14.md`. One island, one size — the population gate is open. |
| **1800 distance clusters** (`Rendering/Clusters`, landed by the concurrent work) | props CPU 3.98 → **1.53 ms**; draws/frame 722 → **43**; frame 13.4 → **6.4 ms (155.5 fps)** at 1280×720 with `pass.opaque.clusters 0.06 ms`; geometry 43 draw(s), 630,740 triangles |

> Note (01:03): the 1800 row is the **cluster-on** state. The cluster task's current code defaults the
> pass off (its atlas look is not yet equal; `ISLAND_DCLUSTER=1` enables it), so a default 1800 run on
> the settled tree draws 722 and reads 13.0 ms, while `ISLAND_DCLUSTER=1` restores 43 draws / 8.0 ms.
> Both states are measured in §7.

What is still the objective's gap:

1. **117 has no renderer of its own yet** — it is still drawn with 1800's forward path. The contract for its own frame is `docs/anno117/ENGINE-117-RENDER-CORE.md` (byte-array pass list, MT_* slots, tiled/clustered deferred resolve, hi-Z, model culling, mesh-cluster streaming).
2. **Streaming and residency**: 1800 load 16.9 s (terrain 6.3 s, ambient 2.1 s, tint 2.0 s), 117 33 s; the whole-island CPU build and the 12288² tint atlas are unchanged. Contract: `docs/anno1800/ANNO1800-16-RENDERER-CORE.md` §1–§3.
3. **GPU timing** is measured now (one timestamp mark table per frame, `docs/process/GPU-PASS-TIMINGS.md`); the CPU/GPU split and per-pass draws are in §7.
4. The all-island population gates have not been re-run for any of these changes.

---

## 7. Update 2026-11-14 23:35 — the GPU half is measured, per pass and per frame

The per-pass GPU timestamps landed in the concurrent task (`docs/process/GPU-PASS-TIMINGS.md`: 21
`D3D12_QUERY_TYPE_TIMESTAMP` marks per frame, one readback buffer per frame slot, resolved in the
frame's own command list and read one slot late). This change puts the same frame total, the implied
bound and the per-pass draw counts on the existing `frame` line, so CPU time, GPU time and geometry
are one measurement of one window. GPU totals below are the `frame` line's `GPU` field; the
per-pass GPU spans are on the adjacent `gpu` line and agree with it (81 frames in the bench window).

Release, RTX 4090, `ISLAND_FRAME_BENCH=200`, `--screenshot`, `--size 1280x720`, bench window
(second report, 81 frames after the 120-frame first window):

```
1800  moderate_l_01
frame  200 benchmark frame(s): 201 frame(s) at 160.0 fps (interval 6.3 ms mean, 5.6 min, 7.1 max);
  record CPU 1.97 ms/frame (32 % of the interval); GPU 4.07 ms/frame over 81 frame(s) (65 % of the
  interval); implied bound GPU (record CPU 1.97 < GPU 4.07 ms) = pass.opaque.props 1.39 ms / 25 draw(s)
  + pass.opaque.clusters 0.05 ms + ... + other 0.48  (per frame, ms); geometry 43 draw(s)/frame
gpu    200 benchmark frame(s): 4.07 ms/frame = water-ocean 1.99 + opaque-props 0.89 + water-spectrum 0.48
  + opaque-terrain 0.33 + reflection-terrain 0.22 + ... + sum 4.07   (21 marks)

117  celtic_island_large_01
frame  200 benchmark frame(s): 201 frame(s) at 179.7 fps (interval 5.6 ms mean, 4.2 min, 9.1 max);
  record CPU 2.28 ms/frame (41 % of the interval); GPU 3.02 ms/frame over 81 frame(s) (54 % of the
  interval); implied bound GPU (record CPU 2.28 < GPU 3.02 ms) = pass.opaque.props 1.32 ms / 156 draw(s)
  + pass.setup.terrain-bake 0.06 ms + ocean117.gpu 0.04 ms + ... + other 0.80  (per frame, ms);
  geometry 192 draw(s)/frame
gpu    200 benchmark frame(s): 3.02 ms/frame = water-ocean 1.26 + water-spectrum 0.88 + opaque-terrain
  0.34 + reflection-terrain 0.16 + haze-aerial 0.12 + opaque-props 0.11 + ... + sum 3.02   (21 marks)
```

**The split.** 1800's 6.3 ms frame is 1.97 ms of CPU recording and 4.07 ms on the GPU timeline: the
longer leg is the GPU, and 1.99 of those 4.07 ms is the ocean surface. 117's 5.6 ms frame is 2.28 CPU
and 3.02 GPU: the legs are closer, but the GPU is still longer and its largest pass is again the ocean
(1.26 water + 0.88 spectrum upload). Record CPU + GPU ≈ interval in both rows (6.04 vs 6.3;
5.30 vs 5.6), which is the check that the two numbers are on the same frame.

**Per-pass draws.** The same counter the `geometry` total uses is sampled around each pass
(`FrameStats.Draws` delta), so a pass is measured on both axes: 1800 `pass.opaque.props 1.39 ms /
25 draw(s)` and `pass.opaque.terrain 0.00 ms / 9 draw(s)` of the 43 total (the other 9 are the
reflection pass, which is not a technique-set pass); 117 `pass.opaque.props 1.32 ms / 156 draw(s)` and
`pass.opaque.terrain 0.00 ms / 16 draw(s)` of the 192 total.

**The cluster state changed under the measurement.** The §6 "6.4 ms / 43 draws" row is the
cluster-active state, reproduced at 23:30 with `pass.opaque.props 25 draw(s)`. The concurrent
`Rendering/Clusters` task then changed the pass, and its 00:00 save turned it **off by default** (the
run says `RenderOmission  distance clusters are OFF by default: the pass replaces every prop beyond
ClusterStartDistance with a merged cluster mesh, and its look is not yet equal to the per-instance
path … Set ISLAND_DCLUSTER=1 to enable the pass`), so the default 1800 path draws every prop
per-instance again. The same command reads:

| time | cluster pass | draws/frame | props pass | record CPU | GPU | interval |
|---|---|---:|---:|---:|---:|---:|
| 23:30 | on (default then) | **43** | 25 | 1.97 | 4.07 | 6.3 |
| 01:05 | on (`ISLAND_DCLUSTER=1`) | **43** | 25 | 2.63 | 4.06 | 8.0 |
| 01:03 | off (settled default) | 722 | 704 | 7.70 | 3.57 | 13.3 |
| 01:05 | off (settled default) | 722 | 704 | 6.60 | 3.48 | 13.0 |
| 00:03 | off (PSO `E_INVALIDARG` in a binary built mid-save) | 722 | 704 | 5.28 | 4.14 | 10.0 |

The per-pass counter reported each change exactly (props 25 ↔ 704) while the GPU number held its
state (4.06–4.07 with clusters, 3.48–3.57 without): the instrumentation is measuring the tree, not
itself. **The default 1800 draw count on the settled tree is 722, not 43**; §6's 43 is the
cluster-on state (`ISLAND_DCLUSTER=1` on the current tree).

**Settled tree, canonical lines (01:03–01:07, tree quiet).** 200-frame bench, final binary:

```
1800 default, clusters off (01:05):
frame 200 benchmark frame(s): 201 frame(s) at 77.0 fps (interval 13.0 ms mean, 7.8 min, 106.8 max);
  record CPU 6.60 ms/frame (51 % of the interval); GPU 3.48 ms/frame over 81 frame(s) (27 % of the
  interval); implied bound CPU (record CPU 6.60 >= GPU 3.48 ms) = pass.opaque.props 5.67 ms /
  704 draw(s) + pass.setup.terrain-bake 0.05 ms + pass.post.bloom-combine 0.03 ms +
  pass.opaque.terrain 0.01 ms / 9 draw(s) + … + other 0.84  (per frame, ms);
  geometry 722 draw(s)/frame (44 instanced), 11,459 instance(s), 874,322 triangle(s)

1800 ISLAND_DCLUSTER=1, clusters on (01:05):
frame 200 benchmark frame(s): 201 frame(s) at 125.1 fps (interval 8.0 ms mean, 5.9 min, 23.0 max);
  record CPU 2.63 ms/frame (33 % of the interval); GPU 4.06 ms/frame over 81 frame(s) (51 % of the
  interval); implied bound GPU (record CPU 2.63 < GPU 4.06 ms) = pass.opaque.props 1.83 ms /
  25 draw(s) + pass.opaque.clusters 0.13 ms + pass.setup.terrain-bake 0.05 ms +
  pass.post.bloom-combine 0.02 ms + pass.opaque.terrain 0.00 ms / 9 draw(s) + … + other 0.58
  (per frame, ms); geometry 43 draw(s)/frame (0 instanced), 630,740 triangle(s)

117 default (01:07):
frame 200 benchmark frame(s): 201 frame(s) at 228.2 fps (interval 4.4 ms mean, 3.9 min, 5.4 max);
  record CPU 1.45 ms/frame (33 % of the interval); GPU 2.67 ms/frame over 81 frame(s) (61 % of the
  interval); implied bound GPU (record CPU 1.45 < GPU 2.67 ms) = pass.opaque.props 0.91 ms /
  156 draw(s) + pass.setup.terrain-bake 0.04 ms + ocean117.gpu 0.02 ms + pass.post.bloom-combine
  0.01 ms + sky117.sky 0.00 ms + haze117.aerial 0.00 ms + pass.opaque.terrain 0.00 ms /
  16 draw(s) + … + other 0.45  (per frame, ms); geometry 192 draw(s)/frame (0 instanced),
  1,100,811 triangle(s)
```

The 117 GPU table for that state (01:04, same build): `water-ocean 1.11 + water-spectrum 0.82 +
opaque-terrain 0.31 + reflection-terrain 0.15 + haze-aerial 0.12 + … = 2.66` — the ocean is still the
largest pass, and the 117 frame is GPU-bound (GPU 2.67 vs CPU 1.45), the opposite of the old CPU
ocean chain.

**Stability and contention.** Same-state back-to-back: 1800 clusters off GPU **3.57 / 3.48 ms**
(interval 13.3 / 13.0); clusters on **4.06 / 4.24 ms** at 01:05 against 4.07 at 23:30; 117
**2.66 / 2.66 / 2.67 ms** (interval 4.6 / 4.6 / 4.4). Under load the same GPU number rises — 4.14
with three viewers starting, 7.11 with another viewer rendering 1280×720 — and returns when they
stop, which is real GPU contention, not instrument spread. The pre-change binary (timestamps present,
but no `frame`-line GPU field) read 1800 GPU 4.25 / interval 6.6 / CPU 2.17 and 117 GPU 2.76 /
interval 6.8 / CPU 3.12.

**Plausibility.** `record CPU + GPU` covers 10.1 of the 13.0 ms in the default 1800 row (that window
had one 106.8 ms stall, which inflates the mean), 6.7 of 8.0 with clusters on, and 4.1 of 4.4 on 117;
the remainder is the fence wait, submit and per-frame setup the loop adds. In every row the GPU number
is below the interval, and the implied bound matches the longer leg.

**Not verified here.** `RunInteractive` and `RunWpf` were not launched (they need a window; this
session is headless). Both call the same `RecordFrame` → `FrameStats`/`GpuTimers` path the benchmark
exercises, and the exit report prints the same line. The draw count is the existing geometry counter,
so passes whose draw site does not call `CountIndexedDraw`/`CountVertexDraw` (shadow, water, post,
sky) show no draw count rather than a false 0; the cluster pass counts its draws on its own
`_clusterDraws` line. The timestamp-heap-failure omission was not forced (the device supports
timestamps); its arm is `GpuTimers.Create`'s catch, which prints `RenderOmission  gpu timing: …` and
keeps the CPU line.

---

## 9. Update 2026-11-15 — the 1800 terrain load is per page, not whole-island

§3's statement that `Terrain.Build()` synthesises and keeps every height page is superseded. Each
decoded mesh page now resolves its own vertices against the shipped height pages that cover them,
assigns Y, the `csComputeNormalMap` normal and the material colour, and drops each synthesized field;
`SynthesizeAll()` is no longer on the load path (the `.ctt` vs `CoarseHeightMap` report is
`--height-agreement`). The merged mesh and the frame are unchanged: the 1280×720
`--no-props --no-water` PNG is bit-identical on 128, 384 and 768 WS islands (SHA-256 in the new doc).

Measured on `colony01_c_01` (before → after): `terrain.heightsources` 5,092 → 2,182 ms,
`terrain.colorize` 1,321 → 19 ms, working set after the load 13,339 → 8,674 MiB, managed heap
10,646 → 6,036 MiB; peak resident height fields 2,804 MiB → 16 fields. `load.terrain` is neutral
within run-to-run variance (−8.5 % to +8.9 % across four pairs; the per-vertex work moved from
`heightsources`/`colorize` into `meshpages`, and a height page shared by two mesh pages is
re-synthesized after its field is dropped). Details, all three islands'
before/after and the remaining Stage 2 (mesh-page streaming under the contract's 80 MiB packed
budget) are in `docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md`.