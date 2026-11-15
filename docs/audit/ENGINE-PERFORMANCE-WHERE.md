# Where the engine's performance code lives — Anno 1800, and where to look in Anno 117

Game: both        Topic: audit
Status: current
Last verified: 2026-11-13 (mtime)
Supersedes: -        Superseded by: -

Short locator. The long-form evidence is `docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` (Anno 1800,
every claim with its instruction). This file answers one question: **which address do I open** when
I want to look at a given performance subsystem, and **where is the same thing in the other game**.

Two rules from `AGENTS.md` apply to everything below:

- An **Anno 1800 address is not an Anno 117 address.** The engine is the same family, the binaries are
  not: 117 is a different build (deferred shading, `psTerrainDeferred`), every function has to be
  re-established in `Anno117.exe` before it is used there. The 117 column below therefore names
  *what to search for*, not an address, until it is proven.
- A string (`Benchmark`, `DynamicResolution`) is a **lead**, not a finding. It tells you where to
  look; the instruction at the address is what proves what the code does.

## Anno 1800 — confirmed map

Image base `0x140000000`, `Anno1800.exe`. Project `ghproj_anim` (5,121 functions named from the
engine's own `namespace::Class::Method` log strings). **Confirmed** = instruction read at the
address listed.

| subsystem | entry point | address | what it is |
|---|---|---|---|
| **job pool** | `FUN_1400c8fb0` | `0x1400c8fb0` | pool construction: sizes itself from `GetSystemInfo().dwNumberOfProcessors`, total `cores + 11`, hard cap 62 (`0x1400c909d CMP [RSP+0x60],EBX`; `while (total >= 0x3f)`) |
| | `FUN_1400c8aa0` | `0x1400c8aa0` | create one job slot (`EDX` = thread count, `R9D` = priority index); 8 call sites = the 8 slots |
| | `FUN_1400ca400` | `0x1400ca400` | create one OS thread per `(slot, index)` |
| | `FUN_1400c9920` | `0x1400c9920` | register the calling thread into a slot (thread-id space) |
| | `FUN_1400ca070` | `0x1400ca070` | submit work to a slot |
| | `FUN_1400cbca0` / `FUN_1400caca0` | `0x1400cbca0`, `0x1400caca0` | worker body and work stealing, over a binary heap keyed by `job->vtable[0x20]` |
| | `FUN_1400d2100` | `0x1400d2100` | the wait: 64-bit completion mask + `SleepConditionVariableSRW(…, 10 ms)` |
| | `FUN_1400ca5f0` | `0x1400ca5f0` | priority table (slot 6 = `THREAD_PRIORITY_TIME_CRITICAL`) |
| **frame thread** | slot 6, worker 0 | `0x1400c929a CMP R15D,0x6` | the frame thread **is** a job worker; there is no separate load thread |
| **frame structure** | `FUN_141c42170` | `0x141c42170` | pass-list executor: `ctx+0x10..+0x18`, `pass->vtable[0x248]` binds, `+0x28` executes |
| | `FUN_141c45f30` | `0x141c45f30` | drains the per-thread `rd3d::CMessageQueue` buffers and dispatches through jump table `0x141c53648` |
| | present | `0x141c41622 CALL [RAX+0xb0]` | issued every frame (`RDX=0, R8=0`; the SyncInterval actually reaching DXGI is UNKNOWN) |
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
| **batching** | `rd3d::OptimizeProps` | `0x141df4470` | merge key = (mesh, material id) |
| **timing** | `FUN_141eb3db0` | `0x141eb3db0` | timing overlay: frame time, wait-for-GPU, CPU-only, GPU-vs-CPU at 0.5 ms |
| | `FUN_141eb11b0` | `0x141eb11b0` | writes `.\Benchmarks\benchmark_*.csv` per frame |
| | adaptive quality | — | **not found**: no `DynamicResolution`/`AdaptiveQuality` symbol; `FSRUpscaling` (`0x1451e9138`) is a user setting read once |

Fastest way to re-open any of it (one PyGhidra session, ~8 s per query):

```
powershell -File tools\annore\ghidra.ps1 verify 14f9937f0            # whole function, instructions
powershell -File tools\annore\ghidra.ps1 disasm 0x14f993830 0x14f993860
powershell -File tools\annore\ghidra.ps1 decomp 141c42170 141dcfe00 141da64b0
powershell -File tools\annore\ghidra.ps1 find "Benchmark"            # inventory, no JVM
```

## Anno 117 — status, and how to find the same things

At the time of writing there is **no established 117 map**. What does exist:

- `Anno117.exe` under `C:\Program Files (x86)\Steam\steamapps\common\Anno 117 - Pax Romana`.
- Project `ghproj_117` (image base `0x140000000`, **208,560 functions**, sha256
  `7a95636a…349e6f`), with **no analysed listing** — the same situation as the 1800 projects, so
  `verify` / `dossier` / `recover` / `refs` are the tools that work, and `xref`/`callers` fall back to
  a byte scan.
- A confirmed structural difference that changes the renderer, not the loader: 117 is **deferred**
  (`psTerrainDeferred`, `gbuffer.fxh`, `deferred_shading.fx`).
- 117 names its code section **`.sdata`** and gives it `r-x` (87.7 MB at `0x140001000`), where 1800
  has `.text` (82.6 MB). Nothing about an address should be assumed from that similarity.

### Trap that was hit while writing this file — read before trusting a 117 name

The first 117 inventory reported `CreateTerrainQuadNode` at `0x141de21d0` and
`SelectVisibleTerrainChunks` at `0x141da64b0` — **the exact 1800 addresses**. That is not a finding:
the persistent rename overlay (`<root>\names.json`) was applied to *every* session regardless of game,
so the 187 evidence-based 1800 names were pasted onto 117 addresses. The bytes settle it:

```
Anno1800.exe 0x141de21d0:  MOV [RSP+0x20],R9 ...   (CreateTerrainQuadNode prologue)
Anno117.exe  0x141de21d0:  48 89 42 68 = MOV [RDX+0x68],RAX   (an unrelated function)
```

117's `strings.tsv` does not contain the text `CreateTerrainQuadNode` at all. The overlay is now
scoped per game (`names_overlay_path()` → `names.json` for 1800, `names-117.json` for 117, empty until a
117 name is proven there), and the 117 inventory was regenerated. **Any 117 `named.tsv` produced before
that change is unusable.**

### First 117 anchors — established 2026-11-13 (string → `LEA` → containing function)

117 keeps the engine's own scope strings in `.tls$`, exactly as 1800 does, and each of the strings below
has **one** code reference. The reference plus the containing function is the 117 analogue of a name, and
it is evidence: the instruction loads the address of the scope string that function logs.

| 117 subsystem | scope string (117) | string address | `LEA` site | containing function |
|---|---|---|---|---|
| terrain mesh streaming | `void __cdecl rd3d::CTerrainMeshClusterTree::LoadMeshCluster(unsigned int,unsigned int,unsigned int,bool,bool)` | `0x1455e3de0` | `0x1423e754a LEA RAX,[0x1455e3de0]` | **`FUN_1423e73b0`** |
| height page → texture upload | `rd3d::CTerrainCompressor::UploadToHeightTexture` | `0x1455e4020` | `0x1423e066a LEA RAX,[0x1455e4020]` | **`FUN_1423e0130`** |
| **texture streaming budget** | `rd3d::CTextureStreaming::UpdateEngineSettings` | `0x1455e4a08` | `0x1423fd4d7 LEA RAX,[0x1455e4a08]` | **`FUN_1423fd460`** — writes `{0x600, 0x28a, 500} × 0x100000` = **1536 / 650 / 500 MiB** |
| benchmark / statistics writer | `rd3d::CStatisticsManager::BenchmarkStopped` | `0x145602680` | — (anchor to `refs`) | UNKNOWN — see `ENGINE-PERFORMANCE-DECOMPILED.md` G11 |
| session terrain command | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` | `0x1455c8fa8` | ref `0x14a5ad7dc`, which lies at `+0xBC` inside the **unnamed** `.pdata` function `0xa5ad720..0xa5ad91d` (`pe_unwind.py`) | UNKNOWN (containing function identified by extent only) |

**A 117 correction worth keeping:** `halo::CBenchmarkHUDSceneObject` (`0x14558b768` → `FUN_141192fb0`) is the
benchmark **HUD scene object**, not the CSV/statistics writer. The 117 statistics anchor is
`rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680`.

**The two games' budgets are different mechanisms, and this is the single most important 117 fact we have.**
1800 caps *mesh page payload* at **80 MiB** (`0x14f993842 CMP [RDI+0x24],0x5000000`). 117's
`CTextureStreaming::UpdateEngineSettings` writes **1536 / 650 / 500 MiB** — a *texture* budget triple. Neither
number may be used for the other game's stream.

Also present in 117 and worth opening: `rd3d::CTerrainCompressor::UploadToCoarseDisplTexture`,
`…::UploadToBC1Map`, `rd3d::CTerrainTextureBaker::{CreateResources, GenerateGranularityTexture,
BakeCoarseAlbedoTexture}`, `rd3d::CStreamedTexture::DoActualSplitImageDataLoading(rd3d::StreamedPage &)`,
`rd3d::CSessionTerrain::{CreateCoarseAlbedoTexture, CreateVegetateMask}`,
`rd3d::CModelManager::LoadModelObjectLOD`, `rd3d::CModelObject::InitLOD`,
`rd3d::CRenderEngine::{BeginFrame, UpdateEngineSettings, TestDevice}`.

**Still UNKNOWN in 117** (not searched exhaustively yet): the 80 MiB-equivalent residency literal, the LOD
predicate, the per-frame chunk cap, and whether props are culled on the GPU. Each is a
`find`/`verify`/`refs` pass away, not a guess.

**The job pool, in 117.** Found by import, not by string. 117 imports `GetSystemInfo` at IAT
`0x1453accc0` (`inventory-117\imports.tsv`), `refs` on it gives 9 call sites, and two of them are inside
**`FUN_140425000`** (1,011 bytes) — 117's pool constructor, the counterpart of 1800's `FUN_1400c8fb0`.
Its neighbourhood (`0x140424000..0x140427000`) also holds `SetThreadPriority` (`0x1404253xx`), `SetThreadAffinityMask`,
`GetCurrentThreadId` and `SleepConditionVariableCS`.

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



**Do not treat 1800's rule as the default.** The two games are recorded side by side as independently
verified implementations: 1800 sizes the pool from `GetSystemInfo().dwNumberOfProcessors` with a
`cores + 11` total and a hard 62 cap; 117 sizes per slot with `min`/`max` in two modes and a hard-coded 4.
Only the *shape* is shared (one pool object, per-slot thread arrays, a priority per slot, condition-variable
waits); no number transfers.

## Anno 117: the Jolt scheduler (confirmed 2026-11-13)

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

### The six dimensions (never count a worker twice)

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




The search terms below are the engine's own log strings (`namespace::Class::Method`) and its
settings keys. They are what made the 1800 map possible without a PDB, and they are the first thing to
try in 117:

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
