# GPU pass timings

Game: 1800 + 117 (kept separate)   Topic: engine: per-pass GPU cost
Status: current   Last verified: 2026-11-14 (measured this session)
Supersedes: -   Superseded by: -

`frame.stats` says what each pass costs the **CPU**. This document is the other half: what each
pass costs the **GPU**, measured with `D3D12_QUERY_TYPE_TIMESTAMP` marks in the frame's own command
list. Code: `Rendering/GpuTimers.cs` (the heap, the marks, the readback), `Rendering/FrameStats.cs`
(the report window), `Rendering/Dx12Viewer.Frame.cs` (where the marks are).

## 1. What a span is, and what it is not

A mark is one `EndQuery(timestamp)` recorded into the frame's `ID3D12GraphicsCommandList`; the GPU
writes its clock when it *reaches* that command. A span is `mark[to] - mark[from]`, converted with
the queue's timestamp frequency.

- It is **GPU timeline**, not "GPU busy". Inside one command list nothing can idle between two
  passes, so the spans tile the frame from the first mark to the last and add up to the measured
  total with no remainder. In the benchmark loop (which waits on each frame's fence) `GPU sum +
  record CPU ≈ interval`, and that is the check the tables below pass.
- It is **not CPU time**. The 117 ocean spectrum costs 14 ms of CPU but almost nothing here: the
  whole list is submitted *after* it is recorded, so its CPU integration never appears on the GPU
  timeline. `water-spectrum` shows only the upload copy on 117, and the FFT dispatches on 1800.
- The mark is emitted in every frame, in enum order. A pass that did not run is filled with the next
  mark's timestamp, so it reads `0.00` and no later span shifts by one position.

## 2. The query design

| item | value | why |
|---|---|---|
| marks per frame | 21 (`GpuMark.Count`) | 20 spans, listed in §3 |
| query heap | `TIMESTAMP`, `21 × FrameCount` = 42 | sized for the frames in flight, so slot N resolves while slot N-1 is still executing |
| readback | one `Readback` buffer per slot, 21 × 8 = **168 B** | per-slot buffers: no two frames ever write the same region, so there is no aliasing to reason about |
| resolve | `ResolveQueryData(heap, Timestamp, slot*21, 21, readback[slot], 0)` recorded in the frame's own list, after the last mark, before `Close` | the copy is on the same timeline as the marks and the numbers are final when that frame's fence completes |
| read | `Retire(slot)` at the top of `RecordFrame`, before the allocator is reset | the caller has already waited on `_frameFenceValues[slot]`, so the map cannot wait on the GPU |
| queue | the main `DIRECT` queue only | the shadow and reflection passes record into the same command list; the copy queue (`StaticBufferUploader`) is never marked, because a timestamp from another queue is not comparable |

**No stall, by construction.** There is no `SetEventOnCompletion`, no spin and no wait on the
current frame: the resolve is a GPU command in the frame's list, and the only map is of a slot whose
fence has already been waited on by the frame loop before it re-records that slot. The frame loop's
existing wait is the only synchronisation this feature relies on.

**Switch.** `ISLAND_GPU_TIMERS=0` turns it off: `GpuTimers.Disabled` is used instead, every call
returns at its first branch, no heap and no readback exist, and the `frame.gpu` line is not printed
(the run says so once). Anything else, including unset, leaves it on.

**Report.** One `frame.gpu` line per `frame.stats` window (120 frames) and at exit:

```
frame.gpu 120 frames: 5.44 ms/frame on the GPU timeline over 120 frame(s) (one slot behind) =
  water-ocean 1.83 + opaque-terrain 1.03 + reflection-terrain 0.73 + ... + sum 5.44
  (per frame, ms; GPU timestamps, 21 marks)
```

The GPU window is one slot behind the CPU window (a frame's marks are read when the loop comes back
to its slot), so the two lines are adjacent but not frame-identical. The GPU line prints its own
frame count for that reason.

The same per-frame total is also on the `frame` line, next to the CPU number and the implied bound
(the longer of the two measured legs: record CPU vs GPU timeline), so one line answers "which half
of this frame is longer": `… record CPU 1.97 ms/frame (32 %); GPU 4.07 ms/frame over 81 frame(s)
(65 %); implied bound GPU … = pass.opaque.props 1.39 ms / 25 draw(s) + …`. The `/ n draw(s)` suffix
on a stage comes from the same geometry counter as the line's `geometry` total
(`FrameStats.StageDraws`, fed by the `FrameStats.Draws` delta around each pass in `RenderPass.Run`),
so a pass can be compared by cost and by draw count without a second counter. The per-pass GPU spans
stay on the `frame.gpu` line.

## 3. The spans

| span | from → to | contents |
|---|---|---|
| `shadow` | FrameStart → Shadow | the light-space depth pass (cached, see §5) |
| `terrain-bake-shipped` | → TerrainBakeShipped | the game's own terrain bake (`ShippedBakeFrame`) |
| `terrain-bake` | → TerrainBake | the viewer's material bake (`BakeFrame`) |
| `reflection-terrain` | → ReflectionTerrain | mirrored-camera terrain (+ 117's reflected physical sky) |
| `reflection-blur` | → ReflectionBlur | `psWaterReflection` ×2 and the two mip copies |
| `scene-setup-clear` | → SceneSetup | RTV/DSV bind, colour+depth+stencil clear, root signature, frustum, node selection |
| `opaque-terrain` | → OpaqueTerrain | the terrain draw (or the shipped terrain effect) |
| `opaque-props` | → OpaqueProps | every prop draw of the opaque phase |
| `failure-markers` | → FailureMarkers | the debug marker boxes (off by default) |
| `sky` | → Sky | 1800: `sky.fx` scattering graphs; 117: `csComputeSky` |
| `water-prepare` | → WaterPrepare | `cColorBufferCopy`, `cDepthBufferCopy`, DSV unbind |
| `water-spectrum` | → WaterSpectrum | 1800: the shipped DXBC FFT chain; 117: the spectrum upload copy |
| `water-ocean` | → WaterOcean | the ocean surface draw |
| `water-rivers` | → WaterRivers | the river ribbons |
| `decals` | → Decals | the decal prop pass (stencil-gated) |
| `waterfalls` | → Waterfalls | the particle waterfalls |
| `msaa-resolve` | → MsaaResolve | the MSAA resolve (barriers only when MSAA is off) |
| `haze-aerial` | → AerialPerspective | 117's aerial perspective; nothing on 1800 |
| `eye-adaptation` | → EyeAdaptation | the histogram/exposure compute chain |
| `post-bloom-combine` | → Post | the bloom chain and the combine (tone map, dither, gamma, LUT) |

The header line printed once at startup names what the two per-game spans contain for this session
(`sky = ScatteringGraphs, haze = CbScattering, spectrum = ShippedDxbcChain`), so a table from one
game cannot be read as the other's.

## 4. Measured tables

`ISLAND_FRAME_BENCH=240`, second report window (frames 121–240, i.e. past the first-frame work),
Release, RTX 4090. Sizes are the render size; "default" is the screenshot-fit camera (1800: distance
482.7; 117: the island's own fit). `GPU sum + record CPU` matches the interval to within 0.3 ms in
every row except 117 at 3816×2000 `--distance 223`, whose window straddled a concurrent build (its
own slowest frame was 139 ms) and is marked as such.

### Anno 1800 — `campaign_moderate_player01_01`

| span | 1280×720 default | 1280×720 `--distance 234` | 3816×2000 default | 3816×2000 `--distance 234` |
|---|---:|---:|---:|---:|
| water-ocean | **1.96** | **1.38** | **4.50** | **1.83** |
| opaque-terrain | 0.37 | 0.41 | 0.73 | 1.03 |
| reflection-terrain | 0.23 | 0.30 | 0.50 | 0.73 |
| opaque-props | 0.16 | 0.27 | 0.38 | 0.62 |
| water-spectrum (FFT) | 0.47 | 0.49 | 0.46 | 0.45 |
| water-prepare | 0.03 | 0.04 | 0.21 | 0.29 |
| post-bloom-combine | 0.02 | 0.03 | 0.12 | 0.13 |
| msaa-resolve | 0.01 | 0.02 | 0.11 | 0.13 |
| eye-adaptation | 0.04 | 0.05 | 0.09 | 0.10 |
| reflection-blur | 0.01 | 0.02 | 0.05 | 0.06 |
| sky | 0.01 | 0.00 | 0.05 | 0.00 |
| scene-setup-clear | 0.01 | 0.01 | 0.02 | 0.02 |
| water-rivers | 0.01 | 0.01 | 0.01 | 0.02 |
| waterfalls | 0.00 | 0.00 | 0.00 | 0.01 |
| terrain-bake / -shipped | 0.00 | 0.00 | 0.00 | 0.00 |
| decals, failure-markers, haze | 0.00 | 0.00 | 0.00 | 0.00 |
| shadow (cached) | 0.00 | 0.00 | 0.00 | 0.00 |
| **GPU sum** | **3.34** | **3.02** | **7.23** | **5.44** |
| record CPU | 4.49 | 4.66 | 7.05 | 5.71 |
| interval / fps | 7.9 / 126.2 | 7.5 / 132.6 | 14.4 / 69.3 | 11.2 / 89.0 |

### Anno 117 — `celtic_island_medium_01`

| span | 1280×720 default | 1280×720 `--distance 223` | 3816×2000 default | 3816×2000 `--distance 223` |
|---|---:|---:|---:|---:|
| water-ocean | **1.65** | **1.88** | **3.58** | **4.20** |
| opaque-props | 0.42 | 0.81 | 1.30 | 1.77 |
| opaque-terrain | 0.36 | 0.52 | 0.69 | 0.84 |
| water-spectrum (upload) | 0.77 | 0.81 | 0.69 | 0.75 |
| haze-aerial | 0.11 | 0.13 | 0.61 | 0.63 |
| reflection-terrain | 0.18 | 0.27 | 0.39 | 0.48 |
| water-prepare | 0.04 | 0.04 | 0.21 | 0.33 |
| post-bloom-combine | 0.04 | 0.05 | 0.15 | 0.16 |
| eye-adaptation | 0.07 | 0.09 | 0.12 | 0.18 |
| msaa-resolve | 0.01 | 0.02 | 0.08 | 0.11 |
| reflection-blur | 0.02 | 0.03 | 0.07 | 0.08 |
| sky (physical) | 0.01 | 0.01 | 0.05 | 0.04 |
| scene-setup-clear | 0.01 | 0.01 | 0.03 | 0.03 |
| decals | 0.00 | 0.01 | 0.01 | 0.03 |
| terrain-bake, waterfalls, rivers, markers | 0.00 | 0.00 | 0.00 | 0.00 |
| shadow (cached) | 0.00 | 0.00 | 0.00 | 0.00 |
| **GPU sum** | **3.70** | **4.68** | **7.97** | **9.63** |
| record CPU | 16.51 | 13.73 | 14.84 | 16.45 |
| interval / fps | 20.3 / 49.2 | 18.7 / 53.6 | 22.9 / 43.6 | 25.3–30.1 / 33–40 |

## 5. What the tables say

1. **The water is the largest single GPU pass on both games, everywhere.** 59 % of 1800's GPU frame
   at 1280×720 and 62 % at 3816×2000 (default camera); 45 % of 117's. It scales with pixels: 1.96 →
   4.50 ms for 1800 from 720p to 4K. At `--distance 234` the sea covers fewer pixels and the same
   pass falls to 1.83 ms even at 4K.
2. **1800's second cost is the terrain, not the props.** `opaque-terrain` 1.03 ms and
   `reflection-terrain` 0.73 ms at 4K against `opaque-props` 0.62 ms, even though the props are the
   CPU hotspot (`pass.opaque.props` 5.1 of 5.7 ms record CPU). The prop pass is CPU-bound; the
   terrain pass is GPU-bound.
3. **117's props cost 2–3× 1800's** (`opaque-props` 1.77 vs 0.62 ms at 4K, `--distance`), and its
   aerial perspective is a real pass (0.63 ms at 4K) where 1800 has none.
4. **117 is CPU-bound by the ocean spectrum, not by the GPU.** Its whole GPU frame is 7.97 ms at 4K
   while the interval is 22.9 ms; `ocean117.ifft/upload/gradient/Ht` alone are ~11 ms of CPU. Moving
   that spectrum to the GPU (the in-progress work) is the only change that moves 117's frame rate.
5. **The shadow pass reads 0.00 because the viewer caches the map** (a viewer rule, printed as
   "shadow map redrawn (N time(s)) ... reused until one of these changes"): the light, the residency
   set and the prop count are static, so the map is drawn once. This is *not* the engine's behaviour
   (it redraws every frame) and it is why a static frame has no shadow cost; the windows that
   contain the redraws show 0.03–0.04 ms/frame amortized, i.e. roughly 1–2 ms per redraw. A
   per-frame shadow comparison must force a redraw first.
6. **Post is cheap at every size** (0.13–0.16 ms at 4K). Bloom and the combine are not worth
   optimising before the water.

## 6. Pixel identity

The timestamps add 22 command-list calls and one 168-byte map per frame and change no draw state, so
the frame must be byte-identical with the feature on and off. Measured on
`campaign_moderate_player01_01`, 1280×720, `--scene-time 100 --warmup 1`:

| run | MD5 |
|---|---|
| timestamps on | `AEF6729B99FC794417A47EE547373DEC` |
| timestamps off (`ISLAND_GPU_TIMERS=0`) | `AEF6729B99FC794417A47EE547373DEC` |

Identical. With timers off the command stream contains no query at all, so "off" is the pre-feature
stream: the feature is pixel-neutral by construction and by measurement.

The reference frame quoted for this task, `FA87FB3E8B55FF6379BEDBE8BA5FA62A`, is **not** a 1280×720
image: it is the 640×360 frame that `%TEMP%\opencode\ini-check3.png` (18:44) and `ex-1800.png`
(21:49) both carry (408,857 B). It no longer reproduces on the shared tree, and it did not reproduce
before this change either: the 15:53 snapshot binary gives `9B1CC204A257FE8F53E98F48065D843A` and the
current tree gives `562D09534500B205C34A0DFD1BC70243` at 640×360, differing in 35,529 of 230,400
pixels spread across the frame (x 105..606, y 45..359). That change landed between 21:49 and 22:30,
in the window in which the concurrent water-stencil task added the depth copy, the stencil clear and
the water's stencil writes. It is present with this feature both on and off.

## 7. Debug layer

`--debug-device` on both games, timestamps on vs off, identical message sets and counts:

| game | d3d12:527 | d3d12:538 | d3d12:646 | d3d12:989 | total ERROR/CORRUPTION | exit |
|---|---:|---:|---:|---:|---:|---:|
| 1800 (on) | 3 | 569 | 31 | 8 | 603 | 4 |
| 1800 (off) | 3 | 569 | 31 | 8 | 603 | 4 |
| 117 (on) | 2 | 441 | 279 | 8 | 722 | 4 |

The 603/722 messages are **pre-existing** and are not from this feature: 538 is
`SetComputeRootDescriptorTable` on a resource left in `PIXEL_SHADER_RESOURCE` where the root
signature declares `NON_PIXEL_SHADER_RESOURCE` (the water/surf depth copy path), 527 is the matching
`ResourceBarrier` state mismatch, 646 is an out-of-range descriptor handle, 989 is the
`CheckFeatureSupport` deprecation warning. A timestamp query heap produces no state transition and
none of these mention it: the message sets are byte-identical with the heap present and absent, and
the exit code is the same (4 = validation errors recorded, see `ViewerApp`).

## 8. Overhead

Measured at 3816×2000, `--distance 234` (1800), same binary, `ISLAND_GPU_TIMERS` on vs off:

| arm | window | interval | fps | record CPU |
|---|---|---:|---:|---:|
| on | 240-frame bench, window 2 | 11.2 ms | 89.0 | 5.71 |
| off | 240-frame bench, window 2 | 13.4 ms | 74.8 | 7.33 |
| on | 1200 frames, 11 windows, median | 11.8 ms | 84.7 | 5.75 |
| off | 1200 frames, 11 windows, median | 13.3 ms | 75.3 | 7.07 |

The **off** arm measured *slower* — and its record CPU was 1.3 ms higher too, which removing 22
commands cannot cause. That is the whole finding of the A/B: the run-to-run spread is ±0.7 ms
between windows and ±2 ms between runs (the same arm ranged 11.1–13.5 ms), so an interval A/B at
this scale cannot resolve a per-frame cost of microseconds. It is reported as **below the A/B's
resolution**, not as a win.

The cost is bounded structurally instead: 22 extra command-list calls per frame (21 `EndQuery` +
1 `ResolveQueryData`), one 168-byte `Map`/`Unmap`, no GPU wait, no allocation, no resource state
transition, no pipeline change. The `frame.gpu` line prints the CPU record time of the marked region
(`BeginFrame` → `Resolve`, plus the readback map) — the CPU half these spans pair with, not the marks'
own cost; the marks add no per-mark `Stopwatch` read, and their own cost is below the A/B's
resolution (§8 table), which is why the figure is reported as the region's record time.

## 9. Limits of this measurement

- The spans are GPU *timeline*, so a pass that the viewer skips is genuinely 0.00 here even though
  the engine runs it every frame. `shadow` is the case that matters (see §5.5).
- The CPU-side stages of the 117 spectrum (`ocean117.ifft` etc.) are on `frame.stats`, not here.
- A frame whose slot has not been retired yet is not in the window: the GPU line is one slot behind
  the CPU line and prints its own frame count.
- The numbers in §4 were taken on the tree as it stood at 22:24 on 2026-11-14 (before the
  distance-cluster work landed). The shared tree was being edited by concurrent tasks during the
  session: at 22:49–23:00 it fails to create the cluster PSO (`E_INVALIDARG`) and therefore renders
  nothing, so the tables could not be re-taken on the newer tree. The instrumentation itself is
  unaffected — it adds no PSO, no shader and no state transition.
