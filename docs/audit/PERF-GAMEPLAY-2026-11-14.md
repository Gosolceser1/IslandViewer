# Performance & gameplay audit — 117 statistics, 117 terrain, 1800 LOD readers, both game ticks, 117 frame entry

Game: both        Topic: audit
Status: current
Last verified: 2026-11-14
Supersedes: -        Superseded by: -

**Scope.** The five-task batch of 2026-11-14: 117 statistics writer, 117 session-terrain handler,
1800 G5/G10, gameplay tick in both games, 117 `BeginFrame`. Read-only; private project clones
`ghproj_ds117` / `ghproj_ds1800` (cloned from `ghproj_117` / `ghproj_anim`; both source `.rep` files
had mtime 11/9 and 11/6 and were never saved by a transient session, so the clones are consistent
snapshots). No shared project, no shared document, no game process, no debugger.

**Labels.**

| label | meaning |
|---|---|
| PROVEN | the instruction or literal is read at the stated address |
| CORROBORATED | two independent facts (instruction + data, or two call sites) agree |
| INFERRED | follows from proven code, but the producer/branch was not observed |
| UNKNOWN | searched, not found; the search is named |
| CONTRADICTED | an earlier reading is contradicted by the instruction |

Addresses are image-relative VAs (`Anno1800.exe` / `Anno117.exe`, image base `0x140000000`).
Decompiled bodies are interpretations; every load-bearing claim below also names the operand.

---

## 0. Artifacts

| file (`%TEMP%\opencode\`) | content |
|---|---|
| `ds117-stats.txt` | dossier of `rd3d::CStatisticsManager::BenchmarkStopped` (1,034 instr) |
| `ds117-statcaller.txt` | dossier of the wrapper `FUN_1422eed20` |
| `ds117-statcaller2.txt` | the `.pdata` fragment of the caller at `0x1422c65ec` |
| `ds117-sessionterrain.txt` | dossier of `ProcessSessionCreateTerrain` `FUN_14a5ad720` |
| `ds117-createterrain.txt` | dossier of the terrain constructor `FUN_142477790` |
| `ds1800-settings1.txt` | dossier of the 1800 settings reader `0x141c72190` |
| `ds1800-settings2.txt` | dossier of `CTerrainIsland_ReadRd3dHeader` `0x141c72510` |
| `ds1800-lodassign.txt` | dossier of `AssignTerrainInstanceLodLevels` `0x141da6d90` |
| `ds1800-lodbydist.txt` | dossier of `SelectTerrainLodByDistance` `0x141e50380` |
| `ds1800-lodcaller2.txt` | dossier of `FUN_141d82d40` (second LOD caller) |
| `ds1800-lodargs2.txt`, `ds1800-tickslot.txt` | `callargs` at the two LOD calls and the 1800 tick submit |
| `ds1800-tickslot.txt`, `ds1800-tick-job.txt`, `ds1800-tickdriver.txt`, `ds1800-clock.txt`, `ds1800-msgtick.txt` | 1800 tick path |
| `ds117-tickjob.txt`, `ds117-submit.txt`, `ds117-tickslot.txt`, `ds117-clock.txt`, `ds117-metatick.txt` | 117 tick path |
| `ds117-beginframe.txt`, `ds117-beginrefs.txt` | 117 frame entry |
| `ds117-lodsettings.txt`, `ds117-lodcullrefs.txt` | 117 LOD settings reader and cull-string refs |
| `gx_tick.py` | the batch helper used for the first string→function pass (kept outside the repo) |

---

## 1. Anno 117 statistics CSV writer — `rd3d::CStatisticsManager::BenchmarkStopped`

**Anchor `0x145602680` → `LEA` at `0x1425f436a` → `FUN_1425f3f00` (`0x1425f3f00..0x1425f5017`,
1,034 instructions).** PROVEN by the scope string at the `LEA` and the engine path-style log calls in
the body.

### 1.1 What it writes

| string | address | use in the body |
|---|---|---|
| `/Benchmarks/` (UTF-16) | `0x145602590` | directory component prepended to the name |
| `benchmark_{}` | `0x1456026b0` | file-name template (`benchmark_<name>.csv`) |
| `Frame;Time (ms);FrameTime (ms);PresentTime (ms);` | `0x1456026c0` | header line |
| `%zu;%llu;%.2f;%.2f;` | `0x1456026f8` | one row: frame index, `Time`, `FrameTime`, `PresentTime` |
| `%s (%u MB), Resolution %ux%u` | `0x145602648` | run header (adapter memory + back-buffer size) |
| `Settings:`, ` %s: %d` | `0x145602668`, `0x145602678` | settings dump into the same report |
| `%.2f FPS`, `Sequence %u - %.2f FPS`, `Run %zu - %.2f FPS;;;;` | `0x145602740`, `0x145602750`, `0x145602770` | summary lines |

So it is the **CSV writer itself**, not a dispatcher to another writer: the path is built in this
function (the `benchmark_{}` template at `0x1425f44f4`, the `/Benchmarks/` prefix in the same string
chain), the header and the row format are both referenced here, and the rows are produced from the
statistics tree in this body.

### 1.2 Where the numbers come from

The function walks a tree rooted at `[0x14735b618 + 0x30]` (`DAT_14735b618` is the statistics-manager
singleton) and, per node, computes

```c
plVar21[3] = sum(entry[8]) / count(entries)      // entry stride 0x18, residency at 0x1425f3f00
plVar15[8] = sum(entry[0x18]) / count(entries)   // second node layout, stride 0x20
```

i.e. per-frame averages. The `Frame` column is an index, `Time`/`FrameTime`/`PresentTime` are the
three `%.2f` fields of `%zu;%llu;%.2f;%.2f;`. **The producer of the per-frame values is a different
function** (the benchmark recording API that fills `DAT_14735b618`); it was not decompiled in this
pass. The producer statement is therefore: *this function aggregates and formats; whoever writes the
tree supplies the metrics* — the tree fields are not named.

### 1.3 When it runs

- **Tail-call wrapper `FUN_1422eed20` (`0x1422eed20..0x1422eed74`, 20 instructions).** It resets the
  manager (`[singleton+0x28] = -1`, `[singleton+0x40] = 0`), clears the tree through
  `FUN_142686ff0`, then **`jmp` to `BenchmarkStopped` at `0x1422eed87`**. That is the "benchmark
  stopped" entry: stop → collect → write.
- **Its caller is `0x1422c65ec`, inside the `.pdata` function `0x1422be070..0x1422c6db8`**
  (36,168 B, 3 chained `RUNTIME_FUNCTION` fragments). The decompiler produced only the first 0x48
  bytes because the project holds the function as a 1-byte stub; the `.pdata` extent is the correct
  boundary. What selects this call site (menu action, benchmark sequence end, or key) is **UNKNOWN**
  — the enclosing 36 KB dispatcher was not decompiled.

### 1.4 File handle

`FUN_14056c170` and `FUN_1403daff0` are the engine-wide log/format helpers (each has 100+ call
sites, including `BenchmarkStopped`), not a file API. The writer body uses a stream-style object
(`FUN_1403b29f0` / `FUN_1403b1de0` / `FUN_1403afc30` called ~40 times) and formats with the strings
above; `WriteFile` / `CreateFileW` have 100+ IAT call sites and none could be attributed to this
function without following the CRT's `std::filebuf` (the CRT is statically linked — `_beginthreadex`
is not imported either, `inventory-117\imports.tsv`). **CONFIRMED:** a CSV document is composed here.
**INFERRED:** it reaches disk through the in-binary stream implementation. **UNKNOWN:** the exact
`CreateFileW`/`WriteFile` site.

---

## 2. Anno 117 session-terrain processing — `rd3d::CRenderInterface::ProcessSessionCreateTerrain`

**Anchor `0x1455c8fa8`; reference `0x14a5ad7dc`; `.pdata` `0x14a5ad720..0x14a5ad91d` → `FUN_14a5ad720`
(122 instructions).**

### 2.1 Correction: the `+0xBC` is not a structure field

`0x14a5ad7dc = 0x14a5ad720 + 0xBC`; the `+0xBC` is the **offset of the `LEA` inside the function**,
and the instruction loads the scope string `rd3d::CRenderInterface::ProcessSessionCreateTerrain`. It
is not an object field, and no meaning may be attached to "field +0xBC". (The earlier task wording
assumed a field; this **CONTRADICTS** that assumption.)

### 2.2 What the function does

```c
lVar7 = _DAT_14735a898;                                  // log singleton
if (param_6 == 0xffffffff)                                // -1 = "the current/main session"
    lVar5 = *(longlong *)(_DAT_14735b5a8 + 0x28);
else if (param_6 < (param_4+0x1c8 - param_4+0x1c0)/8) {   // index into a vector of entries
    b = *(byte *)(param_6 + *(longlong *)(param_4+0x1d8));// tag byte array
    if ((b & 0x20) == 0 && (b & 0x1f) == 0xe)             // type tag 0xE, not 0x20
        lVar5 = *(longlong *)(*(longlong *)(param_4+0x1c0) + param_6*8);
}
if (lVar5 != 0) {
    ... log under the scope string ...
    FUN_142477790(...);                                    // the terrain constructor
}
```

- `param_4+0x1c0` / `+0x1c8` are the **begin/end pointers** of a vector; `+0x1d8` is a parallel
  **tag-byte array**; `tag & 0x1f == 0xE` is the terrain-document type. PROVEN (three loads,
  `0x14a5ad7cd..0x14a5ad7f0`).
- `param_6 == -1` selects `*(DAT_14735b5a8+0x28)` — the default/main session terrain. The field is a
  pointer; its producer is **UNKNOWN** (not traced).
- The function is a **command handler**: resolve target → log → call the constructor. It does not
  itself request height pages, upload textures or load meshes.

### 2.3 The constructor it calls — `FUN_142477790` (`0x142477790..0x142477aee`, 212 instructions)

PROVEN sequence:

1. `FUN_1425f9ad0` creates the terrain object; stored at `param_4+0x60`.
2. Allocates a 0x68-byte wrapper (`FUN_144f79c90`), zeroes fields, sets a float `1.0` at `+0x4c`,
   stores it at `param_4+0x58`.
3. `FUN_142348840` gate → allocates a second object (`FUN_1424541a0`) at `param_4+0x70`,
   `FUN_142454f00` gate.
4. From `*(param_4+0x78)`, writes four ints derived from `param_3`/`param_5`:
   `+0x98 = max(1, width/2)`, `+0x9c = max(1, height/2)`, `+0xa0`, `+0xa4`; sets byte `+0xa8 = 1`.
5. Reads `*(param_4+0x60)+0x164/+0x166` (two `ushort` page dimensions), packs them into
   `*(param_4+0x98)+0x10`, type `7` at `+0x18`; creates a descriptor at `+0x8` (kind `8`, two floats).
6. If all four floats `param_4+0xa8/+0xac/+0xb0/+0xb4` are zero, initialises `+0xa8 = 0`,
   `+0xb0 = (float)param_3`, `+0xb4 = (float)param_5` (the terrain extent).

So the chain is **command → resolve session terrain → construct object / page grid / bounds**.
Height-page requests and uploads are downstream (`CTerrainCompressor::UploadToHeightTexture
0x1423e0130`, `CTerrainMeshClusterTree::LoadMeshCluster 0x1423e73b0`) and were not linked to this
constructor in this pass — **UNKNOWN**.

The caller `0x1422e4750` is a `jmp rel32` from a function with **no `RUNTIME_FUNCTION`** (leaf/jump
target), so its dispatch table was not established.

---

## 3. Anno 1800 — G5 and G10

### 3.1 G5 — the settings and island-header readers

**`CTerrainIsland_ReadRd3dHeader` `0x141c72510`** (457 instructions), one caller (`0x141dd6f8d`,
inside `CTerrainIsland::SerializeBinary`). It reads the shipped island elements into the header
struct `param_1`:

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

The runtime island fields the quadtree reads are `island+0xd8` / `+0xdc`
(`0x141de224d` / `0x141de2253` in `CreateTerrainQuadNode`), which the existing performance document
already names `MinMeshLevel` / `MaxMeshLevel`. The **copy step** from header `+0x34/+0x38` to island
`+0xd8/+0xdc` was not decompiled in this pass: **INFERRED**, with the exact next step being
`stores 0x141dd6890` and a search for `[base+0xd8] <- [x+0x34]`.

**The 1800 settings reader `0x141c72190`** (180 instructions) reads nine keys in this exact order:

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

then squares the distance fields into `+0x04/+0x0c/+0x14/+0x1c` and the five LOD values into
`+0x44..+0x54` (PROVEN: `param_1[0x11] = param_1[0xc]²` … `[0x15] = [0x10]²`).

With the sub-struct base at `settings+0x90` these offsets become the fields the LOD code already
reads: `settings+0x9c = ObjectViewDistance²`, `settings+0xb8 = MinimumObjectSizeInPixels`,
`settings+0xbc = PropFadeDistanceMultiplier`, `settings+0xd4..+0xe4 = LOD0²..LOD4²`. That base is
**CORROBORATED** by three independent consumers (`0x9c` and `0xbc` in
`AssignTerrainInstanceLodLevels`, the five-entry ladder in `SelectTerrainLodByDistance`), not by a
single call-site expression. The decompiled `callargs` at `0x141c35416` shows the pointer coming from
an expression the decompiler could not simplify, so the base is not PROVEN from that call alone.

### 3.2 G10 — `SelectTerrainLodByDistance`'s fourth argument and `settings+0xb8`

`SelectTerrainLodByDistance` `0x141e50380` (78 instructions) reads:

- `settings+0x84` — level override (`< 0` = compute);
- `settings+0xd4..` — five **squared** distances; `if (param_3 < ladder[i]) level = i`;
- `settings+0x80` — minimum level (`iVar4 = max(settings+0x80, iVar5)`);
- `settings+0x9c` — maximum view distance², fade band `settings+0x9c - 10000.0` (the 10,000 m² band);
- **`settings+0xb8`** — the final cull:
  `if (level < 5 && param_2 != 0 && param_4 < *(float*)(settings+0xb8)) level = 5;`

Call sites (both, from `refs 0x141e50380` / `callargs`):

| site | 3rd arg (distance) | 4th arg | source |
|---|---|---|---|
| `0x141da7036` in `AssignTerrainInstanceLodLevels` | `sqrt(dist²)` scaled | **`0x7f7fffff` (FLT_MAX)** | literal at `0x141da7036`, `0x7f7fffff` |
| `0x141d82e54` in `FUN_141d82d40` | `instance+0x20` (×240 for type 7, ×`settings+0xbc` otherwise) | **`instance+0x24`**, forced `FLT_MAX` when LOD type == 4 | `uVar12 = *(undefined4*)(param_1+0x24)`, `0x141d82e5c` |

**Conclusions.**

1. The fourth argument is **not the distance** — the distance is the third argument. It is an
   instance-supplied **size/limit value** (`instance+0x24`, initialised to FLT_MAX by
   `AssignTerrainInstanceLodLevels` at its store `*(undefined4*)(plVar5+0x24) = 0x7f7fffff`).
2. `settings+0xb8` is `MinimumObjectSizeInPixels` (G5 field table). The cull means "projected size
   below the minimum → level 5". The "projected size" reading is **INFERRED**; the field name is
   CORROBORATED by the reader order.
3. In the two shipped call sites the branch is **dead** because both pass FLT_MAX (and FLT_MAX is
   never `<` the finite settings value). The earlier reading that the caller supplies a meaningful
   radius is **CONTRADICTED**.
4. `AssignTerrainInstanceLodLevels` is **5 chained `RUNTIME_FUNCTION` fragments**
   (`0x1da6d90..0x1da6db6`, `..0x1da6e0f`, `..0x1da71a1`, `..0x1da71b9`, `..0x1da71c3`), not the
   0x26-byte function the first `.pdata` entry suggests. A tool that reads only the first fragment
   reports a 38-byte function; the call at `0x141da7036` lies in fragment 3.

---

## 4. The gameplay tick in both games

### 4.1 Anno 1800 — driver → clock → job → per-system submits

| stage | address | PROVEN content |
|---|---|---|
| tick driver | `FUN_1400e4940` `0x1400e4940..0x1400e54e0` (vtable slot `0x145054ad0`) | calls `CGameClock::TryToStep 0x1407241d0`, then `FUN_140724510`, phases `0x1400e54e0` / `0x1400e6340` / `0x1400e71b0`, and **eight** `FUN_1400ca070` submits at `0x1400e5368..0x1400e54b6` |
| clock | `rdgs::CGameClock::TryToStep 0x1407241d0` (191 instr) | elapsed = `(t − [+8])·1000`; compares `[+0xe0] + 100`, `[+0xd0]`, `[+0x78]+100 <= [+0x60]+[+0x48]`; returns 0/1/2/3; pause path `[+0x104]` |
| session tick job | `rdgc::CSessionGameJob::DoSessionGameTick 0x1400e92c0..0x1400e99fe` (474 instr) | session state `+0x20 ∈ {4,5}`; calls a vtable `+8` for the tick count; submits the job list `param_1+0x20..+0x28` to pool `[0x1462bc210]` via `FUN_1400ca070` with slot `*(config+0x5c)` or `*(config+0x60)` selected by `param_1+0x44` (callargs at `0x1400e9731`: `RDX <- [RCX+0x60]`); clears each job's done byte `+8`, polls, and runs the profile scope through vtable `0x178`/`0x180`/`0x188` |
| job execute | `FUN_1400e9250` (vtable slot `0x145054918`) | increments tick counter `TLS+0x1588`, sets in-tick `TLS+0x1570 = 1`, calls the body, sets `job+8 = 1`, notifies `job+0x18`, decrements, restores |
| message manager | `rdgs::CSessionMessageManager::SessionGameTick 0x140261530` | loops 16 entries at `+0xa8` stride `0x70`, calls `FUN_1402a87a0` / `FUN_140092240`, updates `TLS+0x1574` |

**Tick rate.** `TryToStep` and the job body use **100 ms quanta** (`+ 100` at
`0x14072448e`/`0x1407244a0`, `0x1400e98xx`): a fixed 10 Hz simulation step, not the frame rate. The
lag accumulator is clamped at 100 ms. There is no evidence of a variable step in the paths read.

**Concurrency.** The tick is a **job**, not a dedicated thread: it runs on whichever pool slot
`config+0x5c/+0x60` names. The job body submits **child jobs to the pool and waits on their done
flags**, so the session tick does not overlap itself; the child jobs may run on other slots. The
in-tick TLS flag `+0x1570` is an additional reentrancy guard.

### 4.2 Anno 117 — same shape, different numbers

| stage | address | PROVEN content |
|---|---|---|
| tick driver | `FUN_14046f130` (`0x14046f130..0x14046fff0`) | calls `rdgs::CGameClock::NextGameTick 0x142faed00` at `0x14046f9e8` |
| clock | `rdgs::CGameClock::NextGameTick 0x142faed00` (393 instr) | state `param_3`: 1 normal, 2 step, 3 pause; elapsed `(t − [+8])·1000`; pause `[+0x1d0] += 100`; normal `[+0x98] += 100`, `[+0xa8]++`, lag clamp 100; step `[+0x1c0] = elapsed+100`, `[+0x1c8] += 100`; carry tolerance `0x65` (101 ms) in `[+0x1e0]`; `[+0x1d8] += 100` |
| session tick job | `rdgc::CSessionGameJob::DoSessionGameTick 0x1404754c0..0x1404759ec` (325 instr) | session `param_4+0x40`, state `+0x2c ∈ {5,6}`; vtable `+8` tick count; profile scope via `DAT_14735a9f0` with object vtable `+0x190`/`+0x198`; clears each child job's done byte `+0x10`; submits through **`FUN_1404262b0`** with **slot = `*(session+0x6c)`** (callargs at `0x1404759a9`: `RCX <- [0x14735a920]` pool singleton, `RDX <- [RDX+0x6c]`, `R8 <- [RBX]` job) |
| submit primitive | `FUN_1404262b0` (113 instr) | checks `slot < *(uint*)(pool+0x1558)` (9 slots); pops a node from the free list at `pool+0x1500`; owner thread id `*(pool+0x10f8)+0x10` compared with `GetCurrentThreadId`; CS `pool+0x14f8`; outstanding counter `pool+0x1520` |
| execute wrapper | `FUN_14849ad20` (`0x14849ad20..0x849ad8e`, 0x6E) | the caller of `DoSessionGameTick` (job body entry) |
| meta tick | `rdgs::CMetaGameManager::MetaGameTick 0x142deabe0` | gated by `manager+0x4f`; logs `GT {}`; profile scope; iterates the list `+0x78` calling vtable `+0x10`; removes entries whose state int `+3 == 1`; calls vtable `+0x198` |
| path manager | `rdgs::CPathManager::SessionGameTick 0x142cb8f40` (123 instr, vtable slot `0x1457360d0`) | gets its context from `FUN_140477660`, walks `+0x80..+0x88` (stride 0x10), runs the profile scope, logs `PathCache KeyCount: {}`, then calls `FUN_142cc06d0` — the path-cache tick itself |

**Tick rate.** The 117 clock is also a **100 ms fixed step** (`+= 100` in states 1, 2, 3; carry
tolerance `0x65` = 101 ms). This is the same quantum as 1800 — but the shared *number* is not used as
evidence: it is read independently from 117's immediates.

**Meta vs session.** The session tick runs the per-system jobs; the meta tick walks a **manager list**
and does not touch the job pool. Its cadence (per session tick, per N ticks, or wall time) was not
established — **UNKNOWN**; the exact next step is `refs 0x14573fa80` (the vtable slot that calls
`MetaGameTick`) and the object that owns that vtable.

### 4.3 Answers to the ten questions

| # | question | 1800 | 117 |
|---|---|---|---|
| 1 | scheduling entry | `FUN_1400e4940` (vtable `0x145054ad0`) → `TryToStep` | `FUN_14046f130` → `NextGameTick` |
| 2 | thread/slot | a pool slot named by `config+0x5c/+0x60` | a pool slot named by `session+0x6c` |
| 3 | tick rate | fixed 100 ms (10 Hz) | fixed 100 ms (10 Hz) |
| 4 | session vs meta | session job + message manager; meta (`rdgs::CMetaGameManager::MetaGameTick` in 1800) not re-read this pass | session job; `CMetaGameManager` list update, cadence unknown |
| 5 | work per tick | per-system jobs submitted to the pool, 8 in the driver + the session job list | per-system jobs via `FUN_1404262b0` from the session job list |
| 6 | duration contributors | children run concurrently; profile scopes `0x178/0x180/0x188` | profile scopes `0x190/0x198` |
| 7 | sync / submission | `FUN_1400ca070`; done byte `+8`; wait + `FUN_1400c9820` | `FUN_1404262b0`; done byte `+0x10`; pool CS + owner-thread fast path |
| 8 | concurrent ticks | no self-overlap (wait on children); child jobs parallel | same; plus `GetCurrentThreadId` owner guard |
| 9 | stats | `SessionGameTick …` log + engine profiler; game tick counter TLS `+0x1588` | `SessionGameTick …` log + profiler; clock counters `+0x1a8`/`+0x1d8`; statistics tree for the CSV writer (Task 1) |
| 10 | equivalent? | **same architecture**, different slots/offsets; 117 adds a per-slot owner-thread fast path | |

---

## 5. Anno 117 frame entry — `rd3d::CRenderEngine::BeginFrame`

**`0x1455c7aa8` → `LEA 0x1422b626a` → `FUN_1422b6180..0x1422b67a8` (379 instructions).**

PROVEN sequence in the body:

1. `param_3` (flags) → `FUN_142471c40` when non-zero.
2. Engine singleton `DAT_1474f54b8`; if `+0x3c1`, call `(*DAT_14735b558+0x78)`.
3. **Manager readiness loop**: over `engine+0x90..+0x218` (stride 8), call each object's vtable
   `+0x30`; if any returns 0, log *"All managers and renderers finished loading their most essential
   resources …"* and set `engine+0x3be = 1`.
4. **Quality index propagation**: if `*(int*)(engine+0x35c) >= 0`,
   `*(int*)(DAT_14735b4f0+0xb8) = *(int*)(engine+0x35c)` (the settings singleton).
5. `param_3 == 0` path: `(*DAT_14735b558+0x90)()`; set `engine+0x78 = 1`; iterate the renderer list
   `DAT_14735b630+0x19c0..+0x19c8`, vtable `+0x88`; iterate the manager list
   `DAT_14735b620+0x20..+0x28`, `FUN_142314980`.
6. `param_3 != 0` path: `FUN_14246c460` over the same manager list.
7. `(*engine + 0x48)()` — the engine's own per-frame step.
8. **CPU timing**: `FUN_1403b63d0()` before and after `FUN_14041f950()`, accumulated into
   `engine+0x3a8`; thread-id guard through `FUN_1403f7a30()` + `GetCurrentThreadId`.

`rd3d::CRenderInterface::BeginFrame` (`0x1455c8d40`) has two `LEA` sites (`0x1422c89c5`,
`0x1422c8aff`) in `0x1422c8890..0x1422c8a39` and `0x1422c8a40..0x1422c8c11`; those wrappers were not
decompiled.

**Not established:** render-message processing / command-queue draining. The 1800 counterpart
(`FUN_141c45f30` → `FUN_141c46150`) has no located 117 analogue; 117's `Common\MessageQueue.cpp`
appears in no 117 path string. **UNKNOWN**, and it is the next gate for the 117 frame map.

---

## 6. 117 rows that moved, and the new anchors

| row | status after this pass | evidence |
|---|---|---|
| statistics CSV writer (G11) | **CLOSED** | §1: `FUN_1425f3f00`, format strings, trigger wrapper |
| session-terrain command (G9) | **CLOSED for the handler**, constructor proven | §2; the `+0xBC` field premise is CONTRADICTED |
| LOD settings reader | **located** `FUN_1422f4d10` | keys `ObjectViewDistance`…`LODBias`, `LODDistances`/`LOD%d`; 117 has `MinimumObjectSizeInPixels` and `FadeDistanceMultiplier` (not `PropFade…`) |
| GPU culling | **present, dispatch unknown** | 117 strings `ModelGPUCull_Input/DrawArgs/Output`, `cModelGPUCulledInstanceData`, `MODEL_CULLER_THREAD_GROUPS_X`, shader path `data/shaders/fx/model_culler.fx` (`0x1455fecd0`, ref `0x14259339f`); terrain shadow cull buffers + `terrain_shadow_cull.fx` |
| mesh-page residency budget | still UNKNOWN | the 3-in-flight gate is known (`FUN_1423e73b0`, `+0x2c >= 3`); no 80 MiB analogue |
| per-frame chunk cap | still UNKNOWN | no `SelectVisibleTerrainChunks` string in 117 |
| 117 LOD predicate | tied to `FUN_1422f4d10` | the predicate itself (which level for which distance) not yet read |
| frame queue drain | still UNKNOWN | §5 |

New anchors for the next pass:

```
FUN_1422f4d10  117 LOD/settings reader (ObjectViewDistance … LODDistances)
FUN_142592e10  shader-path consumer for model_culler.fx (ref 0x14259339f)
FUN_1422c8890  117 CRenderInterface::BeginFrame wrapper A
1422c8a40      117 CRenderInterface::BeginFrame wrapper B
0x14573fa80    vtable slot calling CMetaGameManager::MetaGameTick
142cb8f40      117 CPathManager::SessionGameTick
```

---

## 7. What is still open

| # | unknown | next command |
|---|---|---|
| 1 | who triggers `BenchmarkStopped` (menu/sequence/script) | decompile the 36,168-byte function `0x1422be070..0x1422c6db8` with `fn_inspect.py --entry 1422be070 --end 1422c6db8`, read the case at `0x1422c65ec` |
| 2 | where the statistics tree is filled (per-frame producers) | `refs` on the writers of `DAT_14735b618+0x28/+0x40` and the other `CStatisticsManager::` strings |
| 3 | CSV `CreateFileW`/`WriteFile` site | follow `FUN_1403afc30` / `FUN_1403b29f0` to the stream object; the CRT is static, so search the linked filebuf, not the IAT |
| 4 | `DAT_14735b5a8+0x28` (default session terrain) producer | `refs 0x14735b5a8`, then the stores |
| 5 | 1800 header `+0x34/+0x38` → island `+0xd8/+0xdc` copy | **negative result:** `stores 0x141dd6890` (`CTerrainIsland::SerializeBinary`) writes `+0xf8`, `+0x1f8..+0x268`, `+0x78/+0x90`, none of them `+0xd8/+0xdc`; the copy is in the island setup path, not the serializer. Next: `refs 0x141c72510` (the header reader's caller chain) and `stores` on its caller `0x141dd6f8d`'s function |
| 6 | 1800 `settings+0x90` base | decompile the caller `0x141c35416`'s function (`0x141c352e0..0x141c35556`) and read the `RCX` argument |
| 7 | 117 slot names (nine slots) | no slot-name array has been found; the 1800 array is `0x145052ff0` and must not be reused |
| 8 | 117 meta-tick cadence | `refs 0x14573fa80`, then the owning object's update |
| 9 | 117 frame queue drain | search the 117 strings for `MessageQueue`/`Process`; 0 hits so far |
| 10 | 117 mesh residency / chunk cap | `dump_sweep` the terrain manager block around `0x1423f0000..0x142500000` (already dumped in `corpus\perf117\terrain_render_block.c`) and search for comparisons against MiB constants |

---

## 8. Corrections this document makes

1. **The `+0xBC` of `ProcessSessionCreateTerrain` is an instruction offset, not a struct field.**
   §2.1.
2. **`SelectTerrainLodByDistance`'s 4th argument is not the distance**; it is an instance size/limit
   (`instance+0x24`), and both shipped callers pass FLT_MAX, so the `settings+0xb8` cull is dead in
   those paths. §3.2.
3. **`settings+0xb8 = MinimumObjectSizeInPixels`** (CORROBORATED), not "an unknown distance".
4. **`AssignTerrainInstanceLodLevels` is five chained `.pdata` fragments**, not a 0x26-byte function.
   §3.2.
5. **117's `ModelGPUCull_*` names have no `LEA` reference** — they are bound by name, so "the culler
   exists" is proven by the strings/shaders, not by a dispatch call. §6.

---

## 9. Reproduce

```
# private clones (already created; re-create if missing)
powershell -File tools\annore\ghidra.ps1 clone ghproj_anim  ghproj_ds1800
powershell -File tools\annore\ghidra.ps1 clone ghproj_117   ghproj_ds117

# 117 statistics writer
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 refs 0x145602680
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x1425f436a

# 117 session terrain
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x14a5ad720
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x142477790

# 1800 G5 / G10
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141c72190
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141c72510
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141da6d90
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x141e50380
python -I tools\annore\pe_unwind.py "<1800>\Bin\Win64\Anno1800.exe" --list 0x1da6d80 0x1da71e0

# ticks
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x1400e4940
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 dossier 0x1400e92c0
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds1800 callargs 0x1400e9731 0x1400ca070
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x1404754c0
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 callargs 0x1404759a9 0x1404262b0
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x142faed00

# frame entry
powershell -File tools\annore\ghidra.ps1 --project ghproj_ds117 --game 117 dossier 0x1422b6180
```
