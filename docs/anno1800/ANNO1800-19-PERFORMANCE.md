# Anno 1800 — performance: costs, mechanisms, and where each lives

Game: 1800        Topic: engine
Status: current
Sources: exe (Anno1800.exe, image base 0x140000000), captures (RenderDoc JSONL), shipped files
Last verified: 2026-11-28 (O9–O11 and C17 closed; second merge 2026-11-27)
Supersedes: audit/ENGINE-PERFORMANCE-2026-11-13.md ; audit/ENGINE-PERFORMANCE-WHERE.md ; audit/ENGINE-PERFORMANCE-DECOMPILED.md ;        Superseded by: -
            anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md ; anno1800/engine/ENGINE-PRIORITY.md ;
            audit/PERF-GAMEPLAY-2026-11-14.md (Anno 1800 parts; its Anno 117 parts are summarised in §18.5)
Primary elsewhere: `ANNO1800-16-RENDERER-CORE.md` (pass objects, contexts, device — §17 here keeps the
            prioritisation view only), `ANNO1800-08-LOAD-SEQUENCE-STREAMING.md` (command stream), `docs/anno117/` (Anno 117)
Ledger rows: none yet — proposed rows in §Z

Consolidated 2026-11-14 from `audit/ENGINE-PERFORMANCE-{2026-11-13,WHERE,DECOMPILED}.md`. The three sources
stay in place until the docs move (step 8 of `docs/process/REFACTOR-PLAN-2026-11-14.md`); this file is the
current truth and the provenance table at the end says what each one contributed.

**Second merge, 2026-11-27** (docs consolidation, `docs/process/ANNO1800-DOCS-CONSOLIDATION-PLAN-2026-11-27.md`
target 19): §16 (memory: TMMU and the DXGI budget, from `ANNO1800-ENGINE-MEMORY-PERFORMANCE.md`), §17 (how the
engine prioritises passes, submission and streaming, from `ENGINE-PRIORITY.md`) and §18 (the 1800 gameplay tick
and the G5/G10 closure, from `audit/PERF-GAMEPLAY-2026-11-14.md`) are appended; §C/§O/§N/§Z close the document.
The section map for the second merge is the table in §16.0.

---

## 0. How to read this document

### 0.1 Labels

Every finding carries either an `0xADDR` plus the instruction that proves it, or a `file:line`. The labels
are the ones the sources use, and **none has been upgraded** in the merge:

| label | meaning |
|---|---|
| **CONFIRMED** | two independent methods agree — e.g. the instructions *and* the shipped data, or the decompiled body *and* a byte-level read of the operand |
| **INFERRED** | read from proven instructions, but no branch or call site was observed |
| **UNKNOWN** | searched, not found. What was searched is listed in §12 (for 1800) and §14 (117) |
| **NOT FOUND** | a specific field/function the scans did not reach; the scan is named next to it |
| **CONTRADICTED** | an instruction contradicts an earlier document's claim; the instruction wins |

Where a section repeats a fact already recorded in another `docs/anno1800/engine/` document, it cites that
document *and* the instruction, so the claim is checkable without opening either.

**Rule from `AGENTS.md` that applies to everything below:** an Anno 1800 address is **not** an Anno 117
address. A string is a **lead**, not a finding. Both are restated with their worked example in §14.2.

### 0.2 Order of the merge

The sources were merged **by mechanism, not by source file**. One section per mechanism; each section names
its source in a `Source:` line. The source documents' own section numbers are quoted so a reader can go back
to them without a search.

Section order: measured costs (§1) → job/task system (§2) → the frame and submission (§3) → streaming and
residency (§4) → culling and occlusion (§5) → LOD (§6) → the shipped constants (§7) → GPU timing and
adaptive quality (§8) → where the code lives (§9) → the function index (§10) → the gap register (§11) →
what could not be established (§12) → the implementation plan (§13) → Anno 117 status (§14) → external
claims (§15) → provenance → (2026-11-27) memory (§16) → pass/submit/streaming priority (§17) → gameplay
tick and G5/G10 (§18) → corrections (§C) → open (§O) → not carried (§N) → proposed ledger rows (§Z). Appendices A/B carry the reproduction commands and the scripts the sources
created.

The two 2026-11-13 §4.4 blocks — the prop/terrain cull expression and the live tier measurement — live
whole and unedited in **§6.4**, because the source placed them under LOD. §5.3 points at them.

### 0.3 CONFLICT register — where the sources disagree, and which one wins

Rule 10 of `docs/RULES.md`: a prior document is a lead; a disagreement is marked CONFLICT with who is
right. These are the disagreements found while merging. Each is restated in place, so a reader who never
reads this table still sees it.

| # | disagreement | sources | winner / why |
|---|---|---|---|
| **C1** | which function owns the thread-priority table | WHERE's map row: "`FUN_1400ca5f0` — priority table (slot 6 = `THREAD_PRIORITY_TIME_CRITICAL`)". The analysis §1.2c puts the table read at `1400ca57e MOVSXD RAX,[RDI+0x10]`…`1400ca593 CALL [0x144ec9468]`; DECOMPILED §1.1 puts `SetThreadPriority` in `0x1400ca400` and gives `0x1400ca5f0` "computes the per-slot totals … caps the sum at 62". | **analysis + DECOMPILED.** `0x1400ca57e` is **below** `0x1400ca5f0`, so it cannot be inside that function; it is inside `0x1400ca400` (thread creation, 495 B). WHERE's parenthetical fact (slot 6 = TIME_CRITICAL) is right; its attribution is not. Kept in §2.2c with both citations. |
| **C2** | is the 117 job pool found? | DECOMPILED §4, cross-game row: "**UNKNOWN — needs recover.** No engine task-pool log string exists in 117". WHERE: "The job pool, in 117. Found by import, not by string … two [GetSystemInfo refs] are inside **`FUN_140425000`** (1,011 bytes) — 117's pool constructor", with the instruction listing at `1404250dd…14042510e`. | **WHERE.** It carries instruction-level evidence and is marked "corrected 2026-11-13". DECOMPILED's row is stale (written before that pass; its own "Later additions" post-dates the index). Both texts are kept; §14.3 uses WHERE. |
| **C3** | are the job-slot names known? | DECOMPILED **G7**: "the eight strings were never dumped; they are the only thing that would name the slots". Analysis §9: "**RESOLVED** (2026-11-13) — `ghidra.ps1 ptrstr 0x145052ff0 10` reads the slot-name array itself: `0 Base`, `1 Background`, `2 UI`, `3 Game`, `4 Network`, `5 AdditionalGame`, `6 Render`, `7 AdditionalRender`". | **Analysis.** G7 is **closed**; it stays in the register (§11) marked `CLOSED 2026-11-13` so the next agent does not re-run a dump for it. |
| **C4** | who owns the 117 benchmark-HUD correction | DECOMPILED §3 says "**Correction to `ENGINE-PERFORMANCE-WHERE.md`**: this is the benchmark HUD object, not the analogue of 1800's CSV writer". WHERE already carries the same correction ("A 117 correction worth keeping…"). | **No factual disagreement** — both agree `halo::CBenchmarkHUDSceneObject 0x141192fb0` is the HUD object and that the 117 statistics anchor is the scope string `rd3d::CStatisticsManager::BenchmarkStopped` `0x145602680`. Only the provenance of the correction is disputed; recorded so neither file is edited to "fix" the other. |
| **C5** | how many functions does 117 have | WHERE: "Project `ghproj_117` … **208,560 functions**". DECOMPILED: "**208,384 / 208,384** functions are 1-byte stubs in `ghproj_117` (`inventory-117\summary.md`)". | **Both kept, different measures.** DECOMPILED's 208,384 is the inventory's measured stub count and names its file; WHERE's 208,560 is the project's function count. The merge states which is which; it does not average them. |
| **C6** | what factor the `Grass` / `Pebble` prop types use | Analysis §4.4(b) instruction audit vs `docs/anno1800/island/ENGINE-VEGETATION-IMPL.md` ("`Grass`, `Pebble` use `d² · PropFadeDistanceMultiplier`"). | **Analysis (CONTRADICTED, kept as such).** `0x141da7005 JBE 0x141da7020` jumps *past* the multiply; effective factor is 1.0. The vegetation doc is outside the three merge sources; its claim is quoted and corrected in §6.4(b) exactly as the source did. |
| **C7** | is the LOD pixel scale `K` known? | Analysis §4.4(c) row: "`radius²` unquantified: … `K` … reads `[0x1462bc5e0+0x18/+0x1c]`, `settings+0xb0`, `settings+0x16c` through a `powf` — none of those read live yet". `docs/audit/CORRECTIONS-2026-11-13.md` §12: "`K` is now closed … **`K = 0.346561`** (= `powf(2, -0.3) * 512/1200`)" at the measured tier (`OV = 1000`, `multiplier = 20`, 3840×2160). | **CORRECTIONS §12 (newer, live-measured, same date).** Carried into §6.4(c) as a clearly-marked cross-reference because it is **not** in any of the three merge sources; the radius ambiguity that remains is kept open with both readings. |

Two smaller corrections the sources make **inside themselves** are preserved rather than re-argued:
the 117 `Source\Components\` count is **327**, not 647 (DECOMPILED §2.1), and the two numeraire
figures `2,033/2,448` vs the histogram's `2,079` in §3.7 count different things (indexed draws minus
instanced vs the `{1: …}` bucket).

---

## 1. Measured costs

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §0 "The measured problem, restated as three separate costs"`
and `§11` (implementation-plan baseline, which restates a second run).

### 1.1 Three separate costs

The brief's numbers, taken from our own run on `colony01_c_01`:

| cost | value | when it is paid |
|---|---:|---|
| `load.terrain` | 62,244 ms of a 77,676 ms run | **once, at load** |
| `terrain.heightsources` | 44,615 ms | once, at load |
| `terrain.colorize` | 5,080 ms | once, at load |
| working set / private bytes | 8.3–13.3 GiB | both |
| managed heap | 7.0 GiB | both |
| tint atlas | 12288 × 12288 RGBA8 = 576 MiB CPU + 576 MiB GPU | both |

Those split into three different engineering problems, and the engine solves each with a *different*
mechanism. Conflating them is the main reason "make it smooth" reads as one huge task:

1. **Load-time CPU work** (the 62 s): whole-island mesh decode, whole-island height-page synthesis,
   whole-island vertex colouring. The engine does essentially none of this on the CPU — it streams pages,
   keeps them compressed, and synthesises normals **on the GPU**, only for pages a visible node needs
   (§4, §6).
2. **Resident memory** (the 8–13 GiB): the viewer keeps every CPU copy; the engine caps residency in
   **bytes** (`0x5000000`) and byte-compresses everything on the GPU (§4).
3. **Per-frame submission** (not yet measured in the viewer, but structurally bounded): one
   `DrawIndexedInstanced(..., 1, ...)` per prop instance, against the engine's (mesh, material) batching
   plus **GPU-culled indirect** submission for the dense cases (§3.7).

The single largest, cheapest win is (1)+(2) in the same change — described in §13.

### 1.2 The implementation-plan baseline — a second run, kept separate

`§11` restates a measurement that is **not** the same run as the table above and must not be mixed with
it: **62 s** `load.terrain` of which **41.9 s** is `terrain.heightsources` (2,637 pages synthesised in
37 s on 16 threads, **2,804 MiB** of float fields kept), **5.6 s** `terrain.colorize` over 1,673,377
vertices, **4.3 s** `terrain.materials`, and a working set of 8.3–13.3 GiB. The engine has **no stage that
corresponds to any of these**: it has no whole-island mesh, no whole-island height field and no
whole-island vertex colouring.

Both figures are kept because they bound the same defect from two runs; a reader who subtracts 41.9 s
from 44,615 ms is mixing runs.

### 1.3 The one landed change — the kernel port's hot loop (measured 2026-11-13 20:16)

The shipped upsample (`terrain_compress.fx:78-105`) was being evaluated with a function call per tap:
16 `Hermite` calls and 64 `MirrorOnce` calls per destination texel, over 735 M texels. Because a band
upsample only ever samples at `(x·0.5 − 0.25, y·0.5 − 0.25)`, the fractional part of each axis alternates
between 0.75 and 0.25, so the four weights are constant per parity and the mirrored source indices can be
hoisted out of the inner loop (`HeightPageSynthesis.UpsampleDouble`, with `SampleBicubic` kept as the
oracle and an equivalence test over random grids). Measured on the same island and command line:

| stage | before | after |
|---|---:|---:|
| `heights … synthesized once` | 37,009 ms | **13,700 ms** |
| `terrain.heightsources` | 41,946 ms | **18,093 ms** |
| `load.terrain` | 60,435 ms | **31,302 ms** |
| whole run (wall) | 71,666 ms | **49,582 ms** |

The frame is **bit-identical** (same PNG bytes, 0 differing pixels at
`--pitch 0.25 --distance 25 --target 314,8,404`), which is the acceptance condition for a kernel
rewrite. 459/459 tests, 0 warnings. This is a 2× on load with no structural change; everything in §13
is still required for the memory and for the remaining time.

### 1.4 The frame budget at 4K Ultra (measured 2026-11-28, CONFIRMED)

The gate is the user's: **4K (3840×2160) at the `UltraHigh` preset, mean frame rate ≥ 100 fps**. The
reference is the game itself on the same machine, 160 fps at the same size and preset.

Command (one live-clock frame benchmark after the screenshot, `ISLAND_FRAME_BENCH`; `tools/annore/re/perf-run.ps1`
holds the `gpu-viewer-slot-*` lock and prints the same lines):

```
IslandViewer --game 1800 colony03_a01_01 --screenshot out.png --size 3840x2160 --warmup 120 --quality UltraHigh
             (ISLAND_FRAME_BENCH=300)
```

| run | size | preset | MSAA | mean fps | interval | GPU | water-ocean |
|---|---|---|---:|---:|---:|---:|---:|
| busiest island | 1280×720 | UltraHigh | 2x | 289.9 | 3.4 ms | 2.55 ms | 1.66 ms |
| busiest island | 1920×1080 | UltraHigh | 2x | 230.2 | 4.3 ms | 3.35 ms | 2.20 ms |
| busiest island | 3840×2160 | UltraHigh | 2x (the preset's Anti-Aliasing 1) | **140.8** | 7.1 ms | 6.18 ms | 3.86 ms |
| same, A/B | 3840×2160 | UltraHigh | Off | **166.8** | 6.0 ms | 5.05 ms | 3.05 ms |
| same, A/B (diagnostic mask cull) | 3840×2160 | UltraHigh | 2x | 138.6–146.5 | 7.2 ms | 5.45–5.89 ms | 3.25 ms |

All rows are the same measurement (`ISLAND_FRAME_BENCH=300` after 120 warm-up frames on the live scene
clock). An earlier row pair used the `--warmup` window instead and is superseded by
`docs/evidence/ANNO1800-PERF-RESOLUTION-CURVE-2026-11-28.md`.

`colony03_a01_01` is the §13.4 island (2,007 props). The live-clock GPU timeline at 4K Ultra decomposes
as: **water-ocean 3.84** + opaque-terrain 0.58 + water-spectrum 0.44 + reflection-terrain 0.33 +
water-prepare 0.32 + opaque-props 0.18 + post-bloom 0.14 + msaa-resolve 0.10 + eye-adaptation 0.09 +
reflection-blur 0.05 + sky 0.04 + the rest ≤ 0.02 = 6.15 ms; geometry 221 draws/frame (69 instanced),
4,006 instances, 392,054 triangles.

Three facts follow, and they are what a further optimization must attack:

- **The frame is GPU-bound and one pass owns it.** `water-ocean` (`_water.Draw`, the shipped
  `psWaterFFT`/`vsWaterFFT` surface) is 62 % of the 4K frame. Terrain is 9 %, props 3 %, the whole
  post chain 3 %. The same pass is 1.66 of 2.55 ms at 1280×720 and 2.20 of 3.35 at 1920×1080, so it is
  the limiting pass at every size (`docs/evidence/ANNO1800-PERF-RESOLUTION-CURVE-2026-11-28.md`).
- **MSAA 2x costs 1.1 ms at 4K** (6.15 → 5.05 ms; water 3.84 → 3.05), i.e. the preset's own
  Anti-Aliasing row is 18 % of the frame. Without it the viewer reaches 166.8 fps, the game's 160.
- **The dry-patch cull is safe but small.** The ocean cascade now skips a patch when every 8 m cell it
  covers is above the sea plane, from the island's own heights with a one-cell guard band
  (`Water/WaterDryCells.cs`). At 1920×1080 it culls 37 of 358 patches and the frame is **bit-identical**
  (0 of 2,073,600 pixels differ); at 4K the water span falls 3.84 → 3.71 ms and the frame rate is inside
  the run noise. The diagnostic nav-mask arm culls more (water 3.25 ms) but cuts wet patches over
  shallow sea. Evidence: `docs/evidence/ANNO1800-WATER-DRYCULL-2026-11-28.md`.
- **The shipped surface uploads its 331 per-call blocks with one Map per frame.** The first
  implementation mapped/unmapped the 4 MiB buffer once per patch; `RecordPatchesShipped` now builds
  the visible list first, writes every 256-byte slot in one pass, then draws. At 960×540 recorded CPU
  is 77.31 → **61.65 ms/frame** (13.0 → **16.4 fps**) with a byte-identical frame; at 4K the frame is
  GPU-bound, so `water-ocean` stays 3.84 ms. Evidence:
  `docs/evidence/ANNO1800-WATER-PER-CALL-UPLOAD-2026-11-29.md`.

Viewer draw count (closes the §12 row): 221 draws/frame at 4K, 194 at 720p, against the engine's
2,269–3,186 across all its passes — so instancing already closed the per-instance draw gap; the
remaining difference is per-pixel work in the water pass.

The gate is `pwsh tools/annore/re/perf-gate.ps1` (defaults: `colony03_a01_01`, 4K, UltraHigh, 300
benchmark frames, 100 fps); it exits 1 below the target. The evidence file with every run is
`docs/evidence/ANNO1800-PERF-4K-ULTRA-2026-11-28.md`.

---

## 2. The job / task system

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §1 (all subsections), audit/ENGINE-PERFORMANCE-WHERE.md`
"Anno 1800 — confirmed map" job-pool rows, and `audit/ENGINE-PERFORMANCE-DECOMPILED.md §1.1` (the
`jobpool.c` body table, reproduced in §10.2).

### 2.1 What owns it

The engine's task system is **not** in `rd3d` and not in `storm` (which is Ubisoft networking). It is
a standalone pool in the `0x1400c8000…0x1400d3000` block with no log-string name, reached through
two globals.

| object | global | evidence |
|---|---|---|
| the job **pool** | `[0x1462bc210]` | `FUN_1400c8fb0` reads it as `pcRam00000001462bc210` and initialises it; every slot block is `pool + 0x340 + slot * 0x1f0` (**CONFIRMED**: `0x1400c9240 IMUL RCX,RAX,0x1f0`, and `FUN_1400cbca0` computes `param_1 + 0x340 + (u64)*param_2 * 0x1f0`) |
| the job **manager** | `[0x1462d6d68]` | `0x1400e47ca MOV qword ptr [0x1462d6d68],RAX` after `0x1443d5968(0x10)`; the object is `{pool ptr, slot id, slot id}` from `0x1400e47c1..0x1400e47c7` (**CONFIRMED**, byte read) |

`FUN_1400c8fb0` is the pool constructor. It:

- stores a 2-byte config word at `pool+0` (`*(u16*)pcRam00000001462bc210 = *param_2`);
- creates a 0x48-byte synchronisation object (`0x1400c8fe0 CALL 0x1443d5968`) whose name record is
  raised by `FUN_1443f16a0(handle, 0x23, &UNK_145052d98)`;
- **sizes and starts the thread pool** (§2.2).

### 2.2 How many worker threads, and where the count comes from

**The count is derived from the logical processor count of the machine. There is no settings field and
no shipped file: the only literal that limits it is a hard cap of 62.** Two functions decide it:

**`FUN_1400ca5f0` — the totals and the cap** (called from `0x1400c918a`, output into the stack array
`auStack_b8[8]`):

```
1400c5f3  CALL qword ptr [0x144ec9488]        ; GetSystemInfo(&si)
1400c5fb  CMP dword ptr [RSP+0x28],0x3e       ; si.dwNumberOfProcessors
1400c600  MOV dword ptr [RSP+0x28],0x3e       ;   capped at 62
```
then for each of the 8 slots `s`:
```c
n = slotCount[s];                                  // set by FUN_1400c8aa0, per slot (see 2.2b)
if (n < 1) { n = 1; if (slotCount[s] + cores > 1) n = slotCount[s] + cores; }
out[s] = n;
```
and finally a reduction loop:
```c
total = out[0]+…+out[7];
while (total >= 0x3f) { out[argmax] -= 1; total -= 1; }    // "if (uVar2 < 0x3f) return;"
```
so **the total never exceeds 62 threads**, and the reduction always shaves the currently-largest
slot.

**`FUN_1400c8fb0` — the two core-derived slots.** These are the only places the core count enters:

```
1400c908a  CALL qword ptr [0x144ec9488]              ; GetSystemInfo  (import record 0x145e513ae = "GetSystemInfo", ordinal 0x2ED)
1400c9098  MOV EBX,0x3
1400c909d  CMP dword ptr [RSP+0x60],EBX              ; si.dwNumberOfProcessors  vs 3
1400c90a6  CMOVL EBX,[RSP+0x60]                      ; EBX = min(3, cores)          -> slot 0
1400c90bb  CALL qword ptr [0x144ec9488]              ; GetSystemInfo
1400c90c1  MOV EAX,[RSP+0x90]                        ; si.dwNumberOfProcessors
1400c90c8  MOV EDI,0x3
1400c90cd  ADD EAX,-0x4
1400c90d0  CMP EAX,EDI
1400c90d2  CMOVG EDI,EAX                             ; EDI = max(3, cores - 4)      -> slot 5
```

**CONFIRMED** at instruction level (import identity proven by reading the name record
`0x145e513ae` → `ed 02` `"GetSystemInfo"` in the engine's own by-name import table at
`0x145e51xxx`).

### 2.2b The actual per-slot counts, read off the call sites

The decompiler renders the eight `FUN_1400c8aa0` calls as one-argument; the disassembly shows each
one carries an explicit `EDX` (thread count) **and** an `R9D` (priority index). This is the whole
table, read from `0x1400c90dc..0x1400c9182`:

| slot | slot block | threads | evidence | priority index |
|---:|---|---:|---|---:|
| 0 | `pool+0x340` | `min(3, cores)` | `0x1400c90e9 MOV EDX,EBX` | 3 |
| 1 | `pool+0x530` | **4** | `0x1400c90f0 MOV EDX,0x4` | 2 |
| 2 | `pool+0x720` | **1** | `0x1400c9105 MOV EDX,0x1` | 4 |
| 3 | `pool+0x910` | **1** | `0x1400c911a MOV EDX,0x1` | 3 |
| 4 | `pool+0xb00` | **1** | `0x1400c912f MOV EDX,0x1` | 3 |
| 5 | `pool+0xcf0` | `max(3, cores-4)` | `0x1400c9151 MOV EDX,EDI` | 3 |
| 6 | `pool+0xee0` | **1** | `0x1400c9158 MOV EDX,0x1` | 6 |
| 7 | `pool+0x10d0` | **4** | `0x1400c916d MOV EDX,0x4` | 5 |

So the split is **fixed by slot, not by core count**, except for slots 0 and 5:

```
total = min(3, cores) + max(3, cores-4) + 12      // = cores + 11 for cores >= 7
```

then reduced to **≤ 62** by `FUN_1400ca5f0`'s loop. On a 16-thread machine that is **27 threads**;
on a 64-thread machine the cap bites. **CONFIRMED** (all eight `MOV EDX` immediates read from the
disassembly).

`FUN_1400ca5f0`'s `if (n < 1)` branch is then a *fallback* for the pool's alternate config
(`pool[1] == 0`, `0x1400c906c CMP byte ptr [R13+0x1],0x0` → `0x1400c90d7 XOR EBX,EBX` /
`0x1400c90d9 LEA EDI,[RBX+0x1]`, i.e. slot 0 gets 0 threads and slot 5 gets 1).

**The eight slot names (2026-11-13, closes DECOMPILED G7).** `ghidra.ps1 ptrstr 0x145052ff0 10` reads
the slot-name array itself: `0 Base`, `1 Background`, `2 UI`, `3 Game`, `4 Network`,
`5 AdditionalGame`, **`6 Render`**, `7 AdditionalRender` — and the ninth slot is not a pointer, so the
array is exactly 8 entries. This confirms slot 6 = the frame thread by name as well as by the
`CMP R15D,0x6` at `0x1400c929a`. **CONFIRMED** (pointer-string read).

### 2.2c Thread priorities

`FUN_1400ca400` loads the priority with a plain int array index, which settles the table (this is the
instruction sequence WHERE attributed to `FUN_1400ca5f0`; see **C1** — `0x1400ca57e` lies inside
`0x1400ca400`, which starts at `0x1400ca400` and is 495 B):

```
1400ca57e  MOVSXD RAX,dword ptr [RDI + 0x10]                    ; the slot's priority index
1400ca582  LEA RDX,[0x140000000]
1400ca589  MOV EDX,dword ptr [RDX + RAX*0x4 + 0x504d2b0]
1400ca593  CALL qword ptr [0x144ec9468]                          ; SetThreadPriority
```
and the table at `0x14504d2b0` is seven ints:

| index | value | Win32 constant |
|---:|---:|---|
| 0 | −15 | `THREAD_PRIORITY_IDLE` |
| 1 | −2 | `THREAD_PRIORITY_LOWEST` |
| 2 | −1 | `THREAD_PRIORITY_BELOW_NORMAL` |
| 3 | 0 | `THREAD_PRIORITY_NORMAL` |
| 4 | +1 | `THREAD_PRIORITY_ABOVE_NORMAL` |
| 5 | +2 | `THREAD_PRIORITY_HIGHEST` |
| 6 | 15 | `THREAD_PRIORITY_TIME_CRITICAL` |

So **slot 6 — the slot the frame thread belongs to — runs at `THREAD_PRIORITY_TIME_CRITICAL`**,
slot 7 at `HIGHEST`, slot 2 at `ABOVE_NORMAL`, slots 0/3/4/5 at `NORMAL`, slot 1 at
`BELOW_NORMAL`. **CONFIRMED** (instruction + byte-read table). This is a deliberate, load-bearing
design choice: the frame thread outranks every worker that could starve it.

### 2.3 How a thread is created

**`FUN_1400ca400(pool, slot, index, slotConfig)`** — one OS thread per `(slot, index)`:

```c
lVar3 = index * 0x20 + *(slotConfig + 0x28);            // per-index record
StringInitFromLiteral(name, slotNames[slot]);           // UNK_145052ff0 + slot*8
if (count > 1) name += "_<index>";                      // FUN_140051040(name, index)
puVar2 = HeapAllocate(0x80);                            // the thread object
*puVar2 = &UNK_145051590;
FUN_1400b0c20(puVar2, name);                            // start it
*(indexRec + 0x18) = puVar2;
lVar4 = *(indexRec + 0x18);
*(indexRec + 0x10) = *(lVar4 + 8);                       // the thread handle
CALL [0x144ec9468](handle, priorityTable[slotConfig+0x10]);   // SetThreadPriority
CALL [0x144ec9478](handle, affinityMask);                    // SetThreadAffinityMask
```
`0x1400ca400`. Import identity: `[0x144ec9468]` → `0x145e5135a` = `6f 05 "SetThreadPriority"`;
`[0x144ec9478]` → `0x145e51382` = `64 05 "SetThreadAffinityMask"`. **CONFIRMED** (byte read of the
name records).

The per-thread **CPU affinity mask** is built in the slot loop of `FUN_1400c8fb0`, and the identity of
each import there is proven by the ordinal+name record it points at:

```
1400c92a8  CALL qword ptr [0x144ec9470]     ; GetCurrentThread   (-> 0x145e5136e, "24 02" GetCurrentThread)
1400c92b4  CALL qword ptr [0x144ec9478]     ; SetThreadAffinityMask (-> 0x145e51382, "64 05")
1400c92be  CALL qword ptr [0x144ec9470]     ; GetCurrentThread
1400c92d1  CALL qword ptr [0x144ec9468]     ; SetThreadPriority  (-> 0x145e5135a, "6f 05")
1400c92d7  CALL qword ptr [0x144ec9458]     ; GetCurrentThreadId (-> 0x145e5133c, "25 02")
```
and for **slot 6, index 0** the *calling* thread is used instead of a new one —
`0x1400c929a CMP R15D,0x6` guards that branch, and `*(indexRec + 0x10) = GetCurrentThreadId()`.
**CONFIRMED**: the thread that initialises the pool becomes worker 0 of job slot 6, so the frame
thread is itself a pool worker and can drain jobs. Combined with §2.2c, that thread is the only
`THREAD_PRIORITY_TIME_CRITICAL` one in the process.

### 2.4 How a thread registers itself, and the thread-id space

**`FUN_1400c9920(pool, slot, affinity)`** registers the *calling* thread:

```c
lVar10 = pool + 0x340 + slot * 0x1f0;                  // the slot block
if (affinity & ((1L << ((slotBlock[0x30]-slotBlock[0x28]) >> 5 & 0x3f)) - 1) == 0) return -1;
uVar1 = pool[0x1368]; pool[0x1368] = uVar1 + 1;        // <-- the thread id: a flat counter
if (uVar1 >= 100) return -1;                           // <-- cap 100
puVar4 = pop a 0x70-byte record from the free list at pool+0x12e8;
*puVar4 = uVar1;                                       // +0x00 thread id
puVar4[1] = slot;                                      // +0x04 job slot
*(u64*)(puVar4+2) = affinity << (slotBlock[0x20] & 0x3f) & slotBlock[0x18];  // +0x08 wait mask
*(u8*)(puVar4+4) = 0;                                  // +0x10 "already ran" flag
pool[0x20 + uVar1*8] = puVar4;                         // the per-thread table
n = slotBlock[0x1d0]++; slotBlock[0x40 + n*4] = uVar1; // the slot's thread-id list
```
`FUN_1400c9920`. So: **at most 100 threads**, ids assigned in registration order, and each slot keeps
the list of its own thread ids at `slotBlock+0x40` — which is exactly the list the steal loop walks
(§2.6). **CONFIRMED**.

### 2.5 How work is submitted

**`FUN_1400ca070(pool, slot, job, arg4, arg5)`** — `0x1400ca070`:

```c
(**(*job + 8))(job);                                   // job->vtable[1] = prepare
if (pool[0x1368] <= slot) return;                      // thread-id range check
lVar1 = pool[0x20 + slot*8];  if (!lVar1) return;       // the target thread record
… spin/sleep while the target is busy on a foreign thread id (up to 0x800 iterations) …
node = FUN_1400cc820(pool + 0x1310);                   // pop a 0x28-byte job node from a pool
LOCK; pool[0x1330] += 1;                               // enqueued counter
node[0x20] = arg5; node[0x08] = 0; node[0x10] = job; node[0x18] = arg4;
FUN_1400ca250(pool, lVar1, node);                      // push to the target
```
`FUN_1400ca250` then picks **which of the two queues** the node goes into, from a property of the
job itself:

```c
if ((**(*node + 0x10) + 0x20))() == 0)  FUN_1400cb2b0(worker + 0x28, node);   // private queue
else { push node onto the vector at worker + 0x50;
       if (count > 1) FUN_1400cca60(worker + 0x50, count-1); }               // stealable deque
```
`FUN_1400ca250`. So a job carries its own “may I be stolen?” answer in `job->vtable[0x20]`, and the
stealable side is a **binary heap keyed by the same predicate** — `FUN_1400cca60` is a textbook
sift-up:

```c
lVar3 = (i-1) >> 1;
lVar1 = parent -> priority();  lVar2 = node -> priority();
if (lVar2 <= lVar1) { heap[i] = node; return; }        // heap property restored
heap[i] = heap[lVar3];  i = lVar3;                      // else bubble the parent down
```
`FUN_1400cca60`. The private side is a bounded ring buffer (`FUN_1400cb2b0`: `mask = 2*cap-1`,
head/tail at `+0x18`/`+0x20`, grow by doubling, `HeapAllocate(0x10)` per pair of slots).

### 2.6 How a worker picks work, steals, and what it waits on

**`FUN_1400caca0`** is the thread body: `while (pool[0x1374] == 0) FUN_1400cbca0(pool, self, 1, …)`.
`pool+0x1374` is the "stop" byte.

**`FUN_1400cbca0(pool, self, run, …)`** is the scheduler step. Its structure, from the decompiled
body:

1. `lVar11 = pool + 0x340 + *self * 0x1f0` — the slot block; `*self` is the job slot, and it is
   rejected when `< 8`.
2. `uStack_50 = slotBlock[0x1d0]` — how many threads this slot has (or `1` when forced).
3. It walks **the other threads of the same slot**: `uVar13` indexes `slotBlock + 0x40 + i*4`
   (the thread-id list `FUN_1400c9920` built), skipping its own index, and
   `pool[0x20 + id*8]` is each peer's record. It only touches a peer whose wait mask intersects its
   own: `(*(u64*)(peer + 8) & selfMask) != 0`.
4. From the peer it takes `peer + 0x50` (the *stealable* heap) or `peer + 0x28` (the private queue),
   pops, and if the job's state byte says it may run, executes it via `FUN_1400ca810(pool, job,
   peerRecord)`.
5. If nothing was found it **parks**: `FUN_1400d2100(slotBlock + 0x1d8, mask | 0x4000…)` and
   `FUN_1400d2100(pool + 0x10, mask | 0x4000…)`.

**The wait primitive is a condition variable with a 10 ms timeout**, not a busy loop and not an
event object:

```c
void FUN_1400d2100(handle, mask) {
  EnterCriticalSection(handle + 8);
  while ((mask & *(u64*)(handle + 0x40)) == 0)
      (*[0x144ec94xx])(handle + 0x30, handle + 8, 10);   // SleepConditionVariableSRW(..., 10 ms)
  … clear the mask …
  LeaveCriticalSection(handle + 8);
}
```
`FUN_1400d2100`, and its counterpart `FUN_1400d2090` ORs the bits into `handle+0x40` and then calls
`WakeConditionVariable`/`WakeAllConditionVariable`. The address the decompiler prints as
`0x5e517cc` is the **RVA of the ordinal+name record** (`base + 0x5e517cc = 0x145e517cc`), i.e. an
entry of the engine's by-name import table, not a call site.

So the completion model is a **64-bit mask per thread**, and a job's completion is signalled by
OR-ing a bit into the waiter's mask — `FUN_1400d2090(pool+0x10, mask)` after a job finishes
(`0x1400cbca0`, the `bVar4` arm). That is also why a job can be "run on any thread in the slot":
whoever finishes it signals the mask that the submitter is blocked on.

### 2.7 What this means

- **The engine's load work is spread over `cores + 11` threads (capped at 62) on 8 job slots, with
  work stealing, and the frame thread is one of them (slot 6 worker 0, at
  `THREAD_PRIORITY_TIME_CRITICAL`).** There is no "load thread then swap" step: the island loader
  posts command-stream records (§3.1) and the frame thread runs the handlers.
- **Priorities are explicit, not inherited**: `SetThreadPriority` from table `0x14504d2b0` and
  `SetThreadAffinityMask` per thread — the engine pins its workers and outranks them all with the
  frame thread.
- `rdgs::CSessionLoaderJob::Execute` (`0x140731c40`) is a *pool job*: one vtable reference only
  (`0x1450c5488`, slot 2), i.e. it is dispatched by the pool, not called
  (`docs/anno1800/engine/ENGINE-SESSION-LOADER-JOB.md` §Evidence). Confirmed there, and consistent
  with §2.5's `job->vtable[1]` prepare call.

---

## 3. The render frame structure, and draw submission

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §2 "The render frame structure" and §6 "Batching and draw
submission"; audit/ENGINE-PERFORMANCE-DECOMPILED.md §0.3 (the dispatcher) and §1.2/§1.5 (the `frame.c`
and `props_batch.c` body tables, reproduced in §10.3 and §10.6).`

### 3.1 The order of one frame

Two already-recorded facts bound the frame: the per-thread command queues
(`rd3d::CMessageQueue`, vtable `0x1451f1a60`, drain `FUN_141c45f30`,
`docs/anno1800/readers/READER-COMMAND-STREAM.md`) and the engine object sweeps
(`docs/anno1800/engine/ENGINE-ARCHITECTURE.md` §"The render loop"). The frame order is:

```
FUN_1400e83b0                                    the host tick
  0x1400e8506 MOV EDX,0x1 / CALL 0x141c44880     commit slot 1  (write buffer -> read buffer)
  0x1400e851d CALL 0x1400e8640                   post this frame's commands + flush markers
  0x1400e8522 XOR EDX,EDX / CALL 0x141c44880     commit slot 0
  0x1400e8562 CALL 0x141c44be0                   the render tick: drains (+0xf8)[i], +0x158, (+0x88)[0]
```
(`READER-COMMAND-STREAM.md` §4.5 step 4, re-checked here in the disassembly.)

`FUN_141c44be0` calls `FUN_141c45f30(manager, queue, slot, last)` for each slot; that loop is
`next()` → `FUN_141c46150(manager, opcode)` → jump table `0x141c53648` (0x153 entries, opcodes
`0..0x152`) → `rd3d::CRenderInterface::Process*`. **CONFIRMED** (`0x141c4616f CMP EDX,0x152`,
`0x141c46184 MOV EDX,[RCX+RAX*4+0x1c53648]`, `0x141c4618e JMP RDX`).

Inside that dispatch, frame-level work is ordered by `CRenderEngine_BeginFrame 0x141c40ce0` and
`CRenderEngine_EndFrame 0x141c412f0`:

| step | where | evidence |
|---|---|---|
| 40 managers, `BeginFrame` | `engine+0xf0 + i*8`, `i < 0x28`, vtable `+0x40` | decompiled body: `plVar16 = (…) + 0xf0; lVar21 = 0x28;` then `(**(code **)(*(longlong *)*plVar17 + 0x40))()` |
| 26 renderers, `BeginFrame` | `engine+0x230 + i*8`, `i < 0x1a`, vtable `+0x40/+0x48/+0x50` | decompiled body: `plVar17 = (…) + 0x230; lVar24 = 0x1a;` (the `0x1a` literal is loaded twice) |
| pass graph entry | `FUN_141c41f80(engine)` | `0x141c41520 CALL 0x141c41f80` |
| **present** | `CALL [RAX+0xb0]` on `[0x1462bc820]` | `0x141c41608` load, `0x141c41622` call |
| finalize | managers `+0x60`, renderers `+0x58/+0x60/+0x68` | same loops, next slot in each |

### 3.2 The pass list

**`FUN_141c42170`** is the pass-list executor and it matches the shape AGENTS.md records:

```c
plVar13 = *(longlong **)(param_2 + 0x10);          // 0x141c42170 first iterator load
plVar1  = *(longlong **)(param_2 + 0x18);          //   …end
do {
    plVar2 = *plVar13;                              // the pass
    if (plVar2 && *(char *)(plVar2 + 0xd)) {        // enabled
        plVar3 = plVar2[3];                         // the pass state object
        (**(code **)(*plVar3 + 0x248))(plVar3, (int)plVar2[1]);   // bind
        cVar9 = (**(code **)(*plVar2 + 0x28))(plVar2);             // execute
        … per-pass renderer callbacks from engine+0x230 + kind*8 (vtable +8 gate) …
    }
    plVar13++;
} while (plVar13 != plVar1);
```
So: **`ctx+0x10..+0x18` is the pass list, `pass->vtable[0x248]` binds, `pass->vtable[0x28]`
executes.** **CONFIRMED** (decompiled body; the `+0x28` slot is reached by a direct indirect call,
the `+0x248` bind precedes it in the same block).

### 3.3 Where the frame is paced

The present call is:

```
141c41608  MOV RCX,qword ptr [0x1462bc820]        ; the device object
141c4160f  MOV RAX,qword ptr [RCX]
141c41612  CMP qword ptr [RDI + 0x388],R13        ; engine+0x388 = "loads in flight" counter
141c41619  SETZ R9B
141c4161d  XOR R8D,R8D
141c41620  XOR EDX,EDX
141c41622  CALL qword ptr [RAX + 0xb0]            ; device->vtable[0x16] = Present(this, 0, 0, !loading)
```
`CRenderEngine_EndFrame 0x141c412f0`. The wrapper is called with `EDX=0` (the SyncInterval argument)
and `R8D=0`; this is the engine's **own** wrapper slot, not the DXGI call. The DXGI `Present` is issued
by `FUN_141d453d0` (`CDevice3D12` vtable slot 6, the only caller of the swapchain's `Present`), which
reads the value from the graphics settings:
`141d45422 MOV RAX,[0x1462bc5e8]` / `141d45429 MOV EDX,[RAX+0x70]` / `141d4542c CALL R9` =
`IDXGISwapChain::Present(SyncInterval = settings+0x70, PresentFlags = 0)`; `FUN_141c35770`
(`ApplyAndClamp`) clamps it to **0 or 1**. **CONFIRMED** (`ANNO1800-18-CAMERA-WINDOW-INPUT.md` §4.3,
`ANNO1800-17-GRAPHICS-SETTINGS.md` §3.9.6; C17). **Correction 2026-11-28:** `CRenderInterface::ApplyFrameParams
0x141c42600` is **not** the frame-params collector. Decompilation shows it copies a 0x40-byte
**quality record**, calls `FUN_141c35770` (writes quality fields `+0x4c..+0x7c` and flags `+0x1b0`) and
`FUN_141d0dd30` (device quality); it contains no viewport/VSync/frame parameters. The earlier
attribution is withdrawn. The `engine.ini` V-Sync option is the configuration behind that field
(`ANNO1800-17-GRAPHICS-SETTINGS.md` §3.9.6/§5.5); it reaches the swap chain at `141d45429`. No engine
frame limiter or adaptive quality exists (§8.3).

**There is no frame cap in the code examined**: nothing in `BeginFrame`/`EndFrame` sleeps or
blocks on a timer. The only time-related waits are the job-system condition variables of §2.6.

### 3.4 What the frame thread waits on, in one line

The frame thread is job-slot-6 worker 0 (§2.3). Its waits are, in order: the slot queues
(`FUN_141c45f30` over the per-thread `CMessageQueue` buffers), then — if a pass or a load needs a
result another thread produces — a **bit in a 64-bit mask with a 10 ms condition-variable timeout**
(`FUN_1400d2100`). It does not wait on `Present` (no `WaitForSingleObject` on the swap chain was
found on the present path) and it does not wait on any file I/O: file loads are resource-handler
jobs (`FUN_141f78490`, §4).

### 3.5 The message dispatcher is one 55,876-byte function, and its decompile fails

`Source: audit/ENGINE-PERFORMANCE-DECOMPILED.md §0.3` — this is a fact about the *dumps*, not a code
mystery, and it changes how the handler list must be read.

`ProcessRenderMessage 0x141c46150` is `// DECOMP FAILED` in `frame.c`. The `.pdata` settles what it
is: **exactly one `RUNTIME_FUNCTION` starts in `0x141c46150..0x141c53ba0`** — the one at
`0x141c46150`, **55,876 bytes long**. So the 339-entry jump table at `0x141c53648` does **not** jump
to 339 separate functions; it jumps to 339 basic-block regions **inside one compiler function**, which
is why the decompiler gives up on it. The `rd3d::CRenderInterface::Process*` names in the jump table
name *regions*, not functions, and no `decomp` of an individual handler is possible without
`disasm`-ing the region. (Method: one pass over `pdata-1800.tsv` filtering
`0x1c46150 ≤ begin < 0x1c53ba0` → 1 hit.) Note: §3.1's "0x153 entries" and this paragraph's
"339-entry" are the same table — 0x153 = 339 — counted once as a jump-table bound and once as an
entry count.

### 3.6 Batching: the merge key

`rd3d::OptimizeProps 0x141df4470` merges prop instances that share **both** the mesh and the
material:

```c
if ((lVar1 != 0) && (*(int *)(lVar2 + 0x78) == *(int *)(lVar1 + 0x78))) {     // same material id
    if (*(longlong *)(lVar2 + 0x38) != *(longlong *)(lVar1 + 0x38)) {          // different mesh ptr
        if (FUN_141f07120() == 0) goto next;                                   // value-equality test
    }
    … push lVar1 onto the merge list …   (>=2 candidates -> FUN_141df3d90 + FUN_141cbe7f0)
```
So the batching key is **(mesh, material id)**. **CONFIRMED** (decompiled body; `+0x38` mesh pointer,
`+0x78` material id, both used as the key at the same site).

DECOMPILED §1.5 adds where that function lives: it logs under
`Common\Utilities\Config\ConfigOptimizer.cpp` (`0x1452022b0`), so **the batching code is in
`ConfigOptimizer.cpp`, not a props file** — a reader searching for it should use that log scope
(CONFIRMED file↔function pair, §10.9).

### 3.7 What a "render job" is, and how many draws a frame issues

There is **no `RenderJob` class** in the binary (a scan for `RenderJob` over `strings.tsv` returns
nothing). The engine's unit of submitted work is:

1. **CPU side:** a record on a per-thread `rd3d::CMessageQueue`, consumed by
   `FUN_141c46150`'s opcode switch (§3.1). One record is a whole *document*, not a draw:
   `0x83 SESSION_LOAD_ISLAND` carries a document id and its path.
2. **GPU side:** per-pass **instance buffers plus an indirect-argument buffer**, produced by the
   compute culler of §5.2 and consumed by `ExecuteIndirect`.

So "a render job" in the engine is *"make this resource resident"*, and the draw is assembled on the
GPU from whatever is resident and visible.

From the replay dumps (read-only; `tools/rdc/README.md`, no game launched):

| capture | frame records | `DrawIndexedInstanced` | …of which instanced | `DrawInstanced` | `Dispatch` | `ExecuteIndirect` | instances drawn | max instances in one draw |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `m01_frame18345` (Old World, moderate) | 2,506 | **2,269** | 236 (10.4 %) | 20 | 71 | **146** | **35,141** | 9,216 |
| `anno1800_frame125265` | 3,571 | **3,186** | 738 (23.2 %) | 113 | 82 | **190** | **84,378** | 9,216 |

Source: `anno1800_frame*.rdc.draws.jsonl`, counted per record over `call` / `instances` /
`dispatch`. Instance histogram on `m01_frame18345`: `{1: 2079, 2: 63, 4: 41, 5: 26, …}`.

Two things this measures, and one it refutes:

- **the engine still issues ~2,000–2,500 single-instance indexed draws per frame.** Batching is by
  (mesh, material id) and many groups have one instance, so "the engine instances everything" is
  false — do not build a plan on it.
- **the bulk of the geometry goes through 146–190 `ExecuteIndirect` calls**, each carrying an
  argument buffer whose instance count was produced on the GPU (`<294, 164>`, `<216, 165>`,
  `<1140, 18>` …) and reaching **35,141 / 84,378 instances**, with 9,216 in a single draw.
- the frame spans **16–17 render targets** and **104–129 shader modules**, so any viewer
  draw-count comparison must be per pass, not per frame.

---

## 4. Streaming and residency

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §3 (all subsections); audit/ENGINE-PERFORMANCE-WHERE.md`
streaming/residency rows; `audit/ENGINE-PERFORMANCE-DECOMPILED.md §1.3` (streaming body table, §10.4),
`§1.7` (texture layer, §10.8), `§1.8` (residency, §10.9) and the "Later additions" C body of the budget
test.

This is the area with the most existing evidence; what follows records the numbers *and* the unit of
each number, because the viewer's mismatch is a unit mismatch.

### 4.1 Three separate throttles

| stream | throttle | evidence |
|---|---|---|
| island **mesh** pages (`.tmc`) | **at most 3 page loads in flight** | `0x141dde030`: `if (… \|\| *(int *)(lVar1 + 0x3088) < 3)` then `*(int *)(lVar1 + 0x3088) += 1` |
| **height** pages (`.ctt`) | **at most one every two ticks** | `else if (*(uint *)(param_1 + 0xd8) <= *(uint *)(DAT_1462d7748 + 1000))` … `*(int *)(param_1 + 0xd8) = *(uint *)(DAT_1462d7748 + 1000) + 2;` (`0x141dcfb40`) |
| island document / props | **priority only** — `0x70` island + pages, `0x60` props | `FUN_141f78490(jobMgr, path, owner, 0, page, 0x70, …)`; `FUN_141e91ed0` submits `.prp` and `.brp` at `0x60` |

`DAT_1462d7748` is the engine's tick/frame counter block (+1000 = frames). **CONFIRMED**
(`docs/anno1800/engine/ENGINE-STREAMING.md` §1.3–1.4 gives the same two sites; re-read here).

### 4.2 The residency budget and its unit

```
14f993842  CMP dword ptr [RDI + 0x24],0x5000000
14f993849  JLE 0x14f99394f
```
`0x5000000` = 83,886,080 B = **80 MiB**. **CONFIRMED** (immediate read out of `.text1`).

The counter it compares, `cache+0x24`, is **not file bytes and not RGBA texels**: it is the sum of
each page's chunk buffer bytes, computed by `FUN_141ddc1a0`:

```c
lVar7 += (u16 index buffer end - begin) ;            // * 2 bytes
lVar8 += (vertex buffer end - begin) & ~0xf;         // 16-byte stride
lVar6 += (record buffer end - begin) / 0x70 * 0x70;  // 0x70-byte records
```
`FUN_141ddc1a0`. So **the 80 MiB is compressed mesh payload: u16 indices, 16-byte vertices and
0x70-byte records.** It buys many more pages than 80 MiB of RGBA would.

**The budget test in C** (`DECOMPILED`, "Later additions", from the swept `residency_sweep.c`;
`+0x24` is the payload byte counter and `+0x20` is the "has a budget" flag):

```c
if ((*(char *)(lVar3 + 0x20) != '\0') && (0x5000000 < *(int *)(lVar3 + 0x24))) {   // residency.c:223
```

**Whether the budget is adjustable is INFERRED no:** `0x5000000` appears only as the immediate at
`0x14f993842`; no config read was found feeding `cache+0x24`'s limit (`ENGINE-STREAMING.md`
UNKNOWN 8, unchanged).

### 4.3 The eviction rule is LOD-aware, not plain LRU

The eviction runs inside the page-job completion, `0x14f9937f0`:

```c
FUN_141ddc310(cache, page);                       // touch -> MRU, += bytes
if (cache[0x20] && 0x5000000 < *(int *)(cache + 0x24)) {
    walk the LRU list from the tail;
    for each page:
        level = *(u32*)(page + 0x14);
        if (level >= levelCount) break;                                  // evict this entry
        if ( ((baseRes << level) * scale + 0.5) < 128 && level != levelCount - 1 ) break;   // evict
        /* otherwise: this page is required by the LOD rule -> skip it, keep walking to MRU */
    FUN_141ddc430(cache, page);                   // -= bytes, unlink, free
    FUN_141dde190(page->island, page);            // release the page record + chunks
}
```
The engine's own form of the two tests is
`if ((uVar7 <= uVar2) || ((((float)(uint)(*(int *)(*(longlong *)(lVar5 + 0x40) + 0xac) <<
((byte)uVar2 & 0x1f)) * *(float *)(*(longlong *)(lVar5 + 0x40) + 0xb0) + 0.5) < 0x80) && (uVar2 !=
uVar7 - 1))) break;` — i.e. **evict** when the page's level is at or above the level count, or when
it fails the load rule of §4.4 and is not the last level.
**CONFIRMED** for the rule shape and the 80 MiB compare; the level-count term (`uVar7`) is computed
through an obfuscated multiply in `.text1` and is **INFERRED** to be the level count (stride `0x28`,
the same stride used at `0x141ddcd00`/`0x141dde190`/`0x141ddced0`).

The consequence is the important part: **the engine evicts exactly the pages its LOD rule does not
require, and keeps the ones it does.** A plain LRU (ours) can evict a required page first.

### 4.4 Which page levels exist at all is a rule, not a constant

```c
level L is requested iff ( (baseRes << L) * scale + 0.5 ) > 127, or L is the last level
```
`0x141ddcd00`, with `baseRes = *(int*)(island + 0xac)` and `scale = *(float*)(island + 0xb0)`.
Both are island data; their names are **HAVE** (reconciled 2026-11-28): `+0xac` = **cell size**,
`+0xb0` = **unit scale**, with `+0xa4/+0xa8` = cells and `+0xb4` = divisor
(`ANNO1800-09` §11.3 depth formula `(island+0xac << lod) * island+0xb0`; `ANNO1800-10` field table).
**Producer HAVE (2026-11-28):** `CTerrainIsland::Init` `0x141dd5f60` copies the descriptor's first
three qwords into the island — `0x141dd5f8d` stores `param_2[0]` at `+0xa4` (cells), `0x141dd5f98`
stores `param_2[1]` at `+0xac` (cell size + unit scale) and `param_2[2]` at `+0xb4` (divisor). The
serializer `CTerrainIslandSerializeBinary` has no store there, so the values are the **runtime island
descriptor**, not `.a7minfo` fields.

### 4.5 The request is issued from the culling loop

This is the mechanism that matters most for the viewer. In
`ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00` (the per-node visibility test, §5), the
height page a node needs is requested **inside the test**:

```c
uVar11 = ((cell & 0x7ff) * iVar10) / uVar13;         // page x for this node
uVar4  = (((cell >> 0xb) & 0x7ff) * iVar10) / uVar13;// page y
FUN_141dcfb40(param_1, &lStack_60, uVar11, uVar4, uVar15);   // <-- the .ctt request
plVar6 = plStack_58;
if (plVar6) { if ((**(*plVar6 + 0x10))(plVar6)) { … } }      // page ready?
```
So a page is only asked for when a node that is about to be drawn needs it. **Streaming is
demand-driven from the visibility test**, not from a pre-pass over the island.

### 4.6 Textures: the TMMU, and why it is in a different class

Already fully recorded in `docs/anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §1–1c
(budget `TMMU_ComputeBudget 0x141dec590` from `DXGI_ADAPTER_DESC.DedicatedVideoMemory`; per-frame
`TMMU_Update 0x141dec6f0`; downgrade idle threshold `0x96` = 150 frames at
`0x141ebb0d6 mov qword ptr [rsi+0x108],0x96`; at most 4–5 upgrades in flight). The points that
matter here:

- **every texture ships and stays block-compressed**, and starts *below* full level;
- the upgrade is **deferred, never forced** — that is the "Deferred Upgrade Requests" counter;
- therefore a texture-quality change costs frames, not a stall.

`DECOMPILED §1.7` adds the boundary: `texture_streaming.c` (`141ec0000..141ee0000`) is **the texture
object layer, not the TMMU**; the budget/update functions lie **below** `0x141ec0000` and are in no
dump (gap **G2**).

---

## 5. Culling and occlusion

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §5 (all subsections) and the cull half of §4.4(c);
audit/ENGINE-PERFORMANCE-DECOMPILED.md §1.4` (the `culling_batch.c` body table, reproduced in §10.5).

### 5.1 Terrain: a priority heap with a chunk budget

`SelectVisibleTerrainChunks 0x141da64b0`:

```c
uVar8 = settings[0x170];                                  // the chunk budget
if (scene[0x1d8]) uVar8 = 9999;                            // TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME
scene[0x1a8] = uVar8;
… push every root node onto a heap (comparator at scene+0xb0) after node->P += 1000.0 …
while (heap not empty) {
    node = heap_pop();
    if (node->visibility == 0) { push its children; }
    else {
        …the visible-node path…
        if (scene[0x1a8] <= scene[0x1ac]) goto next;       // <-- BUDGET: stop accepting
        push node onto the visible list (scene+0xd0); scene[0x1ac]++;
    }
}
```
**CONFIRMED** (decompiled body; the budget check is `if (*(uint *)(param_1 + 0x1a8) <= *(uint
*)(param_1 + 0x1ac))`). So the engine does not merely cull: it **caps the number of chunks drawn
per frame** at `settings+0x170`, and the `+1000.0` added to `P` before the heap push is a
cross-frame priority bias (**INFERRED**: it makes a node that was cheap to draw last frame sort
later this frame; the exact intent is not proven).

Per node, the actual test is `ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00`, called from
inside `SelectVisibleTerrainChunks` for every node whose flags carry `0x5000`
(`if ((*(uint *)((longlong)plVar17 + 0xc) & 0x5000) != 0)`):

- it iterates the node's **height-page levels** (`+0xb8..+0xc0`, stride `0x50`) and keeps the first
  page that fits the level (`uVar2 <= (1 << level) + (levelCount - 1) >> level`);
- requests that page (§4.5);
- tests the page's ready flag `(**(*page + 0x10))(page)`;
- returns a fade `*param_4 = (island[0x48] / (uVar13 * uVar2)) * uVar2` and the page cell into
  `*param_5`.

So **a terrain node is "visible" only when its height page is resident** — culling and streaming are
the same loop. That is the structural reason the engine never needs a whole-island height build.

### 5.2 Props and models: GPU instance culling with indirect draw args

The CPU does **not** cull prop instances. Two shipped compute shaders do, and their resource names
are in the binary:

| shipped file | resource names | constant buffer |
|---|---|---|
| `data/shaders/fx/prop_culler.fx` | `PropGPUCull_Input`, `PropGPUCull_InputDrawArgs`, `PropGPUCull_DrawArgs`, `PropGPUCull_Output`, `cPropGPUCulledInstanceData` | `cbPropCull` (`0x145210518`), `cbPropCulledRender` |
| `data/shaders/fx/model_culler.fx` | `ModelGPUCull_Input`, `ModelGPUCull_InputDrawArgs`, `ModelGPUCull_DrawArgs`, `ModelGPUCull_Output`, `cModelGPUCulledInstanceData` | `cbModelCull` (`0x14520e340`) |

Evidence: the wide strings `0x1451ffb10` = `data/shaders/fx/prop_culler.fx` and `0x1451fe050` =
`data/shaders/fx/model_culler.fx` (both UTF-16 in `.xtext`); the resource-name strings at
`0x1451fe0c8`, `0x1451ffaf8`, `0x1451fe1d0`, `0x1451ffb50`; the constant-buffer names are xref'd
from `0x141f082f1` (inside `FUN_141f07fc0`, the prop-cull setup) and `0x141ed6a51` (inside
`FUN_141ed6720`, the model-cull setup). **CONFIRMED** for the existence and naming; the dispatch
site was not decompiled (§12).

**Deep scan 2026-11-28.** `FUN_141f07fc0` binds the four cull resources plus the constant block:
`cInputObjects` (`0x14520e2a0`), `cInputDrawArgs` (`0x14520e2b0`), `cOutputObjects` (`0x14520e2c0`),
`cDrawArgs` (`0x14520e330`) and `cbPropCull` (`0x145210518`). The input buffer is created in
`0x141da0fde..0x141da1180`: count
`trunc(10240*(1+0.15*vd²)*(0.5+0.01*pct)*(1+0.4/f²))`, doubled when `DIL != 0`, element stride
**0x60** (96 B), name `PropGPUCull_Input` (`0x1451ffaf8`), handle at `[RSI+0xc0]`; a second buffer
`2048*(1+0.15*vd²)` uses stride `0x10`. The prop renderer `FUN_141da1800` binds the culled instance
data (`cPropGPUCulledInstanceData`, `0x1451ffb50`). The cull **pass vtable is `0x1451fc0d0`**:
`[4] FUN_141da04c0` (pass setup), `[6] FUN_141da0540` (loads `prop_culler.fx` into `+0xb8`),
`[7] FUN_141da0750` (release path), `[12] FUN_141da0910` (submits through `FUN_1400ca070` /
`FUN_141cecd10`), and `[14] FUN_141da0ad0` (binds the output resource at `+0xe0`). The exact
`Dispatch` instruction is still not singled out; those three functions are the remaining link.

The capture proves they feed the GPU draw:

```
[0] arg0: IndirectDrawIndexed(<294, 164>)
[0] arg0: IndirectDrawIndexed(<216, 165>)
[0] arg0: IndirectDrawIndexed(<1140, 18>)
```
— 146 such arguments in `m01_frame18345`, 190 in `anno1800_frame125265`. These are
`ExecuteIndirect` argument buffers, and the instance counts (164, 165, 18 …) are the culler's
output. **CONFIRMED** (measured from the replay dumps, §3.7).

### 5.3 Frustum test and occlusion

- **Frustum**: the per-node test is the sphere/box test inside
  `ComputeTerrainNodeVisibilityAndTransform`; the main-camera bit `0x4000` is written into the node
  from `0x141de2cfa MOV EAX,0x4000` / `0x141de2cff CMOVNZ EBX,EAX` on the main-camera visibility
  code (`ENGINE-TERRAIN-SCENE-GRAPH.md` §1).
- **Occlusion**: **no hi-Z / occlusion-cull pass was found.** The only "Z reduction" in the binary
  is the **shadow/SDSM** partition reduction — `Z_REDUCTION_THREADGROUP_DIM` 16,
  `Z_REDUCTION_THREADGROUP_SIZE` 256, `Z_REDUCTION_TILE_SIZE` 128
  (`docs/anno1800/engine/SHADER-DEFINE-TABLE.md:190-192`, `0x141da1bf3`), used with
  `csReduceLightBounds`. A search for `hiZ`, `HiZ`, `occlusioncull`, `OcclusionCull` over
  `inventory\strings.tsv` (110,261 strings) returns **no** engine symbol. An absence claim only:
  *not found in the code paths and the string inventory examined.*
- **Prop instance culling** is the GPU culler of §5.2; the CPU-side prop cull is the
  **0.7 projected-size test that runs before any buffer is created**:

```
141cd8bc3  MOVSS XMM0,[0x14550d794]     ; 0.7f
141cd8bcb  COMISS XMM0,XMM1
141cd8bce  JA 0x141cd8c26               ; extent product < 0.7 -> skip only the CLowPolyData::Add loop
```
`0x141cd8a30` (`ENGINE-STREAMING.md` §2.4).
The 0.7 test keeps a small object out of the low-poly/distance-cluster data; the prop mesh is **still created** (`141cd8c26 MOV SIL,1`).

- **The per-instance prop/terrain cull expression** (the multiplier, the type branch, the radius and
  the `min()`) is §6.4 — it is the same cull, examined at instruction level under LOD.

---

## 6. LOD

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §4 "LOD" including §4.4 verbatim, with the two 2026-11-13
passes; audit/ENGINE-PERFORMANCE-WHERE.md` LOD rows; `audit/ENGINE-PERFORMANCE-DECOMPILED.md` gap **G1**
(the LOD block is outside every dump, §11).

There are **two** LOD systems, and the viewer conflates them.

### 6.1 Chunk mesh level — a quadtree split on projected size

`RefreshTerrainQuadTree 0x141de1e90` → `CreateTerrainQuadNode 0x141de21d0`. The predicate is a
**projected size in reference pixels**, not a distance
(`docs/anno1800/engine/ENGINE-TERRAIN-SCENE-GRAPH.md` §2.1 gives the full instruction list; the
decisive lines are re-stated here):

```
141de2c80  MOVSS XMM1,[0x14550d460]     ; 0.001
141de2c8d  MAXSS XMM1,XMM0              ; max(0.001, d)
141de2c91  MULSS XMM1,XMM10             ; * 2 tan(fov/2)
141de2c96  DIVSS XMM2,XMM1              ; geometric error / (2 tan d)
141de2ca0  CALL  0x141de3b60            ; K = GetTerrainLodPixelScale
141de2cab  DIVSS XMM6,XMM0              ; P = (error / (2 tan d)) / K
141de2cb7  COMISS XMM0,XMM6             ; 1.0 vs P
141de2cba  SETNC R15B                   ; accept candidate when P <= 1.0
```
and the accept/split gates:
```
141de2fed  CMP EAX,EDX / JZ accept      ; level == floor
141de2ff1  TEST R15B,R15B / JNZ accept  ; P <= 1.0
141de2ff6  TEST SIL,SIL / JNZ SPLIT     ; all four children ready
141de2fff  TEST CL,CL / JZ SPLIT        ; not bake-eligible -> descend
141de3007  TEST EBX,EBX / JZ pop        ; not main-camera visible -> drop subtree
```
The floor and ceiling are **shipped island header fields**:

```
141de224d  MOV ECX,[RBX+0xd8]           ; floor   = island+0xd8  = MinMeshLevel
141de2253  MOV EAX,[RBX+0xdc]           ; ceiling = island+0xdc  = MaxMeshLevel
```
read by `CTerrainIsland_ReadRd3dHeader 0x141c72510` (`0x141c72b5d` `"MinMeshLevel"`, `0x141c72b76`
`"MaxMeshLevel"` — **CONFIRMED**: the string xrefs land inside that function, and the tree walk
reads the same two fields).

`K` (`GetTerrainLodPixelScale 0x141de3b60`) = `2^lodBias · 512 / hEff`, where `hEff` is the viewport
height, scaled down when the frame exceeds `TerrainCacheSizeFactor · 2,304,000` pixels and floored
at 1200:

```
141de3b82  MOVSS XMM1,[settings+0xb0] / MULSS [0x14550e010]   ; budget = factor * 2304000
141de3bab  DIVSS XMM1,XMM2 / SQRTSS                            ; h *= sqrt(budget/area)
141de3bcc  MOVSS XMM0,[0x14550df24]                            ; 1200.0
141de3bdc  MOVSS XMM1,[settings+0x16c] / … pow(2.0f, bias)      ; lod bias
141de3bf1  MOVSS XMM1,[0x14550ded0]                            ; 512.0  <-- the 512
141de3bf9  DIVSS XMM1,XMM6 / MULSS XMM0,XMM1                   ; K = 2^bias * 512/h
```

**`K` is now measured — `K = 0.346561`.** `Source: docs/audit/CORRECTIONS-2026-11-13.md §12`
(cross-reference: this value is **not** in any of the three merge sources — see **C7**). Measured live
2026-11-13 (`live_dump.py`, tier `OV = 1000`, `multiplier = 20`):

```
K inputs: obj 0x176CF7BEC70  [+0x18]=3840  [+0x1c]=2160   settings+0x16c = -0.3   settings+0xb0 = 1.75
K = 0.346561        (= powf(2, -0.3) * 512/1200)
```
The same section closes the formula: `0x141de3b60` computes `K = powf(2.0, settings+0x16c) ·
(512.0 / min(X, 1200.0))` with `X = [obj+0x1c]`, scaled by
`sqrt(settings+0xb0·2304000 / ([obj+0x1c]·[obj+0x18]))` when the screen area exceeds
`settings+0xb0·2304000` (constants `0x14550e010`=2304000, `0x14550df24`=1200, `0x14550da48`=2.0,
`0x14550ded0`=512; `0x1443fe4c0` is the `powf`). With 3840×2160 the clamp lands exactly on 1200.
**CONFIRMED** by the live measurement and the instructions agreeing. What this does **not** settle is
the radius, because `[view+0x100]` read `1` (see §6.4(c) and C7).

### 6.2 Per-cell / per-prop level — a five-entry distance ladder

`SelectTerrainLodByDistance 0x141e50380` is the distance ladder used per terrain **instance** and
per prop:

```c
if (settings[0x84] >= 0) return settings[0x84];                  // explicit override (iVar4 < 0 gate)
level = 5;                                                        // 5 = culled
for (i = 0; i < 5; i++) if (dist2 < settings[0xd4 + i]) { level = i; break; }   // SQUARES: LODi²
level = max(settings[0x80], level);                                // clamp to the coarsest existing
if (!isProp && level == 5) level = 4;
if (fade && isProp) {
    f2 = settings[0x9c];                                           // ObjectViewDistance² (+0x98 is the linear value)
    if (dist2 > f2) { *param_5 = 0; return 5; }                    // beyond view distance² -> gone
    f0 = f2 - 10000.0f;                                            // 10,000 m² = 100 m, in SQUARED space
    fadeOut = 1 - saturate((dist2 - f0) / (f2 - f0));              // linear fade over the last 100 m
    if (fadeOut == 0) return 5;
}
if (level < 5 && isProp && param_4 < settings[0xb8]) level = 5;     // third argument test, see below
```
`0x141e50380`, decompiled in full. Inputs: `settings+0xd4..+0xe4` (**five squares**), `+0x80`,
`+0x84`, `+0x9c` (a square), `+0xb8`. **CONFIRMED** for the body, and **CONFIRMED** for the squared
domain by the writer: `FUN_141c72190` stores `LODi²` at `+0xd4…+0xe4` from `LODi` at
`+0xc0…+0xd0` (`0x141c72429`, `0x141c72439`, `0x141c72449`, `0x141c72459`, `0x141c72469` — see
`docs/audit/CORRECTIONS-2026-11-13.md` §2). The loop therefore includes **LOD0**, and the
`10000.0` literal is **10,000 m²**, i.e. a 100 m band — not 10,000 m. **Corrected 2026-11-28 at instruction level.** `AssignTerrainInstanceLodLevels` passes FLT_MAX
(`141da6e6d`/`141da7024`/`141da7036`), but the prop caller `FUN_141d82d40` passes `[RDI+0x24]`
(`141d82e03 MOVSS XMM3,[RDI+0x24]`); only the quay branch (`141d82e15 MOV EDX,[RBX+0x1c]`,
`141d82e28 CMP EDX,4`, `141d82e2d MOVSS XMM3,[0x14550e03c]`) forces FLT_MAX before
`141d82e54 CALL 0x141e50380`. `instance+0x24` is set to FLT_MAX at `141da7090` when the instance gets
a level; a finite writer is **not established** (7 FLT_MAX immediate stores in
`0x141d00000..0x141f00000`; non-immediate `MOVSS [reg+0x24]` writers unclassified). The
`MinimumObjectSizeInPixels` cull is therefore **not dead on the prop path**; the viewer keeps its
screen-size cull (quay exempt). The finite `instance+0x24` producer is UNKNOWN.

**LOD floor and override (2026-11-28).** `settings+0x80` is the **LOD-level floor** (tier values
`2/1/0/0/0`; 0 = full detail, 2 = two levels coarser; consumer `0x141cc204d`/`0x141cc2057`
`level = max(level, settings+0x80)`, and the level walk stops at it `0x141e7eecd`/`0x141e7ef03`).
`settings+0x84` is an **explicit level override**: the ctor writes `-1` (`0x141c34dcd`), the
render-thread drain writes it at `0x141c465be`, `0x141c40f13` also writes it, and
`CReleaseEngine_EndFrame` resets it. `SelectTerrainLodByDistance` returns the override when it is
`>= 0`, otherwise clamps the ladder result to the floor; this island has `+0x84 = -1` (no override).

**Prop cull buffer capacity (2026-11-28, corrected).** `settings+0x88` (Object percent) and its
factor `+0x8c` do **not** scale a distance. The code `0x141da0fde..0x141da107a` computes
`count = trunc(10240 * (1 + 0.15*vd²) * (0.5 + 0.01*pct) * (1 + 0.4/f²))`, doubles it when `DIL != 0`,
multiplies by the **96-byte** element stride (`141da10a7 MOV dword [RBP-0x5d],0x60`;
`141da10ae` `LEA`/`SHL 5`), and creates the buffer named **`PropGPUCull_Input`**
(`141da1100 MOVUPS XMM0,[0x1451ffaf8]`; `141da117e CALL [device vtable+0xa8]`;
`141da1180 MOV [RSI+0xc0],RAX`). A second buffer, `2048 * (1 + 0.15*vd²)`, uses stride `0x10`
(`141da107f`/`141da1088`, `141da11da`). Nothing in the range reads `settings+0x9c` or `+0xbc`; the
viewer correctly applies no such factor to its cull. The values come from the **Object option**
(exe constants), not the ViewDistance tier or XML.

The per-cell instance level is written by `AssignTerrainInstanceLodLevels 0x141da6d90`, which also
computes the fade (`docs/anno1800/engine/ENGINE-TERRAIN-SCENE-GRAPH.md` §2 states the same three
lines):

```
R² = min(Radius², settings[0x9c] / settings[0xbc]);              // ObjectViewDistance² / PropFadeDistanceMultiplier
R  = (view[0x100] << 5) / (K * 2 tan(fov/2))                     // GetTerrainLodRadius 0x141eba140
fade = clamp((R² - d²) / (0.3 R²))                               // into inst+0x74
```

`+0xbc` is **`PropFadeDistanceMultiplier`**, not `ClusterViewDistance` (`ClusterViewDistance` is
`+0xa8`, with its square at `+0xac`); `+0x9c` is the square of `+0x98` (`ObjectViewDistance`), which
is why the ratio is dimensionally a squared distance. Evidence: the writer's square stores in
`FUN_141c72190` (`0x141c72419 [RCX+0x1c] <- RCX[0x18]^2`, and the tier base at `+0x90`) —
`docs/audit/CORRECTIONS-2026-11-13.md` §1. An earlier revision of this line named `+0xbc` from the
order of the XML key strings alone; that was the defect corrected there.

**Which value of the multiplier the frame actually uses is not the XML's 20** in the two captures
measured so far: on captures `100367` and `125265` the effective multiplier reproducing the frame is
`FOVDistanceScale²` (`cFOV.w²`). That is **INFERRED** (fits the frames, code not found) and the
runtime **writer** of the effective multiplier is **NOT FOUND** — searched: stores to the multiplier
field in the decompiled corpus, and the immediate/`movss` patterns in the prop block; the XML
serializer is the only proven writer of the *shipped* value. Reproducible next step: a read-only
live read of the field after load on those two captures.

The `enginesettings/*.xml` ladder itself is read by the settings serializer `0x141c72190`
(`0x141c72252` and `0x141c723a1` xref `"LODDistances"`; `0x141c721cb` xrefs `"ObjectViewDistance"`,
`0x141c721f4` `"ClusterViewDistance"`).

### 6.3 Cross-check against shipped data

The floor/ceiling pair is shipped per island (`MinMeshLevel`, `MaxMeshLevel` in the `.rd3d` header)
and the level *set* is derived from `+0xac`/`+0xb0`, so **no single hardcoded ladder is valid across
the population**. The population gate that can check this is
`SequenceCore --island-audit`, and the reader audit already runs it over all 301 islands
(`docs/audit/ISLAND-AUDIT-2026-11-08.csv`, summarised in `RUNTIME-DELIVERY.md` §gate 1: 301/301
read, 300 PASS, 1 FINDING on the `_benchmark` fixture). The viewer already reads both
fields (`TerrainMesh.MinMeshLevel`, `TerrainNodeSelection.HeightBounds.FinestLevel`) — see §13.

### 6.4 The prop/terrain cull expression, instruction by instruction (2026-11-13, second pass)

This settles three open questions at once: what the multiplier field is compared against, which prop
types use it, and where the lens-dependent factor comes from.

#### (a) The multiplier is read from the settings singleton — no snapshot

```
141da7007  MOV RAX,qword ptr [0x1462bc5e8]   ; the settings object
141da700e  MULSS XMM2,dword ptr [RAX + 0xbc] ; d² *= PropFadeDistanceMultiplier
```

**CONFIRMED.** `QWORD [0x1462bc5e8]` is the object the settings constructor builds: allocated with
size `0x1b8` (`0x141c3f7ff MOV ECX,0x1b8` / `CALL 0x1443d5968` / `CALL 0x141c34cd0`), and that
constructor calls the tier constructor with `RCX = this+0x90` (`0x141c34deb LEA RCX,[RDI+0x90]`,
`0x141c34df2 CALL 0x141c720f0`) and takes the address of the tier **array** at `this+0x198`
(`0x141c34f90 LEA R9,[RDI+0x198]`). So `+0x90` is the active tier, `+0xbc` its multiplier — the
consumer's base pointer is the quality struct, as the docs assumed.

#### (b) Which prop types actually use the multiplier

```
141da6ff3  MOVAPS XMM2,XMM5                  ; XMM5 = d² (from 141da6fa0..fb0)
141da6ff6  CMP dword ptr [RSI+0x18],0x7      ; decal-detail type?
141da6ffa  JZ  0x141da7018                   ;   yes -> XMM2 = d² * XMM8, XMM8 = [0x14550de54] = 240.0
141da6ffc  MOV ECX,dword ptr [RSI+0x1c]      ; Prop/Type index
141da6fff  LEA EAX,[RCX-2]
141da7002  CMP EAX,0x1
141da7005  JBE 0x141da7020                   ;   type 2 (Grass) / 3 (Pebble) -> NO multiply at all
141da7007  MOV RAX,qword ptr [0x1462bc5e8]
141da700e  MULSS XMM2,dword ptr [RAX+0xbc]   ; every other type -> d² * multiplier
```

| prop type | factor applied to `d²` | evidence |
|---|---|---|
| `7` "Decal Detail" | **240.0** | `0x141da6ffa JZ` → `0x141da7018`; const at `0x14550de54` = `0x43700000` |
| `2` Grass, `3` Pebble | **1.0** (branch skips the multiply) | `0x141da6fff LEA EAX,[RCX-2]` / `0x141da7002 CMP EAX,1` / `0x141da7005 JBE` |
| all others | **`settings[0xbc]`** | `0x141da700e` |

**CONTRADICTED:** `docs/anno1800/island/ENGINE-VEGETATION-IMPL.md` states `Grass`, `Pebble` use
`d² · PropFadeDistanceMultiplier`. The instructions show those two types jump *past* the multiply to
`0x141da7020` with `XMM2 = d²` unchanged, so their effective factor is 1.0. That row is corrected.
(Cross-document conflict **C6**: the instructions win.)

#### (c) The cull radius is `min(OV²/multiplier, radius²)`, and `radius` depends on the lens
```
141da6dbf  MOVSS XMM6,dword ptr [RAX+0x9c]   ; ObjectViewDistance²
141da6dc7  DIVSS XMM6,dword ptr [RAX+0xbc]   ; OV² / multiplier
141da6dd4  CALL 0x141eba140                  ; GetTerrainLodRadius
141da6dd9  MOVAPS XMM7,XMM0
141da6ddc  MULSS XMM7,XMM7                   ; radius²
141da6de0  COMISS XMM6,XMM7
141da6de3  JA  0x141da6de8                   ; keep radius²
141da6de5  MOVAPS XMM7,XMM6                  ; else keep OV²/multiplier   -> min()
…
141da6fa0  MULSS XMM5,XMM5 / 141da6fa4 MULSS XMM1,XMM1 / 141da6fa8 MULSS XMM0,XMM0
141da6fac  ADDSS XMM5,XMM1 / 141da6fb0 ADDSS XMM5,XMM0    ; d² from the instance position
141da6fb4  COMISS XMM5,XMM7
141da6fb7  JNC 0x141da70b2                   ; d² >= R²  -> instance culled
```

**`GetTerrainLodRadius` (`0x141eba140`) returns a lens-dependent radius:**

```
141eba193  MOVSS XMM0,dword ptr [RAX+0x13c]  ; camera FOV (RAX = [0x1462bc808])
141eba19b  MULSS XMM0,dword ptr [0x14550d700]; * 0.5   -> half angle
141eba1a3  CALL 0x144b9b450                  ; tanf(half angle)
141eba1a8  MOV EAX,dword ptr [RBX+0x100]     ; view distance
141eba1b1  SHL EAX,0x5                       ; * 32
141eba1bc  CALL 0x141de3b60                  ; GetTerrainLodPixelScale -> K
141eba1c1  ADDSS XMM7,XMM7                   ; 2 tan(fov/2)
141eba1c5  MULSS XMM0,XMM7                   ; K * 2 tan(fov/2)
141eba1ce  DIVSS XMM6,XMM0                   ; R = (view*32) / (K * 2 tan(fov/2))
…          fallback when the view/session is missing: return [0x14550dd50]
```

so `R² ∝ 1/tan²(fov/2)` — **the radius varies with the lens in exactly the way a fitted
"multiplier" would**. This is the explanation for the capture fit (§6.2 note): whenever
`radius² < OV²/multiplier`, the cull is lens-driven and any fit of the multiplier against a
distance threshold absorbs the lens factor. **INFERRED** — to confirm, evaluate
`min(OV²/m, R²)` with the two captures' own `OV`, `view[0x100]`, `K`, `fov` and show the measured
thresholds; that needs the capture's camera/constant values, which this static pass cannot supply.

**Live numbers put a second candidate first (2026-11-13).** With the measured tier
(`OV = 1000`, `multiplier = 20`, `view = 1250`, `fov = 45°`):

| term | value | implied cull distance |
|---|---|---|
| `OV²/m` (types 0,1,4,5,6,8) | **50,000** | **223.6 m** |
| `OV²` (types 2 Grass, 3 Pebble — branch skips the multiply) | **1,000,000** | **1000 m** |
| `radius²` | unquantified: `R = 1250·32 / (K·0.8284)`, and `K` (`GetTerrainLodPixelScale`, `0x141de3b60`) reads `[0x1462bc5e0+0x18/+0x1c]`, `settings+0xb0`, `settings+0x16c` through a `powf` — none of those read live yet | `R²` binds only if `K > 216` (`R < 223.6 m`), which is not established either way |

So the **type mix alone produces two discrete factors, 1.0 and 20**, which is enough to make a
single fitted multiplier unidentifiable (§12) without invoking the radius at all. The radius
explanation is therefore downgraded to a second candidate until `K` is measured; both remain open,
and neither is needed to explain a fit that mixes prop types.

> **Superseded in one row by a later live measurement (C7).** `K` has since been measured:
> **`K = 0.346561`** (`docs/audit/CORRECTIONS-2026-11-13.md §12`, `powf(2,-0.3)·512/1200`, tier
> `OV = 1000`, `multiplier = 20`, 3840×2160). With that `K` the radius is **137 m** *if*
> `[view+0x100]` is `1`, and **5,334 m** if it is `39` (`ViewDistance 1250 / 32`); the table above's
> `K > 216` test is therefore **not** the binding question — the radius is. The same source records
> `[view+0x100] = 1` as "implausible as a distance and inconsistent with the tier's own
> `ViewDistance = 1250`", most likely a placeholder/UI view because the game was not rendering an
> island at the time. Both readings stand until that object is identified while a session is
> drawing; the code path and `K` do not. **The `radius²` row above is kept as written** because it is
> the source's own text; this block is the newer evidence, not an edit of it.

#### (d) No runtime writer of `settings+0xbc` was found — the field is XML-only

**Confirmed live (2026-11-13, read-only `ReadProcessMemory`)** — `CEngineSettings+0x90` on a running
session reads `ViewDistance 1250`, `ObjectViewDistance 1000`, `ClusterViewDistance 1125`,
**`PropFadeDistanceMultiplier 20`**, `LOD 30/60/100/200/1000`, `settings+0x84 = -1` (no override),
camera fov `0.785398 rad` (45°), and `OV²/m = 50000` (223.6 m). So the multiplier keeps the shipped
XML value; the lens-dependent term in (c) is the only candidate for the capture-fit discrepancy.
Measured with `tools\annore\live_read.py` / `live_dump.py` (OpenProcess + ReadProcessMemory only; no
debugger is attached and no breakpoint is set — attaching dbgeng to this game crashed it once).

Scan (rule 8): all 145 RIP-relative references to `0x1462bc5e8` → 113 containing functions → every
instruction whose operand is `[... + 0xbc]` (13 rows). Four are stores; each was traced and each
writes a **different** object:

| site | what it really writes | proof |
|---|---|---|
| `0x141c913ff MOV [RBX+0xbc],ECX` | nibble bit-packing into `+0xb8/+0xbc/+0xc0` of some flag struct | preceded by `AND/SHR/OR` on nibbles (`0x141c9138a..0x141c913f6`); function is the `.pdata` entry `0x1c9133f`, not `FUN_141c90dc0` |
| `0x141dc4307 MOVSS [RBX+0xbc],XMM8` | a camera/viewport struct | same block writes `1/w` at `+0xa8`, `1/h` at `+0xac` (`0x141dc42b8`/`0x141dc42c0`), divides by `|fov|` fields |
| `0x141e67d1d MOVSS [RDI+0xbc],XMM14` | `RDI = RCX+0x60`, a float run copied from `[R8+0x4dc8]` | `0x141e678d4 LEA RDI,[RCX+0x60]`; stores `+0x80..+0xbc` from `R8+0x4dc8..` |
| `0x141e86909 MOV [RBP+0xbc],0x3f000000` | a **stack** constant block (writes `0.5f`, `1.0f`, `0x20`) | `RBP` is the frame's block builder; fields at `+0xa0..+0xd0` from `[RSP+…]` |

So `settings+0xbc` is written by the XML deserializer only, in place, into the tier elements of the
array at `settings+0x198`. Nothing rewrites it per frame or per camera. **That removes "a hidden
per-frame writer" as an explanation** and leaves the lens term in (c).

#### (e) Where the active tier at `settings+0x90` comes from — partially open

**PROVEN:** the tier parser writes the **array**, not `+0x90`:

```
141c35339  MOV R12D,0x5                       ; at most 5 tiers
141c3534d  MOV RAX,0x2e8ba2e8ba2e8ba3         ; *magic for /0x58
141c35390  MOV R15,qword ptr [R13+0x198]      ; array begin
141c35397  ADD R15,R14                        ; &tiers[i]
141c35410  MOV RDX,RBX                        ; stream
141c35413  MOV RCX,R15                        ; record = &tiers[i]
141c35416  CALL 0x141c72190                   ; serializer writes the record IN PLACE
141c354b8  ADD R14,0x58                       ; stride 0x58
```

and the parser itself is a **virtual method**: `FUN_141c35560` is referenced only from vtable slot
`0x1451f1998` (`refs 141c35560`), so it is reached through the settings object's vtable.

**NOT FOUND:** the 0x58-byte copy from `tiers[i]` into `settings+0x90`. Scans run: every `+0x90`
operand in the same 113 functions (80 rows, `LEA` included); no `MOVUPS/MOVDQA` run into
`+0x90..+0xe0` targets the settings (the only such runs are stack constant blocks in
`FUN_141ec3b70` and `FUN_141e86360`); the settings vtable's neighbouring methods
(`0x141c36870`, `0x141c36c20`, `0x141c36c70`, `0x141c36e00`, `0x141c36eb0`, `0x141c363d0`,
`0x141c36680`, `0x141c366e0`, `0x141c367a0`) touch none of `+0x90/+0x198/+0xbc`.

Next step (concrete): the settings object **is** `0x1b8` bytes with the array at `+0x198`, so the
apply step must be a method that reads `[this+0x198] + i*0x58` and writes `[this+0x90]`. Find it by
disassembling the *whole* settings vtable (`0x1451f18xx..`) rather than the neighbours checked here,
or by looking for a caller of `FUN_141c720f0` other than the constructor `0x141c34df2`.

**RESOLVED 2026-11-28.** The copy is `0x14f8db090`, reached through the **`jmp` thunk
`0x141c35b60`** from the settings-file loader `FUN_141c35170` (one of its six helpers):

```
14f8db099  MOVSXD R10,dword [RCX+0x78]      ; selected ViewDistance tier index
14f8db09d  LEA R9,[RCX+0x90]               ; destination: active tier
14f8db0a4  MOV R8,[RCX+0x198]              ; tier array
...
14f8db12x  six XMM copies from [R8 + R10*0x58] to [R9]   ; 0x58 bytes
```

`settings+0x78` is the **ViewDistance tier index** (ctor `0x141c34dbe` INT_MAX; parser
`0x141c3598f`; consumer `0x141da0fe5`). Full table: `ANNO1800-17` §3.8/§4.2. The earlier NOT FOUND
was a **scan-scope miss**: the copy lives in `.text1` and is reached through a thunk, not a vtable
method.

`docs/audit/CORRECTIONS-2026-11-13.md` §11 carries the continuation of this scan: the three `.text1`
co-occurrence candidates (`0x14a21b560`, `0x14b7f3503`, `0x14edd4bc6`) and the live proof that the
tier is rewritten between construction and load — "the constructor writes `20/60/140/200/400` and
`0.01f` … while the running session reads `30/60/100/200/1000` and `20`". That section is outside
this merge and is not restated as a finding here.

---

## 7. The shipped constants

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §1–§7` (every literal below is that document's, with its
address); WHERE's map is the cross-check. This table exists so a port cannot type a plausible number: each
row is either a shipped field, a hard-coded engine literal at an address, or an explicitly-labelled
measurement.

| constant | value | where it comes from | label |
|---|---|---|---|
| worker-thread total | `cores + 11`, hard cap **62** | `0x1400c5fb CMP [RSP+0x28],0x3e` / `0x1400c600 MOV [RSP+0x28],0x3e`; reduction `while (total >= 0x3f)` | CONFIRMED |
| per-slot thread counts | 8 slots: `min(3,cores)`, 4, 1, 1, 1, `max(3,cores-4)`, 1, 4 | eight `MOV EDX` immediates, `0x1400c90dc..0x1400c9182` | CONFIRMED |
| thread-id cap | **100** | `FUN_1400c9920`, `if (uVar1 >= 100) return -1` | CONFIRMED |
| slot stride / base | `0x1f0` / `pool+0x340` | `0x1400c9240 IMUL RCX,RAX,0x1f0` | CONFIRMED |
| priority table | 7 ints `−15,−2,−1,0,+1,+2,+15` at `0x14504d2b0` | `0x1400ca589 MOV EDX,[RDX+RAX*4+0x504d2b0]` | CONFIRMED |
| job wait timeout | **10 ms** condition variable | `FUN_1400d2100` → `SleepConditionVariableSRW(…, 10)` | CONFIRMED |
| job node / thread record | `0x28` B / `0x70` B | `FUN_1400cc820(pool+0x1310)`; `FUN_1400c9920` free list `pool+0x12e8` | CONFIRMED |
| mesh pages in flight | **3** | `0x141dde030`: `cache+0x3088 < 3` then `+= 1` | CONFIRMED |
| height-page cadence | **one every two ticks** | `0x141dcfb40`: `param_1+0xd8 = tick + 2` | CONFIRMED |
| island / props load priority | `0x70` / `0x60` | `FUN_141f78490(…,0x70,…)`; `FUN_141e91ed0` `.prp`/`.brp` at `0x60` | CONFIRMED |
| **residency budget** | **`0x5000000` = 84 MB = 80 MiB**, over compressed page payload only | `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`; accountant `FUN_141ddc1a0` (u16 indices, 16-B vertices, 0x70-B records) | CONFIRMED |
| page "has a budget" flag | `cache+0x20` | `residency.c:223` from the swept dump | CONFIRMED |
| page-level request rule | `((baseRes << L) * scale + 0.5) > 127`, or last level | `0x141ddcd00`; `baseRes = island+0xac`, `scale = island+0xb0` | CONFIRMED rule; field names UNKNOWN |
| texture downgrade idle | **150 frames** (`0x96`) | `0x141ebb0d6 mov qword ptr [rsi+0x108],0x96` | CONFIRMED |
| TMMU upgrades in flight | 4–5 | `ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §1–1c | CONFIRMED there |
| LOD geometric epsilon | `0.001` | `0x141de2c80 MOVSS XMM1,[0x14550d460]` | CONFIRMED |
| LOD pixel-scale constants | `2304000`, `1200.0`, `512.0`, `2.0` | `0x14550e010`, `0x14550df24`, `0x14550ded0`, `0x14550da48` | CONFIRMED |
| `K` at the measured tier | **`0.346561`** = `powf(2,-0.3)·512/1200` | live read `CORRECTIONS-2026-11-13.md §12` (cross-reference, **C7**) | CONFIRMED (live + instruction) |
| LOD floor / ceiling | `island+0xd8` = `MinMeshLevel`, `island+0xdc` = `MaxMeshLevel` | `0x141de224d`/`0x141de2253`; strings read by `0x141c72510` | CONFIRMED |
| distance ladder | 5 **squared** entries at `settings+0xd4..+0xe4` | `0x141e50380`; writer `FUN_141c72190` squares `+0xc0..+0xd0` into them | CONFIRMED |
| prop fade band | `10000.0f` = **10,000 m² = 100 m**, in squared space | `0x141e50380`, `f0 = f2 - 10000.0f` | CONFIRMED |
| terrain-instance fade width | `0.3 · R²` | `0x141da6d90` (`ENGINE-TERRAIN-SCENE-GRAPH.md` §2) | CONFIRMED |
| decal-detail cull factor | **240.0** (`0x43700000`) | `0x141da6ffa JZ 0x141da7018`; const `0x14550de54` | CONFIRMED |
| Grass/Pebble cull factor | **1.0** (branch skips the multiply) | `0x141da7005 JBE 0x141da7020` | CONFIRMED |
| prop cull multiplier | `settings+0xbc` = `PropFadeDistanceMultiplier`, live **20** | `0x141da700e MULSS XMM2,[RAX+0xbc]`; live read | CONFIRMED |
| settings object layout | `0x1b8` B; active tier `+0x90`; tier array `+0x198`, stride `0x58`, ≤5 tiers | `0x141c3f7ff`, `0x141c34deb`, `0x141c34f90`, `0x141c35339`, `0x141c354b8` | CONFIRMED |
| terrain chunk budget | `settings+0x170`, `9999` when `scene+0x1d8` | `0x141da64b0` | CONFIRMED |
| cross-frame priority bias | `+1000.0` on `node->P` before the heap push | `0x141da64b0` | INFERRED (intent only) |
| node vis/bake flags | `0x5000` (flags), `0x4000` (main camera) | `0x141da64b0`; `0x141de2cfa MOV EAX,0x4000` | CONFIRMED |
| CPU prop pre-add test | extent product **< 0.7** → mesh not created | `0x141cd8bc3 MOVSS XMM0,[0x14550d794]` | CONFIRMED |
| batching key | (mesh ptr `+0x38`, material id `+0x78`) | `0x141df4470` | CONFIRMED |
| timing counters | `+0x6e200/+0x6e204` (wait), `+0x6e208/+0x6e20c` (frame) | `FUN_141eb3db0` | CONFIRMED |
| CPU/GPU verdict threshold | **0.5 ms** | `if (wait <= 0.5)` → "CPU" else "GPU" | CONFIRMED |
| benchmark CSV | `.\Benchmarks\`, header `Frame;Time (ms);FrameTime (ms);PresentTime (ms);` | `0x14520c708`, `0x14520bfc0` | CONFIRMED |
| frame pacing | none found; present every frame with the engine's own slot | `0x141c41622`; no sleep/block in `BeginFrame`/`EndFrame` | CONFIRMED (absence, code examined) |
| adaptive quality | **no symbol** — `FSRUpscaling` is a user setting read once | `0x1451e9138`; scans in §8.3 | NOT FOUND (named scans) |

---

## 8. GPU timing and adaptive quality

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §7 (all three subsections); audit/ENGINE-PERFORMANCE-WHERE.md`
timing rows; `audit/ENGINE-PERFORMANCE-DECOMPILED.md §1.6` (the `timing.c` body table, §10.7).

### 8.1 What the engine measures

`FUN_141eb3db0` builds the timing overlay and reads two rate counters per time window
(`param_1+0x6e200/+0x6e204` and `+0x6e208/+0x6e20c`, window gated on the tick counter at
`[0x1462d7748]+0x3d0` vs `+0x3d4`):

```c
fVar15 = (float)used_6e200 / (float)used_6e204;     // -> param_1+0x6e238   "Wait-for-GPU"
fVar14 = (float)used_6e208 / (float)used_6e20c;     // -> param_1+0x6e23c   "Frame Time"
fVar16 = max(0, fVar14 - fVar15);                   // -> the "CPU-only Time" row
```
and prints, in this order:

| string | text |
|---|---|
| `0x14520cdd8` | `TIMING INFOS  (DX%i)` |
| `0x14520ce10` | `  Frame Time: %.1f ms (%.1f fps)` |
| `0x14520ce58` | `  Wait-for-GPU Time: %.1f ms` |
| `0x14520cf60` | `  CPU-only Time: %.1f ms` |
| `0x14520cf98` | `  (Rendering is %hs-bound)` |
| `0x14520cf94` / `0x1451f8dac` | `CPU` / `GPU` (plain ASCII, the `%hs` argument) |

The bound verdict is one compare: `if (*(float*)(param_1 + 0x6e238) <= 0.5 && != 0.5) use
0x14520cf94 ("CPU") else 0x1451f8dac ("GPU")` — i.e. **"CPU" when wait-for-GPU ≤ 0.5 ms, "GPU"
otherwise**. One line of that overlay decides it, and the engine prints it as a text row rather than
acting on it.

So the engine does measure GPU wait, and it measures it by *waiting*, not by a timestamp query on
the frame path: the counter it divides is a wait accumulator. **Producers CONFIRMED 2026-11-28:**

- **Wait-for-GPU** (`+0x6e200` sum / `+0x6e204` count): `FUN_141eb3d00` derives an elapsed time from
  `FUN_141fc9370` and the caller's start value, then `0x141eb3d93 ADD dword [RDI+0x6e200],ECX` and
  `0x141eb3d99 INC dword [RDI+0x6e204]`. Call sites `0x141d219dd` (inside `FUN_141d21980`, after the
  present/wait vtable call `param_1[0x55]+0x40`) and `0x141d57231` (`FUN_141d57170`).
- **Frame time** (`+0x6e208` sum / `+0x6e20c` count): `FUN_141c412f0` (render-engine frame end) at
  `0x141c417ed ADD dword [RBX+0x6e208],ECX` and `0x141c417f3 INC dword [RBX+0x6e20c]`; the same
  function appends the sample to the history at `+0x6e210` through `FUN_140708a70`.
- The overlay `FUN_141eb3db0` divides the two sums by their counts, computes the CPU-only row, and
  then resets both pairs at `0x141eb3e9b`/`0x141eb3ea2`.

The counters are therefore time accumulators measured around the wait, not D3D12 timestamp-query
results; no timestamp query was found on this path.

### 8.2 What the engine records

`FUN_141eb11b0` writes a per-frame CSV under `.\Benchmarks\`:

| string | text |
|---|---|
| `0x14520c708` | `.\Benchmarks\` |
| `0x14520bfc0` | `Frame;Time (ms);FrameTime (ms);PresentTime (ms);` |
| `0x14520c728` | `rd3d::CStatisticsManager::BenchmarkStopped` |

So a benchmark run is an **offline measurement**, with a separate `PresentTime` column — the
engine's own present cost is instrumented, but only reported.

### 8.3 Does it adapt?

**Not found.** Presentation scaling is a *user* setting, read once:

- `FSRUpscaling` is an `engine.ini`/`enginesettings` key (`0x1451e9138`, in the same settings key
  table as `LODDistances`), with `FSR_FP16_PATH` (`0x14520ea70`) as the shader define — FSR is
  supported, as the devblog says.
- A scan for `DynamicResolution`, `AdaptiveQuality`, `ResolutionScale`, `TargetFrameTime`,
  `GPU time` over `inventory\strings.tsv` returns **no engine symbol**; the only `FrameTime` hits are
  the two instrumentation strings above and a UI label.
- `settings+0x16c` (LOD bias) and `settings+0xb0` (cache factor) are read by
  `GetTerrainLodPixelScale` **every time it is called**, but nothing writes them from a timer.

The honest summary: **the engine measures and reports; it does not auto-tune.** Its smoothness comes
from keeping per-frame work small (§3.7, §5, §6), not from scaling down when it is slow.

`Present` is issued **every frame**, unconditionally: `CRenderEngine_EndFrame` calls the device's
present wrapper at `0x141c41622` with `EDX=0`/`R8D=0` and no surrounding gate. The DXGI call inside the
wrapper passes `SyncInterval = settings+0x70` (0 or 1) at `141d45429` (C17), so pacing is the V-Sync
setting alone; `0x141c42600` is the **quality applier**, not `ApplyFrameParams` (§3.3 correction).

---

## 9. Where the code lives (1800) — the address map

`Source: audit/ENGINE-PERFORMANCE-WHERE.md` "Anno 1800 — confirmed map" and its two rules, whole.

Short locator. The long-form evidence is §1–§8 above (every claim with its instruction). This section
answers one question: **which address do I open** when I want to look at a given performance subsystem.

Image base `0x140000000`, `Anno1800.exe`. Project `ghproj_anim` (5,121 functions named from the
engine's own `namespace::Class::Method` log strings). **Confirmed** = instruction read at the
address listed.

### 9.1 The two rules that apply to every row

- An **Anno 1800 address is not an Anno 117 address.** The engine is the same family, the binaries are
  not: 117 is a different build (deferred shading, `psTerrainDeferred`), every function has to be
  re-established in `Anno117.exe` before it is used there. The 117 column (§14) therefore names *what
  to search for*, not an address, until it is proven.
- A string (`Benchmark`, `DynamicResolution`) is a **lead**, not a finding. It tells you where to
  look; the instruction at the address is what proves what the code does.

### 9.2 The map

| subsystem | entry point | address | what it is |
|---|---|---|---|
| **job pool** | `FUN_1400c8fb0` | `0x1400c8fb0` | pool construction: sizes itself from `GetSystemInfo().dwNumberOfProcessors`, total `cores + 11`, hard cap 62 (`0x1400c909d CMP [RSP+0x60],EBX`; `while (total >= 0x3f)`) |
| | `FUN_1400c8aa0` | `0x1400c8aa0` | create one job slot (`EDX` = thread count, `R9D` = priority index); 8 call sites = the 8 slots |
| | `FUN_1400ca400` | `0x1400ca400` | create one OS thread per `(slot, index)`; **also loads the priority table** (`0x1400ca589`) — see C1 |
| | `FUN_1400c9920` | `0x1400c9920` | register the calling thread into a slot (thread-id space) |
| | `FUN_1400ca070` | `0x1400ca070` | submit work to a slot |
| | `FUN_1400cbca0` / `FUN_1400caca0` | `0x1400cbca0`, `0x1400caca0` | worker body and work stealing, over a binary heap keyed by `job->vtable[0x20]` |
| | `FUN_1400d2100` | `0x1400d2100` | the wait: 64-bit completion mask + `SleepConditionVariableSRW(…, 10 ms)` |
| | `FUN_1400ca5f0` | `0x1400ca5f0` | per-slot totals and the 62 cap (WHERE originally labelled this row "priority table" — corrected, C1) |
| **frame thread** | slot 6, worker 0 | `0x1400c929a CMP R15D,0x6` | the frame thread **is** a job worker; there is no separate load thread |
| **frame structure** | `FUN_141c42170` | `0x141c42170` | pass-list executor: `ctx+0x10..+0x18`, `pass->vtable[0x248]` binds, `+0x28` executes |
| | `FUN_141c45f30` | `0x141c45f30` | drains the per-thread `rd3d::CMessageQueue` buffers and dispatches through jump table `0x141c53648` |
| | present | `0x141c41622 CALL [RAX+0xb0]` | issued every frame (`RDX=0, R8=0`); the DXGI present `FUN_141d453d0` passes `SyncInterval = settings+0x70` (0/1, `141d45429`; C17) |
| **streaming / residency** | `FUN_14f9937f0` | `0x14f9937f0` | page-cache completion + eviction; **budget `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000`** = 80 MiB, counted over **compressed page payload** |
| | `FUN_141dcfb40` | `0x141dcfb40` | `.ctt` height-page request; sets `param_1+0xd8 = tick + 2` (one page per two ticks) |
| | `FUN_141dde030` | `0x141dde030` | mesh-page request; `cache+0x3088 < 3` (three pages in flight) |
| | `FUN_141dcfe00` | `0x141dcfe00` | `ComputeTerrainNodeVisibilityAndTransform` — the height-page request is **inside** the per-node visibility test |
| | `TMMU_ComputeBudget` | `0x141dec590` | texture budget, from `DXGI_ADAPTER_DESC.DedicatedVideoMemory` — a **separate** manager from the page cache |
| | `TMMU_ResolveDowngradedPath` | `0x141ec1830` | low-res variant first, upgrade deferred |
| **LOD** | `FUN_141de1e90` → `FUN_141de21d0` | `0x141de1e90`, `0x141de21d0` | `RefreshTerrainQuadTree` → `CreateTerrainQuadNode`: quadtree split on **projected size** (`0x141de2cb7 COMISS 1.0,P`, `0x141de2cba SETNC`), floor `island+0xd8 MinMeshLevel`, ceiling `+0xdc MaxMeshLevel` |
| | `FUN_141e50380` | `0x141e50380` | the five-entry distance ladder (`settings+0xd4..+0xe4`, five **squared** LOD values; the 10,000 literal is 10,000 m² = 100 m) |
| **culling / draw selection** | `FUN_141da64b0` | `0x141da64b0` | `SelectVisibleTerrainChunks`: priority heap + hard cap on chunks drawn per frame (`settings+0x170`, 9999 override) |
| | `prop_culler.fx`, `model_culler.fx` | shipped shaders | GPU instance culling; CPU side sets `cbPropCull` / `cbModelCull`, args go to `ExecuteIndirect` (`PropGPUCull_DrawArgs`) |
| **batching** | `rd3d::OptimizeProps` | `0x141df4470` | merge key = (mesh, material id); logs under `ConfigOptimizer.cpp` (§10.9) |
| **timing** | `FUN_141eb3db0` | `0x141eb3db0` | timing overlay: frame time, wait-for-GPU, CPU-only, GPU-vs-CPU at 0.5 ms |
| | `FUN_141eb11b0` | `0x141eb11b0` | writes `.\Benchmarks\benchmark_*.csv` per frame |
| | adaptive quality | — | **not found**: no `DynamicResolution`/`AdaptiveQuality` symbol; `FSRUpscaling` (`0x1451e9138`) is a user setting read once |

### 9.3 Fastest way to re-open any of it

One PyGhidra session, ~8 s per query:

```
powershell -File tools\annore\ghidra.ps1 verify 14f9937f0            # whole function, instructions
powershell -File tools\annore\ghidra.ps1 disasm 0x14f993830 0x14f993860
powershell -File tools\annore\ghidra.ps1 decomp 141c42170 141dcfe00 141da64b0
powershell -File tools\annore\ghidra.ps1 find "Benchmark"            # inventory, no JVM
```

---

## 10. The function index — the eight 1800 dumps, with sizes and roles

`Source: audit/ENGINE-PERFORMANCE-DECOMPILED.md §0, §1, §2` — reproduced whole, because this is the only
index to the eight dumps. Sizes are `.pdata` `End − Begin` (see §10.1); a `†` marks the three functions
with no `.pdata` entry, where the number is the distance to the next analysed entry.

### 10.0 Summary

| dump | address range | functions | named | `.c` size | `.pdata` code bytes (sum) | regenerate |
|---|---|---:|---:|---:|---:|---|
| `jobpool.c` | `1400c8000..1400d3000` | 158 | **0** | 248,469 B | 32,313 | `ghidra.ps1 dumpall <root>\corpus\perf\jobpool.c range 1400c8000 1400d3000` |
| `frame.c` | `141c35000..141c54000` | 87 | 10 | 364,900 B | 113,632 | `… frame.c range 141c35000 141c54000` |
| `streaming.c` | `141dcb000..141de1000` | 120 | 12 | 549,732 B | 74,512 | `… streaming.c range 141dcb000 141de1000` |
| `culling_batch.c` | `141da4000..141db0000` | 130 | 19 | 269,234 B | 31,693 (127/130) | `… culling_batch.c range 141da4000 141db0000` |
| `props_batch.c` | `141df4000..141df5000` | 4 | **0** | 22,675 B | 3,232 | `… props_batch.c range 141df4000 141df5000` |
| `timing.c` | `141eb0000..141eb5000` | 24 | **0** | 109,316 B | 20,650 | `… timing.c range 141eb0000 141eb5000` |
| `texture_streaming.c` | `141ec0000..141ee0000` | 162 | 2 | 702,707 B | 90,157 | `… texture_streaming.c range 141ec0000 141ee0000` |
| `residency.c` | `14f990000..14fa00000` | 68 | **0** | 91,031 B | 14,759 | `… residency.c range 14f990000 14fa00000` |
| **total** | | **753** | **43** | 2,358,064 B | **380,948** | |

`<root>` = `C:\Users\vadim\AppData\Local\Temp\opencode\annore`. The wrapper form is
`powershell -File tools\annore\ghidra.ps1 corpus range <from> <to>`, which writes
`<root>\corpus\range_<from>_<to>.c` (`tools\annore\ghidra_cli.py:461-468`); use `dumpall` with an
explicit path to reproduce a file under its own name. The range test is `from ≤ entry ≤ to`, inclusive
(`ghidra_cli.py:414-417`).

**43 of 753 functions carry a name**, and 41 of those 43 are in `frame.c`, `streaming.c` and
`culling_batch.c`. `jobpool.c`, `timing.c`, `residency.c` and `props_batch.c` have **no** named
function at all — which is why §12 lists the job pool's class name as UNKNOWN: there is no name to
find in this dump.

**Reading the `bytes` column.** It is the first `RUNTIME_FUNCTION` region at that address. For two
named functions it is far below the body the analysis discusses:
`SelectVisibleTerrainChunks 0x141da64b0` (82 B here, 1,168 B to the next analysed entry) and
`ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00` (121 B). For those, read `bytes` as "the first
unwind region only" — the rest of the body is compiled but covered differently (§10.1). Every other
row in the tables below is within 32 B of the next analysed entry or is the function's own region.

### 10.1 Three facts about the dumps that must be read before any table below

**(a) The `bytes` column of every `.index.tsv` is not a size.** Every one of the 753 entries carries
`1` in the third column, and every `// ==== …  (1 bytes)` header in the `.c` repeats it. That is not a
coincidence and not a rounding: `tools\annore\ghidra_cli.py:422-427` writes
`nbytes = f.getBody().getNumAddresses()`, and `%TEMP%\opencode\annore\inventory\summary.md` records
the project it was read from — `functions: 213,148 / stub_functions: 213,148`, i.e. **every function in
that project has a one-byte body**. (Sample: 753/753 index rows, 753/753 headers.) Whatever the cause,
the field cannot be used as a size, and any reader who diffs "function size" out of the index gets 1
for everything.

**The size column in this document is therefore the PE `.pdata` region**, i.e.
`RUNTIME_FUNCTION.End − RUNTIME_FUNCTION.Begin` for an entry that begins exactly at the function's
start RVA. It is a PE fact, not a Ghidra-analysis fact: 750 of the 753 functions have such an entry;
the three that do not are leaf functions with no unwind info (below).

**(b) Where the two possible size sources disagree, and by how much.** Both sources exist and they do
not always agree — that is itself a finding, because it tells the reader where the *analysis* has gaps
(not the code):

| relation | count | example |
|---|---:|---|
| `.pdata` and "distance to the next analysed entry" agree within 32 B of padding | **453 / 742 (61 %)** | `FUN_1400c8fb0`: .pdata 1,014 B, next entry 1,024 B |
| they disagree by more than 32 B | **289 / 742 (39 %)** | `SelectVisibleTerrainChunks 0x141da64b0`: .pdata **82 B**, next analysed entry 1,168 B later (Ghidra merged several compiled functions into one) |
| | | `FUN_14f9cd3f0`: .pdata **238 B**, next analysed entry **128,608 B** later (the analysis has a hole in that range) |

Consequence for use: **`.pdata` is the trustworthy size; a Ghidra function may be several compiled
functions, and a Ghidra range may skip undefined code.** The three entries with no `.pdata` entry at
all are `IsTerrainRenderingEnabled 0x141da4c90`, `ReleaseTerrainTechniques 0x141da5010` and
`EnsureConstantBufferFrameSlot 0x141daf4f0`; for those the table gives the next-entry distance and
marks it `†`.

**(c) One decompile failed, and it is the most important function in the frame dump.**
`ProcessRenderMessage 0x141c46150` is `// DECOMP FAILED` in `frame.c`; §3.5 states what the `.pdata`
settles. It is repeated there rather than here so the frame section reads in one pass.

### 10.2 `jobpool.c` — `1400c8000..1400d3000`, 158 functions, no names

The whole task-pool subsystem. Addresses are from `jobpool.c`; the behaviour claims are §2, re-anchored
here on the body the source read.

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x1400c8aa0` | — | 139 | creates one job **slot**: stores the thread count, the priority index (`param_1[4] = param_4`), heap-allocates the 0x48-byte sync object and names it (`FUN_1443f16a0(uVar2,0xe,&UNK_145052d58)`) |
| `0x1400c8b30` | — | 628 | pool **block** constructor: the 0x1f0-stride slot array (`FUN_1443d612c(param_1+0x1a0,0x1f0,8,…)`), four 0x30/0x48 sub-objects, free-list init via `FUN_1400cc180` |
| `0x1400c8fb0` | — | 1,014 | **the pool constructor**: two `GetSystemInfo` calls (`call [0x144ec9488]`), the eight `FUN_1400c8aa0` slot calls at `+0x340/+0x530/+0x720/+0x910/+0xb00/+0xcf0/+0xee0/+0x10d0`, then `FUN_1400ca5f0` for the totals |
| `0x1400c93b0` | — | 552 | pool **stop**: sets the stop byte `param_1[0x1374] = 1` and wakes every slot condition variable |
| `0x1400c95e0` | — | 567 | shutdown/join: logs through the engine logger, calls `FUN_1400cb840`, then `Sleep(10)`; returns a thread count |
| `0x1400c9920` | — | 108 | registers the **calling** thread in a slot: flat id counter at `pool+0x1368`, cap 100, 0x70-byte per-thread record from `pool+0x12e8` |
| `0x1400ca070` | — | 45 | **submit**: `job->vtable[1]` prepare, pop a 0x28-byte node from `pool+0x1310`, then `FUN_1400ca250` |
| `0x1400ca250` | — | 426 | routes a node to the private ring (`FUN_1400cb2b0`) or the stealable heap (`FUN_1400cca60`), decided by `job->vtable[0x20]()` |
| `0x1400ca400` | — | 495 | creates one OS thread per `(slot,index)`: name from `UNK_145052ff0 + slot*8`, `SetThreadPriority` from table `0x14504d2b0`, `SetThreadAffinityMask` |
| `0x1400ca5f0` | — | 315 | computes the per-slot totals from `GetSystemInfo`, caps the sum at 62, shaves the largest slot |
| `0x1400ca810` | — | 157 | **runs a job**: `job->vtable[0x10](job,arg)`, then `FUN_1400caa00`, then the completion signal `FUN_1400cc100`; the acquire/release pairs around it are the per-slot lock |
| `0x1400caca0` | — | 106 | the thread body: `while (pool[0x1374] == 0) FUN_1400cbca0(pool, self, 1, …)` |
| `0x1400cb2b0` | — | 191 | push into the bounded **private ring** (`mask = 2*cap-1`, head/tail `+0x18`/`+0x20`, grow by doubling) |
| `0x1400cbca0` | — | 79 | **one scheduler step**: walks the slot's peers at `slotBlock+0x40`, takes from `peer+0x50` (heap) or `peer+0x28` (ring), else parks on `FUN_1400d2100` |
| `0x1400cc820` | — | 196 | pops one node from the node pool at `pool+0x1310` (`vtable+8` alloc path) |
| `0x1400cca60` | — | 24 | the **sift-up** of the stealable binary heap, keyed by `job->vtable[0x20]()` |
| `0x1400d2090` | — | 106 | **signal**: `OR` a 64-bit bit into `handle+0x40` under the CS, then `WakeConditionVariable`/`WakeAllConditionVariable` |
| `0x1400d2100` | — | 18 | **wait**: `while ((mask & *(u64*)(h+0x40)) == 0) SleepConditionVariableSRW(h+0x30, h+8, 10 ms)`, then clears the bits |

Not classified here (a further 140 functions of this dump): the container/template plumbing
(`FUN_1400cc180`, `FUN_1400cc8f0`, `FUN_1400d1b20` …), the logger adapters (`FUN_1400cd1f0`,
`FUN_1400cdfe0`, `FUN_1400ce270`, `FUN_1400ce6d0`) and the 0x70-slot allocator (`FUN_1400d0140`,
896 B). Grep the `.c` by address.

### 10.3 `frame.c` — `141c35000..141c54000`, 87 functions, 10 named

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141c35770` | `CGraphicsSettings_ApplyAndClamp` | 90 | applies/clamps the graphics settings block at `[0x1462bc5e8]`; clears the dirty word `+0x1b0` |
| `0x141c36140` | — | 168 | **`rd3d::CMessageQueue` constructor** (vtable `0x1451f1a60`), allocates the 0x88-byte buffer |
| `0x141c363d0` | — | 579 | the only function in the dump that logs under **`Common\MessageQueue.cpp`** (path string `0x1451e3ae0` REF'd here): the queue's flush/commit path, using the lock block at `[0x1462bc1a8]+0xf8` |
| `0x141c36620` | — | 87 | queue **begin(opcode)**: grows to ≥8 bytes, writes the opcode as a qword, `[+0x24]` = record start |
| `0x141c36680` | — | 95 | queue **append(size,data)**: length-prefixed copy at the write cursor |
| `0x141c367e0` | — | 135 | queue sub-class ctor (`&UNK_1451f19e8`), adds a 0x28-byte sentinel list |
| `0x141c376e0` | — | 904 | ctor of the object published as `[0x1462d7738]` (the render-message manager); raises a `CTempAllocatorInternal` name record (`0x1451e9b10`, length `0x17`) via `FUN_1443f16a0` — a name, not a log scope |
| `0x141c37c30` | — | 3,313 | installs renderer objects for kinds 0xe, 0xb, 0xd into one array at `[engine+0x348]` (slots `+0x70`, `+0x58`, `+0x68`), each constructed by `FUN_141dace10` with vtable `UNK_1451fb6e0`/`fb730`/`fbd18` |
| `0x141c389b0` | — | 2,406 | the pass **registration table**: 20+ `FUN_141c3d9f0(engine, kind, subkind, callback, name)` calls, including `TerrainShadowPassCallback` at `(…,1,…)` |
| `0x141c39400` | `TerrainShadowPassCallback` | 67 | `SubmitTerrainSceneGroup(p,6,4)` + `DrawTerrainNode(p,…,5,3)`; gated on `[0x1462bc5e8]+0x119` |
| `0x141c39500` | `TerrainReflectionPassCallback` | 45 | `SubmitTerrainSceneGroup(p,3,7)` + `DrawTerrainNode(p,…,4,8)` |
| `0x141c39550` | `TerrainOpaquePassCallback` | 56 | `SubmitTerrainSceneGroup(p,2,2)` and `(p,0,0)` + `DrawTerrainNode(p,…,1,1)` |
| `0x141c3f7b0` | `CRenderEngine_Create` | 2,860 | engine construction; logs under **`Common\RenderEngine.cpp`** (`0x1451e48f0`) |
| `0x141c40930` | — | 545 | logs under `Common\RenderEngine.cpp` too: the per-frame engine **update** (`FUN_141c40ce0` calls it first) |
| `0x141c40ce0` | — | 1,544 | **`BeginFrame`**: calls `FUN_141c40930`, then 40 managers at `engine+0xf0` (`i<0x28`) and 26 renderers at `engine+0x230` (`i<0x1a`), vtable `+0x40/+0x48/+0x50`; logs under `Common\RenderEngine.cpp` |
| `0x141c412f0` | `CRenderEngine_EndFrame` | 2,006 | **`EndFrame`**: manager/renderer finalisers, then the present `CALL [RAX+0xb0]` on `[0x1462bc820]` with `RDX=0,R8=0,R9B=(loads-in-flight==0)` |
| `0x141c41f80` | — | 19 | 19-byte thunk into the pass-graph entry; submits through `FUN_1400ca070` and executes the pass list |
| `0x141c42170` | — | 91 | **the pass-list executor**: iterates `ctx+0x10..+0x18`, `pass->vtable[0x248]` binds, `pass->vtable[0x28]` executes |
| `0x141c42600` | — | 13 | **quality applier**, not `ApplyFrameParams` — copies a 0x40-byte quality record, `FUN_141c35770` writes `+0x4c..+0x7c`/flags `+0x1b0`, `FUN_141d0dd30` applies device quality |
| `0x141c44880` | — | 852 | **commit one queue slot** (the `0x1400e8506`/`0x1400e8522` target): write buffer → read buffer |
| `0x141c44be0` | — | 15 | 15-byte thunk: the render tick that walks the per-thread queues |
| `0x141c45f30` | `DrainRenderMessageQueue` | 9 | 9-byte thunk into the drain loop: `FUN_141c36aa0` per record, then dispatch |
| `0x141c46150` | `ProcessRenderMessage` | **55,876** | **the opcode dispatcher, one compiler function, decompile fails** (§3.5). April 2024 lines: `0x141c4616f CMP EDX,0x152`, `0x141c46184 MOV EDX,[RCX+RAX*4+0x1c53648]`, `0x141c4618e JMP RDX` |
| `0x141c53ba0` | — | 3,764 | the last function of the range; calls `[+0x148]->vtable[0x50]()` repeatedly with `UNK_1451e8xxx` descriptors — a parameter/constant-buffer binder (INFERRED: no call site traced) |

### 10.4 `streaming.c` — `141dcb000..141de1000`, 120 functions, 12 named

The `.tmc` / `.ctt` page machinery. This is the dump the viewer work (W1/W2/W4, §13) stands on.

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141dcb150` | — | 777 | walk of the page list at `+0xb8` keyed by a `short*`, calls `FUN_141dcc610`, pushes to the vector at `+0x58` (lookup+queue; request-vs-evict not established) |
| `0x141dcb460` | — | 592 | the same walk with the list at `+0x128` and a 4th argument (page with payload) |
| `0x141dcd420` | — | 903 | per-page **upload**: page coordinates from `(float)iVar13 * fVar17`, then `FUN_141dce140` |
| `0x141dcd7b0` | — | 544 | **the only function in the dump that logs under `Common\Terrain\SessionTerrain.cpp`** (`0x1452015e0`): named-resource lookup (`UNK_145201668`) via `FUN_141daf9a0`/`FUN_141dafaf0` |
| `0x141dcdb60` | — | 727 | insert/update of a page record into the container at `+0x78` (`FUN_141db0a50`) |
| `0x141dce140` | — | 1,389 | creates a GPU resource (`HeapAllocate(0x20)`, device `+0x80` vtable `+0xb0/+0xb8`), then `[0x180](…,0x15,…)` |
| `0x141dce6b0` | — | 1,599 | per-node texture binding; packs coordinates as `uVar12>>2` / `uVar15 & 0x3fff` into `FUN_141e0d620` |
| `0x141dceec0` | — | 2,087 | **terrain node build**: `FUN_141dcf6f0`, `FUN_141e04970(+0xb8)`, `FUN_141de9c40`, two buffer binds (`[0x1462bc758]+0x1f0` and `+0x200`), then `VectorPushBack([0x1462bc750]+0x480)` |
| `0x141dcfb40` | — | 695 | **the `.ctt` height-page request**: only issues when `*(uint*)(param_1+0xd8) <= *(uint*)([0x1462d7748]+1000)`, calls `FUN_141f78490(…,0x70,…)` and sets `+0xd8 = tick + 2` |
| `0x141dcfe00` | `ComputeTerrainNodeVisibilityAndTransform` | 121 | the per-node visibility test; calls `FUN_141dcfb40` **inside** the level loop (§4.5) |
| `0x141dd00d0` | — | 1,532 | `.tmc` page open: two file names from the page coordinates (`UNK_1452018a8/8e4/8c8/8d8`), `FUN_141fccaf0`, then `FUN_141dd2540` |
| `0x141dd0700` | — | 1,716 | reads one mesh chunk from the open file: `FUN_1443d8d00`, tag seek `FUN_14009c350`, `FUN_141e27330` into `+0x90` |
| `0x141dd0dc0` | — | 1,056 | **the only function in the dump that logs under `Common\Terrain\StreamedTexture.cpp`** (`0x145201820`) |
| `0x141dd11e0` | — | 2,374 | height-page decode: `FUN_140099120`, `FUN_141debb60`, tag walk `FUN_14009c350`, `FUN_141e069c0` |
| `0x141dd2540` | — | 2,532 | mesh-page build: sub-buffers of 1 and 0x8000 (`FUN_1400b18b0`), three extra nodes (`FUN_141e06760(…,3)`) |
| `0x141dd3290` | `CreateTerrainCompressJob` | 624 | builds the compress-job description (tags `0x145201980`, `0x145201958`, `0x145201938`; `FUN_141e09d10`) |
| `0x141dd41c0` | — | 559 | **`CHeightPage::UploadPages`** (per `ENGINE-PERFORMANCE-WHERE.md`): `FUN_141dd56b0`, then the copy `[0x158](…)` |
| `0x141dd4c40` | — | 1,928 | release/rename pass over the page texture vectors at `+0x108` and `+0x138`, in three string-tagged groups (`0x1452011e0`, `0x1452011d8`, `0x1452012cc`) |
| `0x141dd5980` | `CTerrainIslandCtor` | 921 | island ctor; **sets the object's class name to `CTerrainMeshClusterTree`** — the literal at `0x145201d78`, length `0x17` (`FUN_14004f460(puVar1,&UNK_145201d78,0x17)`) |
| `0x141dd5f60` | `CreateTerrainIslandPageTextures` | 2,153 | page-texture creation; calls `CTerrainIsland_BuildQuadTreeLevels` and `FUN_141ddc5d0` |
| `0x141dd6890` | `CTerrainIslandSerializeBinary` | 5,075 | the `.rd3d` header/document reader; logs under `Common\Terrain\TerrainIsland.cpp` (`0x1452014a0`). **Direction not established** (AGENTS.md: it reaches both `FileDb_ReadStringField` and `FileDb_WriteTag`) |
| `0x141dd9e30` | — | 1,278 | builds a page record from a size/level pair (`FUN_141e10a80`, `FUN_1402e3b70`) |
| `0x141ddc1a0` | — | 28 | **the byte accountant** for the residency budget: no calls at all, three sums — `u16` index bytes, `(v−b) & ~0xf` vertex bytes, `(r−b)/0x70*0x70` record bytes |
| `0x141ddc310` | — | 39 | touch: move the page to MRU and add its bytes to the counter |
| `0x141ddc430` | — | 49 | unlink: subtract the bytes and remove from the LRU list |
| `0x141ddcd00` | — | 455 | the **page-level rule** `((baseRes << L) * scale + 0.5) > 127`, or `L` is the last level |
| `0x141ddced0` | — | 108 | 108-byte helper used next to the level rule; stride-0x28 accessor (role not established) |
| `0x141ddcf40` | — | 2,788 | the page-record release/unlink body (largest function of the dump besides the reader) |
| `0x141dde030` | — | 339 | **mesh-page request**, gated by `*(int*)(lVar1+0x3088) < 3` then `+= 1` (three in flight) |
| `0x141dde190` | — | 405 | releases a page record and its chunks |
| `0x141dde390` | — | 2,362 | page-payload build (`FUN_141e04…` family); not read in detail |
| `0x141ddecd0` | — | 1,734 | chunk decode chain (`0x141ddcbe0 → 0x141ddbe80 → 0x141e238b0 → 0x141ddecd0` per AGENTS.md) |
| `0x141ddf4c0` | `BuildTerrainPatchMeshBuffers` | 106 | patch mesh vertex/index buffer creation |
| `0x141ddf610` | `BuildTerrainMeshInstances` | 1,982 | instance records for one mesh |
| `0x141ddfdd0` | `RecycleTerrainBakeSlice` | 143 | returns a bake slice to its pool |
| `0x141de0c00` | `ReadTerrainMeshLevelHeader` | 3,664 | the per-level mesh header reader |

### 10.5 `culling_batch.c` — `141da4000..141db0000`, 130 functions, 19 named

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141da4c90` | `IsTerrainRenderingEnabled` | 32 † | two bit tests on `[0x1462d7748]+0x304/+0x308` (return `& 0xffffff01`) |
| `0x141da4cb0` | `TerrainSceneContainerCtor` | 407 | ctor (vtable `UNK_1451fc358`), registers the node comparator `TerrainChunkPriorityGreater` at `+0xb0` |
| `0x141da4f80` | `InitTerrainTechniques` | 142 | creates the technique array; `ReleaseTerrainTechniques` is its mirror |
| `0x141da5010` | `ReleaseTerrainTechniques` | 368 † | destroys the technique array |
| `0x141da5180` | `CollectTerrainChunkSubtreePostOrder` | 15 | recursive post-order walk of a chunk subtree (`+0x38 + i*8` children, depth `+0x58`) |
| `0x141da5210` | `ResetTerrainSceneLists` | 353 | clears every scene list (`+0x8/+0x100/+0x98/+0x48`) each frame |
| `0x141da5590` | `UpdateTerrainNodeFlags` | 137 | per-node bake flags; calls `BuildTerrainPatchMeshBuffers` and `ComputeTerrainNodeVisibilityAndTransform` |
| `0x141da5770` | `RefreshTerrainTechniques` | 25 | re-registers a technique when `[0x1462bc5e8]+0x1b0 & 0x20` |
| `0x141da57b0` | `RebuildTerrainMeshes` | 169 | **the per-frame terrain driver**: `RefreshTerrainQuadTree(…)` → `SelectVisibleTerrainChunks(engine)` → `AssignTerrainInstanceLodLevels(engine,2)` and `(engine,0)` |
| `0x141da5990` | `RegisterTerrainTechnique` | 2,469 | builds each technique's parameter set from string keys (`0x145200718`, `0x1451fd3c0`, `0x1451eac70`, …) |
| `0x141da6340` | `CreateTerrainObject` | 171 | allocates the terrain scene object (vtable `UNK_1451fa2e8`) |
| `0x141da63f0` | `ResetTerrainGroupNodes` | 13 | clears a group list |
| `0x141da6450` | `RebindTerrainPasses` | 18 | loops the pass list calling `BindTerrainPassResources` |
| `0x141da64b0` | `SelectVisibleTerrainChunks` | 82 | **the culling loop + chunk budget**: reads the cap from `[0x1462bc5e8]+0x170`, pushes roots on a heap (comparator `+0xb0`) and stops at `scene[0x1a8] <= scene[0x1ac]` |
| `0x141da6940` | `AddIslandToSceneGroup` | 18 | adds an island's chunks; uses the tick at `[0x1462d7748]+1000` and `+0x3d4/300.0` for a fade |
| `0x141da6b00` | `AddTerrainChunkToSceneGroups` | 68 | adds one chunk to the visible groups; calls the visibility test twice |
| `0x141da6d90` | `AssignTerrainInstanceLodLevels` | 38 | per-instance LOD: `settings+0x9c / settings+0xbc`, `GetTerrainLodRadius()`, `SelectTerrainLodByDistance`, then `QueueTerrainMeshUpdateJob` |
| `0x141dac1e0` | `BindCameraConstantBuffer` | 617 | three `FUN_1443d8d00` memcpy groups (the camera CB is `+0xd8/+0xf0/+0x108`) |
| `0x141daf4f0` | `EnsureConstantBufferFrameSlot` | 112 † | lazily allocates a per-frame constant-buffer slot at `+0x48 + i*8` |

### 10.6 `props_batch.c` — `141df4000..141df5000`, 4 functions, no names

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141df4470` | — | 1,267 | **`rd3d::OptimizeProps`** (§3.6 merge-key body). **New:** it logs under `Common\Utilities\Config\ConfigOptimizer.cpp` (`0x1452022b0`), so the *file* is ConfigOptimizer, not a props file. Calls `FUN_141f07120` (value equality), `FUN_141df3d90` (group build), `FUN_141cbe7f0`/`FUN_141cbe8f0` (index insert) |
| `0x141df4970` | — | 1,273 | second merge path: `FUN_141df3050` compare, `FUN_141c9b8f0`, `FUN_141e5c300([0x1462bc7e8], …)`; also logs under `ConfigOptimizer.cpp` |
| `0x141df4e70` | — | 181 | 181-byte wrapper: `FUN_144997054` (a hashed lookup) → `FUN_141df4970` |
| `0x141df4f30` | — | 511 | per-instance merge decision: `FUN_141df2bb0`, two `FUN_144997054` lookups, `FUN_141cc6ce0` |

**Why only four functions.** The dump range is 4 KB. The merge helpers this file calls —
`FUN_141f07120`, `FUN_141df3d90`, `FUN_141cbe7f0`, `FUN_141df2bb0`, `FUN_141df3050` — are all
**outside** `141df4000..141df5000` and are in no dump (§11, gap G4).

### 10.7 `timing.c` — `141eb0000..141eb5000`, 24 functions, no names

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141eb0050` | — | 953 | timing-block initialiser; role not established (the neighbouring `0x141eb06c0` is the object constructor `RenderObjectFactoryCreate` case 1 calls with a 0x6e2d8-byte block, `0x141c3dd70`) |
| `0x141eb0d00` | — | 1,101 | per-frame timing accumulation |
| `0x141eb11b0` | — | 4,217 | **the benchmark CSV writer**: `.\Benchmarks\` (`0x14520c708`), header `Frame;Time (ms);FrameTime (ms);PresentTime (ms);` (`0x14520bfc0`), log `rd3d::CStatisticsManager::BenchmarkStopped` (`0x14520c728`); **logs under `Common\Manager\StatisticsManager.cpp`** (`0x14520c760`) |
| `0x141eb23b0` | — | 1,081 | the overlay text rows |
| `0x141eb2c90` | — | 1,707 | overlay layout/blit |
| `0x141eb3db0` | — | 2,522 | **the timing overlay**: divides `+0x6e200/+0x6e204` (wait-for-GPU) and `+0x6e208/+0x6e20c` (frame time), prints the four rows and the 0.5 ms CPU/GPU verdict |
| `0x141eb4790` | — | 1,335 | overlay draw |
| `0x141eb4cd0` | — | 1,492 | overlay teardown |

### 10.8 `texture_streaming.c` — `141ec0000..141ee0000`, 162 functions, 2 named

This dump is **the texture object layer, not the TMMU**. The budget/update functions the analysis
cites — `TMMU_ComputeBudget 0x141dec590` and `TMMU_Update 0x141dec6f0` — lie **below**
`0x141ec0000` and are in no dump (§11, gap G2).

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141ec1750` | `TextureManager_ResolvePath` | 222 | resolves a texture path from the record at `param_1` |
| `0x141ec1830` | `TextureManager_ResolveDowngradedPath` | 454 | builds the **lower-level** variant and marks the texture *downgraded* (the devblog's "low-res first") |
| `0x141ec1fa0` | — | 860 | the only function here that logs under `Common\Manager\UndiscoveredManager.cpp` (`0x14520d380`) |
| `0x141ec29b0` | — | 2,761 | not read in detail — the largest creation-side function in this range; role not established |
| `0x141ec3510` | — | 1,625 | not read in detail; role not established |
| `0x141ec3b70` | — | 2,241 | not read in detail; role not established |
| `0x141ed6720` | — | 1,141 | **`cbModelCull` setup** (constant-buffer name `0x14520e340` REF'd at `0x141ed6a51`, per §5.2) |
| `0x141ed6e90` | — | 1,228 | logs under `Common\Model\ModelRenderContext.cpp` (`0x14520e350`) |
| `0x141ed7cf0` | — | 4,007 | largest model-side function in the dump; not read in detail |
| `0x141edc370` | — | 7,448 | the single largest function in all eight dumps; not read in detail |

### 10.9 `residency.c` — `14f990000..14fa00000`, 68 functions, no names

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x14f9937f0` | — | 95 | **page-job completion + eviction**: `+0x3088 -= 1`, `FUN_141ddc310` (touch), then `if ([cache+0x20] && 0x5000000 < *(int*)(cache+0x24))` walk the LRU and `FUN_141ddc430` + `FUN_141dde190` |
| `0x14f995930` | — | 1,409 | lock/unlock pairs only in the head — a barrier/init helper; body not read |
| `0x14f9adbc0` | — | 635 | registers a job into the pool (`FUN_1400c9920([0x1462bc210],1,0xffffffff)` in the adjacent function `FUN_14f9adf90`) — the residency work is a **job-pool** consumer |
| `0x14f9b6d60` | — | 400 | sweeps three object vectors (`+0x200`, `+0x218`, `+0x230`) calling vtable `+0xa8/+0x88/+0x40` — a per-frame eviction sweep |
| `0x14f9b8340` | — | 336 | resource lookup by name in the registry at `[0x1462bc750]+0x43` (`CompareStringName`) |
| `0x14f9bc2b0` | — | 1,580 | jump-table body the decompiler could not recover (`Could not recover jumptable at 0x14f9bc5ff`) — a good candidate for `disasm` |
| `0x14f9c75a0` | — | 436 | per-page cost/priority: `PowFloat32((byte)param_3 * 7.0 / 100.0, 0x400ccccd)` (0x400ccccd = 2.2f) |
| `0x14f9fc600` | — | 2,090 | second unrecoverable jump-table body (`0x14f9fc944`) |

The **80 MiB compare** is at `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000` — offset `0x52` into
this 95-byte `.pdata` region, i.e. **inside** it; the decompiled body then continues past the region
(the LRU walk), which is the `0x141da64b0`-style merge of §10.1(b). So this function is both the
completion handler and the eviction loop. The 68-function dump contains the *eviction* side; the
*cache insert* side lives on `0x1462bc758+0xc0`'s object and is partly outside the range (G6).

### 10.10 The engine's own source tree, read from the binaries' path strings

**What the strings are, and how many there are.** Both binaries embed their build paths as *log scope
strings* — a function that logs sets `obj+0xa8 = &<path string>` before calling the logger. That
makes each path string a **name for the code that uses it**, which is the best locator available
without a PDB (no PDB exists; RTTI names are obfuscated — AGENTS.md).

Measured by raw scan of the two inventories:

| | Anno 1800 | Anno 117 |
|---|---:|---:|
| distinct paths containing `Source\` | **866** | **392** |
| …`<root>\Source\Components\` | **393** (`D:\Projects\Anno7\Source\Components\`) — *matches the brief* | **327** (`D:\Projects\Anno8MS\…` 326 + `D:\Projects\Anno8\…` 1) |
| …`<root>\Source\ExternalComponents\` (third party) | **464** (`Anno7` 168 + `AnnoEngine` 296) | **8** (`Anno8` 7 + 1 relative) |
| …other roots | `E:\Projects\Anno7\Source` 1, `Anno7\sm_output` 1, `C:\Projects\Anno7\Source` (in the 866) | 58 Wwise SDK paths (`C:\Jenkins\ws\wwise_…`) |
| …**`RenderEngine\`** paths | **59** (all under `Anno7`: 58 `D:\`, 1 `E:\`) | **12** |

1800 therefore has **four** build roots in its strings — `D:\Projects\Anno7\Source` (397),
`C:\Projects\Anno7\Source` (164), `D:\Projects\AnnoEngine\Source` (296, all
`ExternalComponents`), `E:\Projects\Anno7\Source` (1) — and **only the two `Anno7` roots contain the
engine's `Components\` tree**; `AnnoEngine` contributes vendored code only, by path at least.

Two honest corrections to the brief's numbers:

- 117 has **327** distinct `Source\Components\` paths, not 647 (330 raw matching lines; the full
  `Source\` scan gives 392 distinct, of which 58 are Wwise). The 647 figure is not reproducible from
  `inventory-117\strings.tsv` by any pattern tried.
- The 117 path set is dominated by gameplay, not rendering: of the 326 `Anno8MS\Source` paths,
  **311 are `Components\GameSession\…`**, 10 `RenderEngine`, 3 `GameClient`, 1 `RDNet`, 1 `RDSdk`.
  1800's `Components\` set is the opposite — it is the *engine's* file list. **That asymmetry is why
  the 1800 performance map exists and the 117 one does not**: the anchors are in 1800's strings and
  largely absent from 117's.

The Anno 1800 `RenderEngine` subtree (59 path strings). Addresses are the string's own address in
`inventory\strings.tsv`; they are the operand a `refs` call turns into the using function.

```
RenderEngine\
├── Common\
│   ├── MessageQueue.cpp                0x1451e3ae0   → frame.c  0x141c363d0
│   ├── RenderEngine.cpp                0x1451e48f0   → frame.c  0x141c3f7b0 (Create), 0x141c40930, 0x141c40ce0 (BeginFrame)
│   ├── RenderInterface.cpp             0x1451e5050   → no function of the eight dumps REFs it
│   ├── Aftermath\Aftermath.cpp         0x1451e9360
│   ├── Bink\BinkMovie.cpp              0x1451e9c90
│   ├── Cloth\ClothEdgeTessellator.cpp  0x1451e9e30
│   ├── Config\ConfigMaterialTransformData.cpp 0x1451ea240
│   ├── Device3D\Device3D.cpp           0x1451ec020
│   ├── DistanceCluster\LowPolyData.cpp 0x1451ec2d0
│   ├── EffectFile\Grammar\ANTLREffectFile.g 0x14521a9b0, 0x14521d6e0
│   ├── Ghost\GhostObject.cpp           0x145209be0
│   ├── Manager\
│   │   ├── SessionManager.cpp          0x14520bd80
│   │   ├── ShaderManager.cpp           0x14520b8f0
│   │   ├── StatisticsManager.cpp       0x14520c760   → timing.c 0x141eb11b0  (the benchmark CSV writer)
│   │   └── UndiscoveredManager.cpp     0x14520d380   → texture_streaming.c 0x141ec1fa0
│   ├── Material\Grammar\ANTLRMaterial.g 0x14525f8f0, 0x14529ff60
│   ├── Model\ModelRenderContext.cpp    0x14520e350   → texture_streaming.c 0x141ed6e90
│   ├── PostEffect\PostSequenceCompiler.cpp 0x14520f460
│   ├── PostEffect\PostSequenceLexer.cpp 0x14520f9a0
│   ├── PostEffect\PostSequenceParser.cpp 0x145210320
│   ├── Prop\PropRenderContext.cpp      0x145210480
│   ├── Renderer\ClothRenderer.cpp      0x1451fdc20
│   ├── Renderer\MiscRenderer.cpp       0x1451fdfb0
│   ├── Renderer\ParticleRenderer.cpp   0x1451fed10
│   ├── Session\Session.cpp             0x145200f70
│   ├── Terrain\
│   │   ├── TerrainIsland.cpp           0x1452014a0   → streaming.c 0x141dd6890 (CTerrainIslandSerializeBinary)
│   │   ├── SessionTerrain.cpp          0x1452015e0   → streaming.c 0x141dcd7b0
│   │   └── StreamedTexture.cpp         0x145201820   → streaming.c 0x141dd0dc0
│   ├── Utilities\
│   │   ├── AmdGpuServices\AmdGpuServices.cpp 0x1452021f0
│   │   ├── Config\ConfigOptimizer.cpp  0x1452022b0   → props_batch.c 0x141df4470, 0x141df4970
│   │   ├── GPUInfo\GPUInfo.cpp         0x1451f5ef0
│   │   ├── Nuggets\NuggetsAPIImpl.cpp  0x1451f60b0
│   │   └── Window\OutputWindow.cpp     0x1451f62e0
├── DirectX11\  (6 files: Device3D11 0x1451f6a30; Resources\ByteAddressBuffer11 0x1451f76b0,
│                FrameBuffer11 0x1451f7750, IndexBuffer11 0x1451f78a0,
│                StructuredBuffer11 0x1451f7820, VertexBuffer11 0x1451f7920)
├── DirectX12\
│   ├── Command\  (BreadcrumbBuffer12 0x1451f7520, CommandAllocatorPool12 0x1451f7e30,
│   │              CommandContext12 0x1451f7f00, CommandList12 0x1451f8020,
│   │              CommandQueue12 0x1451f8120, CommandTypes12 0x1451f8210, Fence12 0x1451f7980)
│   ├── Device3D\Device3D12.cpp         0x1451f7a30
│   ├── EffectFile\EffectFilePass12.cpp 0x1451f8440
│   ├── Manager\CommandManager12.cpp    0x1451f8dd0
│   ├── Manager\ShaderManager12.cpp     0x1451f8fb0
│   └── Resources\  (ConstantBuffer12 0x1451f9070, CPUDescriptorPool12 0x1451f8a40,
│                    DescriptorHeap12 0x1451f89b0, DynamicResourcePool12 0x1451f8aa0,
│                    FrameBuffer12 0x1451f8b90, ResourceTypes12 0x1451f8ce0,
│                    StaticResourcePool12 0x1451f9100, Texture12 0x1451f9200)
└── Windows\GUI\GUIFontWin.cpp          0x1451f9280
```

**CONFIRMED file↔function pairs** (both directions read: the path string's address, and the store
into `+0xa8` inside the dump): `MessageQueue.cpp`→`0x141c363d0`; `RenderEngine.cpp`→`0x141c3f7b0`,
`0x141c40930`, `0x141c40ce0`; `StatisticsManager.cpp`→`0x141eb11b0`; `ConfigOptimizer.cpp`→
`0x141df4470`, `0x141df4970`; `TerrainIsland.cpp`→`0x141dd6890`; `SessionTerrain.cpp`→`0x141dcd7b0`;
`StreamedTexture.cpp`→`0x141dd0dc0`; `UndiscoveredManager.cpp`→`0x141ec1fa0`;
`ModelRenderContext.cpp`→`0x141ed6e90`. **Nine files, twelve functions, sample = the eight dumps only**
(the other 50 of the 59 path strings have no REF in these dumps — they are elsewhere in `.text1`).

Two consequences worth carrying:

- **`rd3d::OptimizeProps` is in `Common\Utilities\Config\ConfigOptimizer.cpp`.** A future reader
  looking for the batching code should search that file's log scope, not a props file.
- **1800's `CTerrainIsland` *is* a `CTerrainMeshClusterTree`**: the ctor `0x141dd5980` writes the
  23-byte literal at `0x145201d78` into the object. So the class `0x141de21d0`'s quadtree belongs to
  is the cluster tree, and the `NodesPerMeshCluster` key (`0x1451e9af8`) is its shipped header field.

---

## 11. The gap register — G1…G11, and the commands that close them

`Source: audit/ENGINE-PERFORMANCE-DECOMPILED.md §5 "The gaps, and the exact command that closes each"`,
`"Stub / undecompiled status, measured"`, and `"Later additions (2026-11-13, after the index was written)"`.

Every gap below is a *dump-range* gap or an *analysis* gap, not a code mystery. Ranges are inclusive;
`<root>` = `C:\Users\vadim\AppData\Local\Temp\opencode\annore`.

| id | what is missing | why (evidence) | command that closes it |
|---|---|---|---|
| **G1** | the LOD quadtree and the per-cell ladder: `RefreshTerrainQuadTree 0x141de1e90`, `CreateTerrainQuadNode 0x141de21d0`, `GetTerrainLodPixelScale 0x141de3b60`, `GetTerrainLodRadius 0x141eba140`, `SelectTerrainLodByDistance 0x141e50380` | all five are **outside** all eight ranges (`streaming` ends at `141de1000`; `timing` covers only `141eb0000..141eb5000`) | `powershell -File tools\annore\ghidra.ps1 dumpall <root>\corpus\perf\lod.c range 141de1000 141de6000` — then `range 141e4f000 141e52000` for `0x141e50380` and `range 141eb9000 141ebd000` for `0x141eba140` |
| **G2** | the TMMU: `TMMU_ComputeBudget 0x141dec590`, `TMMU_Update 0x141dec6f0`, the downgrade threshold `0x141ebb0d6` | `0x141dec590 < 0x141ec0000` and `0x141ebb0d6 > 0x141eb5000`; `texture_streaming.c` starts at the texture *object* layer | `… dumpall <root>\corpus\perf\tmmu.c range 141de6000 141df4000` and `range 141eb5000 141ec0000` |
| **G3** | the opcode handlers themselves | `ProcessRenderMessage 0x141c46150` is one 55,876 B compiler function **and its decompile failed** (§10.1(c)) | no `decomp` will work. `… disasm 0x141c46150 0x141c46500` and then `searchbytes` the jump-table targets out of `0x141c53648` (`… hex 0x141c53648 0x54C`) |
| **G4** | props merge helpers `FUN_141f07120`, `FUN_141df3d90`, `FUN_141cbe7f0`, `FUN_141df2bb0`, `FUN_141df3050` | `props_batch.c` is a 4 KB range; all five addresses are outside it | `… dumpall <root>\corpus\perf\props_merge.c range 141cbe000 141cbf200` and `range 141df2000 141df4000` — **CLOSED by the later pass below** (`props_merge.c`, 258 functions) |
| **G5** | the settings/island-header readers the analysis cites by string: `0x141c72190` (`LODDistances`, `ObjectViewDistance`, `ClusterViewDistance`), `0x141c72510` (`MinMeshLevel`, `MaxMeshLevel`) | in `141c7xxxx`, no dump | `… dumpall <root>\corpus\perf\settings.c range 141c72000 141c73000` |
| **G6** | the residency *insert* side and the 80 MiB limit's other readers; also `0x141dec6f0`'s neighbours | `residency.c` is the eviction side only; `FUN_14f9cd3f0` shows a **128,608 B hole** in the analysis (`.pdata` 238 B) | `… dumpall <root>\corpus\perf\residency2.c range 14f9b0000 14f9d0000` then `… recover 14f9cd3f0` — **partly CLOSED** by `residency_sweep.c` below |
| **G7** | the names of job slots 0…7 | the slot-name array `UNK_145052ff0 + slot*8` is read by `0x1400ca400` (`StringInitFromLiteral(auStack_68,*(undefined8 *)(&UNK_145052ff0 + (u64)param_2 * 8))`) but the eight strings were never dumped; they are the only thing that would name the slots | `… hex 0x145052ff0 0x40` then `… ptrstr <each qword>` — **no dump needed** — **CLOSED 2026-11-13**, see C3 and §2.2b |
| **G8** | 117: the job pool, the mesh/height residency budget, the LOD predicate, the per-frame chunk cap, whether props are GPU-culled | four 117 functions recovered; 208,384 functions in `ghproj_117`, **all 1-byte stubs** (`inventory-117\summary.md`), so `xref`/`callers` say nothing until `recover` | per subsystem: `… --game 117 find "<term>"` then `… --game 117 refs <string addr>` then `… --game 117 recover <addr>` then `… --game 117 dossier <addr>`. Start from 117's own path strings: `0x1455e3fb0` (`TerrainMeshClusterTree.cpp`), `0x145602400` (`TerrainManager.cpp`), `0x1455e1540` (`TextureManagerFS.cpp`), `0x1455fea90` (`ModelManager.cpp`) — **partly CLOSED**: the job pool and the texture budget are in §14.3/§14.4 (C2) |
| **G9** | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` in 117 (string `0x1455c8fa8`, ref `0x14a5ad7dc`) | **corrected:** the ref is *inside* a real `.pdata` function — `begin=0xa5ad720 end=0xa5ad91d` (`pe_unwind.py`), unnamed, ref at `+0xBC`. Open only: whether `0x14a5ad7dc` is an instruction boundary | `… --game 117 py-query tools\annore\fn_inspect.py 14a5ad720` (recover + disassemble in **one** session), then read `+0xBC` |
| **G10** | the `submit` vtable slot `0x141c366e0` (the `CMessageQueue` `+0x40` slot of `READER-COMMAND-STREAM.md` §0) | `0x141c366e0` is **absent from `frame.c`'s index** (nearest entries `0x141c36680`, `0x141c367e0`), so either it is a tail of `0x141c36680` or it is undefined code Ghidra folded | `… verify 0x141c366e0` (force-disassembles) and, if it reports no function, `… recover 0x141c366e0` |
| **G11** | 117's benchmark/statistics writer (the analogue of 1800's `0x141eb11b0`) | 117 has no `StatisticsManager.cpp` path string, but it does carry the class scope string `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` (1 hit in 133,131 strings) | `… --game 117 refs 0x145602680` → the containing function → `… --game 117 dossier <addr>` |

**Stub / undecompiled status, measured:**

- Anno 1800: **1 of 753** dumped functions has no C (`ProcessRenderMessage 0x141c46150`). The dumps
  themselves are complete; their *source project* is all 1-byte bodies, which is why `callers`/`xref`
  are empty for these functions and why every size column reads 1 (§10.1(a)). Two more functions the
  decompiler only partly recovered are `FUN_14f9bc2b0` (`Could not recover jumptable at
  0x14f9bc5ff`) and `FUN_14f9fc600` (`0x14f9fc944`); `FUN_141c44f20` carries `Control flow
  encountered bad instruction data`.
- Anno 117: **208,384 / 208,384** functions are 1-byte stubs in `ghproj_117`; the four dossiers are
  the only performance code with a real body. Nothing else in 117 can be read until `recover` runs.
  (WHERE's project count is 208,560 — C5.)

### 11.1 Later additions (2026-11-13, after the index was written)

Two gaps this index could not close were the 117 project holding every function as a 1-byte stub (so
`dumpall` returns nothing usable) and 1800's `14f9c8000` block having `.pdata` extents but no `Function`
objects at all (so `dumpall` finds 5 of 1,228). Two scripts now close them.

| file | what it is | functions | size |
|---|---|---:|---|
| `corpus\perf117\terrain_streaming.c` | 117, `1423e0000..1423f0000`, recovered per entry | 58 | 272 KB |
| `corpus\perf117\terrain_render_block.c` | 117, `1423f0000..142500000`, recovered per entry | **1,705** | 4,965 KB |
| `corpus\perf\props_merge.c` | 1800, `141f05000..141f10000` (G4, the prop merge helpers) | 258 | 280 KB |
| `corpus\perf\residency_sweep.c` | 1800, `14f9c8000..14f9d6000`, swept by `.pdata` (G6 — 1,223 functions the project never defined) | **1,223** | 1,901 KB |

Scripts (in `%TEMP%\opencode\annore\`): `dump_range.py` walks the project's function entries in a range
and recovers each before decompiling (the 117 case); `dump_sweep.py` walks the **PE exception table**
via `function_range`, so it can define and decompile code the listing has never seen (the 1800 case).
Both print `DUMPED / FAILED / SKIPPED16`, so an uncovered part of a range is visible instead of silent.

**The residency budget's logic is now in C** — the overload test that the instruction at
`0x14f993842` performs reads with `+0x24` the payload byte counter and `+0x20` the "has a budget" flag;
the body is quoted in §4.2.

Totals after this pass: **Anno 1800 ≈ 2,327 functions** (1,099 indexed + 1,223 swept + 5 recovered),
**Anno 117 = 1,763**.

---

## 12. What could not be established, and what was tried

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §9` (verbatim rows, including the two that were later
resolved). Rule 7/8: an absence claim states the scan.

| item | status | what was tried |
|---|---|---|
| the **class name** of the job pool and the job manager | UNKNOWN | `ghidra.ps1 find task/job/worker/ThreadPool`, `grep` over `strings.tsv` (110,261 strings), `funcs` name search. Neither object has a log string; the pool block `0x1400c8000…0x1400d3000` is unnamed. The names used here (`pool`, `manager`, `job`) are descriptive only. |
| what each **job slot is for** (which subsystem owns slot 1…7) | **RESOLVED** (2026-11-13) | `ghidra.ps1 ptrstr 0x145052ff0 10` reads the slot-name array itself: `0 Base`, `1 Background`, `2 UI`, `3 Game`, `4 Network`, `5 AdditionalGame`, **`6 Render`**, `7 AdditionalRender` — and the ninth slot is not a pointer, so the array is exactly 8 entries. This confirms slot 6 = the frame thread (§2.2b) by name as well as by the `CMP R15D,0x6` at `0x1400c929a`. |
| whether `Present` is called with a **non-zero SyncInterval** | **RESOLVED 2026-11-28** (C17) | The engine's own wrapper call passes `EDX=0` (`0x141c41620 XOR EDX,EDX`), but the DXGI present `FUN_141d453d0` (vtable slot 6, the only caller of the swapchain's `Present`) reads `settings+0x70`: `141d45422 MOV RAX,[0x1462bc5e8]` / `141d45429 MOV EDX,[RAX+0x70]` / `141d4542c CALL R9`, flags 0. `ApplyAndClamp FUN_141c35770` clamps it to 0/1. Evidence: `ANNO1800-18` §4.3, `ANNO1800-17` §3.9.6. |
| the **producer of the wait-for-GPU counter** (`stats+0x6e200/8`) | UNKNOWN | Decompiled `FUN_141eb3db0` (the consumer) only. Whether the value comes from a `D3D12` timestamp query or from a fence-wait accumulator is not settled. |
| an **occlusion / hi-Z** pass | not found | `grep` for `hiZ`/`HiZ`/`occlusioncull` over `strings.tsv`; the only `Z_REDUCTION*` defines are the SDSM shadow partition reduction (`SHADER-DEFINE-TABLE.md:190-192`). Absence claim limited to the string inventory and the pass list in `ENGINE-PASS-INVENTORY.md`. |
| the **dispatch site** of `prop_culler.fx` / `model_culler.fx` | UNKNOWN | Only the setup functions were located (`FUN_141f07fc0` for `cbPropCull` at `0x141f082f1`, `FUN_141ed6720` for `cbModelCull` at `0x141ed6a51`). The `Dispatch` + `ExecuteIndirect` pair was not decompiled; the capture proves they run (146/190 indirect draws), not where they are issued. |
| **`island+0xac` / `+0xb0`** | **HAVE (2026-11-28)** | `+0xac` = cell size, `+0xb0` = unit scale (`+0xa4/+0xa8` cells, `+0xb4` divisor); producer `CTerrainIsland::Init 0x141dd5f60` copies descriptor qwords at `0x141dd5f8d`/`0x141dd5f98`; consumer `0x141ddcd00`. Serializer has no store. |
| `SelectTerrainLodByDistance`'s **fourth argument** and `settings+0xb8` | **CORRECTED 2026-11-28** | The terrain caller passes FLT_MAX (`141da6e6d`/`141da7024`/`141da7036`), but the prop caller `FUN_141d82d40` loads `[RDI+0x24]` (`141d82e03`) and only its quay branch forces FLT_MAX (`141d82e28 CMP EDX,4` / `141d82e2d MOVSS XMM3,[0x14550e03c]`) before `141d82e54 CALL 0x141e50380`. `instance+0x24` is initialised to FLT_MAX at `141da7090`; a finite writer is not established (7 FLT_MAX immediate stores in range; non-immediate `MOVSS` writers unclassified). The cull is **not dead on the prop path**; the viewer keeps its screen-size cull (quay exempt). `settings+0xb8` is `MinimumObjectSizeInPixels` (`ANNO1800-07` §4.5). |
| the viewer's **actual per-frame draw count** | **measured 2026-11-28** (§1.4) | 221 draws/frame (69 instanced), 4,006 instances, 392,054 triangles at 4K Ultra on `colony03_a01_01`; 194 draws at 1280×720. The per-instance draw gap is already closed by instancing; the remaining 4K cost is GPU per-pixel work in `water-ocean` (3.84 of 6.15 ms). |
| whether `0x5000000` is **adjustable** | INFERRED no | It appears only as the immediate at `0x14f993842`; no config read was found feeding `cache+0x24`'s limit (`ENGINE-STREAMING.md` UNKNOWN 8, unchanged). |

Two rows of `§4.4` are open in the same sense and live in §6.4: the **runtime writer of the effective
prop-fade multiplier** (NOT FOUND, with the scan listed) and the **`tiers[i] → settings+0x90` copy**
(NOT FOUND, scans listed). Either is closed by the concrete next step named there, not by a guess.

---

## 13. The implementation plan — what the viewer changes, in the order that pays

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §8 "The gap table" and §11 "Implementation plan"`.
"Engine" = address + the line that proves it. "Viewer" = `file:line` in this repository.

### 13.1 The three biggest wins, in order (before the detail)

1. **W1 — stop building the island up front.** The 62 s and the 44.6 s `terrain.heightsources`
   stage are one design decision: `Terrain.Build()` materialises the whole island, and
   `SynthesizeAll()` runs the engine's *GPU* kernel on the CPU for every page. The engine has no
   equivalent stage; it synthesises per page, on the GPU, for pages a visible node asked for.
2. **W2 — account residency correctly and let it be evicted.** The 8–13 GiB is the same decision
   plus `SynthesizedCacheLimit => int.MaxValue` and one 12288² RGBA8 tint atlas. The engine caps in
   compressed-payload bytes (`0x5000000`) and evicts LOD-aware.
3. **W4 — feed the LOD selection from shipped bounds, not from the built mesh.** The predicate is
   already ported and already runs per frame; it just runs too late to save anything. Add the
   engine's `settings+0x170` per-frame chunk cap at the same time.

W3 (draw submission) is real but **bounded at roughly 2×**, not an order of magnitude — the
measurement in §3.7 is the reason to say so. W5 and W6 are consequences of W1/W2, not separate
projects.

### 13.2 W1 — the whole island is built on the CPU at load, and every intermediate is kept

| | |
|---|---|
| **engine** | A node is only "visible" when its height page is resident, and the page is requested **inside the visibility test**: `ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00` calls `FUN_141dcfb40` (the `.ctt` request) in the middle of its per-level loop. Normals come from a **GPU** compute pass (`csSynthesize` / `csComputeNormalMap`, `terrain_compress.fx:214-222`, `:297-304`). At most **one page every two ticks** (`0x141dcfb40`: `param_1+0xd8 = tick + 2`) and **three mesh pages in flight** (`0x141dde030`: `cache+0x3088 < 3`). |
| **viewer** | `Terrain.cs:65` `Terrain.Build()` builds **one mesh for the whole island** in a single call: `Terrain.cs:93` `DecodeMeshLevels` (every level), `Terrain.cs:127` `LoadHeightSources`, `Terrain.cs:140` `Colorize` over every vertex. `TerrainBuilder.HeightSources.cs:63` `heightPages.SynthesizeAll()` runs the shipped GPU kernel **on the CPU for every page**. `TerrainHeightPages.Cache.cs:10` `SynthesizedCacheLimit => int.MaxValue` — "viewer rule: no CPU eviction", added because an LRU re-synthesised pages and turned the load into 108 s. |
| **the difference that costs us** | 62 s of load + the whole `heightsources` (44.6 s) and `colorize` (5.1 s) stages. The engine has **no equivalent stage at all**; it never materialises a whole-island height field or a whole-island coloured mesh. |
| **win** | Remove the up-front pass: synthesise a page when a selected node needs it, keep at most the resident set, and colour per-vertex only for nodes actually accepted. Everything needed already exists — `TerrainNodeSelection.Select` runs per frame (`Dx12Viewer.ShippedTerrainBakeLive.cs:135-136`, `Dx12Viewer.Terrain.cs:233-234`), and `TerrainHeightPages` is already lazily synthesised per page (`TerrainHeightPages.Cache.cs:24`). |

### 13.3 W2 — residency is counted in the wrong unit, and nothing is evicted

| | |
|---|---|
| **engine** | `0x14f993842 CMP dword ptr [RDI + 0x24],0x5000000` — 80 MiB, over **compressed page payload** (u16 indices + 16-byte vertices + 0x70-byte records, `FUN_141ddc1a0`), with LOD-aware LRU eviction (`0x14f9937f0`). Textures are a **separate** manager with a **separate** budget from `DXGI_ADAPTER_DESC.DedicatedVideoMemory` (`TMMU_ComputeBudget 0x141dec590`), and start downgraded. |
| **viewer** | `Dx12Viewer.cs:45` `EngineResidencyBudget = 80L * 1024 * 1024` — the engine's number, but applied as `80 MiB / (512²·4 B) = 80 slices` of an **RGBA8** normal-page array (`Dx12Viewer.cs:251-252`), and not applied at all to the CPU mesh, the CPU height fields or the tint atlas. The 12288² tint atlas is 576 MiB CPU + 576 MiB GPU (`Terrain/TintAtlas.cs:202,230,312`), and the engine's equivalent is the shipped page set (`TintMapLevels/BaseTextureData`, 149 MB on the sample island, `RUNTIME-DELIVERY.md` §1). |
| **the difference that costs us** | The 8–13 GiB. The engine's 80 MiB buys *far more pages* than 80 MiB of RGBA8 because the payload is compressed; and it is a budget, not a floor. |
| **win** | Account residency in the engine's unit (compressed payload bytes), and stop holding CPU copies after upload (`ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §4 already lists this, together with the measured 3.8 GB → 1.3 GB prop win from `RawDds`/TMMU). The tint atlas is the single biggest remaining item: it must become per-page textures, not one 12288² RGBA8 image. |

### 13.4 W3 — one draw per prop instance, no GPU culling, no indirect submission

| | |
|---|---|
| **engine** | Instances are merged by **(mesh, material id)** (`rd3d::OptimizeProps 0x141df4470`) and culled on the GPU by `prop_culler.fx` / `model_culler.fx` (`PropGPUCull_DrawArgs`, `cbPropCull`), submitted as `ExecuteIndirect`. Measured: **146–190 `ExecuteIndirect` calls carry 35,141 / 84,378 instances**, up to 9,216 in one draw. The engine does *not* instance everything: 2,033 / 2,448 of its indexed draws still have one instance. |
| **viewer** | `Dx12Viewer.Props.cs:1230` `DrawIndexedInstanced(indexCount, 1, 0, 0, 0)` — called once per instance from the prop loop; the only instanced path is plants (`Dx12Viewer.ShippedPlants.cs:826`). A 2,007-prop island therefore issues ≥ 2,007 prop draws per frame (the log's "2,007 instance(s)" figure for `colony03_a01_01`), before terrain, shadow cascades and water — against a whole engine frame of 2,269–3,186 draws across **all** passes. There is also no per-instance culling beyond the frustum sphere test at `Dx12Viewer.Props.cs:1059`. |
| **the difference that costs us** | The engine's advantage here is real but **bounded (~2×), not 10×** — and it is bought mostly by the GPU culler and the indirect path, not by instancing. The viewer's larger per-frame risk is that every prop draw rewrites its constants (`SetGraphicsRoot32BitConstants`, `Dx12Viewer.Props.cs:1068`) and re-binds nothing, so the CPU cost per prop is a full root-constant write. |
| **win** | Step (a), CPU only: one instance buffer + one draw per (mesh, material) group, keeping the existing per-instance constants only for the groups that need them. Step (b), only if still short: the GPU culler. Do not promise a 10× draw-count reduction — the measurement says ~2×. |

### 13.5 W4 — LOD exists, but it selects over an already-built whole island

| | |
|---|---|
| **engine** | Quadtree split on projected size `P = (error/(2 tan d))/K` with `P <= 1.0` accept (`0x141de2cb7`/`0x141de2cba`), floor `island+0xd8` = `MinMeshLevel`, ceiling `island+0xdc` = `MaxMeshLevel` (`0x141de224d`/`0x141de2253`), `K = 2^bias·512/hEff` (`0x141de3b60`), plus a five-entry distance ladder with a 10,000 m² (100 m) fade band in squared space (`SelectTerrainLodByDistance 0x141e50380`). And a **hard cap on chunks drawn per frame** (`SelectVisibleTerrainChunks 0x141da64b0`: `if (scene[0x1a8] <= scene[0x1ac]) goto next`). |
| **viewer** | The quadtree, the pixel scale and the fade are **already ported and already run per frame**: `Terrain/TerrainNodeSelection.cs:110-121` (`PixelScale`), `:123-178` (`Select`), called at `Dx12Viewer.ShippedTerrainBakeLive.cs:135-136` and `Dx12Viewer.Terrain.cs:233-234,1212-1213`. |
| **the difference that costs us** | Not the predicate — the **input**. The selection runs over `_nodeBounds`, which `Dx12Viewer.cs:1145` builds from the **fully built** terrain (`TerrainNodeSelection.BuildBounds(terrain)`), so the cost the selection is supposed to avoid has already been paid. There is also no equivalent of the engine's per-frame chunk cap. |
| **win** | Feed `Select` from shipped per-node bounds (`rd3d` `MinYArray`/`MaxYArray`, already read — `TerrainNodeSelection.cs:60-73`) so it can run **before** the mesh exists, and add the `settings+0x170` chunk cap. |

### 13.6 W5 — no per-thread command stream, so no overlap of load and frame

| | |
|---|---|
| **engine** | Loader posts `0x81`/`0x83`/`0x85` to the per-thread `rd3d::CMessageQueue` and **returns**; the frame thread drains them (`FUN_141c45f30` → `FUN_141c46150`) and runs the handlers inline. Up to 62 pool threads with work stealing (§2). |
| **viewer** | `Program/Program.Viewer.cs:272-310` runs `load.terrain`, `load.tint`, `load.scene` sequentially on one thread and only then starts drawing. |
| **the difference that costs us** | No overlap at all: the first frame cannot appear until every stage is done, and none of the 62-thread budget is used for the expensive parts (the load is `Parallel.ForEach` only inside `SynthesizeAll`, `TerrainHeightPages.Cache.cs:16`). |
| **win** | Smallest honest version: make the island arrive as a job and let the viewer render the parts already resident (the engine's own model). This is the largest refactor and should follow W1/W2. |

### 13.7 W6 — GPU timing: the engine measures and reports, the viewer does not

| | |
|---|---|
| **engine** | `FUN_141eb3db0` overlay: Frame Time / Wait-for-GPU Time / CPU-only Time and a GPU-vs-CPU verdict at 0.5 ms; `FUN_141eb11b0` writes `.\Benchmarks\benchmark_*.csv` with `Frame;Time (ms);FrameTime (ms);PresentTime (ms);`. |
| **viewer** | `Log.Time` stages exist for load (`Terrain.cs:69-146`, `Program.Viewer.cs:83-376`) but there is no per-frame GPU timer and no frame-time history. |
| **the difference that costs us** | Not frame time directly — it is that a per-frame regression is invisible, which is exactly the trap `RUNTIME-DELIVERY.md` §8 records (the software fallback rendered every frame for a whole session). |
| **win** | Cheap: a timestamp query pair per frame plus the two engine rows (frame time, wait-for-GPU). No adaptation to copy — the engine does not adapt either. |

### 13.8 The four steps, each separately verifiable

Step 0 (landed) is §1.3. Each step below is a complete, separately verifiable change with its own gate,
not a sketch.

**Step 1 — build the island per node, on demand (the 62 s).**
The shipped data is already per node: `island.Meshes` is a list of `GameIslandPage` with `Level`, `X`,
`Y`, and `TerrainBuilder.MeshPages.cs:41-45` decodes every level-0 page into one merged
`TerrainBuildState`. Step 1 decodes a page into a **chunk** and keeps the chunk, exactly as
`RecordCoarseRawChunks` already does for the coarse levels (`TerrainBuilder.MeshPages.cs:75`), and the
draw uses `TerrainNodeSelection.Select` (already running per frame) to pick which chunks are built.
Heights come from the node's own pages, so the CPU height field and the vertex colouring are computed
for **built** nodes only, not for 1.67 M vertices up front. Verification: the same frame at the same
camera before/after must be identical for a fully visible island (bit-identical PNG), plus the 301
island gate.

**Step 1, the concrete edit** (the measured order of work; nothing here is speculative). Today
`Terrain.Build` is `TerrainBuilder.cs:65-149`: `DecodeMeshLevels` fills `s.vertices/normals/skirts` for
every page, then `LoadHeightSources` synthesises every page (`TerrainBuilder.HeightSources.cs:63`), then
`Colorize` walks all vertices (`TerrainBuilder.Colors.cs:84`), then `BuildNearPath`, `FinishMesh`,
`Partition`. The restructure is one loop instead of three passes:

1. **Per page, in the page loop of `DecodeMeshLevels`** (`TerrainBuilder.MeshPages.cs:42-45`): decode
   the page's chunks into a local list, resolve the page's own height field
   (`TerrainHeightPages` already caches per page), assign `Position.Y` and `Normal` for the vertices of
   **this page** (the code in `Colorize:100-116` moves here, parameterised by the page), sample the
   material colour for those vertices (`materials.Sample`, `Colors.cs:88`), then **drop the field** —
   peak residency becomes one page instead of 2,637, and the 2,804 MiB goes away.
2. **Keep** the merged `s.vertices/indices` while `Partition` still consumes a whole-island mesh, so the
   frame is unchanged. `Colorize` then only needs to handle vertices with **no** page (coarse field
   fallback) and the skirt vertices added later by `DropIncompleteAndSkirtTriangles`.
3. **`SynthesizeAll()` is deleted from the load path.** It exists only to pre-warm the cache for the
   later passes and to feed `ReportHeightAgreement`; with step 1 the synthesis happens exactly once per
   page, in the pass that consumes it. The agreement report moves behind an explicit diagnostic flag
   (it must not silently disappear — it is how the shipped quantisation was validated).
4. **Then** the same per-page unit becomes the streaming unit: the chunk list `Partition` builds is
   already what the renderer streams (`Dx12Viewer.cs:1158`), so a page that the residency budget has no
   room for is simply not built, and `TerrainNodeSelection.Select` decides.

Acceptance for each sub-step: `--no-props --no-water` frame **bit-identical** to the frame of the
previous build at the same camera, `terrain.heightsources` and the working set printed before/after, and
the 301-island gate at the end. What must not change: `CoversIslandFootprint`, the per-level page counts
(`lod level N: X page(s) shipped, Y used`), and every `RenderOmission` line that names a missing page.

**Step 2 — residency in the engine's unit, with eviction (the 8–13 GiB).**
`TerrainHeightPages.Cache.cs:10` has `SynthesizedCacheLimit => int.MaxValue` with a comment saying the
engine's 80 MiB "held ~70 of benchmark_island's 163 level-0 pages", i.e. the budget was applied to
**float fields** instead of the engine's compressed page payload (`0x14f993842`, §4.2). Step 2 counts
the payload the engine counts (u16 indices + 16-byte vertices + 0x70-byte records) and evicts
LOD-aware as `0x14f9937f0` does. Step 2 is what makes Step 1's working set small.

**Step 3 — the tint atlas as pages, not one texture (the 1.1 GiB).**
`Terrain/TintAtlas.cs` builds a 12288² RGBA8 atlas = 576 MiB CPU + 576 MiB GPU, against the shipped
page set the engine streams (149 MB of BC1 on the sample island). Step 3 uploads tint pages for the
selected nodes and drops the whole-island image; the shader samples the same page grid it samples now.

**Step 4 — draw submission (per frame, bounded at ~2×).**
`Dx12Viewer.Props.cs:1230` issues `DrawIndexedInstanced(indexCount, 1, …)` per instance, so
`colony03_a01_01` issues ≥ 2,007 prop draws per frame. The engine merges by `(mesh, material id)`
(`rd3d::OptimizeProps 0x141df4470`) and culls on the GPU into `ExecuteIndirect`. Step 4 goes to
**instancing first** (one draw per mesh+material, no GPU cull) because the capture says the engine
itself still issues 2,033–2,448 single-instance draws per frame, so the ceiling here is roughly 2×,
not 10×. GPU culling is a later step, if the instanced path is still the bottleneck.

**Not worth doing yet:** the frame pacing (§3.3) and the GPU timing writer (§8) — the engine's present
already behaves like ours and it never auto-tunes; adding measurement without fixing Step 1 would only
document a 62 s load.

---

## 14. Anno 117 — status, and how to find the same things

`Source: audit/ENGINE-PERFORMANCE-WHERE.md` "Anno 117 — status, and how to find the same things" (including
the trap and the whole job-pool/Jolt block); `audit/ENGINE-PERFORMANCE-DECOMPILED.md §2.3, §3, §4`. The
game is named on every claim; **no 1800 address is reused as a 117 address.**

### 14.1 What exists (as of 2026-11-13)

At the time of writing there is **no established 117 map**. What does exist:

- `Anno117.exe` under `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`.
- Project `ghproj_117` (image base `0x140000000`, **208,560 functions**, sha256
  `7a95636a…349e6f`), with **no analysed listing** — the same situation as the 1800 projects, so
  `verify` / `dossier` / `recover` / `refs` are the tools that work, and `xref`/`callers` fall back to
  a byte scan. (DECOMPILED measures **208,384 / 208,384 1-byte stubs** in the same project — C5.)
- A confirmed structural difference that changes the renderer, not the loader: 117 is **deferred**
  (`psTerrainDeferred`, `gbuffer.fxh`, `deferred_shading.fx`).
- 117 names its code section **`.sdata`** and gives it `r-x` (87.7 MB at `0x140001000`), where 1800
  has `.text` (82.6 MB). Nothing about an address should be assumed from that similarity.

### 14.2 Traps — known dead ends, read before trusting any 117 name

**Trap that was hit while writing this file.** The first 117 inventory reported `CreateTerrainQuadNode`
at `0x141de21d0` and `SelectVisibleTerrainChunks` at `0x141da64b0` — **the exact 1800 addresses**.
That is not a finding: the persistent rename overlay (`<root>\names.json`) was applied to *every*
session regardless of game, so the 187 evidence-based 1800 names were pasted onto 117 addresses. The
bytes settle it:

```
Anno1800.exe 0x141de21d0:  MOV [RSP+0x20],R9 ...   (CreateTerrainQuadNode prologue)
Anno117.exe  0x141de21d0:  48 89 42 68 = MOV [RDX+0x68],RAX   (an unrelated function)
```

117's `strings.tsv` does not contain the text `CreateTerrainQuadNode` at all. The overlay is now
scoped per game (`names_overlay_path()` → `names.json` for 1800, `names-117.json` for 117, empty until
a 117 name is proven there), and the 117 inventory was regenerated. **Any 117 `named.tsv` produced
before that change is unusable.**

**Do not treat 1800's rule as the default.** The two games are recorded side by side as independently
verified implementations: 1800 sizes the pool from `GetSystemInfo().dwNumberOfProcessors` with a
`cores + 11` total and a hard 62 cap; 117 sizes per slot with `min`/`max` in two modes and a
hard-coded 4. Only the *shape* is shared (one pool object, per-slot thread arrays, a priority per slot,
condition-variable waits); **no number transfers.**

### 14.3 The 117 job pool — found by import, not by string

117 imports `GetSystemInfo` at IAT `0x1453accc0` (`inventory-117\imports.tsv`), `refs` on it gives 9
call sites, and two of them are inside **`FUN_140425000`** (1,011 bytes) — 117's pool constructor, the
counterpart of 1800's `FUN_1400c8fb0`. Its neighbourhood (`0x140424000..0x140427000`) also holds
`SetThreadPriority` (`0x1404253xx`), `SetThreadAffinityMask`, `GetCurrentThreadId` and
`SleepConditionVariableCS`.

**The worker counts, from the instructions (corrected 2026-11-13 — an earlier transcription was wrong).**
There are **two modes**, selected by the byte at `[R13+1]`, and each mode gives **two different counts**:

```asm
; mode A  ([R13+1] != 0)
1404250dd CALL [GetSystemInfo]
1404250e3 MOV  EBX,0x3
1404250e8 CMP  [RSP+0x68],EBX        ; cores vs 3, unsigned
1404250ec CMOVC EBX,[RSP+0x68]       ; below  -> EBX = cores     => EBX = min(cores, 3)
1404250f1 CALL 0x140423fa0           ; the processor-count helper
1404250f6 ADD  EAX,-0x2              ; cores - 2   (unsigned wrap at cores < 2)
1404250f9 MOV  EDI,0x3
1404250fe CMP  EAX,EDI
140425100 CMOVA EDI,EAX              ; above  -> EDI = cores-2    => EDI = max(3, cores - 2)

; mode B  ([R13+1] == 0)
140425105 CALL [GetSystemInfo]
14042510f MOV  EAX,0xa
140425114 CMP  EBX,EAX
14042511b CMOVA EBX,EAX              ; above  -> EBX = 10         => EBX = min(cores, 10)
140425116 MOV  EDI,0x1               ; the other count is the constant 1
```

So **`CMOVC` gives the `min` and `CMOVA` gives the `max`**, and both appear: the first slot takes
`min(cores, 3)` in mode A and `min(cores, 10)` in mode B, while the second takes `max(3, cores − 2)` in
mode A and the constant `1` in mode B. The slot calls that follow carry the count in `EDX` and a priority
in `R9D` (`0x14042512b MOV EDX,EBX / MOV R9D,3 / CALL FUN_140424b30` for the first slot,
`0x140425132 … MOV EDX,4 / MOV R9D,2` for the second), so slot counts are mixed — one derived, one fixed 4 —
which matches the shape of 1800's eight fixed counts rather than a single formula.

**Edge case, corrected 2026-11-13:** the subtraction is `ADD EAX,-2` with no guard, so the pathological
value is at **one** logical processor (`cores−2 = 0xFFFFFFFF`, `max(3, …)` = 4,294,967,295). At **two**
processors the result is `0x00000000` → `max(3, 0)` = **3**, i.e. benign:

| logical processors | `cores − 2` (unsigned) | mode-A second count |
|---|---|---|
| 1 | `0xFFFFFFFF` | 4,294,967,295 |
| 2 | `0` | 3 |
| 3 | `1` | 3 |
| 5 | `3` | 3 |
| 6 | `4` | 4 |

`0xFFFFFFFE` would need zero processors, which `GetSystemInfo` cannot report. So the dangerous
configuration is a single logical processor, and mode B (`min(cores,10)` / `1`) is the small-machine path —
`[R13+1]` is a caller-set mode selector, not a machine property.

**The slot ledger, read from the nine `FUN_140424b30` call sites (stride `0x1f0`, count in `EDX`, priority
in `R9D`).** This is the table that must be used instead of a formula, because only two of the nine counts
are derived:

| # | slot object | count | priority |
|---|---|---|---|
| 1 | `R13+0x340` | `EBX` = `min(cores,3)` (mode A) / `min(cores,10)` (mode B) | 3 |
| 2 | `R13+0x530` | **4** | 2 |
| 3 | `R13+0x720` | **1** | 4 |
| 4 | `R13+0x910` | **1** | 3 |
| 5 | `R13+0xb00` | **1** | 3 |
| 6 | `R13+0xcf0` | `EDI` = `max(3,cores−2)` (mode A) / **1** (mode B) | 3 |
| 7 | `R13+0xee0` | **2** | 2 |
| 8 | `R13+0x10d0` | **1** | 5 |
| 9 | `R13+0x12c0` | **4** | 6 |

Nine slots, not eight; seven counts are constants and two are derived, and each slot carries its own
priority. **The ledger is the artifact — not a formula.** Summing the `EDX` arguments:

```
T_A(C) = 14 + min(C,3) + max(3, C-2)      T_B(C) = 15 + min(C,10)
```

| logical processors | mode A | mode B |
|---|---|---|
| 2 | 19 | 17 |
| 4 | 20 | 19 |
| 6 | 21 | 21 |
| 8 | 23 | 23 |
| 16 | 31 | 25 |

Those are **sums of slot capacity arguments, not verified counts of running OS threads** — `FUN_140424b30`
stores the number and then allocates a lock object, so a thread total is a separate claim:

```c
void FUN_140424b30(param_1, param_2, count EDX, slot, param_5, priority R9D) {
    *slot      = count;                       // the ledger's EDX  -> slot->capacity
    *(u64*)(slot + 2) = 0xFFFFFFFFFFFFFFFF;
    slot[4]    = priority;                    // the ledger's R9D  -> slot->priority
    FUN_140428190();                          // clear the slot's arrays
    q = alloc();
    InitializeCriticalSection();              // one lock per slot
    InitializeConditionVariable();            // one condition variable per slot
    *(u8*)(q + 7) = 1;  LOCK(); q[8] = 0xFFFFFFFF; UNLOCK();
    *(slot + 0x76) = q;                       // slot->queue/lock object
}
```

So each of the nine slots owns **its own critical section and condition variable** (the
`SleepConditionVariableCS` seen at `jobpool_117.c:1115`), and `EDX` is a capacity, `R9D` a priority. The
nine-row ledger stays first-class for exactly that reason: the queue and stealing work will be described
per slot, not per pool.

**Evidence terminology, to prevent a wrong reading:** 117 has **9 image-wide IAT references to
`GetSystemInfo`**, of which **2 are direct calls inside `FUN_140425000`**; separately, `FUN_140425000` makes
**9 calls to `FUN_140424b30`**, one per slot. The constructor does not call `GetSystemInfo` nine times.

**The central question — do the nine slots own worker populations, or are they scheduling queues? —
answered for this block: neither is created here.** A scan of all **89** functions in
`corpus\perf117\jobpool_117.c` for `CreateThread(`, `_beginthreadex`, `CreateThreadpoolWork`,
`CreateThreadpool`, `ResumeThread`, `NtCreateThreadEx`, `RtlCreateUserThread` and `QueueUserWorkItem`
returns **zero** hits; the only thread API in the block is `GetCurrentThreadId()` at **six** sites:

```
jobpool_117.c:910   FUN_140424290 (80 B)
jobpool_117.c:1582  FUN_140425000 (1011 B)   the constructor
jobpool_117.c:1944  FUN_140425f80 (806 B)
jobpool_117.c:2088  FUN_1404262b0 (425 B)
jobpool_117.c:2257  FUN_1404264e0 (665 B)
jobpool_117.c:2344  FUN_140426780 (408 B)
```

**What the scan proves, exactly:** *no direct* thread-creation import is referenced inside this block. It
does **not** exclude an indirect call, a wrapper, a native `NtCreateThreadEx`, or thread-pool infrastructure
reached through a function pointer — so "thread creation happens elsewhere" is the only safe reading, and
even that is limited to the direct-call case. Likewise `GetCurrentThreadId` is *consistent with* worker
registration but does not prove it: the decisive evidence is what each of the six callers does with the
returned id (a store into a per-slot table would settle it; `FUN_140425000` does
`*(ulong *)(lVar13 + 0x10 + plVar10[-1]) = GetCurrentThreadId()`, which is such a store and is the one
site where registration is already visible).

So `FUN_140424b30`'s `(capacity, priority)` pair describes a **slot** — capacity, priority, and its own
CS/CV — and does not prove an owned worker group. This matches 1800's shape, where the pool also does not
spawn from its own constructor and threads register themselves into a slot (`FUN_1400c9920`).

**Four hypotheses about what the capacity enforces, all still open** and each a different engine design:
(a) a cap on registered workers per slot, (b) a cap on outstanding work / queue occupancy, (c) a
work-distribution weight among existing workers, (d) a priority-specific scheduling parameter. The probe
that separates them is image-wide: for every `CreateThread`/`_beginthreadex`/native/indirect creation site,
does the caller read `slot->capacity` (`+0x0`) or `slot->priority` (`+0x10`), and what does it do with the
start routine's return value.

**Current conclusion, to be kept explicit in the cross-game record:** 117's pool constructor creates
**nine synchronised scheduling structures**, not nine proven worker groups. Thread ownership, registration
and capacity enforcement are three separate questions, and 1800's implementation must not be read into
them.

**Who selects the mode — RESOLVED (2026-11-13): the caller hard-codes mode A, and the pool is a singleton.**

```asm
14223c57a  MOV  word ptr [RBP + 0x67],0x101   ; the mode word: byte0 = 1, byte1 = 1
14223c580  CMP  qword ptr [0x14735a920],0x0   ; already constructed?
14223c588  JNZ  0x14223c5b1                   ; yes -> skip construction
14223c58a  MOV  ECX,0x1568                    ; object size = 5,480 bytes
14223c58f  CALL 0x144f79c90                   ; allocate
14223c59b  CALL 0x140424bc0                   ; first half of the constructor
14223c5a1  MOV  qword ptr [0x14735a920],RAX   ; publish the singleton
14223c5a8  LEA  RDX,[RBP + 0x67]              ; RDX -> the mode word  => R13 inside the ctor
14223c5ac  CALL 0x140425000                   ; the pool constructor, mode byte = 1
```

So `[R13+1]` is the **second byte of a stack word the caller writes as `0x0101`**, i.e. **mode A**, and the
pool is a **process-wide singleton**: one 5,480-byte object at `0x14735a920`, constructed once under a
null guard. On a 16-logical-processor machine that gives slot 1 = `min(16,3)` = **3** and slot 6 =
`max(3,14)` = **14**, with the other seven slots at their fixed counts and priorities.

**Mode B is not reachable from the only call site.** It exists in the constructor but nothing in this build
passes a zero mode byte — so it is either dead in the client or reserved for another entry point this
build does not contain. That is the honest reading: the *capability* is compiled in, the *shipping path*
pins mode A. Its purpose is UNKNOWN and must not be guessed from the counts.

### 14.4 The 117 Jolt scheduler (confirmed 2026-11-13)

117 imports **Jolt Physics' `JobSystemThreadPool`** (`?CreateJob@JobSystemThreadPool@JPH@@…`,
`?QueueJob@…`, `?QueueJobs@…`, `?GetMaxConcurrency@…`, `?FreeJob@…`, ctor `0x1453ac6e0`), matching the
engine source path `RenderEngine\Common\Utilities\JoltPhysics\Jolt.cpp`. **One** static construction path:

```asm
14242b0c0  MOV  RBX,RAX              ; the object (0x2280-byte allocation, 0x40-aligned at 14242b0bd)
14242b0c8  TEST RAX,RAX / JZ         ; allocation-failure guard (NOT a singleton guard)
14242b0cd  MOV  EDX,0x800            ; inMaxJobs     = 2048
14242b0d2  MOV  R9D,0x2              ; inNumThreads  = 2
14242b0d8  MOV  R8D,0x8              ; inMaxBarriers = 8
14242b0de  MOV  RCX,RAX              ; this
14242b0e1  CALL qword ptr [0x1453ac6e0]
```

So: **2,048 max jobs, 8 max barriers, 2 background worker threads**; by Jolt's own
`GetMaxConcurrency() == mThreads.size() + 1` the **maximum concurrent jobs is 3** (two workers plus the
calling thread while it waits on a barrier — not three background threads). The concrete type is Jolt's
own (`*obj = &UNK_1455e7390`), not an engine subclass, so the worker implementation is `std::thread` +
`mThreads`, a creation path **distinct** from the seven direct `CreateThread` sites.

**Four different measurements, never interchangeable.** The documentation must keep them separate:

| measurement | 117 value | source |
|---|---|---|
| configured background workers (Jolt) | **2** | `14242b0d2 MOV R9D,0x2` |
| maximum job concurrency (Jolt) | **3** | `mThreads.size() + 1` |
| slot capacities (custom pool) | nine rows, two derived + seven fixed | the slot ledger above |
| OS threads created directly | seven call sites, counts unknown | IAT `0x1453accf0` refs |

Open, and each a separate proof: runtime cardinality of the Jolt object (where `RBX`/`[RSP+0x60]` is stored
and by whom — caller `0x143cf228e`); whether `SetNumThreads`/`Init` is called after construction (Jolt stops
and restarts its workers there); which subsystems call `CreateJob`/`QueueJob`; and whether any Jolt worker
thread id ever appears in the nine-slot registration table.

**The six dimensions (never count a worker twice):**

| dimension | 117 finding | how it was established |
|---|---|---|
| scheduling owner | Jolt `JobSystemThreadPool` (`/` custom nine-slot pool, `/` Windows pool — three owners) | imports + ctor call |
| C++ thread abstraction | `std::thread` inside Jolt's `mThreads` | Jolt's own implementation |
| CRT creation path | **not visible as an import** — see below | `imports.tsv` |
| direct Win32 creation | 7 `CreateThread` sites (`0x1453accf0`) | IAT xrefs |
| Windows-managed scheduling | `CreateThreadpool` in one vtable method; 1 `SubmitThreadpoolWork` instruction | IAT xrefs |
| custom engine scheduling | nine slots, per-slot CS+CV, registration store | `FUN_140425000` |

**The CRT path, measured:** `inventory-117\imports.tsv` contains **no** `_beginthreadex`, `_beginthread`,
`_Thrd_start`, `_Thrd_create` or `_endthreadex` import — the only thread-creation imports are
`CreateThread` (`0x1453accf0`) and the `CreateThreadpool*` family. So the MSVC STL's `_Thrd_start`
→ `_beginthreadex` path is **not** reachable through the import table of this image: either the CRT is
statically linked (the creation then lives inside the linked CRT and has **no IAT xref to find**), or
`std::thread` resolves somewhere this scan cannot see. **Consequence for the inventory: the seven
`CreateThread` sites are the engine's own call sites, not an inventory of every thread in the process.**
Jolt's two workers must be attributed by *thread id* at run time, not by counting call sites.

### 14.5 The first 117 anchors (established 2026-11-13, string → `LEA` → containing function)

117 keeps the engine's own scope strings in `.tls$`, exactly as 1800 does, and each of the strings below
has **one** code reference. The reference plus the containing function is the 117 analogue of a name, and
it is evidence: the instruction loads the address of the scope string that function logs.

| 117 subsystem | scope string (117) | string address | `LEA` site | containing function |
|---|---|---|---|---|
| terrain mesh streaming | `void __cdecl rd3d::CTerrainMeshClusterTree::LoadMeshCluster(unsigned int,unsigned int,unsigned int,bool,bool)` | `0x1455e3de0` | `0x1423e754a LEA RAX,[0x1455e3de0]` | **`FUN_1423e73b0`** |
| height page → texture upload | `rd3d::CTerrainCompressor::UploadToHeightTexture` | `0x1455e4020` | `0x1423e066a LEA RAX,[0x1455e4020]` | **`FUN_1423e0130`** |
| **texture streaming budget** | `rd3d::CTextureStreaming::UpdateEngineSettings` | `0x1455e4a08` | `0x1423fd4d7 LEA RAX,[0x1455e4a08]` | **`FUN_1423fd460`** — writes `{0x600, 0x28a, 500} × 0x100000` = **1536 / 650 / 500 MiB** |
| benchmark / statistics writer | `rd3d::CStatisticsManager::BenchmarkStopped` | `0x145602680` | — (anchor to `refs`) | UNKNOWN — see G11 |
| session terrain command | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` | `0x1455c8fa8` | ref `0x14a5ad7dc`, which lies at `+0xBC` inside the **unnamed** `.pdata` function `0xa5ad720..0xa5ad91d` (`pe_unwind.py`) | UNKNOWN (containing function identified by extent only) |

**A 117 correction worth keeping:** `halo::CBenchmarkHUDSceneObject` (`0x14558b768` → `FUN_141192fb0`) is
the benchmark **HUD scene object**, not the CSV/statistics writer. The 117 statistics anchor is
`rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` (C4).

**The two games' budgets are different mechanisms, and this is the single most important 117 fact we
have.** 1800 caps *mesh page payload* at **80 MiB** (`0x14f993842 CMP [RDI+0x24],0x5000000`). 117's
`CTextureStreaming::UpdateEngineSettings` writes **1536 / 650 / 500 MiB** — a *texture* budget triple.
Neither number may be used for the other game's stream.

Also present in 117 and worth opening: `rd3d::CTerrainCompressor::UploadToCoarseDisplTexture`,
`…::UploadToBC1Map`, `rd3d::CTerrainTextureBaker::{CreateResources, GenerateGranularityTexture,
BakeCoarseAlbedoTexture}`, `rd3d::CStreamedTexture::DoActualSplitImageDataLoading(rd3d::StreamedPage &)`,
`rd3d::CSessionTerrain::{CreateCoarseAlbedoTexture, CreateVegetateMask}`,
`rd3d::CModelManager::LoadModelObjectLOD`, `rd3d::CModelObject::InitLOD`,
`rd3d::CRenderEngine::{BeginFrame, UpdateEngineSettings, TestDevice}`.

**Still UNKNOWN in 117** (not searched exhaustively yet): the 80 MiB-equivalent residency literal, the LOD
predicate, the per-frame chunk cap, and whether props are culled on the GPU. Each is a
`find`/`verify`/`refs` pass away, not a guess.

### 14.6 The four 117 dossiers — what they prove

All four are `dossier` dumps (`callers`, `callees`, `strings and data`, C) under
`%TEMP%\opencode\annore\corpus\perf117\`. Sizes are `.pdata` bytes; instruction counts are the dossier
headers.

| file | function | `.pdata` | instr | proven role |
|---|---|---:|---:|---|
| `1423e73b0.txt` | `0x1423e73b0` | 796 | 195 | **`rd3d::CTerrainMeshClusterTree::LoadMeshCluster`** — the scope string `0x1455e3de0` and the file path `0x1455e3fb0` are both REF'd from it (`0x1423e754a`, `0x1423e753f`). Gate: `*(char*)(lVar8+0x20) != 0 && *(int*)(lVar8+0x2c) >= 3` skips the load, where `lVar8 = *(DAT_14735b590+0x168)` → **at most 3 cluster loads in flight** (INFERRED: the field is a counter, matching the shape of 1800's `cache+0x3088 < 3`, but it is a different field in a different object) |
| `1423e0130.txt` | `0x1423e0130` | 1,580 | 388 | **`rd3d::CTerrainCompressor::UploadToHeightTexture`** (scope string `0x1455e4020` REF'd at `0x1423e066a`). Early-outs unless four flags are set on `param_4` (`+0x8→+0x155`, `+0x10`, `+0x148`); sets a dirty bit `*(uint*)(param_3+0x48) \|= 1`; uploads `param_5+0x40 * 2` rows; a second path when `(*(int*)(param_5+0x1b8) * *(int*)(param_5+0x1b4) * 4) < 0x2001` (8 KiB) |
| `1423fd460.txt` | `0x1423fd460` | 683 | 151 | **`rd3d::CTextureStreaming::UpdateEngineSettings`** (scope string `0x1455e4a08` REF'd at `0x1423fd4d7`). **The 117 residency budget**: a 3-entry table `{0x600, 0x28a, 500}` selected by `*(uint*)(DAT_14735b4f0+0x1e8)` (clamped to 2), multiplied by `0x100000` → `param_4+0x148` = **1536 / 650 / 500 MiB**; then `−0x9600000` (150 MiB) or `min(−0xfa00000, level<<0x13)` when `param_4+0x16dc` is 1/2, plus `(*(u64*)(DAT_1474f56c8+0x128) − 0x200000000) / {10,20,40}` when `+0x16db` is set. Unit and values CONFIRMED from the immediates; **the meaning of `DAT_1474f56c8+0x128` is UNVERIFIED** — it is *some* memory value (total? available? a budget-struct field?); nothing in the binary names it, so the term may not be restated as "memory − 8 GiB"; "quality index" is INFERRED from the clamp (`docs/audit/CORRECTIONS-2026-11-13.md` §6) |
| `141192fb0.txt` | `0x141192fb0` | 818 | 206 | **`halo::CBenchmarkHUDSceneObject`** creation (scope string `0x14558b768` REF'd at `0x1411932ae`): builds the scene object, binds it through `FUN_14116ee40`/`FUN_140e73e40`, returns 1. **Correction (C4)**: this is the benchmark **HUD object**, *not* the analogue of 1800's CSV writer. 1800's CSV writer is `0x141eb11b0`, which logs under `StatisticsManager.cpp`; 117 has **no `StatisticsManager.cpp` path string** (0 hits) but *does* carry the class scope string `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` — that string, not this function, is the 117 anchor for the benchmark writer (G11) |

The fifth 117 anchor of §14.5, `rd3d::CRenderInterface::ProcessSessionCreateTerrain`
(string `0x1455c8fa8`, ref `0x14a5ad7dc`), is still **UNKNOWN** as a containing function, and it has
**no `.pdata` entry at that string's address** (it is a data address, not code) — the note in §14.5
stands: the `LEA` must be found with `searchbytes` for the `8D` form (G9).

### 14.7 The 117 `RenderEngine` subtree (12 path strings)

```
RenderEngine\
├── Common\
│   ├── EffectFile\Grammar\ANTLREffectFile.g 0x145612b70, 0x145617da0
│   ├── Manager\ConfigManager.cpp            0x1455fbe60
│   ├── Manager\ModelManager.cpp             0x1455fea90   (1800 has no such path in its strings)
│   ├── Manager\ShaderManager.cpp            0x1456011f0
│   ├── Manager\TerrainManager.cpp           0x145602400   (1800 has no such path in its strings)
│   ├── Material\Grammar\ANTLRMaterial.g     0x145618e50, 0x14569b0c0
│   ├── PostEffect\PostColorGrading.cpp      0x145605250
│   ├── Session\Session.cpp                  0x1455ea8c0
│   ├── Terrain\StreamedTexture.cpp          0x1455e3720
│   ├── Terrain\TerrainMeshClusterTree.cpp   0x1455e3fb0   → 117 0x1423e73b0 (LoadMeshCluster)
│   └── Utilities\JoltPhysics\Jolt.cpp       0x1455e6070   (new in 117)
└── Fusion\Manager\TextureManagerFS.cpp      0x1455e1540   (1800 has no `Fusion\` in its strings)
```

Differences that matter for the port, all read off the two string sets:

- 117 has **`TerrainManager.cpp`** and a `ModelManager` scope; 1800's terrain lives in
  `TerrainIsland.cpp` + `SessionTerrain.cpp` and its props in `ConfigOptimizer.cpp`. **A 1800 terrain
  file name is not a 117 terrain file name.**
- 117 gives the cluster tree its own file (`TerrainMeshClusterTree.cpp`) and its own function name
  (`rd3d::CTerrainMeshClusterTree::LoadMeshCluster`, string `0x1455e3de0`). In 1800 the class exists
  (name string `0x145201d78`) but its code is inside `TerrainIsland.cpp`'s reader
  (`0x141dd6890`) and the quad-tree functions at `0x141de1e90`/`0x141de21d0`.
- 117's `Fusion\Manager\TextureManagerFS.cpp` is a *separate* texture manager, which is consistent
  with 117 splitting the TMMU into a FS-aware path. Whether it replaces or wraps the TMMU is
  **UNKNOWN** (not traced).

### 14.8 The cross-game table — one row per subsystem

**No 1800 address is a 117 address**; where 117 is not proven the cell says so and names the command that
would settle it (§11). "Proven in 1800" always names the instruction or the body line that carries the
claim. (Rows for the 117 job pool and budget reflect **C2**: WHERE's instruction-level finding wins over
DECOMPILED's "UNKNOWN" row.)

| subsystem | proven in Anno 1800 (address) | proven in Anno 117 (address) | same mechanism? |
|---|---|---|---|
| **job / task pool** | pool ctor `0x1400c8fb0` (two `GetSystemInfo` calls, 8 slots at `+0x340…+0x10d0`), totals+caps `0x1400ca5f0` (sum ≤ 62), thread create `0x1400ca400`, register `0x1400c9920` (cap 100), submit `0x1400ca070`, steal `0x1400cbca0` over a heap sifted by `0x1400cca60`, wait `0x1400d2100` (64-bit mask + `SleepConditionVariableSRW(…,10)`), priorities table `0x14504d2b0` | pool ctor **`FUN_140425000`** (1,011 B; two `GetSystemInfo` calls; nine `FUN_140424b30` slots; mode A pinned by the caller at `0x14223c57a`), slot ledger §14.3 | **shape only** — 1800: 8 slots, `cores+11`, cap 62; 117: 9 slots, two derived counts + seven fixed, per-slot CS/CV. **No number transfers.** |
| **frame / pass order** | `BeginFrame 0x141c40ce0` (40 managers `+0xf0`, 26 renderers `+0x230`), pass executor `0x141c42170` (`pass->vtable[0x248]` bind, `+0x28` execute), `EndFrame 0x141c412f0` (present `0x141c41622 CALL [RAX+0xb0]`), queue drain `0x141c45f30` → dispatcher `0x141c46150` (one 55,876 B function), per-thread `CMessageQueue` ctor `0x141c36140` (vtable `0x1451f1a60`) | **partial**: `rd3d::CRenderEngine::{BeginFrame, UpdateEngineSettings, TestDevice}` exist as scope strings but **no address is proven**; `Common\MessageQueue.cpp` appears in **no** 117 path string | unknown; 117 is deferred (`psTerrainDeferred`), so pass order differs regardless |
| **mesh page load (`.tmc`)** | request gated by `*(int*)(l1+0x3088) < 3` at `0x141dde030`; open `0x141dd00d0`; chunk read `0x141dd0700`; build `0x141dd2540`; header `0x141de0c00` | `0x1423e73b0` `LoadMeshCluster` with `*(int*)(*(DAT_14735b590+0x168)+0x2c) >= 3` → skip (**at most 3 in flight**) | **the 3-in-flight rule is the same number in both**, on different objects/offsets (INFERRED correspondence) |
| **height page (`.ctt`)** | request `0x141dcfb40`, one per two ticks (`param_1+0xd8 = tick + 2`), priority `0x70`; visibility requests it inline (`0x141dcfe00`) | `0x1423e0130` `UploadToHeightTexture` — the *upload* half; the *request* half is **UNKNOWN** | 117 is proven to upload a height page to a texture; the 1800 has no such function in these ranges (1800's upload is `CHeightPage::UploadPages 0x141dd41c0`) |
| **residency budget** | `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000` = **80 MiB** over **compressed mesh payload** (`0x141ddc1a0`: u16 indices, 16-byte vertices, 0x70-byte records); eviction `0x14f9937f0` | **`0x1423fd460`**: `param_4+0x148 = {1536,650,500}[i] × 0x100000` = **1536/650/500 MiB**, a **texture** budget driven by a settings index | **No.** Different subsystems (1800: mesh pages, 80 MiB; 117: textures, 1536 MiB) and different units. 117's **mesh-page** budget is UNKNOWN |
| **LOD / quadtree** | `RefreshTerrainQuadTree 0x141de1e90`, `CreateTerrainQuadNode 0x141de21d0`, `P = (error/2tan d)/K` accept at `0x141de2cb7`/`0x141de2cba`, floor/ceiling `island+0xd8/+0xdc`, `K` from `0x141de3b60`; distance ladder `0x141e50380` | **UNKNOWN — needs recover.** 117 has `Manager\TerrainManager.cpp` (`0x145602400`) and `TerrainMeshClusterTree.cpp` as anchors; no LOD predicate located | unknown; 117's cluster tree is the natural candidate |
| **culling / draw selection** | `SelectVisibleTerrainChunks 0x141da64b0` (priority heap + per-frame cap `settings+0x170`, `9999` override), per-instance levels `0x141da6d90`, GPU prop/model cullers `prop_culler.fx` / `model_culler.fx` (`cbPropCull 0x145210518`, `cbModelCull 0x14520e340`) | **UNKNOWN** whether 117 culls props on the GPU. The model-cull setup function `0x141ed6720` is proven only for 1800 | — |
| **batching** | merge key (mesh, material id) in `0x141df4470` (`ConfigOptimizer.cpp`), insert `0x141cbe7f0`, group build `0x141df3d90`; `0x141df4970` second path | **UNKNOWN** | — |
| **timing / benchmark** | overlay `0x141eb3db0` (wait-for-GPU and frame time divided from `+0x6e200/8`), CSV writer `0x141eb11b0` (`.\Benchmarks\`, `Frame;Time (ms);…`) in `StatisticsManager.cpp` | `halo::CBenchmarkHUDSceneObject 0x141192fb0` = the **HUD object**, not the CSV writer. The CSV-writer analogue is **UNKNOWN**, but its anchor exists: `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` (G11) | — |
| **adaptive quality** | **not found**: `DynamicResolution`, `AdaptiveQuality`, `ResolutionScale`, `TargetFrameTime` → 0 hits over 1800's 110,261 strings | not searched in 117 beyond the above | both: measurement only |

### 14.9 Search terms, procedure, and what to write down

The search terms below are the engine's own log strings (`namespace::Class::Method`) and its settings
keys. They are what made the 1800 map possible without a PDB, and they are the first thing to try in 117:

| want | search term | 1800 hit |
|---|---|---|
| job pool / workers | `TaskPool`, `JobQueue`, `Worker`, `Thread` | none — the pool has **no** log string in 1800 either, which is why it was found by address (`0x1400c8000…0x1400d3000` block) |
| frame / pass list | `rd3d::CRenderInterface`, `ExecutePass`, `Present` | `rd3d::CRenderInterface::Process*` names in the jump table |
| streaming | `rd3d::CTerrainIsland`, `CHeightPage`, `CMeshPage`, `TMMU` | `CHeightPage::UploadPages 0x141dd41c0`, `TMMU_*` |
| LOD | `CreateTerrainQuadNode`, `RefreshTerrainQuadTree`, `MinMeshLevel` | confirmed in 1800 |
| culling | `SelectVisibleTerrainChunks`, `prop_culler`, `model_culler` | confirmed in 1800 |
| timing | `Benchmark`, `FrameTime`, `WaitForGPU` | `FUN_141eb11b0` writes the CSV |

Procedure (this is the same loop as 1800; nothing transfers by address):

```
# 1. build the 117 inventory once (strings/named/functions TSVs + tree + explorer)
powershell -File tools\annore\ghidra.ps1 --game 117 inventory

# 2. leads, instantly, no JVM
powershell -File tools\annore\ghidra.ps1 --game 117 find "Benchmark"
powershell -File tools\annore\ghidra.ps1 --game 117 find "Task"
powershell -File tools\annore\ghidra.ps1 --game 117 find "TMMU"

# 3. confirm on the instructions (117's projects have no analysed listing)
powershell -File tools\annore\ghidra.ps1 --game 117 verify <addr>

# 4. compare the shape with 1800 without carrying an address
powershell -File tools\annore\ghidra.ps1 --game 117 diff <117addr> <1800addr>
```

What to expect when the 117 search is done — and what to write down per subsystem, in 117 only:

1. the function's own address, its size, and the instruction that proves the behaviour (not the
   decompiled C alone);
2. the same four numbers the 1800 map records, so the games stay comparable: thread count source,
   residency budget literal, LOD predicate, and whether props are culled on the GPU;
3. an explicit `UNKNOWN` where a term does not appear, with the scan that was run (which TSV, which
   pattern, how many bytes/paths) — 117 has no `RunJob`-style names to lean on, so absence is a real
   possible answer.

Until that exists, **do not** reuse a 1800 number in 117 code. The viewer already keeps the two games
apart (`GameProfiles.Anno117.cs`); the same separation applies to every performance constant, including
the 80 MiB residency budget: it is 1800's, counted over 1800's compressed page payload, and 117's has
to be read from 117.

---

## 15. The devblog, as claims to check (and what the binary says)

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §10`. `https://www.anno-union.com/devblog-the-anno-engine/`
(2021-11-03, Frank / Senior 3D Programmer and Jan / Gameplay Programmer). Its claims, and what was found
here:

| devblog claim | binary |
|---|---|
| The engine has no official name; individual tools do ("Bob" for effects, the "Anno Editor" for islands). | consistent — no engine-level symbol exists; the tool names are not in the binary. Not checked further. |
| Anno's rendering is built for a **high-up camera**, and objects must "stay readily accessible in the memory" because the player switches places and regions quickly; sessions stay "ready". | **consistent and stronger**: residency is byte-capped per stream (§4) and the culler feeds indirect draws (§3.7) precisely so a large resident set is cheap to draw. The `0x5000000` budget is the "readily accessible" number. |
| Texture streaming shows a low-res variant first, then the full one. | **confirmed**, with the mechanism: `TMMU_ResolveDowngradedPath 0x141ec1830` loads a lower level first and marks the texture *downgraded*; the upgrade is *deferred*, not forced (`ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` §1b). |
| Masses of objects (houses, street tiles). | **measured**: 35,141–84,378 instances per frame at 2.3k–3.2k draws (§3.7). |
| 2205 reworked the terrain system; 1800 makes region switching instant at the cost of keeping sessions resident. | **consistent**: the terrain is a streamed page tree (`0x141de21d0`) with a demand request in the visibility test (§4.5), and `rd3d::CSession` is per region. |
| FSR support. | **confirmed**: `FSRUpscaling` settings key (`0x1451e9138`), `FSR_FP16_PATH` define (`0x14520ea70`), `.?AVFSR` RTTI descriptor. |
| *(the devblog says nothing about a job/task system)* | the job system in §2 is a **binary finding**, not a devblog claim. |

---

## Appendix A — reproduce (commands are evidence, not prose)

`Source: audit/ENGINE-PERFORMANCE-2026-11-13.md §12.`

```
# the job pool, its thread counts and the cap
ghidra.ps1 decomp 1400c8fb0 1400ca5f0 1400c9920 1400ca400 1400caca0 1400cbca0
ghidra.ps1 verify 0x1400c8fb0 | Select-String "1400c90a6|1400c90d2|0x1f0"
ghidra.ps1 verify 0x1400e4620 | Select-String "CALL 0x1400c9920"
ghidra.ps1 disasm 0x1400c9080 0x1400c90e8
ghidra.ps1 hex 0x145e51390 0x50                # the by-name import records used above

# the frame
ghidra.ps1 decomp 141c42170 141c412f0
ghidra.ps1 disasm 0x141c415f0 0x141c41660

# LOD / culling / streaming
ghidra.ps1 decomp 141e50380 141dcfe00 141da64b0 141de21d0 141de3b60

# timing
ghidra.ps1 decomp 141eb3db0 141eb11b0
ghidra.ps1 hex 0x14520cdd8 0x1b0

# draw counts (no game, replay dumps only)
python %TEMP%\opencode\annore\count_draws.py "<captures>\m01_frame18345.rdc.draws.jsonl"
python %TEMP%\opencode\annore\count2.py     "<captures>\m01_frame18345.rdc.draws.jsonl"
```

`count_draws.py` and `count2.py` are the only files that investigation created outside `docs/`.
Both are read-only `json.loads` loops over an existing `*.draws.jsonl`; neither touches the game,
RenderDoc, `src\` or `tools\annore\*`.

---

## Appendix B — the scripts the index created

`Source: audit/ENGINE-PERFORMANCE-DECOMPILED.md §6.`

The eight regeneration commands are in §10.0. The size column comes from a read-only PE scan, written
for the index and kept outside the repository:

```
%TEMP%\opencode\annore\pdata_sizes.ps1   -Exe <exe> -Out <tsv>     # RUNTIME_FUNCTION table -> begin/end/size
%TEMP%\opencode\annore\annotate_index.ps1 -Pdata <tsv> -IndexDir <corpus\perf> -Out <tsv>
%TEMP%\opencode\annore\size_table2.ps1   -Sizes <tsv> -IndexDir <corpus\perf> -Out <tsv>
%TEMP%\opencode\annore\head_funcs.ps1    -Dir <corpus\perf> -Lists <list> -Out <txt>   # function heads
%TEMP%\opencode\annore\sig.ps1           -Dir <corpus\perf> -Lists <list> -Out <txt>   # call/RVA signature
%TEMP%\opencode\annore\pathmap.ps1       -Dir <corpus\perf> -Paths <tsv> -Out <tsv>   # path string -> function
```

What each does, in one line: `pdata_sizes.ps1` walks the PE headers, reads data directory 3 and
writes every `{Begin, End}`; `annotate_index.ps1` joins a dump's `.index.tsv` to that table by
`RVA = address − 0x140000000`; `size_table2.ps1` adds the next-enumerated-entry distance so the two
sources can be compared (§10.1(b)); `head_funcs.ps1` prints the first 23 lines of a function; `sig.ps1`
prints only the lines that carry a call, a vtable slot, an import RVA or a data reference (this is
what the role column is read from); `pathmap.ps1` finds the enclosing function of every occurrence of
a path-string address, which produced §10.10's CONFIRMED pairs.

Nothing here touched `src\`, `tools\`, the game, or a running process. The `.pdata` scan reads the
installed binary with `FileShare.ReadWrite` (430 MB in about 3 s).

### What a reader should take from the function index

1. The dumps are usable, but **the size column is not**; use `.pdata` (§10.1(a)).
2. **43 functions have names, 710 do not.** The class names in the analysis are descriptive, and
   that is a fact about the binary, not a shortcut.
3. **The engine's own file names are recoverable** and 9 of them are proven against 12 dumped
   functions (§10.10) — that is the fastest way to place a new address.
4. The three biggest remaining holes are the **LOD block** (`141de1000..141de6000` + `0x141e50380`),
   the **TMMU block** (`141de6000..141ec0000`) and **117 in general** (§11).

---

## Provenance

| source file | what it contributes to this document |
|---|---|
| `docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` | §1 measured costs and the landed kernel win; §2 the whole job/task system (pool, thread counts, priorities, creation, registration, submission, stealing, wait, slot names); §3 frame order, pass list, pacing, dispatcher size, batching key, draw measurement; §4 streaming throttles, the 80 MiB budget and its unit, LOD-aware eviction, the page-level rule, the demand request, the TMMU; §5 culling heap/budget, GPU cullers, frustum and the absence of hi-Z; §6 LOD quadtree, the distance ladder, the shipped cross-check, **all of §4.4 (a)–(e)**; §7 GPU timing and the no-adaptive-quality result; §8 W1–W6; §9 the not-established table; §10 the devblog check; §11 the baseline and steps 1–4; §12 the reproduce commands. |
| `docs/audit/ENGINE-PERFORMANCE-WHERE.md` | §9 the confirmed address map and the two rules; §14.1 the 117 status; §14.2 the name-overlay trap and "do not treat 1800's rule as the default"; §14.3 the 117 pool by import, mode A/B counts, edge-case table, nine-row slot ledger, T_A/T_B sums, capacity-vs-worker-groups analysis, mode-A/singleton resolution; §14.4 the Jolt scheduler, the four measurements, the six dimensions, the CRT path; §14.5 the 117 anchors and the two budgets; §14.9 search terms and procedure. |
| `docs/audit/ENGINE-PERFORMANCE-DECOMPILED.md` | §3.5 the failed dispatcher; §4.2 the residency test in C; §10 the whole eight-dump function index with `.pdata` sizes, the three dump caveats, the engine source tree and the CONFIRMED file↔function pairs; §11 G1–G11, the stub status and the later additions; §14.6 the four 117 dossiers; §14.7 the 117 source tree; §14.8 the cross-game table; Appendix B the scripts. |
| `docs/audit/CORRECTIONS-2026-11-13.md` §12 (**cross-reference, not a merge source**) | `K = 0.346561` and the closed `K` formula, carried into §6.1/§6.4(c)/§7 with **C7** because the value is absent from the three sources. |

---

## 16. Memory — the texture memory manager (TMMU) and the DXGI budget

`Source: anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md (2026-11-09/10, Anno 1800), all sections.`
That source used **CONFIRMED** (instruction + data) and **LEAD** (string or layout only); the labels are kept.
§4.6 above is the short version and points here.

### 16.0 Section map of the second merge (old § → new §)

| source | old § | new § |
|---|---|---|
| `ANNO1800-ENGINE-MEMORY-PERFORMANCE.md` | 1 TMMU on in the shipped config | 16.1 |
| | 1b TMMU algorithm | 16.2 |
| | 1c applied to the viewer | 16.3 |
| | 2 video memory budget from DXGI | 16.4 |
| | 3 already established elsewhere | 16.5 (pointers only; facts live in §4/§6 and the cited docs) |
| | 4 what it means for the viewer's memory (+ material arrays tried, one texture per material, all-island gate) | 16.6 |
| `ENGINE-PRIORITY.md` | 0 retractions | 17.0 |
| | 0.1 where GPU work is submitted, `EndFrame` call order | 17.1 |
| | 1 frame order, `CRenderEngine::Create` | 17.2 |
| | 2 registration append-only | 17.3 |
| | 3 5-context split | 17.4 |
| | 4 execution | 17.5 |
| | 5 per-pass semantics | 17.6 |
| | 6 pass ids | 17.7 |
| | 7 streaming priority | 17.8 |
| | 8 open | §O (rows O1–O7) |
| `audit/PERF-GAMEPLAY-2026-11-14.md` | header, labels, §0 artifacts (1800 rows) | 18.0 |
| | 1 117 statistics CSV writer | 18.5 (Anno 117 summary) + §N |
| | 2 117 session terrain | 18.5 + §N |
| | 3.1 G5 settings/island-header readers | 18.1 |
| | 3.2 G10 `SelectTerrainLodByDistance` 4th arg | 18.2 |
| | 4.1 1800 tick | 18.3 |
| | 4.2 117 tick | 18.5 + §N |
| | 4.3 ten questions | 18.4 (1800 column; 117 column → 18.5) |
| | 5 117 `BeginFrame` | 18.5 + §N |
| | 6 117 rows and anchors | 18.5 + §N |
| | 7 open (rows 5, 6 = 1800) | §O (O8, O9); 117 rows → 18.5 |
| | 8 corrections (2–4 = 1800) | §C (C8–C10); 1, 5 = 117 → 18.5 |
| | 9 reproduce (1800 commands) | 18.6 |

### 16.1 The TMMU exists and is on in the shipped config

| fact | evidence | status |
|---|---|---|
| A texture memory manager exists and can be switched off by `engine.ini` `DisableTMMU` | settings serializer `0x140a6f7a0`: `FUN_1400c4110(param_2, "DisableTMMU" 0x1450ff6d0, param_1 + 0x35)` (bool at settings+0x35) | CONFIRMED |
| It is **on** for this user | `Documents\Anno 1800\config\engine.ini`: `"DisableTMMU": false` | CONFIRMED (data) |
| It reports Used Memory, Used Memory (current list only), **Deferred Upgrade Requests**, files loading | report `FUN_141eb52b0` (`0x141eb53e0` "TMMU INFOS"), labels `0x14520c8b0`/`c8e0`/`c938`/`c980`, fields stats+0x36518 (u64 bytes), +0x36538 (u32 bytes), +0x36520 (count), `[0x1462da2d8]+0xa0` | CONFIRMED (report) |
| Textures carry a **Downgraded** state and a mip count | texture table writer `FUN_141ebfbf0` (`0x141ec02d4` "Downgraded", beside "MipMap Levels", "Depth", "BitDepth") | LEAD: the column exists; the downgrade rule is not read yet |
| The stats block is cleared each frame | `FUN_141dc48e0`: `[+0x36518] = 0` (`0x141dc494d`), `[+0x36520] = 0`, `[+0x36538] = 0` | CONFIRMED |

Reading: textures start below full resolution ("downgraded") and are upgraded on request; when memory is short the
upgrade is **deferred**, not forced. **Producer scan 2026-11-28:** the only instructions using displacement
`0x36520` are the reset (`0x141dc494d`), the report copy (`0x141eb0eae/eb4`) and the report read
(`0x141eb5510`); **no increment/add exists**. The "Deferred Upgrade Requests" counter is therefore always **0**:
the engine still defers the request, but it does not count it. O11's first half is closed negative; only the
`device+0x268` DXGI-budget reader remains.

### 16.2 The TMMU algorithm (decompiled 2026-11-09; names in `names.json`)

Owner: `CTextureManager` (ctor `TextureManagerBaseCtor` `0x141ebaf00`, vtable `0x1452068e0`, singleton
`[0x1462bc750]`); the TMMU state is the sub-object at manager+0x50, enabled by bit 1 of `[0x1462d7748]+0xd0`.

**Budget** — `TMMU_ComputeBudget 0x141dec590` (instructions read), CONFIRMED:
```
mem  = DXGI_ADAPTER_DESC.DedicatedVideoMemory     ; device+0xc0 holds the desc, slot 0xe8 of CDevice3D12 (0x141d45d70)
                                                   ; copies +0x1d0 (= desc+0x110) to out+0x18
hi   = max( (u32)(mem * 0.3),                      ; 0x141dec61a mulsd [0x14550d950] = 0.3 (f64 decoded)
            (3 - textureLevel) * 512 MiB + 256 MiB ) ; 0x141dec63c sub 3-[settings+0x180], 0x141dec642 shl 0x1d, +0x10000000
lo   = hi * 2 / 3                                  ; 0x141dec65b add rcx,rcx; mul 0xaaaaaaaaaaaaaaab; shr 1
[+0xf8] = hi ; [+0xf0] = lo
```
Texture level 0 (the best) gives a 1,792 MiB floor; a 24 GB card would give hi ≈ 7.2 GB, lo ≈ 4.8 GB **before**
the 32-bit cut — the measured value after the `(u32)` truncation is 2,686 MiB (§16.3; correction **C11**).

**Load policy** — `TextureManager_ResolvePath 0x141ec1750`: start at `settings+0x180` and step toward finer levels
until the texture ships that `_N.dds` (one byte per level at texture+0x38..+0x3c). `TextureManager_ResolveDowngradedPath
0x141ec1830` (the TMMU path, when the texture is streamable: flags +0xbc bit 0 set, bit 1 clear, level ≤ 1): resolve
the full level as the upgrade target and load a lower level first, from level 2 down, marking the texture
**downgraded**. `TextureManager_OnTextureQualityChanged 0x141ebc2b0` re-resolves every texture when the quality setting
changes.

**Per frame** — `TMMU_Update 0x141dec6f0`:
1. drain the thread-safe request queue, handing each texture to `TMMU_RequestUpgrade`;
2. if used (+0xe0) > lo (+0xf0): over four priority lists, downgrade (`0x141ebd840`) textures not used for more than
   +0x108 frames (last use +0xc0, frame number `[0x1462d7748]+1000` stored in +0x10c), and remember the least recently
   used candidate; if used > hi (+0xf8): sort candidates and downgrade until used ≤ hi;
3. upgrades, priority list 3 down to 0, while ≤ 4 are in flight and used + pending (+0x100) < hi; if blocked,
   downgrade the least recently used candidate to make room.

**Upgrade request** — `TMMU_RequestUpgrade 0x141dece80`: accepted only with fewer than 5 in flight and
used + pending + full-level size (`0x141dba420(tex, 2 - level)`) ≤ hi; then pending += size, texture +0xcc |= 4
(upgrading), and a file load is queued on the resource handler `[0x1462da2d8]` (`0x141f78490`). Otherwise the request
is deferred — the "Deferred Upgrade Requests" count in the report.

**The three remaining pieces (decompiled 2026-11-09), CONFIRMED:**

| piece | answer | evidence |
|---|---|---|
| idle threshold TMMU+0x108 | **150 frames**, a constant | `TextureManagerBaseCtor`: `0x141ebb0d6 mov qword ptr [rsi+0x108], 0x96`, with `rsi` = the TMMU (the same run zeroes +0xe0 used, +0xf0/+0xf8 marks, +0x100 pending at `0x141ebb0e1..0x141ebb0fd`); no other writer in the TMMU/manager code (`0x141dedcab` is a stack slot) |
| streamable flag texture+0xbc | bit 0 **on for every texture** by default, bits 1–3 cleared | texture ctor `0x141db8f8a..0x141db8f95`: `movzx eax,[rbx+0xbc]; and al,0xf1; or al,1; mov [rbx+0xbc],al`. **Bit 1 is never set**: no writer to `[reg+0xbc]` with bit 1 was found in the image (the only `MOV byte [reg+0xbc],2` hit, `0x140d8ddc3`, is an unrelated gameplay object). Bit 1 stays 0, so every texture is streamable; the "keep full" exemption is dead (INFERRED from the image-wide pattern scan) |
| list index | texture +0x94 low byte, **0 for every texture** (ctor `0x141db8ee4 xor ecx,ecx` … `0x141db8f29 mov [rbx+0x94],cl`); tracked while +0xb4 < 4, also 0 from the ctor (`0x141db8f70`) | register step `0x141dbaa80..0x141dbab20`: guard bit 0 (and bit 1 when one mip and not downgraded), `cmp byte [rbx+0xb4],4`, used += current size (`0x141dba310`), peak +0xe8 = max, list = TMMU + ((+0x94) + 2)·16 for full-level, ((+0x94) + 6)·16 for downgraded textures, insert `0x141ceeaa0` |

So: the four "full" lists are TMMU+0x20..+0x50 (downgrade candidates), the four "downgraded" lists +0x60..+0x90
(upgrade candidates, walked 3 → 0). With every texture at priority 0, the effective order is: downgrade the least
recently used first (`TMMU_Update` keeps the minimum of +0xc0), and upgrade in the list's own order.

Steady state for a view where every texture is drawn every frame (nothing idle for 150 frames): every streamable
texture is upgraded to its full level while used + pending + its size ≤ hi; the rest stay downgraded (INFERRED from
the three rules above).

**O10 resolved 2026-11-28 (2 of 3).**

- **The "sort key" is the texture pointer.** `0x141ceeaa0` is an intrusive `std::set`/red-black-tree insert
  keyed by the value at `param_3`; `FUN_141dbaa60` calls it at `0x141dbab20` with `param_3 = &texture`
  (`lStackX_8 = param_1`, `FUN_141ceeaa0(..., &lStackX_8)`), so the set's order is **pointer/address order**,
  not LRU or priority. LRU order is `+0xc0` (last use) / `+0x108` (150-frame idle) in `TMMU_Update`; the
  upgrade lists are walked in pointer order because of this set.
- **`0x141ebd840` is the downgrade *request*, not the level change.** It tests the streamable/upgrade flags
  (`+0xbc` bit 2, `+0xcc` bits 0/1, `+0xb8 & 0x3ff == 1`, `+0x3a`), sets `texture+0xcc |= 8`, and appends
  `{texture, value}` to the vector at manager `+0x438`; a worker performs the level change.
- **The size function `0x141dba420` is decoded.** It builds the mip-chain byte size from the packed
  dimensions (`+0xac` low/high16 = width/height, `+0xb0` high16 = slices, low16 = a second dimension),
  the format's bytes-per-block table `0x1451ebe70[format]`, a `pow(4, levels)`-scaled first-level size and
  the sum of its `/4^i` levels (`i = 1..levels`), multiplied by the slice count. The caller passes
  `2 - level`; the exact exponent direction is INFERRED from the call, the structure is CONFIRMED.
- **O10 closed:** no writer sets flag bit 1 anywhere in the image; the only `MOV byte [reg+0xbc],2` hit
  (`0x140d8ddc3`) belongs to an unrelated gameplay object. Bit 1 stays 0, so every texture is streamable
  and the "keep full" exemption is dead (INFERRED from the image-wide scan; the texture/manager/TMMU
  code has no writer).

### 16.3 Applied to the viewer (2026-11-09)

`Rendering/TextureMemoryBudget.cs` (the budget and accept rule as decompiled, including the 32-bit truncation of
0.3 × DedicatedVideoMemory) and `Rendering/Dx12Viewer.PropTextureBudget.cs` (prop textures uploaded as the shipped BC
blocks with the file's own mips; full level while used + size ≤ hi, else the coarsest shipped level from 2 down).
`engine.ini` `RenderEngine.DisableTMMU` is read (`EngineIni.DisableTmmu`).

Measured (RTX, DedicatedVideoMemory 22,608 MiB → 0.3 × = 6,782 MiB → **2,686 MiB** after the engine's 32-bit cut;
lo 1,791 MiB): colony03_3rdparty09_01 96 prop textures all full, 363 MiB; moderate_3rdparty06_01 197 all full,
509 MiB. Prop stage +3.8 GB → **+1.3 GB**, peak commit 13.4 → **10.0 GB** (Arctic); debug layer clean. Frames change
by 0.6 % / 3.2 % of pixels: the files' own mips are sharper than the viewer's box-filtered chain.
Labelled (`RO-TMMU-ORDER`): the list order is **pointer order** (the set key is the texture pointer:
`0x141ceeaa0` insert at `0x141dbab20`), and the size function `0x141dba420` is decoded (mip chain from packed
dimensions, `0x1451ebe70` bytes-per-block, `pow(4, levels)` scaling, slice count). Only the flag-bit-1 setter
remains open.

### 16.4 The video memory budget comes from DXGI

The device object (`[0x1462bc600]`) keeps two `DXGI_QUERY_VIDEO_MEMORY_INFO` blocks: local (dedicated) at +0x268
Budget, +0x270 CurrentUsage, +0x278 AvailableForReservation, +0x280 CurrentReservation; non-local (shared) at
+0x288..+0x2a0. Evidence: `CDevice3D12_BuildInfoString` (`0x141d454df` `mov r8,[rsi+0x268]` …) prints all eight; the
memory report `FUN_141eb4790` prints Video/Shared Memory Budget and Used from +0x268/+0x270 and +0x288/+0x290.
**Query CONFIRMED 2026-11-28:** `FUN_141d46580` (adapter object at `device+0xb8`) and `FUN_141d453d0` call the
adapter's vtable `+0x70` = **`IDXGIAdapter3::QueryVideoMemoryInfo`** with `(NodeIndex=0, SegmentGroup=0/1,
pInfo=&device+0x268/+0x288)`; call sites `0x141d4544b` and `0x141d46598`. Consumers found are the
`CDevice3D12_BuildInfoString` at `0x141d454df` and the memory report `FUN_141eb4790`; **no TMMU/downgrade reader**
of `+0x268` was found, and TMMU's own budget is the adapter-desc `DedicatedVideoMemory × 0.3` path (§16.2), not
this block. The DXGI budget is therefore **queried and reported, not used to decide downgrades** (INFERRED from
the absence of a reader; the report is CONFIRMED).

### 16.5 Related budgets established elsewhere (pointers, not re-derived)

- **Terrain bake cache**: a byte budget (settings+0x164, 200 MiB live) × the tier's `TerrainCacheSizeFactor` over the
  BC1/BC4 slice set → 763 slices, LRU eviction, ≤ settings+0x170 bakes per frame (5 live), bypassed on screenshot
  frames — `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md` (was `ENGINE-TERRAIN-BAKE-ARRAYS.md`, `TERRAIN-BAKE-PORT.md`).
- **Terrain node LOD**: quadtree split by projected error against a pixel scale (`CreateTerrainQuadNode 0x141de21d0`) — §6.1.
- **Node normal pages**: residency budget 0x5000000 (80 MiB), filled nearest the camera — §4.2.
- **Texture quality**: files open as `<stem>_<level>.dds`, start level = 2 − tier (`0x141c359bc`) — `ANNO1800-05-TEXTURES-DDS-PNG.md`.
- **Props**: shipped LOD meshes per distance (`LODDistances`, `0x141e50380`), fade by category — §6.2/§6.4.
- **All GPU textures stay block-compressed** (BC1/BC4 arrays, `RF_*` ids 0x21–0x2c; `ANNO1800-RENDER-FORMAT-IDS.md`,
  now `ANNO1800-16-RENDERER-CORE.md`).
- Other `engine.ini` switches in the same record: `EnableAnimationPruning` (+0x36, false here), `PreloadConfigs`
  (+0x30), `EnablePropLoading` (+0x33), `EnableShaderCache` (+0x31) — `ANNO1800-17-GRAPHICS-SETTINGS.md`.

### 16.6 What it meant for the viewer's memory (2026-11-09)

The viewer decoded every shipped BC texture to RGBA8 (4–8× the engine's size) and kept CPU copies; the engine keeps
the shipped blocks and their mips and starts textures downgraded. Measured on colony03_3rdparty09_01: 3.8 GB before
GPU init, +4.6 GB terrain/material stage, +3.8 GB props. Next viewer steps then, in order of size: upload shipped BC
blocks as-is (reader `Assets/RawDds.cs` written, not yet wired at the time), drop CPU copies after upload, and size
every pool by the engine's byte budget (done for the hand bake pool: 2,003 → 325 MiB).

**Terrain material arrays as shipped blocks — tried 2026-11-09, does not apply on real data.**
`Rendering/Dx12Viewer.MaterialArraysBc.cs` built a BC `Texture2DArray` only when every slice of a map shares one
format and size. On both islands tested it never did: colony03_3rdparty09_01 diffuse BC7 1024² (slice 0) vs 512²
(slice 3), spec 512² vs 1024²; moderate_3rdparty06_01 diffuse BC7 2048² vs 1024². One array cannot hold mixed edges
without resampling, and BC blocks cannot be upsampled, so every map fell back to the RGBA8 path (logged per map:
`albedo   material arrays as shipped blocks: ... RGBA8 (<reason>)`). Memory unchanged (tint stage +4.5 GB). Frames
unchanged within run-to-run noise (the same build differs 0.75 % between two runs on moderate_3rdparty06_01).
The engine keeps **one texture per material** (`RD3D-TERRAIN-BAKE.md` 7.3, now `ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md`),
not an array.

**Applied 2026-11-09: one texture per material map.** `Shaders/Terrain.hlsl` reads `Texture2D materialMaps[128]`
(space1, index map·32 + id, `NonUniformResourceIndex`); the root table gains that range at heap slots 34..161
(`MaterialMapSlot`), and t25 is no longer declared. `CreateMaterialTextures` uploads each shipped file as its own BC
texture with the file's own mips (`UploadRawDdsTexture`); a non-BC file falls back to RGBA8 for that map only. The
`Texture2DArray` path, its common-edge resample and `Dx12Viewer.MaterialArraysBc.cs` were removed.

| island | maps | GPU size | tint stage (private) | peak commit | frame vs before | debug layer |
|---|---|---|---|---|---|---|
| colony03_3rdparty09_01 | 109, all BC (BC1/BC4/BC7, 512–2048) | 168.8 MiB | +4.5 GB → **+1.2 GB** | 11.5 → **6.5 GB** | 0.43 % (deterministic island: 0.000 % run to run) | clean |
| moderate_3rdparty06_01 | 112, all BC | 109.8 MiB | +4.9 GB → **+0.8 GB** | 10.9 → **5.3 GB** | 0.87 % (run-to-run noise 0.75–1.27 %) | clean |

The remaining frame change is expected: each material is sampled at its shipped size with the file's mips, instead
of upsampled to the largest edge with a box-filtered chain.

**All-island gate (2026-11-09 22:12 → 2026-11-10):** **301/301 PASS** — props load plus one 1280×720 frame with the
D3D12 debug layer per island, every world size (64: 28, 128: 105, 192: 41, 256: 13, 320: 82, 384: 29, 768: 3).
Report: `<scratchpad>\all-permat\islands.csv` (a session scratchpad; not kept). Unresolved references: 300 islands 0,
`ggj_l_01` 1 — a shipped `.cfg` (`data/eoy21/.../mining_01_coal_heap_big.cfg <cModelDiffTex>`) names a
`test_data/graphics/dummy/...` texture that does not ship (dev/test placeholder in the game data, not this change).
Omission codes, newest run per island vs the earlier 301/301 gate of the same day: the material-map change adds
**no** code. `RO-TMMU-ORDER` is new on 300 islands (the prop TMMU work, §16.3). The other differences are on 5
islands whose newest run in the earlier window was a different kind of run (shipped-bake diag runs:
`RO-SHIPPED-BAKE-*` on 3; a partial run on `colony02_3rdparty10_01`; `NF-LOADING-ART` vs `CLAMP-exposure` on
`scenario03_d_07`) — INFERRED from the run mix, not a renderer change. Against the older checked-in baseline
`docs/evidence/1800/audit/OMISSION-BASELINE-2026-11-07-b.json` the compare fails (1,723 new codes), because that baseline
predates the shipped-terrain and TMMU work; it needs rebuilding from this run. The RAM throttle paused the run 6 times
(549 s); peak commit 16.8 GB.

### 16.7 Transient upload pages — `CDynamicResourcePool12` (deep scan 2026-11-28)

A performance subsystem the earlier sections did not cover. The allocator is `FUN_141d60500`
(`CDynamicResourcePool12::Allocate`), with the page builder `FUN_141d60850` and the failure log at
`0x141d60633` (`rd3d::CDynamicResourcePool12::Allocate`, `GPUInfo`-style log context).

- `param_1` is a `uint*`: `+0x00` page capacity, `+0x04` page start, `+0x08` used cursor,
  `+0x38` format, `+0x58` page buffer.
- Allocation:
  - `size` is aligned with `alignment` to `uVar12`;
  - the write cursor is `uVar9 = (start + used) % capacity`;
  - padding to the next aligned offset is `iVar8 = align_up(uVar9) - uVar9`;
  - if `padding + size` fits before the page end, or after wrap before `start`, `used` is bumped
    and the page builder returns the descriptor; otherwise it logs and fails, **no growth**.
- Page descriptor (`FUN_141d60850`, 0x30-byte unit): popped from the free-page vector at `+0x70`,
  pushed to the used vector `+0x88`; writes `[4] = size`, `[5] = alignment`, `[8] = suballocation
  offset`, `[10] = page index`, then `FUN_141d61960(pool, page, size)`.
- Consumers are command-context uploads (`0x141d3b9aa`, `0x141d3c44a`, `0x141d3ceef`,
  `0x141d3d9de`, `0x141d3df4a`, `0x141d3f61a`, `0x141d5d8fa`, `0x141d5d993`, `0x141d5eff8`).
- **Viewer status:** no equivalent page pool; the viewer allocates per upload, so it has no
  wrap/alignment/fail policy to compare. Recorded as `PARTIAL` (allocator HAVE, consumer names not
  decoded).

### 16.8 GPU adapter choice — `CGPUInfo::DetermineFastestAdapter` (deep scan 2026-11-28)

The engine does not take the first adapter: it **enumerates and micro-benchmarks** them.

- Enumeration: `FUN_141d08d20` creates the DXGI factory and, when available, uses
  `EnumAdapterByGpuPreference` (`vtable+0xe8`, preference `2`) instead of `EnumAdapters`
  (`vtable+0x60`); it calls `GetDesc` (`vtable+0x50`), skips software adapters (`Desc.Flags & 2`),
  and filters to adapters that can create a D3D12 device with feature level **11_0**
  (`0x141d07d93 CMP dword [RBP+0x458],0xb000`, `JL` skip).
- Benchmark: `FUN_141d07b10` (`CGPUInfo::DetermineFastestAdapter`; name/path strings
  `0x1451f5ec8`/`0x1451f5ef0`):
  - for each adapter, four iterations (`0x141d0812c CMP R14D,4`);
  - `t0 = FUN_141fc9370` at `0x141d08086`;
  - timed operation `0x141d080dd CALL 144b919f0`;
  - `t1 = FUN_141fc9370` at `0x141d080e6`;
  - `RDI += t1 - t0` at `0x141d08123`/`0x141d08126`.
- **Selection is the minimum total `RDI`**:
  - `0x141d081b6 CMP RDI,[RBP]`;
  - `0x141d081bf MOV [RBP+0x448],EAX` stores the winning adapter index;
  - `0x141d081c5 MOV [RBP],RDI` stores the new best.
- A per-adapter score `(int)(RDI * 0.5 / 1000)` is also written to an array at `0x141d081a6`;
  the constants are shipped (`0.25` at `0x14550d614`, `1000.0` at `0x14550df10`). It is **not** the
  selection key.
- **Viewer status:** `EngineAdapter.cs` uses the first adapter Windows lists. That is identical on a
  single-GPU machine, but on a machine with integrated graphics it can pick the slower adapter.
  Copying the engine means running the same four timed operations per eligible adapter and choosing
  the minimum — not a memory-size score.

---

## 17. How the engine prioritises — passes, submission, streaming

`Source: anno1800/engine/ENGINE-PRIORITY.md (Anno 1800, mtime 2026-11-06; its own labels CONFIRMED / OPEN).`
The pass objects, contexts and device belong to `ANNO1800-16-RENDERER-CORE.md`; this section keeps the
prioritisation facts because they decide frame time. §3.1 above (frame order from the command stream) and this
section describe the same frame from two ends: §3.1 from the drain, §17 from `EndFrame` down.

### 17.0 Retractions (the source's own §0, kept so they are not re-made)

| earlier claim | why it is wrong |
|---|---|
| `EndFrame` → `ExecutePassList` | `EndFrame` `0x141c412f0` never calls it. It calls `FUN_141c41f80` in one branch and a single context flush in the other. `ExecutePassList` has **zero code xrefs**; it is only reachable through engine vtable slot `+0x10` (`0x1451f5648`). |
| "Pass order = registration order" | Registration order only orders the **records inside one pass**. Across passes, execution order is a hard-coded **pass → context assignment** in `FUN_141c37c30`, plus a 4-thread split. |
| the 15-step linear chain (Z → SDSM → shadows → … → post) | There is no such chain. There are **5 contexts**, 4 of which run on worker jobs and one on the main thread. |
| `0x141c56340` = `FlushCommandLists` | **Refuted.** The binary contains no `FlushCommandLists` string at all. The body makes **zero calls**: it recomputes two float3 world points per node from a `(transform index, local offset)` pair, using `conjugate(q)/|q|²` then `position + rotate(q', scale*offset)`. It writes 6 floats (`+0x08..+0x1c`), not a 4×3 matrix. |
| `0x141c42b00` = `BeginFrameNoPass` / "pass-less path" | It clears two per-pass vectors (`pass+0x90 = pass+0x88`, `pass+0xc8 = pass+0xc0`) and then builds resource-dependency descriptors for the pass ids in `engine+0x360`. |

### 17.1 Where the GPU work is actually submitted — CONFIRMED

`CRenderInterface::EndFrame` `0x141c54c40` contains **no** `ExecuteCommandLists`. The submit path is one level down:

```
FUN_141d56480   per-frame command-manager executor (reached via vtable 0x1451f3590)
  ├ 0x141d56679, 0x141d566b6   cross-queue submits, then queue->Wait (+0x78)
  └ loop over the 4 queue types in table &DAT_1451f4150
        └ FUN_141d56a60(manager, queueIndex, vector<list*>*)
             0x141d56bf6  list->Close()                 [COM slot 9  = +0x48]
             0x141d56cc1  queue->ExecuteCommandLists()  [COM slot 10 = +0x50]
             0x141d56ce7  queue->Signal(fence, value)   [COM slot 14 = +0x70]
```

- The queue is `CCommandQueue12+0x8` (the raw `ID3D12CommandQueue*`), found via `manager+0xb8+index*8`.
- The submitted array is a **thread-local** `std::vector<ID3D12GraphicsCommandList*>` (`DAT_146421ad8`), filled from
  each wrapper's `+0x1a8` only when `wrapper+0x1c0 != 0`. A parallel TLS vector (`DAT_146421af8`) collects the
  matching allocators, and submit requires equal lengths (`0x141d56cb6`).
- So submission is **per queue type, in `DAT_1451f4150` order**, and within a queue it is the TLS append order — not
  a per-pass-context fixed order.

`CRenderInterface::EndFrame` — call order (CONFIRMED):

| # | target | purpose |
|---:|---|---|
| 1 | `FUN_141dca050` | per-frame hook on the render-context object |
| 2 | `FUN_141d0f0f0` | hook when the job list is empty |
| 3 | `FUN_141efd4a0` | renderer pre-pass (skipped while `+0x388` pends) |
| 4,5 | `FUN_141c55b80` ×2 | flag-gated side passes (`+0x1cc` bits 0,1) |
| 6 | `(*DAT_1462bc670+0x8)()` | virtual query returning bool |
| 7 | `FUN_141da57b0` | conditional work gated by #6 |
| 8 | `slot->vtable[0x10](slot, 0)` | per frame-slot virtual, then `+0x4e30++` |
| 9 | `FUN_1400c9fe0` | 2-arg job helper |
| 10 | queued task `vtable[0]` per slot element | **drains deferred tasks** (the only flush-like step) |
| 11 | `FUN_141c56340` | link-endpoint recompute (§17.0) |
| 12 | `FUN_141c412f0` | `CRenderEngine::EndFrame` — draw lists + present |
| 13 | — | clears `+0x1d0` "frame running" |

### 17.2 Frame order and what `Create` builds — CONFIRMED

```
CRenderEngine::Create                0x141c3f7b0   (own log string "rd3d::CRenderEngine::Create", RenderEngine.cpp)
CRenderEngine::EndFrame              0x141c412f0
  ├ (engine+0x300 & 1) == 0  →  ctx->vtable[0x38]()                    one call, nothing else
  └ else                     →  FUN_141c42b00                          reset per-pass RT lists + dependency descriptors
                                FUN_141db83c0 × 2
                                FUN_141c41f80                          the real frame
```

`engine+0x300` bit 0 is **"the render engine finished one-time init and may render"**: set exactly once, by the first
`CRenderEngine::BeginFrame` `0x141c40ce0` at `0x141c40efb`, after all 40 managers (`vtable+0x28`) and all 26
renderers (`vtable+0x20`) report ready.

| count | field | created by | stored at |
|---:|---|---|---|
| 40 | managers | engine vtable `+0x38` | `engine+0xf0` |
| 26 | renderers | engine vtable `+0x30` | `engine+0x230` |
| 6 | pass contexts | engine vtable `+0x40` → `FUN_141d1d480` | `engine+0x330` (vector) |
| 19 | pass-object slots | — | `engine+0x348` (vector) |
| — | pass record lists | — | `engine+0x318` (vector of vectors) |

Then, in this order: `FUN_141c37c30` (build pass objects and distribute them), `FUN_141c389b0` (`RegisterPasses`),
managers `vtable+0x78`, managers `vtable+0x18` gate, `FUN_141c398e0` (register pass I/O), renderers `vtable+0x10` gate.

### 17.3 Registration is append-only — CONFIRMED

`CRenderEngine::RegisterPass` `0x141c3d9f0`:

```c
if (passId >= passListCount) return;              // count = (engine+0x320 - engine+0x318) >> 3
list = &engine->passList[passId];                 // vector<vector<record>> at engine+0x318
list->push_back({ rendererIdx, callback, arg, name });   // 0x20-byte record, appended
```

No sort, no priority field, no insertion position. Record: `u8 rendererIdx` `+0x00`, `void* callback` `+0x08`,
`void* arg` `+0x10`, `char* name` `+0x18` (0x20 stride). `RegisterPass` has **73 xrefs**: 70 calls, all inside
`RegisterPasses` `0x141c389b0`, plus 3 data references (exception/unwind tables) — registration happens exactly once,
from one function, in source order, and orders renderer callbacks *within* a pass only.

### 17.4 The real pass order: a hard-coded 5-context split — CONFIRMED

`FUN_141c37c30` creates the pass objects (`0xf8` bytes each, one vtable per pass type: `0x1451fb550`, `0x1451fb5f0`,
`0x1451fbc28`, …) and pushes them into specific pass contexts with literal code
(`lVar2 = **(longlong **)(engine + 0x330); lVar2->vec.push_back(passArray[10]);`). `engine+0x330` is a vector of
context pointers, so `*(engine+0x330)` is `ctx[0]` and element offsets `+0x10/+0x18/+0x20/+0x28` are `ctx[2..5]`.
(§10.3 describes the same function from the dump as "installs renderer objects for kinds 0xe, 0xb, 0xd into
`[engine+0x348]`" — both readings stand, see **C12**.)

| context | runs on | passes, in vector order |
|---|---|---|
| `ctx[0]` | main thread | 10 (SSR), 8 (Reflections), 9 (Wave Particles), 1 (Post) |
| `ctx[1]` | — | **unused** (no push, no job) |
| `ctx[2]` | worker job | 2 (Opaque) |
| `ctx[3]` | worker job | 14 (Vegetation), 18 (Compute), 16 (Ocean), 3 (Transparent) |
| `ctx[4]` | worker job | 13 (SDSM analysis), 11 (Z Pre-Pass) |
| `ctx[5]` | worker job | 4, 5, 6, 7 (shadow cascades) |

15 passes in contexts. Pass **0** is pushed nowhere; it is executed directly (§17.5). Pass context object: `0x48`
bytes, vtable `0x1451f40b0`, `vector<pass*>` at `+0x10`/`+0x18`/`+0x20` — the constructor `FUN_141d1d480` zeroes
exactly those three fields.

### 17.5 Execution — CONFIRMED

`FUN_141c41f80`:

```c
if (engine->jobIds[0] != -1 && !(engine->flags_e4 & 0x40)) {
    for (i = 0; i < 4; i++)                                   // ctx[2..5]
        JobManager::Run(engine->jobIds[i], engine, ctx[2+i], 0);
    engine->vtable[0x10](engine, ctx[0]);                     // ExecutePassList on main thread
    for (i = 0; i < 4; i++) JobManager::Wait(engine->jobIds[i]);
}
for (passId : engine->serialPassIds /* +0x360 .. +0x368 */) {
    pass = passArray[passId];
    if (pass && pass->id != 0) {
        pass->vtable[0x38](pass);                             // prepare
        if (pass->hasWork && (engine->jobIds[0] == -1 || (engine->flags_e4 & 0x40)))
            FUN_141c423d0(engine, pass);                      // execute one pass
    }
}
pass = passArray[0];
bind(pass); pass->vtable[0x28](pass);                         // pass 0 runs last, directly
```

The four job ids are created in `Create` by `FUN_1400c9920(jobMgr, 7, mask)` with `mask` = 1, 2, 4, 8 — the source
reads the `7` as "priority 7, one job per CPU-group bit". Against §2.4 (`FUN_1400c9920(pool, slot, affinity)`) and
the slot-name array (§2.2b, `7 AdditionalRender`) the `7` is the **slot** argument and the mask the affinity — **C13**,
INFERRED (the call-site argument order was not re-read here). They are only created when
`(engine->deviceType - 1) < 2` and `(engine->flags_e4 & 0x40) == 0`.

So the "priority" is not a sort key. It is (1) which context a pass belongs to (§17.4), (2) worker vs main thread,
(3) whether it runs after the join (the `engine+0x360` serial list), (4) pass 0 always last.

`engine+0x360` is a `vector<int>` of every pass id that has a pass object, in creation order:
`0, 14, 11, 13, 9, 10, 18, 4, 5, 6, 7, 8, 2, 16, 3, 1` (16 ids). The `if (N < count)` guards in `FUN_141c37c30` are
bounds checks against a vector `Create` resizes to 19, so every pass object below 19 is created unconditionally.

| mode | condition | what runs |
|---|---|---|
| parallel | `engine[0x6f] != -1 && (engine+0xe4 & 0x40) == 0` | 4 jobs (ctx 2..5) + `ExecutePassList(ctx[0])` on the main thread, then pass 0 |
| serial | `engine[0x6f] == -1 || (engine+0xe4 & 0x40) != 0` | the `+0x360` list in order (skipping id 0), then pass 0 |

The serial loop skips id 0 explicitly (`if ((int)pass->id != 0)`), which is why pass 0 runs separately at the end in
both modes.

### 17.6 Per-pass semantics — CONFIRMED (twice)

`ExecutePassList` `0x141c42170` and the single-pass `FUN_141c423d0` (`0x141c423d0`) contain **the same body**; one is the loop, the
other one iteration.

```c
for (pass in context->vector /* ctx+0x10 .. ctx+0x18, in order */) {
    if (!pass || !pass->hasWork /* +0xd */) continue;
    bind(pass->context /* +0x18 */, pass->id /* u32 at +0x8 */);   // vtable+0x248
    if (!pass->vtable[0x28](pass)) continue;                       // Execute
    for (record in passList[pass->id]) {                           // 0x20-byte records, in order
        renderer = renderers[record->rendererIdx];                 // engine+0x230
        if (renderer && renderer->vtable[0x08]())                  // IsReady
            record->callback(record->arg);
    }
    if (pass->id == 1) { FUN_141db83c0(DAT_1462bc820[0xa0]); FUN_141db83c0(DAT_1462bc820[0xa8]); }
    if (pass->context) pass->context->vtable[0x30](pass->context);  // unbind
}
```

Three gates in sequence: `hasWork` → `pass->Execute` → per-renderer `IsReady`. A renderer that is not ready is
skipped silently; the pass still counts as executed.

| offset | pass-object field |
|---|---|
| `+0x00` | vtable |
| `+0x08` | `u32` pass id |
| `+0x0c` | `u8` owning manager index |
| `+0x0d` | `u8` has-work flag (cleared for every pass at the end of `EndFrame`) |
| `+0x18` | bound render context |
| `+0x18..+0x38` | four sub-object pointers, each with a flag byte at `+0x18` |
| `+0x68`, `+0xa0`, `+0xd8..+0xe0` | per-pass vectors used by `FUN_141c42b00` |
| `+0xf0` | mip-generate effect (`data/shaders/fx/generate_mips.fx`) |

### 17.7 Pass ids — CONFIRMED from `RegisterPasses`

`RegisterPasses` has 70 `RegisterPass` calls; ids are literal except in three loops.

| id | name | records |
|---:|---|---:|
| 1 | Post (`Post Effects`, `Phoenix`, `ImGui`, `Post-GUI Post Effects`, `Copy Depth After Transparent`, `Copy SSR Source Targets`) | 6 |
| 2 | Opaque (`Models`, `Props`, `Cloth`, `Distance Cluster`, `Physics`, `Sky (after opaque)`, …) | 14 |
| 3 | Transparent (`Render Water Effects`, `Transparent Environment`, `Particles After Transparent`, `BorderLine`, …) | 12 |
| 4–7 | Shadow cascades (`Terrain/CutOut/Cloth/Physics/Ghost/Model/Props Shadow`) | 7 each |
| 8 | Reflections (`Model/Prop/Terrain/Cloth/Particle Reflection`) | 5 |
| 9 | Wave Particles | 1 |
| 10 | SSR (`Model SSR (Z Pre-Pass)`, `Model SSR`, `Inland Water SSR`) | 3 |
| 11 | Z Pre-Pass (`Terrain/Streets/Decals/CutOut/Model/Props`) | 6 |
| 13 | SDSM Screen-Space Analysis | 1 |
| 14 | Dynamic vegetation generation | 1 |
| 16 | `"Ocean water rendering"` (renderer index 8; `0x141c38f9f..0x141c38fbb`, id computed as `RSI+0x10`), manager index `0x1b` (27); active only when the water queue `DAT_1462bc748+0x4658/+0x4660` is non-empty | 1 |
| 18 | Compute (`Water FFT simulation`, `Physical waves simulation`, +1 unnamed) | 3 |
| 12, 15, 17 | **no records, no pass object — dead enum values** | 0 |

Pass **0** is the base pass instance: id 0, manager index 0, no records (`RegisterPasses` never uses id 0 and the record
loop skips it at `0x141c420b6`). Its `Execute` (`0x141dab7f0` → `0x141dacfc0`) submits its own command list at `+0x68`,
notifies the engine object at `+0x60`, and returns 1. It runs **last** and renders nothing itself. The vegetation
pass's callback is a 3-byte `ret` (`0x14004ee00`), which is why pass 14 exists but does nothing
(`ANNO1800-11-VEGETATION.md`).

### 17.8 Streaming priority — CONFIRMED

`FUN_141dcfb40` is the terrain **`.ctt` page** requester (format string `L"%ls%d/%d%s%d%s"` with `.ctt`), not a
generic texture loader (§4.1 carries the same cadence):

| rule | value | evidence |
|---|---|---|
| re-request throttle | `this+0xd8 <= engineFrame(DAT_1462d7748+1000)` | the guard |
| after a request | `this+0xd8 = frame + 2` | **exactly 2 frames** |
| async job priority | `0x70` | `CONCAT44(1, 0x70)` argument to `FUN_141f78490` |
| requested flag | `this+0x18 = 1` under `LOCK`/`UNLOCK` | atomic, so cross-thread |
| sync path | taken when `this+0x65 == 0` | loads immediately via `FUN_141ebca50` |
| async path | `FUN_141f78490(DAT_1462da2d8, name, this, 0, entry, 0x70, 1, …)` | queue submission |

`FUN_141d5b340` is the **upload admission** step: budget `= *poolDesc` and used `= poolDesc[2]`, from
`device+0x330 → +0x8 → +0x50`; it walks the pending lists **from the tail backwards** (`index = count-1 → 0`); admits an
entry when `used + entry->size <= budget - 0x1400000` (**20 MiB reserve**); an entry that does not fit is left in place
and the loop continues (no head-of-line blocking); admitted entries move to the ready lists at `+0x4d8` (0x20-byte) and
`+0x458` (0x10-byte), then `FUN_1400ca070` kicks the upload job. There is no global sort and no size-based LRU eviction
in either function.

---

## 18. The gameplay tick, and the G5/G10 closure (2026-11-14)

`Source: audit/PERF-GAMEPLAY-2026-11-14.md §0, §3, §4.1, §4.3, §7 rows 5–6, §8 items 2–4, §9 (Anno 1800 parts).`
Read-only; private clone `ghproj_ds1800` (cloned from `ghproj_anim`, source `.rep` mtime 11/6, never saved by a
transient session, so a consistent snapshot). Labels of that source: PROVEN (instruction/literal read at the address),
CORROBORATED (two independent facts agree), INFERRED, UNKNOWN, CONTRADICTED. In this document's vocabulary PROVEN and
CORROBORATED map to CONFIRMED; the original word is kept next to each claim.

### 18.0 Artifacts (1800 dossiers, `%TEMP%\opencode\`)

`ds1800-settings1.txt` (settings reader `0x141c72190`), `ds1800-settings2.txt` (`CTerrainIsland_ReadRd3dHeader`
`0x141c72510`), `ds1800-lodassign.txt` (`AssignTerrainInstanceLodLevels` `0x141da6d90`), `ds1800-lodbydist.txt`
(`SelectTerrainLodByDistance` `0x141e50380`), `ds1800-lodcaller2.txt` (`FUN_141d82d40`, second LOD caller),
`ds1800-lodargs2.txt`, `ds1800-tickslot.txt` (`callargs` at the two LOD calls and the tick submit),
`ds1800-tick-job.txt`, `ds1800-tickdriver.txt`, `ds1800-clock.txt`, `ds1800-msgtick.txt` (tick path); helper
`gx_tick.py` (kept outside the repo). Temp files, not kept in the repository.

### 18.1 G5 — the island-header and settings readers (closes the G5 *reading*; §11 G5 asked for a dump)

**`CTerrainIsland_ReadRd3dHeader` `0x141c72510`** (457 instructions), one caller (`0x141dd6f8d`, inside
`CTerrainIsland::SerializeBinary`), PROVEN:

| shipped element | destination | site |
|---|---|---|
| `GridWidth`, `GridHeight` | `+0x00`, `+0x04` | `0x141c72540`, `0x141c72556` |
| `NodeSize` | `+0x08` | `0x141c7256c` |
| `UnitScale` | `+0x0c` | `0x141c7258f` |
| `GritMapWidth/Height` | `+0x24`, `+0x28` | `0x141c72b1b`, `0x141c72b31` |
| `PageSize` | `+0x2c` | `0x141c72b47` |
| `TintPageSize` | `+0x30` | `0x141c72b8c` |
| **`MinMeshLevel`** | **`+0x34`** | **`0x141c72b5d`** |
| **`MaxMeshLevel`** | **`+0x38`** | **`0x141c72b76`** |
| `NodesPerMeshCluster` | `+0x3c` | `0x141c72ba2` |
| `HeightPageBorderTexels`, `Flags`, material/tint map dims | other fields | same block |

The quadtree reads `island+0xd8` / `+0xdc` (`0x141de224d` / `0x141de2253` in `CreateTerrainQuadNode`, §6.1). The copy
from header `+0x34/+0x38` to island `+0xd8/+0xdc` is **INFERRED**: `stores 0x141dd6890` (`CTerrainIsland::SerializeBinary`)
writes `+0xf8`, `+0x1f8..+0x268`, `+0x78/+0x90`, none of them `+0xd8/+0xdc` — the copy is in the island setup path, not
the serializer (negative result, §O O8). Field-level detail of the header: `ANNO1800-07-ISLAND-DOCUMENTS.md`.

**The settings reader `0x141c72190`** (180 instructions) reads nine keys in this order, PROVEN:

| key | dest (float index) | byte offset |
|---|---|---|
| `ViewDistance` | `param_1[0]` | `+0x00` |
| `ObjectViewDistance` | `param_1[2]` | `+0x08` |
| `ClusterStartDistance` | `param_1[4]` | `+0x10` |
| `ClusterViewDistance` | `param_1[6]` | `+0x18` |
| `TerrainCacheSizeFactor` | `param_1[8]` | `+0x20` |
| `DClusterCacheSizeFactor` | `param_1[9]` | `+0x24` |
| **`MinimumObjectSizeInPixels`** | **`param_1[10]`** | **`+0x28`** |
| **`PropFadeDistanceMultiplier`** | **`param_1[11]`** | **`+0x2c`** |
| `LODDistances` → `LOD0..LOD4` | `param_1[0xc..0x10]` | `+0x30..+0x40` |

then squares the distance fields into `+0x04/+0x0c/+0x14/+0x1c` and the five LOD values into `+0x44..+0x54` (PROVEN:
`param_1[0x11] = param_1[0xc]²` … `[0x15] = [0x10]²`). With the sub-struct base at `settings+0x90` these become:
`settings+0x9c = ObjectViewDistance²`, `settings+0xb8 = MinimumObjectSizeInPixels`,
`settings+0xbc = PropFadeDistanceMultiplier`, `settings+0xd4..+0xe4 = LOD0²..LOD4²`. The base is **CORROBORATED** by
three independent consumers (`0x9c` and `0xbc` in `AssignTerrainInstanceLodLevels`, the five-entry ladder in
`SelectTerrainLodByDistance`), not PROVEN from a call-site expression: `callargs` at `0x141c35416` shows the pointer
from an expression the decompiler could not simplify (§O O9). This matches §6.4(a)/(d).

### 18.2 G10 (PERF-GAMEPLAY's numbering) — `SelectTerrainLodByDistance`'s fourth argument and `settings+0xb8`

Note: PERF-GAMEPLAY calls this "G10"; §11's G10 is the `CMessageQueue` submit slot `0x141c366e0` — a different gap
(**C14**). It closes §12's row "`SelectTerrainLodByDistance`'s fourth argument and `settings+0xb8`".

`SelectTerrainLodByDistance` `0x141e50380` (78 instructions) reads: `settings+0x84` — level override (`< 0` =
compute); `settings+0xd4..` — five **squared** distances, `if (param_3 < ladder[i]) level = i`; `settings+0x80` —
minimum level (`iVar4 = max(settings+0x80, iVar5)`); `settings+0x9c` — maximum view distance², fade band
`settings+0x9c - 10000.0` (the 10,000 m² band); **`settings+0xb8`** — the final cull
`if (level < 5 && param_2 != 0 && param_4 < *(float*)(settings+0xb8)) level = 5;`.

| site | 3rd arg (distance) | 4th arg | source |
|---|---|---|---|
| `0x141da7036` in `AssignTerrainInstanceLodLevels` | `sqrt(dist²)` scaled | **`0x7f7fffff` (FLT_MAX)** | literal at `0x141da7036` |
| `0x141d82e54` in `FUN_141d82d40` | `instance+0x20` (×240 for type 7, ×`settings+0xbc` otherwise) | **`instance+0x24`**, forced `FLT_MAX` when LOD type == 4 | `uVar12 = *(undefined4*)(param_1+0x24)`, `0x141d82e5c` |

Conclusions:

1. The fourth argument is **not the distance** (that is the third). It is an instance-supplied size/limit
   (`instance+0x24`, initialised to FLT_MAX by `AssignTerrainInstanceLodLevels`: `*(undefined4*)(plVar5+0x24) = 0x7f7fffff`).
2. `settings+0xb8` is `MinimumObjectSizeInPixels` (CORROBORATED by the reader order). "Projected size below the
   minimum → level 5" is **INFERRED**.
3. In both shipped call sites the branch is **dead** — FLT_MAX is never `<` the finite settings value. The earlier
   reading that the caller supplies a meaningful radius is **CONTRADICTED** (**C9**).
4. `AssignTerrainInstanceLodLevels` is **5 chained `RUNTIME_FUNCTION` fragments** (`0x1da6d90..0x1da6db6`,
   `..0x1da6e0f`, `..0x1da71a1`, `..0x1da71b9`, `..0x1da71c3`), not the 0x26-byte function the first `.pdata` entry
   suggests; the call at `0x141da7036` lies in fragment 3 (**C10**).

### 18.3 The Anno 1800 gameplay tick — driver → clock → job → per-system submits (PROVEN)

| stage | address | content |
|---|---|---|
| tick driver | `FUN_1400e4940` `0x1400e4940..0x1400e54e0` (vtable slot `0x145054ad0`) | calls `CGameClock::TryToStep 0x1407241d0`, then `FUN_140724510`, phases `0x1400e54e0` / `0x1400e6340` / `0x1400e71b0`, and **eight** `FUN_1400ca070` submits at `0x1400e5368..0x1400e54b6` |
| clock | `rdgs::CGameClock::TryToStep 0x1407241d0` (191 instr) | elapsed = `(t − [+8])·1000`; compares `[+0xe0] + 100`, `[+0xd0]`, `[+0x78]+100 <= [+0x60]+[+0x48]`; returns 0/1/2/3; pause path `[+0x104]` |
| session tick job | `rdgc::CSessionGameJob::DoSessionGameTick 0x1400e92c0..0x1400e99fe` (474 instr) | session state `+0x20 ∈ {4,5}`; vtable `+8` for the tick count; submits the job list `param_1+0x20..+0x28` to pool `[0x1462bc210]` via `FUN_1400ca070` with slot `*(config+0x5c)` or `*(config+0x60)` selected by `param_1+0x44` (callargs at `0x1400e9731`: `RDX <- [RCX+0x60]`); clears each job's done byte `+8`, polls, runs the profile scope through vtable `0x178`/`0x180`/`0x188` |
| job execute | `FUN_1400e9250` (vtable slot `0x145054918`) | increments tick counter `TLS+0x1588`, sets in-tick `TLS+0x1570 = 1`, calls the body, sets `job+8 = 1`, notifies `job+0x18`, decrements, restores |
| message manager | `rdgs::CSessionMessageManager::SessionGameTick 0x140261530` | loops 16 entries at `+0xa8` stride `0x70`, calls `FUN_1402a87a0` / `FUN_140092240`, updates `TLS+0x1574` |

**Tick rate.** `TryToStep` and the job body use **100 ms quanta** (`+ 100` at `0x14072448e`/`0x1407244a0`,
`0x1400e98xx`): a fixed 10 Hz simulation step, not the frame rate; the lag accumulator is clamped at 100 ms. No
variable step in the paths read.

**Concurrency.** The tick is a **job**, not a dedicated thread: it runs on the pool slot `config+0x5c/+0x60` names
(the pool of §2). The job submits child jobs and waits on their done flags, so the session tick does not overlap
itself; children may run on other slots. `TLS+0x1570` is an additional reentrancy guard.

### 18.4 The ten questions — Anno 1800 column

| # | question | Anno 1800 |
|---|---|---|
| 1 | scheduling entry | `FUN_1400e4940` (vtable `0x145054ad0`) → `TryToStep` |
| 2 | thread/slot | a pool slot named by `config+0x5c/+0x60` |
| 3 | tick rate | fixed 100 ms (10 Hz) |
| 4 | session vs meta | session job + message manager; meta (`rdgs::CMetaGameManager::MetaGameTick` in 1800) not re-read |
| 5 | work per tick | per-system jobs submitted to the pool, 8 in the driver + the session job list |
| 6 | duration contributors | children run concurrently; profile scopes `0x178/0x180/0x188` |
| 7 | sync / submission | `FUN_1400ca070`; done byte `+8`; wait + `FUN_1400c9820` |
| 8 | concurrent ticks | no self-overlap (wait on children); child jobs parallel |
| 9 | stats | `SessionGameTick …` log + engine profiler; game tick counter TLS `+0x1588` |
| 10 | equivalent to 117? | same architecture, different slots/offsets (see §18.5) |

### 18.5 Anno 117 — summary only (not carried; see `docs/anno117/` and the source)

**Anno 117** (`Anno117.exe`, project clone `ghproj_ds117`; nothing here transfers to Anno 1800): the same batch
located 117's statistics CSV writer `rd3d::CStatisticsManager::BenchmarkStopped` (closing G11 above), the
`ProcessSessionCreateTerrain` handler and its terrain constructor (closing G9; its "`+0xBC` field" premise is
CONTRADICTED — it is an instruction offset), the 117 gameplay tick (also a fixed 100 ms step, read from 117's own
immediates; submit primitive with an owner-thread fast path), the 117 `CRenderEngine::BeginFrame` body, the 117 LOD
settings reader (`FadeDistanceMultiplier`, not `PropFade…`), and `ModelGPUCull_*` names with no `LEA` reference (bound
by name). Every 117 address, table and open row stays in `audit/PERF-GAMEPLAY-2026-11-14.md` §1, §2, §4.2, §4.3 (117
column), §5, §6, §7 rows 1–4 and 7–10, §8 items 1 and 5, §9 (117 commands); it belongs in `docs/anno117/` (§14 here
gives 117's performance status). The tokens are listed in §N.

### 18.6 Reproduce (Anno 1800 commands from the source)

```
powershell -File tools\annore\ghidra.ps1 clone ghproj_anim  ghproj_ds1800
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141c72190
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141c72510
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141da6d90
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141e50380
python -I tools\annore\pe_unwind.py "<1800>\Bin\Win64\Anno1800.exe" --list 0x1da6d80 0x1da71e0
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x1400e4940
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x1400e92c0
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 callargs 0x1400e9731 0x1400ca070
```

### 18.7 The binaries and artefacts the 2026-11-13 index was built from

Carried from `audit/ENGINE-PERFORMANCE-2026-11-13.md` header and `audit/ENGINE-PERFORMANCE-DECOMPILED.md` §0 (the
2026-11-14 merge kept the facts but not these identity lines):

- **Anno 1800**: `Anno1800.exe`, 430,808,600 B, image base `0x140000000`, `PE` timestamp `1731336610`, sha256
  `c323fd6b…50da1e7` (ellipsis as in the source). **Anno 117**: `Anno117.exe`, 396,163,064 B, same image base, `PE`
  timestamp `1792077446`.
- Dumps: `%TEMP%\opencode\annore\corpus\perf\*.c` (eight files, 753 functions), indexes `*.c.index.tsv`
  (`entry<TAB>name<TAB>bytes`) and `*.c.headers.tsv`; Anno 117 dossiers `%TEMP%\opencode\annore\corpus\perf117\*.txt`;
  string inventories `%TEMP%\opencode\annore\inventory\strings.tsv` (110,261) and `…\inventory-117\strings.tsv`
  (133,131); PE exception directories `%TEMP%\opencode\annore\pdata-1800.tsv` (279,568 `RUNTIME_FUNCTION` entries)
  and `…\pdata-117.tsv` (276,925). All are temp artefacts outside the repository.
- §12's "slot 6 = the frame thread" cross-reference was `§1.2b` in the 2026-11-13 source; here it is §2.2b.
- The 117 job-pool search in DECOMPILED §4 found only Win32/Storm/gameplay hits for `ThreadPool`/`JobQueue`/`Worker`/`CJob`
  (stale row, superseded by WHERE — C2).

---

## C. Corrections (second merge, 2026-11-27; C1–C7 are in §0.3)

| # | older claim | newer claim | evidence that decided | dates |
|---|---|---|---|---|
| **C8** | §12 row: `settings+0xb8` is "an unknown distance", name not established | `settings+0xb8 = MinimumObjectSizeInPixels` (CORROBORATED) | reader `0x141c72190` key order → `+0x28` at base `settings+0x90` (§18.1) | 2026-11-13 → 2026-11-14 |
| **C9** | §12 row: the caller supplies `param_4` to `SelectTerrainLodByDistance` (radius? projected size?) | both shipped callers pass FLT_MAX (`0x7f7fffff`), so the `settings+0xb8` cull is dead in those paths | `0x141da7036` literal; `0x141d82e5c` `instance+0x24` initialised to `0x7f7fffff` (§18.2) | 2026-11-13 → 2026-11-14 |
| **C10** | `AssignTerrainInstanceLodLevels` = the 0x26-byte first `.pdata` entry | five chained `RUNTIME_FUNCTION` fragments `0x1da6d90..0x1da71c3` | `pe_unwind.py --list 0x1da6d80 0x1da71e0` (§18.2) | 2026-11-14 |
| **C11** | MEMORY §1b: "a 24 GB card gets hi ≈ 7.2 GB, lo ≈ 4.8 GB" | hi = **2,686 MiB**, lo 1,791 MiB on a 22,608 MiB card, because `(u32)(mem*0.3)` truncates | same source §1c, measured, and the `(u32)` cast in `TMMU_ComputeBudget 0x141dec590` (§16.2/§16.3) | 2026-11-09 (both) |
| **C12** | §10.3: `0x141c37c30` "installs renderer objects for kinds 0xe, 0xb, 0xd into `[engine+0x348]`" | PRIORITY §3: it creates all pass objects (`0xf8` B) and pushes them into `ctx[0..5]` | not decided — both are readings of the same 3,313-byte body; neither excludes the other (the `0x348` vector is the 19-slot pass-object array of §17.2). Both kept | 2026-11-06 vs 2026-11-13 |
| **C13** | PRIORITY §4: `FUN_1400c9920(jobMgr, 7, mask)` = "priority 7" | the `7` is the **slot** (`7 AdditionalRender`), mask = affinity | §2.4 signature `(pool, slot, affinity)` and §2.2b slot names; INFERRED, call site not re-read | 2026-11-06 → 2026-11-13 |
| **C14** | PERF-GAMEPLAY "G10" = `SelectTerrainLodByDistance` 4th argument | §11 G10 = `CMessageQueue` submit slot `0x141c366e0` — two different gaps share a label | label clash only; both gaps keep their content (§11 G10 still open, §18.2 closed) | 2026-11-13 / 2026-11-14 |
| **C15** | PRIORITY §8 (rule `FUN_141e50380`, selector `0x141E503AA`: first `i` with `dist² < d[i]²`, `5` = not drawn): live `LODDistances` tier = `30/60/100/200/600`, `viewDistance 750` (= `UltraHigh` of `enginesettings/default.xml`); compiled defaults `20/60/140/200/400` | §6.4(d): the running session reads `30/60/100/200/1000` with `PropFadeDistanceMultiplier 20` | **not decided** — two live reads of different sessions/tiers; both kept. §6.4 (2026-11-13, instruction-audited) is the body value; PRIORITY's read is carried here only | 2026-11-06 vs 2026-11-13 |
| **C16** | PRIORITY §8: "no copy found in `.text`" of the XML table into the tier | the copy exists (live tier = XML values); the static gap is "almost certainly in `.text1`" (INFERRED) — still the `tiers[i] → settings+0x90` NOT FOUND of §6.4(e) | live memory read (source §8) | 2026-11-06 |
| **C17** | §3.3/§8.3/§9.2/§12: the `SyncInterval` reaching DXGI is UNKNOWN | `Present(SyncInterval = settings+0x70, PresentFlags = 0)` at `141d45429`, clamped by `ApplyAndClamp FUN_141c35770` to 0 or 1; no frame-latency waitable (`Flags = 0x2`, not `0x4`) | `ANNO1800-18` §4.3 instruction line (`141d45422`/`141d45429`/`141d4542c`); `ANNO1800-17` §3.9.6 | 2026-11-28 |

## O. Open (second merge; §11 and §12 keep the earlier rows)

| # | item | what was tried / next step |
|---|---|---|
| O1 | within-queue submission order — which code appends each pass context's lists to the TLS vector | submit path read to `FUN_141d56a60` (§17.1); appenders not traced |
| O2 | whether renderer callbacks record or execute | 4 concurrent contexts + TLS list vector make per-context recording almost certain (INFERRED); callbacks not traced into the command layer |
| O3 | pass 0's identity | id 0, owning manager 0 (`CMiscRenderer`), executed last, no record |
| O4 | the name of `engine+0x300` bit 0 | semantics read (§17.2), name UNKNOWN |
| O5 | the texture LRU key for the three lists at `+0x438/+0x450/+0x468` | not decompiled |
| O6 | identity of `*DAT_1462bc698` (vtable `0x1451fc7c8`, 0x200 B) and the consumer of the two float3 `0x141c56340` computes | not traced |
| O7 | the `tiers[i] → settings+0x90` copy | live values prove it happens (C16); static site NOT FOUND, see §6.4(e) |
| O8 | 1800 header `+0x34/+0x38` → island `+0xd8/+0xdc` copy | `stores 0x141dd6890` negative (§18.1). Next: `refs 0x141c72510` (the header reader's caller chain) and `stores` on the function holding `0x141dd6f8d` |
| O9 | the `settings+0x90` base from a call site | **CLOSED 2026-11-28** — the copy is `0x14f8db090`, reached via the `jmp` thunk `0x141c35b60` from the settings-file loader `FUN_141c35170`: `0x14f8db099 MOVSXD R10,[RCX+0x78]` (ViewDistance tier index), `0x14f8db09d LEA R9,[RCX+0x90]` (destination), `0x14f8db0a4 MOV R8,[RCX+0x198]` (array), then six XMM copies from `[R8+R10*0x58]` to `[R9]` (0x58 bytes). `settings+0x78` is the tier index (ctor `0x141c34dbe` INT_MAX; parser `0x141c3598f`; consumer `0x141da0fe5`). Full table: `ANNO1800-17` §3.8/§4.2 |
| O10 | TMMU: what sets texture flag `+0xbc` bit 1 | **CLOSED 2026-11-28** — no writer sets bit 1 anywhere in the image; the only `MOV byte [reg+0xbc],2` hit (`0x140d8ddc3`) is an unrelated gameplay object. Bit 1 stays 0, all textures streamable; the "keep full" exemption is dead. Sort key = texture pointer (`0x141ceeaa0` at `0x141dbab20`); size function `0x141dba420` decoded; downgrade body `0x141ebd840` is the request (§16.2) |
| O11 | Deferred Upgrade Requests producer; DXGI budget reader | **CLOSED 2026-11-28** — (a) the deferred counter is never incremented (only reset `0x141dc494d`, report copy `0x141eb0eae/eb4`, read `0x141eb5510`), so it is always 0; (b) device `+0x268/+0x288` are `DXGI_QUERY_VIDEO_MEMORY_INFO` blocks written by **`IDXGIAdapter3::QueryVideoMemoryInfo`** (adapter at `device+0xb8`, vtable `+0x70`; call sites `0x141d4544b`/`0x141d46598`, args `(0,0/1,&info)`). Consumers are `CDevice3D12_BuildInfoString 0x141d454df` and report `FUN_141eb4790`; no TMMU/downgrade reader, so the DXGI budget is report-only |

## N. Not carried (on purpose)

All of these are **Anno 117** evidence tokens from `audit/PERF-GAMEPLAY-2026-11-14.md` (§0 117 artefacts, §1 statistics
CSV writer, §2 session terrain, §4.2 117 tick, §4.3 117 column, §5 117 `BeginFrame`, §6 117 rows/anchors, §7 117 rows,
§8 items 1/5, §9 117 commands). Reason: Anno 117 — not carried into an Anno 1800 document (AGENTS.md: never carry a
finding between games); summarised in §18.5; the source file stays in place and the facts belong in `docs/anno117/`.

| kind | tokens |
|---|---|
| addresses | 0x1403afc30 0x1403b1de0 0x1403b29f0 0x1403b63d0 0x1403daff0 0x1403f7a30 0x14041f950 0x14046f130 0x14046f9e8 0x14046fff0 0x1404754c0 0x1404759a9 0x1404759ec 0x140477660 0x14056c170 0x1422b6180 0x1422b626a 0x1422b67a8 0x1422be070 0x1422c65ec 0x1422c6db8 0x1422c8890 0x1422c89c5 0x1422c8a39 0x1422c8a40 0x1422c8aff 0x1422c8c11 0x1422e4750 0x1422eed20 0x1422eed74 0x1422eed87 0x1422f4d10 0x142314980 0x142348840 0x1423f0000 0x1424541a0 0x142454f00 0x14246c460 0x142471c40 0x142477790 0x142477aee 0x142500000 0x142592e10 0x14259339f 0x1425f3f00 0x1425f436a 0x1425f44f4 0x1425f5017 0x1425f9ad0 0x142686ff0 0x142cb8f40 0x142cc06d0 0x142deabe0 0x142faed00 0x1455c7aa8 0x1455c8d40 0x1455fecd0 0x145602590 0x145602648 0x145602668 0x145602678 0x1456026b0 0x1456026c0 0x1456026f8 0x145602740 0x145602750 0x145602770 0x1457360d0 0x14573fa80 0x14735a9f0 0x14735b558 0x14735b5a8 0x14735b618 0x14735b620 0x14735b630 0x1474f54b8 0x14849ad20 0x14a5ad720 0x14a5ad7cd 0x14a5ad7f0 0x14a5ad91d 0x849ad8e |
| numbers | 1034 36168 (`BenchmarkStopped` instruction count; size of the enclosing `.pdata` function) |
| identifiers / strings / offsets | `%.2f` `%zu;%llu;%.2f;%.2f;` `(*dat_14735b558+0x78)` `(*dat_14735b558+0x90)()` `*(dat_14735b5a8+0x28)` `*(param_4+0x60)+0x164/+0x166` `*(param_4+0x78)` `*(param_4+0x98)+0x10` `*(pool+0x10f8)+0x10` `*(session+0x6c)` `+0x190` `+0x1c8` `+0x3c1` `+0x4c` `+0x80..+0x88` `+0xa4` `/benchmarks/` `0x14046f130..0x14046fff0` `0x14046f9e8` `0x1404759a9` `0x1422be070..0x1422c6db8` `0x1422c65ec` `0x1422c8890..0x1422c8a39` `0x1422c89c5` `0x1422c8a40..0x1422c8c11` `0x1422c8aff` `0x1422e4750` `0x1422eed20..0x1422eed74` `0x1422eed87` `0x1423f0000..0x142500000` `0x142477790..0x142477aee` `0x14259339f` `0x1425f3f00..0x1425f5017` `0x1425f436a` `0x1425f44f4` `0x1455c7aa8` `0x1455c8d40` `0x1455fecd0` `0x145602590` `0x145602648` `0x145602668` `0x145602678` `0x1456026b0` `0x1456026c0` `0x1456026f8` `0x145602740` `0x145602750` `0x145602770` `0x1457360d0` `0x14849ad20..0x849ad8e` `0x14a5ad720..0x14a5ad91d` `0x14a5ad7cd..0x14a5ad7f0` `0x190/0x198` `[+0x1e0]` `[+0xa8]++` `benchmark_<name>.csv` `benchmark_{}` `createfilew` `dat_14735a9f0` `dat_14735b5a8+0x28` `dat_14735b618` `dat_14735b618+0x28/+0x40` `dat_14735b620+0x20..+0x28` `dat_14735b630+0x19c0..+0x19c8` `dat_1474f54b8` `ds117-beginframe.txt` `ds117-beginrefs.txt` `ds117-clock.txt` `ds117-createterrain.txt` `ds117-lodcullrefs.txt` `ds117-lodsettings.txt` `ds117-metatick.txt` `ds117-sessionterrain.txt` `ds117-statcaller.txt` `ds117-statcaller2.txt` `ds117-stats.txt` `ds117-submit.txt` `ds117-tickjob.txt` `ds117-tickslot.txt` `engine+0x3a8` `engine+0x90..+0x218` `fun_1403afc30` `fun_1403b1de0` `fun_1403b29f0` `fun_1403b63d0()` `fun_1403daff0` `fun_1403f7a30()` `fun_14041f950()` `fun_14046f130` `fun_140477660` `fun_14056c170` `fun_1422b6180..0x1422b67a8` `fun_1422eed20` `fun_1422f4d10` `fun_142314980` `fun_142348840` `fun_1424541a0` `fun_142454f00` `fun_14246c460` `fun_142471c40` `fun_142477790` `fun_1425f3f00` `fun_1425f9ad0` `fun_142686ff0` `fun_142cc06d0` `fun_144f79c90` `fun_14849ad20` `fun_14a5ad720` `lod%d` `manager+0x4f` `model_culler_thread_groups_x` `modelgpucull_input/drawargs/output` `nextgametick` `param_4+0x1c0` `param_4+0x40` `param_4+0x58` `param_4+0x60` `param_4+0x70` `param_4+0xa8/+0xac/+0xb0/+0xb4` `pool+0x14f8` `pool+0x1500` `pool+0x1520` `rd3d::crenderengine::beginframe` `rd3d::crenderinterface::beginframe` `session+0x6c` `settings:` `std::filebuf` `terrain_shadow_cull.fx` `ushort` `writefile` |

No Anno 1800 token is listed here; every 1800 token of the seven sources is carried in the body.

## Z. Proposed ledger rows (for `audit/ANNO1800-GAP-LEDGER.md`; this merge does not edit it)

| item | state | evidence | owner |
|---|---|---|---|
| TMMU budget + accept rule in the viewer | have | `Rendering/TextureMemoryBudget.cs`, `Dx12Viewer.PropTextureBudget.cs`; `TMMU_ComputeBudget 0x141dec590` (§16.3) | VW |
| TMMU accept order / size (`RO-TMMU-ORDER`) | missing | sort key `0x141ceeaa0`, size `0x141dba420` not decompiled (O10) | DS |
| one texture per terrain material map | have | `Shaders/Terrain.hlsl` `materialMaps[128]`, 301/301 gate 2026-11-10 (§16.6) | VW |
| engine pass → context split (5 contexts, 4 jobs) | missing in viewer | `FUN_141c37c30`, `FUN_141c41f80` (§17.4/§17.5) | VW |
| `.ctt` upload admission with 20 MiB reserve, no head-of-line blocking | missing in viewer | `FUN_141d5b340` (§17.8) | VW |
| `MinimumObjectSizeInPixels` cull | not needed (dead in shipped callers) | C9, §18.2 | — |
| gameplay tick (100 ms fixed step) | not applicable to the viewer (no simulation) | `TryToStep 0x1407241d0` (§18.3) | — |
| island header `MinMeshLevel/MaxMeshLevel` → island copy site | missing (doc) | O8 | DS |
| OMISSION baseline rebuilt after the TMMU/material work | missing | 1,723 new codes vs `OMISSION-BASELINE-2026-11-07-b.json` (§16.6) | VW |
