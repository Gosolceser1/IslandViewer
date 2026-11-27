# ENGINE-PERFORMANCE-DECOMPILED — the index that makes the performance dumps usable

Game: both        Topic: audit
Status: current
Last verified: 2026-11-13 (doc)
Supersedes: -        Superseded by: -

**Date:** 2026-11-13. **Games:** Anno 1800 (`Anno1800.exe`, 430,808,600 B, image base `0x140000000`,
`PE` timestamp `1731336610`, sha256 as recorded in `ENGINE-PERFORMANCE-2026-11-13.md`) and Anno 117
(`Anno117.exe`, 396,163,064 B, same image base, `PE` timestamp `1792077446`).

**What this file is.** A locator. It does not re-derive any finding of
`docs/audit/ENGINE-PERFORMANCE-2026-11-13.md` (the analysis) or
`docs/audit/ENGINE-PERFORMANCE-WHERE.md` (the short map). It answers three questions those two leave
open: *what exactly is in each dumped file*, *which engine source file each dumped function belongs
to*, and *what is still missing and how do I close it*.

**What this file is not.** Not a build, not a `src\` or `tools\` change, not a Ghidra session. Every
fact below was read out of the already-generated artefacts:

| artefact | path | what it is |
|---|---|---|
| eight decompiled-C dumps | `%TEMP%\opencode\annore\corpus\perf\*.c` | one file per subsystem, 753 functions in total |
| their indexes | `*.c.index.tsv`, `*.c.headers.tsv` | `entry<TAB>name<TAB>bytes` and `line<TAB>// ==== entry name (bytes)` |
| four 117 dossiers | `%TEMP%\opencode\annore\corpus\perf117\*.txt` | `dossier` output: callers, callees, strings, C |
| string inventories | `%TEMP%\opencode\annore\inventory\strings.tsv` (110,261 strings), `…\inventory-117\strings.tsv` (133,131) | raw ASCII/UTF-16 scan, with addresses |
| PE exception directories | `%TEMP%\opencode\annore\pdata-1800.tsv` (279,568 entries), `…\pdata-117.tsv` (276,925) | every `RUNTIME_FUNCTION`, written by the read-only script in §6 |

Confidence labels are the ones the analysis document uses: **CONFIRMED** (two independent methods
agree), **INFERRED** (read from the code, no call site or branch observed), **UNKNOWN** (searched,
not found — the search is named).

---

## 0. Three facts about the dumps that must be read before any table below

### 0.1 The `bytes` column of every `.index.tsv` is **not a size**

Every one of the 753 entries carries `1` in the third column, and every `// ==== …  (1 bytes)` header
in the `.c` repeats it. That is not a coincidence and not a rounding:
`tools\annore\ghidra_cli.py:422-427` writes `nbytes = f.getBody().getNumAddresses()`, and
`%TEMP%\opencode\annore\inventory\summary.md` records the project it was read from —
`functions: 213,148 / stub_functions: 213,148`, i.e. **every function in that project has a one-byte
body**. (Sample: 753/753 index rows, 753/753 headers.) Whatever the cause, the field cannot be used
as a size, and any reader who diffs "function size" out of the index gets 1 for everything.

**The size column in this document is therefore the PE `.pdata` region**, i.e.
`RUNTIME_FUNCTION.End − RUNTIME_FUNCTION.Begin` for an entry that begins exactly at the function's
start RVA. It is a PE fact, not a Ghidra-analysis fact: 750 of the 753 functions have such an entry;
the three that do not are leaf functions with no unwind info (§0.2).

### 0.2 Where the two possible size sources disagree, and by how much

Both sources exist and they do not always agree — that is itself a finding, because it tells the
reader where the *analysis* has gaps (not the code):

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

### 0.3 One decompile failed, and it is the most important function in the frame dump

`ProcessRenderMessage 0x141c46150` is `// DECOMP FAILED` in `frame.c`. The `.pdata` settles what it
is: **exactly one `RUNTIME_FUNCTION` starts in `0x141c46150..0x141c53ba0`** — the one at
`0x141c46150`, **55,876 bytes long**. So the 339-entry jump table at `0x141c53648` does **not** jump
to 339 separate functions; it jumps to 339 basic-block regions **inside one compiler function**, which
is why the decompiler gives up on it. The `rd3d::CRenderInterface::Process*` names in the jump table
name *regions*, not functions, and no `decomp` of an individual handler is possible without
`disasm`-ing the region. (Method: one pass over `pdata-1800.tsv` filtering
`0x1c46150 ≤ begin < 0x1c53ba0` → 1 hit.)

---

## 1. The eight Anno 1800 dumps

### 1.0 Summary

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
function at all — which is why `ENGINE-PERFORMANCE-2026-11-13.md` §9 lists the job pool's class name
as UNKNOWN: there is no name to find in this dump.

**Reading the `bytes` column.** It is the first `RUNTIME_FUNCTION` region at that address. For two
named functions it is far below the body the analysis discusses:
`SelectVisibleTerrainChunks 0x141da64b0` (82 B here, 1,168 B to the next analysed entry) and
`ComputeTerrainNodeVisibilityAndTransform 0x141dcfe00` (121 B). For those, read `bytes` as "the first
unwind region only" — the rest of the body is compiled but covered differently (§0.2). Every other
row in the tables below is within 32 B of the next analysed entry or is the function's own region.

### 1.1 `jobpool.c` — 1400c8000..1400d3000, 158 functions, no names

The whole task-pool subsystem. Addresses below are from `jobpool.c`; the behaviour claims are the
analysis document's (§1), re-anchored here on the body I read.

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

### 1.2 `frame.c` — 141c35000..141c54000, 87 functions, 10 named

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
| `0x141c42600` | — | 13 | 13-byte thunk: `ApplyFrameParams` (frame params / viewport / vsync collection) |
| `0x141c44880` | — | 852 | **commit one queue slot** (the `0x1400e8506`/`0x1400e8522` target): write buffer → read buffer |
| `0x141c44be0` | — | 15 | 15-byte thunk: the render tick that walks the per-thread queues |
| `0x141c45f30` | `DrainRenderMessageQueue` | 9 | 9-byte thunk into the drain loop: `FUN_141c36aa0` per record, then dispatch |
| `0x141c46150` | `ProcessRenderMessage` | **55,876** | **the opcode dispatcher, one compiler function, decompile fails** (§0.3). April 2024 lines: `0x141c4616f CMP EDX,0x152`, `0x141c46184 MOV EDX,[RCX+RAX*4+0x1c53648]`, `0x141c4618e JMP RDX` |
| `0x141c53ba0` | — | 3,764 | the last function of the range; calls `[+0x148]->vtable[0x50]()` repeatedly with `UNK_1451e8xxx` descriptors — a parameter/constant-buffer binder (INFERRED: no call site traced) |

### 1.3 `streaming.c` — 141dcb000..141de1000, 120 functions, 12 named

The `.tmc` / `.ctt` page machinery. This is the dump the viewer work (W1/W2/W4) stands on.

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
| `0x141dcfe00` | `ComputeTerrainNodeVisibilityAndTransform` | 121 | the per-node visibility test; calls `FUN_141dcfb40` **inside** the level loop (§3.5 of the analysis) |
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

### 1.4 `culling_batch.c` — 141da4000..141db0000, 130 functions, 19 named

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

### 1.5 `props_batch.c` — 141df4000..141df5000, 4 functions, no names

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141df4470` | — | 1,267 | **`rd3d::OptimizeProps`** (the analysis §6.1 merge-key body). **New:** it logs under `Common\Utilities\Config\ConfigOptimizer.cpp` (`0x1452022b0`), so the *file* is ConfigOptimizer, not a props file. Calls `FUN_141f07120` (value equality), `FUN_141df3d90` (group build), `FUN_141cbe7f0`/`FUN_141cbe8f0` (index insert) |
| `0x141df4970` | — | 1,273 | second merge path: `FUN_141df3050` compare, `FUN_141c9b8f0`, `FUN_141e5c300([0x1462bc7e8], …)`; also logs under `ConfigOptimizer.cpp` |
| `0x141df4e70` | — | 181 | 181-byte wrapper: `FUN_144997054` (a hashed lookup) → `FUN_141df4970` |
| `0x141df4f30` | — | 511 | per-instance merge decision: `FUN_141df2bb0`, two `FUN_144997054` lookups, `FUN_141cc6ce0` |

**Why only four functions.** The dump range is 4 KB. The merge helpers this file calls —
`FUN_141f07120`, `FUN_141df3d90`, `FUN_141cbe7f0`, `FUN_141df2bb0`, `FUN_141df3050` — are all
**outside** `141df4000..141df5000` and are in no dump (§5, gap G4).

### 1.6 `timing.c` — 141eb0000..141eb5000, 24 functions, no names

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

### 1.7 `texture_streaming.c` — 141ec0000..141ee0000, 162 functions, 2 named

This dump is **the texture object layer, not the TMMU**. The budget/update functions the analysis
cites — `TMMU_ComputeBudget 0x141dec590` and `TMMU_Update 0x141dec6f0` — lie **below**
`0x141ec0000` and are in no dump (§5, gap G2).

| address | name | bytes | role (evidence) |
|---|---|---:|---|
| `0x141ec1750` | `TextureManager_ResolvePath` | 222 | resolves a texture path from the record at `param_1` |
| `0x141ec1830` | `TextureManager_ResolveDowngradedPath` | 454 | builds the **lower-level** variant and marks the texture *downgraded* (the devblog's "low-res first") |
| `0x141ec1fa0` | — | 860 | the only function here that logs under `Common\Manager\UndiscoveredManager.cpp` (`0x14520d380`) |
| `0x141ec29b0` | — | 2,761 | not read in detail — the largest creation-side function in this range; role not established |
| `0x141ec3510` | — | 1,625 | not read in detail; role not established |
| `0x141ec3b70` | — | 2,241 | not read in detail; role not established |
| `0x141ed6720` | — | 1,141 | **`cbModelCull` setup** (constant-buffer name `0x14520e340` REF'd at `0x141ed6a51`, per the analysis §5.2) |
| `0x141ed6e90` | — | 1,228 | logs under `Common\Model\ModelRenderContext.cpp` (`0x14520e350`) |
| `0x141ed7cf0` | — | 4,007 | largest model-side function in the dump; not read in detail |
| `0x141edc370` | — | 7,448 | the single largest function in all eight dumps; not read in detail |

### 1.8 `residency.c` — 14f990000..14fa00000, 68 functions, no names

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
(the LRU walk), which is the `0x141da64b0`-style merge of §0.2. So this function is both the
completion handler and the eviction loop. The 68-function dump contains the *eviction* side; the
*cache insert* side lives on `0x1462bc758+0xc0`'s object and is partly outside the range (G6).

---

## 2. The engine's own source tree, read from the binaries' path strings

### 2.1 What the strings are, and how many there are

Both binaries embed their build paths as *log scope strings* — a function that logs sets
`obj+0xa8 = &<path string>` before calling the logger. That makes each path string a **name for the
code that uses it**, which is the best locator available without a PDB (no PDB exists; RTTI names are
obfuscated — AGENTS.md).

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
  `inventory-117\strings.tsv` by any pattern I tried.
- The 117 path set is dominated by gameplay, not rendering: of the 326 `Anno8MS\Source` paths,
  **311 are `Components\GameSession\…`**, 10 `RenderEngine`, 3 `GameClient`, 1 `RDNet`, 1 `RDSdk`.
  1800's `Components\` set is the opposite — it is the *engine's* file list. **That asymmetry is why
  the 1800 performance map exists and the 117 one does not**: the anchors are in 1800's strings and
  largely absent from 117's.

### 2.2 The Anno 1800 `RenderEngine` subtree (59 path strings)

Addresses are the string's own address in `inventory\strings.tsv`; they are the operand a `refs`
call turns into the using function.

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
│   ├── PostEffect\PostSequenceLexer.cpp    0x14520f9a0
│   ├── PostEffect\PostSequenceParser.cpp   0x145210320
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

### 2.3 The Anno 117 `RenderEngine` subtree (12 path strings)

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

---

## 3. Anno 117 — what the four dossiers prove

All four are `dossier` dumps (`callers`, `callees`, `strings and data`, C) under
`%TEMP%\opencode\annore\corpus\perf117\`. Sizes below are `.pdata` bytes; instruction counts are the
dossier headers.

| file | function | `.pdata` | instr | proven role |
|---|---|---:|---:|---|
| `1423e73b0.txt` | `0x1423e73b0` | 796 | 195 | **`rd3d::CTerrainMeshClusterTree::LoadMeshCluster`** — the scope string `0x1455e3de0` and the file path `0x1455e3fb0` are both REF'd from it (`0x1423e754a`, `0x1423e753f`). Gate: `*(char*)(lVar8+0x20) != 0 && *(int*)(lVar8+0x2c) >= 3` skips the load, where `lVar8 = *(DAT_14735b590+0x168)` → **at most 3 cluster loads in flight** (INFERRED: the field is a counter, matching the shape of 1800's `cache+0x3088 < 3`, but it is a different field in a different object) |
| `1423e0130.txt` | `0x1423e0130` | 1,580 | 388 | **`rd3d::CTerrainCompressor::UploadToHeightTexture`** (scope string `0x1455e4020` REF'd at `0x1423e066a`). Early-outs unless four flags are set on `param_4` (`+0x8→+0x155`, `+0x10`, `+0x148`); sets a dirty bit `*(uint*)(param_3+0x48) \|= 1`; uploads `param_5+0x40 * 2` rows; a second path when `(*(int*)(param_5+0x1b8) * *(int*)(param_5+0x1b4) * 4) < 0x2001` (8 KiB) |
| `1423fd460.txt` | `0x1423fd460` | 683 | 151 | **`rd3d::CTextureStreaming::UpdateEngineSettings`** (scope string `0x1455e4a08` REF'd at `0x1423fd4d7`). **The 117 residency budget**: a 3-entry table `{0x600, 0x28a, 500}` selected by `*(uint*)(DAT_14735b4f0+0x1e8)` (clamped to 2), multiplied by `0x100000` → `param_4+0x148` = **1536 / 650 / 500 MiB**; then `−0x9600000` (150 MiB) or `min(−0xfa00000, level<<0x13)` when `param_4+0x16dc` is 1/2, plus `(*(u64*)(DAT_1474f56c8+0x128) − 0x200000000) / {10,20,40}` when `+0x16db` is set. Unit and values CONFIRMED from the immediates; **the meaning of `DAT_1474f56c8+0x128` is UNVERIFIED** — it is *some* memory value (total? available? a budget-struct field?); nothing in the binary names it, so the term may not be restated as "memory − 8 GiB"; "quality index" is INFERRED from the clamp (`docs/audit/CORRECTIONS-2026-11-13.md` §6) |
| `141192fb0.txt` | `0x141192fb0` | 818 | 206 | **`halo::CBenchmarkHUDSceneObject`** creation (scope string `0x14558b768` REF'd at `0x1411932ae`): builds the scene object, binds it through `FUN_14116ee40`/`FUN_140e73e40`, returns 1. **Correction to `ENGINE-PERFORMANCE-WHERE.md`**: this is the benchmark **HUD object**, *not* the analogue of 1800's CSV writer. 1800's CSV writer is `0x141eb11b0`, which logs under `StatisticsManager.cpp`; 117 has **no `StatisticsManager.cpp` path string** (0 hits) but *does* carry the class scope string `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` — that string, not this function, is the 117 anchor for the benchmark writer (§5, G11) |

The fifth 117 anchor of the WHERE document, `rd3d::CRenderInterface::ProcessSessionCreateTerrain`
(string `0x1455c8fa8`, ref `0x14a5ad7dc`), is still **UNKNOWN** as a containing function, and it has
**no `.pdata` entry at that string's address** (it is a data address, not code) — the note in the
WHERE document stands: the `LEA` must be found with `searchbytes` for the `8D` form.

---

## 4. The cross-game table

One row per subsystem. **No 1800 address is a 117 address**; where 117 is not proven the cell says so
and names the command that would settle it (§5). "Proven in 1800" always names the instruction or
the body line that carries the claim.

| subsystem | proven in Anno 1800 (address) | proven in Anno 117 (address) | same mechanism? |
|---|---|---|---|
| **job / task pool** | pool ctor `0x1400c8fb0` (two `GetSystemInfo` calls, 8 slots at `+0x340…+0x10d0`), totals+caps `0x1400ca5f0` (sum ≤ 62), thread create `0x1400ca400`, register `0x1400c9920` (cap 100), submit `0x1400ca070`, steal `0x1400cbca0` over a heap sifted by `0x1400cca60`, wait `0x1400d2100` (64-bit mask + `SleepConditionVariableSRW(…,10)`), priorities table `0x14504d2b0` | **UNKNOWN — needs recover.** No engine task-pool log string exists in 117 (`ThreadPool`/`JobQueue`/`Worker`/`CJob` hits all belong to Win32, Storm networking or gameplay); the pool must be found by shape, as in 1800 | unknown |
| **frame / pass order** | `BeginFrame 0x141c40ce0` (40 managers `+0xf0`, 26 renderers `+0x230`), pass executor `0x141c42170` (`pass->vtable[0x248]` bind, `+0x28` execute), `EndFrame 0x141c412f0` (present `0x141c41622 CALL [RAX+0xb0]`), queue drain `0x141c45f30` → dispatcher `0x141c46150` (one 55,876 B function), per-thread `CMessageQueue` ctor `0x141c36140` (vtable `0x1451f1a60`) | **partial**: `rd3d::CRenderEngine::{BeginFrame, UpdateEngineSettings, TestDevice}` exist as scope strings (WHERE doc §117) but **no address is proven**; `Common\MessageQueue.cpp` appears in **no** 117 path string | unknown; 117 is deferred (`psTerrainDeferred`), so pass order differs regardless |
| **mesh page load (`.tmc`)** | request gated by `*(int*)(l1+0x3088) < 3` at `0x141dde030`; open `0x141dd00d0`; chunk read `0x141dd0700`; build `0x141dd2540`; header `0x141de0c00` | `0x1423e73b0` `LoadMeshCluster` with `*(int*)(*(DAT_14735b590+0x168)+0x2c) >= 3` → skip (**at most 3 in flight**) | **the 3-in-flight rule is the same number in both**, on different objects/offsets (INFERRED correspondence) |
| **height page (`.ctt`)** | request `0x141dcfb40`, one per two ticks (`param_1+0xd8 = tick + 2`), priority `0x70`; visibility requests it inline (`0x141dcfe00`) | `0x1423e0130` `UploadToHeightTexture` — the *upload* half; the *request* half is **UNKNOWN** | 117 is proven to upload a height page to a texture; the 1800 has no such function in these ranges (1800's upload is `CHeightPage::UploadPages 0x141dd41c0`) |
| **residency budget** | `0x14f993842 CMP dword ptr [RDI+0x24],0x5000000` = **80 MiB** over **compressed mesh payload** (`0x141ddc1a0`: u16 indices, 16-byte vertices, 0x70-byte records); eviction `0x14f9937f0` | **`0x1423fd460`**: `param_4+0x148 = {1536,650,500}[i] × 0x100000` = **1536/650/500 MiB**, a **texture** budget driven by a settings index | **No.** Different subsystems (1800: mesh pages, 80 MiB; 117: textures, 1536 MiB) and different units. 117's **mesh-page** budget is UNKNOWN |
| **LOD / quadtree** | `RefreshTerrainQuadTree 0x141de1e90`, `CreateTerrainQuadNode 0x141de21d0`, `P = (error/2tan d)/K` accept at `0x141de2cb7`/`0x141de2cba`, floor/ceiling `island+0xd8/+0xdc`, `K` from `0x141de3b60`; distance ladder `0x141e50380` | **UNKNOWN — needs recover.** 117 has `Manager\TerrainManager.cpp` (`0x145602400`) and `TerrainMeshClusterTree.cpp` as anchors; no LOD predicate located | unknown; 117's cluster tree is the natural candidate |
| **culling / draw selection** | `SelectVisibleTerrainChunks 0x141da64b0` (priority heap + per-frame cap `settings+0x170`, `9999` override), per-instance levels `0x141da6d90`, GPU prop/model cullers `prop_culler.fx` / `model_culler.fx` (`cbPropCull 0x145210518`, `cbModelCull 0x14520e340`) | **UNKNOWN** whether 117 culls props on the GPU. The model-cull setup function `0x141ed6720` is proven only for 1800 | — |
| **batching** | merge key (mesh, material id) in `0x141df4470` (`ConfigOptimizer.cpp`), insert `0x141cbe7f0`, group build `0x141df3d90`; `0x141df4970` second path | **UNKNOWN** | — |
| **timing / benchmark** | overlay `0x141eb3db0` (wait-for-GPU and frame time divided from `+0x6e200/8`), CSV writer `0x141eb11b0` (`.\Benchmarks\`, `Frame;Time (ms);…`) in `StatisticsManager.cpp` | `halo::CBenchmarkHUDSceneObject 0x141192fb0` = the **HUD object**, not the CSV writer. The CSV-writer analogue is **UNKNOWN**, but its anchor exists: `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` (G11) | — |
| **adaptive quality** | **not found**: `DynamicResolution`, `AdaptiveQuality`, `ResolutionScale`, `TargetFrameTime` → 0 hits over 1800's 110,261 strings | not searched in 117 beyond the above | both: measurement only |

---

## 5. The gaps, and the exact command that closes each

Every gap below is a *dump-range* gap or an *analysis* gap, not a code mystery. Ranges are inclusive;
`<root>` = `C:\Users\vadim\AppData\Local\Temp\opencode\annore`.

| id | what is missing | why (evidence) | command that closes it |
|---|---|---|---|
| **G1** | the LOD quadtree and the per-cell ladder: `RefreshTerrainQuadTree 0x141de1e90`, `CreateTerrainQuadNode 0x141de21d0`, `GetTerrainLodPixelScale 0x141de3b60`, `GetTerrainLodRadius 0x141eba140`, `SelectTerrainLodByDistance 0x141e50380` | all five are **outside** all eight ranges (`streaming` ends at `141de1000`; `timing` covers only `141eb0000..141eb5000`) | `powershell -File tools\annore\ghidra.ps1 dumpall <root>\corpus\perf\lod.c range 141de1000 141de6000` — then `range 141e4f000 141e52000` for `0x141e50380` and `range 141eb9000 141ebd000` for `0x141eba140` |
| **G2** | the TMMU: `TMMU_ComputeBudget 0x141dec590`, `TMMU_Update 0x141dec6f0`, the downgrade threshold `0x141ebb0d6` | `0x141dec590 < 0x141ec0000` and `0x141ebb0d6 > 0x141eb5000`; `texture_streaming.c` starts at the texture *object* layer | `… dumpall <root>\corpus\perf\tmmu.c range 141de6000 141df4000` and `range 141eb5000 141ec0000` |
| **G3** | the opcode handlers themselves | `ProcessRenderMessage 0x141c46150` is one 55,876 B compiler function **and its decompile failed** (§0.3) | no `decomp` will work. `… disasm 0x141c46150 0x141c46500` and then `searchbytes` the jump-table targets out of `0x141c53648` (`… hex 0x141c53648 0x54C`) |
| **G4** | props merge helpers `FUN_141f07120`, `FUN_141df3d90`, `FUN_141cbe7f0`, `FUN_141df2bb0`, `FUN_141df3050` | `props_batch.c` is a 4 KB range; all five addresses are outside it | `… dumpall <root>\corpus\perf\props_merge.c range 141cbe000 141cbf200` and `range 141df2000 141df4000` |
| **G5** | the settings/island-header readers the analysis cites by string: `0x141c72190` (`LODDistances`, `ObjectViewDistance`, `ClusterViewDistance`), `0x141c72510` (`MinMeshLevel`, `MaxMeshLevel`) | in `141c7xxxx`, no dump | `… dumpall <root>\corpus\perf\settings.c range 141c72000 141c73000` |
| **G6** | the residency *insert* side and the 80 MiB limit's other readers; also `0x141dec6f0`'s neighbours | `residency.c` is the eviction side only; `FUN_14f9cd3f0` shows a **128,608 B hole** in the analysis (`.pdata` 238 B) | `… dumpall <root>\corpus\perf\residency2.c range 14f9b0000 14f9d0000` then `… recover 14f9cd3f0` |
| **G7** | the names of job slots 0…7 | the slot-name array `UNK_145052ff0 + slot*8` is read by `0x1400ca400` (`StringInitFromLiteral(auStack_68,*(undefined8 *)(&UNK_145052ff0 + (u64)param_2 * 8))`) but the eight strings were never dumped; they are the only thing that would name the slots (`ENGINE-PERFORMANCE-2026-11-13.md` §9) | `… hex 0x145052ff0 0x40` then `… ptrstr <each qword>` — **no dump needed** |
| **G8** | 117: the job pool, the mesh/height residency budget, the LOD predicate, the per-frame chunk cap, whether props are GPU-culled | four 117 functions recovered; 208,384 functions in `ghproj_117`, **all 1-byte stubs** (`inventory-117\summary.md`), so `xref`/`callers` say nothing until `recover` | per subsystem: `… --game 117 find "<term>"` then `… --game 117 refs <string addr>` then `… --game 117 recover <addr>` then `… --game 117 dossier <addr>`. Start from 117's own path strings: `0x1455e3fb0` (`TerrainMeshClusterTree.cpp`), `0x145602400` (`TerrainManager.cpp`), `0x1455e1540` (`TextureManagerFS.cpp`), `0x1455fea90` (`ModelManager.cpp`) |
| **G9** | `rd3d::CRenderInterface::ProcessSessionCreateTerrain` in 117 (string `0x1455c8fa8`, ref `0x14a5ad7dc`) | **corrected:** the ref is *inside* a real `.pdata` function — `begin=0xa5ad720 end=0xa5ad91d` (`pe_unwind.py`), unnamed, ref at `+0xBC`. Open only: whether `0x14a5ad7dc` is an instruction boundary | `… --game 117 py-query tools\annore\fn_inspect.py 14a5ad720` (recover + disassemble in **one** session), then read `+0xBC` |
| **G10** | the `submit` vtable slot `0x141c366e0` (the `CMessageQueue` `+0x40` slot of `READER-COMMAND-STREAM.md` §0) | `0x141c366e0` is **absent from `frame.c`'s index** (nearest entries `0x141c36680`, `0x141c367e0`), so either it is a tail of `0x141c36680` or it is undefined code Ghidra folded | `… verify 0x141c366e0` (force-disassembles) and, if it reports no function, `… recover 0x141c366e0` |
| **G11** | 117's benchmark/statistics writer (the analogue of 1800's `0x141eb11b0`) | 117 has no `StatisticsManager.cpp` path string, but it does carry the class scope string `rd3d::CStatisticsManager::BenchmarkStopped` at `0x145602680` (1 hit in 133,131 strings) | `… --game 117 refs 0x145602680` → the containing function → `… --game 117 dossier <addr>` |

**Stub / undecompiled status, measured:**

- Anno 1800: **1 of 753** dumped functions has no C (`ProcessRenderMessage 0x141c46150`). The dumps
  themselves are complete; their *source project* is all 1-byte bodies, which is why `callers`/`xref`
  are empty for these functions and why every size column reads 1 (§0.1). Two more functions the
  decompiler only partly recovered are `FUN_14f9bc2b0` (`Could not recover jumptable at
  0x14f9bc5ff`) and `FUN_14f9fc600` (`0x14f9fc944`); `FUN_141c44f20` carries `Control flow
  encountered bad instruction data`.
- Anno 117: **208,384 / 208,384** functions are 1-byte stubs in `ghproj_117`; the four dossiers are
  the only performance code with a real body. Nothing else in 117 can be read until `recover` runs.

---

## 6. Reproduce, and the six scripts this document created

The eight regeneration commands are in §1.0. The size column comes from a read-only PE scan, written
for this document and kept outside the repository:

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
sources can be compared (§0.2); `head_funcs.ps1` prints the first 23 lines of a function; `sig.ps1`
prints only the lines that carry a call, a vtable slot, an import RVA or a data reference (this is
what the role column is read from); `pathmap.ps1` finds the enclosing function of every occurrence of
a path-string address, which produced §2.2's CONFIRMED pairs.

Nothing here touched `src\`, `tools\`, the game, or a running process. The `.pdata` scan reads the
installed binary with `FileShare.ReadWrite` (430 MB in about 3 s).

### What a reader should take from this document

1. The dumps are usable, but **the size column is not**; use `.pdata` (§0.1).
2. **43 functions have names, 710 do not.** The class names in the analysis are descriptive, and
   that is a fact about the binary, not a shortcut.
3. **The engine's own file names are recoverable** and 9 of them are proven against 12 dumped
   functions (§2.2) — that is the fastest way to place a new address.
4. The three biggest remaining holes are the **LOD block** (`141de1000..141de6000` + `0x141e50380`),
   the **TMMU block** (`141de6000..141ec0000`) and **117 in general** (§5).
## Later additions (2026-11-13, after the index was written)

Two gaps this index could not close were the 117 project holding every function as a 1-byte stub (so
`dumpall` returns nothing usable) and 1800's `14f9c8000` block having `.pdata` extents but no `Function`
objects at all (so `dumpall` finds 5 of 1,228). Two scripts now close them.

| file | what it is | functions | size |
|---|---|---|---|
| `corpus\perf117\terrain_streaming.c` | 117, `1423e0000..1423f0000`, recovered per entry | 58 | 272 KB |
| `corpus\perf117\terrain_render_block.c` | 117, `1423f0000..142500000`, recovered per entry | **1,705** | 4,965 KB |
| `corpus\perf\props_merge.c` | 1800, `141f05000..141f10000` (G4, the prop merge helpers) | 258 | 280 KB |
| `corpus\perf\residency_sweep.c` | 1800, `14f9c8000..14f9d6000`, swept by `.pdata` (G6 — 1,223 functions the project never defined) | **1,223** | 1,901 KB |

Scripts (in `%TEMP%\opencode\annore\`): `dump_range.py` walks the project's function entries in a range and
recovers each before decompiling (the 117 case); `dump_sweep.py` walks the **PE exception table** via
`function_range`, so it can define and decompile code the listing has never seen (the 1800 case). Both
print `DUMPED / FAILED / SKIPPED16`, so an uncovered part of a range is visible instead of silent.

**The residency budget's logic is now in C.** The overload test that the instruction at
`0x14f993842` performs reads with `+0x24` the payload byte counter and `+0x20` the "has a budget" flag:

```c
if ((*(char *)(lVar3 + 0x20) != '\0') && (0x5000000 < *(int *)(lVar3 + 0x24))) {   // residency.c:223
```

Totals after this pass: **Anno 1800 ≈ 2,327 functions** (1,099 indexed + 1,223 swept + 5 recovered),
**Anno 117 = 1,763**.
