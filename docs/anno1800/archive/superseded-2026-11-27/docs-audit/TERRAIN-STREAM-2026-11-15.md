# Terrain per-page load and height-field residency — 2026-11-15

Game: 1800        Topic: audit
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

The viewer used to build the whole island before the first frame: `Terrain.Build()` decoded every
mesh page, `TerrainHeightPages.SynthesizeAll()` ran the shipped `csSynthesize` kernel over **every**
`.ctt` page and kept all of them (`int.MaxValue` cache), then `Colorize` walked every vertex. This
change makes the **shipped height page the unit of the load**: a mesh page resolves its own vertices
against the height pages that cover them, assigns Y, the `csComputeNormalMap` normal and the material
colour, and the field is dropped before the next batch is synthesized. `SynthesizeAll()` is gone from
the load path; the `.ctt` vs `CoarseHeightMap` agreement report is now `--height-agreement`.

The merged `s.vertices/indices`, `Partition` and therefore the frame are unchanged. That is proved
below by a SHA-256 of the PNG at a fixed camera.

Implementation contract: `docs/anno1800/engine/ENGINE-RENDER-CONTRACT.md` §1 (residency unit and
eviction), plan: `docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` §8 W1/W2, §11 Step 1. Baseline:
`docs/audit/PERF-BASELINE-2026-11-14.md`.

---

## 1. What changed

| file | change |
|---|---|
| `src/IslandEditor.Viewer/Terrain/Terrain.cs` | load order is now header → level grid → ambient → materials → height sources (load only) → mesh pages (each resolves its own field) → coverage → residual `Colorize` → report → finish. Release of the synthesized fields + one compacting GC at the end of the build. |
| `TerrainBuilder.MeshPages.cs` | `DecodePage` records the vertex range it appended and calls `ResolvePageVertices`; the skirt offset is computed once from the chosen finest mesh level (`terrain.fxh:752-755`). |
| `TerrainBuilder.Colors.cs` | the per-page pass: bucket the page's vertices by the height page covering them, synthesize one bounded batch in parallel, resolve Y/normal/colour per page, **release each field**, then `Colorize` handles only the vertices no page covers (coarse field / stored `.tmc`). The source-count report lines are preserved. |
| `TerrainBuilder.HeightSources.cs` | `SynthesizeAll()` removed from the load path; the agreement report runs only under `--height-agreement`, and a `height agreement report skipped` line says so otherwise. |
| `TerrainBuilder.NearPath.cs` | `BuildNearPath` is now `ReportTopologyAndCoverage`: it prints the same topology line and classifies uncovered tiles page-by-page (the old code sampled a whole-island warm cache; there is none now). |
| `TerrainHeightPages.Cache.cs` | `Preload` / `Release` / `ReleaseAll`, `ResidentPeak` and `SynthesizedCount`; `SynthesizeAll` kept only for the diagnostic. |
| `TerrainHeightPages.Sampling.cs` | `TryLocateKey` and `TrySample` — the exact arithmetic of `TryHeight`/`TryNormal` at one page texel, so the per-page path cannot drift from the values the whole-island path produced. |
| `App/Options.cs`, `App/Program.Viewer.cs` | `--height-agreement`. |

### Residency, in the engine's terms

The engine counts **packed page payload** against a signed 80 MiB budget (`0x14f993842 CMP dword ptr
[RDI+0x24],0x5000000`, `ENGINE-RENDER-CONTRACT.md` §1.4–1.5) — u16 indices + 16-byte vertices +
0x70-byte records, not float fields. Applying that number to these synthesized `float[]` fields would
repeat the unit mistake the old `SynthesizedCacheLimit` comment described, so the pass uses its own
explicit rule, printed every run:

```
heights  per-page fields: N page(s) available, S synthesized, peak P field(s) resident while resolving
         (load-path batch width 16; each field is released as soon as its page's vertices are resolved,
         not held for the load). --height-agreement raises this peak: it holds every page ...
```

The batch width is `Environment.ProcessorCount` clamped to 1..32 (one synthesis batch, viewer rule;
a page's synthesis is ~20 ms, so serialising them is what made an earlier no-eviction attempt 108 s).
Peak resident fields measured: **16 on all three islands**, i.e. ≤ 17 MiB of fields for a 512-page
(`528²` float) island, against 411 MiB (`moderate_l_01`) and 2,804 MiB (`colony01_c_01`) held before.

`SynthesizedCount` also shows the demand-driven set: on `colony01_c_01` only **2,550 of 2,637** pages
are synthesized at all; the rest cover no resolved vertex. On `moderate_l_01` 481 syntheses for 386
pages, because a height page shared by two mesh pages is re-synthesized after its field is dropped
(per-mesh-page residency; see §5).

---

## 2. Acceptance: the frame is bit-identical

Fixed camera (no camera flags) — the frame is still framed from the built geometry, so an identical
PNG also proves `TerrainMesh.Min/Max`, `Center` and `Radius` did not move
(`framing center (192, 12.478, 200) radius 227.543` before and after). Command per island:

```powershell
dotnet src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll --game 1800 <island> `
  --screenshot <out.png> --size 1280x720 --no-props --no-water
```

| island | world size | SHA-256 of the PNG (before = after) |
|---|---:|---|
| `moderate_l_01` | 384 WS | `4AD15AEB23DD78E75A171892C38D445F189AAEAB437ECADBCC3D4AF6B528FB2A` |
| `moderate_3rdparty06_01` | 128 WS | `1455E793ADDA57EB6929CA73483F6A9DC1F56E511C6FACEE1B273C4BC07D7650` |
| `colony01_c_01` | 768 WS | `B320029E31FF45B41B156F09B5A0ECCC79EB291AAD2630EC5840B586B22BA0AB` |
| `celtic_island_large_01` (117) | — | `346EEDFBCA08CB412A4D453CDEBE56B6F18C78BF4DF5CA283C0D08C96023629E` |

Each row is a **matched pair**: the same source tree built twice, once with only the eight terrain
files below reverted (and `Program.Viewer.cs`'s one-line `HeightAgreementReport` assignment removed,
`cursbase`) and once as shipped (`curafter`), run back to back. The builder is shared with Anno 117,
so the 117 island is part of the same pair.

The tree is shared with other agents. During this task a concurrent change to
`Terrain/TerrainNodeSelection.cs` (node selection, not this task's file) moved the whole frame — the
same pairs read `763C321F…` (`moderate_l_01`), `11F41D0B…` (`moderate_3rdparty06_01`) and
`40F74A6F…` (`colony01_c_01`) before it, and 117 was unchanged. The **before = after equality held
on both tree states**; the table above is the settled state. The earlier `basesrc` pair (pre-change
source, pre-node-selection rendering) also reproduced the pre-change hashes exactly, so the
comparison was never against a stale binary.

(The 117 run synthesizes 620 height pages, 741 syntheses, peak 16 resident fields.)

Also unchanged, diffed line by line between the two logs:

- **per-level page counts**: every `lod level N: X page(s) shipped, Y used ...` line is identical on
  all three islands (`Compare-Object` over the level lines: 0 differences; 8, 5 and 9 lines).
- **`RenderOmission` / `NOT FOUND` lines**: identical sets (38 on `moderate_l_01`, 36 on
  `moderate_3rdparty06_01`; only the timestamps differ).
- **source-count lines**: `normals  1,675,831/1,675,831 from the .ctt page gradient, 0 from the coarse
  height field, 0 outside both` and `albedo  1,675,831/1,675,831 from the material map` on
  `colony01_c_01`, and `31,081/31,275 ... 194 from the coarse height field` on
  `moderate_3rdparty06_01` — the same numbers as before.
- **framing / stream lines**: same center, radius and camera-driven chunk residency
  (21/36 chunks, 83,836,416 B) on `colony01_c_01`.

The diagnostic is also frame-neutral: `--height-agreement` at 1280×720 on
`moderate_3rdparty06_01` produces the same hash `11F41D0B…` and the same agreement line the baseline
printed (`4,096 sample(s)  mean |delta| 0.003 WS  max 0.076 WS at (38, 18)`).

---

## 3. Load and memory before/after

Measured with an external working-set sampler (`WorkingSet64` and `PrivateMemorySize64` every 40 ms)
around the exact command above; stage times are the run's own `run summary`. The table pair below is
the **current tree** built twice: once with only the eight terrain files reverted (`nowbase`), once as
shipped — same rendering code, alternating runs, so the comparison isolates this change. Release
build, `--size 1280x720`. (Measured 01:15–01:17; the node-selection change that arrived later moves
the rendered frame, not these load stages.) A second, earlier pair (against a copy of the pre-change
source) is quoted after the tables; the stage costs and memory deltas repeat there, the load total
moves between pairs with machine state.

### `moderate_l_01` — 384 WS (199 mesh pages, 386 height pages)

| stage / metric | before | after |
|---|---:|---:|
| `load.terrain` | 7,249 ms | **6,631 ms** |
| `terrain.heightsources` | 977 ms | **399 ms** |
| `terrain.meshpages` | 768 ms | 1,814 ms |
| `terrain.colorize` | 754 ms | **8 ms** |
| `heights synthesized` | 386 pages, 379–488 ms, 411 MiB kept | 481 pages, peak 16 fields |
| peak working set | 5,682,094,080 B (5.29 GiB) | **5,206,794,240 B (4.85 GiB)** |
| working set at `init.start` (after the load) | 4,779 MiB | **4,249 MiB** |
| managed heap at `init.start` | 3,554 MiB | 3,172 MiB |

### `moderate_3rdparty06_01` — 128 WS (26 mesh pages, 63 height pages)

| stage / metric | before | after |
|---|---:|---:|
| `load.terrain` | 3,473 ms | **3,236 ms** |
| `terrain.heightsources` | 169 ms | **93 ms** |
| `terrain.meshpages` | 129 ms | 329 ms |
| `terrain.colorize` | 103 ms | **10 ms** |
| `heights synthesized` | 63 pages, 84 ms, 67 MiB kept | 73 pages, peak 16 fields |
| peak working set | 4,173,627,392 B (3.89 GiB) | **3,784,245,248 B (3.52 GiB)** |
| working set at `init.start` | 3,610 MiB | **3,051 MiB** |
| managed heap at `init.start` | 1,979 MiB | 1,619 MiB |

Second pair, against a copy of the pre-change source: `moderate_l_01` 6,281 → 6,713 ms and peak
5.50 → 4.36 GiB, post-load 5,013 → 3,825 MiB; `moderate_3rdparty06_01` 3,353 → 3,651 ms and peak
3.83 → 3.49 GiB, post-load 3,547 → 3,095 MiB. Same stage direction and memory deltas.

### `colony01_c_01` — 768 WS (775 mesh pages, 2,637 height pages)

| stage / metric | before | after |
|---|---:|---:|
| `load.terrain` | 16,128 ms | 16,924 ms |
| `terrain.heightsources` | 5,092 ms | **2,182 ms** |
| `terrain.meshpages` | 1,775 ms | 6,085 ms |
| `terrain.colorize` | 1,321 ms | **19 ms** |
| `heights synthesized` | 2,637 pages, 2,613 ms, 2,804 MiB kept | 2,550 pages, peak 16 fields |
| peak working set | 14,653,468,672 B (13.65 GiB) | 13,661,204,480 B (12.72 GiB) |
| working set at `init.start` | 13,339 MiB | **8,674 MiB** |
| managed heap at `init.start` | 10,646 MiB | **6,036 MiB** |

What the numbers say:

1. **The height-field residency is gone.** `heightsources` loses its whole synthesis + retention cost
   (5.1 s → 2.2 s on the big island), `colorize` becomes a rescan (1.3 s → 0.02 s), and the 2,804 MiB
   of fields become at most 16 fields. The working set after the load falls by 4.6 GiB (35 %) on
   `colony01_c_01`, and by 0.5–1.2 GiB on the two smaller islands depending on machine state (final
   pair 0.53 and 0.56 GiB; earlier pair 1.19 and 0.45 GiB).
2. **`load.terrain` is neutral within run-to-run variance (this pair −8.5 % and −6.8 %; the pairs
   span −8.5 % to +8.9 %).** The per-vertex work moved from `heightsources`/`colorize` into
   `meshpages` and is unchanged; the residual is synthesis duplicated across mesh pages (481 vs 386
   pages on `moderate_l_01`) and less efficient small parallel batches. On a memory-pressured machine
   the baseline's 411 MiB of live fields also costs the tint/archive stages; the after arm is the
   stable one. §5 names the change that removes the duplicate synthesis.
3. **The peak working set is not deterministic on the big island.** The same after binary measured
   12.72 GiB in the paired run and 7.49 GiB in a later, memory-pressured run (the load's transient
   `FileDb`/vertex byte churn is collected by GC pressure, not by this change). The deterministic
   number is the post-load working set (`init.start`), which is 4.6 GiB lower. On the two smaller
   islands the peak falls every run (8–21 % and 9 %).
4. The remaining big-island footprint is the **whole-island merged mesh and its raw page payloads**
   (`TerrainMesh.RawChunks`, which the shipped bake still needs), not the height field. That is Stage 2
   in §5.

---

## 4. Verification run here

```powershell
# build (warning-free: 0 Warning(s), 0 Error(s); the shared bin was locked by a concurrent viewer
# during part of this task, so the same source was also built with -o %TEMP%\terrainstream\buildout
# and checked there, then re-checked in the real bin once it settled)
dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Release

# frame (the three hashes in §2)
dotnet src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll --game 1800 moderate_l_01 `
  --screenshot %TEMP%\terrainstream\final\moderate_l_01.png --size 1280x720 --no-props --no-water
dotnet src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll --game 1800 moderate_3rdparty06_01 `
  --screenshot %TEMP%\terrainstream\final\moderate_3rdparty06_01.png --size 1280x720 --no-props --no-water
dotnet src\IslandEditor.Viewer\bin\Release\net10.0-windows\IslandViewer.dll --game 1800 colony01_c_01 `
  --screenshot %TEMP%\terrainstream\big\after-colony01_c_01.png --size 1280x720 --no-props --no-water

# diagnostic that must not disappear (it pre-synthesizes every page)
... --game 1800 moderate_3rdparty06_01 --screenshot m3p06.png --size 1280x720 --no-props --no-water --height-agreement

# height-page dump still re-synthesizes on demand (63 pages written)
... --game 1800 moderate_3rdparty06_01 --dump-height-pages <dir> --size 320x180 --screenshot dump.png

# D3D12 debug layer
... --game 1800 moderate_3rdparty06_01 --screenshot dbg.png --size 640x360 --no-props --no-water --debug-device

# tests
dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release
```

- **Build**: `dotnet build src\IslandEditor.Viewer\IslandEditor.Viewer.csproj -c Release` —
  `0 Warning(s), 0 Error(s)` on the settled tree (the tree was temporarily broken by a concurrent
  agent's in-flight `Rendering/Clusters/**` edit; that is not this change).
- **Debug layer**: `ID3D12InfoQueue attached`; 9 messages, all `d3d12:989`
  (`CheckFeatureSupport` superseded by `CheckFeatureSupport1`, a deprecation notice), **zero
  ERROR/CORRUPTION**. Exit 0.
- **Tests**: `dotnet test tests\IslandEditor.Tests\IslandEditor.Tests.csproj -c Release` —
  `Failed: 0, Passed: 484, Skipped: 0` (the count grows as concurrent agents add tests; 477 passed
  when this change's code was first green, then 484 on the settled tree), exit 0.
- **Not run**: the all-island population gate (`SequenceCore --island-audit`, `--dump-props`, the
  one-frame-per-island render and the per-world-size set). This change is scoped to load/residency
  and the task's gate is one 128 WS and one 384 WS island; three islands and three sizes were checked
  bit-identically here. A population run is still required before merging (see §5).

---

## 5. What is not done, and the next step

**Stage 2 — the mesh page as the streaming unit — is not implemented.** The height field is now
demand-built and evicted per page, but *all shipped mesh pages are still decoded and merged into the
one `TerrainMesh`* before the renderer exists. A page the residency budget has no room for is
therefore still built.

Why it was not done in this change:

1. `Terrain.Build()` runs **before** the camera and before `Dx12Viewer` exists
   (`Program.Viewer.cs:308-315`), while `TerrainNodeSelection.Select` consumes `_nodeBounds` built
   from the finished mesh (`Dx12Viewer.Terrain.cs`, `Dx12Viewer.cs:1145` initial build). Making the
   selection decide what is built means moving the build behind the first frame's selection, and the
   camera framing is itself a function of `TerrainMesh.Min/Max` — so the first camera needs a mesh
   that has already been built. Breaking that cycle is the work item.
2. Not building a page changes the merged `s.vertices/indices`, the partition and therefore the
   frame unless the renderer renders the resident set from per-page buffers. The renderer already
   does camera-driven chunk residency (`UpdateResidency`, 80 MiB budget, nearest-first), but it
   consumes chunks `Partition` built at load; the budget currently selects what to *upload*, not what
   to *build*.
3. The engine's eviction rule is LOD-aware, not nearest-first (`ENGINE-RENDER-CONTRACT.md` §1.6:
   evict the LRU page that fails `trunc((baseRes << level)·scale + 0.5) >= 128`, never a required one).
   Replacing `UpdateResidency`'s nearest-first order is a correctness change to the resident set and
   must be gated on the same bit-identical frame.

Next step, in order: (a) build only the chunks the first `TerrainNodeSelection.Select` accepts, with
per-chunk vertex/index buffers as the unit; (b) account them with the contract's packed-byte formula
(`u16 indices + 16-byte vertices + 0x70-byte records`, §1.5) against `0x5000000`; (c) replace
nearest-first eviction with the §1.6 rule; (d) keep the fixed-camera PNG hash and the per-level page
counts as the gate at every sub-step.

Also not measured here: the frame time (`ISLAND_FRAME_BENCH`) — this change touches only load and
residency, and the frame hash proves the geometry did not change.
